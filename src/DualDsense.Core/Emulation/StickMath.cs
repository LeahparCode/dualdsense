namespace DualDsense.Core.Emulation;

/// <summary>Zona morta radial e conversões de eixo para os controles virtuais.</summary>
public static class StickMath
{
    /// <summary>
    /// Aplica zona morta radial (0-1) a um analógico com eixos de 0 a 255 (centro 128)
    /// e devolve o resultado na mesma escala, reescalando para não perder curso.
    /// </summary>
    public static (byte X, byte Y) ApplyDeadzone(byte x, byte y, double deadzone)
    {
        if (deadzone <= 0)
        {
            return (x, y);
        }

        double dx = (x - 127.5) / 127.5;
        double dy = (y - 127.5) / 127.5;
        double magnitude = Math.Sqrt(dx * dx + dy * dy);
        deadzone = Math.Min(deadzone, 0.95);
        if (magnitude <= deadzone)
        {
            return (128, 128);
        }

        double scaled = Math.Min((magnitude - deadzone) / (1 - deadzone), 1.0) / magnitude;
        return (ToByte(dx * scaled), ToByte(dy * scaled));
    }

    /// <summary>Converte eixo 0-255 para o formato do Xbox 360 (-32768 a 32767), invertendo se pedido.</summary>
    public static short ToXboxAxis(byte value, bool invert)
    {
        int centered = value - 128;              // -128 .. 127
        int scaled = centered < 0 ? centered * 256 : centered * 32767 / 127;
        if (invert)
        {
            scaled = -scaled - 1;
        }

        return (short)Math.Clamp(scaled, short.MinValue, short.MaxValue);
    }

    /// <summary>Aplica o limiar de acionamento ao gatilho analógico: abaixo dele, vale zero.</summary>
    public static byte ApplyTriggerThreshold(byte value, byte threshold) => value < threshold ? (byte)0 : value;

    private static byte ToByte(double normalized) =>
        (byte)Math.Clamp((int)Math.Round(normalized * 127.5 + 127.5), 0, 255);
}
