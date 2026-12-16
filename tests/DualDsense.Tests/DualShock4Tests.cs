using System.Buffers.Binary;
using DualDsense.Core.Emulation;
using DualDsense.Core.Protocol;
using DualDsense.Core.Triggers;

namespace DualDsense.Tests;

public class DualShock4Tests
{
    private static void FillCommon(Span<byte> d)
    {
        d[0] = 10; d[1] = 245; d[2] = 128; d[3] = 0;
        d[4] = 0x20 | 0x06;          // Cross + direcional para baixo-esquerda (5)? 6 = esquerda
        d[5] = 0x02 | 0x10;          // R1 + Share
        d[6] = 0x01 | 0xFC;          // PS + contador de quadros nos bits de cima
        d[7] = 33; d[8] = 200;
        BinaryPrimitives.WriteUInt16LittleEndian(d.Slice(9), 1000);
        BinaryPrimitives.WriteInt16LittleEndian(d.Slice(12), -42);
        BinaryPrimitives.WriteInt16LittleEndian(d.Slice(22), 8100);
        d[29] = 0x06;                // bateria nível 6, sem cabo
        d[32] = 1;
        d[34] = 0x02;                // toque ativo, id 2
        d[35] = 0x00; d[36] = 0xE4; d[37] = 0x3A; // x = 0x400, y = 0x3AE = 942
        d[38] = 0x80;                // segundo toque inativo
    }

    [Fact]
    public void Parses_usb_report()
    {
        var report = new byte[Ds4InputReportParser.UsbInputReportSize];
        report[0] = 0x01;
        FillCommon(report.AsSpan(1));

        Assert.True(Ds4InputReportParser.TryParse(report, ConnectionType.Usb, out var s));
        Assert.Equal(10, s.LeftX);
        Assert.Equal(245, s.LeftY);
        Assert.Equal(33, s.L2);
        Assert.Equal(200, s.R2);
        Assert.Equal(DPad.Left, s.DPad);
        Assert.True(s.IsPressed(Buttons.Cross));
        Assert.True(s.IsPressed(Buttons.R1));
        Assert.True(s.IsPressed(Buttons.Create)); // Share
        Assert.True(s.IsPressed(Buttons.PS));
        Assert.False(s.IsPressed(Buttons.Mute));  // contador não pode virar botão
        Assert.False(s.IsPressed(Buttons.Touchpad));
        Assert.Equal(0x01, s.RawButtons2);
        Assert.Equal(-42, s.GyroX);
        Assert.Equal(8100, s.AccelZ);
        Assert.Equal(16000u, s.SensorTimestamp);
        Assert.Equal(60, s.BatteryPercent);
        Assert.Equal(BatteryStatus.Discharging, s.BatteryStatus);
        Assert.True(s.Touch1.Active);
        Assert.Equal(2, s.Touch1.Id);
        Assert.Equal(0x400, s.Touch1.X);
        Assert.Equal(TouchPoint.MaxY, s.Touch1.Y); // 942 no DS4 vira o fim da escala do DualSense
        Assert.False(s.Touch2.Active);
        Assert.True(s.IsFullReport);
    }

    [Fact]
    public void Parses_bluetooth_report_with_three_byte_header()
    {
        var report = new byte[Ds4InputReportParser.BtInputReportSize];
        report[0] = 0x11;
        FillCommon(report.AsSpan(3));
        Assert.True(Ds4InputReportParser.TryParse(report, ConnectionType.Bluetooth, out var s));
        Assert.Equal(10, s.LeftX);
        Assert.True(s.IsPressed(Buttons.Cross));
        Assert.Equal(60, s.BatteryPercent);
    }

    [Fact]
    public void Parses_bluetooth_simple_report()
    {
        var report = new byte[10];
        report[0] = 0x01;
        report[1] = 50;
        report[5] = 0x80 | 0x08; // Triangle, sem direcional
        Assert.True(Ds4InputReportParser.TryParse(report, ConnectionType.Bluetooth, out var s));
        Assert.False(s.IsFullReport);
        Assert.Equal(50, s.LeftX);
        Assert.True(s.IsPressed(Buttons.Triangle));
        Assert.Equal(DPad.None, s.DPad);
    }

    [Theory]
    [InlineData(0x15, 50, BatteryStatus.Charging)]
    [InlineData(0x1A, 100, BatteryStatus.Full)]
    [InlineData(0x1B, 100, BatteryStatus.Full)]
    [InlineData(0x0A, 100, BatteryStatus.Discharging)]
    [InlineData(0x00, 0, BatteryStatus.Discharging)]
    [InlineData(0x01, 10, BatteryStatus.Discharging)]
    public void Battery_status_on_and_off_the_cable(byte status, int percent, BatteryStatus expected)
    {
        var report = new byte[64];
        report[0] = 0x01;
        report[1 + 4] = 0x08;
        report[1 + 29] = status;
        Assert.True(Ds4InputReportParser.TryParse(report, ConnectionType.Usb, out var s));
        Assert.Equal(percent, s.BatteryPercent);
        Assert.Equal(expected, s.BatteryStatus);
    }

