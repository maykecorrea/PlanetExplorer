#!/usr/bin/env python3
"""
Blender 4.0.2 headless pipeline for Phase 6 (Selva Venenosa de Vyr) Environment Kit:
  - 14 Google Drive assets (2 Master v5 BossArena FBXs + 6 Phase 1 vy_* FBXs +
    6 Tropical/Jungle Drive assets including decoded Draco/WebP GLBs)
    -> Unity-ready FBXs (< 2.5 MB, grounded at Y=0) + external PBR textures
  - 2 custom Blender-sculpted AAA hero assets (mandatory Pass 1 -> critique -> Pass 2):
      1. vy_custom_stained_glass_nursery_egg (6.0 m tall)
      2. vy_custom_canopy_root_bridge_span   (12.0 m arch span, ~5.8 m tall)
  - Procedural 1K PBR PNG textures (albedo / normal / URP metallic-gloss / emissive)
  - Deterministic MD5 Unity .meta files + full global GUID collision audit
  - Cycles CPU comparison renders (phase6_custom_pass1.png, phase6_custom_pass2.png)
    and full 16-asset contact sheet (phase6_kit_contact_sheet.png)

Usage:
  env -u PYTHONPATH -u PYTHONHOME /usr/bin/blender --background --python BlenderSource/Scripts/build_phase6_selvavyr_kit.py -- --step=convert_drive
  env -u PYTHONPATH -u PYTHONHOME /usr/bin/blender --background --python BlenderSource/Scripts/build_phase6_selvavyr_kit.py -- --step=custom_pass1
  env -u PYTHONPATH -u PYTHONHOME /usr/bin/blender --background --python BlenderSource/Scripts/build_phase6_selvavyr_kit.py -- --step=custom_pass2
  env -u PYTHONPATH -u PYTHONHOME /usr/bin/blender --background --python BlenderSource/Scripts/build_phase6_selvavyr_kit.py -- --step=contact_sheet
  python3 BlenderSource/Scripts/build_phase6_selvavyr_kit.py -- --step=verify
"""

import hashlib
import json
import math
import os
import re
import sys

REPO_ROOT = "/home/antigravity/maykecorrea/PlanetExplorer"
OUT_MODELS = os.path.join(REPO_ROOT, "Game/Assets/Resources/Models/EnvironmentKit/Phase6")
OUT_TEXTURES = os.path.join(REPO_ROOT, "Game/Assets/Resources/Textures/EnvironmentKit/Phase6")
ASSETS_ROOT = os.path.join(REPO_ROOT, "Game/Assets")

RAW_DIR = "/tmp/p6_drive_raw"
TILES_DIR = "/tmp/p6_contact_tiles"
REPORT_PATH = "/tmp/p6_conversion_report.json"

ARTIFACT_DIR = "/home/antigravity/.gemini/jetski/brain/v1/default/jetski_remote_agents_3p_devbox/983b108c-e908-451b-a069-fa2ba65ec636"
PASS1_IMG = os.path.join(ARTIFACT_DIR, "phase6_custom_pass1.png")
PASS2_IMG = os.path.join(ARTIFACT_DIR, "phase6_custom_pass2.png")
CONTACT_SHEET_PATH = os.path.join(ARTIFACT_DIR, "phase6_kit_contact_sheet.png")

MAX_FBX_BYTES = int(2.40 * 1024 * 1024)
MAX_CUSTOM_FBX_BYTES = int(1.92 * 1024 * 1024)
MAX_PNG_TEX_BYTES = int(1.85 * 1024 * 1024)

# (id, source_name, category, target_tris, tex_max, is_foliage, scale_mode, target_dim)
# scale_mode: "keep" | "height" | "max_dim"
DRIVE_ASSETS = [
    ("vy_boss_alchemist_dredge_rig", "vy_boss_alchemist_dredge_rig", "BossArena",   22000, 1024, False, "keep",    6.8),
    ("vy_boss_mother_canopy_hearth", "vy_boss_mother_canopy_hearth", "BossArena",   22000, 1024, False, "keep",    8.9),
    ("vy_venom_waterfall_a",         "vy_venom_waterfall_a",         "WaterBridge", 20000, 1024, False, "keep",    6.9),
    ("vy_cave_root_tunnel",          "vy_cave_root_tunnel",          "RockCliff",   20000, 1024, False, "keep",    6.0),
    ("vy_crystal_amber_sap",         "vy_crystal_amber_sap",         "Crystal",     18000, 1024, False, "keep",    5.2),
    ("vy_flower_spore_lantern",      "vy_flower_spore_lantern",      "Flora",       14000, 1024, True,  "keep",    3.0),
    ("vy_grass_jungle_fern",         "vy_grass_jungle_fern",         "Flora",       14000, 1024, True,  "keep",    2.0),
    ("vy_mushroom_shelf_cluster",    "vy_mushroom_shelf_cluster",    "Flora",       16000, 1024, False, "keep",    3.5),
    ("vy_aetheris_feathertree",      "Aetheris_Alien_Feathertree",   "Tree",        22000, 1024, True,  "height", 11.0),
    ("vy_tropical_plants_pack",      "Tropical_Plants_Pack_M02P",    "Flora",       24000, 1024, True,  "keep",    7.3),
    ("vy_rock_boulder_mossy",        "env_rock_boulder_mossy",       "RockCliff",   16000, 1024, False, "keep",    2.3),
    ("vy_moss_01",                   "Moss_01",                      "Flora",       12000, 1024, True,  "height",  0.45),
    ("vy_flower_cluster_bio",        "env_flower_cluster_bio",       "Flora",       14000, 1024, True,  "keep",    1.9),
    ("vy_mossy_stone_arch_bridge",   "Mossy_Stone_Arch_Bridge",      "WaterBridge", 22000, 1024, False, "max_dim", 12.0),
]

CUSTOM_ASSETS = [
    ("vy_custom_stained_glass_nursery_egg", "custom_stained_glass_nursery_egg", "CustomHero", 6.0, "height"),
    ("vy_custom_canopy_root_bridge_span",   "custom_canopy_root_bridge_span",   "CustomHero", 12.0, "span_x"),
]

ALL_IDS = [(a[0], a[2], False) for a in DRIVE_ASSETS] + [(c[0], c[2], True) for c in CUSTOM_ASSETS]

