# Assets and licences log

Rule from the brief: never ship assets with unclear rights, and never buy paid assets without permission.
**No third-party art, audio or font files are included in this project.**

| Asset | Source | Rights | Status |
|---|---|---|---|
| All 3D models (island, buildings, props, trees, 8 dragons, tamer, NPCs, Shroomling, distant isles) | Generated at runtime by code in `Assets/Game/**/*Factory.cs` and `IslandBuilder.cs` | Original work in this repo | Production-capable style; iterate freely |
| Textures (painted cobblestone, roof tiles, bricks, planks, painted ground, paint-variation noise, leaf clumps, light shafts, particles) | `Rendering/TextureFactory.cs` | Original | OK |
| Dragon eggs (organic Voronoi shell, per-element patterns) and the Hatching Nest | `Dragons/HatchingEgg.cs`, `World/HatchingNest.cs` | Original | OK |
| UI sprites and icons | `Rendering/TextureFactory.cs`, `UI/IconLibrary.cs` | Original | OK |
| Shaders (painted toon, egg, water, sky, particle, ground marker) | `Resources/Shaders/*.shader` | Original, built on URP shader library includes | OK |
| Music, ambience, SFX (incl. hatching sounds), creature and NPC voices | `Audio/SynthAudio.cs` (procedural synthesis with a small reverb) | Original | **PLACEHOLDER**: replace with licensed production audio (ticket: AUDIO-001). Drop-in by name is supported, see `Assets/StreamingAssets/Audio/README.txt` |
| **Licensed audio (0.3)**, built by `Editor/AudioCurator.cs` into `Resources/Audio/*.wav` from the downloads in `ArtSource/AudioDownloads/` | See the audio table below | All **CC0** (public domain, commercial use, no attribution required) | In use; replaces the matching synth placeholders by name |
| Fonts | Operating-system fonts loaded at runtime (`Font.CreateDynamicFontFromOSFont`), not bundled | Not redistributed | Choose and bundle a licensed font before release (ticket: FONT-001) |
| Unity packages (URP 17.6, Input System 1.20, AI Navigation 2.0.15, uGUI 2.6, Test Framework 1.8) | Unity Package Manager | Unity Companion / Unity terms | OK |

Design reference images supplied by the owner were used only as **style references**. They are not part of the
project files.

## Licensed audio sources (all CC0, downloaded 17 Oct 2026)

Every file was checked on its page; the Kenney zips also contain `License.txt` ("Creative Commons Zero, CC0"). Credit is
not required, but the authors appreciate it, so a credits screen should list them.

| Game clip(s) | Source | Author | Page |
|---|---|---|---|
| `music_explore` | Medieval: The Bard's Tale (loop) | RandomMind | https://opengameart.org/content/medieval-the-bards-tale |
| `music_combat` | Fairy Battles (loopable) | MintoDog | https://opengameart.org/content/fairy-battles |
| `jingle_victory` (first 7 s) | Medieval: Victory Theme | RandomMind | https://opengameart.org/content/medieval-victory-theme |
| `quest_done` (first 6 s) | Orchestral Excitement [0:30] | Dizzy Crow | https://opengameart.org/content/orchestral-excitement-030 |
| `stinger_alert`, `quest_new`, `bond_chime` | Music Jingles | Kenney | https://kenney.nl/assets/music-jingles |
| `amb_glade` | Forest Ambience (seamless loop) | TinyWorlds | https://opengameart.org/node/23888 |
| `step_grass*`, `step_stone*`, `hit`, `hit_heavy`, `hit_magic` | Impact Sounds | Kenney | https://kenney.nl/assets/impact-sounds |
| `click`, `target`, `open`, `close`, `error`, `quest_ready`, `pickup` | Interface Sounds | Kenney | https://kenney.nl/assets/interface-sounds |
| `coin` | RPG Audio | Kenney | https://kenney.nl/assets/rpg-audio |
| `whoosh`, `dodge` | Swishes Sound Pack | artisticdude | https://opengameart.org/content/swishes-sound-pack |
| `cast`, `spark`, `heal_cast`, `hatch_shimmer` | Magic Spell SFX | JaggedStone | https://opengameart.org/content/magic-spell-sfx |

Downloaded but not used (CC0): rubberduck's 80 creature SFX (tried as dragon voices, rejected: they sound like a cat
and a snoring pig), Medieval: Exploration, Medieval: Battle (RandomMind), Alert Music (Muerteloca12),
Kenney UI Audio. Still synthesised: the baby dragon voices (a source-filter voice synth, style C "little growly dragon", chosen by ear on `docs/audio_audition/index.html`), egg cracks, meadow, fountain and waterfall loops, NPC babble (the good CC0 sources
for those are on Freesound, which needs an account).
