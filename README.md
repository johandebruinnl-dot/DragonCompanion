# Dragon Companion: The Lost Isles

A cheerful, colourful, cartoon dragon-tamer RPG for **Windows PC first and Android**. The design brief lives in
[docs/DESIGN_CONTEXT_v3.1.txt](docs/DESIGN_CONTEXT_v3.1.txt). This repository is the **new Unity project** described
there. It is built milestone by milestone, as the brief requires, instead of generating the whole world at once.

> **Current state: a playable vertical slice of Mother Island (milestones P0–P5, plus the core loop of P7), with the
> `[PROPOSED]` hatching and bonding scene and a painted-fantasy graphics pass (0.2).**
> All 3D models, textures, icons, UI, effects, music, ambience and voices are **generated procedurally in code**,
> so there are no third-party art files. See [docs/MILESTONE_REPORT.md](docs/MILESTONE_REPORT.md) for what was built,
> how it was tested, and what comes next.

![Title](docs/screenshots/01_title.png)

| | |
|---|---|
| ![Starter select](docs/screenshots/02_starter_select.png) | ![HUD](docs/screenshots/03_hud_spawn.png) |
| ![Combat](docs/screenshots/06_combat_telegraph.png) | ![Map](docs/screenshots/09_map.png) |
| ![Egg cracking](docs/screenshots/11_hatch_crack.png) | ![Hatched](docs/screenshots/13_hatch_question.png) |

## Run it

* **Play the Windows build:** `Builds/Windows/DragonCompanion.exe` (created by the build command below; the
  `Builds/` folder is not version-controlled).
* **Play in the Unity Editor:** open the project in **Unity 6000.6.5f1**, open `Assets/Game/Scenes/Main.unity`
  and press Play. The whole world is generated at start-up, so the scene only holds a `GameBootstrap` object.

## Controls (PC)

| Action | Keys |
|---|---|
| Move (8 directions) / sprint | `WASD` or arrow keys / hold `Shift` |
| Interact (talk, gather, enter, read) | `E` (or click the prompt) |
| Target a creature | Left-click it, or `Tab` for the nearest |
| Dragon's special move / Spark Bolt / Healing Bloom / Healing Tonic | `1` / `2` / `3` / `4` |
| Dodge (short invulnerability, uses stamina) | `Space` |
| Pet or feed your dragon | `F` |
| Storage Ring / Journal / Map / Rank / Settings | `I` / `J` / `M` / `R` / `Esc` |
| Advance dialogue / pick a choice | `Space`, `E` or click / `1`–`3` |
| Zoom / show the scale chart | Mouse wheel / `F1` |
| Hatching scene: answer / skip the animation | `1` accept, `2` "Not yet, little one" (or click) / `Esc` |

**Android:** a virtual joystick and large touch buttons appear automatically on touch devices. You can also force
them on or off in Settings. Touch input goes through the same `InputAdapter` as the keyboard.

## Build and test (command line)

```bash
"C:/Program Files/Unity/Hub/Editor/6000.6.5f1/Editor/Unity.exe" -batchmode -quit -projectPath . -executeMethod DragonCompanion.EditorTools.BuildScript.BuildWindows -logFile Logs/build.log
```

```bash
"C:/Program Files/Unity/Hub/Editor/6000.6.5f1/Editor/Unity.exe" -batchmode -projectPath . -runTests -testPlatform EditMode -testResults Logs/editmode.xml -logFile Logs/tests.log
```

```bash
Builds/Windows/DragonCompanion.exe -autotest -shotdir Logs/autotest -savedir Logs/autotest/save -screen-width 1920 -screen-height 1080 -screen-fullscreen 0
```

The last command plays the game by itself through the real input layer. It covers the hatching scene (both
answers), movement, trees fading when they hide characters, the dragon following, dialogue, gathering, quests, real
combat, research, fainting and respawn, and save/load. It writes screenshots and
`autotest_report.json`, and exits with 0 if every check passed. The Unity menu also has
**Dragon Companion → Build Windows / Build Android (APK)**.

* `-artshots` instead of `-autotest` captures the title, starter, hatching and an art tour of the island.
* Add `-buildPath Builds/Preview/DragonCompanion.exe` to the build command to build a second copy (for example while
  the normal build is running).

### Image-to-3D character models

Put a generated model (FBX, GLB or OBJ) in `ArtSource/Incoming/`, named for example `ForestDragon.fbx`. Then run
**Dragon Companion → Art → Process incoming models**, or the batch method
`DragonCompanion.EditorTools.ModelIntake.ProcessIncoming`. The game fits its own skeleton and animation to it. See
`ArtSource/Incoming/README.md`.

### Replacing the placeholder audio

Most sounds are already licensed CC0 recordings: `Editor/AudioCurator.cs` builds them into `Resources/Audio`. Every
remaining sound is a named placeholder. Drop a licensed `.ogg` / `.wav` / `.mp3` with the same name into
`Builds/Windows/DragonCompanion_Data/StreamingAssets/Audio/` (no rebuild) or `Assets/Game/Resources/Audio/` (all
platforms). The full list of names is in `Assets/StreamingAssets/Audio/README.txt`; log every file in
`docs/ASSETS_AND_LICENSES.md`.

## Project layout

```
Assets/Game/
  Core/          bootstrap, session orchestration, events, save service, noise utils
  Data/          definition classes + GameData loader
  Resources/Data editable JSON data (elements, dragons, abilities, items, enemies, ranks, quests, dialogue, shops)
  Resources/Shaders  toon (outline + soft shadows), water, sky, particle, ground-marker shaders
  Rendering/     MeshBuilder, procedural textures and icons, material library
  World/         Mother Island builder + layout, props, buildings, environment and sky, interactables
  Characters/    tamer and NPC models and rigs, input adapter, camera rig, player controller
  Dragons/       procedural baby dragon (8 elements), stride-locked rig, companion AI
  Enemies/       Shroomling model and rig, enemy AI
  Combat/        frame-rate independent CombatSimulation + presentation (VFX, numbers, telegraphs)
  Inventory/     20-slot Storage Ring (stacks up to 20) — pure C#
  Progression/   rank ladder F → Legendary, same-rank wins, promotion gate — pure C#
  Quests/        quest service + dialogue service — pure C#
  Audio/         procedural synth (music, ambience, SFX, voices), audio director, footsteps
  UI/            HUD, minimap, dialogue, panels, title and starter screens, touch controls
  Testing/       AutoTest (runtime end-to-end test)
  Tests/EditMode NUnit tests for the gameplay rules
  Editor/        project setup + build scripts
```

Gameplay rules, saves, progression and combat are **independent of rendering**. That makes the future full-3D or
multiplayer work described in the brief practical.
