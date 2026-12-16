using DualDsense.Core.Control;
using DualDsense.Core.Emulation;
using DualDsense.Core.GameBridge;
using DualDsense.Core.Protocol;
using DualDsense.Core.Settings;
using DualDsense.Core.Triggers;

namespace DualDsense.Tests;

public class ControlTests
{
    [Fact]
    public void Composer_uses_profile_then_game_then_reset()
    {
        var composer = new OutputComposer();
        composer.SetProfile(new Profile
        {
            LightColor = "#102030",
            RightTrigger = TriggerConfig.Of(TriggerMode.Resistance, 0, 8),
            PlayerNumber = 3,
        });

        var output = composer.Compose();
        Assert.Equal((0x10, 0x20, 0x30), (output.LightRed, output.LightGreen, output.LightBlue));
        Assert.Equal(TriggerEffect.Feedback(0, 8), output.RightTrigger);
        Assert.Equal(PlayerLedPatterns.Player3, output.PlayerLeds);
        Assert.False(composer.GameHasControl);

        composer.Apply(new TriggerCommand(0, TriggerSide.Right, TriggerConfig.Of(TriggerMode.Rigid)));
        composer.Apply(new LightbarCommand(0, 255, 0, 0));
        output = composer.Compose();
        Assert.Equal(TriggerEffect.SimpleRigid(0, 255), output.RightTrigger);
        Assert.Equal(255, output.LightRed);
        Assert.True(composer.GameHasControl);

        composer.Apply(new ResetCommand(0));
        output = composer.Compose();
        Assert.Equal(TriggerEffect.Feedback(0, 8), output.RightTrigger);
        Assert.Equal(0x10, output.LightRed);
        Assert.False(composer.GameHasControl);
    }

    [Fact]
    public void Automatic_player_leds_follow_the_controller_number()
    {
        var composer = new OutputComposer();
        composer.SetProfile(new Profile());
        Assert.Equal(PlayerLedPatterns.Player1, composer.Compose().PlayerLeds);

        composer.SetPlayerSlot(2);
        Assert.Equal(PlayerLedPatterns.Player2, composer.Compose().PlayerLeds);
        composer.SetPlayerSlot(4);
        Assert.Equal(PlayerLedPatterns.Player4, composer.Compose().PlayerLeds);
        composer.SetPlayerSlot(7);
        Assert.Equal(PlayerLedPatterns.All, composer.Compose().PlayerLeds);

        // Escolha fixa no perfil vale para todos; o jogo continua tendo prioridade.
        composer.SetProfile(new Profile { PlayerNumber = 3 });
        Assert.Equal(PlayerLedPatterns.Player3, composer.Compose().PlayerLeds);
        composer.Apply(new PlayerLedCommand(0, PlayerLedPatterns.Off));
        Assert.Equal(PlayerLedPatterns.Off, composer.Compose().PlayerLeds);
    }

    [Fact]
    public void Composer_scales_rumble_and_test_rumble_wins()
    {
        var composer = new OutputComposer();
        composer.SetProfile(new Profile { RumbleIntensity = 50 });
        composer.SetGameRumble(200, 100);
        var output = composer.Compose();
        Assert.Equal(100, output.RumbleLeft);
        Assert.Equal(50, output.RumbleRight);

        composer.SetTestRumble(255, 0);
        output = composer.Compose();
        Assert.Equal(255, output.RumbleLeft);
        Assert.Equal(50, output.RumbleRight);
    }

    [Fact]
    public void Composer_battery_light()
    {
        var composer = new OutputComposer();
        composer.SetProfile(new Profile { LightEffect = LightEffect.Battery });
        composer.SetBattery(5);
        var output = composer.Compose();
        Assert.Equal(255, output.LightRed);
        Assert.True(output.LightGreen < 40);
    }

    [Fact]
    public void Composer_raises_changed_only_on_real_rumble_changes()
    {
        var composer = new OutputComposer();
        int count = 0;
        composer.Changed += () => count++;
        composer.SetGameRumble(1, 1);
        composer.SetGameRumble(1, 1);
        composer.SetBattery(50);
        composer.SetBattery(50);
        Assert.Equal(2, count);
    }

