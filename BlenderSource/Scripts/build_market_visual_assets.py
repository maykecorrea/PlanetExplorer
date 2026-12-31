#!/usr/bin/env python3
"""
Build the 15 bespoke AAA raster PNG assets + Unity Sprite .meta files under
Game/Assets/Resources/Textures/UI/Market/ from the generated high-res source JPGs.

Does NOT touch Market.meta, the original 4 PR #67 icons, or any SDF icon owned
by gmv2-icons-sdf.

Outputs (15 PNG + 15 .meta):
  1.  bg_market_grand_bazaar.png             (1376x768 RGB,  max 2048, alphaIsTransparency=0)
  2.  bg_market_featured_banner.png          (1024x320 RGB,  max 1024, alphaIsTransparency=0)
  3.  frame_market_shell_9s.png              (1376x768 RGBA, max 2048, 9-slice spriteBorder)
  4.  frame_market_card_9s.png               (768x512  RGBA, max 1024, 9-slice spriteBorder)
  5.  frame_market_tab_active_9s.png         (640x192  RGBA, max 1024, 9-slice spriteBorder)
  6.  halo_market_showcase_pedestal.png      (512x512  RGBA, max 512)
  7.  emblem_market_rank_tier_1_bronze.png   (256x256  RGBA, max 256)
  8.  emblem_market_rank_tier_2_silver.png   (256x256  RGBA, max 256)
  9.  emblem_market_rank_tier_3_gold.png     (256x256  RGBA, max 256)
  10. emblem_market_rank_tier_4_platinum.png (256x256  RGBA, max 256)
  11. emblem_market_rank_tier_5_sovereign.png(256x256  RGBA, max 256)
  12. emblem_market_deal_flame.png           (128x128  RGBA, max 128)
  13. icon_market_sovereign_coin.png         (128x128  RGBA, max 128)
  14. icon_market_mission_medal.png          (128x128  RGBA, max 128)
  15. illus_market_empty_vault.png           (256x256  RGBA, max 256)

Plus composite QA contact sheet:
  <ArtifactDir>/market_master_assets_qa.png
"""

from __future__ import annotations

import argparse
import hashlib
import math
import re
from pathlib import Path
from typing import Callable

import numpy as np
from PIL import Image, ImageDraw, ImageFont
from scipy import ndimage

REPO_ROOT = Path(__file__).resolve().parents[2]
ASSETS_DIR = REPO_ROOT / "Game" / "Assets"
OUT_DIR = ASSETS_DIR / "Resources" / "Textures" / "UI" / "Market"

DEFAULT_ARTIFACT_DIR = Path(
    "/home/antigravity/.gemini/jetski/brain/v1/default/jetski_remote_agents_3p_devbox/983b108c-e908-451b-a069-fa2ba65ec636"
)

SOURCE_FILES = {
    "bg": "market_bg_grand_bazaar_1798717622567.jpg",
    "banner": "market_banner_featured_bg_1798717646043.jpg",
    "shell": "market_frame_shell_gold_1798717608145.jpg",
    "card": "market_frame_card_ornate_1798717609229.jpg",
    "tab": "market_frame_tab_active_1798717644976.jpg",
    "halo": "market_frame_showcase_pedestal_1798717610269.jpg",
    "crest": "market_rank_emblem_crest_1798717610998.jpg",
    "flame": "market_deal_badge_flame_1798717613909.jpg",
    "coin": "market_icon_sovereign_coin_1798717646925.jpg",
    "medal": "market_icon_trophy_mission_1798717644526.jpg",
    "chest": "market_empty_vault_art_1798717646862.jpg",
}

GUID_RE = re.compile(r"^guid:\s*([0-9a-f]{32})\s*$", re.MULTILINE)


# ---------------------------------------------------------------------------
# Color, Alpha, Flood-Fill, and Premultiplied-Alpha Helpers
# ---------------------------------------------------------------------------


def load_rgb_f32(path: Path) -> np.ndarray:
    return np.asarray(Image.open(path).convert("RGB"), dtype=np.float32)


def luminance(rgb: np.ndarray) -> np.ndarray:
    return 0.299 * rgb[..., 0] + 0.587 * rgb[..., 1] + 0.114 * rgb[..., 2]


def warm_neutralize_obsidian(rgb: np.ndarray, warmth: float = 0.0) -> np.ndarray:
    """
    Eliminate any cool steel/blue cast (where B > R) so dark obsidian metal
    harmonizes strictly with neutral obsidian / champagne gold (zero blue cast).
    Gold highlights (R > G > B) are left untouched.
    """
    out = rgb.copy()
    r = out[..., 0]
    g = out[..., 1]
    b = out[..., 2]
    excess = np.maximum(0.0, b - r)
    if np.any(excess > 0):
        out[..., 2] = np.minimum(b, r)
        # Subtle luma compensation on pixels pulled down from blue cast
        out[..., 1] = np.clip(g - excess * 0.22, 0.0, 255.0)
        out[..., 0] = np.clip(r + excess * 0.08, 0.0, 255.0)
    if warmth > 0.0:
        # Gentle bronze-neutral warmth on low-saturation dark gunmetal only
        mx = out.max(axis=-1)
        mn = out.min(axis=-1)
        sat = np.where(mx > 1.0, (mx - mn) / np.maximum(mx, 1.0), 0.0)
        lum = luminance(out)
        w = warmth * np.clip(1.0 - sat * 2.5, 0.0, 1.0) * np.clip(lum / 28.0, 0.0, 1.0)
        out[..., 0] = np.clip(out[..., 0] + w * 4.5, 0.0, 255.0)
        out[..., 1] = np.clip(out[..., 1] + w * 2.2, 0.0, 255.0)
        out[..., 2] = np.clip(out[..., 2] - w * 1.5, 0.0, 255.0)
    return out


def border_connected_bg_mask(
    rgb: np.ndarray,
    max_ch_thresh: float = 16.0,
    also_center: bool = False,
    remove_interior_holes_max_ch: float | None = None,
    interior_hole_min_area: int = 80,
    interior_hole_max_area: int = 4000,
    protect_warm_dust: bool = False,
) -> np.ndarray:
    """
    Build a binary background mask using border-seeded connected components so
    dark obsidian interior surfaces (shields, chests, plates, medals) stay
    100% opaque.

    Optionally also removes center-connected interior regions (for hollow frames)
    and small pure-black filigree cutouts.
    """
    h, w, _ = rgb.shape
    max_ch = rgb.max(axis=-1)
    candidate = max_ch <= max_ch_thresh
    if protect_warm_dust:
        # Never swallow warm glowing dust pixels into hard transparent background
        warmth = rgb[..., 0] - rgb[..., 2]
        candidate = candidate & (warmth <= 5.0)

    # 4-connectivity avoids leaking diagonally across 1px gold rims
    struct = np.array([[0, 1, 0], [1, 1, 1], [0, 1, 0]], dtype=bool)
    lbl, num = ndimage.label(candidate, structure=struct)

    border_labels = set(
        np.unique(
            np.concatenate([lbl[0, :], lbl[-1, :], lbl[:, 0], lbl[:, -1]])
        ).tolist()
    )
    border_labels.discard(0)

    keep_bg_labels = set(border_labels)
    if also_center:
        cy, cx = h // 2, w // 2
        patch = lbl[max(0, cy - 8) : min(h, cy + 9), max(0, cx - 8) : min(w, cx + 9)]
        for v in np.unique(patch).tolist():
            if v != 0:
                keep_bg_labels.add(v)

    bg_mask = np.isin(lbl, list(keep_bg_labels)) if keep_bg_labels else np.zeros((h, w), dtype=bool)

    if remove_interior_holes_max_ch is not None and num > 0:
        hole_cand = max_ch <= remove_interior_holes_max_ch
        h_lbl, h_num = ndimage.label(hole_cand, structure=struct)
        if h_num > 0:
            counts = np.bincount(h_lbl.ravel())
            # Exclude border-touched (already handled) and huge areas unless center
            small_ids = np.where(
                (counts >= interior_hole_min_area) & (counts <= interior_hole_max_area)
            )[0]
            small_ids = small_ids[small_ids != 0]
            if len(small_ids) > 0:
                bg_mask = bg_mask | np.isin(h_lbl, small_ids)

    return bg_mask


