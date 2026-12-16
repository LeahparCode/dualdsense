using DualDsense.App.Emulation;
using DualDsense.Core.Control;
using DualDsense.Core.Emulation;
using DualDsense.Core.GameBridge;
using DualDsense.Core.Protocol;
using DualDsense.Core.Settings;
using HidSharp;

namespace DualDsense.App.Devices;

/// <summary>Resultado da última tentativa de abrir um aparelho HID da Sony (para o diagnóstico).</summary>
public sealed record DeviceProbe(string Path, int ProductId, int InputLength, int OutputLength, int FeatureLength, ProbeResult Result, string Status);

/// <summary>
/// Acha e abre controles DualSense automaticamente (USB e Bluetooth), reage a conexões e
/// desconexões e distribui perfil e comandos de jogos. Os eventos podem vir de qualquer thread.
/// </summary>
public sealed class ControllerHub : IDisposable
{
    private readonly object _gate = new();
    private readonly List<ControllerSession> _sessions = [];
    private readonly HashSet<string> _failedPaths = new(StringComparer.OrdinalIgnoreCase);
    private readonly ViGEmHost _vigem;
    private readonly System.Threading.Timer _rescanTimer;
    private Profile _profile;
    private readonly Dictionary<string, DeviceProbe> _probes = new(StringComparer.OrdinalIgnoreCase);
    private readonly PlayerSlots _slots = new();

    // Conexões que são o mesmo controle de outra já aberta: só tentamos de novo quando algo conecta ou desconecta.
    private readonly HashSet<string> _duplicatePaths = new(StringComparer.OrdinalIgnoreCase);
    private bool _disposed;
    private int _scanning;
    private int _ticksSinceRetry;
    private string? _enumerationError;
    private int _notifyAfterScan;

    public ControllerHub(ViGEmHost vigem, Profile profile)
    {
        _vigem = vigem;
        _profile = profile;
        _rescanTimer = new System.Threading.Timer(_ => Rescan(), null, Timeout.Infinite, Timeout.Infinite);
    }

    /// <summary>A lista de controles mudou.</summary>
    public event Action? SessionsChanged;

    /// <summary>Um controle acabou de ser conectado e aberto.</summary>
    public event Action<ControllerSession>? SessionAdded;

    /// <summary>Um controle foi desconectado (cabo removido, Bluetooth desligado). Não dispara ao fechar o app.</summary>
    public event Action<ControllerSession>? SessionRemoved;

    public event Action<ControllerSession>? BatteryChanged;

    public event Action<ControllerSession>? MuteButtonPressed;

    public IReadOnlyList<ControllerSession> Sessions
    {
        get
        {
            lock (_gate)
            {
                return _sessions.ToArray();
            }
        }
    }

    public ControllerSession? Primary
    {
        get
        {
            lock (_gate)
            {
                return _sessions.Count > 0 ? _sessions[0] : null;
            }
        }
    }

    /// <summary>O que a última varredura encontrou, com o motivo de cada falha.</summary>
    public IReadOnlyList<DeviceProbe> Probes
    {
        get
        {
            lock (_gate)
            {
                return _probes.Values.ToArray();
            }
        }
    }

    public string? EnumerationError => _enumerationError;

    /// <summary>Esquece as falhas anteriores e procura de novo agora (ex.: depois de liberar no HidHide).</summary>
    public void ForceRescan()
    {
        lock (_gate)
        {
            _failedPaths.Clear();
        }

        // Avisa a interface no fim da busca mesmo sem mudança, para ela sair de "Procurando…".
        Volatile.Write(ref _notifyAfterScan, 1);

        _rescanTimer.Change(0, 5000);
    }

    public void Start()
    {
        DeviceList.Local.Changed += OnDeviceListChanged;
        Rescan();
        // Se nenhum controle abriu (ex.: outro app estava com ele), tenta de novo de tempos em tempos.
        _rescanTimer.Change(5000, 5000);
    }

    public void ApplyProfile(Profile profile)
    {
        _profile = profile;
        foreach (var session in Sessions)
        {
            session.ApplyProfile(profile);
        }
    }

    public void RetryEmulation()
    {
        _vigem.Retry();
        foreach (var session in Sessions)
        {
            session.UpdateEmulation(EmulationMode.None);
            session.UpdateEmulation(_profile.Emulation);
        }
    }

    /// <summary>Entrega um comando de jogo ao controle de índice correspondente (0 = primeiro).</summary>
    public void Dispatch(GameCommand command)
    {
        var sessions = Sessions;
        if (sessions.Count == 0)
        {
            return;
        }

        int index = command.ControllerIndex >= 0 && command.ControllerIndex < sessions.Count ? command.ControllerIndex : 0;
        sessions[index].Composer.Apply(command);
    }

    public void ResetGameLayers()
    {
        foreach (var session in Sessions)
        {
            session.Composer.ResetGameLayer();
        }
    }

    private void OnDeviceListChanged(object? sender, DeviceListChangedEventArgs e)
    {
        lock (_gate)
        {
            // Um aparelho novo pode ter liberado o acesso: tenta de novo os que falharam.
            _failedPaths.Clear();
            _duplicatePaths.Clear();
        }

        // Agrupa a rajada de eventos que o Windows manda ao conectar.
        _rescanTimer.Change(400, 5000);
    }

