# Resume: Ghost Isle + Rock Isle (paused for the usage limit)

Worktree `D:/ClaudeCode/MMORPG-ghost-rock`, branch `isle-ghost-rock` (from world-expansion 75ac6aa). Logs and
screenshots: `D:/ClaudeCode/_logs/ghostrock/` (auto1–auto6, studio/).

## Done
- `Resources/Data/Isles/ghost.json`: slot 4, D band, 3 areas, 2 terraces (4.5/9 m), 2 ramps, veil barriers
  partway up the ramps (t≈0.4), Lantern Wisp, Spectral Fox, Shade Bat, Veil Keeper (3 phases: orbs, Veil Echo
  decoy summons, Veil Blink knockback + Moon Orbs hazard), Veil Echo, items, Lamplighter Lune, 5 story + 2 side
  quests, dialogue, atmosphere (near-neutral moonlight), audio `amb_glade`.
- `Resources/Data/Isles/rock.json`: slot 5, D band, 3 mesa levels (5/10/15 m), 3 ramps, boulder / rune-boulder
  barriers partway up ramps 2 and 3, Stone Tortoise, Pebble Armadillo, Crystal Golem, Mountain Colossus (slam;
  boulder throws + armadillo summons; rock-armour shield 180 + Quake Ring), items, Mason Brix, quests, dialogue,
  atmosphere, audio `amb_meadow`.
- `World/Isles/GhostKit.cs`, `World/Isles/RockKit.cs`: palettes, props, landmarks, ambience, barriers, arena decor
  (Rock arena is walled by standing stones + boulder walls, open at the stairs).
- `Enemies/Creatures/GhostCreatures.cs`, `RockCreatures.cs`: customisers, late-added glowing parts, Veil Keeper
  blink VFX, Colossus rock-armour visual.
- `docs/isles/ghost_isle.md`, `rock_isle.md`.
- Shared (identical to Fire/Ice): `Testing/AutoTest.Isles.cs` builds rank-gated isles with barriers closed and
  opens them before the ramp check. `ProjectSettings/QualitySettings.asset` was changed by Unity, not committed.

## Last results
- EditMode 45/45 (incl. GameDataLoadsWithoutWarnings) on an earlier state; not re-run since the later edits.
- Autotest rounds 1–5: every check passes except "isle builds in under 3 s" (Rock 4.0–5.3 s, Ghost 2.1–3.7 s,
  load-dependent). Round 5 also had the Colossus not calmed in 90 s (Quake Ring pushed the player out of the
  leash); fixed since (knockback 3, Crown r13.2, walled arena).
- Round 6 (`auto6.log`, before merging 4e4f8df): 94 PASS, 1 FAIL = Rock build time 4.60 s under load. Ghost
  2.41 s; both guardians calmed (Keeper 37 s, Colossus 48 s); no runtime errors.

## Unfinished / to verify
- Veil barrier readability (new gateway, solid ribbons, threshold line) and the walled Crown: review the auto6 shots.
- Line endings: convert my `.cs`/`.json` files to CRLF to match the repo.
- Final screenshot review of all 32–42 shots for both isles.

## Next 3 steps
1. `git merge world-expansion` (brings the parallel sculpt fix 4e4f8df and research commit 819c10c).
2. EditMode tests, Windows build to `Builds/S2`, autotest `-isles ghost_isle,rock_isle`; check the Colossus
   calm, barrier shots and build times (report >3 s as load-dependent; don't cut content).
3. CRLF conversion, review screenshots, final commit and report.
