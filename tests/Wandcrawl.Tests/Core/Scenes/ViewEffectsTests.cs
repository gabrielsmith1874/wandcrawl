using Wandcrawl.Core.Enemies;
using Wandcrawl.Core.Mods;
using Wandcrawl.Core.Raster;
using Wandcrawl.Core.Rendering;
using Wandcrawl.Core.Scenes;
using Wandcrawl.Core.Wands;
using Wandcrawl.Tests.Harness;

namespace Wandcrawl.Tests.Core.Scenes;

public class ViewEffectsTests
{
    private static readonly Content Loaded = new ContentBuilder().Add(Blasting.Id, new Blasting()).Build();

    [Fact]
    public void A_blast_explodes_with_a_light_and_a_plain_hit_flashes_smaller()
    {
        var (boom, plain) = (Hit(new Impact(ImpactKind.Blast, Spell("boom"), 40, 40, Radius: 12)), Hit(new Impact(ImpactKind.Enemy, Spell("plain"), 40, 40)));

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
    public void With_flashes_off_a_cast_throws_its_sparks_without_a_flare()
    {
        var (lit, dark) = (new Effects(1), new Effects(1));
        var cast = new CastResult([new CastProjectile(Spell("plain"), Loaded.Spells[Spell("plain")].Projectile, 0, null)], 0, false, 0);

        new WandView(PlaceholderAtlas.Create(), Loaded.Spells, lit).Cast(cast, default, 0);
        new WandView(PlaceholderAtlas.Create(), Loaded.Spells, dark).Cast(cast, default, 0, flashes: false);

        Assert.Equal((1, 0), (lit.Bursts, dark.Bursts));
        Assert.Equal(lit.Count, dark.Count);
        Assert.True(dark.Count > 0);
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void A_blast_lights_the_room_only_with_flashes_on(bool flashes, int blastLights)
    {
        Assert.Equal(blastLights, SceneLights(flashes, blast: true) - SceneLights(flashes, blast: false));
    }

    private static int SceneLights(bool flashes, bool blast)
    {
        var scene = new RoomScene(1, Content.Base, TestArt.Atlas) { Settings = new() { Flashes = flashes } };
        if (blast)
        {
            scene.Effects.Blast(EffectLook.Fire, 100, 100, 4, 12);
            scene.Effects.Step();
        }

        var count = 0;
        scene.DrawWorld(Framebuffer.CreateWorld(), Motion.Full, lights => count = lights.Count);
        return count;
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

    private static (Effects Effects, int Lights) Hit(Impact impact)
    {
        var effects = new Effects(1);
        new WandView(PlaceholderAtlas.Create(), Loaded.Spells, effects).Hit(impact);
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
            builder.Content.Spells.Register(new SpellDef(builder.Id("boom"), SpellKind.Projectile) { Projectile = bolt with { Blast = 12 }, Effect = new(EffectLook.Fire) });
            builder.Content.Spells.Register(new SpellDef(builder.Id("plain"), SpellKind.Projectile) { Projectile = bolt });
        }
    }
}
