#!/usr/bin/env python3
"""
Blender 4.0.2 headless pipeline for Phase 10 (Coracao Estilhacado de ANU) & Epilogue (Porto Livre de ANU) Kit:
  - 14 Google Drive assets (3 Master v5 Endgame FBXs + 4 Secret Throne FBXs +
    4 Secret Draconis FBXs + 3 Drive Interior FBXs)
    -> Unity-ready FBXs (< 2.5 MB, grounded at Y=0) + external PBR PNG textures
  - 4 custom Blender-sculpted AAA hero assets (mandatory Pass 1 -> critique -> Pass 2):
      1. f10_custom_ten_heroes_memorial_arch (~12.0 m tall)
      2. f10_custom_golden_past_wing_obelisk (~11.0 m tall)
      3. f10_custom_crystal_future_conduit (~11.0 m tall)
      4. f10_custom_porto_livre_fountain_plaza (~9.0 m diameter x 6.5 m tall)
  - 4 Phase 2 cross-phase reuses (referenced in-place, NO copy):
      vm_ancient_rotunda, vm_wooden_pier, vm_harbor_lantern, vm_banyan_tree
  - Deterministic MD5 Unity .meta files + full global GUID collision audit
  - Cycles CPU renders: phase10_custom_pass1.png, phase10_custom_pass2.png, phase10_kit_contact_sheet.png

Usage:
  env -u PYTHONPATH -u PYTHONHOME /usr/bin/blender --background --python BlenderSource/Scripts/build_phase10_coracaoanu_kit.py -- --step=convert_drive
  env -u PYTHONPATH -u PYTHONHOME /usr/bin/blender --background --python BlenderSource/Scripts/build_phase10_coracaoanu_kit.py -- --step=custom_pass1
  env -u PYTHONPATH -u PYTHONHOME /usr/bin/blender --background --python BlenderSource/Scripts/build_phase10_coracaoanu_kit.py -- --step=custom_pass2
  env -u PYTHONPATH -u PYTHONHOME /usr/bin/blender --background --python BlenderSource/Scripts/build_phase10_coracaoanu_kit.py -- --step=contact_sheet
  python3 BlenderSource/Scripts/build_phase10_coracaoanu_kit.py -- --step=verify
"""

import hashlib
import json
import math
import os
import re
import sys

REPO_ROOT = "/home/antigravity/maykecorrea/PlanetExplorer"
OUT_MODELS = os.path.join(REPO_ROOT, "Game/Assets/Resources/Models/EnvironmentKit/Phase10")
OUT_TEXTURES = os.path.join(REPO_ROOT, "Game/Assets/Resources/Textures/EnvironmentKit/Phase10")
ASSETS_ROOT = os.path.join(REPO_ROOT, "Game/Assets")

RAW_DIR = "/tmp/p10_drive"
TILES_DIR = "/tmp/p10_work/contact_tiles"
REPORT_PATH = "/tmp/p10_work/conversion_report.json"

ARTIFACT_DIR = "/home/antigravity/.gemini/jetski/brain/v1/default/jetski_remote_agents_3p_devbox/983b108c-e908-451b-a069-fa2ba65ec636"
PASS1_IMG = os.path.join(ARTIFACT_DIR, "phase10_custom_pass1.png")
PASS2_IMG = os.path.join(ARTIFACT_DIR, "phase10_custom_pass2.png")
CONTACT_SHEET_PATH = os.path.join(ARTIFACT_DIR, "phase10_kit_contact_sheet.png")

MAX_FBX_BYTES = int(2.40 * 1024 * 1024)
MAX_CUSTOM_FBX_BYTES = int(1.92 * 1024 * 1024)
MAX_PNG_TEX_BYTES = int(1.85 * 1024 * 1024)

# (id, raw_filename, source_name, category, target_tris, tex_max, is_foliage, scale_mode, target_dim)
DRIVE_ASSETS = [
    # 3 Master v5 Endgame FBXs
    ("f10_convergence_throne_dais",   "f10_convergence_throne_dais.fbx",   "f10_convergence_throne_dais",   "BossArena",    24000, 1024, False, "keep",   8.8),
    ("f10_cosmic_butterfly_monument", "f10_cosmic_butterfly_monument.fbx", "f10_cosmic_butterfly_monument", "Landmark",     24000, 1024, False, "keep",  11.0),
    ("f10_tri_vision_temporal_arch",  "f10_tri_vision_temporal_arch.fbx",  "f10_tri_vision_temporal_arch",  "Architecture", 22000, 1024, False, "keep",  10.4),
    # 4 Master v5 Secret Throne FBXs
    ("sec_throne_celestial_seat",     "sec_throne_celestial_seat.fbx",     "sec_throne_celestial_seat",     "Landmark",     22000, 1024, False, "keep",   6.5),
    ("sec_throne_constellation_arch", "sec_throne_constellation_arch.fbx", "sec_throne_constellation_arch", "Architecture", 22000, 1024, False, "keep",  10.2),
    ("sec_throne_star_pillar_tall",   "sec_throne_star_pillar_tall.fbx",   "sec_throne_star_pillar_tall",   "Architecture", 20000, 1024, False, "keep",   9.6),
    ("sec_throne_zodiac_floor_4m",    "sec_throne_zodiac_floor_4m.fbx",    "sec_throne_zodiac_floor_4m",    "Architecture", 16000, 1024, False, "keep",   4.2),
    # 4 Master v5 Secret Draconis FBXs
    ("sec_drac_floating_scale_mesa",  "sec_drac_floating_scale_mesa.fbx",  "sec_drac_floating_scale_mesa",  "RockCliff",    20000, 1024, False, "keep",   7.5),
    ("sec_drac_nebula_vent_spire",    "sec_drac_nebula_vent_spire.fbx",    "sec_drac_nebula_vent_spire",    "Crystal",      20000, 1024, False, "keep",   9.2),
    ("sec_drac_ribcage_cathedral_arch", "sec_drac_ribcage_cathedral_arch.fbx", "sec_drac_ribcage_cathedral_arch", "Architecture", 22000, 1024, False, "keep", 10.6),
    ("sec_drac_star_egg_nest",        "sec_drac_star_egg_nest.fbx",        "sec_drac_star_egg_nest",        "Landmark",     20000, 1024, False, "keep",   5.8),
    # 3 Drive Interiors
    ("f10_ritual_altar_dais",         "f10_ritual_altar_dais.fbx",         "int_ritual_altar_dais",         "BossArena",    22000, 1024, False, "keep",   5.5),
    ("f10_stairs_balustrade_4m",      "f10_stairs_balustrade_4m.fbx",      "int_stairs_balustrade_4m",      "Architecture", 18000, 1024, False, "keep",   4.2),
    ("f10_wall_banner_standard",      "f10_wall_banner_standard.fbx",      "int_wall_banner_standard",      "PropClutter",  14000, 1024, False, "keep",   4.0),
]

CUSTOM_ASSETS = [
    ("f10_custom_ten_heroes_memorial_arch", "custom_ten_heroes_memorial_arch", "CustomHero", 12.0, "height"),
    ("f10_custom_golden_past_wing_obelisk", "custom_golden_past_wing_obelisk", "CustomHero", 11.0, "height"),
    ("f10_custom_crystal_future_conduit",   "custom_crystal_future_conduit",   "CustomHero", 11.0, "height"),
    ("f10_custom_porto_livre_fountain_plaza", "custom_porto_livre_fountain_plaza", "CustomHero", 6.5, "height"),
]

PHASE2_REUSES = [
    "vm_ancient_rotunda",
    "vm_wooden_pier",
    "vm_harbor_lantern",
    "vm_banyan_tree",
]

ALL_IDS = [(a[0], a[3], False) for a in DRIVE_ASSETS] + [(c[0], c[2], True) for c in CUSTOM_ASSETS]

