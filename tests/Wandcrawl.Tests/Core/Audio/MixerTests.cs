using Wandcrawl.Core.Audio;

namespace Wandcrawl.Tests.Core.Audio;

public class MixerTests
{
    private const int Rate = Mixer.SampleRate;
    private static readonly MusicMood Calm = new(0, Still: false);

    [Fact]
    public void A_cue_holds_at_most_its_voice_limit()
    {
        var mixer = new Mixer(Bank(), 1);
        for (var i = 0; i < 10; i++)
        {
            mixer.Play(new CueEvent(SoundCue.Steam, 0, 0, 1));
            Mix(mixer, 0.13);
        }

        Assert.Equal(CueMix.For(SoundCue.Steam).Voices, mixer.Playing(SoundCue.Steam));
    }

    [Fact]
    public void Raises_within_the_cooldown_merge_into_one_louder_voice()
    {
        var single = new Mixer(Bank(), 1);
        single.Play(new CueEvent(SoundCue.Steam, 0, 0, 1));
        var merged = new Mixer(Bank(), 1);
        merged.Play(new CueEvent(SoundCue.Steam, 0, 0, 1));
        Mix(single, 0.01);
        Mix(merged, 0.01);

        merged.Play(new CueEvent(SoundCue.Steam, 0, 0, 1));
        merged.Play(new CueEvent(SoundCue.Steam, 0, 0, 1));

        Assert.Equal(1, merged.Playing(SoundCue.Steam));
        Assert.True(Rms(Mix(merged, 0.1)) > Rms(Mix(single, 0.1)) * 1.3);
        Mix(merged, CueMix.For(SoundCue.Steam).CooldownMs / 1000.0);
        merged.Play(new CueEvent(SoundCue.Steam, 0, 0, 1));
        Assert.Equal(2, merged.Playing(SoundCue.Steam));
    }

    [Fact]
    public void Fire_spreading_on_and_on_ignites_once_until_it_stops_for_the_cooldown()
    {
        // Long takes, so a new start would still overlap the first and be counted.
        var mixer = new Mixer(Bank(seconds: 4), 1);
        for (var tick = 0; tick < 180; tick++)
        {
            mixer.Play(new CueEvent(SoundCue.Ignite, 0, 0, 1));
            Mix(mixer, 1 / 60.0);
        }

        Assert.Equal(1, mixer.Started(SoundCue.Ignite));
        Mix(mixer, CueMix.For(SoundCue.Ignite).CooldownMs / 1000.0);
        mixer.Play(new CueEvent(SoundCue.Ignite, 0, 0, 1));
        Assert.Equal(2, mixer.Started(SoundCue.Ignite));
    }

    [Fact]
    public void A_burst_raised_many_times_plays_louder_than_one_raise()
    {
        var once = new Mixer(Bank(), 1);
        var burst = new Mixer(Bank(), 1);

        once.Play(new CueEvent(SoundCue.Steam, 0, 0, 1));
        burst.Play(new CueEvent(SoundCue.Steam, 0, 0, 8));

        Assert.True(Rms(Mix(burst, 0.1)) > Rms(Mix(once, 0.1)) * 1.3);
    }

    [Fact]
    public void Higher_priority_cues_win_voices_and_lower_ones_never_steal()
    {
        // Every cue a crowd of many voices, but for a low footstep and two loud interface cues.
        static CueMix Mixes(SoundCue cue) => cue switch
        {
            SoundCue.FootstepSoft => new(Bus.Sfx, 0, 4, 10),
            SoundCue.MenuOpen or SoundCue.Click => new(Bus.Ui, 5, 1, 10),
            _ => new(Bus.Sfx, 1, Mixer.MaxVoices, 10),
        };

        var mixer = new Mixer(Bank(seconds: 2), 1, Mixes);
        SoundCue[] crowd = [SoundCue.Steam, SoundCue.Ignite, SoundCue.Shatter, SoundCue.Glaze];
        for (var round = 0; round < 8; round++)
        {
            foreach (var cue in crowd)
            {
                mixer.Play(new CueEvent(cue, 0, 0, 1));
            }

            Mix(mixer, 0.02);
        }

        Assert.Equal(Mixer.MaxVoices, mixer.Playing());
        mixer.Play(new CueEvent(SoundCue.FootstepSoft, 0, 0, 1));
        Assert.Equal(0, mixer.Playing(SoundCue.FootstepSoft));

        mixer.Play(new CueEvent(SoundCue.MenuOpen, 0, 0, 1));
        mixer.Play(new CueEvent(SoundCue.Click, 0, 0, 1));

        Assert.Equal(1, mixer.Playing(SoundCue.MenuOpen));
        Assert.Equal(1, mixer.Playing(SoundCue.Click));
        Assert.Equal(Mixer.MaxVoices, mixer.Playing());
    }

