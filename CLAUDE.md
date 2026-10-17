# Dragon Companion — project notes for Claude

- Design source of truth: `docs/DESIGN_CONTEXT_v3.1.txt`. Flag every newly invented name, number or layout as
  `[PROPOSED]`, in the JSON data files under `Assets/Game/Resources/Data`.
- World plan (owner decision, 2026-10-17): **all eight elemental isles now, from one template, then deepen them.**
  Every isle must ship with creatures, a guardian, a quest chain, gathering and fog of war, never as an empty
  landmass. How to build one: `docs/ISLE_TEMPLATE.md`, with Forest Isle as the reference.
- Zones: Mother Island stays at the origin. Isle *k* is built on demand at x = 3000·k and torn down when you leave.
  `IslandBuilder.Height / OnGround / InsideIsland` dispatch by position through `ZoneRegistry`, so they work in
  every zone. Per-isle data lives in `Resources/Data/Isles/<element>.json`, kits are `[IsleKit]` classes and
  creature tweaks are `[CreatureModel]` classes, so parallel work never shares a file.
- Unity 6000.6.5f1, URP (Forward renderer; custom shaders rely on it). The scene holds only `GameBootstrap`; the
  whole world, all art, UI and audio are generated in code.
- Keep gameplay rules engine-agnostic: `CombatSimulation`, `InventoryService`, `ProgressionService`,
  `QuestService`, `ZoneService`, `FogOfWarService` and `SaveService` must not depend on rendering. Presentation
  only observes them.
- Scale baseline: player 1.6 u, baby dragon 0.6 u, door 2.2 u, roads 3–4 u, trees 4 / 7 u.
- `UI.Anchored(name, parent, anchor, pos, size)` uses a **centre pivot**: `pos` is the element centre relative to
  the anchor point.
- `Mathf.SmoothStep` is an interpolation; use `MathUtil.Smooth(edge0, edge1, x)` for GLSL-style smoothstep.
- Children's mode: creatures are "calmed", never hurt graphically.
- Acceptance is never just "it compiles". Build Windows, run `-autotest`, run the EditMode tests, and look at the
  screenshots (commands in `README.md`).
