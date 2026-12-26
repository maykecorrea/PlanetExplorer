#!/usr/bin/env python3
"""
Blender 4.0.2 headless pipeline for Phase 7 (Fenda dos Destrocos) Environment Kit:
  - 16 Google Drive assets:
      * 3 Master v5 Endgame FBXs
      * 4 Master v5 Secret Aether FBXs
      * 6 Phase 1/2 fd_* Drive FBXs
      * 3 Sci-Fi Wreck/Container/Catwalk GLBs
    -> Unity-ready FBXs (< 2.5 MB, grounded at Y=0) + external PBR textures
  - 2 custom Blender-sculpted AAA hero assets (mandatory Pass 1 -> critique -> Pass 2):
      1. f7_custom_tugboat_dock_pylon     (~10.0 m tall)
      2. f7_custom_split_dreadnought_rib  (~14.0 m tall arch)
  - 1 Phase 2 reuse referenced in-place (NO copy): vm_ship_hull_wreck
  - Procedural 1K PBR PNG textures (albedo / normal / URP metallic-gloss / emissive)
  - Deterministic MD5 Unity .meta files + full global GUID collision audit
  - Cycles CPU comparison renders (phase7_custom_pass1.png, phase7_custom_pass2.png)
    and full 18-asset contact sheet (phase7_kit_contact_sheet.png)

Usage:
  env -u PYTHONPATH -u PYTHONHOME /usr/bin/blender --background --python BlenderSource/Scripts/build_phase7_fenda_kit.py -- --step=convert_drive
  env -u PYTHONPATH -u PYTHONHOME /usr/bin/blender --background --python BlenderSource/Scripts/build_phase7_fenda_kit.py -- --step=custom_pass1
  env -u PYTHONPATH -u PYTHONHOME /usr/bin/blender --background --python BlenderSource/Scripts/build_phase7_fenda_kit.py -- --step=custom_pass2
  env -u PYTHONPATH -u PYTHONHOME /usr/bin/blender --background --python BlenderSource/Scripts/build_phase7_fenda_kit.py -- --step=contact_sheet
  python3 BlenderSource/Scripts/build_phase7_fenda_kit.py -- --step=verify
"""

import hashlib
import json
import math
import os
import re
import sys

REPO_ROOT = "/home/antigravity/maykecorrea/PlanetExplorer"
OUT_MODELS = os.path.join(REPO_ROOT, "Game/Assets/Resources/Models/EnvironmentKit/Phase7")
OUT_TEXTURES = os.path.join(REPO_ROOT, "Game/Assets/Resources/Textures/EnvironmentKit/Phase7")
ASSETS_ROOT = os.path.join(REPO_ROOT, "Game/Assets")

RAW_DIR = "/tmp/p7_drive_raw"
TILES_DIR = "/tmp/p7_contact_tiles"
REPORT_PATH = "/tmp/p7_conversion_report.json"

ARTIFACT_DIR = "/home/antigravity/.gemini/jetski/brain/v1/default/jetski_remote_agents_3p_devbox/983b108c-e908-451b-a069-fa2ba65ec636"
PASS1_IMG = os.path.join(ARTIFACT_DIR, "phase7_custom_pass1.png")
PASS2_IMG = os.path.join(ARTIFACT_DIR, "phase7_custom_pass2.png")
CONTACT_SHEET_PATH = os.path.join(ARTIFACT_DIR, "phase7_kit_contact_sheet.png")

MAX_FBX_BYTES = int(2.40 * 1024 * 1024)
MAX_CUSTOM_FBX_BYTES = int(1.92 * 1024 * 1024)
MAX_PNG_TEX_BYTES = int(1.85 * 1024 * 1024)

# (id, source_name, category, target_tris, tex_max, is_foliage, scale_mode, target_dim)
# scale_mode: "keep" | "height" | "max_dim"
DRIVE_ASSETS = [
    # 3 Master v5 Endgame FBXs
    ("f7_broken_deck_walkway_4m",     "f7_broken_deck_walkway_4m",     "WreckIndustrial", 18000, 1024, False, "keep",    2.2),
    ("f7_dimensional_anchor_beacon",  "f7_dimensional_anchor_beacon",  "Landmark",        22000, 1024, False, "keep",    6.5),
    ("f7_leviathan_hull_arena_arch",  "f7_leviathan_hull_arena_arch",  "BossArena",       24000, 1024, False, "keep",    11.0),
    # 4 Master v5 Secret Aether FBXs
    ("sec_aether_archon_altar",       "sec_aether_archon_altar",       "BossArena",       22000, 1024, False, "keep",    4.8),
    ("sec_aether_fractured_floor_4m", "sec_aether_fractured_floor_4m", "Architecture",    16000, 1024, False, "keep",    1.8),
    ("sec_aether_plasma_spire",       "sec_aether_plasma_spire",       "Crystal",         20000, 1024, False, "keep",    8.0),
    ("sec_aether_rift_bridge_arch",   "sec_aether_rift_bridge_arch",   "WaterBridge",     22000, 1024, False, "keep",    6.5),
    # 6 Phase 1/2 fd_* Drive FBXs
    ("fd_crystal_rift_electric",      "fd_crystal_rift_electric",      "Crystal",         18000, 1024, False, "keep",    5.0),
    ("fd_ship_hull_wreck_a",          "fd_ship_hull_wreck_a",          "WreckIndustrial", 22000, 1024, False, "keep",    6.0),
    ("fd_rock_floating_shard",        "fd_rock_floating_shard",        "RockCliff",       16000, 1024, False, "keep",    4.5),
    ("fd_void_spore_tendril",         "fd_void_spore_tendril",         "Flora",           16000, 1024, False, "keep",    4.0),
    ("fd_cave_hull_corridor",         "fd_cave_hull_corridor",         "Architecture",    20000, 1024, False, "keep",    6.0),
    ("fd_energy_rift_bridge",         "fd_energy_rift_bridge",         "WaterBridge",     20000, 1024, False, "keep",    5.0),
    # 3 Sci-Fi GLBs
    ("f7_colony_ship_wreck",          "Ancient_Colony_Ship_Wreck",     "WreckIndustrial", 24000, 1024, False, "max_dim", 18.0),
    ("f7_scifi_container_epsilon",    "Scifi_Container_Epsilon",       "PropClutter",     16000, 1024, False, "max_dim", 5.2),
    ("f7_steel_catwalk",              "Modular_Steel_Catwalk",         "Architecture",    20000, 1024, False, "max_dim", 8.0),
]

CUSTOM_ASSETS = [
    ("f7_custom_tugboat_dock_pylon",    "custom_tugboat_dock_pylon",    "CustomHero", 10.0, "height"),
    ("f7_custom_split_dreadnought_rib", "custom_split_dreadnought_rib", "CustomHero", 14.0, "height"),
]

ALL_IDS = [(a[0], a[2], False) for a in DRIVE_ASSETS] + [(c[0], c[2], True) for c in CUSTOM_ASSETS]

