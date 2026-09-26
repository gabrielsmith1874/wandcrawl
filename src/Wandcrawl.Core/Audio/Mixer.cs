using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Generation;
using Wandcrawl.Core.Raster;

namespace Wandcrawl.Core.Audio;

/// <summary>
/// The Mixer: the one path of every sound the shell plays, mixed in software into stereo frames.
/// Each <see cref="CueEvent"/> becomes a Voice by its <see cref="CueMix"/>: a random variation, a
/// small random pitch and level, panned and softened by where it happened, merged into the last Voice
/// of its cue within the cooldown, limited per cue, stealing from lower priorities when every Voice is
/// taken, and ducking the rest under the biggest moments. The Stems loop in step and fade by the
/// <see cref="MusicMood"/>, the Ambience on the sound effects' volume, and a limiter keeps the master under the ceiling. Time is counted in mixed
/// frames and its randomness is its own generator, so it never touches the simulation (ADR 0007).
/// </summary>
public sealed class Mixer
{
    public const int SampleRate = SoundBank.SampleRate;
    public const int MaxVoices = 24;

    /// <summary>The loudest the master ever gets, about -1.5 dBFS.</summary>
    public const float Ceiling = 0.84f;

    // Voices fading out after a steal take spare slots, so a steal never cuts a sound off with a click.
    private const int Slots = MaxVoices + 8;
    private const float MaxMergeDb = 4.5f;
    private const float GainSpreadDb = 0.75f;
    private const float Silent = 1e-4f;

    // Everything sits 4 dB under the baked levels, so the limiter only catches the biggest moments.
    private const float Headroom = 0.63f;

    private static readonly int StemFadeFrames = 3 * SampleRate;
    private static readonly float VoiceSlew = Coefficient(0.005f);
    private static readonly float DuckAttack = Coefficient(0.015f);
    private static readonly float DuckRelease = Coefficient(0.35f);
    private static readonly float StemSlew = Coefficient(1.5f);
    private static readonly float LimitRelease = Coefficient(0.15f);

    private readonly SoundBank _bank;
    private readonly Func<SoundCue, CueMix> _mixes;
    private readonly Rng _rng;
    private readonly Voice[] _voices = new Voice[Slots];
    private readonly long[] _lastStart = new long[Enum.GetValues<SoundCue>().Length];
    private readonly long[] _lastRaise = new long[Enum.GetValues<SoundCue>().Length];
    private readonly int[] _lastTake = new int[Enum.GetValues<SoundCue>().Length];
    private readonly int[] _started = new int[Enum.GetValues<SoundCue>().Length];
    private readonly Stem[] _stems = new Stem[Enum.GetValues<MusicStem>().Length];
    private readonly float[] _bus = [1, 1, 1, 1];
    private float[] _left = [];
    private float[] _right = [];
    private float[] _ducks = [];
    private float _master = 1;
    private long _now;
    private long _duckUntil;
    private float _duckTo = 1;
    private float _duck = 1;
    private float _limit = 1;

    /// <param name="mixes">How each cue is mixed; <see cref="CueMix.For"/> when null.</param>
    public Mixer(SoundBank bank, ulong seed, Func<SoundCue, CueMix>? mixes = null)
    {
        _bank = bank;
        _mixes = mixes ?? CueMix.For;
        _rng = Rng.Stream(seed, "audio.mixer");
        Array.Fill(_lastStart, long.MinValue / 2);
        Array.Fill(_lastRaise, long.MinValue / 2);
        Array.Fill(_lastTake, -1);
    }

    /// <summary>The gain the ducking holds the other sounds at now, 1 when nothing ducks.</summary>
    public float Ducking => _duck;

    /// <summary>The gain the master limiter holds now, 1 when the sum is under the ceiling.</summary>
    public float Limiting => _limit;

    /// <summary>Voices of <paramref name="cue"/> playing and not fading out.</summary>
    public int Playing(SoundCue cue)
    {
        var count = 0;
        foreach (ref var v in _voices.AsSpan())
        {
            count += v.Live && v.Cue == cue ? 1 : 0;
        }

        return count;
    }

