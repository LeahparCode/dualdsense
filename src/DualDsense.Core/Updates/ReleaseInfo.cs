using System.Globalization;
using System.Text.Json;

namespace DualDsense.Core.Updates;

/// <summary>Um arquivo anexado a uma release do GitHub.</summary>
public sealed record ReleaseAsset(string Name, string DownloadUrl, long Size);

/// <summary>Os dados de uma release que importam para atualizar o app.</summary>
public sealed record ReleaseInfo(Version Version, string Tag, string PageUrl, string Notes, IReadOnlyList<ReleaseAsset> Assets)
{
    /// <summary>Executável da versão leve (precisa do .NET Desktop Runtime).</summary>
    public const string LightAssetName = "DualDsense.exe";

    /// <summary>Versão completa, compactada (não precisa instalar nada).</summary>
    public const string FullAssetName = "DualDsense-completo.zip";

    /// <summary>Somas SHA-256 de todos os arquivos da release.</summary>
    public const string ChecksumsAssetName = "SHA256SUMS.txt";

    public ReleaseAsset? Asset(string name) =>
        Assets.FirstOrDefault(a => string.Equals(a.Name, name, StringComparison.OrdinalIgnoreCase));

    public bool IsNewerThan(Version current) => Version > Normalize(current);

    /// <summary>
    /// Lê a resposta de <c>GET /repos/{dono}/{repo}/releases/latest</c>. Devolve <c>null</c> se a release
    /// for rascunho, pré-lançamento ou se a tag não tiver uma versão reconhecível.
    /// </summary>
    public static ReleaseInfo? ParseGitHub(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object ||
                Bool(root, "draft") || Bool(root, "prerelease") ||
                !TryParseVersion(Str(root, "tag_name"), out var version))
            {
                return null;
            }

            var assets = new List<ReleaseAsset>();
            if (root.TryGetProperty("assets", out var list) && list.ValueKind == JsonValueKind.Array)
            {
                foreach (var a in list.EnumerateArray())
                {
                    string name = Str(a, "name");
                    string url = Str(a, "browser_download_url");
                    long size = a.TryGetProperty("size", out var s) && s.TryGetInt64(out long n) ? n : 0;
                    if (name.Length > 0 && url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                    {
                        assets.Add(new ReleaseAsset(name, url, size));
                    }
                }
            }

            return new ReleaseInfo(version, Str(root, "tag_name"), Str(root, "html_url"), Str(root, "body"), assets);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>Aceita "v1.0.13", "1.0.13" ou "DualDsense 1.0.13"; sempre com 3 partes.</summary>
    public static bool TryParseVersion(string? tag, out Version version)
    {
        version = new Version(0, 0, 0);
        if (string.IsNullOrWhiteSpace(tag))
        {
            return false;
        }

        string text = tag.Trim();
        int start = text.IndexOfAny("0123456789".ToCharArray());
        if (start < 0)
        {
            return false;
        }

        text = new string(text[start..].TakeWhile(c => char.IsDigit(c) || c == '.').ToArray()).TrimEnd('.');
        if (!Version.TryParse(text.Contains('.', StringComparison.Ordinal) ? text : text + ".0", out var parsed))
        {
            return false;
        }

        version = Normalize(parsed);
        return true;
    }

    /// <summary>Compara só maior.menor.revisão (o 4º número do assembly é ignorado).</summary>
    public static Version Normalize(Version v) => new(v.Major, Math.Max(0, v.Minor), Math.Max(0, v.Build));

    /// <summary>Lê um SHA256SUMS.txt (formato do sha256sum: "hash  nome" ou "hash *nome").</summary>
    public static IReadOnlyDictionary<string, string> ParseChecksums(string text)
    {
        var sums = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (string raw in text.Split('\n'))
        {
            string line = raw.Trim();
            int space = line.IndexOf(' ', StringComparison.Ordinal);
            if (space != 64)
            {
                continue;
            }

            string hash = line[..64];
            string name = line[64..].TrimStart(' ', '*').Trim();
            if (name.Length > 0 && hash.All(Uri.IsHexDigit))
            {
                sums[name] = hash.ToLower(CultureInfo.InvariantCulture);
            }
        }

        return sums;
    }

    private static string Str(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? string.Empty : string.Empty;

    private static bool Bool(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.True;
}
