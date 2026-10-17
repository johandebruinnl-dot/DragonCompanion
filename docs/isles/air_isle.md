# Air Isle

Status: everything below that the design brief doesn't fix is **[PROPOSED]**. The brief fixes the Air element and
the children's-mode rule.

- **Slot:** 8, at x = 24000.
- **Rank band:** A (minRank A). The Skywatcher is recorded as a guardian (`skywatcher`) but isn't a rank gate in
  `ranks.json` yet.
- **Rank:** every area, every creature and the guardian are rank A. Rank decides fights, so creatures are
  only beatable at rank A and up; equal-rank fights play like rank-F fights with the base stats in the file.
- **Files:** `Resources/Data/Isles/air.json`, `World/Isles/AirKit.cs`, `Enemies/Creatures/AirCreatures.cs`.

## Layout: four floating landmasses

| Landmass | Base height | What's there |
|---|---|---|
| South | 0 m | Arrival plaza, the Great Pinwheel |
| Main | 3 m | Base ring, the Feather Stones, both terraces |
| West | 1.5 m | The Sky Lily Garden (a ring wall, fountain and lily beds) |
| East | 2 m | The Windchime Tower |

Three bridges join them:

- South → main: a 21 m stone bridge, the main route.
- Main → west: a 22.5 m plank bridge.
- Main → east: a 20 m plank bridge.

The bridges slope gently (3–8°). Lanterns stand at every bridge mouth, and the boundary walls leave the mouths open.

| Level | Height | Area | Rank | Unlock |
|---|---|---|---|---|
| Base ground (all isles) | 0–3 m | Breezy Shores | A | open |
| Plateau 1 on the main isle | 4.5 m above the main isle (7.5 m) | Windswept Terrace | A | `ai_02_lilies`, through a wind wall on the south ramp |
| Plateau 2 | 9 m above the main isle (12 m) | Skywatch Perch: the guardian arena with a wind rose in the floor | A | `ai_04_quartz`, through a wind wall on the inner ramp |

Terrace heights are added to the landmass's `baseHeight` (see `IsleShape.Ground`).

The isle is about 140 m across. From the arrival you look north over the stone bridge to the main isle. The main
path crosses the bridge, climbs the south ramp, crosses the terrace and goes up the inner ramp to the perch. Side
paths lead over the plank bridges to the west and east isles.

## Biome (AirKit)

- **Ground:** soft mint meadows with white stone showing through (more of it up high), white stone paths and plazas,
  and pale grass with flowers.
- **Trees:** slender white-barked breeze trees with mint, sky-blue or blossom-pink canopies that sway in the wind.
- **Scatter:** cloud puffs, white columns (whole and broken) and fallen drums, swaying wind chimes on posts (up to
  18), spinning pastel pinwheels (up to 22), feathery plumes and white rocks.
- **Wind:** wind streaks slide across every landmass. Feathers drift down, pollen floats, and soft clouds drift under
  every bridge, with a cloud sea far below.
- **Landmarks:**
  - The Windchime Tower: a white tower with a blue dome, a big chime cluster plus six smaller ones, and pastel
    streamers.
  - The Sky Lily Garden: a ring wall, a fountain and decorative lilies.
  - The Great Pinwheel: a 2.4 m pinwheel on a striped pole.
  - The Feather Stones: columns with giant feathers round a floating orb.
- **Barriers:** wind walls, made of two white pillars with glowing orbs and feathers, three spinning striped
  mini-tornadoes (they read from the top-down camera), spinning swirl rings and wind streaks.
- **Arena:** ten white columns with floating orbs, feathers and chimes (the ramp mouth is left open), a wind rose laid
  into the floor, and a white stone balustrade round the perch. The balustrade has boundary colliders, because Great
  Gust (a knockback) pushed the tamer off the perch in the first test run.
- **Atmosphere:** a bright, high summer sky. Ambience is `amb_meadow` (wind and birds).

## Creatures

| Creature | Plan | Abilities | Where |
|---|---|---|---|
| Cloud Fox | Quadruped: fluffy tail, long snout; white with a soft-blue saddle; cloud collar, blue ear and tail tips, cloud socks | Fluffy Nip; Gust Dash (line) | South isle, west isle, the terrace |
| Wind Sprite | Flyer: soft sky-blue, glow; big pastel feather wings, curly wind tuft, a wispy tail curl, a pink breeze ribbon spinning round it | Breeze Dart (projectile); Whirl (knockback) | Main base, east isle, the terrace |
| Sky Ray | Flyer: ray, low hover, spots; diamond tail fin, white wing-tip curls | Glide Bump; Glide Sweep (line) | Main base, the terrace |

## Guardian: Skywatcher

A great white owl Flyer at 2.6× size. It has feather ear tufts, a heart-shaped facial disc, glowing blue eyes,
layered wing primaries, a tail fan, a floating crown of feathers and a breeze ribbon round it. Its phases:

1. **From 100% HP:** Talon Swipe and Great Gust (knockback).
2. **From 66% HP:** adds Feather Volley (five circles); moves 10% faster.
3. **From 33% HP, the tornado phase:** Little Tornadoes (three circles) run as an arena hazard every 5 s; moves 25%
   faster.

Calming it records `skywatcher` and drops Feather Quartz and Windstones. The quest reward is the Skywatcher's Plume.

## Quests

| Id | Title | Objectives |
|---|---|---|
| ai_01_arrive | Hello, Air Isle! | Talk to Skyherd Lark (starts on arrival) |
| ai_02_lilies | Flowers on the Wind | 4 Sky Lilies, calm 4 creatures → opens the Windswept Terrace |
| ai_03_terrace | The Windswept Terrace | explore the terrace, 3 Windstones, calm 2 Sky Rays |
| ai_04_quartz | Feathers and Quartz | explore 60% of the floating isles, deliver 2 Feather Quartz → opens the Skywatch Perch |
| ai_05_guardian | The Skywatcher | calm the guardian |
| ai_s1_foxes | Cloud Fox Chase (side) | calm 3 Cloud Foxes |
| ai_s2_chimes | Garlands for the Chimes (side) | deliver 4 Sky Lilies |

## Materials

- Sky Lily: bloom node, on the Breezy Shores and in the Sky Lily Garden.
- Windstone: ore node, pale blue.
- Feather Quartz: crystal node, pink-white, on the terrace and the east isle.
- Skywatcher's Plume: guardian reward.

## Shared-code fix made for this isle

Bridge decks sag in the middle, but the deck collider and `IsleShape.LocalHeight` were straight, so on a 21 m bridge
you floated about 0.5 m above the planks. `IsleShape.BridgeSag` is now the one sag curve. The planks, rails,
`LocalHeight` and a segmented deck collider (`IsleBuilder.BuildBridges`) all use it.

## To deepen

- A real "cloud" bridge style; the builder draws `cloud` like `planks` today, so Air uses stone and planks.
- A visible hover lift during the tornado phase (shared boss code).
- A rank-gate entry in `ranks.json`.
