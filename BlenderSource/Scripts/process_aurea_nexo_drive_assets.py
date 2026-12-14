"""
Planet Discover — Áurea-Nexo Complete 3D Asset Pipeline (57 Unique Drive Models + 5 Macro Orbital Models)
Converts ALL 57 unique 3D models from the user's Áurea-Nexo Google Drive pack into optimized,
Unity 6 URP-ready .fbx files + extracted 1K/512px PBR textures (_albedo.jpg, _normal.png, _emissive.jpg)
+ master PBR manifest (Game/Assets/Resources/Textures/AureaNexo/aurea_nexo_assets_materials.json)
+ globally unique Unity .meta files.

Usage:
  python3 BlenderSource/Scripts/process_aurea_nexo_drive_assets.py
"""
import os
import sys
import json
import uuid
import subprocess
from pathlib import Path

REPO = "/home/antigravity/maykecorrea/PlanetExplorer"
DRIVE_BASE = "/home/antigravity/.gemini/jetski/brain/v1/default/jetski_remote_agents_3p_devbox/983b108c-e908-451b-a069-fa2ba65ec636/scratch/aurea_drive"
MODEL_ROOT = os.path.join(REPO, "Game/Assets/Resources/Models/AureaNexo")
TEX_ASSETS_ROOT = os.path.join(REPO, "Game/Assets/Resources/Textures/AureaNexo/Assets")
MANIFEST_PATH = os.path.join(REPO, "Game/Assets/Resources/Textures/AureaNexo/aurea_nexo_assets_materials.json")
META_DIR = os.path.join(REPO, "Game/Assets")