    /// <summary>Voices playing and not fading out.</summary>
    public int Playing()
    {
        var count = 0;
        foreach (ref var v in _voices.AsSpan())
        {
            count += v.Live ? 1 : 0;
        }

        return count;
    }

    /// <summary>Voices of <paramref name="cue"/> started so far, not counting raises merged into one.</summary>
    public int Started(SoundCue cue) => _started[(int)cue];

    /// <summary>The current gain of a Stem, before the bus volumes.</summary>
    public float StemGain(MusicStem stem) => _stems[(int)stem].Gain;

    /// <summary>Sets the volumes, each 0 to 1: the UI follows the sound effects.</summary>
    public void SetVolumes(float master, float sfx, float music)
    {
        _master = Math.Clamp(master, 0, 1);
        _bus[(int)Bus.Sfx] = _bus[(int)Bus.Ui] = Math.Clamp(sfx, 0, 1);
        _bus[(int)Bus.Music] = Math.Clamp(music, 0, 1);
    }

    /// <summary>Sets where each Stem fades to.</summary>
    public void SetMood(in MusicMood mood)
    {
        foreach (ref var stem in _stems.AsSpan())
        {
            stem.Target = 0;
        }

        _stems[(int)MusicStem.Drone].Target = 1;
        if (!mood.Still)
        {
            _stems[(int)MusicStem.Pulse].Target = Smooth(mood.Combat, 10, 50);
            _stems[(int)MusicStem.Surge].Target = Smooth(mood.Combat, 55, 90);
        }

        _stems[(int)MusicStem.Drips].Target = Math.Clamp(mood.Drips, 0, 100) / 100f;
        _stems[(int)MusicStem.Crackle].Target = Math.Clamp(mood.Crackle, 0, 100) / 100f;
        if (mood.Paused)
        {
            foreach (ref var stem in _stems.AsSpan())
            {
                stem.Target *= 0.5f;
            }
        }
    }

    /// <summary>Starts the sound of <paramref name="e"/>, or merges it into its cue's last Voice.</summary>
    public void Play(in CueEvent e)
    {
        var takes = _bank.Variations(e.Cue);
        if (takes.Count == 0)
        {
            return;
        }

        var mix = _mixes(e.Cue);
        var cue = (int)e.Cue;
        var burst = Math.Min(MaxMergeDb, mix.MergeDb * MathF.Log2(Math.Max(1, e.Count)));
        var since = _now - (mix.Sustained ? _lastRaise[cue] : _lastStart[cue]);
        _lastRaise[cue] = _now;
        if (since < (long)mix.CooldownMs * SampleRate / 1000)
        {
            var newest = Newest(e.Cue);
            if (newest >= 0)
            {
                ref var merged = ref _voices[newest];
                merged.Merged = Math.Min(MaxMergeDb, merged.Merged + mix.MergeDb + burst);
                merged.Target = merged.Base * Db(merged.Merged);
            }

            return;
        }

        var slot = SlotFor(e.Cue, mix);
        if (slot < 0)
        {
            return;
        }

        var take = _rng.NextInt(takes.Count);
        if (takes.Count > 1 && take == _lastTake[cue])
        {
            take = (take + 1) % takes.Count;
        }

        var cents = Spread() * mix.PitchCents;
        var gainDb = (Spread() * GainSpreadDb) + burst;
        var (left, right) = (1f, 1f);
        if (mix.Positional)
        {
            gainDb += Distance(e.X, e.Y);
            (left, right) = Pan(e.X);
        }

        var gain = Db(gainDb);
        _voices[slot] = new Voice
        {
            Samples = takes[take],
            Rate = Math.Pow(2, cents / 1200.0),
            Gain = gain,
            Target = gain,
            Base = gain,
            Left = left,
            Right = right,
            Started = _now,
            Cue = e.Cue,
            Bus = mix.Bus,
            Priority = mix.Priority,
            Ducked = mix.DuckDb == 0 && mix.Bus == Bus.Sfx,
        };
        (_lastStart[cue], _lastTake[cue]) = (_now, take);
        _started[cue]++;
        if (mix.DuckDb > 0)
        {
            var duck = Db(-mix.DuckDb);
            _duckTo = _now < _duckUntil ? Math.Min(_duckTo, duck) : duck;
            _duckUntil = Math.Max(_duckUntil, _now + ((long)mix.DuckMs * SampleRate / 1000));
        }
    }

