using Wandcrawl.Core.Rendering;

namespace Wandcrawl.Art.Scripts;

/// <summary>Runs every Art Script. The same seed always gives the same Sprites, pixel for pixel.</summary>
public static class ArtScripts
{
    /// <summary>The seed the game's art is baked with.</summary>
    public const ulong DefaultSeed = 1;

    /// <summary>Every Sprite, in the order of <see cref="SpriteNames.All"/>.</summary>
    public static IReadOnlyList<Sprite> All(ulong seed = DefaultSeed)
    {
        var sprites = WizardScript.Draw()
            .Concat(EnemyScripts.Draw(seed))
            .Concat(TombEnemyScripts.Draw())
            .Concat(PropScripts.Draw(seed))
            .Concat(UiScripts.Draw())
            .Concat(WandScripts.Draw())
            .Concat(CombatScripts.Draw())
            .Concat(DressingScripts.Draw(seed))
            .Concat(LairScripts.Draw())
            .Concat(HeroScript.Draw())
            .Concat(StairsScripts.Draw())
            .ToList();
        var order = SpriteNames.All.Select((name, i) => (name, i)).ToDictionary(p => p.name, p => p.i, StringComparer.Ordinal);
        return [.. sprites.OrderBy(s => order.TryGetValue(s.Name, out var i) ? i : int.MaxValue).ThenBy(s => s.Name, StringComparer.Ordinal)];
    }
}
