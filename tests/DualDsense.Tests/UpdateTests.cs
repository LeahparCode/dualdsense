using DualDsense.Core.Updates;
using Xunit;

namespace DualDsense.Tests;

public class UpdateTests
{
    private const string Hash = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";

    [Theory]
    [InlineData("v1.0.13", 1, 0, 13)]
    [InlineData("1.0.13", 1, 0, 13)]
    [InlineData("DualDsense v2.1", 2, 1, 0)]
    [InlineData("v3", 3, 0, 0)]
    public void ReadsVersionFromTag(string tag, int major, int minor, int build)
    {
        Assert.True(ReleaseInfo.TryParseVersion(tag, out var version));
        Assert.Equal(new Version(major, minor, build), version);
    }

    [Theory]
    [InlineData("")]
    [InlineData("latest")]
    public void RejectsTagWithoutVersion(string tag) => Assert.False(ReleaseInfo.TryParseVersion(tag, out _));

    [Fact]
    public void ParsesGitHubRelease()
    {
        const string json = """
            {
              "tag_name": "v1.0.13", "html_url": "https://github.com/x/y/releases/tag/v1.0.13",
              "body": "Novidades", "draft": false, "prerelease": false,
              "assets": [
                { "name": "DualDsense.exe", "browser_download_url": "https://github.com/x/y/releases/download/v1.0.13/DualDsense.exe", "size": 1234 },
                { "name": "SHA256SUMS.txt", "browser_download_url": "https://github.com/x/y/releases/download/v1.0.13/SHA256SUMS.txt", "size": 99 },
                { "name": "inseguro.exe", "browser_download_url": "http://exemplo/inseguro.exe", "size": 1 }
              ]
            }
            """;
        var release = ReleaseInfo.ParseGitHub(json);

        Assert.NotNull(release);
        Assert.Equal(new Version(1, 0, 13), release.Version);
        Assert.Equal(1234, release.Asset(ReleaseInfo.LightAssetName)!.Size);
        Assert.NotNull(release.Asset(ReleaseInfo.ChecksumsAssetName));
        Assert.Null(release.Asset("inseguro.exe")); // só links https
        Assert.True(release.IsNewerThan(new Version(1, 0, 12, 0)));
        Assert.False(release.IsNewerThan(new Version(1, 0, 13, 0)));
        Assert.False(release.IsNewerThan(new Version(1, 1, 0)));
    }

    [Theory]
    [InlineData("""{ "tag_name": "v9.0.0", "draft": true }""")]
    [InlineData("""{ "tag_name": "v9.0.0", "prerelease": true }""")]
    [InlineData("""{ "message": "Not Found" }""")]
    [InlineData("não é json")]
    public void IgnoresUnusableReleases(string json) => Assert.Null(ReleaseInfo.ParseGitHub(json));

    [Fact]
    public void ParsesChecksums()
    {
        string text = $"{Hash}  DualDsense.exe\n{Hash.ToUpperInvariant()} *DualDsense-completo.zip\nlixo\n";
        var sums = ReleaseInfo.ParseChecksums(text);

        Assert.Equal(2, sums.Count);
        Assert.Equal(Hash, sums["DualDsense.exe"]);
        Assert.Equal(Hash, sums["dualdsense-completo.zip"]);
    }
}
