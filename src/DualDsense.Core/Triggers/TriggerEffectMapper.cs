namespace DualDsense.Core.Triggers;

/// <summary>
/// Converte um <see cref="TriggerConfig"/> (modo + parâmetros no formato da interface de jogos)
/// nos bytes do efeito. Valores fora da faixa são ajustados em vez de rejeitados, porque mods
/// costumam mandar valores aproximados.
/// </summary>
public static class TriggerEffectMapper
{
    public static TriggerEffect ToEffect(TriggerConfig config)
    {
        var p = config.Parameters;
        return config.Mode switch
        {
            TriggerMode.Normal => TriggerEffect.Off,
            TriggerMode.VerySoft => TriggerEffect.Feedback(0, 1),
            TriggerMode.Soft => TriggerEffect.Feedback(0, 2),
            TriggerMode.Medium => TriggerEffect.Feedback(0, 4),
            TriggerMode.Hard => TriggerEffect.Feedback(0, 5),
            TriggerMode.VeryHard => TriggerEffect.Feedback(0, 6),
            TriggerMode.Hardest => TriggerEffect.Feedback(0, 8),
            TriggerMode.Rigid => TriggerEffect.SimpleRigid(0, 255),
            TriggerMode.GameCube => TriggerEffect.Weapon(6, 8, 8),
            TriggerMode.Choppy => TriggerEffect.MultiplePositionFeedback([0, 6, 0, 6, 0, 6, 0, 6, 0, 6]),
            TriggerMode.VibrateTrigger => Vibrate(Get(p, 0, 30)),
            TriggerMode.VibrateTriggerPulse => TriggerEffect.Machine(1, 9, 7, 0, 6, 2),
            TriggerMode.CustomTriggerValue => Custom(config.CustomMode, p),
            TriggerMode.Resistance => Resistance(p),
            TriggerMode.Bow => Bow(p),
            TriggerMode.Galloping => Galloping(p),
            TriggerMode.SemiAutomaticGun => SemiAutomatic(p),
            TriggerMode.AutomaticGun => Automatic(p),
            TriggerMode.Machine => Machine(p),
            _ => TriggerEffect.Off,
        };
    }

    private static TriggerEffect Vibrate(int intensity) =>
        intensity <= 0 ? TriggerEffect.Off : TriggerEffect.Vibration(0, 8, Math.Clamp(intensity, 1, 255));

    private static TriggerEffect Resistance(double[] p)
    {
        int start = Clamp(Get(p, 0, 0), 0, 9);
        int force = Clamp(Get(p, 1, 4), 0, 8);
        return TriggerEffect.Feedback(start, force);
    }

    private static TriggerEffect Bow(double[] p)
    {
        int start = Clamp(Get(p, 0, 1), 0, 7);
        int end = Clamp(Get(p, 1, 4), start + 1, 8);
        int force = Clamp(Get(p, 2, 3), 0, 8);
        int snap = Clamp(Get(p, 3, 4), 1, 8);
        return force == 0 ? TriggerEffect.Off : TriggerEffect.Bow(start, end, force, snap);
    }

    private static TriggerEffect Galloping(double[] p)
    {
        int start = Clamp(Get(p, 0, 0), 0, 8);
        int end = Clamp(Get(p, 1, 9), start + 1, 9);
        int first = Clamp(Get(p, 2, 2), 0, 6);
        int second = Clamp(Get(p, 3, 4), first + 1, 7);
        int frequency = Clamp(Get(p, 4, 5), 0, 255);
        return frequency == 0 ? TriggerEffect.Off : TriggerEffect.Galloping(start, end, first, second, frequency);
    }

    private static TriggerEffect SemiAutomatic(double[] p)
    {
        int start = Clamp(Get(p, 0, 2), 2, 7);
        int end = Clamp(Get(p, 1, 7), start + 1, 8);
        int force = Clamp(Get(p, 2, 8), 0, 8);
        return force == 0 ? TriggerEffect.Off : TriggerEffect.Weapon(start, end, force);
    }

    private static TriggerEffect Automatic(double[] p)
    {
        int start = Clamp(Get(p, 0, 0), 0, 9);
        int strength = Clamp(Get(p, 1, 8), 0, 8);
        int frequency = Clamp(Get(p, 2, 10), 0, 255);
        return strength == 0 || frequency == 0 ? TriggerEffect.Off : TriggerEffect.Vibration(start, strength, frequency);
    }

    private static TriggerEffect Machine(double[] p)
    {
        int start = Clamp(Get(p, 0, 1), 0, 8);
        int end = Clamp(Get(p, 1, 9), start + 1, 9);
        int a = Clamp(Get(p, 2, 7), 0, 7);
        int b = Clamp(Get(p, 3, 4), 0, 7);
        int frequency = Clamp(Get(p, 4, 5), 0, 255);
        double periodSeconds = p.Length > 5 ? p[5] : 0.5;
        int period = Clamp((int)Math.Round(periodSeconds * 10), 0, 255);
        return frequency == 0 ? TriggerEffect.Off : TriggerEffect.Machine(start, end, a, b, frequency, period);
    }

    private static TriggerEffect Custom(CustomTriggerMode mode, double[] p)
    {
        if (mode == CustomTriggerMode.Off)
        {
            return TriggerEffect.Off;
        }

        Span<byte> bytes = stackalloc byte[TriggerEffect.Length];
        bytes[0] = CustomModeByte(mode);
        for (int i = 0; i < 7; i++)
        {
            bytes[i + 1] = (byte)Clamp(Get(p, i, 0), 0, 255);
        }

        return TriggerEffect.FromBytes(bytes);
    }

    /// <summary>
    /// Byte de modo dos efeitos "crus". Rigid/Pulse com variações A (0x20) e B (0x04) seguem
    /// o formato conhecido do firmware. As variações "Vibrate" não têm documentação pública:
    /// usamos o equivalente Rigid/Pulse, que é o comportamento mais próximo.
    /// </summary>
    internal static byte CustomModeByte(CustomTriggerMode mode) => mode switch
    {
        CustomTriggerMode.Rigid or CustomTriggerMode.VibrateResistance => 0x01,
        CustomTriggerMode.RigidA or CustomTriggerMode.VibrateResistanceA => 0x01 | 0x20,
        CustomTriggerMode.RigidB or CustomTriggerMode.VibrateResistanceB => 0x01 | 0x04,
        CustomTriggerMode.RigidAB or CustomTriggerMode.VibrateResistanceAB => 0x01 | 0x20 | 0x04,
        CustomTriggerMode.Pulse or CustomTriggerMode.VibratePulse => 0x02,
        CustomTriggerMode.PulseA or CustomTriggerMode.VibratePulseA => 0x02 | 0x20,
        CustomTriggerMode.PulseB or CustomTriggerMode.VibratePulseB => 0x02 | 0x04,
        CustomTriggerMode.PulseAB or CustomTriggerMode.VibratePulseAB => 0x02 | 0x20 | 0x04,
        _ => 0x00,
    };

    private static int Get(double[] p, int index, int fallback) =>
        index < p.Length && double.IsFinite(p[index]) ? (int)Math.Round(p[index]) : fallback;

    private static int Clamp(int value, int min, int max) => max < min ? min : Math.Clamp(value, min, max);
}
