using Wandcrawl.Core.Rendering;

namespace Wandcrawl.Core.Audio;

/// <summary>A Stem of the generative music.</summary>
public enum MusicStem : byte
{
    /// <summary>The dungeon's drone and pad, always under the play.</summary>
    Drone,

    /// <summary>The combat pulse, rising with the fight.</summary>
    Pulse,
}

/// <summary>
/// The play state the music follows: how thick the fight is (0 to 1), whether the world holds still,
/// and whether the Pause Menu is open. Presentation only.
/// </summary>
public readonly record struct MusicMood(float Combat, bool Still, bool Paused = false);

/// <summary>
/// Every baked sound the Mixer plays: each Sound Cue's variations (mono, at <see cref="SampleRate"/>)
/// and each Stem's variations (interleaved stereo, 16-bit, one loop long). A missing sound is empty and stays silent.
/// </summary>
public sealed class SoundBank
{
    public const int SampleRate = 44100;

    private readonly IReadOnlyList<float[]>[] _cues;
    private readonly IReadOnlyList<short[]>[] _stems;

    public SoundBank(IReadOnlyList<float[]>[] cues, IReadOnlyList<short[]>[] stems)
    {
        if (cues.Length != Enum.GetValues<SoundCue>().Length || stems.Length != Enum.GetValues<MusicStem>().Length)
        {
            throw new ArgumentException("A bank holds a list for every cue and every Stem.");
        }

        _cues = cues;
        _stems = stems;
    }

    public static SoundBank Empty { get; } = new(
        [.. Enum.GetValues<SoundCue>().Select(_ => (IReadOnlyList<float[]>)[])],
        [.. Enum.GetValues<MusicStem>().Select(_ => (IReadOnlyList<short[]>)[])]);

    /// <summary>The baked file name of a Stem, without extension or variation, such as "pulse".</summary>
    public static string FileName(MusicStem stem) => SpriteNames.Kebab(stem.ToString());

    public IReadOnlyList<float[]> Variations(SoundCue cue) => _cues[(int)cue];

    public IReadOnlyList<short[]> Variations(MusicStem stem) => _stems[(int)stem];

    /// <summary>Cues with no sound at all.</summary>
    public IEnumerable<SoundCue> MissingCues => Enum.GetValues<SoundCue>().Where(c => _cues[(int)c].Count == 0);

    public IEnumerable<MusicStem> MissingStems => Enum.GetValues<MusicStem>().Where(s => _stems[(int)s].Count == 0);
}