CATEGORY_COLORS = {
    "BossArena":       (255, 118, 92),
    "Landmark":        (96, 224, 255),
    "Architecture":    (150, 186, 224),
    "WreckIndustrial": (236, 166, 86),
    "WaterBridge":     (88, 240, 232),
    "Crystal":         (92, 236, 255),
    "RockCliff":       (156, 168, 186),
    "Flora":           (168, 128, 248),
    "PropClutter":     (224, 194, 96),
    "CustomHero":      (255, 214, 72),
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
    phase7_count = 0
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
            if "EnvironmentKit/Phase7" in rel or "FendaDestrocosPhase7DriveAssetCatalog" in rel:
                phase7_count += 1
            if g in seen:
                dups.append((g, seen[g], rel))
            else:
                seen[g] = rel

    print(f"META CHECK: scanned {len(seen)} unique GUIDs ({phase7_count} Phase7 metas). Collisions: {len(dups)}")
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
        print(f"  FBX {cid:38s} | {sz/1e6:5.2f} MB | cat={cat}{' (CUSTOM)' if is_custom else ''}")

    tex_files = [
        f for f in os.listdir(OUT_TEXTURES)
        if f.lower().endswith((".png", ".jpg", ".jpeg"))
    ] if os.path.isdir(OUT_TEXTURES) else []
    tex_total = sum(os.path.getsize(os.path.join(OUT_TEXTURES, f)) for f in tex_files)
    tex_no_meta = [f for f in tex_files if not os.path.exists(os.path.join(OUT_TEXTURES, f + ".meta"))]

    print(f"FBX SUMMARY: {len(ALL_IDS)-len(missing)}/{len(ALL_IDS)} present | total {fbx_total/1e6:.2f} MB | max {fbx_max[1]}={fbx_max[0]/1e6:.2f} MB")
    print(f"TEX SUMMARY: {len(tex_files)} textures | total {tex_total/1e6:.2f} MB | missing .meta: {len(tex_no_meta)}")

    # Verify Phase 2 reuse exists without duplication
    p2_reuses = ["vm_ship_hull_wreck"]
    for rid in p2_reuses:
        p2p = os.path.join(REPO_ROOT, "Game/Assets/Resources/Models/EnvironmentKit/Phase2", f"{rid}.fbx")
        p7p = os.path.join(OUT_MODELS, f"{rid}.fbx")
        if not os.path.exists(p2p):
            raise RuntimeError(f"Missing Phase 2 reuse FBX: {p2p}")
        if os.path.exists(p7p):
            raise RuntimeError(f"Phase 2 reuse must NOT be copied into Phase 7: {p7p}")
    print(f"PHASE 2 REUSES OK: {', '.join(p2_reuses)} (referenced in-place, zero copies)")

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
        raise RuntimeError("Phase 7 verification failed!")
    print("PHASE 7 VERIFY: ALL OK")


# ==============================================================================
# Procedural 1K PBR Texture Library (Fenda dos Destrocos Industrial/Rift Kit)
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

    # 1. Weathered gunmetal dreadnought hull steel (panel seams, rivets, orbital scorch & subtle rust)
    n1 = _fbm_2d(sz, sz, 701, freqs=(4, 8, 16, 32, 64))
    n2 = _fbm_2d(sz, sz, 702, freqs=(12, 24, 48, 96))
    px_seam_x = np.abs(((xx * 4.0) % 1.0) - 0.5)
    py_seam_y = np.abs(((yy * 4.0) % 1.0) - 0.5)
    seam = ((px_seam_x > 0.486) | (py_seam_y > 0.486)).astype(np.float32)
    # Rivets along panel borders
    rx = np.abs(((xx * 32.0) % 1.0) - 0.5)
    ry = np.abs(((yy * 32.0) % 1.0) - 0.5)
    border_band = ((px_seam_x > 0.445) & (px_seam_x < 0.478)) | ((py_seam_y > 0.445) & (py_seam_y < 0.478))
    rivet = (border_band & ((rx * rx + ry * ry) < 0.045)).astype(np.float32)
    rust = np.clip((n1 - 0.62) * 2.5 + seam * 0.25, 0.0, 1.0) ** 2.0
    scorch = np.clip((n2 - 0.66) * 2.2, 0.0, 1.0)
    # Cool slate steel + warm rust + dark scorch
    st_r = (0.20 + n1 * 0.11 + n2 * 0.06) * (1.0 - rust * 0.65) + 0.36 * rust * 0.65
    st_g = (0.23 + n1 * 0.12 + n2 * 0.06) * (1.0 - rust * 0.65) + 0.17 * rust * 0.65
    st_b = (0.28 + n1 * 0.12 + n2 * 0.05) * (1.0 - rust * 0.65) + 0.10 * rust * 0.65
    st_r = st_r * (1.0 - seam * 0.58 - scorch * 0.28) + rivet * 0.08
    st_g = st_g * (1.0 - seam * 0.58 - scorch * 0.28) + rivet * 0.08
    st_b = st_b * (1.0 - seam * 0.58 - scorch * 0.28) + rivet * 0.09
    hull_rgb = np.clip(np.stack([st_r, st_g, st_b], axis=-1) * 255.0, 0, 255).astype(np.uint8)
    hull_h = 0.55 + n2 * 0.20 - seam * 0.62 + rivet * 0.34
    hull_nrm = _height_to_normal(hull_h, strength=4.2)
    hull_met = np.zeros((sz, sz, 4), dtype=np.uint8)
    m_val = np.clip((0.84 * (1.0 - rust * 0.72) - seam * 0.35) * 255.0, 0, 255).astype(np.uint8)
    hull_met[:, :, 0] = m_val; hull_met[:, :, 1] = m_val; hull_met[:, :, 2] = m_val
    hull_met[:, :, 3] = np.clip((0.54 * (1.0 - rust * 0.62) + n2 * 0.14 - seam * 0.22) * 255.0, 0, 255).astype(np.uint8)
    paths["steel_albedo"] = _save_tex(hull_rgb, os.path.join(OUT_TEXTURES, "f7_custom_hull_steel_albedo.png"), tex_tpl, "albedo")
    paths["steel_normal"] = _save_tex(hull_nrm, os.path.join(OUT_TEXTURES, "f7_custom_hull_steel_normal.png"), tex_tpl, "normal")
    paths["steel_metallic"] = _save_tex(hull_met, os.path.join(OUT_TEXTURES, "f7_custom_hull_steel_metallic.png"), tex_tpl, "metallic", mode="RGBA")

    # 2. Oxidized industrial copper/bronze girders (warm metallic contrast against cool cyan rift!)
    nc1 = _fbm_2d(sz, sz, 711, freqs=(4, 8, 16, 32, 64))
    nc2 = _fbm_2d(sz, sz, 712, freqs=(10, 20, 40, 80))
    grime = np.clip((nc1 - 0.62) * 2.1, 0.0, 1.0) ** 1.9
    streak = np.sin((yy * 16.0 + nc1 * 2.4) * 2.0 * math.pi) * 0.5 + 0.5
    cp_r = (0.72 + nc2 * 0.16 - streak * 0.06) * (1.0 - grime * 0.45) + 0.18 * grime * 0.45
    cp_g = (0.42 + nc2 * 0.12 - streak * 0.04) * (1.0 - grime * 0.45) + 0.34 * grime * 0.45
    cp_b = (0.22 + nc2 * 0.07) * (1.0 - grime * 0.45) + 0.29 * grime * 0.45
    cp_rgb = np.clip(np.stack([cp_r, cp_g, cp_b], axis=-1) * 255.0, 0, 255).astype(np.uint8)
    cp_nrm = _height_to_normal(nc2 * 0.65 + streak * 0.25 - seam * 0.38, strength=3.0)
    cp_met = np.zeros((sz, sz, 4), dtype=np.uint8)
    cm_val = np.clip((0.90 * (1.0 - grime * 0.55)) * 255.0, 0, 255).astype(np.uint8)
    cp_met[:, :, 0] = cm_val; cp_met[:, :, 1] = cm_val; cp_met[:, :, 2] = cm_val
    cp_met[:, :, 3] = np.clip((0.70 * (1.0 - grime * 0.50) + nc2 * 0.12) * 255.0, 0, 255).astype(np.uint8)
    paths["copper_albedo"] = _save_tex(cp_rgb, os.path.join(OUT_TEXTURES, "f7_custom_copper_girder_albedo.png"), tex_tpl, "albedo")
    paths["copper_normal"] = _save_tex(cp_nrm, os.path.join(OUT_TEXTURES, "f7_custom_copper_girder_normal.png"), tex_tpl, "normal")
    paths["copper_metallic"] = _save_tex(cp_met, os.path.join(OUT_TEXTURES, "f7_custom_copper_girder_metallic.png"), tex_tpl, "metallic", mode="RGBA")

    # 3. Chipped industrial amber/black caution hazard chevrons
    nh1 = _fbm_2d(sz, sz, 721, freqs=(6, 12, 24, 48, 96))
    nh2 = _fbm_2d(sz, sz, 722, freqs=(16, 32, 64))
    stripe_wave = ((xx + yy) * 7.0) % 1.0
    is_yellow = (stripe_wave < 0.52).astype(np.float32)
    chip = np.clip((nh1 - 0.68) * 3.8 + (nh2 - 0.72) * 2.5, 0.0, 1.0)
    # Trim border rails
    rail = ((yy < 0.07) | (yy > 0.93)).astype(np.float32)
    hz_r = (0.94 * is_yellow + 0.07 * (1.0 - is_yellow)) * (1.0 - chip * 0.68) + 0.24 * chip * 0.68
    hz_g = (0.64 * is_yellow + 0.08 * (1.0 - is_yellow)) * (1.0 - chip * 0.68) + 0.25 * chip * 0.68
    hz_b = (0.06 * is_yellow + 0.09 * (1.0 - is_yellow)) * (1.0 - chip * 0.68) + 0.28 * chip * 0.68
    hz_r = hz_r * (1.0 - rail) + 0.16 * rail
    hz_g = hz_g * (1.0 - rail) + 0.18 * rail
    hz_b = hz_b * (1.0 - rail) + 0.21 * rail
    hz_rgb = np.clip(np.stack([hz_r, hz_g, hz_b], axis=-1) * 255.0, 0, 255).astype(np.uint8)
    hz_nrm = _height_to_normal((1.0 - chip) * 0.45 + rail * 0.55 + nh2 * 0.18, strength=2.6)
    hz_met = np.zeros((sz, sz, 4), dtype=np.uint8)
    hm_val = np.clip((0.18 + chip * 0.68 + rail * 0.62) * 255.0, 0, 255).astype(np.uint8)
    hz_met[:, :, 0] = hm_val; hz_met[:, :, 1] = hm_val; hz_met[:, :, 2] = hm_val
    hz_met[:, :, 3] = np.clip((0.46 + (1.0 - chip) * 0.12 - nh1 * 0.15) * 255.0, 0, 255).astype(np.uint8)
    paths["hazard_albedo"] = _save_tex(hz_rgb, os.path.join(OUT_TEXTURES, "f7_custom_hazard_stripe_albedo.png"), tex_tpl, "albedo")
    paths["hazard_normal"] = _save_tex(hz_nrm, os.path.join(OUT_TEXTURES, "f7_custom_hazard_stripe_normal.png"), tex_tpl, "normal")
    paths["hazard_metallic"] = _save_tex(hz_met, os.path.join(OUT_TEXTURES, "f7_custom_hazard_stripe_metallic.png"), tex_tpl, "metallic", mode="RGBA")

    # 4. Braided industrial salvage cable (helical twisted wire strands)
    ncb = _fbm_2d(sz, sz, 731, freqs=(8, 16, 32))
    strand_a = np.sin((xx * 14.0 + yy * 26.0) * 2.0 * math.pi) * 0.5 + 0.5
    strand_b = np.sin((xx * 14.0 - yy * 26.0) * 2.0 * math.pi) * 0.5 + 0.5
    weave = np.maximum(strand_a ** 1.35, strand_b ** 1.35)
    cb_r = 0.11 + weave * 0.18 + ncb * 0.05
    cb_g = 0.12 + weave * 0.19 + ncb * 0.05
    cb_b = 0.15 + weave * 0.21 + ncb * 0.06
    cb_rgb = np.clip(np.stack([cb_r, cb_g, cb_b], axis=-1) * 255.0, 0, 255).astype(np.uint8)
    cb_nrm = _height_to_normal(weave, strength=4.8)
    cb_met = np.zeros((sz, sz, 4), dtype=np.uint8)
    cb_m = np.clip((0.55 + weave * 0.35) * 255.0, 0, 255).astype(np.uint8)
    cb_met[:, :, 0] = cb_m; cb_met[:, :, 1] = cb_m; cb_met[:, :, 2] = cb_m
    cb_met[:, :, 3] = np.clip((0.40 + weave * 0.26) * 255.0, 0, 255).astype(np.uint8)
    paths["cable_albedo"] = _save_tex(cb_rgb, os.path.join(OUT_TEXTURES, "f7_custom_cable_braid_albedo.png"), tex_tpl, "albedo")
    paths["cable_normal"] = _save_tex(cb_nrm, os.path.join(OUT_TEXTURES, "f7_custom_cable_braid_normal.png"), tex_tpl, "normal")
    paths["cable_metallic"] = _save_tex(cb_met, os.path.join(OUT_TEXTURES, "f7_custom_cable_braid_metallic.png"), tex_tpl, "metallic", mode="RGBA")

    # 5. Electric-cyan dimensional rift energy fracture (sapphire -> electric cyan -> white-hot arcs)
    nr1 = _fbm_2d(sz, sz, 741, freqs=(4, 8, 16, 32, 64))
    nr2 = _fbm_2d(sz, sz, 742, freqs=(8, 16, 32, 64))
    arc = np.clip(1.0 - np.abs(nr1 - 0.50) * 14.0, 0.0, 1.0) ** 1.6
    core = np.clip(arc * 0.85 + nr2 * 0.35, 0.0, 1.0)
    rr = 0.06 + core * 0.44 + (arc ** 3.0) * 0.48
    rg = 0.58 + core * 0.34 + (arc ** 2.2) * 0.08
    rb = 0.88 + core * 0.12
    rift_rgb = np.clip(np.stack([rr, rg, rb], axis=-1) * 255.0, 0, 255).astype(np.uint8)
    paths["rift_albedo"] = _save_tex(rift_rgb, os.path.join(OUT_TEXTURES, "f7_custom_rift_cyan_albedo.png"), tex_tpl, "albedo")
    paths["rift_emissive"] = _save_tex(rift_rgb, os.path.join(OUT_TEXTURES, "f7_custom_rift_cyan_emissive.png"), tex_tpl, "emissive")

    # 6. Warm flickering amber hazard strip glow
    na1 = _fbm_2d(sz, sz, 751, freqs=(4, 8, 16, 32))
    seg = (np.sin(xx * 24.0 * 2.0 * math.pi) > -0.35).astype(np.float32)
    pulse = 0.65 + na1 * 0.35
    ar = np.clip(0.95 * pulse * (0.45 + 0.55 * seg), 0.0, 1.0)
    ag = np.clip(0.56 * pulse * (0.45 + 0.55 * seg), 0.0, 1.0)
    ab = np.clip(0.08 * pulse * (0.45 + 0.55 * seg), 0.0, 1.0)
    amb_rgb = np.clip(np.stack([ar, ag, ab], axis=-1) * 255.0, 0, 255).astype(np.uint8)
    paths["amber_albedo"] = _save_tex(amb_rgb, os.path.join(OUT_TEXTURES, "f7_custom_amber_beacon_albedo.png"), tex_tpl, "albedo")
    paths["amber_emissive"] = _save_tex(amb_rgb, os.path.join(OUT_TEXTURES, "f7_custom_amber_beacon_emissive.png"), tex_tpl, "emissive")

    print(f"GENERATED {len(paths)} procedural 1K PBR textures in {OUT_TEXTURES}", flush=True)
    return paths


def _make_pbr_mat(name, albedo_p, normal_p=None, emissive_p=None, metallic=0.0, roughness=0.65, emission_strength=0.0):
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
        nm.inputs["Strength"].default_value = 1.15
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
        "steel":  _make_pbr_mat("Mat_F7HullSteel",    tex_paths["steel_albedo"],  tex_paths["steel_normal"],  metallic=0.82, roughness=0.44 if pass_num == 1 else 0.38),
        "copper": _make_pbr_mat("Mat_F7CopperGirder", tex_paths["copper_albedo"], tex_paths["copper_normal"], metallic=0.88, roughness=0.34 if pass_num == 1 else 0.28),
        "hazard": _make_pbr_mat("Mat_F7HazardStripe", tex_paths["hazard_albedo"], tex_paths["hazard_normal"], metallic=0.22, roughness=0.52 if pass_num == 1 else 0.44),
        "cable":  _make_pbr_mat("Mat_F7CableBraid",   tex_paths["cable_albedo"],  tex_paths["cable_normal"],  metallic=0.68, roughness=0.48),
        "rift":   _make_pbr_mat("Mat_F7RiftCyan",     tex_paths["rift_albedo"],   None,                       tex_paths["rift_emissive"],  metallic=0.05, roughness=0.14, emission_strength=3.6 if pass_num == 1 else 3.2),
        "amber":  _make_pbr_mat("Mat_F7AmberBeacon",  tex_paths["amber_albedo"],  None,                       tex_paths["amber_emissive"], metallic=0.05, roughness=0.18, emission_strength=2.8 if pass_num == 1 else 2.5),
    }


