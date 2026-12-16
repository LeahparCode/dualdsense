using DualDsense.Core.Emulation;
using DualDsense.Core.Settings;
using DualDsense.Core.Triggers;

namespace DualDsense.Tests;

public sealed class SettingsTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dualdsense-tests-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    [Fact]
    public void Round_trips_profiles_and_triggers()
    {
        var store = new SettingsStore(Path.Combine(_dir, "settings.json"));
        var settings = new AppSettings
        {
            Profiles =
            [
                new Profile { Name = "Corrida", RightTrigger = TriggerConfig.Of(TriggerMode.Galloping, 0, 9, 2, 4, 5), Emulation = EmulationMode.DualShock4 },
                new Profile { Name = "Tiro", LightColor = "#FF0000" },
            ],
            ActiveProfile = "Tiro",
            UdpPort = 7000,
        };

        store.Save(settings);
        var loaded = store.Load();

        Assert.Equal(2, loaded.Profiles.Count);
        Assert.Equal("Tiro", loaded.GetActiveProfile().Name);
        Assert.Equal(TriggerConfig.Of(TriggerMode.Galloping, 0, 9, 2, 4, 5), loaded.Profiles[0].RightTrigger);
        Assert.Equal(EmulationMode.DualShock4, loaded.Profiles[0].Emulation);
        Assert.Equal(7000, loaded.UdpPort);
        Assert.Contains("\"galloping\"", File.ReadAllText(store.FilePath), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Corrupt_file_falls_back_to_defaults_and_keeps_backup()
    {
        Directory.CreateDirectory(_dir);
        string path = Path.Combine(_dir, "settings.json");
        File.WriteAllText(path, "{ isto não é json");
        var loaded = new SettingsStore(path).Load();
        Assert.Single(loaded.Profiles);
        Assert.True(File.Exists(path + ".bak"));
    }

    [Theory]
    [InlineData("{ \"startMinimized\": false, \"startWithWindows\": false }")]
    [InlineData("{ \"profiles\": null, \"activeProfile\": null }")]
    [InlineData("{ \"profiles\": [ null, { \"name\": null }, { \"name\": \"X\", \"leftTrigger\": null, \"lightColor\": null } ] }")]
    [InlineData("{}")]
    public void Partial_or_null_json_loads_with_defaults(string json)
    {
        Directory.CreateDirectory(_dir);
        string path = Path.Combine(_dir, "settings.json");
        File.WriteAllText(path, json);

        var loaded = new SettingsStore(path).Load();

        Assert.NotEmpty(loaded.Profiles);
        var profile = loaded.GetActiveProfile();
        Assert.False(string.IsNullOrWhiteSpace(profile.Name));
        Assert.NotNull(profile.LeftTrigger);
        Assert.NotNull(profile.RightTrigger);
        Assert.NotNull(profile.LeftTrigger.Parameters);
        Assert.True(ColorUtil.TryParseHex(profile.LightColor, out _));
        Assert.Equal(profile.Name, loaded.ActiveProfile);
        Assert.False(File.Exists(path + ".bak"));
    }

    [Fact]
    public void Missing_keys_keep_their_default_values()
    {
        // Um arquivo de uma versão antiga não tem as chaves novas: elas devem vir com o padrão, não com zero/falso.
        Directory.CreateDirectory(_dir);
        string path = Path.Combine(_dir, "settings.json");
        File.WriteAllText(path, """{ "startMinimized": false, "profiles": [ { "name": "Velho" } ] }""");

        var loaded = new SettingsStore(path).Load();
        var defaults = new AppSettings();
        var defaultProfile = new Profile();

        Assert.False(loaded.StartMinimized);
        Assert.Equal(defaults.UdpEnabled, loaded.UdpEnabled);
        Assert.Equal(defaults.CloseToTray, loaded.CloseToTray);
        Assert.Equal(defaults.ModPortFile, loaded.ModPortFile);
        Assert.Equal(defaults.IdleDisconnectMinutes, loaded.IdleDisconnectMinutes);
        Assert.Equal(defaults.LowBatteryWarning, loaded.LowBatteryWarning);
        Assert.Equal(defaults.UdpPort, loaded.UdpPort);

        var profile = loaded.GetActiveProfile();
        Assert.Equal("Velho", profile.Name);
        Assert.Equal(defaultProfile.Emulation, profile.Emulation);
        Assert.Equal(defaultProfile.PlayerNumber, profile.PlayerNumber);
        Assert.Equal(defaultProfile.RumbleIntensity, profile.RumbleIntensity);
        Assert.Equal(defaultProfile.LeftDeadzone, profile.LeftDeadzone);
        Assert.Equal(defaultProfile.LightColor, profile.LightColor);
    }

    [Fact]
    public void Old_default_low_battery_warning_moves_to_ten_percent()
    {
        var old = new AppSettings { SchemaVersion = 1, LowBatteryWarning = 15 }.Normalize();
        Assert.Equal(10, old.LowBatteryWarning);
        Assert.Equal(AppSettings.CurrentSchema, old.SchemaVersion);

        var custom = new AppSettings { SchemaVersion = 1, LowBatteryWarning = 25 }.Normalize();
        Assert.Equal(25, custom.LowBatteryWarning);

        var chosen = new AppSettings { SchemaVersion = 2, LowBatteryWarning = 15 }.Normalize();
        Assert.Equal(15, chosen.LowBatteryWarning);
    }

    [Fact]
    public void Old_default_player_one_becomes_automatic()
    {
        var old = new AppSettings { SchemaVersion = 2, Profiles = [new Profile { PlayerNumber = 1 }, new Profile { Name = "B", PlayerNumber = 3 }] }.Normalize();
        Assert.Equal(Profile.AutoPlayerNumber, old.Profiles[0].PlayerNumber);
        Assert.Equal(3, old.Profiles[1].PlayerNumber);

        var chosen = new AppSettings { Profiles = [new Profile { PlayerNumber = 1 }] }.Normalize();
        Assert.Equal(1, chosen.GetActiveProfile().PlayerNumber);
        Assert.Equal(Profile.AutoPlayerNumber, new AppSettings().Normalize().GetActiveProfile().PlayerNumber);
    }

    [Fact]
    public void Normalize_fixes_bad_values()
    {
        var settings = new AppSettings
        {
            Profiles = [new Profile { Name = " A ", LightColor = "zzz", RumbleIntensity = 500, LeftDeadzone = 3 }, new Profile { Name = "a" }],
            ActiveProfile = "nope",
            UdpPort = 0,
        }.Normalize();

        var profile = Assert.Single(settings.Profiles);
        Assert.Equal("A", profile.Name);
        Assert.Equal("#2F6BFF", profile.LightColor);
        Assert.Equal(100, profile.RumbleIntensity);
        Assert.Equal(0.5, profile.LeftDeadzone);
        Assert.Equal("A", settings.ActiveProfile);
        Assert.Equal(6969, settings.UdpPort);
    }

    [Theory]
    [InlineData("#abc", 0xAA, 0xBB, 0xCC)]
    [InlineData("102030", 0x10, 0x20, 0x30)]
    public void Parses_hex_colors(string text, byte r, byte g, byte b)
    {
        Assert.True(ColorUtil.TryParseHex(text, out var color));
        Assert.Equal(new Rgb(r, g, b), color);
    }
}
