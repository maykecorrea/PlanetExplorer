import os
import math
import bpy
from mathutils import Vector

# Canonical non-_shaded PBR GLB sources for all 7 Destiny Crystals
CRYSTALS = [
    (
        1,
        "cristal_destino_01",
        "crystal_01_materia",
        r"D:\Planet Discover\BlenderSource\CENARIO\PRIMEIRA FAZE\BOSS\cristal_destino_01.glb",
        (1.00, 0.72, 0.24),
    ),
    (
        2,
        "cristal_destino_02",
        "crystal_02_chama_solar",
        r"D:\Planet Discover\BlenderSource\crystais do destino\cristal_destino_02.glb",
        (1.00, 0.34, 0.12),
    ),
    (
        3,
        "cristal_destino_03",
        "crystal_03_cinetico",
        r"D:\Planet Discover\BlenderSource\CENARIO\PRIMEIRA FAZE\BOSS\cristal_destino_03.glb",
        (0.18, 0.90, 0.96),
    ),
    (
        4,
        "cristal_destino_04",
        "crystal_04_passado",
        r"D:\Planet Discover\BlenderSource\CENARIO\PRIMEIRA FAZE\BOSS\cristal_destino_04.glb",
        (0.76, 0.94, 1.00),
    ),
    (
        5,
        "cristal_destino_05",
        "crystal_05_futuro",
        r"D:\Planet Discover\BlenderSource\CENARIO\PRIMEIRA FAZE\BOSS\cristal_destino_05.glb",
        (0.68, 0.30, 1.00),
    ),
    (
        6,
        "cristal_destino_06",
        "crystal_06_vida",
        r"D:\Planet Discover\BlenderSource\CENARIO\PRIMEIRA FAZE\BOSS\cristal_destino_06.glb",
        (0.20, 0.95, 0.48),
    ),
    (
        7,
        "cristal_destino_07",
        "crystal_07_polaridade",
        r"D:\Planet Discover\BlenderSource\CENARIO\PRIMEIRA FAZE\BOSS\cristal_destino_07.glb",
        (0.96, 0.72, 0.28),
    ),
]

OUT_FBX_DIR = r"D:\Planet Discover\Game\Assets\Resources\Models\Crystals"
OUT_TEX_DIR = r"D:\Planet Discover\Game\Assets\Resources\Textures\Crystals"
OUT_ICON_DIR = r"D:\Planet Discover\Game\Assets\Resources\Textures\UI\Items"
RENDER_DIR = r"D:\Planet Discover\BlenderSource\Renders\Crystals"

os.makedirs(OUT_FBX_DIR, exist_ok=True)
os.makedirs(OUT_TEX_DIR, exist_ok=True)
os.makedirs(OUT_ICON_DIR, exist_ok=True)
os.makedirs(RENDER_DIR, exist_ok=True)

TARGET_HEIGHT_M = 1.40
MAX_TRIS = 9500


def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def count_tris(obj):
    mesh = obj.data
    mesh.calc_loop_triangles()
    return len(mesh.loop_triangles)


def save_image_as_png(img, dst_path):
    try:
        img.filepath_raw = dst_path
        img.file_format = "PNG"
        img.save()
        return True
    except Exception as ex:
        try:
            copy_img = img.copy()
            copy_img.filepath_raw = dst_path
            copy_img.file_format = "PNG"
            copy_img.save()
            bpy.data.images.remove(copy_img)
            return True
        except Exception as ex2:
            print(f"[WARN] Could not save image {img.name} -> {dst_path}: {ex} / {ex2}")
            return False


def extract_pbr_textures(obj, fbx_name):
    extracted = {}
    for mat in obj.data.materials:
        if mat is None or not mat.use_nodes:
            continue
        for node in mat.node_tree.nodes:
            if node.type != "TEX_IMAGE" or node.image is None:
                continue
            img = node.image
            role = None
            for out in node.outputs:
                for link in out.links:
                    tn = link.to_node.type
                    sn = link.to_socket.name.lower()
                    if tn == "NORMAL_MAP" or "normal" in sn:
                        role = "normal"
                    elif "emission" in sn:
                        role = "emissive"
                    elif "base color" in sn or sn == "color":
                        role = "albedo"
                    elif "roughness" in sn or "metallic" in sn or tn == "SEPRGB" or tn == "SEPARATE_COLOR":
                        role = "orm"
                    if role:
                        break
                if role:
                    break
            if role and role not in extracted:
                dst = os.path.join(OUT_TEX_DIR, f"{fbx_name}_{role}.png")
                if save_image_as_png(img, dst):
                    extracted[role] = (dst, img.size[0], img.size[1])

    # Fallback: if no albedo link was found, save the first packed image as albedo
    if "albedo" not in extracted and len(bpy.data.images) > 0:
        for img in bpy.data.images:
            if img.size[0] > 0 and img.size[1] > 0:
                dst = os.path.join(OUT_TEX_DIR, f"{fbx_name}_albedo.png")
                if save_image_as_png(img, dst):
                    extracted["albedo"] = (dst, img.size[0], img.size[1])
                break
    return extracted


