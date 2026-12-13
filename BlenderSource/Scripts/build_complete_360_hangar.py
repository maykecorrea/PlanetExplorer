#!/usr/bin/env python3
"""
Planet Discover — Complete 360° Enclosed Sci-Fi Hangar Builder & Unity Exporter
===============================================================================
Completes the partial WorldGen Hangar map (`scene.blend`) into a 100% watertight,
human-scale, 360°-enclosed AAA subterranean Hangar interior:
  - Aligns Hangar to canonical World X/Y axes (+18° Z) and true human scale (2.45x; floor Z=0.0m).
  - Eliminates 100% of camera-projected smeared `background.png` surfaces.
  - Builds a full vaulted subterranean rock + armored steel ceiling with 7 transverse portal arches,
    recessed central retractable launch-bay hatch/skylight, longitudinal gantry crane rails & trusses.
  - Completely closes the missing South end with an armored bulkhead, Personnel Airlock / Quantum
    Elevator Entry Door, continuous 360° wrap-around catwalk mezzanine bridge, observation window,
    coolant conduits, and cargo stacks.
  - Upgrades `forja.glb` by replacing the opaque solid clay-smoke lump with a blazing molten crucible
    basin, overhead armored smelter hood/chimney, and molten metal pouring column.
  - Adds curved 3D umbilical power hoses connecting the Power Cart to the Light Starfighter.
  - Generates seamless 1024x1024 PBR texture sets (Albedo, Normal, Unity MetallicGlossMap, Emissive),
    optimizes hero prop textures (1024x1024 + emissive masks), exports `hangar_360_interior.fbx`,
    9 standalone modular prop FBXs, `hangar_360_interior_materials.json`, master `.blend`, and
    renders 8 Cycles verification images (including Avatar_M01 human-scale proof).
"""

import os
import sys
import json
import math
import hashlib
import bpy
import bmesh
import numpy as np
from mathutils import Vector, Matrix, Euler

try:
    from PIL import Image
    HAS_PIL = True
except ImportError:
    HAS_PIL = False

# ==============================================================================
# PATHS & CONSTANTS
# ==============================================================================
REPO_ROOT = "/home/antigravity/maykecorrea/PlanetExplorer"
SCRATCH_ROOT = "/home/antigravity/.gemini/jetski/brain/v1/default/jetski_remote_agents_3p_devbox/983b108c-e908-451b-a069-fa2ba65ec636/scratch/hangar_pack"
SRC_BLEND = os.path.join(SCRATCH_ROOT, "map", "extracted", "pack", "blender", "scene.blend")
AVATAR_REF_FBX = os.path.join(REPO_ROOT, "Game", "Assets", "Resources", "Models", "Characters", "Avatars", "Avatar_M01.fbx")

OUT_MODELS_DIR = os.path.join(REPO_ROOT, "Game", "Assets", "Resources", "Models", "Hangar")
OUT_PROPS_DIR = os.path.join(OUT_MODELS_DIR, "Props")
OUT_TEX_DIR = os.path.join(REPO_ROOT, "Game", "Assets", "Resources", "Textures", "Hangar")
OUT_BLEND_DIR = os.path.join(REPO_ROOT, "BlenderSource", "Hangar")
OUT_VERIFY_DIR = os.path.join(SCRATCH_ROOT, "verify_360")

for d in (OUT_MODELS_DIR, OUT_PROPS_DIR, OUT_TEX_DIR, OUT_BLEND_DIR, OUT_VERIFY_DIR):
    os.makedirs(d, exist_ok=True)

# Exact alignment calibrated from scene.blend (+18° aligns Blast Door & walls cleanly to X/Y)
ALIGN_ROT_DEG = 18.0
RAW_CENTER_X = 0.245
RAW_FLOOR_Z = -0.990
HUMAN_SCALE = 2.45

# Final enclosed 360° Hangar interior metric dimensions (Blender Z-up meters)
HALF_W = 12.35         # X in [-12.35, +12.35] -> 24.70 m wide
Y_SOUTH = -15.50       # Closed South Armored Bulkhead & Entry Airlock
Y_NORTH = 16.55        # Closed North Bulkhead behind Massive Blast Door
Z_FLOOR = 0.00
Z_WALL_TOP = 5.55      # Vertical wall height
Z_SHOULDER_X = 9.70    # Lower arch bend
Z_SHOULDER_Z = 9.35
Z_CROWN_X = 5.30       # Upper vault crown start
Z_CEIL = 10.85         # Main armored ceiling height
Z_SKYLIGHT_TOP = 12.65 # Recessed central retractable launch-bay skylight dome
Z_CATWALK = 3.25       # Side catwalk galleries & South mezzanine bridge height

# Arch cross-section half-profile (X >= 0, Z) from floor up to ceiling centerline
ARCH_HALF_PROFILE = [
    (HALF_W,       0.00),
    (HALF_W,       Z_WALL_TOP),
    (Z_SHOULDER_X, Z_SHOULDER_Z),
    (Z_CROWN_X,    Z_CEIL),
    (0.00,         Z_CEIL),
]


def arch_profile_full(inset=0.0):
    """Returns full symmetric cross-section polygon points from West floor -> ceiling -> East floor."""
    pts_r = []
    for x, z in ARCH_HALF_PROFILE:
        if x == 0.0:
            pts_r.append((0.0, max(0.0, z - inset)))
        elif z == 0.0:
            pts_r.append((max(0.1, x - inset), 0.0))
        else:
            # Inward offset roughly toward room center (0, 3.0)
            v = Vector((x, z - 3.0))
            if v.length > 1e-4:
                v = v - v.normalized() * inset
            pts_r.append((max(0.0, v.x), max(0.0, v.y + 3.0)))
    # West side bottom-to-top, then East side top-to-bottom (skipping duplicate center)
    pts_l = [(-x, z) for x, z in pts_r[:-1]]
    pts_e = list(reversed(pts_r))
    return pts_l + pts_e


def blender_to_unity_local(vec3):
    """Verified FBX bake_space_transform=True -> Unity import: Unity_Local = (-X_b, +Z_b, -Y_b)."""
    return [-round(float(vec3[0]), 4), round(float(vec3[2]), 4), -round(float(vec3[1]), 4)]


# ==============================================================================
# PROCEDURAL SEAMLESS 1024x1024 PBR TEXTURE GENERATOR (ZERO SMEAR, AAA QUALITY)
# ==============================================================================
def _tile_noise(h, w, freqs, weights, seed=1):
    """Multi-octave periodic seamless noise in [0, 1] using sinusoidal harmonic lattice."""
    rng = np.random.default_rng(seed)
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    u = xx / float(w) * (2.0 * math.pi)
    v = yy / float(h) * (2.0 * math.pi)
    acc = np.zeros((h, w), dtype=np.float32)
    wsum = 0.0
    for f, wt in zip(freqs, weights):
        # 4 random phase periodic waves per octave
        layer = np.zeros((h, w), dtype=np.float32)
        for _ in range(4):
            kx = int(rng.integers(-f, f + 1))
            ky = int(rng.integers(-f, f + 1))
            if kx == 0 and ky == 0:
                kx = f
            ph = float(rng.uniform(0.0, 2.0 * math.pi))
            layer += np.sin(kx * u + ky * v + ph)
        acc += (layer * 0.25) * wt
        wsum += wt
    acc = acc / max(wsum, 1e-5)
    acc = (acc - acc.min()) / max(acc.max() - acc.min(), 1e-5)
    return acc


def _height_to_normal(height_map, strength=2.6):
    """Computes seamless tangent-space OpenGL normal map (RGB in [0..1]) from periodic height."""
    dx = (np.roll(height_map, -1, axis=1) - np.roll(height_map, 1, axis=1)) * strength
    dy = (np.roll(height_map, -1, axis=0) - np.roll(height_map, 1, axis=0)) * strength
    nx = -dx
    ny = -dy
    nz = np.ones_like(nx)
    inv = 1.0 / np.sqrt(nx * nx + ny * ny + nz * nz + 1e-8)
    out = np.ones((height_map.shape[0], height_map.shape[1], 4), dtype=np.float32)
    out[:, :, 0] = np.clip((nx * inv) * 0.5 + 0.5, 0.0, 1.0)
    out[:, :, 1] = np.clip((ny * inv) * 0.5 + 0.5, 0.0, 1.0)
    out[:, :, 2] = np.clip((nz * inv) * 0.5 + 0.5, 0.0, 1.0)
    return out


def _save_rgba_png(arr_f32, path, alpha=False):
    """Saves float32 [H, W, 4] in [0..1] to PNG (vertical flip for PIL top-left origin)."""
    arr_u8 = np.clip(arr_f32 * 255.0 + 0.5, 0, 255).astype(np.uint8)
    if HAS_PIL:
        # Blender origin is bottom-left; PIL is top-left
        img_u8 = np.flipud(arr_u8)
        if alpha:
            Image.fromarray(img_u8, mode="RGBA").save(path, optimize=True)
        else:
            Image.fromarray(img_u8[:, :, :3], mode="RGB").save(path, optimize=True)
    else:
        h, w = arr_f32.shape[:2]
        im = bpy.data.images.new("_tmp_save", width=w, height=h, alpha=alpha, float_buffer=False)
        try:
            im.pixels.foreach_set(arr_f32.ravel())
            im.filepath_raw = path
            im.file_format = 'PNG'
            im.save()
        finally:
            bpy.data.images.remove(im)


def _save_met_smooth_png(metallic_2d, smoothness_2d, path):
    h, w = metallic_2d.shape
    out = np.empty((h, w, 4), dtype=np.float32)
    m = np.clip(metallic_2d, 0.0, 1.0)
    s = np.clip(smoothness_2d, 0.0, 1.0)
    out[:, :, 0] = m
    out[:, :, 1] = m
    out[:, :, 2] = m
    out[:, :, 3] = s
    _save_rgba_png(out, path, alpha=True)


