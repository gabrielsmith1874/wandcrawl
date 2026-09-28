# Wandcrawl

A room-based pixel-art dungeon crawler built on Noita's wand system, in a world whose matter is simulated Cell by Cell. All art and sound are authored as code.

## Language

### World

**Cell**:
The smallest unit of the world. One Cell is exactly one art pixel.
_Avoid_: Tile, voxel, pixel (when meaning a world unit)

**Material**:
The substance that occupies a Cell, such as sand, water or oil, together with the rules for how it behaves and reacts.

**Material Layer**:
The simulated grid of Cells that makes up the ground, walls and liquids of the world.
_Avoid_: Terrain, level geometry

**Chunk**:
A fixed square block of Cells. The world is generated, simulated and stored Chunk by Chunk.
_Avoid_: Tile, sector, region

**Ground**:
What a Cell is left holding when the Material occupying it flows away or runs out, such as the flagstone under a puddle. Burning can change it for good. The walkable surface of a Room is Ground.
_Avoid_: Underlay

**Active Chunks**:
The Chunks around the focus, the middle of the view, where the Material Layer is simulated. Chunks outside them do not change.
_Avoid_: Loaded region, simulation zone

**Persistence Tier**:
How a Chunk left behind is kept: Near (frozen in full, resumes exactly), Far (a diff against its seeded generation) or Pruned (regenerated fresh, its changes lost). Chunks move to lower tiers with distance and age.
_Avoid_: Cache level, LOD

**Height**:
How high a Cell stands. It fakes verticality in the top-down view: walls, pits, cliffs, and liquids running downhill.
_Avoid_: Z, elevation

**Reaction**:
A world event where Materials interact, such as water meeting fire to make steam.
_Avoid_: Combo, chemistry event

**Deposit**:
Material written into the bare Cells around a point, such as a splash. It lies over the Ground rather than becoming it, so what burns or melts away leaves the Ground below.

**Structure**:
A place in the world built from Cells by a Structure Script and set over the land around it, with its props, such as the test Room or the Flooded Crypt.
_Avoid_: POI, building, prefab

**Structure Script**:
Code that deterministically generates one kind of Structure from a seed.
_Avoid_: Prefab, template

**Vault**:
One walled space inside a Structure, such as a drowned hall of the Flooded Crypt, joined to the others by corridors. A Vault is part of one Structure; a Room is part of a Floor.

**Prop**:
A Sprite that stands in a Structure as part of it, such as a brazier or a statue. It may give light and stop it.
_Avoid_: Decoration

**Entity**:
Anything in the world that is not a Cell, such as the Wizard, enemies and Projectiles. It moves freely over the Material Layer.
_Avoid_: Actor, object

**Wizard**:
The character the player controls; there is one player. The dungeon's old master, the Dreadlord, beaten by the Hero. The player moves the Wizard, aims its Wand and casts.
_Avoid_: player (when meaning the Entity), avatar

**Blink**:
The Wizard's vanishing leap along the way it moves, or along the Aim when standing. It vanishes for a moment, in which it cannot cast and nothing hurts it, then reappears a short way on; walls and shut Doors stop it, but it crosses a Chasm it does not end over.
_Avoid_: Dodge Roll

**Haste**:
The Wizard's faster walk where no fight is on: in a Passage or a cleared Room with no enemy left, so going back over cleared ground is quick.
_Avoid_: Sprint

**Footing**:
How a Cell treats whoever walks on it: open, slowing (water, oil, ice) or impassable (stone, walls, cliffs).
_Avoid_: Walkability, terrain type

**Chasm**:
Impassable ground sunk far below the floor. Nothing walks into it, but Projectiles, Shots and a Blink pass over it.
_Avoid_: Cavern

### Wands

**Wand**:
The weapon the Wizard casts with: a Deck of Spells and the Wand Stats that set how it casts.
_Avoid_: Gun, Grimoire