# ==============================================================================
# Shared Mesh Helpers
# ==============================================================================

def _bm_to_obj(bm, name, mat, smooth=False, box_uv_scale=0.35):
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
    for p in me.polygons:
        p.use_smooth = smooth
    if not me.uv_layers:
        me.uv_layers.new(name="UVMap")
    else:
        me.uv_layers[0].name = "UVMap"
    obj = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(obj)
    obj.data.materials.append(mat)
    return obj


def _add_loft(bm, rings, cap_start=True, cap_end=True, uv_v_scale=1.0):
    uv_layer = bm.loops.layers.uv.verify()
    n_seg = len(rings[0])
    v_rings = [[bm.verts.new(p) for p in ring] for ring in rings]
    n_r = len(v_rings)
    for i in range(n_r - 1):
        r0, r1 = v_rings[i], v_rings[i + 1]
        v0 = (i / float(max(1, n_r - 1))) * uv_v_scale
        v1 = ((i + 1) / float(max(1, n_r - 1))) * uv_v_scale
        for j in range(n_seg):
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


def _add_tube(bm, points, radii, segs=8, twist=0.0, uv_v_scale=3.0, cap_ends=True):
    from mathutils import Vector
    n = len(points)
    if n < 2:
        return
    rings = []
    prev_n = None
    for i, p in enumerate(points):
        if i == 0:
            t = (points[1] - points[0]).normalized()
        elif i == n - 1:
            t = (points[-1] - points[-2]).normalized()
        else:
            t = (points[i + 1] - points[i - 1]).normalized()
        if t.length < 1e-6:
            t = Vector((0, 0, 1))
        if prev_n is None:
            ref = Vector((0, 0, 1)) if abs(t.z) < 0.92 else Vector((1, 0, 0))
            n_vec = t.cross(ref).normalized()
        else:
            n_vec = (prev_n - t * prev_n.dot(t))
            if n_vec.length < 1e-5:
                ref = Vector((0, 0, 1)) if abs(t.z) < 0.92 else Vector((1, 0, 0))
                n_vec = t.cross(ref).normalized()
            else:
                n_vec.normalize()
        prev_n = n_vec
        b_vec = t.cross(n_vec).normalized()
        r_base = radii[i]
        u = i / float(max(1, n - 1))
        ring = []
        for s in range(segs):
            a = s * 2.0 * math.pi / segs + twist * u
            ring.append(p + n_vec * (math.cos(a) * r_base) + b_vec * (math.sin(a) * r_base))
        rings.append(ring)
    _add_loft(bm, rings, cap_start=cap_ends, cap_end=cap_ends, uv_v_scale=uv_v_scale)


