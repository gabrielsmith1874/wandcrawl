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
/// A Wand and its casting, by the draw rule of docs/design/vision.md (ADR 0009, ADR 0013, ADR 0017): its slots
/// (Capacity places of Projectiles, each with <see cref="MaxSockets"/> Socket slots of Modifiers, of which its
/// Projectile's Rank opens some, and a Payload Socket for each Socket's Trigger), the Rank of the Spell in each,
/// the Deck, Hand and Discard (places, Deck top first), its current Mana, the wait before it can cast again and
/// the Recharge Time modifiers gathered since it last recharged. Shuffle and Spread roll from its own Rng stream.
/// Simulation state: all of it is hashed.
/// </summary>
public sealed class Wand : IStateHashed
{
    /// <summary>Current Mana is held in 1/<see cref="ManaUnit"/> Mana, so Mana Charge Speed adds exactly per tick.</summary>
    public const int ManaUnit = 60;

    /// <summary>The most Sockets a place can have, however high its Projectile's Rank: as many as the Wand Editing Screen hangs under a gem.</summary>
    public const int MaxSockets = 4;

    /// <summary>The least a place costs, a percent of its Mana, however much its Modifiers' Mana Multipliers take off.</summary>
    public const int LeastCost = 10;

    private readonly List<int> _deck = [];
    private readonly List<int> _hand = [];
    private readonly List<int> _discard = [];
    private readonly List<RankedSpell> _spilled = [];
    private readonly Registry<SpellId, SpellDef> _spells;
    private readonly Rng _rng;
    private SpellId?[] _slots;
    private int[] _ranks;
    private IReadOnlyList<SpellId?> _places;
    private bool _wrapped;

    /// <param name="registry">Where each Spell is read from: the Content the Wand's scene was made with.</param>
    /// <param name="slots">
    /// The Spells by slot, null for an empty one: the places in Wand order, then each place's Sockets, then
    /// their Payload Sockets (<see cref="SocketSlot"/>, <see cref="PayloadSlot"/>). A shorter list leaves the rest empty.
    /// </param>
    /// <param name="ranks">The Rank of each slot's Spell; a shorter list or none leaves the rest at Rank 1.</param>
    public Wand(Registry<SpellId, SpellDef> registry, WandStats stats, IReadOnlyList<SpellId?> slots, Rng rng, IReadOnlyList<int>? ranks = null)
    {
        Validate(stats);
        Stats = stats;
        _spells = registry;
        _slots = new SpellId?[SlotCount(stats)];
        _ranks = new int[_slots.Length];
        ArgumentOutOfRangeException.ThrowIfGreaterThan(slots.Count, _slots.Length, nameof(slots));
        ranks ??= [];
        ArgumentOutOfRangeException.ThrowIfGreaterThan(ranks.Count, _slots.Length, nameof(ranks));
        for (var i = 0; i < slots.Count; i++)
        {
            _slots[i] = slots[i];
            var rank = i < ranks.Count ? ranks[i] : 1;
            _ranks[i] = slots[i] is null ? 0 : rank >= 1 ? rank : throw new ArgumentOutOfRangeException(nameof(ranks), $"Slot {i} cannot hold a Spell of Rank {rank}.");
        }

        for (var i = 0; i < slots.Count; i++)
        {
            if (slots[i] is { } spell && !Fits(i, spell, _ranks[i], i))
            {
                throw new ArgumentException($"Slot {i} cannot hold '{registry[spell].Id}' of Rank {_ranks[i]}.", nameof(slots));
            }
        }

        _places = new ArraySegment<SpellId?>(_slots, 0, stats.Capacity);
        _rng = rng;
        Mana = MaxMana;
        Refill();
    }

    public WandStats Stats { get; private set; }

    /// <summary>Every slot of the Wand; null where empty. See <see cref="KindOf"/>.</summary>
    public IReadOnlyList<SpellId?> Slots => _slots;

