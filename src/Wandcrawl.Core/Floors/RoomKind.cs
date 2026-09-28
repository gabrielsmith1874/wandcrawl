using Wandcrawl.Core.Mods;
using Wandcrawl.Core.Rendering;

namespace Wandcrawl.Core.Floors;

/// <summary>A Room kind in <see cref="Content.RoomKinds"/>.</summary>
public readonly record struct RoomKindId(int Index) : IHandle<RoomKindId>
{
    public static RoomKindId At(int index) => new(index);
}

/// <summary>
/// One kind of Room: the code that builds a Room of it from its <see cref="RoomShape"/>. A
/// <see cref="Quiet"/> kind holds no hazard, so a Floor may start and end in it. Its
/// <see cref="Mood"/> is the ambient light the view settles into inside it. A kind with an
/// <see cref="Inside"/> is built to that size, such as a <see cref="RoomMap"/>. A Floor rolls only
/// the kinds of its own <see cref="Floor"/>; a kind excluded from random pools, such as an Arena or the
/// Shop, is built only where a Floor asks for it, and its Floor means nothing.
/// </summary>
public sealed record RoomKind(NamespacedId Id, Func<RoomShape, RoomScript> Build) : IDefinition
{
    /// <summary>The Brood Mother's arena, never rolled: a Floor builds it only as the Boss Room of a Boss that names it.</summary>
    public const string BroodNest = "brood-nest";

    /// <summary>The Cinder Colossus's arena, never rolled, as the Brood Nest.</summary>
    public const string Crucible = "crucible";

    /// <summary>The Rime Lich's arena, never rolled, as the Brood Nest.</summary>
    public const string RimeSanctum = "rime-sanctum";

    /// <summary>The Shop, never rolled: every Floor builds one Room of it, in place of a kind it rolled.</summary>
    public const string Shop = "shop";

    /// <summary>The Hollow Pharaoh's arena, never rolled, as the Brood Nest.</summary>
    public const string PharaohsVault = "pharaohs-vault";
    /// <summary>The Carrion Bloom's arena, never rolled, as the Brood Nest.</summary>
    public const string BlightGarden = "blight-garden";

    /// <summary>The Tempest Engine's arena, never rolled, as the Brood Nest.</summary>
    public const string DynamoHall = "dynamo-hall";

    /// <summary>The ambient light of the dungeon between Rooms, and of a Room kind that names no mood of its own: a deep cool dark, so every flame reads as a pool of light.</summary>
    public static AmbientLight Dungeon { get; } = AmbientLight.Even(new(96, 98, 132), new(196, 192, 220));

    public bool Quiet { get; init; }

    /// <summary>The kind's name as the maps show it, such as FROST HALL; by default its id, spaced and upper case.</summary>
    public string Name { get; init; } = Id.Name.Replace('-', ' ').ToUpperInvariant();

    /// <summary>The Floor a Room of this kind is rolled on.</summary>
    public int Floor { get; init; } = 1;

    /// <summary>How loud water drips in a Room of this kind, 0 to 100: its Ambience.</summary>
    public int Drips { get; init; }

    /// <summary>The ambient light inside a Room of this kind; presentation only.</summary>
    public AmbientLight Mood { get; init; } = Dungeon;

    /// <summary>The size of the Inside every Room of this kind is built to, in the middle of its bay; null for a size the Floor rolls.</summary>
    public (int Width, int Height)? Inside { get; init; }

    /// <summary>The base game's Room kinds: its Room Maps, then the Brood Nest, the Crucible, the Rime Sanctum, the Pharaoh's Vault, the Shop, the Dynamo Hall and the Blight Garden.</summary>
    internal static void Register(ModBuilder builder)
    {
        var kinds = builder.Content.RoomKinds;
        foreach (var map in RoomMaps.All())
        {
            kinds.Register(new RoomKind(NamespacedId.Of(map.Name), s => new MappedRoomScript(s, map)) { Quiet = map.Quiet, Mood = map.Mood, Drips = map.Drips, Inside = map.Size, Floor = map.Floor });
        }

        // The nest a sickly violet.
        kinds.Register(new RoomKind(NamespacedId.Of(BroodNest), s => new BroodNestScript(s)) { Mood = AmbientLight.Even(new(88, 78, 112), new(190, 188, 206)), Drips = 30 });
        kinds.Exclude(NamespacedId.Of(BroodNest));

        // The Crucible a dim ember red.
        kinds.Register(new RoomKind(NamespacedId.Of(Crucible), s => new CrucibleScript(s)) { Floor = 2, Mood = AmbientLight.Even(new(112, 80, 70), new(206, 190, 180)), Drips = 5 });
        kinds.Exclude(NamespacedId.Of(Crucible));

        // The Rime Sanctum a cold still blue.
        kinds.Register(new RoomKind(NamespacedId.Of(RimeSanctum), s => new RimeSanctumScript(s)) { Floor = 3, Mood = AmbientLight.Even(new(76, 92, 132), new(188, 204, 232)), Drips = 20 });
        kinds.Exclude(NamespacedId.Of(RimeSanctum));

        // The Pharaoh's Vault a deep lamplit gold.
        kinds.Register(new RoomKind(NamespacedId.Of(PharaohsVault), s => new PharaohsVaultScript(s)) { Floor = 4, Name = "PHARAOH'S VAULT", Mood = AmbientLight.Even(new(120, 96, 70), new(214, 198, 168)) });
        kinds.Exclude(NamespacedId.Of(PharaohsVault));

        // The Shop a warm lamplit gold, quiet, so it holds no hazard.
        kinds.Register(new RoomKind(NamespacedId.Of(Shop), s => new ShopScript(s)) { Quiet = true, Inside = ShopScript.Size, Mood = AmbientLight.Even(new(128, 108, 84), new(226, 208, 178)) });
        kinds.Exclude(NamespacedId.Of(Shop));

        // The Dynamo Hall a dim electric blue.
        kinds.Register(new RoomKind(NamespacedId.Of(DynamoHall), s => new DynamoHallScript(s)) { Floor = 5, Mood = AmbientLight.Even(new(80, 86, 132), new(192, 198, 236)), Drips = 10 });
        kinds.Exclude(NamespacedId.Of(DynamoHall));

        // The Blight Garden a sick green.
        kinds.Register(new RoomKind(NamespacedId.Of(BlightGarden), s => new BlightGardenScript(s)) { Floor = 6, Mood = AmbientLight.Even(new(70, 92, 64), new(196, 214, 170)), Drips = 25 });
        kinds.Exclude(NamespacedId.Of(BlightGarden));
    }
}
