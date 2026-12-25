#!/usr/bin/env python3
"""
Blender 4.0.2 pipeline for Phase 3 (Ferrum-IX) environment kit:
  1. Converts 16 curated Drive assets (6 Master v5 FBXs + 6 Phase 1 fx_* FBXs +
     4 industrial GLBs including decoded Draco GLBs) into Unity-ready FBX meshes
     under Game/Assets/Resources/Models/EnvironmentKit/Phase3/ with extracted
     external PBR textures under Textures/EnvironmentKit/Phase3/.
  2. Sculpts 2 custom hero AAA assets for Ferrum-IX (Pass 1 & Pass 2):
       - fx_custom_magnetic_ash_spire (10.5m)
       - fx_custom_pressure_valve_manifold (7.5m)
     with procedurally synthesized 1K PBR PNG maps (Albedo/Normal/Roughness/Emission).
  3. Writes deterministic MD5 Unity .meta files (materialImportMode: 2,
     materialSearch: 1, materialLocation: 1) and checks global GUID uniqueness.
  4. Renders:
       - phase3_custom_pass1.png / phase3_custom_pass2.png (1600x600, 2-up Cycles AgX)
       - phase3_kit_contact_sheet.png (all 18 Phase 3 FBX assets, zero magenta check)

Always invoke Blender with:
  env -u PYTHONPATH -u PYTHONHOME /usr/bin/blender --background --python \
    BlenderSource/Scripts/build_phase3_ferrumix_kit.py -- --step=<step>

Steps:
  --step=convert [--only=id1,id2] [--force]
  --step=custom  [--pass=1|2] [--only=id1,id2]
  --step=render  [--force]
  --step=verify
"""
import hashlib
import json
import math
import os
import re
import sys

REPO_ROOT = "/home/antigravity/maykecorrea/PlanetExplorer"
ARTIFACT_DIR = "/home/antigravity/.gemini/jetski/brain/v1/default/jetski_remote_agents_3p_devbox/983b108c-e908-451b-a069-fa2ba65ec636"
RAW_DIR = "/tmp/p3_raw"
TILES_DIR = "/tmp/p3_tiles"
REPORT_PATH = "/tmp/p3_conversion_report.json"

OUT_MODELS = os.path.join(REPO_ROOT, "Game/Assets/Resources/Models/EnvironmentKit/Phase3")
OUT_TEXTURES = os.path.join(REPO_ROOT, "Game/Assets/Resources/Textures/EnvironmentKit/Phase3")
ASSETS_ROOT = os.path.join(REPO_ROOT, "Game/Assets")

CUSTOM_PASS1_PATH = os.path.join(ARTIFACT_DIR, "phase3_custom_pass1.png")
CUSTOM_PASS2_PATH = os.path.join(ARTIFACT_DIR, "phase3_custom_pass2.png")
CONTACT_SHEET_PATH = os.path.join(ARTIFACT_DIR, "phase3_kit_contact_sheet.png")

MAX_FBX_BYTES = int(2.40 * 1024 * 1024)       # strictly < 2.5 MB
MAX_CUSTOM_FBX_BYTES = int(1.95 * 1024 * 1024)  # strictly < 2.0 MB
MAX_PNG_TEX_BYTES = int(1.8 * 1024 * 1024)

# (id, raw_subdir, drive_source_name, category, target_tris, tex_max, is_foliage, nominal_h_m)
DRIVE_ASSETS = [
    ("fx_boss_kargos_smelter_throne", "fx_boss_kargos_smelter_throne", "fx_boss_kargos_smelter_throne", "BossArena", 22000, 1024, False, 7.5),
    ("fx_boss_slag_lift_platform",    "fx_boss_slag_lift_platform",    "fx_boss_slag_lift_platform",    "BossArena", 22000, 1024, False, 4.5),
    ("sec_forge_ether_anvil_hero",    "sec_forge_ether_anvil_hero",    "sec_forge_ether_anvil_hero",    "Landmark", 22000, 1024, False, 4.8),
    ("sec_forge_plasma_crucible",     "sec_forge_plasma_crucible",     "sec_forge_plasma_crucible",     "WreckIndustrial", 22000, 1024, False, 5.2),
    ("sec_forge_conduit_arch_4m",     "sec_forge_conduit_arch_4m",     "sec_forge_conduit_arch_4m",     "Architecture", 18000, 1024, False, 4.5),
    ("sec_forge_grated_deck_4m",      "sec_forge_grated_deck_4m",      "sec_forge_grated_deck_4m",      "Architecture", 14000, 1024, False, 0.5),
    ("fx_cave_mine_tunnel",           "fx_cave_mine_tunnel",           "fx_cave_mine_tunnel",           "RockCliff", 20000, 1024, False, 6.2),
    ("fx_crystal_sulfur_amber",       "fx_crystal_sulfur_amber",       "fx_crystal_sulfur_amber",       "Crystal", 16000, 1024, False, 3.0),
    ("fx_ground_debris_scrap",        "fx_ground_debris_scrap",        "fx_ground_debris_scrap",        "PropClutter", 16000, 1024, False, 1.4),
    ("fx_pipe_slag_waterfall",        "fx_pipe_slag_waterfall",        "fx_pipe_slag_waterfall",        "WaterBridge", 20000, 1024, False, 7.8),
    ("fx_plant_ash_fern",             "fx_plant_ash_fern",             "fx_plant_ash_fern",             "Flora", 14000, 1024, True, 1.8),
    ("fx_rock_slag_cluster",          "fx_rock_slag_cluster",          "fx_rock_slag_cluster",          "RockCliff", 16000, 1024, False, 2.8),
    ("fx_industrial_silo",            "fx_industrial_silo",            "Ferrum_Industrial_Silo",        "WreckIndustrial", 24000, 1024, False, 12.0),
    ("fx_industrial_tanks_kit",       "rusted_water_tank",             "Rusted_Industrial_Water_Tank",  "WreckIndustrial", 22000, 1024, False, 6.8),
    ("fx_spherical_refinery_tank",    "fx_spherical_refinery_tank",    "Ferrum_Spherical_Refinery_Tank", "WreckIndustrial", 24000, 1024, False, 10.5),
    ("fx_factory_pipe_kit",           "fx_factory_pipe_kit",           "Factory_Pipe_Kit",              "WreckIndustrial", 22000, 1024, False, 4.2),
]

CUSTOM_ASSETS = [
    ("fx_custom_magnetic_ash_spire",      "CustomHero", 10.5),
    ("fx_custom_pressure_valve_manifold", "CustomHero", 7.5),
]

ALL_IDS = [(a[0], a[3], a[7], False) for a in DRIVE_ASSETS] + [(c[0], c[1], c[2], True) for c in CUSTOM_ASSETS]