    /// <summary>Mixes the next frames into <paramref name="stereo"/>, interleaved left and right, each within <see cref="Ceiling"/>.</summary>
    public void Mix(Span<float> stereo)
    {
        var frames = stereo.Length / 2;
        if (_left.Length < frames)
        {
            (_left, _right, _ducks) = (new float[frames], new float[frames], new float[frames]);
        }

        var left = _left.AsSpan(0, frames);
        var right = _right.AsSpan(0, frames);
        var ducks = _ducks.AsSpan(0, frames);
        left.Clear();
        right.Clear();
        for (var i = 0; i < frames; i++)
        {
            var to = _now + i < _duckUntil ? _duckTo : 1;
            _duck += (to - _duck) * (to < _duck ? DuckAttack : DuckRelease);
            ducks[i] = _duck;
        }

        foreach (ref var v in _voices.AsSpan())
        {
            if (v.Samples is not null)
            {
                MixVoice(ref v, left, right, ducks);
            }
        }

        for (var s = 0; s < _stems.Length; s++)
        {
            MixStem(s, left, right, ducks);
        }

        for (var i = 0; i < frames; i++)
        {
            var (l, r) = (left[i] * _master * Headroom, right[i] * _master * Headroom);
            var peak = Math.Max(Math.Abs(l), Math.Abs(r));
            var want = peak > Ceiling ? Ceiling / peak : 1;
            _limit = want < _limit ? want : _limit + ((want - _limit) * LimitRelease);
            stereo[2 * i] = float.IsFinite(l) ? l * _limit : 0;
            stereo[(2 * i) + 1] = float.IsFinite(r) ? r * _limit : 0;
        }

        _now += frames;
    }

    private void MixVoice(ref Voice v, Span<float> left, Span<float> right, Span<float> ducks)
    {
        var samples = v.Samples!;
        var bus = _bus[(int)v.Bus];
        for (var i = 0; i < left.Length; i++)
        {
            var at = (int)v.Position;
            if (at + 1 >= samples.Length || (v.Fading && v.Gain < Silent))
            {
                v = default;
                return;
            }

            var frac = (float)(v.Position - at);
            var sample = samples[at] + ((samples[at + 1] - samples[at]) * frac);
            v.Gain += (v.Target - v.Gain) * VoiceSlew;
            var gain = v.Gain * bus * (v.Ducked ? ducks[i] : 1);
            left[i] += sample * gain * v.Left;
            right[i] += sample * gain * v.Right;
            v.Position += v.Rate;
        }
    }

    private void MixStem(int index, Span<float> left, Span<float> right, Span<float> ducks)
    {
        ref var stem = ref _stems[index];
        var takes = _bank.Variations((MusicStem)index);
        if (takes.Count == 0 || (stem.Gain < Silent && stem.Target == 0))
        {
            stem.Gain = 0;
            return;
        }

        var bus = _bus[(int)(SoundBank.IsAmbience((MusicStem)index) ? Bus.Sfx : Bus.Music)];
        for (var i = 0; i < left.Length; i++)
        {
            var current = takes[Math.Min(stem.Current, takes.Count - 1)];
            var at = (int)((_now + i) % (current.Length / 2));
            if (at == 0 && takes.Count > 1)
            {
                var next = _rng.NextInt(takes.Count);
                if (next != stem.Current)
                {
                    (stem.Previous, stem.Current, stem.FadeLeft) = (stem.Current, next, StemFadeFrames);
                    current = takes[next];
                }
            }

            stem.Gain += (stem.Target - stem.Gain) * StemSlew;
            var gain = stem.Gain * bus * ducks[i] / 32768f;
            float l = current[2 * at], r = current[(2 * at) + 1];
            if (stem.FadeLeft > 0)
            {
                var old = takes[stem.Previous];
                var oldAt = at % (old.Length / 2);
                var fade = (float)stem.FadeLeft-- / StemFadeFrames;
                var (fresh, stale) = (MathF.Sqrt(1 - fade), MathF.Sqrt(fade));
                l = (l * fresh) + (old[2 * oldAt] * stale);
                r = (r * fresh) + (old[(2 * oldAt) + 1] * stale);
            }

            left[i] += l * gain;
            right[i] += r * gain;
        }
    }

