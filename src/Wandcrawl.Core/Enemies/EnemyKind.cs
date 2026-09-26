using Wandcrawl.Core.Entities;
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
/// Wizard loses touching it, its Sprite, and how often an encounter picks it (<see cref="Weight"/>, at
/// most <see cref="MostPerRoom"/> in one Room). Values are working values; balance is the owner's QA.
/// </summary>
public sealed record EnemyKind(NamespacedId Id, EnemyBrain Brain) : IDefinition
{
    public const string Chaser = "chaser";
    public const string Runner = "runner";
    public const string Spitter = "spitter";

    public int Health { get; init; } = 10;

    public int Speed { get; init; } = Position.SubCells / 2;

    public int Radius { get; init; } = 4;

    public int ContactDamage { get; init; } = 1;

    /// <summary>The Sprite name it is drawn with, one of <see cref="Rendering.SpriteNames.Enemies"/>.</summary>
    public string Sprite { get; init; } = "";

    /// <summary>The color of its Telegraphs: the glow as it winds up and the line it will strike along.</summary>
    public Rgba32 Telegraph { get; init; } = new(230, 70, 60);

    public int Weight { get; init; } = 1;

    public int MostPerRoom { get; init; } = int.MaxValue;

    /// <summary>The base game's Enemy Kinds.</summary>
    internal static void Register(ModBuilder builder)
    {
        var kinds = builder.Content.Enemies;
        const int Sub = Position.SubCells;
        kinds.Register(new EnemyKind(builder.Id(Chaser), new ChaseBrain()) { Health = 18, Speed = Sub * 2 / 5, Sprite = Chaser, Weight = 5 });
        kinds.Register(new EnemyKind(builder.Id(Runner), new DashBrain()) { Health = 12, Speed = Sub / 2, Sprite = Runner, Weight = 3, MostPerRoom = 2 });
        kinds.Register(new EnemyKind(builder.Id(Spitter), new KeepBrain()) { Health = 14, Speed = Sub * 3 / 10, Sprite = Spitter, Weight = 3, MostPerRoom = 2, Telegraph = new(170, 220, 80) });
    }
}
