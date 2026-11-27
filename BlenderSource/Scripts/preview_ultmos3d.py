import os
import math
import bpy
from mathutils import Vector

SRC_DIR = r"D:\Planet Discover\BlenderSource\CENARIO\PRIMEIRA FAZE\ultmos3d"
OUT_DIR = r"D:\Planet Discover\BlenderSource\Renders\ultmos3d_preview"
os.makedirs(OUT_DIR, exist_ok=True)

files = sorted([f for f in os.listdir(SRC_DIR) if f.lower().endswith(".glb") and "_shaded" not in f.lower()])

for idx, fn in enumerate(files):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=os.path.join(SRC_DIR, fn))
    meshes = [o for o in bpy.context.scene.objects if o.type == 'MESH']
    if not meshes:
        continue

    all_verts = []
    for o in meshes:
        for v in o.data.vertices:
            all_verts.append(o.matrix_world @ v.co)
    min_v = Vector((min(v.x for v in all_verts), min(v.y for v in all_verts), min(v.z for v in all_verts)))
    max_v = Vector((max(v.x for v in all_verts), max(v.y for v in all_verts), max(v.z for v in all_verts)))
    center = (min_v + max_v) * 0.5
    size = max((max_v - min_v).length, 0.5)

    cam_data = bpy.data.cameras.new("Cam")
    cam_obj = bpy.data.objects.new("Cam", cam_data)
    bpy.context.scene.collection.objects.link(cam_obj)
    bpy.context.scene.camera = cam_obj
    cam_obj.location = center + Vector((size * 1.15, -size * 1.15, size * 0.72))
    direction = center - cam_obj.location
    cam_obj.rotation_euler = direction.to_track_quat('-Z', 'Y').to_euler()

    l_data = bpy.data.lights.new("Sun", type='SUN')
    l_data.energy = 3.2
    l_obj = bpy.data.objects.new("Sun", l_data)
    bpy.context.scene.collection.objects.link(l_obj)
    l_obj.rotation_euler = (math.radians(48), 0, math.radians(35))

    world = bpy.data.worlds.new("W")
    bpy.context.scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs[0].default_value = (0.16, 0.18, 0.22, 1.0)
        bg.inputs[1].default_value = 0.9

    sc = bpy.context.scene
    sc.render.engine = 'BLENDER_EEVEE'
    sc.render.resolution_x = 384
    sc.render.resolution_y = 384
    sc.render.filepath = os.path.join(OUT_DIR, f"{idx:02d}_{fn[:-4]}.png")
    bpy.ops.render.render(write_still=True)
    print(f"[PREVIEW_OK] {idx:02d} -> {fn}")
