using DualDsense.App.Emulation;
using DualDsense.Core.Emulation;
using DualDsense.Core.GameBridge;
using DualDsense.Core.Protocol;
using DualDsense.Core.Settings;
using HidSharp;

namespace DualDsense.App.Devices;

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
    private bool _disposed;
    private int _scanning;

    public ControllerHub(ViGEmHost vigem, Profile profile)
    {
        _vigem = vigem;
        _profile = profile;
        _rescanTimer = new System.Threading.Timer(_ => Rescan(), null, Timeout.Infinite, Timeout.Infinite);
    }

    /// <summary>A lista de controles mudou.</summary>
    public event Action? SessionsChanged;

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
        List<HidDevice> candidates;
        try
        {
            candidates = DeviceList.Local
                .GetHidDevices(DualSenseIds.SonyVendorId)
                .Where(d => DualSenseIds.IsSupportedProduct(d.VendorID, d.ProductID))
                .ToList();
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or UnauthorizedAccessException)
        {
            return;
        }

        bool changed = false;
        foreach (var hid in candidates)
        {
            lock (_gate)
            {
                if (_disposed || _failedPaths.Contains(hid.DevicePath) ||
                    _sessions.Any(s => string.Equals(s.Device.DevicePath, hid.DevicePath, StringComparison.OrdinalIgnoreCase)))
                {
                    continue;
                }
            }

            var session = ControllerSession.TryOpen(hid, _vigem, _profile);
            lock (_gate)
            {
                if (session is null)
                {
                    _failedPaths.Add(hid.DevicePath);
                    continue;
                }

                if (_disposed)
                {
                    session.Dispose();
                    return;
                }

                session.Disconnected += OnSessionDisconnected;
                session.BatteryChanged += s => BatteryChanged?.Invoke(s);
                session.MuteButtonPressed += s => MuteButtonPressed?.Invoke(s);
                _sessions.Add(session);
                changed = true;
            }
        }

        if (changed)
        {
            SessionsChanged?.Invoke();
        }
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
