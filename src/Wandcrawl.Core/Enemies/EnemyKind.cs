using Wandcrawl.Core.Audio;
using Wandcrawl.Core.Entities;
using Wandcrawl.Core.Floors;
using Wandcrawl.Core.Materials;
using Wandcrawl.Core.Mods;
using Wandcrawl.Core.Raster;

namespace Wandcrawl.Core.Enemies;

/// <summary>An Enemy Kind in <see cref="Content.Enemies"/>.</summary>
public readonly record struct EnemyKindId(int Index) : IHandle<EnemyKindId>
{
    public static EnemyKindId At(int index) => new(index);
}

/// <summary>
/// One Enemy Kind: how it fights (its <see cref="EnemyBrain"/>), its Health, its walking
/// <see cref="Speed"/> in sub-Cells per tick, its body's <see cref="Radius"/> in Cells, the Health the
/// Wizard loses touching it, its Sprite, its sounds, and how often an encounter picks it (<see cref="Weight"/>,
/// at most <see cref="MostPerRoom"/> in one Room) on its <see cref="Floor"/>. A Boss (<see cref="BossOf"/>)
/// is excluded from random pools, so never rolled into an Encounter; it guards the exit Room of its Floor
/// alone. Slain, it drops its <see cref="Gold"/>. Values are working values; balance is the owner's QA.
/// </summary>
public sealed record EnemyKind(NamespacedId Id, EnemyBrain Brain) : IDefinition
{
    public const string Chaser = "chaser";
    public const string Runner = "runner";
    public const string Spitter = "spitter";
    public const string BroodMother = "brood-mother";
    public const string Cinderling = "cinderling";
    public const string SlagBrute = "slag-brute";
    public const string AshWraith = "ash-wraith";
    public const string CinderColossus = "cinder-colossus";
    public const string Shardling = "shardling";
    public const string FrostWisp = "frost-wisp";
    public const string RimeHurler = "rime-hurler";
    public const string RimeLich = "rime-lich";
    public const string DuneLurker = "dune-lurker";
    public const string TombShroud = "tomb-shroud";
    public const string SandSeer = "sand-seer";
    public const string HollowPharaoh = "hollow-pharaoh";
    public const string SparkMite = "spark-mite";
    public const string CoilSentry = "coil-sentry";
    public const string LodestoneBrute = "lodestone-brute";
    public const string TempestEngine = "tempest-engine";
    public const string Puffball = "puffball";
    public const string Thornvine = "thornvine";
    public const string Husk = "husk";
    public const string CarrionBloom = "carrion-bloom";

    public int Health { get; init; } = 10;

    public int Speed { get; init; } = Position.SubCells / 2;

    public int Radius { get; init; } = 4;

    public int ContactDamage { get; init; } = 1;

    /// <summary>How much of a Projectile's Knockback it takes, in percent.</summary>
    public int KnockPercent { get; init; } = 100;

    /// <summary>The Sprite name it is drawn with, one of <see cref="Rendering.SpriteNames.Enemies"/>.</summary>
    public string Sprite { get; init; } = "";

    /// <summary>The name shown over a Boss's Health bar.</summary>
    public string Name { get; init; } = "";

    /// <summary>The line under a Boss's name in its Boss Intro.</summary>
    public string Epithet { get; init; } = "";

    /// <summary>Ticks it rises behind its spawn Telegraph before it moves; a Boss's Boss Intro plays over them.</summary>
    public int RiseTicks
    {
        get;
        init => field = value >= 1 ? value : throw new ArgumentOutOfRangeException(nameof(RiseTicks), value, "An enemy rises for at least one tick.");
    } = EncounterSystem.SpawnTicks;

    /// <summary>How it shows as it rises behind its spawn Telegraph. Presentation only.</summary>
    public Arrival Arrival { get; init; }

    /// <summary>The color of its Telegraphs: the glow as it winds up and the line it will strike along.</summary>
    public Rgba32 Telegraph { get; init; } = new(230, 70, 60);

    /// <summary>The sound of it firing its Shots.</summary>
    public SoundCue FireCue { get; init; } = SoundCue.Spit;

    /// <summary>The sound of its Telegraph starting, if it has one.</summary>
    public SoundCue? WindupCue { get; init; }

    /// <summary>The sound of it being slain.</summary>
    public SoundCue SlainCue { get; init; } = SoundCue.Slain;

    public int Weight { get; init; } = 1;

    /// <summary>The Gold it drops when slain, unless it is an add a Boss summoned.</summary>
    public int Gold { get; init; } = 2;

