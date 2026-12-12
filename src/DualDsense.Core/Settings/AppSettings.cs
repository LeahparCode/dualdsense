using DualDsense.Core.Emulation;
using DualDsense.Core.Protocol;
using DualDsense.Core.Triggers;

namespace DualDsense.Core.Settings;

/// <summary>Um perfil: tudo o que muda de jogo para jogo.</summary>
public sealed record Profile
{
    public string Name { get; init; } = "Padrão";

    public TriggerConfig LeftTrigger { get; init; } = TriggerConfig.Normal;
    public TriggerConfig RightTrigger { get; init; } = TriggerConfig.Normal;

    /// <summary>Cor da barra de luz em hexadecimal, ex.: "#0070F3".</summary>
    public string LightColor { get; init; } = "#2F6BFF";

    /// <summary>A barra de luz mostra a bateria (verde → vermelho) em vez da cor escolhida.</summary>
    public bool LightShowsBattery { get; init; }

    /// <summary>Jogador 1 a 4, 5 = todos acesos, 0 = apagados.</summary>
    public int PlayerNumber { get; init; } = 1;
    public LedBrightness LedBrightness { get; init; } = LedBrightness.High;
    public MicLedMode MicLed { get; init; } = MicLedMode.Off;

    public EmulationMode Emulation { get; init; } = EmulationMode.Xbox360;

    /// <summary>Zona morta dos analógicos, de 0 a 0,5.</summary>
    public double LeftDeadzone { get; init; } = 0.05;
    public double RightDeadzone { get; init; } = 0.05;

    /// <summary>Intensidade da vibração vinda dos jogos, de 0 a 100 %.</summary>
    public int RumbleIntensity { get; init; } = 100;

    /// <summary>Repassa o botão de microfone ao controle virtual.</summary>
    public bool MapMuteButton { get; init; }

    public EmulationOptions ToEmulationOptions(byte leftThreshold = 0, byte rightThreshold = 0) => new()
    {
        LeftDeadzone = Math.Clamp(LeftDeadzone, 0, 0.5),
        RightDeadzone = Math.Clamp(RightDeadzone, 0, 0.5),
        LeftTriggerThreshold = leftThreshold,
        RightTriggerThreshold = rightThreshold,
        MapMuteButton = MapMuteButton,
    };
}

/// <summary>Configurações gerais do aplicativo, salvas em %APPDATA%\DualDsense\settings.json.</summary>
public sealed record AppSettings
{
    public int SchemaVersion { get; init; } = 1;

    public List<Profile> Profiles { get; init; } = [new Profile()];
    public string ActiveProfile { get; init; } = "Padrão";

    public bool StartWithWindows { get; init; }
    public bool StartMinimized { get; init; } = true;
    public bool CloseToTray { get; init; } = true;

    /// <summary>Recebe comandos de jogos e mods por UDP (formato DSX).</summary>
    public bool UdpEnabled { get; init; } = true;
    public int UdpPort { get; init; } = GameBridge.UdpProtocol.DefaultPort;

    /// <summary>Grava a porta em C:\Temp\DualSenseX\ para mods feitos para o DualSenseX/DSX nos acharem.</summary>
    public bool DsxCompatibilityFiles { get; init; } = true;

    /// <summary>Esconde o controle real dos jogos com o HidHide (se instalado), deixando só o virtual.</summary>
    public bool HideRealController { get; init; }

    /// <summary>Desliga o controle no Bluetooth depois de N minutos parado. 0 = nunca.</summary>
    public int IdleDisconnectMinutes { get; init; } = 15;

    /// <summary>O botão de microfone do controle liga e desliga o microfone do Windows.</summary>
    public bool MuteButtonControlsWindowsMic { get; init; }

    /// <summary>Avisa quando a bateria chega a este nível (%). 0 = não avisar.</summary>
    public int LowBatteryWarning { get; init; } = 15;

    public Profile GetActiveProfile() =>
        Profiles.FirstOrDefault(p => p.Name == ActiveProfile) ?? Profiles.FirstOrDefault() ?? new Profile();

    /// <summary>Corrige valores inválidos vindos de um arquivo editado à mão ou de versão antiga.</summary>
    public AppSettings Normalize()
    {
        var profiles = Profiles
            .Where(p => p is not null && !string.IsNullOrWhiteSpace(p.Name))
            .GroupBy(p => p.Name.Trim(), StringComparer.OrdinalIgnoreCase)
            .Select(g => g.First() with
            {
                Name = g.Key,
                LeftTrigger = g.First().LeftTrigger ?? TriggerConfig.Normal,
                RightTrigger = g.First().RightTrigger ?? TriggerConfig.Normal,
                LightColor = ColorUtil.TryParseHex(g.First().LightColor, out _) ? g.First().LightColor : "#2F6BFF",
                PlayerNumber = Math.Clamp(g.First().PlayerNumber, 0, 5),
                LeftDeadzone = Math.Clamp(g.First().LeftDeadzone, 0, 0.5),
                RightDeadzone = Math.Clamp(g.First().RightDeadzone, 0, 0.5),
                RumbleIntensity = Math.Clamp(g.First().RumbleIntensity, 0, 100),
            })
            .ToList();

        if (profiles.Count == 0)
        {
            profiles.Add(new Profile());
        }

        string active = profiles.Any(p => p.Name == ActiveProfile) ? ActiveProfile : profiles[0].Name;

        return this with
        {
            Profiles = profiles,
            ActiveProfile = active,
            UdpPort = UdpPort is > 0 and <= 65535 ? UdpPort : GameBridge.UdpProtocol.DefaultPort,
            IdleDisconnectMinutes = Math.Clamp(IdleDisconnectMinutes, 0, 240),
            LowBatteryWarning = Math.Clamp(LowBatteryWarning, 0, 50),
        };
    }
}
