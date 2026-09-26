using Wandcrawl.Art.Output;
using Wandcrawl.Art.Scripts;
using Wandcrawl.Art.Synth;
using Wandcrawl.Core.Audio;
using Wandcrawl.Core.Rendering;

namespace Wandcrawl.Art.Bake;

/// <summary>
/// The bake: every Art Script packed into the atlas with its manifest, and every Sound Script
/// rendered to WAVs, one per variation: the sound effects mono, the Stems stereo. Baked files are
/// build output (ADR 0001) and never committed.
/// </summary>
public static class ArtBake
{
    public const string AtlasFile = "atlas.png";
    public const string ManifestFile = "atlas.txt";
    public const string SfxFolder = "sfx";
    public const string MusicFolder = "music";
    public const string SheetFile = "contact-sheet.png";

    /// <summary>Where the game and tools look for baked output, relative to the working directory.</summary>
    public static readonly string DefaultFolder = Path.Combine("artifacts", "bake");

    /// <summary>The atlas of every Sprite, built in memory exactly as the bake writes it.</summary>
    public static SpriteAtlas Atlas(ulong seed = ArtScripts.DefaultSeed) => AtlasPacker.Pack(ArtScripts.All(seed));

    /// <summary>Every sound, rendered in memory exactly as the bake writes and <see cref="LoadSounds"/> reads it.</summary>
    public static SoundBank Sounds(ulong seed = ArtScripts.DefaultSeed) => new(
        [.. Enum.GetValues<SoundCue>().Select(cue => (IReadOnlyList<float[]>)[.. Enumerable.Range(0, SoundScripts.Variations(cue)).Select(v => ToFloats(Pcm(SoundScripts.Render(cue, v, seed), 1)))])],
        [.. Enum.GetValues<MusicStem>().Select(stem => (IReadOnlyList<short[]>)[.. Enumerable.Range(0, MusicScripts.Variations(stem)).Select(v => Pcm(MusicScripts.Render(stem, v, seed), 2))])]);

    /// <summary>Writes the atlas, its manifest and every sound under <paramref name="folder"/>. Returns the paths written.</summary>
    public static IReadOnlyList<string> Write(string folder, ulong seed = ArtScripts.DefaultSeed)
    {
        foreach (var sub in new[] { SfxFolder, MusicFolder })
        {
            // Old sounds would be loaded as variations the scripts no longer make.
            if (Directory.Exists(Path.Combine(folder, sub)))
            {
                Directory.Delete(Path.Combine(folder, sub), true);
            }

            Directory.CreateDirectory(Path.Combine(folder, sub));
        }

        var atlas = Atlas(seed);
        var written = new List<string> { Path.Combine(folder, AtlasFile), Path.Combine(folder, ManifestFile) };
        PngFile.Write(atlas.Pixels, written[0]);
        File.WriteAllText(written[1], SpriteAtlas.FormatManifest(atlas.Sprites));
        foreach (var cue in Enum.GetValues<SoundCue>())
        {
            for (var v = 0; v < SoundScripts.Variations(cue); v++)
            {
                var path = SoundPath(folder, cue, v);
                File.WriteAllBytes(path, WavFile.Encode(SoundScripts.Render(cue, v, seed)));
                written.Add(path);
            }
        }

        foreach (var stem in Enum.GetValues<MusicStem>())
        {
            for (var v = 0; v < MusicScripts.Variations(stem); v++)
            {
                var path = StemPath(folder, stem, v);
                File.WriteAllBytes(path, WavFile.Encode(MusicScripts.Render(stem, v, seed), channels: 2));
                written.Add(path);
            }
        }

        return written;
    }

    /// <summary>The baked file of variation <paramref name="variation"/> of a cue's sound, such as <c>sfx/rank-up-0.wav</c>.</summary>
    public static string SoundPath(string folder, SoundCue cue, int variation) =>
        Path.Combine(folder, SfxFolder, $"{SoundCues.FileName(cue)}-{variation}.wav");

