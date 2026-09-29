using Wandcrawl.Core.Mods;

namespace Wandcrawl.Core.Wands;

/// <summary>A Wand Upgrade in <see cref="Content.WandUpgrades"/>.</summary>
public readonly record struct WandUpgradeId(int Index) : IHandle<WandUpgradeId>
{
    public static WandUpgradeId At(int index) => new(index);
}

/// <summary>
/// One Wand Upgrade (ADR 0018): what it does to the Wand Stats (<see cref="Apply"/>) and whether it still does anything to
/// them (<see cref="Applies"/>), with its name and what it does in the letters <see cref="Raster.TinyFont"/> draws. The Shop
/// sells one, and a Boss leaves one where it falls. Values are working values; balance is the owner's QA.
/// </summary>
public sealed record WandUpgrade(NamespacedId Id, Func<WandStats, WandStats> Apply) : IDefinition
{
    public const string ManaPlus = "mana-plus";
    public const string ChargePlus = "charge-plus";
    public const string RechargeMinus = "recharge-minus";
    public const string SocketPlus = "socket-plus";
    public const string CapacityPlus = "capacity-plus";
    public const string CastPlus = "cast-plus";

    /// <summary>The most places a Wand is upgraded to: one staff of the Wand Editing Screen.</summary>
    public const int MostCapacity = 8;

    /// <summary>The most Spells per Cast a Wand is upgraded to.</summary>
    public const int MostSpellsPerCast = 3;

    /// <summary>The name the interface shows.</summary>
    public string Name { get; init; } = "";

    /// <summary>What it does, in a sentence.</summary>
    public string Description { get; init; } = "";

    /// <summary>Whether it still changes a Wand of these Wand Stats; one that would not is never offered.</summary>
    public Func<WandStats, bool> Applies { get; init; } = _ => true;

    /// <summary>The base game's Wand Upgrades.</summary>
    internal static void Register(ModBuilder builder)
    {
        var upgrades = builder.Content.WandUpgrades;
        upgrades.Register(new WandUpgrade(builder.Id(ManaPlus), s => s with { Mana = s.Mana + 40 }) { Name = "MANA +40", Description = "THE WAND HOLDS 40 MORE MANA." });
        upgrades.Register(new WandUpgrade(builder.Id(ChargePlus), s => s with { ManaChargeSpeed = s.ManaChargeSpeed + 20 }) { Name = "MANA CHARGE +20", Description = "THE WAND REGAINS 20 MORE MANA EACH SECOND." });
        upgrades.Register(new WandUpgrade(builder.Id(RechargeMinus), s => s with { RechargeTime = Math.Max(0, s.RechargeTime - 8) })
        {
            Name = "RECHARGE -0.13 S",
            Description = "THE WAND RECHARGES 8 TICKS SOONER.",
            Applies = s => s.RechargeTime > 0,
        });
        upgrades.Register(new WandUpgrade(builder.Id(SocketPlus), s => s with { Sockets = s.Sockets + 1 })
        {
            Name = "SOCKET +1",
            Description = "EVERY PROJECTILE OF THE WAND HAS ONE MORE SOCKET.",
            Applies = s => s.Sockets < Wand.MaxSockets,
        });
        upgrades.Register(new WandUpgrade(builder.Id(CapacityPlus), s => s with { Capacity = s.Capacity + 1 })
        {
            Name = "CAPACITY +1",
            Description = "THE WAND HOLDS ONE MORE PROJECTILE.",
            Applies = s => s.Capacity < MostCapacity,
        });
        upgrades.Register(new WandUpgrade(builder.Id(CastPlus), s => s with { SpellsPerCast = s.SpellsPerCast + 1 })
        {
            Name = "SPELLS / CAST +1",
            Description = "EACH CAST DRAWS ONE MORE PROJECTILE.",
            Applies = s => s.SpellsPerCast < MostSpellsPerCast,
        });
    }
}
