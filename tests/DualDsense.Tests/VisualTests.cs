using DualDsense.Core.Graphics;
using DualDsense.Core.Settings;

namespace DualDsense.Tests;

public class VisualTests
{
    [Fact]
    public void Parses_absolute_commands()
    {
        var cmds = SvgPath.Parse("M 10 20 L 30 40 C 1 2 3 4 5 6 Q 7 8 9 10 Z");
        Assert.Equal(
        [
            new PathCommand(PathCommandKind.MoveTo, X: 10, Y: 20),
            new PathCommand(PathCommandKind.LineTo, X: 30, Y: 40),
            new PathCommand(PathCommandKind.CubicTo, 1, 2, 3, 4, 5, 6),
            new PathCommand(PathCommandKind.QuadTo, 7, 8, X: 9, Y: 10),
            new PathCommand(PathCommandKind.Close),
        ], cmds);
    }

    [Fact]
    public void Parses_relative_and_shorthand_commands()
    {
        var cmds = SvgPath.Parse("m10,10 l5-5 h10 v-2.5e1 z");
        Assert.Equal(new PathCommand(PathCommandKind.LineTo, X: 15, Y: 5), cmds[1]);
        Assert.Equal(new PathCommand(PathCommandKind.LineTo, X: 25, Y: 5), cmds[2]);
        Assert.Equal(new PathCommand(PathCommandKind.LineTo, X: 25, Y: -20), cmds[3]);
        Assert.Equal(PathCommandKind.Close, cmds[4].Kind);
    }

    [Fact]
    public void Implicit_lineto_after_moveto()
    {
        var cmds = SvgPath.Parse("M 0 0 10 10 20 0");
        Assert.Equal(3, cmds.Count);
        Assert.All(cmds.Skip(1), c => Assert.Equal(PathCommandKind.LineTo, c.Kind));
    }

    [Fact]
    public void Empty_path_is_empty_and_garbage_throws()
    {
        Assert.Empty(SvgPath.Parse(""));
        Assert.Throws<FormatException>(() => SvgPath.Parse("M 1"));
        Assert.Throws<FormatException>(() => SvgPath.Parse("A 1 1 0 0 0 5 5"));
    }

    [Fact]
    public void Static_light_uses_color_and_brightness()
    {
        var c = LightEffects.Compute(LightEffect.Static, new Rgb(200, 100, 50), default, 5, 50, -1, 1234);
        Assert.Equal(new Rgb(100, 50, 25), c);
    }

    [Fact]
    public void Rainbow_cycles_through_hues()
    {
        double period = LightEffects.PeriodMs(5);
        var start = LightEffects.Compute(LightEffect.Rainbow, default, default, 5, 100, -1, 0);
        var third = LightEffects.Compute(LightEffect.Rainbow, default, default, 5, 100, -1, (long)(period / 3));
        Assert.Equal(new Rgb(255, 0, 0), start);
        Assert.Equal(new Rgb(0, 255, 0), third);
    }

    [Fact]
    public void Breathing_goes_dim_and_bright()
    {
        double period = LightEffects.PeriodMs(3);
        var color = new Rgb(0, 0, 255);
        var dim = LightEffects.Compute(LightEffect.Breathing, color, default, 3, 100, -1, 0);
        var bright = LightEffects.Compute(LightEffect.Breathing, color, default, 3, 100, -1, (long)(period / 2));
        Assert.True(dim.B < 40);
        Assert.Equal(255, bright.B);
    }

    [Fact]
    public void Two_colors_reach_both_ends_and_strobe_turns_off()
    {
        double period = LightEffects.PeriodMs(1);
        var a = new Rgb(255, 0, 0);
        var b = new Rgb(0, 0, 255);
        Assert.Equal(a, LightEffects.Compute(LightEffect.TwoColors, a, b, 1, 100, -1, 0));
        Assert.Equal(b, LightEffects.Compute(LightEffect.TwoColors, a, b, 1, 100, -1, (long)(period / 2)));
        Assert.Equal(new Rgb(0, 0, 0), LightEffects.Compute(LightEffect.Strobe, a, b, 1, 100, -1, (long)(period * 0.75)));
    }

    [Fact]
    public void Speed_maps_to_slower_and_faster_periods()
    {
        Assert.Equal(12000, LightEffects.PeriodMs(1), 3);
        Assert.Equal(600, LightEffects.PeriodMs(10), 3);
        Assert.True(LightEffects.PeriodMs(4) > LightEffects.PeriodMs(5));
        Assert.Equal(LightEffects.PeriodMs(1), LightEffects.PeriodMs(-3));
    }

    [Fact]
    public void Battery_effect_and_old_setting_migration()
    {
        Assert.Equal(ColorUtil.BatteryColor(30), LightEffects.Compute(LightEffect.Battery, default, default, 1, 100, 30, 0));

        var migrated = new AppSettings { Profiles = [new Profile { LightShowsBattery = true }] }.Normalize();
        Assert.Equal(LightEffect.Battery, migrated.GetActiveProfile().LightEffect);
        Assert.False(migrated.GetActiveProfile().LightShowsBattery);
    }

    [Fact]
    public void Profile_normalizes_light_fields()
    {
        var p = new AppSettings
        {
            Profiles = [new Profile { LightSpeed = 99, LightBrightness = 0, LightColor2 = "nope", LightEffect = (LightEffect)77 }],
        }.Normalize().GetActiveProfile();
        Assert.Equal(10, p.LightSpeed);
        Assert.Equal(5, p.LightBrightness);
        Assert.Equal("#FF3B5C", p.LightColor2);
        Assert.Equal(LightEffect.Static, p.LightEffect);
    }
}
