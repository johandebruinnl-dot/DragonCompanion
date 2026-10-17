# Building an elemental isle

Every elemental isle is built from one template, and Forest Isle is the reference. One isle uses:

| Part | File | Shared? |
|---|---|---|
| Data: layout, areas, creatures, guardian, quests, items, dialogue, NPCs | `Assets/Game/Resources/Data/Isles/<element>.json` | **no**, one file per isle |
| Biome kit: ground colours, props, landmarks, barrier and arena looks, particles | `Assets/Game/World/Isles/<Element>Kit.cs`, `[IsleKit("<Element>")]` | **no** |
| Optional creature tweaks / one-off models | `Assets/Game/Enemies/Creatures/<Element>Creatures.cs`, `[CreatureModel("<enemy id>")]` | **no** |
| Design notes | `docs/isles/<isle>.md` | **no** |

Each isle owns its files, so separate sessions can build isles in parallel without editing the same file.
Shared code (`IsleBuilder`, `IsleShape`, `CreatureFactory`, `GameSession`, `QuestService`) changes only in the
foundation or integration step.

Everything named or numbered that the design brief doesn't fix is marked `[PROPOSED]` in the file's
`_status` line.

## 1. The isle file

Copy `forest.json` and change it. The schema is in `Assets/Game/Data/IsleData.cs`.

- **`slot`** gives the isle's place in the world: isle *k* sits at x = 3000·k. Forest = 1, Fire = 2, Ice = 3,
  Ghost = 4, Rock = 5, Mechanical = 6, Lightning = 7, Air = 8. Slots must be unique, and the EditMode data test
  checks this.
- **Ids are global.** Every isle file is merged into one data set, so ability, item, enemy, quest, NPC and
  dialogue ids must be unique across all isles. Name them after their owner (`ember_fox_nip`, not `fox_nip`).
  A duplicate is dropped with a warning, and `GameDataLoadsWithoutWarnings` fails.
- **`minRank`** is the rank needed to travel there. **`rankBand`** is the text shown on the portal. Use the
  `[PROPOSED]` bands: Fire and Ice E, Ghost and Rock D, Mechanical C, Lightning B, Air A.
- **Coordinates** are local metres around the isle origin: x = east, z = north.
- **`landmasses`** are the floating ground. Each one is a noisy union of circular lobes; aim for 120–150 m across.
  Air may use several landmasses joined by **`bridges`** (style `planks`, `stone` or `cloud`).
- **`terraces`** are the height levels: plateaus with an absolute `height`, each at least 4 m above the level
  below. A plateau sitting inside another must stay inside it, with at least 3 m of margin.
- **`ramps`** are walkable slopes. Put `x0,z0` on the lower ground about 5 m outside the plateau edge and `x1,z1`
  4–7 m inside it. Keep the slope under about 22°, which works out to roughly 12–14 m of ramp per 4.5 m of
  height. A path should run over each ramp.
- **`areas`** are circles with their own `rank`, `spawns` and an optional **`unlock`** (`quest` and/or `rank`,
  plus a `hint`). Each locked area needs **`barriers`** on its ramps: put each barrier about 1 m before the
  ramp's lower end and set `yaw` = `atan2(dx, dz)` of the ramp direction in degrees. The barrier opens by itself
  once the rule is met.
- **`boss`** is the guardian, placed at the centre of the highest plateau. The arena's flat area is
  `arenaRadius + 1.5` and must fit inside the plateau's flat top (radius − cliff).
- **`arrival`** is the portal plaza (radius 8.5, a safe zone); the return portal is built 4.4 m behind it.
  Put the guide NPC on the plaza rim.
- **`gather`** places nodes in an area. Each item's look comes from its `node` field (`flower`, `bloom`, `herb`,
  `crystal`, `ore`, `mushroom` or `log`) together with `nodeColor` and `nodeGlow`.
- **`atmosphere`** sets the sun, ambient light, haze, sky and the fog-of-war `veil` colour. Anything left empty
  keeps Mother Island's value.
- **`audio.ambience`** names an ambience clip, either from Resources/Audio or generated.

## 2. Creatures

`EnemyDef` comes with:

