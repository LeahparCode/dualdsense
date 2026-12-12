namespace DualDsense.Core.Protocol;

/// <summary>Botões do DualSense, na mesma ordem de bits do relatório de entrada.</summary>
[Flags]
public enum Buttons : uint
{
    None = 0,
    Square = 1 << 4,
    Cross = 1 << 5,
    Circle = 1 << 6,
    Triangle = 1 << 7,
    L1 = 1 << 8,
    R1 = 1 << 9,
    L2 = 1 << 10,
    R2 = 1 << 11,
    Create = 1 << 12,
    Options = 1 << 13,
    L3 = 1 << 14,
    R3 = 1 << 15,
    PS = 1 << 16,
    Touchpad = 1 << 17,
    Mute = 1 << 18,
    // Botões extras do DualSense Edge
    EdgeFnLeft = 1 << 20,
    EdgeFnRight = 1 << 21,
    EdgeBackLeft = 1 << 22,
    EdgeBackRight = 1 << 23,
}

/// <summary>Direção do direcional (hat switch). Os valores batem com o relatório do controle.</summary>
public enum DPad : byte
{
    Up = 0,
    UpRight = 1,
    Right = 2,
    DownRight = 3,
    Down = 4,
    DownLeft = 5,
    Left = 6,
    UpLeft = 7,
    None = 8,
}

public enum ConnectionType
{
    Usb,
    Bluetooth,
}

public enum BatteryStatus
{
    Discharging,
    Charging,
    Full,
    Unknown,
}

/// <summary>Um ponto de toque no touchpad (1920 x 1080).</summary>
public readonly record struct TouchPoint(bool Active, byte Id, ushort X, ushort Y)
{
    public const int MaxX = 1919;
    public const int MaxY = 1079;
}

/// <summary>Retrato imutável de um relatório de entrada já interpretado.</summary>
public readonly record struct ControllerState
{
    public byte LeftX { get; init; }
    public byte LeftY { get; init; }
    public byte RightX { get; init; }
    public byte RightY { get; init; }
    public byte L2 { get; init; }
    public byte R2 { get; init; }
    public Buttons Buttons { get; init; }
    public DPad DPad { get; init; }

    /// <summary>Byte cru dos botões 0 a 2, útil para repassar ao DS4 virtual.</summary>
    public byte RawButtons0 { get; init; }
    public byte RawButtons1 { get; init; }
    public byte RawButtons2 { get; init; }

    public short GyroX { get; init; }
    public short GyroY { get; init; }
    public short GyroZ { get; init; }
    public short AccelX { get; init; }
    public short AccelY { get; init; }
    public short AccelZ { get; init; }
    public uint SensorTimestamp { get; init; }

    public TouchPoint Touch1 { get; init; }
    public TouchPoint Touch2 { get; init; }

    /// <summary>Carga de 0 a 100. É -1 quando o relatório não traz bateria (Bluetooth simples).</summary>
    public int BatteryPercent { get; init; }
    public BatteryStatus BatteryStatus { get; init; }
    public bool HeadphonesConnected { get; init; }

    /// <summary>Verdadeiro se o relatório completo foi lido (sensores, toque e bateria disponíveis).</summary>
    public bool IsFullReport { get; init; }

    public bool IsPressed(Buttons button) => (Buttons & button) == button;

    public static ControllerState Neutral => new()
    {
        LeftX = 128,
        LeftY = 128,
        RightX = 128,
        RightY = 128,
        DPad = DPad.None,
        RawButtons0 = (byte)DPad.None,
        BatteryPercent = -1,
        BatteryStatus = BatteryStatus.Unknown,
    };
}
