# Two of a Projectile combine and grow its place by a Socket

Status: proposed

Amends [ADR 0013](0013-modifiers-sit-in-sockets-of-the-projectile-they-support.md) and [ADR 0015](0015-a-projectile-holds-one-modifier-of-each-family-and-two-of-a-modifier-combine.md). Adds no package and changes no layering.

## Context

Under ADR 0013 every place of a Wand has the Wand Stat Sockets, the same for all. ADR 0015 lets two of a Modifier combine into its stronger form. The owner wants Spells to combine to add Sockets, at most twice.

The owner chose, in order: two of the same Projectile, the Socket added to the place put on and not to every place, added Sockets that stay with the place, as its Modifiers already do when its Projectile is taken out, and on the Wand Editing Screen the added Sockets in a second column with a Trigger's Payload Socket below its Trigger.

## Decision

- **Two of a Projectile combine.** A Projectile put down on the same Projectile in a place of the Wand, from a place or a Payload Socket, empties the slot it came from and grows the place it was put on by one Socket. A place grows by at most 2 Sockets, so it has at most Sockets + 2; once it has grown twice, putting the same Projectile on it swaps as any Spells do. A Projectile never combines into a Payload Socket.
- **Added Sockets belong to the place.** They move with it when places swap, as its Modifiers and Payloads do, and stay when its Projectile is taken out, for the next Projectile put there. The place a combined Projectile came from keeps its Modifiers and its own added Sockets.
- **An added Socket is a Socket like any other**: it takes a Modifier (and a Trigger's Payload), holds to the Family rule of ADR 0015, is filled by a Spell found, and its Modifier reaches its Projectile and Payloads in Socket order. Adding one costs no Mana.
- How far each place has grown is simulation state and hashed (ADR 0002). Every place keeps slots for Sockets + 2 Sockets; a slot past its place's Sockets is closed.

## Considered Options

- **Any two Projectiles combine.** Rejected by the owner.
- **Combining raises the Wand Stat Sockets for every place.** Rejected by the owner.
- **Added Sockets travel with the Projectile**, lying with it as a Loose Spell. Rejected by the owner. It would also need a Loose Spell to hold state beyond its Spell, and taking a Projectile out to drop the Modifiers in its added Sockets.
- **On the Wand Editing Screen, a taller staff with the tooltip beside it, or tighter spacing.** Rejected by the owner in favor of the second column. A place with 4 Sockets in one column makes the screen taller than the frame.

## Consequences

- The Wand Editing Screen's put down on the same Projectile combines, with the chime of a Spell found, instead of swapping the two places whole; two places of the same Projectile are reordered through another place, or once one has grown twice.
- Combining spends a Projectile and cannot be undone. The starting Wand holds two Spark Bolts, so the first drag of one onto the other now leaves one Spark Bolt with 3 Sockets where it used to swap them, halving the casts between recharges.
- On the Wand Editing Screen the Sockets a place grew by hang in a second column close beside its first Sockets, both hanging from a yoke under its gem, so no Socket grown makes the screen taller; a Trigger's Payload Socket, which hung beside its Trigger, now hangs just below it, pushing the Sockets under it down a row. The staff keeps room for the tallest column any place can have, its Sockets and a Payload Socket, so no edit moves the screen; that row more makes the screen fill the frame's height.
- `--deck` and `BaseSpells.Make` spell a grown place with a "*" and how many Sockets it has grown by after its Projectile: `spark-bolt*1+damage-plus+fire-trail+trigger/bouncing-burst`.
- The slots of every Wand are laid out again, so a slot's index changes, and what a Wand hashes changes. Replays that open the Wand Editing Screen diverge, and `floor --edit <slot>` numbers its slots anew.