    /// <summary>The Floor whose Encounters roll it.</summary>
    public int Floor { get; init; } = 1;

    /// <summary>Whether it is always Burning, unhurt by it, and sets alight what burns under it; water puts it out only while it stands in it.</summary>
    public bool Aflame { get; init; }

    public int MostPerRoom { get; init; } = int.MaxValue;

    /// <summary>Cells of spore gas it leaves where it is slain; 0 for none.</summary>
    public int Spores { get; init; }

    /// <summary>Ticks it takes to heal 1 Health while it stands on moss or grass and is not Burning; 0 for never.</summary>
    public int Regrowth { get; init; }

    /// <summary>What crawls out of it when it is slain while not Burning, rising behind the spawn Telegraph where it fell; null for nothing.</summary>
    public Summoning? SplitsInto { get; init; }

    /// <summary>Whether it is tied to the Boss of its Room, which heals by <see cref="TetherHeal"/> for each of them alive.</summary>
    public bool Tethered { get; init; }

    /// <summary>Health a Boss heals every <see cref="HealthSystem.TetherEvery"/> ticks for each <see cref="Tethered"/> enemy alive in its Room.</summary>
    public int TetherHeal { get; init; }

    /// <summary>The Floor whose exit Room it guards as that Floor's Boss; null for an enemy of the Encounters.</summary>
    public int? BossOf { get; init; }

    public bool IsBoss => BossOf is not null;

    /// <summary>Where in its Room a Boss rises, in Cells from the middle: as near there as the Wizard leaves room for.</summary>
    public (int X, int Y) RisesAt { get; init; }

    /// <summary>The Room kind a Boss's Room is built as, in place of a quiet kind; null keeps the Floor's roll.</summary>
    public NamespacedId? Arena { get; init; }

