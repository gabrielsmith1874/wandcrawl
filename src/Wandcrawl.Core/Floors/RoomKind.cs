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
/// <see cref="Mood"/> is the ambient light the view settles into inside it.
/// </summary>
public sealed record RoomKind(NamespacedId Id, Func<RoomShape, RoomScript> Build) : IDefinition
{
    /// <summary>The Brood Mother's arena, never rolled: a Floor builds it only as the Boss Room of a Boss that names it.</summary>
    public const string BroodNest = "brood-nest";

    /// <summary>The ambient light of the dungeon between Rooms, and of a Room kind that names no mood of its own: a deep cool dark, so every flame reads as a pool of light.</summary>
    public static AmbientLight Dungeon { get; } = AmbientLight.Even(new(96, 98, 132), new(196, 192, 220));

    public bool Quiet { get; init; }

    /// <summary>How loud water drips in a Room of this kind, 0 to 100: its Ambience.</summary>
    public int Drips { get; init; }

    /// <summary>The ambient light inside a Room of this kind; presentation only.</summary>
    public AmbientLight Mood { get; init; } = Dungeon;

    /// <summary>The base game's Room kinds.</summary>
    internal static void Register(ModBuilder builder)
    {
        var kinds = builder.Content.RoomKinds;
        // Moods: the nest a sickly violet, the hall a little warmer than the dungeon, the flooded room sea-green, the oil store a dim amber, the crypt a cold violet, the cave a dark teal.
        kinds.Register(new RoomKind(NamespacedId.Of("hall"), s => new HallScript(s)) { Quiet = true, Mood = AmbientLight.Even(new(108, 100, 124), new(204, 194, 214)), Drips = 20 });
        kinds.Register(new RoomKind(NamespacedId.Of("flooded"), s => new FloodedRoomScript(s)) { Mood = AmbientLight.Even(new(80, 106, 126), new(184, 206, 220)), Drips = 90 });
        kinds.Register(new RoomKind(NamespacedId.Of("oil-store"), s => new OilStoreScript(s)) { Mood = AmbientLight.Even(new(112, 92, 82), new(210, 190, 180)), Drips = 10 });
        kinds.Register(new RoomKind(NamespacedId.Of("pillared-crypt"), s => new PillaredCryptScript(s)) { Quiet = true, Mood = AmbientLight.Even(new(86, 82, 136), new(188, 182, 224)), Drips = 40 });
        kinds.Register(new RoomKind(NamespacedId.Of("cave"), s => new CaveScript(s)) { Mood = AmbientLight.Even(new(70, 98, 104), new(176, 202, 206)), Drips = 70 });
        kinds.Register(new RoomKind(NamespacedId.Of(BroodNest), s => new BroodNestScript(s)) { Mood = AmbientLight.Even(new(88, 78, 112), new(190, 188, 206)), Drips = 30 });
        kinds.Exclude(NamespacedId.Of(BroodNest));
    }
}
