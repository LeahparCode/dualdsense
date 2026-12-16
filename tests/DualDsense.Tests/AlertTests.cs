using DualDsense.Core.Control;
using DualDsense.Core.Protocol;

namespace DualDsense.Tests;

public class AlertTests
{
    [Fact]
    public void First_reading_is_only_a_baseline()
    {
        var alerts = new BatteryAlerts();
        Assert.Equal(BatteryAlert.None, alerts.Update(80, BatteryStatus.Discharging, 10));
        Assert.Equal(BatteryAlert.None, alerts.Update(80, BatteryStatus.Discharging, 10));
    }

    [Fact]
    public void Plugging_the_charger_alerts_once()
    {
        var alerts = new BatteryAlerts();
        alerts.Update(50, BatteryStatus.Discharging, 10);
        Assert.Equal(BatteryAlert.ChargingStarted, alerts.Update(50, BatteryStatus.Charging, 10));
        Assert.Equal(BatteryAlert.None, alerts.Update(60, BatteryStatus.Charging, 10));
        Assert.Equal(BatteryAlert.None, alerts.Update(100, BatteryStatus.Full, 10));
    }

    [Fact]
    public void Connecting_already_charging_does_not_alert_charging()
    {
        var alerts = new BatteryAlerts();
        Assert.Equal(BatteryAlert.None, alerts.Update(40, BatteryStatus.Charging, 10));
    }

    [Fact]
    public void Low_battery_alerts_once_until_recharged()
    {
        var alerts = new BatteryAlerts();
        alerts.Update(20, BatteryStatus.Discharging, 10);
        Assert.Equal(BatteryAlert.LowBattery, alerts.Update(10, BatteryStatus.Discharging, 10));
        Assert.Equal(BatteryAlert.None, alerts.Update(10, BatteryStatus.Discharging, 10));
        Assert.Equal(BatteryAlert.None, alerts.Update(0, BatteryStatus.Discharging, 10));

        Assert.Equal(BatteryAlert.ChargingStarted, alerts.Update(10, BatteryStatus.Charging, 10));
        alerts.Update(30, BatteryStatus.Discharging, 10);
        Assert.Equal(BatteryAlert.LowBattery, alerts.Update(10, BatteryStatus.Discharging, 10));
    }

    [Fact]
    public void Connecting_already_low_alerts_and_zero_threshold_disables()
    {
        Assert.Equal(BatteryAlert.LowBattery, new BatteryAlerts().Update(10, BatteryStatus.Discharging, 10));
        var off = new BatteryAlerts();
        off.Update(20, BatteryStatus.Discharging, 0);
        Assert.Equal(BatteryAlert.None, off.Update(0, BatteryStatus.Discharging, 0));
        Assert.Equal(BatteryAlert.None, new BatteryAlerts().Update(-1, BatteryStatus.Unknown, 10));
    }

    [Fact]
    public void Player_slots_reuse_the_lowest_free_number()
    {
        var slots = new PlayerSlots();
        Assert.Equal(1, slots.Take());
        Assert.Equal(2, slots.Take());
        Assert.Equal(3, slots.Take());
        slots.Release(2);
        Assert.Equal(2, slots.Take());
        slots.Release(1);
        slots.Release(1);
        Assert.Equal(1, slots.Take());
        Assert.Equal(4, slots.Take());
    }
}
