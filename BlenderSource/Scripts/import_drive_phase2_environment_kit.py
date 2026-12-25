#!/usr/bin/env python3
"""
Blender 4.0+ headless pipeline to convert the 44 curated Phase 2
(Vael-Mora + Aquatic Mode) environment kit assets from Google Drive into
Unity-ready FBX meshes (ground pivot Y=0, < 2.5 MB each, clean linked PBR
textures 1K-2K), deterministic Unity .meta files, a JSON conversion report,
and a Cycles CPU contact sheet.

Usage:
  # 1) Convert all downloaded raw assets in scratch/drive_phase2_raw/ -> Unity Resources
  blender --background --python BlenderSource/Scripts/import_drive_phase2_environment_kit.py -- --step=convert

  # 2) Convert a subset by id
  blender --background --python BlenderSource/Scripts/import_drive_phase2_environment_kit.py -- --step=convert --only=vm_willow_tree,aq_abyssal_hydro_pylon

  # 3) Render Cycles CPU contact sheet from exported FBXs
  blender --background --python BlenderSource/Scripts/import_drive_phase2_environment_kit.py -- --step=render

  # 4) Verify all .meta GUIDs have zero collisions across Game/Assets/ and check FBX caps
  python3 BlenderSource/Scripts/import_drive_phase2_environment_kit.py -- --step=verify
"""
import hashlib
import json
import math
import os
import re
import sys

REPO_ROOT = "/home/antigravity/maykecorrea/PlanetExplorer"
SCRATCH_BASE = "/home/antigravity/.gemini/jetski/brain/v1/default/jetski_remote_agents_3p_devbox/983b108c-e908-451b-a069-fa2ba65ec636"
RAW_DIR = os.path.join(SCRATCH_BASE, "scratch/drive_phase2_raw")
REPORT_PATH = os.path.join(RAW_DIR, "conversion_report.json")
TILES_DIR = os.path.join(RAW_DIR, "contact_tiles")
CONTACT_SHEET_PATH = os.path.join(SCRATCH_BASE, "phase2_drive_kit_contact_sheet.png")

OUT_MODELS = os.path.join(REPO_ROOT, "Game/Assets/Resources/Models/EnvironmentKit/Phase2")
OUT_TEXTURES = os.path.join(REPO_ROOT, "Game/Assets/Resources/Textures/EnvironmentKit/Phase2")
ASSETS_ROOT = os.path.join(REPO_ROOT, "Game/Assets")

MAX_FBX_BYTES = int(2.45 * 1024 * 1024)  # safety margin under 2.5 MB hard cap
MAX_PNG_TEX_BYTES = int(2.2 * 1024 * 1024)

# (id, drive_name, category, target_tris, tex_max, is_foliage, is_hero, is_aquatic, nominal_height_m)
CURATED = [
    # 1. Fase Aquatica (12)
    ("aq_abyssal_hydro_pylon",     "aq_abyssal_hydro_pylon",        "AquaticProp",  24000, 1024, False, True,  True,  4.2),
    ("aq_amphora_shells_clutter",  "aq_amphora_shells_clutter",     "AquaticProp",  20000, 1024, False, False, True,  1.1),
    ("aq_arch_flooded_vault",      "aq_arch_flooded_vault",         "AquaticArch",  26000, 1024, False, True,  True,  6.5),
    ("aq_coral_reef_cluster_hero", "aq_coral_reef_cluster_hero",    "AquaticProp",  24000, 1024, False, True,  True,  3.2),
    ("aq_floor_coral_tile_4m",     "aq_floor_coral_tile_4m",        "AquaticArch",  20000, 1024, False, False, True,  0.6),
    ("aq_giant_clam_pearl_altar",  "aq_giant_clam_pearl_altar",     "AquaticProp",  24000, 1024, False, True,  True,  2.4),
    ("aq_hydrothermal_vent",       "aq_hydrothermal_vent",          "AquaticProp",  22000, 1024, False, False, True,  3.8),
    ("aq_kelp_anemone_column",     "aq_kelp_anemone_column",        "AquaticProp",  22000, 1024, True,  False, True,  5.5),
    ("aq_shipwreck_ribs_anchor",   "aq_shipwreck_ribs_anchor",      "AquaticProp",  24000, 1024, False, True,  True,  3.6),
    ("aq_sunken_stairs_4m",        "aq_sunken_stairs_4m",           "AquaticArch",  20000, 1024, False, False, True,  2.2),
    ("aq_wall_corner_reef_4m",     "aq_wall_corner_reef_4m",        "AquaticArch",  22000, 1024, False, False, True,  4.5),
    ("aq_wall_sunken_temple_4m",   "aq_wall_sunken_temple_4m",      "AquaticArch",  22000, 1024, False, False, True,  4.5),

    # 2. Exclusivos Vael-Mora (6)
    ("vm_cave_grotto_arch",        "vm_cave_grotto_arch",           "RockCliff",    24000, 1024, False, True,  False, 6.0),
    ("vm_acid_waterfall_a",        "vm_acid_waterfall_a",           "WaterBridge",  24000, 1024, False, True,  False, 8.0),
    ("vm_crystal_cluster_teal",    "vm_crystal_cluster_teal",       "RockCliff",    20000, 1024, False, False, False, 2.8),
    ("vm_tree_willow_glass",       "vm_tree_willow_glass",          "Tree",         24000, 1024, True,  True,  False, 9.0),
    ("vm_flower_glass_lily",       "vm_flower_glass_lily",          "Flora",        18000, 1024, True,  False, False, 1.1),
    ("vm_grass_acid_reed",         "vm_grass_acid_reed",            "Flora",        16000, 1024, True,  False, False, 1.3),

    # 3. Arvores (4)
    ("vm_willow_tree",             "Weeping_Willow_Tree",           "Tree",         24000, 1024, True,  True,  False, 11.0),
    ("vm_banyan_tree",             "Chinese_Banyan_Tree",           "Tree",         24000, 1024, True,  True,  False, 10.5),
    ("vm_jacaranda_tree",          "Jacaranda_Tree",                "Tree",         22000, 1024, True,  True,  False, 9.5),
    ("vm_island_tree_01",          "Island_Tree_01",                "Tree",         22000, 1024, True,  True,  False, 8.5),

    # 4. Falesias, Rochas, Ponte & Cachoeira (6)
    ("vm_mossy_cliff_wall",        "Modular_Mossy_Cliff_Wall",      "RockCliff",    24000, 2048, False, True,  False, 7.5),
    ("vm_rock_moss_set",           "Rock_Moss_Set_01",              "RockCliff",    18000, 1024, False, False, False, 2.6),
    ("vm_rock_07",                 "Rock_07",                       "RockCliff",    16000, 1024, False, False, False, 2.2),
    ("vm_rock_09",                 "Rock_09",                       "RockCliff",    16000, 1024, False, False, False, 2.4),
    ("vm_mossy_arch_bridge",       "Mossy_Stone_Arch_Bridge",       "WaterBridge",  24000, 2048, False, True,  False, 5.0),
    ("vm_waterfall_cascade",       "env_waterfall_cascade_a",       "WaterBridge",  24000, 1024, False, True,  False, 9.0),

    # 5. Flora & Gramineas (8)
    ("vm_fern_02",                 "Fern_02",                       "Flora",        16000, 1024, True,  False, False, 1.0),
    ("vm_fern_clump",              "env_grass_fern_clump",          "Flora",        16000, 1024, True,  False, False, 0.9),
    ("vm_vine_hanging",            "env_vine_hanging_cluster",      "Flora",        16000, 1024, True,  False, False, 3.5),
    ("vm_moss_carpet",             "Moss_01",                       "Flora",        14000, 1024, True,  False, False, 0.25),
    ("vm_flower_bio",              "env_flower_cluster_bio",        "Flora",        16000, 1024, True,  False, False, 0.9),
    ("vm_flower_periwinkle",       "Periwinkle_Plant",              "Flora",        16000, 1024, True,  False, False, 0.7),
    ("vm_lupine_bush",             "Lupine_Dense_Bush",             "Flora",        18000, 1024, True,  False, False, 1.2),
    ("vm_grass_medium_01",         "Grass_Medium_01",               "Flora",        14000, 1024, True,  False, False, 0.6),

    # 6. Nautico, Ruinas & Props (8)
    ("vm_wooden_pier",             "Modular_Wooden_Pier",           "NauticalRuin", 24000, 1024, False, True,  False, 2.5),
    ("vm_sailboat_wreck",          "Wooden_Sailboat_Gislinge",      "NauticalRuin", 24000, 2048, False, True,  False, 4.0),
    ("vm_harbor_lantern",          "Harbor_Ornate_Lantern",         "NauticalRuin", 20000, 1024, False, False, False, 2.8),
    ("vm_rustic_lantern",          "Rustic_Harbor_Lantern",         "NauticalRuin", 20000, 1024, False, False, False, 1.4),
    ("vm_ship_hull_wreck",         "fd_ship_hull_wreck_a",          "NauticalRuin", 24000, 1024, False, True,  False, 5.0),
    ("vm_astrolabe_pedestal",      "clt_mystic_astrolabe_pedestal", "NauticalRuin", 24000, 1024, False, True,  False, 2.6),
    ("vm_drain_grate",             "clt_drain_grate_gutter",        "NauticalRuin", 16000, 1024, False, False, False, 0.3),
    ("vm_ancient_rotunda",         "Ancient_Marble_Rotunda",        "NauticalRuin", 24000, 2048, False, True,  False, 8.5),
]

