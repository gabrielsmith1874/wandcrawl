using System.Text.Json;
using System.Text.Json.Nodes;
using Wandcrawl.Core.Rendering;

namespace Wandcrawl.Core.Ui;

/// <summary>Where the Settings are kept between sessions.</summary>
public interface ISettingsStore
{
    /// <summary>The stored text, or null when nothing is stored yet.</summary>
    string? Read();

    void Write(string text);
}

/// <summary>
/// Keeps the Settings as a JSON file, by default in the user's app-data folder. Writes go through a
/// temporary file, so a crash never leaves half a file. Only the shell uses it; the simulation
/// never does file IO.
/// </summary>
public sealed class FileSettingsStore(string path) : ISettingsStore
{
    public string Path { get; } = path;

    /// <summary>The player's Settings in the app-data folder.</summary>
    public static FileSettingsStore InAppData() =>
        new(System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Wandcrawl", "settings.json"));

    public string? Read() => File.Exists(Path) ? File.ReadAllText(Path) : null;

    public void Write(string text)
    {
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path)!);
        var temporary = Path + ".tmp";
        File.WriteAllText(temporary, text);
        File.Move(temporary, Path, overwrite: true);
    }

    /// <summary>Moves an unreadable file aside, so fresh Settings can be saved without losing it.</summary>
    public void MoveAside() => File.Move(Path, Path + ".unreadable", overwrite: true);
}

/// <summary>Settings kept only in memory, for smoke runs and tests that must never touch the player's.</summary>
public sealed class MemorySettingsStore : ISettingsStore
{
    public string? Text { get; private set; }

    public string? Read() => Text;

    public void Write(string text) => Text = text;
}

/// <summary>
/// Reads and writes the Settings as versioned JSON:
/// <code>
/// { "version": 1, "masterVolume": 80, "sfxVolume": 100, "musicVolume": 60, "fullscreen": false, "screenScale": 0, "post": true,
///   "frameCap": "display", "vsync": true, "shake": 100, "flashes": true, "lighting": "high" }
/// </code>
/// A frame cap is "display", "60", "120", "144", "240" or "uncapped"; any other reads as "display".
/// A missing or out-of-range value reads as its default, clamped.
/// </summary>
public static class SettingsFile
{
    public const int Version = 1;

    private static readonly JsonSerializerOptions Indented = new() { WriteIndented = true, NewLine = "\n" };
    private static readonly string[] FrameCapNames = ["display", "60", "120", "144", "240", "uncapped"];
    private static readonly string[] LightingNames = ["high", "low", "off"];

    public static Settings Load(ISettingsStore store) => store.Read() is { } text ? Parse(text) : new Settings();

    public static void Save(ISettingsStore store, Settings settings) => store.Write(Write(settings));

    /// <summary>Parses Settings. Throws <see cref="FormatException"/> for malformed text or a version newer than this build.</summary>
    public static Settings Parse(string text)
    {
        JsonObject document;
        try
        {
            document = JsonNode.Parse(text) as JsonObject ?? throw new FormatException("Settings must be a JSON object.");
        }
        catch (JsonException e)
        {
            throw new FormatException($"Settings are not valid JSON: {e.Message}", e);
        }

        if ((Int(document["version"]) ?? Version) > Version)
        {
            throw new FormatException($"Settings version {document["version"]} is newer than this build's {Version}.");
        }

        var defaults = new Settings();
        int Percent(string name, int fallback) => Math.Clamp(Int(document[name]) ?? fallback, 0, 100);
        return new Settings
        {
            MasterVolume = Percent("masterVolume", defaults.MasterVolume),
            SfxVolume = Percent("sfxVolume", defaults.SfxVolume),
            MusicVolume = Percent("musicVolume", defaults.MusicVolume),
            Fullscreen = Bool(document["fullscreen"]) ?? defaults.Fullscreen,
            ScreenScale = Math.Clamp(Int(document["screenScale"]) ?? defaults.ScreenScale, 0, Settings.MaxScreenScale),
            Post = Bool(document["post"]) ?? defaults.Post,
            FrameCap = (FrameCap)Math.Max(0, Array.IndexOf(FrameCapNames, String(document["frameCap"]))),
            Vsync = Bool(document["vsync"]) ?? defaults.Vsync,
            ShakePercent = Percent("shake", defaults.ShakePercent),
            Flashes = Bool(document["flashes"]) ?? defaults.Flashes,

            // Off is for benching: the Pause Menu offers High and Low, so Settings saved with it play at Low.
            Lighting = (LightingDetail)Math.Clamp(Array.IndexOf(LightingNames, String(document["lighting"])), 0, (int)LightingDetail.Low),
        };
    }

    public static string Write(Settings settings) => new JsonObject
    {
        ["version"] = Version,
        ["masterVolume"] = settings.MasterVolume,
        ["sfxVolume"] = settings.SfxVolume,
        ["musicVolume"] = settings.MusicVolume,
        ["fullscreen"] = settings.Fullscreen,
        ["screenScale"] = settings.ScreenScale,
        ["post"] = settings.Post,
        ["frameCap"] = FrameCapNames[(int)settings.FrameCap],
        ["vsync"] = settings.Vsync,
        ["shake"] = settings.ShakePercent,
        ["flashes"] = settings.Flashes,
        ["lighting"] = LightingNames[(int)settings.Lighting],
    }.ToJsonString(Indented) + "\n";

    private static int? Int(JsonNode? node) => node is JsonValue v && v.TryGetValue<int>(out var i) ? i : null;

    private static bool? Bool(JsonNode? node) => node is JsonValue v && v.TryGetValue<bool>(out var b) ? b : null;

    private static string? String(JsonNode? node) => node is JsonValue v && v.TryGetValue<string>(out var s) ? s : null;
}
