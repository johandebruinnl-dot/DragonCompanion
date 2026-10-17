# Dragon Companion — project notes for Claude

- Design source of truth: `docs/DESIGN_CONTEXT_v3.1.txt`. Build **one milestone at a time** (P0–P11) and don't
  mass-generate islands. Flag every newly invented name, number or layout as `[PROPOSED]`, in the JSON data files
  under `Assets/Game/Resources/Data`.
- Unity 6000.6.5f1, URP (Forward renderer; custom shaders rely on it). The scene holds only `GameBootstrap`; the
  whole world, all art, UI and audio are generated in code.
- Keep gameplay rules engine-agnostic: `CombatSimulation`, `InventoryService`, `ProgressionService`,
  `QuestService` and `SaveService` must not depend on rendering. Presentation only observes them.
- Scale baseline: player 1.6 u, baby dragon 0.6 u, door 2.2 u, roads 3–4 u, trees 4 / 7 u.
- `UI.Anchored(name, parent, anchor, pos, size)` uses a **centre pivot**: `pos` is the element centre relative to
  the anchor point.
- `Mathf.SmoothStep` is an interpolation; use `MathUtil.Smooth(edge0, edge1, x)` for GLSL-style smoothstep.
- Children's mode: creatures are "calmed", never hurt graphically.
- Acceptance is never just "it compiles". Build Windows, run `-autotest`, run the EditMode tests, and look at the
  screenshots (commands in `README.md`).
