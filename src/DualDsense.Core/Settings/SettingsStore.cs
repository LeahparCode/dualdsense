using System.Text.Json;
using System.Text.Json.Serialization;

namespace DualDsense.Core.Settings;

[JsonSourceGenerationOptions(
    WriteIndented = true,
    UseStringEnumConverter = true,
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    ReadCommentHandling = JsonCommentHandling.Skip,
    AllowTrailingCommas = true)]
[JsonSerializable(typeof(AppSettings))]
internal sealed partial class SettingsJsonContext : JsonSerializerContext;

/// <summary>
/// Lê e grava as configurações em JSON. A gravação é atômica (arquivo temporário + troca),
/// e um arquivo corrompido é guardado como .bak em vez de derrubar o app.
/// </summary>
public sealed class SettingsStore
{
    private readonly object _gate = new();

    public SettingsStore(string filePath) => FilePath = filePath;

    public string FilePath { get; }

    public static string DefaultDirectory =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DualDsense");

    public static SettingsStore CreateDefault() => new(Path.Combine(DefaultDirectory, "settings.json"));

    public AppSettings Load()
    {
        lock (_gate)
        {
            if (!File.Exists(FilePath))
            {
                return new AppSettings().Normalize();
            }

            try
            {
                string json = File.ReadAllText(FilePath);
                var settings = JsonSerializer.Deserialize(json, SettingsJsonContext.Default.AppSettings);
                return (settings ?? new AppSettings()).Normalize();
            }
            catch (Exception ex) when (ex is JsonException or IOException or NotSupportedException)
            {
                TryBackupCorrupt();
                return new AppSettings().Normalize();
            }
        }
    }

    public void Save(AppSettings settings)
    {
        lock (_gate)
        {
            string? directory = Path.GetDirectoryName(FilePath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            string json = JsonSerializer.Serialize(settings.Normalize(), SettingsJsonContext.Default.AppSettings);
            string temp = FilePath + ".tmp";
            File.WriteAllText(temp, json);
            File.Move(temp, FilePath, overwrite: true);
        }
    }

    public static string Serialize(AppSettings settings) =>
        JsonSerializer.Serialize(settings, SettingsJsonContext.Default.AppSettings);

    public static AppSettings? Deserialize(string json) =>
        JsonSerializer.Deserialize(json, SettingsJsonContext.Default.AppSettings);

    private void TryBackupCorrupt()
    {
        try
        {
            File.Copy(FilePath, FilePath + ".bak", overwrite: true);
        }
        catch (IOException)
        {
            // Sem backup não é motivo para impedir o app de abrir.
        }
    }
}
