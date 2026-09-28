using Wandcrawl.Core.Floors;
using Wandcrawl.Core.Mods;
using Wandcrawl.Core.Rendering;
using Wandcrawl.Core.Wands;
using Wandcrawl.Tests.Harness;

namespace Wandcrawl.Tests.Architecture;

// ADR 0001 and ADR 0008: whatever a Registry holds is drawn by an Art Script, never by a placeholder,
// so registering content without its art fails here, not in play.
public class RegisteredContentTests
{
    [Fact]
    public void Every_spell_has_an_icon_and_every_projectile_a_look_each_way_drawn_by_an_art_script()
    {
        Assert.All(Content.Base.Spells.All, spell =>
        {
            Assert.True(TestArt.Atlas.Contains(spell.Icon), $"{spell.Id} has no icon Sprite '{spell.Icon}'.");
            if (spell.Kind == SpellKind.Projectile)
            {
                Assert.All(Enumerable.Range(0, SpriteNames.ProjectileDirections), d =>
                    Assert.True(TestArt.Atlas.Contains(SpriteNames.Projectile(spell.Look, d)), $"{spell.Id} has no Sprite '{SpriteNames.Projectile(spell.Look, d)}'."));
            }
        });
    }

    [Fact]
    public void Every_enemy_kind_has_its_walk_frames_and_hit_flash_drawn_by_an_art_script()
    {
        Assert.All(Content.Base.Enemies.All, kind =>
        {
            var sprites = Enumerable.Range(0, SpriteNames.EnemyFrames).Select(f => SpriteNames.Enemy(kind.Sprite, f)).Append(SpriteNames.EnemyHit(kind.Sprite));
            Assert.All(sprites, name => Assert.True(TestArt.Atlas.Contains(name), $"{kind.Id} has no Sprite '{name}'."));
        });
    }

    [Fact]
    public void Every_floor_with_room_kinds_has_enough_for_its_rooms_two_quiet_and_enemies_of_its_own_and_no_enemy_waits_on_a_floor_without_rooms()
    {
        var content = Content.Base;
        var floors = content.RoomKinds.Included.Select(k => k.Floor).Distinct().ToList();
        Assert.Contains(1, floors);
        foreach (var depth in floors)
        {
            Assert.True(content.RoomKinds.Included.Count(k => k.Floor == depth) >= FloorPlan.RoomCount);
            Assert.True(content.RoomKinds.Included.Count(k => k.Floor == depth && k.Quiet) >= 2);
            Assert.Contains(content.Enemies.Included, k => k.Floor == depth && !k.IsBoss);
        }

        Assert.All(content.Enemies.All, k => Assert.True(content.HasFloor(k.BossOf ?? k.Floor), $"{k.Id} waits on Floor {k.BossOf ?? k.Floor}, which has no Room kinds."));
    }

    [Fact]
    public void Every_registry_holds_content()
    {
        Assert.All(Content.Base.Registries, registry => Assert.True(registry.Count > 0, $"The {registry.Kind} Registry is empty."));
    }
}