    private void Rescan()
    {
        if (Interlocked.Exchange(ref _scanning, 1) == 1)
        {
            return;
        }

        try
        {
            RescanCore();
        }
        finally
        {
            Volatile.Write(ref _scanning, 0);
        }
    }

    private void RescanCore()
    {
        // A cada ~30 s tenta de novo os que falharam: o outro programa que segurava o controle pode ter fechado.
        if (++_ticksSinceRetry >= 6)
        {
            _ticksSinceRetry = 0;
            lock (_gate)
            {
                _failedPaths.Clear();
            }
        }

        List<HidDevice> candidates;
        try
        {
            candidates = DeviceList.Local
                .GetHidDevices(ControllerIds.SonyVendorId)
                .Where(d => ControllerIds.IsSupported(d.VendorID, d.ProductID))
                .ToList();
            _enumerationError = null;
        }
        catch (Exception ex)
        {
            _enumerationError = $"{ex.GetType().Name}: {ex.Message}";
            return;
        }

        bool changed = false;
        lock (_gate)
        {
            // Remove do diagnóstico aparelhos que não existem mais.
            var present = candidates.Select(c => c.DevicePath).ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (string gone in _probes.Keys.Where(k => !present.Contains(k)).ToList())
            {
                _probes.Remove(gone);
                changed = true;
            }
        }

        foreach (var hid in candidates)
        {
            lock (_gate)
            {
                if (_disposed || _failedPaths.Contains(hid.DevicePath) || _duplicatePaths.Contains(hid.DevicePath) ||
                    _sessions.Any(s => string.Equals(s.Device.DevicePath, hid.DevicePath, StringComparison.OrdinalIgnoreCase)))
                {
                    continue;
                }
            }

            ControllerSession? session;
            string? error;
            ProbeResult result;
            try
            {
                session = ControllerSession.TryOpen(hid, _vigem, _profile, out error, out result);
            }
            catch (Exception ex)
            {
                session = null;
                result = ProbeResult.Failed;
                error = $"falha ao iniciar: {ex.GetType().Name}: {ex.Message}";
            }

            // O mesmo controle por cabo e Bluetooth ao mesmo tempo (ex.: ligado no Bluetooth e plugado para
            // carregar) aparece como dois aparelhos. Fica uma conexão só, senão ele viraria "controle 2"
            // e criaria um segundo controle virtual nos jogos.
            if (session?.Device.BluetoothAddress is { } address &&
                Sessions.Any(s => s.Device.BluetoothAddress == address))
            {
                session.Dispose();
                session = null;
                result = ProbeResult.Ignored;
                error = "ignorado: é o mesmo controle que já está conectado por outra conexão";
            }

            if (session is not null)
            {
                try
                {
                    session.Start();
                }
                catch (Exception ex)
                {
                    session.Dispose();
                    session = null;
                    result = ProbeResult.Failed;
                    error = $"falha ao iniciar: {ex.GetType().Name}: {ex.Message}";
                }
            }

            var probe = Probe(hid, result, session is null ? error ?? "não foi possível abrir" : "aberto");
            lock (_gate)
            {
                changed |= !_probes.TryGetValue(hid.DevicePath, out var previous) || previous != probe;
                _probes[hid.DevicePath] = probe;
                if (session is null)
                {
                    (result == ProbeResult.Ignored ? _duplicatePaths : _failedPaths).Add(hid.DevicePath);
                    continue;
                }

                if (_disposed)
                {
                    session.Dispose();
                    return;
                }

                session.PlayerSlot = _slots.Take();
                session.Disconnected += OnSessionDisconnected;
                session.BatteryChanged += s => BatteryChanged?.Invoke(s);
                session.MuteButtonPressed += s => MuteButtonPressed?.Invoke(s);
                _sessions.Add(session);
                changed = true;
            }

            SessionAdded?.Invoke(session);
        }

        // Também avisa quando só o diagnóstico mudou, para a tela de "nenhum controle" se atualizar.
        if (Interlocked.Exchange(ref _notifyAfterScan, 0) == 1)
        {
            changed = true;
        }

        if (changed)
        {
            SessionsChanged?.Invoke();
        }
    }

    private static DeviceProbe Probe(HidDevice hid, ProbeResult result, string status)
    {
        static int Safe(Func<int> read)
        {
            try
            {
                return read();
            }
            catch (Exception)
            {
                return -1;
            }
        }

        return new DeviceProbe(hid.DevicePath, hid.ProductID, Safe(hid.GetMaxInputReportLength),
            Safe(hid.GetMaxOutputReportLength), Safe(hid.GetMaxFeatureReportLength), result, status);
    }

    private void OnSessionDisconnected(ControllerSession session)
    {
        bool removed;
        lock (_gate)
        {
            removed = _sessions.Remove(session);
        }

        session.Dispose();
        if (removed)
        {
            _slots.Release(session.PlayerSlot);
            SessionRemoved?.Invoke(session);
            SessionsChanged?.Invoke();
        }
    }

    public void Dispose()
    {
        ControllerSession[] sessions;
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            sessions = _sessions.ToArray();
            _sessions.Clear();
        }

        DeviceList.Local.Changed -= OnDeviceListChanged;
        _rescanTimer.Dispose();
        foreach (var session in sessions)
        {
            session.Dispose();
        }
    }
}