    [Fact]
    public void Opening_the_menu_ducks_the_other_sounds_and_they_recover_after()
    {
        var mixer = new Mixer(Bank(), 1);
        Assert.Equal(1, mixer.Ducking);

        mixer.Play(new CueEvent(SoundCue.MenuOpen, 0, 0, 1));
        Mix(mixer, 0.1);

        var duck = MathF.Pow(10, -CueMix.For(SoundCue.MenuOpen).DuckDb / 20f);
        Assert.InRange(mixer.Ducking, duck - 0.02f, duck + 0.02f);
        Mix(mixer, 2);
        Assert.InRange(mixer.Ducking, 0.98f, 1);
    }

    [Fact]
    public void Ducking_lowers_a_ducked_sound_but_not_the_one_that_ducks()
    {
        static CueMix Loud(SoundCue cue) => cue == SoundCue.Shatter ? new(Bus.Sfx, 6, 2, 120) { DuckDb = 6, DuckMs = 1000 } : CueMix.For(cue);
        var ducking = new Mixer(Bank(), 1, Loud);
        var under = new Mixer(Bank(), 1, Loud);
        var alone = new Mixer(Bank(), 1, Loud);
        ducking.Play(new CueEvent(SoundCue.Shatter, 0, 0, 1));
        under.Play(new CueEvent(SoundCue.Shatter, 0, 0, 1));
        Mix(ducking, 0.05);
        Mix(under, 0.05);

        under.Play(new CueEvent(SoundCue.Steam, 0, 0, 1));
        alone.Play(new CueEvent(SoundCue.Steam, 0, 0, 1));
        var duckingOnly = Mix(ducking, 0.1);
        var steamUnder = Mix(under, 0.1).Zip(duckingOnly, (a, b) => a - b).ToArray();
        var steamAlone = Mix(alone, 0.1);

        // Each mixer's first play draws the same pitch and level, so the undimmed shatter sounds as loud as the steam alone.
        Assert.Equal(Rms(steamAlone), Rms(duckingOnly), 3);
        Assert.InRange(Rms(steamUnder) / Rms(steamAlone), 0.45, 0.8);
    }

    [Fact]
    public void The_limiter_keeps_the_master_under_the_ceiling()
    {
        var mixer = new Mixer(Bank(amplitude: 1), 1);
        mixer.SetMood(Calm with { Combat = 100 });
        foreach (var cue in Enum.GetValues<SoundCue>())
        {
            mixer.Play(new CueEvent(cue, 0, 0, 20));
        }

        var output = Mix(mixer, 0.1);
        Assert.True(mixer.Limiting < 0.5f);
        output = [.. output, .. Mix(mixer, 1)];

        Assert.All(output, s => Assert.InRange(s, -Mixer.Ceiling - 1e-4f, Mixer.Ceiling + 1e-4f));
    }

    [Fact]
    public void Sounds_pan_toward_where_they_happen_and_soften_far_away()
    {
        var right = Mix(Played(new CueEvent(SoundCue.Steam, 200, 0, 1)), 0.1);
        var left = Mix(Played(new CueEvent(SoundCue.Steam, -200, 0, 1)), 0.1);
        var middle = Mix(Played(new CueEvent(SoundCue.Steam, 0, 0, 1)), 0.1);
        var far = Mix(Played(new CueEvent(SoundCue.Steam, 0, 700, 1)), 0.1);

        Assert.True(Rms(right, 1) > Rms(right, 0) * 2);
        Assert.True(Rms(left, 0) > Rms(left, 1) * 2);
        Assert.Equal(Rms(middle, 0), Rms(middle, 1), 5);
        Assert.True(Rms(far) < Rms(middle) * 0.3);
    }

