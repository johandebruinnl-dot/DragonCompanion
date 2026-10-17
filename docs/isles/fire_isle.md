# Fire Isle

Status: everything below that the design brief doesn't fix is **[PROPOSED]**. The brief fixes the element, the
volcanic look (lava-lit rock, basalt, glowing cracks, fire temples, safe ledges and clear hazard graphics), the
creature families (ember sprites, fire lizards, volcanic beasts), the material families (ember stones, fire gems,
heat-resistant ore), the Molten Warden name and the children's-mode rule.

- **Slot:** 2, at x = 6000.
- **Rank band:** E (`minRank` E). Isles above F are reviewed in explorer mode until the E promotion exists.
- **Files:** `Resources/Data/Isles/fire.json`, `World/Isles/FireKit.cs`, `Enemies/Creatures/FireCreatures.cs`.

## Layout

| Level | Height | Area | Rank | Unlock |
|---|---|---|---|---|
| Base ground | 0 m | Ashfall Outskirts: arrival plaza, Dragon Head Rock, Ember Spring, Lava Falls pool | E | open |
| Plateau 1 | 4.5 m | Basalt Terraces: Ember Shrine, the lava stream, basalt columns | E | `fire_02_embers`, through a lava-fall curtain on the south-east ramp |
| Plateau 2 | 9 m | Caldera Sanctum: the guardian arena | E | `fire_04_obsidian`, through obsidian spikes on the west ramp |

The isle is about 125 × 130 m. The main path runs north from the arrival plaza, up the south-east ramp onto the
Basalt Terraces, west round the foot of the Caldera, and up the west ramp into the Sanctum. Branch paths lead to
the Dragon Head Rock (west) and the Ember Spring (east).

**Barriers sit partway up their ramps** (about 40 % of the way, just below the upper level's edge), not 1 m
before the foot as the template says. At the foot a ramp is still level with the ground and its sides are
gentle, and the tamer climbs slopes up to 50°, so a barrier there can be walked round. Higher up, the ramp's
sides are too steep to climb, so the barrier really closes the way.

## Look

- **Ground:** warm ash greys with dark basalt flows, rust and ochre streaks; darker, warmer basalt on the
  terraces; the ground scorches red-orange next to lava. No grass, only sparse golden dry-grass tufts.
- **Lava (never walkable):** a stream oozes from the foot of the Caldera cliff, runs across the Terraces and
  pours over the north-east edge into a splash pool (Lava Falls); a second stream runs from the Ember Spring off
  the isle's rim into the clouds; small lava pools sit on both levels. Lava uses the animated water shader in
  hot colours with strong emission, over a dark crust with a hot inner rim. Every stream segment and pool has an
  invisible obstacle collider (blocks the tamer and carves the NavMesh); the kit reserves that ground before
  gather nodes are placed.
- **Props:** hexagonal basalt column clusters (the signature rock), flame trees (red, orange and gold leaves),
  charred snags, dark lava rocks, ash mounds, small fire crystals, obsidian shards, fire lilies, dry scrub,
  steam vents and glowing zig-zag cracks.
- **Gather nodes:** the builder puts crystal and ore nodes on a mossy forest rock; the kit swaps that rock for
  dark basalt.
- **Landmarks:** Dragon Head Rock (a huge carved basalt dragon head with glowing slit-pupil eyes, horns and cheek
  frills, facing south-south-east towards the path and the camera, drooling lava into a pool),
  Ember Spring (a bubbling lava pool ringed by basalt columns), Ember Shrine (a stone floor, six basalt pillars
  with little flames and a big brazier), Lava Falls.
- **Atmosphere:** warm red-orange haze, a dusky purple-to-orange sky, rising embers over the whole isle,
  drifting ash flakes, a smoke plume above the Caldera, warm light shafts. Ambience bed: `amb_glade` (low rumble
  and warm-night crickets) until a dedicated lava ambience exists.

## Creatures

| Creature | Plan | Look | Abilities | Where |
|---|---|---|---|---|
| Ember Fox | Quadruped, fluffy tail + flame + long snout | warm orange, cream muzzle, cheeks and chest, dark stockings and ear tips, a big bushy tail with a golden tip and a real little flame | Nip; Ember Flick (projectile) | Outskirts |
| Ash Salamander | low Quadruped, scales, long snout, short legs | sooty grey with orange spots, axolotl-like ember gills, glowing back bumps and tail tip | Tail Swish; Smoky Breath (cone) | Outskirts west, Terraces |
| Magma Beetle | Crawler, shell + crystals + glow + antennae, stubby legs | dark red shell with glowing seams, three big fire crystals | Shell Bonk; Magma Roll (line) | Terraces |

## Guardian: Molten Warden

A Brute, 2.6× size: a basalt body with orange horns and back spikes, glowing eyes, a crown of three little
flames, fine lava cracks wandering out from a glowing magma heart over an orange-glowing belly, boulder shoulders,
craggy rocks on its back and arms, and glowing cracks down its forearms.

1. **From 100 % HP:** Basalt Smash, Lava Pools (four circles).
2. **From 66 % HP:** adds Fire Breath (cone) and calls two Magma Beetles; 10 % faster.
3. **From 33 % HP:** adds Eruption Ring (knockback); Lava Bubbles land in the arena every 7 s; 20 % faster.

The arena is ringed by tall basalt column clusters and braziers, with glowing cracks across the caldera floor.
Calming it records `molten_warden` and drops Fire Crystals, Obsidian Shards and a Warden's Ember.

## Balance (rank rule)

Every creature, its area, the guardian and the summons are rank E, the isle's band, so under the "rank decides fights" rule each fight plays like an F-vs-F fight with the base stats in the file (close to Forest Isle's numbers). A rank-F team can't win here; the autotest runs the isle at rank E.

