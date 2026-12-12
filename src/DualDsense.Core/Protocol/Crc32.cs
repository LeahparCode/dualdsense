namespace DualDsense.Core.Protocol;

/// <summary>CRC-32 (IEEE 802.3) usado nos relatórios Bluetooth do DualSense.</summary>
public static class Crc32
{
    private static readonly uint[] Table = BuildTable();

    /// <summary>Semente para relatórios de saída: CRC do byte de cabeçalho 0xA2.</summary>
    public const byte OutputSeedByte = 0xA2;

    /// <summary>Semente para relatórios de entrada: CRC do byte de cabeçalho 0xA1.</summary>
    public const byte InputSeedByte = 0xA1;

    public static uint Compute(byte seedByte, ReadOnlySpan<byte> data)
    {
        uint crc = 0xFFFFFFFF;
        crc = Table[(crc ^ seedByte) & 0xFF] ^ (crc >> 8);
        foreach (byte b in data)
        {
            crc = Table[(crc ^ b) & 0xFF] ^ (crc >> 8);
        }

        return ~crc;
    }

    private static uint[] BuildTable()
    {
        var table = new uint[256];
        for (uint i = 0; i < 256; i++)
        {
            uint c = i;
            for (int k = 0; k < 8; k++)
            {
                c = (c & 1) != 0 ? 0xEDB88320 ^ (c >> 1) : c >> 1;
            }

            table[i] = c;
        }

        return table;
    }
}