def setup_render_studio(obj, accent_rgb):
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_EEVEE"
    scene.eevee.taa_render_samples = 24
    scene.eevee.use_bloom = True
    scene.eevee.bloom_threshold = 0.85
    scene.eevee.bloom_intensity = 0.14
    scene.render.film_transparent = True
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_mode = "RGBA"
    scene.render.resolution_x = 512
    scene.render.resolution_y = 512
    scene.render.resolution_percentage = 100
    scene.view_settings.view_transform = "Filmic"
    scene.view_settings.look = "Medium High Contrast"
    scene.view_settings.exposure = 0.25

    # Subtle ambient world so dark crystal facets stay legible
    world = bpy.data.worlds.new("CrystalStudioWorld")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs[0].default_value = (0.06, 0.08, 0.12, 1.0)
        bg.inputs[1].default_value = 0.85

    # Compute object bounds for exact framing
    verts = [obj.matrix_world @ v.co for v in obj.data.vertices]
    min_x = min(v.x for v in verts)
    max_x = max(v.x for v in verts)
    min_y = min(v.y for v in verts)
    max_y = max(v.y for v in verts)
    min_z = min(v.z for v in verts)
    max_z = max(v.z for v in verts)
    center = Vector(((min_x + max_x) * 0.5, (min_y + max_y) * 0.5, (min_z + max_z) * 0.5))
    extent = max(max_x - min_x, max_y - min_y, max_z - min_z, 0.5)

    # Camera slightly elevated 3/4 hero angle
    cam_data = bpy.data.cameras.new("CrystalCam")
    cam_data.lens = 52.0
    cam_obj = bpy.data.objects.new("CrystalCam", cam_data)
    scene.collection.objects.link(cam_obj)
    dist = extent * 1.95
    cam_obj.location = center + Vector((0.0, -dist, extent * 0.12))
    direction = (center - cam_obj.location).normalized()
    cam_obj.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()
    scene.camera = cam_obj

    # 3-point hero crystal lighting (warm key + cool fill + elemental rim)
    def add_area_light(name, loc, energy, color, size):
        ld = bpy.data.lights.new(name, type="AREA")
        ld.energy = energy
        ld.color = color
        ld.size = size
        lo = bpy.data.objects.new(name, ld)
        scene.collection.objects.link(lo)
        lo.location = loc
        lo.rotation_euler = (center - loc).normalized().to_track_quat("-Z", "Y").to_euler()

    add_area_light("KeyLight", center + Vector((1.9, -2.1, 1.7)), 140.0, (1.0, 0.96, 0.90), 2.2)
    add_area_light("FillLight", center + Vector((-2.1, -1.5, 0.9)), 65.0, (0.72, 0.86, 1.0), 2.6)
    add_area_light("RimLight", center + Vector((0.0, 2.3, 1.4)), 150.0, accent_rgb, 2.0)
    add_area_light("UnderGlow", center + Vector((0.0, -0.6, -1.6)), 40.0, accent_rgb, 1.6)


