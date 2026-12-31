#!/usr/bin/env python3
"""
Generate 12 procedural 256x256 RGBA AAA VFX textures + Unity 6.7 .meta files
under Game/Assets/Resources/Textures/Mounts/Vfx/ and a dark-background 4x3 QA
contact sheet at /tmp/pe_mounts_qa/vfx_textures_12_qa.png.

Does NOT create Game/Assets/Resources/Textures/Mounts.meta so it never races
Stage 2 export; only creates Textures/Mounts/Vfx.meta and the 12 texture metas.
Uses the shared GUID lock (/tmp/pe_mounts_guid_lock) to guarantee globally
unique 32-hex lowercase GUIDs across all Game/Assets/**/*.meta.
"""

from __future__ import annotations

import fcntl
import hashlib
import math
import os
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw, ImageFont

REPO_ROOT = Path(__file__).resolve().parents[2]
ASSETS_ROOT = REPO_ROOT / "Game" / "Assets"
OUT_DIR = ASSETS_ROOT / "Resources" / "Textures" / "Mounts" / "Vfx"
QA_DIR = Path("/tmp/pe_mounts_qa")
QA_SHEET = QA_DIR / "vfx_textures_12_qa.png"
LOCK_FILE = Path("/tmp/pe_mounts_guid_lock")

FINAL_SIZE = 256
SS = 2  # 2x supersampling -> crisp antialiased 512x512 downsampled to 256x256
WORK_SIZE = FINAL_SIZE * SS

_GUID_CACHE: set[str] | None = None


# ---------------------------------------------------------------------------
# GUID & Unity 6.7 .meta helpers (matches process_drive_mounts_aaa.py)
# ---------------------------------------------------------------------------

def _collect_guids() -> set[str]:
    guids: set[str] = set()
    for root, _, files in os.walk(ASSETS_ROOT):
        for fname in files:
            if not fname.endswith(".meta"):
                continue
            fpath = os.path.join(root, fname)
            try:
                with open(fpath, "r", encoding="utf-8", errors="ignore") as fh:
                    for _ in range(4):
                        ln = fh.readline()
                        if ln.startswith("guid:"):
                            g = ln.split(":", 1)[1].strip().lower()
                            if len(g) == 32:
                                guids.add(g)
                            break
            except OSError:
                pass
    return guids


def alloc_guid(target: Path) -> str:
    mp = Path(str(target) + ".meta")
    if mp.exists():
        for ln in mp.read_text(encoding="utf-8", errors="ignore").splitlines()[:4]:
            if ln.startswith("guid:"):
                g = ln.split(":", 1)[1].strip().lower()
                if len(g) == 32 and all(c in "0123456789abcdef" for c in g):
                    return g
    global _GUID_CACHE
    with open(LOCK_FILE, "a+") as lf:
        fcntl.flock(lf.fileno(), fcntl.LOCK_EX)
        try:
            if _GUID_CACHE is None:
                _GUID_CACHE = _collect_guids()
            rel = str(target.relative_to(REPO_ROOT)).replace("\\", "/")
            idx = 0
            while True:
                candidate = hashlib.md5(f"pe_mount_vfx:{rel}:{idx}".encode()).hexdigest().lower()
                if candidate not in _GUID_CACHE:
                    _GUID_CACHE.add(candidate)
                    return candidate
                idx += 1
        finally:
            fcntl.flock(lf.fileno(), fcntl.LOCK_UN)


def write_folder_meta_only(folder: Path) -> str:
    folder.mkdir(parents=True, exist_ok=True)
    mp = Path(str(folder) + ".meta")
    if mp.exists():
        for ln in mp.read_text(encoding="utf-8", errors="ignore").splitlines()[:4]:
            if ln.startswith("guid:"):
                return ln.split(":", 1)[1].strip().lower()
    g = alloc_guid(folder)
    mp.write_text(
        f"fileFormatVersion: 2\n"
        f"guid: {g}\n"
        f"folderAsset: yes\n"
        f"DefaultImporter:\n"
        f"  externalObjects: {{}}\n"
        f"  userData: \n"
        f"  assetBundleName: \n"
        f"  assetBundleVariant: \n",
        encoding="utf-8",
    )
    return g


def write_vfx_tex_meta(png_path: Path, wrap_u: int = 1, wrap_v: int = 1, max_size: int = 512) -> str:
    g = alloc_guid(png_path)
    sprite_id = hashlib.md5((g + "s").encode()).hexdigest().lower()
    Path(str(png_path) + ".meta").write_text(
        f"""fileFormatVersion: 2
guid: {g}
TextureImporter:
  internalIDToNameTable: []
  externalObjects: {{}}
  serializedVersion: 13
  mipmaps:
    mipMapMode: 0
    enableMipMap: 1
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
  isReadable: 0
  streamingMipmaps: 0
  streamingMipmapsPriority: 0
  vTOnly: 0
  ignoreMipmapLimit: 0
  grayScaleToAlpha: 0
  generateCubemap: 6
  cubemapConvolution: 0
  seamlessCubemap: 0
  textureFormat: 1
  maxTextureSize: {max_size}
  textureSettings:
    serializedVersion: 2
    filterMode: 1
    aniso: 2
    mipBias: 0
    wrapU: {wrap_u}
    wrapV: {wrap_v}
    wrapW: 1
  nPOTScale: 1
  lightmap: 0
  compressionQuality: 100
  spriteMode: 0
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
  textureType: 0
  textureShape: 1
  singleChannelComponent: 0
  flipbookRows: 1
  flipbookColumns: 1
  maxTextureSizeSet: 0
  compressionQualitySet: 0
  textureFormatSet: 0
  ignorePngGamma: 0
  applyGammaDecoding: 0
  swizzle: 50462976
  cookieLightType: 0
  platformSettings:
  - serializedVersion: 4
    buildTarget: DefaultTexturePlatform
    maxTextureSize: {max_size}
    resizeAlgorithm: 0
    textureFormat: -1
    textureCompression: 1
    compressionQuality: 100
    crunchedCompression: 0
    allowsAlphaSplitting: 0
    overridden: 0
    ignorePlatformSupport: 0
    androidETC2FallbackOverride: 0
    forceMaximumCompressionQuality_BC6H_BC7: 0
  - serializedVersion: 4
    buildTarget: Standalone
    maxTextureSize: {max_size}
    resizeAlgorithm: 0
    textureFormat: -1
    textureCompression: 2
    compressionQuality: 100
    crunchedCompression: 0
    allowsAlphaSplitting: 0
    overridden: 0
    ignorePlatformSupport: 0
    androidETC2FallbackOverride: 0
    forceMaximumCompressionQuality_BC6H_BC7: 0
  - serializedVersion: 4
    buildTarget: WebGL
    maxTextureSize: {max_size}
    resizeAlgorithm: 0
    textureFormat: -1
    textureCompression: 1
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
    physicsShape: []
    bones: []
    spriteID: {sprite_id}
    internalID: 0
    vertices: []
    indices: []
    edges: []
    weights: []
    secondaryTextures: []
    spriteCustomMetadata:
      entries: []
    nameFileIdTable: {{}}
  mipmapLimitGroupName: 
  pSDRemoveMatte: 0
  userData: 
  assetBundleName: 
  assetBundleVariant: 
""",
        encoding="utf-8",
    )
    return g


# ---------------------------------------------------------------------------
# Math / Noise / SDF primitives
# ---------------------------------------------------------------------------

def make_grid(n: int = WORK_SIZE):
    lin = np.linspace(-1.0, 1.0, n, dtype=np.float32)
    x, y = np.meshgrid(lin, lin)
    # Flip y so +y is visually UP in image coordinates
    y = -y
    r = np.sqrt(x * x + y * y)
    ang = np.arctan2(y, x)
    return x, y, r, ang


