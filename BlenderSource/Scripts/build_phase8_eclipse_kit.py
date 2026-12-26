#!/usr/bin/env python3
"""
Blender 4.0.2 headless pipeline for Phase 8 (Santuario do Eclipse Perpetuo) Environment Kit:
  - 19 Google Drive assets (3 Master v5 Endgame FBXs + 4 Secret Obsidian FBXs +
    4 Secret Glacial FBXs + 5 Phase 1 eg_* FBXs + 3 decoded Eclipse GLBs)
    -> Unity-ready FBXs (< 2.5 MB, grounded at Y=0) + external PBR PNG textures
    (NOTE: Drive folder Eclipse_Boss_Arena 1MlWo-s-7vTX8yasXB8mdPKLGuQVo7res contains
     only preview.png with no mesh; substituted Sanctuary_Stone_Braziers 1qGch8auNE5EcFqcIf6CXKq6tFo233q9i.)
  - 2 custom Blender-sculpted AAA hero assets (mandatory Pass 1 -> critique -> Pass 2):
      1. f8_custom_solar_garden_colonnade (9.5 m tall)
      2. f8_custom_penumbra_ridge_obelisk (12.0 m tall)
  - 1 Phase 1 cross-phase reuse (referenced in-place, NO copy): eg_rock_celestial_monolith
  - Deterministic MD5 Unity .meta files + full global GUID collision audit
  - Cycles CPU renders: phase8_custom_pass1.png, phase8_custom_pass2.png, phase8_kit_contact_sheet.png

Usage:
  env -u PYTHONPATH -u PYTHONHOME /usr/bin/blender --background --python BlenderSource/Scripts/build_phase8_eclipse_kit.py -- --step=convert_drive
  env -u PYTHONPATH -u PYTHONHOME /usr/bin/blender --background --python BlenderSource/Scripts/build_phase8_eclipse_kit.py -- --step=custom_pass1
  env -u PYTHONPATH -u PYTHONHOME /usr/bin/blender --background --python BlenderSource/Scripts/build_phase8_eclipse_kit.py -- --step=custom_pass2
  env -u PYTHONPATH -u PYTHONHOME /usr/bin/blender --background --python BlenderSource/Scripts/build_phase8_eclipse_kit.py -- --step=contact_sheet
  python3 BlenderSource/Scripts/build_phase8_eclipse_kit.py -- --step=verify
"""

import hashlib
import json
import math
import os
import re
import sys

REPO_ROOT = "/home/antigravity/maykecorrea/PlanetExplorer"
OUT_MODELS = os.path.join(REPO_ROOT, "Game/Assets/Resources/Models/EnvironmentKit/Phase8")
OUT_TEXTURES = os.path.join(REPO_ROOT, "Game/Assets/Resources/Textures/EnvironmentKit/Phase8")
ASSETS_ROOT = os.path.join(REPO_ROOT, "Game/Assets")

RAW_DIR = "/tmp/p8_drive_raw"
TILES_DIR = "/tmp/p8_contact_tiles"
REPORT_PATH = "/tmp/p8_conversion_report.json"

ARTIFACT_DIR = "/home/antigravity/.gemini/jetski/brain/v1/default/jetski_remote_agents_3p_devbox/983b108c-e908-451b-a069-fa2ba65ec636"
PASS1_IMG = os.path.join(ARTIFACT_DIR, "phase8_custom_pass1.png")
PASS2_IMG = os.path.join(ARTIFACT_DIR, "phase8_custom_pass2.png")
CONTACT_SHEET_PATH = os.path.join(ARTIFACT_DIR, "phase8_kit_contact_sheet.png")

MAX_FBX_BYTES = int(2.40 * 1024 * 1024)
MAX_CUSTOM_FBX_BYTES = int(1.92 * 1024 * 1024)
MAX_PNG_TEX_BYTES = int(1.85 * 1024 * 1024)

# (id, raw_filename, source_name, category, target_tris, tex_max, is_foliage, scale_mode, target_dim)
DRIVE_ASSETS = [
    # 3 Master v5 Endgame FBXs
    ("f8_eclipse_abyssal_wing_pillar", "f8_eclipse_abyssal_wing_pillar.fbx",         "f8_eclipse_abyssal_wing_pillar", "Architecture", 22000, 1024, False, "keep",   10.2),
    ("f8_eclipse_solar_wing_pillar",   "f8_eclipse_solar_wing_pillar.fbx",           "f8_eclipse_solar_wing_pillar",   "Architecture", 22000, 1024, False, "keep",   10.1),
    ("f8_penumbra_engine_altar",       "f8_penumbra_engine_altar.fbx",               "f8_penumbra_engine_altar",       "BossArena",    24000, 1024, False, "keep",    8.7),
    # 4 Master v5 Secret Obsidian FBXs
    ("sec_obs_crater_floor_4m",        "sec_obs_crater_floor_4m.fbx",                "sec_obs_crater_floor_4m",        "RockCliff",    16000, 1024, False, "keep",    4.1),
    ("sec_obs_hex_basalt_throne",      "sec_obs_hex_basalt_throne.fbx",              "sec_obs_hex_basalt_throne",      "Landmark",     22000, 1024, False, "keep",    6.2),
    ("sec_obs_monolith_gate",          "sec_obs_monolith_gate.fbx",                  "sec_obs_monolith_gate",          "Architecture", 22000, 1024, False, "keep",    9.8),
    ("sec_obs_shard_cluster_hero",     "sec_obs_shard_cluster_hero.fbx",             "sec_obs_shard_cluster_hero",     "Crystal",      18000, 1024, False, "keep",    7.1),
    # 4 Master v5 Secret Glacial FBXs
    ("ice_aurora_obelisk_beacon",      "ice_aurora_obelisk_beacon.fbx",              "ice_aurora_obelisk_beacon",      "Landmark",     20000, 1024, False, "keep",    9.4),
    ("ice_crystal_spire_cluster",      "ice_crystal_spire_cluster.fbx",              "ice_crystal_spire_cluster",      "Crystal",      18000, 1024, False, "keep",    7.2),
    ("ice_frozen_temple_ruin",         "ice_frozen_temple_ruin.fbx",                 "ice_frozen_temple_ruin",         "Architecture", 22000, 1024, False, "keep",    7.4),
    ("ice_glacier_arch_cavern",        "ice_glacier_arch_cavern.fbx",                "ice_glacier_arch_cavern",        "RockCliff",    22000, 1024, False, "keep",    8.6),
    # 5 Phase 1 eg_* FBXs
    ("eg_tree_eclipse_silhouette",     "eg_tree_eclipse_silhouette.fbx",             "eg_tree_eclipse_silhouette",     "Tree",         18000, 1024, True,  "keep",    7.9),
    ("eg_nebula_waterfall_a",          "eg_nebula_waterfall_a.fbx",                  "eg_nebula_waterfall_a",          "WaterBridge",  20000, 1024, False, "keep",    8.4),
    ("eg_crystal_anu_prism",           "eg_crystal_anu_prism.fbx",                   "eg_crystal_anu_prism",           "Crystal",      14000, 1024, False, "keep",    6.4),
    ("eg_flower_starlight_lotus",      "eg_flower_starlight_lotus.fbx",              "eg_flower_starlight_lotus",      "Flora",        12000, 1024, True,  "keep",    2.4),
    ("eg_cave_sanctuary_arch",         "eg_cave_sanctuary_arch.fbx",                 "eg_cave_sanctuary_arch",         "RockCliff",    18000, 1024, False, "keep",    9.7),
    # 3 Decoded Eclipse Drive GLBs (Eclipse_Boss_Arena lacked mesh -> substituted Sanctuary_Stone_Braziers)
    ("f8_eclipse_ritual_altar",        "f8_eclipse_ritual_altar_decoded.glb",        "Eclipse_Ritual_Altar",           "BossArena",    22000, 1024, False, "height",  7.6),
    ("f8_sanctuary_stone_braziers",    "f8_sanctuary_stone_braziers_decoded.glb",    "Sanctuary_Stone_Braziers",       "PropClutter",  16000, 1024, False, "height",  2.4),
    ("f8_eclipse_demon_altar",         "f8_eclipse_demon_altar_decoded.glb",         "Eclipse_Demon_Altar",            "Landmark",     22000, 1024, False, "height",  5.2),
]

CUSTOM_ASSETS = [
    ("f8_custom_solar_garden_colonnade", "custom_solar_garden_colonnade", "CustomHero",  9.5, "height"),
    ("f8_custom_penumbra_ridge_obelisk", "custom_penumbra_ridge_obelisk", "CustomHero", 12.0, "height"),
]

ALL_IDS = [(a[0], a[3], False) for a in DRIVE_ASSETS] + [(c[0], c[2], True) for c in CUSTOM_ASSETS]

CATEGORY_COLORS = {
    "BossArena":    (255, 138, 86),
    "Architecture": (244, 206, 128),
    "Landmark":     (186, 152, 255),
    "RockCliff":    (138, 162, 198),
    "WaterBridge":  (98, 212, 248),
    "Crystal":      (140, 186, 255),
    "Flora":        (246, 212, 164),
    "Tree":         (164, 138, 218),
    "PropClutter":  (228, 178, 118),
    "CustomHero":   (255, 216, 102),
}


def make_guid(seed: str) -> str:
    return hashlib.md5(seed.encode("utf-8")).hexdigest()


def ensure_folder_meta(folder_path: str, rel_seed: str):
    os.makedirs(folder_path, exist_ok=True)
    mp = folder_path + ".meta"
    if not os.path.exists(mp):
        with open(mp, "w", encoding="utf-8", newline="\n") as f:
            f.write(
                "fileFormatVersion: 2\n"
                f"guid: {make_guid('folder:' + rel_seed)}\n"
                "folderAsset: yes\n"
                "DefaultImporter:\n"
                "  externalObjects: {}\n"
                "  userData: \n"
                "  assetBundleName: \n"
                "  assetBundleVariant: \n"
            )


def load_meta_templates():
    fbx_tpl = open(
        os.path.join(REPO_ROOT, "Game/Assets/Resources/Models/Ships/ship_cosmic_base.fbx.meta"),
        encoding="utf-8-sig",
    ).read()
    tex_tpl = open(
        os.path.join(REPO_ROOT, "Game/Assets/Resources/Textures/ScenarioPhase1/boulder_01_diff_2k.jpg.meta"),
        encoding="utf-8-sig",
    ).read()
    return fbx_tpl, tex_tpl


def write_fbx_meta(fbx_path: str, fbx_tpl: str, rel_seed: str):
    mp = fbx_path + ".meta"
    txt = re.sub(r"guid:\s*[0-9a-f]+", f"guid: {make_guid(rel_seed)}", fbx_tpl, count=1)
    txt = re.sub(r"materialImportMode:\s*\d+", "materialImportMode: 2", txt)
    txt = re.sub(r"materialSearch:\s*\d+", "materialSearch: 1", txt)
    txt = re.sub(r"materialLocation:\s*\d+", "materialLocation: 1", txt)
    with open(mp, "w", encoding="utf-8", newline="\n") as f:
        f.write(txt)


def write_texture_meta(tex_path: str, tex_tpl: str, rel_seed: str, kind: str, max_tex_size: int = 1024):
    mp = tex_path + ".meta"
    txt = re.sub(r"guid:\s*[0-9a-f]+", f"guid: {make_guid(rel_seed)}", tex_tpl, count=1)
    txt = re.sub(r"maxTextureSize:\s*\d+", f"maxTextureSize: {max_tex_size}", txt)
    if kind == "normal":
        txt = re.sub(r"sRGBTexture:\s*\d+", "sRGBTexture: 0", txt)
        txt = re.sub(r"linearTexture:\s*\d+", "linearTexture: 1", txt)
        txt = re.sub(r"textureType:\s*\d+", "textureType: 1", txt)
    elif kind in ("metallic", "roughness"):
        txt = re.sub(r"sRGBTexture:\s*\d+", "sRGBTexture: 0", txt)
        txt = re.sub(r"linearTexture:\s*\d+", "linearTexture: 1", txt)
        txt = re.sub(r"textureType:\s*\d+", "textureType: 0", txt)
    else:
        txt = re.sub(r"sRGBTexture:\s*\d+", "sRGBTexture: 1", txt)
        txt = re.sub(r"linearTexture:\s*\d+", "linearTexture: 0", txt)
        txt = re.sub(r"textureType:\s*\d+", "textureType: 0", txt)
    with open(mp, "w", encoding="utf-8", newline="\n") as f:
        f.write(txt)


def safe_slug(name: str) -> str:
    s = re.sub(r"[^a-zA-Z0-9]+", "_", name or "mat").strip("_").lower()
    return s[:18] if s else "mat"


def check_magenta_ratio(img_path: str) -> float:
    from PIL import Image
    im = Image.open(img_path).convert("RGB")
    px = im.getdata()
    total = len(px)
    bad = 0
    for r, g, b in px:
        if r > 210 and b > 210 and g < 60:
            bad += 1
    return bad / float(max(1, total))


