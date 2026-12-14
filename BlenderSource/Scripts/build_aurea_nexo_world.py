"""
Planet Discover — Áurea-Nexo Master World Builder v2 (Grand Circular 8-Pointed Star Metropolis)
Blender 4.0+ -> Unity 6 URP

Generates:
  1) All 6 Master Seamless PBR Textures (+ Normal & Emissive maps) in:
       Game/Assets/Resources/Textures/AureaNexo/
     plus Loading Screen banner:
       Game/Assets/Resources/Textures/UI/Loading/loading_aurea_nexo.png
  2) Vista Cósmica / Orbital Macro Base Mesh (Grand Circle + 8-Pointed Luminous Star Avenues, R=500m):
       Game/Assets/Resources/Models/AureaNexo/aurea_nexo_orbital_macro.fbx
       Game/Assets/Resources/Textures/AureaNexo/aurea_nexo_orbital_macro_materials.json
  3) Playable Player-Scale City Base Mesh (1:1 Grand Circular Capital with 8-Pointed Star Street Network,
     9 Districts, 8 Radial Star Boulevards + 16 Star-Facet Chords + Grand Outer Circular Promenade):
       Game/Assets/Resources/Models/AureaNexo/aurea_nexo_city_base.fbx
       Game/Assets/Resources/Textures/AureaNexo/aurea_nexo_city_base_materials.json
  4) Editable Blender source scene:
       BlenderSource/AureaNexo/aurea_nexo_base_world.blend
  5) Visual verification renders (Top-Down Star Layout, High 3/4 Orbital, Vista Cósmica, Street Views).
"""
import sys, os, glob, math, json
sys.path.append('/usr/lib/python3/dist-packages')

import bpy
import bmesh
import numpy as np
from mathutils import Vector, Matrix
from PIL import Image, ImageFilter

REPO = "/home/antigravity/maykecorrea/PlanetExplorer"
ART_DIR = "/home/antigravity/.gemini/jetski/brain/v1/default/jetski_remote_agents_3p_devbox/983b108c-e908-451b-a069-fa2ba65ec636"
UPLOAD_DIR = "/home/antigravity/upload/d9f84f1b-80ac-435b-89bd-973294a39b72"
ZIP_EXTRACTED = os.path.join(ART_DIR, "scratch/aurea_zip/images/Gemini_Generated_Image_7e8w977e8w977e8w.jpeg")

TEX_OUT = os.path.join(REPO, "Game/Assets/Resources/Textures/AureaNexo")
LOAD_OUT = os.path.join(REPO, "Game/Assets/Resources/Textures/UI/Loading")
MODEL_OUT = os.path.join(REPO, "Game/Assets/Resources/Models/AureaNexo")
BLEND_OUT = os.path.join(REPO, "BlenderSource/AureaNexo/aurea_nexo_base_world.blend")
VERIFY_OUT = os.path.join(ART_DIR, "scratch/aurea_renders_v2")

for d in (TEX_OUT, LOAD_OUT, MODEL_OUT, os.path.dirname(BLEND_OUT), VERIFY_OUT):
    os.makedirs(d, exist_ok=True)
for sub in ("Macro", "Buildings", "Ships", "Tech", "NPCs", "Props", "Vehicles", "Fauna", "Architecture"):
    os.makedirs(os.path.join(MODEL_OUT, sub), exist_ok=True)


# ==============================================================================
# 1. ENSURE ALL 6 SEAMLESS MASTER PBR TEXTURES (+ NORMAL & EMISSIVE)
# ==============================================================================
def find_art(prefix):
    files = sorted(glob.glob(os.path.join(ART_DIR, f"{prefix}_*.jpg")) +
                   glob.glob(os.path.join(ART_DIR, f"{prefix}_*.png")))
    return files[-1] if files else None

def save_pbr_set(src_path, base_name, size=1024, normal_strength=3.6, make_emissive=False, emissive_boost=1.0):
    albedo_path = os.path.join(TEX_OUT, f"{base_name}.png")
    normal_path = os.path.join(TEX_OUT, f"{base_name}_normal.png")
    em_path = os.path.join(TEX_OUT, f"{base_name}_emissive.png") if make_emissive else None
    if os.path.exists(albedo_path) and os.path.exists(normal_path) and (not make_emissive or os.path.exists(em_path)):
        return albedo_path, normal_path, em_path

    im = Image.open(src_path).convert("RGB").resize((size, size), Image.Resampling.LANCZOS)
    im.save(albedo_path, optimize=True)

    rgb = np.asarray(im, dtype=np.float32) / 255.0
    h = 0.299 * rgb[..., 0] + 0.587 * rgb[..., 1] + 0.114 * rgb[..., 2]
    h_soft = np.asarray(Image.fromarray((h * 255).astype(np.uint8), "L").filter(ImageFilter.GaussianBlur(1.1)), np.float32) / 255.0
    h_mix = 0.65 * h + 0.35 * h_soft
    gx = (np.roll(h_mix, -1, axis=1) - np.roll(h_mix, 1, axis=1)) * 0.5
    gy = (np.roll(h_mix, -1, axis=0) - np.roll(h_mix, 1, axis=0)) * 0.5
    nx, ny, nz = -gx * normal_strength, gy * normal_strength, np.ones_like(h_mix)
    inv = 1.0 / np.sqrt(nx * nx + ny * ny + nz * nz + 1e-8)
    nrgb = np.stack([(nx * inv) * 0.5 + 0.5, (ny * inv) * 0.5 + 0.5, (nz * inv) * 0.5 + 0.5], axis=-1)
    Image.fromarray(np.clip(nrgb * 255.0, 0, 255).astype(np.uint8), "RGB").save(normal_path, optimize=True)

    if make_emissive:
        lum = np.max(rgb, axis=-1)
        sat = lum - np.min(rgb, axis=-1)
        mask = np.clip((lum - 0.22) * 1.45, 0.0, 1.0) * np.clip((sat - 0.08) * 2.2 + 0.35, 0.0, 1.0)
        em = np.clip(rgb * mask[..., None] * emissive_boost, 0.0, 1.0)
        Image.fromarray((em * 255.0).astype(np.uint8), "RGB").save(em_path, optimize=True)

    return albedo_path, normal_path, em_path

def prepare_all_textures():
    specs = [
        (find_art("tex_floor_obsidian_gold_inlay"), "tex_floor_obsidian_gold_inlay", 3.2, False, 1.0),
        (find_art("tex_wall_dark_imperial_stone"),  "tex_wall_dark_imperial_stone",  5.2, False, 1.0),
        (find_art("tex_trim_antique_gold_filigree"), "tex_trim_antique_gold_filigree", 4.6, False, 1.0),
        (find_art("tex_energy_crystal_cyan_veins"), "tex_energy_crystal_cyan_veins", 2.8, True,  1.35),
        (find_art("tex_dome_cosmic_stained_glass"), "tex_dome_cosmic_stained_glass", 3.0, True,  1.15),
        (ZIP_EXTRACTED,                             "tex_floor_dock_heavy_metal",    4.8, False, 1.0),
    ]
    paths = {}
    for src, name, nstr, mk_em, em_b in specs:
        a, n, e = save_pbr_set(src, name, 1024, nstr, mk_em, em_b)
        paths[name] = (a, n, e)
        print(f"  [TEX] {name}", flush=True)
    return paths


