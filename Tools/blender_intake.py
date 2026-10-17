"""Blender (background) intake for image-to-3D character models.

blender -b -P Tools/blender_intake.py -- <input.glb|.gltf|.fbx|.obj> <output.fbx> [target_tris]

* imports the model, joins every mesh into one object, applies transforms,
* decimates to about `target_tris` triangles (default 30000) if it is heavier,
* puts the feet on the ground (min Z = 0) and centres it on X/Y,
* exports an FBX for Unity (Y up, -Z forward) with its textures copied next to it.

Facing, size and the skeleton are worked out by the game (DragonModelImport), so nothing else is needed here.
"""
import os
import sys

import bpy

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
if len(argv) < 2:
    print("usage: blender -b -P blender_intake.py -- input output.fbx [target_tris]")
    sys.exit(1)
src, dst = os.path.abspath(argv[0]), os.path.abspath(argv[1])
target = int(argv[2]) if len(argv) > 2 else 30000

bpy.ops.wm.read_factory_settings(use_empty=True)
ext = os.path.splitext(src)[1].lower()
if ext in (".glb", ".gltf"):
    bpy.ops.import_scene.gltf(filepath=src)
elif ext == ".fbx":
    bpy.ops.import_scene.fbx(filepath=src)
elif ext == ".obj":
    bpy.ops.wm.obj_import(filepath=src)
else:
    print("unsupported input: " + ext)
    sys.exit(1)

meshes = [o for o in bpy.context.scene.objects if o.type == "MESH"]
if not meshes:
    print("no meshes found")
    sys.exit(1)

# Drop any imported armature / animation: the game supplies its own procedural rig.
for o in list(bpy.context.scene.objects):
    if o.type == "ARMATURE":
        for m in meshes:
            for mod in list(m.modifiers):
                if mod.type == "ARMATURE":
                    m.modifiers.remove(mod)
        bpy.data.objects.remove(o, do_unlink=True)

bpy.ops.object.select_all(action="DESELECT")
for m in meshes:
    m.select_set(True)
bpy.context.view_layer.objects.active = meshes[0]
for m in meshes:
    m.parent = None
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
if len(meshes) > 1:
    bpy.ops.object.join()
obj = bpy.context.view_layer.objects.active
obj.name = os.path.splitext(os.path.basename(dst))[0]

# Triangulate count, then decimate if needed.
tris = sum(len(p.vertices) - 2 for p in obj.data.polygons)
print(f"[intake] {tris} triangles in source")
if tris > target * 1.15:
    mod = obj.modifiers.new("Decimate", "DECIMATE")
    mod.decimate_type = "COLLAPSE"
    mod.ratio = max(0.02, target / float(tris))
    mod.use_collapse_triangulate = True
    bpy.ops.object.modifier_apply(modifier=mod.name)
    tris = sum(len(p.vertices) - 2 for p in obj.data.polygons)
    print(f"[intake] decimated to {tris} triangles")

# Feet on the ground, centred.
xs = [v.co.x for v in obj.data.vertices]
ys = [v.co.y for v in obj.data.vertices]
zs = [v.co.z for v in obj.data.vertices]
cx, cy, minz = (min(xs) + max(xs)) * 0.5, (min(ys) + max(ys)) * 0.5, min(zs)
for v in obj.data.vertices:
    v.co.x -= cx
    v.co.y -= cy
    v.co.z -= minz
obj.data.update()

os.makedirs(os.path.dirname(dst), exist_ok=True)
bpy.ops.export_scene.fbx(
    filepath=dst,
    use_selection=False,
    apply_unit_scale=True,
    apply_scale_options="FBX_SCALE_ALL",
    axis_forward="-Z",
    axis_up="Y",
    object_types={"MESH"},
    mesh_smooth_type="FACE",
    add_leaf_bones=False,
    bake_anim=False,
    path_mode="COPY",
    embed_textures=False,
)
print(f"[intake] wrote {dst} ({tris} triangles)")