def smoothstep(e0, e1, v):
    t = np.clip((v - e0) / (e1 - e0 + 1e-12), 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def radial_mask(r, r_start: float = 0.72, r_end: float = 0.96):
    return 1.0 - smoothstep(r_start, r_end, r)


def stroke_aa(dist, half_width: float, feather: float = 0.008):
    return 1.0 - smoothstep(half_width, half_width + feather, np.abs(dist))


def fill_aa(signed_dist, feather: float = 0.008):
    return 1.0 - smoothstep(-feather, feather, signed_dist)


def seg_dist(px, py, ax, ay, bx, by):
    vx, vy = bx - ax, by - ay
    wx, wy = px - ax, py - ay
    denom = vx * vx + vy * vy + 1e-12
    h = np.clip((wx * vx + wy * vy) / denom, 0.0, 1.0)
    dx = px - (ax + h * vx)
    dy = py - (ay + h * vy)
    return np.sqrt(dx * dx + dy * dy)


def _hash2(ix, iy, seed: int = 0):
    n = (ix.astype(np.int64) * 374761393 + iy.astype(np.int64) * 668265263 + seed * 1442695041) & 0x7FFFFFFF
    n = ((n ^ (n >> 13)) * 1274126177) & 0x7FFFFFFF
    n = (n ^ (n >> 16)) & 0x7FFFFFFF
    return n.astype(np.float32) / float(0x7FFFFFFF)


def value_noise_2d(px, py, seed: int = 0):
    ix = np.floor(px)
    iy = np.floor(py)
    fx = px - ix
    fy = py - iy
    ux = fx * fx * (3.0 - 2.0 * fx)
    uy = fy * fy * (3.0 - 2.0 * fy)
    a = _hash2(ix, iy, seed)
    b = _hash2(ix + 1, iy, seed)
    c = _hash2(ix, iy + 1, seed)
    d = _hash2(ix + 1, iy + 1, seed)
    return a + (b - a) * ux + (c - a) * uy + (a - b - c + d) * ux * uy


def fbm_2d(px, py, octaves: int = 5, seed: int = 11):
    val = np.zeros_like(px, dtype=np.float32)
    amp = 0.5
    freq = 1.0
    norm = 0.0
    for o in range(octaves):
        val += amp * value_noise_2d(px * freq, py * freq, seed + o * 31)
        norm += amp
        freq *= 2.03
        amp *= 0.5
    return val / (norm + 1e-12)


def periodic_x_noise(u, v, px_period: int, seed: int = 0):
    """Noise strictly periodic in u in [0, 1) with integer period px_period."""
    gx = u * px_period
    ix = np.floor(gx).astype(np.int64)
    iy = np.floor(v).astype(np.int64)
    fx = gx - np.floor(gx)
    fy = v - np.floor(v)
    ux = fx * fx * (3.0 - 2.0 * fx)
    uy = fy * fy * (3.0 - 2.0 * fy)
    ix0 = np.mod(ix, px_period)
    ix1 = np.mod(ix + 1, px_period)
    a = _hash2(ix0, iy, seed)
    b = _hash2(ix1, iy, seed)
    c = _hash2(ix0, iy + 1, seed)
    d = _hash2(ix1, iy + 1, seed)
    return a + (b - a) * ux + (c - a) * uy + (a - b - c + d) * ux * uy


def periodic_angle_fbm(ang, scale: int = 6, octaves: int = 5, seed: int = 7):
    """Noise strictly periodic around angle [-pi, pi]."""
    u = (ang + math.pi) / (2.0 * math.pi)
    val = np.zeros_like(ang, dtype=np.float32)
    amp = 0.5
    norm = 0.0
    freq = scale
    for o in range(octaves):
        val += amp * periodic_x_noise(u, np.full_like(u, 3.7 + o * 1.9), freq, seed + o * 17)
        norm += amp
        freq *= 2
        amp *= 0.52
    return val / (norm + 1e-12)


def mix_rgb(c0, c1, t):
    tt = np.clip(t, 0.0, 1.0)[..., None]
    return c0 * (1.0 - tt) + c1 * tt


def composite_layer(dst_rgb, dst_a, src_rgb, src_a):
    """Standard straight-alpha over compositing (returns straight RGB, A)."""
    sa = np.clip(src_a, 0.0, 1.0)
    da = np.clip(dst_a, 0.0, 1.0)
    out_a = sa + da * (1.0 - sa)
    num = src_rgb * sa[..., None] + dst_rgb * (da * (1.0 - sa))[..., None]
    safe_a = np.where(out_a > 1e-5, out_a, 1.0)[..., None]
    out_rgb = np.where(out_a[..., None] > 1e-5, num / safe_a, src_rgb)
    return np.clip(out_rgb, 0.0, 1.0), np.clip(out_a, 0.0, 1.0)


def screen_glow(dst_rgb, dst_a, glow_rgb, glow_a):
    """Additive luminous energy layer on straight RGBA."""
    ga = np.clip(glow_a, 0.0, 1.0)
    out_a = np.clip(dst_a + ga * (1.0 - dst_a * 0.65), 0.0, 1.0)
    # Accumulate premultiplied energy softly so overlaps blow smoothly toward white
    pm = dst_rgb * dst_a[..., None] + glow_rgb * ga[..., None]
    safe_a = np.where(out_a > 1e-5, out_a, 1.0)[..., None]
    out_rgb = np.where(out_a[..., None] > 1e-5, np.clip(pm / safe_a, 0.0, 1.0), glow_rgb)
    return out_rgb, out_a


def rgb_from(r, g, b):
    return np.array([r, g, b], dtype=np.float32)


def _resize_f32(ch: np.ndarray, size: int, wrap_x: bool = False) -> np.ndarray:
    if wrap_x:
        pad = 16
        ch_p = np.pad(ch, ((0, 0), (pad, pad)), mode="wrap").astype(np.float32)
        h_p, w_p = ch_p.shape
        scale = size / float(ch.shape[1])
        target_w = int(round(w_p * scale))
        im = Image.fromarray(ch_p, mode="F").resize((target_w, size), Image.Resampling.LANCZOS)
        arr = np.asarray(im, dtype=np.float32)
        p_out = int(round(pad * scale))
        return arr[:, p_out:p_out + size]
    im = Image.fromarray(ch.astype(np.float32), mode="F").resize((size, size), Image.Resampling.LANCZOS)
    return np.asarray(im, dtype=np.float32)


def pack_and_save(rgb, alpha, out_path: Path, enforce_border_zero: bool = True, border_px: int = 3, wrap_x: bool = False):
    rgb = np.nan_to_num(np.clip(rgb, 0.0, 1.0), nan=0.0, posinf=1.0, neginf=0.0).astype(np.float32)
    alpha = np.nan_to_num(np.clip(alpha, 0.0, 1.0), nan=0.0, posinf=1.0, neginf=0.0).astype(np.float32)

    # Full float32 premultiplied downsample — ZERO 8-bit low-alpha quantization cliff!
    out_a = np.clip(_resize_f32(alpha, FINAL_SIZE, wrap_x=wrap_x), 0.0, 1.0)
    pm_r = _resize_f32(rgb[..., 0] * alpha, FINAL_SIZE, wrap_x=wrap_x)
    pm_g = _resize_f32(rgb[..., 1] * alpha, FINAL_SIZE, wrap_x=wrap_x)
    pm_b = _resize_f32(rgb[..., 2] * alpha, FINAL_SIZE, wrap_x=wrap_x)
    out_pm = np.stack([pm_r, pm_g, pm_b], axis=-1)

    # Also resize straight RGB for rock-solid color recovery in ultra-faint alpha tails (alpha < 0.02)
    st_r = np.clip(_resize_f32(rgb[..., 0], FINAL_SIZE, wrap_x=wrap_x), 0.0, 1.0)
    st_g = np.clip(_resize_f32(rgb[..., 1], FINAL_SIZE, wrap_x=wrap_x), 0.0, 1.0)
    st_b = np.clip(_resize_f32(rgb[..., 2], FINAL_SIZE, wrap_x=wrap_x), 0.0, 1.0)
    out_st = np.stack([st_r, st_g, st_b], axis=-1)

    safe_a = np.maximum(out_a, 1e-4)[..., None]
    unpm = np.clip(out_pm / safe_a, 0.0, 1.0)
    # Smoothly trust straight RGB in ultra-low alpha tail where division noise could occur
    tail_blend = smoothstep(0.002, 0.035, out_a)[..., None]
    out_rgb = out_st * (1.0 - tail_blend) + unpm * tail_blend

    if enforce_border_zero:
        fade = np.ones((FINAL_SIZE, FINAL_SIZE), dtype=np.float32)
        for i in range(border_px):
            t = 0.0 if i == 0 else i / float(border_px)
            fade[i, :] = np.minimum(fade[i, :], t)
            fade[FINAL_SIZE - 1 - i, :] = np.minimum(fade[FINAL_SIZE - 1 - i, :], t)
            fade[:, i] = np.minimum(fade[:, i], t)
            fade[:, FINAL_SIZE - 1 - i] = np.minimum(fade[:, FINAL_SIZE - 1 - i], t)
        out_a *= fade
    else:
        # Horizontal seamless strip: zero only top & bottom borders
        fade_y = np.ones((FINAL_SIZE, 1), dtype=np.float32)
        for i in range(border_px):
            t = 0.0 if i == 0 else i / float(border_px)
            fade_y[i, 0] = min(fade_y[i, 0], t)
            fade_y[FINAL_SIZE - 1 - i, 0] = min(fade_y[FINAL_SIZE - 1 - i, 0], t)
        out_a *= fade_y

    # Apply subtle tiny floor snap only below 0.5/255 so truly transparent borders stay 0
    final = np.concatenate([np.clip(out_rgb, 0.0, 1.0), np.clip(out_a, 0.0, 1.0)[..., None]], axis=-1)
    u8 = np.clip(np.round(final * 255.0), 0, 255).astype(np.uint8)
    Image.fromarray(u8, mode="RGBA").save(out_path, format="PNG", optimize=True)


# ---------------------------------------------------------------------------
# 12 Procedural VFX Texture Generators
# ---------------------------------------------------------------------------

def gen_soft_glow():
    x, y, r, _ = make_grid()
    core = np.exp(- (r / 0.13) ** 2) * 0.96
    mid = np.exp(- (r / 0.31) ** 2) * 0.58
    halo = np.exp(- (r / 0.54) ** 2) * 0.25
    win = np.maximum(np.cos(np.clip(r / 0.96, 0.0, 1.0) * math.pi * 0.5), 0.0) ** 2.2
    alpha = np.clip((core + mid + halo) * win, 0.0, 1.0)
    alpha *= radial_mask(r, 0.72, 0.96)
    col = mix_rgb(rgb_from(0.96, 0.985, 1.00), rgb_from(1.00, 1.00, 1.00), np.exp(-(r / 0.36) ** 2))
    return col, alpha


def gen_star_spark():
    x, y, r, ang = make_grid()
    # Crisp 4-point astral flare spikes
    ax, ay = np.abs(x), np.abs(y)
    # Tapered hyperbola spikes along cardinal axes
    sp_h = np.exp(- (ay / (0.012 + 0.075 * np.exp(-ax * 2.8))) ** 1.35) * np.exp(-ax * 2.55)
    sp_v = np.exp(- (ax / (0.012 + 0.075 * np.exp(-ay * 2.8))) ** 1.35) * np.exp(-ay * 2.55)
    cardinal = np.maximum(sp_h, sp_v)
    # Secondary sharper needle rays
    needle_h = np.exp(- (ay / 0.011) ** 2) * np.exp(-ax * 1.95) * 0.85
    needle_v = np.exp(- (ax / 0.011) ** 2) * np.exp(-ay * 1.95) * 0.85
    cardinal = np.clip(cardinal + 0.55 * np.maximum(needle_h, needle_v), 0.0, 1.0)

    # Diagonal shorter delicate rays
    rx = (x + y) * 0.70710678
    ry = (x - y) * 0.70710678
    arx, ary = np.abs(rx), np.abs(ry)
    d1 = np.exp(- (ary / (0.010 + 0.032 * np.exp(-arx * 5.2))) ** 1.5) * np.exp(-arx * 5.4)
    d2 = np.exp(- (arx / (0.010 + 0.032 * np.exp(-ary * 5.2))) ** 1.5) * np.exp(-ary * 5.4)
    diag = np.maximum(d1, d2) * 0.62

    # Crisp central 4-point diamond body
    diamond_d = np.power(ax + 1e-6, 0.78) + np.power(ay + 1e-6, 0.78)
    diamond = fill_aa(diamond_d - 0.19, 0.018) * 0.92
    core_hot = np.exp(- (r / 0.11) ** 2) * 1.0
    halo = np.exp(- (r / 0.34) ** 2) * 0.38 + np.exp(- (r / 0.56) ** 2) * 0.14

    alpha = np.clip(cardinal * 0.98 + diag + diamond * 0.55 + core_hot * 0.7 + halo, 0.0, 1.0)
    alpha *= radial_mask(r, 0.78, 0.96)
    warm = np.exp(- (r / 0.24) ** 2)
    col = mix_rgb(rgb_from(0.86, 0.94, 1.00), rgb_from(1.00, 1.00, 1.00), np.clip(warm * 0.85 + cardinal * 0.4, 0.0, 1.0))
    return col, alpha


def _draw_rune_glyph(cx, cy, rot, kind: int, x, y, scale: float = 0.042):
    """Return distance to a small delicate procedural celestial rune glyph."""
    ca, sa = math.cos(rot), math.sin(rot)
    dx, dy = x - cx, y - cy
    u = (dx * ca + dy * sa) / scale
    v = (-dx * sa + dy * ca) / scale
    d = np.full_like(x, 10.0)
    k = kind % 6
    if k == 0:
        # Crescent moon facing outward
        d_out = np.sqrt(u * u + v * v) - 0.72
        d_in = np.sqrt((u - 0.28) ** 2 + v * v) - 0.58
        d = np.abs(np.maximum(d_out, -d_in))
        d = np.minimum(d, np.sqrt((u + 0.08) ** 2 + v * v) - 0.12)
    elif k == 1:
        # Diamond rune with central vertical bar & dot
        d = np.minimum(d, seg_dist(u, v, 0.0, 0.85, 0.58, 0.0))
        d = np.minimum(d, seg_dist(u, v, 0.58, 0.0, 0.0, -0.85))
        d = np.minimum(d, seg_dist(u, v, 0.0, -0.85, -0.58, 0.0))
        d = np.minimum(d, seg_dist(u, v, -0.58, 0.0, 0.0, 0.85))
        d = np.minimum(d, seg_dist(u, v, 0.0, 0.55, 0.0, -0.55))
    elif k == 2:
        # Astral chevron + top star dot
        d = np.minimum(d, seg_dist(u, v, -0.62, -0.45, 0.0, 0.65))
        d = np.minimum(d, seg_dist(u, v, 0.0, 0.65, 0.62, -0.45))
        d = np.minimum(d, seg_dist(u, v, -0.42, -0.10, 0.42, -0.10))
        d = np.minimum(d, np.sqrt(u * u + (v + 0.52) ** 2) - 0.14)
    elif k == 3:
        # Hourglass / twin triangle rune
        d = np.minimum(d, seg_dist(u, v, -0.52, 0.72, 0.52, 0.72))
        d = np.minimum(d, seg_dist(u, v, -0.52, -0.72, 0.52, -0.72))
        d = np.minimum(d, seg_dist(u, v, -0.52, 0.72, 0.52, -0.72))
        d = np.minimum(d, seg_dist(u, v, 0.52, 0.72, -0.52, -0.72))
    elif k == 4:
        # Trident / solar staff
        d = np.minimum(d, seg_dist(u, v, 0.0, -0.82, 0.0, 0.82))
        d = np.minimum(d, seg_dist(u, v, -0.52, 0.25, 0.0, -0.12))
        d = np.minimum(d, seg_dist(u, v, 0.52, 0.25, 0.0, -0.12))
        d = np.minimum(d, seg_dist(u, v, -0.52, 0.25, -0.52, 0.68))
        d = np.minimum(d, seg_dist(u, v, 0.52, 0.25, 0.52, 0.68))
    else:
        # Triquetra-style circle + vertical bisector + cross bar
        d = np.minimum(d, np.abs(np.sqrt(u * u + v * v) - 0.56))
        d = np.minimum(d, seg_dist(u, v, 0.0, -0.85, 0.0, 0.85))
        d = np.minimum(d, seg_dist(u, v, -0.35, 0.35, 0.35, 0.35))
    return d * scale


def gen_arcane_rune_ring():
    x, y, r, ang = make_grid()
    sharp = np.zeros_like(r)
    glow = np.zeros_like(r)

    # Concentric crisp astrolabe rings
    rings = [
        (0.895, 0.008, 0.95),
        (0.850, 0.005, 0.72),
        (0.790, 0.006, 0.86),
        (0.650, 0.007, 0.92),
        (0.618, 0.004, 0.60),
        (0.415, 0.006, 0.80),
        (0.320, 0.004, 0.65),
        (0.165, 0.006, 0.82),
    ]
    for rad, hw, w in rings:
        sharp = np.maximum(sharp, stroke_aa(r - rad, hw, 0.006) * w)
        glow += np.exp(-((r - rad) / 0.028) ** 2) * w * 0.20

    # 72 precision vernier ticks around outer band
    tick_a = np.abs(((ang + math.pi) / (2.0 * math.pi) * 72.0) % 1.0 - 0.5) * (2.0 * math.pi / 72.0) * r
    idx_a = np.floor(((ang + math.pi) / (2.0 * math.pi) * 72.0) + 0.5).astype(np.int32) % 72
    major = (idx_a % 6) == 0
    medium = (idx_a % 3) == 0
    r_in_tick = np.where(major, 0.800, np.where(medium, 0.822, 0.840))
    tick_band = (1.0 - smoothstep(0.888, 0.896, r)) * smoothstep(r_in_tick - 0.006, r_in_tick + 0.004, r)
    tick_w = np.where(major, 0.0055, 0.0032)
    sharp = np.maximum(sharp, stroke_aa(tick_a, tick_w, 0.004) * tick_band * np.where(major, 0.95, 0.68))

    # 12 celestial rune glyphs around the mid band (r = 0.72) + alternating glowing dots
    glyph_min = np.full_like(r, 10.0)
    for i in range(12):
        theta = i * (2.0 * math.pi / 12.0)
        gx, gy = 0.72 * math.cos(theta), 0.72 * math.sin(theta)
        # Rotate glyph radially outward
        glyph_min = np.minimum(glyph_min, _draw_rune_glyph(gx, gy, theta - math.pi * 0.5, i, x, y, 0.044))
        # Mid-spacing dots
        td = theta + math.pi / 12.0
        dx, dy = 0.72 * math.cos(td), 0.72 * math.sin(td)
        dd = np.sqrt((x - dx) ** 2 + (y - dy) ** 2)
        sharp = np.maximum(sharp, fill_aa(dd - 0.015, 0.005) * 0.95)
        glow += np.exp(-(dd / 0.045) ** 2) * 0.35
        # Inner ring pearl dots
        ix, iy = 0.32 * math.cos(td), 0.32 * math.sin(td)
        idist = np.sqrt((x - ix) ** 2 + (y - iy) ** 2)
        sharp = np.maximum(sharp, fill_aa(idist - 0.012, 0.004) * 0.85)
    sharp = np.maximum(sharp, stroke_aa(glyph_min, 0.0048, 0.0045) * 0.96)
    glow += np.exp(-(glyph_min / 0.022) ** 2) * 0.34

    # Interlocking hexagram (two equilateral triangles inscribed at r=0.618)
    hex_d = np.full_like(r, 10.0)
    for offset in (0.0, math.pi / 3.0):
        pts = [(0.618 * math.cos(offset + k * 2.0 * math.pi / 3.0),
                0.618 * math.sin(offset + k * 2.0 * math.pi / 3.0)) for k in range(3)]
        for k in range(3):
            p0, p1 = pts[k], pts[(k + 1) % 3]
            hex_d = np.minimum(hex_d, seg_dist(x, y, p0[0], p0[1], p1[0], p1[1]))
        for px, py in pts:
            pd = np.sqrt((x - px) ** 2 + (y - py) ** 2)
            sharp = np.maximum(sharp, stroke_aa(pd - 0.032, 0.004, 0.004) * 0.85)
            sharp = np.maximum(sharp, fill_aa(pd - 0.014, 0.005) * 1.0)
            glow += np.exp(-(pd / 0.065) ** 2) * 0.42
    sharp = np.maximum(sharp, stroke_aa(hex_d, 0.0052, 0.005) * 0.90)
    glow += np.exp(-(hex_d / 0.024) ** 2) * 0.25

    # Faint inner 6-point delicate star-lines connecting inner crescent sanctum
    spokes_d = np.full_like(r, 10.0)
    for k in range(6):
        th = k * (math.pi / 3.0) + math.pi / 6.0
        spokes_d = np.minimum(spokes_d, seg_dist(x, y, 0.165 * math.cos(th), 0.165 * math.sin(th),
                                                 0.415 * math.cos(th), 0.415 * math.sin(th)))
    sharp = np.maximum(sharp, stroke_aa(spokes_d, 0.0038, 0.004) * 0.72)

    # Crescent moon medallions flanking the inner ring (4 cardinal crescents)
    for k in range(4):
        th = k * (math.pi * 0.5)
        cx, cy = 0.505 * math.cos(th), 0.505 * math.sin(th)
        ca, sa = math.cos(th), math.sin(th)
        dx, dy = x - cx, y - cy
        u = dx * ca + dy * sa
        v = -dx * sa + dy * ca
        cres = np.maximum(np.sqrt(u * u + v * v) - 0.055, -(np.sqrt((u - 0.024) ** 2 + v * v) - 0.044))
        sharp = np.maximum(sharp, fill_aa(cres, 0.005) * 0.92)
        glow += np.exp(-(np.maximum(cres, 0.0) / 0.032) ** 2) * 0.24

    # Central 8-point compass rose star
    star_d = np.abs(np.cos(ang * 4.0))
    star_r = 0.052 + 0.105 * (star_d ** 3.2)
    star_fill = fill_aa(r - star_r, 0.007) * 0.90
    sharp = np.maximum(sharp, star_fill)
    glow += np.exp(-(r / 0.22) ** 2) * 0.30

    # Faint dotted outer halo aura
    ambient = np.exp(-((r - 0.72) / 0.16) ** 2) * 0.18 + np.exp(-((r - 0.87) / 0.06) ** 2) * 0.20
    alpha = np.clip(sharp * 0.98 + glow * 0.42 + ambient, 0.0, 1.0)
    alpha *= radial_mask(r, 0.90, 0.97)
    col = mix_rgb(rgb_from(0.88, 0.95, 1.00), rgb_from(1.00, 1.00, 1.00), np.clip(sharp * 0.92 + 0.15, 0.0, 1.0))
    return col, alpha


def gen_eclipse_halo():
    x, y, r, ang = make_grid()
    r_core = 0.325

    # Multi-frequency periodic angular noise for jagged solar prominences & streamers
    n1 = periodic_angle_fbm(ang, scale=8, octaves=5, seed=31)
    n2 = periodic_angle_fbm(ang + 1.13, scale=14, octaves=4, seed=53)
    n3 = periodic_angle_fbm(ang * 2.0, scale=6, octaves=4, seed=79)
    n4 = periodic_angle_fbm(ang - 0.65, scale=22, octaves=3, seed=113)

    # Dramatic asymmetric jagged coronal streamers shooting outward
    rays = np.maximum(n1 * 1.05 + n2 * 0.60 - 0.32, 0.0) ** 1.95
    equator_jets = (np.abs(np.cos(ang * 2.0 - 0.28)) ** 3.2) * (0.20 + 0.35 * n3)
    streamer_env = 0.10 + 0.56 * rays + 0.20 * equator_jets
    dist_out = np.maximum(r - r_core, 0.0)
    corona = np.exp(- (dist_out / (streamer_env + 1e-4)) ** 1.25)

    # Razor jagged fine flame filaments & prominences hugging the lunar rim
    fine_spikes = np.maximum(n4 * 1.55 - 0.36, 0.0) ** 2.2
    chromo_spikes = np.exp(-(dist_out / (0.04 + 0.24 * fine_spikes)) ** 1.15)
    # Sculpted wispy arcs of prominence rays
    streak_mask = 0.65 + 0.55 * np.maximum(periodic_angle_fbm(ang, scale=18, octaves=3, seed=149) - 0.25, 0.0)
    corona *= streak_mask

    # Razor-bright golden-white chromosphere ring right at r_core
    rim = np.exp(-((r - (r_core + 0.007)) / 0.019) ** 2) * 1.22
    # Dramatic diamond-ring flare on upper-right edge (~34 deg)
    d_ang = math.radians(34.0)
    dx_f = x - (r_core + 0.005) * math.cos(d_ang)
    dy_f = y - (r_core + 0.005) * math.sin(d_ang)
    dr_f = np.sqrt(dx_f * dx_f + dy_f * dy_f)
    diamond_flare = np.exp(-(dr_f / 0.058) ** 2) * 1.05 + np.exp(-(dr_f / 0.145) ** 2) * 0.44
    u_f = dx_f * math.cos(d_ang + 0.35) + dy_f * math.sin(d_ang + 0.35)
    v_f = -dx_f * math.sin(d_ang + 0.35) + dy_f * math.cos(d_ang + 0.35)
    diamond_flare += (np.exp(-(np.abs(v_f) / 0.009) ** 1.6) * np.exp(-np.abs(u_f) * 5.2)
                      + np.exp(-(np.abs(u_f) / 0.009) ** 1.6) * np.exp(-np.abs(v_f) * 5.2)) * 0.68

    outer_aura = np.exp(-(dist_out / 0.29) ** 2) * 0.38
    corona_a = np.clip((corona * 0.90 + chromo_spikes * 0.72 + rim + outer_aura + diamond_flare) * smoothstep(r_core - 0.02, r_core + 0.005, r), 0.0, 1.0)
    corona_a *= radial_mask(r, 0.70, 0.96)

    heat = np.clip(rim * 0.95 + diamond_flare * 0.90 + np.exp(-(dist_out / 0.060) ** 2) * 0.68 + corona * 0.36, 0.0, 1.0)
    c_outer = rgb_from(0.95, 0.54, 0.14)
    c_mid = rgb_from(1.00, 0.84, 0.40)
    c_hot = rgb_from(1.00, 0.99, 0.94)
    corona_rgb = np.where(
        heat[..., None] < 0.55,
        mix_rgb(c_outer, c_mid, heat / 0.55),
        mix_rgb(c_mid, c_hot, (heat - 0.55) / 0.45),
    )

    core_mask = 1.0 - smoothstep(r_core - 0.013, r_core + 0.004, r)
    core_rim_warm = smoothstep(r_core - 0.065, r_core, r)
    core_rgb = mix_rgb(rgb_from(0.015, 0.010, 0.028), rgb_from(0.11, 0.05, 0.03), core_rim_warm)
    core_a = core_mask * 0.98

    rgb, alpha = composite_layer(corona_rgb, corona_a, core_rgb, core_a)
    hot_edge = np.clip(rim * 0.90 + diamond_flare * 0.98, 0.0, 1.0) * smoothstep(r_core - 0.016, r_core + 0.004, r)
    rgb, alpha = screen_glow(rgb, alpha, mix_rgb(c_mid, c_hot, hot_edge), hot_edge * 0.94)
    alpha *= radial_mask(r, 0.72, 0.96)
    return rgb, alpha


def gen_feather_energy():
    x, y, r, _ = make_grid()
    ang_tilt = -0.26
    ca, sa = math.cos(ang_tilt), math.sin(ang_tilt)
    u = x * ca + y * sa
    v = -x * sa + y * ca

    spine_u = 0.072 * np.sin(v * 2.15 + 0.25) - 0.022 * (v * v)
    du = u - spine_u
    t = np.clip((v + 0.78) / 1.56, 0.0, 1.0)

    vt = np.clip((t - 0.14) / 0.86, 0.0, 1.0)
    base_env = np.maximum(np.sin(vt * math.pi), 0.0) ** 0.76 * (1.0 - 0.24 * vt)
    w_left = base_env * 0.31 * (1.0 + 0.08 * np.sin(vt * 19.0))
    w_right = base_env * 0.23 * (1.0 + 0.07 * np.sin(vt * 23.0 + 1.1))
    side_w = np.where(du < 0.0, w_left, w_right)
    in_vane_t = smoothstep(0.12, 0.21, t) * (1.0 - smoothstep(0.95, 1.00, t))

    abs_du = np.abs(du)
    barb_coord = v - 0.82 * abs_du + 0.36 * (abs_du ** 2)
    # Finer, silkier gossamer energy barbs
    barb_phase = np.sin(barb_coord * 112.0 + np.where(du < 0, 0.0, 0.45))
    barb_strands = smoothstep(-0.35, 0.72, barb_phase)

    # Airy organic splits tapering smoothly toward outer filament tips
    notch_noise = np.sin(barb_coord * 25.0 + np.where(du < 0, 0.6, 2.2))
    edge_ratio = abs_du / (side_w + 1e-4)
    notch_depth = np.clip(0.16 + 0.16 * np.maximum(notch_noise, 0.0), 0.0, 0.34)
    vane_mask = (1.0 - smoothstep(1.0 - notch_depth, 1.06, edge_ratio)) * in_vane_t

    silk_falloff = (1.0 - smoothstep(0.35, 1.02, edge_ratio))
    body = vane_mask * (0.20 + 0.68 * barb_strands) * (0.35 + 0.65 * silk_falloff)
    rim_vane = stroke_aa(edge_ratio - 0.90, 0.045, 0.05) * in_vane_t * barb_strands * 0.36

    spine_hw = 0.0055 + 0.016 * (np.maximum(1.0 - t, 0.0) ** 1.35)
    spine_mask = smoothstep(-0.84, -0.76, v) * (1.0 - smoothstep(0.72, 0.80, v))
    spine = (1.0 - smoothstep(spine_hw * 0.6, spine_hw * 1.45, np.abs(du))) * spine_mask * 1.0

    glow_body = np.exp(-(abs_du / (side_w * 0.88 + 0.07)) ** 2) * in_vane_t * 0.30
    glow_spine = np.exp(-(np.abs(du) / 0.048) ** 2) * spine_mask * 0.44

    sparks = np.zeros_like(r)
    pts = [(-0.29, 0.30, 0.020), (0.25, 0.44, 0.017), (-0.34, -0.05, 0.015),
           (0.30, 0.06, 0.018), (-0.18, 0.66, 0.016), (0.14, -0.45, 0.014), (-0.22, -0.32, 0.012)]
    for sx, sy, sr in pts:
        sd = np.sqrt((u - sx) ** 2 + (v - sy) ** 2)
        sparks += np.exp(-(sd / sr) ** 2) * 0.92 + np.exp(-(sd / (sr * 2.8)) ** 2) * 0.22

    alpha = np.clip(body * 0.94 + rim_vane + spine * 0.96 + glow_body + glow_spine + sparks * 0.82, 0.0, 1.0)
    alpha *= radial_mask(r, 0.78, 0.96)

    tip_mix = np.clip(edge_ratio * 0.78 + (1.0 - spine) * 0.28 - 0.14, 0.0, 1.0)
    col = mix_rgb(rgb_from(1.00, 1.00, 1.00), rgb_from(0.74, 0.94, 1.00), tip_mix)
    col = mix_rgb(col, rgb_from(1.00, 1.00, 1.00), np.clip(spine + sparks * 0.5, 0.0, 1.0))
    return col, alpha


def gen_petal_spore():
    x, y, r, _ = make_grid()
    alpha = np.zeros_like(r)
    col_accum = np.zeros((*r.shape, 3), dtype=np.float32)

    spores = [
        (-0.08, 0.05, 0.34, 0.20, 0.32, 1.00),
        (0.37, -0.18, 0.21, -0.36, 0.22, 0.88),
        (-0.41, -0.27, 0.16, 0.54, 0.16, 0.80),
    ]
    for cx, cy, sz, rot, stem_len, weight in spores:
        ca, sa = math.cos(rot), math.sin(rot)
        dx, dy = x - cx, y - cy
        u = (dx * ca + dy * sa) / sz
        v = (-dx * sa + dy * ca) / sz

        cap_r = np.sqrt((u * 0.92) ** 2 + ((v - 0.18) * 1.18) ** 2)
        bell_flare = 0.22 * np.exp(-((v + 0.10) / 0.26) ** 2) * (np.abs(u) ** 1.1)
        cap_sdf = cap_r - (0.76 + bell_flare)
        under_cut = (-v - 0.14) - 0.16 * (1.0 - np.clip(u * u, 0.0, 1.0))
        cap_shape = np.maximum(cap_sdf, under_cut)
        cap = fill_aa(cap_shape, 0.045)

        # Delicate bioluminescent gill ribs + translucent dome shading (avoid flat white blowout!)
        gill_ang = np.arctan2(v + 0.05, u)
        gills = 0.5 + 0.5 * np.sin(gill_ang * 16.0)
        under_glow = np.exp(-(((u * 0.85) ** 2 + ((v + 0.06) * 2.2) ** 2) / 0.24))
        dome_shade = smoothstep(-0.1, 0.72, v)
        cap_rim = np.exp(-(cap_shape / 0.065) ** 2) * 0.45
        spot_field = (
            np.exp(-(((u + 0.28) ** 2 + (v - 0.40) ** 2) / 0.016))
            + np.exp(-(((u - 0.31) ** 2 + (v - 0.34) ** 2) / 0.014))
            + np.exp(-(((u + 0.02) ** 2 + (v - 0.54) ** 2) / 0.012))
            + np.exp(-(((u - 0.08) ** 2 + (v - 0.26) ** 2) / 0.010))
        )

        stem_u = 0.09 * np.sin((v + 0.2) * 3.8)
        stem_hw = 0.082 * (1.0 - 0.42 * np.clip((-v) / 1.1, 0.0, 1.0))
        stem_t = smoothstep(-0.98 - stem_len * 0.6, -0.78, v) * (1.0 - smoothstep(-0.08, 0.06, v))
        stem = (1.0 - smoothstep(stem_hw * 0.55, stem_hw * 1.4, np.abs(u - stem_u))) * stem_t * 0.68

        d_m = np.sqrt(dx * dx + dy * dy)
        aura = np.exp(-(d_m / (sz * 1.10)) ** 2) * 0.34 + np.exp(-(d_m / (sz * 1.72)) ** 2) * 0.12

        spore_a = np.clip((cap * (0.48 + 0.36 * under_glow + 0.12 * gills * (1.0 - dome_shade * 0.7)) + cap_rim + spot_field * 0.52 + stem + aura) * weight, 0.0, 1.0)
        core_glow = np.clip(under_glow * 0.72 + spot_field * 0.95 + cap_rim * 0.5 + stem * 0.35, 0.0, 1.0)
        # Subtle seafoam-jade cap top glowing into luminous pearl-white gills & spots
        spore_rgb = mix_rgb(rgb_from(0.56, 0.94, 0.84), rgb_from(1.00, 1.00, 0.97), core_glow)
        col_accum, alpha = screen_glow(col_accum, alpha, spore_rgb, spore_a)

    motes = [
        (0.20, 0.50, 0.048), (-0.48, 0.28, 0.040), (0.56, 0.26, 0.032),
        (0.06, -0.52, 0.042), (-0.18, -0.60, 0.030), (0.58, -0.50, 0.028),
        (-0.58, -0.02, 0.026), (0.28, 0.64, 0.024), (-0.30, 0.62, 0.030),
        (0.04, 0.72, 0.020),
    ]
    for mx, my, mr in motes:
        md = np.sqrt((x - mx) ** 2 + (y - my) ** 2)
        ma = np.clip(np.exp(-(md / mr) ** 2) * 0.92 + np.exp(-(md / (mr * 2.6)) ** 2) * 0.28, 0.0, 1.0)
        mc = mix_rgb(rgb_from(0.72, 1.00, 0.90), rgb_from(1.00, 1.00, 1.00), np.exp(-(md / mr) ** 2))
        col_accum, alpha = screen_glow(col_accum, alpha, mc, ma)

    alpha *= radial_mask(r, 0.72, 0.96)
    return col_accum, alpha


def gen_flame_wisp():
    x, y, r, _ = make_grid()
    t = np.clip((y + 0.68) / 1.56, 0.0, 1.0)

    # Sweeping vertical sinuous flame tongues (sharper, sleeker than puff!)
    curl = 0.17 * np.sin(t * 4.8 - 0.55) * (t ** 1.15) - 0.05 * (t ** 2)
    wx = fbm_2d(x * 3.4 + 4.2, (y - 0.15) * 2.2 - 1.5, octaves=5, seed=19) - 0.5
    wy = fbm_2d(x * 2.8 - 2.1, (y + 0.10) * 2.8 + 3.1, octaves=5, seed=41) - 0.5
    qx = (x - curl) + wx * (0.20 + 0.30 * t)
    qy = y + wy * (0.12 + 0.16 * t)

    qt = np.clip((qy + 0.66) / 1.52, 0.0, 1.0)
    half_w = 0.36 * (np.maximum(np.sin(qt * math.pi), 0.0) ** 0.64) * (1.0 - 0.62 * (qt ** 1.08)) + 0.012
    env = np.exp(- (qx / half_w) ** 2) * smoothstep(-0.76, -0.34, qy) * (1.0 - smoothstep(0.60, 0.90, qy))

    # Secondary forked dancing tongue curving up-left & up-right
    curl_l = -0.18 * np.sin(t * 5.2 + 0.2) * (t ** 1.25)
    t_l = fbm_2d((x - curl_l) * 4.2 + 7.2, y * 2.6 + 1.4, octaves=4, seed=61)
    tongue_l = np.exp(-((x - curl_l - wx * 0.22 + 0.08) / (0.16 * (1.0 - 0.5 * qt) + 0.03)) ** 2)
    tongue_l *= smoothstep(-0.35, 0.05, y) * (1.0 - smoothstep(0.32, 0.72, y)) * smoothstep(0.36, 0.76, t_l)

    curl_r = 0.24 * np.sin(t * 5.9 + 1.0) * (t ** 1.25)
    t_r = fbm_2d((x - curl_r) * 4.6 + 1.1, y * 2.8 - 3.7, octaves=4, seed=73)
    tongue_r = np.exp(-((x - curl_r - wx * 0.24 - 0.06) / (0.18 * (1.0 - 0.55 * qt) + 0.03)) ** 2)
    tongue_r *= smoothstep(-0.32, 0.08, y) * (1.0 - smoothstep(0.45, 0.86, y)) * smoothstep(0.34, 0.78, t_r)

    kernel = np.exp(-(((x - curl * 0.28) / 0.17) ** 2 + ((y + 0.28) / 0.34) ** 2))
    detail = fbm_2d(qx * 5.8 + 9.0, qy * 3.4 - 2.0, octaves=4, seed=103)
    density = np.clip(env * (0.68 + 0.68 * detail) + tongue_l * 0.65 + tongue_r * 0.75 + kernel * 0.82, 0.0, 1.35)
    alpha = smoothstep(0.18, 0.78, density)
    alpha = np.clip(alpha + env * 0.18, 0.0, 1.0)

    # Crisp floating solar ember sparks rising off the tongues
    for ex, ey, er in [(0.19, 0.63, 0.024), (-0.20, 0.48, 0.020), (0.04, 0.82, 0.019), (-0.26, 0.18, 0.018), (0.28, 0.30, 0.016)]:
        ed = np.sqrt((x - ex) ** 2 + (y - ey) ** 2)
        alpha = np.clip(alpha + np.exp(-(ed / er) ** 2) * 0.90, 0.0, 1.0)

    alpha *= radial_mask(r, 0.74, 0.96)
    heat = np.clip(kernel * 0.92 + density * 0.50 - 0.22, 0.0, 1.0)
    c_edge = rgb_from(0.98, 0.42, 0.10)
    c_mid = rgb_from(1.00, 0.84, 0.38)
    c_hot = rgb_from(1.00, 1.00, 0.95)
    col = np.where(
        heat[..., None] < 0.5,
        mix_rgb(c_edge, c_mid, heat / 0.5),
        mix_rgb(c_mid, c_hot, (heat - 0.5) / 0.5),
    )
    return col, alpha


def gen_aurora_ribbon():
    # Horizontal seamlessly periodic ribbon (wrapU = 0 Repeat, top/bottom fade to alpha=0!)
    n = WORK_SIZE
    u = np.linspace(0.0, 1.0, n, endpoint=False, dtype=np.float32)
    v = np.linspace(-1.0, 1.0, n, dtype=np.float32)
    uu, vv = np.meshgrid(u, v)
    vv = -vv
    tau = 2.0 * math.pi

    wave_main = 0.12 * np.sin(tau * uu + 0.4) + 0.05 * np.sin(tau * 2.0 * uu - 1.1)
    wave_sub1 = 0.18 * np.sin(tau * uu + 2.2) + 0.07 * np.sin(tau * 3.0 * uu + 0.6)
    wave_sub2 = -0.16 * np.sin(tau * 2.0 * uu + 0.7) + 0.045 * np.sin(tau * 4.0 * uu - 0.4)

    # Periodic horizontal aurora curtains + vertical borealis light pillars
    curtain1 = periodic_x_noise(uu, vv * 1.1 + 2.3, px_period=8, seed=13)
    curtain2 = periodic_x_noise(uu, vv * 1.8 + 7.1, px_period=16, seed=29)
    pillars = periodic_x_noise(uu, np.full_like(vv, 4.4), px_period=28, seed=47)
    silk = 0.46 + 0.34 * curtain1 + 0.22 * curtain2 + 0.22 * pillars

    d_main = vv - wave_main
    d_s1 = vv - wave_sub1
    d_s2 = vv - wave_sub2

    core = np.exp(- (d_main / (0.088 + 0.036 * curtain1)) ** 2) * (0.80 + 0.20 * curtain2)
    # Rising ethereal aurora curtain rays above the wave spine
    veil_hi = np.exp(- ((d_main - 0.20) / 0.26) ** 2) * smoothstep(-0.08, 0.22, d_main) * (0.28 + 0.72 * pillars) * 0.62
    rib1 = np.exp(- (d_s1 / 0.050) ** 2) * (0.42 + 0.54 * curtain2) * 0.66
    rib2 = np.exp(- (d_s2 / 0.062) ** 2) * (0.36 + 0.58 * curtain1) * 0.56
    haze = np.exp(- (vv / 0.44) ** 2) * 0.20 * silk

    alpha = np.clip(core * 0.96 + veil_hi + rib1 + rib2 + haze, 0.0, 1.0)
    v_fade = 1.0 - smoothstep(0.62, 0.96, np.abs(vv))
    alpha *= v_fade

    shift = 0.5 + 0.5 * np.sin(tau * uu + d_main * 2.6)
    c_cyan = rgb_from(0.74, 0.99, 1.00)
    c_lav = rgb_from(0.92, 0.83, 1.00)
    tint = mix_rgb(c_cyan, c_lav, shift)
    col = mix_rgb(tint, rgb_from(1.00, 1.00, 1.00), np.clip(core * 0.92 + rib1 * 0.45, 0.0, 1.0))
    return col, alpha


def gen_shock_ring():
    x, y, r, ang = make_grid()
    # Slight organic energized harmonic modulation (extremely subtle)
    micro = 0.004 * np.sin(ang * 24.0) + 0.002 * np.cos(ang * 48.0 + 0.7)

    # Primary razor-sharp outer sonic front with crisp leading rim + smooth inner wake
    r1 = 0.785 + micro * 0.7
    outer_sharp = np.exp(-((r - r1) / 0.022) ** 2) * 1.00
    outer_wake = np.exp(-((r1 - r) / 0.105) ** 2) * (r <= r1 + 0.015) * 0.44
    outer_lead = np.exp(-((r - (r1 + 0.012)) / 0.030) ** 2) * (r > r1) * 0.28

    # Secondary crisp concentric inner anti-grav pressure ring
    r2 = 0.535 - micro * 0.5
    inner_sharp = np.exp(-((r - r2) / 0.018) ** 2) * 0.90
    inner_wake = np.exp(-((r2 - r) / 0.075) ** 2) * (r <= r2 + 0.012) * 0.30

    # Subtle tertiary hairline resonance ring
    r3 = 0.355
    echo = np.exp(-((r - r3) / 0.012) ** 2) * 0.42

    # Subtle radial sheen between primary and secondary rings
    band = smoothstep(r2 - 0.02, r2 + 0.04, r) * (1.0 - smoothstep(r1 - 0.04, r1 + 0.02, r))
    shimmer = 0.08 + 0.06 * np.sin(ang * 12.0 + r * 18.0)

    alpha = np.clip(outer_sharp + outer_wake + outer_lead + inner_sharp + inner_wake + echo + band * shimmer, 0.0, 1.0)
    alpha *= radial_mask(r, 0.86, 0.96)
    core_w = np.clip(outer_sharp * 0.9 + inner_sharp * 0.75 + echo * 0.3, 0.0, 1.0)
    col = mix_rgb(rgb_from(0.84, 0.95, 1.00), rgb_from(1.00, 1.00, 1.00), core_w)
    return col, alpha


def gen_crystal_shard():
    x, y, r, _ = make_grid()
    # Tall faceted diamond-cut crystal shard silhouette
    # Asymmetric elegant crown (top point y=0.84, shoulder y=0.22, bottom point y=-0.84)
    w_s = 0.41
    y_top, y_sh, y_bot = 0.84, 0.16, -0.84
    # Signed distance to 4-corner diamond polygon (half-plane intersections)
    # Upper right/left edges: from (0, y_top) to (+/-w_s, y_sh)
    len_u = math.hypot(w_s, y_top - y_sh)
    nu_x, nu_y = (y_top - y_sh) / len_u, w_s / len_u
    d_ur = (x - w_s) * nu_x + (y - y_sh) * nu_y
    d_ul = (-x - w_s) * nu_x + (y - y_sh) * nu_y
    # Lower right/left edges: from (+/-w_s, y_sh) to (0, y_bot)
    len_l = math.hypot(w_s, y_sh - y_bot)
    nl_x, nl_y = (y_sh - y_bot) / len_l, -w_s / len_l
    d_lr = (x - w_s) * nl_x + (y - y_sh) * nl_y
    d_ll = (-x - w_s) * nl_x + (y - y_sh) * nl_y
    # Tiny chamfered side bevels so it feels hexagonal-diamond rather than flat kite
    d_side = np.abs(x) - (w_s * 0.96)
    shard_sdf = np.maximum.reduce([d_ur, d_ul, d_lr, d_ll, d_side])
    inside = fill_aa(shard_sdf, 0.008)

    # Inner table facet polygon (~0.56 scale shifted slightly upward)
    in_x = x * 1.85
    in_y = (y - 0.06) * 1.55
    d_in_ur = (in_x - w_s) * nu_x + (in_y - y_sh) * nu_y
    d_in_ul = (-in_x - w_s) * nu_x + (in_y - y_sh) * nu_y
    d_in_lr = (in_x - w_s) * nl_x + (in_y - y_sh) * nl_y
    d_in_ll = (-in_x - w_s) * nl_x + (in_y - y_sh) * nl_y
    inner_sdf = np.maximum.reduce([d_in_ur, d_in_ul, d_in_lr, d_in_ll])
    inner_table = fill_aa(inner_sdf, 0.007)

    # Distinct facet illumination values (simulates cut crystal refraction!)
    upper = y > y_sh
    left = x < 0.0
    facet_luma = np.where(
        inner_table > 0.5,
        np.where(left, 0.94, 0.72),
        np.where(
            upper,
            np.where(left, 1.00, 0.56),
            np.where(left, 0.68, 0.42),
        ),
    ).astype(np.float32)
    internal_grad = np.exp(-((x / 0.22) ** 2 + ((y - 0.14) / 0.56) ** 2))
    facet_luma = np.clip(facet_luma * 0.78 + internal_grad * 0.28, 0.0, 1.0)

    # Crisp specular ridge lines connecting outer corners to inner table corners + center spine
    ridge_d = np.full_like(r, 10.0)
    ix_top, iy_top = 0.0, (y_top / 1.55) + 0.06
    ix_bot, iy_bot = 0.0, (y_bot / 1.55) + 0.06
    ix_r, iy_r = w_s / 1.85, (y_sh / 1.55) + 0.06
    ix_l = -ix_r
    for p0, p1 in [
        ((0.0, y_top), (ix_top, iy_top)),
        ((0.0, y_bot), (ix_bot, iy_bot)),
        ((w_s * 0.96, y_sh), (ix_r, iy_r)),
        ((-w_s * 0.96, y_sh), (ix_l, iy_r)),
        ((ix_top, iy_top), (ix_bot, iy_bot)),
        ((ix_l, iy_r), (ix_r, iy_r)),
    ]:
        ridge_d = np.minimum(ridge_d, seg_dist(x, y, p0[0], p0[1], p1[0], p1[1]))
    ridges = np.maximum(stroke_aa(ridge_d, 0.008, 0.006), stroke_aa(inner_sdf, 0.008, 0.006)) * inside
    outer_rim = stroke_aa(shard_sdf, 0.011, 0.008)

    # Soft prismatic glow halo wrapping the crystal
    halo = np.exp(-(np.maximum(shard_sdf, 0.0) / 0.13) ** 2) * 0.52 + np.exp(-(np.maximum(shard_sdf, 0.0) / 0.28) ** 2) * 0.16

    # Razor apex star glints
    glints = np.zeros_like(r)
    for gx, gy, gs in [(0.0, y_top, 0.085), (-w_s * 0.94, y_sh, 0.065), (w_s * 0.94, y_sh, 0.048)]:
        dx, dy = np.abs(x - gx), np.abs(y - gy)
        glints += (np.exp(-(dy / 0.009) ** 2) * np.exp(-dx / gs)
                   + np.exp(-(dx / 0.009) ** 2) * np.exp(-dy / gs)
                   + np.exp(-(dx * dx + dy * dy) / (gs * gs * 0.18))) * 0.72

    # Bright white-diamond base with delicate cool-ice / pearl-violet facet iridescence
    c_cool = rgb_from(0.76, 0.92, 1.00)
    c_prism = rgb_from(0.92, 0.84, 1.00)
    c_white = rgb_from(1.00, 1.00, 1.00)
    base_col = np.where(left[..., None], mix_rgb(c_cool, c_white, facet_luma), mix_rgb(c_prism, c_white, facet_luma))
    col = mix_rgb(base_col, c_white, np.clip(ridges * 0.9 + outer_rim * 0.9 + glints * 0.8, 0.0, 1.0))

    alpha = np.clip(inside * (0.70 + 0.30 * facet_luma) + ridges * 0.55 + outer_rim * 0.85 + halo + glints * 0.75, 0.0, 1.0)
    alpha *= radial_mask(r, 0.82, 0.96)
    return col, alpha


def _gear_sdf(px, py, r_pitch: float, teeth: int, tooth_h: float, duty: float = 0.44):
    pr = np.sqrt(px * px + py * py)
    pa = np.arctan2(py, px)
    wave = np.cos(pa * teeth)
    # Crisp trapezoidal involute-inspired gear tooth profile
    tooth = smoothstep(0.18 - duty * 0.65, 0.45, wave)
    r_outer = r_pitch + tooth_h * tooth
    return pr - r_outer


def gen_clockwork_sigil():
    x, y, r, ang = make_grid()
    brass_a = np.zeros_like(r)
    brass_col = np.zeros((*r.shape, 3), dtype=np.float32)

    # Rich antique gold / polished brass shading palette
    c_dark = rgb_from(0.62, 0.38, 0.12)
    c_mid = rgb_from(0.94, 0.71, 0.28)
    c_hi = rgb_from(1.00, 0.95, 0.72)

    def metallic_grad(d_edge, rim_pos=0.0):
        # Simulate top-left key specular + beveled edge sheen
        dir_lit = 0.5 + 0.5 * ((-x * 0.65 + y * 0.75) / (r + 0.18))
        bevel = np.clip(1.0 - np.abs(d_edge - rim_pos) * 26.0, 0.0, 1.0)
        tone = np.clip(0.28 + 0.46 * dir_lit + 0.48 * bevel, 0.0, 1.0)
        return np.where(tone[..., None] < 0.5, mix_rgb(c_dark, c_mid, tone / 0.5), mix_rgb(c_mid, c_hi, (tone - 0.5) / 0.5))

    # 1. Outer 24-tooth brass gear ring (openwork interior!)
    g_out_sdf = _gear_sdf(x, y, 0.80, teeth=24, tooth_h=0.088, duty=0.42)
    outer_gear = fill_aa(np.maximum(g_out_sdf, 0.71 - r), 0.006)
    brass_col, brass_a = composite_layer(brass_col, brass_a, metallic_grad(r - 0.76), outer_gear)

    # Thin engraved hairline inner track & 24 brass rivets along outer gear
    hair_out = stroke_aa(r - 0.742, 0.004, 0.004)
    brass_col, brass_a = composite_layer(brass_col, brass_a, c_hi, hair_out * 0.82)
    for k in range(24):
        th = k * (2.0 * math.pi / 24.0)
        rx, ry = 0.765 * math.cos(th), 0.765 * math.sin(th)
        rd = np.sqrt((x - rx) ** 2 + (y - ry) ** 2)
        riv = fill_aa(rd - 0.011, 0.004)
        brass_col, brass_a = composite_layer(brass_col, brass_a, c_hi, riv * 0.90)

    # 2. Inner precision astrolabe ring (r=0.53..0.585) + 12 delicate filigree spokes
    mid_ring = fill_aa(np.maximum(r - 0.585, 0.528 - r), 0.006)
    spokes = np.zeros_like(r)
    for k in range(12):
        th = k * (2.0 * math.pi / 12.0)
        d_s = seg_dist(x, y, 0.56 * math.cos(th), 0.56 * math.sin(th), 0.72 * math.cos(th), 0.72 * math.sin(th))
        spokes = np.maximum(spokes, fill_aa(d_s - 0.011, 0.004))
    brass_col, brass_a = composite_layer(brass_col, brass_a, metallic_grad(r - 0.556), np.maximum(mid_ring, spokes * 0.92))

    # 3. Four cardinal interlocking miniature cogwheels nestled cleanly on the cross axes
    for k in range(4):
        th = k * (math.pi * 0.5)
        gx, gy = 0.42 * math.cos(th), 0.42 * math.sin(th)
        lx, ly = x - gx, y - gy
        lr = np.sqrt(lx * lx + ly * ly)
        cog = fill_aa(np.maximum(_gear_sdf(lx, ly, 0.088, teeth=10, tooth_h=0.024, duty=0.45), 0.042 - lr), 0.004)
        axle = fill_aa(lr - 0.022, 0.004)
        brass_col, brass_a = composite_layer(brass_col, brass_a, metallic_grad(lr - 0.070), np.maximum(cog, axle))

    # 4. Crisp 48-tick compass vernier circle inside mid ring (r=0.47..0.52)
    tick_a = np.abs(((ang + math.pi) / (2.0 * math.pi) * 48.0) % 1.0 - 0.5) * (2.0 * math.pi / 48.0) * r
    idx_a = np.floor(((ang + math.pi) / (2.0 * math.pi) * 48.0) + 0.5).astype(np.int32) % 48
    major = (idx_a % 6) == 0
    r_lo = np.where(major, 0.44, 0.482)
    t_band = smoothstep(r_lo - 0.004, r_lo + 0.004, r) * (1.0 - smoothstep(0.526, 0.532, r))
    ticks = stroke_aa(tick_a, np.where(major, 0.0055, 0.0032), 0.004) * t_band
    brass_col, brass_a = composite_layer(brass_col, brass_a, c_hi, ticks * 0.88)

    # 5. Diagonal slender astrolabe support struts to center ring (r=0.22..0.53)
    diag_d = np.full_like(r, 10.0)
    for k in range(4):
        th = k * (math.pi * 0.5) + math.pi * 0.25
        diag_d = np.minimum(diag_d, seg_dist(x, y, 0.16 * math.cos(th), 0.16 * math.sin(th),
                                             0.54 * math.cos(th), 0.54 * math.sin(th)))
    brass_col, brass_a = composite_layer(brass_col, brass_a, metallic_grad(diag_d), fill_aa(diag_d - 0.011, 0.004))

    # 6. Inner beveled brass boss ring (r=0.19..0.235)
    inner_ring = fill_aa(np.maximum(r - 0.235, 0.190 - r), 0.005)
    brass_col, brass_a = composite_layer(brass_col, brass_a, metallic_grad(r - 0.212), inner_ring)

    # 7. Ornate 8-point nautical compass rose star with alternating light/dark beveled facets!
    for arm_len, arm_w, offset in [(0.36, 0.072, math.pi * 0.25), (0.50, 0.095, 0.0)]:
        for k in range(4):
            th = offset + k * math.pi * 0.5
            ca, sa = math.cos(th), math.sin(th)
            u = x * ca + y * sa
            v = -x * sa + y * ca
            # Tapered diamond ray from origin to (arm_len, 0)
            in_u = (u >= 0.0) & (u <= arm_len)
            half_v = np.where(u < arm_len * 0.28, (u / (arm_len * 0.28)) * arm_w,
                              (1.0 - (u - arm_len * 0.28) / (arm_len * 0.72)) * arm_w)
            sdf_ray = np.maximum(np.abs(v) - half_v, np.maximum(-u, u - arm_len))
            ray_m = fill_aa(sdf_ray, 0.005)
            # Alternating light/shadow half-facet for true engraved 3D metallic look!
            facet_c = np.where((v > 0.0)[..., None], c_hi, c_dark * 0.85 + c_mid * 0.25)
            brass_col, brass_a = composite_layer(brass_col, brass_a, facet_c, ray_m)

    # Central glowing jewelled brass hub pin
    hub = fill_aa(r - 0.072, 0.005)
    hub_col = mix_rgb(c_mid, rgb_from(1.00, 0.99, 0.90), np.exp(-(r / 0.055) ** 2))
    brass_col, brass_a = composite_layer(brass_col, brass_a, hub_col, hub)

    # Warm golden volumetric aura glowing behind the brass mandala
    aura = (np.exp(-((r - 0.76) / 0.10) ** 2) * 0.34
            + np.exp(-((r - 0.55) / 0.08) ** 2) * 0.24
            + np.exp(-(r / 0.32) ** 2) * 0.30)
    rgb, alpha = screen_glow(rgb_from(1.00, 0.84, 0.42)[None, None, :] * np.ones_like(brass_col),
                             aura, brass_col, brass_a)
    alpha *= radial_mask(r, 0.86, 0.96)
    return rgb, alpha


def _hex_edge_dist(px, py, scale: float = 5.4):
    """Exact distance to nearest edge of a flat-top/pointy-top hexagonal lattice, plus cell id."""
    qx = px * scale
    qy = py * scale
    s3 = math.sqrt(3.0)
    # Two offset rectangular grids -> nearest hex center
    rx = 1.0
    ry = s3
    a_x = (qx % rx) - 0.5 * rx
    a_y = (qy % ry) - 0.5 * ry
    b_x = ((qx + 0.5 * rx) % rx) - 0.5 * rx
    b_y = ((qy + 0.5 * ry) % ry) - 0.5 * ry
    da = a_x * a_x + a_y * a_y
    db = b_x * b_x + b_y * b_y
    use_a = da < db
    lx = np.where(use_a, a_x, b_x)
    ly = np.where(use_a, a_y, b_y)
    # Hex center coordinates in lattice space
    cx = np.where(use_a, qx - a_x, qx - b_x)
    cy = np.where(use_a, qy - a_y, qy - b_y)
    # Distance to hex boundary from local vector (inradius = 0.5)
    ax, ay = np.abs(lx), np.abs(ly)
    hex_r = np.maximum(ax, ax * 0.5 + ay * (s3 * 0.5))
    edge_d = (0.5 - hex_r) / scale
    cell_r = np.sqrt(cx * cx + cy * cy) / scale
    return edge_d, cell_r, cx, cy


def gen_hex_circuit():
    x, y, r, ang = make_grid()
    edge_d, cell_r, cx, cy = _hex_edge_dist(x, y, scale=4.1)

    # Smooth circular energy disc aperture
    disc_m = radial_mask(r, 0.72, 0.86)
    cell_fill_fade = radial_mask(cell_r, 0.55, 0.84)

    # Crisp honeycomb lattice edges + double glowing trace
    hex_line = stroke_aa(edge_d, 0.0085, 0.0055) * disc_m
    hex_glow = np.exp(-(edge_d / 0.025) ** 2) * disc_m * 0.55

    # Selective energized interior hex cells (brighter center + radial 6-fold pattern)
    inner_active = np.exp(-(cell_r / 0.28) ** 2) * 0.42
    ang_cell = np.arctan2(cy, cx)
    ring_active = (np.abs(np.cos(ang_cell * 3.0)) > 0.7) * (cell_r > 0.20) * (cell_r < 0.62)
    cell_shimmer = (inner_active + np.where(ring_active, 0.16, 0.04)) * cell_fill_fade

    # Bright circuit bus traces radiating from center to 6 nodes along primary hex axes
    bus = np.zeros_like(r)
    nodes = np.zeros_like(r)
    for k in range(6):
        th = k * (math.pi / 3.0)
        p1x, p1y = 0.64 * math.cos(th), 0.64 * math.sin(th)
        d_b = seg_dist(x, y, 0.12 * math.cos(th), 0.12 * math.sin(th), p1x, p1y)
        bus = np.maximum(bus, stroke_aa(d_b, 0.007, 0.005) * 0.90)
        # Circular PCB via node at tip
        nd = np.sqrt((x - p1x) ** 2 + (y - p1y) ** 2)
        nodes = np.maximum(nodes, stroke_aa(nd - 0.026, 0.006, 0.004))
        nodes = np.maximum(nodes, fill_aa(nd - 0.011, 0.004))
        nodes += np.exp(-(nd / 0.055) ** 2) * 0.45

    # Segmented futuristic containment ring around the honeycomb pad (6 crisp arcs!)
    seg_ang = np.abs(((ang + math.pi) / (2.0 * math.pi) * 6.0) % 1.0 - 0.5)
    seg_gap = smoothstep(0.035, 0.060, seg_ang)
    ring_outer = stroke_aa(r - 0.875, 0.012, 0.006) * seg_gap
    ring_inner = stroke_aa(r - 0.822, 0.0055, 0.004)
    # 6 corner chevron ticks nestled in the ring gaps
    gap_ticks = np.zeros_like(r)
    for k in range(6):
        th = k * (math.pi / 3.0) + math.pi / 6.0
        tx, ty = 0.875 * math.cos(th), 0.875 * math.sin(th)
        td = np.sqrt((x - tx) ** 2 + (y - ty) ** 2)
        gap_ticks = np.maximum(gap_ticks, fill_aa(td - 0.015, 0.004))

    # Central crisp luminous energy core hex
    core_hex = fill_aa((0.062 - np.maximum(np.abs(x), np.abs(x) * 0.5 + np.abs(y) * (math.sqrt(3.0) * 0.5))) * -1.0, 0.006)
    core_glow = np.exp(-(r / 0.16) ** 2) * 0.55

    alpha = np.clip(
        hex_line * 0.96 + hex_glow * 0.62 + cell_shimmer + bus * 0.72 + nodes * 0.80
        + ring_outer * 0.95 + ring_inner * 0.72 + gap_ticks * 0.90 + core_hex * 0.92 + core_glow,
        0.0,
        1.0,
    )
    alpha *= radial_mask(r, 0.89, 0.96)
    hot = np.clip(hex_line * 0.85 + ring_outer * 0.9 + bus * 0.75 + core_hex + nodes * 0.7 + gap_ticks, 0.0, 1.0)
    col = mix_rgb(rgb_from(0.76, 0.95, 1.00), rgb_from(1.00, 1.00, 1.00), hot)
    return col, alpha


# ---------------------------------------------------------------------------
# Registry + QA Contact Sheet + Verification
# ---------------------------------------------------------------------------

TEXTURES = [
    ("vfx_soft_glow.png", gen_soft_glow, 1, 1, True),
    ("vfx_star_spark.png", gen_star_spark, 1, 1, True),
    ("vfx_arcane_rune_ring.png", gen_arcane_rune_ring, 1, 1, True),
    ("vfx_eclipse_halo.png", gen_eclipse_halo, 1, 1, True),
    ("vfx_feather_energy.png", gen_feather_energy, 1, 1, True),
    ("vfx_petal_spore.png", gen_petal_spore, 1, 1, True),
    ("vfx_flame_wisp.png", gen_flame_wisp, 1, 1, True),
    ("vfx_aurora_ribbon.png", gen_aurora_ribbon, 0, 1, False),
    ("vfx_shock_ring.png", gen_shock_ring, 1, 1, True),
    ("vfx_crystal_shard.png", gen_crystal_shard, 1, 1, True),
    ("vfx_clockwork_sigil.png", gen_clockwork_sigil, 1, 1, True),
    ("vfx_hex_circuit.png", gen_hex_circuit, 1, 1, True),
]


def build_qa_sheet(entries):
    QA_DIR.mkdir(parents=True, exist_ok=True)
    cols, rows = 4, 3
    tile = 288
    pad = 18
    label_h = 28
    w = cols * tile + (cols + 1) * pad
    h = rows * (tile + label_h) + (rows + 1) * pad + 38
    sheet = Image.new("RGB", (w, h), (11, 12, 16))
    draw = ImageDraw.Draw(sheet)
    try:
        font = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 14)
        title_font = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 19)
    except OSError:
        font = ImageFont.load_default()
        title_font = font

    draw.text((pad, 10), "Planet Discover - Mount VFX Textures (12 x 256x256 RGBA, Dark QA Sheet)", fill=(232, 236, 245), font=title_font)

    for idx, (fname, path) in enumerate(entries):
        col = idx % cols
        row = idx // cols
        x0 = pad + col * (tile + pad)
        y0 = 38 + pad + row * (tile + label_h + pad)
        # Subtle dark slate backdrop so alpha silhouettes and soft falloff are unmistakable
        draw.rectangle([x0, y0, x0 + tile, y0 + tile], fill=(16, 18, 24), outline=(54, 60, 74), width=1)
        # Faint center crosshair grid behind sprite to verify transparency
        for gx in range(x0 + 32, x0 + tile, 32):
            draw.line([(gx, y0 + 1), (gx, y0 + tile - 1)], fill=(26, 29, 38), width=1)
        for gy in range(y0 + 32, y0 + tile, 32):
            draw.line([(x0 + 1, gy), (x0 + tile - 1, gy)], fill=(26, 29, 38), width=1)

        spr = Image.open(path).convert("RGBA")
        ox = x0 + (tile - spr.width) // 2
        oy = y0 + (tile - spr.height) // 2
        sheet.paste(spr, (ox, oy), spr)
        # Subtle border around the actual 256x256 sprite frame
        draw.rectangle([ox, oy, ox + spr.width - 1, oy + spr.height - 1], outline=(40, 46, 60), width=1)
        tag = f"{idx + 1:02d}. {fname}"
        draw.text((x0 + 4, y0 + tile + 6), tag, fill=(214, 222, 238), font=font)

    sheet.save(QA_SHEET, format="PNG")
    return QA_SHEET


