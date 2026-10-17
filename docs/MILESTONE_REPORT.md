# Milestone report — vertical slice 0.2 (17 October 2026)

Report format from §14 of the design brief: changed files, a behaviour demo, how it was tested, the result, known
issues, assets and licences, and the next smallest task. Section 0 covers the 0.2 update; sections 1–7 are the 0.1
report, updated where 0.2 changed something.

## 0a. Update 0.3: sculpted dragons, recorded audio, image-to-3D pipeline

- **Dragon model.** The body is now one smooth signed-distance sculpt meshed with Surface Nets (`DragonSculpt`).
  Torso, chubby belly, cheeks, snout, brows, a hinged jaw, chunky legs with toes and a tapering tail are blended
  into one surface, with carved eye sockets, nostrils and a smiling mouth. It is skinned to the existing DragonRig
  bones, so the stride-locked gait and behaviour are unchanged, and the jaw now chatters when the dragon calls.
  - Skin: scales projected onto the rest pose (no swimming while the body bends) with relief, smooth skin on the
    face and muzzle, and banded belly plates.
  - Details: glossy iris eyes with lids and lashes, fangs and tongue, leaf-shaped ears, bark-ringed horns
    (Forest), a crown of veined leaves, and wings with veined, scalloped, gradient membranes.
- **Audio.** 41 CC0 recordings replace the synth placeholders, curated by `Editor/AudioCurator.cs`: trimmed,
  loudness-matched, loops kept seamless. Sources are in `ASSETS_AND_LICENSES.md`. Baby-dragon voices are shared
  recordings pitched per element.
- **Dragon voices.** The CC0 creature recordings were rejected by ear (they sounded like a cat and a snoring pig).
  The voices are now synthesised the way real voices work: a pulse source, three vocal-tract formant filters with
  vowel shapes, a growl and trill layer, and element colouring. Of three styles on a listening page, the owner
  picked style C ("little growly dragon").
- **Image-to-3D pipeline** (chosen by the owner). Put a Meshy or Tripo model in `ArtSource/Incoming/`, run
  `ModelIntake` (Blender: join, decimate to about 30k triangles, FBX), and `DragonModelImport` turns it into a
  dragon: it detects the facing, scales to baby size and fits the skeleton from the mesh. Steps are in
  `ArtSource/Incoming/README.md`. Tested end to end with a stand-in mesh (`22_autorig_*`, `23_walk_autorig`).
- **Evolution and research plan:** `docs/EVOLUTION_AND_RESEARCH_PLAN.md` (draft, all `[PROPOSED]`).
- **Tests:** autotest 49/49, EditMode 27/27, and the auto-rig check passes in `-artshots`. About 98 FPS average at 1080p
  (119 before); the extra cost is the skinned dragons.

## 0. Update 0.2 — hatching scene, painted graphics pass, characters never hidden

**Behaviour demo.** After you pick a starter, the camera moves to the new **Hatching Nest** at the heart of the Sky
Overlook `[PROPOSED]`: a stone dais with a glowing rune ring, a woven twig nest and eight element crystals. The
chosen element's crystal lights up. The egg (its own pattern per element) floats up, wobbles and knocks, and a soft
heartbeat sounds. **Glowing, irregular cracks spread from one point**, made from a noise-warped Voronoi split of the
shell, never pie slices. Tiny bursts of elemental light flash at the cracks. The egg settles back into the nest with a
puff of dust, the light gathers, and the shell breaks into 9 irregular pieces that tumble away. The pieces come with
an element-specific burst (embers, snowflakes, leaves, wisps, pebbles, sparks, lightning arcs or a wind swirl). The
newborn wakes up curled in the bottom of the shell and gives its first call (a new per-element `newborn` voice).
Then it asks, as in the brief's test dialogue, **"Can I be your magic companion?"** Choosing **"Yes! Let's be
friends forever!"** bonds you, with hearts and a chime, and starts the adventure. **"Not yet, little one"** makes it
curl up and wait in the nest, and you return to the starter choice. If you pick it again, it wakes and greets you
("You came back for me!") instead of hatching again. `Esc` skips the animation, never the choice. Every line is
editable `[PROPOSED]` data in `dragons.json`, and only the Forest line comes from the brief.

