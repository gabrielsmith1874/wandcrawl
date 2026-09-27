using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Mods;

namespace Wandcrawl.Core.Wands;

/// <summary>
/// A Wand and its casting, by Noita's draw rule exactly as docs/design/vision.md sets it out (ADR 0009):
/// its places of Spells, the Deck, Hand and Discard (places, Deck top first), its current Mana, the
/// wait before it can cast again and the Recharge Time modifiers gathered since it last recharged.
/// Shuffle and Spread roll from its own Rng stream. Simulation state: all of it is hashed.
/// </summary>
public sealed class Wand : IStateHashed
{
    /// <summary>Current Mana is held in 1/<see cref="ManaUnit"/> Mana, so Mana Charge Speed adds exactly per tick.</summary>
    public const int ManaUnit = 60;

    private readonly SpellId?[] _places;
    private readonly List<int> _deck = [];
    private readonly List<int> _hand = [];
    private readonly List<int> _discard = [];
    private readonly Registry<SpellId, SpellDef> _spells;
    private readonly Rng _rng;
    private bool _wrapped;

    /// <param name="registry">Where each Spell is read from: the Content the Wand's scene was made with.</param>
    /// <param name="spells">The Spells in Wand order; null is an empty place. At most Capacity of them.</param>
    public Wand(Registry<SpellId, SpellDef> registry, WandStats stats, IReadOnlyList<SpellId?> spells, Rng rng)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(stats.SpellsPerCast, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(spells.Count, stats.Capacity, nameof(spells));
        Stats = stats;
        _places = new SpellId?[stats.Capacity];
        for (var i = 0; i < spells.Count; i++)
        {
            _places[i] = spells[i];
        }

        _spells = registry;
        _rng = rng;
        Mana = MaxMana;
        Refill();
    }

    public WandStats Stats { get; }

    /// <summary>Every place of the Wand, Capacity of them, in Wand order; null where empty.</summary>
    public IReadOnlyList<SpellId?> Places => _places;

    /// <summary>The places whose Spells wait to be drawn, the top first.</summary>
    public IReadOnlyList<int> Deck => _deck;

    /// <summary>The places drawn by the cast in progress; empty between casts.</summary>
    public IReadOnlyList<int> Hand => _hand;

    /// <summary>The places cast, or skipped for want of Mana, since the Deck was last filled.</summary>
    public IReadOnlyList<int> Discard => _discard;

    /// <summary>Current Mana, in 1/<see cref="ManaUnit"/> Mana.</summary>
    public int Mana { get; private set; }

    public int MaxMana => Stats.Mana * ManaUnit;

    /// <summary>Ticks left before the Wand can cast again.</summary>
    public int Wait { get; private set; }

    /// <summary>The whole of the wait the last cast set, for the interface.</summary>
    public int WaitLength { get; private set; }

    /// <summary>Whether the wait running is a recharge.</summary>
    public bool Recharging { get; private set; }

    /// <summary>The Recharge Time modifiers of every Spell cast since the last recharge.</summary>
    public int PendingRechargeTime { get; private set; }

    /// <summary>
    /// One tick: Mana regains its charge, the wait runs down, then the Wand casts if <paramref name="held"/>
    /// and its wait has passed. Returns the cast, or null.
    /// </summary>
    public CastResult? Step(bool held)
    {
        Mana = Math.Min(Mana + Stats.ManaChargeSpeed, MaxMana);
        Wait = Math.Max(0, Wait - 1);
        Recharging &= Wait > 0;
        return held && Wait == 0 ? Cast() : null;
    }

    /// <summary>Casts now, whatever the wait.</summary>
    public CastResult Cast()
    {
        _wrapped = false;
        var main = new Group();
        for (var i = 0; i < Stats.SpellsPerCast; i++)
        {
            Draw(main);
        }

        var projectiles = Release(main);
        var castDelay = Math.Max(1, Stats.CastDelay + main.CastDelay);
        _discard.AddRange(_hand);
        _hand.Clear();
        var recharge = _deck.Count == 0 || _wrapped;
        var wait = castDelay;
        if (recharge)
        {
            wait = Math.Max(castDelay, Math.Max(0, Stats.RechargeTime + PendingRechargeTime));
            PendingRechargeTime = 0;
            Refill();
        }

        (Wait, WaitLength, Recharging) = (wait, wait, recharge);
        return new CastResult(projectiles, castDelay, recharge, wait);
    }

    /// <summary>Whether every place holds a Spell.</summary>
    public bool IsFull => Array.IndexOf(_places, null) < 0;

    /// <summary>Puts <paramref name="spell"/> into the first empty place and returns it, or -1 when the Wand is full.</summary>
    public int Put(SpellId spell)
    {
        var place = Array.IndexOf(_places, null);
        if (place >= 0)
        {
            _places[place] = spell;
            Refill();
        }

        return place;
    }