def feathered_alpha_and_defringe(
    rgb: np.ndarray,
    bg_mask: np.ndarray,
    edge_px: float = 2.6,
    lo_ch: float = 6.0,
    hi_ch: float = 52.0,
    blur_sigma: float = 0.65,
    defringe_floor: float = 0.22,
) -> np.ndarray:
    """
    Convert a hard border-seeded background mask into a silky anti-aliased RGBA
    array with RGB defringing (un-premultiplied from black) along the silhouette
    edge so zero dark halo appears on any background.
    """
    max_ch = rgb.max(axis=-1)
    fg_mask = ~bg_mask

    # Distance from background into foreground (0 inside bg, >0 inside fg)
    dist_fg = ndimage.distance_transform_edt(fg_mask)
    # Distance from foreground into background (0 inside fg, >0 inside bg)
    dist_bg = ndimage.distance_transform_edt(bg_mask)

    # Hard solid interior beyond edge_px stays 100% opaque (1.0)
    solid_alpha = np.ones_like(max_ch, dtype=np.float32)

    # Within the foreground transition band near bg, blend luma-ramp alpha so
    # black-mixed JPEG edge pixels become smoothly semi-transparent
    in_edge_fg = fg_mask & (dist_fg <= edge_px)
    luma_a = np.clip((max_ch - lo_ch) / max(1.0, hi_ch - lo_ch), 0.0, 1.0)
    # Ramp smoothly from luma_a right at boundary (dist=1) toward 1.0 at edge_px
    t = np.clip((dist_fg - 0.85) / max(0.5, edge_px - 0.85), 0.0, 1.0)
    t_smooth = t * t * (3.0 - 2.0 * t)
    edge_a = np.maximum(luma_a, t_smooth)
    solid_alpha[in_edge_fg] = edge_a[in_edge_fg]

    # Outside mask is strictly transparent (0.0) except tiny sub-pixel AA right at dist_bg <= 1.2
    solid_alpha[bg_mask] = 0.0
    halo_bg = bg_mask & (dist_bg <= 1.5) & (max_ch > lo_ch + 2.0)
    if np.any(halo_bg):
        solid_alpha[halo_bg] = np.clip((max_ch[halo_bg] - lo_ch) / max(1.0, hi_ch - lo_ch), 0.0, 0.55)

    # Mild Gaussian soften on the outer rim band only (never blurs interior alpha=1)
    if blur_sigma > 0:
        smoothed = ndimage.gaussian_filter(solid_alpha, sigma=blur_sigma)
        rim = (dist_fg <= edge_px + 1.0) & (dist_bg <= 1.6)
        alpha = np.where(rim, smoothed, solid_alpha)
        alpha = np.where((dist_bg > 1.8) & bg_mask, 0.0, alpha)
        alpha = np.where((dist_fg > edge_px + 0.5) & fg_mask, 1.0, alpha)
    else:
        alpha = solid_alpha

    # Clean tiny alpha dust < 0.02
    alpha = np.where(alpha < 0.02, 0.0, np.clip(alpha, 0.0, 1.0))

    # Defringe semi-transparent boundary pixels against black
    out_rgb = rgb.copy()
    semi = (alpha > 0.02) & (alpha < 0.98) & (dist_fg <= edge_px + 1.5)
    if np.any(semi):
        denom = np.maximum(alpha[semi], defringe_floor)[:, None]
        out_rgb[semi] = np.clip(out_rgb[semi] / denom, 0.0, 255.0)

    out_rgb[alpha <= 0.0] = 0.0
    return np.dstack([out_rgb, alpha * 255.0]).astype(np.float32)


def resize_premultiplied_rgba(rgba_f32: np.ndarray, size: tuple[int, int]) -> Image.Image:
    """
    Downsample/resize RGBA in premultiplied-alpha float32 space via Lanczos
    to guarantee zero black fringe/halo, then un-premultiply and zero RGB where A==0.
    """
    w_out, h_out = size
    a = np.clip(rgba_f32[..., 3] / 255.0, 0.0, 1.0)
    rgb = np.clip(rgba_f32[..., :3], 0.0, 255.0)
    premul = rgb * a[..., None]

    # Resize each channel in float32 PIL 'F' mode using Lanczos
    chans = []
    for c in range(3):
        im_c = Image.fromarray(premul[..., c], mode="F").resize(
            (w_out, h_out), Image.Resampling.LANCZOS
        )
        chans.append(np.asarray(im_c, dtype=np.float32))
    im_a = Image.fromarray(a, mode="F").resize((w_out, h_out), Image.Resampling.LANCZOS)
    a_out = np.clip(np.asarray(im_a, dtype=np.float32), 0.0, 1.0)

    # Zero tiny float ringing
    a_out = np.where(a_out < 0.004, 0.0, a_out)
    out_rgb = np.zeros((h_out, w_out, 3), dtype=np.float32)
    nz = a_out > 0.0
    denom = np.maximum(a_out[nz], 0.02)[:, None]
    for c in range(3):
        out_rgb[..., c][nz] = np.clip(chans[c][nz] / denom[:, 0], 0.0, 255.0)

    out_rgb_u8 = warm_neutralize_obsidian(out_rgb, warmth=0.0)
    out_u8 = np.zeros((h_out, w_out, 4), dtype=np.uint8)
    out_u8[..., :3] = np.rint(np.clip(out_rgb_u8, 0.0, 255.0)).astype(np.uint8)
    out_u8[..., 3] = np.rint(np.clip(a_out * 255.0, 0.0, 255.0)).astype(np.uint8)
    out_u8[out_u8[..., 3] == 0, :3] = 0
    return Image.fromarray(out_u8, mode="RGBA")


def crop_tight_bbox(
    rgb: np.ndarray,
    lum_thresh: float = 14.0,
    pad: int = 2,
) -> tuple[np.ndarray, tuple[int, int, int, int]]:
    lum = luminance(rgb)
    ys, xs = np.where(lum > lum_thresh)
    h, w = lum.shape
    x0 = max(0, int(xs.min()) - pad)
    y0 = max(0, int(ys.min()) - pad)
    x1 = min(w, int(xs.max()) + 1 + pad)
    y1 = min(h, int(ys.max()) + 1 + pad)
    return rgb[y0:y1, x0:x1], (x0, y0, x1, y1)


def fit_rgba_square_padded(
    rgba_f32: np.ndarray,
    out_size: int,
    pad_frac: float = 0.06,
    alpha_bbox_thresh: float = 12.0,
) -> Image.Image:
    """
    Tightly crop around visible alpha bbox, center inside a square canvas with
    proportional breathing margin (pad_frac per side), and Lanczos-downsample
    in premultiplied RGBA space.
    """
    ys, xs = np.where(rgba_f32[..., 3] > alpha_bbox_thresh)
    x0, x1 = int(xs.min()), int(xs.max()) + 1
    y0, y1 = int(ys.min()), int(ys.max()) + 1
    cropped = rgba_f32[y0:y1, x0:x1]
    ch, cw = cropped.shape[:2]
    side = max(cw, ch)
    margin = int(round(side * pad_frac / max(0.2, 1.0 - 2.0 * pad_frac)))
    canvas_side = side + 2 * margin
    canvas = np.zeros((canvas_side, canvas_side, 4), dtype=np.float32)
    ox = (canvas_side - cw) // 2
    oy = (canvas_side - ch) // 2
    canvas[oy : oy + ch, ox : ox + cw] = cropped
    return resize_premultiplied_rgba(canvas, (out_size, out_size))


# ---------------------------------------------------------------------------
# Asset Builders (11 sources -> 15 outputs)
# ---------------------------------------------------------------------------


def build_bg_grand_bazaar(src_dir: Path) -> Image.Image:
    rgb = load_rgb_f32(src_dir / SOURCE_FILES["bg"])
    rgb = warm_neutralize_obsidian(rgb, warmth=0.20)
    # Resize smoothly to 1376x768
    pil = Image.fromarray(np.rint(np.clip(rgb, 0, 255)).astype(np.uint8), mode="RGB")
    pil = pil.resize((1376, 768), Image.Resampling.LANCZOS)
    arr = np.asarray(pil, dtype=np.float32)

    # Gentle radial obsidian darken across the central UI reading area while
    # preserving the luminous skylight above and gilded side colonnades.
    h, w, _ = arr.shape
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    nx = (xx - w * 0.50) / (w * 0.44)
    ny = (yy - h * 0.57) / (h * 0.40)
    d2 = nx * nx + ny * ny
    center_darken = 1.0 - 0.36 * np.exp(-d2 * 1.15)
    # Very gentle lower-edge anchor vignette
    edge_v = 1.0 - 0.14 * np.clip(((xx - w * 0.5) / (w * 0.55)) ** 2, 0.0, 1.0)
    mult = np.clip(center_darken * edge_v, 0.52, 1.0)
    arr = arr * mult[..., None]

    # Subtle warm gold lift on brightest skylight highlights only (>65 lum)
    lum = luminance(arr)
    hi = np.clip((lum - 65.0) / 110.0, 0.0, 1.0)
    arr[..., 0] = np.clip(arr[..., 0] + hi * 8.0, 0.0, 255.0)
    arr[..., 1] = np.clip(arr[..., 1] + hi * 4.5, 0.0, 255.0)

    # Final strict warm/neutral guard: B <= R
    arr = warm_neutralize_obsidian(arr, warmth=0.0)
    return Image.fromarray(np.rint(np.clip(arr, 0, 255)).astype(np.uint8), mode="RGB")


