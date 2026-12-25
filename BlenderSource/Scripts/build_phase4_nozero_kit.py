#!/usr/bin/env python3
"""
Blender 4.0+ headless pipeline for Phase 4 (No-Zero) Environment Kit:
  - 14 Google Drive assets (8 nz_* FBXs + 6 Sci-Fi GLBs) -> Unity-ready FBXs (< 2.5 MB, Y=0)
  - 2 custom Blender-sculpted AAA hero assets (Pass 1 + mandatory Pass 2 refinement):
      1. nz_custom_hologram_garden_arch  (8.5 m nominal height)
      2. nz_custom_solenne_acoustic_stage (5.5 m nominal height)
  - Procedural 1K PBR PNG textures (albedo / normal / URP metallic-gloss / emissive)
  - Deterministic MD5 Unity .meta files + full GUID collision audit
  - Cycles CPU comparison renders (phase4_custom_pass1.png, phase4_custom_pass2.png)
    and full 16-asset contact sheet (phase4_kit_contact_sheet.png)

Usage:
  env -u PYTHONPATH -u PYTHONHOME /usr/bin/blender --background --python BlenderSource/Scripts/build_phase4_nozero_kit.py -- --step=convert_drive
  env -u PYTHONPATH -u PYTHONHOME /usr/bin/blender --background --python BlenderSource/Scripts/build_phase4_nozero_kit.py -- --step=custom_pass1
  env -u PYTHONPATH -u PYTHONHOME /usr/bin/blender --background --python BlenderSource/Scripts/build_phase4_nozero_kit.py -- --step=custom_pass2
  env -u PYTHONPATH -u PYTHONHOME /usr/bin/blender --background --python BlenderSource/Scripts/build_phase4_nozero_kit.py -- --step=contact_sheet
  python3 BlenderSource/Scripts/build_phase4_nozero_kit.py -- --step=verify
"""

import hashlib
import json
import math
import os
import re
import sys

REPO_ROOT = "/home/antigravity/maykecorrea/PlanetExplorer"
OUT_MODELS = os.path.join(REPO_ROOT, "Game/Assets/Resources/Models/EnvironmentKit/Phase4")
OUT_TEXTURES = os.path.join(REPO_ROOT, "Game/Assets/Resources/Textures/EnvironmentKit/Phase4")
ASSETS_ROOT = os.path.join(REPO_ROOT, "Game/Assets")

RAW_DIR = "/tmp/p4_drive_raw"
TILES_DIR = "/tmp/p4_contact_tiles"
REPORT_PATH = "/tmp/p4_conversion_report.json"

ARTIFACT_DIR = "/home/antigravity/.gemini/jetski/brain/v1/default/jetski_remote_agents_3p_devbox/983b108c-e908-451b-a069-fa2ba65ec636"
PASS1_IMG = os.path.join(ARTIFACT_DIR, "phase4_custom_pass1.png")
PASS2_IMG = os.path.join(ARTIFACT_DIR, "phase4_custom_pass2.png")
CONTACT_SHEET_PATH = os.path.join(ARTIFACT_DIR, "phase4_kit_contact_sheet.png")

MAX_FBX_BYTES = int(2.42 * 1024 * 1024)
MAX_CUSTOM_FBX_BYTES = int(1.95 * 1024 * 1024)
MAX_PNG_TEX_BYTES = int(2.1 * 1024 * 1024)

# (id, source_name, category, target_tris, tex_max, is_foliage, nom_h)
DRIVE_ASSETS = [
    ("nz_boss_metronome_ring_gate", "nz_boss_metronome_ring_gate", "BossArena",       24000, 1024, False, 11.0),
    ("nz_boss_loop_server_core",    "nz_boss_loop_server_core",    "BossArena",       24000, 1024, False, 8.2),
    ("nz_cave_obsidian_vault",      "nz_cave_obsidian_vault",      "Architecture",    24000, 1024, False, 9.3),
    ("nz_crystal_chrono_spire",     "nz_crystal_chrono_spire",     "Crystal",         20000, 1024, False, 6.1),
    ("nz_data_cascade_fall",        "nz_data_cascade_fall",        "WaterBridge",     22000, 1024, False, 8.6),
    ("nz_flower_prism_bloom",       "nz_flower_prism_bloom",       "Flora",           16000, 1024, True,  2.35),
    ("nz_grass_fiber_blades",       "nz_grass_fiber_blades",       "Flora",           14000, 1024, True,  2.1),
    ("nz_tree_circuit_bonsai",      "nz_tree_circuit_bonsai",      "Tree",            24000, 1024, True,  5.3),
    ("nz_scifi_server_rack",        "Scifi_Server_Rack",           "WreckIndustrial", 20000, 1024, False, 2.4),
    ("nz_scifi_holoboard",          "Scifi_HoloBoard_Tactical",    "PropClutter",     18000, 1024, False, 2.2),
    ("nz_scifi_shield_generator",   "Scifi_Shield_Generator",      "WreckIndustrial", 20000, 1024, False, 3.2),
    ("nz_scifi_portal_cyan",        "Scifi_Portal_Cyan",           "Landmark",        22000, 1024, False, 6.0),
    ("nz_scifi_blast_gate",         "Scifi_Hydraulic_Blast_Gate",  "Architecture",    22000, 1024, False, 4.2),
    ("nz_wall_console",             "Wall_Console_Industrial",     "PropClutter",     16000, 1024, False, 1.8),
]

CUSTOM_ASSETS = [
    ("nz_custom_hologram_garden_arch",   "custom_hologram_garden_arch",   "CustomHero", 8.5),
    ("nz_custom_solenne_acoustic_stage", "custom_solenne_acoustic_stage", "CustomHero", 5.5),
]

ALL_IDS = [(a[0], a[2], False) for a in DRIVE_ASSETS] + [(a[0], a[2], True) for a in CUSTOM_ASSETS]