CATEGORY_COLORS = {
    "BossArena":       (244, 108, 62),
    "Landmark":        (255, 190, 74),
    "Architecture":    (170, 184, 198),
    "RockCliff":       (140, 124, 114),
    "WaterBridge":     (255, 140, 48),
    "Crystal":         (248, 206, 68),
    "Flora":           (184, 152, 92),
    "PropClutter":     (176, 134, 102),
    "WreckIndustrial": (212, 138, 86),
    "CustomHero":      (255, 168, 52),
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
    return s[:20] if s else "mat"


def find_raw_model_path(subdir: str):
    d = os.path.join(RAW_DIR, subdir)
    if not os.path.isdir(d):
        return None
    decoded = []
    other = []
    for fn in os.listdir(d):
        low = fn.lower()
        if low.endswith(".part"):
            continue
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


def verify_all():
    seen = {}
    dups = []
    p3_metas = 0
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
            if "EnvironmentKit/Phase3" in rel or "FerrumIXPhase3DriveAssetCatalog" in rel:
                p3_metas += 1
            if g in seen:
                dups.append((g, seen[g], rel))
            else:
                seen[g] = rel

    print(f"META CHECK: {len(seen)} unique GUIDs across Game/Assets ({p3_metas} Phase3 metas). Collisions: {len(dups)}")
    if dups:
        for d in dups[:20]:
            print("  COLLISION:", d)
        raise RuntimeError(f"GUID collisions: {len(dups)}")

    missing, oversize, no_meta = [], [], []
    total_b = 0
    max_item = (0, "")
    for aid, cat, nom_h, is_cust in ALL_IDS:
        p = os.path.join(OUT_MODELS, f"{aid}.fbx")
        if not os.path.exists(p):
            missing.append(aid)
            continue
        sz = os.path.getsize(p)
        total_b += sz
        if sz > max_item[0]:
            max_item = (sz, aid)
        cap = int(2.0 * 1024 * 1024) if is_cust else int(2.5 * 1024 * 1024)
        if sz >= cap:
            oversize.append((aid, sz, cap))
        if not os.path.exists(p + ".meta"):
            no_meta.append(aid)
        else:
            mt = open(p + ".meta", "r", encoding="utf-8-sig").read()
            for req in ("materialImportMode: 2", "materialSearch: 1", "materialLocation: 1"):
                if req not in mt:
                    print(f"  META WARN {aid}: missing {req}")

    tex_files = [f for f in os.listdir(OUT_TEXTURES) if f.lower().endswith((".png", ".jpg", ".jpeg"))] if os.path.isdir(OUT_TEXTURES) else []
    tex_bytes = sum(os.path.getsize(os.path.join(OUT_TEXTURES, f)) for f in tex_files)
    tex_no_meta = [f for f in tex_files if not os.path.exists(os.path.join(OUT_TEXTURES, f + ".meta"))]

    print(f"FBX CHECK: {len(ALL_IDS)-len(missing)}/{len(ALL_IDS)} present | total {total_b/1e6:.2f} MB | max {max_item[1]}={max_item[0]/1e6:.2f} MB")
    print(f"TEX CHECK: {len(tex_files)} textures | total {tex_bytes/1e6:.2f} MB | missing .meta: {len(tex_no_meta)}")
    if missing or oversize or no_meta or tex_no_meta:
        print("  MISSING:", missing)
        print("  OVERSIZE:", oversize)
        print("  FBX NO META:", no_meta)
        print("  TEX NO META:", tex_no_meta[:20])
        raise RuntimeError("Phase 3 verification failed!")


# ---------------------------------------------------------------------------
# Procedural 1K PBR Texture Synthesis (numpy + PIL) for Custom Sculpted Assets
# ---------------------------------------------------------------------------
def _tileable_fbm(n: int, base_freq: int, octaves: int, seed: int):
    import numpy as np
    rng = np.random.default_rng(seed)
    acc = np.zeros((n, n), dtype=np.float32)
    amp = 0.5
    norm = 0.0
    for o in range(octaves):
        f = base_freq * (2 ** o)
        grid = rng.random((f, f), dtype=np.float32)
        ys = (np.arange(n, dtype=np.float32) / n) * f
        xs = (np.arange(n, dtype=np.float32) / n) * f
        y0 = np.floor(ys).astype(np.int32) % f
        x0 = np.floor(xs).astype(np.int32) % f
        y1 = (y0 + 1) % f
        x1 = (x0 + 1) % f
        ty = (ys - np.floor(ys))
        tx = (xs - np.floor(xs))
        # smoothstep
        sy = ty * ty * (3.0 - 2.0 * ty)
        sx = tx * tx * (3.0 - 2.0 * tx)
        v00 = grid[y0[:, None], x0[None, :]]
        v10 = grid[y0[:, None], x1[None, :]]
        v01 = grid[y1[:, None], x0[None, :]]
        v11 = grid[y1[:, None], x1[None, :]]
        top = v00 * (1.0 - sx[None, :]) + v10 * sx[None, :]
        bot = v01 * (1.0 - sx[None, :]) + v11 * sx[None, :]
        val = top * (1.0 - sy[:, None]) + bot * sy[:, None]
        acc += val * amp
        norm += amp
        amp *= 0.5
    return np.clip(acc / max(norm, 1e-6), 0.0, 1.0)


def _height_to_normal_png(height_arr, strength: float, out_path: str):
    import numpy as np
    from PIL import Image
    dx = (np.roll(height_arr, -1, axis=1) - np.roll(height_arr, 1, axis=1)) * strength
    dy = (np.roll(height_arr, -1, axis=0) - np.roll(height_arr, 1, axis=0)) * strength
    nx = -dx
    ny = dy
    nz = np.ones_like(height_arr)
    inv = 1.0 / np.sqrt(nx * nx + ny * ny + nz * nz + 1e-8)
    rgb = np.stack([(nx * inv * 0.5 + 0.5), (ny * inv * 0.5 + 0.5), (nz * inv * 0.5 + 0.5)], axis=-1)
    Image.fromarray(np.clip(rgb * 255.0, 0, 255).astype(np.uint8), "RGB").save(out_path, "PNG", optimize=True)


def _save_rgb(arr, out_path: str):
    import numpy as np
    from PIL import Image
    Image.fromarray(np.clip(arr * 255.0, 0, 255).astype(np.uint8), "RGB").save(out_path, "PNG", optimize=True)


def _save_gray(arr, out_path: str):
    import numpy as np
    from PIL import Image
    Image.fromarray(np.clip(arr * 255.0, 0, 255).astype(np.uint8), "L").save(out_path, "PNG", optimize=True)


def generate_custom_pbr_textures(tex_tpl, pass_num: int):
    import numpy as np
    from PIL import Image, ImageDraw, ImageFont

    N = 1024
    yy, xx = np.mgrid[0:N, 0:N].astype(np.float32) / float(N)
    created = {}

    def reg(path, kind):
        rel_seed = os.path.relpath(path, os.path.join(REPO_ROOT, "Game/Assets/Resources")).replace("\\", "/")
        write_texture_meta(path, tex_tpl, rel_seed, kind, N)
        return path

    # 1. Volcanic Basalt with molten-amber fissure veins
    f1 = _tileable_fbm(N, 6, 6, 101)
    f2 = _tileable_fbm(N, 14, 5, 202)
    f3 = _tileable_fbm(N, 32, 3, 303)
    striations = np.sin((xx * 6.0 + f1 * 1.45) * math.tau) * 0.5 + 0.5
    crack_field = np.abs(f1 * 0.62 + f2 * 0.38 - 0.50)
    vein_mask = np.clip((0.036 - crack_field) / 0.036, 0.0, 1.0) ** 1.45
    ash_mask = np.clip((f2 - 0.55) * 2.4, 0.0, 1.0) * (0.4 + 0.6 * f3)
    rust_mask = np.clip((f1 - 0.62) * 2.6, 0.0, 1.0) * (1.0 - vein_mask)
    if pass_num >= 2:
        # Dramatic dark volcanic basalt: sparse, deep domain-warped fissures + rich soot/ash contrast
        warp = _tileable_fbm(N, 4, 4, 404)
        cracks_main = np.abs(_tileable_fbm(N, 3, 5, 415) + 0.18 * (warp - 0.5) - 0.50)
        cracks_sub = np.abs(_tileable_fbm(N, 6, 4, 426) - 0.50)
        vein_a = np.clip((0.022 - cracks_main) / 0.022, 0.0, 1.0) ** 1.75
        vein_b = np.clip((0.011 - cracks_sub) / 0.011, 0.0, 1.0) ** 2.2 * 0.45
        vein_mask = np.clip(vein_a + vein_b, 0.0, 1.0)
        crack_field = cracks_main
        ash_mask = np.clip((f2 - 0.58) * 2.2, 0.0, 1.0) * (0.35 + 0.65 * f3)
        rust_mask = np.clip((f1 - 0.64) * 2.4, 0.0, 1.0) * (1.0 - vein_mask)

    base_r = 0.085 + 0.065 * f2 + 0.035 * striations + 0.12 * ash_mask + 0.20 * rust_mask
    base_g = 0.080 + 0.055 * f2 + 0.030 * striations + 0.10 * ash_mask + 0.075 * rust_mask
    base_b = 0.090 + 0.055 * f2 + 0.030 * striations + 0.085 * ash_mask + 0.035 * rust_mask
    albedo_basalt = np.stack([base_r, base_g, base_b], axis=-1)
    # Dark charred edge around fissures + deep molten orange-amber seam inside
    char_halo = np.clip((0.065 - crack_field) / 0.065, 0.0, 1.0) * (1.0 - vein_mask)
    albedo_basalt *= (1.0 - 0.62 * char_halo[..., None])
    ember_col = np.array([0.96, 0.28, 0.02], dtype=np.float32)
    hot_col = np.array([1.0, 0.68, 0.16], dtype=np.float32)
    vein_col = ember_col * (1.0 - vein_mask[..., None]) + hot_col * (vein_mask[..., None] ** 0.85)
    albedo_basalt = albedo_basalt * (1.0 - vein_mask[..., None] * 0.88) + vein_col * (vein_mask[..., None] * 0.88)

    h_basalt = (f1 * 0.45 + f2 * 0.35 + f3 * 0.12 + striations * 0.08) - vein_mask * 0.56
    r_basalt = np.clip(0.86 - 0.20 * striations - 0.42 * vein_mask + 0.10 * ash_mask, 0.26, 0.96)
    e_basalt = vein_col * (vein_mask[..., None] ** 1.25) * (1.0 if pass_num == 1 else 1.15)

    p_b_a = os.path.join(OUT_TEXTURES, "fx_custom_basalt_albedo.png")
    p_b_n = os.path.join(OUT_TEXTURES, "fx_custom_basalt_normal.png")
    p_b_r = os.path.join(OUT_TEXTURES, "fx_custom_basalt_roughness.png")
    p_b_e = os.path.join(OUT_TEXTURES, "fx_custom_basalt_emissive.png")
    _save_rgb(albedo_basalt, p_b_a)
    _height_to_normal_png(h_basalt, 14.0, p_b_n)
    _save_gray(r_basalt, p_b_r)
    _save_rgb(np.clip(e_basalt, 0, 1), p_b_e)
    created["basalt"] = (reg(p_b_a, "albedo"), reg(p_b_n, "normal"), reg(p_b_r, "roughness"), reg(p_b_e, "emissive"))

    # 2. Riveted Gunmetal / Forged Iron Plate
    nf1 = _tileable_fbm(N, 8, 5, 505)
    nf2 = _tileable_fbm(N, 24, 4, 606)
    streak = _tileable_fbm(N, 4, 4, 707)
    # Brushed streaks vertically + panel seams 4x4 grid
    px = (xx * 4.0) % 1.0
    py = (yy * 4.0) % 1.0
    seam_x = np.clip((0.020 - np.minimum(px, 1.0 - px)) / 0.020, 0.0, 1.0)
    seam_y = np.clip((0.020 - np.minimum(py, 1.0 - py)) / 0.020, 0.0, 1.0)
    seam = np.maximum(seam_x, seam_y)
    edge_wear = np.clip((0.055 - np.minimum(np.minimum(px, 1.0 - px), np.minimum(py, 1.0 - py))) / 0.055, 0.0, 1.0) * (1.0 - seam)
    # Rivet bumps along plate borders
    rivets = np.zeros((N, N), dtype=np.float32)
    for rx in (0.065, 0.935):
        for k in range(6):
            ry = 0.12 + k * (0.76 / 5.0)
            d = np.sqrt((px - rx) ** 2 + (py - ry) ** 2)
            rivets = np.maximum(rivets, np.clip((0.022 - d) / 0.012, 0.0, 1.0))
    for ry in (0.065, 0.935):
        for k in range(1, 5):
            rx = 0.12 + k * (0.76 / 5.0)
            d = np.sqrt((px - rx) ** 2 + (py - ry) ** 2)
            rivets = np.maximum(rivets, np.clip((0.022 - d) / 0.012, 0.0, 1.0))

    drip = np.clip(np.sin((xx * 18.0 + nf1 * 1.1) * math.tau) * 0.5 + 0.5, 0.0, 1.0)
    rust_gm = np.clip((nf1 * 0.65 + streak * 0.35 - 0.56) * 2.6, 0.0, 1.0) * (0.35 + 0.65 * drip)
    if pass_num >= 2:
        # Boost edge bevel glint and industrial grime contrast around seams
        rust_gm = np.maximum(rust_gm, seam * 0.55)
    gm_r = 0.16 + 0.09 * nf2 + 0.14 * edge_wear + 0.28 * rust_gm - 0.07 * seam
    gm_g = 0.18 + 0.09 * nf2 + 0.14 * edge_wear + 0.09 * rust_gm - 0.08 * seam
    gm_b = 0.20 + 0.10 * nf2 + 0.15 * edge_wear - 0.02 * rust_gm - 0.08 * seam
    gm_albedo = np.stack([gm_r, gm_g, gm_b], axis=-1)
    h_gm = nf2 * 0.14 + rivets * 0.45 - seam * 0.50 + edge_wear * 0.06
    r_gm = np.clip(0.38 + 0.18 * nf1 + 0.42 * rust_gm - 0.18 * edge_wear + 0.16 * seam, 0.20, 0.92)

    p_g_a = os.path.join(OUT_TEXTURES, "fx_custom_gunmetal_albedo.png")
    p_g_n = os.path.join(OUT_TEXTURES, "fx_custom_gunmetal_normal.png")
    p_g_r = os.path.join(OUT_TEXTURES, "fx_custom_gunmetal_roughness.png")
    _save_rgb(gm_albedo, p_g_a)
    _height_to_normal_png(h_gm, 11.0, p_g_n)
    _save_gray(r_gm, p_g_r)
    created["gunmetal"] = (reg(p_g_a, "albedo"), reg(p_g_n, "normal"), reg(p_g_r, "roughness"))

    # 3. Burnished Bronze / Copper Induction Coils
    bf = _tileable_fbm(N, 12, 4, 808)
    wire = np.sin(xx * 64.0 * math.tau) * 0.5 + 0.5
    wire_groove = np.clip((0.18 - wire) / 0.18, 0.0, 1.0)
    patina = np.clip((bf - 0.58) * 2.5, 0.0, 1.0) * (0.4 + 0.6 * wire_groove)
    br_r = 0.72 + 0.16 * wire - 0.34 * patina - 0.22 * wire_groove
    br_g = 0.44 + 0.12 * wire - 0.10 * patina - 0.16 * wire_groove
    br_b = 0.20 + 0.06 * wire + 0.12 * patina - 0.08 * wire_groove
    br_albedo = np.stack([br_r, br_g, br_b], axis=-1)
    h_br = wire * 0.55 + bf * 0.12
    r_br = np.clip(0.24 + 0.16 * (1.0 - wire) + 0.42 * patina, 0.16, 0.85)

    p_c_a = os.path.join(OUT_TEXTURES, "fx_custom_bronze_albedo.png")
    p_c_n = os.path.join(OUT_TEXTURES, "fx_custom_bronze_normal.png")
    p_c_r = os.path.join(OUT_TEXTURES, "fx_custom_bronze_roughness.png")
    _save_rgb(br_albedo, p_c_a)
    _height_to_normal_png(h_br, 10.0, p_c_n)
    _save_gray(r_br, p_c_r)
    created["bronze"] = (reg(p_c_a, "albedo"), reg(p_c_n, "normal"), reg(p_c_r, "roughness"))

    # 4. Weathered Steel Boiler Plate (lighter blue-slate patina + warm rust drips for manifold contrast!)
    sf1 = _tileable_fbm(N, 6, 5, 909)
    sf2 = _tileable_fbm(N, 18, 4, 1010)
    sp_x = (xx * 3.0) % 1.0
    sp_y = (yy * 3.0) % 1.0
    s_seam = np.maximum(
        np.clip((0.018 - np.minimum(sp_x, 1.0 - sp_x)) / 0.018, 0.0, 1.0),
        np.clip((0.018 - np.minimum(sp_y, 1.0 - sp_y)) / 0.018, 0.0, 1.0),
    )
    s_riv = np.zeros((N, N), dtype=np.float32)
    for ry in (0.06, 0.94):
        for k in range(8):
            rx = 0.08 + k * (0.84 / 7.0)
            s_riv = np.maximum(s_riv, np.clip((0.022 - np.sqrt((sp_x - rx) ** 2 + (sp_y - ry) ** 2)) / 0.011, 0.0, 1.0))
    rust_st = np.clip((sf1 * 0.7 + sf2 * 0.3 - 0.50) * 2.2, 0.0, 1.0)
    # Subtle vertical rust run under rivets
    drip_st = np.clip((1.0 - (yy * 3.0) % 1.0) - 0.55, 0.0, 1.0) * 1.6 * np.clip(sf2 - 0.35, 0.0, 1.0)
    rust_st = np.clip(rust_st + drip_st * 0.55, 0.0, 1.0)
    st_r = 0.25 + 0.11 * sf2 + 0.30 * rust_st - 0.10 * s_seam
    st_g = 0.28 + 0.11 * sf2 + 0.08 * rust_st - 0.11 * s_seam
    st_b = 0.31 + 0.10 * sf2 - 0.08 * rust_st - 0.11 * s_seam
    st_albedo = np.stack([st_r, st_g, st_b], axis=-1)
    h_st = sf2 * 0.12 + s_riv * 0.45 - s_seam * 0.42
    r_st = np.clip(0.42 + 0.38 * rust_st + 0.12 * s_seam - 0.08 * sf2, 0.26, 0.93)

    p_s_a = os.path.join(OUT_TEXTURES, "fx_custom_steel_albedo.png")
    p_s_n = os.path.join(OUT_TEXTURES, "fx_custom_steel_normal.png")
    p_s_r = os.path.join(OUT_TEXTURES, "fx_custom_steel_roughness.png")
    _save_rgb(st_albedo, p_s_a)
    _height_to_normal_png(h_st, 10.5, p_s_n)
    _save_gray(r_st, p_s_r)
    created["steel"] = (reg(p_s_a, "albedo"), reg(p_s_n, "normal"), reg(p_s_r, "roughness"))

    # 5. Chipped Signal-Red Valve Enamel
    rf = _tileable_fbm(N, 12, 5, 1111)
    chip = np.clip((rf - 0.67) * 8.0, 0.0, 1.0)
    red_r = 0.72 * (1.0 - chip) + 0.22 * chip - 0.10 * (rf - 0.5)
    red_g = 0.11 * (1.0 - chip) + 0.22 * chip
    red_b = 0.08 * (1.0 - chip) + 0.24 * chip
    _save_rgb(np.stack([red_r, red_g, red_b], axis=-1), os.path.join(OUT_TEXTURES, "fx_custom_red_albedo.png"))
    _save_gray(np.clip(0.28 + 0.35 * chip + 0.12 * rf, 0.20, 0.78), os.path.join(OUT_TEXTURES, "fx_custom_red_roughness.png"))
    created["red"] = (
        reg(os.path.join(OUT_TEXTURES, "fx_custom_red_albedo.png"), "albedo"),
        reg(os.path.join(OUT_TEXTURES, "fx_custom_red_roughness.png"), "roughness"),
    )

    # 6. Amber Pressure Gauge Dial (1K crisp vector-rendered face + emission)
    gd = Image.new("RGB", (512, 512), (255, 178, 72))
    ge = Image.new("RGB", (512, 512), (255, 152, 42))
    dd = ImageDraw.Draw(gd)
    de = ImageDraw.Draw(ge)
    cx, cy = 256, 256
    # Radial warm vignette
    for r in range(250, 0, -2):
        t = r / 250.0
        col_d = (int(255 - 115 * t * t), int(205 - 125 * t * t), int(108 - 88 * t * t))
        col_e = (int(255 - 140 * t * t), int(168 - 122 * t * t), int(58 - 48 * t * t))
        dd.ellipse([cx - r, cy - r, cx + r, cy + r], fill=col_d)
        de.ellipse([cx - r, cy - r, cx + r, cy + r], fill=col_e)
    # Danger red arc (right third)
    dd.arc([44, 44, 468, 468], start=-30, end=38, fill=(215, 28, 18), width=22)
    de.arc([44, 44, 468, 468], start=-30, end=38, fill=(255, 42, 16), width=22)
    # Tick marks
    for k in range(21):
        ang = math.radians(140 + k * (260.0 / 20.0))
        r_in = 174 if k % 5 == 0 else 194
        r_out = 222
        w = 7 if k % 5 == 0 else 3
        p0 = (cx + math.cos(ang) * r_in, cy + math.sin(ang) * r_in)
        p1 = (cx + math.cos(ang) * r_out, cy + math.sin(ang) * r_out)
        dd.line([p0, p1], fill=(24, 16, 10), width=w)
        de.line([p0, p1], fill=(12, 8, 4), width=w)
    # Label
    try:
        f_g = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 34)
    except Exception:
        f_g = ImageFont.load_default()
    dd.text((cx - 46, cy + 78), "BAR IX", fill=(32, 18, 8), font=f_g)
    # Needle in high-pressure amber/red zone
    na = math.radians(368)
    dd.line([(cx - math.cos(na) * 42, cy - math.sin(na) * 42), (cx + math.cos(na) * 186, cy + math.sin(na) * 186)], fill=(178, 22, 14), width=12)
    de.line([(cx - math.cos(na) * 42, cy - math.sin(na) * 42), (cx + math.cos(na) * 186, cy + math.sin(na) * 186)], fill=(20, 4, 2), width=12)
    dd.ellipse([cx - 24, cy - 24, cx + 24, cy + 24], fill=(42, 30, 18))
    de.ellipse([cx - 24, cy - 24, cx + 24, cy + 24], fill=(8, 6, 4))
    p_gd = os.path.join(OUT_TEXTURES, "fx_custom_gauge_albedo.png")
    p_ge = os.path.join(OUT_TEXTURES, "fx_custom_gauge_emissive.png")
    gd.save(p_gd, "PNG", optimize=True)
    ge.save(p_ge, "PNG", optimize=True)
    created["gauge"] = (reg(p_gd, "albedo"), reg(p_ge, "emissive"))

    # 7. Pure Molten Ember glow strip
    ef = _tileable_fbm(512, 8, 4, 1212)
    em_r = np.clip(0.95 + 0.05 * ef, 0, 1)
    em_g = np.clip(0.42 + 0.42 * (ef ** 0.8), 0, 1)
    em_b = np.clip(0.05 + 0.24 * (ef ** 1.8), 0, 1)
    p_em = os.path.join(OUT_TEXTURES, "fx_custom_ember_albedo.png")
    _save_rgb(np.stack([em_r, em_g, em_b], axis=-1), p_em)
    created["ember"] = (reg(p_em, "emissive"),)

    # 8. Hazard caution stripe trim (for Pass 2 industrial storytelling)
    hz = np.zeros((512, 512, 3), dtype=np.float32)
    hy, hx = np.mgrid[0:512, 0:512].astype(np.float32) / 512.0
    stripe = (((hx + hy) * 6.0) % 1.0) < 0.5
    hf = _tileable_fbm(512, 10, 4, 1313)
    grime = np.clip(hf * 0.55 + 0.15, 0, 0.72)
    hz[stripe] = np.array([0.84, 0.56, 0.10], dtype=np.float32)
    hz[~stripe] = np.array([0.11, 0.11, 0.12], dtype=np.float32)
    hz = hz * (1.0 - grime[..., None] * 0.55)
    p_hz = os.path.join(OUT_TEXTURES, "fx_custom_hazard_albedo.png")
    _save_rgb(hz, p_hz)
    created["hazard"] = (reg(p_hz, "albedo"),)

    return created


