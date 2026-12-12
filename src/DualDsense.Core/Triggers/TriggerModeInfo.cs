namespace DualDsense.Core.Triggers;

/// <summary>Descrição de um parâmetro de modo, usada para montar a interface e validar valores.</summary>
public sealed record TriggerParameter(string Name, double Min, double Max, double Default, double Step = 1);

/// <summary>Metadados de cada modo: nome em português, descrição e parâmetros.</summary>
public sealed record TriggerModeInfo(TriggerMode Mode, string Name, string Description, IReadOnlyList<TriggerParameter> Parameters)
{
    public static IReadOnlyList<TriggerModeInfo> All { get; } =
    [
        new(TriggerMode.Normal, "Normal", "Sem efeito: o gatilho fica livre.", []),
        new(TriggerMode.Resistance, "Resistência", "Resistência contínua a partir de um ponto do curso.",
        [
            new("Início", 0, 9, 0),
            new("Força", 0, 8, 4),
        ]),
        new(TriggerMode.SemiAutomaticGun, "Arma (semiautomática)", "Resiste e estala ao passar do ponto final, como um gatilho de arma.",
        [
            new("Início", 2, 7, 2),
            new("Fim", 0, 8, 7),
            new("Força", 0, 8, 8),
        ]),
        new(TriggerMode.AutomaticGun, "Arma (automática)", "Vibra a partir de um ponto, como uma rajada.",
        [
            new("Início", 0, 9, 0),
            new("Força", 0, 8, 8),
            new("Frequência (Hz)", 0, 255, 10),
        ]),
        new(TriggerMode.Bow, "Arco", "Fica mais duro até o fim e solta de uma vez.",
        [
            new("Início", 0, 8, 1),
            new("Fim", 0, 8, 4),
            new("Força", 0, 8, 3),
            new("Estalo", 0, 8, 4),
        ]),
        new(TriggerMode.Galloping, "Galope", "Duas batidas por ciclo, como um cavalo galopando.",
        [
            new("Início", 0, 8, 0),
            new("Fim", 0, 9, 9),
            new("Primeiro passo", 0, 6, 2),
            new("Segundo passo", 0, 7, 4),
            new("Frequência (Hz)", 0, 255, 5),
        ]),
        new(TriggerMode.Machine, "Máquina", "Alterna entre duas intensidades de vibração.",
        [
            new("Início", 0, 8, 1),
            new("Fim", 0, 9, 9),
            new("Força A", 0, 7, 7),
            new("Força B", 0, 7, 4),
            new("Frequência (Hz)", 0, 255, 5),
            new("Período (s)", 0, 2, 0.5, 0.1),
        ]),
        new(TriggerMode.VibrateTrigger, "Vibração", "Vibração contínua em todo o curso.",
        [
            new("Intensidade", 0, 255, 30),
        ]),
        new(TriggerMode.VibrateTriggerPulse, "Vibração pulsada", "Pulsos lentos de vibração.", []),
        new(TriggerMode.VerySoft, "Muito suave", "Resistência leve.", []),
        new(TriggerMode.Soft, "Suave", "Resistência leve a média.", []),
        new(TriggerMode.Medium, "Média", "Resistência média.", []),
        new(TriggerMode.Hard, "Dura", "Resistência forte.", []),
        new(TriggerMode.VeryHard, "Muito dura", "Resistência muito forte.", []),
        new(TriggerMode.Hardest, "Máxima", "A resistência mais forte do modo contínuo.", []),
        new(TriggerMode.Rigid, "Travado", "O gatilho quase não se move.", []),
        new(TriggerMode.Choppy, "Serrilhado", "Alterna zonas duras e livres ao longo do curso.", []),
        new(TriggerMode.GameCube, "GameCube", "Curso livre com um clique no final.", []),
        new(TriggerMode.CustomTriggerValue, "Avançado (valores crus)", "Envia o modo e 7 bytes diretamente ao controle.",
        [
            new("Valor 1", 0, 255, 0),
            new("Valor 2", 0, 255, 0),
            new("Valor 3", 0, 255, 0),
            new("Valor 4", 0, 255, 0),
            new("Valor 5", 0, 255, 0),
            new("Valor 6", 0, 255, 0),
            new("Valor 7", 0, 255, 0),
        ]),
    ];

    private static readonly Dictionary<TriggerMode, TriggerModeInfo> ByMode = All.ToDictionary(i => i.Mode);

    public static TriggerModeInfo Get(TriggerMode mode) => ByMode.TryGetValue(mode, out var info) ? info : ByMode[TriggerMode.Normal];

    /// <summary>Configuração deste modo com os valores padrão.</summary>
    public TriggerConfig CreateDefault() => new()
    {
        Mode = Mode,
        Parameters = Parameters.Select(p => p.Default).ToArray(),
    };

    public static string CustomModeName(CustomTriggerMode mode) => mode switch
    {
        CustomTriggerMode.Off => "Desligado",
        CustomTriggerMode.Rigid => "Rigid",
        CustomTriggerMode.RigidA => "Rigid A",
        CustomTriggerMode.RigidB => "Rigid B",
        CustomTriggerMode.RigidAB => "Rigid AB",
        CustomTriggerMode.Pulse => "Pulse",
        CustomTriggerMode.PulseA => "Pulse A",
        CustomTriggerMode.PulseB => "Pulse B",
        CustomTriggerMode.PulseAB => "Pulse AB",
        CustomTriggerMode.VibrateResistance => "VibrateResistance",
        CustomTriggerMode.VibrateResistanceA => "VibrateResistance A",
        CustomTriggerMode.VibrateResistanceB => "VibrateResistance B",
        CustomTriggerMode.VibrateResistanceAB => "VibrateResistance AB",
        CustomTriggerMode.VibratePulse => "Vibrate Pulse",
        CustomTriggerMode.VibratePulseA => "Vibrate Pulse A",
        CustomTriggerMode.VibratePulseB => "Vibrate Pulse B",
        CustomTriggerMode.VibratePulseAB => "Vibrate Pulse AB",
        _ => mode.ToString(),
    };
}
