# Ghost Isle

Status: everything below that the design brief doesn't fix is **[PROPOSED]**. The brief fixes the element, the
black-violet spectral woods, mist, moonlit structures and glowing runes, the "eerie yet child-appropriate" tone and
the guardian name Veil Keeper (itself marked [PROPOSED] in the brief).

- **Slot:** 4, at x = 12000.
- **Rank band:** D (`minRank` D). The Veil Keeper records `veil_keeper` when calmed, but `ranks.json` doesn't use
  it as a rank gate yet (that file is shared; wire it during integration).
- **Tone:** cosy-spooky. Lanterns, glowing spirits, moonshrooms and soft mist under calm moonlight; no graves, no
  skulls, nothing gory. Creatures are calmed, never hurt.
- **Files:** `Resources/Data/Isles/ghost.json`, `World/Isles/GhostKit.cs`, `Enemies/Creatures/GhostCreatures.cs`.

## Layout

| Level | Height | Area | Unlock |
|---|---|---|---|
| Base ground | 0 m | Glimmerwood Outskirts: arrival plaza, Lantern Hollow (west), Moonlit Pool (east) | open |
| Plateau 1 | 4.5 m | Moonlit Heartland: Old Moon Arches (west), Whisper Willow (east) | `gi_02_lanterns`, through a teal spirit veil on the south-west stairs |
| Plateau 2 | 9 m | Veil Sanctum: the guardian arena in a ring of moon-lantern posts | `gi_04_veil`, through a deep violet veil on the inner stairs |

The isle is about 120 × 125 m. The arrival plaza is in the south; the main path climbs straight north up the old
stairs (ramp 1), crosses the Heartland and climbs the inner stairs (ramp 2) into the Sanctum, so both ramps line
up like a grand staircase seen from the portal. Branch paths lead to Lantern Hollow, the Moonlit Pool, the Old
Moon Arches and the Whisper Willow. Each barrier stands partway up its ramp (t ≈ 0.4), where the embankment is too
steep to walk around.

## Biome kit (GhostKit)

- **Palette:** twilight blue-teal moss with lavender meadows and soft glow-moss patches, deeper on the plateaus;
  violet-grey strata with teal moss on the cliffs; moonstone paths; teal-tipped grass.
- **Props:** spirit trees (curvy dark trunks, lavender-blue canopies; half carry hanging lanterns, half glowing teal
  buds), tall twilight spire trees, spirit ferns, teal and lilac moonshrooms, broken stone pillars, small shadow
  quartz clusters, and stone lanterns along every path (every third one lights the ground).
- **Landmarks:** Lantern Hollow (a giant glowing moonshroom in a ring of hanging lanterns), the Moonlit Pool (violet
  water, the moon's reflection, lily pads with glowing blooms), the Old Moon Arches (three stone arches with
  glowing runes and a floating moon crystal), the Whisper Willow (a huge pale willow with glowing strands and
  lanterns).
- **Ambience:** drifting teal and lilac spirit lights, faint mist sheets over the low woods and the Heartland, pale
  moonbeams. The moonlight itself is nearly neutral (a strongly blue sun turned every creature violet); the
  twilight mood comes from the sky, haze, ground and glows. Audio bed `amb_glade` (a dedicated night clip would be nicer, see below).
- **Barriers:** a stone gateway (two lantern pillars and a lintel hung with glowing charms) filled with a
  shimmering curtain of veil ribbons, a glowing threshold line across the stairs and rising sparkles (`veil` teal,
  `veil_deep` violet).
- **Arena:** eight moon-lantern posts (stone column, crescent moon, hanging teal or lilac lantern), a soft lilac
  light, spirit lights and mist.

## Creatures

