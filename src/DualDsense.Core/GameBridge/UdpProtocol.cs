using System.Globalization;
using System.Text;
using System.Text.Json;
using DualDsense.Core.Protocol;
using DualDsense.Core.Triggers;

namespace DualDsense.Core.GameBridge;

/// <summary>
/// Lê pacotes JSON no protocolo UDP dos mods de gatilhos adaptativos para PC:
/// <c>{"instructions":[{"type":1,"parameters":[0,1,13,0,8]}]}</c>.
/// Enums podem vir como número ou como nome; instruções inválidas são ignoradas sem derrubar o pacote.
/// </summary>
public static class UdpProtocol
{
    /// <summary>Porta padrão do protocolo, a que os mods usam.</summary>
    public const int DefaultPort = 6969;

    private enum InstructionType
    {
        Invalid = 0,
        TriggerUpdate = 1,
        RGBUpdate = 2,
        PlayerLED = 3,
        TriggerThreshold = 4,
        MicLED = 5,
        PlayerLEDNewRevision = 6,
        ResetToUserSettings = 7,
    }

    public static IReadOnlyList<GameCommand> Parse(ReadOnlySpan<byte> utf8Json)
    {
        var commands = new List<GameCommand>();
        JsonDocument doc;
        try
        {
            doc = JsonDocument.Parse(utf8Json.ToArray(), new JsonDocumentOptions { AllowTrailingCommas = true });
        }
        catch (JsonException)
        {
            return commands;
        }

        using (doc)
        {
            if (doc.RootElement.ValueKind != JsonValueKind.Object ||
                !TryGetPropertyIgnoreCase(doc.RootElement, "instructions", out var instructions) ||
                instructions.ValueKind != JsonValueKind.Array)
            {
                return commands;
            }

            foreach (var instruction in instructions.EnumerateArray())
            {
                var command = ParseInstruction(instruction);
                if (command is not null)
                {
                    commands.Add(command);
                }
            }
        }

        return commands;
    }

    private static GameCommand? ParseInstruction(JsonElement instruction)
    {
        if (instruction.ValueKind != JsonValueKind.Object ||
            !TryGetPropertyIgnoreCase(instruction, "type", out var typeElement) ||
            !TryGetPropertyIgnoreCase(instruction, "parameters", out var parametersElement) ||
            parametersElement.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        var type = ReadEnum<InstructionType>(typeElement) ?? InstructionType.Invalid;
        var p = parametersElement.EnumerateArray().ToArray();
        if (p.Length == 0)
        {
            return null;
        }

        int index = ReadInt(p[0]) ?? 0;

        return type switch
        {
            InstructionType.TriggerUpdate => ParseTrigger(index, p),
            InstructionType.TriggerThreshold when p.Length >= 3 && ReadSide(p[1]) is { } side =>
                new TriggerThresholdCommand(index, side, ToByte(ReadInt(p[2]) ?? 0)),
            InstructionType.RGBUpdate when p.Length >= 4 =>
                new LightbarCommand(index, ToByte(ReadInt(p[1]) ?? 0), ToByte(ReadInt(p[2]) ?? 0), ToByte(ReadInt(p[3]) ?? 0)),
            InstructionType.PlayerLED when p.Length >= 6 => new PlayerLedCommand(index, ReadLedBools(p)),
            InstructionType.PlayerLEDNewRevision when p.Length >= 2 => new PlayerLedCommand(index, NewRevisionLeds(ReadInt(p[1]) ?? 5)),
            InstructionType.MicLED when p.Length >= 2 => new MicLedCommand(index, MicFromProtocol(ReadInt(p[1]) ?? 2)),
            InstructionType.ResetToUserSettings => new ResetCommand(index),
            _ => null,
        };
    }

    private static TriggerCommand? ParseTrigger(int index, JsonElement[] p)
    {
        if (p.Length < 3 || ReadSide(p[1]) is not { } side || ReadEnum<TriggerMode>(p[2]) is not { } mode)
        {
            return null;
        }

        var config = new TriggerConfig { Mode = mode };
        int first = 3;
        if (mode == TriggerMode.CustomTriggerValue)
        {
            var custom = p.Length > 3 ? ReadEnum<CustomTriggerMode>(p[3]) : null;
            config = config with { CustomMode = custom ?? CustomTriggerMode.Off };
            first = 4;
        }

        var values = new List<double>();
        for (int i = first; i < p.Length; i++)
        {
            values.Add(ReadDouble(p[i]) ?? 0);
        }

        return new TriggerCommand(index, side, config with { Parameters = values.ToArray() });
    }

    /// <summary>Resposta enviada de volta ao jogo; o texto de "Status" é o que os mods esperam receber.</summary>
    public static byte[] BuildResponse(bool controllerConnected, int batteryLevel, DateTime now)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            writer.WriteString("Status", "DSX Received UDP Instructions");
            writer.WriteString("TimeReceived", now.ToString("O", CultureInfo.InvariantCulture));
            writer.WriteBoolean("isControllerConnected", controllerConnected);
            writer.WriteNumber("BatteryLevel", Math.Max(batteryLevel, 0));
            writer.WriteEndObject();
        }