def process_crystal(idx, fbx_name, icon_name, src_glb, accent_rgb):
    if not os.path.exists(src_glb):
        print(f"[ERROR] Missing GLB: {src_glb}")
        return False

    clear_scene()
    bpy.ops.import_scene.gltf(filepath=src_glb)

    mesh_objs = [o for o in bpy.context.scene.objects if o.type == "MESH"]
    if not mesh_objs:
        print(f"[ERROR] No meshes in {src_glb}")
        return False

    bpy.ops.object.select_all(action="DESELECT")
    for o in mesh_objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = mesh_objs[0]
    bpy.ops.object.parent_clear(type="CLEAR_KEEP_TRANSFORM")
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

    for o in list(bpy.context.scene.objects):
        if o.type != "MESH":
            bpy.data.objects.remove(o, do_unlink=True)

    mesh_objs = [o for o in bpy.context.scene.objects if o.type == "MESH"]
    if len(mesh_objs) > 1:
        bpy.ops.object.select_all(action="DESELECT")
        for o in mesh_objs:
            o.select_set(True)
        bpy.context.view_layer.objects.active = mesh_objs[0]
        bpy.ops.object.join()

    obj = [o for o in bpy.context.scene.objects if o.type == "MESH"][0]
    obj.name = fbx_name

    # Ensure wider horizontal face points toward front camera (-Y/+Y) instead of edge-on
    # Specifically cristal_destino_03 (lyre) is narrow along X (0.20) and wider along Y (0.46)
    if fbx_name == "cristal_destino_03":
        obj.rotation_mode = "XYZ"
        obj.rotation_euler = (0.0, 0.0, math.radians(90.0))
        bpy.context.view_layer.update()
        bpy.context.view_layer.objects.active = obj
        bpy.ops.object.select_all(action="DESELECT")
        obj.select_set(True)
        bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

    # Compute raw bounds
    verts = [obj.matrix_world @ v.co for v in obj.data.vertices]
    min_x = min(v.x for v in verts)
    max_x = max(v.x for v in verts)
    min_y = min(v.y for v in verts)
    max_y = max(v.y for v in verts)
    min_z = min(v.z for v in verts)
    max_z = max(v.z for v in verts)

    raw_h = max(0.001, max_z - min_z)
    scale_factor = TARGET_HEIGHT_M / raw_h

    # Center X/Y, ground Z=0, normalize height to 1.40m
    cx = (min_x + max_x) * 0.5
    cy = (min_y + max_y) * 0.5
    obj.location = Vector((-cx, -cy, -min_z))
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

    obj.scale = (scale_factor, scale_factor, scale_factor)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

    # Decimate gracefully only if above MAX_TRIS to preserve crisp crystal facets
    tris_before = count_tris(obj)
    if tris_before > MAX_TRIS:
        ratio = max(0.08, min(1.0, float(MAX_TRIS) / float(tris_before)))
        mod = obj.modifiers.new(name="CrystalOptDecimate", type="DECIMATE")
        mod.decimate_type = "COLLAPSE"
        mod.ratio = ratio
        mod.use_collapse_triangulate = True
        bpy.ops.object.modifier_apply(modifier=mod.name)
    tris_after = count_tris(obj)

    # Extract PBR textures cleanly
    extracted = extract_pbr_textures(obj, fbx_name)

    # Pack images into FBX
    bpy.ops.file.pack_all()

    out_fbx = os.path.join(OUT_FBX_DIR, f"{fbx_name}.fbx")
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.export_scene.fbx(
        filepath=out_fbx,
        use_selection=True,
        bake_space_transform=True,
        apply_scale_options="FBX_SCALE_ALL",
        mesh_smooth_type="FACE",
        add_leaf_bones=False,
        path_mode="COPY",
        embed_textures=True,
    )

    # Render clean 512x512 RGBA transparent showcase render
    setup_render_studio(obj, accent_rgb)
    render_path = os.path.join(RENDER_DIR, f"{fbx_name}_render.png")
    bpy.context.scene.render.filepath = render_path
    bpy.ops.render.render(write_still=True)

    verts2 = [obj.matrix_world @ v.co for v in obj.data.vertices]
    dims = (
        max(v.x for v in verts2) - min(v.x for v in verts2),
        max(v.y for v in verts2) - min(v.y for v in verts2),
        max(v.z for v in verts2) - min(v.z for v in verts2),
    )
    tex_summary = ", ".join(f"{k}:{v[1]}x{v[2]}" for k, v in extracted.items())
    print(
        f"[CRYSTAL {idx}/7 OK] {fbx_name}.fbx | tris: {tris_before}->{tris_after} | "
        f"dims: {dims[0]:.2f}x{dims[1]:.2f}x{dims[2]:.2f}m | tex: [{tex_summary}]"
    )
    return True


def main():
    ok = 0
    for idx, fbx_name, icon_name, src_glb, accent_rgb in CRYSTALS:
        if process_crystal(idx, fbx_name, icon_name, src_glb, accent_rgb):
            ok += 1
    print(f"=== ALL DESTINY CRYSTALS DONE: {ok}/7 EXPORTED & RENDERED ===")


if __name__ == "__main__":
    main()