# (src_file_name_in_inventory, subfolder, out_asset_name, target_axis, target_meters, max_tris, tex_size, special_mode, extra_yaw_deg)
# target_axis: 'Z' = height, 'Y' = depth/length, 'X' = width, 'MAX' = max horizontal/vertical dim
# special_mode: None | 'split_citadel_left' | 'keep_archive_front'
ASSET_SPECS = [
    # ==================== BUILDINGS (8 unique real buildings) ====================
    ("cidadela suprema do conclave.zip", "Buildings", "building_conclave_citadel_north",   "Z", 54.0, 16000, 1024, "split_citadel_left", 0.0),
    ("contrução predio.glb",             "Buildings", "building_astral_lyceum_rotunda_dome","X", 36.0, 14000, 1024, "keep_archive_front", 0.0),
    ("predio.glb",                       "Buildings", "building_chamber_of_contracts_hall", "X", 28.0, 14000, 1024, None, 0.0),
    ("cnatrução5.zip",                   "Buildings", "building_hydro_aether_forge",        "X", 26.0, 14000, 1024, None, 0.0),
    ("CARPA2.zip",                       "Buildings", "building_cosmic_apothecary_house1",  "Z", 18.0, 12000, 1024, None, 0.0),
    ("CASA 2.zip",                       "Buildings", "building_noble_spire_house2",        "Z", 22.0, 12000, 1024, None, 0.0),
    ("Casa Tipo 3.zip",                  "Buildings", "building_imperial_mansion_house3",   "Z", 24.0, 14000, 1024, None, 0.0),
    ("agentic_07a0965f-1b4e-48bd-bdc4-07cf14603cd8_0020_20.glb", "Buildings", "building_imperial_market_stall", "Z", 5.2, 8000, 512, None, 0.0),

    # ==================== DOORS & FUNCTIONAL ENTRANCES (4 real 3D portals/doors) ====================
    ("agentic_07a0965f-1b4e-48bd-bdc4-07cf14603cd8_0004_4.glb", "Architecture", "door_cosmic_portal_arch",   "Z", 6.2, 7000, 512, None, 0.0),
    ("porta dupla.glb",                  "Architecture", "door_imperial_double_gate",        "Z", 5.8, 7000, 512, None, 0.0),
    ("porta.glb",                        "Architecture", "door_gothic_arched_portal",        "Z", 5.6, 6000, 512, None, 0.0),
    ("porta 2.glb",                      "Architecture", "door_stained_glass_arch",          "Z", 5.4, 6000, 512, None, 0.0),

    # ==================== MODULAR ARCHITECTURE KIT (17 real 3D pieces) ====================
    ("ponte 3.glb",                      "Architecture", "arch_bridge_ornate",               "X", 16.0, 7000, 512, None, 0.0),
    ("ponte.glb",                        "Architecture", "arch_bridge_tunnel",               "X", 10.0, 4000, 512, None, 0.0),
    ("ponte2.glb",                       "Architecture", "arch_bridge_vault_gate",           "X", 16.5, 7000, 512, None, 0.0),
    ("escadas.glb",                      "Architecture", "arch_stairs_grand",                "X", 8.0,  6000, 512, None, 0.0),
    ("rampa.glb",                        "Architecture", "arch_ramp_gold_rail",              "Y", 8.5,  6000, 512, None, 0.0),
    ("agentic_07a0965f-1b4e-48bd-bdc4-07cf14603cd8_0019_19.glb", "Architecture", "arch_floating_crystal_steps", "Y", 7.0, 6000, 512, None, 0.0),
    ("parede de pedra.glb",              "Architecture", "arch_wall_straight",               "X", 12.0, 6000, 512, None, 0.0),
    ("parede com curva.glb",             "Architecture", "arch_wall_corner",                 "Z", 6.5,  5000, 512, None, 0.0),
    ("parede com elemento.glb",          "Architecture", "arch_wall_bay_window",             "X", 10.0, 4000, 512, None, 0.0),
    ("pilar.glb",                        "Architecture", "arch_pillar_corinthian",           "Z", 9.0,  6000, 512, None, 0.0),
    ("elemento da cidade.glb",           "Architecture", "arch_flying_buttress",             "Z", 10.0, 3500, 512, None, 0.0),
    ("dutos com canos.glb",              "Architecture", "arch_duct_pipes_wall",             "X", 9.0,  6000, 512, None, 0.0),
    ("dutos.glb",                        "Architecture", "arch_duct_outfall_wall",           "X", 10.0, 3000, 512, None, 0.0),
    ("chão 2.glb",                       "Architecture", "arch_floor_star_inlay",            "X", 10.0, 3000, 512, None, 0.0),
    ("chão 3.glb",                       "Architecture", "arch_floor_curb_grate",            "X", 10.0, 2500, 512, None, 0.0),
    ("chão.glb",                         "Architecture", "arch_floor_corner_sidewalk",       "X", 10.0, 2500, 512, None, 0.0),
    ("agentic_5a9ed3a9-712e-400a-a9d8-9975def3af6b_0019_19.glb", "Architecture", "arch_floor_bridge_grate", "X", 10.0, 2500, 512, None, 0.0),

    # ==================== SHIPS (2 real starships) ====================
    ("5. Fragata Mercante Imperial.zip", "Ships", "ship_imperial_merchant_frigate",          "Y", 34.0, 12000, 1024, None, 0.0),
    ("nave 1.glb",                       "Ships", "ship_imperial_cargo_freighter",           "Y", 18.0,  6500,  512, None, 0.0),

    # ==================== HOVER VEHICLES (3 real imperial vehicles) ====================
    ("carro 2.zip",                      "Vehicles", "vehicle_diplomatic_gondola",           "Y", 6.2,  8500, 512, None, 0.0),
    ("carro 3.zip",                      "Vehicles", "vehicle_crystal_cargo_hauler",         "Y", 7.4,  8500, 512, None, 0.0),
    ("nave 2.zip",                       "Vehicles", "vehicle_imperial_transit_shuttle",     "Y", 9.0,  9000, 512, None, 0.0),

    # ==================== TECH & MONUMENTS (7 real devices) ====================
    ("FONTE CENTRAL CRYSTAL 1.glb",      "Tech", "tech_sovereign_astrolabe_monument",        "Z", 16.5, 16000, 1024, None, 0.0),
    ("agentic_07a0965f-1b4e-48bd-bdc4-07cf14603cd8_0011_11.glb", "Tech", "tech_lyceum_celestial_armillary_sphere", "Z", 9.5, 7000, 512, None, 0.0),
    ("agentic_07a0965f-1b4e-48bd-bdc4-07cf14603cd8_0000_0.glb",  "Tech", "tech_astral_brass_telescope",            "Z", 3.6, 6500, 512, None, 0.0),
    ("agentic_07a0965f-1b4e-48bd-bdc4-07cf14603cd8_0009_9.glb",  "Tech", "tech_prismatic_exchange_holo_pillar",    "Z", 2.4, 6500, 512, None, 0.0),
    ("agentic_07a0965f-1b4e-48bd-bdc4-07cf14603cd8_0017_17.glb", "Tech", "tech_lyceum_holographic_study_desk",     "Z", 2.1, 6000, 512, None, 0.0),
    ("agentic_07a0965f-1b4e-48bd-bdc4-07cf14603cd8_0016_16.glb", "Tech", "tech_crystal_energy_cargo_container",    "X", 3.6, 7500, 512, None, 0.0),
    ("agentic_07a0965f-1b4e-48bd-bdc4-07cf14603cd8_0010_10.glb", "Tech", "tech_astral_fast_travel_beacon",         "X", 4.6, 7000, 512, None, 0.0),

    # ==================== NPCS (2 real high-detail characters) ====================
    ("Elite elven noble diplomat character..zip", "NPCs", "npc_elven_noble_diplomat",        "Z", 1.88, 10000, 1024, None, 0.0),
    ("erudito.zip",                               "NPCs", "npc_cosmic_imperial_scholar",     "Z", 1.86, 10000, 1024, None, 0.0),

    # ==================== COSMIC FAUNA (3 real animated creatures) ====================
    ("ARAIA COSMICA.zip",                         "Fauna", "fauna_ether_manta_ray",          "X", 8.5,  7500, 512, None, 0.0),
    ("CARP.zip",                                  "Fauna", "fauna_cosmic_koi_carp",          "Y", 2.4,  6500, 512, None, 0.0),
    ("Fantastical prism imperial owl..zip",       "Fauna", "fauna_prism_imperial_owl",       "X", 3.2,  7500, 512, None, 0.0),

    # ==================== PROPS & CITY DRESSING (11 real props) ====================
    ("agentic_07a0965f-1b4e-48bd-bdc4-07cf14603cd8_0002_2.glb",     "Props", "prop_floating_cyan_crystal_obelisk", "Z", 28.0, 6500, 512, None, 0.0),
    ("agentic_07a0965f-1b4e-48bd-bdc4-07cf14603cd8_0006_6.glb",     "Props", "prop_imperial_gold_street_lamp",     "Z",  5.2, 5500, 512, None, 0.0),
    ("agentic_07a0965f-1b4e-48bd-bdc4-07cf14603cd8_0003_3.glb",     "Props", "prop_district_crystal_fountain",     "X",  6.8, 6500, 512, None, 0.0),
    ("agentic_07a0965f-1b4e-48bd-bdc4-07cf14603cd8_0005_5.glb",     "Props", "prop_imperial_crystal_bench",        "X",  3.2, 5500, 512, None, 0.0),
    ("agentic_07a0965f-1b4e-48bd-bdc4-07cf14603cd8_0007_7.glb",     "Props", "prop_winged_guardian_statue",        "Z",  6.8, 7500, 512, None, 0.0),
    ("agentic_07a0965f-1b4e-48bd-bdc4-07cf14603cd8_0001_1 (1).glb", "Props", "prop_crystal_lantern_cage",          "Z",  2.4, 5500, 512, None, 0.0),
    ("agentic_07a0965f-1b4e-48bd-bdc4-07cf14603cd8_0012_12.glb",    "Props", "prop_crystal_flora_planter",         "X",  4.2, 6500, 512, None, 0.0),
    ("agentic_07a0965f-1b4e-48bd-bdc4-07cf14603cd8_0013_13.glb",    "Props", "prop_cyan_energy_barrier",           "X",  6.0, 4000, 512, None, 0.0),
    ("agentic_07a0965f-1b4e-48bd-bdc4-07cf14603cd8_0014_14.glb",    "Props", "prop_energy_floor_grate",            "X",  4.8, 5500, 512, None, 0.0),
    ("agentic_07a0965f-1b4e-48bd-bdc4-07cf14603cd8_0015_15.glb",    "Props", "prop_crystal_street_signpost",       "Z",  3.8, 4000, 512, None, 0.0),
    ("agentic_07a0965f-1b4e-48bd-bdc4-07cf14603cd8_0018_18 (1).glb","Props", "prop_crystal_gold_balustrade",       "X",  6.5, 5500, 512, None, 0.0),

    # ==================== 5 CANONICAL MACRO ORBITAL ASSETS (Vista Cósmica / Space Flight 6-DOF) ====================
    ("cidadela suprema do conclave.zip", "Macro", "building_macro_central_citadel_conclave_gothic_gold_obsidian_giant_cyan_crystal_spire", "Z", 140.0, 5500, 512, "split_citadel_left", 0.0),
    ("contrução predio.glb",             "Macro", "building_macro_astral_lyceum_rotunda_obsidian_gold_cosmic_purple_stained_glass_dome",    "X",  84.0, 5000, 512, "keep_archive_front", 0.0),
    ("predio.glb",                       "Macro", "building_macro_imperial_trade_hall_gothic_arch_hangar_obsidian_gold_glass_roof",         "X",  64.0, 4500, 512, None, 0.0),
    ("agentic_07a0965f-1b4e-48bd-bdc4-07cf14603cd8_0002_2.glb", "Macro", "prop_macro_obelisk_pylon_obsidian_gold_frame_floating_glowing_cyan_crystal_spire", "Z", 56.0, 3000, 512, None, 0.0),
    ("5. Fragata Mercante Imperial.zip", "Macro", "vehicle_macro_imperial_merchant_frigate_spaceship_lowpoly_dark_metal_gold_trim_cyan_thrusters", "Y", 52.0, 4000, 512, None, 0.0),
]