def verify_all():
    seen = {}
    dups = []
    phase8_count = 0
    for root, _, files in os.walk(ASSETS_ROOT):
        for fn in files:
            if not fn.endswith(".meta"):
                continue
            full = os.path.join(root, fn)
            rel = os.path.relpath(full, ASSETS_ROOT).replace("\\", "/")
            try:
                head = open(full, "r", encoding="utf-8-sig", errors="ignore").read(400)
            except OSError:
                continue
            m = re.search(r"guid:\s*([0-9a-f]{32})", head)
            if not m:
                continue
            g = m.group(1)
            if "EnvironmentKit/Phase8" in rel or "EclipsePerpetuoPhase8DriveAssetCatalog" in rel:
                phase8_count += 1
            if g in seen:
                dups.append((g, seen[g], rel))
            else:
                seen[g] = rel

    print(f"META CHECK: scanned {len(seen)} unique GUIDs ({phase8_count} Phase8 metas). Collisions: {len(dups)}")
    for d in dups[:20]:
        print("  COLLISION:", d)
    if dups:
        raise RuntimeError(f"Found {len(dups)} GUID collisions!")

    fbx_total = 0
    fbx_max = (0, "")
    missing = []
    oversize = []
    no_meta = []
    for cid, cat, is_custom in ALL_IDS:
        p = os.path.join(OUT_MODELS, f"{cid}.fbx")
        if not os.path.exists(p):
            missing.append(cid)
            continue
        sz = os.path.getsize(p)
        fbx_total += sz
        if sz > fbx_max[0]:
            fbx_max = (sz, cid)
        cap = int(2.0 * 1024 * 1024) if is_custom else int(2.5 * 1024 * 1024)
        if sz >= cap:
            oversize.append((cid, sz, cap))
        if not os.path.exists(p + ".meta"):
            no_meta.append(cid)
        print(f"  FBX {cid:36s} | {sz/1e6:5.2f} MB | cat={cat}{' (CUSTOM)' if is_custom else ''}")

    tex_files = [
        f for f in os.listdir(OUT_TEXTURES)
        if f.lower().endswith((".png", ".jpg", ".jpeg"))
    ] if os.path.isdir(OUT_TEXTURES) else []
    tex_total = sum(os.path.getsize(os.path.join(OUT_TEXTURES, f)) for f in tex_files)
    tex_no_meta = [f for f in tex_files if not os.path.exists(os.path.join(OUT_TEXTURES, f + ".meta"))]

    print(f"FBX SUMMARY: {len(ALL_IDS)-len(missing)}/{len(ALL_IDS)} present | total {fbx_total/1e6:.2f} MB | max {fbx_max[1]}={fbx_max[0]/1e6:.2f} MB")
    print(f"TEX SUMMARY: {len(tex_files)} textures | total {tex_total/1e6:.2f} MB | missing .meta: {len(tex_no_meta)}")

    # Verify Phase 1 reuse exists without duplication
    p1_id = "eg_rock_celestial_monolith"
    p1_path = os.path.join(REPO_ROOT, "Game/Assets/Resources/Models/EnvironmentKit/Phase1", f"{p1_id}.fbx")
    p8_dup = os.path.join(OUT_MODELS, f"{p1_id}.fbx")
    if not os.path.exists(p1_path):
        raise RuntimeError(f"Missing Phase 1 reuse FBX: {p1_path}")
    if os.path.exists(p8_dup):
        raise RuntimeError(f"Phase 1 reuse must NOT be copied into Phase 8: {p8_dup}")
    print(f"PHASE 1 REUSE OK: {p1_id} (referenced in-place, zero copies)")

    for label, ip in (("pass1", PASS1_IMG), ("pass2", PASS2_IMG), ("contact_sheet", CONTACT_SHEET_PATH)):
        if os.path.exists(ip):
            mr = check_magenta_ratio(ip)
            print(f"RENDER CHECK {label:14s}: {os.path.getsize(ip)/1e6:.2f} MB | magenta_ratio={mr*100:.4f}%")
            if mr > 0.001:
                raise RuntimeError(f"Magenta pixels detected in {ip}: {mr*100:.4f}%")
        else:
            print(f"RENDER CHECK {label:14s}: MISSING ({ip})")

    if missing or oversize or no_meta or tex_no_meta:
        print("FAILURES:", dict(missing=missing, oversize=oversize, no_meta=no_meta, tex_no_meta=tex_no_meta[:10]))
        raise RuntimeError("Phase 8 verification failed!")
    print("PHASE 8 VERIFY: ALL OK")


# ==============================================================================
# Procedural 1K PBR Texture Synthesis for Custom Eclipse Heroes
# ==============================================================================

def _fbm_2d(h, w, seed, freqs=(4, 8, 16, 32, 64), weights=(0.44, 0.25, 0.15, 0.10, 0.06)):
    import numpy as np
    rng = np.random.default_rng(seed)
    acc = np.zeros((h, w), dtype=np.float32)
    yy = np.linspace(0, 1, h, endpoint=False)
    xx = np.linspace(0, 1, w, endpoint=False)
    for freq, wt in zip(freqs, weights):
        grid = rng.random((freq, freq)).astype(np.float32)
        gy = yy * freq
        gx = xx * freq
        y0 = np.floor(gy).astype(np.int32) % freq
        x0 = np.floor(gx).astype(np.int32) % freq
        y1 = (y0 + 1) % freq
        x1 = (x0 + 1) % freq
        fy = (gy - np.floor(gy)).astype(np.float32)
        fx = (gx - np.floor(gx)).astype(np.float32)
        fy = fy * fy * (3.0 - 2.0 * fy)
        fx = fx * fx * (3.0 - 2.0 * fx)
        v00 = grid[np.ix_(y0, x0)]
        v10 = grid[np.ix_(y0, x1)]
        v01 = grid[np.ix_(y1, x0)]
        v11 = grid[np.ix_(y1, x1)]
        vx0 = v00 * (1.0 - fx[None, :]) + v10 * fx[None, :]
        vx1 = v01 * (1.0 - fx[None, :]) + v11 * fx[None, :]
        acc += (vx0 * (1.0 - fy[:, None]) + vx1 * fy[:, None]) * wt
    acc = (acc - acc.min()) / max(1e-6, acc.max() - acc.min())
    return acc


def _height_to_normal(height_arr, strength=2.6):
    import numpy as np
    dx = (np.roll(height_arr, -1, axis=1) - np.roll(height_arr, 1, axis=1)) * strength
    dy = (np.roll(height_arr, -1, axis=0) - np.roll(height_arr, 1, axis=0)) * strength
    nx = -dx
    ny = dy
    nz = np.ones_like(height_arr)
    inv_len = 1.0 / np.sqrt(nx * nx + ny * ny + nz * nz + 1e-8)
    rgb = np.stack([(nx * inv_len) * 0.5 + 0.5, (ny * inv_len) * 0.5 + 0.5, (nz * inv_len) * 0.5 + 0.5], axis=-1)
    return np.clip(rgb * 255.0, 0, 255).astype(np.uint8)


def _save_tex(arr, path, tex_tpl, kind, mode="RGB", max_sz=1024):
    from PIL import Image
    Image.fromarray(arr, mode).save(path, "PNG", optimize=True)
    rel_seed = os.path.relpath(path, os.path.join(REPO_ROOT, "Game/Assets/Resources")).replace("\\", "/")
    write_texture_meta(path, tex_tpl, rel_seed, kind, max_sz)
    return path


def generate_custom_pbr_textures(tex_tpl):
    import numpy as np
    sz = 1024
    paths = {}
    yy, xx = np.mgrid[0:sz, 0:sz].astype(np.float32) / float(sz)

    # 1. Warm Ivory-Gold Solar Marble (veined polished cream marble with subtle warm amber fissures)
    n1 = _fbm_2d(sz, sz, 801, freqs=(4, 8, 16, 32, 64))
    n2 = _fbm_2d(sz, sz, 802, freqs=(6, 12, 24, 48, 96))
    vein_wave = np.abs(np.sin((xx * 3.0 + yy * 2.2 + n1 * 2.8) * math.pi))
    vein_gold = np.clip(1.0 - vein_wave / 0.14, 0.0, 1.0) ** 2.4
    vein_soft = np.clip(1.0 - vein_wave / 0.36, 0.0, 1.0) ** 1.4
    mb_r = 0.88 - n2 * 0.09 - vein_soft * 0.06 + vein_gold * 0.10
    mb_g = 0.82 - n2 * 0.10 - vein_soft * 0.11 - vein_gold * 0.08
    mb_b = 0.69 - n2 * 0.12 - vein_soft * 0.18 - vein_gold * 0.28
    mb_rgb = np.clip(np.stack([mb_r, mb_g, mb_b], axis=-1) * 255.0, 0, 255).astype(np.uint8)
    mb_nrm = _height_to_normal(n2 * 0.35 - vein_gold * 0.55, strength=1.8)
    mb_met = np.zeros((sz, sz, 4), dtype=np.uint8)
    m_v = np.clip(vein_gold * 160.0, 0, 255).astype(np.uint8)
    mb_met[:, :, 0] = m_v; mb_met[:, :, 1] = m_v; mb_met[:, :, 2] = m_v
    mb_met[:, :, 3] = np.clip((0.76 - n2 * 0.16 + vein_gold * 0.12) * 255.0, 0, 255).astype(np.uint8)
    paths["marble_albedo"] = _save_tex(mb_rgb, os.path.join(OUT_TEXTURES, "f8_custom_ivory_marble_albedo.png"), tex_tpl, "albedo")
    paths["marble_normal"] = _save_tex(mb_nrm, os.path.join(OUT_TEXTURES, "f8_custom_ivory_marble_normal.png"), tex_tpl, "normal")
    paths["marble_metallic"] = _save_tex(mb_met, os.path.join(OUT_TEXTURES, "f8_custom_ivory_marble_metallic.png"), tex_tpl, "metallic", mode="RGBA")

    # 2. Gilded Antique Sanctuary Bronze (burnished royal gold-bronze with dark warm recess patina)
    ng1 = _fbm_2d(sz, sz, 811, freqs=(4, 8, 16, 32, 64))
    ng2 = _fbm_2d(sz, sz, 812, freqs=(12, 24, 48, 96))
    patina = np.clip((ng1 - 0.58) * 2.5, 0.0, 1.0) ** 1.7
    br_r = (0.86 - ng2 * 0.12) * (1.0 - patina) + 0.30 * patina
    br_g = (0.66 - ng2 * 0.10) * (1.0 - patina) + 0.20 * patina
    br_b = (0.28 - ng2 * 0.06) * (1.0 - patina) + 0.09 * patina
    br_rgb = np.clip(np.stack([br_r, br_g, br_b], axis=-1) * 255.0, 0, 255).astype(np.uint8)
    br_nrm = _height_to_normal(ng2 * 0.65 + ng1 * 0.35, strength=2.2)
    br_met = np.zeros((sz, sz, 4), dtype=np.uint8)
    brm = np.clip((0.94 * (1.0 - patina) + 0.48 * patina) * 255.0, 0, 255).astype(np.uint8)
    br_met[:, :, 0] = brm; br_met[:, :, 1] = brm; br_met[:, :, 2] = brm
    br_met[:, :, 3] = np.clip((0.82 * (1.0 - patina) + 0.38 * patina) * 255.0, 0, 255).astype(np.uint8)
    paths["gold_albedo"] = _save_tex(br_rgb, os.path.join(OUT_TEXTURES, "f8_custom_gilded_bronze_albedo.png"), tex_tpl, "albedo")
    paths["gold_normal"] = _save_tex(br_nrm, os.path.join(OUT_TEXTURES, "f8_custom_gilded_bronze_normal.png"), tex_tpl, "normal")
    paths["gold_metallic"] = _save_tex(br_met, os.path.join(OUT_TEXTURES, "f8_custom_gilded_bronze_metallic.png"), tex_tpl, "metallic", mode="RGBA")

    # 3. Solar Amber Core / Emissive Veins (rich warm molten gold-amber, zero washout)
    na = _fbm_2d(sz, sz, 821, freqs=(4, 8, 16, 32))
    na2 = _fbm_2d(sz, sz, 822, freqs=(8, 16, 32, 64))
    ar = np.clip(0.96 + na * 0.04, 0.0, 1.0)
    ag = np.clip(0.54 + na * 0.28 + na2 * 0.12, 0.0, 1.0)
    ab = np.clip(0.08 + na2 * 0.18, 0.0, 1.0)
    a_rgb = np.clip(np.stack([ar, ag, ab], axis=-1) * 255.0, 0, 255).astype(np.uint8)
    paths["amber_albedo"] = _save_tex(a_rgb, os.path.join(OUT_TEXTURES, "f8_custom_solar_amber_albedo.png"), tex_tpl, "albedo")
    paths["amber_emissive"] = _save_tex(a_rgb, os.path.join(OUT_TEXTURES, "f8_custom_solar_amber_emissive.png"), tex_tpl, "emissive")

    # 4. Frosted Alabaster Lotus (soft cream-amber translucent glow near heart)
    nl = _fbm_2d(sz, sz, 831, freqs=(4, 8, 16, 32))
    stri = np.sin(xx * 24.0 * math.pi) * 0.5 + 0.5
    al_r = 0.94 - nl * 0.06
    al_g = 0.87 - nl * 0.09 - (1.0 - yy) * 0.08
    al_b = 0.72 - nl * 0.14 - (1.0 - yy) * 0.22
    al_rgb = np.clip(np.stack([al_r, al_g, al_b], axis=-1) * 255.0, 0, 255).astype(np.uint8)
    al_em_f = np.clip((1.0 - yy) * 0.75 + nl * 0.25, 0.0, 1.0)
    al_em = np.clip(np.stack([al_em_f * 0.95, al_em_f * 0.62, al_em_f * 0.22], axis=-1) * 255.0, 0, 255).astype(np.uint8)
    al_nrm = _height_to_normal(stri * 0.35 + nl * 0.65, strength=2.0)
    al_met = np.zeros((sz, sz, 4), dtype=np.uint8)
    al_met[:, :, 3] = np.clip((0.64 + nl * 0.16) * 255.0, 0, 255).astype(np.uint8)
    paths["alab_albedo"] = _save_tex(al_rgb, os.path.join(OUT_TEXTURES, "f8_custom_alabaster_lotus_albedo.png"), tex_tpl, "albedo")
    paths["alab_normal"] = _save_tex(al_nrm, os.path.join(OUT_TEXTURES, "f8_custom_alabaster_lotus_normal.png"), tex_tpl, "normal")
    paths["alab_metallic"] = _save_tex(al_met, os.path.join(OUT_TEXTURES, "f8_custom_alabaster_lotus_metallic.png"), tex_tpl, "metallic", mode="RGBA")
    paths["alab_emissive"] = _save_tex(al_em, os.path.join(OUT_TEXTURES, "f8_custom_alabaster_lotus_emissive.png"), tex_tpl, "emissive")

    # 5. Frosted Obsidian Basalt (volcanic slate-black with icy rim crevices & subtle indigo undertone)
    no1 = _fbm_2d(sz, sz, 841, freqs=(4, 8, 16, 32, 64))
    no2 = _fbm_2d(sz, sz, 842, freqs=(10, 20, 40, 80))
    crack = np.abs(np.sin((xx * 5.0 - yy * 4.0 + no1 * 3.1) * math.pi))
    frost_vein = np.clip(1.0 - crack / 0.11, 0.0, 1.0) ** 2.6
    frost_patch = np.clip((no1 - 0.56) * 2.2, 0.0, 1.0) ** 1.8
    ob_r = (0.08 + no2 * 0.07) * (1.0 - frost_patch) + 0.34 * frost_patch + frost_vein * 0.18
    ob_g = (0.08 + no2 * 0.07) * (1.0 - frost_patch) + 0.44 * frost_patch + frost_vein * 0.28
    ob_b = (0.14 + no2 * 0.11) * (1.0 - frost_patch) + 0.62 * frost_patch + frost_vein * 0.48
    ob_rgb = np.clip(np.stack([ob_r, ob_g, ob_b], axis=-1) * 255.0, 0, 255).astype(np.uint8)
    ob_nrm = _height_to_normal(no1 * 0.62 + no2 * 0.38 - frost_vein * 0.80, strength=4.2)
    ob_met = np.zeros((sz, sz, 4), dtype=np.uint8)
    obm = np.clip((0.18 * (1.0 - frost_patch) + 0.08 * frost_patch) * 255.0, 0, 255).astype(np.uint8)
    ob_met[:, :, 0] = obm; ob_met[:, :, 1] = obm; ob_met[:, :, 2] = obm
    ob_met[:, :, 3] = np.clip((0.68 - frost_patch * 0.34 + frost_vein * 0.20) * 255.0, 0, 255).astype(np.uint8)
    paths["obs_albedo"] = _save_tex(ob_rgb, os.path.join(OUT_TEXTURES, "f8_custom_obsidian_basalt_albedo.png"), tex_tpl, "albedo")
    paths["obs_normal"] = _save_tex(ob_nrm, os.path.join(OUT_TEXTURES, "f8_custom_obsidian_basalt_normal.png"), tex_tpl, "normal")
    paths["obs_metallic"] = _save_tex(ob_met, os.path.join(OUT_TEXTURES, "f8_custom_obsidian_basalt_metallic.png"), tex_tpl, "metallic", mode="RGBA")

    # 6. Electric-Violet & Glacial-Ice Fissure Energy (saturated royal indigo-violet, ZERO magenta, never clips white)
    nv = _fbm_2d(sz, sz, 851, freqs=(4, 8, 16, 32))
    nv2 = _fbm_2d(sz, sz, 852, freqs=(8, 16, 32, 64))
    vr = np.clip(0.32 + nv * 0.22 + nv2 * 0.08, 0.0, 0.62)  # strictly <= 158/255 so zero magenta
    vg = np.clip(0.10 + nv * 0.22 + nv2 * 0.16, 0.0, 0.56)
    vb = np.clip(0.84 + nv2 * 0.16, 0.0, 1.0)
    v_rgb = np.clip(np.stack([vr, vg, vb], axis=-1) * 255.0, 0, 255).astype(np.uint8)
    v_nrm = _height_to_normal(nv * 0.5 + nv2 * 0.5, strength=2.6)
    v_met = np.zeros((sz, sz, 4), dtype=np.uint8)
    v_met[:, :, 3] = np.clip((0.88 + nv * 0.10) * 255.0, 0, 255).astype(np.uint8)
    paths["violet_albedo"] = _save_tex(v_rgb, os.path.join(OUT_TEXTURES, "f8_custom_violet_ice_albedo.png"), tex_tpl, "albedo")
    paths["violet_normal"] = _save_tex(v_nrm, os.path.join(OUT_TEXTURES, "f8_custom_violet_ice_normal.png"), tex_tpl, "normal")
    paths["violet_metallic"] = _save_tex(v_met, os.path.join(OUT_TEXTURES, "f8_custom_violet_ice_metallic.png"), tex_tpl, "metallic", mode="RGBA")
    paths["violet_emissive"] = _save_tex(v_rgb, os.path.join(OUT_TEXTURES, "f8_custom_violet_ice_emissive.png"), tex_tpl, "emissive")

    # 7. Dual Penumbra Seam (smooth warm gold -> royal indigo-violet eclipse gradient)
    npn = _fbm_2d(sz, sz, 861, freqs=(4, 8, 16, 32))
    t = np.clip(xx * 0.85 + (npn - 0.5) * 0.22, 0.0, 1.0)
    pr = 0.96 * (1.0 - t) + 0.44 * t
    pg = 0.54 * (1.0 - t) + 0.18 * t
    pb = 0.08 * (1.0 - t) + 0.96 * t
    p_rgb = np.clip(np.stack([pr, pg, pb], axis=-1) * 255.0, 0, 255).astype(np.uint8)
    paths["penumbra_albedo"] = _save_tex(p_rgb, os.path.join(OUT_TEXTURES, "f8_custom_penumbra_seam_albedo.png"), tex_tpl, "albedo")
    paths["penumbra_emissive"] = _save_tex(p_rgb, os.path.join(OUT_TEXTURES, "f8_custom_penumbra_seam_emissive.png"), tex_tpl, "emissive")

    # 8. Glacial Rime Frost (pale ice-blue frosted crystal cap)
    nf = _fbm_2d(sz, sz, 871, freqs=(6, 12, 24, 48))
    fr = 0.52 + nf * 0.20
    fg = 0.72 + nf * 0.18
    fb = 0.94 + nf * 0.06
    f_rgb = np.clip(np.stack([fr, fg, fb], axis=-1) * 255.0, 0, 255).astype(np.uint8)
    f_nrm = _height_to_normal(nf, strength=2.8)
    f_met = np.zeros((sz, sz, 4), dtype=np.uint8)
    f_met[:, :, 3] = np.clip((0.78 + nf * 0.18) * 255.0, 0, 255).astype(np.uint8)
    paths["frost_albedo"] = _save_tex(f_rgb, os.path.join(OUT_TEXTURES, "f8_custom_glacial_frost_albedo.png"), tex_tpl, "albedo")
    paths["frost_normal"] = _save_tex(f_nrm, os.path.join(OUT_TEXTURES, "f8_custom_glacial_frost_normal.png"), tex_tpl, "normal")
    paths["frost_metallic"] = _save_tex(f_met, os.path.join(OUT_TEXTURES, "f8_custom_glacial_frost_metallic.png"), tex_tpl, "metallic", mode="RGBA")

    print(f"GENERATED {len(paths)} procedural 1K PBR textures in {OUT_TEXTURES}", flush=True)
    return paths


