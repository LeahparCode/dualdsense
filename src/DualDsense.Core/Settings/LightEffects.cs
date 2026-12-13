namespace DualDsense.Core.Settings;

/// <summary>Efeitos da barra de luz.</summary>
public enum LightEffect
{
    /// <summary>Uma cor fixa.</summary>
    Static,

    /// <summary>Passa por todas as cores do arco-íris.</summary>
    Rainbow,

    /// <summary>A cor escolhida acende e apaga devagar, como respiração.</summary>
    Breathing,

    /// <summary>Alterna suavemente entre duas cores.</summary>
    TwoColors,

    /// <summary>Pisca a cor escolhida.</summary>
    Strobe,

    /// <summary>Mostra o nível da bateria: verde cheia, vermelha vazia.</summary>
    Battery,
}

/// <summary>
/// Calcula a cor da barra de luz em um instante. Funções puras: recebem o tempo em milissegundos,
/// então dá para testar e para desenhar uma prévia na interface com o mesmo resultado do controle.
/// </summary>
public static class LightEffects
{
    public const int MinSpeed = 1;
    public const int MaxSpeed = 10;

    public static bool IsAnimated(LightEffect effect) =>
        effect is LightEffect.Rainbow or LightEffect.Breathing or LightEffect.TwoColors or LightEffect.Strobe;

    /// <summary>Duração de um ciclo: velocidade 1 = 12 s, velocidade 10 = 0,6 s.</summary>
    public static double PeriodMs(int speed)
    {
        double t = (Math.Clamp(speed, MinSpeed, MaxSpeed) - MinSpeed) / (double)(MaxSpeed - MinSpeed);
        // Curva exponencial: as velocidades baixas ficam bem lentas e as altas, rápidas.
        return 12000 * Math.Pow(600.0 / 12000, t);
    }

    public static Rgb Compute(LightEffect effect, Rgb color1, Rgb color2, int speed, int brightnessPercent, int batteryPercent, long nowMs)
    {
        double period = PeriodMs(speed);
        double phase = (nowMs % (long)Math.Max(1, period)) / period; // 0..1

        Rgb raw = effect switch
        {
            LightEffect.Rainbow => FromHue(phase * 360),
            LightEffect.Breathing => Scale(color1, 0.08 + 0.92 * (0.5 - 0.5 * Math.Cos(2 * Math.PI * phase))),
            LightEffect.TwoColors => Mix(color1, color2, 0.5 - 0.5 * Math.Cos(2 * Math.PI * phase)),
            LightEffect.Strobe => phase < 0.5 ? color1 : new Rgb(0, 0, 0),
            LightEffect.Battery => batteryPercent >= 0 ? ColorUtil.BatteryColor(batteryPercent) : color1,
            _ => color1,
        };

        return Scale(raw, Math.Clamp(brightnessPercent, 0, 100) / 100.0);
    }

    public static Rgb FromHue(double hue)
    {
        hue = ((hue % 360) + 360) % 360;
        double x = 1 - Math.Abs(hue / 60 % 2 - 1);
        (double r, double g, double b) = (int)(hue / 60) switch
        {
            0 => (1.0, x, 0.0),
            1 => (x, 1.0, 0.0),
            2 => (0.0, 1.0, x),
            3 => (0.0, x, 1.0),
            4 => (x, 0.0, 1.0),
            _ => (1.0, 0.0, x),
        };

        return new Rgb(ToByte(r * 255), ToByte(g * 255), ToByte(b * 255));
    }

    public static Rgb Mix(Rgb a, Rgb b, double t)
    {
        t = Math.Clamp(t, 0, 1);
        return new Rgb(ToByte(a.R + (b.R - a.R) * t), ToByte(a.G + (b.G - a.G) * t), ToByte(a.B + (b.B - a.B) * t));
    }

    public static Rgb Scale(Rgb c, double factor)
    {
        factor = Math.Clamp(factor, 0, 1);
        return new Rgb(ToByte(c.R * factor), ToByte(c.G * factor), ToByte(c.B * factor));
    }

    private static byte ToByte(double v) => (byte)Math.Clamp((int)Math.Round(v), 0, 255);
}
