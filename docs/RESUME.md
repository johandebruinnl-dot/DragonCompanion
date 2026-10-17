# Resume notes (paused 2026-10-17, account usage limit)

## Main branch: `world-expansion` (this checkout, D:\ClaudeCode\MMORPG), nothing pushed

| Commit | What |
|---|---|
| 6a9fe3c | Hatching scene, painted art pass, synth voices, image-to-3D intake |
| 75ac6aa | World foundation: zones, isle template, fog of war, creatures, bosses, quests, Save v3, Forest Isle |
| 819c10c | Research, studies and evolution (paths, spell variants, life stages, Academy research tree) |
| 4e4f8df | Parallel creature sculpting (identical output); the drop check accepts Glowcap or Dewleaf |

Last verified:
- EditMode tests: 51/51.
- Full autotest: 91/91 on 819c10c.
- On 4e4f8df: 90/91. The one failure was a random drop roll that missed (Shroomlings drop Glowcap 85% of the time); the check now accepts Glowcap or Dewleaf. A full re-run is still owed.
- Screenshots: `Logs/autotest_w5` and `Logs/autotest_w6`.

## Parallel sessions (own worktrees and branches, cut from 75ac6aa, nothing pushed)

| Session | Worktree | Branch | Resume note |
|---|---|---|---|
| Fire + Ice isles | D:\ClaudeCode\MMORPG-fire-ice | isle-fire-ice (WIP ce68abc) | docs/isles/RESUME_fire_ice.md |
| Ghost + Rock isles | D:\ClaudeCode\MMORPG-ghost-rock | isle-ghost-rock | docs/isles/RESUME_ghost_rock.md |
| Mechanical + Lightning + Air | D:\ClaudeCode\MMORPG-mech-lightning-air | isle-mech-lightning-air | docs/isles/RESUME_mech_lightning_air.md |
| Mother Island + rifts | D:\ClaudeCode\MMORPG-mother | mother-island | docs/RESUME_mother_island.md |

## Next steps after resuming

1. Each session reads its resume note. The three isle sessions run `git merge world-expansion` to pick up the
   sculpting speed-up (4e4f8df), then finish, build and run their own autotest (`-isles ...`).
2. When a session reports done, review its branch (diff, test summary, screenshots).
3. Integration, **only after the owner's OK**:
   - merge the branches into world-expansion;
   - run the EditMode tests and the full autotest on a quiet machine, so the isle build times are fair;
   - take an art tour of every isle;
   - check performance.
4. Still open on the main branch:
   - creature polish (the guardian and boarlet look toy-like);
   - quest banners lag behind events;
   - spell-variant names fit Forest only;
   - path materials need rebalancing per element once the isle materials are merged;
   - the boss music track (it falls back to the combat music).

## Owner request (2026-10-17, do after the reset)

**Starter selection shows eggs, not dragons.** The starter screen should show each element's **egg** (the same
egg as in the hatching scene, from `HatchingEgg` / `Egg.shader`), with that dragon's stats and description next to
it. The dragon must not appear on that screen. Choosing an egg plays the existing hatching ceremony, and the
dragon is first seen when it pops out.

Files: `UI/Screens.cs` (StarterSelectScreen), `UI/HatchingScene.cs`, `Dragons/HatchingEgg.cs`. Update the
autotest's starter-select screenshot and checks.
