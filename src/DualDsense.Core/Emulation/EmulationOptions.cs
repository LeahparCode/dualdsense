namespace DualDsense.Core.Emulation;

public enum EmulationMode
{
    /// <summary>Sem controle virtual: o DualDsense só cuida de gatilhos, luzes e leitura.</summary>
    None,
    Xbox360,
    DualShock4,
}

/// <summary>Ajustes aplicados ao repassar a entrada para o controle virtual.</summary>
public readonly record struct EmulationOptions
{
    public double LeftDeadzone { get; init; }
    public double RightDeadzone { get; init; }
    public byte LeftTriggerThreshold { get; init; }
    public byte RightTriggerThreshold { get; init; }

    /// <summary>Repassa o botão de microfone: vira o clique do touchpad no DS4 e o botão Guide no Xbox 360.</summary>
    public bool MapMuteButton { get; init; }
}