def _add_box(bm, center, size, rot_euler=(0, 0, 0), bevel_amt=0.0):
    import bmesh
    from mathutils import Euler, Matrix, Vector
    c = Vector(center)
    xform = Matrix.Translation(c) @ Euler(rot_euler, "XYZ").to_matrix().to_4x4() @ Matrix.Diagonal((size[0], size[1], size[2], 1.0))
    ret = bmesh.ops.create_cube(bm, size=1.0, matrix=xform)
    verts = ret["verts"]
    if bevel_amt > 0.0:
        edges = list({e for v in verts for e in v.link_edges})
        bmesh.ops.bevel(bm, geom=edges, offset=bevel_amt, segments=1, affect="EDGES", clamp_overlap=True)
    return verts


def _add_cyl(bm, center, r_bottom, r_top, height, segs=12, rot_euler=(0, 0, 0)):
    import bmesh
    from mathutils import Euler, Matrix, Vector
    xform = Matrix.Translation(Vector(center)) @ Euler(rot_euler, "XYZ").to_matrix().to_4x4()
    bmesh.ops.create_cone(
        bm,
        cap_ends=True,
        cap_tris=False,
        segments=segs,
        radius1=r_bottom,
        radius2=r_top,
        depth=height,
        matrix=xform,
    )


def _add_torus(bm, center, major_r, minor_r, maj_segs=28, min_segs=10, rot_euler=(0, 0, 0)):
    from mathutils import Euler, Matrix, Vector
    xform = Matrix.Translation(Vector(center)) @ Euler(rot_euler, "XYZ").to_matrix().to_4x4()
    rings = []
    for i in range(maj_segs):
        theta = i * 2.0 * math.pi / maj_segs
        ct, st = math.cos(theta), math.sin(theta)
        ring = []
        for j in range(min_segs):
            phi = j * 2.0 * math.pi / min_segs
            cp, sp = math.cos(phi), math.sin(phi)
            rx = (major_r + minor_r * cp) * ct
            ry = (major_r + minor_r * cp) * st
            rz = minor_r * sp
            ring.append(xform @ Vector((rx, ry, rz)))
        rings.append(ring)
    # Closed loop
    uv_layer = bm.loops.layers.uv.verify()
    v_rings = [[bm.verts.new(p) for p in ring] for ring in rings]
    for i in range(maj_segs):
        r0 = v_rings[i]
        r1 = v_rings[(i + 1) % maj_segs]
        u0 = i / float(maj_segs) * 4.0
        u1 = (i + 1) / float(maj_segs) * 4.0
        for j in range(min_segs):
            jn = (j + 1) % min_segs
            v0 = j / float(min_segs)
            v1 = (j + 1) / float(min_segs)
            try:
                f = bm.faces.new([r0[j], r1[j], r1[jn], r0[jn]])
                f.loops[0][uv_layer].uv = (u0, v0)
                f.loops[1][uv_layer].uv = (u1, v0)
                f.loops[2][uv_layer].uv = (u1, v1)
                f.loops[3][uv_layer].uv = (u0, v1)
            except ValueError:
                pass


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
    write_fbx_meta(fbx_out, fbx_tpl, f"Models/EnvironmentKit/Phase7/{cid}.fbx")
    sz = os.path.getsize(fbx_out)
    polys = len(obj.data.polygons)
    verts = len(obj.data.vertices)
    print(f"  CUSTOM EXPORT {cid}.fbx: {sz/1e6:.2f} MB | {polys:,} polys | {verts:,} verts | dims=({dx*sc:.2f}, {dy*sc:.2f}, {dz*sc:.2f})m", flush=True)
    if sz >= max_bytes:
        raise RuntimeError(f"Custom FBX {cid} exceeded cap: {sz} bytes")
    return obj, sz, polys, verts


# ==============================================================================
# Custom Asset 1: f7_custom_tugboat_dock_pylon (~10.0 m tall)
# ==============================================================================

