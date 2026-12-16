using DualDsense.Core.Emulation;
using DualDsense.Core.Protocol;
using DualDsense.Core.Triggers;

namespace DualDsense.Core.Settings;

/// <summary>Um perfil: tudo o que muda de jogo para jogo.</summary>
public sealed record Profile
{
    public string Name { get; set; } = "Padrão";

    public TriggerConfig LeftTrigger { get; set; } = TriggerConfig.Normal;
    public TriggerConfig RightTrigger { get; set; } = TriggerConfig.Normal;

    /// <summary>Cor da barra de luz em hexadecimal, ex.: "#0070F3".</summary>
    public string LightColor { get; set; } = "#2F6BFF";

    /// <summary>Efeito da barra de luz.</summary>
    public LightEffect LightEffect { get; set; } = LightEffect.Static;

    /// <summary>Segunda cor, usada pelo efeito "Alternar duas cores".</summary>
    public string LightColor2 { get; set; } = "#FF3B5C";

    /// <summary>Velocidade dos efeitos animados, de 1 (lento) a 10 (rápido).</summary>
    public int LightSpeed { get; set; } = 4;

    /// <summary>Brilho da barra de luz, de 5 a 100 %.</summary>
    public int LightBrightness { get; set; } = 100;

    /// <summary>
    /// Versões até a 1.0.4 guardavam "mostrar bateria" aqui. Ao carregar, vira <see cref="LightEffect.Battery"/>.
    /// </summary>
    public bool LightShowsBattery { get; set; }

    public Rgb PrimaryColor => ColorUtil.ParseHexOrDefault(LightColor, new Rgb(0x2F, 0x6B, 0xFF));

    public Rgb SecondaryColor => ColorUtil.ParseHexOrDefault(LightColor2, new Rgb(0xFF, 0x3B, 0x5C));

    /// <summary>Cor que a barra de luz deve ter agora (para o controle e para a prévia na tela).</summary>
    public Rgb LightColorAt(long nowMs, int batteryPercent) =>
        LightEffects.Compute(LightEffect, PrimaryColor, SecondaryColor, LightSpeed, LightBrightness, batteryPercent, nowMs);

    /// <summary>Jogador 1 a 4, 5 = todos acesos, 0 = apagados.</summary>
    public int PlayerNumber { get; set; } = AutoPlayerNumber;

    /// <summary>Valor de <see cref="PlayerNumber"/> que faz os LEDs mostrarem o número do controle (1, 2, 3...).</summary>
    public const int AutoPlayerNumber = -1;
    public LedBrightness LedBrightness { get; set; } = LedBrightness.High;
    public MicLedMode MicLed { get; set; } = MicLedMode.Off;

    public EmulationMode Emulation { get; set; } = EmulationMode.Xbox360;

    /// <summary>Zona morta dos analógicos, de 0 a 0,5.</summary>
    public double LeftDeadzone { get; set; } = 0.05;
    public double RightDeadzone { get; set; } = 0.05;

    /// <summary>Intensidade da vibração vinda dos jogos, de 0 a 100 %.</summary>
    public int RumbleIntensity { get; set; } = 100;

    /// <summary>Repassa o botão de microfone ao controle virtual.</summary>
    public bool MapMuteButton { get; set; }

    /// <summary>Gera vibração a partir do som do PC (háptica no DualSense por USB, motores nos outros casos).</summary>
    public bool AudioHaptics { get; set; }

    /// <summary>Intensidade da vibração pelo som, de 10 a 200 %.</summary>
    public int AudioHapticsIntensity { get; set; } = 100;

    /// <summary>Só o som abaixo desta frequência (Hz) vira vibração: valores baixos = só explosões e graves.</summary>
    public int AudioHapticsCutoff { get; set; } = 180;

    /// <summary>Volume do som repassado ao alto-falante do DualSense por USB (0 = desligado).</summary>
    public int ControllerSpeakerVolume { get; set; }

    public EmulationOptions ToEmulationOptions(byte leftThreshold = 0, byte rightThreshold = 0) => new()
    {
        LeftDeadzone = Math.Clamp(LeftDeadzone, 0, 0.5),
        RightDeadzone = Math.Clamp(RightDeadzone, 0, 0.5),
        LeftTriggerThreshold = leftThreshold,
        RightTriggerThreshold = rightThreshold,
        MapMuteButton = MapMuteButton,
    };
}

public enum AppTheme
{
    Dark,
    Light,
}

/// <summary>Configurações gerais do aplicativo, salvas em %APPDATA%\DualDsense\settings.json.</summary>
public sealed record AppSettings
{
    public int SchemaVersion { get; set; } = CurrentSchema;

    /// <summary>2: aviso de bateria fraca passou de 15% para 10%. 3: LEDs de jogador automáticos por padrão.</summary>
    public const int CurrentSchema = 3;

    /// <summary>Tema da interface.</summary>
    public AppTheme Theme { get; set; } = AppTheme.Dark;

    public List<Profile> Profiles { get; set; } = [new Profile()];
    public string ActiveProfile { get; set; } = "Padrão";

    public bool StartWithWindows { get; set; }
    public bool StartMinimized { get; set; } = true;
    public bool CloseToTray { get; set; } = true;

    /// <summary>Recebe comandos de jogos e mods por UDP.</summary>
    public bool UdpEnabled { get; set; } = true;
    public int UdpPort { get; set; } = GameBridge.UdpProtocol.DefaultPort;

    /// <summary>Grava a porta no arquivo em C:\Temp onde os mods de gatilhos a procuram.</summary>
    public bool ModPortFile { get; set; } = true;

