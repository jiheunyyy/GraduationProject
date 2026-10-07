"""Run with Blender --background --disable-autoexec --python AgentScripts/Export/ExportRabbit.py.

Read the supplied source without saving it; export only the rabbit and its rig.
"""
import json
from pathlib import Path

import bpy


ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "Assets/_Project/TrackA_Game/Models/Rabbit"
OUT.mkdir(parents=True, exist_ok=True)
bpy.ops.wm.open_mainfile(filepath=str(ROOT / "rabbit.blend"), use_scripts=False)
rabbit = bpy.data.objects["Rabbit"]
rig = rabbit.find_armature()
if not rig:
    raise RuntimeError("Rabbit is missing an armature")

print("RABBIT_SOURCE " + json.dumps({
    "bounds": [list(v) for v in rabbit.bound_box],
    "rabbit_transform": [list(row) for row in rabbit.matrix_world],
    "rig_transform": [list(row) for row in rig.matrix_world],
    "bones": {b.name: {"head": list(b.head_local), "tail": list(b.tail_local)}
              for b in rig.data.bones},
    "materials": [m.name for m in rabbit.data.materials],
    "images": [{"name": im.name, "path": im.filepath, "packed": bool(im.packed_file)}
               for im in bpy.data.images],
}, indent=2))

# The stored scene is mid-Jump. Export the rest pose for procedural digging.
# The original Jump/Run clips are retained in the untouched .blend source.
rig.animation_data_clear()
for pb in rig.pose.bones:
    pb.matrix_basis.identity()
bpy.context.view_layer.update()

# Preserve packed colour images independently of the old Blender material nodes.
for im in bpy.data.images:
    if im.type != 'IMAGE' or not im.has_data:
        continue
    image_path = OUT / (Path(im.name).stem + ".png")
    im.save_render(filepath=str(image_path))

bpy.ops.object.select_all(action='DESELECT')
rabbit.select_set(True)
rig.select_set(True)
bpy.context.view_layer.objects.active = rig
bpy.ops.export_scene.fbx(
    filepath=str(OUT / "Rabbit.fbx"),
    use_selection=True,
    object_types={'ARMATURE', 'MESH'},
    axis_forward='-Z', axis_up='Y',
    add_leaf_bones=False,
    use_armature_deform_only=False,
    bake_anim=False,
    path_mode='COPY', embed_textures=True,
)
print("RABBIT_EXPORTED " + str(OUT / "Rabbit.fbx"))
