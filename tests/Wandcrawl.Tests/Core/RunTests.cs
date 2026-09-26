using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Entities;
using Wandcrawl.Core.Mods;
using Wandcrawl.Core.Simulation;

namespace Wandcrawl.Tests.Core;

public class RunTests
{
    [Fact]
    public void Systems_run_once_per_tick_in_the_order_added()
    {
        using var run = new Run(1, Content.Base);
        var calls = new List<string>();
        run.Add(new Probe("move", calls));
        run.Add(new Probe("collide", calls));
        run.Add(new Probe("cleanup", calls));

        run.Step(0, default);
        run.Step(1, default);

        Assert.Equal(["move@0", "collide@0", "cleanup@0", "move@1", "collide@1", "cleanup@1"], calls);
    }

    [Fact]
    public void Systems_see_the_input_of_the_tick_being_run()
    {
        using var run = new Run(1, Content.Base);
        var seen = new List<TickInput>();
        run.Add(new Lambda(r => seen.Add(r.Input)));
        var input = new TickInput(1, 2, 3, 4, InputActions.PointerHeld);

        run.Step(0, input);

        Assert.Equal([input], seen);
    }

    [Fact]
    public void System_order_is_fixed_after_the_first_tick()
    {
        using var run = new Run(1, Content.Base);
        run.Step(0, default);

        Assert.Throws<InvalidOperationException>(() => run.Add(new Lambda(_ => { })));
    }

    [Fact]
    public void Each_stream_name_can_be_taken_once_and_matches_the_seeded_stream()
    {
        using var run = new Run(42, Content.Base);
        var rng = run.Stream("spawn");

        Assert.Throws<InvalidOperationException>(() => run.Stream("spawn"));
        Assert.Equal(Rng.Stream(42, "spawn").NextUInt64(), rng.NextUInt64());
    }

    [Fact]
    public void State_hash_changes_with_component_values_rng_draws_time_scale_and_entities()
    {
        using var run = new Run(1, Content.Base);
        run.Register<Position>();
        var entity = run.World.Create(new Position(1, 2));
        var rng = run.Stream("spawn");
        var hashes = new List<ulong> { Hash(run) };

        run.World.Get<Position>(entity) = new Position(1, 3);
        hashes.Add(Hash(run));
        rng.NextUInt64();
        hashes.Add(Hash(run));
        run.TimeScale = TimeScale.Slowed;
        hashes.Add(Hash(run));
        run.World.Create(new Position(1, 3));
        hashes.Add(Hash(run));

        Assert.Equal(hashes.Count, hashes.Distinct().Count());
    }

    [Fact]
    public void Identical_runs_hash_identically()
    {
        using var a = Populated(7);
        using var b = Populated(7);

        Assert.Equal(Hash(a), Hash(b));
    }

    [Fact]
    public void Hashing_fails_for_a_live_component_type_that_is_not_registered()
    {
        using var run = new Run(1, Content.Base);
        run.Register<Position>();
        run.World.Create(new Position(0, 0), new Velocity(1, 1));

        var error = Assert.Throws<InvalidOperationException>(() => Hash(run));
        Assert.Contains(nameof(Velocity), error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Registering_twice_hashes_the_component_once()
    {
        using var once = new Run(1, Content.Base);
        once.Register<Position>();
        using var twice = new Run(1, Content.Base);
        twice.Register<Position>();
        twice.Register<Position>();

        Assert.Equal(Hash(once), Hash(twice));
    }

    [Fact]
    public void State_dump_lists_entity_and_component_counts()
    {
        using var run = Populated(3);
        using var writer = new StringWriter();

        run.DumpState(writer);

        var text = writer.ToString();
        Assert.Contains("entities: 3", text, StringComparison.Ordinal);
        Assert.Contains("component Velocity: 2", text, StringComparison.Ordinal);
        Assert.Contains("stream spawn", text, StringComparison.Ordinal);
    }

    private static Run Populated(ulong seed)
    {
        var run = new Run(seed, Content.Base);
        run.Register<Position>();
        run.Register<Velocity>();
        var rng = run.Stream("spawn");
        run.World.Create(new Position(rng.NextInt(100), 0));
        run.World.Create(new Position(rng.NextInt(100), 0), new Velocity(1, 0));
        run.World.Create(new Position(rng.NextInt(100), 0), new Velocity(0, 1));
        return run;
    }

    private static ulong Hash(Run run)
    {
        var hasher = new StateHasher();
        run.HashState(hasher);
        return hasher.Value;
    }

    private sealed class Probe(string name, List<string> calls) : ISystem
    {
        public void Update(Run run) => calls.Add($"{name}@{run.Tick}");
    }

    private sealed class Lambda(Action<Run> update) : ISystem
    {
        public void Update(Run run) => update(run);
    }
}
