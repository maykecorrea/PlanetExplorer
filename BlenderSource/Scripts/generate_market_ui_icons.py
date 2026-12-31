#!/usr/bin/env python3
"""
Generate crisp 128x128 RGBA transparent UI icons + Unity Sprite .meta files
under Game/Assets/Resources/Textures/UI/Market/ (plus Market.meta when requested),
styled in anti-aliased champagne-gold (#E0BD5A) and warm ivory (#F2ECE0) metallic
bevels for the Obsidian AAA Global Market modal.

Original 4 icons (preserved untouched unless --regen-existing is passed):
  - icon_market_search.png, icon_market_mailbox.png,
    icon_market_tag.png, icon_market_stall.png

20 new icons:
  - Categories (9): cat_all, cat_equipment, cat_potions, cat_minerals,
    cat_gems, cat_food, cat_materials, cat_blueprints, cat_other
  - Equipment slots (5): slot_weapons, slot_shields, slot_armor,
    slot_accessories, slot_jewelry
  - Actions/signals (6): sort, deal_good, trend_up, trend_down, clock, check
"""

from __future__ import annotations

import argparse
import hashlib
import math
import re
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw, ImageFont

REPO_ROOT = Path(__file__).resolve().parents[2]
ASSETS_ROOT = REPO_ROOT / "Game" / "Assets"
UI_DIR = ASSETS_ROOT / "Resources" / "Textures" / "UI"
OUT_DIR = UI_DIR / "Market"
OUT_DIR_META = UI_DIR / "Market.meta"
QA_PATH = Path("/tmp/pe_market_icons_qa.png")
QA_20_PATH = Path(
    "/home/antigravity/.gemini/jetski/brain/v1/default/jetski_remote_agents_3p_devbox"
    "/983b108c-e908-451b-a069-fa2ba65ec636/market_sdf_20_icons_qa.png"
)

FINAL_SIZE = 128
SS = 8  # 8x supersampling (1024x1024 -> 128x128) for razor-smooth metallic bevels
WORK_SIZE = FINAL_SIZE * SS

GUID_RE = re.compile(r"^guid:\s*([0-9a-f]{32})\s*$", re.MULTILINE)


# ---------------------------------------------------------------------------
# Color palette (sRGB 0..1)
# ---------------------------------------------------------------------------
def _hex(h: str) -> np.ndarray:
    h = h.lstrip("#")
    return np.array([int(h[0:2], 16), int(h[2:4], 16), int(h[4:6], 16)], dtype=np.float32) / 255.0


GOLD_BASE = _hex("#E0BD5A")
GOLD_LIGHT = _hex("#F8E8B0")
GOLD_SPEC = _hex("#FFF8DC")
GOLD_MID = _hex("#CFA642")
GOLD_DARK = _hex("#7F5F1A")
GOLD_DEEP = _hex("#3E2D0B")

IVORY_BASE = _hex("#F2ECE0")
IVORY_LIGHT = _hex("#FFFFFF")
IVORY_MID = _hex("#DDD4C4")
IVORY_DARK = _hex("#9D917D")
IVORY_DEEP = _hex("#5B5244")

OBSIDIAN_GROOVE = _hex("#231B0E")
GLINT_WARM = _hex("#FFEFA8")


# ---------------------------------------------------------------------------
# Coordinate grid & SDF primitives (x right, y up, range [-1, 1])
# ---------------------------------------------------------------------------
def make_grid(size: int) -> tuple[np.ndarray, np.ndarray]:
    lin = np.linspace(-1.0 + 1.0 / size, 1.0 - 1.0 / size, size, dtype=np.float32)
    x, y = np.meshgrid(lin, -lin)  # y points UP
    return x, y


def rot(x: np.ndarray, y: np.ndarray, angle_rad: float) -> tuple[np.ndarray, np.ndarray]:
    c, s = math.cos(angle_rad), math.sin(angle_rad)
    return c * x + s * y, -s * x + c * y


def sd_circle(x: np.ndarray, y: np.ndarray, cx: float, cy: float, r: float) -> np.ndarray:
    return np.sqrt((x - cx) ** 2 + (y - cy) ** 2) - r


def sd_ring(x: np.ndarray, y: np.ndarray, cx: float, cy: float, r_mid: float, half_t: float) -> np.ndarray:
    return np.abs(np.sqrt((x - cx) ** 2 + (y - cy) ** 2) - r_mid) - half_t


def sd_rounded_box(
    x: np.ndarray, y: np.ndarray, cx: float, cy: float, hw: float, hh: float, r: float
) -> np.ndarray:
    dx = np.abs(x - cx) - (hw - r)
    dy = np.abs(y - cy) - (hh - r)
    ox = np.maximum(dx, 0.0)
    oy = np.maximum(dy, 0.0)
    return np.sqrt(ox * ox + oy * oy) + np.minimum(np.maximum(dx, dy), 0.0) - r


def sd_segment(
    x: np.ndarray, y: np.ndarray, ax: float, ay: float, bx: float, by: float
) -> tuple[np.ndarray, np.ndarray]:
    pax = x - ax
    pay = y - ay
    bax = bx - ax
    bay = by - ay
    denom = bax * bax + bay * bay
    h = np.clip((pax * bax + pay * bay) / denom, 0.0, 1.0)
    dx = pax - bax * h
    dy = pay - bay * h
    return np.sqrt(dx * dx + dy * dy), h


def sd_capsule(
    x: np.ndarray, y: np.ndarray, ax: float, ay: float, bx: float, by: float, r0: float, r1: float | None = None
) -> np.ndarray:
    d, h = sd_segment(x, y, ax, ay, bx, by)
    if r1 is None:
        return d - r0
    return d - (r0 + (r1 - r0) * h)


def sd_quad_bezier_approx(
    x: np.ndarray, y: np.ndarray, p0: tuple[float, float], p1: tuple[float, float], p2: tuple[float, float], samples: int = 40
) -> tuple[np.ndarray, np.ndarray]:
    ts = np.linspace(0.0, 1.0, samples + 1, dtype=np.float32)
    pts_x = (1 - ts) ** 2 * p0[0] + 2 * (1 - ts) * ts * p1[0] + ts ** 2 * p2[0]
    pts_y = (1 - ts) ** 2 * p0[1] + 2 * (1 - ts) * ts * p1[1] + ts ** 2 * p2[1]
    best_d = np.full_like(x, 1e9)
    best_t = np.zeros_like(x)
    for i in range(samples):
        d, h = sd_segment(x, y, float(pts_x[i]), float(pts_y[i]), float(pts_x[i + 1]), float(pts_y[i + 1]))
        mask = d < best_d
        best_d = np.where(mask, d, best_d)
        best_t = np.where(mask, ts[i] + (ts[i + 1] - ts[i]) * h, best_t)
    return best_d, best_t


def sd_arc(
    x: np.ndarray,
    y: np.ndarray,
    cx: float,
    cy: float,
    radius: float,
    ang_center: float,
    half_aperture: float,
) -> np.ndarray:
    # Rotated so arc center faces +Y
    lx, ly = rot(x - cx, y - cy, -ang_center + math.pi * 0.5)
    lx = np.abs(lx)
    sc_x = math.sin(half_aperture)
    sc_y = math.cos(half_aperture)
    k = sc_y * lx > sc_x * ly
    d_end = np.sqrt((lx - sc_x * radius) ** 2 + (ly - sc_y * radius) ** 2)
    d_mid = np.abs(np.sqrt(lx * lx + ly * ly) - radius)
    return np.where(k, d_end, d_mid)


def sd_polygon(x: np.ndarray, y: np.ndarray, verts: list[tuple[float, float]]) -> np.ndarray:
    n = len(verts)
    vx0, vy0 = verts[0]
    d2 = (x - vx0) ** 2 + (y - vy0) ** 2
    s = np.ones_like(x)
    for i in range(n):
        j = (i - 1) % n
        vix, viy = verts[i]
        vjx, vjy = verts[j]
        ex = vjx - vix
        ey = vjy - viy
        wx = x - vix
        wy = y - viy
        ee = ex * ex + ey * ey
        t = np.clip((wx * ex + wy * ey) / ee, 0.0, 1.0)
        bx = wx - ex * t
        by = wy - ey * t
        d2 = np.minimum(d2, bx * bx + by * by)

        c1 = y >= viy
        c2 = y < vjy
        c3 = ex * wy > ey * wx
        flip = (c1 & c2 & c3) | ((~c1) & (~c2) & (~c3))
        s = np.where(flip, -s, s)
    return s * np.sqrt(d2)


def sd_diamond(x: np.ndarray, y: np.ndarray, cx: float, cy: float, rx: float, ry: float) -> np.ndarray:
    verts = [(cx, cy + ry), (cx + rx, cy), (cx, cy - ry), (cx - rx, cy)]
    return sd_polygon(x, y, verts)


def sd_star4(x: np.ndarray, y: np.ndarray, cx: float, cy: float, r_outer: float, r_inner: float) -> np.ndarray:
    px = np.abs(x - cx)
    py = np.abs(y - cy)
    # 8-vertex concave star polygon
    verts = [
        (0.0, r_outer),
        (r_inner * 0.7071, r_inner * 0.7071),
        (r_outer, 0.0),
        (r_inner * 0.7071, -r_inner * 0.7071),
        (0.0, -r_outer),
        (-r_inner * 0.7071, -r_inner * 0.7071),
        (-r_outer, 0.0),
        (-r_inner * 0.7071, r_inner * 0.7071),
    ]
    _ = px, py
    return sd_polygon(x - cx, y - cy, [(vx, vy) for vx, vy in verts])


def smooth_min(a: np.ndarray, b: np.ndarray, k: float) -> np.ndarray:
    h = np.clip(0.5 + 0.5 * (b - a) / k, 0.0, 1.0)
    return b * (1.0 - h) + a * h - k * h * (1.0 - h)