def _run_blender(argv):
    import bpy
    import bmesh
    from mathutils import Euler, Matrix, Vector
    from PIL import Image, ImageDraw, ImageFont

    step = "convert"
    only_ids = None
    force = "--force" in argv
    pass_num = 1
    for a in argv:
        if a.startswith("--step="):
            step = a.split("=", 1)[1].strip()
        elif a.startswith("--only="):
            only_ids = {x.strip() for x in a.split("=", 1)[1].split(",") if x.strip()}
        elif a.startswith("--pass="):
            pass_num = int(a.split("=", 1)[1].strip())

    if step == "verify":
        verify_all()
        return

    ensure_folder_meta(os.path.dirname(OUT_MODELS), "Models/EnvironmentKit")
    ensure_folder_meta(OUT_MODELS, "Models/EnvironmentKit/Phase3")
    ensure_folder_meta(os.path.dirname(OUT_TEXTURES), "Textures/EnvironmentKit")
    ensure_folder_meta(OUT_TEXTURES, "Textures/EnvironmentKit/Phase3")
    os.makedirs(TILES_DIR, exist_ok=True)
    fbx_tpl, tex_tpl = load_meta_templates()

    # ------------------------------------------------------------------
    # Texture extraction helpers (reusing Phase 2 conventions)
    # ------------------------------------------------------------------
    def pil_from_blender_image(img, tmp_tag):
        tmp = os.path.join(RAW_DIR, f"_tmp_img_{tmp_tag}.png")
        try:
            old_path, old_fmt = img.filepath_raw, img.file_format
            img.filepath_raw = tmp
            img.file_format = "PNG"
            img.save()
            img.filepath_raw, img.file_format = old_path, old_fmt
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
                return Image.fromarray(np.clip(arr * 255.0, 0, 255).astype(np.uint8), "RGBA")
        except Exception:
            pass
        if os.path.exists(tmp):
            try:
                os.remove(tmp)
            except OSError:
                pass
        return None

    def image_has_meaningful_alpha(im):
        if im.mode != "RGBA":
            return False
        mn, _ = im.getchannel("A").getextrema()
        return mn < 245

    def save_tex(pil_im, base_no_ext, max_size, kind, allow_alpha=False):
        im = pil_im.copy()
        if max(im.size) > max_size:
            im.thumbnail((max_size, max_size), Image.LANCZOS)
        if kind == "normal":
            out_p = base_no_ext + ".png"
            im.convert("RGB").save(out_p, "PNG", optimize=True)
            return out_p
        if kind == "metallic":
            r, g, b = im.convert("RGB").split()
            smoothness = g.point(lambda v: 255 - v)
            out_p = base_no_ext + ".png"
            Image.merge("RGBA", (b, b, b, smoothness)).save(out_p, "PNG", optimize=True)
            return out_p
        if kind == "roughness":
            out_p = base_no_ext + ".png"
            im.convert("L").save(out_p, "PNG", optimize=True)
            return out_p
        if allow_alpha and image_has_meaningful_alpha(im):
            out_p = base_no_ext + ".png"
            im.convert("RGBA").save(out_p, "PNG", optimize=True)
            return out_p
        im_rgb = im.convert("RGB")
        png_p = base_no_ext + ".png"
        im_rgb.save(png_p, "PNG", optimize=True)
        if os.path.getsize(png_p) > MAX_PNG_TEX_BYTES:
            jpg_p = base_no_ext + ".jpg"
            im_rgb.save(jpg_p, "JPEG", quality=92, optimize=True)
            os.remove(png_p)
            return jpg_p
        return png_p

    def find_tex_node_behind(sock, visited=None):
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
            res = find_tex_node_behind(inp, visited)
            if res is not None:
                return res
        return None

    def extract_and_relink(cid, tex_max, is_foliage):
        exported = []
        used = set()
        img_cache = {}
        mats = [m for m in bpy.data.materials if m is not None and m.use_nodes and m.node_tree is not None]
        multi = len(mats) > 1

        def exp_one(bimg, kind, suffix, allow_alpha=False):
            key = (bimg.name, kind)
            if key in img_cache:
                return img_cache[key]
            pil_im = pil_from_blender_image(bimg, f"{cid}_{kind}_{suffix}")
            if pil_im is None:
                return None
            base_no_ext = os.path.join(OUT_TEXTURES, f"{cid}{suffix}_{kind}")
            aux_max = min(1024, tex_max)
            out_p = save_tex(pil_im, base_no_ext, aux_max if kind in ("normal", "metallic", "roughness") else tex_max, kind, allow_alpha)
            rel_seed = os.path.relpath(out_p, os.path.join(REPO_ROOT, "Game/Assets/Resources")).replace("\\", "/")
            write_texture_meta(out_p, tex_tpl, rel_seed, kind, aux_max if kind in ("normal", "metallic", "roughness") else tex_max)
            if out_p not in used:
                used.add(out_p)
                exported.append(os.path.basename(out_p))
            img_cache[key] = out_p
            return out_p

        def load_disk(path, cs):
            im = bpy.data.images.load(path, check_existing=True)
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
            suffix = f"_{midx}_{safe_slug(mat.name)}" if multi else ""
            bc_n = find_tex_node_behind(bsdf.inputs.get("Base Color"))
            nm_n = find_tex_node_behind(bsdf.inputs.get("Normal"))
            met_n = find_tex_node_behind(bsdf.inputs.get("Metallic"))
            rg_n = find_tex_node_behind(bsdf.inputs.get("Roughness"))
            al_n = find_tex_node_behind(bsdf.inputs.get("Alpha"))
            em_sock = bsdf.inputs.get("Emission Color") or bsdf.inputs.get("Emission")
            em_n = find_tex_node_behind(em_sock)

            if bc_n is not None:
                p = exp_one(bc_n.image, "albedo", suffix, allow_alpha=(is_foliage or al_n is not None))
                if p:
                    dimg = load_disk(p, "sRGB")
                    bc_n.image = dimg
                    for lk in list(bsdf.inputs["Base Color"].links):
                        nt.links.remove(lk)
                    nt.links.new(bc_n.outputs["Color"], bsdf.inputs["Base Color"])
                    if al_n is not None and al_n != bc_n:
                        al_n.image = dimg
                    if is_foliage and p.lower().endswith(".png"):
                        try:
                            if image_has_meaningful_alpha(Image.open(p)):
                                mat.blend_method = "CLIP"
                                mat.alpha_threshold = 0.45
                                for lk in list(bsdf.inputs["Alpha"].links):
                                    nt.links.remove(lk)
                                nt.links.new(bc_n.outputs["Alpha"], bsdf.inputs["Alpha"])
                        except Exception:
                            pass
            if nm_n is not None:
                p = exp_one(nm_n.image, "normal", suffix)
                if p:
                    nm_n.image = load_disk(p, "Non-Color")
            if met_n is not None and rg_n is not None and met_n.image == rg_n.image:
                p = exp_one(met_n.image, "metallic", suffix)
                if p:
                    for lk in list(bsdf.inputs["Metallic"].links):
                        nt.links.remove(lk)
                    for lk in list(bsdf.inputs["Roughness"].links):
                        nt.links.remove(lk)
                    bsdf.inputs["Metallic"].default_value = 0.25
                    bsdf.inputs["Roughness"].default_value = 0.62
            else:
                if met_n is not None:
                    p = exp_one(met_n.image, "metallic", suffix)
                    if p:
                        met_n.image = load_disk(p, "Non-Color")
                if rg_n is not None:
                    p = exp_one(rg_n.image, "roughness", suffix)
                    if p:
                        rg_n.image = load_disk(p, "Non-Color")
                        for lk in list(bsdf.inputs["Roughness"].links):
                            nt.links.remove(lk)
                        nt.links.new(rg_n.outputs["Color"], bsdf.inputs["Roughness"])
            if em_n is not None and em_sock is not None:
                p = exp_one(em_n.image, "emissive", suffix)
                if p:
                    em_n.image = load_disk(p, "sRGB")
                    for lk in list(em_sock.links):
                        nt.links.remove(lk)
                    nt.links.new(em_n.outputs["Color"], em_sock)
                    es = bsdf.inputs.get("Emission Strength")
                    if es and es.default_value < 1.5:
                        es.default_value = 2.6

            for node in list(nt.nodes):
                if node.type == "TEX_IMAGE" and node.image is not None:
                    fp = bpy.path.abspath(node.image.filepath) if node.image.filepath else ""
                    if node.image.packed_file is None and (not fp or not os.path.exists(fp)):
                        for out in node.outputs:
                            for lk in list(out.links):
                                nt.links.remove(lk)

        return exported

    def export_obj_to_fbx(obj, fbx_out, cid, max_bytes):
        def do_exp():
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

        sz = do_exp()
        attempt = 0
        while sz > max_bytes and attempt < 6:
            attempt += 1
            cur_p = len(obj.data.polygons)
            if cur_p < 1800:
                break
            ratio = max(0.25, min(0.75, (max_bytes * 0.78) / float(sz)))
            print(f"  Size {sz/1e6:.2f} MB > cap; decimate x{ratio:.2f} (attempt {attempt})", flush=True)
            mod = obj.modifiers.new(name=f"CapDec_{attempt}", type="DECIMATE")
            mod.decimate_type = "COLLAPSE"
            mod.ratio = ratio
            mod.use_collapse_triangulate = True
            bpy.ops.object.modifier_apply(modifier=mod.name)
            bm = bmesh.new()
            bm.from_mesh(obj.data)
            loose = [v for v in bm.verts if not v.link_faces]
            if loose:
                bmesh.ops.delete(bm, geom=loose, context="VERTS")
            bm.to_mesh(obj.data)
            bm.free()
            obj.data.update()
            sz = do_exp()
        write_fbx_meta(fbx_out, fbx_tpl, f"Models/EnvironmentKit/Phase3/{cid}.fbx")
        return sz

    def convert_one(spec):
        cid, subdir, dname, cat, target_tris, tex_max, is_foliage, nom_h = spec
        raw_path = find_raw_model_path(subdir)
        if not raw_path:
            return {"id": cid, "status": "missing_raw", "category": cat}
        fbx_out = os.path.join(OUT_MODELS, f"{cid}.fbx")
        ext = os.path.splitext(raw_path)[1].lower()
        print(f"\n=== [{cat}] {cid} <- {os.path.basename(raw_path)} ===", flush=True)

        bpy.ops.wm.read_factory_settings(use_empty=True)
        if ext in (".glb", ".gltf"):
            bpy.ops.import_scene.gltf(filepath=raw_path)
        elif ext == ".fbx":
            bpy.ops.import_scene.fbx(filepath=raw_path)
        else:
            return {"id": cid, "status": "unsupported_ext"}

        meshes = [o for o in bpy.context.scene.objects if o.type == "MESH" and len(o.data.vertices) > 0]
        if not meshes:
            return {"id": cid, "status": "no_meshes"}

        exported_tex = extract_and_relink(cid, tex_max, is_foliage)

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
        if max_dim < 0.45 or max_dim > 45.0:
            ref = dz if dz > max_dim * 0.25 else max_dim
            scale = max(0.3, nom_h) / max(ref, 1e-4)

        obj.data.transform(Matrix.Scale(scale, 4) @ Matrix.Translation(Vector((-cx, -cy, -min_z))))
        obj.data.update()

        orig_p = len(obj.data.polygons)
        if orig_p > target_tris * 1.15:
            ratio = max(0.05, min(0.95, float(target_tris) / float(orig_p)))
            mod = obj.modifiers.new(name="GameDecimate", type="DECIMATE")
            mod.decimate_type = "COLLAPSE"
            mod.ratio = ratio
            mod.use_collapse_triangulate = True
            bpy.ops.object.modifier_apply(modifier=mod.name)
            bm = bmesh.new()
            bm.from_mesh(obj.data)
            loose = [v for v in bm.verts if not v.link_faces]
            if loose:
                bmesh.ops.delete(bm, geom=loose, context="VERTS")
            bm.to_mesh(obj.data)
            bm.free()
            obj.data.update()

        fbx_bytes = export_obj_to_fbx(obj, fbx_out, cid, MAX_FBX_BYTES)
        final_p = len(obj.data.polygons)
        dims = (round(dx * scale, 2), round(dy * scale, 2), round(dz * scale, 2))
        print(f"  OK {cid}.fbx ({fbx_bytes/1e6:.2f} MB) | polys {orig_p:,}->{final_p:,} | dims={dims}m | tex={len(exported_tex)}", flush=True)
        return {
            "id": cid, "drive_name": dname, "category": cat, "status": "ok",
            "fbx_bytes": fbx_bytes, "orig_polys": orig_p, "final_polys": final_p,
            "dims_m": dims, "exported_textures": exported_tex,
        }

    # ------------------------------------------------------------------
    # Material builder for custom sculpted assets
    # ------------------------------------------------------------------
    def make_pbr_mat(name, albedo_p, normal_p=None, rough_p=None, emissive_p=None,
                     metallic=0.0, rough_val=0.5, emit_strength=0.0, normal_strength=1.0):
        mat = bpy.data.materials.new(name=name)
        mat.use_nodes = True
        nt = mat.node_tree
        nt.nodes.clear()
        out = nt.nodes.new("ShaderNodeOutputMaterial")
        out.location = (500, 0)
        bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
        bsdf.location = (180, 0)
        nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])

        tex_a = nt.nodes.new("ShaderNodeTexImage")
        tex_a.location = (-280, 260)
        im_a = bpy.data.images.load(albedo_p, check_existing=True)
        im_a.colorspace_settings.name = "sRGB"
        tex_a.image = im_a
        nt.links.new(tex_a.outputs["Color"], bsdf.inputs["Base Color"])

        bsdf.inputs["Metallic"].default_value = metallic
        bsdf.inputs["Roughness"].default_value = rough_val

        if rough_p:
            tex_r = nt.nodes.new("ShaderNodeTexImage")
            tex_r.location = (-280, -20)
            im_r = bpy.data.images.load(rough_p, check_existing=True)
            im_r.colorspace_settings.name = "Non-Color"
            tex_r.image = im_r
            nt.links.new(tex_r.outputs["Color"], bsdf.inputs["Roughness"])

        if normal_p:
            tex_n = nt.nodes.new("ShaderNodeTexImage")
            tex_n.location = (-440, -300)
            im_n = bpy.data.images.load(normal_p, check_existing=True)
            im_n.colorspace_settings.name = "Non-Color"
            tex_n.image = im_n
            nmap = nt.nodes.new("ShaderNodeNormalMap")
            nmap.location = (-120, -300)
            nmap.inputs["Strength"].default_value = normal_strength
            nt.links.new(tex_n.outputs["Color"], nmap.inputs["Color"])
            nt.links.new(nmap.outputs["Normal"], bsdf.inputs["Normal"])

        if emissive_p and emit_strength > 0.0:
            tex_e = nt.nodes.new("ShaderNodeTexImage")
            tex_e.location = (-280, -560)
            im_e = bpy.data.images.load(emissive_p, check_existing=True)
            im_e.colorspace_settings.name = "sRGB"
            tex_e.image = im_e
            em_sock = bsdf.inputs.get("Emission Color") or bsdf.inputs.get("Emission")
            if em_sock:
                nt.links.new(tex_e.outputs["Color"], em_sock)
            es = bsdf.inputs.get("Emission Strength")
            if es:
                es.default_value = emit_strength

        return mat

    def box_uv_project(obj, scale=0.45):
        me = obj.data
        if not me.uv_layers:
            me.uv_layers.new(name="UVMap")
        uv_layer = me.uv_layers.active.data
        for poly in me.polygons:
            n = poly.normal
            ax, ay, az = abs(n.x), abs(n.y), abs(n.z)
            for li in poly.loop_indices:
                v = me.vertices[me.loops[li].vertex_index].co
                if az >= ax and az >= ay:
                    uv_layer[li].uv = (v.x * scale, v.y * scale)
                elif ax >= ay:
                    uv_layer[li].uv = (v.y * scale, v.z * scale)
                else:
                    uv_layer[li].uv = (v.x * scale, v.z * scale)

    def add_mat(obj, mat):
        obj.data.materials.clear()
        obj.data.materials.append(mat)

    def link_bm_obj(name, bm, mat, smooth=True, uv_scale=0.45):
        me = bpy.data.meshes.new(name)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        bm.to_mesh(me)
        bm.free()
        for p in me.polygons:
            p.use_smooth = smooth
        ob = bpy.data.objects.new(name, me)
        bpy.context.scene.collection.objects.link(ob)
        add_mat(ob, mat)
        box_uv_project(ob, uv_scale)
        return ob

    def add_bevel_box(bm, size_xyz, matrix=Matrix.Identity(4), bevel=0.025, segs=1):
        ret = bmesh.ops.create_cube(bm, size=1.0)
        verts = ret["verts"]
        scale_m = Matrix.Diagonal((size_xyz[0], size_xyz[1], size_xyz[2], 1.0))
        bmesh.ops.transform(bm, matrix=matrix @ scale_m, verts=verts)
        if bevel > 0:
            edges = list({e for v in verts for e in v.link_edges})
            bmesh.ops.bevel(bm, geom=edges, offset=bevel, segments=segs, affect="EDGES", clamp_overlap=True)
        return verts

    def add_cyl(bm, r1, r2, depth, segs=16, matrix=Matrix.Identity(4), bevel=0.0):
        ret = bmesh.ops.create_cone(
            bm, cap_ends=True, cap_tris=False, segments=segs,
            radius1=r1, radius2=r2, depth=depth, matrix=matrix
        )
        if bevel > 0:
            verts = ret["verts"]
            edges = [e for v in verts for e in v.link_edges if len(e.link_faces) == 2]
            edges = list({e for e in edges if abs(e.verts[0].co.z - e.verts[1].co.z) < 1e-4 or e.calc_face_angle(0.0) > 0.7})
            if edges:
                bmesh.ops.bevel(bm, geom=edges, offset=bevel, segments=1, affect="EDGES", clamp_overlap=True)
        return ret["verts"]

    def add_bolt_ring(bm, radius, z, count, bolt_r=0.035, bolt_h=0.045, normal_axis="Z", matrix=Matrix.Identity(4)):
        for i in range(count):
            a = (i / float(count)) * math.tau
            p = Vector((math.cos(a) * radius, math.sin(a) * radius, z))
            m = matrix @ Matrix.Translation(p)
            add_cyl(bm, bolt_r, bolt_r, bolt_h, segs=6, matrix=m)

    def add_torus_ring(bm, major_r, minor_r, maj_segs=36, min_segs=10, matrix=Matrix.Identity(4), stretch_z=1.0):
        ring_verts = []
        for i in range(maj_segs):
            th = (i / float(maj_segs)) * math.tau
            ct, st = math.cos(th), math.sin(th)
            loop = []
            for j in range(min_segs):
                ph = (j / float(min_segs)) * math.tau
                cp, sp = math.cos(ph), math.sin(ph)
                rr = major_r + minor_r * cp
                local = Vector((rr * ct, rr * st, minor_r * sp * stretch_z))
                loop.append(bm.verts.new(matrix @ local))
            ring_verts.append(loop)
        for i in range(maj_segs):
            i2 = (i + 1) % maj_segs
            for j in range(min_segs):
                j2 = (j + 1) % min_segs
                bm.faces.new((ring_verts[i][j], ring_verts[i2][j], ring_verts[i2][j2], ring_verts[i][j2]))

    def add_swept_tube(bm, points, radius, segs=12, flange_at=None, flange_r=1.36, flange_w=0.08):
        # Smooth frame sweeping along 3D polyline
        rings = []
        for idx, pt in enumerate(points):
            if idx == 0:
                tang = (points[1] - points[0]).normalized()
            elif idx == len(points) - 1:
                tang = (points[-1] - points[-2]).normalized()
            else:
                tang = (points[idx + 1] - points[idx - 1]).normalized()
            up = Vector((0, 0, 1)) if abs(tang.z) < 0.9 else Vector((1, 0, 0))
            side = tang.cross(up).normalized()
            binorm = side.cross(tang).normalized()
            loop = []
            for j in range(segs):
                a = (j / float(segs)) * math.tau
                pos = pt + side * (math.cos(a) * radius) + binorm * (math.sin(a) * radius)
                loop.append(bm.verts.new(pos))
            rings.append((loop, pt, tang, side, binorm))
        for i in range(len(rings) - 1):
            l0, l1 = rings[i][0], rings[i + 1][0]
            for j in range(segs):
                j2 = (j + 1) % segs
                bm.faces.new((l0[j], l1[j], l1[j2], l0[j2]))
        bm.faces.new(rings[0][0][::-1])
        bm.faces.new(rings[-1][0])
        if flange_at:
            for fi in flange_at:
                if 0 <= fi < len(rings):
                    _, pt, tang, _, _ = rings[fi]
                    q = tang.to_track_quat("Z", "Y").to_matrix().to_4x4()
                    add_cyl(bm, radius * flange_r, radius * flange_r, flange_w, segs=16, matrix=Matrix.Translation(pt) @ q)

    def make_crag_spire(bm, base_xy, height, r_base, r_tip, lean_xy, twist, segs, rings, seed):
        import random
        rng = random.Random(seed)
        ring_loops = []
        for k in range(rings + 1):
            t = k / float(rings)
            z = t * height
            # Taper with rugged stepped shelf profile
            taper = (1.0 - t) ** 0.82
            shelf = 1.0 + 0.14 * math.sin(t * math.pi * 4.5 + seed) * (1.0 - t * 0.5)
            r = r_base * taper * shelf + r_tip * t
            cx = base_xy[0] + lean_xy[0] * (t ** 1.35)
            cy = base_xy[1] + lean_xy[1] * (t ** 1.35)
            loop = []
            for j in range(segs):
                a = (j / float(segs)) * math.tau + twist * t
                flute = 1.0 + 0.24 * math.cos(a * 3.0 + seed * 0.7) + 0.14 * math.sin(a * 5.0 - t * 6.0)
                jit = rng.uniform(0.84, 1.18) if 0 < k < rings else 1.0
                rr = max(0.03, r * flute * jit)
                vx = cx + math.cos(a) * rr
                vy = cy + math.sin(a) * rr
                vz = max(0.0, z + (rng.uniform(-0.14, 0.14) if 0 < k < rings else 0.0))
                loop.append(bm.verts.new((vx, vy, vz)))
            ring_loops.append(loop)
        for k in range(rings):
            l0, l1 = ring_loops[k], ring_loops[k + 1]
            for j in range(segs):
                j2 = (j + 1) % segs
                bm.faces.new((l0[j], l0[j2], l1[j2], l1[j]))
        bm.faces.new(ring_loops[0][::-1])
        apex = bm.verts.new((base_xy[0] + lean_xy[0], base_xy[1] + lean_xy[1], height + 0.22 * r_tip + 0.15))
        top_loop = ring_loops[-1]
        for j in range(segs):
            bm.faces.new((top_loop[j], top_loop[(j + 1) % segs], apex))

    # ------------------------------------------------------------------
    # CUSTOM ASSET 1: fx_custom_magnetic_ash_spire (10.5m)
    # ------------------------------------------------------------------
    def build_magnetic_ash_spire(tex, pass_n):
        print(f"\n=== BUILDING fx_custom_magnetic_ash_spire (Pass {pass_n}) ===", flush=True)
        bpy.ops.wm.read_factory_settings(use_empty=True)
        mat_basalt = make_pbr_mat(
            "Mat_FX_Spire_Basalt",
            tex["basalt"][0], tex["basalt"][1], tex["basalt"][2], tex["basalt"][3],
            metallic=0.05, emit_strength=3.2 if pass_n == 1 else 4.8, normal_strength=1.45,
        )
        mat_gm = make_pbr_mat(
            "Mat_FX_Spire_Gunmetal",
            tex["gunmetal"][0], tex["gunmetal"][1], tex["gunmetal"][2],
            metallic=0.88, normal_strength=1.25,
        )
        mat_br = make_pbr_mat(
            "Mat_FX_Spire_Bronze",
            tex["bronze"][0], tex["bronze"][1], tex["bronze"][2],
            metallic=0.92, normal_strength=1.35,
        )
        mat_em = make_pbr_mat(
            "Mat_FX_Spire_Ember",
            tex["ember"][0], emissive_p=tex["ember"][0],
            metallic=0.0, rough_val=0.22, emit_strength=7.5 if pass_n == 1 else 11.0,
        )
        mat_hz = make_pbr_mat(
            "Mat_FX_Spire_Hazard",
            tex["hazard"][0], rough_val=0.52, metallic=0.25,
        ) if pass_n >= 2 else mat_gm

        parts = []

        # 1) Main + secondary volcanic basalt spires
        bm_rock = bmesh.new()
        make_crag_spire(bm_rock, (0.0, 0.0), 10.15, 1.55, 0.16, (0.35, -0.18), 1.15, 12, 14, 11)
        make_crag_spire(bm_rock, (0.95, 0.45), 6.2, 0.92, 0.12, (0.65, 0.35), -0.8, 9, 10, 22)
        make_crag_spire(bm_rock, (-1.05, 0.55), 5.3, 0.88, 0.11, (-0.58, 0.42), 0.7, 9, 9, 33)
        make_crag_spire(bm_rock, (-0.25, -1.05), 4.6, 0.98, 0.14, (-0.25, -0.52), -0.6, 9, 8, 44)
        # Flared hexagonal basalt columns at skirt base
        for i in range(10):
            a = (i / 10.0) * math.tau + 0.18
            rr = 1.68 + (i % 3) * 0.28
            h_col = 1.15 + (i % 4) * 0.58
            tilt = Euler((math.sin(a) * 0.24, -math.cos(a) * 0.24, a)).to_matrix().to_4x4()
            add_cyl(bm_rock, 0.52, 0.34, h_col, segs=6, matrix=Matrix.Translation((math.cos(a) * rr, math.sin(a) * rr, h_col * 0.42)) @ tilt, bevel=0.04)
        parts.append(link_bm_obj("Spire_Basalt", bm_rock, mat_basalt, smooth=False, uv_scale=0.32))

        # 2) Molten amber spiral fissure veins + core flux orb (recessed cleanly along rock core)
        bm_em = bmesh.new()
        for strand in range(3):
            a0 = strand * (math.tau / 3.0) + 0.35
            pts = []
            for k in range(20):
                t = k / 19.0
                z = 0.55 + t * 8.15
                taper = (1.0 - t) ** 0.82
                r = (1.38 * taper + 0.14 * t) + 0.05 * math.sin(t * 14.0 + strand)
                a = a0 + t * 2.35
                pts.append(Vector((math.cos(a) * r + 0.35 * (t ** 1.35), math.sin(a) * r - 0.18 * (t ** 1.35), z)))
            add_swept_tube(bm_em, pts, 0.055 if pass_n >= 2 else 0.075, segs=8)
        # Glowing flux crystal core caged at the top finial
        ret = bmesh.ops.create_icosphere(bm_em, subdivisions=2, radius=0.28 if pass_n == 1 else 0.34)
        bmesh.ops.transform(bm_em, matrix=Matrix.Translation((0.35, -0.18, 9.65)) @ Matrix.Diagonal((1.0, 1.0, 1.65, 1.0)), verts=ret["verts"])
        if pass_n >= 2:
            # Grounded molten amber lava fissures radiating beneath base basalt columns
            for i in range(4):
                a = (i / 4.0) * math.tau + 0.78
                pts_g = [
                    Vector((math.cos(a) * 0.85, math.sin(a) * 0.85, 0.22)),
                    Vector((math.cos(a) * 1.48, math.sin(a) * 1.48, 0.12)),
                    Vector((math.cos(a) * 2.15, math.sin(a) * 2.15, 0.04)),
                ]
                add_swept_tube(bm_em, pts_g, 0.065, segs=6)
        parts.append(link_bm_obj("Spire_EmberVeins", bm_em, mat_em, smooth=True, uv_scale=0.6))

        # 3) Ferromagnetic induction rings + bolted anchor collars + stanchions
        bm_gm = bmesh.new()
        bm_br = bmesh.new()
        bm_hz = bmesh.new() if pass_n >= 2 else bm_gm

        ring_specs = [
            (2.55, 2.08, 0.18, 0.09, -0.05, (0.04, -0.02), 6),
            (5.35, 1.56, 0.16, -0.08, 0.06, (0.14, -0.08), 5),
            (7.85, 1.06, 0.13, 0.10, 0.07, (0.26, -0.13), 4),
        ]
        if pass_n >= 2:
            ring_specs.append((3.95, 1.72, 0.10, 0.03, 0.02, (0.09, -0.05), 4))

        for ridx, (rz, maj_r, min_r, rx, ry, (ox, oy), coil_cnt) in enumerate(ring_specs):
            rmat = Matrix.Translation((ox, oy, rz)) @ Euler((rx, ry, ridx * 0.4)).to_matrix().to_4x4()
            add_torus_ring(bm_gm, maj_r, min_r, maj_segs=32, min_segs=8, matrix=rmat, stretch_z=1.35)
            # Inner clamping flange lip
            add_torus_ring(bm_gm, maj_r - min_r * 0.65, min_r * 0.36, maj_segs=32, min_segs=6, matrix=rmat, stretch_z=1.8)
            # Bolted clamp saddles around ring
            for ci in range(coil_cnt):
                ca = (ci / float(coil_cnt)) * math.tau
                cm = rmat @ Matrix.Rotation(ca, 4, "Z") @ Matrix.Translation((maj_r, 0.0, 0.0))
                # Heavy gunmetal saddle bracket
                add_bevel_box(bm_gm, (min_r * 2.75, 0.36, min_r * 3.1), matrix=cm, bevel=0.02, segs=1)
                add_bolt_ring(bm_gm, min_r * 0.9, min_r * 1.65, 4, bolt_r=0.032, bolt_h=0.06, matrix=cm)
                # Wrapped bronze induction coil windings between clamps
                ca_coil = ca + math.pi / coil_cnt
                for wi in range(-2, 3):
                    wa = ca_coil + wi * (0.14 / max(1.0, maj_r * 0.55))
                    wm = rmat @ Matrix.Rotation(wa, 4, "Z") @ Matrix.Translation((maj_r, 0.0, 0.0)) @ Matrix.Rotation(math.pi * 0.5, 4, "X")
                    add_torus_ring(bm_br, min_r * 1.24, 0.042 if pass_n == 1 else 0.052, maj_segs=16, min_segs=6, matrix=wm)
                # Pass 2 hazard warning tabs + insulator fins on saddles
                if pass_n >= 2:
                    add_bevel_box(bm_hz, (0.06, 0.28, 0.14), matrix=cm @ Matrix.Translation((min_r * 1.48, 0.0, 0.0)), bevel=0.008)
                    # Bronze cooling fin vanes pointing outward
                    for fz in (-0.12, 0.0, 0.12):
                        add_bevel_box(bm_br, (0.28, 0.06, 0.04), matrix=cm @ Matrix.Translation((min_r * 1.82, 0.0, fz)), bevel=0.006)

        # 4 Heavy bolted foundation anchor pylons + splayed steel buttress legs
        for i in range(4):
            a = (i / 4.0) * math.tau + 0.38
            bx, by = math.cos(a) * 2.42, math.sin(a) * 2.42
            pmat = Matrix.Translation((bx, by, 0.0)) @ Matrix.Rotation(a, 4, "Z")
            # Anchor base plate bolted to ground (Z=0)
            add_bevel_box(bm_gm, (0.95, 0.88, 0.18), matrix=pmat @ Matrix.Translation((0.0, 0.0, 0.09)), bevel=0.025)
            for bxo in (-0.34, 0.34):
                for byo in (-0.30, 0.30):
                    add_cyl(bm_gm, 0.065, 0.065, 0.12, segs=6, matrix=pmat @ Matrix.Translation((bxo, byo, 0.22)))
            # Slanted steel anchor collar beam climbing up to lower induction ring
            top_pt = Vector((math.cos(a) * 2.02 + 0.04, math.sin(a) * 2.02 - 0.02, 2.58))
            bot_pt = Vector((bx, by, 0.16))
            add_swept_tube(bm_gm, [bot_pt, bot_pt.lerp(top_pt, 0.52) + Vector((0, 0, 0.1)), top_pt], 0.16, segs=6, flange_at=[0, 1, 2], flange_r=1.35, flange_w=0.10)
            # Outer cable / hydraulic tie-rod linking Lower -> Mid -> Upper rings
            mid_pt = Vector((math.cos(a) * 1.54 + 0.14, math.sin(a) * 1.54 - 0.08, 5.38))
            up_pt = Vector((math.cos(a) * 1.04 + 0.26, math.sin(a) * 1.04 - 0.13, 7.85))
            add_swept_tube(bm_gm, [top_pt, mid_pt, up_pt], 0.085, segs=8, flange_at=[1], flange_r=1.45, flange_w=0.12)
            # Secondary bronze energy busbar running parallel
            off = Vector((-math.sin(a) * 0.14, math.cos(a) * 0.14, 0.0))
            add_swept_tube(bm_br, [bot_pt + off, top_pt + off, mid_pt + off, up_pt + off], 0.036, segs=6)
            if pass_n >= 2:
                # Diagonal gusset rib into basalt core for silhouette lock-in
                core_pt = Vector((math.cos(a) * 1.15, math.sin(a) * 1.15, 1.38))
                add_swept_tube(bm_gm, [bot_pt + Vector((0, 0, 0.25)), core_pt], 0.095, segs=6)
                # Diagonal upper bracing struts
                next_a = ((i + 1) / 4.0) * math.tau + 0.38
                n_mid = Vector((math.cos(next_a) * 1.54 + 0.14, math.sin(next_a) * 1.54 - 0.08, 5.38))
                add_swept_tube(bm_gm, [top_pt, n_mid], 0.042, segs=6)

        # Heavy bolted upper crown collar + twin curving bronze flux horns
        crown_m = Matrix.Translation((0.35, -0.18, 9.05))
        add_cyl(bm_gm, 0.62, 0.56, 0.42, segs=12, matrix=crown_m, bevel=0.02)
        add_bolt_ring(bm_gm, 0.60, 0.0, 12, bolt_r=0.04, bolt_h=0.46, matrix=crown_m)
        for sgn in (-1.0, 1.0):
            hpts = [
                Vector((0.35 + sgn * 0.42, -0.18, 9.15)),
                Vector((0.35 + sgn * 0.72, -0.18, 9.65)),
                Vector((0.35 + sgn * 0.58, -0.18, 10.18)),
                Vector((0.35 + sgn * 0.34, -0.18, 10.48)),
            ]
            add_swept_tube(bm_br, hpts, 0.072, segs=10, flange_at=[0, 2], flange_r=1.35, flange_w=0.07)
            if pass_n >= 2:
                # Secondary perpendicular stabilizer arc
                hpts2 = [
                    Vector((0.35, -0.18 + sgn * 0.42, 9.12)),
                    Vector((0.35, -0.18 + sgn * 0.62, 9.58)),
                    Vector((0.35, -0.18 + sgn * 0.38, 10.05)),
                ]
                add_swept_tube(bm_gm, hpts2, 0.05, segs=8)

        parts.append(link_bm_obj("Spire_Gunmetal", bm_gm, mat_gm, smooth=True, uv_scale=0.55))
        parts.append(link_bm_obj("Spire_Bronze", bm_br, mat_br, smooth=True, uv_scale=0.85))
        if pass_n >= 2:
            parts.append(link_bm_obj("Spire_Hazard", bm_hz, mat_hz, smooth=False, uv_scale=1.2))

        bpy.ops.object.select_all(action="DESELECT")
        for p in parts:
            p.select_set(True)
        bpy.context.view_layer.objects.active = parts[0]
        bpy.ops.object.join()
        obj = bpy.context.view_layer.objects.active
        obj.name = "fx_custom_magnetic_ash_spire"
        # Ground precisely to Z=0 and normalize height to 10.5m
        zs = [v.co.z for v in obj.data.vertices]
        min_z, max_z = min(zs), max(zs)
        sc = 10.5 / max(max_z - min_z, 1e-4)
        obj.data.transform(Matrix.Scale(sc, 4) @ Matrix.Translation((0.0, 0.0, -min_z)))
        obj.data.update()

        fbx_out = os.path.join(OUT_MODELS, "fx_custom_magnetic_ash_spire.fbx")
        sz = export_obj_to_fbx(obj, fbx_out, "fx_custom_magnetic_ash_spire", MAX_CUSTOM_FBX_BYTES)
        print(f"  OK fx_custom_magnetic_ash_spire.fbx ({sz/1e6:.2f} MB) | polys={len(obj.data.polygons):,} | verts={len(obj.data.vertices):,}", flush=True)
        return obj

    # ------------------------------------------------------------------
    # CUSTOM ASSET 2: fx_custom_pressure_valve_manifold (7.5m)
    # ------------------------------------------------------------------
    def build_pressure_valve_manifold(tex, pass_n):
        print(f"\n=== BUILDING fx_custom_pressure_valve_manifold (Pass {pass_n}) ===", flush=True)
        bpy.ops.wm.read_factory_settings(use_empty=True)
        mat_steel = make_pbr_mat(
            "Mat_FX_Manifold_Steel",
            tex["steel"][0], tex["steel"][1], tex["steel"][2],
            metallic=0.78, normal_strength=1.35,
        )
        mat_gm = make_pbr_mat(
            "Mat_FX_Manifold_Gunmetal",
            tex["gunmetal"][0], tex["gunmetal"][1], tex["gunmetal"][2],
            metallic=0.88, normal_strength=1.25,
        )
        mat_br = make_pbr_mat(
            "Mat_FX_Manifold_Brass",
            tex["bronze"][0], tex["bronze"][1], tex["bronze"][2],
            metallic=0.92, normal_strength=1.2,
        )
        mat_red = make_pbr_mat(
            "Mat_FX_Manifold_Red",
            tex["red"][0], rough_p=tex["red"][1],
            metallic=0.35,
        )
        mat_gauge = make_pbr_mat(
            "Mat_FX_Manifold_Gauge",
            tex["gauge"][0], emissive_p=tex["gauge"][1],
            metallic=0.05, rough_val=0.14, emit_strength=3.6 if pass_n == 1 else 5.2,
        )
        mat_hz = make_pbr_mat(
            "Mat_FX_Manifold_Hazard",
            tex["hazard"][0], rough_val=0.48, metallic=0.25,
        ) if pass_n >= 2 else mat_gm

        parts = []
        bm_st = bmesh.new()
        bm_gm = bmesh.new()
        bm_br = bmesh.new()
        bm_rd = bmesh.new()
        bm_hz = bmesh.new() if pass_n >= 2 else bm_gm

        # 1) Chamfered octagonal base plinth + anchor pads
        add_cyl(bm_gm, 2.35, 2.15, 0.32, segs=8, matrix=Matrix.Translation((0, 0, 0.16)), bevel=0.03)
        add_cyl(bm_st, 1.82, 1.72, 0.56, segs=12, matrix=Matrix.Translation((0, 0, 0.60)), bevel=0.03)
        add_bolt_ring(bm_gm, 2.02, 0.34, 16, bolt_r=0.048, bolt_h=0.08)

        # 2) Main central boiler drum (Z=0.88 -> 4.35)
        add_cyl(bm_st, 1.18, 1.18, 3.45, segs=24, matrix=Matrix.Translation((0, 0, 2.60)), bevel=0.03)
        for band_z in (1.15, 2.15, 3.15, 4.18):
            add_cyl(bm_gm, 1.26, 1.26, 0.14, segs=24, matrix=Matrix.Translation((0, 0, band_z)), bevel=0.015)
            add_bolt_ring(bm_br, 1.28, band_z, 18, bolt_r=0.025, bolt_h=0.05)

        # Front bolted inspection manhole hatch (facing -Y)
        hm = Matrix.Translation((0, -1.24, 1.88)) @ Matrix.Rotation(math.pi * 0.5, 4, "X")
        add_cyl(bm_gm, 0.46, 0.46, 0.16, segs=16, matrix=hm, bevel=0.02)
        add_cyl(bm_st, 0.38, 0.35, 0.22, segs=16, matrix=hm, bevel=0.02)
        add_bolt_ring(bm_br, 0.42, 0.08, 10, bolt_r=0.024, bolt_h=0.06, matrix=hm)

        # 3) Spherical expansion dome (Z=4.35 -> 6.80, center Z=5.32, r=1.46)
        ret = bmesh.ops.create_uvsphere(bm_st, u_segments=28, v_segments=16, radius=1.46)
        bmesh.ops.transform(bm_st, matrix=Matrix.Translation((0, 0, 5.32)), verts=ret["verts"])
        # Equatorial bolted flange belt around sphere
        add_cyl(bm_gm, 1.56, 1.56, 0.16, segs=28, matrix=Matrix.Translation((0, 0, 5.32)), bevel=0.02)
        add_bolt_ring(bm_br, 1.56, 5.32, 24, bolt_r=0.028, bolt_h=0.19)
        if pass_n >= 2:
            # Meridional steel reinforcement ribs wrapping expansion dome
            for i in range(4):
                a = (i / 4.0) * math.tau + 0.785
                rib_pts = []
                for k in range(13):
                    ph = -0.68 + k * (1.72 / 12.0)
                    rr = 1.49 * math.cos(ph)
                    zz = 5.32 + 1.49 * math.sin(ph)
                    rib_pts.append(Vector((math.cos(a) * rr, math.sin(a) * rr, zz)))
                add_swept_tube(bm_gm, rib_pts, 0.055, segs=6)

        # Top polar relief turret & flared chimney stack up to 7.5m
        add_cyl(bm_gm, 0.68, 0.60, 0.34, segs=18, matrix=Matrix.Translation((0, 0, 6.72)), bevel=0.02)
        add_bolt_ring(bm_br, 0.63, 6.88, 12, bolt_r=0.028, bolt_h=0.05)
        add_cyl(bm_gm, 0.28, 0.24, 0.62, segs=16, matrix=Matrix.Translation((0, 0, 7.12)), bevel=0.015)
        add_cyl(bm_br, 0.38, 0.32, 0.10, segs=16, matrix=Matrix.Translation((0, 0, 7.45)), bevel=0.012)
        # Twin brass steam-relief whistle stacks flanking polar turret
        for sgn in (-1.0, 1.0):
            add_cyl(bm_br, 0.11, 0.09, 0.72, segs=12, matrix=Matrix.Translation((sgn * 0.44, 0.0, 7.04)), bevel=0.01)
            add_cyl(bm_gm, 0.15, 0.15, 0.08, segs=12, matrix=Matrix.Translation((sgn * 0.44, 0.0, 7.36)))

        # 4) Four heavy structural H-legs + X-bracing supporting catwalk
        cat_z = 3.18
        for i in range(4):
            a = (i / 4.0) * math.tau + 0.785
            lx, ly = math.cos(a) * 2.02, math.sin(a) * 2.02
            lm = Matrix.Translation((lx, ly, cat_z * 0.5)) @ Matrix.Rotation(a, 4, "Z")
            add_bevel_box(bm_gm, (0.20, 0.22, cat_z), matrix=lm, bevel=0.018)
            add_bevel_box(bm_gm, (0.48, 0.48, 0.12), matrix=Matrix.Translation((lx, ly, 0.36)) @ Matrix.Rotation(a, 4, "Z"), bevel=0.015)
            # Radial bracket corbel under catwalk ring
            add_swept_tube(bm_gm, [Vector((math.cos(a) * 1.24, math.sin(a) * 1.24, 2.38)), Vector((lx * 1.18, ly * 1.18, cat_z - 0.08))], 0.085, segs=6)
            # Cross X-bracing to next leg
            na = ((i + 1) / 4.0) * math.tau + 0.785
            nx, ny = math.cos(na) * 2.02, math.sin(na) * 2.02
            if i != 3:  # leave front-left approach open for ladder
                add_swept_tube(bm_gm, [Vector((lx, ly, 0.55)), Vector((nx, ny, 2.85))], 0.042, segs=6)
                add_swept_tube(bm_gm, [Vector((nx, ny, 0.55)), Vector((lx, ly, 2.85))], 0.042, segs=6)

        # 5) Grate catwalk ring + radial deck slats + safety handrails
        for r_ring, thick in ((1.72, 0.09), (2.42, 0.10)):
            add_torus_ring(bm_gm, r_ring, thick, maj_segs=28, min_segs=6, matrix=Matrix.Translation((0, 0, cat_z)), stretch_z=1.3)
        # Radial grate slats around ring
        for s in range(36):
            sa = (s / 36.0) * math.tau
            sm = Matrix.Rotation(sa, 4, "Z") @ Matrix.Translation((2.07, 0.0, cat_z + 0.03))
            add_bevel_box(bm_st, (0.68, 0.09, 0.05), matrix=sm, bevel=0.008)
        if pass_n >= 2:
            # Clean hollow caution hazard kick-plate band around outer catwalk rim (zero inner cap)
            add_torus_ring(bm_hz, 2.48, 0.055, maj_segs=28, min_segs=6, matrix=Matrix.Translation((0, 0, cat_z + 0.14)), stretch_z=2.2)
        # Tubular safety stanchions + double handrail (leaving ladder gap at 225 deg)
        for s in range(12):
            sa = (s / 12.0) * math.tau
            if abs(((sa - math.radians(225)) + math.pi) % math.tau - math.pi) < 0.28:
                continue
            px, py = math.cos(sa) * 2.42, math.sin(sa) * 2.42
            add_cyl(bm_gm, 0.038, 0.038, 1.12, segs=8, matrix=Matrix.Translation((px, py, cat_z + 0.56)))
            if s < 11:
                na = ((s + 1) / 12.0) * math.tau
                if abs(((na - math.radians(225)) + math.pi) % math.tau - math.pi) >= 0.28:
                    nx, ny = math.cos(na) * 2.42, math.sin(na) * 2.42
                    for hz in (cat_z + 0.56, cat_z + 1.08):
                        add_swept_tube(bm_gm, [Vector((px, py, hz)), Vector((nx, ny, hz))], 0.032, segs=6)

        # Access ladder bolted cleanly onto catwalk rim (at 225 deg) with horizontal anchor brackets
        la = math.radians(225)
        l_dir = Vector((math.cos(la), math.sin(la), 0))
        l_side = Vector((-math.sin(la), math.cos(la), 0))
        base_l = l_dir * 2.48
        for side_s in (-0.26, 0.26):
            add_swept_tube(bm_gm, [base_l + l_side * side_s + Vector((0, 0, 0.05)), base_l + l_side * side_s + Vector((0, 0, cat_z + 0.85))], 0.040, segs=8)
            # Horizontal bolted anchor brackets tying rails straight into catwalk & lower base
            for br_z, inner_r in ((cat_z, 2.15), (0.32, 1.98)):
                add_swept_tube(bm_gm, [l_dir * inner_r + l_side * side_s + Vector((0, 0, br_z)), base_l + l_side * side_s + Vector((0, 0, br_z))], 0.034, segs=6)
        for k in range(10):
            rz = 0.35 + k * 0.30
            add_swept_tube(bm_br if k % 3 == 0 else bm_gm, [base_l - l_side * 0.26 + Vector((0, 0, rz)), base_l + l_side * 0.26 + Vector((0, 0, rz))], 0.026, segs=6)

        # 6) Flanged steel steam pipes + brass collars
        pipe_paths = [
            # Front-right hero manifold pipe
            [Vector((1.05, -0.55, 1.35)), Vector((1.75, -1.05, 1.35)), Vector((1.88, -1.18, 2.85)), Vector((1.65, -0.95, 4.45)), Vector((1.05, -0.45, 5.15))],
            # Front-left looping pipe
            [Vector((-1.08, -0.45, 1.65)), Vector((-1.72, -0.92, 1.65)), Vector((-1.72, -0.92, 3.85)), Vector((-1.25, -0.62, 4.95))],
            # Rear heavy supply header pipe
            [Vector((0.25, 1.12, 0.72)), Vector((0.35, 1.88, 0.72)), Vector((0.35, 1.92, 4.15)), Vector((0.25, 1.32, 5.05))],
            # Side exhaust bend
            [Vector((1.12, 0.42, 2.65)), Vector((2.15, 0.85, 2.65)), Vector((2.32, 0.92, 1.15)), Vector((2.32, 0.92, 0.35))],
        ]
        for path in pipe_paths:
            add_swept_tube(bm_st, path, 0.165, segs=14, flange_at=[0, 1, 2, 3], flange_r=1.42, flange_w=0.10)
            # Add brass clamping rings adjacent to bends
            for idx in (1, 2):
                if idx < len(path):
                    pt = path[idx]
                    tang = (path[min(idx + 1, len(path) - 1)] - path[max(idx - 1, 0)]).normalized()
                    q = tang.to_track_quat("Z", "Y").to_matrix().to_4x4()
                    add_bolt_ring(bm_br, 0.21, 0.0, 8, bolt_r=0.022, bolt_h=0.13, matrix=Matrix.Translation(pt) @ q)

        # 7) Classic 6-spoke red/brass handwheel valves
        def add_handwheel(pos, normal_vec, wheel_r=0.38):
            q = normal_vec.normalized().to_track_quat("Z", "Y").to_matrix().to_4x4()
            m = Matrix.Translation(pos) @ q
            # Brass valve bonnet & stem
            add_cyl(bm_br, 0.095, 0.075, 0.26, segs=6, matrix=m @ Matrix.Translation((0, 0, -0.06)))
            add_cyl(bm_br, 0.036, 0.036, 0.26, segs=10, matrix=m @ Matrix.Translation((0, 0, 0.12)))
            add_cyl(bm_br, 0.065, 0.065, 0.07, segs=6, matrix=m @ Matrix.Translation((0, 0, 0.25)))
            # Red painted rim torus + 6 spokes
            wm = m @ Matrix.Translation((0, 0, 0.20))
            add_torus_ring(bm_rd, wheel_r, 0.042, maj_segs=20, min_segs=8, matrix=wm)
            for k in range(6):
                ka = (k / 6.0) * math.tau
                sm = wm @ Matrix.Rotation(ka, 4, "Z") @ Matrix.Translation((wheel_r * 0.5, 0, 0)) @ Matrix.Rotation(math.pi * 0.5, 4, "Y")
                add_cyl(bm_rd, 0.024, 0.024, wheel_r * 0.96, segs=6, matrix=sm)

        add_handwheel(Vector((1.88, -1.42, 2.08)), Vector((0.35, -1.0, 0.0)), 0.42)
        add_handwheel(Vector((-1.92, -1.08, 2.25)), Vector((-0.55, -0.85, 0.0)), 0.36)
        add_handwheel(Vector((0.0, -1.42, 3.85)), Vector((0.0, -1.0, 0.1)), 0.38)
        if pass_n >= 2:
            add_handwheel(Vector((2.32, 0.65, 1.85)), Vector((0.3, -1.0, 0.0)), 0.30)
            add_handwheel(Vector((0.68, 2.05, 2.45)), Vector((0.9, 0.4, 0.0)), 0.30)

        # 8) Glowing amber pressure gauges (brass bezels + UV-mapped dial discs proud of bezel cap!)
        bm_gauge = bmesh.new()
        uv_layer = bm_gauge.loops.layers.uv.new("UVMap")

        def add_gauge(pos, normal_vec, r=0.28):
            q = normal_vec.normalized().to_track_quat("Z", "Y").to_matrix().to_4x4()
            m = Matrix.Translation(pos) @ q
            # Brass standpipe & cylindrical bezel casing (ends at z=+0.060 so dial at +0.072 is 100% unobstructed)
            add_cyl(bm_br, 0.052, 0.052, 0.34, segs=8, matrix=m @ Matrix.Translation((0, 0, -0.18)))
            add_cyl(bm_br, r + 0.062, r + 0.052, 0.12, segs=24, matrix=m @ Matrix.Translation((0, 0, 0.0)))
            add_torus_ring(bm_br, r + 0.036, 0.034, maj_segs=24, min_segs=6, matrix=m @ Matrix.Translation((0, 0, 0.072)))
            # Dial disc proud at z=+0.072 pinned cleanly to [0..1] UV (facing +Z of local m)
            segs = 24
            verts_d = []
            for k in range(segs):
                a = (k / float(segs)) * math.tau
                verts_d.append(bm_gauge.verts.new(m @ Vector((math.cos(a) * r, math.sin(a) * r, 0.072))))
            f = bm_gauge.faces.new(verts_d)
            for k, lp in enumerate(f.loops):
                a = (k / float(segs)) * math.tau
                lp[uv_layer].uv = (0.5 + 0.49 * math.cos(a), 0.5 + 0.49 * math.sin(a))

        add_gauge(Vector((0.35, -1.62, 2.75)), Vector((0.30, -0.95, 0.0)), 0.34)
        add_gauge(Vector((1.58, -1.96, 3.88)), Vector((0.55, -0.84, 0.0)), 0.32)
        add_gauge(Vector((-1.32, -1.08, 3.92)), Vector((-0.45, -0.89, 0.0)), 0.26)
        if pass_n >= 2:
            # Hazard caution plate right under front inspection hatch
            add_bevel_box(bm_hz, (0.64, 0.14, 0.24), matrix=Matrix.Translation((0.0, -1.32, 1.15)), bevel=0.015)

        parts.append(link_bm_obj("Manifold_Steel", bm_st, mat_steel, smooth=True, uv_scale=0.38))
        parts.append(link_bm_obj("Manifold_Gunmetal", bm_gm, mat_gm, smooth=True, uv_scale=0.52))
        parts.append(link_bm_obj("Manifold_Brass", bm_br, mat_br, smooth=True, uv_scale=0.95))
        parts.append(link_bm_obj("Manifold_RedValves", bm_rd, mat_red, smooth=True, uv_scale=0.85))
        if pass_n >= 2:
            parts.append(link_bm_obj("Manifold_Hazard", bm_hz, mat_hz, smooth=False, uv_scale=1.1))

        # Gauge object keeps its explicit disc UV (no box overwrite!)
        me_g = bpy.data.meshes.new("Manifold_Gauges")
        bmesh.ops.recalc_face_normals(bm_gauge, faces=bm_gauge.faces)
        bm_gauge.to_mesh(me_g)
        bm_gauge.free()
        ob_g = bpy.data.objects.new("Manifold_Gauges", me_g)
        bpy.context.scene.collection.objects.link(ob_g)
        add_mat(ob_g, mat_gauge)
        parts.append(ob_g)

        bpy.ops.object.select_all(action="DESELECT")
        for p in parts:
            p.select_set(True)
        bpy.context.view_layer.objects.active = parts[0]
        bpy.ops.object.join()
        obj = bpy.context.view_layer.objects.active
        obj.name = "fx_custom_pressure_valve_manifold"
        zs = [v.co.z for v in obj.data.vertices]
        min_z, max_z = min(zs), max(zs)
        sc = 7.5 / max(max_z - min_z, 1e-4)
        obj.data.transform(Matrix.Scale(sc, 4) @ Matrix.Translation((0.0, 0.0, -min_z)))
        obj.data.update()

        fbx_out = os.path.join(OUT_MODELS, "fx_custom_pressure_valve_manifold.fbx")
        sz = export_obj_to_fbx(obj, fbx_out, "fx_custom_pressure_valve_manifold", MAX_CUSTOM_FBX_BYTES)
        print(f"  OK fx_custom_pressure_valve_manifold.fbx ({sz/1e6:.2f} MB) | polys={len(obj.data.polygons):,} | verts={len(obj.data.vertices):,}", flush=True)
        return obj

    # ------------------------------------------------------------------
    # Studio Cycles Renderer (AgX for custom hero 2-up & contact sheet)
    # ------------------------------------------------------------------
    def setup_cycles(res_x, res_y, samples=16, use_agx=True):
        bpy.ops.wm.read_factory_settings(use_empty=True)
        sc = bpy.context.scene
        sc.render.engine = "CYCLES"
        sc.cycles.device = "CPU"
        sc.cycles.samples = samples
        sc.cycles.use_denoising = False
        sc.cycles.max_bounces = 3
        sc.cycles.diffuse_bounces = 1
        sc.cycles.glossy_bounces = 2
        sc.cycles.transparent_max_bounces = 4
        sc.render.resolution_x = res_x
        sc.render.resolution_y = res_y
        sc.render.resolution_percentage = 100
        sc.render.image_settings.file_format = "PNG"
        sc.render.image_settings.color_mode = "RGB"
        if use_agx:
            try:
                sc.view_settings.view_transform = "AgX"
                sc.view_settings.look = "AgX - Medium High Contrast"
            except Exception:
                sc.view_settings.view_transform = "Filmic"
        else:
            sc.view_settings.view_transform = "Filmic"
            sc.view_settings.look = "Medium High Contrast"
        sc.view_settings.exposure = 0.25

        world = bpy.data.worlds.new("FerrumStudio")
        sc.world = world
        world.use_nodes = True
        bg = world.node_tree.nodes.get("Background")
        bg.inputs["Color"].default_value = (0.14, 0.10, 0.08, 1.0)
        bg.inputs["Strength"].default_value = 0.85

        key = bpy.data.lights.new("KeySun", type="SUN")
        key.energy = 3.8
        key.color = (1.0, 0.90, 0.78)
        key.angle = math.radians(3.5)
        ko = bpy.data.objects.new("KeySun", key)
        sc.collection.objects.link(ko)
        ko.rotation_euler = (math.radians(54), math.radians(6), math.radians(36))

        rim = bpy.data.lights.new("RimSun", type="SUN")
        rim.energy = 1.9
        rim.color = (0.68, 0.84, 1.0)
        rim.angle = math.radians(12.0)
        ro = bpy.data.objects.new("RimSun", rim)
        sc.collection.objects.link(ro)
        ro.rotation_euler = (math.radians(62), math.radians(0), math.radians(-145))

        fill = bpy.data.lights.new("BounceArea", type="AREA")
        fill.energy = 260.0
        fill.color = (1.0, 0.56, 0.24)
        fill.size = 12.0
        fo = bpy.data.objects.new("BounceArea", fill)
        sc.collection.objects.link(fo)
        fo.location = (-8.0, -7.0, 2.5)
        fo.rotation_euler = (Vector((0, 0, 3.0)) - fo.location).to_track_quat("-Z", "Y").to_euler()

        bpy.ops.mesh.primitive_circle_add(vertices=64, radius=16.0, fill_type="NGON", location=(0, 0, 0))
        g = bpy.context.active_object
        g.name = "_GROUND_"
        gm = bpy.data.materials.new("_GroundMat_")
        gm.use_nodes = True
        gbsdf = gm.node_tree.nodes.get("Principled BSDF")
        gbsdf.inputs["Base Color"].default_value = (0.11, 0.095, 0.088, 1.0)
        gbsdf.inputs["Roughness"].default_value = 0.86
        g.data.materials.append(gm)

        cd = bpy.data.cameras.new("Cam")
        cd.lens = 42
        co = bpy.data.objects.new("Cam", cd)
        sc.collection.objects.link(co)
        sc.camera = co
        return sc, co, cd, g, {ko, ro, fo, g, co}

    def frame_camera(imported, co, cd, g, dist_mult=2.35, elev=0.38):
        min_v = Vector((1e9, 1e9, 1e9))
        max_v = Vector((-1e9, -1e9, -1e9))
        for o in imported:
            for c in o.bound_box:
                wc = o.matrix_world @ Vector(c)
                min_v.x, min_v.y, min_v.z = min(min_v.x, wc.x), min(min_v.y, wc.y), min(min_v.z, wc.z)
                max_v.x, max_v.y, max_v.z = max(max_v.x, wc.x), max(max_v.y, wc.y), max(max_v.z, wc.z)
        size = max_v - min_v
        radius = max(size.length * 0.5, 0.3)
        center = (min_v + max_v) * 0.5
        g.scale = (max(1.0, radius * 0.45), max(1.0, radius * 0.45), 1.0)
        g.location = (center.x, center.y, min_v.z - 0.002 * radius)
        dist = radius * dist_mult
        cam_pos = center + Vector((dist * 0.52, -dist * 0.86, dist * elev))
        co.location = cam_pos
        co.rotation_euler = (center - cam_pos).to_track_quat("-Z", "Y").to_euler()
        cd.clip_start = max(0.01, radius * 0.01)
        cd.clip_end = max(200.0, radius * 40.0)

    def render_custom_2up(pass_n):
        out_path = CUSTOM_PASS1_PATH if pass_n == 1 else CUSTOM_PASS2_PATH
        panels = []
        labels = [
            ("fx_custom_magnetic_ash_spire", "Magnetic Ash Spire (10.5m)"),
            ("fx_custom_pressure_valve_manifold", "Pressure Valve Manifold (7.5m)"),
        ]
        sc, co, cd, g, keep = setup_cycles(800, 600, samples=24 if pass_n >= 2 else 18, use_agx=True)
        for cid, title in labels:
            for o in list(bpy.context.scene.objects):
                if o not in keep:
                    bpy.data.objects.remove(o, do_unlink=True)
            bpy.ops.import_scene.fbx(filepath=os.path.join(OUT_MODELS, f"{cid}.fbx"))
            imported = [o for o in bpy.context.scene.objects if o not in keep and o.type == "MESH"]
            frame_camera(imported, co, cd, g, dist_mult=3.20, elev=0.20)
            # Re-boost emission shaders slightly after FBX re-import so Cycles shows authentic glow
            for o in imported:
                for m in o.data.materials:
                    if m and m.use_nodes:
                        bsdf = next((n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED"), None)
                        if bsdf:
                            em = bsdf.inputs.get("Emission Color") or bsdf.inputs.get("Emission")
                            es = bsdf.inputs.get("Emission Strength")
                            if "Ember" in m.name:
                                em.default_value = (1.0, 0.24, 0.02, 1.0)
                                es.default_value = 6.0 if pass_n >= 2 else 7.5
                            elif "Gauge" in m.name and em.is_linked:
                                es.default_value = 3.2 if pass_n >= 2 else 4.0
                            elif "Basalt" in m.name and em.is_linked:
                                es.default_value = 4.2 if pass_n >= 2 else 3.2
            tp = os.path.join(TILES_DIR, f"_custom_p{pass_n}_{cid}.png")
            sc.render.filepath = tp
            bpy.ops.render.render(write_still=True)
            panels.append((tp, title, cid))

        sheet = Image.new("RGB", (1600, 600), (18, 13, 11))
        draw = ImageDraw.Draw(sheet)
        try:
            f_t = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 20)
            f_s = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf", 14)
        except Exception:
            f_t = f_s = ImageFont.load_default()
        for i, (tp, title, cid) in enumerate(panels):
            im = Image.open(tp).convert("RGB")
            x0 = i * 800
            sheet.paste(im, (x0, 0))
            kb = os.path.getsize(os.path.join(OUT_MODELS, f"{cid}.fbx")) // 1024
            draw.rectangle([x0, 0, x0 + 800, 40], fill=(14, 10, 8))
            draw.rectangle([x0, 0, x0 + 6, 40], fill=(255, 160, 48))
            draw.text((x0 + 16, 10), f"PASS {pass_n} — {title}  ({kb} KB FBX | AgX Cycles)", fill=(255, 224, 180), font=f_t)
        sheet.save(out_path, "PNG", optimize=True)
        print(f"SAVED {out_path} ({sheet.size[0]}x{sheet.size[1]})", flush=True)

    def render_contact_sheet():
        print("\n=== RENDERING PHASE 3 CONTACT SHEET (18 FBX) ===", flush=True)
        report = {}
        if os.path.exists(REPORT_PATH):
            try:
                report = {e["id"]: e for e in json.load(open(REPORT_PATH))}
            except Exception:
                pass
        sc, co, cd, g, keep = setup_cycles(300, 300, samples=10, use_agx=True)
        entries = []
        for idx, (aid, cat, nom_h, is_cust) in enumerate(ALL_IDS, 1):
            fbx_p = os.path.join(OUT_MODELS, f"{aid}.fbx")
            if not os.path.exists(fbx_p):
                continue
            tp = os.path.join(TILES_DIR, f"{aid}.png")
            if force or is_cust or not os.path.exists(tp):
                for o in list(bpy.context.scene.objects):
                    if o not in keep:
                        bpy.data.objects.remove(o, do_unlink=True)
                bpy.ops.import_scene.fbx(filepath=fbx_p)
                imported = [o for o in bpy.context.scene.objects if o not in keep and o.type == "MESH"]
                if not imported:
                    continue
                for o in imported:
                    for m in o.data.materials:
                        if m and m.use_nodes:
                            bsdf = next((n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED"), None)
                            if bsdf:
                                em = bsdf.inputs.get("Emission Color") or bsdf.inputs.get("Emission")
                                es = bsdf.inputs.get("Emission Strength")
                                if "Ember" in m.name:
                                    em.default_value = (1.0, 0.24, 0.02, 1.0)
                                    es.default_value = 6.0
                                elif "Gauge" in m.name and em.is_linked:
                                    es.default_value = 3.2
                                elif "Basalt" in m.name and em.is_linked:
                                    es.default_value = 4.2
                frame_camera(imported, co, cd, g, dist_mult=2.95, elev=0.30)
                sc.render.filepath = tp
                bpy.ops.render.render(write_still=True)
                print(f"  [{idx:02d}/{len(ALL_IDS)}] rendered {aid}", flush=True)
            entries.append((aid, cat, tp, report.get(aid, {}), os.path.getsize(fbx_p)))

        cols, tw, th, hdr = 6, 300, 300, 56
        rows = max(1, math.ceil(len(entries) / float(cols)))
        sheet = Image.new("RGB", (cols * tw, rows * th + hdr), (16, 12, 10))
        draw = ImageDraw.Draw(sheet)
        try:
            f_lg = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 22)
            f_sm = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 12)
            f_xs = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf", 11)
        except Exception:
            f_lg = f_sm = f_xs = ImageFont.load_default()
        draw.text((20, 16), f"PHASE 3 (FERRUM-IX) ENVIRONMENT KIT — {len(entries)}/18 FBX (16 Drive + 2 Custom) | Cycles AgX", fill=(255, 212, 148), font=f_lg)

        magenta_hits = 0
        import numpy as np
        for i, (aid, cat, tp, meta, fsz) in enumerate(entries):
            x, y = (i % cols) * tw, hdr + (i // cols) * th
            im = Image.open(tp).convert("RGB").resize((tw, th), Image.LANCZOS)
            arr = np.asarray(im)
            mag = int(np.sum((arr[:, :, 0] > 210) & (arr[:, :, 1] < 45) & (arr[:, :, 2] > 210)))
            if mag > 25:
                magenta_hits += 1
                print(f"  WARN MAGENTA in {aid}: {mag} px", flush=True)
            sheet.paste(im, (x, y))
            cc = CATEGORY_COLORS.get(cat, (200, 180, 160))
            draw.rectangle([x, y, x + tw - 1, y + 22], fill=(12, 9, 8))
            draw.rectangle([x, y, x + 5, y + 22], fill=cc)
            draw.text((x + 9, y + 4), aid[:31], fill=(248, 240, 232), font=f_sm)
            draw.rectangle([x, y + th - 18, x + tw - 1, y + th - 1], fill=(12, 9, 8))
            draw.text((x + 6, y + th - 15), f"{cat} | {fsz//1024}KB | mag={mag}", fill=cc, font=f_xs)
            draw.rectangle([x, y, x + tw - 1, y + th - 1], outline=(58, 42, 32), width=1)
        sheet.save(CONTACT_SHEET_PATH, "PNG", optimize=True)
        print(f"CONTACT SHEET SAVED: {CONTACT_SHEET_PATH} | magenta_hits={magenta_hits}", flush=True)

    # ------------------------------------------------------------------
    # Step dispatch
    # ------------------------------------------------------------------
    if step == "convert":
        existing = {}
        if os.path.exists(REPORT_PATH):
            try:
                existing = {e["id"]: e for e in json.load(open(REPORT_PATH))}
            except Exception:
                pass
        for spec in DRIVE_ASSETS:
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
                res = {"id": cid, "status": "error", "error": str(exc)}
            existing[cid] = res
            with open(REPORT_PATH, "w", encoding="utf-8") as rf:
                json.dump(list(existing.values()), rf, indent=2)
        ok_cnt = sum(1 for v in existing.values() if v.get("status") == "ok")
        print(f"\nCONVERT DONE: {ok_cnt}/{len(DRIVE_ASSETS)} OK", flush=True)
    elif step == "custom":
        tex = generate_custom_pbr_textures(tex_tpl, pass_num)
        if not only_ids or "fx_custom_magnetic_ash_spire" in only_ids:
            build_magnetic_ash_spire(tex, pass_num)
        if not only_ids or "fx_custom_pressure_valve_manifold" in only_ids:
            build_pressure_valve_manifold(tex, pass_num)
        render_custom_2up(pass_num)
    elif step == "render":
        render_contact_sheet()
    else:
        raise ValueError(f"Unknown step: {step}")


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else sys.argv[1:]
    if "--step=verify" in argv:
        verify_all()
        return
    _run_blender(argv)


if __name__ == "__main__":
    main()
