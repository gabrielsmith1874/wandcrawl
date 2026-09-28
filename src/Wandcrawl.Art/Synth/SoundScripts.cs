using Wandcrawl.Core.Audio;
using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Raster;

namespace Wandcrawl.Art.Synth;

/// <summary>
/// The Sound Script of every Sound Cue. Each sound is layered (a transient, a body, a tail) and has
/// its own loudness, from footsteps at -32 dB to the loudest at -22, so the Mixer plays them at
/// unity; the sounds heard many times a second sit lowest above the footsteps: the cast under every
/// Spell's impact, the impacts under a hit on a body, a hit under a slaying. Every cue bakes several
/// variations, each drawn from its own generator with its pitches and filters nudged. The palette is
/// tuned around D: chimes and bells on the D minor pentatonic.
/// </summary>
public static class SoundScripts
{
    private const double D5 = 587.33;

    /// <summary>How many variations of <paramref name="cue"/> are baked; the Mixer picks one per play.</summary>
    public static int Variations(SoundCue cue) => cue == SoundCue.Cast ? 6 : CueMix.For(cue).Voices > 1 ? 4 : 2;

    /// <summary>Variation <paramref name="variation"/> of the sound of <paramref name="cue"/>, synthesized.</summary>
    public static float[] Render(SoundCue cue, int variation, ulong seed)
    {
        var rng = Rng.Stream(seed, $"sound.{SoundCues.FileName(cue)}.{variation}");
        return Synthesizer.Render(For(cue, rng), rng);
    }

