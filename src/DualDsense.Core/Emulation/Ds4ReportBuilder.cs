using System.Buffers.Binary;
using DualDsense.Core.Protocol;

namespace DualDsense.Core.Emulation;

/// <summary>
/// Monta o relatório estendido do DualShock 4 virtual (DS4_REPORT_EX do ViGEmBus, 63 bytes),
/// incluindo giroscópio, acelerômetro, touchpad e bateria. Os botões do DualSense têm o mesmo
/// layout de bits do DS4, então são copiados diretamente.
/// </summary>
public sealed class Ds4ReportBuilder
{
    public const int ReportSize = 63;

    private const int DualSenseTouchMaxY = 1080;
    private const int Ds4TouchMaxY = 942;

    private byte _touchPacketCounter;
    private TouchPoint _lastTouch1;
    private TouchPoint _lastTouch2;

    public void Write(in ControllerState s, in EmulationOptions options, Span<byte> r)
    {
        if (r.Length < ReportSize)
        {
            throw new ArgumentException($"O relatório precisa de {ReportSize} bytes.", nameof(r));
        }

        r[..ReportSize].Clear();

        var (lx, ly) = StickMath.ApplyDeadzone(s.LeftX, s.LeftY, options.LeftDeadzone);
        var (rx, ry) = StickMath.ApplyDeadzone(s.RightX, s.RightY, options.RightDeadzone);
        r[0] = lx;
        r[1] = ly;
        r[2] = rx;
        r[3] = ry;

        // wButtons: direcional nos 4 bits de baixo + botões; bSpecial: PS e clique do touchpad.
        r[4] = s.RawButtons0;
        r[5] = s.RawButtons1;
        r[6] = (byte)(s.RawButtons2 & 0x03);
        if (options.MapMuteButton && s.IsPressed(Buttons.Mute))
        {
            r[6] |= 0x02;
        }

        r[7] = StickMath.ApplyTriggerThreshold(s.L2, options.LeftTriggerThreshold);
        r[8] = StickMath.ApplyTriggerThreshold(s.R2, options.RightTriggerThreshold);

        // O DS4 conta o tempo em unidades de ~5,33 µs; o DualSense em ~0,33 µs.
        BinaryPrimitives.WriteUInt16LittleEndian(r.Slice(9, 2), (ushort)(s.SensorTimestamp / 16));
        r[11] = 0xFF;

        BinaryPrimitives.WriteInt16LittleEndian(r.Slice(12, 2), s.GyroX);
        BinaryPrimitives.WriteInt16LittleEndian(r.Slice(14, 2), s.GyroY);
        BinaryPrimitives.WriteInt16LittleEndian(r.Slice(16, 2), s.GyroZ);
        BinaryPrimitives.WriteInt16LittleEndian(r.Slice(18, 2), s.AccelX);
        BinaryPrimitives.WriteInt16LittleEndian(r.Slice(20, 2), s.AccelY);
        BinaryPrimitives.WriteInt16LittleEndian(r.Slice(22, 2), s.AccelZ);

        // Bateria: nível 0-10, com o bit 0x10 quando está no cabo.
        int level = s.BatteryPercent < 0 ? 10 : Math.Clamp(s.BatteryPercent / 10, 0, 10);
        bool plugged = s.BatteryStatus is BatteryStatus.Charging or BatteryStatus.Full;
        r[29] = (byte)(level | (plugged ? 0x10 : 0x00));

        if (s.Touch1 != _lastTouch1 || s.Touch2 != _lastTouch2)
        {
            _touchPacketCounter++;
            _lastTouch1 = s.Touch1;
            _lastTouch2 = s.Touch2;
        }

        r[32] = 1; // um pacote de toque
        r[33] = _touchPacketCounter;
        WriteTouch(s.Touch1, r.Slice(34, 4));
        WriteTouch(s.Touch2, r.Slice(38, 4));
    }

    private static void WriteTouch(TouchPoint t, Span<byte> d)
    {
        int y = t.Y * Ds4TouchMaxY / DualSenseTouchMaxY;
        d[0] = (byte)((t.Active ? 0x00 : 0x80) | (t.Id & 0x7F));
        d[1] = (byte)(t.X & 0xFF);
        d[2] = (byte)(((t.X >> 8) & 0x0F) | ((y & 0x0F) << 4));
        d[3] = (byte)((y >> 4) & 0xFF);
    }
}
