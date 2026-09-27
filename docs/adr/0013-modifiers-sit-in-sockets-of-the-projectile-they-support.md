# Modifiers sit in Sockets of the Projectile they support

Status: proposed

Amends [ADR 0009](0009-the-weapon-model-is-noitas-draw-rule-with-manual-aim.md) and supersedes [ADR 0011](0011-the-trigger-is-a-modifier-whose-payload-its-whole-group-carries.md). Adds no package and changes no layering.

## Context

Under ADR 0009 a Modifier is a Spell in the Deck: it is drawn, it draws one more Spell into its group, and it reaches every Projectile of that group. What a Modifier changes depends on where the draw happens to be, which a player has to trace cast by cast. The owner wants Modifiers to work as Path of Exile's support gems do instead: a Modifier is linked to one Projectile and changes only that Projectile, every time it is cast, and it raises the Projectile's Mana cost by a percentage.

The owner chose, in order: per-Spell Sockets (Path of Exile 2's model) over linked groups of places (Path of Exile 1's), Double Spell and the Trigger both becoming Modifiers, a percentage Mana Multiplier over a flat cost, and a Wand Editing Screen that draws the Wand as a carved staff with the Spells set in it as gems.

## Decision

- **The Spell kinds are two:** Projectile and Modifier. They stay a closed enum (ADR 0008). Multicast leaves the engine.
- **Every place of a Wand holds a Projectile and has Sockets.** How many Sockets each place has is a new Wand Stat, Sockets. A Socket holds one Modifier, which supports the Projectile of its place and nothing else.
- **Only Projectiles are drawn.** The Deck, Hand and Discard hold places, as before, and the draw rule of ADR 0009 is otherwise unchanged: Spells per Cast draws, skipping, wrapping, recharging, Cast Delay and Recharge Time running together. A drawn Projectile fires with its Modifiers applied, in Socket order.
- **A Modifier's Mana Multiplier is a percentage.** A Projectile's cost is its own Mana multiplied by the Mana Multiplier of each of its Modifiers in turn, in 1/60 Mana, rounded toward zero after each. A Projectile the Wand cannot afford with its Modifiers is skipped whole.
- **A Modifier's Cast Delay, Recharge Time and Spread add to its Projectile's**, as a Spell's always have.
- **Double Spell is a Modifier that adds a Projectile:** its Projectile fires one more copy of itself, each copy rolling its own Spread.
- **A Trigger is a Modifier with a Payload Socket of its own**, which holds one Projectile. Every copy of the supported Projectile carries that Payload and releases it where it hits. The Payload is paid for with its Projectile, at its own cost, which no Mana Multiplier raises; its Recharge Time counts, and its Cast Delay does not. No Modifier reaches a Payload, so a Payload never holds a Payload.
- **Modifiers travel with their Projectile.** Moving a Projectile to another place swaps the two places whole, Sockets and Payloads included. Taking a Projectile out leaves its Modifiers in the place's Sockets, for the next Projectile put there. A Trigger moved to another Socket takes its Payload with it, and a Trigger dropped from the Wand drops its Payload too.
- **A Spell found** goes to the first empty place (a Projectile) or to the first empty Socket of a place holding a Projectile, then of any place (a Modifier). A Wand with no room leaves it lying.
- Values stay deterministic simulation state (ADR 0002): the Mana Multiplier is an integer percent, and every Socket and Payload is hashed.

## Considered Options

- **Linked groups of places (Path of Exile 1).** Rejected by the owner: per-Spell Sockets say plainly which Projectile a Modifier changes.
- **Keep the Multicast in the Deck** and socket only the Trigger. Rejected by the owner.
- **A flat Mana cost per Modifier**, as before. Rejected by the owner in favor of the percentage.
- **Sockets that stay with the place** when a Projectile moves (Path of Exile 1's gear sockets). Rejected: reordering the Deck, the main edit, would then mean moving every Modifier by hand.

## Consequences

- The draw rule gets simpler: no draw sets off another, so a cast's draws are exactly its Spells per Cast, and Modifiers never cross between Projectiles.
- The worked examples, the draw rule's behavior tests and the Wand Editing Screen are rewritten for Sockets.
- The Deck strip of the HUD and the Wand Editing Screen show each Projectile with its Modifiers.
- Payloads nest one deep: a Payload's Projectile has no Sockets. A Trigger inside a Payload, as ADR 0011 allowed, is gone.
- `--deck` and `BaseSpells.Make` spell a place with its Modifiers as `spark-bolt+damage-plus+trigger/bouncing-burst`.
- A Replay recorded before this change that casts a Modifier, a Double Spell or a Trigger, or opens the Wand Editing Screen, diverges.