    /// <summary>The Rank of each slot's Spell, 0 where empty.</summary>
    public IReadOnlyList<int> Ranks => _ranks;

    /// <summary>Every place of the Wand, Capacity of them, in Wand order; null where empty. A place's slot is its index.</summary>
    public IReadOnlyList<SpellId?> Places => _places;

    /// <summary>The places whose Projectiles wait to be drawn, the top first.</summary>
    public IReadOnlyList<int> Deck => _deck;

    /// <summary>The places drawn by the cast in progress; empty between casts.</summary>
    public IReadOnlyList<int> Hand => _hand;

    /// <summary>The places cast, or skipped for want of Mana, since the Deck was last filled.</summary>
    public IReadOnlyList<int> Discard => _discard;

    /// <summary>The Spells the last <see cref="Combine"/> or <see cref="Take"/> took out of Sockets it closed, with their Payloads, for the scene to lay at the Wizard's feet.</summary>
    public IReadOnlyList<RankedSpell> Spilled => _spilled;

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

    /// <summary>How many slots a Wand of <paramref name="stats"/> has: its places, then <see cref="MaxSockets"/> Socket slots and as many Payload Sockets for each.</summary>
    public static int SlotCount(WandStats stats) => stats.Capacity * (1 + (2 * MaxSockets));

    /// <summary>The Rank of the Spell in <paramref name="slot"/>, 0 where empty.</summary>
    public int RankOf(int slot) => _ranks[slot];

    /// <summary>How many Sockets place <paramref name="place"/> has: the Wand Stat Sockets and one for each Rank of its Projectile above 1, at most <see cref="MaxSockets"/>.</summary>
    public int SocketsOf(int place) => SocketsWith(_ranks[place]);

    /// <summary>The slot of Socket <paramref name="socket"/> of place <paramref name="place"/>.</summary>
    public int SocketSlot(int place, int socket) => SocketSlot(Stats.Capacity, place, socket);

    /// <summary>The slot of the Payload Socket of Socket <paramref name="socket"/> of place <paramref name="place"/>.</summary>
    public int PayloadSlot(int place, int socket) => PayloadSlot(Stats.Capacity, place, socket);

    public SlotKind KindOf(int slot) =>
        slot < Stats.Capacity ? SlotKind.Place : slot < Stats.Capacity * (1 + MaxSockets) ? SlotKind.Socket : SlotKind.Payload;

    /// <summary>The place a slot belongs to.</summary>
    public int PlaceOf(int slot) => KindOf(slot) == SlotKind.Place ? slot : SocketOf(slot) / MaxSockets;

    /// <summary>Which Socket of its place a Socket or Payload Socket slot is, counted from 0.</summary>
    public int SocketIndex(int slot) => SocketOf(slot) % MaxSockets;

    /// <summary>The Socket slot a Payload Socket belongs to, or the slot itself for any other.</summary>
    public int OwnerOf(int slot) => KindOf(slot) == SlotKind.Payload ? slot - (Stats.Capacity * MaxSockets) : slot;

    /// <summary>
    /// Whether a slot can hold a Spell now: a Socket only among the <see cref="SocketsOf"/> its place has, a Payload
    /// Socket only while its Socket holds a Trigger.
    /// </summary>
    public bool IsOpen(int slot) => KindOf(slot) switch
    {
        SlotKind.Place => true,
        SlotKind.Socket => SocketIndex(slot) < SocketsOf(PlaceOf(slot)),
        _ => IsOpen(OwnerOf(slot)) && _slots[OwnerOf(slot)] is { } owner && _spells[owner].Trigger,
    };

    /// <summary>
    /// Whether <paramref name="slot"/> can hold <paramref name="spell"/> of <paramref name="rank"/> in place of what it holds: a
    /// Projectile in an open Payload Socket, or in a place whose Modifiers all support its Tags and whose Sockets holding
    /// one it keeps open; a Modifier in an open Socket whose Projectile it supports and whose place holds no other of its Family.
    /// </summary>
    public bool Fits(int slot, SpellId spell, int rank = 1) => Fits(slot, spell, rank, slot);

