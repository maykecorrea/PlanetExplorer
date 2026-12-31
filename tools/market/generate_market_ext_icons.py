#!/usr/bin/env python3
"""Generate 5 sculpted 128x128 RGBA champagne-gold/obsidian Market UI icons + Unity .meta files.

Outputs (under Game/Assets/Resources/Textures/UI/Market/):
  - icon_market_gavel.png (+ .meta)
  - icon_market_order.png (+ .meta)
  - icon_market_star_idle.png (+ .meta)
  - icon_market_star_active.png (+ .meta)
  - icon_market_bell.png (+ .meta)

Uses 4x supersampled (512x512 -> 128x128 premultiplied Lanczos) analytical SDFs
with height-field normal shading matching the existing Market icon palette:
  highlights #FFF7E0 / #F0CF86, mid #D8B46C, deep gold #B38E43, bronze/obsidian #4C3612.
"""
from __future__ import annotations

import argparse
import math
import pathlib
import re
import secrets
from typing import Callable

import numpy as np
from PIL import Image
from scipy import ndimage

REPO_ROOT = pathlib.Path(__file__).resolve().parents[2]
OUT_DIR = REPO_ROOT / "Game" / "Assets" / "Resources" / "Textures" / "UI" / "Market"

FINAL_SIZE = 128
SS = 4
CANVAS = FINAL_SIZE * SS  # 512x512

# Shared champagne-gold / warm-ivory / obsidian-bronze palette
GOLD_SPEC = np.array([255.0, 248.0, 224.0], dtype=np.float32)
GOLD_HI = np.array([240.0, 207.0, 134.0], dtype=np.float32)   # #F0CF86
GOLD_MID = np.array([216.0, 180.0, 108.0], dtype=np.float32)  # #D8B46C
GOLD_LOW = np.array([179.0, 142.0, 67.0], dtype=np.float32)   # #B38E43
GOLD_DARK = np.array([104.0, 74.0, 28.0], dtype=np.float32)   # deep antique crease

IVORY_HI = np.array([255.0, 252.0, 244.0], dtype=np.float32)
IVORY_MID = np.array([247.0, 237.0, 214.0], dtype=np.float32)
IVORY_LOW = np.array([208.0, 191.0, 158.0], dtype=np.float32)
IVORY_DARK = np.array([128.0, 108.0, 78.0], dtype=np.float32)

OBS_HI = np.array([108.0, 82.0, 44.0], dtype=np.float32)
OBS_MID = np.array([62.0, 46.0, 26.0], dtype=np.float32)
OBS_LOW = np.array([28.0, 22.0, 16.0], dtype=np.float32)

KEY_LIGHT = np.array([-0.46, -0.58, 0.67], dtype=np.float32)
KEY_LIGHT /= np.linalg.norm(KEY_LIGHT)
FILL_LIGHT = np.array([0.62, 0.35, 0.70], dtype=np.float32)
FILL_LIGHT /= np.linalg.norm(FILL_LIGHT)
VIEW_DIR = np.array([0.0, 0.0, 1.0], dtype=np.float32)