# ==============================================================================
# 2. BLENDER SCENE & PBR MATERIAL LIBRARY
# ==============================================================================
def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.scene.unit_settings.system = 'METRIC'
    bpy.context.scene.unit_settings.scale_length = 1.0

def make_collection(name, parent=None):
    col = bpy.data.collections.new(name)
    if parent:
        parent.children.link(col)
    else:
        bpy.context.scene.collection.children.link(col)
    return col

def build_mat(mat_name, tex_key, tex_paths, base_rgba, metallic, roughness, normal_str=0.8,
              emission_rgb=None, emission_strength=0.0):
    mat = bpy.data.materials.new(name=mat_name)
    mat.use_nodes = True
    nodes = mat.node_tree.nodes
    links = mat.node_tree.links
    nodes.clear()

    out = nodes.new("ShaderNodeOutputMaterial"); out.location = (520, 0)
    bsdf = nodes.new("ShaderNodeBsdfPrincipled"); bsdf.location = (180, 0)
    links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])

    bsdf.inputs["Base Color"].default_value = base_rgba
    bsdf.inputs["Metallic"].default_value = metallic
    bsdf.inputs["Roughness"].default_value = roughness

    a_path, n_path, e_path = tex_paths[tex_key]
    tex_a = nodes.new("ShaderNodeTexImage"); tex_a.location = (-460, 140)
    tex_a.image = bpy.data.images.load(a_path, check_existing=True)
    links.new(tex_a.outputs["Color"], bsdf.inputs["Base Color"])

    if n_path and os.path.exists(n_path):
        tex_n = nodes.new("ShaderNodeTexImage"); tex_n.location = (-460, -180)
        tex_n.image = bpy.data.images.load(n_path, check_existing=True)
        tex_n.image.colorspace_settings.name = 'Non-Color'
        nmap = nodes.new("ShaderNodeNormalMap"); nmap.location = (-120, -180)
        nmap.inputs["Strength"].default_value = normal_str
        links.new(tex_n.outputs["Color"], nmap.inputs["Color"])
        links.new(nmap.outputs["Normal"], bsdf.inputs["Normal"])

    if emission_strength > 0.0:
        em_sock = bsdf.inputs.get("Emission Color") or bsdf.inputs.get("Emission")
        if e_path and os.path.exists(e_path):
            tex_e = nodes.new("ShaderNodeTexImage"); tex_e.location = (-460, -480)
            tex_e.image = bpy.data.images.load(e_path, check_existing=True)
            if em_sock:
                links.new(tex_e.outputs["Color"], em_sock)
        elif emission_rgb and em_sock:
            em_sock.default_value = (*emission_rgb, 1.0)
        if "Emission Strength" in bsdf.inputs:
            bsdf.inputs["Emission Strength"].default_value = emission_strength

    return mat

def init_materials(tex_paths):
    specs = [
        ("MAT_Obsidian_Gold_Floor", "obsidian_floor", "tex_floor_obsidian_gold_inlay",
         (0.95, 0.95, 0.95, 1.0), 0.35, 0.24, 0.75, None, 0.0),
        ("MAT_Dark_Imperial_Stone", "imperial_stone", "tex_wall_dark_imperial_stone",
         (0.95, 0.95, 0.95, 1.0), 0.12, 0.66, 0.90, None, 0.0),
        ("MAT_Antique_Gold_Trim",   "gold_trim",      "tex_trim_antique_gold_filigree",
         (1.00, 0.96, 0.88, 1.0), 0.86, 0.28, 0.85, None, 0.0),
        ("MAT_Energy_Crystal_Cyan", "cyan_crystal",   "tex_energy_crystal_cyan_veins",
         (0.85, 0.98, 1.00, 1.0), 0.12, 0.14, 0.65, (0.12, 0.88, 1.0), 2.8),
        ("MAT_Cosmic_Stained_Glass","stained_glass",  "tex_dome_cosmic_stained_glass",
         (0.95, 0.92, 1.00, 1.0), 0.28, 0.16, 0.55, (0.48, 0.32, 0.96), 1.3),
        ("MAT_Dock_Heavy_Metal",    "dock_metal",     "tex_floor_dock_heavy_metal",
         (0.95, 0.95, 0.95, 1.0), 0.76, 0.42, 0.90, None, 0.0),
    ]
    mats = {}
    manifest_items = []
    for mat_name, key, tex_key, rgba, met, rough, nstr, em_rgb, em_str in specs:
        mats[key] = build_mat(mat_name, tex_key, tex_paths, rgba, met, rough, nstr, em_rgb, em_str)
        a_p, n_p, e_p = tex_paths[tex_key]
        manifest_items.append({
            "name": mat_name,
            "materialName": mat_name,
            "albedo": f"Textures/AureaNexo/{tex_key}",
            "normal": f"Textures/AureaNexo/{tex_key}_normal",
            "emissive": f"Textures/AureaNexo/{tex_key}_emissive" if e_p else "",
            "baseColor": [rgba[0], rgba[1], rgba[2], rgba[3]],
            "metallic": met,
            "smoothness": round(1.0 - rough, 3),
            "emissionColor": list(em_rgb) if em_rgb else [0.0, 0.0, 0.0],
            "emissionStrength": em_str,
        })
    return mats, manifest_items


# ==============================================================================
# 3. BMESH GEOMETRY PRIMITIVES + WORLD-SPACE TRIPLANAR UV IN REAL METERS
# ==============================================================================
def apply_world_box_uv(bm, tile_m=12.0):
    uv_layer = bm.loops.layers.uv.verify()
    for face in bm.faces:
        n = face.normal
        nx, ny, nz = abs(n.x), abs(n.y), abs(n.z)
        for loop in face.loops:
            co = loop.vert.co
            if nz >= nx and nz >= ny:
                u, v = co.x / tile_m, co.y / tile_m
            elif nx >= ny:
                u, v = co.y / tile_m, co.z / tile_m
            else:
                u, v = co.x / tile_m, co.z / tile_m
            loop[uv_layer].uv = (u, v)

def finalize_obj(bm, name, mat, col, uv_tile_m=12.0):
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    apply_world_box_uv(bm, uv_tile_m)
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    if mat:
        obj.data.materials.append(mat)
    col.objects.link(obj)
    return obj

def bm_annulus(bm, r_in, r_out, z_bot, z_top, segs=96, center=(0.0, 0.0)):
    cx, cy = center
    rings = []
    for i in range(segs):
        a = 2.0 * math.pi * i / segs
        ca, sa = math.cos(a), math.sin(a)
        ib = bm.verts.new((cx + r_in * ca, cy + r_in * sa, z_bot))
        ob = bm.verts.new((cx + r_out * ca, cy + r_out * sa, z_bot))
        ot = bm.verts.new((cx + r_out * ca, cy + r_out * sa, z_top))
        it = bm.verts.new((cx + r_in * ca, cy + r_in * sa, z_top))
        rings.append((ib, ob, ot, it))
    for i in range(segs):
        ib0, ob0, ot0, it0 = rings[i]
        ib1, ob1, ot1, it1 = rings[(i + 1) % segs]
        bm.faces.new((it0, ot0, ot1, it1))
        bm.faces.new((ib0, ib1, ob1, ob0))
        bm.faces.new((ob0, ob1, ot1, ot0))
        bm.faces.new((ib0, it0, it1, ib1))

