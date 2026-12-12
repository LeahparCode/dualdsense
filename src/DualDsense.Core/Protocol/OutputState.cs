using DualDsense.Core.Triggers;

namespace DualDsense.Core.Protocol;

public enum MicLedMode : byte
{
    Off = 0,
    On = 1,
    Pulse = 2,
}

public enum LedBrightness : byte
{
    High = 0,
    Medium = 1,
    Low = 2,
}

/// <summary>Tudo o que mandamos para o controle. É imutável: compare com o anterior para saber se precisa reenviar.</summary>
public readonly record struct OutputState
{
    public byte RumbleLeft { get; init; }
    public byte RumbleRight { get; init; }
    public TriggerEffect LeftTrigger { get; init; }
    public TriggerEffect RightTrigger { get; init; }
    public byte LightRed { get; init; }
    public byte LightGreen { get; init; }
    public byte LightBlue { get; init; }

    /// <summary>LEDs de jogador, bits 0 a 4 da esquerda para a direita.</summary>
    public byte PlayerLeds { get; init; }
    public LedBrightness PlayerLedBrightness { get; init; }
    public MicLedMode MicLed { get; init; }

    public static OutputState Default => new()
    {
        LeftTrigger = TriggerEffect.Off,
        RightTrigger = TriggerEffect.Off,
        LightBlue = 255,
        PlayerLeds = PlayerLedPatterns.Player1,
    };
}

/// <summary>Padrões de LEDs de jogador iguais aos do PS5.</summary>
public static class PlayerLedPatterns
{
    public const byte Off = 0x00;
    public const byte Player1 = 0x04; // - - x - -
    public const byte Player2 = 0x0A; // - x - x -
    public const byte Player3 = 0x15; // x - x - x
    public const byte Player4 = 0x1B; // x x - x x
    public const byte All = 0x1F;     // x x x x x

    public static byte ForPlayer(int player) => player switch
    {
        1 => Player1,
        2 => Player2,
        3 => Player3,
        4 => Player4,
        5 => All,
        _ => Off,
    };
}
