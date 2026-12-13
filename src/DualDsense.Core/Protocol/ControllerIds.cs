namespace DualDsense.Core.Protocol;

/// <summary>Modelos de controle que o DualDsense reconhece.</summary>
public enum ControllerKind
{
    DualSense,
    DualSenseEdge,
    DualShock4,
}

/// <summary>Identifica modelos pelos IDs USB/HID (fabricante e produto).</summary>
public static class ControllerIds
{
    public const int SonyVendorId = 0x054C;

    /// <summary>DualShock 4 da primeira geração (CUH-ZCT1).</summary>
    public const int DualShock4V1ProductId = 0x05C4;

    /// <summary>DualShock 4 da segunda geração (CUH-ZCT2), com barra de luz no touchpad.</summary>
    public const int DualShock4V2ProductId = 0x09CC;

    /// <summary>Adaptador sem fio USB da Sony para o DualShock 4.</summary>
    public const int DualShock4AdapterProductId = 0x0BA0;

    public static ControllerKind? Identify(int vendorId, int productId)
    {
        if (vendorId != SonyVendorId)
        {
            return null;
        }

        return productId switch
        {
            DualSenseIds.DualSenseProductId => ControllerKind.DualSense,
            DualSenseIds.DualSenseEdgeProductId => ControllerKind.DualSenseEdge,
            DualShock4V1ProductId or DualShock4V2ProductId or DualShock4AdapterProductId => ControllerKind.DualShock4,
            _ => null,
        };
    }

    public static bool IsSupported(int vendorId, int productId) => Identify(vendorId, productId) is not null;

    public static bool IsDualSenseFamily(this ControllerKind kind) => kind is ControllerKind.DualSense or ControllerKind.DualSenseEdge;

    public static string ProductName(ControllerKind kind) => kind switch
    {
        ControllerKind.DualSenseEdge => "DualSense Edge",
        ControllerKind.DualShock4 => "DualShock 4",
        _ => "DualSense",
    };

    /// <summary>
    /// Reconhece o ID de instância do Gerenciador de Dispositivos de qualquer controle suportado.
    /// USB: "HID\VID_054C&amp;PID_09CC&amp;...". Bluetooth: "HID\{00001124-...}_VID&amp;0002054C_PID&amp;05C4\...".
    /// </summary>
    public static bool IsSupportedInstanceId(string instanceId)
    {
        string id = instanceId.ToUpperInvariant();
        bool sony = id.Contains("VID_054C", StringComparison.Ordinal) || id.Contains("054C_PID", StringComparison.Ordinal);
        if (!sony)
        {
            return false;
        }

        foreach (int pid in new[] { DualSenseIds.DualSenseProductId, DualSenseIds.DualSenseEdgeProductId, DualShock4V1ProductId, DualShock4V2ProductId, DualShock4AdapterProductId })
        {
            string hex = pid.ToString("X4", System.Globalization.CultureInfo.InvariantCulture);
            if (id.Contains("PID_" + hex, StringComparison.Ordinal) || id.Contains("PID&" + hex, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }
}

/// <summary>Escolhe o leitor de relatórios certo para cada modelo.</summary>
public static class InputReports
{
    public static bool TryParse(ControllerKind kind, ReadOnlySpan<byte> report, ConnectionType connection, out ControllerState state) =>
        kind == ControllerKind.DualShock4
            ? Ds4InputReportParser.TryParse(report, connection, out state)
            : InputReportParser.TryParse(report, connection, out state);
}
