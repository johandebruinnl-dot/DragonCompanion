# Mechanical Isle

Status: everything below that the design brief doesn't fix is **[PROPOSED]**. The brief fixes the Mechanical
element and the children's-mode rule.

- **Slot:** 6, at x = 18000.
- **Rank band:** C (minRank C). The Grand Gearkeeper is recorded as a guardian (`grand_gearkeeper`) but isn't a rank
  gate in `ranks.json` yet; that belongs to the integration step.
- **Rank:** every area, every creature and the guardian are rank C. Rank decides fights, so creatures are
  only beatable at rank C and up; equal-rank fights play like rank-F fights with the base stats in the file.
- **Files:** `Resources/Data/Isles/mechanical.json`, `World/Isles/MechanicalKit.cs`,
  `Enemies/Creatures/MechanicalCreatures.cs`.

## Layout

| Level | Height | Area | Rank | Unlock |
|---|---|---|---|---|
| Base ground | 0 m | Copper Outskirts: arrival plaza with a turning-gear welcome arch, the Great Gearwheel, the Steam Gardens, Tinker's Workshop | C | open |
| Plateau 1 | 4.5 m | Gearworks Terrace: Tick-Tock Tower and small workshops | C | `mi_02_tinker`, through a gear-gate on the south ramp |
| Plateau 2 | 9 m | Clockwork Crown: the guardian arena with a clock face in the floor | C | `mi_04_core`, through brass bars on the inner ramp |

The isle is about 124 m across. The main path runs north from the arrival plaza, through the gear-gate, across the
Gearworks Terrace and up the inner ramp to the Clockwork Crown. Branch paths lead to the Steam Gardens (west), the
Great Gearwheel (east), Tick-Tock Tower (on the terrace) and round the west side to Tinker's Workshop.

## Biome (MechanicalKit)

- **Ground:** warm ochre workshop yards with olive grass patches below, and brass-plated terraces with verdigris
  streaks above. Grey cobbled paths, sparse olive grass.
- **Trees:** cog trees (copper poles with stacked cogs, a slowly turning cog crown and a cyan bulb) and verdigris
  trees (copper trunks with round tarnished-green canopies).
- **Scatter:** crates and barrels, gear piles, copper pipes arching out of the ground with red valve wheels, steam
  vents (up to 16), brass lamp posts with cyan globes, posts with turning gears, and cog flowers.
- **Landmarks:**
  - Tick-Tock Tower: a brick tower with a clock face on each side and turning hands.
  - The Great Gearwheel: a 4.4 m wheel meshing with a smaller one, both turning.
  - The Steam Gardens: a copper boiler, a chimney stack and three steaming vents in a cog-flower garden.
  - Tinker's Workshop and two or three small workshops, each with turning gable gears and chimney steam.
- **Barriers:** the gear-gate (interlocking turning gears in a brass frame) and the brass bars (a portcullis with a
  turning cog lock).
- **Arena:** ten lamp pillars with little turning gears (the ramp mouth is left open), a giant clock face laid into
  the floor, four floor vents, and a brass pipe railing round the whole Clockwork Crown. The railing has boundary
  colliders, so the guardian's knockback can't push you off the edge; the ramp mouth stays open.
- **Fading:** big props (metal, brick) dither out when they hide the tamer, the dragon or a creature, like trees on
  Forest Isle. The barriers use a separate solid material and never fade.
- **Atmosphere:** a golden, slightly steamy afternoon. Ambience is `amb_fountain` (hiss and ticks), the closest
  existing clip; a dedicated `amb_workshop` clip would be better.

## Creatures

| Creature | Plan | Abilities | Where |
|---|---|---|---|
| Clockwork Wolf | Quadruped: gears, antenna, short snout; turning wind-up key, brass collar with a cog tag, tail cog | Tick Nip; Wind-Up Dash (line) | Outskirts west, Gearworks |
| Gear Beetle | Crawler: shell, gears; a cog turning flat on its shell, brass horn | Pinch; Cog Roll (projectile) | Outskirts east, Gearworks |
| Automaton | Brute: gears, glowing eyes; glowing heart-core porthole, brass pauldrons, bolt "ears", joint rings, clamp fingers, a chimney puffing steam, antenna bulb, turning back cog | Bonk; Piston Slam (ring) | Gearworks |

## Guardian: Grand Gearkeeper

A copper Brute at 2.6× size, with a clock in its chest (the hands turn), a crown of five cogs, two steam stacks, bolt
"ears", brass joint rings, clamp fingers, and turning shoulder and back cogs. The bots' decorations (pauldrons,
fingers, chimneys) are rigid parts, not sculpted. That keeps the first-visit sculpt at about Forest's cost, so the
isle still builds in under 3 s. Its phases:

1. **From 100% HP:** Gear Punch, Sweeping Beam (line) and Gear Stomp (ring).
2. **From 66% HP:** adds Cog Shower (three circles) and summons two Gear Beetles; moves 10% faster.
3. **From 33% HP, Overheat:** moves at 70% speed (`speedMultiplier` 0.7). Steam Vents (four circles) also run as an
   arena hazard every 6 s.

Calming it records `grand_gearkeeper` and drops Power Cores and Aether Cogs. The quest reward is the Golden
Mainspring.

## Quests

| Id | Title | Objectives |
|---|---|---|
| mi_01_arrive | Hello, Mechanical Isle! | Talk to Tinker Tock (starts on arrival) |
| mi_02_tinker | The Tinker's Toolbox | 4 Aether Cogs, calm 4 creatures → opens the Gearworks Terrace |
| mi_03_works | Into the Gearworks | explore the terrace, 3 Charged Alloy, calm 2 Automatons |
| mi_04_core | Wind Up the Clock | explore 60% of the isle, deliver 2 Power Cores → opens the Clockwork Crown |
| mi_05_guardian | The Grand Gearkeeper | calm the guardian |
| mi_s1_wolves | Wind-Up Wolves (side) | calm 3 Clockwork Wolves |
| mi_s2_parts | Spare Parts (side) | deliver 4 Aether Cogs |

## Materials

- Aether Cog: ore node, brass.
- Charged Alloy: ore node, teal.
- Power Core: crystal node, cyan.
- Golden Mainspring: guardian reward.

## To deepen

- A dedicated workshop ambience clip.
- A rank-gate entry in `ranks.json`.
- A gear node look in the shared `GatherVisuals`.
- A real "overheat" visual on the guardian (red glow, extra steam) in the shared boss code.