def main():
    OUT_DIR.mkdir(parents=True, exist_ok=True)
    # Create Vfx.meta only — explicitly leave Textures/Mounts.meta to Stage 2 export
    vfx_folder_guid = write_folder_meta_only(OUT_DIR)
    print(f"[folder] {OUT_DIR.relative_to(REPO_ROOT)}.meta -> guid={vfx_folder_guid}")

    qa_entries = []
    for fname, fn, wrap_u, wrap_v, radial in TEXTURES:
        out_path = OUT_DIR / fname
        rgb, alpha = fn()
        pack_and_save(rgb, alpha, out_path, enforce_border_zero=radial, border_px=3, wrap_x=(not radial))
        guid = write_vfx_tex_meta(out_path, wrap_u=wrap_u, wrap_v=wrap_v, max_size=512)
        qa_entries.append((fname, out_path))

        # Quick self-check
        im = Image.open(out_path)
        arr = np.asarray(im)
        top_max = int(arr[0, :, 3].max())
        bot_max = int(arr[-1, :, 3].max())
        lft_max = int(arr[:, 0, 3].max())
        rgt_max = int(arr[:, -1, 3].max())
        mean_a = float(arr[:, :, 3].mean())
        seam_diff = float(np.abs(arr[:, 0, :].astype(np.float32) - arr[:, -1, :].astype(np.float32)).mean())
        print(
            f"[tex] {fname:26s} {im.size[0]}x{im.size[1]} {im.mode} "
            f"guid={guid} wrapU={wrap_u} wrapV={wrap_v} "
            f"borderMax(T/B/L/R)={top_max}/{bot_max}/{lft_max}/{rgt_max} "
            f"meanA={mean_a:.1f} seamX={seam_diff:.2f}"
        )

    qa_path = build_qa_sheet(qa_entries)
    print(f"[qa] saved {qa_path}")


if __name__ == "__main__":
    main()