        return stream.ToArray();
    }

    internal static byte NewRevisionLeds(int value) => value switch
    {
        0 => PlayerLedPatterns.Player1,
        1 => PlayerLedPatterns.Player2,
        2 => PlayerLedPatterns.Player3,
        3 => PlayerLedPatterns.Player4,
        4 => PlayerLedPatterns.All,
        _ => PlayerLedPatterns.Off,
    };

    // No protocolo: On = 0, Pulse = 1, Off = 2.
    internal static MicLedMode MicFromProtocol(int value) => value switch
    {
        0 => MicLedMode.On,
        1 => MicLedMode.Pulse,
        _ => MicLedMode.Off,
    };

    private static byte ReadLedBools(JsonElement[] p)
    {
        byte leds = 0;
        for (int i = 0; i < 5; i++)
        {
            var e = p[i + 1];
            bool on = e.ValueKind == JsonValueKind.True || (e.ValueKind == JsonValueKind.Number && e.TryGetInt32(out int n) && n != 0);
            if (on)
            {
                leds |= (byte)(1 << i);
            }
        }

        return leds;
    }

    private static TriggerSide? ReadSide(JsonElement e)
    {
        // No protocolo: Invalid = 0, Left = 1, Right = 2.
        if (e.ValueKind == JsonValueKind.Number && e.TryGetInt32(out int n))
        {
            return n switch { 1 => TriggerSide.Left, 2 => TriggerSide.Right, _ => null };
        }

        if (e.ValueKind == JsonValueKind.String)
        {
            return e.GetString()?.Trim().ToLowerInvariant() switch
            {
                "left" => TriggerSide.Left,
                "right" => TriggerSide.Right,
                _ => null,
            };
        }

        return null;
    }

    private static T? ReadEnum<T>(JsonElement e)
        where T : struct, Enum
    {
        if (e.ValueKind == JsonValueKind.Number && e.TryGetInt32(out int n) && Enum.IsDefined(typeof(T), n))
        {
            return (T)Enum.ToObject(typeof(T), n);
        }

        if (e.ValueKind == JsonValueKind.String)
        {
            string text = (e.GetString() ?? string.Empty).Replace(" ", string.Empty, StringComparison.Ordinal);
            if (Enum.TryParse<T>(text, ignoreCase: true, out var value) && Enum.IsDefined(value))
            {
                return value;
            }
        }

        return null;
    }

    private static int? ReadInt(JsonElement e) => ReadDouble(e) is { } d ? (int)Math.Round(d) : null;

    private static double? ReadDouble(JsonElement e) => e.ValueKind switch
    {
        JsonValueKind.Number => e.GetDouble(),
        JsonValueKind.True => 1,
        JsonValueKind.False => 0,
        JsonValueKind.String when double.TryParse(e.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out double d) => d,
        _ => null,
    };

    private static byte ToByte(int value) => (byte)Math.Clamp(value, 0, 255);

    private static bool TryGetPropertyIgnoreCase(JsonElement obj, string name, out JsonElement value)
    {
        foreach (var property in obj.EnumerateObject())
        {
            if (string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase))
            {
                value = property.Value;
                return true;
            }
        }

        value = default;
        return false;
    }

    /// <summary>Atalho para testes e ferramentas: converte texto em comandos.</summary>
    public static IReadOnlyList<GameCommand> Parse(string json) => Parse(Encoding.UTF8.GetBytes(json));
}