WORKER_SCRIPT = os.path.join(DRIVE_BASE, "convert_worker.py")

WORKER_CODE = r'''
import os, sys, json, math, tempfile
import bpy, bmesh
from mathutils import Vector, Matrix

argv = sys.argv[sys.argv.index("--") + 1:]
shard_idx = int(argv[0])
num_shards = int(argv[1])
jobs_path = argv[2]
out_json_path = argv[3]

jobs = json.load(open(jobs_path, "r", encoding="utf-8"))

# Also import PIL from system site-packages AFTER glTF addon is loaded (safe, no ctypes conflict)
bpy.ops.wm.read_factory_settings(use_empty=True)

def find_linked_image(sock):
    if not sock or not sock.is_linked:
        return None
    node = sock.links[0].from_node
    if node.type == 'TEX_IMAGE' and node.image:
        return node.image
    # Walk one hop back (NormalMap / SeparateColor / Mix / HueSat)
    for inp in node.inputs:
        if inp.is_linked:
            n2 = inp.links[0].from_node
            if n2.type == 'TEX_IMAGE' and n2.image:
                return n2.image
    return None

def save_blender_image_raw(img, out_png):
    if not img:
        return False
    try:
        img.filepath_raw = out_png
        img.file_format = 'PNG'
        img.save()
        return os.path.exists(out_png) and os.path.getsize(out_png) > 100
    except Exception:
        try:
            img.save_render(out_png)
            return os.path.exists(out_png) and os.path.getsize(out_png) > 100
        except Exception:
            return False

results = []

for idx, job in enumerate(jobs):
    if idx % num_shards != shard_idx:
        continue

    bpy.ops.wm.read_factory_settings(use_empty=True)
    src_path = job["src_path"]
    out_fbx = job["out_fbx"]
    tex_dir = job["tex_dir"]
    asset_name = job["asset_name"]
    target_axis = job["target_axis"]
    target_meters = float(job["target_meters"])
    max_tris = int(job["max_tris"])
    special = job.get("special")
    extra_yaw_deg = float(job.get("extra_yaw_deg", 0.0))

    try:
        if src_path.lower().endswith((".glb", ".gltf")):
            bpy.ops.import_scene.gltf(filepath=src_path)
        elif src_path.lower().endswith(".obj"):
            bpy.ops.wm.obj_import(filepath=src_path)
        else:
            raise RuntimeError(f"Unsupported format: {src_path}")
    except Exception as ex:
        print(f"  [ERR IMPORT] {asset_name}: {ex}", flush=True)
        results.append({"asset": asset_name, "error": str(ex)})
        continue

    # Special filtering BEFORE join
    if special == "keep_archive_front":
        for o in list(bpy.data.objects):
            if o.type == 'MESH' and "Front" not in o.name:
                bpy.data.objects.remove(o, do_unlink=True)

    meshes = [o for o in bpy.data.objects if o.type == 'MESH' and len(o.data.polygons) > 0]
    if not meshes:
        results.append({"asset": asset_name, "error": "no meshes"})
        continue

    bpy.context.view_layer.update()

    # Bake matrix_world directly into each mesh's vertices and reset transform (fixes GLTF quaternions!)
    for o in meshes:
        mw = o.matrix_world.copy()
        o.parent = None
        o.data.transform(mw)
        o.matrix_world = Matrix.Identity(4)
        o.rotation_mode = 'XYZ'

    # Special Citadel X-split: keep ONLY the left (front-view) spire (x <= -0.35)
    if special == "split_citadel_left":
        for o in meshes:
            bm = bmesh.new()
            bm.from_mesh(o.data)
            del_verts = [v for v in bm.verts if v.co.x > -0.348]
            if del_verts:
                bmesh.ops.delete(bm, geom=del_verts, context='VERTS')
            bm.to_mesh(o.data)
            bm.free()
            o.data.update()

    # Join into a single clean mesh object
    bpy.ops.object.select_all(action='DESELECT')
    for o in meshes:
        o.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    if len(meshes) > 1:
        bpy.ops.object.join()
    obj = bpy.context.view_layer.objects.active
    obj.name = asset_name

    # Delete all non-mesh helper empties/lights/cameras
    for o in list(bpy.data.objects):
        if o != obj:
            bpy.data.objects.remove(o, do_unlink=True)

    # Optional extra yaw rotation (baked into verts)
    if abs(extra_yaw_deg) > 0.01:
        obj.data.transform(Matrix.Rotation(math.radians(extra_yaw_deg), 4, 'Z'))

    # Compute exact bounds, center X/Y to 0 and seat minZ = 0, then scale uniformly to target_meters
    xs = [v.co.x for v in obj.data.vertices]
    ys = [v.co.y for v in obj.data.vertices]
    zs = [v.co.z for v in obj.data.vertices]
    mnx, mxx = min(xs), max(xs)
    mny, mxy = min(ys), max(ys)
    mnz, mxz = min(zs), max(zs)
    sx, sy, sz = max(1e-5, mxx - mnx), max(1e-5, mxy - mny), max(1e-5, mxz - mnz)
    cx, cy = 0.5 * (mnx + mxx), 0.5 * (mny + mxy)

    if target_axis == "Z":
        sc = target_meters / sz
    elif target_axis == "Y":
        sc = target_meters / sy
    elif target_axis == "X":
        sc = target_meters / sx
    else:
        sc = target_meters / max(sx, sy, sz)

    t_mat = Matrix.Scale(sc, 4) @ Matrix.Translation((-cx, -cy, -mnz))
    obj.data.transform(t_mat)
    obj.data.update()

    final_size = [round(sx * sc, 2), round(sy * sc, 2), round(sz * sc, 2)]

    # Triangulate & Decimate cleanly if above poly budget (preserves UVs & materials!)
    raw_tris = sum(max(1, len(p.vertices) - 2) for p in obj.data.polygons)
    if raw_tris > 400000:
        # Fast Weld pre-pass collapses dense micro-triangles in ~1s with tiny RAM footprint (preserves UVs!)
        max_dim = max(sx * sc, sy * sc, sz * sc)
        weld_thresh = max_dim * (0.0055 if raw_tris > 1200000 else 0.0032)
        wmod = obj.modifiers.new("PreWeld", type='WELD')
        wmod.mode = 'ALL'
        wmod.merge_threshold = weld_thresh
        bpy.ops.object.modifier_apply(modifier=wmod.name)
        post_weld = sum(max(1, len(p.vertices) - 2) for p in obj.data.polygons)
        print(f"    [WELD] {asset_name}: {raw_tris:,} -> {post_weld:,} tris", flush=True)
    else:
        post_weld = raw_tris

    if post_weld > max_tris:
        ratio = max(0.01, min(0.99, float(max_tris) / float(post_weld)))
        mod = obj.modifiers.new("Decimate", type='DECIMATE')
        mod.decimate_type = 'COLLAPSE'
        mod.ratio = ratio
        mod.use_collapse_triangulate = True
        bpy.ops.object.modifier_apply(modifier=mod.name)

    final_tris = sum(max(1, len(p.vertices) - 2) for p in obj.data.polygons)

    # Smooth shading (clean normals)
    for poly in obj.data.polygons:
        poly.use_smooth = True

    # Ensure at least 1 material slot & inspect ALL materials on this asset
    if len(obj.data.materials) == 0:
        m = bpy.data.materials.new(f"MAT_{asset_name}")
        m.use_nodes = True
        obj.data.materials.append(m)

    src_dir = os.path.dirname(src_path)
    sidecar_diff = os.path.join(src_dir, "texture_diffuse.png")
    sidecar_norm = os.path.join(src_dir, "texture_normal.png")
    sidecar_emis = os.path.join(src_dir, "texture_emissive.png")

    os.makedirs(tex_dir, exist_ok=True)
    raw_tex_tmp = os.path.join(tex_dir, "_raw_tmp")
    os.makedirs(raw_tex_tmp, exist_ok=True)

    mat_records = []
    for mi, mat in enumerate(obj.data.materials):
        if mat is None:
            continue
        # Rename material uniquely per asset so Unity FBX material binding is 100% deterministic!
        orig_name = mat.name
        clean_mat_name = f"MAT_{asset_name}_{mi:02d}"
        mat.name = clean_mat_name

        base_rgba = [0.85, 0.85, 0.88, 1.0]
        metallic = 0.25
        roughness = 0.45
        em_rgb = [0.0, 0.0, 0.0]
        em_str = 0.0
        raw_albedo = ""
        raw_normal = ""
        raw_emissive = ""

        if mat.use_nodes and mat.node_tree:
            bsdf = next((n for n in mat.node_tree.nodes if n.type == 'BSDF_PRINCIPLED'), None)
            if bsdf:
                bc = bsdf.inputs.get("Base Color")
                if bc:
                    base_rgba = [round(float(c), 4) for c in bc.default_value]
                    img_a = find_linked_image(bc)
                    if img_a:
                        p_a = os.path.join(raw_tex_tmp, f"{asset_name}_{mi:02d}_albedo_raw.png")
                        if save_blender_image_raw(img_a, p_a):
                            raw_albedo = p_a
                ms = bsdf.inputs.get("Metallic")
                if ms and not ms.is_linked:
                    metallic = round(float(ms.default_value), 3)
                rs = bsdf.inputs.get("Roughness")
                if rs and not rs.is_linked:
                    roughness = round(float(rs.default_value), 3)
                ns = bsdf.inputs.get("Normal")
                if ns:
                    img_n = find_linked_image(ns)
                    if img_n:
                        p_n = os.path.join(raw_tex_tmp, f"{asset_name}_{mi:02d}_normal_raw.png")
                        if save_blender_image_raw(img_n, p_n):
                            raw_normal = p_n
                es = bsdf.inputs.get("Emission Color") or bsdf.inputs.get("Emission")
                if es:
                    em_rgb = [round(float(c), 4) for c in es.default_value[:3]]
                    img_e = find_linked_image(es)
                    if img_e:
                        p_e = os.path.join(raw_tex_tmp, f"{asset_name}_{mi:02d}_emissive_raw.png")
                        if save_blender_image_raw(img_e, p_e):
                            raw_emissive = p_e
                est = bsdf.inputs.get("Emission Strength")
                if est and not est.is_linked:
                    em_str = round(float(est.default_value), 3)

        # Fallback to sidecar textures (for OBJ zips or Tripo emissive sidecars!)
        if not raw_albedo and os.path.exists(sidecar_diff):
            raw_albedo = sidecar_diff
        if not raw_normal and os.path.exists(sidecar_norm):
            raw_normal = sidecar_norm
        if not raw_emissive and os.path.exists(sidecar_emis):
            raw_emissive = sidecar_emis

        # Procedural crystal / glowing named material boosts (e.g. FONTE CENTRAL CRYSTAL 1.glb)
        low_orig = orig_name.lower()
        if not raw_albedo and any(k in low_orig for k in ("aether", "flux", "prism", "glacial", "amethyst", "glow", "crystal", "cyan", "energy", "portal")):
            if em_str < 0.5:
                em_rgb = [base_rgba[0], base_rgba[1], base_rgba[2]]
                em_str = 1.85

        mat_records.append({
            "materialName": clean_mat_name,
            "originalName": orig_name,
            "baseColor": base_rgba,
            "metallic": metallic,
            "smoothness": round(max(0.08, min(0.95, 1.0 - roughness)), 3),
            "emissionColor": em_rgb,
            "emissionStrength": em_str,
            "rawAlbedo": raw_albedo,
            "rawNormal": raw_normal,
            "rawEmissive": raw_emissive,
            "texSize": int(job["tex_size"]),
        })

    # Export Unity FBX (native -Y front -> Unity +Z forward via bake_space_transform=True!)
    os.makedirs(os.path.dirname(out_fbx), exist_ok=True)
    bpy.ops.object.select_all(action='DESELECT')
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.export_scene.fbx(
        filepath=out_fbx,
        use_selection=True,
        object_types={'MESH'},
        bake_space_transform=True,
        apply_scale_options='FBX_SCALE_ALL',
        mesh_smooth_type='FACE',
        add_leaf_bones=False,
        path_mode='STRIP',
        embed_textures=False,
    )

    fbx_kb = round(os.path.getsize(out_fbx) / 1024.0, 1)
    print(f"  [W{shard_idx}] {asset_name}: {raw_tris:,} -> {final_tris:,} tris | {fbx_kb} KB | size={final_size} | mats={len(mat_records)}", flush=True)
    results.append({
        "asset": asset_name,
        "subfolder": job["subfolder"],
        "fbx": out_fbx,
        "fbx_kb": fbx_kb,
        "raw_tris": raw_tris,
        "final_tris": final_tris,
        "size": final_size,
        "materials": mat_records,
    })

with open(out_json_path, "w", encoding="utf-8") as f:
    json.dump(results, f, indent=2, ensure_ascii=False)
'''

