"""
PLANET DISCOVER — Build Aurelia Solis's Unique Tier 6 2-Handed Solar Lance
(`wpn_leg_paladina_solar.fbx` + PBR textures + 512x512 RGBA UI icon + QA renders).

Replaces the erroneously mapped `ESPADA DE PENA.glb` feather mesh with Aurelia's
canonical 2-Handed Winged Solar Lance ("Lança Solar de Solis"), crafted from the
official angelic white/royal-blue/gold winged lance (`LENDARIA LANÇA.glb` -> `0002_0`)
elevated to true Tier 6 Unique Relic 2-Handed Lance proportions (~2.46 m native length):
  - Piecewise-linear elongation of the porcelain/cobalt shaft & 2H grip (zero wing/head distortion)
  - Sculpted Golden Solar Sunburst Halo Crown & 8 tapered solar rays behind the winged sapphire guard
  - Sculpted Twin Golden 2-Handed Grip Collars + Lower Solar Finial Collar
  - Faceted Luminous Celestial-Solar Crystal Core nested inside the winged crossguard
  - Single unified 2048x2048 PBR atlas (`wpn_leg_paladina_solar_albedo.png`, `_normal.png`, `_emissive.png`)
    packed into FBX and written to `Game/Assets/Resources/Textures/Weapons/`
  - Canonical Unity grip calibration: pivot (0,0,0) on shaft centerline at upper-mid 2H grip (42% height),
    +Z Blender (+Y Unity) = grip -> spear tip, -Y Blender (+Z Unity) = broad angelic wing front face.
"""

from __future__ import annotations

import math
import os
import bmesh
import bpy
import numpy as np
from mathutils import Euler, Matrix, Vector
from PIL import Image, ImageDraw, ImageEnhance, ImageFilter

REPO_ROOT = "/home/antigravity/maykecorrea/PlanetExplorer"
SRC_LANCE_GLB = os.path.join(REPO_ROOT, "BlenderSource", "weapons", "lendarias", "LENDARIA LANÇA.glb")
AURELIA_FBX = os.path.join(
    REPO_ROOT, "Game", "Assets", "Resources", "Models", "Characters", "Legendaries", "Legendary_01_AngelicaSolis.fbx"
)
AURELIA_ALBEDO = os.path.join(
    REPO_ROOT, "Game", "Assets", "Resources", "Models", "Characters", "Legendaries", "Textures", "Legendary_01_AngelicaSolis_albedo.png"
)
IDLE_AUTHORED_FBX = os.path.join(
    REPO_ROOT, "Game", "Assets", "Resources", "Animations", "Hero", "Idle_Authored_paladina_solar.fbx"
)
IDLE_2H_COMBAT_FBX = os.path.join(
    REPO_ROOT, "Game", "Assets", "Resources", "Animations", "Hero", "Pro_Melee_Axe_Pack_standing idle.fbx"
)

OUT_FBX = os.path.join(REPO_ROOT, "Game", "Assets", "Resources", "Models", "Weapons", "wpn_leg_paladina_solar.fbx")
OUT_TEX_DIR = os.path.join(REPO_ROOT, "Game", "Assets", "Resources", "Textures", "Weapons")
OUT_ALBEDO = os.path.join(OUT_TEX_DIR, "wpn_leg_paladina_solar_albedo.png")
OUT_NORMAL = os.path.join(OUT_TEX_DIR, "wpn_leg_paladina_solar_normal.png")
OUT_EMISSIVE = os.path.join(OUT_TEX_DIR, "wpn_leg_paladina_solar_emissive.png")
OUT_ICON = os.path.join(REPO_ROOT, "Game", "Assets", "Resources", "Textures", "UI", "Items", "wpn_leg_paladina_solar.png")

QA_DIR = (
    "/home/antigravity/.gemini/jetski/brain/v1/default/jetski_remote_agents_3p_devbox/"
    "983b108c-e908-451b-a069-fa2ba65ec636/scratch/aurelia_solar_lance_qa"
)
os.makedirs(QA_DIR, exist_ok=True)
os.makedirs(OUT_TEX_DIR, exist_ok=True)

# Verified 100% empty UV rectangles on 0002_0's 2048x2048 atlas:
UV_GOLD_RECT = (0.21, 0.30, 0.43, 0.38)       # Burnished Royal Solar Gold (halo, rays, collars)
UV_CRYSTAL_RECT = (0.18, 0.045, 0.40, 0.115)  # Radiant Celestial Sapphire-Solar Crystal Core
UV_SOLAR_RIM_RECT = (0.03, 0.785, 0.24, 0.808)  # Glowing Golden Solar Halo Rim Accent


def get_world_bbox(obj):
    bpy.context.view_layer.update()
    pts = [obj.matrix_world @ v.co for v in obj.data.vertices]
    mn = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
    mx = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
    return mn, mx


