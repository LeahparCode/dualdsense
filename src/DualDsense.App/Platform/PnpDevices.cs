using System.Runtime.InteropServices;
using DualDsense.Core.Control;
using DualDsense.Core.Protocol;

namespace DualDsense.App.Platform;

/// <summary>
/// Pergunta ao Gerenciador de Dispositivos quais DualSense estão presentes, sem abrir nenhum.
/// Serve para o diagnóstico: distingue "pareado mas não conectado", "driver com problema"
/// e "conectado mas o app não consegue abrir".
/// </summary>
public static unsafe partial class PnpDevices
{
    private static readonly Guid HidClassGuid = new("745a17a0-74d3-11d0-b6fe-00a0c90f57da");
    private const uint DigcfPresent = 0x02;
    private const uint DnStarted = 0x08;
    private const uint DnHasProblem = 0x400;
    private static readonly IntPtr InvalidHandle = new(-1);

    /// <summary>Os DualSense / DualSense Edge presentes (USB e Bluetooth), com o estado do driver.</summary>
    public static IReadOnlyList<PnpDeviceInfo> FindDualSense()
    {
        var result = new List<PnpDeviceInfo>();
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
                if (!ControllerIds.IsSupportedInstanceId(id))
                {
                    continue;
                }

                bool started = false;
                int problem = 0;
                if (CM_Get_DevNode_Status(out uint status, out uint problemCode, data.DevInst, 0) == 0)
                {
                    started = (status & DnStarted) != 0;
                    problem = (status & DnHasProblem) != 0 ? (int)problemCode : 0;
                }

                result.Add(new PnpDeviceInfo(id, started, problem));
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

    [LibraryImport("cfgmgr32.dll")]
    private static partial uint CM_Get_DevNode_Status(out uint status, out uint problemNumber, uint devInst, uint flags);
}
