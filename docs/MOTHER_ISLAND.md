# Mother Island: districts and rifts

Mother Island grew from the first playable slice into the full hub. Every new name, number and layout value is
**[PROPOSED]** (also flagged in the `_status` line of each data file). Owner decisions are marked **(owner)**.

![Island from above](screenshots/mother/61_island_aerial.png)

## Layout

`World/MotherIslandLayout.cs` holds the whole map as data:

| What | Where | Notes |
|---|---|---|
| Original slice | plaza (0, 0), Academy (0, 22.5), Forest Shop (17.5, 5), Mossy Glade (-28, 3), Sky Overlook + Hatching Nest (0, -23.5), scale chart (-14, -12) | unchanged; the existing autotest depends on them |
| **Market Row** | east, gate at (31.5, 2.5), street to x = 66 | seven element shops, stalls, banners, lookout at the street's end |
| **Coin Court** | north-east, court (27, 32) | Bank (27.5, 46.5) with the general-goods counter, Auction House (38.5, 31) |
| **Portal Terrace** | south-east, centre (40, -31) | raised 1.9 m, radius 14, stairs towards the plaza, Portal Stone + eight element arches |
| **Dragon Sanctuary** | north-west, paddock (-26, 35) | feeding trough, straw nap nest, decor pedestal, barn, caretaker |
| Meadows | six open clearings (Academy gardens, between plaza and Coin Court, south slopes) | kept free of trees (5.5 m); preferred spots for rift fissures |

* **Outline.** `Lobes` (the original four) are kept exactly; `DistrictLobes` add the new districts. The builder adds
  only a non-negative, extra-smoothed bulge on top of the original outline, so `r(θ)` never shrinks and every older
  coordinate stays inside (EditMode test `IslandOutlineOnlyGrows`). The island now reaches about 70 m from the plaza.
* **Pads and roads as data.** `IslandBuilder.FlattenWeight` and `IsReserved` read `MotherIslandLayout.Roads`
  (cobble or dirt, width, flatten band, reserved half-width, lamps) and `Pads` (flatten band; circle or rectangle
  reservation; optional raised terrace; paving for footsteps). `Ramps` lift the terrace stairs.
* **Resolution.** Terrain 112 rings × 360 segments on PC (70 × 240 on mobile); grass chunks, tree, bush and hedge
  counts scale with the island's area and perimeter.
* **Map and minimap.** `MapMarkers` (one marker per district, not per shop), `MapCenter` / `MapOrtho`,
  `MinimapPlaces` (building icons; the terrace, Academy and fountain stay on the rim as compass hints).

## Buildings and NPCs

| Place | Builder | NPC (outfit) | Service |
|---|---|---|---|
| Fire, Ice, Ghost, Rock, Mechanical, Lightning, Air shops | `BuildingFactory.ElementShop` (cottage in the element palette + hanging emblem sign + element touches: brazier and embers, snow and icicles, spooky lanterns and wisps, ore cart and boulders, turning gears and steam, crackling coil, windmill and pinwheels) | Ember, Flurry, Mister Hush, Granny Flint, Tinker Cog, Zip, Skye (`Merchant`, tinted per shop) | `shop:<element>_shop` |
| Bank | `BuildingFactory.Bank` (columned portico, golden coin, copper roof and dome) | Mr. Brass (`Banker`) | `bank` |
| General counter | `PropFactory.CounterKiosk` beside the bank steps | | `shop:bank_counter` (potions, prices in `shops.json`) |
| Auction House | `BuildingFactory.AuctionHouse` (striped pavilion, podium, listing board) | Madame Marigold (`Auctioneer`) | `auction` |
| Portal Terrace | `IslandBuilder.BuildTerrace` (raised paving with element spokes, retaining wall, balustrade, stairs, `PortalFactory.Arch` × 8, `PropFactory.PortalStone`) | Warden Sela (`Warden`) | `portal` |
| Dragon Sanctuary | `BuildingFactory.Barn`, `PropFactory.Trough`, `NapBed`, `DecorPedestal`, hay bales, paddock fence | Hazel (`Guide`, tinted) | quests |

