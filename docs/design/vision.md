# Wandcrawl: Vision

A room-based pixel-art dungeon crawler in the spirit of Enter the Gungeon, built on Noita's wand system. Native desktop, Steam as the target platform.

This document is the authoritative design brief. Terms follow [CONTEXT.md](../../CONTEXT.md). Architecture decisions are in [docs/adr](../adr).

## Pitch

You aim, you fire, and your Wand decides what comes out. Every Spell you slot changes what one cast does, and the Room's Materials burn, flood and boil around the result.

## Pillars

Tie-breakers, applied in this order:

1. **The Wand is the build.** Noita's draw rule with Path of Exile's socketed Modifiers, so a Deck can be read, predicted and broken.
2. **Shooting feels good.** Manual aim, instant response, readable Projectiles.
3. **Rooms react.** Fire, water, oil and steam are simulated Cells, not decoration.

## Controls

- Move with WASD or the left stick. Aim with the mouse or the right stick. Hold the cast input (left mouse button or right trigger) to cast.
- There is no auto-aim. Every Projectile leaves along the aim, scattered only by Spread.
- Keyboard and mouse, and gamepad, from day one, through one input abstraction. The simulation sees only Tick Inputs, never devices.
- Decided for Wandcrawl: the aim is carried in the Tick Input as an integer angle (1/4096 of a turn, the `Turns.Whole` unit), so a Replay reproduces every shot.
- Decided for Wandcrawl: holding the cast input casts on every tick the Wand is ready. A press shorter than the wait is not queued.
- Decided for Wandcrawl: a Blink on Space or the right mouse button (the left trigger or shoulder on a pad): the Wizard vanishes where it stands for 8 ticks, where touches, Shots and Lobs pass it and the Wand holds (still charging), then reappears 32 Cells along the move input (the Aim when standing still), keeping its walk. The way is walked at once, so walls and shut Doors stop it short, as they stop a walk; it never crosses them. The next Blink waits 16 ticks after the Wizard reappears. Fire underfoot still sets the Wizard Burning. Sparks cooling from white to violet burst where it vanishes and where it reappears, with a flash of light, and a rising shimmer is heard. It is the answer to a runner's dash or a spitter's line that the Wand alone does not give.
- Decided for Wandcrawl: Tab (keyboard) or Back (gamepad) opens and closes the Wand Editing Screen; B also closes it on a gamepad.

## Wands

See [ADR 0009](../adr/0009-the-weapon-model-is-noitas-draw-rule-with-manual-aim.md), [ADR 0013](../adr/0013-modifiers-sit-in-sockets-of-the-projectile-they-support.md), [ADR 0014](../adr/0014-a-payload-takes-its-projectiles-modifiers-and-flies-on-through-the-body-it-is-released-on.md) and [ADR 0015](../adr/0015-a-projectile-holds-one-modifier-of-each-family-and-two-of-a-modifier-combine.md). The rules below follow Noita's wand mechanics as documented on the Noita wiki (sources at the end), except that Modifiers work as Path of Exile's support gems: each sits in a Socket of one Projectile and changes only it and its Payloads (marked "Wandcrawl's own"). Where the wiki does not settle a case, the rule is marked "Decided for Wandcrawl".

### Wand stats

