using Arch.Core;
using Wandcrawl.Core.Entities;
using Wandcrawl.Core.Simulation;
using Wandcrawl.Core.Wands;
using static Wandcrawl.Tests.Core.Wands.ExampleSpells;

namespace Wandcrawl.Tests.Core.Wands;

/// <summary>Loose Spells: taken into the Wand's free Capacity by walking up to them.</summary>
public sealed class LooseSpellTests : IDisposable
{
    private static readonly QueryDescription Loose = new QueryDescription().WithAll<LooseSpell>();

    private readonly Run _run = new(1, Loaded);
    private readonly Entity _wizard;

    public LooseSpellTests()
    {
        _run.Register<Position>();
        _run.Register<LooseSpell>();
        _wizard = _run.World.Create(Position.FromCells(0, 0));
    }

    public void Dispose() => _run.Dispose();

    private static SpellId Spell(string name) => Loaded.Spells.HandleOf(new(Id, name));

    private LooseSpellSystem Start(Wand wand)
    {
        var system = new LooseSpellSystem(_wizard, wand);
        _run.Add(system);
        return system;
    }

    private void WalkTo(int x, int y) => _run.World.Get<Position>(_wizard) = Position.FromCells(x, y);

    private int Lying() => _run.World.CountEntities(Loose);

    [Fact]
    public void Walking_up_to_a_loose_spell_puts_it_in_the_first_free_place()
    {
        var wand = Seeded(Stats with { Capacity = 3 }, 1, "spark-bolt");
        var system = Start(wand);
        LooseSpellSystem.Lay(_run.World, Position.FromCells(40, 0), Spell("trigger"), onPedestal: true);

        _run.Step(0, default);
        Assert.Equal(1, Lying());
        Assert.Null(wand.Places[1]);

        WalkTo(40 - LooseSpell.Reach, 0);
        _run.Step(1, default);

        Assert.Equal(0, Lying());
        Assert.Equal(Spell("trigger"), wand.Places[1]);
        Assert.Equal([Spell("trigger")], system.Taken);
    }

    [Fact]
    public void A_full_wand_leaves_the_spell_lying()
    {
        var wand = Seeded(Stats with { Capacity = 1 }, 1, "spark-bolt");
        var system = Start(wand);
        LooseSpellSystem.Lay(_run.World, Position.FromCells(0, 0), Spell("trigger"), onPedestal: true);

        _run.Step(0, default);

        Assert.Equal(1, Lying());
        Assert.Equal(Spell("spark-bolt"), wand.Places[0]);
        Assert.Empty(system.Taken);
    }

    [Fact]
    public void A_dropped_spell_is_taken_back_only_after_the_wizard_has_walked_away_and_returned()
    {
        var wand = Seeded(Stats with { Capacity = 3 }, 1, "spark-bolt");
        Start(wand);
        LooseSpellSystem.Lay(_run.World, Position.FromCells(0, 0), Spell("trigger"), onPedestal: false);

        _run.Step(0, default);
        Assert.Equal(1, Lying());

        WalkTo(LooseSpell.Reach + 1, 0);
        _run.Step(1, default);
        Assert.Equal(1, Lying());

        WalkTo(2, 0);
        _run.Step(2, default);
        Assert.Equal(0, Lying());
        Assert.Equal(Spell("trigger"), wand.Places[1]);
    }

    [Fact]
    public void Two_spells_in_reach_on_one_tick_both_go_in_while_places_are_free()
    {
        var wand = Seeded(Stats with { Capacity = 2 }, 1);
        Start(wand);
        LooseSpellSystem.Lay(_run.World, Position.FromCells(3, 0), Spell("trigger"), onPedestal: true);
        LooseSpellSystem.Lay(_run.World, Position.FromCells(-3, 0), Spell("damage-plus"), onPedestal: true);
        LooseSpellSystem.Lay(_run.World, Position.FromCells(0, 3), Spell("free-bolt"), onPedestal: true);

        _run.Step(0, default);

        Assert.Equal((SpellId?[])[Spell("trigger"), Spell("damage-plus")], wand.Places);
        Assert.Equal(1, Lying());
    }
}
