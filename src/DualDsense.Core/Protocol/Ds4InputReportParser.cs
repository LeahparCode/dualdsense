using System.Buffers.Binary;

namespace DualDsense.Core.Protocol;

/// <summary>
/// Interpreta relatórios de entrada do DualShock 4: USB 0x01 (64 bytes), Bluetooth completo 0x11
/// (dados a partir do byte 3) e Bluetooth simples 0x01 (antes de ativar o modo completo).
/// Layout igual ao do driver hid-playstation do Linux.
/// </summary>
public static class Ds4InputReportParser
{
    public const byte UsbInputReportId = 0x01;
    public const byte BtInputReportId = 0x11;
    public const int UsbInputReportSize = 64;
    public const int BtInputReportSize = 78;

    // Bloco comum (32 bytes) e, depois dele, os pacotes de toque.
    private const int OffButtons0 = 4;
    private const int OffButtons1 = 5;
    private const int OffButtons2 = 6;
    private const int OffL2 = 7;
    private const int OffR2 = 8;
    private const int OffTimestamp = 9;
    private const int OffGyro = 12;
    private const int OffAccel = 18;
    private const int OffStatus = 29;
    private const int CommonLength = 32;
    private const int OffTouch1 = 34; // depois do número de pacotes (32) e do contador do pacote (33)
    private const int OffTouch2 = 38;
    private const int FullLength = 42;

    private const byte StatusBatteryMask = 0x0F;
    private const byte StatusCable = 0x10;

    public static bool TryParse(ReadOnlySpan<byte> report, ConnectionType connection, out ControllerState state)
    {
        state = default;
        if (report.IsEmpty)
        {
            return false;
        }

        byte id = report[0];
        if (connection == ConnectionType.Usb)
        {
            if (id != UsbInputReportId || report.Length < 1 + FullLength)
            {
                return false;
            }

            state = ParseFull(report.Slice(1, FullLength));
            return true;
        }

        if (id == BtInputReportId && report.Length >= 3 + FullLength)
        {
            state = ParseFull(report.Slice(3, FullLength));
            return true;
        }

        if (id == UsbInputReportId && report.Length >= 10)
        {
            state = ParseSimple(report.Slice(1));
            return true;
        }

        return false;
    }

    private static ControllerState ParseFull(ReadOnlySpan<byte> d)
    {
        byte b0 = d[OffButtons0];
        byte b1 = d[OffButtons1];
        // Os 6 bits de cima do byte 2 são um contador de quadros, não botões.
        byte b2 = (byte)(d[OffButtons2] & 0x03);

        byte status = d[OffStatus];
        int level = status & StatusBatteryMask;
        bool cable = (status & StatusCable) != 0;
        BatteryStatus batteryStatus;
        int percent;
        if (cable)
        {
            // No cabo: 0-9 carregando, 10 cheio, 11 = carga terminada/sem bateria.
            batteryStatus = level < 10 ? BatteryStatus.Charging : BatteryStatus.Full;
            percent = level < 10 ? level * 10 + 5 : 100;
        }
        else
        {
            batteryStatus = BatteryStatus.Discharging;
            percent = Math.Min(level * 10 + 5, 100);
        }

        return new ControllerState
        {
            LeftX = d[0],
            LeftY = d[1],
            RightX = d[2],
            RightY = d[3],
            L2 = d[OffL2],
            R2 = d[OffR2],
            RawButtons0 = b0,
            RawButtons1 = b1,
            RawButtons2 = b2,
            DPad = ToDPad(b0),
            Buttons = ToButtons(b0, b1, b2),
            GyroX = BinaryPrimitives.ReadInt16LittleEndian(d.Slice(OffGyro, 2)),
            GyroY = BinaryPrimitives.ReadInt16LittleEndian(d.Slice(OffGyro + 2, 2)),
            GyroZ = BinaryPrimitives.ReadInt16LittleEndian(d.Slice(OffGyro + 4, 2)),
            AccelX = BinaryPrimitives.ReadInt16LittleEndian(d.Slice(OffAccel, 2)),
            AccelY = BinaryPrimitives.ReadInt16LittleEndian(d.Slice(OffAccel + 2, 2)),
            AccelZ = BinaryPrimitives.ReadInt16LittleEndian(d.Slice(OffAccel + 4, 2)),
            // O DS4 conta em unidades de ~5,33 µs (16 bits); convertemos para a escala do DualSense (~0,33 µs).
            SensorTimestamp = (uint)BinaryPrimitives.ReadUInt16LittleEndian(d.Slice(OffTimestamp, 2)) * 16,
            Touch1 = ParseTouch(d.Slice(OffTouch1, 4)),
            Touch2 = ParseTouch(d.Slice(OffTouch2, 4)),
            BatteryPercent = percent,
            BatteryStatus = batteryStatus,
            IsFullReport = true,
        };
    }

    private static ControllerState ParseSimple(ReadOnlySpan<byte> d)
    {
        byte b0 = d[OffButtons0];
        byte b1 = d[OffButtons1];
        byte b2 = (byte)(d[OffButtons2] & 0x03);
        return ControllerState.Neutral with
        {
            LeftX = d[0],
            LeftY = d[1],
            RightX = d[2],
            RightY = d[3],
            L2 = d[OffL2],
            R2 = d[OffR2],
            RawButtons0 = b0,
            RawButtons1 = b1,
            RawButtons2 = b2,
            DPad = ToDPad(b0),
            Buttons = ToButtons(b0, b1, b2),
            IsFullReport = false,
        };
    }

    /// <summary>Touchpad do DS4: 1920 x 942. Convertemos para a escala do DualSense (1080 de altura).</summary>
    private static TouchPoint ParseTouch(ReadOnlySpan<byte> t)
    {
        bool active = (t[0] & 0x80) == 0;
        byte id = (byte)(t[0] & 0x7F);
        ushort x = (ushort)(t[1] | ((t[2] & 0x0F) << 8));
        int y = (t[2] >> 4) | (t[3] << 4);
        ushort scaledY = (ushort)Math.Min(TouchPoint.MaxY, y * 1080 / 942);
        return new TouchPoint(active, id, x, scaledY);
    }

    private static DPad ToDPad(byte b0)
    {
        int hat = b0 & 0x0F;
        return hat <= 7 ? (DPad)hat : DPad.None;
    }

    // Mesmo layout de bits do DualSense (o DualSense herdou do DS4), sem o botão de microfone.
    private static Buttons ToButtons(byte b0, byte b1, byte b2) =>
        (Buttons)((uint)(b0 & 0xF0) | ((uint)b1 << 8) | ((uint)(b2 & 0x03) << 16));
}
