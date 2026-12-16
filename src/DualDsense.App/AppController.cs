using System.Diagnostics;
using DualDsense.App.Audio;
using DualDsense.App.Bridge;
using DualDsense.App.Devices;
using DualDsense.App.Emulation;
using DualDsense.App.Platform;
using DualDsense.App.Updates;
using DualDsense.Core.Protocol;
using DualDsense.Core.Settings;

namespace DualDsense.App;

/// <summary>
/// O "cérebro" do app: guarda as configurações, liga controles, emulação e jogos,
/// e avisa a interface. Todos os eventos públicos chegam na thread da interface.
/// </summary>
public sealed class AppController : IDisposable
{
    private readonly SynchronizationContext _ui;
    private readonly SettingsStore _store;
    private readonly ViGEmHost _vigem = new();
    private readonly ControllerHub _hub;
    private readonly UdpBridge _udp;
    private readonly System.Threading.Timer _saveTimer;
    private readonly System.Threading.Timer _housekeepingTimer;
    private readonly System.Threading.Timer _updateTimer;
    private Version? _announcedUpdate;
    private TextFileBridge? _textFile;
    private AppSettings _settings;

    public AppController(SynchronizationContext ui, SettingsStore store)
    {
        _ui = ui;
        _store = store;
        _settings = store.Load();
        _hub = new ControllerHub(_vigem, _settings.GetActiveProfile());
        _udp = new UdpBridge(UdpStatus, _hub.Dispatch);
        _saveTimer = new System.Threading.Timer(_ => SaveNow(), null, Timeout.Infinite, Timeout.Infinite);
        _housekeepingTimer = new System.Threading.Timer(_ => Housekeeping(), null, Timeout.Infinite, Timeout.Infinite);
        Updates = new Updater(ui);
        AudioHaptics = new AudioHapticsEngine(ui);
        _updateTimer = new System.Threading.Timer(_ => _ = Updates.CheckAsync(automatic: true), null, Timeout.Infinite, Timeout.Infinite);
        Updates.UpdateFound += release =>
        {
            // Avisa uma vez por versão; a página de Configurações continua mostrando o botão.
            if (_announcedUpdate != release.Version)
            {
                _announcedUpdate = release.Version;
                UpdateAvailable?.Invoke(release);
            }
        };

        _hub.SessionsChanged += () => Post(() =>
        {
            ConfigureAudioHaptics();
            ControllersChanged?.Invoke();
        });
        _hub.SessionAdded += session => Post(() => _ = AnnounceWhenReadyAsync(session));
        _hub.SessionRemoved += session => Post(() => ControllerDisconnected?.Invoke(session.Device.ProductName, session.PlayerSlot));
        _hub.BatteryChanged += OnBatteryChanged;
        _hub.MuteButtonPressed += OnMuteButtonPressed;
        _udp.PacketReceived += () => Post(() => GameActivity?.Invoke());
    }

    public event Action? ControllersChanged;

    /// <summary>Um controle novo foi conectado (na thread da interface).</summary>
    public event Action<ControllerSession>? ControllerConnected;

    /// <summary>Um controle foi desconectado; recebe o nome do modelo e o número dele (na thread da interface).</summary>
    public event Action<string, int>? ControllerDisconnected;

    /// <summary>Um controle foi ligado ao carregador (na thread da interface).</summary>
    public event Action<ControllerSession>? ControllerCharging;

    /// <summary>A bateria de um controle chegou ao limite de aviso (na thread da interface).</summary>
    public event Action<ControllerSession>? ControllerLowBattery;
    public event Action? SettingsChanged;
    public event Action? GameActivity;
    public event Action<string, string>? Notification;

    /// <summary>Uma versão nova do DualDsense foi encontrada (na thread da interface).</summary>
    public event Action<DualDsense.Core.Updates.ReleaseInfo>? UpdateAvailable;

    public Updater Updates { get; }

    /// <summary>Vibração gerada pelo som do jogo.</summary>
    public AudioHapticsEngine AudioHaptics { get; }

    public AppSettings Settings => _settings;
    public Profile ActiveProfile => _settings.GetActiveProfile();
    public IReadOnlyList<ControllerSession> Controllers => _hub.Sessions;
    public ControllerSession? PrimaryController => _hub.Primary;
    public ViGEmHost ViGEm => _vigem;
    public UdpBridge Udp => _udp;
    public TextFileBridge? TextFile => _textFile;
    public bool GameHasControl => Controllers.Any(c => c.Composer.GameHasControl);

    public void Start()
    {
        _hub.Start();
        ApplyUdp();
        _housekeepingTimer.Change(TimeSpan.FromSeconds(30), TimeSpan.FromSeconds(30));
        ScheduleUpdateChecks(TimeSpan.FromSeconds(20));
        if (StartupRegistration.IsEnabled() != _settings.StartWithWindows)
        {
            TrySetStartup(_settings.StartWithWindows);
        }
    }

    // ---------- Configurações e perfis ----------