- **`bodyPlan`:** Hopper, Quadruped, Flyer, Brute or Crawler.
- **`size`**.
- **`look`:**
  - colours: `primary`, `secondary`, `belly`, `accent`, `eye` and an optional `glow`;
  - proportions: `bodyLength`, `bodyWidth`, `headSize`, `legLength`, `tailLength`, `earSize`;
  - `pattern`: `spots` or `stripes`;
  - `features`.

The available features are:

- **Head and ears:** horns, tusks, roundEars, longEars, noEars, shortSnout, longSnout, beak, antenna, glowEyes.
- **Body:** spikes, thorns, mane, shell, snowCap, mossy, bark, scales, rootFeet.
- **Tail:** fluffyTail, noTail.
- **Attachments:** leafCrown, antlers (branching bark crown with leaves), crystals, gears, flame.
- **Flyers:** leafWings, batWings, featherWings, ray, wisp, lowHover.

For anything else, add a class with `[CreatureModel("id")]` that implements `ICreatureCustomizer`. It gets the
`CreatureBuilder` (with its SDF sculpt, bones and parts) before the body is meshed. A completely custom model
implements `ICreatureModel` instead.

Abilities are listed in the isle file. Their kinds are Melee, Projectile, AreaAtTarget, AreaAroundSelf, Heal,
Shield, **Cone** (`angle`), **Line** (`width`), **MultiArea** (`count`, `spread`), **Summon** (`summon`, `count`)
and **Knockback** (`knockback`). Every attack that deals damage shows a telegraph on the ground before it lands.

The guardian sets `"isBoss": true`, a `guardianId` and 2–3 **`phases`**. Each phase has:

- `hpBelow`;
- `abilities`;
- optional `summon` and `summonCount`;
- optional `hazard` and `hazardEvery` (an ability cast on a timer anywhere in the arena);
- `shield` and `shieldHp`;
- `speedMultiplier`;
- `banner`.

Children's mode always applies: creatures are calmed and wander off. Guardians sit down, glow and fade into
light.

## 3. Quests

A story chain runs about 5 steps: arrive and meet the guide → gather → calm → explore and unlock → face the
guardian. Add 1–2 side quests.

Quests can use these fields:

- `prereqQuests`, `prereqRank`, `prereqZone`, `autoStart`;
- `zone`;
- `repeatable`;
- `rewardResearch`.

Each objective can set:

- `location` (pins the map to `"<isle>:<area or point id>"`);
- `npc` (shows a "!" over that NPC);
- `dialogue` (played when talking to a Talk target).

Objective types are Talk, Gather, Defeat, DefeatAny, DefeatGuardian, UseItem, Research, Visit, Explore,
Discover, Deliver, ReachRank and CompleteRift:

- `DefeatAny` targets `any`, `element:X`, `zone:X` or `tag:X`.
- `Explore` takes an area id with count 1, or the isle id with count = percent explored.

## 4. The kit

Extend `IsleKit` and override only what you need: `Ground`, `CliffLip`, `Strata`, `GrassColors` (null for no
grass), `Populate`, `Landmarks`, `Ambience`, `BarrierVisual` and `ArenaDecor`.

Always place things with `ctx.TryRandomPoint`, `ctx.Prop` and `ctx.Tree`. Those keep plazas, paths, ramps,
cliffs and arenas clear. Call `ctx.Reserve` around your own landmarks.

Keep the density to about 220 trees and 300 scatter props per isle (scaled by `ctx.Density`; mobile is about
half that). Also mark the class with `[UnityEngine.Scripting.Preserve]` so Android IL2CPP keeps it.

## 5. Checking an isle

1. Run the EditMode tests. `GameDataLoadsWithoutWarnings` validates every reference in every isle file.
2. Build Windows and run the autotest for your isles:

   ```
   Builds/Preview/DragonCompanion.exe -autotest -isles fire_isle,ice_isle -shotdir <abs path> -savedir <abs path>
   ```

   For each isle, the autotest checks that:
   - travel builds the isle in under 3 s;
   - the NavMesh reaches the plaza;
   - the fog clears as you walk;
   - save and load keep you on the isle;
   - the guide talks;
   - one of each creature can be calmed;
   - a barrier opens;
   - the top level can be reached by ramps;
   - the guardian goes through every phase, calls its summons and is recorded;
   - FPS holds up;
   - the trip home works.
3. Look at the screenshots: `32_<isle>_arrival`, `33_map_fog`, `35_creature_*`, `36/37_barrier`, `38_terraces`
   and `39–41_guardian`.