def _make_pbr_mat(name, albedo_p, normal_p=None, emissive_p=None, metallic=0.0, roughness=0.5, emission_strength=0.0):
    import bpy
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = nt.nodes.get("Principled BSDF")
    bsdf.inputs["Roughness"].default_value = roughness
    if "Metallic" in bsdf.inputs:
        bsdf.inputs["Metallic"].default_value = metallic

    def load_img(p, cs):
        im = bpy.data.images.load(p, check_existing=True)
        try:
            im.colorspace_settings.name = cs
        except Exception:
            pass
        return im

    tx = nt.nodes.new("ShaderNodeTexImage")
    tx.image = load_img(albedo_p, "sRGB")
    nt.links.new(tx.outputs["Color"], bsdf.inputs["Base Color"])

    if normal_p:
        ntx = nt.nodes.new("ShaderNodeTexImage")
        ntx.image = load_img(normal_p, "Non-Color")
        nm = nt.nodes.new("ShaderNodeNormalMap")
        nm.inputs["Strength"].default_value = 1.0
        nt.links.new(ntx.outputs["Color"], nm.inputs["Color"])
        nt.links.new(nm.outputs["Normal"], bsdf.inputs["Normal"])

    if emissive_p and emission_strength > 0.0:
        etx = nt.nodes.new("ShaderNodeTexImage")
        etx.image = load_img(emissive_p, "sRGB")
        es = bsdf.inputs.get("Emission Color") or bsdf.inputs.get("Emission")
        if es:
            nt.links.new(etx.outputs["Color"], es)
        if "Emission Strength" in bsdf.inputs:
            bsdf.inputs["Emission Strength"].default_value = emission_strength
    return mat


def _build_material_library(tex_paths, pass_num=1):
    return {
        "marble":   _make_pbr_mat("Mat_F8IvoryMarble",    tex_paths["marble_albedo"],   tex_paths["marble_normal"],   metallic=0.06, roughness=0.28),
        "gold":     _make_pbr_mat("Mat_F8GildedBronze",   tex_paths["gold_albedo"],     tex_paths["gold_normal"],     metallic=0.92, roughness=0.24),
        "amber":    _make_pbr_mat("Mat_F8SolarAmber",     tex_paths["amber_albedo"],    None,                         tex_paths["amber_emissive"],    metallic=0.05, roughness=0.18, emission_strength=3.6 if pass_num == 1 else 2.2),
        "alab":     _make_pbr_mat("Mat_F8AlabasterLotus", tex_paths["alab_albedo"],     tex_paths["alab_normal"],     tex_paths["alab_emissive"],     metallic=0.04, roughness=0.34, emission_strength=0.45 if pass_num == 1 else 0.52),
        "obs":      _make_pbr_mat("Mat_F8ObsidianBasalt", tex_paths["obs_albedo"],      tex_paths["obs_normal"],      metallic=0.18, roughness=0.34),
        "violet":   _make_pbr_mat("Mat_F8VioletIce",      tex_paths["violet_albedo"],   tex_paths["violet_normal"],   tex_paths["violet_emissive"],   metallic=0.08, roughness=0.18, emission_strength=3.2 if pass_num == 1 else 1.8),
        "penumbra": _make_pbr_mat("Mat_F8PenumbraSeam",   tex_paths["penumbra_albedo"], None,                         tex_paths["penumbra_emissive"], metallic=0.12, roughness=0.20, emission_strength=2.6 if pass_num == 1 else 1.9),
        "frost":    _make_pbr_mat("Mat_F8GlacialFrost",   tex_paths["frost_albedo"],    tex_paths["frost_normal"],    metallic=0.04, roughness=0.20),
    }


# ==============================================================================
# Shared Mesh Helpers
# ==============================================================================

def _bm_to_obj(bm, name, mat, smooth=True, box_uv_scale=None):
    import bpy, bmesh
    if box_uv_scale is not None:
        uv_layer = bm.loops.layers.uv.verify()
        for f in bm.faces:
            n = f.normal
            ax, ay, az = abs(n.x), abs(n.y), abs(n.z)
            for lp in f.loops:
                co = lp.vert.co
                if az >= ax and az >= ay:
                    lp[uv_layer].uv = (co.x * box_uv_scale, co.y * box_uv_scale)
                elif ax >= ay:
                    lp[uv_layer].uv = (co.y * box_uv_scale, co.z * box_uv_scale)
                else:
                    lp[uv_layer].uv = (co.x * box_uv_scale, co.z * box_uv_scale)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    if smooth:
        for p in me.polygons:
            p.use_smooth = True
    if not me.uv_layers:
        me.uv_layers.new(name="UVMap")
    else:
        me.uv_layers[0].name = "UVMap"
    obj = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(obj)
    obj.data.materials.append(mat)
    return obj


def _add_loft(bm, rings, cap_start=True, cap_end=True, uv_v_scale=1.0, closed_u=True):
    uv_layer = bm.loops.layers.uv.verify()
    n_seg = len(rings[0])
    v_rings = [[bm.verts.new(p) for p in ring] for ring in rings]
    n_r = len(v_rings)
    edge_count = n_seg if closed_u else n_seg - 1
    for i in range(n_r - 1):
        r0, r1 = v_rings[i], v_rings[i + 1]
        v0 = (i / float(max(1, n_r - 1))) * uv_v_scale
        v1 = ((i + 1) / float(max(1, n_r - 1))) * uv_v_scale
        for j in range(edge_count):
            jn = (j + 1) % n_seg
            u0 = j / float(n_seg)
            u1 = (j + 1) / float(n_seg)
            try:
                f = bm.faces.new([r0[j], r0[jn], r1[jn], r1[j]])
                f.loops[0][uv_layer].uv = (u0, v0)
                f.loops[1][uv_layer].uv = (u1, v0)
                f.loops[2][uv_layer].uv = (u1, v1)
                f.loops[3][uv_layer].uv = (u0, v1)
            except ValueError:
                pass
    if cap_start and len(v_rings[0]) >= 3:
        try:
            f = bm.faces.new(list(reversed(v_rings[0])))
            for k, lp in enumerate(f.loops):
                ang = k * 2.0 * math.pi / len(f.loops)
                lp[uv_layer].uv = (0.5 + 0.4 * math.cos(ang), 0.5 + 0.4 * math.sin(ang))
        except ValueError:
            pass
    if cap_end and len(v_rings[-1]) >= 3:
        try:
            f = bm.faces.new(v_rings[-1])
            for k, lp in enumerate(f.loops):
                ang = k * 2.0 * math.pi / len(f.loops)
                lp[uv_layer].uv = (0.5 + 0.4 * math.cos(ang), 0.5 + 0.4 * math.sin(ang))
        except ValueError:
            pass


def _add_box(bm, center, size, rot_euler=(0, 0, 0), bevel_amt=0.0):
    import bmesh
    from mathutils import Euler, Matrix
    xform = Matrix.Translation(center) @ Euler(rot_euler, "XYZ").to_matrix().to_4x4() @ Matrix.Diagonal((size[0], size[1], size[2], 1.0))
    ret = bmesh.ops.create_cube(bm, size=1.0, matrix=xform)
    verts = ret["verts"]
    if bevel_amt > 0.0:
        edges = list({e for v in verts for e in v.link_edges})
        bmesh.ops.bevel(bm, geom=edges, offset=bevel_amt, segments=2, affect="EDGES", clamp_overlap=True)
    return verts


def _add_cylinder_profile(bm, center_xy, profile_rz, segs=32, fluting=0.0, flute_n=16, rot_offset=0.0, uv_v_scale=1.0):
    from mathutils import Vector
    cx, cy = center_xy
    rings = []
    for r, z in profile_rz:
        ring = []
        for s in range(segs):
            a = s * 2.0 * math.pi / segs + rot_offset
            fl = 1.0 - fluting * (0.5 + 0.5 * math.cos(a * flute_n)) if fluting > 0 else 1.0
            rr = max(0.005, r * fl)
            ring.append(Vector((cx + math.cos(a) * rr, cy + math.sin(a) * rr, z)))
        rings.append(ring)
    _add_loft(bm, rings, cap_start=True, cap_end=True, uv_v_scale=uv_v_scale)


def _add_torus(bm, center, major_r, minor_r, maj_segs=48, min_segs=14, rot_euler=(0, 0, 0), arc_start=0.0, arc_end=2.0 * math.pi):
    from mathutils import Euler, Vector
    rot_m = Euler(rot_euler, "XYZ").to_matrix()
    is_full = abs((arc_end - arc_start) - 2.0 * math.pi) < 1e-4
    n_maj = maj_segs if is_full else maj_segs + 1
    rings = []
    for i in range(n_maj):
        u = i / float(maj_segs)
        theta = arc_start + (arc_end - arc_start) * u
        ct, st = math.cos(theta), math.sin(theta)
        c_pt = Vector((ct * major_r, 0.0, st * major_r))
        rad_dir = Vector((ct, 0.0, st))
        ring = []
        for j in range(min_segs):
            phi = j * 2.0 * math.pi / min_segs
            local_p = c_pt + rad_dir * (math.cos(phi) * minor_r) + Vector((0.0, math.sin(phi) * minor_r, 0.0))
            ring.append(center + rot_m @ local_p)
        rings.append(ring)
    if is_full:
        rings.append(rings[0][:])
    _add_loft(bm, rings, cap_start=(not is_full), cap_end=(not is_full), uv_v_scale=2.0)


def _add_crystal_spike(bm, base, direction, length, base_r, segs=6, tip_offset=0.02):
    from mathutils import Vector
    d = direction.normalized()
    ref = Vector((0, 0, 1)) if abs(d.z) < 0.9 else Vector((1, 0, 0))
    u = d.cross(ref).normalized()
    v = d.cross(u).normalized()
    rings = []
    for frac, rf in ((0.0, 0.85), (0.22, 1.0), (0.68, 0.62), (0.94, 0.18), (1.0, tip_offset)):
        p = base + d * (length * frac)
        ring = []
        for s in range(segs):
            a = s * 2.0 * math.pi / segs + frac * 0.12
            rr = max(0.008, base_r * rf * (0.90 + 0.18 * math.sin(s * 2.3)))
            ring.append(p + u * (math.cos(a) * rr) + v * (math.sin(a) * rr))
        rings.append(ring)
    _add_loft(bm, rings, cap_start=True, cap_end=True, uv_v_scale=1.5)