**Wand Stats**:
The numbers that set how a Wand casts: Mana, Mana Charge Speed, Cast Delay, Recharge Time, Spells per Cast, Shuffle, Capacity and Spread.

**Deck**:
The Spells of a Wand waiting to be drawn, in the order they will be drawn. A recharge restores it to Wand order, or a random order on a Shuffle Wand.
_Avoid_: Magazine, spell list

**Hand**:
The Spells drawn by the cast in progress. None of them can be drawn again until the cast ends and they move to the Discard.

**Discard**:
The Spells already cast, or skipped for want of Mana, since the Deck was last filled.

**Draw**:
Taking the top Projectile of the Deck for a cast. A cast makes Spells per Cast draws.

**Wrap**:
A draw finding the Deck empty in the middle of a cast, so the Discard returns to the Deck and the cast goes on. The Wand recharges after that cast.

**Cast**:
One firing of a Wand: its draws, and the Projectiles that leave the Wand together at the end.
_Avoid_: Volley

**Spells per Cast**:
The Wand Stat for how many draws a cast makes. With no Projectile+, it is how many Projectiles each cast fires.

**Mana**:
What a Wand spends to cast Spells: both the Wand Stat for how much it holds when full and what it holds now. A Spell that costs more than the Wand holds is skipped.
_Avoid_: Ammo

**Mana Charge Speed**:
The Wand Stat for how much Mana the Wand regains per second.
_Avoid_: Mana regen

**Cast Delay**:
The wait after a cast before the Wand can cast again: the Wand's own, plus the Cast Delay of the Spells in that cast.
_Avoid_: Fire rate

**Recharge Time**:
The wait while a Wand whose Deck ran out or wrapped fills its Deck again: the Wand's own, plus the Recharge Time of the Spells cast. It runs alongside the Cast Delay, and the longer of the two holds.
_Avoid_: Reload

**Shuffle**:
The Wand Stat that, when set, orders the Deck at random each time it is filled, instead of in Wand order.

**Capacity**:
The Wand Stat for how many Projectiles a Wand can hold, one in each place.
_Avoid_: Deck size

**Spread**:
How far a Projectile may stray from the aim: the Wand's Spread plus its own and its Modifiers'.
_Avoid_: Accuracy

**Spell**:
One entry in a Wand, of one of two kinds: Projectile or Modifier.
_Avoid_: Rune, card

**Projectile**:
The kind of Spell that sits in a place of the Wand and puts something into the world when cast, such as Spark Bolt, and the Entity it puts there, changed by the Modifiers in its Sockets.
_Avoid_: Bullet

**Modifier**:
The kind of Spell that sits in a Socket and changes only the Projectile of its place and that Projectile's Payloads, such as more damage, and raises their cost by its Mana Multiplier.

**Socket**:
Where a Modifier sits, under a Projectile's place in the Wand. The Wand Stat Sockets is how many each place starts with; combining two of a Projectile grows a place by one, twice at most.

**Mana Multiplier**:
The percent a Modifier multiplies the Mana cost of its Projectile and that Projectile's Payloads by.

**Trigger**:
A Modifier with a Payload Socket of its own. Its Projectile, every copy of it, carries the Payload and releases it when it hits something.

**Family**:
The Modifiers that count as one under a Projectile: a Modifier and its stronger form, such as Damage+ and Damage++. A Projectile holds at most one Modifier of each Family.

**Combine**:
To put a Spell down on the same Spell in the Wand. Two of a Modifier turn into its stronger form, written with a second "+", and free a Socket; a stronger form combines no further. Two of a Projectile become one, and the place it was put on grows by a Socket, at most twice.
_Avoid_: Fuse, upgrade

**Chain**:
A leap from a body a Projectile has hit to the nearest body in sight not yet struck, which it hurts in turn. A Projectile's Chains are spent at its first hit.

**Pierce**:
A Projectile passing through a body it hits, hurting it, and flying on.

**Fork**:
A Projectile splitting, where a body stops it, into several that fly on fanned about its way and split no more.

