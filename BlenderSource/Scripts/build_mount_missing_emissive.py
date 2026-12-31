#!/usr/bin/env python3
"""
build_mount_missing_emissive.py

Generates the 3 missing 1024x1024 RGB `_emissive.png` textures (plus exact
Unity `.png.meta` files) and wires `_EMISSION` / `_EmissionMap` / HDR
`_EmissionColor` into the 3 corresponding URP/Lit `.mat` files under
`Game/Assets/Resources/Materials/Mounts/`:

  1. mount_astral_siren_leviathan
  2. mount_cosmic_macaw
  3. mount_solar_comet_steed

Each emissive map is extracted from the mount's real `_albedo.png`,
`_metallic.png` (R=metallic, A=smoothness), `_normal.png`, and exact FBX UV
island mask (rasterized via headless Blender when available, preventing UV
gutter dilation blocks from leaking into emissive textures while dilating valid
glow pixels cleanly by 4px across island borders for mipmap safety).

Usage:
  python3 BlenderSource/Scripts/build_mount_missing_emissive.py [--qa-out PATH]
"""

from __future__ import annotations

import argparse
import glob
import hashlib
import json
import os
import re
import shutil
import subprocess
import tempfile
from dataclasses import dataclass
from pathlib import Path
from typing import Dict, Set, Tuple

import numpy as np
from PIL import Image, ImageDraw, ImageFont
from scipy.ndimage import binary_dilation, gaussian_filter, sobel

REPO_ROOT = Path(__file__).resolve().parents[2]
ASSETS_ROOT = REPO_ROOT / "Game" / "Assets"
TEX_DIR = ASSETS_ROOT / "Resources" / "Textures" / "Mounts"
MAT_DIR = ASSETS_ROOT / "Resources" / "Materials" / "Mounts"
MODEL_DIR = ASSETS_ROOT / "Resources" / "Models" / "Mounts"
REF_META_PATH = TEX_DIR / "mount_anu_draco_seraph_emissive.png.meta"

SIZE = 1024
PAD_PX = 4


@dataclass(frozen=True)
class MountSpec:
    mount_id: str
    display_name: str
    primary_rgb: Tuple[float, float, float]
    secondary_rgb: Tuple[float, float, float]
    hdr_emission: Tuple[float, float, float]


SPECS = [
    MountSpec(
        mount_id="mount_astral_siren_leviathan",
        display_name="Astral Siren Leviathan",
        primary_rgb=(0.18, 0.86, 0.98),    # astral cyan
        secondary_rgb=(0.58, 0.48, 1.00),  # royal amethyst
        hdr_emission=(0.75, 1.45, 1.85),
    ),
    MountSpec(
        mount_id="mount_cosmic_macaw",
        display_name="Cosmic Macaw",
        primary_rgb=(0.16, 0.74, 1.00),    # sapphire-cyan
        secondary_rgb=(1.00, 0.42, 0.30),  # solar coral-gold
        hdr_emission=(1.35, 1.15, 1.55),
    ),
    MountSpec(
        mount_id="mount_solar_comet_steed",
        display_name="Solar Comet Steed",
        primary_rgb=(1.00, 0.48, 0.14),    # solar amber-orange
        secondary_rgb=(0.98, 0.24, 0.18),  # incandescent crimson-gold
        hdr_emission=(1.75, 1.05, 0.45),
    ),
]