    /// <summary>The base game's Enemy Kinds.</summary>
    internal static void Register(ModBuilder builder)
    {
        var kinds = builder.Content.Enemies;
        const int Sub = Position.SubCells;
        kinds.Register(new EnemyKind(builder.Id(Chaser), new ChaseBrain()) { Health = 18, Speed = Sub * 2 / 5, Sprite = Chaser, Weight = 5 });
        kinds.Register(new EnemyKind(builder.Id(Runner), new DashBrain()) { Health = 12, Speed = Sub / 2, Sprite = Runner, Weight = 3, MostPerRoom = 2 });
        kinds.Register(new EnemyKind(builder.Id(Spitter), new KeepBrain()) { Health = 14, Speed = Sub * 3 / 10, Sprite = Spitter, Weight = 3, MostPerRoom = 2, Gold = 3, Telegraph = new(170, 220, 80) });
        kinds.Register(new EnemyKind(builder.Id(BroodMother), new BroodBrain([builder.Id(Chaser), builder.Id(Runner)]))
        {
            Health = 600,
            Speed = Sub / 4,
            Radius = 11,
            KnockPercent = 10,
            Sprite = BroodMother,
            Name = "THE BROOD MOTHER",
            Epithet = "MATRON OF THE DEEP NEST",
            RiseTicks = 210,
            Arrival = Arrival.Descend,
            Telegraph = new(190, 110, 255),
            FireCue = SoundCue.BossRing,
            WindupCue = SoundCue.BossRoar,
            SlainCue = SoundCue.BossSlain,
            Gold = 25,
            BossOf = 1,
            Arena = builder.Id(RoomKind.BroodNest),
        });
        kinds.Exclude(builder.Id(BroodMother));

        // The Ember Depths, Floor 2.
        kinds.Register(new EnemyKind(builder.Id(Cinderling), new WeaveBrain()) { Health = 10, Speed = Sub * 11 / 20, Radius = 3, Sprite = Cinderling, Weight = 5, Floor = 2, Aflame = true, Telegraph = new(255, 150, 50) });
        kinds.Register(new EnemyKind(builder.Id(SlagBrute), new LobBrain()) { Health = 34, Speed = Sub / 4, Radius = 6, KnockPercent = 40, Sprite = SlagBrute, Weight = 3, MostPerRoom = 2, Gold = 4, Floor = 2, Telegraph = new(255, 110, 40) });
        kinds.Register(new EnemyKind(builder.Id(AshWraith), new PulseBrain()) { Health = 16, Speed = Sub * 7 / 20, Sprite = AshWraith, Weight = 3, MostPerRoom = 2, Gold = 3, Floor = 2, Telegraph = new(255, 200, 120) });

        // Floor 2's Boss.
        kinds.Register(new EnemyKind(builder.Id(CinderColossus), new ColossusBrain())
        {
            Health = 750,
            Speed = Sub * 3 / 10,
            Radius = 10,
            KnockPercent = 5,
            Sprite = CinderColossus,
            Name = "THE CINDER COLOSSUS",
            Epithet = "WARDEN OF THE CRUCIBLE",
            RiseTicks = 210,
            Arrival = Arrival.Emerge,
            Telegraph = new(255, 140, 40),
            FireCue = SoundCue.BossRing,
            WindupCue = SoundCue.ColossusRoar,
            SlainCue = SoundCue.BossSlain,
            Gold = 30,
            Floor = 2,
            BossOf = 2,
            Arena = builder.Id(RoomKind.Crucible),
        });
        kinds.Exclude(builder.Id(CinderColossus));

        // The Rime Hollows, Floor 3.
        kinds.Register(new EnemyKind(builder.Id(Shardling), new GlideBrain()) { Health = 10, Speed = Sub * 3 / 2, Radius = 3, Sprite = Shardling, Weight = 5, Floor = 3, Telegraph = new(150, 220, 255) });
        kinds.Register(new EnemyKind(builder.Id(FrostWisp), new OrbitBrain()) { Health = 14, Speed = Sub * 3 / 5, Sprite = FrostWisp, Weight = 3, MostPerRoom = 2, Floor = 3, Telegraph = new(180, 240, 255) });
        kinds.Register(new EnemyKind(builder.Id(RimeHurler), new LobBrain { Material = MaterialId.Ice, Count = 3, Spread = 36, Windup = 44, Amount = 50 }) { Health = 30, Speed = Sub / 4, Radius = 6, KnockPercent = 40, Sprite = RimeHurler, Weight = 3, MostPerRoom = 2, Floor = 3, Telegraph = new(120, 200, 255) });

        // Floor 3's Boss.
        kinds.Register(new EnemyKind(builder.Id(RimeLich), new LichBrain([builder.Id(Shardling), builder.Id(FrostWisp)]))
        {
            Health = 700,
            Speed = Sub * 3 / 10,
            Radius = 9,
            KnockPercent = 10,
            Sprite = RimeLich,
            Name = "THE RIME LICH",
            Epithet = "KEEPER OF THE STILL DEEP",
            RiseTicks = 210,
            Arrival = Arrival.Gather,
            Telegraph = new(140, 220, 255),
            FireCue = SoundCue.BossRing,
            WindupCue = SoundCue.LichWail,
            SlainCue = SoundCue.BossSlain,
            Floor = 3,
            BossOf = 3,
            Arena = builder.Id(RoomKind.RimeSanctum),
        });
        kinds.Exclude(builder.Id(RimeLich));

        // The Sunken Tombs, Floor 4.
        kinds.Register(new EnemyKind(builder.Id(TombShroud), new ShroudBrain()) { Health = 20, Speed = Sub * 7 / 20, Radius = 5, Sprite = TombShroud, Weight = 5, Floor = 4, Telegraph = new(230, 200, 140) });
        kinds.Register(new EnemyKind(builder.Id(DuneLurker), new BurrowBrain()) { Health = 14, Speed = Sub * 3 / 10, Sprite = DuneLurker, Weight = 3, MostPerRoom = 2, Floor = 4, Telegraph = new(240, 170, 80) });
        kinds.Register(new EnemyKind(builder.Id(SandSeer), new SeerBrain()) { Health = 16, Speed = Sub * 7 / 20, Sprite = SandSeer, Weight = 3, MostPerRoom = 2, Floor = 4, Telegraph = new(255, 220, 110) });

        // Floor 4's Boss.
        kinds.Register(new EnemyKind(builder.Id(HollowPharaoh), new PharaohBrain([builder.Id(TombShroud), builder.Id(TombShroud)]))
        {
            Health = 420,
            Speed = Sub / 4,
            Radius = 9,
            KnockPercent = 10,
            Sprite = HollowPharaoh,
            Name = "THE HOLLOW PHARAOH",
            Epithet = "LORD OF THE SUNKEN SANDS",
            RiseTicks = 210,
            Arrival = Arrival.Unearth,
            Telegraph = new(255, 200, 90),
            FireCue = SoundCue.BossRing,
            WindupCue = SoundCue.PharaohDirge,
            SlainCue = SoundCue.BossSlain,
            Floor = 4,
            BossOf = 4,
            Arena = builder.Id(RoomKind.PharaohsVault),
        });
        kinds.Exclude(builder.Id(HollowPharaoh));

        // The Storm Foundry, Floor 5.
        kinds.Register(new EnemyKind(builder.Id(SparkMite), new HopBrain()) { Health = 10, Speed = Sub / 2, Radius = 3, Sprite = SparkMite, Weight = 5, Floor = 5, Telegraph = new(150, 190, 255) });
        kinds.Register(new EnemyKind(builder.Id(CoilSentry), new SweepBrain()) { Health = 24, Speed = Sub / 5, Radius = 5, KnockPercent = 30, Sprite = CoilSentry, Weight = 3, MostPerRoom = 2, Gold = 3, Floor = 5, Telegraph = new(120, 160, 255) });
        kinds.Register(new EnemyKind(builder.Id(LodestoneBrute), new PullBrain()) { Health = 32, Speed = Sub / 4, Radius = 6, KnockPercent = 20, Sprite = LodestoneBrute, Weight = 3, MostPerRoom = 2, Gold = 4, Floor = 5, Telegraph = new(100, 140, 255) });

        // Floor 5's Boss.
        kinds.Register(new EnemyKind(builder.Id(TempestEngine), new EngineBrain([builder.Id(SparkMite), builder.Id(CoilSentry)]))
        {
            Health = 450,
            Speed = Sub * 3 / 10,
            Radius = 10,
            KnockPercent = 5,
            Sprite = TempestEngine,
            Name = "THE TEMPEST ENGINE",
            Epithet = "HEART OF THE STORM FOUNDRY",
            RiseTicks = 210,
            Arrival = Arrival.Strike,
            Telegraph = new(130, 170, 255),
            FireCue = SoundCue.BossRing,
            WindupCue = SoundCue.EngineWhine,
            Gold = 35,
            SlainCue = SoundCue.BossSlain,
            Floor = 5,
            BossOf = 5,
            Arena = builder.Id(RoomKind.DynamoHall),
        });
        kinds.Exclude(builder.Id(TempestEngine));

        // The Blight Gardens, Floor 6.
        kinds.Register(new EnemyKind(builder.Id(Puffball), new BurstBrain()) { Health = 10, Speed = Sub / 2, Radius = 3, Sprite = Puffball, Weight = 5, Floor = 6, Spores = 30, Telegraph = new(190, 220, 90) });
        kinds.Register(new EnemyKind(builder.Id(Thornvine), new RootBrain()) { Health = 22, Speed = Sub / 4, Radius = 5, KnockPercent = 0, Sprite = Thornvine, Weight = 3, MostPerRoom = 2, Floor = 6, Regrowth = 20, Tethered = true, Telegraph = new(120, 200, 80) });
        kinds.Register(new EnemyKind(builder.Id(Husk), new DashBrain { Near = 30, Far = 60, Windup = 44, DashSpeed = Sub * 7 / 4, DashTicks = 24, RestTicks = 60, Between = (60, 120) })
        {
            Health = 26,
            Speed = Sub * 3 / 10,
            Radius = 5,
            Sprite = Husk,
            Weight = 3,
            MostPerRoom = 2,
            Floor = 6,
            SplitsInto = new Summoning([builder.Id(Puffball), builder.Id(Puffball)], EncounterSystem.MostEnemies),
            Telegraph = new(220, 210, 180),
        });

        // Floor 6's Boss, rooted where it rises.
        kinds.Register(new EnemyKind(builder.Id(CarrionBloom), new BloomBrain([builder.Id(Thornvine), builder.Id(Puffball), builder.Id(Puffball)]))
        {
            Health = 360,
            Speed = 0,
            Radius = 16,
            KnockPercent = 0,
            Sprite = CarrionBloom,
            Name = "THE CARRION BLOOM",
            Epithet = "HEART OF THE ROT",
            RiseTicks = 210,
            Arrival = Arrival.Sprout,
            Telegraph = new(180, 230, 90),
            FireCue = SoundCue.BossRing,
            WindupCue = SoundCue.BossRoar,
            SlainCue = SoundCue.BossSlain,
            Floor = 6,
            BossOf = 6,
            TetherHeal = 2,
            RisesAt = (0, -72),
            Arena = builder.Id(RoomKind.BlightGarden),
        });
        kinds.Exclude(builder.Id(CarrionBloom));
    }
}

/// <summary>How an enemy shows as it rises behind its spawn Telegraph: up out of its sigils, dropping from the ceiling on a thread of silk, bursting up through the floor, gathering out of frost, unearthed as the sand drains away from it, struck down by lightning, or sprouting up through the floor in a cloud of spores.</summary>
public enum Arrival : byte
{
    Rise,
    Descend,
    Emerge,
    Gather,
    Unearth,
    Strike,
    Sprout,
}
