"""
Planet Discover — Áurea-Nexo Master World Builder (Blender 4.0+ -> Unity 6 URP)
Generates:
  1) All 6 Master Seamless PBR Textures (+ Normal & Emissive maps) in:
       Game/Assets/Resources/Textures/AureaNexo/
     plus Loading Screen banner:
       Game/Assets/Resources/Textures/UI/Loading/loading_aurea_nexo.png
  2) Vista Cósmica / Orbital Macro Base Mesh (exact 00_Mapa_Geral_Orbital spec, R=500m):
       Game/Assets/Resources/Models/AureaNexo/aurea_nexo_orbital_macro.fbx
       Game/Assets/Resources/Textures/AureaNexo/aurea_nexo_orbital_macro_materials.json
  3) Playable Player-Scale City Base Mesh (walkable 5-district hub + canals + bridges + outer rings):
       Game/Assets/Resources/Models/AureaNexo/aurea_nexo_city_base.fbx
       Game/Assets/Resources/Textures/AureaNexo/aurea_nexo_city_base_materials.json
  4) Editable Blender source scene:
       BlenderSource/AureaNexo/aurea_nexo_base_world.blend
  5) 4 Cycles visual verification renders in the conversation artifacts folder.

Note on Drop-In 3D Assets:
  Neither FBX bakes the user's future buildings, ships, technologies, or NPCs — those live in
  clean Drop-In Sockets managed by AureaNexoAssetSlotLoader (Unity) so dropping any .fbx/.glb into
  Game/Assets/Resources/Models/AureaNexo/{Macro,Buildings,Ships,Tech,NPCs,Props}/ auto-swaps immediately!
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
VERIFY_OUT = os.path.join(ART_DIR, "scratch/aurea_renders")

for d in (TEX_OUT, LOAD_OUT, MODEL_OUT, os.path.dirname(BLEND_OUT), VERIFY_OUT):
    os.makedirs(d, exist_ok=True)
for sub in ("Macro", "Buildings", "Ships", "Tech", "NPCs", "Props"):
    os.makedirs(os.path.join(MODEL_OUT, sub), exist_ok=True)


# ==============================================================================
# 1. PROCESS 6 SEAMLESS MASTER PBR TEXTURES (+ NORMAL & EMISSIVE) & LOADING ART
# ==============================================================================
def find_art(prefix):
    files = sorted(glob.glob(os.path.join(ART_DIR, f"{prefix}_*.jpg")) +
                   glob.glob(os.path.join(ART_DIR, f"{prefix}_*.png")))
    assert files, f"Missing generated art: {prefix}"
    return files[-1]

def save_pbr_set(src_path, base_name, size=1024, normal_strength=3.6, make_emissive=False, emissive_boost=1.0):
    im = Image.open(src_path).convert("RGB").resize((size, size), Image.Resampling.LANCZOS)
    albedo_path = os.path.join(TEX_OUT, f"{base_name}.png")
    im.save(albedo_path, optimize=True)

    # Derive crisp tangent-space Sobel normal map with periodic wrap for seamless tiling
    rgb = np.asarray(im, dtype=np.float32) / 255.0
    h = 0.299 * rgb[..., 0] + 0.587 * rgb[..., 1] + 0.114 * rgb[..., 2]
    h_soft = np.asarray(Image.fromarray((h * 255).astype(np.uint8), "L").filter(ImageFilter.GaussianBlur(1.1)), np.float32) / 255.0
    h_mix = 0.65 * h + 0.35 * h_soft

    gx = (np.roll(h_mix, -1, axis=1) - np.roll(h_mix, 1, axis=1)) * 0.5
    gy = (np.roll(h_mix, -1, axis=0) - np.roll(h_mix, 1, axis=0)) * 0.5
    nx = -gx * normal_strength
    ny = gy * normal_strength
    nz = np.ones_like(h_mix)
    inv = 1.0 / np.sqrt(nx * nx + ny * ny + nz * nz + 1e-8)
    nrgb = np.stack([(nx * inv) * 0.5 + 0.5, (ny * inv) * 0.5 + 0.5, (nz * inv) * 0.5 + 0.5], axis=-1)
    normal_path = os.path.join(TEX_OUT, f"{base_name}_normal.png")
    Image.fromarray(np.clip(nrgb * 255.0, 0, 255).astype(np.uint8), "RGB").save(normal_path, optimize=True)

    em_path = None
    if make_emissive:
        # Boost luminous cyan/violet veins while keeping dark gold/stone ribs non-emissive
        lum = np.max(rgb, axis=-1)
        sat = lum - np.min(rgb, axis=-1)
        mask = np.clip((lum - 0.22) * 1.45, 0.0, 1.0) * np.clip((sat - 0.08) * 2.2 + 0.35, 0.0, 1.0)
        em = np.clip(rgb * mask[..., None] * emissive_boost, 0.0, 1.0)
        em_path = os.path.join(TEX_OUT, f"{base_name}_emissive.png")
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
        assert os.path.exists(src), f"Missing source texture: {src}"
        a, n, e = save_pbr_set(src, name, 1024, nstr, mk_em, em_b)
        paths[name] = (a, n, e)
        print(f"  [TEX] {name} (albedo+normal{'+emissive' if e else ''})", flush=True)

    # Export official 16:9 Loading Screen Banner from image_4.png (Vista Cósmica)
    vista_src = os.path.join(UPLOAD_DIR, "image_4.png")
    if os.path.exists(vista_src):
        im = Image.open(vista_src).convert("RGB").resize((1920, 1080), Image.Resampling.LANCZOS)
        im.save(os.path.join(LOAD_OUT, "loading_aurea_nexo.png"), optimize=True)
        print("  [TEX] loading_aurea_nexo.png (1920x1080)", flush=True)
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
    bm.faces.new((vs[4], vs[5], vs[6], vs[7])) # top
    bm.faces.new((vs[0], vs[3], vs[2], vs[1])) # bot
    bm.faces.new((vs[0], vs[1], vs[5], vs[4])) # start
    bm.faces.new((vs[2], vs[3], vs[7], vs[6])) # end
    bm.faces.new((vs[1], vs[2], vs[6], vs[5])) # right
    bm.faces.new((vs[3], vs[0], vs[4], vs[7])) # left

def bm_sector_wedge(bm, r_in, r_out, ang0, ang1, canal_half_w, z_bot, z_top, segs=12):
    da_in = math.asin(min(0.85, canal_half_w / r_in))
    da_out = math.asin(min(0.85, canal_half_w / r_out))
    a_in0, a_in1 = ang0 + da_in, ang1 - da_in
    a_out0, a_out1 = ang0 + da_out, ang1 - da_out
    prof = []
    for i in range(segs + 1):
        t = i / segs
        ai = a_in0 + t * (a_in1 - a_in0)
        ao = a_out0 + t * (a_out1 - a_out0)
        ib = bm.verts.new((r_in * math.cos(ai), r_in * math.sin(ai), z_bot))
        ob = bm.verts.new((r_out * math.cos(ao), r_out * math.sin(ao), z_bot))
        ot = bm.verts.new((r_out * math.cos(ao), r_out * math.sin(ao), z_top))
        it = bm.verts.new((r_in * math.cos(ai), r_in * math.sin(ai), z_top))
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


# ==============================================================================
# 4. BUILD MODEL A: VISTA CÓSMICA / ORBITAL MACRO (EXACT 00_MAPA_GERAL_ORBITAL)
# ==============================================================================
def build_orbital_macro(mats, root_col):
    objs = []

    # Monolith & 8 elevated city sectors & cyan canals
    bm_stone = bmesh.new()
    bm_cylinder(bm_stone, 75.0, 210.0, -190.0, -70.0, segs=24)
    bm_cylinder(bm_stone, 195.0, 320.0, -70.0, -2.0, segs=48)
    step = (2.0 * math.pi) / 8.0
    for k in range(8):
        ang0 = math.radians(22.5) + k * step
        bm_sector_wedge(bm_stone, 70.0, 296.0, ang0, ang0 + step, 7.0, 0.0, 3.5, segs=12)
    bm_annulus(bm_stone, 312.0, 326.0, -4.0, 9.0, segs=96)
    # District stepped stone bases
    bm_cylinder(bm_stone, 68.0, 62.0, 3.5, 11.0, segs=16, center=(0.0, 185.0))
    bm_cylinder(bm_stone, 54.0, 50.0, 3.5, 8.5, segs=32, center=(-185.0, 0.0))
    objs.append(finalize_obj(bm_stone, "SM_Orbital_Monolith_Sectors_Walls", mats["imperial_stone"], root_col, 24.0))

    # Noble obsidian-gold floors (Central Plaza + District tops)
    bm_floor = bmesh.new()
    bm_cylinder(bm_floor, 68.0, 66.0, 0.0, 4.0, segs=64)
    bm_cylinder(bm_floor, 56.0, 52.0, 11.0, 16.0, segs=16, center=(0.0, 185.0))
    bm_cylinder(bm_floor, 48.0, 47.0, 8.5, 10.0, segs=32, center=(-185.0, 0.0))
    bm_cylinder(bm_floor, 48.0, 45.0, 3.5, 8.5, segs=8, center=(0.0, -185.0))
    objs.append(finalize_obj(bm_floor, "SM_Orbital_Plaza_And_Terraces", mats["obsidian_floor"], root_col, 12.0))

    # Cyan energy canals + Central Astral Beacon + Ring conduits
    bm_cyan = bmesh.new()
    bm_cylinder(bm_cyan, 314.0, 314.0, -2.0, 0.6, segs=96)
    bm_cylinder(bm_cyan, 16.0, 14.0, 4.0, 6.0, segs=32)
    bm_cylinder(bm_cyan, 2.6, 0.5, 6.0, 98.0, segs=16)
    for r_in, r_out in ((392.0, 418.0), (472.0, 502.0)):
        r_mid = 0.5 * (r_in + r_out)
        bm_annulus(bm_cyan, r_mid - 4.5, r_mid + 4.5, 3.2, 4.1, segs=128)
    r_start, r_end = 324.0, 518.0
    len_b, r_c = r_end - r_start, 0.5 * (r_start + r_end)
    for k in range(8):
        ang = math.radians(22.5) + k * step
        bm_box(bm_cyan, len_b, 8.0, 1.4, center=(r_c * math.cos(ang), r_c * math.sin(ang), 3.8), rot_z=ang)
    objs.append(finalize_obj(bm_cyan, "SM_Orbital_Cyan_Energy_Network", mats["cyan_crystal"], root_col, 18.0))

    # Heavy Metal Gravitational Rings, 8 Bridges & East Starport Deck
    bm_metal = bmesh.new()
    for r_in, r_out in ((392.0, 418.0), (472.0, 502.0)):
        bm_annulus(bm_metal, r_in, r_out, -4.0, 3.5, segs=128)
    for k in range(8):
        ang = math.radians(22.5) + k * step
        bm_box(bm_metal, len_b, 22.0, 6.0, center=(r_c * math.cos(ang), r_c * math.sin(ang), 0.5), rot_z=ang)
    bm_box(bm_metal, 110.0, 88.0, 5.0, center=(185.0, 0.0, 5.0))
    objs.append(finalize_obj(bm_metal, "SM_Orbital_Rings_Bridges_Starport", mats["dock_metal"], root_col, 18.0))

    # Antique Gold Imperial Trims, Armor Borders & Anchor Bastions
    bm_gold = bmesh.new()
    bm_annulus(bm_gold, 310.5, 313.0, 0.5, 9.8, segs=96)
    bm_annulus(bm_gold, 324.5, 327.5, -1.0, 10.2, segs=96)
    bm_annulus(bm_gold, 67.5, 70.5, 0.0, 4.2, segs=64)
    bm_annulus(bm_gold, 44.0, 49.0, 3.8, 4.4, segs=64)
    bm_annulus(bm_gold, 16.0, 20.0, 3.8, 5.2, segs=48)
    bm_cylinder(bm_gold, 57.5, 57.5, 10.5, 12.0, segs=16, center=(0.0, 185.0))
    bm_box(bm_gold, 112.0, 90.0, 1.5, center=(185.0, 0.0, 7.6))
    bm_cylinder(bm_gold, 49.0, 49.0, 3.5, 5.0, segs=8, center=(0.0, -185.0))
    for r_in, r_out in ((392.0, 418.0), (472.0, 502.0)):
        bm_annulus(bm_gold, r_in - 1.8, r_in + 1.2, -2.0, 4.5, segs=128)
        bm_annulus(bm_gold, r_out - 1.2, r_out + 1.8, -2.0, 4.5, segs=128)
    for k in range(8):
        ang = math.radians(22.5) + k * step
        cx, cy = r_c * math.cos(ang), r_c * math.sin(ang)
        px, py = -math.sin(ang) * 10.5, math.cos(ang) * 10.5
        bm_box(bm_gold, len_b, 2.2, 7.2, center=(cx + px, cy + py, 1.0), rot_z=ang)
        bm_box(bm_gold, len_b, 2.2, 7.2, center=(cx - px, cy - py, 1.0), rot_z=ang)
        for r_node in (405.0, 487.0):
            bm_box(bm_gold, 34.0, 32.0, 10.5, center=(r_node * math.cos(ang), r_node * math.sin(ang), 2.0), rot_z=ang)
    objs.append(finalize_obj(bm_gold, "SM_Orbital_Imperial_Gold_Trims", mats["gold_trim"], root_col, 14.0))

    return objs


# ==============================================================================
# 5. BUILD MODEL B: PLAYABLE CITY BASE (1:1 WALKABLE 5-DISTRICT HUB)
#    Exact coordinates match AureaNexoWorldData.cs!
#    Blender (+X=East, +Y=North, +Z=Up) -> Export rotated 180°Z -> Unity (+X=East, +Y=Up, +Z=North)
# ==============================================================================
def build_playable_city_base(mats, root_col):
    objs = []

    bm_floor = bmesh.new()
    bm_stone = bmesh.new()
    bm_gold  = bmesh.new()
    bm_cyan  = bmesh.new()
    bm_dock  = bmesh.new()

    # 1. SUB-CITY MONOLITH & GLOWING CYAN ENERGY CANAL FLOOR (Z = -1.6m below bridges)
    bm_cylinder(bm_stone, 42.0, 130.0, -95.0, -35.0, segs=24)
    bm_cylinder(bm_stone, 125.0, 178.0, -35.0, -2.0, segs=48)
    bm_cylinder(bm_cyan, 172.0, 172.0, -2.2, -1.25, segs=96)

    # 2. ÁTRIO DO SOBERANO — CENTRAL PLAZA (R=38m, walkable top Z = 0.0m)
    bm_cylinder(bm_floor, 39.0, 38.0, -2.0, 0.0, segs=64)
    bm_annulus(bm_gold, 37.6, 39.2, -1.8, 0.28, segs=64)
    bm_annulus(bm_gold, 24.0, 25.4, -0.1, 0.06, segs=64)
    bm_annulus(bm_gold, 11.5, 13.0, -0.1, 0.08, segs=48)
    # Central Sovereign Fountain Basin & Astrolabe Pedestal (R=8.5m, water Z=0.45m, pedestal top Z=1.8m)
    bm_annulus(bm_stone, 7.6, 8.6, 0.0, 0.72, segs=48)
    bm_annulus(bm_gold,  7.5, 8.7, 0.68, 0.84, segs=48)
    bm_cylinder(bm_cyan, 7.6, 7.6, 0.05, 0.50, segs=48)
    bm_cylinder(bm_stone, 3.8, 3.2, 0.0, 1.55, segs=24)
    bm_cylinder(bm_gold,  3.3, 3.0, 1.55, 1.80, segs=24)

    # 3. FOUR GRAND WALKABLE CARDINAL BRIDGES + SMOOTH RAMPS (linking Plaza R=38m <-> Districts at R=118m!)
    # Bridge specs: (dir_name, angle_rad, deck_z_end, floor_bm, width)
    bridge_defs = [
        ("N", math.radians(90.0),  4.5, bm_floor, 16.0),  # North -> Cidadela do Conclave (+4.5m)
        ("E", math.radians(0.0),   1.5, bm_dock,  16.0),  # East  -> Docas Imperiais & Bolsa (+1.5m)
        ("W", math.radians(180.0), 2.5, bm_floor, 16.0),  # West  -> Liceu Astral (+2.5m)
        ("S", math.radians(270.0), 2.5, bm_floor, 16.0),  # South -> Câmara dos Contratos (+2.5m)
    ]
    for dname, ang, z_end, deck_bm, bw in bridge_defs:
        # Flat bridge over inner canal: R=37..66 (Z=0.0m)
        r_mid1 = 51.5
        bm_box(deck_bm, 29.0, bw, 1.4, center=(r_mid1 * math.cos(ang), r_mid1 * math.sin(ang), -0.7), rot_z=ang)
        # Side gold parapets on flat bridge
        for side in (-1.0, 1.0):
            px = -math.sin(ang) * (bw * 0.5 + 0.55) * side
            py =  math.cos(ang) * (bw * 0.5 + 0.55) * side
            bm_box(bm_stone, 29.0, 1.1, 1.15, center=(r_mid1 * math.cos(ang) + px, r_mid1 * math.sin(ang) + py, 0.45), rot_z=ang)
            bm_box(bm_gold,  29.2, 1.25, 0.24, center=(r_mid1 * math.cos(ang) + px, r_mid1 * math.sin(ang) + py, 1.08), rot_z=ang)

        # Smooth ascending monumental stair-ramp: R=66..88 (Z=0.0m -> z_end)
        r_mid2 = 77.0
        bm_ramp(deck_bm, bw, 22.0, 0.0, z_end, 1.6,
                center_xy=(r_mid2 * math.cos(ang), r_mid2 * math.sin(ang)), rot_z=ang - math.pi * 0.5)
        for side in (-1.0, 1.0):
            px = -math.sin(ang) * (bw * 0.5 + 0.65) * side
            py =  math.cos(ang) * (bw * 0.5 + 0.65) * side
            bm_ramp(bm_gold, 1.3, 22.0, 1.0, z_end + 1.0, 1.2,
                    center_xy=(r_mid2 * math.cos(ang) + px, r_mid2 * math.sin(ang) + py), rot_z=ang - math.pi * 0.5)

    # 4. CIRCULAR PROMENADE RING CONNECTING ALL 4 OUTER DISTRICTS & 8 SECTORS (R=112..124, Z=1.5m with ramps? Keep outer ring walkable at R=52..62 around Plaza at Z=0.0m + scenic outer wall at R=164..176!)
    # Walkable Scenic Inner Ring Walk around Central Plaza Canal (R=56..64 at Z=0.0m) so players can stroll 360° around the glowing canals!
    bm_annulus(bm_floor, 55.0, 64.0, -1.3, 0.0, segs=96)
    bm_annulus(bm_gold,  54.5, 55.3, -0.5, 0.95, segs=96)
    bm_annulus(bm_gold,  63.7, 64.5, -0.5, 0.95, segs=96)

    # 5. SETOR NORTE (0, +118): CIDADELA DO CONCLAVE DAS TRÊS COROAS (Z = +4.5m courtyard, +6.0m Citadel plinth)
    bm_cylinder(bm_stone, 42.0, 39.5, -2.0, 4.2, segs=16, center=(0.0, 118.0))
    bm_cylinder(bm_floor, 39.2, 38.8, 4.2, 4.5, segs=16, center=(0.0, 118.0))
    bm_annulus(bm_gold,   37.8, 39.6, 4.3, 5.45, segs=16, center=(0.0, 118.0))
    # Raised Citadel foundation (Z=+6.0m) in North half of courtyard
    bm_cylinder(bm_stone, 22.0, 21.0, 4.5, 5.8, segs=12, center=(0.0, 132.0))
    bm_cylinder(bm_floor, 20.8, 20.5, 5.8, 6.0, segs=12, center=(0.0, 132.0))
    bm_ramp(bm_floor, 12.0, 6.0, 4.5, 6.0, 0.9, center_xy=(0.0, 108.5), rot_z=0.0)

    # 6. SETOR LESTE (+118, 0): DOCAS IMPERIAIS & BOLSA PRISMÁTICA (Z = +1.5m heavy metal starport deck!)
    bm_box(bm_stone, 72.0, 74.0, 3.2, center=(122.0, 0.0, -0.35))
    bm_box(bm_gold,  72.6, 74.6, 0.35, center=(122.0, 0.0, 1.24))
    bm_box(bm_dock,  70.0, 72.0, 0.55, center=(122.0, 0.0, 1.23))
    # 3 Projecting Docking Piers jutting East over Space Void for Docked Merchant Frigates!
    for py in (-22.0, 0.0, 22.0):
        bm_box(bm_dock, 28.0, 10.5, 1.6, center=(168.0, py, 0.70))
        bm_box(bm_cyan, 26.0, 2.2, 0.22, center=(168.0, py, 1.52))
        bm_box(bm_gold, 28.2, 0.9, 0.95, center=(168.0, py - 5.1, 1.92))
        bm_box(bm_gold, 28.2, 0.9, 0.95, center=(168.0, py + 5.1, 1.92))
    # Raised Prismatic Exchange Market Terrace on West side of Dock deck (Z=+2.3m)
    bm_box(bm_floor, 24.0, 42.0, 0.8, center=(102.0, 0.0, 1.90))
    bm_ramp(bm_floor, 10.0, 4.0, 1.5, 2.3, 0.5, center_xy=(116.0, 0.0), rot_z=math.radians(90.0))

    # 7. SETOR OESTE (-118, 0): LICEU ASTRAL & ARQUIVO VIVO (Z = +2.5m circular obsidian-gold rotunda + Cosmic Observatory!)
    bm_cylinder(bm_stone, 40.0, 38.0, -2.0, 2.2, segs=32, center=(-118.0, 0.0))
    bm_cylinder(bm_floor, 37.8, 37.5, 2.2, 2.5, segs=32, center=(-118.0, 0.0))
    # Concentric scholar amphitheater step rings + glowing central Celestial Sphere plinth!
    bm_annulus(bm_stone, 22.0, 34.0, 2.5, 3.05, segs=32, center=(-118.0, 0.0))
    bm_annulus(bm_gold,  21.8, 22.4, 2.5, 3.12, segs=32, center=(-118.0, 0.0))
    bm_cylinder(bm_gold,  7.2, 6.8, 2.5, 2.95, segs=32, center=(-118.0, 0.0))
    bm_cylinder(bm_cyan,  5.6, 5.4, 2.55, 3.05, segs=32, center=(-118.0, 0.0))
    # Open Cosmic Observatory Balcony facing West!
    bm_box(bm_floor, 18.0, 24.0, 1.2, center=(-162.0, 0.0, 1.90))
    bm_box(bm_gold,  18.6, 24.6, 0.25, center=(-162.0, 0.0, 2.34))
    # West Observatory balustrade (low waist-high gold railing so the cosmic starfield view is 100% unobstructed!)
    bm_box(bm_gold, 0.8, 24.4, 1.05, center=(-170.8, 0.0, 3.02))

    # 8. SETOR SUL (0, -118): CÂMARA DOS CONTRATOS & DIPLOMACIA (Z = +2.5m octagonal fortress terrace)
    bm_cylinder(bm_stone, 38.0, 36.0, -2.0, 2.2, segs=8, center=(0.0, -118.0), rot_offset=math.pi / 8.0)
    bm_cylinder(bm_floor, 35.8, 35.5, 2.2, 2.5, segs=8, center=(0.0, -118.0), rot_offset=math.pi / 8.0)
    bm_annulus(bm_gold,   34.6, 36.2, 2.3, 3.45, segs=8, center=(0.0, -118.0))
    bm_cylinder(bm_gold,  10.5, 10.0, 2.5, 2.85, segs=8, center=(0.0, -118.0), rot_offset=math.pi / 8.0)

    # 9. SCENIC PERIMETER BASTION WALL, 8 OBELISK PLINTHS (offset 22.5° clear of cardinal piers!) & OUTER GRAVITATIONAL RINGS
    bm_annulus(bm_stone, 168.0, 178.0, -4.0, 4.5, segs=96)
    bm_annulus(bm_gold,  167.2, 169.0,  0.0, 5.1, segs=96)
    for k in range(8):
        ang = math.radians(22.5 + k * 45.0)
        ox, oy = 158.0 * math.cos(ang), 158.0 * math.sin(ang)
        bm_cylinder(bm_stone, 7.5, 6.5, -2.0, 3.2, segs=8, center=(ox, oy))
        bm_cylinder(bm_gold,  6.7, 6.7,  3.0, 3.5, segs=8, center=(ox, oy))

    # Outer Gravitational Rings framing the Cosmic Horizon around the city!
    for r_in, r_out in ((245.0, 268.0), (318.0, 346.0)):
        bm_annulus(bm_dock, r_in, r_out, -4.0, 2.8, segs=128)
        bm_annulus(bm_gold, r_in - 1.5, r_in + 1.0, -2.0, 3.6, segs=128)
        bm_annulus(bm_gold, r_out - 1.0, r_out + 1.5, -2.0, 3.6, segs=128)
        r_mid = 0.5 * (r_in + r_out)
        bm_annulus(bm_cyan, r_mid - 3.5, r_mid + 3.5, 2.5, 3.3, segs=128)

    step = (2.0 * math.pi) / 8.0
    r_s, r_e = 176.0, 358.0
    lb, rc = r_e - r_s, 0.5 * (r_s + r_e)
    for k in range(8):
        ang = math.radians(22.5) + k * step
        cx, cy = rc * math.cos(ang), rc * math.sin(ang)
        bm_box(bm_dock, lb, 16.0, 5.0, center=(cx, cy, -0.5), rot_z=ang)
        bm_box(bm_cyan, lb, 5.5, 1.0, center=(cx, cy, 2.3), rot_z=ang)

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
    # Rotate 180 deg around Z around origin so bake_space_transform maps Blender(x,y,z) -> Unity(x, z, y)!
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

    # Restore exact Blender North=+Y orientation for editable .blend & renders
    for o in objs:
        o.matrix_world = inv180 @ o.matrix_world
        o.select_set(False)
    bpy.context.view_layer.update()

    mb = os.path.getsize(out_fbx_path) / (1024.0 * 1024.0)
    tris = sum(len(o.data.polygons) * 2 for o in objs if o.type == 'MESH')
    print(f"  [FBX] {os.path.basename(out_fbx_path)} -> {mb:.2f} MB (~{tris:,} tris)", flush=True)


# ==============================================================================
# 7. CYCLES VISUAL VERIFICATION RENDERS
# ==============================================================================
def render_previews(col_orbital, col_city, mats):
    scene = bpy.context.scene
    scene.render.engine = 'CYCLES'
    scene.cycles.device = 'CPU'
    scene.cycles.samples = 24
    scene.cycles.use_denoising = False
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

    def shoot(path, pos, tgt, lens=28.0):
        cam_d.lens = lens
        cam_o.location = Vector(pos)
        cam_o.rotation_euler = (Vector(tgt) - Vector(pos)).to_track_quat('-Z', 'Y').to_euler()
        scene.render.filepath = path
        bpy.ops.render.render(write_still=True)
        print(f"  [RENDER] {os.path.basename(path)}", flush=True)

    # 1. Vista Cósmica (Orbital Macro Base)
    col_city.hide_render = True
    col_orbital.hide_render = False
    shoot(os.path.join(VERIFY_OUT, "01_vista_cosmica_orbital.png"), (0.0, -760.0, 490.0), (0.0, 20.0, 0.0), 28.0)

    # 2. Playable City Base Views (Átrio, Docas, Liceu)
    col_orbital.hide_render = True
    col_city.hide_render = False
    shoot(os.path.join(VERIFY_OUT, "02_atrio_do_soberano.png"), (0.0, -52.0, 22.0), (0.0, 24.0, 2.0), 26.0)
    shoot(os.path.join(VERIFY_OUT, "03_docas_imperiais_bolsa.png"), (82.0, -58.0, 26.0), (132.0, 0.0, 2.0), 26.0)
    shoot(os.path.join(VERIFY_OUT, "04_liceu_astral_observatorio.png"), (-78.0, -52.0, 26.0), (-124.0, 0.0, 3.0), 26.0)

    col_orbital.hide_render = False
    col_city.hide_render = False


def main():
    print("=== BUILDING ÁUREA-NEXO MASTER TEXTURES & BASE WORLDS ===", flush=True)
    tex_paths = prepare_all_textures()
    clear_scene()
    mats, manifest_items = init_materials(tex_paths)

    col_orbital = make_collection("00_AureaNexo_Orbital_VistaCosmica")
    col_city = make_collection("01_AureaNexo_Playable_CityBase")

    orbital_objs = build_orbital_macro(mats, col_orbital)
    city_objs = build_playable_city_base(mats, col_city)

    # Export both Unity FBXs & PBR manifests
    export_collection_to_unity_fbx(orbital_objs, os.path.join(MODEL_OUT, "aurea_nexo_orbital_macro.fbx"))
    export_collection_to_unity_fbx(city_objs, os.path.join(MODEL_OUT, "aurea_nexo_city_base.fbx"))

    for key in ("aurea_nexo_orbital_macro", "aurea_nexo_city_base"):
        mf_path = os.path.join(TEX_OUT, f"{key}_materials.json")
        with open(mf_path, "w", encoding="utf-8") as f:
            json.dump({"roomKey": key, "materialCount": len(manifest_items), "items": manifest_items}, f, indent=2)
        print(f"  [MANIFEST] {os.path.basename(mf_path)} ({len(manifest_items)} materials)", flush=True)

    # Save editable .blend
    bpy.ops.wm.save_as_mainfile(filepath=BLEND_OUT)
    print(f"  [BLEND] {BLEND_OUT}", flush=True)

    # Visual verification renders
    render_previews(col_orbital, col_city, mats)
    print("=== ÁUREA-NEXO BUILD COMPLETE ===", flush=True)


if __name__ == "__main__":
    main()
