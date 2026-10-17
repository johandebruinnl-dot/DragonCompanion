# Lightning Isle

Status: everything below that the design brief doesn't fix is **[PROPOSED]**. The brief fixes the Lightning
element and the children's-mode rule.

- **Slot:** 7, at x = 21000.
- **Rank band:** B (minRank B). The Tempest Sovereign is recorded as a guardian (`tempest_sovereign`) but isn't a
  rank gate in `ranks.json` yet.
- **Rank:** every area, every creature and the guardian are rank B. Rank decides fights, so creatures are
  only beatable at rank B and up; equal-rank fights play like rank-F fights with the base stats in the file.
- **Files:** `Resources/Data/Isles/lightning.json`, `World/Isles/LightningKit.cs`,
  `Enemies/Creatures/LightningCreatures.cs`.

## Layout

| Level | Height | Area | Rank | Unlock |
|---|---|---|---|---|
| Base ground | 0 m | Crackle Flats: arrival plaza (south-east) with arcing rods, the Storm Pools, the Rod Circle, the Crystal Grove | B | open |
| Plateau 1 | 4.5 m | Stormcrest Heights: the Thunder Spire | B | `li_02_rods`, through a storm wall on the east ramp |
| Plateau 2 | 9 m | Tempest Throne: the guardian arena with a glowing storm sigil | B | `li_04_crystals`, through a storm wall on the inner ramp |

The isle is about 122 m across. You arrive in the south-east facing north-west. The main path climbs the east ramp,
crosses Stormcrest Heights and goes up the inner ramp to the Tempest Throne. Branch paths lead to the Storm Pools and
the Rod Circle (south and south-west), the Thunder Spire (on the heights) and the Crystal Grove (north-east).

## Biome (LightningKit)

The isle should feel exciting, not scary: a dark violet sky with bright yellow crystals, teal grass and lots of
small, friendly crackles.

- **Ground:** slate-violet stone with teal Thundergrass meadows and glints of crystal dust. Lighter lavender stone on
  the terraces, pale lavender flagstone paths, glowing teal-tipped grass.
- **Trees:** storm trees (zig-zag trunks like a lightning bolt, white thunderhead canopies with slate-blue
  undersides, little glowing spark fruit) and tall glowing crystal spires.
- **Scatter:** rocks with crystal shards, glowing crystal clusters, puddles that hug the ground (up to 32), copper
  lightning rods with glowing tips (up to 22), star-shaped spark flowers, and lavender cloud bushes.
- **Storm effects (`LightningKitStorm`):**
  - Short arcs (`VfxFactory.LightningArcs`) crackle off crystals and rod tips near the camera.
  - Arcs jump between linked rods (the Rod Circle, the arena and the plaza).
  - Every few seconds a friendly strike hits a rod or the Thunder Spire, with a brief flash of light.
  - Soft flashes glow inside the clouds.
- **Landmarks:**
  - The Thunder Spire: a 9.5 m crystal with a copper scaffold ring and frequent strikes.
  - The Rod Circle: eight rods arcing to each other round a crystal on a stone disc.
  - The Storm Pools: glowing puddles and crystals.
  - The Crystal Grove: a ring of big crystals.
- **Barriers:** storm walls, made of two copper rod-posts, a fence of glowing zig-zag bolts (it reads from the top-down
  camera), a pulsing curtain of storm light and arcs jumping between the posts.
- **Arena:** ten lightning rods with crystals that arc to their neighbours (the ramp mouth is left open), a glowing
  zig-zag ring with six little lightning bolts in the floor, and a copper railing round the throne. The railing has
  boundary colliders, so knockbacks can't push you off; the ramp mouth stays open.
- **Atmosphere:** a dark violet storm sky with bright violet ambient light, so the ground stays readable. Ambience is
  `amb_waterfall` (a low, rain-like rumble), the closest existing clip; a dedicated `amb_storm` clip would be better.

## Creatures

| Creature | Plan | Abilities | Where |
|---|---|---|---|
| Spark Cat | Quadruped: glow, violet stripes, pointy ears with tufts; zig-zag tail tip, fluffy cheeks, whiskers, tail crackle | Spark Swipe; Static Pounce (line) | Crackle Flats, Stormcrest |
| Thunder Hawk Chick | Flyer: feather wings, beak; zig-zag crest, fluffy cheeks, tail fan, the odd spark | Static Chirp (projectile); Spark Flutter (cone) | Rod Circle, Crystal Grove, Stormcrest |
| Storm Elemental | Brute: glow, crystals; white cloud shoulders, cloud fists and "hair", a ring of hip clouds, glowing chest bolt, back crystals, crackle | Storm Thump; Thunderclap (ring) | Stormcrest |

## Guardian: Tempest Sovereign

A thunder-lion Quadruped at 2.5× size, and the Spark Cats' guardian. It is yellow with violet stripes, with a puffy
violet cloud mane framing its face, a crown of five glowing crystals, back crystals, glowing eyes, a zig-zag tail
tip and crackling arcs. The mane and the Elemental's outer clouds are rigid parts, which keeps the first-visit
sculpt quick. Its phases:

1. **From 100% HP, charged-ground grid:** Thunder Swipe. Charged Ground (five circles) is also an arena hazard every
   7 s.
2. **From 66% HP, chain bolts:** Chain Bolt (projectile) and Bolt Line (line); the grid hazard slows to every 9 s;
   moves 10% faster.
3. **From 33% HP, final storm:** adds Storm Burst (ring). Spark Rain (six circles) runs as a hazard every 5 s; moves
   20% faster.

Calming it records `tempest_sovereign` and drops Storm Crystals and Conductive Ore. The quest reward is the
Sovereign's Spark.

## Quests

| Id | Title | Objectives |
|---|---|---|
| li_01_arrive | Hello, Lightning Isle! | Talk to Stormkeeper Juno (starts on arrival) |
| li_02_rods | Calm Before the Storm | 4 Thundergrass, calm 4 creatures → opens Stormcrest Heights |
| li_03_heights | Up to Stormcrest | explore the heights, 3 Conductive Ore, calm 2 Storm Elementals |
| li_04_crystals | Charge the Rods | explore 60% of the isle, deliver 2 Storm Crystals → opens the Tempest Throne |
| li_05_guardian | The Tempest Sovereign | calm the guardian |
| li_s1_chicks | Fizzy Chicks (side) | calm 3 Thunder Hawk Chicks |
| li_s2_snacks | Spark Snacks (side) | deliver 5 Thundergrass |

## Materials

- Thundergrass: herb node, teal.
- Storm Crystal: crystal node, yellow.
- Conductive Ore: ore node, yellow veins.
- Sovereign's Spark: guardian reward.

## To deepen

- A storm ambience clip and a soft thunder sound for the rod strikes.
- A rank-gate entry in `ranks.json`.
- Optional light rain in the outskirts.
