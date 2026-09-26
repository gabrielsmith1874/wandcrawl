using Wandcrawl.Core.Rendering;
using Wandcrawl.Core.Ui;

namespace Wandcrawl.Tests.Core.Ui;

public sealed class SettingsFileTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "wandcrawl-settings-" + Path.GetRandomFileName());

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Fact]
    public void Every_setting_round_trips()
    {
        var settings = new Settings
        {
            MasterVolume = 35,
            SfxVolume = 20,
            MusicVolume = 90,
            Fullscreen = true,
            ScreenScale = 4,
            Post = false,
            FrameCap = FrameCap.Fps144,
            Vsync = false,
            ShakePercent = 25,
            Flashes = false,
            Lighting = LightingDetail.Low,
        };

        Assert.Equal(settings, SettingsFile.Parse(SettingsFile.Write(settings)));
    }

    [Theory]
    [InlineData(FrameCap.Display, true)]
    [InlineData(FrameCap.Fps60, false)]
    [InlineData(FrameCap.Uncapped, false)]
    public void Frame_cap_and_vsync_round_trip(FrameCap cap, bool vsync)
    {
        var settings = new Settings { FrameCap = cap, Vsync = vsync };

        Assert.Equal(settings, SettingsFile.Parse(SettingsFile.Write(settings)));
    }

    [Fact]
    public void Missing_values_read_as_their_defaults_and_an_unknown_frame_cap_as_the_display()
    {
        Assert.Equal(new Settings(), SettingsFile.Parse("""{ "version": 1 }"""));
        Assert.Equal(FrameCap.Display, SettingsFile.Parse("""{ "version": 1, "frameCap": "75" }""").FrameCap);
    }

    [Fact]
    public void Out_of_range_settings_are_clamped_and_lighting_off_plays_at_low()
    {
        var settings = SettingsFile.Parse("""{ "version": 1, "masterVolume": 400, "sfxVolume": -3, "screenScale": 99, "shake": 101, "lighting": "off" }""");

        Assert.Equal(new Settings { MasterVolume = 100, SfxVolume = 0, ScreenScale = Settings.MaxScreenScale, ShakePercent = 100, Lighting = LightingDetail.Low }, settings);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("[1, 2]")]
    [InlineData("""{ "version": 2 }""")]
    public void Unreadable_or_newer_settings_are_rejected(string text) =>
        Assert.Throws<FormatException>(() => SettingsFile.Parse(text));

    [Fact]
    public void A_missing_file_reads_as_the_defaults_and_a_save_creates_its_folder()
    {
        var store = new FileSettingsStore(Path.Combine(_folder, "nested", "settings.json"));

        Assert.Null(store.Read());
        Assert.Equal(new Settings(), SettingsFile.Load(store));

        SettingsFile.Save(store, new Settings { MasterVolume = 10 });

        Assert.True(File.Exists(store.Path));
        Assert.Equal(10, SettingsFile.Load(store).MasterVolume);
    }

    [Fact]
    public void Saving_again_overwrites_the_whole_file_and_leaves_no_temporary_file()
    {
        var store = new FileSettingsStore(Path.Combine(_folder, "settings.json"));
        SettingsFile.Save(store, new Settings { MasterVolume = 20, Fullscreen = true });

        SettingsFile.Save(store, new Settings());

        Assert.Equal(new Settings(), SettingsFile.Load(new FileSettingsStore(store.Path)));
        Assert.Equal([store.Path], Directory.GetFiles(_folder));
    }

    [Fact]
    public void An_unreadable_file_is_moved_aside_intact_and_fresh_settings_save_in_its_place()
    {
        var store = new FileSettingsStore(Path.Combine(_folder, "settings.json"));
        store.Write("not json");
        Assert.Throws<FormatException>(() => SettingsFile.Load(store));

        store.MoveAside();

        Assert.Null(store.Read());
        Assert.Equal("not json", File.ReadAllText(store.Path + ".unreadable"));
        SettingsFile.Save(store, new Settings());
        Assert.Equal(new Settings(), SettingsFile.Load(store));
    }

    [Fact]
    public void A_memory_store_keeps_what_was_written()
    {
        var store = new MemorySettingsStore();
        SettingsFile.Save(store, new Settings { Post = false });

        Assert.False(SettingsFile.Load(store).Post);
    }
}