**Graphics.** The post-processing never ran in earlier builds: URP stripped the Bloom, depth-of-field and grading
shaders, because the volume is created in code. That is fixed, and `ProjectSetup` keeps it fixed. On top of that
comes a "painted fantasy" pass:
* World-space brushwork variation on every surface.
* Warm sunlight with cool, saturated shadows, a warm terminator band and sky-tinted rim light.
* Atmospheric height and distance haze with sun in-scatter, plus a lower east-south-east sun for side lighting.
* A new painted sky with sun-lit clouds and a warm horizon glow.
* Painted cobblestones (bevels, moss in the gaps) and a brush-stroked ground with sunny and mossy colour zones.
* Trees and bushes with rounded crown lighting and alpha-cut leaf-card shells that sway and glow when back-lit.
* Twice as much grass (in culled chunks), god-ray light shafts, drifting motes, stronger SSAO and tinted outlines.
* Depth of field that follows the camera.
* The camera pitch moves from 48° to 42°, inside the brief's 35–45° range.

**Characters are never hidden.** Trees, bushes, buildings and the fountain fade in a dithered see-through circle
wherever they stand between the camera and the player, the dragon, an NPC or a creature (up to 8 on screen, player
first). Shadows stay. The fade lives in `OcclusionReveal` / `RevealTarget` and the Toon shader.

**Audio.** New hatching sounds (hum, heartbeat, knocks, three crack sounds, shell break, shimmer, bond chime) and a
newborn call per element. A small reverb sits on the music and magical sounds. **Licensed audio drops in by name**:
a file named like a placeholder clip replaces it, with no code change (`Assets/StreamingAssets/Audio/README.txt`).

**Changed / new files.** New: `UI/HatchingScene.cs`, `Dragons/HatchingEgg.cs`, `World/HatchingNest.cs`,
`Rendering/OcclusionReveal.cs`, `Resources/Shaders/Egg.shader`, `StreamingAssets/Audio/README.txt`. Reworked:
`Toon.shader`, `Sky.shader`, `EnvironmentBuilder`, `TextureFactory`, `MaterialLibrary`, `PropFactory`,
`IslandBuilder`, `VfxFactory`, `SynthAudio`, `AudioDirector`, `GameBootstrap`, `CameraRig`, `GameData` and
`dragons.json`, `AutoTest`, `ProjectSetup`, `BuildScript`, the URP global settings and the PC renderer (SSAO).

**Tests.** See section 4: the autotest now also plays the hatching scene end to end, with both answers, and checks
the see-through reveal.

## 1. Behaviour demo (one paragraph)

The game opens on a title screen orbiting Mother Island. **New Adventure** leads to the Sky Overlook, where all
**eight elemental baby dragons** (Fire, Ice, Forest, Shadow/Ghost, Rock, Mechanical, Lightning, Air) wait on
pedestals. Each has a personality, a special move and stats. After choosing one, the tamer spawns at the fountain
plaza with the baby dragon trotting alongside. The dragon's legs are animated and locked to its stride, so its feet
don't slide. It keeps a comfortable distance, naps when left alone, and pops back beside you if it gets stuck.
Master Rowan runs a short tutorial chain: talk → gather Sunpetal Flowers in the Mossy Glade → turn in → feed your
dragon a treat → calm three Grumpy Shroomlings → study *Forest Studies I* at the Dragon Academy → review your rank.
Combat is real time and cooperative. You click a creature and press `1` for your dragon's elemental special move,
`2` for your Spark Bolt and `3` for Healing Bloom. Shroomlings notice you with a "!" and a musical sting, then puff
spores inside a glowing circle that fills up, which you can step out of. HP, cooldowns, projectiles, elemental
multipliers, XP, drops and same-rank wins all come from an authoritative simulation. Defeated creatures are
**calmed** and hop away happily, which suits the children's mode. If you faint, you wake gently at the fountain.
Everything is saved: rank, XP, wins, research, quests, the 20-slot Storage Ring, coins, bond and position.

## 2. Milestone status

