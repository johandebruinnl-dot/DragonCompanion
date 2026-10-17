# Rock Isle

Status: everything below that the design brief doesn't fix is **[PROPOSED]**. The brief fixes the element, stone
peaks, cliffs, mineral caves and geological ruins, crystal golems, shields and positional fighting, and the
guardian name Mountain Colossus ("sized appropriately for playable camera", itself marked [PROPOSED]).

- **Slot:** 5, at x = 15000.
- **Rank band:** D (`minRank` D). The Mountain Colossus records `mountain_colossus` when calmed, but `ranks.json`
  doesn't use it as a rank gate yet (shared file; wire it during integration).
- **Look:** warm sandstone mesas rather than grey peaks, so Rock reads differently from Ice and Mechanical at a
  glance. Creatures are calmed, never hurt.
- **Files:** `Resources/Data/Isles/rock.json`, `World/Isles/RockKit.cs`, `Enemies/Creatures/RockCreatures.cs`.

## Layout: three mesa levels

| Level | Height | Area | Unlock |
|---|---|---|---|
| Base ground | 0 m | Sandstone Foothills: arrival plaza, Balancing Rocks (west), Crystal Grotto (east) | open |
| Mesa 1 | 5 m | Sandstone Foothills (upper): Geode Garden | open (ramp 1 straight north of the portal) |
| Mesa 2 | 10 m | Mesa Heights: Old Quarry | `ri_02_quarry`, through a boulder pile on the west stairs |
| Mesa 3 | 15 m | Colossus Crown: the guardian arena inside a walled ring of crystal-tipped standing stones | `ri_04_crown`, through glowing rune-stones on the south stairs |

The isle is about 125 × 120 m with the most dramatic terraces of the template (three 5 m steps). The route is a
switchback: from the portal straight up ramp 1, west along Mesa 1's south terrace, north-east up the west stairs
(ramp 2), east along Mesa 2's south terrace, then north up the south stairs (ramp 3) onto the Crown. From the
portal you see all three cliffs and ramps stacked above each other. Each barrier stands partway up its ramp
(t ≈ 0.4) where the embankment can't be walked around; the outer boulders get footings down to the lower ground.

## Biome kit (RockKit)

- **Palette:** sand and terracotta ground with rusty streaks and sparse dry-grass patches, redder on each higher
  mesa; banded sandstone strata on every cliff; pale sandy paths; very sparse tough grass.
- **Props:** sandstone boulders (some big enough to block), hoodoo spires, glowing crystal outcrops (amber, rose,
  teal), sagebrush, wild-flower clumps, pebbles, a few junipers, and cairns marking the trails.
- **Landmarks:** the Balancing Rocks (a big boulder on a narrow pedestal), the Crystal Grotto (a rocky half-dome
  opening towards the isle, glowing crystals and a warm light inside), the Geode Garden (three cracked-open geodes
  lined with violet, amber and teal crystals), the Old Quarry (stacks of cut blocks, an ore cart and a hoist).
- **Ambience:** warm dust motes, soft sand drifting on the breeze, crystal sparkles over the Crown, warm light
  shafts. Audio bed `amb_meadow` (open breeze).
- **Barriers:** a pile of sandstone boulders (`boulders`); the last one adds glowing amber runes, a warm light and
  sparkles (`rune_boulders`).
- **Arena:** ten standing stones crowned with amber crystals, joined by low boulder walls (open where the stairs
  arrive), so Quake Ring can't push anyone off the top mesa; a warm light and sparkles.

## Creatures

| Creature | Plan | Abilities | Where |
|---|---|---|---|
| Stone Tortoise | Quadruped `shell`, short legs + customiser: tall domed shell with pale plates, chunky legs, a Stoneflower on top | Bonk; Shell Guard (shield while hurt) | Foothills west, Mesa Heights east |
| Pebble Armadillo | small Quadruped `shell`, `stripes` + customiser: sandy banded armour, armoured cap, pebbles on its back | Nudge; Pebble Roll (line telegraph) | Foothills south-east, Mesa 1 west; summoned by the Colossus |
| Crystal Golem | Brute `crystals` + customiser: grey-brown stone body of stacked, cracked faceted blocks (chest, back, belt, layered shoulders, limb plates, fists, feet), a flat stone cap and cheeks, glowing amber crystals on the shoulders and cap, a grass tuft | Thump; Crystal Toss (circle) | by the Crystal Grotto, Mesa Heights |

Glowing crystals are added after the rig has collected its renderers (`RockLateGlow`), so the rig's flash doesn't
switch their glow off.

## Guardian: Mountain Colossus

A Brute at 2.9× (about 3.8 m, readable from the gameplay camera), built like the golem from stacked, cracked,
faceted grey-brown stone blocks over dark seams (darker underneath, lighter worn tops), with three banded peaks on
its back tipped with glowing amber crystals, layered boulder shoulders, big stone fists and a tiny pine on its left
shoulder. Its face stays soft and friendly. Shared builder: `RockCreatureParts.StoneBody`.

1. **From 100% HP:** Big Swipe, Mountain Slam (big ring around itself), Boulder Toss (circle at range).
2. **From 66% HP:** adds Boulder Rain (four circles) and calls two Pebble Armadillos; 10% faster.
3. **From 33% HP:** rock armour (phase shield, 300 HP) and Quake Ring (a gentle 3 m push); Boulder Toss also lands as an
   arena hazard every 7 s. `ColossusArmour` shows the armour: plates with glowing seams snap on with a dust ring
   while the shield holds and crumble off in a burst of pebbles when it breaks.

Calming it records `mountain_colossus` and drops Earth Gems and Granite Ore; the story quest gives the Colossus
Heart-Stone.

## Quests

| Id | Title | Objectives |
|---|---|---|
| ri_01_arrive | Hello, Rock Isle! | Talk to Mason Brix (starts on arrival) |
| ri_02_quarry | Rocks and Rollers | 4 Granite Ore, calm 4 creatures on the isle → opens the Mesa Heights |
| ri_03_heights | Up the Mesa | explore the Mesa Heights, 3 Stoneflowers, calm 2 Crystal Golems |
| ri_04_crown | The Colossus Crown | explore 60% of the isle, deliver 3 Earth Gems → opens the Crown |
| ri_05_guardian | The Mountain Colossus | calm the guardian |
| ri_s1_tortoises | Tortoise Traffic (side) | calm 3 Stone Tortoises |
| ri_s2_flowers | A Stoneflower Bouquet (side) | deliver 5 Stoneflowers |

The guide is **Mason Brix** (outfit Guide: terracotta top, gold trim, brown hair, teal accent) on the plaza rim.

## Materials

Granite Ore (ore node with golden veins), Earth Gem (amber crystal node), Stoneflower (pink flower node). The
guardian quest gives the Colossus Heart-Stone.

## Checks

Autotest (`-isles ghost_isle,rock_isle`, team at rank D): every Rock Isle check passes. First visit builds in
1.9 s with the parallel creature sculpting (4.0–5.3 s before it), while other sessions load the machine. The Mountain
Colossus goes through all three phases and is calmed in about 25 s of test time.

## To deepen later

- Wire `mountain_colossus` into `ranks.json` as a rank gate (shared file).
- The brief's "breakable barriers" and "mining" mechanics: cracked walls the dragon can break, ore veins in the
  cliffs.
- Stone bridges between mesas and a mineral cave under the Crystal Grotto.
- A dedicated canyon-wind ambience instead of `amb_meadow`.
