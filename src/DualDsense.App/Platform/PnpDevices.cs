using System.Runtime.InteropServices;
using DualDsense.Core.Protocol;

namespace DualDsense.App.Platform;

/// <summary>
/// Pergunta ao Gerenciador de Dispositivos quais DualSense estão presentes, sem abrir nenhum.
/// Serve para o diagnóstico: se o Windows vê o controle mas o app não consegue abri-lo, a causa
/// costuma ser o HidHide ou outro programa usando o controle com exclusividade.
/// </summary>
public static unsafe partial class PnpDevices
{
    private static readonly Guid HidClassGuid = new("745a17a0-74d3-11d0-b6fe-00a0c90f57da");
    private const uint DigcfPresent = 0x02;
    private static readonly IntPtr InvalidHandle = new(-1);

    /// <summary>IDs de instância dos DualSense / DualSense Edge presentes (USB e Bluetooth).</summary>
    public static IReadOnlyList<string> FindDualSense()
    {
        var result = new List<string>();
        Guid classGuid = HidClassGuid;
        IntPtr set = SetupDiGetClassDevsW(ref classGuid, IntPtr.Zero, IntPtr.Zero, DigcfPresent);
        if (set == InvalidHandle || set == IntPtr.Zero)
        {
            return result;
        }

        try
        {
            var data = new SpDevinfoData { Size = (uint)Marshal.SizeOf<SpDevinfoData>() };
            char* buffer = stackalloc char[512];
            for (uint index = 0; SetupDiEnumDeviceInfo(set, index, ref data); index++)
            {
                if (!SetupDiGetDeviceInstanceIdW(set, ref data, buffer, 512, out _))
                {
                    continue;
                }

                string id = new(buffer);
                if (DualSenseIds.IsDualSenseInstanceId(id))
                {
                    result.Add(id);
                }
            }
        }
        finally
        {
            SetupDiDestroyDeviceInfoList(set);
        }

        return result;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SpDevinfoData
    {
        public uint Size;
        public Guid ClassGuid;
        public uint DevInst;
        public IntPtr Reserved;
    }

    [LibraryImport("setupapi.dll", SetLastError = true)]
    private static partial IntPtr SetupDiGetClassDevsW(ref Guid classGuid, IntPtr enumerator, IntPtr parent, uint flags);

    [LibraryImport("setupapi.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetupDiEnumDeviceInfo(IntPtr set, uint index, ref SpDevinfoData data);

    [LibraryImport("setupapi.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetupDiGetDeviceInstanceIdW(IntPtr set, ref SpDevinfoData data, char* buffer, int bufferSize, out int requiredSize);

    [LibraryImport("setupapi.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetupDiDestroyDeviceInfoList(IntPtr set);
}