def build_bg_featured_banner(src_dir: Path) -> Image.Image:
    rgb = load_rgb_f32(src_dir / SOURCE_FILES["banner"])
    rgb = warm_neutralize_obsidian(rgb, warmth=0.08)
    # Aspect-preserving scale to 1024x576
    base = Image.fromarray(np.rint(np.clip(rgb, 0, 255)).astype(np.uint8), mode="RGB").resize(
        (1024, 576), Image.Resampling.LANCZOS
    )
    b = np.asarray(base, dtype=np.float32)

    # Body: golden diagonal shafts + floating warm dust motes (y=58..518 -> 320px tall)
    shaft_slice = b[58:518, :, :]
    shaft_img = Image.fromarray(
        np.rint(np.clip(shaft_slice, 0, 255)).astype(np.uint8), mode="RGB"
    ).resize((1024, 320), Image.Resampling.LANCZOS)
    out = np.asarray(shaft_img, dtype=np.float32)

    # Soften extreme upper-left brightness slightly so spotlight headline reads clearly
    h, w, _ = out.shape
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    ul_att = 1.0 - 0.24 * np.exp(-((xx / 280.0) ** 2 + (yy / 150.0) ** 2))
    # Subtle darken on right half for price/CTA typography contrast
    right_shade = 1.0 - 0.22 * np.clip((xx - 440.0) / 560.0, 0.0, 1.0)
    out = out * (ul_att * right_shade)[..., None]

    # Blend crisp top and bottom Art-Deco filigree diamonds back cleanly so neither is cropped
    top_band_h = 68
    bot_band_h = 68
    top_strip = b[0:top_band_h, :, :]
    bot_strip = b[576 - bot_band_h : 576, :, :]

    # Isolate golden filigree line energy (relative to local dark backdrop on right side)
    # Use a gentle mask focused near the center diamond & horizontal rails (avoiding overwriting shafts)
    y_t = np.linspace(0.0, 1.0, top_band_h, dtype=np.float32)[:, None]
    t_fade = np.clip(1.0 - (y_t - 0.58) / 0.42, 0.0, 1.0) ** 1.4
    # Filigree sits centrally across x=90..934 and is brightest as warm lines over dark bg
    t_lum = luminance(top_strip)
    # Remove diagonal shaft wash on left by keeping only sharp high-pass filigree or center lines
    top_hp = np.maximum(0.0, top_strip - ndimage.gaussian_filter(top_strip, sigma=(5.0, 2.5, 0.0)))
    top_center_w = np.clip(1.0 - np.abs((np.arange(w, dtype=np.float32) - w * 0.5) / (w * 0.46)) ** 4, 0.0, 1.0)[None, :]
    # Combine direct strip on right/center with high-pass on bright left corner
    shaft_bg = ndimage.gaussian_filter(t_lum, sigma=(10.0, 10.0))
    is_bright_shaft = np.clip((shaft_bg - 38.0) / 65.0, 0.0, 1.0)
    fil_t = top_strip * (1.0 - is_bright_shaft)[..., None] + np.clip(top_hp * 2.2, 0.0, 255.0) * is_bright_shaft[..., None]
    top_w = (t_fade * top_center_w)[..., None]
    out[:top_band_h] = np.clip(np.maximum(out[:top_band_h], fil_t * top_w + out[:top_band_h] * (1.0 - 0.15 * top_w)), 0.0, 255.0)

    y_b = np.linspace(1.0, 0.0, bot_band_h, dtype=np.float32)[:, None]
    b_fade = np.clip(1.0 - (y_b - 0.58) / 0.42, 0.0, 1.0) ** 1.4
    bot_w = (b_fade * top_center_w)[..., None]
    out[h - bot_band_h :] = np.clip(np.maximum(out[h - bot_band_h :], bot_strip * bot_w), 0.0, 255.0)

    # Subtle obsidian bottom/top hairline edge harmony
    out = warm_neutralize_obsidian(out, warmth=0.0)
    return Image.fromarray(np.rint(np.clip(out, 0, 255)).astype(np.uint8), mode="RGB")