CATEGORY_COLORS = {
    "BossArena":   (255, 118, 96),
    "WaterBridge": (86, 224, 168),
    "RockCliff":   (156, 178, 134),
    "Crystal":     (255, 198, 72),
    "Flora":       (122, 236, 128),
    "Tree":        (78, 198, 114),
    "CustomHero":  (255, 222, 112),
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
    phase6_count = 0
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
            if "EnvironmentKit/Phase6" in rel or "SelvaVyrPhase6DriveAssetCatalog" in rel:
                phase6_count += 1
            if g in seen:
                dups.append((g, seen[g], rel))
            else:
                seen[g] = rel

    print(f"META CHECK: scanned {len(seen)} unique GUIDs ({phase6_count} Phase6 metas). Collisions: {len(dups)}")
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

    # Verify 3 Phase 2 reuses exist without duplication
    p2_reuses = ["vm_banyan_tree", "vm_vine_hanging", "vm_fern_02"]
    for rid in p2_reuses:
        p2p = os.path.join(REPO_ROOT, "Game/Assets/Resources/Models/EnvironmentKit/Phase2", f"{rid}.fbx")
        p6p = os.path.join(OUT_MODELS, f"{rid}.fbx")
        if not os.path.exists(p2p):
            raise RuntimeError(f"Missing Phase 2 reuse FBX: {p2p}")
        if os.path.exists(p6p):
            raise RuntimeError(f"Phase 2 reuse must NOT be copied into Phase 6: {p6p}")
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
        raise RuntimeError("Phase 6 verification failed!")
    print("PHASE 6 VERIFY: ALL OK")


# ==============================================================================
# Procedural 1K PBR Texture Synthesis for Custom AAA Jungle Heroes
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

    # 1. Living jungle root bark (deep gnarled dark mahogany-umber + subtle emerald moss crevices)
    n1 = _fbm_2d(sz, sz, 601, freqs=(4, 8, 16, 32, 64))
    n2 = _fbm_2d(sz, sz, 602, freqs=(6, 12, 24, 48, 96))
    ridge = np.sin((xx * 18.0 + n1 * 4.2) * 2.0 * math.pi) * 0.5 + 0.5
    fissure = np.clip((ridge ** 1.65) * 0.68 + n2 * 0.32, 0.0, 1.0)
    moss_mask = np.clip((1.0 - fissure) * 1.38 + (n1 - 0.58) * 1.35, 0.0, 1.0) ** 2.4
    bark_r = (0.095 + fissure * 0.145) * (1.0 - moss_mask) + 0.08 * moss_mask
    bark_g = (0.064 + fissure * 0.098) * (1.0 - moss_mask) + 0.19 * moss_mask
    bark_b = (0.044 + fissure * 0.056) * (1.0 - moss_mask) + 0.065 * moss_mask
    bark_rgb = np.clip(np.stack([bark_r, bark_g, bark_b], axis=-1) * 255.0, 0, 255).astype(np.uint8)
    bark_nrm = _height_to_normal(fissure, strength=4.6)
    bark_smooth = np.clip(0.24 + (1.0 - moss_mask) * 0.22 + n2 * 0.08, 0.08, 0.56)
    bark_met = np.zeros((sz, sz, 4), dtype=np.uint8)
    bark_met[:, :, 3] = (bark_smooth * 255.0).astype(np.uint8)
    paths["bark_albedo"] = _save_tex(bark_rgb, os.path.join(OUT_TEXTURES, "vy_custom_living_bark_albedo.png"), tex_tpl, "albedo")
    paths["bark_normal"] = _save_tex(bark_nrm, os.path.join(OUT_TEXTURES, "vy_custom_living_bark_normal.png"), tex_tpl, "normal")
    paths["bark_metallic"] = _save_tex(bark_met, os.path.join(OUT_TEXTURES, "vy_custom_living_bark_metallic.png"), tex_tpl, "metallic", mode="RGBA")

    # 2. Stained-glass amber-resin draconic egg shell (rich jewel-toned leaded Voronoi mosaic + glowing veins)
    rng = np.random.default_rng(612)
    n_pts = 56
    pts = rng.random((n_pts, 2)).astype(np.float32)
    pcol = rng.random(n_pts).astype(np.float32)
    warp_x = (xx + (_fbm_2d(sz, sz, 613, freqs=(4, 8, 16)) - 0.5) * 0.06) % 1.0
    warp_y = (yy + (_fbm_2d(sz, sz, 614, freqs=(4, 8, 16)) - 0.5) * 0.06) % 1.0
    d1 = np.full((sz, sz), 10.0, dtype=np.float32)
    d2 = np.full((sz, sz), 10.0, dtype=np.float32)
    cid = np.zeros((sz, sz), dtype=np.int32)
    for i in range(n_pts):
        dx = np.abs(warp_x - pts[i, 0])
        dx = np.minimum(dx, 1.0 - dx)
        dy = np.abs(warp_y - pts[i, 1])
        dy = np.minimum(dy, 1.0 - dy)
        dd = np.sqrt(dx * dx + dy * dy)
        m1 = dd < d1
        d2 = np.where(m1, d1, np.minimum(d2, dd))
        cid = np.where(m1, i, cid)
        d1 = np.where(m1, dd, d1)
    edge = d2 - d1
    lead_mask = np.clip(1.0 - edge / 0.012, 0.0, 1.0)
    vein_glow = np.clip(1.0 - np.abs(edge - 0.016) / 0.010, 0.0, 1.0) ** 2.6
    cell_tone = pcol[cid]
    n_glass = _fbm_2d(sz, sz, 615, freqs=(8, 16, 32, 64))

    # Rich jewel-toned amber-honey glass + deep luminous emerald-jade cells
    is_jade = (cell_tone > 0.56).astype(np.float32)
    amber_r = 0.78 + n_glass * 0.16
    amber_g = 0.36 + n_glass * 0.22
    amber_b = 0.04 + n_glass * 0.05
    jade_r = 0.04 + n_glass * 0.10
    jade_g = 0.54 + n_glass * 0.26
    jade_b = 0.32 + n_glass * 0.18
    gr = amber_r * (1.0 - is_jade) + jade_r * is_jade
    gg = amber_g * (1.0 - is_jade) + jade_g * is_jade
    gb = amber_b * (1.0 - is_jade) + jade_b * is_jade
    # Strong jewel edge vignette + dark bronze lead mullions
    vign = np.clip(1.0 - (d1 / 0.11) ** 2 * 0.48, 0.42, 1.0)
    gr = gr * vign * (1.0 - lead_mask) + 0.06 * lead_mask
    gg = gg * vign * (1.0 - lead_mask) + 0.05 * lead_mask
    gb = gb * vign * (1.0 - lead_mask) + 0.03 * lead_mask
    glass_rgb = np.clip(np.stack([gr, gg, gb], axis=-1) * 255.0, 0, 255).astype(np.uint8)
    em_r = gr * 0.42 * (1.0 - lead_mask) + vein_glow * 0.42
    em_g = gg * 0.56 * (1.0 - lead_mask) + vein_glow * 0.88
    em_b = gb * 0.40 * (1.0 - lead_mask) + vein_glow * 0.36
    glass_em = np.clip(np.stack([em_r, em_g, em_b], axis=-1) * 255.0, 0, 255).astype(np.uint8)
    glass_h = (1.0 - lead_mask) * 0.78 + n_glass * 0.18 + (1.0 - d1 * 5.0).clip(0, 1) * 0.24
    glass_nrm = _height_to_normal(glass_h, strength=3.6)
    glass_met = np.zeros((sz, sz, 4), dtype=np.uint8)
    glass_met[:, :, 0:3] = (lead_mask * 220.0).astype(np.uint8)[:, :, None]
    glass_met[:, :, 3] = np.clip((0.92 * (1.0 - lead_mask) + 0.44 * lead_mask) * 255.0, 0, 255).astype(np.uint8)
    paths["glass_albedo"] = _save_tex(glass_rgb, os.path.join(OUT_TEXTURES, "vy_custom_stained_glass_albedo.png"), tex_tpl, "albedo")
    paths["glass_normal"] = _save_tex(glass_nrm, os.path.join(OUT_TEXTURES, "vy_custom_stained_glass_normal.png"), tex_tpl, "normal")
    paths["glass_metallic"] = _save_tex(glass_met, os.path.join(OUT_TEXTURES, "vy_custom_stained_glass_metallic.png"), tex_tpl, "metallic", mode="RGBA")
    paths["glass_emissive"] = _save_tex(glass_em, os.path.join(OUT_TEXTURES, "vy_custom_stained_glass_emissive.png"), tex_tpl, "emissive")

    # 3. Patinated filigree bronze (burnished gold-bronze + rich verdigris patina in recesses)
    n_br = _fbm_2d(sz, sz, 621, freqs=(4, 8, 16, 32, 64))
    n_sc = _fbm_2d(sz, sz, 622, freqs=(12, 24, 48, 96))
    verdi = np.clip((n_br - 0.50) * 2.4, 0.0, 1.0) ** 1.65
    br_r = (0.72 - n_sc * 0.16) * (1.0 - verdi) + 0.12 * verdi
    br_g = (0.49 - n_sc * 0.12) * (1.0 - verdi) + 0.42 * verdi
    br_b = (0.20 - n_sc * 0.06) * (1.0 - verdi) + 0.34 * verdi
    br_rgb = np.clip(np.stack([br_r, br_g, br_b], axis=-1) * 255.0, 0, 255).astype(np.uint8)
    br_nrm = _height_to_normal(n_sc * 0.72 + n_br * 0.28, strength=2.2)
    br_met = np.zeros((sz, sz, 4), dtype=np.uint8)
    br_mval = np.clip((0.92 * (1.0 - verdi) + 0.22 * verdi) * 255.0, 0, 255).astype(np.uint8)
    br_met[:, :, 0] = br_mval; br_met[:, :, 1] = br_mval; br_met[:, :, 2] = br_mval
    br_met[:, :, 3] = np.clip((0.78 * (1.0 - verdi) + 0.28 * verdi) * 255.0, 0, 255).astype(np.uint8)
    paths["bronze_albedo"] = _save_tex(br_rgb, os.path.join(OUT_TEXTURES, "vy_custom_filigree_bronze_albedo.png"), tex_tpl, "albedo")
    paths["bronze_normal"] = _save_tex(br_nrm, os.path.join(OUT_TEXTURES, "vy_custom_filigree_bronze_normal.png"), tex_tpl, "normal")
    paths["bronze_metallic"] = _save_tex(br_met, os.path.join(OUT_TEXTURES, "vy_custom_filigree_bronze_metallic.png"), tex_tpl, "metallic", mode="RGBA")

    # 4. Natural deep velvety emerald-olive jungle moss (never neon plastic)
    n_m1 = _fbm_2d(sz, sz, 631, freqs=(6, 12, 24, 48, 96))
    n_m2 = _fbm_2d(sz, sz, 632, freqs=(16, 32, 64, 128))
    ms_r = 0.06 + n_m1 * 0.11 + n_m2 * 0.03
    ms_g = 0.17 + n_m1 * 0.20 + n_m2 * 0.05
    ms_b = 0.045 + n_m1 * 0.065
    ms_rgb = np.clip(np.stack([ms_r, ms_g, ms_b], axis=-1) * 255.0, 0, 255).astype(np.uint8)
    ms_nrm = _height_to_normal(n_m1 * 0.55 + n_m2 * 0.45, strength=3.8)
    ms_met = np.zeros((sz, sz, 4), dtype=np.uint8)
    ms_met[:, :, 3] = np.clip((0.12 + n_m2 * 0.12) * 255.0, 0, 255).astype(np.uint8)
    paths["moss_albedo"] = _save_tex(ms_rgb, os.path.join(OUT_TEXTURES, "vy_custom_jungle_moss_albedo.png"), tex_tpl, "albedo")
    paths["moss_normal"] = _save_tex(ms_nrm, os.path.join(OUT_TEXTURES, "vy_custom_jungle_moss_normal.png"), tex_tpl, "normal")
    paths["moss_metallic"] = _save_tex(ms_met, os.path.join(OUT_TEXTURES, "vy_custom_jungle_moss_metallic.png"), tex_tpl, "metallic", mode="RGBA")

    # 5. Carved dark teak plank inlays (bridge deck)
    n_w1 = _fbm_2d(sz, sz, 641, freqs=(4, 8, 16, 32))
    grain = np.sin((yy * 28.0 + n_w1 * 2.2) * 2.0 * math.pi) * 0.5 + 0.5
    plank_seam = np.clip(np.abs(np.sin(yy * 4.0 * math.pi)), 0.0, 1.0)
    seam_mask = (plank_seam < 0.045).astype(np.float32)
    wd_r = (0.20 + grain * 0.15) * (1.0 - seam_mask * 0.70)
    wd_g = (0.12 + grain * 0.09) * (1.0 - seam_mask * 0.70)
    wd_b = (0.07 + grain * 0.045) * (1.0 - seam_mask * 0.70)
    wd_rgb = np.clip(np.stack([wd_r, wd_g, wd_b], axis=-1) * 255.0, 0, 255).astype(np.uint8)
    wd_nrm = _height_to_normal(grain * 0.6 - seam_mask * 0.8, strength=2.8)
    wd_met = np.zeros((sz, sz, 4), dtype=np.uint8)
    wd_met[:, :, 3] = np.clip((0.28 + grain * 0.14) * 255.0, 0, 255).astype(np.uint8)
    paths["wood_albedo"] = _save_tex(wd_rgb, os.path.join(OUT_TEXTURES, "vy_custom_carved_wood_albedo.png"), tex_tpl, "albedo")
    paths["wood_normal"] = _save_tex(wd_nrm, os.path.join(OUT_TEXTURES, "vy_custom_carved_wood_normal.png"), tex_tpl, "normal")
    paths["wood_metallic"] = _save_tex(wd_met, os.path.join(OUT_TEXTURES, "vy_custom_carved_wood_metallic.png"), tex_tpl, "metallic", mode="RGBA")

    # 6. Bioluminescent emerald-jade & warm gold vein glow (saturated so Filmic preserves color)
    n_j = _fbm_2d(sz, sz, 651, freqs=(4, 8, 16, 32))
    jr = 0.22 + n_j * 0.62
    jg = 0.86 + n_j * 0.10
    jb = 0.28 + (1.0 - n_j) * 0.22
    j_rgb = np.clip(np.stack([jr, jg, jb], axis=-1) * 255.0, 0, 255).astype(np.uint8)
    paths["jade_albedo"] = _save_tex(j_rgb, os.path.join(OUT_TEXTURES, "vy_custom_jade_vein_albedo.png"), tex_tpl, "albedo")
    paths["jade_emissive"] = _save_tex(j_rgb, os.path.join(OUT_TEXTURES, "vy_custom_jade_vein_emissive.png"), tex_tpl, "emissive")

    # 7. Mossy stone footing (weathered jungle temple stone)
    n_s1 = _fbm_2d(sz, sz, 661, freqs=(4, 8, 16, 32, 64))
    n_s2 = _fbm_2d(sz, sz, 662, freqs=(12, 24, 48))
    st_moss = np.clip((n_s1 - 0.52) * 2.2, 0.0, 1.0) ** 1.6
    sr = (0.23 + n_s2 * 0.12) * (1.0 - st_moss) + 0.11 * st_moss
    sg = (0.24 + n_s2 * 0.11) * (1.0 - st_moss) + 0.28 * st_moss
    sb = (0.20 + n_s2 * 0.09) * (1.0 - st_moss) + 0.09 * st_moss
    st_rgb = np.clip(np.stack([sr, sg, sb], axis=-1) * 255.0, 0, 255).astype(np.uint8)
    st_nrm = _height_to_normal(n_s1 * 0.55 + n_s2 * 0.45, strength=2.8)
    st_met = np.zeros((sz, sz, 4), dtype=np.uint8)
    st_met[:, :, 3] = np.clip((0.20 + (1.0 - st_moss) * 0.15) * 255.0, 0, 255).astype(np.uint8)
    paths["stone_albedo"] = _save_tex(st_rgb, os.path.join(OUT_TEXTURES, "vy_custom_mossy_stone_albedo.png"), tex_tpl, "albedo")
    paths["stone_normal"] = _save_tex(st_nrm, os.path.join(OUT_TEXTURES, "vy_custom_mossy_stone_normal.png"), tex_tpl, "normal")
    paths["stone_metallic"] = _save_tex(st_met, os.path.join(OUT_TEXTURES, "vy_custom_mossy_stone_metallic.png"), tex_tpl, "metallic", mode="RGBA")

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
        "bark":   _make_pbr_mat("Mat_VyrLivingBark",    tex_paths["bark_albedo"],   tex_paths["bark_normal"],   metallic=0.0,  roughness=0.76),
        "glass":  _make_pbr_mat("Mat_VyrStainedGlass",  tex_paths["glass_albedo"],  tex_paths["glass_normal"],  tex_paths["glass_emissive"], metallic=0.14, roughness=0.14, emission_strength=1.45 if pass_num == 1 else 1.15),
        "bronze": _make_pbr_mat("Mat_VyrFiligreeBronze",tex_paths["bronze_albedo"], tex_paths["bronze_normal"], metallic=0.90, roughness=0.26),
        "moss":   _make_pbr_mat("Mat_VyrJungleMoss",    tex_paths["moss_albedo"],   tex_paths["moss_normal"],   metallic=0.0,  roughness=0.94),
        "wood":   _make_pbr_mat("Mat_VyrCarvedWood",    tex_paths["wood_albedo"],   tex_paths["wood_normal"],   metallic=0.0,  roughness=0.60),
        "jade":   _make_pbr_mat("Mat_VyrJadeVein",      tex_paths["jade_albedo"],   None,                       tex_paths["jade_emissive"],  metallic=0.04, roughness=0.20, emission_strength=2.8 if pass_num == 1 else 2.2),
        "stone":  _make_pbr_mat("Mat_VyrMossyStone",    tex_paths["stone_albedo"],  tex_paths["stone_normal"],  metallic=0.0,  roughness=0.86),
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


def _add_tube(bm, points, radii, segs=8, twist=0.0, fluting=0.0, flute_n=5, uv_v_scale=2.5, cap_ends=True):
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
            fl = 1.0 + fluting * math.sin(a * flute_n + u * 4.5)
            r = max(0.008, r_base * fl)
            ring.append(p + n_vec * (math.cos(a) * r) + b_vec * (math.sin(a) * r))
        rings.append(ring)
    _add_loft(bm, rings, cap_start=cap_ends, cap_end=cap_ends, uv_v_scale=uv_v_scale)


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


def _add_moss_tuft(bm, center, radius=0.22, height=0.14, seed=1):
    import bmesh
    from mathutils import Matrix
    sub = bmesh.ops.create_icosphere(bm, subdivisions=1, radius=1.0)
    verts = sub["verts"]
    for i, v in enumerate(verts):
        wob = 0.78 + 0.34 * math.sin(i * 2.13 + seed * 1.7)
        x = v.co.x * radius * wob
        y = v.co.y * radius * wob
        z = (v.co.z * 0.55 + 0.45) * height * wob
        v.co = center + Matrix.Identity(3) @ (type(center)((x, y, z)))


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
    write_fbx_meta(fbx_out, fbx_tpl, f"Models/EnvironmentKit/Phase6/{cid}.fbx")
    sz = os.path.getsize(fbx_out)
    polys = len(obj.data.polygons)
    verts = len(obj.data.vertices)
    print(f"  CUSTOM EXPORT {cid}.fbx: {sz/1e6:.2f} MB | {polys:,} polys | {verts:,} verts | dims=({dx*sc:.2f}, {dy*sc:.2f}, {dz*sc:.2f})m", flush=True)
    if sz >= max_bytes:
        raise RuntimeError(f"Custom FBX {cid} exceeded cap: {sz} bytes")
    return obj, sz, polys, verts


# ==============================================================================
# Custom Asset 1: vy_custom_stained_glass_nursery_egg (6.0 m tall)
# ==============================================================================

def _egg_radius(u, max_r=1.38):
    """Graceful draconic egg silhouette for u in [0, 1]."""
    # Slightly fuller lower belly, tapered pointed crown
    return max_r * (math.sin(u * math.pi) ** 0.86) * (1.0 - 0.18 * (u ** 1.35))


def build_stained_glass_nursery_egg(mats, pass_num=1):
    import bmesh
    from mathutils import Vector, Matrix
    objs = []

    bm_bark = bmesh.new()
    bm_glass = bmesh.new()
    bm_bronze = bmesh.new()
    bm_moss = bmesh.new()
    bm_jade = bmesh.new()
    bm_stone = bmesh.new()

    egg_z0 = 0.88
    egg_h = 4.35
    max_r = 1.44 if pass_num >= 2 else 1.36

    # --- Grounded mossy stone & living root cradle ring (Y=0) ---
    base_segs = 32 if pass_num == 1 else 44
    b_rings = [
        [Vector((math.cos(a) * 2.48, math.sin(a) * 2.48, 0.00)) for a in (j * 2.0 * math.pi / base_segs for j in range(base_segs))],
        [Vector((math.cos(a) * 2.40, math.sin(a) * 2.40, 0.16)) for a in (j * 2.0 * math.pi / base_segs for j in range(base_segs))],
        [Vector((math.cos(a) * 2.08, math.sin(a) * 2.08, 0.42)) for a in (j * 2.0 * math.pi / base_segs for j in range(base_segs))],
        [Vector((math.cos(a) * 1.62, math.sin(a) * 1.62, 0.56)) for a in (j * 2.0 * math.pi / base_segs for j in range(base_segs))],
    ]
    _add_loft(bm_stone, b_rings, cap_start=True, cap_end=True, uv_v_scale=1.0)

    # Outer carved stone buttress pads anchoring the ring
    pad_n = 7 if pass_num >= 2 else 6
    for i in range(pad_n):
        ang = i * 2.0 * math.pi / pad_n + 0.18
        px = math.cos(ang) * 2.38
        py = math.sin(ang) * 2.38
        _add_box(bm_stone, (px, py, 0.18), (0.72, 0.84, 0.36), (0.0, 0.0, ang), bevel_amt=0.05)

    # Recessed bronze sanctuary basin collar supporting the egg bottom
    c_rings = []
    for zz, rr in ((0.46, 1.56), (0.64, 1.66), (0.86, 1.44), (1.02, 1.24)):
        c_rings.append([Vector((math.cos(a) * rr, math.sin(a) * rr, zz)) for a in (j * 2.0 * math.pi / base_segs for j in range(base_segs))])
    _add_loft(bm_bronze, c_rings, cap_start=False, cap_end=False, uv_v_scale=1.0)

    # --- Central draconic stained-glass & amber-resin egg ---
    u_steps = 28 if pass_num == 1 else 42
    v_segs = 32 if pass_num == 1 else 48
    egg_rings = []
    for i in range(u_steps + 1):
        u = i / float(u_steps)
        zz = egg_z0 + u * egg_h
        r0 = max(0.035, _egg_radius(u, max_r))
        ring = []
        for s in range(v_segs):
            a = s * 2.0 * math.pi / v_segs
            # Subtle dragon-scale scalloped facet ripple on the glass surface
            scallop = 1.0 + (0.022 if pass_num >= 2 else 0.012) * math.cos(a * 8.0) * math.sin(u * math.pi)
            r = r0 * scallop
            ring.append(Vector((math.cos(a) * r, math.sin(a) * r, zz)))
        egg_rings.append(ring)
    _add_loft(bm_glass, egg_rings, cap_start=True, cap_end=True, uv_v_scale=1.15)

    # --- Glowing jade-gold embryonic veins spiraling across the egg shell ---
    vein_n = 6 if pass_num == 1 else 8
    for vi in range(vein_n):
        ang0 = vi * 2.0 * math.pi / vein_n + (0.20 if pass_num >= 2 else 0.0)
        pts, rads = [], []
        twist_dir = 1.0 if vi % 2 == 0 else -1.0
        for s in range(28):
            u = 0.08 + (s / 27.0) * 0.84
            zz = egg_z0 + u * egg_h
            ang = ang0 + twist_dir * (0.48 * math.sin(u * math.pi * 1.4) + 0.14 * math.sin(u * math.pi * 3.8))
            rr = _egg_radius(u, max_r) + (0.016 if pass_num >= 2 else 0.030)
            pts.append(Vector((math.cos(ang) * rr, math.sin(ang) * rr, zz)))
            base_r = 0.028 if pass_num >= 2 else 0.046
            rads.append(base_r * math.sin(u * math.pi) ** 0.62 + 0.009)
        _add_tube(bm_jade, pts, rads, segs=6, uv_v_scale=2.0)

    # Pass 2: inner glowing heart pulse ring around egg equator
    if pass_num >= 2:
        eq_z = egg_z0 + egg_h * 0.44
        eq_r = _egg_radius(0.44, max_r) + 0.022
        eq_pts = [Vector((math.cos(a) * eq_r, math.sin(a) * eq_r, eq_z + math.sin(a * 8.0) * 0.06))
                  for a in (j * 2.0 * math.pi / 48.0 for j in range(49))]
        _add_tube(bm_jade, eq_pts, [0.024] * len(eq_pts), segs=6, cap_ends=False)

    # --- Filigree weathered-bronze rib-cage, equatorial belt & crown finial ---
    rib_n = 6 if pass_num == 1 else 8
    for ri in range(rib_n):
        ang = ri * 2.0 * math.pi / rib_n
        pts, rads = [], []
        for s in range(26):
            u = 0.02 + (s / 25.0) * 0.96
            zz = egg_z0 + u * egg_h
            rr = _egg_radius(u, max_r) + 0.055
            pts.append(Vector((math.cos(ang) * rr, math.sin(ang) * rr, zz)))
            rads.append(0.064 - 0.018 * abs(u - 0.44))
        _add_tube(bm_bronze, pts, rads, segs=8, fluting=0.14 if pass_num >= 2 else 0.0, flute_n=4)

        # Pass 2: delicate bronze gothic shoulder cusp spur + lower cradle filigree blade
        if pass_num >= 2:
            for u_spur, sp_len in ((0.30, 0.36), (0.64, 0.28)):
                rr = _egg_radius(u_spur, max_r) + 0.07
                zs = egg_z0 + u_spur * egg_h
                pos = Vector((math.cos(ang) * rr, math.sin(ang) * rr, zs))
                _add_box(bm_bronze, pos + Vector((math.cos(ang) * sp_len * 0.35, math.sin(ang) * sp_len * 0.35, 0.08)),
                         (sp_len, 0.09, 0.14), (0.0, -0.35, ang), bevel_amt=0.018)
            p_ang = ang + math.pi / rib_n
            blade_pts = [
                Vector((math.cos(p_ang) * 1.48, math.sin(p_ang) * 1.48, 0.62)),
                Vector((math.cos(p_ang) * 1.62, math.sin(p_ang) * 1.62, 1.12)),
                Vector((math.cos(p_ang) * 1.54, math.sin(p_ang) * 1.54, 1.58)),
            ]
            _add_tube(bm_bronze, blade_pts, [0.10, 0.068, 0.018], segs=6)

    # Equatorial riveted bronze belt
    belt_u = 0.44
    belt_z = egg_z0 + egg_h * belt_u
    belt_r = _egg_radius(belt_u, max_r) + 0.068
    b_segs = 48
    belt_rings = [
        [Vector((math.cos(a) * (belt_r + 0.01), math.sin(a) * (belt_r + 0.01), belt_z - 0.13)) for a in (j * 2.0 * math.pi / b_segs for j in range(b_segs))],
        [Vector((math.cos(a) * (belt_r + 0.05), math.sin(a) * (belt_r + 0.05), belt_z - 0.08)) for a in (j * 2.0 * math.pi / b_segs for j in range(b_segs))],
        [Vector((math.cos(a) * (belt_r + 0.05), math.sin(a) * (belt_r + 0.05), belt_z + 0.08)) for a in (j * 2.0 * math.pi / b_segs for j in range(b_segs))],
        [Vector((math.cos(a) * (belt_r + 0.01), math.sin(a) * (belt_r + 0.01), belt_z + 0.13)) for a in (j * 2.0 * math.pi / b_segs for j in range(b_segs))],
    ]
    _add_loft(bm_bronze, belt_rings, cap_start=False, cap_end=False)
    for ri in range(rib_n):
        ang = ri * 2.0 * math.pi / rib_n
        pos = Vector((math.cos(ang) * (belt_r + 0.07), math.sin(ang) * (belt_r + 0.07), belt_z))
        _add_box(bm_bronze, pos, (0.14, 0.24, 0.34), (0.0, 0.0, ang), bevel_amt=0.025)
        if pass_num >= 2:
            # Tiny glowing jade gem boss inside each belt clasp
            bmesh.ops.create_icosphere(
                bm_jade, subdivisions=1, radius=0.072,
                matrix=Matrix.Translation(pos + Vector((math.cos(ang) * 0.06, math.sin(ang) * 0.06, 0.0)))
            )

    # Upper crown collar + apex bronze finial spire
    top_z = egg_z0 + egg_h
    fin_pts = [
        Vector((0, 0, top_z - 0.22)),
        Vector((0, 0, top_z + 0.06)),
        Vector((0, 0, top_z + 0.30)),
        Vector((0, 0, top_z + 0.56)),
        Vector((0, 0, top_z + 0.78)),
    ]
    fin_rads = [0.46, 0.28, 0.14, 0.08, 0.02]
    _add_tube(bm_bronze, fin_pts, fin_rads, segs=8, fluting=0.16, flute_n=4)
    # Floating luminous jade crest orb cradled in the bronze finial halo
    bmesh.ops.create_icosphere(bm_jade, subdivisions=2, radius=0.17 if pass_num >= 2 else 0.13,
                               matrix=Matrix.Translation((0.0, 0.0, top_z + 0.36)))
    if pass_num >= 2:
        # Twin miniature draconic crown horns framing the apex orb
        for sx in (-1, 1):
            hp = [
                Vector((sx * 0.28, 0.0, top_z - 0.06)),
                Vector((sx * 0.44, 0.0, top_z + 0.18)),
                Vector((sx * 0.38, 0.0, top_z + 0.48)),
                Vector((sx * 0.18, 0.0, top_z + 0.70)),
            ]
            _add_tube(bm_bronze, hp, [0.095, 0.072, 0.048, 0.016], segs=7)
        for sy in (-1, 1):
            hp = [
                Vector((0.0, sy * 0.26, top_z - 0.06)),
                Vector((0.0, sy * 0.38, top_z + 0.16)),
                Vector((0.0, sy * 0.30, top_z + 0.40)),
                Vector((0.0, sy * 0.14, top_z + 0.58)),
            ]
            _add_tube(bm_bronze, hp, [0.075, 0.056, 0.036, 0.014], segs=6)

    # --- Twisted living-root cradle embracing the egg (6 or 7 sweeping arms) ---
    root_n = 6 if pass_num == 1 else 7
    for ri in range(root_n):
        ang0 = ri * 2.0 * math.pi / root_n + 0.22
        pts, rads = [], []
        top_u = 0.62 if (ri % 2 == 0 and pass_num >= 2) else 0.48
        for s in range(24):
            f = s / 23.0
            ang = ang0 + 0.55 * math.sin(f * math.pi * 1.15)
            # Smoothly tapered outer root tip digging cleanly into mossy floor
            if f < 0.30:
                fu = f / 0.30
                rr = 2.72 - fu * 1.12
                zz = 0.01 + (fu ** 1.15) * 0.65
                r_arm = 0.06 + fu * 0.26
            else:
                fu = (f - 0.30) / 0.70
                u = fu * top_u
                rr = _egg_radius(u, max_r) + 0.24 - 0.08 * math.sin(f * math.pi)
                zz = egg_z0 + u * egg_h
                r_arm = (0.31 if pass_num >= 2 else 0.24) * (1.0 - fu * 0.78) + 0.035
            pts.append(Vector((math.cos(ang) * rr, math.sin(ang) * rr, zz)))
            rads.append(r_arm)
        _add_tube(bm_bark, pts, rads, segs=9, twist=1.4, fluting=0.20, flute_n=5, uv_v_scale=3.0)

        # Secondary bifurcating curling root tendril wrapping sideways
        if pass_num >= 2:
            t_pts, t_rads = [], []
            for s in range(12):
                f = s / 11.0
                ang = ang0 + 0.25 + f * 0.62
                u = 0.16 + f * 0.28
                rr = _egg_radius(u, max_r) + 0.22 - f * 0.03
                zz = egg_z0 + u * egg_h + math.sin(f * math.pi) * 0.22
                t_pts.append(Vector((math.cos(ang) * rr, math.sin(ang) * rr, zz)))
                t_rads.append(0.11 * (1.0 - f * 0.76) + 0.018)
            _add_tube(bm_bark, t_pts, t_rads, segs=7, twist=1.2, fluting=0.14, flute_n=4)

        # Lush velvety moss tuft nestled in each root crook
        m_ang = ang0 + 0.12
        _add_moss_tuft(bm_moss, Vector((math.cos(m_ang) * 2.02, math.sin(m_ang) * 2.02, 0.32)),
                       radius=0.42 if pass_num >= 2 else 0.30, height=0.20, seed=ri + 10)
        if pass_num >= 2:
            _add_moss_tuft(bm_moss, Vector((math.cos(m_ang + 0.24) * 1.56, math.sin(m_ang + 0.24) * 1.56, 0.86)),
                           radius=0.28, height=0.16, seed=ri + 31)
            # Tiny bioluminescent nursery spore bud tucked near root cradle
            b_pos = Vector((math.cos(m_ang - 0.18) * 1.92, math.sin(m_ang - 0.18) * 1.92, 0.66))
            _add_tube(bm_bark, [b_pos - Vector((0, 0, 0.24)), b_pos], [0.035, 0.022], segs=6)
            bmesh.ops.create_icosphere(bm_jade, subdivisions=1, radius=0.075, matrix=Matrix.Translation(b_pos))

    objs.append(_bm_to_obj(bm_bark, "Egg_LivingRoots", mats["bark"], smooth=True))
    objs.append(_bm_to_obj(bm_glass, "Egg_StainedGlass", mats["glass"], smooth=True))
    objs.append(_bm_to_obj(bm_bronze, "Egg_FiligreeBronze", mats["bronze"], smooth=True, box_uv_scale=0.8))
    objs.append(_bm_to_obj(bm_moss, "Egg_MossTufts", mats["moss"], smooth=True, box_uv_scale=1.2))
    objs.append(_bm_to_obj(bm_jade, "Egg_JadeVeins", mats["jade"], smooth=True))
    objs.append(_bm_to_obj(bm_stone, "Egg_MossyBase", mats["stone"], smooth=False, box_uv_scale=0.5))
    return objs


# ==============================================================================
# Custom Asset 2: vy_custom_canopy_root_bridge_span (12.0 m arch span)
# ==============================================================================

def _bridge_deck_z(x, half_span=5.8):
    t = max(-1.0, min(1.0, x / half_span))
    return 2.35 + (1.0 - t * t) * 1.12


def _bridge_arch_z(x, half_span=5.8):
    t = max(-1.0, min(1.0, x / half_span))
    return 0.55 + (1.0 - t * t) * 2.68


def build_canopy_root_bridge_span(mats, pass_num=1):
    import bmesh
    from mathutils import Vector, Matrix
    objs = []

    bm_bark = bmesh.new()
    bm_wood = bmesh.new()
    bm_bronze = bmesh.new()
    bm_moss = bmesh.new()
    bm_jade = bmesh.new()
    bm_stone = bmesh.new()

    half_span = 5.8
    deck_hw = 1.28

    # --- 4 massive flaring buttress root pylons grounded at Y=0 ---
    for sx in (-1, 1):
        px = sx * 5.25
        for sy in (-1, 1):
            py = sy * (deck_hw + 0.34)
            # Rounded mossy boulder anchor pad instead of boxy cube
            _add_box(bm_stone, (px, py, 0.24), (1.76, 1.44, 0.48), (0.0, 0.0, 0.22 * sx * sy), bevel_amt=0.14)
            _add_box(bm_stone, (px, py, 0.54), (1.34, 1.12, 0.24), bevel_amt=0.08)

            # Main vertical gnarled root pylon rising above handrail height
            p_pts = []
            p_rads = []
            top_h = 4.68 if pass_num >= 2 else 4.15
            for s in range(14):
                u = s / 13.0
                zz = 0.20 + u * top_h
                wob_x = -sx * 0.20 * math.sin(u * math.pi * 0.85)
                wob_y = sy * (0.14 * math.sin(u * math.pi) - 0.08 * u)
                p_pts.append(Vector((px + wob_x, py + wob_y, zz)))
                p_rads.append(0.58 * (1.0 - u * 0.56) + 0.10 * ((1.0 - u) ** 2))
            _add_tube(bm_bark, p_pts, p_rads, segs=10, twist=1.5, fluting=0.22, flute_n=5, uv_v_scale=3.2)

            # 3 sinuous S-curved anchor buttress roots gripping the mossy earth
            for bi in range(3):
                bang = math.atan2(sy, sx) + (bi - 1) * 0.90
                perp = bang + math.pi * 0.5
                sgn = 1.0 if bi % 2 == 0 else -1.0
                r_pts = [
                    Vector((px, py, 1.50 - bi * 0.12)),
                    Vector((px + math.cos(bang) * 0.62 + math.cos(perp) * 0.14 * sgn,
                            py + math.sin(bang) * 0.62 + math.sin(perp) * 0.14 * sgn, 0.78)),
                    Vector((px + math.cos(bang) * 1.28 - math.cos(perp) * 0.10 * sgn,
                            py + math.sin(bang) * 1.28 - math.sin(perp) * 0.10 * sgn, 0.22)),
                    Vector((px + math.cos(bang) * 1.78, py + math.sin(bang) * 1.78, 0.02)),
                ]
                _add_tube(bm_bark, r_pts, [0.27, 0.20, 0.12, 0.035], segs=7, twist=0.9, fluting=0.18, flute_n=4)

            # Ornate bronze collar bands & glowing cap lantern atop each pylon
            for cz in (1.95, 3.65):
                _add_box(bm_bronze, (px - sx * 0.14, py, cz), (0.72, 0.72, 0.16), bevel_amt=0.03)
            if pass_num >= 2:
                orb_z = top_h + 0.28
                _add_box(bm_bronze, (px - sx * 0.12, py, top_h + 0.02), (0.50, 0.50, 0.14), bevel_amt=0.025)
                bmesh.ops.create_icosphere(bm_jade, subdivisions=2, radius=0.155,
                                           matrix=Matrix.Translation((px - sx * 0.12, py, orb_z)))
                for k in range(4):
                    ka = k * math.pi * 0.5 + 0.35
                    _add_box(bm_bronze, (px - sx * 0.12 + math.cos(ka) * 0.20, py + math.sin(ka) * 0.20, orb_z),
                             (0.05, 0.05, 0.42), bevel_amt=0.01)

            _add_moss_tuft(bm_moss, Vector((px + sx * 0.28, py + sy * 0.36, 0.46)), radius=0.52, height=0.24, seed=int((sx + 2) * 7 + (sy + 2)))
            _add_moss_tuft(bm_moss, Vector((px - sx * 0.32, py + sy * 0.22, 0.40)), radius=0.38, height=0.18, seed=int((sx + 3) * 11 + (sy + 3)))

        # End landing masonry step threshold connecting down slightly
        _add_box(bm_stone, (sx * 5.72, 0.0, _bridge_deck_z(sx * 5.65) - 0.26), (0.95, deck_hw * 2.15, 0.48), bevel_amt=0.06)

    # --- Twin monumental BRAIDED triple-strand living-root arch girders ---
    strands = 3 if pass_num >= 2 else 2
    for sy in (-1, 1):
        base_y = sy * (deck_hw + 0.16)
        for st in range(strands):
            phase = st * 2.0 * math.pi / strands
            a_pts, a_rads = [], []
            for s in range(32):
                u = s / 31.0
                xx = -half_span + u * (half_span * 2.0)
                zz = _bridge_arch_z(xx, half_span)
                twist_a = u * math.pi * 5.4 + phase
                off_y = math.cos(twist_a) * (0.16 if pass_num >= 2 else 0.10)
                off_z = math.sin(twist_a) * (0.16 if pass_num >= 2 else 0.10)
                a_pts.append(Vector((xx, base_y + off_y, zz + off_z)))
                a_rads.append((0.21 if pass_num >= 2 else 0.18) + 0.07 * abs(xx / half_span))
            _add_tube(bm_bark, a_pts, a_rads, segs=8, twist=0.8, fluting=0.16, flute_n=4, uv_v_scale=5.0)

        # Raised braided organic handrail balustrade flanking each side
        rail_pts = []
        for s in range(28):
            u = s / 27.0
            xx = -5.25 + u * 10.5
            zz = _bridge_deck_z(xx, half_span) + 1.06
            rail_pts.append(Vector((xx, base_y + sy * 0.06 + math.sin(u * math.pi * 6.0) * 0.04, zz)))
        _add_tube(bm_bark, rail_pts, [0.115] * len(rail_pts), segs=7, twist=1.8, fluting=0.12, flute_n=4, uv_v_scale=4.0)

        if pass_num >= 2:
            mid_pts = [Vector((p.x, p.y - sy * 0.03, p.z - 0.50 + math.sin(idx * 0.9) * 0.08))
                       for idx, p in enumerate(rail_pts)]
            _add_tube(bm_bark, mid_pts, [0.070] * len(mid_pts), segs=6, uv_v_scale=4.0)

        # Curved root lattice balusters + bronze collar clamps
        post_n = 9 if pass_num == 1 else 13
        for pi in range(post_n):
            u = pi / float(post_n - 1)
            xx = -4.6 + u * 9.2
            dz = _bridge_deck_z(xx, half_span)
            az = _bridge_arch_z(xx, half_span)
            _add_tube(bm_bark,
                      [Vector((xx, base_y, az)), Vector((xx, base_y + sy * 0.04, dz + 0.02)), Vector((xx, base_y + sy * 0.06, dz + 1.06))],
                      [0.105, 0.092, 0.076], segs=6)
            _add_box(bm_bronze, (xx, base_y + sy * 0.05, dz + 0.98), (0.18, 0.18, 0.09), bevel_amt=0.015)

        # Subtle recessed emerald-jade guide strip tucked neatly along plank edge curb
        strip_pts = [Vector((-5.25 + (s / 24.0) * 10.5, sy * (deck_hw - 0.10), _bridge_deck_z(-5.25 + (s / 24.0) * 10.5, half_span) + 0.05))
                     for s in range(25)]
        _add_tube(bm_jade, strip_pts, [0.022] * len(strip_pts), segs=5)

    # --- Elevated cambered walkway deck: carved teak planks + transverse cross-bearers ---
    plank_n = 28 if pass_num == 1 else 36
    for pi in range(plank_n):
        u = pi / float(plank_n - 1)
        xx = -5.45 + u * 10.90
        zz = _bridge_deck_z(xx, half_span)
        dz_dx = _bridge_deck_z(xx + 0.05, half_span) - _bridge_deck_z(xx - 0.05, half_span)
        pitch = -math.atan2(dz_dx, 0.10)
        pw = (10.90 / plank_n) * 0.86
        _add_box(bm_wood, (xx, 0.0, zz), (pw, deck_hw * 1.98, 0.11), (0.0, pitch, 0.0), bevel_amt=0.016)
        if pi % 3 == 0:
            _add_box(bm_bark, (xx, 0.0, zz - 0.14), (0.20, deck_hw * 2.38, 0.18), (0.0, pitch, 0.0), bevel_amt=0.025)
        if pass_num >= 2 and pi % 2 == 0:
            for sy in (-1, 1):
                _add_box(bm_bronze, (xx, sy * (deck_hw - 0.18), zz + 0.065), (pw * 0.55, 0.12, 0.035), (0.0, pitch, 0.0), bevel_amt=0.008)

    # --- Suspended bioluminescent spore lanterns hanging from arching root davits ---
    lantern_xs = [-3.2, 0.0, 3.2]
    for lx in lantern_xs:
        dz = _bridge_deck_z(lx, half_span)
        for sy in (-1, 1):
            by = sy * (deck_hw + 0.24)
            d_pts = [
                Vector((lx, by, dz + 0.10)),
                Vector((lx, by + sy * 0.10, dz + 1.40)),
                Vector((lx, by + sy * 0.26, dz + 2.22)),
                Vector((lx, by + sy * 0.54, dz + 2.34)),
                Vector((lx, by + sy * 0.66, dz + 2.08)),
            ]
            _add_tube(bm_bark, d_pts, [0.115, 0.095, 0.075, 0.055, 0.04], segs=7, twist=0.8)
            hook = d_pts[-1]
            lamp_c = hook - Vector((0.0, 0.0, 0.44))
            _add_tube(bm_bronze, [hook, lamp_c + Vector((0, 0, 0.22))], [0.022, 0.022], segs=6)
            _add_box(bm_bronze, lamp_c + Vector((0, 0, 0.20)), (0.30, 0.30, 0.08), bevel_amt=0.02)
            _add_box(bm_bronze, lamp_c - Vector((0, 0, 0.22)), (0.20, 0.20, 0.08), bevel_amt=0.02)
            for k in range(4):
                ka = k * math.pi * 0.5 + 0.78
                _add_box(bm_bronze, lamp_c + Vector((math.cos(ka) * 0.14, math.sin(ka) * 0.14, 0.0)), (0.032, 0.032, 0.42))
            bmesh.ops.create_icosphere(bm_jade, subdivisions=2, radius=0.145 if pass_num >= 2 else 0.12,
                                       matrix=Matrix.Translation(lamp_c) @ Matrix.Diagonal((0.88, 0.88, 1.25, 1.0)))

    # --- Organic draping moss festoons & vine garlands under the arch (clear walkway!) ---
    for sy in (-1, 1):
        by = sy * (deck_hw + 0.28)
        # Draped catenary moss-vine swags connecting balusters under the deck edge
        if pass_num >= 2:
            for si in range(5):
                x0 = -4.6 + si * 1.84
                x1 = x0 + 1.84
                swag_pts, swag_rads = [], []
                for k in range(11):
                    u = k / 10.0
                    xx = x0 + (x1 - x0) * u
                    sag = math.sin(u * math.pi) * (0.48 + (si % 2) * 0.22)
                    zz = _bridge_arch_z(xx, half_span) - 0.10 - sag
                    swag_pts.append(Vector((xx, by + sy * 0.12 * math.sin(u * math.pi), max(0.18, zz))))
                    swag_rads.append(0.055 + 0.030 * math.sin(u * math.pi))
                _add_tube(bm_moss, swag_pts, swag_rads, segs=6, fluting=0.22, flute_n=4)

        # Clusters of natural soft hanging moss curtains (varying lengths & gentle sway)
        curtain_n = 5 if pass_num == 1 else 14
        for bi in range(curtain_n):
            f = bi / float(max(1, curtain_n - 1))
            bx = -4.3 + f * 8.6
            az = _bridge_arch_z(bx, half_span)
            blen = 0.55 + ((bi * 7) % 5) * 0.26
            blen = min(blen, max(0.32, az - 0.22))
            b_pts = [
                Vector((bx, by + sy * 0.10, az - 0.04)),
                Vector((bx + math.sin(bi * 1.7) * 0.10, by + sy * 0.16, az - blen * 0.45)),
                Vector((bx - math.cos(bi * 2.1) * 0.08, by + sy * 0.12, az - blen)),
            ]
            _add_tube(bm_moss, b_pts, [0.085, 0.055, 0.018], segs=6, fluting=0.24, flute_n=3)
            if pass_num >= 2 and bi % 2 == 0:
                _add_moss_tuft(bm_moss, Vector((bx, by + sy * 0.08, _bridge_deck_z(bx, half_span) + 0.02)), radius=0.28, height=0.14, seed=bi + (70 if sy > 0 else 110))

    objs.append(_bm_to_obj(bm_bark, "Bridge_BraidedRoots", mats["bark"], smooth=True))
    objs.append(_bm_to_obj(bm_wood, "Bridge_CarvedPlanks", mats["wood"], smooth=False, box_uv_scale=0.65))
    objs.append(_bm_to_obj(bm_bronze, "Bridge_BronzeFiligree", mats["bronze"], smooth=True, box_uv_scale=1.0))
    objs.append(_bm_to_obj(bm_moss, "Bridge_MossBraids", mats["moss"], smooth=True, box_uv_scale=1.2))
    objs.append(_bm_to_obj(bm_jade, "Bridge_SporeLanterns", mats["jade"], smooth=True))
    objs.append(_bm_to_obj(bm_stone, "Bridge_MossyStoneFootings", mats["stone"], smooth=False, box_uv_scale=0.45))
    return objs


# ==============================================================================
# Custom Asset Pair Render (Cycles CPU, moody emerald-jungle AAA studio)
# ==============================================================================

def render_custom_pair(out_png, pass_label):
    import bpy
    from mathutils import Vector
    from PIL import Image, ImageDraw, ImageFont

    entries = [
        ("vy_custom_stained_glass_nursery_egg", "STAINED-GLASS NURSERY EGG (6.0 m)", (0.88, -1.02, 0.44)),
        ("vy_custom_canopy_root_bridge_span",   "CANOPY ROOT BRIDGE SPAN (12.0 m)",  (0.62, -1.10, 0.36)),
    ]
    tmp_paths = []
    for cid, title, cam_dir in entries:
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
        scene.view_settings.exposure = 0.28

        world = bpy.data.worlds.new("VyrStudio")
        scene.world = world
        world.use_nodes = True
        bg = world.node_tree.nodes.get("Background")
        bg.inputs["Color"].default_value = (0.025, 0.052, 0.040, 1.0)
        bg.inputs["Strength"].default_value = 0.78

        k = bpy.data.lights.new("Key", "SUN")
        k.energy = 3.8; k.color = (1.0, 0.92, 0.76); k.angle = math.radians(3.5)
        ko = bpy.data.objects.new("Key", k); scene.collection.objects.link(ko)
        ko.rotation_euler = (math.radians(46), math.radians(10), math.radians(36))

        f = bpy.data.lights.new("Fill", "AREA")
        f.energy = 260.0; f.size = 7.0; f.color = (0.46, 0.94, 0.68)
        fo = bpy.data.objects.new("Fill", f); scene.collection.objects.link(fo)
        fo.location = (-8.5, -6.5, 5.2)
        fo.rotation_euler = (Vector((0, 0, 2.5)) - fo.location).to_track_quat("-Z", "Y").to_euler()

        r = bpy.data.lights.new("Rim", "AREA")
        r.energy = 460.0; r.size = 6.0; r.color = (1.0, 0.74, 0.34)
        ro = bpy.data.objects.new("Rim", r); scene.collection.objects.link(ro)
        ro.location = (6.0, 9.0, 6.6)
        ro.rotation_euler = (Vector((0, 0, 2.8)) - ro.location).to_track_quat("-Z", "Y").to_euler()

        bpy.ops.mesh.primitive_circle_add(vertices=64, radius=24.0, fill_type="NGON", location=(0, 0, 0))
        gnd = bpy.context.active_object
        gm = bpy.data.materials.new("Ground")
        gm.use_nodes = True
        gb = gm.node_tree.nodes.get("Principled BSDF")
        gb.inputs["Base Color"].default_value = (0.032, 0.058, 0.042, 1.0)
        gb.inputs["Roughness"].default_value = 0.78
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
                if "jade" in ln:
                    if "Emission Strength" in bsdf.inputs:
                        bsdf.inputs["Emission Strength"].default_value = 2.0
                    if em_sock and not em_sock.is_linked and bsdf.inputs["Base Color"].is_linked:
                        m.node_tree.links.new(bsdf.inputs["Base Color"].links[0].from_socket, em_sock)
                elif "glass" in ln:
                    bsdf.inputs["Roughness"].default_value = 0.14
                    if "Emission Strength" in bsdf.inputs:
                        bsdf.inputs["Emission Strength"].default_value = 1.05
                    em_p = os.path.join(OUT_TEXTURES, "vy_custom_stained_glass_emissive.png")
                    if em_sock and not em_sock.is_linked and os.path.exists(em_p):
                        etx = m.node_tree.nodes.new("ShaderNodeTexImage")
                        etx.image = bpy.data.images.load(em_p, check_existing=True)
                        m.node_tree.links.new(etx.outputs["Color"], em_sock)
                elif "bronze" in ln:
                    bsdf.inputs["Roughness"].default_value = 0.24
                    if "Metallic" in bsdf.inputs:
                        bsdf.inputs["Metallic"].default_value = 0.90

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
        dv = Vector(cam_dir).normalized() * (radius * 2.52)
        co.location = center + dv
        co.rotation_euler = (center - co.location).to_track_quat("-Z", "Y").to_euler()
        cd.clip_start = 0.05; cd.clip_end = 250.0

        tp = f"/tmp/p6_custom_{cid}.png"
        scene.render.filepath = tp
        bpy.ops.render.render(write_still=True)
        tmp_paths.append((title, tp))

    canvas = Image.new("RGB", (1600, 600), (10, 18, 14))
    draw = ImageDraw.Draw(canvas)
    try:
        font_h = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 22)
        font_s = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 15)
    except Exception:
        font_h = font_s = ImageFont.load_default()

    draw.text((22, 16), f"PHASE 6 (SELVA DE VYR) CUSTOM HERO SCULPTS — {pass_label} | Cycles CPU", fill=(160, 248, 184), font=font_h)
    for i, (title, tp) in enumerate(tmp_paths):
        im = Image.open(tp).convert("RGB").resize((800, 540), Image.LANCZOS)
        x = i * 800
        canvas.paste(im, (x, 60))
        draw.rectangle([x, 60, x + 799, 92], fill=(12, 22, 16))
        draw.rectangle([x, 60, x + 6, 92], fill=(255, 206, 86) if i == 0 else (92, 238, 152))
        draw.text((x + 16, 68), title, fill=(242, 252, 244), font=font_s)
        draw.rectangle([x, 60, x + 799, 599], outline=(42, 68, 52), width=1)
    canvas.save(out_png, "PNG", optimize=True)
    print(f"SAVED {out_png} ({canvas.size[0]}x{canvas.size[1]}, {os.path.getsize(out_png)/1e6:.2f} MB)", flush=True)


