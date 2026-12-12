using DualDsense.Core.GameBridge;
using DualDsense.Core.Protocol;
using DualDsense.Core.Settings;
using DualDsense.Core.Triggers;

namespace DualDsense.Core.Control;

/// <summary>
/// Junta as camadas que decidem o que o controle mostra, nesta ordem de prioridade:
/// teste manual na interface &gt; comandos do jogo &gt; perfil do usuário. A vibração vem do controle virtual.
/// É seguro para várias threads.
/// </summary>
public sealed class OutputComposer
{
    private readonly object _gate = new();

    private Profile _profile = new();
    private int _batteryPercent = -1;

    // Camada do jogo: nulo = usa o perfil.
    private TriggerConfig? _gameLeft;
    private TriggerConfig? _gameRight;
    private Rgb? _gameLight;
    private byte? _gamePlayerLeds;
    private MicLedMode? _gameMic;
    private byte _leftThreshold;
    private byte _rightThreshold;

    // Camada de teste da interface.
    private byte _testRumbleLeft;
    private byte _testRumbleRight;

    private byte _gameRumbleLeft;
    private byte _gameRumbleRight;
    private MicLedMode? _micOverride;

    /// <summary>Disparado quando o resultado pode ter mudado.</summary>
    public event Action? Changed;

    public bool GameHasControl
    {
        get
        {
            lock (_gate)
            {
                return _gameLeft is not null || _gameRight is not null || _gameLight is not null ||
                       _gamePlayerLeds is not null || _gameMic is not null;
            }
        }
    }

    public (byte Left, byte Right) TriggerThresholds
    {
        get
        {
            lock (_gate)
            {
                return (_leftThreshold, _rightThreshold);
            }
        }
    }

    public void SetProfile(Profile profile)
    {
        lock (_gate)
        {
            _profile = profile;
        }

        Changed?.Invoke();
    }

    public void SetBattery(int percent)
    {
        bool changed;
        lock (_gate)
        {
            changed = _batteryPercent != percent;
            _batteryPercent = percent;
        }

        if (changed)
        {
            Changed?.Invoke();
        }
    }

    /// <summary>Vibração pedida pelo jogo através do controle virtual (0-255 em cada motor).</summary>
    public void SetGameRumble(byte large, byte small)
    {
        lock (_gate)
        {
            if (_gameRumbleLeft == large && _gameRumbleRight == small)
            {
                return;
            }

            _gameRumbleLeft = large;
            _gameRumbleRight = small;
        }

        Changed?.Invoke();
    }

    public void SetTestRumble(byte left, byte right)
    {
        lock (_gate)
        {
            _testRumbleLeft = left;
            _testRumbleRight = right;
        }

        Changed?.Invoke();
    }

    /// <summary>Força o LED do microfone (usado quando o botão controla o microfone do Windows).</summary>
    public void SetMicOverride(MicLedMode? mode)
    {
        lock (_gate)
        {
            _micOverride = mode;
        }

        Changed?.Invoke();
    }

    public void Apply(GameCommand command)
    {
        lock (_gate)
        {
            switch (command)
            {
                case TriggerCommand t when t.Side == TriggerSide.Left:
                    _gameLeft = t.Config;
                    break;
                case TriggerCommand t:
                    _gameRight = t.Config;
                    break;
                case TriggerThresholdCommand th when th.Side == TriggerSide.Left:
                    _leftThreshold = th.Threshold;
                    break;
                case TriggerThresholdCommand th:
                    _rightThreshold = th.Threshold;
                    break;
                case LightbarCommand l:
                    _gameLight = new Rgb(l.Red, l.Green, l.Blue);
                    break;
                case PlayerLedCommand p:
                    _gamePlayerLeds = p.Leds;
                    break;
                case MicLedCommand m:
                    _gameMic = m.Mode;
                    break;
                case ResetCommand:
                    ClearGameLayerLocked();
                    break;
            }
        }

        Changed?.Invoke();
    }

    public void ResetGameLayer()
    {
        lock (_gate)
        {
            ClearGameLayerLocked();
        }

        Changed?.Invoke();
    }

    public OutputState Compose()
    {
        lock (_gate)
        {
            var profile = _profile;
            Rgb light;
            if (_gameLight is { } gameLight)
            {
                light = gameLight;
            }
            else if (profile.LightShowsBattery && _batteryPercent >= 0)
            {
                light = ColorUtil.BatteryColor(_batteryPercent);
            }
            else
            {
                light = ColorUtil.ParseHexOrDefault(profile.LightColor, new Rgb(0x2F, 0x6B, 0xFF));
            }

            double rumbleScale = Math.Clamp(profile.RumbleIntensity, 0, 100) / 100.0;
            byte rumbleLeft = Math.Max(_testRumbleLeft, Scale(_gameRumbleLeft, rumbleScale));
            byte rumbleRight = Math.Max(_testRumbleRight, Scale(_gameRumbleRight, rumbleScale));

            return new OutputState
            {
                LeftTrigger = (_gameLeft ?? profile.LeftTrigger).Effect,
                RightTrigger = (_gameRight ?? profile.RightTrigger).Effect,
                LightRed = light.R,
                LightGreen = light.G,
                LightBlue = light.B,
                PlayerLeds = _gamePlayerLeds ?? PlayerLedPatterns.ForPlayer(profile.PlayerNumber),
                PlayerLedBrightness = profile.LedBrightness,
                MicLed = _micOverride ?? _gameMic ?? profile.MicLed,
                RumbleLeft = rumbleLeft,
                RumbleRight = rumbleRight,
            };
        }
    }

    private void ClearGameLayerLocked()
    {
        _gameLeft = null;
        _gameRight = null;
        _gameLight = null;
        _gamePlayerLeds = null;
        _gameMic = null;
        _leftThreshold = 0;
        _rightThreshold = 0;
    }

    private static byte Scale(byte value, double scale) => (byte)Math.Clamp((int)Math.Round(value * scale), 0, 255);
}
