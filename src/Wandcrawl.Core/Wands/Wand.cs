using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Mods;

namespace Wandcrawl.Core.Wands;

/// <summary>What a slot of a Wand holds: a Projectile in a place, a Modifier in a Socket, or a Projectile in a Trigger's Payload Socket.</summary>
public enum SlotKind : byte
{
    Place,
    Socket,
    Payload,
}

/// <summary>
/// A Wand and its casting, by the draw rule of docs/design/vision.md (ADR 0009, ADR 0013): its slots
/// (Capacity places of Projectiles, each with its Sockets of Modifiers and a Payload Socket for each
/// Socket's Trigger), the Deck, Hand and Discard (places, Deck top first), its current Mana, the wait
/// before it can cast again and the Recharge Time modifiers gathered since it last recharged. Shuffle
/// and Spread roll from its own Rng stream. Simulation state: all of it is hashed.
/// </summary>
public sealed class Wand : IStateHashed
{
    /// <summary>Current Mana is held in 1/<see cref="ManaUnit"/> Mana, so Mana Charge Speed adds exactly per tick.</summary>
    public const int ManaUnit = 60;

    private readonly SpellId?[] _slots;
    private readonly IReadOnlyList<SpellId?> _places;
    private readonly List<int> _deck = [];
    private readonly List<int> _hand = [];
    private readonly List<int> _discard = [];
    private readonly Registry<SpellId, SpellDef> _spells;
    private readonly Rng _rng;
    private bool _wrapped;

    /// <param name="registry">Where each Spell is read from: the Content the Wand's scene was made with.</param>
    /// <param name="slots">
    /// The Spells by slot, null for an empty one: the places in Wand order, then each place's Sockets, then
    /// their Payload Sockets (<see cref="SocketSlot"/>, <see cref="PayloadSlot"/>). A shorter list leaves the rest empty.
    /// </param>
    public Wand(Registry<SpellId, SpellDef> registry, WandStats stats, IReadOnlyList<SpellId?> slots, Rng rng)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(stats.SpellsPerCast, 1);
        ArgumentOutOfRangeException.ThrowIfNegative(stats.Sockets);
        Stats = stats;
        _spells = registry;
        _slots = new SpellId?[stats.Capacity * (1 + (2 * stats.Sockets))];
        ArgumentOutOfRangeException.ThrowIfGreaterThan(slots.Count, _slots.Length, nameof(slots));
        for (var i = 0; i < slots.Count; i++)
        {
            _slots[i] = slots[i];
        }

        for (var i = 0; i < slots.Count; i++)
        {
            if (slots[i] is { } spell && !Fits(i, spell))
            {
                throw new ArgumentException($"Slot {i} cannot hold '{registry[spell].Id}'.", nameof(slots));
            }
        }

