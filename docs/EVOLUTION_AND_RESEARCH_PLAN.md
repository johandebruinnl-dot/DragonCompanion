# Dragon evolution and research: plan and status

## Built so far (2026-10-17)

Everything below is data in `Resources/Data/research.json`, `evolution.json` and `ranks.json` (studies), and is
`[PROPOSED]`.

- **Paths:** each element has four dragon paths (Offense, Guard, Mystic, Utility), and you have four tamer paths
  (Assault, Warden, Scholar, Commander).
  - Each of you may follow **two**.
  - The names adapt the earlier project's design notes, e.g. Forest: Thornfang, Rootwarden, Lifesong, Trailkeeper.
- **Three steps per path:**
  - I (rank F) and III (rank D) give stat bonuses.
  - II (rank E) unlocks a **spell variant**: heavy burst, healing attack, counter guard or mending.
  - You switch a variant on yourself; it never turns on by itself.
  - Steps cost research points and the path's material, and need Academy studies (II: 1 study, III: 2 studies).
- **Research points:** 1 per 150 XP, plus quest rewards (`rewardResearch`) and rifts later. Old saves get their
  points back-filled from XP.
- **Studies:** Forest Studies I (F), Dragon Lore II (E, also needed for E → D) and Dragon Lore III (D, also needed
  for D → C).
- **Respec ("fresh start"):** costs 60 coins at the Academy, resets one side and refunds the research points
  (materials are not refunded).
- **Life stages:** Hatchling (F), Fledgling (E–D), Juvenile (C–B), Young adult (A) and Adult (S). Each stage
  scales the size, wings, tail and crest.
  - On promotion, an **evolution ceremony** plays at the Hatching Nest.
  - A **battle form** makes the dragon bigger while it fights and returns it to companion size afterwards. It's
    presentation only; the collider and NavMesh agent stay the same.
- **Academy panel:** rebuilt as a research tree with Studies, Dragon paths and Tamer paths tabs.
- **Code:**
  - rules: `ResearchService`, `EvolutionService` (pure C#);
  - session wiring: `GameSession.Research.cs`;
  - UI: `UI/AcademyPanel.cs`;
  - tests: `Tests/EditMode/ResearchTests.cs` and the autotest step in `Testing/AutoTest.Research.cs`.
- **Still to do:** tiers C/B/A/S, bond gates, combo skills, the adult ride form, and rebalancing path materials
  per element once every isle's materials are merged.

## Original plan (draft for review)

Status: **design proposal**. Everything not already in the brief (`DESIGN_CONTEXT_v3.1.txt` §5–§6) is `[PROPOSED]` and
will live in editable JSON data, not code. The two earlier projects were read for *ideas only*. No code or movement
from them is reused; the current procedural rig keeps all animation.

## 1. What the brief already fixes

- Ranks run **F → E → D → C → B → A → S → SS → SSS → Legendary**. Each promotion needs **XP + element-specific
  materials + research + 10 wins against same-rank creatures**. The Forest guardian gates F → E.
- **Battle transformations:** the dragon takes a stronger combat form as rank and skill grow, then returns to its
  cute companion look. The gameplay body size must not break collisions or the camera.
- **Rank S** unlocks riding and flying. SS/SSS/Legendary grow more powerful but stay manageable and camera-friendly.
- **Branching growth:** each element has more than one path, e.g. offence, defence/control, support/mobility. No
  branch may dominate. Research choices affect both upgrades and appearance.
- Bonding: feeding and care, affection, trust and **Soul Bond**.

Already built: ranks, XP, same-rank wins, the material and research checks, and the F → E requirement screen
(`ProgressionService`, `ranks.json`). The guardian is missing.

## 2. Life stages (how the dragon looks and grows) `[PROPOSED]`

| Stage | Ranks | Companion (exploring) | Battle form | Gameplay notes |
|---|---|---|---|---|
| **Hatchling** | F | baby, 0.6 u | none | Starter skills only |
| **Fledgling** | E–D | baby, slightly bigger (0.65 u) | ×1.5 for the duration of a fight | First battle form; branch choice at D |
| **Juvenile** | C–B | 0.75 u, longer horns and crest | ×1.8, stronger effects | Second branch skill |
| **Young adult** | A | 0.85 u | ×2.1 | Combo abilities with the tamer |
| **Adult** | S | **ride form** ×2.6 (summoned to ride or fly) | ×2.6 | Riding and flying; first extra companion slot |
| **Elder** | SS–SSS | as Adult, with rank effects | ×2.9 / ×3.2 | Raid-style isle bosses |
| **Legendary** | Legendary | as Adult, with an aura | cinematic summon, playable at ×3.5 | Endgame |

- One model per element covers Hatchling to Young adult. Each stage changes **proportions and parts**, not just size:
  longer horns, a fuller crest, bigger wings and a heavier tail. The fitted rig scales bone lengths, and the
  stage-specific parts are separate attachments, so no new rig is needed per stage.
- A second model per element is only needed from **Adult** (the ride form): 8 more image-to-3D models later.
- The collider, NavMesh agent and follow logic always stay the companion size. Battle forms are presentation only,
  as the brief requires.

## 3. Evolution paths (branches) `[PROPOSED]`

Chosen **at rank D** at the Academy, with a short ceremony at the Hatching Nest. A path can be changed at the
Academy for a gentle cost (coins plus one material). For players aged 8–12, a choice should never be a permanent
mistake.

| Element | Offence | Guard / control | Support / mobility |
|---|---|---|---|
| Forest | Thornfang | Rootwarden | Bloomkeeper |
| Fire | Emberclaw | Cinderguard | Hearthflame |
| Ice | Frostfang | Glacier Ward | Snowdancer |
| Ghost | Nightfang | Veilwarden | Moonweaver |
| Rock | Stonebreaker | Mountainheart | Pebblescout |
| Mechanical | Overdrive | Iron Sentinel | Field Engineer |
| Lightning | Stormfang | Voltshield | Sparkstrider |
| Air | Galeclaw | Windwall | Cloudrunner |

Each path is a short chain of **path nodes** (see §4). Each node unlocks a passive bonus, a new skill or a skill
variant, and one visual change, for example Rootwarden's bark armour plates or Bloomkeeper's flowers in the crest.
**Balance rule:** every path has a clear weakness and counterplay. The offence path hits hardest but is fragile; the
guard path is tanky with lower damage; the support path heals and moves fast but deals little burst. The element
matrix stays as it is.

## 4. Research at the Dragon Academy `[PROPOSED]`

Research is how the player *learns* their dragon's growth. It combines quick, readable lessons (dialogue plus an
optional mini-task) with material costs.