SPRITE_META_TEMPLATE = """fileFormatVersion: 2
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


def collect_existing_guids(assets_root: pathlib.Path, exclude: set[pathlib.Path]) -> set[str]:
    guids: set[str] = set()
    rx = re.compile(r"^guid:\s*([0-9a-f]{32})\s*$", re.MULTILINE)
    for meta in assets_root.rglob("*.meta"):
        if meta.resolve() in exclude:
            continue
        try:
            text = meta.read_text(encoding="utf-8", errors="ignore")
        except OSError:
            continue
        m = rx.search(text)
        if m:
            guids.add(m.group(1))
    return guids


def read_existing_guid(meta_path: pathlib.Path) -> str | None:
    if not meta_path.exists():
        return None
    m = re.search(
        r"^guid:\s*([0-9a-f]{32})\s*$",
        meta_path.read_text(encoding="utf-8", errors="ignore"),
        re.MULTILINE,
    )
    return m.group(1) if m else None


def allocate_guid(meta_path: pathlib.Path, used: set[str]) -> str:
    existing = read_existing_guid(meta_path)
    if existing and existing not in used:
        used.add(existing)
        return existing
    while True:
        g = secrets.token_hex(16)
        if g not in used:
            used.add(g)
            return g


# ---------------------------------------------------------------------------
# Grid & SDF primitives on normalized canvas [-1, 1] x [-1, 1]
# ---------------------------------------------------------------------------

def make_grid() -> tuple[np.ndarray, np.ndarray]:
    # Pixel centers mapped to [-1, 1]
    coords = (np.arange(CANVAS, dtype=np.float32) + 0.5) / CANVAS * 2.0 - 1.0
    xx, yy = np.meshgrid(coords, coords)
    return xx, yy


def smoothstep(edge0: float, edge1: float, x: np.ndarray | float) -> np.ndarray:
    t = np.clip((x - edge0) / (edge1 - edge0 + 1e-8), 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def aa_mask(sdf: np.ndarray, width: float = 0.0042) -> np.ndarray:
    """Crisp anti-aliased alpha coverage for signed distance (negative inside)."""
    return np.clip(0.5 - sdf / (width * 2.0), 0.0, 1.0)


def rotate(x: np.ndarray, y: np.ndarray, cx: float, cy: float, angle_deg: float) -> tuple[np.ndarray, np.ndarray]:
    a = math.radians(angle_deg)
    ca, sa = math.cos(a), math.sin(a)
    dx, dy = x - cx, y - cy
    return dx * ca + dy * sa, -dx * sa + dy * ca


def sd_circle(x: np.ndarray, y: np.ndarray, cx: float, cy: float, r: float) -> np.ndarray:
    return np.hypot(x - cx, y - cy) - r


def sd_box(x: np.ndarray, y: np.ndarray, hw: float, hh: float, r: float = 0.0) -> np.ndarray:
    qx = np.abs(x) - (hw - r)
    qy = np.abs(y) - (hh - r)
    outside = np.hypot(np.maximum(qx, 0.0), np.maximum(qy, 0.0))
    inside = np.minimum(np.maximum(qx, qy), 0.0)
    return outside + inside - r


def sd_segment(x: np.ndarray, y: np.ndarray, ax: float, ay: float, bx: float, by: float) -> np.ndarray:
    pax, pay = x - ax, y - ay
    bax, bay = bx - ax, by - ay
    h = np.clip((pax * bax + pay * bay) / (bax * bax + bay * bay + 1e-12), 0.0, 1.0)
    return np.hypot(pax - bax * h, pay - bay * h)


def sd_capsule(x: np.ndarray, y: np.ndarray, ax: float, ay: float, bx: float, by: float, r: float) -> np.ndarray:
    return sd_segment(x, y, ax, ay, bx, by) - r


def sd_polygon(x: np.ndarray, y: np.ndarray, verts: list[tuple[float, float]]) -> np.ndarray:
    """Exact signed Euclidean distance to a closed 2D polygon (negative inside)."""
    n = len(verts)
    d2 = np.full_like(x, 1e9, dtype=np.float32)
    inside = np.zeros(x.shape, dtype=bool)
    for i in range(n):
        ax, ay = verts[i]
        bx, by = verts[(i + 1) % n]
        ex, ey = bx - ax, by - ay
        wx, wy = x - ax, y - ay
        denom = ex * ex + ey * ey + 1e-12
        t = np.clip((wx * ex + wy * ey) / denom, 0.0, 1.0)
        dx = wx - ex * t
        dy = wy - ey * t
        d2 = np.minimum(d2, dx * dx + dy * dy)
        cond = ((ay > y) != (by > y)) & (x < (bx - ax) * (y - ay) / (by - ay + 1e-12) + ax)
        inside ^= cond
    d = np.sqrt(d2)
    return np.where(inside, -d, d)


def sd_ellipse_approx(x: np.ndarray, y: np.ndarray, rx: float, ry: float) -> np.ndarray:
    k0 = np.hypot(x / rx, y / ry)
    k1 = np.hypot(x / (rx * rx), y / (ry * ry))
    return k0 * (k0 - 1.0) / (k1 + 1e-8)


def smin(a: np.ndarray, b: np.ndarray, k: float) -> np.ndarray:
    h = np.clip(0.5 + 0.5 * (b - a) / (k + 1e-8), 0.0, 1.0)
    return b * (1.0 - h) + a * h - k * h * (1.0 - h)


def star_5pt_vertices(
    cx: float,
    cy: float,
    outer_r: float,
    inner_r: float,
    rot_deg: float = -90.0,
) -> list[tuple[float, float]]:
    pts: list[tuple[float, float]] = []
    for i in range(10):
        ang = math.radians(rot_deg + i * 36.0)
        r = outer_r if i % 2 == 0 else inner_r
        pts.append((cx + math.cos(ang) * r, cy + math.sin(ang) * r))
    return pts


# ---------------------------------------------------------------------------
# Shading & compositing helpers (non-premultiplied float32 RGBA in [0, 1])
# ---------------------------------------------------------------------------

def new_canvas() -> np.ndarray:
    return np.zeros((CANVAS, CANVAS, 4), dtype=np.float32)


def alpha_over(dst: np.ndarray, rgb: np.ndarray, alpha: np.ndarray) -> np.ndarray:
    """Standard Porter-Duff Src-Over returning non-premultiplied RGBA float32 in [0, 255] / [0, 1]."""
    sa = np.clip(alpha, 0.0, 1.0)[..., None]
    da = dst[..., 3:4]
    oa = sa + da * (1.0 - sa)
    num = rgb * sa + dst[..., :3] * da * (1.0 - sa)
    out_rgb = np.where(oa > 1e-5, num / np.maximum(oa, 1e-5), dst[..., :3])
    return np.concatenate([out_rgb, oa], axis=-1)


def normals_from_height(height: np.ndarray, scale: float = 1.0, smooth_sigma: float = 0.0) -> np.ndarray:
    h = ndimage.gaussian_filter(height, sigma=smooth_sigma) if smooth_sigma > 0.0 else height
    gx = ndimage.sobel(h, axis=1, mode="nearest") * 0.25 * (CANVAS * 0.5) * 0.028 * scale
    gy = ndimage.sobel(h, axis=0, mode="nearest") * 0.25 * (CANVAS * 0.5) * 0.028 * scale
    nx, ny, nz = -gx, -gy, np.ones_like(h)
    inv = 1.0 / np.sqrt(nx * nx + ny * ny + nz * nz + 1e-12)
    return np.stack([nx * inv, ny * inv, nz * inv], axis=-1)


def bevel_height(sdf: np.ndarray, bevel_w: float, dome: float = 0.45) -> np.ndarray:
    """Smooth convex metallic bevel height from SDF."""
    t = np.clip(-sdf / max(bevel_w, 1e-5), 0.0, 1.0)
    # Mix quarter-circle round bevel and gentle linear slope for crisp edge reflections
    curved = np.sqrt(np.maximum(1.0 - (1.0 - t) ** 2, 0.0))
    return curved * (1.0 - dome) + np.sin(t * math.pi * 0.5) * dome


def shade_gold(
    n: np.ndarray,
    sdf: np.ndarray | None = None,
    rim_width: float = 0.022,
    bright_boost: float = 0.0,
    spec_power: float = 34.0,
    spec_strength: float = 0.78,
) -> np.ndarray:
    ndotl = np.clip(np.sum(n * KEY_LIGHT, axis=-1), 0.0, 1.0)
    nfill = np.clip(np.sum(n * FILL_LIGHT, axis=-1), 0.0, 1.0)
    h_vec = KEY_LIGHT + VIEW_DIR
    h_vec /= np.linalg.norm(h_vec)
    spec = np.clip(np.sum(n * h_vec, axis=-1), 0.0, 1.0) ** spec_power

    # Subtle metallic anisotropy band simulating studio reflection overhead
    band = np.exp(-((n[..., 1] + 0.36 + 0.22 * n[..., 0]) / 0.26) ** 2) * 0.30
    fresnel = (1.0 - np.clip(n[..., 2], 0.0, 1.0)) ** 2.6

    lit = np.clip(0.14 + ndotl * 0.72 + nfill * 0.20 + band + bright_boost, 0.0, 1.25)

    # Rich 4-stop champagne gold ramp (#684A1C -> #B38E43 -> #D8B46C -> #F0CF86 -> #FFF8E0)
    rgb = np.zeros((*n.shape[:2], 3), dtype=np.float32)
    t0 = np.clip(lit / 0.32, 0.0, 1.0)[..., None]
    t1 = np.clip((lit - 0.32) / 0.28, 0.0, 1.0)[..., None]
    t2 = np.clip((lit - 0.60) / 0.28, 0.0, 1.0)[..., None]
    t3 = np.clip((lit - 0.88) / 0.32, 0.0, 1.0)[..., None]
    rgb = GOLD_DARK * (1.0 - t0) + GOLD_LOW * t0
    rgb = rgb * (1.0 - t1) + GOLD_MID * t1
    rgb = rgb * (1.0 - t2) + GOLD_HI * t2
    rgb = rgb * (1.0 - t3) + GOLD_SPEC * t3

    # Cool-warm studio specular gleam + crisp bounce rim
    rgb = rgb + GOLD_SPEC * (spec * spec_strength)[..., None]
    rgb = rgb + GOLD_HI * (fresnel * 0.26 * (0.35 + 0.65 * nfill))[..., None]

    # Subtle darker antique-bronze outline hugging outer edge for crisp dark-obsidian separation
    if sdf is not None:
        edge = smoothstep(-rim_width, -0.002, sdf)
        rgb = rgb * (1.0 - edge[..., None] * 0.44) + GOLD_DARK * (edge[..., None] * 0.44)
    return np.clip(rgb, 0.0, 255.0)


def shade_ivory(n: np.ndarray, sdf: np.ndarray | None = None, rim_width: float = 0.020) -> np.ndarray:
    ndotl = np.clip(np.sum(n * KEY_LIGHT, axis=-1), 0.0, 1.0)
    nfill = np.clip(np.sum(n * FILL_LIGHT, axis=-1), 0.0, 1.0)
    lit = np.clip(0.32 + ndotl * 0.60 + nfill * 0.14, 0.0, 1.0)
    t0 = np.clip(lit / 0.55, 0.0, 1.0)[..., None]
    t1 = np.clip((lit - 0.55) / 0.45, 0.0, 1.0)[..., None]
    rgb = IVORY_LOW * (1.0 - t0) + IVORY_MID * t0
    rgb = rgb * (1.0 - t1) + IVORY_HI * t1
    if sdf is not None:
        edge = smoothstep(-rim_width, -0.002, sdf)
        rgb = rgb * (1.0 - edge[..., None] * 0.36) + IVORY_DARK * (edge[..., None] * 0.36)
    return np.clip(rgb, 0.0, 255.0)


def shade_obsidian(n: np.ndarray, sdf: np.ndarray | None = None, rim_width: float = 0.020) -> np.ndarray:
    ndotl = np.clip(np.sum(n * KEY_LIGHT, axis=-1), 0.0, 1.0)
    h_vec = KEY_LIGHT + VIEW_DIR
    h_vec /= np.linalg.norm(h_vec)
    spec = np.clip(np.sum(n * h_vec, axis=-1), 0.0, 1.0) ** 24.0
    lit = np.clip(0.18 + ndotl * 0.72, 0.0, 1.0)
    t0 = np.clip(lit / 0.52, 0.0, 1.0)[..., None]
    t1 = np.clip((lit - 0.52) / 0.48, 0.0, 1.0)[..., None]
    rgb = OBS_LOW * (1.0 - t0) + OBS_MID * t0
    rgb = rgb * (1.0 - t1) + OBS_HI * t1
    rgb = rgb + GOLD_HI * (spec * 0.24)[..., None]
    if sdf is not None:
        edge = smoothstep(-rim_width, -0.002, sdf)
        rgb = rgb * (1.0 - edge[..., None] * 0.45) + OBS_LOW * (edge[..., None] * 0.45)
    return np.clip(rgb, 0.0, 255.0)


def add_halo_from_sdf(
    canvas: np.ndarray,
    sdf: np.ndarray,
    radius: float = 0.16,
    strength: float = 0.25,
    color: np.ndarray = GOLD_HI,
) -> np.ndarray:
    """Soft champagne radial aura around silhouette, guaranteed zero well before image border."""
    falloff = np.clip(1.0 - np.maximum(sdf, 0.0) / max(radius, 1e-5), 0.0, 1.0) ** 2.35
    # Window envelope so borders stay strictly zero alpha
    yy, xx = make_grid()
    edge_dist = np.maximum(np.abs(xx), np.abs(yy))
    border_fade = 1.0 - smoothstep(0.84, 0.96, edge_dist)
    alpha = falloff * border_fade * strength
    rgb = np.broadcast_to(color[None, None, :], (*sdf.shape, 3))
    return alpha_over(canvas, rgb, alpha)


def add_shadow_from_sdf(
    canvas: np.ndarray,
    sdf: np.ndarray,
    blur_sigma: float = 9.0,
    opacity: float = 0.42,
) -> np.ndarray:
    mask = (sdf < 0.0).astype(np.float32)
    soft = ndimage.gaussian_filter(mask, sigma=blur_sigma) * opacity
    rgb = np.broadcast_to(np.array([18.0, 12.0, 4.0], dtype=np.float32)[None, None, :], (*sdf.shape, 3))
    return alpha_over(canvas, rgb, soft)


def add_glint(
    canvas: np.ndarray,
    cx: float,
    cy: float,
    radius: float = 0.11,
    intensity: float = 0.88,
) -> np.ndarray:
    """Subtle crisp 4-point specular glint matching existing Market icons."""
    xx, yy = make_grid()
    dx, dy = xx - cx, yy - cy
    d = np.hypot(dx, dy)
    ax, ay = np.abs(dx), np.abs(dy)
    # Tight horizontal & vertical star rays + soft center bloom
    ray_x = np.exp(-(ay / (radius * 0.09)) ** 2) * np.clip(1.0 - ax / radius, 0.0, 1.0) ** 1.7
    ray_y = np.exp(-(ax / (radius * 0.09)) ** 2) * np.clip(1.0 - ay / radius, 0.0, 1.0) ** 1.7
    core = np.clip(1.0 - d / (radius * 0.55), 0.0, 1.0) ** 2.4
    alpha = np.clip((ray_x + ray_y) * 0.72 + core * 0.85, 0.0, 1.0) * intensity
    # Zero out past window
    edge_dist = np.maximum(np.abs(xx), np.abs(yy))
    alpha *= 1.0 - smoothstep(0.84, 0.96, edge_dist)
    t = np.clip(core * 1.15, 0.0, 1.0)[..., None]
    rgb = GOLD_HI * (1.0 - t) + np.array([255.0, 253.0, 244.0], dtype=np.float32) * t
    return alpha_over(canvas, rgb, alpha)


def finalize_icon(canvas: np.ndarray) -> Image.Image:
    """Downsample 512x512 float RGBA to 128x128 RGBA with clean premultiplied Lanczos & zero border alpha."""
    rgba_u8 = np.clip(np.round(canvas), 0.0, 255.0)
    rgba_u8[..., 3] = np.clip(np.round(canvas[..., 3] * 255.0), 0.0, 255.0)
    img_hi = Image.fromarray(rgba_u8.astype(np.uint8), mode="RGBA")
    # Premultiplied RGBA Lanczos eliminates dark/white fringe matting along alpha transitions.
    img_premul = img_hi.convert("RGBa")
    img_small = img_premul.resize((FINAL_SIZE, FINAL_SIZE), Image.Resampling.LANCZOS).convert("RGBA")
    arr = np.array(img_small, dtype=np.uint8)
    # Enforce strictly zero alpha on outermost 2px safety frame (prevents wrap/bleed artifacts).
    arr[:2, :, 3] = 0
    arr[-2:, :, 3] = 0
    arr[:, :2, 3] = 0
    arr[:, -2:, 3] = 0
    # Keep transparent pixel RGB clean warm gold so GPU bilinear sampling never pulls dark matte.
    zero_mask = arr[..., 3] == 0
    arr[zero_mask, 0] = 240
    arr[zero_mask, 1] = 207
    arr[zero_mask, 2] = 134
    return Image.fromarray(arr, mode="RGBA")


def paint_part(
    canvas: np.ndarray,
    sdf: np.ndarray,
    shader: Callable[[np.ndarray, np.ndarray], np.ndarray],
    bevel_w: float = 0.055,
    normal_scale: float = 1.0,
    dome: float = 0.55,
    smooth_sigma: float = 1.1,
    alpha_scale: float = 1.0,
    extra_height: np.ndarray | None = None,
) -> np.ndarray:
    h = bevel_height(sdf, bevel_w, dome=dome)
    if extra_height is not None:
        h = h + extra_height
    n = normals_from_height(h, scale=normal_scale, smooth_sigma=smooth_sigma)
    rgb = shader(n, sdf)
    alpha = aa_mask(sdf) * alpha_scale
    return alpha_over(canvas, rgb, alpha)


# ---------------------------------------------------------------------------
# Icon 1: icon_market_gavel
# ---------------------------------------------------------------------------

def shade_walnut(n: np.ndarray, sdf: np.ndarray | None = None, rim_width: float = 0.020) -> np.ndarray:
    """Warm dark walnut-bronze grip material readable against both obsidian and light UI."""
    ndotl = np.clip(np.sum(n * KEY_LIGHT, axis=-1), 0.0, 1.0)
    nfill = np.clip(np.sum(n * FILL_LIGHT, axis=-1), 0.0, 1.0)
    h_vec = KEY_LIGHT + VIEW_DIR
    h_vec /= np.linalg.norm(h_vec)
    spec = np.clip(np.sum(n * h_vec, axis=-1), 0.0, 1.0) ** 20.0
    lit = np.clip(0.20 + ndotl * 0.68 + nfill * 0.16, 0.0, 1.0)
    w_low = np.array([52.0, 36.0, 18.0], dtype=np.float32)
    w_mid = np.array([104.0, 74.0, 36.0], dtype=np.float32)
    w_hi = np.array([154.0, 114.0, 58.0], dtype=np.float32)
    t0 = np.clip(lit / 0.50, 0.0, 1.0)[..., None]
    t1 = np.clip((lit - 0.50) / 0.50, 0.0, 1.0)[..., None]
    rgb = w_low * (1.0 - t0) + w_mid * t0
    rgb = rgb * (1.0 - t1) + w_hi * t1
    rgb = rgb + GOLD_HI * (spec * 0.30)[..., None]
    if sdf is not None:
        edge = smoothstep(-rim_width, -0.002, sdf)
        rgb = rgb * (1.0 - edge[..., None] * 0.40) + w_low * (edge[..., None] * 0.40)
    return np.clip(rgb, 0.0, 255.0)


def build_gavel() -> Image.Image:
    xx, yy = make_grid()
    canvas = new_canvas()

    # Sound block (lower-left luxury pedestal, optically balanced with diagonal gavel)
    bx, by = -0.15, 0.56
    block_top_d = sd_box(xx - bx, yy - (by - 0.005), 0.37, 0.072, r=0.026)
    block_base_d = sd_box(xx - bx, yy - (by + 0.088), 0.47, 0.074, r=0.036)
    block_rim_d = sd_box(xx - bx, yy - (by - 0.068), 0.40, 0.025, r=0.017)

    # Gavel local frame: head axis along +ux (angled -36 deg upper-right),
    # handle sweeps along +uy (angled +54 deg lower-right), clear of sound block.
    gx, gy = 0.02, -0.20
    ux, uy = rotate(xx, yy, gx, gy, -36.0)

    # Handle geometry along +uy from collar (0.08) to pommel (0.86)
    t_h = np.clip((uy - 0.14) / 0.68, 0.0, 1.0)
    hw_profile = 0.048 + 0.030 * (t_h ** 1.15)
    handle_shaft_d = np.maximum(np.abs(ux) - hw_profile, np.maximum(0.06 - uy, uy - 0.84))
    handle_shaft_d = np.minimum(handle_shaft_d, sd_circle(ux, uy, 0.0, 0.82, 0.080))
    handle_ring1_d = sd_box(ux, uy - 0.28, 0.072, 0.026, r=0.015)
    handle_ring2_d = sd_box(ux, uy - 0.68, 0.094, 0.027, r=0.015)
    handle_pommel_d = sd_circle(ux, uy, 0.0, 0.85, 0.090)
    handle_pommel_collar_d = sd_box(ux, uy - 0.79, 0.100, 0.025, r=0.014)

    # Head geometry along ux in [-0.45, +0.45], gently waisted turned barrel (NaN-safe!)
    cos_w = np.maximum(np.cos(np.clip(ux / 0.30, -1.0, 1.0) * math.pi * 0.5), 0.0)
    waist = 0.026 * (cos_w ** 1.5)
    head_half_h = 0.215 - waist
    head_barrel_d = np.maximum(np.abs(uy) - head_half_h, np.abs(ux) - 0.32)
    # Sculpted gold end caps / striking faces (flared stepped ferrules + domed faces)
    cap_l_d = sd_box(ux + 0.335, uy, 0.072, 0.236, r=0.032)
    cap_r_d = sd_box(ux - 0.335, uy, 0.072, 0.236, r=0.032)
    face_l_d = sd_box(ux + 0.418, uy, 0.028, 0.194, r=0.024)
    face_r_d = sd_box(ux - 0.418, uy, 0.028, 0.194, r=0.024)
    # Raised inner collar rings
    collar_l_d = sd_box(ux + 0.236, uy, 0.023, 0.218, r=0.014)
    collar_r_d = sd_box(ux - 0.236, uy, 0.023, 0.218, r=0.014)
    # Center mounting band + diamond medallion
    mid_band_d = sd_box(ux, uy, 0.086, 0.226, r=0.022)
    dx_m, dy_m = rotate(ux, uy, 0.0, 0.0, 45.0)
    medallion_d = sd_box(dx_m, dy_m, 0.068, 0.068, r=0.012)
    medallion_gem_d = sd_box(dx_m, dy_m, 0.038, 0.038, r=0.006)
    neck_d = sd_box(ux, uy - 0.215, 0.080, 0.038, r=0.016)

    # Combined silhouette SDF for soft golden halo
    all_d = block_top_d
    for d in (
        block_base_d, block_rim_d, handle_shaft_d, handle_ring1_d, handle_ring2_d,
        handle_pommel_d, handle_pommel_collar_d, head_barrel_d, cap_l_d, cap_r_d,
        face_l_d, face_r_d, mid_band_d, neck_d,
    ):
        all_d = np.minimum(all_d, d)

    canvas = add_halo_from_sdf(canvas, all_d, radius=0.19, strength=0.24)

    # 1. Sound block pedestal (gold lower tier, walnut riser, bright gold top strike rim)
    canvas = paint_part(
        canvas, block_base_d,
        lambda n, s: shade_gold(n, s, rim_width=0.022, bright_boost=0.02),
        bevel_w=0.050, normal_scale=1.20, dome=0.58,
    )
    canvas = paint_part(
        canvas, block_top_d,
        lambda n, s: shade_walnut(n, s, rim_width=0.020),
        bevel_w=0.044, normal_scale=1.15, dome=0.60,
    )
    canvas = alpha_over(
        canvas,
        np.broadcast_to(OBS_LOW[None, None, :], (*xx.shape, 3)),
        smoothstep(0.035, 0.0, np.abs(yy - (by + 0.028))) * aa_mask(block_base_d) * 0.42,
    )
    canvas = paint_part(
        canvas, block_rim_d,
        lambda n, s: shade_gold(n, s, rim_width=0.016, bright_boost=0.08),
        bevel_w=0.020, normal_scale=1.10, dome=0.65,
    )

    # 2. Turned handle (warm walnut-bronze + cylindrical height curve)
    cyl_handle = np.sqrt(np.maximum(1.0 - (ux / (hw_profile + 1e-4)) ** 2, 0.0)) * 0.70
    canvas = paint_part(
        canvas, handle_shaft_d,
        lambda n, s: shade_walnut(n, s, rim_width=0.020),
        bevel_w=0.040, normal_scale=1.25, dome=0.60, extra_height=cyl_handle,
    )
    # Handle ferrule rings & pommel
    for rd in (handle_ring1_d, handle_ring2_d, handle_pommel_collar_d):
        cyl_r = np.sqrt(np.maximum(1.0 - (ux / 0.115) ** 2, 0.0)) * 0.35
        canvas = paint_part(
            canvas, rd,
            lambda n, s: shade_gold(n, s, rim_width=0.015, bright_boost=0.05),
            bevel_w=0.022, normal_scale=1.15, dome=0.65, extra_height=cyl_r,
        )
    canvas = paint_part(
        canvas, handle_pommel_d,
        lambda n, s: shade_gold(n, s, rim_width=0.018, bright_boost=0.04),
        bevel_w=0.078, normal_scale=1.20, dome=0.80,
    )
    canvas = paint_part(
        canvas, neck_d,
        lambda n, s: shade_gold(n, s, rim_width=0.016, bright_boost=0.02),
        bevel_w=0.026, normal_scale=1.12, dome=0.65,
    )

    # 3. Head barrel (rich turned walnut core with smooth cylindrical lathe profile)
    cyl_head = np.sqrt(np.maximum(1.0 - (uy / (head_half_h + 1e-4)) ** 2, 0.0)) * 0.92
    canvas = paint_part(
        canvas, head_barrel_d,
        lambda n, s: shade_walnut(n, s, rim_width=0.022),
        bevel_w=0.054, normal_scale=1.18, dome=0.45, extra_height=cyl_head,
    )
    # Inner chamfered gold bands
    for cd in (collar_l_d, collar_r_d):
        canvas = paint_part(
            canvas, cd,
            lambda n, s: shade_gold(n, s, rim_width=0.016, bright_boost=0.05),
            bevel_w=0.022, normal_scale=1.15, dome=0.55, extra_height=cyl_head * 0.72,
        )
    # Striking dome faces & flared gold caps
    for fd in (face_l_d, face_r_d):
        canvas = paint_part(
            canvas, fd,
            lambda n, s: shade_gold(n, s, rim_width=0.018, bright_boost=0.0),
            bevel_w=0.032, normal_scale=1.15, dome=0.72, extra_height=cyl_head * 0.55,
        )
    for cd in (cap_l_d, cap_r_d):
        canvas = paint_part(
            canvas, cd,
            lambda n, s: shade_gold(n, s, rim_width=0.020, bright_boost=0.06),
            bevel_w=0.044, normal_scale=1.20, dome=0.55, extra_height=cyl_head * 0.85,
        )
    # Engraved circumferential ring groove on each cap
    for gx_off in (-0.335, 0.335):
        groove = np.exp(-((ux - gx_off) / 0.012) ** 2) * aa_mask(
            cap_l_d if gx_off < 0 else cap_r_d
        )
        canvas = alpha_over(
            canvas,
            np.broadcast_to(GOLD_DARK[None, None, :], (*xx.shape, 3)),
            groove * 0.42,
        )

    # Center sculpted gold collar band + faceted ivory-gold diamond crest
    canvas = paint_part(
        canvas, mid_band_d,
        lambda n, s: shade_gold(n, s, rim_width=0.018, bright_boost=0.04),
        bevel_w=0.038, normal_scale=1.15, dome=0.55, extra_height=cyl_head * 0.78,
    )
    canvas = add_shadow_from_sdf(canvas, medallion_d, blur_sigma=3.5, opacity=0.35)
    canvas = paint_part(
        canvas, medallion_d,
        lambda n, s: shade_gold(n, s, rim_width=0.014, bright_boost=0.08),
        bevel_w=0.028, normal_scale=1.25, dome=0.35,
    )
    canvas = paint_part(
        canvas, medallion_gem_d,
        lambda n, s: shade_ivory(n, s, rim_width=0.012),
        bevel_w=0.022, normal_scale=1.2, dome=0.45,
    )

    # Crisp specular highlight glint on upper-right gold cap peak
    gx_s = gx + 0.335 * math.cos(math.radians(-36.0)) - (-0.20) * math.sin(math.radians(-36.0))
    gy_s = gy + 0.335 * math.sin(math.radians(-36.0)) + (-0.20) * math.cos(math.radians(-36.0))
    canvas = add_glint(canvas, gx_s, gy_s, radius=0.145, intensity=0.92)

    return finalize_icon(canvas)


# ---------------------------------------------------------------------------
# Icon 2: icon_market_order
# ---------------------------------------------------------------------------

def build_order() -> Image.Image:
    xx, yy = make_grid()
    canvas = new_canvas()

    # Slightly shifted upper-left so bottom-right gold coin badge balances the frame
    sx, sy = -0.09, -0.03
    lx, ly = xx - sx, yy - sy

    # Parchment scroll sheet & side gold trims
    sheet_d = sd_box(lx, ly, 0.48, 0.56, r=0.026)
    inner_frame_outer = sd_box(lx, ly, 0.375, 0.435, r=0.020)
    inner_frame_inner = sd_box(lx, ly, 0.355, 0.415, r=0.012)
    inner_frame_d = np.maximum(inner_frame_outer, -inner_frame_inner)
    border_l_d = sd_box(lx + 0.465, ly, 0.032, 0.555, r=0.016)
    border_r_d = sd_box(lx - 0.465, ly, 0.032, 0.555, r=0.016)

    # Rolled top & bottom scroll cylinders + end caps & finial beads
    roll_top_d = sd_box(lx, ly + 0.585, 0.51, 0.072, r=0.068)
    roll_bot_d = sd_box(lx, ly - 0.585, 0.51, 0.072, r=0.068)
    endcaps = [
        sd_box(lx + 0.485, ly + 0.585, 0.066, 0.088, r=0.028),
        sd_box(lx - 0.485, ly + 0.585, 0.066, 0.088, r=0.028),
        sd_box(lx + 0.485, ly - 0.585, 0.066, 0.088, r=0.028),
        sd_box(lx - 0.485, ly - 0.585, 0.066, 0.088, r=0.028),
    ]
    finials = [
        sd_circle(lx, ly, -0.585, -0.585, 0.038),
        sd_circle(lx, ly, 0.585, -0.585, 0.038),
        sd_circle(lx, ly, -0.585, 0.585, 0.038),
        sd_circle(lx, ly, 0.585, 0.585, 0.038),
    ]

    # Top wax seal header emblem (small sculpted scalloped gold stamp)
    # Plus crisp horizontal ledger rule lines
    header_bar_d = sd_box(lx + 0.015, ly + 0.255, 0.255, 0.030, r=0.022)
    rule_1_d = sd_box(lx + 0.005, ly + 0.085, 0.265, 0.022, r=0.018)
    rule_2_d = sd_box(lx + 0.025, ly - 0.065, 0.245, 0.022, r=0.018)
    rule_3_d = sd_box(lx + 0.095, ly - 0.215, 0.175, 0.022, r=0.018)

    # Small recessed crimson-bronze? No — strict obsidian-gold scalloped seal left-bottom on scroll
    seal_x, seal_y = -0.22, 0.275
    s_ang = np.arctan2(ly - seal_y, lx - seal_x)
    s_rad = 0.096 + 0.010 * np.cos(s_ang * 8.0)
    seal_d = np.hypot(lx - seal_x, ly - seal_y) - s_rad
    seal_inner_d = sd_circle(lx, ly, seal_x, seal_y, 0.062)
    rib_l_d = sd_polygon(lx - seal_x, ly - seal_y, [(-0.044, 0.055), (-0.006, 0.055), (-0.022, 0.175), (-0.052, 0.150), (-0.066, 0.170)])
    rib_r_d = sd_polygon(lx - seal_x, ly - seal_y, [(0.006, 0.055), (0.044, 0.055), (0.066, 0.170), (0.052, 0.150), (0.022, 0.175)])

    # Small upward gold coin badge overlapping lower-right corner
    cx, cy = 0.39, 0.35
    coin_r = 0.32
    coin_d = sd_circle(xx, yy, cx, cy, coin_r)
    coin_rim_outer_d = sd_circle(xx, yy, cx, cy, coin_r - 0.010)
    coin_recess_d = sd_circle(xx, yy, cx, cy, coin_r - 0.060)
    # Bold crisp upward arrow inside the coin badge
    ax_u, ay_u = xx - cx, yy - cy
    arrow_head_d = sd_polygon(ax_u, ay_u, [(0.0, -0.182), (0.160, -0.008), (-0.160, -0.008)])
    arrow_stem_d = sd_box(ax_u, ay_u - 0.068, 0.060, 0.104, r=0.018)
    arrow_d = np.minimum(arrow_head_d, arrow_stem_d)

    all_d = np.minimum(sheet_d, coin_d)
    for d in [roll_top_d, roll_bot_d, *endcaps, *finials]:
        all_d = np.minimum(all_d, d)

    canvas = add_halo_from_sdf(canvas, all_d, radius=0.17, strength=0.22)

    # 1. Scroll ivory sheet
    canvas = paint_part(
        canvas, sheet_d,
        lambda n, s: shade_ivory(n, s, rim_width=0.028),
        bevel_w=0.045, normal_scale=0.85, dome=0.35,
    )
    # Drop shadows cast softly from top/bottom rolls onto parchment
    top_roll_shd = np.exp(-((np.maximum(ly + 0.515, 0.0)) / 0.075) ** 2) * aa_mask(sheet_d) * (ly > -0.52)
    bot_roll_shd = np.exp(-((np.maximum(0.515 - ly, 0.0)) / 0.075) ** 2) * aa_mask(sheet_d) * (ly < 0.52)
    canvas = alpha_over(
        canvas,
        np.broadcast_to(IVORY_DARK[None, None, :], (*xx.shape, 3)),
        np.clip((top_roll_shd + bot_roll_shd) * 0.42, 0.0, 0.45),
    )

    # Fine gold side rails & recessed inner frame
    for bd in (border_l_d, border_r_d):
        canvas = paint_part(
            canvas, bd,
            lambda n, s: shade_gold(n, s, rim_width=0.014, bright_boost=0.02),
            bevel_w=0.022, normal_scale=1.15, dome=0.65,
        )
    canvas = paint_part(
        canvas, inner_frame_d,
        lambda n, s: shade_gold(n, s, rim_width=0.008, bright_boost=0.02),
        bevel_w=0.010, normal_scale=0.9, dome=0.60,
    )

    # Header bar & horizontal rule lines
    canvas = paint_part(
        canvas, header_bar_d,
        lambda n, s: shade_gold(n, s, rim_width=0.012, bright_boost=0.08),
        bevel_w=0.018, normal_scale=1.1, dome=0.65,
    )
    for rd in (rule_1_d, rule_2_d, rule_3_d):
        canvas = paint_part(
            canvas, rd,
            lambda n, s: shade_obsidian(n, s, rim_width=0.010),
            bevel_w=0.015, normal_scale=0.9, dome=0.55,
        )

    # Wax seal + tucked ribbons on bottom-left of parchment
    for rib_d in (rib_l_d, rib_r_d):
        canvas = paint_part(
            canvas, rib_d,
            lambda n, s: shade_gold(n, s, rim_width=0.010, bright_boost=-0.04),
            bevel_w=0.016, normal_scale=1.0, dome=0.55,
        )
    canvas = add_shadow_from_sdf(canvas, seal_d, blur_sigma=3.5, opacity=0.32)
    canvas = paint_part(
        canvas, seal_d,
        lambda n, s: shade_gold(n, s, rim_width=0.014, bright_boost=0.04),
        bevel_w=0.032, normal_scale=1.2, dome=0.55,
    )
    canvas = paint_part(
        canvas, seal_inner_d,
        lambda n, s: shade_obsidian(n, s, rim_width=0.010),
        bevel_w=0.020, normal_scale=0.9, dome=0.50,
    )
    # Tiny bright 4-point star emboss inside wax seal
    sd_dx, sd_dy = np.abs(lx - seal_x), np.abs(ly - seal_y)
    pip_d = (np.sqrt(sd_dx + 1e-4) + np.sqrt(sd_dy + 1e-4)) - math.sqrt(0.042)
    canvas = paint_part(
        canvas, pip_d,
        lambda n, s: shade_gold(n, s, rim_width=0.008, bright_boost=0.14),
        bevel_w=0.014, normal_scale=1.1, dome=0.45,
    )

    # Rolled top & bottom ivory scroll cylinders
    cyl_top = np.sqrt(np.maximum(1.0 - ((ly + 0.585) / 0.072) ** 2, 0.0)) * 0.55
    cyl_bot = np.sqrt(np.maximum(1.0 - ((ly - 0.585) / 0.072) ** 2, 0.0)) * 0.55
    canvas = paint_part(
        canvas, roll_top_d,
        lambda n, s: shade_ivory(n, s, rim_width=0.020),
        bevel_w=0.035, normal_scale=1.05, dome=0.55, extra_height=cyl_top,
    )
    canvas = paint_part(
        canvas, roll_bot_d,
        lambda n, s: shade_ivory(n, s, rim_width=0.020),
        bevel_w=0.035, normal_scale=1.05, dome=0.55, extra_height=cyl_bot,
    )
    for f_d in finials:
        canvas = paint_part(
            canvas, f_d,
            lambda n, s: shade_gold(n, s, rim_width=0.012, bright_boost=0.04),
            bevel_w=0.032, normal_scale=1.15, dome=0.80,
        )
    for ec_d in endcaps:
        canvas = paint_part(
            canvas, ec_d,
            lambda n, s: shade_gold(n, s, rim_width=0.016, bright_boost=0.04),
            bevel_w=0.030, normal_scale=1.2, dome=0.60,
        )

    # Upward gold coin badge (lower-right corner) with crisp drop shadow for clean separation
    canvas = add_shadow_from_sdf(canvas, coin_d, blur_sigma=8.0, opacity=0.58)
    canvas = paint_part(
        canvas, coin_d,
        lambda n, s: shade_gold(n, s, rim_width=0.022, bright_boost=0.04),
        bevel_w=0.048, normal_scale=1.25, dome=0.60,
    )
    # Recessed dark-obsidian coin face gives crisp silhouette contrast for upward gold arrow!
    canvas = paint_part(
        canvas, coin_recess_d,
        lambda n, s: shade_obsidian(n, s, rim_width=0.022),
        bevel_w=0.028, normal_scale=0.95, dome=0.30,
    )
    # Crisp thin gold inner ring around recessed coin face
    ring_d = np.maximum(sd_circle(xx, yy, cx, cy, coin_r - 0.056), -sd_circle(xx, yy, cx, cy, coin_r - 0.072))
    canvas = paint_part(
        canvas, ring_d,
        lambda n, s: shade_gold(n, s, rim_width=0.008, bright_boost=0.10),
        bevel_w=0.010, normal_scale=1.0, dome=0.60,
    )
    canvas = add_shadow_from_sdf(canvas, arrow_d, blur_sigma=3.0, opacity=0.45)
    canvas = paint_part(
        canvas, arrow_d,
        lambda n, s: shade_gold(n, s, rim_width=0.014, bright_boost=0.14),
        bevel_w=0.024, normal_scale=1.25, dome=0.50,
    )

    # Delicate glint on upper-right gold coin rim
    canvas = add_glint(canvas, cx - 0.16, cy - 0.20, radius=0.12, intensity=0.88)
    return finalize_icon(canvas)


# ---------------------------------------------------------------------------
# Stars shared geometry (exact identical outer contour for seamless idle/active toggle)
# ---------------------------------------------------------------------------

STAR_CX = 0.0
STAR_CY = 0.055  # optical centering for 5-point star
STAR_OUTER_R = 0.785
STAR_INNER_R = 0.340


def faceted_star_relief(
    xx: np.ndarray,
    yy: np.ndarray,
    cx: float,
    cy: float,
    outer_r: float,
    inner_r: float,
) -> tuple[np.ndarray, np.ndarray, np.ndarray]:
    """Exact 10-triangle pyramidal 3D height & per-facet surface normals for a 5-point star.

    Returns (height [0..1], normals [H,W,3], star_sdf).
    """
    verts = star_5pt_vertices(cx, cy, outer_r, inner_r, rot_deg=-90.0)
    sdf = sd_polygon(xx, yy, verts)

    dx, dy = xx - cx, yy - cy
    ang = np.arctan2(dy, dx)  # [-pi, pi]
    # Rotate angle so tip 0 (-pi/2) sits at 0
    rel = (ang + math.pi * 0.5) % (2.0 * math.pi)
    sector_w = math.pi / 5.0  # 36 deg per triangular facet (10 facets total)
    sector = np.floor(rel / sector_w).astype(np.int32) % 10

    height = np.zeros_like(xx, dtype=np.float32)
    normals = np.zeros((*xx.shape, 3), dtype=np.float32)
    normals[..., 2] = 1.0

    # Each triangle has vertices: center (0,0,apex_z), v0 (base z=0), v1 (base z=0)
    apex_z = 0.54
    for s in range(10):
        mask = sector == s
        ax, ay = verts[s][0] - cx, verts[s][1] - cy
        bx, by = verts[(s + 1) % 10][0] - cx, verts[(s + 1) % 10][1] - cy
        # Cross product (v1 - apex) x (v2 - apex) oriented so z > 0
        ux, uy, uz = ax, ay, -apex_z
        vx, vy, vz = bx, by, -apex_z
        nx = uy * vz - uz * vy
        ny = uz * vx - ux * vz
        nz = ux * vy - uy * vx
        if nz < 0:
            nx, ny, nz = -nx, -ny, -nz
        inv = 1.0 / (math.sqrt(nx * nx + ny * ny + nz * nz) + 1e-12)
        nx, ny, nz = nx * inv, ny * inv, nz * inv

        # Plane z = apex_z - (nx*x + ny*y) / nz
        z_plane = np.clip(apex_z - (nx * dx + ny * dy) / max(nz, 1e-5), 0.0, apex_z)
        height = np.where(mask, z_plane / apex_z, height)
        normals[mask, 0] = nx
        normals[mask, 1] = ny
        normals[mask, 2] = nz

    return height, normals, sdf


def build_star_idle() -> Image.Image:
    """Hollow faceted 5-point wishlist star outline (champagne gold stroke, transparent center)."""
    xx, yy = make_grid()
    canvas = new_canvas()

    outer_verts = star_5pt_vertices(STAR_CX, STAR_CY, STAR_OUTER_R, STAR_INNER_R, rot_deg=-90.0)
    # Exact geometric ring using concentric star inner cutout for razor-sharp star-parallel inner wall
    inner_scale = 0.625
    inner_verts = star_5pt_vertices(
        STAR_CX, STAR_CY,
        STAR_OUTER_R * inner_scale,
        STAR_INNER_R * inner_scale,
        rot_deg=-90.0,
    )
    outer_d = sd_polygon(xx, yy, outer_verts)
    inner_d = sd_polygon(xx, yy, inner_verts)
    ring_d = np.maximum(outer_d, -inner_d)

    # Very subtle stroke-hugging aura strictly zero in center hole and borders
    center_d = np.hypot(xx - STAR_CX, yy - STAR_CY)
    halo_falloff = np.clip(1.0 - np.maximum(ring_d, 0.0) / 0.14, 0.0, 1.0) ** 2.6
    # Suppress glow inside the center hole so idle center stays crisply transparent
    halo_outer_only = halo_falloff * smoothstep(-0.02, 0.04, inner_d)
    edge_dist = np.maximum(np.abs(xx), np.abs(yy))
    halo_outer_only *= 1.0 - smoothstep(0.84, 0.96, edge_dist)
    canvas = alpha_over(
        canvas,
        np.broadcast_to(GOLD_HI[None, None, :], (*xx.shape, 3)),
        halo_outer_only * 0.22,
    )

    # Faceted V-ridge bevel along the star frame: mid-crest polygon splits outer & inner slope facets!
    mid_scale = 0.5 * (1.0 + inner_scale)
    mid_verts = star_5pt_vertices(
        STAR_CX, STAR_CY,
        STAR_OUTER_R * mid_scale,
        STAR_INNER_R * mid_scale,
        rot_deg=-90.0,
    )
    mid_d = sd_polygon(xx, yy, mid_verts)

    # Outer half (outside mid_d -> sloping outward down) vs inner half (inside mid_d -> sloping inward down)
    h_out = np.clip(outer_d / np.minimum(outer_d - mid_d, -1e-4), 0.0, 1.0)
    h_in = np.clip(-inner_d / np.minimum(outer_d - inner_d, -1e-4), 0.0, 1.0)
    # Distance to outer/inner edge determines symmetric pitched roof height
    d_edge_out = np.maximum(-outer_d, 0.0)
    d_edge_in = np.maximum(inner_d, 0.0)
    roof = np.minimum(d_edge_out, d_edge_in)
    # Normalize smoothly per arm width using max-normalized pitched roof
    ridge_h = np.clip(roof / 0.068, 0.0, 1.0)

    # Compute crisp per-sector flat bevel normals (20 outer/inner angled edge facets!)
    n_roof = normals_from_height(ridge_h, scale=2.15, smooth_sigma=0.85)
    # Subtle facet contrast modulation between adjacent 10 star sectors (true jewel-cut look!)
    dx, dy = xx - STAR_CX, yy - STAR_CY
    rel = (np.arctan2(dy, dx) + math.pi * 0.5) % (2.0 * math.pi)
    sector = np.floor(rel / (math.pi / 5.0)).astype(np.int32) % 10
    sector_bias = np.where((sector % 2) == 0, 0.08, -0.07).astype(np.float32)

    # Outer & inner contour edge darkening keeps hollow frame crisp on dark obsidian
    contour_d = np.maximum(outer_d, -inner_d)
    rgb = shade_gold(n_roof, contour_d, rim_width=0.018, bright_boost=0.02, spec_power=28.0, spec_strength=0.72)
    rgb = np.clip(rgb * (1.0 + sector_bias[..., None] * 0.55), 0.0, 255.0)

    # Crisp thin gleaming ridge highlight right along mid_d crest
    crest_line = np.exp(-(mid_d / 0.011) ** 2) * aa_mask(ring_d)
    rgb = np.clip(rgb + GOLD_SPEC * (crest_line * 0.34)[..., None], 0.0, 255.0)

    alpha = aa_mask(ring_d, width=0.0040)
    canvas = alpha_over(canvas, rgb, alpha)

    # Strictly enforce transparent center cavity (guarantee alpha == 0 cleanly inside inner star!)
    center_clear = aa_mask(inner_d + 0.006, width=0.003)
    # Never clear the frame itself, only deep interior where inner_d < -0.015
    deep_hole = inner_d < -0.015
    canvas[deep_hole, 3] = 0.0
    _ = (h_out, h_in, center_d, center_clear)

    return finalize_icon(canvas)


def build_star_active() -> Image.Image:
    """Luminous solid beveled 5-point gold wishlist star with warm inner core."""
    xx, yy = make_grid()
    canvas = new_canvas()

    h_pyr, n_flat, sdf = faceted_star_relief(xx, yy, STAR_CX, STAR_CY, STAR_OUTER_R, STAR_INNER_R)

    # Warm luminous champagne halo around solid active star (border-safe!)
    canvas = add_halo_from_sdf(canvas, sdf, radius=0.22, strength=0.34, color=GOLD_HI)

    # Slight soft micro-bevel blended with crisp analytical flat facet normals
    # gives hard jewel-cut ridges with delicate metallic edge roll-off!
    h_edge = bevel_height(sdf, 0.032, dome=0.55)
    n_edge = normals_from_height(h_edge, scale=1.25, smooth_sigma=0.8)
    edge_blend = smoothstep(-0.045, -0.003, sdf)[..., None]
    n_comb = n_flat * (1.0 - edge_blend * 0.65) + n_edge * (edge_blend * 0.65)
    n_norm = np.linalg.norm(n_comb, axis=-1, keepdims=True) + 1e-8
    n_comb /= n_norm

    # Rich faceted metallic gold shading
    rgb = shade_gold(n_comb, sdf, rim_width=0.022, bright_boost=0.09, spec_power=26.0, spec_strength=0.92)

    # Warm luminous inner core radiating from the apex + bright ridges along 5 primary arms
    dx, dy = xx - STAR_CX, yy - STAR_CY
    dist = np.hypot(dx, dy)
    core = np.clip(1.0 - dist / 0.28, 0.0, 1.0) ** 2.1
    core_soft = np.clip(1.0 - dist / 0.52, 0.0, 1.0) ** 2.6

    # Sharp specular ridge spines pointing to each of the 5 outer vertices
    verts = star_5pt_vertices(STAR_CX, STAR_CY, STAR_OUTER_R, STAR_INNER_R, rot_deg=-90.0)
    ridge_mask = np.zeros_like(xx)
    for i in range(0, 10, 2):
        vx, vy = verts[i]
        d_seg = sd_segment(xx, yy, STAR_CX, STAR_CY, vx, vy)
        ridge_mask = np.maximum(ridge_mask, np.exp(-(d_seg / 0.014) ** 2))

    # Slight warm amber-gold inner glow toward the heart, ivory-white at apex center
    rgb = rgb * (1.0 - core_soft[..., None] * 0.18) + GOLD_SPEC * (core_soft[..., None] * 0.18)
    rgb = rgb + GOLD_SPEC * (core * 0.34 + ridge_mask * 0.26)[..., None]
    rgb = np.clip(rgb, 0.0, 255.0)

    canvas = alpha_over(canvas, rgb, aa_mask(sdf, width=0.0040))

    # Subtle glowing inner pearl heart & top-tip star glint
    core_overlay_a = core ** 2.1 * 0.34 * aa_mask(sdf)
    canvas = alpha_over(
        canvas,
        np.broadcast_to(np.array([255.0, 252.0, 236.0], dtype=np.float32)[None, None, :], (*xx.shape, 3)),
        core_overlay_a,
    )
    canvas = add_glint(canvas, verts[0][0], verts[0][1] + 0.03, radius=0.145, intensity=0.90)
    return finalize_icon(canvas)


# ---------------------------------------------------------------------------
# Icon 5: icon_market_bell
# ---------------------------------------------------------------------------

def bell_half_width(y: np.ndarray) -> np.ndarray:
    """Smooth ornate bell silhouette half-width for y in [-0.47, +0.44]."""
    t = np.clip((y - (-0.47)) / 0.91, 0.0, 1.0)
    # Domed top -> gently tapered upper shoulder -> graceful flare skirt at bottom
    dome = np.sin(np.clip(t / 0.34, 0.0, 1.0) * math.pi * 0.5) ** 0.72 * 0.355
    body = 0.095 * smoothstep(0.24, 0.78, t)
    flare = 0.165 * smoothstep(0.62, 1.0, t) ** 1.35
    return dome + body + flare


def build_bell() -> Image.Image:
    xx, yy = make_grid()
    canvas = new_canvas()

    # Top ring (hanging loop) + collar finial pedestal
    ring_outer_d = sd_circle(xx, yy, 0.0, -0.635, 0.142)
    ring_inner_d = sd_circle(xx, yy, 0.0, -0.635, 0.068)
    ring_d = np.maximum(ring_outer_d, -ring_inner_d)
    finial_collar_d = sd_box(xx, yy + 0.500, 0.108, 0.038, r=0.022)
    finial_bead_d = sd_box(xx, yy + 0.460, 0.148, 0.026, r=0.018)

    # Ornate bell outer body SDF (approx Euclidean from smooth profile + bottom smile curve)
    hw = bell_half_width(yy)
    # Gentle downward arc at front lip for luxury 3/4 depth
    lip_y = 0.425 + 0.068 * np.clip(1.0 - (xx / 0.615) ** 2, 0.0, 1.0)
    body_side = np.abs(xx) - hw
    body_top = -0.470 - yy
    body_bot = yy - lip_y
    body_raw = np.maximum(np.maximum(body_side, body_top), body_bot)
    # Smooth Euclidean refinement via signed distance transform on super-resolution binary mask
    bell_mask = (body_raw <= 0.0)
    dist_out = ndimage.distance_transform_edt(~bell_mask).astype(np.float32) * (2.0 / CANVAS)
    dist_in = ndimage.distance_transform_edt(bell_mask).astype(np.float32) * (2.0 / CANVAS)
    bell_d = dist_out - dist_in - (1.0 / CANVAS)
    # Slight smooth rounding to remove micro staircase on profile inflection & cast lip tip
    bell_d = ndimage.gaussian_filter(bell_d, sigma=1.8)

    # Recessed dark interior cavity visible inside flared bell lip
    mouth_cy = 0.435
    mouth_d = sd_ellipse_approx(xx, yy - mouth_cy, 0.545, 0.105)
    mouth_lip_rim_d = np.maximum(
        sd_ellipse_approx(xx, yy - (mouth_cy - 0.010), 0.618, 0.140),
        -mouth_d,
    )

    # Ornate raised waist band (double filigree fillet) & front diamond relief pip
    band_y = 0.255 + 0.032 * np.clip(1.0 - (xx / 0.49) ** 2, 0.0, 1.0)
    band_d = np.maximum(np.abs(yy - band_y) - 0.036, np.abs(xx) - (bell_half_width(band_y) + 0.012))
    band_d = ndimage.gaussian_filter(band_d, sigma=0.7)
    crown_band_y = -0.250 + 0.022 * np.clip(1.0 - (xx / 0.36) ** 2, 0.0, 1.0)
    crown_band_d = np.maximum(np.abs(yy - crown_band_y) - 0.024, np.abs(xx) - (bell_half_width(crown_band_y) + 0.008))
    crown_band_d = ndimage.gaussian_filter(crown_band_d, sigma=0.7)

    dx_p, dy_p = rotate(xx, yy, 0.0, -0.005, 45.0)
    pip_outer_d = sd_box(dx_p, dy_p, 0.072, 0.072, r=0.015)
    pip_inner_d = sd_box(dx_p, dy_p, 0.042, 0.042, r=0.008)

    # Rounded clapper sphere hanging out of dark interior mouth
    clapper_d = sd_circle(xx, yy, 0.0, 0.585, 0.135)

    # Halo across complete bell silhouette
    all_d = np.minimum(bell_d, np.minimum(ring_d, np.minimum(clapper_d, mouth_d)))
    all_d = np.minimum(all_d, np.minimum(finial_collar_d, finial_bead_d))
    canvas = add_halo_from_sdf(canvas, all_d, radius=0.18, strength=0.23)

    # 1. Rounded clapper behind front lip (upper hemisphere peeks cleanly out of mouth)
    canvas = paint_part(
        canvas, clapper_d,
        lambda n, s: shade_gold(n, s, rim_width=0.022, bright_boost=0.02),
        bevel_w=0.115, normal_scale=1.25, dome=0.85,
    )

    # 2. Dark obsidian-bronze recessed bell mouth (visible between clapper and flared lip)
    canvas = paint_part(
        canvas, mouth_d,
        lambda n, s: shade_obsidian(n, s, rim_width=0.016),
        bevel_w=0.040, normal_scale=0.95, dome=0.35,
    )
    # Soft rim cast shadow on upper portion of clapper tucked inside bell mouth
    clapper_shd = smoothstep(0.555, 0.455, yy) * aa_mask(clapper_d) * 0.52
    canvas = alpha_over(
        canvas,
        np.broadcast_to(OBS_LOW[None, None, :], (*xx.shape, 3)),
        clapper_shd,
    )

    # 3. Top ring & finial collar behind dome crown
    canvas = paint_part(
        canvas, ring_d,
        lambda n, s: shade_gold(n, s, rim_width=0.014, bright_boost=0.04),
        bevel_w=0.032, normal_scale=1.35, dome=0.72,
    )
    canvas = paint_part(
        canvas, finial_collar_d,
        lambda n, s: shade_gold(n, s, rim_width=0.015, bright_boost=0.04),
        bevel_w=0.028, normal_scale=1.15, dome=0.65,
    )
    canvas = paint_part(
        canvas, finial_bead_d,
        lambda n, s: shade_gold(n, s, rim_width=0.014, bright_boost=0.08),
        bevel_w=0.022, normal_scale=1.10, dome=0.72,
    )

    # 4. Main sculpted bell dome with smooth 3D cylindrical lathe height
    cyl_r = np.maximum(hw, 0.05)
    cyl_bell = np.sqrt(np.maximum(1.0 - (xx / cyl_r) ** 2, 0.0)) * (0.85 + 0.35 * hw)
    # Subtract slight vertical dip near bottom edge so flared skirt catches an upward lip glint
    bell_height = bevel_height(bell_d, 0.065, dome=0.42) * 0.55 + cyl_bell * 1.15
    n_bell = normals_from_height(bell_height, scale=1.08, smooth_sigma=1.2)
    bell_rgb = shade_gold(n_bell, bell_d, rim_width=0.024, bright_boost=0.03, spec_power=26.0, spec_strength=0.88)

    # Subtle satin-ivory luminous sheen vertically along left-center highlight stripe (matches existing icons!)
    sheen = np.exp(-((xx + 0.16 * (hw / 0.42)) / (0.115 * (hw / 0.36 + 0.3))) ** 2) * smoothstep(0.42, -0.35, yy)
    bell_rgb = np.clip(bell_rgb + GOLD_SPEC * (sheen * 0.24)[..., None], 0.0, 255.0)

    # Subtle antique-bronze crease right under flared skirt lip
    lip_line = smoothstep(0.065, 0.008, np.abs(yy - (lip_y - 0.028))) * aa_mask(bell_d)
    bell_rgb = np.clip(bell_rgb + GOLD_SPEC * (lip_line * 0.20)[..., None], 0.0, 255.0)

    # Clip bell body strictly above inner mouth ellipse so dark hollow mouth stays open below!
    # We paint the mouth rim lip first, leaving mouth_d cleanly recessed below it.
    bell_alpha = aa_mask(bell_d, width=0.0040) * (1.0 - aa_mask(mouth_d + 0.008) * (yy > 0.395))
    canvas = alpha_over(canvas, bell_rgb, bell_alpha)

    # Front bright gold flared lip arch hugging the mouth opening
    lip_arch_d = np.maximum(
        sd_ellipse_approx(xx, yy - (mouth_cy - 0.008), 0.618, 0.125),
        -mouth_d,
    )
    lip_arch_mask = aa_mask(lip_arch_d) * (yy < 0.465) * aa_mask(bell_d)
    _ = mouth_lip_rim_d

    # 5. Subtle raised waist & crown bands with cylindrical curve matching bell dome
    for bd in (crown_band_d, band_d):
        canvas = paint_part(
            canvas, bd,
            lambda n, s: shade_gold(n, s, rim_width=0.012, bright_boost=0.09),
            bevel_w=0.020, normal_scale=1.20, dome=0.62, extra_height=cyl_bell * 0.72,
        )
    # Fine recessed hairline grooves framing waist band for true goldsmith engraving look
    groove_u = np.exp(-((yy - (band_y - 0.036)) / 0.008) ** 2) * aa_mask(bell_d)
    groove_d = np.exp(-((yy - (band_y + 0.036)) / 0.008) ** 2) * aa_mask(bell_d)
    canvas = alpha_over(
        canvas,
        np.broadcast_to(GOLD_DARK[None, None, :], (*xx.shape, 3)),
        np.clip((groove_u + groove_d) * 0.40, 0.0, 0.45),
    )

    # Small sculpted diamond emblem on front face
    canvas = add_shadow_from_sdf(canvas, pip_outer_d, blur_sigma=2.5, opacity=0.35)
    canvas = paint_part(
        canvas, pip_outer_d,
        lambda n, s: shade_gold(n, s, rim_width=0.012, bright_boost=0.08),
        bevel_w=0.026, normal_scale=1.25, dome=0.35,
    )
    canvas = paint_part(
        canvas, pip_inner_d,
        lambda n, s: shade_ivory(n, s, rim_width=0.010),
        bevel_w=0.018, normal_scale=1.1, dome=0.45,
    )

    # Crisp 4-point sparkle on upper-left bell crown highlight
    canvas = add_glint(canvas, -0.22, -0.27, radius=0.14, intensity=0.90)
    return finalize_icon(canvas)


# ---------------------------------------------------------------------------
# QA Strip Renderer & Runner
# ---------------------------------------------------------------------------

ICONS: list[tuple[str, Callable[[], Image.Image]]] = [
    ("icon_market_gavel", build_gavel),
    ("icon_market_order", build_order),
    ("icon_market_star_idle", build_star_idle),
    ("icon_market_star_active", build_star_active),
    ("icon_market_bell", build_bell),
]


def render_qa_strip(icons: list[tuple[str, Image.Image]], out_path: pathlib.Path) -> None:
    """Render a crisp 5-tile dark-obsidian QA strip (128px native + 48px button + 24px micro)."""
    tile_w, tile_h = 200, 270
    pad = 16
    w = pad + len(icons) * (tile_w + pad)
    h = tile_h + pad * 2
    bg = np.zeros((h, w, 3), dtype=np.uint8)
    # Deep luxury obsidian gradient background (#0B0E14 -> #141923)
    for y in range(h):
        t = y / max(h - 1, 1)
        bg[y, :, 0] = int(11 + 10 * t)
        bg[y, :, 1] = int(14 + 12 * t)
        bg[y, :, 2] = int(20 + 16 * t)
    sheet = Image.fromarray(bg, mode="RGB").convert("RGBA")

    from PIL import ImageDraw
    draw = ImageDraw.Draw(sheet, "RGBA")
    for idx, (name, img) in enumerate(icons):
        x0 = pad + idx * (tile_w + pad)
        y0 = pad
        # Tile obsidian card with subtle champagne hairline border
        draw.rounded_rectangle(
            [x0, y0, x0 + tile_w, y0 + tile_h],
            radius=12,
            fill=(19, 23, 32, 255),
            outline=(216, 180, 108, 72),
            width=1,
        )
        # Checkerboard subtle preview well? Keep pure obsidian so halo & matte checks are unmistakable.
        # 128x128 native
        sheet.alpha_composite(img, (x0 + (tile_w - 128) // 2, y0 + 20))
        # Subtle divider
        draw.line([(x0 + 20, y0 + 164), (x0 + tile_w - 20, y0 + 164)], fill=(216, 180, 108, 45), width=1)
        # 48x48 button size preview
        s48 = img.resize((48, 48), Image.Resampling.LANCZOS)
        sheet.alpha_composite(s48, (x0 + 44, y0 + 180))
        # 24x24 micro tab size preview
        s24 = img.resize((24, 24), Image.Resampling.LANCZOS)
        sheet.alpha_composite(s24, (x0 + 124, y0 + 192))
        # Light-chip swatch (right bottom corner 22x22) check? Better keep crisp label underneath!
        short_label = name.replace("icon_market_", "")
        draw.text((x0 + 18, y0 + 242), f"{short_label}  (128/48/24)", fill=(240, 207, 134, 225))

    out_path.parent.mkdir(parents=True, exist_ok=True)
    sheet.convert("RGB").save(out_path, "PNG", optimize=True)


def main() -> None:
    parser = argparse.ArgumentParser(description="Generate Market extension RGBA icons + Unity .meta files.")
    parser.add_argument("--qa-strip", type=pathlib.Path, default=None, help="Optional dark-obsidian QA strip PNG path.")
    args = parser.parse_args()

    OUT_DIR.mkdir(parents=True, exist_ok=True)
    assets_root = REPO_ROOT / "Game" / "Assets"
    target_metas = {(OUT_DIR / f"{name}.png.meta").resolve() for name, _ in ICONS}
    used_guids = collect_existing_guids(assets_root, exclude=target_metas)

    rendered: list[tuple[str, Image.Image]] = []
    for name, builder in ICONS:
        img = builder()
        png_path = OUT_DIR / f"{name}.png"
        meta_path = OUT_DIR / f"{name}.png.meta"
        img.save(png_path, "PNG", optimize=True)
        guid = allocate_guid(meta_path, used_guids)
        meta_path.write_bytes(SPRITE_META_TEMPLATE.format(guid=guid).encode("utf-8"))

        arr = np.array(img)
        border_max = int(max(arr[0, :, 3].max(), arr[-1, :, 3].max(), arr[:, 0, 3].max(), arr[:, -1, 3].max()))
        nz = np.argwhere(arr[..., 3] > 8)
        bbox = (int(nz[:, 1].min()), int(nz[:, 0].min()), int(nz[:, 1].max()), int(nz[:, 0].max())) if len(nz) else None
        center_a = int(arr[64, 64, 3])
        size_b = png_path.stat().st_size
        print(
            f"{name}.png size={img.size} mode={img.mode} bytes={size_b} "
            f"border_max={border_max} center_a={center_a} bbox={bbox} guid={guid}"
        )
        rendered.append((name, img))

    if args.qa_strip is not None:
        render_qa_strip(rendered, args.qa_strip)
        print(f"QA_STRIP={args.qa_strip}")


if __name__ == "__main__":
    main()