def collect_existing_guids():
    guids = set()
    for root, _, files in os.walk(META_DIR):
        for fn in files:
            if fn.endswith(".meta"):
                try:
                    with open(os.path.join(root, fn), "r", encoding="utf-8", errors="ignore") as f:
                        for _ in range(5):
                            line = f.readline()
                            if line.startswith("guid:"):
                                guids.add(line.split(":", 1)[1].strip())
                                break
                except Exception:
                    pass
    return guids

def new_guid(existing):
    while True:
        g = uuid.uuid4().hex
        if g not in existing:
            existing.add(g)
            return g

def ensure_folder_meta(folder_path, existing_guids):
    meta_path = folder_path + ".meta"
    if os.path.exists(meta_path):
        return
    g = new_guid(existing_guids)
    with open(meta_path, "w", encoding="utf-8") as f:
        f.write(f"""fileFormatVersion: 2
guid: {g}
folderAsset: yes
DefaultImporter:
  externalObjects: {{}}
  userData: 
  assetBundleName: 
  assetBundleVariant: 
""")

def ensure_fbx_meta(fbx_path, existing_guids):
    meta_path = fbx_path + ".meta"
    if os.path.exists(meta_path):
        return
    # Read exact template from aurea_nexo_city_base.fbx.meta and replace guid
    tmpl_path = os.path.join(MODEL_ROOT, "aurea_nexo_city_base.fbx.meta")
    txt = open(tmpl_path, "r", encoding="utf-8").read()
    lines = txt.splitlines()
    lines[1] = f"guid: {new_guid(existing_guids)}"
    with open(meta_path, "w", encoding="utf-8") as f:
        f.write("\n".join(lines) + "\n")