    [Fact]
    public void Interface_sounds_stay_in_the_middle_wherever_raised()
    {
        var click = Mix(Played(new CueEvent(SoundCue.Click, 200, 0, 1)), 0.05);

        Assert.Equal(Rms(click, 0), Rms(click, 1), 5);
    }

    [Fact]
    public void The_same_seed_mixes_the_same_frames_and_another_seed_varies_them()
    {
        static float[] Run(ulong seed)
        {
            var mixer = new Mixer(Bank(variations: 3), seed);
            var frames = new List<float>();
            for (var i = 0; i < 6; i++)
            {
                mixer.Play(new CueEvent(SoundCue.Steam, i * 10, 0, 1));
                frames.AddRange(Mix(mixer, 0.13));
            }

            return [.. frames];
        }

        Assert.Equal(Run(4), Run(4));
        Assert.NotEqual(Run(4), Run(5));
    }

    [Fact]
    public void Stems_fade_by_the_mood_without_jumps()
    {
        var mixer = new Mixer(Bank(), 1);
        mixer.SetMood(Calm);
        Mix(mixer, 6);
        Assert.InRange(mixer.StemGain(MusicStem.Drone), 0.95f, 1);
        Assert.Equal(0, mixer.StemGain(MusicStem.Pulse));

        mixer.SetMood(Calm with { Combat = 100 });
        var before = mixer.StemGain(MusicStem.Pulse);
        Mix(mixer, 0.01);
        Assert.InRange(mixer.StemGain(MusicStem.Pulse) - before, 0, 0.01f);
        Mix(mixer, 8);
        Assert.InRange(mixer.StemGain(MusicStem.Pulse), 0.95f, 1);

        mixer.SetMood(Calm with { Combat = 100, Paused = true });
        Mix(mixer, 8);
        Assert.InRange(mixer.StemGain(MusicStem.Drone), 0.45f, 0.55f);

        mixer.SetMood(Calm with { Combat = 100, Still = true });
        Mix(mixer, 8);
        Assert.InRange(mixer.StemGain(MusicStem.Pulse), 0, 0.05f);
    }

    [Fact]
    public void A_cast_within_its_cooldown_is_dropped_and_never_builds_up()
    {
        var once = new Mixer(Bank(), 1);
        var often = new Mixer(Bank(), 1);
        once.Play(new CueEvent(SoundCue.Cast, 0, 0, 1));
        often.Play(new CueEvent(SoundCue.Cast, 0, 0, 1));
        Mix(once, 0.02);
        Mix(often, 0.02);

        often.Play(new CueEvent(SoundCue.Cast, 0, 0, 1));
        often.Play(new CueEvent(SoundCue.Cast, 0, 0, 4));

        Assert.Equal(1, often.Started(SoundCue.Cast));
        Assert.Equal(Rms(Mix(once, 0.05)), Rms(Mix(often, 0.05)), 6);
        Mix(often, CueMix.For(SoundCue.Cast).CooldownMs / 1000.0);
        often.Play(new CueEvent(SoundCue.Cast, 0, 0, 1));
        Assert.Equal(2, often.Started(SoundCue.Cast));
    }

    [Fact]
    public void The_surge_joins_the_pulse_only_when_the_fight_is_thick()
    {
        var mixer = new Mixer(Bank(), 1);
        mixer.SetMood(Calm with { Combat = 50 });
        Mix(mixer, 8);
        Assert.InRange(mixer.StemGain(MusicStem.Pulse), 0.95f, 1);
        Assert.Equal(0, mixer.StemGain(MusicStem.Surge));

        mixer.SetMood(Calm with { Combat = 100 });
        Mix(mixer, 8);
        Assert.InRange(mixer.StemGain(MusicStem.Surge), 0.95f, 1);
    }

