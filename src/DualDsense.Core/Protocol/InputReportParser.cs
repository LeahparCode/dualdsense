using System.Buffers.Binary;

namespace DualDsense.Core.Protocol;

/// <summary>
/// Interpreta relatórios de entrada do DualSense (USB 0x01, Bluetooth 0x31 e Bluetooth simples 0x01).
/// Não aloca memória: pode ser chamado centenas de vezes por segundo.
/// </summary>
public static class InputReportParser
{
    // Deslocamentos dentro do bloco de dados comum (depois do cabeçalho de cada transporte).
    private const int OffLeftX = 0;
    private const int OffLeftY = 1;
    private const int OffRightX = 2;
    private const int OffRightY = 3;
    private const int OffL2 = 4;
    private const int OffR2 = 5;
    private const int OffButtons0 = 7;
    private const int OffButtons1 = 8;
    private const int OffButtons2 = 9;
    private const int OffGyro = 15;
    private const int OffAccel = 21;
    private const int OffTimestamp = 27;
    private const int OffTouch1 = 32;
    private const int OffTouch2 = 36;
    private const int OffBattery = 52;
    private const int OffPlugged = 53;
    private const int CommonLength = 54;

    /// <summary>
    /// Tenta interpretar um relatório cru, incluindo o byte de ID na posição 0.
    /// </summary>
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
            if (id != DualSenseIds.UsbInputReportId || report.Length < 1 + CommonLength)
            {
                return false;
            }

            state = ParseFull(report.Slice(1, CommonLength));
            return true;
        }

        if (id == DualSenseIds.BtInputReportId && report.Length >= 2 + CommonLength)
        {
            state = ParseFull(report.Slice(2, CommonLength));
            return true;
        }

        if (id == DualSenseIds.BtSimpleInputReportId && report.Length >= 10)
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
        byte b2 = d[OffButtons2];

        byte power = d[OffBattery];
        int level = power & 0x0F;
        int status = (power >> 4) & 0x0F;
        var batteryStatus = status switch
        {
            0x0 => BatteryStatus.Discharging,
            0x1 => BatteryStatus.Charging,
            0x2 => BatteryStatus.Full,
            _ => BatteryStatus.Unknown,
        };
        // O controle informa a carga em degraus de 0 a 10; mostramos o degrau (0%, 10%, ... 100%).
        int percent = batteryStatus == BatteryStatus.Full ? 100 : Math.Min(level * 10, 100);

        return new ControllerState
        {
            LeftX = d[OffLeftX],
            LeftY = d[OffLeftY],
            RightX = d[OffRightX],
            RightY = d[OffRightY],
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
            SensorTimestamp = BinaryPrimitives.ReadUInt32LittleEndian(d.Slice(OffTimestamp, 4)),
            Touch1 = ParseTouch(d.Slice(OffTouch1, 4)),
            Touch2 = ParseTouch(d.Slice(OffTouch2, 4)),
            BatteryPercent = percent,
            BatteryStatus = batteryStatus,
            HeadphonesConnected = (d[OffPlugged] & 0x01) != 0,
            IsFullReport = true,
        };
    }

    /// <summary>Relatório reduzido que o controle manda no Bluetooth antes de ativar o modo completo.</summary>
    private static ControllerState ParseSimple(ReadOnlySpan<byte> d)
    {
        byte b0 = d[4];
        byte b1 = d[5];
        byte b2 = (byte)(d[6] & 0x03);
        return ControllerState.Neutral with
        {
            LeftX = d[0],
            LeftY = d[1],
            RightX = d[2],
            RightY = d[3],
            L2 = d[7],
            R2 = d[8],
            RawButtons0 = b0,
            RawButtons1 = b1,
            RawButtons2 = b2,
            DPad = ToDPad(b0),
            Buttons = ToButtons(b0, b1, b2),
            IsFullReport = false,
        };
    }

    private static TouchPoint ParseTouch(ReadOnlySpan<byte> t)
    {
        bool active = (t[0] & 0x80) == 0;
        byte id = (byte)(t[0] & 0x7F);
        ushort x = (ushort)(t[1] | ((t[2] & 0x0F) << 8));
        ushort y = (ushort)((t[2] >> 4) | (t[3] << 4));
        return new TouchPoint(active, id, x, y);
    }

    private static DPad ToDPad(byte b0)
    {
        int hat = b0 & 0x0F;
        return hat <= 7 ? (DPad)hat : DPad.None;
    }

    private static Buttons ToButtons(byte b0, byte b1, byte b2)
    {
        uint value = (uint)(b0 & 0xF0) | ((uint)b1 << 8) | ((uint)(b2 & 0x07) << 16);
        // Edge: Fn esquerdo/direito e pás traseiras nos bits 4 a 7 do byte 2.
        value |= (uint)(b2 & 0xF0) << 16;
        return (Buttons)value;
    }
}
