#!/usr/bin/env python3
"""
Generate 4 crisp 128x128 RGBA transparent UI icons + Unity Sprite .meta files
under Game/Assets/Resources/Textures/UI/Market/ (plus Market.meta), styled in
anti-aliased champagne-gold (#E0BD5A) and warm ivory (#F2ECE0) metallic bevels
for the Obsidian AAA Global Market modal.

Outputs:
  - Game/Assets/Resources/Textures/UI/Market.meta
  - Game/Assets/Resources/Textures/UI/Market/icon_market_search.png (+ .meta)
  - Game/Assets/Resources/Textures/UI/Market/icon_market_mailbox.png (+ .meta)
  - Game/Assets/Resources/Textures/UI/Market/icon_market_tag.png (+ .meta)
  - Game/Assets/Resources/Textures/UI/Market/icon_market_stall.png (+ .meta)
  - /tmp/pe_market_icons_qa.png (dark obsidian 4x1 preview strip + small-size row)
"""

from __future__ import annotations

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
    """Create a dark obsidian 4x1 preview strip (plus 32px & 20px legibility row)."""
    cell_w, cell_h = 200, 260
    pad = 20
    w = pad + len(icons) * (cell_w + pad)
    h = cell_h + 44
    sheet = Image.new("RGBA", (w, h), (9, 9, 9, 255))
    draw = ImageDraw.Draw(sheet)
    try:
        font = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf", 12)
    except Exception:
        font = ImageFont.load_default()

    draw.text((pad, 12), "Market UI Icons QA  |  128x128 RGBA  |  Obsidian #0D0D0D  |  32px / 20px Check", fill=(224, 189, 90, 255), font=font)

    for idx, (name, img) in enumerate(icons):
        ox = pad + idx * (cell_w + pad)
        oy = 36
        # Pure obsidian panel background (#0D0D0D) with subtle hairline border (#282828)
        draw.rounded_rectangle([ox, oy, ox + cell_w, oy + cell_h - 12], radius=8, fill=(13, 13, 13, 255), outline=(40, 40, 40, 255), width=1)
        # Checkerboard tiny swatch strip? No, keep pure dark obsidian showcase, plus subtle #1C1C1C button preview
        sheet.alpha_composite(img, (ox + (cell_w - 128) // 2, oy + 16))
        # Label
        short = name.replace(".png", "")
        draw.text((ox + 12, oy + 154), short, fill=(242, 236, 224, 255), font=font)
        # Small-size readability bar (#171717 chip)
        chip_y = oy + 180
        draw.rounded_rectangle([ox + 18, chip_y, ox + cell_w - 18, chip_y + 52], radius=6, fill=(23, 23, 23, 255), outline=(56, 48, 30, 255), width=1)
        img_32 = img.resize((32, 32), Image.Resampling.LANCZOS)
        img_20 = img.resize((20, 20), Image.Resampling.LANCZOS)
        sheet.alpha_composite(img_32, (ox + 42, chip_y + 10))
        sheet.alpha_composite(img_20, (ox + 102, chip_y + 16))
        draw.text((ox + 132, chip_y + 18), "32/20", fill=(166, 162, 154, 255), font=font)

    out_path.parent.mkdir(parents=True, exist_ok=True)
    sheet.convert("RGB").save(out_path, "PNG")


def verify_bounds_and_stats(name: str, img: Image.Image) -> None:
    arr = np.asarray(img)
    alpha = arr[..., 3]
    ys, xs = np.where(alpha > 12)
    border_max = int(
        max(
            alpha[0, :].max(),
            alpha[-1, :].max(),
            alpha[:, 0].max(),
            alpha[:, -1].max(),
        )
    )
    solid_ys, solid_xs = np.where(alpha > 128)
    print(
        f"  {name}: size={img.size} mode={img.mode} "
        f"vis_bbox=({xs.min()},{ys.min()})..({xs.max()},{ys.max()}) "
        f"solid_bbox=({solid_xs.min()},{solid_ys.min()})..({solid_xs.max()},{solid_ys.max()}) "
        f"edge_alpha_max={border_max} transparent_px={int((alpha == 0).sum())}/{alpha.size}"
    )


def main() -> None:
    OUT_DIR.mkdir(parents=True, exist_ok=True)

    icon_builders = [
        ("icon_market_search.png", build_search),
        ("icon_market_mailbox.png", build_mailbox),
        ("icon_market_tag.png", build_tag),
        ("icon_market_stall.png", build_stall),
    ]

    our_metas = {OUT_DIR_META} | {OUT_DIR / f"{name}.meta" for name, _ in icon_builders}
    existing_map = collect_all_existing_guids(exclude_paths=our_metas)
    used_guids = set(existing_map.keys())
    print(f"Scanned {len(used_guids)} existing GUIDs across Game/Assets/**/*.meta")

    # Write folder meta
    folder_guid = pick_unique_guid("folder:Market", OUT_DIR_META, used_guids)
    OUT_DIR_META.write_text(folder_meta_text(folder_guid), encoding="utf-8", newline="\n")
    print(f"  Market.meta -> guid: {folder_guid}")

    rendered: list[tuple[str, Image.Image]] = []
    for name, fn in icon_builders:
        img = fn()
        out_png = OUT_DIR / name
        out_meta = OUT_DIR / f"{name}.meta"
        img.save(out_png, "PNG", optimize=True)
        guid = pick_unique_guid(name, out_meta, used_guids)
        out_meta.write_text(sprite_meta_text(guid), encoding="utf-8", newline="\n")
        verify_bounds_and_stats(name, img)
        print(f"    -> guid: {guid}")
        rendered.append((name, img))

    build_qa_sheet(rendered, QA_PATH)
    print(f"QA sheet saved: {QA_PATH}")


if __name__ == "__main__":
    main()