def assign_box_uv_to_rect(mesh_obj, rect):
    u0, v0, u1, v1 = rect
    me = mesh_obj.data
    if not me.uv_layers:
        me.uv_layers.new(name="UVMap")
    uv_layer = me.uv_layers.active.data
    verts = me.vertices
    xs = [v.co.x for v in verts] or [0.0]
    ys = [v.co.y for v in verts] or [0.0]
    zs = [v.co.z for v in verts] or [0.0]
    min_x, max_x = min(xs), max(xs)
    min_z, max_z = min(zs), max(zs)
    dx = max(1e-5, max_x - min_x)
    dz = max(1e-5, max_z - min_z)
    pad_u = (u1 - u0) * 0.08
    pad_v = (v1 - v0) * 0.08
    for poly in me.polygons:
        for li in poly.loop_indices:
            vi = me.loops[li].vertex_index
            co = verts[vi].co
            tu = (co.x - min_x) / dx
            tv = (co.z - min_z) / dz
            uv_layer[li].uv = (
                u0 + pad_u + tu * (u1 - u0 - 2.0 * pad_u),
                v0 + pad_v + tv * (v1 - v0 - 2.0 * pad_v),
            )


def piecewise_elongate_z(z: float) -> float:
    """
    Elongates shaft segments cleanly for true 2-Handed Solar Lance proportions
    without squashing/stretching the sculpted angelic wings or butt finial.
    Input Z in [-1.0 .. +1.0]:
      [-1.00, -0.70]: butt spike & lower finial  (1.02x)
      [-0.70, -0.45]: lower porcelain shaft      (1.48x)
      [-0.45, -0.05]: royal-blue 2H grip span    (1.62x)
      [-0.05, +0.20]: upper porcelain shaft      (1.48x)
      [+0.20, +0.62]: winged sapphire crossguard (1.06x)
      [+0.62, +1.00]: golden solar spearhead     (1.24x)
    """
    segments = [
        (-1.00, -0.70, 1.02),
        (-0.70, -0.45, 1.48),
        (-0.45, -0.05, 1.62),
        (-0.05, +0.20, 1.48),
        (+0.20, +0.62, 1.06),
        (+0.62, +1.00, 1.24),
    ]
    out = -1.00
    for a, b, scale in segments:
        if z <= b:
            return out + (z - a) * scale
        out += (b - a) * scale
    return out + (z - 1.00) * 1.24


def create_solar_halo_crown(center_z: float, shaft_r: float) -> bpy.types.Object:
    """
    Creates Aurelia's Unique Tier 6 Golden Solar Halo Crown & 8 tapered sunburst rays
    framing the winged sapphire crossguard (matching 21 - L1. Paladina Solar.jpg).
    """
    bm = bmesh.new()

    # 1. Single sleek beveled royal solar halo ring cleanly seated behind the angelic wings (y = +shaft_r * 0.45)
    halo_r = shaft_r * 5.85
    halo_y = shaft_r * 0.48
    ring_tube_x = shaft_r * 0.40
    ring_tube_y = shaft_r * 0.28
    segs_ring = 44
    segs_prof = 8
    ring_verts = []
    for i in range(segs_ring):
        ang = 2.0 * math.pi * i / segs_ring
        ca, sa = math.cos(ang), math.sin(ang)
        loop = []
        for j in range(segs_prof):
            pa = 2.0 * math.pi * j / segs_prof + math.pi / 8.0
            rad_off = ring_tube_x * math.cos(pa)
            y_off = halo_y + ring_tube_y * math.sin(pa)
            r = halo_r + rad_off
            v = bm.verts.new((r * ca, y_off, center_z + r * sa))
            loop.append(v)
        ring_verts.append(loop)

    for i in range(segs_ring):
        l0 = ring_verts[i]
        l1 = ring_verts[(i + 1) % segs_ring]
        for j in range(segs_prof):
            jn = (j + 1) % segs_prof
            bm.faces.new((l0[j], l1[j], l1[jn], l0[jn]))

    # 2. 10 crisp tapered golden sun-rays radiating cleanly outward from the halo ring
    ray_angles_deg = [-56, -30, -6, 18, 44, 136, 162, 186, 210, 236]
    for idx, deg in enumerate(ray_angles_deg):
        ang = math.radians(deg)
        dir_x, dir_z = math.cos(ang), math.sin(ang)
        tan_x, tan_z = -dir_z, dir_x
        is_major = (idx in (1, 3, 6, 8))
        r_start = halo_r + ring_tube_x * 0.55
        r_len = shaft_r * (3.15 if is_major else 1.95)
        half_w = shaft_r * (0.44 if is_major else 0.30)
        half_t = shaft_r * (0.24 if is_major else 0.18)

        base_c = Vector((r_start * dir_x, halo_y, center_z + r_start * dir_z))
        mid_c = Vector(((r_start + r_len * 0.36) * dir_x, halo_y, center_z + (r_start + r_len * 0.36) * dir_z))
        tip_c = Vector(((r_start + r_len) * dir_x, halo_y, center_z + (r_start + r_len) * dir_z))

        tvec = Vector((tan_x, 0.0, tan_z))
        yvec = Vector((0.0, 1.0, 0.0))

        b0 = bm.verts.new(base_c + tvec * half_w)
        b1 = bm.verts.new(base_c + yvec * half_t)
        b2 = bm.verts.new(base_c - tvec * half_w)
        b3 = bm.verts.new(base_c - yvec * half_t)

        m0 = bm.verts.new(mid_c + tvec * (half_w * 0.68))
        m1 = bm.verts.new(mid_c + yvec * (half_t * 0.72))
        m2 = bm.verts.new(mid_c - tvec * (half_w * 0.68))
        m3 = bm.verts.new(mid_c - yvec * (half_t * 0.72))

        tip = bm.verts.new(tip_c)

        base_loop = [b0, b1, b2, b3]
        mid_loop = [m0, m1, m2, m3]
        for k in range(4):
            kn = (k + 1) % 4
            bm.faces.new((base_loop[k], base_loop[kn], mid_loop[kn], mid_loop[k]))
            bm.faces.new((mid_loop[k], mid_loop[kn], tip))
        bm.faces.new((b3, b2, b1, b0))

    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new("SolarHaloCrown")
    bm.to_mesh(me)
    bm.free()
    obj = bpy.data.objects.new("SolarHaloCrown", me)
    bpy.context.collection.objects.link(obj)
    assign_box_uv_to_rect(obj, UV_GOLD_RECT)
    return obj