CATEGORY_COLORS = {
    "AquaticArch":  (64, 196, 224),
    "AquaticProp":  (46, 218, 178),
    "Tree":         (94, 196, 114),
    "RockCliff":    (148, 166, 184),
    "WaterBridge":  (88, 168, 245),
    "Flora":        (158, 224, 112),
    "NauticalRuin": (218, 182, 116),
}


def make_guid(seed: str) -> str:
    return hashlib.md5(seed.encode("utf-8")).hexdigest()


def ensure_folder_meta(folder_path: str, rel_seed: str):
    os.makedirs(folder_path, exist_ok=True)
    mp = folder_path + ".meta"
    if not os.path.exists(mp):
        with open(mp, "w", encoding="utf-8", newline="\n") as f:
            f.write(
                f"fileFormatVersion: 2\n"
                f"guid: {make_guid('folder:' + rel_seed)}\n"
                f"folderAsset: yes\n"
                f"DefaultImporter:\n"
                f"  externalObjects: {{}}\n"
                f"  userData: \n"
                f"  assetBundleName: \n"
                f"  assetBundleVariant: \n"
            )


def load_meta_templates():
    fbx_tpl = open(
        os.path.join(REPO_ROOT, "Game/Assets/Resources/Models/Ships/ship_cosmic_base.fbx.meta"),
        encoding="utf-8-sig",
    ).read()
    tex_tpl_path = os.path.join(REPO_ROOT, "Game/Assets/Resources/Textures/ScenarioPhase1/boulder_01_diff_2k.jpg.meta")
    tex_tpl = open(tex_tpl_path, encoding="utf-8-sig").read()
    return fbx_tpl, tex_tpl


def write_fbx_meta(fbx_path: str, fbx_tpl: str, rel_seed: str, weld_vertices=None):
    mp = fbx_path + ".meta"
    if os.path.exists(mp):
        return
    txt = re.sub(r"guid:\s*[0-9a-f]+", f"guid: {make_guid(rel_seed)}", fbx_tpl, count=1)
    if weld_vertices is not None:
        txt = re.sub(r"weldVertices:\s*\d+", f"weldVertices: {weld_vertices}", txt)
    txt = re.sub(r"materialSearch:\s*\d+", "materialSearch: 1", txt)
    with open(mp, "w", encoding="utf-8", newline="\n") as f:
        f.write(txt)


def write_texture_meta(tex_path: str, tex_tpl: str, rel_seed: str, kind: str, max_tex_size: int):
    mp = tex_path + ".meta"
    if os.path.exists(mp):
        return
    txt = re.sub(r"guid:\s*[0-9a-f]+", f"guid: {make_guid(rel_seed)}", tex_tpl, count=1)
    txt = re.sub(r"maxTextureSize:\s*\d+", f"maxTextureSize: {max_tex_size}", txt)
    if kind == "normal":
        txt = re.sub(r"sRGBTexture:\s*\d+", "sRGBTexture: 0", txt)
        txt = re.sub(r"linearTexture:\s*\d+", "linearTexture: 1", txt)
        txt = re.sub(r"textureType:\s*\d+", "textureType: 1", txt)
    elif kind == "metallic":
        txt = re.sub(r"sRGBTexture:\s*\d+", "sRGBTexture: 0", txt)
        txt = re.sub(r"linearTexture:\s*\d+", "linearTexture: 1", txt)
        txt = re.sub(r"textureType:\s*\d+", "textureType: 0", txt)
    else:
        txt = re.sub(r"sRGBTexture:\s*\d+", "sRGBTexture: 1", txt)
        txt = re.sub(r"linearTexture:\s*\d+", "linearTexture: 0", txt)
        txt = re.sub(r"textureType:\s*\d+", "textureType: 0", txt)
    with open(mp, "w", encoding="utf-8", newline="\n") as f:
        f.write(txt)


