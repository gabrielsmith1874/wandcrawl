using Wandcrawl.Art.Bake;
using Wandcrawl.Core.Audio;
using Wandcrawl.Core.Enemies;
using Wandcrawl.Core.Mods;
using Wandcrawl.Core.Scenes;
using Wandcrawl.Core.Simulation;
using Wandcrawl.Core.Wands;

namespace Wandcrawl.Tests.Core.Audio;

/// <summary>A scripted fight through the first Rooms of a Floor, its cues mixed tick by tick through the Mixer with every baked sound, and the samples measured.</summary>
public class FightMixTests
{
    private const int Ticks = 3600;
    private const int FramesPerTick = Mixer.SampleRate / SimulationHost.TicksPerSecond;

    private static readonly Lazy<Fight> Heard = new(() => Fight.Run(1));

    [Fact]
    public void A_scripted_fight_mixes_under_the_ceiling_without_leaning_on_the_limiter()
    {
        var fight = Heard.Value;

        Assert.True(fight.FightSeconds > 10, $"Only {fight.FightSeconds:F1} s of fighting.");
        Assert.InRange(fight.Peak, 0.1, Mixer.Ceiling);
        Assert.True(fight.LimitedShare < 0.02, $"The limiter pulled more than 1 dB on {fight.LimitedShare:P1} of the ticks.");
        Assert.InRange(fight.FightRmsDb, -30, -15);
        Assert.True(fight.FightRmsDb > fight.CalmRmsDb, $"The fight at {fight.FightRmsDb:F1} dB is no louder than the calm at {fight.CalmRmsDb:F1} dB.");
    }

    [Fact]
    public void A_scripted_fight_keeps_the_cast_sparse_and_every_cue_to_a_few_a_second_on_average()
    {
        var fight = Heard.Value;
        double Rate(SoundCue cue) => fight.FightStarts[(int)cue] / fight.FightSeconds;

        Assert.InRange(fight.Started[(int)SoundCue.Cast], 1, fight.Casts);
        Assert.True(Rate(SoundCue.Cast) <= 1000.0 / CueMix.For(SoundCue.Cast).CooldownMs);
        Assert.All(Enum.GetValues<SoundCue>(), cue => Assert.True(Rate(cue) <= 5, $"{cue} started {Rate(cue):F1} times a second."));
        Assert.True(fight.StartsPerFightSecond <= 24, $"{fight.StartsPerFightSecond:F1} sounds started a second.");
        Assert.True(fight.VoicesMax < Mixer.MaxVoices, "The fight took every Voice.");
        Assert.True(fight.Started[(int)SoundCue.Hit] > 0 && fight.Started[(int)SoundCue.Slain] > 0);
    }

    [Fact]
    public void In_any_one_second_no_cue_starts_more_often_than_its_cooldown_allows_and_all_of_them_at_most_40_times()
    {
        var fight = Heard.Value;

        // A second can hold one start more than its length over the cooldown, at each end.
        Assert.All(Enum.GetValues<SoundCue>(), cue => Assert.True(
            fight.PeakSecond[(int)cue] <= (1000 / CueMix.For(cue).CooldownMs) + 1,
            $"{cue} started {fight.PeakSecond[(int)cue]} times in one second."));
        Assert.True(fight.PeakSecondAll <= 40, $"{fight.PeakSecondAll} sounds started in one second.");
    }

    [Fact]
    public void The_music_rises_with_the_fight()
    {
        var fight = Heard.Value;

        Assert.True(fight.PulseMax > 0.8f, $"The pulse only reached {fight.PulseMax:F2}.");
        Assert.True(fight.SurgeMax > 0.1f, $"The surge only reached {fight.SurgeMax:F2}.");
    }

    private sealed class Fight
    {

        public int[] Started { get; } = new int[Enum.GetValues<SoundCue>().Length];

        public int[] FightStarts { get; } = new int[Enum.GetValues<SoundCue>().Length];

        /// <summary>The most starts of each cue within any 60 ticks.</summary>
        public int[] PeakSecond { get; } = new int[Enum.GetValues<SoundCue>().Length];

        public int PeakSecondAll { get; set; }

        public int Casts { get; set; }