        _places = new ArraySegment<SpellId?>(_slots, 0, stats.Capacity);
        _rng = rng;
        Mana = MaxMana;
        Refill();
    }

    public WandStats Stats { get; }

    /// <summary>Every slot of the Wand; null where empty. See <see cref="KindOf"/>.</summary>
    public IReadOnlyList<SpellId?> Slots => _slots;

    /// <summary>Every place of the Wand, Capacity of them, in Wand order; null where empty. A place's slot is its index.</summary>
    public IReadOnlyList<SpellId?> Places => _places;

    /// <summary>The places whose Projectiles wait to be drawn, the top first.</summary>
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

    /// <summary>The slot of Socket <paramref name="socket"/> of place <paramref name="place"/>.</summary>
    public int SocketSlot(int place, int socket) => Stats.Capacity + (place * Stats.Sockets) + socket;

    /// <summary>The slot of the Payload Socket of Socket <paramref name="socket"/> of place <paramref name="place"/>.</summary>
    public int PayloadSlot(int place, int socket) => Stats.Capacity + ((Stats.Capacity + place) * Stats.Sockets) + socket;

    public SlotKind KindOf(int slot) =>
        slot < Stats.Capacity ? SlotKind.Place : slot < Stats.Capacity * (1 + Stats.Sockets) ? SlotKind.Socket : SlotKind.Payload;

    /// <summary>The place a slot belongs to.</summary>
    public int PlaceOf(int slot) => KindOf(slot) == SlotKind.Place ? slot : SocketOf(slot) / Math.Max(1, Stats.Sockets);

    /// <summary>The Socket slot a Payload Socket belongs to, or the slot itself for any other.</summary>
    public int OwnerOf(int slot) => KindOf(slot) == SlotKind.Payload ? slot - (Stats.Capacity * Stats.Sockets) : slot;

    /// <summary>Whether a slot can hold a Spell now: a Payload Socket only while its Socket holds a Trigger.</summary>
    public bool IsOpen(int slot) => KindOf(slot) != SlotKind.Payload || (_slots[OwnerOf(slot)] is { } owner && _spells[owner].Trigger);

    /// <summary>
    /// Whether <paramref name="slot"/> can hold <paramref name="spell"/> in place of what it holds: a Projectile in a place or an
    /// open Payload Socket, a Modifier in a Socket whose place holds no other Modifier of its Family.
    /// </summary>
    public bool Fits(int slot, SpellId spell) => Fits(slot, spell, slot);

    /// <summary>
    /// What casting place <paramref name="place"/> costs, in 1/<see cref="ManaUnit"/> Mana: its Projectile's Mana and
    /// its Payloads' together, times each of its Modifiers' Mana Multiplier in turn, rounded toward zero each time.
    /// </summary>
    public int Cost(int place)
    {
        if (_slots[place] is not { } id)
        {
            return 0;
        }

        var cost = _spells[id].Mana * ManaUnit;
        for (var s = 0; s < Stats.Sockets; s++)
        {
            if (_slots[PayloadSlot(place, s)] is { } payload)
            {
                cost += _spells[payload].Mana * ManaUnit;
            }
        }

        return Multiplied(place, cost);
    }

    /// <summary><paramref name="mana"/> times each Mana Multiplier of place <paramref name="place"/>'s Modifiers in turn, rounded toward zero each time.</summary>
    public int Multiplied(int place, int mana)
    {
        for (var s = 0; s < Stats.Sockets; s++)
        {
            if (_slots[SocketSlot(place, s)] is { } modifier)
            {
                mana = mana * _spells[modifier].ManaMultiplier / 100;
            }
        }

        return mana;
    }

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
        var fired = new List<CastProjectile>();
        var delay = 0;
        for (var i = 0; i < Stats.SpellsPerCast; i++)
        {
            Draw(fired, ref delay);
        }

        var castDelay = Math.Max(1, Stats.CastDelay + delay);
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
        return new CastResult(fired, castDelay, recharge, wait);
    }

    /// <summary>Whether a Spell found could go into the Wand: an empty place for a Projectile, an empty Socket for a Modifier.</summary>
    public bool HasRoomFor(SpellId spell) => RoomFor(spell) >= 0;

    /// <summary>
    /// Puts <paramref name="spell"/> into the first empty place (a Projectile) or the first empty Socket of a place
    /// holding a Projectile, then of any place (a Modifier), and returns its slot, or -1 when there is no room.
    /// </summary>
    public int Put(SpellId spell)
    {
        var slot = RoomFor(spell);
        if (slot >= 0)
        {
            _slots[slot] = spell;
            Refill();
        }

        return slot;
    }

    /// <summary>
    /// Swaps the Spells of slots <paramref name="a"/> and <paramref name="b"/>, either of which may be empty, when each
    /// fits where it goes. Two places swap whole, with their Sockets and Payloads; two Sockets swap with their Payloads.
    /// Returns whether it swapped.
    /// </summary>
    public bool Swap(int a, int b)
    {
        if (a == b || (_slots[a] is { } x && !Fits(b, x, a)) || (_slots[b] is { } y && !Fits(a, y, b)))
        {
            return false;
        }

        var changed = Exchange(a, b);
        if (KindOf(a) == SlotKind.Place && KindOf(b) == SlotKind.Place)
        {
            for (var s = 0; s < Stats.Sockets; s++)
            {
                changed |= Exchange(SocketSlot(a, s), SocketSlot(b, s));
                changed |= Exchange(PayloadSlot(a, s), PayloadSlot(b, s));
            }
        }
        else if (KindOf(a) == SlotKind.Socket && KindOf(b) == SlotKind.Socket)
        {
            changed |= Exchange(a + (Stats.Capacity * Stats.Sockets), b + (Stats.Capacity * Stats.Sockets));
        }

        if (changed)
        {
            Refill();
        }

        return true;
    }

    /// <summary>
    /// Combines the Modifier in Socket <paramref name="from"/> with the same Modifier in Socket <paramref name="to"/>: <paramref name="to"/>
    /// then holds the Modifier two of them combine into, of its Family, and <paramref name="from"/> is empty. A Trigger never combines, so no
    /// Payload is left behind. Returns whether they combined.
    /// </summary>
    public bool Combine(int from, int to)
    {
        if (from == to || KindOf(from) != SlotKind.Socket || _slots[from] is not { } spell || _slots[to] != spell || _spells[spell].Trigger
            || _spells[spell].CombinesInto is not { } into || !_spells.TryGet(into, out var combined)
            || _spells[combined].Kind != SpellKind.Modifier || _spells[combined].FamilyId != _spells[spell].FamilyId)
        {
            return false;
        }

        (_slots[to], _slots[from]) = (combined, null);
        Refill();
        return true;
    }

    /// <summary>Empties <paramref name="slot"/> and returns what it held: its Spell and, for a Trigger, its Payload. A place's Modifiers stay.</summary>
    public IReadOnlyList<SpellId> Take(int slot)
    {
        if (_slots[slot] is not { } spell)
        {
            return [];
        }

        List<SpellId> taken = [spell];
        _slots[slot] = null;
        if (KindOf(slot) == SlotKind.Socket && _slots[slot + (Stats.Capacity * Stats.Sockets)] is { } payload)
        {
            taken.Add(payload);
            _slots[slot + (Stats.Capacity * Stats.Sockets)] = null;
        }

        Refill();
        return taken;
    }

    public void AddTo(StateHasher hasher)
    {
        Stats.AddTo(hasher);
        foreach (var slot in _slots)
        {
            hasher.Add(slot?.Index ?? -1);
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

    private int SocketOf(int slot) => (KindOf(slot) == SlotKind.Payload ? OwnerOf(slot) : slot) - Stats.Capacity;

    /// <summary>Whether <paramref name="slot"/> could hold <paramref name="spell"/> once <paramref name="leaving"/> (and the slot itself) is emptied.</summary>
    private bool Fits(int slot, SpellId spell, int leaving)
    {
        var def = _spells[spell];
        if (!IsOpen(slot) || (def.Kind == SpellKind.Modifier) != (KindOf(slot) == SlotKind.Socket))
        {
            return false;
        }

        if (def.Kind == SpellKind.Projectile)
        {
            return true;
        }

        var place = PlaceOf(slot);
        for (var s = 0; s < Stats.Sockets; s++)
        {
            var other = SocketSlot(place, s);
            if (other != slot && other != leaving && _slots[other] is { } held && _spells[held].FamilyId == def.FamilyId)
            {
                return false;
            }
        }

        return true;
    }

    private int RoomFor(SpellId spell)
    {
        if (_spells[spell].Kind == SpellKind.Projectile)
        {
            return Array.IndexOf(_slots, null, 0, Stats.Capacity);
        }

        var any = -1;
        for (var place = 0; place < Stats.Capacity; place++)
        {
            for (var s = 0; s < Stats.Sockets; s++)
            {
                var slot = SocketSlot(place, s);
                if (_slots[slot] is null && Fits(slot, spell))
                {
                    if (_slots[place] is not null)
                    {
                        return slot;
                    }

                    any = any < 0 ? slot : any;
                }
            }
        }

        return any;
    }

    private bool Exchange(int a, int b)
    {
        var changed = _slots[a] != _slots[b];
        (_slots[a], _slots[b]) = (_slots[b], _slots[a]);
        return changed;
    }

    /// <summary>One draw: the top place of the Deck, skipped when the Wand cannot pay for it, fired otherwise.</summary>
    private void Draw(List<CastProjectile> fired, ref int delay)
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
            var cost = Cost(place);
            if (cost > Mana)
            {
                // Skipped. The draw goes on, unless that was the last Spell of the Deck.
                _discard.Add(place);
                if (_deck.Count == 0)
                {
                    return;
                }

                continue;
            }

            Mana = Math.Min(Mana - cost, MaxMana);
            _hand.Add(place);
            Fire(place, fired, ref delay);
            return;
        }
    }

    /// <summary>What place <paramref name="place"/> fires: its Projectile with each of its Modifiers applied in Socket order.</summary>
    public SupportedProjectile Supported(int place) => Supported(place, _slots[place]!.Value);

    /// <summary>Projectile <paramref name="projectile"/> with each Modifier of place <paramref name="place"/> applied in Socket order, as the place fires it or a Payload of it.</summary>
    public SupportedProjectile Supported(int place, SpellId projectile)
    {
        var spell = _spells[projectile];
        var supported = new SupportedProjectile(spell.Projectile, 1, spell.CastDelay, spell.RechargeTime, Stats.Spread + spell.Spread);
        for (var s = 0; s < Stats.Sockets; s++)
        {
            if (_slots[SocketSlot(place, s)] is { } id)
            {
                var modifier = _spells[id];
                supported = new(
                    modifier.Modify?.Invoke(supported.Stats) ?? supported.Stats,
                    supported.Copies + modifier.ExtraProjectiles,
                    supported.CastDelay + modifier.CastDelay,
                    supported.RechargeTime + modifier.RechargeTime,
                    supported.Spread + modifier.Spread);
            }
        }

        return supported;
    }

    /// <summary>
    /// The copies of place <paramref name="place"/>'s supported Projectile, each carrying the Payloads of its Triggers
    /// and rolled its Spread. A Payload is supported by the place's Modifiers too. The Payloads' rolls come first, in
    /// Socket order, copy by copy.
    /// </summary>
    private void Fire(int place, List<CastProjectile> fired, ref int delay)
    {
        var supported = Supported(place);
        delay += supported.CastDelay;
        PendingRechargeTime += supported.RechargeTime;
        List<CastProjectile>? payload = null;
        for (var s = 0; s < Stats.Sockets; s++)
        {
            if (_slots[SocketSlot(place, s)] is { } id && _spells[id].Trigger)
            {
                payload ??= [];
                if (_slots[PayloadSlot(place, s)] is { } releasedId)
                {
                    // The Modifiers' Cast Delay and Recharge Time already count once, with the place.
                    var released = Supported(place, releasedId);
                    PendingRechargeTime += _spells[releasedId].RechargeTime;
                    for (var i = 0; i < released.Copies; i++)
                    {
                        payload.Add(new CastProjectile(releasedId, released.Stats, Roll(released.Spread), null));
                    }
                }
            }
        }

        for (var i = 0; i < supported.Copies; i++)
        {
            fired.Add(new CastProjectile(_slots[place]!.Value, supported.Stats, Roll(supported.Spread), payload));
        }
    }

    /// <summary>An angle off the aim within <paramref name="spread"/> either way; no roll when it is not above zero.</summary>
    private int Roll(int spread) => spread > 0 ? _rng.NextInt(-spread, spread + 1) : 0;

    /// <summary>Every Projectile back into the Deck in Wand order, shuffled on a Shuffle Wand. Edits call it too: they come between casts, when the Hand is empty.</summary>
    private void Refill()
    {
        _deck.Clear();
        _discard.Clear();
        for (var i = 0; i < Stats.Capacity; i++)
        {
            if (_slots[i] is not null)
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
}