- **Element studies** (Forest Studies I, II, III…): one is required for each promotion; Forest Studies I exists
  today. Costs are element materials from the current isle, and each study gives XP.
- **Path nodes** (from rank D): 3 tiers per path. Tier 1 at D, tier 2 at B, tier 3 at S. Cost: **research points**
  plus that path's material.
- **Bond studies:** need a Soul Bond level (see §5) and unlock tamer + dragon **combo skills**, such as Forest +
  tamer Healing Bloom → "Blooming Shield".
- **Field studies:** gathering, crafting and map perks, e.g. see gatherables on the minimap.

Research points: 1 per 150 XP, plus quest rewards. Research is **instant**, with no real-time timers in children's
mode. The Academy shows owned versus missing materials, which isle drops each one, and a preview of the new look.

## 5. Bond and care `[PROPOSED]`

- **Soul Bond 0–100**, raised by petting, feeding treats, fighting together, napping near the dragon and finishing
  quests. It's shown as the hearts in the HUD; feeding already raises it.
- Bond gates: **D promotion needs bond 30**, B needs 60, S needs 90 ("your dragon trusts you to ride"). Bond also
  unlocks the bond studies above.
- **Personality** (the existing "Gentle & playful" and similar, plus one of Curious, Brave, Gentle, Playful or Loyal)
  only changes idle behaviour and voice lines, never power.

## 6. Promotion requirements (sketch, all data)

| Promotion | XP | Same-rank wins | Materials (example: Forest) | Research | Other |
|---|---|---|---|---|---|
| F → E | 300 | 10 | 5 Sunpetal, 5 Glowcap, 2 Verdant Shard | Forest Studies I | Elder Root Guardian |
| E → D | 900 | 10 | 8 Heartwood, 4 Verdant Shard, 2 Ancient Seed | Forest Studies II | Bond 30, second isle unlocked |
| D → C | 2000 | 10 | tier-3 element set | Forest Studies III, path tier 1 | Isle guardian |
| … | … | 10 | per element | studies + path nodes | guardians, bond gates |

Weaker creatures still give (less) XP but never count as same-rank wins. That's already enforced in
`ProgressionService.RecordVictory`.

## 7. The evolution moment (presentation)

This reuses the hatching scene's tech: the Hatching Nest, element crystals, rune ring, VFX and audio.
1. The Academy says "Your dragon is ready!" and the player walks to the Hatching Nest.
2. The dragon glows, rises, and its silhouette morphs to the new stage. Bones scale and the new parts grow in.
3. A burst of element light, then the name banner: "Sprout grew into a Fledgling!"
4. On the first evolution with a battle form, a short preview of that form plays.

## 8. Data model (to add)

- `evolution.json`: per element, the stages (rank range, companion scale, battle scale, bone-length multipliers and
  stage attachments) and the paths (id, display name, nodes).
- `research.json`: studies and path nodes (id, element, kind, tier, rank required, bond required, cost,
  prerequisites, effects such as stat multipliers, an ability unlock, a skill variant or a visual attachment).
- The save gets `stage`, `pathId`, `pathNodes[]`, `bond` (already saved), `researchPoints` and `personality`, with a
  version bump and migration in `SaveService`.
- Rules stay in pure C# services (`EvolutionService`, an extended `ProgressionService`), unit-tested like the rest.
  The presentation only observes them.

## 9. Suggested milestones

1. **E1:** the research and evolution data and services, Academy research tree UI, and research points (Forest
   only), with EditMode tests.
2. **E2:** the F → E evolution ceremony at the Hatching Nest and the Fledgling stage (bone scaling and new parts),
   plus the first battle form.
3. **E3:** path choice at D with three Forest path nodes each, and respec.
4. **E4:** Soul Bond gates and the first combo skill.
5. Repeat for each element alongside its isle (P10).

## 10. Gameplay inspired by MMO conventions (for later)

As you asked, these are well-known genre patterns, not any game's code or assets, mapped onto our islands:
- Quest hubs per isle, with "!" and "?" markers (we already have both).
- Ability hotbar with cooldowns and a short global cooldown.
- Talent-style paths (§3).
- Gathering and crafting professions (herbalism, gem cutting, dragon-treat cooking).
- Reputation with each isle's people.
- Isle "dungeons" and the guardian boss fights with clear phases.
- Mounts at S (the ride form).
- Flight paths between discovered isles (the portal terrace).
- Daily friendly tasks.
- Later, shared hubs in multiplayer (brief §12).