    public void UpdateSettings(Func<AppSettings, AppSettings> change)
    {
        var before = _settings;
        _settings = change(_settings).Normalize();

        if (before.StartWithWindows != _settings.StartWithWindows)
        {
            TrySetStartup(_settings.StartWithWindows);
        }

        if (before.UdpEnabled != _settings.UdpEnabled || before.UdpPort != _settings.UdpPort ||
            before.ModPortFile != _settings.ModPortFile)
        {
            ApplyUdp();
        }

        if (before.GetActiveProfile() != _settings.GetActiveProfile())
        {
            _hub.ApplyProfile(_settings.GetActiveProfile());
            ConfigureAudioHaptics();
        }

        if (before.CheckForUpdates != _settings.CheckForUpdates)
        {
            ScheduleUpdateChecks(TimeSpan.FromSeconds(3));
        }

        if (before.MuteButtonControlsWindowsMic && !_settings.MuteButtonControlsWindowsMic)
        {
            foreach (var c in Controllers)
            {
                c.Composer.SetMicOverride(null);
            }
        }

        ScheduleSave();
        SettingsChanged?.Invoke();
    }

    public void UpdateActiveProfile(Func<Profile, Profile> change)
    {
        UpdateSettings(s =>
        {
            var active = s.GetActiveProfile();
            var updated = change(active) with { Name = active.Name };
            var profiles = s.Profiles.Select(p => p.Name == active.Name ? updated : p).ToList();
            return s with { Profiles = profiles };
        });
    }

    public void SwitchProfile(string name) => UpdateSettings(s => s with { ActiveProfile = name });

    public string AddProfile(string requestedName)
    {
        string name = UniqueName(string.IsNullOrWhiteSpace(requestedName) ? "Novo perfil" : requestedName.Trim());
        UpdateSettings(s => s with
        {
            Profiles = [.. s.Profiles, s.GetActiveProfile() with { Name = name }],
            ActiveProfile = name,
        });
        return name;
    }

    public bool RenameActiveProfile(string newName)
    {
        newName = newName.Trim();
        string current = _settings.ActiveProfile;
        if (newName.Length == 0 || newName == current ||
            _settings.Profiles.Any(p => string.Equals(p.Name, newName, StringComparison.OrdinalIgnoreCase)))
        {
            return false;
        }

        UpdateSettings(s => s with
        {
            Profiles = s.Profiles.Select(p => p.Name == current ? p with { Name = newName } : p).ToList(),
            ActiveProfile = newName,
        });
        return true;
    }

    public bool DeleteActiveProfile()
    {
        if (_settings.Profiles.Count <= 1)
        {
            return false;
        }

        string current = _settings.ActiveProfile;
        UpdateSettings(s =>
        {
            var remaining = s.Profiles.Where(p => p.Name != current).ToList();
            return s with { Profiles = remaining, ActiveProfile = remaining[0].Name };
        });
        return true;
    }

    private string UniqueName(string baseName)
    {
        string name = baseName;
        for (int i = 2; _settings.Profiles.Any(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase)); i++)
        {
            name = $"{baseName} ({i})";
        }

