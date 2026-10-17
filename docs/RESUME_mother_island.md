# Resume notes: Mother Island expansion + rifts (branch mother-island)

Paused 2026-10-17 before the usage limit. Worktree `D:/ClaudeCode/MMORPG-mother`. Never push.

## Done (code complete, all in this branch)

* **Districts / layout** (`World/MotherIslandLayout.cs`, `World/IslandBuilder.cs`): district lobes (outline only
  grows), roads and pads as data (`Roads`, `Pads`, `Ramps`), terrain 112×360 (70×240 mobile), Market Row, Coin
  Court, Portal Terrace, Sanctuary, nine rift meadows, map / minimap / labels for every place. Original plaza,
  Academy, Forest Shop, Glade, Overlook and Nest are unchanged.
* **Bank** (`Core/GameSession.Mother.cs` BankLedger + ops, `UI/BankPanel.cs`): deposit, withdraw, atomic
  Deposit all, 3×20 pages (100 / 250 coins), general-goods counter, banker NPC Mr. Brass.
* **Auction House** (`UI/AuctionPanel.cs`, AuctionRules): rotating stock, buy, sell to the auctioneer.
* **Element shops**: seven shops in `shops.json` with keepers, sign colours, themed cottages
  (`BuildingFactory.ElementShop`).
* **Portal Terrace**: raised terrace, 8 arches, Portal Stone hub (replaces the Waystone; `MotherPortals["waystone"]`
  kept), locked / veiled arch states, warden NPC.
* **Sanctuary**: trough (feed, bond), nap spot, decor pedestal, barn, caretaker Hazel.
* **Rifts**: `Core/RiftService.cs` (pure, 12 EditMode tests), `World/RiftBuilder.cs` (fissure, pocket arena kit
  `rift`), `UI/RiftHud.cs`, `Resources/Data/rifts.json`; three challenges; rewards; save hygiene.
* **Quests**: q_m_bank, q_m_shops, q_m_terrace, q_m_rift, q_m_care after q_portal (old saves pick them up).
* **Autotest** `Testing/AutoTest.Mother.cs` steps 10-60; **EditMode** `Tests/EditMode/MotherTests.cs`.
* **Docs** `docs/MOTHER_ISLAND.md`.

## Uncommitted round-3 polish, now in this WIP commit (built OK, autotest run 3 done)

* Arch veil mesh: separate front / back vertices (fixes NaN normals → white bloom blobs at the terrace).
* Rift HUD arena panel moved to the right column; no duplicate "Go!" banner; result text only on failure.
* Richer rift arena floor (mottled patches, veins), smaller centre reservation, more grass.

## Test status

* EditMode (run 2, before round 3): 67/67 pass incl. GameDataLoadsWithoutWarnings. **Re-run needed.**
* Windows build (`Builds/S4`): succeeds (build5.log).
* Autotest run 3 (`Logs/auto3`): 136 PASS, **4 FAIL**, no runtime errors:
  1. `[forest_isle] isle builds behind the fade in under 3 s` → 4.29 s. Load-dependent (three other sessions'
     DragonCompanion.exe were running); 2.12 s on a quiet machine. Not caused by this branch.
  2. `[rift gauntlet] a fissure opens at a valid open spot` → "no spot".
  3. `[rift survive] ...` → "no spot".
  4. `Rift results are kept in the rift history` → only 1 entry (consequence of 2 and 3).
  Run 2 passed 2-4. **Bug:** right after coming home from the first rift, `PickRiftSpot` rejects every meadow
  and random spot for at least ~1 s; a few seconds later (save-hygiene step) `Rifts.Open` works again. Cause not
  found yet. Suspects: something transient in `ValidRiftSpot` (`GameSession.Mother.cs`) after the return travel:
  `NavMesh.SamplePosition`, `Physics.CheckSphere` (Obstacle / Boundary layers, e.g. decor moved back by
  `EnvironmentBuilder.MoveDecor`), or `IslandBuilder.OnGround` heights. Gameplay copes (the service retries after
  10 s), but the test must pass.

## Screenshot review (Logs/auto3)

Reviewed in earlier runs and iterated: districts, shops, bank, auction, terrace, sanctuary, NPCs, rift fissure,
arena. Still to check in run 3: `57_portal_terrace_overview` and `62_npc_portal_warden` (white blob gone?),
`82-84_rift_*` (new floor and HUD; `83_rift_rush_mid` looks good, HUD in the right column). Gauntlet / survive
shots are missing because of the bug above.

## Next 3 steps

1. Add a reject-reason helper to `ValidRiftSpot`, log the reasons in `AutoTest.Mother.RiftRun` when `Open` fails,
   and fix the cause (or let the test wait for the island to settle and retry); rebuild and rerun the autotest
   on a quiet machine for zero FAIL.
2. Re-run EditMode tests; review run screenshots 57, 62, 81-85; copy key shots to `docs/screenshots/mother/`
   (`docs/MOTHER_ISLAND.md` references `61_island_aerial.png`).
3. Run scratchpad `fix_eol.py` (repo mixes CRLF / LF), final commit, report to the parent session (shared-code
   changes outside the brief: Panels.cs MapPanel, HudController.cs Minimap, GameSession.cs SanitizeRiftSave hook +
   telescope text, new rifts.json, EnvironmentBuilder decor pillars pushed out in IslandBuilder).