def generate_hangar_pbr_textures():
    """Generates all 7 seamless 1024x1024 procedural architectural PBR texture sets."""
    print("\n=== GENERATING SEAMLESS 1024x1024 HANGAR PBR TEXTURES ===")
    N = 1024
    yy, xx = np.mgrid[0:N, 0:N].astype(np.float32)
    u = xx / N
    v = yy / N

    n_coarse = _tile_noise(N, N, [2, 4, 8], [0.5, 0.35, 0.15], seed=101)
    n_med    = _tile_noise(N, N, [6, 12, 24], [0.45, 0.35, 0.20], seed=202)
    n_fine   = _tile_noise(N, N, [20, 40, 80], [0.45, 0.35, 0.20], seed=303)
    n_streak = _tile_noise(N, N, [3, 9, 18], [0.5, 0.3, 0.2], seed=404)

    # 1. ARMORED GUNMETAL WALL PLATING (riveted industrial sci-fi bulkheads)
    # 4x2 staggered heavy armor panels with beveled recessed seams & corner rivets
    px = (u * 4.0) % 1.0
    py = (v * 2.0) % 1.0
    seam_x = np.minimum(px, 1.0 - px)
    seam_y = np.minimum(py, 1.0 - py)
    seam = np.minimum(seam_x * 1.0, seam_y * 2.0)
    groove = np.clip(1.0 - seam / 0.018, 0.0, 1.0)
    bevel = np.clip((seam - 0.018) / 0.032, 0.0, 1.0)
    # Sub-panel horizontal reinforcement rib at py = 0.5
    sub_seam = np.abs(py - 0.5)
    sub_groove = np.clip(1.0 - sub_seam / 0.008, 0.0, 1.0) * 0.65
    # Corner bolts/rivets
    rx = np.minimum(np.abs(px - 0.06), np.abs(px - 0.94))
    ry = np.minimum(np.abs(py - 0.08), np.abs(py - 0.92))
    rivet = np.clip(1.0 - np.sqrt((rx * 4.0) ** 2 + (ry * 2.0) ** 2) / 0.045, 0.0, 1.0)

    # Panel tone variation per tile
    tile_id = (np.floor(u * 4.0) * 7 + np.floor(v * 2.0) * 13) % 5
    panel_tint = 0.90 + 0.04 * tile_id

    # Vertical industrial grime streaks
    grime = np.clip((n_coarse * 0.55 + n_streak * 0.45 - 0.38) * 1.4, 0.0, 1.0) * (1.0 - v * 0.35)
    wall_h = (0.55 + 0.14 * bevel - 0.38 * groove - 0.16 * sub_groove + 0.18 * rivet
              + (n_med - 0.5) * 0.06 + (n_fine - 0.5) * 0.04)

    base_r = (0.20 * panel_tint + 0.04 * n_med - 0.08 * groove - 0.03 * sub_groove + 0.04 * rivet - 0.03 * grime)
    base_g = (0.22 * panel_tint + 0.04 * n_med - 0.09 * groove - 0.03 * sub_groove + 0.04 * rivet - 0.04 * grime)
    base_b = (0.24 * panel_tint + 0.04 * n_med - 0.09 * groove - 0.03 * sub_groove + 0.04 * rivet - 0.05 * grime)
    # Subtle warm rust accents along crevices
    rust = np.clip((groove + sub_groove * 0.6) * n_med * 1.5, 0.0, 0.6)
    base_r += rust * 0.08
    base_g += rust * 0.03
    wall_alb = np.ones((N, N, 4), dtype=np.float32)
    wall_alb[:, :, 0] = np.clip(base_r, 0.04, 0.85)
    wall_alb[:, :, 1] = np.clip(base_g, 0.04, 0.85)
    wall_alb[:, :, 2] = np.clip(base_b, 0.05, 0.88)
    _save_rgba_png(wall_alb, os.path.join(OUT_TEX_DIR, "hangar_armored_wall_albedo.png"))
    _save_rgba_png(_height_to_normal(wall_h, 3.2), os.path.join(OUT_TEX_DIR, "hangar_armored_wall_normal.png"))
    _save_met_smooth_png(
        0.74 - 0.35 * groove - 0.25 * grime + 0.12 * rivet,
        0.44 + 0.14 * bevel - 0.22 * grime - 0.20 * groove + 0.08 * (n_fine - 0.5),
        os.path.join(OUT_TEX_DIR, "hangar_armored_wall_metallic.png"),
    )

    # 2. SUBTERRANEAN CARVED BASALT CAVERN ROCK (vaulted ceiling recesses & rock bays)
    n_rock1 = _tile_noise(N, N, [2, 5, 10, 20], [0.42, 0.30, 0.18, 0.10], seed=505)
    n_rock2 = _tile_noise(N, N, [4, 9, 19, 38], [0.35, 0.30, 0.22, 0.13], seed=606)
    # Stratified geological fracture ridges
    strata = np.abs(np.sin((v * 5.0 + n_rock1 * 1.8) * math.pi)) ** 0.65
    crevice = np.clip(1.0 - np.abs(n_rock2 - 0.5) * 6.5, 0.0, 1.0)
    rock_h = np.clip(0.55 * n_rock1 + 0.28 * strata + 0.17 * n_fine - 0.25 * crevice, 0.0, 1.0)
    rock_alb = np.ones((N, N, 4), dtype=np.float32)
    rock_alb[:, :, 0] = np.clip(0.11 + 0.13 * rock_h - 0.05 * crevice + 0.025 * n_rock2, 0.03, 0.42)
    rock_alb[:, :, 1] = np.clip(0.105 + 0.12 * rock_h - 0.05 * crevice + 0.015 * n_rock2, 0.03, 0.40)
    rock_alb[:, :, 2] = np.clip(0.10 + 0.11 * rock_h - 0.04 * crevice, 0.03, 0.38)
    _save_rgba_png(rock_alb, os.path.join(OUT_TEX_DIR, "hangar_cavern_rock_albedo.png"))
    _save_rgba_png(_height_to_normal(rock_h, 5.2), os.path.join(OUT_TEX_DIR, "hangar_cavern_rock_normal.png"))
    _save_met_smooth_png(
        np.full((N, N), 0.05, dtype=np.float32),
        0.16 + 0.12 * rock_h - 0.08 * crevice,
        os.path.join(OUT_TEX_DIR, "hangar_cavern_rock_metallic.png"),
    )

    # 3. HANGAR PLATED DECK FLOOR (heavy interlocking steel plates + recessed drain grates + wear)
    fx = (u * 4.0) % 1.0
    fy = (v * 4.0) % 1.0
    fseam = np.minimum(np.minimum(fx, 1.0 - fx), np.minimum(fy, 1.0 - fy))
    fgroove = np.clip(1.0 - fseam / 0.016, 0.0, 1.0)
    fbevel = np.clip((fseam - 0.016) / 0.025, 0.0, 1.0)
    # Recessed grated drain strip along one edge of tile
    in_grate = (fx > 0.72) & (fx < 0.92) & (fy > 0.12) & (fy < 0.88)
    grate_slots = ((np.sin(fy * 48.0 * math.pi) > 0.15) & in_grate).astype(np.float32)
    # Subtle diamond tread micro-pattern
    tread = ((np.sin((fx + fy) * 44.0 * math.pi) * np.sin((fx - fy) * 44.0 * math.pi)) > 0.45).astype(np.float32) * 0.05
    scuff = np.clip((n_med * 0.6 + n_coarse * 0.4 - 0.42) * 1.5, 0.0, 1.0)
    floor_h = 0.55 + 0.12 * fbevel - 0.36 * fgroove - 0.25 * grate_slots + tread + (n_fine - 0.5) * 0.03
    f_tile = (np.floor(u * 4.0) * 5 + np.floor(v * 4.0) * 11) % 4
    ftint = 0.92 + 0.035 * f_tile
    floor_alb = np.ones((N, N, 4), dtype=np.float32)
    floor_alb[:, :, 0] = np.clip(0.18 * ftint + 0.06 * scuff - 0.09 * fgroove - 0.10 * grate_slots + 0.02 * n_med, 0.03, 0.55)
    floor_alb[:, :, 1] = np.clip(0.195 * ftint + 0.06 * scuff - 0.10 * fgroove - 0.10 * grate_slots + 0.02 * n_med, 0.03, 0.58)
    floor_alb[:, :, 2] = np.clip(0.215 * ftint + 0.055 * scuff - 0.10 * fgroove - 0.10 * grate_slots + 0.02 * n_med, 0.04, 0.62)
    _save_rgba_png(floor_alb, os.path.join(OUT_TEX_DIR, "hangar_deck_floor_albedo.png"))
    _save_rgba_png(_height_to_normal(floor_h, 3.0), os.path.join(OUT_TEX_DIR, "hangar_deck_floor_normal.png"))
    _save_met_smooth_png(
        0.66 - 0.35 * fgroove - 0.30 * grate_slots + 0.12 * scuff,
        0.48 + 0.18 * scuff - 0.25 * fgroove - 0.22 * grate_slots,
        os.path.join(OUT_TEX_DIR, "hangar_deck_floor_metallic.png"),
    )

    # 4. FORGED DARK STRUCTURAL STEEL RIBS / TRUSSES / SMELTER HOOD
    rx_s = (u * 8.0) % 1.0
    ry_s = (v * 4.0) % 1.0
    rib_seam = np.minimum(np.minimum(rx_s, 1.0 - rx_s), np.minimum(ry_s, 1.0 - ry_s))
    rib_grv = np.clip(1.0 - rib_seam / 0.03, 0.0, 1.0)
    edge_wear = np.clip(1.0 - np.abs(rib_seam - 0.045) / 0.03, 0.0, 1.0) * n_med
    rib_h = 0.55 - 0.32 * rib_grv + 0.08 * (n_med - 0.5) + 0.05 * (n_fine - 0.5)
    rib_alb = np.ones((N, N, 4), dtype=np.float32)
    rib_alb[:, :, 0] = np.clip(0.14 + 0.05 * n_med + 0.12 * edge_wear - 0.06 * rib_grv, 0.03, 0.55)
    rib_alb[:, :, 1] = np.clip(0.15 + 0.05 * n_med + 0.12 * edge_wear - 0.06 * rib_grv, 0.03, 0.56)
    rib_alb[:, :, 2] = np.clip(0.165 + 0.05 * n_med + 0.12 * edge_wear - 0.06 * rib_grv, 0.035, 0.58)
    _save_rgba_png(rib_alb, os.path.join(OUT_TEX_DIR, "hangar_steel_rib_albedo.png"))
    _save_rgba_png(_height_to_normal(rib_h, 2.8), os.path.join(OUT_TEX_DIR, "hangar_steel_rib_normal.png"))
    _save_met_smooth_png(
        0.84 - 0.25 * rib_grv + 0.10 * edge_wear,
        0.46 + 0.18 * edge_wear - 0.18 * rib_grv,
        os.path.join(OUT_TEX_DIR, "hangar_steel_rib_metallic.png"),
    )

    # 5. INDUSTRIAL HAZARD CHEVRONS & WORN OCHRE SAFETY PAINT
    stripe = (((u * 6.0 + v * 6.0) % 1.0) < 0.5).astype(np.float32)
    chip = (n_fine > 0.78).astype(np.float32) * (n_med > 0.45).astype(np.float32)
    haz_alb = np.ones((N, N, 4), dtype=np.float32)
    # Yellow-ochre (#C88E1A) vs charcoal-black (#1D2024) with chipped steel showing through
    haz_r = np.where(stripe > 0.5, 0.72 - 0.14 * n_coarse, 0.11 + 0.04 * n_med)
    haz_g = np.where(stripe > 0.5, 0.50 - 0.12 * n_coarse, 0.12 + 0.04 * n_med)
    haz_b = np.where(stripe > 0.5, 0.10 - 0.03 * n_coarse, 0.13 + 0.04 * n_med)
    haz_alb[:, :, 0] = np.clip(haz_r * (1 - chip) + 0.28 * chip, 0.04, 0.90)
    haz_alb[:, :, 1] = np.clip(haz_g * (1 - chip) + 0.30 * chip, 0.04, 0.85)
    haz_alb[:, :, 2] = np.clip(haz_b * (1 - chip) + 0.32 * chip, 0.04, 0.80)
    haz_h = 0.55 - 0.14 * chip + 0.04 * (n_fine - 0.5)
    _save_rgba_png(haz_alb, os.path.join(OUT_TEX_DIR, "hangar_hazard_ochre_albedo.png"))
    _save_rgba_png(_height_to_normal(haz_h, 2.2), os.path.join(OUT_TEX_DIR, "hangar_hazard_ochre_normal.png"))
    _save_met_smooth_png(
        0.22 + 0.55 * chip,
        0.42 + 0.12 * (1 - n_coarse) + 0.15 * chip,
        os.path.join(OUT_TEX_DIR, "hangar_hazard_ochre_metallic.png"),
    )

    # 6. MOLTEN FORGE LAVA / LIQUID PLASMA METAL (blazing orange-gold-white veins)
    n_lava = _tile_noise(N, N, [3, 6, 14, 28], [0.40, 0.30, 0.20, 0.10], seed=777)
    heat = np.clip((n_lava * 0.7 + n_med * 0.3) ** 0.75, 0.0, 1.0)
    lava_alb = np.ones((N, N, 4), dtype=np.float32)
    lava_alb[:, :, 0] = np.clip(0.85 + 0.15 * heat, 0.0, 1.0)
    lava_alb[:, :, 1] = np.clip(0.22 + 0.72 * (heat ** 1.3), 0.0, 1.0)
    lava_alb[:, :, 2] = np.clip(0.02 + 0.55 * (heat ** 2.6), 0.0, 1.0)
    _save_rgba_png(lava_alb, os.path.join(OUT_TEX_DIR, "hangar_forge_molten_albedo.png"))
    _save_rgba_png(lava_alb, os.path.join(OUT_TEX_DIR, "hangar_forge_molten_emissive.png"))

    # 7. SOUTH OBSERVATION WINDOW CONTROL ROOM GLASS (glowing cool cyan tactical HUD reflection)
    # Dark blue-teal tinted armored glass with subtle horizontal scanlines + illuminated instrument silhouettes
    scan = 0.88 + 0.12 * np.sin(v * 64.0 * math.pi)
    grid_x = np.clip(1.0 - np.abs(((u * 8.0) % 1.0) - 0.5) * 40.0, 0.0, 1.0)
    grid_y = np.clip(1.0 - np.abs(((v * 4.0) % 1.0) - 0.5) * 40.0, 0.0, 1.0)
    hud_glow = np.clip(0.35 + 0.45 * (1.0 - np.abs(v - 0.35) * 2.2) + 0.25 * n_coarse, 0.10, 1.0) * scan
    # Console glow band in lower third
    console_band = np.clip(1.0 - np.abs(v - 0.22) / 0.14, 0.0, 1.0) * (0.65 + 0.35 * np.sin(u * 18.0 * math.pi))
    obs_alb = np.ones((N, N, 4), dtype=np.float32)
    obs_alb[:, :, 0] = np.clip(0.06 + 0.16 * console_band + 0.08 * (grid_x + grid_y), 0.02, 0.8)
    obs_alb[:, :, 1] = np.clip(0.32 * hud_glow + 0.36 * console_band + 0.14 * (grid_x + grid_y), 0.08, 0.95)
    obs_alb[:, :, 2] = np.clip(0.45 * hud_glow + 0.42 * console_band + 0.18 * (grid_x + grid_y), 0.12, 1.0)
    _save_rgba_png(obs_alb, os.path.join(OUT_TEX_DIR, "hangar_obs_glass_albedo.png"))
    _save_rgba_png(obs_alb, os.path.join(OUT_TEX_DIR, "hangar_obs_glass_emissive.png"))

    print("  [OK] Generated 7 seamless 1024x1024 PBR texture sets in Resources/Textures/Hangar/")


# ==============================================================================
# BLENDER MATERIAL & MESH HELPERS
# ==============================================================================
def make_pbr_mat(name, base_tex_prefix=None, base_color=(0.3, 0.32, 0.35, 1.0),
                 metallic=0.65, roughness=0.45, emission_color=None, emission_strength=0.0,
                 emissive_tex_path=None, uv_scale=(1.0, 1.0), alpha=1.0):
    """Creates a clean Principled BSDF material with optional 1024px PBR maps + manifest metadata."""
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])

    bsdf.inputs["Base Color"].default_value = base_color
    bsdf.inputs["Metallic"].default_value = metallic
    bsdf.inputs["Roughness"].default_value = roughness
    bsdf.inputs["Alpha"].default_value = alpha
    if alpha < 0.99:
        mat.blend_method = 'BLEND'

    mapping = None
    if uv_scale != (1.0, 1.0):
        tc = nt.nodes.new("ShaderNodeTexCoord")
        mapping = nt.nodes.new("ShaderNodeMapping")
        mapping.inputs["Scale"].default_value = (uv_scale[0], uv_scale[1], 1.0)
        nt.links.new(tc.outputs["UV"], mapping.inputs["Vector"])

    # Store clean Unity resource paths as custom properties on the material for exact manifest export
    mat["pd_albedo"] = ""
    mat["pd_normal"] = ""
    mat["pd_metallic"] = ""
    mat["pd_emissive"] = ""
    mat["pd_uv_scale_x"] = float(uv_scale[0])
    mat["pd_uv_scale_y"] = float(uv_scale[1])

    if base_tex_prefix:
        alb_p = os.path.join(OUT_TEX_DIR, f"{base_tex_prefix}_albedo.png")
        nrm_p = os.path.join(OUT_TEX_DIR, f"{base_tex_prefix}_normal.png")
        met_p = os.path.join(OUT_TEX_DIR, f"{base_tex_prefix}_metallic.png")
        emi_p = emissive_tex_path or os.path.join(OUT_TEX_DIR, f"{base_tex_prefix}_emissive.png")

        if os.path.exists(alb_p):
            tex = nt.nodes.new("ShaderNodeTexImage")
            tex.image = bpy.data.images.load(alb_p, check_existing=True)
            tex.image.colorspace_settings.name = 'sRGB'
            if mapping:
                nt.links.new(mapping.outputs["Vector"], tex.inputs["Vector"])
            nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
            mat["pd_albedo"] = f"Textures/Hangar/{base_tex_prefix}_albedo"

        if os.path.exists(nrm_p):
            tex = nt.nodes.new("ShaderNodeTexImage")
            tex.image = bpy.data.images.load(nrm_p, check_existing=True)
            tex.image.colorspace_settings.name = 'Non-Color'
            if mapping:
                nt.links.new(mapping.outputs["Vector"], tex.inputs["Vector"])
            nrm = nt.nodes.new("ShaderNodeNormalMap")
            nrm.inputs["Strength"].default_value = 0.85
            nt.links.new(tex.outputs["Color"], nrm.inputs["Color"])
            nt.links.new(nrm.outputs["Normal"], bsdf.inputs["Normal"])
            mat["pd_normal"] = f"Textures/Hangar/{base_tex_prefix}_normal"

        if os.path.exists(met_p):
            tex = nt.nodes.new("ShaderNodeTexImage")
            tex.image = bpy.data.images.load(met_p, check_existing=True)
            tex.image.colorspace_settings.name = 'Non-Color'
            if mapping:
                nt.links.new(mapping.outputs["Vector"], tex.inputs["Vector"])
            # Metallic in RGB, Smoothness in Alpha -> Roughness = 1 - Alpha
            nt.links.new(tex.outputs["Color"], bsdf.inputs["Metallic"])
            inv = nt.nodes.new("ShaderNodeMath")
            inv.operation = 'SUBTRACT'
            inv.inputs[0].default_value = 1.0
            nt.links.new(tex.outputs["Alpha"], inv.inputs[1])
            nt.links.new(inv.outputs["Value"], bsdf.inputs["Roughness"])
            mat["pd_metallic"] = f"Textures/Hangar/{base_tex_prefix}_metallic"

        if os.path.exists(emi_p):
            tex = nt.nodes.new("ShaderNodeTexImage")
            tex.image = bpy.data.images.load(emi_p, check_existing=True)
            tex.image.colorspace_settings.name = 'sRGB'
            if mapping:
                nt.links.new(mapping.outputs["Vector"], tex.inputs["Vector"])
            nt.links.new(tex.outputs["Color"], bsdf.inputs["Emission Color"])
            bsdf.inputs["Emission Strength"].default_value = max(emission_strength, 1.8)
            mat["pd_emissive"] = f"Textures/Hangar/{os.path.splitext(os.path.basename(emi_p))[0]}"

    if emission_color is not None and emission_strength > 0.0 and not mat["pd_emissive"]:
        bsdf.inputs["Emission Color"].default_value = (*emission_color, 1.0)
        bsdf.inputs["Emission Strength"].default_value = emission_strength

    return mat