def smoothstep(edge0: float, edge1: float, val: np.ndarray) -> np.ndarray:
    t = np.clip((val - edge0) / (edge1 - edge0), 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def aa_mask(sdf: np.ndarray, width: float = 0.004) -> np.ndarray:
    return np.clip(0.5 - sdf / width, 0.0, 1.0)


# ---------------------------------------------------------------------------
# Premultiplied RGBA Canvas & Analytic Metallic Bevel Shader
# ---------------------------------------------------------------------------
class Canvas:
    def __init__(self, size: int = WORK_SIZE) -> None:
        self.size = size
        self.rgb_pm = np.zeros((size, size, 3), dtype=np.float32)
        self.alpha = np.zeros((size, size), dtype=np.float32)

    def over(self, rgb: np.ndarray, alpha: np.ndarray) -> None:
        a = np.clip(alpha, 0.0, 1.0).astype(np.float32)
        inv = 1.0 - a
        self.rgb_pm = rgb * a[..., None] + self.rgb_pm * inv[..., None]
        self.alpha = a + self.alpha * inv

    def add_glow(self, rgb: np.ndarray, intensity: np.ndarray) -> None:
        g = np.clip(intensity, 0.0, 1.0).astype(np.float32)
        # Soft luminous premultiplied glow behind/over existing content
        new_a = np.clip(self.alpha + g * (1.0 - self.alpha), 0.0, 1.0)
        self.rgb_pm = np.clip(self.rgb_pm + rgb * g[..., None], 0.0, 1.0)
        self.alpha = new_a

    def multiply_shadow(self, amount: np.ndarray, color: np.ndarray = OBSIDIAN_GROOVE) -> None:
        s = np.clip(amount, 0.0, 1.0).astype(np.float32)
        target = color * self.alpha[..., None]
        self.rgb_pm = self.rgb_pm * (1.0 - s[..., None]) + target * s[..., None]

    def downsample(self, out_size: int = FINAL_SIZE) -> Image.Image:
        # Premultiplied Lanczos downsample prevents any dark edge haloing.
        channels = []
        for c in range(3):
            img_c = Image.fromarray(self.rgb_pm[..., c], mode="F")
            channels.append(np.asarray(img_c.resize((out_size, out_size), Image.Resampling.LANCZOS), dtype=np.float32))
        img_a = Image.fromarray(self.alpha, mode="F")
        a_out = np.clip(np.asarray(img_a.resize((out_size, out_size), Image.Resampling.LANCZOS), dtype=np.float32), 0.0, 1.0)
        pm_out = np.stack(channels, axis=-1)
        pm_out = np.clip(pm_out, 0.0, a_out[..., None])

        rgb = np.zeros_like(pm_out)
        valid = a_out > 1e-4
        rgb[valid] = np.clip(pm_out[valid] / a_out[valid, None], 0.0, 1.0)

        # Bleed nearby RGB slightly into semi-zero alpha texels only when alpha > 0
        out = np.zeros((out_size, out_size, 4), dtype=np.uint8)
        out[..., :3] = np.round(rgb * 255.0).astype(np.uint8)
        out[..., 3] = np.round(a_out * 255.0).astype(np.uint8)
        # Ensure completely transparent pixels have zero RGB noise
        out[out[..., 3] == 0] = 0
        return Image.fromarray(out, mode="RGBA")


def shade_metallic_bevel(
    sdf: np.ndarray,
    y_grid: np.ndarray,
    x_grid: np.ndarray,
    bevel_w: float,
    palette: str = "gold",
    dome: float = 0.65,
    brushed_angle: float = 0.5,
    env_bias: float = 0.0,
) -> tuple[np.ndarray, np.ndarray]:
    """
    Compute analytic 3D beveled metallic shading from an SDF.
    Returns (rgb [H,W,3], alpha [H,W]).
    """
    alpha = aa_mask(sdf, 0.004)
    # Normalized interior depth 0 (edge) -> 1 (plateau)
    depth = np.clip(-sdf / max(bevel_w, 1e-5), 0.0, 1.0)
    # Smooth curved bevel profile (chamfer-rounded)
    height = (1.0 - (1.0 - depth) ** 2.1) * dome + depth * (1.0 - dome) * 0.65

    # Spatial derivatives for normal vector (pixel step is 2.0 / WORK_SIZE)
    step = 2.0 / WORK_SIZE
    dh_dy, dh_dx = np.gradient(height, step)
    dh_dy = -dh_dy  # meshgrid row increases as y decreases
    scale = max(bevel_w, 0.02) * 1.45
    nx = -dh_dx * scale
    ny = -dh_dy * scale
    nz = np.ones_like(height) * 1.0
    nlen = np.sqrt(nx * nx + ny * ny + nz * nz)
    nx /= nlen
    ny /= nlen
    nz /= nlen

    # Key light top-left, rim light bottom-right
    l1 = np.array([-0.46, 0.66, 0.59], dtype=np.float32)
    l1 /= np.linalg.norm(l1)
    l2 = np.array([0.62, -0.52, 0.58], dtype=np.float32)
    l2 /= np.linalg.norm(l2)

    diff1 = np.clip(nx * l1[0] + ny * l1[1] + nz * l1[2], 0.0, 1.0)
    diff2 = np.clip(nx * l2[0] + ny * l2[1] + nz * l2[2], 0.0, 1.0)

    # Half-vectors for crisp Blinn-Phong metallic specular
    h1 = l1 + np.array([0.0, 0.0, 1.0], dtype=np.float32)
    h1 /= np.linalg.norm(h1)
    spec1 = np.clip(nx * h1[0] + ny * h1[1] + nz * h1[2], 0.0, 1.0)

    h2 = l2 + np.array([0.0, 0.0, 1.0], dtype=np.float32)
    h2 /= np.linalg.norm(h2)
    spec2 = np.clip(nx * h2[0] + ny * h2[1] + nz * h2[2], 0.0, 1.0)

    # Subtle diagonal brushed sheen band
    bx, by = rot(x_grid, y_grid, brushed_angle)
    aniso_wave = 0.025 * np.sin(by * 140.0) * (1.0 - np.abs(bx) * 0.25)
    sheen = np.exp(-((bx * 0.85 - by * 0.55 - 0.14 - env_bias) ** 2) / 0.16)

    # Fresnel edge catchlight (makes obsidian silhouette super crisp!)
    fresnel = (1.0 - nz) ** 1.85
    edge_lip = smoothstep(0.0, 0.28, depth) * (1.0 - smoothstep(0.35, 0.92, depth))

    if palette == "gold":
        # Rich metallic champagne-gold gradient with warm ivory specular crest
        t = np.clip(0.16 + diff1 * 0.64 + diff2 * 0.16 + sheen * 0.24 + aniso_wave, 0.0, 1.0)
        rgb = np.where(
            t[..., None] < 0.36,
            GOLD_DARK + (GOLD_MID - GOLD_DARK) * (t[..., None] / 0.36),
            np.where(
                t[..., None] < 0.72,
                GOLD_MID + (GOLD_BASE - GOLD_MID) * ((t[..., None] - 0.36) / 0.36),
                GOLD_BASE + (GOLD_LIGHT - GOLD_BASE) * ((t[..., None] - 0.72) / 0.28),
            ),
        )
        rgb += GOLD_SPEC * (spec1 ** 26 * 0.72 + edge_lip * diff1 * 0.24)[..., None]
        rgb += GOLD_LIGHT * (spec2 ** 14 * 0.22 + fresnel * 0.26)[..., None]
        # Crisp sculpted antique-bronze edge definition (zero dark box)
        outer_rim = np.clip(1.0 - depth / 0.15, 0.0, 1.0)
        rgb = rgb * (1.0 - outer_rim[..., None] * 0.42) + GOLD_DEEP * (outer_rim[..., None] * 0.42)
    elif palette == "ivory":
        # Smooth brushed warm ivory enamel/porcelain-metal
        t = np.clip(0.22 + diff1 * 0.58 + diff2 * 0.14 + sheen * 0.18 + aniso_wave * 0.45, 0.0, 1.0)
        rgb = np.where(
            t[..., None] < 0.42,
            IVORY_DARK + (IVORY_MID - IVORY_DARK) * (t[..., None] / 0.42),
            np.where(
                t[..., None] < 0.78,
                IVORY_MID + (IVORY_BASE - IVORY_MID) * ((t[..., None] - 0.42) / 0.36),
                IVORY_BASE + (IVORY_LIGHT - IVORY_BASE) * ((t[..., None] - 0.78) / 0.22),
            ),
        )
        rgb += IVORY_LIGHT * (spec1 ** 22 * 0.38 + edge_lip * diff1 * 0.14)[..., None]
        rgb += GOLD_LIGHT * (spec2 ** 12 * 0.10 + fresnel * 0.12)[..., None]
        outer_rim = np.clip(1.0 - depth / 0.14, 0.0, 1.0)
        rgb = rgb * (1.0 - outer_rim[..., None] * 0.34) + IVORY_DEEP * (outer_rim[..., None] * 0.34)
    else:  # dark bronze accent collar/seam
        t = np.clip(0.15 + diff1 * 0.70 + sheen * 0.15, 0.0, 1.0)
        rgb = GOLD_DEEP + (GOLD_DARK - GOLD_DEEP) * t[..., None]
        rgb += GOLD_BASE * (spec1 ** 18 * 0.35)[..., None]

    return np.clip(rgb, 0.0, 1.0), alpha


def add_sparkle(canvas: Canvas, x: np.ndarray, y: np.ndarray, cx: float, cy: float, size: float, glow_r: float = 0.0, intensity: float = 1.0) -> None:
    dx = x - cx
    dy = y - cy
    dist = np.sqrt(dx * dx + dy * dy)
    if glow_r > 0:
        glow = np.exp(-(dist * dist) / (glow_r * glow_r)) * 0.42 * intensity
        glow *= smoothstep(glow_r * 3.0, glow_r * 0.6, dist)
        canvas.add_glow(GLINT_WARM, glow)
    d_star = sd_star4(x, y, cx, cy, size, size * 0.20)
    a_star = aa_mask(d_star, 0.004) * intensity
    core = np.clip(1.0 - dist / max(size * 0.55, 1e-4), 0.0, 1.0)
    col = GOLD_LIGHT + (IVORY_LIGHT - GOLD_LIGHT) * (core ** 0.7)[..., None]
    canvas.over(col, a_star)


# ---------------------------------------------------------------------------
# Icon 1: icon_market_search.png — sleek tilted magnifying glass + lens glint
# ---------------------------------------------------------------------------
def build_search() -> Image.Image:
    x, y = make_grid(WORK_SIZE)
    canvas = Canvas()

    # Main geometry tilted at 45 deg (ring upper-left, handle lower-right)
    cx, cy = -0.15, 0.16
    r_mid = 0.425
    half_t = 0.072  # ring outer = 0.497, inner = 0.353

    # Subtle tight golden ambient halo under lens rim
    d_ring = sd_ring(x, y, cx, cy, r_mid, half_t)
    halo = np.exp(-(np.maximum(d_ring, 0.0) ** 2) / (0.068 ** 2)) * 0.13
    halo *= smoothstep(0.24, 0.04, np.maximum(d_ring, 0.0))
    canvas.add_glow(GOLD_BASE, halo)

    # 1. Translucent smoked-gold crystal lens inside ring
    d_lens = sd_circle(x, y, cx, cy, r_mid - half_t + 0.012)
    a_lens = aa_mask(d_lens, 0.004)
    lx = (x - cx) / (r_mid - half_t)
    ly = (y - cy) / (r_mid - half_t)
    lr = np.sqrt(lx * lx + ly * ly)
    lens_rgb = _hex("#F2DF9F") * (0.38 + 0.44 * np.clip(ly * 0.5 + 0.5 - lx * 0.35, 0.0, 1.0))[..., None]
    lens_alpha = a_lens * (0.06 + 0.09 * (lr ** 2.4) + 0.05 * np.clip(-lx * 0.5 + ly * 0.6, 0.0, 1.0))
    canvas.over(lens_rgb, lens_alpha)

    # Curved specular lens glint arc (upper-left quadrant inside glass)
    d_glint_arc = sd_arc(x, y, cx, cy, 0.245, math.radians(136), math.radians(34)) - 0.025
    g_ang = np.arctan2(y - cy, x - cx)
    ang_diff = np.abs(np.arctan2(np.sin(g_ang - math.radians(136)), np.cos(g_ang - math.radians(136))))
    arc_taper = np.clip(1.0 - ang_diff / math.radians(38), 0.0, 1.0)
    a_glint = aa_mask(d_glint_arc, 0.008) * (0.64 * (arc_taper ** 0.7)) * a_lens
    glint_col = GOLD_LIGHT + (IVORY_LIGHT - GOLD_LIGHT) * (arc_taper ** 0.8)[..., None]
    canvas.over(glint_col, a_glint)

    # Secondary tiny inner lower-right glass reflection arc
    d_glint2 = sd_arc(x, y, cx, cy, 0.255, math.radians(-42), math.radians(18)) - 0.012
    g2_diff = np.abs(np.arctan2(np.sin(g_ang - math.radians(-42)), np.cos(g_ang - math.radians(-42))))
    taper2 = np.clip(1.0 - g2_diff / math.radians(22), 0.0, 1.0)
    canvas.over(GOLD_BASE, aa_mask(d_glint2, 0.008) * 0.36 * taper2 * a_lens)

    # 2. Handle (+ux runs down-right along (1, -1)/sqrt(2))
    ux, uy = rot(x - cx, y - cy, math.radians(-45))

    # Handle neck stem
    d_neck = sd_rounded_box(ux, uy, 0.545, 0.0, 0.068, 0.048, 0.015)
    rgb, a = shade_metallic_bevel(d_neck, y, x, 0.036, "gold", dome=0.78)
    canvas.over(rgb, a)

    # Sculpted grip shaft (warm ivory tapered bar framed by gold ends)
    d_grip = sd_capsule(ux, uy, 0.635, 0.0, 1.055, 0.0, 0.056, 0.068)
    rgb, a = shade_metallic_bevel(d_grip, y, x, 0.046, "ivory", dome=0.82, brushed_angle=0.8)
    canvas.over(rgb, a)

    # Two sleek gold rings/collars along handle + pommel end cap
    d_collar1 = sd_rounded_box(ux, uy, 0.618, 0.0, 0.028, 0.082, 0.016)
    rgb, a = shade_metallic_bevel(d_collar1, y, x, 0.026, "gold", dome=0.85)
    canvas.over(rgb, a)

    d_collar2 = sd_rounded_box(ux, uy, 0.995, 0.0, 0.024, 0.084, 0.015)
    rgb, a = shade_metallic_bevel(d_collar2, y, x, 0.024, "gold", dome=0.85)
    canvas.over(rgb, a)

    # Rounded champagne-gold pommel cap
    d_pommel = sd_capsule(ux, uy, 1.032, 0.0, 1.080, 0.0, 0.072, 0.072)
    rgb, a = shade_metallic_bevel(d_pommel, y, x, 0.048, "gold", dome=0.90)
    canvas.over(rgb, a)

    # Subtle diagonal groove lines on handle grip
    for gx in (0.652, 0.966):
        d_groove = np.abs(ux - gx) - 0.006
        canvas.multiply_shadow(aa_mask(d_groove, 0.003) * aa_mask(d_grip, 0.003) * 0.48)

    # 3. Main champagne-gold beveled lens ring + crisp ivory inner accent lip
    d_inner_ivory = sd_ring(x, y, cx, cy, r_mid - half_t + 0.020, 0.018)
    rgb, a = shade_metallic_bevel(d_inner_ivory, y, x, 0.015, "ivory", dome=0.7)
    canvas.over(rgb, a)

    rgb, a = shade_metallic_bevel(d_ring, y, x, 0.062, "gold", dome=0.82, env_bias=-0.12)
    canvas.over(rgb, a)

    # Fine bright ivory chamfer highlight along upper-left crest of gold bezel
    d_crest_line = sd_ring(x, y, cx, cy, r_mid + 0.004, 0.010)
    canvas.over(IVORY_LIGHT, aa_mask(d_crest_line, 0.005) * 0.30 * np.clip(0.35 + (y - cx) * 0.65, 0.0, 1.0))

    # Crisp celestial 4-point glint perched on upper-left lens highlight
    add_sparkle(canvas, x, y, cx - 0.165, cy + 0.175, 0.115, glow_r=0.11, intensity=0.96)
    add_sparkle(canvas, x, y, cx + 0.31, cy + 0.38, 0.055, glow_r=0.05, intensity=0.78)

    return canvas.downsample(FINAL_SIZE)


# ---------------------------------------------------------------------------
# Icon 2: icon_market_mailbox.png — celestial sealed envelope + gold clasp crest
# ---------------------------------------------------------------------------
def build_mailbox() -> Image.Image:
    x, y = make_grid(WORK_SIZE)
    canvas = Canvas()

    cx, cy = 0.0, -0.09
    hw, hh = 0.72, 0.49
    cr = 0.085

    # Tight soft golden halo behind envelope edges
    d_env = sd_rounded_box(x, y, cx, cy, hw, hh, cr)
    d_env_out = np.maximum(d_env, 0.0)
    halo = np.exp(-(d_env_out ** 2) / (0.072 ** 2)) * 0.11 * smoothstep(0.24, 0.04, d_env_out)
    canvas.add_glow(GOLD_BASE, halo)

    # 1. Outer champagne-gold beveled metallic frame (border thickness 0.064)
    rgb_gold, a_env = shade_metallic_bevel(d_env, y, x, 0.064, "gold", dome=0.72)
    canvas.over(rgb_gold, a_env)

    # 2. Inner warm-ivory brushed enamel parcel body
    d_inner = sd_rounded_box(x, y, cx, cy, hw - 0.060, hh - 0.060, 0.046)
    rgb_iv, a_inner = shade_metallic_bevel(d_inner, y, x, 0.048, "ivory", dome=0.35, brushed_angle=0.35)
    canvas.over(rgb_iv, a_inner)

    # Recessed seam just inside gold frame
    d_seam = np.abs(d_inner) - 0.008
    canvas.multiply_shadow(aa_mask(d_seam, 0.004) * a_env * 0.52)

    # Lower side envelope gusset folds
    d_bl, _ = sd_segment(x, y, cx - hw + 0.075, cy - hh + 0.075, cx - 0.10, cy + 0.02)
    d_br, _ = sd_segment(x, y, cx + hw - 0.075, cy - hh + 0.075, cx + 0.10, cy + 0.02)
    d_gusset = np.minimum(d_bl, d_br) - 0.011
    canvas.multiply_shadow(aa_mask(d_gusset, 0.006) * a_inner * 0.34)
    d_gusset_hi = np.minimum(
        sd_segment(x, y, cx - hw + 0.075, cy - hh + 0.063, cx - 0.10, cy + 0.008)[0],
        sd_segment(x, y, cx + hw - 0.075, cy - hh + 0.063, cx + 0.10, cy + 0.008)[0],
    ) - 0.007
    canvas.over(GOLD_BASE, aa_mask(d_gusset_hi, 0.005) * a_inner * 0.44)

    # Refined corner gold bracket clasps (bottom-left and bottom-right)
    for sx in (-1.0, 1.0):
        c_pts = [
            (cx + sx * (hw - 0.015), cy - hh + 0.19),
            (cx + sx * (hw - 0.015), cy - hh + 0.05),
            (cx + sx * (hw - 0.19), cy - hh + 0.015),
        ]
        d_c1, _ = sd_segment(x, y, c_pts[0][0], c_pts[0][1], c_pts[1][0], c_pts[1][1])
        d_c2, _ = sd_segment(x, y, c_pts[1][0], c_pts[1][1], c_pts[2][0], c_pts[2][1])
        d_corner = np.minimum(d_c1, d_c2) - 0.026
        d_corner = np.maximum(d_corner, d_env)
        rgb_c, a_c = shade_metallic_bevel(d_corner, y, x, 0.020, "gold", dome=0.80)
        canvas.over(rgb_c, a_c)

    # 3. Top triangular V-flap with soft rounded tip & gold rim
    flap_verts = [
        (cx - hw + 0.010, cy + hh - 0.018),
        (cx + hw - 0.010, cy + hh - 0.018),
        (cx, cy - 0.055),
    ]
    d_flap_raw = sd_polygon(x, y, flap_verts) - 0.022
    d_flap = np.maximum(d_flap_raw, d_env - 0.002)

    # Drop shadow cast by V-flap onto lower ivory envelope face
    d_flap_sh_raw = sd_polygon(x, y + 0.048, flap_verts) - 0.026
    flap_shadow = aa_mask(d_flap_sh_raw, 0.055) * a_inner * 0.45
    canvas.multiply_shadow(flap_shadow)

    # Gold beveled trim of flap
    rgb_fg, a_flap = shade_metallic_bevel(d_flap, y, x, 0.050, "gold", dome=0.75)
    canvas.over(rgb_fg, a_flap)

    # Inner ivory triangular flap panel
    d_flap_in = np.maximum(d_flap_raw + 0.052, d_inner)
    rgb_fi, a_fi = shade_metallic_bevel(d_flap_in, y, x, 0.042, "ivory", dome=0.45, env_bias=0.10)
    canvas.over(rgb_fi, a_fi)

    # Outer champagne-gold crest bevel frame along top edge to tie flap & frame together
    d_outer_lip = np.abs(d_env + 0.028) - 0.026
    rgb_ol, a_ol = shade_metallic_bevel(d_outer_lip, y, x, 0.024, "gold", dome=0.80)
    canvas.over(rgb_ol, a_ol * aa_mask(d_env, 0.004))

    # 4. Celestial arched halo peeking delicately behind top edge
    d_arc_top = sd_arc(x, y, cx, cy + hh - 0.02, 0.25, math.radians(90), math.radians(52)) - 0.020
    rgb_arc, a_arc = shade_metallic_bevel(d_arc_top, y, x, 0.018, "gold", dome=0.85)
    above_mask = smoothstep(cy + hh - 0.02, cy + hh + 0.02, y)
    canvas.over(rgb_arc, a_arc * above_mask)
    add_sparkle(canvas, x, y, cx, cy + hh + 0.23, 0.092, glow_r=0.088, intensity=0.92)

    # 5. Warm Golden Wax / Medallion Clasp Crest right at flap tip
    scx, scy = cx, cy - 0.042
    d_seal_glow = np.sqrt((x - scx) ** 2 + (y - scy) ** 2)
    canvas.add_glow(GOLD_BASE, np.exp(-(d_seal_glow ** 2) / (0.24 ** 2)) * 0.22 * smoothstep(0.45, 0.14, d_seal_glow))

    # Drop shadow beneath medallion
    d_seal_sh = sd_circle(x, y + 0.026, scx, scy, 0.220)
    canvas.multiply_shadow(aa_mask(d_seal_sh, 0.034) * a_env * 0.62)

    # Scalloped celestial seal
    ang = np.arctan2(y - scy, x - scx)
    scallop = 0.010 * np.cos(ang * 8.0)
    d_seal = np.sqrt((x - scx) ** 2 + (y - scy) ** 2) - (0.208 + scallop)
    rgb_s, a_s = shade_metallic_bevel(d_seal, y, x, 0.056, "gold", dome=0.86)
    canvas.over(rgb_s, a_s)

    # Deeper recessed dark bronze ring inside seal for strong relief contrast
    d_seal_ring = sd_ring(x, y, scx, scy, 0.148, 0.012)
    canvas.multiply_shadow(aa_mask(d_seal_ring, 0.004) * a_s * 0.66)

    # Gleaming warm ivory 4-point celestial crest star embossed inside medallion
    d_crest_star = sd_star4(x, y, scx, scy, 0.130, 0.038)
    rgb_st, a_st = shade_metallic_bevel(d_crest_star, y, x, 0.026, "ivory", dome=0.90)
    canvas.over(rgb_st, a_st)

    # Tiny glowing golden jewel core in center of star
    d_gem = sd_circle(x, y, scx, scy, 0.028)
    rgb_g, a_g = shade_metallic_bevel(d_gem, y, x, 0.018, "gold", dome=0.95)
    canvas.over(rgb_g, a_g)
    add_sparkle(canvas, x, y, scx, scy, 0.055, glow_r=0.048, intensity=0.85)

    return canvas.downsample(FINAL_SIZE)


# ---------------------------------------------------------------------------
# Icon 3: icon_market_tag.png — crisp angled price tag + glowing golden eyelet
# ---------------------------------------------------------------------------
def build_tag() -> Image.Image:
    x, y = make_grid(WORK_SIZE)
    canvas = Canvas()

    # Rotate coordinate frame so tag points cleanly from upper-left to lower-right
    tx, ty = rot(x - 0.04, y + 0.05, math.radians(-42))

    verts = [
        (-0.56, 0.14),
        (-0.24, 0.36),
        (0.56, 0.36),
        (0.56, -0.36),
        (-0.24, -0.36),
        (-0.56, -0.14),
    ]
    d_tag = sd_polygon(tx, ty, verts) - 0.058

    # Glowing eyelet near chamfered nose
    ex, ey = -0.315, 0.0
    d_hole = sd_circle(tx, ty, ex, ey, 0.072)
    d_tag_punched = np.maximum(d_tag, -d_hole)

    # Tight soft golden aura behind tag
    d_tag_out = np.maximum(d_tag_punched, 0.0)
    halo = np.exp(-(d_tag_out ** 2) / (0.068 ** 2)) * 0.11 * smoothstep(0.24, 0.04, d_tag_out)
    canvas.add_glow(GOLD_BASE, halo)

    # 1. Delicate gold hanging cord looping out from chamfered nose toward top-left
    c42, s42 = math.cos(math.radians(-42)), math.sin(math.radians(-42))
    wex = 0.04 + c42 * ex - s42 * ey
    wey = -0.05 + s42 * ex + c42 * ey

    d_cord1, _ = sd_quad_bezier_approx(x, y, (wex - 0.04, wey + 0.05), (-0.70, 0.60), (-0.62, 0.72))
    d_cord2, _ = sd_quad_bezier_approx(x, y, (-0.62, 0.72), (-0.49, 0.78), (wex + 0.06, wey + 0.08))
    d_cord = np.minimum(d_cord1, d_cord2) - 0.026
    rgb_cord, a_cord = shade_metallic_bevel(d_cord, y, x, 0.022, "gold", dome=0.88)
    canvas.over(rgb_cord, a_cord)

    # 2. Outer champagne-gold metallic beveled tag body
    rgb_tg, a_tag = shade_metallic_bevel(d_tag_punched, y, x, 0.068, "gold", dome=0.76, env_bias=-0.05)
    canvas.over(rgb_tg, a_tag)

    # 3. Warm ivory brushed enamel inner plate
    d_plate = np.maximum(d_tag + 0.066, -(sd_circle(tx, ty, ex, ey, 0.145)))
    rgb_pl, a_pl = shade_metallic_bevel(d_plate, y, x, 0.048, "ivory", dome=0.36, brushed_angle=0.25)
    canvas.over(rgb_pl, a_pl)

    # Recessed seam hugging inside of gold border
    d_seam = np.abs(d_tag + 0.064) - 0.008
    canvas.multiply_shadow(aa_mask(d_seam, 0.004) * a_tag * 0.50)

    # Fine engraved gold pinstripe ornament box inside the right body of the tag
    d_stripe_box = sd_rounded_box(tx, ty, 0.21, 0.0, 0.245, 0.235, 0.040)
    d_stripe = np.abs(d_stripe_box) - 0.009
    canvas.over(GOLD_BASE, aa_mask(d_stripe, 0.004) * a_pl * 0.58)

    # Embossed price-tag ledger lines (perpendicular across tag body, unequal length so it reads clearly as ledger text)
    d_bar1 = sd_capsule(tx, ty, 0.135, -0.145, 0.135, 0.145, 0.028)
    d_bar2 = sd_capsule(tx, ty, 0.285, -0.145, 0.285, 0.030, 0.026)
    rgb_b1, a_b1 = shade_metallic_bevel(d_bar1, y, x, 0.022, "gold", dome=0.82)
    rgb_b2, a_b2 = shade_metallic_bevel(d_bar2, y, x, 0.020, "gold", dome=0.82)
    canvas.over(rgb_b1, a_b1)
    canvas.over(rgb_b2, a_b2)

    # Subtle bronze recess halo under ledger lines for legibility on ivory
    canvas.multiply_shadow(aa_mask(sd_capsule(tx, ty, 0.145, -0.155, 0.145, 0.135, 0.030), 0.012) * a_pl * 0.24 * (1.0 - a_b1))
    canvas.multiply_shadow(aa_mask(sd_capsule(tx, ty, 0.295, -0.155, 0.295, 0.020, 0.028), 0.012) * a_pl * 0.24 * (1.0 - a_b2))

    # Crisp celestial diamond mark beside the price lines
    d_dia = sd_diamond(tx, ty, 0.285, 0.132, 0.044, 0.044)
    rgb_d, a_d = shade_metallic_bevel(d_dia, y, x, 0.020, "gold", dome=0.92)
    canvas.over(rgb_d, a_d)

    # 4. Glowing golden eyelet grommet ring (keeps central hole crisp & transparent!)
    eye_dist = np.sqrt((tx - ex) ** 2 + (ty - ey) ** 2)
    eye_glow = np.exp(-((eye_dist - 0.118) ** 2) / (0.078 ** 2)) * 0.50 * smoothstep(0.28, 0.12, eye_dist)
    canvas.add_glow(GLINT_WARM, eye_glow)

    d_eyelet = sd_ring(tx, ty, ex, ey, 0.112, 0.042)
    rgb_ey, a_ey = shade_metallic_bevel(d_eyelet, y, x, 0.036, "gold", dome=0.92)
    canvas.over(rgb_ey, a_ey)

    # Subtle dark bronze bevel crease around outer grommet seam so the eyelet pops cleanly off ivory
    d_eye_seam = np.abs(sd_circle(tx, ty, ex, ey, 0.155)) - 0.008
    canvas.multiply_shadow(aa_mask(d_eye_seam, 0.005) * a_tag * 0.45)

    # Keep eyelet center cleanly punched/transparent
    inner_fade = aa_mask(d_hole + 0.012, 0.014)
    canvas.alpha = np.where(inner_fade > 0.5, canvas.alpha * 0.12, canvas.alpha)
    canvas.rgb_pm = np.where(inner_fade[..., None] > 0.5, canvas.rgb_pm * 0.12, canvas.rgb_pm)

    # Crisp specular sparkle right on upper-left rim of golden eyelet
    add_sparkle(canvas, x, y, wex - 0.088, wey + 0.095, 0.085, glow_r=0.078, intensity=0.92)
    # Subtle micro-glint near bottom-right corner of gold border
    add_sparkle(canvas, x, y, 0.44, -0.44, 0.046, glow_r=0.042, intensity=0.66)

    return canvas.downsample(FINAL_SIZE)


# ---------------------------------------------------------------------------
# Icon 4: icon_market_stall.png — minimalist cosmic market scales/pavilion
# ---------------------------------------------------------------------------
def build_stall() -> Image.Image:
    x, y = make_grid(WORK_SIZE)
    canvas = Canvas()

    # Optical vertical recentering (shift everything slightly down by -0.045)
    ys = y + 0.045

    # Tight soft golden aura around central fulcrum only (zero edge bleed!)
    r_core = np.sqrt(x * x + (ys - 0.22) ** 2)
    halo = np.exp(-(r_core ** 2) / (0.28 ** 2)) * 0.16 * smoothstep(0.54, 0.18, r_core)
    canvas.add_glow(GOLD_BASE, halo)

    # 1. Cosmic pavilion arch sweeping gracefully over the upper scales
    d_arch_main = sd_arc(x, ys, 0.0, -0.02, 0.65, math.radians(90), math.radians(52)) - 0.030
    rgb_am, a_am = shade_metallic_bevel(d_arch_main, y, x, 0.026, "gold", dome=0.84)
    canvas.over(rgb_am, a_am)

    # Crisp ivory inner accent arch right beneath golden pavilion canopy
    d_arch_in = sd_arc(x, ys, 0.0, -0.02, 0.580, math.radians(90), math.radians(44)) - 0.015
    rgb_ai, a_ai = shade_metallic_bevel(d_arch_in, y, x, 0.013, "ivory", dome=0.76)
    canvas.over(rgb_ai, a_ai)

    # 2. Central tapered pillar (terminates cleanly inside diamond fulcrum!)
    d_pillar = sd_capsule(x, ys, 0.0, -0.50, 0.0, 0.255, 0.068, 0.048)
    rgb_p, a_p = shade_metallic_bevel(d_pillar, y, x, 0.042, "ivory", dome=0.84, brushed_angle=0.0)
    canvas.over(rgb_p, a_p)

    # Central decorative gold collar rings along pillar
    for cy, hw, hh in ((0.03, 0.084, 0.026), (-0.28, 0.096, 0.026), (-0.47, 0.134, 0.032)):
        d_col = sd_rounded_box(x, ys, 0.0, cy, hw, hh, 0.014)
        rgb_c, a_c = shade_metallic_bevel(d_col, y, x, 0.022, "gold", dome=0.88)
        canvas.over(rgb_c, a_c)

    # 3. Stepped monumental pedestal base
    d_base_top = sd_polygon(x, ys, [(-0.22, -0.49), (0.22, -0.49), (0.31, -0.59), (-0.31, -0.59)]) - 0.014
    d_base_bot = sd_rounded_box(x, ys, 0.0, -0.645, 0.43, 0.044, 0.020)
    rgb_bt, a_bt = shade_metallic_bevel(d_base_top, y, x, 0.034, "ivory", dome=0.65)
    canvas.over(rgb_bt, a_bt)
    rgb_bb, a_bb = shade_metallic_bevel(d_base_bot, y, x, 0.034, "gold", dome=0.82)
    canvas.over(rgb_bb, a_bb)
    canvas.multiply_shadow(aa_mask(np.abs(ys + 0.60) - 0.008, 0.004) * aa_mask(d_base_bot + 0.02, 0.006) * 0.48)

    # 4. Graceful curved balance beam across top
    d_beam_l, _ = sd_quad_bezier_approx(x, ys, (-0.59, 0.19), (-0.30, 0.30), (0.0, 0.25))
    d_beam_r, _ = sd_quad_bezier_approx(x, ys, (0.0, 0.25), (0.30, 0.30), (0.59, 0.19))
    d_beam = np.minimum(d_beam_l, d_beam_r) - 0.038
    rgb_bm, a_bm = shade_metallic_bevel(d_beam, y, x, 0.032, "gold", dome=0.86)
    canvas.over(rgb_bm, a_bm)

    # Beam tip ornate finial orbs
    for sx in (-1.0, 1.0):
        d_fin = sd_circle(x, ys, sx * 0.60, 0.185, 0.052)
        rgb_f, a_f = shade_metallic_bevel(d_fin, y, x, 0.032, "gold", dome=0.92)
        canvas.over(rgb_f, a_f)

    # 5. Symmetric suspension struts & crescent balance pans
    for sx in (-1.0, 1.0):
        tx_top = sx * 0.59
        ty_top = 0.17
        px_l = sx * 0.59 - 0.19
        px_r = sx * 0.59 + 0.19
        py_rim = -0.17

        d_s1 = sd_capsule(x, ys, tx_top, ty_top, px_l, py_rim, 0.015, 0.014)
        d_s2 = sd_capsule(x, ys, tx_top, ty_top, px_r, py_rim, 0.015, 0.014)
        d_s3 = sd_capsule(x, ys, tx_top, ty_top, sx * 0.59, py_rim - 0.01, 0.010, 0.010)
        d_struts = np.minimum(np.minimum(d_s1, d_s2), d_s3)
        rgb_st, a_st = shade_metallic_bevel(d_struts, y, x, 0.012, "ivory", dome=0.75)
        canvas.over(rgb_st, a_st)

        # Crescent sculpted scale bowl
        pcx = sx * 0.59
        d_bowl_outer = sd_circle(x, ys, pcx, -0.05, 0.255)
        d_bowl_cut = ys - (-0.165)
        d_pan = np.maximum(d_bowl_outer, d_bowl_cut) - 0.010
        rgb_pan, a_pan = shade_metallic_bevel(d_pan, y, x, 0.044, "gold", dome=0.84)
        canvas.over(rgb_pan, a_pan)

        # Crisp warm ivory rim lip along top of pan bowl
        d_lip = sd_capsule(x, ys, pcx - 0.215, -0.162, pcx + 0.215, -0.162, 0.022)
        rgb_lip, a_lip = shade_metallic_bevel(d_lip, y, x, 0.018, "ivory", dome=0.82)
        canvas.over(rgb_lip, a_lip)

        # Tiny glowing golden astral orb hovering softly inside each scale dish
        d_orb = sd_circle(x, ys, pcx, -0.095, 0.040)
        d_orb_out = np.maximum(d_orb, 0.0)
        canvas.add_glow(GLINT_WARM, np.exp(-(d_orb_out ** 2) / (0.056 ** 2)) * 0.34 * smoothstep(0.18, 0.03, d_orb_out))
        rgb_o, a_o = shade_metallic_bevel(d_orb, y, x, 0.026, "gold", dome=0.95)
        canvas.over(rgb_o, a_o)

    # 6. Central fulcrum diamond medallion
    d_fulc_out = sd_diamond(x, ys, 0.0, 0.255, 0.135, 0.155) - 0.014
    rgb_fo, a_fo = shade_metallic_bevel(d_fulc_out, y, x, 0.042, "gold", dome=0.88)
    canvas.over(rgb_fo, a_fo)

    d_fulc_in = sd_diamond(x, ys, 0.0, 0.255, 0.072, 0.088)
    rgb_fi, a_fi = shade_metallic_bevel(d_fulc_in, y, x, 0.028, "ivory", dome=0.92)
    canvas.over(rgb_fi, a_fi)

    # 7. Celestial 4-point star crowning the pavilion arch apex
    add_sparkle(canvas, x, ys, 0.0, 0.655, 0.132, glow_r=0.105, intensity=0.98)

    return canvas.downsample(FINAL_SIZE)


# ---------------------------------------------------------------------------
# Extra SDF & facet shading helpers for the 20 expanded Market UI icons
# ---------------------------------------------------------------------------
def sd_regular_polygon(
    x: np.ndarray, y: np.ndarray, cx: float, cy: float, r: float, sides: int, rot_rad: float = 0.0
) -> np.ndarray:
    verts = [
        (cx + r * math.cos(rot_rad + 2.0 * math.pi * i / sides), cy + r * math.sin(rot_rad + 2.0 * math.pi * i / sides))
        for i in range(sides)
    ]
    return sd_polygon(x, y, verts)


def sd_ellipse_approx(
    x: np.ndarray, y: np.ndarray, cx: float, cy: float, rx: float, ry: float
) -> np.ndarray:
    dx = (x - cx) / max(rx, 1e-5)
    dy = (y - cy) / max(ry, 1e-5)
    return (np.sqrt(dx * dx + dy * dy) - 1.0) * min(rx, ry)


def sd_oriented_box(
    x: np.ndarray, y: np.ndarray, cx: float, cy: float, hw: float, hh: float, r: float, angle_rad: float
) -> np.ndarray:
    lx, ly = rot(x - cx, y - cy, angle_rad)
    return sd_rounded_box(lx, ly, 0.0, 0.0, hw, hh, r)


def margin_guard(x: np.ndarray, y: np.ndarray, inner: float = 0.80, outer: float = 0.94) -> np.ndarray:
    m = np.maximum(np.abs(x), np.abs(y))
    return smoothstep(outer, inner, m)


def apply_halo(
    canvas: Canvas,
    x: np.ndarray,
    y: np.ndarray,
    sdf: np.ndarray,
    sigma: float = 0.068,
    strength: float = 0.12,
    max_dist: float = 0.22,
    color: np.ndarray = GOLD_BASE,
) -> None:
    d_out = np.maximum(sdf, 0.0)
    g = np.exp(-(d_out * d_out) / (sigma * sigma)) * strength
    g *= smoothstep(max_dist, sigma * 0.45, d_out)
    g *= margin_guard(x, y)
    canvas.add_glow(color, g)


def shade_facet_plane(
    x: np.ndarray,
    y: np.ndarray,
    normal: tuple[float, float, float],
    palette: str = "gold",
    sheen_angle: float = 0.45,
    brightness_bias: float = 0.0,
) -> np.ndarray:
    nv = np.array(normal, dtype=np.float32)
    nv /= max(float(np.linalg.norm(nv)), 1e-5)

    l1 = np.array([-0.46, 0.66, 0.59], dtype=np.float32)
    l1 /= np.linalg.norm(l1)
    l2 = np.array([0.62, -0.52, 0.58], dtype=np.float32)
    l2 /= np.linalg.norm(l2)

    diff1 = float(np.clip(np.dot(nv, l1), 0.0, 1.0))
    diff2 = float(np.clip(np.dot(nv, l2), 0.0, 1.0))

    h1 = l1 + np.array([0.0, 0.0, 1.0], dtype=np.float32)
    h1 /= np.linalg.norm(h1)
    spec1 = float(np.clip(np.dot(nv, h1), 0.0, 1.0)) ** 20

    bx, by = rot(x, y, sheen_angle)
    grad = np.clip(0.5 + 0.35 * (by * 0.7 - bx * 0.5), 0.0, 1.0)
    t = np.clip(0.14 + diff1 * 0.62 + diff2 * 0.16 + (grad - 0.5) * 0.18 + brightness_bias, 0.0, 1.0)

    if palette == "ivory":
        rgb = np.where(
            t[..., None] < 0.40,
            IVORY_DARK + (IVORY_MID - IVORY_DARK) * (t[..., None] / 0.40),
            np.where(
                t[..., None] < 0.74,
                IVORY_MID + (IVORY_BASE - IVORY_MID) * ((t[..., None] - 0.40) / 0.34),
                IVORY_BASE + (IVORY_LIGHT - IVORY_BASE) * ((t[..., None] - 0.74) / 0.26),
            ),
        )
        rgb += IVORY_LIGHT * (spec1 * 0.42)
    elif palette == "crystal":
        c_deep = _hex("#8C6C24")
        c_mid = _hex("#E7CE82")
        c_hi = _hex("#FFF9E8")
        rgb = np.where(
            t[..., None] < 0.38,
            c_deep + (c_mid - c_deep) * (t[..., None] / 0.38),
            c_mid + (c_hi - c_mid) * ((t[..., None] - 0.38) / 0.62),
        )
        rgb += IVORY_LIGHT * (spec1 * 0.62)
    elif palette == "bronze":
        t_b = np.clip(0.18 + diff1 * 0.64 + (grad - 0.5) * 0.16 + brightness_bias, 0.0, 1.0)
        rgb = GOLD_DEEP + (GOLD_MID - GOLD_DEEP) * t_b[..., None]
        rgb += GOLD_LIGHT * (spec1 * 0.28)
    else:  # gold
        rgb = np.where(
            t[..., None] < 0.36,
            GOLD_DARK + (GOLD_MID - GOLD_DARK) * (t[..., None] / 0.36),
            np.where(
                t[..., None] < 0.72,
                GOLD_MID + (GOLD_BASE - GOLD_MID) * ((t[..., None] - 0.36) / 0.36),
                GOLD_BASE + (GOLD_LIGHT - GOLD_BASE) * ((t[..., None] - 0.72) / 0.28),
            ),
        )
        rgb += GOLD_SPEC * (spec1 * 0.55)
    return np.clip(rgb, 0.0, 1.0)


def over_facet(
    canvas: Canvas,
    x: np.ndarray,
    y: np.ndarray,
    verts: list[tuple[float, float]],
    normal: tuple[float, float, float],
    palette: str = "gold",
    brightness_bias: float = 0.0,
    aa_w: float = 0.004,
    edge_darken: float = 0.18,
    alpha_scale: float = 1.0,
) -> np.ndarray:
    d = sd_polygon(x, y, verts)
    a = aa_mask(d, aa_w) * alpha_scale
    rgb = shade_facet_plane(x, y, normal, palette=palette, brightness_bias=brightness_bias)
    if edge_darken > 0.0:
        rim = np.clip(1.0 - (-d) / 0.022, 0.0, 1.0)
        rgb = rgb * (1.0 - rim[..., None] * edge_darken) + GOLD_DEEP * (rim[..., None] * edge_darken)
    canvas.over(rgb, a)
    return d


def over_line_highlight(
    canvas: Canvas,
    x: np.ndarray,
    y: np.ndarray,
    segments: list[tuple[tuple[float, float], tuple[float, float]]],
    half_w: float = 0.007,
    color: np.ndarray = GOLD_LIGHT,
    alpha_scale: float = 0.65,
    clip_mask: np.ndarray | None = None,
) -> None:
    d_min = np.full_like(x, 1e9)
    for (ax, ay), (bx, by) in segments:
        d, _ = sd_segment(x, y, ax, ay, bx, by)
        d_min = np.minimum(d_min, d)
    a = aa_mask(d_min - half_w, 0.005) * alpha_scale
    if clip_mask is not None:
        a *= clip_mask
    canvas.over(color, a)


def draw_sparkle_safe(
    canvas: Canvas, x: np.ndarray, y: np.ndarray, cx: float, cy: float, size: float, glow_r: float = 0.0, intensity: float = 1.0
) -> None:
    dx = x - cx
    dy = y - cy
    dist = np.sqrt(dx * dx + dy * dy)
    guard = margin_guard(x, y)
    if glow_r > 0:
        glow = np.exp(-(dist * dist) / (glow_r * glow_r)) * 0.40 * intensity
        glow *= smoothstep(glow_r * 2.8, glow_r * 0.55, dist) * guard
        canvas.add_glow(GLINT_WARM, glow)
    d_star = sd_star4(x, y, cx, cy, size, size * 0.20)
    a_star = aa_mask(d_star, 0.004) * intensity * guard
    core = np.clip(1.0 - dist / max(size * 0.55, 1e-4), 0.0, 1.0)
    col = GOLD_LIGHT + (IVORY_LIGHT - GOLD_LIGHT) * (core ** 0.7)[..., None]
    canvas.over(col, a_star)


# ---------------------------------------------------------------------------
# Category 1: icon_market_cat_all.png — 4-point diamond grid / bazaar star
# ---------------------------------------------------------------------------
def build_cat_all() -> Image.Image:
    x, y = make_grid(WORK_SIZE)
    canvas = Canvas()

    # Subtle broken outer bazaar compass ring
    d_ring_all = sd_ring(x, y, 0.0, 0.0, 0.67, 0.018)
    for k in range(4):
        ang = math.radians(45 + 90 * k)
        d_arc = sd_arc(x, y, 0.0, 0.0, 0.67, ang, math.radians(24)) - 0.016
        rgb_a, a_a = shade_metallic_bevel(d_arc, y, x, 0.015, "gold", dome=0.82)
        canvas.over(rgb_a, a_a)
    apply_halo(canvas, x, y, sd_circle(x, y, 0.0, 0.0, 0.42), sigma=0.14, strength=0.12, max_dist=0.34)
    _ = d_ring_all

    # 4 rotated beveled diamond tiles in tight bazaar cluster
    tile_specs = [
        (0.0, 0.34, "gold", "ivory"),
        (0.34, 0.0, "ivory", "gold"),
        (0.0, -0.34, "gold", "ivory"),
        (-0.34, 0.0, "ivory", "gold"),
    ]
    for cx, cy, outer_pal, inner_pal in tile_specs:
        d_tile = sd_diamond(x, y, cx, cy, 0.255, 0.255) - 0.032
        rgb_t, a_t = shade_metallic_bevel(d_tile, y, x, 0.044, outer_pal, dome=0.76)
        canvas.over(rgb_t, a_t)
        d_in = sd_diamond(x, y, cx, cy, 0.165, 0.165) - 0.020
        canvas.multiply_shadow(aa_mask(np.abs(d_in + 0.008) - 0.008, 0.004) * a_t * 0.48)
        rgb_i, a_i = shade_metallic_bevel(d_in, y, x, 0.032, inner_pal, dome=0.60)
        canvas.over(rgb_i, a_i)

    # Central elevated shadow + luminous 4-point bazaar star
    d_sh = sd_star4(x, y + 0.018, 0.0, 0.0, 0.31, 0.095)
    canvas.multiply_shadow(aa_mask(d_sh, 0.038) * 0.65)
    d_star_out = sd_star4(x, y, 0.0, 0.0, 0.315, 0.092) - 0.010
    rgb_so, a_so = shade_metallic_bevel(d_star_out, y, x, 0.038, "gold", dome=0.90)
    canvas.over(rgb_so, a_so)
    d_star_in = sd_star4(x, y, 0.0, 0.0, 0.20, 0.056)
    rgb_si, a_si = shade_metallic_bevel(d_star_in, y, x, 0.024, "ivory", dome=0.95)
    canvas.over(rgb_si, a_si)

    # Subtle 4 cardinal micro-studs on outer ring gaps
    for ang_deg in (0, 90, 180, 270):
        ar = math.radians(ang_deg)
        d_dot = sd_diamond(x, y, 0.69 * math.cos(ar), 0.69 * math.sin(ar), 0.045, 0.045)
        rgb_d, a_d = shade_metallic_bevel(d_dot, y, x, 0.018, "gold", dome=0.92)
        canvas.over(rgb_d, a_d)

    draw_sparkle_safe(canvas, x, y, 0.0, 0.0, 0.14, glow_r=0.09, intensity=0.90)
    return canvas.downsample(FINAL_SIZE)


# ---------------------------------------------------------------------------
# Helper: single sculpted broadsword drawn into local frame (handle -Y, tip +Y)
# ---------------------------------------------------------------------------
def _draw_sword(
    canvas: Canvas,
    x: np.ndarray,
    y: np.ndarray,
    lx: np.ndarray,
    ly: np.ndarray,
    scale: float = 1.0,
    blade_palette: str = "ivory",
) -> np.ndarray:
    sx = lx / scale
    sy = ly / scale

    # Full blade outline for halo
    blade_verts = [
        (0.0, 0.72),
        (0.105, 0.50),
        (0.125, -0.22),
        (-0.125, -0.22),
        (-0.105, 0.50),
    ]
    d_blade = sd_polygon(sx, sy, blade_verts) - 0.008

    # Pommel
    d_pom = sd_diamond(sx, sy, 0.0, -0.68, 0.095, 0.105) - 0.018
    rgb_pm, a_pm = shade_metallic_bevel(d_pom, y, x, 0.032, "gold", dome=0.90)
    canvas.over(rgb_pm, a_pm)
    d_pom_in = sd_diamond(sx, sy, 0.0, -0.68, 0.046, 0.052)
    rgb_pi, a_pi = shade_metallic_bevel(d_pom_in, y, x, 0.018, "ivory", dome=0.92)
    canvas.over(rgb_pi, a_pi)

    # Ribbed grip shaft
    d_grip = sd_capsule(sx, sy, 0.0, -0.60, 0.0, -0.28, 0.058, 0.054)
    rgb_g, a_g = shade_metallic_bevel(d_grip, y, x, 0.028, "bronze", dome=0.80)
    canvas.over(rgb_g, a_g)
    for ry in (-0.52, -0.44, -0.36):
        d_band = sd_rounded_box(sx, sy, 0.0, ry, 0.064, 0.014, 0.008)
        rgb_b, a_b = shade_metallic_bevel(d_band, y, x, 0.012, "gold", dome=0.88)
        canvas.over(rgb_b, a_b)

    # Sculpted double-bevel blade (lit left plane, shaded right plane)
    a_bl = aa_mask(d_blade, 0.004)
    left_v = [(0.0, 0.72), (-0.105, 0.50), (-0.125, -0.22), (0.0, -0.22)]
    right_v = [(0.0, 0.72), (0.0, -0.22), (0.125, -0.22), (0.105, 0.50)]
    rgb_l = shade_facet_plane(x, y, (-0.52, 0.16, 0.84), palette=blade_palette, brightness_bias=0.12)
    rgb_r = shade_facet_plane(x, y, (0.56, -0.10, 0.82), palette=blade_palette, brightness_bias=-0.10)
    canvas.over(rgb_l, aa_mask(sd_polygon(sx, sy, left_v) - 0.006, 0.004))
    canvas.over(rgb_r, aa_mask(sd_polygon(sx, sy, right_v) - 0.006, 0.004))

    # Crisp dark-gold edge bevel frame on blade
    d_edge = np.abs(d_blade + 0.012) - 0.012
    canvas.over(GOLD_DARK, aa_mask(d_edge, 0.004) * a_bl * 0.52)

    # Recessed central fuller groove
    d_fuller = sd_capsule(sx, sy, 0.0, -0.14, 0.0, 0.34, 0.022, 0.010)
    canvas.multiply_shadow(aa_mask(d_fuller, 0.005) * a_bl * 0.58)
    # Bright center spine ridge above fuller
    over_line_highlight(canvas, sx, sy, [((0.0, 0.34), (0.0, 0.70))], half_w=0.009, color=IVORY_LIGHT, alpha_scale=0.82, clip_mask=a_bl)

    # Arched winged crossguard
    cg_verts = [
        (-0.31, -0.175),
        (-0.18, -0.235),
        (0.0, -0.195),
        (0.18, -0.235),
        (0.31, -0.175),
        (0.29, -0.265),
        (0.12, -0.305),
        (0.0, -0.285),
        (-0.12, -0.305),
        (-0.29, -0.265),
    ]
    d_cg = sd_polygon(sx, sy, cg_verts) - 0.022
    canvas.multiply_shadow(aa_mask(d_cg + 0.008, 0.016) * a_bl * 0.48)
    rgb_cg, a_cg = shade_metallic_bevel(d_cg, y, x, 0.036, "gold", dome=0.86)
    canvas.over(rgb_cg, a_cg)
    # Central quillon diamond boss
    d_qb = sd_diamond(sx, sy, 0.0, -0.245, 0.088, 0.095) - 0.010
    rgb_qb, a_qb = shade_metallic_bevel(d_qb, y, x, 0.026, "gold", dome=0.92)
    canvas.over(rgb_qb, a_qb)
    d_qbi = sd_diamond(sx, sy, 0.0, -0.245, 0.042, 0.048)
    rgb_qbi, a_qbi = shade_metallic_bevel(d_qbi, y, x, 0.016, "ivory", dome=0.92)
    canvas.over(rgb_qbi, a_qbi)

    return np.minimum(np.minimum(d_blade, d_cg), d_pom)


# ---------------------------------------------------------------------------
# Category 2: icon_market_cat_equipment.png — crossed sleek blades / crest
# ---------------------------------------------------------------------------
def build_cat_equipment() -> Image.Image:
    x, y = make_grid(WORK_SIZE)
    canvas = Canvas()

    # Subtle circular crest backdrop aura
    apply_halo(canvas, x, y, sd_circle(x, y, 0.0, 0.0, 0.36), sigma=0.14, strength=0.13, max_dist=0.35)

    # First sword (pointing upper-right)
    lx1, ly1 = rot(x, y - 0.02, math.radians(-43))
    _draw_sword(canvas, x, y, lx1, ly1, scale=1.12, blade_palette="ivory")

    # Drop shadow between crossed swords
    lx2, ly2 = rot(x, y - 0.02, math.radians(43))
    d_sh = sd_capsule(lx2, ly2, 0.0, -0.22, 0.0, 0.64, 0.145, 0.03)
    canvas.multiply_shadow(aa_mask(d_sh, 0.045) * 0.48)

    # Second sword (pointing upper-left)
    _draw_sword(canvas, x, y, lx2, ly2, scale=1.12, blade_palette="ivory")

    # Central crest medallion uniting the crossed blades
    d_crest = sd_diamond(x, y, 0.0, 0.02, 0.23, 0.25) - 0.020
    canvas.multiply_shadow(aa_mask(d_crest - 0.015, 0.038) * 0.52)
    rgb_c, a_c = shade_metallic_bevel(d_crest, y, x, 0.040, "gold", dome=0.88)
    canvas.over(rgb_c, a_c)
    d_ci = sd_diamond(x, y, 0.0, 0.02, 0.135, 0.150) - 0.010
    rgb_ci, a_ci = shade_metallic_bevel(d_ci, y, x, 0.026, "ivory", dome=0.92)
    canvas.over(rgb_ci, a_ci)
    d_core = sd_star4(x, y, 0.0, 0.02, 0.098, 0.029)
    rgb_cr, a_cr = shade_metallic_bevel(d_core, y, x, 0.016, "gold", dome=0.95)
    canvas.over(rgb_cr, a_cr)

    draw_sparkle_safe(canvas, x, y, 0.58, 0.60, 0.105, glow_r=0.080, intensity=0.92)
    return canvas.downsample(FINAL_SIZE)


# ---------------------------------------------------------------------------
# Category 3: icon_market_cat_potions.png — crystalline apothecary flask + stopper
# ---------------------------------------------------------------------------
def build_cat_potions() -> Image.Image:
    x, y = make_grid(WORK_SIZE)
    canvas = Canvas()

    # Faceted octagonal apothecary body
    body_verts = [
        (-0.18, 0.20),
        (0.18, 0.20),
        (0.49, -0.06),
        (0.49, -0.44),
        (0.28, -0.68),
        (-0.28, -0.68),
        (-0.49, -0.44),
        (-0.49, -0.06),
    ]
    d_body = sd_polygon(x, y, body_verts) - 0.036
    d_neck = sd_rounded_box(x, y, 0.0, 0.32, 0.155, 0.18, 0.028)
    d_glass = smooth_min(d_body, d_neck, 0.065)

    apply_halo(canvas, x, y, d_glass, sigma=0.085, strength=0.14, max_dist=0.25)

    # Translucent smoked champagne glass cavity
    a_glass = aa_mask(d_glass, 0.004)
    g_rgb = _hex("#2E2414") + (_hex("#F5E3B3") - _hex("#2E2414")) * np.clip(0.32 + (y + 0.5) * 0.22 - x * 0.20, 0.0, 1.0)[..., None]
    canvas.over(g_rgb, a_glass * 0.72)

    # Glowing luminous elixir liquid inside lower 58% with gentle meniscus wave
    d_cavity = d_body + 0.056
    a_cav = aa_mask(d_cavity, 0.004)
    meniscus = -0.14 + 0.032 * np.sin(x * 7.5 + 0.4)
    a_liq = a_cav * aa_mask(y - meniscus, 0.012)
    liq_t = np.clip((y + 0.65) / 0.56, 0.0, 1.0)
    liq_rgb = GOLD_DARK + (GOLD_LIGHT - GOLD_DARK) * (liq_t ** 0.72)[..., None]
    liq_rgb += IVORY_LIGHT * np.exp(-((y - meniscus) ** 2) / (0.032 ** 2))[..., None] * 0.62
    canvas.over(liq_rgb, a_liq * 0.94)

    # Effervescent luminous elixir bubbles
    for bx, by, br in ((-0.15, -0.34, 0.052), (0.14, -0.22, 0.038), (-0.02, -0.50, 0.044), (0.19, -0.45, 0.026)):
        d_bub = sd_circle(x, y, bx, by, br)
        canvas.over(IVORY_LIGHT, aa_mask(np.abs(d_bub) - 0.006, 0.005) * a_cav * 0.76)
        canvas.over(GOLD_SPEC, aa_mask(sd_circle(x, y, bx - br * 0.28, by + br * 0.28, br * 0.28), 0.004) * a_cav * 0.85)

    # Crisp glass bevel facets & upper-left vertical specular highlight strip
    d_spec = sd_capsule(x, y, -0.34, -0.10, -0.34, -0.40, 0.032, 0.024)
    canvas.over(IVORY_LIGHT, aa_mask(d_spec, 0.009) * a_cav * 0.58)
    d_spec2 = sd_capsule(x, y, -0.26, -0.52, -0.16, -0.58, 0.018, 0.014)
    canvas.over(GOLD_LIGHT, aa_mask(d_spec2, 0.008) * a_cav * 0.45)

    # Thick sculpted champagne-gold beveled outer frame rim
    d_rim = np.abs(d_glass + 0.028) - 0.030
    rgb_r, a_r = shade_metallic_bevel(d_rim, y, x, 0.028, "gold", dome=0.86)
    canvas.over(rgb_r, a_r * a_glass)
    # Subtle ivory inner rim lip
    d_in_lip = np.abs(d_body + 0.062) - 0.009
    canvas.over(IVORY_LIGHT, aa_mask(d_in_lip, 0.005) * a_glass * 0.42)

    # Decorative geometric crest medallion on belly of flask
    d_med = sd_diamond(x, y, 0.0, -0.26, 0.14, 0.16) - 0.014
    rgb_m, a_m = shade_metallic_bevel(d_med, y, x, 0.024, "gold", dome=0.88)
    canvas.over(rgb_m, a_m * 0.88)
    d_med_in = sd_diamond(x, y, 0.0, -0.26, 0.068, 0.080)
    rgb_mi, a_mi = shade_metallic_bevel(d_med_in, y, x, 0.016, "ivory", dome=0.92)
    canvas.over(rgb_mi, a_mi)

    # Sculpted neck collar rings + flared lip
    d_collar = sd_rounded_box(x, y, 0.0, 0.25, 0.205, 0.036, 0.016)
    rgb_c, a_c = shade_metallic_bevel(d_collar, y, x, 0.026, "gold", dome=0.88)
    canvas.over(rgb_c, a_c)
    d_lip = sd_rounded_box(x, y, 0.0, 0.47, 0.225, 0.044, 0.022)
    rgb_l, a_l = shade_metallic_bevel(d_lip, y, x, 0.030, "gold", dome=0.90)
    canvas.over(rgb_l, a_l)

    # Faceted crystalline ivory-gold stopper cork
    stop_verts = [(-0.14, 0.50), (0.14, 0.50), (0.19, 0.72), (0.0, 0.80), (-0.19, 0.72)]
    d_stop = sd_polygon(x, y, stop_verts) - 0.010
    rgb_s, a_s = shade_metallic_bevel(d_stop, y, x, 0.032, "ivory", dome=0.85)
    canvas.over(rgb_s, a_s)
    over_facet(canvas, x, y, [(0.0, 0.80), (-0.19, 0.72), (-0.14, 0.50), (0.0, 0.50)], (-0.52, 0.30, 0.80), "ivory", 0.14, edge_darken=0.14)
    over_facet(canvas, x, y, [(0.0, 0.80), (0.0, 0.50), (0.14, 0.50), (0.19, 0.72)], (0.55, 0.16, 0.82), "gold", -0.05, edge_darken=0.18)

    draw_sparkle_safe(canvas, x, y, -0.28, 0.02, 0.095, glow_r=0.075, intensity=0.90)
    draw_sparkle_safe(canvas, x, y, 0.22, 0.66, 0.068, glow_r=0.055, intensity=0.82)
    return canvas.downsample(FINAL_SIZE)


# ---------------------------------------------------------------------------
# Category 4: icon_market_cat_minerals.png — faceted ore crystal cluster
# ---------------------------------------------------------------------------
def _draw_crystal_spire(
    canvas: Canvas,
    x: np.ndarray,
    y: np.ndarray,
    cx: float,
    cy: float,
    width: float,
    height: float,
    angle_deg: float,
    tone_l: str = "ivory",
    tone_m: str = "crystal",
    tone_r: str = "bronze",
) -> None:
    lx, ly = rot(x - cx, y - cy, math.radians(angle_deg))
    hw = width * 0.5
    shoulder = height * 0.64
    base = -height * 0.36
    tip_y = height * 0.64 + height * 0.28

    ridge_x = -hw * 0.16
    left_face = [(-hw, base), (-hw * 0.96, shoulder), (0.0, tip_y), (ridge_x, shoulder), (ridge_x * 0.8, base)]
    mid_face = [(ridge_x * 0.8, base), (ridge_x, shoulder), (0.0, tip_y), (hw * 0.50, shoulder), (hw * 0.44, base)]
    right_face = [(hw * 0.44, base), (hw * 0.50, shoulder), (0.0, tip_y), (hw * 0.96, shoulder), (hw, base)]

    over_facet(canvas, lx, ly, left_face, (-0.70, 0.28, 0.66), tone_l, 0.16, edge_darken=0.22)
    over_facet(canvas, lx, ly, mid_face, (-0.08, 0.24, 0.96), tone_m, 0.06, edge_darken=0.18)
    over_facet(canvas, lx, ly, right_face, (0.76, -0.10, 0.64), tone_r, -0.06, edge_darken=0.24)

    # Bright upper-left crystal ridge specular edge
    d_all = sd_polygon(lx, ly, [(-hw, base), (-hw * 0.96, shoulder), (0.0, tip_y), (hw * 0.96, shoulder), (hw, base)])
    a_all = aa_mask(d_all, 0.004)
    over_line_highlight(
        canvas,
        lx,
        ly,
        [
            ((ridge_x, shoulder), (0.0, tip_y)),
            ((ridge_x * 0.8, base), (ridge_x, shoulder)),
            ((-hw * 0.96, shoulder), (0.0, tip_y)),
        ],
        half_w=0.009,
        color=IVORY_LIGHT,
        alpha_scale=0.78,
        clip_mask=a_all,
    )
    over_line_highlight(
        canvas,
        lx,
        ly,
        [((hw * 0.50, shoulder), (0.0, tip_y)), ((hw * 0.44, base), (hw * 0.50, shoulder))],
        half_w=0.007,
        color=GOLD_LIGHT,
        alpha_scale=0.48,
        clip_mask=a_all,
    )


def build_cat_minerals() -> Image.Image:
    x, y = make_grid(WORK_SIZE)
    canvas = Canvas()

    apply_halo(canvas, x, y, sd_circle(x, y, 0.0, 0.0, 0.44), sigma=0.16, strength=0.14, max_dist=0.34)

    # Back left & back right crystal spires
    _draw_crystal_spire(canvas, x, y, -0.34, -0.12, 0.30, 0.68, -28.0, "ivory", "gold", "bronze")
    _draw_crystal_spire(canvas, x, y, 0.36, -0.16, 0.32, 0.62, 26.0, "crystal", "gold", "bronze")

    # Hero central tall spire
    _draw_crystal_spire(canvas, x, y, -0.02, -0.06, 0.40, 0.92, -4.0, "ivory", "crystal", "gold")

    # Small foreground flanking crystal shards
    _draw_crystal_spire(canvas, x, y, -0.22, -0.36, 0.21, 0.40, -18.0, "ivory", "gold", "bronze")
    _draw_crystal_spire(canvas, x, y, 0.23, -0.34, 0.22, 0.42, 16.0, "crystal", "ivory", "bronze")

    # Sculpted dark bronze/gold rocky ore matrix base cradling the cluster
    base_verts = [
        (-0.58, -0.44),
        (-0.36, -0.26),
        (0.0, -0.33),
        (0.38, -0.25),
        (0.60, -0.45),
        (0.46, -0.66),
        (-0.46, -0.66),
    ]
    d_base = sd_polygon(x, y, base_verts) - 0.022
    rgb_b, a_b = shade_metallic_bevel(d_base, y, x, 0.044, "bronze", dome=0.72)
    canvas.over(rgb_b, a_b)
    # Beveled gold rock highlight facets on matrix
    over_facet(canvas, x, y, [(-0.54, -0.45), (-0.34, -0.30), (-0.08, -0.44), (-0.28, -0.62)], (-0.50, 0.42, 0.76), "gold", -0.14, edge_darken=0.22)
    over_facet(canvas, x, y, [(-0.08, -0.44), (0.04, -0.36), (0.34, -0.32), (0.20, -0.62)], (0.25, 0.35, 0.90), "bronze", 0.04, edge_darken=0.20)
    over_facet(canvas, x, y, [(0.34, -0.32), (0.56, -0.45), (0.42, -0.63), (0.20, -0.62)], (0.68, 0.14, 0.72), "bronze", -0.18, edge_darken=0.24)

    draw_sparkle_safe(canvas, x, y, -0.06, 0.62, 0.105, glow_r=0.085, intensity=0.94)
    draw_sparkle_safe(canvas, x, y, 0.40, 0.18, 0.062, glow_r=0.052, intensity=0.76)
    return canvas.downsample(FINAL_SIZE)


# ---------------------------------------------------------------------------
# Category 5: icon_market_cat_gems.png — brilliant-cut octagon diamond gem
# ---------------------------------------------------------------------------
def build_cat_gems() -> Image.Image:
    x, y = make_grid(WORK_SIZE)
    canvas = Canvas()

    r_out = 0.72
    r_mid = 0.40
    sides = 8
    rot0 = math.pi / 8.0

    outer_pts = [(r_out * math.cos(rot0 + 2 * math.pi * i / sides), r_out * math.sin(rot0 + 2 * math.pi * i / sides)) for i in range(sides)]
    inner_pts = [(r_mid * math.cos(rot0 + 2 * math.pi * i / sides), r_mid * math.sin(rot0 + 2 * math.pi * i / sides)) for i in range(sides)]

    d_oct = sd_polygon(x, y, outer_pts) - 0.022
    apply_halo(canvas, x, y, d_oct, sigma=0.085, strength=0.14, max_dist=0.24)

    # Outer gold beveled edge girdle frame
    rgb_g, a_g = shade_metallic_bevel(d_oct, y, x, 0.052, "gold", dome=0.80)
    canvas.over(rgb_g, a_g)

    # 8 radial bezel kite facets alternating luminous ivory / crystal / champagne / bronze
    facet_palettes = [
        ("ivory", 0.14),
        ("crystal", 0.18),
        ("ivory", 0.24),
        ("gold", 0.10),
        ("bronze", -0.02),
        ("gold", -0.10),
        ("bronze", -0.08),
        ("gold", 0.02),
    ]
    # Note angle order starts at +22.5 deg (upper-right) CCW
    for i in range(sides):
        j = (i + 1) % sides
        ang_mid = rot0 + 2 * math.pi * (i + 0.5) / sides
        nx = math.cos(ang_mid) * 0.74
        ny = math.sin(ang_mid) * 0.74
        nz = 0.67
        # Shrink outer pts slightly inside bezel rim
        p0 = (outer_pts[i][0] * 0.965, outer_pts[i][1] * 0.965)
        p1 = (outer_pts[j][0] * 0.965, outer_pts[j][1] * 0.965)
        q1 = inner_pts[j]
        q0 = inner_pts[i]
        pal, bias = facet_palettes[i]
        over_facet(canvas, x, y, [p0, p1, q1, q0], (nx, ny, nz), pal, bias, edge_darken=0.22)

        # Diagonal split line inside each kite facet for extra brilliant-cut sparkle
        mid_out = ((p0[0] + p1[0]) * 0.5, (p0[1] + p1[1]) * 0.5)
        over_line_highlight(canvas, x, y, [(q0, mid_out)], half_w=0.005, color=GOLD_LIGHT if i in (1, 2, 3) else GOLD_DARK, alpha_scale=0.38)

    # Crown octagonal table facet (crisp luminous brushed ivory-gold)
    over_facet(canvas, x, y, inner_pts, (-0.18, 0.22, 0.96), "ivory", 0.18, edge_darken=0.20)
    # Subtle internal star table reflection triangles
    over_facet(canvas, x, y, [(0.0, 0.0), inner_pts[2], inner_pts[3]], (-0.30, 0.35, 0.88), "ivory", 0.30, edge_darken=0.0, alpha_scale=0.55)
    over_facet(canvas, x, y, [(0.0, 0.0), inner_pts[6], inner_pts[7]], (0.28, -0.32, 0.90), "gold", -0.05, edge_darken=0.0, alpha_scale=0.32)

    # Razor specular facet junction lines
    segs = [(outer_pts[i], inner_pts[i]) for i in range(sides)]
    segs += [(inner_pts[i], inner_pts[(i + 1) % sides]) for i in range(sides)]
    over_line_highlight(canvas, x, y, segs, half_w=0.007, color=IVORY_LIGHT, alpha_scale=0.62, clip_mask=a_g)

    draw_sparkle_safe(canvas, x, y, -0.24, 0.32, 0.125, glow_r=0.095, intensity=0.96)
    draw_sparkle_safe(canvas, x, y, 0.34, -0.28, 0.068, glow_r=0.055, intensity=0.80)
    return canvas.downsample(FINAL_SIZE)


# ---------------------------------------------------------------------------
# Category 6: icon_market_cat_food.png — covered luxury cloche dish
# ---------------------------------------------------------------------------
def build_cat_food() -> Image.Image:
    x, y = make_grid(WORK_SIZE)
    canvas = Canvas()

    ys = y + 0.05

    # Cloche dome silhouette (lower flat base at ys = -0.18)
    d_dome_raw = sd_ellipse_approx(x, ys, 0.0, -0.16, 0.62, 0.56)
    d_dome = np.maximum(d_dome_raw, -0.18 - ys)
    d_tray = sd_rounded_box(x, ys, 0.0, -0.26, 0.75, 0.056, 0.028)

    apply_halo(canvas, x, y, np.minimum(d_dome, d_tray), sigma=0.085, strength=0.13, max_dist=0.25)

    # Delicate ornate handle stem + spherical gold finial knob on dome apex
    d_stem = sd_rounded_box(x, ys, 0.0, 0.42, 0.075, 0.045, 0.015)
    rgb_st, a_st = shade_metallic_bevel(d_stem, y, x, 0.024, "gold", dome=0.85)
    canvas.over(rgb_st, a_st)
    d_knob = sd_circle(x, ys, 0.0, 0.535, 0.105)
    rgb_k, a_k = shade_metallic_bevel(d_knob, y, x, 0.058, "gold", dome=0.92)
    canvas.over(rgb_k, a_k)
    d_knob_ring = sd_rounded_box(x, ys, 0.0, 0.405, 0.135, 0.024, 0.012)
    rgb_kr, a_kr = shade_metallic_bevel(d_knob_ring, y, x, 0.018, "ivory", dome=0.85)
    canvas.over(rgb_kr, a_kr)

    # Sculpted warm ivory domed cloche cover
    rgb_dm, a_dm = shade_metallic_bevel(d_dome, y, x, 0.13, "ivory", dome=0.92, brushed_angle=0.0)
    canvas.over(rgb_dm, a_dm)

    # Curved gold specular reflection arc across upper-left dome
    d_arc = sd_arc(x, ys, -0.02, -0.14, 0.44, math.radians(132), math.radians(28)) - 0.024
    g_ang = np.arctan2(ys + 0.14, x + 0.02)
    taper = np.clip(1.0 - np.abs(np.arctan2(np.sin(g_ang - math.radians(132)), np.cos(g_ang - math.radians(132)))) / math.radians(32), 0.0, 1.0)
    canvas.over(IVORY_LIGHT, aa_mask(d_arc, 0.010) * a_dm * (0.76 * taper))

    # Decorative gold band hugging lower rim of dome
    d_band = sd_rounded_box(x, ys, 0.0, -0.175, 0.645, 0.044, 0.018)
    canvas.multiply_shadow(aa_mask(np.abs(ys + 0.13) - 0.008, 0.004) * a_dm * 0.45)
    rgb_bd, a_bd = shade_metallic_bevel(d_band, y, x, 0.028, "gold", dome=0.86)
    canvas.over(rgb_bd, a_bd)

    # Wide stepped luxury serving platter tray beneath cloche
    canvas.multiply_shadow(aa_mask(np.abs(ys + 0.215) - 0.012, 0.006) * aa_mask(d_tray, 0.004) * 0.52)
    rgb_tr, a_tr = shade_metallic_bevel(d_tray, y, x, 0.038, "gold", dome=0.84)
    canvas.over(rgb_tr, a_tr)

    # Low sculpted platter pedestal foot
    d_foot = sd_polygon(x, ys, [(-0.46, -0.31), (0.46, -0.31), (0.58, -0.41), (-0.58, -0.41)]) - 0.016
    rgb_ft, a_ft = shade_metallic_bevel(d_foot, y, x, 0.030, "bronze", dome=0.72)
    canvas.over(rgb_ft, a_ft)
    d_foot_rim = sd_rounded_box(x, ys, 0.0, -0.43, 0.60, 0.028, 0.014)
    rgb_fr, a_fr = shade_metallic_bevel(d_foot_rim, y, x, 0.020, "gold", dome=0.88)
    canvas.over(rgb_fr, a_fr)

    # Two subtle steam wisps curling elegantly above? No, keep crisp knob + sparkle for clean 28px silhouette
    draw_sparkle_safe(canvas, x, ys, -0.28, 0.26, 0.092, glow_r=0.072, intensity=0.90)
    draw_sparkle_safe(canvas, x, ys, 0.14, 0.62, 0.058, glow_r=0.048, intensity=0.80)
    return canvas.downsample(FINAL_SIZE)


# ---------------------------------------------------------------------------
# Category 7: icon_market_cat_materials.png — ingot bars + folded parcel tie
# ---------------------------------------------------------------------------
def _draw_ingot(canvas: Canvas, x: np.ndarray, y: np.ndarray, cx: float, cy: float, sx: float = 1.0, sy: float = 1.0) -> None:
    def p(dx: float, dy: float) -> tuple[float, float]:
        return (cx + dx * sx, cy + dy * sy)

    top_f = [p(-0.24, 0.13), p(0.24, 0.13), p(0.32, 0.02), p(-0.32, 0.02)]
    front_f = [p(-0.32, 0.02), p(0.32, 0.02), p(0.38, -0.18), p(-0.38, -0.18)]
    left_bevel = [p(-0.32, 0.02), p(-0.24, 0.13), p(-0.29, -0.05), p(-0.38, -0.18)]
    right_bevel = [p(0.24, 0.13), p(0.32, 0.02), p(0.38, -0.18), p(0.29, -0.05)]

    all_v = [p(-0.24, 0.13), p(0.24, 0.13), p(0.38, -0.18), p(-0.38, -0.18)]
    d_all = sd_polygon(x, y, all_v) - 0.012
    canvas.multiply_shadow(aa_mask(sd_polygon(x, y + 0.022, all_v) - 0.014, 0.030) * 0.45)

    # Outer smooth metallic silhouette bevel base
    rgb_b, a_b = shade_metallic_bevel(d_all, y, x, 0.026, "gold", dome=0.65)
    canvas.over(rgb_b, a_b)

    # Crisp 3D bullion faces
    over_facet(canvas, x, y, front_f, (0.0, -0.25, 0.96), "gold", -0.10, edge_darken=0.22)
    over_facet(canvas, x, y, left_bevel, (-0.75, 0.25, 0.61), "ivory", 0.08, edge_darken=0.18)
    over_facet(canvas, x, y, right_bevel, (0.75, 0.18, 0.63), "bronze", -0.12, edge_darken=0.22)
    over_facet(canvas, x, y, top_f, (-0.18, 0.68, 0.71), "ivory", 0.18, edge_darken=0.16)

    # Recessed hallmark stamp bar on top face
    d_mark = sd_rounded_box(x, y, cx, cy + 0.075 * sy, 0.13 * sx, 0.024 * sy, 0.008)
    canvas.multiply_shadow(aa_mask(d_mark, 0.004) * 0.34)
    over_line_highlight(canvas, x, y, [(p(-0.24, 0.13), p(0.24, 0.13)), (p(-0.32, 0.02), p(0.32, 0.02))], half_w=0.007, color=IVORY_LIGHT, alpha_scale=0.66)


def build_cat_materials() -> Image.Image:
    x, y = make_grid(WORK_SIZE)
    canvas = Canvas()

    apply_halo(canvas, x, y, sd_rounded_box(x, y, 0.0, -0.02, 0.56, 0.42, 0.12), sigma=0.09, strength=0.12, max_dist=0.26)

    # Back/lower pair of gold bullion ingots
    _draw_ingot(canvas, x, y, -0.34, -0.22, sx=0.98, sy=1.26)
    _draw_ingot(canvas, x, y, 0.34, -0.22, sx=0.98, sy=1.26)

    # Hero upper ingot centered cleanly across both lower bars
    _draw_ingot(canvas, x, y, 0.0, 0.18, sx=1.10, sy=1.30)

    # Folded ivory parcel strap wrapping vertically around central bundle
    d_strap = sd_rounded_box(x, y, 0.0, -0.02, 0.092, 0.48, 0.020)
    canvas.multiply_shadow(aa_mask(d_strap - 0.012, 0.022) * 0.42)
    rgb_s, a_s = shade_metallic_bevel(d_strap, y, x, 0.028, "ivory", dome=0.68)
    canvas.over(rgb_s, a_s)
    # Thin gold stitched border stripes on parcel strap
    for sx_off in (-0.065, 0.065):
        d_st = np.abs(x - sx_off) - 0.008
        canvas.over(GOLD_BASE, aa_mask(d_st, 0.004) * a_s * 0.72)

    # Sculpted folded ribbon bow knot loops & gold parcel clasp diamond
    for side in (-1.0, 1.0):
        d_loop = sd_oriented_box(x, y, side * 0.17, 0.44, 0.135, 0.072, 0.044, side * math.radians(-20))
        d_hole = sd_oriented_box(x, y, side * 0.17, 0.44, 0.066, 0.024, 0.018, side * math.radians(-20))
        d_bow = np.maximum(d_loop, -d_hole)
        rgb_l, a_l = shade_metallic_bevel(d_bow, y, x, 0.024, "ivory", dome=0.86)
        canvas.over(rgb_l, a_l)

    d_clasp = sd_diamond(x, y, 0.0, -0.03, 0.132, 0.145) - 0.012
    rgb_c, a_c = shade_metallic_bevel(d_clasp, y, x, 0.026, "gold", dome=0.90)
    canvas.over(rgb_c, a_c)
    d_clasp_in = sd_diamond(x, y, 0.0, -0.03, 0.060, 0.068)
    rgb_ci, a_ci = shade_metallic_bevel(d_clasp_in, y, x, 0.016, "ivory", dome=0.94)
    canvas.over(rgb_ci, a_ci)

    d_knot = sd_rounded_box(x, y, 0.0, 0.39, 0.092, 0.058, 0.022)
    rgb_kn, a_kn = shade_metallic_bevel(d_knot, y, x, 0.024, "gold", dome=0.90)
    canvas.over(rgb_kn, a_kn)

    draw_sparkle_safe(canvas, x, y, -0.28, 0.34, 0.092, glow_r=0.072, intensity=0.88)
    return canvas.downsample(FINAL_SIZE)


# ---------------------------------------------------------------------------
# Category 8: icon_market_cat_blueprints.png — unrolled scroll w/ compass circle
# ---------------------------------------------------------------------------
def build_cat_blueprints() -> Image.Image:
    x, y = make_grid(WORK_SIZE)
    canvas = Canvas()

    # Main unrolled upright vellum body
    d_body = sd_rounded_box(x, y, 0.0, 0.0, 0.52, 0.56, 0.028)
    apply_halo(canvas, x, y, d_body, sigma=0.085, strength=0.12, max_dist=0.25)

    # Outer gold frame trim + warm ivory vellum plate
    rgb_fg, a_b = shade_metallic_bevel(d_body, y, x, 0.042, "gold", dome=0.68)
    canvas.over(rgb_fg, a_b)
    d_in = sd_rounded_box(x, y, 0.0, 0.0, 0.465, 0.52, 0.016)
    rgb_iv, a_iv = shade_metallic_bevel(d_in, y, x, 0.036, "ivory", dome=0.28, brushed_angle=0.25)
    canvas.over(rgb_iv, a_iv)

    # Subtle engraved inner drafting border
    d_draft_box = np.abs(sd_rounded_box(x, y, 0.0, 0.0, 0.385, 0.385, 0.018)) - 0.008
    canvas.over(GOLD_MID, aa_mask(d_draft_box, 0.004) * a_iv * 0.55)

    # Crisp drafting compass circle + inner ring + crosshair ticks (no text!)
    ccy = 0.05
    d_comp_out = sd_ring(x, y, 0.0, ccy, 0.255, 0.018)
    rgb_co, a_co = shade_metallic_bevel(d_comp_out, y, x, 0.016, "gold", dome=0.84)
    canvas.over(rgb_co, a_co)

    d_comp_in = sd_ring(x, y, 0.0, ccy, 0.145, 0.009)
    canvas.over(GOLD_DARK, aa_mask(d_comp_in, 0.004) * a_iv * 0.55)

    # Compass crosshair ticks extending slightly past circle
    for (ax, ay), (bx, by) in (
        ((-0.31, ccy), (0.31, ccy)),
        ((0.0, ccy - 0.31), (0.0, ccy + 0.31)),
    ):
        d_ch, _ = sd_segment(x, y, ax, ay, bx, by)
        canvas.over(GOLD_DARK, aa_mask(d_ch - 0.008, 0.004) * a_iv * 0.48)

    # Drafting caliper/compass A-legs emblem right over compass circle
    d_leg1, _ = sd_segment(x, y, 0.0, ccy + 0.19, -0.145, ccy - 0.18)
    d_leg2, _ = sd_segment(x, y, 0.0, ccy + 0.19, 0.145, ccy - 0.18)
    d_legs = np.minimum(d_leg1, d_leg2) - 0.022
    rgb_lg, a_lg = shade_metallic_bevel(d_legs, y, x, 0.018, "gold", dome=0.88)
    canvas.over(rgb_lg, a_lg)
    d_pivot = sd_circle(x, y, 0.0, ccy + 0.19, 0.044)
    rgb_pv, a_pv = shade_metallic_bevel(d_pivot, y, x, 0.022, "gold", dome=0.92)
    canvas.over(rgb_pv, a_pv)

    # Two minimal horizontal schematic ruler lines below circle
    d_r1 = sd_capsule(x, y, -0.28, -0.30, 0.28, -0.30, 0.015)
    d_r2 = sd_capsule(x, y, -0.28, -0.37, 0.08, -0.37, 0.012)
    canvas.over(GOLD_MID, aa_mask(d_r1, 0.004) * a_iv * 0.78)
    canvas.over(GOLD_DARK, aa_mask(d_r2, 0.004) * a_iv * 0.60)

    # Top and bottom rolled scroll cylinders with sculpted gold finial end-caps
    for ry, sh_dir in ((0.54, -1.0), (-0.54, 1.0)):
        # Contact shadow cast onto ivory parchment
        d_sh = sd_rounded_box(x, y - sh_dir * 0.055, 0.0, ry, 0.56, 0.072, 0.032)
        canvas.multiply_shadow(aa_mask(d_sh, 0.036) * a_b * 0.45)

        d_roll = sd_rounded_box(x, y, 0.0, ry, 0.60, 0.082, 0.046)
        rgb_rl, a_rl = shade_metallic_bevel(d_roll, y, x, 0.052, "ivory", dome=0.88, brushed_angle=0.0)
        canvas.over(rgb_rl, a_rl)

        for sx in (-1.0, 1.0):
            d_cap = sd_rounded_box(x, y, sx * 0.58, ry, 0.075, 0.102, 0.032)
            rgb_cp, a_cp = shade_metallic_bevel(d_cap, y, x, 0.036, "gold", dome=0.88)
            canvas.over(rgb_cp, a_cp)
            d_fin = sd_circle(x, y, sx * 0.68, ry, 0.046)
            rgb_fn, a_fn = shade_metallic_bevel(d_fin, y, x, 0.026, "gold", dome=0.92)
            canvas.over(rgb_fn, a_fn)

    draw_sparkle_safe(canvas, x, y, -0.36, 0.58, 0.078, glow_r=0.065, intensity=0.86)
    return canvas.downsample(FINAL_SIZE)


# ---------------------------------------------------------------------------
# Category 9: icon_market_cat_other.png — faceted isometric relic cube
# ---------------------------------------------------------------------------
def build_cat_other() -> Image.Image:
    x, y = make_grid(WORK_SIZE)
    canvas = Canvas()

    # Isometric hexagon vertices (top, upper-right, lower-right, bottom, lower-left, upper-left)
    r = 0.66
    pts = [(r * math.cos(math.radians(90 - 60 * i)), r * math.sin(math.radians(90 - 60 * i))) for i in range(6)]
    p_top, p_ur, p_lr, p_bot, p_ll, p_ul = pts
    center = (0.0, 0.0)

    d_hex = sd_polygon(x, y, pts) - 0.024
    apply_halo(canvas, x, y, d_hex, sigma=0.09, strength=0.14, max_dist=0.25)

    # Subtle broken orbital relic ring peeking behind cube
    for ang_deg in (152, -28):
        d_orb = sd_arc(x, y, 0.0, 0.0, 0.77, math.radians(ang_deg), math.radians(24)) - 0.015
        rgb_o, a_o = shade_metallic_bevel(d_orb, y, x, 0.014, "gold", dome=0.84)
        canvas.over(rgb_o, a_o)

    # Outer gold beveled silhouette base
    rgb_h, a_h = shade_metallic_bevel(d_hex, y, x, 0.056, "gold", dome=0.76)
    canvas.over(rgb_h, a_h)

    # 3 crisp inner diamond faces (inset from gold cube frame)
    def inset_face(verts: list[tuple[float, float]], scale_f: float = 0.81) -> list[tuple[float, float]]:
        cx = sum(v[0] for v in verts) / len(verts)
        cy = sum(v[1] for v in verts) / len(verts)
        return [(cx + (v[0] - cx) * scale_f, cy + (v[1] - cy) * scale_f) for v in verts]

    top_f = inset_face([p_top, p_ur, center, p_ul], 0.83)
    left_f = inset_face([p_ul, center, p_bot, p_ll], 0.83)
    right_f = inset_face([center, p_ur, p_lr, p_bot], 0.83)

    over_facet(canvas, x, y, top_f, (-0.18, 0.74, 0.65), "ivory", 0.22, edge_darken=0.24)
    over_facet(canvas, x, y, left_f, (-0.68, -0.18, 0.71), "gold", 0.04, edge_darken=0.24)
    over_facet(canvas, x, y, right_f, (0.72, -0.22, 0.66), "bronze", -0.06, edge_darken=0.26)

    # Recessed rune inlays on left & right faces
    for f_verts, col_line in ((top_f, GOLD_MID), (left_f, IVORY_BASE), (right_f, GOLD_LIGHT)):
        in_v = inset_face(f_verts, 0.56)
        segs = [(in_v[i], in_v[(i + 1) % 4]) for i in range(4)]
        over_line_highlight(canvas, x, y, segs, half_w=0.008, color=col_line, alpha_scale=0.68)

    # Bright gold beveled Y-edges
    over_line_highlight(
        canvas, x, y, [(center, p_ul), (center, p_ur), (center, p_bot)],
        half_w=0.011,
        color=GOLD_LIGHT,
        alpha_scale=0.72,
    )

    # Central glowing relic diamond seal at Y-vertex hub
    d_hub_sh = sd_diamond(x, y + 0.012, 0.0, 0.0, 0.175, 0.195)
    canvas.multiply_shadow(aa_mask(d_hub_sh, 0.028) * a_h * 0.55)
    d_hub = sd_diamond(x, y, 0.0, 0.0, 0.165, 0.185) - 0.016
    rgb_hb, a_hb = shade_metallic_bevel(d_hub, y, x, 0.032, "gold", dome=0.90)
    canvas.over(rgb_hb, a_hb)
    d_hi = sd_diamond(x, y, 0.0, 0.0, 0.088, 0.102)
    rgb_hi, a_hi = shade_metallic_bevel(d_hi, y, x, 0.020, "ivory", dome=0.95)
    canvas.over(rgb_hi, a_hi)

    draw_sparkle_safe(canvas, x, y, 0.0, 0.0, 0.088, glow_r=0.068, intensity=0.92)
    draw_sparkle_safe(canvas, x, y, 0.0, 0.66, 0.065, glow_r=0.052, intensity=0.78)
    return canvas.downsample(FINAL_SIZE)


# ---------------------------------------------------------------------------
# Slot 1: icon_market_slot_weapons.png — single refined angled broadsword
# ---------------------------------------------------------------------------
def build_slot_weapons() -> Image.Image:
    x, y = make_grid(WORK_SIZE)
    canvas = Canvas()

    # Dramatic 45 deg diagonal broadsword (pommel lower-left -> tip upper-right)
    lx, ly = rot(x - 0.02, y - 0.02, math.radians(-45))
    d_halo = sd_capsule(lx, ly, 0.0, -0.68, 0.0, 0.72, 0.14, 0.07)
    apply_halo(canvas, x, y, d_halo, sigma=0.088, strength=0.14, max_dist=0.25)

    _draw_sword(canvas, x, y, lx, ly, scale=1.24, blade_palette="ivory")

    # Crisp edge glint near upper-right blade tip
    draw_sparkle_safe(canvas, x, y, 0.55, 0.56, 0.120, glow_r=0.090, intensity=0.95)
    return canvas.downsample(FINAL_SIZE)


# ---------------------------------------------------------------------------
# Slot 2: icon_market_slot_shields.png — heater kite shield w/ ridge & rivets
# ---------------------------------------------------------------------------
def build_slot_shields() -> Image.Image:
    x, y = make_grid(WORK_SIZE)
    canvas = Canvas()

    # Classic heraldic heater kite shield contour (slightly arched top, pointed bottom)
    verts = [
        (-0.56, 0.56),
        (-0.24, 0.64),
        (0.0, 0.66),
        (0.24, 0.64),
        (0.56, 0.56),
        (0.56, 0.12),
        (0.46, -0.22),
        (0.24, -0.52),
        (0.0, -0.72),
        (-0.24, -0.52),
        (-0.46, -0.22),
        (-0.56, 0.12),
    ]
    d_sh = sd_polygon(x, y, verts) - 0.030
    apply_halo(canvas, x, y, d_sh, sigma=0.09, strength=0.13, max_dist=0.25)

    # Outer sculpted champagne-gold bevel rim frame
    rgb_o, a_o = shade_metallic_bevel(d_sh, y, x, 0.062, "gold", dome=0.78)
    canvas.over(rgb_o, a_o)

    # Recessed seam hugging inside of gold frame
    d_in = d_sh + 0.095
    a_in = aa_mask(d_in, 0.004)
    canvas.multiply_shadow(aa_mask(np.abs(d_in + 0.006) - 0.010, 0.004) * a_o * 0.58)

    # Inner brushed ivory split halves (left catches key light, right gently shaded)
    rgb_l = shade_facet_plane(x, y, (-0.38, 0.18, 0.90), palette="ivory", brightness_bias=0.12)
    rgb_r = shade_facet_plane(x, y, (0.42, -0.06, 0.90), palette="ivory", brightness_bias=-0.10)
    canvas.over(rgb_l, a_in * aa_mask(x, 0.005))
    canvas.over(rgb_r, a_in * aa_mask(-x, 0.005))

    # Central raised champagne-gold vertical spine ridge bar
    d_ridge = sd_capsule(x, y, 0.0, -0.60, 0.0, 0.55, 0.022, 0.038)
    d_ridge = np.maximum(d_ridge, d_in + 0.004)
    rgb_rg, a_rg = shade_metallic_bevel(d_ridge, y, x, 0.024, "gold", dome=0.88)
    canvas.over(rgb_rg, a_rg)

    # Subtle horizontal gold chevron bar meeting central boss
    d_hbar = sd_rounded_box(x, y, 0.0, 0.14, 0.44, 0.032, 0.012)
    d_hbar = np.maximum(d_hbar, d_in + 0.004)
    rgb_hb, a_hb = shade_metallic_bevel(d_hbar, y, x, 0.022, "gold", dome=0.86)
    canvas.over(rgb_hb, a_hb)

    # Raised central heraldic diamond boss
    d_boss = sd_diamond(x, y, 0.0, 0.14, 0.155, 0.18) - 0.014
    rgb_bs, a_bs = shade_metallic_bevel(d_boss, y, x, 0.032, "gold", dome=0.92)
    canvas.over(rgb_bs, a_bs)
    d_bi = sd_diamond(x, y, 0.0, 0.14, 0.072, 0.088)
    rgb_bi, a_bi = shade_metallic_bevel(d_bi, y, x, 0.018, "ivory", dome=0.94)
    canvas.over(rgb_bi, a_bi)

    # Crisp evenly-spaced border rivets along gold rim
    rivets = [(-0.48, 0.51), (-0.24, 0.59), (0.0, 0.61), (0.24, 0.59), (0.48, 0.51), (-0.49, 0.14), (0.49, 0.14), (-0.34, -0.32), (0.34, -0.32)]
    for rx, ry in rivets:
        d_rv = sd_circle(x, y, rx, ry, 0.024)
        rgb_rv, a_rv = shade_metallic_bevel(d_rv, y, x, 0.014, "ivory", dome=0.95)
        canvas.over(rgb_rv, a_rv)

    draw_sparkle_safe(canvas, x, y, -0.32, 0.36, 0.082, glow_r=0.068, intensity=0.86)
    return canvas.downsample(FINAL_SIZE)


# ---------------------------------------------------------------------------
# Slot 3: icon_market_slot_armor.png — symmetric cuirass chestplate
# ---------------------------------------------------------------------------
def build_slot_armor() -> Image.Image:
    x, y = make_grid(WORK_SIZE)
    canvas = Canvas()

    # Symmetric sculpted cuirass torso outline (using |x|)
    ax = np.abs(x)
    # Shoulder & chest torso silhouette (half-side right, mirrored cleanly)
    half_verts = [
        (0.0, 0.42),
        (0.18, 0.46),
        (0.24, 0.64),
        (0.42, 0.60),
        (0.58, 0.40),
        (0.48, 0.18),
        (0.42, 0.00),
        (0.35, -0.22),
        (0.46, -0.44),
        (0.28, -0.58),
        (0.0, -0.66),
    ]
    # Build full mirrored polygon
    full_verts = half_verts + [(-vx, vy) for vx, vy in reversed(half_verts[1:-1])]
    d_cuir = sd_polygon(x, y, full_verts) - 0.026
    apply_halo(canvas, x, y, d_cuir, sigma=0.088, strength=0.13, max_dist=0.25)

    # Outer gold beveled trim border
    rgb_g, a_c = shade_metallic_bevel(d_cuir, y, x, 0.056, "gold", dome=0.80)
    canvas.over(rgb_g, a_c)

    # Recessed inner ivory plate split along sternum ridge
    d_in = d_cuir + 0.068
    a_in = aa_mask(d_in, 0.004)
    canvas.multiply_shadow(aa_mask(np.abs(d_in + 0.006) - 0.009, 0.004) * a_c * 0.56)

    rgb_l = shade_facet_plane(x, y, (-0.42, 0.24, 0.87), palette="ivory", brightness_bias=0.10)
    rgb_r = shade_facet_plane(x, y, (0.45, -0.02, 0.89), palette="ivory", brightness_bias=-0.10)
    canvas.over(rgb_l, a_in * aa_mask(x, 0.006))
    canvas.over(rgb_r, a_in * aa_mask(-x, 0.006))

    # Pectoral sculpted gold chevron breastplate rib
    d_pec, _ = sd_segment(ax, y, 0.0, 0.06, 0.34, 0.22)
    d_pec = np.maximum(d_pec - 0.022, d_in + 0.004)
    canvas.multiply_shadow(aa_mask(d_pec - 0.004, 0.020) * a_in * 0.35)
    rgb_pc, a_pc = shade_metallic_bevel(d_pec, y, x, 0.018, "gold", dome=0.88)
    canvas.over(rgb_pc, a_pc)

    # Central vertical sternum gold rib
    d_stern = sd_capsule(x, y, 0.0, -0.52, 0.0, 0.36, 0.020, 0.030)
    rgb_st, a_st = shade_metallic_bevel(d_stern, y, x, 0.018, "gold", dome=0.88)
    canvas.over(rgb_st, a_st)

    # Layered lower fauld waist belt + tasset groove lines
    for wy, hw in ((-0.21, 0.36), (-0.36, 0.42)):
        d_waist, _ = sd_segment(ax, y, 0.0, wy - 0.07, hw, wy)
        canvas.multiply_shadow(aa_mask(d_waist - 0.010, 0.005) * a_in * 0.48)
        d_trim, _ = sd_segment(ax, y, 0.0, wy - 0.056, hw, wy + 0.014)
        rgb_w, a_w = shade_metallic_bevel(np.maximum(d_trim - 0.016, d_in), y, x, 0.014, "gold", dome=0.86)
        canvas.over(rgb_w, a_w)

    # Raised collar gorget rim + diamond sternum emblem
    d_neck = sd_arc(x, y, 0.0, 0.62, 0.25, math.radians(-90), math.radians(66)) - 0.028
    rgb_nk, a_nk = shade_metallic_bevel(np.maximum(d_neck, d_cuir - 0.008), y, x, 0.024, "gold", dome=0.88)
    canvas.over(rgb_nk, a_nk)

    d_gem = sd_diamond(x, y, 0.0, 0.14, 0.088, 0.105) - 0.008
    rgb_gm, a_gm = shade_metallic_bevel(d_gem, y, x, 0.020, "gold", dome=0.92)
    canvas.over(rgb_gm, a_gm)
    d_gi = sd_diamond(x, y, 0.0, 0.14, 0.038, 0.048)
    rgb_gi, a_gi = shade_metallic_bevel(d_gi, y, x, 0.014, "ivory", dome=0.95)
    canvas.over(rgb_gi, a_gi)

    # Small shoulder strap rivets
    for sx in (-1.0, 1.0):
        for rx, ry in ((0.31, 0.56), (0.39, 0.48)):
            d_rv = sd_circle(x, y, sx * rx, ry, 0.022)
            rgb_rv, a_rv = shade_metallic_bevel(d_rv, y, x, 0.012, "ivory", dome=0.95)
            canvas.over(rgb_rv, a_rv)

    draw_sparkle_safe(canvas, x, y, -0.26, 0.30, 0.075, glow_r=0.062, intensity=0.84)
    return canvas.downsample(FINAL_SIZE)


# ---------------------------------------------------------------------------
# Slot 4: icon_market_slot_accessories.png — armored helm & pauldron crest
# ---------------------------------------------------------------------------
def build_slot_accessories() -> Image.Image:
    x, y = make_grid(WORK_SIZE)
    canvas = Canvas()

    # Swept sculpted winged crest finial rising from helm crown
    crest_half = [(0.0, 0.78), (0.10, 0.62), (0.12, 0.44), (0.0, 0.40)]
    crest_verts = crest_half + [(-vx, vy) for vx, vy in reversed(crest_half[1:-1])]
    d_crest = sd_polygon(x, y, crest_verts) - 0.018

    # Flared layered gorget / pauldron shoulder plates flanking lower helm
    for sx in (-1.0, 1.0):
        p_verts = [(sx * 0.24, -0.26), (sx * 0.62, -0.34), (sx * 0.72, -0.58), (sx * 0.30, -0.64)]
        d_pld = sd_polygon(x, y, p_verts) - 0.026
        rgb_pl, a_pl = shade_metallic_bevel(d_pld, y, x, 0.036, "gold", dome=0.82)
        canvas.over(rgb_pl, a_pl)
        d_pl_in = sd_polygon(x, y, [(sx * 0.30, -0.32), (sx * 0.56, -0.38), (sx * 0.63, -0.53), (sx * 0.34, -0.57)]) - 0.014
        rgb_pi, a_pi = shade_metallic_bevel(d_pl_in, y, x, 0.024, "ivory", dome=0.68)
        canvas.over(rgb_pi, a_pi)

    # Knightly domed barbute/sallet helm silhouette
    helm_half = [
        (0.0, 0.52),
        (0.28, 0.48),
        (0.44, 0.24),
        (0.44, -0.06),
        (0.36, -0.44),
        (0.18, -0.60),
        (0.0, -0.64),
    ]
    helm_verts = helm_half + [(-vx, vy) for vx, vy in reversed(helm_half[1:-1])]
    d_helm = sd_polygon(x, y, helm_verts) - 0.030

    apply_halo(canvas, x, y, np.minimum(d_helm, d_crest), sigma=0.088, strength=0.13, max_dist=0.25)

    # Crest plume behind crown edge
    rgb_cr, a_cr = shade_metallic_bevel(d_crest, y, x, 0.032, "gold", dome=0.88)
    canvas.over(rgb_cr, a_cr)

    # Outer gold bevel rim of helm
    rgb_hg, a_h = shade_metallic_bevel(d_helm, y, x, 0.052, "gold", dome=0.82)
    canvas.over(rgb_hg, a_h)

    # Inner ivory helm faceplates split cleanly along vertical center ridge
    d_hin = d_helm + 0.052
    a_hin = aa_mask(d_hin, 0.004)
    rgb_l = shade_facet_plane(x, y, (-0.48, 0.20, 0.85), palette="ivory", brightness_bias=0.12)
    rgb_r = shade_facet_plane(x, y, (0.48, 0.02, 0.87), palette="ivory", brightness_bias=-0.10)
    canvas.over(rgb_l, a_hin * aa_mask(x, 0.006))
    canvas.over(rgb_r, a_hin * aa_mask(-x, 0.006))

    # Recessed dark obsidian-bronze T-visor cutout for instant helm readability at 20px!
    d_eye_l = sd_oriented_box(x, y, -0.175, 0.02, 0.145, 0.044, 0.016, math.radians(-10))
    d_eye_r = sd_oriented_box(x, y, 0.175, 0.02, 0.145, 0.044, 0.016, math.radians(10))
    d_nose_gap = sd_rounded_box(x, y, 0.0, -0.22, 0.068, 0.22, 0.024)
    d_visor = np.minimum(np.minimum(d_eye_l, d_eye_r), d_nose_gap)
    a_vis = aa_mask(d_visor, 0.004) * a_h
    canvas.over(OBSIDIAN_GROOVE, a_vis * 0.94)
    # Crisp inner visor gold outline lip
    d_vis_rim = np.abs(d_visor + 0.004) - 0.012
    canvas.over(GOLD_BASE, aa_mask(d_vis_rim, 0.005) * a_h * 0.72)

    # Sculpted vertical gold nasal brow ridge & forehead chevron band
    d_brow_l, _ = sd_segment(x, y, 0.0, 0.14, -0.39, 0.20)
    d_brow_r, _ = sd_segment(x, y, 0.0, 0.14, 0.39, 0.20)
    d_brow = np.maximum(np.minimum(d_brow_l, d_brow_r) - 0.030, d_helm + 0.002)
    rgb_br, a_br = shade_metallic_bevel(d_brow, y, x, 0.022, "gold", dome=0.88)
    canvas.over(rgb_br, a_br)

    d_spine = sd_capsule(x, y, 0.0, 0.08, 0.0, 0.50, 0.028, 0.022)
    rgb_sp, a_sp = shade_metallic_bevel(d_spine, y, x, 0.018, "gold", dome=0.90)
    canvas.over(rgb_sp, a_sp)

    # Central forehead diamond stud
    d_fstud = sd_diamond(x, y, 0.0, 0.18, 0.072, 0.085) - 0.006
    rgb_fs, a_fs = shade_metallic_bevel(d_fstud, y, x, 0.018, "ivory", dome=0.94)
    canvas.over(rgb_fs, a_fs)

    draw_sparkle_safe(canvas, x, y, -0.18, 0.42, 0.082, glow_r=0.068, intensity=0.88)
    return canvas.downsample(FINAL_SIZE)


# ---------------------------------------------------------------------------
# Slot 5: icon_market_slot_jewelry.png — ornate signet ring w/ mounted gem
# ---------------------------------------------------------------------------
def build_slot_jewelry() -> Image.Image:
    x, y = make_grid(WORK_SIZE)
    canvas = Canvas()

    # Ring shank (slightly oval upright circle with completely open transparent hole!)
    rcx, rcy = 0.0, -0.16
    d_outer = sd_ellipse_approx(x, y, rcx, rcy, 0.55, 0.52)
    d_inner = sd_ellipse_approx(x, y, rcx, rcy - 0.01, 0.37, 0.355)
    d_band = np.maximum(d_outer, -d_inner)

    apply_halo(canvas, x, y, sd_circle(x, y, 0.0, 0.02, 0.45), sigma=0.14, strength=0.13, max_dist=0.35)

    # Outer gold sculpted band
    rgb_bn, a_bn = shade_metallic_bevel(d_band, y, x, 0.082, "gold", dome=0.90)
    canvas.over(rgb_bn, a_bn)

    # Fine ivory inlay shoulder stripe along left & right ring shoulders
    for sx in (-1.0, 1.0):
        ang_c = math.radians(90 - sx * 52)
        d_inlay = sd_arc(x, y, rcx, rcy, 0.46, ang_c, math.radians(24)) - 0.018
        rgb_in, a_in = shade_metallic_bevel(d_inlay, y, x, 0.015, "ivory", dome=0.82)
        canvas.over(rgb_in, a_in * a_bn)

    # Recessed dark bronze ring collar groove around shoulders
    d_groove = np.abs(sd_ellipse_approx(x, y, rcx, rcy, 0.455, 0.435)) - 0.008
    canvas.multiply_shadow(aa_mask(d_groove, 0.004) * a_bn * 0.28)

    # Raised ornate pronged basket crown setting perched at top apex
    basket_verts = [(-0.24, 0.26), (0.24, 0.26), (0.34, 0.48), (-0.34, 0.48)]
    d_basket = sd_polygon(x, y, basket_verts) - 0.022
    rgb_bk, a_bk = shade_metallic_bevel(d_basket, y, x, 0.034, "gold", dome=0.84)
    canvas.over(rgb_bk, a_bk)

    # Radiant mounted brilliant diamond gemstone rising boldly from crown
    gem_y = 0.49
    gem_verts = [(0.0, gem_y + 0.30), (0.33, gem_y + 0.05), (0.21, gem_y - 0.16), (-0.21, gem_y - 0.16), (-0.33, gem_y + 0.05)]
    d_gem = sd_polygon(x, y, gem_verts) - 0.012
    a_gem = aa_mask(d_gem, 0.004)
    canvas.multiply_shadow(aa_mask(d_gem + 0.014, 0.022) * a_bk * 0.50)

    # Sharp crown/pavilion gem facets
    over_facet(canvas, x, y, [(0.0, gem_y + 0.30), (-0.33, gem_y + 0.05), (-0.13, gem_y + 0.05)], (-0.64, 0.42, 0.64), "ivory", 0.26, edge_darken=0.14)
    over_facet(canvas, x, y, [(0.0, gem_y + 0.30), (-0.13, gem_y + 0.05), (0.13, gem_y + 0.05)], (-0.12, 0.52, 0.84), "crystal", 0.20, edge_darken=0.12)
    over_facet(canvas, x, y, [(0.0, gem_y + 0.30), (0.13, gem_y + 0.05), (0.33, gem_y + 0.05)], (0.64, 0.34, 0.69), "gold", 0.10, edge_darken=0.18)
    over_facet(canvas, x, y, [(-0.33, gem_y + 0.05), (-0.21, gem_y - 0.16), (-0.09, gem_y - 0.16), (-0.13, gem_y + 0.05)], (-0.52, -0.28, 0.81), "ivory", 0.04, edge_darken=0.16)
    over_facet(canvas, x, y, [(-0.13, gem_y + 0.05), (-0.09, gem_y - 0.16), (0.09, gem_y - 0.16), (0.13, gem_y + 0.05)], (0.0, -0.35, 0.94), "crystal", 0.08, edge_darken=0.14)
    over_facet(canvas, x, y, [(0.13, gem_y + 0.05), (0.09, gem_y - 0.16), (0.21, gem_y - 0.16), (0.33, gem_y + 0.05)], (0.62, -0.30, 0.72), "bronze", -0.02, edge_darken=0.20)
    over_line_highlight(canvas, x, y, [((-0.30, gem_y + 0.05), (0.30, gem_y + 0.05))], half_w=0.007, color=IVORY_LIGHT, alpha_scale=0.66, clip_mask=a_gem)

    # 4 sculpted gold claw prongs cradling gem corners
    for px, py in ((-0.31, gem_y + 0.02), (0.31, gem_y + 0.02), (-0.17, gem_y - 0.13), (0.17, gem_y - 0.13)):
        d_pr = sd_circle(x, y, px, py, 0.042)
        rgb_pr, a_pr = shade_metallic_bevel(d_pr, y, x, 0.022, "gold", dome=0.95)
        canvas.over(rgb_pr, a_pr)

    draw_sparkle_safe(canvas, x, y, -0.15, gem_y + 0.17, 0.115, glow_r=0.085, intensity=0.96)
    return canvas.downsample(FINAL_SIZE)


# ---------------------------------------------------------------------------
# Action 1: icon_market_sort.png — dual opposing up/down arrows w/ ticks
# ---------------------------------------------------------------------------
def build_sort() -> Image.Image:
    x, y = make_grid(WORK_SIZE)
    canvas = Canvas()

    # Left UP arrow (champagne gold)
    up_x = -0.26
    up_head = [(up_x, 0.66), (up_x + 0.25, 0.34), (up_x - 0.25, 0.34)]
    d_up_shaft = sd_rounded_box(x, y, up_x, -0.08, 0.072, 0.46, 0.028)
    d_up_head = sd_polygon(x, y, up_head) - 0.022
    d_up = np.minimum(d_up_shaft, d_up_head)

    # Right DOWN arrow (warm ivory with gold collar accent)
    dn_x = 0.26
    dn_head = [(dn_x, -0.66), (dn_x + 0.25, -0.34), (dn_x - 0.25, -0.34)]
    d_dn_shaft = sd_rounded_box(x, y, dn_x, 0.08, 0.072, 0.46, 0.028)
    d_dn_head = sd_polygon(x, y, dn_head) - 0.022
    d_dn = np.minimum(d_dn_shaft, d_dn_head)

    apply_halo(canvas, x, y, np.minimum(d_up, d_dn), sigma=0.082, strength=0.12, max_dist=0.22)

    # Crisp horizontal rank/ruler ticks flanking outer sides (3 graduated ticks)
    for idx, (ty, tw) in enumerate(((0.18, 0.14), (0.0, 0.11), (-0.18, 0.08))):
        d_tl = sd_capsule(x, y, -0.66, ty, -0.66 + tw, ty, 0.026)
        rgb_tl, a_tl = shade_metallic_bevel(d_tl, y, x, 0.018, "ivory", dome=0.84)
        canvas.over(rgb_tl, a_tl)
    for idx, (ty, tw) in enumerate(((-0.18, 0.14), (0.0, 0.11), (0.18, 0.08))):
        d_tr = sd_capsule(x, y, 0.66 - tw, ty, 0.66, ty, 0.026)
        rgb_tr, a_tr = shade_metallic_bevel(d_tr, y, x, 0.018, "gold", dome=0.84)
        canvas.over(rgb_tr, a_tr)

    # Render UP arrow (gold with ivory shaft edge glint)
    rgb_u, a_u = shade_metallic_bevel(d_up, y, x, 0.048, "gold", dome=0.86)
    canvas.over(rgb_u, a_u)
    d_u_col = sd_rounded_box(x, y, up_x, -0.46, 0.095, 0.028, 0.012)
    rgb_uc, a_uc = shade_metallic_bevel(d_u_col, y, x, 0.018, "ivory", dome=0.88)
    canvas.over(rgb_uc, a_uc)

    # Render DOWN arrow (ivory with gold base collar)
    rgb_d, a_d = shade_metallic_bevel(d_dn, y, x, 0.048, "ivory", dome=0.86)
    canvas.over(rgb_d, a_d)
    d_d_col = sd_rounded_box(x, y, dn_x, 0.46, 0.095, 0.028, 0.012)
    rgb_dc, a_dc = shade_metallic_bevel(d_d_col, y, x, 0.018, "gold", dome=0.88)
    canvas.over(rgb_dc, a_dc)

    draw_sparkle_safe(canvas, x, y, up_x, 0.64, 0.082, glow_r=0.068, intensity=0.88)
    return canvas.downsample(FINAL_SIZE)


# ---------------------------------------------------------------------------
# Action 2: icon_market_deal_good.png — geometric percent/sparkle rosette badge
# ---------------------------------------------------------------------------
def build_deal_good() -> Image.Image:
    x, y = make_grid(WORK_SIZE)
    canvas = Canvas()

    # 8-lobe luxury scalloped deal seal rosette (distinct from icon_market_tag!)
    ang = np.arctan2(y, x)
    rr = np.sqrt(x * x + y * y)
    scallop = 0.056 * np.cos(ang * 8.0)
    d_badge = rr - (0.64 + scallop)

    apply_halo(canvas, x, y, d_badge, sigma=0.085, strength=0.14, max_dist=0.24)

    rgb_bg, a_bg = shade_metallic_bevel(d_badge, y, x, 0.064, "gold", dome=0.82)
    canvas.over(rgb_bg, a_bg)

    # Inner recessed warm ivory medallion plate
    d_in = sd_circle(x, y, 0.0, 0.0, 0.50)
    canvas.multiply_shadow(aa_mask(np.abs(d_in + 0.008) - 0.012, 0.004) * a_bg * 0.58)
    rgb_iv, a_iv = shade_metallic_bevel(d_in, y, x, 0.044, "ivory", dome=0.45, brushed_angle=0.4)
    canvas.over(rgb_iv, a_iv)

    # Subtle bronze engraved dashed-style ring accent
    d_eng = sd_ring(x, y, 0.0, 0.0, 0.43, 0.010)
    canvas.over(GOLD_BASE, aa_mask(d_eng, 0.004) * a_iv * 0.62)

    # Purely geometric percent emblem: diagonal beveled capsule bar + two hollow diamond pips (NO TEXT)
    d_slash = sd_capsule(x, y, -0.22, -0.25, 0.22, 0.25, 0.052)
    canvas.multiply_shadow(aa_mask(d_slash + 0.012, 0.022) * a_iv * 0.34)
    rgb_sl, a_sl = shade_metallic_bevel(d_slash, y, x, 0.032, "gold", dome=0.90)
    canvas.over(rgb_sl, a_sl)

    for px, py in ((-0.20, 0.19), (0.20, -0.19)):
        d_pip_o = sd_diamond(x, y, px, py, 0.125, 0.125) - 0.024
        d_pip_h = sd_diamond(x, y, px, py, 0.054, 0.054)
        d_pip = np.maximum(d_pip_o, -d_pip_h)
        canvas.multiply_shadow(aa_mask(d_pip_o + 0.012, 0.020) * a_iv * 0.32)
        rgb_p, a_p = shade_metallic_bevel(d_pip, y, x, 0.026, "gold", dome=0.92)
        canvas.over(rgb_p, a_p)

    # Crisp celestial sparkle crowning top-right notch
    draw_sparkle_safe(canvas, x, y, 0.52, 0.52, 0.125, glow_r=0.095, intensity=0.96)
    return canvas.downsample(FINAL_SIZE)


# ---------------------------------------------------------------------------
# Action 3: icon_market_trend_up.png — crisp ascending zigzag arrow
# ---------------------------------------------------------------------------
def build_trend_up() -> Image.Image:
    x, y = make_grid(WORK_SIZE)
    canvas = Canvas()

    # Subtle chart baseline bar at bottom for instant financial trend readability
    d_base = sd_capsule(x, y, -0.66, -0.56, 0.66, -0.56, 0.022)
    rgb_bs, a_bs = shade_metallic_bevel(d_base, y, x, 0.016, "bronze", dome=0.72)
    canvas.over(rgb_bs, a_bs)

    # Zigzag path vertices
    p0 = (-0.64, -0.34)
    p1 = (-0.18, 0.06)
    p2 = (0.12, -0.16)
    p3 = (0.50, 0.34)

    d1, _ = sd_segment(x, y, p0[0], p0[1], p1[0], p1[1])
    d2, _ = sd_segment(x, y, p1[0], p1[1], p2[0], p2[1])
    d3, _ = sd_segment(x, y, p2[0], p2[1], p3[0], p3[1])
    d_line = np.minimum(np.minimum(d1, d2), d3) - 0.068

    # Arrowhead oriented cleanly along final ascending vector (p2 -> p3)
    vx, vy = p3[0] - p2[0], p3[1] - p2[1]
    vl = math.hypot(vx, vy)
    ux, uy = vx / vl, vy / vl
    px, py = -uy, ux
    tip = (p3[0] + ux * 0.19, p3[1] + uy * 0.19)
    left_w = (p3[0] - ux * 0.12 + px * 0.22, p3[1] - uy * 0.12 + py * 0.22)
    right_w = (p3[0] - ux * 0.12 - px * 0.22, p3[1] - uy * 0.12 - py * 0.22)
    d_head = sd_polygon(x, y, [tip, left_w, right_w]) - 0.022

    d_arrow = np.minimum(d_line, d_head)
    apply_halo(canvas, x, y, d_arrow, sigma=0.088, strength=0.15, max_dist=0.25)

    # Crisp gold beveled ascending arrow
    rgb_a, a_a = shade_metallic_bevel(d_arrow, y, x, 0.052, "gold", dome=0.86)
    canvas.over(rgb_a, a_a)

    # Bright ivory central highlight core running along zigzag segments
    over_line_highlight(canvas, x, y, [(p0, p1), (p1, p2), (p2, p3)], half_w=0.012, color=IVORY_LIGHT, alpha_scale=0.68, clip_mask=a_a)

    # Tiny ivory pivot vertex diamonds at elbows
    for ex, ey in (p1, p2):
        d_el = sd_diamond(x, y, ex, ey, 0.062, 0.062) - 0.008
        rgb_e, a_e = shade_metallic_bevel(d_el, y, x, 0.018, "ivory", dome=0.94)
        canvas.over(rgb_e, a_e)

    draw_sparkle_safe(canvas, x, y, tip[0], tip[1], 0.105, glow_r=0.085, intensity=0.95)
    return canvas.downsample(FINAL_SIZE)


# ---------------------------------------------------------------------------
# Action 4: icon_market_trend_down.png — crisp descending zigzag arrow
# ---------------------------------------------------------------------------
def build_trend_down() -> Image.Image:
    x, y = make_grid(WORK_SIZE)
    canvas = Canvas()

    # Subtle chart baseline bar at bottom
    d_base = sd_capsule(x, y, -0.66, -0.56, 0.66, -0.56, 0.022)
    rgb_bs, a_bs = shade_metallic_bevel(d_base, y, x, 0.016, "bronze", dome=0.72)
    canvas.over(rgb_bs, a_bs)

    # Descending mirrored path vertices
    p0 = (-0.64, 0.40)
    p1 = (-0.18, 0.00)
    p2 = (0.12, 0.22)
    p3 = (0.50, -0.28)

    d1, _ = sd_segment(x, y, p0[0], p0[1], p1[0], p1[1])
    d2, _ = sd_segment(x, y, p1[0], p1[1], p2[0], p2[1])
    d3, _ = sd_segment(x, y, p2[0], p2[1], p3[0], p3[1])
    d_line = np.minimum(np.minimum(d1, d2), d3) - 0.068

    vx, vy = p3[0] - p2[0], p3[1] - p2[1]
    vl = math.hypot(vx, vy)
    ux, uy = vx / vl, vy / vl
    px, py = -uy, ux
    tip = (p3[0] + ux * 0.19, p3[1] + uy * 0.19)
    left_w = (p3[0] - ux * 0.12 + px * 0.22, p3[1] - uy * 0.12 + py * 0.22)
    right_w = (p3[0] - ux * 0.12 - px * 0.22, p3[1] - uy * 0.12 - py * 0.22)
    d_head = sd_polygon(x, y, [tip, left_w, right_w]) - 0.022

    d_arrow = np.minimum(d_line, d_head)
    apply_halo(canvas, x, y, d_arrow, sigma=0.088, strength=0.12, max_dist=0.25)

    # Warm brushed ivory shaft with sculpted champagne-gold arrowhead contrast
    rgb_ln, a_ln = shade_metallic_bevel(d_line, y, x, 0.050, "ivory", dome=0.86)
    canvas.over(rgb_ln, a_ln)
    rgb_hd, a_hd = shade_metallic_bevel(d_head, y, x, 0.044, "gold", dome=0.88)
    canvas.over(rgb_hd, a_hd)

    # Subtle bronze crease along bottom ridge of ivory line for crisp contrast
    over_line_highlight(canvas, x, y, [(p0, p1), (p1, p2), (p2, p3)], half_w=0.011, color=GOLD_BASE, alpha_scale=0.58, clip_mask=a_ln)

    for ex, ey in (p1, p2):
        d_el = sd_diamond(x, y, ex, ey, 0.062, 0.062) - 0.008
        rgb_e, a_e = shade_metallic_bevel(d_el, y, x, 0.018, "gold", dome=0.94)
        canvas.over(rgb_e, a_e)

    draw_sparkle_safe(canvas, x, y, -0.60, 0.42, 0.072, glow_r=0.058, intensity=0.80)
    return canvas.downsample(FINAL_SIZE)


# ---------------------------------------------------------------------------
# Action 5: icon_market_clock.png — refined chronograph dial w/ hands & crown
# ---------------------------------------------------------------------------
def build_clock() -> Image.Image:
    x, y = make_grid(WORK_SIZE)
    canvas = Canvas()

    cx, cy = 0.0, -0.07
    r_outer = 0.60

    apply_halo(canvas, x, y, sd_circle(x, y, cx, cy, r_outer), sigma=0.088, strength=0.13, max_dist=0.25)

    # Top pocket-watch bail bow ring
    d_bail = sd_ring(x, y, cx, cy + r_outer + 0.145, 0.105, 0.028)
    rgb_bl, a_bl = shade_metallic_bevel(d_bail, y, x, 0.022, "gold", dome=0.88)
    canvas.over(rgb_bl, a_bl)

    # Side chronograph pushers at 10:30 and 1:30
    for sx in (-1.0, 1.0):
        px, py = rot(x - cx, y - cy, sx * math.radians(38))
        d_push_neck = sd_rounded_box(px, py, 0.0, r_outer + 0.055, 0.036, 0.045, 0.010)
        d_push_cap = sd_rounded_box(px, py, 0.0, r_outer + 0.10, 0.068, 0.028, 0.014)
        rgb_ps, a_ps = shade_metallic_bevel(np.minimum(d_push_neck, d_push_cap), y, x, 0.020, "gold", dome=0.88)
        canvas.over(rgb_ps, a_ps)

    # Top crown stem & knurled knob
    d_neck = sd_rounded_box(x, y, cx, cy + r_outer + 0.05, 0.052, 0.052, 0.014)
    d_crown = sd_rounded_box(x, y, cx, cy + r_outer + 0.11, 0.098, 0.042, 0.018)
    rgb_cw, a_cw = shade_metallic_bevel(np.minimum(d_neck, d_crown), y, x, 0.026, "gold", dome=0.90)
    canvas.over(rgb_cw, a_cw)

    # Outer sculpted champagne-gold watch case & bezel
    d_case = sd_circle(x, y, cx, cy, r_outer)
    rgb_cs, a_cs = shade_metallic_bevel(d_case, y, x, 0.068, "gold", dome=0.84)
    canvas.over(rgb_cs, a_cs)

    # Recessed warm ivory enameled chronograph dial plate
    d_dial = sd_circle(x, y, cx, cy, r_outer - 0.088)
    canvas.multiply_shadow(aa_mask(np.abs(d_dial + 0.008) - 0.012, 0.004) * a_cs * 0.56)
    rgb_dl, a_dl = shade_metallic_bevel(d_dial, y, x, 0.048, "ivory", dome=0.32, brushed_angle=0.4)
    canvas.over(rgb_dl, a_dl)

    # Subtle bronze chapter ring hairline
    d_chap = sd_ring(x, y, cx, cy, 0.435, 0.008)
    canvas.over(GOLD_BASE, aa_mask(d_chap, 0.004) * a_dl * 0.65)

    # 12 horology baton markers (4 bold cardinal batons + 8 refined minor ticks)
    for h in range(12):
        ang = math.radians(90 - h * 30)
        hx, hy = rot(x - cx, y - cy, ang - math.pi * 0.5)
        if h % 3 == 0:
            d_mk = sd_rounded_box(hx, hy, 0.0, 0.365, 0.026, 0.068, 0.010)
            rgb_m, a_m = shade_metallic_bevel(d_mk, y, x, 0.016, "gold", dome=0.86)
        else:
            d_mk = sd_rounded_box(hx, hy, 0.0, 0.382, 0.014, 0.036, 0.007)
            rgb_m, a_m = shade_metallic_bevel(d_mk, y, x, 0.010, "bronze", dome=0.78)
        canvas.over(rgb_m, a_m)

    # Sculpted tapered clock hands set to classic luxury 10:10 horology pose
    h_ang = math.radians(150)
    m_ang = math.radians(32)
    h_tip = (cx + 0.275 * math.cos(h_ang), cy + 0.275 * math.sin(h_ang))
    m_tip = (cx + 0.365 * math.cos(m_ang), cy + 0.365 * math.sin(m_ang))

    d_hhand = sd_capsule(x, y, cx, cy, h_tip[0], h_tip[1], 0.038, 0.016)
    d_mhand = sd_capsule(x, y, cx, cy, m_tip[0], m_tip[1], 0.030, 0.012)
    canvas.multiply_shadow(aa_mask(np.minimum(d_hhand, d_mhand) + 0.014, 0.022) * a_dl * 0.36)
    rgb_hh, a_hh = shade_metallic_bevel(d_hhand, y, x, 0.022, "gold", dome=0.90)
    canvas.over(rgb_hh, a_hh)
    rgb_mh, a_mh = shade_metallic_bevel(d_mhand, y, x, 0.018, "bronze", dome=0.90)
    canvas.over(rgb_mh, a_mh)

    # Central faceted pinion cap
    d_cap = sd_circle(x, y, cx, cy, 0.068)
    rgb_cp, a_cp = shade_metallic_bevel(d_cap, y, x, 0.032, "gold", dome=0.94)
    canvas.over(rgb_cp, a_cp)
    d_cap_in = sd_circle(x, y, cx, cy, 0.028)
    rgb_ci, a_ci = shade_metallic_bevel(d_cap_in, y, x, 0.016, "ivory", dome=0.96)
    canvas.over(rgb_ci, a_ci)

    # Subtle glass dome reflection arc across upper-left dial
    d_gl = sd_arc(x, y, cx, cy, 0.45, math.radians(136), math.radians(30)) - 0.016
    canvas.over(IVORY_LIGHT, aa_mask(d_gl, 0.010) * a_dl * 0.42)

    draw_sparkle_safe(canvas, x, y, -0.34, 0.36, 0.080, glow_r=0.065, intensity=0.86)
    return canvas.downsample(FINAL_SIZE)


# ---------------------------------------------------------------------------
# Action 6: icon_market_check.png — faceted checkmark inside subtle thin ring
# ---------------------------------------------------------------------------
def build_check() -> Image.Image:
    x, y = make_grid(WORK_SIZE)
    canvas = Canvas()

    # Subtle thin circular gold halo ring with clean gap where check breaks out top-right
    d_ring_base = sd_ring(x, y, 0.0, 0.0, 0.63, 0.044)
    d_ring_cut = sd_circle(x, y, 0.44, 0.42, 0.165)
    d_ring_open = np.maximum(d_ring_base, -d_ring_cut)
    # Softly round the broken ring ends via smooth_min? Clean hard bevel ends look razor sharp too
    rgb_rg, a_rg = shade_metallic_bevel(d_ring_open, y, x, 0.036, "gold", dome=0.86)
    canvas.over(rgb_rg, a_rg)

    # Whisper-thin ivory inner accent arc opposite check
    d_in_arc = sd_arc(x, y, 0.0, 0.0, 0.562, math.radians(205), math.radians(110)) - 0.010
    rgb_ia, a_ia = shade_metallic_bevel(d_in_arc, y, x, 0.009, "ivory", dome=0.80)
    canvas.over(rgb_ia, a_ia)

    # Crisp faceted luxury checkmark breaking subtly outside ring at top-right
    p_l = (-0.40, -0.02)
    p_m = (-0.12, -0.30)
    p_r = (0.56, 0.38)
    d_s1, _ = sd_segment(x, y, p_l[0], p_l[1], p_m[0], p_m[1])
    d_s2, _ = sd_segment(x, y, p_m[0], p_m[1], p_r[0], p_r[1])
    d_chk_raw = np.minimum(d_s1, d_s2) - 0.095

    apply_halo(canvas, x, y, d_chk_raw, sigma=0.085, strength=0.14, max_dist=0.25)

    # Drop shadow behind check over ring crossing
    d_chk_sh = np.minimum(
        sd_segment(x, y + 0.024, p_l[0], p_l[1], p_m[0], p_m[1])[0],
        sd_segment(x, y + 0.024, p_m[0], p_m[1], p_r[0], p_r[1])[0],
    ) - 0.098
    canvas.multiply_shadow(aa_mask(d_chk_sh, 0.032) * a_rg * 0.58)

    # Faceted polygonal checkmark with razor center ridge (lit upper ivory-gold, lower mid-gold!)
    chk_top_poly = [
        (-0.48, 0.05),
        (-0.40, -0.02),
        (-0.12, -0.30),
        (0.56, 0.38),
        (0.49, 0.45),
        (-0.12, -0.16),
    ]
    chk_bot_poly = [
        (-0.40, -0.02),
        (-0.33, -0.10),
        (-0.12, -0.44),
        (0.63, 0.31),
        (0.56, 0.38),
        (-0.12, -0.30),
    ]
    # Crisp rounded outer metallic bevel shell
    d_chk_poly = np.minimum(sd_polygon(x, y, chk_top_poly), sd_polygon(x, y, chk_bot_poly)) - 0.012
    rgb_cb, a_cb = shade_metallic_bevel(d_chk_poly, y, x, 0.042, "gold", dome=0.82)
    canvas.over(rgb_cb, a_cb)

    # Upper lit facet plane (ivory-champagne sheen)
    over_facet(canvas, x, y, chk_top_poly, (-0.36, 0.62, 0.70), "ivory", 0.16, edge_darken=0.14)
    # Lower shaded facet plane (rich champagne gold)
    over_facet(canvas, x, y, chk_bot_poly, (0.42, -0.48, 0.77), "gold", -0.04, edge_darken=0.20)

    # Razor specular center crest ridge
    over_line_highlight(canvas, x, y, [(p_l, p_m), (p_m, p_r)], half_w=0.011, color=IVORY_LIGHT, alpha_scale=0.82, clip_mask=a_cb)

    draw_sparkle_safe(canvas, x, y, 0.56, 0.40, 0.118, glow_r=0.090, intensity=0.96)
    return canvas.downsample(FINAL_SIZE)


# ---------------------------------------------------------------------------
# Unity .meta generation & global GUID uniqueness check
# ---------------------------------------------------------------------------
def collect_all_existing_guids(exclude_paths: set[Path] | None = None) -> dict[str, Path]:
    exclude = {p.resolve() for p in (exclude_paths or set())}
    guids: dict[str, Path] = {}
    for meta in ASSETS_ROOT.rglob("*.meta"):
        if meta.resolve() in exclude:
            continue
        text = meta.read_text(encoding="utf-8", errors="ignore")
        m = GUID_RE.search(text)
        if m:
            guids[m.group(1)] = meta
    return guids


def pick_unique_guid(seed: str, existing_meta: Path, used_guids: set[str]) -> str:
    if existing_meta.exists():
        m = GUID_RE.search(existing_meta.read_text(encoding="utf-8", errors="ignore"))
        if m and m.group(1) not in used_guids:
            guid = m.group(1)
            used_guids.add(guid)
            return guid
    attempt = 0
    while True:
        digest = hashlib.sha256(f"planet-explorer:market-ui:{seed}:{attempt}".encode("utf-8")).hexdigest()[:32]
        if digest not in used_guids:
            used_guids.add(digest)
            return digest
        attempt += 1


def folder_meta_text(guid: str) -> str:
    return (
        "fileFormatVersion: 2\n"
        f"guid: {guid}\n"
        "folderAsset: yes\n"
        "DefaultImporter:\n"
        "  externalObjects: {}\n"
        "  userData: \n"
        "  assetBundleName: \n"
        "  assetBundleVariant: \n"
    )


def sprite_meta_text(guid: str) -> str:
    return f"""fileFormatVersion: 2
guid: {guid}
TextureImporter:
  internalIDToNameTable: []
  externalObjects: {{}}
  serializedVersion: 13
  mipmaps:
    mipMapMode: 0
    enableMipMap: 0
    sRGBTexture: 1
    linearTexture: 0
    fadeOut: 0
    borderMipMap: 0
    mipMapsPreserveCoverage: 0
    alphaTestReferenceValue: 0.5
    mipMapFadeDistanceStart: 1
    mipMapFadeDistanceEnd: 3
  bumpmap:
    convertToNormalMap: 0
    externalNormalMap: 0
    heightScale: 0.25
    normalMapFilter: 0
    flipGreenChannel: 0
  isReadable: 1
  streamingMipmaps: 0
  streamingMipmapsPriority: 0
  vTOnly: 0
  ignoreMipmapLimit: 0
  grayScaleToAlpha: 0
  generateCubemap: 6
  cubemapConvolution: 0
  seamlessCubemap: 0
  textureFormat: 1
  maxTextureSize: 128
  textureSettings:
    serializedVersion: 2
    filterMode: 1
    aniso: 4
    mipBias: 0
    wrapU: 1
    wrapV: 1
    wrapW: 1
  nPOTScale: 0
  lightmap: 0
  compressionQuality: 100
  spriteMode: 1
  spriteExtrude: 1
  spriteMeshType: 1
  alignment: 0
  spritePivot: {{x: 0.5, y: 0.5}}
  spritePixelsToUnits: 100
  spriteBorder: {{x: 0, y: 0, z: 0, w: 0}}
  spriteGenerateFallbackPhysicsShape: 1
  alphaUsage: 1
  alphaIsTransparency: 1
  spriteTessellationDetail: -1
  textureType: 8
  textureShape: 1
  singleChannelComponent: 0
  flipbookRows: 1
  flipbookColumns: 1
  maxTextureSizeSet: 0
  compressionQualitySet: 0
  textureFormatSet: 0
  ignorePlatformSupport: 0
  platformSettings:
  - serializedVersion: 3
    buildTarget: DefaultTexturePlatform
    maxTextureSize: 128
    resizeAlgorithm: 0
    textureFormat: -1
    textureCompression: 0
    compressionQuality: 100
    crunchedCompression: 0
    allowsAlphaSplitting: 0
    overridden: 0
    ignorePlatformSupport: 0
    androidETC2FallbackOverride: 0
    forceMaximumCompressionQuality_BC6H_BC7: 0
  spriteSheet:
    serializedVersion: 2
    sprites: []
    outline: []
    customData: []
    nameFileIdTable: []
  userData: 
  assetBundleName: 
  assetBundleVariant: 
"""


def build_qa_sheet(icons: list[tuple[str, Image.Image]], out_path: Path) -> None:
    """Create a dark obsidian #0A0A0B preview sheet (128px + 28px legibility chip)."""
    cols = min(5, max(1, len(icons)))
    rows = math.ceil(len(icons) / cols)
    cell_w, cell_h = 224, 246
    pad = 18
    header_h = 46
    w = pad + cols * (cell_w + pad)
    h = header_h + rows * (cell_h + pad) + pad
    sheet = Image.new("RGBA", (w, h), (10, 10, 11, 255))
    draw = ImageDraw.Draw(sheet)
    try:
        font = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf", 11)
        font_title = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 14)
    except Exception:
        font = ImageFont.load_default()
        font_title = font

    draw.text(
        (pad, 14),
        f"Global Market SDF UI Icons QA ({len(icons)} icons)  |  128x128 RGBA  |  #0A0A0B  |  128px + 28px",
        fill=(224, 189, 90, 255),
        font=font_title,
    )

    for idx, (name, img) in enumerate(icons):
        col = idx % cols
        row = idx // cols
        ox = pad + col * (cell_w + pad)
        oy = header_h + row * (cell_h + pad)
        draw.rounded_rectangle(
            [ox, oy, ox + cell_w, oy + cell_h],
            radius=8,
            fill=(10, 10, 11, 255),
            outline=(42, 40, 36, 255),
            width=1,
        )
        sheet.alpha_composite(img, (ox + (cell_w - 128) // 2, oy + 14))
        short = name.replace("icon_market_", "").replace(".png", "")
        draw.text((ox + 12, oy + 150), short, fill=(242, 236, 224, 255), font=font)
        chip_y = oy + 174
        draw.rounded_rectangle(
            [ox + 12, chip_y, ox + cell_w - 12, chip_y + 56],
            radius=6,
            fill=(20, 20, 22, 255),
            outline=(62, 52, 32, 255),
            width=1,
        )
        img_28 = img.resize((28, 28), Image.Resampling.LANCZOS)
        # Render 28px twice: directly on dark chip + on subtle bordered button pill
        draw.rounded_rectangle(
            [ox + 28, chip_y + 10, ox + 64, chip_y + 46],
            radius=5,
            fill=(10, 10, 11, 255),
            outline=(88, 72, 38, 255),
            width=1,
        )
        sheet.alpha_composite(img_28, (ox + 32, chip_y + 14))
        sheet.alpha_composite(img_28, (ox + 82, chip_y + 14))
        draw.text((ox + 122, chip_y + 21), "28px QA", fill=(176, 170, 158, 255), font=font)

    out_path.parent.mkdir(parents=True, exist_ok=True)
    sheet.convert("RGB").save(out_path, "PNG")


def verify_bounds_and_stats(name: str, img: Image.Image) -> None:
    arr = np.asarray(img)
    alpha = arr[..., 3]
    ys, xs = np.where(alpha > 12)
    solid_ys, solid_xs = np.where(alpha > 128)
    border_max = int(
        max(
            alpha[0, :].max(),
            alpha[-1, :].max(),
            alpha[:, 0].max(),
            alpha[:, -1].max(),
        )
    )
    zero_alpha_rgb_max = int(arr[alpha == 0, :3].max()) if np.any(alpha == 0) else 0
    assert img.size == (FINAL_SIZE, FINAL_SIZE), f"{name}: bad size {img.size}"
    assert img.mode == "RGBA", f"{name}: bad mode {img.mode}"
    assert solid_xs.size > 0, f"{name}: empty solid alpha!"
    assert zero_alpha_rgb_max == 0, f"{name}: non-zero RGB in transparent texels ({zero_alpha_rgb_max})"
    print(
        f"  {name}: size={img.size} mode={img.mode} "
        f"vis_bbox=({xs.min()},{ys.min()})..({xs.max()},{ys.max()}) "
        f"solid_bbox=({solid_xs.min()},{solid_ys.min()})..({solid_xs.max()},{solid_ys.max()}) "
        f"edge_alpha_max={border_max} transparent_px={int((alpha == 0).sum())}/{alpha.size}"
    )


def main() -> None:
    parser = argparse.ArgumentParser(description="Generate champagne-gold/ivory SDF Market UI icons + Unity Sprite metas.")
    parser.add_argument(
        "--only-new",
        action="store_true",
        help="Generate only the 20 new icons (never touch original 4 icons or Market.meta).",
    )
    parser.add_argument(
        "--regen-existing",
        action="store_true",
        help="Also regenerate Market.meta and the original 4 PR #67 icons (overwrites their bytes!).",
    )
    parser.add_argument(
        "--qa-path",
        type=Path,
        default=None,
        help="Optional override path for the dark QA contact sheet PNG.",
    )
    args = parser.parse_args()

    OUT_DIR.mkdir(parents=True, exist_ok=True)

    existing_4_builders = [
        ("icon_market_search.png", build_search),
        ("icon_market_mailbox.png", build_mailbox),
        ("icon_market_tag.png", build_tag),
        ("icon_market_stall.png", build_stall),
    ]
    new_20_builders = [
        # Categories (9)
        ("icon_market_cat_all.png", build_cat_all),
        ("icon_market_cat_equipment.png", build_cat_equipment),
        ("icon_market_cat_potions.png", build_cat_potions),
        ("icon_market_cat_minerals.png", build_cat_minerals),
        ("icon_market_cat_gems.png", build_cat_gems),
        ("icon_market_cat_food.png", build_cat_food),
        ("icon_market_cat_materials.png", build_cat_materials),
        ("icon_market_cat_blueprints.png", build_cat_blueprints),
        ("icon_market_cat_other.png", build_cat_other),
        # Equipment slot sub-filters (5)
        ("icon_market_slot_weapons.png", build_slot_weapons),
        ("icon_market_slot_shields.png", build_slot_shields),
        ("icon_market_slot_armor.png", build_slot_armor),
        ("icon_market_slot_accessories.png", build_slot_accessories),
        ("icon_market_slot_jewelry.png", build_slot_jewelry),
        # Actions / feedback / signals (6)
        ("icon_market_sort.png", build_sort),
        ("icon_market_deal_good.png", build_deal_good),
        ("icon_market_trend_up.png", build_trend_up),
        ("icon_market_trend_down.png", build_trend_down),
        ("icon_market_clock.png", build_clock),
        ("icon_market_check.png", build_check),
    ]

    if args.only_new:
        to_build = new_20_builders
        write_folder_meta = False
        qa_out = args.qa_path or QA_20_PATH
    elif args.regen_existing:
        to_build = existing_4_builders + new_20_builders
        write_folder_meta = True
        qa_out = args.qa_path or QA_20_PATH
    else:
        # Safe default: never touch existing PR #67 Market.meta or original 4 files if already on disk.
        to_build = []
        for name, fn in existing_4_builders:
            if not (OUT_DIR / name).exists() or not (OUT_DIR / f"{name}.meta").exists():
                to_build.append((name, fn))
        to_build.extend(new_20_builders)
        write_folder_meta = not OUT_DIR_META.exists()
        qa_out = args.qa_path or QA_20_PATH

    our_metas: set[Path] = {OUT_DIR / f"{name}.meta" for name, _ in to_build}
    if write_folder_meta:
        our_metas.add(OUT_DIR_META)

    existing_map = collect_all_existing_guids(exclude_paths=our_metas)
    used_guids = set(existing_map.keys())
    print(f"Scanned {len(used_guids)} existing GUIDs across Game/Assets/**/*.meta (preserved intact)")

    if write_folder_meta:
        folder_guid = pick_unique_guid("folder:Market", OUT_DIR_META, used_guids)
        OUT_DIR_META.write_text(folder_meta_text(folder_guid), encoding="utf-8", newline="\n")
        print(f"  Market.meta -> guid: {folder_guid}")

    rendered_qa: list[tuple[str, Image.Image]] = []
    new_20_names = {name for name, _ in new_20_builders}
    for name, fn in to_build:
        img = fn()
        out_png = OUT_DIR / name
        out_meta = OUT_DIR / f"{name}.meta"
        img.save(out_png, "PNG", optimize=True)
        guid = pick_unique_guid(name, out_meta, used_guids)
        out_meta.write_text(sprite_meta_text(guid), encoding="utf-8", newline="\n")
        verify_bounds_and_stats(name, img)
        print(f"    -> guid: {guid}")
        if args.regen_existing and name not in new_20_names:
            continue
        rendered_qa.append((name, img))

    build_qa_sheet(rendered_qa, qa_out)
    print(f"QA sheet saved: {qa_out}")


if __name__ == "__main__":
    main()
