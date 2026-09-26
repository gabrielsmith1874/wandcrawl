using System.Globalization;
using System.Text;

namespace Wandcrawl.Core.Rendering;

/// <summary>Which way the Wizard's Sprite faces. Side faces right; facing left mirrors it.</summary>
public enum WizardFacing : byte
{
    Down,
    Up,
    Side,
}

/// <summary>
/// The name of every Sprite the game draws. Views and the interface look Sprites up by these names,
/// Art Scripts bake Sprites under them, and <see cref="All"/> lets a baked atlas be checked for
/// completeness.
/// </summary>
public static class SpriteNames
{
    public const int WizardIdleFrames = 2;
    public const int WizardWalkFrames = 4;

    /// <summary>Frames of the Wizard curled in a Dodge Roll, each a quarter turn on from the last.</summary>
    public const int WizardRollFrames = 4;

    /// <summary>The Wizard squashed as a Dodge Roll lands.</summary>
    public const string WizardLand = "wizard-land";
    public const int EnemyFrames = 2;
    public const int BrazierFrames = 2;

    /// <summary>Projectile Sprites face one of eight directions, clockwise from east (y grows downward).</summary>
    public const int ProjectileDirections = 8;

    /// <summary>The ring on the ground under the Wizard that keeps it easy to find in a crowd.</summary>
    public const string WizardMarker = "marker-ring";

    public const string Brazier = "brazier";
    public const string Statue = "statue";

    /// <summary>The stone stand a Spell waits on to be found.</summary>
    public const string Pedestal = "pedestal";

    public const string Panel = "ui-panel";
    public const string PanelGold = "ui-panel-gold";
    public const string BarWell = "ui-bar";
    public const string Cursor = "cursor";

    /// <summary>Where the Wizard aims, drawn over the world.</summary>
    public const string Reticle = "reticle";

    /// <summary>The training dummy Projectiles are tried on, and its hit flash.</summary>
    public const string Dummy = "dummy";

    public const string DummyHit = "dummy-hit";

    /// <summary>The glob a spitter fires, a Shot.</summary>
    public const string Spit = "spit";

    /// <summary>The ring of sigils on the ground where an enemy is about to spawn, its Telegraph.</summary>
    public const string SpawnSigil = "spawn-sigil";

    /// <summary>The Wizard's Health in the interface: a Heart full, half full or empty.</summary>
    public const string HeartFull = "heart-full";

    public const string HeartHalf = "heart-half";

    public const string HeartEmpty = "heart-empty";

    /// <summary>The looks of the base Projectiles, each drawn facing <see cref="ProjectileDirections"/> ways.</summary>
    public const string SparkLook = "spark-bolt";

    public const string BurstLook = "bouncing-burst";

    public const string TriggerLook = "spark-trigger";

    public static IReadOnlyList<string> ProjectileLooks { get; } = [SparkLook, BurstLook, TriggerLook];

    /// <summary>The Sprite names of the enemies, each drawn in <see cref="EnemyFrames"/> walk frames and a hit flash.</summary>
    public static IReadOnlyList<string> Enemies { get; } = ["chaser", "runner", "spitter"];

    /// <summary>Every Sprite name, each once, in a fixed order.</summary>
    public static IReadOnlyList<string> All { get; } = BuildAll();

    /// <summary>A frame of the Wizard.</summary>
    public static string Wizard(WizardFacing facing, bool walking, int frame) =>
        string.Create(CultureInfo.InvariantCulture, $"wizard-{Kebab(facing.ToString())}-{(walking ? "walk" : "idle")}{frame}");

    public static string WizardRoll(int frame) => string.Create(CultureInfo.InvariantCulture, $"wizard-roll{frame}");

    /// <summary>
    /// Every pose of the Wizard in the order the play scenes index them: each facing's idle then walk
    /// frames, the Dodge Roll's frames, then its landing.
    /// </summary>
    public static IEnumerable<string> WizardPoses() =>
        Enum.GetValues<WizardFacing>().SelectMany(facing =>
            Enumerable.Range(0, WizardIdleFrames).Select(f => Wizard(facing, false, f))
                .Concat(Enumerable.Range(0, WizardWalkFrames).Select(f => Wizard(facing, true, f))))
            .Concat(Enumerable.Range(0, WizardRollFrames).Select(WizardRoll))
            .Append(WizardLand);