def bm_arc_annulus(bm, r_in, r_out, z_bot, z_top, ang_start_deg, ang_end_deg, segs=32, center=(0.0, 0.0)):
    """Circular arc band between ang_start_deg and ang_end_deg (closed caps at ends)."""
    cx, cy = center
    a0, a1 = math.radians(ang_start_deg), math.radians(ang_end_deg)
    prof = []
    for i in range(segs + 1):
        a = a0 + (a1 - a0) * (i / segs)
        ca, sa = math.cos(a), math.sin(a)
        ib = bm.verts.new((cx + r_in * ca, cy + r_in * sa, z_bot))
        ob = bm.verts.new((cx + r_out * ca, cy + r_out * sa, z_bot))
        ot = bm.verts.new((cx + r_out * ca, cy + r_out * sa, z_top))
        it = bm.verts.new((cx + r_in * ca, cy + r_in * sa, z_top))
        prof.append((ib, ob, ot, it))
    for i in range(segs):
        ib0, ob0, ot0, it0 = prof[i]
        ib1, ob1, ot1, it1 = prof[i + 1]
        bm.faces.new((it0, ot0, ot1, it1))
        bm.faces.new((ib0, ib1, ob1, ob0))
        bm.faces.new((ob0, ob1, ot1, ot0))
        bm.faces.new((ib0, it0, it1, ib1))
    bm.faces.new((prof[0][0], prof[0][1], prof[0][2], prof[0][3]))
    bm.faces.new((prof[-1][0], prof[-1][3], prof[-1][2], prof[-1][1]))

def bm_cylinder(bm, r_bot, r_top, z_bot, z_top, segs=64, center=(0.0, 0.0), rot_offset=0.0):
    cx, cy = center
    bv, tv = [], []
    for i in range(segs):
        a = rot_offset + 2.0 * math.pi * i / segs
        ca, sa = math.cos(a), math.sin(a)
        bv.append(bm.verts.new((cx + r_bot * ca, cy + r_bot * sa, z_bot)))
        tv.append(bm.verts.new((cx + r_top * ca, cy + r_top * sa, z_top)))
    for i in range(segs):
        ni = (i + 1) % segs
        bm.faces.new((bv[i], bv[ni], tv[ni], tv[i]))
    bm.faces.new(tv)
    bm.faces.new(list(reversed(bv)))

def bm_box(bm, sx, sy, sz, center=(0.0, 0.0, 0.0), rot_z=0.0):
    ret = bmesh.ops.create_cube(bm, size=1.0)
    ca, sa = math.cos(rot_z), math.sin(rot_z)
    for v in ret["verts"]:
        lx, ly, lz = v.co.x * sx, v.co.y * sy, v.co.z * sz
        rx = lx * ca - ly * sa
        ry = lx * sa + ly * ca
        v.co = (rx + center[0], ry + center[1], lz + center[2])

def bm_ramp(bm, width, length, z_start, z_end, thickness, center_xy, rot_z=0.0):
    """Smooth ramp rising along local +Y from -length/2 (z_start) to +length/2 (z_end)."""
    hw, hl = width * 0.5, length * 0.5
    pts = [
        (-hw, -hl, z_start - thickness), (hw, -hl, z_start - thickness),
        (hw,  +hl, z_end   - thickness), (-hw, +hl, z_end   - thickness),
        (-hw, -hl, z_start),             (hw, -hl, z_start),
        (hw,  +hl, z_end),               (-hw, +hl, z_end),
    ]
    ca, sa = math.cos(rot_z), math.sin(rot_z)
    vs = []
    for lx, ly, lz in pts:
        rx = lx * ca - ly * sa + center_xy[0]
        ry = lx * sa + ly * ca + center_xy[1]
        vs.append(bm.verts.new((rx, ry, lz)))
    bm.faces.new((vs[4], vs[5], vs[6], vs[7]))
    bm.faces.new((vs[0], vs[3], vs[2], vs[1]))
    bm.faces.new((vs[0], vs[1], vs[5], vs[4]))
    bm.faces.new((vs[2], vs[3], vs[7], vs[6]))
    bm.faces.new((vs[1], vs[2], vs[6], vs[5]))
    bm.faces.new((vs[3], vs[0], vs[4], vs[7]))

def bm_road_segment(bm_road, bm_gold, bm_cyan, p0, p1, width, z_top, thickness=1.5,
                    curb_w=0.95, cyan_w=1.8, z_start=None, z_end=None):
    """Builds a straight illuminated star avenue from p0=(x0,y0) to p1=(x1,y1) with gold curbs & cyan central vein."""
    x0, y0 = p0
    x1, y1 = p1
    dx, dy = x1 - x0, y1 - y0
    length = math.hypot(dx, dy)
    if length < 0.05:
        return
    ang = math.atan2(dy, dx)  # direction along local +X
    cx, cy = 0.5 * (x0 + x1), 0.5 * (y0 + y1)
    nx, ny = -dy / length, dx / length  # left normal

    if z_start is None or z_end is None or abs(z_start - z_end) < 1e-4:
        zt = z_top if z_start is None else z_start
        bm_box(bm_road, length, width, thickness, center=(cx, cy, zt - thickness * 0.5), rot_z=ang)
        if cyan_w > 0.01 and bm_cyan is not None:
            bm_box(bm_cyan, length, cyan_w, 0.12, center=(cx, cy, zt - 0.02), rot_z=ang)
        if curb_w > 0.01 and bm_gold is not None:
            off = width * 0.5 + curb_w * 0.45
            bm_box(bm_gold, length, curb_w, 0.36, center=(cx + nx * off, cy + ny * off, zt + 0.06), rot_z=ang)
            bm_box(bm_gold, length, curb_w, 0.36, center=(cx - nx * off, cy - ny * off, zt + 0.06), rot_z=ang)
    else:
        # Ramp rising from p0 (z_start) to p1 (z_end)
        rot_ramp = ang - math.pi * 0.5
        bm_ramp(bm_road, width, length, z_start, z_end, thickness, (cx, cy), rot_z=rot_ramp)
        if cyan_w > 0.01 and bm_cyan is not None:
            bm_ramp(bm_cyan, cyan_w, length, z_start + 0.04, z_end + 0.04, 0.14, (cx, cy), rot_z=rot_ramp)
        if curb_w > 0.01 and bm_gold is not None:
            off = width * 0.5 + curb_w * 0.45
            bm_ramp(bm_gold, curb_w, length, z_start + 0.24, z_end + 0.24, 0.42, (cx + nx * off, cy + ny * off), rot_z=rot_ramp)
            bm_ramp(bm_gold, curb_w, length, z_start + 0.24, z_end + 0.24, 0.42, (cx - nx * off, cy - ny * off), rot_z=rot_ramp)

def bm_prism_poly(bm, pts_xy, z_bot, z_top):
    """Extrudes a convex/simple CCW 2D polygon cleanly from z_bot to z_top."""
    # Ensure CCW order via signed area
    area = 0.0
    n = len(pts_xy)
    for i in range(n):
        x0, y0 = pts_xy[i]
        x1, y1 = pts_xy[(i + 1) % n]
        area += x0 * y1 - x1 * y0
    if area < 0:
        pts_xy = list(reversed(pts_xy))
    bv = [bm.verts.new((x, y, z_bot)) for (x, y) in pts_xy]
    tv = [bm.verts.new((x, y, z_top)) for (x, y) in pts_xy]
    for i in range(n):
        ni = (i + 1) % n
        bm.faces.new((bv[i], bv[ni], tv[ni], tv[i]))
    bm.faces.new(tv)
    bm.faces.new(list(reversed(bv)))