    [Fact]
    public void Deadzone_centers_small_movements_and_keeps_full_range()
    {
        Assert.Equal(((byte)128, (byte)128), StickMath.ApplyDeadzone(135, 122, 0.1));
        var (x, _) = StickMath.ApplyDeadzone(255, 128, 0.1);
        Assert.Equal(255, x);
        var (x0, _) = StickMath.ApplyDeadzone(0, 128, 0.1);
        Assert.Equal(0, x0);
    }

    [Theory]
    [InlineData(0, false, short.MinValue)]
    [InlineData(255, false, short.MaxValue)]
    [InlineData(128, false, 0)]
    [InlineData(0, true, short.MaxValue)]
    [InlineData(255, true, short.MinValue)]
    public void Xbox_axis_conversion(byte input, bool invert, short expected)
    {
        Assert.Equal(expected, StickMath.ToXboxAxis(input, invert));
    }

    [Fact]
    public void Xbox_mapping_uses_physical_positions()
    {
        var state = ControllerState.Neutral with
        {
            Buttons = Buttons.Cross | Buttons.Square | Buttons.Options | Buttons.PS | Buttons.Touchpad,
            DPad = DPad.DownLeft,
            L2 = 50,
            R2 = 255,
        };
        var x = XboxMapping.Map(state, new EmulationOptions { LeftTriggerThreshold = 60 });
        Assert.Equal(XboxMapping.A | XboxMapping.X | XboxMapping.Start | XboxMapping.Guide | XboxMapping.Back |
                     XboxMapping.Down | XboxMapping.Left, x.Buttons);
        Assert.Equal(0, x.LeftTrigger);
        Assert.Equal(255, x.RightTrigger);
    }

    [Fact]
    public void Ds4_report_copies_buttons_motion_and_touch()
    {
        var state = ControllerState.Neutral with
        {
            RawButtons0 = 0x28,  // Cross + direcional ausente
            RawButtons1 = 0x21,  // L1 + Options
            RawButtons2 = 0x05,  // PS + Mute
            Buttons = Buttons.Cross | Buttons.L1 | Buttons.Options | Buttons.PS | Buttons.Mute,
            GyroY = -500,
            AccelZ = 8000,
            Touch1 = new TouchPoint(true, 3, 1000, 1079),
            BatteryPercent = 55,
            BatteryStatus = BatteryStatus.Charging,
        };
        var builder = new Ds4ReportBuilder();
        var r = new byte[Ds4ReportBuilder.ReportSize];
        builder.Write(state, new EmulationOptions { MapMuteButton = true }, r);

        Assert.Equal(0x28, r[4]);
        Assert.Equal(0x21, r[5]);
        Assert.Equal(0x03, r[6]); // PS + touchpad (mute mapeado)
        Assert.Equal(-500, BitConverter.ToInt16(r, 14));
        Assert.Equal(8000, BitConverter.ToInt16(r, 22));
        Assert.Equal(0x15, r[29]);
        Assert.Equal(3, r[34]);  // toque ativo, id 3
        int x = r[35] | ((r[36] & 0x0F) << 8);
        int y = (r[36] >> 4) | (r[37] << 4);
        Assert.Equal(1000, x);
        Assert.InRange(y, 935, 942);
    }

    [Fact]
    public void Activity_tracker_ignores_small_noise()
    {
        var tracker = new ActivityTracker(0);
        tracker.Update(ControllerState.Neutral with { LeftX = 135 }, TimeSpan.FromMinutes(5).Ticks);
        Assert.Equal(TimeSpan.FromMinutes(5), tracker.IdleFor(TimeSpan.FromMinutes(5).Ticks));

        tracker.Update(ControllerState.Neutral with { Buttons = Buttons.Cross }, TimeSpan.FromMinutes(6).Ticks);
        Assert.Equal(TimeSpan.Zero, tracker.IdleFor(TimeSpan.FromMinutes(6).Ticks));
    }
}