    /// <summary>Esconde o controle real dos jogos com o HidHide (se instalado), deixando só o virtual.</summary>
    public bool HideRealController { get; set; }

    /// <summary>Desliga o controle no Bluetooth depois de N minutos parado. 0 = nunca.</summary>
    public int IdleDisconnectMinutes { get; set; } = 15;

    /// <summary>O botão de microfone do controle liga e desliga o microfone do Windows.</summary>
    public bool MuteButtonControlsWindowsMic { get; set; }

    /// <summary>Mostra o aviso "Controle conectado" (estilo conquista) no centro inferior da tela.</summary>
    public bool ShowConnectToast { get; set; } = true;

    /// <summary>Avisa quando a bateria chega a este nível (%). 0 = não avisar.</summary>
    public int LowBatteryWarning { get; set; } = 10;

    /// <summary>Procura versões novas do DualDsense ao abrir e a cada poucas horas.</summary>
    public bool CheckForUpdates { get; set; } = true;

    public Profile GetActiveProfile() =>
        Profiles.FirstOrDefault(p => p.Name == ActiveProfile) ?? Profiles.FirstOrDefault() ?? new Profile();

    /// <summary>
    /// Corrige valores inválidos ou ausentes vindos de um arquivo editado à mão, parcial ou de versão antiga.
    /// O leitor de JSON pode deixar listas e textos nulos quando a chave falta, então nada aqui supõe o contrário.
    /// </summary>
    public AppSettings Normalize()
    {
        var defaults = new Profile();
        var profiles = (Profiles ?? [])
            .Where(p => p is not null && !string.IsNullOrWhiteSpace(p.Name))
            .GroupBy(p => p.Name.Trim(), StringComparer.OrdinalIgnoreCase)
            .Select(g => NormalizeProfile(g.First(), g.Key, defaults, SchemaVersion))
            .ToList();

        if (profiles.Count == 0)
        {
            profiles.Add(defaults);
        }

        string active = profiles.FirstOrDefault(p => string.Equals(p.Name, ActiveProfile?.Trim(), StringComparison.OrdinalIgnoreCase))?.Name
            ?? profiles[0].Name;

        return this with
        {
            Profiles = profiles,
            ActiveProfile = active,
            UdpPort = UdpPort is > 0 and <= 65535 ? UdpPort : GameBridge.UdpProtocol.DefaultPort,
            IdleDisconnectMinutes = Math.Clamp(IdleDisconnectMinutes, 0, 240),
            // Quem estava com o padrão antigo (15%) passa para o novo (10%).
            LowBatteryWarning = SchemaVersion < 2 && LowBatteryWarning == 15 ? 10 : Math.Clamp(LowBatteryWarning, 0, 50),
            SchemaVersion = CurrentSchema,
            Theme = Enum.IsDefined(Theme) ? Theme : AppTheme.Dark,
        };
    }

    private static Profile NormalizeProfile(Profile p, string name, Profile defaults, int schema) => p with
    {
        Name = name,
        LeftTrigger = NormalizeTrigger(p.LeftTrigger),
        RightTrigger = NormalizeTrigger(p.RightTrigger),
        LightColor = ColorUtil.TryParseHex(p.LightColor, out var color) ? color.ToHex() : defaults.LightColor,
        // "Jogador 1" era o padrão até o esquema 3: quem não mudou passa para o automático.
        PlayerNumber = schema < 3 && p.PlayerNumber == 1 ? Profile.AutoPlayerNumber : Math.Clamp(p.PlayerNumber, Profile.AutoPlayerNumber, 5),
        LedBrightness = Enum.IsDefined(p.LedBrightness) ? p.LedBrightness : defaults.LedBrightness,
        MicLed = Enum.IsDefined(p.MicLed) ? p.MicLed : defaults.MicLed,
        Emulation = Enum.IsDefined(p.Emulation) ? p.Emulation : defaults.Emulation,
        LeftDeadzone = double.IsFinite(p.LeftDeadzone) ? Math.Clamp(p.LeftDeadzone, 0, 0.5) : defaults.LeftDeadzone,
        RightDeadzone = double.IsFinite(p.RightDeadzone) ? Math.Clamp(p.RightDeadzone, 0, 0.5) : defaults.RightDeadzone,
        RumbleIntensity = Math.Clamp(p.RumbleIntensity, 0, 100),
        AudioHapticsIntensity = Math.Clamp(p.AudioHapticsIntensity, 10, 200),
        AudioHapticsCutoff = Math.Clamp(p.AudioHapticsCutoff, 40, 800),
        ControllerSpeakerVolume = Math.Clamp(p.ControllerSpeakerVolume, 0, 100),
        LightColor2 = ColorUtil.TryParseHex(p.LightColor2, out var color2) ? color2.ToHex() : defaults.LightColor2,
        LightEffect = p.LightShowsBattery && p.LightEffect == LightEffect.Static
            ? LightEffect.Battery
            : Enum.IsDefined(p.LightEffect) ? p.LightEffect : defaults.LightEffect,
        LightShowsBattery = false,
        LightSpeed = Math.Clamp(p.LightSpeed, LightEffects.MinSpeed, LightEffects.MaxSpeed),
        LightBrightness = Math.Clamp(p.LightBrightness, 5, 100),
    };

    private static TriggerConfig NormalizeTrigger(TriggerConfig? config)
    {
        if (config is null || !Enum.IsDefined(config.Mode))
        {
            return TriggerConfig.Normal;
        }

        return config with
        {
            CustomMode = Enum.IsDefined(config.CustomMode) ? config.CustomMode : CustomTriggerMode.Off,
            Parameters = config.Parameters ?? [],
        };
    }
}
