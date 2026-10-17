# Making a dragon model with image-to-3D

The game drives every dragon with its own procedural animation: stride-locked legs, follow behaviour, tail, head,
jaw and wing flaps. An image-to-3D model only supplies the **look**. You make the model, and the game rigs and
animates it. No Blender rigging or animation is needed from you.

## 1. Generate (Meshy, or Tripo)

1. Open **Image to 3D** and upload `ArtSource/Reference/ForestDragon_hero.png`. It's the best view, standing on all
   four legs. If the tool takes several views, also add `ForestDragon_front.png`, `_side.png` and `_back.png`.
2. Settings:
   - **Symmetry:** on.
   - **Texture:** on (base colour is enough; PBR is fine).
   - **Target polycount / remesh:** about **30,000 triangles**. This matters on Android, and eight dragons can be on
     screen at once.
   - **Topology:** triangles or quads; either works.
   - Pose: the dragon standing on four legs, facing the camera, with its mouth closed or slightly open.
3. Generate. Pick the result whose **legs are clearly separate** (not fused to the belly) and whose wings come off
   the shoulders. The rigging depends on that more than on fine detail.
4. **Download as FBX** (or GLB) **with textures**.

## 2. Put it here

Save the file in this folder as `ForestDragon.fbx` (or `.glb`), with its texture PNG next to it. Later dragons use
the same pattern: `FireDragon`, `IceDragon`, `GhostDragon`, `RockDragon`, `MechanicalDragon`, `LightningDragon`,
`AirDragon`. Then tell Claude it's there. Claude imports it, scales it to the game's 0.6-unit baby size, fits the
skeleton, skins it and checks the walk.

## 3. Licence: you decide this

- **Meshy free plan:** results are **CC BY 4.0**. Commercial use is fine, but the game must credit
  "Model created with Meshy — CC BY 4.0". Free models are also public on Meshy.
- **Meshy paid plan (Pro and up):** results are private and yours, with no credit needed.
- **Tripo:** check the plan's licence on its pricing page before shipping.

Every model gets logged in `docs/ASSETS_AND_LICENSES.md` with its tool, plan and licence.

## Other dragons and NPCs

Each one needs a reference image in the same style first, such as a character sheet like the Forest one. Generate
those images with your image tool, then repeat steps 1 and 2. NPCs work the same way (see the next section).

## People: the tamer and the NPCs

The tamer and the NPCs work like the dragons. The game keeps its own walking rig (stride-locked legs, arm swing,
casting, waving, talking, looking at you) and fits a skeleton to your model. Its shape is all the game uses to find
the joints, so the pose matters more than detail:

- **A-pose, upright:** standing straight and facing the camera, feet a little apart, arms held out and down at about
  45°. The hands must not touch the hips, and there should be a clear gap under each armpit. Hands open or loosely
  closed. The game lowers the arms to the walking pose itself.
- **No staff and no cape.** The game adds its own animated staff and cape to the tamer and Master Rowan. Paint them
  out of the reference image first if it shows them.
- **About 25,000 triangles**, with texture on and symmetry on.
- Names: `Tamer`, `MasterRowan`, `ProfessorLumi`, `Fern` (for example `Tamer.glb`).

Each model is scaled to its procedural figure's height (the top of the head at 1.6 units; Master Rowan's hat goes
higher). Long robes are fine for the NPCs, because they don't walk. Their feet just can't be found under the robe,
so the leg joints are guessed.