def smoothstep(edge0: float, edge1: float, x: np.ndarray) -> np.ndarray:
    denom = edge1 - edge0
    if abs(denom) < 1e-6:
        return (x >= edge1).astype(np.float32)
    t = np.clip((x - edge0) / denom, 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def rgb_to_hsv_np(rgb: np.ndarray) -> Tuple[np.ndarray, np.ndarray, np.ndarray]:
    r, g, b = rgb[..., 0], rgb[..., 1], rgb[..., 2]
    cmax = np.maximum(np.maximum(r, g), b)
    cmin = np.minimum(np.minimum(r, g), b)
    delta = cmax - cmin

    h = np.zeros_like(cmax)
    nonzero = delta > 1e-6
    rm = nonzero & (cmax == r)
    gm = nonzero & (cmax == g) & ~rm
    bm = nonzero & ~rm & ~gm
    h[rm] = (60.0 * ((g[rm] - b[rm]) / delta[rm])) % 360.0
    h[gm] = 60.0 * (((b[gm] - r[gm]) / delta[gm]) + 2.0)
    h[bm] = 60.0 * (((r[bm] - g[bm]) / delta[bm]) + 4.0)

    s = np.where(cmax > 1e-6, delta / np.maximum(cmax, 1e-6), 0.0)
    v = cmax
    return h, s, v


def hue_dist(h: np.ndarray, target_deg: float) -> np.ndarray:
    d = np.abs(h - target_deg) % 360.0
    return np.minimum(d, 360.0 - d)


def luminance(rgb: np.ndarray) -> np.ndarray:
    return 0.2126 * rgb[..., 0] + 0.7152 * rgb[..., 1] + 0.0722 * rgb[..., 2]


def srgb_to_linear(x: np.ndarray) -> np.ndarray:
    x = np.clip(x, 0.0, 1.0)
    return np.where(x <= 0.04045, x / 12.92, ((x + 0.055) / 1.055) ** 2.4)


def linear_to_srgb(x: np.ndarray) -> np.ndarray:
    x = np.clip(x, 0.0, 1.0)
    return np.where(x <= 0.0031308, x * 12.92, 1.055 * (x ** (1.0 / 2.4)) - 0.055)


def aces_tonemap(x: np.ndarray) -> np.ndarray:
    x = np.maximum(x, 0.0)
    return np.clip((x * (2.51 * x + 0.03)) / (x * (2.43 * x + 0.59) + 0.14), 0.0, 1.0)


def normal_ridge_strength(nrm_rgb: np.ndarray) -> np.ndarray:
    """Combines normal slope magnitude with tangent-space curvature/ridges."""
    tx = nrm_rgb[..., 0] * 2.0 - 1.0
    ty = nrm_rgb[..., 1] * 2.0 - 1.0
    tz = nrm_rgb[..., 2] * 2.0 - 1.0
    slope = np.sqrt(tx * tx + ty * ty)
    gx = sobel(tx, axis=1) + sobel(ty, axis=0)
    curv = np.sqrt(
        sobel(tx, axis=1) ** 2
        + sobel(tx, axis=0) ** 2
        + sobel(ty, axis=1) ** 2
        + sobel(ty, axis=0) ** 2
    )
    ridge = 0.55 * np.clip(slope / 0.25, 0.0, 1.0) + 0.45 * np.clip(curv / 0.9, 0.0, 1.0)
    # Suppress tiny degenerate back-facing normal specks
    ridge *= smoothstep(0.2, 0.6, tz)
    del gx
    return np.clip(ridge, 0.0, 1.0)


def highpass(x: np.ndarray, sigma: float) -> np.ndarray:
    return np.maximum(x - gaussian_filter(x, sigma=sigma), 0.0)


def extract_uv_masks_with_blender(mount_ids: list[str], size: int = SIZE) -> Dict[str, np.ndarray]:
    blender = shutil.which("blender")
    if blender is None:
        return {}

    masks: Dict[str, np.ndarray] = {}
    with tempfile.TemporaryDirectory(prefix="pe_mount_uv_") as tmpdir:
        tmp = Path(tmpdir)
        expr_path = tmp / "export_uvs.py"
        manifest_path = tmp / "manifest.json"
        manifest = [
            {
                "id": mid,
                "fbx": str(MODEL_DIR / f"{mid}.fbx"),
                "out": str(tmp / f"{mid}.json"),
            }
            for mid in mount_ids
            if (MODEL_DIR / f"{mid}.fbx").exists()
        ]
        manifest_path.write_text(json.dumps(manifest), encoding="utf-8")
        expr_path.write_text(
            f"""
import bpy, json
items = json.load(open({str(manifest_path)!r}))
for item in items:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=item["fbx"])
    tris = []
    for o in bpy.context.scene.objects:
        if o.type != "MESH" or not o.data.uv_layers.active:
            continue
        me = o.data
        uvs = me.uv_layers.active.data
        me.calc_loop_triangles()
        for lt in me.loop_triangles:
            tris.append([[float(uvs[li].uv[0]), float(uvs[li].uv[1])] for li in lt.loops])
    with open(item["out"], "w") as f:
        json.dump(tris, f)
""",
            encoding="utf-8",
        )
        clean_env = {k: v for k, v in os.environ.items() if not k.startswith("PYENV_")}
        clean_env["PATH"] = ":".join(
            p for p in clean_env.get("PATH", "").split(":") if "pyenv" not in p
        )
        proc = subprocess.run(
            [blender, "--background", "--python", str(expr_path)],
            capture_output=True,
            text=True,
            env=clean_env,
            check=False,
        )
        if proc.returncode != 0 or "Traceback" in proc.stderr:
            print(f"[WARN] Blender UV extraction failed (rc={proc.returncode}): {proc.stderr[-300:]}")
            return {}

        for item in manifest:
            out_json = Path(item["out"])
            if not out_json.exists():
                continue
            tris = json.loads(out_json.read_text(encoding="utf-8"))
            im = Image.new("L", (size, size), 0)
            dr = ImageDraw.Draw(im)
            scale = float(size - 1)
            for t in tris:
                pts = [(u * scale, (1.0 - v) * scale) for u, v in t]
                dr.polygon(pts, fill=255)
            masks[item["id"]] = np.asarray(im) > 127
    return masks


def apply_uv_mask_and_dilate(
    emissive: np.ndarray,
    uv_mask: np.ndarray | None,
    pad_px: int = PAD_PX,
) -> np.ndarray:
    """
    Zeroes out UV gutter artifacts outside real triangles, then iteratively
    dilates valid edge pixels outward by `pad_px` pixels so bilinear/mipmap
    filtering never samples black seam borders.
    """
    out = np.clip(emissive, 0.0, 1.0).copy()
    if uv_mask is None:
        return out

    out[~uv_mask] = 0.0
    filled = uv_mask.copy()
    for _ in range(pad_px):
        # Average valid 4-neighbor + diagonal pixels into immediate border ring
        ring = binary_dilation(filled) & ~filled
        if not ring.any():
            break
        num = np.zeros_like(out)
        den = np.zeros(filled.shape, dtype=np.float32)
        for dy in (-1, 0, 1):
            for dx in (-1, 0, 1):
                if dy == 0 and dx == 0:
                    continue
                w = 1.0 if (dy == 0 or dx == 0) else 0.7071
                shifted_f = np.roll(np.roll(filled, dy, axis=0), dx, axis=1)
                shifted_rgb = np.roll(np.roll(out, dy, axis=0), dx, axis=1)
                if dy == 1:
                    shifted_f[0, :] = False
                elif dy == -1:
                    shifted_f[-1, :] = False
                if dx == 1:
                    shifted_f[:, 0] = False
                elif dx == -1:
                    shifted_f[:, -1] = False
                wf = shifted_f.astype(np.float32) * w
                num += shifted_rgb * wf[..., None]
                den += wf
        valid_ring = ring & (den > 1e-5)
        out[valid_ring] = num[valid_ring] / den[valid_ring, None]
        filled |= valid_ring
    return np.clip(out, 0.0, 1.0)


def blend_with_painterly_detail(
    alb: np.ndarray,
    intensity: np.ndarray,
    weight_primary: np.ndarray,
    col_primary: Tuple[float, float, float],
    col_secondary: Tuple[float, float, float],
    hot_core_thresh: float = 0.78,
    albedo_mix: float = 0.34,
) -> np.ndarray:
    """
    Produces richly graded dual-tone emissive RGB that retains underlying
    painterly brush detail (veins, feather barbs, flame wisps, crystal facets)
    instead of flat single-color blobs.
    """
    c1 = np.array(col_primary, dtype=np.float32).reshape(1, 1, 3)
    c2 = np.array(col_secondary, dtype=np.float32).reshape(1, 1, 3)
    w = np.clip(weight_primary, 0.0, 1.0)[..., None]
    tint = c1 * w + c2 * (1.0 - w)

    # Normalize albedo locally toward vivid hue while preserving bright/dark detail
    alb_max = np.maximum(alb.max(axis=2, keepdims=True), 1e-4)
    alb_vivid = np.clip(alb / alb_max, 0.0, 1.0) ** 0.85
    base_hue = tint * (1.0 - albedo_mix) + alb_vivid * albedo_mix

    # Add incandescent white-tinted core lift only at peak energy spots
    hot = smoothstep(hot_core_thresh, 1.0, intensity)[..., None]
    color = base_hue * (1.0 - 0.55 * hot) + np.clip(tint * 0.5 + 0.5, 0.0, 1.0) * (0.55 * hot)
    return np.clip(color * np.clip(intensity, 0.0, 1.0)[..., None], 0.0, 1.0)


def add_micro_bloom(core_rgb: np.ndarray, uv_mask: np.ndarray | None, sigma: float = 3.2, strength: float = 0.24) -> np.ndarray:
    """Adds a tight, painterly halo strictly inside UV islands (no wide muddy blobs)."""
    if uv_mask is not None:
        m = uv_mask.astype(np.float32)
        blur_m = np.maximum(gaussian_filter(m, sigma=sigma), 1e-4)
        bloom = np.stack(
            [gaussian_filter(core_rgb[..., c] * m, sigma=sigma) / blur_m for c in range(3)],
            axis=-1,
        )
        bloom *= m[..., None]
    else:
        bloom = np.stack([gaussian_filter(core_rgb[..., c], sigma=sigma) for c in range(3)], axis=-1)
    # Screen-like soft combine so peak cores stay crisp
    return np.clip(core_rgb + bloom * strength * (1.0 - 0.55 * core_rgb), 0.0, 1.0)


def build_astral_siren_emissive(
    spec: MountSpec,
    alb: np.ndarray,
    met: np.ndarray,
    nrm: np.ndarray,
    uv_mask: np.ndarray | None,
) -> np.ndarray:
    """
    Astral Siren Leviathan:
    - Astral cyan fin crests, glowing cheek/face markings & high-ridge aqua energy streaks
    - Royal amethyst / magenta nebula swirls & luminous fin ribbons (including bright cores)
    - Crisp high-pass cosmic star specks across dark indigo skin
    - Clean exclusion of the golden metallic bridle/saddle harness via warm hue + local context
    """
    h, s, v = rgb_to_hsv_np(alb)
    lum = luminance(alb)
    ridge = normal_ridge_strength(nrm)
    metal = met[..., 0]

    # Local color context separates small gold galaxy cores (surrounded by indigo/purple)
    # from contiguous bronze/gold harness leather/metal (surrounded by warm gold/brown).
    uv_f = uv_mask.astype(np.float32) if uv_mask is not None else np.ones(lum.shape, dtype=np.float32)
    den = np.maximum(gaussian_filter(uv_f, sigma=9.0), 1e-4)
    local_r = gaussian_filter(alb[..., 0] * uv_f, sigma=9.0) / den
    local_b = gaussian_filter(alb[..., 2] * uv_f, sigma=9.0) / den
    local_cool = smoothstep(-0.08, 0.22, local_b - local_r)

    # Gold/brown harness exclusion (hue 15-65 deg when NOT embedded in a cool cosmic galaxy)
    is_warm_gold = smoothstep(42.0, 18.0, hue_dist(h, 36.0)) * smoothstep(0.18, 0.40, s)
    harness_suppress = np.clip(1.0 - is_warm_gold * (1.0 - 0.85 * local_cool), 0.0, 1.0)
    # Also suppress contiguous low-saturation brown strap shadows
    is_brown_strap = smoothstep(50.0, 20.0, hue_dist(h, 28.0)) * (1.0 - smoothstep(0.55, 0.78, lum)) * (1.0 - local_cool)
    harness_suppress *= np.clip(1.0 - 0.98 * is_brown_strap, 0.0, 1.0)
    # Slight metallic dampening (gold rings/buckles keep pure PBR specular)
    harness_suppress *= 1.0 - 0.65 * smoothstep(0.45, 0.78, metal)

    # 1. Astral cyan luminous fin crests, energy streaks & cheek glow
    cyan_hue = smoothstep(46.0, 14.0, hue_dist(h, 204.0))
    cyan_lum = smoothstep(0.36, 0.66, lum) * smoothstep(0.24, 0.58, s)
    cyan_hp = smoothstep(0.05, 0.20, highpass(lum, sigma=5.0))
    cyan_mask = cyan_hue * (0.66 * cyan_lum + 0.34 * cyan_lum * ridge + 0.38 * cyan_hp * smoothstep(0.28, 0.52, lum))
    cyan_peak = cyan_hue * smoothstep(0.56, 0.82, v) * smoothstep(0.32, 0.66, alb[..., 1])
    cyan_mask = np.clip(np.maximum(cyan_mask, cyan_peak * 1.15), 0.0, 1.0)

    # 2. Royal amethyst / magenta nebula swirls & luminous fin ribbons
    amethyst_hue = smoothstep(52.0, 16.0, hue_dist(h, 294.0))
    magenta_red_bias = smoothstep(0.04, 0.24, alb[..., 0] - alb[..., 1] * 0.56)
    amethyst_mask = (
        amethyst_hue
        * magenta_red_bias
        * smoothstep(0.24, 0.56, lum)
        * smoothstep(0.24, 0.54, s)
        * (0.78 + 0.48 * ridge)
    )
    galaxy_core = (
        local_cool
        * smoothstep(0.52, 0.82, lum)
        * smoothstep(0.44, 0.78, alb[..., 0])
        * smoothstep(0.16, 0.50, alb[..., 0] - alb[..., 1] * 0.35 + (alb[..., 2] - alb[..., 1]) * 0.4)
    )
    amethyst_mask = np.clip(np.maximum(amethyst_mask * 1.15, galaxy_core * 1.25), 0.0, 1.0)

    # 3. Crisp cosmic star specks on the dark indigo skin (high-pass pinpoint sparks)
    hp_fine = highpass(lum, sigma=2.2)
    star_specks = (
        smoothstep(0.14, 0.30, hp_fine)
        * smoothstep(0.28, 0.58, lum)
        * local_cool
        * (1.0 - smoothstep(0.32, 0.62, alb[..., 0] - alb[..., 2]))
    )

    cyan_energy = np.clip(cyan_mask + star_specks * 0.92, 0.0, 1.0) * harness_suppress
    amethyst_energy = np.clip(amethyst_mask + galaxy_core * 0.55, 0.0, 1.0) * harness_suppress

    total = np.clip(np.maximum(cyan_energy, amethyst_energy) + 0.20 * np.minimum(cyan_energy, amethyst_energy), 0.0, 1.0)
    total = smoothstep(0.22, 0.90, total) ** 1.12

    denom = np.maximum(cyan_energy + amethyst_energy, 1e-5)
    w_cyan = np.clip(cyan_energy / denom, 0.0, 1.0)
    w_cyan = np.where(galaxy_core > 0.26, np.minimum(w_cyan, 0.16), w_cyan)

    total *= smoothstep(0.12, 0.26, v)

    core = blend_with_painterly_detail(
        alb=alb,
        intensity=total,
        weight_primary=w_cyan,
        col_primary=spec.primary_rgb,
        col_secondary=spec.secondary_rgb,
        hot_core_thresh=0.82,
        albedo_mix=0.22,
    )
    spark_lift = np.clip(np.maximum(star_specks, galaxy_core * 0.70) * harness_suppress, 0.0, 1.0)[..., None]
    core = np.clip(core + spark_lift * 0.24, 0.0, 1.0)
    return add_micro_bloom(core, uv_mask, sigma=2.6, strength=0.20)


def build_cosmic_macaw_emissive(
    spec: MountSpec,
    alb: np.ndarray,
    met: np.ndarray,
    nrm: np.ndarray,
    uv_mask: np.ndarray | None,
) -> np.ndarray:
    """
    Cosmic Macaw:
    - Electric sapphire-cyan eye-socket jewel, sparkling star specks & translucent wingtips
    - Crisp luminous golden eye irises + solar coral-gold iridescent feather crest accents
    - Clean suppression of matte blue body feathers and metallic/bronze beak armor trim
    """
    h, s, v = rgb_to_hsv_np(alb)
    lum = luminance(alb)
    ridge = normal_ridge_strength(nrm)
    metal = met[..., 0]

    uv_f = uv_mask.astype(np.float32) if uv_mask is not None else np.ones(lum.shape, dtype=np.float32)
    den = np.maximum(gaussian_filter(uv_f, sigma=10.0), 1e-4)
    local_b = gaussian_filter(alb[..., 2] * uv_f, sigma=10.0) / den
    local_r = gaussian_filter(alb[..., 0] * uv_f, sigma=10.0) / den
    local_blue = smoothstep(-0.02, 0.16, local_b - local_r)

    # Suppress matte/metallic antique gold/bronze beak & harness trim (keep bright circular eyes!)
    is_gold_hue = smoothstep(46.0, 14.0, hue_dist(h, 42.0)) * smoothstep(0.14, 0.34, s)
    armor_gold = is_gold_hue * (1.0 - smoothstep(0.76, 0.88, lum))
    metal_suppress = np.clip((1.0 - 0.96 * armor_gold) * (1.0 - 0.92 * smoothstep(0.12, 0.36, metal)), 0.0, 1.0)

    # 1. Sapphire-cyan eye gem & bright aqua/ice-blue translucent wing/tail feather crests
    cyan_hue = smoothstep(42.0, 12.0, hue_dist(h, 198.0))
    cyan_gem = cyan_hue * smoothstep(0.56, 0.82, v) * smoothstep(0.48, 0.82, alb[..., 1])

    hp_broad = highpass(lum, sigma=7.0)
    hp_fine = highpass(lum, sigma=2.2)
    feather_tips = (
        smoothstep(48.0, 18.0, hue_dist(h, 210.0))
        * smoothstep(0.41, 0.65, lum)
        * np.clip(0.52 + 0.60 * ridge + 0.82 * hp_broad + 0.52 * hp_fine, 0.0, 1.35)
    )
    aqua_ribbons = (
        smoothstep(38.0, 12.0, hue_dist(h, 200.0))
        * smoothstep(0.37, 0.59, lum)
        * smoothstep(0.34, 0.64, s)
    )
    star_specks = smoothstep(0.10, 0.24, hp_fine) * smoothstep(0.40, 0.64, lum) * local_blue

    cyan_energy = np.clip(
        np.maximum.reduce([cyan_gem * 1.35, feather_tips * 0.94, aqua_ribbons * 1.02, star_specks * 0.92]),
        0.0,
        1.0,
    )

    # 2. Solar coral-gold accents:
    #    (a) Luminous yellow/gold eye irises surrounded by blue plumage
    eye_iris = (
        smoothstep(46.0, 14.0, hue_dist(h, 48.0))
        * smoothstep(0.74, 0.88, lum)
        * smoothstep(0.08, 0.30, s)
        * local_blue
        * (1.0 - smoothstep(0.18, 0.38, metal))
    )
    #    (b) Razor-sharp coral-gold crest tips & iridescent purple-blue feather barb ridges
    coral_rim = (
        smoothstep(0.44, 0.68, lum)
        * smoothstep(0.28, 0.72, ridge)
        * smoothstep(0.03, 0.14, hp_fine + 0.45 * hp_broad)
        * smoothstep(38.0, 12.0, hue_dist(h, 224.0))
    )
    lavender_shimmer = (
        smoothstep(34.0, 12.0, hue_dist(h, 236.0))
        * smoothstep(0.40, 0.64, lum)
        * smoothstep(0.18, 0.46, s)
        * (0.58 + 0.65 * ridge)
    )
    coral_energy = np.clip(
        np.maximum.reduce([eye_iris * 1.45, coral_rim * 1.15, lavender_shimmer * 1.18]),
        0.0,
        1.0,
    )

    cyan_energy *= metal_suppress
    coral_energy *= metal_suppress
    coral_energy = np.maximum(coral_energy, eye_iris * 1.25)

    total = np.clip(np.maximum(cyan_energy, coral_energy) + 0.18 * np.minimum(cyan_energy, coral_energy), 0.0, 1.0)
    total = smoothstep(0.32, 0.88, total) ** 1.10
    total *= smoothstep(0.22, 0.36, v)

    denom = np.maximum(cyan_energy + coral_energy, 1e-5)
    w_cyan = np.clip(cyan_energy / denom, 0.0, 1.0)
    # Push iridescent violet/ridge crests and eye irises visibly into solar coral-gold
    w_cyan = np.where(lavender_shimmer > 0.38, np.minimum(w_cyan, 0.25), w_cyan)
    w_cyan = np.where(coral_rim > 0.55, np.minimum(w_cyan, 0.32), w_cyan)
    w_cyan = np.where(eye_iris > 0.28, np.minimum(w_cyan, 0.05), w_cyan)

    core = blend_with_painterly_detail(
        alb=alb,
        intensity=total,
        weight_primary=w_cyan,
        col_primary=spec.primary_rgb,
        col_secondary=spec.secondary_rgb,
        hot_core_thresh=0.84,
        albedo_mix=0.14,
    )
    gem_lift = np.clip(cyan_gem * metal_suppress, 0.0, 1.0)[..., None] * np.array([0.45, 0.88, 1.0], dtype=np.float32)
    core = np.clip(core + gem_lift * 0.36, 0.0, 1.0)
    return add_micro_bloom(core, uv_mask, sigma=2.5, strength=0.20)


def build_solar_comet_emissive(
    spec: MountSpec,
    alb: np.ndarray,
    met: np.ndarray,
    nrm: np.ndarray,
    uv_mask: np.ndarray | None,
) -> np.ndarray:
    """
    Solar Comet Steed:
    - Clean PBR metallic suppression kills gunmetal/bronze armor plates completely
    - Incandescent white-peach crystals & flame cores blaze solar amber-orange
    - Sculpted flame tendrils & ridge crests grade richly into crimson-gold embers
    """
    h, s, v = rgb_to_hsv_np(alb)
    lum = luminance(alb)
    ridge = normal_ridge_strength(nrm)
    metal = met[..., 0]
    smooth = met[..., 3]

    non_metal = 1.0 - smoothstep(0.08, 0.24, metal)

    fire_hue = np.maximum(
        smoothstep(34.0, 12.0, hue_dist(h, 16.0)),
        smoothstep(20.0, 6.0, hue_dist(h, 355.0)),
    )
    warm_sat = smoothstep(0.24, 0.56, s)
    red_lead = smoothstep(0.16, 0.46, alb[..., 0] - alb[..., 2])

    # 1. Molten armor crystals (non-metallic, very bright peach/white, glossy)
    crystal_core = (
        non_metal
        * smoothstep(0.60, 0.80, lum)
        * smoothstep(0.72, 0.96, alb[..., 0])
        * smoothstep(0.46, 0.78, smooth)
    )

    # 2. Bright amber flame crests & hot inner ribbons
    hp_flame = highpass(lum, sigma=5.0)
    hp_fine = highpass(lum, sigma=1.8)
    flame_amber = (
        non_metal
        * fire_hue
        * red_lead
        * warm_sat
        * smoothstep(0.50, 0.78, lum)
        * (0.58 + 0.50 * ridge + 0.55 * smoothstep(0.04, 0.18, hp_flame))
    )
    flame_tongue = (
        non_metal
        * fire_hue
        * red_lead
        * smoothstep(0.38, 0.62, lum)
        * smoothstep(0.10, 0.26, hp_flame + 0.65 * hp_fine)
        * (0.70 + 0.45 * ridge)
    )

    # 3. Incandescent crimson-gold deep ember veins along lower flame folds
    crimson_ember = (
        non_metal
        * fire_hue
        * red_lead
        * smoothstep(0.58, 0.88, s)
        * smoothstep(0.32, 0.54, lum)
        * smoothstep(0.24, 0.62, ridge + 1.8 * hp_fine)
    )

    amber_energy = np.clip(np.maximum.reduce([crystal_core * 1.32, flame_amber * 1.10, flame_tongue * 0.92]), 0.0, 1.0)
    crimson_energy = np.clip(crimson_ember * 0.98 + np.clip(flame_amber * 0.52, 0.0, 1.0), 0.0, 1.0)

    total = np.clip(np.maximum(amber_energy, crimson_energy) + 0.14 * np.minimum(amber_energy, crimson_energy), 0.0, 1.0)
    total = smoothstep(0.38, 0.94, total) ** 1.18

    # Rich fiery gradient: crimson-gold embers -> solar amber-orange crests -> white-gold crystals
    w_amber = np.clip(smoothstep(0.48, 0.76, lum) * 0.90 + crystal_core * 0.80, 0.0, 1.0)
    w_amber = np.where(amber_energy < crimson_energy * 0.75, w_amber * 0.25, w_amber)

    core = blend_with_painterly_detail(
        alb=alb,
        intensity=total,
        weight_primary=w_amber,
        col_primary=spec.primary_rgb,
        col_secondary=spec.secondary_rgb,
        hot_core_thresh=0.84,
        albedo_mix=0.20,
    )
    hot_crystal = np.clip(crystal_core, 0.0, 1.0)[..., None] * np.array([1.0, 0.82, 0.48], dtype=np.float32)
    core = np.clip(core + hot_crystal * 0.26, 0.0, 1.0)
    return add_micro_bloom(core, uv_mask, sigma=2.5, strength=0.18)


BUILDERS = {
    "mount_astral_siren_leviathan": build_astral_siren_emissive,
    "mount_cosmic_macaw": build_cosmic_macaw_emissive,
    "mount_solar_comet_steed": build_solar_comet_emissive,
}


def collect_existing_guids(exclude_paths: Set[Path]) -> Set[str]:
    guids: Set[str] = set()
    for path_str in glob.glob(str(ASSETS_ROOT / "**" / "*.meta"), recursive=True):
        p = Path(path_str)
        if p.resolve() in exclude_paths:
            continue
        try:
            head = p.read_text(encoding="utf-8", errors="ignore")[:300]
        except OSError:
            continue
        m = re.search(r"(?m)^guid:\s*([0-9a-f]{32})\s*$", head)
        if m:
            guids.add(m.group(1))
    return guids


def deterministic_unique_guid(seed: str, used: Set[str]) -> str:
    nonce = 0
    while True:
        digest = hashlib.sha256(f"{seed}:{nonce}".encode("utf-8")).hexdigest()[:32]
        if digest not in used:
            used.add(digest)
            return digest
        nonce += 1


def write_emissive_meta(meta_path: Path, guid: str, sprite_id: str) -> None:
    template = REF_META_PATH.read_text(encoding="utf-8").replace("\r\n", "\n")
    out, n1 = re.subn(r"(?m)^guid:\s*[0-9a-f]{32}\s*$", f"guid: {guid}", template, count=1)
    out, n2 = re.subn(r"(?m)^(\s*spriteID:\s*)[0-9a-f]{32}\s*$", rf"\g<1>{sprite_id}", out, count=1)
    if n1 != 1 or n2 != 1:
        raise RuntimeError(f"Failed to patch meta template cleanly (n1={n1}, n2={n2})")
    meta_path.write_text(out, encoding="utf-8", newline="\n")


def patch_material_yaml(mat_path: Path, emissive_guid: str, hdr: Tuple[float, float, float]) -> None:
    original = mat_path.read_text(encoding="utf-8").replace("\r\n", "\n")

    def extract_tex_line(prop: str) -> str:
        m = re.search(rf"(?m)^    - {prop}:\n        m_Texture: [^\n]+$", original)
        return m.group(0) if m else ""

    before_maps = {p: extract_tex_line(p) for p in ("_BaseMap", "_BumpMap", "_MainTex", "_MetallicGlossMap")}

    text = original
    # 1. Ensure _EMISSION is present in m_ValidKeywords right before _METALLICSPECGLOSSMAP
    kw_match = re.search(r"(?m)^  m_ValidKeywords:\n((?:  - [A-Z0-9_]+\n)+)", text)
    if not kw_match:
        raise RuntimeError(f"Could not find m_ValidKeywords block in {mat_path}")
    kws = re.findall(r"(?m)^  - ([A-Z0-9_]+)$", kw_match.group(1))
    if "_EMISSION" not in kws:
        kws.append("_EMISSION")
    kws_sorted = sorted(set(kws))
    new_kw_block = "  m_ValidKeywords:\n" + "".join(f"  - {k}\n" for k in kws_sorted)
    text = text[: kw_match.start()] + new_kw_block + text[kw_match.end() :]

    # 2. Wire _EmissionMap GUID
    text, n_map = re.subn(
        r"(?m)^(    - _EmissionMap:\n        m_Texture: ).*$",
        rf"\g<1>{{fileID: 2800000, guid: {emissive_guid}, type: 3}}",
        text,
        count=1,
    )
    if n_map != 1:
        raise RuntimeError(f"Failed to patch _EmissionMap in {mat_path}")

    # 3. Set HDR _EmissionColor
    r, g, b = hdr
    text, n_col = re.subn(
        r"(?m)^(    - _EmissionColor: ).*$",
        rf"\g<1>{{r: {r:.2f}, g: {g:.2f}, b: {b:.2f}, a: 1}}",
        text,
        count=1,
    )
    if n_col != 1:
        raise RuntimeError(f"Failed to patch _EmissionColor in {mat_path}")

    # Guard: ensure base PBR maps are completely untouched
    for prop, old_line in before_maps.items():
        m = re.search(rf"(?m)^    - {prop}:\n        m_Texture: [^\n]+$", text)
        new_line = m.group(0) if m else ""
        if new_line != old_line:
            raise RuntimeError(f"Refusing to modify {prop} in {mat_path}")

    mat_path.write_text(text, encoding="utf-8", newline="\n")


def load_font(size: int) -> ImageFont.FreeTypeFont | ImageFont.ImageFont:
    for candidate in (
        "/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf",
        "/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf",
    ):
        if os.path.exists(candidate):
            return ImageFont.truetype(candidate, size)
    return ImageFont.load_default()


def render_qa_sheet(rows_data: list[dict], out_path: Path) -> None:
    tile = 512
    gap = 16
    label_h = 46
    header_h = 92
    cols = 4
    w = gap + cols * (tile + gap)
    h = header_h + len(rows_data) * (label_h + tile + gap) + gap

    canvas = Image.new("RGB", (w, h), (13, 17, 24))
    draw = ImageDraw.Draw(canvas)
    f_title = load_font(26)
    f_hdr = load_font(18)
    f_row = load_font(18)
    f_sub = load_font(14)

    draw.text((gap, 16), "Mount Emissive PBR Generation — QA Sheet (UV-Masked + HDR ACES Preview)", fill=(230, 238, 250), font=f_title)
    col_titles = [
        "1. Albedo (1024 RGB)",
        "2. Metallic (R) | Smoothness (A)",
        "3. Generated Emissive (RGB)",
        "4. Albedo + HDR Emissive Composite",
    ]
    for c, ct in enumerate(col_titles):
        x = gap + c * (tile + gap)
        draw.text((x + 6, header_h - 30), ct, fill=(158, 180, 210), font=f_hdr)

    for r, row in enumerate(rows_data):
        y_top = header_h + r * (label_h + tile + gap)
        spec: MountSpec = row["spec"]

        # Row title bar
        draw.rectangle([gap, y_top + 6, w - gap, y_top + label_h - 2], fill=(22, 29, 41), outline=(45, 58, 78))
        info = (
            f"{spec.display_name} ({spec.mount_id})   |   "
            f"cov(>10): {row['cov10']:.1f}%  cov(>30): {row['cov30']:.1f}%  uv-cov: {row['uv_cov10']:.1f}%  "
            f"max: {row['max_rgb']}   |   HDR: ({spec.hdr_emission[0]:.2f}, {spec.hdr_emission[1]:.2f}, {spec.hdr_emission[2]:.2f})"
        )
        draw.text((gap + 12, y_top + 14), info, fill=(235, 240, 248), font=f_row)

        # Palette swatches on the right
        sx = w - gap - 68
        for col in (spec.primary_rgb, spec.secondary_rgb):
            rgb255 = tuple(int(round(v * 255)) for v in col)
            draw.rectangle([sx, y_top + 12, sx + 24, y_top + 36], fill=rgb255, outline=(220, 228, 240))
            sx += 30

        # Panel 2 split view: left half metallic (R), right half smoothness (A)
        met = row["met"]
        met_vis = np.zeros((SIZE, SIZE, 3), dtype=np.uint8)
        met_r = np.clip(met[..., 0] * 255.0, 0, 255).astype(np.uint8)
        met_a = np.clip(met[..., 3] * 255.0, 0, 255).astype(np.uint8)
        met_vis[:, : SIZE // 2] = np.stack([met_r[:, : SIZE // 2]] * 3, axis=-1)
        # Tint smoothness slightly cool cyan-gray for quick visual separation
        sm_half = met_a[:, SIZE // 2 :]
        met_vis[:, SIZE // 2 :, 0] = (sm_half * 0.72).astype(np.uint8)
        met_vis[:, SIZE // 2 :, 1] = (sm_half * 0.90).astype(np.uint8)
        met_vis[:, SIZE // 2 :, 2] = sm_half

        # Panel 4 HDR ACES composite simulating Unity URP lit+emission
        alb_lin = srgb_to_linear(row["alb"])
        em_lin = srgb_to_linear(row["em"])
        hdr_vec = np.array(spec.hdr_emission, dtype=np.float32).reshape(1, 1, 3)
        # Dim base albedo moderately (0.48) so emissive glow reads like in-game cosmic night/rim lighting
        comp_lin = alb_lin * 0.48 + em_lin * hdr_vec
        comp_u8 = np.clip(linear_to_srgb(aces_tonemap(comp_lin)) * 255.0, 0, 255).astype(np.uint8)

        panels = [
            np.clip(row["alb"] * 255.0, 0, 255).astype(np.uint8),
            met_vis,
            np.clip(row["em"] * 255.0, 0, 255).astype(np.uint8),
            comp_u8,
        ]
        y_img = y_top + label_h
        for c, arr in enumerate(panels):
            x = gap + c * (tile + gap)
            im_tile = Image.fromarray(arr, mode="RGB").resize((tile, tile), Image.LANCZOS)
            canvas.paste(im_tile, (x, y_img))
            draw.rectangle([x, y_img, x + tile - 1, y_img + tile - 1], outline=(58, 72, 95))
            if c == 1:
                draw.line([x + tile // 2, y_img, x + tile // 2, y_img + tile], fill=(255, 200, 90), width=2)
                draw.text((x + 8, y_img + 8), "MET", fill=(255, 220, 120), font=f_sub)
                draw.text((x + tile // 2 + 8, y_img + 8), "SMOOTH", fill=(140, 230, 255), font=f_sub)

    out_path.parent.mkdir(parents=True, exist_ok=True)
    canvas.save(out_path, optimize=True)


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument(
        "--qa-out",
        type=Path,
        default=Path(
            "/home/antigravity/.gemini/jetski/brain/v1/default/jetski_remote_agents_3p_devbox/"
            "983b108c-e908-451b-a069-fa2ba65ec636/mount_3_emissive_qa.png"
        ),
        help="Output path for the 3-row QA composite sheet.",
    )
    args = parser.parse_args()

    mount_ids = [s.mount_id for s in SPECS]
    uv_masks = extract_uv_masks_with_blender(mount_ids, size=SIZE)
    if len(uv_masks) == len(SPECS):
        print(f"[INFO] Extracted exact FBX UV island masks for all {len(uv_masks)} mounts via Blender.")
    else:
        print(f"[WARN] Extracted {len(uv_masks)}/{len(SPECS)} UV masks; proceeding with available masks.")

    target_metas = {(TEX_DIR / f"{s.mount_id}_emissive.png.meta").resolve() for s in SPECS}
    used_guids = collect_existing_guids(exclude_paths=target_metas)
    print(f"[INFO] Indexed {len(used_guids)} existing asset GUIDs under Game/Assets/.")

    rows_data = []
    for spec in SPECS:
        mid = spec.mount_id
        alb_path = TEX_DIR / f"{mid}_albedo.png"
        met_path = TEX_DIR / f"{mid}_metallic.png"
        nrm_path = TEX_DIR / f"{mid}_normal.png"
        em_path = TEX_DIR / f"{mid}_emissive.png"
        em_meta_path = TEX_DIR / f"{mid}_emissive.png.meta"
        mat_path = MAT_DIR / f"Mat_{mid}.mat"

        alb = np.asarray(Image.open(alb_path).convert("RGB"), dtype=np.float32) / 255.0
        met = np.asarray(Image.open(met_path).convert("RGBA"), dtype=np.float32) / 255.0
        nrm = np.asarray(Image.open(nrm_path).convert("RGB"), dtype=np.float32) / 255.0
        assert alb.shape == (SIZE, SIZE, 3), f"Unexpected albedo shape {alb.shape}"
        assert met.shape == (SIZE, SIZE, 4), f"Unexpected metallic shape {met.shape}"
        assert nrm.shape == (SIZE, SIZE, 3), f"Unexpected normal shape {nrm.shape}"

        uv_mask = uv_masks.get(mid)
        em_raw = BUILDERS[mid](spec, alb, met, nrm, uv_mask)
        em_final = apply_uv_mask_and_dilate(em_raw, uv_mask, pad_px=PAD_PX)

        em_u8 = np.clip(np.round(em_final * 255.0), 0, 255).astype(np.uint8)
        Image.fromarray(em_u8, mode="RGB").save(em_path, optimize=True)

        # Reuse GUID if meta already exists (idempotent), else mint deterministic unique GUID
        if em_meta_path.exists():
            txt = em_meta_path.read_text(encoding="utf-8")
            m = re.search(r"(?m)^guid:\s*([0-9a-f]{32})\s*$", txt)
            guid = m.group(1) if m else deterministic_unique_guid(f"mount_emissive:{mid}:guid", used_guids)
            if guid in used_guids:
                guid = deterministic_unique_guid(f"mount_emissive:{mid}:guid", used_guids)
            used_guids.add(guid)
        else:
            guid = deterministic_unique_guid(f"mount_emissive:{mid}:guid", used_guids)
        sprite_id = hashlib.sha256(f"mount_emissive:{mid}:spriteID".encode("utf-8")).hexdigest()[:32]
        write_emissive_meta(em_meta_path, guid=guid, sprite_id=sprite_id)
        patch_material_yaml(mat_path, emissive_guid=guid, hdr=spec.hdr_emission)

        lum_u8 = em_u8.mean(axis=2)
        cov10 = float(100.0 * (lum_u8 > 10).mean())
        cov30 = float(100.0 * (lum_u8 > 30).mean())
        cov80 = float(100.0 * (lum_u8 > 80).mean())
        uv_cov10 = float(100.0 * (lum_u8[uv_mask] > 10).mean()) if uv_mask is not None else cov10
        max_rgb = [int(v) for v in em_u8.max(axis=(0, 1))]
        mean_rgb = [round(float(v), 1) for v in em_u8.mean(axis=(0, 1))]
        print(
            f"[OK] {mid}: guid={guid} cov(>10)={cov10:.2f}% cov(>30)={cov30:.2f}% "
            f"cov(>80)={cov80:.2f}% uv_cov(>10)={uv_cov10:.2f}% mean={mean_rgb} max={max_rgb}"
        )

        rows_data.append(
            {
                "spec": spec,
                "alb": alb,
                "met": met,
                "em": em_u8.astype(np.float32) / 255.0,
                "cov10": cov10,
                "cov30": cov30,
                "uv_cov10": uv_cov10,
                "max_rgb": max_rgb,
            }
        )

    render_qa_sheet(rows_data, args.qa_out)
    print(f"[QA] Saved composite sheet -> {args.qa_out}")


if __name__ == "__main__":
    main()