def build_tugboat_dock_pylon(mats, pass_num=1):
    import bmesh
    from mathutils import Vector

    bm_steel = bmesh.new()
    bm_copper = bmesh.new()
    bm_hazard = bmesh.new()
    bm_cable = bmesh.new()
    bm_rift = bmesh.new()
    bm_amber = bmesh.new()

    bev = 0.03 if pass_num == 1 else 0.045

    # 1. Heavy octagonal riveted ballast base pedestal
    _add_cyl(bm_steel, (0, 0, 0.32), 2.45, 2.25, 0.64, segs=8)
    _add_cyl(bm_steel, (0, 0, 0.85), 1.95, 1.55, 0.56, segs=8)
    _add_cyl(bm_steel, (0, 0, 1.24), 1.48, 1.38, 0.28, segs=12)

    # 4 heavy buttress anchor legs + tie-down mooring cleats
    for i in range(4):
        ang = i * (math.pi * 0.5) + math.pi * 0.25
        ca, sa = math.cos(ang), math.sin(ang)
        # Main sloped foot leg
        _add_box(bm_steel, (ca * 1.58, sa * 1.58, 1.15), (0.62, 1.45, 2.15), rot_euler=(-0.38, 0, ang + math.pi * 0.5), bevel_amt=bev)
        # Foot pad flange
        _add_box(bm_steel, (ca * 2.18, sa * 2.18, 0.18), (0.98, 0.78, 0.36), rot_euler=(0, 0, ang), bevel_amt=bev)
        # Heavy bolt heads on foot pad (Pass 2 adds twin bolt clusters)
        bolt_offsets = [(-0.28, -0.22), (0.28, -0.22), (-0.28, 0.22), (0.28, 0.22)] if pass_num >= 2 else [(0.0, 0.0)]
        for bx, by in bolt_offsets:
            rx = ca * (2.18 + bx) - sa * by
            ry = sa * (2.18 + bx) + ca * by
            _add_cyl(bm_copper, (rx, ry, 0.40), 0.075, 0.075, 0.10, segs=6)
        # Caution bumper plate around ballast leg base
        _add_box(bm_hazard, (ca * 2.02, sa * 2.02, 0.76), (0.22, 1.24, 0.54), rot_euler=(0, 0, ang), bevel_amt=0.025)
        # Mooring cleat bollard
        _add_cyl(bm_copper, (ca * 2.10, sa * 2.10, 0.78), 0.14, 0.11, 0.62, segs=10)
        _add_cyl(bm_copper, (ca * 2.10, sa * 2.10, 1.08), 0.22, 0.22, 0.12, segs=10)

    # 2. Central tapered industrial truss spine (core + 4 corner ribs + horizontal bays)
    _add_cyl(bm_steel, (0, 0, 4.70), 0.88, 0.54, 6.80, segs=8)
    bays = [1.55, 2.75, 3.95, 5.15, 6.35, 7.55]
    for i in range(4):
        ang = i * (math.pi * 0.5)
        ca, sa = math.cos(ang), math.sin(ang)
        # Vertical tapered rib
        pts = [Vector((ca * (1.28 - k * 0.095), sa * (1.28 - k * 0.095), z)) for k, z in enumerate([1.2, 2.6, 4.0, 5.4, 6.8, 8.1])]
        rads = [0.16, 0.15, 0.135, 0.12, 0.11, 0.10]
        _add_tube(bm_steel, pts, rads, segs=8, uv_v_scale=4.0)
        # Pass 2: copper conduit pipe running alongside alternate ribs
        if pass_num >= 2 and i % 2 == 0:
            cpts = [p + Vector((-sa * 0.20, ca * 0.20, 0.0)) for p in pts[:-1]]
            _add_tube(bm_copper, cpts, [0.055] * len(cpts), segs=8, uv_v_scale=5.0)

        # Diagonal cross bracing struts between bays
        n_ang = ((i + 1) % 4) * (math.pi * 0.5)
        nca, nsa = math.cos(n_ang), math.sin(n_ang)
        for bi in range(len(bays) - 1):
            z0, z1 = bays[bi], bays[bi + 1]
            r0 = 1.24 - bi * 0.10
            r1 = 1.24 - (bi + 1) * 0.10
            p0 = Vector((ca * r0, sa * r0, z0))
            p1 = Vector((nca * r1, nsa * r1, z1))
            _add_tube(bm_copper if bi % 2 == 1 else bm_steel, [p0, p1], [0.055, 0.055], segs=6, uv_v_scale=2.0)
            if pass_num >= 2:
                p2 = Vector((nca * r0, nsa * r0, z0))
                p3 = Vector((ca * r1, sa * r1, z1))
                _add_tube(bm_steel, [p2, p3], [0.045, 0.045], segs=6, uv_v_scale=2.0)

    # Bay collar frames + hazard bumpers
    for bi, z in enumerate(bays):
        rad = 1.28 - bi * 0.10
        _add_cyl(bm_steel, (0, 0, z), rad + 0.08, rad + 0.08, 0.22, segs=8)
        if bi in (1, 3):
            # Wrapped octagonal caution-striped bumper plates
            for s in range(4):
                sa_ang = s * math.pi * 0.5 + math.pi * 0.25
                _add_box(bm_hazard, (math.cos(sa_ang) * (rad + 0.18), math.sin(sa_ang) * (rad + 0.18), z + 0.04),
                         (0.24, rad * 1.12, 0.50), rot_euler=(0, 0, sa_ang), bevel_amt=0.025)
                if pass_num >= 2:
                    # Amber hazard edge strip above & below bumper
                    _add_box(bm_amber, (math.cos(sa_ang) * (rad + 0.28), math.sin(sa_ang) * (rad + 0.28), z + 0.24),
                             (0.06, rad * 0.90, 0.065), rot_euler=(0, 0, sa_ang))

    # 3. Magnetic Grapple Mooring Rings (3 tiered heavy beveled coil rings)
    grapple_rings = [(3.35, 1.82, 0.19), (5.75, 1.62, 0.17), (7.05, 1.38, 0.145)]
    for rz, maj_r, min_r in grapple_rings:
        _add_torus(bm_steel, (0, 0, rz), maj_r, min_r, maj_segs=28, min_segs=10)
        _add_torus(bm_rift, (0, 0, rz), maj_r + min_r * 0.52, min_r * 0.26, maj_segs=28, min_segs=8)
        # 4 radial coil clamp housings + steel support arms connecting spine to grapple ring
        for i in range(4):
            ang = i * math.pi * 0.5
            ca, sa = math.cos(ang), math.sin(ang)
            arm_len = maj_r - 0.55
            _add_box(bm_steel, (ca * (0.55 + arm_len * 0.5), sa * (0.55 + arm_len * 0.5), rz),
                     (arm_len, 0.28, 0.26), rot_euler=(0, 0, ang), bevel_amt=0.02)
            _add_box(bm_copper, (ca * maj_r, sa * maj_r, rz), (0.48, 0.44, 0.46), rot_euler=(0, 0, ang), bevel_amt=0.03)
            # Magnetic grapple claw prongs pointing slightly outward
            if pass_num >= 2:
                for side in (-1, 1):
                    px = ca * (maj_r + 0.28) - sa * side * 0.16
                    py = sa * (maj_r + 0.28) + ca * side * 0.16
                    _add_box(bm_steel, (px, py, rz), (0.28, 0.08, 0.22), rot_euler=(0, 0.18, ang + side * 0.15), bevel_amt=0.015)

    # 4. Side winch pods & overhanging dock service platform (Pass 2 enriches silhouette!)
    for side in (-1, 1):
        wx = side * 1.48
        _add_box(bm_steel, (wx, 0.0, 4.55), (0.85, 0.72, 0.68), bevel_amt=bev)
        _add_cyl(bm_copper, (wx + side * 0.18, 0.0, 4.55), 0.30, 0.30, 0.88, segs=12, rot_euler=(math.pi * 0.5, 0, 0))
        _add_box(bm_hazard, (wx + side * 0.40, 0.0, 4.55), (0.12, 0.58, 0.42), bevel_amt=0.02)
        if pass_num >= 2:
            # Dock spotlight housing aimed outward/downward
            _add_box(bm_steel, (wx + side * 0.15, 0.44, 5.05), (0.34, 0.28, 0.26), rot_euler=(-0.38, 0, 0), bevel_amt=0.02)
            _add_cyl(bm_amber, (wx + side * 0.15, 0.58, 4.98), 0.10, 0.10, 0.06, segs=10, rot_euler=(1.18, 0, 0))

    # 5. Upper mooring beacon head & large glowing cyan docking lens
    _add_cyl(bm_steel, (0, 0, 7.88), 0.96, 1.18, 0.44, segs=8)
    _add_cyl(bm_hazard, (0, 0, 8.16), 1.14, 1.14, 0.20, segs=8)
    # Protective louver cage bars
    for i in range(6):
        ang = i * (2.0 * math.pi / 6.0)
        ca, sa = math.cos(ang), math.sin(ang)
        _add_box(bm_copper, (ca * 0.86, sa * 0.86, 8.85), (0.10, 0.12, 1.32), rot_euler=(0, 0, ang), bevel_amt=0.015)
    # Core faceted cyan docking beacon lens
    _add_cyl(bm_rift, (0, 0, 8.82), 0.62, 0.56, 1.04, segs=12)
    _add_torus(bm_steel, (0, 0, 8.48), 0.72, 0.08, maj_segs=18, min_segs=8)
    _add_torus(bm_steel, (0, 0, 9.16), 0.68, 0.08, maj_segs=18, min_segs=8)
    # Beacon cap dome & lightning/comms spire
    _add_cyl(bm_steel, (0, 0, 9.48), 1.02, 0.48, 0.34, segs=8)
    _add_cyl(bm_copper, (0, 0, 9.72), 0.32, 0.12, 0.30, segs=8)
    _add_cyl(bm_steel, (0, 0, 10.18), 0.055, 0.025, 0.72, segs=8)
    _add_cyl(bm_amber, (0, 0, 10.56), 0.09, 0.06, 0.14, segs=8)
    # Side tilted comms antennae
    if pass_num >= 2:
        for side in (-1, 1):
            pts = [Vector((side * 0.82, -0.22, 8.15)), Vector((side * 1.18, -0.34, 9.25)), Vector((side * 1.38, -0.40, 10.15))]
            _add_tube(bm_copper, pts, [0.05, 0.032, 0.016], segs=6)

    # 6. Braided heavy catenary mooring cables (ballast cleats -> grapple rings -> winches)
    for i in range(4):
        ang = i * math.pi * 0.5 + math.pi * 0.25
        ca, sa = math.cos(ang), math.sin(ang)
        n_ang = ((i + 1) % 4) * math.pi * 0.5 + math.pi * 0.25
        nca, nsa = math.cos(n_ang), math.sin(n_ang)
        # Base cleat up to lower grapple ring
        p_start = Vector((ca * 2.08, sa * 2.08, 0.96))
        p_end = Vector((math.cos(ang + 0.18) * 1.80, math.sin(ang + 0.18) * 1.80, 3.28))
        pts = []
        for k in range(10):
            u = k / 9.0
            p = p_start.lerp(p_end, u)
            sag = math.sin(u * math.pi) * 0.34
            p.x += ca * sag * 0.45
            p.y += sa * sag * 0.45
            p.z -= sag * 0.55
            pts.append(p)
        _add_tube(bm_cable, pts, [0.072] * len(pts), segs=8, twist=3.8, uv_v_scale=5.0)
        # Pass 2: cross-loop braided festoon cable between adjacent lower grapple mounts
        if pass_num >= 2:
            q0 = Vector((ca * 1.82, sa * 1.82, 3.26))
            q1 = Vector((nca * 1.62, nsa * 1.62, 5.66))
            qpts = []
            for k in range(11):
                u = k / 10.0
                q = q0.lerp(q1, u)
                sag = math.sin(u * math.pi) * 0.58
                q.z -= sag
                q.x *= 1.0 + sag * 0.14
                q.y *= 1.0 + sag * 0.14
                qpts.append(q)
            _add_tube(bm_cable, qpts, [0.058] * len(qpts), segs=8, twist=4.2, uv_v_scale=5.0)

    return [
        _bm_to_obj(bm_steel,  "Pylon_Steel",  mats["steel"],  smooth=False, box_uv_scale=0.38),
        _bm_to_obj(bm_copper, "Pylon_Copper", mats["copper"], smooth=False, box_uv_scale=0.52),
        _bm_to_obj(bm_hazard, "Pylon_Hazard", mats["hazard"], smooth=False, box_uv_scale=0.72),
        _bm_to_obj(bm_cable,  "Pylon_Cable",  mats["cable"],  smooth=True,  box_uv_scale=None),
        _bm_to_obj(bm_rift,   "Pylon_Rift",   mats["rift"],   smooth=True,  box_uv_scale=0.45),
        _bm_to_obj(bm_amber,  "Pylon_Amber",  mats["amber"],  smooth=False, box_uv_scale=0.55),
    ]


# ==============================================================================
# Custom Asset 2: f7_custom_split_dreadnought_rib (~14.0 m tall arch)
# ==============================================================================

