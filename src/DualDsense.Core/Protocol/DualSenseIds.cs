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

    public static string ProductName(int productId) =>
        productId == DualSenseEdgeProductId ? "DualSense Edge" : "DualSense";
}