        public double FightSeconds { get; set; }

        public double Peak { get; set; }

        public double LimitedShare { get; set; }

        public double FightRmsDb { get; set; }

        public double CalmRmsDb { get; set; }

        public float PulseMax { get; set; }

        public float SurgeMax { get; set; }

        public int VoicesMax { get; set; }

        public double StartsPerFightSecond { get; set; }

        public static Fight Run(ulong seed)
        {
            var fight = new Fight();
            using var host = new SimulationHost(new FloorScene(seed, Content.Base, deck: BaseSpells.StartingDeck));
            var scene = (FloorScene)host.Scene;
            var pilot = new FloorPilot();
            var mixer = new Mixer(ArtBake.Sounds(), seed);
            var events = new List<CueEvent>();
            var frames = new float[FramesPerTick * 2];
            var (fightTicks, limited, total) = (0, 0, 0);
            var (fightSum, fightCount, calmSum, calmCount) = (0.0, 0L, 0.0, 0L);
            var startsInFight = 0;
            var lastSecond = new Queue<int[]>();
            var inSecond = new int[fight.Started.Length];
            for (var tick = 0; tick < Ticks && !scene.Over; tick++)
            {
                var wait = scene.Wand.Wait;
                host.Step(pilot.Next(scene.Floor, scene.World, scene.WizardPosition));
                fight.Casts += wait <= 1 && scene.Wand.Wait > 0 && scene.Wand.WaitLength == scene.Wand.Wait ? 1 : 0;
                events.Clear();
                scene.Cues.TakeInto(events);
                var before = Enum.GetValues<SoundCue>().Select(mixer.Started).ToArray();
                foreach (var e in events)
                {
                    mixer.Play(e);
                }

                var mood = scene.Mood;
                mixer.SetMood(mood);
                mixer.Mix(frames);
                var fighting = mood.Combat > 0;
                fightTicks += fighting ? 1 : 0;
                var tickStarts = Enum.GetValues<SoundCue>().Select(cue => mixer.Started(cue) - before[(int)cue]).ToArray();
                lastSecond.Enqueue(tickStarts);
                var leaving = lastSecond.Count > SimulationHost.TicksPerSecond ? lastSecond.Dequeue() : null;
                for (var cue = 0; cue < tickStarts.Length; cue++)
                {
                    inSecond[cue] += tickStarts[cue] - (leaving?[cue] ?? 0);
                    fight.PeakSecond[cue] = Math.Max(fight.PeakSecond[cue], inSecond[cue]);
                    var started = fighting ? tickStarts[cue] : 0;
                    fight.FightStarts[cue] += started;
                    startsInFight += started;
                }

                fight.PeakSecondAll = Math.Max(fight.PeakSecondAll, inSecond.Sum());
                fight.VoicesMax = Math.Max(fight.VoicesMax, mixer.Playing());
                fight.PulseMax = Math.Max(fight.PulseMax, mixer.StemGain(MusicStem.Pulse));
                fight.SurgeMax = Math.Max(fight.SurgeMax, mixer.StemGain(MusicStem.Surge));
                limited += mixer.Limiting < 0.9f ? 1 : 0;
                total++;
                foreach (var s in frames)
                {
                    fight.Peak = Math.Max(fight.Peak, Math.Abs(s));
                    if (fighting)
                    {
                        (fightSum, fightCount) = (fightSum + (s * s), fightCount + 1);
                    }
                    else
                    {
                        (calmSum, calmCount) = (calmSum + (s * s), calmCount + 1);
                    }
                }
            }

            foreach (var cue in Enum.GetValues<SoundCue>())
            {
                fight.Started[(int)cue] = mixer.Started(cue);
            }

            fight.FightSeconds = fightTicks / (double)SimulationHost.TicksPerSecond;
            fight.LimitedShare = limited / (double)total;
            fight.FightRmsDb = 10 * Math.Log10(fightSum / Math.Max(1, fightCount));
            fight.CalmRmsDb = 10 * Math.Log10(calmSum / Math.Max(1, calmCount));
            fight.StartsPerFightSecond = startsInFight / Math.Max(1, fight.FightSeconds);
            return fight;
        }
    }
}