def _add_lotus_brazier(bm_marble, bm_gold, bm_alab, bm_amber, center_xy, z_base=0.0, scale=1.0, pass_num=1):
    from mathutils import Vector
    cx, cy = center_xy
    s = scale

    # Stepped marble plinth & fluted pedestal shaft
    ped_prof = [
        (0.62 * s, z_base + 0.00 * s),
        (0.62 * s, z_base + 0.16 * s),
        (0.50 * s, z_base + 0.22 * s),
        (0.46 * s, z_base + 0.34 * s),
        (0.28 * s, z_base + 0.44 * s),
        (0.23 * s, z_base + 0.85 * s),
        (0.30 * s, z_base + 1.05 * s),
        (0.46 * s, z_base + 1.22 * s),
        (0.52 * s, z_base + 1.32 * s),
    ]
    _add_cylinder_profile(bm_marble, (cx, cy), ped_prof, segs=20, fluting=0.06, flute_n=10)

    # Gilded collar rings on pedestal
    for rz, rr, mr in ((0.20, 0.56, 0.032), (0.44, 0.30, 0.028), (1.06, 0.33, 0.032), (1.30, 0.54, 0.036)):
        _add_torus(bm_gold, Vector((cx, cy, z_base + rz * s)), rr * s, mr * s, maj_segs=28, min_segs=10, rot_euler=(math.pi * 0.5, 0, 0))

    # Tripod scroll feet in gilded bronze
    for i in range(4):
        ang = i * math.pi * 0.5 + math.pi * 0.25
        fx = cx + math.cos(ang) * 0.42 * s
        fy = cy + math.sin(ang) * 0.42 * s
        _add_box(bm_gold, Vector((fx, fy, z_base + 0.28 * s)), (0.14 * s, 0.26 * s, 0.34 * s), rot_euler=(0.0, 0.0, ang + math.pi * 0.5), bevel_amt=0.02 * s)

    # Alabaster lotus blossom bowl (outer + inner cupped petals)
    bowl_z = z_base + 1.34 * s
    _add_cylinder_profile(
        bm_alab,
        (cx, cy),
        [(0.22 * s, bowl_z - 0.04 * s), (0.46 * s, bowl_z + 0.14 * s), (0.58 * s, bowl_z + 0.38 * s), (0.48 * s, bowl_z + 0.42 * s), (0.18 * s, bowl_z + 0.18 * s)],
        segs=20,
    )
    petal_layers = [(10 if pass_num == 1 else 12, 0.46, 0.58, 0.46, 0.0), (8 if pass_num == 1 else 10, 0.34, 0.44, 0.58, 0.32)]
    for n_pet, r_in, r_out, p_h, phase in petal_layers:
        for i in range(n_pet):
            a = i * 2.0 * math.pi / n_pet + phase
            ca, sa = math.cos(a), math.sin(a)
            px = cx + ca * ((r_in + r_out) * 0.46) * s
            py = cy + sa * ((r_in + r_out) * 0.46) * s
            # Sculpted curved petal blade (lofted diamond cross-section)
            base_p = Vector((cx + ca * r_in * s, cy + sa * r_in * s, bowl_z + 0.08 * s))
            mid_p = Vector((cx + ca * (r_out * 0.92) * s, cy + sa * (r_out * 0.92) * s, bowl_z + (p_h * 0.62) * s))
            tip_p = Vector((cx + ca * (r_out * 1.12) * s, cy + sa * (r_out * 1.12) * s, bowl_z + p_h * s))
            tan = Vector((-sa, ca, 0.0))
            rad = Vector((ca, sa, 0.0))
            rings = [
                [base_p - tan * (0.09 * s), base_p + rad * (0.04 * s), base_p + tan * (0.09 * s), base_p - rad * (0.03 * s)],
                [mid_p - tan * (0.16 * s),  mid_p + rad * (0.05 * s),  mid_p + tan * (0.16 * s),  mid_p - rad * (0.04 * s)],
                [tip_p - tan * (0.03 * s),  tip_p + rad * (0.02 * s),  tip_p + tan * (0.03 * s),  tip_p - rad * (0.02 * s)],
            ]
            _add_loft(bm_alab, rings, cap_start=True, cap_end=True, uv_v_scale=1.0)

    # Glowing amber lotus solar flame core
    _add_crystal_spike(bm_amber, Vector((cx, cy, bowl_z + 0.16 * s)), Vector((0, 0, 1)), 0.62 * s, 0.21 * s, segs=8)
    for fi in range(4):
        fa = fi * math.pi * 0.5 + 0.4
        fdir = Vector((math.cos(fa) * 0.36, math.sin(fa) * 0.36, 1.0)).normalized()
        _add_crystal_spike(bm_amber, Vector((cx + math.cos(fa) * 0.10 * s, cy + math.sin(fa) * 0.10 * s, bowl_z + 0.18 * s)), fdir, 0.40 * s, 0.09 * s, segs=6)


# ==============================================================================
# Custom Hero 1: f8_custom_solar_garden_colonnade (9.5 m tall)
# ==============================================================================

def build_solar_garden_colonnade(mats, pass_num=1):
    import bmesh
    from mathutils import Vector

    bm_marble = bmesh.new()
    bm_gold = bmesh.new()
    bm_alab = bmesh.new()
    bm_amber = bmesh.new()

    # 1. Grounded 2-tier stepped marble stylobate dais (ivory marble top surface exposed, perimeter gilded trim!)
    _add_box(bm_marble, Vector((0, 0, 0.16)), (11.2, 3.8, 0.32), bevel_amt=0.05)
    for sy in (-1, 1):
        _add_box(bm_gold, Vector((0, sy * 1.88, 0.30)), (11.18, 0.09, 0.07), bevel_amt=0.01)
        _add_box(bm_gold, Vector((0, sy * 1.58, 0.64)), (10.50, 0.09, 0.07), bevel_amt=0.01)
    for sx in (-1, 1):
        _add_box(bm_gold, Vector((sx * 5.58, 0, 0.30)), (0.09, 3.78, 0.07), bevel_amt=0.01)
        _add_box(bm_gold, Vector((sx * 5.24, 0, 0.64)), (0.09, 3.18, 0.07), bevel_amt=0.01)
    _add_box(bm_marble, Vector((0, 0, 0.50)), (10.5, 3.2, 0.34), bevel_amt=0.04)
    # Subtle recessed central sun-mosaic inlay strip flush in the marble floor
    if pass_num >= 2:
        _add_torus(bm_gold, Vector((0, 0, 0.675)), 1.05, 0.032, maj_segs=36, min_segs=8, rot_euler=(math.pi * 0.5, 0, 0))
        _add_torus(bm_amber, Vector((0, 0, 0.678)), 0.55, 0.022, maj_segs=28, min_segs=8, rot_euler=(math.pi * 0.5, 0, 0))

    # Low front & back threshold stairs leading through the colonnade arch
    for sy in (-1, 1):
        _add_box(bm_marble, Vector((0, sy * 2.08, 0.12)), (5.6, 0.62, 0.24), bevel_amt=0.03)
        _add_box(bm_gold,   Vector((0, sy * 2.38, 0.22)), (5.54, 0.06, 0.05))
        _add_box(bm_marble, Vector((0, sy * 1.72, 0.30)), (5.1, 0.50, 0.24), bevel_amt=0.03)
        _add_box(bm_gold,   Vector((0, sy * 1.96, 0.40)), (5.04, 0.06, 0.05))

    # 2. Monumental fluted main pillars (x = +-3.05m) & companion colonnade outer pillars (x = +-4.48m)
    plinth_top = 0.68
    main_shaft_top = 5.42
    outer_shaft_top = 4.95
    flute_segs = 32 if pass_num == 1 else 40

    for side in (-1, 1):
        # Main inner hero pillar
        px = side * 3.05
        _add_box(bm_marble, Vector((px, 0, plinth_top + 0.22)), (1.52, 1.52, 0.44), bevel_amt=0.05)
        _add_box(bm_gold,   Vector((px, 0, plinth_top + 0.46)), (1.38, 1.38, 0.08), bevel_amt=0.02)
        _add_cylinder_profile(bm_marble, (px, 0), [
            (0.60, plinth_top + 0.50),
            (0.66, plinth_top + 0.62),
            (0.56, plinth_top + 0.74),
            (0.52, plinth_top + 0.96),
            (0.47, main_shaft_top - 0.55),
            (0.44, main_shaft_top - 0.36),
        ], segs=flute_segs, fluting=0.085, flute_n=16)
        # Decorative gilded collar rings on main pillar shaft
        for cz, cr in ((plinth_top + 0.68, 0.63), (plinth_top + 1.85, 0.52), (plinth_top + 3.45, 0.49), (main_shaft_top - 0.38, 0.48)):
            _add_torus(bm_gold, Vector((px, 0, cz)), cr, 0.045, maj_segs=32, min_segs=10, rot_euler=(math.pi * 0.5, 0, 0))
        # Flared gilded + marble Anunnaki-Corinthian capital
        _add_cylinder_profile(bm_gold, (px, 0), [
            (0.47, main_shaft_top - 0.34),
            (0.60, main_shaft_top - 0.12),
            (0.76, main_shaft_top + 0.10),
        ], segs=24, fluting=0.09, flute_n=8)
        for v_ang in range(4):
            a = v_ang * math.pi * 0.5 + math.pi * 0.25
            vx = px + math.cos(a) * 0.68
            vy = math.sin(a) * 0.68
            _add_box(bm_gold, Vector((vx, vy, main_shaft_top + 0.08)), (0.20, 0.26, 0.28), rot_euler=(0, 0, a), bevel_amt=0.03)
        _add_box(bm_marble, Vector((px, 0, main_shaft_top + 0.28)), (1.58, 1.58, 0.24), bevel_amt=0.04)

        # Secondary outer colonnade pillar (creates rhythmic solar sanctuary wing)
        ox = side * 4.62
        _add_box(bm_marble, Vector((ox, 0, plinth_top + 0.18)), (1.10, 1.10, 0.36), bevel_amt=0.04)
        _add_cylinder_profile(bm_marble, (ox, 0), [
            (0.44, plinth_top + 0.36),
            (0.39, plinth_top + 0.56),
            (0.34, outer_shaft_top - 0.20),
        ], segs=28, fluting=0.075, flute_n=12)
        for cz, cr in ((plinth_top + 0.48, 0.44), (plinth_top + 2.55, 0.38), (outer_shaft_top - 0.22, 0.37)):
            _add_torus(bm_gold, Vector((ox, 0, cz)), cr, 0.036, maj_segs=24, min_segs=10, rot_euler=(math.pi * 0.5, 0, 0))
        _add_cylinder_profile(bm_gold, (ox, 0), [
            (0.36, outer_shaft_top - 0.18),
            (0.54, outer_shaft_top + 0.14),
        ], segs=20, fluting=0.08, flute_n=8)
        _add_box(bm_marble, Vector((ox, 0, outer_shaft_top + 0.28)), (1.18, 1.18, 0.22), bevel_amt=0.03)

        # Wing entablature beam linking outer pillar to main pillar
        wx = side * 3.84
        _add_box(bm_marble, Vector((wx, 0, outer_shaft_top + 0.54)), (2.05, 1.24, 0.36), bevel_amt=0.03)
        _add_box(bm_gold,   Vector((wx, 0, outer_shaft_top + 0.76)), (2.14, 1.34, 0.09), bevel_amt=0.02)
        # Carved amber glow medallion on side wing fascia
        for sy in (-1, 1):
            _add_torus(bm_gold, Vector((wx, sy * 0.65, outer_shaft_top + 0.54)), 0.16, 0.03, maj_segs=20, min_segs=8)
            _add_cylinder_profile(bm_amber, (wx, sy * 0.62), [(0.11, outer_shaft_top + 0.44), (0.11, outer_shaft_top + 0.64)], segs=12)

        # Graceful gilded filigree wing balustrade between inner & outer pillars (keeps center totally open)
        _add_box(bm_marble, Vector((wx, 0, plinth_top + 0.42)), (1.02, 0.36, 0.84), bevel_amt=0.03)
        _add_box(bm_gold,   Vector((wx, 0, plinth_top + 0.86)), (1.12, 0.44, 0.08), bevel_amt=0.02)
        if pass_num >= 2:
            for bi in (-0.30, 0.0, 0.30):
                _add_torus(bm_gold, Vector((wx + bi, 0, plinth_top + 0.45)), 0.13, 0.024, maj_segs=18, min_segs=8)

    # 3. Monumental Coffered Semicircular Arch spanning x = -2.55 .. +2.55
    arch_center_z = 3.25
    arch_r = 2.58
    arch_segs = 28 if pass_num == 1 else 36
    # Arch ring using lofted beveled profile
    rings_m = []
    rings_g_in = []
    rings_g_out = []
    for i in range(arch_segs + 1):
        u = i / float(arch_segs)
        theta = u * math.pi  # 0 (right) -> pi (left)
        ct, st = math.cos(theta), math.sin(theta)
        # Main marble archivolt
        r0, r1 = arch_r, arch_r + 0.58
        hy = 0.62
        rings_m.append([
            Vector((ct * r0, -hy, arch_center_z + st * r0)),
            Vector((ct * r0,  hy, arch_center_z + st * r0)),
            Vector((ct * r1,  hy, arch_center_z + st * r1)),
            Vector((ct * r1, -hy, arch_center_z + st * r1)),
        ])
        # Inner gilded soffit molding
        ri0, ri1 = arch_r - 0.06, arch_r + 0.08
        rings_g_in.append([
            Vector((ct * ri0, -hy - 0.06, arch_center_z + st * ri0)),
            Vector((ct * ri0,  hy + 0.06, arch_center_z + st * ri0)),
            Vector((ct * ri1,  hy + 0.06, arch_center_z + st * ri1)),
            Vector((ct * ri1, -hy - 0.06, arch_center_z + st * ri1)),
        ])
        # Outer gilded rim molding
        ro0, ro1 = arch_r + 0.55, arch_r + 0.68
        rings_g_out.append([
            Vector((ct * ro0, -hy - 0.08, arch_center_z + st * ro0)),
            Vector((ct * ro0,  hy + 0.08, arch_center_z + st * ro0)),
            Vector((ct * ro1,  hy + 0.08, arch_center_z + st * ro1)),
            Vector((ct * ro1, -hy - 0.08, arch_center_z + st * ro1)),
        ])
    _add_loft(bm_marble, rings_m, cap_start=True, cap_end=True, uv_v_scale=3.0)
    _add_loft(bm_gold, rings_g_in, cap_start=True, cap_end=True, uv_v_scale=3.0)
    _add_loft(bm_gold, rings_g_out, cap_start=True, cap_end=True, uv_v_scale=3.0)

    # Keystone & golden rosette bosses along both arch faces
    for i in range(1, arch_segs, 3 if pass_num == 1 else 2):
        u = i / float(arch_segs)
        theta = u * math.pi
        ct, st = math.cos(theta), math.sin(theta)
        rm = arch_r + 0.29
        for sy in (-1, 1):
            _add_box(bm_gold, Vector((ct * rm, sy * 0.65, arch_center_z + st * rm)), (0.14, 0.08, 0.14), rot_euler=(0, theta, 0), bevel_amt=0.02)
        if pass_num >= 2:
            # Coffered soffit amber star stud inside the arch vault
            _add_box(bm_amber, Vector((ct * (arch_r - 0.02), 0.0, arch_center_z + st * (arch_r - 0.02))), (0.12, 0.22, 0.06), rot_euler=(0, theta, 0))

    # Gilded sculpted keystone at apex of arch
    _add_box(bm_gold, Vector((0, 0, arch_center_z + arch_r + 0.34)), (0.64, 1.56, 0.92), bevel_amt=0.06)
    _add_crystal_spike(bm_amber, Vector((0, 0, arch_center_z + arch_r + 0.02)), Vector((0, 0, 1)), 0.56, 0.14, segs=6)

    # 4. Grand Horizontal Entablature & Sunburst Carved Lintel (above pillars)
    ent_z = 6.08
    _add_box(bm_marble, Vector((0, 0, ent_z)), (8.20, 1.66, 0.54), bevel_amt=0.05)
    _add_box(bm_gold,   Vector((0, 0, ent_z - 0.28)), (8.36, 1.78, 0.10), bevel_amt=0.02)
    _add_box(bm_marble, Vector((0, 0, ent_z + 0.52)), (8.80, 1.98, 0.52), bevel_amt=0.05)
    # Projecting upper cornice cap
    _add_box(bm_gold,   Vector((0, 0, ent_z + 0.84)), (9.16, 2.18, 0.16), bevel_amt=0.03)
    _add_box(bm_marble, Vector((0, 0, ent_z + 1.00)), (9.32, 2.28, 0.18), bevel_amt=0.04)

    # Dentil blocks along frieze underside (classic AAA architectural read)
    n_dent = 18 if pass_num == 1 else 24
    for i in range(n_dent):
        dx = -4.15 + i * (8.30 / float(n_dent - 1))
        for sy in (-1, 1):
            _add_box(bm_gold, Vector((dx, sy * 0.98, ent_z + 0.25)), (0.16, 0.14, 0.16), bevel_amt=0.02)

    # Carved Sunburst Lintel frieze (front & back relief!)
    sb_z = ent_z + 0.50
    for sy in (-1, 1):
        face_y = sy * 1.02
        _add_torus(bm_gold, Vector((0, face_y, sb_z)), 0.44, 0.055, maj_segs=28, min_segs=10)
        # Glowing warm amber solar lens recessed in center of lintel
        _add_box(bm_amber, Vector((0, sy * 0.98, sb_z)), (0.42, 0.12, 0.42), rot_euler=(0, math.pi * 0.25, 0), bevel_amt=0.03)
        # Fanning sculpted sunburst rays left & right across the lintel
        n_rays = 14 if pass_num == 1 else 18
        for ri in range(n_rays):
            ang = math.pi * 0.04 + (ri / float(n_rays - 1)) * (math.pi * 0.92)
            rlen = 1.65 if ri % 2 == 0 else 1.15
            ca, sa = math.cos(ang), math.sin(ang)
            rx = ca * (0.50 + rlen * 0.45)
            rz = sb_z + sa * (0.12 + rlen * 0.10)
            _add_box(bm_gold, Vector((rx, face_y, rz)), (rlen * 0.85, 0.10, 0.09 if ri % 2 == 0 else 0.06), rot_euler=(0, -sa * 0.22 * (1 if ca >= 0 else -1), 0), bevel_amt=0.015)

    # Fluted marble finials flanking the cornice above outer pillars
    for side in (-1, 1):
        fx = side * 4.62
        _add_cylinder_profile(bm_gold, (fx, 0), [(0.36, outer_shaft_top + 0.80), (0.28, outer_shaft_top + 1.04), (0.10, outer_shaft_top + 1.56)], segs=12)
        _add_crystal_spike(bm_amber, Vector((fx, 0, outer_shaft_top + 1.38)), Vector((0, 0, 1)), 0.44, 0.14, segs=6)
        # Arch spandrel sunburst relief medallions filling upper corners between arch & entablature
        if pass_num >= 2:
            for sy in (-1, 1):
                _add_torus(bm_gold, Vector((side * 2.18, sy * 0.66, 5.42)), 0.30, 0.04, maj_segs=24, min_segs=8)
                _add_cylinder_profile(bm_marble, (side * 2.18, sy * 0.60), [(0.26, 5.20), (0.26, 5.64)], segs=16)

    # 5. Crowning Golden Sun-Dial Crest (reaches ~9.5 m apex!)
    crest_z = ent_z + 2.18  # ~8.26m center
    # Sculpted crest pedestal saddle
    _add_box(bm_marble, Vector((0, 0, ent_z + 1.24)), (2.80, 1.18, 0.34), bevel_amt=0.05)
    _add_box(bm_gold,   Vector((0, 0, ent_z + 1.44)), (2.40, 0.92, 0.14), bevel_amt=0.03)
    # Concentric gilded astrolabe sundial rings
    _add_torus(bm_gold, Vector((0, 0, crest_z)), 1.02, 0.095, maj_segs=48, min_segs=14)
    _add_torus(bm_gold, Vector((0, 0, crest_z)), 0.72, 0.055, maj_segs=40, min_segs=12, rot_euler=(0, 0.35, 0.32))
    if pass_num >= 2:
        _add_torus(bm_alab, Vector((0, 0, crest_z)), 0.86, 0.042, maj_segs=44, min_segs=10)
    # Radiant golden sunburst halo spikes around outer dial ring
    n_sp = 12 if pass_num == 1 else 16
    for i in range(n_sp):
        a = i * 2.0 * math.pi / n_sp
        ca, sa = math.cos(a), math.sin(a)
        slen = 0.68 if i % 2 == 0 else 0.38
        base = Vector((ca * 1.02, 0, crest_z + sa * 1.02))
        _add_crystal_spike(bm_gold, base, Vector((ca, 0, sa)), slen, 0.085 if i % 2 == 0 else 0.055, segs=4)
    # Vertical gnomon spire & crisp faceted glowing solar orb (NO hourglass spikes!)
    _add_crystal_spike(bm_gold, Vector((0, 0, ent_z + 1.42)), Vector((0, 0, 1)), 2.22, 0.068, segs=6)
    _add_crystal_spike(bm_gold, Vector((-0.98, 0, crest_z)), Vector((1, 0, 0)), 1.96, 0.05, segs=6)
    from mathutils import Matrix
    orb_ret = bmesh.ops.create_icosphere(bm_amber, subdivisions=2, radius=0.40, matrix=Matrix.Translation(Vector((0, 0, crest_z))))
    for v in orb_ret["verts"]:
        for lp in v.link_loops:
            uv_l = bm_amber.loops.layers.uv.verify()
            lp[uv_l].uv = (0.5 + v.co.x, 0.5 + v.co.z)
    _add_torus(bm_gold, Vector((0, 0, crest_z)), 0.43, 0.032, maj_segs=28, min_segs=8, rot_euler=(math.pi * 0.5, 0, 0))
    _add_torus(bm_gold, Vector((0, 0, crest_z)), 0.43, 0.030, maj_segs=28, min_segs=8, rot_euler=(0, math.pi * 0.5, 0))

    # 6. Flanking Alabaster Lotus Braziers (front wings of the stylobate, center arch completely open!)
    for side in (-1, 1):
        _add_lotus_brazier(bm_marble, bm_gold, bm_alab, bm_amber, (side * 4.78, -1.24), z_base=0.66, scale=0.88, pass_num=pass_num)
        if pass_num >= 2:
            # Mirror pair on rear edge for true 360-degree sanctuary grandeur
            _add_lotus_brazier(bm_marble, bm_gold, bm_alab, bm_amber, (side * 4.78, 1.24), z_base=0.66, scale=0.88, pass_num=pass_num)

    objs = [
        _bm_to_obj(bm_marble, "Colonnade_IvoryMarble", mats["marble"], smooth=False, box_uv_scale=0.35),
        _bm_to_obj(bm_gold,   "Colonnade_GildedBronze", mats["gold"], smooth=True, box_uv_scale=0.65),
        _bm_to_obj(bm_alab,   "Colonnade_AlabasterLotus", mats["alab"], smooth=True, box_uv_scale=0.90),
        _bm_to_obj(bm_amber,  "Colonnade_SolarAmber", mats["amber"], smooth=True, box_uv_scale=1.0),
    ]
    return objs


