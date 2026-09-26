using System.Globalization;
using Arch.Core;
using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Mods;

namespace Wandcrawl.Core.Simulation;

/// <summary>
/// The simulation state of one Run: the Arch world of Entities, the ordered systems, one Rng
/// stream per system and the Time Scale. Each tick runs every system once, in the order added.
/// Every component type on a live Entity must be registered so the State Hash covers it.
/// </summary>
public sealed class Run : IDisposable
{
    private readonly List<ISystem> _systems = [];
    private readonly List<(string Name, Rng Rng)> _streams = [];
    private readonly List<(Type Type, Action<StateHasher> Hash, Func<int> Count)> _components = [];
    private readonly HashSet<Type> _registered = [];
    private bool _started;

    public Run(ulong seed, Content content)
    {
        Seed = seed;
        Content = content;
        World = World.Create();
    }

    public ulong Seed { get; }

    /// <summary>The Registries this Run reads content from: the Content its scene was made with.</summary>
    public Content Content { get; }

    public World World { get; }

    /// <summary>Index of the tick being run, or of the last tick run.</summary>
    public long Tick { get; private set; }

    /// <summary>The Tick Input of the tick being run.</summary>
    public TickInput Input { get; private set; }

    public TimeScale TimeScale { get; set; } = TimeScale.Normal;

    public IReadOnlyList<ISystem> Systems => _systems;

    /// <summary>Appends a system to the tick order. The order is fixed once the first tick has run.</summary>
    public void Add(ISystem system)
    {
        if (_started)
        {
            throw new InvalidOperationException("Systems must be added before the first tick.");
        }

        _systems.Add(system);
    }

    /// <summary>Creates the Rng stream <paramref name="name"/> for this run's seed. Each name may be taken once.</summary>
    public Rng Stream(string name)
    {
        if (_streams.Exists(s => s.Name == name))
        {
            throw new InvalidOperationException($"Rng stream '{name}' is already taken; each system owns its own stream.");
        }

        var rng = Rng.Stream(Seed, name);
        _streams.Add((name, rng));
        return rng;
    }

    /// <summary>Includes component type <typeparamref name="T"/> in the State Hash and State Dump.</summary>
    public void Register<T>()
        where T : struct, IStateHashed
    {
        if (_registered.Add(typeof(T)))
        {
            _components.Add((typeof(T), HashComponents<T>, () => World.CountEntities(new QueryDescription().WithAll<T>())));
        }
    }

    public void Step(long tick, in TickInput input)
    {
        _started = true;
        Tick = tick;
        Input = input;
        foreach (var system in _systems)
        {
            system.Update(this);
        }
    }

    public void HashState(StateHasher hasher)
    {
        EnsureAllComponentsRegistered();
        hasher.Add(Seed);
        hasher.Add(TimeScale.Percent);
        foreach (var (name, rng) in _streams)
        {
            hasher.Add(name);
            rng.AddTo(hasher);
        }

        hasher.Add(World.Size);
        foreach (var component in _components)
        {
            component.Hash(hasher);
        }
    }

    public void DumpState(TextWriter writer)
    {
        writer.WriteLine($"time scale: {TimeScale}");
        writer.WriteLine(string.Create(CultureInfo.InvariantCulture, $"entities: {World.Size}"));
        foreach (var (type, _, count) in _components)
        {
            writer.WriteLine(string.Create(CultureInfo.InvariantCulture, $"component {type.Name}: {count()}"));
        }

        foreach (var (name, _) in _streams)
        {
            writer.WriteLine($"stream {name}");
        }
    }

    public void Dispose() => World.Destroy(World);

    private void HashComponents<T>(StateHasher hasher)
        where T : struct, IStateHashed
    {
        hasher.Add(typeof(T).FullName!);
        foreach (ref var chunk in World.Query(new QueryDescription().WithAll<T>()))
        {
            var entities = chunk.Entities;
            var components = chunk.GetSpan<T>();
            for (var i = 0; i < chunk.Count; i++)
            {
                hasher.Add(entities[i].Id);
                hasher.Add(entities[i].Version);
                components[i].AddTo(hasher);
            }
        }
    }

    private void EnsureAllComponentsRegistered()
    {
        foreach (var archetype in World.Archetypes.AsSpan())
        {
            if (archetype.EntityCount == 0)
            {
                continue;
            }

            foreach (var type in archetype.Signature.Components)
            {
                if (!_registered.Contains(type.Type))
                {
                    throw new InvalidOperationException(
                        $"Component {type.Type.FullName} is not registered with the run, so the State Hash would miss it. Call Run.Register<{type.Type.Name}>().");
                }
            }
        }
    }
}