    /// <summary>A slot for a new Voice of <paramref name="cue"/>, fading out whatever it displaces; -1 when every Voice outranks it.</summary>
    private int SlotFor(SoundCue cue, in CueMix mix)
    {
        if (Playing(cue) >= mix.Voices)
        {
            Fade(Oldest(cue, int.MaxValue));
        }

        if (Playing() >= MaxVoices)
        {
            var victim = Oldest(null, mix.Priority);
            if (victim < 0)
            {
                return -1;
            }

            Fade(victim);
        }

        var quietest = -1;
        for (var i = 0; i < Slots; i++)
        {
            if (_voices[i].Samples is null)
            {
                return i;
            }

            if (_voices[i].Fading && (quietest < 0 || _voices[i].Gain < _voices[quietest].Gain))
            {
                quietest = i;
            }
        }

        return quietest;
    }

    /// <summary>The live Voice of the lowest priority up to <paramref name="priority"/>, oldest first, of <paramref name="cue"/> or any; -1 for none.</summary>
    private int Oldest(SoundCue? cue, int priority)
    {
        var best = -1;
        for (var i = 0; i < Slots; i++)
        {
            ref var v = ref _voices[i];
            if (!v.Live || v.Priority > priority || (cue is { } c && v.Cue != c))
            {
                continue;
            }

            if (best < 0 || v.Priority < _voices[best].Priority || (v.Priority == _voices[best].Priority && v.Started < _voices[best].Started))
            {
                best = i;
            }
        }

        return best;
    }

    private int Newest(SoundCue cue)
    {
        var best = -1;
        for (var i = 0; i < Slots; i++)
        {
            if (_voices[i].Live && _voices[i].Cue == cue && (best < 0 || _voices[i].Started > _voices[best].Started))
            {
                best = i;
            }
        }

        return best;
    }

    private void Fade(int slot)
    {
        if (slot >= 0)
        {
            (_voices[slot].Fading, _voices[slot].Target) = (true, 0);
        }
    }

    /// <summary>A random number in [-1, 1).</summary>
    private float Spread() => (_rng.NextFloat() * 2) - 1;

    /// <summary>Softer the farther from the Wizard: full within about half the view, 12 dB down two views away.</summary>
    private static float Distance(int x, int y)
    {
        var d = MathF.Sqrt((float)((x * x) + (y * y)));
        return -12 * Math.Clamp((d - 150) / 330, 0, 1);
    }

    /// <summary>Equal-power pan by how far right of the Wizard, never fully to one side; unity in the middle.</summary>
    private static (float Left, float Right) Pan(int x)
    {
        var pan = Math.Clamp(x / 240f, -1, 1) * 0.75f;
        var angle = (pan + 1) * MathF.PI / 4;
        return (MathF.Cos(angle) * MathF.Sqrt(2), MathF.Sin(angle) * MathF.Sqrt(2));
    }

    private static float Db(float db) => MathF.Pow(10, db / 20);

    /// <summary>0 at or below <paramref name="from"/>, 1 at or above <paramref name="to"/>, eased between.</summary>
    private static float Smooth(int level, int from, int to)
    {
        var t = Math.Clamp((float)(level - from) / (to - from), 0, 1);
        return t * t * (3 - (2 * t));
    }

    private static float Coefficient(float seconds) => 1 - MathF.Exp(-1 / (seconds * SampleRate));

    private struct Voice
    {
        public float[]? Samples;
        public double Position;
        public double Rate;
        public float Gain;
        public float Target;
        public float Base;
        public float Merged;
        public float Left;
        public float Right;
        public long Started;
        public SoundCue Cue;
        public Bus Bus;
        public int Priority;
        public bool Ducked;
        public bool Fading;

        public readonly bool Live => Samples is not null && !Fading;
    }

    private struct Stem
    {
        public int Current;
        public int Previous;
        public int FadeLeft;
        public float Gain;
        public float Target;
    }
}