    public static string StemPath(string folder, MusicStem stem, int variation) =>
        Path.Combine(folder, MusicFolder, $"{SoundBank.FileName(stem)}-{variation}.wav");

    /// <summary>
    /// Loads every baked sound under <paramref name="folder"/> for the Mixer. A cue or Stem without a
    /// readable file stays silent; <paramref name="problem"/> then says which, and is empty otherwise.
    /// </summary>
    public static SoundBank LoadSounds(string folder, out string problem)
    {
        var bad = new List<string>();
        var cues = Enum.GetValues<SoundCue>().Select(cue => (IReadOnlyList<float[]>)[.. Variations(v => SoundPath(folder, cue, v), 1, bad).Select(ToFloats)]).ToArray();
        var stems = Enum.GetValues<MusicStem>().Select(stem => (IReadOnlyList<short[]>)[.. Variations(v => StemPath(folder, stem, v), 2, bad)]).ToArray();
        var bank = new SoundBank(cues, stems);
        var missing = bank.MissingCues.Select(SoundCues.FileName).Concat(bank.MissingStems.Select(SoundBank.FileName)).ToList();
        problem = missing.Count == 0 && bad.Count == 0 ? ""
            : $"{missing.Count} sound(s) missing, such as '{(missing.Count > 0 ? missing[0] : bad[0])}'{(bad.Count > 0 ? $", {bad.Count} unreadable" : "")}; the bake is older than the Sound Scripts";
        return bank;
    }

    // The samples of each variation file 0, 1, ... up to the first missing one, skipping unreadable ones.
    private static IEnumerable<short[]> Variations(Func<int, string> path, int channels, List<string> bad)
    {
        for (var v = 0; File.Exists(path(v)); v++)
        {
            short[]? samples = null;
            try
            {
                var wav = WavFile.Decode(File.ReadAllBytes(path(v)));
                samples = wav.Channels == channels && wav.SampleRate == SoundBank.SampleRate ? wav.Samples : null;
            }
            catch (Exception e) when (e is IOException or FormatException or UnauthorizedAccessException)
            {
            }

            if (samples is null)
            {
                bad.Add(path(v));
                continue;
            }

            yield return samples;
        }
    }

    private static float[] ToFloats(short[] samples) => Array.ConvertAll(samples, s => s / 32768f);

    private static short[] Pcm(float[] samples, int channels) => WavFile.Decode(WavFile.Encode(samples, channels)).Samples;

    /// <summary>Writes the Contact Sheet of every Sprite to <paramref name="path"/>.</summary>
    public static void WriteSheet(string path, ulong seed = ArtScripts.DefaultSeed) => PngFile.Write(ContactSheet.Draw(ArtScripts.All(seed)), path);

    /// <summary>
    /// Loads a baked atlas from <paramref name="folder"/>. Null, with the reason, when it is missing,
    /// unreadable or lacks a Sprite the game draws (a bake from older Art Scripts).
    /// </summary>
    public static SpriteAtlas? TryLoad(string folder, out string problem)
    {
        var png = Path.Combine(folder, AtlasFile);
        var manifest = Path.Combine(folder, ManifestFile);
        if (!File.Exists(png) || !File.Exists(manifest))
        {
            problem = $"no baked atlas at {png}";
            return null;
        }

        SpriteAtlas atlas;
        try
        {
            atlas = new SpriteAtlas(PngFile.Read(png), SpriteAtlas.ParseManifest(File.ReadAllText(manifest)));
        }
        catch (Exception e) when (e is IOException or FormatException or ArgumentException or InvalidOperationException)
        {
            problem = $"the baked atlas at {png} is unreadable ({e.Message})";
            return null;
        }

        var missing = SpriteNames.All.Where(n => !atlas.Contains(n)).ToList();
        if (missing.Count > 0)
        {
            problem = $"the baked atlas at {png} lacks {missing.Count} sprite(s), such as '{missing[0]}'; it is older than the Art Scripts";
            return null;
        }

        problem = "";
        return atlas;
    }
}