def ensure_tex_meta(tex_path, is_normal, existing_guids):
    meta_path = tex_path + ".meta"
    if os.path.exists(meta_path):
        return
    tmpl_name = "tex_floor_obsidian_gold_inlay_normal.png.meta" if is_normal else "tex_floor_obsidian_gold_inlay.png.meta"
    tmpl_path = os.path.join(REPO, "Game/Assets/Resources/Textures/AureaNexo", tmpl_name)
    txt = open(tmpl_path, "r", encoding="utf-8").read()
    lines = txt.splitlines()
    lines[1] = f"guid: {new_guid(existing_guids)}"
    with open(meta_path, "w", encoding="utf-8") as f:
        f.write("\n".join(lines) + "\n")

def process_textures_and_manifest(all_results):
    import numpy as np
    from PIL import Image, ImageFilter

    os.makedirs(TEX_ASSETS_ROOT, exist_ok=True)
    manifest_assets = {}
    tex_count = 0

    for res in all_results:
        if "error" in res:
            continue
        asset = res["asset"]
        mat_entries = []
        for mi, m in enumerate(res["materials"]):
            t_sz = m["texSize"]
            suffix = "" if len(res["materials"]) == 1 else f"_{mi:02d}"
            albedo_res = ""
            normal_res = ""
            emissive_res = ""
            em_str = m["emissionStrength"]
            em_col = m["emissionColor"]

            # 1) Albedo -> JPEG quality 90 (crisp + compact!)
            ra = m.get("rawAlbedo", "")
            albedo_im = None
            if ra and os.path.exists(ra):
                albedo_im = Image.open(ra).convert("RGB")
                if max(albedo_im.size) > t_sz:
                    albedo_im = albedo_im.resize((t_sz, t_sz), Image.Resampling.LANCZOS)
                out_a = os.path.join(TEX_ASSETS_ROOT, f"{asset}{suffix}_albedo.jpg")
                albedo_im.save(out_a, format="JPEG", quality=90, optimize=True)
                albedo_res = f"Textures/AureaNexo/Assets/{asset}{suffix}_albedo"
                tex_count += 1

            # 2) Normal -> PNG (512px max for space efficiency, tangent-space normal)
            rn = m.get("rawNormal", "")
            norm_sz = min(512, t_sz)
            if rn and os.path.exists(rn):
                im_n = Image.open(rn).convert("RGB")
                if max(im_n.size) > norm_sz:
                    im_n = im_n.resize((norm_sz, norm_sz), Image.Resampling.LANCZOS)
                out_n = os.path.join(TEX_ASSETS_ROOT, f"{asset}{suffix}_normal.png")
                im_n.save(out_n, optimize=True)
                normal_res = f"Textures/AureaNexo/Assets/{asset}{suffix}_normal"
                tex_count += 1
            elif albedo_im is not None:
                # Derive subtle normal map from albedo luminance for extra surface crispness
                small = albedo_im.resize((norm_sz, norm_sz), Image.Resampling.LANCZOS)
                rgb = np.asarray(small, dtype=np.float32) / 255.0
                h = 0.299 * rgb[..., 0] + 0.587 * rgb[..., 1] + 0.114 * rgb[..., 2]
                gx = (np.roll(h, -1, axis=1) - np.roll(h, 1, axis=1)) * 0.5
                gy = (np.roll(h, -1, axis=0) - np.roll(h, 1, axis=0)) * 0.5
                nx, ny, nz = -gx * 2.4, gy * 2.4, np.ones_like(h)
                inv = 1.0 / np.sqrt(nx * nx + ny * ny + nz * nz + 1e-8)
                nrgb = np.stack([(nx * inv) * 0.5 + 0.5, (ny * inv) * 0.5 + 0.5, (nz * inv) * 0.5 + 0.5], axis=-1)
                out_n = os.path.join(TEX_ASSETS_ROOT, f"{asset}{suffix}_normal.png")
                Image.fromarray(np.clip(nrgb * 255.0, 0, 255).astype(np.uint8), "RGB").save(out_n, optimize=True)
                normal_res = f"Textures/AureaNexo/Assets/{asset}{suffix}_normal"
                tex_count += 1

            # 3) Emissive -> real sidecar/packed OR auto-detected cyan/violet crystal glow!
            re_p = m.get("rawEmissive", "")
            em_sz = min(512, t_sz)
            if re_p and os.path.exists(re_p):
                im_e = Image.open(re_p).convert("RGB")
                if max(im_e.size) > em_sz:
                    im_e = im_e.resize((em_sz, em_sz), Image.Resampling.LANCZOS)
                arr_e = np.asarray(im_e, dtype=np.float32) / 255.0
                if float(arr_e.max()) > 0.08:
                    out_e = os.path.join(TEX_ASSETS_ROOT, f"{asset}{suffix}_emissive.jpg")
                    im_e.save(out_e, format="JPEG", quality=88, optimize=True)
                    emissive_res = f"Textures/AureaNexo/Assets/{asset}{suffix}_emissive"
                    em_col = [1.0, 1.0, 1.0]
                    em_str = max(em_str, 1.85)
                    tex_count += 1
            elif albedo_im is not None and not asset.startswith("npc_"):
                # Smart selective glow extraction for bright cyan/blue/violet crystal veins!
                small = albedo_im.resize((em_sz, em_sz), Image.Resampling.LANCZOS)
                rgb = np.asarray(small, dtype=np.float32) / 255.0
                r, g, b = rgb[..., 0], rgb[..., 1], rgb[..., 2]
                # Cyan: high G & B, lower R; Violet: high B & R, lower G
                cyan_mask = np.clip((np.minimum(g, b) - r * 0.85 - 0.14) * 3.8, 0.0, 1.0)
                violet_mask = np.clip((np.minimum(b, r * 1.1) - g * 0.95 - 0.16) * 3.4, 0.0, 1.0)
                mask = np.maximum(cyan_mask, violet_mask)
                if float(mask.mean()) > 0.004 and float(mask.max()) > 0.45:
                    em_arr = np.clip(rgb * mask[..., None] * 1.35, 0.0, 1.0)
                    out_e = os.path.join(TEX_ASSETS_ROOT, f"{asset}{suffix}_emissive.jpg")
                    Image.fromarray((em_arr * 255.0).astype(np.uint8), "RGB").save(out_e, format="JPEG", quality=86, optimize=True)
                    emissive_res = f"Textures/AureaNexo/Assets/{asset}{suffix}_emissive"
                    em_col = [1.0, 1.0, 1.0]
                    em_str = max(em_str, 1.65)
                    tex_count += 1

            mat_entries.append({
                "materialName": m["materialName"],
                "originalName": m["originalName"],
                "albedo": albedo_res,
                "normal": normal_res,
                "emissive": emissive_res,
                "baseColor": m["baseColor"],
                "metallic": m["metallic"],
                "smoothness": m["smoothness"],
                "emissionColor": em_col,
                "emissionStrength": round(em_str, 3),
            })

        manifest_assets[asset] = mat_entries

    # Clean up raw tmp folder
    raw_tmp = os.path.join(TEX_ASSETS_ROOT, "_raw_tmp")
    if os.path.isdir(raw_tmp):
        import shutil
        shutil.rmtree(raw_tmp, ignore_errors=True)

    # Save flat Unity JsonUtility-friendly manifest
    flat_items = []
    for asset, mats in sorted(manifest_assets.items()):
        for m in mats:
            entry = dict(m)
            entry["assetName"] = asset
            flat_items.append(entry)

    with open(MANIFEST_PATH, "w", encoding="utf-8") as f:
        json.dump({"assetCount": len(manifest_assets), "materialCount": len(flat_items), "items": flat_items}, f, indent=2)
    print(f"Saved PBR manifest: {MANIFEST_PATH} ({len(manifest_assets)} assets, {len(flat_items)} materials, {tex_count} textures)", flush=True)