def build_split_dreadnought_rib(mats, pass_num=1):
    import bmesh
    from mathutils import Vector

    bm_steel = bmesh.new()
    bm_copper = bmesh.new()
    bm_hazard = bmesh.new()
    bm_cable = bmesh.new()
    bm_rift = bmesh.new()
    bm_amber = bmesh.new()

    bev = 0.04 if pass_num == 1 else 0.055

    # Massive torn-open dreadnought hull ribcage arch spanning X in [-9.2, 9.2], height ~14 m
    half_span = 8.4
    arch_h = 12.8
    rib_ys = [-3.6, -1.8, 0.0, 1.8, 3.6] if pass_num == 1 else [-4.2, -2.55, -0.85, 0.85, 2.55, 4.2]

    # 1. Heavy splayed base keel foundations on both sides (grounded at Z=0)
    for side in (-1, 1):
        bx = side * 7.8
        _add_box(bm_steel, (bx, 0.0, 0.72), (3.8, 10.2, 1.44), rot_euler=(0, side * 0.08, 0), bevel_amt=bev)
        _add_box(bm_steel, (bx - side * 1.15, 0.0, 1.52), (2.4, 9.6, 0.44), rot_euler=(0, -side * 0.22, 0), bevel_amt=bev)
        # Broken hazard ledge running along the inner deck walkway lip
        _add_box(bm_hazard, (bx - side * 1.88, 0.0, 1.72), (0.38, 8.8, 0.42), rot_euler=(0, 0, 0), bevel_amt=0.025)
        _add_box(bm_amber, (bx - side * 2.08, 0.0, 1.82), (0.08, 8.4, 0.09), rot_euler=(0, 0, 0))
        # Exposed copper keel ballast pipes bolted along the inner flanks
        for pz in (0.95, 1.38):
            _add_tube(bm_copper, [Vector((bx - side * 1.68, -4.7, pz)), Vector((bx - side * 1.68, 4.7, pz))], [0.16, 0.16], segs=8, uv_v_scale=4.0)

    # 2. Split curving ribcage arches (torn open unevenly at the crown!)
    for ridx, ry in enumerate(rib_ys):
        tear_seed = math.sin(ridx * 1.9 + 0.4)
        for side in (-1, 1):
            # Each rib reaches high over the breach, stopping jaggedly near the center split
            gap_angle = 0.08 + 0.16 * abs(math.sin(ridx * 1.4 + side * 0.7))
            n_seg = 12
            prev_pt = None
            for s in range(n_seg):
                t = s / float(n_seg - 1)
                # angle from 0 (base) up to (pi/2 - gap_angle) (ripped crown)
                theta = t * (math.pi * 0.5 - gap_angle)
                # Slight organic/cathedral gothic dreadnought hull curvature
                rx = side * (half_span * (math.cos(theta) ** 0.84) + tear_seed * 0.24 * t)
                rz = 0.85 + arch_h * (math.sin(theta) ** 0.90) + tear_seed * 0.45 * t
                # Slight twist/bend on outer ribs so it feels ripped apart violently
                bend_y = ry + side * t * 0.35 * math.sin(ridx * 1.3)
                pt = Vector((rx, bend_y, rz))
                if prev_pt is not None:
                    mid = (prev_pt + pt) * 0.5
                    vec = pt - prev_pt
                    seg_len = vec.length
                    yaw = math.atan2(vec.y, vec.x)
                    horiz = math.sqrt(vec.x * vec.x + vec.y * vec.y)
                    pitch = -math.atan2(vec.z, max(1e-4, horiz))
                    w_scale = 1.0 - t * 0.32
                    # Main heavy I-beam structural web
                    _add_box(bm_steel, mid, (seg_len * 1.08, 0.58 * w_scale, 0.96 * w_scale),
                             rot_euler=(0, pitch, yaw), bevel_amt=0.025)
                    # Inner copper flange girder strip (contrasting warm industrial tone)
                    fl_off = Vector((-side * math.sin(theta) * 0.46, 0, -math.cos(theta) * 0.46)) * w_scale
                    _add_box(bm_copper, mid + fl_off, (seg_len * 1.06, 0.78 * w_scale, 0.20 * w_scale),
                             rot_euler=(0, pitch, yaw), bevel_amt=0.02)
                    # Outer hull armor plating peeling away intermittently with varied tilt/damage
                    if (ridx + s) % 3 != 1 and not (ridx % 2 == 1 and s in (4, 8)):
                        out_off = Vector((side * math.sin(theta) * 0.58, 0, math.cos(theta) * 0.58)) * w_scale
                        peel = (0.18 + 0.14 * math.sin(ridx * 2.7 + s * 1.3)) * side if s > 6 else (0.06 * math.sin(ridx * 1.9 + s * 2.1)) * side
                        twist_r = math.sin(ridx * 3.1 + s * 1.7) * (0.08 if pass_num == 1 else 0.16)
                        plate_w = 1.62 if pass_num >= 2 else 1.88
                        _add_box(bm_steel, mid + out_off, (seg_len * 1.18, plate_w, 0.22),
                                 rot_euler=(twist_r, pitch + peel, yaw), bevel_amt=0.025)
                        if pass_num >= 2 and s % 2 == 0:
                            # Recessed diagonal stiffening rib across armor plate to break up flat specular glare
                            _add_box(bm_copper, mid + out_off * 1.18, (seg_len * 0.28, plate_w * 0.92, 0.12),
                                     rot_euler=(twist_r, pitch + peel, yaw), bevel_amt=0.015)
                prev_pt = pt

            # Hazard warning collar plate mid-way up inner rib flanks
            hz_theta = 0.42
            hx = side * (half_span * (math.cos(hz_theta) ** 0.84)) - side * 0.52
            hz = 0.85 + arch_h * (math.sin(hz_theta) ** 0.90)
            _add_box(bm_hazard, (hx, ry, hz), (0.28, 0.82, 1.35), rot_euler=(0, side * 0.38, 0), bevel_amt=0.02)
            if pass_num >= 2 and ridx % 2 == 0:
                _add_box(bm_amber, (hx - side * 0.16, ry, hz + 0.45), (0.07, 0.76, 0.12), rot_euler=(0, side * 0.38, 0))

    # 3. Exposed longitudinal copper & steel deck girders spanning between ribs (some snapped!)
    girder_angles = [0.26, 0.56, 0.88, 1.18]
    for gi, theta in enumerate(girder_angles):
        for side in (-1, 1):
            gx = side * half_span * (math.cos(theta) ** 0.84)
            gz = 0.85 + arch_h * (math.sin(theta) ** 0.90)
            # Continuous back girder + snapped protruding front girder
            if gi % 2 == 0:
                _add_box(bm_copper, (gx - side * 0.18, 0.0, gz), (0.46, 9.2, 0.42), bevel_amt=0.025)
                _add_box(bm_steel, (gx + side * 0.24, -0.35, gz - 0.18), (0.30, 8.6, 0.26), bevel_amt=0.02)
            else:
                # Snapped deck girder pair with gap in middle
                _add_box(bm_steel, (gx, -2.85, gz), (0.58, 3.6, 0.36), rot_euler=(0.08 * side, 0.06, 0), bevel_amt=0.02)
                _add_box(bm_copper, (gx - side * 0.15, 2.75, gz + 0.14), (0.44, 3.8, 0.38), rot_euler=(-0.12 * side, -0.05, 0), bevel_amt=0.02)
            # Pass 2: severed cross deck catwalk shard dangling near the breach
            if pass_num >= 2 and gi == 2:
                _add_box(bm_hazard, (gx - side * 0.85, 0.2, gz - 0.35), (1.35, 1.85, 0.18), rot_euler=(0.14, side * 0.36, 0.18), bevel_amt=0.02)

    # 4. Torn jagged hull plating shards peeling outward at the ripped breach crown
    for si in range(8 if pass_num == 1 else 14):
        side = -1 if si % 2 == 0 else 1
        sy = -3.8 + (si / float(7 if pass_num == 1 else 13)) * 7.6
        sz = arch_h - 0.9 + math.sin(si * 2.1) * 1.35
        sx = side * (1.2 + abs(math.cos(si * 1.5)) * 1.6)
        _add_box(bm_steel, (sx, sy, sz), (2.15, 1.25, 0.18),
                 rot_euler=(math.sin(si * 1.7) * 0.35, side * (0.45 + 0.25 * math.sin(si)), math.cos(si) * 0.42), bevel_amt=0.02)

    # 5. Glowing Electric-Cyan Rift Fractures tearing down the center split!
    # Main central jagged lightning/crystal rift spine
    rift_pts = []
    for k in range(11):
        u = k / 10.0
        ry = -4.2 + u * 8.4
        rx = math.sin(k * 2.3) * 0.65
        rz = arch_h + 0.45 + math.cos(k * 1.7) * 0.52
        rift_pts.append(Vector((rx, ry, rz)))
    _add_tube(bm_rift, rift_pts, [0.22 + 0.14 * math.sin(i * 1.5) for i in range(len(rift_pts))], segs=6, uv_v_scale=4.0)

    # Branching jagged crystalline rift shards radiating out from the split crown & flanking ribs
    n_shards = 12 if pass_num == 1 else 26
    for i in range(n_shards):
        side = -1 if i % 2 == 0 else 1
        by = -4.1 + (i / float(max(1, n_shards - 1))) * 8.2
        start = Vector((math.sin(i * 2.1) * 0.55, by, arch_h + 0.15 + math.cos(i * 1.9) * 0.48))
        ang = (0.35 + (i % 5) * 0.26)
        dir_v = Vector((side * math.sin(ang) * 0.95, math.sin(i * 1.3) * 0.35, -math.cos(ang) * 0.72 + (0.65 if i % 3 == 0 else 0.0))).normalized()
        ln = 1.6 + (i % 4) * 0.85
        end = start + dir_v * ln
        mid = (start + end) * 0.5 + Vector((0, math.sin(i * 3.1) * 0.28, math.cos(i * 2.7) * 0.22))
        _add_tube(bm_rift, [start, mid, end], [0.24, 0.15, 0.03], segs=5, uv_v_scale=2.5)

    # Pass 2: Glowing cyan fracture seams crawling up BOTH inner rib legs!
    if pass_num >= 2:
        for side in (-1, 1):
            for fy in (-2.55, -0.85, 0.85, 2.55, 4.2):
                p0 = Vector((side * (half_span * (math.cos(0.18) ** 0.84) - 0.35), fy, 0.85 + arch_h * (math.sin(0.18) ** 0.90)))
                p1 = Vector((side * (half_span * (math.cos(0.38) ** 0.84) - 0.35), fy + 0.28, 0.85 + arch_h * (math.sin(0.38) ** 0.90)))
                p2 = Vector((side * (half_span * (math.cos(0.58) ** 0.84) - 0.35), fy - 0.22, 0.85 + arch_h * (math.sin(0.58) ** 0.90)))
                _add_tube(bm_rift, [p0, p1, p2], [0.06, 0.11, 0.04], segs=5, uv_v_scale=3.0)

    # 6. Severed dangling braided cable bundles ANCHORED DIRECTLY to actual arch ribs/girders (zero floating!)
    n_cables = 6 if pass_num == 1 else 10
    for ci in range(n_cables):
        side = -1 if ci % 2 == 0 else 1
        ridx_pick = ci % len(rib_ys)
        ry = rib_ys[ridx_pick]
        theta = 0.88 if ci % 2 == 0 else 1.18
        ax = side * half_span * (math.cos(theta) ** 0.84) - side * 0.25
        az = 0.85 + arch_h * (math.sin(theta) ** 0.90) - 0.18
        drop = 2.4 + (ci % 4) * 0.85
        pts = [
            Vector((ax, ry, az)),
            Vector((ax - side * 0.22, ry + 0.14, az - drop * 0.36)),
            Vector((ax - side * 0.12, ry - 0.20, az - drop * 0.70)),
            Vector((ax - side * 0.30, ry + 0.08, az - drop)),
        ]
        _add_tube(bm_cable, pts, [0.095, 0.084, 0.074, 0.060], segs=7, twist=3.8, uv_v_scale=5.0)

    return [
        _bm_to_obj(bm_steel,  "Rib_Steel",  mats["steel"],  smooth=False, box_uv_scale=0.30),
        _bm_to_obj(bm_copper, "Rib_Copper", mats["copper"], smooth=False, box_uv_scale=0.42),
        _bm_to_obj(bm_hazard, "Rib_Hazard", mats["hazard"], smooth=False, box_uv_scale=0.65),
        _bm_to_obj(bm_cable,  "Rib_Cable",  mats["cable"],  smooth=True,  box_uv_scale=None),
        _bm_to_obj(bm_rift,   "Rib_Rift",   mats["rift"],   smooth=True,  box_uv_scale=0.45),
        _bm_to_obj(bm_amber,  "Rib_Amber",  mats["amber"],  smooth=False, box_uv_scale=0.55),
    ]


