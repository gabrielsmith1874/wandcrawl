using Wandcrawl.Core.Audio;
using Wandcrawl.Core.Materials;
using Wandcrawl.Core.Mods;
using Wandcrawl.Core.Raster;

namespace Wandcrawl.Core.Enemies;

/// <summary>A Calamity in <see cref="Content.Calamities"/>.</summary>
public readonly record struct CalamityId(int Index) : IHandle<CalamityId>
{
    public static CalamityId At(int index) => new(index);
}

/// <summary>
/// One Calamity: a rare, deadly turn a guarded Room takes as its Doors lock. Each guarded Room but the
/// Boss Room is struck by it with <see cref="Odds"/> in a thousand, from Floor <see cref="From"/> down.
/// It may crowd the Room with <see cref="EncounterSystem.MostEnemies"/> enemies, draw them from a Floor
/// <see cref="Deeper"/> down, give them <see cref="HealthPercent"/> of their Health, send <see cref="Waves"/>
/// more once each is slain, and throw a <see cref="Barrage"/> of Lobs at the Wizard every
/// <see cref="BarrageEvery"/> ticks until the Room is cleared. Values are working values; balance is the owner's QA.
/// </summary>
public sealed record Calamity(NamespacedId Id) : IDefinition
{
    public const string RainOfFire = "rain-of-fire";
    public const string Horde = "horde";
    public const string Incursion = "incursion";
    public const string Frenzy = "frenzy";

    /// <summary>The name its banner shows as it strikes.</summary>
    public string Name { get; init; } = "";

    /// <summary>The line under its name.</summary>
    public string Epithet { get; init; } = "";

    /// <summary>The color of its banner's rule.</summary>
    public Rgba32 Color { get; init; } = new(230, 70, 60);

    /// <summary>The sound of it striking.</summary>
    public SoundCue Cue { get; init; } = SoundCue.BossRoar;

    /// <summary>In how many of a thousand guarded Rooms it strikes.</summary>
    public int Odds { get; init; }

    /// <summary>The first Floor it may strike on.</summary>
    public int From { get; init; } = 1;

    /// <summary>How many Floors of the run further down its enemies come from; 0 for the Room's own Floor.</summary>
    public int Deeper { get; init; }

    /// <summary>Whether its Room holds the most enemies an Encounter may.</summary>
    public bool Crowd { get; init; }

    /// <summary>The Health its enemies spawn with, in percent of their own.</summary>
    public int HealthPercent { get; init; } = 100;

    /// <summary>Waves of enemies, rolled afresh, that spawn after the first is slain, each after the one before.</summary>
    public int Waves { get; init; }

    /// <summary>The Lobs thrown at the Wizard, the first at its feet, while the fight lasts; null for none.</summary>
    public Lobbing? Barrage { get; init; }

    /// <summary>Ticks between Barrages.</summary>
    public int BarrageEvery { get; init; } = 60;

    /// <summary>Whether it may strike a Room of Floor <paramref name="depth"/>: from its first Floor on, where the Floor it draws enemies from has some.</summary>
    public bool Strikes(Content content, int depth) =>
        depth >= From && content.Enemies.Handles.Any(h => !content.Enemies.IsExcluded(h) && !content.Enemies[h].IsBoss && content.Enemies[h].Floor == content.FloorBelow(depth, Deeper));

    /// <summary>The base game's Calamities.</summary>
    internal static void Register(ModBuilder builder)
    {
        var calamities = builder.Content.Calamities;
        calamities.Register(new Calamity(builder.Id(RainOfFire))
        {
            Name = "RAIN OF FIRE",
            Epithet = "THE CEILING POURS BURNING OIL",
            Color = new(255, 140, 40),
            Cue = SoundCue.ColossusRoar,
            Odds = 10,
            Barrage = new Lobbing(3, 40, 50, MaterialId.Oil, 40, 2, 3),
            BarrageEvery = 70,
        });
        calamities.Register(new Calamity(builder.Id(Horde)) { Name = "THE HORDE", Epithet = "THEY KEEP COMING", Odds = 10, Waves = 2 });
        calamities.Register(new Calamity(builder.Id(Incursion)) { Name = "INCURSION", Epithet = "SOMETHING CLIMBED UP FROM BELOW", Color = new(190, 110, 255), Odds = 10, Deeper = 1 });
        calamities.Register(new Calamity(builder.Id(Frenzy)) { Name = "FRENZY", Epithet = "THE PACK SMELLS BLOOD", Odds = 10, Crowd = true, HealthPercent = 150 });
    }
}
