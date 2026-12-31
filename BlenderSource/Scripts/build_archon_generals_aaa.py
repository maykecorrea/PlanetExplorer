#!/usr/bin/env python3
"""
build_archon_generals_aaa.py  (Pass 2 — Sculpted Dark-Fantasy AAA)
Procedural Blender 4.0.2 generator for the 6 Planetary Conquest Archon Generals.

Produces:
  Game/Assets/Resources/Models/ArchonBase/Generals.meta
  Game/Assets/Resources/Models/ArchonBase/Generals/<gen_id>.fbx
  Game/Assets/Resources/Models/ArchonBase/Generals/<gen_id>.fbx.meta
  (optional) 3x2 dark-studio EEVEE QA contact sheet.

Technical contract (matches Models/ArchonBase/ convention):
  - Single joined static mesh per FBX, obj.name = gen_id, scale = (1, 1, 1)
  - Ground flush at Z=0 (Unity Y=0), total height 2.65m, facing -Y Blender -> +Z Unity
  - ~10k-16k tris per general, smooth shaded organic silhouettes + crisp beveled plate creases
  - 1 material named "model" (Principled BSDF) with embedded 1024x1024 atlas PBR PNGs:
      _albedo, _normal, _roughness, _metallic, _emissive
  - Temp texture directory cleaned automatically (zero stray files in repo)
  - Deterministic unique lowercase 32-hex GUIDs checked against ALL Game/Assets/**/*.meta
  - Exact LF .meta template matching ArchonBase.meta and void_drone.fbx.meta
"""

import argparse
import hashlib
import math
import os
import re
import shutil
import sys
import tempfile
import time
from pathlib import Path

import bmesh
import bpy
import numpy as np
from mathutils import Euler, Matrix, Quaternion, Vector
from PIL import Image, ImageDraw, ImageFilter, ImageFont

# ---------------------------------------------------------------------------
# Paths & Constants
# ---------------------------------------------------------------------------
SCRIPT_DIR = Path(__file__).resolve().parent
REPO_ROOT = SCRIPT_DIR.parents[1]
ASSETS_ROOT = REPO_ROOT / "Game" / "Assets"
MODELS_BASE = ASSETS_ROOT / "Resources" / "Models" / "ArchonBase"
OUT_DIR = MODELS_BASE / "Generals"
OUT_DIR_META = MODELS_BASE / "Generals.meta"

TARGET_HEIGHT = 2.65
ATLAS_SIZE = 1024
TILE_SIZE = 256
TILE_GRID = 4
UV_PAD = 0.011

GENERALS_ORDER = [
    "gen_archon_vorath",
    "gen_archon_nyxara",
    "gen_archon_kralox",
    "gen_archon_zephyra",
    "gen_archon_morthael",
    "gen_archon_malakor_avatar",
]

DISPLAY_TITLES = {
    "gen_archon_vorath": ("LORDE VORATH", "Tank / Executioner · T1 Mid"),
    "gen_archon_nyxara": ("ARQUIDUQUESA NYXARA", "Mage / Control · T1 Top"),
    "gen_archon_kralox": ("MARECHAL KRALOX", "Siege Juggernaut · T2 Bot"),
    "gen_archon_zephyra": ("INQUISIDORA ZEPHYRA", "Cyber-Assassin · T2 Top"),
    "gen_archon_morthael": ("SUMO-SACERDOTE MORTHAEL", "High Void Priest · T3 Mid"),
    "gen_archon_malakor_avatar": ("AVATAR DE MALAKOR", "Supreme Boss · T4 Mid"),
}

# Tile indices (col, row), row=0 at BOTTOM (Blender UV V=0)
TILE_PRIMARY_PLATE = (0, 0)   # dark obsidian / forged iron w/ hairline cracks
TILE_FLUTED_STEEL  = (1, 0)   # brushed layered gunmetal / bevel strips + rivets
TILE_TRIM_METAL    = (2, 0)   # aged antique gold / bronze / dark silver filigree
TILE_UNDERSUIT     = (3, 0)   # chainmail / ribbed hex carbon undersuit
TILE_CAPE_FABRIC   = (0, 1)   # outer cape / robe woven cloth + ornate border
TILE_STOLE_SCARF   = (1, 1)   # hood / burgundy scarf / glowing rune stole
TILE_LEATHER       = (2, 1)   # stitched diamond-wrap leather straps / grips
TILE_SKIN          = (3, 1)   # sculpted face / pale / ash skin
TILE_BLADE_CORE    = (0, 2)   # dark obsidian blade w/ glowing plasma edges
TILE_EYE_REACTOR   = (1, 2)   # intense eye glow / core gem / ember heart
TILE_CRYSTAL_ARC   = (2, 2)   # faceted violet-emerald crystal / lightning
TILE_HORN_BONE     = (3, 2)   # dark ridged horn / carved obsidian crown
TILE_CHEST_CREST   = (0, 3)   # dark chestplate w/ filigree + hairline core
TILE_HALO_DISK     = (1, 3)   # dark eclipse ring w/ glowing crimson/violet rim
TILE_FURNACE_GRATE = (2, 3)   # 72% heavy iron bars + 28% recessed ember slits
TILE_CAVITY_DARK   = (3, 3)   # matte obsidian cavity / hair / black-hole sphere


# ---------------------------------------------------------------------------
# Color / Noise / Procedural 1024x1024 PBR Atlas Synthesis
# ---------------------------------------------------------------------------
def _c(rgb):
    return np.array(rgb, dtype=np.float32)


def _clamp01(a):
    return np.clip(a, 0.0, 1.0)


def _lerp(a, b, t):
    return a + (b - a) * t


def _smoothstep(edge0, edge1, x):
    t = _clamp01((x - edge0) / (edge1 - edge0 + 1e-8))
    return t * t * (3.0 - 2.0 * t)


def _value_noise(h, w, gh, gw, rng):
    grid = rng.random((gh, gw), dtype=np.float32)
    ys = (np.arange(h, dtype=np.float32) / h) * gh
    xs = (np.arange(w, dtype=np.float32) / w) * gw
    yi = np.floor(ys).astype(np.int32)
    xi = np.floor(xs).astype(np.int32)
    yf = (ys - yi)[:, None]
    xf = (xs - xi)[None, :]
    yf = yf * yf * (3.0 - 2.0 * yf)
    xf = xf * xf * (3.0 - 2.0 * xf)
    y0, y1 = yi % gh, (yi + 1) % gh
    x0, x1 = xi % gw, (xi + 1) % gw
    return _lerp(
        _lerp(grid[y0[:, None], x0[None, :]], grid[y0[:, None], x1[None, :]], xf),
        _lerp(grid[y1[:, None], x0[None, :]], grid[y1[:, None], x1[None, :]], xf),
        yf,
    )


def _fbm(h, w, octaves, base_freq, rng):
    acc = np.zeros((h, w), dtype=np.float32)
    amp, norm, freq = 0.5, 0.0, base_freq
    for _ in range(octaves):
        acc += amp * _value_noise(h, w, freq, freq, rng)
        norm += amp
        amp *= 0.5
        freq = min(freq * 2, h)
    return acc / max(norm, 1e-6)


def _voronoi_cracks(size, num_pts, rng, warp=None, warp_amp=0.10):
    pts = rng.random((num_pts, 2), dtype=np.float32)
    yy, xx = np.mgrid[0:size, 0:size].astype(np.float32) / float(size)
    if warp is not None:
        xx = (xx + (warp[0] - 0.5) * warp_amp) % 1.0
        yy = (yy + (warp[1] - 0.5) * warp_amp) % 1.0
    d1 = np.full((size, size), 99.0, dtype=np.float32)
    d2 = np.full((size, size), 99.0, dtype=np.float32)
    cid = np.zeros((size, size), dtype=np.float32)
    for i in range(num_pts):
        dx = np.minimum(np.abs(xx - pts[i, 0]), 1.0 - np.abs(xx - pts[i, 0]))
        dy = np.minimum(np.abs(yy - pts[i, 1]), 1.0 - np.abs(yy - pts[i, 1]))
        d = np.sqrt(dx * dx + dy * dy)
        m1 = d < d1
        d2 = np.where(m1, d1, np.minimum(d2, d))
        d1 = np.where(m1, d, d1)
        cid = np.where(m1, float(i) / num_pts, cid)
    return d2 - d1, cid


def _height_to_normal(height_tile, strength=5.5):
    gy, gx = np.gradient(height_tile.astype(np.float32))
    nx, ny = -gx * strength, gy * strength
    nz = np.ones_like(nx)
    inv = 1.0 / np.sqrt(nx * nx + ny * ny + nz * nz + 1e-8)
    return _clamp01(np.stack([nx * inv * 0.5 + 0.5, ny * inv * 0.5 + 0.5, nz * inv * 0.5 + 0.5], axis=-1))


