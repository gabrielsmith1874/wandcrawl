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
    public void The_base_spells_are_registered_with_their_kinds_and_sprites()
    {
        Assert.Equal(BaseSpells.Names, Content.Base.Spells.Ids.Select(id => id.Name));
        Assert.Equal(
            [BaseSpells.SparkBolt, BaseSpells.BouncingBurst, BaseSpells.Lightning, BaseSpells.Fireball],
            Content.Base.Spells.All.Where(s => s.Kind == SpellKind.Projectile).Select(s => s.Id.Name));
        Assert.True(Spell(BaseSpells.Trigger).Trigger);

        foreach (var spell in Content.Base.Spells.All)
        {
            Assert.Contains(spell.Icon, SpriteNames.All);
            Assert.False(string.IsNullOrEmpty(spell.Name));
            Assert.False(string.IsNullOrEmpty(spell.Description));
            Assert.All(spell.Name + spell.Description, c => Assert.Contains(c, "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789 -:./!+%'<>?,"));
            if (spell.Kind == SpellKind.Projectile)
            {
                Assert.Contains(SpriteNames.Projectile(spell.Look, 0), SpriteNames.All);
                Assert.True(spell.Projectile.Speed > 0 && spell.Projectile.Lifetime > 0 && spell.Projectile.Damage > 0);
            }
        }
    }

    [Fact]
    public void Lightning_chains_and_a_fireball_explodes_and_ignites_by_default()
    {
        Assert.Equal(3, Spell(BaseSpells.Lightning).Projectile.Chains);
        Assert.True(Spell(BaseSpells.Fireball).Projectile.Blast > 0);
        Assert.True(Spell(BaseSpells.Fireball).Projectile.Ignites);
        Assert.Equal(0, Spell(BaseSpells.SparkBolt).Projectile.Chains + Spell(BaseSpells.SparkBolt).Projectile.Blast);
    }

    [Fact]
    public void Every_modifier_raises_the_cost_and_fire_trail_sets_a_fire_trail()
    {
        var bolt = Spell(BaseSpells.SparkBolt).Projectile;

        Assert.Equal(MaterialId.Fire, Spell(BaseSpells.FireTrail).Modify!(bolt).Trail);
        Assert.All(Content.Base.Spells.All.Where(s => s.Kind == SpellKind.Modifier), s => Assert.True(s.ManaMultiplier > 100));
    }

    [Theory]
    [InlineData(BaseSpells.ProjectilePlus, 1, 2)]
    [InlineData(BaseSpells.DamagePlus, 10, 15)]
    [InlineData(BaseSpells.AreaPlus, 50, 75)]
    [InlineData(BaseSpells.ChainPlus, 1, 2)]
    [InlineData(BaseSpells.RicochetPlus, 2, 3)]
    [InlineData(BaseSpells.ForkPlus, 2, 3)]
    [InlineData(BaseSpells.HomingPlus, 68, 136)]
    [InlineData(BaseSpells.ExplodePlus, 10, 14)]
    [InlineData(BaseSpells.PiercePlus, 1, 2)]
    [InlineData(BaseSpells.SpeedPlus, 40, 60)]
    [InlineData(BaseSpells.DurationPlus, 50, 75)]
    public void Two_of_a_modifier_combine_into_its_stronger_form_of_the_same_family(string name, int one, int two)
    {
        var (modifier, stronger) = (Spell(name), Spell(BaseSpells.Stronger(name)));

        Assert.Equal((one, two), (Gain(name, modifier), Gain(name, stronger)));
        Assert.Equal(stronger.Id, modifier.CombinesInto);
        Assert.Null(stronger.CombinesInto);
        Assert.Equal(modifier.Id, stronger.FamilyId);
        Assert.Equal(modifier.Id, modifier.FamilyId);
        Assert.True(stronger.ManaMultiplier > modifier.ManaMultiplier);
        Assert.Equal(modifier.CastDelay, stronger.CastDelay);
    }

    [Fact]
    public void Only_the_first_form_of_a_combining_modifier_lies_on_pedestals()
    {
        var spells = Content.Base.Spells;
        var excluded = spells.Handles.Where(spells.IsExcluded).Select(h => spells[h].Id.Name);

        Assert.Equal(BaseSpells.Combining.Select(BaseSpells.Stronger), excluded);
    }

    /// <summary>What <paramref name="modifier"/> of the Family <paramref name="name"/> adds to a plain bolt, in that Family's own unit: percent for speed and lifetime.</summary>
    private static int Gain(string name, SpellDef modifier)
    {
        var bolt = new ProjectileStats(Damage: 3, Speed: 1000, Lifetime: 100);
        var p = modifier.Modify?.Invoke(bolt) ?? bolt;
        return name switch
        {
            BaseSpells.ProjectilePlus => modifier.ExtraProjectiles,
            BaseSpells.DamagePlus => p.Damage - bolt.Damage,
            BaseSpells.AreaPlus => p.Area,
            BaseSpells.ChainPlus => p.Chains,
            BaseSpells.RicochetPlus => p.Bounces,
            BaseSpells.ForkPlus => p.Forks,
            BaseSpells.HomingPlus => p.Homing,
            BaseSpells.ExplodePlus => p.Blast,
            BaseSpells.PiercePlus => p.Pierces,
            BaseSpells.SpeedPlus => (p.Speed * 100 / bolt.Speed) - 100,
            _ => (p.Lifetime * 100 / bolt.Lifetime) - 100,
        };
    }

    [Fact]
    public void The_starting_wand_holds_two_spark_bolts_in_five_places()
    {
        var wand = BaseSpells.StartingWand(Content.Base, new Rng(1));
        var casts = new List<string>();
        for (var tick = 0; tick < 600 && casts.Count < 3; tick++)
        {
            if (wand.Step(held: true) is { } result)
            {
                casts.Add(string.Join(" + ", result.Projectiles.Select(Describe)));
            }
        }

        Assert.Equal(5, wand.Places.Count);
        Assert.Equal(3, wand.Places.Count(p => p is null));
        Assert.Equal(["spark-bolt 3", "spark-bolt 3", "spark-bolt 3"], casts);
    }

    private static string Describe(CastProjectile p) =>
        $"{Content.Base.Spells[p.Spell].Id.Name} {p.Stats.Damage}"
        + (p.Stats.Trail == MaterialId.Fire ? " fire" : "")
        + (p.Payload is { } payload ? $" [{string.Join(", ", payload.Select(Describe))}]" : "");

    [Theory]
    [InlineData("no-such-spell")]
    [InlineData("damage-plus")]
    [InlineData("spark-bolt+spark-bolt")]
    [InlineData("spark-bolt+damage-plus/spark-bolt")]
    [InlineData("spark-bolt+trigger/damage-plus")]
    [InlineData("spark-bolt+trigger/spark-bolt/spark-bolt")]
    [InlineData("spark-bolt+damage-plus+fire-trail+trigger")]
    [InlineData("spark-bolt+damage-plus+damage-plus")]
    [InlineData("spark-bolt+damage-plus-plus+damage-plus")]
    [InlineData("spark-bolt+trigger+trigger")]
    [InlineData("spark-bolt*3")]
    [InlineData("spark-bolt*-1")]
    [InlineData("spark-bolt*x")]
    [InlineData("spark-bolt*1+damage-plus+fire-trail+trigger+projectile-plus")]
    public void A_deck_that_puts_a_spell_where_it_cannot_go_is_refused(string place)
    {
        Assert.ThrowsAny<ArgumentException>(() => BaseSpells.Make(Content.Base, BaseSpells.StartingStats, [place], new Rng(1)));
    }

    [Fact]
    public void A_wand_spelled_out_is_made_again_alike()
    {
        string[] deck = ["spark-bolt*2+damage-plus+fire-trail+projectile-plus+trigger/bouncing-burst", "-*1+fire-trail", "bouncing-burst+projectile-plus"];
        var wand = BaseSpells.Make(Content.Base, BaseSpells.StartingStats, deck, new Rng(1));

        Assert.Equal(deck, BaseSpells.Spell(Content.Base.Spells, wand));
    }
}
