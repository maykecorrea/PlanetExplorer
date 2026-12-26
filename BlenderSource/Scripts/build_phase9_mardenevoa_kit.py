#!/usr/bin/env python3
"""
Blender 4.0.2 headless pipeline for Phase 9 (Mar de Nevoa Omega) Environment Kit:
  - 10 Google Drive assets (3 Master v5 Endgame FBXs + 7 Drive folder assets)
    -> Unity-ready FBXs (< 2.5 MB, grounded at Y=0) + external PBR PNG textures
  - 4 custom Blender-sculpted AAA hero assets (mandatory Pass 1 -> critique -> Pass 2):
      1. f9_custom_ionic_salt_reef_spire   (~11.0 m tall)
      2. f9_custom_wrecked_turbine_hull    (~10.0 m tall)
      3. f9_custom_refugee_cargo_pontoon   (~9.0 m span, ~5.6 m tall)
      4. f9_custom_storm_eye_lighthouse    (~16.0 m tall)
  - 5 cross-phase reuses (referenced in-place, NO copy):
      Phase 2: vm_ship_hull_wreck, vm_wooden_pier, vm_harbor_lantern, aq_shipwreck_ribs_anchor
      Phase 7: f7_broken_deck_walkway_4m
  - Deterministic MD5 Unity .meta files + full global GUID collision audit
  - Cycles CPU renders: phase9_custom_pass1.png, phase9_custom_pass2.png, phase9_kit_contact_sheet.png

Usage:
  env -u PYTHONPATH -u PYTHONHOME /usr/bin/blender --background --python BlenderSource/Scripts/build_phase9_mardenevoa_kit.py -- --step=convert_drive
  env -u PYTHONPATH -u PYTHONHOME /usr/bin/blender --background --python BlenderSource/Scripts/build_phase9_mardenevoa_kit.py -- --step=custom_pass1
  env -u PYTHONPATH -u PYTHONHOME /usr/bin/blender --background --python BlenderSource/Scripts/build_phase9_mardenevoa_kit.py -- --step=custom_pass2
  env -u PYTHONPATH -u PYTHONHOME /usr/bin/blender --background --python BlenderSource/Scripts/build_phase9_mardenevoa_kit.py -- --step=contact_sheet
  python3 BlenderSource/Scripts/build_phase9_mardenevoa_kit.py -- --step=verify
"""

import hashlib
import json
import math
import os
import re
import sys

REPO_ROOT = "/home/antigravity/maykecorrea/PlanetExplorer"
OUT_MODELS = os.path.join(REPO_ROOT, "Game/Assets/Resources/Models/EnvironmentKit/Phase9")
OUT_TEXTURES = os.path.join(REPO_ROOT, "Game/Assets/Resources/Textures/EnvironmentKit/Phase9")
ASSETS_ROOT = os.path.join(REPO_ROOT, "Game/Assets")

RAW_DIR = "/tmp/p9_drive_raw"
TILES_DIR = "/tmp/p9_contact_tiles"
REPORT_PATH = "/tmp/p9_conversion_report.json"

ARTIFACT_DIR = "/home/antigravity/.gemini/jetski/brain/v1/default/jetski_remote_agents_3p_devbox/983b108c-e908-451b-a069-fa2ba65ec636"
PASS1_IMG = os.path.join(ARTIFACT_DIR, "phase9_custom_pass1.png")
PASS2_IMG = os.path.join(ARTIFACT_DIR, "phase9_custom_pass2.png")
CONTACT_SHEET_PATH = os.path.join(ARTIFACT_DIR, "phase9_kit_contact_sheet.png")

MAX_FBX_BYTES = int(2.40 * 1024 * 1024)
MAX_CUSTOM_FBX_BYTES = int(1.92 * 1024 * 1024)
MAX_PNG_TEX_BYTES = int(1.85 * 1024 * 1024)

# (id, raw_filename, source_name, category, target_tris, tex_max, is_foliage, scale_mode, target_dim)
DRIVE_ASSETS = [
    # 3 Master v5 Endgame FBXs
    ("f9_corsair_prow_command_deck",  "f9_corsair_prow_command_deck.fbx",  "f9_corsair_prow_command_deck", "BossArena",       24000, 1024, False, "keep",    9.5),
    ("f9_ionic_maelstrom_mast",       "f9_ionic_maelstrom_mast.fbx",       "f9_ionic_maelstrom_mast",      "Landmark",        22000, 1024, False, "keep",   10.5),
    ("f9_living_sextant_beacon",      "f9_living_sextant_beacon.fbx",      "f9_living_sextant_beacon",     "Landmark",        22000, 1024, False, "keep",    8.0),
    # 7 Drive folder assets (6 GLBs + 1 FBX)
    ("f9_industrial_flood_lights",    "Industrial_Flood_Lights.glb",       "Industrial_Flood_Lights",      "PropClutter",     16000, 1024, False, "height",  3.6),
    ("f9_industrial_hazard_barrel",   "Industrial_Hazard_Barrel.glb",      "Industrial_Hazard_Barrel",     "PropClutter",     10000, 1024, False, "height",  1.3),
    ("f9_industrial_heavy_compressor","Industrial_Heavy_Compressor.glb",   "Industrial_Heavy_Compressor",  "WreckIndustrial", 18000, 1024, False, "height",  3.2),
    ("f9_industrial_overhead_crane",  "Industrial_Overhead_Crane.glb",     "Industrial_Overhead_Crane",    "Architecture",    22000, 1024, False, "height",  8.5),
    ("f9_modular_industrial_pipes",   "Modular_Industrial_Pipes.glb",      "Modular_Industrial_Pipes",     "WreckIndustrial", 18000, 1024, False, "max_dim", 5.5),
    ("f9_obelisk_of_xulazar",         "obelisk_of_xulazar.glb",            "Obelisk_of_Xulazar",           "Landmark",        22000, 1024, False, "height", 11.0),
    ("f9_chained_column_sconce",      "int_chained_column_sconce.fbx",     "int_chained_column_sconce",    "PropClutter",     16000, 1024, False, "height",  4.2),
]

# (id, source_name, category, target_dim, scale_mode)
CUSTOM_ASSETS = [
    ("f9_custom_ionic_salt_reef_spire",  "custom_ionic_salt_reef_spire",  "CustomHero", 11.0, "height"),
    ("f9_custom_wrecked_turbine_hull",   "custom_wrecked_turbine_hull",   "CustomHero", 10.0, "height"),
    ("f9_custom_refugee_cargo_pontoon",  "custom_refugee_cargo_pontoon",  "CustomHero",  9.0, "max_dim"),
    ("f9_custom_storm_eye_lighthouse",   "custom_storm_eye_lighthouse",   "CustomHero", 16.0, "height"),
]

# Cross-phase reuses (NO copy, verified in-place)
REUSE_ASSETS = [
    ("vm_ship_hull_wreck",       "Phase2"),
    ("vm_wooden_pier",           "Phase2"),
    ("vm_harbor_lantern",        "Phase2"),
    ("aq_shipwreck_ribs_anchor", "Phase2"),
    ("f7_broken_deck_walkway_4m","Phase7"),
]

ALL_IDS = [(a[0], a[3], False) for a in DRIVE_ASSETS] + [(c[0], c[2], True) for c in CUSTOM_ASSETS]