| Milestone | Status | Evidence |
|---|---|---|
| **P0** Foundation | ✅ Done | New Unity 6000.6.5f1 URP project with Git, PC and Android settings, a bootstrap scene, data definitions loaded from JSON, and EditMode tests. |
| **P1** Scale & small Mother Island slice | ✅ Done | Irregular floating island, plaza and fountain, cobblestone roads, Dragon Academy, Forest Shop, trees, the player, a Forest dragon, 3 NPCs, a hostile creature, an in-scene scale chart (`F1`), boundaries and depth. |
| **P2** Player movement | ✅ Done | 8-direction camera-relative movement, sprint and dodge, stride-locked walk and run animation, collisions, fall recovery. Tested in the PC build. |
| **P3** Dragon movement — *key gate* | ✅ Done | Real procedural leg cycles locked to distance (43.6 gait cycles over 23.7 m in the test). Turning, idle, nap, follow distance (stopped 1.66 m away) and stuck recovery. |
| **P4** One complete battle | ✅ Done | Aggro, alert, telegraphed attack, dragon skill plus tamer spells, HP and cooldowns, elemental matrix, XP and drops, victory, and gentle defeat. |
| **P5** Reactive sound & HUD | ✅ Done (placeholder audio) | Music state machine (explore → alert → combat → victory), crossfades, zone ambience, 3D fountain and waterfalls, a distinct voice per dragon element, NPC babble with ducking, footsteps, a full HUD, touch layout, volume sliders and captions. |
| **P6** PC build + Android device smoke test | 🟡 Partial | The Windows build runs at about 116 FPS at 1080p on an RTX 5050 laptop. The **Android APK builds successfully** (IL2CPP ARM64, 31 MB). **Not yet tested on a Galaxy S20**, which needs the physical device. |
| **P7** Core progression slice | ✅ Mostly | Storage Ring (20×20) with stacking, splitting, drag and drop and use. Mentor quest chain, gathering, school and shop interactions, versioned save/load, and the F→E requirement checks. The **Forest guardian is intentionally absent**, so promotion to E is correctly blocked. |
| P8 Complete Mother Island | ⏳ Next | Bank, auction house, the other 7 element shops, portal terrace and sanctuary are not built yet. |
| P9 Forest Isle | ⏳ Planned | Shown only as a distant dragon-head isle and in the telescope view. |
| P10–P11 | ⏳ Planned | Other isles, higher ranks, riding and flying, multiplayer. |

## 3. Quality gates (§15)

| Gate | Result |
|---|---|
| 1 Sliding dragon | **Pass.** The gait phase advances with distance travelled, and the stance foot moves backwards at ground speed. The autotest measures it. |
| 2 Proportion drift | **Pass.** Player 1.67 u (hair included), door 2.2 u, trees 4 / 7 u, roads 3.5–4.2 u. The dragon measures 0.75 u including crest and horns; the top of its head is about 0.61 u. See `screenshots/10_scale_lineup.png`. |
| 3 Impassable decorative hub | **Pass.** Every building in the slice has a working door: the Academy door opens the Academy, the Shop door opens the shop. The notice board and fountain can be used too. |
| 4 Empty giant island | **Pass.** Only the tested slice exists. The distant isles are scenery and aren't reachable. |
| 5 Android broken | **Not proven.** It needs a Galaxy S20 test. |
| 6 Effect without state | **Pass.** VFX only react to `CombatSimulation` events. Tests confirm HP, XP, wins and drops change. |
| 7 No atmosphere | **Pass (placeholder).** Audible transitions between explore, alert, combat and victory. |
| 8 Future-3D trap | **Pass.** Combat, inventory, progression, quests and saves are pure C# and unit-tested without rendering. |
| 9 Unlicensed assets | **Pass.** No third-party assets at all. See [ASSETS_AND_LICENSES.md](ASSETS_AND_LICENSES.md). |
| 10 Kids vs adult tone | **Pass.** Creatures are *calmed*, never hurt graphically. Defeat is a gentle faint. |

## 4. How it was tested

