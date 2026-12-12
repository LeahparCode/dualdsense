using System.Globalization;
using System.Text.RegularExpressions;
using DualDsense.Core.Triggers;

namespace DualDsense.Core.GameBridge;

/// <summary>
/// Lê o "arquivo de texto de gatilhos" do DualSenseX 1.x, que jogos antigos escrevem a cada frame:
/// <code>
/// LeftTrigger=GameCube
/// RightTrigger=CustomTriggerValue
/// CustomTriggerValueRightMode=VibrateResistance B
/// ForceRightTrigger=(10)(255)(0)(0)(0)(0)(0)
/// </code>
/// </summary>
public static partial class TextFileProtocol
{
    [GeneratedRegex(@"\(\s*([-+]?[0-9]*[.,]?[0-9]+)\s*\)")]
    private static partial Regex ForceValueRegex();

    public static IReadOnlyList<GameCommand> Parse(string text, int controllerIndex = 0)
    {
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (string rawLine in text.Split('\n'))
        {
            string line = rawLine.Trim();
            int eq = line.IndexOf('=');
            if (eq <= 0)
            {
                continue;
            }

            values[line[..eq].Trim()] = line[(eq + 1)..].Trim();
        }

        var commands = new List<GameCommand>(2);
        AddSide(values, "Left", TriggerSide.Left, controllerIndex, commands);
        AddSide(values, "Right", TriggerSide.Right, controllerIndex, commands);
        return commands;
    }

    private static void AddSide(Dictionary<string, string> values, string name, TriggerSide side, int index, List<GameCommand> commands)
    {
        if (!values.TryGetValue(name + "Trigger", out string? modeText) ||
            !Enum.TryParse<TriggerMode>(modeText.Replace(" ", string.Empty, StringComparison.Ordinal), ignoreCase: true, out var mode) ||
            !Enum.IsDefined(mode))
        {
            return;
        }

        var config = new TriggerConfig { Mode = mode };

        if (mode == TriggerMode.VibrateTrigger)
        {
            double intensity = values.TryGetValue("VibrateTriggerIntensity", out string? v) && TryParseNumber(v, out double d) ? d : 30;
            config = config with { Parameters = [intensity] };
        }
        else
        {
            if (mode == TriggerMode.CustomTriggerValue &&
                values.TryGetValue($"CustomTriggerValue{name}Mode", out string? customText) &&
                Enum.TryParse<CustomTriggerMode>(customText.Replace(" ", string.Empty, StringComparison.Ordinal), ignoreCase: true, out var custom) &&
                Enum.IsDefined(custom))
            {
                config = config with { CustomMode = custom };
            }

            if (values.TryGetValue($"Force{name}Trigger", out string? forceText))
            {
                config = config with { Parameters = ParseForces(forceText) };
            }
        }

        commands.Add(new TriggerCommand(index, side, config));
    }

    internal static double[] ParseForces(string text)
    {
        var result = new List<double>();
        foreach (Match match in ForceValueRegex().Matches(text))
        {
            if (TryParseNumber(match.Groups[1].Value, out double d))
            {
                result.Add(d);
            }
        }

        return result.ToArray();
    }

    private static bool TryParseNumber(string text, out double value) =>
        double.TryParse(text.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out value);
}