**Homing**:
A Projectile turning, as it flies, toward the nearest body.

**Blast**:
An explosion where a Projectile hits, hurting every other body within its radius. A Blast that ignites also sets the Cells it reaches alight.

**Area**:
How much larger a Projectile reaches: how near it must pass a body to hit it, and the radius of its Blast.

**Loose Spell**:
A Spell lying in the world, on a Pedestal or where the Wizard dropped it. Walking up to it puts it into the Wand where it fits: a Projectile into the first empty place, a Modifier into the first empty Socket whose Projectile holds none of its Family; a Wand with no room leaves it lying.
_Avoid_: Pickup

**Breakable**:
An urn, a stack of crates or a barrel standing by the walls of a Room. A Projectile passing by it, or a Blast reaching it, breaks it and flies on; a barrel spills oil where it stood, and one now and then drops Gold. Nothing collides with it, and no Chain or Homing seeks it.
_Avoid_: Destructible, pot

**Training Dummy**:
A straw figure on a post that Projectiles hit and that counts the damage they deal. It never dies and never moves; it stands where Spells are tried out.
_Avoid_: Target dummy, test enemy

**Payload**:
The Projectile in a Trigger's Payload Socket, paid for during the cast and released where the Trigger's Projectile hits. Every Modifier of that Projectile reaches it too. Released on a body, it flies on through that body.
_Avoid_: Child spell, sub-spell

**Aim**:
The direction the Wizard casts toward, carried in each Tick Input as an angle. Every Projectile of a cast leaves along it, scattered only by Spread.

**Camera Lead**:
How far the view leans from the Wizard toward the pointer, a small share of the way, eased over a few ticks. Presentation only.
_Avoid_: Camera offset, look-ahead

**Reticle**:
The mark drawn where the player aims.
_Avoid_: Crosshair

### Rooms

**Room**:
One enclosed space of a Floor, built from Cells, where a fight takes place. Doors join it to other Rooms.

**Room Kind**:
One way of building a Room by code, such as the sunken bath, the colonnade or the Brood Nest. Each belongs to one Floor, the only one that rolls it. A quiet Room Kind holds no hazard, so a Floor may start and end in it. No two Rooms of a Floor are of one Room Kind.

**Room Map**:
A Room Kind drawn by hand as rows of glyphs, each glyph a square of Cells: its floors, pools, walls, props and Vents. The Room's walls, Doors and exit stairs are laid round it as for any Room.

**Vent**:
A spot in a Room that puts out a Material on a timer, such as a spring refilling a pool, a spark coil firing or a seep of marsh gas.

**Mood**:
The ambient light of a Room Kind, which the view turns to as it settles into a Room of that kind, such as the sea-green of the sunken bath.

**Door**:
An opening in a Room's wall where a Passage leads to another Room. It is open, closed (shut until the Wizard comes up to it) or locked (shut until its Room is cleared).

**Passage**:
The walled way from a Door of one Room to a Door of another.
_Avoid_: Hallway

**Guarded**:
Said of a Room while enemies remain in it. Its Doors lock once the Wizard is inside and open when the last enemy is slain.

**Floor**:
One level of the dungeon: a set of Rooms joined by Passages, laid out from a seed, with one start Room and one exit Room, its Rooms and enemies its own. The run goes down from Floor 1 through every Floor that has Rooms of its own, and is won at the foot of the last one's Exit Stairs; a Floor past one with none is never reached. Not the ground a Room stands on, which is Ground.
_Avoid_: Chamber

**Exit Stairs**:
The stairs down in the exit Room of a Floor. Going down them clears the Floor: the Descent plays, the Floor Cleared screen shows, then the next Floor begins with the Arrival, or on the last Floor the Victory screen shows. In a Boss Room they lead nowhere until the Boss has fallen.

**Stairwell**:
How the Exit Stairs look: a well of steps going down into the dark inside a rim of stone cut with sigils, a stone post at each top corner. Its sigils pulse and its posts' crystals burn while the stairs lead down; before that a red ward bars it, and shatters when the Boss falls.