New outfits: `Banker` (waistcoat, top hat, monocle, bow tie), `Auctioneer` (feathered hat, curls, bow tie),
`Merchant` (apron and head scarf in the shop colour), `Warden` (hooded robe, cape, staff).
`HumanoidModelImport.ModelName` gives each a unique model name (Banker, Auctioneer, Merchant, PortalWarden).

### Bank
* 3 pages × 20 slots **(owner)**; page 2 costs 100 coins, page 3 costs 250 **(owner)**, stored in `shops.json` → `bank`.
* Click a Storage Ring item to deposit, a bank item to withdraw. Quest items stay in the ring.
* **Deposit all is atomic** (`BankLedger.DepositAll`): every move is computed on copies of both inventories and
  committed together; if anything would not fit, nothing moves.
* Items can only go into unlocked pages (a full Storage Ring can still overflow into the bank, as before).

### Auction House
Single-player listing board **(owner: online trading later)**. Six listings from the `auction_house` pool rotate
every 180 s of play time (deterministic per rotation, ±20 % price); each listing sells once. The auctioneer buys
your items at 70 % of their value (shops pay 50 %).

### Portal Terrace (replaces the Waystone)
* The **Portal Stone** in the middle is the old Waystone: `MotherPortals["waystone"]`, quest location `portal`,
  arrival point when you come home, and it opens the isle list (panel retitled "Portal Terrace").
* One **arch per element** around it (`MotherPortals["arch_<Element>"]`). An arch is **veiled** (misty cloud drape,
  grey swirl) until its isle exists in `GameData.IsleOrder`, **locked** with a friendly "needs rank X" prompt while
  `ZoneService.CanTravel` says no, and **open** (glowing, "Travel to …") otherwise: stepping in calls
  `GameSession.Travel(isleId)`.

