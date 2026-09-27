# A Payload takes its Projectile's Modifiers and flies on through the body it is released on

Status: accepted

Amends [ADR 0013](0013-modifiers-sit-in-sockets-of-the-projectile-they-support.md). Adds no package and changes no layering.

## Context

Under ADR 0013 no Modifier reaches a Payload, and the vision let a Payload released on a Training Dummy or an enemy hit it again at once, as in Noita. In play the Trigger looked broken: the Payload was released at the edge of the body just hit, flying into it, and hit it on the next tick. All the player saw was a second damage number, and none of the place's Modifiers showed on it.

The owner wants the Trigger to be seen setting off another Spell when its Projectile hits an enemy, and every Modifier in the place to apply to both the Projectile and its Payload. The owner chose, in order: the Payload flies on through the body it is released on, a wall still releases it, a Double Spell doubles the Payload too, and the Mana Multipliers raise the Payload's cost.

## Decision

- **Every Modifier of a place reaches its Payloads** as it reaches its Projectile, in Socket order, whether its Socket comes before or after the Trigger's: its change to the Projectile's stats, its extra copies and its Spread. Its Cast Delay and Recharge Time still count once, with the place. A Payload still has no Sockets and holds no Payload of its own.
- **A place's cost** is its Projectile's Mana plus each of its Payloads' Mana, multiplied by each of its Modifiers' Mana Multiplier in turn, in 1/60 Mana, rounded toward zero after each.
- **A Payload released on a body passes through it.** It meets that body again only once it is out of its reach and flying away from it, so a body knocked on ahead is not hit again at once, but a Payload that bounces back off a wall can hit it. It meets every other body and wall as any Projectile does. A Payload released on a wall is unchanged.
- Values stay deterministic simulation state (ADR 0002): the body a Payload passes through is kept with the Projectile and hashed.

## Considered Options

- **Keep the instant second hit** and show it better. Rejected by the owner: the Payload would still never be seen flying.
- **Release a Payload only on a body**, not a wall. Rejected by the owner: any hit releases it, as in Noita.
- **Modifiers change only the Payload's stats**, one copy per carrier. Rejected by the owner in favor of every Modifier applying.
- **Keep a Payload at its own cost.** Rejected by the owner: Modifiers that reach the Payload raise its cost too.

## Consequences

- A Trigger's Payload is worth more and costs more: Damage Plus, Fire Trail and Double Spell pay off on it too.
- Stacking a Payload's damage on the same body at once is gone.
- The worked examples, the draw rule's tests and the Wand Editing Screen's Payload tooltip change with the cost and the Modifiers.
- A Replay recorded before this change that casts a Trigger diverges.