def verify_all():
    seen = {}
    dups = []
    phase2_count = 0
    for root, dirs, files in os.walk(ASSETS_ROOT):
        for fn in files:
            if not fn.endswith(".meta"):
                continue
            full = os.path.join(root, fn)
            rel = os.path.relpath(full, ASSETS_ROOT)
            try:
                head = open(full, "r", encoding="utf-8-sig", errors="ignore").read(400)
            except OSError:
                continue
            m = re.search(r"guid:\s*([0-9a-f]{32})", head)
            if not m:
                continue
            g = m.group(1)
            if "EnvironmentKit/Phase2" in rel or "VaelMoraPhase2DriveAssetCatalog" in rel:
                phase2_count += 1
            if g in seen:
                dups.append((g, seen[g], rel))
            else:
                seen[g] = rel
    print(f"META CHECK: scanned {len(seen)} unique GUIDs ({phase2_count} Phase2 metas). Collisions: {len(dups)}")
    for d in dups[:20]:
        print("  COLLISION:", d)
    if dups:
        raise RuntimeError(f"Found {len(dups)} GUID collisions!")

    # Verify all 44 FBXs exist, have .meta, and are strictly < 2.5 MB
    fbx_total = 0
    fbx_max = (0, "")
    missing = []
    oversize = []
    no_meta = []
    for spec in CURATED:
        cid = spec[0]
        p = os.path.join(OUT_MODELS, f"{cid}.fbx")
        if not os.path.exists(p):
            missing.append(cid)
            continue
        sz = os.path.getsize(p)
        fbx_total += sz
        if sz > fbx_max[0]:
            fbx_max = (sz, cid)
        if sz >= int(2.5 * 1024 * 1024):
            oversize.append((cid, sz))
        if not os.path.exists(p + ".meta"):
            no_meta.append(cid)

    # Check textures
    tex_files = [f for f in os.listdir(OUT_TEXTURES) if f.lower().endswith((".png", ".jpg", ".jpeg"))] if os.path.isdir(OUT_TEXTURES) else []
    tex_total = sum(os.path.getsize(os.path.join(OUT_TEXTURES, f)) for f in tex_files)
    tex_no_meta = [f for f in tex_files if not os.path.exists(os.path.join(OUT_TEXTURES, f + ".meta"))]

    print(f"FBX CHECK: {len(CURATED) - len(missing)}/{len(CURATED)} present | total {fbx_total/1e6:.2f} MB | max {fbx_max[1]}={fbx_max[0]/1e6:.2f} MB")
    print(f"TEX CHECK: {len(tex_files)} textures | total {tex_total/1e6:.2f} MB | missing .meta: {len(tex_no_meta)}")
    if missing:
        print("  MISSING FBX:", missing)
    if oversize:
        print("  OVERSIZE FBX (>=2.5MB):", oversize)
    if no_meta:
        print("  FBX NO META:", no_meta)
    if tex_no_meta:
        print("  TEX NO META:", tex_no_meta[:20])
    if missing or oversize or no_meta or tex_no_meta:
        raise RuntimeError("Phase 2 verification failed!")
    return len(seen), phase2_count


def find_raw_model_path(cid: str):
    d = os.path.join(RAW_DIR, cid)
    if not os.path.isdir(d):
        return None
    simplified = []
    decoded = []
    cands = []
    for fn in os.listdir(d):
        low = fn.lower()
        if low.endswith(".part"):
            continue
        full = os.path.join(d, fn)
        if low.endswith("_simplified.glb") or low.endswith("_simplified.gltf"):
            simplified.append((os.path.getsize(full), full))
        elif low.endswith("_decoded.glb") or low.endswith("_decoded.gltf"):
            decoded.append((os.path.getsize(full), full))
        elif low.endswith((".glb", ".gltf", ".fbx", ".obj")):
            cands.append((os.path.getsize(full), full))
    for bucket in (simplified, decoded, cands):
        if bucket:
            bucket.sort(reverse=True)
            return bucket[0][1]
    return None


def safe_slug(name: str) -> str:
    s = re.sub(r"[^a-zA-Z0-9]+", "_", name or "mat").strip("_").lower()
    return s[:20] if s else "mat"