    /// <summary>The pale flash of a Wizard frame, with its silhouette, shown for a moment after the Wizard is hurt.</summary>
    public static string WizardHit(WizardFacing facing, bool walking, int frame) => Wizard(facing, walking, frame) + "-hit";

    /// <summary>Walk frame <paramref name="frame"/> of the enemy Sprite <paramref name="sprite"/>, one of <see cref="Enemies"/>.</summary>
    public static string Enemy(string sprite, int frame) => string.Create(CultureInfo.InvariantCulture, $"{sprite}-{frame}");

    /// <summary>The white flash of an enemy Sprite, shown on the tick it is hit.</summary>
    public static string EnemyHit(string sprite) => sprite + "-hit";

    /// <summary>Projectile <paramref name="look"/> facing <paramref name="direction"/>, one of <see cref="ProjectileDirections"/> (see <see cref="Direction"/>).</summary>
    public static string Projectile(string look, int direction) => string.Create(CultureInfo.InvariantCulture, $"{look}-{direction}");

    /// <summary>The interface icon of the Spell named <paramref name="spell"/>.</summary>
    public static string SpellIcon(string spell) => "spell-" + spell;

    public static string BrazierLit(int frame) => string.Create(CultureInfo.InvariantCulture, $"brazier-lit-{frame}");

    /// <summary>
    /// The nearest of the <see cref="ProjectileDirections"/> to a velocity: 0 is east, 2 south, 4 west, 6
    /// north. Integer math only, splitting the circle at tan(22.5 degrees).
    /// </summary>
    public static int Direction(int dx, int dy)
    {
        long ax = Math.Abs((long)dx), ay = Math.Abs((long)dy);
        if (ay * 1000 <= ax * 414)
        {
            return dx >= 0 ? 0 : 4;
        }

        if (ax * 1000 <= ay * 414)
        {
            return dy >= 0 ? 2 : 6;
        }

        return (dx >= 0, dy >= 0) switch
        {
            (true, true) => 1,
            (false, true) => 3,
            (false, false) => 5,
            _ => 7,
        };
    }

    /// <summary>A PascalCase name in kebab case, such as "FrostShard" to "frost-shard".</summary>
    public static string Kebab(string pascal)
    {
        var result = new StringBuilder(pascal.Length + 4);
        for (var i = 0; i < pascal.Length; i++)
        {
            if (char.IsUpper(pascal[i]) && i > 0)
            {
                result.Append('-');
            }

            result.Append(char.ToLowerInvariant(pascal[i]));
        }

        return result.ToString();
    }

    private static List<string> BuildAll()
    {
        var names = new List<string>();
        foreach (var facing in Enum.GetValues<WizardFacing>())
        {
            for (var f = 0; f < WizardIdleFrames; f++)
            {
                names.Add(Wizard(facing, false, f));
                names.Add(WizardHit(facing, false, f));
            }

            for (var f = 0; f < WizardWalkFrames; f++)
            {
                names.Add(Wizard(facing, true, f));
                names.Add(WizardHit(facing, true, f));
            }
        }

        foreach (var pose in WizardPoses().Skip(3 * (WizardIdleFrames + WizardWalkFrames)))
        {
            names.Add(pose);
            names.Add(pose + "-hit");
        }

        names.Add(WizardMarker);
        foreach (var enemy in Enemies)
        {
            for (var f = 0; f < EnemyFrames; f++)
            {
                names.Add(Enemy(enemy, f));
            }

            names.Add(EnemyHit(enemy));
        }

        names.AddRange([Brazier, Statue]);
        for (var f = 0; f < BrazierFrames; f++)
        {
            names.Add(BrazierLit(f));
        }

        names.AddRange([Panel, PanelGold, BarWell, Cursor]);
        foreach (var look in ProjectileLooks)
        {
            for (var d = 0; d < ProjectileDirections; d++)
            {
                names.Add(Projectile(look, d));
            }
        }

        names.AddRange(Wands.BaseSpells.Names.Select(SpellIcon));
        names.AddRange([Reticle, Dummy, DummyHit]);
        names.Add(Pedestal);
        names.AddRange([Spit, SpawnSigil, HeartFull, HeartHalf, HeartEmpty]);
        return names;
    }
}
