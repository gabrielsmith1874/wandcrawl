using Arch.Core;
using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Entities;
using Wandcrawl.Core.Materials;
using Wandcrawl.Core.Movement;
using Wandcrawl.Core.Raster;
using Wandcrawl.Core.Simulation;

namespace Wandcrawl.Core.Enemies;

/// <summary>A Coin: <see cref="Value"/> Gold lying where an enemy was slain.</summary>
public record struct Coin(int Value) : IStateHashed
{
    /// <summary>The most Gold one Coin holds; an enemy worth more drops several.</summary>
    public const int Most = 5;

    public readonly void AddTo(StateHasher hasher) => hasher.Add(Value);
}

/// <summary>The Gold the Wizard carries, kept from Floor to Floor for the run.</summary>
public record struct Purse(int Gold) : IStateHashed
{
    public readonly void AddTo(StateHasher hasher) => hasher.Add(Gold);
}

/// <summary>
/// Pulls every Coin within <see cref="Pull"/> Cells of the Wizard toward it, in Entity order, and puts
/// those within <see cref="Reach"/> into its <see cref="Purse"/>.
/// </summary>
public sealed class CoinSystem(Entity wizard) : ISystem
{
    /// <summary>Cells from the Wizard within which a Coin drifts to it.</summary>
    public const int Pull = 40;

    /// <summary>Cells from the Wizard within which a Coin is picked up.</summary>
    public const int Reach = 6;

    /// <summary>How fast a Coin drifts to the Wizard, in sub-Cells per tick.</summary>
    public const int Drift = Position.SubCells * 2;

    // Cells from where an enemy fell that its Coins after the first scatter.
    private const int Scatter = 6;

    /// <summary>Every Coin lying in the world.</summary>
    public static readonly QueryDescription Lying = new QueryDescription().WithAll<Coin, Position>();

    private readonly List<Entity> _gone = [];

    /// <summary>The Gold picked up on the last tick.</summary>
    public int Collected { get; private set; }

    /// <summary>Lays one Coin of <paramref name="value"/> Gold at <paramref name="at"/>.</summary>
    public static Entity Lay(World world, Position at, int value) => world.Create(at, new Coin(value));

    /// <summary>
    /// Drops <paramref name="gold"/> as Coins of at most <see cref="Coin.Most"/> round world Cell
    /// (<paramref name="x"/>, <paramref name="y"/>): the first there, the rest scattered evenly round it,
    /// each moved to the nearest open Cell so none lies in a wall.
    /// </summary>
    public static void Drop(World world, MaterialLayer layer, int x, int y, int gold)
    {
        var count = (gold + Coin.Most - 1) / Coin.Most;
        for (var i = 0; i < count; i++)
        {
            var (cx, cy) = i == 0 ? (x, y) : IntMath.Around(x, y, Scatter, i * Turns.Whole / count);
            (cx, cy) = Body.NearestFit(layer, cx, cy, 1, reach: 2 * Scatter);
            Lay(world, Position.FromCells(cx, cy), Math.Min(Coin.Most, gold - (i * Coin.Most)));
        }
    }

    public void Update(Run run)
    {
        var world = run.World;
        var feet = world.Get<Position>(wizard);
        var collected = 0;
        foreach (ref var chunk in world.Query(Lying))
        {
            var coins = chunk.GetSpan<Coin>();
            var positions = chunk.GetSpan<Position>();
            for (var i = 0; i < chunk.Count; i++)
            {
                ref var at = ref positions[i];
                if (Steering.Within(at, feet, Reach))
                {
                    collected += coins[i].Value;
                    _gone.Add(chunk.Entities[i]);
                }
                else if (Steering.Within(at, feet, Pull))
                {
                    var (dx, dy) = Steering.Toward(feet.X - at.X, feet.Y - at.Y, Drift);
                    at = new Position(at.X + dx, at.Y + dy);
                }
            }
        }

        foreach (var entity in _gone)
        {
            world.Destroy(entity);
        }

        _gone.Clear();
        Collected = collected;
        world.Get<Purse>(wizard).Gold += collected;
    }
}