def render_custom_pair(out_png, pass_label):
    import bpy
    from mathutils import Vector
    from PIL import Image, ImageDraw, ImageFont

    entries = [
        ("f7_custom_tugboat_dock_pylon",    "TUGBOAT DOCK PYLON (10.0 m)",        (0.96, -1.14, 0.36), 3.35),
        ("f7_custom_split_dreadnought_rib", "SPLIT DREADNOUGHT RIB ARCH (14.0 m)", (0.72, -1.25, 0.34), 2.58),
    ]
    tmp_paths = []
    for cid, title, cam_dir, dist_mul in entries:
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
        scene.render.resolution_y = 540
        scene.render.image_settings.file_format = "PNG"
        scene.view_settings.view_transform = "Filmic"
        scene.view_settings.look = "Medium High Contrast"
        scene.view_settings.exposure = 0.42

        world = bpy.data.worlds.new("FendaStudio")
        scene.world = world
        world.use_nodes = True
        bg = world.node_tree.nodes.get("Background")
        bg.inputs["Color"].default_value = (0.025, 0.036, 0.056, 1.0)
        bg.inputs["Strength"].default_value = 0.86

        k = bpy.data.lights.new("Key", "SUN")
        k.energy = 3.9; k.color = (0.94, 0.96, 1.0); k.angle = math.radians(3.5)
        ko = bpy.data.objects.new("Key", k); scene.collection.objects.link(ko)
        ko.rotation_euler = (math.radians(48), math.radians(12), math.radians(38))

        f = bpy.data.lights.new("Fill", "AREA")
        f.energy = 420.0; f.size = 9.0; f.color = (0.38, 0.84, 1.0)
        fo = bpy.data.objects.new("Fill", f); scene.collection.objects.link(fo)
        fo.location = (-12.5, -9.5, 6.8)
        fo.rotation_euler = (Vector((0, 0, 4.5)) - fo.location).to_track_quat("-Z", "Y").to_euler()

        r = bpy.data.lights.new("Rim", "AREA")
        r.energy = 580.0; r.size = 8.0; r.color = (1.0, 0.68, 0.30)
        ro = bpy.data.objects.new("Rim", r); scene.collection.objects.link(ro)
        ro.location = (10.0, 12.0, 9.0)
        ro.rotation_euler = (Vector((0, 0, 4.5)) - ro.location).to_track_quat("-Z", "Y").to_euler()

        bpy.ops.mesh.primitive_circle_add(vertices=64, radius=32.0, fill_type="NGON", location=(0, 0, 0))
        gnd = bpy.context.active_object
        gm = bpy.data.materials.new("Ground")
        gm.use_nodes = True
        gb = gm.node_tree.nodes.get("Principled BSDF")
        gb.inputs["Base Color"].default_value = (0.035, 0.045, 0.062, 1.0)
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
                if "rift" in ln:
                    if "Emission Strength" in bsdf.inputs:
                        bsdf.inputs["Emission Strength"].default_value = 3.2
                    if em_sock and not em_sock.is_linked and bsdf.inputs["Base Color"].is_linked:
                        m.node_tree.links.new(bsdf.inputs["Base Color"].links[0].from_socket, em_sock)
                elif "amber" in ln:
                    if "Emission Strength" in bsdf.inputs:
                        bsdf.inputs["Emission Strength"].default_value = 2.6
                    if em_sock and not em_sock.is_linked and bsdf.inputs["Base Color"].is_linked:
                        m.node_tree.links.new(bsdf.inputs["Base Color"].links[0].from_socket, em_sock)
                elif "copper" in ln:
                    bsdf.inputs["Roughness"].default_value = 0.28
                    if "Metallic" in bsdf.inputs:
                        bsdf.inputs["Metallic"].default_value = 0.88
                elif "steel" in ln:
                    bsdf.inputs["Roughness"].default_value = 0.38
                    if "Metallic" in bsdf.inputs:
                        bsdf.inputs["Metallic"].default_value = 0.82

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
        dv = Vector(cam_dir).normalized() * (radius * dist_mul)
        co.location = center + dv
        co.rotation_euler = (center - co.location).to_track_quat("-Z", "Y").to_euler()
        cd.clip_start = 0.05; cd.clip_end = 300.0

        tp = f"/tmp/p7_custom_{cid}.png"
        scene.render.filepath = tp
        bpy.ops.render.render(write_still=True)
        tmp_paths.append((title, tp))

    canvas = Image.new("RGB", (1600, 600), (8, 12, 20))
    draw = ImageDraw.Draw(canvas)
    try:
        font_h = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 22)
        font_s = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 15)
    except Exception:
        font_h = font_s = ImageFont.load_default()

    draw.text((22, 16), f"PHASE 7 (FENDA DOS DESTROCOS) CUSTOM HERO SCULPTS — {pass_label} | Cycles CPU", fill=(116, 232, 255), font=font_h)
    for i, (title, tp) in enumerate(tmp_paths):
        im = Image.open(tp).convert("RGB").resize((800, 540), Image.LANCZOS)
        x = i * 800
        canvas.paste(im, (x, 60))
        draw.rectangle([x, 60, x + 799, 92], fill=(10, 16, 26))
        draw.rectangle([x, 60, x + 6, 92], fill=(255, 198, 66) if i == 0 else (84, 232, 255))
        draw.text((x + 16, 68), title, fill=(242, 248, 255), font=font_s)
        draw.rectangle([x, 60, x + 799, 599], outline=(38, 56, 78), width=1)
    canvas.save(out_png, "PNG", optimize=True)
    print(f"SAVED {out_png} ({canvas.size[0]}x{canvas.size[1]}, {os.path.getsize(out_png)/1e6:.2f} MB)", flush=True)