# ==============================================================================
# Drive Asset Conversion (14 assets -> Unity FBX + extracted PBR PNGs)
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
        tmp = f"/tmp/_p6_img_{tag}.png"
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
                    bsdf.inputs["Metallic"].default_value = 0.12
                    bsdf.inputs["Roughness"].default_value = 0.62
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
                        bsdf.inputs["Roughness"].default_value = 0.62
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

        # Drop stray studio backdrop cards from Sketchfab packs (e.g. Circle_BG_01_0)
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
            # Harmonize primary UV layer name before join so multi-mesh packs keep UVs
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

        write_fbx_meta(fbx_out, fbx_tpl, f"Models/EnvironmentKit/Phase6/{cid}.fbx")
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
# Full 16-Asset Cycles CPU Contact Sheet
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
    scene.render.resolution_x = 320
    scene.render.resolution_y = 320
    scene.render.image_settings.file_format = "PNG"
    scene.view_settings.view_transform = "Filmic"
    scene.view_settings.look = "Medium High Contrast"
    scene.view_settings.exposure = 0.38

    world = bpy.data.worlds.new("VyrSheet")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    bg.inputs["Color"].default_value = (0.055, 0.095, 0.072, 1.0)
    bg.inputs["Strength"].default_value = 0.96

    k = bpy.data.lights.new("Key", "SUN")
    k.energy = 3.8; k.color = (1.0, 0.95, 0.85); k.angle = math.radians(4.0)
    ko = bpy.data.objects.new("Key", k); scene.collection.objects.link(ko)
    ko.rotation_euler = (math.radians(50), math.radians(10), math.radians(38))

    fl = bpy.data.lights.new("Fill", "SUN")
    fl.energy = 1.5; fl.color = (0.60, 0.96, 0.72); fl.angle = math.radians(16.0)
    fo = bpy.data.objects.new("Fill", fl); scene.collection.objects.link(fo)
    fo.rotation_euler = (math.radians(65), 0, math.radians(-140))

    bpy.ops.mesh.primitive_circle_add(vertices=48, radius=10.0, fill_type="NGON", location=(0, 0, 0))
    ground = bpy.context.active_object
    gm = bpy.data.materials.new("Gnd")
    gm.use_nodes = True
    gb = gm.node_tree.nodes.get("Principled BSDF")
    gb.inputs["Base Color"].default_value = (0.06, 0.10, 0.07, 1.0)
    gb.inputs["Roughness"].default_value = 0.88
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
                        if any(t in ln for t in ("jade", "spore", "emit", "venom", "amber", "glass")):
                            em = bsdf.inputs.get("Emission Color") or bsdf.inputs.get("Emission")
                            if em and not em.is_linked and bsdf.inputs["Base Color"].is_linked:
                                m.node_tree.links.new(bsdf.inputs["Base Color"].links[0].from_socket, em)
                            if "Emission Strength" in bsdf.inputs and bsdf.inputs["Emission Strength"].default_value < 1.0:
                                bsdf.inputs["Emission Strength"].default_value = 2.0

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

    cols, rows = 4, 4
    tw, th, hdr = 320, 320, 56
    sheet = Image.new("RGB", (cols * tw, rows * th + hdr), (10, 18, 14))
    draw = ImageDraw.Draw(sheet)
    try:
        font_lg = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 22)
        font_sm = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 12)
        font_xs = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf", 11)
    except Exception:
        font_lg = font_sm = font_xs = ImageFont.load_default()

    draw.text((20, 16), f"PHASE 6 (SELVA DE VYR) ENVIRONMENT KIT — {len(tiles)}/16 FBX (14 Drive + 2 Custom AAA) | Cycles CPU",
              fill=(164, 248, 184), font=font_lg)

    for i, (cid, cat, is_custom, tp, polys, fbytes) in enumerate(tiles):
        x = (i % cols) * tw
        y = hdr + (i // cols) * th
        im = Image.open(tp).convert("RGB").resize((tw, th), Image.LANCZOS)
        sheet.paste(im, (x, y))
        cc = CATEGORY_COLORS.get(cat, (180, 180, 180))
        draw.rectangle([x, y, x + tw - 1, y + 22], fill=(9, 16, 12))
        draw.rectangle([x, y, x + 5, y + 22], fill=cc)
        label = cid + (" *" if is_custom else "")
        draw.text((x + 10, y + 4), label[:32], fill=(244, 252, 246), font=font_sm)
        tag = f"{cat} | {polys/1000.0:.1f}k tri | {fbytes/1024:.0f} KB"
        draw.rectangle([x, y + th - 19, x + tw - 1, y + th - 1], fill=(9, 16, 12))
        draw.text((x + 8, y + th - 16), tag, fill=cc, font=font_xs)
        draw.rectangle([x, y, x + tw - 1, y + th - 1], outline=(40, 66, 50), width=1)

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
    ensure_folder_meta(OUT_MODELS, "Models/EnvironmentKit/Phase6")
    ensure_folder_meta(os.path.dirname(OUT_TEXTURES), "Textures/EnvironmentKit")
    ensure_folder_meta(OUT_TEXTURES, "Textures/EnvironmentKit/Phase6")
    fbx_tpl, tex_tpl = load_meta_templates()

    if step == "convert_drive":
        convert_drive_assets(fbx_tpl, tex_tpl)
    elif step == "custom_pass1":
        import bpy
        tex_paths = generate_custom_pbr_textures(tex_tpl)
        bpy.ops.wm.read_factory_settings(use_empty=True)
        mats = _build_material_library(tex_paths, pass_num=1)
        objs = build_stained_glass_nursery_egg(mats, pass_num=1)
        _finalize_and_export(objs, "vy_custom_stained_glass_nursery_egg", 6.0, "height", fbx_tpl)

        bpy.ops.wm.read_factory_settings(use_empty=True)
        mats = _build_material_library(tex_paths, pass_num=1)
        objs = build_canopy_root_bridge_span(mats, pass_num=1)
        _finalize_and_export(objs, "vy_custom_canopy_root_bridge_span", 12.0, "span_x", fbx_tpl)
        render_custom_pair(PASS1_IMG, "PASS 1")
    elif step == "custom_pass2":
        import bpy
        tex_paths = generate_custom_pbr_textures(tex_tpl)
        bpy.ops.wm.read_factory_settings(use_empty=True)
        mats = _build_material_library(tex_paths, pass_num=2)
        objs = build_stained_glass_nursery_egg(mats, pass_num=2)
        _finalize_and_export(objs, "vy_custom_stained_glass_nursery_egg", 6.0, "height", fbx_tpl)

        bpy.ops.wm.read_factory_settings(use_empty=True)
        mats = _build_material_library(tex_paths, pass_num=2)
        objs = build_canopy_root_bridge_span(mats, pass_num=2)
        _finalize_and_export(objs, "vy_custom_canopy_root_bridge_span", 12.0, "span_x", fbx_tpl)
        render_custom_pair(PASS2_IMG, "PASS 2 (AAA REFINED)")
    elif step == "contact_sheet":
        render_contact_sheet()
    else:
        raise ValueError(f"Unknown step: {step}")


if __name__ == "__main__":
    main()