CATEGORY_COLORS = {
    "BossArena":       (255, 134, 92),
    "Architecture":    (168, 206, 232),
    "Landmark":        (92, 212, 255),
    "WreckIndustrial": (218, 152, 92),
    "PropClutter":     (224, 198, 118),
    "CustomHero":      (108, 236, 255),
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
    phase9_count = 0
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
            if "EnvironmentKit/Phase9" in rel or "MarDeNevoaPhase9DriveAssetCatalog" in rel:
                phase9_count += 1
            if g in seen:
                dups.append((g, seen[g], rel))
            else:
                seen[g] = rel

    print(f"META CHECK: scanned {len(seen)} unique GUIDs ({phase9_count} Phase9 metas). Collisions: {len(dups)}")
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

    for rid, rphase in REUSE_ASSETS:
        rp = os.path.join(REPO_ROOT, f"Game/Assets/Resources/Models/EnvironmentKit/{rphase}/{rid}.fbx")
        dup = os.path.join(OUT_MODELS, f"{rid}.fbx")
        if not os.path.exists(rp):
            raise RuntimeError(f"Missing {rphase} reuse FBX: {rp}")
        if os.path.exists(dup):
            raise RuntimeError(f"{rphase} reuse must NOT be copied into Phase 9: {dup}")
        print(f"REUSE OK ({rphase}): {rid} (in-place, zero copies)")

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
        raise RuntimeError("Phase 9 verification failed!")
    print("PHASE 9 VERIFY: ALL OK")


# ==============================================================================
# Procedural 1K PBR Texture Synthesis for Custom Oceanic-Storm Heroes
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

    # 1. Salt-Encrusted Storm Basalt (wet dark oceanic slate with white crusty salt strata)
    n1 = _fbm_2d(sz, sz, 901, freqs=(4, 8, 16, 32, 64))
    n2 = _fbm_2d(sz, sz, 902, freqs=(8, 16, 32, 64, 96))
    salt_band = np.clip(np.sin((yy * 5.0 + n1 * 2.4) * math.pi) * 0.5 + 0.5, 0.0, 1.0)
    salt_crust = np.clip((n1 * 0.65 + salt_band * 0.35 - 0.58) * 3.0, 0.0, 1.0) ** 1.6
    crack = np.clip(1.0 - np.abs(np.sin((xx * 6.0 - yy * 4.0 + n1 * 2.8) * math.pi)) / 0.12, 0.0, 1.0) ** 2.4
    sb_r = (0.14 + n2 * 0.10) * (1.0 - salt_crust) + 0.80 * salt_crust - crack * 0.08
    sb_g = (0.18 + n2 * 0.11) * (1.0 - salt_crust) + 0.84 * salt_crust - crack * 0.07
    sb_b = (0.24 + n2 * 0.13) * (1.0 - salt_crust) + 0.88 * salt_crust - crack * 0.05
    sb_rgb = np.clip(np.stack([sb_r, sb_g, sb_b], axis=-1) * 255.0, 0, 255).astype(np.uint8)
    sb_nrm = _height_to_normal(n1 * 0.55 + n2 * 0.45 + salt_crust * 0.30 - crack * 0.85, strength=4.0)
    sb_met = np.zeros((sz, sz, 4), dtype=np.uint8)
    sb_met[:, :, 3] = np.clip((0.68 - salt_crust * 0.42 + n2 * 0.12) * 255.0, 0, 255).astype(np.uint8)
    paths["salt_basalt_albedo"] = _save_tex(sb_rgb, os.path.join(OUT_TEXTURES, "f9_custom_salt_basalt_albedo.png"), tex_tpl, "albedo")
    paths["salt_basalt_normal"] = _save_tex(sb_nrm, os.path.join(OUT_TEXTURES, "f9_custom_salt_basalt_normal.png"), tex_tpl, "normal")
    paths["salt_basalt_metallic"] = _save_tex(sb_met, os.path.join(OUT_TEXTURES, "f9_custom_salt_basalt_metallic.png"), tex_tpl, "metallic", mode="RGBA")

    # 2. Electric-Blue Ionic Crystal Lightning (vibrant cobalt -> cyan core, zero magenta)
    ni1 = _fbm_2d(sz, sz, 911, freqs=(4, 8, 16, 32))
    ni2 = _fbm_2d(sz, sz, 912, freqs=(8, 16, 32, 64))
    bolt = np.clip(1.0 - np.abs(np.sin((xx * 7.0 + yy * 3.0 + ni1 * 3.6) * math.pi)) / 0.14, 0.0, 1.0) ** 2.2
    ir = np.clip(0.06 + ni2 * 0.12 + bolt * 0.36, 0.0, 0.55)
    ig = np.clip(0.46 + ni1 * 0.30 + bolt * 0.24, 0.0, 0.96)
    ib = np.clip(0.86 + ni2 * 0.14, 0.0, 1.0)
    i_rgb = np.clip(np.stack([ir, ig, ib], axis=-1) * 255.0, 0, 255).astype(np.uint8)
    i_nrm = _height_to_normal(ni1 * 0.4 + ni2 * 0.6 + bolt * 0.5, strength=2.6)
    i_met = np.zeros((sz, sz, 4), dtype=np.uint8)
    i_met[:, :, 3] = np.clip((0.88 + bolt * 0.10) * 255.0, 0, 255).astype(np.uint8)
    paths["ionic_albedo"] = _save_tex(i_rgb, os.path.join(OUT_TEXTURES, "f9_custom_ionic_crystal_albedo.png"), tex_tpl, "albedo")
    paths["ionic_normal"] = _save_tex(i_nrm, os.path.join(OUT_TEXTURES, "f9_custom_ionic_crystal_normal.png"), tex_tpl, "normal")
    paths["ionic_metallic"] = _save_tex(i_met, os.path.join(OUT_TEXTURES, "f9_custom_ionic_crystal_metallic.png"), tex_tpl, "metallic", mode="RGBA")
    paths["ionic_emissive"] = _save_tex(i_rgb, os.path.join(OUT_TEXTURES, "f9_custom_ionic_crystal_emissive.png"), tex_tpl, "emissive")

    # 3. Weathered Coral & Barnacle Crust (porous pale bone-cream with muted slate-teal hollows)
    nc1 = _fbm_2d(sz, sz, 921, freqs=(6, 12, 24, 48, 96))
    nc2 = _fbm_2d(sz, sz, 922, freqs=(12, 24, 48, 96))
    pit = np.clip((0.46 - nc2) * 3.0, 0.0, 1.0) ** 1.5
    cr = (0.72 - nc1 * 0.16) * (1.0 - pit) + 0.24 * pit
    cg = (0.70 - nc1 * 0.14) * (1.0 - pit) + 0.30 * pit
    cb = (0.64 - nc1 * 0.10) * (1.0 - pit) + 0.32 * pit
    c_rgb = np.clip(np.stack([cr, cg, cb], axis=-1) * 255.0, 0, 255).astype(np.uint8)
    c_nrm = _height_to_normal(nc1 * 0.4 + nc2 * 0.6 - pit * 0.9, strength=4.2)
    c_met = np.zeros((sz, sz, 4), dtype=np.uint8)
    c_met[:, :, 3] = np.clip((0.26 - pit * 0.14 + nc1 * 0.10) * 255.0, 0, 255).astype(np.uint8)
    paths["coral_albedo"] = _save_tex(c_rgb, os.path.join(OUT_TEXTURES, "f9_custom_coral_barnacle_albedo.png"), tex_tpl, "albedo")
    paths["coral_normal"] = _save_tex(c_nrm, os.path.join(OUT_TEXTURES, "f9_custom_coral_barnacle_normal.png"), tex_tpl, "normal")
    paths["coral_metallic"] = _save_tex(c_met, os.path.join(OUT_TEXTURES, "f9_custom_coral_barnacle_metallic.png"), tex_tpl, "metallic", mode="RGBA")

    # 4. Corroded Marine Hull Steel (riveted storm-slate plates with rust streaks & salt spray)
    nh1 = _fbm_2d(sz, sz, 931, freqs=(4, 8, 16, 32, 64))
    nh2 = _fbm_2d(sz, sz, 932, freqs=(8, 16, 32, 64, 96))
    seam_x = np.clip(1.0 - np.abs(((xx * 4.0) % 1.0) - 0.5) / 0.015, 0.0, 1.0)
    seam_y = np.clip(1.0 - np.abs(((yy * 4.0) % 1.0) - 0.5) / 0.015, 0.0, 1.0)
    seam = np.maximum(seam_x, seam_y)
    streak = _fbm_2d(sz, sz, 933, freqs=(16, 32, 64)) * np.clip(1.0 - np.abs(((yy * 2.0) % 1.0) - 0.5) * 1.4, 0.0, 1.0)
    rust = np.clip((nh1 * 0.55 + streak * 0.45 - 0.52) * 2.8, 0.0, 1.0) ** 1.6
    st_r = (0.20 + nh2 * 0.09) * (1.0 - rust) + 0.46 * rust - seam * 0.09
    st_g = (0.25 + nh2 * 0.09) * (1.0 - rust) + 0.22 * rust - seam * 0.10
    st_b = (0.31 + nh2 * 0.10) * (1.0 - rust) + 0.13 * rust - seam * 0.11
    st_rgb = np.clip(np.stack([st_r, st_g, st_b], axis=-1) * 255.0, 0, 255).astype(np.uint8)
    st_nrm = _height_to_normal(nh2 * 0.45 + rust * 0.25 - seam * 0.85, strength=3.4)
    st_met = np.zeros((sz, sz, 4), dtype=np.uint8)
    stm = np.clip((0.78 * (1.0 - rust) + 0.22 * rust) * 255.0, 0, 255).astype(np.uint8)
    st_met[:, :, 0] = stm; st_met[:, :, 1] = stm; st_met[:, :, 2] = stm
    st_met[:, :, 3] = np.clip((0.64 * (1.0 - rust) + 0.24 * rust + nh2 * 0.10) * 255.0, 0, 255).astype(np.uint8)
    paths["hull_albedo"] = _save_tex(st_rgb, os.path.join(OUT_TEXTURES, "f9_custom_corroded_hull_albedo.png"), tex_tpl, "albedo")
    paths["hull_normal"] = _save_tex(st_nrm, os.path.join(OUT_TEXTURES, "f9_custom_corroded_hull_normal.png"), tex_tpl, "normal")
    paths["hull_metallic"] = _save_tex(st_met, os.path.join(OUT_TEXTURES, "f9_custom_corroded_hull_metallic.png"), tex_tpl, "metallic", mode="RGBA")

    # 5. Oxidized Marine Brass (warm antique brass with subtle verdigris patina)
    nb1 = _fbm_2d(sz, sz, 941, freqs=(4, 8, 16, 32, 64))
    nb2 = _fbm_2d(sz, sz, 942, freqs=(12, 24, 48, 96))
    verd = np.clip((nb1 - 0.60) * 2.8, 0.0, 1.0) ** 1.7
    br_r = (0.78 - nb2 * 0.12) * (1.0 - verd) + 0.22 * verd
    br_g = (0.58 - nb2 * 0.10) * (1.0 - verd) + 0.46 * verd
    br_b = (0.24 - nb2 * 0.05) * (1.0 - verd) + 0.40 * verd
    br_rgb = np.clip(np.stack([br_r, br_g, br_b], axis=-1) * 255.0, 0, 255).astype(np.uint8)
    br_nrm = _height_to_normal(nb2 * 0.65 + nb1 * 0.35 + verd * 0.3, strength=2.6)
    br_met = np.zeros((sz, sz, 4), dtype=np.uint8)
    brm = np.clip((0.92 * (1.0 - verd) + 0.28 * verd) * 255.0, 0, 255).astype(np.uint8)
    br_met[:, :, 0] = brm; br_met[:, :, 1] = brm; br_met[:, :, 2] = brm
    br_met[:, :, 3] = np.clip((0.76 * (1.0 - verd) + 0.30 * verd) * 255.0, 0, 255).astype(np.uint8)
    paths["brass_albedo"] = _save_tex(br_rgb, os.path.join(OUT_TEXTURES, "f9_custom_oxidized_brass_albedo.png"), tex_tpl, "albedo")
    paths["brass_normal"] = _save_tex(br_nrm, os.path.join(OUT_TEXTURES, "f9_custom_oxidized_brass_normal.png"), tex_tpl, "normal")
    paths["brass_metallic"] = _save_tex(br_met, os.path.join(OUT_TEXTURES, "f9_custom_oxidized_brass_metallic.png"), tex_tpl, "metallic", mode="RGBA")

    # 6. Weathered Sea Timber (soaked dark oak planks with plank seams & salt-bleached grain)
    nt1 = _fbm_2d(sz, sz, 951, freqs=(4, 8, 16, 32, 64))
    grain = np.sin((yy * 28.0 + nt1 * 4.5) * math.pi) * 0.5 + 0.5
    plank_seam = np.clip(1.0 - np.abs(((yy * 6.0) % 1.0) - 0.5) / 0.025, 0.0, 1.0)
    tm_r = (0.34 + grain * 0.14 - nt1 * 0.08) * (1.0 - plank_seam * 0.65)
    tm_g = (0.24 + grain * 0.11 - nt1 * 0.06) * (1.0 - plank_seam * 0.65)
    tm_b = (0.16 + grain * 0.08 - nt1 * 0.04) * (1.0 - plank_seam * 0.65)
    tm_rgb = np.clip(np.stack([tm_r, tm_g, tm_b], axis=-1) * 255.0, 0, 255).astype(np.uint8)
    tm_nrm = _height_to_normal(grain * 0.45 + nt1 * 0.35 - plank_seam * 0.9, strength=3.2)
    tm_met = np.zeros((sz, sz, 4), dtype=np.uint8)
    tm_met[:, :, 3] = np.clip((0.38 + nt1 * 0.18 - plank_seam * 0.20) * 255.0, 0, 255).astype(np.uint8)
    paths["timber_albedo"] = _save_tex(tm_rgb, os.path.join(OUT_TEXTURES, "f9_custom_weathered_timber_albedo.png"), tex_tpl, "albedo")
    paths["timber_normal"] = _save_tex(tm_nrm, os.path.join(OUT_TEXTURES, "f9_custom_weathered_timber_normal.png"), tex_tpl, "normal")
    paths["timber_metallic"] = _save_tex(tm_met, os.path.join(OUT_TEXTURES, "f9_custom_weathered_timber_metallic.png"), tex_tpl, "metallic", mode="RGBA")

    # 7. Storm-Stained Sail Canvas (woven ochre-ivory marine tarp with wet weathering)
    nv1 = _fbm_2d(sz, sz, 961, freqs=(4, 8, 16, 32))
    weave = (np.sin(xx * 180.0 * math.pi) * np.sin(yy * 180.0 * math.pi)) * 0.06
    cv_r = 0.72 - nv1 * 0.20 + weave
    cv_g = 0.66 - nv1 * 0.19 + weave
    cv_b = 0.54 - nv1 * 0.18 + weave
    cv_rgb = np.clip(np.stack([cv_r, cv_g, cv_b], axis=-1) * 255.0, 0, 255).astype(np.uint8)
    cv_nrm = _height_to_normal(weave * 2.5 + nv1 * 0.4, strength=2.4)
    cv_met = np.zeros((sz, sz, 4), dtype=np.uint8)
    cv_met[:, :, 3] = np.clip((0.20 + nv1 * 0.16) * 255.0, 0, 255).astype(np.uint8)
    paths["canvas_albedo"] = _save_tex(cv_rgb, os.path.join(OUT_TEXTURES, "f9_custom_storm_canvas_albedo.png"), tex_tpl, "albedo")
    paths["canvas_normal"] = _save_tex(cv_nrm, os.path.join(OUT_TEXTURES, "f9_custom_storm_canvas_normal.png"), tex_tpl, "normal")
    paths["canvas_metallic"] = _save_tex(cv_met, os.path.join(OUT_TEXTURES, "f9_custom_storm_canvas_metallic.png"), tex_tpl, "metallic", mode="RGBA")

    # 8. Warm Storm-Lantern Amber Glow
    na = _fbm_2d(sz, sz, 971, freqs=(4, 8, 16, 32))
    am_rgb = np.clip(np.stack([0.98 + na * 0.02, 0.58 + na * 0.26, 0.14 + na * 0.18], axis=-1) * 255.0, 0, 255).astype(np.uint8)
    paths["amber_albedo"] = _save_tex(am_rgb, os.path.join(OUT_TEXTURES, "f9_custom_beacon_amber_albedo.png"), tex_tpl, "albedo")
    paths["amber_emissive"] = _save_tex(am_rgb, os.path.join(OUT_TEXTURES, "f9_custom_beacon_amber_emissive.png"), tex_tpl, "emissive")

    # 9. Fresnel Cyan-Gold Lighthouse Lens Core
    nf = _fbm_2d(sz, sz, 981, freqs=(4, 8, 16, 32))
    ring = np.sin(yy * 14.0 * math.pi) * 0.5 + 0.5
    blend = np.clip(ring * 0.65 + nf * 0.35, 0.0, 1.0)
    fr_r = 0.16 * (1.0 - blend) + 0.98 * blend
    fr_g = 0.88 * (1.0 - blend) + 0.82 * blend
    fr_b = 1.00 * (1.0 - blend) + 0.38 * blend
    fr_rgb = np.clip(np.stack([fr_r, fr_g, fr_b], axis=-1) * 255.0, 0, 255).astype(np.uint8)
    paths["fresnel_albedo"] = _save_tex(fr_rgb, os.path.join(OUT_TEXTURES, "f9_custom_fresnel_core_albedo.png"), tex_tpl, "albedo")
    paths["fresnel_emissive"] = _save_tex(fr_rgb, os.path.join(OUT_TEXTURES, "f9_custom_fresnel_core_emissive.png"), tex_tpl, "emissive")

    # 10. Maritime Sea-Wall Granite (wet dark dressed stone blocks with salt mortar & tide stain)
    ns1 = _fbm_2d(sz, sz, 991, freqs=(4, 8, 16, 32, 64))
    brick_y = (yy * 8.0) % 1.0
    brick_x = ((xx * 4.0) + np.floor(yy * 8.0) * 0.5) % 1.0
    mortar = np.maximum(
        np.clip(1.0 - np.minimum(brick_y, 1.0 - brick_y) / 0.06, 0.0, 1.0),
        np.clip(1.0 - np.minimum(brick_x, 1.0 - brick_x) / 0.04, 0.0, 1.0),
    )
    sw_r = (0.28 + ns1 * 0.14) * (1.0 - mortar * 0.45) + mortar * 0.18
    sw_g = (0.31 + ns1 * 0.14) * (1.0 - mortar * 0.45) + mortar * 0.21
    sw_b = (0.35 + ns1 * 0.15) * (1.0 - mortar * 0.45) + mortar * 0.24
    sw_rgb = np.clip(np.stack([sw_r, sw_g, sw_b], axis=-1) * 255.0, 0, 255).astype(np.uint8)
    sw_nrm = _height_to_normal(ns1 * 0.6 - mortar * 0.85, strength=3.8)
    sw_met = np.zeros((sz, sz, 4), dtype=np.uint8)
    sw_met[:, :, 3] = np.clip((0.52 + ns1 * 0.18 - mortar * 0.24) * 255.0, 0, 255).astype(np.uint8)
    paths["seawall_albedo"] = _save_tex(sw_rgb, os.path.join(OUT_TEXTURES, "f9_custom_seawall_stone_albedo.png"), tex_tpl, "albedo")
    paths["seawall_normal"] = _save_tex(sw_nrm, os.path.join(OUT_TEXTURES, "f9_custom_seawall_stone_normal.png"), tex_tpl, "normal")
    paths["seawall_metallic"] = _save_tex(sw_met, os.path.join(OUT_TEXTURES, "f9_custom_seawall_stone_metallic.png"), tex_tpl, "metallic", mode="RGBA")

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
        "salt_basalt": _make_pbr_mat("Mat_F9SaltBasalt",     tex_paths["salt_basalt_albedo"], tex_paths["salt_basalt_normal"], metallic=0.06, roughness=0.40),
        "ionic":       _make_pbr_mat("Mat_F9IonicCrystal",   tex_paths["ionic_albedo"],       tex_paths["ionic_normal"],       tex_paths["ionic_emissive"],   metallic=0.10, roughness=0.16, emission_strength=3.4 if pass_num == 1 else 2.5),
        "coral":       _make_pbr_mat("Mat_F9CoralBarnacle",  tex_paths["coral_albedo"],       tex_paths["coral_normal"],       metallic=0.02, roughness=0.78),
        "hull":        _make_pbr_mat("Mat_F9CorrodedHull",   tex_paths["hull_albedo"],        tex_paths["hull_normal"],        metallic=0.76, roughness=0.42),
        "brass":       _make_pbr_mat("Mat_F9OxidizedBrass",  tex_paths["brass_albedo"],       tex_paths["brass_normal"],       metallic=0.88, roughness=0.28),
        "timber":      _make_pbr_mat("Mat_F9WeatheredTimber",tex_paths["timber_albedo"],      tex_paths["timber_normal"],      metallic=0.02, roughness=0.68),
        "canvas":      _make_pbr_mat("Mat_F9StormCanvas",    tex_paths["canvas_albedo"],      tex_paths["canvas_normal"],      metallic=0.00, roughness=0.84),
        "amber":       _make_pbr_mat("Mat_F9BeaconAmber",    tex_paths["amber_albedo"],       None,                            tex_paths["amber_emissive"],   metallic=0.04, roughness=0.18, emission_strength=3.8 if pass_num == 1 else 2.8),
        "fresnel":     _make_pbr_mat("Mat_F9FresnelCore",    tex_paths["fresnel_albedo"],     None,                            tex_paths["fresnel_emissive"], metallic=0.06, roughness=0.10, emission_strength=4.2 if pass_num == 1 else 3.2),
        "seawall":     _make_pbr_mat("Mat_F9SeawallStone",   tex_paths["seawall_albedo"],     tex_paths["seawall_normal"],     metallic=0.04, roughness=0.52),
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


def _add_cylinder_profile(bm, center_xy, profile_rz, segs=24, fluting=0.0, flute_n=12, rot_offset=0.0, uv_v_scale=1.0):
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


def _add_tube_along_points(bm, pts, radii, segs=10, cap_start=True, cap_end=True, uv_v_scale=1.0):
    from mathutils import Vector
    rings = []
    n = len(pts)
    for i, p in enumerate(pts):
        p = Vector(p)
        if i == 0:
            t = (Vector(pts[1]) - p).normalized()
        elif i == n - 1:
            t = (p - Vector(pts[-2])).normalized()
        else:
            t = (Vector(pts[i + 1]) - Vector(pts[i - 1])).normalized()
        if t.length < 1e-6:
            t = Vector((0, 0, 1))
        up = Vector((0, 0, 1)) if abs(t.z) < 0.92 else Vector((1, 0, 0))
        u = t.cross(up).normalized()
        v = t.cross(u).normalized()
        rad = radii[i] if isinstance(radii, (list, tuple)) else radii
        ring = []
        for s in range(segs):
            a = s * 2.0 * math.pi / segs
            ring.append(p + (u * math.cos(a) + v * math.sin(a)) * rad)
        rings.append(ring)
    _add_loft(bm, rings, cap_start=cap_start, cap_end=cap_end, uv_v_scale=uv_v_scale)


def _add_crystal_shard(bm, base_pos, direction, length, base_r, sides=6, tip_offset=0.18):
    from mathutils import Vector
    p0 = Vector(base_pos)
    d = Vector(direction).normalized()
    up = Vector((0, 0, 1)) if abs(d.z) < 0.92 else Vector((1, 0, 0))
    u = d.cross(up).normalized()
    v = d.cross(u).normalized()
    p_mid = p0 + d * (length * 0.68)
    p_tip = p0 + d * length
    ring0, ring1, ring2 = [], [], []
    for s in range(sides):
        a = s * 2.0 * math.pi / sides
        wob = 0.86 + 0.28 * abs(math.sin(a * 1.5))
        ring0.append(p0 + (u * math.cos(a) + v * math.sin(a)) * (base_r * 0.85 * wob))
        ring1.append(p_mid + (u * math.cos(a + 0.08) + v * math.sin(a + 0.08)) * (base_r * 1.05 * wob))
        ring2.append(p_tip - d * (length * 0.04) + (u * math.cos(a) + v * math.sin(a)) * (base_r * tip_offset))
    _add_loft(bm, [ring0, ring1, ring2], cap_start=True, cap_end=True, uv_v_scale=1.5)


def _add_torus(bm, center, major_r, minor_r, maj_segs=36, min_segs=10, rot_euler=(0, 0, 0)):
    from mathutils import Euler, Vector
    rot_m = Euler(rot_euler, "XYZ").to_matrix()
    rings = []
    for i in range(maj_segs):
        theta = i * 2.0 * math.pi / maj_segs
        ct, st = math.cos(theta), math.sin(theta)
        c_pt = Vector((ct * major_r, st * major_r, 0.0))
        rad_dir = Vector((ct, st, 0.0))
        ring = []
        for j in range(min_segs):
            phi = j * 2.0 * math.pi / min_segs
            local_p = c_pt + rad_dir * (math.cos(phi) * minor_r) + Vector((0.0, 0.0, math.sin(phi) * minor_r))
            ring.append(Vector(center) + rot_m @ local_p)
        rings.append(ring)
    _add_loft(bm, rings, cap_start=False, cap_end=False, uv_v_scale=1.0)
    # Connect last ring back to first ring manually using same vertices
    r_last = rings[-1]
    r_first = rings[0]
    _add_loft(bm, [r_last, r_first], cap_start=False, cap_end=False, uv_v_scale=0.1)


# ==============================================================================
# Custom Hero 1: f9_custom_ionic_salt_reef_spire (~11.0 m tall)
# ==============================================================================

def build_ionic_salt_reef_spire(mats, pass_num=1):
    import bmesh, random
    from mathutils import Vector

    rng = random.Random(9011)
    bm_rock = bmesh.new()
    bm_coral = bmesh.new()
    bm_ionic = bmesh.new()

    def build_spire_column(cx, cy, height, base_rx, base_ry, lean_x, lean_y, twist_amt, levels=16, segs=18, phase=0.0):
        rings = []
        for i in range(levels + 1):
            t = i / float(levels)
            z = t * height
            taper = (1.0 - t) ** 0.72 * (1.0 + 0.16 * math.sin(t * math.pi * 2.4 + phase))
            if i == levels:
                taper = 0.08
            elif i == 0:
                taper = 1.18
            ox = cx + lean_x * (t ** 1.35)
            oy = cy + lean_y * (t ** 1.35)
            ring = []
            for s in range(segs):
                a = s * 2.0 * math.pi / segs + t * twist_amt
                ridge = 1.0 + 0.24 * math.cos(a * 5.0 + t * 4.2 + phase) + 0.14 * math.sin(a * 8.0 - t * 6.0)
                if i == 0:
                    ridge *= 1.08
                rx = max(0.06, base_rx * taper * ridge)
                ry = max(0.06, base_ry * taper * ridge)
                ring.append(Vector((ox + math.cos(a) * rx, oy + math.sin(a) * ry, z)))
            rings.append(ring)
        _add_loft(bm_rock, rings, cap_start=True, cap_end=True, uv_v_scale=2.8)

    # Tiered cohesive tidal reef plinth (natural sea-stack mound, no flat splayed star)
    build_spire_column(0.0, 0.0, 2.8, 3.65, 3.30, 0.12, -0.08, 0.22, levels=8, segs=24, phase=0.3)
    build_spire_column(-1.35, 0.65, 2.0, 2.35, 2.05, -0.22, 0.15, -0.25, levels=6, segs=18, phase=1.4)
    build_spire_column(1.45, -0.55, 1.9, 2.25, 1.95, 0.20, -0.10, 0.20, levels=6, segs=18, phase=2.2)
    if pass_num >= 2:
        build_spire_column(0.15, -1.55, 1.45, 2.10, 1.65, 0.05, -0.25, 0.15, levels=5, segs=16, phase=3.4)
        build_spire_column(-0.35, 1.65, 1.65, 2.05, 1.60, -0.15, 0.20, -0.18, levels=5, segs=16, phase=0.9)

    # Main monumental jagged storm spire + secondary leaning sea-stacks
    build_spire_column(0.0, 0.0, 11.0, 2.05, 1.72, 1.05, -0.55, 0.85, levels=18, segs=18, phase=0.0)
    build_spire_column(-1.95, 0.55, 6.8, 1.25, 1.02, -0.95, 0.35, -0.65, levels=13, segs=15, phase=1.7)
    build_spire_column(1.65, -0.65, 5.4, 1.10, 0.96, 0.85, -0.40, 0.55, levels=11, segs=14, phase=2.9)
    if pass_num >= 2:
        # Added jagged needle shoulder & fractured arch buttress for richer silhouette
        build_spire_column(0.95, 1.35, 7.6, 0.96, 0.82, 0.45, 0.70, 0.75, levels=13, segs=14, phase=4.1)
        build_spire_column(-0.85, -1.65, 4.6, 1.02, 0.88, -0.35, -0.65, -0.50, levels=10, segs=12, phase=5.0)

    # Weathered coral & barnacle crust clusters hugging base & tidal zone
    barnacle_anchors = [
        (-2.1, -1.1, 0.9, 0.48), (-1.4, -1.7, 1.4, 0.40), (1.3, 1.5, 1.0, 0.52),
        (2.3, -0.4, 1.2, 0.44), (-2.6, 0.8, 0.8, 0.46), (0.6, -2.0, 1.6, 0.38),
        (0.2, 1.8, 2.3, 0.42), (-1.2, 1.3, 2.9, 0.36), (1.2, -1.1, 2.6, 0.38),
        (-0.8, -0.9, 4.1, 0.32), (0.9, 0.4, 4.6, 0.30), (0.1, 0.9, 5.4, 0.28),
    ]
    if pass_num >= 2:
        barnacle_anchors += [
            (-1.8, -0.2, 3.3, 0.38), (1.8, 0.9, 2.1, 0.44), (-0.4, 2.3, 1.1, 0.50),
            (0.9, -2.2, 1.1, 0.48), (-2.4, 1.5, 1.7, 0.36), (1.1, 1.2, 3.8, 0.34),
            (-0.2, -2.2, 1.8, 0.42), (1.7, -1.8, 1.5, 0.44), (-2.0, -1.9, 1.2, 0.44),
            (0.3, -1.4, 3.1, 0.35), (-1.1, -1.3, 2.6, 0.36), (0.9, -1.4, 3.7, 0.32),
        ]
    for bx, by, bz, br in barnacle_anchors:
        for _ in range(3):
            ox = bx + rng.uniform(-0.35, 0.35)
            oy = by + rng.uniform(-0.35, 0.35)
            oz = bz + rng.uniform(-0.22, 0.25)
            rr = br * rng.uniform(0.55, 1.0)
            bmesh.ops.create_icosphere(
                bm_coral,
                subdivisions=1,
                radius=rr,
                matrix=__import__("mathutils").Matrix.Translation((ox, oy, oz))
                @ __import__("mathutils").Matrix.Diagonal((1.1, 1.0, 0.72, 1.0)),
            )

    # Crackling electric-blue ionic crystal clusters bursting from fractured seams
    crystal_specs = [
        ((0.45, -1.15, 2.8), (0.55, -0.75, 0.55), 2.5, 0.28),
        ((0.95, -0.60, 4.4), (0.72, -0.35, 0.70), 2.8, 0.26),
        ((-0.65, -0.80, 5.8), (-0.65, -0.60, 0.65), 2.6, 0.24),
        ((0.25, 0.90, 6.9), (0.35, 0.70, 0.80), 2.9, 0.24),
        ((0.65, -0.35, 8.6), (0.45, -0.25, 0.92), 2.8, 0.22),
        ((-1.55, 0.15, 3.6), (-0.82, -0.30, 0.60), 2.3, 0.24),
        ((1.45, -0.45, 3.1), (0.80, -0.35, 0.58), 2.2, 0.22),
    ]
    if pass_num >= 2:
        crystal_specs += [
            ((0.05, -0.95, 1.5), (0.25, -0.90, 0.45), 2.1, 0.26),
            ((-1.05, 0.95, 5.1), (-0.75, 0.55, 0.55), 2.1, 0.20),
            ((1.15, 0.80, 5.2), (0.65, 0.65, 0.60), 2.2, 0.20),
            ((0.92, -0.52, 10.0), (0.32, -0.18, 0.98), 2.2, 0.17),
        ]
    for pos, d, ln, r in crystal_specs:
        _add_crystal_shard(bm_ionic, pos, d, ln, r, sides=6)
        if pass_num >= 2:
            # Companion smaller shards for natural mineral cluster silhouette
            d1 = (d[0] + 0.22, d[1] - 0.18, d[2] + 0.12)
            d2 = (d[0] - 0.20, d[1] + 0.16, d[2] + 0.08)
            _add_crystal_shard(bm_ionic, pos, d1, ln * 0.58, r * 0.64, sides=6)
            _add_crystal_shard(bm_ionic, pos, d2, ln * 0.44, r * 0.52, sides=6)

    # Diagonal crackling ionic lightning veins winding cleanly across the FRONT rock faces
    vein_paths = [
        [(-1.2, -1.6, 0.9), (-0.6, -1.7, 2.5), (0.2, -1.45, 4.2), (0.72, -1.05, 6.1), (0.86, -0.72, 8.2), (1.02, -0.48, 10.1)],
        [(1.5, 0.9, 0.9), (1.1, 1.1, 2.5), (0.55, 1.15, 4.3), (0.15, 0.95, 6.3), (0.45, 0.45, 8.4)],
    ]
    if pass_num >= 2:
        vein_paths += [
            [(-1.9, -0.6, 1.2), (-2.1, -0.35, 2.8), (-2.2, -0.15, 4.5), (-2.4, 0.15, 6.1)],
            [(1.9, -1.1, 1.0), (1.6, -1.05, 2.3), (1.15, -1.25, 3.6), (0.72, -1.05, 4.9)],
            [(-0.25, -1.95, 0.8), (-0.45, -1.80, 1.9), (-0.15, -1.60, 3.0), (0.20, -1.45, 4.2)],
        ]
    for vp in vein_paths:
        radii = [0.115 - 0.048 * (i / max(1, len(vp) - 1)) for i in range(len(vp))]
        _add_tube_along_points(bm_ionic, vp, radii, segs=6)

    return [
        _bm_to_obj(bm_rock,  "SaltReef_BasaltSpire", mats["salt_basalt"], smooth=False, box_uv_scale=0.35),
        _bm_to_obj(bm_coral, "SaltReef_CoralCrust",  mats["coral"],       smooth=False, box_uv_scale=0.80),
        _bm_to_obj(bm_ionic, "SaltReef_IonicVeins",  mats["ionic"],       smooth=False, box_uv_scale=0.60),
    ]


# ==============================================================================
# Custom Hero 2: f9_custom_wrecked_turbine_hull (~10.0 m tall)
# ==============================================================================

def build_wrecked_turbine_hull(mats, pass_num=1):
    import bmesh
    from mathutils import Euler, Matrix, Vector

    bm_rock = bmesh.new()
    bm_hull = bmesh.new()
    bm_brass = bmesh.new()
    bm_amber = bmesh.new()
    bm_ionic = bmesh.new()

    # Grounded shoal rock cradle supporting the half-submerged turbine
    _add_cylinder_profile(bm_rock, (0.0, 0.0), [(4.8, 0.0), (4.6, 0.7), (3.9, 1.5), (2.9, 2.1)], segs=20, fluting=0.14, flute_n=7)
    _add_cylinder_profile(bm_rock, (-2.6, -1.2), [(2.4, 0.0), (2.2, 0.8), (1.5, 1.6)], segs=14, fluting=0.18, flute_n=5)
    _add_cylinder_profile(bm_rock, (2.7, 1.1), [(2.2, 0.0), (1.9, 1.0), (1.3, 1.9)], segs=14, fluting=0.16, flute_n=6)

    # Turbine frame transformation: tilted dramatically into the shoal
    tilt = Matrix.Translation((0.0, 0.1, 4.35)) @ Euler((math.radians(20), math.radians(-16), math.radians(18)), "XYZ").to_matrix().to_4x4()

    def add_local_xform(bm, verts_count_before):
        for v in bm.verts[verts_count_before:]:
            v.co = tilt @ v.co

    # Build turbine in local space (axis along Y: front intake at -Y, tail at +Y)
    bm_lh = bmesh.new()
    bm_lb = bmesh.new()
    bm_la = bmesh.new()
    bm_li = bmesh.new()

    # Massive riveted outer intake cowling ring (hollow cylinder built via loft)
    segs = 32
    y_profile = [
        (-2.85, 3.15, 2.65),
        (-2.45, 3.55, 2.85),
        (-1.40, 3.72, 3.00),
        ( 0.00, 3.66, 2.95),
        ( 1.60, 3.35, 2.68),
        ( 2.80, 2.85, 2.24),
        ( 3.50, 2.35, 1.82),
    ]
    outer_rings, inner_rings = [], []
    for yp, ro, ri in y_profile:
        ro_ring, ri_ring = [], []
        for s in range(segs):
            a = s * 2.0 * math.pi / segs
            # Subtle torn dent on upper right hull
            dent = 0.0
            if yp < -1.0 and 0.35 < a < 1.35:
                dent = 0.38 * math.sin((a - 0.35) / 1.0 * math.pi)
            ro_ring.append(Vector((math.cos(a) * (ro - dent), yp, math.sin(a) * (ro - dent))))
            ri_ring.append(Vector((math.cos(a) * (ri - dent * 0.7), yp, math.sin(a) * (ri - dent * 0.7))))
        outer_rings.append(ro_ring)
        inner_rings.append(ri_ring)
    _add_loft(bm_lh, outer_rings, cap_start=False, cap_end=False, uv_v_scale=2.2)
    _add_loft(bm_lh, list(reversed(inner_rings)), cap_start=False, cap_end=False, uv_v_scale=2.2)
    # Cap front lip & rear exhaust lip connecting outer to inner
    _add_loft(bm_lh, [outer_rings[0], inner_rings[0]], cap_start=False, cap_end=False, uv_v_scale=0.35)
    _add_loft(bm_lh, [inner_rings[-1], outer_rings[-1]], cap_start=False, cap_end=False, uv_v_scale=0.35)

    # Heavy riveted armor bands / external reinforcement ribs
    for yp, rad in ((-2.40, 3.68), (-1.10, 3.84), (0.45, 3.74), (1.90, 3.30)):
        _add_torus(bm_lh, (0.0, yp, 0.0), rad, 0.14, maj_segs=32, min_segs=8, rot_euler=(math.pi * 0.5, 0.0, 0.0))

    # Longitudinal riveted fin strakes & dorsal keel spine
    for ang_deg in (0, 60, 120, 180, 240, 300):
        a = math.radians(ang_deg)
        cx, cz = math.cos(a) * 3.72, math.sin(a) * 3.72
        _add_box(bm_lh, (cx, -0.3, cz), (0.28, 4.4, 0.52), rot_euler=(0.0, -a + math.pi * 0.5, 0.0), bevel_amt=0.04)

    # Brass intake flange collar + bolts around front cowling
    _add_torus(bm_lb, (0.0, -2.82, 0.0), 3.00, 0.17, maj_segs=32, min_segs=10, rot_euler=(math.pi * 0.5, 0.0, 0.0))
    for s in range(16):
        a = s * 2.0 * math.pi / 16.0
        _add_box(bm_lb, (math.cos(a) * 3.06, -2.95, math.sin(a) * 3.06), (0.18, 0.18, 0.18), rot_euler=(0.0, -a, 0.0))

    # Center propeller spinner hub + drive shaft
    hub_prof = [(0.18, -2.75), (0.68, -2.35), (1.02, -1.65), (1.06, -0.35), (0.88, 1.40), (0.62, 2.95)]
    hub_rings = []
    for rad, yp in hub_prof:
        hub_rings.append([Vector((math.cos(s * 2 * math.pi / 20) * rad, yp, math.sin(s * 2 * math.pi / 20) * rad)) for s in range(20)])
    _add_loft(bm_lb, hub_rings, cap_start=True, cap_end=True, uv_v_scale=1.6)

    # 7 massive bent/chipped antique brass impeller blades
    n_blades = 7
    for b in range(n_blades):
        a = b * 2.0 * math.pi / n_blades
        bent = (b in (1, 4))
        sheared = (b == 5)
        blade_len = 1.95 if sheared else 2.52
        blade_rings = []
        steps = 6
        for i in range(steps + 1):
            t = i / float(steps)
            r = 0.88 + t * (blade_len - 0.88)
            width = 0.36 + 0.34 * math.sin(t * math.pi * 0.82)
            pitch = math.radians(32 + 22 * t)
            bend_y = (0.55 * (t ** 2)) if bent else 0.0
            twist_dir = Vector((math.cos(a), 0.0, math.sin(a)))
            tang_dir = Vector((-math.sin(a), 0.0, math.cos(a)))
            c = twist_dir * r + Vector((0.0, -1.35 + bend_y, 0.0))
            chord_dir = tang_dir * math.cos(pitch) + Vector((0.0, math.sin(pitch), 0.0))
            thick_dir = tang_dir * (-math.sin(pitch)) + Vector((0.0, math.cos(pitch), 0.0))
            th = 0.095 * (1.0 - 0.45 * t)
            blade_rings.append([
                c - chord_dir * (width * 0.5) - thick_dir * th,
                c + chord_dir * (width * 0.5) - thick_dir * th,
                c + chord_dir * (width * 0.5) + thick_dir * th,
                c - chord_dir * (width * 0.5) + thick_dir * th,
            ])
        _add_loft(bm_lb, blade_rings, cap_start=True, cap_end=True, uv_v_scale=1.2)

    # Dorsal exhaust manifold pipes + storm-lamp beacon cages
    for side in (-1.0, 1.0):
        pipe_pts = [
            (side * 2.55, 0.8, 2.75),
            (side * 2.95, 1.4, 3.65),
            (side * 2.95, 2.3, 4.40),
            (side * 2.95, 3.1, 4.85),
        ]
        _add_tube_along_points(bm_lh, pipe_pts, [0.34, 0.30, 0.28, 0.26], segs=10)
        _add_torus(bm_lb, pipe_pts[-1], 0.30, 0.06, maj_segs=16, min_segs=6, rot_euler=(math.radians(30), 0.0, 0.0))

    # Storm-lamp beacons welded flush onto the outer cowling circumference via radial brackets
    beacon_angles_deg = [52, 90, 128] if pass_num < 2 else [48, 82, 118, 152]
    for adeg in beacon_angles_deg:
        a = math.radians(adeg)
        r_hull = 3.56
        by = -2.18
        rx, rz = math.cos(a), math.sin(a)
        bx_base, bz_base = rx * (r_hull - 0.12), rz * (r_hull - 0.12)
        bx_top, bz_top = rx * (r_hull + 0.34), rz * (r_hull + 0.34)
        # Welded steel radial bracket arm anchored deep inside cowling
        _add_tube_along_points(bm_lh, [(bx_base, by, bz_base), (bx_top, by, bz_top)], [0.22, 0.16], segs=8)
        bx, bz = rx * (r_hull + 0.56), rz * (r_hull + 0.56)
        _add_box(bm_lh, (bx_top, by, bz_top), (0.46, 0.46, 0.24), rot_euler=(0.0, -a + math.pi * 0.5, 0.0), bevel_amt=0.04)
        _add_cylinder_profile(bm_la, (bx, by), [(0.22, bz - 0.22), (0.26, bz + 0.12), (0.20, bz + 0.32)], segs=12)
        _add_torus(bm_lb, (bx, by, bz + 0.32), 0.25, 0.048, maj_segs=14, min_segs=6)
        _add_torus(bm_lb, (bx, by, bz - 0.22), 0.25, 0.048, maj_segs=14, min_segs=6)
        for s in range(4):
            ca = s * math.pi * 0.5 + 0.4
            _add_box(bm_lb, (bx + math.cos(ca) * 0.25, by + math.sin(ca) * 0.25, bz + 0.05), (0.045, 0.045, 0.54))

    # Rear ionic core remnant glowing inside the cracked housing
    _add_cylinder_profile(bm_li, (0.0, 2.35), [(0.92, 0.0), (1.15, 0.0)], segs=12)
    if pass_num >= 2:
        # Inner core glowing ring right behind impeller blades + side brass coolant conduits
        _add_torus(bm_li, (0.0, -0.35, 0.0), 1.85, 0.13, maj_segs=28, min_segs=8, rot_euler=(math.pi * 0.5, 0.0, 0.0))
        _add_torus(bm_li, (0.0, 1.35, 0.0), 1.65, 0.14, maj_segs=24, min_segs=8, rot_euler=(math.pi * 0.5, 0.0, 0.0))
        _add_tube_along_points(bm_lb, [(-3.35, -1.8, 1.1), (-3.85, -0.4, 1.8), (-3.65, 1.6, 1.2)], 0.14, segs=8)
        _add_tube_along_points(bm_lb, [(3.35, -1.6, 1.2), (3.85, 0.1, 1.9), (3.55, 1.8, 1.3)], 0.14, segs=8)

    # Transform local turbine parts into world space & merge into global bmeshes
    def merge_transformed(src, dst, xf):
        src.transform(xf)
        me_tmp = __import__("bpy").data.meshes.new("_tmp_merge")
        src.to_mesh(me_tmp)
        src.free()
        dst.from_mesh(me_tmp)
        __import__("bpy").data.meshes.remove(me_tmp)

    merge_transformed(bm_lh, bm_hull, tilt)
    merge_transformed(bm_lb, bm_brass, tilt)
    merge_transformed(bm_la, bm_amber, tilt)
    merge_transformed(bm_li, bm_ionic, tilt)

    # Add grounded diagonal mooring steel struts wedging hull to shoal
    _add_tube_along_points(bm_hull, [(-2.6, -1.8, 0.8), (-2.2, -1.6, 2.7)], 0.18, segs=8)
    _add_tube_along_points(bm_hull, [(2.8, -0.8, 0.9), (2.5, -0.7, 2.8)], 0.18, segs=8)

    return [
        _bm_to_obj(bm_rock,  "Turbine_ShoalRock", mats["salt_basalt"], smooth=False, box_uv_scale=0.35),
        _bm_to_obj(bm_hull,  "Turbine_SteelHull", mats["hull"],        smooth=True,  box_uv_scale=0.30),
        _bm_to_obj(bm_brass, "Turbine_BrassTrim", mats["brass"],       smooth=True,  box_uv_scale=0.45),
        _bm_to_obj(bm_amber, "Turbine_Beacons",   mats["amber"],       smooth=True,  box_uv_scale=0.80),
        _bm_to_obj(bm_ionic, "Turbine_IonicCore", mats["ionic"],       smooth=True,  box_uv_scale=0.60),
    ]


# ==============================================================================
# Custom Hero 3: f9_custom_refugee_cargo_pontoon (~9.0 m span, ~5.6 m tall)
# ==============================================================================

def build_refugee_cargo_pontoon(mats, pass_num=1):
    import bmesh
    from mathutils import Vector

    bm_hull = bmesh.new()
    bm_timber = bmesh.new()
    bm_canvas = bmesh.new()
    bm_brass = bmesh.new()
    bm_amber = bmesh.new()

    # Twin heavy steel buoyancy pontoons grounded at Z=0
    for sx in (-2.05, 2.05):
        prof = [
            (sx, -4.40, 0.72, 0.25),
            (sx, -3.55, 0.82, 0.68),
            (sx,  3.55, 0.82, 0.68),
            (sx,  4.40, 0.72, 0.25),
        ]
        rings = []
        for cx, cy, ry, rx_z in prof:
            ring = []
            for s in range(16):
                a = s * 2.0 * math.pi / 16.0
                x = cx + math.cos(a) * ry
                z = max(0.0, 0.74 + math.sin(a) * (rx_z + 0.45))
                ring.append(Vector((x, cy, z)))
            rings.append(ring)
        _add_loft(bm_hull, rings, cap_start=True, cap_end=True, uv_v_scale=2.2)
        # Riveted steel pontoon bumper hoops
        for yy in (-3.0, -1.5, 0.0, 1.5, 3.0):
            _add_torus(bm_hull, (sx, yy, 0.74), 0.84, 0.08, maj_segs=20, min_segs=6, rot_euler=(math.pi * 0.5, 0.0, 0.0))

    # Cross-steel chassis I-beams spanning twin pontoons
    for yy in (-3.2, -1.6, 0.0, 1.6, 3.2):
        _add_box(bm_hull, (0.0, yy, 1.38), (5.2, 0.28, 0.28), bevel_amt=0.03)

    # Weathered timber planked salvage deck
    n_planks = 22
    for i in range(n_planks):
        py = -3.70 + (i / float(n_planks - 1)) * 7.40
        pw = 5.45 if (i % 3 != 0) else 5.32
        _add_box(bm_timber, (0.0, py, 1.58), (pw, 0.30, 0.14), bevel_amt=0.02)

    # Raised side timber curb rails & lashed cross-beams
    for sx in (-2.55, 2.55):
        _add_box(bm_timber, (sx, 0.0, 1.72), (0.28, 7.60, 0.20), bevel_amt=0.03)
    # 4 heavy corner cast-iron mooring bollards + brass rope collars
    for sx in (-2.42, 2.42):
        for sy in (-3.45, 3.45):
            _add_cylinder_profile(bm_hull, (sx, sy), [(0.24, 1.62), (0.22, 1.76), (0.16, 2.28), (0.22, 2.38), (0.22, 2.48)], segs=12)
            _add_torus(bm_brass, (sx, sy, 2.02), 0.20, 0.055, maj_segs=14, min_segs=6)
            if pass_num >= 2:
                _add_torus(bm_brass, (sx, sy, 1.88), 0.22, 0.055, maj_segs=14, min_segs=6)

    # Boarding ramp sloping gently off the stern (-Y) down to Z=0
    _add_box(bm_timber, (0.0, -4.65, 0.80), (2.20, 2.38, 0.16), rot_euler=(math.radians(32), 0.0, 0.0), bevel_amt=0.02)
    for rx in (-1.02, 1.02):
        _add_box(bm_hull, (rx, -4.65, 0.90), (0.12, 2.42, 0.16), rot_euler=(math.radians(32), 0.0, 0.0))
    if pass_num >= 2:
        # Non-slip marine cross-cleat treads along boarding gangway
        for ci in range(6):
            t = (ci + 0.5) / 6.0
            cy_r = -3.72 - t * 1.88
            cz_r = 1.46 - t * 1.18
            _add_box(bm_timber, (0.0, cy_r, cz_r), (1.96, 0.11, 0.09), rot_euler=(math.radians(32), 0.0, 0.0))

    # Ribbed steel arch canopy frame over center cargo bay
    arch_ys = (-2.1, -0.7, 0.7, 2.1)
    for ay in arch_ys:
        pts = []
        for s in range(13):
            a = math.pi * (s / 12.0)
            pts.append((math.cos(a) * 2.25, ay, 3.05 + math.sin(a) * 1.95))
        _add_tube_along_points(bm_hull, pts, 0.085, segs=8)
        for sx in (-2.25, 2.25):
            _add_box(bm_hull, (sx, ay, 2.35), (0.14, 0.14, 1.48))

    # Draped weathered canvas canopy with subtle sag between steel ribs
    can_rings = []
    y_steps = 12
    for yi in range(y_steps + 1):
        yv = -2.25 + (yi / float(y_steps)) * 4.50
        sag = 0.08 * abs(math.sin(((yv + 2.1) / 1.4) * math.pi))
        ring = []
        for s in range(15):
            a = math.pi * (s / 14.0)
            ring.append(Vector((math.cos(a) * 2.36, yv, 3.06 + math.sin(a) * (2.02 - sag))))
        can_rings.append(ring)
    _add_loft(bm_canvas, can_rings, cap_start=False, cap_end=False, uv_v_scale=1.6, closed_u=False)
    # Give canvas slight outer thickness via inner shell
    in_rings = [[Vector((p.x * 0.97, p.y, p.z - 0.06)) for p in r] for r in can_rings]
    _add_loft(bm_canvas, list(reversed(in_rings)), cap_start=False, cap_end=False, uv_v_scale=1.6, closed_u=False)

    # Strapped supply barrels & cargo crates inside canopy bay
    barrel_coords = [(-1.35, -1.25), (-1.35, -0.35), (-0.55, -0.80), (1.25, 1.10), (1.25, 0.25)]
    for bx, by in barrel_coords:
        _add_cylinder_profile(bm_hull, (bx, by), [(0.34, 1.65), (0.39, 2.05), (0.39, 2.45), (0.34, 2.82)], segs=14)
        _add_torus(bm_brass, (bx, by, 1.98), 0.39, 0.032, maj_segs=16, min_segs=6)
        _add_torus(bm_brass, (bx, by, 2.50), 0.39, 0.032, maj_segs=16, min_segs=6)

    crate_specs = [
        ((0.95, -0.95, 2.05), (1.15, 0.95, 0.82), 0.12),
        ((-0.85, 1.15, 2.05), (1.25, 1.05, 0.82), -0.08),
        ((-0.85, 1.10, 2.82), (0.88, 0.78, 0.72), 0.22),
    ]
    for pos, sz, rz in crate_specs:
        _add_box(bm_timber, pos, sz, rot_euler=(0, 0, rz), bevel_amt=0.04)
        _add_box(bm_brass, pos, (sz[0] * 1.02, 0.10, sz[2] * 1.02), rot_euler=(0, 0, rz))

    # 4 corner timber lantern davit posts with glowing warm deck lanterns
    for sx in (-2.42, 2.42):
        for sy in (-2.85, 2.85):
            _add_box(bm_timber, (sx, sy, 2.95), (0.18, 0.18, 2.65), bevel_amt=0.02)
            inward = -1.0 if sx > 0 else 1.0
            _add_box(bm_timber, (sx + inward * 0.34, sy, 4.18), (0.82, 0.14, 0.14))
            lx, ly, lz = sx + inward * 0.62, sy, 3.68
            _add_tube_along_points(bm_brass, [(lx, ly, 4.12), (lx, ly, 3.92)], 0.03, segs=6)
            _add_cylinder_profile(bm_amber, (lx, ly), [(0.16, lz - 0.18), (0.20, lz + 0.08), (0.16, lz + 0.22)], segs=10)
            _add_torus(bm_brass, (lx, ly, lz + 0.22), 0.19, 0.035, maj_segs=12, min_segs=6)
            _add_torus(bm_brass, (lx, ly, lz - 0.18), 0.19, 0.035, maj_segs=12, min_segs=6)

    # Low safety guardrails along sides
    for sx in (-2.55, 2.55):
        _add_tube_along_points(bm_hull, [(sx, -3.2, 2.42), (sx, 3.2, 2.42)], 0.045, segs=8)
        for ry in (-2.4, -1.2, 0.0, 1.2, 2.4):
            _add_box(bm_hull, (sx, ry, 2.08), (0.09, 0.09, 0.68))

    if pass_num >= 2:
        # Bow anchor chain coil + pennant flag mast for stronger maritime silhouette
        _add_tube_along_points(bm_timber, [(0.0, 3.25, 1.62), (0.0, 3.25, 5.55)], [0.11, 0.06], segs=8)
        _add_box(bm_canvas, (0.62, 3.25, 5.10), (1.18, 0.05, 0.56), rot_euler=(0.0, 0.0, 0.18))
        _add_torus(bm_brass, (0.0, 3.25, 5.58), 0.10, 0.03, maj_segs=12, min_segs=6)
        # Side life-buoys hung on steel canopy posts
        for sx in (-2.40, 2.40):
            _add_torus(bm_amber, (sx, -0.7, 2.48), 0.28, 0.085, maj_segs=16, min_segs=8, rot_euler=(0.0, math.pi * 0.5, 0.0))

    return [
        _bm_to_obj(bm_hull,   "Pontoon_SteelHull",   mats["hull"],   smooth=True,  box_uv_scale=0.35),
        _bm_to_obj(bm_timber, "Pontoon_TimberDeck",  mats["timber"], smooth=False, box_uv_scale=0.45),
        _bm_to_obj(bm_canvas, "Pontoon_StormCanvas", mats["canvas"], smooth=True,  box_uv_scale=0.40),
        _bm_to_obj(bm_brass,  "Pontoon_BrassFittings",mats["brass"], smooth=True,  box_uv_scale=0.60),
        _bm_to_obj(bm_amber,  "Pontoon_DeckLanterns",mats["amber"],  smooth=True,  box_uv_scale=0.90),
    ]


# ==============================================================================
# Custom Hero 4: f9_custom_storm_eye_lighthouse (~16.0 m tall)
# ==============================================================================

def build_storm_eye_lighthouse(mats, pass_num=1):
    import bmesh
    from mathutils import Vector

    bm_stone = bmesh.new()
    bm_hull = bmesh.new()
    bm_brass = bmesh.new()
    bm_amber = bmesh.new()
    bm_fresnel = bmesh.new()

    # 1. Tiered hexagonal sea-wall plinth grounded at Z=0
    _add_cylinder_profile(bm_stone, (0.0, 0.0), [(4.45, 0.0), (4.20, 1.35), (3.75, 2.15)], segs=6, rot_offset=math.pi / 6.0, uv_v_scale=1.5)
    _add_cylinder_profile(bm_stone, (0.0, 0.0), [(3.55, 2.10), (3.38, 2.58)], segs=6, rot_offset=math.pi / 6.0, uv_v_scale=0.6)
    # Angled wave-breaker buttress fins at all 6 hex corners
    for i in range(6):
        a = i * math.pi / 3.0 + math.pi / 6.0
        bx, by = math.cos(a) * 3.65, math.sin(a) * 3.65
        _add_box(bm_stone, (bx, by, 1.15), (0.92, 1.35, 2.30), rot_euler=(0.0, math.radians(-16), a + math.pi * 0.5), bevel_amt=0.06)
        # Iron mooring ring bollard on sea-wall ledge
        _add_torus(bm_brass, (math.cos(a) * 3.35, math.sin(a) * 3.35, 2.66), 0.19, 0.055, maj_segs=12, min_segs=6, rot_euler=(math.pi * 0.5, 0.0, a))

    # Recessed storm-hatch entrance on front (-Y)
    _add_box(bm_stone, (0.0, -2.55, 3.35), (1.85, 1.25, 2.05), bevel_amt=0.06)
    _add_box(bm_hull,  (0.0, -3.14, 3.22), (1.16, 0.22, 1.66), bevel_amt=0.03)
    _add_torus(bm_brass, (0.0, -3.28, 3.22), 0.28, 0.045, maj_segs=16, min_segs=6, rot_euler=(math.pi * 0.5, 0.0, 0.0))

    # 2. Tapered riveted cast-iron lighthouse shaft
    tower_prof = [
        (2.45, 2.45),
        (2.26, 4.40),
        (2.02, 6.80),
        (1.78, 9.10),
        (1.62, 10.60),
    ]
    _add_cylinder_profile(bm_hull, (0.0, 0.0), tower_prof, segs=24, fluting=0.0, uv_v_scale=3.2)

    # Heavy weathered brass compression bands along tower shaft
    for r_band, z_band in ((2.38, 3.2), (2.22, 5.1), (2.00, 7.1), (1.80, 9.0), (1.66, 10.45)):
        _add_torus(bm_brass, (0.0, 0.0, z_band), r_band, 0.11, maj_segs=28, min_segs=8)

    # Vertical riveted iron stiffening ribs
    for s in range(8):
        a = s * 2.0 * math.pi / 8.0
        pts = [(math.cos(a) * (r + 0.06), math.sin(a) * (r + 0.06), z) for r, z in tower_prof]
        _add_tube_along_points(bm_hull, pts, 0.085, segs=6)

    # Warm glowing amber porthole windows rising up the shaft
    for idx, (rz, z_win) in enumerate(((2.16, 5.75), (1.92, 7.95), (1.72, 9.75))):
        a = math.radians(-110 + idx * 75)
        wx, wy = math.cos(a) * (rz + 0.06), math.sin(a) * (rz + 0.06)
        _add_torus(bm_brass, (wx, wy, z_win), 0.36, 0.08, maj_segs=16, min_segs=6, rot_euler=(0.0, math.pi * 0.5, a))
        _add_box(bm_amber, (wx, wy, z_win), (0.14, 0.54, 0.54), rot_euler=(0.0, 0.0, a))

    # 3. Exterior spiral steel catwalk winding cleanly around the tower
    n_walk = 36
    inner_pts, outer_pts, rail_pts = [], [], []
    for i in range(n_walk + 1):
        t = i / float(n_walk)
        z = 2.65 + t * 7.80
        a = math.radians(-65) + t * math.pi * 2.35
        r_shaft = 2.45 * (1.0 - t) + 1.62 * t
        r_in = r_shaft + 0.04
        r_out = r_shaft + 0.72
        inner_pts.append(Vector((math.cos(a) * r_in, math.sin(a) * r_in, z)))
        outer_pts.append(Vector((math.cos(a) * r_out, math.sin(a) * r_out, z)))
        rail_pts.append(Vector((math.cos(a) * (r_out - 0.04), math.sin(a) * (r_out - 0.04), z + 0.92)))
        if i % 3 == 0:
            # Cantilever support bracket underneath catwalk
            b_mid = Vector((math.cos(a) * (r_shaft + 0.36), math.sin(a) * (r_shaft + 0.36), z - 0.25))
            b_wall = Vector((math.cos(a) * r_shaft, math.sin(a) * r_shaft, z - 0.62))
            _add_tube_along_points(bm_hull, [b_wall, b_mid, outer_pts[-1]], 0.065, segs=6)
            # Vertical handrail stanchion post
            _add_tube_along_points(bm_brass, [outer_pts[-1], rail_pts[-1]], 0.045, segs=6)

    # Catwalk deck ribbon (solid slab with thickness)
    top_rings = [[inner_pts[i], outer_pts[i]] for i in range(n_walk + 1)]
    bot_rings = [[inner_pts[i] - Vector((0, 0, 0.14)), outer_pts[i] - Vector((0, 0, 0.14))] for i in range(n_walk + 1)]
    _add_loft(bm_hull, top_rings, cap_start=True, cap_end=True, uv_v_scale=4.0, closed_u=False)
    _add_loft(bm_hull, list(reversed(bot_rings)), cap_start=True, cap_end=True, uv_v_scale=4.0, closed_u=False)
    _add_tube_along_points(bm_brass, rail_pts, 0.055, segs=6)

    # 4. Flared upper watch gallery deck with ornate corbels & railing cage
    _add_cylinder_profile(bm_hull, (0.0, 0.0), [(1.62, 10.45), (2.42, 10.95), (2.78, 11.20), (2.78, 11.46)], segs=24, uv_v_scale=1.0)
    _add_torus(bm_brass, (0.0, 0.0, 11.46), 2.74, 0.10, maj_segs=28, min_segs=8)
    _add_torus(bm_brass, (0.0, 0.0, 12.40), 2.72, 0.075, maj_segs=28, min_segs=8)
    for s in range(12):
        a = s * 2.0 * math.pi / 12.0
        _add_tube_along_points(bm_brass, [(math.cos(a) * 2.70, math.sin(a) * 2.70, 11.46), (math.cos(a) * 2.70, math.sin(a) * 2.70, 12.40)], 0.05, segs=6)
        _add_box(bm_hull, (math.cos(a) * 2.15, math.sin(a) * 2.15, 10.75), (0.24, 0.72, 0.65), rot_euler=(0.0, math.radians(-22), a + math.pi * 0.5))

    # 5. Hero Fresnel cyan-gold crystal lens cage
    _add_cylinder_profile(bm_fresnel, (0.0, 0.0), [(1.38, 11.50), (1.58, 12.15), (1.58, 13.05), (1.38, 13.65)], segs=18, uv_v_scale=2.0)
    # Stepped brass Fresnel rings framing the glowing core
    for z_fr, r_fr in ((11.65, 1.50), (12.12, 1.66), (12.60, 1.72), (13.08, 1.66), (13.52, 1.50)):
        _add_torus(bm_brass, (0.0, 0.0, z_fr), r_fr, 0.075, maj_segs=24, min_segs=8)
    # Outer vertical brass astragal cage bars
    for s in range(8):
        a = s * 2.0 * math.pi / 8.0
        _add_tube_along_points(bm_brass, [
            (math.cos(a) * 1.78, math.sin(a) * 1.78, 11.46),
            (math.cos(a) * 1.84, math.sin(a) * 1.84, 12.60),
            (math.cos(a) * 1.78, math.sin(a) * 1.78, 13.72),
        ], 0.08, segs=6)

    # 6. Riveted dome roof + lightning-rod finial array
    _add_cylinder_profile(bm_hull, (0.0, 0.0), [(1.98, 13.65), (1.88, 13.95), (1.35, 14.52), (0.65, 14.95), (0.20, 15.12)], segs=20, uv_v_scale=1.2)
    _add_torus(bm_brass, (0.0, 0.0, 13.72), 1.98, 0.11, maj_segs=24, min_segs=8)
    # Central lightning rod mast + storm-vane arms
    _add_cylinder_profile(bm_brass, (0.0, 0.0), [(0.16, 15.05), (0.08, 15.65), (0.025, 16.00)], segs=10)
    for s in range(4):
        a = s * math.pi * 0.5 + math.pi * 0.25
        _add_tube_along_points(bm_brass, [
            (0.0, 0.0, 15.32),
            (math.cos(a) * 0.68, math.sin(a) * 0.68, 15.56),
            (math.cos(a) * 0.88, math.sin(a) * 0.88, 15.92),
        ], [0.045, 0.032, 0.018], segs=6)

    if pass_num >= 2:
        # Brass compass halo hovering subtly around Fresnel cage & base storm lanterns
        _add_torus(bm_brass, (0.0, 0.0, 12.60), 2.15, 0.06, maj_segs=32, min_segs=8, rot_euler=(math.radians(22), math.radians(-14), 0.0))
        for side in (-1.0, 1.0):
            lx, ly, lz = side * 1.15, -3.22, 3.85
            _add_cylinder_profile(bm_amber, (lx, ly), [(0.14, lz - 0.14), (0.17, lz + 0.12), (0.14, lz + 0.24)], segs=10)
            _add_torus(bm_brass, (lx, ly, lz + 0.24), 0.17, 0.035, maj_segs=12, min_segs=6)
        # Dual heavy lower side sea-wall bollards
        for side in (-1.0, 1.0):
            _add_cylinder_profile(bm_hull, (side * 2.8, -3.2), [(0.24, 2.05), (0.20, 2.55), (0.26, 2.66)], segs=12)

    return [
        _bm_to_obj(bm_stone,   "Lighthouse_SeawallPlinth", mats["seawall"], smooth=False, box_uv_scale=0.35),
        _bm_to_obj(bm_hull,    "Lighthouse_IronTower",     mats["hull"],    smooth=True,  box_uv_scale=0.28),
        _bm_to_obj(bm_brass,   "Lighthouse_BrassCage",     mats["brass"],   smooth=True,  box_uv_scale=0.45),
        _bm_to_obj(bm_amber,   "Lighthouse_Portholes",     mats["amber"],   smooth=True,  box_uv_scale=0.90),
        _bm_to_obj(bm_fresnel, "Lighthouse_FresnelCore",   mats["fresnel"], smooth=True,  box_uv_scale=0.65),
    ]


# ==============================================================================
# Finalize, Ground at Z=0 (Unity Y=0), Export Custom Hero FBX
# ==============================================================================

def _finalize_and_export(objs, cid, target_dim, scale_mode, fbx_tpl):
    import bpy
    from mathutils import Matrix, Vector

    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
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
    ref = dz if scale_mode == "height" else max(dx, dy, dz)
    scale = target_dim / max(ref, 1e-4)
    obj.data.transform(Matrix.Scale(scale, 4) @ Matrix.Translation(Vector((-cx, -cy, -min_z))))
    obj.data.update()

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
    while fbx_bytes > MAX_CUSTOM_FBX_BYTES and attempt < 4:
        attempt += 1
        mod = obj.modifiers.new(f"CustDec_{attempt}", "DECIMATE")
        mod.decimate_type = "COLLAPSE"
        mod.ratio = max(0.30, (MAX_CUSTOM_FBX_BYTES * 0.80) / float(fbx_bytes))
        mod.use_collapse_triangulate = True
        bpy.ops.object.modifier_apply(modifier=mod.name)
        fbx_bytes = do_export()

    write_fbx_meta(fbx_out, fbx_tpl, f"Models/EnvironmentKit/Phase9/{cid}.fbx")
    tris = sum(len(p.vertices) - 2 for p in obj.data.polygons)
    print(f"  EXPORTED CUSTOM {cid}.fbx ({fbx_bytes/1e6:.2f} MB, {tris:,} tris, dims=({dx*scale:.2f}, {dy*scale:.2f}, {dz*scale:.2f})m)", flush=True)


# ==============================================================================
# Render 2x2 Showcase Grid of 4 Custom Heroes (Cycles CPU)
# ==============================================================================

def render_custom_quad(out_png, pass_label):
    import bpy
    from mathutils import Vector
    from PIL import Image, ImageDraw, ImageFont

    specs = [
        ("f9_custom_ionic_salt_reef_spire", "1. IONIC SALT REEF SPIRE (11.0m)",  (0.68, -0.82, 0.34), 2.75),
        ("f9_custom_wrecked_turbine_hull",  "2. WRECKED TURBINE HULL (10.0m)",   (0.46, -0.94, 0.24), 2.65),
        ("f9_custom_refugee_cargo_pontoon", "3. REFUGEE CARGO PONTOON (9.0m)",   (0.68, -0.82, 0.42), 2.82),
        ("f9_custom_storm_eye_lighthouse",  "4. STORM EYE LIGHTHOUSE (16.0m)",   (0.60, -0.88, 0.22), 3.12),
    ]
    tmp_paths = []
    for cid, title, cam_dir, dist_mult in specs:
        bpy.ops.wm.read_factory_settings(use_empty=True)
        scene = bpy.context.scene
        scene.render.engine = "CYCLES"
        scene.cycles.device = "CPU"
        scene.cycles.samples = 16
        scene.cycles.use_denoising = False
        scene.cycles.max_bounces = 3
        scene.cycles.diffuse_bounces = 2
        scene.cycles.glossy_bounces = 2
        scene.render.resolution_x = 640
        scene.render.resolution_y = 480
        scene.render.image_settings.file_format = "PNG"
        scene.view_settings.view_transform = "Filmic"
        scene.view_settings.look = "Medium High Contrast"
        scene.view_settings.exposure = 0.28

        world = bpy.data.worlds.new("StormStudio")
        scene.world = world
        world.use_nodes = True
        bg = world.node_tree.nodes.get("Background")
        bg.inputs["Color"].default_value = (0.045, 0.072, 0.118, 1.0)
        bg.inputs["Strength"].default_value = 0.92

        k = bpy.data.lights.new("Key", "SUN")
        k.energy = 4.0; k.color = (0.94, 0.96, 1.0); k.angle = math.radians(4.0)
        ko = bpy.data.objects.new("Key", k); scene.collection.objects.link(ko)
        ko.rotation_euler = (math.radians(46), math.radians(12), math.radians(42))

        fl = bpy.data.lights.new("Fill", "SUN")
        fl.energy = 2.0; fl.color = (0.45, 0.72, 1.0); fl.angle = math.radians(18.0)
        fo = bpy.data.objects.new("Fill", fl); scene.collection.objects.link(fo)
        fo.rotation_euler = (math.radians(64), 0, math.radians(-136))

        rim = bpy.data.lights.new("Rim", "SUN")
        rim.energy = 1.6; rim.color = (1.0, 0.80, 0.52); rim.angle = math.radians(8.0)
        ro = bpy.data.objects.new("Rim", rim); scene.collection.objects.link(ro)
        ro.rotation_euler = (math.radians(52), 0, math.radians(168))

        bpy.ops.mesh.primitive_circle_add(vertices=48, radius=32.0, fill_type="NGON", location=(0, 0, -0.02))
        g = bpy.context.active_object
        gm = bpy.data.materials.new("Gnd")
        gm.use_nodes = True
        gb = gm.node_tree.nodes.get("Principled BSDF")
        gb.inputs["Base Color"].default_value = (0.048, 0.068, 0.102, 1.0)
        gb.inputs["Roughness"].default_value = 0.55
        g.data.materials.append(gm)

        fbx_path = os.path.join(OUT_MODELS, f"{cid}.fbx")
        bpy.ops.import_scene.fbx(filepath=fbx_path)
        imported = [o for o in bpy.context.scene.objects if o.type == "MESH" and o != g]
        for o in imported:
            for m in o.data.materials:
                if m and m.use_nodes:
                    bsdf = next((n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED"), None)
                    if bsdf:
                        ln = m.name.lower()
                        if any(t in ln for t in ("ionic", "amber", "fresnel")):
                            em = bsdf.inputs.get("Emission Color") or bsdf.inputs.get("Emission")
                            if em and not em.is_linked and bsdf.inputs["Base Color"].is_linked:
                                m.node_tree.links.new(bsdf.inputs["Base Color"].links[0].from_socket, em)
                            if "Emission Strength" in bsdf.inputs:
                                bsdf.inputs["Emission Strength"].default_value = 3.2 if "fresnel" in ln else 2.6

        min_v = Vector((1e9, 1e9, 1e9))
        max_v = Vector((-1e9, -1e9, -1e9))
        for o in imported:
            for c in o.bound_box:
                wc = o.matrix_world @ Vector(c)
                min_v.x = min(min_v.x, wc.x); min_v.y = min(min_v.y, wc.y); min_v.z = min(min_v.z, wc.z)
                max_v.x = max(max_v.x, wc.x); max_v.y = max(max_v.y, wc.y); max_v.z = max(max_v.z, wc.z)
        size = max_v - min_v
        radius = max(size.length * 0.5, 0.5)
        center = (min_v + max_v) * 0.5

        cd = bpy.data.cameras.new("Cam")
        cd.lens = 38
        co = bpy.data.objects.new("Cam", cd); scene.collection.objects.link(co)
        scene.camera = co
        dv = Vector(cam_dir).normalized() * (radius * dist_mult)
        co.location = center + dv
        co.rotation_euler = (center - co.location).to_track_quat("-Z", "Y").to_euler()
        cd.clip_start = 0.05; cd.clip_end = 250.0

        tp = f"/tmp/p9_custom_{cid}.png"
        scene.render.filepath = tp
        bpy.ops.render.render(write_still=True)
        tmp_paths.append((title, tp))

    canvas = Image.new("RGB", (1280, 1020), (10, 14, 24))
    draw = ImageDraw.Draw(canvas)
    try:
        font_h = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 22)
        font_s = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 14)
    except Exception:
        font_h = font_s = ImageFont.load_default()

    draw.text((22, 16), f"PHASE 9 (MAR DE NEVOA OMEGA) CUSTOM HERO SCULPTS — {pass_label} | Cycles CPU", fill=(142, 224, 255), font=font_h)
    for i, (title, tp) in enumerate(tmp_paths):
        im = Image.open(tp).convert("RGB").resize((640, 480), Image.LANCZOS)
        x = (i % 2) * 640
        y = 60 + (i // 2) * 480
        canvas.paste(im, (x, y))
        draw.rectangle([x, y, x + 639, y + 30], fill=(12, 18, 30))
        draw.rectangle([x, y, x + 6, y + 30], fill=(92, 220, 255) if i % 2 == 0 else (255, 198, 92))
        draw.text((x + 14, y + 7), title, fill=(240, 248, 255), font=font_s)
        draw.rectangle([x, y, x + 639, y + 479], outline=(42, 64, 92), width=1)
    canvas.save(out_png, "PNG", optimize=True)
    print(f"SAVED {out_png} ({canvas.size[0]}x{canvas.size[1]}, {os.path.getsize(out_png)/1e6:.2f} MB)", flush=True)


# ==============================================================================
# Drive Asset Conversion (10 assets -> Unity FBX + extracted PBR PNGs)
# ==============================================================================

def convert_drive_assets(fbx_tpl, tex_tpl, only_ids=None):
    import bpy
    from mathutils import Matrix, Vector
    from PIL import Image

    def pil_from_blender_image(img, tag):
        tmp = f"/tmp/_p9_img_{tag}.png"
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
                    bsdf.inputs["Metallic"].default_value = 0.25
                    bsdf.inputs["Roughness"].default_value = 0.52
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
                        bsdf.inputs["Roughness"].default_value = 0.52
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
        if only_ids and cid not in only_ids:
            continue
        # Check for optional decoded GLB if Draco/WebP fallback was created
        dec_fn = raw_fn.replace(".glb", "_decoded.glb")
        raw_path = os.path.join(RAW_DIR, dec_fn) if os.path.exists(os.path.join(RAW_DIR, dec_fn)) else os.path.join(RAW_DIR, raw_fn)
        if not os.path.exists(raw_path):
            raise RuntimeError(f"Missing raw model for {cid}: {raw_path}")
        ext = os.path.splitext(raw_path)[1].lower()
        print(f"\n=== [{cat}] {cid} ({os.path.basename(raw_path)}, {os.path.getsize(raw_path)/1e6:.2f} MB) ===", flush=True)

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
                elif cid == "f9_obelisk_of_xulazar":
                    mat_names = " ".join((m.name.lower() for m in o.data.materials if m))
                    if any(k in ln or k in mat_names for k in ("lightray", "lotus", "tree1", "tree2", "terrain_m", "pplane")):
                        bpy.data.objects.remove(o, do_unlink=True)
        for m in list(bpy.data.materials):
            ml = m.name.lower()
            if ml in ("bg_01", "backdrop"):
                bpy.data.materials.remove(m, do_unlink=True)
            elif cid == "f9_obelisk_of_xulazar" and m.use_nodes:
                if any(k in ml for k in ("obelisk_m", "rings_m", "lambert7")):
                    bsdf = next((n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED"), None)
                    if bsdf and "Alpha" in bsdf.inputs:
                        for lk in list(bsdf.inputs["Alpha"].links):
                            m.node_tree.links.remove(lk)
                        bsdf.inputs["Alpha"].default_value = 1.0
                    m.blend_method = "OPAQUE"

        meshes = [o for o in bpy.context.scene.objects if o.type == "MESH" and len(o.data.vertices) > 0]
        if not meshes:
            raise RuntimeError(f"No meshes in {cid}")

        for m in list(bpy.data.materials):
            if m.users == 0:
                bpy.data.materials.remove(m, do_unlink=True)
        # Also remove materials not referenced by remaining meshes
        used_mats = {m for o in meshes for m in o.data.materials if m}
        for m in list(bpy.data.materials):
            if m not in used_mats:
                bpy.data.materials.remove(m, do_unlink=True)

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
        if len(obj.data.polygons) > 60000:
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
            mod.ratio = max(0.015, min(0.95, float(target_tris) / float(orig_polys)))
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

        write_fbx_meta(fbx_out, fbx_tpl, f"Models/EnvironmentKit/Phase9/{cid}.fbx")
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
# Full 14-Asset Cycles CPU Contact Sheet (7x2 crisp widescreen grid)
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

    world = bpy.data.worlds.new("StormSheet")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    bg.inputs["Color"].default_value = (0.048, 0.072, 0.118, 1.0)
    bg.inputs["Strength"].default_value = 0.96

    k = bpy.data.lights.new("Key", "SUN")
    k.energy = 3.9; k.color = (0.94, 0.96, 1.0); k.angle = math.radians(4.5)
    ko = bpy.data.objects.new("Key", k); scene.collection.objects.link(ko)
    ko.rotation_euler = (math.radians(48), math.radians(10), math.radians(38))

    fl = bpy.data.lights.new("Fill", "SUN")
    fl.energy = 2.0; fl.color = (0.48, 0.72, 1.0); fl.angle = math.radians(16.0)
    fo = bpy.data.objects.new("Fill", fl); scene.collection.objects.link(fo)
    fo.rotation_euler = (math.radians(65), 0, math.radians(-142))

    bpy.ops.mesh.primitive_circle_add(vertices=48, radius=10.0, fill_type="NGON", location=(0, 0, 0))
    ground = bpy.context.active_object
    gm = bpy.data.materials.new("Gnd")
    gm.use_nodes = True
    gb = gm.node_tree.nodes.get("Principled BSDF")
    gb.inputs["Base Color"].default_value = (0.045, 0.068, 0.105, 1.0)
    gb.inputs["Roughness"].default_value = 0.80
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
                        if any(t in ln for t in ("ionic", "amber", "fresnel", "beacon", "glow", "emit", "flame", "light")):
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

    cols, rows = 7, 2
    tw, th, hdr = 300, 300, 56
    sheet = Image.new("RGB", (cols * tw, rows * th + hdr), (10, 14, 24))
    draw = ImageDraw.Draw(sheet)
    try:
        font_lg = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 21)
        font_sm = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 11)
        font_xs = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf", 10)
    except Exception:
        font_lg = font_sm = font_xs = ImageFont.load_default()

    draw.text((20, 16), f"PHASE 9 (MAR DE NEVOA OMEGA) ENVIRONMENT KIT — {len(tiles)}/14 FBX (10 Drive + 4 Custom AAA + 5 Reuses) | Cycles CPU",
              fill=(142, 224, 255), font=font_lg)

    for i, (cid, cat, is_custom, tp, polys, fbytes) in enumerate(tiles):
        x = (i % cols) * tw
        y = hdr + (i // cols) * th
        im = Image.open(tp).convert("RGB").resize((tw, th), Image.LANCZOS)
        sheet.paste(im, (x, y))
        cc = CATEGORY_COLORS.get(cat, (200, 200, 200))
        draw.rectangle([x, y, x + tw - 1, y + 22], fill=(10, 14, 24))
        draw.rectangle([x, y, x + 5, y + 22], fill=cc)
        label = cid + (" *" if is_custom else "")
        draw.text((x + 9, y + 5), label[:34], fill=(242, 248, 255), font=font_sm)
        tag = f"{cat} | {polys/1000.0:.1f}k tri | {fbytes/1024:.0f} KB"
        draw.rectangle([x, y + th - 19, x + tw - 1, y + th - 1], fill=(10, 14, 24))
        draw.text((x + 8, y + th - 15), tag, fill=cc, font=font_xs)
        draw.rectangle([x, y, x + tw - 1, y + th - 1], outline=(42, 64, 92), width=1)

    sheet.save(CONTACT_SHEET_PATH, "PNG", optimize=True)
    print(f"CONTACT SHEET SAVED: {CONTACT_SHEET_PATH} ({sheet.size[0]}x{sheet.size[1]}, {os.path.getsize(CONTACT_SHEET_PATH)/1e6:.2f} MB)", flush=True)


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else sys.argv[1:]
    step = ""
    only_ids = None
    for a in argv:
        if a.startswith("--step="):
            step = a.split("=", 1)[1].strip()
        elif a.startswith("--only="):
            only_ids = {x.strip() for x in a.split("=", 1)[1].split(",") if x.strip()}

    if step == "verify":
        verify_all()
        return

    ensure_folder_meta(os.path.dirname(OUT_MODELS), "Models/EnvironmentKit")
    ensure_folder_meta(OUT_MODELS, "Models/EnvironmentKit/Phase9")
    ensure_folder_meta(os.path.dirname(OUT_TEXTURES), "Textures/EnvironmentKit")
    ensure_folder_meta(OUT_TEXTURES, "Textures/EnvironmentKit/Phase9")
    fbx_tpl, tex_tpl = load_meta_templates()

    if step == "convert_drive":
        convert_drive_assets(fbx_tpl, tex_tpl, only_ids=only_ids)
    elif step in ("custom_pass1", "custom_pass2"):
        import bpy
        pnum = 1 if step == "custom_pass1" else 2
        expected = {
            "salt_basalt_albedo":  "f9_custom_salt_basalt_albedo.png",
            "salt_basalt_normal":  "f9_custom_salt_basalt_normal.png",
            "salt_basalt_metallic":"f9_custom_salt_basalt_metallic.png",
            "ionic_albedo":        "f9_custom_ionic_crystal_albedo.png",
            "ionic_normal":        "f9_custom_ionic_crystal_normal.png",
            "ionic_metallic":      "f9_custom_ionic_crystal_metallic.png",
            "ionic_emissive":      "f9_custom_ionic_crystal_emissive.png",
            "coral_albedo":        "f9_custom_coral_barnacle_albedo.png",
            "coral_normal":        "f9_custom_coral_barnacle_normal.png",
            "coral_metallic":      "f9_custom_coral_barnacle_metallic.png",
            "hull_albedo":         "f9_custom_corroded_hull_albedo.png",
            "hull_normal":         "f9_custom_corroded_hull_normal.png",
            "hull_metallic":       "f9_custom_corroded_hull_metallic.png",
            "brass_albedo":        "f9_custom_oxidized_brass_albedo.png",
            "brass_normal":        "f9_custom_oxidized_brass_normal.png",
            "brass_metallic":      "f9_custom_oxidized_brass_metallic.png",
            "timber_albedo":       "f9_custom_weathered_timber_albedo.png",
            "timber_normal":       "f9_custom_weathered_timber_normal.png",
            "timber_metallic":     "f9_custom_weathered_timber_metallic.png",
            "canvas_albedo":       "f9_custom_storm_canvas_albedo.png",
            "canvas_normal":       "f9_custom_storm_canvas_normal.png",
            "canvas_metallic":     "f9_custom_storm_canvas_metallic.png",
            "amber_albedo":        "f9_custom_beacon_amber_albedo.png",
            "amber_emissive":      "f9_custom_beacon_amber_emissive.png",
            "fresnel_albedo":      "f9_custom_fresnel_core_albedo.png",
            "fresnel_emissive":    "f9_custom_fresnel_core_emissive.png",
            "seawall_albedo":      "f9_custom_seawall_stone_albedo.png",
            "seawall_normal":      "f9_custom_seawall_stone_normal.png",
            "seawall_metallic":    "f9_custom_seawall_stone_metallic.png",
        }
        cand = {k: os.path.join(OUT_TEXTURES, v) for k, v in expected.items()}
        if pnum == 2 and all(os.path.exists(p) for p in cand.values()):
            tex_paths = cand
            print(f"REUSING {len(tex_paths)} existing 1K PBR textures in {OUT_TEXTURES}", flush=True)
        else:
            tex_paths = generate_custom_pbr_textures(tex_tpl)

        builders = [
            ("f9_custom_ionic_salt_reef_spire", build_ionic_salt_reef_spire, 11.0, "height"),
            ("f9_custom_wrecked_turbine_hull",  build_wrecked_turbine_hull,  10.0, "height"),
            ("f9_custom_refugee_cargo_pontoon", build_refugee_cargo_pontoon,  9.0, "max_dim"),
            ("f9_custom_storm_eye_lighthouse",  build_storm_eye_lighthouse,  16.0, "height"),
        ]
        for cid, fn, tdim, smode in builders:
            bpy.ops.wm.read_factory_settings(use_empty=True)
            mats = _build_material_library(tex_paths, pass_num=pnum)
            objs = fn(mats, pass_num=pnum)
            _finalize_and_export(objs, cid, tdim, smode, fbx_tpl)

        out_png = PASS1_IMG if pnum == 1 else PASS2_IMG
        label = "PASS 1" if pnum == 1 else "PASS 2 (AAA REFINED)"
        render_custom_quad(out_png, label)
    elif step == "contact_sheet":
        render_contact_sheet()
    else:
        raise ValueError(f"Unknown step: {step}")


if __name__ == "__main__":
    main()