CATEGORY_COLORS = {
    "BossArena":    (255, 168, 92),
    "Architecture": (244, 212, 146),
    "Landmark":     (248, 178, 162),
    "RockCliff":    (168, 184, 208),
    "Crystal":      (108, 224, 248),
    "PropClutter":  (228, 186, 134),
    "CustomHero":   (255, 224, 118),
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
    phase10_count = 0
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
            if "EnvironmentKit/Phase10" in rel or "CoracaoAnuPhase10DriveAssetCatalog" in rel:
                phase10_count += 1
            if g in seen:
                dups.append((g, seen[g], rel))
            else:
                seen[g] = rel

    print(f"META CHECK: scanned {len(seen)} unique GUIDs ({phase10_count} Phase10 metas). Collisions: {len(dups)}")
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
        print(f"  FBX {cid:40s} | {sz/1e6:5.2f} MB | cat={cat}{' (CUSTOM)' if is_custom else ''}")

    tex_files = [
        f for f in os.listdir(OUT_TEXTURES)
        if f.lower().endswith((".png", ".jpg", ".jpeg"))
    ] if os.path.isdir(OUT_TEXTURES) else []
    tex_total = sum(os.path.getsize(os.path.join(OUT_TEXTURES, f)) for f in tex_files)
    tex_no_meta = [f for f in tex_files if not os.path.exists(os.path.join(OUT_TEXTURES, f + ".meta"))]

    print(f"FBX SUMMARY: {len(ALL_IDS)-len(missing)}/{len(ALL_IDS)} present | total {fbx_total/1e6:.2f} MB | max {fbx_max[1]}={fbx_max[0]/1e6:.2f} MB")
    print(f"TEX SUMMARY: {len(tex_files)} textures | total {tex_total/1e6:.2f} MB | missing .meta: {len(tex_no_meta)}")

    # Check exported textures for accidental magenta pixels
    bad_tex = []
    for tf in tex_files:
        tp = os.path.join(OUT_TEXTURES, tf)
        if "_normal" in tf.lower() or "_metallic" in tf.lower() or "_roughness" in tf.lower():
            continue
        mr = check_magenta_ratio(tp)
        if mr > 0.002:
            bad_tex.append((tf, mr))
    print(f"TEX MAGENTA CHECK: {len(bad_tex)} flagged")
    for tf, mr in bad_tex[:10]:
        print(f"  WARN MAGENTA TEX: {tf} -> {mr*100:.3f}%")

    # Verify Phase 2 reuses exist without duplication
    for p2_id in PHASE2_REUSES:
        p2_path = os.path.join(REPO_ROOT, "Game/Assets/Resources/Models/EnvironmentKit/Phase2", f"{p2_id}.fbx")
        p10_dup = os.path.join(OUT_MODELS, f"{p2_id}.fbx")
        if not os.path.exists(p2_path):
            raise RuntimeError(f"Missing Phase 2 reuse FBX: {p2_path}")
        if os.path.exists(p10_dup):
            raise RuntimeError(f"Phase 2 reuse must NOT be copied into Phase 10: {p10_dup}")
    print(f"PHASE 2 REUSES OK: {', '.join(PHASE2_REUSES)} (referenced in-place, zero copies)")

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
        raise RuntimeError("Phase 10 verification failed!")
    print("PHASE 10 VERIFY: ALL OK")


# ==============================================================================
# Procedural 1K PBR Texture Synthesis for Custom Phase 10 & Epilogue Heroes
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

    # 1. Monumental White Marble (cool alabaster-white with delicate warm rose-gray veins)
    n1 = _fbm_2d(sz, sz, 1001, freqs=(4, 8, 16, 32, 64))
    n2 = _fbm_2d(sz, sz, 1002, freqs=(8, 16, 32, 64))
    vw = np.abs(np.sin((xx * 2.8 + yy * 2.1 + n1 * 2.7) * math.pi))
    vein = np.clip(1.0 - vw / 0.16, 0.0, 1.0) ** 2.2
    vein_soft = np.clip(1.0 - vw / 0.42, 0.0, 1.0) ** 1.4
    wr = 0.94 - n2 * 0.06 - vein_soft * 0.05 - vein * 0.06
    wg = 0.92 - n2 * 0.07 - vein_soft * 0.08 - vein * 0.14
    wb = 0.89 - n2 * 0.07 - vein_soft * 0.09 - vein * 0.16
    paths["wmarble_albedo"] = _save_tex(np.clip(np.stack([wr, wg, wb], -1) * 255, 0, 255).astype(np.uint8),
                                        os.path.join(OUT_TEXTURES, "f10_custom_white_marble_albedo.png"), tex_tpl, "albedo")
    paths["wmarble_normal"] = _save_tex(_height_to_normal(n2 * 0.36 - vein * 0.42, 1.7),
                                        os.path.join(OUT_TEXTURES, "f10_custom_white_marble_normal.png"), tex_tpl, "normal")
    wm = np.zeros((sz, sz, 4), dtype=np.uint8)
    wm[:, :, 3] = np.clip((0.74 - n2 * 0.16) * 255.0, 0, 255).astype(np.uint8)
    paths["wmarble_metallic"] = _save_tex(wm, os.path.join(OUT_TEXTURES, "f10_custom_white_marble_metallic.png"), tex_tpl, "metallic", "RGBA")

    # 2. Champagne Rose-Gold (warm satin rose-copper gold — strictly zero magenta: G >= 0.44)
    nr1 = _fbm_2d(sz, sz, 1011, freqs=(6, 12, 24, 48))
    nr2 = _fbm_2d(sz, sz, 1012, freqs=(12, 24, 48, 96))
    pat = np.clip((nr1 - 0.60) * 2.4, 0.0, 1.0) ** 1.6
    rgr = (0.91 - nr2 * 0.09) * (1.0 - pat) + 0.50 * pat
    rgg = (0.61 - nr2 * 0.08) * (1.0 - pat) + 0.30 * pat
    rgb = (0.48 - nr2 * 0.07) * (1.0 - pat) + 0.24 * pat
    paths["rosegold_albedo"] = _save_tex(np.clip(np.stack([rgr, rgg, rgb], -1) * 255, 0, 255).astype(np.uint8),
                                         os.path.join(OUT_TEXTURES, "f10_custom_rose_gold_albedo.png"), tex_tpl, "albedo")
    paths["rosegold_normal"] = _save_tex(_height_to_normal(nr2 * 0.65 + nr1 * 0.35, 1.9),
                                         os.path.join(OUT_TEXTURES, "f10_custom_rose_gold_normal.png"), tex_tpl, "normal")
    rgm = np.zeros((sz, sz, 4), dtype=np.uint8)
    mv = np.clip((0.95 * (1.0 - pat) + 0.55 * pat) * 255.0, 0, 255).astype(np.uint8)
    rgm[:, :, 0] = mv; rgm[:, :, 1] = mv; rgm[:, :, 2] = mv
    rgm[:, :, 3] = np.clip((0.84 * (1.0 - pat) + 0.45 * pat) * 255.0, 0, 255).astype(np.uint8)
    paths["rosegold_metallic"] = _save_tex(rgm, os.path.join(OUT_TEXTURES, "f10_custom_rose_gold_metallic.png"), tex_tpl, "metallic", "RGBA")

    # 3. Laurel Bronze (rich antique olive-gold bronze for wreaths & harbor trim)
    nb1 = _fbm_2d(sz, sz, 1021, freqs=(4, 8, 16, 32, 64))
    nb2 = _fbm_2d(sz, sz, 1022, freqs=(10, 20, 40, 80))
    bpat = np.clip((nb1 - 0.56) * 2.2, 0.0, 1.0) ** 1.5
    brr = (0.76 - nb2 * 0.12) * (1.0 - bpat) + 0.24 * bpat
    brg = (0.58 - nb2 * 0.10) * (1.0 - bpat) + 0.22 * bpat
    brb = (0.28 - nb2 * 0.06) * (1.0 - bpat) + 0.14 * bpat
    paths["bronze_albedo"] = _save_tex(np.clip(np.stack([brr, brg, brb], -1) * 255, 0, 255).astype(np.uint8),
                                       os.path.join(OUT_TEXTURES, "f10_custom_sunlit_bronze_albedo.png"), tex_tpl, "albedo")
    paths["bronze_normal"] = _save_tex(_height_to_normal(nb2 * 0.70 + nb1 * 0.30, 2.5),
                                       os.path.join(OUT_TEXTURES, "f10_custom_sunlit_bronze_normal.png"), tex_tpl, "normal")
    brm = np.zeros((sz, sz, 4), dtype=np.uint8)
    bmv = np.clip((0.90 * (1.0 - bpat) + 0.42 * bpat) * 255.0, 0, 255).astype(np.uint8)
    brm[:, :, 0] = bmv; brm[:, :, 1] = bmv; brm[:, :, 2] = bmv
    brm[:, :, 3] = np.clip((0.78 * (1.0 - bpat) + 0.36 * bpat) * 255.0, 0, 255).astype(np.uint8)
    paths["bronze_metallic"] = _save_tex(brm, os.path.join(OUT_TEXTURES, "f10_custom_sunlit_bronze_metallic.png"), tex_tpl, "metallic", "RGBA")

    # 4. Golden Sandstone (warm carved desert-temple sandstone with subtle strata)
    ns1 = _fbm_2d(sz, sz, 1031, freqs=(4, 8, 16, 32, 64))
    ns2 = _fbm_2d(sz, sz, 1032, freqs=(12, 24, 48, 96))
    strata = np.sin((yy * 18.0 + ns1 * 1.4) * math.pi) * 0.5 + 0.5
    ssr = 0.87 - ns2 * 0.11 - strata * 0.08
    ssg = 0.69 - ns2 * 0.11 - strata * 0.10
    ssb = 0.40 - ns2 * 0.09 - strata * 0.08
    paths["sandstone_albedo"] = _save_tex(np.clip(np.stack([ssr, ssg, ssb], -1) * 255, 0, 255).astype(np.uint8),
                                          os.path.join(OUT_TEXTURES, "f10_custom_golden_sandstone_albedo.png"), tex_tpl, "albedo")
    paths["sandstone_normal"] = _save_tex(_height_to_normal(strata * 0.45 + ns2 * 0.55, 3.2),
                                          os.path.join(OUT_TEXTURES, "f10_custom_golden_sandstone_normal.png"), tex_tpl, "normal")
    ssm = np.zeros((sz, sz, 4), dtype=np.uint8)
    ssm[:, :, 3] = np.clip((0.28 + (1.0 - ns2) * 0.18) * 255.0, 0, 255).astype(np.uint8)
    paths["sandstone_metallic"] = _save_tex(ssm, os.path.join(OUT_TEXTURES, "f10_custom_golden_sandstone_metallic.png"), tex_tpl, "metallic", "RGBA")

    # 5. Warm Amber Memory Core / Lantern Glow
    na1 = _fbm_2d(sz, sz, 1041, freqs=(4, 8, 16, 32))
    na2 = _fbm_2d(sz, sz, 1042, freqs=(8, 16, 32, 64))
    ar = np.clip(0.98 - na2 * 0.04, 0.0, 1.0)
    ag = np.clip(0.64 + na1 * 0.22 - na2 * 0.06, 0.0, 1.0)
    ab = np.clip(0.16 + na2 * 0.22, 0.0, 1.0)
    amb = np.clip(np.stack([ar, ag, ab], -1) * 255, 0, 255).astype(np.uint8)
    paths["amber_albedo"] = _save_tex(amb, os.path.join(OUT_TEXTURES, "f10_custom_amber_core_albedo.png"), tex_tpl, "albedo")
    paths["amber_emissive"] = _save_tex(amb, os.path.join(OUT_TEXTURES, "f10_custom_amber_core_emissive.png"), tex_tpl, "emissive")

    # 6. Brushed Platinum (sleek cool silver-titanium with fine directional grain)
    np1 = _fbm_2d(sz, sz, 1051, freqs=(4, 8, 16, 32))
    brush = np.sin(xx * 180.0 * math.pi + np1 * 2.0) * 0.5 + 0.5
    plr = 0.78 - np1 * 0.08 - brush * 0.05
    plg = 0.82 - np1 * 0.07 - brush * 0.04
    plb = 0.88 - np1 * 0.06 - brush * 0.03
    paths["platinum_albedo"] = _save_tex(np.clip(np.stack([plr, plg, plb], -1) * 255, 0, 255).astype(np.uint8),
                                         os.path.join(OUT_TEXTURES, "f10_custom_brushed_platinum_albedo.png"), tex_tpl, "albedo")
    paths["platinum_normal"] = _save_tex(_height_to_normal(brush * 0.35 + np1 * 0.25, 1.5),
                                         os.path.join(OUT_TEXTURES, "f10_custom_brushed_platinum_normal.png"), tex_tpl, "normal")
    plm = np.zeros((sz, sz, 4), dtype=np.uint8)
    plmv = np.clip((0.92 - np1 * 0.08) * 255.0, 0, 255).astype(np.uint8)
    plm[:, :, 0] = plmv; plm[:, :, 1] = plmv; plm[:, :, 2] = plmv
    plm[:, :, 3] = np.clip((0.86 - brush * 0.14) * 255.0, 0, 255).astype(np.uint8)
    paths["platinum_metallic"] = _save_tex(plm, os.path.join(OUT_TEXTURES, "f10_custom_brushed_platinum_metallic.png"), tex_tpl, "metallic", "RGBA")

    # 7. Iridescent Quantum Cyan Crystal (vivid aqua-cyan shimmering toward soft ice-blue, zero magenta)
    nc1 = _fbm_2d(sz, sz, 1061, freqs=(4, 8, 16, 32))
    nc2 = _fbm_2d(sz, sz, 1062, freqs=(8, 16, 32, 64))
    cr = np.clip(0.10 + nc1 * 0.20 + nc2 * 0.12, 0.0, 0.45)
    cg = np.clip(0.76 + nc1 * 0.18 + nc2 * 0.06, 0.0, 1.0)
    cb = np.clip(0.92 + nc2 * 0.08, 0.0, 1.0)
    cy = np.clip(np.stack([cr, cg, cb], -1) * 255, 0, 255).astype(np.uint8)
    paths["cyan_albedo"] = _save_tex(cy, os.path.join(OUT_TEXTURES, "f10_custom_quantum_cyan_albedo.png"), tex_tpl, "albedo")
    paths["cyan_normal"] = _save_tex(_height_to_normal(nc1 * 0.5 + nc2 * 0.5, 2.6),
                                     os.path.join(OUT_TEXTURES, "f10_custom_quantum_cyan_normal.png"), tex_tpl, "normal")
    paths["cyan_emissive"] = _save_tex(cy, os.path.join(OUT_TEXTURES, "f10_custom_quantum_cyan_emissive.png"), tex_tpl, "emissive")
    cym = np.zeros((sz, sz, 4), dtype=np.uint8)
    cym[:, :, 3] = np.clip((0.90 + nc1 * 0.08) * 255.0, 0, 255).astype(np.uint8)
    paths["cyan_metallic"] = _save_tex(cym, os.path.join(OUT_TEXTURES, "f10_custom_quantum_cyan_metallic.png"), tex_tpl, "metallic", "RGBA")

    # 8. Harbor Turquoise Crystal / Fountain Water (sunlit tropical sea-glass aqua)
    nt1 = _fbm_2d(sz, sz, 1071, freqs=(4, 8, 16, 32, 64))
    nt2 = _fbm_2d(sz, sz, 1072, freqs=(8, 16, 32, 64))
    caustic = np.clip(np.abs(np.sin((xx * 6.0 + nt1 * 2.5) * math.pi) * np.sin((yy * 6.0 + nt2 * 2.5) * math.pi)), 0.0, 1.0) ** 0.55
    tr = np.clip(0.08 + caustic * 0.24, 0.0, 0.42)
    tg = np.clip(0.62 + nt1 * 0.16 + caustic * 0.20, 0.0, 1.0)
    tb = np.clip(0.74 + nt2 * 0.14 + caustic * 0.12, 0.0, 1.0)
    tq = np.clip(np.stack([tr, tg, tb], -1) * 255, 0, 255).astype(np.uint8)
    paths["turq_albedo"] = _save_tex(tq, os.path.join(OUT_TEXTURES, "f10_custom_turquoise_basin_albedo.png"), tex_tpl, "albedo")
    paths["turq_normal"] = _save_tex(_height_to_normal(caustic * 0.65 + nt2 * 0.35, 2.2),
                                     os.path.join(OUT_TEXTURES, "f10_custom_turquoise_basin_normal.png"), tex_tpl, "normal")
    paths["turq_emissive"] = _save_tex(np.clip(tq * 0.55, 0, 255).astype(np.uint8),
                                       os.path.join(OUT_TEXTURES, "f10_custom_turquoise_basin_emissive.png"), tex_tpl, "emissive")
    tqm = np.zeros((sz, sz, 4), dtype=np.uint8)
    tqm[:, :, 3] = np.clip((0.92 + caustic * 0.06) * 255.0, 0, 255).astype(np.uint8)
    paths["turq_metallic"] = _save_tex(tqm, os.path.join(OUT_TEXTURES, "f10_custom_turquoise_basin_metallic.png"), tex_tpl, "metallic", "RGBA")

    # 9. Starlight Crest White-Gold Radiance (for Memorial Arch floating emblem)
    nst = _fbm_2d(sz, sz, 1081, freqs=(4, 8, 16, 32))
    sr = np.clip(0.96 + nst * 0.04, 0.0, 1.0)
    sg = np.clip(0.88 + nst * 0.10, 0.0, 1.0)
    sb = np.clip(0.68 + nst * 0.24, 0.0, 1.0)
    st = np.clip(np.stack([sr, sg, sb], -1) * 255, 0, 255).astype(np.uint8)
    paths["star_albedo"] = _save_tex(st, os.path.join(OUT_TEXTURES, "f10_custom_starlight_albedo.png"), tex_tpl, "albedo")
    paths["star_emissive"] = _save_tex(st, os.path.join(OUT_TEXTURES, "f10_custom_starlight_emissive.png"), tex_tpl, "emissive")

    # 10. Sunlit Harbor Limestone Coping (warm ivory coastal travertine for Porto Livre plaza)
    nl1 = _fbm_2d(sz, sz, 1091, freqs=(4, 8, 16, 32, 64))
    nl2 = _fbm_2d(sz, sz, 1092, freqs=(12, 24, 48, 96))
    lr = 0.88 - nl1 * 0.08 - nl2 * 0.05
    lg = 0.83 - nl1 * 0.09 - nl2 * 0.05
    lb = 0.72 - nl1 * 0.10 - nl2 * 0.06
    paths["harbor_stone_albedo"] = _save_tex(np.clip(np.stack([lr, lg, lb], -1) * 255, 0, 255).astype(np.uint8),
                                             os.path.join(OUT_TEXTURES, "f10_custom_harbor_stone_albedo.png"), tex_tpl, "albedo")
    paths["harbor_stone_normal"] = _save_tex(_height_to_normal(nl1 * 0.45 + nl2 * 0.55, 2.8),
                                             os.path.join(OUT_TEXTURES, "f10_custom_harbor_stone_normal.png"), tex_tpl, "normal")
    hsm = np.zeros((sz, sz, 4), dtype=np.uint8)
    hsm[:, :, 3] = np.clip((0.36 + (1.0 - nl2) * 0.22) * 255.0, 0, 255).astype(np.uint8)
    paths["harbor_stone_metallic"] = _save_tex(hsm, os.path.join(OUT_TEXTURES, "f10_custom_harbor_stone_metallic.png"), tex_tpl, "metallic", "RGBA")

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
    em_scale = 1.0 if pass_num == 1 else 0.82
    return {
        "wmarble":   _make_pbr_mat("Mat_F10WhiteMarble",     tex_paths["wmarble_albedo"],      tex_paths["wmarble_normal"],      metallic=0.05, roughness=0.26),
        "rosegold":  _make_pbr_mat("Mat_F10RoseGold",        tex_paths["rosegold_albedo"],     tex_paths["rosegold_normal"],     metallic=0.92, roughness=0.22),
        "bronze":    _make_pbr_mat("Mat_F10SunlitBronze",    tex_paths["bronze_albedo"],       tex_paths["bronze_normal"],       metallic=0.88, roughness=0.26),
        "sandstone": _make_pbr_mat("Mat_F10GoldenSandstone", tex_paths["sandstone_albedo"],    tex_paths["sandstone_normal"],    metallic=0.04, roughness=0.58),
        "amber":     _make_pbr_mat("Mat_F10AmberCore",       tex_paths["amber_albedo"],        None,                             tex_paths["amber_emissive"], metallic=0.04, roughness=0.16, emission_strength=2.9 * em_scale),
        "platinum":  _make_pbr_mat("Mat_F10BrushedPlatinum", tex_paths["platinum_albedo"],     tex_paths["platinum_normal"],     metallic=0.94, roughness=0.20),
        "cyan":      _make_pbr_mat("Mat_F10QuantumCyan",     tex_paths["cyan_albedo"],         tex_paths["cyan_normal"],         tex_paths["cyan_emissive"],  metallic=0.10, roughness=0.14, emission_strength=2.6 * em_scale),
        "turq":      _make_pbr_mat("Mat_F10TurquoiseBasin",  tex_paths["turq_albedo"],         tex_paths["turq_normal"],         tex_paths["turq_emissive"],  metallic=0.08, roughness=0.12, emission_strength=0.65 if pass_num == 1 else 0.78),
        "star":      _make_pbr_mat("Mat_F10Starlight",       tex_paths["star_albedo"],         None,                             tex_paths["star_emissive"],  metallic=0.06, roughness=0.14, emission_strength=2.8 * em_scale),
        "hstone":    _make_pbr_mat("Mat_F10HarborStone",     tex_paths["harbor_stone_albedo"], tex_paths["harbor_stone_normal"], metallic=0.02, roughness=0.52),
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


def _add_torus(bm, center, major_r, minor_r, maj_segs=48, min_segs=12, rot_euler=(0, 0, 0), arc_start=0.0, arc_end=2.0 * math.pi):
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


def _add_tube_along_points(bm, points, radii, segs=10):
    from mathutils import Vector
    n = len(points)
    rings = []
    for i, (pt, rad) in enumerate(zip(points, radii)):
        if i == 0:
            tan = (points[1] - points[0]).normalized()
        elif i == n - 1:
            tan = (points[-1] - points[-2]).normalized()
        else:
            tan = (points[i + 1] - points[i - 1]).normalized()
        if tan.length < 1e-6:
            tan = Vector((0, 0, 1))
        ref = Vector((0, 0, 1)) if abs(tan.z) < 0.9 else Vector((1, 0, 0))
        u = tan.cross(ref).normalized()
        v = tan.cross(u).normalized()
        ring = []
        for s in range(segs):
            a = s * 2.0 * math.pi / segs
            ring.append(pt + (u * math.cos(a) + v * math.sin(a)) * rad)
        rings.append(ring)
    _add_loft(bm, rings, cap_start=True, cap_end=True, uv_v_scale=2.0)


def _add_crystal_bipyramid(bm, center, radius_xy, half_h, segs=6, rot_euler=(0, 0, 0)):
    from mathutils import Euler, Vector
    rot_m = Euler(rot_euler, "XYZ").to_matrix()
    rings = []
    for zf, rf in ((-1.0, 0.02), (-0.52, 0.62), (0.0, 1.0), (0.52, 0.62), (1.0, 0.02)):
        ring = []
        for s in range(segs):
            a = s * 2.0 * math.pi / segs
            p = Vector((math.cos(a) * radius_xy * rf, math.sin(a) * radius_xy * rf, zf * half_h))
            ring.append(center + rot_m @ p)
        rings.append(ring)
    _add_loft(bm, rings, cap_start=True, cap_end=True, uv_v_scale=1.2)


# ==============================================================================
# Custom Hero 1: f10_custom_ten_heroes_memorial_arch (~12.0 m tall)
# Monumental white-marble & rose-gold triumphal arch flanked by 10 stepped hero
# plinth tablets, laurel bronze inlays, and floating starlight crest.
# ==============================================================================

def build_ten_heroes_memorial_arch(mats, pass_num=1):
    import bmesh
    from mathutils import Vector

    bm_m = bmesh.new()   # White marble
    bm_rg = bmesh.new()  # Rose-gold trim/capitals/astrolabe
    bm_br = bmesh.new()  # Laurel bronze inlays/wreaths
    bm_st = bmesh.new()  # Floating starlight crest/accents

    # 1. Grounded monumental stepped triumphal dais
    _add_box(bm_m,  Vector((0, 0, 0.16)), (12.8, 5.2, 0.32), bevel_amt=0.05)
    _add_box(bm_rg, Vector((0, 0, 0.33)), (12.6, 5.0, 0.05), bevel_amt=0.01)
    _add_box(bm_m,  Vector((0, 0, 0.50)), (11.6, 4.3, 0.30), bevel_amt=0.04)
    _add_box(bm_rg, Vector((0, 0, 0.66)), (11.4, 4.1, 0.05), bevel_amt=0.01)
    # Front/back grand steps through arch
    for sy in (-1, 1):
        _add_box(bm_m,  Vector((0, sy * 2.75, 0.14)), (5.4, 0.65, 0.28), bevel_amt=0.03)
        _add_box(bm_rg, Vector((0, sy * 3.06, 0.26)), (5.32, 0.06, 0.05))
        _add_box(bm_m,  Vector((0, sy * 2.30, 0.36)), (4.8, 0.55, 0.24), bevel_amt=0.03)

    # Pass 2: star-mosaic bronze medallion flush on threshold floor
    if pass_num >= 2:
        _add_torus(bm_rg, Vector((0, 0, 0.69)), 1.35, 0.036, maj_segs=36, min_segs=8, rot_euler=(math.pi * 0.5, 0, 0))
        _add_torus(bm_br, Vector((0, 0, 0.692)), 0.92, 0.028, maj_segs=32, min_segs=8, rot_euler=(math.pi * 0.5, 0, 0))
        _add_torus(bm_st, Vector((0, 0, 0.696)), 0.44, 0.024, maj_segs=24, min_segs=8, rot_euler=(math.pi * 0.5, 0, 0))

    # 2. Twin monumental piers framing a wide 4.4m clear triumphal archway
    pier_z0 = 0.68
    spring_z = 5.95
    arch_r = 2.60  # outer opening 5.2m -> inner pier faces at +-2.60m

    for sx in (-1, 1):
        px = sx * 3.85
        # Pier base plinth
        _add_box(bm_m,  Vector((px, 0, pier_z0 + 0.52)), (2.56, 3.06, 1.04), bevel_amt=0.06)
        _add_box(bm_rg, Vector((px, 0, pier_z0 + 1.08)), (2.70, 3.20, 0.12), bevel_amt=0.02)
        # Main marble pier block
        _add_box(bm_m,  Vector((px, 0, pier_z0 + 3.16)), (2.28, 2.74, 4.06), bevel_amt=0.05)
        # Engaged front/back fluted classical half-columns flanking pier corners
        for cy_s in (-1, 1):
            for ox_s in (-0.84, 0.84):
                col_x = px + ox_s
                col_y = cy_s * 1.40
                _add_cylinder_profile(bm_m, (col_x, col_y), [
                    (0.32, pier_z0 + 1.14),
                    (0.28, pier_z0 + 1.32),
                    (0.24, spring_z - 0.55),
                    (0.22, spring_z - 0.34),
                ], segs=20 if pass_num == 1 else 28, fluting=0.08, flute_n=12)
                # Rose-gold column collars & flared capital
                _add_torus(bm_rg, Vector((col_x, col_y, pier_z0 + 1.24)), 0.31, 0.032, maj_segs=20, min_segs=8, rot_euler=(math.pi * 0.5, 0, 0))
                _add_cylinder_profile(bm_rg, (col_x, col_y), [
                    (0.23, spring_z - 0.34),
                    (0.34, spring_z - 0.08),
                    (0.38, spring_z + 0.04),
                ], segs=16, fluting=0.10, flute_n=8)
            # Laurel bronze memorial plaque inside front/back recessed pier niche
            ny = cy_s * 1.38
            _add_box(bm_br, Vector((px, ny, pier_z0 + 3.12)), (1.18, 0.14, 2.10), bevel_amt=0.02)
            _add_box(bm_rg, Vector((px, ny + cy_s * 0.04, pier_z0 + 3.12)), (0.98, 0.08, 1.88), bevel_amt=0.015)
            # Glowing vertical starlight inlay in niche
            _add_box(bm_st, Vector((px, ny + cy_s * 0.075, pier_z0 + 3.16)), (0.14, 0.04, 1.25))
            if pass_num >= 2:
                _add_torus(bm_rg, Vector((px, ny + cy_s * 0.09, pier_z0 + 3.16)), 0.32, 0.032, maj_segs=24, min_segs=8, rot_euler=(0, 0, 0))
        # Pier impost cornice at arch spring line
        _add_box(bm_rg, Vector((px, 0, spring_z + 0.08)), (2.82, 3.30, 0.22), bevel_amt=0.03)
        _add_box(bm_m,  Vector((px, 0, spring_z + 0.30)), (2.68, 3.14, 0.24), bevel_amt=0.03)

    # 3. Monumental semicircular triumphal vault + clean continuous spandrel walls (ZERO z-fighting!)
    arch_center = Vector((0, 0, spring_z + 0.32))
    r_in = 2.66
    r_out = 3.74
    half_d = 1.35
    outer_w = 4.98
    top_z = arch_center.z + 3.55
    n_arc = 32 if pass_num == 1 else 40

    # Continuous lofted arch barrel vault (inner intrados + front/back arch face + outer extrados)
    for i in range(n_arc):
        a0 = i * math.pi / n_arc
        a1 = (i + 1) * math.pi / n_arc
        c0, s0 = math.cos(a0), math.sin(a0)
        c1, s1 = math.cos(a1), math.sin(a1)
        # Inner coffered arch band (clean radial wedge prism)
        p0_in = Vector((c0 * r_in, -half_d, arch_center.z + s0 * r_in))
        p1_in = Vector((c1 * r_in, -half_d, arch_center.z + s1 * r_in))
        p0_out = Vector((c0 * r_out, -half_d, arch_center.z + s0 * r_out))
        p1_out = Vector((c1 * r_out, -half_d, arch_center.z + s1 * r_out))
        dy_v = Vector((0, half_d * 2.0, 0))
        _add_loft(bm_m, [
            [p0_in, p0_out, p0_out + dy_v, p0_in + dy_v],
            [p1_in, p1_out, p1_out + dy_v, p1_in + dy_v],
        ], cap_start=(i == 0), cap_end=(i == n_arc - 1), uv_v_scale=0.5)

        # Clean flush spandrel wall strip from arch extrados strictly outward/upward (never crosses arch!)
        if abs(c0) >= 0.01 or abs(c1) >= 0.01:
            sx0 = outer_w if c0 >= 0 else -outer_w
            sx1 = outer_w if c1 >= 0 else -outer_w
            # Left and right halves meet cleanly at top center
            if (c0 >= 0 and c1 >= 0) or (c0 <= 0 and c1 <= 0):
                sp_d = half_d - 0.06
                dy_sp = Vector((0, sp_d * 2.0, 0))
                t0 = Vector((c0 * r_out, -sp_d, top_z))
                t1 = Vector((c1 * r_out, -sp_d, top_z))
                q0 = Vector((c0 * r_out, -sp_d, arch_center.z + s0 * r_out))
                q1 = Vector((c1 * r_out, -sp_d, arch_center.z + s1 * r_out))
                _add_loft(bm_m, [
                    [q0, t0, t0 + dy_sp, q0 + dy_sp],
                    [q1, t1, t1 + dy_sp, q1 + dy_sp],
                ], cap_start=False, cap_end=False, uv_v_scale=0.5)

        # Crisp rose-gold radial coffer ribs along inner soffit (correctly negated pitch!)
        if i % 4 == 0 and 0 < i < n_arc:
            am = a0
            ix = math.cos(am) * (r_in - 0.03)
            iz = arch_center.z + math.sin(am) * (r_in - 0.03)
            _add_box(bm_rg, Vector((ix, 0, iz)), (0.14, half_d * 2.08, 0.14), rot_euler=(0, -(am - math.pi * 0.5), 0), bevel_amt=0.015)

    # Outer pier spandrel wings from |x|=r_out (3.74) to outer_w (4.98)
    for sx in (-1, 1):
        _add_box(bm_m, Vector((sx * 4.36, 0, arch_center.z + 1.78)), (1.28, (half_d - 0.06) * 2.0, 3.55), bevel_amt=0.03)
        # Laurel bronze wreath inlays on front & back spandrels
        for sy in (-1, 1):
            wc = Vector((sx * 3.52, sy * (half_d + 0.06), arch_center.z + 2.52))
            _add_torus(bm_br, wc, 0.56, 0.052, maj_segs=28, min_segs=8, arc_start=-0.35, arc_end=math.pi + 0.35)
            n_leaf = 10 if pass_num == 1 else 14
            for li in range(n_leaf):
                la = -0.2 + li * (math.pi + 0.4) / max(1, n_leaf - 1)
                lx = wc.x + math.cos(la) * 0.60
                lz = wc.z + math.sin(la) * 0.60
                _add_box(bm_br, Vector((lx, wc.y + sy * 0.025, lz)), (0.20, 0.05, 0.10), rot_euler=(0, -(la - 0.55), 0), bevel_amt=0.01)

    # Rose-gold inner & outer arch molding trims (front & back)
    for sy in (-1, 1):
        _add_torus(bm_rg, Vector((0, sy * (half_d + 0.05), arch_center.z)), r_in,  0.11, maj_segs=40, min_segs=10, arc_start=0.0, arc_end=math.pi)
        _add_torus(bm_rg, Vector((0, sy * (half_d + 0.05), arch_center.z)), r_out, 0.09, maj_segs=40, min_segs=10, arc_start=0.0, arc_end=math.pi)
    # Keystone crest at arch crown
    _add_box(bm_rg, Vector((0, 0, arch_center.z + 3.20)), (0.86, half_d * 2.24, 1.12), bevel_amt=0.04)
    _add_crystal_bipyramid(bm_st, Vector((0, -(half_d + 0.20), arch_center.z + 3.22)), 0.22, 0.38, segs=6)
    _add_crystal_bipyramid(bm_st, Vector((0,  (half_d + 0.20), arch_center.z + 3.22)), 0.22, 0.38, segs=6)

    # 4. Monumental Attic Entablature & Crown Cornice
    ent_z = arch_center.z + 3.55
    _add_box(bm_rg, Vector((0, 0, ent_z)),        (10.50, 3.34, 0.24), bevel_amt=0.03)
    _add_box(bm_m,  Vector((0, 0, ent_z + 0.62)), (10.10, 3.04, 1.02), bevel_amt=0.05)
    # Rose-gold dentil frieze along attic front & back
    n_dent = 14 if pass_num == 1 else 24
    for di in range(n_dent):
        dx = -4.60 + di * (9.20 / max(1, n_dent - 1))
        for sy in (-1, 1):
            _add_box(bm_rg, Vector((dx, sy * 1.56, ent_z + 0.28)), (0.20, 0.12, 0.20))
    _add_box(bm_rg, Vector((0, 0, ent_z + 1.24)), (10.80, 3.52, 0.26), bevel_amt=0.03)
    _add_box(bm_m,  Vector((0, 0, ent_z + 1.50)), (9.40,  2.80, 0.30), bevel_amt=0.04)

    # Corner monumental bronze-marble finial pedestals above piers
    for sx in (-1, 1):
        _add_box(bm_m,  Vector((sx * 4.35, 0, ent_z + 1.82)), (1.10, 1.10, 0.54), bevel_amt=0.03)
        _add_cylinder_profile(bm_br, (sx * 4.35, 0), [
            (0.28, ent_z + 2.08), (0.44, ent_z + 2.40), (0.34, ent_z + 2.66), (0.14, ent_z + 2.84),
        ], segs=16)
        _add_crystal_bipyramid(bm_st, Vector((sx * 4.35, 0, ent_z + 3.02)), 0.16, 0.28, segs=6)

    # 5. Floating Starlight Crest hovering cleanly above the attic crown (apex ~12m+)
    crest_c = Vector((0, 0, ent_z + 3.05))
    _add_torus(bm_rg, crest_c, 1.16, 0.068, maj_segs=40, min_segs=10, rot_euler=(0, 0, 0))
    _add_torus(bm_rg, crest_c, 0.86, 0.046, maj_segs=36, min_segs=10, rot_euler=(math.radians(32), math.radians(24), 0))
    _add_crystal_bipyramid(bm_st, crest_c, 0.38, 0.86, segs=8)
    _add_torus(bm_br, crest_c, 0.52, 0.030, maj_segs=28, min_segs=8, rot_euler=(math.pi * 0.5, 0, 0))
    for ang_deg in (0, 90, 180, 270, 45, 135, 225, 315):
        a = math.radians(ang_deg)
        rlen = 0.72 if ang_deg % 90 == 0 else 0.48
        rc = crest_c + Vector((math.cos(a) * (0.58 + rlen * 0.45), 0, math.sin(a) * (0.58 + rlen * 0.45)))
        _add_box(bm_rg if ang_deg % 90 else bm_st, rc, (rlen, 0.07, 0.11), rot_euler=(0, -a, 0), bevel_amt=0.015)

    # 6. Ten Stepped Hero Plinth Tablets (5 left + 5 right with crisp spacing in a forward honor crescent)
    for side in (-1, 1):
        for idx in range(5):
            t = idx / 4.0
            tx = side * (6.15 + idx * 1.18)
            ty = -(0.55 + t * t * 2.85)  # smooth sweeping crescent curve toward viewer
            tz_step = (4 - idx) * 0.10   # graceful descending stepped cascade
            yaw = side * (0.14 + t * 0.42)
            # Stepped marble plinth base
            _add_box(bm_m,  Vector((tx, ty, 0.19 + tz_step * 0.5)), (0.98, 0.78, 0.38 + tz_step), rot_euler=(0, 0, -yaw), bevel_amt=0.03)
            _add_box(bm_rg, Vector((tx, ty, 0.40 + tz_step)),       (0.92, 0.72, 0.06),           rot_euler=(0, 0, -yaw), bevel_amt=0.01)
            # Upright hero tablet slab
            tab_h = 2.02 - t * 0.22
            tab_z = 0.44 + tz_step + tab_h * 0.5
            _add_box(bm_m,  Vector((tx, ty, tab_z)), (0.76, 0.32, tab_h), rot_euler=(0, 0, -yaw), bevel_amt=0.03)
            # Rose-gold top cap & bronze laurel medallion inlay cleanly on front face (-Y local)
            _add_box(bm_rg, Vector((tx, ty, tab_z + tab_h * 0.5 + 0.06)), (0.86, 0.40, 0.12), rot_euler=(0, 0, -yaw), bevel_amt=0.02)
            fwd = Vector((-math.sin(yaw), -math.cos(yaw), 0.0))
            _add_box(bm_br, Vector((tx, ty, tab_z + 0.04)) + fwd * 0.17, (0.52, 0.05, tab_h * 0.68), rot_euler=(0, 0, -yaw), bevel_amt=0.01)
            _add_torus(bm_rg, Vector((tx, ty, tab_z + 0.28)) + fwd * 0.21, 0.16, 0.022, maj_segs=18, min_segs=6, rot_euler=(0, 0, -yaw))
            # Tiny floating starlight spark above each of the 10 tablets
            _add_crystal_bipyramid(bm_st, Vector((tx, ty, tab_z + tab_h * 0.5 + 0.34)), 0.075, 0.15, segs=6)

    return [
        _bm_to_obj(bm_m,  "MemorialArch_WhiteMarble",    mats["wmarble"],  smooth=False, box_uv_scale=0.35),
        _bm_to_obj(bm_rg, "MemorialArch_RoseGold",       mats["rosegold"], smooth=True,  box_uv_scale=0.75),
        _bm_to_obj(bm_br, "MemorialArch_LaurelBronze",   mats["bronze"],   smooth=True,  box_uv_scale=0.80),
        _bm_to_obj(bm_st, "MemorialArch_StarlightCrest", mats["star"],     smooth=True,  box_uv_scale=1.0),
    ]


# ==============================================================================
# Custom Hero 2: f10_custom_golden_past_wing_obelisk (~11.0 m tall)
# Radiant golden-sandstone & sunlit-bronze historical obelisk with concentric
# celestial rings & warm amber memory core.
# ==============================================================================

def build_golden_past_wing_obelisk(mats, pass_num=1):
    import bmesh
    from mathutils import Vector

    bm_ss = bmesh.new()  # Golden sandstone
    bm_br = bmesh.new()  # Sunlit bronze
    bm_rg = bmesh.new()  # Rose-gold highlight rings
    bm_am = bmesh.new()  # Warm amber memory core & rune slots

    # 1. Three-tier octagonal stepped sandstone dais
    _add_cylinder_profile(bm_ss, (0, 0), [(3.20, 0.0), (3.20, 0.36), (3.08, 0.42)], segs=8, rot_offset=math.pi / 8.0)
    _add_torus(bm_br, Vector((0, 0, 0.38)), 3.12, 0.055, maj_segs=8, min_segs=8, rot_euler=(math.pi * 0.5, 0, math.pi / 8.0))
    _add_cylinder_profile(bm_ss, (0, 0), [(2.48, 0.40), (2.48, 0.78), (2.36, 0.84)], segs=8, rot_offset=math.pi / 8.0)
    _add_torus(bm_br, Vector((0, 0, 0.80)), 2.40, 0.05, maj_segs=8, min_segs=8, rot_euler=(math.pi * 0.5, 0, math.pi / 8.0))
    _add_cylinder_profile(bm_ss, (0, 0), [(1.82, 0.82), (1.82, 1.24), (1.68, 1.32)], segs=8, rot_offset=math.pi / 8.0)

    if pass_num >= 2:
        _add_torus(bm_br, Vector((0, 0, 0.85)), 2.02, 0.036, maj_segs=32, min_segs=8, rot_euler=(math.pi * 0.5, 0, 0))
        _add_torus(bm_am, Vector((0, 0, 0.855)), 1.90, 0.022, maj_segs=32, min_segs=6, rot_euler=(math.pi * 0.5, 0, 0))
        # Carved winged sun-dial medallions at base of all 4 cardinal faces
        for fi in range(4):
            fa = fi * math.pi * 0.5
            ca, sa = math.cos(fa), math.sin(fa)
            _add_torus(bm_br, Vector((ca * 1.20, sa * 1.20, 1.60)), 0.24, 0.032, maj_segs=20, min_segs=6, rot_euler=(0, 0, fa + math.pi * 0.5))

    # 2. Corner bronze pedestal buttress scrolls & mini sun-pylons
    for i in range(4):
        a = i * math.pi * 0.5 + math.pi * 0.25
        ca, sa = math.cos(a), math.sin(a)
        pts = [
            Vector((ca * 2.22, sa * 2.22, 0.82)),
            Vector((ca * 1.92, sa * 1.92, 1.55)),
            Vector((ca * 1.35, sa * 1.35, 2.38)),
            Vector((ca * 0.92, sa * 0.92, 3.12)),
        ]
        _add_tube_along_points(bm_br, pts, [0.22, 0.18, 0.14, 0.10], segs=8)
        _add_box(bm_ss, Vector((ca * 2.75, sa * 2.75, 0.82)), (0.48, 0.48, 0.92), rot_euler=(0, 0, a), bevel_amt=0.03)
        _add_crystal_bipyramid(bm_am, Vector((ca * 2.75, sa * 2.75, 1.48)), 0.13, 0.22, segs=6)

    # 3. Monumental tapered sandstone obelisk shaft (chamfered square profile)
    shaft_rings = []
    for rz, half_w, ch in (
        (1.30, 1.12, 0.22),
        (2.40, 1.00, 0.20),
        (4.20, 0.86, 0.17),
        (6.40, 0.72, 0.14),
        (8.10, 0.60, 0.12),
        (8.35, 0.54, 0.11),
    ):
        ring = [
            Vector(( half_w,      half_w - ch, rz)),
            Vector(( half_w - ch,  half_w,     rz)),
            Vector((-half_w + ch,  half_w,     rz)),
            Vector((-half_w,       half_w - ch, rz)),
            Vector((-half_w,      -half_w + ch, rz)),
            Vector((-half_w + ch, -half_w,     rz)),
            Vector(( half_w - ch, -half_w,     rz)),
            Vector(( half_w,      -half_w + ch, rz)),
        ]
        shaft_rings.append(ring)
    _add_loft(bm_ss, shaft_rings, cap_start=True, cap_end=True, uv_v_scale=3.0)

    # Horizontal sunlit-bronze chronological band collars & recessed glowing amber rune strips
    for bz, bw in ((1.92, 1.08), (3.45, 0.95), (5.25, 0.82), (6.95, 0.70), (8.16, 0.64)):
        _add_box(bm_br, Vector((0, 0, bz)), (bw * 2.04, bw * 2.04, 0.16), bevel_amt=0.025)
    for fi in range(4):
        fa = fi * math.pi * 0.5
        ca, sa = math.cos(fa), math.sin(fa)
        for rz, rw, rh in ((2.68, 0.94, 0.98), (4.35, 0.82, 1.18), (6.10, 0.70, 1.04)):
            pos = Vector((ca * (rw + 0.02), sa * (rw + 0.02), rz))
            _add_box(bm_br, pos, (0.10, 0.34, rh), rot_euler=(0, 0, fa), bevel_amt=0.015)
            _add_box(bm_am, pos + Vector((ca * 0.035, sa * 0.035, 0)), (0.04, 0.14, rh * 0.78), rot_euler=(0, 0, fa))
        if pass_num >= 2:
            ca2, sa2 = math.cos(fa + math.pi * 0.25), math.sin(fa + math.pi * 0.25)
            p_rib = [
                Vector((ca2 * 1.38, sa2 * 1.38, 1.35)),
                Vector((ca2 * 1.06, sa2 * 1.06, 4.20)),
                Vector((ca2 * 0.76, sa2 * 0.76, 8.15)),
            ]
            _add_tube_along_points(bm_rg, p_rib, [0.068, 0.056, 0.045], segs=8)

    # 4. Concentric Celestial Armillary Rings orbiting mid-upper obelisk
    arm_c = Vector((0, 0, 5.95))
    ring_specs = [
        (2.42, 0.105, (math.radians(66), math.radians(-16), 0), bm_br),
        (1.94, 0.078, (math.radians(-58), math.radians(24), math.radians(18)), bm_rg),
        (1.52, 0.062, (math.radians(28), math.radians(14), math.radians(-22)), bm_br),
    ]
    for mr, minr, reul, target_bm in ring_specs:
        _add_torus(target_bm, arm_c, mr, minr, maj_segs=52 if pass_num >= 2 else 36, min_segs=10, rot_euler=reul)
    from mathutils import Euler
    rm0 = Euler(ring_specs[0][2], "XYZ").to_matrix()
    for ni in range(4):
        na = ni * math.pi * 0.5
        np_local = Vector((math.cos(na) * 2.42, 0, math.sin(na) * 2.42))
        _add_crystal_bipyramid(bm_am if ni % 2 == 0 else bm_rg, arm_c + rm0 @ np_local, 0.17, 0.24, segs=6)

    # 5. Apex Sanctuary Cradle + Warm Amber Memory Core + Floating Gilded Pyramidion
    for i in range(4):
        a = i * math.pi * 0.5 + math.pi * 0.25
        ca, sa = math.cos(a), math.sin(a)
        prong = [
            Vector((ca * 0.58, sa * 0.58, 8.26)),
            Vector((ca * 0.92, sa * 0.92, 8.85)),
            Vector((ca * 0.84, sa * 0.84, 9.48)),
            Vector((ca * 0.44, sa * 0.44, 9.92)),
        ]
        _add_tube_along_points(bm_br, prong, [0.11, 0.09, 0.07, 0.045], segs=8)

    core_c = Vector((0, 0, 9.22))
    _add_crystal_bipyramid(bm_am, core_c, 0.48, 0.72, segs=8)
    _add_torus(bm_rg, core_c, 0.68, 0.040, maj_segs=32, min_segs=8, rot_euler=(math.pi * 0.5, 0, 0))
    if pass_num >= 2:
        for ri in range(8):
            ra = ri * math.pi * 0.25
            rc = core_c + Vector((math.cos(ra) * 0.78, math.sin(ra) * 0.78, 0))
            _add_box(bm_br, rc, (0.34, 0.055, 0.075), rot_euler=(0, 0, ra), bevel_amt=0.01)

    pyr_rings = [
        [Vector((0.64, 0.64, 10.04)), Vector((-0.64, 0.64, 10.04)), Vector((-0.64, -0.64, 10.04)), Vector((0.64, -0.64, 10.04))],
        [Vector((0.02, 0.02, 11.00)), Vector((-0.02, 0.02, 11.00)), Vector((-0.02, -0.02, 11.00)), Vector((0.02, -0.02, 11.00))],
    ]
    _add_loft(bm_br, pyr_rings, cap_start=True, cap_end=True, uv_v_scale=1.5)

    return [
        _bm_to_obj(bm_ss, "PastObelisk_GoldenSandstone", mats["sandstone"], smooth=False, box_uv_scale=0.38),
        _bm_to_obj(bm_br, "PastObelisk_SunlitBronze",    mats["bronze"],    smooth=True,  box_uv_scale=0.72),
        _bm_to_obj(bm_rg, "PastObelisk_RoseGoldRings",   mats["rosegold"],  smooth=True,  box_uv_scale=0.80),
        _bm_to_obj(bm_am, "PastObelisk_AmberCore",       mats["amber"],     smooth=True,  box_uv_scale=1.0),
    ]


# ==============================================================================
# Custom Hero 3: f10_custom_crystal_future_conduit (~11.0 m tall)
# Sleek iridescent-cyan & brushed-platinum quantum spire cradling levitating
# prism rings & luminous future-timeline filaments.
# ==============================================================================

def build_crystal_future_conduit(mats, pass_num=1):
    import bmesh
    from mathutils import Euler, Vector

    bm_pl = bmesh.new()  # Brushed platinum
    bm_cy = bmesh.new()  # Iridescent quantum cyan crystal & filaments
    bm_st = bmesh.new()  # Crisp white-gold quantum spark tips

    # 1. Hexagonal stepped brushed-platinum plinth with recessed cyan circuit moat
    _add_cylinder_profile(bm_pl, (0, 0), [(2.95, 0.0), (2.95, 0.28), (2.82, 0.34)], segs=6)
    _add_torus(bm_cy, Vector((0, 0, 0.34)), 2.28, 0.075, maj_segs=36, min_segs=8, rot_euler=(math.pi * 0.5, 0, 0))
    _add_cylinder_profile(bm_pl, (0, 0), [(2.05, 0.32), (2.05, 0.64), (1.88, 0.72)], segs=6)

    if pass_num >= 2:
        for i in range(6):
            a = i * math.pi / 3.0
            _add_box(bm_cy, Vector((math.cos(a) * 1.95, math.sin(a) * 1.95, 0.35)), (1.10, 0.07, 0.04), rot_euler=(0, 0, a))

    # 2. Three sweeping aerodynamic platinum buttress fins anchoring the spire
    for i in range(3):
        a = i * 2.0 * math.pi / 3.0 + math.pi / 6.0
        ca, sa = math.cos(a), math.sin(a)
        pts = [
            Vector((ca * 2.60, sa * 2.60, 0.30)),
            Vector((ca * 2.15, sa * 2.15, 1.35)),
            Vector((ca * 1.48, sa * 1.48, 2.75)),
            Vector((ca * 0.96, sa * 0.96, 4.10)),
            Vector((ca * 0.68, sa * 0.68, 5.20)),
        ]
        _add_tube_along_points(bm_pl, pts, [0.30, 0.24, 0.19, 0.14, 0.09], segs=8)
        cy_pts = [p + Vector((ca * 0.15, sa * 0.15, 0.02)) for p in pts[:4]]
        _add_tube_along_points(bm_cy, cy_pts, [0.06, 0.05, 0.04, 0.03], segs=6)
        _add_cylinder_profile(bm_pl, (ca * 2.60, sa * 2.60), [(0.42, 0.26), (0.48, 0.44), (0.34, 0.56)], segs=6)
        _add_crystal_bipyramid(bm_cy, Vector((ca * 2.60, sa * 2.60, 0.72)), 0.14, 0.26, segs=6)

    # 3. Inner faceted iridescent-cyan quantum energy column (stacked crystal segments)
    for seg_i, (z0, z1, r0, r1) in enumerate((
        (0.75, 2.45, 0.50, 0.38),
        (2.65, 4.55, 0.36, 0.28),
        (4.75, 6.75, 0.27, 0.21),
        (6.95, 8.65, 0.20, 0.13),
    )):
        _add_cylinder_profile(bm_cy, (0, 0), [(r0 * 0.85, z0), (r0, z0 + 0.18), (r1, z1 - 0.18), (r1 * 0.80, z1)], segs=6, rot_offset=seg_i * 0.26)
        _add_torus(bm_pl, Vector((0, 0, z1 + 0.10)), r1 + 0.15, 0.055, maj_segs=6, min_segs=8, rot_euler=(math.pi * 0.5, 0, seg_i * 0.26))

    # 4. Triple helical brushed-platinum structural ribs spiraling sleekly around the cyan core
    n_h = 28 if pass_num == 1 else 40
    for arm in range(3):
        base_a = arm * 2.0 * math.pi / 3.0
        pts = []
        rads = []
        for s in range(n_h):
            u = s / float(n_h - 1)
            z = 0.70 + u * 8.15
            rad = 0.96 * (1.0 - 0.56 * u) + 0.08 * math.sin(u * math.pi)
            ang = base_a + u * math.pi * 1.25
            pts.append(Vector((math.cos(ang) * rad, math.sin(ang) * rad, z)))
            rads.append(0.105 * (1.0 - 0.42 * u))
        _add_tube_along_points(bm_pl, pts, rads, segs=8)

    # 5. Three HORIZONTAL levitating prism rings (CRITICAL FIX: +pi/2 on X so torus lies in XY plane!)
    ring_levels = [
        (3.55, 2.22, 0.135, (math.pi * 0.5 + math.radians(16),  math.radians(-10), 0.1)),
        (5.95, 1.72, 0.112, (math.pi * 0.5 + math.radians(-15), math.radians(12),  0.5)),
        (8.10, 1.24, 0.095, (math.pi * 0.5 + math.radians(14),  math.radians(11),  0.9)),
    ]
    for rz, r_maj, r_min, reul in ring_levels:
        c = Vector((0, 0, rz))
        _add_torus(bm_pl, c, r_maj, r_min, maj_segs=6, min_segs=8, rot_euler=reul)
        _add_torus(bm_cy, c, r_maj - 0.15, r_min * 0.50, maj_segs=6, min_segs=6, rot_euler=reul)
        rm = Euler(reul, "XYZ").to_matrix()
        # Corner levitating cyan prisms placed accurately in the ring's local XZ plane (which maps to XY!)
        for vi in range(6):
            va = vi * math.pi / 3.0
            vp = c + rm @ Vector((math.cos(va) * (r_maj + 0.18), 0.0, math.sin(va) * (r_maj + 0.18)))
            _add_crystal_bipyramid(bm_cy if vi % 2 == 0 else bm_st, vp, 0.09, 0.24, segs=6)

    # 6. Luminous future-timeline filaments (slender helical ribbons flowing through the horizontal halos)
    n_f = 32 if pass_num == 1 else 44
    for fi in range(3):
        fa0 = fi * 2.0 * math.pi / 3.0 + math.pi / 3.0
        pts = []
        rads = []
        for s in range(n_f):
            u = s / float(n_f - 1)
            z = 0.85 + u * 8.95
            rad = 1.72 * (1.0 - 0.72 * u) + 0.18 * math.sin(u * math.pi * 2.0)
            ang = fa0 - u * math.pi * 1.9
            pts.append(Vector((math.cos(ang) * rad, math.sin(ang) * rad, z)))
            rads.append(0.032 * (1.0 - 0.42 * u) + 0.012)
        _add_tube_along_points(bm_cy, pts, rads, segs=6)

    # 7. Levitating faceted quantum apex prism (~11m) + orbiting horizontal platinum gyro rings & shards
    apex_c = Vector((0, 0, 9.95))
    _add_crystal_bipyramid(bm_cy, apex_c, 0.46, 1.02, segs=6)
    _add_torus(bm_pl, apex_c, 0.82, 0.044, maj_segs=36, min_segs=8, rot_euler=(math.pi * 0.5 + math.radians(26), math.radians(-22), 0))
    if pass_num >= 2:
        _add_torus(bm_pl, apex_c, 1.02, 0.030, maj_segs=36, min_segs=8, rot_euler=(math.pi * 0.5 - math.radians(28), math.radians(24), 0))
        for si in range(4):
            sa = si * math.pi * 0.5 + 0.4
            sp = apex_c + Vector((math.cos(sa) * 0.90, math.sin(sa) * 0.90, 0.16 * math.sin(si * 1.7)))
            _add_crystal_bipyramid(bm_st, sp, 0.085, 0.19, segs=6)

    return [
        _bm_to_obj(bm_pl, "FutureConduit_BrushedPlatinum", mats["platinum"], smooth=True, box_uv_scale=0.65),
        _bm_to_obj(bm_cy, "FutureConduit_QuantumCyan",     mats["cyan"],     smooth=True, box_uv_scale=0.90),
        _bm_to_obj(bm_st, "FutureConduit_SparkTips",       mats["star"],     smooth=True, box_uv_scale=1.0),
    ]


# ==============================================================================
# Custom Hero 4: f10_custom_porto_livre_fountain_plaza (~9.0m dia x 6.5m tall)
# Sunlit harbor marble fountain with tiered turquoise crystal basins, golden
# butterfly finial, carved stone coping, and coastal lantern bollards.
# ==============================================================================

def build_porto_livre_fountain_plaza(mats, pass_num=1):
    import bmesh
    from mathutils import Vector

    bm_hs = bmesh.new()  # Harbor limestone / stone coping & bollards
    bm_wm = bmesh.new()  # Sunlit white marble plaza & central column
    bm_br = bmesh.new()  # Sunlit golden bronze trim, lantern cages & butterfly finial
    bm_tq = bmesh.new()  # Turquoise crystal basins & sunlit water
    bm_am = bmesh.new()  # Warm amber coastal lantern glow

    # 1. Wide circular harbor stone plaza apron (~9.0m outer diameter -> radius 4.50m)
    _add_cylinder_profile(bm_hs, (0, 0), [(4.50, 0.0), (4.50, 0.20), (4.38, 0.26)], segs=32)
    _add_cylinder_profile(bm_wm, (0, 0), [(4.12, 0.24), (4.12, 0.32), (4.00, 0.34)], segs=32)
    _add_torus(bm_tq, Vector((0, 0, 0.345)), 3.68, 0.08, maj_segs=48, min_segs=8, rot_euler=(math.pi * 0.5, 0, 0))
    _add_torus(bm_br, Vector((0, 0, 0.345)), 3.50, 0.04, maj_segs=48, min_segs=8, rot_euler=(math.pi * 0.5, 0, 0))

    # 2. Carved stone coping rim wall enclosing the main fountain basin (radius ~2.85m)
    _add_cylinder_profile(bm_hs, (0, 0), [
        (3.05, 0.32), (3.08, 0.62), (3.16, 0.86), (3.12, 0.96), (2.74, 0.96), (2.70, 0.84), (2.74, 0.42),
    ], segs=24 if pass_num == 1 else 36)
    _add_torus(bm_br, Vector((0, 0, 0.96)), 2.94, 0.045, maj_segs=36, min_segs=8, rot_euler=(math.pi * 0.5, 0, 0))
    _add_cylinder_profile(bm_tq, (0, 0), [(2.76, 0.40), (2.76, 0.78)], segs=36)
    for rr in (1.45, 2.08):
        _add_torus(bm_tq, Vector((0, 0, 0.79)), rr, 0.036, maj_segs=40, min_segs=6, rot_euler=(math.pi * 0.5, 0, 0))

    # 3. Coastal Lantern Bollards spaced around outer plaza rim (8 ornate bollards in Pass 2)
    n_bol = 6 if pass_num == 1 else 8
    for bi in range(n_bol):
        a = bi * 2.0 * math.pi / n_bol + (math.pi / n_bol)
        bx = math.cos(a) * 3.92
        by = math.sin(a) * 3.92
        _add_cylinder_profile(bm_hs, (bx, by), [
            (0.24, 0.30), (0.24, 0.46), (0.17, 0.56), (0.15, 1.38), (0.20, 1.50), (0.22, 1.58),
        ], segs=12, fluting=0.06, flute_n=6)
        _add_torus(bm_br, Vector((bx, by, 1.56)), 0.21, 0.024, maj_segs=16, min_segs=6, rot_euler=(math.pi * 0.5, 0, 0))
        _add_cylinder_profile(bm_am, (bx, by), [(0.11, 1.60), (0.13, 1.78), (0.10, 1.94)], segs=12)
        for ci in range(4):
            ca = a + ci * math.pi * 0.5
            cx = bx + math.cos(ca) * 0.14
            cy = by + math.sin(ca) * 0.14
            _add_box(bm_br, Vector((cx, cy, 1.78)), (0.028, 0.028, 0.36))
        _add_cylinder_profile(bm_br, (bx, by), [(0.24, 1.94), (0.18, 2.06), (0.04, 2.20)], segs=8)

    # 4. Fluted central harbor-marble column supporting 3 tiered turquoise crystal basins
    _add_cylinder_profile(bm_wm, (0, 0), [
        (0.96, 0.65), (0.86, 1.15), (0.58, 1.55), (0.52, 2.28),
        (0.46, 2.90), (0.38, 3.60), (0.30, 4.42), (0.42, 4.78),
    ], segs=28, fluting=0.08, flute_n=12)

    tiers = [
        (1.88, 1.92, 0.42, 2.38),
        (3.16, 1.32, 0.34, 3.58),
        (4.28, 0.78, 0.28, 4.62),
    ]
    for tz, rad, depth, rim_z in tiers:
        _add_cylinder_profile(bm_wm, (0, 0), [
            (rad * 0.28, tz - 0.18), (rad * 0.62, tz + 0.02), (rad * 0.94, tz + depth * 0.65), (rad * 0.88, tz + depth),
        ], segs=32 if pass_num >= 2 else 20, fluting=0.07, flute_n=14)
        _add_cylinder_profile(bm_tq, (0, 0), [
            (rad * 0.42, tz + depth * 0.40), (rad * 0.98, tz + depth * 0.88), (rad * 1.04, rim_z), (rad * 0.90, rim_z + 0.02),
        ], segs=32 if pass_num >= 2 else 20, fluting=0.05, flute_n=14)
        _add_torus(bm_br, Vector((0, 0, rim_z)), rad * 1.02, 0.044, maj_segs=36, min_segs=8, rot_euler=(math.pi * 0.5, 0, 0))
        n_jets = 6 if pass_num == 1 else 8
        for ji in range(n_jets):
            ja = ji * 2.0 * math.pi / n_jets + (tz * 0.4)
            ca, sa = math.cos(ja), math.sin(ja)
            drop_z = 0.78 if tz < 2.2 else (tz - 0.84)
            pts = [
                Vector((ca * rad * 0.96, sa * rad * 0.96, rim_z - 0.02)),
                Vector((ca * rad * 1.20, sa * rad * 1.20, rim_z - 0.12)),
                Vector((ca * rad * 1.32, sa * rad * 1.32, (rim_z + drop_z) * 0.5)),
                Vector((ca * rad * 1.36, sa * rad * 1.36, drop_z)),
            ]
            _add_tube_along_points(bm_tq, pts, [0.050, 0.058, 0.054, 0.042], segs=8)
            if pass_num >= 2:
                _add_torus(bm_tq, Vector((ca * rad * 1.36, sa * rad * 1.36, drop_z + 0.02)), 0.13, 0.020, maj_segs=16, min_segs=6, rot_euler=(math.pi * 0.5, 0, 0))

    # 5. Sculpted Radiant Golden Butterfly Finial crowning the fountain (~6.5m tall!)
    _add_cylinder_profile(bm_br, (0, 0), [(0.36, 4.62), (0.44, 4.78), (0.24, 4.98), (0.14, 5.18)], segs=16, fluting=0.10, flute_n=8)
    _add_cylinder_profile(bm_br, (0, 0), [(0.06, 5.10), (0.11, 5.42), (0.13, 5.76), (0.09, 5.96), (0.02, 6.08)], segs=12)
    _add_crystal_bipyramid(bm_tq, Vector((0, -0.09, 5.66)), 0.10, 0.15, segs=6)
    for sx in (-1, 1):
        fw_rings = [
            [Vector((sx * 0.10, -0.04, 5.60)), Vector((sx * 0.10,  0.04, 5.60)), Vector((sx * 0.10, 0.04, 5.84)), Vector((sx * 0.10, -0.04, 5.84))],
            [Vector((sx * 0.56, -0.10, 5.72)), Vector((sx * 0.56,  0.08, 5.72)), Vector((sx * 0.62, 0.08, 6.28)), Vector((sx * 0.62, -0.10, 6.28))],
            [Vector((sx * 1.06, -0.16, 5.90)), Vector((sx * 1.06,  0.10, 5.90)), Vector((sx * 1.24, 0.10, 6.48)), Vector((sx * 1.24, -0.16, 6.48))],
            [Vector((sx * 1.38, -0.18, 6.18)), Vector((sx * 1.38,  0.12, 6.18)), Vector((sx * 1.48, 0.12, 6.40)), Vector((sx * 1.48, -0.18, 6.40))],
        ]
        _add_loft(bm_br, fw_rings, cap_start=True, cap_end=True, uv_v_scale=1.5)
        _add_crystal_bipyramid(bm_tq, Vector((sx * 0.78, -0.06, 6.12)), 0.13, 0.17, segs=6, rot_euler=(math.pi * 0.5, 0, sx * 0.35))
        hw_rings = [
            [Vector((sx * 0.08, -0.04, 5.32)), Vector((sx * 0.08,  0.04, 5.32)), Vector((sx * 0.08, 0.04, 5.60)), Vector((sx * 0.08, -0.04, 5.60))],
            [Vector((sx * 0.48, -0.08, 5.14)), Vector((sx * 0.48,  0.06, 5.14)), Vector((sx * 0.52, 0.06, 5.60)), Vector((sx * 0.52, -0.08, 5.60))],
            [Vector((sx * 0.86, -0.12, 5.04)), Vector((sx * 0.86,  0.08, 5.04)), Vector((sx * 0.94, 0.08, 5.42)), Vector((sx * 0.94, -0.12, 5.42))],
        ]
        _add_loft(bm_br, hw_rings, cap_start=True, cap_end=True, uv_v_scale=1.2)
        ant_pts = [
            Vector((sx * 0.05, -0.02, 5.98)),
            Vector((sx * 0.16, -0.06, 6.24)),
            Vector((sx * 0.32, -0.10, 6.46)),
        ]
        _add_tube_along_points(bm_br, ant_pts, [0.026, 0.020, 0.032], segs=6)

    return [
        _bm_to_obj(bm_hs, "PortoFountain_HarborStone",     mats["hstone"],   smooth=False, box_uv_scale=0.35),
        _bm_to_obj(bm_wm, "PortoFountain_WhiteMarble",     mats["wmarble"],  smooth=True,  box_uv_scale=0.40),
        _bm_to_obj(bm_br, "PortoFountain_GoldenButterfly", mats["rosegold"] if pass_num == 1 else mats["bronze"], smooth=True, box_uv_scale=0.75),
        _bm_to_obj(bm_tq, "PortoFountain_TurquoiseBasins", mats["turq"],     smooth=True,  box_uv_scale=0.65),
        _bm_to_obj(bm_am, "PortoFountain_LanternAmber",    mats["amber"],    smooth=True,  box_uv_scale=1.0),
    ]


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
    sc = (target_dim / max(dx, 1e-4)) if scale_axis == "span_x" else (target_dim / max(dz, 1e-4))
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
    write_fbx_meta(fbx_out, fbx_tpl, f"Models/EnvironmentKit/Phase10/{cid}.fbx")
    sz = os.path.getsize(fbx_out)
    polys = len(obj.data.polygons)
    verts = len(obj.data.vertices)
    print(f"  CUSTOM EXPORT {cid}.fbx: {sz/1e6:.2f} MB | {polys:,} polys | {verts:,} verts | dims=({dx*sc:.2f}, {dy*sc:.2f}, {dz*sc:.2f})m", flush=True)
    if sz >= max_bytes:
        raise RuntimeError(f"Custom FBX {cid} exceeded cap: {sz} bytes")
    return obj, sz, polys, verts


# ==============================================================================
# Custom 2x2 Quad Studio Render (Cycles CPU)
# ==============================================================================

def render_custom_quad(out_png, pass_label):
    import bpy
    from mathutils import Vector
    from PIL import Image, ImageDraw, ImageFont

    os.makedirs("/tmp/p10_work", exist_ok=True)
    entries = [
        ("f10_custom_ten_heroes_memorial_arch",   "TEN HEROES MEMORIAL ARCH (12.0 m)",      (0.30, -1.18, 0.22), 2.66, (255, 198, 178)),
        ("f10_custom_golden_past_wing_obelisk",   "GOLDEN PAST WING OBELISK (11.0 m)",      (0.46, -1.14, 0.22), 3.22, (255, 206, 108)),
        ("f10_custom_crystal_future_conduit",     "CRYSTAL FUTURE CONDUIT (11.0 m)",        (0.48, -1.04, 0.50), 3.12, (96, 224, 255)),
        ("f10_custom_porto_livre_fountain_plaza", "PORTO LIVRE FOUNTAIN PLAZA (9m x 6.5m)", (0.58, -1.04, 0.44), 2.64, (88, 224, 198)),
    ]
    tmp_paths = []
    for cid, title, cam_dir, dist_mult, accent in entries:
        bpy.ops.wm.read_factory_settings(use_empty=True)
        scene = bpy.context.scene
        scene.render.engine = "CYCLES"
        scene.cycles.device = "CPU"
        scene.cycles.samples = 20
        scene.cycles.use_denoising = False
        scene.cycles.max_bounces = 3
        scene.cycles.diffuse_bounces = 2
        scene.cycles.glossy_bounces = 2
        scene.render.resolution_x = 800
        scene.render.resolution_y = 520
        scene.render.image_settings.file_format = "PNG"
        scene.view_settings.view_transform = "Filmic"
        scene.view_settings.look = "Medium High Contrast"
        scene.view_settings.exposure = 0.24

        world = bpy.data.worlds.new("AnuStudio")
        scene.world = world
        world.use_nodes = True
        bg = world.node_tree.nodes.get("Background")
        bg.inputs["Color"].default_value = (0.048, 0.052, 0.088, 1.0)
        bg.inputs["Strength"].default_value = 0.85

        k = bpy.data.lights.new("WarmKey", "AREA")
        k.energy = 880.0; k.size = 7.5; k.color = (1.0, 0.91, 0.76)
        ko = bpy.data.objects.new("WarmKey", k); scene.collection.objects.link(ko)
        ko.location = (-10.0, -9.0, 9.8)
        ko.rotation_euler = (Vector((0, 0, 4.5)) - ko.location).to_track_quat("-Z", "Y").to_euler()

        f = bpy.data.lights.new("CoolFill", "AREA")
        f.energy = 560.0; f.size = 7.5; f.color = (0.62, 0.86, 1.0)
        fo = bpy.data.objects.new("CoolFill", f); scene.collection.objects.link(fo)
        fo.location = (10.5, -7.2, 7.6)
        fo.rotation_euler = (Vector((0, 0, 4.5)) - fo.location).to_track_quat("-Z", "Y").to_euler()

        r = bpy.data.lights.new("Rim", "SUN")
        r.energy = 2.5; r.color = (1.0, 0.94, 0.88); r.angle = math.radians(5.0)
        ro = bpy.data.objects.new("Rim", r); scene.collection.objects.link(ro)
        ro.rotation_euler = (math.radians(-42), math.radians(14), math.radians(145))

        bpy.ops.mesh.primitive_circle_add(vertices=64, radius=30.0, fill_type="NGON", location=(0, 0, 0))
        gnd = bpy.context.active_object
        gm = bpy.data.materials.new("Ground")
        gm.use_nodes = True
        gb = gm.node_tree.nodes.get("Principled BSDF")
        gb.inputs["Base Color"].default_value = (0.056, 0.058, 0.082, 1.0)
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
                if any(t in ln for t in ("amber", "cyan", "starlight")):
                    if "Emission Strength" in bsdf.inputs:
                        bsdf.inputs["Emission Strength"].default_value = 1.65
                    if em_sock and not em_sock.is_linked and bsdf.inputs["Base Color"].is_linked:
                        m.node_tree.links.new(bsdf.inputs["Base Color"].links[0].from_socket, em_sock)
                elif "turquoise" in ln:
                    if "Emission Strength" in bsdf.inputs:
                        bsdf.inputs["Emission Strength"].default_value = 0.72
                    if em_sock and not em_sock.is_linked and bsdf.inputs["Base Color"].is_linked:
                        m.node_tree.links.new(bsdf.inputs["Base Color"].links[0].from_socket, em_sock)
                elif any(t in ln for t in ("rosegold", "bronze", "platinum")):
                    bsdf.inputs["Roughness"].default_value = 0.22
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

        tp = f"/tmp/p10_work/custom_{cid}.png"
        scene.render.filepath = tp
        bpy.ops.render.render(write_still=True)
        tmp_paths.append((title, tp, accent))

    canvas = Image.new("RGB", (1600, 1100), (12, 14, 24))
    draw = ImageDraw.Draw(canvas)
    try:
        font_h = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 22)
        font_s = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 14)
    except Exception:
        font_h = font_s = ImageFont.load_default()

    draw.text((22, 17), f"PHASE 10 (CORACAO DE ANU & PORTO LIVRE) CUSTOM HERO SCULPTS — {pass_label} | Cycles CPU", fill=(255, 228, 168), font=font_h)
    for i, (title, tp, accent) in enumerate(tmp_paths):
        im = Image.open(tp).convert("RGB").resize((800, 520), Image.LANCZOS)
        x = (i % 2) * 800
        y = 60 + (i // 2) * 520
        canvas.paste(im, (x, y))
        draw.rectangle([x, y, x + 799, y + 30], fill=(14, 16, 28))
        draw.rectangle([x, y, x + 6, y + 30], fill=accent)
        draw.text((x + 16, y + 7), title, fill=(248, 246, 255), font=font_s)
        draw.rectangle([x, y, x + 799, y + 519], outline=(56, 62, 92), width=1)
    canvas.save(out_png, "PNG", optimize=True)
    print(f"SAVED {out_png} ({canvas.size[0]}x{canvas.size[1]}, {os.path.getsize(out_png)/1e6:.2f} MB)", flush=True)


# ==============================================================================
# Drive Asset Conversion (14 FBXs -> Unity FBX + extracted PBR PNGs)
# ==============================================================================

def convert_drive_assets(fbx_tpl, tex_tpl):
    import bpy
    from mathutils import Matrix, Vector
    from PIL import Image

    os.makedirs("/tmp/p10_work", exist_ok=True)

    def pil_from_blender_image(img, tag):
        tmp = f"/tmp/p10_work/img_{tag}.png"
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
                    bsdf.inputs["Metallic"].default_value = 0.16
                    bsdf.inputs["Roughness"].default_value = 0.54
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
                        bsdf.inputs["Roughness"].default_value = 0.54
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

        write_fbx_meta(fbx_out, fbx_tpl, f"Models/EnvironmentKit/Phase10/{cid}.fbx")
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
# Full 18-Asset Cycles CPU Contact Sheet (6x3 crisp widescreen grid)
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
    scene.view_settings.exposure = 0.36

    world = bpy.data.worlds.new("AnuSheet")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    bg.inputs["Color"].default_value = (0.064, 0.068, 0.112, 1.0)
    bg.inputs["Strength"].default_value = 0.98

    k = bpy.data.lights.new("Key", "SUN")
    k.energy = 3.9; k.color = (1.0, 0.92, 0.78); k.angle = math.radians(4.5)
    ko = bpy.data.objects.new("Key", k); scene.collection.objects.link(ko)
    ko.rotation_euler = (math.radians(48), math.radians(10), math.radians(38))

    fl = bpy.data.lights.new("Fill", "SUN")
    fl.energy = 1.9; fl.color = (0.64, 0.84, 1.0); fl.angle = math.radians(16.0)
    fo = bpy.data.objects.new("Fill", fl); scene.collection.objects.link(fo)
    fo.rotation_euler = (math.radians(65), 0, math.radians(-142))

    bpy.ops.mesh.primitive_circle_add(vertices=48, radius=10.0, fill_type="NGON", location=(0, 0, 0))
    ground = bpy.context.active_object
    gm = bpy.data.materials.new("Gnd")
    gm.use_nodes = True
    gb = gm.node_tree.nodes.get("Principled BSDF")
    gb.inputs["Base Color"].default_value = (0.065, 0.068, 0.095, 1.0)
    gb.inputs["Roughness"].default_value = 0.84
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
                        if any(t in ln for t in ("amber", "cyan", "starlight", "glow", "nebula", "cryst", "emit", "flame")):
                            em = bsdf.inputs.get("Emission Color") or bsdf.inputs.get("Emission")
                            if em and not em.is_linked and bsdf.inputs["Base Color"].is_linked:
                                m.node_tree.links.new(bsdf.inputs["Base Color"].links[0].from_socket, em)
                            if "Emission Strength" in bsdf.inputs and bsdf.inputs["Emission Strength"].default_value < 1.2:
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
        cp = center + Vector((dist * 0.62, -dist * 0.88, dist * 0.44))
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
    sheet = Image.new("RGB", (cols * tw, rows * th + hdr), (12, 14, 24))
    draw = ImageDraw.Draw(sheet)
    try:
        font_lg = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 20)
        font_sm = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 11)
        font_xs = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf", 10)
    except Exception:
        font_lg = font_sm = font_xs = ImageFont.load_default()

    draw.text((20, 17), f"PHASE 10 (CORACAO DE ANU & PORTO LIVRE) KIT — {len(tiles)}/18 FBX (14 Drive + 4 Custom AAA + 4 Phase2 Reuses) | Cycles CPU",
              fill=(255, 228, 168), font=font_lg)

    for i, (cid, cat, is_custom, tp, polys, fbytes) in enumerate(tiles):
        x = (i % cols) * tw
        y = hdr + (i // cols) * th
        im = Image.open(tp).convert("RGB").resize((tw, th), Image.LANCZOS)
        sheet.paste(im, (x, y))
        cc = CATEGORY_COLORS.get(cat, (200, 200, 200))
        draw.rectangle([x, y, x + tw - 1, y + 22], fill=(12, 14, 24))
        draw.rectangle([x, y, x + 5, y + 22], fill=cc)
        label = cid + (" *" if is_custom else "")
        draw.text((x + 9, y + 5), label[:35], fill=(248, 246, 255), font=font_sm)
        tag = f"{cat} | {polys/1000.0:.1f}k tri | {fbytes/1024:.0f} KB"
        draw.rectangle([x, y + th - 19, x + tw - 1, y + th - 1], fill=(12, 14, 24))
        draw.text((x + 8, y + th - 15), tag, fill=cc, font=font_xs)
        draw.rectangle([x, y, x + tw - 1, y + th - 1], outline=(52, 58, 86), width=1)

    sheet.save(CONTACT_SHEET_PATH, "PNG", optimize=True)
    print(f"CONTACT SHEET SAVED: {CONTACT_SHEET_PATH} ({sheet.size[0]}x{sheet.size[1]}, {os.path.getsize(CONTACT_SHEET_PATH)/1e6:.2f} MB)", flush=True)


def _run_custom_pass(pass_num, out_png, label, fbx_tpl, tex_tpl):
    import bpy
    tex_paths = generate_custom_pbr_textures(tex_tpl)
    specs = [
        ("f10_custom_ten_heroes_memorial_arch",   build_ten_heroes_memorial_arch,   12.0, "height"),
        ("f10_custom_golden_past_wing_obelisk",   build_golden_past_wing_obelisk,   11.0, "height"),
        ("f10_custom_crystal_future_conduit",     build_crystal_future_conduit,     11.0, "height"),
        ("f10_custom_porto_livre_fountain_plaza", build_porto_livre_fountain_plaza,  6.5, "height"),
    ]
    for cid, builder, dim, axis in specs:
        bpy.ops.wm.read_factory_settings(use_empty=True)
        mats = _build_material_library(tex_paths, pass_num=pass_num)
        objs = builder(mats, pass_num=pass_num)
        _finalize_and_export(objs, cid, dim, axis, fbx_tpl)
    render_custom_quad(out_png, label)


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
    ensure_folder_meta(OUT_MODELS, "Models/EnvironmentKit/Phase10")
    ensure_folder_meta(os.path.dirname(OUT_TEXTURES), "Textures/EnvironmentKit")
    ensure_folder_meta(OUT_TEXTURES, "Textures/EnvironmentKit/Phase10")
    fbx_tpl, tex_tpl = load_meta_templates()

    if step == "convert_drive":
        convert_drive_assets(fbx_tpl, tex_tpl)
    elif step == "custom_pass1":
        _run_custom_pass(1, PASS1_IMG, "PASS 1", fbx_tpl, tex_tpl)
    elif step == "custom_pass2":
        _run_custom_pass(2, PASS2_IMG, "PASS 2 (AAA REFINED)", fbx_tpl, tex_tpl)
    elif step == "contact_sheet":
        render_contact_sheet()
    else:
        raise ValueError(f"Unknown step: {step}")


if __name__ == "__main__":
    main()