def _run_blender_pipeline(argv):
    import bpy
    import bmesh
    from mathutils import Matrix, Vector
    from PIL import Image, ImageDraw, ImageFont

    step = "convert"
    only_ids = None
    force = "--force" in argv
    for a in argv:
        if a.startswith("--step="):
            step = a.split("=", 1)[1].strip()
        elif a.startswith("--only="):
            only_ids = {x.strip() for x in a.split("=", 1)[1].split(",") if x.strip()}

    if step == "verify":
        verify_all()
        return

    ensure_folder_meta(os.path.dirname(OUT_MODELS), "Models/EnvironmentKit")
    ensure_folder_meta(OUT_MODELS, "Models/EnvironmentKit/Phase2")
    ensure_folder_meta(os.path.dirname(OUT_TEXTURES), "Textures/EnvironmentKit")
    ensure_folder_meta(OUT_TEXTURES, "Textures/EnvironmentKit/Phase2")
    os.makedirs(TILES_DIR, exist_ok=True)

    fbx_tpl, tex_tpl = load_meta_templates()

    def pil_from_blender_image(img, tmp_tag):
        """Export a Blender image (packed or external) to a PIL Image safely."""
        tmp = os.path.join(RAW_DIR, f"_tmp_img_{tmp_tag}.png")
        try:
            old_path = img.filepath_raw
            old_fmt = img.file_format
            img.filepath_raw = tmp
            img.file_format = "PNG"
            img.save()
            img.filepath_raw = old_path
            img.file_format = old_fmt
            if os.path.exists(tmp) and os.path.getsize(tmp) > 0:
                im = Image.open(tmp)
                im.load()
                os.remove(tmp)
                return im
        except Exception as e:
            print(f"    WARN image.save failed for {img.name}: {e}", flush=True)
        try:
            import numpy as np
            w, h = img.size[0], img.size[1]
            if w > 0 and h > 0 and len(img.pixels) == w * h * 4:
                arr = np.array(img.pixels[:], dtype=np.float32).reshape((h, w, 4))
                arr = np.flipud(arr)
                arr_u8 = np.clip(arr * 255.0, 0, 255).astype(np.uint8)
                return Image.fromarray(arr_u8, "RGBA")
        except Exception as e2:
            print(f"    WARN pixel buffer fallback failed for {img.name}: {e2}", flush=True)
        if os.path.exists(tmp):
            try:
                os.remove(tmp)
            except OSError:
                pass
        return None

    def image_has_meaningful_alpha(im):
        if im.mode != "RGBA":
            return False
        alpha = im.getchannel("A")
        mn, mx = alpha.getextrema()
        return mn < 245

    def save_albedo_or_emissive(pil_im, base_no_ext, max_size, allow_alpha=False):
        im = pil_im.copy()
        if max(im.size) > max_size:
            im.thumbnail((max_size, max_size), Image.LANCZOS)
        keep_alpha = allow_alpha and image_has_meaningful_alpha(im)
        if keep_alpha:
            out_path = base_no_ext + ".png"
            im.convert("RGBA").save(out_path, "PNG", optimize=True)
            return out_path
        im_rgb = im.convert("RGB")
        png_path = base_no_ext + ".png"
        im_rgb.save(png_path, "PNG", optimize=True)
        if os.path.getsize(png_path) > MAX_PNG_TEX_BYTES:
            jpg_path = base_no_ext + ".jpg"
            im_rgb.save(jpg_path, "JPEG", quality=92, optimize=True)
            os.remove(png_path)
            return jpg_path
        return png_path

    def save_normal(pil_im, base_no_ext, max_size):
        im = pil_im.copy().convert("RGB")
        if max(im.size) > max_size:
            im.thumbnail((max_size, max_size), Image.LANCZOS)
        out_path = base_no_ext + ".png"
        im.save(out_path, "PNG", optimize=True)
        return out_path

    def save_urp_metallic_gloss_from_gltf(pil_im, base_no_ext, max_size):
        im = pil_im.copy().convert("RGB")
        if max(im.size) > max_size:
            im.thumbnail((max_size, max_size), Image.LANCZOS)
        r, g, b = im.split()
        smoothness = g.point(lambda v: 255 - v)
        urp = Image.merge("RGBA", (b, b, b, smoothness))
        out_path = base_no_ext + ".png"
        urp.save(out_path, "PNG", optimize=True)
        return out_path

    def save_urp_metallic_gloss_from_rough(pil_im, base_no_ext, max_size, metal_val=0):
        im = pil_im.copy().convert("L")
        if max(im.size) > max_size:
            im.thumbnail((max_size, max_size), Image.LANCZOS)
        smoothness = im.point(lambda v: 255 - v)
        m_band = Image.new("L", im.size, int(max(0, min(255, metal_val))))
        urp = Image.merge("RGBA", (m_band, m_band, m_band, smoothness))
        out_path = base_no_ext + ".png"
        urp.save(out_path, "PNG", optimize=True)
        return out_path

    def find_tex_node_behind(sock, visited=None):
        if sock is None or not sock.is_linked:
            return None
        if visited is None:
            visited = set()
        link = sock.links[0]
        node = link.from_node
        if node in visited:
            return None
        visited.add(node)
        if node.type == "TEX_IMAGE" and node.image is not None:
            return node
        for inp in node.inputs:
            res = find_tex_node_behind(inp, visited)
            if res is not None:
                return res
        return None

    def extract_and_relink_textures(cid, tex_max, is_foliage):
        exported_tex = []
        used_paths = set()
        mats = [m for m in bpy.data.materials if m is not None and m.use_nodes and m.node_tree is not None]
        multi_mat = len(mats) > 1
        img_cache = {}

        def export_one_img(bimg, kind, suffix, allow_alpha=False):
            key = (bimg.name, kind)
            if key in img_cache:
                return img_cache[key]
            pil_im = pil_from_blender_image(bimg, f"{cid}_{kind}_{suffix}")
            if pil_im is None:
                return None
            base_no_ext = os.path.join(OUT_TEXTURES, f"{cid}{suffix}_{kind}")
            aux_max = min(1024, tex_max)
            if kind == "normal":
                out_path = save_normal(pil_im, base_no_ext, aux_max)
            elif kind == "metallic":
                out_path = save_urp_metallic_gloss_from_gltf(pil_im, base_no_ext, aux_max)
            elif kind == "roughness":
                out_path = save_urp_metallic_gloss_from_rough(pil_im, os.path.join(OUT_TEXTURES, f"{cid}{suffix}_metallic"), aux_max, metal_val=0)
                kind = "metallic"
            else:
                out_path = save_albedo_or_emissive(pil_im, base_no_ext, tex_max, allow_alpha=allow_alpha)
            rel_seed = os.path.relpath(out_path, os.path.join(REPO_ROOT, "Game/Assets/Resources")).replace("\\", "/")
            write_texture_meta(out_path, tex_tpl, rel_seed, kind, aux_max if kind in ("normal", "metallic") else tex_max)
            if out_path not in used_paths:
                used_paths.add(out_path)
                exported_tex.append(os.path.basename(out_path))
            img_cache[key] = out_path
            return out_path

        def make_disk_image(path, colorspace):
            im = bpy.data.images.load(path, check_existing=True)
            try:
                im.colorspace_settings.name = colorspace
            except Exception:
                pass
            return im

        for midx, mat in enumerate(mats):
            nt = mat.node_tree
            bsdf = next((n for n in nt.nodes if n.type == "BSDF_PRINCIPLED"), None)
            out_node = next((n for n in nt.nodes if n.type == "OUTPUT_MATERIAL"), None)
            suffix = f"_{midx}_{safe_slug(mat.name)}" if multi_mat else ""

            if bsdf is None:
                diff_node = next((n for n in nt.nodes if n.type == "BSDF_DIFFUSE"), None)
                nmap_node = next((n for n in nt.nodes if n.type == "NORMAL_MAP"), None)
                mix_nodes = [n for n in nt.nodes if n.type == "MIX_SHADER"]
                emis_shader = next((n for n in nt.nodes if n.type == "EMISSION"), None)

                bc_node = find_tex_node_behind(diff_node.inputs.get("Color")) if diff_node else None
                norm_node = find_tex_node_behind(nmap_node.inputs.get("Color")) if nmap_node else None
                if norm_node is None and diff_node:
                    norm_node = find_tex_node_behind(diff_node.inputs.get("Normal"))
                alpha_node = None
                for mx in mix_nodes:
                    cand = find_tex_node_behind(mx.inputs.get("Fac"))
                    if cand is not None:
                        alpha_node = cand
                        break
                emis_node = find_tex_node_behind(emis_shader.inputs.get("Color")) if emis_shader else None
                met_node = None
                rough_node = None

                bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
                bsdf.location = (200, 0)
                if out_node is None:
                    out_node = nt.nodes.new("ShaderNodeOutputMaterial")
                    out_node.location = (500, 0)
                for lk in list(out_node.inputs["Surface"].links):
                    nt.links.remove(lk)
                nt.links.new(bsdf.outputs["BSDF"], out_node.inputs["Surface"])

                if bc_node is not None:
                    nt.links.new(bc_node.outputs["Color"], bsdf.inputs["Base Color"])
                elif diff_node is not None:
                    bsdf.inputs["Base Color"].default_value = tuple(diff_node.inputs["Color"].default_value)
                if norm_node is not None:
                    nm = nt.nodes.new("ShaderNodeNormalMap")
                    nm.location = (-100, -250)
                    nt.links.new(norm_node.outputs["Color"], nm.inputs["Color"])
                    nt.links.new(nm.outputs["Normal"], bsdf.inputs["Normal"])
                if alpha_node is not None:
                    nt.links.new(alpha_node.outputs["Alpha"], bsdf.inputs["Alpha"])
                    mat.blend_method = "CLIP"
                    mat.alpha_threshold = 0.45
                if emis_node is not None:
                    em_sock = bsdf.inputs.get("Emission Color") or bsdf.inputs.get("Emission")
                    if em_sock:
                        nt.links.new(emis_node.outputs["Color"], em_sock)
                bsdf.inputs["Roughness"].default_value = 0.78
                bsdf.inputs["Metallic"].default_value = 0.0
            else:
                bc_node = find_tex_node_behind(bsdf.inputs.get("Base Color"))
                norm_node = find_tex_node_behind(bsdf.inputs.get("Normal"))
                met_node = find_tex_node_behind(bsdf.inputs.get("Metallic"))
                rough_node = find_tex_node_behind(bsdf.inputs.get("Roughness"))
                alpha_node = find_tex_node_behind(bsdf.inputs.get("Alpha"))
                emis_node = find_tex_node_behind(bsdf.inputs.get("Emission Color") or bsdf.inputs.get("Emission"))

            if bc_node is not None:
                p = export_one_img(bc_node.image, "albedo", suffix, allow_alpha=(is_foliage or alpha_node is not None))
                if p:
                    bc_img = make_disk_image(p, "sRGB")
                    bc_node.image = bc_img
                    for lk in list(bsdf.inputs["Base Color"].links):
                        nt.links.remove(lk)
                    nt.links.new(bc_node.outputs["Color"], bsdf.inputs["Base Color"])
                    if alpha_node is not None and alpha_node != bc_node:
                        alpha_node.image = bc_img
                    if is_foliage and p.lower().endswith(".png"):
                        try:
                            _chk = Image.open(p)
                            if image_has_meaningful_alpha(_chk):
                                mat.blend_method = "CLIP"
                                mat.alpha_threshold = 0.45
                                for lk in list(bsdf.inputs["Alpha"].links):
                                    nt.links.remove(lk)
                                nt.links.new(bc_node.outputs["Alpha"], bsdf.inputs["Alpha"])
                        except Exception:
                            pass
                else:
                    for lk in list(bsdf.inputs["Base Color"].links):
                        nt.links.remove(lk)

            if norm_node is not None:
                p = export_one_img(norm_node.image, "normal", suffix)
                if p:
                    norm_node.image = make_disk_image(p, "Non-Color")
                else:
                    for lk in list(bsdf.inputs["Normal"].links):
                        nt.links.remove(lk)

            if met_node is not None and rough_node is not None and met_node.image == rough_node.image:
                p_urp = export_one_img(met_node.image, "metallic", suffix)
                if p_urp:
                    for lk in list(bsdf.inputs["Metallic"].links):
                        nt.links.remove(lk)
                    for lk in list(bsdf.inputs["Roughness"].links):
                        nt.links.remove(lk)
                    bsdf.inputs["Metallic"].default_value = 0.05
                    bsdf.inputs["Roughness"].default_value = 0.72
            else:
                if met_node is not None:
                    p = export_one_img(met_node.image, "metallic", suffix)
                    if p:
                        met_node.image = make_disk_image(p, "Non-Color")
                elif rough_node is not None:
                    p = export_one_img(rough_node.image, "roughness", suffix)
                    if p:
                        for lk in list(bsdf.inputs["Roughness"].links):
                            nt.links.remove(lk)
                        bsdf.inputs["Roughness"].default_value = 0.72

            if emis_node is not None:
                p = export_one_img(emis_node.image, "emissive", suffix)
                if p:
                    emis_node.image = make_disk_image(p, "sRGB")
                else:
                    em_sock = bsdf.inputs.get("Emission Color") or bsdf.inputs.get("Emission")
                    if em_sock:
                        for lk in list(em_sock.links):
                            nt.links.remove(lk)

            for node in list(nt.nodes):
                if node.type == "TEX_IMAGE" and node.image is not None:
                    fp = bpy.path.abspath(node.image.filepath) if node.image.filepath else ""
                    if node.image.packed_file is None and (not fp or not os.path.exists(fp)):
                        for out in node.outputs:
                            for lk in list(out.links):
                                nt.links.remove(lk)

        if not exported_tex:
            for bimg in list(bpy.data.images):
                if bimg.name in ("Render Result", "Viewer Node"):
                    continue
                low = bimg.name.lower()
                if bimg.packed_file is not None or (bimg.filepath and os.path.exists(bpy.path.abspath(bimg.filepath))):
                    if "norm" in low:
                        export_one_img(bimg, "normal", "", False)
                    elif "metal" in low or "rough" in low or "orm" in low:
                        export_one_img(bimg, "metallic", "", False)
                    elif "emis" in low or "glow" in low:
                        export_one_img(bimg, "emissive", "", False)
                    elif "diff" in low or "base" in low or "albedo" in low or "col" in low:
                        export_one_img(bimg, "albedo", "", allow_alpha=is_foliage)

        return exported_tex

    def convert_one(spec):
        cid, dname, cat, target_tris, tex_max, is_foliage, is_hero, is_aquatic, nom_h = spec
        raw_path = find_raw_model_path(cid)
        if not raw_path:
            return {"id": cid, "status": "missing_raw", "category": cat}

        fbx_out = os.path.join(OUT_MODELS, f"{cid}.fbx")
        ext = os.path.splitext(raw_path)[1].lower()
        raw_bytes = os.path.getsize(raw_path)

        print(f"\n=== [{cat}] {cid} ({os.path.basename(raw_path)}, {raw_bytes/1e6:.2f} MB) ===", flush=True)
        bpy.ops.wm.read_factory_settings(use_empty=True)
        if ext in (".glb", ".gltf"):
            bpy.ops.import_scene.gltf(filepath=raw_path)
        elif ext == ".fbx":
            bpy.ops.import_scene.fbx(filepath=raw_path)
        elif ext == ".obj":
            bpy.ops.wm.obj_import(filepath=raw_path)
        else:
            return {"id": cid, "status": "unsupported_ext", "ext": ext}

        meshes = [o for o in bpy.context.scene.objects if o.type == "MESH" and len(o.data.vertices) > 0]
        if not meshes:
            return {"id": cid, "status": "no_meshes", "category": cat}

        # Filter out glTF armature bone-shape helper meshes (e.g. untextured "Icosphere" with no materials)
        non_helper = [o for o in meshes if not (o.name.startswith("Icosphere") and len(o.data.materials) == 0 and len(meshes) > 1)]
        if non_helper:
            meshes = non_helper

        exported_tex = extract_and_relink_textures(cid, tex_max, is_foliage)

        # Bake any ARMATURE modifiers into static geometry BEFORE deleting armatures (fixes Weeping_Willow_Tree!)
        has_arm = any(any(md.type == "ARMATURE" for md in o.modifiers) for o in meshes)
        if has_arm:
            depsgraph = bpy.context.evaluated_depsgraph_get()
            baked_objs = []
            for o in meshes:
                eval_obj = o.evaluated_get(depsgraph)
                new_mesh = bpy.data.meshes.new_from_object(eval_obj, preserve_all_data_layers=True, depsgraph=depsgraph)
                new_obj = bpy.data.objects.new(o.name + "_baked", new_mesh)
                new_obj.matrix_world = o.matrix_world.copy()
                bpy.context.scene.collection.objects.link(new_obj)
                baked_objs.append(new_obj)
            for o in list(meshes):
                bpy.data.objects.remove(o, do_unlink=True)
            meshes = baked_objs

        bpy.ops.object.select_all(action="DESELECT")
        for o in meshes:
            wmat = o.matrix_world.copy()
            o.parent = None
            o.matrix_world = wmat
            o.select_set(True)
        bpy.context.view_layer.objects.active = meshes[0]
        bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

        for o in list(bpy.context.scene.objects):
            if o.type != "MESH" or o not in meshes:
                bpy.data.objects.remove(o, do_unlink=True)

        if len(meshes) > 1:
            bpy.ops.object.select_all(action="DESELECT")
            for o in meshes:
                o.select_set(True)
            bpy.context.view_layer.objects.active = meshes[0]
            bpy.ops.object.join()
        obj = bpy.context.view_layer.objects.active
        obj.name = cid

        xs = [v.co.x for v in obj.data.vertices]
        ys = [v.co.y for v in obj.data.vertices]
        zs = [v.co.z for v in obj.data.vertices]
        cx = (min(xs) + max(xs)) * 0.5
        cy = (min(ys) + max(ys)) * 0.5
        min_z = min(zs)
        dx, dy, dz = max(xs) - min(xs), max(ys) - min(ys), max(zs) - min(zs)
        max_dim = max(dx, dy, dz)

        nominal_scale = 1.0
        # Rescale wildly off-scale assets (microscopic < 0.12m or gigantic > 60m) to nominal height
        if max_dim < 0.12 or max_dim > 60.0:
            ref_dim = dz if dz > max_dim * 0.25 else max_dim
            nominal_scale = max(0.3, nom_h) / max(ref_dim, 1e-4)

        mat_xform = Matrix.Scale(nominal_scale, 4) @ Matrix.Translation(Vector((-cx, -cy, -min_z)))
        obj.data.transform(mat_xform)
        obj.data.update()

        dims_raw = (round(dx, 2), round(dy, 2), round(dz, 2))
        dims_after = (round(dx * nominal_scale, 2), round(dy * nominal_scale, 2), round(dz * nominal_scale, 2))
        orig_polys = len(obj.data.polygons)
        orig_verts = len(obj.data.vertices)
        decimated = False

        needs_decimate = (orig_polys > target_tris * 1.15) or (raw_bytes > MAX_FBX_BYTES and ext in (".glb", ".gltf"))
        if needs_decimate and not is_foliage and ext in (".glb", ".gltf") and orig_polys <= 150000:
            bm = bmesh.new()
            bm.from_mesh(obj.data)
            b_before = sum(1 for e in bm.edges if e.is_boundary)
            v_before = len(bm.verts)
            bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-4)
            b_after = sum(1 for e in bm.edges if e.is_boundary)
            v_after = len(bm.verts)
            bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
            bm.to_mesh(obj.data)
            bm.free()
            obj.data.update()
            print(f"  Weld: verts {v_before:,}->{v_after:,}, boundE {b_before:,}->{b_after:,}", flush=True)

        if len(obj.data.materials) == 0:
            mat = bpy.data.materials.new(name=f"Mat_{cid}")
            mat.use_nodes = True
            bsdf = mat.node_tree.nodes.get("Principled BSDF")
            if bsdf:
                bsdf.inputs["Base Color"].default_value = (0.28, 0.56, 0.58, 1.0) if is_aquatic else (0.36, 0.52, 0.42, 1.0)
                bsdf.inputs["Roughness"].default_value = 0.78
            obj.data.materials.append(mat)

        def do_export():
            bpy.ops.object.select_all(action="DESELECT")
            obj.select_set(True)
            bpy.context.view_layer.objects.active = obj
            bpy.ops.export_scene.fbx(
                filepath=fbx_out,
                use_selection=True,
                object_types={"MESH"},
                bake_space_transform=True,
                apply_scale_options="FBX_SCALE_ALL",
                axis_forward="-Z",
                axis_up="Y",
                mesh_smooth_type="FACE",
                use_mesh_modifiers=True,
                add_leaf_bones=False,
                path_mode="RELATIVE",
                embed_textures=False,
            )
            return os.path.getsize(fbx_out)

        cur_target = target_tris
        if orig_polys > cur_target * 1.15:
            ratio = max(0.015, min(0.95, float(cur_target) / float(orig_polys)))
            mod = obj.modifiers.new(name="GameDecimate", type="DECIMATE")
            mod.decimate_type = "COLLAPSE"
            mod.ratio = ratio
            mod.use_collapse_triangulate = True
            bpy.ops.object.modifier_apply(modifier=mod.name)
            decimated = True
            bm = bmesh.new()
            bm.from_mesh(obj.data)
            loose_v = [v for v in bm.verts if not v.link_faces]
            if loose_v:
                bmesh.ops.delete(bm, geom=loose_v, context="VERTS")
            bm.to_mesh(obj.data)
            bm.free()
            obj.data.update()

        fbx_bytes = do_export()

        attempt = 0
        while fbx_bytes > MAX_FBX_BYTES and attempt < 6:
            attempt += 1
            cur_polys = len(obj.data.polygons)
            if cur_polys < 1500:
                break
            shrink = min(0.72, (MAX_FBX_BYTES * 0.78) / float(fbx_bytes))
            shrink = max(0.22, shrink)
            print(f"  Size {fbx_bytes/1e6:.2f} MB > 2.45 MB; adaptive decimate x{shrink:.2f} (attempt {attempt})", flush=True)
            mod = obj.modifiers.new(name=f"SizeCapDecimate_{attempt}", type="DECIMATE")
            mod.decimate_type = "DECIMATE" if False else "COLLAPSE"
            mod.ratio = shrink
            mod.use_collapse_triangulate = True
            bpy.ops.object.modifier_apply(modifier=mod.name)
            decimated = True
            bm = bmesh.new()
            bm.from_mesh(obj.data)
            loose_v = [v for v in bm.verts if not v.link_faces]
            if loose_v:
                bmesh.ops.delete(bm, geom=loose_v, context="VERTS")
            bm.to_mesh(obj.data)
            bm.free()
            obj.data.update()
            fbx_bytes = do_export()

        final_polys = len(obj.data.polygons)
        final_verts = len(obj.data.vertices)
        has_vcol = len(obj.data.color_attributes) > 0
        has_uv = len(obj.data.uv_layers) > 0
        mat_names = [m.name for m in obj.data.materials if m is not None]

        # Count linked Base Color textures
        linked_bc = 0
        for m in obj.data.materials:
            if m and m.use_nodes and m.node_tree:
                bsdf = next((n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED"), None)
                if bsdf and bsdf.inputs["Base Color"].is_linked:
                    linked_bc += 1

        write_fbx_meta(fbx_out, fbx_tpl, f"Models/EnvironmentKit/Phase2/{cid}.fbx", weld_vertices=None)

        print(
            f"  OK {cid}.fbx ({fbx_bytes/1e6:.2f} MB) | polys {orig_polys:,}->{final_polys:,} "
            f"| verts {final_verts:,} | raw={dims_raw}m -> final={dims_after}m | tex={len(exported_tex)} "
            f"| linkedBC={linked_bc}/{len(mat_names)} | vcol={has_vcol} | uv={has_uv}",
            flush=True,
        )
        return {
            "id": cid,
            "drive_name": dname,
            "category": cat,
            "is_aquatic": is_aquatic,
            "status": "ok",
            "raw_ext": ext,
            "raw_file": os.path.basename(raw_path),
            "raw_bytes": raw_bytes,
            "fbx_bytes": fbx_bytes,
            "orig_polys": orig_polys,
            "final_polys": final_polys,
            "orig_verts": orig_verts,
            "final_verts": final_verts,
            "decimated": decimated,
            "dims_raw_m": dims_raw,
            "dims_m": dims_after,
            "nominal_scale": round(nominal_scale, 4),
            "exported_textures": exported_tex,
            "has_textures": len(exported_tex) > 0,
            "linked_base_color_mats": linked_bc,
            "total_mats": len(mat_names),
            "has_vcol": has_vcol,
            "has_uv": has_uv,
            "materials": mat_names,
        }

    def render_contact_sheet():
        print("\n=== RENDERING PHASE 2 CYCLES CPU CONTACT SHEET ===", flush=True)
        report = {}
        if os.path.exists(REPORT_PATH):
            try:
                report = {e["id"]: e for e in json.load(open(REPORT_PATH))}
            except Exception:
                pass

        bpy.ops.wm.read_factory_settings(use_empty=True)
        scene = bpy.context.scene
        scene.render.engine = "CYCLES"
        scene.cycles.device = "CPU"
        scene.cycles.samples = 8
        scene.cycles.use_denoising = False
        scene.cycles.max_bounces = 2
        scene.cycles.diffuse_bounces = 1
        scene.cycles.glossy_bounces = 1
        scene.cycles.transparent_max_bounces = 4
        scene.render.resolution_x = 256
        scene.render.resolution_y = 256
        scene.render.resolution_percentage = 100
        scene.render.image_settings.file_format = "PNG"
        scene.render.image_settings.color_mode = "RGB"
        scene.view_settings.view_transform = "Filmic"
        scene.view_settings.look = "Medium High Contrast"
        scene.view_settings.exposure = 0.25

        world = bpy.data.worlds.new("StudioWorld")
        scene.world = world
        world.use_nodes = True
        bg = world.node_tree.nodes.get("Background")
        if bg:
            bg.inputs["Color"].default_value = (0.09, 0.14, 0.18, 1.0)
            bg.inputs["Strength"].default_value = 0.95

        key_data = bpy.data.lights.new("KeySun", type="SUN")
        key_data.energy = 3.5
        key_data.color = (0.94, 0.98, 1.0)
        key_data.angle = math.radians(4.0)
        key_obj = bpy.data.objects.new("KeySun", key_data)
        scene.collection.objects.link(key_obj)
        key_obj.rotation_euler = (math.radians(52), math.radians(10), math.radians(38))

        fill_data = bpy.data.lights.new("FillSun", type="SUN")
        fill_data.energy = 1.3
        fill_data.color = (0.58, 0.88, 0.92)
        fill_data.angle = math.radians(18.0)
        fill_obj = bpy.data.objects.new("FillSun", fill_data)
        scene.collection.objects.link(fill_obj)
        fill_obj.rotation_euler = (math.radians(64), math.radians(0), math.radians(-140))

        bpy.ops.mesh.primitive_circle_add(vertices=48, radius=10.0, fill_type="NGON", location=(0, 0, 0))
        ground = bpy.context.active_object
        ground.name = "_GROUND_"
        gmat = bpy.data.materials.new("_GroundMat_")
        gmat.use_nodes = True
        gbsdf = gmat.node_tree.nodes.get("Principled BSDF")
        if gbsdf:
            gbsdf.inputs["Base Color"].default_value = (0.10, 0.14, 0.15, 1.0)
            gbsdf.inputs["Roughness"].default_value = 0.90
        ground.data.materials.append(gmat)

        cam_data = bpy.data.cameras.new("TileCam")
        cam_data.lens = 45
        cam_obj = bpy.data.objects.new("TileCam", cam_data)
        scene.collection.objects.link(cam_obj)
        scene.camera = cam_obj

        keep_objs = {key_obj, fill_obj, ground, cam_obj}

        rendered_entries = []
        for idx, spec in enumerate(CURATED, 1):
            cid, dname, cat, _, _, _, _, is_aquatic, _ = spec
            fbx_path = os.path.join(OUT_MODELS, f"{cid}.fbx")
            tile_path = os.path.join(TILES_DIR, f"{cid}.png")
            if not os.path.exists(fbx_path):
                continue

            if not (only_ids and cid not in only_ids) and (force or not os.path.exists(tile_path)):
                for o in list(bpy.context.scene.objects):
                    if o not in keep_objs:
                        bpy.data.objects.remove(o, do_unlink=True)
                for m in list(bpy.data.meshes):
                    if m.users == 0:
                        bpy.data.meshes.remove(m)
                for m in list(bpy.data.materials):
                    if m.users == 0:
                        bpy.data.materials.remove(m)

                # Subtle tint shift for aquatic vs surface tiles
                if bg:
                    bg.inputs["Color"].default_value = (0.05, 0.15, 0.20, 1.0) if is_aquatic else (0.11, 0.14, 0.17, 1.0)
                if gbsdf:
                    gbsdf.inputs["Base Color"].default_value = (0.06, 0.13, 0.16, 1.0) if is_aquatic else (0.12, 0.14, 0.12, 1.0)

                bpy.ops.import_scene.fbx(filepath=fbx_path)
                imported = [o for o in bpy.context.scene.objects if o not in keep_objs and o.type == "MESH"]
                if not imported:
                    continue

                min_v = Vector((1e9, 1e9, 1e9))
                max_v = Vector((-1e9, -1e9, -1e9))
                for o in imported:
                    for corner in o.bound_box:
                        wc = o.matrix_world @ Vector(corner)
                        min_v.x = min(min_v.x, wc.x)
                        min_v.y = min(min_v.y, wc.y)
                        min_v.z = min(min_v.z, wc.z)
                        max_v.x = max(max_v.x, wc.x)
                        max_v.y = max(max_v.y, wc.y)
                        max_v.z = max(max_v.z, wc.z)
                size = max_v - min_v
                radius = max(size.length * 0.5, 0.25)
                center = (min_v + max_v) * 0.5

                ground.scale = (max(1.0, radius * 0.35), max(1.0, radius * 0.35), 1.0)
                ground.location = (center.x, center.y, min_v.z - 0.002 * radius)

                for o in imported:
                    has_col = len(o.data.color_attributes) > 0
                    if has_col:
                        cname = o.data.color_attributes[0].name
                        for mat in o.data.materials:
                            if mat and mat.use_nodes and mat.node_tree:
                                nt = mat.node_tree
                                bsdf = next((n for n in nt.nodes if n.type == "BSDF_PRINCIPLED"), None)
                                if bsdf and not bsdf.inputs["Base Color"].is_linked:
                                    vc = nt.nodes.new("ShaderNodeVertexColor")
                                    vc.layer_name = cname
                                    nt.links.new(vc.outputs["Color"], bsdf.inputs["Base Color"])

                dist = radius * 2.55
                cam_pos = center + Vector((dist * 0.72, -dist * 0.78, dist * 0.48))
                cam_obj.location = cam_pos
                cam_obj.rotation_euler = (center - cam_pos).to_track_quat("-Z", "Y").to_euler()
                cam_data.clip_start = max(0.01, radius * 0.01)
                cam_data.clip_end = max(200.0, radius * 40.0)

                scene.render.filepath = tile_path
                bpy.ops.render.render(write_still=True)
                print(f"  [{idx:02d}/{len(CURATED)}] rendered {cid}", flush=True)

            if os.path.exists(tile_path):
                rendered_entries.append((cid, cat, tile_path, report.get(cid, {})))

        cols = 8
        rows = max(1, math.ceil(len(rendered_entries) / float(cols)))
        tw, th = 256, 256
        hdr = 52
        sheet = Image.new("RGB", (cols * tw, rows * th + hdr), (12, 17, 22))
        draw = ImageDraw.Draw(sheet)
        try:
            font_lg = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 21)
            font_sm = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 11)
            font_xs = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf", 10)
        except Exception:
            font_lg = font_sm = font_xs = ImageFont.load_default()

        draw.text(
            (18, 14),
            f"PHASE 2 (VAEL-MORA + AQUATIC) DRIVE ENVIRONMENT KIT — {len(rendered_entries)}/{len(CURATED)} FBX | Cycles CPU 8 spp",
            fill=(196, 238, 228),
            font=font_lg,
        )

        for i, (cid, cat, tp, meta) in enumerate(rendered_entries):
            x = (i % cols) * tw
            y = hdr + (i // cols) * th
            im = Image.open(tp).convert("RGB").resize((tw, th), Image.LANCZOS)
            sheet.paste(im, (x, y))
            cc = CATEGORY_COLORS.get(cat, (180, 180, 180))
            draw.rectangle([x, y, x + tw - 1, y + 20], fill=(9, 13, 18))
            draw.rectangle([x, y, x + 5, y + 20], fill=cc)
            draw.text((x + 9, y + 4), cid[:28], fill=(242, 248, 250), font=font_sm)
            polys = meta.get("final_polys", 0)
            fkb = meta.get("fbx_bytes", 0) // 1024
            ntex = len(meta.get("exported_textures", []))
            tag = f"{cat} | {polys/1000.0:.1f}k tri | {fkb}KB | {ntex}tex"
            draw.rectangle([x, y + th - 16, x + tw - 1, y + th - 1], fill=(9, 13, 18))
            draw.text((x + 6, y + th - 14), tag, fill=cc, font=font_xs)
            draw.rectangle([x, y, x + tw - 1, y + th - 1], outline=(38, 52, 62), width=1)

        sheet.save(CONTACT_SHEET_PATH, "PNG", optimize=True)
        print(f"CONTACT SHEET SAVED: {CONTACT_SHEET_PATH} ({sheet.size[0]}x{sheet.size[1]}, {os.path.getsize(CONTACT_SHEET_PATH)/1e6:.2f} MB)", flush=True)

    if step == "convert":
        existing = {}
        if os.path.exists(REPORT_PATH):
            try:
                existing = {e["id"]: e for e in json.load(open(REPORT_PATH))}
            except Exception:
                pass
        for spec in CURATED:
            cid = spec[0]
            if only_ids and cid not in only_ids:
                continue
            fbx_out = os.path.join(OUT_MODELS, f"{cid}.fbx")
            if not force and cid in existing and existing[cid].get("status") == "ok" and os.path.exists(fbx_out):
                print(f"  SKIP cached {cid}", flush=True)
                continue
            try:
                res = convert_one(spec)
            except Exception as exc:
                import traceback
                traceback.print_exc()
                res = {"id": cid, "status": "error", "error": str(exc), "category": spec[2]}
            existing[cid] = res
            with open(REPORT_PATH, "w", encoding="utf-8") as rf:
                json.dump([existing[s[0]] for s in CURATED if s[0] in existing], rf, indent=2)
        ok_cnt = sum(1 for v in existing.values() if v.get("status") == "ok")
        print(f"\nCONVERSION DONE: {ok_cnt}/{len(CURATED)} OK -> {REPORT_PATH}", flush=True)
    elif step == "render":
        render_contact_sheet()
    else:
        raise ValueError(f"Unknown step: {step}")


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else sys.argv[1:]
    if any(a == "--step=verify" for a in argv):
        verify_all()
        return
    _run_blender_pipeline(argv)


if __name__ == "__main__":
    main()
