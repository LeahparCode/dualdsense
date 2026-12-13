using System.Text;
using System.Text.Json;
using DualDsense.Core.GameBridge;
using DualDsense.Core.Protocol;
using DualDsense.Core.Triggers;

namespace DualDsense.Tests;

public class GameBridgeTests
{
    [Fact]
    public void Parses_packet_in_the_newtonsoft_format_sent_by_mods()
    {
        // Instruction[7] do exemplo oficial: posições não usadas chegam com type 0 e parameters null.
        const string json = """
        {"instructions":[
          {"type":1,"parameters":[0,2,13,2,6]},
          {"type":4,"parameters":[0,1,120]},
          {"type":2,"parameters":[0,255,64,0]},
          {"type":3,"parameters":[0,true,false,true,false,true]},
          {"type":5,"parameters":[0,1]},
          {"type":6,"parameters":[0,1]},
          {"type":0,"parameters":null}
        ]}
        """;

        var commands = UdpProtocol.Parse(json);

        Assert.Equal(6, commands.Count);
        var trigger = Assert.IsType<TriggerCommand>(commands[0]);
        Assert.Equal(TriggerSide.Right, trigger.Side);
        Assert.Equal(TriggerConfig.Of(TriggerMode.Resistance, 2, 6), trigger.Config);

        var threshold = Assert.IsType<TriggerThresholdCommand>(commands[1]);
        Assert.Equal(TriggerSide.Left, threshold.Side);
        Assert.Equal(120, threshold.Threshold);

        Assert.Equal(new LightbarCommand(0, 255, 64, 0), commands[2]);
        Assert.Equal(new PlayerLedCommand(0, 0b10101), commands[3]);
        Assert.Equal(new MicLedCommand(0, MicLedMode.Pulse), commands[4]);
        Assert.Equal(new PlayerLedCommand(0, PlayerLedPatterns.Player2), commands[5]);
    }

    [Fact]
    public void Parses_custom_trigger_value_with_mode_and_seven_values()
    {
        var commands = UdpProtocol.Parse("""{"instructions":[{"type":1,"parameters":[0,1,12,8,0,101,255,255,0,0,0]}]}""");
        var t = Assert.IsType<TriggerCommand>(Assert.Single(commands));
        Assert.Equal(CustomTriggerMode.PulseAB, t.Config.CustomMode);
        Assert.Equal([0, 101, 255, 255, 0, 0, 0], t.Config.Parameters);
    }

    [Fact]
    public void Accepts_enum_names_and_numeric_strings()
    {
        var commands = UdpProtocol.Parse("""{"Instructions":[{"Type":"TriggerUpdate","Parameters":["0","Left","Machine",1,9,7,7,10,"0.5"]}]}""");
        var t = Assert.IsType<TriggerCommand>(Assert.Single(commands));
        Assert.Equal(TriggerMode.Machine, t.Config.Mode);
        Assert.Equal(0.5, t.Config.Parameters[^1]);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("[]")]
    [InlineData("""{"instructions":5}""")]
    [InlineData("""{"instructions":[{"type":1,"parameters":[0,9,13]}]}""")]
    [InlineData("""{"instructions":[{"type":1,"parameters":[0,1,999]}]}""")]
    public void Ignores_garbage_without_throwing(string json)
    {
        Assert.Empty(UdpProtocol.Parse(json));
    }

    [Fact]
    public void Reset_instruction_is_recognized()
    {
        Assert.IsType<ResetCommand>(Assert.Single(UdpProtocol.Parse("""{"instructions":[{"type":7,"parameters":[0]}]}""")));
    }

    [Fact]
    public void Response_matches_the_shape_mods_expect()
    {
        var bytes = UdpProtocol.BuildResponse(true, 85, new DateTime(2026, 1, 2, 3, 4, 5));
        using var doc = JsonDocument.Parse(bytes);
        Assert.Equal("DSX Received UDP Instructions", doc.RootElement.GetProperty("Status").GetString());
        Assert.True(doc.RootElement.GetProperty("isControllerConnected").GetBoolean());
        Assert.Equal(85, doc.RootElement.GetProperty("BatteryLevel").GetInt32());
        Assert.False(string.IsNullOrEmpty(doc.RootElement.GetProperty("TimeReceived").GetString()));
    }

    [Fact]
    public void Text_file_with_custom_and_gamecube()
    {
        const string text = "LeftTrigger=GameCube\r\nRightTrigger=CustomTriggerValue\r\nCustomTriggerValueRightMode=VibrateResistance B\r\nForceRightTrigger=(10)(255)(0)(0)(0)(0)(0)\r\n";
        var commands = TextFileProtocol.Parse(text);
        Assert.Equal(2, commands.Count);
        var left = Assert.IsType<TriggerCommand>(commands[0]);
        Assert.Equal(TriggerMode.GameCube, left.Config.Mode);
        var right = Assert.IsType<TriggerCommand>(commands[1]);
        Assert.Equal(CustomTriggerMode.VibrateResistanceB, right.Config.CustomMode);
        Assert.Equal([10, 255, 0, 0, 0, 0, 0], right.Config.Parameters);
    }

    [Fact]
    public void Text_file_vibrate_intensity_and_decimal_force()
    {
        var commands = TextFileProtocol.Parse("LeftTrigger=Machine\nForceLeftTrigger=(0)(9)(7)(7)(10)(1,8)\nRightTrigger=VibrateTrigger\nVibrateTriggerIntensity= 10");
        var left = Assert.IsType<TriggerCommand>(commands[0]);
        Assert.Equal([0, 9, 7, 7, 10, 1.8], left.Config.Parameters);
        var right = Assert.IsType<TriggerCommand>(commands[1]);
        Assert.Equal([10], right.Config.Parameters);
    }

    [Fact]
    public void Text_file_ignores_unknown_modes()
    {
        Assert.Empty(TextFileProtocol.Parse("LeftTrigger=Banana\nfoo"));
    }

    [Fact]
    public void Udp_parse_accepts_bytes()
    {
        var bytes = Encoding.ASCII.GetBytes("""{"instructions":[{"type":2,"parameters":[0,1,2,3]}]}""");
        Assert.Single(UdpProtocol.Parse(bytes));
    }
}