def apply_box_uv(obj, meters_per_tile=4.0):
    """Assigns clean world-scale box-projected UV0 ('UVMap') so textures NEVER stretch."""
    me = obj.data
    if not me.uv_layers:
        uv_layer = me.uv_layers.new(name="UVMap")
    else:
        uv_layer = me.uv_layers[0]
        uv_layer.name = "UVMap"
    inv = 1.0 / max(meters_per_tile, 0.01)
    mw = obj.matrix_world
    for poly in me.polygons:
        n = poly.normal
        ax, ay, az = abs(n.x), abs(n.y), abs(n.z)
        for li in poly.loop_indices:
            v = mw @ me.vertices[me.loops[li].vertex_index].co
            if az >= ax and az >= ay:
                uv_layer.data[li].uv = (v.x * inv, v.y * inv)
            elif ax >= ay:
                uv_layer.data[li].uv = (v.y * inv, v.z * inv)
            else:
                uv_layer.data[li].uv = (v.x * inv, v.z * inv)
    while len(me.uv_layers) > 1:
        me.uv_layers.remove(me.uv_layers[1])
    me.uv_layers.active_index = 0
    me.uv_layers[0].active_render = True


def create_mesh_obj(name, bm, mat, collection, uv_tile_m=4.0, inward_center=None):
    """Finalizes a bmesh into a Blender Object with clean outward or inward normals and UV0."""
    if inward_center is not None:
        # Ensure every face normal points toward inward_center (for enclosed shell walls/ceiling)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        for f in bm.faces:
            fc = f.calc_center_median()
            to_in = inward_center - fc
            # Prefer horizontal/downward check so vaulted corners stay strictly inward
            if f.normal.dot(to_in) < 0.0:
                f.normal_flip()
    else:
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)

    me = bpy.data.meshes.new(f"{name}_Mesh")
    bm.to_mesh(me)
    bm.free()
    obj = bpy.data.objects.new(name, me)
    collection.objects.link(obj)
    obj.data.materials.append(mat)
    apply_box_uv(obj, meters_per_tile=uv_tile_m)
    return obj


def bm_add_box(bm, center, size, rot_euler=None):
    """Adds an oriented box to bmesh."""
    sx, sy, sz = size
    M = Matrix.Translation(Vector(center))
    if rot_euler is not None:
        M = M @ Euler(rot_euler, 'XYZ').to_matrix().to_4x4()
    M = M @ Matrix.Diagonal((sx, sy, sz, 1.0))
    bmesh.ops.create_cube(bm, size=1.0, matrix=M)


def bm_add_cyl(bm, p0, p1, r0, r1=None, segs=12):
    """Adds a cylinder/frustum between points p0 and p1."""
    if r1 is None:
        r1 = r0
    v0 = Vector(p0)
    v1 = Vector(p1)
    d = v1 - v0
    L = d.length
    if L < 1e-4:
        return
    mid = (v0 + v1) * 0.5
    q = Vector((0, 0, 1)).rotation_difference(d.normalized())
    M = Matrix.Translation(mid) @ q.to_matrix().to_4x4()
    bmesh.ops.create_cone(
        bm, cap_ends=True, cap_tris=False, segments=segs,
        radius1=r0, radius2=r1, depth=L, matrix=M
    )


def bm_add_tube_curve(bm, points, radius=0.075, segs=8):
    """Builds a smooth segmented hose/cable tube along a polyline."""
    rings = []
    n_pts = len(points)
    for i, pt in enumerate(points):
        p = Vector(pt)
        if i == 0:
            tang = (Vector(points[1]) - p).normalized()
        elif i == n_pts - 1:
            tang = (p - Vector(points[i - 1])).normalized()
        else:
            tang = (Vector(points[i + 1]) - Vector(points[i - 1])).normalized()
        up = Vector((0, 0, 1)) if abs(tang.z) < 0.92 else Vector((1, 0, 0))
        side = tang.cross(up).normalized()
        up2 = side.cross(tang).normalized()
        ring = []
        for s in range(segs):
            ang = 2.0 * math.pi * s / segs
            v = p + (side * math.cos(ang) + up2 * math.sin(ang)) * radius
            ring.append(bm.verts.new(v))
        rings.append(ring)
    for i in range(len(rings) - 1):
        rA, rB = rings[i], rings[i + 1]
        for s in range(segs):
            sn = (s + 1) % segs
            try:
                bm.faces.new((rA[s], rA[sn], rB[sn], rB[s]))
            except ValueError:
                pass


