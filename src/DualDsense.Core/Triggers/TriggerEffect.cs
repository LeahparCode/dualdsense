namespace DualDsense.Core.Triggers;

/// <summary>
/// Os 11 bytes de efeito de um gatilho adaptativo, prontos para o relatório de saída.
/// Os construtores seguem o formato de efeitos documentado publicamente pela comunidade
/// (zonas de 0 a 9 ao longo do curso do gatilho, forças de 1 a 8).
/// </summary>
public readonly struct TriggerEffect : IEquatable<TriggerEffect>
{
    public const int Length = 11;

    // Códigos de modo do firmware.
    public const byte ModeOff = 0x05;
    public const byte ModeFeedback = 0x21;
    public const byte ModeBow = 0x22;
    public const byte ModeGalloping = 0x23;
    public const byte ModeWeapon = 0x25;
    public const byte ModeVibration = 0x26;
    public const byte ModeMachine = 0x27;
    public const byte ModeSimpleRigid = 0x01;
    public const byte ModeSimplePulse = 0x02;

    private readonly ulong _lo; // bytes 0..7
    private readonly uint _hi;  // bytes 8..10

    private TriggerEffect(ReadOnlySpan<byte> bytes)
    {
        Span<byte> tmp = stackalloc byte[12];
        bytes[..Math.Min(bytes.Length, Length)].CopyTo(tmp);
        _lo = BitConverter.ToUInt64(tmp[..8]);
        _hi = BitConverter.ToUInt32(tmp[8..12]);
    }

    public static TriggerEffect Off { get; } = FromBytes([ModeOff]);

    public byte Mode => (byte)(_lo & 0xFF);

    public bool IsOff => Mode == ModeOff || Mode == 0x00;

    public static TriggerEffect FromBytes(ReadOnlySpan<byte> bytes) => new(bytes);

    public void CopyTo(Span<byte> destination)
    {
        Span<byte> tmp = stackalloc byte[12];
        BitConverter.TryWriteBytes(tmp[..8], _lo);
        BitConverter.TryWriteBytes(tmp[8..12], _hi);
        tmp[..Length].CopyTo(destination);
    }

    public byte[] ToArray()
    {
        var result = new byte[Length];
        CopyTo(result);
        return result;
    }

    /// <summary>Resistência contínua a partir de uma posição (0-9), com força de 1 a 8.</summary>
    public static TriggerEffect Feedback(int position, int strength)
    {
        if (position is < 0 or > 9 || strength is < 1 or > 8)
        {
            return Off;
        }

        Span<int> strengths = stackalloc int[10];
        for (int i = position; i < 10; i++)
        {
            strengths[i] = strength;
        }

        return MultiplePositionFeedback(strengths);
    }

    /// <summary>Resistência por zona: 10 forças de 0 (sem resistência) a 8.</summary>
    public static TriggerEffect MultiplePositionFeedback(ReadOnlySpan<int> strengths)
    {
        if (strengths.Length != 10)
        {
            throw new ArgumentException("São necessárias 10 zonas.", nameof(strengths));
        }

        uint forceZones = 0;
        ushort activeZones = 0;
        for (int i = 0; i < 10; i++)
        {
            int s = strengths[i];
            if (s > 0)
            {
                uint force = (uint)((Math.Min(s, 8) - 1) & 0x07);
                forceZones |= force << (3 * i);
                activeZones |= (ushort)(1 << i);
            }
        }

        if (activeZones == 0)
        {
            return Off;
        }

        Span<byte> b = stackalloc byte[Length];
        b[0] = ModeFeedback;
        b[1] = (byte)(activeZones & 0xFF);
        b[2] = (byte)(activeZones >> 8);
        b[3] = (byte)(forceZones & 0xFF);
        b[4] = (byte)((forceZones >> 8) & 0xFF);
        b[5] = (byte)((forceZones >> 16) & 0xFF);
        b[6] = (byte)((forceZones >> 24) & 0xFF);
        return new TriggerEffect(b);
    }

    /// <summary>Resistência que "estala" ao passar do fim, como o gatilho de uma arma (início 2-7, fim até 8).</summary>
    public static TriggerEffect Weapon(int start, int end, int strength)
    {
        if (start is < 2 or > 7 || end <= start || end > 8 || strength is < 1 or > 8)
        {
            return Off;
        }

        ushort zones = (ushort)((1 << start) | (1 << end));
        Span<byte> b = stackalloc byte[Length];
        b[0] = ModeWeapon;
        b[1] = (byte)(zones & 0xFF);
        b[2] = (byte)(zones >> 8);
        b[3] = (byte)(strength - 1);
        return new TriggerEffect(b);
    }

    /// <summary>Vibração a partir de uma posição (0-9), amplitude 1-8 e frequência em Hz (1-255).</summary>
    public static TriggerEffect Vibration(int position, int amplitude, int frequency)
    {
        if (position is < 0 or > 9 || amplitude is < 1 or > 8 || frequency is < 1 or > 255)
        {
            return Off;
        }

        uint amplitudeZones = 0;
        ushort activeZones = 0;
        uint value = (uint)((amplitude - 1) & 0x07);
        for (int i = position; i < 10; i++)
        {
            amplitudeZones |= value << (3 * i);
            activeZones |= (ushort)(1 << i);
        }

        Span<byte> b = stackalloc byte[Length];
        b[0] = ModeVibration;
        b[1] = (byte)(activeZones & 0xFF);
        b[2] = (byte)(activeZones >> 8);
        b[3] = (byte)(amplitudeZones & 0xFF);
        b[4] = (byte)((amplitudeZones >> 8) & 0xFF);
        b[5] = (byte)((amplitudeZones >> 16) & 0xFF);
        b[6] = (byte)((amplitudeZones >> 24) & 0xFF);
        b[9] = (byte)frequency;
        return new TriggerEffect(b);
    }

    /// <summary>Tensão de arco: resiste entre início e fim e solta com força de "estalo".</summary>
    public static TriggerEffect Bow(int start, int end, int strength, int snapForce)
    {
        if (start is < 0 or > 8 || end <= start || end > 8 || strength is < 1 or > 8 || snapForce is < 1 or > 8)
        {
            return Off;
        }

        ushort zones = (ushort)((1 << start) | (1 << end));
        int forcePair = ((strength - 1) & 0x07) | (((snapForce - 1) & 0x07) << 3);
        Span<byte> b = stackalloc byte[Length];
        b[0] = ModeBow;
        b[1] = (byte)(zones & 0xFF);
        b[2] = (byte)(zones >> 8);
        b[3] = (byte)(forcePair & 0xFF);
        b[4] = (byte)(forcePair >> 8);
        return new TriggerEffect(b);
    }

    /// <summary>Galope de cavalo: duas batidas por ciclo, na frequência dada.</summary>
    public static TriggerEffect Galloping(int start, int end, int firstFoot, int secondFoot, int frequency)
    {
        if (start is < 0 or > 8 || end <= start || end > 9 || firstFoot is < 0 or > 6 ||
            secondFoot <= firstFoot || secondFoot > 7 || frequency is < 1 or > 255)
        {
            return Off;
        }

        ushort zones = (ushort)((1 << start) | (1 << end));
        int timeAndRatio = (secondFoot & 0x07) | ((firstFoot & 0x07) << 3);
        Span<byte> b = stackalloc byte[Length];
        b[0] = ModeGalloping;
        b[1] = (byte)(zones & 0xFF);
        b[2] = (byte)(zones >> 8);
        b[3] = (byte)timeAndRatio;
        b[4] = (byte)frequency;
        return new TriggerEffect(b);
    }

    /// <summary>Máquina: alterna entre duas amplitudes (0-7) na frequência e período dados.</summary>
    public static TriggerEffect Machine(int start, int end, int strengthA, int strengthB, int frequency, int period)
    {
        if (start is < 0 or > 8 || end <= start || end > 9 || strengthA is < 0 or > 7 || strengthB is < 0 or > 7 ||
            frequency is < 1 or > 255 || period is < 0 or > 255)
        {
            return Off;
        }

        ushort zones = (ushort)((1 << start) | (1 << end));
        int strengthPair = (strengthA & 0x07) | ((strengthB & 0x07) << 3);
        Span<byte> b = stackalloc byte[Length];
        b[0] = ModeMachine;
        b[1] = (byte)(zones & 0xFF);
        b[2] = (byte)(zones >> 8);
        b[3] = (byte)strengthPair;
        b[4] = (byte)frequency;
        b[5] = (byte)period;
        return new TriggerEffect(b);
    }

    /// <summary>Modo legado "rígido": resistência a partir de <paramref name="start"/> (0-255) com força 0-255.</summary>
    public static TriggerEffect SimpleRigid(int start, int force)
    {
        Span<byte> b = stackalloc byte[Length];
        b[0] = ModeSimpleRigid;
        b[1] = (byte)Math.Clamp(start, 0, 255);
        b[2] = (byte)Math.Clamp(force, 0, 255);
        return new TriggerEffect(b);
    }

    public bool Equals(TriggerEffect other) => _lo == other._lo && (_hi & 0xFFFFFF) == (other._hi & 0xFFFFFF);

    public override bool Equals(object? obj) => obj is TriggerEffect other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(_lo, _hi & 0xFFFFFF);

    public static bool operator ==(TriggerEffect left, TriggerEffect right) => left.Equals(right);

    public static bool operator !=(TriggerEffect left, TriggerEffect right) => !left.Equals(right);

    public override string ToString() => Convert.ToHexString(ToArray());
}
