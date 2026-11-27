import os
import math
import bpy
from mathutils import Vector

OUT_PORTRAITS = r"D:\Planet Discover\Game\Assets\Resources\Textures\UI\Portraits"
os.makedirs(OUT_PORTRAITS, exist_ok=True)

TARGETS = [
    (r"D:\Planet Discover\Game\Assets\Resources\Models\KharDun\npc_koor_dwarf_merchant.fbx",
     r"D:\Planet Discover\Game\Assets\Resources\Textures\KharDun\npc_koor_dwarf_merchant_albedo.png",
     "portrait_npc_anao_koor.png",
     (0.10, 0.06, 0.05, 1.0),
     (1.0, 0.72, 0.34),
     0.72),
    (r"D:\Planet Discover\Game\Assets\Resources\Models\KharDun\boss_colosso_subterraneo.fbx",
     r"D:\Planet Discover\Game\Assets\Resources\Textures\KharDun\boss_colosso_subterraneo_albedo.png",
     "portrait_boss_colosso_subterraneo.png",
     (0.08, 0.02, 0.04, 1.0),
     (1.0, 0.28, 0.14),
     0.68),
]

for fbx_path, alb_path, out_name, bg_col, rim_col, focus_z_ratio in TARGETS:
    if not os.path.exists(fbx_path):
        continue
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=fbx_path)
    meshes = [o for o in bpy.context.scene.objects if o.type == 'MESH']
    if not meshes:
        continue

    if os.path.exists(alb_path):
        img = bpy.data.images.load(alb_path)
        mat = bpy.data.materials.new("PortraitMat")
        mat.use_nodes = True
        bsdf = mat.node_tree.nodes.get("Principled BSDF")
        tex = mat.node_tree.nodes.new("ShaderNodeTexImage")
        tex.image = img
        mat.node_tree.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
        bsdf.inputs["Roughness"].default_value = 0.52
        for o in meshes:
            o.data.materials.clear()
            o.data.materials.append(mat)

    verts = [o.matrix_world @ v.co for o in meshes for v in o.data.vertices]
    min_x = min(v.x for v in verts); max_x = max(v.x for v in verts)
    min_y = min(v.y for v in verts); max_y = max(v.y for v in verts)
    min_z = min(v.z for v in verts); max_z = max(v.z for v in verts)
    cx = (min_x + max_x) * 0.5
    cy = (min_y + max_y) * 0.5
    h = max(0.5, max_z - min_z)
    focus = Vector((cx, cy, min_z + h * focus_z_ratio))

    cam_d = bpy.data.cameras.new("Cam")
    cam_d.lens = 65
    cam_o = bpy.data.objects.new("Cam", cam_d)
    bpy.context.scene.collection.objects.link(cam_o)
    bpy.context.scene.camera = cam_o
    cam_o.location = focus + Vector((h * 0.35, -h * 1.15, h * 0.08))
    cam_o.rotation_euler = (focus - cam_o.location).to_track_quat('-Z', 'Y').to_euler()

    key_d = bpy.data.lights.new("Key", type='AREA')
    key_d.energy = 120
    key_d.color = (1.0, 0.92, 0.84)
    key_o = bpy.data.objects.new("Key", key_d)
    bpy.context.scene.collection.objects.link(key_o)
    key_o.location = focus + Vector((h * 1.1, -h * 1.2, h * 0.8))
    key_o.rotation_euler = (focus - key_o.location).to_track_quat('-Z', 'Y').to_euler()

    rim_d = bpy.data.lights.new("Rim", type='AREA')
    rim_d.energy = 150
    rim_d.color = rim_col
    rim_o = bpy.data.objects.new("Rim", rim_d)
    bpy.context.scene.collection.objects.link(rim_o)
    rim_o.location = focus + Vector((-h * 1.1, h * 0.9, h * 0.6))
    rim_o.rotation_euler = (focus - rim_o.location).to_track_quat('-Z', 'Y').to_euler()

    w = bpy.data.worlds.new("W")
    bpy.context.scene.world = w
    w.use_nodes = True
    bg = w.node_tree.nodes.get("Background")
    if bg:
        bg.inputs[0].default_value = bg_col
        bg.inputs[1].default_value = 0.8

    sc = bpy.context.scene
    sc.render.engine = 'BLENDER_EEVEE'
    sc.render.resolution_x = 512
    sc.render.resolution_y = 512
    sc.render.filepath = os.path.join(OUT_PORTRAITS, out_name)
    bpy.ops.render.render(write_still=True)
    print(f"[PORTRAIT_OK] {out_name}")
