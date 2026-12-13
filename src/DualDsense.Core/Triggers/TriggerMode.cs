namespace DualDsense.Core.Triggers;

/// <summary>
/// Modos de gatilho. Os nomes e números seguem o protocolo dos mods de gatilhos adaptativos para PC
/// (UDP e arquivo de texto), para que mods feitos para ele funcionem sem mudanças.
/// </summary>
public enum TriggerMode
{
    Normal = 0,
    GameCube = 1,
    VerySoft = 2,
    Soft = 3,
    Hard = 4,
    VeryHard = 5,
    Hardest = 6,
    Rigid = 7,
    VibrateTrigger = 8,
    Choppy = 9,
    Medium = 10,
    VibrateTriggerPulse = 11,
    CustomTriggerValue = 12,
    Resistance = 13,
    Bow = 14,
    Galloping = 15,
    SemiAutomaticGun = 16,
    AutomaticGun = 17,
    Machine = 18,
}

/// <summary>Modos crus usados com <see cref="TriggerMode.CustomTriggerValue"/>.</summary>
public enum CustomTriggerMode
{
    Off = 0,
    Rigid = 1,
    RigidA = 2,
    RigidB = 3,
    RigidAB = 4,
    Pulse = 5,
    PulseA = 6,
    PulseB = 7,
    PulseAB = 8,
    VibrateResistance = 9,
    VibrateResistanceA = 10,
    VibrateResistanceB = 11,
    VibrateResistanceAB = 12,
    VibratePulse = 13,
    VibratePulseA = 14,
    VibratePulseB = 15,
    VibratePulseAB = 16,
}

public enum TriggerSide
{
    Left,
    Right,
}