    /// <summary>The sound of <paramref name="cue"/>, its pitches and filters nudged by <paramref name="r"/>.</summary>
    public static Sound For(SoundCue cue, Rng r) => cue switch
    {
        SoundCue.Steam => new(
            -26,
            new Layer { Osc = Osc.White, Filter = FilterMode.HighPass, Cutoff = Near(r, 2800, 0.15), Attack = 0.03, Hold = 0.12, Decay = 0.45, Gain = 0.6 },
            new Layer { Osc = Osc.White, Filter = FilterMode.BandPass, Cutoff = 6500, Resonance = 0.8, Attack = 0.02, Hold = 0.1, Decay = 0.35, Gain = 0.4 },
            new Layer { Osc = Osc.Crackle, Pitch = 90, Filter = FilterMode.BandPass, Cutoff = 1500, Decay = 0.4, Gain = 0.3 }),
        SoundCue.Ignite => new(
            -26,
            new Layer { Osc = Osc.Pink, Filter = FilterMode.BandPass, Cutoff = Near(r, 400, 0.1), CutoffEnd = 3000, Sweep = 0.07, Resonance = 0.7, Attack = 0.03, Decay = 0.55, Drive = 0.8, Gain = 0.9 },
            new Layer { Osc = Osc.Crackle, Pitch = 240, Filter = FilterMode.BandPass, Cutoff = 3000, Attack = 0.02, Decay = 0.6, Gain = 0.7 },
            new Layer { Pitch = 90, Decay = 0.2, Gain = 0.25 })
        {
            Reverb = new(0.15, 0.45),
        },
        SoundCue.Shatter => new(
            -22,
            new Layer { Osc = Osc.White, Filter = FilterMode.BandPass, Cutoff = 3000, Decay = 0.03, Gain = 0.8 },
            new Layer { Pitch = Near(r, 2100, 0.1), Decay = 0.12, Gain = 0.3 },
            new Layer { Pitch = Near(r, 3300, 0.1), Decay = 0.09, Gain = 0.25 },
            new Layer { Pitch = Near(r, 4700, 0.1), Decay = 0.07, Gain = 0.2 },
            new Layer { Pitch = Near(r, 5900, 0.1), Decay = 0.05, Gain = 0.15 },
            new Layer { Osc = Osc.Crackle, Pitch = 700, Filter = FilterMode.BandPass, Cutoff = 5000, Decay = 0.3, Gain = 0.5 },
            new Layer { Osc = Osc.Brown, Filter = FilterMode.LowPass, Cutoff = 600, Decay = 0.3, Gain = 0.5 })
        {
            Reverb = new(0.18, 0.45, 0.4),
        },
        SoundCue.Glaze => new(
            -26,
            new Layer { Osc = Osc.Crackle, Pitch = 900, Filter = FilterMode.BandPass, Cutoff = Near(r, 4200, 0.1), Decay = 0.35, Gain = 0.7 },
            Bell(0, Near(r, 1568, 0.03), 0.3, 0.3, 4.1, 1),
            new Layer { Osc = Osc.White, Filter = FilterMode.HighPass, Cutoff = 5000, Decay = 0.2, Gain = 0.25 })
        {
            Reverb = new(0.18, 0.45, 0.35),
        },
        SoundCue.FootstepSoft => new(
            -32,
            new Layer { Osc = Osc.Pink, Filter = FilterMode.BandPass, Cutoff = Near(r, 700, 0.2), Resonance = 0.7, Decay = 0.07, Gain = 0.7 },
            new Layer { Osc = Osc.Crackle, Pitch = 500, Filter = FilterMode.BandPass, Cutoff = Near(r, 2200, 0.2), Decay = 0.06, Gain = 0.4 }),
        SoundCue.FootstepHard => new(
            -32,
            new Layer { Osc = Osc.White, Filter = FilterMode.BandPass, Cutoff = Near(r, 1800, 0.15), Resonance = 1.5, Decay = 0.03, Gain = 0.7 },
            new Layer { Osc = Osc.Triangle, Pitch = Near(r, 320, 0.1), PitchEnd = 220, Glide = 0.01, Decay = 0.035, Gain = 0.4 })
        {
            Reverb = new(0.1, 0.25),
        },
        SoundCue.FootstepWet => new(
            -32,
            new Layer { Osc = Osc.White, Filter = FilterMode.BandPass, Cutoff = Near(r, 1200, 0.15), CutoffEnd = 3000, Sweep = 0.04, Resonance = 1.2, Attack = 0.003, Decay = 0.12, Gain = 0.7 },
            new Layer { Pitch = Near(r, 420, 0.1), PitchEnd = 820, Glide = 0.03, Decay = 0.05, Gain = 0.3 },
            new Layer { Osc = Osc.Crackle, Pitch = 400, Filter = FilterMode.BandPass, Cutoff = 3500, Decay = 0.1, Gain = 0.3 }),
        SoundCue.Click => new(
            -28,
            new Layer { Osc = Osc.White, Filter = FilterMode.HighPass, Cutoff = 4500, Decay = 0.004, Gain = 0.6 },
            new Layer { Pitch = Near(r, 2200, 0.03), Decay = 0.025, Gain = 0.5 },
            new Layer { Osc = Osc.Triangle, Pitch = 900, Decay = 0.018, Gain = 0.3 }),
        SoundCue.MenuOpen => new(
            -24,
            new Layer { Osc = Osc.Pink, Filter = FilterMode.BandPass, Cutoff = 400, CutoffEnd = 1800, Sweep = 0.1, Attack = 0.05, Decay = 0.22, Gain = 0.5 },
            Bell(0.03, D5, 0.6, 0.3, 2, 1),
            new Layer { Pitch = 147, Attack = 0.02, Decay = 0.3, Gain = 0.3 })
        {
            Reverb = new(0.25, 0.6),
        },
        SoundCue.MenuMove => new(
            -32,
            new Layer { Pitch = Near(r, 1600, 0.02), Decay = 0.03, Gain = 0.6 },
            new Layer { Osc = Osc.White, Filter = FilterMode.HighPass, Cutoff = 5000, Decay = 0.003, Gain = 0.3 }),
        SoundCue.Cast => new(
            -31.5,
            new Layer { Osc = Osc.Triangle, Pitch = Near(r, 1760, 0.08), PitchEnd = Near(r, 620, 0.1), Glide = 0.025, Attack = 0.002, Decay = 0.09, Gain = 0.6 },
            new Layer { Pitch = Near(r, 2640, 0.08), PitchEnd = 1320, Glide = 0.03, Decay = 0.05, Gain = 0.25 },
            new Layer { Osc = Osc.White, Filter = FilterMode.BandPass, Cutoff = Near(r, 3500, 0.15), CutoffEnd = 1200, Sweep = 0.05, Resonance = 1.2, Decay = 0.06, Gain = 0.35 })
        {
            Reverb = new(0.12, 0.3),
        },
        SoundCue.Impact => new(
            -29,
            new Layer { Osc = Osc.Pink, Filter = FilterMode.BandPass, Cutoff = Near(r, 1500, 0.2), Resonance = 0.9, Decay = 0.06, Drive = 0.5, Gain = 0.7 },
            new Layer { Osc = Osc.Crackle, Pitch = 900, Filter = FilterMode.BandPass, Cutoff = Near(r, 4200, 0.15), Decay = 0.12, Gain = 0.45 },
            new Layer { Pitch = Near(r, 180, 0.1), PitchEnd = 90, Glide = 0.03, Decay = 0.08, Gain = 0.35 })
        {
            Reverb = new(0.12, 0.35),
        },
        SoundCue.SpellFound => new(
            -23,
            Bell(0, D5, 0.5, 0.35, 2, 1.2),
            Bell(0.07, D5 * 1.1892, 0.5, 0.35, 2, 1.1),
            Bell(0.14, D5 * 1.4983, 0.8, 0.4, 2, 1),
            new Layer { Osc = Osc.White, Filter = FilterMode.BandPass, Cutoff = 5000, CutoffEnd = 9000, Sweep = 0.3, Attack = 0.08, Decay = 0.4, Gain = 0.15 })
        {
            Reverb = new(0.3, 0.6),
        },
        SoundCue.Refused => new(
            -28,
            new Layer { Osc = Osc.Triangle, Pitch = 220, PitchEnd = 150, Glide = 0.08, Decay = 0.14, Gain = 0.6 },
            new Layer { Osc = Osc.Triangle, Start = 0.09, Pitch = 165, PitchEnd = 110, Glide = 0.08, Decay = 0.16, Gain = 0.5 },
            new Layer { Osc = Osc.Pink, Filter = FilterMode.LowPass, Cutoff = 500, Decay = 0.05, Gain = 0.4 }),
        SoundCue.Hurt => new(
            -23,
            new Layer { Osc = Osc.Saw, Pitch = Near(r, 330, 0.05), PitchEnd = 150, Glide = 0.12, Filter = FilterMode.LowPass, Cutoff = 1800, CutoffEnd = 500, Sweep = 0.15, Decay = 0.22, Drive = 0.6, Gain = 0.6 },
            new Layer { Osc = Osc.Pink, Filter = FilterMode.BandPass, Cutoff = Near(r, 900, 0.15), Resonance = 1.1, Decay = 0.08, Gain = 0.6 },
            new Layer { Pitch = 110, PitchEnd = 70, Glide = 0.08, Decay = 0.18, Gain = 0.4 })
        {
            Reverb = new(0.12, 0.35),
        },
        SoundCue.Blink => new(
            -29,
            new Layer { Pitch = Near(r, 520, 0.08), PitchEnd = 1900, Glide = 0.12, Attack = 0.004, Decay = 0.14, Gain = 0.5, Unison = 2, Detune = 12 },
            new Layer { Osc = Osc.White, Filter = FilterMode.BandPass, Cutoff = Near(r, 1500, 0.1), CutoffEnd = 6000, Sweep = 0.12, Resonance = 1.4, Decay = 0.1, Gain = 0.35 },
            new Layer { Osc = Osc.Triangle, Start = 0.13, Pitch = Near(r, 1400, 0.05), PitchEnd = 900, Glide = 0.05, Decay = 0.08, Gain = 0.3 })
        {
            Reverb = new(0.15, 0.4),
        },
        SoundCue.Slain => new(
            -24,
            new Layer { Osc = Osc.Brown, Filter = FilterMode.LowPass, Cutoff = Near(r, 900, 0.15), CutoffEnd = 250, Sweep = 0.2, Attack = 0.004, Decay = 0.3, Drive = 0.7, Gain = 0.8 },
            new Layer { Osc = Osc.Triangle, Pitch = Near(r, 260, 0.1), PitchEnd = 60, Glide = 0.2, Decay = 0.28, Gain = 0.45 },
            new Layer { Osc = Osc.Crackle, Pitch = 600, Filter = FilterMode.BandPass, Cutoff = 2400, Decay = 0.35, Gain = 0.4 })
        {
            Reverb = new(0.15, 0.4),
        },
        SoundCue.Spit => new(
            -27,
            new Layer { Osc = Osc.White, Filter = FilterMode.BandPass, Cutoff = Near(r, 700, 0.15), CutoffEnd = 2200, Sweep = 0.06, Resonance = 2, Attack = 0.005, Decay = 0.12, Gain = 0.7 },
            new Layer { Pitch = Near(r, 180, 0.1), PitchEnd = 420, Glide = 0.05, Decay = 0.1, Gain = 0.4 })
        {
            Reverb = new(0.1, 0.3),
        },
        SoundCue.Spawn => new(
            -26,
            new Layer { Pitch = Near(r, D5 / 2, 0.02), PitchEnd = D5, Glide = 0.8, Vibrato = 20, Attack = 0.3, Hold = 0.3, Decay = 0.4, Gain = 0.4, Unison = 3, Detune = 18 },
            new Layer { Osc = Osc.White, Filter = FilterMode.BandPass, Cutoff = 1200, CutoffEnd = 5000, Sweep = 0.9, Resonance = 1.5, Attack = 0.4, Decay = 0.5, Gain = 0.3 })
        {
            Reverb = new(0.3, 0.6),
        },
        // The Doors' own slams carry the stone; the lock is the trap springing, a low clash a semitone apart.
        SoundCue.Lock => new(
            -23,
            new Layer { Osc = Osc.Saw, Pitch = 73.4, Unison = 3, Detune = 25, Filter = FilterMode.LowPass, Cutoff = 200, CutoffEnd = 1400, Sweep = 0.25, Attack = 0.02, Hold = 0.2, Decay = 0.9, Drive = 0.5, Gain = 0.5 },
            new Layer { Osc = Osc.Saw, Pitch = 77.8, Unison = 2, Detune = 20, Filter = FilterMode.LowPass, Cutoff = 300, CutoffEnd = 1100, Sweep = 0.3, Attack = 0.03, Hold = 0.2, Decay = 0.9, Gain = 0.35 },
            Bell(0, Near(r, D5 / 4 * 1.0595, 0.01), 1.4, 0.3, 1.41, 1.5))
        {
            Reverb = new(0.3, 0.7),
        },
        SoundCue.Clear => new(
            -23,
            Bell(0, D5, 0.9, 0.35, 2, 1),
            Bell(0.08, D5 * 4 / 3, 0.9, 0.3, 2, 1),
            Bell(0.16, D5 * 3 / 2, 1.2, 0.3, 2, 1),
            new Layer { Osc = Osc.Brown, Filter = FilterMode.LowPass, Cutoff = 400, Decay = 0.4, Gain = 0.3 })
        {
            Reverb = new(0.3, 0.7),
        },
        SoundCue.GameOver => new(
            -22,
            Bell(0, D5 / 4, 2.4, 0.5, 1.4, 1.5),
            new Layer { Pitch = 73.4, PitchEnd = 49, Glide = 1.5, Attack = 0.05, Hold = 0.4, Decay = 1.6, Gain = 0.4, Unison = 2, Detune = 10 },
            new Layer { Osc = Osc.Brown, Filter = FilterMode.LowPass, Cutoff = 300, Attack = 0.1, Decay = 1.5, Gain = 0.4 })
        {
            Reverb = new(0.35, 0.8),
        },
        SoundCue.Hit => new(
            -25,
            new Layer { Osc = Osc.White, Filter = FilterMode.HighPass, Cutoff = 3000, Decay = 0.008, Gain = 0.5 },
            new Layer { Osc = Osc.Pink, Filter = FilterMode.BandPass, Cutoff = Near(r, 900, 0.2), Resonance = 1.2, Decay = 0.07, Drive = 0.8, Gain = 0.9 },
            new Layer { Pitch = Near(r, 190, 0.1), PitchEnd = 95, Glide = 0.03, Decay = 0.1, Drive = 0.4, Gain = 0.45 })
        {
            Reverb = new(0.08, 0.3),
        },
        SoundCue.Bounce => new(
            -30,
            new Layer { Osc = Osc.Triangle, Pitch = Near(r, 700, 0.1), PitchEnd = 1300, Glide = 0.02, Decay = 0.08, Gain = 0.6 },
            new Layer { Pitch = Near(r, 2100, 0.08), Decay = 0.04, Gain = 0.25 },
            new Layer { Osc = Osc.White, Filter = FilterMode.BandPass, Cutoff = 2500, Resonance = 1.5, Decay = 0.015, Gain = 0.3 })
        {
            Reverb = new(0.1, 0.3),
        },
        SoundCue.Release => new(
            -27,
            new Layer { Osc = Osc.White, Filter = FilterMode.BandPass, Cutoff = Near(r, 5000, 0.1), CutoffEnd = 900, Sweep = 0.05, Resonance = 1.5, Decay = 0.15, Gain = 0.6 },
            Bell(0, Near(r, D5 * 2, 0.03), 0.25, 0.35, 3.5, 2),
            new Layer { Pitch = 220, PitchEnd = 90, Glide = 0.04, Decay = 0.1, Drive = 0.5, Gain = 0.5 })
        {
            Reverb = new(0.15, 0.4),
        },
        SoundCue.Splat => new(
            -28,
            new Layer { Osc = Osc.Pink, Filter = FilterMode.BandPass, Cutoff = Near(r, 1400, 0.15), CutoffEnd = 400, Sweep = 0.05, Resonance = 1.5, Attack = 0.003, Decay = 0.14, Drive = 0.4, Gain = 0.8 },
            new Layer { Osc = Osc.Crackle, Pitch = 500, Filter = FilterMode.BandPass, Cutoff = 2500, Decay = 0.18, Gain = 0.4 },
            new Layer { Pitch = Near(r, 260, 0.1), PitchEnd = 120, Glide = 0.04, Decay = 0.08, Gain = 0.3 }),
        SoundCue.DoorOpen => new(
            -28,
            new Layer { Osc = Osc.Brown, Filter = FilterMode.BandPass, Cutoff = Near(r, 350, 0.15), CutoffEnd = 600, Sweep = 0.3, Resonance = 1.2, Attack = 0.06, Hold = 0.3, Decay = 0.25, Tremolo = 0.5, TremoloRate = 23, Drive = 0.6, Gain = 0.9 },
            new Layer { Osc = Osc.Crackle, Pitch = 180, Filter = FilterMode.BandPass, Cutoff = 2200, Attack = 0.05, Hold = 0.3, Decay = 0.2, Gain = 0.4 },
            new Layer { Pitch = 55, Attack = 0.08, Hold = 0.25, Decay = 0.3, Gain = 0.35 })
        {
            Reverb = new(0.2, 0.5),
        },
        SoundCue.DoorShut => new(
            -25,
            new Layer { Osc = Osc.Brown, Filter = FilterMode.BandPass, Cutoff = 400, Resonance = 1.2, Attack = 0.03, Hold = 0.08, Decay = 0.06, Tremolo = 0.5, TremoloRate = 25, Gain = 0.5 },
            new Layer { Start = 0.12, Osc = Osc.Brown, Filter = FilterMode.LowPass, Cutoff = Near(r, 700, 0.1), Decay = 0.4, Drive = 0.8, Gain = 1 },
            new Layer { Start = 0.12, Pitch = Near(r, 80, 0.05), PitchEnd = 45, Glide = 0.1, Decay = 0.45, Gain = 0.6 },
            new Layer { Start = 0.12, Osc = Osc.Crackle, Pitch = 400, Filter = FilterMode.BandPass, Cutoff = 1800, Decay = 0.35, Gain = 0.45 })
        {
            Reverb = new(0.3, 0.7, 0.4),
        },
        // The Brood Mother: a wet, chittering growl rising into its attack.
        SoundCue.BossRoar => new(
            -24,
            new Layer { Osc = Osc.Saw, Pitch = Near(r, 62, 0.05), PitchEnd = 98, Glide = 0.5, Vibrato = 35, Unison = 3, Detune = 30, Filter = FilterMode.BandPass, Cutoff = Near(r, 500, 0.1), CutoffEnd = 1100, Sweep = 0.45, Resonance = 1.4, Attack = 0.12, Hold = 0.35, Decay = 0.35, Drive = 0.7, Gain = 0.7 },
            new Layer { Osc = Osc.Crackle, Pitch = Near(r, 160, 0.1), Filter = FilterMode.BandPass, Cutoff = 2600, Attack = 0.1, Hold = 0.4, Decay = 0.3, Tremolo = 0.6, TremoloRate = 17, Gain = 0.45 },
            new Layer { Osc = Osc.Brown, Filter = FilterMode.LowPass, Cutoff = 300, Attack = 0.1, Hold = 0.3, Decay = 0.4, Gain = 0.4 })
        {
            Reverb = new(0.3, 0.6),
        },
        SoundCue.BossRing => new(
            -25,
            new Layer { Osc = Osc.White, Filter = FilterMode.BandPass, Cutoff = Near(r, 600, 0.1), CutoffEnd = 3200, Sweep = 0.12, Resonance = 1.6, Attack = 0.01, Decay = 0.3, Drive = 0.5, Gain = 0.7 },
            new Layer { Pitch = Near(r, 120, 0.08), PitchEnd = 340, Glide = 0.08, Decay = 0.22, Gain = 0.45 },
            Bell(0.02, Near(r, D5 / 2, 0.02), 0.5, 0.25, 1.5, 1.2))
        {
            Reverb = new(0.25, 0.5),
        },
        SoundCue.BossSlain => new(
            -22,
            new Layer { Osc = Osc.Saw, Pitch = 98, PitchEnd = 36, Glide = 1.2, Vibrato = 25, Unison = 3, Detune = 25, Filter = FilterMode.LowPass, Cutoff = 1400, CutoffEnd = 200, Sweep = 1.2, Attack = 0.03, Hold = 0.3, Decay = 1.2, Drive = 0.6, Gain = 0.6 },
            new Layer { Osc = Osc.Brown, Filter = FilterMode.LowPass, Cutoff = Near(r, 700, 0.1), CutoffEnd = 150, Sweep = 0.8, Attack = 0.005, Decay = 1.3, Drive = 0.8, Gain = 0.8 },
            new Layer { Osc = Osc.Crackle, Pitch = 500, Filter = FilterMode.BandPass, Cutoff = 2200, Attack = 0.05, Decay = 1.0, Gain = 0.4 },
            Bell(0.35, D5 / 2, 1.8, 0.3, 2, 1))
        {
            Reverb = new(0.35, 0.8),
        },
        // A heavy body hitting stone: a deep thump, the floor's boom under it and grit skittering off.
        SoundCue.BossLand => new(
            -23,
            new Layer { Pitch = Near(r, 70, 0.05), PitchEnd = 32, Glide = 0.25, Attack = 0.003, Decay = 0.7, Drive = 0.9, Gain = 0.9 },
            new Layer { Osc = Osc.Brown, Filter = FilterMode.LowPass, Cutoff = Near(r, 600, 0.1), CutoffEnd = 120, Sweep = 0.6, Attack = 0.002, Decay = 0.9, Drive = 0.8, Gain = 0.9 },
            new Layer { Start = 0.02, Osc = Osc.Crackle, Pitch = 300, Filter = FilterMode.BandPass, Cutoff = 2000, Decay = 0.5, Gain = 0.4 })
        {
            Reverb = new(0.35, 0.8, 0.4),
        },
        // The Cinder Colossus: a deep grinding bellow, its furnace roaring up under it.
        SoundCue.ColossusRoar => new(
            -24,
            new Layer { Osc = Osc.Saw, Pitch = Near(r, 44, 0.05), PitchEnd = 58, Glide = 0.6, Vibrato = 15, Unison = 3, Detune = 18, Filter = FilterMode.LowPass, Cutoff = Near(r, 420, 0.1), CutoffEnd = 900, Sweep = 0.5, Resonance = 1.2, Attack = 0.15, Hold = 0.4, Decay = 0.4, Drive = 0.9, Gain = 0.75 },
            new Layer { Osc = Osc.Brown, Filter = FilterMode.BandPass, Cutoff = Near(r, 500, 0.1), CutoffEnd = 1400, Sweep = 0.6, Attack = 0.2, Hold = 0.35, Decay = 0.4, Tremolo = 0.4, TremoloRate = 9, Gain = 0.6 },
            new Layer { Osc = Osc.Crackle, Pitch = Near(r, 240, 0.1), Filter = FilterMode.BandPass, Cutoff = 1800, Attack = 0.15, Hold = 0.4, Decay = 0.4, Gain = 0.4 })
        {
            Reverb = new(0.35, 0.7),
        },
        // The Rime Lich: a hollow keening wail over a howl of icy wind, glass ringing in it.
        SoundCue.LichWail => new(
            -25,
            new Layer { Osc = Osc.Triangle, Pitch = Near(r, 220, 0.05), PitchEnd = 150, Glide = 0.9, Vibrato = 35, Unison = 3, Detune = 22, Filter = FilterMode.LowPass, Cutoff = 2400, CutoffEnd = 900, Sweep = 0.9, Attack = 0.2, Hold = 0.35, Decay = 0.5, Gain = 0.7 },
            new Layer { Osc = Osc.White, Filter = FilterMode.BandPass, Cutoff = Near(r, 900, 0.1), CutoffEnd = 2600, Sweep = 0.8, Resonance = 1.4, Attack = 0.25, Hold = 0.3, Decay = 0.5, Tremolo = 0.3, TremoloRate = 5, Gain = 0.45 },
            Bell(0.1, Near(r, 1320, 0.03), 0.9, 0.2, 2.7, 1.2))
        {
            Reverb = new(0.45, 0.85),
        },
        // The Hollow Pharaoh: a low groaning dirge like a horn blown in a tomb, sand hissing away under it, bones rattling.
        SoundCue.PharaohDirge => new(
            -24,
            new Layer { Osc = Osc.Saw, Pitch = Near(r, 62, 0.05), PitchEnd = 52, Glide = 0.8, Vibrato = 12, Unison = 2, Detune = 14, Filter = FilterMode.LowPass, Cutoff = Near(r, 600, 0.1), CutoffEnd = 380, Sweep = 0.8, Resonance = 1.3, Attack = 0.25, Hold = 0.4, Decay = 0.5, Drive = 0.6, Gain = 0.7 },
            new Layer { Osc = Osc.White, Filter = FilterMode.BandPass, Cutoff = Near(r, 3200, 0.1), CutoffEnd = 900, Sweep = 0.9, Attack = 0.1, Hold = 0.3, Decay = 0.6, Gain = 0.3 },
            new Layer { Start = 0.1, Osc = Osc.Crackle, Pitch = Near(r, 180, 0.1), Filter = FilterMode.BandPass, Cutoff = 1400, Attack = 0.05, Hold = 0.3, Decay = 0.4, Tremolo = 0.6, TremoloRate = 14, Gain = 0.35 })
        {
            Reverb = new(0.4, 0.8),
        },
        // The Tempest Engine: a dynamo spinning up into a rising electric whine, its coils buzzing and crackling, a brass bell struck in it.
        SoundCue.EngineWhine => new(
            -25,
            new Layer { Osc = Osc.Saw, Pitch = Near(r, 90, 0.05), PitchEnd = 360, Glide = 0.8, Unison = 3, Detune = 14, Filter = FilterMode.BandPass, Cutoff = Near(r, 900, 0.1), CutoffEnd = 3200, Sweep = 0.8, Resonance = 1.3, Attack = 0.1, Hold = 0.45, Decay = 0.4, Tremolo = 0.5, TremoloRate = 50, Drive = 0.7, Gain = 0.7 },
            new Layer { Osc = Osc.Crackle, Pitch = Near(r, 1200, 0.1), Filter = FilterMode.BandPass, Cutoff = 5000, Attack = 0.2, Hold = 0.4, Decay = 0.3, Gain = 0.4 },
            Bell(0.05, Near(r, 660, 0.03), 0.8, 0.2, 2.7, 1.1))
        {
            Reverb = new(0.35, 0.75),
        },
        // A charging body slamming into stone: a heavy thud, an iron clang ringing off and chips skittering.
        SoundCue.Slam => new(
            -23,
            new Layer { Pitch = Near(r, 64, 0.05), PitchEnd = 30, Glide = 0.2, Attack = 0.002, Decay = 0.55, Drive = 0.9, Gain = 0.9 },
            new Layer { Osc = Osc.Brown, Filter = FilterMode.LowPass, Cutoff = Near(r, 900, 0.1), CutoffEnd = 150, Sweep = 0.4, Attack = 0.002, Decay = 0.6, Drive = 0.7, Gain = 0.8 },
            Bell(0.005, Near(r, 220, 0.03), 0.9, 0.35, 2.7, 1.1),
            new Layer { Start = 0.03, Osc = Osc.Crackle, Pitch = 400, Filter = FilterMode.BandPass, Cutoff = 2400, Decay = 0.4, Gain = 0.4 })
        {
            Reverb = new(0.3, 0.7, 0.4),
        },
        // Lightning: a buzzing crack, a sizzle of static and a bright zing falling away.
        SoundCue.Zap => new(
            -28,
            new Layer { Osc = Osc.White, Filter = FilterMode.HighPass, Cutoff = Near(r, 4000, 0.15), Decay = 0.02, Gain = 0.7 },
            new Layer { Osc = Osc.Saw, Pitch = Near(r, 120, 0.1), Unison = 3, Detune = 40, Filter = FilterMode.BandPass, Cutoff = 2400, Resonance = 1.2, Attack = 0.002, Decay = 0.12, Tremolo = 0.7, TremoloRate = 60, Drive = 0.8, Gain = 0.6 },
            new Layer { Osc = Osc.Crackle, Pitch = 1400, Filter = FilterMode.BandPass, Cutoff = Near(r, 6000, 0.1), Decay = 0.18, Gain = 0.45 },
            new Layer { Osc = Osc.Triangle, Pitch = Near(r, 2600, 0.08), PitchEnd = 900, Glide = 0.08, Decay = 0.1, Gain = 0.2 })
        {
            Reverb = new(0.12, 0.35),
        },
        // A Blast: a deep boom, a roar of fire and debris rattling down after.
        SoundCue.Explosion => new(
            -27,
            new Layer { Osc = Osc.White, Filter = FilterMode.LowPass, Cutoff = Near(r, 3000, 0.1), CutoffEnd = 300, Sweep = 0.3, Attack = 0.001, Decay = 0.35, Drive = 0.9, Gain = 0.8 },
            new Layer { Pitch = Near(r, 75, 0.08), PitchEnd = 34, Glide = 0.3, Attack = 0.002, Decay = 0.55, Drive = 1, Gain = 0.9 },
            new Layer { Osc = Osc.Pink, Filter = FilterMode.BandPass, Cutoff = Near(r, 500, 0.15), CutoffEnd = 1800, Sweep = 0.15, Resonance = 0.8, Attack = 0.01, Decay = 0.5, Drive = 0.7, Gain = 0.6 },
            new Layer { Start = 0.05, Osc = Osc.Crackle, Pitch = 320, Filter = FilterMode.BandPass, Cutoff = 2400, Decay = 0.6, Gain = 0.4 })
        {
            Reverb = new(0.3, 0.7, 0.4),
        },
        // A Coin picked up: two small high bells a fifth apart, bright and short.
        SoundCue.Coin => new(
            -28,
            Bell(0, Near(r, D5 * 4, 0.02), 0.18, 0.4, 3.5, 1.3),
            Bell(0.045, Near(r, D5 * 4 * 1.4983, 0.02), 0.3, 0.35, 3.5, 1.1),
            new Layer { Osc = Osc.White, Filter = FilterMode.HighPass, Cutoff = 7000, Decay = 0.03, Gain = 0.2 }),

        // A Ware bought: a bag of Coins set down and a rising run of three bells on the pentatonic.
        SoundCue.Buy => new(
            -24,
            new Layer { Osc = Osc.Crackle, Pitch = 500, Filter = FilterMode.BandPass, Cutoff = Near(r, 4200, 0.1), Decay = 0.18, Gain = 0.45 },
            Bell(0.03, D5 * 2, 0.35, 0.35, 3.5, 1.2),
            Bell(0.1, D5 * 2 * 1.1892, 0.35, 0.35, 3.5, 1.1),
            Bell(0.17, D5 * 2 * 1.4983, 0.7, 0.4, 3.5, 1))
        {
            Reverb = new(0.25, 0.5),
        },
        _ => throw new ArgumentOutOfRangeException(nameof(cue), cue, "No Sound Script for this cue."),
    };

    /// <summary>A struck bell: a sine frequency-modulated at <paramref name="ratio"/>, its brightness falling away faster than its ring.</summary>
    internal static Layer Bell(double start, double pitch, double decay, double gain, double ratio, double index) =>
        new() { Start = start, Pitch = pitch, FmRatio = ratio, FmIndex = index, FmDecay = decay * 0.25, Attack = 0.001, Decay = decay, Gain = gain };

    /// <summary><paramref name="x"/> nudged by up to <paramref name="spread"/> of itself either way.</summary>
    private static double Near(Rng r, double x, double spread) => x * (1 + (spread * ((r.NextFloat() * 2) - 1)));
}
