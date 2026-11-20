import bpy
import math
import os
from mathutils import Vector

OUT_DIR = r"d:\Planet Discover\Game\Assets\Resources\Textures\HUD"
BUNDLE_DIR = r"d:\Planet Discover\BlenderSource\Assets\comborpg\Ultimate RPG Items Bundle-zip"
os.makedirs(OUT_DIR, exist_ok=True)


def reset_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.render.engine = 'BLENDER_EEVEE'
    scene.eevee.taa_render_samples = 24
    scene.eevee.use_bloom = True
    scene.eevee.bloom_threshold = 0.9
    scene.eevee.bloom_intensity = 0.15
    scene.render.film_transparent = True
    scene.render.resolution_x = 128
    scene.render.resolution_y = 128
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = 'PNG'
    scene.render.image_settings.color_mode = 'RGBA'

    # Camera
    cam_data = bpy.data.cameras.new("Cam")
    cam_data.type = 'ORTHO'
    cam_obj = bpy.data.objects.new("Cam", cam_data)
    scene.collection.objects.link(cam_obj)
    scene.camera = cam_obj

    # Studio 3-point lighting
    def add_light(name, energy, loc, color=(1.0, 1.0, 1.0)):
        ld = bpy.data.lights.new(name, type='AREA')
        ld.energy = energy
        ld.color = color
        ld.size = 3.0
        lo = bpy.data.objects.new(name, ld)
        scene.collection.objects.link(lo)
        lo.location = loc
        direction = Vector((0, 0, 0)) - lo.location
        lo.rotation_euler = direction.to_track_quat('-Z', 'Y').to_euler()

    add_light("Key", 260, Vector((2.5, -3.0, 3.2)), (1.0, 0.97, 0.92))
    add_light("Fill", 110, Vector((-3.0, -2.2, 1.8)), (0.75, 0.88, 1.0))
    add_light("Rim", 180, Vector((0.0, 3.2, 2.5)), (0.6, 0.9, 1.0))
    return scene, cam_obj


def make_material(name, base_color, metallic=0.2, roughness=0.25, emission_color=None, emission_strength=0.0):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    bsdf.inputs["Base Color"].default_value = (*base_color, 1.0)
    bsdf.inputs["Metallic"].default_value = metallic
    bsdf.inputs["Roughness"].default_value = roughness
    if emission_color and emission_strength > 0:
        bsdf.inputs["Emission"].default_value = (*emission_color, 1.0)
        bsdf.inputs["Emission Strength"].default_value = emission_strength
    return mat


def frame_objects(cam_obj, objs, yaw_deg=32, pitch_deg=22, margin=1.22):
    min_v = Vector((1e9, 1e9, 1e9))
    max_v = Vector((-1e9, -1e9, -1e9))
    for obj in objs:
        if obj.type != 'MESH':
            continue
        for corner in obj.bound_box:
            wc = obj.matrix_world @ Vector(corner)
            min_v.x = min(min_v.x, wc.x)
            min_v.y = min(min_v.y, wc.y)
            min_v.z = min(min_v.z, wc.z)
            max_v.x = max(max_v.x, wc.x)
            max_v.y = max(max_v.y, wc.y)
            max_v.z = max(max_v.z, wc.z)
    center = (min_v + max_v) * 0.5
    size = max_v - min_v
    radius = max(size.x, size.y, size.z, 0.01) * 0.5

    yaw = math.radians(yaw_deg)
    pitch = math.radians(pitch_deg)
    dist = radius * 4.5
    cam_pos = center + Vector((
        dist * math.cos(pitch) * math.sin(yaw),
        -dist * math.cos(pitch) * math.cos(yaw),
        dist * math.sin(pitch),
    ))
    cam_obj.location = cam_pos
    direction = center - cam_pos
    cam_obj.rotation_euler = direction.to_track_quat('-Z', 'Y').to_euler()
    cam_obj.data.ortho_scale = radius * 2.0 * margin


def render_fbx_icon(fbx_rel_path, out_name, base_color, metallic, roughness, emission_color=None, emission_strength=0.0, yaw=32, pitch=24):
    scene, cam_obj = reset_scene()
    fbx_path = os.path.join(BUNDLE_DIR, fbx_rel_path)
    bpy.ops.import_scene.fbx(filepath=fbx_path)
    meshes = [o for o in bpy.context.scene.objects if o.type == 'MESH']
    mat = make_material(out_name + "_mat", base_color, metallic, roughness, emission_color, emission_strength)
    for m in meshes:
        m.data.materials.clear()
        m.data.materials.append(mat)
    frame_objects(cam_obj, meshes, yaw_deg=yaw, pitch_deg=pitch, margin=1.24)
    scene.render.filepath = os.path.join(OUT_DIR, out_name)
    bpy.ops.render.render(write_still=True)


