using Arch.Core;
using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Entities;
using Wandcrawl.Core.Materials;
using Wandcrawl.Core.Mods;
using Wandcrawl.Core.Movement;
using Wandcrawl.Core.Simulation;
using Wandcrawl.Tests.Core.Materials;

namespace Wandcrawl.Tests.Core.Movement;

/// <summary>The Wizard alone on a small hand-made Material Layer, moved by its <see cref="WizardSystem"/>.</summary>
internal sealed class Walker : IDisposable
{
    public static readonly MaterialLayerOptions Wide = Layers.Small with { ActiveWidth = 256, ActiveHeight = 256 };

    private long _tick;

    public Walker(Func<int, int, Cell>? cellAt = null, int x = 0, int y = 0, ulong seed = 1)
    {
        Run = new Run(seed, Content.Base);
        Layer = Layers.Create(cellAt ?? Grass, Wide, seed);
        Run.Register<Position>();
        Run.Register<Wizard>();
        Wizard = Run.World.Create(Position.FromCells(x, y), default(Wizard));
        Walk = new WizardSystem(Wizard, Layer);
        Run.Add(Walk);
    }

    public static Cell Masonry => Cell.Bare(MaterialId.Masonry, 50);

    public Run Run { get; }

    public MaterialLayer Layer { get; }

    public Entity Wizard { get; }

    public WizardSystem Walk { get; }

    public Position At => Run.World.Get<Position>(Wizard);

    public static Cell Grass(int x, int y) => Cell.Bare(MaterialId.Grass, 50);

    public static TickInput Move(int x, int y) => new((sbyte)x, (sbyte)y, 0, 0, InputActions.None);

    public void Step(int ticks = 1, TickInput input = default)
    {
        for (var i = 0; i < ticks; i++)
        {
            Run.Step(_tick++, input);
            Layer.Step();
        }
    }

    public ulong Hash()
    {
        var hasher = new StateHasher();
        Run.HashState(hasher);
        Layer.HashState(hasher);
        return hasher.Value;
    }

    public void Dispose()
    {
        Run.Dispose();
        Layer.Dispose();
    }
}