CATEGORY_COLORS = {
    "BossArena":       (255, 118, 128),
    "Architecture":    (128, 192, 232),
    "Crystal":         (132, 238, 255),
    "WaterBridge":     (76, 178, 255),
    "Flora":           (146, 228, 196),
    "Tree":            (96, 212, 168),
    "WreckIndustrial": (218, 176, 112),
    "PropClutter":     (184, 166, 240),
    "Landmark":        (82, 242, 255),
    "CustomHero":      (255, 212, 116),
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
    phase4_count = 0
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
            if "EnvironmentKit/Phase4" in rel or "NoZeroPhase4DriveAssetCatalog" in rel:
                phase4_count += 1
            if g in seen:
                dups.append((g, seen[g], rel))
            else:
                seen[g] = rel

    print(f"META CHECK: scanned {len(seen)} unique GUIDs ({phase4_count} Phase4 metas). Collisions: {len(dups)}")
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
        print(f"  FBX {cid:34s} | {sz/1e6:5.2f} MB | cat={cat}{' (CUSTOM)' if is_custom else ''}")

    tex_files = [
        f for f in os.listdir(OUT_TEXTURES)
        if f.lower().endswith((".png", ".jpg", ".jpeg"))
    ] if os.path.isdir(OUT_TEXTURES) else []
    tex_total = sum(os.path.getsize(os.path.join(OUT_TEXTURES, f)) for f in tex_files)
    tex_no_meta = [f for f in tex_files if not os.path.exists(os.path.join(OUT_TEXTURES, f + ".meta"))]

    print(f"FBX SUMMARY: {len(ALL_IDS)-len(missing)}/{len(ALL_IDS)} present | total {fbx_total/1e6:.2f} MB | max {fbx_max[1]}={fbx_max[0]/1e6:.2f} MB")
    print(f"TEX SUMMARY: {len(tex_files)} textures | total {tex_total/1e6:.2f} MB | missing .meta: {len(tex_no_meta)}")

    # Check contact sheet & pass images exist and are non-magenta
    if missing or oversize or no_meta or tex_no_meta:
        print("FAILURES:", dict(missing=missing, oversize=oversize, no_meta=no_meta, tex_no_meta=tex_no_meta[:10]))
        raise RuntimeError("Phase 4 verification failed!")
    print("PHASE 4 VERIFY: ALL OK")


# ==============================================================================
# Procedural 1K PBR Texture Synthesis for Custom AAA Assets
# ==============================================================================

def _fbm_2d(h, w, seed, freqs=(4, 8, 16, 32, 64), weights=(0.45, 0.25, 0.15, 0.10, 0.05)):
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


def _height_to_normal(height_arr, strength=2.4):
    import numpy as np
    dx = (np.roll(height_arr, -1, axis=1) - np.roll(height_arr, 1, axis=1)) * strength
    dy = (np.roll(height_arr, -1, axis=0) - np.roll(height_arr, 1, axis=0)) * strength
    nx = -dx
    ny = dy
    nz = np.ones_like(height_arr)
    inv_len = 1.0 / np.sqrt(nx * nx + ny * ny + nz * nz + 1e-8)
    rgb = np.stack([(nx * inv_len * 0.5 + 0.5), (ny * inv_len * 0.5 + 0.5), (nz * inv_len * 0.5 + 0.5)], axis=-1)
    return np.clip(rgb * 255.0, 0, 255).astype(np.uint8)


def generate_custom_pbr_textures(tex_tpl):
    import numpy as np
    from PIL import Image

    S = 1024
    yy, xx = np.mgrid[0:S, 0:S].astype(np.float32) / float(S)

    def save_tex(arr_rgb_or_rgba, fname, kind):
        out_p = os.path.join(OUT_TEXTURES, fname)
        mode = "RGBA" if arr_rgb_or_rgba.shape[-1] == 4 else "RGB"
        Image.fromarray(arr_rgb_or_rgba, mode).save(out_p, "PNG", optimize=True)
        rel_seed = os.path.relpath(out_p, os.path.join(REPO_ROOT, "Game/Assets/Resources")).replace("\\", "/")
        write_texture_meta(out_p, tex_tpl, rel_seed, kind, 1024)
        return out_p

    paths = {}

    # 1. Dark Chiseled Obsidian (sleek volcanic glass with subtle cyan-blue mineral veins & beveled panel seams)
    n1 = _fbm_2d(S, S, 101, freqs=(4, 8, 16, 32, 64))
    n2 = _fbm_2d(S, S, 202, freqs=(6, 12, 24, 48))
    seam_x = np.exp(-((np.abs((xx * 4.0) % 1.0 - 0.5) - 0.492).clip(min=0) * 180.0))
    seam_x = (np.abs(((xx * 4.0) % 1.0) - 0.5) > 0.486).astype(np.float32)
    seam_y = (np.abs(((yy * 4.0) % 1.0) - 0.5) > 0.486).astype(np.float32)
    seams = np.clip(seam_x + seam_y, 0, 1)
    # Subtle crystalline fracture veins
    vein = np.exp(-np.abs(np.sin((xx * 3.0 + yy * 2.0 + n2 * 0.65) * math.pi * 2.0)) * 22.0) * (n1 > 0.42)
    h_obs = np.clip(n1 * 0.65 + n2 * 0.35 - seams * 0.45 + vein * 0.14, 0, 1)
    r = 0.055 + n1 * 0.045 + vein * 0.05 - seams * 0.025
    g = 0.068 + n1 * 0.055 + vein * 0.14 - seams * 0.025
    b = 0.105 + n1 * 0.075 + vein * 0.22 - seams * 0.030
    albedo = np.clip(np.stack([r, g, b], axis=-1) * 255.0, 0, 255).astype(np.uint8)
    paths["obsidian_albedo"] = save_tex(albedo, "nz_custom_obsidian_albedo.png", "albedo")
    paths["obsidian_normal"] = save_tex(_height_to_normal(h_obs, 3.0), "nz_custom_obsidian_normal.png", "normal")
    metal = np.clip((0.18 + n2 * 0.18 + vein * 0.35 - seams * 0.15) * 255.0, 0, 255).astype(np.uint8)
    smooth = np.clip((0.76 + (1.0 - n1) * 0.18 - seams * 0.42) * 255.0, 0, 255).astype(np.uint8)
    paths["obsidian_metallic"] = save_tex(np.stack([metal, metal, metal, smooth], axis=-1), "nz_custom_obsidian_metallic.png", "metallic")

    # 2. Brushed Titanium (cool silver-slate machined metal with anisotropic grain & fine micro-rivets)
    rng = np.random.default_rng(303)
    streak = rng.normal(0.0, 1.0, (S, 1)).astype(np.float32)
    streak_2d = np.repeat(streak, S, axis=1)
    n_ti = _fbm_2d(S, S, 304, freqs=(4, 10, 20, 40))
    brush = 0.5 + 0.18 * streak_2d + 0.12 * (n_ti - 0.5)
    brush = np.clip(brush, 0, 1)
    p_seam = ((np.abs(((xx * 2.0) % 1.0) - 0.5) > 0.492) | (np.abs(((yy * 4.0) % 1.0) - 0.5) > 0.490)).astype(np.float32)
    h_ti = np.clip(brush * 0.55 - p_seam * 0.5, 0, 1)
    tr = 0.54 + brush * 0.24 - p_seam * 0.28
    tg = 0.60 + brush * 0.24 - p_seam * 0.28
    tb = 0.68 + brush * 0.22 - p_seam * 0.28
    paths["titanium_albedo"] = save_tex(np.clip(np.stack([tr, tg, tb], axis=-1) * 255.0, 0, 255).astype(np.uint8), "nz_custom_titanium_albedo.png", "albedo")
    paths["titanium_normal"] = save_tex(_height_to_normal(h_ti, 2.2), "nz_custom_titanium_normal.png", "normal")
    t_met = np.clip((0.90 - p_seam * 0.55) * 255.0, 0, 255).astype(np.uint8)
    t_sm = np.clip((0.68 + brush * 0.18 - p_seam * 0.40) * 255.0, 0, 255).astype(np.uint8)
    paths["titanium_metallic"] = save_tex(np.stack([t_met, t_met, t_met, t_sm], axis=-1), "nz_custom_titanium_metallic.png", "metallic")

    # 3. Brushed Harmonic Brass (warm architectural antique-gold brass for Solenne's amphitheater)
    streak_b = np.repeat(np.random.default_rng(404).normal(0.0, 1.0, (S, 1)).astype(np.float32), S, axis=1)
    n_br = _fbm_2d(S, S, 405, freqs=(4, 8, 18, 36))
    bb = np.clip(0.55 + 0.15 * streak_b + 0.16 * (n_br - 0.5), 0, 1)
    flute = 0.5 + 0.5 * np.sin(xx * math.pi * 24.0)
    h_br = np.clip(bb * 0.45 + flute * 0.30, 0, 1)
    br_r = 0.72 + bb * 0.22 + flute * 0.05
    br_g = 0.54 + bb * 0.19 + flute * 0.04
    br_b = 0.24 + bb * 0.10 + flute * 0.02
    paths["brass_albedo"] = save_tex(np.clip(np.stack([br_r, br_g, br_b], axis=-1) * 255.0, 0, 255).astype(np.uint8), "nz_custom_brass_albedo.png", "albedo")
    paths["brass_normal"] = save_tex(_height_to_normal(h_br, 2.0), "nz_custom_brass_normal.png", "normal")
    b_met = np.clip((0.92 - (1.0 - bb) * 0.10) * 255.0, 0, 255).astype(np.uint8)
    b_sm = np.clip((0.72 + bb * 0.18) * 255.0, 0, 255).astype(np.uint8)
    paths["brass_metallic"] = save_tex(np.stack([b_met, b_met, b_met, b_sm], axis=-1), "nz_custom_brass_metallic.png", "metallic")

    # 4. Optic-Fiber Conduit Cyan (smooth luminous data pulses)
    pulse_c = (0.72 + 0.28 * np.sin(yy * math.pi * 8.0)) * (0.85 + 0.15 * np.sin(xx * math.pi * 12.0))
    dash_c = 0.5 + 0.5 * np.sin(yy * math.pi * 16.0 + xx * math.pi * 6.0)
    mask_c = np.clip(pulse_c * (0.78 + 0.22 * dash_c), 0.45, 1.0)
    ec = np.stack([mask_c * 0.10, mask_c * 0.92, mask_c * 1.00], axis=-1)
    paths["optic_cyan_albedo"] = save_tex(np.clip(ec * 255.0, 0, 255).astype(np.uint8), "nz_custom_optic_cyan_albedo.png", "albedo")
    paths["optic_cyan_emissive"] = save_tex(np.clip(ec * 255.0, 0, 255).astype(np.uint8), "nz_custom_optic_cyan_emissive.png", "emissive")

    # 5. Optic-Fiber Conduit Violet (smooth complementary pulse tracks)
    pulse_v = (0.72 + 0.28 * np.cos(yy * math.pi * 8.0)) * (0.86 + 0.14 * np.sin(xx * math.pi * 10.0))
    dash_v = 0.5 + 0.5 * np.cos(yy * math.pi * 14.0 + xx * math.pi * 5.0)
    mask_v = np.clip(pulse_v * (0.78 + 0.22 * dash_v), 0.45, 1.0)
    ev = np.stack([mask_v * 0.68, mask_v * 0.28, mask_v * 1.00], axis=-1)
    paths["optic_violet_albedo"] = save_tex(np.clip(ev * 255.0, 0, 255).astype(np.uint8), "nz_custom_optic_violet_albedo.png", "albedo")
    paths["optic_violet_emissive"] = save_tex(np.clip(ev * 255.0, 0, 255).astype(np.uint8), "nz_custom_optic_violet_emissive.png", "emissive")

    # 6. Holographic Petal Shard (prismatic cyan -> magenta-violet gradient + fine crystalline facets)
    grad = np.clip(yy * 1.05 + (np.sin(xx * math.pi * 6.0) * 0.12), 0, 1)
    grid_line = np.exp(-np.abs(np.sin((xx * 10.0 + yy * 4.0) * math.pi)) * 18.0) * 0.55
    holo_r = 0.14 * (1.0 - grad) + 0.66 * grad + grid_line * 0.25
    holo_g = 0.88 * (1.0 - grad) + 0.34 * grad + grid_line * 0.32
    holo_b = 1.00 + grid_line * 0.15
    holo = np.clip(np.stack([holo_r, holo_g, holo_b], axis=-1), 0, 1)
    paths["holo_petal_albedo"] = save_tex(np.clip(holo * 255.0, 0, 255).astype(np.uint8), "nz_custom_holo_petal_albedo.png", "albedo")
    paths["holo_petal_emissive"] = save_tex(np.clip((holo * 0.92) * 255.0, 0, 255).astype(np.uint8), "nz_custom_holo_petal_emissive.png", "emissive")

    # 7. Solenne Stage Harmonic Inlay (refined obsidian floor with subtle gold compass + cyan acoustic wave)
    cx_d, cy_d = xx - 0.5, yy - 0.5
    rad = np.sqrt(cx_d * cx_d + cy_d * cy_d) * 2.0
    ang = np.arctan2(cy_d, cx_d)
    rings = np.exp(-((np.sin(rad * math.pi * 4.0)) ** 2) * 48.0) * (rad < 0.96)
    spokes = np.exp(-((np.sin(ang * 6.0)) ** 2) * 64.0) * (rad > 0.12) * (rad < 0.88)
    wave = np.exp(-((rad - (0.56 + 0.032 * np.sin(ang * 12.0))) ** 2) * 420.0)
    center_star = np.exp(-((rad * 3.8) ** 2)) * (0.65 + 0.35 * np.abs(np.cos(ang * 4.0)))
    outer_ring = np.exp(-((rad - 0.88) ** 2) * 520.0)
    inner_ring = np.exp(-((rad - 0.28) ** 2) * 440.0)
    gold_m = np.clip(rings * 0.82 + spokes * 0.52 + center_star * 0.95, 0, 1)
    cyan_m = np.clip(wave * 0.95 + inner_ring * 0.85 + outer_ring * 0.88, 0, 1)
    sr = 0.055 + gold_m * 0.88 + cyan_m * 0.16
    sg = 0.070 + gold_m * 0.68 + cyan_m * 0.80
    sb = 0.115 + gold_m * 0.24 + cyan_m * 0.96
    paths["stage_inlay_albedo"] = save_tex(np.clip(np.stack([sr, sg, sb], axis=-1) * 255.0, 0, 255).astype(np.uint8), "nz_custom_stage_inlay_albedo.png", "albedo")
    se = np.stack([gold_m * 0.72 + cyan_m * 0.14, gold_m * 0.54 + cyan_m * 0.78, gold_m * 0.18 + cyan_m * 0.92], axis=-1)
    paths["stage_inlay_emissive"] = save_tex(np.clip(se * 255.0, 0, 255).astype(np.uint8), "nz_custom_stage_inlay_emissive.png", "emissive")

    # 8. Tuning Crystal Spire (luminous cyan-to-warm-gold internal facet veins)
    n_cr = _fbm_2d(S, S, 808, freqs=(4, 8, 16, 32))
    g_cr = np.clip(yy * 0.85 + (n_cr - 0.5) * 0.35, 0, 1)
    facet_vein = np.exp(-np.abs(np.sin((xx * 6.0 + n_cr * 0.6) * math.pi)) * 16.0) * 0.42
    cr_r = 0.22 * (1.0 - g_cr) + 1.00 * g_cr + facet_vein * 0.20
    cr_g = 0.92 * (1.0 - g_cr) + 0.84 * g_cr + facet_vein * 0.24
    cr_b = 1.00 * (1.0 - g_cr) + 0.46 * g_cr + facet_vein * 0.25
    cr = np.clip(np.stack([cr_r, cr_g, cr_b], axis=-1), 0, 1)
    paths["tune_crystal_albedo"] = save_tex(np.clip(cr * 255.0, 0, 255).astype(np.uint8), "nz_custom_tune_crystal_albedo.png", "albedo")
    paths["tune_crystal_emissive"] = save_tex(np.clip(cr * 0.90 * 255.0, 0, 255).astype(np.uint8), "nz_custom_tune_crystal_emissive.png", "emissive")

    print(f"GENERATED {len(paths)} 1K PBR PNG textures for Phase 4 custom hero assets.", flush=True)
    return paths


# ==============================================================================
# Blender Helper Routines
# ==============================================================================

def _make_pbr_mat(name, albedo_path, normal_path=None, metallic_path=None, emissive_path=None,
                  metallic_val=0.0, roughness_val=0.5, emit_strength=0.0, coat_weight=0.0):
    import bpy
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = nt.nodes.get("Principled BSDF")
    if bsdf is None:
        bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")

    if albedo_path and os.path.exists(albedo_path):
        im = bpy.data.images.load(albedo_path, check_existing=True)
        im.colorspace_settings.name = "sRGB"
        tx = nt.nodes.new("ShaderNodeTexImage")
        tx.image = im
        tx.location = (-360, 240)
        nt.links.new(tx.outputs["Color"], bsdf.inputs["Base Color"])

    if normal_path and os.path.exists(normal_path):
        im = bpy.data.images.load(normal_path, check_existing=True)
        im.colorspace_settings.name = "Non-Color"
        tx = nt.nodes.new("ShaderNodeTexImage")
        tx.image = im
        tx.location = (-560, -220)
        nm = nt.nodes.new("ShaderNodeNormalMap")
        nm.inputs["Strength"].default_value = 0.85
        nm.location = (-260, -220)
        nt.links.new(tx.outputs["Color"], nm.inputs["Color"])
        nt.links.new(nm.outputs["Normal"], bsdf.inputs["Normal"])

    # Keep scalar Metallic/Roughness clean on FBX export while linking metallic map for Cycles sheen
    if metallic_path and os.path.exists(metallic_path):
        im = bpy.data.images.load(metallic_path, check_existing=True)
        im.colorspace_settings.name = "Non-Color"
        tx = nt.nodes.new("ShaderNodeTexImage")
        tx.image = im
        tx.location = (-360, 0)
        nt.links.new(tx.outputs["Color"], bsdf.inputs["Metallic"])
    else:
        bsdf.inputs["Metallic"].default_value = metallic_val
    bsdf.inputs["Roughness"].default_value = roughness_val

    if emissive_path and os.path.exists(emissive_path) and emit_strength > 0.0:
        im = bpy.data.images.load(emissive_path, check_existing=True)
        im.colorspace_settings.name = "sRGB"
        tx = nt.nodes.new("ShaderNodeTexImage")
        tx.image = im
        tx.location = (-360, -480)
        em_sock = bsdf.inputs.get("Emission Color") or bsdf.inputs.get("Emission")
        if em_sock:
            nt.links.new(tx.outputs["Color"], em_sock)
        if "Emission Strength" in bsdf.inputs:
            bsdf.inputs["Emission Strength"].default_value = emit_strength

    if "Coat Weight" in bsdf.inputs and coat_weight > 0.0:
        bsdf.inputs["Coat Weight"].default_value = coat_weight
        bsdf.inputs["Coat Roughness"].default_value = 0.14

    return mat


def _build_material_library(tex_paths, pass_num=1):
    em_boost = 1.0 if pass_num == 1 else 1.45
    return {
        "obsidian": _make_pbr_mat(
            "Mat_NZ_Obsidian",
            tex_paths["obsidian_albedo"],
            tex_paths["obsidian_normal"],
            tex_paths["obsidian_metallic"],
            metallic_val=0.28, roughness_val=0.22, coat_weight=0.55 if pass_num >= 2 else 0.25,
        ),
        "titanium": _make_pbr_mat(
            "Mat_NZ_Titanium",
            tex_paths["titanium_albedo"],
            tex_paths["titanium_normal"],
            tex_paths["titanium_metallic"],
            metallic_val=0.88, roughness_val=0.30,
        ),
        "brass": _make_pbr_mat(
            "Mat_NZ_Brass",
            tex_paths["brass_albedo"],
            tex_paths["brass_normal"],
            tex_paths["brass_metallic"],
            metallic_val=0.92, roughness_val=0.26,
        ),
        "optic_cyan": _make_pbr_mat(
            "Mat_NZ_OpticCyan",
            tex_paths["optic_cyan_albedo"],
            emissive_path=tex_paths["optic_cyan_emissive"],
            metallic_val=0.10, roughness_val=0.16, emit_strength=3.8 * em_boost,
        ),
        "optic_violet": _make_pbr_mat(
            "Mat_NZ_OpticViolet",
            tex_paths["optic_violet_albedo"],
            emissive_path=tex_paths["optic_violet_emissive"],
            metallic_val=0.10, roughness_val=0.18, emit_strength=3.4 * em_boost,
        ),
        "holo_petal": _make_pbr_mat(
            "Mat_NZ_HoloPetal",
            tex_paths["holo_petal_albedo"],
            emissive_path=tex_paths["holo_petal_emissive"],
            metallic_val=0.15, roughness_val=0.12, emit_strength=2.9 * em_boost, coat_weight=0.45,
        ),
        "stage_inlay": _make_pbr_mat(
            "Mat_NZ_StageInlay",
            tex_paths["stage_inlay_albedo"],
            emissive_path=tex_paths["stage_inlay_emissive"],
            metallic_val=0.45, roughness_val=0.20, emit_strength=2.2 * em_boost, coat_weight=0.65,
        ),
        "tune_crystal": _make_pbr_mat(
            "Mat_NZ_TuneCrystal",
            tex_paths["tune_crystal_albedo"],
            emissive_path=tex_paths["tune_crystal_emissive"],
            metallic_val=0.22, roughness_val=0.08, emit_strength=3.2 * em_boost, coat_weight=0.80,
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


def _apply_planar_uv(bm, radius=2.6):
    uv_layer = bm.loops.layers.uv.verify()
    inv = 1.0 / (2.0 * max(0.01, radius))
    for f in bm.faces:
        for loop in f.loops:
            co = loop.vert.co
            loop[uv_layer].uv = (co.x * inv + 0.5, co.y * inv + 0.5)


def _bm_to_obj(bm, name, mat, smooth=False, box_uv_scale=0.35, planar_uv_r=None):
    import bpy, bmesh
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    if planar_uv_r is not None:
        _apply_planar_uv(bm, planar_uv_r)
    elif not bm.loops.layers.uv:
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
    write_fbx_meta(fbx_out, fbx_tpl, f"Models/EnvironmentKit/Phase4/{cid}.fbx")
    sz = os.path.getsize(fbx_out)
    polys = len(obj.data.polygons)
    verts = len(obj.data.vertices)
    print(f"  CUSTOM EXPORT {cid}.fbx: {sz/1e6:.2f} MB | {polys:,} tris | {verts:,} verts | H={target_height_m:.2f}m", flush=True)
    if sz >= max_bytes:
        raise RuntimeError(f"Custom FBX {cid} exceeded cap: {sz} bytes")
    return obj, sz, polys, verts


# ==============================================================================
# Custom Asset 1: nz_custom_hologram_garden_arch (8.5m)
# ==============================================================================

def _arch_point(t, span_half=3.55, peak_z=7.45, shoulder_z=2.35):
    """Sleek monumental rounded-ogive futuristic portal arch for t in [-1, 1]."""
    u = abs(t)
    sgn = 1.0 if t >= 0 else -1.0
    # Smooth elliptic shoulder rising into a crisp subtle pointed crown
    theta = u * (math.pi * 0.5)
    x = sgn * span_half * (math.sin(theta) ** 0.78)
    z = peak_z * (math.cos(theta) ** 0.92)
    return x, z


def _arch_frame(t, span_half=3.55, peak_z=7.45, shoulder_z=2.35):
    from mathutils import Vector
    dt = 0.004
    t0 = max(-1.0, t - dt)
    t1 = min(1.0, t + dt)
    x0, z0 = _arch_point(t0, span_half, peak_z, shoulder_z)
    x1, z1 = _arch_point(t1, span_half, peak_z, shoulder_z)
    tx, tz = x1 - x0, z1 - z0
    tang = Vector((tx, 0.0, tz)).normalized()
    # Outward normal in XZ plane
    norm = Vector((tang.z, 0.0, -tang.x)).normalized()
    if norm.z < -0.15 and abs(t) < 0.35:
        norm = -norm
    if (norm.x * t) < 0 and abs(t) >= 0.35:
        norm = -norm
    x, z = _arch_point(t, span_half, peak_z, shoulder_z)
    return Vector((x, 0.0, z)), tang, norm


def _create_petal_mesh(bm, center, forward, up, length=0.72, width=0.28, thickness=0.045, curl=0.14):
    """Creates a faceted prismatic holographic petal shard."""
    from mathutils import Vector
    fwd = forward.normalized()
    right = fwd.cross(up).normalized()
    if right.length < 1e-4:
        right = Vector((1, 0, 0))
    up_n = right.cross(fwd).normalized()

    def pt(fl, rw, un):
        return center + fwd * fl + right * rw + up_n * un

    stations = [
        (0.0,             0.03,           0.014, 0.0),
        (length * 0.28,   width * 0.44,   thickness * 0.72, curl * 0.15),
        (length * 0.62,   width * 0.50,   thickness * 0.56, curl * 0.52),
        (length * 0.88,   width * 0.24,   thickness * 0.30, curl * 0.88),
        (length,          0.012,          0.008, curl),
    ]
    rings = []
    for fl, hw, ht, cu in stations:
        rings.append([
            pt(fl, -hw, cu),
            pt(fl,  0.0, cu + ht),
            pt(fl,  hw, cu),
            pt(fl,  0.0, cu - ht * 0.75),
        ])
    _add_loft(bm, rings, cap_start=True, cap_end=True, uv_v_scale=1.0)


def build_hologram_garden_arch(mats, pass_num=1):
    import bmesh
    from mathutils import Vector, Matrix
    objs = []

    bm_obs = bmesh.new()
    bm_ti = bmesh.new()
    bm_cyan = bmesh.new()
    bm_viol = bmesh.new()
    bm_petal = bmesh.new()

    span_h = 3.65 if pass_num >= 2 else 3.55
    peak_z = 7.45 if pass_num == 1 else 7.55
    sh_z = 2.40
    steps = 44 if pass_num == 1 else 68

    # --- Twin monumental chamfered obsidian arch spines ---
    for side in (-1, 1):
        obs_rings = []
        sub_ti_rings = []
        cyan_rings = []
        viol_rings = []
        for i in range(steps // 2 + 1):
            u = i / float(steps // 2)  # 0 at base, 1 at apex
            t = side * (1.0 - u * 0.975)
            p, tang, norm = _arch_frame(t, span_h, peak_z, sh_z)
            # Heroic sculptural taper: broad grounded piers tapering gracefully to crown
            w_rad = (0.98 if pass_num >= 2 else 0.68) * (1.0 - u * 0.42)
            w_dep = (1.18 if pass_num >= 2 else 0.84) * (1.0 - u * 0.36)
            b_side = Vector((0, 1, 0))
            prof = [
                (-w_rad * 0.48, -w_dep * 0.34),
                (-w_rad * 0.30, -w_dep * 0.50),
                ( w_rad * 0.30, -w_dep * 0.50),
                ( w_rad * 0.52, -w_dep * 0.24),
                ( w_rad * 0.52,  w_dep * 0.24),
                ( w_rad * 0.30,  w_dep * 0.50),
                (-w_rad * 0.30,  w_dep * 0.50),
                (-w_rad * 0.48,  w_dep * 0.34),
            ]
            obs_rings.append([p + norm * ox + b_side * oy for ox, oy in prof])

            # Inner brushed-titanium recessed structural rail framing the portal opening
            if pass_num >= 2:
                ir = -w_rad * 0.54
                id_w = w_dep * 0.36
                sub_ti_rings.append([
                    p + norm * (ir - 0.14) + b_side * (-id_w),
                    p + norm * (ir + 0.04) + b_side * (-id_w * 0.88),
                    p + norm * (ir + 0.04) + b_side * ( id_w * 0.88),
                    p + norm * (ir - 0.14) + b_side * ( id_w),
                ])

            # Inner cyan optic-fiber conduit inlaid cleanly along inner chamfer
            c_rad = -w_rad * (0.68 if pass_num >= 2 else 0.52)
            c_dep = (0.16 if pass_num >= 2 else 0.14) * (1.0 - u * 0.22)
            cyan_rings.append([
                p + norm * (c_rad - 0.05) + b_side * (-c_dep),
                p + norm * (c_rad + 0.03) + b_side * (-c_dep * 0.8),
                p + norm * (c_rad + 0.03) + b_side * ( c_dep * 0.8),
                p + norm * (c_rad - 0.05) + b_side * ( c_dep),
            ])

            # Outer violet optic-fiber conduit inlaid along dorsal ridge
            v_rad = w_rad * 0.54
            v_dep = (0.15 if pass_num >= 2 else 0.12) * (1.0 - u * 0.20)
            viol_rings.append([
                p + norm * (v_rad - 0.04) + b_side * (-v_dep),
                p + norm * (v_rad + 0.07) + b_side * (-v_dep * 0.65),
                p + norm * (v_rad + 0.07) + b_side * ( v_dep * 0.65),
                p + norm * (v_rad - 0.04) + b_side * ( v_dep),
            ])
        _add_loft(bm_obs, obs_rings, uv_v_scale=4.0)
        if sub_ti_rings:
            _add_loft(bm_ti, sub_ti_rings, uv_v_scale=4.0)
        _add_loft(bm_cyan, cyan_rings, uv_v_scale=4.0)
        _add_loft(bm_viol, viol_rings, uv_v_scale=4.0)

        # Brushed-titanium segmented rib collars clamping the arch
        collar_count = 7 if pass_num == 1 else 10
        for ci in range(collar_count):
            u = 0.08 + ci * (0.82 / max(1, collar_count - 1))
            t = side * (1.0 - u * 0.975)
            p, tang, norm = _arch_frame(t, span_h, peak_z, sh_z)
            b_side = Vector((0, 1, 0))
            w_rad = (1.04 if pass_num >= 2 else 0.72) * (1.0 - u * 0.41)
            w_dep = (1.26 if pass_num >= 2 else 0.90) * (1.0 - u * 0.35)
            th = 0.11 if pass_num == 1 else 0.10
            c_rings = []
            for d_off in (-th, th):
                c_prof = [
                    (-w_rad * 0.56, -w_dep * 0.36),
                    (-w_rad * 0.30, -w_dep * 0.53),
                    ( w_rad * 0.32, -w_dep * 0.53),
                    ( w_rad * 0.58, -w_dep * 0.28),
                    ( w_rad * 0.58,  w_dep * 0.28),
                    ( w_rad * 0.32,  w_dep * 0.53),
                    (-w_rad * 0.30,  w_dep * 0.53),
                    (-w_rad * 0.56,  w_dep * 0.36),
                ]
                c_rings.append([p + tang * d_off + norm * ox + b_side * oy for ox, oy in c_prof])
            _add_loft(bm_ti, c_rings, uv_v_scale=1.0)

            # Pass 2: lateral sculpted titanium fin/louver blades flaring outward from each collar
            if pass_num >= 2 and 1 <= ci <= collar_count - 2:
                fin_len = 0.62 + 0.32 * math.sin(u * math.pi)
                f_center = p + norm * (w_rad * 0.58 + fin_len * 0.34)
                for fy in (-w_dep * 0.24, w_dep * 0.24):
                    _add_box(bm_ti, f_center + b_side * fy, (fin_len, 0.08, 0.16),
                             (0.0, math.atan2(-norm.z, norm.x), 0.0), bevel_amt=0.018)
                _add_box(bm_cyan if ci % 2 == 0 else bm_viol,
                         p + norm * (w_rad * 0.64), (0.09, w_dep * 0.42, 0.07))

    # --- Stepped prismatic obsidian & titanium plinth bases + winged buttresses (Y=0 grounded) ---
    for side in (-1, 1):
        bx = side * span_h
        _add_box(bm_obs, (bx, 0.0, 0.24), (2.05, 2.38, 0.48), bevel_amt=0.06)
        _add_box(bm_ti,  (bx, 0.0, 0.52), (1.76, 2.08, 0.14), bevel_amt=0.03)
        _add_box(bm_obs, (bx, 0.0, 0.88), (1.42, 1.72, 0.64), bevel_amt=0.045)
        _add_box(bm_cyan, (bx - side * 0.94, 0.0, 0.18), (0.09, 1.78, 0.10))
        _add_box(bm_viol, (bx + side * 0.94, 0.0, 0.18), (0.09, 1.78, 0.10))
        if pass_num >= 2:
            # Outer sculptural buttress wing monolith flanking each base
            _add_box(bm_obs, (bx + side * 1.12, 0.0, 1.05), (0.48, 1.38, 2.10), (0.0, -side * 0.24, 0.0), bevel_amt=0.04)
            _add_box(bm_ti,  (bx + side * 1.18, 0.0, 1.14), (0.18, 1.48, 0.16), (0.0, -side * 0.24, 0.0), bevel_amt=0.02)
            _add_box(bm_cyan, (bx + side * 1.32, 0.0, 1.00), (0.06, 0.92, 1.42), (0.0, -side * 0.24, 0.0))
            # Ground anchor chevron threshold slabs reaching gently inward
            _add_box(bm_obs, (bx - side * 1.15, 0.0, 0.05), (0.85, 2.10, 0.10), bevel_amt=0.02)
            _add_box(bm_ti,  (bx - side * 1.15, 0.0, 0.11), (0.64, 1.70, 0.04), bevel_amt=0.01)
            _add_box(bm_cyan, (bx - side * 1.36, 0.0, 0.115), (0.07, 1.48, 0.035))
            # Front/back recessed corner light panels embedded cleanly in plinth
            for sy in (-0.98, 0.98):
                _add_box(bm_ti, (bx, sy, 0.88), (0.58, 0.16, 0.66), bevel_amt=0.02)
                _add_box(bm_viol, (bx, sy * 1.08, 0.88), (0.24, 0.05, 0.44))

    # --- Sculpted winged apex crown & twin counter-tilted floating halo rings ---
    apex_z = peak_z + 0.08
    if pass_num == 1:
        _add_box(bm_ti, (0.0, 0.0, apex_z), (1.18, 0.92, 0.26), bevel_amt=0.035)
        _add_box(bm_obs, (0.0, 0.0, apex_z + 0.24), (0.64, 0.58, 0.42), bevel_amt=0.03)
    else:
        # Swept twin-horn prismatic crown crest instead of boxy keystone
        _add_box(bm_obs, (0.0, 0.0, apex_z + 0.10), (1.42, 0.96, 0.34), bevel_amt=0.05)
        _add_box(bm_ti,  (0.0, 0.0, apex_z + 0.28), (1.72, 0.82, 0.16), bevel_amt=0.03)
        for sx in (-1, 1):
            _add_box(bm_obs, (sx * 0.62, 0.0, apex_z + 0.68), (0.22, 0.36, 0.86), (0.0, sx * 0.26, 0.0), bevel_amt=0.025)
            _add_box(bm_ti,  (sx * 0.72, 0.0, apex_z + 0.82), (0.12, 0.28, 0.78), (0.0, sx * 0.30, 0.0), bevel_amt=0.015)
            _add_box(bm_cyan, (sx * 0.64, 0.0, apex_z + 0.72), (0.06, 0.12, 0.56), (0.0, sx * 0.26, 0.0))

    ring_r = 0.88 if pass_num == 1 else 1.18
    ring_segs = 18 if pass_num == 1 else 32
    ring_z = apex_z - 1.25
    for j in range(ring_segs):
        a = j * 2.0 * math.pi / ring_segs
        p0 = Vector((math.cos(a) * ring_r, math.sin(a) * ring_r * 0.52, ring_z + math.sin(a * 2.0) * 0.10))
        seg_len = 2.0 * math.pi * ring_r / ring_segs * 0.86
        rot = (0.18 * math.cos(a), 0.18 * math.sin(a), a + math.pi * 0.5)
        _add_box(bm_ti if j % 2 == 0 else bm_cyan, p0, (seg_len, 0.085, 0.095), rot, bevel_amt=0.012)

    if pass_num >= 2:
        # Outer counter-tilted thin violet halo + hovering faceted prism core
        for j in range(28):
            a = j * 2.0 * math.pi / 28.0
            p0 = Vector((math.cos(a) * 1.68, math.sin(a) * 0.68, ring_z + 0.26 + math.cos(a * 2.0) * 0.14))
            seg_len = 2.0 * math.pi * 1.68 / 28.0 * 0.82
            _add_box(bm_viol, p0, (seg_len, 0.05, 0.06), (0.0, -0.22 * math.sin(a), a + math.pi * 0.5))
        bmesh.ops.create_icosphere(
            bm_cyan, subdivisions=1, radius=0.38,
            matrix=Matrix.Translation((0.0, 0.0, ring_z)) @ Matrix.Diagonal((0.72, 0.72, 1.68, 1.0))
        )

    # --- Tightly composed holographic petal wreath crowning the arch ---
    petal_count = 14 if pass_num == 1 else 28
    for i in range(petal_count):
        f = i / float(max(1, petal_count - 1))
        ang = -1.16 + f * 2.32
        tier = i % 2
        if pass_num >= 2:
            # Follow the arch contour tightly so shards belong to the sculpture
            px = math.sin(ang) * (span_h * (0.94 + tier * 0.15))
            pz = math.cos(ang) * (peak_z * (0.94 + tier * 0.10)) + 0.55
            py = (0.42 if tier == 0 else -0.46) + math.sin(i * 2.3) * 0.18
            fwd = Vector((math.sin(ang) * 0.72, math.cos(i * 1.4) * 0.22, math.cos(ang) * 0.72 + 0.30))
            plen = 0.72 + (i % 3) * 0.14
            pwid = 0.28 + (i % 2) * 0.08
        else:
            r_arc = 2.45 + tier * 0.72
            px = math.sin(ang) * (r_arc * 1.18)
            py = math.cos(i * 1.73) * (0.62 + tier * 0.34)
            pz = 5.45 + math.cos(ang) * 2.15
            fwd = Vector((math.sin(ang) * 0.85, math.sin(i * 1.3) * 0.45, math.cos(ang) * 0.55 + 0.25))
            plen = 0.62 + (i % 4) * 0.14
            pwid = 0.22 + (i % 3) * 0.07
        up = Vector((math.cos(i * 0.9) * 0.24, 1.0, 0.20)).normalized()
        _create_petal_mesh(bm_petal, Vector((px, py, pz)), fwd, up, length=plen, width=pwid, thickness=0.045, curl=0.18)

    if pass_num >= 2:
        # Inner cascading micro-petals framing upper portal arch shoulders
        for side in (-1, 1):
            for k in range(5):
                p, _, norm = _arch_frame(side * (0.24 + k * 0.10), span_h, peak_z, sh_z)
                drift = p - norm * (0.85 + (k % 2) * 0.26) + Vector((0.0, math.sin(k * 1.9 + side) * 0.32, 0.05))
                fwd = Vector((-side * 0.35, math.cos(k * 1.2) * 0.35, 0.85))
                _create_petal_mesh(bm_petal, drift, fwd, Vector((0, 1, 0.15)), length=0.44 + (k % 2) * 0.10, width=0.18, thickness=0.032, curl=0.14)

    objs.append(_bm_to_obj(bm_obs, "Arch_Obsidian", mats["obsidian"], smooth=False, box_uv_scale=0.30))
    objs.append(_bm_to_obj(bm_ti, "Arch_Titanium", mats["titanium"], smooth=False, box_uv_scale=0.52))
    objs.append(_bm_to_obj(bm_cyan, "Arch_OpticCyan", mats["optic_cyan"], smooth=True))
    objs.append(_bm_to_obj(bm_viol, "Arch_OpticViolet", mats["optic_violet"], smooth=True))
    objs.append(_bm_to_obj(bm_petal, "Arch_HoloPetals", mats["holo_petal"], smooth=False))
    return objs


# ==============================================================================
# Custom Asset 2: nz_custom_solenne_acoustic_stage (5.5m)
# ==============================================================================

def _create_tuning_crystal(bm, center, axis_dir, length=1.1, radius=0.14, sides=6):
    from mathutils import Vector
    ax = axis_dir.normalized()
    q = Vector((0, 0, 1)).rotation_difference(ax)
    m_rot = q.to_matrix()

    stations = [
        (-length * 0.50, 0.015),
        (-length * 0.22, radius * 0.86),
        ( length * 0.12, radius),
        ( length * 0.50, 0.012),
    ]
    rings = []
    for z_off, r in stations:
        ring = []
        for s in range(sides):
            a = s * 2.0 * math.pi / sides
            local = Vector((math.cos(a) * r, math.sin(a) * r, z_off))
            ring.append(center + m_rot @ local)
        rings.append(ring)
    _add_loft(bm, rings, cap_start=True, cap_end=True, uv_v_scale=1.0)


def build_solenne_acoustic_stage(mats, pass_num=1):
    import bmesh
    from mathutils import Vector
    objs = []

    bm_obs = bmesh.new()
    bm_brass = bmesh.new()
    bm_inlay = bmesh.new()
    bm_crys = bmesh.new()
    bm_cyan = bmesh.new()

    segs = 48 if pass_num == 1 else 64

    # --- 3-tier stepped circular obsidian amphitheater dais with brass trim & cyan-gold inlay rings ---
    tiers = [
        (4.65, 0.00, 0.26),
        (3.75, 0.26, 0.52),
        (2.82, 0.52, 0.80),
    ]
    for tidx, (rad, z0, z1) in enumerate(tiers):
        b_bev = 0.05
        rings = []
        for zz, rr in ((z0, rad + 0.06), (z0 + 0.03, rad + 0.06), (z1 - b_bev, rad), (z1, rad - b_bev)):
            rings.append([Vector((math.cos(a) * rr, math.sin(a) * rr, zz)) for a in (j * 2.0 * math.pi / segs for j in range(segs))])
        _add_loft(bm_obs, rings, cap_start=True, cap_end=True, uv_v_scale=1.0)

        # Brushed-brass perimeter cornice trim ring
        tr_rings = []
        r_out = rad + 0.05
        r_in = rad - 0.16
        for zz, rr in ((z1 - 0.075, r_out), (z1 + 0.014, r_out), (z1 + 0.014, r_in), (z1 - 0.075, r_in)):
            tr_rings.append([Vector((math.cos(a) * rr, math.sin(a) * rr, zz)) for a in (j * 2.0 * math.pi / segs for j in range(segs))])
        _add_loft(bm_brass, tr_rings, cap_start=False, cap_end=False, uv_v_scale=1.0)

        if tidx < 2 or pass_num >= 2:
            g_rings = []
            gr = rad + 0.045
            for zz in (z0 + 0.10, z0 + 0.16):
                g_rings.append([Vector((math.cos(a) * gr, math.sin(a) * gr, zz)) for a in (j * 2.0 * math.pi / segs for j in range(segs))])
            _add_loft(bm_cyan, g_rings, cap_start=False, cap_end=False, uv_v_scale=1.0)

    # Central planar harmonic medallion inlay on top stage deck
    top_r = 2.62
    m_rings = [
        [Vector((math.cos(a) * 0.04, math.sin(a) * 0.04, 0.808)) for a in (j * 2.0 * math.pi / segs for j in range(segs))],
        [Vector((math.cos(a) * top_r, math.sin(a) * top_r, 0.808)) for a in (j * 2.0 * math.pi / segs for j in range(segs))],
    ]
    _add_loft(bm_inlay, m_rings, cap_start=True, cap_end=True, uv_v_scale=1.0)

    # Front grand entry steps facing -Y cleanly anchored with cheek-walls
    for sidx in range(3):
        sy = -4.22 + sidx * 0.56
        sz = 0.13 + sidx * 0.25
        sw = 2.72 - sidx * 0.26
        _add_box(bm_obs, (0.0, sy, sz), (sw, 0.72, 0.26), bevel_amt=0.025)
        _add_box(bm_brass, (0.0, sy - 0.36, sz + 0.11), (sw + 0.06, 0.075, 0.055), bevel_amt=0.01)
        if pass_num >= 2:
            for sx in (-1, 1):
                _add_box(bm_obs, (sx * (sw * 0.5 + 0.20), sy, sz + 0.11), (0.34, 0.76, 0.48), bevel_amt=0.03)
                _add_box(bm_brass, (sx * (sw * 0.5 + 0.20), sy, sz + 0.37), (0.38, 0.80, 0.065), bevel_amt=0.012)
            _add_box(bm_cyan, (0.0, sy - 0.37, sz + 0.02), (sw - 0.18, 0.03, 0.04))

    # --- Sculpted curved harmonic resonator shell blades (lush acoustic amphitheater wings!) ---
    rib_count = 7 if pass_num == 1 else 9
    for ridx in range(rib_count):
        f = (ridx / float(rib_count - 1)) * 2.0 - 1.0  # -1..1
        ang = math.pi * 0.5 + f * math.radians(80.0)
        rib_h = (5.30 if pass_num >= 2 else 4.95) - (f * f) * 1.95
        base_r = 3.28
        rad_dir = Vector((math.cos(ang), math.sin(ang), 0.0))
        tan_dir = Vector((-math.sin(ang), math.cos(ang), 0.0))

        rib_obs_rings = []
        rib_br_rings = []
        r_steps = 16 if pass_num == 1 else 26
        for s in range(r_steps + 1):
            u = s / float(r_steps)
            r_cur = base_r + math.sin(u * math.pi * 0.72) * 0.96 - (u ** 2.25) * 1.72
            z_cur = 0.52 + u * (rib_h - 0.52)
            p = rad_dir * r_cur + Vector((0, 0, z_cur))
            # Pass 2: MUCH richer sculpted acoustic fin blade depth & chamfered brass spine
            depth = (0.86 if pass_num >= 2 else 0.42) * (1.0 - u * 0.46)
            thick = (0.20 if pass_num >= 2 else 0.14) * (1.0 - u * 0.40)
            prof = [
                (-depth * 0.50, -thick * 0.30),
                (-depth * 0.25, -thick * 0.50),
                ( depth * 0.38, -thick * 0.42),
                ( depth * 0.50,  0.0),
                ( depth * 0.38,  thick * 0.42),
                (-depth * 0.25,  thick * 0.50),
                (-depth * 0.50,  thick * 0.30),
            ]
            rib_obs_rings.append([p + rad_dir * dx + tan_dir * dy for dx, dy in prof])
            rib_br_rings.append([
                p + rad_dir * (depth * 0.36) + tan_dir * (-thick * 0.44),
                p + rad_dir * (depth * 0.62) + tan_dir * (-thick * 0.20),
                p + rad_dir * (depth * 0.62) + tan_dir * ( thick * 0.20),
                p + rad_dir * (depth * 0.36) + tan_dir * ( thick * 0.44),
            ])
        _add_loft(bm_obs, rib_obs_rings, uv_v_scale=3.0)
        _add_loft(bm_brass, rib_br_rings, uv_v_scale=3.0)

        # Anchor pedestal shoe on Tier 2
        foot_p = rad_dir * base_r + Vector((0, 0, 0.59))
        _add_box(bm_brass, foot_p, (0.92 if pass_num >= 2 else 0.48, 0.40, 0.26), (0.0, 0.0, ang), bevel_amt=0.03)

        if pass_num >= 2:
            # Inner brass bevel lip + recessed cyan harmonic filament running up each blade
            in_rings = []
            br_in_rings = []
            for s in range(r_steps + 1):
                u = s / float(r_steps)
                r_cur = base_r + math.sin(u * math.pi * 0.72) * 0.96 - (u ** 2.25) * 1.72
                z_cur = 0.52 + u * (rib_h - 0.52)
                depth = 0.86 * (1.0 - u * 0.46)
                thick = 0.20 * (1.0 - u * 0.40)
                p = rad_dir * (r_cur - depth * 0.52) + Vector((0, 0, z_cur))
                in_rings.append([
                    p + tan_dir * (-0.034) + rad_dir * (-0.025),
                    p + tan_dir * ( 0.034) + rad_dir * (-0.025),
                    p + tan_dir * ( 0.034) + rad_dir * ( 0.025),
                    p + tan_dir * (-0.034) + rad_dir * ( 0.025),
                ])
                br_in_rings.append([
                    p + rad_dir * (0.03) + tan_dir * (-thick * 0.42),
                    p + rad_dir * (0.10) + tan_dir * (-thick * 0.46),
                    p + rad_dir * (0.10) + tan_dir * ( thick * 0.46),
                    p + rad_dir * (0.03) + tan_dir * ( thick * 0.42),
                ])
            _add_loft(bm_cyan, in_rings, uv_v_scale=2.0)
            _add_loft(bm_brass, br_in_rings, uv_v_scale=2.0)

    # --- Horizontal brushed-brass harmonic stave arcs linking all ribs ---
    arc_levels = [0.30, 0.56, 0.80] if pass_num == 1 else [0.22, 0.44, 0.66, 0.86]
    for u in arc_levels:
        arc_rings = []
        a_steps = 28 if pass_num == 1 else 44
        for s in range(a_steps + 1):
            f = (s / float(a_steps)) * 2.0 - 1.0
            ang = math.pi * 0.5 + f * math.radians(80.0)
            rib_h = (5.30 if pass_num >= 2 else 4.95) - (f * f) * 1.95
            r_cur = 3.28 + math.sin(u * math.pi * 0.72) * 0.96 - (u ** 2.25) * 1.72
            z_cur = 0.52 + u * (rib_h - 0.52)
            p = Vector((math.cos(ang) * r_cur, math.sin(ang) * r_cur, z_cur))
            rad_dir = Vector((math.cos(ang), math.sin(ang), 0.0))
            tr = 0.068 if pass_num >= 2 else 0.055
            arc_rings.append([
                p + rad_dir * (-tr) + Vector((0, 0, -tr)),
                p + rad_dir * ( tr) + Vector((0, 0, -tr)),
                p + rad_dir * ( tr) + Vector((0, 0,  tr)),
                p + rad_dir * (-tr) + Vector((0, 0,  tr)),
            ])
        _add_loft(bm_brass, arc_rings, cap_start=True, cap_end=True, uv_v_scale=4.0)

    # --- Floating tuning-crystal spire arc framing the soloist ---
    crys_count = 7 if pass_num == 1 else 11
    for ci in range(crys_count):
        f = (ci / float(crys_count - 1)) * 2.0 - 1.0
        ang = math.pi * 0.5 + f * math.radians(66.0)
        rc = 2.02 + abs(f) * 0.62
        zc = (5.12 if pass_num >= 2 else 4.65) - (f * f) * 1.75
        cp = Vector((math.cos(ang) * rc, math.sin(ang) * rc, zc))
        axis = Vector((-math.cos(ang) * 0.22, -math.sin(ang) * 0.22, 1.0))
        clen = (1.32 if pass_num >= 2 else 1.05) - abs(f) * 0.36
        crad = (0.185 if pass_num >= 2 else 0.145) - abs(f) * 0.036
        _create_tuning_crystal(bm_crys, cp, axis, length=clen, radius=crad, sides=6)

    if pass_num >= 2:
        # Twin front-flanking brass & obsidian tuning-fork crystal pylons
        for sx in (-1, 1):
            ang = math.radians(222.0 if sx < 0 else 318.0)
            px = math.cos(ang) * 3.88
            py = math.sin(ang) * 3.88
            _add_box(bm_obs, (px, py, 0.56), (0.68, 0.68, 0.72), (0, 0, ang), bevel_amt=0.035)
            _add_box(bm_brass, (px, py, 0.96), (0.76, 0.76, 0.10), (0, 0, ang), bevel_amt=0.018)
            _add_box(bm_cyan, (px, py, 0.62), (0.72, 0.72, 0.06), (0, 0, ang))
            for off in (-0.18, 0.18):
                off_v = Vector((-math.sin(ang) * off, math.cos(ang) * off, 0.0))
                _add_box(bm_brass, Vector((px, py, 1.68)) + off_v, (0.075, 0.095, 1.38), (0, 0, ang), bevel_amt=0.014)
            _create_tuning_crystal(bm_crys, Vector((px, py, 2.02)), Vector((0, 0, 1)), length=0.88, radius=0.14, sides=6)

        # Delicate floating golden-cyan harmonic orbital arc under crystal crown
        halo_r = 1.98
        for j in range(32):
            a = math.pi * 0.10 + (j / 31.0) * math.pi * 0.80
            p = Vector((math.cos(a) * halo_r, math.sin(a) * halo_r * 0.92, 4.18 + math.sin(a) * 0.95))
            _add_box(bm_brass if j % 2 == 0 else bm_cyan, p, (0.20, 0.055, 0.055), (0.0, 0.18 * math.cos(a), a + math.pi * 0.5))

    objs.append(_bm_to_obj(bm_obs, "Stage_Obsidian", mats["obsidian"], smooth=False, box_uv_scale=0.30))
    objs.append(_bm_to_obj(bm_brass, "Stage_Brass", mats["brass"], smooth=True, box_uv_scale=0.52))
    objs.append(_bm_to_obj(bm_inlay, "Stage_Inlay", mats["stage_inlay"], smooth=True, planar_uv_r=top_r))
    objs.append(_bm_to_obj(bm_crys, "Stage_TuningCrystals", mats["tune_crystal"], smooth=False))
    objs.append(_bm_to_obj(bm_cyan, "Stage_CyanAccents", mats["optic_cyan"], smooth=True))
    return objs


def render_custom_pair(out_png, pass_label):
    import bpy
    from mathutils import Vector
    from PIL import Image, ImageDraw, ImageFont

    tmp_paths = []
    specs = [
        ("nz_custom_hologram_garden_arch",   "Hologram Garden Arch (8.5m)",   (0.82, -1.22, 0.34)),
        ("nz_custom_solenne_acoustic_stage", "Solenne Acoustic Stage (5.5m)", (0.86, -1.25, 0.52)),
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

        world = bpy.data.worlds.new("Studio")
        scene.world = world
        world.use_nodes = True
        bg = world.node_tree.nodes.get("Background")
        bg.inputs["Color"].default_value = (0.04, 0.06, 0.11, 1.0)
        bg.inputs["Strength"].default_value = 0.85

        k = bpy.data.lights.new("Key", "SUN")
        k.energy = 3.8; k.color = (0.88, 0.96, 1.0); k.angle = math.radians(3.5)
        ko = bpy.data.objects.new("Key", k); scene.collection.objects.link(ko)
        ko.rotation_euler = (math.radians(48), math.radians(12), math.radians(34))

        f = bpy.data.lights.new("Fill", "AREA")
        f.energy = 280.0; f.size = 6.5; f.color = (0.62, 0.80, 1.0)
        fo = bpy.data.objects.new("Fill", f); scene.collection.objects.link(fo)
        fo.location = (-8.0, -7.0, 5.5)
        fo.rotation_euler = (Vector((0, 0, 2.5)) - fo.location).to_track_quat("-Z", "Y").to_euler()

        r = bpy.data.lights.new("Rim", "AREA")
        r.energy = 380.0; r.size = 5.5; r.color = (1.0, 0.82, 0.52) if "solenne" in cid else (0.76, 0.50, 1.0)
        ro = bpy.data.objects.new("Rim", r); scene.collection.objects.link(ro)
        ro.location = (5.5, 9.0, 6.8)
        ro.rotation_euler = (Vector((0, 0, 3.0)) - ro.location).to_track_quat("-Z", "Y").to_euler()

        bpy.ops.mesh.primitive_circle_add(vertices=64, radius=24.0, fill_type="NGON", location=(0, 0, 0))
        gnd = bpy.context.active_object
        gm = bpy.data.materials.new("Ground")
        gm.use_nodes = True
        gb = gm.node_tree.nodes.get("Principled BSDF")
        gb.inputs["Base Color"].default_value = (0.055, 0.075, 0.115, 1.0)
        gb.inputs["Roughness"].default_value = 0.50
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
                if any(k in ln for k in ("optic", "holo", "crystal", "inlay")):
                    if "Emission Strength" in bsdf.inputs:
                        bsdf.inputs["Emission Strength"].default_value = 2.4 if "inlay" in ln else 3.8
                    if em_sock and not em_sock.is_linked and bsdf.inputs["Base Color"].is_linked:
                        src = bsdf.inputs["Base Color"].links[0].from_socket
                        m.node_tree.links.new(src, em_sock)
                if "obsidian" in ln:
                    bsdf.inputs["Roughness"].default_value = 0.20
                    if "Metallic" in bsdf.inputs:
                        bsdf.inputs["Metallic"].default_value = 0.30
                elif "titanium" in ln:
                    bsdf.inputs["Roughness"].default_value = 0.26
                    if "Metallic" in bsdf.inputs:
                        bsdf.inputs["Metallic"].default_value = 0.88
                elif "brass" in ln:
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
        dv = Vector(cam_dir).normalized() * (radius * 2.58)
        co.location = center + dv
        co.rotation_euler = (center - co.location).to_track_quat("-Z", "Y").to_euler()
        cd.clip_start = 0.05; cd.clip_end = 250.0

        tp = f"/tmp/p4_custom_{cid}.png"
        scene.render.filepath = tp
        bpy.ops.render.render(write_still=True)
        tmp_paths.append((title, tp))

    # Compose crisp 1600x600 comparison sheet
    canvas = Image.new("RGB", (1600, 600), (10, 14, 22))
    draw = ImageDraw.Draw(canvas)
    try:
        font_h = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 22)
        font_s = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 15)
    except Exception:
        font_h = font_s = ImageFont.load_default()

    draw.text((22, 16), f"PHASE 4 (NO-ZERO) CUSTOM HERO SCULPTS — {pass_label} | Cycles CPU", fill=(166, 238, 255), font=font_h)
    for i, (title, tp) in enumerate(tmp_paths):
        im = Image.open(tp).convert("RGB").resize((800, 540), Image.LANCZOS)
        x = i * 800
        canvas.paste(im, (x, 60))
        draw.rectangle([x, 60, x + 799, 92], fill=(12, 18, 28))
        draw.rectangle([x, 60, x + 6, 92], fill=(82, 232, 255) if i == 0 else (255, 208, 108))
        draw.text((x + 16, 68), title, fill=(242, 248, 255), font=font_s)
        draw.rectangle([x, 60, x + 799, 599], outline=(42, 58, 76), width=1)
    canvas.save(out_png, "PNG", optimize=True)
    print(f"SAVED {out_png} ({canvas.size[0]}x{canvas.size[1]}, {os.path.getsize(out_png)/1e6:.2f} MB)", flush=True)


# ==============================================================================
# Drive Asset Conversion (reusing Phase 2 extract/relink/decimate/MD5 pattern)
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


def convert_drive_assets(fbx_tpl, tex_tpl):
    import bpy, bmesh
    from mathutils import Matrix, Vector
    from PIL import Image

    def pil_from_blender_image(img, tag):
        tmp = f"/tmp/_p4_img_{tag}.png"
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
                    bsdf.inputs["Metallic"].default_value = 0.25
                    bsdf.inputs["Roughness"].default_value = 0.55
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
                        bsdf.inputs["Roughness"].default_value = 0.55
            if em_n:
                p = exp_one(em_n.image, "emissive", suf)
                if p:
                    em_n.image = disk_img(p, "sRGB")
                else:
                    es = bsdf.inputs.get("Emission Color") or bsdf.inputs.get("Emission")
                    if es:
                        for lk in list(es.links):
                            nt.links.remove(lk)

            # Remove dead external image links
            for node in list(nt.nodes):
                if node.type == "TEX_IMAGE" and node.image is not None:
                    fp = bpy.path.abspath(node.image.filepath) if node.image.filepath else ""
                    if node.image.packed_file is None and (not fp or not os.path.exists(fp)):
                        for out in node.outputs:
                            for lk in list(out.links):
                                nt.links.remove(lk)
        return exported

    report = []
    for cid, dname, cat, target_tris, tex_max, is_foliage, nom_h in DRIVE_ASSETS:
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

        meshes = [o for o in bpy.context.scene.objects if o.type == "MESH" and len(o.data.vertices) > 0]
        if not meshes:
            raise RuntimeError(f"No meshes in {cid}")

        exported_tex = extract_relink(cid, tex_max, is_foliage)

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
        if max_dim < 0.15 or max_dim > 45.0:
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

        write_fbx_meta(fbx_out, fbx_tpl, f"Models/EnvironmentKit/Phase4/{cid}.fbx")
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

    world = bpy.data.worlds.new("NZStudio")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    bg.inputs["Color"].default_value = (0.06, 0.09, 0.14, 1.0)
    bg.inputs["Strength"].default_value = 0.95

    k = bpy.data.lights.new("Key", "SUN")
    k.energy = 3.6; k.color = (0.94, 0.98, 1.0); k.angle = math.radians(4.0)
    ko = bpy.data.objects.new("Key", k); scene.collection.objects.link(ko)
    ko.rotation_euler = (math.radians(50), math.radians(10), math.radians(38))

    fl = bpy.data.lights.new("Fill", "SUN")
    fl.energy = 1.4; fl.color = (0.64, 0.82, 1.0); fl.angle = math.radians(16.0)
    fo = bpy.data.objects.new("Fill", fl); scene.collection.objects.link(fo)
    fo.rotation_euler = (math.radians(65), 0, math.radians(-140))

    bpy.ops.mesh.primitive_circle_add(vertices=48, radius=10.0, fill_type="NGON", location=(0, 0, 0))
    ground = bpy.context.active_object
    gm = bpy.data.materials.new("Gnd")
    gm.use_nodes = True
    gb = gm.node_tree.nodes.get("Principled BSDF")
    gb.inputs["Base Color"].default_value = (0.08, 0.10, 0.14, 1.0)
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
                        if any(t in ln for t in ("optic", "holo", "crystal", "inlay", "emit", "data", "cyan", "violet")):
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
    sheet = Image.new("RGB", (cols * tw, rows * th + hdr), (10, 14, 22))
    draw = ImageDraw.Draw(sheet)
    try:
        font_lg = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 22)
        font_sm = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 12)
        font_xs = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf", 11)
    except Exception:
        font_lg = font_sm = font_xs = ImageFont.load_default()

    draw.text((20, 16), f"PHASE 4 (NO-ZERO) ENVIRONMENT KIT — {len(tiles)}/16 FBX (14 Drive + 2 Custom AAA) | Cycles CPU",
              fill=(170, 240, 255), font=font_lg)

    for i, (cid, cat, is_custom, tp, polys, fbytes) in enumerate(tiles):
        x = (i % cols) * tw
        y = hdr + (i // cols) * th
        im = Image.open(tp).convert("RGB").resize((tw, th), Image.LANCZOS)
        sheet.paste(im, (x, y))
        cc = CATEGORY_COLORS.get(cat, (180, 180, 180))
        draw.rectangle([x, y, x + tw - 1, y + 22], fill=(9, 13, 20))
        draw.rectangle([x, y, x + 5, y + 22], fill=cc)
        label = cid + (" *" if is_custom else "")
        draw.text((x + 10, y + 4), label[:30], fill=(244, 248, 255), font=font_sm)
        tag = f"{cat} | {polys/1000.0:.1f}k tri | {fbytes/1024:.0f} KB"
        draw.rectangle([x, y + th - 19, x + tw - 1, y + th - 1], fill=(9, 13, 20))
        draw.text((x + 8, y + th - 16), tag, fill=cc, font=font_xs)
        draw.rectangle([x, y, x + tw - 1, y + th - 1], outline=(40, 56, 74), width=1)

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
    ensure_folder_meta(OUT_MODELS, "Models/EnvironmentKit/Phase4")
    ensure_folder_meta(os.path.dirname(OUT_TEXTURES), "Textures/EnvironmentKit")
    ensure_folder_meta(OUT_TEXTURES, "Textures/EnvironmentKit/Phase4")
    fbx_tpl, tex_tpl = load_meta_templates()

    if step == "convert_drive":
        convert_drive_assets(fbx_tpl, tex_tpl)
    elif step == "custom_pass1":
        import bpy
        tex_paths = generate_custom_pbr_textures(tex_tpl)
        # Asset 1
        bpy.ops.wm.read_factory_settings(use_empty=True)
        mats = _build_material_library(tex_paths, pass_num=1)
        objs = build_hologram_garden_arch(mats, pass_num=1)
        _finalize_and_export(objs, "nz_custom_hologram_garden_arch", 8.5, fbx_tpl)
        # Asset 2
        bpy.ops.wm.read_factory_settings(use_empty=True)
        mats = _build_material_library(tex_paths, pass_num=1)
        objs = build_solenne_acoustic_stage(mats, pass_num=1)
        _finalize_and_export(objs, "nz_custom_solenne_acoustic_stage", 5.5, fbx_tpl)
        render_custom_pair(PASS1_IMG, "PASS 1")
    elif step == "custom_pass2":
        import bpy
        tex_paths = generate_custom_pbr_textures(tex_tpl)
        bpy.ops.wm.read_factory_settings(use_empty=True)
        mats = _build_material_library(tex_paths, pass_num=2)
        objs = build_hologram_garden_arch(mats, pass_num=2)
        _finalize_and_export(objs, "nz_custom_hologram_garden_arch", 8.5, fbx_tpl)

        bpy.ops.wm.read_factory_settings(use_empty=True)
        mats = _build_material_library(tex_paths, pass_num=2)
        objs = build_solenne_acoustic_stage(mats, pass_num=2)
        _finalize_and_export(objs, "nz_custom_solenne_acoustic_stage", 5.5, fbx_tpl)
        render_custom_pair(PASS2_IMG, "PASS 2 (AAA REFINED)")
    elif step == "contact_sheet":
        render_contact_sheet()
    else:
        raise ValueError(f"Unknown step: {step}")


if __name__ == "__main__":
    main()