**Descent**:
The Wizard going down the Exit Stairs: it walks down the steps and out of sight under the Stairwell's front rim as the view closes on the well, before the Floor Cleared screen.

**Arrival**:
The Wizard coming onto a Floor: the view opens on it dropping into the start Room, landing in a burst of frost.

**Ember Depths**:
Floor 2: Rooms of rough stone over ash and sand, with pits of burning oil, brimstone and cooled flows under a red light, and Enemy Kinds of its own.

**Rime Hollows**:
Floor 3: Rooms of rough stone over flagstone, with ice, glass crystals, frozen and charged water and marsh gas under a cold blue light, and Enemy Kinds of its own.

**Sunken Tombs**:
Floor 4: Rooms of masonry over sand, of many sizes, with glass, oil, ash, pyres, spark coils and incense under a gold light, and Enemy Kinds of its own.

**Storm Foundry**:
Floor 5: masonry Rooms of many sizes over flagstone and sand, with spark coils that glaze the sand, light oil and gas and charge the water, under an electric blue light, and Enemy Kinds of its own.

**Blight Gardens**:
Floor 6: Rooms of rough stone over flagstone overgrown with moss and grass, of many sizes, with spore gas (the marsh gas that burns), oil pits, shallow pools and chasms under a sick green light, and Enemy Kinds of its own that heal, burst and Split.

**Boss Room**:
The exit Room of a Floor that has a Boss: the Boss fights there alone, and the Room locks like a guarded Room until it has fallen. A Boss may name its Arena, which the Boss Room is built as.

**Arena**:
The Room kind a Boss's Room is built as, made for its fight and never rolled for any other Room, such as the Brood Nest, the Crucible, the Rime Sanctum, the Pharaoh's Vault, the Dynamo Hall or the Blight Garden.

**Brood Nest**:
The Brood Mother's Arena: a nest as large as the view, with broken pillars to hide behind, pools of oil in its corners, and her eggs and silk everywhere.

**Crucible**:
The Cinder Colossus's Arena: a hall as large as the view, with square pillars to bait its charges into and a quenching trough of water either side of the middle.

**Rime Sanctum**:
The Rime Lich's Arena: a hall as large as the view, with square pillars to shelter behind from its spirals, pools of deep water rimmed in ice toward its corners to boil into steam, and a ring of glass round the middle.

**Blight Garden**:
The Carrion Bloom's Arena: a garden as large as the view, moss and grass over its flagstones, square pillars to shelter behind from its petals and its lash, and a shallow pool toward each corner.

**Pharaoh's Vault**:
The Hollow Pharaoh's Arena: a hall of sand as large as the view, with obelisks to shelter behind from its Walls of Shots, a ring of glass round the middle it cannot swim through, spark coils that glaze more of the sand as the fight goes on, and pools of oil toward its corners.

**Dynamo Hall**:
The Tempest Engine's Arena: a hall as large as the view, with square pillars to shelter behind from its streams and a circuit of shallow water round them that spark coils charge in turn, to lure it into.

**Pedestal**:
A stone stand in some Rooms of a Floor holding a Spell to be found.
_Avoid_: Altar, chest

**Shop**:
The one Room of every Floor, neither its start nor its exit, where no enemies fight and Wares are sold for Gold.

**Stall**:
The Shop's counter, draped in crimson, that its Wares lie on.

**Shopkeeper**:
The keeper of the Shop, cowering behind its Stall. It neither fights nor moves.
_Avoid_: Merchant, vendor

**Ware**:
What the Shop sells, lying on its Stall, for its Price in Gold: a Spell, or a Heart of Health. Walking up to it with Gold enough buys it.

**Price**:
The Gold a Ware costs.

**Minimap**:
The small map in the corner of the screen showing the Rooms of the Floor discovered so far and where the Wizard is.