def bm_star_inlay(bm, r_inner, r_outer, z_bot, z_top, points=8, center=(0.0, 0.0), rot_deg=0.0):
    """Builds an crisp 8-pointed compass star medallion on a circular floor."""
    cx, cy = center
    rot = math.radians(rot_deg)
    # Build as 8 diamond petals meeting at center so faces stay convex & UV clean!
    for k in range(points):
        a_mid = rot + 2.0 * math.pi * k / points
        a_l = a_mid - math.pi / points
        a_r = a_mid + math.pi / points
        poly = [
            (cx, cy),
            (cx + r_inner * math.cos(a_l), cy + r_inner * math.sin(a_l)),
            (cx + r_outer * math.cos(a_mid), cy + r_outer * math.sin(a_mid)),
            (cx + r_inner * math.cos(a_r), cy + r_inner * math.sin(a_r)),
        ]
        bm_prism_poly(bm, poly, z_bot, z_top)


# ==============================================================================
# 4. MODEL A: VISTA CÓSMICA / ORBITAL MACRO (GRAND CIRCLE + 8-POINTED STAR, R=500m)
# ==============================================================================
def build_orbital_macro(mats, root_col):
    objs = []
    bm_stone = bmesh.new()
    bm_floor = bmesh.new()
    bm_cyan  = bmesh.new()
    bm_metal = bmesh.new()
    bm_gold  = bmesh.new()

    # 1. Stepped obsidian underside monolith + glowing circular cyan canal bed
    bm_cylinder(bm_stone, 75.0, 210.0, -190.0, -70.0, segs=24)
    bm_cylinder(bm_stone, 195.0, 326.0, -70.0, -2.0, segs=64)
    bm_cylinder(bm_cyan, 316.0, 316.0, -2.0, 0.8, segs=96)

    # 2. Dark obsidian residential city pockets nested between the 8 star arms (Z = 2.9m, darker contrast!)
    step = (2.0 * math.pi) / 8.0
    r_valley, r_peak = 116.0, 294.0
    for k in range(8):
        a0 = k * step
        a_mid = a0 + step * 0.5
        a1 = (k + 1) * step
        # Outer triangular urban terrace between adjacent star peaks & perimeter avenue
        poly = [
            (132.0 * math.cos(a_mid), 132.0 * math.sin(a_mid)),
            (268.0 * math.cos(a0 + 0.14), 268.0 * math.sin(a0 + 0.14)),
            (276.0 * math.cos(a_mid), 276.0 * math.sin(a_mid)),
            (268.0 * math.cos(a1 - 0.14), 268.0 * math.sin(a1 - 0.14)),
        ]
        bm_prism_poly(bm_stone, poly, 0.0, 3.0)

    # 3. GRAND CIRCULAR PERIMETER AVENUE + BASTION WALL (R=280..326m)
    bm_annulus(bm_floor, 278.0, 308.0, 0.0, 4.2, segs=96)
    bm_annulus(bm_cyan,  290.0, 296.0, 4.0, 4.5, segs=96)
    bm_annulus(bm_gold,  275.5, 279.0, 1.0, 5.2, segs=96)
    bm_annulus(bm_gold,  307.0, 311.5, 1.0, 5.8, segs=96)
    bm_annulus(bm_stone, 312.0, 326.0, -4.0, 9.2, segs=96)
    bm_annulus(bm_gold,  324.5, 327.8, -1.0, 10.4, segs=96)

    # 4. UNMISTAKABLE 8-POINTED LUMINOUS STAR AVENUE NETWORK (viewed from orbit!)
    # 8 Radial Star-Spine Boulevards (k * 45 deg, from Central Plaza out to Perimeter Ring)
    for k in range(8):
        a = k * step
        p0 = (64.0 * math.cos(a), 64.0 * math.sin(a))
        p1 = (296.0 * math.cos(a), 296.0 * math.sin(a))
        bm_road_segment(bm_floor, bm_gold, bm_cyan, p0, p1, width=26.0, z_top=4.35, thickness=4.2, curb_w=2.8, cyan_w=7.5)

    # 16 Octagram Star-Facet Boulevards connecting every Inner Star Valley to its 2 adjacent Outer Star Peaks!
    for k in range(8):
        a_v = math.radians(22.5) + k * step
        a_p0 = k * step
        a_p1 = (k + 1) * step
        pv = (r_valley * math.cos(a_v), r_valley * math.sin(a_v))
        pp0 = (r_peak * math.cos(a_p0), r_peak * math.sin(a_p0))
        pp1 = (r_peak * math.cos(a_p1), r_peak * math.sin(a_p1))
        bm_road_segment(bm_floor, bm_gold, bm_cyan, pv, pp0, width=20.0, z_top=4.45, thickness=4.2, curb_w=2.4, cyan_w=6.2)
        bm_road_segment(bm_floor, bm_gold, bm_cyan, pv, pp1, width=20.0, z_top=4.45, thickness=4.2, curb_w=2.4, cyan_w=6.2)

    # Inner Circular Ring connecting the 8 Star Valleys
    bm_annulus(bm_floor, 96.0, 114.0, 0.0, 4.15, segs=96)
    bm_annulus(bm_gold,  94.0,  96.8, 1.0, 4.75, segs=96)
    bm_annulus(bm_gold, 113.2, 116.0, 1.0, 4.75, segs=96)

    # 5. Central Sovereign Plaza + 8-Pointed Star Compass Rose + Astral Beacon
    bm_cylinder(bm_floor, 68.0, 66.0, 0.0, 4.3, segs=64)
    bm_star_inlay(bm_gold, 24.0, 62.0, 4.1, 4.55, points=8)
    bm_star_inlay(bm_cyan, 16.0, 46.0, 4.2, 4.65, points=8)
    bm_annulus(bm_gold, 65.5, 69.5, 0.0, 5.2, segs=64)
    bm_annulus(bm_gold, 16.0, 20.5, 4.2, 5.6, segs=48)
    bm_cylinder(bm_cyan, 16.0, 14.0, 4.3, 6.4, segs=32)
    bm_cylinder(bm_cyan, 2.8, 0.5, 6.4, 98.0, segs=16)

    # 6. 4 Cardinal District Podiums + 4 Diagonal Star District Podiums
    bm_cylinder(bm_stone, 68.0, 62.0, 3.5, 11.0, segs=16, center=(0.0, 185.0))
    bm_cylinder(bm_floor, 56.0, 52.0, 11.0, 16.0, segs=16, center=(0.0, 185.0))
    bm_cylinder(bm_gold,  57.5, 57.5, 10.5, 12.2, segs=16, center=(0.0, 185.0))

    bm_cylinder(bm_stone, 54.0, 50.0, 3.5, 8.5, segs=32, center=(-185.0, 0.0))
    bm_cylinder(bm_floor, 48.0, 47.0, 8.5, 10.0, segs=32, center=(-185.0, 0.0))

    bm_box(bm_metal, 110.0, 88.0, 5.0, center=(185.0, 0.0, 5.0))
    bm_box(bm_gold,  112.0, 90.0, 1.5, center=(185.0, 0.0, 7.6))

    bm_cylinder(bm_floor, 48.0, 45.0, 3.5, 8.5, segs=8, center=(0.0, -185.0))
    bm_cylinder(bm_gold,  49.0, 49.0, 3.5, 5.2, segs=8, center=(0.0, -185.0))

    for diag_deg in (45.0, 135.0, 225.0, 315.0):
        rad = math.radians(diag_deg)
        dx, dy = 175.0 * math.cos(rad), 175.0 * math.sin(rad)
        bm_cylinder(bm_floor, 42.0, 40.0, 2.5, 5.2, segs=12, center=(dx, dy))
        bm_annulus(bm_gold,   39.5, 42.5, 2.5, 5.8, segs=12, center=(dx, dy))

    # 7. Double Outer Gravitational Rings (392-418m & 472-502m) + 8 Radial Bridges
    for r_in, r_out in ((392.0, 418.0), (472.0, 502.0)):
        bm_annulus(bm_metal, r_in, r_out, -4.0, 3.5, segs=128)
        bm_annulus(bm_gold, r_in - 1.8, r_in + 1.2, -2.0, 4.5, segs=128)
        bm_annulus(bm_gold, r_out - 1.2, r_out + 1.8, -2.0, 4.5, segs=128)
        r_mid = 0.5 * (r_in + r_out)
        bm_annulus(bm_cyan, r_mid - 4.8, r_mid + 4.8, 3.2, 4.2, segs=128)

    r_start, r_end = 324.0, 518.0
    len_b, r_c = r_end - r_start, 0.5 * (r_start + r_end)
    for k in range(8):
        ang = k * step
        cx, cy = r_c * math.cos(ang), r_c * math.sin(ang)
        bm_box(bm_metal, len_b, 22.0, 6.0, center=(cx, cy, 0.5), rot_z=ang)
        bm_box(bm_cyan,  len_b,  8.5, 1.4, center=(cx, cy, 3.8), rot_z=ang)
        px, py = -math.sin(ang) * 10.5, math.cos(ang) * 10.5
        bm_box(bm_gold, len_b, 2.2, 7.2, center=(cx + px, cy + py, 1.0), rot_z=ang)
        bm_box(bm_gold, len_b, 2.2, 7.2, center=(cx - px, cy - py, 1.0), rot_z=ang)
        for r_node in (405.0, 487.0):
            bm_box(bm_gold, 34.0, 32.0, 10.5, center=(r_node * math.cos(ang), r_node * math.sin(ang), 2.0), rot_z=ang)

    objs.append(finalize_obj(bm_stone, "SM_Orbital_Monolith_Sectors_Walls", mats["imperial_stone"], root_col, 24.0))
    objs.append(finalize_obj(bm_floor, "SM_Orbital_StarAvenues_And_Plazas", mats["obsidian_floor"], root_col, 14.0))
    objs.append(finalize_obj(bm_cyan,  "SM_Orbital_Cyan_StarEnergy_Network", mats["cyan_crystal"], root_col, 18.0))
    objs.append(finalize_obj(bm_metal, "SM_Orbital_Rings_Bridges_Starport", mats["dock_metal"], root_col, 18.0))
    objs.append(finalize_obj(bm_gold,  "SM_Orbital_Imperial_Gold_Trims", mats["gold_trim"], root_col, 14.0))
    return objs


