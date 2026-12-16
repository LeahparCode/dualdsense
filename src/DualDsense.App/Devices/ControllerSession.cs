using System.Diagnostics;
using DualDsense.App.Emulation;
using DualDsense.Core.Control;
using DualDsense.Core.Emulation;
using DualDsense.Core.Protocol;
using DualDsense.Core.Settings;
using HidSharp;

namespace DualDsense.App.Devices;

/// <summary>
/// Liga um DualSense físico ao seu controle virtual e às camadas de saída (perfil, jogo, testes).
/// </summary>
public sealed class ControllerSession : IDisposable
{
    private readonly ViGEmHost _vigem;
    private readonly object _padGate = new();
    private readonly ActivityTracker _activity = new(NowTicks);
    private IVirtualPad? _pad;
    private Profile _profile;
    private int _lastBattery = int.MinValue;
    private BatteryStatus _lastBatteryStatus = BatteryStatus.Unknown;
    private bool _mutePressed;

    private ControllerSession(ViGEmHost vigem, Profile profile)
    {
        _vigem = vigem;
        _profile = profile;
        Composer.SetProfile(profile);
        Composer.Changed += OnComposerChanged;
    }

    public OutputComposer Composer { get; } = new();

    public ControllerDevice Device { get; private set; } = null!;

    public DateTime ConnectedAt { get; } = DateTime.Now;

    /// <summary>Número do controle (1, 2, 3...), dado pelo <see cref="ControllerHub"/> ao conectar.</summary>
    public int PlayerSlot
    {
        get => _playerSlot;
        set
        {
            _playerSlot = value;
            Composer.SetPlayerSlot(value); // LEDs de jogador no automático mostram este número
        }
    }

    private int _playerSlot;

    /// <summary>Decide quando avisar "carregando" e "bateria fraca" para este controle.</summary>
    public BatteryAlerts BatteryAlerts { get; } = new();

    public EmulationMode ActiveEmulation
    {
        get
        {
            lock (_padGate)
            {
                return _pad?.Mode ?? EmulationMode.None;
            }
        }
    }

    public TimeSpan IdleTime => _activity.IdleFor(NowTicks);

    private static long NowTicks => Environment.TickCount64 * TimeSpan.TicksPerMillisecond;

    /// <summary>Bateria mudou (percentual ou carregando). Disparado na thread de leitura.</summary>
    public event Action<ControllerSession>? BatteryChanged;

    /// <summary>O botão de microfone foi apertado. Disparado na thread de leitura.</summary>
    public event Action<ControllerSession>? MuteButtonPressed;

    public event Action<ControllerSession>? Disconnected;

    public static ControllerSession? TryOpen(HidDevice hid, ViGEmHost vigem, Profile profile, out string? error, out ProbeResult result)
    {
        var session = new ControllerSession(vigem, profile);
        var device = ControllerDevice.TryOpen(hid, session.Composer.Compose, out error, out result);
        if (device is null)
        {
            session.Composer.Changed -= session.OnComposerChanged;
            return null;
        }

        session.Device = device;
        device.StateReceived += session.OnState;
        device.Disconnected += _ => session.Disconnected?.Invoke(session);
        return session;
    }

    /// <summary>
    /// Começa a conversar com o controle (controle virtual, luzes, leitura). Separado da abertura para o
    /// <see cref="ControllerHub"/> conferir antes se não é o mesmo controle já conectado por outra conexão.
    /// </summary>
    public void Start()
    {
        UpdateEmulation(_profile.Emulation);
        Device.Start();
        UpdateAnimationTimer();
    }

    public void ApplyProfile(Profile profile)
    {
        _profile = profile;
        Composer.SetProfile(profile);
        UpdateEmulation(profile.Emulation);
    }

    /// <summary>Recria o controle virtual se o modo mudou (ou se o ViGEmBus acabou de ficar disponível).</summary>
    public void UpdateEmulation(EmulationMode mode)
    {
        IVirtualPad? old = null;
        lock (_padGate)
        {
            if (_pad?.Mode == mode && mode != EmulationMode.None)
            {
                return;
            }

            if (_pad is null && mode == EmulationMode.None)
            {
                return;
            }

            old = _pad;
            _pad = null;
            if (old is not null)
            {
                old.RumbleRequested -= OnRumble;
            }

            var pad = _vigem.Create(mode);
            if (pad is not null)
            {
                pad.RumbleRequested += OnRumble;
                _pad = pad;
            }
        }

        old?.Dispose();
        Composer.SetGameRumble(0, 0);
    }

    private void OnState(ControllerDevice device, ControllerState state)
    {
        var (leftThreshold, rightThreshold) = Composer.TriggerThresholds;
        var options = _profile.ToEmulationOptions(leftThreshold, rightThreshold);

        IVirtualPad? pad;
        lock (_padGate)
        {
            pad = _pad;
        }

        if (pad is not null)
        {
            try
            {
                pad.Submit(state, options);
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Falha ao enviar ao controle virtual: {ex.Message}");
            }
        }

        _activity.Update(state, NowTicks);

        bool mute = state.IsPressed(Buttons.Mute);
        if (mute && !_mutePressed)
        {
            MuteButtonPressed?.Invoke(this);
        }

        _mutePressed = mute;

        if (state.IsFullReport && (state.BatteryPercent != _lastBattery || state.BatteryStatus != _lastBatteryStatus))
        {
            _lastBattery = state.BatteryPercent;
            _lastBatteryStatus = state.BatteryStatus;
            Composer.SetBattery(state.BatteryPercent);
            BatteryChanged?.Invoke(this);
        }
    }

    private void OnRumble(byte large, byte small) => Composer.SetGameRumble(large, small);

    // ~30 quadros por segundo para efeitos de luz; parado quando a luz é fixa.
    private const int AnimationIntervalMs = 33;
    private System.Threading.Timer? _animationTimer;
    private bool _animating;

    private void OnComposerChanged()
    {
        Device?.RequestOutputUpdate();
        UpdateAnimationTimer();
    }

    private void UpdateAnimationTimer()
    {
        bool animate = Composer.IsAnimating;
        if (animate == _animating)
        {
            return;
        }

        _animating = animate;
        _animationTimer ??= new System.Threading.Timer(_ => Device?.RequestOutputUpdate());
        _animationTimer.Change(animate ? AnimationIntervalMs : Timeout.Infinite, animate ? AnimationIntervalMs : Timeout.Infinite);
    }

    public void Dispose()
    {
        Composer.Changed -= OnComposerChanged;
        _animationTimer?.Dispose();
        _animationTimer = null;
        IVirtualPad? pad;
        lock (_padGate)
        {
            pad = _pad;
            _pad = null;
        }

        if (pad is not null)
        {
            pad.RumbleRequested -= OnRumble;
            pad.Dispose();
        }

        if (Device is not null)
        {
            Device.StateReceived -= OnState;
            Device.Dispose();
        }
    }
}