**Travel Map**:
The Floor's map drawn large, opened where the Wizard has Haste, on which picking a cleared Room takes the Wizard there at once.
_Avoid_: Fast travel, teleport

**Hub**:
The Wizard's throne hall, where the Hero beat it. The game starts there, and a run over returns there. The Wizard sets off down after what it lost by the Trapdoor.
_Avoid_: Lobby, town

**Hero**:
The knight who beat the Wizard in its throne hall, drained its power, took its hoard and went down into the dungeon through the Trapdoor. Seen in the Prologue.
_Avoid_: Adventurer, knight (as a name)

**Prologue**:
The game's opening, played in the Hub before the player takes the Wizard: the Hero strikes it down, drains its power, plunders its hoards and leaves by the Trapdoor, and the Wizard rises alone.
_Avoid_: Cutscene

**Trapdoor**:
The hatch in the floor of the Hub. The Wizard hops down through it to begin a run.
_Avoid_: Hatch

### Combat

**Enemy**:
An Entity that fights the Wizard in a Room, of one Enemy Kind. It spawns when its Room's Doors lock and is slain when its Health runs out.

**Enemy Kind**:
One kind of enemy: its Health, speed, body and the way it fights, such as the chaser, which walks at the Wizard, the runner, which dashes at it, and the spitter, which keeps its distance and fires Shots. Each belongs to one Floor, whose Encounters alone roll it.
_Avoid_: Enemy type, monster class

**Boss**:
An Enemy Kind that guards the exit Room of one Floor alone, far stronger than the enemies of the Encounters, with its name and Health shown at the top of the screen while it fights. It is never rolled into an Encounter.
_Avoid_: Miniboss, elite

**Brood Mother**:
The Boss of Floor 1: a bloated brood-spider that takes turns at bursting rings of Shots, summoning its Adds and lobbing oil.

**Cinder Colossus**:
The Boss of Floor 2: a hunched stone giant with a furnace in its belly that takes turns at charging until it slams into a wall, firing fans of Shots at the Wizard and lobbing burning oil.

**Rime Lich**:
The Boss of Floor 3: a skeletal lich in robes fraying into frost that takes turns at spinning spirals of Shots, lobbing ice and summoning its Adds.

**Carrion Bloom**:
The Boss of Floor 6: a huge rotting flower rooted where it rises, that takes turns at firing rings of Shots with lanes through them, lobbing spore gas, lashing streams of Shots along its roots and planting its Adds, and heals by every Tethered Add alive.

**Regrowth**:
The healing of an enemy of a kind that has it while it stands on moss or grass and is not Burning, such as the thornvine's.

**Split**:
What an enemy of a kind that has it bursts open into when it is slain while not Burning: enemies crawling out, rising behind the spawn Telegraph where it fell, such as the two puffballs out of a husk.

**Tether**:
The tie between a Boss and an Add of a kind that has it, drawn as a line of beads between them, by which the Boss heals while the Add lives.

**Hollow Pharaoh**:
The Boss of Floor 4: a wrapped king under a gold death mask that takes turns at firing Walls of Shots, sinking into the sand to erupt under the Wizard, and summoning its Adds, and is Unbound at half its Health.

**Unbound**:
Said of a Boss past half its Health that has torn free and fights harder: its attacks come sooner and more at once.

**Tempest Engine**:
The Boss of Floor 5: a walking dynamo of iron and brass that takes turns at wheeling two streams of Shots round it, calling bolts of lightning down round the Wizard, dragging the Wizard in to burst rings of Shots, and summoning its Adds.

**Stagger**:
The time a Boss stands stunned after slamming into a wall at the end of a charge, open to the Wizard.
_Avoid_: Daze

