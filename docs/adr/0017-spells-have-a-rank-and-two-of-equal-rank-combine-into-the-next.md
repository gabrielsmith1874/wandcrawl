# Spells have a Rank, and two of equal Rank combine into the next

Status: proposed

Supersedes [ADR 0016](0016-two-of-a-projectile-combine-and-grow-its-place-by-a-socket.md) and the stronger forms of [ADR 0015](0015-a-projectile-holds-one-modifier-of-each-family-and-two-of-a-modifier-combine.md); amends [ADR 0013](0013-modifiers-sit-in-sockets-of-the-projectile-they-support.md). Adds no package and changes no layering.

## Context

In play the owner found three faults with the weapon model:

- Every Modifier went on one Projectile. Each place fires alone, a Modifier helps only its own place, and combining Projectiles grows one place's Sockets, so the best Projectile took everything and the other places held spares.
- Nothing answered Mana. The Wand Stats never changed during a run, and Mana Multipliers multiplied, so a Projectile with four Modifiers cost several times its own Mana and a Wand ran dry in seconds.
- Damage+ was on every Projectile. It added a flat 10 to Projectiles dealing 3 to 5, a larger gain than any other Modifier, and it multiplied with all of them.

The owner chose to do all of the following together: combining without end, "+" and "+" into "++", "++" and "++" into "+++", and so on; combining a Projectile to add a Socket and raise its base damage; Damage+ as a percentage over base damage three times higher; Mana Multipliers that add; ways to regain Mana; Tags; and a Modifier that casts several places at once.

## Decision

- **Every Spell in a Wand, or lying as a Loose Spell, has a Rank**, 1 when found or bought. Two of the same Spell at the same Rank combine into one at the next Rank; there is no last Rank. Combining is the Wand Editing Screen's put down on the same Spell, as before, in a place, a Socket or a Payload Socket. A Trigger and Fire Trail do not combine. The Rank is simulation state and hashed (ADR 0002), and it travels with its Spell: swapped, dropped, lying and taken again.
- **The stronger forms leave the Registry.** A Modifier's definition says what it does at any Rank: its effect, its Mana Multiplier and its description are functions of the Rank. Its name gains a "+" for each Rank, "DAMAGE+++" at Rank 3, then its number. The Family rule of ADR 0015 holds: one Modifier of each Family under a Projectile, whatever its Rank.
- **A Projectile's Rank adds a Socket to its place and raises its base damage**, by half its Rank 1 damage for each Rank above 1. Its place has the Wand Stat Sockets plus one for each Rank above 1, at most 4 Sockets, as many as the Wand Editing Screen shows under a gem; Ranks past that still raise its damage. The added Sockets belong to the Projectile, not the place (reversing ADR 0016): a Projectile leaving a place closes them, and the Modifiers in them, with their Payloads, fall at the Wizard's feet. A swap that would close a Socket holding a Modifier does nothing.
- **Tags.** A Projectile has Tags (Bolt, Burst, Blast), and a Modifier may support only some Tags. A Socket takes a Modifier only when its place's Projectile has a Tag it supports; a Projectile goes into a place only when it has a Tag of every Modifier there. Tags are typed data on the definitions (ADR 0008).
- **Multicast+ is a Modifier that draws more places into the cast**, one for each Rank, after its own place. ADR 0013 took the Multicast out of the Deck; this puts the draw back as a Modifier in a Socket, which it supports alone.
- **Mana Multipliers add.** A place costs its Projectile's Mana and its Payloads' times one plus the sum of its Modifiers' extra percents, at least a tenth of that Mana. A Modifier's extra percent grows with its Rank; Efficiency+'s is below zero.
- **A place the Wand cannot pay for with its Modifiers fires bare** when it can pay for the Projectile alone: no Modifier, no Payload, its own Mana. Only a place it cannot pay for even so is skipped.
- **Each enemy slain gives the Wand back Mana**, and a Material, Mana Pool, charges the Wand faster while the Wizard stands in it.
- **The damage of every Projectile is three times higher**, and Damage+ adds a percentage of it, so it is one choice among the Modifiers. Values are working values; balance is the owner's.
- `--deck` and `BaseSpells.Make` spell a Spell's Rank after a "*": `fireball*3+damage-plus*2+trigger/spark-bolt`. The Sockets a place grew by are no longer spelled.

## Considered Options

- **No limit on Sockets either.** Rejected: the Wand Editing Screen fills the frame's height with 4 Sockets under a gem, and one Modifier of each Family leaves little use for more.
- **Rank on the place, as ADR 0016 kept added Sockets.** Rejected: combining two Spells at equal Rank needs the Rank on the Spell, and a Projectile's damage goes with it.
- **Registering each Rank as a Spell**, as the stronger forms were. Rejected: there is no last Rank.
- **Refusing to take a Projectile out while its added Sockets hold Modifiers.** Rejected: dropping the Modifiers with it keeps taking a Spell out a single gesture.

## Consequences

- The slots of a Wand are laid out with 4 Sockets for every place. The Wand Editing Screen hangs a place's Sockets in two columns of two under its gem, a Trigger's Payload Socket just below it, and shows a Spell's Rank on its gem.
- A Loose Spell and the Spells the Wand Editing Screen drops carry their Rank. What a Wand, a Loose Spell and the Spell registry hash all change, so every replay that casts, edits or passes a Pedestal diverges, and the State Hash goldens change.
- The starting Wand has 1 Socket; the Wand Upgrades of [ADR 0018](0018-wand-upgrades-are-a-registry-and-the-shop-sells-them.md) raise it.
