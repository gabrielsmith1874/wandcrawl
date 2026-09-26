namespace Wandcrawl.Core.Mods;

/// <summary>One registered definition, named by its <see cref="Id"/>.</summary>
public interface IDefinition
{
    NamespacedId Id { get; }
}

/// <summary>
/// A small typed handle to an entry of one Registry: its dense index. It is valid only with the
/// <see cref="Content"/> it came from and is never persisted; the Namespaced Id is.
/// </summary>
public interface IHandle<TSelf>
    where TSelf : struct, IHandle<TSelf>
{
    int Index { get; }

    static abstract TSelf At(int index);
}

/// <summary>What every Registry of a <see cref="Content"/> shares, whatever it holds.</summary>
public interface IRegistry
{
    /// <summary>What it holds, singular, as its messages name it.</summary>
    string Kind { get; }

    int Count { get; }

    /// <summary>Every entry's id, in index order.</summary>
    IEnumerable<NamespacedId> Ids { get; }

    /// <summary>The Mod registering now; entries it adds must carry its id. Set by the <see cref="ContentBuilder"/>.</summary>
    internal string? Registering { set; }

    internal void Freeze();
}

/// <summary>
/// The open list of one kind of content. Entries are indexed densely in Load Order, then in the
/// order each Mod registers them, so the base game's handles never move. A Mod may
/// <see cref="Replace"/> an entry, which keeps its index, or <see cref="Exclude"/> it from random
/// pools; entries are never removed. Once frozen it changes no more.
/// </summary>
public sealed class Registry<THandle, TDef>(string kind) : IRegistry
    where THandle : struct, IHandle<THandle>
    where TDef : class, IDefinition
{
    private readonly List<TDef> _all = [];
    private readonly List<bool> _excluded = [];
    private readonly Dictionary<NamespacedId, int> _index = [];
    private string? _registering;
    private bool _frozen;

    public string Kind => kind;

    public int Count => _all.Count;

    /// <summary>Every entry, in index order.</summary>
    public IReadOnlyList<TDef> All => _all;

    /// <summary>Every entry's handle, in index order.</summary>
    public IEnumerable<THandle> Handles => Enumerable.Range(0, _all.Count).Select(THandle.At);

    /// <summary>The entries random pools may draw, in index order.</summary>
    public IEnumerable<TDef> Included => _all.Where((_, i) => !_excluded[i]);

    public IEnumerable<NamespacedId> Ids => _all.Select(d => d.Id);

    string? IRegistry.Registering
    {
        set => _registering = value;
    }

    public TDef this[THandle handle] => _all[handle.Index];

    /// <summary>Adds <paramref name="definition"/> after every entry so far and gives its handle.</summary>
    public THandle Register(TDef definition)
    {
        EnsureOpen();
        var id = definition.Id;
        if (_registering is { } mod && id.Mod != mod)
        {
            throw new InvalidOperationException($"Mod '{mod}' cannot register {kind} '{id}': it registers only in its own namespace.");
        }

        if (!_index.TryAdd(id, _all.Count))
        {
            throw new InvalidOperationException($"{kind} '{id}' is already registered; Replace it instead.");
        }

        _all.Add(definition);
        _excluded.Add(false);
        return THandle.At(_all.Count - 1);
    }

    /// <summary>Puts <paramref name="definition"/> in place of the entry with its id, keeping that entry's index.</summary>
    public THandle Replace(TDef definition)
    {
        EnsureOpen();
        var index = IndexOf(definition.Id);
        _all[index] = definition;
        return THandle.At(index);
    }

    /// <summary>Keeps the entry <paramref name="id"/> out of random pools. It stays registered, so nothing referring to it breaks.</summary>
    public void Exclude(NamespacedId id)
    {
        EnsureOpen();
        _excluded[IndexOf(id)] = true;
    }

    public bool IsExcluded(THandle handle) => _excluded[handle.Index];

    public TDef Get(NamespacedId id) => _all[IndexOf(id)];

    public THandle HandleOf(NamespacedId id) => THandle.At(IndexOf(id));

    public bool TryGet(NamespacedId id, out THandle handle)
    {
        var found = _index.TryGetValue(id, out var index);
        handle = THandle.At(found ? index : 0);
        return found;
    }

    /// <summary>The entry a Profile or Charter <paramref name="key"/> (<see cref="NamespacedId.Key"/>) names; false for none.</summary>
    public bool TryFind(string? key, out THandle handle)
    {
        handle = default;
        return NamespacedId.TryParseKey(key, out var id) && TryGet(id, out handle);
    }

    /// <summary>The entry <paramref name="key"/> names, or null.</summary>
    public TDef? Find(string? key) => TryFind(key, out var handle) ? this[handle] : null;

    void IRegistry.Freeze() => _frozen = true;

    private int IndexOf(NamespacedId id) =>
        _index.TryGetValue(id, out var index) ? index : throw new KeyNotFoundException($"No {kind} '{id}' is registered.");

    private void EnsureOpen()
    {
        if (_frozen)
        {
            throw new InvalidOperationException($"The {kind} Registry is frozen: nothing registers once the Content is built.");
        }
    }
}