**Boss Intro**:
The short scene that plays as a Boss rises in its Room: the view settles on the Room between black bars, the Boss arrives (the Brood Mother drops from the ceiling on a thread of silk and lands with a roar; the Cinder Colossus bursts up through the floor in fire and roars; the Rime Lich gathers out of frost over its sigils and rears with a wail; the Hollow Pharaoh is unearthed as the sand drains away into its sigils and bursts up with a dirge; the Tempest Engine is struck down onto its sigils by a storm of bolts; the Carrion Bloom sprouts up through the floor in a cloud of spores) and its name shows. The Wizard is held meanwhile; a confirm or a click skips to the Boss landing.
_Avoid_: Cutscene

**Epithet**:
The line shown under a Boss's name in its Boss Intro, such as the Brood Mother's "Matron of the Deep Nest", or under a Calamity's name in its banner.

**Add**:
An enemy a Boss summons during its fight, rising behind the spawn Telegraph. A Boss's Adds die with it.
_Avoid_: Minion

**Encounter**:
The fight of a guarded Room: the enemies rolled for it when its Floor begins, which spawn once the Wizard is inside and its Doors lock. The Room is cleared when the last is slain, and stays cleared.

**Calamity**:
A rare, deadly turn a guarded Room other than the Boss Room may take as its Doors lock, rolled when its Floor begins and announced by a banner.
_Avoid_: Room event, random event, curse

**Wave**:
One group of the enemies a Calamity sends into its Room, each spawning once the one before is slain.

**Barrage**:
The Lobs a Calamity drops on the Wizard from its Room's ceiling, time after time, while the fight lasts.

**Gold**:
What the Wizard gathers from slain enemies and broken Breakables and spends in the Shop. It is kept from Floor to Floor for the run, in the Wizard's Purse. The Adds of a Boss drop none.
_Avoid_: Money, currency

**Coin**:
Gold lying where an enemy was slain or a Breakable broken. It drifts to the Wizard once near and goes into the Purse.

**Purse**:
The Gold the Wizard carries.
_Avoid_: Wallet

**Health**:
What the Wizard and each enemy have left before they die. Hits and touching an enemy take it, and Burning takes an enemy's. The Wizard's shows as Hearts, two points each.
_Avoid_: HP, hit points

**Grace**:
The moment after the Wizard is hit in which no other hit lands.
_Avoid_: I-frames, invincibility

**Knockback**:
The shove a hit gives the Wizard or an enemy, away from what hit it, dying away over a few ticks.

**Telegraph**:
The warning an enemy gives before it acts, so the player can answer it: the ring of sigils where it is about to spawn, the runner's crouch and the line it will dash along, the spitter's swelling and the line it will fire along, the slag brute's heave, the ash wraith's flare with the spokes of the ring of Shots it will burst, the frost wisp's glow and the line it will fire along, the rime hurler's heave, the puffball's swelling, the thornvine's rattle with the spokes of its fan of thorns, the husk's crouch and the line it will lunge along, a Boss rearing with the spokes of the ring, fan or spiral of Shots it will fire, the Cinder Colossus bracing with the line it will charge along, the line of a Wall of Shots about to be fired, the ring of cracks where a Buried enemy is about to burst up, and the ring on the ground where a Lob will land.

**Shot**:
What an enemy fires at the Wizard, such as the spitter's glob of bile. Walls stop it and steam dissolves it. What a Spell puts into the world is a Projectile, never a Shot.
_Avoid_: Bullet, enemy projectile

**Wall of Shots**:
A row of Shots an enemy fires side by side, all flying the same way, with a gap left open to slip through.

**Buried**:
Said of an enemy swimming under sand or ash, out of reach of the Wizard's Spells, only its wake showing, until it surfaces; anything but sand or ash stops it.

**Lob**:
A glob of a Material an enemy throws, or a Barrage drops, in an arc over everything, landing where it was aimed a moment later: it splashes the Material there as a Deposit and hurts the Wizard it lands on. A Lob of Sparks falls as a bolt of lightning. What a Spell puts into the world is a Projectile, never a Lob.

**Burning**:
Said of the Wizard or an enemy that fire has set alight, or an enemy that has touched a lit brazier's flame: an enemy loses Health now and then, the Wizard none, and it sets alight what burns under its feet, until it burns out or water puts it out.