def render_heart_icon(out_name):
    scene, cam_obj = reset_scene()
    # Build stylized 3D ruby heart from 2 spheres + inverted cone merged cleanly
    objs = []
    bpy.ops.mesh.primitive_uv_sphere_add(segments=32, ring_count=16, radius=0.58, location=(-0.44, 0, 0.35))
    objs.append(bpy.context.active_object)
    bpy.ops.mesh.primitive_uv_sphere_add(segments=32, ring_count=16, radius=0.58, location=(0.44, 0, 0.35))
    objs.append(bpy.context.active_object)
    bpy.ops.mesh.primitive_cone_add(vertices=32, radius1=0.92, radius2=0.04, depth=1.35, location=(0, 0, -0.32), rotation=(math.pi, 0, 0))
    c = bpy.context.active_object
    c.scale = (1.04, 0.62, 1.0)
    objs.append(c)

    mat = make_material("HeartRuby", (0.94, 0.14, 0.24), metallic=0.18, roughness=0.14, emission_color=(1.0, 0.18, 0.28), emission_strength=0.65)
    for o in objs:
        o.data.materials.append(mat)
    frame_objects(cam_obj, objs, yaw_deg=14, pitch_deg=10, margin=1.18)
    scene.render.filepath = os.path.join(OUT_DIR, out_name)
    bpy.ops.render.render(write_still=True)


def render_mana_icon(out_name):
    scene, cam_obj = reset_scene()
    # Exclusive arcane mana crystal (octahedron diamond + floating halo ring)
    objs = []
    bpy.ops.mesh.primitive_cone_add(vertices=6, radius1=0.58, radius2=0.0, depth=1.05, location=(0, 0, 0.525))
    objs.append(bpy.context.active_object)
    bpy.ops.mesh.primitive_cone_add(vertices=6, radius1=0.58, radius2=0.0, depth=0.95, location=(0, 0, -0.475), rotation=(math.pi, 0, 0))
    objs.append(bpy.context.active_object)
    bpy.ops.mesh.primitive_torus_add(major_radius=0.82, minor_radius=0.06, location=(0, 0, 0.0), rotation=(math.radians(68), math.radians(22), 0))
    ring = bpy.context.active_object
    objs.append(ring)

    crystal_mat = make_material("ManaCrystal", (0.12, 0.68, 1.0), metallic=0.25, roughness=0.10, emission_color=(0.18, 0.80, 1.0), emission_strength=1.15)
    ring_mat = make_material("ManaRing", (0.85, 0.95, 1.0), metallic=0.85, roughness=0.15, emission_color=(0.35, 0.85, 1.0), emission_strength=0.6)
    objs[0].data.materials.append(crystal_mat)
    objs[1].data.materials.append(crystal_mat)
    ring.data.materials.append(ring_mat)

    frame_objects(cam_obj, objs, yaw_deg=20, pitch_deg=14, margin=1.20)
    scene.render.filepath = os.path.join(OUT_DIR, out_name)
    bpy.ops.render.render(write_still=True)


if __name__ == "__main__":
    render_heart_icon("icon_vital_hp.png")
    render_mana_icon("icon_vital_mp.png")
    render_fbx_icon(r"Gold Ingots\Gold_Ingots.fbx", "icon_res_metals.png", (0.62, 0.82, 0.96), 0.92, 0.18, (0.20, 0.55, 0.90), 0.15, yaw=34, pitch=26)
    render_fbx_icon(r"Potion Bottle\Potion1_Empty.fbx", "icon_res_organic.png", (0.18, 0.88, 0.48), 0.15, 0.14, (0.15, 0.95, 0.45), 0.55, yaw=24, pitch=18)
    render_fbx_icon(r"Mineral\Mineral.fbx", "icon_res_minerals.png", (0.76, 0.40, 0.98), 0.25, 0.14, (0.72, 0.35, 1.0), 0.65, yaw=28, pitch=20)
    render_fbx_icon(r"Coin\Coin.fbx", "icon_res_gold.png", (1.0, 0.80, 0.22), 0.95, 0.16, (0.95, 0.72, 0.15), 0.20, yaw=22, pitch=16)
    print("HUD RPG Icons rendered successfully!")