    [Fact]
    public void Usb_output_has_rumble_and_lightbar_only()
    {
        var builder = new Ds4OutputReportBuilder(ConnectionType.Usb);
        var r = builder.Build(new OutputState
        {
            RumbleLeft = 200,
            RumbleRight = 90,
            LightRed = 1,
            LightGreen = 2,
            LightBlue = 3,
            LeftTrigger = TriggerEffect.Feedback(0, 8),
            PlayerLeds = PlayerLedPatterns.All,
        });

        Assert.Equal(32, r.Length);
        Assert.Equal(0x05, r[0]);
        Assert.Equal(0x03, r[1]);   // vibração + barra de luz
        Assert.Equal(90, r[4]);     // motor fraco
        Assert.Equal(200, r[5]);    // motor forte
        Assert.Equal([1, 2, 3], r[6..9]);
        Assert.All(r[11..], b => Assert.Equal(0, b)); // nada de gatilhos ou LEDs de jogador
        Assert.Null(builder.BuildInitialReport());
    }

    [Fact]
    public void Bluetooth_output_has_header_and_crc()
    {
        var r = new Ds4OutputReportBuilder(ConnectionType.Bluetooth).Build(new OutputState { LightRed = 255, RumbleLeft = 7 });
        Assert.Equal(78, r.Length);
        Assert.Equal(0x11, r[0]);
        Assert.Equal(0xC0, r[1]);
        Assert.Equal(0x03, r[3]);
        Assert.Equal(7, r[3 + 4]);
        Assert.Equal(255, r[3 + 5]);
        uint expected = Crc32.Compute(0xA2, r.AsSpan(0, 74));
        Assert.Equal(expected, BinaryPrimitives.ReadUInt32LittleEndian(r.AsSpan(74)));
    }

    [Theory]
    [InlineData(0x05C4, ControllerKind.DualShock4)]
    [InlineData(0x09CC, ControllerKind.DualShock4)]
    [InlineData(0x0BA0, ControllerKind.DualShock4)]
    [InlineData(0x0CE6, ControllerKind.DualSense)]
    [InlineData(0x0DF2, ControllerKind.DualSenseEdge)]
    public void Identifies_models(int pid, ControllerKind kind)
    {
        Assert.Equal(kind, ControllerIds.Identify(0x054C, pid));
        Assert.True(ControllerIds.IsSupported(0x054C, pid));
    }

    [Fact]
    public void Rejects_other_devices()
    {
        Assert.Null(ControllerIds.Identify(0x054C, 0x0268)); // DualShock 3
        Assert.Null(ControllerIds.Identify(0x045E, 0x09CC));
        Assert.True(ControllerIds.IsSupportedInstanceId(@"HID\{00001124-0000-1000-8000-00805F9B34FB}_VID&0002054C_PID&09CC\8&1&0&0000"));
        Assert.True(ControllerIds.IsSupportedInstanceId(@"HID\VID_054C&PID_05C4\7&1&0&0000"));
        Assert.False(ControllerIds.IsSupportedInstanceId(@"HID\VID_054C&PID_0268\7&1&0&0000"));
    }

    [Fact]
    public void Ds4_input_feeds_the_virtual_ds4_unchanged()
    {
        var report = new byte[64];
        report[0] = 0x01;
        FillCommon(report.AsSpan(1));
        Assert.True(Ds4InputReportParser.TryParse(report, ConnectionType.Usb, out var s));
        var r = new byte[Ds4ReportBuilder.ReportSize];
        new Ds4ReportBuilder().Write(s, default, r);
        Assert.Equal(report[1 + 4], r[4]);
        Assert.Equal(report[1 + 5], r[5]);
        Assert.Equal(0x01, r[6]);
        Assert.Equal(1000, BinaryPrimitives.ReadUInt16LittleEndian(r.AsSpan(9)));
    }

    [Fact]
    public void Input_dispatch_by_model()
    {
        var report = new byte[64];
        report[0] = 0x01;
        report[1 + 4] = 0x08;
        report[1 + 29] = 0x0A;
        Assert.True(InputReports.TryParse(ControllerKind.DualShock4, report, ConnectionType.Usb, out var ds4));
        Assert.Equal(100, ds4.BatteryPercent);
        Assert.True(InputReports.TryParse(ControllerKind.DualSense, report, ConnectionType.Usb, out var ds));
        Assert.NotEqual(ds4.BatteryPercent, ds.BatteryPercent);
    }
}
