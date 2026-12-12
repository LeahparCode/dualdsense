using DualDsense.Core.Control;

namespace DualDsense.Tests;

public class DiagnosisTests
{
    private const string BtPairing = @"BTHENUM\{00001124-0000-1000-8000-00805F9B34FB}_VID&0002054C_PID&0CE6\7&1073412C&0&D0BCC104F078_C00000000";
    private const string BtHid = @"HID\{00001124-0000-1000-8000-00805F9B34FB}_VID&0002054C_PID&0CE6\8&2A1B&0&0000";
    private const string UsbHid = @"HID\VID_054C&PID_0CE6&MI_03\7&2A5C6B0&0&0000";

    private static MissingControllerCause Classify(PnpDeviceInfo[] pnp, ProbeResult[] probes, int open = 0, int apps = 0) =>
        ConnectionDiagnosis.Classify(open, pnp, probes, apps);

    [Fact]
    public void Only_bluetooth_pairing_means_paired_but_not_connected()
    {
        // Caso real: o Windows só tinha o registro do pareamento, sem a coleção HID, e o app via 0 aparelhos.
        var cause = Classify([new PnpDeviceInfo(BtPairing, Started: true, ProblemCode: 0)], []);
        Assert.Equal(MissingControllerCause.PairedNotConnected, cause);
    }

    [Fact]
    public void Nothing_at_all_means_not_connected()
    {
        Assert.Equal(MissingControllerCause.NotConnected, Classify([], []));
    }

    [Fact]
    public void Hid_present_but_invisible_to_app_means_blocked()
    {
        var pnp = new[] { new PnpDeviceInfo(BtPairing, true, 0), new PnpDeviceInfo(BtHid, true, 0) };
        Assert.Equal(MissingControllerCause.HiddenOrBlocked, Classify(pnp, []));
        Assert.Equal(MissingControllerCause.HiddenOrBlocked, Classify(pnp, [ProbeResult.Refused]));
    }

    [Fact]
    public void Driver_error_wins_when_no_working_hid()
    {
        var pnp = new[] { new PnpDeviceInfo(BtPairing, false, 10) };
        Assert.Equal(MissingControllerCause.DriverProblem, Classify(pnp, []));
    }

    [Fact]
    public void Problem_on_one_node_is_ignored_when_another_hid_works()
    {
        var pnp = new[] { new PnpDeviceInfo(BtPairing, false, 10), new PnpDeviceInfo(UsbHid, true, 0) };
        Assert.Equal(MissingControllerCause.OpenFailed, Classify(pnp, [ProbeResult.Failed]));
    }

    [Fact]
    public void Other_controller_app_is_reported_when_controller_is_present()
    {
        var pnp = new[] { new PnpDeviceInfo(UsbHid, true, 0) };
        Assert.Equal(MissingControllerCause.OtherAppRunning, Classify(pnp, [ProbeResult.Refused], apps: 1));
        // Se o controle nem está conectado, fechar outros apps não resolve: o motivo é a conexão.
        Assert.Equal(MissingControllerCause.PairedNotConnected, Classify([new PnpDeviceInfo(BtPairing, true, 0)], [], apps: 1));
    }

    [Fact]
    public void Open_controller_needs_no_explanation()
    {
        Assert.Equal(MissingControllerCause.None, Classify([new PnpDeviceInfo(UsbHid, true, 0)], [ProbeResult.Opened], open: 1));
    }

    [Fact]
    public void Recognizes_node_kinds()
    {
        Assert.True(new PnpDeviceInfo(BtPairing, true, 0).IsBluetoothPairing);
        Assert.False(new PnpDeviceInfo(BtPairing, true, 0).IsHidCollection);
        Assert.True(new PnpDeviceInfo(BtHid, true, 0).IsHidCollection);
        Assert.True(new PnpDeviceInfo(UsbHid, true, 0).IsHidCollection);
    }
}