# ==============================================================================
# Drive Asset Conversion (16 assets -> Unity FBX + extracted PBR PNGs)
# ==============================================================================

def _find_raw_model(cid):
    d = os.path.join(RAW_DIR, cid)
    if not os.path.isdir(d):
        return None
    decoded = []
    other = []
    for fn in os.listdir(d):
        low = fn.lower()
        full = os.path.join(d, fn)
        if low.endswith("_decoded.glb") or low.endswith("_decoded.gltf"):
            decoded.append((os.path.getsize(full), full))
        elif low.endswith((".glb", ".gltf", ".fbx", ".obj")):
            other.append((os.path.getsize(full), full))
    for bucket in (decoded, other):
        if bucket:
            bucket.sort(reverse=True)
            return bucket[0][1]
    return None


def convert_drive_assets(fbx_tpl, tex_tpl):
    import bpy
    from mathutils import Matrix, Vector
    from PIL import Image

    def pil_from_blender_image(img, tag):
        tmp = f"/tmp/_p7_img_{tag}.png"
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
                    bsdf.inputs["Metallic"].default_value = 0.35
                    bsdf.inputs["Roughness"].default_value = 0.50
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
                        bsdf.inputs["Roughness"].default_value = 0.50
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
    for cid, dname, cat, target_tris, tex_max, is_foliage, scale_mode, target_dim in DRIVE_ASSETS:
        raw_path = _find_raw_model(cid)
        if not raw_path:
            raise RuntimeError(f"Missing raw model for {cid}")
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

        write_fbx_meta(fbx_out, fbx_tpl, f"Models/EnvironmentKit/Phase7/{cid}.fbx")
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
# Full 18-Asset Cycles CPU Contact Sheet (6 x 3 grid)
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
    scene.view_settings.exposure = 0.42

    world = bpy.data.worlds.new("FendaSheet")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    bg.inputs["Color"].default_value = (0.045, 0.062, 0.095, 1.0)
    bg.inputs["Strength"].default_value = 0.98

    k = bpy.data.lights.new("Key", "SUN")
    k.energy = 3.9; k.color = (1.0, 0.92, 0.82); k.angle = math.radians(4.0)
    ko = bpy.data.objects.new("Key", k); scene.collection.objects.link(ko)
    ko.rotation_euler = (math.radians(50), math.radians(10), math.radians(38))

    fl = bpy.data.lights.new("Fill", "SUN")
    fl.energy = 1.6; fl.color = (0.48, 0.88, 1.0); fl.angle = math.radians(16.0)
    fo = bpy.data.objects.new("Fill", fl); scene.collection.objects.link(fo)
    fo.rotation_euler = (math.radians(65), 0, math.radians(-140))

    bpy.ops.mesh.primitive_circle_add(vertices=48, radius=10.0, fill_type="NGON", location=(0, 0, 0))
    ground = bpy.context.active_object
    gm = bpy.data.materials.new("Gnd")
    gm.use_nodes = True
    gb = gm.node_tree.nodes.get("Principled BSDF")
    gb.inputs["Base Color"].default_value = (0.05, 0.065, 0.09, 1.0)
    gb.inputs["Roughness"].default_value = 0.82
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
                        if any(t in ln for t in ("rift", "amber", "cyan", "emit", "plasma", "energy", "aether")):
                            em = bsdf.inputs.get("Emission Color") or bsdf.inputs.get("Emission")
                            if em and not em.is_linked and bsdf.inputs["Base Color"].is_linked:
                                m.node_tree.links.new(bsdf.inputs["Base Color"].links[0].from_socket, em)
                            if "Emission Strength" in bsdf.inputs and bsdf.inputs["Emission Strength"].default_value < 1.0:
                                bsdf.inputs["Emission Strength"].default_value = 2.2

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
        cp = center + Vector((dist * 0.72, -dist * 0.80, dist * 0.45))
        co.location = cp
        co.rotation_euler = (center - cp).to_track_quat("-Z", "Y").to_euler()
        cd.clip_start = max(0.01, radius * 0.01)
        cd.clip_end = max(200.0, radius * 40.0)

        tp = os.path.join(TILES_DIR, f"{cid}.png")
        scene.render.filepath = tp
        bpy.ops.render.render(write_still=True)
        print(f"  [{idx:02d}/{len(ALL_IDS)}] rendered {cid} ({polys:,} tris, {os.path.getsize(fbx_path)/1024:.0f} KB)", flush=True)
        tiles.append((cid, cat, is_custom, tp, polys, os.path.getsize(fbx_path)))

    cols, rows = 6, 3
    tw, th, hdr = 300, 300, 56
    sheet = Image.new("RGB", (cols * tw, rows * th + hdr), (8, 12, 20))
    draw = ImageDraw.Draw(sheet)
    try:
        font_lg = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 22)
        font_sm = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 11)
        font_xs = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf", 10)
    except Exception:
        font_lg = font_sm = font_xs = ImageFont.load_default()

    draw.text((20, 16), f"PHASE 7 (FENDA DOS DESTROCOS) ENVIRONMENT KIT — {len(tiles)}/18 FBX (16 Drive + 2 Custom AAA) | +1 Phase 2 Reuse | Cycles CPU",
              fill=(116, 232, 255), font=font_lg)

    for i, (cid, cat, is_custom, tp, polys, fbytes) in enumerate(tiles):
        x = (i % cols) * tw
        y = hdr + (i // cols) * th
        im = Image.open(tp).convert("RGB").resize((tw, th), Image.LANCZOS)
        sheet.paste(im, (x, y))
        cc = CATEGORY_COLORS.get(cat, (180, 180, 180))
        draw.rectangle([x, y, x + tw - 1, y + 20], fill=(8, 14, 22))
        draw.rectangle([x, y, x + 5, y + 20], fill=cc)
        label = cid + (" *" if is_custom else "")
        draw.text((x + 9, y + 4), label[:34], fill=(242, 248, 255), font=font_sm)
        tag = f"{cat} | {polys/1000.0:.1f}k tri | {fbytes/1024:.0f} KB"
        draw.rectangle([x, y + th - 18, x + tw - 1, y + th - 1], fill=(8, 14, 22))
        draw.text((x + 7, y + th - 15), tag, fill=cc, font=font_xs)
        draw.rectangle([x, y, x + tw - 1, y + th - 1], outline=(38, 56, 78), width=1)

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
    ensure_folder_meta(OUT_MODELS, "Models/EnvironmentKit/Phase7")
    ensure_folder_meta(os.path.dirname(OUT_TEXTURES), "Textures/EnvironmentKit")
    ensure_folder_meta(OUT_TEXTURES, "Textures/EnvironmentKit/Phase7")
    fbx_tpl, tex_tpl = load_meta_templates()

    if step == "convert_drive":
        convert_drive_assets(fbx_tpl, tex_tpl)
    elif step == "custom_pass1":
        import bpy
        tex_paths = generate_custom_pbr_textures(tex_tpl)
        bpy.ops.wm.read_factory_settings(use_empty=True)
        mats = _build_material_library(tex_paths, pass_num=1)
        objs = build_tugboat_dock_pylon(mats, pass_num=1)
        _finalize_and_export(objs, "f7_custom_tugboat_dock_pylon", 10.0, "height", fbx_tpl)

        bpy.ops.wm.read_factory_settings(use_empty=True)
        mats = _build_material_library(tex_paths, pass_num=1)
        objs = build_split_dreadnought_rib(mats, pass_num=1)
        _finalize_and_export(objs, "f7_custom_split_dreadnought_rib", 14.0, "height", fbx_tpl)
        render_custom_pair(PASS1_IMG, "PASS 1")
    elif step == "custom_pass2":
        import bpy
        tex_paths = generate_custom_pbr_textures(tex_tpl)
        bpy.ops.wm.read_factory_settings(use_empty=True)
        mats = _build_material_library(tex_paths, pass_num=2)
        objs = build_tugboat_dock_pylon(mats, pass_num=2)
        _finalize_and_export(objs, "f7_custom_tugboat_dock_pylon", 10.0, "height", fbx_tpl)

        bpy.ops.wm.read_factory_settings(use_empty=True)
        mats = _build_material_library(tex_paths, pass_num=2)
        objs = build_split_dreadnought_rib(mats, pass_num=2)
        _finalize_and_export(objs, "f7_custom_split_dreadnought_rib", 14.0, "height", fbx_tpl)
        render_custom_pair(PASS2_IMG, "PASS 2 (AAA REFINED)")
    elif step == "contact_sheet":
        render_contact_sheet()
    else:
        raise ValueError(f"Unknown step: {step}")


if __name__ == "__main__":
    main()