# ==============================================================================
# Custom Hero 2: f8_custom_penumbra_ridge_obelisk (12.0 m tall)
# ==============================================================================

def _build_half_disk_tier(bm, r_outer, z0, z1, side_sign, segs=24, s_amp=0.18):
    """Builds a semicircular dais tier split along a subtle Yin-Yang S-curve seam."""
    from mathutils import Vector
    top_ring = []
    bot_ring = []
    # Arc on outer edge
    for i in range(segs + 1):
        u = i / float(segs)
        # side_sign = -1 -> left (pi/2 .. 3pi/2), +1 -> right (-pi/2 .. pi/2)
        if side_sign < 0:
            ang = math.pi * 0.5 + u * math.pi
        else:
            ang = -math.pi * 0.5 + u * math.pi
        x = math.cos(ang) * r_outer
        y = math.sin(ang) * r_outer
        bot_ring.append(Vector((x, y, z0)))
        top_ring.append(Vector((x, y, z1)))
    # Return along Yin-Yang S-curve seam
    n_seam = 10
    for i in range(1, n_seam):
        v = i / float(n_seam)
        t = (1.0 - 2.0 * v) if side_sign < 0 else (2.0 * v - 1.0)
        y = t * r_outer
        sx = math.sin(t * math.pi) * r_outer * s_amp
        gap = side_sign * 0.045
        bot_ring.append(Vector((sx + gap, y, z0)))
        top_ring.append(Vector((sx + gap, y, z1)))
    _add_loft(bm, [bot_ring, top_ring], cap_start=True, cap_end=True, uv_v_scale=0.6)


def _build_split_obelisk_half(bm_body, bm_trim, bm_vein, side_sign, z_base=0.92, height=8.45, pass_num=1):
    """Builds either the gilded solar marble left half (-1) or frosted obsidian right half (+1)."""
    from mathutils import Vector
    gap_half = 0.22 if side_sign < 0 else 0.22
    # Vertical sections: (z_rel, inner_gap_extra, outer_w, depth_y)
    if side_sign < 0:
        # Sleek beveled solar marble half
        secs = [
            (0.00, 0.00, 1.32, 1.18),
            (0.14, 0.00, 1.18, 1.06),
            (0.45, 0.02, 1.02, 0.94),
            (0.76, 0.04, 0.84, 0.80),
            (0.89, 0.05, 0.72, 0.68),
            (1.00, 0.08, 0.08, 0.14),
        ]
    else:
        # Rugged jagged obsidian basalt half with sharp step shoulders
        secs = [
            (0.00, 0.00, 1.40, 1.24),
            (0.16, 0.00, 1.26, 1.14),
            (0.36, 0.02, 1.14, 1.02),
            (0.54, 0.03, 0.96, 0.92),
            (0.74, 0.05, 0.86, 0.80),
            (0.88, 0.06, 0.68, 0.64),
            (1.00, 0.09, 0.08, 0.16),
        ]

    rings = []
    for z_rel, ge, ow, dy in secs:
        z = z_base + z_rel * height
        x_in = side_sign * (gap_half + ge)
        x_out = side_sign * (gap_half + ge + ow)
        # Beveled 6-point cross-section
        x_mid = x_out - side_sign * (ow * 0.22)
        if side_sign < 0:
            ring = [
                Vector((x_in,  -dy * 0.50, z)),
                Vector((x_in,   dy * 0.50, z)),
                Vector((x_mid,  dy * 0.56, z)),
                Vector((x_out,  dy * 0.28, z)),
                Vector((x_out, -dy * 0.28, z)),
                Vector((x_mid, -dy * 0.56, z)),
            ]
        else:
            # Slight angular asymmetry so basalt silhouette feels hand-fractured
            jit = math.sin(z_rel * 13.0) * 0.06
            ring = [
                Vector((x_in,  -dy * 0.52, z)),
                Vector((x_mid, -dy * 0.58, z)),
                Vector((x_out + jit, -dy * 0.24, z)),
                Vector((x_out - jit,  dy * 0.30, z)),
                Vector((x_mid,  dy * 0.56, z)),
                Vector((x_in,   dy * 0.50, z)),
            ]
        rings.append(ring)
    _add_loft(bm_body, rings, cap_start=True, cap_end=True, uv_v_scale=2.2)

    # Inner glowing fissure vein strips lining the cloven gap face
    n_v = 7 if pass_num == 1 else 10
    for i in range(n_v):
        zf = z_base + 0.45 + (i / float(n_v)) * (height * 0.80)
        vy = math.sin(i * 1.9 + (0 if side_sign < 0 else 1.5)) * 0.28
        _add_box(bm_vein, Vector((side_sign * (gap_half + 0.02), vy, zf)), (0.09, 0.14, 0.72), bevel_amt=0.01)

    # Exterior sleek diagonal fracture veins & stepped shoulder ribs (NO cross shapes!)
    for sy in (-1, 1):
        y_face = sy * 0.56
        # Lower sweeping diagonal fracture lightning vein (solar gold on left, electric violet on right)
        pts_a = [
            (0.14, 0.72, 0.08),
            (0.28, 0.42, 0.07),
            (0.42, 0.62, 0.06),
            (0.58, 0.34, 0.055),
            (0.74, 0.50, 0.05),
        ]
        for k in range(len(pts_a) - 1):
            z0 = z_base + pts_a[k][0] * height
            z1 = z_base + pts_a[k + 1][0] * height
            x0 = side_sign * (gap_half + pts_a[k][1])
            x1 = side_sign * (gap_half + pts_a[k + 1][1])
            y0 = sy * (0.52 - pts_a[k][0] * 0.14)
            y1 = sy * (0.52 - pts_a[k + 1][0] * 0.14)
            dx_s, dy_s, dz_s = x1 - x0, y1 - y0, z1 - z0
            seg_len = math.sqrt(dx_s * dx_s + dy_s * dy_s + dz_s * dz_s)
            mid_p = Vector(((x0 + x1) * 0.5, (y0 + y1) * 0.5, (z0 + z1) * 0.5))
            pitch = -math.atan2(dx_s, dz_s)
            _add_box(bm_vein, mid_p, (pts_a[k][2], 0.07, seg_len + 0.06), rot_euler=(0.0, pitch, 0.0), bevel_amt=0.01)
        # Sleek angled stepped collar band brackets flanking the outer shoulder
        for step_z, bw in ((0.24, 0.48), (0.54, 0.40), (0.80, 0.32)):
            z = z_base + step_z * height
            x_c = side_sign * (gap_half + 0.72 - step_z * 0.28)
            _add_box(bm_trim, Vector((x_c, sy * (0.52 - step_z * 0.14), z)), (bw, 0.09, 0.11), rot_euler=(0.0, side_sign * 0.24, 0.0), bevel_amt=0.02)