# ==============================================================================
# HERO PROP TEXTURE EXTRACTION (1024px + UNITY METALLIC + EMISSIVE MASKS)
# ==============================================================================
def _load_bpy_img_np(img, target_size=1024):
    w, h = img.size[0], img.size[1]
    arr = np.empty(w * h * 4, dtype=np.float32)
    img.pixels.foreach_get(arr)
    rgba = arr.reshape((h, w, 4))
    if w != target_size or h != target_size:
        if HAS_PIL:
            u8 = np.clip(rgba * 255.0 + 0.5, 0, 255).astype(np.uint8)
            pil = Image.fromarray(np.flipud(u8), mode="RGBA").resize((target_size, target_size), Image.LANCZOS)
            rgba = np.flipud(np.asarray(pil, dtype=np.float32) / 255.0)
        else:
            yi = (np.arange(target_size) * h // target_size).astype(int)
            xi = (np.arange(target_size) * w // target_size).astype(int)
            rgba = rgba[np.ix_(yi, xi)]
    return rgba


def extract_prop_pbr_from_scene_mat(orig_mat, clean_prefix, emissive_mode=None):
    """
    Extracts 1024x1024 Albedo, Normal, Unity MetallicGlossMap (from ORM), and optional
    selective Emissive map (e.g. cyan screens for tactical desk, amber screens for forge console,
    cockpit/engine glow for starfighter) into Resources/Textures/Hangar/.
    """
    alb_img = nrm_img = orm_img = None
    if orig_mat and orig_mat.use_nodes and orig_mat.node_tree:
        for n in orig_mat.node_tree.nodes:
            if n.type == 'TEX_IMAGE' and n.image:
                nm = n.image.name.lower()
                if 'diffuse' in nm or 'albedo' in nm:
                    alb_img = n.image
                elif 'normal' in nm:
                    nrm_img = n.image
                elif 'orm' in nm:
                    orm_img = n.image

    alb_path = os.path.join(OUT_TEX_DIR, f"{clean_prefix}_albedo.png")
    nrm_path = os.path.join(OUT_TEX_DIR, f"{clean_prefix}_normal.png")
    met_path = os.path.join(OUT_TEX_DIR, f"{clean_prefix}_metallic.png")
    emi_path = os.path.join(OUT_TEX_DIR, f"{clean_prefix}_emissive.png")

    alb_np = None
    if alb_img is not None:
        alb_np = _load_bpy_img_np(alb_img, 1024)
        _save_rgba_png(alb_np, alb_path, alpha=False)

    if nrm_img is not None:
        nrm_np = _load_bpy_img_np(nrm_img, 1024)
        _save_rgba_png(nrm_np, nrm_path, alpha=False)

    if orm_img is not None:
        orm_np = _load_bpy_img_np(orm_img, 1024)
        metal = np.clip(orm_np[:, :, 2], 0.0, 1.0)
        smooth = np.clip(1.0 - orm_np[:, :, 1], 0.0, 1.0)
        _save_met_smooth_png(metal, smooth, met_path)

    has_emi = False
    if alb_np is not None and emissive_mode:
        r, g, b = alb_np[:, :, 0], alb_np[:, :, 1], alb_np[:, :, 2]
        mask = np.zeros_like(r)
        if emissive_mode == "cyan_screens":
            # Bright cyan/teal screens on 18.glb Tactical Desk
            mask = np.clip(((b + g) * 0.5 - r * 1.15 - 0.08) * 5.0, 0.0, 1.0) * np.clip((b - 0.22) * 3.0, 0.0, 1.0)
        elif emissive_mode == "amber_console":
            # Bright orange/amber & cyan indicators on 19.glb Forge Console
            warm = np.clip((r - b * 1.45 - 0.14) * 4.5, 0.0, 1.0) * np.clip((r - 0.42) * 3.5, 0.0, 1.0)
            cool = np.clip((b - r * 1.35 - 0.10) * 4.5, 0.0, 1.0) * np.clip((b - 0.35) * 3.5, 0.0, 1.0)
            mask = np.clip(warm + cool, 0.0, 1.0)
        elif emissive_mode == "starfighter_glow":
            # Cyan thruster/wing lights & canopy accents on 14.glb Starfighter
            mask = np.clip((b - r * 1.35 - 0.10) * 4.5, 0.0, 1.0) * np.clip((g - 0.25) * 3.0, 0.0, 1.0)
        elif emissive_mode == "forge_crucible":
            # Glowing molten orange rim on forja.glb crucible
            mask = np.clip((r - b * 1.5 - 0.18) * 4.0, 0.0, 1.0) * np.clip((r - 0.48) * 3.5, 0.0, 1.0)

        if float(mask.max()) > 0.15:
            emi_np = np.ones_like(alb_np)
            emi_np[:, :, 0] = np.clip(r * mask * 1.35, 0.0, 1.0)
            emi_np[:, :, 1] = np.clip(g * mask * 1.35, 0.0, 1.0)
            emi_np[:, :, 2] = np.clip(b * mask * 1.35, 0.0, 1.0)
            _save_rgba_png(emi_np, emi_path, alpha=False)
            has_emi = True

    emi_strength = 2.6 if emissive_mode in ("cyan_screens", "amber_console") else (2.2 if emissive_mode == "forge_crucible" else 1.8)
    mat = make_pbr_mat(
        clean_prefix,
        base_tex_prefix=clean_prefix,
        metallic=0.55,
        roughness=0.45,
        emission_strength=emi_strength if has_emi else 0.0,
        emissive_tex_path=emi_path if has_emi else None,
    )
    return mat


# ==============================================================================
# BUILD 100% ENCLOSED 360° ARCHITECTURE
# ==============================================================================
def build_360_hangar_architecture(col, mats):
    """Builds every watertight wall, vaulted cavern rock ceiling, portal arch,
    recessed launch skylight, South bulkhead + airlock + mezzanine bridge,
    wrap-around galleries, forge smelter hood, floor dais, and power hoses."""
    created = []
    room_center = Vector((0.0, 0.5, 4.2))

    # --------------------------------------------------------------------------
    # 1. CONTINUOUS PLATED HANGAR FLOOR (Z = 0.0, cleanly bounded to interior)
    # --------------------------------------------------------------------------
    bm = bmesh.new()
    v0 = bm.verts.new((-HALF_W - 0.4, Y_SOUTH - 0.4, 0.0))
    v1 = bm.verts.new(( HALF_W + 0.4, Y_SOUTH - 0.4, 0.0))
    v2 = bm.verts.new(( HALF_W + 0.4, Y_NORTH + 0.4, 0.0))
    v3 = bm.verts.new((-HALF_W - 0.4, Y_NORTH + 0.4, 0.0))
    bm.faces.new((v0, v1, v2, v3))
    # Add subtle thickness slab underneath so there's zero z-fighting / backface leak from outside
    bm_add_box(bm, (0.0, (Y_SOUTH + Y_NORTH) * 0.5, -0.25), (HALF_W * 2 + 1.2, (Y_NORTH - Y_SOUTH) + 1.2, 0.48))
    created.append(create_mesh_obj("Hangar_DeckFloor", bm, mats["floor"], col, uv_tile_m=4.5))

    # --------------------------------------------------------------------------
    # 2. OCTAGONAL FLIGHT SERVICE DAIS (Z = 0.0..0.045m, centered under Starfighter)
    # --------------------------------------------------------------------------
    dais_cx, dais_cy = 0.20, -1.70
    dais_r = 5.55
    bm_dais = bmesh.new()
    bm_trim = bmesh.new()
    bm_glow = bmesh.new()
    # Octagon points
    oct_pts = []
    for i in range(8):
        ang = math.radians(22.5 + i * 45.0)
        oct_pts.append((dais_cx + math.cos(ang) * dais_r, dais_cy + math.sin(ang) * dais_r))
    # Main dais octagonal slab
    bot_vs = [bm_dais.verts.new((x, y, 0.0)) for x, y in oct_pts]
    top_vs = [bm_dais.verts.new((x, y, 0.045)) for x, y in oct_pts]
    bm_dais.faces.new(top_vs)
    for i in range(8):
        j = (i + 1) % 8
        bm_dais.faces.new((bot_vs[i], bot_vs[j], top_vs[j], top_vs[i]))
    created.append(create_mesh_obj("Hangar_FlightDais", bm_dais, mats["floor"], col, uv_tile_m=3.2))

    # Octagonal yellow hazard trim ring + outer floor guide stripes
    for i in range(8):
        j = (i + 1) % 8
        p0 = Vector((oct_pts[i][0], oct_pts[i][1], 0.048))
        p1 = Vector((oct_pts[j][0], oct_pts[j][1], 0.048))
        seg = p1 - p0
        mid = (p0 + p1) * 0.5
        ang = math.atan2(seg.y, seg.x)
        bm_add_box(bm_trim, mid, (seg.length, 0.24, 0.018), (0.0, 0.0, ang))
    # Runway yellow guide tracks leading North to Blast Door & South to Airlock
    for x_lane in (-3.6, 3.6):
        bm_add_box(bm_trim, (x_lane, 9.2, 0.012), (0.28, 11.5, 0.015))
        bm_add_box(bm_trim, (x_lane, -10.8, 0.012), (0.28, 8.2, 0.015))
    created.append(create_mesh_obj("Hangar_FloorHazardTrim", bm_trim, mats["hazard"], col, uv_tile_m=2.0))

    # Glowing Cyan Floor Deck Light Strips (matching concept art!)
    for x_side in (-4.4, 4.4):
        for y_strip in (-11.0, -7.8, 5.2, 9.5, 13.0):
            bm_add_box(bm_glow, (x_side, y_strip, 0.016), (0.14, 1.55, 0.018))
    for i in range(8):
        ang = math.radians(22.5 + i * 45.0)
        p = Vector((dais_cx + math.cos(ang) * (dais_r - 0.55), dais_cy + math.sin(ang) * (dais_r - 0.55), 0.052))
        bm_add_box(bm_glow, p, (0.95, 0.10, 0.016), (0.0, 0.0, ang + math.pi * 0.5))
    created.append(create_mesh_obj("Hangar_FloorCyanStrips", bm_glow, mats["cyan_led"], col, uv_tile_m=1.0))

    # --------------------------------------------------------------------------
    # 3. WATERTIGHT 360° ARMORED LOWER WALLS + VAULTED CARVED CAVERN ROCK CEILING
    # --------------------------------------------------------------------------
    # Lower vertical armored steel walls (East & West, Z=0..5.55m, full length Y_SOUTH..Y_NORTH)
    bm_walls = bmesh.new()
    wall_len = Y_NORTH - Y_SOUTH + 0.8
    wall_mid_y = (Y_SOUTH + Y_NORTH) * 0.5
    # West & East thick armored wall shells (solid boxes so outside AND inside are 100% sealed!)
    bm_add_box(bm_walls, (-HALF_W - 0.35, wall_mid_y, Z_WALL_TOP * 0.5), (0.70, wall_len, Z_WALL_TOP + 0.2))
    bm_add_box(bm_walls, ( HALF_W + 0.35, wall_mid_y, Z_WALL_TOP * 0.5), (0.70, wall_len, Z_WALL_TOP + 0.2))
    # Horizontal reinforced wall dado ledges & base kick-plates along West & East
    for sgn in (-1.0, 1.0):
        bm_add_box(bm_walls, (sgn * (HALF_W - 0.18), wall_mid_y, 0.28), (0.36, wall_len - 0.4, 0.56))
        bm_add_box(bm_walls, (sgn * (HALF_W - 0.14), wall_mid_y, 3.15), (0.28, wall_len - 0.4, 0.32))
        bm_add_box(bm_walls, (sgn * (HALF_W - 0.18), wall_mid_y, Z_WALL_TOP - 0.18), (0.36, wall_len - 0.4, 0.38))

    # NORTH ARMORED BULKHEAD WALL (Y = Y_NORTH, sealing completely from floor to vault peak!)
    # Built as extruded polygon matching arch cross-section so zero corner gap exists
    prof = arch_profile_full(inset=-0.45)  # slightly wider than interior to embed cleanly
    for y_end, thick in ((Y_NORTH, 0.85), (Y_SOUTH - 0.85, 0.85)):
        f_front = [bm_walls.verts.new((x, y_end, z)) for x, z in prof]
        f_back  = [bm_walls.verts.new((x, y_end + thick, z)) for x, z in prof]
        bm_walls.faces.new(f_front)
        bm_walls.faces.new(list(reversed(f_back)))
        n_p = len(prof)
        for i in range(n_p):
            j = (i + 1) % n_p
            bm_walls.faces.new((f_front[i], f_front[j], f_back[j], f_back[i]))

    # North wall architectural relief pilasters & blast-door armored surround lintel
    bm_add_box(bm_walls, (-6.2, Y_NORTH - 0.35, 3.5), (1.1, 0.75, 7.0))
    bm_add_box(bm_walls, ( 8.9, Y_NORTH - 0.35, 3.5), (1.1, 0.75, 7.0))
    bm_add_box(bm_walls, ( 1.8, Y_NORTH - 0.42, 7.15), (13.8, 0.90, 1.35))
    bm_add_box(bm_walls, (-9.2, Y_NORTH - 0.35, 6.2), (6.0, 0.65, 1.0))

    # South wall architectural relief pilasters flanking Airlock & Observation Room
    for x_pil in (-8.5, -3.4, 3.4, 8.5):
        bm_add_box(bm_walls, (x_pil, Y_SOUTH + 0.35, 5.2), (0.95, 0.75, 10.2))
    # Horizontal armored bulkhead girder at Mezzanine & upper window lintel
    bm_add_box(bm_walls, (0.0, Y_SOUTH + 0.40, 3.95), (HALF_W * 2.0, 0.85, 0.75))
    bm_add_box(bm_walls, (0.0, Y_SOUTH + 0.40, 7.75), (HALF_W * 2.0 - 2.0, 0.85, 0.85))
    created.append(create_mesh_obj("Hangar_ArmoredBulkheads", bm_walls, mats["wall"], col, uv_tile_m=4.2))

    # --------------------------------------------------------------------------
    # 4. COMPLETE VAULTED SUBTERRANEAN CAVERN ROCK CEILING + RECESSED LAUNCH HATCH
    # --------------------------------------------------------------------------
    # Build continuous vaulted shell from Z_WALL_TOP up over the ceiling with real 3D rock relief,
    # leaving a clean central recessed skylight coffer bay (X in [-5.1, +5.1], Y in [-7.2, +8.2])
    # capped at Z_SKYLIGHT_TOP = 12.65m by massive closed armored retractable blast-hatch doors!
    bm_rock = bmesh.new()
    rng = np.random.default_rng(4242)

    # Sloped upper vault sides (West & East shoulders + upper arch curves, subdivided for organic rock facets)
    y_steps = 22
    y_coords = np.linspace(Y_SOUTH - 0.4, Y_NORTH + 0.4, y_steps)

    # Vault cross-section segments from West Z_WALL_TOP up to West crown (overlapping skylight collar by 0.25m for 100% watertight seal)
    side_prof_pts = [
        (HALF_W + 0.05, Z_WALL_TOP - 0.15),
        (11.10, 7.50),
        (Z_SHOULDER_X, Z_SHOULDER_Z),
        (7.50, 10.15),
        (Z_CROWN_X - 0.25, Z_CEIL + 0.04),
    ]

    for sgn in (-1.0, 1.0):
        grid = []
        for iy, y in enumerate(y_coords):
            row = []
            for ip, (px, pz) in enumerate(side_prof_pts):
                # Subtle organic subterranean rock displacement on inner points (edges locked to seams!)
                disp = 0.0
                if 0 < ip < len(side_prof_pts) - 1 and 0 < iy < y_steps - 1:
                    disp = float(rng.uniform(-0.34, 0.28))
                x_val = sgn * (px + disp * 0.7)
                z_val = pz + disp * 0.45
                row.append(bm_rock.verts.new((x_val, float(y), z_val)))
            grid.append(row)
        for iy in range(y_steps - 1):
            for ip in range(len(side_prof_pts) - 1):
                v00 = grid[iy][ip]
                v10 = grid[iy + 1][ip]
                v11 = grid[iy + 1][ip + 1]
                v01 = grid[iy][ip + 1]
                if sgn < 0:
                    bm_rock.faces.new((v00, v10, v11, v01))
                else:
                    bm_rock.faces.new((v00, v01, v11, v10))

        # Thick outer rock backup shell (+0.65m outward) so exterior view is also solid rock/armor!
        ogrid = []
        for iy, y in enumerate(y_coords):
            row = []
            for px, pz in side_prof_pts:
                row.append(bm_rock.verts.new((sgn * (px + 0.70), float(y), pz + 0.70)))
            ogrid.append(row)
        for iy in range(y_steps - 1):
            for ip in range(len(side_prof_pts) - 1):
                v00 = ogrid[iy][ip]
                v10 = ogrid[iy + 1][ip]
                v11 = ogrid[iy + 1][ip + 1]
                v01 = ogrid[iy][ip + 1]
                if sgn < 0:
                    bm_rock.faces.new((v00, v01, v11, v10))
                else:
                    bm_rock.faces.new((v00, v10, v11, v01))

    # Flat/slightly domed crown ceiling sections SOUTH of skylight & NORTH of skylight (carved rock)
    SKY_X = Z_CROWN_X
    SKY_Y0, SKY_Y1 = -7.6, 8.6
    for y0, y1 in ((Y_SOUTH - 0.4, SKY_Y0 + 0.15), (SKY_Y1 - 0.15, Y_NORTH + 0.4)):
        nx_c, ny_c = 7, 6
        xs = np.linspace(-SKY_X - 0.35, SKY_X + 0.35, nx_c)
        ys = np.linspace(y0, y1, ny_c)
        cgrid = []
        for iy, y in enumerate(ys):
            row = []
            for ix, x in enumerate(xs):
                disp = float(rng.uniform(-0.22, 0.25)) if (0 < ix < nx_c - 1 and 0 < iy < ny_c - 1) else 0.0
                row.append(bm_rock.verts.new((float(x), float(y), Z_CEIL + disp)))
            cgrid.append(row)
        for iy in range(ny_c - 1):
            for ix in range(nx_c - 1):
                # Face pointing DOWN into Hangar
                bm_rock.faces.new((cgrid[iy][ix], cgrid[iy][ix + 1], cgrid[iy + 1][ix + 1], cgrid[iy + 1][ix]))

    # Recessed Launch-Bay Skylight Shaft Rock Side-Walls (Z_CEIL -> Z_SKYLIGHT_TOP)
    sky_sides = [
        ((-SKY_X, SKY_Y0), (-SKY_X, SKY_Y1)),
        ((-SKY_X, SKY_Y1), ( SKY_X, SKY_Y1)),
        (( SKY_X, SKY_Y1), ( SKY_X, SKY_Y0)),
        (( SKY_X, SKY_Y0), (-SKY_X, SKY_Y0)),
    ]
    for (ax, ay), (bx, by) in sky_sides:
        ns = 8
        row_b = []
        row_m = []
        row_t = []
        for k in range(ns):
            t = k / float(ns - 1)
            px = ax + (bx - ax) * t
            py = ay + (by - ay) * t
            d_mid = float(rng.uniform(-0.22, 0.18)) if (0 < k < ns - 1) else 0.0
            row_b.append(bm_rock.verts.new((px, py, Z_CEIL - 0.08)))
            row_m.append(bm_rock.verts.new((px + d_mid * 0.5, py + d_mid * 0.5, (Z_CEIL + Z_SKYLIGHT_TOP) * 0.5)))
            row_t.append(bm_rock.verts.new((px, py, Z_SKYLIGHT_TOP + 0.08)))
        for k in range(ns - 1):
            bm_rock.faces.new((row_b[k], row_b[k + 1], row_m[k + 1], row_m[k]))
            bm_rock.faces.new((row_m[k], row_m[k + 1], row_t[k + 1], row_t[k]))

    created.append(create_mesh_obj("Hangar_CavernRockVaultCeiling", bm_rock, mats["rock"], col, uv_tile_m=5.0, inward_center=room_center))

    # Closed Armored Retractable Launch-Bay Blast Hatch Doors sealing the top of the Skylight Shaft (Z = 12.65m)!
    bm_hatch = bmesh.new()
    sky_len = SKY_Y1 - SKY_Y0 + 0.6
    sky_mid_y = (SKY_Y0 + SKY_Y1) * 0.5
    # Solid watertight armored ceiling cap covering entire crown + launch hatch (ZERO possibility of sky leak!)
    bm_add_box(bm_hatch, (0.0, wall_mid_y, Z_SKYLIGHT_TOP + 0.45), (HALF_W * 2.0 + 1.5, wall_len + 0.8, 0.65))
    # Twin massive closed launch hatch blast doors recessed at Z_SKYLIGHT_TOP
    bm_add_box(bm_hatch, (-SKY_X * 0.5 - 0.05, sky_mid_y, Z_SKYLIGHT_TOP), (SKY_X - 0.12, sky_len, 0.35))
    bm_add_box(bm_hatch, ( SKY_X * 0.5 + 0.05, sky_mid_y, Z_SKYLIGHT_TOP), (SKY_X - 0.12, sky_len, 0.35))
    # Transverse reinforcing ribs across the closed launch hatch doors
    for y_hr in np.linspace(SKY_Y0 + 1.2, SKY_Y1 - 1.2, 6):
        bm_add_box(bm_hatch, (0.0, float(y_hr), Z_SKYLIGHT_TOP - 0.24), (SKY_X * 2.0 - 0.2, 0.42, 0.30))
    # Central locking seam beam + heavy wide armored skylight collar frame at Z_CEIL (overlapping rock cleanly)
    bm_add_box(bm_hatch, (0.0, sky_mid_y, Z_SKYLIGHT_TOP - 0.26), (0.48, sky_len, 0.34))
    bm_add_box(bm_hatch, (-SKY_X, sky_mid_y, Z_CEIL - 0.10), (0.95, sky_len + 0.8, 0.62))
    bm_add_box(bm_hatch, ( SKY_X, sky_mid_y, Z_CEIL - 0.10), (0.95, sky_len + 0.8, 0.62))
    bm_add_box(bm_hatch, (0.0, SKY_Y0, Z_CEIL - 0.10), (SKY_X * 2.0 + 1.4, 0.95, 0.62))
    bm_add_box(bm_hatch, (0.0, SKY_Y1, Z_CEIL - 0.10), (SKY_X * 2.0 + 1.4, 0.95, 0.62))
    created.append(create_mesh_obj("Hangar_CeilingLaunchHatch", bm_hatch, mats["wall"], col, uv_tile_m=3.8))

    # Perimeter Cool Daylight/Cyan Skylight LED Glow Strips inside Launch Hatch Coffer
    bm_sky_led = bmesh.new()
    bm_add_box(bm_sky_led, (-SKY_X + 0.22, sky_mid_y, Z_SKYLIGHT_TOP - 0.42), (0.16, sky_len - 1.0, 0.16))
    bm_add_box(bm_sky_led, ( SKY_X - 0.22, sky_mid_y, Z_SKYLIGHT_TOP - 0.42), (0.16, sky_len - 1.0, 0.16))
    bm_add_box(bm_sky_led, (0.0, SKY_Y0 + 0.22, Z_SKYLIGHT_TOP - 0.42), (SKY_X * 2.0 - 1.0, 0.16, 0.16))
    bm_add_box(bm_sky_led, (0.0, SKY_Y1 - 0.22, Z_SKYLIGHT_TOP - 0.42), (SKY_X * 2.0 - 1.0, 0.16, 0.16))
    created.append(create_mesh_obj("Hangar_SkylightGlowStrips", bm_sky_led, mats["warm_white_led"], col, uv_tile_m=1.0))

    # --------------------------------------------------------------------------
    # 5. 7 MASSIVE TRANSVERSE PORTAL ARCHES + LONGITUDINAL CRANE TRUSSES + PIPES
    # --------------------------------------------------------------------------
    bm_ribs = bmesh.new()
    bm_bay_led = bmesh.new()

    arch_ys = [-14.8, -10.3, -5.6, -0.9, 3.8, 8.6, 13.4]
    arch_pts_outer = arch_profile_full(inset=0.02)
    arch_pts_inner = arch_profile_full(inset=0.92)
    n_ap = len(arch_pts_outer)

    for ay in arch_ys:
        # Build bold chamfered I-beam portal arch extruded along Y (width 0.85m flange, 0.48m web)
        half_w_y = 0.42
        for seg_i in range(n_ap - 1):
            p0o = Vector((arch_pts_outer[seg_i][0], ay, arch_pts_outer[seg_i][1]))
            p1o = Vector((arch_pts_outer[seg_i + 1][0], ay, arch_pts_outer[seg_i + 1][1]))
            p0i = Vector((arch_pts_inner[seg_i][0], ay, arch_pts_inner[seg_i][1]))
            p1i = Vector((arch_pts_inner[seg_i + 1][0], ay, arch_pts_inner[seg_i + 1][1]))
            # Skip spanning straight across the central launch skylight shaft so skylight stays dramatic!
            mid_x = abs((p0i.x + p1i.x) * 0.5)
            mid_z = (p0i.z + p1i.z) * 0.5
            if SKY_Y0 + 0.3 < ay < SKY_Y1 - 0.3 and mid_z > Z_CEIL - 1.2 and mid_x < SKY_X - 0.2:
                continue

            # Solid rectangular arch segment quad prism
            quad_f = [
                bm_ribs.verts.new(p0o + Vector((0, -half_w_y, 0))),
                bm_ribs.verts.new(p1o + Vector((0, -half_w_y, 0))),
                bm_ribs.verts.new(p1i + Vector((0, -half_w_y, 0))),
                bm_ribs.verts.new(p0i + Vector((0, -half_w_y, 0))),
            ]
            quad_b = [
                bm_ribs.verts.new(p0o + Vector((0,  half_w_y, 0))),
                bm_ribs.verts.new(p1o + Vector((0,  half_w_y, 0))),
                bm_ribs.verts.new(p1i + Vector((0,  half_w_y, 0))),
                bm_ribs.verts.new(p0i + Vector((0,  half_w_y, 0))),
            ]
            bm_ribs.faces.new(quad_f)
            bm_ribs.faces.new(list(reversed(quad_b)))
            for k in range(4):
                kn = (k + 1) % 4
                bm_ribs.faces.new((quad_f[k], quad_f[kn], quad_b[kn], quad_b[k]))

        # Vertical base armored column plinths on West & East floor
        for sgn in (-1.0, 1.0):
            bm_add_box(bm_ribs, (sgn * (HALF_W - 0.52), ay, 0.55), (1.10, 1.15, 1.10))
            # Shoulder gusset + Industrial LED bay light housing under each arch shoulder!
            bm_add_box(bm_ribs, (sgn * (HALF_W - 0.72), ay, 5.45), (0.65, 1.05, 0.28))
            bm_add_box(bm_bay_led, (sgn * (HALF_W - 0.78), ay, 5.28), (0.34, 0.90, 0.08))
            # Upper ceiling cove light bar
            bm_add_box(bm_bay_led, (sgn * 8.6, ay, 8.85), (0.30, 0.85, 0.08))

    # Longitudinal Overhead Steel Crane Rail Trusses running FULL LENGTH (Y_SOUTH -> Y_NORTH)
    # Calibrated cleanly to carry 16.glb (Yellow Gantry Crane: X=[-1.83, +4.23], Z_top=7.62m!)
    for rail_x in (-5.25, 5.25):
        # Upper and lower steel box chords of overhead truss
        bm_add_box(bm_ribs, (rail_x, wall_mid_y, 8.55), (0.45, wall_len - 0.6, 0.32))
        bm_add_box(bm_ribs, (rail_x, wall_mid_y, 7.68), (0.50, wall_len - 0.6, 0.28))
        # Truss vertical posts & diagonal cross-bracing
        n_truss = 18
        ys_t = np.linspace(Y_SOUTH + 0.8, Y_NORTH - 0.8, n_truss)
        for ti in range(n_truss):
            bm_add_box(bm_ribs, (rail_x, float(ys_t[ti]), 8.12), (0.22, 0.16, 0.88))
            if ti < n_truss - 1:
                pA = (rail_x, float(ys_t[ti]), 7.72)
                pB = (rail_x, float(ys_t[ti + 1]), 8.50)
                bm_add_cyl(bm_ribs, pA, pB, 0.075, segs=6)
        # Vertical steel hanger struts tying the crane rail up into the ceiling crown
        for ay in arch_ys:
            bm_add_box(bm_ribs, (rail_x, ay, 9.72), (0.34, 0.34, 2.35))

    # Heavy Transverse Crane Bridge Carrier Girder right above 16.glb (Y = 2.68m, Z = 7.72m)
    # so the Yellow Gantry Crane is 100% physically mounted to the twin overhead rails!
    bm_add_box(bm_ribs, (0.0, 2.68, 7.72), (10.90, 0.55, 0.38))

    # Heavy Industrial Conduit Pipes & Ventilation Ducts running along both upper shoulders (matching concept art!)
    for sgn in (-1.0, 1.0):
        for r_pipe, px, pz in [
            (0.28, HALF_W - 0.55, 6.25),
            (0.22, HALF_W - 1.05, 6.90),
            (0.18, HALF_W - 1.55, 7.55),
        ]:
            bm_add_cyl(bm_ribs, (sgn * px, Y_SOUTH + 0.3, pz), (sgn * px, Y_NORTH - 0.3, pz), r_pipe, segs=10)

    created.append(create_mesh_obj("Hangar_PortalArchesAndTrusses", bm_ribs, mats["steel_rib"], col, uv_tile_m=3.2))
    created.append(create_mesh_obj("Hangar_BayLightsEmissive", bm_bay_led, mats["warm_white_led"], col, uv_tile_m=1.0))

    # --------------------------------------------------------------------------
    # 6. CONTINUOUS 360° WRAP-AROUND CATWALK GALLERIES & SOUTH MEZZANINE BRIDGE
    # --------------------------------------------------------------------------
    bm_cat = bmesh.new()
    bm_rail = bmesh.new()

    def add_catwalk_section(x0, x1, y0, y1, rail_edges):
        cx, cy = (x0 + x1) * 0.5, (y0 + y1) * 0.5
        sx, sy = abs(x1 - x0), abs(y1 - y0)
        # Deck plate + fascia apron
        bm_add_box(bm_cat, (cx, cy, Z_CATWALK), (sx, sy, 0.22))
        # Structural steel I-beam stringer below
        bm_add_box(bm_cat, (cx, cy, Z_CATWALK - 0.24), (sx - 0.15, sy - 0.15, 0.26))

        # Safety railings along exposed edges (top rail Z+1.05m, mid rail Z+0.55m, toe kick Z+0.16m, posts every 1.8m)
        for edge in rail_edges:
            if edge == "west":
                p0, p1 = Vector((x0 + 0.08, y0, Z_CATWALK + 0.11)), Vector((x0 + 0.08, y1, Z_CATWALK + 0.11))
            elif edge == "east":
                p0, p1 = Vector((x1 - 0.08, y0, Z_CATWALK + 0.11)), Vector((x1 - 0.08, y1, Z_CATWALK + 0.11))
            elif edge == "north":
                p0, p1 = Vector((x0, y1 - 0.08, Z_CATWALK + 0.11)), Vector((x1, y1 - 0.08, Z_CATWALK + 0.11))
            else:  # south
                p0, p1 = Vector((x0, y0 + 0.08, Z_CATWALK + 0.11)), Vector((x1, y0 + 0.08, Z_CATWALK + 0.11))
            seg = p1 - p0
            L = seg.length
            ang = math.atan2(seg.y, seg.x)
            mid = (p0 + p1) * 0.5
            # Top & middle tubular rails + toe board
            bm_add_box(bm_rail, mid + Vector((0, 0, 1.02)), (L, 0.07, 0.07), (0, 0, ang))
            bm_add_box(bm_rail, mid + Vector((0, 0, 0.54)), (L, 0.055, 0.055), (0, 0, ang))
            bm_add_box(bm_rail, mid + Vector((0, 0, 0.10)), (L, 0.05, 0.16), (0, 0, ang))
            n_posts = max(2, int(L / 1.85) + 1)
            for k in range(n_posts):
                t = k / float(n_posts - 1)
                pp = p0.lerp(p1, t)
                bm_add_box(bm_rail, pp + Vector((0, 0, 0.52)), (0.07, 0.07, 1.04))

    # East Gallery (continuous from South Mezzanine all the way toward North Blast Door!)
    add_catwalk_section(9.35, HALF_W - 0.05, Y_SOUTH + 2.8, 14.5, ["west", "north"])
    # South Mezzanine Bridge (connects East & West across the entire South Bulkhead!)
    add_catwalk_section(-HALF_W + 0.05, HALF_W - 0.05, Y_SOUTH + 0.25, Y_SOUTH + 2.85, ["north"])
    # West South-West Gallery (runs from South Mezzanine up to the Forge Alcove)
    add_catwalk_section(-HALF_W + 0.05, -9.35, Y_SOUTH + 2.8, -5.2, ["east", "north"])
    # West North-West Gallery (runs behind the Forge/Robot Arms into the NW corner, matching concept art!)
    add_catwalk_section(-HALF_W + 0.05, -6.2, 7.6, Y_NORTH - 0.25, ["east", "south"])

    # Heavy Diagonal Support Brackets & Columns under Galleries & South Mezzanine
    for y_sup in (-10.2, -5.6, -0.9, 3.8, 8.6, 13.4):
        bm_add_cyl(bm_cat, (HALF_W - 0.2, y_sup, 1.45), (9.55, y_sup, Z_CATWALK - 0.15), 0.14, segs=8)
    for x_sup in (-9.2, -4.2, 4.2, 9.2):
        # Vertical support columns under South Mezzanine (leaving wide clear entry for South Airlock at X in [-3.4, +3.4]!)
        bm_add_box(bm_cat, (x_sup, Y_SOUTH + 2.55, Z_CATWALK * 0.5), (0.34, 0.34, Z_CATWALK))
    for x_nw in (-10.8, -6.6):
        bm_add_box(bm_cat, (x_nw, 7.85, Z_CATWALK * 0.5), (0.32, 0.32, Z_CATWALK))

    created.append(create_mesh_obj("Hangar_CatwalkGalleries", bm_cat, mats["steel_rib"], col, uv_tile_m=3.0))
    created.append(create_mesh_obj("Hangar_SafetyRailings", bm_rail, mats["ochre_paint"], col, uv_tile_m=2.0))

    # --------------------------------------------------------------------------
    # 7. SOUTH ARMORED ENTRY AIRLOCK / QUANTUM ELEVATOR DOOR + OBSERVATION WINDOW
    # --------------------------------------------------------------------------
    bm_air_frame = bmesh.new()
    bm_air_door = bmesh.new()
    bm_air_haz = bmesh.new()
    bm_air_led = bmesh.new()
    bm_obs_glass = bmesh.new()

    ay_s = Y_SOUTH + 0.55
    # Heavy chamfered outer portal surround (X in [-2.85, +2.85], Z in [0, 3.85m])
    bm_add_box(bm_air_frame, (-2.65, ay_s, 1.90), (0.65, 0.85, 3.80))
    bm_add_box(bm_air_frame, ( 2.65, ay_s, 1.90), (0.65, 0.85, 3.80))
    bm_add_box(bm_air_frame, ( 0.00, ay_s, 3.65), (5.95, 0.90, 0.55))
    # Hazard stripe threshold & corner trim
    bm_add_box(bm_air_haz, (-2.28, ay_s + 0.38, 1.80), (0.18, 0.14, 3.30))
    bm_add_box(bm_air_haz, ( 2.28, ay_s + 0.38, 1.80), (0.18, 0.14, 3.30))
    bm_add_box(bm_air_haz, ( 0.00, ay_s + 0.45, 0.03), (4.80, 0.85, 0.06))
    # Twin recessed armored blast airlock leaves with central locking seam & X-bracing relief
    bm_add_box(bm_air_door, (-1.08, ay_s - 0.18, 1.72), (2.10, 0.28, 3.36))
    bm_add_box(bm_air_door, ( 1.08, ay_s - 0.18, 1.72), (2.10, 0.28, 3.36))
    bm_add_box(bm_air_frame, (0.00, ay_s - 0.02, 1.72), (0.14, 0.16, 3.34))
    for sx in (-1.08, 1.08):
        bm_add_box(bm_air_frame, (sx, ay_s - 0.01, 2.55), (1.65, 0.10, 0.22))
        bm_add_box(bm_air_frame, (sx, ay_s - 0.01, 0.90), (1.65, 0.10, 0.22))
    # Side access keypad pedestal (East of Airlock door)
    bm_add_box(bm_air_frame, (3.25, ay_s + 0.55, 0.65), (0.48, 0.44, 1.30))
    bm_add_box(bm_air_led,   (3.25, ay_s + 0.78, 1.08), (0.34, 0.06, 0.36))
    # Vertical cyan entry status LED strips + overhead airlock beacon bar
    bm_add_box(bm_air_led, (-2.65, ay_s + 0.45, 1.90), (0.10, 0.08, 2.80))
    bm_add_box(bm_air_led, ( 2.65, ay_s + 0.45, 1.90), (0.10, 0.08, 2.80))
    bm_add_box(bm_air_led, ( 0.00, ay_s + 0.48, 3.65), (2.60, 0.08, 0.18))

    # UPPER SOUTH FLIGHT CONTROL OBSERVATION WINDOW (Z = 4.65..7.30m, X = -5.8..+5.8m)
    bm_add_box(bm_air_frame, ( 0.0, ay_s, 4.55), (12.2, 0.85, 0.35))
    bm_add_box(bm_air_frame, ( 0.0, ay_s, 7.35), (12.2, 0.85, 0.38))
    for xm in (-5.9, -2.95, 0.0, 2.95, 5.9):
        bm_add_box(bm_air_frame, (xm, ay_s + 0.08, 5.95), (0.34, 0.70, 2.95))
    # Illuminated Observation Glass Panel recessed cleanly inside the frame
    bm_add_box(bm_obs_glass, (0.0, ay_s - 0.12, 5.95), (11.5, 0.14, 2.55))

    # Vertical Industrial Coolant / Fuel Storage Tanks flanking South corners (rich 360° storytelling!)
    for tx, ty in [(-10.5, Y_SOUTH + 1.8), (-9.1, Y_SOUTH + 1.8), (9.2, Y_SOUTH + 1.8), (10.6, Y_SOUTH + 1.8)]:
        bm_add_cyl(bm_air_frame, (tx, ty, 0.0), (tx, ty, 2.85), 0.56, 0.56, segs=14)
        bm_add_cyl(bm_air_frame, (tx, ty, 2.85), (tx, ty, 3.15), 0.56, 0.25, segs=14)
        bm_add_box(bm_air_haz,   (tx, ty + 0.54, 1.65), (0.45, 0.08, 0.30))

    created.append(create_mesh_obj("Hangar_SouthAirlockFrameAndTanks", bm_air_frame, mats["steel_rib"], col, uv_tile_m=2.8))
    created.append(create_mesh_obj("Hangar_SouthAirlockDoors", bm_air_door, mats["wall"], col, uv_tile_m=2.5))
    created.append(create_mesh_obj("Hangar_SouthAirlockHazard", bm_air_haz, mats["hazard"], col, uv_tile_m=1.8))
    created.append(create_mesh_obj("Hangar_SouthAirlockCyanLeds", bm_air_led, mats["cyan_led"], col, uv_tile_m=1.0))
    created.append(create_mesh_obj("Hangar_SouthObservationGlass", bm_obs_glass, mats["obs_glass"], col, uv_tile_m=5.5))

    # --------------------------------------------------------------------------
    # 8. WEST MOLTEN FORGE OVERHEAD SMELTER HOOD, CHIMNEY & MOLTEN POUR COLUMN
    #    (Matches concept art: heavy armored smelter drum pouring liquid metal
    #     straight into the cleaned `forja.glb` crucible!)
    # --------------------------------------------------------------------------
    forge_cx, forge_cy = -8.94, 0.88

    bm_hood = bmesh.new()
    bm_molten = bmesh.new()
    # Overhead heavy industrial smelter furnace drum (Z = 4.5..7.6m) with vertical cast-iron buttress ribs
    bm_add_cyl(bm_hood, (forge_cx, forge_cy, 4.70), (forge_cx, forge_cy, 5.20), 1.32, 1.72, segs=16)
    bm_add_cyl(bm_hood, (forge_cx, forge_cy, 5.20), (forge_cx, forge_cy, 7.60), 1.72, 1.72, segs=16)
    bm_add_cyl(bm_hood, (forge_cx, forge_cy, 7.60), (forge_cx, forge_cy, 8.35), 1.72, 1.15, segs=16)
    bm_add_cyl(bm_hood, (forge_cx, forge_cy, 8.35), (forge_cx, forge_cy, 11.05), 1.05, 1.05, segs=14)
    for zb in (5.35, 6.45, 7.45):
        bm_add_cyl(bm_hood, (forge_cx, forge_cy, zb - 0.13), (forge_cx, forge_cy, zb + 0.13), 1.88, 1.88, segs=16)
    # 8 vertical heavy industrial stiffening fins around the smelter drum
    for k in range(8):
        ang = k * (math.pi * 0.25)
        rx = forge_cx + math.cos(ang) * 1.78
        ry = forge_cy + math.sin(ang) * 1.78
        bm_add_box(bm_hood, (rx, ry, 6.40), (0.32, 0.22, 2.55), (0.0, 0.0, ang))
    # Side vertical exhaust/hydraulic feed pipes flanking the smelter drum
    for dy_p in (-1.95, 1.95):
        bm_add_cyl(bm_hood, (forge_cx - 0.85, forge_cy + dy_p, 4.55), (forge_cx - 0.85, forge_cy + dy_p, 9.60), 0.24, 0.24, segs=10)
    # Heavy horizontal support struts bracing smelter drum back to West wall (X = -12.35)
    for dy in (-1.35, 1.35):
        for zb in (5.6, 7.2):
            bm_add_box(bm_hood, (-10.8, forge_cy + dy, zb), (3.2, 0.36, 0.36))
    # Armored Molten Pouring Nozzle lip
    bm_add_cyl(bm_hood, (forge_cx, forge_cy, 4.32), (forge_cx, forge_cy, 4.74), 0.44, 0.82, segs=14)

    # Blazing Molten Metal Pool inside Crucible Basin (Z = 0.96m) + Organic Tapered Molten Pour Stream
    bm_add_cyl(bm_molten, (forge_cx, forge_cy, 0.86), (forge_cx, forge_cy, 1.02), 1.12, 1.16, segs=18)
    pour_z = [0.98, 1.35, 1.95, 2.65, 3.45, 4.05, 4.42]
    pour_r = [0.40, 0.22, 0.16, 0.18, 0.15, 0.19, 0.26]
    for pi in range(len(pour_z) - 1):
        bm_add_cyl(bm_molten, (forge_cx, forge_cy, pour_z[pi]), (forge_cx, forge_cy, pour_z[pi + 1]), pour_r[pi], pour_r[pi + 1], segs=14)

    created.append(create_mesh_obj("Hangar_ForgeSmelterHood", bm_hood, mats["steel_rib"], col, uv_tile_m=3.0))
    created.append(create_mesh_obj("Hangar_ForgeMoltenMetal", bm_molten, mats["molten"], col, uv_tile_m=1.8))

    # --------------------------------------------------------------------------
    # 9. 3D CURVED UMBILICAL POWER HOSES (Power Cart -> Starfighter -> Floor)
    # --------------------------------------------------------------------------
    bm_hose = bmesh.new()
    # Power Cart center ~ (3.5, -5.9, 0.45), Starfighter side belly ~ (1.4, -2.2, 0.85)
    hose1 = [
        (3.10, -5.60, 0.45), (2.55, -5.20, 0.08), (1.90, -4.45, 0.07),
        (1.45, -3.50, 0.14), (1.25, -2.55, 0.58), (1.10, -2.05, 0.95)
    ]
    hose2 = [
        (3.35, -5.35, 0.40), (2.95, -4.60, 0.08), (2.30, -3.65, 0.07),
        (1.80, -2.85, 0.16), (1.55, -2.15, 0.62), (1.30, -1.75, 0.92)
    ]
    # West floor power umbilical from Forge Console area -> Starfighter port belly
    hose3 = [
        (-6.60, -3.60, 0.22), (-5.50, -3.95, 0.07), (-3.80, -3.80, 0.07),
        (-2.20, -3.10, 0.09), (-1.40, -2.35, 0.55), (-1.15, -1.90, 0.92)
    ]
    # Overhead curved power cables draping along ceiling gantry trusses
    cable_ceil1 = [(-5.1, -6.0, 8.4), (-3.6, -3.5, 7.6), (-1.2, -1.2, 7.8), (1.5, 1.4, 7.7), (5.1, 3.8, 8.4)]
    cable_ceil2 = [(-5.1,  3.8, 8.4), (-2.2,  5.5, 7.5), ( 1.8, 6.2, 7.6), (5.1, 8.6, 8.4)]

    bm_add_tube_curve(bm_hose, hose1, radius=0.072, segs=8)
    bm_add_tube_curve(bm_hose, hose2, radius=0.062, segs=8)
    bm_add_tube_curve(bm_hose, hose3, radius=0.068, segs=8)
    bm_add_tube_curve(bm_hose, cable_ceil1, radius=0.055, segs=6)
    bm_add_tube_curve(bm_hose, cable_ceil2, radius=0.055, segs=6)
    created.append(create_mesh_obj("Hangar_PowerHosesAndCables", bm_hose, mats["hose_rubber"], col, uv_tile_m=2.0))

    # --------------------------------------------------------------------------
    # 10. NORTH BLAST DOOR WARNING BEACONS (Amber glow above massive door)
    # --------------------------------------------------------------------------
    bm_warn = bmesh.new()
    bm_add_box(bm_warn, (-2.8, Y_NORTH - 0.88, 6.85), (0.85, 0.14, 0.22))
    bm_add_box(bm_warn, ( 6.5, Y_NORTH - 0.88, 6.85), (0.85, 0.14, 0.22))
    bm_add_box(bm_warn, ( 1.8, Y_NORTH - 0.88, 6.85), (1.60, 0.14, 0.22))
    created.append(create_mesh_obj("Hangar_NorthDoorAmberBeacons", bm_warn, mats["amber_led"], col, uv_tile_m=1.0))

    return created


# ==============================================================================
# CLEAN & ALIGN ORIGINAL HERO PROPS + CRATES FROM scene.blend
# ==============================================================================
def clean_forja_crucible_remove_smoke(obj):
    """
    Removes the opaque beige clay-smoke lump (Z > 1.04m in final human scale) from forja.glb,
    keeping 100% of the detailed cast-iron octagonal crucible base & rim intact!
    """
    me = obj.data
    bm = bmesh.new()
    bm.from_mesh(me)
    mw = obj.matrix_world
    # Delete faces whose average world Z > 1.03m (leaving the crucible base & rim Z in [0..1.03m]!)
    del_faces = [f for f in bm.faces if (mw @ f.calc_center_median()).z > 1.03]
    if del_faces:
        bmesh.ops.delete(bm, geom=del_faces, context='FACES')
    # Clean any isolated loose vertices
    loose_v = [v for v in bm.verts if not v.link_faces]
    if loose_v:
        bmesh.ops.delete(bm, geom=loose_v, context='VERTS')
    bm.to_mesh(me)
    bm.free()
    me.update()
    print(f"  [FORJA_CLEAN] Removed {len(del_faces)} opaque clay-smoke faces; remaining crucible polys={len(me.polygons)}")


def add_empty(name, pos, rot_z_deg=0.0, col=None):
    e = bpy.data.objects.new(name, None)
    e.rotation_mode = 'XYZ'
    e.location = Vector(pos)
    e.rotation_euler = (0.0, 0.0, math.radians(rot_z_deg))
    (col or bpy.context.scene.collection).objects.link(e)
    return e


def export_standalone_prop(obj, out_fbx_path):
    """Exports a single hero prop grounded at (0, 0, 0) in true human scale for modular reuse."""
    dup = obj.copy()
    dup.data = obj.data.copy()
    bpy.context.scene.collection.objects.link(dup)

    # Bake current world transform into mesh, then center XY and ground min Z at 0.0
    mw = dup.matrix_world.copy()
    dup.parent = None
    dup.matrix_world = Matrix.Identity(4)
    dup.data.transform(mw)
    vs = [v.co for v in dup.data.vertices]
    cx = (min(v.x for v in vs) + max(v.x for v in vs)) * 0.5
    cy = (min(v.y for v in vs) + max(v.y for v in vs)) * 0.5
    zmin = min(v.z for v in vs)
    dup.data.transform(Matrix.Translation(Vector((-cx, -cy, -zmin))))
    dup.data.update()

    bpy.ops.object.select_all(action='DESELECT')
    dup.select_set(True)
    bpy.context.view_layer.objects.active = dup
    bpy.ops.export_scene.fbx(
        filepath=out_fbx_path,
        use_selection=True,
        object_types={'MESH'},
        bake_space_transform=True,
        apply_scale_options='FBX_SCALE_ALL',
        mesh_smooth_type='FACE',
        add_leaf_bones=False,
        path_mode='STRIP',
        embed_textures=False,
    )
    sz_kb = os.path.getsize(out_fbx_path) / 1024.0
    print(f"  [PROP_FBX] {os.path.basename(out_fbx_path):32s} ({sz_kb:6.1f} KB)")
    me_ref = dup.data
    bpy.data.objects.remove(dup, do_unlink=True)
    bpy.data.meshes.remove(me_ref, do_unlink=True)


# ==============================================================================
# MAIN PIPELINE
# ==============================================================================
def main():
    skip_tex = "--skip-tex" in sys.argv
    if not skip_tex:
        generate_hangar_pbr_textures()
    else:
        print("\n=== SKIPPING PROCEDURAL TEXTURE GEN (--skip-tex: reusing existing 1024px PBR maps) ===")

    print("\n=== LOADING PARTIAL HANGAR MAP (scene.blend) ===")
    bpy.ops.wm.open_mainfile(filepath=SRC_BLEND)

    # Identify all 8 real 3D Hero Props + 13 Crate assemblies we want to preserve
    HERO_SPECS = {
        "0000__Mesh": ("Hangar_BlastDoor_20",      "hangar_prop_blast_door",    None,              "hangar_blast_door.fbx"),
        "0001__Mesh": ("Hangar_ForgeConsole_19",   "hangar_prop_forge_console", "amber_console",   "hangar_forge_console.fbx"),
        "0002__Mesh": ("Hangar_TacticalDesk_18",   "hangar_prop_tactical_desk", "cyan_screens",    "hangar_tactical_desk.fbx"),
        "0003__Mesh": ("Hangar_PowerCart_17",      "hangar_prop_power_cart",    None,              "hangar_power_cart.fbx"),
        "0005__Mesh": ("Hangar_GantryCrane_16",    "hangar_prop_gantry_crane",  None,              "hangar_gantry_crane.fbx"),
        "0006__Mesh": ("Hangar_RobotArms_15",      "hangar_prop_robot_arms",    None,              "hangar_robot_arms.fbx"),
        "0007__Mesh": ("Hangar_Starfighter_14",    "hangar_prop_starfighter",   "starfighter_glow","hangar_starfighter_light.fbx"),
        "Mesh":       ("Hangar_ShipForgeCrucible", "hangar_prop_ship_forge",    "forge_crucible",  "hangar_ship_forge.fbx"),
    }

    CRATE_PREFIXES = (
        "Munitions locker", "Recessed seal", "Worn steel corners",
        "Faded serial", "Inspection enamel"
    )

    # Extract 1024px PBR textures for all 8 Hero Props BEFORE deleting broken old shell
    print("\n=== LOADING / EXTRACTING 8 HERO PROP PBR TEXTURES (1024px) ===")
    hero_objs = {}
    hero_mats = {}
    for orig_name, (clean_name, mat_prefix, emi_mode, _) in HERO_SPECS.items():
        obj = bpy.data.objects.get(orig_name)
        if obj is None:
            print(f"  [WARN] Missing expected hero mesh: {orig_name}")
            continue
        if skip_tex and os.path.exists(os.path.join(OUT_TEX_DIR, f"{mat_prefix}_albedo.png")):
            emi_p = os.path.join(OUT_TEX_DIR, f"{mat_prefix}_emissive.png")
            has_emi = os.path.exists(emi_p)
            emi_strength = 2.6 if emi_mode in ("cyan_screens", "amber_console") else (2.2 if emi_mode == "forge_crucible" else 1.8)
            new_mat = make_pbr_mat(
                mat_prefix, base_tex_prefix=mat_prefix, metallic=0.55, roughness=0.45,
                emission_strength=emi_strength if has_emi else 0.0,
                emissive_tex_path=emi_p if has_emi else None,
            )
        else:
            orig_mat = obj.material_slots[0].material if obj.material_slots else None
            new_mat = extract_prop_pbr_from_scene_mat(orig_mat, mat_prefix, emissive_mode=emi_mode)
        hero_objs[orig_name] = obj
        hero_mats[orig_name] = new_mat
        print(f"  [PROP_TEX] {clean_name:26s} -> {mat_prefix} (emissive={bool(new_mat['pd_emissive'])})")

    # Collect crate meshes
    crate_objs = [o for o in bpy.data.objects if o.type == 'MESH' and o.name.startswith(CRATE_PREFIXES)]
    print(f"  [CRATES] Found {len(crate_objs)} crate sub-meshes to consolidate into clean shared PBR materials.")

    # Delete ALL broken/incomplete/smeared WorldGen shell objects, old lights, old camera, empties
    keep_set = set(hero_objs.values()) | set(crate_objs)
    for o in list(bpy.data.objects):
        if o not in keep_set:
            bpy.data.objects.remove(o, do_unlink=True)

    # Unparent kept objects while preserving world transforms, then apply exact +18° align + 2.45x human scale
    R_align = Matrix.Rotation(math.radians(ALIGN_ROT_DEG), 4, 'Z')
    T_shift = Matrix.Translation(Vector((-RAW_CENTER_X, 0.0, -RAW_FLOOR_Z)))
    S_human = Matrix.Diagonal((HUMAN_SCALE, HUMAN_SCALE, HUMAN_SCALE, 1.0))
    M_WORLD_FIX = S_human @ T_shift @ R_align

    for o in list(keep_set):
        mw = o.matrix_world.copy()
        o.parent = None
        o.rotation_mode = 'XYZ'
        o.matrix_world = M_WORLD_FIX @ mw

    bpy.context.view_layer.update()
    bpy.ops.object.select_all(action='DESELECT')
    for o in list(keep_set):
        o.select_set(True)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    bpy.context.view_layer.update()

    # Reassign clean extracted PBR materials to hero props and clean up UV0
    for orig_name, obj in hero_objs.items():
        clean_name = HERO_SPECS[orig_name][0]
        obj.name = clean_name
        obj.data.name = f"{clean_name}_Mesh"
        obj.data.materials.clear()
        obj.data.materials.append(hero_mats[orig_name])
        if obj.data.uv_layers:
            obj.data.uv_layers[0].name = "UVMap"
            while len(obj.data.uv_layers) > 1:
                obj.data.uv_layers.remove(obj.data.uv_layers[1])
            obj.data.uv_layers[0].active_render = True
        # Ensure blast door, consoles, cart, arms sit dead-flush on Z = 0.0
        if orig_name in ("0000__Mesh", "0001__Mesh", "0002__Mesh", "0003__Mesh", "0006__Mesh"):
            zmin = min(v.co.z for v in obj.data.vertices)
            if abs(zmin) > 0.002:
                obj.data.transform(Matrix.Translation(Vector((0.0, 0.0, -zmin))))
        elif orig_name == "0007__Mesh":
            # Seat Starfighter landing gear cleanly on Octagonal Dais top (Z = 0.045m)
            zmin = min(v.co.z for v in obj.data.vertices)
            obj.data.transform(Matrix.Translation(Vector((0.0, 0.0, 0.045 - zmin))))
        elif orig_name == "Mesh":
            # Ground Forge Crucible at Z = 0.0 and strip solid clay smoke blob!
            zmin = min(v.co.z for v in obj.data.vertices)
            obj.data.transform(Matrix.Translation(Vector((0.0, 0.0, -zmin))))
            clean_forja_crucible_remove_smoke(obj)

    # Build clean architectural & shared crate PBR materials
    col = bpy.context.scene.collection
    mats = {
        "wall":          make_pbr_mat("Hangar_ArmoredWall_PBR",   "hangar_armored_wall",  metallic=0.72, roughness=0.50),
        "rock":          make_pbr_mat("Hangar_CavernRock_PBR",    "hangar_cavern_rock",   metallic=0.05, roughness=0.82),
        "floor":         make_pbr_mat("Hangar_DeckFloor_PBR",     "hangar_deck_floor",    metallic=0.65, roughness=0.48),
        "steel_rib":     make_pbr_mat("Hangar_SteelRib_PBR",      "hangar_steel_rib",     metallic=0.84, roughness=0.44),
        "hazard":        make_pbr_mat("Hangar_HazardOchre_PBR",   "hangar_hazard_ochre",  metallic=0.28, roughness=0.52),
        "ochre_paint":   make_pbr_mat("Hangar_SafetyRailOchre",   None, base_color=(0.74, 0.52, 0.11, 1.0), metallic=0.35, roughness=0.45),
        "hose_rubber":   make_pbr_mat("Hangar_PowerHoseRubber",   None, base_color=(0.06, 0.065, 0.075, 1.0), metallic=0.18, roughness=0.58),
        "molten":        make_pbr_mat("Hangar_ForgeMolten_PBR",   "hangar_forge_molten",  metallic=0.10, roughness=0.25, emission_strength=3.6),
        "obs_glass":     make_pbr_mat("Hangar_ObsWindowGlass",    "hangar_obs_glass",     metallic=0.15, roughness=0.18, emission_strength=1.35),
        "cyan_led":      make_pbr_mat("Hangar_CyanLedEmissive",   None, base_color=(0.18, 0.88, 1.0, 1.0), metallic=0.10, roughness=0.20, emission_color=(0.20, 0.90, 1.0), emission_strength=3.4),
        "warm_white_led":make_pbr_mat("Hangar_BayLightEmissive",  None, base_color=(0.88, 0.95, 1.0, 1.0), metallic=0.05, roughness=0.20, emission_color=(0.86, 0.94, 1.0), emission_strength=3.6),
        "amber_led":     make_pbr_mat("Hangar_AmberBeaconEmissive",None, base_color=(1.0, 0.56, 0.10, 1.0), metallic=0.10, roughness=0.22, emission_color=(1.0, 0.52, 0.08), emission_strength=3.8),
        "crate_body":    make_pbr_mat("Hangar_CrateOlive_PBR",    None, base_color=(0.16, 0.19, 0.15, 1.0), metallic=0.38, roughness=0.58),
        "crate_corner":  make_pbr_mat("Hangar_CrateSteel_PBR",    None, base_color=(0.26, 0.28, 0.30, 1.0), metallic=0.78, roughness=0.46),
        "crate_seal":    make_pbr_mat("Hangar_CrateSeal_PBR",     None, base_color=(0.09, 0.10, 0.11, 1.0), metallic=0.25, roughness=0.65),
        "crate_stencil": make_pbr_mat("Hangar_CrateStencil_PBR",  None, base_color=(0.68, 0.56, 0.22, 1.0), metallic=0.15, roughness=0.52),
    }

    # Consolidate all 13 crates into 4 clean merged objects (body, corners, seals, stencils)
    crate_groups = {"body": [], "corner": [], "seal": [], "stencil": []}
    for co in crate_objs:
        if co.name.startswith("Munitions locker"):
            crate_groups["body"].append(co)
        elif co.name.startswith("Worn steel corners"):
            crate_groups["corner"].append(co)
        elif co.name.startswith("Recessed seal"):
            crate_groups["seal"].append(co)
        else:
            crate_groups["stencil"].append(co)

    if crate_groups["body"]:
        rep_c = crate_groups["body"][0]
        rep_c.data.materials.clear()
        rep_c.data.materials.append(mats["crate_body"])
        apply_box_uv(rep_c, 1.5)
        export_standalone_prop(rep_c, os.path.join(OUT_PROPS_DIR, "hangar_cargo_crate.fbx"))

    merged_crates = []
    for key, objs_list in crate_groups.items():
        if not objs_list:
            continue
        mat_c = mats[f"crate_{key}"]
        for o in objs_list:
            o.data.materials.clear()
            o.data.materials.append(mat_c)
            apply_box_uv(o, 1.8)
        bpy.ops.object.select_all(action='DESELECT')
        for o in objs_list:
            o.select_set(True)
        bpy.context.view_layer.objects.active = objs_list[0]
        if len(objs_list) > 1:
            bpy.ops.object.join()
        j = bpy.context.view_layer.objects.active
        j.name = f"Hangar_CargoCrates_{key.capitalize()}"
        j.data.name = f"{j.name}_Mesh"
        merged_crates.append(j)

    # Add 5 rich South-corner cargo crates flanking the South Airlock
    bm_sc = bmesh.new()
    bm_sc_c = bmesh.new()
    south_crates = [
        ((-6.8, -13.6, 0.50), (1.45, 1.05, 1.00), 0.18),
        ((-5.2, -14.1, 0.38), (1.10, 0.90, 0.76), -0.12),
        ((-6.6, -13.6, 1.38), (1.05, 0.85, 0.76), -0.08),
        (( 6.6, -13.7, 0.50), (1.50, 1.10, 1.00), -0.20),
        (( 5.1, -14.1, 0.40), (1.05, 0.88, 0.80),  0.14),
    ]
    for pos, sz, rz in south_crates:
        bm_add_box(bm_sc, pos, sz, (0, 0, rz))
        bm_add_box(bm_sc_c, (pos[0], pos[1], pos[2] + sz[2] * 0.48), (sz[0] + 0.05, sz[1] + 0.05, 0.08), (0, 0, rz))
        bm_add_box(bm_sc_c, (pos[0], pos[1], pos[2] - sz[2] * 0.45), (sz[0] + 0.05, sz[1] + 0.05, 0.10), (0, 0, rz))
    merged_crates.append(create_mesh_obj("Hangar_SouthCrates_Body", bm_sc, mats["crate_body"], col, uv_tile_m=1.8))
    merged_crates.append(create_mesh_obj("Hangar_SouthCrates_Trim", bm_sc_c, mats["crate_corner"], col, uv_tile_m=1.8))

    # Build the complete 360° Hangar architecture!
    print("\n=== BUILDING 100% ENCLOSED 360° HANGAR ARCHITECTURE ===")
    arch_objs = build_360_hangar_architecture(col, mats)

    # Export all 8 standalone modular hero props in human scale
    print("\n=== EXPORTING 8 STANDALONE MODULAR HERO PROP FBXs ===")
    for orig_name, (_, _, _, prop_fbx_name) in HERO_SPECS.items():
        obj = hero_objs.get(orig_name)
        if obj is not None:
            export_standalone_prop(obj, os.path.join(OUT_PROPS_DIR, prop_fbx_name))

    # Purge unused legacy materials/images so scene & FBX are 100% spotless
    for m in list(bpy.data.materials):
        if m.users == 0:
            bpy.data.materials.remove(m)
    for im in list(bpy.data.images):
        if im.users == 0:
            bpy.data.images.remove(im)

    # Create canonical Unity Anchor Empties embedded in hangar_360_interior.fbx
    anchors = [
        add_empty("Anchor_HeroSpawn",        ( 0.00, -11.80, 0.00),   0.0, col),
        add_empty("Anchor_Starfighter",      ( 0.25,  -1.85, 0.05), -35.0, col),
        add_empty("Anchor_ShipForge",        (-8.94,   0.88, 0.00),  90.0, col),
        add_empty("Anchor_ForgeConsole",     (-7.03,  -3.48, 0.00),  94.0, col),
        add_empty("Anchor_TacticalDesk",     ( 7.70,  -1.52, 0.00), -90.0, col),
        add_empty("Anchor_PowerCart",        ( 3.50,  -5.95, 0.00),  43.0, col),
        add_empty("Anchor_BlastDoor",        ( 1.84,  15.60, 0.00), 180.0, col),
        add_empty("Anchor_ExitAirlock",      ( 0.00, -14.70, 0.00),   0.0, col),
        add_empty("Anchor_OverviewCamPos",   ( 0.00, -11.40, 2.75),   0.0, col),
        add_empty("Anchor_OverviewCamTarget",( 0.00,   2.50, 2.60),   0.0, col),
    ]

    all_meshes = [o for o in bpy.data.objects if o.type == 'MESH']
    total_tris = 0
    for m in all_meshes:
        m.data.calc_loop_triangles()
        total_tris += len(m.data.loop_triangles)

    mn = Vector((1e9, 1e9, 1e9))
    mx = Vector((-1e9, -1e9, -1e9))
    for m in all_meshes:
        for v in m.data.vertices:
            wc = m.matrix_world @ v.co
            mn.x = min(mn.x, wc.x); mn.y = min(mn.y, wc.y); mn.z = min(mn.z, wc.z)
            mx.x = max(mx.x, wc.x); mx.y = max(mx.y, wc.y); mx.z = max(mx.z, wc.z)

    print(f"\n=== FINAL 360° HANGAR METRICS ===")
    print(f"  Meshes: {len(all_meshes)} | Total Tris: {total_tris:,}")
    print(f"  Bounds Blender: min=({mn.x:.2f},{mn.y:.2f},{mn.z:.2f}) max=({mx.x:.2f},{mx.y:.2f},{mx.z:.2f})")
    print(f"  Interior Clear: W={HALF_W*2:.2f}m x L={Y_NORTH-Y_SOUTH:.2f}m x H={Z_CEIL:.2f}m (Skylight {Z_SKYLIGHT_TOP:.2f}m)")

    used_mats = []
    for o in all_meshes:
        for sl in o.material_slots:
            if sl.material and sl.material not in used_mats:
                used_mats.append(sl.material)

    entries = []
    for idx, mat in enumerate(used_mats):
        bsdf = None
        if mat.use_nodes and mat.node_tree:
            for n in mat.node_tree.nodes:
                if n.type == 'BSDF_PRINCIPLED':
                    bsdf = n
                    break
        bc = list(bsdf.inputs["Base Color"].default_value) if bsdf else [0.5, 0.5, 0.5, 1.0]
        met = float(bsdf.inputs["Metallic"].default_value) if bsdf else 0.5
        rough = float(bsdf.inputs["Roughness"].default_value) if bsdf else 0.5
        alpha = float(bsdf.inputs["Alpha"].default_value) if bsdf else 1.0
        emi_c = list(bsdf.inputs["Emission Color"].default_value)[:3] if bsdf else [0.0, 0.0, 0.0]
        emi_s = float(bsdf.inputs["Emission Strength"].default_value) if bsdf else 0.0

        alb_res = str(mat.get("pd_albedo", ""))
        nrm_res = str(mat.get("pd_normal", ""))
        met_res = str(mat.get("pd_metallic", ""))
        emi_res = str(mat.get("pd_emissive", ""))

        entries.append({
            "index": idx,
            "name": mat.name,
            "materialName": mat.name,
            "albedo": alb_res,
            "normal": nrm_res,
            "metallicMap": met_res,
            "emissive": emi_res,
            "baseColor": [1.0, 1.0, 1.0, round(alpha, 4)] if alb_res else [round(bc[0], 4), round(bc[1], 4), round(bc[2], 4), round(alpha, 4)],
            "metallic": round(met, 4),
            "smoothness": round(max(0.0, min(1.0, 1.0 - rough)), 4),
            "alpha": round(alpha, 4),
            "blendMode": "BLEND" if alpha < 0.99 else "OPAQUE",
            "emissionColor": [1.0, 1.0, 1.0] if emi_res else [round(emi_c[0], 4), round(emi_c[1], 4), round(emi_c[2], 4)],
            "emissionStrength": round(emi_s, 4),
        })

    anchors_meta = {}
    for a in anchors:
        anchors_meta[a.name] = {
            "blender": [round(float(a.location.x), 4), round(float(a.location.y), 4), round(float(a.location.z), 4)],
            "unityLocal": blender_to_unity_local(a.location),
            "rotZ_deg": round(math.degrees(float(a.rotation_euler.z)), 2),
        }

    manifest = {
        "roomKey": "hangar_360_interior",
        "materialCount": len(entries),
        "totalTriangles": total_tris,
        "interior_clear_blender": {
            "minX": -HALF_W, "maxX": HALF_W,
            "minY": Y_SOUTH, "maxY": Y_NORTH,
            "floorZ": Z_FLOOR, "ceilingZ": Z_CEIL, "skylightZ": Z_SKYLIGHT_TOP,
        },
        "bounds_unity_min": [round(-float(mx.x), 4), round(float(mn.z), 4), round(-float(mx.y), 4)],
        "bounds_unity_max": [round(-float(mn.x), 4), round(float(mx.z), 4), round(-float(mn.y), 4)],
        "floor_y_unity": 0.0,
        "anchors": anchors_meta,
        "items": entries,
    }
    manifest_path = os.path.join(OUT_TEX_DIR, "hangar_360_interior_materials.json")
    with open(manifest_path, "w", encoding="utf-8") as f:
        json.dump(manifest, f, indent=2)
    print(f"  [MANIFEST] {manifest_path} ({len(entries)} materials)")

    # Export completed 360° Hangar FBX for Unity
    out_fbx = os.path.join(OUT_MODELS_DIR, "hangar_360_interior.fbx")
    bpy.ops.object.select_all(action='DESELECT')
    for o in all_meshes + anchors:
        o.select_set(True)
    bpy.context.view_layer.objects.active = all_meshes[0]
    bpy.ops.export_scene.fbx(
        filepath=out_fbx,
        use_selection=True,
        object_types={'MESH', 'EMPTY'},
        bake_space_transform=True,
        apply_scale_options='FBX_SCALE_ALL',
        mesh_smooth_type='FACE',
        add_leaf_bones=False,
        path_mode='STRIP',
        embed_textures=False,
    )
    print(f"  [FBX_OK] {out_fbx} ({os.path.getsize(out_fbx)/(1024*1024):.2f} MB)")

    # Save master .blend into BlenderSource/Hangar/hangar_360_complete.blend
    out_blend = os.path.join(OUT_BLEND_DIR, "hangar_360_complete.blend")
    bpy.ops.wm.save_as_mainfile(filepath=out_blend)
    print(f"  [BLEND_OK] {out_blend} ({os.path.getsize(out_blend)/(1024*1024):.2f} MB)")

    # ==========================================================================
    # RENDER 6 CRISP 360° VERIFICATION VIEWS IN CYCLES (+ HUMAN SCALE CHECK)
    # ==========================================================================
    print("\n=== RENDERING 360° VERIFICATION VIEWS IN CYCLES ===")
    scene = bpy.context.scene
    scene.render.engine = 'CYCLES'
    scene.cycles.device = 'CPU'
    scene.cycles.samples = 14
    scene.cycles.use_denoising = False
    scene.cycles.max_bounces = 3
    scene.cycles.diffuse_bounces = 2
    scene.cycles.glossy_bounces = 1
    scene.render.resolution_x = 800
    scene.render.resolution_y = 450
    scene.view_settings.view_transform = 'Filmic'
    scene.view_settings.look = 'Medium High Contrast'

    if not scene.world:
        scene.world = bpy.data.worlds.new("HangarWorld")
    scene.world.use_nodes = True
    wnt = scene.world.node_tree
    wnt.nodes.clear()
    wout = wnt.nodes.new("ShaderNodeOutputWorld")
    wbg = wnt.nodes.new("ShaderNodeBackground")
    wbg.inputs["Color"].default_value = (0.015, 0.02, 0.03, 1.0)
    wbg.inputs["Strength"].default_value = 0.20
    wnt.links.new(wbg.outputs["Background"], wout.inputs["Surface"])

    # Atmospheric AAA Hangar Interior Lighting Rig (no glossy lamp-ball glare!)
    def add_pt_light(name, pos, color, energy, radius=1.2):
        ld = bpy.data.lights.new(name, type='POINT')
        ld.color = color
        ld.energy = energy
        ld.shadow_soft_size = radius
        lo = bpy.data.objects.new(name, ld)
        lo.location = Vector(pos)
        lo.visible_camera = False
        lo.visible_glossy = False
        col.objects.link(lo)
        return lo

    add_pt_light("L_SkylightCenter",  ( 0.0,  0.0, 10.6), (0.76, 0.88, 1.00), 6500, 2.2)
    add_pt_light("L_SkylightNorth",   ( 0.5,  9.0,  9.5), (0.78, 0.88, 1.00), 4800, 2.0)
    add_pt_light("L_SkylightSouth",   ( 0.0, -9.2,  9.2), (0.78, 0.88, 1.00), 5200, 2.0)
    add_pt_light("L_ForgeMoltenGlow", (-8.3,  0.8,  2.4), (1.00, 0.44, 0.08), 8500, 1.2)
    add_pt_light("L_ForgeMidBounce",  (-5.8,  0.8,  4.8), (1.00, 0.54, 0.16), 2200, 1.5)
    add_pt_light("L_TacticalCyan",    ( 6.6, -1.5,  2.6), (0.14, 0.82, 1.00), 4200, 1.2)
    add_pt_light("L_SouthAirlock",    ( 0.0,-12.2,  2.9), (0.50, 0.88, 1.00), 3800, 1.2)
    add_pt_light("L_SouthMezzanine",  ( 0.0,-11.5,  6.5), (0.70, 0.86, 1.00), 3600, 1.4)
    add_pt_light("L_NorthBlastDoor",  ( 1.8, 13.0,  5.2), (0.95, 0.82, 0.60), 4200, 1.6)

    cd = bpy.data.cameras.new("VerifyCam")
    cd.lens = 20.0
    cd.clip_start = 0.05
    cd.clip_end = 250.0
    co = bpy.data.objects.new("VerifyCam", cd)
    col.objects.link(co)
    scene.camera = co

    views = [
        ("v01_north_hero_view",    Vector(( 0.0, -11.4,  2.75)), Vector(( 0.0,   3.0, 2.8)), 19.0),
        ("v02_south_bulkhead",     Vector(( 0.0,   7.5,  3.20)), Vector(( 0.0, -15.5, 3.6)), 20.0),
        ("v05_ceiling_up_360",     Vector(( 4.8,  -7.5,  1.80)), Vector((-0.5,   1.2, 11.8)), 17.0),
        ("v06_high_se_overview",   Vector(( 9.2, -11.8,  6.20)), Vector((-2.2,   2.8, 2.2)), 19.0),
    ]
    for tag, pos, tgt, lens in views:
        cd.lens = lens
        co.location = pos
        co.rotation_euler = (tgt - pos).to_track_quat('-Z', 'Y').to_euler()
        scene.render.filepath = os.path.join(OUT_VERIFY_DIR, f"{tag}.png")
        bpy.ops.render.render(write_still=True)
        print(f"  [RENDER] {tag}.png", flush=True)

    # v07: Human Scale Verification with Avatar_M01.fbx (1.82m tall) standing beside Starfighter & Forge Console!
    if os.path.exists(AVATAR_REF_FBX):
        before = set(bpy.data.objects)
        bpy.ops.import_scene.fbx(filepath=AVATAR_REF_FBX)
        av_objs = [o for o in bpy.data.objects if o not in before]
        av_meshes = [o for o in av_objs if o.type == 'MESH']
        if av_meshes:
            bpy.context.view_layer.update()
            zs = [(o.matrix_world @ v.co).z for o in av_meshes for v in o.data.vertices]
            h_cur = max(zs) - min(zs)
            roots = [o for o in av_objs if o.parent not in av_objs]
            sc = 1.82 / max(h_cur, 0.01)
            for r in roots:
                r.scale = (r.scale.x * sc, r.scale.y * sc, r.scale.z * sc)
            bpy.context.view_layer.update()
            zs2 = [(o.matrix_world @ v.co).z for o in av_meshes for v in o.data.vertices]
            for r in roots:
                r.location = Vector((-4.6, -5.0, -min(zs2)))
                r.rotation_euler = (0.0, 0.0, math.radians(-25.0))
            cd.lens = 26.0
            co.location = Vector((-1.2, -10.5, 2.0))
            co.rotation_euler = (Vector((-4.2, -2.5, 1.5)) - co.location).to_track_quat('-Z', 'Y').to_euler()
            scene.render.filepath = os.path.join(OUT_VERIFY_DIR, "v07_scale_avatar_check.png")
            bpy.ops.render.render(write_still=True)
            print("  [RENDER] v07_scale_avatar_check.png (Avatar_M01 1.82m scale proof)", flush=True)

    # v08: Exterior 3/4 SW view proving 100% solid watertight 360° enclosure (roof + South bulkhead closed!)
    add_pt_light("L_ExtSun", (-28.0, -32.0, 26.0), (0.95, 0.96, 1.00), 95000, 4.0)
    cd.lens = 28.0
    co.location = Vector((-26.0, -30.0, 18.0))
    co.rotation_euler = (Vector((0.0, 0.0, 5.0)) - co.location).to_track_quat('-Z', 'Y').to_euler()
    scene.render.filepath = os.path.join(OUT_VERIFY_DIR, "v08_exterior_360_sealed.png")
    bpy.ops.render.render(write_still=True)
    print("  [RENDER] v08_exterior_360_sealed.png", flush=True)

    print("\n=== COMPLETE 360° HANGAR BUILD & VERIFICATION FINISHED! ===", flush=True)


if __name__ == "__main__":
    main()