| Stat | Meaning | Held in the simulation as |
|---|---|---|
| Mana | The Mana the Wand holds when full (Noita's Mana Max). The Wand also has its current Mana, which casting spends. | Integer, in 1/60 Mana |
| Mana Charge Speed | Mana regained per second. | Integer, 1/60 Mana per tick, so a second of 60 ticks adds exactly the stat |
| Cast Delay | The wait after a cast before the Wand can cast again. | Ticks (one tick is one Noita frame, both 60 per second) |
| Recharge Time | The wait after the Deck runs out, while every Spell returns to the Deck. | Ticks |
| Spells per Cast | How many draws a cast starts with. Fixed per Wand; no Spell changes it. | Integer, at least 1 |
| Shuffle | Yes or No. A Shuffle Wand draws its Spells in a random order instead of Wand order. | Flag, with the Wand's own seeded Rng stream |
| Capacity | How many Projectiles the Wand can hold, one in each place. | Integer |
| Sockets | How many Modifiers each place can hold, under its Projectile, before combining grows it (Wandcrawl's own). | Integer |
| Spread | How far each Projectile may stray from the aim, in degrees. | Integer, 1/4096 of a turn |

Noita's hidden Speed Multiplier and its Always Casts are not Wandcrawl stats. Decided for Wandcrawl: neither exists in the MVP; Always Casts may come later through an ADR.

Spells have their own values that add to the Wand's during a cast: a Cast Delay modifier, a Recharge Time modifier and a Spread modifier, each positive or negative. A Projectile has a Mana cost (may be negative); a Modifier has a Mana Multiplier, the percent it multiplies its Projectile's cost by.

### Deck, Hand and Discard

- The **Deck** is the Wand's Projectiles in Wand order, empty places skipped. Drawing takes from its top. Modifiers are never drawn: they go with the Projectile they sit under.
- The **Hand** holds the Spells drawn by the cast in progress. A Spell in the Hand cannot be drawn again until the cast ends.
- The **Discard** holds Spells already cast, or skipped for want of Mana, since the Deck was last filled.

### The draw rule

The core rule: a cast draws Spells per Cast Projectiles from the Deck. Each fires with the Modifiers in its Sockets, and a Trigger among them gives it a Payload that it releases where it hits. When the Deck is exhausted, the Wand recharges.

Mechanically, as Noita does it, with Wandcrawl's Sockets:

1. **Ready.** A cast starts only on a tick when the cast input is held and the Wand's wait (Cast Delay, or Recharge Time after the Deck ran out) has passed. The cast happens entirely within that tick.
2. **Open the cast.** The cast makes Spells per Cast draws, one after another.
3. **One draw** takes the top Projectile of the Deck:
   1. If the Deck is empty, the Wand **wraps**: every Projectile in the Discard goes back into the Deck, in Wand order (shuffled on a Shuffle Wand), the cast is marked as wrapped, and the draw goes on from the new top. Projectiles in the Hand stay in the Hand.
   2. If the Projectile costs more Mana than the Wand holds right now, it is **skipped** whole, Modifiers and Payloads with it: it goes straight to the Discard, is not cast, and the next Projectile is drawn in its place without using up the draw. The exception: if the skipped Projectile was the last one in the Deck, the draw is used up.
   3. Otherwise the Wand pays its cost at once, the Projectile goes into the Hand, and it fires (step 4).
4. **What a drawn Projectile fires** (Wandcrawl's own, [ADR 0013](../adr/0013-modifiers-sit-in-sockets-of-the-projectile-they-support.md)):
   - Its **cost** is its own Mana plus each of its Payloads' Mana, multiplied by the Mana Multiplier of each of its Modifiers in turn, rounded toward zero after each (in 1/60 Mana).
   - Each **Modifier** in its Sockets changes it, in Socket order, and adds its Cast Delay, Recharge Time and Spread to the Projectile's. No Modifier reaches another place's Projectile.
   - A **Projectile+** fires one more copy of it (a Projectile++ two more), each copy with every Modifier applied.
   - A **Trigger** has a Payload Socket of its own, holding one Projectile: the Payload. Every copy of the Projectile carries it and releases it where it hits. A Trigger with an empty Payload Socket gives a Payload of nothing. Every Modifier of the place reaches the Payload as it reaches the Projectile, in Socket order, before or after the Trigger ([ADR 0014](../adr/0014-a-payload-takes-its-projectiles-modifiers-and-flies-on-through-the-body-it-is-released-on.md)): Damage+ raises its damage, Fire Trail sets it alight, a Modifier's Spread widens it, and a Projectile+ releases two of it. A Payload's Projectile has no Sockets and holds no Payload of its own.
5. **What the count means.** No draw sets off another, so with no Projectile+ a cast fires exactly Spells per Cast Projectiles. A Projectile+ adds more. Skipped Projectiles and an empty Wand can leave fewer.
6. **Release.** When every draw is done, the cast's Projectiles leave the Wand together.
7. **Payload release.** A Projectile carrying a Payload releases the Payload's Projectile when it hits something. The Payload was paid for once, during the cast, not at the hit.
8. **End the cast.** The Hand moves to the Discard.
9. **Wait.** The Cast Delay of this cast is the Wand's Cast Delay plus the Cast Delay modifiers of every Projectile cast and their Modifiers. Payloads do not add to it.
10. **Recharge.** If the Deck is empty at the end of the cast, or the cast wrapped, the Wand recharges: every Projectile returns to the Deck in Wand order (shuffled on a Shuffle Wand), and the next cast starts from the top. Recharge Time and Cast Delay run at the same time from the end of the cast; the Wand waits for the longer of the two.

Decided for Wandcrawl: if a draw finds both the Deck and the Discard empty (every Projectile is in the Hand), the draw fails and the cast goes on with what it has.

Decided for Wandcrawl: a cast may wrap more than once. Each wrap returns only the Discard, so no Projectile is cast twice in one cast; the last-Spell exception in step 3.2 uses up a draw on every pass, so a cast always ends.

Decided for Wandcrawl: a Spells per Cast draw that finds the Deck empty wraps like any other draw.

Decided for Wandcrawl: a cast that fires nothing (every draw skipped or failed) still counts as a cast: its Projectiles move to the Discard, the Wand's Cast Delay applies, and it recharges if its Deck is empty.

Decided for Wandcrawl: in the MVP a Payload is released only on a hit. Noita's timer and expiry variants may come later as their own Spells.

Wandcrawl's own ([ADR 0013](../adr/0013-modifiers-sit-in-sockets-of-the-projectile-they-support.md)): Modifiers work as Path of Exile's support gems, not as Noita's drawn Modifiers. Noita's Multicasts are not in Wandcrawl; Projectile+ is a Modifier. Noita's Add Trigger and its "with trigger" Projectiles are not in Wandcrawl; the Trigger is a Modifier with a Payload Socket. A Projectile holds one Modifier of each Family, so one Trigger at most ([ADR 0015](../adr/0015-a-projectile-holds-one-modifier-of-each-family-and-two-of-a-modifier-combine.md)).

### Mana

- A drawn Spell is skipped when it costs more than the Wand's current Mana (step 3.2).
- Decided for Wandcrawl: casting spends the current Mana Spell by Spell, at the moment each is drawn. A Spell with a negative cost adds Mana at that moment, so the Spells after it may afford more.
- Current Mana regains Mana Charge Speed per second, a sixtieth of it every tick, during Cast Delay and Recharge Time alike.
- Decided for Wandcrawl: current Mana never exceeds the Wand's Mana, including after a negative-cost Spell.
- Decided for Wandcrawl: every MVP Spell has unlimited uses. Noita's limited-use Spells, if added, are skipped like an unaffordable Spell once spent.

### Cast Delay and Recharge Time

- The Wand's Cast Delay applies after every cast. The Projectiles cast and their Modifiers add their Cast Delay modifiers to it for that cast only; negative modifiers take time off. A Payload's do not count.
- Recharge Time applies only when the Wand recharges. Recharge Time modifiers count from every Spell cast, Payloads included.
- Decided for Wandcrawl: Recharge Time modifiers add up over every cast since the last recharge and are used, and cleared, when the next recharge starts. (The wiki says Recharge Time "can be changed by spells from anywhere" and advises placing Reduce Recharge Time early, but does not say whether casts before the last one count.)
- Decided for Wandcrawl: a recharge fills the Deck at the end of the cast that set it off, so the Deck is whole again while the Recharge Time runs.
- Decided for Wandcrawl: the total Cast Delay is at least 1 tick, so a Wand casts at most once per tick; the total Recharge Time is at least 0.

### Shuffle

- A Shuffle Wand orders its Deck at random when the Wand is equipped, on every wrap (only the returning Discard is ordered, since the Deck is empty then) and on every recharge.
- The order comes from the Wand's own seeded Rng stream, so a Replay reproduces it.
- Shuffle only reorders. The draw rule is unchanged.

### Spread

- A Projectile's Spread is the Wand's Spread plus its own Spread modifier and its Modifiers'. Negative Spread only cancels positive Spread; it never adds accuracy past zero.
- Decided for Wandcrawl: each Projectile leaves at the aim plus a uniform random integer angle between minus and plus its Spread, one roll per Projectile from the Wand's Rng stream.
- Decided for Wandcrawl: a Payload's Projectile takes Spread from the Wand, itself and the Modifiers of its place, around the direction the Projectile carrying it was flying when it hit.
- Decided for Wandcrawl: every Spread roll of a cast is made during the cast, Projectile by Projectile in draw order, its Payloads (in Socket order, copy by copy) before its copies, and kept with its Projectile; every copy carrying a Payload releases it with the same rolls, each around its own direction when it hits. A Projectile whose Spread is zero takes no roll.

### Capacity

- Capacity is how many Projectiles the Wand can hold. An empty place is not in the Deck and costs nothing, and Modifiers in its Sockets do nothing.
- Capacity limits the Deck, not a cast: a cast may draw every Projectile the Wand holds.
- Wandcrawl's own: a Projectile found goes into the Wand's first empty place; a Modifier into the first empty Socket of a place holding a Projectile, then of any place, whose place holds no Modifier of its Family. A Wand with no room for it leaves it where it lies.
- Wandcrawl's own ([ADR 0015](../adr/0015-a-projectile-holds-one-modifier-of-each-family-and-two-of-a-modifier-combine.md)): a Modifier and its stronger form are one Family, and a Projectile holds at most one Modifier of each Family, whether two of it, two stronger forms or one of each. A Modifier put down on the same Modifier anywhere in the Wand combines with it: the Socket it was put on holds the stronger form, written with a second "+" (Damage+ and Damage+ make Damage++), and the Socket it came from is empty. A stronger form combines no further, so one put on another swaps with it, as any two Spells do. Stronger forms lie on no Pedestal: only combining makes them.
- Wandcrawl's own ([ADR 0016](../adr/0016-two-of-a-projectile-combine-and-grow-its-place-by-a-socket.md)): a Projectile put down on the same Projectile in a place combines with it: the slot it came from (a place or a Payload Socket) is empty, and the place it was put on grows by a Socket, at most 2, so a place has at most Sockets + 2. Once a place has grown by 2, the same Projectile put on it swaps, as any two Spells do. A Socket a place grew by belongs to the place, as its Modifiers do: it moves with the place when places swap and stays when its Projectile is taken out. It holds a Modifier as any Socket does, and costs no Mana.
- Wandcrawl's own: moving a Projectile to another place swaps the two places whole, Sockets and Payloads with them, so a Projectile keeps its Modifiers wherever it goes. Taking a Projectile out leaves its Modifiers in the place's Sockets. A Trigger moved to another Socket takes its Payload, and a Trigger dropped from the Wand drops its Payload too.
- Decided for Wandcrawl: any change to a Wand's Spells (one found, two slots swapped, one dropped) fills its Deck again in Wand order (shuffled on a Shuffle Wand), as a recharge does, but keeps its current Mana and the wait running and adds no Recharge Time. Changes come between casts, so the Hand is always empty then.

### Projectiles in the world

- Decided for Wandcrawl: a Projectile flies at the height of the Wand's orb, 10 Cells over its point on the ground, and meets walls, Training Dummies and Materials at that ground point. It moves a Cell at a time, so it never passes through a wall. A cast leaves from the orb, 15 Cells from the Wizard along the Aim, but on its first tick crosses from the Wizard to the orb, meeting walls and bodies there without leaving a trail, so it never skips a wall or an enemy pressed against the Wizard.
- Decided for Wandcrawl: a wall stops a Projectile unless it has bounces left (Bouncing Burst), when it turns back off the side it met. A wall is a hit, so a Projectile carrying a Payload releases it there, from the last open Cell, along the way it was flying. A bounce is not a hit: a Bouncing Burst carrying a Payload releases it only where it is stopped or hits a body.
- Decided for Wandcrawl: a Projectile past its lifetime is gone without a hit, so it releases no Payload then. One launched inside a wall hits that wall at once, and a cast aimed into a wall the Wizard stands against hits it on its first tick.
- Decided for Wandcrawl ([ADR 0014](../adr/0014-a-payload-takes-its-projectiles-modifiers-and-flies-on-through-the-body-it-is-released-on.md)): a Payload released where its Projectile hit a Training Dummy or an enemy flies on through that body, unlike Noita, so the release is seen: it meets other bodies and walls, and meets that body again only once out of its reach and flying away from it (a Bouncing Burst coming back off a wall).
- Decided for Wandcrawl ([ADR 0015](../adr/0015-a-projectile-holds-one-modifier-of-each-family-and-two-of-a-modifier-combine.md)): where a Projectile hits a body, in order: it hurts it; it releases its Payload and, when it has a Blast, explodes, hurting every other body within the Blast's radius and, when it ignites, setting alight every Cell there that is not a wall, water or ice; its Chains arc on, each at once to the nearest living body not yet struck within 64 Cells in sight of the last, hurting it and exploding there too, all spent at its first hit; then it flies on through the body, never to meet it again, while it has Pierces left, else its Forks split it into that many Projectiles fanned 30 degrees either way of its way, which carry no Payload, pass through that body as a released Payload does, meet no body it pierced, split no more and fly out the rest of its lifetime; else it is gone. A wall stops it with its Blast, but never Chains or Forks. A homing Projectile turns each tick by at most its Homing toward the nearest living body within 96 Cells, at the same speed. Area grows how near a Projectile must pass a body to hit it and the radius of its Blast, by its percent; a Blast reaches at most 24 Cells. Training Dummies count as bodies, so the test Room shows it all.
- Decided for Wandcrawl: Lightning is a fast Projectile that chains to 3 more bodies by default, each arc a jagged bolt; a Fireball is a slow Projectile whose Blast (12 Cells) ignites, so it sets the enemies it hurts Burning and the ground alight. Values are working values for the owner's balance.
- Decided for Wandcrawl: the fire-trail Modifier is Fire Trail (Mana x130%, no Cast Delay). Its Projectile sets fire to each Cell it passes that is not water or ice, so it lights oil and grass and glazes sand, and leaves ice to melt by the Reactions; crossing water puts its trail out, with a hiss of steam.
- Decided for Wandcrawl: any Projectile that flies through fire catches it, as if Fire Trail were on it, with a burst of flames and the sound of fire catching, until water puts it out; fire it crosses again lights it again. The flame of a lit brazier lights it the same, when its ground point passes within 3 Cells of the brazier's foot, across and down alike. A cast catches nothing between the Wizard and the orb.
- Decided for Wandcrawl: in the test Room Projectiles hit Training Dummies, which count the damage and show it rising over them; on a Floor they hit enemies (see Combat).
- Decided for Wandcrawl: while the cast input is held the Wizard faces the Aim.
- Decided for Wandcrawl: the starting Wand holds Mana 120, Mana Charge Speed 40, Cast Delay 8 ticks, Recharge Time 24 ticks, Spells per Cast 1, no Shuffle, Capacity 5 and Spread 5 degrees (so a Spark Bolt strays up to 4 degrees), with the Deck one Starting Spell the player picks on the Spell Choice as the run opens (Fireball, Spark Bolt or Lightning): every cast is that one Spell, and four places are left free for Spells found.
- Decided for Wandcrawl: the interface shows, in the bottom-left corner, the name of the Spell the next cast starts from, the Mana bar behind a gem (dulled to violet while the next Spell costs more Mana than the Wand holds), the Deck strip (every place in Wand order, framed by kind, the next Spell ringed in gold, Spells already cast dimmed) and one wait bar, gold for Cast Delay and red for Recharge. In play the Reticle is drawn at the pointer, and the right stick puts the pointer along its tilt; a headless render, which has no pointer, draws it 56 Cells along the Aim.

### Worked examples

Spell values below are for the examples only; Wandcrawl tunes its own.

| Spell | Kind | Mana | Cast Delay | Other |
|---|---|---|---|---|
| Spark Bolt | Projectile | 5 | +3 ticks | 3 damage, Spread -1 degree |
| Bouncing Burst | Projectile | 5 | -2 ticks | 3 damage, bounces up to 10 times |
| Damage+ | Modifier | x150% | +5 ticks | +10 damage |
| Projectile+ | Modifier | x200% | 0 | one more copy |
| Trigger | Modifier | x120% | 0 | a Payload Socket, released where its Projectile hits |

A place is written as its Projectile, then each Modifier after a "+", a Trigger's Payload after a "/": Spark Bolt + Damage+ + Trigger / Bouncing Burst.

#### Example 1: Sockets and a Trigger

Wand: Spells per Cast 1, Shuffle No, Capacity 3, Sockets 2, Mana 100, Mana Charge Speed 60 (1 per tick), Cast Delay 10 ticks, Recharge Time 30 ticks, Spread 0.

Deck, in Wand order: 1 Spark Bolt (a) + Damage+ + Trigger / Bouncing Burst, 2 Spark Bolt (b) + Projectile+, 3 Bouncing Burst.

- Cast 1, tick 0, Mana 100: draws Spark Bolt a. Cost (5 + the Payload's 5) x 150% x 120% = 18, 82 left. Fires one Spark Bolt at 13 damage carrying a Bouncing Burst, released at 13 damage where it hits: Damage+ reaches the Payload too. Cast Delay 10 + 3 + 5 = 18 ticks; the Payload's -2 does not count. Deck left: b, Bouncing Burst.
- Cast 2, tick 18, Mana 100 (full again): draws Spark Bolt b. Cost 5 x 200% = 10, 90 left. Fires two Spark Bolts at 3 damage. Cast Delay 13. Deck left: Bouncing Burst.
- Cast 3, tick 31, Mana 100: draws Bouncing Burst (5, 95 left). Cast Delay 8. The Deck is empty, so the Wand recharges and waits 30 ticks.
- Cast 4, tick 61: exactly as cast 1.

#### Example 2: a wrap

Wand as in example 1 but Spells per Cast 2. Deck: 1 Spark Bolt (a), 2 Spark Bolt (b), 3 Bouncing Burst.

- Cast 1, tick 0: draws a and b; both fire. Cast Delay 10 + 3 + 3 = 16. Deck left: Bouncing Burst.
- Cast 2, tick 16: draws Bouncing Burst. The second draw finds the Deck empty, so the Wand wraps: the Discard (a, b) returns to the Deck, and it draws a. Fires Bouncing Burst and a together. Cast Delay 10 - 2 + 3 = 11. The cast wrapped, so the Wand recharges: it waits 30 ticks.
- Cast 3, tick 46: the Deck is whole again from the top, so it fires a and b.

#### Example 3: not enough Mana

Wand: Spells per Cast 1, Mana 15, Mana Charge Speed 12 (0.2 per tick), Cast Delay 10 ticks, Recharge Time 30 ticks. Deck: 1 Spark Bolt + Trigger / Bouncing Burst, 2 Spark Bolt.

- Cast 1, tick 0, Mana 15: the first place costs (5 + 5 for its Payload) x 120% = 12, 3 left. Fires a Spark Bolt carrying a Bouncing Burst. Cast Delay 13. Deck left: Spark Bolt.
- Cast 2, tick 13, Mana 5.6: Spark Bolt (5, 0.6 left). Cast Delay 13. The Deck is empty: the Wand recharges and waits 30 ticks.
- Cast 3, tick 43, Mana 6.6: the first place costs 12, so it is skipped whole, Trigger and Payload with it, and the draw goes on to Spark Bolt (5, 1.6 left), which fires. The Deck is empty: the Wand recharges.

## Rooms and Floors

- A **Floor** is a set of **Rooms** joined by **Doors**, laid out from the Floor's seeded Rng stream.
- Rooms are built from Cells in the Material Layer, so their walls, pools and fires burn, flood and break like the rest of the world. Each kind of Room is generated by code (ADR 0001).
- Decided for Wandcrawl: entering a Room with enemies closes its Doors until every enemy in it is slain.
- Decided for Wandcrawl: a Floor has one start Room and one exit Room; every Room is reachable from the start.
- Decided for Wandcrawl: a Floor holds 12 Rooms in the bays of a 5 by 4 grid, grown one by one from a random start bay into free neighboring bays (so every Room is reachable), with a few extra links between neighbors (15% each) for loops. The exit Room is the one most Doors from the start.
- Decided for Wandcrawl: Rooms are joined by Passages, not by Doors in a shared wall: a straight walled corridor with a Door at each end, 48 Cells (three Wizards) wide. Each Room stays a Structure of its own with its own Doors, so sealing a Room touches only its Doors.
- Decided for Wandcrawl: a Door is closed until the Wizard comes within 20 Cells of it, then open. A guarded Room (enemies remain) locks its Doors once the Wizard is 12 Cells inside it, and opens them when cleared. A shut Door is a slab of stone Cells as high as the walls, so walkers, liquids and fire stop at it; a locked one glows red.
- Decided for Wandcrawl: each Room Kind belongs to one Floor, and a Floor rolls only its own, so no two Floors share a Room. The Room Kinds Floor 1 rolls are 16 Room Maps, each built by hand around one idea: the sunken bath (basins charged by spark coils, refilled by springs), the oil cistern (a grid of oil channels lit now and then and refilled from a sluice), the frost hall (ice crossed by sand, hearths that flare and melt it), the colonnade (two rows of pillars), the overgrown court (grass round a dry fountain and a trail of lamp oil that burns now and then), the gas bog (marsh gas vented in turn, lit by a stray spark), the glassworks (rows of spark coils that fire in a wave and glaze the sand), the chasm (split by a pit, crossed by two bridges), the steam baths (hot pools that flare and fill the Room with steam), the burning moat (a shrine ringed by oil lit now and then), the ossuary (a maze of walls), the forge (pits of oil that never stop burning, quench troughs beside them), the cloister (a grass garth ringed by pillars, fishponds fed by springs), the buried temple (a nave half buried in sand round two skylights of glass), the collapsed mine (a fault of chasm breathing marsh gas, lit by a sparking lamp) and the conduits (channels of water charged in turn by coils sunk along them). No two Rooms of a Floor are of one kind, so a Floor needs at least as many rolled kinds of its own as it has Rooms, two of them quiet. A map is drawn in glyphs of 8 by 8 Cells and is the Room's Inside: the Room is built to its size in the middle of its bay (the colonnade and the ossuary were trimmed to 58 glyphs across to fit), and its walls, Doors and exit stairs are laid round it as for any Room.
- Decided for Wandcrawl: Floor 2 is the Ember Depths, 12 Room Maps of its own walled in rough stone rather than masonry (its Passages and doorways stay masonry and flagstone for now), over floors of ash and sand, under red and ember Moods with little dripping: the slag lakes (two burning lakes of slag, flared in turn and refilled by sluices), the cinder vault (rough pillars, rubble and sand), the brimstone fissures (jagged chasms breathing gas in turn, lit by a stray spark), the glass furnace (four crucibles of slag lit two at a time, then refilled), the sinkholes (ash fallen through into pits), the ember terraces (troughs of oil lit from both ends one after another down the Room), the firedamp shaft (seams of rock and spills of rubble on sand, firedamp set off by a spark), the cooled flows (ridges of cooled slag over ash), the basalt steps (ledges of rubble cooled in tiers), the geyser field (pools boiled off in steam in turn and refilled by springs), the slag channels (channels of oil from the corners, lit from their far ends by turns) and the ember crypt (statues in alcoves of rough stone). Its quiet kinds are the cinder vault, the sinkholes, the cooled flows, the basalt steps and the ember crypt.
- Decided for Wandcrawl: every Room Kind keeps clear lanes from the middle to each Door and a clear middle: dry, and free of anything a walker cannot cross. A Room Map lays its Ground there whatever it draws, and drops a prop, or a Vent of fire, sparks or gas, that would stand on them or burn them. The start and exit Rooms are of a quiet kind of their Floor, one with no Vent of fire, sparks or gas and no deep pit of oil: on Floor 1 the colonnade, the chasm, the ossuary, the cloister and the buried temple.
- Decided for Wandcrawl: a Vent puts out its Material for a burst of ticks once a period, from its phase in the run's ticks, while its Cell lies in the Active Chunks. Fire and sparks are set on every Cell within its reach; gas spreads over open ground and a liquid only refills the Cells its map laid it in, never flooding the ground round them, in rings over the burst so no tick carries the whole refill.
- Decided for Wandcrawl: a Room Map's props are the braziers and statues it draws, where they stand clear of the lanes, the middle and the doorways on dry open floor; the Brood Nest is dressed from its seed. Dressing never changes the Cells.
- Decided for Wandcrawl: dressing is presentation only and never blocks: nothing collides with a prop, so the State Hash, movement and Projectiles never see it. Cover is the Cells (walls, pillars, rubble). No prop stands in a lane, the middle, a doorway or on liquid.
- Decided for Wandcrawl: every Room of a Room Map (not a Boss's Arena) stands up to 5 Breakables by its walls, scattered from its seed as dressing is, on dry open floor clear of the lanes, the middle, the doorways and the props: an urn, a stack of crates or a barrel, one in three a barrel. Unlike a prop, a Breakable is in the State Hash, since the Wizard's Spells change it: a Projectile passing within 4 Cells of its foot (grown by its Area), or a Blast reaching it, breaks it without being stopped or hurting anything, and no Chain or Homing seeks it. It bursts into shards over a ring of dust with the sound of shattering and a tap of shake, and a barrel spills 24 Cells of oil, for fire to light. It never blocks a walker or a Shot. A broken one stays broken for the rest of the Floor.
- Decided for Wandcrawl: each Room kind has a Mood, the ambient light the view turns to as it settles into a Room of it, such as the sea-green of the sunken bath, the pale blue of the frost hall and the amber of the forge. The weather of the branch the maps came from (rain in the overgrown court) is not carried over: a Floor has one weather.
- Decided for Wandcrawl: a shut Door shows an iron gate over its slab, and a locked one a red seal on the gate, lit by the red glow baked at its mouth. An open Door shows only its doorway.
- Decided for Wandcrawl: the minimap sits on a panel like the Wand's corner: a window that follows the Wizard over the Rooms found, kept within them, with the Floor and the Room the Wizard is in named under it. Rooms are lit from the top left and outlined dark, Passages run into them through their Doors, and a Passage toward a Room not yet found shows only its first stretch, dimmed. It marks the Room the Wizard is in in gold, a guarded Room in red with a skull, the exit in blue with its stairs once found, the Spells still waiting on Pedestals in Rooms found (violet), locked Doors in red and the Wizard (white, drawn last).
- Decided for Wandcrawl: the Travel Map draws the same large, framing only the Rooms found, so it never shows an empty Floor. The Room highlighted is framed in white, never in the Wizard's gold, and named under the map with what waits there.
- Decided for Wandcrawl: the exit is a stairwell of Cells stepping down in the middle of the exit Room. Reaching its foot shows the Floor Cleared screen for 150 ticks while the world holds still, then the next Floor begins. The run is two Floors: reaching the foot of Floor 2's stairs wins it, and the world holds still under the Victory screen, which names the Floors cleared and the enemies slain; after 60 ticks Enter, the pad's A or a click starts the next run, as from the Game Over screen. The last Floor is the deepest any Room Kind belongs to, so a Floor added as data lengthens the run.
- Decided for Wandcrawl: Floor n is laid out from its own seed, drawn from the run seed and n, and lies in its own stretch of the world east of Floor n - 1, so one Material Layer holds the whole run and a Floor left behind is pruned.
- Decided for Wandcrawl: the camera centers on the Wizard everywhere, in Passages and Rooms alike, and only the pointer's lean moves it from there: it never settles on a Room or stops at its walls. A minimap in the top right corner shows the Rooms discovered (entered) so far, the Passages leading from them, the exit once found and locked Doors.

## Combat

- Decided for Wandcrawl: the Wizard has 10 Health, shown as five Hearts in the top left corner. A touch of an enemy or a Shot takes 1 (half a Heart) and knocks the Wizard away; a hit is followed by 60 ticks of Grace, in which no hit lands and the Wizard flickers. Health refills at the start of every Floor, and clearing a Room gives 1 back.
- Decided for Wandcrawl: each Enemy Kind belongs to one Floor, whose Encounters alone roll it, so no two Floors share an enemy. Floor 1's Enemy Kinds are three, a Registry on `Content` like the Spells. The chaser (18 Health, 0.4 Cells a tick) walks straight at the Wizard. The runner (12 Health) circles 50 to 90 Cells off, then crouches for 40 ticks, its Telegraph, tracking the Wizard until the last 14, and dashes along that line at 2.25 Cells a tick for up to 28 ticks, then rests 50. The spitter (14 Health) keeps 70 to 140 Cells off, then swells for 34 ticks, tracking the Wizard until the last 8, and fires a Shot along that line at 1.25 Cells a tick. A Telegraph shows as a squat, a tremble, a glow and a dotted line on the ground along the strike. Enemies push apart but never block each other; a blocked walker steps aside for half a second. Enemy Health grows by a quarter every Floor down.
- Decided for Wandcrawl: the Ember Depths have three Enemy Kinds of their own, each fighting its own way (Health below is before the quarter more every Floor down adds). The cinderling (10 Health, 0.55 Cells a tick, a body of 3) scuttles at the Wizard weaving from side to side, a full weave every 48 ticks, and runs straight in over the last 36 Cells; it is Aflame: always Burning, unhurt by it, it sets alight the ash, oil and grass it crosses, and water puts it out only while it stands in it. The slag brute (34 Health, 0.25 Cells a tick, a body of 6, 40% of a Projectile's Knockback) keeps 80 to 150 Cells off and, 110 to 180 ticks apart with the Wizard within 200 Cells, heaves for 40 ticks, its Telegraph, and lobs 2 Lobs of burning slag (fire), one at the Wizard's feet and one 15 to 30 Cells round it, landing 44 ticks later: each splashes 40 Cells of fire and hurts the Wizard it lands on by 1. The ash wraith (16 Health, 0.35 Cells a tick) keeps 60 to 120 Cells off and, 110 to 180 ticks apart with the Wizard within 180 Cells, flares for 42 ticks with the spokes of its ring drawn round it, turning to follow the Wizard until the last 10, then bursts a ring of 8 Shots all round, one at where the Wizard stood, flying 0.875 Cells a tick. The Encounters of Floor 2 pick cinderling 5, slag brute 3, ash wraith 3, at most 2 slag brutes and 2 ash wraiths a Room.
- Decided for Wandcrawl: every Room but the start and exit Rooms holds an Encounter, rolled when its Floor begins: 3 enemies, one more for every 50 000 Cells of floor and every Floor down, at most 8, the kinds of its Floor picked by weight (on Floor 1 chaser 5, runner 3, spitter 3, at most 2 runners and 2 spitters a Room). Its enemies spawn once its Doors lock, at dry open Cells a walker can reach from the Room's middle, at least 80 Cells from the Wizard where the Room allows, 40 from its Doors and 20 apart, each behind a 60-tick spawn Telegraph (a ring of sigils on the ground, the enemy rising from it) in which it neither moves nor can be hit. When the last is slain the Room is cleared: its Doors open and it stays cleared.
- Decided for Wandcrawl: a Projectile hits an enemy whose body it passes within 2 Cells of, knocks it 2 Cells a tick along its way (dying away by a quarter a tick), and a burning trail sets it Burning. Projectiles never hurt the Wizard, and enemies never hurt each other.
- Decided for Wandcrawl: fire under a body sets it Burning: an enemy for 140 ticks, losing 2 Health every 20; the Wizard for 70 ticks, losing none, so neither its own Spells' fire nor a Room's hurts it. Standing in fire keeps it alight. Water under it puts it out at once with a hiss. A burning body sets alight whatever burns under its feet (oil, grass, moss), so a burning enemy running through an oil slick lights it. An enemy whose foot comes within its body's radius of a lit brazier's foot, across and down alike, catches its flame and burns as in fire; the Wizard never does.
- Decided for Wandcrawl: steam is cover: a Shot that meets a Cell of steam dissolves. Walls stop Shots.
- Decided for Wandcrawl: when the Wizard's Health runs out the world holds still under the Game Over screen, which names the Floor reached and the enemies slain; after 60 ticks Enter, the pad's A or a click starts the next run on the next seed, as the Pause Menu's Restart does. Space, which also blinks, does not, so a Blink mashed in the fight just lost never skips the screen.
- Decided for Wandcrawl: a Floor may have a Boss, an Enemy Kind that names the Floor it guards (a per-Floor choice kept on the kind, so later Floors gain theirs as data). Its exit Room is then the Boss Room: the Boss is its whole Encounter, never rolled into another; it rises behind a spawn Telegraph twice the size as near the Room's middle as the Wizard leaves room for, once the Doors lock as in any guarded Room, through its Boss Intro. While it fights its name and a Health bar show at the top of the screen and the music is at full Intensity. When it is slain its Adds die with it and the Room stays shut 90 ticks while it lies fallen and sinks away; then the Room opens and the exit stairs lead down. Until then the stairs lead nowhere and give no light. Floor 1's Boss is the Brood Mother and Floor 2's the Cinder Colossus.
- Decided for Wandcrawl: a Boss may name its Arena, a Room kind never rolled for any other Room; its Boss Room is then built as that kind, as large as fits the 480x270 view (453 by 269 Cells with its walls) in the middle of its bay, so the whole fight shows round the Wizard; the view holds on it through the Boss Intro and lets go over a second once the Boss Intro ends. The Floor's other Rooms come out as they would without it. The Brood Mother's Arena is the Brood Nest: four broken pillars 112 Cells either side of the middle and 54 above and below it, cover from its rings where no lane to a Door runs; a shallow pool of oil in from each corner, for the Wizard's fire to light under it; its eggs in their silk by the walls, silk spun over the floor, bones, a brazier in each corner and torches on the north wall, under a dim violet light. Nothing in it glows green, so its Shots stand out. The Cinder Colossus's Arena is the Crucible: square pillars 150 Cells either side of the middle and 62 above and below it, and 64 either side and 90 above and below, to bait its charges into, where no lane to a Door runs; a tall trough of water 150 Cells either side of the middle, between the outer pillars, to put out its burning oil and the Wizard; slag by the walls, cracked flagstones and bones, a brazier in each corner and torches on the north wall, under a dim ember-red light. Nothing in it glows pink, so its Shots stand out.
- Decided for Wandcrawl: a Boss rises for as long as its kind says (the Brood Mother and the Cinder Colossus 210 ticks; any other enemy 60), and its Boss Intro plays over the rise, its beats counted back from the end: black bars 24 rows deep slide in over the first 30 ticks as the view settles on the Room; the Brood Mother hangs on a thread of silk from above the view, lowered slower and slower until the thread snaps 80 ticks from the end, falls, and lands 70 from the end in a ring of dust with a thump and a shake, then rears and glows with a roar 62 from the end; its name shows three times the size on a dark band over the lower bar, its Epithet under it ("MATRON OF THE DEEP NEST"), fading in from 130 from the end and out from 40; over the last 25 the bars slide out and its Health bar fills. The music holds off until it lands. The Wizard is held throughout (it neither walks, casts, blinks, edits the Wand nor opens the Travel Map) and cannot be hurt, as nothing is yet awake; Enter, the pad's A or a click skips to the Boss landing, which lands on that tick. Space, which also blinks, does not skip.
- Decided for Wandcrawl: the Brood Mother (600 Health, 0.25 Cells a tick, a body of 11 Cells, a tenth of a Projectile's Knockback) crawls 56 to 100 Cells from the Wizard and, 60 to 100 ticks apart (40 to 60 after it rises), takes its three attacks in turn, each behind its Telegraph (it rears in its own frame, trembles and glows violet, with a roar): rearing 54 ticks with the spokes of its ring drawn round it, it bursts 3 rings of Shots 26 ticks apart, each of 20 less a gap of 3 in one random direction, every other ring turned half a spoke, flying 1 Cell a tick for 1 Health each; shuddering 45 ticks, it calls up one chaser and one runner behind the spawn Telegraph near it, while its Room holds at most 4 besides it; heaving 40 ticks, it lobs 3 Lobs of oil, one at the Wizard's feet and two 20 to 40 Cells round it, landing 48 ticks later over a ring on the ground: each splashes 110 Cells of oil on open floor (never a wall) and hurts the Wizard it lands on by 1, unless vanished in a Blink. The oil slows, and the Wizard's fire lights it, under the Boss too.
- Decided for Wandcrawl: the Cinder Colossus (750 Health before the quarter more every Floor down adds, 0.3 Cells a tick, a body of 10 Cells, a twentieth of a Projectile's Knockback) stalks 50 to 110 Cells from the Wizard and, 50 to 90 ticks apart (40 to 60 after it rises), takes its attacks in turn (charge, fan, charge, stoke), each behind its Telegraph (it glows ember orange, with a grinding roar): bracing 50 ticks, the line it will charge along drawn before it, following the Wizard until the last 14, it charges along that line at 2 Cells a tick until a wall or pillar stops it (at most 150 ticks); slamming into one, it bursts a ring of 14 Shots flying 0.75 Cells a tick, with a thud and a shake, and stands stunned 110 ticks (its Stagger), sagging, sparks circling over it; rearing 40 ticks, the spokes of its fan drawn toward the Wizard and held for the last 14, it fires 3 fans 20 ticks apart, each 7 of a ring of 32 round its aim, every other one turned half a spoke, flying 1.25 Cells a tick; stoking 44 ticks, it lobs 4 Lobs of burning oil, one at the Wizard's feet and three 22 to 44 Cells round it, landing 44 ticks later: each splashes 80 Cells of oil, every sixth alight, and hurts the Wizard it lands on by 1. The fire spreads over the oil and sets whoever stands in it Burning; the troughs put it out. It rises through its Boss Intro by bursting up through the floor: a glow welling up through its sigils and embers rising faster and faster, then a gout of fire and rubble as it lands 70 from the end, and a roar 62 from the end. Its Epithet is "WARDEN OF THE CRUCIBLE".
- Decided for Wandcrawl: a hit's white flash shows its first 3 ticks, while the squash runs its 8, so a body hit again and again, such as a Boss, still reads.
- Decided for Wandcrawl: an Encounter holds at most 8 enemies, the enemy count the performance budget is set for. `bench --scene floor` fights its way to the exit with a `FloorPilot`, which aims at the nearest enemy, casts and holds the Room's clear middle, and reports the most enemies, Projectiles and Shots at once; the same pilot proves in the tests that a fresh run on seeds 1 to 3 reaches the exit of Floor 1 and wins at the foot of Floor 2's stairs.
- Decided for Wandcrawl: a guarded Room other than the Boss Room is rarely struck by a Calamity, rolled when its Floor begins on a stream of its own and announced by a banner and a roar as its Doors lock, and again as each further wave comes. Each of the four has odds of 10 in a thousand a Room, where it may strike, so about one Room in 25 on Floor 1: rain of fire (3 Lobs of burning oil from the ceiling every 70 ticks, one at the Wizard's feet, each hurting it by a Heart), the horde (two more waves, each rolled afresh, as the one before is slain), an incursion (enemies of the Floor below; never on the last Floor) and a frenzy (8 enemies, with half again their Health). None holds more than the 8 enemies of an Encounter at once.

## Feel

Pillar 2 in practice. Everything here but the Hitstop and the slow motion is presentation: never hashed, never read by a system (ADR 0007).

- Decided for Wandcrawl: the Wizard's walk reaches full speed in 3 ticks and stops in 2 when the move input lets go, 4 to turn back; pushing into a wall builds no speed. Enough weight to read as a body, never enough to lag the stick.
- Decided for Wandcrawl: a Hitstop (ADR 0006) of 3 ticks when an enemy is slain and 6 when a blow knocks the Wizard; Burning's hurts hold nothing. Clearing a Room slows time to 30% once the last kill's Hitstop is over (the Hitstop itself runs at full speed, 50 ms like any other) and climbs back to full over 30 ticks.
- Decided for Wandcrawl: a dodge pressed during a Hitstop is kept and starts its Blink on the first tick that moves the world again, so the kill or hurt that holds the world never eats the press.
- Decided for Wandcrawl: as in Enter the Gungeon, the view always leans toward the pointer, an eighth of the way from the view's center to it (at most 30 Cells across and 17 up or down), easing in and out, from the Wizard at the center; with the pointer at the center the view centers on the Wizard.
- Decided for Wandcrawl: the screen shakes by trauma (the Settings' shake scales it; 0 turns it off): a little on a hit of an enemy or a Training Dummy, more on a kill, most when the Wizard is hurt. A cast never moves the view, so it never pulls against the lean. The shake never moves the point the mouse's Aim is measured from.
- Decided for Wandcrawl: a cast throws the Wizard back a Cell from the Aim for 3 ticks and flares the Wand's orb with a Light Flash (the flare and sparks themselves are its Spell Effect, see VFX); Projectiles trail a streak of light over about four ticks of their flight, beside the motes of their Spell Effect; a hit throws the sparks of its Spell Effect.
- Decided for Wandcrawl: a hit squashes an enemy wide and low as it flashes white. Each hit on an enemy shows its damage rising from it, over a shadow, gold, and orange at 10 or more; a hit within 10 Cells of a number still showing adds to it, and the number moves to that hit. Training Dummies show theirs the same way.
- Decided for Wandcrawl: the Reticle answers the Wand: its four ticks jump out at each cast, are gold while the Cast Delay holds and red while the Wand recharges, with a red ring filling as it recharges; a cross marks a hit, red on a kill. A hurt reddens the edge of the view.
- Decided for Wandcrawl: with Flashes off in the Settings there is no muzzle flash (neither the flare at the Wand's orb nor its Light Flash), no Light Flash of any VFX (hits, blasts, slain enemies), no white hit flash and no red edge; hits still squash and the motes still fly.

## Materials

The Material Layer, its Cells and its Reactions come from the engine unchanged: fire spreads over what burns, water puts fire out into steam, oil burns and floats on water. A Room's Materials are part of the fight: a Spell's fire lights an oil pool, and water between the Wizard and a fire holds it back.

## MVP scope

In progress on `feat/mvp`. The game plays generated Floors of Rooms, Doors and exit stairs; the Wizard casts the starting Wand, finds Spells on Pedestals, edits its Wand on the Wand Editing Screen, fights through the guarded Rooms, and dies to a Game Over or wins at the foot of Floor 2's stairs. Every item below is built; balance and the performance budget are left for the owner's QA.

| Item | MVP |
|---|---|
| Floors | 2: Floor 1, then the Ember Depths, each with its own Room Maps and Enemy Kinds |
| Rooms | About a dozen, connected at random through Doors, from a small set of Room kinds |
| Characters | 1: the Wizard, in the Emberwright look |
| Enemy Kinds | 3 a Floor: the chaser, the runner and the spitter on Floor 1, with one Boss, the Brood Mother; the cinderling, the slag brute and the ash wraith on Floor 2, with one Boss, the Cinder Colossus |
| Wands | 1 starting Wand |
| Spells | Four Projectiles and the Modifiers below (one a Trigger, one Projectile+) |
| Materials | Fire, water, oil and steam, with their Reactions |

- Decided for Wandcrawl: the MVP Spells are Spark Bolt, Bouncing Burst, Lightning and Fireball (Projectiles); Trigger and Fire Trail, a Modifier that sets the Cells a Projectile passes alight; and eleven Modifiers that combine, each with its stronger form: Projectile+ (one more copy, ++ two), Damage+ (+10 damage, ++ +15), Area+ (+50%, ++ +75%), Chain+ (1 more Chain, ++ 2), Ricochet+ (2 more bounces, ++ 3), Fork+ (splits in 2, ++ 3), Homing+, Explode+ (a Blast of 10 Cells, ++ 14), Pierce+ (1 body, ++ 2), Speed+ (+40%, ++ +60%) and Duration+ (+50% lifetime, ++ +75%). A stronger form costs a higher Mana Multiplier. These are working names and values.
- Decided for Wandcrawl: the MVP has three Enemy Kinds a Floor (see Combat).
- Decided for Wandcrawl: Spells found in the MVP go where they fit in the Wand (see Capacity), and the Wand can be edited only in a Room without enemies.
- Decided for Wandcrawl: each Floor holds 3 Pedestals, in Rooms other than the start and the exit, drawn from the Floor's seed on a stream of their own (so the layout never depends on them). A Pedestal stands 24 Cells north of its Room's middle, inside the clear middle, and holds a Spell drawn evenly from the Spells not excluded from random pools (every stronger form is excluded). Walking within 10 Cells of it puts its Spell into the Wand where it fits (see Capacity); a Wand with no room for it leaves it there, and its name shows "WAND FULL" while the Wizard stands by it.
- Decided for Wandcrawl: the Wand Editing Screen draws the Wand as a carved staff: each place a gold setting on it holding its Projectile as a cut gem, its Sockets hanging below on gold chains, the Sockets its place grew by in a second column beside them, and a Trigger's Payload Socket just below its Trigger, the orb at its head and a drop well of red runes to its right, under the Wand Stats and current Mana, with the place the next cast starts from marked. A tooltip under the staff explains whatever the pointer rests on (a Wand Stat, the Mana, a slot, the drop well) or the highlight is on: what it is and does, and for a Projectile its cost, damage, Cast Delay and Spread with its Modifiers applied. Keys or the stick move the highlight to the nearest slot that way (no wrapping); Confirm picks a Spell up and puts it down, combining it with the same Spell there with a chime (see Capacity), else swapping it with whatever the slot holds when each fits there (a Projectile in a place or a Payload Socket, a Modifier in a Socket whose Projectile holds no other Modifier of its Family); a Spell that would not fit stays held and a refusal sounds. The mouse (or the pad cursor) drags a Spell to a slot, or clicks it up and clicks it down; a release off every slot, or where it would not fit, puts it back. A Spell put in the drop well leaves the Wand and lies at the Wizard's feet as a Loose Spell, taken back only after the Wizard has stepped away from it, so it can be picked up again or swapped for a Pedestal's Spell.
- Decided for Wandcrawl: the Wand Editing Screen holds the world in a Standstill (ADR 0006) while it is open, and on the ticks it opens and closes: no Wand casts or charges, nothing moves, burns or flows, and the world's clock stops, while its own inputs run on ticks, are recorded in the Input Log and hashed, because its changes reach the Wand. Its own interface cues (open, move, click, refusal) still sound on those ticks, as the Pause Menu's do; no world cue does. It is not the Pause Menu, which runs no ticks at all.
- Decided for Wandcrawl: the screen opens only while the Wizard stands in a Room (walls and Door gaps included) that is not guarded. In a Passage or a guarded Room it refuses, says why for 2 seconds ("EDIT THE WAND IN A ROOM", "CLEAR THE ROOM TO EDIT THE WAND") with a low refusal sound, and the world goes on. Every Room but the start and exit Rooms is guarded until cleared, so the Wand is edited in the start Room, the exit Room (a Boss Room only once its Boss has fallen) or a cleared Room, and never while the Game Over screen shows.
- Decided for Wandcrawl: the Brood Mother guards the exit of Floor 1 and the Cinder Colossus that of Floor 2 (see Combat).
- Out of scope for the MVP: further characters, Bosses past the second, Floors past the second, found Wands with rolled stats, shops and passive items, Always Casts, limited-use Spells, timer and expiry Triggers, meta-progression between runs, co-op.

### Balance

Balance is deferred to owner QA. Agents implement features and keep the game winnable, but do not spend time on tuning.

## Art direction

Unchanged from the engine's source game.

- **Resolution.** The whole world is composited on the CPU into a 480x270 buffer, one Cell to one art pixel, and integer-upscaled to the window. The GPU does only optional post (ADR 0003).
- **Art as code.** Every Sprite comes from an Art Script and every sound from a Sound Script. No hand-drawn or generated art is checked in (ADR 0001).
- **Pixel rules.** A limited palette shaded along dithered Ramps, never blended into new colors; dark outlines; light from the top left.
- **Light Field.** Lights that never move are baked per Chunk, with the shadows walls and tall props cast and ambient occlusion where floor meets wall, and kept until what they were baked from changes. Moving lights (Projectiles, fire, hits, explosions) are added each frame, the strongest casting shadows. A flame's pool breathes: at full lighting detail half its light is cast live, wavering and swaying a Cell with the flame over the steady baked half, and the Wizard's lantern swings on a spring when it sets off and stops. Falloff is an inverse square closed smoothly at the radius; every dither is anchored to the world, so nothing swims as the camera moves. A filmic tone curve and exposure keep a barrage of bursts from washing out while one explosion still flares. Sprites keep a brighter ambient so enemies and Projectiles read in the darkest Room.
- **The Wizard** keeps the Emberwright look: the approved pointed-hat wizard, hands empty, in a 17x23 frame. The Wand is not held: it floats by the Wizard's chest, 10 pixels above the feet, its orb 15 pixels out along the Aim, pointing along it, and passes behind the Wizard when aimed up. The orb burns and lights the ground; the muzzle flash starts there, and Projectiles leave from it. The Aim is measured from the chest, so the orb always lies on the line to the pointer. Neither is drawn while the Wizard is vanished in a Blink.
- **Readability.** Projectiles, the Wizard and enemies must stay readable over busy Materials and in dark Rooms: rim light, ground shadows and value contrast over hue.
- Decided for Wandcrawl: whose fire is whose reads at a glance. Everything an enemy fires, Shots and Lobs, carries a hot pink rim outside its dark outline and casts hot pink light, and the ring where a Lob will land is the same pink; no Spell's Projectile, trail or glow uses that hue. The Wizard's Projectiles keep their Spell's own color and their white-hot trail of light, which no Shot has.
- Decided for Wandcrawl: what no walker can cross reads at a glance, lit or dark. Walkable ground touching a wall, rock or high ground draws a dark outline, and so does the row under a wall's face; a wall's top is flat stone with only faint courses, so it never reads as the floor beside it. Rubble, which walkers cross, lies low as loose stones with no rim or foot.
- Decided for Wandcrawl: VFX are drawn over the lit world from palette Ramps, dithered, never blended: motes (sparks, embers, glints, smoke, chips, flames) and bursts (a white-hot core, a ring racing out, a Light Flash). They are presentation only, stepped on the ticks the world advances, from a pool of 2048 motes and 96 bursts that thins what it emits past three quarters full; only the 6 newest bursts give light in a frame. A cast flare and a bounce give no light of their own (a cast lights only the Light Flash of the Wand's orb, see Game feel), so a barrage stays cheap: only hits, kills and flames light the Room.
- Decided for Wandcrawl: each Spell names its look (its Spell Effect): the colors of its glow and flashes, the mote it trails, and the sparks a hit throws. A cast flares at the Wand's orb with sparks along the Aim. Spark Bolt trails violet glints, Bouncing Burst gold embers and skips sparks off every bounce, Lightning blue-white glints, and a Fireball flames. Every Chain is a jagged blue-white bolt from body to body that flickers into a new shape each tick and flashes where it strikes, with a zap; every Blast is an Explosion in its Spell's colors, with a boom. A Projectile releasing a Payload where it hits adds a wider crystal flash and crystal glints; it does not blast, since the release hurts nothing round it. A burning Projectile, lit by Fire Trail or by fire it flew through, trails flames and smoke, and bursts into flames where it catches; one a Modifier made stronger trails red sparks. Water putting a trail out steams.
- Decided for Wandcrawl: an Explosion is a white-hot core, a ring racing out over the ground, sparks, embers, stone chips and a cloud of smoke, with a Light Flash casting shadows. Explosions go off where an enemy is slain, in its Telegraph's color, with a dim short Light Flash so the Shots and enemies round it stay readable; a Projectile's Blast (a Fireball's, or one Explode+ gives) goes off where it hits, in its Spell's colors, as wide as the Blast, with a boom. Burning bodies shed embers and smoke, a rushing runner kicks up dust, Shots drip bile and splash where they end. A Boss's Explosion and spawn sigils are twice an enemy's; a Lob arcs through the air over a dotted ring the size of its splash, closing in as it falls, and bursts in oil.
- Decided for Wandcrawl: the Brood Mother is a 46 by 32 brood-spider facing right: eight jointed violet legs arching over its carapace, a sac of bile-lit eggs behind, ember eyes and bone fangs; its frames are two of a swelling pulse, the hit flash, rearing with its fangs wide and front legs raised, and fallen with its legs curled up.
- Decided for Wandcrawl: the Cinder Colossus is a 44 by 36 stone giant facing right: a hunched grey body bound in rusted iron with glowing seams, two chimneys on its back, a small head sunk low with ember eyes, massive arms hanging to fists on the ground, and a furnace grate in its belly; its frames are two of a pulse of its furnace, the hit flash, rearing with its fists raised and its furnace blazing, and fallen in a heap with its furnace dark.

## Sound

Every sound is a Sound Script played through the Mixer (ADR 0001). Loudness keeps a hierarchy among the sound effects: footsteps lowest, then the cast, under every Spell's impact, under a hit on a body, under a slaying, and the biggest moments (the Wizard hurt, a Room locking or cleared, Game Over) as loud as a slaying or louder; the Ambience sits under the music. The interface sits apart on its own bus, under the biggest moments.

- Decided for Wandcrawl: a cast sounds once, only when it launches Projectiles. A cast within 90 ms of the last heard one is dropped, never merged louder, so held casting stays sparse; the cast bakes six variations and each play strays up to 60 cents in pitch.
- Decided for Wandcrawl: each Projectile Spell names its own impact sound on its definition: Spark Bolt a crackling zap, Bouncing Burst a rubbery ping at every bounce. A Projectile releasing a Payload pops in place of its own impact. A Projectile hitting an enemy or a Training Dummy adds a hit over its impact; water putting a fire trail out hisses instead, and fire lighting one sounds as fire catching. A Shot bursting on a wall or the Wizard splats.
- Decided for Wandcrawl: a Door sounds where it is when its slab slides open or slams shut; between closed and locked no slab moves and it makes no sound. Over the slabs, a Room locking sounds a low clash and a Room cleared rising bells.
- Decided for Wandcrawl: a Boss names its own sounds: the Brood Mother roars as each attack's Telegraph starts, bursts its rings with a wet whoosh, and is slain with a long falling growl as loud as the biggest moments; the Cinder Colossus roars with a deep grinding bellow over its furnace, fires with the same whoosh and is slain with the same growl. A body slamming into a wall thuds, an iron clang ringing off it. A Lob landing splats.
- Decided for Wandcrawl: fire catching (Ignite) sounds once while fire keeps spreading, and again only after 400 ms with none catching; a fire that goes on is heard as the Crackle Ambience instead.
- Decided for Wandcrawl: the music is three Stems in D at 96 beats a minute, 8 bars a loop, each variation drawn from the seed and one picked every loop: the drone, always; the combat pulse; and the surge (sixteenth-note arpeggios, a snare and a tom fill) over it. A fight's Intensity is 35, plus 10 for every enemy left, plus 25 with the Wizard down to two Hearts, at most 100; the pulse is full from 50, the surge rises from 55 to full at 90, and both fall silent while the world holds still.
- Decided for Wandcrawl: the Ambience is two Stems on the sound effects' volume. Drips follow the Room Kind (from 5 in the forge to 90 in the sunken bath, of 100; 15 in a Passage). Crackle follows the fire round the Wizard, counted every 15 ticks over 320 by 200 Cells, and every brazier within 120 Cells. Both play on through a Standstill and at half in the Pause Menu.
- Decided for Wandcrawl: sound is checked by analysing samples, never by ear in CI: a scripted `FloorPilot` fight mixed through the Mixer with every baked sound stays under the ceiling without leaning on the limiter, starts each cue at most 5 times and all of them at most 24 times a second on average over the fight, in any one second starts no cue more often than its cooldown allows and all of them at most 40 times, and raises the pulse and the surge.

## Architecture

- C# on .NET. MonoGame DesktopGL for the shell only. Arch ECS for Entities.
- Strict determinism: fixed 60 Hz tick, seeded Rng streams, no floating point in simulation, `IntMath` for trigonometry and square roots (ADR 0002).
- Content is typed C# data in open Registries; the base game is the Mod `wandcrawl` (ADR 0008).
- Rendering runs at display refresh within a render budget (ADR 0007). Its 2.5 ms p95 render of a new tick is not met with the lighting on; proposed ADR 0010 replaces it with the p95 simulation plus the p95 render of a new tick within 5.5 ms, with the measurements.

| Project | Holds |
|---|---|
| `Wandcrawl.Core` | Simulation, Wand evaluation, Entities, Materials, Registries, CPU renderer. No MonoGame. |
| `Wandcrawl.Art` | Art Scripts, Sound Scripts, the bake |
| `Wandcrawl.Game` | Thin MonoGame DesktopGL shell: window, input, audio, GPU upload, post |
| `Wandcrawl.Tools` | CLI: `render`, `bake`, `sheet`, `replay`, `bench`, `vocab-check` |
| `Wandcrawl.Tests` | xUnit: unit, snapshot, determinism and architecture tests |

## Sources

Noita wiki (noita.wiki.gg), read September 2026: "Wand" (stat definitions), "Guide: Wand Mechanics", "Expert Guide: Draw" (Deck, Hand and Discard, draws, wraps, skipped Spells, shot states, timing), "Spells", "Spread", and the pages of Spark Bolt, Spark Bolt With Trigger, Bouncing Burst, Double Spell, Damage Plus and Reduce Recharge Time.