    /// <summary>Swaps the Spells of places <paramref name="a"/> and <paramref name="b"/>, either of which may be empty.</summary>
    public void Swap(int a, int b)
    {
        if (_places[a] != _places[b])
        {
            (_places[a], _places[b]) = (_places[b], _places[a]);
            Refill();
        }
    }

    /// <summary>Empties place <paramref name="place"/> and returns the Spell it held, or null when it was empty.</summary>
    public SpellId? Take(int place)
    {
        var spell = _places[place];
        if (spell is not null)
        {
            _places[place] = null;
            Refill();
        }

        return spell;
    }

    public void AddTo(StateHasher hasher)
    {
        Stats.AddTo(hasher);
        foreach (var place in _places)
        {
            hasher.Add(place?.Index ?? -1);
        }

        foreach (var pile in (List<int>[])[_deck, _hand, _discard])
        {
            hasher.Add(pile.Count);
            foreach (var place in pile)
            {
                hasher.Add(place);
            }
        }

        hasher.Add(Mana);
        hasher.Add(Wait);
        hasher.Add(WaitLength);
        hasher.Add(Recharging ? 1 : 0);
        hasher.Add(PendingRechargeTime);
        _rng.AddTo(hasher);
    }

    /// <summary>One draw into <paramref name="group"/>, with everything the Spell drawn sets off.</summary>
    private void Draw(Group group)
    {
        while (true)
        {
            if (_deck.Count == 0)
            {
                // Every Spell is in the Hand: the draw fails.
                if (_discard.Count == 0)
                {
                    return;
                }

                _discard.Sort();
                _deck.AddRange(_discard);
                _discard.Clear();
                Shuffle();
                _wrapped = true;
            }

            var place = _deck[0];
            _deck.RemoveAt(0);
            var spell = _spells[_places[place]!.Value];
            if (spell.Mana * ManaUnit > Mana)
            {
                // Skipped. The draw goes on, unless that was the last Spell of the Deck.
                _discard.Add(place);
                if (_deck.Count == 0)
                {
                    return;
                }

                continue;
            }

            Mana = Math.Min(Mana - (spell.Mana * ManaUnit), MaxMana);
            _hand.Add(place);
            PendingRechargeTime += spell.RechargeTime;
            group.CastDelay += spell.CastDelay;
            group.Spread += spell.Spread;
            var id = _places[place]!.Value;
            switch (spell.Kind)
            {
                case SpellKind.Projectile:
                    group.Projectiles.Add(id);
                    break;
                case SpellKind.Modifier:
                    group.Modifiers.Add(spell);
                    Draw(group);
                    if (spell.Trigger)
                    {
                        group.Payload ??= new Group();
                        Draw(group.Payload);
                    }

                    break;
                case SpellKind.Multicast:
                    for (var i = 0; i < spell.Draws; i++)
                    {
                        Draw(group);
                    }

                    break;
            }

            return;
        }
    }

    /// <summary>
    /// The Projectiles of <paramref name="group"/>, each changed by every Modifier of the group, carrying the group's
    /// Payload and rolled its Spread. The Payload's rolls come first.
    /// </summary>
    private List<CastProjectile> Release(Group group)
    {
        var payload = group.Payload is null ? null : Release(group.Payload);
        var spread = Math.Max(0, Stats.Spread + group.Spread);
        var released = new List<CastProjectile>(group.Projectiles.Count);
        foreach (var id in group.Projectiles)
        {
            var stats = _spells[id].Projectile;
            foreach (var modifier in group.Modifiers)
            {
                stats = modifier.Modify?.Invoke(stats) ?? stats;
            }

            var offset = spread > 0 ? _rng.NextInt(-spread, spread + 1) : 0;
            released.Add(new CastProjectile(id, stats, offset, payload));
        }

        return released;
    }

    /// <summary>Every Spell back into the Deck in Wand order, shuffled on a Shuffle Wand. Edits call it too: they come between casts, when the Hand is empty.</summary>
    private void Refill()
    {
        _deck.Clear();
        _discard.Clear();
        for (var i = 0; i < _places.Length; i++)
        {
            if (_places[i] is not null)
            {
                _deck.Add(i);
            }
        }

        Shuffle();
    }

    private void Shuffle()
    {
        if (!Stats.Shuffle)
        {
            return;
        }

        for (var i = _deck.Count - 1; i > 0; i--)
        {
            var j = _rng.NextInt(i + 1);
            (_deck[i], _deck[j]) = (_deck[j], _deck[i]);
        }
    }

    /// <summary>A group of a cast in progress: the main group or a Payload, and the Payload its Trigger Modifiers drew.</summary>
    private sealed class Group
    {
        public List<SpellId> Projectiles { get; } = [];

        public Group? Payload { get; set; }

        public List<SpellDef> Modifiers { get; } = [];

        public int CastDelay { get; set; }

        public int Spread { get; set; }
    }
}
