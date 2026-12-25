#!/usr/bin/env python3
"""
Blender 4.0.2 headless pipeline for Phase 5 (Miragem de Vidro) Environment Kit:
  - 12 Google Drive assets (2 Master v5 BossArena FBXs + 5 Phase 1 mv_* FBXs
      + 2 archive/cartographer FBXs + 3 Drive GLBs) -> Unity-ready FBXs (< 2.5 MB, Y=0)
  - 2 custom Blender-sculpted AAA hero assets (Mandatory 2-pass loop):
      1. mv_custom_liquefied_glass_dune_arch  (9.0 m nominal height)
      2. mv_custom_whispering_quartz_cluster  (6.5 m nominal height)
  - 1 cross-phase reuse from Phase 1 (referenced, NOT copied):
      mv_rock_sandstone_arch (Models/EnvironmentKit/Phase1/mv_rock_sandstone_arch)
  - Procedural 1K PBR PNG textures (albedo / normal / URP metallic-gloss / emissive)
  - Deterministic MD5 Unity .meta files + full global GUID collision audit
  - Cycles CPU comparison renders (phase5_custom_pass1.png, phase5_custom_pass2.png)
    and full 15-asset contact sheet (phase5_kit_contact_sheet.png)

Usage:
  env -u PYTHONPATH -u PYTHONHOME /usr/bin/blender --background --python BlenderSource/Scripts/build_phase5_miragem_kit.py -- --step=convert_drive
  env -u PYTHONPATH -u PYTHONHOME /usr/bin/blender --background --python BlenderSource/Scripts/build_phase5_miragem_kit.py -- --step=custom_pass1
  env -u PYTHONPATH -u PYTHONHOME /usr/bin/blender --background --python BlenderSource/Scripts/build_phase5_miragem_kit.py -- --step=custom_pass2
  env -u PYTHONPATH -u PYTHONHOME /usr/bin/blender --background --python BlenderSource/Scripts/build_phase5_miragem_kit.py -- --step=contact_sheet
  python3 BlenderSource/Scripts/build_phase5_miragem_kit.py -- --step=verify
"""

import hashlib
import json
import math
import os
import re
import sys

REPO_ROOT = "/home/antigravity/maykecorrea/PlanetExplorer"
OUT_MODELS = os.path.join(REPO_ROOT, "Game/Assets/Resources/Models/EnvironmentKit/Phase5")
OUT_TEXTURES = os.path.join(REPO_ROOT, "Game/Assets/Resources/Textures/EnvironmentKit/Phase5")
PHASE1_MODELS = os.path.join(REPO_ROOT, "Game/Assets/Resources/Models/EnvironmentKit/Phase1")
ASSETS_ROOT = os.path.join(REPO_ROOT, "Game/Assets")

RAW_DIR = "/tmp/p5_drive_raw"
TILES_DIR = "/tmp/p5_contact_tiles"
REPORT_PATH = "/tmp/p5_conversion_report.json"

ARTIFACT_DIR = "/home/antigravity/.gemini/jetski/brain/v1/default/jetski_remote_agents_3p_devbox/983b108c-e908-451b-a069-fa2ba65ec636"
PASS1_IMG = os.path.join(ARTIFACT_DIR, "phase5_custom_pass1.png")
PASS2_IMG = os.path.join(ARTIFACT_DIR, "phase5_custom_pass2.png")
CONTACT_SHEET_PATH = os.path.join(ARTIFACT_DIR, "phase5_kit_contact_sheet.png")

MAX_FBX_BYTES = int(2.42 * 1024 * 1024)
MAX_CUSTOM_FBX_BYTES = int(1.95 * 1024 * 1024)
MAX_PNG_TEX_BYTES = int(2.1 * 1024 * 1024)

# (id, source_name, category, target_tris, tex_max, is_foliage, nom_h, force_scale_to_nom_h)
DRIVE_ASSETS = [
    ("mv_boss_blindspot_mirror_arch", "mv_boss_blindspot_mirror_arch", "BossArena",   24000, 1024, False, 9.7,  False),
    ("mv_boss_oracle_chess_dais",     "mv_boss_oracle_chess_dais",     "BossArena",   24000, 1024, False, 2.5,  False),
    ("mv_tree_glass_palm",            "mv_tree_glass_palm",            "Tree",        22000, 1024, True,  8.0,  False),
    ("mv_mirror_oasis_cascade",       "mv_mirror_oasis_cascade",       "WaterBridge", 24000, 1024, False, 6.3,  False),
    ("mv_crystal_turquoise_geode",    "mv_crystal_turquoise_geode",    "Crystal",     20000, 1024, False, 4.0,  False),
    ("mv_flower_quartz_sun",          "mv_flower_quartz_sun",          "Flora",       14000, 1024, True,  1.8,  False),
    ("mv_grass_crystal_dune",         "mv_grass_crystal_dune",         "Flora",       14000, 1024, True,  1.15, False),
    ("mv_iridescent_crystal",         "Iridescent_Crystal_Cluster",    "Crystal",     18000, 1024, False, 3.6,  True),
    ("mv_quiver_tree",                "Quiver_Tree_01",                "Tree",        20000, 1024, True,  6.2,  True),
    ("mv_palm_pack",                  "Realistic_Palm_Tree_Pack",      "Tree",        18000, 1024, True,  9.5,  True),
    ("mv_archive_bookshelf",          "int_archive_bookshelf_rack",    "PropClutter", 18000, 1024, False, 3.4,  False),
    ("mv_cartographer_table",         "int_cartographer_war_table",    "PropClutter", 18000, 1024, False, 1.45, False),
]

CUSTOM_ASSETS = [
    ("mv_custom_liquefied_glass_dune_arch", "custom_liquefied_glass_dune_arch", "CustomHero", 9.0),
    ("mv_custom_whispering_quartz_cluster", "custom_whispering_quartz_cluster", "CustomHero", 6.5),
]

REUSE_ASSETS = [
    ("mv_rock_sandstone_arch", "mv_rock_sandstone_arch", "RockCliff", PHASE1_MODELS),
]

# Full 15-entry list for contact sheet
ALL_CATALOG_VISUALS = (
    [(a[0], a[2], False, False) for a in DRIVE_ASSETS]
    + [(a[0], a[2], True, False) for a in CUSTOM_ASSETS]
    + [(a[0], a[2], False, True) for a in REUSE_ASSETS]
)

