# Resume notes: Mechanical, Lightning and Air isles (branch isle-mech-lightning-air)

Paused on 2026-10-17 because of the usage limit. This WIP commit holds everything written so far.

## Done
- **Data:** `Resources/Data/Isles/mechanical.json` (slot 6, C), `lightning.json` (slot 7, B) and `air.json` (slot 8, A).
  Each has 3 areas, 2 barriers opened by the quest chain, a guide NPC on the plaza rim, 3 creatures, a 3-phase
  guardian, a 5-step story chain, 2 side quests, gather nodes, atmosphere and ambience. Air has 4 landmasses joined
  by 3 bridges.
- **Kits:** `World/Isles/MechanicalKit.cs`, `LightningKit.cs` and `AirKit.cs`. They include perch railings with
  boundary colliders (against guardian knockback), solid barrier materials, and big props that fade when they hide
  characters.
- **Creatures:** `Enemies/Creatures/MechanicalCreatures.cs`, `LightningCreatures.cs` and `AirCreatures.cs`.
- **Docs:** `docs/isles/mechanical_isle.md`, `lightning_isle.md` and `air_isle.md`.
- **Shared fix:** bridge sag in `World/IsleShape.cs` (`BridgeSag`, used by `LocalHeight`) and in `World/IsleBuilder.cs`
  (a segmented deck collider). Your feet now sit −0.04 m from the plank tops.

## Temporary files committed in this WIP (delete before the final commit)
- `Assets/Game/Testing/AutoTest.ReviewMla.cs` (+ .meta): an extra review step with extra shots and timing probes.
- `Assets/Game/Editor/MlaProbe.cs` (+ .meta): a batch-mode timer for creature sculpting.

## Test status
- The EditMode tests passed (45/45, including GameDataLoadsWithoutWarnings) before the last round of visual edits.
  Re-run them.
- The first full autotest (`D:/ClaudeCode/_logs/mla/auto1`) passed: 108 checks, 0 FAIL, no runtime errors,
  105–113 FPS.
- Later review runs (rev2–rev4) only failed "isle builds in under 3 s" (4–5 s), while several sessions were loading
  the machine. That's load-dependent: on a quiet machine the first run measured 2.59, 2.31 and 1.55 s.
- Not yet verified in a build: the latest edits (Sovereign mane puffs, Wind Sprite colours and ribbon, keeping tall
  props out of spawn circles, solid barrier materials). Rev4 shots are in `D:/ClaudeCode/_logs/mla/rev4` (run may be
  partial).

## Known issues / open points
- The Tempest Sovereign's rigid cloud mane may read like a bunch of grapes. The sculpted mane looked better, so
  consider restoring it now that sculpting is parallel (4e4f8df).
- The Wind Sprite may still read as a pale blob; check its close-up.
- The guardians are not rank gates in `ranks.json` yet (integration step).

## Next 3 steps
1. Delete the two temporary files above, then `git merge world-expansion` to bring in the parallel-sculpt commit
   4e4f8df and research commit 819c10c.
2. Run the EditMode tests, build with `-buildPath Builds/S3/DragonCompanion.exe`, then run
   `-autotest -isles mechanical_isle,lightning_isle,air_isle` with absolute `-shotdir` and `-savedir` paths.
3. Review the 32–42 screenshots (mane, Wind Sprite, automaton close-up), fix what's needed, commit and report.
