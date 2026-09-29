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
    public const int EnemyFrames = 2;
    public const int BrazierFrames = 2;

    /// <summary>Frames of the Trapdoor, from shut to swung up open.</summary>
    public const int TrapdoorFrames = 4;

    /// <summary>Frames of the Hero facing each way: standing, then the four of its walk.</summary>
    public const int HeroFrames = 1 + WizardWalkFrames;

    /// <summary>The Hero from behind with its sword raised for the blow that fells the Wizard.</summary>
    public const string HeroStrike = "hero-strike";

    /// <summary>The Wizard struck down, lying on its back.</summary>
    public const string WizardFallen = "fallen-wizard";

    /// <summary>The Wizard still lying struck down, its eyes burning again as it wakes.</summary>
    public const string WizardWaking = "waking-wizard";

    /// <summary>The Hero from behind at the end of its blow, the sword swung down across it.</summary>
    public const string HeroSwing = "hero-swing";

    /// <summary>The Wizard's throne of black stone, horned, on the dais of the Hub.</summary>
    public const string Throne = "throne";

    /// <summary>Stages of the Wizard's hoard as the Hero takes it: whole, half gone, a scatter, and what the Hero left.</summary>
    public const int HoardStages = 4;

    /// <summary>A square pillar of dark stone standing over its block.</summary>
    public const string Pillar = "pillar";

    /// <summary>Stage <paramref name="stage"/> of the Wizard's hoard, from 0 whole to <see cref="HoardStages"/> - 1 looted.</summary>
    public static string Hoard(int stage) => string.Create(CultureInfo.InvariantCulture, $"hoard-{stage}");

    /// <summary>The Wizard kneeling, pushing up from the floor as it rises.</summary>
    public const string WizardKneeling = "kneeling-wizard";

    /// <summary>A hooded, horned guardian carved in dark stone on its plinth, flanking the throne.</summary>
    public const string HornedStatue = "horned-statue";

    /// <summary>The ritual seal set in the floor before the throne, lying flat.</summary>
    public const string Seal = "seal";

    /// <summary>A length of the crimson runner down the aisle, lying flat; lengths meet end to end.</summary>
    public const string Runner = "runner";

    /// <summary>A stained-glass window high in a north wall.</summary>
    public const string HallWindow = "hall-window";

    /// <summary>Flat on the ground: a splash of dried blood.</summary>
    public const string Blood = "blood";

    /// <summary>Projectile Sprites face one of eight directions, clockwise from east (y grows downward).</summary>
    public const int ProjectileDirections = 8;

    /// <summary>The ring on the ground under the Wizard that keeps it easy to find in a crowd.</summary>
    public const string WizardMarker = "marker-ring";

    /// <summary>The Wand floating by the Wizard is drawn pointing each of as many ways as a Projectile (<see cref="Direction"/>), its orb outward.</summary>
    public const int WandDirections = ProjectileDirections;

    public const string Brazier = "brazier";
    public const string Statue = "statue";

    /// <summary>The stone stand a Spell waits on to be found.</summary>
    public const string Pedestal = "pedestal";

    /// <summary>A Coin lies in <see cref="CoinFrames"/> frames: plain, then glinting.</summary>
    public const int CoinFrames = 2;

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

    public const string LightningLook = "lightning";

    public const string FireballLook = "fireball";

    public static IReadOnlyList<string> ProjectileLooks { get; } = [SparkLook, BurstLook, LightningLook, FireballLook];

    /// <summary>The Sprite names of the enemies, each drawn in <see cref="EnemyFrames"/> walk frames and a hit flash.</summary>
    public static IReadOnlyList<string> Enemies { get; } = ["chaser", "runner", "spitter", "brood-mother", "cinderling", "slag-brute", "ash-wraith", "cinder-colossus", "shardling", "frost-wisp", "rime-hurler", "rime-lich", "tomb-shroud", "dune-lurker", "sand-seer", "hollow-pharaoh", "spark-mite", "coil-sentry", "lodestone-brute", "tempest-engine", "puffball", "thornvine", "husk", "carrion-bloom"];

    /// <summary>The Bosses' Sprites.</summary>
    public static IReadOnlyList<string> Bosses { get; } = ["brood-mother", "cinder-colossus", "rime-lich", "hollow-pharaoh", "tempest-engine", "carrion-bloom"];

    /// <summary>
    /// The enemies also drawn rearing for an attack (<see cref="EnemyWindup"/>) and fallen (<see cref="EnemyDead"/>):
    /// the Bosses, and the Sunken Tombs' own, whose fallen frame is a heap of wrappings or a back showing above the sand.
    /// </summary>
    public static IReadOnlyList<string> Posed { get; } = [.. Bosses, "tomb-shroud", "dune-lurker", "sand-seer"];

    /// <summary>Frames of the flame of a wall torch and of a cluster of candles.</summary>
    public const int FlameFrames = 2;

    /// <summary>Frames of a Door's iron gate, from shut to its two leaves nearly slid into the walls.</summary>
    public const int GateFrames = 6;

    /// <summary>A cloth banner hanging on a Room's north wall.</summary>
    public const string Banner = "banner";

    public const string Urn = "urn";

    /// <summary>A stone coffin lying in a crypt, seen from above.</summary>
    public const string Coffin = "coffin";

    public const string Barrel = "barrel";

    /// <summary>Two crates stacked.</summary>
    public const string Crates = "crates";

    /// <summary>A spire of rock standing up from a cave's floor.</summary>
    public const string Stalagmite = "stalagmite";

    /// <summary>A cluster of pale mushrooms whose caps glow.</summary>
    public const string Mushrooms = "mushrooms";

    /// <summary>Reeds growing at the rim of a pool.</summary>
    public const string Reeds = "reeds";

    /// <summary>A clutch of cream eggs on a pad of silk, laid by the Brood Mother.</summary>
    public const string EggSac = "egg-sac";

    /// <summary>The Shop's Stall: a counter draped in crimson, as wide as its row of Wares.</summary>
    public const string Stall = "stall";

    /// <summary>The Shopkeeper trembles in <see cref="ShopkeeperFrames"/> frames.</summary>
    public const int ShopkeeperFrames = 2;

    /// <summary>Flat on the ground: a sheet of spider silk.</summary>
    public const string Web = "web";

    /// <summary>Flat on the ground: a skull and bones.</summary>
    public const string Bones = "bones";

    /// <summary>Flat on the ground: a crack running through the paving.</summary>
    public const string Crack = "crack";

    /// <summary>Flat on the ground: a worn rug.</summary>
    public const string Rug = "rug";

    /// <summary>Flat on the ground: loose pebbles.</summary>
    public const string Pebbles = "pebbles";

    /// <summary>A cobweb spun across a Room's top-left corner; the top-right one is it mirrored.</summary>
    public const string Cobweb = "cobweb";

    /// <summary>The red sigil that seals a locked Door.</summary>
    public const string DoorSeal = "door-seal";

    /// <summary>Frames of the sigils round the Stairwell, pulsing while its stairs lead down.</summary>
    public const int StairSigilFrames = 4;

    /// <summary>The Stairwell seen from above: its stone rim and its steps going down into the dark.</summary>
    public const string StairWell = "stair-well";

    /// <summary>The Stairwell's rim alone, laid while fire burns on its steps or Materials cover much of them.</summary>
    public const string StairRim = "stair-rim";

    /// <summary>The red ward sealing the Stairwell while the Boss of its Room lives.</summary>
    public const string StairWard = "stair-ward";

    /// <summary>A stone post at a top corner of the Stairwell, its crystal lit once the stairs lead down, and dark before.</summary>
    public const string StairPost = "stair-post";

    public const string StairPostDark = "stair-post-dark";

    /// <summary>Minimap marks: the exit stairs, a Spell waiting on a Pedestal, a Room still guarded, and the Wizard.</summary>
    public const string MapStairs = "map-stairs";

    public const string MapSpell = "map-spell";

    public const string MapFoe = "map-foe";

    /// <summary>The minimap's mark of the Shop.</summary>
    public const string MapShop = "map-shop";

    public const string MapWizard = "map-wizard";

    /// <summary>The gem at the head of the Wand's Mana bar.</summary>
    public const string ManaGem = "mana-gem";

    /// <summary>The icon of a Wand Upgrade: a Wand under a rising star.</summary>
    public const string WandUpgrade = "wand-upgrade";

    /// <summary>The Wand Editing Screen's carved staff: a length of it that repeats, its pommel and its head holding the orb.</summary>
    public const string Staff = "ui-staff";

    public const string StaffPommel = "ui-staff-pommel";

    public const string StaffHead = "ui-staff-head";

    /// <summary>The gold setting a place's gem sits in, and the ring of a Socket, both sunk dark when empty.</summary>
    public const string GemSetting = "ui-gem-setting";

    public const string SocketRing = "ui-socket";

    /// <summary>The cut gem of a Projectile in a place, and the cabochons of a Modifier and of a Payload's Projectile.</summary>
    public const string ProjectileGem = "ui-gem-projectile";

    public const string ModifierGem = "ui-gem-modifier";

    public const string PayloadGem = "ui-gem-payload";

    /// <summary>The gold chain that links a Socket holding a Modifier to its place, down and across.</summary>
    public const string Chain = "ui-chain";

    public const string ChainAcross = "ui-chain-across";

    /// <summary>The drop well: a void ringed in red sigils.</summary>
    public const string DropWell = "ui-drop-well";

    /// <summary>Every Sprite name, each once, in a fixed order.</summary>
    public static IReadOnlyList<string> All { get; } = BuildAll();

    /// <summary>A frame of the Wizard.</summary>
    public static string Wizard(WizardFacing facing, bool walking, int frame) =>
        string.Create(CultureInfo.InvariantCulture, $"wizard-{Kebab(facing.ToString())}-{(walking ? "walk" : "idle")}{frame}");

    /// <summary>
    /// Every pose of the Wizard in the order the play scenes index them: each facing's idle then walk
    /// frames.
    /// </summary>
    public static IEnumerable<string> WizardPoses() =>
        Enum.GetValues<WizardFacing>().SelectMany(facing =>
            Enumerable.Range(0, WizardIdleFrames).Select(f => Wizard(facing, false, f))
                .Concat(Enumerable.Range(0, WizardWalkFrames).Select(f => Wizard(facing, true, f))));

    /// <summary>Frame <paramref name="frame"/> of a bronze bowl of fire on a stone pedestal.</summary>
    public static string FireBowl(int frame) => string.Create(CultureInfo.InvariantCulture, $"fire-bowl-{frame}");

    /// <summary>Frame <paramref name="frame"/> of an iron candelabra of three candles.</summary>
    public static string Candelabra(int frame) => string.Create(CultureInfo.InvariantCulture, $"candelabra-{frame}");

    /// <summary>Frame <paramref name="frame"/> of the Hero facing <paramref name="facing"/>: 0 standing, 1 to 4 its walk.</summary>
    public static string Hero(WizardFacing facing, int frame) =>
        string.Create(CultureInfo.InvariantCulture, $"hero-{Kebab(facing.ToString())}-{frame}");

    /// <summary>Frame <paramref name="frame"/> of the Trapdoor in the floor of the Wizard's throne hall; frame 0 is shut.</summary>
    public static string Trapdoor(int frame) => string.Create(CultureInfo.InvariantCulture, $"trapdoor-{frame}");

    /// <summary>The pale flash of a Wizard frame, with its silhouette, shown for a moment after the Wizard is hurt.</summary>
    public static string WizardHit(WizardFacing facing, bool walking, int frame) => Wizard(facing, walking, frame) + "-hit";

    /// <summary>The Wand floating by the Wizard, pointing in <paramref name="direction"/> (<see cref="Direction"/>), pivoted on its orb.</summary>
    public static string Wand(int direction) => string.Create(CultureInfo.InvariantCulture, $"wand-{direction}");

    /// <summary>Walk frame <paramref name="frame"/> of the enemy Sprite <paramref name="sprite"/>, one of <see cref="Enemies"/>.</summary>
    public static string Enemy(string sprite, int frame) => string.Create(CultureInfo.InvariantCulture, $"{sprite}-{frame}");

    /// <summary>The white flash of an enemy Sprite, shown on the tick it is hit.</summary>
    public static string EnemyHit(string sprite) => sprite + "-hit";

    /// <summary>A Boss's Sprite <paramref name="sprite"/> rearing through an attack's Telegraph.</summary>
    public static string EnemyWindup(string sprite) => sprite + "-windup";

    /// <summary>A Boss's Sprite <paramref name="sprite"/> fallen as it is slain.</summary>
    public static string EnemyDead(string sprite) => sprite + "-dead";

    /// <summary>Projectile <paramref name="look"/> facing <paramref name="direction"/>, one of <see cref="ProjectileDirections"/> (see <see cref="Direction"/>).</summary>
    public static string Projectile(string look, int direction) => string.Create(CultureInfo.InvariantCulture, $"{look}-{direction}");

    /// <summary>The interface icon of the Spell named <paramref name="spell"/>.</summary>
    public static string SpellIcon(string spell) => "spell-" + spell;

    public static string BrazierLit(int frame) => string.Create(CultureInfo.InvariantCulture, $"brazier-lit-{frame}");

    /// <summary>Frame <paramref name="frame"/> of the Shopkeeper cowering behind the Stall, hands over its head.</summary>
    public static string Shopkeeper(int frame) => string.Create(CultureInfo.InvariantCulture, $"shopkeeper-{frame}");

    /// <summary>A Coin of Gold on the ground, and in the interface beside the Wizard's Gold.</summary>
    public static string Coin(int frame) => string.Create(CultureInfo.InvariantCulture, $"coin-{frame}");

    /// <summary>Frame <paramref name="frame"/> of a torch burning in its bracket on a Room's north wall.</summary>
    public static string Torch(int frame) => string.Create(CultureInfo.InvariantCulture, $"torch-{frame}");

    /// <summary>Frame <paramref name="frame"/> of a cluster of candles burning on the floor.</summary>
    public static string Candles(int frame) => string.Create(CultureInfo.InvariantCulture, $"candles-{frame}");

    /// <summary>Frame <paramref name="frame"/> of the sigils round the Stairwell, laid over it.</summary>
    public static string StairSigils(int frame) => string.Create(CultureInfo.InvariantCulture, $"stair-sigils-{frame}");

    /// <summary>Frame <paramref name="frame"/> of a Door's iron gate seen from above, across a doorway in a north or south wall; frame 0 is shut.</summary>
    public static string DoorAcross(int frame) => string.Create(CultureInfo.InvariantCulture, $"door-across-{frame}");

    /// <summary>Frame <paramref name="frame"/> of a Door's iron gate seen from above, along a doorway in an east or west wall; frame 0 is shut.</summary>
    public static string DoorAlong(int frame) => string.Create(CultureInfo.InvariantCulture, $"door-along-{frame}");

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

        names.Add(WizardMarker);
        for (var d = 0; d < WandDirections; d++)
        {
            names.Add(Wand(d));
        }

        foreach (var enemy in Enemies)
        {
            for (var f = 0; f < EnemyFrames; f++)
            {
                names.Add(Enemy(enemy, f));
            }

            names.Add(EnemyHit(enemy));
            if (Posed.Contains(enemy))
            {
                names.AddRange([EnemyWindup(enemy), EnemyDead(enemy)]);
            }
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
        names.Add(WandUpgrade);
        names.AddRange([Reticle, Dummy, DummyHit]);
        names.Add(Pedestal);
        for (var f = 0; f < CoinFrames; f++)
        {
            names.Add(Coin(f));
        }

        names.AddRange([Spit, SpawnSigil, HeartFull, HeartHalf, HeartEmpty]);
        for (var f = 0; f < FlameFrames; f++)
        {
            names.Add(Torch(f));
            names.Add(Candles(f));
        }

        names.AddRange([Banner, Urn, Coffin, Barrel, Crates, Stalagmite, Mushrooms, Reeds, EggSac, Stall, Bones, Crack, Rug, Pebbles, Web, Cobweb]);
        for (var f = 0; f < ShopkeeperFrames; f++)
        {
            names.Add(Shopkeeper(f));
        }

        for (var f = 0; f < GateFrames; f++)
        {
            names.Add(DoorAcross(f));
            names.Add(DoorAlong(f));
        }

        names.Add(DoorSeal);
        names.AddRange([WizardFallen, WizardWaking, WizardKneeling, HeroStrike, HeroSwing, Throne, HornedStatue, Seal, Runner, HallWindow, Blood, Pillar]);
        for (var stage = 0; stage < HoardStages; stage++)
        {
            names.Add(Hoard(stage));
        }

        for (var f = 0; f < FlameFrames; f++)
        {
            names.Add(FireBowl(f));
            names.Add(Candelabra(f));
        }

        foreach (var facing in Enum.GetValues<WizardFacing>())
        {
            for (var f = 0; f < HeroFrames; f++)
            {
                names.Add(Hero(facing, f));
            }
        }

        for (var f = 0; f < TrapdoorFrames; f++)
        {
            names.Add(Trapdoor(f));
        }

        names.AddRange([StairWell, StairRim, StairWard, StairPost, StairPostDark]);
        for (var f = 0; f < StairSigilFrames; f++)
        {
            names.Add(StairSigils(f));
        }

        names.AddRange([MapStairs, MapSpell, MapFoe, MapWizard, MapShop, ManaGem]);
        names.AddRange([Staff, StaffPommel, StaffHead, GemSetting, SocketRing, ProjectileGem, ModifierGem, PayloadGem, Chain, ChainAcross, DropWell]);
        return names;
    }
}