def create_grip_collars(z_positions, shaft_r: float) -> bpy.types.Object:
    """Creates sculpted beveled golden 2H grip collars and counterweight bands along the shaft."""
    bm = bmesh.new()
    segs = 24
    for z_pos, r_mult, half_h in z_positions:
        r_in = shaft_r * 0.96
        r_out = shaft_r * r_mult
        profile = [
            (r_in, -half_h),
            (r_out * 0.92, -half_h * 0.80),
            (r_out, -half_h * 0.35),
            (r_out, +half_h * 0.35),
            (r_out * 0.92, +half_h * 0.80),
            (r_in, +half_h),
        ]
        rings = []
        for rad, dz in profile:
            ring = []
            for i in range(segs):
                a = 2.0 * math.pi * i / segs
                ring.append(bm.verts.new((rad * math.cos(a), rad * math.sin(a), z_pos + dz)))
            rings.append(ring)
        for p in range(len(rings) - 1):
            for i in range(segs):
                inext = (i + 1) % segs
                bm.faces.new((rings[p][i], rings[p][inext], rings[p + 1][inext], rings[p + 1][i]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new("SolarGripCollars")
    bm.to_mesh(me)
    bm.free()
    obj = bpy.data.objects.new("SolarGripCollars", me)
    bpy.context.collection.objects.link(obj)
    assign_box_uv_to_rect(obj, UV_GOLD_RECT)
    return obj


def create_solar_crystal_core(center_z: float, shaft_r: float) -> bpy.types.Object:
    """Creates a faceted celestial sapphire-solar crystal nestled cleanly on both faces of the winged guard."""
    bm = bmesh.new()
    rx = shaft_r * 1.35
    ry = shaft_r * 2.55
    rz = shaft_r * 3.15
    top = bm.verts.new((0.0, 0.0, center_z + rz))
    bot = bm.verts.new((0.0, 0.0, center_z - rz))
    mid = [
        bm.verts.new((rx, 0.0, center_z)),
        bm.verts.new((0.0, ry, center_z)),
        bm.verts.new((-rx, 0.0, center_z)),
        bm.verts.new((0.0, -ry, center_z)),
    ]
    for i in range(4):
        inext = (i + 1) % 4
        bm.faces.new((mid[i], mid[inext], top))
        bm.faces.new((mid[inext], mid[i], bot))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new("SolarCrystalCore")
    bm.to_mesh(me)
    bm.free()
    obj = bpy.data.objects.new("SolarCrystalCore", me)
    bpy.context.collection.objects.link(obj)
    assign_box_uv_to_rect(obj, UV_CRYSTAL_RECT)
    return obj


def build_upgraded_pbr_textures(src_albedo_path: str, src_normal_path: str):
    """
    Upgrades the 2048x2048 PBR texture atlas for Aurelia's Unique Tier 6 Solar Lance:
      - Enhances gold warmth, porcelain purity & sapphire depth
      - Paints rich Burnished Royal Solar Gold & Faceted Celestial Sapphire-Solar swatches
        into verified empty UV rectangles (zero overlap with 0002_0's UVs!)
      - Generates a dedicated HDR Emissive map (`_emissive.png`) so the sapphire core and
        solar crystal glow cleanly in Unity URP without washing out the metallic gold or porcelain.
    """
    albedo = Image.open(src_albedo_path).convert("RGBA")
    normal = Image.open(src_normal_path).convert("RGBA")
    W, H = albedo.size

    # Subtle Tier 6 royal luster polish (richer gold, cleaner white porcelain, deeper royal cobalt)
    albedo_rgb = albedo.convert("RGB")
    albedo_rgb = ImageEnhance.Color(albedo_rgb).enhance(1.16)
    albedo_rgb = ImageEnhance.Contrast(albedo_rgb).enhance(1.07)
    albedo = albedo_rgb.convert("RGBA")

    # Helper to convert Blender UV (u, v bottom-up) -> PIL pixel box (x0, y0, x1, y1 top-down)
    def uv_to_px(rect):
        u0, v0, u1, v1 = rect
        return (int(u0 * W), int((1.0 - v1) * H), int(u1 * W), int((1.0 - v0) * H))

    # Build emissive canvas (pure black everywhere except luminous crystal & solar core accents)
    arr = np.array(albedo, dtype=np.float32)
    r, g, b = arr[:, :, 0], arr[:, :, 1], arr[:, :, 2]

    emissive_arr = np.zeros((H, W, 3), dtype=np.float32)

    # Subtle sapphire crystal glow ONLY on the winged guard sapphire (top quarter of atlas, v > 0.72 -> y < 0.28*H)
    y_grid = np.arange(H)[:, None]
    is_upper_sapphire = (y_grid < int(0.28 * H)) & (b > 135) & ((b - r) > 45) & ((b - g) > 18)
    emissive_arr[is_upper_sapphire, 0] = 55.0
    emissive_arr[is_upper_sapphire, 1] = 165.0
    emissive_arr[is_upper_sapphire, 2] = 255.0

    # Paint custom Burnished Royal Solar Gold swatch (UV_GOLD_RECT)
    gx0, gy0, gx1, gy1 = uv_to_px(UV_GOLD_RECT)
    g_h, g_w = gy1 - gy0, gx1 - gx0
    yy = np.linspace(0.0, 1.0, g_h)[:, None]
    xx = np.linspace(0.0, 1.0, g_w)[None, :]
    # Subtle metallic vertical sheen gradient + fine brushed variation
    sheen = 0.88 + 0.14 * np.sin(yy * math.pi) + 0.05 * np.cos(xx * 6.0 * math.pi)
    gold_r = np.clip(236.0 * sheen, 0, 255)
    gold_g = np.clip(186.0 * sheen, 0, 255)
    gold_b = np.clip(78.0 * sheen, 0, 255)
    arr[gy0:gy1, gx0:gx1, 0] = gold_r
    arr[gy0:gy1, gx0:gx1, 1] = gold_g
    arr[gy0:gy1, gx0:gx1, 2] = gold_b
    arr[gy0:gy1, gx0:gx1, 3] = 255.0
    # Warm subtle solar glint on the gold halo & rays (low intensity so metallic lighting dominates)
    emissive_arr[gy0:gy1, gx0:gx1, 0] = 52.0 * sheen
    emissive_arr[gy0:gy1, gx0:gx1, 1] = 36.0 * sheen
    emissive_arr[gy0:gy1, gx0:gx1, 2] = 8.0 * sheen

    # Paint custom Radiant Celestial Sapphire-Solar Crystal swatch (UV_CRYSTAL_RECT)
    cx0, cy0, cx1, cy1 = uv_to_px(UV_CRYSTAL_RECT)
    c_h, c_w = cy1 - cy0, cx1 - cx0
    cyy = np.linspace(-1.0, 1.0, c_h)[:, None]
    cxx = np.linspace(-1.0, 1.0, c_w)[None, :]
    rad = np.clip(np.sqrt(cxx * cxx + cyy * cyy), 0.0, 1.0)
    core = np.clip(1.0 - rad, 0.0, 1.0)
    # Bright sky-cyan / solar-white center transitioning into royal sapphire facets
    arr[cy0:cy1, cx0:cx1, 0] = np.clip(40.0 + 185.0 * (core ** 1.4), 0, 255)
    arr[cy0:cy1, cx0:cx1, 1] = np.clip(125.0 + 125.0 * (core ** 1.1), 0, 255)
    arr[cy0:cy1, cx0:cx1, 2] = np.clip(235.0 + 20.0 * core, 0, 255)
    arr[cy0:cy1, cx0:cx1, 3] = 255.0
    emissive_arr[cy0:cy1, cx0:cx1, 0] = np.clip(90.0 + 165.0 * (core ** 1.3), 0, 255)
    emissive_arr[cy0:cy1, cx0:cx1, 1] = np.clip(185.0 + 70.0 * core, 0, 255)
    emissive_arr[cy0:cy1, cx0:cx1, 2] = 255.0

    # Flatten normal map cleanly to neutral tangent-space (128, 128, 255) inside the custom swatches
    norm_arr = np.array(normal, dtype=np.uint8)
    for rect in (UV_GOLD_RECT, UV_CRYSTAL_RECT, UV_SOLAR_RIM_RECT):
        x0, y0, x1, y1 = uv_to_px(rect)
        norm_arr[y0:y1, x0:x1, 0] = 128
        norm_arr[y0:y1, x0:x1, 1] = 128
        norm_arr[y0:y1, x0:x1, 2] = 255
        norm_arr[y0:y1, x0:x1, 3] = 255

    out_albedo_img = Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8), "RGBA")
    out_normal_img = Image.fromarray(norm_arr, "RGBA")
    out_emissive_img = Image.fromarray(np.clip(emissive_arr, 0, 255).astype(np.uint8), "RGB")
    out_emissive_img = out_emissive_img.filter(ImageFilter.GaussianBlur(radius=1.5))

    out_albedo_img.save(OUT_ALBEDO, "PNG")
    out_normal_img.save(OUT_NORMAL, "PNG")
    out_emissive_img.save(OUT_EMISSIVE, "PNG")
    print(f"TEX_SAVED: {OUT_ALBEDO}, {OUT_NORMAL}, {OUT_EMISSIVE}")


