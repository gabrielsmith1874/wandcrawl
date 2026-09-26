using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Materials;
using Wandcrawl.Core.Mods;
using Wandcrawl.Core.Rendering;
using Wandcrawl.Core.Wands;

namespace Wandcrawl.Tests.Core.Wands;

public class BaseSpellsTests
{
    private static SpellDef Spell(string name) => Content.Base.Spells.Get(NamespacedId.Of(name));

    [Fact]
    public void The_mvp_spells_are_registered_with_their_kinds_and_sprites()
    {
        Assert.Equal(BaseSpells.Names, Content.Base.Spells.Ids.Select(id => id.Name));
        Assert.Equal(SpellKind.Projectile, Spell(BaseSpells.SparkBolt).Kind);
        Assert.Equal(SpellKind.Projectile, Spell(BaseSpells.BouncingBurst).Kind);
        Assert.Equal(SpellKind.Trigger, Spell(BaseSpells.SparkBoltWithTrigger).Kind);
        Assert.Equal(SpellKind.Modifier, Spell(BaseSpells.DamagePlus).Kind);
        Assert.Equal(SpellKind.Modifier, Spell(BaseSpells.FireTrail).Kind);
        Assert.Equal(SpellKind.Multicast, Spell(BaseSpells.DoubleSpell).Kind);

        foreach (var spell in Content.Base.Spells.All)
        {
            Assert.Contains(spell.Icon, SpriteNames.All);
            Assert.False(string.IsNullOrEmpty(spell.Name));
            if (spell.Kind is SpellKind.Projectile or SpellKind.Trigger)
            {
                Assert.Contains(SpriteNames.Projectile(spell.Look, 0), SpriteNames.All);
                Assert.True(spell.Projectile.Speed > 0 && spell.Projectile.Lifetime > 0 && spell.Projectile.Damage > 0);
            }
        }
    }

    [Fact]
    public void The_modifiers_add_damage_and_a_fire_trail()
    {
        var bolt = Spell(BaseSpells.SparkBolt).Projectile;

        Assert.Equal(bolt.Damage + 10, Spell(BaseSpells.DamagePlus).Modify!(bolt).Damage);
        Assert.Equal(MaterialId.Fire, Spell(BaseSpells.FireTrail).Modify!(bolt).Trail);
        Assert.Equal(2, Spell(BaseSpells.DoubleSpell).Draws);
        Assert.True(Spell(BaseSpells.BouncingBurst).Projectile.Bounces > 0);
    }

    [Fact]
    public void The_starting_wand_casts_every_spell_it_holds_in_one_round_and_leaves_room_for_more()
    {
        var wand = BaseSpells.StartingWand(Content.Base, new Rng(1));
        var casts = new List<string>();
        for (var tick = 0; tick < 600 && casts.Count < 5; tick++)
        {
            if (wand.Step(held: true) is { } result)
            {
                casts.Add(string.Join(" + ", result.Projectiles.Select(Describe)));
            }
        }

        Assert.Contains(wand.Places, p => p is null);
        Assert.Equal(
            [
                "spark-bolt 3",
                "bouncing-burst 3",
                "spark-bolt 3 fire",
                "spark-bolt-trigger 13 [bouncing-burst 3] + spark-bolt 13",
                "spark-bolt 3",
            ],
            casts);
    }

    private static string Describe(CastProjectile p) =>
        $"{Content.Base.Spells[p.Spell].Id.Name} {p.Stats.Damage}"
        + (p.Stats.Trail == MaterialId.Fire ? " fire" : "")
        + (p.Payload is { } payload ? $" [{string.Join(", ", payload.Select(Describe))}]" : "");

    [Fact]
    public void A_deck_naming_an_unknown_spell_is_refused()
    {
        Assert.Throws<ArgumentException>(() => BaseSpells.Make(Content.Base, BaseSpells.StartingStats, ["no-such-spell"], new Rng(1)));
    }
}
