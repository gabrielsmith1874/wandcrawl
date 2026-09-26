using Wandcrawl.Core.Enemies;
using Wandcrawl.Core.Mods;
using Wandcrawl.Core.Rendering;
using Wandcrawl.Core.Scenes;
using Wandcrawl.Core.Wands;

namespace Wandcrawl.Tests.Core.Scenes;

public class ViewEffectsTests
{
    private static readonly Content Loaded = new ContentBuilder().Add(Blasting.Id, new Blasting()).Build();

    [Fact]
    public void A_hit_by_a_spell_that_explodes_blasts_with_a_light_and_a_plain_hit_flashes_smaller()
    {
        var (boom, plain) = (Blast(Spell("boom")), Blast(Spell("plain")));

        Assert.Equal((1, 1), (boom.Effects.Bursts, plain.Effects.Bursts));
        Assert.True(boom.Effects.Count > 2 * plain.Effects.Count, $"the blast threw {boom.Effects.Count} motes, a plain hit {plain.Effects.Count}");
        Assert.Equal((1, 1), (boom.Lights, plain.Lights));
    }

    [Fact]
    public void Casts_and_bounces_flare_without_light()
    {
        var effects = new Effects(1);
        var view = new WandView(PlaceholderAtlas.Create(), Loaded.Spells, effects);

        view.Hit(new Impact(ImpactKind.Bounce, Spell("plain"), 40, 40));
        view.Cast(new CastResult([new CastProjectile(Spell("plain"), Loaded.Spells[Spell("plain")].Projectile, 0, null)], 0, false, 0), default, 0);

        Assert.Equal(2, effects.Bursts);
        Assert.Equal(0, QueuedLights(effects));
    }

    [Fact]
    public void A_slain_enemy_blasts_with_one_light_and_a_quenched_one_only_steams()
    {
        var kind = Content.Base.Enemies.Handles.First();
        var slain = new Effects(1);
        var quenched = new Effects(1);

        new EnemyView(PlaceholderAtlas.Create(), Content.Base.Enemies, slain).Body(BodyEvent.Slain, 60, 60, kind);
        new EnemyView(PlaceholderAtlas.Create(), Content.Base.Enemies, quenched).Body(BodyEvent.Quenched, 60, 60, kind);

        Assert.Equal(1, slain.Bursts);
        Assert.Equal(1, QueuedLights(slain));
        Assert.Equal((0, 0), (quenched.Bursts, QueuedLights(quenched)));
        Assert.True(quenched.Count > 0);
    }

    private static SpellId Spell(string name) => Loaded.Spells.HandleOf(new NamespacedId(Blasting.Id, name));

    private static (Effects Effects, int Lights) Blast(SpellId spell)
    {
        var effects = new Effects(1);
        new WandView(PlaceholderAtlas.Create(), Loaded.Spells, effects).Hit(new Impact(ImpactKind.Enemy, spell, 40, 40));
        return (effects, QueuedLights(effects));
    }

    private static int QueuedLights(Effects effects)
    {
        effects.Step();
        var lights = new LightList();
        effects.QueueLights(lights);
        return lights.Count;
    }

    private sealed class Blasting : IMod
    {
        public const string Id = "blasting";

        public void Register(ModBuilder builder)
        {
            var bolt = new ProjectileStats(3, 256, 60);
            builder.Content.Spells.Register(new SpellDef(builder.Id("boom"), SpellKind.Projectile) { Projectile = bolt, Effect = new(EffectLook.Fire) { Blast = 12 } });
            builder.Content.Spells.Register(new SpellDef(builder.Id("plain"), SpellKind.Projectile) { Projectile = bolt });
        }
    }
}