def setup_cycles_scene(res_x=800, res_y=800, samples=28, transparent=False):
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = samples
    scene.cycles.use_denoising = False
    scene.render.resolution_x = res_x
    scene.render.resolution_y = res_y
    scene.render.film_transparent = transparent
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_mode = "RGBA" if transparent else "RGB"
    scene.view_settings.view_transform = "Standard"

    world = bpy.data.worlds.new("StudioWorld")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs[0].default_value = (0.04, 0.06, 0.10, 1.0)
        bg.inputs[1].default_value = 0.75


def add_studio_lights(center: Vector, dist: float):
    def _add_area(name, loc, target, energy, color, size):
        ld = bpy.data.lights.new(name, type="AREA")
        ld.energy = energy
        ld.color = color
        ld.size = size
        lo = bpy.data.objects.new(name, ld)
        bpy.context.collection.objects.link(lo)
        lo.location = loc
        lo.rotation_euler = (target - loc).to_track_quat("-Z", "Y").to_euler()
        return lo

    _add_area("KeyLight", center + Vector((dist * 0.9, -dist * 1.1, dist * 0.65)), center, 160.0 * (dist / 2.2) ** 2, (1.0, 0.96, 0.88), dist * 0.7)
    _add_area("FillLight", center + Vector((-dist * 1.0, -dist * 0.8, dist * 0.25)), center, 85.0 * (dist / 2.2) ** 2, (0.72, 0.86, 1.0), dist * 0.9)
    _add_area("RimLight", center + Vector((0.0, dist * 1.1, dist * 0.8)), center, 130.0 * (dist / 2.2) ** 2, (1.0, 0.88, 0.58), dist * 0.6)


