# The Trigger is a Modifier whose Payload its whole group carries

Status: superseded by [ADR 0013](0013-modifiers-sit-in-sockets-of-the-projectile-they-support.md)

Amends [ADR 0008](0008-content-is-typed-data-in-open-registries-and-mods-register-namespaced-content.md) and [ADR 0009](0009-the-weapon-model-is-noitas-draw-rule-with-manual-aim.md). Adds no package and changes no layering.

## Context

ADR 0009 names four closed Spell kinds, one of them the Trigger: a Projectile that opens its own Payload. The only Trigger was Spark Bolt With Trigger, one of Noita's "with trigger" Projectiles. The owner wants no "with trigger" Projectiles and the Trigger as a Modifier instead, so any Projectile can carry a Payload.

Noita's own Modifier, Add Trigger, turns only the next Projectile drawn into a trigger. Every other Modifier reaches every Projectile of its group (vision.md, step 7). The owner chose the group-wide rule, so the Trigger needs no exception to step 7. Noita does not work this way, so vision.md cannot record it as a "Decided for Wandcrawl" case under ADR 0009. It is a change to the draw rule.

## Decision

- **The Spell kinds are three:** Projectile, Modifier and Multicast. They stay a closed enum (ADR 0008).
- **A Trigger is a Modifier with the Trigger flag.** Like any Modifier it makes 1 draw into its group. Then it makes 1 more draw, into the group's Payload. The group's first Trigger opens that Payload; a second Trigger in the same group draws into it too.
- **Every Projectile of the group carries the Payload** and releases it where it hits. The Payload's Spells are drawn and paid for once, during the cast. Spark Bolt With Trigger (`wandcrawl:spark-bolt-trigger`) leaves the base game. The Trigger (`wandcrawl:trigger`) takes its place in the registration order.
- **A group's Payload rolls its Spread before the group's own Projectiles do.** Every Projectile that carries the Payload releases it with the same rolls.

## Considered Options

- **Next Projectile only (Noita's Add Trigger).** Rejected by the owner. It needs an exception to step 7, and a Trigger whose draw finds no Projectile leaves its Payload with nothing to carry it.
- **Keep the Trigger kind and add a Trigger Modifier beside it.** Rejected: the owner asked for no "with trigger" Projectiles.

## Consequences

- The Payload is still simulation state, carried by its Projectiles until release, as ADR 0009 says.
- A Trigger is paid for even when its group fires no Projectile; its Payload then goes nowhere.
- Removing `wandcrawl:spark-bolt-trigger` breaks nothing committed: only the effects Golden Snapshot held it, and it is approved again, and the Input Log does not carry the Deck.
- A Replay recorded before this change that casts a Trigger diverges.