    /// <summary>Whether Modifier <paramref name="modifier"/> supports Projectile <paramref name="projectile"/>: whether it supports one of its Tags.</summary>
    public bool Supports(SpellId modifier, SpellId projectile)
    {
        var supports = _spells[modifier].Supports;
        return supports == SpellTags.Any || (supports & _spells[projectile].Tags) != 0;
    }

    /// <summary>
    /// What casting place <paramref name="place"/> costs, in 1/<see cref="ManaUnit"/> Mana: its Projectile's Mana and
    /// its Payloads' together, raised (or lowered) by its Modifiers' Mana Multipliers (<see cref="Multiplied"/>).
    /// </summary>
    public int Cost(int place)
    {
        if (_slots[place] is not { } id)
        {
            return 0;
        }

        var cost = _spells[id].Mana * ManaUnit;
        for (var s = 0; s < SocketsOf(place); s++)
        {
            if (_slots[PayloadSlot(place, s)] is { } payload)
            {
                cost += _spells[payload].Mana * ManaUnit;
            }
        }

        return Multiplied(place, cost);
    }

    /// <summary>What casting place <paramref name="place"/>'s Projectile bare costs, with no Modifier and no Payload: its own Mana.</summary>
    public int BareCost(int place) => _slots[place] is { } id ? _spells[id].Mana * ManaUnit : 0;

    /// <summary>
    /// <paramref name="mana"/> times one plus what place <paramref name="place"/>'s Modifiers' Mana Multipliers add at their
    /// Ranks together (ADR 0017), at least <see cref="LeastCost"/> percent of it, rounded toward zero.
    /// </summary>
    public int Multiplied(int place, int mana)
    {
        var percent = 100;
        for (var s = 0; s < SocketsOf(place); s++)
        {
            var slot = SocketSlot(place, s);
            if (_slots[slot] is { } modifier)
            {
                percent += _spells[modifier].ManaExtraAt(_ranks[slot]);
            }
        }

        return mana * Math.Max(LeastCost, percent) / 100;
    }

    /// <summary>
    /// One tick: Mana regains its charge, <paramref name="chargePercent"/> percent of the Mana Charge Speed, the wait
    /// runs down, then the Wand casts if <paramref name="held"/> and its wait has passed. Returns the cast, or null.
    /// </summary>
    public CastResult? Step(bool held, int chargePercent = 100)
    {
        Mana = Math.Min(Mana + (Stats.ManaChargeSpeed * chargePercent / 100), MaxMana);
        Wait = Math.Max(0, Wait - 1);
        Recharging &= Wait > 0;
        return held && Wait == 0 ? Cast() : null;
    }

    /// <summary>Gives back <paramref name="mana"/> whole Mana, up to the most the Wand holds.</summary>
    public void Restore(int mana) => Mana = Math.Min(Mana + (mana * ManaUnit), MaxMana);

