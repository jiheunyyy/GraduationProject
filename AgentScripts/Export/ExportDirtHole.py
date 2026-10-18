"""Run in Blender background mode; keep the supplied GLB unchanged."""
import bpy, math, json
from pathlib import Path
from mathutils import Vector

root = Path(__file__).resolve().parents[2]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=str(root / 'ModelSources/두더지굴/dirt--hole/source/Dirt_Hole.glb'))
source = next(o for o in bpy.context.scene.objects if o.type == 'MESH')
materials = list(source.data.materials)
colors = [m.node_tree.nodes.get('Principled BSDF').inputs['Base Color'].default_value[:] for m in materials]
red = max(range(len(colors)), key=lambda i: colors[i][0] - colors[i][1])
vertices = [source.matrix_world @ v.co for v in source.data.vertices]
bottom = min(v.z for v in vertices)
# Normalize the original 2m diameter to 1m. Keep the rim and dirt topology.
vertices = [Vector((v.x * .5, v.y * .5, (v.z-bottom) * .5)) for v in vertices]
groups = {'RedRim': []}
for p in source.data.polygons:
    center = sum((vertices[i] for i in p.vertices), Vector()) / len(p.vertices)
    name = 'RedRim' if p.material_index == red else 'Soil_%02d' % (int((math.atan2(center.y, center.x)+math.pi)/(2*math.pi)*8)%8)
    groups.setdefault(name, []).append(p)
objects = []
for name, polygons in groups.items():
    ids = sorted({i for p in polygons for i in p.vertices})
    mapping = {v:i for i,v in enumerate(ids)}
    mesh = bpy.data.meshes.new(name)
    part_vertices = [vertices[i].copy() for i in ids]
    if name != 'RedRim':
        for v in part_vertices:
            radius = math.hypot(v.x, v.y)
            if radius > .442:
                v.x *= .442/radius; v.y *= .442/radius
    mesh.from_pydata(part_vertices, [], [[mapping[i] for i in p.vertices] for p in polygons])
    for m in materials: mesh.materials.append(m)
    for dest, original in zip(mesh.polygons, polygons): dest.material_index = original.material_index
    obj = bpy.data.objects.new(name, mesh); bpy.context.collection.objects.link(obj)
    if name != 'RedRim':
        modifier = obj.modifiers.new('Soil thickness', 'SOLIDIFY'); modifier.thickness = .035
        bpy.context.view_layer.objects.active = obj
        bpy.ops.object.modifier_apply(modifier=modifier.name)
    objects.append(obj)
bpy.data.objects.remove(source, do_unlink=True)
bpy.ops.object.select_all(action='DESELECT')
for obj in objects: obj.select_set(True)
out = root/'Assets/_Project/TrackA_Game/Models/DirtHole'
out.mkdir(parents=True, exist_ok=True)
bpy.ops.export_scene.fbx(filepath=str(out/'DirtHole.fbx'), use_selection=True, object_types={'MESH'},
    axis_forward='-Z', axis_up='Y', apply_unit_scale=True, bake_anim=False, add_leaf_bones=False)
print('DIRT_HOLE_EXPORTED', json.dumps({'colors':colors,'redMaterial':red,'parts':list(groups)}))
