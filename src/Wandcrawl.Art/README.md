# Wandcrawl.Art

All art and sound as code (ADR 0001): Art Scripts that draw Sprites, Sound Scripts and the synthesizer, the bake, and the PNG encode and decode used for baked output, headless renders and snapshot tests.

## Allowed dependencies

- `Wandcrawl.Core` (raster primitives in `Wandcrawl.Core.Raster`, `Rng` for seeded variation, `SpriteNames`, `SoundCue`, `MusicStem`).
- `StbImageSharp` and `StbImageWriteSharp` (public-domain PNG decode and encode, no native code).
- `Microsoft.CodeAnalysis.BannedApiAnalyzers` (build-time only).
- Never MonoGame, `Wandcrawl.Game` or `Wandcrawl.Tools`. Enforced by `tests/Wandcrawl.Tests/Architecture`.

Adding a dependency is an architecture change (ADR 0004).

## Layout

| Folder | Namespace | Holds |
|---|---|---|
| `Output/` | `Wandcrawl.Art.Output` | `PngFile`: write a `Framebuffer` to PNG and read one back, bit-exact. |
| `Scripts/` | `Wandcrawl.Art.Scripts` | The Art Scripts and what they draw with: `Canvas` (lit shapes shaded along Ramps in solid bands with dithered seams, rim light, outlines, hit flashes), `Palette` (every Sprite color, as Ramps), `Sprite` (name, pixels, pivot), and one script per group: `WizardScript` (the Wizard's 17x23 frame, pivot, `Gait`, rim light, outline, hit flash and marker ring) over `EmberwrightScript` (the Wizard's look: the pointed hat, beard and indigo robe, hands empty), `EnemyScripts` (the `chaser`, the `runner` and the `spitter`, two walk frames and a hit flash each, the Bosses `brood-mother`, `cinder-colossus` and `rime-lich`, two frames of a swelling pulse, its hit flash, rearing and fallen, the Ember Depths' `cinderling`, `slag-brute` and `ash-wraith`, and the Rime Hollows' `shardling`, `frost-wisp` and `rime-hurler`), `TombEnemyScripts` (the Sunken Tombs' `tomb-shroud`, `dune-lurker` and `sand-seer` and their Boss `hollow-pharaoh`, each two walk frames, a hit flash, rearing and fallen, the dune lurker's fallen frame its back above the sand), `CombatScripts` (the spitter's Shot, the spawn Telegraph's ring of sigils and the Hearts, full, half and empty), `PropScripts` (statues and braziers, cold or burning in two frames), `DressingScripts` (Room dressing: a banner and a torch for the north wall, candles, an urn, a coffin, a barrel, crates, a stalagmite, glowing mushrooms, reeds, the Brood Mother's egg sac, and flat on the ground bones, a crack, a rug, pebbles, a sheet of silk and a cobweb; a Door's iron gate, across and along, shut and its leaves sliding apart, and a locked Door's seal), `StairsScripts` (the Stairwell over the exit stairs: its rim and steps, its rim alone, its sigils in pulsing frames, its red ward and its two posts, crystal lit and dark), `UiScripts` (panels, plain and gold-rimmed, the bar well, the pointer, the Mana gem and the minimap's marks), `WandScripts` (the Wand floating by the Wizard, a wooden rod under a burning orb in `SpriteNames.WandDirections` directions, pivoted on the orb; the Projectiles facing eight ways (Spark Bolt, Bouncing Burst, a zigzag of Lightning, a Fireball trailing flame), each Spell's interface icon, a stronger form marked with a gold cross, the Reticle and the Training Dummy with its hit flash). `ArtScripts.All(seed)` runs them all. |
| `Synth/` | `Wandcrawl.Art.Synth` | `Sound` and `Layer` (a sound as layers: a source with unison, glide, vibrato, FM and ring modulation, a resonant filter with sweeps and a slow wobble, drive, an envelope; with an optional `Echo` and `Space` reverb and a loudness), `Synthesizer` (renders a sound and levels it to its loudness under the ceiling), `Dsp` (band-limited wavetables, the `Svf` filter, the `Reverb`), `Meter` (short-term and integrated loudness, peak, DC, loop seams), `SoundScripts` (the Sound Script of every Sound Cue, the Brood Mother's roar, ring burst, landing and fall the Cinder Colossus's roar and wall slam, the Rime Lich's wail and the Hollow Pharaoh's dirge among them, and how many variations it bakes), `MusicScripts` (the Sound Scripts of the Stems: the drone, the combat pulse and the surge over it, and the Ambience of dripping water and crackling fire), `WavFile` (16-bit PCM, mono or stereo, encode and decode). |
| `Bake/` | `Wandcrawl.Art.Bake` | `ArtBake` (the atlas in memory, writing the bake, loading it back), `AtlasPacker` (shelf packing in a fixed order), `ContactSheet`. |

## Entry points

- `PngFile.Write(framebuffer, path)` and `PngFile.Read(path)`.
- `ArtBake.Atlas(seed)` builds the atlas of every Sprite in memory (tools and tests draw with it). `ArtBake.Write(folder, seed)` writes `atlas.png`, `atlas.txt` (the manifest read by `SpriteAtlas.ParseManifest`) and every sound (`sfx/{cue}-{variation}.wav`, `music/{stem}-{variation}.wav`); `ArtBake.WriteSheet(path)` the Contact Sheet. `ArtBake.Sounds(seed)` renders every sound into a `SoundBank` in memory, exactly as the bake writes it (tests mix with it). `ArtBake.LoadSounds(folder, out problem)` loads the baked sounds as Core's `SoundBank` for the Mixer, silent where a file is missing or unreadable, saying which. `ArtBake.TryLoad(folder, out problem)` loads a bake for the game, refusing a missing, unreadable or stale one with the reason. `ArtBake.DefaultFolder` is `artifacts/bake`.
- `SoundScripts.Render(cue, variation, seed)` and `MusicScripts.Render(stem, variation, seed)`.

## Conventions

- Art Scripts are deterministic: same inputs, same pixels. `BannedSymbols.txt` applies here as in Core. Seeded variation comes from `Rng.Stream(seed, "art.<group>")`; shapes use no platform trigonometry (`ArchitectureTests.Art_scripts_and_core_use_no_platform_math`), so bakes match across machines.
- Every Sprite is named in `SpriteNames` (Core); the Art Scripts bake exactly those names, and a test checks the atlas holds all of them and nothing else. New content that draws a Sprite adds its name there first.
- Light comes from the top left. Shade through `Canvas` along a `Palette` Ramp, finish with a dark `Outline`, keep pixels opaque or empty, and check the Contact Sheet and a render at 1x against the art direction in `docs/design/vision.md`.
- Enemies face right (the view mirrors them) and have `SpriteNames.EnemyFrames` walk frames plus a hit flash with the same silhouette; an enemy in `SpriteNames.Posed` (the Bosses and the Sunken Tombs' enemies) also draws a windup frame and a fallen one. The Wizard keeps the Emberwright look in `WizardScript`'s frame and holds nothing: the Wand is its own Sprite, pivoted on its orb, which the scenes float by the Wizard along the Aim. The orb is where the scenes put its light and where Projectiles leave from.
- Interface frame Sprites (panels, bar well) repeat their middles when drawn larger (`UiArt.Frame`), so their middles and edges must tile.
- Sound Scripts: one per `SoundCue`, named by `SoundCues.FileName`, and one per `MusicStem`. Each variation draws from `Rng.Stream(seed, "sound.<cue>.<variation>")` (Stems: `"music.<stem>.<variation>"`), so a bake is the same on every run of one machine. Every sound has its own loudness instead of one peak; keep the hierarchy (footsteps and the interface lowest, then the cast, under every Spell's impact, under a hit on a body, under a slaying; the Ambience under the music) and keep most energy in the mids.
- A Stem is one loop of `MusicScripts.LoopFrames`, rendered over two loops with the second kept; its beds must not glide or wobble their pitch across the loop. Check a change with `Meter` on the baked WAVs; tests hold every sound to its loudness, under the ceiling, without DC or clicks, and every Stem to a seamless loop.
- Draw into `Framebuffer` with the shared primitives in `Wandcrawl.Core.Raster`. Add a primitive to Core when both the world renderer and Art Scripts need it.
- Baked output (PNG atlases, manifests, WAV) goes under `artifacts/` and is never committed.
- Never hand-edit baked files; change the script and rebake.
- Namespaces match folders.