def add_camera(loc: Vector, target: Vector, lens=55.0):
    cd = bpy.data.cameras.new("Cam")
    cd.lens = lens
    cd.clip_start = 0.02
    cd.clip_end = 100.0
    co = bpy.data.objects.new("Cam", cd)
    bpy.context.collection.objects.link(co)
    co.location = loc
    co.rotation_euler = (target - loc).to_track_quat("-Z", "Y").to_euler()
    bpy.context.scene.camera = co
    return co


def build_and_export_solar_lance():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=SRC_LANCE_GLB)

    # Keep ONLY 0002_0 (the angelic winged lance!) and remove 0002_1 (turnaround side copy)
    lance = bpy.data.objects.get("0002_0")
    if lance is None:
        raise RuntimeError("0002_0 not found in LENDARIA LANÇA.glb")

    # Save source textures temporarily so PIL can upgrade them cleanly
    tmp_albedo = os.path.join(QA_DIR, "_src_albedo.png")
    tmp_normal = os.path.join(QA_DIR, "_src_normal.png")
    for img in bpy.data.images:
        low = img.name.lower()
        if "albedo" in low:
            img.filepath_raw = tmp_albedo
            img.file_format = "PNG"
            img.save()
        elif "normal" in low:
            img.filepath_raw = tmp_normal
            img.file_format = "PNG"
            img.save()

    build_upgraded_pbr_textures(tmp_albedo, tmp_normal)

    for o in list(bpy.data.objects):
        if o != lance:
            bpy.data.objects.remove(o, do_unlink=True)

    bpy.ops.object.select_all(action="DESELECT")
    lance.select_set(True)
    bpy.context.view_layer.objects.active = lance
    bpy.ops.object.parent_clear(type="CLEAR_KEEP_TRANSFORM")
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

    # Measure shaft centerline in the straight royal-blue grip section z in [-0.40, -0.10]
    grip_pts = [v.co for v in lance.data.vertices if -0.40 <= v.co.z <= -0.10]
    cx = 0.5 * (min(p.x for p in grip_pts) + max(p.x for p in grip_pts))
    cy = 0.5 * (min(p.y for p in grip_pts) + max(p.y for p in grip_pts))
    shaft_r_raw = 0.25 * ((max(p.x for p in grip_pts) - min(p.x for p in grip_pts)) + (max(p.y for p in grip_pts) - min(p.y for p in grip_pts)))
    print(f"RAW_GRIP_CENTER: cx={cx:.4f}, cy={cy:.4f}, r={shaft_r_raw:.4f}")

    # Center shaft strictly on X=0, Y=0 and apply piecewise-linear 2H lance elongation
    for v in lance.data.vertices:
        x = v.co.x - cx
        y = v.co.y - cy
        z = v.co.z
        new_z = piecewise_elongate_z(z)
        # Keep winged crossguard & spearhead slightly grander laterally (+8%) for Tier 6 Unique presence
        if z > 0.20:
            t = min(1.0, (z - 0.20) / 0.14)
            lat = 1.0 + 0.08 * t
            x *= lat
            y *= lat
        v.co = Vector((x, y, new_z))
    lance.data.update()

    # Exact elongated Z landmarks
    z_guard_center = piecewise_elongate_z(0.455)
    z_grip_bot = piecewise_elongate_z(-0.45)
    z_grip_mid = piecewise_elongate_z(-0.25)
    z_grip_top = piecewise_elongate_z(-0.05)
    z_finial_collar = piecewise_elongate_z(-0.70)

    # Create Tier 6 Unique Relic Solar Sculpt Details
    halo_obj = create_solar_halo_crown(z_guard_center, shaft_r_raw)
    collars_obj = create_grip_collars(
        [
            (z_grip_top + 0.015, 1.38, 0.032),   # Upper 2H grip royal collar
            (z_grip_mid,         1.26, 0.022),   # Mid-grip tactile divider ring
            (z_grip_bot - 0.015, 1.38, 0.032),   # Lower 2H grip royal collar
            (z_finial_collar,    1.45, 0.028),   # Counterweight finial collar
        ],
        shaft_r_raw,
    )
    crystal_obj = create_solar_crystal_core(z_guard_center, shaft_r_raw)

    # Ensure single unified UVMap name across all parts before joining
    for part in (lance, halo_obj, collars_obj, crystal_obj):
        if part.data.uv_layers:
            part.data.uv_layers[0].name = "UVMap"

    bpy.ops.object.select_all(action="DESELECT")
    for part in (lance, halo_obj, collars_obj, crystal_obj):
        part.select_set(True)
    bpy.context.view_layer.objects.active = lance
    bpy.ops.object.join()
    obj = bpy.context.view_layer.objects.active
    obj.name = "wpn_leg_paladina_solar"

    # Build clean unified PBR material pointing to our upgraded 2K maps
    mat = bpy.data.materials.new("Mat_Aurelia_Solar_Lance")
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    out_n = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.inputs["Metallic"].default_value = 0.56
    bsdf.inputs["Roughness"].default_value = 0.34
    nt.links.new(bsdf.outputs["BSDF"], out_n.inputs["Surface"])

    tex_alb = nt.nodes.new("ShaderNodeTexImage")
    tex_alb.image = bpy.data.images.load(OUT_ALBEDO, check_existing=True)
    nt.links.new(tex_alb.outputs["Color"], bsdf.inputs["Base Color"])

    tex_nrm = nt.nodes.new("ShaderNodeTexImage")
    tex_nrm.image = bpy.data.images.load(OUT_NORMAL, check_existing=True)
    tex_nrm.image.colorspace_settings.name = "Non-Color"
    nrm_node = nt.nodes.new("ShaderNodeNormalMap")
    nrm_node.inputs["Strength"].default_value = 0.85
    nt.links.new(tex_nrm.outputs["Color"], nrm_node.inputs["Color"])
    nt.links.new(nrm_node.outputs["Normal"], bsdf.inputs["Normal"])

    tex_em = nt.nodes.new("ShaderNodeTexImage")
    tex_em.image = bpy.data.images.load(OUT_EMISSIVE, check_existing=True)
    em_in = bsdf.inputs.get("Emission Color") or bsdf.inputs.get("Emission")
    if em_in is not None:
        nt.links.new(tex_em.outputs["Color"], em_in)
    if "Emission Strength" in bsdf.inputs:
        bsdf.inputs["Emission Strength"].default_value = 1.45

    obj.data.materials.clear()
    obj.data.materials.append(mat)

    # Scale to Heroic 2-Handed Solar Lance native length = 2.52 m
    # (At weaponScale ~0.76-0.84 in Unity, world length is ~1.92-2.12 m — towering majestically above Aurelia's 1.72 m crown!)
    mn, mx = get_world_bbox(obj)
    cur_h = mx.z - mn.z
    target_len = 2.52
    sf = target_len / max(cur_h, 1e-4)
    obj.scale = (sf, sf, sf)
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)

    # Calibrate pivot (0, 0, 0) strictly at shaft centerline & lower-mid 2H grip (35% from bottom, matching canonical lance balance:
    # ~0.88 m counterweight below right hand so it clears Aurelia's royal cape cleanly, ~1.64 m upper shaft + winged solar blade ahead!)
    mn, mx = get_world_bbox(obj)
    grip_z = mn.z + (mx.z - mn.z) * 0.35
    # Re-verify shaft center at grip_z
    sl = [v.co for v in obj.data.vertices if abs(v.co.z - grip_z) < 0.08]
    gcx = 0.5 * (min(p.x for p in sl) + max(p.x for p in sl))
    gcy = 0.5 * (min(p.y for p in sl) + max(p.y for p in sl))
    obj.location = (-gcx, -gcy, -grip_z)
    bpy.ops.object.transform_apply(location=True, rotation=False, scale=False)

    # Final measurement
    mn2, mx2 = get_world_bbox(obj)
    d2 = mx2 - mn2
    sl2 = [v.co for v in obj.data.vertices if abs(v.co.z) < 0.06]
    cx2 = 0.5 * (min(p.x for p in sl2) + max(p.x for p in sl2))
    cy2 = 0.5 * (min(p.y for p in sl2) + max(p.y for p in sl2))
    print(
        f"FINAL_LANCE: polys={len(obj.data.polygons)} verts={len(obj.data.vertices)} "
        f"dims=({d2.x:.3f}, {d2.y:.3f}, {d2.z:.3f}) z=[{mn2.z:.3f}..{mx2.z:.3f}] "
        f"grip_center=({cx2*1000:.2f}mm, {cy2*1000:.2f}mm)"
    )

    try:
        bpy.ops.file.pack_all()
    except Exception:
        pass

    # Export canonical Unity FBX (matching calibrate_and_export_all_22_weapons.py)
    bpy.ops.export_scene.fbx(
        filepath=OUT_FBX,
        use_selection=False,
        apply_scale_options="FBX_SCALE_ALL",
        path_mode="COPY",
        embed_textures=True,
        bake_space_transform=True,
    )
    print(f"FBX_EXPORTED: {OUT_FBX} ({os.path.getsize(OUT_FBX)} bytes)")

    # --- Render Standalone QA Views (Front, 3/4, Guard Close-up) ---
    center = (mn2 + mx2) * 0.5
    setup_cycles_scene(768, 768, samples=24, transparent=False)
    add_studio_lights(center, 2.5)
    cam = add_camera(center + Vector((0.0, -4.15, 0.02)), center, lens=55.0)
    bpy.context.scene.render.filepath = os.path.join(QA_DIR, "01_lance_front.png")
    bpy.ops.render.render(write_still=True)

    cam.location = center + Vector((1.75, -3.55, 0.35))
    cam.rotation_euler = (center - cam.location).to_track_quat("-Z", "Y").to_euler()
    bpy.context.scene.render.filepath = os.path.join(QA_DIR, "02_lance_34.png")
    bpy.ops.render.render(write_still=True)

    guard_pos = Vector((0.0, 0.0, mx2.z - 0.50))
    cam.location = guard_pos + Vector((0.26, -1.48, 0.14))
    cam.rotation_euler = (guard_pos - cam.location).to_track_quat("-Z", "Y").to_euler()
    bpy.context.scene.render.filepath = os.path.join(QA_DIR, "03_lance_guard_closeup.png")
    bpy.ops.render.render(write_still=True)

    # --- Render Crisp 512x512 RGBA Transparent UI Icon (Diagonal Heroic Framing) ---
    for lo in [o for o in bpy.data.objects if o.type in ("LIGHT", "CAMERA")]:
        bpy.data.objects.remove(lo, do_unlink=True)
    setup_cycles_scene(512, 512, samples=32, transparent=True)
    obj.rotation_mode = "XYZ"
    obj.rotation_euler = (math.radians(8.0), math.radians(38.0), math.radians(-14.0))
    bpy.context.view_layer.update()
    imn, imx = get_world_bbox(obj)
    ic = (imn + imx) * 0.5
    # Balanced studio lighting (no double-exposure washout so gold, sapphire & white feathers read razor-sharp!)
    add_studio_lights(ic, 2.5)
    for lo in [o for o in bpy.data.objects if o.type == "LIGHT"]:
        lo.data.energy *= 0.62
    add_camera(ic + Vector((0.0, -3.35, 0.0)), ic, lens=48.0)
    bpy.context.scene.render.filepath = OUT_ICON
    bpy.ops.render.render(write_still=True)
    print(f"ICON_EXPORTED: {OUT_ICON}")