def main():
    inv = json.load(open(os.path.join(DRIVE_BASE, "inventory_3d.json"), "r", encoding="utf-8"))
    by_name = {}
    for e in inv:
        ms = e.get("models", [])
        if not ms:
            continue
        chosen = ms[0]
        for m in ms:
            if "pbr" in os.path.basename(m).lower():
                chosen = m
                break
        by_name[e["file"]] = chosen

    jobs = []
    for src_fn, sub, out_name, axis, meters, max_tris, tex_sz, special, yaw in ASSET_SPECS:
        assert src_fn in by_name, f"Source 3D file missing from inventory: {src_fn}"
        jobs.append({
            "src_file": src_fn,
            "src_path": by_name[src_fn],
            "subfolder": sub,
            "asset_name": out_name,
            "out_fbx": os.path.join(MODEL_ROOT, sub, f"{out_name}.fbx"),
            "tex_dir": TEX_ASSETS_ROOT,
            "target_axis": axis,
            "target_meters": meters,
            "max_tris": max_tris,
            "tex_size": tex_sz,
            "special": special,
            "extra_yaw_deg": yaw,
        })

    jobs_path = os.path.join(DRIVE_BASE, "convert_jobs.json")
    with open(jobs_path, "w", encoding="utf-8") as f:
        json.dump(jobs, f, indent=2, ensure_ascii=False)
    with open(WORKER_SCRIPT, "w", encoding="utf-8") as f:
        f.write(WORKER_CODE)

    clean_env = {"PATH": "/usr/local/sbin:/usr/local/bin:/usr/sbin:/usr/bin:/sbin:/bin", "HOME": os.environ["HOME"]}
    N = 2
    print(f"=== CONVERTING {len(jobs)} REAL 3D ASSETS ({N} PARALLEL BLENDER WORKERS) ===", flush=True)
    procs = []
    shard_outs = []
    for i in range(N):
        so = os.path.join(DRIVE_BASE, f"convert_out_{i}.json")
        shard_outs.append(so)
        procs.append(subprocess.Popen(
            ["/usr/bin/blender", "--background", "--python", WORKER_SCRIPT, "--", str(i), str(N), jobs_path, so],
            stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True, env=clean_env))

    for i, p in enumerate(procs):
        out, _ = p.communicate()
        for line in out.splitlines():
            if line.strip().startswith("[W") or "[ERR" in line:
                print(line, flush=True)

    all_results = []
    for so in shard_outs:
        if os.path.exists(so):
            all_results.extend(json.load(open(so, "r", encoding="utf-8")))

    ok = [r for r in all_results if "error" not in r]
    errs = [r for r in all_results if "error" in r]
    print(f"FBX conversion done: {len(ok)}/{len(jobs)} succeeded, {len(errs)} errors.", flush=True)
    if errs:
        for e in errs:
            print("  ERROR:", e)
        sys.exit(1)

    process_textures_and_manifest(ok)

    # Generate globally unique .meta files for every new subfolder, FBX, texture, and manifest!
    existing_guids = collect_existing_guids()
    for sub in ("Macro", "Buildings", "Ships", "Tech", "NPCs", "Props", "Vehicles", "Fauna", "Architecture"):
        sub_p = os.path.join(MODEL_ROOT, sub)
        os.makedirs(sub_p, exist_ok=True)
        ensure_folder_meta(sub_p, existing_guids)
    ensure_folder_meta(TEX_ASSETS_ROOT, existing_guids)

    for r in ok:
        ensure_fbx_meta(r["fbx"], existing_guids)

    for fn in sorted(os.listdir(TEX_ASSETS_ROOT)):
        if fn.endswith((".jpg", ".png")):
            ensure_tex_meta(os.path.join(TEX_ASSETS_ROOT, fn), fn.endswith("_normal.png"), existing_guids)

    # Ensure manifest .meta
    mf_meta = MANIFEST_PATH + ".meta"
    if not os.path.exists(mf_meta):
        with open(mf_meta, "w", encoding="utf-8") as f:
            f.write(f"""fileFormatVersion: 2
guid: {new_guid(existing_guids)}
TextScriptImporter:
  externalObjects: {{}}
  userData: 
  assetBundleName: 
  assetBundleVariant: 
""")

    total_fbx_mb = sum(r["fbx_kb"] for r in ok) / 1024.0
    total_tex_mb = sum(os.path.getsize(os.path.join(TEX_ASSETS_ROOT, fn)) for fn in os.listdir(TEX_ASSETS_ROOT) if fn.endswith((".jpg", ".png"))) / (1024.0 * 1024.0)
    print(f"=== COMPLETE: {len(ok)} FBXs ({total_fbx_mb:.1f} MB) + Textures ({total_tex_mb:.1f} MB) + Unique .meta files ===", flush=True)

if __name__ == "__main__":
    main()
