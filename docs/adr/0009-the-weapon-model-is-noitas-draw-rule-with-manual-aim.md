# The weapon model is Noita's draw rule with manual aim

Status: accepted

## Context

Wandcrawl is a room-based twin-stick shooter, and Noita's wand system is its core: the player's power is the Wand and the order of the Spells in it.

Grimoire Aeterna, whose engine Wandcrawl is built on, rejected Noita's draw rule in its own ADR 0009, for two reasons of its own. Its owner wanted each Modifier to cost a step of the cycle, so that a stack of Modifiers traded cast rate for power. And its weapon cast and aimed on its own, so the player never chose when or where a cast went. Neither applies to a weapon the player aims and fires by hand. With manual fire, a Modifier that costs a cast is a shot the player asked for and did not get, and Noita's rule (a cast draws until it has its Projectiles, Modifiers riding along) is what makes every cast the player asks for produce something.

## Decision

- **Wands follow the draw rule in [vision.md](../design/vision.md) exactly:** Deck, Hand and Discard; Spells per Cast draws; a Modifier draws one more and applies to every Projectile of its group; a Multicast draws its count; a Trigger draws its Payload into a group of its own; unaffordable Spells are skipped; an empty Deck wraps; the Wand recharges after a cast that emptied its Deck or wrapped; Cast Delay and Recharge Time run together and the longer one holds. Where Noita's documented behavior does not settle a case, vision.md records the choice as "Decided for Wandcrawl".
- **The player aims and fires.** Aim comes from the mouse or the right stick, carried in the Tick Input as an integer angle. Holding the cast input casts whenever the Wand is ready. There is no auto-aim.
- **Wand evaluation is deterministic simulation code** ([ADR 0002](0002-strict-determinism.md)): integer math only, Cast Delay and Recharge Time in ticks, Mana in integer sixtieths so Mana Charge Speed adds exactly per tick, Spread in `Turns.Whole` angle units, and Shuffle and Spread rolls from the Wand's own seeded Rng stream.

## Considered Options

- **Grimoire Aeterna's slot cycle** (one Slot per step, Modifiers building up, no Mana): rejected. Its reasons came from an auto-casting weapon; with manual fire a Modifier step is a cast that fires nothing.
- **A conventional gun model** (magazine, reload, fixed projectile per shot): rejected. It loses the build depth that is the game's first pillar.
- **Noita's rule without Mana:** rejected. Mana is what makes an expensive Deck fire more slowly or skip, and a Wand's Mana and Mana Charge Speed are half of its identity.

## Consequences

- A Wand's state (its Deck, Hand and Discard order, current Mana, remaining wait, pending Recharge Time modifiers and its Rng stream) is simulation state, covered by the State Hash and reproduced by a Replay.
- A Trigger's Payload is drawn and paid for during the cast and carried by its Projectile until release, so Payload groups are simulation state too.
- The draw rule is one engine mechanism with a closed set of Spell kinds (Projectile, Modifier, Multicast, Trigger). Individual Spells are content in a Registry ([ADR 0008](0008-content-is-typed-data-in-open-registries-and-mods-register-namespaced-content.md)); a new kind of draw behavior is an engine change.
- The draw rule gets behavior tests before content: each numbered step and each "Decided for Wandcrawl" case of vision.md, and the worked examples cast by cast (fired Projectiles, Mana, waits, when the Wand recharges).
- The interface must show the Deck in order, where the next cast starts, current Mana and the Recharge, so a player can read what the next cast does.