CATEGORY_COLORS = {
    "BossArena":   (255, 134, 120),
    "Tree":        (114, 218, 174),
    "WaterBridge": (86, 204, 248),
    "Crystal":     (94, 240, 234),
    "Flora":       (244, 214, 122),
    "PropClutter": (214, 180, 146),
    "CustomHero":  (255, 198, 92),
    "RockCliff":   (216, 152, 108),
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
    txt = re.sub(r"materialSearch:\s*\d+", "materialSearch: 1", txt)
    with open(mp, "w", encoding="utf-8", newline="\n") as f:
        f.write(txt)


def write_texture_meta(tex_path: str, tex_tpl: str, rel_seed: str, kind: str, max_tex_size: int):
    mp = tex_path + ".meta"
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


def safe_slug(name: str) -> str:
    s = re.sub(r"[^a-zA-Z0-9]+", "_", name or "mat").strip("_").lower()
    return s[:18] if s else "mat"


def verify_all():
    seen = {}
    dups = []
    phase5_metas = 0
    for root, _, files in os.walk(ASSETS_ROOT):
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
            if "EnvironmentKit/Phase5" in rel or "MiragemPhase5DriveAssetCatalog" in rel:
                phase5_metas += 1
            if g in seen:
                dups.append((g, seen[g], rel))
            else:
                seen[g] = rel

    print(f"META CHECK: scanned {len(seen)} unique GUIDs ({phase5_metas} Phase5 metas). Collisions: {len(dups)}")
    for d in dups[:20]:
        print("  COLLISION:", d)
    if dups:
        raise RuntimeError(f"Found {len(dups)} GUID collisions!")

    fbx_total = 0
    fbx_max = (0, "")
    missing = []
    oversize = []
    no_meta = []
    for cid, cat, is_custom, is_reuse in ALL_CATALOG_VISUALS:
        folder = PHASE1_MODELS if is_reuse else OUT_MODELS
        p = os.path.join(folder, f"{cid}.fbx")
        if not os.path.exists(p):
            missing.append(cid)
            continue
        sz = os.path.getsize(p)
        if not is_reuse:
            fbx_total += sz
            if sz > fbx_max[0]:
                fbx_max = (sz, cid)
            cap = int(2.0 * 1024 * 1024) if is_custom else int(2.5 * 1024 * 1024)
            if sz >= cap:
                oversize.append((cid, sz, cap))
        if not os.path.exists(p + ".meta"):
            no_meta.append(cid)
        tag = " (REUSE Phase1)" if is_reuse else (" (CUSTOM)" if is_custom else "")
        print(f"  FBX {cid:36s} | {sz/1e6:5.2f} MB | cat={cat}{tag}")

    tex_files = [
        f for f in os.listdir(OUT_TEXTURES)
        if f.lower().endswith((".png", ".jpg", ".jpeg"))
    ] if os.path.isdir(OUT_TEXTURES) else []
    tex_total = sum(os.path.getsize(os.path.join(OUT_TEXTURES, f)) for f in tex_files)
    tex_no_meta = [f for f in tex_files if not os.path.exists(os.path.join(OUT_TEXTURES, f + ".meta"))]

    print(f"FBX SUMMARY: {len(ALL_CATALOG_VISUALS)-len(missing)}/{len(ALL_CATALOG_VISUALS)} present (14 new Phase5 + 1 Phase1 reuse) | new total {fbx_total/1e6:.2f} MB | max {fbx_max[1]}={fbx_max[0]/1e6:.2f} MB")
    print(f"TEX SUMMARY: {len(tex_files)} textures | total {tex_total/1e6:.2f} MB | missing .meta: {len(tex_no_meta)}")

    # Check magenta ratio on rendered PNGs if present
    from PIL import Image
    import numpy as np
    for label, p in [("pass1", PASS1_IMG), ("pass2", PASS2_IMG), ("contact_sheet", CONTACT_SHEET_PATH)]:
        if os.path.exists(p):
            arr = np.array(Image.open(p).convert("RGB"))
            mag = (arr[:, :, 0] > 210) & (arr[:, :, 1] < 55) & (arr[:, :, 2] > 210)
            ratio = float(mag.mean()) * 100.0
            print(f"  PNG {label:14s}: {arr.shape[1]}x{arr.shape[0]} | {os.path.getsize(p)/1e6:.2f} MB | magenta={ratio:.4f}%")
            if ratio > 0.1:
                raise RuntimeError(f"Magenta detected in {label}: {ratio:.4f}%")
        else:
            print(f"  PNG {label:14s}: NOT YET GENERATED")

    if missing or oversize or no_meta or tex_no_meta:
        print("FAILURES:", dict(missing=missing, oversize=oversize, no_meta=no_meta, tex_no_meta=tex_no_meta[:10]))
        raise RuntimeError("Phase 5 verification failed!")
    print("PHASE 5 VERIFY: ALL OK")


# ==============================================================================
# Procedural 1K PBR Texture Synthesis (Miragem de Vidro Palette)
# ==============================================================================

def _fbm_2d(h, w, seed, freqs=(4, 8, 16, 32, 64), weights=(0.42, 0.26, 0.16, 0.10, 0.06)):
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


def _voronoi_cracks_2d(h, w, n_pts, seed):
    """Tileable Voronoi edge distance map for cracked desert salt flats."""
    import numpy as np
    rng = np.random.default_rng(seed)
    pts = rng.random((n_pts, 2)).astype(np.float32)
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    yy /= h
    xx /= w
    d1 = np.full((h, w), 1e9, dtype=np.float32)
    d2 = np.full((h, w), 1e9, dtype=np.float32)
    for py, px in pts:
        dy = np.abs(yy - py)
        dy = np.minimum(dy, 1.0 - dy)
        dx = np.abs(xx - px)
        dx = np.minimum(dx, 1.0 - dx)
        dist = np.sqrt(dx * dx + dy * dy)
        mask1 = dist < d1
        d2 = np.where(mask1, d1, np.minimum(d2, dist))
        d1 = np.where(mask1, dist, d1)
    edge = np.clip((d2 - d1) * 18.0, 0.0, 1.0)
    return edge, d1


def _height_to_normal(height_arr, strength=2.6):
    import numpy as np
    dx = (np.roll(height_arr, -1, axis=1) - np.roll(height_arr, 1, axis=1)) * 0.5 * strength
    dy = (np.roll(height_arr, -1, axis=0) - np.roll(height_arr, 1, axis=0)) * 0.5 * strength
    nx = -dx
    ny = dy
    nz = np.ones_like(height_arr)
    inv_len = 1.0 / np.maximum(1e-6, np.sqrt(nx * nx + ny * ny + nz * nz))
    rgb = np.stack([nx * inv_len * 0.5 + 0.5, ny * inv_len * 0.5 + 0.5, nz * inv_len * 0.5 + 0.5], axis=-1)
    return np.clip(rgb, 0.0, 1.0)


def generate_custom_pbr_textures(tex_tpl):
    import numpy as np
    from PIL import Image

    os.makedirs(OUT_TEXTURES, exist_ok=True)
    sz = 1024
    paths = {}

    def save_tex(arr, fname, kind):
        full = os.path.join(OUT_TEXTURES, fname)
        u8 = np.clip(arr * 255.0, 0, 255).astype(np.uint8)
        mode = "RGBA" if (u8.ndim == 3 and u8.shape[2] == 4) else "RGB"
        Image.fromarray(u8, mode).save(full, "PNG", optimize=True)
        rel_seed = os.path.relpath(full, os.path.join(REPO_ROOT, "Game/Assets/Resources")).replace("\\", "/")
        write_texture_meta(full, tex_tpl, rel_seed, kind, 1024)
        return full

    yy, xx = np.mgrid[0:sz, 0:sz].astype(np.float32) / sz

    # 1. Gilded Desert Sandstone (warm ochre-cream layered strata)
    n1 = _fbm_2d(sz, sz, 501, (4, 8, 16, 32, 64))
    n2 = _fbm_2d(sz, sz, 502, (8, 16, 32, 64, 128))
    strata = 0.5 + 0.5 * np.sin((yy * 28.0 + n1 * 2.4) * math.pi * 2.0)
    sand_h = np.clip(0.45 * strata + 0.35 * n1 + 0.20 * n2, 0.0, 1.0)
    c_low = np.array([0.52, 0.36, 0.21], dtype=np.float32)
    c_mid = np.array([0.78, 0.60, 0.39], dtype=np.float32)
    c_hi  = np.array([0.92, 0.80, 0.58], dtype=np.float32)
    sand_rgb = np.where(
        sand_h[:, :, None] < 0.5,
        c_low + (c_mid - c_low) * (sand_h[:, :, None] * 2.0),
        c_mid + (c_hi - c_mid) * ((sand_h[:, :, None] - 0.5) * 2.0),
    )
    # Subtle golden mica flecks
    mica = np.clip((_fbm_2d(sz, sz, 503, (32, 64, 128), (0.3, 0.35, 0.35)) - 0.78) * 5.0, 0.0, 1.0)
    sand_rgb = np.clip(sand_rgb + mica[:, :, None] * np.array([0.16, 0.12, 0.04]), 0.0, 1.0)
    sand_met = np.zeros((sz, sz, 4), dtype=np.float32)
    sand_met[:, :, :3] = mica[:, :, None] * 0.65
    sand_met[:, :, 3] = np.clip(0.18 + 0.22 * (1.0 - n2) + mica * 0.45, 0.0, 1.0)
    paths["sandstone_albedo"] = save_tex(sand_rgb, "mv_custom_sandstone_albedo.png", "albedo")
    paths["sandstone_normal"] = save_tex(_height_to_normal(sand_h, 3.6), "mv_custom_sandstone_normal.png", "normal")
    paths["sandstone_metallic"] = save_tex(sand_met, "mv_custom_sandstone_metallic.png", "metallic")

    # 2. Cracked White Salt Flat (crystalline polygonal crust + aqua brine seams)
    edge, _ = _voronoi_cracks_2d(sz, sz, 48, 511)
    edge_fine, _ = _voronoi_cracks_2d(sz, sz, 96, 512)
    salt_noise = _fbm_2d(sz, sz, 513, (8, 16, 32, 64))
    ridge = np.clip(1.0 - edge, 0.0, 1.0)
    salt_h = np.clip(0.55 * np.power(edge, 0.42) + 0.25 * np.power(edge_fine, 0.5) + 0.20 * salt_noise, 0.0, 1.0)
    crack_mask = np.clip((0.26 - edge) / 0.26, 0.0, 1.0)
    salt_base = np.array([0.89, 0.90, 0.88], dtype=np.float32)
    salt_warm = np.array([0.96, 0.93, 0.86], dtype=np.float32)
    salt_crack = np.array([0.28, 0.52, 0.55], dtype=np.float32)
    salt_rgb = salt_base + (salt_warm - salt_base) * salt_noise[:, :, None]
    salt_rgb = salt_rgb * (1.0 - crack_mask[:, :, None] * 0.78) + salt_crack * (crack_mask[:, :, None] * 0.78)
    # Raised white mineral rim next to cracks
    rim = np.clip(np.exp(-((edge - 0.30) ** 2) / 0.012), 0.0, 1.0)
    salt_rgb = np.clip(salt_rgb + rim[:, :, None] * 0.08, 0.0, 1.0)
    salt_met = np.zeros((sz, sz, 4), dtype=np.float32)
    salt_met[:, :, :3] = 0.08 + ridge[:, :, None] * 0.14
    salt_met[:, :, 3] = np.clip(0.28 + crack_mask * 0.48 + salt_noise * 0.16, 0.0, 1.0)
    paths["salt_albedo"] = save_tex(salt_rgb, "mv_custom_salt_flat_albedo.png", "albedo")
    paths["salt_normal"] = save_tex(_height_to_normal(salt_h, 4.4), "mv_custom_salt_flat_normal.png", "normal")
    paths["salt_metallic"] = save_tex(salt_met, "mv_custom_salt_flat_metallic.png", "metallic")

    # 3. Liquefied Amber Glass (molten honey-gold flowing streaks + glowing inner depth)
    g1 = _fbm_2d(sz, sz, 521, (4, 8, 16, 32))
    g2 = _fbm_2d(sz, sz, 522, (6, 12, 24, 48))
    flow = 0.5 + 0.5 * np.sin((xx * 10.0 + yy * 3.0 + g1 * 3.2) * math.pi * 2.0)
    glass_h = np.clip(0.55 * flow + 0.45 * g2, 0.0, 1.0)
    amb_deep = np.array([0.46, 0.18, 0.04], dtype=np.float32)
    amb_mid  = np.array([0.92, 0.52, 0.10], dtype=np.float32)
    amb_hot  = np.array([1.00, 0.86, 0.42], dtype=np.float32)
    glass_rgb = np.where(
        glass_h[:, :, None] < 0.55,
        amb_deep + (amb_mid - amb_deep) * (glass_h[:, :, None] / 0.55),
        amb_mid + (amb_hot - amb_mid) * ((glass_h[:, :, None] - 0.55) / 0.45),
    )
    glass_em = glass_rgb * np.clip(glass_h[:, :, None] ** 1.6 * 0.72, 0.0, 1.0)
    glass_met = np.zeros((sz, sz, 4), dtype=np.float32)
    glass_met[:, :, :3] = 0.32
    glass_met[:, :, 3] = np.clip(0.86 + 0.10 * flow, 0.0, 1.0)
    paths["amber_glass_albedo"] = save_tex(glass_rgb, "mv_custom_amber_glass_albedo.png", "albedo")
    paths["amber_glass_normal"] = save_tex(_height_to_normal(glass_h, 2.2), "mv_custom_amber_glass_normal.png", "normal")
    paths["amber_glass_metallic"] = save_tex(glass_met, "mv_custom_amber_glass_metallic.png", "metallic")
    paths["amber_glass_emissive"] = save_tex(glass_em, "mv_custom_amber_glass_emissive.png", "albedo")

    # 4. Brushed Rose-Gold Metal (warm champagne copper-gold)
    brush = _fbm_2d(sz, sz, 531, (8, 32, 64, 128), (0.20, 0.30, 0.30, 0.20))
    streak = np.repeat(_fbm_2d(64, sz, 532, (8, 16, 32), (0.4, 0.35, 0.25)), sz // 64, axis=0)
    rg_h = np.clip(0.65 * streak + 0.35 * brush, 0.0, 1.0)
    rg_rgb = np.clip(np.array([0.88, 0.62, 0.49]) * (0.86 + 0.24 * rg_h[:, :, None]), 0.0, 1.0)
    rg_met = np.zeros((sz, sz, 4), dtype=np.float32)
    rg_met[:, :, :3] = 0.94
    rg_met[:, :, 3] = np.clip(0.72 + 0.18 * rg_h, 0.0, 1.0)
    paths["rose_gold_albedo"] = save_tex(rg_rgb, "mv_custom_rose_gold_albedo.png", "albedo")
    paths["rose_gold_normal"] = save_tex(_height_to_normal(rg_h, 1.2), "mv_custom_rose_gold_normal.png", "normal")
    paths["rose_gold_metallic"] = save_tex(rg_met, "mv_custom_rose_gold_metallic.png", "metallic")

    # 5. Gilded Antique Bronze Trim
    bz_n = _fbm_2d(sz, sz, 541, (4, 8, 16, 32, 64))
    bz_rgb = np.clip(
        np.array([0.52, 0.39, 0.20]) + (np.array([0.86, 0.68, 0.34]) - np.array([0.52, 0.39, 0.20])) * bz_n[:, :, None],
        0.0, 1.0,
    )
    bz_met = np.zeros((sz, sz, 4), dtype=np.float32)
    bz_met[:, :, :3] = 0.90
    bz_met[:, :, 3] = np.clip(0.60 + 0.26 * bz_n, 0.0, 1.0)
    paths["bronze_albedo"] = save_tex(bz_rgb, "mv_custom_gilded_bronze_albedo.png", "albedo")
    paths["bronze_normal"] = save_tex(_height_to_normal(bz_n, 1.6), "mv_custom_gilded_bronze_normal.png", "normal")
    paths["bronze_metallic"] = save_tex(bz_met, "mv_custom_gilded_bronze_metallic.png", "metallic")

    # 6. Turquoise Quartz Crystal (luminous cyan-teal with sharp internal veins)
    q1 = _fbm_2d(sz, sz, 551, (4, 8, 16, 32))
    q2 = _fbm_2d(sz, sz, 552, (8, 16, 32, 64))
    vein = np.clip(1.0 - np.abs(np.sin((yy * 7.0 + xx * 4.0 + q1 * 2.8) * math.pi)) * 4.5, 0.0, 1.0)
    q_h = np.clip(0.45 * q1 + 0.35 * q2 + 0.20 * vein, 0.0, 1.0)
    tq_deep = np.array([0.06, 0.42, 0.50], dtype=np.float32)
    tq_mid  = np.array([0.14, 0.80, 0.84], dtype=np.float32)
    tq_core = np.array([0.74, 1.00, 0.98], dtype=np.float32)
    tq_rgb = np.clip(tq_deep + (tq_mid - tq_deep) * q_h[:, :, None] + (tq_core - tq_mid) * (vein[:, :, None] * 0.85), 0.0, 1.0)
    tq_em = np.clip(tq_mid * (0.28 + 0.42 * q_h[:, :, None]) + tq_core * (vein[:, :, None] * 0.92), 0.0, 1.0)
    tq_met = np.zeros((sz, sz, 4), dtype=np.float32)
    tq_met[:, :, :3] = 0.20
    tq_met[:, :, 3] = np.clip(0.84 + 0.14 * q2, 0.0, 1.0)
    paths["tq_quartz_albedo"] = save_tex(tq_rgb, "mv_custom_tq_quartz_albedo.png", "albedo")
    paths["tq_quartz_normal"] = save_tex(_height_to_normal(q_h, 2.5), "mv_custom_tq_quartz_normal.png", "normal")
    paths["tq_quartz_metallic"] = save_tex(tq_met, "mv_custom_tq_quartz_metallic.png", "metallic")
    paths["tq_quartz_emissive"] = save_tex(tq_em, "mv_custom_tq_quartz_emissive.png", "albedo")

    # 7. Rose Quartz Crystal (blush champagne rose-gold crystal)
    r_vein = np.clip(1.0 - np.abs(np.sin((yy * 6.0 - xx * 5.0 + q2 * 2.5) * math.pi)) * 4.2, 0.0, 1.0)
    rq_deep = np.array([0.56, 0.24, 0.28], dtype=np.float32)
    rq_mid  = np.array([0.94, 0.62, 0.56], dtype=np.float32)
    rq_core = np.array([1.00, 0.90, 0.82], dtype=np.float32)
    rq_rgb = np.clip(rq_deep + (rq_mid - rq_deep) * q1[:, :, None] + (rq_core - rq_mid) * (r_vein[:, :, None] * 0.78), 0.0, 1.0)
    rq_em = np.clip(rq_mid * 0.24 + rq_core * (r_vein[:, :, None] * 0.62), 0.0, 1.0)
    paths["rose_quartz_albedo"] = save_tex(rq_rgb, "mv_custom_rose_quartz_albedo.png", "albedo")
    paths["rose_quartz_normal"] = save_tex(_height_to_normal(np.clip(q1 * 0.6 + r_vein * 0.4, 0, 1), 2.2), "mv_custom_rose_quartz_normal.png", "normal")
    paths["rose_quartz_emissive"] = save_tex(rq_em, "mv_custom_rose_quartz_emissive.png", "albedo")

    # 8. Harmonic Rune Band (cyan-gold geometric pulse glyphs on dark bronze strip)
    glyph_band = (np.abs(np.sin(xx * math.pi * 16.0)) > 0.72).astype(np.float32)
    glyph_mid = ((yy > 0.28) & (yy < 0.72)).astype(np.float32)
    glyph_bar = (np.abs(np.sin(xx * math.pi * 8.0 + yy * 6.0)) > 0.80).astype(np.float32)
    rune_mask = np.clip(glyph_mid * np.maximum(glyph_band * 0.85, glyph_bar * 0.95), 0.0, 1.0)
    edge_line = ((np.abs(yy - 0.14) < 0.04) | (np.abs(yy - 0.86) < 0.04)).astype(np.float32)
    rune_rgb = (
        np.array([0.10, 0.16, 0.19]) * (1.0 - np.maximum(rune_mask, edge_line)[:, :, None])
        + np.array([0.36, 1.00, 0.94]) * rune_mask[:, :, None]
        + np.array([1.00, 0.80, 0.36]) * edge_line[:, :, None]
    )
    rune_em = np.clip(np.array([0.28, 1.00, 0.94]) * rune_mask[:, :, None] + np.array([0.96, 0.72, 0.28]) * edge_line[:, :, None] * 0.65, 0.0, 1.0)
    paths["rune_albedo"] = save_tex(np.clip(rune_rgb, 0.0, 1.0), "mv_custom_rune_band_albedo.png", "albedo")
    paths["rune_emissive"] = save_tex(rune_em, "mv_custom_rune_band_emissive.png", "albedo")

    print(f"GENERATED {len(paths)} procedural 1K PBR textures in {OUT_TEXTURES}", flush=True)
    return paths


def load_or_generate_custom_pbr_textures(tex_tpl):
    """Reuse existing 1K PBR PNGs on disk so Pass 2 iterates fast; regenerate only if missing."""
    required = {
        "sandstone_albedo": "mv_custom_sandstone_albedo.png",
        "sandstone_normal": "mv_custom_sandstone_normal.png",
        "sandstone_metallic": "mv_custom_sandstone_metallic.png",
        "salt_albedo": "mv_custom_salt_flat_albedo.png",
        "salt_normal": "mv_custom_salt_flat_normal.png",
        "salt_metallic": "mv_custom_salt_flat_metallic.png",
        "amber_glass_albedo": "mv_custom_amber_glass_albedo.png",
        "amber_glass_normal": "mv_custom_amber_glass_normal.png",
        "amber_glass_metallic": "mv_custom_amber_glass_metallic.png",
        "amber_glass_emissive": "mv_custom_amber_glass_emissive.png",
        "rose_gold_albedo": "mv_custom_rose_gold_albedo.png",
        "rose_gold_normal": "mv_custom_rose_gold_normal.png",
        "rose_gold_metallic": "mv_custom_rose_gold_metallic.png",
        "bronze_albedo": "mv_custom_gilded_bronze_albedo.png",
        "bronze_normal": "mv_custom_gilded_bronze_normal.png",
        "bronze_metallic": "mv_custom_gilded_bronze_metallic.png",
        "tq_quartz_albedo": "mv_custom_tq_quartz_albedo.png",
        "tq_quartz_normal": "mv_custom_tq_quartz_normal.png",
        "tq_quartz_metallic": "mv_custom_tq_quartz_metallic.png",
        "tq_quartz_emissive": "mv_custom_tq_quartz_emissive.png",
        "rose_quartz_albedo": "mv_custom_rose_quartz_albedo.png",
        "rose_quartz_normal": "mv_custom_rose_quartz_normal.png",
        "rose_quartz_emissive": "mv_custom_rose_quartz_emissive.png",
        "rune_albedo": "mv_custom_rune_band_albedo.png",
        "rune_emissive": "mv_custom_rune_band_emissive.png",
    }
    paths = {k: os.path.join(OUT_TEXTURES, v) for k, v in required.items()}
    if all(os.path.exists(p) for p in paths.values()):
        print(f"REUSING {len(paths)} existing 1K PBR textures in {OUT_TEXTURES}", flush=True)
        return paths
    return generate_custom_pbr_textures(tex_tpl)


def _add_halo_ring(bm, center, major_r, radial_w, height_h, rot_euler=(0, 0, 0), segs=48):
    """Continuous smooth chamfered metallic astrolabe ring (never broken dashed boxes)."""
    from mathutils import Euler, Vector
    rot = Euler(rot_euler, "XYZ").to_matrix()
    ctr = Vector(center)
    uv_layer = bm.loops.layers.uv.verify()
    profile = [
        (-radial_w, -height_h * 0.55),
        (0.0, -height_h),
        (radial_w, -height_h * 0.55),
        (radial_w, height_h * 0.55),
        (0.0, height_h),
        (-radial_w, height_h * 0.55),
    ]
    n_p = len(profile)
    rings = []
    for s in range(segs):
        a = s * 2.0 * math.pi / segs
        ca, sa = math.cos(a), math.sin(a)
        v_ring = []
        for dr, dz in profile:
            r_cur = major_r + dr
            local = Vector((ca * r_cur, sa * r_cur, dz))
            v_ring.append(bm.verts.new(ctr + rot @ local))
        rings.append(v_ring)
    for s in range(segs):
        r0 = rings[s]
        r1 = rings[(s + 1) % segs]
        u0 = s / float(segs) * 4.0
        u1 = (s + 1) / float(segs) * 4.0
        for p in range(n_p):
            pn = (p + 1) % n_p
            v0 = p / float(n_p)
            v1 = (p + 1) / float(n_p)
            try:
                f = bm.faces.new([r0[p], r1[p], r1[pn], r0[pn]])
                f.loops[0][uv_layer].uv = (u0, v0)
                f.loops[1][uv_layer].uv = (u1, v0)
                f.loops[2][uv_layer].uv = (u1, v1)
                f.loops[3][uv_layer].uv = (u0, v1)
            except ValueError:
                pass


# ==============================================================================
# Custom Asset 1: mv_custom_liquefied_glass_dune_arch (~9.0m)
# Monumental twisted liquefied-amber-glass & gilded-sandstone arch sweeping
# across mirrored salt dunes, embedded turquoise quartz veins & prism chimes.
# ==============================================================================

def _dune_arch_point(t):
    from mathutils import Vector
    ang = math.pi * t
    span_x = 4.35
    x = -math.cos(ang) * span_x
    z = math.sin(ang) ** 0.84 * 8.15 + 0.45 * math.sin(ang * 2.0) * 0.65
    y = math.sin(ang * 2.0) * 0.56 - math.sin(ang) * 0.28
    return Vector((x, y, z))


def _dune_arch_frame(t):
    """Continuous twist-free frame along the X-Z arch using constant Y reference (never flips!)."""
    from mathutils import Vector
    eps = 0.004
    p0 = _dune_arch_point(max(0.0, t - eps))
    p1 = _dune_arch_point(min(1.0, t + eps))
    tan = (p1 - p0).normalized()
    side_ref = Vector((0.0, 1.0, 0.0))
    normal = side_ref.cross(tan).normalized()
    side = tan.cross(normal).normalized()
    return _dune_arch_point(t), tan, side, normal


# ==============================================================================
# Blender Material & Geometry Helpers
# ==============================================================================

def _make_pbr_mat(name, albedo_path, normal_path=None, metallic_path=None, emissive_path=None,
                  metallic_val=0.0, roughness_val=0.5, emit_strength=0.0, coat_weight=0.0,
                  normal_strength=0.85):
    import bpy
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = nt.nodes.get("Principled BSDF") or nt.nodes.new("ShaderNodeBsdfPrincipled")

    if albedo_path and os.path.exists(albedo_path):
        im = bpy.data.images.load(albedo_path, check_existing=True)
        im.colorspace_settings.name = "sRGB"
        tx = nt.nodes.new("ShaderNodeTexImage")
        tx.image = im
        tx.location = (-380, 260)
        nt.links.new(tx.outputs["Color"], bsdf.inputs["Base Color"])

    if normal_path and os.path.exists(normal_path):
        im = bpy.data.images.load(normal_path, check_existing=True)
        im.colorspace_settings.name = "Non-Color"
        tx = nt.nodes.new("ShaderNodeTexImage")
        tx.image = im
        tx.location = (-580, -220)
        nm = nt.nodes.new("ShaderNodeNormalMap")
        nm.inputs["Strength"].default_value = normal_strength
        nm.location = (-280, -220)
        nt.links.new(tx.outputs["Color"], nm.inputs["Color"])
        nt.links.new(nm.outputs["Normal"], bsdf.inputs["Normal"])

    if metallic_path and os.path.exists(metallic_path):
        im = bpy.data.images.load(metallic_path, check_existing=True)
        im.colorspace_settings.name = "Non-Color"
        tx = nt.nodes.new("ShaderNodeTexImage")
        tx.image = im
        tx.location = (-380, 0)
        nt.links.new(tx.outputs["Color"], bsdf.inputs["Metallic"])
    else:
        bsdf.inputs["Metallic"].default_value = metallic_val
    bsdf.inputs["Roughness"].default_value = roughness_val

    if emissive_path and os.path.exists(emissive_path) and emit_strength > 0.0:
        im = bpy.data.images.load(emissive_path, check_existing=True)
        im.colorspace_settings.name = "sRGB"
        tx = nt.nodes.new("ShaderNodeTexImage")
        tx.image = im
        tx.location = (-380, -480)
        em_sock = bsdf.inputs.get("Emission Color") or bsdf.inputs.get("Emission")
        if em_sock:
            nt.links.new(tx.outputs["Color"], em_sock)
        if "Emission Strength" in bsdf.inputs:
            bsdf.inputs["Emission Strength"].default_value = emit_strength

    if "Coat Weight" in bsdf.inputs and coat_weight > 0.0:
        bsdf.inputs["Coat Weight"].default_value = coat_weight
        bsdf.inputs["Coat Roughness"].default_value = 0.12

    return mat


def _build_material_library(tex_paths, pass_num=1):
    em_boost = 1.0 if pass_num == 1 else 1.45
    return {
        "sandstone": _make_pbr_mat(
            "Mat_MV_Sandstone",
            tex_paths["sandstone_albedo"], tex_paths["sandstone_normal"], tex_paths["sandstone_metallic"],
            metallic_val=0.08, roughness_val=0.72, normal_strength=1.15,
        ),
        "salt": _make_pbr_mat(
            "Mat_MV_SaltFlat",
            tex_paths["salt_albedo"], tex_paths["salt_normal"], tex_paths["salt_metallic"],
            metallic_val=0.10, roughness_val=0.46, coat_weight=0.35 if pass_num >= 2 else 0.15, normal_strength=1.35,
        ),
        "amber_glass": _make_pbr_mat(
            "Mat_MV_AmberGlass",
            tex_paths["amber_glass_albedo"], tex_paths["amber_glass_normal"], tex_paths["amber_glass_metallic"],
            emissive_path=tex_paths["amber_glass_emissive"],
            metallic_val=0.25, roughness_val=0.08, emit_strength=1.65 * em_boost, coat_weight=0.95,
            normal_strength=0.75,
        ),
        "rose_gold": _make_pbr_mat(
            "Mat_MV_RoseGold",
            tex_paths["rose_gold_albedo"], tex_paths["rose_gold_normal"], tex_paths["rose_gold_metallic"],
            metallic_val=0.94, roughness_val=0.22, normal_strength=0.65,
        ),
        "bronze": _make_pbr_mat(
            "Mat_MV_GildedBronze",
            tex_paths["bronze_albedo"], tex_paths["bronze_normal"], tex_paths["bronze_metallic"],
            metallic_val=0.90, roughness_val=0.28, normal_strength=0.70,
        ),
        "tq_quartz": _make_pbr_mat(
            "Mat_MV_TurquoiseQuartz",
            tex_paths["tq_quartz_albedo"], tex_paths["tq_quartz_normal"], tex_paths["tq_quartz_metallic"],
            emissive_path=tex_paths["tq_quartz_emissive"],
            metallic_val=0.18, roughness_val=0.08, emit_strength=2.85 * em_boost, coat_weight=0.90,
            normal_strength=0.95,
        ),
        "rose_quartz": _make_pbr_mat(
            "Mat_MV_RoseQuartz",
            tex_paths["rose_quartz_albedo"], tex_paths["rose_quartz_normal"],
            emissive_path=tex_paths["rose_quartz_emissive"],
            metallic_val=0.16, roughness_val=0.10, emit_strength=1.95 * em_boost, coat_weight=0.85,
            normal_strength=0.85,
        ),
        "rune_band": _make_pbr_mat(
            "Mat_MV_RuneGlow",
            tex_paths["rune_albedo"],
            emissive_path=tex_paths["rune_emissive"],
            metallic_val=0.42, roughness_val=0.20, emit_strength=3.6 * em_boost, coat_weight=0.65,
        ),
    }


def _apply_box_uv(bm, scale=0.35):
    uv_layer = bm.loops.layers.uv.verify()
    for f in bm.faces:
        n = f.normal
        ax, ay, az = abs(n.x), abs(n.y), abs(n.z)
        for loop in f.loops:
            co = loop.vert.co
            if az >= ax and az >= ay:
                u, v = co.x * scale, co.y * scale
            elif ax >= ay:
                u, v = co.y * scale, co.z * scale
            else:
                u, v = co.x * scale, co.z * scale
            loop[uv_layer].uv = (u, v)


def _bm_to_obj(bm, name, mat, smooth=False, box_uv_scale=0.35):
    import bpy, bmesh
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    if not bm.loops.layers.uv:
        _apply_box_uv(bm, box_uv_scale)
    mesh = bpy.data.meshes.new(name + "_Mesh")
    bm.to_mesh(mesh)
    bm.free()
    if smooth:
        for p in mesh.polygons:
            p.use_smooth = True
    obj = bpy.data.objects.new(name, mesh)
    obj.data.materials.append(mat)
    bpy.context.scene.collection.objects.link(obj)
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
    return v_rings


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


def _add_prism_hex(bm, center, axis_dir, length, radius, sides=6, tip_ratio=0.28, base_flare=1.08, skew=0.0, rot_roll=0.0):
    """Sculpted hexagonal quartz crystal prism with asymmetric tip and beveled base shoulder."""
    from mathutils import Vector
    ax = Vector(axis_dir).normalized()
    ref = Vector((0, 0, 1)) if abs(ax.z) < 0.85 else Vector((1, 0, 0))
    side = ax.cross(ref).normalized()
    up = side.cross(ax).normalized()
    c_base = Vector(center)
    rings = []
    profile = [
        (0.0, radius * base_flare),
        (length * 0.14, radius * 1.02),
        (length * (1.0 - tip_ratio), radius * 0.82),
        (length * (1.0 - tip_ratio * 0.32), radius * 0.34),
    ]
    for h_dist, rad in profile:
        p = c_base + ax * h_dist + side * (skew * h_dist / max(0.01, length))
        ring = []
        for s in range(sides):
            ang = rot_roll + s * 2.0 * math.pi / sides
            facet_var = 1.0 + 0.09 * math.sin(s * 2.3 + rot_roll)
            pt = p + side * (math.cos(ang) * rad * facet_var) + up * (math.sin(ang) * rad * facet_var)
            ring.append(pt)
        rings.append(ring)
    v_rings = _add_loft(bm, rings, cap_start=True, cap_end=False, uv_v_scale=1.6)
    # Asymmetric apex vertex
    tip_pt = c_base + ax * length + side * (skew * 1.25) + up * (radius * 0.08)
    v_tip = bm.verts.new(tip_pt)
    last_ring_verts = v_rings[-1]
    uv_layer = bm.loops.layers.uv.verify()
    for s in range(sides):
        sn = (s + 1) % sides
        try:
            f = bm.faces.new([last_ring_verts[s], last_ring_verts[sn], v_tip])
            f.loops[0][uv_layer].uv = (s / float(sides), 0.78)
            f.loops[1][uv_layer].uv = ((s + 1) / float(sides), 0.78)
            f.loops[2][uv_layer].uv = ((s + 0.5) / float(sides), 1.0)
        except ValueError:
            pass


def _add_bipyramid(bm, center, half_h, radius, sides=6, rot_euler=(0, 0, 0)):
    from mathutils import Euler, Vector
    rot = Euler(rot_euler, "XYZ").to_matrix()
    ctr = Vector(center)
    uv_layer = bm.loops.layers.uv.verify()
    v_top = bm.verts.new(ctr + rot @ Vector((0, 0, half_h)))
    v_bot = bm.verts.new(ctr + rot @ Vector((0, 0, -half_h * 1.15)))
    mid = []
    for i in range(sides):
        ang = i * 2.0 * math.pi / sides
        mid.append(bm.verts.new(ctr + rot @ Vector((math.cos(ang) * radius, math.sin(ang) * radius, 0.0))))
    for i in range(sides):
        inext = (i + 1) % sides
        try:
            f1 = bm.faces.new([mid[i], mid[inext], v_top])
            f1.loops[0][uv_layer].uv = (i / float(sides), 0.5)
            f1.loops[1][uv_layer].uv = ((i + 1) / float(sides), 0.5)
            f1.loops[2][uv_layer].uv = ((i + 0.5) / float(sides), 1.0)
            f2 = bm.faces.new([mid[inext], mid[i], v_bot])
            f2.loops[0][uv_layer].uv = ((i + 1) / float(sides), 0.5)
            f2.loops[1][uv_layer].uv = (i / float(sides), 0.5)
            f2.loops[2][uv_layer].uv = ((i + 0.5) / float(sides), 0.0)
        except ValueError:
            pass


def _finalize_and_export(objs, cid, target_height_m, fbx_tpl, max_bytes=MAX_CUSTOM_FBX_BYTES):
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
    dz = max(zs) - min_z
    sc = target_height_m / max(dz, 1e-4)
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
    write_fbx_meta(fbx_out, fbx_tpl, f"Models/EnvironmentKit/Phase5/{cid}.fbx")
    sz = os.path.getsize(fbx_out)
    polys = len(obj.data.polygons)
    verts = len(obj.data.vertices)
    print(f"  CUSTOM EXPORT {cid}.fbx: {sz/1e6:.2f} MB | {polys:,} tris | {verts:,} verts | H={target_height_m:.2f}m", flush=True)
    if sz >= max_bytes:
        raise RuntimeError(f"Custom FBX {cid} exceeded cap: {sz} bytes")
    return obj, sz, polys, verts


# (Twist-free _dune_arch_point / _dune_arch_frame defined above)
def build_liquefied_glass_dune_arch(mats, pass_num=1):
    import bmesh
    from mathutils import Vector

    objs = []

    # 1. Cracked white salt-flat anchor pads + stepped gilded-sandstone plinths
    bm_salt = bmesh.new()
    bm_sand = bmesh.new()
    bm_bronze = bmesh.new()
    for sx in (-1.0, 1.0):
        px = sx * 4.32
        py = -0.10 * sx
        # Organic hexagonal salt-flat shelf
        for tier, (rx, ry, h, z0, twist) in enumerate([
            (2.25, 1.85, 0.24, 0.00, 0.22 * sx),
            (1.65, 1.40, 0.20, 0.22, -0.18 * sx),
        ]):
            r0, r1 = [], []
            n_s = 10
            for j in range(n_s):
                ang = twist + j * 2.0 * math.pi / n_s
                jit = 1.0 + 0.14 * math.sin(j * 2.7 + tier)
                r0.append(Vector((px + math.cos(ang) * rx * jit, py + math.sin(ang) * ry * jit, z0)))
                r1.append(Vector((px + math.cos(ang) * rx * jit * 0.90, py + math.sin(ang) * ry * jit * 0.90, z0 + h)))
            _add_loft(bm_salt, [r0, r1], cap_start=True, cap_end=True)

        # Stepped carved gilded-sandstone anchor piers
        _add_box(bm_sand, (px, py, 0.62), (2.05, 1.68, 0.46), rot_euler=(0, 0, sx * 0.12), bevel_amt=0.06)
        _add_box(bm_sand, (px - sx * 0.08, py, 1.12), (1.58, 1.32, 0.56), rot_euler=(0, 0, sx * 0.08), bevel_amt=0.05)
        # Fluted desert buttress fins
        for side_y in (-0.64, 0.64):
            _add_box(bm_sand, (px + sx * 0.42, py + side_y, 0.92), (0.95, 0.28, 1.15),
                     rot_euler=(0, sx * 0.24, sx * 0.12), bevel_amt=0.03)
        # Bronze plinth collars
        _add_box(bm_bronze, (px - sx * 0.08, py, 1.39), (1.68, 1.40, 0.10), rot_euler=(0, 0, sx * 0.08), bevel_amt=0.02)

    objs.append(_bm_to_obj(bm_salt, "Arch_SaltPlinths", mats["salt"], smooth=False, box_uv_scale=0.35))

    # 2. Primary sculpted twisted sandstone arch spine
    steps = 38 if pass_num == 1 else 52
    spine_rings = []
    for i in range(steps + 1):
        t = i / float(steps)
        p, tan, side, nrm = _dune_arch_frame(t)
        # Wider sturdy piers tapering to sleek dramatic crest
        crown = math.sin(math.pi * t)
        rx = 0.72 - 0.22 * crown + 0.08 * math.cos(t * math.pi * 6.0)
        ry = 0.92 - 0.30 * crown
        twist_ang = (t - 0.5) * 1.45
        ring = []
        sides = 10 if pass_num == 1 else 12
        for s in range(sides):
            ang = twist_ang + s * 2.0 * math.pi / sides
            flute = 1.0 - 0.10 * abs(math.cos(ang * 3.0)) if pass_num >= 2 else 1.0
            off = side * (math.cos(ang) * rx * flute) + nrm * (math.sin(ang) * ry * flute)
            ring.append(p + off)
        spine_rings.append(ring)
    _add_loft(bm_sand, spine_rings, cap_start=True, cap_end=True, uv_v_scale=4.5)

    # Keystone crest rib & carved arch collar voussoirs
    n_ribs = 9 if pass_num == 1 else 15
    for k in range(1, n_ribs):
        t = 0.09 + 0.82 * (k / float(n_ribs))
        p, tan, side, nrm = _dune_arch_frame(t)
        crown = math.sin(math.pi * t)
        rx = (0.80 - 0.20 * crown) * (1.10 if k == n_ribs // 2 else 1.0)
        ry = (1.02 - 0.28 * crown) * (1.12 if k == n_ribs // 2 else 1.0)
        twist_ang = (t - 0.5) * 1.45
        r0, r1 = [], []
        for s in range(10):
            ang = twist_ang + s * 2.0 * math.pi / 10.0
            off = side * (math.cos(ang) * rx) + nrm * (math.sin(ang) * ry)
            r0.append(p - tan * 0.065 + off)
            r1.append(p + tan * 0.065 + off)
        _add_loft(bm_bronze, [r0, r1], cap_start=True, cap_end=True, uv_v_scale=0.5)

    objs.append(_bm_to_obj(bm_sand, "Arch_SandstoneSpine", mats["sandstone"], smooth=False, box_uv_scale=0.45))

    # 3. Intertwining liquefied amber-glass wave ribbons (dual helix flow!)
    bm_glass = bmesh.new()
    for strand in range(2):
        phase = strand * math.pi
        g_steps = 44 if pass_num == 1 else 60
        g_rings = []
        for i in range(g_steps + 1):
            t = 0.03 + 0.94 * (i / float(g_steps))
            p, tan, side, nrm = _dune_arch_frame(t)
            crown = math.sin(math.pi * t)
            orb_ang = phase + t * math.pi * 3.2
            orb_r_s = (0.86 - 0.22 * crown)
            orb_r_n = (0.98 - 0.24 * crown)
            c_off = side * (math.cos(orb_ang) * orb_r_s) + nrm * (math.sin(orb_ang) * orb_r_n)
            pc = p + c_off
            rad = 0.16 + 0.14 * crown + 0.05 * math.sin(t * 21.0 + strand * 2.0)
            ring = []
            for s in range(10):
                ang = s * 2.0 * math.pi / 10.0
                el = 1.45 if s % 2 == 0 else 1.0
                ring.append(pc + side * (math.cos(ang) * rad * el) + nrm * (math.sin(ang) * rad * 0.85))
            g_rings.append(ring)
        _add_loft(bm_glass, g_rings, cap_start=True, cap_end=True, uv_v_scale=3.8)

    # Molten amber glass crest fin & dripping liquefied stalactites along soffit
    drip_count = 7 if pass_num == 1 else 13
    for k in range(drip_count):
        t = 0.22 + 0.56 * (k / float(max(1, drip_count - 1)))
        p, tan, side, nrm = _dune_arch_frame(t)
        top_start = p - Vector((0, 0, 0.58)) + side * (math.sin(k * 2.1) * 0.28)
        d_len = 0.55 + 0.85 * math.sin(math.pi * k / float(max(1, drip_count - 1))) * (0.75 + 0.25 * math.cos(k * 3.1))
        d_rings = []
        for idx, (dz_f, r_f) in enumerate([(0.0, 0.16), (0.35, 0.09), (0.72, 0.055), (0.90, 0.105), (1.0, 0.015)]):
            ring = []
            for s in range(8):
                ang = s * 2.0 * math.pi / 8.0
                ring.append(top_start + Vector((math.cos(ang) * r_f, math.sin(ang) * r_f, -d_len * dz_f)))
            d_rings.append(ring)
        _add_loft(bm_glass, d_rings, cap_start=True, cap_end=True, uv_v_scale=1.2)

    # Upper windswept molten crest wave on Pass 2
    if pass_num >= 2:
        for side_s in (-1.0, 1.0):
            wave_rings = []
            for i in range(28):
                t = 0.18 + 0.64 * (i / 27.0)
                p, tan, side, nrm = _dune_arch_frame(t)
                env = math.sin(math.pi * i / 27.0)
                pc = p + nrm * (0.76 + 0.52 * env) + side * (side_s * 0.26 * env)
                rx = 0.07 + 0.12 * env
                ry = 0.18 + 0.42 * env
                ring = [
                    pc + side * (math.cos(s * math.pi / 4.0) * rx) + nrm * (math.sin(s * math.pi / 4.0) * ry)
                    for s in range(8)
                ]
                wave_rings.append(ring)
            _add_loft(bm_glass, wave_rings, cap_start=True, cap_end=True, uv_v_scale=2.2)

    objs.append(_bm_to_obj(bm_glass, "Arch_LiquefiedAmberGlass", mats["amber_glass"], smooth=True, box_uv_scale=0.5))

    # 4. Embedded glowing turquoise quartz veins & shoulder crystal bursts
    bm_tq = bmesh.new()
    for strand in (-1.0, 1.0):
        v_rings = []
        for i in range(38):
            t = 0.06 + 0.88 * (i / 37.0)
            p, tan, side, nrm = _dune_arch_frame(t)
            crown = math.sin(math.pi * t)
            twist_ang = (t - 0.5) * 1.45 + strand * math.pi * 0.5
            pc = p + side * (math.cos(twist_ang) * (0.72 - 0.22 * crown)) + nrm * (math.sin(twist_ang) * (0.90 - 0.28 * crown))
            vr = 0.075 + 0.03 * math.sin(t * 25.0)
            ring = [pc + side * (math.cos(s * math.pi / 3.0) * vr) + nrm * (math.sin(s * math.pi / 3.0) * vr) for s in range(6)]
            v_rings.append(ring)
        _add_loft(bm_tq, v_rings, cap_start=True, cap_end=True, uv_v_scale=4.0)

    # Bursting quartz clusters at both piers and arch shoulders
    cluster_anchors = [
        (0.08, 1.0, 1.35), (0.12, -1.0, 1.05), (0.24, 1.0, 0.92),
        (0.92, -1.0, 1.42), (0.88, 1.0, 1.08), (0.76, -1.0, 0.88),
        (0.50, 1.0, 1.00), (0.50, -1.0, 0.95),
    ]
    for t_c, s_dir, scale_c in cluster_anchors:
        p, tan, side, nrm = _dune_arch_frame(t_c)
        base = p + side * (s_dir * 0.52) + nrm * 0.22
        for j in range(3 if pass_num == 1 else 4):
            dvec = (side * s_dir * (0.65 + 0.25 * j) + nrm * (0.72 - 0.14 * j) + tan * ((j - 1) * 0.35)).normalized()
            _add_prism_hex(bm_tq, base, dvec, length=(0.75 + 0.32 * j) * scale_c, radius=0.14 * scale_c, rot_roll=j * 0.7)

    # 5. Hanging prism chimes suspended under the central soffit (rose-gold chains + turquoise bipyramids!)
    bm_rg = bmesh.new()
    chime_ts = [0.34, 0.42, 0.50, 0.58, 0.66] if pass_num == 1 else [0.30, 0.37, 0.44, 0.50, 0.56, 0.63, 0.70]
    for idx, t in enumerate(chime_ts):
        p, tan, side, nrm = _dune_arch_frame(t)
        hook = p - Vector((0, 0, 0.56)) + side * (0.24 * math.sin(idx * 2.2))
        chain_len = 1.15 + 1.05 * math.sin(math.pi * (idx + 0.5) / float(len(chime_ts)))
        # Hook collar + thin chain rod
        _add_box(bm_rg, hook, (0.12, 0.12, 0.14), bevel_amt=0.02)
        _add_box(bm_rg, hook - Vector((0, 0, chain_len * 0.5)), (0.032, 0.032, chain_len))
        # Faceted hanging prism crystal
        chime_ctr = hook - Vector((0, 0, chain_len + 0.38))
        _add_bipyramid(bm_tq, chime_ctr, half_h=0.46 if idx % 2 == 0 else 0.36, radius=0.14 if idx % 2 == 0 else 0.11,
                       sides=6, rot_euler=(0, 0, idx * 0.55))
        # Rose-gold bezel ring around chime waist
        if pass_num >= 2:
            ring_r = 0.20 if idx % 2 == 0 else 0.16
            _add_halo_ring(bm_rg, chime_ctr, major_r=ring_r, radial_w=0.025, height_h=0.028, rot_euler=(0, 0, idx * 0.55), segs=24)

    # Central hovering solar prism medallion in Pass 2 (double concentric continuous rose-gold astrolabe halos!)
    if pass_num >= 2:
        p_mid, _, side_m, nrm_m = _dune_arch_frame(0.50)
        med_ctr = Vector((p_mid.x, p_mid.y, 4.95))
        _add_halo_ring(bm_rg, med_ctr, major_r=1.18, radial_w=0.048, height_h=0.055, rot_euler=(math.pi * 0.5, 0.0, 0.0), segs=48)
        _add_halo_ring(bm_rg, med_ctr, major_r=0.84, radial_w=0.032, height_h=0.036, rot_euler=(math.pi * 0.5, 0.25, 0.45), segs=40)
        _add_bipyramid(bm_tq, med_ctr, half_h=0.72, radius=0.28, sides=8)
        # Subtle gilded crest finial atop the arch
        p_apex, _, side_a, nrm_a = _dune_arch_frame(0.54)
        fin_base = p_apex + Vector((0, 0, 0.72))
        _add_bipyramid(bm_tq, fin_base + Vector((0, 0, 0.65)), half_h=0.62, radius=0.20, sides=6)
        _add_halo_ring(bm_rg, fin_base + Vector((0, 0, 0.65)), major_r=0.42, radial_w=0.028, height_h=0.032, rot_euler=(math.pi * 0.5, 0.0, 0.0), segs=32)

    objs.append(_bm_to_obj(bm_bronze, "Arch_BronzeTrim", mats["bronze"], smooth=False, box_uv_scale=0.65))
    objs.append(_bm_to_obj(bm_rg, "Arch_RoseGoldChimes", mats["rose_gold"], smooth=True, box_uv_scale=0.8))
    objs.append(_bm_to_obj(bm_tq, "Arch_TurquoiseQuartz", mats["tq_quartz"], smooth=False, box_uv_scale=0.75))

    return objs


# ==============================================================================
# Custom Asset 2: mv_custom_whispering_quartz_cluster (~6.5m)
# Crystalline turquoise & rose-gold whispering quartz obelisk formation anchored
# in cracked white salt flat, glowing harmonic runes & floating prism shards.
# ==============================================================================

def build_whispering_quartz_cluster(mats, pass_num=1):
    import bmesh
    from mathutils import Vector

    objs = []
    bm_salt = bmesh.new()
    bm_tq = bmesh.new()
    bm_rq = bmesh.new()
    bm_rg = bmesh.new()
    bm_rune = bmesh.new()
    bm_sand = bmesh.new()

    # 1. Multi-plate cracked white salt flat base slab with recessed turquoise brine seams
    plates = [
        (0.0, 0.0, 2.55, 0.34, 0.0, 0.15),
        (-1.15, 0.65, 1.35, 0.26, 0.06, 0.42),
        (1.22, -0.58, 1.42, 0.28, 0.05, 0.88),
        (0.45, 1.25, 1.15, 0.24, 0.04, 1.12),
        (-0.85, -1.10, 1.22, 0.25, 0.03, 0.55),
    ]
    for px, py, rad, h, z0, rot in plates:
        r0, r1 = [], []
        n_s = 7
        for s in range(n_s):
            ang = rot + s * 2.0 * math.pi / n_s
            jit = 1.0 + 0.16 * math.sin(s * 2.6 + rot)
            r0.append(Vector((px + math.cos(ang) * rad * jit, py + math.sin(ang) * rad * jit, z0)))
            r1.append(Vector((px + math.cos(ang) * rad * jit * 0.90, py + math.sin(ang) * rad * jit * 0.90, z0 + h)))
        _add_loft(bm_salt, [r0, r1], cap_start=True, cap_end=True, uv_v_scale=0.5)

    # Low sculpted turquoise brine fissure glow plane tucked inside base seams
    brine_r0, brine_r1 = [], []
    for s in range(12):
        ang = s * 2.0 * math.pi / 12.0
        brine_r0.append(Vector((math.cos(ang) * 2.22, math.sin(ang) * 2.22, 0.06)))
        brine_r1.append(Vector((math.cos(ang) * 2.15, math.sin(ang) * 2.15, 0.19)))
    _add_loft(bm_tq, [brine_r0, brine_r1], cap_start=True, cap_end=True)

    # Gilded sandstone stepped collar plinth at center
    _add_box(bm_sand, (0, 0, 0.44), (2.25, 2.25, 0.28), rot_euler=(0, 0, math.pi * 0.25), bevel_amt=0.05)
    _add_box(bm_sand, (0, 0, 0.56), (1.85, 1.85, 0.22), rot_euler=(0, 0, 0), bevel_amt=0.04)

    # 2. Central monumental whispering turquoise quartz obelisk
    _add_prism_hex(bm_tq, (0, 0, 0.48), (0.04, 0.02, 1.0), length=5.95, radius=0.82, sides=6,
                   tip_ratio=0.26, base_flare=1.18, skew=0.14, rot_roll=0.22)

    # Recessed/raised glowing harmonic rune bands wrapping the central obelisk
    rune_zs = [1.55, 2.65, 3.75] if pass_num == 1 else [1.35, 2.25, 3.15, 4.05]
    for idx, rz in enumerate(rune_zs):
        scale_t = 1.0 - (rz - 0.5) / 6.2 * 0.22
        rad = 0.85 * scale_t
        h_band = 0.22 if idx % 2 == 0 else 0.16
        r0, r1 = [], []
        for s in range(6):
            ang = 0.22 + s * 2.0 * math.pi / 6.0
            facet_var = 1.0 + 0.09 * math.sin(s * 2.3 + 0.22)
            ox = 0.04 * (rz - 0.48) + 0.14 * ((rz - 0.48) / 5.95)
            oy = 0.02 * (rz - 0.48)
            r0.append(Vector((ox + math.cos(ang) * rad * facet_var, oy + math.sin(ang) * rad * facet_var, rz - h_band * 0.5)))
            r1.append(Vector((ox + math.cos(ang) * rad * facet_var, oy + math.sin(ang) * rad * facet_var, rz + h_band * 0.5)))
        _add_loft(bm_rune, [r0, r1], cap_start=False, cap_end=False, uv_v_scale=1.0)
        # Rose-gold bezel trim ribs bracketing each rune band
        for dz in (-h_band * 0.58, h_band * 0.58):
            tr0, tr1 = [], []
            for s in range(6):
                ang = 0.22 + s * 2.0 * math.pi / 6.0
                fv = (1.0 + 0.09 * math.sin(s * 2.3 + 0.22)) * 1.04
                ox = 0.04 * (rz - 0.48) + 0.14 * ((rz - 0.48) / 5.95)
                oy = 0.02 * (rz - 0.48)
                tr0.append(Vector((ox + math.cos(ang) * rad * fv, oy + math.sin(ang) * rad * fv, rz + dz - 0.032)))
                tr1.append(Vector((ox + math.cos(ang) * rad * fv, oy + math.sin(ang) * rad * fv, rz + dz + 0.032)))
            _add_loft(bm_rg, [tr0, tr1], cap_start=True, cap_end=True)

    # 3. Ring of sculpted tilted secondary turquoise & rose-gold quartz spires
    spires = [
        (0.0,  1.05, 3.85, 0.42, 0.36, "rq"),
        (1.05, 1.12, 3.15, 0.38, 0.44, "tq"),
        (2.12, 1.08, 4.10, 0.46, 0.32, "tq"),
        (3.18, 1.18, 2.85, 0.34, 0.48, "rq"),
        (4.24, 1.10, 3.55, 0.40, 0.38, "tq"),
        (5.26, 1.14, 2.65, 0.32, 0.52, "rq"),
    ]
    if pass_num >= 2:
        spires += [
            (0.55, 1.55, 1.95, 0.26, 0.62, "tq"),
            (1.62, 1.62, 1.65, 0.23, 0.58, "rq"),
            (2.70, 1.58, 2.10, 0.28, 0.64, "rq"),
            (3.75, 1.60, 1.75, 0.24, 0.56, "tq"),
            (4.82, 1.56, 1.88, 0.25, 0.60, "rq"),
            (5.78, 1.62, 1.55, 0.22, 0.66, "tq"),
        ]

    for ang, r_off, length, rad, tilt, kind in spires:
        base = Vector((math.cos(ang) * r_off, math.sin(ang) * r_off, 0.26))
        dvec = Vector((math.cos(ang) * math.sin(tilt), math.sin(ang) * math.sin(tilt), math.cos(tilt))).normalized()
        target_bm = bm_rq if kind == "rq" else bm_tq
        _add_prism_hex(target_bm, base, dvec, length=length, radius=rad, sides=6, tip_ratio=0.30, skew=0.08, rot_roll=ang * 0.7)

    # 4. Rose-gold ceremonial cradle ring & angled clamping buttresses
    for s in range(6):
        ang = s * math.pi / 3.0 + 0.26
        butt_pos = Vector((math.cos(ang) * 1.18, math.sin(ang) * 1.18, 0.92))
        _add_box(bm_rg, butt_pos, (0.20, 0.34, 1.48), rot_euler=(0, -0.32, ang), bevel_amt=0.025)
        # Small glowing jewel rivet at knee
        _add_bipyramid(bm_rune, Vector((math.cos(ang) * 1.28, math.sin(ang) * 1.28, 1.32)),
                       half_h=0.14, radius=0.08, sides=6, rot_euler=(0, 0, ang))

    # 5. Tilted continuous rose-gold harmonic astrolabe halo rings & orbiting floating prism shards
    halos = [(3.45, 1.68, 0.28, 0.14)] if pass_num == 1 else [
        (3.15, 1.76, 0.30, 0.16),
        (4.20, 1.38, -0.36, -0.22),
        (2.15, 2.08, 0.14, -0.18),
    ]
    for idx_h, (hz, hrad, rx, ry) in enumerate(halos):
        ctr = Vector((0.08, 0.03, hz))
        _add_halo_ring(bm_rg, ctr, major_r=hrad, radial_w=0.045 if idx_h < 2 else 0.032,
                       height_h=0.052 if idx_h < 2 else 0.038, rot_euler=(rx, ry, 0.0), segs=48)

    shard_count = 5 if pass_num == 1 else 9
    for k in range(shard_count):
        ang = k * 2.0 * math.pi / shard_count + 0.35
        r_orb = 1.68 + 0.40 * math.sin(k * 1.9)
        sz_h = 2.55 + 2.35 * ((k % 3) / 2.0) + 0.30 * math.cos(k * 2.3)
        pos = Vector((math.cos(ang) * r_orb, math.sin(ang) * r_orb, sz_h))
        target_bm = bm_tq if k % 2 == 0 else bm_rq
        _add_bipyramid(target_bm, pos, half_h=0.38 + 0.16 * (k % 2), radius=0.12 + 0.04 * (k % 3),
                       sides=6, rot_euler=(0.24 * math.sin(k), 0.28 * math.cos(k), ang))
        if pass_num >= 2 and k % 3 == 0:
            _add_halo_ring(bm_rg, pos, major_r=0.22, radial_w=0.022, height_h=0.026,
                           rot_euler=(0.35, -0.25, ang), segs=24)

    objs.append(_bm_to_obj(bm_salt, "Quartz_SaltBase", mats["salt"], smooth=False, box_uv_scale=0.35))
    objs.append(_bm_to_obj(bm_sand, "Quartz_SandstoneCollar", mats["sandstone"], smooth=False, box_uv_scale=0.5))
    objs.append(_bm_to_obj(bm_tq, "Quartz_TurquoiseSpires", mats["tq_quartz"], smooth=False, box_uv_scale=0.55))
    objs.append(_bm_to_obj(bm_rq, "Quartz_RoseGoldSpires", mats["rose_quartz"], smooth=False, box_uv_scale=0.55))
    objs.append(_bm_to_obj(bm_rg, "Quartz_RoseGoldFrames", mats["rose_gold"], smooth=True, box_uv_scale=0.75))
    objs.append(_bm_to_obj(bm_rune, "Quartz_HarmonicRunes", mats["rune_band"], smooth=False, box_uv_scale=0.9))

    return objs


# ==============================================================================
# Cycles CPU Custom Hero Comparison Renders (Pass 1 & Pass 2)
# ==============================================================================

def render_custom_pair(out_png, pass_label):
    import bpy
    from mathutils import Vector
    from PIL import Image, ImageDraw, ImageFont

    os.makedirs(ARTIFACT_DIR, exist_ok=True)
    tmp_paths = []
    specs = [
        ("mv_custom_liquefied_glass_dune_arch", "Liquefied Glass Dune Arch (9.0m)",  (0.68, -1.28, 0.30)),
        ("mv_custom_whispering_quartz_cluster", "Whispering Quartz Cluster (6.5m)",  (0.84, -1.24, 0.36)),
    ]

    for cid, title, cam_dir in specs:
        bpy.ops.wm.read_factory_settings(use_empty=True)
        scene = bpy.context.scene
        scene.render.engine = "CYCLES"
        scene.cycles.device = "CPU"
        scene.cycles.samples = 24 if "PASS 2" in pass_label else 16
        scene.cycles.use_denoising = False
        scene.cycles.max_bounces = 3
        scene.cycles.diffuse_bounces = 2
        scene.cycles.glossy_bounces = 2
        scene.render.resolution_x = 800
        scene.render.resolution_y = 540
        scene.render.image_settings.file_format = "PNG"
        scene.view_settings.view_transform = "Filmic"
        scene.view_settings.look = "Medium High Contrast"
        scene.view_settings.exposure = 0.25

        # Golden-hour mirage sky ambient (warm horizon, cool teal zenith)
        world = bpy.data.worlds.new("MirageStudio")
        scene.world = world
        world.use_nodes = True
        bg = world.node_tree.nodes.get("Background")
        bg.inputs["Color"].default_value = (0.09, 0.14, 0.19, 1.0)
        bg.inputs["Strength"].default_value = 0.90

        k = bpy.data.lights.new("Key", "SUN")
        k.energy = 4.4; k.color = (1.0, 0.90, 0.72); k.angle = math.radians(2.8)
        ko = bpy.data.objects.new("Key", k); scene.collection.objects.link(ko)
        ko.rotation_euler = (math.radians(52), math.radians(10), math.radians(36))

        f = bpy.data.lights.new("Fill", "AREA")
        f.energy = 300.0; f.size = 7.0; f.color = (0.48, 0.88, 0.94)
        fo = bpy.data.objects.new("Fill", f); scene.collection.objects.link(fo)
        fo.location = (-8.5, -7.0, 5.8)
        fo.rotation_euler = (Vector((0, 0, 2.8)) - fo.location).to_track_quat("-Z", "Y").to_euler()

        r = bpy.data.lights.new("Rim", "AREA")
        r.energy = 420.0; r.size = 6.0; r.color = (1.0, 0.72, 0.44)
        ro = bpy.data.objects.new("Rim", r); scene.collection.objects.link(ro)
        ro.location = (6.0, 8.5, 6.5)
        ro.rotation_euler = (Vector((0, 0, 3.0)) - ro.location).to_track_quat("-Z", "Y").to_euler()

        # Mirrored desert salt flat ground disk
        bpy.ops.mesh.primitive_circle_add(vertices=64, radius=26.0, fill_type="NGON", location=(0, 0, 0))
        gnd = bpy.context.active_object
        gm = bpy.data.materials.new("MirageGround")
        gm.use_nodes = True
        gb = gm.node_tree.nodes.get("Principled BSDF")
        gb.inputs["Base Color"].default_value = (0.10, 0.13, 0.17, 1.0)
        gb.inputs["Roughness"].default_value = 0.22
        if "Metallic" in gb.inputs:
            gb.inputs["Metallic"].default_value = 0.28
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
                if any(k in ln for k in ("turquoise", "rosequartz", "rune", "amber")):
                    if "Emission Strength" in bsdf.inputs:
                        bsdf.inputs["Emission Strength"].default_value = 3.2 if "rune" in ln else (2.4 if "turquoise" in ln else 1.5)
                    if em_sock and not em_sock.is_linked and bsdf.inputs["Base Color"].is_linked:
                        src = bsdf.inputs["Base Color"].links[0].from_socket
                        m.node_tree.links.new(src, em_sock)
                if "rosegold" in ln or "bronze" in ln:
                    bsdf.inputs["Roughness"].default_value = 0.22
                    bsdf.inputs["Metallic"].default_value = 0.92
                elif "amber" in ln:
                    bsdf.inputs["Roughness"].default_value = 0.08
                    if "Coat Weight" in bsdf.inputs:
                        bsdf.inputs["Coat Weight"].default_value = 0.95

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
        dv = Vector(cam_dir).normalized() * (radius * 2.95)
        aim = Vector((center.x, center.y, center.z + (0.18 if "quartz" in cid else 0.05)))
        co.location = aim + dv
        co.rotation_euler = (aim - co.location).to_track_quat("-Z", "Y").to_euler()
        cd.clip_start = 0.05; cd.clip_end = 250.0

        tp = f"/tmp/p5_custom_{cid}.png"
        scene.render.filepath = tp
        bpy.ops.render.render(write_still=True)
        tmp_paths.append((title, tp))

    canvas = Image.new("RGB", (1600, 600), (14, 16, 22))
    draw = ImageDraw.Draw(canvas)
    try:
        font_h = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 22)
        font_s = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 15)
    except Exception:
        font_h = font_s = ImageFont.load_default()

    draw.text((22, 16), f"PHASE 5 (MIRAGEM DE VIDRO) CUSTOM HERO SCULPTS — {pass_label} | Cycles CPU", fill=(255, 214, 134), font=font_h)
    for i, (title, tp) in enumerate(tmp_paths):
        im = Image.open(tp).convert("RGB").resize((800, 540), Image.LANCZOS)
        x = i * 800
        canvas.paste(im, (x, 60))
        draw.rectangle([x, 60, x + 799, 92], fill=(16, 20, 26))
        draw.rectangle([x, 60, x + 6, 92], fill=(255, 186, 84) if i == 0 else (92, 238, 228))
        draw.text((x + 16, 68), title, fill=(246, 248, 252), font=font_s)
        draw.rectangle([x, 60, x + 799, 599], outline=(58, 66, 78), width=1)
    canvas.save(out_png, "PNG", optimize=True)
    print(f"SAVED {out_png} ({canvas.size[0]}x{canvas.size[1]}, {os.path.getsize(out_png)/1e6:.2f} MB)", flush=True)


# ==============================================================================
# Drive Asset Conversion (12 Drive assets -> Unity-ready FBXs + PBR PNGs)
# ==============================================================================

def _find_raw_model(cid):
    d = os.path.join(RAW_DIR, cid)
    if not os.path.isdir(d):
        return None
    cands = []
    for fn in os.listdir(d):
        if fn.lower().endswith((".glb", ".gltf", ".fbx", ".obj")):
            full = os.path.join(d, fn)
            cands.append((os.path.getsize(full), full))
    if not cands:
        return None
    cands.sort(reverse=True)
    return cands[0][1]


def _curate_palm_pack_cluster(bpy):
    """Select 3 cohesive realistic palms from the 26-tree pack grid and compose a lush oasis trio."""
    from mathutils import Matrix, Vector

    picked = [
        ("M_Palm_P2_16", Vector((0.0, 0.0, 0.0)),   1.00, 0.0),
        ("M_Palm_P2_13", Vector((4.2, -2.5, 0.0)),  0.80, 1.35),
        ("M_Palm_P2_17", Vector((-3.8, 2.2, 0.0)),  0.70, 2.65),
    ]
    kept_objs = []
    all_objs = list(bpy.context.scene.objects)
    for prefix, target_xy, sc, rot_z in picked:
        group = [o for o in all_objs if o.type == "MESH" and o.name.startswith(prefix + "_")]
        if not group:
            continue
        # Detach from parent keeping world matrix
        for o in group:
            wm = o.matrix_world.copy()
            o.parent = None
            o.matrix_world = wm
        # Compute group pivot at bottom center
        min_v = Vector((1e9, 1e9, 1e9))
        max_v = Vector((-1e9, -1e9, -1e9))
        for o in group:
            for c in o.bound_box:
                wc = o.matrix_world @ Vector(c)
                min_v.x = min(min_v.x, wc.x); min_v.y = min(min_v.y, wc.y); min_v.z = min(min_v.z, wc.z)
                max_v.x = max(max_v.x, wc.x); max_v.y = max(max_v.y, wc.y); max_v.z = max(max_v.z, wc.z)
        # Anchor trunk base horizontally
        trunk = next((o for o in group if "Trunk" in o.name), group[0])
        txs = [(trunk.matrix_world @ Vector(c)).x for c in trunk.bound_box]
        tys = [(trunk.matrix_world @ Vector(c)).y for c in trunk.bound_box]
        pivot = Vector(((min(txs) + max(txs)) * 0.5, (min(tys) + max(tys)) * 0.5, min_v.z))
        xform = Matrix.Translation(target_xy) @ Matrix.Rotation(rot_z, 4, "Z") @ Matrix.Scale(sc, 4) @ Matrix.Translation(-pivot)
        for o in group:
            o.matrix_world = xform @ o.matrix_world
            kept_objs.append(o)

    for o in list(bpy.context.scene.objects):
        if o not in kept_objs:
            bpy.data.objects.remove(o, do_unlink=True)
    return kept_objs


def convert_drive_assets(fbx_tpl, tex_tpl):
    import bpy
    from mathutils import Matrix, Vector
    from PIL import Image

    def pil_from_blender_image(img, tag):
        tmp = f"/tmp/_p5_img_{tag}.png"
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

    def extract_relink(cid, tex_max, is_foliage, used_mats):
        exported = []
        used = set()
        img_cache = {}
        mats = [m for m in used_mats if m and m.use_nodes and m.node_tree]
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
                                mat.alpha_threshold = 0.42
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
    for cid, dname, cat, target_tris, tex_max, is_foliage, nom_h, force_scale in DRIVE_ASSETS:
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

        if cid == "mv_palm_pack":
            meshes = _curate_palm_pack_cluster(bpy)
        else:
            meshes = [o for o in bpy.context.scene.objects if o.type == "MESH" and len(o.data.vertices) > 0]
        if not meshes:
            raise RuntimeError(f"No meshes in {cid}")

        used_mats = []
        seen_mat = set()
        for o in meshes:
            for m in o.data.materials:
                if m and m.name not in seen_mat:
                    seen_mat.add(m.name)
                    used_mats.append(m)

        exported_tex = extract_relink(cid, tex_max, is_foliage, used_mats)

        bpy.ops.object.select_all(action="DESELECT")
        for o in meshes:
            wm = o.matrix_world.copy()
            o.parent = None
            o.matrix_world = wm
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

        scale = 1.0
        if force_scale or max_dim < 0.15 or max_dim > 45.0:
            ref = dz if dz > max_dim * 0.25 else max_dim
            scale = max(0.3, nom_h) / max(ref, 1e-4)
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

        write_fbx_meta(fbx_out, fbx_tpl, f"Models/EnvironmentKit/Phase5/{cid}.fbx")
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
# Full 15-Asset Cycles CPU Contact Sheet (5x3 grid)
# ==============================================================================

def render_contact_sheet():
    import bpy
    from mathutils import Vector
    from PIL import Image, ImageDraw, ImageFont

    os.makedirs(TILES_DIR, exist_ok=True)
    os.makedirs(ARTIFACT_DIR, exist_ok=True)

    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = 10
    scene.cycles.use_denoising = False
    scene.cycles.max_bounces = 2
    scene.cycles.diffuse_bounces = 1
    scene.cycles.glossy_bounces = 1
    scene.render.resolution_x = 320
    scene.render.resolution_y = 320
    scene.render.image_settings.file_format = "PNG"
    scene.view_settings.view_transform = "Filmic"
    scene.view_settings.look = "Medium High Contrast"
    scene.view_settings.exposure = 0.30

    world = bpy.data.worlds.new("MVStudio")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    bg.inputs["Color"].default_value = (0.10, 0.14, 0.18, 1.0)
    bg.inputs["Strength"].default_value = 0.95

    k = bpy.data.lights.new("Key", "SUN")
    k.energy = 3.8; k.color = (1.0, 0.92, 0.78); k.angle = math.radians(4.0)
    ko = bpy.data.objects.new("Key", k); scene.collection.objects.link(ko)
    ko.rotation_euler = (math.radians(50), math.radians(10), math.radians(38))

    fl = bpy.data.lights.new("Fill", "SUN")
    fl.energy = 1.5; fl.color = (0.56, 0.88, 0.95); fl.angle = math.radians(16.0)
    fo = bpy.data.objects.new("Fill", fl); scene.collection.objects.link(fo)
    fo.rotation_euler = (math.radians(65), 0, math.radians(-140))

    bpy.ops.mesh.primitive_circle_add(vertices=48, radius=10.0, fill_type="NGON", location=(0, 0, 0))
    ground = bpy.context.active_object
    gm = bpy.data.materials.new("Gnd")
    gm.use_nodes = True
    gb = gm.node_tree.nodes.get("Principled BSDF")
    gb.inputs["Base Color"].default_value = (0.18, 0.17, 0.16, 1.0)
    gb.inputs["Roughness"].default_value = 0.78
    ground.data.materials.append(gm)

    cd = bpy.data.cameras.new("TileCam")
    cd.lens = 44
    co = bpy.data.objects.new("TileCam", cd); scene.collection.objects.link(co)
    scene.camera = co
    keep = {ko, fo, ground, co}

    tiles = []
    for idx, (cid, cat, is_custom, is_reuse) in enumerate(ALL_CATALOG_VISUALS, 1):
        folder = PHASE1_MODELS if is_reuse else OUT_MODELS
        fbx_path = os.path.join(folder, f"{cid}.fbx")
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
                        if any(t in ln for t in ("turquoise", "rosequartz", "rune", "amber", "crystal", "quartz", "emit", "glow", "mirror")):
                            em = bsdf.inputs.get("Emission Color") or bsdf.inputs.get("Emission")
                            if em and not em.is_linked and bsdf.inputs["Base Color"].is_linked:
                                m.node_tree.links.new(bsdf.inputs["Base Color"].links[0].from_socket, em)
                            if "Emission Strength" in bsdf.inputs and bsdf.inputs["Emission Strength"].default_value < 0.8:
                                bsdf.inputs["Emission Strength"].default_value = 1.6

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
        cp = center + Vector((dist * 0.72, -dist * 0.82, dist * 0.44))
        co.location = cp
        co.rotation_euler = (center - cp).to_track_quat("-Z", "Y").to_euler()
        cd.clip_start = max(0.01, radius * 0.01)
        cd.clip_end = max(200.0, radius * 40.0)

        tp = os.path.join(TILES_DIR, f"{cid}.png")
        scene.render.filepath = tp
        bpy.ops.render.render(write_still=True)
        print(f"  [{idx:02d}/{len(ALL_CATALOG_VISUALS)}] rendered {cid} ({polys:,} tris, {os.path.getsize(fbx_path)/1024:.0f} KB)", flush=True)
        tiles.append((cid, cat, is_custom, is_reuse, tp, polys, os.path.getsize(fbx_path)))

    cols, rows = 5, 3
    tw, th, hdr = 320, 320, 56
    sheet = Image.new("RGB", (cols * tw, rows * th + hdr), (12, 15, 22))
    draw = ImageDraw.Draw(sheet)
    try:
        font_lg = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 22)
        font_sm = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 12)
        font_xs = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf", 11)
    except Exception:
        font_lg = font_sm = font_xs = ImageFont.load_default()

    draw.text((20, 16), f"PHASE 5 (MIRAGEM DE VIDRO) KIT — {len(tiles)}/15 FBX (12 Drive + 2 Custom AAA + 1 P1 Reuse) | Cycles CPU",
              fill=(255, 214, 134), font=font_lg)

    for i, (cid, cat, is_custom, is_reuse, tp, polys, fbytes) in enumerate(tiles):
        x = (i % cols) * tw
        y = hdr + (i // cols) * th
        im = Image.open(tp).convert("RGB").resize((tw, th), Image.LANCZOS)
        sheet.paste(im, (x, y))
        cc = CATEGORY_COLORS.get(cat, (180, 180, 180))
        draw.rectangle([x, y, x + tw - 1, y + 22], fill=(12, 15, 20))
        draw.rectangle([x, y, x + 5, y + 22], fill=cc)
        suffix = " *CUSTOM" if is_custom else (" [P1]" if is_reuse else "")
        draw.text((x + 10, y + 4), (cid + suffix)[:32], fill=(246, 248, 252), font=font_sm)
        tag = f"{cat} | {polys/1000.0:.1f}k tri | {fbytes/1024:.0f} KB"
        draw.rectangle([x, y + th - 19, x + tw - 1, y + th - 1], fill=(12, 15, 20))
        draw.text((x + 8, y + th - 16), tag, fill=cc, font=font_xs)
        draw.rectangle([x, y, x + tw - 1, y + th - 1], outline=(48, 56, 68), width=1)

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
    ensure_folder_meta(OUT_MODELS, "Models/EnvironmentKit/Phase5")
    ensure_folder_meta(os.path.dirname(OUT_TEXTURES), "Textures/EnvironmentKit")
    ensure_folder_meta(OUT_TEXTURES, "Textures/EnvironmentKit/Phase5")
    fbx_tpl, tex_tpl = load_meta_templates()

    if step == "convert_drive":
        convert_drive_assets(fbx_tpl, tex_tpl)
    elif step == "custom_pass1":
        import bpy
        tex_paths = load_or_generate_custom_pbr_textures(tex_tpl)
        bpy.ops.wm.read_factory_settings(use_empty=True)
        mats = _build_material_library(tex_paths, pass_num=1)
        objs = build_liquefied_glass_dune_arch(mats, pass_num=1)
        _finalize_and_export(objs, "mv_custom_liquefied_glass_dune_arch", 9.0, fbx_tpl)

        bpy.ops.wm.read_factory_settings(use_empty=True)
        mats = _build_material_library(tex_paths, pass_num=1)
        objs = build_whispering_quartz_cluster(mats, pass_num=1)
        _finalize_and_export(objs, "mv_custom_whispering_quartz_cluster", 6.5, fbx_tpl)
        render_custom_pair(PASS1_IMG, "PASS 1")
    elif step == "custom_pass2":
        import bpy
        tex_paths = load_or_generate_custom_pbr_textures(tex_tpl)
        bpy.ops.wm.read_factory_settings(use_empty=True)
        mats = _build_material_library(tex_paths, pass_num=2)
        objs = build_liquefied_glass_dune_arch(mats, pass_num=2)
        _finalize_and_export(objs, "mv_custom_liquefied_glass_dune_arch", 9.0, fbx_tpl)

        bpy.ops.wm.read_factory_settings(use_empty=True)
        mats = _build_material_library(tex_paths, pass_num=2)
        objs = build_whispering_quartz_cluster(mats, pass_num=2)
        _finalize_and_export(objs, "mv_custom_whispering_quartz_cluster", 6.5, fbx_tpl)
        render_custom_pair(PASS2_IMG, "PASS 2 (AAA REFINED)")
    elif step == "contact_sheet":
        render_contact_sheet()
    else:
        raise ValueError(f"Unknown step: {step}")


if __name__ == "__main__":
    main()