# ==============================================================================
# 5. MODEL B: PLAYABLE CITY BASE (1:1 GRAND CIRCULAR 8-POINTED STAR METROPOLIS)
#    Coordinates synced 1:1 with AureaNexoWorldData.cs!
#    Blender (+X=East, +Y=North, +Z=Up) -> Export 180deg Z -> Unity (+X=East, +Y=Up, +Z=North)
# ==============================================================================
def build_playable_city_base(mats, root_col):
    objs = []
    bm_floor = bmesh.new()
    bm_stone = bmesh.new()
    bm_gold  = bmesh.new()
    bm_cyan  = bmesh.new()
    bm_dock  = bmesh.new()

    step = (2.0 * math.pi) / 8.0

    # 1. SUB-CITY MONOLITH & FULL CIRCULAR GLOWING CYAN CANAL BED (R = 186m, Z = -1.30m)
    bm_cylinder(bm_stone, 48.0, 142.0, -105.0, -38.0, segs=32)
    bm_cylinder(bm_stone, 138.0, 196.0, -38.0, -2.0, segs=64)
    bm_cylinder(bm_cyan, 188.0, 188.0, -2.2, -1.30, segs=96)

    # 2. ÁTRIO DO SOBERANO — CENTRAL PLAZA (R = 38.0m, walkable Z = 0.0m) + 8-POINTED STAR MEDALLION
    bm_cylinder(bm_floor, 39.0, 38.0, -2.0, 0.0, segs=64)
    bm_star_inlay(bm_gold, 14.5, 36.5, -0.05, 0.04, points=8)
    bm_star_inlay(bm_cyan, 10.5, 29.0, -0.04, 0.055, points=8)
    bm_annulus(bm_gold, 37.6, 39.2, -1.8, 0.28, segs=64)
    bm_annulus(bm_gold, 24.0, 25.4, -0.1, 0.06, segs=64)
    bm_annulus(bm_gold, 11.5, 13.0, -0.1, 0.08, segs=48)
    # Central Crystal Fountain Basin (R = 8.6m, holds FONTE CENTRAL CRYSTAL 1.glb + swimming Koi!)
    bm_annulus(bm_stone, 7.6, 8.6, 0.0, 0.68, segs=48)
    bm_annulus(bm_gold,  7.5, 8.7, 0.65, 0.80, segs=48)
    bm_cylinder(bm_cyan, 7.6, 7.6, 0.05, 0.48, segs=48)
    bm_cylinder(bm_stone, 3.6, 3.2, 0.0, 0.62, segs=24)

    # 3. INNER SOVEREIGN CIRCULAR PROMENADE RING (R = 55.0..64.0m, walkable Z = 0.0m)
    bm_annulus(bm_floor, 55.0, 64.0, -1.3, 0.0, segs=96)
    bm_annulus(bm_cyan,  58.8, 60.2, -0.04, 0.04, segs=96)
    bm_annulus(bm_gold,  54.4, 55.3, -0.5, 0.45, segs=96)
    bm_annulus(bm_gold,  63.7, 64.6, -0.5, 0.45, segs=96)

    # 4. ALL 8 RADIAL STAR-SPINE BOULEVARDS (4 Cardinal + 4 Diagonal Star Rays!)
    radial_defs = [
        ("E",   0.0, 1.5, bm_dock,  16.0),
        ("NE", 45.0, 2.0, bm_floor, 14.0),
        ("N",  90.0, 4.5, bm_floor, 16.0),
        ("NW",135.0, 2.0, bm_floor, 14.0),
        ("W", 180.0, 2.5, bm_floor, 16.0),
        ("SW",225.0, 2.0, bm_floor, 14.0),
        ("S", 270.0, 2.5, bm_floor, 16.0),
        ("SE",315.0, 2.0, bm_floor, 14.0),
    ]
    for dname, deg, z_end, deck_bm, bw in radial_defs:
        ang = math.radians(deg)
        ca, sa = math.cos(ang), math.sin(ang)
        # Flat bridge across inner canal: R = 37..66 (Z = 0.0m)
        bm_road_segment(deck_bm, bm_gold, bm_cyan,
                        (37.0 * ca, 37.0 * sa), (66.0 * ca, 66.0 * sa),
                        width=bw, z_top=0.0, thickness=1.4, curb_w=1.05, cyan_w=2.4)
        # Smooth monumental ascending ramp: R = 66..88 (Z = 0.0m -> z_end)
        bm_road_segment(deck_bm, bm_gold, bm_cyan,
                        (66.0 * ca, 66.0 * sa), (88.0 * ca, 88.0 * sa),
                        width=bw, z_top=z_end, thickness=1.6, curb_w=1.15, cyan_w=2.4,
                        z_start=0.0, z_end=z_end)
        # Outer Star-Tip Radial Avenue connecting District -> Grand Outer Circular Promenade (R = 142..172)
        if dname in ("NE", "NW", "SW", "SE"):
            bm_road_segment(bm_floor, bm_gold, bm_cyan,
                            (140.0 * ca, 140.0 * sa), (173.0 * ca, 173.0 * sa),
                            width=13.0, z_top=2.0, thickness=1.6, curb_w=1.05, cyan_w=2.4)
        elif dname == "N":
            bm_road_segment(bm_floor, bm_gold, bm_cyan,
                            (0.0, 152.0), (0.0, 172.0),
                            width=14.0, z_top=2.0, thickness=1.6, curb_w=1.1, cyan_w=2.4,
                            z_start=4.5, z_end=2.0)
        elif dname == "S":
            bm_road_segment(bm_floor, bm_gold, bm_cyan,
                            (0.0, -148.0), (0.0, -172.0),
                            width=14.0, z_top=2.0, thickness=1.6, curb_w=1.1, cyan_w=2.4,
                            z_start=2.5, z_end=2.0)

    # 5. THE 16 OCTAGRAM STAR-FACET AVENUES (UNMISTAKABLE 8-POINTED STAR FROM ABOVE!)
    # Connects 8 Inner Star Valleys (R = 64m, 22.5 + k*45) -> 8 Outer Star Peaks (R = 172m, k*45)!
    r_valley = 64.0
    r_ramp_end = 76.0
    r_peak = 171.0
    for k in range(8):
        a_v = math.radians(22.5) + k * step
        vx, vy = r_valley * math.cos(a_v), r_valley * math.sin(a_v)
        # Short smooth entry bridge-ramp rising from Inner Ring (Z=0.0) to Star Valley Plaza (R=76, Z=2.0m)
        rx, ry = r_ramp_end * math.cos(a_v), r_ramp_end * math.sin(a_v)
        bm_road_segment(bm_floor, bm_gold, bm_cyan, (vx, vy), (rx, ry),
                        width=11.0, z_top=2.0, thickness=1.5, curb_w=0.95, cyan_w=2.0,
                        z_start=0.0, z_end=2.0)
        # Valley Star-Node octagon terrace (Z=2.0m)
        bm_cylinder(bm_floor, 10.5, 10.2, -1.5, 2.0, segs=8, center=(rx, ry))
        bm_annulus(bm_gold, 9.6, 10.6, 1.9, 2.18, segs=8, center=(rx, ry))

        # Two straight radiant Star-Facet Boulevards radiating from this Valley to BOTH adjacent Outer Star Peaks!
        for p_idx in (k, (k + 1) % 8):
            a_p = p_idx * step
            px, py = r_peak * math.cos(a_p), r_peak * math.sin(a_p)
            # Adjust target height smoothly at E (1.5m) & W (2.5m) peaks; others meet 2.0m Outer Promenade cleanly!
            z_p = 2.0
            if p_idx == 0:   # East Starport deck meets at 1.5m near x=156
                px, py = 152.0, (24.0 if k == 0 else -24.0)
                z_p = 1.5
            elif p_idx == 4: # West Observatory meets at 2.5m near x=-154
                px, py = -150.0, (20.0 if k == 3 else -20.0)
                z_p = 2.5
            bm_road_segment(bm_floor, bm_gold, bm_cyan, (rx, ry), (px, py),
                            width=10.5, z_top=2.0, thickness=1.6, curb_w=1.0, cyan_w=2.2,
                            z_start=2.0, z_end=z_p)

    # 6. 8 DARK OBSIDIAN RESIDENTIAL & GARDEN TERRACE WEDGES (Z = 1.80m — nestled cleanly inside the 8 star pockets!)
    for k in range(8):
        a_v = math.radians(22.5) + k * step
        # Triangle/Quad terrace seated in each pocket between Star-Facet Avenues & Outer Circular Promenade
        a_l = a_v - math.radians(15.5)
        a_r = a_v + math.radians(15.5)
        poly = [
            (92.0 * math.cos(a_v), 92.0 * math.sin(a_v)),
            (156.0 * math.cos(a_l), 156.0 * math.sin(a_l)),
            (162.0 * math.cos(a_v), 162.0 * math.sin(a_v)),
            (156.0 * math.cos(a_r), 156.0 * math.sin(a_r)),
        ]
        bm_prism_poly(bm_stone, poly, -1.6, 1.82)
        # Golden border coping strip along outer arc of each residential wedge
        bm_arc_annulus(bm_gold, 159.5, 161.2, 1.6, 2.05, math.degrees(a_l), math.degrees(a_r), segs=8)

    # 7. GRAND OUTER CIRCULAR PROMENADE AVENUE (R = 164..180m, 360° walkable Z = 2.0m!)
    # Break smoothly around East Piers (-14..+14 deg) and West Observatory (172..188 deg)
    bm_arc_annulus(bm_floor, 164.0, 180.0, -1.5, 2.0,  14.0, 171.0, segs=64)
    bm_arc_annulus(bm_floor, 164.0, 180.0, -1.5, 2.0, 189.0, 346.0, segs=64)
    bm_arc_annulus(bm_cyan,  170.5, 173.5,  1.95, 2.06,  14.0, 171.0, segs=64)
    bm_arc_annulus(bm_cyan,  170.5, 173.5,  1.95, 2.06, 189.0, 346.0, segs=64)
    bm_arc_annulus(bm_gold,  163.2, 164.4,  1.2, 2.38,  14.0, 171.0, segs=64)
    bm_arc_annulus(bm_gold,  163.2, 164.4,  1.2, 2.38, 189.0, 346.0, segs=64)
    bm_arc_annulus(bm_gold,  179.6, 181.0,  1.2, 2.55,  14.0, 171.0, segs=64)
    bm_arc_annulus(bm_gold,  179.6, 181.0,  1.2, 2.55, 189.0, 346.0, segs=64)

    # 8. FOUR CARDINAL DISTRICT PLAZAS (EXACT ELEVATIONS PRESERVED FOR AureaNexoHubTests!)
    # NORTH (0, +118): CIDADELA DO CONCLAVE (+4.5m courtyard, +6.0m Citadel plinth)
    bm_cylinder(bm_stone, 42.0, 39.5, -2.0, 4.2, segs=16, center=(0.0, 118.0))
    bm_cylinder(bm_floor, 39.2, 38.8,  4.2, 4.5, segs=16, center=(0.0, 118.0))
    bm_annulus(bm_gold,   37.8, 39.6,  4.3, 5.15, segs=16, center=(0.0, 118.0))
    bm_cylinder(bm_stone, 22.0, 21.0,  4.5, 5.8, segs=12, center=(0.0, 132.0))
    bm_cylinder(bm_floor, 20.8, 20.5,  5.8, 6.0, segs=12, center=(0.0, 132.0))
    bm_ramp(bm_floor, 12.0, 6.0, 4.5, 6.0, 0.9, center_xy=(0.0, 108.5), rot_z=0.0)

    # EAST (+122, 0): DOCAS IMPERIAIS, GRANDE EMPÓRIO & BOLSA PRISMÁTICA (+1.5m deck + 3 piers!)
    bm_box(bm_stone, 72.0, 74.0, 3.2, center=(122.0, 0.0, -0.35))
    bm_box(bm_gold,  72.6, 74.6, 0.35, center=(122.0, 0.0, 1.24))
    bm_box(bm_dock,  70.0, 72.0, 0.55, center=(122.0, 0.0, 1.23))
    for py in (-22.0, 0.0, 22.0):
        bm_box(bm_dock, 28.0, 10.5, 1.6, center=(168.0, py, 0.70))
        bm_box(bm_cyan, 26.0,  2.2, 0.22, center=(168.0, py, 1.52))
        bm_box(bm_gold, 28.2,  0.9, 0.95, center=(168.0, py - 5.1, 1.92))
        bm_box(bm_gold, 28.2,  0.9, 0.95, center=(168.0, py + 5.1, 1.92))
    bm_box(bm_floor, 24.0, 42.0, 0.8, center=(102.0, 0.0, 1.90))
    bm_ramp(bm_floor, 10.0, 4.0, 1.5, 2.3, 0.5, center_xy=(116.0, 0.0), rot_z=math.radians(90.0))

    # WEST (-118, 0): LICEU ASTRAL & OBSERVATÓRIO CÓSMICO (+2.5m rotunda + West balcony!)
    bm_cylinder(bm_stone, 40.0, 38.0, -2.0, 2.2, segs=32, center=(-118.0, 0.0))
    bm_cylinder(bm_floor, 37.8, 37.5,  2.2, 2.5, segs=32, center=(-118.0, 0.0))
    bm_annulus(bm_stone, 22.0, 34.0, 2.5, 3.05, segs=32, center=(-118.0, 0.0))
    bm_annulus(bm_gold,  21.8, 22.4, 2.5, 3.12, segs=32, center=(-118.0, 0.0))
    bm_cylinder(bm_gold,  7.2,  6.8, 2.5, 2.95, segs=32, center=(-118.0, 0.0))
    bm_cylinder(bm_cyan,  5.6,  5.4, 2.55, 3.05, segs=32, center=(-118.0, 0.0))
    bm_box(bm_floor, 18.0, 24.0, 1.2, center=(-162.0, 0.0, 1.90))
    bm_box(bm_gold,  18.6, 24.6, 0.25, center=(-162.0, 0.0, 2.34))
    bm_box(bm_gold,   0.8, 24.4, 1.05, center=(-170.8, 0.0, 3.02))

    # SOUTH (0, -118): CÂMARA DOS CONTRATOS & DIPLOMACIA (+2.5m octagonal fortress terrace!)
    bm_cylinder(bm_stone, 38.0, 36.0, -2.0, 2.2, segs=8, center=(0.0, -118.0), rot_offset=math.pi / 8.0)
    bm_cylinder(bm_floor, 35.8, 35.5,  2.2, 2.5, segs=8, center=(0.0, -118.0), rot_offset=math.pi / 8.0)
    bm_annulus(bm_gold,   34.6, 36.2,  2.3, 3.15, segs=8, center=(0.0, -118.0))
    bm_cylinder(bm_gold,  10.5, 10.0,  2.5, 2.85, segs=8, center=(0.0, -118.0), rot_offset=math.pi / 8.0)

    # 9. FOUR DIAGONAL STAR DISTRICT PLAZAS (R_center = 118m at 45/135/225/315 deg, Z = 2.0m!)
    #    NE: Banco Quântico | NW: Botica de Relíquias | SW: Taverna & Termas | SE: Forja Aether & Estaleiro
    for diag_deg in (45.0, 135.0, 225.0, 315.0):
        rad = math.radians(diag_deg)
        dx, dy = 118.0 * math.cos(rad), 118.0 * math.sin(rad)
        bm_cylinder(bm_stone, 31.0, 29.2, -2.0, 1.75, segs=12, center=(dx, dy))
        bm_cylinder(bm_floor, 29.0, 28.8,  1.75, 2.0, segs=12, center=(dx, dy))
        bm_annulus(bm_gold,   27.6, 29.4,  1.85, 2.35, segs=12, center=(dx, dy))
        bm_annulus(bm_cyan,   13.2, 14.4,  1.96, 2.06, segs=24, center=(dx, dy))

    # 10. GRAND CIRCULAR PERIMETER BASTION WALL (R = 185..194m, clear of East piers & West observatory!)
    bm_arc_annulus(bm_stone, 184.0, 194.0, -4.0, 5.2,  14.0, 171.0, segs=64)
    bm_arc_annulus(bm_stone, 184.0, 194.0, -4.0, 5.2, 189.0, 346.0, segs=64)
    bm_arc_annulus(bm_gold,  183.2, 185.0,  1.5, 5.8,  14.0, 171.0, segs=64)
    bm_arc_annulus(bm_gold,  183.2, 185.0,  1.5, 5.8, 189.0, 346.0, segs=64)
    bm_arc_annulus(bm_gold,  193.0, 195.2,  1.0, 5.9,  14.0, 171.0, segs=64)
    bm_arc_annulus(bm_gold,  193.0, 195.2,  1.0, 5.9, 189.0, 346.0, segs=64)

    # 8 Perimeter Crystal Obelisk Plinths (R = 184m, at 22.5 + k*45 deg)
    for k in range(8):
        ang = math.radians(22.5 + k * 45.0)
        ox, oy = 184.0 * math.cos(ang), 184.0 * math.sin(ang)
        bm_cylinder(bm_stone, 8.2, 7.0, -2.0, 4.0, segs=8, center=(ox, oy))
        bm_cylinder(bm_gold,  7.2, 7.2,  3.8, 4.3, segs=8, center=(ox, oy))

    # 11. DOUBLE OUTER ORBITAL GRAVITATIONAL RINGS & 8 STAR-ALIGNED ENERGY BRIDGES
    for r_in, r_out in ((252.0, 276.0), (324.0, 352.0)):
        bm_annulus(bm_dock, r_in, r_out, -4.0, 2.8, segs=128)
        bm_annulus(bm_gold, r_in - 1.5, r_in + 1.0, -2.0, 3.6, segs=128)
        bm_annulus(bm_gold, r_out - 1.0, r_out + 1.5, -2.0, 3.6, segs=128)
        r_mid = 0.5 * (r_in + r_out)
        bm_annulus(bm_cyan, r_mid - 3.8, r_mid + 3.8, 2.5, 3.3, segs=128)

    r_s, r_e = 192.0, 362.0
    lb, rc = r_e - r_s, 0.5 * (r_s + r_e)
    for k in range(8):
        ang = math.radians(22.5) + k * step
        cx, cy = rc * math.cos(ang), rc * math.sin(ang)
        bm_box(bm_dock, lb, 16.0, 5.0, center=(cx, cy, -0.5), rot_z=ang)
        bm_box(bm_cyan, lb,  5.8, 1.0, center=(cx, cy,  2.3), rot_z=ang)

    objs.append(finalize_obj(bm_floor, "SM_CityBase_Obsidian_Gold_Floors", mats["obsidian_floor"], root_col, 8.0))
    objs.append(finalize_obj(bm_stone, "SM_CityBase_Imperial_Stone_Masonry", mats["imperial_stone"], root_col, 10.0))
    objs.append(finalize_obj(bm_gold,  "SM_CityBase_Antique_Gold_Trims", mats["gold_trim"], root_col, 6.0))
    objs.append(finalize_obj(bm_cyan,  "SM_CityBase_Cyan_Energy_Canals", mats["cyan_crystal"], root_col, 10.0))
    objs.append(finalize_obj(bm_dock,  "SM_CityBase_Imperial_Docks_Metal", mats["dock_metal"], root_col, 8.0))
    return objs