        return name;
    }

    // ---------- Ações ----------

    public void ResetGameControl() => _hub.ResetGameLayers();

    /// <summary>Explica por que nenhum controle aparece (consulta o Windows; leva poucos milissegundos).</summary>
    public ControllerDiagnosis DiagnoseControllers() => ControllerDiagnostics.Diagnose(_hub);

    public string BuildDiagnosticsReport() => ControllerDiagnostics.BuildReport(_hub, _vigem);

    public void RescanControllers() => _hub.ForceRescan();

    /// <summary>
    /// Libera o controle no HidHide (pede UAC) e procura de novo. Se o usuário não pediu ao DualDsense
    /// para esconder o controle dos jogos, também tira o controle da lista de escondidos, que é o que
    /// costuma ter sobrado de outros programas de controle.
    /// </summary>
    public bool AllowInHidHide()
    {
        var devices = PnpDevices.FindDualSense().Where(d => d.IsHidCollection).Select(d => d.InstanceId).ToList();
        bool ok = HidHide.Unblock(devices, unhideDevices: !_settings.HideRealController);
        _hub.ForceRescan();
        return ok;
    }

    public void RetryEmulation() => _hub.RetryEmulation();

    public void TestRumble(ControllerSession session, bool left, bool right)
    {
        session.Composer.SetTestRumble(left ? (byte)255 : (byte)0, right ? (byte)255 : (byte)0);
        _ = Task.Delay(700).ContinueWith(_ => session.Composer.SetTestRumble(0, 0), TaskScheduler.Default);
    }

    public bool DisconnectBluetooth(ControllerSession session)
    {
        if (session.Device.Connection != ConnectionType.Bluetooth || session.Device.BluetoothAddress is not { } address)
        {
            return false;
        }

        return BluetoothControl.Disconnect(address);
    }

    public bool ApplyHidHide(bool hide)
    {
        var paths = Controllers.Select(c => c.Device.DevicePath).ToList();
        bool ok = HidHide.Apply(paths, hide);
        if (ok)
        {
            UpdateSettings(s => s with { HideRealController = hide });
        }

        return ok;
    }

    /// <summary>Modo "arquivo de texto" de jogos antigos: ativado pelos argumentos --FileLocation e --GameName.</summary>
    public void StartTextFileMode(string filePath, string? gameName)
    {
        _textFile?.Dispose();
        _textFile = new TextFileBridge(filePath, gameName, _hub.Dispatch);
        _textFile.Updated += () => Post(() => GameActivity?.Invoke());
        Post(() =>
        {
            Notification?.Invoke("Modo jogo ativado", $"Lendo os gatilhos de {_textFile.GameName}.");
            GameActivity?.Invoke();
        });
    }

    public void StopTextFileMode()
    {
        _textFile?.Dispose();
        _textFile = null;
        _hub.ResetGameLayers();
        GameActivity?.Invoke();
    }

    // ---------- Internos ----------

    private (bool Connected, int Battery) UdpStatus()
    {
        var primary = _hub.Primary;
        return primary is null ? (false, 0) : (true, Math.Max(primary.Device.State.BatteryPercent, 0));
    }

    private void ApplyUdp()
    {
        if (!_settings.UdpEnabled)
        {
            _udp.Stop();
        }
        else if (_udp.Start(_settings.UdpPort) && _settings.ModPortFile)
        {
            ModPortFile.WritePort(_settings.UdpPort);
        }

        Post(() => GameActivity?.Invoke());
    }

    private void OnBatteryChanged(ControllerSession session)
    {
        var state = session.Device.State;
        var alert = session.BatteryAlerts.Update(state.BatteryPercent, state.BatteryStatus, _settings.LowBatteryWarning);
        if (alert == Core.Control.BatteryAlert.ChargingStarted)
        {
            Post(() => ControllerCharging?.Invoke(session));
        }
        else if (alert == Core.Control.BatteryAlert.LowBattery)
        {
            Post(() => ControllerLowBattery?.Invoke(session));
        }

        Post(() => ControllersChanged?.Invoke());
    }

    /// <summary>
    /// Avisa a conexão só depois da primeira leitura de bateria (até 2 s), para o aviso já mostrar a carga.
    /// No Bluetooth a primeira leitura completa costuma chegar logo depois de abrir.
    /// </summary>
    private async Task AnnounceWhenReadyAsync(ControllerSession session)
    {
        for (int i = 0; i < 20 && session.Device.State.BatteryPercent < 0; i++)
        {
            await Task.Delay(100);
        }

        if (Controllers.Contains(session))
        {
            ControllerConnected?.Invoke(session);
        }
    }

    private void OnMuteButtonPressed(ControllerSession session)
    {
        if (!_settings.MuteButtonControlsWindowsMic)
        {
            return;
        }

        bool? muted = WindowsMicrophone.ToggleMute();
        if (muted is { } m)
        {
            foreach (var c in Controllers)
            {
                c.Composer.SetMicOverride(m ? MicLedMode.On : MicLedMode.Off);
            }

            Post(() => Notification?.Invoke(m ? "Microfone desligado" : "Microfone ligado", string.Empty));
        }
    }

    private void Housekeeping()
    {
        int minutes = _settings.IdleDisconnectMinutes;
        if (minutes <= 0)
        {
            return;
        }

        foreach (var session in Controllers)
        {
            if (session.Device.Connection == ConnectionType.Bluetooth && session.IdleTime >= TimeSpan.FromMinutes(minutes))
            {
                if (DisconnectBluetooth(session))
                {
                    Post(() => Notification?.Invoke("Controle desligado", $"Ficou {minutes} min parado e foi desligado para poupar bateria."));
                }
            }
        }
    }

    private void TrySetStartup(bool enabled)
    {
        try
        {
            StartupRegistration.Set(enabled);
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or IOException)
        {
            Debug.WriteLine($"Não foi possível alterar a inicialização: {ex.Message}");
        }
    }

    private void ScheduleSave() => _saveTimer.Change(600, Timeout.Infinite);

    private void SaveNow()
    {
        try
        {
            _store.Save(_settings);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Post(() => Notification?.Invoke("Não foi possível salvar", ex.Message));
        }
    }

    private void Post(Action action) => _ui.Post(_ => action(), null);

    private void ConfigureAudioHaptics() => AudioHaptics.Configure(_settings.GetActiveProfile(), Controllers);

    private void ScheduleUpdateChecks(TimeSpan first) =>
        _updateTimer.Change(_settings.CheckForUpdates ? first : Timeout.InfiniteTimeSpan,
            _settings.CheckForUpdates ? TimeSpan.FromHours(6) : Timeout.InfiniteTimeSpan);

    public void Dispose()
    {
        _housekeepingTimer.Dispose();
        _updateTimer.Dispose();
        Updates.Dispose();
        AudioHaptics.Dispose();
        _saveTimer.Dispose();
        SaveNow();
        _textFile?.Dispose();
        _udp.Dispose();
        _hub.Dispose();
        _vigem.Dispose();
    }
}