* **Windows executable, scripted end-to-end run** (`-autotest`), 0.2: **49 / 49 checks passed** with no runtime errors
  (0.1: 41 / 41). New checks cover the egg cracking, the shell breaking into 9 irregular pieces, the newborn
  appearing, the question being asked, "Not yet" returning to the starter screen without starting a game, the
  reunion greeting, acceptance starting the session, and trees fading when they hide the player. Performance stays
  at **119 FPS** average at 1080p on the RTX 5050 laptop, with the worst frame at 16.7 ms (v-sync).
  See `autotest_report.json`. It covers 8-direction movement, the player and dragon gait locks, follow distance,
  scale, dialogue and choices, quest chain progression, gathering into the ring, turn-ins, feeding the dragon,
  three real combat victories (damage events, projectiles, telegraphs, XP, same-rank wins, drops), the Academy door,
  research, the rank gate, faint and respawn, and a save → load round trip.
* **EditMode unit tests:** **27 / 27 passed** in 0.2 (`editmode_results.xml`). They cover the Storage Ring rules
  (20 slots, 20 per stack, non-stackables, atomic add and remove, move, merge, swap, split, save validation),
  progression (same-rank-only wins, every promotion requirement, the guardian gate, 10 tiers), quests (progress,
  turn-in, chaining, save), combat (windup, cooldown, range, projectile travel, dodging telegraphs, element matrix,
  defeat), saves (round trip, backup, corrupt-file fallback, v1 → v2 migration) and data integrity.
* **Android:** `Builds/Android/DragonCompanion.apk` built successfully (IL2CPP, ARM64, 31 MB, 0 errors) in about 6 minutes.
  It has **not** been installed on a device yet, so the Android quality gate stays open until the S20 test.

## 5. Decisions, conflicts and proposals

* **"3D MMORPG" request vs. the brief ("2.5D, no multiplayer in the first slice").** Characters and world are real
  3D models, viewed through the brief's fixed angled camera (about 48° down, north-up, zoom only). That gives both
  the 3D look and the readable isometric framing. Multiplayer is **deferred by design** (brief §12): personal and
  shared state are already separated in the save model, so a server can be added later.
* **The brief asks to inspect an existing "new 2.5D Unity project" first.** None existed under `D:\ClaudeCode`, so
  this is a fresh project. No older 3D project was touched.
* **Reference images vs. the brief:** the island plan shows Water and Light shops, and a Water dragon. The brief
  confirms 8 elements (Water is an optional 9th) and different shops. **I followed the brief.** The images guided
  the art style and layout only.
* **Everything not confirmed in the brief is marked `[PROPOSED]`** in the data files, including: dragon names
  (Ember, Frost, Sprout, Shade, Pebble, Cog, Zap, Breeze), NPCs (Master Rowan, Professor Lumi, Fern), the Grumpy
  Shroomling, every ability name and number, the element multipliers, item names and values, the "Coins" currency
  placeholder, XP thresholds, quest texts and the Mother Island layout coordinates.

## 6. Known issues and limitations

* Audio is **procedural placeholder** synthesis. Volume categories are applied in code; no AudioMixer asset yet.
* The hatching scene is a `[PROPOSED]` onboarding (brief §5): its lines, the nest location and the "waits in the nest"
  behaviour need design approval. The waiting hatchling is remembered only until the game closes. No naming screen.
* Graphics are still fully procedural. The painted look comes from shaders and generated textures. A further big
  jump (WoW-level hand-painted textures and sculpted models) needs real art assets from an artist or a licensed pack.
* The UI uses OS fonts (Georgia and Trebuchet on Windows), with fallbacks on Android. Fonts can be bundled later
  once a licence is chosen.
* Android performance and safe areas are untested on hardware. The minimap renders every third frame and depth of
  field is off on mobile; tuning will need profiling on the S20.
* Overflow rewards go to a Bank inventory, but the Bank building itself is P8.

## 7. Next smallest tasks

1. **P6:** install the APK on the Galaxy S20 and check touch controls, safe area, FPS, audio, and that settings persist.
2. **P8 slice:** add the Bank building (deposit and withdraw) and the portal terrace, reusing the building factory.
3. Replace the placeholder audio with licensed music, ambience and voices (drop-in by name), logged in
   `ASSETS_AND_LICENSES.md`.
4. Rebuild the Android APK with the 0.2 shaders and profile the painted pass on the S20. The grass is already reduced
   on mobile.