### Sanctuary
* **Feeding trough**: uses one treat (any food), grows the bond (+ the treat's bond + 3) and heals the dragon.
* **Nap spot**: the dragon curls up in the straw for a few seconds and wakes up healed (+2 bond). Stay close.
* **Decor pedestal**: placeholder for the sanctuary decor feature (save field `sanctuaryDecor` already exists).

## Rifts

Owner decision: random fissures on Mother Island open **short** rift challenges; real travel goes through the terrace.

* `Core/RiftService.cs` (pure C#, EditMode-tested): every 4-6 minutes (`rifts.json`) a fissure opens at a random
  valid open spot for 3 minutes. Element random; rank = the tamer's rank; challenge picked by weight.
  Only while you are on Mother Island and free to walk (not travelling, fainting or in a cutscene).
  When the first-rift quest is active and nothing is open, the next fissure comes within 15 s.
* **Spots** (`GameSession.PickRiftSpot`): six tree-free meadows first (`MotherIslandLayout.Meadows`), then random
  points; never near the shore, the plaza, the glade's creatures, the terrace, the sanctuary, roads, buildings, NPCs
  or you; must be on the NavMesh. `GameSession.RiftSpotProblem` says why a spot is refused; the EditMode test
  `RiftMeadowsAreOpenGround` and an autotest check keep every meadow usable.
* **Presentation** (`World/RiftBuilder.cs`): glowing crack lines with a dark broken rim, upheaved rocks, element
  crystals, a rising glow column, element steam / embers / sparks / wisps / snow / breeze, a pulsing light, a
  floating beacon gem, a procedural hum (and a crack sound when it opens). The HUD shows a pill (element, rank,
  challenge, time left) and a tag over the fissure; minimap and map pins.
* **Entering** builds a pocket arena: a runtime `IsleDef` (`rift_<n>`, slot 12, one landmass, kit `rift` which borrows
  the element kit's palette and adds its own crystal ring, sigil and floating rocks) added to `GameData.Isles` but
  **never to `IsleOrder`**, then `GameSession.Travel`. The exit portal brings you back next to the fissure
  (`_returnPoint` in the travel routine), which then seals.
* **Arena HUD** (`UI/RiftHud.cs`): a panel in the right column under the quest tracker (element, challenge, goal,
  timer, progress bar or shields) and a big "3, 2, 1, Go!" countdown; the result (cleared with rewards, or fizzled
  with the 5-coin consolation) comes as a banner.
* **Gauntlet creatures** are spawned at the rift's rank (= your rank when it opened), so a gauntlet is always an
  equal-rank fight; the autotest wins it with real skills only. The pocket's safe zone is only a 3 m rest spot at
  the exit portal (an isle's 11 m arrival circle would let creatures run home and heal mid-fight).
* **Challenges** (targets scale with rank):

  | Challenge | Rule | F-rank target |
  |---|---|---|
  | Resource Rush | collect rift motes (walk through them) | 8 in 60 s (+2 per rank) |
  | Creature Gauntlet | calm rift creatures (element first, gentle fallback) | 3 in 100 s (+1 per rank) |
  | Dodge Dance (survive) | dodge filling circles; a pop costs a shield | last 45 s with 3 shields |

* **Rewards** (success): coins 25 + 15/rank, research 1 + 0.5/rank, two kinds of Common/Uncommon materials of the
  rift's element (from items that exist; `rift_shard` until an isle's materials exist). Failure: 5 coins.
* **Bookkeeping**: `Quests.Report(CompleteRift, "any")` and the element, `RecordRift()`, `riftHistory`
  ("element:challenge:won|lost", capped at 20). Rift pockets are removed from `discoveredIslands`, `unlockedPortals`
  and `fog` when saving, and a save made inside a pocket puts you back at the fissure on Mother Island.

## Quests (after `q_portal`, through prerequisites)

| Quest | Giver | Objectives |
|---|---|---|
| `q_m_bank` Coins in the Vault | Mr. Brass | deposit, withdraw |
| `q_m_shops` Market Row Tour | Fern | visit the Fire, Ice and Air shops |
| `q_m_terrace` Attune the Portal Terrace | Warden Sela | touch the Portal Stone |
| `q_m_rift` Into the Rift | Warden Sela (after the attunement) | clear a rift |
| `q_m_care` A Cozy Sanctuary | Hazel | feed at the trough, let your dragon nap |

Existing saves pick them up on load: missing quests start Locked and `Quests.Refresh()` offers them once `q_portal`
is complete (EditMode test `MotherQuestsJoinAnOldSaveAfterThePortalQuest`).

## Data files

* `shops.json`: seven element shops, `bank_counter`, `auction_house` pool, `bank` and `auction` settings.
* `items.json`: hearty tonic, honey cake, berry bun, seven element treats, rift crystal.
* `dialogue.json`: the eleven district NPCs and their lines; the portal lines now point to the terrace.
* `quests.json`: the five `q_m_*` quests; `q_portal` text mentions the terrace.
* `rifts.json` (new): rift timing, challenges, rewards, hazard tuning, arena slot.

## Tests

* EditMode `Tests/EditMode/MotherTests.cs`: rift timing, randomness, difficulty, every challenge rule, rewards,
  materials, data; bank ledger (unlocked pages, merging, atomic deposit-all, prices); auction rotation; shop data;
  old-save quest pickup; outline growth; terrace heights and stairs; every rift meadow clears the shore, boundary
  wall, roads, buildings, NPCs and busy districts (`RiftMeadowsAreOpenGround`); with rank doubling a gauntlet is the
  same fight at every rank, F to A: same spark bolts to calm a rift creature, same bites to knock the tamer out
  (`RiftGauntletIsTheSameFightAtEveryRank`).
* Autotest `Testing/AutoTest.Mother.cs` (`[AutoTestStep]`): district checks and screenshots, bank, shops, auction,
  terrace travel to Forest Isle and back, sanctuary, every meadow open at runtime (physics + NavMesh), all three
  rift challenges end to end (the gauntlet with real skills only, creatures at the tamer's rank), and rift save
  hygiene.

## Gallery

| | |
|---|---|
| ![Market Row gate](screenshots/mother/50_market_row_gate.png) | ![Market Row](screenshots/mother/51_market_row_overview.png) |
| ![Fire Shop](screenshots/mother/52_shop_fire.png) | ![Bank](screenshots/mother/54_bank.png) |
| ![Auction House](screenshots/mother/55_auction_house.png) | ![Portal Terrace](screenshots/mother/57_portal_terrace_overview.png) |
| ![Dragon Sanctuary](screenshots/mother/60_sanctuary_overview.png) | ![Bank panel](screenshots/mother/70_bank_panel.png) |
| ![A Fire rift on Mother Island](screenshots/mother/81_rift_fissure_rush.png) | ![Creature Gauntlet](screenshots/mother/83_rift_gauntlet_mid.png) |
