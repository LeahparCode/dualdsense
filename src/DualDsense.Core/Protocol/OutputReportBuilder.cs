using System.Buffers.Binary;

namespace DualDsense.Core.Protocol;

/// <summary>
/// Monta relatórios de saída do DualSense (USB 0x02 e Bluetooth 0x31 com CRC).
/// </summary>
public sealed class OutputReportBuilder : IOutputReportBuilder
{
    // Bits de validade: dizem ao controle quais campos do relatório aplicar.
    private const byte Flag0CompatibleVibration = 0x01;
    private const byte Flag0HapticsSelect = 0x02;
    private const byte Flag0RightTrigger = 0x04;
    private const byte Flag0LeftTrigger = 0x08;
    private const byte Flag1MicLed = 0x01;
    private const byte Flag1Lightbar = 0x04;
    private const byte Flag1PlayerLeds = 0x10;
    private const byte Flag2LightbarSetup = 0x02;
    private const byte Flag2CompatibleVibration2 = 0x04;
    private const byte LightbarSetupLightOut = 0x02;

    // Deslocamentos dentro do bloco comum de 47 bytes.
    private const int OffFlag0 = 0;
    private const int OffFlag1 = 1;
    private const int OffMotorRight = 2;
    private const int OffMotorLeft = 3;
    private const int OffMicLed = 8;
    private const int OffRightTrigger = 10;
    private const int OffLeftTrigger = 21;
    private const int OffFlag2 = 38;
    private const int OffLightbarSetup = 41;
    private const int OffLedBrightness = 42;
    private const int OffPlayerLeds = 43;
    private const int OffRed = 44;
    private const int OffGreen = 45;
    private const int OffBlue = 46;
    public const int CommonLength = 47;

    private byte _btSequence;

    public ConnectionType Connection { get; }

    /// <summary>Use o modo de vibração mais suave dos firmwares 2.24 em diante.</summary>
    public bool ImprovedRumble { get; set; } = true;

    public OutputReportBuilder(ConnectionType connection) => Connection = connection;

    public int ReportSize => Connection == ConnectionType.Usb ? DualSenseIds.UsbOutputReportSize : DualSenseIds.BtOutputReportSize;

    /// <summary>
    /// Relatório que libera a barra de luz do controle de fábrica (animação azul inicial),
    /// para que as cores que mandamos depois sejam aplicadas. Envie uma vez ao conectar.
    /// </summary>
    public byte[]? BuildInitialReport() => BuildLightbarRelease();

    public byte[] BuildLightbarRelease()
    {
        var report = new byte[ReportSize];
        var common = CommonSpan(report);
        common[OffFlag2] = Flag2LightbarSetup;
        common[OffLightbarSetup] = LightbarSetupLightOut;
        Finish(report);
        return report;
    }

    public byte[] Build(in OutputState state)
    {
        var report = new byte[ReportSize];
        Write(state, report);
        return report;
    }

    /// <summary>Escreve o relatório em <paramref name="report"/>, que deve ter <see cref="ReportSize"/> bytes.</summary>
    public void Write(in OutputState state, Span<byte> report)
    {
        if (report.Length < ReportSize)
        {
            throw new ArgumentException($"O relatório precisa de {ReportSize} bytes.", nameof(report));
        }

        report[..ReportSize].Clear();
        var c = CommonSpan(report);

        c[OffFlag0] = Flag0CompatibleVibration | Flag0HapticsSelect | Flag0RightTrigger | Flag0LeftTrigger;
        c[OffFlag1] = Flag1MicLed | Flag1Lightbar | Flag1PlayerLeds;
        c[OffFlag2] = ImprovedRumble ? Flag2CompatibleVibration2 : (byte)0;

        c[OffMotorRight] = state.RumbleRight;
        c[OffMotorLeft] = state.RumbleLeft;
        c[OffMicLed] = (byte)state.MicLed;

        state.RightTrigger.CopyTo(c.Slice(OffRightTrigger, Triggers.TriggerEffect.Length));
        state.LeftTrigger.CopyTo(c.Slice(OffLeftTrigger, Triggers.TriggerEffect.Length));

        c[OffLedBrightness] = (byte)state.PlayerLedBrightness;
        c[OffPlayerLeds] = (byte)(state.PlayerLeds & 0x1F);
        c[OffRed] = state.LightRed;
        c[OffGreen] = state.LightGreen;
        c[OffBlue] = state.LightBlue;

        Finish(report);
    }

    private Span<byte> CommonSpan(Span<byte> report) =>
        Connection == ConnectionType.Usb ? report.Slice(1, CommonLength) : report.Slice(3, CommonLength);

    private void Finish(Span<byte> report)
    {
        if (Connection == ConnectionType.Usb)
        {
            report[0] = DualSenseIds.UsbOutputReportId;
            return;
        }

        report[0] = DualSenseIds.BtOutputReportId;
        report[1] = (byte)(_btSequence << 4); // número de sequência nos 4 bits de cima
        report[2] = 0x10;                      // tag fixa do relatório
        _btSequence = (byte)((_btSequence + 1) & 0x0F);

        int crcOffset = DualSenseIds.BtOutputReportSize - 4;
        uint crc = Crc32.Compute(Crc32.OutputSeedByte, report[..crcOffset]);
        BinaryPrimitives.WriteUInt32LittleEndian(report.Slice(crcOffset, 4), crc);
    }
}