    [Fact]
    public void The_ambience_follows_its_levels_on_the_sound_effects_volume_through_a_standstill()
    {
        var mixer = new Mixer(Bank(), 1);
        mixer.SetVolumes(1, 1, 0);
        mixer.SetMood(Calm with { Still = true, Drips = 100, Crackle = 40 });
        var heard = Mix(mixer, 8);

        Assert.InRange(mixer.StemGain(MusicStem.Drips), 0.95f, 1);
        Assert.InRange(mixer.StemGain(MusicStem.Crackle), 0.38f, 0.42f);
        Assert.True(Rms(heard[^Rate..]) > 0.01);

        mixer.SetVolumes(1, 0, 1);
        mixer.SetMood(Calm);
        Mix(mixer, 8);
        Assert.InRange(mixer.StemGain(MusicStem.Drips), 0, 0.01f);
    }

    [Fact]
    public void Nothing_to_play_is_silence()
    {
        var mixer = new Mixer(SoundBank.Empty, 1);
        mixer.SetMood(Calm with { Combat = 100 });
        mixer.Play(new CueEvent(SoundCue.Steam, 0, 0, 1));

        Assert.All(Mix(mixer, 0.2), s => Assert.Equal(0, s));
    }

    [Fact]
    public void Volumes_scale_their_buses_under_the_master()
    {
        static double Loudness(float master, float sfx, SoundCue cue)
        {
            var mixer = new Mixer(Bank(), 1);
            mixer.SetVolumes(master, sfx, 1);
            mixer.Play(new CueEvent(cue, 0, 0, 1));
            return Rms(Mix(mixer, 0.1));
        }

        var full = Loudness(1, 1, SoundCue.Steam);
        Assert.Equal(full / 2, Loudness(0.5f, 1, SoundCue.Steam), 3);
        Assert.Equal(full / 2, Loudness(1, 0.5f, SoundCue.Steam), 3);
        Assert.Equal(0, Loudness(1, 0, SoundCue.Click));
    }

    [Fact]
    public void Every_cue_has_a_mix()
    {
        Assert.All(Enum.GetValues<SoundCue>(), cue => Assert.InRange(CueMix.For(cue).Voices, 1, Mixer.MaxVoices));
    }

    private static Mixer Played(CueEvent e)
    {
        var mixer = new Mixer(Bank(), 1);
        mixer.Play(e);
        return mixer;
    }

    private static float[] Mix(Mixer mixer, double seconds)
    {
        var output = new float[(int)(seconds * Rate) * 2];
        mixer.Mix(output);
        return output;
    }

    /// <summary>Every cue a steady 440 Hz tone, every Stem a one-second loop of a 220 Hz tone.</summary>
    private static SoundBank Bank(float amplitude = 0.25f, int variations = 1, double seconds = 0.5)
    {
        var length = (int)(seconds * Rate);
        var tone = Enumerable.Range(0, length).Select(i => amplitude * MathF.Sin(2 * MathF.PI * 440 * i / Rate) * (i < length - 100 ? 1 : 0)).ToArray();
        var loop = Enumerable.Range(0, Rate * 2).Select(i => (short)(8000 * MathF.Sin(2 * MathF.PI * 220 * (i / 2) / Rate))).ToArray();
        return new SoundBank(
            [.. Enum.GetValues<SoundCue>().Select(_ => (IReadOnlyList<float[]>)[.. Enumerable.Repeat(tone, variations)])],
            [.. Enum.GetValues<MusicStem>().Select(_ => (IReadOnlyList<short[]>)[loop])]);
    }

    private static double Rms(float[] stereo, int? channel = null)
    {
        var (sum, count) = (0.0, 0);
        for (var i = 0; i < stereo.Length; i++)
        {
            if (channel is null || i % 2 == channel)
            {
                (sum, count) = (sum + (stereo[i] * stereo[i]), count + 1);
            }
        }

        return Math.Sqrt(sum / count);
    }
}
