using System.Buffers.Binary;

namespace DualDsense.Core.Protocol;

/// <summary>
/// Relatórios de saída do DualShock 4: USB 0x05 (32 bytes) e Bluetooth 0x11 (78 bytes, com CRC).
/// O DS4 só tem vibração e barra de luz: gatilhos adaptativos, LEDs de jogador e LED do microfone
/// do <see cref="OutputState"/> são ignorados.
/// </summary>
public sealed class Ds4OutputReportBuilder : IOutputReportBuilder
{
    public const byte UsbOutputReportId = 0x05;
    public const byte BtOutputReportId = 0x11;
    public const int UsbOutputReportSize = 32;
    public const int BtOutputReportSize = 78;

    private const byte FlagMotor = 0x01;
    private const byte FlagLightbar = 0x02;

    // Bluetooth: bit HID (0x80) e bit "tem CRC" (0x40) no byte de controle.
    private const byte BtHwControl = 0xC0;

    // Deslocamentos do bloco comum.
    private const int OffFlags = 0;
    private const int OffMotorRight = 3;
    private const int OffMotorLeft = 4;
    private const int OffRed = 5;
    private const int OffGreen = 6;
    private const int OffBlue = 7;

    public Ds4OutputReportBuilder(ConnectionType connection) => Connection = connection;

    public ConnectionType Connection { get; }

    public int ReportSize => Connection == ConnectionType.Usb ? UsbOutputReportSize : BtOutputReportSize;

    public byte[]? BuildInitialReport() => null;

    public byte[] Build(in OutputState state)
    {
        var report = new byte[ReportSize];
        Write(state, report);
        return report;
    }

    public void Write(in OutputState state, Span<byte> report)
    {
        if (report.Length < ReportSize)
        {
            throw new ArgumentException($"O relatório precisa de {ReportSize} bytes.", nameof(report));
        }

        report[..ReportSize].Clear();
        int offset = Connection == ConnectionType.Usb ? 1 : 3;
        var c = report.Slice(offset);

        c[OffFlags] = FlagMotor | FlagLightbar;
        c[OffMotorRight] = state.RumbleRight; // motor fraco (agudo)
        c[OffMotorLeft] = state.RumbleLeft;   // motor forte (grave)
        c[OffRed] = state.LightRed;
        c[OffGreen] = state.LightGreen;
        c[OffBlue] = state.LightBlue;

        if (Connection == ConnectionType.Usb)
        {
            report[0] = UsbOutputReportId;
            return;
        }

        report[0] = BtOutputReportId;
        report[1] = BtHwControl;
        report[2] = 0x00;
        int crcOffset = BtOutputReportSize - 4;
        uint crc = Crc32.Compute(Crc32.OutputSeedByte, report[..crcOffset]);
        BinaryPrimitives.WriteUInt32LittleEndian(report.Slice(crcOffset, 4), crc);
    }
}
