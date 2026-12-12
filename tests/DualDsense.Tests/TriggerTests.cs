using DualDsense.Core.Triggers;

namespace DualDsense.Tests;

public class TriggerTests
{
    private static string Hex(TriggerEffect e) => e.ToString();

    [Fact]
    public void Feedback_full_strength_from_start()
    {
        Assert.Equal("21FF03FFFFFF3F00000000", Hex(TriggerEffect.Feedback(0, 8)));
    }

    [Fact]
    public void Feedback_from_middle_only_marks_later_zones()
    {
        // Zonas 5..9 com força 1 (valor 0) -> só os bits de zona ativa.
        Assert.Equal("21E00300000000000000" + "00", Hex(TriggerEffect.Feedback(5, 1)));
    }

    [Fact]
    public void Weapon_vector()
    {
        Assert.Equal("25840007000000000000" + "00", Hex(TriggerEffect.Weapon(2, 7, 8)));
    }

    [Fact]
    public void Vibration_vector()
    {
        Assert.Equal("26FF03FFFFFF3F00001E00", Hex(TriggerEffect.Vibration(0, 8, 30)));
    }

    [Fact]
    public void Bow_galloping_and_machine_vectors()
    {
        Assert.Equal("2212001A00000000000000", Hex(TriggerEffect.Bow(1, 4, 3, 4)));
        Assert.Equal("23010214050000000000" + "00", Hex(TriggerEffect.Galloping(0, 9, 2, 4, 5)));
        Assert.Equal("2702022705050000000000", Hex(TriggerEffect.Machine(1, 9, 7, 4, 5, 5)));
    }

    [Theory]
    [InlineData(-1, 4)]
    [InlineData(10, 4)]
    [InlineData(0, 0)]
    [InlineData(0, 9)]
    public void Invalid_feedback_turns_off(int position, int strength)
    {
        Assert.Equal(TriggerEffect.Off, TriggerEffect.Feedback(position, strength));
    }

    [Fact]
    public void Off_effect_uses_off_mode()
    {
        Assert.True(TriggerEffect.Off.IsOff);
        Assert.Equal(TriggerEffect.ModeOff, TriggerEffect.Off.Mode);
    }

    [Fact]
    public void Mapper_clamps_out_of_range_parameters_instead_of_failing()
    {
        var effect = TriggerConfig.Of(TriggerMode.Resistance, 99, 99).Effect;
        Assert.Equal(TriggerEffect.Feedback(9, 8), effect);

        var gun = TriggerConfig.Of(TriggerMode.SemiAutomaticGun, 0, 0, 8).Effect;
        Assert.Equal(TriggerEffect.Weapon(2, 3, 8), gun);
    }

    [Fact]
    public void Mapper_zero_force_turns_off()
    {
        Assert.True(TriggerConfig.Of(TriggerMode.Resistance, 0, 0).Effect.IsOff);
        Assert.True(TriggerConfig.Of(TriggerMode.VibrateTrigger, 0).Effect.IsOff);
        Assert.True(TriggerConfig.Normal.Effect.IsOff);
    }

    [Fact]
    public void Mapper_machine_period_in_tenths_of_second()
    {
        var effect = TriggerConfig.Of(TriggerMode.Machine, 1, 9, 7, 4, 5, 0.5).Effect;
        Assert.Equal(TriggerEffect.Machine(1, 9, 7, 4, 5, 5), effect);
    }

    [Fact]
    public void Custom_raw_values_pass_through()
    {
        var config = new TriggerConfig
        {
            Mode = TriggerMode.CustomTriggerValue,
            CustomMode = CustomTriggerMode.PulseAB,
            Parameters = [10, 255, 0, 0, 0, 0, 0],
        };
        Assert.Equal("260AFF00000000000000" + "00", Hex(config.Effect));
    }

    [Fact]
    public void Every_mode_has_metadata_and_its_defaults_produce_an_effect()
    {
        foreach (var mode in Enum.GetValues<TriggerMode>())
        {
            var info = TriggerModeInfo.Get(mode);
            Assert.Equal(mode, info.Mode);
            var config = info.CreateDefault();
            Assert.Equal(info.Parameters.Count, config.Parameters.Length);
            bool expectsOff = mode is TriggerMode.Normal or TriggerMode.CustomTriggerValue;
            Assert.Equal(expectsOff, config.Effect.IsOff);
        }
    }

    [Fact]
    public void Config_equality_compares_parameters_by_value()
    {
        Assert.Equal(TriggerConfig.Of(TriggerMode.Bow, 1, 2, 3, 4), TriggerConfig.Of(TriggerMode.Bow, 1, 2, 3, 4));
        Assert.NotEqual(TriggerConfig.Of(TriggerMode.Bow, 1, 2, 3, 4), TriggerConfig.Of(TriggerMode.Bow, 1, 2, 3, 5));
    }
}