# ==============================================================================
# 6. EXPORT UNITY-ALIGNED FBX (NORTH=+Y BLENDER -> NORTH=+Z UNITY, EAST=+X UNITY)
# ==============================================================================
def export_collection_to_unity_fbx(objs, out_fbx_path):
    bpy.ops.object.select_all(action='DESELECT')
    rot180 = Matrix.Rotation(math.pi, 4, 'Z')
    inv180 = Matrix.Rotation(-math.pi, 4, 'Z')
    for o in objs:
        o.matrix_world = rot180 @ o.matrix_world
        o.select_set(True)
    bpy.context.view_layer.update()

    bpy.ops.export_scene.fbx(
        filepath=out_fbx_path,
        use_selection=True,
        object_types={'MESH'},
        bake_space_transform=True,
        apply_scale_options='FBX_SCALE_ALL',
        mesh_smooth_type='FACE',
        add_leaf_bones=False,
        path_mode='STRIP',
        embed_textures=False,
    )

    for o in objs:
        o.matrix_world = inv180 @ o.matrix_world
        o.select_set(False)
    bpy.context.view_layer.update()

    mb = os.path.getsize(out_fbx_path) / (1024.0 * 1024.0)
    tris = sum(len(o.data.polygons) * 2 for o in objs if o.type == 'MESH')
    print(f"  [FBX] {os.path.basename(out_fbx_path)} -> {mb:.2f} MB (~{tris:,} tris)", flush=True)