def compute_symmetric_9slice_border(
    rgba_img: Image.Image,
    sample_band_depth: int,
    ref_x_frac: tuple[float, float],
    ref_y_frac: tuple[float, float],
    diff_thresh: float,
    min_h: int,
    min_v: int,
    pad_safety: int = 4,
    vertical_plate_mode: bool = False,
) -> tuple[int, int, int, int]:
    """
    Programmatically inspect the resized RGBA image to find exact symmetric
    9-slice border coordinates (left, bottom, right, top) matching straight
    edges beyond corner ornaments/chamfers.
    """
    arr = np.asarray(rgba_img, dtype=np.float32)
    h, w, _ = arr.shape
    a = arr[..., 3]
    rgb = arr[..., :3]

    if vertical_plate_mode:
        # For solid active tab plate: detect horizontal end of diamond corner brackets
        # from the inner band (18%..82% H) plus outer alpha chamfer so the central
        # bottom specular glint does NOT falsely expand the 9-slice border.
        y_b0, y_b1 = int(h * 0.18), int(h * 0.82)
        x_lo, x_hi = int(w * ref_x_frac[0]), int(w * ref_x_frac[1])
        band_rgb = rgb[y_b0:y_b1, :, :]
        ref_col = np.median(band_rgb[:, x_lo:x_hi, :], axis=1, keepdims=True)
        col_diff = np.abs(band_rgb - ref_col).mean(axis=(0, 2))
        scan_x = int(w * 0.25)
        left_end = (
            int(np.where(col_diff[:scan_x] > diff_thresh)[0].max()) + 1
            if np.any(col_diff[:scan_x] > diff_thresh)
            else min_h
        )
        right_hits = np.where(col_diff[w - scan_x :] > diff_thresh)[0]
        right_end = (scan_x - int(right_hits.min())) if len(right_hits) else min_h

        # Cross-check outer alpha chamfer end
        a_solid = a > 20.0
        top_edge = np.argmax(a_solid, axis=0)
        bot_edge = h - 1 - np.argmax(a_solid[::-1, :], axis=0)
        mid_t = int(np.median(top_edge[w // 4 : 3 * w // 4]))
        mid_b = int(np.median(bot_edge[w // 4 : 3 * w // 4]))
        ch_cols = np.where((top_edge > mid_t + 1) | (bot_edge < mid_b - 1))[0]
        ch_l = int(ch_cols[ch_cols < w // 2].max()) + 1 if np.any(ch_cols < w // 2) else 0
        ch_r = (w - int(ch_cols[ch_cols > w // 2].min())) if np.any(ch_cols > w // 2) else 0

        bx = max(min_h, max(left_end, right_end, ch_l, ch_r) + pad_safety)

        # Vertical rim depth measured on straight interior section
        lum = luminance(rgb[:, x_lo:x_hi, :]).mean(axis=1)
        mid_lum = float(np.median(lum[int(h * 0.35) : int(h * 0.65)]))
        top_lim = (
            int(np.where(np.abs(lum[: h // 2] - mid_lum) > 10.0)[0].max()) + 1
            if np.any(np.abs(lum[: h // 2] - mid_lum) > 10.0)
            else min_v
        )
        bot_lim = (
            h - (int(np.where(np.abs(lum[h // 2 :] - mid_lum) > 10.0)[0].min()) + h // 2)
            if np.any(np.abs(lum[h // 2 :] - mid_lum) > 10.0)
            else min_v
        )
        by = max(min_v, max(top_lim, bot_lim) + pad_safety)
        return (bx, by, bx, by)

    # Hollow frames (shell & card): compare strip along top/bottom and left/right
    x_lo, x_hi = int(w * ref_x_frac[0]), int(w * ref_x_frac[1])
    top_strip = arr[:sample_band_depth, :, :]
    ref_t = np.median(top_strip[:, x_lo:x_hi, :], axis=1, keepdims=True)
    dt = np.abs(top_strip - ref_t).mean(axis=(0, 2))
    bot_strip = arr[h - sample_band_depth :, :, :]
    ref_b = np.median(bot_strip[:, x_lo:x_hi, :], axis=1, keepdims=True)
    db = np.abs(bot_strip - ref_b).mean(axis=(0, 2))
    dh = np.maximum(dt, db)
    # Exclude center motif zone if present (scan only outer 30% on each side)
    scan_x = int(w * 0.28)
    hl = int(np.where(dh[:scan_x] > diff_thresh)[0].max()) + 1 if np.any(dh[:scan_x] > diff_thresh) else min_h
    hr = scan_x - int(np.where(dh[w - scan_x :] > diff_thresh)[0].min()) if np.any(dh[w - scan_x :] > diff_thresh) else min_h
    bx = max(min_h, max(hl, hr) + pad_safety)

    y_lo, y_hi = int(h * ref_y_frac[0]), int(h * ref_y_frac[1])
    left_strip = arr[:, :sample_band_depth, :]
    ref_l = np.median(left_strip[y_lo:y_hi, :, :], axis=0, keepdims=True)
    dl = np.abs(left_strip - ref_l).mean(axis=(1, 2))
    right_strip = arr[:, w - sample_band_depth :, :]
    ref_r = np.median(right_strip[y_lo:y_hi, :, :], axis=0, keepdims=True)
    dr = np.abs(right_strip - ref_r).mean(axis=(1, 2))
    dv = np.maximum(dl, dr)
    scan_y = int(h * 0.32)
    vt = int(np.where(dv[:scan_y] > diff_thresh)[0].max()) + 1 if np.any(dv[:scan_y] > diff_thresh) else min_v
    vb = scan_y - int(np.where(dv[h - scan_y :] > diff_thresh)[0].min()) if np.any(dv[h - scan_y :] > diff_thresh) else min_v
    by = max(min_v, max(vt, vb) + pad_safety)

    # Sanity cap so stretchable center always stays roomy
    bx = min(bx, w // 2 - 64)
    by = min(by, h // 2 - 64)
    return (bx, by, bx, by)


def build_frame_shell_9s(src_dir: Path) -> tuple[Image.Image, tuple[int, int, int, int]]:
    rgb = load_rgb_f32(src_dir / SOURCE_FILES["shell"])
    rgb, _ = crop_tight_bbox(rgb, lum_thresh=14.0, pad=2)
    rgb = warm_neutralize_obsidian(rgb, warmth=0.22)
    bg_mask = border_connected_bg_mask(
        rgb,
        max_ch_thresh=15.0,
        also_center=True,
        remove_interior_holes_max_ch=12.0,
        interior_hole_min_area=120,
        interior_hole_max_area=800,
    )
    rgba = feathered_alpha_and_defringe(
        rgb, bg_mask, edge_px=2.4, lo_ch=6.0, hi_ch=46.0, blur_sigma=0.55
    )
    img = resize_premultiplied_rgba(rgba, (1376, 768))
    # Clean corner tips & straight horizontal/vertical center edges -> 204x200 symmetric
    border = compute_symmetric_9slice_border(
        img,
        sample_band_depth=72,
        ref_x_frac=(0.24, 0.34),
        ref_y_frac=(0.26, 0.36),
        diff_thresh=10.0,
        min_h=196,
        min_v=192,
        pad_safety=6,
    )
    # Round to clean even pixels for Unity 9-slice crispness
    bx = int(round(border[0] / 2.0) * 2)
    by = int(round(border[1] / 2.0) * 2)
    return img, (bx, by, bx, by)


def build_frame_card_9s(src_dir: Path) -> tuple[Image.Image, tuple[int, int, int, int]]:
    rgb = load_rgb_f32(src_dir / SOURCE_FILES["card"])
    rgb, _ = crop_tight_bbox(rgb, lum_thresh=14.0, pad=2)
    rgb = warm_neutralize_obsidian(rgb, warmth=0.20)
    bg_mask = border_connected_bg_mask(
        rgb,
        max_ch_thresh=15.0,
        also_center=True,
        remove_interior_holes_max_ch=None,
    )
    rgba = feathered_alpha_and_defringe(
        rgb, bg_mask, edge_px=2.2, lo_ch=6.0, hi_ch=44.0, blur_sigma=0.55
    )
    img = resize_premultiplied_rgba(rgba, (768, 512))
    # Card has diagonal chamfer + gold side bracket arms ending ~160px on source (~110px on 768x512)
    border = compute_symmetric_9slice_border(
        img,
        sample_band_depth=36,
        ref_x_frac=(0.35, 0.65),
        ref_y_frac=(0.35, 0.65),
        diff_thresh=14.0,
        min_h=108,
        min_v=110,
        pad_safety=6,
    )
    bx = int(round(border[0] / 2.0) * 2)
    by = int(round(border[1] / 2.0) * 2)
    return img, (bx, by, bx, by)


def build_frame_tab_active_9s(src_dir: Path) -> tuple[Image.Image, tuple[int, int, int, int]]:
    rgb = load_rgb_f32(src_dir / SOURCE_FILES["tab"])
    rgb, _ = crop_tight_bbox(rgb, lum_thresh=14.0, pad=2)
    rgb = warm_neutralize_obsidian(rgb, warmth=0.10)
    # Exterior border-seeded ONLY -> KEEPS dark brushed charcoal interior 100% SOLID opaque!
    bg_mask = border_connected_bg_mask(
        rgb,
        max_ch_thresh=15.0,
        also_center=False,
        remove_interior_holes_max_ch=None,
    )
    rgba = feathered_alpha_and_defringe(
        rgb, bg_mask, edge_px=2.4, lo_ch=5.0, hi_ch=46.0, blur_sigma=0.55
    )
    img = resize_premultiplied_rgba(rgba, (640, 192))
    border = compute_symmetric_9slice_border(
        img,
        sample_band_depth=48,
        ref_x_frac=(0.28, 0.36),
        ref_y_frac=(0.40, 0.60),
        diff_thresh=9.5,
        min_h=72,
        min_v=40,
        pad_safety=6,
        vertical_plate_mode=True,
    )
    bx = int(round(border[0] / 2.0) * 2)
    by = int(round(border[1] / 2.0) * 2)
    return img, (bx, by, bx, by)


def build_halo_showcase_pedestal(src_dir: Path) -> Image.Image:
    rgb = load_rgb_f32(src_dir / SOURCE_FILES["halo"])
    rgb = warm_neutralize_obsidian(rgb, warmth=0.05)
    h, w, _ = rgb.shape

    # Re-center on bright golden astrolabe ring centroid
    lum = luminance(rgb)
    ring_mask = lum > 55.0
    ys, xs = np.where(ring_mask)
    cx = float(0.5 * (xs.min() + xs.max()))
    cy = float(0.5 * (ys.min() + ys.max()))
    max_r = float(max(xs.max() - cx, cx - xs.min(), ys.max() - cy, cy - ys.min())) * 1.09
    # Crop centered square around the astrolabe ring
    half = int(round(max_r))
    canvas = np.zeros((2 * half, 2 * half, 3), dtype=np.float32)
    sx0 = max(0, int(round(cx)) - half)
    sy0 = max(0, int(round(cy)) - half)
    sx1 = min(w, int(round(cx)) + half)
    sy1 = min(h, int(round(cy)) + half)
    dx0 = sx0 - (int(round(cx)) - half)
    dy0 = sy0 - (int(round(cy)) - half)
    canvas[dy0 : dy0 + (sy1 - sy0), dx0 : dx0 + (sx1 - sx0)] = rgb[sy0:sy1, sx0:sx1]

    # Radial mask strictly hits 0 before corners/edges
    ch, cw, _ = canvas.shape
    yy, xx = np.mgrid[0:ch, 0:cw].astype(np.float32)
    rr = np.sqrt(((xx - cw * 0.5) / cw) ** 2 + ((yy - ch * 0.5) / ch) ** 2)
    radial = np.clip(1.0 - (rr - 0.425) / 0.062, 0.0, 1.0)
    radial = radial * radial * (3.0 - 2.0 * radial)
    radial[rr >= 0.488] = 0.0

    # Delicate circular luma-based alpha so golden rings & warm dust float seamlessly
    max_c = canvas.max(axis=-1)
    # Subtract subtle ~5/255 JPEG floor
    signal = np.clip((max_c - 6.0) / 86.0, 0.0, 1.0)
    a_luma = np.power(signal, 0.72)
    # Boost golden delicate dust/inner nebula gently so center reads with subtle warmth
    warm = np.clip((canvas[..., 0] - canvas[..., 2]) / 24.0, 0.0, 1.0)
    a = np.clip(a_luma * (0.88 + 0.16 * warm), 0.0, 1.0) * radial
    a = np.where(a < 0.015, 0.0, a)

    # Un-premultiply RGB delicately against black to prevent any muddiness/dark halo
    out_rgb = np.zeros_like(canvas)
    nz = a > 0.015
    denom = np.maximum(a[nz], 0.28)[:, None]
    out_rgb[nz] = np.clip(canvas[nz] / denom, 0.0, 255.0)
    # Slightly enrich golden hue on low-alpha glowing haze
    out_rgb = warm_neutralize_obsidian(out_rgb, warmth=0.0)
    out_rgb[a <= 0.0] = 0.0

    rgba = np.dstack([out_rgb, a * 255.0]).astype(np.float32)
    return resize_premultiplied_rgba(rgba, (512, 512))


def _make_radial_aura(size: int, rgb_color: tuple[float, float, float], peak_alpha: float, radius_end: float = 0.47, inner_glow: float = 0.24, rays: bool = False) -> np.ndarray:
    """Create a soft, seamless warm radial halo behind high-tier rank emblems."""
    yy, xx = np.mgrid[0:size, 0:size].astype(np.float32)
    nx = (xx - size * 0.5) / size
    ny = (yy - size * 0.51) / size
    rr = np.sqrt(nx * nx + ny * ny)
    theta = np.arctan2(ny, nx)

    glow = np.exp(-((rr / inner_glow) ** 2))
    env = np.clip(1.0 - (rr - 0.12) / (radius_end - 0.12), 0.0, 1.0)
    env = env * env * (3.0 - 2.0 * env)
    if rays:
        # Subtle regal starburst rays (8 soft alternating rays)
        ray_mod = 0.72 + 0.28 * np.power(0.5 + 0.5 * np.cos(theta * 8.0 - math.pi * 0.5), 2.2)
        ray_mod2 = 0.85 + 0.15 * np.power(0.5 + 0.5 * np.cos(theta * 16.0), 3.0)
        glow = glow * ray_mod * ray_mod2

    a = np.clip(glow * peak_alpha * env, 0.0, 1.0)
    a[rr >= radius_end] = 0.0
    aura = np.zeros((size, size, 4), dtype=np.float32)
    aura[..., 0] = rgb_color[0]
    aura[..., 1] = rgb_color[1]
    aura[..., 2] = rgb_color[2]
    aura[..., 3] = a * 255.0
    return aura


def _alpha_over_f32(fg: np.ndarray, bg: np.ndarray) -> np.ndarray:
    """Porter-Duff source-over composite in float32 RGBA (0..255)."""
    af = np.clip(fg[..., 3:4] / 255.0, 0.0, 1.0)
    ab = np.clip(bg[..., 3:4] / 255.0, 0.0, 1.0)
    ao = af + ab * (1.0 - af)
    rgb = np.where(ao > 1e-4, (fg[..., :3] * af + bg[..., :3] * ab * (1.0 - af)) / np.maximum(ao, 1e-4), 0.0)
    out = np.dstack([np.clip(rgb, 0.0, 255.0), np.clip(ao * 255.0, 0.0, 255.0)])
    out[out[..., 3] <= 0.5, :3] = 0.0
    return out.astype(np.float32)


def _tint_crest_tier(base_rgba_sq: np.ndarray, tier: int) -> np.ndarray:
    """
    Re-grade the gold metalwork & central gem of the rank crest across 5 luxury
    tiers while preserving the rich dark obsidian shield body intact.
    """
    rgb = base_rgba_sq[..., :3].copy()
    a = base_rgba_sq[..., 3].copy()
    h, w, _ = rgb.shape

    lum = luminance(rgb)
    mx = rgb.max(axis=-1)
    mn = rgb.min(axis=-1)
    sat = np.where(mx > 1.0, (mx - mn) / np.maximum(mx, 1.0), 0.0)
    warm_sep = rgb[..., 0] - rgb[..., 2]

    # Metal mask: gold crown, wings, scales, laurel, diamond (high warmth/saturation or bright highlights)
    metal = np.clip((warm_sep - 10.0) / 30.0, 0.0, 1.0)
    bright = np.clip((lum - 110.0) / 60.0, 0.0, 1.0)
    m = np.clip(np.maximum(metal * np.clip((lum - 20.0) / 40.0, 0.0, 1.0), bright * 0.85), 0.0, 1.0)

    # Central diamond mask (soft elliptical region around center jewel)
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    gem_d2 = ((xx - w * 0.50) / (w * 0.115)) ** 2 + ((yy - h * 0.535) / (h * 0.095)) ** 2
    gem_mask = np.clip(1.0 - (gem_d2 - 0.55) / 0.55, 0.0, 1.0) * m

    out = rgb.copy()
    if tier == 1:
        # Warm aged bronze / burnished copper (no blue!)
        target = np.dstack([
            np.clip(lum * 1.18 + 6.0, 0.0, 255.0),
            np.clip(lum * 0.72, 0.0, 255.0),
            np.clip(lum * 0.42, 0.0, 255.0),
        ])
        out = rgb * (1.0 - m[..., None]) + target * m[..., None]
        # Warm smoky amber-bronze sheen on gem
        out[..., 0] = np.clip(out[..., 0] + gem_mask * 12.0, 0.0, 255.0)
        out[..., 1] = np.clip(out[..., 1] - gem_mask * 8.0, 0.0, 255.0)
        out = warm_neutralize_obsidian(out, warmth=0.22)
        return np.dstack([out, a])

    if tier == 2:
        # Neutral brushed platinum-silver (STRICTLY R==G==B bias, zero blue!)
        s_val = np.clip(np.power(np.clip(lum / 255.0, 0.0, 1.0), 0.90) * 255.0 * 1.06, 0.0, 255.0)
        # Subtle warm-neutral paper-silver (R = s, G = s, B = s-1)
        target = np.dstack([
            s_val,
            np.clip(s_val * 0.995, 0.0, 255.0),
            np.clip(s_val * 0.985, 0.0, 255.0),
        ])
        out = rgb * (1.0 - m[..., None]) + target * m[..., None]
        # Neutral bright diamond sparkle
        out = np.clip(out + gem_mask[..., None] * 24.0, 0.0, 255.0)
        # Desaturate obsidian shield to neutral charcoal (R==G==B)
        obs_lum = luminance(out)
        obs_m = (1.0 - m) * np.clip(a / 255.0, 0.0, 1.0)
        out = out * (1.0 - obs_m[..., None]) + obs_lum[..., None] * obs_m[..., None]
        out = warm_neutralize_obsidian(out, warmth=0.0)
        return np.dstack([out, a])

    if tier == 3:
        # Royal champagne gold (original art polished slightly for richness)
        out[..., 0] = np.clip(out[..., 0] * 1.03, 0.0, 255.0)
        out[..., 1] = np.clip(out[..., 1] * 1.01, 0.0, 255.0)
        out = warm_neutralize_obsidian(out, warmth=0.08)
        return np.dstack([out, a])

    if tier == 4:
        # Bright warm ivory-platinum with delicate luminous aura
        p_lum = np.clip(np.power(np.clip(lum / 255.0, 0.0, 1.0), 0.80) * 255.0 * 1.12, 0.0, 255.0)
        target = np.dstack([
            np.clip(p_lum * 1.01, 0.0, 255.0),
            np.clip(p_lum * 0.985, 0.0, 255.0),
            np.clip(p_lum * 0.92, 0.0, 255.0),
        ])
        out = rgb * (1.0 - m[..., None]) + target * m[..., None]
        # Radiant ivory diamond core
        out = np.clip(out + gem_mask[..., None] * np.array([34.0, 31.0, 24.0]), 0.0, 255.0)
        # Slightly lighten obsidian highlights into warm graphite
        obs_m = (1.0 - m) * np.clip(a / 255.0, 0.0, 1.0)
        out = out + obs_m[..., None] * np.array([6.0, 5.5, 4.5])
        out = warm_neutralize_obsidian(out, warmth=0.0)
        fg = np.dstack([np.clip(out, 0.0, 255.0), a])
        aura = _make_radial_aura(h, rgb_color=(244.0, 232.0, 200.0), peak_alpha=0.52, radius_end=0.47, inner_glow=0.25, rays=False)
        return _alpha_over_f32(fg, aura)

    # tier == 5: Imperial amber-gold Sovereign with radiant warm starburst aura!
    g_lum = np.clip(lum / 255.0, 0.0, 1.0)
    target = np.dstack([
        np.clip(np.power(g_lum, 0.84) * 255.0 * 1.24 + 10.0, 0.0, 255.0),
        np.clip(np.power(g_lum, 0.92) * 255.0 * 1.02 + 2.0, 0.0, 255.0),
        np.clip(np.power(g_lum, 1.18) * 255.0 * 0.56, 0.0, 255.0),
    ])
    out = rgb * (1.0 - m[..., None]) + target * m[..., None]
    # Preserve crisp hot champagne-white specular peaks
    spec = np.clip((lum - 205.0) / 50.0, 0.0, 1.0) * m
    out = out * (1.0 - spec[..., None] * 0.55) + np.array([255.0, 244.0, 208.0]) * (spec[..., None] * 0.55)
    # Radiant solar amber diamond heart
    out = np.clip(out + gem_mask[..., None] * np.array([46.0, 28.0, 4.0]), 0.0, 255.0)
    out = warm_neutralize_obsidian(out, warmth=0.14)
    fg = np.dstack([np.clip(out, 0.0, 255.0), a])

    aura_outer = _make_radial_aura(h, rgb_color=(232.0, 168.0, 56.0), peak_alpha=0.72, radius_end=0.485, inner_glow=0.29, rays=True)
    aura_core = _make_radial_aura(h, rgb_color=(255.0, 224.0, 130.0), peak_alpha=0.42, radius_end=0.38, inner_glow=0.16, rays=False)
    aura = _alpha_over_f32(aura_core, aura_outer)
    return _alpha_over_f32(fg, aura)


def build_rank_emblems(src_dir: Path) -> list[tuple[str, Image.Image]]:
    rgb = load_rgb_f32(src_dir / SOURCE_FILES["crest"])
    # Border-seeded ONLY so dark obsidian shield interior remains 100% solid opaque!
    bg_mask = border_connected_bg_mask(rgb, max_ch_thresh=16.0, also_center=False)
    rgba = feathered_alpha_and_defringe(
        rgb, bg_mask, edge_px=2.4, lo_ch=6.0, hi_ch=46.0, blur_sigma=0.55
    )

    # First place crest tightly centered on a 1024-scale square with generous 11% margin
    # so Tier 4 & Tier 5 luminous auras have ample room without clipping!
    ys, xs = np.where(rgba[..., 3] > 12.0)
    x0, x1 = int(xs.min()), int(xs.max()) + 1
    y0, y1 = int(ys.min()), int(ys.max()) + 1
    cropped = rgba[y0:y1, x0:x1]
    ch, cw = cropped.shape[:2]
    side = max(cw, ch)
    canvas_side = int(round(side / 0.78))  # ~11% margin per side
    base_sq = np.zeros((canvas_side, canvas_side, 4), dtype=np.float32)
    ox = (canvas_side - cw) // 2
    oy = (canvas_side - ch) // 2
    base_sq[oy : oy + ch, ox : ox + cw] = cropped

    specs = [
        ("emblem_market_rank_tier_1_bronze.png", 1),
        ("emblem_market_rank_tier_2_silver.png", 2),
        ("emblem_market_rank_tier_3_gold.png", 3),
        ("emblem_market_rank_tier_4_platinum.png", 4),
        ("emblem_market_rank_tier_5_sovereign.png", 5),
    ]
    out: list[tuple[str, Image.Image]] = []
    for fname, tier in specs:
        graded = _tint_crest_tier(base_sq, tier)
        img = resize_premultiplied_rgba(graded, (256, 256))
        out.append((fname, img))
    return out


def build_deal_flame(src_dir: Path) -> Image.Image:
    rgb = load_rgb_f32(src_dir / SOURCE_FILES["flame"])
    rgb = warm_neutralize_obsidian(rgb, warmth=0.14)
    # Border-seeded flood-fill ONLY keeps dark obsidian shield 100% solid!
    bg_mask = border_connected_bg_mask(rgb, max_ch_thresh=16.0, also_center=False)
    rgba = feathered_alpha_and_defringe(
        rgb, bg_mask, edge_px=2.4, lo_ch=6.0, hi_ch=46.0, blur_sigma=0.55
    )
    return fit_rgba_square_padded(rgba, 128, pad_frac=0.06)


def build_sovereign_coin(src_dir: Path) -> Image.Image:
    rgb = load_rgb_f32(src_dir / SOURCE_FILES["coin"])
    rgb = warm_neutralize_obsidian(rgb, warmth=0.05)
    bg_mask = border_connected_bg_mask(rgb, max_ch_thresh=16.0, also_center=False)
    rgba = feathered_alpha_and_defringe(
        rgb, bg_mask, edge_px=2.4, lo_ch=6.0, hi_ch=48.0, blur_sigma=0.55
    )
    return fit_rgba_square_padded(rgba, 128, pad_frac=0.06)


def build_mission_medal(src_dir: Path) -> Image.Image:
    rgb = load_rgb_f32(src_dir / SOURCE_FILES["medal"])
    rgb = warm_neutralize_obsidian(rgb, warmth=0.14)
    # Border-seeded flood-fill ONLY keeps dark obsidian octagonal center 100% solid!
    bg_mask = border_connected_bg_mask(rgb, max_ch_thresh=16.0, also_center=False)
    rgba = feathered_alpha_and_defringe(
        rgb, bg_mask, edge_px=2.4, lo_ch=6.0, hi_ch=46.0, blur_sigma=0.55
    )
    return fit_rgba_square_padded(rgba, 128, pad_frac=0.06)


def build_empty_vault(src_dir: Path) -> Image.Image:
    rgb = load_rgb_f32(src_dir / SOURCE_FILES["chest"])
    rgb = warm_neutralize_obsidian(rgb, warmth=0.18)

    # Border-seeded flood-fill protecting warm dust motes so chest body AND
    # dark interior cavity remain 100% SOLID opaque while golden dust floats!
    bg_mask = border_connected_bg_mask(
        rgb, max_ch_thresh=16.0, also_center=False, protect_warm_dust=True
    )
    solid_rgba = feathered_alpha_and_defringe(
        rgb, bg_mask, edge_px=2.6, lo_ch=6.0, hi_ch=44.0, blur_sigma=0.6
    )

    # Smooth feathered alpha for faint golden dust aura rising above the open lid
    # (only inside the upper warm plume zone above the solid chest body).
    h, w, _ = rgb.shape
    lum = luminance(rgb)
    warmth = rgb[..., 0] - rgb[..., 2]
    is_warm_dust = (warmth > 4.0) & (lum > 7.0)
    # Softly fade extreme top edge to zero so no hard crop seam occurs
    yy = np.arange(h, dtype=np.float32)[:, None]
    top_env = np.clip((yy - 55.0) / 80.0, 0.0, 1.0)
    # Boost delicate warm dust specks cleanly without dragging pure black haze along
    dust_a = np.clip((lum - 8.0) / 58.0, 0.0, 1.0) * np.clip((warmth - 4.0) / 14.0, 0.0, 1.0) * top_env
    dust_a = np.where(is_warm_dust, np.power(dust_a, 0.82), 0.0)
    # Only apply dust alpha where the border-seeded mask thought it was background
    # (keep solid chest body at 1.0 untouched!)
    solid_a = solid_rgba[..., 3] / 255.0
    combined_a = np.maximum(solid_a, dust_a)
    # Defringe glowing dust RGB gently
    out_rgb = solid_rgba[..., :3].copy()
    dust_only = (dust_a > solid_a) & (dust_a > 0.02)
    if np.any(dust_only):
        denom = np.maximum(dust_a[dust_only], 0.30)[:, None]
        out_rgb[dust_only] = np.clip(rgb[dust_only] / denom, 0.0, 255.0)
    out_rgb[combined_a <= 0.015] = 0.0
    combined_a = np.where(combined_a <= 0.015, 0.0, combined_a)

    # Zero out any isolated tiny 1-3px grey JPEG noise specks far from chest
    final_rgba = np.dstack([out_rgb, combined_a * 255.0]).astype(np.float32)
    return fit_rgba_square_padded(final_rgba, 256, pad_frac=0.06, alpha_bbox_thresh=18.0)


# ---------------------------------------------------------------------------
# Unity Sprite .meta Generation & Deterministic GUID Uniqueness
# ---------------------------------------------------------------------------


def collect_all_existing_guids(exclude_paths: set[Path]) -> dict[str, Path]:
    existing: dict[str, Path] = {}
    excl_resolved = {p.resolve() for p in exclude_paths}
    for meta in ASSETS_DIR.rglob("*.meta"):
        if meta.resolve() in excl_resolved:
            continue
        try:
            text = meta.read_text(encoding="utf-8", errors="ignore")
        except OSError:
            continue
        m = GUID_RE.search(text)
        if m:
            existing[m.group(1)] = meta
    return existing


def pick_unique_guid(seed: str, meta_path: Path, used_guids: set[str]) -> str:
    if meta_path.exists():
        text = meta_path.read_text(encoding="utf-8", errors="ignore")
        m = GUID_RE.search(text)
        if m and m.group(1) not in used_guids:
            used_guids.add(m.group(1))
            return m.group(1)
    attempt = 0
    while True:
        digest = hashlib.sha256(
            f"planet-explorer:market-visual-v2:{seed}:{attempt}".encode("utf-8")
        ).hexdigest()[:32]
        if digest not in used_guids:
            used_guids.add(digest)
            return digest
        attempt += 1


def sprite_meta_text(
    guid: str,
    max_texture_size: int,
    alpha_is_transparency: bool,
    sprite_border: tuple[int, int, int, int] = (0, 0, 0, 0),
) -> str:
    bx_l, by_b, bz_r, bw_t = sprite_border
    alpha_flag = 1 if alpha_is_transparency else 0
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
  maxTextureSize: {max_texture_size}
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
  spriteBorder: {{x: {bx_l}, y: {by_b}, z: {bz_r}, w: {bw_t}}}
  spriteGenerateFallbackPhysicsShape: 1
  alphaUsage: 1
  alphaIsTransparency: {alpha_flag}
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
    maxTextureSize: {max_texture_size}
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


# ---------------------------------------------------------------------------
# Rich Composite QA Contact Sheet
# ---------------------------------------------------------------------------


def _make_split_bg(w: int, h: int, checker_sz: int = 16) -> Image.Image:
    """Left half subtle checkerboard (for alpha inspection), right half obsidian #0B0B0C."""
    bg = np.zeros((h, w, 4), dtype=np.uint8)
    yy, xx = np.mgrid[0:h, 0:w]
    chk = ((xx // checker_sz) + (yy // checker_sz)) % 2 == 0
    left = xx < (w // 2)
    bg[left & chk] = (62, 62, 66, 255)
    bg[left & ~chk] = (34, 34, 38, 255)
    bg[~left] = (11, 11, 12, 255)
    # Center divider hairline
    bg[:, max(0, w // 2 - 1) : w // 2 + 1] = (120, 100, 56, 255)
    return Image.fromarray(bg, mode="RGBA")


def _draw_dashed_line(
    draw: ImageDraw.ImageDraw,
    p0: tuple[float, float],
    p1: tuple[float, float],
    fill: tuple[int, int, int, int],
    width: int = 2,
    dash: int = 8,
    gap: int = 5,
) -> None:
    x0, y0 = p0
    x1, y1 = p1
    length = math.hypot(x1 - x0, y1 - y0)
    if length <= 0:
        return
    dx = (x1 - x0) / length
    dy = (y1 - y0) / length
    pos = 0.0
    while pos < length:
        end = min(length, pos + dash)
        draw.line(
            [(x0 + dx * pos, y0 + dy * pos), (x0 + dx * end, y0 + dy * end)],
            fill=fill,
            width=width,
        )
        pos += dash + gap


def _sim_9slice(img: Image.Image, border: tuple[int, int, int, int], tw: int, th: int) -> Image.Image:
    """Quick 9-slice resize preview (scaled corners 0.30x..0.45x) to confirm corners don't stretch."""
    bl, bb, br, bt = border
    w, h = img.size
    scale = min(0.32, (tw * 0.42) / max(1, bl + br), (th * 0.46) / max(1, bt + bb))
    dl, dr = max(1, int(round(bl * scale))), max(1, int(round(br * scale)))
    dt, db = max(1, int(round(bt * scale))), max(1, int(round(bb * scale)))
    out = Image.new("RGBA", (tw, th), (0, 0, 0, 0))
    xs_s = [0, bl, w - br, w]
    ys_s = [0, bt, h - bb, h]
    xs_d = [0, dl, tw - dr, tw]
    ys_d = [0, dt, th - db, th]
    for r in range(3):
        for c in range(3):
            if xs_s[c + 1] <= xs_s[c] or ys_s[r + 1] <= ys_s[r]:
                continue
            if xs_d[c + 1] <= xs_d[c] or ys_d[r + 1] <= ys_d[r]:
                continue
            patch = img.crop((xs_s[c], ys_s[r], xs_s[c + 1], ys_s[r + 1]))
            patch = patch.resize((xs_d[c + 1] - xs_d[c], ys_d[r + 1] - ys_d[r]), Image.Resampling.LANCZOS)
            out.paste(patch, (xs_d[c], ys_d[r]))
    return out


def build_qa_sheet(
    assets: dict[str, tuple[Image.Image, tuple[int, int, int, int]]],
    out_path: Path,
) -> None:
    cw = 1600
    ch = 1520
    sheet = Image.new("RGBA", (cw, ch), (8, 8, 9, 255))
    draw = ImageDraw.Draw(sheet)
    try:
        f_title = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 20)
        f_sec = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 14)
        f_lbl = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf", 12)
    except Exception:
        f_title = f_sec = f_lbl = ImageFont.load_default()

    draw.text(
        (28, 18),
        "GLOBAL MARKET V2 — 15 MASTER VISUAL ASSETS QA (Checkerboard Left / Obsidian #0B0B0C Right / Red = 9-Slice spriteBorder)",
        fill=(228, 194, 102, 255),
        font=f_title,
    )

    # Row 1: RGB Backdrops
    y = 58
    draw.text((28, y), "A. BACKDROPS (RGB, alphaIsTransparency: 0, zero blue cast)", fill=(208, 188, 140, 255), font=f_sec)
    y += 24
    bg_img, _ = assets["bg_market_grand_bazaar.png"]
    bg_thumb = bg_img.resize((640, 360), Image.Resampling.LANCZOS).convert("RGBA")
    sheet.alpha_composite(bg_thumb, (28, y))
    draw.rectangle([28, y, 668, y + 360], outline=(110, 92, 54, 255), width=1)
    draw.text((28, y + 366), "bg_market_grand_bazaar.png  (1376x768 RGB)", fill=(236, 230, 218, 255), font=f_lbl)

    bn_img, _ = assets["bg_market_featured_banner.png"]
    bn_thumb = bn_img.resize((864, 270), Image.Resampling.LANCZOS).convert("RGBA")
    sheet.alpha_composite(bn_thumb, (704, y + 30))
    draw.rectangle([704, y + 30, 1568, y + 300], outline=(110, 92, 54, 255), width=1)
    draw.text((704, y + 308), "bg_market_featured_banner.png  (1024x320 RGB — shafts + top/bot filigree)", fill=(236, 230, 218, 255), font=f_lbl)

    # Row 2: 3 9-Slice Frames + Red dashed spriteBorder + live stretch test
    y = 466
    draw.text((28, y), "B. 9-SLICE FRAMES (RGBA, red dashed = spriteBorder {L, B, R, T}; center transparent on shell/card, solid plate on tab_active)", fill=(208, 188, 140, 255), font=f_sec)
    y += 26

    # Shell frame preview
    sh_img, sh_b = assets["frame_market_shell_9s.png"]
    sw, sh = 560, 312
    sb = _make_split_bg(sw, sh, checker_sz=16)
    sb.alpha_composite(sh_img.resize((sw, sh), Image.Resampling.LANCZOS))
    sdraw = ImageDraw.Draw(sb)
    sx_l = sh_b[0] * sw / sh_img.width
    sx_r = sw - sh_b[2] * sw / sh_img.width
    sy_t = sh_b[3] * sh / sh_img.height
    sy_b = sh - sh_b[1] * sh / sh_img.height
    _draw_dashed_line(sdraw, (sx_l, 0), (sx_l, sh), (255, 64, 64, 255))
    _draw_dashed_line(sdraw, (sx_r, 0), (sx_r, sh), (255, 64, 64, 255))
    _draw_dashed_line(sdraw, (0, sy_t), (sw, sy_t), (255, 64, 64, 255))
    _draw_dashed_line(sdraw, (0, sy_b), (sw, sy_b), (255, 64, 64, 255))
    sheet.alpha_composite(sb, (28, y))
    draw.rectangle([28, y, 28 + sw, y + sh], outline=(110, 92, 54, 255), width=1)
    draw.text((28, y + sh + 6), f"frame_market_shell_9s.png (1376x768) border={{x:{sh_b[0]},y:{sh_b[1]},z:{sh_b[2]},w:{sh_b[3]}}}", fill=(236, 230, 218, 255), font=f_lbl)

    # Card frame preview + mini wide stretch check
    cd_img, cd_b = assets["frame_market_card_9s.png"]
    cw_p, ch_p = 440, 293
    cb = _make_split_bg(cw_p, ch_p, checker_sz=14)
    cb.alpha_composite(cd_img.resize((cw_p, ch_p), Image.Resampling.LANCZOS))
    cdraw = ImageDraw.Draw(cb)
    cx_l = cd_b[0] * cw_p / cd_img.width
    cx_r = cw_p - cd_b[2] * cw_p / cd_img.width
    cy_t = cd_b[3] * ch_p / cd_img.height
    cy_b = ch_p - cd_b[1] * ch_p / cd_img.height
    _draw_dashed_line(cdraw, (cx_l, 0), (cx_l, ch_p), (255, 64, 64, 255))
    _draw_dashed_line(cdraw, (cx_r, 0), (cx_r, ch_p), (255, 64, 64, 255))
    _draw_dashed_line(cdraw, (0, cy_t), (cw_p, cy_t), (255, 64, 64, 255))
    _draw_dashed_line(cdraw, (0, cy_b), (cw_p, cy_b), (255, 64, 64, 255))
    sheet.alpha_composite(cb, (614, y))
    draw.rectangle([614, y, 614 + cw_p, y + ch_p], outline=(110, 92, 54, 255), width=1)
    draw.text((614, y + ch_p + 6), f"frame_market_card_9s.png (768x512) border={{x:{cd_b[0]},y:{cd_b[1]},z:{cd_b[2]},w:{cd_b[3]}}}", fill=(236, 230, 218, 255), font=f_lbl)

    # Tab active preview + wide 9-slice button test
    tb_img, tb_b = assets["frame_market_tab_active_9s.png"]
    tw_p, th_p = 480, 144
    tb = _make_split_bg(tw_p, th_p, checker_sz=12)
    tb.alpha_composite(tb_img.resize((tw_p, th_p), Image.Resampling.LANCZOS))
    tdraw = ImageDraw.Draw(tb)
    tx_l = tb_b[0] * tw_p / tb_img.width
    tx_r = tw_p - tb_b[2] * tw_p / tb_img.width
    ty_t = tb_b[3] * th_p / tb_img.height
    ty_b = th_p - tb_b[1] * th_p / tb_img.height
    _draw_dashed_line(tdraw, (tx_l, 0), (tx_l, th_p), (255, 64, 64, 255))
    _draw_dashed_line(tdraw, (tx_r, 0), (tx_r, th_p), (255, 64, 64, 255))
    _draw_dashed_line(tdraw, (0, ty_t), (tw_p, ty_t), (255, 64, 64, 255))
    _draw_dashed_line(tdraw, (0, ty_b), (tw_p, ty_b), (255, 64, 64, 255))
    sheet.alpha_composite(tb, (1084, y))
    draw.rectangle([1084, y, 1084 + tw_p, y + th_p], outline=(110, 92, 54, 255), width=1)
    draw.text((1084, y + th_p + 6), f"frame_market_tab_active_9s.png (640x192) border={{x:{tb_b[0]},y:{tb_b[1]},z:{tb_b[2]},w:{tb_b[3]}}}", fill=(236, 230, 218, 255), font=f_lbl)

    # Mini 9-slice runtime stretch simulations right underneath tab_active
    draw.text((1084, y + 178), "9-Slice Stretch Sim (tab @ 280x54 & card @ 210x104):", fill=(176, 168, 152, 255), font=f_lbl)
    sim_tab = _sim_9slice(tb_img, tb_b, 280, 54)
    sheet.alpha_composite(sim_tab, (1084, y + 200))
    sim_card = _sim_9slice(cd_img, cd_b, 210, 104)
    bg_sim = Image.new("RGBA", (210, 104), (16, 16, 18, 255))
    bg_sim.alpha_composite(sim_card)
    sheet.alpha_composite(bg_sim, (1376, y + 200))

    # Row 3: 5 Rank Emblems (256x256)
    y = 852
    draw.text((28, y), "C. MERCHANT RANK EMBLEMS (5 tiers, 256x256 RGBA, border-seeded flood-fill preserving solid obsidian shield)", fill=(208, 188, 140, 255), font=f_sec)
    y += 26
    rank_keys = [
        ("emblem_market_rank_tier_1_bronze.png", "Tier 1: Bronze"),
        ("emblem_market_rank_tier_2_silver.png", "Tier 2: Silver (neutral)"),
        ("emblem_market_rank_tier_3_gold.png", "Tier 3: Gold"),
        ("emblem_market_rank_tier_4_platinum.png", "Tier 4: Platinum + Halo"),
        ("emblem_market_rank_tier_5_sovereign.png", "Tier 5: Sovereign + Aura"),
    ]
    for i, (key, title) in enumerate(rank_keys):
        ox = 28 + i * 310
        box = _make_split_bg(278, 268, checker_sz=14)
        em_img, _ = assets[key]
        box.alpha_composite(em_img.resize((240, 240), Image.Resampling.LANCZOS), (19, 14))
        sheet.alpha_composite(box, (ox, y))
        draw.rectangle([ox, y, ox + 278, y + 268], outline=(110, 92, 54, 255), width=1)
        # 40px HUD chip preview
        chip = Image.new("RGBA", (54, 54), (14, 14, 15, 255))
        chip.alpha_composite(em_img.resize((42, 42), Image.Resampling.LANCZOS), (6, 6))
        sheet.alpha_composite(chip, (ox + 218, y + 208))
        draw.rectangle([ox + 218, y + 208, ox + 272, y + 262], outline=(90, 74, 42, 255), width=1)
        draw.text((ox + 2, y + 274), title, fill=(236, 230, 218, 255), font=f_lbl)
        draw.text((ox + 2, y + 290), key, fill=(154, 146, 134, 255), font=f_lbl)

    # Row 4: Halo + Empty Vault + Deal Flame + Sovereign Coin + Mission Medal
    y = 1188
    draw.text((28, y), "D. PEDESTAL HALO, EMPTY VAULT & BADGE ICONS (RGBA, split checkerboard/obsidian + small-size legibility check)", fill=(208, 188, 140, 255), font=f_sec)
    y += 26
    misc_specs = [
        ("halo_market_showcase_pedestal.png", 268, "halo (512x512 RGBA)"),
        ("illus_market_empty_vault.png", 268, "empty_vault (256x256 RGBA)"),
        ("emblem_market_deal_flame.png", 220, "deal_flame (128x128 RGBA)"),
        ("icon_market_sovereign_coin.png", 220, "sovereign_coin (128x128 RGBA)"),
        ("icon_market_mission_medal.png", 220, "mission_medal (128x128 RGBA)"),
    ]
    ox = 28
    for key, bw, lbl in misc_specs:
        bh = 256
        box = _make_split_bg(bw, bh, checker_sz=14)
        im, _ = assets[key]
        disp = min(bw - 24, bh - 24)
        box.alpha_composite(im.resize((disp, disp), Image.Resampling.LANCZOS), ((bw - disp) // 2, (bh - disp) // 2))
        sheet.alpha_composite(box, (ox, y))
        draw.rectangle([ox, y, ox + bw, y + bh], outline=(110, 92, 54, 255), width=1)
        if im.width <= 128:
            # Show 32px and 20px icon check in corner
            chip = Image.new("RGBA", (88, 44), (16, 16, 18, 255))
            chip.alpha_composite(im.resize((32, 32), Image.Resampling.LANCZOS), (8, 6))
            chip.alpha_composite(im.resize((20, 20), Image.Resampling.LANCZOS), (54, 12))
            sheet.alpha_composite(chip, (ox + bw - 94, y + bh - 50))
            draw.rectangle([ox + bw - 94, y + bh - 50, ox + bw - 6, y + bh - 6], outline=(90, 74, 42, 255), width=1)
        draw.text((ox + 2, y + bh + 6), lbl, fill=(236, 230, 218, 255), font=f_lbl)
        ox += bw + 60 if bw == 268 else bw + 72

    out_path.parent.mkdir(parents=True, exist_ok=True)
    sheet.convert("RGB").save(out_path, "PNG")


# ---------------------------------------------------------------------------
# Entry Point
# ---------------------------------------------------------------------------


def print_asset_stats(name: str, img: Image.Image, border: tuple[int, int, int, int], guid: str) -> None:
    arr = np.asarray(img)
    rgb = arr[..., :3].astype(np.float32)
    b_minus_r = rgb[..., 2] - rgb[..., 0]
    dark_blue = int(((rgb.max(axis=-1) <= 130) & (b_minus_r > 3.0)).sum())
    if img.mode == "RGBA":
        a = arr[..., 3]
        corner_a = max(int(a[0, 0]), int(a[0, -1]), int(a[-1, 0]), int(a[-1, -1]))
        zero_rgb_bad = int(((a == 0) & (arr[..., :3].max(axis=-1) > 0)).sum())
        trans_pct = 100.0 * float((a == 0).sum()) / float(a.size)
        opaque_pct = 100.0 * float((a >= 250).sum()) / float(a.size)
        print(
            f"  {name:42s} {img.width}x{img.height} RGBA  "
            f"trans={trans_pct:5.1f}% opaque={opaque_pct:5.1f}% cornerA={corner_a} "
            f"badZeroRGB={zero_rgb_bad} darkBluePx={dark_blue} border={border} guid={guid}"
        )
    else:
        lum = luminance(rgb)
        print(
            f"  {name:42s} {img.width}x{img.height} RGB   "
            f"meanLum={lum.mean():5.1f} maxB-R={b_minus_r.max():4.1f} "
            f"darkBluePx={dark_blue} guid={guid}"
        )


def main() -> None:
    ap = argparse.ArgumentParser(description="Build 15 AAA Global Market v2 raster visual assets + .meta")
    ap.add_argument("--src-dir", type=Path, default=DEFAULT_ARTIFACT_DIR, help="Directory with source JPGs")
    ap.add_argument(
        "--qa-out",
        type=Path,
        default=DEFAULT_ARTIFACT_DIR / "market_master_assets_qa.png",
        help="Path for composite QA contact sheet PNG",
    )
    args = ap.parse_args()

    src_dir: Path = args.src_dir
    for key, fname in SOURCE_FILES.items():
        if not (src_dir / fname).is_file():
            raise FileNotFoundError(f"Missing source image for '{key}': {src_dir / fname}")

    OUT_DIR.mkdir(parents=True, exist_ok=True)

    # Build all 15 assets in memory first
    shell_img, shell_border = build_frame_shell_9s(src_dir)
    card_img, card_border = build_frame_card_9s(src_dir)
    tab_img, tab_border = build_frame_tab_active_9s(src_dir)
    ranks = build_rank_emblems(src_dir)

    # (filename, image, max_texture_size, alpha_is_transparency, sprite_border)
    outputs: list[tuple[str, Image.Image, int, bool, tuple[int, int, int, int]]] = [
        ("bg_market_grand_bazaar.png", build_bg_grand_bazaar(src_dir), 2048, False, (0, 0, 0, 0)),
        ("bg_market_featured_banner.png", build_bg_featured_banner(src_dir), 1024, False, (0, 0, 0, 0)),
        ("frame_market_shell_9s.png", shell_img, 2048, True, shell_border),
        ("frame_market_card_9s.png", card_img, 1024, True, card_border),
        ("frame_market_tab_active_9s.png", tab_img, 1024, True, tab_border),
        ("halo_market_showcase_pedestal.png", build_halo_showcase_pedestal(src_dir), 512, True, (0, 0, 0, 0)),
    ]
    for rname, rimg in ranks:
        outputs.append((rname, rimg, 256, True, (0, 0, 0, 0)))
    outputs.extend([
        ("emblem_market_deal_flame.png", build_deal_flame(src_dir), 128, True, (0, 0, 0, 0)),
        ("icon_market_sovereign_coin.png", build_sovereign_coin(src_dir), 128, True, (0, 0, 0, 0)),
        ("icon_market_mission_medal.png", build_mission_medal(src_dir), 128, True, (0, 0, 0, 0)),
        ("illus_market_empty_vault.png", build_empty_vault(src_dir), 256, True, (0, 0, 0, 0)),
    ])

    assert len(outputs) == 15, f"Expected 15 outputs, got {len(outputs)}"

    our_metas = {OUT_DIR / f"{name}.meta" for name, *_ in outputs}
    existing = collect_all_existing_guids(exclude_paths=our_metas)
    used_guids = set(existing.keys())
    print(f"Scanned {len(used_guids)} existing GUIDs across Game/Assets/**/*.meta")

    qa_map: dict[str, tuple[Image.Image, tuple[int, int, int, int]]] = {}
    for name, img, max_sz, has_alpha, border in outputs:
        out_png = OUT_DIR / name
        out_meta = OUT_DIR / f"{name}.meta"
        img.save(out_png, "PNG", optimize=True)
        guid = pick_unique_guid(name, out_meta, used_guids)
        out_meta.write_text(
            sprite_meta_text(guid, max_sz, has_alpha, border),
            encoding="utf-8",
            newline="\n",
        )
        print_asset_stats(name, img, border, guid)
        qa_map[name] = (img, border)

    build_qa_sheet(qa_map, args.qa_out)
    print(f"\nSaved QA contact sheet: {args.qa_out}")


if __name__ == "__main__":
    main()