**Aflame**:
Said of an Enemy Kind that is always Burning yet never hurt by it, such as the cinderling, so it sets alight what burns under its feet. Water puts it out only while it stands in it.

**Shocked**:
Said of an enemy standing in charged water: it loses Health now and then while it stays there. The Wizard is never Shocked.
_Avoid_: Electrocuted

**Pull**:
An enemy dragging the Wizard toward it as it winds up, slower than the Wizard walks, so walking or a Blink escapes it.
_Avoid_: Tractor beam

**Game Over**:
The screen shown when the Wizard's Health runs out. The run is over; the Wizard returns to the Hub, on a new seed, when the player asks.

**Victory**:
The screen shown when the Wizard reaches the foot of the last Floor's Exit Stairs. The run is won; the next begins, on a new seed, when the player asks.
_Avoid_: Win screen

### Play

**Tick**:
One fixed step of the simulation. There are 60 ticks per second of play, and all simulation time is counted in ticks.
_Avoid_: Timestep

**Tick Input**:
The player's abstract intent for one tick: movement, the Aim, the held cast input, pointer presses, releases and drags, confirm and pause. The simulation sees only Tick Inputs, never devices.
_Avoid_: Input frame, input event

**Time Scale**:
How many ticks run per sixtieth of a second of real time. Slow motion lowers it, while every tick stays the same size.
_Avoid_: Time dilation, game speed

**Standstill**:
A stretch of ticks on which the world does not advance while the interface and Tick Inputs still run, such as a Wand being edited on the Wand Editing Screen. The Pause Menu runs no ticks at all.
_Avoid_: Slowdown, world pause

**Hitstop**:
A Standstill of a few ticks when a blow lands, such as an enemy slain or the Wizard knocked, so the blow is felt.
_Avoid_: Freeze frame, hit pause

**Pause Menu**:
The menu Esc opens during play. The game is frozen completely while it is open, and no tick runs.
_Avoid_: Options menu, escape menu

**Spell Choice**:
The screen a run opens on, where the player picks the one Starting Spell the Wizard's Wand begins with. It holds the world in a Standstill until a Spell is chosen.
_Avoid_: Loadout, class select

**Starting Spell**:
One of the Spells offered on the Spell Choice: Fireball, Spark Bolt or Lightning.

**Wand Editing Screen**:
The screen that shows the Wizard's Wand whole, its Wand Stats and every place in Wand order, where its Spells are reordered or dropped. It opens only in a Room without enemies, and holds the world in a Standstill while open.
_Avoid_: Inventory

**Settings**:
The player's choices of volume, display, frame pacing, feel and lighting. They are kept in their own file in the app-data folder and never reach the simulation.
_Avoid_: Preferences

### Art and sound

**Art Script**:
Code that deterministically draws a Sprite. It is the only source of truth for that art.
_Avoid_: Asset source, generator

**Sprite**:
An image of an Entity, a prop or an interface element, baked from an Art Script.
_Avoid_: Texture, image, asset

**Atlas**:
The packed runtime image of every baked Sprite, together with the manifest that names where each Sprite sits in it.
_Avoid_: Sprite sheet, texture atlas

**Ramp**:
An ordered run of palette colors that a surface is shaded along, darkest first. Values between two colors are dithered, never blended into new colors.
_Avoid_: Gradient

**Contact Sheet**:
One labeled image that shows every baked Sprite, enlarged, so all the art can be reviewed at a glance.
_Avoid_: Sprite sheet (that is the packed runtime image), preview

**Sound Script**:
Code that deterministically synthesizes the sound of one Sound Cue, or one Stem. It is the only source of truth for that sound.
_Avoid_: Sound asset, SFX file

**Sound Cue**:
A moment of play that a sound effect answers, such as a footstep or a Reaction. Scenes raise them; the shell plays the baked sound for each.
_Avoid_: Sound event, SFX trigger

