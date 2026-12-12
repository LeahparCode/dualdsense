using System.Runtime.InteropServices;

namespace DualDsense.App.Platform;

/// <summary>Desliga um controle Bluetooth pelo endereço (economiza bateria sem segurar o PS por 10 s).</summary>
public static partial class BluetoothControl
{
    private const uint IoctlBthDisconnectDevice = 0x41000C;

    public static bool Disconnect(ulong address)
    {
        var findParams = new BluetoothFindRadioParams { Size = (uint)Marshal.SizeOf<BluetoothFindRadioParams>() };
        IntPtr find = BluetoothFindFirstRadio(ref findParams, out IntPtr radio);
        if (find == IntPtr.Zero)
        {
            return false;
        }

        bool success = false;
        try
        {
            do
            {
                try
                {
                    ulong addr = address;
                    success |= DeviceIoControl(radio, IoctlBthDisconnectDevice, ref addr, sizeof(ulong), IntPtr.Zero, 0, out _, IntPtr.Zero);
                }
                finally
                {
                    CloseHandle(radio);
                }
            }
            while (!success && BluetoothFindNextRadio(find, out radio));
        }
        finally
        {
            BluetoothFindRadioClose(find);
        }

        return success;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BluetoothFindRadioParams
    {
        public uint Size;
    }

    [LibraryImport("bthprops.cpl", SetLastError = true)]
    private static partial IntPtr BluetoothFindFirstRadio(ref BluetoothFindRadioParams param, out IntPtr radio);

    [LibraryImport("bthprops.cpl", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool BluetoothFindNextRadio(IntPtr find, out IntPtr radio);

    [LibraryImport("bthprops.cpl", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool BluetoothFindRadioClose(IntPtr find);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DeviceIoControl(IntPtr device, uint ioControlCode, ref ulong inBuffer, int inBufferSize,
        IntPtr outBuffer, int outBufferSize, out int bytesReturned, IntPtr overlapped);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CloseHandle(IntPtr handle);
}