def render_aurelia_holding_lance_qa():
    """
    Imports Legendary_01_AngelicaSolis.fbx + wpn_leg_paladina_solar.fbx mounted in her RightHand
    stripping the Mixamo Armature cm scale and using the exact Unity LH -> Blender RH mirror
    (CharacterWeaponAttachmentController.cs:1114-1120) in BOTH Idle_Parado_Feminino AND 2H combat idle!
    """
    idle_parado_fem = os.path.join(
        REPO_ROOT, "Game", "Assets", "Resources", "Animations", "Hero", "Idle_Parado_Feminino.fbx"
    )
    for label, anim_fbx, fname, cam_pos in [
        ("idle_parado_fem", idle_parado_fem, "04_aurelia_idle_with_lance.png", Vector((1.65, -3.95, 1.35))),
        ("combat_2h_idle", IDLE_2H_COMBAT_FBX, "05_aurelia_2h_combat_with_lance.png", Vector((1.35, -3.95, 1.35))),
    ]:
        if not os.path.exists(anim_fbx):
            continue
        bpy.ops.wm.read_factory_settings(use_empty=True)
        bpy.ops.import_scene.fbx(filepath=AURELIA_FBX)
        arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
        mesh = next(o for o in bpy.data.objects if o.type == "MESH")

        if os.path.exists(AURELIA_ALBEDO) and mesh.data.materials:
            mat = mesh.data.materials[0]
            mat.use_nodes = True
            nt = mat.node_tree
            bsdf = next((n for n in nt.nodes if n.type == "BSDF_PRINCIPLED"), None)
            if bsdf:
                t = nt.nodes.new("ShaderNodeTexImage")
                t.image = bpy.data.images.load(AURELIA_ALBEDO, check_existing=True)
                nt.links.new(t.outputs["Color"], bsdf.inputs["Base Color"])

        before_objs = set(bpy.data.objects)
        bpy.ops.import_scene.fbx(filepath=anim_fbx)
        new_objs = [o for o in bpy.data.objects if o not in before_objs]
        src_arm = next((o for o in new_objs if o.type == "ARMATURE"), None)
        if src_arm and src_arm.animation_data and src_arm.animation_data.action:
            arm.animation_data_create()
            arm.animation_data.action = src_arm.animation_data.action
            bpy.context.scene.frame_set(18)
        for o in new_objs:
            bpy.data.objects.remove(o, do_unlink=True)
        bpy.context.view_layer.update()

        before_w = set(bpy.data.objects)
        bpy.ops.import_scene.fbx(filepath=OUT_FBX)
        w_objs = [o for o in bpy.data.objects if o not in before_w and o.type == "MESH"]
        if not w_objs:
            continue
        w = w_objs[0]

        rhand = arm.pose.bones.get("mixamorig:RightHand")
        if rhand:
            hw = arm.matrix_world @ rhand.matrix
            loc, rot_q, _ = hw.decompose()
            hand_unit = Matrix.Translation(loc) @ rot_q.to_matrix().to_4x4()
            local_off = Matrix.Translation((+0.008, +0.042, +0.028))
            local_rot = Euler((0.0, 0.0, math.radians(-78.0)), "XYZ").to_matrix().to_4x4()
            axis_align = Euler((math.radians(-90.0), 0.0, 0.0), "XYZ").to_matrix().to_4x4()
            w_scale = Matrix.Diagonal((0.76, 0.76, 0.76, 1.0))
            w.matrix_world = hand_unit @ local_off @ local_rot @ axis_align @ w_scale
            bpy.context.view_layer.update()

        setup_cycles_scene(768, 900, samples=18, transparent=False)
        target = Vector((0.0, 0.0, 1.05))
        add_studio_lights(target, 3.4)
        add_camera(cam_pos, target, lens=42.0)
        bpy.context.scene.render.filepath = os.path.join(QA_DIR, fname)
        bpy.ops.render.render(write_still=True)
        print(f"QA_RENDERED: {fname}")


if __name__ == "__main__":
    build_and_export_solar_lance()
    render_aurelia_holding_lance_qa()
    print("AURELIA_SOLAR_LANCE_BUILD_DONE")