def build_penumbra_ridge_obelisk(mats, pass_num=1):
    import bmesh
    from mathutils import Vector

    bm_marble = bmesh.new()
    bm_gold = bmesh.new()
    bm_amber = bmesh.new()
    bm_obs = bmesh.new()
    bm_frost = bmesh.new()
    bm_violet = bmesh.new()
    bm_penumbra = bmesh.new()

    # 1. Split Yin-Yang stepped circular dais (solar marble left, obsidian basalt right, S-curve seam!)
    tiers = [(2.96, 0.00, 0.34), (2.42, 0.34, 0.66), (1.92, 0.66, 0.96)]
    dais_segs = 24 if pass_num == 1 else 32
    for r, z0, z1 in tiers:
        _build_half_disk_tier(bm_marble, r, z0, z1, side_sign=-1, segs=dais_segs, s_amp=0.18)
        _build_half_disk_tier(bm_obs,    r, z0, z1, side_sign=+1, segs=dais_segs, s_amp=0.18)
        # Rim accents matching each hemisphere
        _add_torus(bm_gold, Vector((0, 0, z1)), r - 0.03, 0.045, maj_segs=28, min_segs=10,
                   rot_euler=(math.pi * 0.5, 0, 0), arc_start=math.pi * 0.5, arc_end=math.pi * 1.5)
        _add_torus(bm_violet, Vector((0, 0, z1)), r - 0.03, 0.038, maj_segs=28, min_segs=10,
                   rot_euler=(math.pi * 0.5, 0, 0), arc_start=-math.pi * 0.5, arc_end=math.pi * 0.5)

    # Winding glowing S-curve Penumbra Seam inlaid right through the dais center
    n_s = 18
    for i in range(n_s):
        t = -0.95 + (i / float(n_s - 1)) * 1.90
        y = t * 2.75
        sx = math.sin(t * math.pi) * 2.75 * 0.18
        _add_box(bm_penumbra, Vector((sx, y, 0.98)), (0.14, 0.34, 0.08), bevel_amt=0.01)
        _add_box(bm_penumbra, Vector((sx, y, 0.36)), (0.14, 0.34, 0.08), bevel_amt=0.01)

    # 2. Cloven Twin Obelisk Shafts (Left: gilded solar marble | Right: frosted obsidian basalt)
    _build_split_obelisk_half(bm_marble, bm_gold, bm_amber, side_sign=-1, z_base=0.92, height=8.35, pass_num=pass_num)
    _build_split_obelisk_half(bm_obs, bm_frost, bm_violet, side_sign=+1, z_base=0.92, height=8.55, pass_num=pass_num)

    # Gilded solar flare fin plates flanking the left half
    for i, fz in enumerate((2.1, 4.1, 6.2)):
        flen = 1.15 - i * 0.22
        _add_crystal_spike(bm_gold, Vector((-1.10 + i * 0.16, 0.0, fz)), Vector((-0.82, 0.0, 0.58)), flen, 0.16 - i * 0.02, segs=4)
        if pass_num >= 2:
            _add_crystal_spike(bm_amber, Vector((-1.02 + i * 0.16, 0.0, fz + 0.15)), Vector((-0.90, 0.0, 0.44)), flen * 0.65, 0.09, segs=5)

    # Glacial frost shelves & electric-violet crystal spines erupting from the obsidian right half
    obs_clusters = [
        (Vector((1.42,  0.24, 1.32)), Vector((0.46,  0.14, 0.88)), 1.55, 0.26),
        (Vector((1.28, -0.36, 2.85)), Vector((0.68, -0.22, 0.72)), 1.38, 0.22),
        (Vector((1.08,  0.34, 4.95)), Vector((0.72,  0.22, 0.66)), 1.24, 0.19),
        (Vector((0.92, -0.24, 6.85)), Vector((0.60, -0.18, 0.78)), 1.02, 0.16),
    ]
    for bpos, bdir, blen, br in obs_clusters:
        _add_crystal_spike(bm_violet, bpos, bdir, blen, br, segs=6)
        _add_crystal_spike(bm_frost, bpos + Vector((0, 0, -0.16)), Vector((bdir.x * 0.8, -bdir.y, bdir.z + 0.2)), blen * 0.62, br * 0.72, segs=5)

    if pass_num >= 2:
        # Extra frost caps & glowing base ground shards grounding the duality
        for fi in range(5):
            fa = -math.pi * 0.42 + fi * 0.50
            fx = math.cos(fa) * 2.15
            fy = math.sin(fa) * 2.15
            _add_crystal_spike(bm_frost if fi % 2 == 0 else bm_violet, Vector((fx, fy, 0.64)), Vector((math.cos(fa) * 0.35, math.sin(fa) * 0.35, 1.0)), 0.92 + (fi % 2) * 0.38, 0.20, segs=6)
        for si in range(4):
            sa = math.pi * 0.62 + si * 0.52
            sx = math.cos(sa) * 2.12
            sy = math.sin(sa) * 2.12
            _add_box(bm_gold, Vector((sx, sy, 0.92)), (0.28, 0.28, 0.58), rot_euler=(0, 0, sa), bevel_amt=0.04)
            _add_crystal_spike(bm_amber, Vector((sx, sy, 1.18)), Vector((0, 0, 1)), 0.54, 0.13, segs=6)

    # 3. Three Forged Eclipse Tension Clasps spanning the central cloven fissure (uniting both halves)
    for cz, cr, mr in ((3.25, 0.74, 0.085), (5.65, 0.64, 0.075), (7.95, 0.52, 0.068)):
        _add_torus(bm_gold, Vector((0, 0, cz)), cr, mr, maj_segs=32, min_segs=10,
                   rot_euler=(math.pi * 0.5, 0, 0), arc_start=math.pi * 0.45, arc_end=math.pi * 1.55)
        _add_torus(bm_frost, Vector((0, 0, cz)), cr, mr, maj_segs=32, min_segs=10,
                   rot_euler=(math.pi * 0.5, 0, 0), arc_start=-math.pi * 0.55, arc_end=math.pi * 0.55)
        # Central eclipse bridge nexus bead
        _add_box(bm_penumbra, Vector((0, 0, cz)), (0.46, 0.32, 0.18), bevel_amt=0.03)

    # Central vertical Penumbra filament rising through the fissure into the floating crown corona
    _add_crystal_spike(bm_penumbra, Vector((0, 0, 1.12)), Vector((0, 0, 1)), 9.25, 0.065, segs=8)

    # 4. Crowning Floating Eclipse Ring Corona (reaches ~12.0 m apex!)
    crown_z = 10.42
    # Left golden solar half-corona & right violet-ice umbral half-corona
    _add_torus(bm_gold, Vector((0, 0, crown_z)), 1.48, 0.115, maj_segs=48, min_segs=14,
               arc_start=math.pi * 0.5, arc_end=math.pi * 1.5)
    _add_torus(bm_obs, Vector((0, 0, crown_z)), 1.48, 0.115, maj_segs=48, min_segs=14,
               arc_start=-math.pi * 0.5, arc_end=math.pi * 0.5)
    # Glowing inner diamond-ring eclipse rim
    _add_torus(bm_amber, Vector((0, 0, crown_z)), 1.24, 0.052, maj_segs=40, min_segs=12,
               arc_start=math.pi * 0.5, arc_end=math.pi * 1.5)
    _add_torus(bm_violet, Vector((0, 0, crown_z)), 1.24, 0.052, maj_segs=40, min_segs=12,
               arc_start=-math.pi * 0.5, arc_end=math.pi * 0.5)

    # Diagonal secondary astrolabe ring framing the eclipse core in 3D space
    _add_torus(bm_penumbra, Vector((0, 0, crown_z)), 1.72, 0.036, maj_segs=52, min_segs=10, rot_euler=(0.48, 0.36, 0.55))

    # Central dark eclipse disk — UPRIGHT facing viewer (+Y/-Y) inside the vertical corona ring!
    from mathutils import Euler, Matrix
    ec_segs = 36
    ec_r = 0.80
    ec_t = 0.14
    front_ring = [Vector((math.cos(i * 2.0 * math.pi / ec_segs) * ec_r, -ec_t, crown_z + math.sin(i * 2.0 * math.pi / ec_segs) * ec_r)) for i in range(ec_segs)]
    back_ring  = [Vector((math.cos(i * 2.0 * math.pi / ec_segs) * ec_r,  ec_t, crown_z + math.sin(i * 2.0 * math.pi / ec_segs) * ec_r)) for i in range(ec_segs)]
    _add_loft(bm_obs, [front_ring, back_ring], cap_start=True, cap_end=True, uv_v_scale=1.0)
    # Blazing golden solar rim (left) + royal electric-violet rim (right) framing the dark eclipse moon
    _add_torus(bm_amber,  Vector((0, 0, crown_z)), ec_r + 0.04, 0.068, maj_segs=36, min_segs=10,
               arc_start=math.pi * 0.5, arc_end=math.pi * 1.5)
    _add_torus(bm_violet, Vector((0, 0, crown_z)), ec_r + 0.04, 0.068, maj_segs=36, min_segs=10,
               arc_start=-math.pi * 0.5, arc_end=math.pi * 0.5)

    # Solar flame spikes fanning left + umbral ice spikes fanning right from the floating corona
    n_rays = 7 if pass_num == 1 else 9
    for i in range(n_rays):
        frac = i / float(n_rays - 1)
        # Left solar arc
        a_l = math.pi * 0.55 + frac * math.pi * 0.90
        rl = 0.62 if i % 2 == 0 else 0.38
        _add_crystal_spike(bm_gold if i % 2 == 0 else bm_amber, Vector((math.cos(a_l) * 1.48, 0, crown_z + math.sin(a_l) * 1.48)), Vector((math.cos(a_l), 0, math.sin(a_l))), rl, 0.09, segs=4)
        # Right umbral ice arc
        a_r = -math.pi * 0.45 + frac * math.pi * 0.90
        _add_crystal_spike(bm_frost if i % 2 == 0 else bm_violet, Vector((math.cos(a_r) * 1.48, 0, crown_z + math.sin(a_r) * 1.48)), Vector((math.cos(a_r), 0, math.sin(a_r))), rl * 1.05, 0.085, segs=5)

    # Crown zenith eclipse needle spire (sets clean ~12.0 m tip)
    _add_crystal_spike(bm_penumbra, Vector((0, 0, crown_z + 1.44)), Vector((0, 0, 1)), 0.58, 0.09, segs=6)

    objs = [
        _bm_to_obj(bm_marble,   "Obelisk_SolarMarble",    mats["marble"],   smooth=False, box_uv_scale=0.40),
        _bm_to_obj(bm_gold,     "Obelisk_GildedBronze",   mats["gold"],     smooth=True,  box_uv_scale=0.70),
        _bm_to_obj(bm_amber,    "Obelisk_SolarAmber",     mats["amber"],    smooth=True,  box_uv_scale=1.0),
        _bm_to_obj(bm_obs,      "Obelisk_ObsidianBasalt", mats["obs"],      smooth=False, box_uv_scale=0.42),
        _bm_to_obj(bm_frost,    "Obelisk_GlacialFrost",   mats["frost"],    smooth=False, box_uv_scale=0.65),
        _bm_to_obj(bm_violet,   "Obelisk_VioletIce",      mats["violet"],   smooth=True,  box_uv_scale=1.0),
        _bm_to_obj(bm_penumbra, "Obelisk_PenumbraSeam",   mats["penumbra"], smooth=True,  box_uv_scale=0.8),
    ]
    return objs


def _finalize_and_export(objs, cid, target_dim, scale_axis, fbx_tpl, max_bytes=MAX_CUSTOM_FBX_BYTES):
    import bpy
    from mathutils import Matrix, Vector

    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    if len(objs) > 1:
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
    if scale_axis == "span_x":
        sc = target_dim / max(dx, 1e-4)
    else:
        sc = target_dim / max(dz, 1e-4)
    obj.data.transform(Matrix.Scale(sc, 4) @ Matrix.Translation(Vector((-cx, -cy, -min_z))))
    obj.data.update()

    fbx_out = os.path.join(OUT_MODELS, f"{cid}.fbx")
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
    write_fbx_meta(fbx_out, fbx_tpl, f"Models/EnvironmentKit/Phase8/{cid}.fbx")
    sz = os.path.getsize(fbx_out)
    polys = len(obj.data.polygons)
    verts = len(obj.data.vertices)
    print(f"  CUSTOM EXPORT {cid}.fbx: {sz/1e6:.2f} MB | {polys:,} polys | {verts:,} verts | dims=({dx*sc:.2f}, {dy*sc:.2f}, {dz*sc:.2f})m", flush=True)
    if sz >= max_bytes:
        raise RuntimeError(f"Custom FBX {cid} exceeded cap: {sz} bytes")
    return obj, sz, polys, verts


# ==============================================================================
# Custom Pair Studio Render (Cycles CPU, dramatic Solar-Amber vs Violet-Ice)
# ==============================================================================

