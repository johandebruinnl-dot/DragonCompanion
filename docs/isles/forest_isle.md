# Forest Isle (reference isle)

Status: everything below that the design brief doesn't fix is **[PROPOSED]**. The brief fixes the element, the
Grumpy Shroomling, the rank ladder and the children's-mode rule.

- **Slot:** 1, at x = 3000.
- **Rank band:** F → E. The Elder Root Guardian is the F → E rank gate in `ranks.json`.
- **Travel:** opens once the Mother Island tutorial (`q_rank`) is done. `q_portal` ("Beyond the Clouds") sends
  you to the Waystone Portal east of the Sky Overlook.

## Layout

| Level | Height | Area | Rank | Unlock |
|---|---|---|---|---|
| Base ground | 0 m | Mossy Outskirts: arrival plaza, Old Stump, Whisper Pond | F | open |
| Plateau 1 | 4.5 m | Whispering Heartland: the Great Tree | F | `fi_02_ranger`, through a thorny-vine barrier on the south ramp |
| Plateau 2 | 9 m | Elder Sanctum: the guardian arena | F | `fi_04_map`, through a glowing-root curtain on the inner ramp |

The isle is about 140 m across. The main path climbs both ramps: arrival plaza → south ramp → Heartland → inner
ramp → Sanctum. Two branch paths lead to the Old Stump (west) and Whisper Pond (east).

## Creatures

| Creature | Plan | Abilities | Where |
|---|---|---|---|
| Grumpy Shroomling | Hopper (hand-built) | Spore Puff (area around itself) | Outskirts, Heartland |
| Thornback Boarlet | Quadruped: tusks, green thorns, round ears | Bump; Thorny Charge (line telegraph) | Outskirts east, Heartland |
| Leaf Sprite | Flyer: leaf wings, leaf crown, glow | Seed Dart; Sprite Mend (heals its friends) | Heartland near the Great Tree |

## Guardian: Elder Root Guardian

A Brute, 2.6× size, with a bark body, moss, a leaf crown, root feet and glowing eyes. Its fight has three phases:

1. **From 100% HP:** Root Swipe, Root Slam (ring), Vine Lash (line).
2. **From 66% HP:** adds Root Eruption (four circles) and summons two Shroomlings; moves 10% faster.
3. **From 33% HP:** Thorn Ring (knockback); Root Eruption also runs as an arena hazard every 7 s; moves 20%
   faster.

Calming it records `elder_root_guardian` and drops Heartwood, Verdant Shards and an Elder Acorn.

## Quests

| Id | Title | Objectives |
|---|---|---|
| fi_01_arrive | Hello, Forest Isle! | Talk to Ranger Wren (starts on arrival) |
| fi_02_ranger | The Ranger's Request | 4 Sunpetals, calm 4 creatures on the isle → opens the Heartland |
| fi_03_heart | Into the Heartland | explore the Heartland, 3 Heartwood, calm 2 Leaf Sprites |
| fi_04_map | Map the Wilds | explore 60% of the isle, deliver 2 Verdant Shards → opens the Sanctum |
| fi_05_guardian | The Elder Root Guardian | calm the guardian |
| fi_s1_boarlets | Boarlet Round-up (side quest) | calm 3 Thornback Boarlets |
| fi_s2_glow | Glowing Gifts (side quest) | deliver 5 Glowcap Spores |

## Materials

Sunpetal, Glowcap, Verdant Shard and Heartwood (new). The guardian also gives an Elder Acorn (new).
