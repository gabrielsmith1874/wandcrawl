using Wandcrawl.Core.Materials;

namespace Wandcrawl.Tests.Core.Materials;

public class MaterialCatalogTests
{
    [Fact]
    public void Every_material_id_has_exactly_one_entry()
    {
        var ids = Enum.GetValues<MaterialId>().Where(id => id != MaterialId.None);

        Assert.Equal(ids, MaterialCatalog.All.Select(m => m.Id).Order());
        Assert.All(ids, id => Assert.Equal(id, MaterialCatalog.Get(id).Id));
    }

    [Fact]
    public void The_slice_materials_are_all_present()
    {
        MaterialId[] required = [MaterialId.Stone, MaterialId.Grass, MaterialId.Sand, MaterialId.Water, MaterialId.Oil, MaterialId.Fire, MaterialId.Ice, MaterialId.Ash, MaterialId.Steam, MaterialId.Gas, MaterialId.Glass];

        Assert.All(required, id => Assert.Contains(MaterialCatalog.All, m => m.Id == id));
    }

    [Fact]
    public void Lifetimes_and_burn_ticks_fit_in_a_cell_state()
    {
        Assert.All(MaterialCatalog.All, m => Assert.InRange(m.Lifetime, 0, byte.MaxValue));
        Assert.All(MaterialCatalog.All, m => Assert.InRange(m.BurnTicks, 0, byte.MaxValue));
    }

    [Fact]
    public void Moving_materials_have_a_move_chance()
    {
        Assert.All(
            MaterialCatalog.All.Where(m => m.Phase is MaterialPhase.Liquid or MaterialPhase.Gas),
            m => Assert.InRange(m.MovePercent, 1, 100));
    }

    [Fact]
    public void Burnt_ground_is_still_ground()
    {
        Assert.All(
            MaterialCatalog.All.Where(m => m.BurnsTo != MaterialId.None),
            m => Assert.True(MaterialCatalog.Get(m.BurnsTo).CanBeGround, $"{m} burns to {m.BurnsTo}, which cannot be Ground."));
    }

    [Fact]
    public void Reaction_rules_are_unique_per_pair_and_can_happen()
    {
        var rules = MaterialCatalog.Reactions;

        Assert.Equal(rules.Count, rules.Select(r => (r.Active, r.Other)).Distinct().Count());
        Assert.All(rules, r => Assert.InRange(r.ChancePercent, 1, 100));
        Assert.All(rules, r => Assert.True(r.ActiveInto != r.Active || r.OtherInto != r.Other, $"{r} changes nothing."));
        Assert.All(rules, r => Assert.Same(r, MaterialCatalog.RuleFor(r.Active, r.Other)));
    }

    [Fact]
    public void Every_active_side_of_a_rule_is_updated_each_tick()
    {
        Assert.All(MaterialCatalog.Reactions, r => Assert.True(MaterialCatalog.Acts(r.Active), $"{r.Active} never updates, so {r} could never fire."));
    }

    [Fact]
    public void Resting_solids_do_not_update()
    {
        Assert.False(MaterialCatalog.Acts(MaterialId.Stone));
        Assert.False(MaterialCatalog.Acts(MaterialId.Grass));
    }
}
