# Milestone report — vertical slice 0.1 (17 October 2026)

Report format from §14 of the design brief: changed files, a behaviour demo, how it was tested, the result, known
issues, assets and licences, and the next smallest task.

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

* **Windows executable, scripted end-to-end run** (`-autotest`): **41 / 41 checks passed** with no runtime errors.
  See `autotest_report.json`. It covers 8-direction movement, the player and dragon gait locks, follow distance,
  scale, dialogue and choices, quest chain progression, gathering into the ring, turn-ins, feeding the dragon,
  three real combat victories (damage events, projectiles, telegraphs, XP, same-rank wins, drops), the Academy door,
  research, the rank gate, faint and respawn, and a save → load round trip.
* **EditMode unit tests:** **27 / 27 passed** (`editmode_results.xml`). They cover the Storage Ring rules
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
* No hatching cinematic yet (the brief's "Can I be your magic companion?" scene is still a proposal). No naming screen.
* The UI uses OS fonts (Georgia and Trebuchet on Windows), with fallbacks on Android. Fonts can be bundled later
  once a licence is chosen.
* Android performance and safe areas are untested on hardware. The minimap renders every third frame and depth of
  field is off on mobile; tuning will need profiling on the S20.
* Overflow rewards go to a Bank inventory, but the Bank building itself is P8.

## 7. Next smallest tasks

1. **P6:** install the APK on the Galaxy S20 and check touch controls, safe area, FPS, audio, and that settings persist.
2. **Hatching and bonding scene** for the chosen starter (organic egg crack, newborn voice, accept / "Not yet").
3. **P8 slice:** add the Bank building (deposit and withdraw) and the portal terrace, reusing the building factory.
4. Replace the placeholder audio with licensed music, ambience and voices, logged in `ASSETS_AND_LICENSES.md`.