**Mixer**:
The shell's single path for all sound. It decides which Sound Cues are heard, how loud and where, and keeps the sum from clipping.
_Avoid_: Audio engine, sound manager

**Stem**:
One loopable layer of the generative music (the drone, the combat pulse, the surge) or of the Ambience, baked from a Sound Script. The Mixer plays the Stems in step and fades them by play state.
_Avoid_: Track, music loop

**Ambience**:
The background sound of where the Wizard stands, such as water dripping in a damp Room or fire crackling nearby: Stems heard with the sound effects, not the music, faded in and out by the place.
_Avoid_: Room tone, ambient track

**Intensity**:
How thick a fight is, 0 to 100: higher with every enemy left and with the Wizard low on Hearts, and full against a Boss. It fades the combat pulse and the surge in, and is 0 outside a fight.
_Avoid_: Threat level, combat level

**Voice**:
One sound playing in the Mixer. Each Sound Cue may hold only a limited number of Voices at once.
_Avoid_: Sound channel

**VFX**:
Visuals drawn at runtime that are neither Cells nor Sprites, such as particles, lights, glows and weather.
_Avoid_: Particles (as the category name)

**Light Field**:
Light baked Chunk by Chunk from the lights that never move there, with the shadows walls and props cast and the ambient occlusion where the Ground meets them, kept until what it was baked from changes.
_Avoid_: Lightmap

**Lantern**:
The light the Wizard carries, cast from its feet so what stands round it throws shadows; it swings behind when the Wizard sets off and ahead when it stops. Presentation only.

**Spell Effect**:
How a Spell's Projectile looks in the world beyond its Sprite: the colors of its glow and flashes, the motes it trails, the sparks its hits throw. Presentation only.

**Explosion**:
The VFX of a Blast, or of an enemy slain: a white-hot core, a ring racing out over the ground, sparks, embers, stone chips and smoke, with a Light Flash casting shadows. Presentation only; it hurts nothing.

**Arc**:
The VFX of a Chain: a jagged bolt of lightning from one body to the next, flickering into a new shape each tick, flashing where it strikes. Presentation only.

**Light Flash**:
The short flare of light at a hit or an explosion: bright at once, then fading like a cooling fireball, casting shadows while it lasts. Presentation only.
_Avoid_: Flash light, screen flash (that is the whole view turning white)

### Tooling

**Input Log**:
The Tick Input of every tick, together with the Scene and seed the simulation started from.
_Avoid_: Input history, input file

**Replay**:
Re-simulating an Input Log from its seed. It reproduces the simulation exactly, tick for tick.
_Avoid_: Playback

**Scene**:
A named setup that runs headless from a seed, used by the game, the render tool and tests.
_Avoid_: Demo, sandbox

**State Hash**:
A single number summarizing the entire simulation state. Equal hashes after the same ticks mean the runs are identical.
_Avoid_: Checksum, world hash

**State Dump**:
A human-readable text listing of the simulation state at one tick, including its State Hash.
_Avoid_: State log

**Golden Snapshot**:
An approved render or State Hash, committed to the repo, that tests compare against exactly.
_Avoid_: Reference image, baseline image

### Mods

**Mod**:
A folder of code and assets, loaded at start, that adds to or changes the game.
_Avoid_: Plugin, addon, DLC

**Registry**:
The open list of one kind of content, such as the Scenes, that the base game and Mods add to.
_Avoid_: Database

**Content**:
Every Registry of one Mod Set, frozen: what every Scene reads its content from.

**Namespaced Id**:
The name of one piece of content, prefixed by the Mod that registered it, such as `wandcrawl:room`.
_Avoid_: Slug

**Load Order**:
The fixed order in which Mods are loaded and register.
_Avoid_: Mod priority

**Mod Set**:
The Mods a game has loaded, in Load Order, named by one hash.
_Avoid_: Modpack

**Mod API**:
The public surface of the game that Mods build on, with its own version.
_Avoid_: SDK
