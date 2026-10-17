# Fire / Ice isles: resume notes (paused before usage limit, 2026-10-17)

Branch `isle-fire-ice`, worktree `D:/ClaudeCode/MMORPG-fire-ice`, based on world-expansion 75ac6aa.

## Done
- `Assets/Game/Resources/Data/Isles/fire.json`, `ice.json`: complete isles (slots 2/3, rank E): layout (2 plateaus,
  ramps, flats, paths), 3 areas with spawns, barriers partway up the ramps (foot placement can be walked around),
  gather (zone-local x/z/radius in the outskirts), points, guide NPCs (Keeper Flint, Scout Juniper, Guide outfit
  with tints), guardians with 3 phases (Molten Warden: lava pools / fire breath + beetle summon / eruption ring +
  lava-bubble hazard; Glacial Sentinel: frost wave / glacier crack + icicle-rain hazard + cub summon / ice shield
  150), abilities, items, 5-step story chain + 2 side quests each, dialogue, atmosphere, ambience (`amb_glade` /
  `amb_meadow`, no dedicated clips exist). Story step 3 uses `Visit "<isle>:heartland"` (Explore with a bare
  area id ticks on every isle).
- `Assets/Game/World/Isles/FireKit.cs`, `IceKit.cs`: palettes, cliff/ground materials, props, ground detail,
  landmarks (Dragon Head Rock, Ember Spring, Ember Shrine, lava streams/falls with obstacle colliders; Frozen
  Pond, Crystal Hollow, Frost Spire, Snowpuff Den), barrier visuals (lava curtain, obsidian spikes, ice wall,
  frost gate), arenas, particles (embers/ash, camera-following snowfall), gather-node rock swap.
- `Assets/Game/Enemies/Creatures/FireCreatures.cs`, `IceCreatures.cs`: customisers for all 8 creatures.
- `docs/isles/fire_isle.md`, `ice_isle.md`.
- Shared: `Assets/Game/Testing/AutoTest.Isles.cs` (explorer mode only for the trip so E+ isles test their barrier;
  open remaining barriers before the terrace check). Same lines are in the shared notes
  `isle-autotest-barriers.md`; compare with Ghost/Rock's version before merging.
- My parallel `SdfSculptor.cs` edit was reverted (the central fix is world-expansion 4e4f8df).

## Last verified (cycle 4, before the latest content tweaks were all in)
EditMode 45/45 pass (incl. GameDataLoadsWithoutWarnings). Windows build OK. Autotest 97/99, no runtime errors;
FAILs only "isle builds in under 3 s": Fire 3.92 s, Ice 5.44 s under heavy parallel load (Forest 5.19 s in the
same conditions). Cycle 5 (parallel sculptor) was started but its result was not read.

## Not yet tested
Changes after cycle 4: CRLF normalisation of my new files, reverted SdfSculptor. Need: EditMode, build,
`-autotest -isles fire_isle,ice_isle`, and a screenshot pass (wolf pup darker colour #7C889C, snowpuff with 4
puffs, Warden back/arm rocks as rigid parts were not yet seen in shots).

## Known issues / follow-ups
- Build-time check is load-dependent (creature sculpting); re-time on a quiet machine.
- Forest `fi_03_heart` uses `Explore "heartland"`, which ticks from any isle's heartland (Forest file).
- Shared cobblestone texture has green moss in the mortar (plazas/arena rings on Fire/Ice).
- `Enemies/Creatures.meta` is new in every isle branch; GUID shared in the notes to avoid add/add conflicts.
- Map panel title says "Mother Island" while on an isle (shared UI).

## Next 3 steps
1. `git merge world-expansion` (brings 4e4f8df parallel SdfSculptor + 819c10c); resolve AutoTest.Isles.cs if
   it was changed there.
2. Run EditMode, build `Builds/S1`, autotest `-isles fire_isle,ice_isle`; check 0 FAIL except load-dependent
   build time, no runtime errors.
3. Review shots (32–42), tweak if needed, commit, report.