# ==============================================================================
# 7. CYCLES VISUAL VERIFICATION RENDERS (TOP-DOWN STAR + HIGH ORBITAL + STREET)
# ==============================================================================
def render_previews(col_orbital, col_city):
    scene = bpy.context.scene
    scene.render.engine = 'CYCLES'
    scene.cycles.device = 'CPU'
    scene.cycles.samples = 16
    scene.cycles.use_denoising = False
    scene.cycles.max_bounces = 2
    scene.render.resolution_x = 960
    scene.render.resolution_y = 540
    scene.render.image_settings.file_format = 'PNG'

    world = bpy.data.worlds.new("World_AureaNexo_Verify")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs[0].default_value = (0.012, 0.018, 0.036, 1.0)
        bg.inputs[1].default_value = 0.9

    sun_d = bpy.data.lights.new("Sun_Verify", type='SUN')
    sun_d.energy = 4.2
    sun_d.color = (1.0, 0.94, 0.84)
    sun_o = bpy.data.objects.new("Sun_Verify", sun_d)
    sun_o.rotation_euler = (math.radians(48), math.radians(16), math.radians(-35))
    scene.collection.objects.link(sun_o)

    cam_d = bpy.data.cameras.new("Cam_Verify")
    cam_d.lens = 28.0
    cam_d.clip_end = 5000.0
    cam_o = bpy.data.objects.new("Cam_Verify", cam_d)
    scene.collection.objects.link(cam_o)
    scene.camera = cam_o

    def shoot(path, pos, tgt, lens=28.0, rx=960, ry=540):
        scene.render.resolution_x = rx
        scene.render.resolution_y = ry
        cam_d.lens = lens
        cam_o.location = Vector(pos)
        cam_o.rotation_euler = (Vector(tgt) - Vector(pos)).to_track_quat('-Z', 'Y').to_euler()
        scene.render.filepath = path
        bpy.ops.render.render(write_still=True)
        print(f"  [RENDER] {os.path.basename(path)}", flush=True)

    # 1. Playable City Base — STRAIGHT TOP-DOWN AERIAL VIEW (verifying Grand Circle + 8-Pointed Star Streets!)
    col_orbital.hide_render = True
    col_city.hide_render = False
    shoot(os.path.join(VERIFY_OUT, "00_playable_city_star_topdown.png"), (0.0, -18.0, 560.0), (0.0, 0.0, 0.0), 26.0, 800, 800)
    shoot(os.path.join(VERIFY_OUT, "01_playable_city_star_34.png"), (0.0, -420.0, 320.0), (0.0, 0.0, 0.0), 28.0, 960, 540)

    # 2. Vista Cósmica Orbital Macro — HIGH AERIAL VIEW
    col_city.hide_render = True
    col_orbital.hide_render = False
    shoot(os.path.join(VERIFY_OUT, "02_orbital_macro_star_topdown.png"), (0.0, -320.0, 920.0), (0.0, 0.0, 0.0), 26.0, 960, 540)

    col_orbital.hide_render = False
    col_city.hide_render = False


