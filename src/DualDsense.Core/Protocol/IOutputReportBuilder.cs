namespace DualDsense.Core.Protocol;

/// <summary>Monta os relatórios de saída (vibração, luzes, gatilhos) no formato de cada modelo.</summary>
public interface IOutputReportBuilder
{
    ConnectionType Connection { get; }

    int ReportSize { get; }

    /// <summary>Relatório a enviar uma vez ao conectar (ou nulo se o modelo não precisa).</summary>
    byte[]? BuildInitialReport();

    byte[] Build(in OutputState state);

    void Write(in OutputState state, Span<byte> report);
}

public static class OutputReportBuilders
{
    public static IOutputReportBuilder For(ControllerKind kind, ConnectionType connection) =>
        kind == ControllerKind.DualShock4 ? new Ds4OutputReportBuilder(connection) : new OutputReportBuilder(connection);
}