def _draw_runes_tile(size, color_rgb, bg_rgb, accent_rgb, seed):
    img = Image.new("RGB", (size, size), tuple(int(c * 255) for c in bg_rgb))
    emi = Image.new("RGB", (size, size), (0, 0, 0))
    hgt = Image.new("L", (size, size), 120)
    dr, de, dh = ImageDraw.Draw(img), ImageDraw.Draw(emi), ImageDraw.Draw(hgt)
    c_col = tuple(int(min(255, c * 255)) for c in color_rgb)
    a_col = tuple(int(min(255, c * 255)) for c in accent_rgb)
    for x in (14, 24, size - 25, size - 15):
        w = 4 if x in (14, size - 15) else 2
        dr.line([(x, 0), (x, size)], fill=a_col, width=w)
        dh.line([(x, 0), (x, size)], fill=220, width=w)
    n_glyphs = 5
    step = size // n_glyphs
    for i in range(n_glyphs):
        cy = int(step * (i + 0.5))
        cx = size // 2
        r = 16
        pts = [(cx, cy - r), (cx + r // 2, cy), (cx, cy + r), (cx - r // 2, cy)]
        de.line(pts + [pts[0]], fill=c_col, width=3)
        de.line([(cx, cy - r - 6), (cx, cy + r + 6)], fill=c_col, width=2)
        dh.line(pts + [pts[0]], fill=240, width=3)
        if i % 2 == 0:
            de.line([(cx - 18, cy - 6), (cx - 8, cy + 4)], fill=c_col, width=2)
            de.line([(cx + 18, cy - 6), (cx + 8, cy + 4)], fill=c_col, width=2)
        else:
            de.ellipse([cx - 5, cy - 5, cx + 5, cy + 5], outline=c_col, width=2)
    emi = emi.filter(ImageFilter.GaussianBlur(radius=1.2))
    de2 = ImageDraw.Draw(emi)
    for i in range(n_glyphs):
        cy = int(step * (i + 0.5))
        cx = size // 2
        r = 16
        pts = [(cx, cy - r), (cx + r // 2, cy), (cx, cy + r), (cx - r // 2, cy)]
        de2.line(pts + [pts[0]], fill=c_col, width=2)
    return (
        np.asarray(img, dtype=np.float32) / 255.0,
        np.asarray(emi, dtype=np.float32) / 255.0,
        np.asarray(hgt, dtype=np.float32) / 255.0,
    )


def _draw_filigree_tile(size, base_rgb, metal_hi_rgb, dark_rgb):
    img = Image.new("RGB", (size, size), tuple(int(c * 255) for c in dark_rgb))
    hgt = Image.new("L", (size, size), 60)
    dr, dh = ImageDraw.Draw(img), ImageDraw.Draw(hgt)
    bcol = tuple(int(min(255, c * 255)) for c in base_rgb)
    hcol = tuple(int(min(255, c * 255)) for c in metal_hi_rgb)
    for y0, y1 in [(0, 22), (size - 22, size), (size // 2 - 10, size // 2 + 10)]:
        dr.rectangle([0, y0, size, y1], fill=bcol)
        dh.rectangle([0, y0, size, y1], fill=210)
        dr.line([(0, y0 + 2), (size, y0 + 2)], fill=hcol, width=2)
        dh.line([(0, (y0 + y1) // 2), (size, (y0 + y1) // 2)], fill=245, width=3)
    for i in range(4):
        x0 = i * (size // 4)
        xc = x0 + size // 8
        for top_y, bot_y in [(24, size // 2 - 12), (size // 2 + 12, size - 24)]:
            dr.arc([x0 + 4, top_y + 4, x0 + size // 4 - 4, bot_y - 2], 180, 360, fill=bcol, width=4)
            dr.arc([x0 + 6, top_y + 6, x0 + size // 4 - 6, bot_y - 4], 180, 360, fill=hcol, width=1)
            dh.arc([x0 + 4, top_y + 4, x0 + size // 4 - 4, bot_y - 2], 180, 360, fill=235, width=4)
            dr.ellipse([xc - 4, (top_y + bot_y) // 2 - 4, xc + 4, (top_y + bot_y) // 2 + 4], fill=hcol)
            dh.ellipse([xc - 4, (top_y + bot_y) // 2 - 4, xc + 4, (top_y + bot_y) // 2 + 4], fill=255)
    hgt = hgt.filter(ImageFilter.GaussianBlur(radius=0.8))
    return np.asarray(img, dtype=np.float32) / 255.0, np.asarray(hgt, dtype=np.float32) / 255.0


# Deep obsidian / gunmetal / patinated bronze & gold palettes matched 1:1 to portraits!
GENERAL_PALETTES = {
    "gen_archon_vorath": {
        "seed": 101,
        "plate": (0.075, 0.075, 0.088),
        "plate_hi": (0.20, 0.19, 0.22),
        "steel": (0.115, 0.115, 0.135),
        "trim": (0.26, 0.23, 0.25),
        "trim_hi": (0.48, 0.43, 0.44),
        "undersuit": (0.05, 0.048, 0.058),
        "cape": (0.13, 0.035, 0.042),
        "cape_border": (0.42, 0.08, 0.07),
        "stole": (0.10, 0.045, 0.052),
        "leather": (0.12, 0.065, 0.050),
        "skin": (0.08, 0.075, 0.085),
        "accent": (1.00, 0.10, 0.06),       # razor crimson lava cracks
        "accent_hot": (1.00, 0.42, 0.20),
        "accent2": (0.95, 0.08, 0.14),
        "crack_strength": 0.90,
        "crack_width": 0.017,              # RAZOR-THIN cracks!
        "crack_mask_thresh": 0.50,         # only ~35% of cracks glow!
        "metal_trim": 0.85,
        "metal_plate": 0.84,
        "rough_plate": 0.36,
    },
    "gen_archon_nyxara": {
        "seed": 202,
        "plate": (0.085, 0.065, 0.145),
        "plate_hi": (0.26, 0.20, 0.38),
        "steel": (0.125, 0.095, 0.21),
        "trim": (0.42, 0.38, 0.52),
        "trim_hi": (0.72, 0.66, 0.84),
        "undersuit": (0.06, 0.048, 0.095),
        "cape": (0.13, 0.055, 0.22),
        "cape_border": (0.50, 0.24, 0.66),
        "stole": (0.18, 0.075, 0.30),
        "leather": (0.10, 0.07, 0.14),
        "skin": (0.72, 0.60, 0.59),        # pale aristocratic skin
        "accent": (0.96, 0.18, 0.66),      # magenta eyes & accretion ring
        "accent_hot": (1.00, 0.66, 0.88),
        "accent2": (0.98, 0.30, 0.40),     # coral-eclipse rim
        "crack_strength": 0.25,
        "crack_width": 0.012,
        "crack_mask_thresh": 0.66,
        "metal_trim": 0.88,
        "metal_plate": 0.68,
        "rough_plate": 0.30,
    },
    "gen_archon_kralox": {
        "seed": 303,
        "plate": (0.095, 0.088, 0.092),    # dark forged iron!
        "plate_hi": (0.24, 0.21, 0.195),
        "steel": (0.14, 0.125, 0.122),
        "trim": (0.30, 0.24, 0.19),        # dark scorched iron-bronze trim
        "trim_hi": (0.50, 0.39, 0.30),
        "undersuit": (0.06, 0.055, 0.06),
        "cape": (0.11, 0.075, 0.068),
        "cape_border": (0.56, 0.20, 0.06),
        "stole": (0.14, 0.08, 0.06),
        "leather": (0.12, 0.08, 0.06),
        "skin": (0.12, 0.10, 0.09),
        "accent": (1.00, 0.30, 0.04),      # molten furnace orange
        "accent_hot": (1.00, 0.72, 0.20),
        "accent2": (1.00, 0.16, 0.04),
        "crack_strength": 0.85,
        "crack_width": 0.018,              # thin glowing iron seams, NOT cheese!
        "crack_mask_thresh": 0.54,
        "metal_trim": 0.86,
        "metal_plate": 0.86,
        "rough_plate": 0.42,
    },
    "gen_archon_zephyra": {
        "seed": 404,
        "plate": (0.075, 0.075, 0.105),
        "plate_hi": (0.21, 0.20, 0.28),
        "steel": (0.115, 0.110, 0.155),
        "trim": (0.32, 0.30, 0.40),
        "trim_hi": (0.58, 0.55, 0.70),
        "undersuit": (0.05, 0.05, 0.072),
        "cape": (0.32, 0.075, 0.145),      # rich dark burgundy
        "cape_border": (0.52, 0.14, 0.25),
        "stole": (0.38, 0.085, 0.175),     # signature burgundy hood/scarf!
        "leather": (0.10, 0.072, 0.095),
        "skin": (0.72, 0.60, 0.54),
        "accent": (0.74, 0.22, 1.00),      # electric violet
        "accent_hot": (0.96, 0.72, 1.00),
        "accent2": (0.88, 0.18, 0.68),
        "crack_strength": 0.38,
        "crack_width": 0.011,
        "crack_mask_thresh": 0.60,
        "metal_trim": 0.82,
        "metal_plate": 0.76,
        "rough_plate": 0.28,
    },
    "gen_archon_morthael": {
        "seed": 505,
        "plate": (0.072, 0.072, 0.095),
        "plate_hi": (0.19, 0.18, 0.24),
        "steel": (0.11, 0.105, 0.14),
        "trim": (0.48, 0.37, 0.20),        # rich antique patinated bronze
        "trim_hi": (0.72, 0.58, 0.34),
        "undersuit": (0.055, 0.05, 0.075),
        "cape": (0.08, 0.075, 0.11),
        "cape_border": (0.52, 0.40, 0.21),
        "stole": (0.11, 0.075, 0.165),
        "leather": (0.11, 0.08, 0.065),
        "skin": (0.11, 0.11, 0.14),
        "accent": (0.18, 0.90, 0.64),      # glowing emerald eyes / crystal
        "accent_hot": (0.74, 1.00, 0.90),
        "accent2": (0.62, 0.26, 0.98),     # violet rune markings / shards
        "crack_strength": 0.22,
        "crack_width": 0.012,
        "crack_mask_thresh": 0.64,
        "metal_trim": 0.88,
        "metal_plate": 0.74,
        "rough_plate": 0.38,
    },
    "gen_archon_malakor_avatar": {
        "seed": 606,
        "plate": (0.065, 0.058, 0.078),    # pitch-dark royal obsidian
        "plate_hi": (0.20, 0.175, 0.22),
        "steel": (0.10, 0.092, 0.125),
        "trim": (0.64, 0.47, 0.18),        # regal antique imperial gold
        "trim_hi": (0.90, 0.72, 0.34),
        "undersuit": (0.05, 0.044, 0.058),
        "cape": (0.13, 0.032, 0.052),
        "cape_border": (0.70, 0.50, 0.18),
        "stole": (0.22, 0.042, 0.065),
        "leather": (0.10, 0.07, 0.06),
        "skin": (0.25, 0.22, 0.27),        # ash-grey demonic face
        "accent": (1.00, 0.12, 0.16),      # crimson lightning & veins
        "accent_hot": (1.00, 0.62, 0.16),  # orange-gold eyes & void core
        "accent2": (1.00, 0.48, 0.12),
        "crack_strength": 0.82,
        "crack_width": 0.016,
        "crack_mask_thresh": 0.52,
        "metal_trim": 0.94,
        "metal_plate": 0.84,
        "rough_plate": 0.32,
    },
}


def generate_general_atlas(gen_id, out_dir):
    p = GENERAL_PALETTES[gen_id]
    rng = np.random.default_rng(p["seed"])
    S = TILE_SIZE

    alb = np.zeros((ATLAS_SIZE, ATLAS_SIZE, 3), dtype=np.float32)
    nrm = np.full((ATLAS_SIZE, ATLAS_SIZE, 3), [0.5, 0.5, 1.0], dtype=np.float32)
    rgh = np.full((ATLAS_SIZE, ATLAS_SIZE), 0.5, dtype=np.float32)
    met = np.zeros((ATLAS_SIZE, ATLAS_SIZE), dtype=np.float32)
    emi = np.zeros((ATLAS_SIZE, ATLAS_SIZE, 3), dtype=np.float32)

    yy_img, xx_img = np.mgrid[0:S, 0:S].astype(np.float32)
    tx = xx_img / (S - 1)
    ty = 1.0 - yy_img / (S - 1)

    def put_tile(col, row, a, h, r, m, e=None, n_str=5.5):
        px0, px1 = col * S, (col + 1) * S
        py0, py1 = (TILE_GRID - 1 - row) * S, (TILE_GRID - row) * S
        alb[py0:py1, px0:px1] = _clamp01(a)
        nrm[py0:py1, px0:px1] = _height_to_normal(h, strength=n_str)
        rgh[py0:py1, px0:px1] = _clamp01(r)
        met[py0:py1, px0:px1] = _clamp01(m)
        if e is not None:
            emi[py0:py1, px0:px1] = _clamp01(e)

    plate, plate_hi, steel = _c(p["plate"]), _c(p["plate_hi"]), _c(p["steel"])
    trim, trim_hi, under = _c(p["trim"]), _c(p["trim_hi"]), _c(p["undersuit"])
    cape, cape_b, stole = _c(p["cape"]), _c(p["cape_border"]), _c(p["stole"])
    leather, skin = _c(p["leather"]), _c(p["skin"])
    acc, acc_hot, acc2 = _c(p["accent"]), _c(p["accent_hot"]), _c(p["accent2"])

    # (0,0) Dark obsidian / forged iron with RAZOR-THIN sparse glowing veins
    n1 = _fbm(S, S, 4, 8, rng)
    n2 = _fbm(S, S, 4, 12, rng)
    wx = _fbm(S, S, 3, 6, rng)
    wy = _fbm(S, S, 3, 6, rng)
    edist, cid = _voronoi_cracks(S, 14, rng, warp=(wx, wy), warp_amp=0.14)
    cw = p["crack_width"]
    cmask = 1.0 - _smoothstep(0.0, cw, edist)
    ccore = 1.0 - _smoothstep(0.0, cw * 0.35, edist)
    sparse = _smoothstep(p["crack_mask_thresh"], p["crack_mask_thresh"] + 0.16, n2)
    cglow = cmask * sparse * p["crack_strength"]
    rim = _smoothstep(cw, cw * 2.0, edist) * (1.0 - _smoothstep(cw * 2.0, cw * 4.5, edist))
    scratches = np.abs(np.sin((tx * 22 + ty * 9 + n1 * 2.8) * np.pi)) ** 24 * 0.22
    a00 = _lerp(plate, plate_hi, n1[..., None] * 0.55 + cid[..., None] * 0.14 + rim[..., None] * 0.40 + scratches[..., None])
    a00 = _lerp(a00, acc * 0.85, cglow[..., None] * 0.80)
    a00 = _lerp(a00, acc_hot, (ccore * sparse * p["crack_strength"] * 0.65)[..., None])
    e00 = acc * (cglow * 0.85)[..., None] + acc_hot * (ccore * sparse * p["crack_strength"] * 0.70)[..., None]
    if gen_id == "gen_archon_zephyra":
        circ = (np.abs(np.sin(tx * math.pi * 6)) > 0.992) | (np.abs(np.sin(ty * math.pi * 6)) > 0.992)
        cf = circ.astype(np.float32) * _smoothstep(0.45, 0.72, n1)
        a00 = _lerp(a00, acc, cf[..., None] * 0.8)
        e00 += acc * (cf * 0.75)[..., None]
    h00 = 0.55 + 0.14 * n1 + 0.10 * rim - 0.50 * cmask - 0.07 * scratches
    r00 = p["rough_plate"] + 0.16 * (1.0 - n1) + 0.28 * cmask - 0.10 * rim
    m00 = np.full((S, S), p["metal_plate"], dtype=np.float32) * (1.0 - 0.85 * cmask)
    put_tile(0, 0, a00, h00, r00, m00, e00, n_str=8.0)

    # (1,0) Brushed fluted gunmetal + rivets
    ns = _fbm(S, S, 3, 12, rng)
    brushed = _value_noise(S, S, 64, 4, rng) * 0.5 + ns * 0.5
    bp = (ty * 6.0) % 1.0
    seam = np.exp(-((bp - 0.06) / 0.04) ** 2)
    lip = np.exp(-((bp - 0.14) / 0.045) ** 2)
    rivet = np.zeros((S, S), dtype=np.float32)
    for rx in np.linspace(0.08, 0.92, 6):
        d = np.sqrt((tx - rx) ** 2 + (bp - 0.25) ** 2 * (1.0 / 36.0))
        rivet = np.maximum(rivet, 1.0 - _smoothstep(0.011, 0.020, d))
    a10 = _lerp(steel * 0.80, plate_hi * 1.05, (brushed * 0.52 + lip * 0.50 + rivet * 0.65)[..., None])
    a10 *= (1.0 - 0.68 * seam)[..., None]
    e10 = np.zeros((S, S, 3), dtype=np.float32)
    if gen_id == "gen_archon_nyxara":
        stars = (rng.random((S, S)) > 0.9965).astype(np.float32)
        neb = _fbm(S, S, 4, 4, rng)
        a10 += _c((0.24, 0.08, 0.36)) * (neb * 0.38)[..., None]
        e10 = _c((0.68, 0.24, 0.92)) * (stars * 0.72 + _smoothstep(0.72, 0.94, neb) * 0.12)[..., None]
    h10 = 0.55 + 0.10 * brushed + 0.14 * lip - 0.36 * seam + 0.25 * rivet
    r10 = p["rough_plate"] + 0.05 + 0.14 * (1.0 - brushed) + 0.20 * seam - 0.12 * lip
    m10 = np.full((S, S), p["metal_plate"] + 0.05, dtype=np.float32) * (1.0 - 0.4 * seam)
    put_tile(1, 0, a10, h10, r10, m10, e10, n_str=6.5)

    # (2,0) Aged antique gold / bronze / dark silver filigree
    a20, h20 = _draw_filigree_tile(S, trim, trim_hi, plate * 0.65)
    n_pat = _fbm(S, S, 3, 10, rng)
    a20 = _clamp01(a20 * (0.82 + 0.26 * n_pat[..., None]))
    r20 = 0.24 + 0.34 * (1.0 - h20) + 0.08 * n_pat
    m20 = np.full((S, S), p["metal_trim"], dtype=np.float32) * _smoothstep(0.22, 0.50, h20)
    put_tile(2, 0, a20, h20, r20, m20, None, n_str=6.5)

    # (3,0) Chainmail / Hex tactical undersuit
    freq = 22.0
    gx, gy = (tx * freq) % 1.0 - 0.5, (ty * freq) % 1.0 - 0.5
    gx2, gy2 = ((tx * freq) + 0.5) % 1.0 - 0.5, ((ty * freq) + 0.5) % 1.0 - 0.5
    d_r = np.minimum(np.abs(np.sqrt(gx * gx + gy * gy) - 0.36), np.abs(np.sqrt(gx2 * gx2 + gy2 * gy2) - 0.36))
    ring = 1.0 - _smoothstep(0.06, 0.15, d_r)
    a30 = _lerp(under * 0.55, steel * 0.88, ring[..., None])
    put_tile(3, 0, a30, 0.25 + 0.65 * ring, 0.64 - 0.26 * ring, 0.18 + 0.62 * ring, None, n_str=7.5)

    # (0,1) Cape / robe woven cloth + ornate border
    weave = 0.5 + 0.25 * np.sin(tx * S * 1.1) + 0.25 * np.sin(ty * S * 1.1)
    nf = _fbm(S, S, 4, 6, rng)
    drape = 0.5 + 0.5 * np.sin(tx * math.pi * 6.0 + nf * 1.2)
    border = ((ty < 0.08) | (ty > 0.93) | (tx < 0.045) | (tx > 0.955)).astype(np.float32)
    orn_l = (((ty > 0.10) & (ty < 0.12)) | ((ty > 0.895) & (ty < 0.915))).astype(np.float32)
    a01 = _lerp(cape * 0.65, cape * 1.22, (drape * 0.58 + nf * 0.34 + weave * 0.10)[..., None])
    a01 = _lerp(a01, cape_b, (border * 0.88 + orn_l * 0.92)[..., None])
    a01 *= (0.64 + 0.36 * _smoothstep(0.0, 0.26, ty))[..., None]
    e01 = np.zeros((S, S, 3), dtype=np.float32)
    if gen_id == "gen_archon_nyxara":
        e01 = acc * ((rng.random((S, S)) > 0.995).astype(np.float32) * 0.45)[..., None]
    put_tile(0, 1, a01, 0.42 + 0.26 * drape + 0.15 * nf + 0.12 * orn_l,
             0.80 - 0.18 * border + 0.10 * nf,
             0.03 + 0.42 * border, e01, n_str=4.5)

    # (1,1) Hood / scarf / glowing rune stole
    if gen_id in ("gen_archon_morthael", "gen_archon_nyxara"):
        rc = acc2 if gen_id == "gen_archon_morthael" else acc
        a11, e11, h11 = _draw_runes_tile(S, rc, stole, trim if gen_id == "gen_archon_morthael" else trim_hi, p["seed"] + 31)
        put_tile(1, 1, a11, h11, np.full((S, S), 0.72), np.full((S, S), 0.18),
                 e11 * (0.95 if gen_id == "gen_archon_morthael" else 0.55), n_str=5.0)
    else:
        nsc = _fbm(S, S, 4, 8, rng)
        fold = 0.5 + 0.5 * np.sin(ty * math.pi * 8.0 + nsc * 2.0)
        a11 = _lerp(stole * 0.62, stole * 1.28, (fold * 0.52 + nsc * 0.40)[..., None])
        put_tile(1, 1, a11, 0.45 + 0.24 * fold + 0.18 * nsc, 0.84 - 0.10 * fold, np.full((S, S), 0.02), None, n_str=4.5)

    # (2,1) Stitched leather grip/straps
    d1 = np.abs(((tx * 8.0 + ty * 8.0) % 1.0) - 0.5)
    d2 = np.abs(((tx * 8.0 - ty * 8.0) % 1.0) - 0.5)
    grv = 1.0 - _smoothstep(0.0, 0.07, np.minimum(d1, d2))
    nl = _fbm(S, S, 4, 14, rng)
    a21 = _lerp(leather * 0.72, leather * 1.40, (nl * 0.65 + (1.0 - grv) * 0.35)[..., None]) * (1.0 - 0.55 * grv)[..., None]
    put_tile(2, 1, a21, 0.60 + 0.15 * nl - 0.38 * grv, 0.62 + 0.16 * (1.0 - nl), np.full((S, S), 0.05), None, n_str=5.5)

    # (3,1) Sculpted face skin (subtle realistic shading)
    nsk = _fbm(S, S, 4, 12, rng)
    sub = 0.5 + 0.5 * np.sin((tx - 0.5) * math.pi)
    a31 = skin * (0.85 + 0.18 * nsk[..., None] + 0.10 * sub[..., None])
    e31 = np.zeros((S, S, 3), dtype=np.float32)
    if gen_id == "gen_archon_malakor_avatar":
        vc, _ = _voronoi_cracks(S, 14, rng, warp=(wx, wy), warp_amp=0.10)
        vm = 1.0 - _smoothstep(0.0, 0.014, vc)
        a31 = _lerp(a31, acc, (vm * 0.55)[..., None])
        e31 = acc * (vm * 0.42)[..., None]
    put_tile(3, 1, a31, 0.5 + 0.06 * nsk, np.full((S, S), 0.56) + 0.06 * (1.0 - nsk),
             np.full((S, S), 0.04 if gen_id != "gen_archon_malakor_avatar" else 0.12), e31, n_str=2.0)

    # (0,2) Dark obsidian weapon blade w/ RAZOR-SHARP glowing plasma edges & subtle fuller lightning!
    npb = _fbm(S, S, 4, 10, rng)
    edge_g = np.exp(-((np.abs(tx - 0.5) - 0.44) / 0.065) ** 2)
    spine_g = np.exp(-((tx - 0.5) / 0.055) ** 2) * (0.35 + 0.65 * (0.5 + 0.5 * np.sin(ty * math.pi * 16.0)) ** 3)
    arc = np.exp(-((tx - 0.5 + 0.18 * np.sin(ty * math.pi * 6.0 + npb * 3.5)) / 0.025) ** 2) * _smoothstep(0.42, 0.72, npb)
    gtot = _clamp01(edge_g * 0.92 + spine_g * 0.48 + arc * 0.65)
    a02 = _lerp(plate * 0.78, acc, _clamp01(gtot * 0.95)[..., None])
    a02 = _lerp(a02, acc_hot, _clamp01(edge_g * 0.32 + arc * 0.55)[..., None])
    e02 = acc * (gtot * 0.95)[..., None] + acc_hot * _clamp01(edge_g * 0.38 + arc * 0.55)[..., None]
    put_tile(0, 2, a02, 0.35 + 0.55 * (1.0 - np.abs(tx - 0.5) * 1.8) + 0.10 * npb,
             0.18 + 0.20 * (1.0 - gtot), 0.86 * (1.0 - 0.60 * gtot), e02, n_str=5.5)

    # (1,2) Intense eye slit / core gem / ember reactor
    rr = np.sqrt((tx - 0.5) ** 2 + (ty - 0.5) ** 2)
    core = 1.0 - _smoothstep(0.0, 0.48, rr)
    hot = 1.0 - _smoothstep(0.0, 0.22, rr)
    e_col = acc_hot if gen_id == "gen_archon_malakor_avatar" else acc
    e_hi = _c((1.0, 0.92, 0.80))
    a12 = _lerp(e_col * 0.85, e_hi, _clamp01(hot * 0.80)[..., None])
    e12 = _lerp(e_col * 0.95, e_hi * 1.10, _clamp01(core * 0.45 + hot * 0.75)[..., None])
    put_tile(1, 2, a12, 0.5 + 0.4 * core, np.full((S, S), 0.14), np.full((S, S), 0.08), e12, n_str=2.0)

    # (2,2) Faceted arcane crystal / lightning / secondary accent
    nc = _fbm(S, S, 4, 8, rng)
    fac = (np.floor(tx * 6.0 + ty * 2.0 + nc * 1.4) % 3.0) / 2.0
    st = _clamp01(np.exp(-((np.sin((tx * 4.5 + ty * 2.5 + nc) * math.pi)) / 0.16) ** 2))
    cm = acc2 if gen_id in ("gen_archon_morthael", "gen_archon_nyxara", "gen_archon_malakor_avatar") else acc
    cs = acc if gen_id == "gen_archon_morthael" else acc_hot
    put_tile(2, 2, _lerp(cm * 0.48, cs, (fac * 0.50 + st * 0.45)[..., None]),
             0.35 + 0.55 * fac + 0.10 * nc, 0.12 + 0.16 * (1.0 - fac), np.full((S, S), 0.22),
             _lerp(cm * 0.70, cs * 0.95, (fac * 0.40 + st * 0.60)[..., None]), n_str=6.5)

    # (3,2) Ridged obsidian horn / carved crown
    nh = _fbm(S, S, 4, 10, rng)
    rid = 0.5 + 0.5 * np.sin(ty * math.pi * 18.0 + nh * 1.5)
    flt = 0.5 + 0.5 * np.cos(tx * math.pi * 10.0)
    a32 = _lerp(plate * 0.58, plate_hi * 1.15, (rid * 0.42 + flt * 0.35 + nh * 0.22)[..., None])
    e32 = np.zeros((S, S, 3), dtype=np.float32)
    if gen_id == "gen_archon_malakor_avatar":
        a32 = _lerp(a32, trim_hi, (_smoothstep(0.62, 0.96, ty) * 0.65)[..., None])
    elif gen_id == "gen_archon_vorath":
        em = ((1.0 - rid) ** 6) * (1.0 - ty) * 0.55
        e32 = acc * em[..., None]
    put_tile(3, 2, a32, 0.35 + 0.45 * rid + 0.16 * flt, 0.34 + 0.26 * (1.0 - rid), np.full((S, S), 0.62), e32, n_str=7.5)

    # (0,3) Dark chestplate crest w/ antique filigree arch & thin glowing chevron
    cx = np.abs(tx - 0.5)
    chev = np.exp(-((np.abs(ty - (0.36 + cx * 0.68))) / 0.025) ** 2) * (cx < 0.34)
    diam = np.exp(-((cx + np.abs(ty - 0.62) * 0.85) / 0.055) ** 2)
    arch = np.exp(-((np.abs(ty - (0.76 - cx * cx * 1.4))) / 0.032) ** 2) * (cx < 0.46)
    a03 = _lerp(a00, trim_hi, _clamp01(arch * 0.90)[..., None])
    a03 = _lerp(a03, acc, _clamp01(chev * 0.95 + diam * 0.72)[..., None])
    a03 = _lerp(a03, acc_hot, _clamp01(diam * 0.50)[..., None])
    e03 = e00 + acc * _clamp01(chev * 0.85 + diam * 0.75)[..., None] + acc_hot * _clamp01(diam * 0.45)[..., None]
    put_tile(0, 3, a03, h00 + 0.26 * arch + 0.18 * diam - 0.22 * chev,
             r00 * (1.0 - 0.35 * arch), np.maximum(m00, arch * p["metal_trim"]), e03, n_str=8.0)

    # (1,3) Dark eclipse halo ring / accretion disk
    nhl = _fbm(S, S, 4, 8, rng)
    band = np.exp(-((ty - 0.5) / 0.18) ** 2)
    ihot = np.exp(-((ty - 0.5) / 0.055) ** 2)
    sw = 0.5 + 0.5 * np.sin((tx * 14.0 + nhl * 3.0) * math.pi)
    ha = acc2 if gen_id in ("gen_archon_nyxara", "gen_archon_malakor_avatar") else acc
    hb = acc if gen_id == "gen_archon_malakor_avatar" else acc_hot
    a13 = _lerp(_c((0.04, 0.03, 0.05)), ha, _clamp01(band * (0.60 + 0.35 * sw))[..., None])
    a13 = _lerp(a13, hb, _clamp01(ihot * 0.75)[..., None])
    e13 = ha * _clamp01(band * (0.65 + 0.35 * sw))[..., None] + hb * _clamp01(ihot * 0.90)[..., None]
    put_tile(1, 3, a13, 0.4 + 0.4 * band + 0.18 * sw, np.full((S, S), 0.20), np.full((S, S), 0.35), e13, n_str=4.5)

    # (2,3) HEAVY DARK IRON SLOTTED GRATE (72% thick forged iron, 28% narrow glowing recessed slits!)
    slots = (np.sin(tx * math.pi * 10.0) > 0.60).astype(np.float32)  # narrow 28% vertical slits!
    frame = ((ty > 0.20) & (ty < 0.80)).astype(np.float32)
    oslot = slots * frame
    gbg = _smoothstep(0.20, 0.50, ty) * (1.0 - _smoothstep(0.58, 0.82, ty))
    ng = _fbm(S, S, 3, 10, rng)
    iron = _lerp(plate * 0.85, plate_hi * 1.10, ng[..., None])
    a23 = _lerp(iron, acc, (oslot * 0.92)[..., None])
    a23 = _lerp(a23, acc_hot, (oslot * gbg * 0.65)[..., None])
    e23 = acc * (oslot * 0.88)[..., None] + acc_hot * (oslot * gbg * 0.65)[..., None]
    put_tile(2, 3, a23, 0.88 - 0.78 * oslot + 0.06 * ng, 0.38 + 0.22 * oslot, 0.88 * (1.0 - oslot), e23, n_str=9.0)

    # (3,3) Deep pitch-dark matte cavity
    put_tile(3, 3, np.full((S, S, 3), 0.018), np.full((S, S), 0.5), np.full((S, S), 0.95), np.zeros((S, S)), None, n_str=1.0)

    paths = {}
    for suffix, arr, mode in [("albedo", alb, "RGB"), ("normal", nrm, "RGB"), ("roughness", rgh, "L"),
                              ("metallic", met, "L"), ("emissive", emi, "RGB")]:
        fp = os.path.join(out_dir, f"{gen_id}_{suffix}.png")
        Image.fromarray(np.clip(arr * 255.0 + 0.5, 0, 255).astype(np.uint8), mode=mode).save(fp, optimize=True)
        paths[suffix] = fp
    return paths


# ---------------------------------------------------------------------------
# UV & High-Craft Organic Sculpted BMesh Toolkit
# ---------------------------------------------------------------------------
def _clamp_scalar(x, lo, hi):
    return lo if x < lo else (hi if x > hi else x)


def _tile_uv(tile, u, v):
    col, row = tile
    du = 1.0 / TILE_GRID
    return (
        col * du + UV_PAD + _clamp_scalar(u, 0.0, 1.0) * (du - 2.0 * UV_PAD),
        row * du + UV_PAD + _clamp_scalar(v, 0.0, 1.0) * (du - 2.0 * UV_PAD),
    )


class MeshSculptor:
    def __init__(self):
        self.bm = bmesh.new()
        self.uv_layer = self.bm.loops.layers.uv.new("UVMap")

    def _set_uv(self, face, uvs):
        for lp, uv in zip(face.loops, uvs):
            lp[self.uv_layer].uv = uv

    def loft(self, rings, tile, u_range=(0.0, 1.0), v_range=(0.0, 1.0),
             closed_u=True, cap_start=True, cap_end=True, smooth=True, cap_tile=None):
        n_rings, n_pts = len(rings), len(rings[0])
        vrings = [[self.bm.verts.new(Vector(p)) for p in r] for r in rings]
        u0, u1 = u_range
        v0, v1 = v_range
        for i in range(n_rings - 1):
            tv0 = v0 + (v1 - v0) * (i / max(1, n_rings - 1))
            tv1 = v0 + (v1 - v0) * ((i + 1) / max(1, n_rings - 1))
            limit = n_pts if closed_u else (n_pts - 1)
            for j in range(limit):
                jn = (j + 1) % n_pts
                tu0 = u0 + (u1 - u0) * (j / max(1, limit))
                tu1 = u0 + (u1 - u0) * ((j + 1) / max(1, limit))
                try:
                    f = self.bm.faces.new((vrings[i][j], vrings[i][jn], vrings[i + 1][jn], vrings[i + 1][j]))
                    f.smooth = smooth
                    self._set_uv(f, [_tile_uv(tile, tu0, tv0), _tile_uv(tile, tu1, tv0),
                                     _tile_uv(tile, tu1, tv1), _tile_uv(tile, tu0, tv1)])
                except ValueError:
                    pass
        ct = cap_tile if cap_tile is not None else tile
        if cap_start and closed_u and n_pts >= 3:
            cv = self.bm.verts.new(sum((v.co for v in vrings[0]), Vector()) / n_pts)
            for j in range(n_pts):
                try:
                    f = self.bm.faces.new((cv, vrings[0][(j + 1) % n_pts], vrings[0][j]))
                    f.smooth = False
                    self._set_uv(f, [_tile_uv(ct, 0.5, 0.5), _tile_uv(ct, 0.65, 0.5), _tile_uv(ct, 0.5, 0.65)])
                except ValueError:
                    pass
        if cap_end and closed_u and n_pts >= 3:
            cv = self.bm.verts.new(sum((v.co for v in vrings[-1]), Vector()) / n_pts)
            for j in range(n_pts):
                try:
                    f = self.bm.faces.new((cv, vrings[-1][j], vrings[-1][(j + 1) % n_pts]))
                    f.smooth = False
                    self._set_uv(f, [_tile_uv(ct, 0.5, 0.5), _tile_uv(ct, 0.5, 0.65), _tile_uv(ct, 0.65, 0.5)])
                except ValueError:
                    pass

    def add_ellipse_limb(self, stations, tile, segs=18, armor_facets=0, ridge_amp=0.0,
                         cap_start=True, cap_end=True, smooth=True, cap_tile=None):
        rings = []
        pts = [Vector(s[0]) for s in stations]
        for idx, st in enumerate(stations):
            c = pts[idx]
            rx, ry = st[1], st[2]
            yaw = st[3] if len(st) > 3 else 0.0
            spow = st[4] if len(st) > 4 else 1.0
            if idx == 0:
                tang = (pts[1] - pts[0]).normalized()
            elif idx == len(pts) - 1:
                tang = (pts[-1] - pts[-2]).normalized()
            else:
                tang = (pts[idx + 1] - pts[idx - 1]).normalized()
            ref = Vector((0, -1, 0)) if abs(tang.dot(Vector((0, -1, 0)))) < 0.92 else Vector((1, 0, 0))
            side = tang.cross(ref).normalized()
            fwd = side.cross(tang).normalized()
            rot = Quaternion(tang, yaw)
            side, fwd = rot @ side, rot @ fwd
            ring = []
            for j in range(segs):
                ang = (2.0 * math.pi * j) / segs
                ca, sa = math.cos(ang), math.sin(ang)
                if spow != 1.0:
                    ca = math.copysign(abs(ca) ** spow, ca)
                    sa = math.copysign(abs(sa) ** spow, sa)
                mod = 1.0 + (ridge_amp * math.cos(ang * armor_facets) if armor_facets > 0 else 0.0)
                ring.append(c + side * (ca * rx * mod) + fwd * (sa * ry * mod))
            rings.append(ring)
        self.loft(rings, tile, cap_start=cap_start, cap_end=cap_end, smooth=smooth, cap_tile=cap_tile)

    def add_tube_curve(self, points, radii, tile, segs=12, ridge_freq=0, ridge_amp=0.0,
                       smooth=True, cap_start=True, cap_end=True, closed=False):
        n = len(points)
        pts = [Vector(p) for p in points]
        rings, prev_n = [], None
        for i in range(n):
            if closed:
                tang = (pts[(i + 1) % n] - pts[(i - 1) % n]).normalized()
            elif i == 0:
                tang = (pts[1] - pts[0]).normalized()
            elif i == n - 1:
                tang = (pts[-1] - pts[-2]).normalized()
            else:
                tang = (pts[i + 1] - pts[i - 1]).normalized()
            if prev_n is None:
                ref = Vector((0, 0, 1)) if abs(tang.z) < 0.9 else Vector((1, 0, 0))
                bn = tang.cross(ref).normalized()
            else:
                bn = prev_n - tang * prev_n.dot(tang)
                if bn.length < 1e-5:
                    ref = Vector((0, 1, 0)) if abs(tang.y) < 0.9 else Vector((1, 0, 0))
                    bn = tang.cross(ref)
                bn.normalize()
            prev_n = bn
            nm = bn.cross(tang).normalized()
            r = radii[i] if isinstance(radii, (list, tuple)) else radii
            if ridge_freq > 0:
                r *= (1.0 + ridge_amp * math.sin((i / max(1, n - 1)) * math.pi * 2.0 * ridge_freq))
            rings.append([pts[i] + bn * (math.cos(2 * math.pi * j / segs) * r) + nm * (math.sin(2 * math.pi * j / segs) * r) for j in range(segs)])
        if closed:
            rings.append(rings[0])
        self.loft(rings, tile, closed_u=True, cap_start=(not closed and cap_start),
                  cap_end=(not closed and cap_end), smooth=smooth)

    def add_solid_panel(self, corners_front, thickness, tile_face, tile_trim=None, bevel_inset=0.0, push_dir=None):
        pts = [Vector(c) for c in corners_front]
        n = len(pts)
        normal = (pts[1] - pts[0]).cross(pts[2] - pts[0])
        if normal.length < 1e-6:
            return
        normal.normalize()
        if push_dir is not None and normal.dot(Vector(push_dir)) < 0:
            normal = -normal
            pts = list(reversed(pts))
        center = sum(pts, Vector()) / n
        back_pts = [p - normal * thickness for p in pts]
        st = tile_trim if tile_trim is not None else tile_face
        vf = [self.bm.verts.new(p) for p in pts]
        vb = [self.bm.verts.new(p) for p in back_pts]
        if bevel_inset > 0.0:
            vfm = [self.bm.verts.new(p + (center - p) * bevel_inset + normal * (thickness * 0.28)) for p in pts]
            fi = self.bm.faces.new(vfm)
            fi.smooth = True
            self._set_uv(fi, [_tile_uv(tile_face, 0.5 + 0.42 * math.cos(2 * math.pi * i / n),
                                                  0.5 + 0.42 * math.sin(2 * math.pi * i / n)) for i in range(n)])
            for i in range(n):
                jn = (i + 1) % n
                f1 = self.bm.faces.new((vf[i], vf[jn], vfm[jn], vfm[i]))
                f1.smooth = False
                self._set_uv(f1, [_tile_uv(st, 0.1, 0.1), _tile_uv(st, 0.9, 0.1), _tile_uv(st, 0.9, 0.9), _tile_uv(st, 0.1, 0.9)])
        else:
            ff = self.bm.faces.new(vf)
            ff.smooth = False
            self._set_uv(ff, [_tile_uv(tile_face, 0.5 + 0.42 * math.cos(2 * math.pi * i / n),
                                                 0.5 + 0.42 * math.sin(2 * math.pi * i / n)) for i in range(n)])
        fb = self.bm.faces.new(list(reversed(vb)))
        self._set_uv(fb, [_tile_uv(TILE_CAVITY_DARK, 0.5, 0.5) for _ in range(n)])
        for i in range(n):
            jn = (i + 1) % n
            fs = self.bm.faces.new((vb[i], vb[jn], vf[jn], vf[i]))
            fs.smooth = False
            self._set_uv(fs, [_tile_uv(st, 0.1, 0.1), _tile_uv(st, 0.9, 0.1), _tile_uv(st, 0.9, 0.9), _tile_uv(st, 0.1, 0.9)])

    def add_beveled_box(self, center, size, euler_xyz=(0, 0, 0), tile=TILE_PRIMARY_PLATE, bevel=0.014, segs=2, smooth=False):
        mat = Matrix.Translation(Vector(center)) @ Euler(euler_xyz, 'XYZ').to_matrix().to_4x4() @ Matrix.Diagonal((size[0], size[1], size[2], 1.0))
        ret = bmesh.ops.create_cube(self.bm, size=1.0, matrix=mat)
        edges = list({e for v in ret["verts"] for e in v.link_edges})
        orig_f = list({f for v in ret["verts"] for f in v.link_faces})
        if bevel > 0.0:
            bv = bmesh.ops.bevel(self.bm, geom=edges, offset=bevel, segments=segs, affect='EDGES', clamp_overlap=True)
            faces = list(set(orig_f) | set(bv.get("faces", [])))
        else:
            faces = orig_f
        inv = mat.inverted()
        for f in faces:
            if not f.is_valid:
                continue
            f.normal_update()
            f.smooth = smooth
            n = f.normal
            uvs = []
            for lp in f.loops:
                lc = inv @ lp.vert.co
                if abs(n.z) >= abs(n.x) and abs(n.z) >= abs(n.y):
                    uvs.append(_tile_uv(tile, lc.x + 0.5, lc.y + 0.5))
                elif abs(n.x) >= abs(n.y):
                    uvs.append(_tile_uv(tile, lc.y + 0.5, lc.z + 0.5))
                else:
                    uvs.append(_tile_uv(tile, lc.x + 0.5, lc.z + 0.5))
            self._set_uv(f, uvs)

    def add_uv_sphere(self, center, radii, segs=20, rings=12, tile=TILE_EYE_REACTOR, euler_xyz=(0, 0, 0), smooth=True):
        mat = Matrix.Translation(Vector(center)) @ Euler(euler_xyz, 'XYZ').to_matrix().to_4x4() @ Matrix.Diagonal((radii[0], radii[1], radii[2], 1.0))
        ret = bmesh.ops.create_uvsphere(self.bm, u_segments=segs, v_segments=rings, radius=1.0, matrix=mat)
        inv = mat.inverted()
        for f in {f for v in ret["verts"] for f in v.link_faces}:
            f.smooth = smooth
            uvs = []
            for lp in f.loops:
                lc = inv @ lp.vert.co
                uvs.append(_tile_uv(tile, 0.5 + math.atan2(lc.y, lc.x) / (2.0 * math.pi),
                                    0.5 + math.asin(_clamp_scalar(lc.z, -1.0, 1.0)) / math.pi))
            self._set_uv(f, uvs)

    def add_spike(self, base, tip, r_base, segs=7, tile=TILE_HORN_BONE, curve_offset=Vector((0, 0, 0)), steps=5):
        b, t, co = Vector(base), Vector(tip), Vector(curve_offset)
        pts = [b.lerp(t, i / steps) + co * (4.0 * (i / steps) * (1.0 - i / steps)) for i in range(steps + 1)]
        rads = [max(0.002, r_base * ((1.0 - i / steps) ** 0.85)) for i in range(steps + 1)]
        self.add_tube_curve(pts, rads, tile, segs=segs, smooth=False, cap_start=True, cap_end=False)

    def add_crystal(self, center, axis_vec, length, radius, segs=6, tile=TILE_CRYSTAL_ARC):
        ax = Vector(axis_vec).normalized()
        pts = [Vector(center) - ax * (length * 0.45), Vector(center) - ax * (length * 0.14),
               Vector(center) + ax * (length * 0.16), Vector(center) + ax * (length * 0.55)]
        self.add_tube_curve(pts, [0.002, radius * 0.92, radius, 0.002], tile, segs=segs, smooth=False, cap_start=False, cap_end=False)

    def add_ring_arc(self, center, normal, r_major, r_minor_x, r_minor_y, ang0, ang1,
                     segs_u=36, segs_v=10, tile=TILE_HALO_DISK, closed=False, jag=0.0):
        c, nm = Vector(center), Vector(normal).normalized()
        ref = Vector((1, 0, 0)) if abs(nm.x) < 0.85 else Vector((0, 1, 0))
        tx = ref.cross(nm).normalized()
        ty = nm.cross(tx).normalized()
        rings, cnt = [], segs_u if closed else segs_u + 1
        for i in range(cnt):
            ang = ang0 + (ang1 - ang0) * (i / segs_u)
            rad_v = tx * math.cos(ang) + ty * math.sin(ang)
            pc = c + rad_v * (r_major * (1.0 + jag * math.sin(ang * 9.0)))
            rings.append([pc + rad_v * (math.cos(2 * math.pi * j / segs_v) * r_minor_x) + nm * (math.sin(2 * math.pi * j / segs_v) * r_minor_y) for j in range(segs_v)])
        if closed:
            rings.append(rings[0])
        self.loft(rings, tile, closed_u=True, cap_start=not closed, cap_end=not closed, smooth=True)

    def add_draped_cape(self, anchor_top_fn, width_fn, length, sag_fn, wave_fn, tatter_fn,
                        thickness, nx=18, nz=20, tile_outer=TILE_CAPE_FABRIC,
                        tile_inner=TILE_CAVITY_DARK, tile_trim=TILE_TRIM_METAL):
        fg, bg = [], []
        for iz in range(nz + 1):
            tz = iz / nz
            fr, br = [], []
            for ix in range(nx + 1):
                tx = (ix / nx) * 2.0 - 1.0
                base = anchor_top_fn(tx)
                ws = width_fn(tz)
                x = base.x * ws
                z = base.z - tz * length - tatter_fn(tx) * (tz ** 2.2)
                y = base.y + sag_fn(tz, tx) + wave_fn(tz, tx)
                pt = Vector((x, y, z))
                fr.append(self.bm.verts.new(pt))
                br.append(self.bm.verts.new(pt + Vector((0.0, -thickness, 0.0))))
            fg.append(fr)
            bg.append(br)
        for iz in range(nz):
            v0, v1 = 1.0 - iz / nz, 1.0 - (iz + 1) / nz
            for ix in range(nx):
                u0, u1 = ix / nx, (ix + 1) / nx
                fo = self.bm.faces.new((fg[iz][ix], fg[iz][ix + 1], fg[iz + 1][ix + 1], fg[iz + 1][ix]))
                fo.smooth = True
                self._set_uv(fo, [_tile_uv(tile_outer, u0, v0), _tile_uv(tile_outer, u1, v0), _tile_uv(tile_outer, u1, v1), _tile_uv(tile_outer, u0, v1)])
                fi = self.bm.faces.new((bg[iz][ix + 1], bg[iz][ix], bg[iz + 1][ix], bg[iz + 1][ix + 1]))
                fi.smooth = True
                self._set_uv(fi, [_tile_uv(tile_inner, u1, v0), _tile_uv(tile_inner, u0, v0), _tile_uv(tile_inner, u0, v1), _tile_uv(tile_inner, u1, v1)])
        for ix in range(nx):
            self._set_uv(self.bm.faces.new((bg[0][ix], bg[0][ix + 1], fg[0][ix + 1], fg[0][ix])), [_tile_uv(tile_trim, 0.2, 0.2)] * 4)
            self._set_uv(self.bm.faces.new((fg[nz][ix], fg[nz][ix + 1], bg[nz][ix + 1], bg[nz][ix])), [_tile_uv(tile_outer, 0.5, 0.04)] * 4)
        for iz in range(nz):
            self._set_uv(self.bm.faces.new((fg[iz][0], fg[iz + 1][0], bg[iz + 1][0], bg[iz][0])), [_tile_uv(tile_trim, 0.2, 0.5)] * 4)
            self._set_uv(self.bm.faces.new((bg[iz][nx], bg[iz + 1][nx], fg[iz + 1][nx], fg[iz][nx])), [_tile_uv(tile_trim, 0.2, 0.5)] * 4)

    def add_wrap_skirt(self, z_top, length, r_top_x, r_top_y, r_bot_x, r_bot_y,
                       ang_start_deg=28.0, ang_end_deg=332.0, thickness=0.022,
                       nx=24, nz=14, folds=8, tile_outer=TILE_CAPE_FABRIC,
                       tile_inner=TILE_CAVITY_DARK, tile_trim=TILE_TRIM_METAL, tatter=0.05):
        """True 3D wrapping pleated robe/gown skirt open at front (-Y) by [ang_start, -ang_start]."""
        # angle 0 = -Y (front), +90 = +X, 180 = +Y (back)
        a0, a1 = math.radians(ang_start_deg), math.radians(ang_end_deg)
        fg, bg = [], []
        for iz in range(nz + 1):
            tz = iz / nz
            rx = r_top_x + (r_bot_x - r_top_x) * (tz ** 0.92)
            ry = r_top_y + (r_bot_y - r_top_y) * (tz ** 0.92)
            fr, br = [], []
            for ix in range(nx + 1):
                u = ix / nx
                ang = a0 + (a1 - a0) * u
                fl = 1.0 + 0.065 * tz * math.sin(u * math.pi * folds)
                px = math.sin(ang) * rx * fl
                py = -math.cos(ang) * ry * fl + 0.06 * tz * (1.0 - math.cos(ang)) * 0.5
                pz = z_top - tz * length - tatter * abs(math.sin(u * math.pi * 6.0)) * (tz ** 2.0)
                nrm_xy = Vector((math.sin(ang), -math.cos(ang), 0.0)).normalized()
                pt = Vector((px, py, pz))
                fr.append(self.bm.verts.new(pt))
                br.append(self.bm.verts.new(pt - nrm_xy * thickness))
            fg.append(fr)
            bg.append(br)
        for iz in range(nz):
            v0, v1 = 1.0 - iz / nz, 1.0 - (iz + 1) / nz
            for ix in range(nx):
                u0, u1 = ix / nx, (ix + 1) / nx
                fo = self.bm.faces.new((fg[iz][ix], fg[iz][ix + 1], fg[iz + 1][ix + 1], fg[iz + 1][ix]))
                fo.smooth = True
                self._set_uv(fo, [_tile_uv(tile_outer, u0, v0), _tile_uv(tile_outer, u1, v0), _tile_uv(tile_outer, u1, v1), _tile_uv(tile_outer, u0, v1)])
                fi = self.bm.faces.new((bg[iz][ix + 1], bg[iz][ix], bg[iz + 1][ix], bg[iz + 1][ix + 1]))
                fi.smooth = True
                self._set_uv(fi, [_tile_uv(tile_inner, u1, v0), _tile_uv(tile_inner, u0, v0), _tile_uv(tile_inner, u0, v1), _tile_uv(tile_inner, u1, v1)])
        for iz in range(nz):
            fl = self.bm.faces.new((fg[iz][0], fg[iz + 1][0], bg[iz + 1][0], bg[iz][0]))
            self._set_uv(fl, [_tile_uv(tile_trim, 0.2, 0.5)] * 4)
            fr = self.bm.faces.new((bg[iz][nx], bg[iz + 1][nx], fg[iz + 1][nx], fg[iz][nx]))
            self._set_uv(fr, [_tile_uv(tile_trim, 0.2, 0.5)] * 4)

    def add_blade(self, spine_pts, half_widths, half_thick, tile_core=TILE_BLADE_CORE, fuller_depth=0.38, serrated=0.0):
        n = len(spine_pts)
        pts = [Vector(p) for p in spine_pts]
        rings = []
        for i in range(n):
            tang = ((pts[1] - pts[0]) if i == 0 else ((pts[-1] - pts[-2]) if i == n - 1 else (pts[i + 1] - pts[i - 1]))).normalized()
            ref = Vector((0, -1, 0)) if abs(tang.dot(Vector((0, -1, 0)))) < 0.92 else Vector((1, 0, 0))
            w_dir = tang.cross(ref).normalized()
            t_dir = w_dir.cross(tang).normalized()
            hw, ht = half_widths[i], half_thick[i]
            ser = 1.0 + serrated * (1.0 if (i % 2 == 1 and 0 < i < n - 2) else 0.0)
            rings.append([
                pts[i] + w_dir * (hw * ser),
                pts[i] + w_dir * (hw * 0.34) + t_dir * ht,
                pts[i] + t_dir * (ht * (1.0 - fuller_depth)),
                pts[i] - w_dir * (hw * 0.34) + t_dir * ht,
                pts[i] - w_dir * (hw * ser),
                pts[i] - w_dir * (hw * 0.34) - t_dir * ht,
                pts[i] - t_dir * (ht * (1.0 - fuller_depth)),
                pts[i] + w_dir * (hw * 0.34) - t_dir * ht,
            ])
        self.loft(rings, tile_core, closed_u=True, cap_start=True, cap_end=True, smooth=False)

    def add_gauntlet_hand(self, wrist, forearm_dir, palm_normal, scale=1.0,
                          tile_plate=TILE_PRIMARY_PLATE, tile_trim=TILE_TRIM_METAL, curl=1.20, cupped=False):
        w = Vector(wrist)
        fd = Vector(forearm_dir).normalized()
        pn = Vector(palm_normal).normalized()
        pn = (pn - fd * pn.dot(fd)).normalized()
        side = fd.cross(pn).normalized()
        palm_c = w + fd * (0.055 * scale)
        r_mat = Matrix((side, pn, fd)).transposed().to_4x4()
        mat = Matrix.Translation(palm_c) @ r_mat @ Matrix.Diagonal((0.088 * scale, 0.036 * scale, 0.095 * scale, 1.0))
        ret = bmesh.ops.create_cube(self.bm, size=1.0, matrix=mat)
        edges = list({e for v in ret["verts"] for e in v.link_edges})
        orig_f = list({f for v in ret["verts"] for f in v.link_faces})
        bv = bmesh.ops.bevel(self.bm, geom=edges, offset=0.008 * scale, segments=1, affect='EDGES', clamp_overlap=True)
        for f in set(orig_f) | set(bv.get("faces", [])):
            if f.is_valid:
                f.smooth = True
                self._set_uv(f, [_tile_uv(tile_plate, 0.3 + 0.4 * (i in (1, 2)), 0.3 + 0.4 * (i >= 2)) for i in range(len(f.loops))])
        for fi, (ox, fl) in enumerate(zip([-0.033, -0.011, 0.011, 0.033], [0.072, 0.082, 0.077, 0.062])):
            kn = palm_c + fd * (0.046 * scale) + side * (ox * scale) - pn * (0.004 * scale)
            c1, c2 = ((0.35 + fi * 0.04, 0.65 + fi * 0.06) if cupped else (0.72 * curl, 1.48 * curl))
            p1 = kn + (fd * math.cos(c1) + pn * math.sin(c1)).normalized() * (fl * 0.55 * scale)
            p2 = p1 + (fd * math.cos(c2) + pn * math.sin(c2)).normalized() * (fl * 0.45 * scale)
            self.add_tube_curve([kn, p1, p2], [0.012 * scale, 0.010 * scale, 0.007 * scale],
                                tile_trim if fi == 0 else tile_plate, segs=6, smooth=True)
        tk = palm_c - fd * (0.008 * scale) + side * (0.048 * scale) + pn * (0.010 * scale)
        tp1 = tk + (fd * 0.55 + pn * 0.65 + side * (0.45 if cupped else -0.15)).normalized() * (0.042 * scale)
        tp2 = tp1 + (pn * 0.5 + fd * 0.4 - side * 0.3).normalized() * (0.032 * scale)
        self.add_tube_curve([tk, tp1, tp2], [0.014 * scale, 0.012 * scale, 0.008 * scale], tile_plate, segs=6, smooth=True)

    def add_pauldron_dome(self, center, side_sign, scale_xyz, tilt_rad, tile_outer, tile_trim,
                          tile_under=TILE_FLUTED_STEEL, layers=3, trim_outer=True):
        cx, cy, cz = center
        sx, sy, sz = scale_xyz
        for layer in range(layers):
            sc = 1.0 - layer * 0.08
            z_off = -layer * sz * 0.23
            x_off = side_sign * layer * sx * 0.13
            rings = []
            for iz in range(7):
                t = iz / 6.0
                rl = math.sin(math.pi * (0.16 + 0.74 * (1.0 - t)))
                ring = []
                for j in range(15):
                    u = (j / 14.0) * math.pi * 1.24 - math.pi * 0.62
                    px = side_sign * (0.035 + rl * sx * sc * (0.64 + 0.44 * math.cos(u * 0.8)))
                    py = math.sin(u) * sy * sc * rl * (1.0 + 0.10 * (1.0 - t))
                    pz = (t * sz * sc * 0.66) - (1.0 - math.cos(u)) * sz * 0.20
                    ca, sa = math.cos(tilt_rad * side_sign), math.sin(tilt_rad * side_sign)
                    ring.append(Vector((cx + x_off + px * ca - pz * sa, cy + py, cz + z_off + px * sa + pz * ca)))
                rings.append(ring)
            self.loft(rings, tile_outer if layer == 0 else tile_under, closed_u=False, cap_start=False, cap_end=False, smooth=True)
            if trim_outer:
                self.add_tube_curve([Vector(p) + Vector((side_sign * 0.010, 0, 0)) for p in rings[0]],
                                    0.015 * sc, tile_trim, segs=7, smooth=True)

    def add_arm_pair(self, shoulder_r, elbow_r, wrist_r, shoulder_l, elbow_l, wrist_l,
                     r_upper=0.088, r_fore=0.072, bulky=1.0,
                     tile_plate=TILE_PRIMARY_PLATE, tile_flute=TILE_FLUTED_STEEL,
                     tile_trim=TILE_TRIM_METAL, tile_under=TILE_UNDERSUIT,
                     cupped_left=False, hand_curl_r=1.25, hand_curl_l=1.15,
                     palm_r=Vector((0, -1, 0)), palm_l=Vector((0, -1, 0)), elbow_spikes=True):
        for idx, (sh, el, wr, pn, cupped, hcurl) in enumerate([
            (Vector(shoulder_r), Vector(elbow_r), Vector(wrist_r), Vector(palm_r), False, hand_curl_r),
            (Vector(shoulder_l), Vector(elbow_l), Vector(wrist_l), Vector(palm_l), cupped_left, hand_curl_l),
        ]):
            ss = -1.0 if idx == 0 else 1.0
            self.add_uv_sphere(sh, (r_upper * 1.15 * bulky, r_upper * 1.12 * bulky, r_upper * 1.05 * bulky), segs=16, rings=10, tile=tile_under)
            self.add_ellipse_limb([
                (sh, r_upper * 1.05 * bulky, r_upper * 1.00 * bulky, 0, 0.92),
                (sh.lerp(el, 0.5), r_upper * 0.98 * bulky, r_upper * 0.94 * bulky, 0, 0.90),
                (el, r_upper * 0.80 * bulky, r_upper * 0.78 * bulky, 0, 0.95),
            ], tile_under, segs=16)
            self.add_ellipse_limb([
                (sh.lerp(el, 0.24), r_upper * 1.14 * bulky, r_upper * 1.08 * bulky, 0, 0.86),
                (sh.lerp(el, 0.72), r_upper * 0.98 * bulky, r_upper * 0.94 * bulky, 0, 0.86),
            ], tile_flute, segs=14, armor_facets=4, ridge_amp=0.05, smooth=True)
            self.add_uv_sphere(el, (r_fore * 1.14 * bulky, r_fore * 1.10 * bulky, r_fore * 1.04 * bulky), segs=14, rings=9, tile=tile_trim)
            if elbow_spikes:
                od = Vector((ss * 0.75, 0.55, 0.25)).normalized()
                self.add_spike(el + od * (r_fore * 0.5), el + od * (r_fore * 2.15 * bulky), 0.026 * bulky, segs=6, tile=tile_plate)
            fd = (wr - el).normalized()
            self.add_ellipse_limb([
                (el + fd * 0.02, r_fore * 1.08 * bulky, r_fore * 1.04 * bulky, 0, 0.86),
                (el.lerp(wr, 0.45), r_fore * 1.10 * bulky, r_fore * 1.06 * bulky, 0, 0.84),
                (wr, r_fore * 0.88 * bulky, r_fore * 0.80 * bulky, 0, 0.88),
            ], tile_plate, segs=16, armor_facets=6, ridge_amp=0.04)
            self.add_tube_curve([wr + Vector((math.cos(2 * math.pi * k / 14) * r_fore * 0.92 * bulky,
                                              math.sin(2 * math.pi * k / 14) * r_fore * 0.86 * bulky, 0)) for k in range(14)],
                                0.013 * bulky, tile_trim, segs=7, closed=True)
            self.add_gauntlet_hand(wr, fd, pn, scale=bulky * (0.94 if cupped else 1.06),
                                   tile_plate=tile_plate, tile_trim=tile_trim, curl=hcurl, cupped=cupped)

    def add_armored_legs(self, stance_x=0.22, foot_fwd_r=-0.06, foot_fwd_l=0.06,
                         hip_z=1.12, knee_z=0.60, ankle_z=0.14, bulky=1.0, feminine=False,
                         tile_plate=TILE_PRIMARY_PLATE, tile_flute=TILE_FLUTED_STEEL,
                         tile_trim=TILE_TRIM_METAL, tile_under=TILE_UNDERSUIT):
        for ss, ff in [(-1.0, foot_fwd_r), (1.0, foot_fwd_l)]:
            hip = Vector((ss * (0.145 * (0.92 if feminine else bulky)), ff * 0.15, hip_z))
            knee = Vector((ss * (stance_x * 0.88), ff * 0.65 - 0.05, knee_z))
            ankle = Vector((ss * stance_x, ff, ankle_z))
            r_th = (0.118 if feminine else 0.132) * bulky
            r_kn = (0.088 if feminine else 0.104) * bulky
            r_an = (0.066 if feminine else 0.078) * bulky

            # Sculpted thigh cuisse (smooth anatomical taper!)
            self.add_ellipse_limb([
                (hip, r_th * 1.12, r_th * 1.14, 0, 0.94),
                (hip.lerp(knee, 0.45), r_th * 0.98, r_th * 1.02, 0, 0.92),
                (knee, r_kn * 0.94, r_kn * 0.98, 0, 0.94),
            ], tile_plate if not feminine else tile_flute, segs=18, smooth=True)
            # Rounded gothic poleyn kneepad shield!
            kp = knee + Vector((0, -r_kn * 0.88, 0.015))
            self.add_uv_sphere(kp, (r_kn * 0.85, r_kn * 0.56, r_kn * 0.95), segs=14, rings=10, tile=tile_trim)
            self.add_spike(kp + Vector((0, -r_kn * 0.42, 0.01)), kp + Vector((0, -r_kn * 1.05, 0.08)),
                           0.022 * bulky, segs=5, tile=tile_plate)
            # Sculpted calf & fluted shin greave
            self.add_ellipse_limb([
                (knee, r_kn * 1.06, r_kn * 1.08, 0, 0.90),
                (knee.lerp(ankle, 0.36), r_kn * 1.06, r_kn * 1.14, 0, 0.86),
                (knee.lerp(ankle, 0.68), r_an * 1.24, r_an * 1.30, 0, 0.88),
                (ankle + Vector((0, 0, 0.06)), r_an * 1.12, r_an * 1.18, 0, 0.90),
                (ankle, r_an * 1.04, r_an * 1.10, 0, 0.92),
            ], tile_flute, segs=18, armor_facets=6, ridge_amp=0.04, smooth=True)
            b_top = knee.lerp(ankle, 0.24)
            self.add_tube_curve([b_top + Vector((math.cos(2 * math.pi * k / 16) * r_kn * 1.12,
                                                 math.sin(2 * math.pi * k / 16) * r_kn * 1.16, 0)) for k in range(16)],
                                0.015 * bulky, tile_trim, segs=7, closed=True)
            # Sculpted arched sabaton boot (NO boxy rectangle!)
            yaw = -ss * 0.20
            fx, fy = math.sin(yaw), -math.cos(yaw)
            boot_pts = [
                (Vector((ankle.x - fx * 0.05, ankle.y - fy * 0.05, 0.055)), r_an * 0.98, 0.062, yaw, 0.85),
                (Vector((ankle.x + fx * 0.05, ankle.y + fy * 0.05, 0.068)), r_an * 1.06, 0.072, yaw, 0.84),
                (Vector((ankle.x + fx * 0.16, ankle.y + fy * 0.16, 0.050)), r_an * 0.92, 0.054, yaw, 0.82),
                (Vector((ankle.x + fx * 0.24, ankle.y + fy * 0.24, 0.032)), r_an * 0.56, 0.034, yaw, 0.88),
            ]
            # Orient boot rings horizontally along foot direction
            rings_b = []
            dir_v = Vector((fx, fy, 0.0)).normalized()
            side_v = Vector((-fy, fx, 0.0)).normalized()
            for bc, rx, rz, _, _ in boot_pts:
                rings_b.append([bc + side_v * (math.cos(2 * math.pi * j / 14) * rx) + Vector((0, 0, math.sin(2 * math.pi * j / 14) * rz)) for j in range(14)])
            self.loft(rings_b, tile_plate, closed_u=True, cap_start=True, cap_end=True, smooth=True)
            # Flat armored sole plate anchored at Z=0
            self.add_beveled_box(Vector((ankle.x + fx * 0.09, ankle.y + fy * 0.09, 0.014)),
                                 (r_an * 1.65, 0.28 * bulky, 0.028), euler_xyz=(0, 0, yaw),
                                 tile=tile_trim, bevel=0.008, segs=1, smooth=False)

    def add_torso(self, z_hip=1.10, z_waist=1.38, z_chest=1.74, z_sh=1.94,
                  shoulder_w=0.31, waist_w=0.18, chest_w=0.28, chest_d=0.19,
                  feminine=False, tile_chest=TILE_CHEST_CREST, tile_abs=TILE_FLUTED_STEEL,
                  tile_belt=TILE_TRIM_METAL, tile_back=TILE_PRIMARY_PLATE):
        self.add_ellipse_limb([
            (Vector((0, 0, z_hip - 0.04)), waist_w * 0.96, chest_d * 0.82, 0, 0.90),
            (Vector((0, 0, z_hip + 0.14)), waist_w * (1.18 if feminine else 1.10), chest_d * 0.92, 0, 0.90),
            (Vector((0, 0, z_waist)), waist_w * (0.84 if feminine else 1.00), chest_d * 0.84, 0, 0.92),
        ], tile_abs, segs=20, smooth=True)
        self.add_ellipse_limb([
            (Vector((0, 0, z_waist)), waist_w * (0.86 if feminine else 1.02), chest_d * 0.86, 0, 0.90),
            (Vector((0, -0.016, (z_waist + z_chest) * 0.5)), chest_w * 0.94, chest_d * 1.04, 0, 0.88),
            (Vector((0, -0.026, z_chest)), chest_w * 1.06, chest_d * 1.12, 0, 0.86),
            (Vector((0, -0.006, z_sh)), shoulder_w * 0.92, chest_d * 0.92, 0, 0.90),
        ], tile_back, segs=22, armor_facets=6, ridge_amp=0.03, smooth=True)
        # Sculpted curved chestplate emblem shell wrapping contour!
        chest_rings = []
        for iz in range(5):
            t = iz / 4.0
            zz = z_waist + 0.08 + t * (z_sh - z_waist - 0.12)
            ww = chest_w * (0.45 + 0.42 * math.sin(t * math.pi * 0.85))
            ring = []
            for j in range(11):
                u = (j / 10.0) * 2.0 - 1.0
                px = u * ww
                py = -chest_d * (1.16 - 0.24 * (u * u)) - 0.02 * math.sin(t * math.pi)
                ring.append(Vector((px, py, zz - 0.04 * (1.0 - abs(u)) * (1.0 - t))))
            chest_rings.append(ring)
        self.loft(chest_rings, tile_chest, closed_u=False, cap_start=False, cap_end=False, smooth=True)
        # Filigree upper & lower chest edge trim
        self.add_tube_curve(chest_rings[-1], 0.014, tile_belt, segs=7, smooth=True)
        self.add_tube_curve(chest_rings[0], 0.012, tile_belt, segs=7, smooth=True)
        # Heavy curved waist belt + sculpted buckle crest
        self.add_ellipse_limb([
            (Vector((0, -0.006, z_hip + 0.14)), waist_w * 1.24, chest_d * 1.02, 0, 0.88),
            (Vector((0, -0.006, z_hip + 0.22)), waist_w * 1.18, chest_d * 0.96, 0, 0.88),
        ], tile_belt, segs=20)
        self.add_crystal((0.0, -chest_d * 1.08, z_hip + 0.18), (0, 0, 1), 0.11, 0.044, segs=4, tile=tile_belt)
        # Neck
        self.add_ellipse_limb([
            (Vector((0, -0.005, z_sh - 0.02)), 0.105, 0.105, 0, 1.0),
            (Vector((0, -0.010, z_sh + 0.13)), 0.088, 0.092, 0, 1.0),
        ], TILE_UNDERSUIT, segs=16)

    def add_curved_tassets(self, z_top=1.28, r_x=0.24, r_y=0.20, length=0.46, count=6,
                           tile_plate=TILE_PRIMARY_PLATE, tile_trim=TILE_TRIM_METAL):
        """Curved overlapping pointed gothic hip tassets (NO chunky rectangular blocks!)."""
        angles = [-1.32, -0.82, -0.34, 0.34, 0.82, 1.32] if count == 6 else [-0.88, -0.36, 0.36, 0.88]
        for ang in angles:
            rings = []
            for iz in range(5):
                t = iz / 4.0  # 0=belt, 1=pointed tip
                flare = 1.0 + 0.32 * t
                hw = 0.28 * (1.0 - 0.65 * (t ** 1.5))
                ring = []
                for j in range(5):
                    u = (j / 4.0) * 2.0 - 1.0
                    a = ang + u * hw
                    px = math.sin(a) * r_x * flare
                    py = -math.cos(a) * r_y * flare
                    pz = z_top - t * length - 0.04 * (1.0 - abs(u)) * t
                    ring.append(Vector((px, py, pz)))
                rings.append(ring)
            self.loft(rings, tile_plate, closed_u=False, cap_start=False, cap_end=False, smooth=True)
            # Subtle inner dark layer
            in_r = [[Vector((p.x * 0.90, p.y * 0.90, p.z)) for p in r] for r in rings]
            self.loft(list(reversed(in_r)), TILE_CAVITY_DARK, closed_u=False, cap_start=False, cap_end=False, smooth=True)
            # Trim along upper & side edges
            self.add_tube_curve(rings[0], 0.014, tile_trim, segs=6, smooth=True)
            self.add_tube_curve([r[0] for r in rings], 0.010, tile_trim, segs=6, smooth=True)
            self.add_tube_curve([r[-1] for r in rings], 0.010, tile_trim, segs=6, smooth=True)

    def add_high_gothic_collar(self, z_base=1.94, radius_x=0.19, radius_y=0.16, height=0.22,
                               flare=0.10, tile_outer=TILE_PRIMARY_PLATE, tile_trim=TILE_TRIM_METAL,
                               arc_deg=250.0, slats=False):
        segs = 20
        half_a = math.radians(arc_deg * 0.5)
        rings = []
        for iz in range(6):
            t = iz / 5.0
            ring = []
            for j in range(segs + 1):
                u = (j / segs) * 2.0 - 1.0
                ang = u * half_a
                peak = 1.0 + 0.24 * math.cos(u * math.pi * 2.0) * t
                rx = radius_x + flare * (t ** 1.3)
                ry = radius_y + flare * 0.85 * (t ** 1.3)
                ring.append(Vector((math.sin(ang) * rx, math.cos(ang) * ry, z_base + height * t * peak)))
            rings.append(ring)
        self.loft(rings, tile_outer, closed_u=False, cap_start=False, cap_end=False, smooth=True)
        in_r = [[Vector((p.x * 0.93, p.y * 0.93, p.z + 0.008)) for p in r] for r in rings]
        self.loft(list(reversed(in_r)), TILE_FURNACE_GRATE if slats else TILE_CAVITY_DARK,
                  closed_u=False, cap_start=False, cap_end=False, smooth=True)
        self.add_tube_curve(rings[-1], 0.015, tile_trim, segs=7, smooth=True)

    def add_sculpted_head_and_face(self, center, scale=1.0, feminine=False,
                                   tile_skin=TILE_SKIN, tile_eye=TILE_EYE_REACTOR):
        """Smooth high-res anatomical head with cheekbones, chin, brow ridge, nose & recessed glowing eyes."""
        c = Vector(center)
        w = (0.096 if feminine else 0.112) * scale
        d = (0.112 if feminine else 0.125) * scale
        h = 0.155 * scale
        self.add_ellipse_limb([
            (c + Vector((0, -0.016 * scale, -h * 0.88)), w * 0.34, d * 0.42, 0, 0.98),
            (c + Vector((0, -0.014 * scale, -h * 0.56)), w * 0.68, d * 0.74, 0, 0.95),
            (c + Vector((0, -0.008 * scale, -h * 0.14)), w * 0.90, d * 0.94, 0, 0.96),
            (c + Vector((0, 0.002 * scale, h * 0.24)), w * 0.96, d * 1.00, 0, 0.98),
            (c + Vector((0, 0.010 * scale, h * 0.62)), w * 0.88, d * 0.94, 0, 1.00),
            (c + Vector((0, 0.018 * scale, h * 0.92)), w * 0.42, d * 0.52, 0, 1.00),
        ], tile_skin, segs=20, smooth=True)
        # Sculpted nose bridge + subtle dark mouth line
        self.add_uv_sphere(c + Vector((0, -d * 0.99, -0.008 * scale)),
                           (0.015 * scale, 0.028 * scale, 0.036 * scale), segs=10, rings=7, tile=tile_skin)
        self.add_beveled_box(c + Vector((0, -d * 0.80, -0.068 * scale)),
                             (0.044 * scale, 0.016 * scale, 0.009 * scale),
                             tile=TILE_STOLE_SCARF if feminine else TILE_CAVITY_DARK, bevel=0.002 * scale, segs=1, smooth=True)
        # Subtle dark eye-sockets, sharp angled brows & crisp glowing eyes
        for ss in (-1.0, 1.0):
            sock = c + Vector((ss * 0.038 * scale, -d * 0.92, 0.024 * scale))
            self.add_uv_sphere(sock, (0.025 * scale, 0.013 * scale, 0.016 * scale), segs=10, rings=6, tile=TILE_CAVITY_DARK)
            self.add_uv_sphere(sock + Vector((0, -0.007 * scale, 0)), (0.018 * scale, 0.009 * scale, 0.008 * scale),
                               segs=10, rings=6, tile=tile_eye, euler_xyz=(0, ss * -0.16, 0))
            self.add_beveled_box(c + Vector((ss * 0.040 * scale, -d * 0.92, 0.049 * scale)),
                                 (0.046 * scale, 0.016 * scale, 0.009 * scale),
                                 euler_xyz=(0, ss * -0.22, ss * -0.12), tile=TILE_CAVITY_DARK, bevel=0.002 * scale, segs=1)

    def finalize_object(self, name, mat, target_height=TARGET_HEIGHT):
        bmesh.ops.recalc_face_normals(self.bm, faces=self.bm.faces)
        sharp_angle = math.radians(56.0)
        for e in self.bm.edges:
            if len(e.link_faces) == 2 and e.calc_face_angle(0.0) > sharp_angle:
                e.smooth = False
        min_z = min(v.co.z for v in self.bm.verts)
        max_z = max(v.co.z for v in self.bm.verts)
        sc = target_height / max(1e-4, max_z - min_z)
        for v in self.bm.verts:
            v.co.z -= min_z
            v.co *= sc

        mesh = bpy.data.meshes.new(name)
        self.bm.to_mesh(mesh)
        self.bm.free()
        mesh.update()

        obj = bpy.data.objects.new(name, mesh)
        bpy.context.scene.collection.objects.link(obj)
        obj.data.materials.append(mat)
        obj.scale = (1.0, 1.0, 1.0)
        obj.rotation_euler = (0.0, 0.0, 0.0)
        obj.location = (0.0, 0.0, 0.0)

        mod = obj.modifiers.new("SharpCreases", "EDGE_SPLIT")
        mod.use_edge_angle = True
        mod.split_angle = math.radians(58.0)
        mod.use_edge_sharp = True
        bpy.context.view_layer.objects.active = obj
        obj.select_set(True)
        bpy.ops.object.modifier_apply(modifier=mod.name)

        tri = obj.modifiers.new("Tri", "TRIANGULATE")
        bpy.ops.object.modifier_apply(modifier=tri.name)

        zs = [v.co.z for v in obj.data.vertices]
        if abs(min(zs)) > 1e-5:
            for v in obj.data.vertices:
                v.co.z -= min(zs)
        obj.data.update()
        return obj


# ---------------------------------------------------------------------------
# The 6 Archon Generals (1:1 Portrait Fidelity & Clear Iconic Silhouettes)
# ---------------------------------------------------------------------------
def build_vorath(ms: MeshSculptor):
    ms.add_armored_legs(stance_x=0.23, foot_fwd_r=-0.08, foot_fwd_l=0.08, bulky=1.18)
    ms.add_torso(z_hip=1.12, z_waist=1.40, z_chest=1.76, z_sh=1.96,
                 shoulder_w=0.36, waist_w=0.20, chest_w=0.31, chest_d=0.21,
                 tile_chest=TILE_CHEST_CREST, tile_abs=TILE_PRIMARY_PLATE, tile_belt=TILE_TRIM_METAL)
    ms.add_curved_tassets(z_top=1.29, r_x=0.25, r_y=0.21, length=0.48, count=6,
                          tile_plate=TILE_PRIMARY_PLATE, tile_trim=TILE_TRIM_METAL)
    ms.add_high_gothic_collar(z_base=1.92, radius_x=0.21, radius_y=0.18, height=0.20, flare=0.09,
                              tile_outer=TILE_PRIMARY_PLATE, tile_trim=TILE_TRIM_METAL, arc_deg=280, slats=True)
    # Curved slotted front gorget
    ms.add_beveled_box((0.0, -0.175, 1.97), (0.24, 0.055, 0.13), euler_xyz=(-0.18, 0, 0),
                       tile=TILE_FURNACE_GRATE, bevel=0.014, segs=2, smooth=True)

    for ss in (-1.0, 1.0):
        ms.add_pauldron_dome((ss * 0.36, 0.0, 1.92), ss, (0.24, 0.25, 0.26), tilt_rad=0.20,
                             tile_outer=TILE_PRIMARY_PLATE, tile_trim=TILE_TRIM_METAL, layers=3)
        ms.add_spike((ss * 0.44, -0.02, 2.02), (ss * 0.56, 0.02, 2.38), 0.052, segs=7, tile=TILE_HORN_BONE,
                     curve_offset=(ss * -0.04, 0, 0.04))
        ms.add_spike((ss * 0.53, 0.02, 1.92), (ss * 0.72, 0.06, 2.15), 0.042, segs=6, tile=TILE_HORN_BONE)
        ms.add_spike((ss * 0.46, -0.14, 1.94), (ss * 0.56, -0.22, 2.14), 0.034, segs=6, tile=TILE_HORN_BONE)

    ms.add_arm_pair(
        shoulder_r=(-0.35, 0.0, 1.88), elbow_r=(-0.56, -0.08, 1.54), wrist_r=(-0.62, -0.24, 1.28),
        shoulder_l=(0.35, 0.0, 1.88), elbow_l=(0.48, 0.06, 1.52), wrist_l=(0.42, -0.10, 1.18),
        r_upper=0.105, r_fore=0.088, bulky=1.18,
        tile_plate=TILE_PRIMARY_PLATE, tile_flute=TILE_FLUTED_STEEL, tile_trim=TILE_TRIM_METAL,
        palm_r=Vector((0.8, -0.6, 0.0)), palm_l=Vector((-0.9, -0.3, 0.0)),
        hand_curl_r=1.35, hand_curl_l=1.55,
    )

    # Horned Obsidian Great-Helm
    hc = Vector((0.0, -0.01, 2.20))
    ms.add_ellipse_limb([
        (hc + Vector((0, -0.01, -0.16)), 0.104, 0.124, 0, 0.88),
        (hc + Vector((0, -0.015, -0.03)), 0.135, 0.155, 0, 0.84),
        (hc + Vector((0, 0.00, 0.11)), 0.136, 0.158, 0, 0.88),
        (hc + Vector((0, 0.015, 0.22)), 0.095, 0.115, 0, 0.96),
    ], TILE_PRIMARY_PLATE, segs=20, armor_facets=6, ridge_amp=0.04)
    ms.add_beveled_box(hc + Vector((0, -0.145, -0.06)), (0.145, 0.055, 0.155),
                       euler_xyz=(0.08, 0, 0), tile=TILE_FURNACE_GRATE, bevel=0.012, segs=1)
    ms.add_beveled_box(hc + Vector((0, -0.165, 0.03)), (0.040, 0.052, 0.25),
                       euler_xyz=(-0.08, 0, 0), tile=TILE_TRIM_METAL, bevel=0.009, segs=1)
    ms.add_spike(hc + Vector((0, -0.10, 0.15)), hc + Vector((0, -0.04, 0.36)), 0.038, segs=5, tile=TILE_HORN_BONE)
    ms.add_crystal(hc + Vector((0, -0.175, 0.105)), (0, 0, 1), 0.072, 0.024, segs=4, tile=TILE_EYE_REACTOR)
    for ss in (-1.0, 1.0):
        ms.add_beveled_box(hc + Vector((ss * 0.056, -0.154, 0.026)), (0.052, 0.020, 0.018),
                           euler_xyz=(0, ss * -0.28, ss * -0.18), tile=TILE_EYE_REACTOR, bevel=0.004, segs=1)
        ms.add_tube_curve([
            hc + Vector((ss * 0.11, -0.03, 0.09)), hc + Vector((ss * 0.24, 0.01, 0.18)),
            hc + Vector((ss * 0.29, 0.05, 0.34)), hc + Vector((ss * 0.22, 0.03, 0.50)),
            hc + Vector((ss * 0.15, -0.02, 0.60)),
        ], [0.050, 0.040, 0.030, 0.019, 0.005], TILE_HORN_BONE, segs=12, ridge_freq=5, ridge_amp=0.12)
        ms.add_spike(hc + Vector((ss * 0.12, -0.01, 0.06)), hc + Vector((ss * 0.28, 0.05, 0.20)), 0.026, segs=6, tile=TILE_HORN_BONE)

    ms.add_draped_cape(
        anchor_top_fn=lambda tx: Vector((tx * 0.36, 0.20, 1.92 - abs(tx) * 0.04)),
        width_fn=lambda tz: 1.0 + 0.78 * tz,
        length=1.70,
        sag_fn=lambda tz, tx: 0.12 + 0.32 * (tz ** 1.35),
        wave_fn=lambda tz, tx: 0.08 * math.sin(tx * math.pi * 2.5) * tz,
        tatter_fn=lambda tx: 0.14 * abs(math.sin(tx * math.pi * 3.5)),
        thickness=0.028, nx=18, nz=20,
        tile_outer=TILE_CAPE_FABRIC, tile_inner=TILE_CAVITY_DARK, tile_trim=TILE_TRIM_METAL,
    )

    # COLOSSAL CRIMSON PLASMA GREATSWORD held clearly OFF TO HIS RIGHT (-X) so head/horns shine 100%!
    grip = Vector((-0.62, -0.24, 1.28))
    sw_dir = Vector((-0.26, -0.18, 0.948)).normalized()
    ms.add_tube_curve([grip - sw_dir * 0.34, grip + sw_dir * 0.18], [0.028, 0.030], TILE_LEATHER, segs=10)
    ms.add_crystal(grip - sw_dir * 0.40, sw_dir, 0.15, 0.052, segs=5, tile=TILE_HORN_BONE)
    guard_c = grip + sw_dir * 0.22
    side_v = sw_dir.cross(Vector((0, -1, 0))).normalized()
    ms.add_spike(guard_c, guard_c + side_v * 0.30 + sw_dir * 0.12, 0.054, segs=5, tile=TILE_HORN_BONE)
    ms.add_spike(guard_c, guard_c - side_v * 0.30 + sw_dir * 0.12, 0.054, segs=5, tile=TILE_HORN_BONE)
    ms.add_crystal(guard_c - Vector((0, 0.035, 0)), sw_dir, 0.13, 0.044, segs=4, tile=TILE_EYE_REACTOR)
    b_pts = [guard_c + sw_dir * (0.04 + 1.38 * (k / 11.0)) for k in range(12)]
    b_w = [0.15, 0.18, 0.145, 0.155, 0.135, 0.13, 0.12, 0.105, 0.088, 0.068, 0.040, 0.008]
    b_t = [0.034, 0.036, 0.032, 0.030, 0.028, 0.026, 0.022, 0.019, 0.016, 0.012, 0.009, 0.004]
    ms.add_blade(b_pts, b_w, b_t, tile_core=TILE_BLADE_CORE, fuller_depth=0.40, serrated=0.18)


def build_nyxara(ms: MeshSculptor):
    ms.add_armored_legs(stance_x=0.17, foot_fwd_r=-0.04, foot_fwd_l=0.05, bulky=0.92, feminine=True,
                        tile_plate=TILE_PRIMARY_PLATE, tile_flute=TILE_FLUTED_STEEL, tile_trim=TILE_TRIM_METAL)
    ms.add_torso(z_hip=1.12, z_waist=1.40, z_chest=1.70, z_sh=1.90,
                 shoulder_w=0.25, waist_w=0.135, chest_w=0.22, chest_d=0.165, feminine=True,
                 tile_chest=TILE_CHEST_CREST, tile_abs=TILE_FLUTED_STEEL, tile_belt=TILE_TRIM_METAL,
                 tile_back=TILE_CAPE_FABRIC)
    # True 3D pleated split empire gown wrapping around sides/back!
    ms.add_wrap_skirt(z_top=1.22, length=1.18, r_top_x=0.18, r_top_y=0.15, r_bot_x=0.52, r_bot_y=0.42,
                      ang_start_deg=26.0, ang_end_deg=334.0, nx=20, nz=12, folds=10,
                      tile_outer=TILE_CAPE_FABRIC, tile_inner=TILE_STOLE_SCARF, tile_trim=TILE_TRIM_METAL, tatter=0.03)
    ms.add_draped_cape(
        anchor_top_fn=lambda tx: Vector((tx * 0.088, -0.170, 1.24)),
        width_fn=lambda tz: 1.0 + 0.30 * tz,
        length=0.86, sag_fn=lambda tz, tx: -0.05 * tz,
        wave_fn=lambda tz, tx: 0.016 * math.sin(tz * math.pi * 2.0),
        tatter_fn=lambda tx: 0.08 * (1.0 - abs(tx)),
        thickness=0.014, nx=8, nz=12,
        tile_outer=TILE_STOLE_SCARF, tile_inner=TILE_CAPE_FABRIC, tile_trim=TILE_TRIM_METAL,
    )
    ms.add_high_gothic_collar(z_base=1.88, radius_x=0.18, radius_y=0.14, height=0.28, flare=0.17,
                              tile_outer=TILE_PRIMARY_PLATE, tile_trim=TILE_TRIM_METAL, arc_deg=235)
    for ss in (-1.0, 1.0):
        ms.add_pauldron_dome((ss * 0.28, 0.0, 1.88), ss, (0.21, 0.20, 0.16), tilt_rad=-0.28,
                             tile_outer=TILE_FLUTED_STEEL, tile_trim=TILE_TRIM_METAL, layers=2)
        ms.add_spike((ss * 0.34, 0.0, 1.94), (ss * 0.56, 0.02, 2.06), 0.046, segs=5, tile=TILE_TRIM_METAL)
        ms.add_crystal((ss * 0.22, -0.14, 1.84), (0, 0, 1), 0.082, 0.025, segs=4, tile=TILE_CRYSTAL_ARC)

    ms.add_arm_pair(
        shoulder_r=(-0.27, 0.0, 1.86), elbow_r=(-0.44, -0.02, 1.54), wrist_r=(-0.48, -0.20, 1.32),
        shoulder_l=(0.27, 0.0, 1.86), elbow_l=(0.40, -0.16, 1.56), wrist_l=(0.28, -0.38, 1.58),
        r_upper=0.068, r_fore=0.056, bulky=0.90,
        tile_plate=TILE_FLUTED_STEEL, tile_flute=TILE_PRIMARY_PLATE, tile_trim=TILE_TRIM_METAL,
        cupped_left=True, palm_l=Vector((0.0, 0.2, 1.0)), palm_r=Vector((0.5, -0.7, 0.2)),
        hand_curl_r=1.30, elbow_spikes=False,
    )

    hc = Vector((0.0, -0.01, 2.15))
    ms.add_sculpted_head_and_face(hc, scale=0.98, feminine=True, tile_skin=TILE_SKIN, tile_eye=TILE_EYE_REACTOR)
    ms.add_uv_sphere(hc + Vector((0, 0.034, 0.040)), (0.114, 0.126, 0.136), segs=16, rings=10, tile=TILE_CAVITY_DARK)
    # Dark gothic hair temple framing + cheek-hugging braids
    for ss in (-1.0, 1.0):
        ms.add_tube_curve([
            hc + Vector((ss * 0.032, -0.105, 0.118)),
            hc + Vector((ss * 0.088, -0.068, 0.055)),
            hc + Vector((ss * 0.096, -0.042, -0.035)),
        ], [0.028, 0.030, 0.022], TILE_CAVITY_DARK, segs=8)
        ms.add_tube_curve([
            hc + Vector((ss * 0.090, 0.005, 0.035)), hc + Vector((ss * 0.112, -0.058, -0.10)),
            hc + Vector((ss * 0.108, -0.126, -0.26)), hc + Vector((ss * 0.095, -0.145, -0.44)),
        ], [0.025, 0.023, 0.019, 0.010], TILE_CAVITY_DARK, segs=8, ridge_freq=6, ridge_amp=0.18)
    c_ang = np.linspace(-1.45, 1.45, 15)
    ms.add_tube_curve([hc + Vector((math.sin(a) * 0.116, -math.cos(a) * 0.124, 0.095)) for a in c_ang],
                      0.015, TILE_TRIM_METAL, segs=7, smooth=True)
    for idx in (1, 3, 7, 11, 13):
        a = float(c_ang[idx])
        base = hc + Vector((math.sin(a) * 0.116, -math.cos(a) * 0.124, 0.10))
        ht = 0.22 if idx == 7 else (0.15 if idx in (3, 11) else 0.10)
        ms.add_spike(base, base + Vector((math.sin(a) * 0.03, -0.01, ht)), 0.020, segs=5, tile=TILE_HORN_BONE)

    halo_c = Vector((0.0, 0.18, 2.26))
    ms.add_ring_arc(halo_c, (0, -1, 0), r_major=0.33, r_minor_x=0.015, r_minor_y=0.015,
                    ang0=0, ang1=2.0 * math.pi, segs_u=32, segs_v=8, tile=TILE_HALO_DISK, closed=True)
    for k in range(9):
        ang = (2.0 * math.pi * k) / 9.0 + 0.2
        r_sh = 0.39 + (k % 2) * 0.045
        ms.add_crystal(halo_c + Vector((math.sin(ang) * r_sh, 0.02, math.cos(ang) * r_sh)),
                       (math.sin(ang), 0.1, math.cos(ang)), 0.14 + (k % 3) * 0.03, 0.036, segs=5, tile=TILE_HORN_BONE)

    bh_c = Vector((0.28, -0.44, 1.78))
    ms.add_uv_sphere(bh_c, (0.095, 0.095, 0.095), segs=18, rings=10, tile=TILE_CAVITY_DARK)
    ms.add_ring_arc(bh_c, Vector((0.22, -0.32, 0.92)).normalized(), r_major=0.175, r_minor_x=0.044, r_minor_y=0.008,
                    ang0=0, ang1=2.0 * math.pi, segs_u=28, segs_v=6, tile=TILE_HALO_DISK, closed=True)
    ms.add_ring_arc(bh_c, Vector((-0.38, -0.15, 0.91)).normalized(), r_major=0.225, r_minor_x=0.011, r_minor_y=0.005,
                    ang0=0, ang1=2.0 * math.pi, segs_u=26, segs_v=5, tile=TILE_CRYSTAL_ARC, closed=True)

    sg = Vector((-0.48, -0.20, 1.32))
    sd = Vector((-0.18, -0.14, 0.974)).normalized()
    ms.add_tube_curve([sg - sd * 0.72, sg + sd * 0.85], [0.014, 0.020], TILE_HORN_BONE, segs=10)
    s_top = sg + sd * 0.94
    ms.add_ring_arc(s_top, (0, -1, 0), r_major=0.088, r_minor_x=0.014, r_minor_y=0.014,
                    ang0=0, ang1=2.0 * math.pi, segs_u=24, segs_v=8, tile=TILE_TRIM_METAL, closed=True)
    ms.add_crystal(s_top, sd, 0.14, 0.032, segs=5, tile=TILE_EYE_REACTOR)

    ms.add_draped_cape(
        anchor_top_fn=lambda tx: Vector((tx * 0.28, 0.18, 1.88)),
        width_fn=lambda tz: 1.0 + 1.02 * tz,
        length=1.78, sag_fn=lambda tz, tx: 0.16 + 0.30 * (tz ** 1.35),
        wave_fn=lambda tz, tx: 0.08 * math.sin(tx * math.pi * 3.0) * tz,
        tatter_fn=lambda tx: 0.06 * abs(math.sin(tx * math.pi * 2.0)),
        thickness=0.022, nx=18, nz=20,
        tile_outer=TILE_CAPE_FABRIC, tile_inner=TILE_CAVITY_DARK, tile_trim=TILE_TRIM_METAL,
    )


def build_kralox(ms: MeshSculptor):
    ms.add_armored_legs(stance_x=0.28, foot_fwd_r=-0.06, foot_fwd_l=0.06, hip_z=1.10, bulky=1.34)
    ms.add_torso(z_hip=1.10, z_waist=1.38, z_chest=1.76, z_sh=1.98,
                 shoulder_w=0.44, waist_w=0.25, chest_w=0.38, chest_d=0.25,
                 tile_chest=TILE_CHEST_CREST, tile_abs=TILE_PRIMARY_PLATE, tile_belt=TILE_TRIM_METAL)
    # Molten iron-framed furnace reactor core in chest
    ms.add_ring_arc((0.0, -0.255, 1.66), (0, -1, 0), r_major=0.095, r_minor_x=0.022, r_minor_y=0.020,
                    ang0=0, ang1=2.0 * math.pi, segs_u=20, segs_v=8, tile=TILE_TRIM_METAL, closed=True)
    ms.add_uv_sphere((0.0, -0.245, 1.66), (0.076, 0.048, 0.076), segs=16, rings=10, tile=TILE_EYE_REACTOR)
    ms.add_curved_tassets(z_top=1.27, r_x=0.31, r_y=0.25, length=0.45, count=6,
                          tile_plate=TILE_PRIMARY_PLATE, tile_trim=TILE_TRIM_METAL)
    ms.add_high_gothic_collar(z_base=1.89, radius_x=0.26, radius_y=0.22, height=0.21, flare=0.06,
                              tile_outer=TILE_PRIMARY_PLATE, tile_trim=TILE_TRIM_METAL, arc_deg=310, slats=True)
    ms.add_beveled_box((0.0, -0.23, 1.97), (0.34, 0.075, 0.14), euler_xyz=(-0.10, 0, 0),
                       tile=TILE_FURNACE_GRATE, bevel=0.016, segs=2, smooth=True)

    for ss in (-1.0, 1.0):
        ms.add_pauldron_dome((ss * 0.44, 0.0, 1.94), ss, (0.29, 0.30, 0.28), tilt_rad=0.18,
                             tile_outer=TILE_PRIMARY_PLATE, tile_trim=TILE_TRIM_METAL,
                             tile_under=TILE_FURNACE_GRATE, layers=3)
        # Vented orange heat-grate inset strip on front curve of massive pauldron!
        ms.add_beveled_box((ss * 0.56, -0.18, 1.93), (0.14, 0.045, 0.15),
                           euler_xyz=(0.0, ss * 0.22, ss * 0.62), tile=TILE_FURNACE_GRATE, bevel=0.010, segs=1)
        ms.add_spike((ss * 0.56, -0.02, 2.02), (ss * 0.68, 0.02, 2.28), 0.056, segs=6, tile=TILE_PRIMARY_PLATE)
        ms.add_spike((ss * 0.54, 0.16, 1.98), (ss * 0.66, 0.24, 2.18), 0.042, segs=6, tile=TILE_PRIMARY_PLATE)
        st_b = Vector((ss * 0.28, 0.22, 1.96))
        st_t = Vector((ss * 0.42, 0.34, 2.52))
        ms.add_tube_curve([st_b, st_t], [0.072, 0.084], TILE_FURNACE_GRATE, segs=16, smooth=False)
        ms.add_tube_curve([st_t - Vector((0, 0, 0.04)), st_t + Vector((0, 0, 0.06))], [0.096, 0.106], TILE_TRIM_METAL, segs=16, smooth=False)
        ms.add_uv_sphere(st_t + Vector((0, 0, 0.02)), (0.065, 0.065, 0.040), segs=14, rings=8, tile=TILE_EYE_REACTOR)

    ms.add_arm_pair(
        shoulder_r=(-0.44, 0.0, 1.90), elbow_r=(-0.64, -0.06, 1.54), wrist_r=(-0.68, -0.26, 1.24),
        shoulder_l=(0.44, 0.0, 1.90), elbow_l=(0.62, 0.04, 1.54), wrist_l=(0.56, -0.14, 1.18),
        r_upper=0.125, r_fore=0.112, bulky=1.34,
        tile_plate=TILE_PRIMARY_PLATE, tile_flute=TILE_FLUTED_STEEL, tile_trim=TILE_TRIM_METAL,
        palm_r=Vector((0.8, -0.6, 0.0)), palm_l=Vector((-0.9, -0.3, 0.0)),
        hand_curl_r=1.40, hand_curl_l=1.55,
    )

    hc = Vector((0.0, -0.02, 2.22))
    ms.add_ellipse_limb([
        (hc + Vector((0, 0, -0.16)), 0.125, 0.145, 0, 0.88),
        (hc + Vector((0, -0.01, 0.02)), 0.155, 0.172, 0, 0.90),
        (hc + Vector((0, 0.01, 0.18)), 0.140, 0.155, 0, 0.96),
        (hc + Vector((0, 0.015, 0.26)), 0.075, 0.090, 0, 1.0),
    ], TILE_PRIMARY_PLATE, segs=20, smooth=True)
    ms.add_beveled_box(hc + Vector((0, -0.165, -0.04)), (0.19, 0.064, 0.175),
                       euler_xyz=(0.06, 0, 0), tile=TILE_FURNACE_GRATE, bevel=0.014, segs=2)
    ms.add_beveled_box(hc + Vector((0, -0.175, 0.085)), (0.24, 0.055, 0.052), tile=TILE_TRIM_METAL, bevel=0.012, segs=2)
    for dz, dy in [(0.24, 0.02), (0.20, -0.06), (0.18, 0.10)]:
        ms.add_spike(hc + Vector((0, dy, dz - 0.06)), hc + Vector((0, dy, dz + 0.11)), 0.026, segs=6, tile=TILE_TRIM_METAL)
    for ss in (-1.0, 1.0):
        ms.add_beveled_box(hc + Vector((ss * 0.062, -0.172, 0.032)), (0.052, 0.020, 0.020),
                           euler_xyz=(0, ss * -0.22, 0), tile=TILE_EYE_REACTOR, bevel=0.004, segs=1)
        ms.add_uv_sphere(hc + Vector((ss * 0.16, 0.0, 0.0)), (0.036, 0.056, 0.056), segs=14, rings=10, tile=TILE_TRIM_METAL)

    ms.add_draped_cape(
        anchor_top_fn=lambda tx: Vector((tx * 0.38, 0.24, 1.88)),
        width_fn=lambda tz: 1.0 + 0.62 * tz,
        length=1.44, sag_fn=lambda tz, tx: 0.14 + 0.24 * (tz ** 1.3),
        wave_fn=lambda tz, tx: 0.06 * math.sin(tx * math.pi * 2.0) * tz,
        tatter_fn=lambda tx: 0.10 * abs(math.sin(tx * math.pi * 3.0)),
        thickness=0.034, nx=16, nz=16,
        tile_outer=TILE_CAPE_FABRIC, tile_inner=TILE_CAVITY_DARK, tile_trim=TILE_TRIM_METAL,
    )

    # COLOSSAL MAGMA FORGE-HAMMER held OFF TO RIGHT (-X) SIDE, GROUNDED-HEROIC, 100% CLEAR OF FACE/CHEST!
    hg = Vector((-0.68, -0.26, 1.24))
    hd = Vector((-0.34, -0.22, -0.914)).normalized()  # heavy hammerhead resting down-outward OR raised wide!
    # Raise hammerhead outward-up to his right side (-X) clear of shoulder/head:
    hd = Vector((-0.38, -0.26, 0.888)).normalized()
    ms.add_tube_curve([hg - hd * 0.72, hg + hd * 0.68], [0.036, 0.042], TILE_LEATHER, segs=12)
    ms.add_beveled_box(hg - hd * 0.75, (0.10, 0.10, 0.10), tile=TILE_TRIM_METAL, bevel=0.016, segs=2)
    hh_c = hg + hd * 0.80
    yaw_h = math.atan2(hd.x, -hd.y)
    # Dark forged iron heavy chamfered hammerhead with narrow glowing ember band!
    ms.add_beveled_box(hh_c, (0.56, 0.34, 0.34), euler_xyz=(-0.22, -0.34, yaw_h),
                       tile=TILE_PRIMARY_PLATE, bevel=0.042, segs=2, smooth=False)
    rmat_h = Euler((-0.22, -0.34, yaw_h), 'XYZ').to_matrix()
    side_h = (rmat_h @ Vector((1, 0, 0))).normalized()
    for sgn in (-1.0, 1.0):
        ms.add_beveled_box(hh_c + side_h * (sgn * 0.27), (0.065, 0.25, 0.25),
                           euler_xyz=(-0.22, -0.34, yaw_h), tile=TILE_FURNACE_GRATE, bevel=0.016, segs=1)
    ms.add_beveled_box(hh_c, (0.36, 0.36, 0.075), euler_xyz=(-0.22, -0.34, yaw_h),
                       tile=TILE_EYE_REACTOR, bevel=0.008, segs=1)


def build_zephyra(ms: MeshSculptor):
    ms.add_armored_legs(stance_x=0.22, foot_fwd_r=-0.16, foot_fwd_l=0.14, hip_z=1.10, bulky=0.92, feminine=True,
                        tile_plate=TILE_PRIMARY_PLATE, tile_flute=TILE_FLUTED_STEEL, tile_trim=TILE_TRIM_METAL)
    ms.add_torso(z_hip=1.08, z_waist=1.37, z_chest=1.68, z_sh=1.88,
                 shoulder_w=0.24, waist_w=0.13, chest_w=0.215, chest_d=0.165, feminine=True,
                 tile_chest=TILE_CHEST_CREST, tile_abs=TILE_PRIMARY_PLATE, tile_belt=TILE_TRIM_METAL)
    for ss in (-1.0, 1.0):
        ms.add_beveled_box((ss * 0.19, -0.10, 1.24), (0.09, 0.06, 0.13), euler_xyz=(0, 0, ss * 0.3),
                           tile=TILE_LEATHER, bevel=0.014, segs=2, smooth=True)
        ms.add_pauldron_dome((ss * 0.27, 0.0, 1.86), ss, (0.18, 0.18, 0.15), tilt_rad=0.12,
                             tile_outer=TILE_PRIMARY_PLATE, tile_trim=TILE_TRIM_METAL, layers=2)
        ms.add_spike((ss * 0.34, 0.0, 1.92), (ss * 0.44, 0.02, 2.18), 0.034, segs=5, tile=TILE_TRIM_METAL)
        ms.add_crystal((ss * 0.38, -0.11, 1.54), (0, -0.4, 0.9), 0.085, 0.016, segs=4, tile=TILE_EYE_REACTOR)

    ms.add_arm_pair(
        shoulder_r=(-0.26, 0.0, 1.84), elbow_r=(-0.44, -0.16, 1.56), wrist_r=(-0.34, -0.34, 1.48),
        shoulder_l=(0.26, 0.0, 1.84), elbow_l=(0.46, 0.08, 1.54), wrist_l=(0.56, -0.02, 1.28),
        r_upper=0.068, r_fore=0.056, bulky=0.90,
        tile_plate=TILE_PRIMARY_PLATE, tile_flute=TILE_FLUTED_STEEL, tile_trim=TILE_TRIM_METAL,
        palm_r=Vector((0.2, -0.8, 0.4)), palm_l=Vector((-0.3, -0.6, -0.5)),
        hand_curl_r=1.35, hand_curl_l=1.35,
    )

    hc = Vector((0.0, -0.02, 2.13))
    ms.add_sculpted_head_and_face(hc, scale=0.98, feminine=True, tile_skin=TILE_SKIN, tile_eye=TILE_EYE_REACTOR)
    # Contoured sleek angular cyber half-mask covering upper face cleanly
    ms.add_ellipse_limb([
        (hc + Vector((0, -0.045, -0.022)), 0.098, 0.094, 0, 0.88),
        (hc + Vector((0, -0.056, 0.028)), 0.110, 0.105, 0, 0.86),
        (hc + Vector((0, -0.042, 0.100)), 0.106, 0.100, 0, 0.90),
    ], TILE_PRIMARY_PLATE, segs=18, armor_facets=6, ridge_amp=0.03)
    for ss in (-1.0, 1.0):
        ms.add_beveled_box(hc + Vector((ss * 0.045, -0.156, 0.026)), (0.046, 0.016, 0.014),
                           euler_xyz=(0, ss * -0.32, ss * -0.22), tile=TILE_EYE_REACTOR, bevel=0.003, segs=1)
        ms.add_uv_sphere(hc + Vector((ss * 0.058, -0.146, 0.072)), (0.008, 0.008, 0.008), segs=8, rings=6, tile=TILE_EYE_REACTOR)
    ms.add_beveled_box(hc + Vector((0, -0.072, -0.108)), (0.082, 0.052, 0.036), tile=TILE_FLUTED_STEEL, bevel=0.010, segs=2)

    # Snug tapered pointed burgundy assassin cowl-hood framing mask cleanly!
    hood_rings = []
    for iz in range(9):
        t = iz / 8.0
        ang_max = math.radians(136 - 24 * t)
        rx = 0.154 * (1.0 - 0.62 * (t ** 1.35))
        ry = 0.162 * (1.0 - 0.10 * t)
        ring = []
        for j in range(15):
            u = (j / 14.0) * 2.0 - 1.0
            a = u * ang_max
            px = math.sin(a) * rx
            py = math.cos(a) * ry + 0.01 + 0.24 * (t ** 1.8) - 0.055 * (1.0 - abs(u)) * (t * (1.0 - t) * 4.0)
            pz = -0.17 + 0.34 * math.sin(t * math.pi * 0.68) + (0.045 * (1.0 - abs(u)) if t > 0.35 else 0.0)
            ring.append(hc + Vector((px, py, pz)))
        hood_rings.append(ring)
    ms.loft(hood_rings, TILE_STOLE_SCARF, closed_u=False, cap_start=False, cap_end=False, smooth=True)
    ms.loft(list(reversed([[p + Vector((0, 0.008, -0.010)) for p in r] for r in hood_rings])),
            TILE_CAVITY_DARK, closed_u=False, cap_start=False, cap_end=False, smooth=True)

    # Layered asymmetric wrapped burgundy neck-scarf folds (no flat donut!)
    sc_pts1 = [Vector((math.cos(a) * 0.172, math.sin(a) * 0.152, 1.94 + 0.022 * math.sin(a))) for a in np.linspace(0, 2 * math.pi, 18)]
    sc_pts2 = [Vector((math.cos(a) * 0.188, math.sin(a) * 0.168, 1.89 - 0.026 * math.cos(a))) for a in np.linspace(0, 2 * math.pi, 18)]
    ms.add_tube_curve(sc_pts1, 0.036, TILE_STOLE_SCARF, segs=8, closed=True)
    ms.add_tube_curve(sc_pts2, 0.032, TILE_STOLE_SCARF, segs=8, closed=True)
    ms.add_draped_cape(
        anchor_top_fn=lambda tx: Vector((-0.08 + tx * 0.12, 0.14, 1.92)),
        width_fn=lambda tz: 1.0 + 0.75 * tz, length=0.60,
        sag_fn=lambda tz, tx: 0.25 + 0.52 * tz,
        wave_fn=lambda tz, tx: 0.14 * math.sin(tz * math.pi * 2.4 + tx),
        tatter_fn=lambda tx: 0.16 * abs(math.sin(tx * math.pi * 3.0)),
        thickness=0.020, nx=10, nz=16,
        tile_outer=TILE_STOLE_SCARF, tile_inner=TILE_CAPE_FABRIC, tile_trim=TILE_STOLE_SCARF,
    )
    for ss in (-1.0, 1.0):
        ms.add_draped_cape(
            anchor_top_fn=lambda tx, s=ss: Vector((s * 0.13 + tx * 0.08, 0.17, 1.32)),
            width_fn=lambda tz: 1.0 + 0.55 * tz, length=1.12,
            sag_fn=lambda tz, tx: 0.12 + 0.24 * (tz ** 1.35),
            wave_fn=lambda tz, tx, s=ss: s * 0.06 * tz + 0.04 * math.sin(tz * 6.0),
            tatter_fn=lambda tx: 0.14 * abs(math.cos(tx * math.pi * 2.5)),
            thickness=0.018, nx=9, nz=16,
            tile_outer=TILE_CAPE_FABRIC, tile_inner=TILE_CAVITY_DARK, tile_trim=TILE_TRIM_METAL,
        )

    rg = Vector((-0.34, -0.34, 1.48))
    rd = Vector((0.76, -0.36, -0.54)).normalized()
    ms.add_tube_curve([rg - rd * 0.14, rg + rd * 0.08], [0.020, 0.022], TILE_LEATHER, segs=8)
    ms.add_beveled_box(rg + rd * 0.10, (0.14, 0.032, 0.040), euler_xyz=(0.3, 0.5, 0.3), tile=TILE_TRIM_METAL, bevel=0.006, segs=1)
    rp = [rg + rd * (0.12 + 0.52 * (k / 10.0)) + Vector((0, -0.05 * math.sin(math.pi * k / 10.0), -0.09 * ((k / 10.0) ** 1.8))) for k in range(11)]
    ms.add_blade(rp, [0.042, 0.054, 0.058, 0.056, 0.052, 0.046, 0.038, 0.030, 0.022, 0.012, 0.004],
                 [0.013, 0.014, 0.014, 0.013, 0.012, 0.010, 0.009, 0.007, 0.006, 0.004, 0.002],
                 tile_core=TILE_BLADE_CORE, serrated=0.14)
    lg = Vector((0.56, -0.02, 1.28))
    ld = Vector((0.72, -0.32, -0.62)).normalized()
    ms.add_tube_curve([lg - ld * 0.14, lg + ld * 0.08], [0.020, 0.022], TILE_LEATHER, segs=8)
    lp = [lg + ld * (0.10 + 0.54 * (k / 10.0)) + Vector((-0.07 * math.sin(math.pi * k / 10.0), -0.06 * ((k / 10.0) ** 1.5), 0.05 * ((k / 10.0) ** 2.0))) for k in range(11)]
    ms.add_blade(lp, [0.044, 0.056, 0.060, 0.058, 0.054, 0.048, 0.040, 0.032, 0.022, 0.012, 0.004],
                 [0.013, 0.014, 0.014, 0.013, 0.012, 0.010, 0.009, 0.007, 0.006, 0.004, 0.002],
                 tile_core=TILE_BLADE_CORE, serrated=0.14)


def build_morthael(ms: MeshSculptor):
    ms.add_armored_legs(stance_x=0.18, foot_fwd_r=-0.03, foot_fwd_l=0.03, bulky=0.92,
                        tile_plate=TILE_PRIMARY_PLATE, tile_flute=TILE_FLUTED_STEEL, tile_trim=TILE_TRIM_METAL)
    ms.add_torso(z_hip=1.14, z_waist=1.42, z_chest=1.74, z_sh=1.94,
                 shoulder_w=0.28, waist_w=0.16, chest_w=0.25, chest_d=0.18,
                 tile_chest=TILE_CHEST_CREST, tile_abs=TILE_STOLE_SCARF, tile_belt=TILE_TRIM_METAL,
                 tile_back=TILE_CAPE_FABRIC)
    ms.add_wrap_skirt(z_top=1.28, length=1.24, r_top_x=0.20, r_top_y=0.17, r_bot_x=0.44, r_bot_y=0.36,
                      ang_start_deg=20.0, ang_end_deg=340.0, nx=26, nz=16, folds=10,
                      tile_outer=TILE_CAPE_FABRIC, tile_inner=TILE_CAVITY_DARK, tile_trim=TILE_TRIM_METAL, tatter=0.08)
    for ss in (-1.0, 1.0):
        ms.add_uv_sphere((ss * 0.18, -0.195, 1.80), (0.052, 0.028, 0.052), segs=16, rings=10, tile=TILE_TRIM_METAL)
        ms.add_uv_sphere((ss * 0.18, -0.212, 1.80), (0.022, 0.014, 0.022), segs=10, rings=8, tile=TILE_EYE_REACTOR)
        ms.add_draped_cape(
            anchor_top_fn=lambda tx, s=ss: Vector((s * 0.165 + tx * 0.052, -0.215, 1.76)),
            width_fn=lambda tz: 1.0 + 0.08 * tz, length=1.36,
            sag_fn=lambda tz, tx: -0.02 - 0.04 * tz,
            wave_fn=lambda tz, tx: 0.012 * math.sin(tz * math.pi * 2.0),
            tatter_fn=lambda tx: 0.05 * (1.0 - abs(tx)),
            thickness=0.014, nx=6, nz=16,
            tile_outer=TILE_STOLE_SCARF, tile_inner=TILE_CAPE_FABRIC, tile_trim=TILE_TRIM_METAL,
        )
    for ss in (-1.0, 1.0):
        ms.add_pauldron_dome((ss * 0.30, 0.0, 1.92), ss, (0.27, 0.24, 0.18), tilt_rad=-0.16,
                             tile_outer=TILE_TRIM_METAL, tile_trim=TILE_TRIM_METAL,
                             tile_under=TILE_PRIMARY_PLATE, layers=2)
        ms.add_spike((ss * 0.42, 0.0, 1.96), (ss * 0.60, 0.04, 2.06), 0.046, segs=5, tile=TILE_TRIM_METAL)
    ms.add_crystal((0.0, -0.22, 1.78), (0, 0, 1), 0.10, 0.036, segs=4, tile=TILE_TRIM_METAL)
    ms.add_crystal((0.0, -0.238, 1.78), (0, 0, 1), 0.068, 0.020, segs=4, tile=TILE_CRYSTAL_ARC)

    ms.add_arm_pair(
        shoulder_r=(-0.31, 0.0, 1.88), elbow_r=(-0.44, -0.06, 1.54), wrist_r=(-0.44, -0.26, 1.52),
        shoulder_l=(0.31, 0.0, 1.88), elbow_l=(0.45, -0.06, 1.56), wrist_l=(0.42, -0.28, 1.62),
        r_upper=0.078, r_fore=0.068, bulky=0.96,
        tile_plate=TILE_PRIMARY_PLATE, tile_flute=TILE_CAPE_FABRIC, tile_trim=TILE_TRIM_METAL,
        cupped_left=True, palm_r=Vector((0.9, -0.4, 0.0)), palm_l=Vector((-0.3, -0.8, 0.4)),
        hand_curl_r=1.35, elbow_spikes=False,
    )

    hc = Vector((0.0, -0.01, 2.15))
    ms.add_ellipse_limb([
        (hc + Vector((0, -0.02, -0.15)), 0.095, 0.115, 0, 0.88),
        (hc + Vector((0, -0.02, 0.0)), 0.118, 0.135, 0, 0.86),
        (hc + Vector((0, 0.0, 0.14)), 0.115, 0.132, 0, 0.90),
    ], TILE_PRIMARY_PLATE, segs=20, armor_facets=6, ridge_amp=0.03)
    ms.add_ellipse_limb([
        (hc + Vector((0, 0.04, -0.16)), 0.16, 0.16, 0, 0.92),
        (hc + Vector((0, 0.05, 0.06)), 0.18, 0.17, 0, 0.92),
        (hc + Vector((0, 0.07, 0.22)), 0.14, 0.15, 0, 0.96),
    ], TILE_CAPE_FABRIC, segs=18, cap_end=True)
    for ss in (-1.0, 1.0):
        ms.add_beveled_box(hc + Vector((ss * 0.044, -0.138, 0.025)), (0.044, 0.018, 0.016),
                           euler_xyz=(0, ss * -0.26, 0), tile=TILE_EYE_REACTOR, bevel=0.003, segs=1)
        ms.add_beveled_box(hc + Vector((ss * 0.048, -0.132, -0.045)), (0.009, 0.015, 0.112),
                           euler_xyz=(0, ss * 0.14, 0), tile=TILE_CRYSTAL_ARC, bevel=0.002, segs=1)
    ms.add_beveled_box(hc + Vector((0.0, -0.138, 0.088)), (0.012, 0.015, 0.085), tile=TILE_CRYSTAL_ARC, bevel=0.002, segs=1)

    cb = hc + Vector((0, 0, 0.14))
    cr_pts = [cb + Vector((math.cos(2 * math.pi * k / 20) * 0.132, math.sin(2 * math.pi * k / 20) * 0.140, 0)) for k in range(20)]
    ms.add_tube_curve(cr_pts, 0.025, TILE_HORN_BONE, segs=8, closed=True)
    ms.add_tube_curve([p + Vector((0, 0, 0.065)) for p in cr_pts], 0.015, TILE_TRIM_METAL, segs=7, closed=True)
    for ang, sh_len, r0 in [(0.0, 0.44, 0.036), (-0.52, 0.31, 0.028), (0.52, 0.31, 0.028),
                            (-1.12, 0.25, 0.026), (1.12, 0.25, 0.026), (-1.85, 0.20, 0.024), (1.85, 0.20, 0.024), (3.14, 0.22, 0.026)]:
        bp = cb + Vector((math.sin(ang) * 0.132, -math.cos(ang) * 0.138, 0.04))
        ms.add_spike(bp, bp + Vector((math.sin(ang) * 0.018, -math.cos(ang) * 0.018, sh_len)), r0, segs=5, tile=TILE_HORN_BONE)

    ms.add_draped_cape(
        anchor_top_fn=lambda tx: Vector((tx * 0.36, 0.20, 1.92)),
        width_fn=lambda tz: 1.0 + 0.80 * tz, length=1.74,
        sag_fn=lambda tz, tx: 0.16 + 0.28 * (tz ** 1.3),
        wave_fn=lambda tz, tx: 0.07 * math.sin(tx * math.pi * 3.5) * tz,
        tatter_fn=lambda tx: 0.12 * abs(math.cos(tx * math.pi * 4.5)),
        thickness=0.024, nx=18, nz=20,
        tile_outer=TILE_CAPE_FABRIC, tile_inner=TILE_CAVITY_DARK, tile_trim=TILE_TRIM_METAL,
    )

    sg = Vector((-0.44, -0.26, 1.52))
    sd = Vector((-0.06, -0.05, 0.996)).normalized()
    ms.add_tube_curve([sg - sd * 1.48, sg + sd * 0.56], [0.022, 0.028], TILE_HORN_BONE, segs=12)
    ms.add_tube_curve([sg + sd * 0.42, sg + sd * 0.62], [0.036, 0.052], TILE_TRIM_METAL, segs=10)
    cradle = sg + sd * 0.66
    for k in range(4):
        a = k * math.pi * 0.5 + 0.4
        ms.add_spike(cradle, cradle + Vector((math.cos(a) * 0.14, math.sin(a) * 0.14, 0.26)), 0.026, segs=5, tile=TILE_TRIM_METAL,
                     curve_offset=(math.cos(a) * 0.05, math.sin(a) * 0.05, -0.04))
    cc = cradle + Vector((0, 0, 0.28))
    ms.add_crystal(cc, (0.05, 0, 1), 0.28, 0.064, segs=6, tile=TILE_CRYSTAL_ARC)
    for off, ax, ln, rd, tl in [
        ((-0.11, -0.05, 0.08), (-0.3, -0.1, 1), 0.18, 0.038, TILE_EYE_REACTOR),
        ((0.12, -0.03, 0.05), (0.3, 0.1, 1), 0.20, 0.040, TILE_CRYSTAL_ARC),
        ((0.02, -0.11, 0.20), (0.1, -0.2, 1), 0.16, 0.034, TILE_EYE_REACTOR),
        ((-0.09, 0.09, -0.06), (-0.2, 0.2, 1), 0.15, 0.032, TILE_CRYSTAL_ARC),
        ((0.08, 0.10, 0.16), (0.2, 0.2, 1), 0.14, 0.030, TILE_EYE_REACTOR),
        ((-0.15, 0.02, 0.24), (-0.3, 0.0, 1), 0.13, 0.026, TILE_CRYSTAL_ARC),
        ((0.00, 0.00, 0.32), (0.0, 0.0, 1), 0.17, 0.034, TILE_EYE_REACTOR),
    ]:
        ms.add_crystal(cc + Vector(off), ax, ln, rd, segs=6, tile=tl)


def build_malakor(ms: MeshSculptor):
    ms.add_armored_legs(stance_x=0.25, foot_fwd_r=-0.07, foot_fwd_l=0.07, hip_z=1.12, bulky=1.22)
    ms.add_torso(z_hip=1.12, z_waist=1.40, z_chest=1.76, z_sh=1.96,
                 shoulder_w=0.38, waist_w=0.20, chest_w=0.33, chest_d=0.22,
                 tile_chest=TILE_CHEST_CREST, tile_abs=TILE_PRIMARY_PLATE, tile_belt=TILE_TRIM_METAL)
    ms.add_ring_arc((0.0, -0.255, 1.66), (0, -1, 0), r_major=0.092, r_minor_x=0.018, r_minor_y=0.018,
                    ang0=0, ang1=2.0 * math.pi, segs_u=22, segs_v=8, tile=TILE_TRIM_METAL, closed=True)
    ms.add_uv_sphere((0.0, -0.24, 1.66), (0.074, 0.044, 0.074), segs=16, rings=10, tile=TILE_EYE_REACTOR)
    ms.add_curved_tassets(z_top=1.29, r_x=0.27, r_y=0.22, length=0.49, count=6,
                          tile_plate=TILE_PRIMARY_PLATE, tile_trim=TILE_TRIM_METAL)
    ms.add_high_gothic_collar(z_base=1.92, radius_x=0.22, radius_y=0.18, height=0.23, flare=0.14,
                              tile_outer=TILE_PRIMARY_PLATE, tile_trim=TILE_TRIM_METAL, arc_deg=200)

    for ss in (-1.0, 1.0):
        ms.add_pauldron_dome((ss * 0.38, 0.0, 1.94), ss, (0.27, 0.27, 0.25), tilt_rad=0.12,
                             tile_outer=TILE_PRIMARY_PLATE, tile_trim=TILE_TRIM_METAL, layers=3)
        ms.add_spike((ss * 0.44, -0.02, 2.02), (ss * 0.68, 0.02, 2.28), 0.052, segs=6, tile=TILE_TRIM_METAL)
        ms.add_spike((ss * 0.48, 0.08, 1.96), (ss * 0.72, 0.14, 2.12), 0.042, segs=6, tile=TILE_HORN_BONE)
        ms.add_spike((ss * 0.42, -0.14, 1.98), (ss * 0.56, -0.22, 2.18), 0.034, segs=6, tile=TILE_TRIM_METAL)

    ms.add_arm_pair(
        shoulder_r=(-0.38, 0.0, 1.90), elbow_r=(-0.56, -0.04, 1.54), wrist_r=(-0.58, -0.22, 1.34),
        shoulder_l=(0.38, 0.0, 1.90), elbow_l=(0.54, -0.06, 1.56), wrist_l=(0.48, -0.22, 1.24),
        r_upper=0.106, r_fore=0.088, bulky=1.20,
        tile_plate=TILE_PRIMARY_PLATE, tile_flute=TILE_FLUTED_STEEL, tile_trim=TILE_TRIM_METAL,
        palm_r=Vector((0.9, -0.4, 0.0)), palm_l=Vector((-0.8, -0.5, 0.2)),
        hand_curl_r=1.38, hand_curl_l=1.45,
    )

    hc = Vector((0.0, -0.032, 2.20))
    ms.add_sculpted_head_and_face(hc, scale=1.08, feminine=False, tile_skin=TILE_SKIN, tile_eye=TILE_EYE_REACTOR)
    for ss in (-1.0, 1.0):
        ms.add_beveled_box(hc + Vector((ss * 0.115, -0.055, -0.035)), (0.046, 0.11, 0.155),
                           euler_xyz=(0, ss * -0.14, ss * 0.18), tile=TILE_PRIMARY_PLATE, bevel=0.008, segs=1)
        ms.add_beveled_box(hc + Vector((ss * 0.125, -0.088, -0.035)), (0.020, 0.055, 0.150),
                           euler_xyz=(0, ss * -0.14, ss * 0.18), tile=TILE_TRIM_METAL, bevel=0.005, segs=1)
    cb = hc + Vector((0, 0, 0.115))
    cr_pts = [cb + Vector((math.cos(2 * math.pi * k / 20) * 0.145, math.sin(2 * math.pi * k / 20) * 0.152, 0)) for k in range(20)]
    ms.add_tube_curve(cr_pts, 0.028, TILE_PRIMARY_PLATE, segs=8, closed=True)
    ms.add_tube_curve([p + Vector((0, 0, -0.015)) for p in cr_pts], 0.015, TILE_TRIM_METAL, segs=7, closed=True)
    ms.add_crystal(cb + Vector((0, -0.165, 0.04)), (0, 0, 1), 0.10, 0.032, segs=4, tile=TILE_EYE_REACTOR)
    for ang, ln in [(0.0, 0.34), (-0.58, 0.25), (0.58, 0.25), (-1.22, 0.21), (1.22, 0.21), (-2.1, 0.18), (2.1, 0.18)]:
        bp = cb + Vector((math.sin(ang) * 0.145, -math.cos(ang) * 0.150, 0.02))
        ms.add_spike(bp, bp + Vector((math.sin(ang) * 0.05, -math.cos(ang) * 0.03, ln)), 0.030, segs=5, tile=TILE_TRIM_METAL)

    halo_c = Vector((0.0, 0.22, 2.38))
    halo_n = Vector((0.08, -0.35, 0.93)).normalized()
    ms.add_ring_arc(halo_c, halo_n, r_major=0.52, r_minor_x=0.036, r_minor_y=0.014,
                    ang0=0, ang1=2.0 * math.pi, segs_u=34, segs_v=8, tile=TILE_HALO_DISK, closed=True, jag=0.05)
    ms.add_ring_arc(halo_c, halo_n, r_major=0.62, r_minor_x=0.014, r_minor_y=0.010,
                    ang0=0, ang1=2.0 * math.pi, segs_u=30, segs_v=6, tile=TILE_BLADE_CORE, closed=True, jag=0.09)
    tx = Vector((1, 0, 0)).cross(halo_n).normalized()
    ty = halo_n.cross(tx).normalized()
    for k in range(10):
        ang = (2.0 * math.pi * k) / 10.0 + 0.15
        ms.add_crystal(halo_c + (tx * math.cos(ang) + ty * math.sin(ang)) * (0.66 + (k % 2) * 0.06),
                       halo_n + tx * 0.4, 0.16 + (k % 3) * 0.03, 0.040, segs=5, tile=TILE_HORN_BONE)
    for k in range(4):
        a0 = k * math.pi * 0.5 + 0.3
        lpts = [halo_c + (tx * math.cos(a0 + s * 0.24) + ty * math.sin(a0 + s * 0.24)) * (0.48 + (0.14 if s % 2 == 0 else -0.05))
                + halo_n * (0.04 * (s % 2 - 0.5)) for s in range(6)]
        ms.add_tube_curve(lpts, [0.013, 0.015, 0.011, 0.014, 0.009, 0.004], TILE_CRYSTAL_ARC, segs=6)

    ms.add_draped_cape(
        anchor_top_fn=lambda tx: Vector((tx * 0.38, 0.22, 1.94)),
        width_fn=lambda tz: 1.0 + 0.96 * tz, length=1.82,
        sag_fn=lambda tz, tx: 0.18 + 0.32 * (tz ** 1.35),
        wave_fn=lambda tz, tx: 0.09 * math.sin(tx * math.pi * 3.0) * tz,
        tatter_fn=lambda tx: 0.15 * abs(math.sin(tx * math.pi * 3.5)),
        thickness=0.030, nx=16, nz=16,
        tile_outer=TILE_CAPE_FABRIC, tile_inner=TILE_CAVITY_DARK, tile_trim=TILE_TRIM_METAL,
    )

    # Razor Imperial Obsidian-and-Gold Halberd-Greatsword held cleanly off right (-X) side!
    hg = Vector((-0.58, -0.22, 1.34))
    hd = Vector((-0.32, -0.06, 0.946)).normalized()
    ms.add_tube_curve([hg - hd * 1.28, hg + hd * 0.44], [0.025, 0.030], TILE_HORN_BONE, segs=10)
    ms.add_spike(hg - hd * 1.26, hg - hd * 1.46, 0.032, segs=5, tile=TILE_TRIM_METAL)
    gc = hg + hd * 0.48
    sv = hd.cross(Vector((0, -1, 0))).normalized()
    ms.add_spike(gc, gc + sv * 0.26 + hd * 0.16, 0.046, segs=5, tile=TILE_TRIM_METAL, curve_offset=sv * 0.05)
    ms.add_spike(gc, gc - sv * 0.26 + hd * 0.16, 0.046, segs=5, tile=TILE_TRIM_METAL, curve_offset=-sv * 0.05)
    ms.add_crystal(gc - Vector((0, 0.036, 0)), hd, 0.13, 0.040, segs=4, tile=TILE_EYE_REACTOR)
    bp = [gc + hd * (0.04 + 0.96 * (k / 11.0)) for k in range(12)]
    ms.add_blade(bp, [0.082, 0.125, 0.122, 0.112, 0.102, 0.092, 0.080, 0.068, 0.054, 0.038, 0.022, 0.005],
                 [0.022, 0.024, 0.023, 0.021, 0.019, 0.017, 0.015, 0.013, 0.011, 0.008, 0.006, 0.003],
                 tile_core=TILE_BLADE_CORE, fuller_depth=0.42, serrated=0.14)


BUILDERS = {
    "gen_archon_vorath": build_vorath,
    "gen_archon_nyxara": build_nyxara,
    "gen_archon_kralox": build_kralox,
    "gen_archon_zephyra": build_zephyra,
    "gen_archon_morthael": build_morthael,
    "gen_archon_malakor_avatar": build_malakor,
}


# ---------------------------------------------------------------------------
# Blender Material Setup (1 Material named "model", Embedded 1024x1024 PBR)
# ---------------------------------------------------------------------------
def create_model_material(gen_id, tex_paths):
    mat = bpy.data.materials.new(name="model")
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    out.location = (600, 0)
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.location = (220, 0)
    bsdf.inputs["Emission Strength"].default_value = 1.45  # controlled dark-fantasy glow!
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])

    def load_img(path, colorspace):
        img = bpy.data.images.load(path, check_existing=False)
        img.name = os.path.basename(path)
        img.colorspace_settings.name = colorspace
        img.pack()
        return img

    t_alb = nt.nodes.new("ShaderNodeTexImage"); t_alb.image = load_img(tex_paths["albedo"], "sRGB")
    nt.links.new(t_alb.outputs["Color"], bsdf.inputs["Base Color"])

    t_nrm = nt.nodes.new("ShaderNodeTexImage"); t_nrm.image = load_img(tex_paths["normal"], "Non-Color")
    nn = nt.nodes.new("ShaderNodeNormalMap"); nn.inputs["Strength"].default_value = 1.25
    nt.links.new(t_nrm.outputs["Color"], nn.inputs["Color"])
    nt.links.new(nn.outputs["Normal"], bsdf.inputs["Normal"])

    t_rgh = nt.nodes.new("ShaderNodeTexImage"); t_rgh.image = load_img(tex_paths["roughness"], "Non-Color")
    nt.links.new(t_rgh.outputs["Color"], bsdf.inputs["Roughness"])

    t_met = nt.nodes.new("ShaderNodeTexImage"); t_met.image = load_img(tex_paths["metallic"], "Non-Color")
    nt.links.new(t_met.outputs["Color"], bsdf.inputs["Metallic"])

    t_emi = nt.nodes.new("ShaderNodeTexImage"); t_emi.image = load_img(tex_paths["emissive"], "sRGB")
    nt.links.new(t_emi.outputs["Color"], bsdf.inputs["Emission Color"])
    return mat


# ---------------------------------------------------------------------------
# Unity .meta Templates & Zero-Collision GUID Guard
# ---------------------------------------------------------------------------
FOLDER_META_TEMPLATE = """fileFormatVersion: 2
guid: {guid}
folderAsset: yes
DefaultImporter:
  externalObjects: {{}}
  userData: 
  assetBundleName: 
  assetBundleVariant: 
"""

FBX_META_TEMPLATE = """fileFormatVersion: 2
guid: {guid}
ModelImporter:
  serializedVersion: 24300
  internalIDToNameTable: []
  externalObjects: {{}}
  materials:
    materialImportMode: 2
    materialName: 0
    materialSearch: 1
    materialLocation: 1
    searchTexturesGlobally: 0
  animations:
    legacyGenerateAnimations: 4
    bakeSimulation: 0
    resampleCurves: 1
    optimizeGameObjects: 0
    removeConstantScaleCurves: 0
    motionNodeName: 
    animationImportErrors: 
    animationImportWarnings: 
    animationRetargetingWarnings: 
    animationDoRetargetingWarnings: 0
    importAnimatedCustomProperties: 0
    importConstraints: 0
    animationCompression: 1
    animationRotationError: 0.5
    animationPositionError: 0.5
    animationScaleError: 0.5
    animationWrapMode: 0
    extraExposedTransformPaths: []
    extraUserProperties: []
    clipAnimations: []
    isReadable: 0
  meshes:
    lODScreenPercentages: []
    globalScale: 1
    meshCompression: 0
    addColliders: 0
    useSRGBMaterialColor: 1
    sortHierarchyByName: 1
    importPhysicalCameras: 1
    importVisibility: 1
    importBlendShapes: 1
    importCameras: 0
    importLights: 0
    nodeNameCollisionStrategy: 1
    fileIdsGeneration: 2
    swapUVChannels: 0
    generateSecondaryUV: 0
    useFileUnits: 1
    keepQuads: 0
    weldVertices: 1
    bakeAxisConversion: 0
    preserveHierarchy: 0
    skinWeightsMode: 0
    maxBonesPerVertex: 4
    minBoneWeight: 0.001
    optimizeBones: 1
    generateMeshLods: 0
    meshLodGenerationFlags: 0
    maximumMeshLod: -1
    meshOptimizationFlags: -1
    indexFormat: 0
    secondaryUVAngleDistortion: 8
    secondaryUVAreaDistortion: 15.000001
    secondaryUVHardAngle: 88
    secondaryUVMarginMethod: 1
    secondaryUVMinLightmapResolution: 40
    secondaryUVMinObjectScale: 1
    secondaryUVPackMargin: 4
    useFileScale: 1
    strictVertexDataChecks: 0
  tangentSpace:
    normalSmoothAngle: 60
    normalImportMode: 0
    tangentImportMode: 3
    normalCalculationMode: 4
    legacyComputeAllNormalsFromSmoothingGroupsWhenMeshHasBlendShapes: 0
    blendShapeNormalImportMode: 1
    normalSmoothingSource: 0
  referencedClips: []
  importAnimation: 0
  humanDescription:
    serializedVersion: 3
    human: []
    skeleton: []
    armTwist: 0.5
    foreArmTwist: 0.5
    upperLegTwist: 0.5
    lowerLegTwist: 0.5
    armStretch: 0.05
    legStretch: 0.05
    feetSpacing: 0
    globalScale: 1
    rootMotionBoneName: 
    hasTranslationDoF: 0
    hasExtraRoot: 0
    skeletonHasParents: 1
  lastHumanDescriptionAvatarSource: {{instanceID: 0}}
  autoGenerateAvatarMappingIfUnspecified: 1
  animationType: 0
  humanoidOversampling: 1
  avatarSetup: 0
  addHumanoidExtraRootOnlyWhenUsingAvatar: 1
  importBlendShapeDeformPercent: 1
  remapMaterialsIfMaterialImportModeIsNone: 0
  additionalBone: 0
  userData: 
  assetBundleName: 
  assetBundleVariant: 
"""


def collect_existing_guids():
    guids = set()
    rx = re.compile(r"^guid:\s*([0-9a-fA-F]{32})\s*$", re.MULTILINE)
    for mp in ASSETS_ROOT.rglob("*.meta"):
        try:
            m = rx.search(mp.read_text(encoding="utf-8", errors="ignore"))
            if m:
                guids.add(m.group(1).lower())
        except OSError:
            pass
    return guids


def deterministic_unique_guid(rel_key, used_guids, own_meta_path=None):
    if own_meta_path is not None and own_meta_path.exists():
        m = re.search(r"^guid:\s*([0-9a-f]{32})\s*$", own_meta_path.read_text(encoding="utf-8"), re.MULTILINE)
        if m:
            g = m.group(1)
            used_guids.add(g)
            return g
    salt = 0
    while True:
        g = hashlib.sha256(f"PlanetDiscover/ArchonGeneralsAAA/{rel_key}#{salt}".encode("utf-8")).hexdigest()[:32].lower()
        if g not in used_guids:
            used_guids.add(g)
            return g
        salt += 1


# ---------------------------------------------------------------------------
# Balanced Dark-Studio EEVEE QA Renderer + 3x2 Contact Sheet
# ---------------------------------------------------------------------------
def _aim_object(obj, target):
    obj.rotation_euler = (Vector(target) - obj.location).to_track_quat("-Z", "Y").to_euler()


def render_qa_views(obj, gen_id, qa_tmp_dir):
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_EEVEE"
    scene.eevee.use_bloom = True
    scene.eevee.bloom_threshold = 0.95
    scene.eevee.bloom_intensity = 0.08
    scene.eevee.bloom_radius = 4.5
    scene.eevee.taa_render_samples = 16
    scene.view_settings.view_transform = "Filmic"
    scene.view_settings.look = "Medium High Contrast"
    scene.view_settings.exposure = 0.05

    world = bpy.data.worlds.new("QAWorld")
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs["Color"].default_value = (0.022, 0.024, 0.032, 1.0)
        bg.inputs["Strength"].default_value = 1.0
    scene.world = world

    bpy.ops.mesh.primitive_cylinder_add(vertices=48, radius=1.18, depth=0.06, location=(0, 0, -0.03))
    ped = bpy.context.active_object
    pmat = bpy.data.materials.new("QAPedestal")
    pmat.use_nodes = True
    pbsdf = pmat.node_tree.nodes["Principled BSDF"]
    pbsdf.inputs["Base Color"].default_value = (0.032, 0.034, 0.044, 1.0)
    pbsdf.inputs["Roughness"].default_value = 0.58
    pbsdf.inputs["Metallic"].default_value = 0.30
    ped.data.materials.append(pmat)

    ac = GENERAL_PALETTES[gen_id]["accent"]

    def add_area(name, loc, target, energy, color, size):
        ld = bpy.data.lights.new(name, "AREA")
        ld.energy, ld.color, ld.size = energy, color, size
        lo = bpy.data.objects.new(name, ld)
        scene.collection.objects.link(lo)
        lo.location = loc
        _aim_object(lo, target)
        return lo

    lights = [
        add_area("Key", (-2.6, -3.8, 2.9), (0, 0, 1.50), 148.0, (1.0, 0.94, 0.88), 2.7),
        add_area("Fill", (2.8, -2.7, 2.0), (0, 0, 1.40), 86.0, (0.74, 0.84, 1.0), 2.9),
        add_area("Rim", (2.1, 2.9, 2.7), (0, 0, 1.55), 165.0, ac, 2.4),
        add_area("RimL", (-2.5, 2.4, 2.2), (0, 0, 1.45), 95.0, (0.82, 0.78, 1.0), 2.2),
    ]

    cam_d = bpy.data.cameras.new("QACam")
    cam_d.lens = 50.0
    cam = bpy.data.objects.new("QACam", cam_d)
    scene.collection.objects.link(cam)
    scene.camera = cam

    scene.render.resolution_x, scene.render.resolution_y = 768, 920
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = "PNG"
    cam.location = (-1.55, -4.85, 1.60)
    _aim_object(cam, (-0.04, 0.0, 1.38))
    hero_png = os.path.join(qa_tmp_dir, f"{gen_id}_hero.png")
    scene.render.filepath = hero_png
    bpy.ops.render.render(write_still=True)

    scene.render.resolution_x, scene.render.resolution_y = 320, 380
    cam.location = (2.15, 4.55, 1.78)
    _aim_object(cam, (0.0, 0.0, 1.38))
    back_png = os.path.join(qa_tmp_dir, f"{gen_id}_back.png")
    scene.render.filepath = back_png
    bpy.ops.render.render(write_still=True)

    bpy.data.objects.remove(ped, do_unlink=True)
    for lo in lights:
        bpy.data.objects.remove(lo, do_unlink=True)
    bpy.data.objects.remove(cam, do_unlink=True)
    return hero_png, back_png


def compose_qa_sheet(entries, qa_out_path):
    cell_w, cell_h, pad, header_h, footer_h = 768, 920, 24, 90, 84
    cols, rows = 3, 2
    W = cols * cell_w + (cols + 1) * pad
    H = header_h + rows * (cell_h + footer_h) + (rows + 1) * pad
    sheet = Image.new("RGB", (W, H), (10, 11, 16))
    dr = ImageDraw.Draw(sheet)
    try:
        ft = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 34)
        fn = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 26)
        fs = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf", 19)
    except OSError:
        ft = fn = fs = ImageFont.load_default()
    dr.text((pad, 26), "ARCHON GENERALS — AAA 3D QA SHEET (Final · 2.65m · Blender 4.0.2 EEVEE)", fill=(235, 224, 210), font=ft)

    by_id = {e["id"]: e for e in entries}
    for idx, gid in enumerate(GENERALS_ORDER):
        r, c = idx // cols, idx % cols
        x0 = pad + c * (cell_w + pad)
        y0 = header_h + pad + r * (cell_h + footer_h + pad)
        dr.rounded_rectangle([x0 - 3, y0 - 3, x0 + cell_w + 3, y0 + cell_h + footer_h + 3],
                             radius=10, fill=(20, 21, 28), outline=(72, 62, 82), width=2)
        if gid not in by_id:
            continue
        info = by_id[gid]
        sheet.paste(Image.open(info["hero"]).convert("RGB"), (x0, y0))
        if info.get("back") and os.path.exists(info["back"]):
            bk = Image.open(info["back"]).convert("RGB").resize((200, 238), Image.Resampling.LANCZOS)
            bx, by = x0 + cell_w - 214, y0 + 14
            dr.rectangle([bx - 2, by - 2, bx + 202, by + 240], fill=(12, 12, 18), outline=(110, 90, 120), width=2)
            sheet.paste(bk, (bx, by))
            dr.text((bx + 8, by + 6), "REAR 3/4", fill=(210, 200, 220), font=fs)
        title, role = DISPLAY_TITLES[gid]
        ac = tuple(int(min(255, max(85, x * 255))) for x in GENERAL_PALETTES[gid]["accent"])
        dr.text((x0 + 18, y0 + cell_h + 12), title, fill=ac, font=fn)
        dr.text((x0 + 18, y0 + cell_h + 46),
                f"{gid}.fbx  ·  {info['tris']:,} tris  ·  {info['mb']:.2f} MB  ·  H={info['height']:.2f}m",
                fill=(206, 206, 218), font=fs)
        dr.text((x0 + cell_w - 290, y0 + cell_h + 17), role, fill=(155, 148, 168), font=fs)

    os.makedirs(os.path.dirname(os.path.abspath(qa_out_path)), exist_ok=True)
    sheet.save(qa_out_path, optimize=True)


# ---------------------------------------------------------------------------
# Main Pipeline
# ---------------------------------------------------------------------------
def parse_args():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    ap = argparse.ArgumentParser()
    ap.add_argument("--only", default="")
    ap.add_argument("--qa-out", default="")
    ap.add_argument("--no-qa", action="store_true")
    return ap.parse_args(argv)


def main():
    args = parse_args()
    targets = [g.strip() for g in args.only.split(",") if g.strip()] or list(GENERALS_ORDER)
    OUT_DIR.mkdir(parents=True, exist_ok=True)
    used_guids = collect_existing_guids()

    gen_dir_guid = deterministic_unique_guid("Models/ArchonBase/Generals", used_guids, OUT_DIR_META)
    with open(OUT_DIR_META, "w", encoding="utf-8", newline="\n") as fh:
        fh.write(FOLDER_META_TEMPLATE.format(guid=gen_dir_guid))

    qa_entries = []
    qa_tmp = tempfile.mkdtemp(prefix="archon_gen_qa_")
    try:
        for gid in targets:
            t0 = time.time()
            bpy.ops.wm.read_factory_settings(use_empty=True)
            with tempfile.TemporaryDirectory(prefix=f"archon_{gid}_") as tex_dir:
                tex_paths = generate_general_atlas(gid, tex_dir)
                mat = create_model_material(gid, tex_paths)

                ms = MeshSculptor()
                BUILDERS[gid](ms)
                obj = ms.finalize_object(gid, mat, target_height=TARGET_HEIGHT)

                tris = len(obj.data.polygons)
                verts = len(obj.data.vertices)
                zs = [v.co.z for v in obj.data.vertices]
                height = max(zs) - min(zs)

                fbx_path = OUT_DIR / f"{gid}.fbx"
                bpy.ops.object.select_all(action="DESELECT")
                obj.select_set(True)
                bpy.context.view_layer.objects.active = obj
                bpy.ops.export_scene.fbx(
                    filepath=str(fbx_path),
                    use_selection=True,
                    object_types={"MESH"},
                    bake_space_transform=True,
                    apply_scale_options="FBX_SCALE_ALL",
                    axis_forward="-Z",
                    axis_up="Y",
                    mesh_smooth_type="FACE",
                    use_mesh_modifiers=True,
                    add_leaf_bones=False,
                    path_mode="COPY",
                    embed_textures=True,
                )

                meta_path = OUT_DIR / f"{gid}.fbx.meta"
                guid = deterministic_unique_guid(f"Models/ArchonBase/Generals/{gid}.fbx", used_guids, meta_path)
                with open(meta_path, "w", encoding="utf-8", newline="\n") as fh:
                    fh.write(FBX_META_TEMPLATE.format(guid=guid))

                mb = fbx_path.stat().st_size / (1024.0 * 1024.0)
                print(f"[BUILT] {gid}: tris={tris:,} verts={verts:,} H={height:.3f}m "
                      f"size={mb:.2f}MB guid={guid} ({time.time()-t0:.1f}s)", flush=True)

                info = {"id": gid, "tris": tris, "verts": verts, "height": height, "mb": mb, "guid": guid}
                if args.qa_out and not args.no_qa:
                    hero_png, back_png = render_qa_views(obj, gid, qa_tmp)
                    info["hero"] = hero_png
                    info["back"] = back_png
                qa_entries.append(info)

        if args.qa_out and not args.no_qa and qa_entries:
            compose_qa_sheet(qa_entries, args.qa_out)
            print(f"[QA] Wrote contact sheet: {args.qa_out}", flush=True)
    finally:
        shutil.rmtree(qa_tmp, ignore_errors=True)

    print(f"[DONE] Generals.meta guid={gen_dir_guid} | count={len(qa_entries)}", flush=True)


if __name__ == "__main__":
    main()
