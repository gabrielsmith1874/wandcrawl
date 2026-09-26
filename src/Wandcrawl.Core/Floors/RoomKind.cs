using Wandcrawl.Core.Mods;

namespace Wandcrawl.Core.Floors;

/// <summary>A Room kind in <see cref="Content.RoomKinds"/>.</summary>
public readonly record struct RoomKindId(int Index) : IHandle<RoomKindId>
{
    public static RoomKindId At(int index) => new(index);
}

/// <summary>
/// One kind of Room: the code that builds a Room of it from its <see cref="RoomShape"/>. A
/// <see cref="Quiet"/> kind holds no hazard, so a Floor may start and end in it.
/// </summary>
public sealed record RoomKind(NamespacedId Id, Func<RoomShape, RoomScript> Build) : IDefinition
{
    public bool Quiet { get; init; }

    /// <summary>The base game's Room kinds.</summary>
    internal static void Register(ModBuilder builder)
    {
        var kinds = builder.Content.RoomKinds;
        kinds.Register(new RoomKind(NamespacedId.Of("hall"), s => new HallScript(s)) { Quiet = true });
        kinds.Register(new RoomKind(NamespacedId.Of("flooded"), s => new FloodedRoomScript(s)));
        kinds.Register(new RoomKind(NamespacedId.Of("oil-store"), s => new OilStoreScript(s)));
        kinds.Register(new RoomKind(NamespacedId.Of("pillared-crypt"), s => new PillaredCryptScript(s)) { Quiet = true });
        kinds.Register(new RoomKind(NamespacedId.Of("cave"), s => new CaveScript(s)));
    }
}