## Quests (guide: Keeper Flint, on the plaza rim)

| Id | Title | Objectives |
|---|---|---|
| fire_01_arrive | Hello, Fire Isle! | talk to Keeper Flint (starts on arrival) |
| fire_02_embers | A Warm Welcome | 4 Ember Flowers, calm 4 creatures on the isle → opens the Basalt Terraces |
| fire_03_terraces | Up the Basalt Steps | visit the Terraces, 3 Fire Crystals, calm 2 Magma Beetles |
| fire_04_obsidian | Cool as Obsidian | explore 60 % of the isle, deliver 2 Obsidian Shards → opens the Caldera Sanctum |
| fire_05_guardian | The Molten Warden | calm the guardian |
| fire_s1_foxes | Fox Tails (side) | calm 3 Ember Foxes |
| fire_s2_lanterns | Crystal Lanterns (side) | deliver 4 Fire Crystals |

"Explore the Basalt Terraces" is a `Visit` objective with the zone-qualified target `fire_isle:heartland`.
An `Explore` objective with a bare area id would also tick when you explore *any* isle's "heartland" (Forest's
`fi_03_heart` has exactly that problem).

## Materials

Ember Flower (bloom node, Outskirts), Fire Crystal (crystal node, Terraces), Obsidian Shard (ore node, Terraces
and east Outskirts). The guardian also gives a Warden's Ember.

## Build time

The first visit's build time is mostly creature sculpting (Surface Nets over every SDF primitive), not the isle:
the isle itself builds in about 0.7–1.1 s. Small decorations (back rocks, flames, veins, crystals) are rigid parts,
not sculpt primitives, to keep that cost down. Under the same machine load the Fire Isle builds as fast as Forest.

## To deepen

- A dedicated lava/rumble ambience clip (needs `SynthAudio`, shared).
- The plaza and arena ring use the shared cobblestone texture, which has green moss baked into the mortar.
- Hazard timing and cooling zones from the brief (e.g. vents that puff on a timer, cooled-rock stepping stones).
- Basalt bridges and a volcanic cavern; a fire temple interior.
