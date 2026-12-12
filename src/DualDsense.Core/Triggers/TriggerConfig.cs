using System.Text.Json.Serialization;

namespace DualDsense.Core.Triggers;

/// <summary>
/// Configuração de um gatilho: um modo e seus parâmetros, no mesmo formato da interface de jogos.
/// É o que fica salvo no perfil e o que chega dos jogos.
/// </summary>
public sealed record TriggerConfig
{
    public TriggerMode Mode { get; init; } = TriggerMode.Normal;

    /// <summary>Usado só com <see cref="TriggerMode.CustomTriggerValue"/>.</summary>
    public CustomTriggerMode CustomMode { get; init; } = CustomTriggerMode.Off;

    /// <summary>Parâmetros do modo (ex.: Resistance = [início, força]). Ver <see cref="TriggerModeInfo"/>.</summary>
    public double[] Parameters { get; init; } = [];

    public static TriggerConfig Normal { get; } = new();

    public static TriggerConfig Of(TriggerMode mode, params double[] parameters) => new() { Mode = mode, Parameters = parameters };

    [JsonIgnore]
    public TriggerEffect Effect => TriggerEffectMapper.ToEffect(this);

    public bool Equals(TriggerConfig? other) =>
        other is not null && Mode == other.Mode && CustomMode == other.CustomMode && Parameters.AsSpan().SequenceEqual(other.Parameters);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Mode);
        hash.Add(CustomMode);
        foreach (double p in Parameters)
        {
            hash.Add(p);
        }

        return hash.ToHashCode();
    }
}
