# Ice Isle

Status: everything below that the design brief doesn't fix is **[PROPOSED]**. The brief fixes the element, the
look (snowfield, blue ice, crystal caves, frosty bridges, northern lights), the creature families (ice wisps,
snow beasts), the material families (frost petals, crystalline shards, blue gems), the Glacial Sentinel name and
the children's-mode rule.

- **Slot:** 3, at x = 9000.
- **Rank band:** E (`minRank` E). Isles above F are reviewed in explorer mode until the E promotion exists.
- **Files:** `Resources/Data/Isles/ice.json`, `World/Isles/IceKit.cs`, `Enemies/Creatures/IceCreatures.cs`.

## Layout

| Level | Height | Area | Rank | Unlock |
|---|---|---|---|---|
| Base ground | 0 m | Snowdrift Outskirts: arrival plaza, Frozen Pond, Crystal Hollow, Snowpuff Den | E | open |
| Plateau 1 | 4.5 m | Frostpine Heartland: the Frost Spire, snowy pines | E | `ice_02_frost`, through an ice wall on the south-west ramp |
| Plateau 2 | 9 m | Glacier Sanctum: the guardian arena | E | `ice_04_gems`, through a frost gate on the east ramp |

The isle is about 125 × 130 m. The main path runs north from the arrival plaza, up the south-west ramp onto the
Heartland, east round the foot of the Glacier, and up the east ramp into the Sanctum. Branch paths lead to the
Frozen Pond (west), Crystal Hollow (east) and the Frost Spire (on the Heartland).

**Barriers sit partway up their ramps** (about 40 % of the way, just below the upper level's edge), not at the
foot, so they can't be walked round (see `fire_isle.md`).

## Look

- **Ground:** soft blue-white snow with blue hollows and glassy ice patches; the Glacier Sanctum is bluer ice.
  No grass. Cliffs and rocks use painted rock with snow on every upward face.
- **Props:** snowy pines (a dark green rim on every tier with snow piled on top, a snow heap at the foot), young
  pines, frosted round trees and bushes, snow-capped rocks, glowing ice-crystal clusters (some big ones with a
  blue light), snowdrifts, snowball piles, white snowdrops. Ground detail: frosted grass tufts in patches and
  snow-capped pebbles (chunked meshes), and wind-ripple mottling in the snow colour.
- **Gather nodes:** the builder puts crystal and ore nodes on a mossy forest rock; the kit swaps that rock for a
  snow-capped one.
- **Landmarks:** the Frozen Pond (glassy, walkable ice with white cracks and skate loops, a snowy rim, frozen
  reeds), Crystal Hollow (a ring of tall glowing crystals round a 6 m centre crystal; Glacial Gem nodes keep
  their spots), the Frost Spire (a 9 m glowing ice spire on the Heartland), the Snowpuff Den (an ice-block igloo
  with a tunnel, snow-fort walls and snowball piles).
- **Atmosphere:** cool blue light and haze, gentle snowfall (the emitter follows the camera, so a few hundred
  flakes look like a whole isle of snow), twinkling frost glitter, cool light shafts. Ambience bed: `amb_meadow` (breathing wind) until a dedicated icy-wind ambience exists.

## Creatures

| Creature | Plan | Look | Abilities | Where |
|---|---|---|---|---|
| Frost Wolf Pup | Quadruped, pointy ears, fluffy tail | slate grey-blue with a white face mask, ruff, chest and belly, a darker saddle, a snowflake mark, frost sparkles | Nip; Snow Pounce (line) | Outskirts |
| Snowpuff Bear Cub | round Quadruped, round ears, short legs | cream puffball body, pink inner ears, red-and-cream knitted scarf | Fluffy Swat; Snowball (projectile) | Outskirts, Heartland |
| Enchanted Snowman | Brute, snow cap | white, a big bottom snowball, carrot nose, coal buttons, blue bobble hat, red striped scarf, twig fingers | Snowy Bonk; Snowball Volley (three circles) | Heartland |

## Guardian: Glacial Sentinel

A Brute, 2.7× size: ice-blue body, pale ice horns, glowing eyes, a crown of ice crystals, crystal shards on its
shoulders and back, a frosty beard with little icicles and icy gauntlets.

1. **From 100 % HP:** Glacier Fist, Frost Wave (cone).
2. **From 66 % HP:** adds Glacier Crack (line); Icicle Rain (four circles) lands every 7 s; calls two Snowpuff
   Cubs; 10 % faster.
3. **From 33 % HP:** hides behind an ice shield (150 shield HP) and adds Frost Stomp (knockback); Icicle Rain
   every 6 s; 20 % faster.

The arena is ringed by glowing crystal spires, with a glowing frost ring and frost lines on the glacier floor.
Calming it records `glacial_sentinel` and drops Ice Shards, Glacial Gems and a Sentinel's Snowflake.

## Balance (rank rule)

Every creature, its area, the guardian and the summons are rank E, the isle's band, so under the "rank decides fights" rule each fight plays like an F-vs-F fight with the base stats in the file (close to Forest Isle's numbers). A rank-F team can't win here; the autotest runs the isle at rank E. The Sentinel's ice shield (150) is a flat value: boss-phase shields are not rank-scaled in `BossController`, so at rank E it is effectively half as thick as written.

## Quests (guide: Scout Juniper, on the plaza rim)

| Id | Title | Objectives |
|---|---|---|
| ice_01_arrive | Hello, Ice Isle! | talk to Scout Juniper (starts on arrival) |
| ice_02_frost | Frosty Friends | 4 Frost Petals, calm 4 creatures on the isle → opens the Frostpine Heartland |
| ice_03_pines | Into the Frostpines | visit the Heartland, 3 Ice Shards, calm 2 Enchanted Snowmen |
| ice_04_gems | Light the Glacier | explore 60 % of the isle, deliver 2 Glacial Gems → opens the Glacier Sanctum |
| ice_05_guardian | The Glacial Sentinel | calm the guardian |
| ice_s1_cubs | Snowpuff Hugs (side) | calm 3 Snowpuff Bear Cubs |
| ice_s2_tea | Petal Tea (side) | deliver 5 Frost Petals |

"Explore the Frostpine Heartland" is a `Visit` objective with the zone-qualified target `ice_isle:heartland`
(see `fire_isle.md` for why not `Explore`).

## Materials

Frost Petal (flower node, Outskirts), Ice Shard (crystal node, Heartland), Glacial Gem (ore node, Heartland and
Crystal Hollow). The guardian also gives a Sentinel's Snowflake.

## To deepen

- A dedicated icy-wind ambience clip (needs `SynthAudio`, shared) and snow footsteps.
- The plaza and arena ring use the shared cobblestone texture, which has green moss baked into the mortar.
- Northern lights (the gameplay camera rarely sees the sky; better in a map/overview or a night variant).
- Slippery zones used sparingly, thaw/freeze interactions, a crystal cave and frosty bridges from the brief.
