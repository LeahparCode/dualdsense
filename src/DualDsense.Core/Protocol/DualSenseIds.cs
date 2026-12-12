namespace DualDsense.Core.Protocol;

/// <summary>Identificadores USB/HID e tamanhos de relatório do DualSense.</summary>
public static class DualSenseIds
{
    public const int SonyVendorId = 0x054C;
    public const int DualSenseProductId = 0x0CE6;
    public const int DualSenseEdgeProductId = 0x0DF2;

    public const byte UsbInputReportId = 0x01;
    public const byte BtSimpleInputReportId = 0x01;
    public const byte BtInputReportId = 0x31;
    public const byte UsbOutputReportId = 0x02;
    public const byte BtOutputReportId = 0x31;

    /// <summary>Relatório de recurso de calibração. Lê-lo também ativa o modo completo no Bluetooth.</summary>
    public const byte FeatureCalibration = 0x05;

    /// <summary>Relatório de recurso com o endereço Bluetooth (MAC) do controle.</summary>
    public const byte FeaturePairingInfo = 0x09;

    /// <summary>Relatório de recurso com a versão do firmware.</summary>
    public const byte FeatureFirmwareInfo = 0x20;

    public const int UsbInputReportSize = 64;
    public const int BtInputReportSize = 78;
    public const int UsbOutputReportSize = 63;
    public const int BtOutputReportSize = 78;

    public static bool IsSupportedProduct(int vendorId, int productId) =>
        vendorId == SonyVendorId && (productId == DualSenseProductId || productId == DualSenseEdgeProductId);

    /// <summary>
    /// Reconhece o ID de instância do Gerenciador de Dispositivos de um DualSense ou DualSense Edge.
    /// USB: "HID\VID_054C&amp;PID_0CE6&amp;MI_03\...". Bluetooth: "HID\{00001124-...}_VID&amp;0002054C_PID&amp;0CE6\...".
    /// </summary>
    public static bool IsDualSenseInstanceId(string instanceId)
    {
        string id = instanceId.ToUpperInvariant();
        bool sony = id.Contains("VID_054C", StringComparison.Ordinal) || id.Contains("054C_PID", StringComparison.Ordinal);
        bool product = id.Contains("PID_0CE6", StringComparison.Ordinal) || id.Contains("PID&0CE6", StringComparison.Ordinal) ||
                       id.Contains("PID_0DF2", StringComparison.Ordinal) || id.Contains("PID&0DF2", StringComparison.Ordinal);
        return sony && product;
    }

    /// <summary>Verdadeiro se o ID de instância é de um aparelho HID por Bluetooth clássico.</summary>
    public static bool IsBluetoothInstanceId(string instanceId) =>
        instanceId.Contains("00001124-0000-1000-8000-00805F9B34FB", StringComparison.OrdinalIgnoreCase);

    public static string ProductName(int productId) =>
        productId == DualSenseEdgeProductId ? "DualSense Edge" : "DualSense";
}