    /// <summary>
    /// Casts now, whatever the wait: Spells per Cast draws, and one more for each draw a Multicast among the places
    /// drawn adds. A place is drawn at most once a cast, so the draws end.
    /// </summary>
    public CastResult Cast()
    {
        _wrapped = false;
        var fired = new List<CastProjectile>();
        var delay = 0;
        var draws = Stats.SpellsPerCast;
        for (var i = 0; i < draws; i++)
        {
            draws += Draw(fired, ref delay);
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

    /// <summary>
    /// Takes the Wand Stats <paramref name="stats"/> whole (ADR 0018): the slots are laid out again for its Capacity, which
    /// may only grow, every Spell and its Rank kept in its place, Socket and Payload Socket, and the Deck is filled again.
    /// </summary>
    public void Upgrade(WandStats stats)
    {
        Validate(stats);
        ArgumentOutOfRangeException.ThrowIfLessThan(stats.Capacity, Stats.Capacity, nameof(stats));
        ArgumentOutOfRangeException.ThrowIfLessThan(stats.Sockets, Stats.Sockets, nameof(stats));
        var (slots, ranks) = (new SpellId?[SlotCount(stats)], new int[SlotCount(stats)]);
        var (from, to) = (Stats.Capacity, stats.Capacity);
        for (var place = 0; place < from; place++)
        {
            (slots[place], ranks[place]) = (_slots[place], _ranks[place]);
            for (var s = 0; s < MaxSockets; s++)
            {
                (slots[SocketSlot(to, place, s)], ranks[SocketSlot(to, place, s)]) = (_slots[SocketSlot(from, place, s)], _ranks[SocketSlot(from, place, s)]);
                (slots[PayloadSlot(to, place, s)], ranks[PayloadSlot(to, place, s)]) = (_slots[PayloadSlot(from, place, s)], _ranks[PayloadSlot(from, place, s)]);
            }
        }

        (_slots, _ranks, Stats) = (slots, ranks, stats);
        _places = new ArraySegment<SpellId?>(_slots, 0, stats.Capacity);
        Mana = Math.Min(Mana, MaxMana);
        Refill();
    }

    /// <summary>Whether a Spell found could go into the Wand: an empty place for a Projectile, an empty Socket for a Modifier.</summary>
    public bool HasRoomFor(SpellId spell, int rank = 1) => RoomFor(spell, rank) >= 0;

    /// <summary>
    /// Puts <paramref name="spell"/> of <paramref name="rank"/> into the first empty place it fits (a Projectile) or the first
    /// empty Socket it fits of a place holding a Projectile, then of any place (a Modifier), and returns its slot, or -1 when there is no room.
    /// </summary>
    public int Put(SpellId spell, int rank = 1)
    {
        var slot = RoomFor(spell, rank);
        if (slot >= 0)
        {
            (_slots[slot], _ranks[slot]) = (spell, rank);
            Refill();
        }

        return slot;
    }

    /// <summary>
    /// Whether slots <paramref name="a"/> and <paramref name="b"/> can swap their Spells, either of which may be empty: two places
    /// swap whole; two Sockets when each Modifier fits the other; a place and a Payload Socket, or two Payload Sockets,
    /// when each Projectile fits the other and the place keeps open every Socket holding a Modifier.
    /// </summary>
    public bool CanSwap(int a, int b)
    {
        if (a == b || !IsOpen(a) || !IsOpen(b))
        {
            return false;
        }

        var (ka, kb) = (KindOf(a), KindOf(b));
        if (ka == SlotKind.Place && kb == SlotKind.Place)
        {
            return true;
        }

        if ((ka == SlotKind.Socket) != (kb == SlotKind.Socket))
        {
            return false;
        }

        return (_slots[a] is not { } x || Fits(b, x, _ranks[a], a)) && (_slots[b] is not { } y || Fits(a, y, _ranks[b], b))
            && (ka != SlotKind.Place || _slots[b] is not null || !Closes(a, 0))
            && (kb != SlotKind.Place || _slots[a] is not null || !Closes(b, 0));
    }

    /// <summary>
    /// Swaps the Spells of slots <paramref name="a"/> and <paramref name="b"/>, with their Ranks, when <see cref="CanSwap"/>.
    /// Two places swap whole, with their Sockets and Payloads; two Sockets swap with their Payloads. Returns whether it swapped.
    /// </summary>
    public bool Swap(int a, int b)
    {
        if (!CanSwap(a, b))
        {
            return false;
        }

        var changed = Exchange(a, b);
        if (KindOf(a) == SlotKind.Place && KindOf(b) == SlotKind.Place)
        {
            for (var s = 0; s < MaxSockets; s++)
            {
                changed |= Exchange(SocketSlot(a, s), SocketSlot(b, s));
                changed |= Exchange(PayloadSlot(a, s), PayloadSlot(b, s));
            }
        }
        else if (KindOf(a) == SlotKind.Socket && KindOf(b) == SlotKind.Socket)
        {
            changed |= Exchange(a + (Stats.Capacity * MaxSockets), b + (Stats.Capacity * MaxSockets));
        }

        if (changed)
        {
            Refill();
        }

        return true;
    }

    /// <summary>
    /// Whether the Spell in <paramref name="from"/> combines with the one in <paramref name="to"/> (ADR 0017): the same Spell at
    /// the same Rank, one that combines and is no Trigger (whose Payload would be left behind), both Modifiers in Sockets or
    /// both Projectiles in places or Payload Sockets.
    /// </summary>
    public bool CanCombine(int from, int to)
    {
        if (from == to || _slots[from] is not { } spell || _slots[to] != spell || _ranks[from] != _ranks[to] || !_spells[spell].Combines || _spells[spell].Trigger)
        {
            return false;
        }

        return (KindOf(from) == SlotKind.Socket) == (KindOf(to) == SlotKind.Socket);
    }

    /// <summary>
    /// Combines the Spell in <paramref name="from"/> with the same Spell of the same Rank in <paramref name="to"/>, when
    /// <see cref="CanCombine"/>: <paramref name="to"/> holds it at the next Rank and <paramref name="from"/> is emptied. A
    /// Projectile's place it came from keeps its Modifiers in the Sockets it still has; those in the Sockets it closes,
    /// with their Payloads, are <see cref="Spilled"/>. Returns whether they combined.
    /// </summary>
    public bool Combine(int from, int to)
    {
        _spilled.Clear();
        if (!CanCombine(from, to))
        {
            return false;
        }

        _ranks[to]++;
        (_slots[from], _ranks[from]) = (null, 0);
        if (KindOf(from) == SlotKind.Place)
        {
            Spill(from);
        }

        Refill();
        return true;
    }

    /// <summary>
    /// Empties <paramref name="slot"/> and returns what it held: its Spell and, for a Trigger, its Payload; for a place's Projectile,
    /// the Modifiers of the Sockets its Rank opened, with their Payloads, which it closes. The Modifiers in the place's own Sockets stay.
    /// </summary>
    public IReadOnlyList<RankedSpell> Take(int slot)
    {
        _spilled.Clear();
        if (_slots[slot] is not { } spell)
        {
            return [];
        }

        List<RankedSpell> taken = [new(spell, _ranks[slot])];
        (_slots[slot], _ranks[slot]) = (null, 0);
        var payload = slot + (Stats.Capacity * MaxSockets);
        if (KindOf(slot) == SlotKind.Socket && _slots[payload] is { } released)
        {
            taken.Add(new(released, _ranks[payload]));
            (_slots[payload], _ranks[payload]) = (null, 0);
        }
        else if (KindOf(slot) == SlotKind.Place)
        {
            Spill(slot);
            taken.AddRange(_spilled);
        }

        Refill();
        return taken;
    }

    public void AddTo(StateHasher hasher)
    {
        Stats.AddTo(hasher);
        for (var i = 0; i < _slots.Length; i++)
        {
            hasher.Add(_slots[i]?.Index ?? -1);
            hasher.Add(_ranks[i]);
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

    /// <summary>What place <paramref name="place"/> fires: its Projectile at its Rank with each of its Modifiers applied at theirs, in Socket order.</summary>
    public SupportedProjectile Supported(int place) => Supported(place, _slots[place]!.Value, _ranks[place]);

    /// <summary>Projectile <paramref name="projectile"/> at <paramref name="rank"/> with each Modifier of place <paramref name="place"/> applied in Socket order, as the place fires it or a Payload of it.</summary>
    public SupportedProjectile Supported(int place, SpellId projectile, int rank)
    {
        var spell = _spells[projectile];
        var supported = new SupportedProjectile(spell.ProjectileAt(rank), 1, spell.CastDelay, spell.RechargeTime, Stats.Spread + spell.Spread);
        for (var s = 0; s < SocketsOf(place); s++)
        {
            var slot = SocketSlot(place, s);
            if (_slots[slot] is { } id)
            {
                var (modifier, strength) = (_spells[id], _ranks[slot]);
                supported = new(
                    modifier.Modify?.Invoke(supported.Stats, strength) ?? supported.Stats,
                    supported.Copies + (modifier.ExtraProjectiles * strength),
                    supported.CastDelay + modifier.CastDelay,
                    supported.RechargeTime + modifier.RechargeTime,
                    supported.Spread + modifier.Spread);
            }
        }

        return supported;
    }

    /// <summary>What place <paramref name="place"/> fires bare, when the Wand cannot pay for its Modifiers: its Projectile at its Rank alone.</summary>
    public SupportedProjectile Bare(int place)
    {
        var spell = _spells[_slots[place]!.Value];
        return new(spell.ProjectileAt(_ranks[place]), 1, spell.CastDelay, spell.RechargeTime, Stats.Spread + spell.Spread);
    }

    private static int SocketSlot(int capacity, int place, int socket) => capacity + (place * MaxSockets) + socket;

    private static int PayloadSlot(int capacity, int place, int socket) => capacity + ((capacity + place) * MaxSockets) + socket;

    private static void Validate(WandStats stats)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(stats.SpellsPerCast, 1);
        ArgumentOutOfRangeException.ThrowIfNegative(stats.Sockets);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(stats.Sockets, MaxSockets);
    }

    /// <summary>How many Sockets a place has whose Projectile is of <paramref name="rank"/>, 0 for none.</summary>
    private int SocketsWith(int rank) => Math.Min(MaxSockets, Stats.Sockets + Math.Max(0, rank - 1));

    /// <summary>Whether a Projectile of <paramref name="rank"/> (0 for none) in place <paramref name="place"/> would close a Socket of it that holds a Modifier.</summary>
    private bool Closes(int place, int rank)
    {
        for (var s = SocketsWith(rank); s < MaxSockets; s++)
        {
            if (_slots[SocketSlot(place, s)] is not null)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Empties every Socket of place <paramref name="place"/> it no longer has, with their Payloads, into <see cref="Spilled"/>.</summary>
    private void Spill(int place)
    {
        for (var s = SocketsOf(place); s < MaxSockets; s++)
        {
            foreach (var slot in (int[])[SocketSlot(place, s), PayloadSlot(place, s)])
            {
                if (_slots[slot] is { } spell)
                {
                    _spilled.Add(new(spell, _ranks[slot]));
                    (_slots[slot], _ranks[slot]) = (null, 0);
                }
            }
        }
    }

    private int SocketOf(int slot) => (KindOf(slot) == SlotKind.Payload ? OwnerOf(slot) : slot) - Stats.Capacity;

    /// <summary>Whether <paramref name="slot"/> could hold <paramref name="spell"/> of <paramref name="rank"/> once <paramref name="leaving"/> (and the slot itself) is emptied.</summary>
    private bool Fits(int slot, SpellId spell, int rank, int leaving)
    {
        var def = _spells[spell];
        if (!IsOpen(slot) || (def.Kind == SpellKind.Modifier) != (KindOf(slot) == SlotKind.Socket))
        {
            return false;
        }

        if (def.Kind == SpellKind.Projectile)
        {
            if (KindOf(slot) == SlotKind.Payload)
            {
                return true;
            }

            for (var s = 0; s < MaxSockets; s++)
            {
                if (_slots[SocketSlot(slot, s)] is { } modifier && (s >= SocketsWith(rank) || !Supports(modifier, spell)))
                {
                    return false;
                }
            }

            return true;
        }

        var place = PlaceOf(slot);
        if (_slots[place] is { } projectile && !Supports(spell, projectile))
        {
            return false;
        }

        for (var s = 0; s < SocketsOf(place); s++)
        {
            var other = SocketSlot(place, s);
            if (other != slot && other != leaving && _slots[other] is { } held && _spells[held].FamilyId == def.FamilyId)
            {
                return false;
            }
        }

        return true;
    }

    private int RoomFor(SpellId spell, int rank)
    {
        if (_spells[spell].Kind == SpellKind.Projectile)
        {
            for (var place = 0; place < Stats.Capacity; place++)
            {
                if (_slots[place] is null && Fits(place, spell, rank))
                {
                    return place;
                }
            }

            return -1;
        }

        var any = -1;
        for (var place = 0; place < Stats.Capacity; place++)
        {
            for (var s = 0; s < SocketsOf(place); s++)
            {
                var slot = SocketSlot(place, s);
                if (_slots[slot] is null && Fits(slot, spell, rank))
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
        var changed = _slots[a] != _slots[b] || _ranks[a] != _ranks[b];
        (_slots[a], _slots[b]) = (_slots[b], _slots[a]);
        (_ranks[a], _ranks[b]) = (_ranks[b], _ranks[a]);
        return changed;
    }

    /// <summary>
    /// One draw: the top place of the Deck, fired whole when the Wand can pay for it, fired bare when it can pay only for its
    /// Projectile, skipped otherwise. Returns how many more draws its Modifiers add to the cast.
    /// </summary>
    private int Draw(List<CastProjectile> fired, ref int delay)
    {
        while (true)
        {
            if (_deck.Count == 0)
            {
                // Every Spell is in the Hand: the draw fails.
                if (_discard.Count == 0)
                {
                    return 0;
                }

                _discard.Sort();
                _deck.AddRange(_discard);
                _discard.Clear();
                Shuffle();
                _wrapped = true;
            }

            var place = _deck[0];
            _deck.RemoveAt(0);
            var (cost, bare) = (Cost(place), false);
            if (cost > Mana && BareCost(place) <= Mana)
            {
                (cost, bare) = (BareCost(place), true);
            }

            if (cost > Mana)
            {
                // Skipped. The draw goes on, unless that was the last Spell of the Deck.
                _discard.Add(place);
                if (_deck.Count == 0)
                {
                    return 0;
                }

                continue;
            }

            Mana = Math.Min(Mana - cost, MaxMana);
            _hand.Add(place);
            return Fire(place, bare, fired, ref delay);
        }
    }

    /// <summary>
    /// The copies of place <paramref name="place"/>'s supported Projectile, each carrying the Payloads of its Triggers
    /// and rolled its Spread, or of its bare Projectile alone. A Payload is supported by the place's Modifiers too. The
    /// Payloads' rolls come first, in Socket order, copy by copy. Returns the draws its Modifiers add to the cast.
    /// </summary>
    private int Fire(int place, bool bare, List<CastProjectile> fired, ref int delay)
    {
        var supported = bare ? Bare(place) : Supported(place);
        delay += supported.CastDelay;
        PendingRechargeTime += supported.RechargeTime;
        List<CastProjectile>? payload = null;
        var draws = 0;
        for (var s = 0; s < SocketsOf(place) && !bare; s++)
        {
            var socket = SocketSlot(place, s);
            if (_slots[socket] is not { } id)
            {
                continue;
            }

            draws += _spells[id].ExtraDraws * _ranks[socket];
            if (_spells[id].Trigger)
            {
                payload ??= [];
                var slot = PayloadSlot(place, s);
                if (_slots[slot] is { } releasedId)
                {
                    // The Modifiers' Cast Delay and Recharge Time already count once, with the place.
                    var released = Supported(place, releasedId, _ranks[slot]);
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

        return draws;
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
