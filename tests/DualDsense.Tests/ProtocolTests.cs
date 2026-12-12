using System.Buffers.Binary;
using DualDsense.Core.Protocol;
using DualDsense.Core.Triggers;

namespace DualDsense.Tests;

public class ProtocolTests
{
    private static byte[] UsbReport(Action<Span<byte>> fill)
    {
        var report = new byte[DualSenseIds.UsbInputReportSize];
        report[0] = DualSenseIds.UsbInputReportId;
        fill(report.AsSpan(1));
        return report;
    }

    [Fact]
    public void Crc32_matches_standard_check_value()
    {
        // CRC-32 de "123456789" é 0xCBF43926; aqui o "1" faz o papel do byte semente.
        uint crc = Crc32.Compute((byte)'1', "23456789"u8);
        Assert.Equal(0xCBF43926u, crc);
    }

    [Fact]
    public void Parses_usb_sticks_buttons_and_battery()
    {
        var report = UsbReport(d =>
        {
            d[0] = 10; d[1] = 20; d[2] = 200; d[3] = 255; d[4] = 128; d[5] = 255;
            d[7] = 0x20 | 0x02;     // Cross + direcional para a direita
            d[8] = 0x01 | 0x20;     // L1 + Options
            d[9] = 0x01 | 0x04;     // PS + Mute
            BinaryPrimitives.WriteInt16LittleEndian(d.Slice(15), -123);
            BinaryPrimitives.WriteInt16LittleEndian(d.Slice(21), 8192);
            d[32] = 0x05;           // toque ativo, id 5
            d[33] = 0x80; d[34] = 0x47; d[35] = 0x21; // x = 0x780 = 1920? -> 0x780, y = 0x214
            d[36] = 0x80;           // segundo toque inativo
            d[52] = 0x17;           // carregando, nível 7
            d[53] = 0x01;           // fone conectado
        });

        Assert.True(InputReportParser.TryParse(report, ConnectionType.Usb, out var s));
        Assert.Equal(10, s.LeftX);
        Assert.Equal(255, s.RightY);
        Assert.Equal(255, s.R2);
        Assert.Equal(DPad.Right, s.DPad);
        Assert.True(s.IsPressed(Buttons.Cross));
        Assert.True(s.IsPressed(Buttons.L1));
        Assert.True(s.IsPressed(Buttons.Options));
        Assert.True(s.IsPressed(Buttons.PS));
        Assert.True(s.IsPressed(Buttons.Mute));
        Assert.False(s.IsPressed(Buttons.Circle));
        Assert.Equal(-123, s.GyroX);
        Assert.Equal(8192, s.AccelX);
        Assert.True(s.Touch1.Active);
        Assert.Equal(5, s.Touch1.Id);
        Assert.Equal(0x780, s.Touch1.X);
        Assert.Equal(0x214, s.Touch1.Y);
        Assert.False(s.Touch2.Active);
        Assert.Equal(75, s.BatteryPercent);
        Assert.Equal(BatteryStatus.Charging, s.BatteryStatus);
        Assert.True(s.HeadphonesConnected);
        Assert.True(s.IsFullReport);
    }

    [Fact]
    public void Parses_bluetooth_full_report_with_two_byte_header()
    {
        var report = new byte[DualSenseIds.BtInputReportSize];
        report[0] = DualSenseIds.BtInputReportId;
        report[2] = 77;               // LeftX
        report[2 + 7] = 0x08 | 0x40;  // nenhum direcional + Circle
        report[2 + 52] = 0x20;        // carga completa

        Assert.True(InputReportParser.TryParse(report, ConnectionType.Bluetooth, out var s));
        Assert.Equal(77, s.LeftX);
        Assert.Equal(DPad.None, s.DPad);
        Assert.True(s.IsPressed(Buttons.Circle));
        Assert.Equal(100, s.BatteryPercent);
        Assert.Equal(BatteryStatus.Full, s.BatteryStatus);
    }

    [Fact]
    public void Parses_bluetooth_simple_report_without_battery()
    {
        var report = new byte[10];
        report[0] = 0x01;
        report[1] = 1; report[2] = 2; report[3] = 3; report[4] = 4;
        report[5] = 0x80 | 0x00;    // Triangle + direcional para cima
        report[8] = 90; report[9] = 91;

        Assert.True(InputReportParser.TryParse(report, ConnectionType.Bluetooth, out var s));
        Assert.False(s.IsFullReport);
        Assert.Equal(DPad.Up, s.DPad);
        Assert.True(s.IsPressed(Buttons.Triangle));
        Assert.Equal(90, s.L2);
        Assert.Equal(91, s.R2);
        Assert.Equal(-1, s.BatteryPercent);
    }