def render_custom_pair(out_png, pass_label):
    import bpy
    from mathutils import Vector
    from PIL import Image, ImageDraw, ImageFont

    entries = [
        ("f8_custom_solar_garden_colonnade", "SOLAR GARDEN COLONNADE (9.5 m)",   (0.46, -1.08, 0.24), 2.55),
        ("f8_custom_penumbra_ridge_obelisk", "PENUMBRA RIDGE OBELISK (12.0 m)",  (0.32, -1.16, 0.16), 3.18),
    ]
    tmp_paths = []
    for cid, title, cam_dir, dist_mult in entries:
        bpy.ops.wm.read_factory_settings(use_empty=True)
        scene = bpy.context.scene
        scene.render.engine = "CYCLES"
        scene.cycles.device = "CPU"
        scene.cycles.samples = 24
        scene.cycles.use_denoising = False
        scene.cycles.max_bounces = 3
        scene.cycles.diffuse_bounces = 2
        scene.cycles.glossy_bounces = 2
        scene.render.resolution_x = 800
        scene.render.resolution_y = 560
        scene.render.image_settings.file_format = "PNG"
        scene.view_settings.view_transform = "Filmic"
        scene.view_settings.look = "Medium High Contrast"
        scene.view_settings.exposure = 0.22

        world = bpy.data.worlds.new("EclipseStudio")
        scene.world = world
        world.use_nodes = True
        bg = world.node_tree.nodes.get("Background")
        bg.inputs["Color"].default_value = (0.042, 0.036, 0.072, 1.0)
        bg.inputs["Strength"].default_value = 0.72

        # Warm solar key light from left-front
        k = bpy.data.lights.new("SolarKey", "AREA")
        k.energy = 820.0; k.size = 7.5; k.color = (1.0, 0.88, 0.62)
        ko = bpy.data.objects.new("SolarKey", k); scene.collection.objects.link(ko)
        ko.location = (-10.5, -8.5, 9.2)
        ko.rotation_euler = (Vector((0, 0, 4.5)) - ko.location).to_track_quat("-Z", "Y").to_euler()

        # Cool umbral violet-ice fill light from right-front
        f = bpy.data.lights.new("UmbralFill", "AREA")
        f.energy = 580.0; f.size = 7.0; f.color = (0.52, 0.62, 1.0)
        fo = bpy.data.objects.new("UmbralFill", f); scene.collection.objects.link(fo)
        fo.location = (10.5, -7.5, 7.0)
        fo.rotation_euler = (Vector((0, 0, 4.5)) - fo.location).to_track_quat("-Z", "Y").to_euler()

        # Back rim separating silhouette
        r = bpy.data.lights.new("Rim", "SUN")
        r.energy = 2.6; r.color = (0.95, 0.82, 0.98); r.angle = math.radians(5.0)
        ro = bpy.data.objects.new("Rim", r); scene.collection.objects.link(ro)
        ro.rotation_euler = (math.radians(-42), math.radians(15), math.radians(145))

        bpy.ops.mesh.primitive_circle_add(vertices=64, radius=28.0, fill_type="NGON", location=(0, 0, 0))
        gnd = bpy.context.active_object
        gm = bpy.data.materials.new("Ground")
        gm.use_nodes = True
        gb = gm.node_tree.nodes.get("Principled BSDF")
        gb.inputs["Base Color"].default_value = (0.048, 0.042, 0.068, 1.0)
        gb.inputs["Roughness"].default_value = 0.72
        gnd.data.materials.append(gm)

        fbx_path = os.path.join(OUT_MODELS, f"{cid}.fbx")
        bpy.ops.import_scene.fbx(filepath=fbx_path)
        imported = [o for o in bpy.context.scene.objects if o != gnd and o.type == "MESH"]

        for o in imported:
            for m in o.data.materials:
                if not m or not m.use_nodes:
                    continue
                bsdf = next((n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED"), None)
                if not bsdf:
                    continue
                ln = m.name.lower()
                em_sock = bsdf.inputs.get("Emission Color") or bsdf.inputs.get("Emission")
                if "amber" in ln:
                    if "Emission Strength" in bsdf.inputs:
                        bsdf.inputs["Emission Strength"].default_value = 2.0
                    if em_sock and not em_sock.is_linked and bsdf.inputs["Base Color"].is_linked:
                        m.node_tree.links.new(bsdf.inputs["Base Color"].links[0].from_socket, em_sock)
                elif "violet" in ln:
                    if "Emission Strength" in bsdf.inputs:
                        bsdf.inputs["Emission Strength"].default_value = 1.7
                    if em_sock and not em_sock.is_linked and bsdf.inputs["Base Color"].is_linked:
                        m.node_tree.links.new(bsdf.inputs["Base Color"].links[0].from_socket, em_sock)
                elif "penumbra" in ln:
                    if "Emission Strength" in bsdf.inputs:
                        bsdf.inputs["Emission Strength"].default_value = 1.9
                    if em_sock and not em_sock.is_linked and bsdf.inputs["Base Color"].is_linked:
                        m.node_tree.links.new(bsdf.inputs["Base Color"].links[0].from_socket, em_sock)
                elif "alabaster" in ln:
                    if "Emission Strength" in bsdf.inputs:
                        bsdf.inputs["Emission Strength"].default_value = 0.50
                    if em_sock and not em_sock.is_linked:
                        em_p = os.path.join(OUT_TEXTURES, "f8_custom_alabaster_lotus_emissive.png")
                        if os.path.exists(em_p):
                            etx = m.node_tree.nodes.new("ShaderNodeTexImage")
                            etx.image = bpy.data.images.load(em_p, check_existing=True)
                            m.node_tree.links.new(etx.outputs["Color"], em_sock)
                elif "gold" in ln or "bronze" in ln:
                    bsdf.inputs["Roughness"].default_value = 0.24
                    if "Metallic" in bsdf.inputs:
                        bsdf.inputs["Metallic"].default_value = 0.92

        min_v = Vector((1e9, 1e9, 1e9))
        max_v = Vector((-1e9, -1e9, -1e9))
        for o in imported:
            for corner in o.bound_box:
                wc = o.matrix_world @ Vector(corner)
                min_v.x = min(min_v.x, wc.x); min_v.y = min(min_v.y, wc.y); min_v.z = min(min_v.z, wc.z)
                max_v.x = max(max_v.x, wc.x); max_v.y = max(max_v.y, wc.y); max_v.z = max(max_v.z, wc.z)
        center = (min_v + max_v) * 0.5
        radius = max((max_v - min_v).length * 0.5, 0.5)

        cd = bpy.data.cameras.new("Cam")
        cd.lens = 38
        co = bpy.data.objects.new("Cam", cd); scene.collection.objects.link(co)
        scene.camera = co
        dv = Vector(cam_dir).normalized() * (radius * dist_mult)
        co.location = center + dv
        co.rotation_euler = (center - co.location).to_track_quat("-Z", "Y").to_euler()
        cd.clip_start = 0.05; cd.clip_end = 250.0

        tp = f"/tmp/p8_custom_{cid}.png"
        scene.render.filepath = tp
        bpy.ops.render.render(write_still=True)
        tmp_paths.append((title, tp))

    canvas = Image.new("RGB", (1600, 620), (12, 10, 20))
    draw = ImageDraw.Draw(canvas)
    try:
        font_h = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 22)
        font_s = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 15)
    except Exception:
        font_h = font_s = ImageFont.load_default()

    draw.text((22, 16), f"PHASE 8 (ECLIPSE PERPETUO) CUSTOM HERO SCULPTS — {pass_label} | Cycles CPU", fill=(255, 224, 152), font=font_h)
    for i, (title, tp) in enumerate(tmp_paths):
        im = Image.open(tp).convert("RGB").resize((800, 560), Image.LANCZOS)
        x = i * 800
        canvas.paste(im, (x, 60))
        draw.rectangle([x, 60, x + 799, 92], fill=(16, 13, 26))
        draw.rectangle([x, 60, x + 6, 92], fill=(255, 204, 96) if i == 0 else (142, 132, 255))
        draw.text((x + 16, 68), title, fill=(248, 244, 255), font=font_s)
        draw.rectangle([x, 60, x + 799, 619], outline=(58, 48, 86), width=1)
    canvas.save(out_png, "PNG", optimize=True)
    print(f"SAVED {out_png} ({canvas.size[0]}x{canvas.size[1]}, {os.path.getsize(out_png)/1e6:.2f} MB)", flush=True)


# ==============================================================================
# Drive Asset Conversion (19 assets -> Unity FBX + extracted PBR PNGs)
# ==============================================================================

def convert_drive_assets(fbx_tpl, tex_tpl):
    import bpy
    from mathutils import Matrix, Vector
    from PIL import Image

    def pil_from_blender_image(img, tag):
        tmp = f"/tmp/_p8_img_{tag}.png"
        try:
            op, of = img.filepath_raw, img.file_format
            img.filepath_raw = tmp
            img.file_format = "PNG"
            img.save()
            img.filepath_raw, img.file_format = op, of
            if os.path.exists(tmp) and os.path.getsize(tmp) > 0:
                im = Image.open(tmp)
                im.load()
                os.remove(tmp)
                return im
        except Exception as e:
            print(f"    WARN image.save {img.name}: {e}", flush=True)
        try:
            import numpy as np
            w, h = img.size[0], img.size[1]
            if w > 0 and h > 0 and len(img.pixels) == w * h * 4:
                arr = np.flipud(np.array(img.pixels[:], dtype=np.float32).reshape((h, w, 4)))
                return Image.fromarray(np.clip(arr * 255.0, 0, 255).astype(np.uint8), "RGBA")
        except Exception:
            pass
        if os.path.exists(tmp):
            os.remove(tmp)
        return None

    def has_alpha(im):
        if im.mode != "RGBA":
            return False
        return im.getchannel("A").getextrema()[0] < 245

    def save_albedo(pil_im, base_no_ext, max_sz, allow_alpha=False):
        im = pil_im.copy()
        if max(im.size) > max_sz:
            im.thumbnail((max_sz, max_sz), Image.LANCZOS)
        if allow_alpha and has_alpha(im):
            p = base_no_ext + ".png"
            im.convert("RGBA").save(p, "PNG", optimize=True)
            return p
        rgb = im.convert("RGB")
        p = base_no_ext + ".png"
        rgb.save(p, "PNG", optimize=True)
        if os.path.getsize(p) > MAX_PNG_TEX_BYTES:
            jp = base_no_ext + ".jpg"
            rgb.save(jp, "JPEG", quality=92, optimize=True)
            os.remove(p)
            return jp
        return p

    def save_normal(pil_im, base_no_ext, max_sz):
        im = pil_im.copy().convert("RGB")
        if max(im.size) > max_sz:
            im.thumbnail((max_sz, max_sz), Image.LANCZOS)
        p = base_no_ext + ".png"
        im.save(p, "PNG", optimize=True)
        return p

    def save_urp_metal(pil_im, base_no_ext, max_sz, from_rough=False):
        if from_rough:
            g = pil_im.copy().convert("L")
            if max(g.size) > max_sz:
                g.thumbnail((max_sz, max_sz), Image.LANCZOS)
            sm = g.point(lambda v: 255 - v)
            mb = Image.new("L", g.size, 0)
            urp = Image.merge("RGBA", (mb, mb, mb, sm))
        else:
            im = pil_im.copy().convert("RGB")
            if max(im.size) > max_sz:
                im.thumbnail((max_sz, max_sz), Image.LANCZOS)
            _, g, b = im.split()
            sm = g.point(lambda v: 255 - v)
            urp = Image.merge("RGBA", (b, b, b, sm))
        p = base_no_ext + ".png"
        urp.save(p, "PNG", optimize=True)
        return p

    def find_tex_node(sock, visited=None):
        if sock is None or not sock.is_linked:
            return None
        if visited is None:
            visited = set()
        node = sock.links[0].from_node
        if node in visited:
            return None
        visited.add(node)
        if node.type == "TEX_IMAGE" and node.image is not None:
            return node
        for inp in node.inputs:
            r = find_tex_node(inp, visited)
            if r is not None:
                return r
        return None

    def extract_relink(cid, tex_max, is_foliage):
        exported = []
        used = set()
        img_cache = {}
        mats = [m for m in bpy.data.materials if m and m.use_nodes and m.node_tree]
        multi = len(mats) > 1

        def exp_one(bimg, kind, suffix, allow_alpha=False):
            key = (bimg.name, kind)
            if key in img_cache:
                return img_cache[key]
            pil_im = pil_from_blender_image(bimg, f"{cid}_{kind}_{suffix}")
            if pil_im is None:
                return None
            base = os.path.join(OUT_TEXTURES, f"{cid}{suffix}_{kind}")
            aux_max = min(1024, tex_max)
            if kind == "normal":
                p = save_normal(pil_im, base, aux_max)
            elif kind == "metallic":
                p = save_urp_metal(pil_im, base, aux_max, from_rough=False)
            elif kind == "roughness":
                p = save_urp_metal(pil_im, os.path.join(OUT_TEXTURES, f"{cid}{suffix}_metallic"), aux_max, from_rough=True)
                kind = "metallic"
            else:
                p = save_albedo(pil_im, base, tex_max, allow_alpha=allow_alpha)
            rel_seed = os.path.relpath(p, os.path.join(REPO_ROOT, "Game/Assets/Resources")).replace("\\", "/")
            write_texture_meta(p, tex_tpl, rel_seed, kind, tex_max)
            if p not in used:
                used.add(p)
                exported.append(os.path.basename(p))
            img_cache[key] = p
            return p

        def disk_img(p, cs):
            im = bpy.data.images.load(p, check_existing=True)
            try:
                im.colorspace_settings.name = cs
            except Exception:
                pass
            return im

        for midx, mat in enumerate(mats):
            nt = mat.node_tree
            bsdf = next((n for n in nt.nodes if n.type == "BSDF_PRINCIPLED"), None)
            if bsdf is None:
                continue
            suf = f"_{midx}_{safe_slug(mat.name)}" if multi else ""
            bc_n = find_tex_node(bsdf.inputs.get("Base Color"))
            nm_n = find_tex_node(bsdf.inputs.get("Normal"))
            mt_n = find_tex_node(bsdf.inputs.get("Metallic"))
            rg_n = find_tex_node(bsdf.inputs.get("Roughness"))
            al_n = find_tex_node(bsdf.inputs.get("Alpha"))
            em_n = find_tex_node(bsdf.inputs.get("Emission Color") or bsdf.inputs.get("Emission"))

            if bc_n:
                p = exp_one(bc_n.image, "albedo", suf, allow_alpha=(is_foliage or al_n is not None))
                if p:
                    di = disk_img(p, "sRGB")
                    bc_n.image = di
                    for lk in list(bsdf.inputs["Base Color"].links):
                        nt.links.remove(lk)
                    nt.links.new(bc_n.outputs["Color"], bsdf.inputs["Base Color"])
                    if al_n and al_n != bc_n:
                        al_n.image = di
                    if is_foliage and p.lower().endswith(".png"):
                        try:
                            if has_alpha(Image.open(p)):
                                mat.blend_method = "CLIP"
                                mat.alpha_threshold = 0.45
                                for lk in list(bsdf.inputs["Alpha"].links):
                                    nt.links.remove(lk)
                                nt.links.new(bc_n.outputs["Alpha"], bsdf.inputs["Alpha"])
                        except Exception:
                            pass
            if nm_n:
                p = exp_one(nm_n.image, "normal", suf)
                if p:
                    nm_n.image = disk_img(p, "Non-Color")
                else:
                    for lk in list(bsdf.inputs["Normal"].links):
                        nt.links.remove(lk)
            if mt_n and rg_n and mt_n.image == rg_n.image:
                p = exp_one(mt_n.image, "metallic", suf)
                if p:
                    for lk in list(bsdf.inputs["Metallic"].links):
                        nt.links.remove(lk)
                    for lk in list(bsdf.inputs["Roughness"].links):
                        nt.links.remove(lk)
                    bsdf.inputs["Metallic"].default_value = 0.14
                    bsdf.inputs["Roughness"].default_value = 0.56
            else:
                if mt_n:
                    p = exp_one(mt_n.image, "metallic", suf)
                    if p:
                        mt_n.image = disk_img(p, "Non-Color")
                elif rg_n:
                    p = exp_one(rg_n.image, "roughness", suf)
                    if p:
                        for lk in list(bsdf.inputs["Roughness"].links):
                            nt.links.remove(lk)
                        bsdf.inputs["Roughness"].default_value = 0.56
            if em_n:
                p = exp_one(em_n.image, "emissive", suf)
                if p:
                    em_n.image = disk_img(p, "sRGB")
                else:
                    es = bsdf.inputs.get("Emission Color") or bsdf.inputs.get("Emission")
                    if es:
                        for lk in list(es.links):
                            nt.links.remove(lk)

            for node in list(nt.nodes):
                if node.type == "TEX_IMAGE" and node.image is not None:
                    fp = bpy.path.abspath(node.image.filepath) if node.image.filepath else ""
                    if node.image.packed_file is None and (not fp or not os.path.exists(fp)):
                        for out in node.outputs:
                            for lk in list(out.links):
                                nt.links.remove(lk)
        return exported

    report = []
    for cid, raw_fn, dname, cat, target_tris, tex_max, is_foliage, scale_mode, target_dim in DRIVE_ASSETS:
        raw_path = os.path.join(RAW_DIR, raw_fn)
        if not os.path.exists(raw_path):
            raise RuntimeError(f"Missing raw model for {cid}: {raw_path}")
        ext = os.path.splitext(raw_path)[1].lower()
        print(f"\n=== [{cat}] {cid} ({raw_fn}, {os.path.getsize(raw_path)/1e6:.2f} MB) ===", flush=True)

        bpy.ops.wm.read_factory_settings(use_empty=True)
        if ext in (".glb", ".gltf"):
            bpy.ops.import_scene.gltf(filepath=raw_path)
        elif ext == ".fbx":
            bpy.ops.import_scene.fbx(filepath=raw_path)
        else:
            bpy.ops.wm.obj_import(filepath=raw_path)

        for o in list(bpy.context.scene.objects):
            if o.type == "MESH":
                ln = o.name.lower()
                if "circle_bg" in ln or "_bg_" in ln:
                    bpy.data.objects.remove(o, do_unlink=True)
        for m in list(bpy.data.materials):
            if m.name.lower() in ("bg_01", "backdrop"):
                bpy.data.materials.remove(m, do_unlink=True)

        meshes = [o for o in bpy.context.scene.objects if o.type == "MESH" and len(o.data.vertices) > 0]
        if not meshes:
            raise RuntimeError(f"No meshes in {cid}")

        exported_tex = extract_relink(cid, tex_max, is_foliage)

        bpy.ops.object.select_all(action="DESELECT")
        for o in meshes:
            wm = o.matrix_world.copy()
            o.parent = None
            o.matrix_world = wm
            if o.data.uv_layers:
                o.data.uv_layers[0].name = "UVMap"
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

        while len(obj.data.uv_layers) > 1:
            obj.data.uv_layers.remove(obj.data.uv_layers[-1])
        if len(obj.data.polygons) > 50000:
            import bmesh
            bm = bmesh.new()
            bm.from_mesh(obj.data)
            bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.0002)
            loose = [v for v in bm.verts if not v.link_faces]
            if loose:
                bmesh.ops.delete(bm, geom=loose, context="VERTS")
            bm.to_mesh(obj.data)
            bm.free()

        xs = [v.co.x for v in obj.data.vertices]
        ys = [v.co.y for v in obj.data.vertices]
        zs = [v.co.z for v in obj.data.vertices]
        cx = (min(xs) + max(xs)) * 0.5
        cy = (min(ys) + max(ys)) * 0.5
        min_z = min(zs)
        dx, dy, dz = max(xs) - min(xs), max(ys) - min(ys), max(zs) - min(zs)
        max_dim = max(dx, dy, dz)

        scale = 1.0
        if scale_mode == "height":
            scale = target_dim / max(dz, 1e-4)
        elif scale_mode == "max_dim":
            scale = target_dim / max(max_dim, 1e-4)
        elif max_dim < 0.15 or max_dim > 45.0:
            ref = dz if dz > max_dim * 0.25 else max_dim
            scale = max(0.3, target_dim) / max(ref, 1e-4)
        obj.data.transform(Matrix.Scale(scale, 4) @ Matrix.Translation(Vector((-cx, -cy, -min_z))))
        obj.data.update()

        orig_polys = len(obj.data.polygons)
        if orig_polys > target_tris * 1.15:
            mod = obj.modifiers.new("GameDecimate", "DECIMATE")
            mod.decimate_type = "COLLAPSE"
            mod.ratio = max(0.02, min(0.95, float(target_tris) / float(orig_polys)))
            mod.use_collapse_triangulate = True
            bpy.ops.object.modifier_apply(modifier=mod.name)

        fbx_out = os.path.join(OUT_MODELS, f"{cid}.fbx")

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

        fbx_bytes = do_export()
        attempt = 0
        while fbx_bytes > MAX_FBX_BYTES and attempt < 6:
            attempt += 1
            if len(obj.data.polygons) < 1500:
                break
            shrink = max(0.22, min(0.72, (MAX_FBX_BYTES * 0.78) / float(fbx_bytes)))
            mod = obj.modifiers.new(f"CapDec_{attempt}", "DECIMATE")
            mod.decimate_type = "COLLAPSE"
            mod.ratio = shrink
            mod.use_collapse_triangulate = True
            bpy.ops.object.modifier_apply(modifier=mod.name)
            fbx_bytes = do_export()

        write_fbx_meta(fbx_out, fbx_tpl, f"Models/EnvironmentKit/Phase8/{cid}.fbx")
        final_polys = len(obj.data.polygons)
        dims = (round(dx * scale, 2), round(dy * scale, 2), round(dz * scale, 2))
        print(f"  OK {cid}.fbx ({fbx_bytes/1e6:.2f} MB) | polys {orig_polys:,}->{final_polys:,} | dims={dims}m | tex={len(exported_tex)}", flush=True)
        report.append({
            "id": cid, "source_name": dname, "category": cat, "is_custom": False,
            "fbx_bytes": fbx_bytes, "orig_polys": orig_polys, "final_polys": final_polys,
            "dims_m": dims, "tex_count": len(exported_tex), "exported_textures": exported_tex,
        })

    with open(REPORT_PATH, "w", encoding="utf-8") as rf:
        json.dump(report, rf, indent=2)
    print(f"\nDRIVE CONVERSION DONE: {len(report)}/{len(DRIVE_ASSETS)} OK -> {REPORT_PATH}", flush=True)