def main():
    print("=== BUILDING ÁUREA-NEXO v2 (GRAND CIRCULAR 8-POINTED STAR METROPOLIS) ===", flush=True)
    tex_paths = prepare_all_textures()
    clear_scene()
    mats, manifest_items = init_materials(tex_paths)

    col_orbital = make_collection("00_AureaNexo_Orbital_VistaCosmica")
    col_city = make_collection("01_AureaNexo_Playable_CityBase")

    orbital_objs = build_orbital_macro(mats, col_orbital)
    city_objs = build_playable_city_base(mats, col_city)

    export_collection_to_unity_fbx(orbital_objs, os.path.join(MODEL_OUT, "aurea_nexo_orbital_macro.fbx"))
    export_collection_to_unity_fbx(city_objs, os.path.join(MODEL_OUT, "aurea_nexo_city_base.fbx"))

    for key in ("aurea_nexo_orbital_macro", "aurea_nexo_city_base"):
        mf_path = os.path.join(TEX_OUT, f"{key}_materials.json")
        with open(mf_path, "w", encoding="utf-8") as f:
            json.dump({"roomKey": key, "materialCount": len(manifest_items), "items": manifest_items}, f, indent=2)
        print(f"  [MANIFEST] {os.path.basename(mf_path)} ({len(manifest_items)} materials)", flush=True)

    bpy.ops.wm.save_as_mainfile(filepath=BLEND_OUT)
    print(f"  [BLEND] {BLEND_OUT}", flush=True)

    render_previews(col_orbital, col_city)
    print("=== ÁUREA-NEXO v2 BUILD COMPLETE ===", flush=True)


if __name__ == "__main__":
    main()