    [Fact]
    public void Rejects_wrong_ids_and_short_reports()
    {
        Assert.False(InputReportParser.TryParse([0x05, 1, 2], ConnectionType.Usb, out _));
        Assert.False(InputReportParser.TryParse([0x01, 1, 2], ConnectionType.Usb, out _));
        Assert.False(InputReportParser.TryParse([], ConnectionType.Bluetooth, out _));
    }

    [Fact]
    public void Parses_edge_extra_buttons()
    {
        var report = UsbReport(d => { d[7] = 0x08; d[9] = 0x10 | 0x80; });
        Assert.True(InputReportParser.TryParse(report, ConnectionType.Usb, out var s));
        Assert.True(s.IsPressed(Buttons.EdgeFnLeft));
        Assert.True(s.IsPressed(Buttons.EdgeBackRight));
        Assert.False(s.IsPressed(Buttons.PS));
    }

    [Fact]
    public void Usb_output_report_places_every_field()
    {
        var builder = new OutputReportBuilder(ConnectionType.Usb);
        var state = new OutputState
        {
            RumbleLeft = 200,
            RumbleRight = 100,
            LeftTrigger = TriggerEffect.Feedback(0, 8),
            RightTrigger = TriggerEffect.Weapon(2, 7, 8),
            LightRed = 1,
            LightGreen = 2,
            LightBlue = 3,
            PlayerLeds = PlayerLedPatterns.Player2,
            PlayerLedBrightness = LedBrightness.Low,
            MicLed = MicLedMode.Pulse,
        };

        var r = builder.Build(state);

        Assert.Equal(DualSenseIds.UsbOutputReportSize, r.Length);
        Assert.Equal(0x02, r[0]);
        Assert.Equal(0x0F, r[1]);       // vibração + gatilhos
        Assert.Equal(0x15, r[2]);       // mic, barra de luz, LEDs de jogador
        Assert.Equal(100, r[3]);        // motor direito
        Assert.Equal(200, r[4]);        // motor esquerdo
        Assert.Equal(2, r[9]);          // LED do microfone pulsando
        Assert.Equal(TriggerEffect.ModeWeapon, r[11]);
        Assert.Equal(TriggerEffect.ModeFeedback, r[22]);
        Assert.Equal(LedBrightness.Low, (LedBrightness)r[43]);
        Assert.Equal(PlayerLedPatterns.Player2, r[44]);
        Assert.Equal([1, 2, 3], r[45..48]);
    }

    [Fact]
    public void Bluetooth_output_report_has_header_sequence_and_valid_crc()
    {
        var builder = new OutputReportBuilder(ConnectionType.Bluetooth);
        var first = builder.Build(OutputState.Default);
        var second = builder.Build(OutputState.Default);

        Assert.Equal(DualSenseIds.BtOutputReportSize, first.Length);
        Assert.Equal(0x31, first[0]);
        Assert.Equal(0x00, first[1]);
        Assert.Equal(0x10, second[1]);  // sequência avança nos 4 bits de cima
        Assert.Equal(0x10, first[2]);
        Assert.Equal(255, first[3 + 46]); // azul padrão

        uint expected = Crc32.Compute(0xA2, first.AsSpan(0, 74));
        Assert.Equal(expected, BinaryPrimitives.ReadUInt32LittleEndian(first.AsSpan(74)));
    }

    [Fact]
    public void Lightbar_release_report_only_sets_setup_flag()
    {
        var r = new OutputReportBuilder(ConnectionType.Usb).BuildLightbarRelease();
        Assert.Equal(0x02, r[1 + 38]);
        Assert.Equal(0x02, r[1 + 41]);
        Assert.Equal(0, r[1]);
    }

    [Theory]
    [InlineData(@"HID\VID_054C&PID_0CE6&MI_03\7&2A5C6B0&0&0000", true, false)]
    [InlineData(@"HID\{00001124-0000-1000-8000-00805F9B34FB}_VID&0002054C_PID&0CE6\9&1F2B3C4D&0&0000", true, true)]
    [InlineData(@"hid\{00001124-0000-1000-8000-00805f9b34fb}_vid&0002054c_pid&0df2\9&aa&0&0000", true, true)]
    [InlineData(@"HID\VID_054C&PID_09CC&MI_03\7&1&0&0000", false, false)]
    [InlineData(@"HID\VID_045E&PID_0CE6\7&1&0&0000", false, false)]
    public void Recognizes_dualsense_instance_ids(string id, bool isDualSense, bool isBluetooth)
    {
        Assert.Equal(isDualSense, DualSenseIds.IsDualSenseInstanceId(id));
        if (isDualSense)
        {
            Assert.Equal(isBluetooth, DualSenseIds.IsBluetoothInstanceId(id));
        }
    }
}