# ==============================================================================
# Full 21-Asset Cycles CPU Contact Sheet (7x3 crisp widescreen grid)
# ==============================================================================

def render_contact_sheet():
    import bpy
    from mathutils import Vector
    from PIL import Image, ImageDraw, ImageFont

    os.makedirs(TILES_DIR, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = 10
    scene.cycles.use_denoising = False
    scene.cycles.max_bounces = 2
    scene.cycles.diffuse_bounces = 1
    scene.cycles.glossy_bounces = 1
    scene.render.resolution_x = 300
    scene.render.resolution_y = 300
    scene.render.image_settings.file_format = "PNG"
    scene.view_settings.view_transform = "Filmic"
    scene.view_settings.look = "Medium High Contrast"
    scene.view_settings.exposure = 0.34

    world = bpy.data.worlds.new("EclipseSheet")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    bg.inputs["Color"].default_value = (0.068, 0.056, 0.112, 1.0)
    bg.inputs["Strength"].default_value = 0.96

    k = bpy.data.lights.new("Key", "SUN")
    k.energy = 3.8; k.color = (1.0, 0.90, 0.72); k.angle = math.radians(4.5)
    ko = bpy.data.objects.new("Key", k); scene.collection.objects.link(ko)
    ko.rotation_euler = (math.radians(48), math.radians(10), math.radians(38))

    fl = bpy.data.lights.new("Fill", "SUN")
    fl.energy = 1.9; fl.color = (0.58, 0.66, 1.0); fl.angle = math.radians(16.0)
    fo = bpy.data.objects.new("Fill", fl); scene.collection.objects.link(fo)
    fo.rotation_euler = (math.radians(65), 0, math.radians(-142))

    bpy.ops.mesh.primitive_circle_add(vertices=48, radius=10.0, fill_type="NGON", location=(0, 0, 0))
    ground = bpy.context.active_object
    gm = bpy.data.materials.new("Gnd")
    gm.use_nodes = True
    gb = gm.node_tree.nodes.get("Principled BSDF")
    gb.inputs["Base Color"].default_value = (0.065, 0.058, 0.095, 1.0)
    gb.inputs["Roughness"].default_value = 0.86
    ground.data.materials.append(gm)

    cd = bpy.data.cameras.new("TileCam")
    cd.lens = 45
    co = bpy.data.objects.new("TileCam", cd); scene.collection.objects.link(co)
    scene.camera = co
    keep = {ko, fo, ground, co}

    tiles = []
    for idx, (cid, cat, is_custom) in enumerate(ALL_IDS, 1):
        fbx_path = os.path.join(OUT_MODELS, f"{cid}.fbx")
        if not os.path.exists(fbx_path):
            continue
        for o in list(bpy.context.scene.objects):
            if o not in keep:
                bpy.data.objects.remove(o, do_unlink=True)
        for m in list(bpy.data.meshes):
            if m.users == 0:
                bpy.data.meshes.remove(m)
        for m in list(bpy.data.materials):
            if m.users == 0:
                bpy.data.materials.remove(m)

        bpy.ops.import_scene.fbx(filepath=fbx_path)
        imported = [o for o in bpy.context.scene.objects if o not in keep and o.type == "MESH"]
        if not imported:
            continue

        polys = sum(len(o.data.polygons) for o in imported)
        for o in imported:
            for m in o.data.materials:
                if m and m.use_nodes:
                    bsdf = next((n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED"), None)
                    if bsdf:
                        ln = m.name.lower()
                        if any(t in ln for t in ("amber", "violet", "penumbra", "aurora", "cryst", "eclipse", "emit", "flame", "glow", "diamond")):
                            em = bsdf.inputs.get("Emission Color") or bsdf.inputs.get("Emission")
                            if em and not em.is_linked and bsdf.inputs["Base Color"].is_linked:
                                m.node_tree.links.new(bsdf.inputs["Base Color"].links[0].from_socket, em)
                            if "Emission Strength" in bsdf.inputs and bsdf.inputs["Emission Strength"].default_value < 1.2:
                                bsdf.inputs["Emission Strength"].default_value = 2.4

        min_v = Vector((1e9, 1e9, 1e9))
        max_v = Vector((-1e9, -1e9, -1e9))
        for o in imported:
            for c in o.bound_box:
                wc = o.matrix_world @ Vector(c)
                min_v.x = min(min_v.x, wc.x); min_v.y = min(min_v.y, wc.y); min_v.z = min(min_v.z, wc.z)
                max_v.x = max(max_v.x, wc.x); max_v.y = max(max_v.y, wc.y); max_v.z = max(max_v.z, wc.z)
        size = max_v - min_v
        radius = max(size.length * 0.5, 0.25)
        center = (min_v + max_v) * 0.5
        ground.scale = (max(1.0, radius * 0.35), max(1.0, radius * 0.35), 1.0)
        ground.location = (center.x, center.y, min_v.z - 0.002 * radius)

        dist = radius * 2.55
        cp = center + Vector((dist * 0.64, -dist * 0.86, dist * 0.42))
        co.location = cp
        co.rotation_euler = (center - cp).to_track_quat("-Z", "Y").to_euler()
        cd.clip_start = max(0.01, radius * 0.01)
        cd.clip_end = max(200.0, radius * 40.0)

        tp = os.path.join(TILES_DIR, f"{cid}.png")
        scene.render.filepath = tp
        bpy.ops.render.render(write_still=True)
        print(f"  [{idx:02d}/{len(ALL_IDS)}] rendered {cid} ({polys:,} tris, {os.path.getsize(fbx_path)/1024:.0f} KB)", flush=True)
        tiles.append((cid, cat, is_custom, tp, polys, os.path.getsize(fbx_path)))

    cols, rows = 7, 3
    tw, th, hdr = 300, 300, 56
    sheet = Image.new("RGB", (cols * tw, rows * th + hdr), (12, 10, 20))
    draw = ImageDraw.Draw(sheet)
    try:
        font_lg = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 22)
        font_sm = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 11)
        font_xs = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf", 10)
    except Exception:
        font_lg = font_sm = font_xs = ImageFont.load_default()

    draw.text((20, 16), f"PHASE 8 (ECLIPSE PERPETUO) ENVIRONMENT KIT — {len(tiles)}/21 FBX (19 Drive + 2 Custom AAA + 1 Phase1 Reuse) | Cycles CPU",
              fill=(255, 224, 152), font=font_lg)

    for i, (cid, cat, is_custom, tp, polys, fbytes) in enumerate(tiles):
        x = (i % cols) * tw
        y = hdr + (i // cols) * th
        im = Image.open(tp).convert("RGB").resize((tw, th), Image.LANCZOS)
        sheet.paste(im, (x, y))
        cc = CATEGORY_COLORS.get(cat, (200, 200, 200))
        draw.rectangle([x, y, x + tw - 1, y + 22], fill=(12, 10, 20))
        draw.rectangle([x, y, x + 5, y + 22], fill=cc)
        label = cid + (" *" if is_custom else "")
        draw.text((x + 9, y + 5), label[:34], fill=(248, 244, 255), font=font_sm)
        tag = f"{cat} | {polys/1000.0:.1f}k tri | {fbytes/1024:.0f} KB"
        draw.rectangle([x, y + th - 19, x + tw - 1, y + th - 1], fill=(12, 10, 20))
        draw.text((x + 8, y + th - 15), tag, fill=cc, font=font_xs)
        draw.rectangle([x, y, x + tw - 1, y + th - 1], outline=(52, 42, 76), width=1)

    sheet.save(CONTACT_SHEET_PATH, "PNG", optimize=True)
    print(f"CONTACT SHEET SAVED: {CONTACT_SHEET_PATH} ({sheet.size[0]}x{sheet.size[1]}, {os.path.getsize(CONTACT_SHEET_PATH)/1e6:.2f} MB)", flush=True)


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else sys.argv[1:]
    step = ""
    for a in argv:
        if a.startswith("--step="):
            step = a.split("=", 1)[1].strip()

    if step == "verify":
        verify_all()
        return

    ensure_folder_meta(os.path.dirname(OUT_MODELS), "Models/EnvironmentKit")
    ensure_folder_meta(OUT_MODELS, "Models/EnvironmentKit/Phase8")
    ensure_folder_meta(os.path.dirname(OUT_TEXTURES), "Textures/EnvironmentKit")
    ensure_folder_meta(OUT_TEXTURES, "Textures/EnvironmentKit/Phase8")
    fbx_tpl, tex_tpl = load_meta_templates()

    if step == "convert_drive":
        convert_drive_assets(fbx_tpl, tex_tpl)
    elif step == "custom_pass1":
        import bpy
        tex_paths = generate_custom_pbr_textures(tex_tpl)
        bpy.ops.wm.read_factory_settings(use_empty=True)
        mats = _build_material_library(tex_paths, pass_num=1)
        objs = build_solar_garden_colonnade(mats, pass_num=1)
        _finalize_and_export(objs, "f8_custom_solar_garden_colonnade", 9.5, "height", fbx_tpl)

        bpy.ops.wm.read_factory_settings(use_empty=True)
        mats = _build_material_library(tex_paths, pass_num=1)
        objs = build_penumbra_ridge_obelisk(mats, pass_num=1)
        _finalize_and_export(objs, "f8_custom_penumbra_ridge_obelisk", 12.0, "height", fbx_tpl)
        render_custom_pair(PASS1_IMG, "PASS 1")
    elif step == "custom_pass2":
        import bpy
        tex_paths = generate_custom_pbr_textures(tex_tpl)
        bpy.ops.wm.read_factory_settings(use_empty=True)
        mats = _build_material_library(tex_paths, pass_num=2)
        objs = build_solar_garden_colonnade(mats, pass_num=2)
        _finalize_and_export(objs, "f8_custom_solar_garden_colonnade", 9.5, "height", fbx_tpl)

        bpy.ops.wm.read_factory_settings(use_empty=True)
        mats = _build_material_library(tex_paths, pass_num=2)
        objs = build_penumbra_ridge_obelisk(mats, pass_num=2)
        _finalize_and_export(objs, "f8_custom_penumbra_ridge_obelisk", 12.0, "height", fbx_tpl)
        render_custom_pair(PASS2_IMG, "PASS 2 (AAA REFINED)")
    elif step == "contact_sheet":
        render_contact_sheet()
    else:
        raise ValueError(f"Unknown step: {step}")


if __name__ == "__main__":
    main()