| Creature | Plan | Abilities | Where |
|---|---|---|---|
| Lantern Wisp | Flyer `wisp` + customiser: flame curl, nub arms, a warm lantern (glows; its point light is amber) | Wisp Spark (projectile); Lantern Flash (ring around itself) | Outskirts west and east, Heartland |
| Spectral Fox | Quadruped `fluffyTail`, glow + customiser: cheek fluff, chest ruff, dark ear tips, teal crescent-moon mark, spirit flame on the tail | Nip; Phantom Dash (line telegraph) | Outskirts east, Heartland |
| Shade Bat | Flyer `batWings` + customiser: enormous ears (Flyers have none), head tuft, pink nose, fluffy chest | Wing Flap; Echo Squeak (cone) | Outskirts west, by the Old Moon Arches |
| Veil Echo | Copy of the Keeper's model (paler, no staff), 26 HP | Echo Orb | summoned by the Veil Keeper |

Glowing creature parts are added after the rig has collected its renderers (`GhostLateGlow`): the rig's
hurt/telegraph flash writes `_EmissionColor` on every renderer it knows, which would switch their glow off.

## Guardian: Veil Keeper

A floating hooded spirit (Flyer, 2.4×): the body becomes a deep violet robe with a teal hem, a hood with a floppy
point frames the pale face, sleeved arms rise while it casts, and it carries a crescent staff with a moon lantern.

1. **From 100% HP:** Shade Orb (projectile), Shadow Orbs (three circles), Veil Sweep (cone).
2. **From 66% HP:** summons two Veil Echoes ("Only one Keeper is real") and keeps Echo Call (summon, 18 s) in its
   set; 10% faster.
3. **From 33% HP:** Veil Blink (a 3.5 m knockback burst) and Moon Orbs (five circles, also an arena hazard every 7 s);
   25% faster. There is no teleport mechanic, so `VeilKeeperBlink` fakes the blink: during Veil Blink's windup the
   Keeper fades into a swirl of mist (the model shrinks away), then pops back with a bounce as the push ring goes
   off. One component, two bursts, no extra objects.

Calming it records `veil_keeper` and drops Shadow Quartz and Wisp Essence; the story quest gives a Moon Lantern.

## Quests

| Id | Title | Objectives |
|---|---|---|
| gi_01_arrive | Hello, Ghost Isle! | Talk to Lamplighter Lune (starts on arrival) |
| gi_02_lanterns | Lantern Light | 4 Spirit Blooms, calm 4 creatures on the isle → opens the Heartland |
| gi_03_heart | The Moonlit Heartland | explore the Heartland, 3 Shadow Quartz, calm 2 Shade Bats |
| gi_04_veil | Thin the Veil | explore 60% of the isle, deliver 3 Wisp Essence → opens the Sanctum |
| gi_05_guardian | The Veil Keeper | calm the guardian |
| gi_s1_foxes | Fox Hide-and-Seek (side) | calm 3 Spectral Foxes |
| gi_s2_quartz | Star-Lamps (side) | deliver 4 Shadow Quartz |

The guide is **Lamplighter Lune** (outfit Guide: violet top, teal trim, silver hair, lantern-gold accent) on the
plaza rim.

## Materials

Spirit Bloom (bloom node), Shadow Quartz (crystal node), Wisp Essence (moonshroom node; also dropped by Lantern
Wisps). The guardian quest gives a Moon Lantern.

## Checks

Autotest (`-isles ghost_isle,rock_isle`, team at rank D): every Ghost Isle check passes. First visit builds in
1.5 s with the parallel creature sculpting, while other sessions load the machine. The Veil Keeper goes through all three
phases and is calmed in about 20 s of test time.

## To deepen later

- Wire `veil_keeper` into `ranks.json` as the D → C gate (shared file).
- A dedicated night ambience (crickets, soft chimes, spirit whispers) instead of `amb_glade`.
- The brief's "light-based reveal" mechanic: lantern posts that reveal hidden paths or sleeping spirits.
- A friendly-spirit NPC or two, and "enchanted armour" creatures from the brief.
