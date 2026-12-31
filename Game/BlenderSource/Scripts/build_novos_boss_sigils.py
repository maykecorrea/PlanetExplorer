"""
Builds 7 bespoke 512x512 RGBA arcane sigils for DriveBosses Wave 2 (db_122..db_128)
plus Unity Sprite .png.meta files (zero GUID collisions) and a visual QA sheet.

Rendered at 4x supersampling (2048x2048 -> 512x512 LANCZOS) with scipy SDF embossing,
multi-octave painterly fBm modulation, faceted crystal shading, glowing multi-sigma bloom,
atmospheric radial mist alpha, and zero dark fringes on transparent edges.

Outputs:
  Game/Assets/Resources/Textures/UI/DriveBosses/Sigils/vfx_db_sigil_<boss_id>.png (+ .meta)
  /tmp/nb_sigils_qa.png (QA contact sheet over obsidian and checker backgrounds)

Pure ASCII / LF. Zero Skills/ directory creation. Zero Unicode emojis.
"""
import glob
import hashlib
import math
import os
import re
import numpy as np
from PIL import Image, ImageDraw, ImageFont
from scipy import ndimage

REPO_ROOT = "/home/antigravity/maykecorrea/PlanetExplorer"
SIGILS_DIR = os.path.join(
    REPO_ROOT, "Game/Assets/Resources/Textures/UI/DriveBosses/Sigils"
)
TEMPLATE_META = os.path.join(
    SIGILS_DIR, "vfx_db_sigil_db_110_capitao_nevoa.png.meta"
)
QA_OUT = "/tmp/nb_sigils_qa.png"

HI = 2048  # 4x supersampled canvas
OUT = 512  # final texture dimension
CX = HI * 0.5
CY = HI * 0.5
R_PX = HI * 0.5  # radius 1.0 in normalized coords

# Normalized coordinate grids computed once
_YY, _XX = np.mgrid[0:HI, 0:HI].astype(np.float32)
NX = (_XX - (HI - 1) * 0.5) / (HI * 0.5)
NY = (_YY - (HI - 1) * 0.5) / (HI * 0.5)
NR = np.sqrt(NX * NX + NY * NY)
NTH = np.arctan2(NY, NX)


# ---------------------------------------------------------------------------
# Color, math, and noise helpers
# ---------------------------------------------------------------------------

def hex_rgb(h):
    h = h.lstrip("#")
    return np.array(
        [int(h[0:2], 16), int(h[2:4], 16), int(h[4:6], 16)], dtype=np.float32
    ) / 255.0


def smoothstep(edge0, edge1, x):
    denom = edge1 - edge0
    if abs(denom) < 1e-6:
        return (np.asarray(x) >= edge0).astype(np.float32)
    t = np.clip((x - edge0) / denom, 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def mix_rgb(c0, c1, t):
    t_arr = np.asarray(t, dtype=np.float32)
    if t_arr.ndim == 2:
        t_arr = t_arr[:, :, None]
    c0_a = np.asarray(c0, dtype=np.float32)
    c1_a = np.asarray(c1, dtype=np.float32)
    if c0_a.ndim == 1:
        c0_a = c0_a[None, None, :]
    if c1_a.ndim == 1:
        c1_a = c1_a[None, None, :]
    return c0_a * (1.0 - t_arr) + c1_a * t_arr


def fbm_grid(seed, size=HI, octaves=(8, 16, 32, 64, 128), weights=(0.38, 0.27, 0.18, 0.11, 0.06)):
    """Fast smooth multi-octave value noise in [0, 1] with zero visible tiling."""
    rng = np.random.default_rng(seed)
    acc = np.zeros((size, size), dtype=np.float32)
    wsum = 0.0
    for grid, w in zip(octaves, weights):
        g = rng.random((grid, grid), dtype=np.float32)
        im = Image.fromarray((g * 255.0).astype(np.uint8), mode="L").resize(
            (size, size), Image.Resampling.BICUBIC
        )
        acc += (np.asarray(im, dtype=np.float32) / 255.0) * w
        wsum += w
    acc /= max(1e-6, wsum)
    lo, hi = float(acc.min()), float(acc.max())
    return (acc - lo) / max(1e-5, hi - lo)


def radial_noise(seed, freq_r=14, freq_t=24, size=HI):
    """Domain-warped swirling polar fBm for misty arcane halos."""
    f1 = fbm_grid(seed, size, (6, 12, 24, 48), (0.45, 0.28, 0.17, 0.10))
    f2 = fbm_grid(seed + 91, size, (10, 20, 40, 80), (0.40, 0.30, 0.20, 0.10))
    ang_k = max(1, int(round(freq_t * 0.25)))
    ang_w = np.sin(NTH * ang_k + f1 * 5.2 + NR * freq_r * 0.6) * 0.5 + 0.5
    return np.clip(0.55 * f1 + 0.28 * f2 + 0.17 * ang_w, 0.0, 1.0)


def px(nx, ny):
    """Convert normalized [-1, 1] coordinates to HI canvas pixel tuple."""
    return (CX + nx * R_PX, CY + ny * R_PX)


def new_mask():
    return Image.new("L", (HI, HI), 0)


def mask_arr(im):
    return np.asarray(im, dtype=np.float32) / 255.0


def soft_max(*arrs):
    out = arrs[0].copy()
    for a in arrs[1:]:
        out = np.maximum(out, a)
    return out


# ---------------------------------------------------------------------------


def fast_edt(binary_mask):
    h, w = binary_mask.shape
    lo = np.asarray(
        Image.fromarray((binary_mask.astype(np.uint8) * 255), mode='L').resize((w // 2, h // 2), Image.Resampling.BILINEAR),
        dtype=np.uint8,
    ) > 127
    d_lo = ndimage.distance_transform_edt(lo).astype(np.float32) * 2.0
    return np.asarray(
        Image.fromarray(d_lo, mode='F').resize((w, h), Image.Resampling.BILINEAR),
        dtype=np.float32,
    )

def fast_blur(arr, sigma):
    if sigma <= 0.0:
        return arr
    if sigma >= 14.0:
        scale = 4
    elif sigma >= 6.0:
        scale = 2
    else:
        return ndimage.gaussian_filter(arr, sigma=sigma)
    h, w = arr.shape
    lo = np.asarray(
        Image.fromarray(arr.astype(np.float32), mode='F').resize((w // scale, h // scale), Image.Resampling.BILINEAR),
        dtype=np.float32,
    )
    bl = ndimage.gaussian_filter(lo, sigma=sigma / scale)
    return np.asarray(
        Image.fromarray(bl.astype(np.float32), mode='F').resize((w, h), Image.Resampling.BILINEAR),
        dtype=np.float32,
    )

# Compositing Canvas (linear-ish float32 RGBA, straight alpha)
# ---------------------------------------------------------------------------

class SigilCanvas:
    """High-precision float32 RGBA compositor operating at HI x HI."""

    def __init__(self):
        self.rgb = np.zeros((HI, HI, 3), dtype=np.float32)
        self.a = np.zeros((HI, HI), dtype=np.float32)

    def over(self, rgb, alpha):
        """Standard Porter-Duff Source-Over compositing."""
        al = np.clip(alpha, 0.0, 1.0).astype(np.float32)
        col = np.clip(rgb, 0.0, 1.0).astype(np.float32)
        if col.ndim == 1:
            col = np.broadcast_to(col[None, None, :], (HI, HI, 3))
        out_a = al + self.a * (1.0 - al)
        safe = np.maximum(out_a, 1e-6)
        self.rgb = (
            col * al[:, :, None] + self.rgb * (self.a * (1.0 - al))[:, :, None]
        ) / safe[:, :, None]
        self.a = out_a

    def screen_add(self, rgb, strength):
        """Additive/screen luminous energy glow preserving clean straight alpha."""
        s = np.clip(strength, 0.0, 2.0).astype(np.float32)
        col = np.clip(rgb, 0.0, 1.0).astype(np.float32)
        if col.ndim == 1:
            col = np.broadcast_to(col[None, None, :], (HI, HI, 3))
        add_a = np.clip(s, 0.0, 1.0)
        # Screen-style brightness blend weighted by existing visibility
        premul_dst = np.clip(self.rgb * self.a[:, :, None], 0.0, 1.0)
        glow_rgb = np.clip(col * s[:, :, None], 0.0, 1.0)
        # True screen blend: strict identity when s == 0, vibrant highlights with zero mud
        premul_out = np.clip(1.0 - (1.0 - premul_dst) * (1.0 - glow_rgb), 0.0, 1.0)
        out_a = np.clip(self.a + add_a * (1.0 - self.a * 0.65), 0.0, 1.0)
        safe = np.maximum(out_a, 1e-6)
        self.rgb = np.clip(premul_out / safe[:, :, None], 0.0, 1.0)
        self.a = out_a

    def shadow(self, mask, blur_sigma=16.0, offset_x=0.0, offset_y=10.0, opacity=0.40, color=(0.06, 0.03, 0.10)):
        sh = fast_blur(np.clip(mask, 0.0, 1.0), blur_sigma)
        if abs(offset_x) > 0.1 or abs(offset_y) > 0.1:
            sh = ndimage.shift(sh, (offset_y, offset_x), order=1, mode="constant", cval=0.0)
        self.over(np.array(color, dtype=np.float32), sh * (opacity * 0.58))

    def paint_bevel(
        self,
        mask,
        col_dark,
        col_mid,
        col_hi,
        bevel_px=11.0,
        edge_px=3.2,
        fbm_med=None,
        fbm_fine=None,
        light_dir=(-0.55, -0.72),
        cast_shadow=True,
        shadow_op=0.52,
        shadow_sigma=14.0,
        rim_col=None,
        rim_strength=0.55,
        opacity=1.0,
        metallic=0.55,
    ):
        """Renders a carved, directional-lit beveled metallic/stone/chitin relief."""
        m = np.clip(mask, 0.0, 1.0).astype(np.float32)
        if m.max() < 1e-3:
            return
        if cast_shadow:
            self.shadow(m, blur_sigma=shadow_sigma, offset_x=0.0, offset_y=7.0, opacity=shadow_op)

        dist = fast_edt(m > 0.35)
        # Smooth interior height dome
        h = smoothstep(0.0, bevel_px, dist)
        gy, gx = np.gradient(ndimage.gaussian_filter(h, sigma=1.4))
        gn = np.sqrt(gx * gx + gy * gy + 0.08 * 0.08)
        nx_s = -gx / gn
        ny_s = -gy / gn
        nz_s = 0.08 / gn

        lx, ly = light_dir
        lz = 0.48
        ln = math.sqrt(lx * lx + ly * ly + lz * lz)
        lx, ly, lz = lx / ln, ly / ln, lz / ln

        ndotl = np.clip(nx_s * lx + ny_s * ly + nz_s * lz, 0.0, 1.0)
        # Subtle Blinn-Phong specular glint
        hx, hy, hz = lx, ly, lz + 1.0
        hn = math.sqrt(hx * hx + hy * hy + hz * hz)
        spec = np.power(np.clip((nx_s * hx + ny_s * hy + nz_s * hz) / hn, 0.0, 1.0), 10.0 + 14.0 * metallic)

        # Painterly patina & brushed grain variation
        pat = 0.5 if fbm_med is None else fbm_med
        gr = 0.5 if fbm_fine is None else fbm_fine
        shade = np.clip(0.28 + 0.58 * ndotl + 0.26 * h + (pat - 0.5) * 0.26 + (gr - 0.5) * 0.12, 0.0, 1.0)

        col_low = mix_rgb(col_dark, col_mid, smoothstep(0.02, 0.48, shade))
        col_out = mix_rgb(col_low, col_hi, smoothstep(0.52, 0.96, shade) * 0.88 + spec * 0.72)

        # Bright chiselled rim highlight right inside the silhouette edge
        if rim_col is not None:
            rim = np.exp(-((dist - edge_px * 0.72) ** 2) / max(1.0, (edge_px * 0.68) ** 2))
            rim *= np.clip(0.55 + 0.65 * ndotl, 0.35, 1.2)
            col_out = mix_rgb(col_out, rim_col, np.clip(rim * rim_strength, 0.0, 0.95))

        # Slight inner ridge glow on very thin strokes
        thin_ridge = np.exp(-((dist - 1.8) ** 2) / 3.2) * 0.22 * (1.0 - smoothstep(bevel_px * 0.8, bevel_px * 1.8, dist))
        col_out = np.clip(col_out + np.asarray(col_hi)[None, None, :] * thin_ridge[:, :, None], 0.0, 1.0)

        self.over(col_out, m * opacity)

    def paint_glow_stroke(
        self,
        mask,
        mid_col,
        core_col=None,
        halo_col=None,
        tight_sigma=4.0,
        mid_sigma=14.0,
        wide_sigma=42.0,
        halo_strength=0.62,
        mid_strength=0.80,
        core_strength=1.0,
        flicker=None,
    ):
        """Paints vibrant luminous runes/filigree with colored bloom and hot core."""
        m = np.clip(mask, 0.0, 1.0).astype(np.float32)
        if m.max() < 1e-3:
            return
        if core_col is None:
            core_col = np.clip(np.asarray(mid_col) * 0.45 + 0.55, 0.0, 1.0)
        if halo_col is None:
            halo_col = mid_col
        flk = 1.0 if flicker is None else (0.78 + 0.44 * flicker)

        if wide_sigma > 0 and halo_strength > 0:
            w_blur = fast_blur(m, wide_sigma) * halo_strength * flk
            self.screen_add(halo_col, w_blur)
        if mid_sigma > 0 and mid_strength > 0:
            m_blur = fast_blur(m, mid_sigma) * mid_strength * flk
            self.screen_add(mid_col, m_blur)
        if tight_sigma > 0:
            t_blur = fast_blur(m, tight_sigma) * 0.65 * flk
            self.screen_add(mix_rgb(mid_col, core_col, 0.45), t_blur)

        # Crisp core stroke via Source-Over so fine glyphs stay razor-sharp
        dist = fast_edt(m > 0.35)
        hot = smoothstep(0.5, 4.5, dist)
        c_col = mix_rgb(mid_col, core_col, 0.35 + 0.65 * hot)
        self.over(c_col, np.clip(m * core_strength, 0.0, 1.0))

    def paint_mist_base(self, col_inner, col_outer, col_rim_glow, fbm_swirl, alpha_peak=0.56, r_inner=0.0, r_outer=0.92, center_hole_r=0.0):
        """Atmospheric translucent smoky backdrop matching db_110..db_121 parity."""
        t_rad = smoothstep(r_inner, r_outer, NR)
        mist_col = mix_rgb(col_inner, col_outer, t_rad)
        # Soft luminous rim ring near the outer edge
        edge_band = np.exp(-((NR - (r_outer - 0.08)) ** 2) / (0.09 ** 2))
        mist_col = mix_rgb(mist_col, col_rim_glow, edge_band * 0.48)
        # Swirling smoky alpha variation
        swirl_a = 0.42 + 0.78 * fbm_swirl
        env = smoothstep(0.975, 0.85, NR)
        if center_hole_r > 0.0:
            env *= smoothstep(center_hole_r * 0.65, center_hole_r * 1.18, NR)
        alpha = np.clip(env * swirl_a * alpha_peak, 0.0, 0.88)
        self.over(mist_col, alpha)

    def paint_crystal(self, poly_pts, apex_pt, col_dark, col_mid, col_hi, col_edge, fbm_fine, opacity=1.0):
        """Paints a faceted luminous crystal polygon with internal refraction planes."""
        m_im = new_mask()
        dr = ImageDraw.Draw(m_im)
        dr.polygon([px(x, y) for x, y in poly_pts], fill=255)
        m = mask_arr(m_im)
        if m.max() < 1e-3:
            return
        # Shadow underneath
        self.shadow(m, blur_sigma=14.0, offset_x=0.0, offset_y=8.0, opacity=0.50)

        ax, ay = apex_pt
        col_buf = np.zeros((HI, HI, 3), dtype=np.float32)
        n = len(poly_pts)
        # Precompute facet luminance with directional lighting
        for i in range(n):
            p1 = poly_pts[i]
            p2 = poly_pts[(i + 1) % n]
            fm = new_mask()
            ImageDraw.Draw(fm).polygon([px(ax, ay), px(*p1), px(*p2)], fill=255)
            fa = mask_arr(fm)
            cx_f = (ax + p1[0] + p2[0]) / 3.0 - ax
            cy_f = (ay + p1[1] + p2[1]) / 3.0 - ay
            ang = math.atan2(cy_f, cx_f)
            # Alternating bright/deep facets biased toward top-left light (-2.2 rad)
            lit = 0.5 + 0.44 * math.cos(ang + 2.2) + 0.14 * ((i % 2) * 2 - 1)
            lit = max(0.05, min(0.98, lit))
            fc = col_dark * (1.0 - lit) + col_hi * lit if lit > 0.55 else col_dark * (1.0 - lit * 1.4) + col_mid * (lit * 1.4)
            col_buf = col_buf * (1.0 - fa[:, :, None]) + fc[None, None, :] * fa[:, :, None]

        # Internal mottled crystalline glow
        dist = fast_edt(m > 0.4)
        inner_glow = smoothstep(0.0, 26.0, dist)
        col_buf = mix_rgb(col_buf, col_hi, (fbm_fine * 0.30 + inner_glow * 0.18))

        # Crisp white-tinted facet ridge lines
        ridge_im = new_mask()
        rdr = ImageDraw.Draw(ridge_im)
        for p in poly_pts:
            rdr.line([px(ax, ay), px(*p)], fill=235, width=4)
        rdr.polygon([px(x, y) for x, y in poly_pts], outline=255, width=6)
        rm = mask_arr(ridge_im)
        col_buf = mix_rgb(col_buf, col_edge, np.clip(rm * 0.92, 0.0, 1.0))

        self.over(col_buf, m * opacity)
        # Subtle outward crystal glow halo
        self.screen_add(col_edge, fast_blur(rm, 8.0) * 0.36)

    def finalize_radial_rgba(self, fade_start=0.895, fade_end=0.982, boost_sat=1.08):
        """
        Applies clean radial feathering to zero before square edges, slightly enriches
        saturation, bleeds glow RGB outward into transparent pixels (no dark fringes),
        and downsamples 4x (2048 -> 512) with LANCZOS.
        """
        rad_mask = smoothstep(fade_end, fade_start, NR)
        alpha = np.clip(self.a * rad_mask, 0.0, 1.0)

        rgb = np.clip(self.rgb, 0.0, 1.0)
        if abs(boost_sat - 1.0) > 1e-3:
            lum = (0.299 * rgb[:, :, 0] + 0.587 * rgb[:, :, 1] + 0.114 * rgb[:, :, 2])[:, :, None]
            rgb = np.clip(lum + (rgb - lum) * boost_sat, 0.0, 1.0)

        rgb_bled = rgb

        rgba_hi = np.dstack([rgb_bled, alpha])
        # Guarantee absolute 0 on corners and max 1.0 peak alpha
        if rgba_hi[:, :, 3].max() > 0.01:
            peak = float(np.percentile(rgba_hi[:, :, 3][rgba_hi[:, :, 3] > 0.5], 99.0)) if np.any(rgba_hi[:, :, 3] > 0.5) else float(rgba_hi[:, :, 3].max())
            if peak < 0.995:
                rgba_hi[:, :, 3] = np.clip(rgba_hi[:, :, 3] / max(peak, 1e-4), 0.0, 1.0)

        hi_im = Image.fromarray((np.clip(rgba_hi, 0.0, 1.0) * 255.0 + 0.5).astype(np.uint8), mode="RGBA")
        # Premultiplied-safe downsample prevents fringe bleeding from fully transparent RGB
        arr = np.asarray(hi_im, dtype=np.float32) / 255.0
        a_ch = arr[:, :, 3:4]
        pm = np.concatenate([arr[:, :, :3] * a_ch, a_ch], axis=2)
        out_pm = np.stack([
            np.asarray(
                Image.fromarray((np.clip(pm[:, :, c], 0.0, 1.0) * 255.0 + 0.5).astype(np.uint8), mode="L")
                .resize((OUT, OUT), Image.Resampling.LANCZOS),
                dtype=np.float32,
            ) / 255.0
            for c in range(4)
        ], axis=2)
        oa = out_pm[:, :, 3:4]
        safe = np.maximum(oa, 1e-5)
        orgb = np.clip(out_pm[:, :, :3] / safe, 0.0, 1.0)
        # Re-bleed RGB on final 512 where alpha == 0
        vis_lo = oa[:, :, 0] > 0.004
        if np.any(vis_lo) and not np.all(vis_lo):
            _, inds_lo = ndimage.distance_transform_edt(~vis_lo, return_indices=True)
            orgb = np.where(vis_lo[:, :, None], orgb, orgb[inds_lo[0], inds_lo[1]])

        # Force exact clean 0 corner margin
        yy_lo, xx_lo = np.mgrid[0:OUT, 0:OUT].astype(np.float32)
        r_lo = np.sqrt(((xx_lo - (OUT - 1) * 0.5) / (OUT * 0.5)) ** 2 + ((yy_lo - (OUT - 1) * 0.5) / (OUT * 0.5)) ** 2)
        oa_ch = oa[:, :, 0] * smoothstep(0.992, 0.968, r_lo)
        oa_ch[r_lo >= 0.992] = 0.0
        oa_u8 = np.clip(oa_ch * 255.0 + 0.5, 0, 255).astype(np.uint8)
        oa_u8[0, 0] = oa_u8[0, -1] = oa_u8[-1, 0] = oa_u8[-1, -1] = 0
        orgb_u8 = np.clip(orgb * 255.0 + 0.5, 0, 255).astype(np.uint8)
        return Image.fromarray(np.dstack([orgb_u8, oa_u8]), mode="RGBA")


# ---------------------------------------------------------------------------
# Vector geometry & ornament primitives
# ---------------------------------------------------------------------------

def rot_pt(x, y, ang):
    c, s = math.cos(ang), math.sin(ang)
    return (x * c - y * s, x * s + y * c)


def poly_regular(cx, cy, radius, sides, rot=0.0):
    return [
        (cx + math.cos(rot + 2.0 * math.pi * k / sides) * radius,
         cy + math.sin(rot + 2.0 * math.pi * k / sides) * radius)
        for k in range(sides)
    ]


def draw_ring(dr, r_norm, width_px, fill=255):
    rr = r_norm * R_PX
    dr.ellipse([CX - rr, CY - rr, CX + rr, CY + rr], outline=fill, width=max(1, int(width_px)))


def draw_arc_norm(dr, r_norm, deg0, deg1, width_px, cx=0.0, cy=0.0, fill=255, steps=96):
    pts = []
    for k in range(steps + 1):
        a = math.radians(deg0 + (deg1 - deg0) * (k / steps))
        pts.append(px(cx + math.cos(a) * r_norm, cy + math.sin(a) * r_norm))
    dr.line(pts, fill=fill, width=max(1, int(width_px)), joint="curve")


def draw_ring_ticks(dr, r0, r1, count, width_px, phase=0.0, major_every=0, major_len=0.02, fill=255):
    for i in range(count):
        a = phase + 2.0 * math.pi * i / count
        extra = major_len if (major_every > 0 and i % major_every == 0) else 0.0
        w = int(width_px * (1.55 if extra > 0 else 1.0))
        dr.line([
            px(math.cos(a) * (r0 - extra * 0.4), math.sin(a) * (r0 - extra * 0.4)),
            px(math.cos(a) * (r1 + extra), math.sin(a) * (r1 + extra)),
        ], fill=fill, width=max(1, w))


def bezier_pts(p0, p1, p2, p3, steps=48):
    pts = []
    for i in range(steps + 1):
        t = i / steps
        mt = 1.0 - t
        x = mt**3 * p0[0] + 3 * mt**2 * t * p1[0] + 3 * mt * t**2 * p2[0] + t**3 * p3[0]
        y = mt**3 * p0[1] + 3 * mt**2 * t * p1[1] + 3 * mt * t**2 * p2[1] + t**3 * p3[1]
        pts.append((x, y))
    return pts


def draw_tapered_ribbon(dr, pts, w_start, w_end, fill=255):
    """Draws a smooth tapering curved blade/horn/tendril polygon along pts."""
    n = len(pts)
    left, right = [], []
    for i, (x, y) in enumerate(pts):
        t = i / max(1, n - 1)
        x0, y0 = pts[max(0, i - 1)]
        x1, y1 = pts[min(n - 1, i + 1)]
        dx, dy = x1 - x0, y1 - y0
        ln = max(1e-6, math.hypot(dx, dy))
        nx_v, ny_v = -dy / ln, dx / ln
        hw = 0.5 * (w_start * (1.0 - t) + w_end * t)
        left.append(px(x + nx_v * hw, y + ny_v * hw))
        right.append(px(x - nx_v * hw, y - ny_v * hw))
    dr.polygon(left + list(reversed(right)), fill=fill)


def draw_carved_rune(dr, cx, cy, angle, size, glyph_idx, width_px=7, fill=255):
    """Draws distinct angular elder-script rune glyphs (zero Unicode fonts)."""
    segs_library = [
        [((-0.5, -1), (-0.5, 1)), ((-0.5, -0.8), (0.6, -0.2)), ((-0.5, -0.1), (0.55, 0.45))],
        [((-0.45, -1), (-0.45, 1)), ((-0.45, -0.9), (0.55, -0.2)), ((0.55, -0.2), (-0.45, 0.45)), ((0.0, 0.2), (0.55, 1))],
        [((0, -1), (0, 1)), ((-0.6, -0.5), (0, -0.95)), ((0, -0.95), (0.6, -0.5)), ((-0.55, 0.25), (0.55, -0.25))],
        [((-0.6, -1), (0.6, 1)), ((0.6, -1), (-0.6, 1)), ((0, -1), (0, 1))],
        [((-0.55, -1), (-0.55, 1)), ((0.55, -1), (0.55, 1)), ((-0.55, -0.5), (0.55, 0.5)), ((-0.55, 0.5), (0.55, -0.5))],
        [((0, -1), (0.65, 0)), ((0.65, 0), (0, 1)), ((0, 1), (-0.65, 0)), ((-0.65, 0), (0, -1)), ((0, -0.5), (0, 0.5))],
        [((-0.5, -1), (-0.5, 1)), ((-0.5, 0.0), (0.5, -0.9)), ((-0.5, 0.0), (0.55, 0.95))],
        [((0, -1), (0, 1)), ((-0.6, -0.3), (0.6, -0.3)), ((-0.4, 0.4), (0, 0.95)), ((0.4, 0.4), (0, 0.95))],
        [((-0.6, -0.9), (0.6, -0.9)), ((0, -0.9), (0, 1)), ((-0.45, 0.2), (0.45, -0.2))],
        [((-0.55, -0.9), (0.55, -0.2)), ((0.55, -0.2), (-0.55, 0.35)), ((-0.55, 0.35), (0.55, 1.0))],
        [((-0.55, -1), (-0.55, 1)), ((0.55, -1), (0.55, 1)), ((-0.55, -0.1), (0.55, -0.1)), ((0, -1), (0, 0.45))],
        [((-0.6, 0.9), (0, -1)), ((0, -1), (0.6, 0.9)), ((-0.45, 0.25), (0.45, 0.25))],
    ]
    segs = segs_library[glyph_idx % len(segs_library)]
    ca, sa = math.cos(angle), math.sin(angle)
    for (x0, y0), (x1, y1) in segs:
        sx0, sy0 = x0 * size, y0 * size
        sx1, sy1 = x1 * size, y1 * size
        p0 = (cx + sx0 * ca - sy0 * sa, cy + sx0 * sa + sy0 * ca)
        p1 = (cx + sx1 * ca - sy1 * sa, cy + sx1 * sa + sy1 * ca)
        dr.line([px(*p0), px(*p1)], fill=fill, width=max(1, int(width_px)))


def draw_abyssal_glyph(dr, cx, cy, angle, size, glyph_idx, width_px=6, fill=255):
    """Curved crescent-and-star liturgical glyphs for the Abyssal Priest."""
    kind = glyph_idx % 8
    ca, sa = math.cos(angle), math.sin(angle)

    def xform(x, y):
        sx, sy = x * size, y * size
        return px(cx + sx * ca - sy * sa, cy + sx * sa + sy * ca)

    def rot_dot(lx, ly, r=0.14):
        dpts = [xform(lx + r * math.cos(t), ly + r * math.sin(t)) for t in np.linspace(0, 2 * math.pi, 14)]
        dr.polygon(dpts, fill=fill)

    # Central spine or crescent
    if kind in (0, 3, 6):
        pts = [xform(0.42 * math.cos(t), 0.85 * math.sin(t)) for t in np.linspace(-2.2, 2.2, 18)]
        dr.line(pts, fill=fill, width=width_px, joint="curve")
        rot_dot(-0.07, 0.01, 0.15)
    elif kind in (1, 4):
        pts = [xform(0.45 * math.sin(t), -0.9 + 1.8 * (t / math.pi)) for t in np.linspace(0, math.pi, 18)]
        dr.line(pts, fill=fill, width=width_px, joint="curve")
        dr.line([xform(-0.5, 0), xform(0.5, 0)], fill=fill, width=max(1, width_px - 1))
        rot_dot(0.0, -0.91, 0.14)
    elif kind in (2, 7):
        apts = [xform(0.55 * math.cos(t), 0.70 * math.sin(t)) for t in np.linspace(math.radians(20), math.radians(340), 22)]
        dr.line(apts, fill=fill, width=width_px, joint="curve")
        dr.line([xform(0, -1.05), xform(0, 1.05)], fill=fill, width=max(1, width_px - 1))
    else:
        dr.polygon([xform(0, -0.95), xform(0.48, 0), xform(0, 0.95), xform(-0.48, 0)], outline=fill, width=width_px)
        rot_dot(0.0, 0.0, 0.14)


def add_lightning_bolt(dr, p0, p1, rng, depth=5, spread=0.055, width_px=8, branches=True, fill=255):
    """Recursive midpoint-displaced energy crack/lightning."""
    pts = [p0, p1]
    cur_spread = spread
    for _ in range(depth):
        new_pts = [pts[0]]
        for i in range(len(pts) - 1):
            a, b = pts[i], pts[i + 1]
            dx, dy = b[0] - a[0], b[1] - a[1]
            ln = max(1e-6, math.hypot(dx, dy))
            nx_v, ny_v = -dy / ln, dx / ln
            disp = rng.uniform(-cur_spread, cur_spread)
            mid = ((a[0] + b[0]) * 0.5 + nx_v * disp, (a[1] + b[1]) * 0.5 + ny_v * disp)
            new_pts.append(mid)
            new_pts.append(b)
            if branches and ln > 0.11 and rng.random() < 0.25:
                ang = math.atan2(dy, dx) + rng.choice([-1, 1]) * rng.uniform(0.45, 0.95)
                bl = ln * rng.uniform(0.45, 0.72)
                bp1 = (mid[0] + math.cos(ang) * bl, mid[1] + math.sin(ang) * bl)
                add_lightning_bolt(dr, mid, bp1, rng, depth=max(1, depth - 2), spread=cur_spread * 0.55,
                                   width_px=max(2, int(width_px * 0.55)), branches=False, fill=fill)
        pts = new_pts
        cur_spread *= 0.52
    dr.line([px(x, y) for x, y in pts], fill=fill, width=max(2, int(width_px)), joint="curve")


def draw_scale_shield(dr, cx, cy, angle, rx, ry, fill=255):
    """Sharp gothic pointed dragon-scale chevron oriented outward along angle."""
    local_pts = [
        (rx * 1.45, 0.0),
        (rx * 0.42, -ry * 0.62),
        (-rx * 0.42, -ry * 0.88),
        (-rx * 0.92, -ry * 0.52),
        (-rx * 0.58, 0.0),
        (-rx * 0.92, ry * 0.52),
        (-rx * 0.42, ry * 0.88),
        (rx * 0.42, ry * 0.62),
    ]
    pts = []
    for lx, ly in local_pts:
        ox, oy = rot_pt(lx, ly, angle)
        pts.append(px(cx + ox, cy + oy))
    dr.polygon(pts, fill=fill)


# ---------------------------------------------------------------------------
# 1. db_122_pangolim_forja (#A855F7 / #C48A3A)
#    Interlocking hexagonal bronze scale plates + violet forge-core rune ring
#    + anvil shards.
# ---------------------------------------------------------------------------

def build_db_122_pangolim_forja():
    c = SigilCanvas()
    fbm_m = fbm_grid(1221)
    fbm_f = fbm_grid(1222, octaves=(16, 32, 64, 128, 256), weights=(0.30, 0.25, 0.20, 0.15, 0.10))
    swirl = radial_noise(1223, freq_r=10, freq_t=18)
    rng = np.random.default_rng(1220)

    violet = hex_rgb("#A855F7")
    violet_hi = hex_rgb("#F0D0FF")
    violet_dk = hex_rgb("#3C1666")
    bronze = hex_rgb("#C48A3A")
    bronze_hi = hex_rgb("#F5D18A")
    bronze_dk = hex_rgb("#3E250E")
    amber_rim = hex_rgb("#FFBA62")

    # Atmospheric violet forge smoke
    c.paint_mist_base(violet * 0.55, violet_dk * 0.7 + bronze * 0.18, bronze * 0.85, swirl, alpha_peak=0.58, r_outer=0.93)

    # Outer forged bronze rim frame with 12 armor lugs
    rim_m = new_mask()
    rdr = ImageDraw.Draw(rim_m)
    draw_ring(rdr, 0.86, 46, 255)
    draw_ring(rdr, 0.79, 18, 255)
    for k in range(12):
        a = k * math.pi / 6.0
        lug = [
            rot_pt(0.84, -0.048, a),
            rot_pt(0.92, -0.032, a),
            rot_pt(0.935, 0.0, a),
            rot_pt(0.92, 0.032, a),
            rot_pt(0.84, 0.048, a),
        ]
        rdr.polygon([px(x, y) for x, y in lug], fill=255)
    c.paint_bevel(mask_arr(rim_m), bronze_dk, bronze, bronze_hi, bevel_px=12.0, fbm_med=fbm_m, fbm_fine=fbm_f,
                  rim_col=amber_rim, rim_strength=0.65, metallic=0.82)

    # Interlocking violet magma fissures glowing between the hex armor plates
    seam_m = new_mask()
    sdr = ImageDraw.Draw(seam_m)
    draw_ring(sdr, 0.70, 14, 255)
    draw_ring(sdr, 0.61, 14, 255)
    for k in range(18):
        a = k * (2.0 * math.pi / 18.0)
        sdr.line([px(math.cos(a) * 0.55, math.sin(a) * 0.55), px(math.cos(a) * 0.83, math.sin(a) * 0.83)], fill=255, width=10)
    c.paint_glow_stroke(mask_arr(seam_m), violet, violet_hi, violet, tight_sigma=5, mid_sigma=16, wide_sigma=40,
                        halo_strength=0.65, mid_strength=0.82, flicker=fbm_m)

    # Two staggered rings of interlocking hexagonal bronze scale plates
    for ring_idx, (r_plate, n_plates, hex_r, phase) in enumerate([(0.735, 18, 0.088, 0.0), (0.635, 18, 0.080, math.pi / 18.0)]):
        plate_m = new_mask()
        pdr = ImageDraw.Draw(plate_m)
        riv_m = new_mask()
        rvdr = ImageDraw.Draw(riv_m)
        for k in range(n_plates):
            a = phase + k * (2.0 * math.pi / n_plates)
            cx_h, cy_h = math.cos(a) * r_plate, math.sin(a) * r_plate
            pts = poly_regular(cx_h, cy_h, hex_r, 6, rot=a)
            pdr.polygon([px(x, y) for x, y in pts], fill=255)
            # Subtle inner notch rivet on each hex plate
            rc = px(cx_h * 0.99, cy_h * 0.99)
            rvdr.ellipse([rc[0] - 8, rc[1] - 8, rc[0] + 8, rc[1] + 8], fill=255)
        shade_boost = 0.92 if ring_idx == 0 else 1.04
        c.paint_bevel(mask_arr(plate_m), bronze_dk, bronze * shade_boost, bronze_hi,
                      bevel_px=13.0, edge_px=3.0, fbm_med=fbm_m, fbm_fine=fbm_f,
                      shadow_op=0.64, shadow_sigma=12.0, rim_col=amber_rim, rim_strength=0.58, metallic=0.88)
        # Tiny violet-forged rivet glow dots
        c.paint_glow_stroke(mask_arr(riv_m), violet, violet_hi, violet, tight_sigma=2.5, mid_sigma=7, wide_sigma=16,
                            halo_strength=0.35, mid_strength=0.45, core_strength=0.88)

    # Glowing violet forge-core rune ring (r=0.44..0.56)
    rune_bg = new_mask()
    rbdr = ImageDraw.Draw(rune_bg)
    draw_ring(rbdr, 0.565, 16, 255)
    draw_ring(rbdr, 0.435, 16, 255)
    c.paint_bevel(mask_arr(rune_bg), bronze_dk, bronze, bronze_hi, bevel_px=9.0, fbm_med=fbm_m, fbm_fine=fbm_f,
                  rim_col=violet_hi, rim_strength=0.45, metallic=0.85)

    runes_m = new_mask()
    rndr = ImageDraw.Draw(runes_m)
    draw_ring(rndr, 0.50, 5, 180)
    for k in range(24):
        a = k * (2.0 * math.pi / 24.0)
        draw_carved_rune(rndr, math.cos(a) * 0.50, math.sin(a) * 0.50, a + math.pi * 0.5, 0.036, k + 2, width_px=7)
    c.paint_glow_stroke(mask_arr(runes_m), violet, violet_hi, violet, tight_sigma=4, mid_sigma=13, wide_sigma=36,
                        halo_strength=0.72, mid_strength=0.92, flicker=fbm_m)

    # 6 Radiating beveled bronze & violet anvil-shard spikes
    shard_metal = new_mask()
    s_dr = ImageDraw.Draw(shard_metal)
    shard_core = new_mask()
    sc_dr = ImageDraw.Draw(shard_core)
    for k in range(6):
        a = -math.pi * 0.5 + k * math.pi / 3.0
        # Outer anvil-head spear shard
        outer_p = [
            rot_pt(0.41, 0.0, a),
            rot_pt(0.56, -0.058, a),
            rot_pt(0.75, -0.078, a),
            rot_pt(0.84, -0.038, a),
            rot_pt(0.96, 0.0, a),
            rot_pt(0.84, 0.038, a),
            rot_pt(0.75, 0.078, a),
            rot_pt(0.56, 0.058, a),
        ]
        s_dr.polygon([px(x, y) for x, y in outer_p], fill=255)
        # Inner glowing violet fuller slot
        inner_p = [
            rot_pt(0.47, 0.0, a),
            rot_pt(0.67, -0.028, a),
            rot_pt(0.88, 0.0, a),
            rot_pt(0.67, 0.028, a),
        ]
        sc_dr.polygon([px(x, y) for x, y in inner_p], fill=255)
    c.paint_bevel(mask_arr(shard_metal), bronze_dk, bronze, bronze_hi, bevel_px=15.0, edge_px=3.5,
                  fbm_med=fbm_m, fbm_fine=fbm_f, shadow_op=0.68, shadow_sigma=16.0,
                  rim_col=bronze_hi, rim_strength=0.72, metallic=0.92)
    c.paint_glow_stroke(mask_arr(shard_core), violet, violet_hi, violet, tight_sigma=4, mid_sigma=14, wide_sigma=38,
                        halo_strength=0.75, mid_strength=0.92)

    # Central interlocking 7-hex armored pangolin core medallion
    hex_frame = new_mask()
    hfdr = ImageDraw.Draw(hex_frame)
    draw_ring(hfdr, 0.38, 12, 255)
    hfdr.polygon([px(x, y) for x, y in poly_regular(0.0, 0.0, 0.355, 6, rot=-math.pi * 0.5)], fill=255)
    c.paint_bevel(mask_arr(hex_frame), bronze_dk, bronze * 0.9, bronze_hi, bevel_px=16.0,
                  fbm_med=fbm_m, fbm_fine=fbm_f, rim_col=amber_rim, rim_strength=0.62, metallic=0.88)

    # 6 glowing fractured violet energy veins radiating from heart to outer hexes
    veins = new_mask()
    vdr = ImageDraw.Draw(veins)
    for k in range(6):
        a = -math.pi * 0.5 + k * math.pi / 3.0
        add_lightning_bolt(vdr, (0.0, 0.0), (math.cos(a) * 0.35, math.sin(a) * 0.35), rng, depth=4, spread=0.025, width_px=9)
    # Central hero glowing violet forge hex-crystal
    c.paint_glow_stroke(mask_arr(veins), violet, violet_hi, violet, tight_sigma=5, mid_sigma=18, wide_sigma=46,
                        halo_strength=0.85, mid_strength=1.0)
    core_hex = poly_regular(0.0, 0.0, 0.21, 6, rot=-math.pi * 0.5)
    c.paint_crystal(core_hex, (0.0, 0.0), violet_dk, violet, violet_hi, np.array([1.0, 0.92, 1.0], np.float32), fbm_f)

    # Small anvil emblem etched cleanly across the crystal heart
    anvil = new_mask()
    adr = ImageDraw.Draw(anvil)
    anvil_pts = [
        (-0.105, -0.055), (0.095, -0.055), (0.14, -0.028), (0.072, 0.008),
        (0.048, 0.052), (0.092, 0.088), (-0.092, 0.088), (-0.048, 0.052),
        (-0.070, 0.002), (-0.135, -0.022),
    ]
    adr.polygon([px(x, y) for x, y in anvil_pts], fill=255)
    c.paint_bevel(mask_arr(anvil), bronze_dk, bronze, bronze_hi, bevel_px=8.0, edge_px=2.5,
                  fbm_med=fbm_m, fbm_fine=fbm_f, rim_col=bronze_hi, rim_strength=0.8, metallic=0.95, shadow_op=0.72)

    return c.finalize_radial_rgba(boost_sat=1.10)


# ---------------------------------------------------------------------------
# 2. db_123_sacerdote_abissal (#E0B14A / #4B3A6B)
#    Twin golden hierophant astrolabe arcs + obsidian crescent eye +
#    abyssal script halo.
# ---------------------------------------------------------------------------

def build_db_123_sacerdote_abissal():
    c = SigilCanvas()
    fbm_m = fbm_grid(1231)
    fbm_f = fbm_grid(1232, octaves=(16, 32, 64, 128, 256), weights=(0.30, 0.25, 0.20, 0.15, 0.10))
    swirl = radial_noise(1233, freq_r=8, freq_t=14)

    gold = hex_rgb("#E0B14A")
    gold_hi = hex_rgb("#FFF0B8")
    gold_dk = hex_rgb("#4B3310")
    abyss = hex_rgb("#4B3A6B")
    abyss_glow = hex_rgb("#8B6EC4")
    abyss_hi = hex_rgb("#D8C6FF")
    obsidian = hex_rgb("#161024")

    # Rich mystic indigo-violet smoky halo with golden rim sheen
    c.paint_mist_base(abyss_glow * 0.72, abyss * 0.90, gold * 0.85, swirl, alpha_peak=0.64, r_outer=0.94)

    # Outer abyssal script halo (double gilded ring + flowing curved glyphs)
    outer_gold = new_mask()
    odr = ImageDraw.Draw(outer_gold)
    draw_ring(odr, 0.90, 14, 255)
    draw_ring(odr, 0.87, 6, 255)
    draw_ring(odr, 0.77, 12, 255)
    draw_ring_ticks(odr, 0.87, 0.90, 96, 3, major_every=8, major_len=0.015)
    c.paint_bevel(mask_arr(outer_gold), gold_dk, gold, gold_hi, bevel_px=6.5, fbm_med=fbm_m, fbm_fine=fbm_f,
                  rim_col=gold_hi, rim_strength=0.65, metallic=0.92)

    script_m = new_mask()
    scdr = ImageDraw.Draw(script_m)
    for k in range(28):
        a = k * (2.0 * math.pi / 28.0)
        draw_abyssal_glyph(scdr, math.cos(a) * 0.822, math.sin(a) * 0.822, a + math.pi * 0.5, 0.032, k, width_px=5)
    c.paint_glow_stroke(mask_arr(script_m), gold * 0.85 + abyss_glow * 0.25, gold_hi, abyss_glow,
                        tight_sigma=3.5, mid_sigma=12, wide_sigma=30, halo_strength=0.58, mid_strength=0.72, flicker=fbm_m)

    # Faint abyssal constellation rays radiating softly behind the astrolabe
    rays_m = new_mask()
    radr = ImageDraw.Draw(rays_m)
    for k in range(16):
        a = k * math.pi / 8.0
        r0 = 0.28
        r1 = 0.76 if k % 2 == 0 else 0.64
        radr.line([px(math.cos(a) * r0, math.sin(a) * r0), px(math.cos(a) * r1, math.sin(a) * r1)], fill=255, width=4 if k % 2 else 7)
    c.paint_glow_stroke(mask_arr(rays_m), abyss_glow, abyss_hi, abyss_glow,
                        tight_sigma=4, mid_sigma=15, wide_sigma=38, halo_strength=0.55, mid_strength=0.62, core_strength=0.55)

    # Twin golden hierophant astrolabe arcs (sweeping intersecting eccentric circles + crescents)
    astro_m = new_mask()
    adr = ImageDraw.Draw(astro_m)
    # Main equatorial tilted rings forming classic celestial astrolabe
    for cx_o, cy_o, rad_o, w_o in [
        (-0.145, 0.0, 0.615, 16),
        (0.145, 0.0, 0.615, 16),
        (0.0, -0.14, 0.54, 11),
        (0.0, 0.14, 0.54, 11),
        (0.0, 0.0, 0.68, 12),
        (0.0, 0.0, 0.43, 14),
    ]:
        rx_p = rad_o * R_PX
        cx_p, cy_p = px(cx_o, cy_o)
        adr.ellipse([cx_p - rx_p, cy_p - rx_p, cx_p + rx_p, cy_p + rx_p], outline=255, width=w_o)
    # Fine celestial degree ticks on outer twin arcs
    for deg in range(0, 360, 10):
        a = math.radians(deg)
        for sign in (-1.0, 1.0):
            cx_o = sign * 0.145
            p0 = (cx_o + math.cos(a) * 0.59, math.sin(a) * 0.59)
            p1 = (cx_o + math.cos(a) * 0.62, math.sin(a) * 0.62)
            if math.hypot(*p1) < 0.765:
                adr.line([px(*p0), px(*p1)], fill=255, width=3)
    c.paint_bevel(mask_arr(astro_m), gold_dk, gold, gold_hi, bevel_px=6.8, edge_px=2.4,
                  fbm_med=fbm_m, fbm_fine=fbm_f, rim_col=gold_hi, rim_strength=0.72, metallic=0.95, shadow_op=0.58)
    # Subtle golden gleam along the astrolabe lines
    c.screen_add(gold, fast_blur(mask_arr(astro_m), 10.0) * 0.34)

    # 4 Cardinal Hierophant Mitre/Spear finials with glowing violet jewel beads
    fin_m = new_mask()
    fdr = ImageDraw.Draw(fin_m)
    gems_pts = []
    for k in range(4):
        a = -math.pi * 0.5 + k * math.pi * 0.5
        sp = [
            rot_pt(0.68, -0.042, a),
            rot_pt(0.79, -0.068, a),
            rot_pt(0.955, 0.0, a),
            rot_pt(0.79, 0.068, a),
            rot_pt(0.68, 0.042, a),
        ]
        fdr.polygon([px(x, y) for x, y in sp], fill=255)
        gems_pts.append((rot_pt(0.79, 0.0, a), a))
    # 4 diagonal crescent star markers
    star_m = new_mask()
    stdr = ImageDraw.Draw(star_m)
    for k in range(4):
        a = math.pi * 0.25 + k * math.pi * 0.5
        sx, sy = math.cos(a) * 0.68, math.sin(a) * 0.68
        pts = []
        for j in range(8):
            sa = a + j * math.pi / 4.0
            rr = 0.062 if j % 2 == 0 else 0.020
            pts.append(px(sx + math.cos(sa) * rr, sy + math.sin(sa) * rr))
        stdr.polygon(pts, fill=255)
    c.paint_bevel(mask_arr(fin_m), gold_dk, gold, gold_hi, bevel_px=11.0, fbm_med=fbm_m, fbm_fine=fbm_f,
                  rim_col=gold_hi, rim_strength=0.75, metallic=0.95)
    c.paint_glow_stroke(mask_arr(star_m), gold, gold_hi, gold, tight_sigma=3, mid_sigma=11, wide_sigma=28,
                        halo_strength=0.65, mid_strength=0.80)
    for gp, ga in gems_pts:
        c.paint_crystal(poly_regular(gp[0], gp[1], 0.036, 4, rot=ga), gp, abyss * 0.45, abyss_glow, abyss_hi,
                        np.array([0.96, 0.90, 1.0], np.float32), fbm_f)

    # Central sculpted twin golden crescent cradle framing the Obsidian Eye
    cres_m = new_mask()
    cdr = ImageDraw.Draw(cres_m)
    outer_r = 0.365
    inner_r = 0.340
    # Top and bottom sleek pointed golden crescent-moon horns
    for sign in (-1.0, 1.0):
        outer_c = new_mask()
        ocd = ImageDraw.Draw(outer_c)
        ocd.ellipse([px(-outer_r, -outer_r + sign * 0.045), px(outer_r, outer_r + sign * 0.045)], fill=255)
        cut_c = new_mask()
        ccd = ImageDraw.Draw(cut_c)
        ccd.ellipse([px(-inner_r, -inner_r - sign * 0.055), px(inner_r, inner_r - sign * 0.055)], fill=255)
        diff = np.clip(mask_arr(outer_c) - mask_arr(cut_c), 0.0, 1.0)
        cres_arr = np.maximum(mask_arr(cres_m), diff)
        cres_m = Image.fromarray((cres_arr * 255).astype(np.uint8), mode="L")
    c.paint_bevel(mask_arr(cres_m), gold_dk, gold, gold_hi, bevel_px=13.0, edge_px=3.0,
                  fbm_med=fbm_m, fbm_fine=fbm_f, rim_col=gold_hi, rim_strength=0.80, metallic=0.96, shadow_op=0.72)

    # Central Obsidian Crescent Eye (almond eyelid + glowing abyss iris + vertical slit pupil)
    eye_pts = []
    for t in np.linspace(-1.0, 1.0, 32):
        eye_pts.append(px(t * 0.305, -0.155 * (1.0 - t * t)))
    for t in np.linspace(1.0, -1.0, 32):
        eye_pts.append(px(t * 0.305, 0.155 * (1.0 - t * t)))
    eye_m = new_mask()
    ImageDraw.Draw(eye_m).polygon(eye_pts, fill=255)
    em = mask_arr(eye_m)
    c.shadow(em, blur_sigma=18.0, offset_x=0, offset_y=6, opacity=0.75)
    # Rich obsidian-indigo sclera with subtle violet inner rim glow
    eye_dist = fast_edt(em > 0.35)
    iris_r = np.sqrt(NX * NX + NY * NY)
    eye_col = mix_rgb(abyss_glow * 0.65, obsidian, smoothstep(0.0, 32.0, eye_dist))
    eye_col = mix_rgb(eye_col, abyss_hi, np.exp(-((eye_dist - 4.0) ** 2) / 14.0) * 0.35)
    c.over(eye_col, em)

    # Golden-rimmed abyssal iris ring with radial striations
    iris_m = smoothstep(0.145, 0.132, iris_r) * em
    striation = 0.5 + 0.5 * np.sin(NTH * 24.0 + fbm_f * 3.8)
    iris_col = mix_rgb(abyss * 0.85, gold * 0.95, smoothstep(0.055, 0.125, iris_r) * (0.45 + 0.55 * striation))
    iris_col = mix_rgb(iris_col, abyss_glow * 1.15, (1.0 - smoothstep(0.04, 0.11, iris_r)) * 0.72)
    iris_col = mix_rgb(iris_col, gold_hi, np.exp(-((iris_r - 0.128) ** 2) / (0.008 ** 2)) * 0.92)
    c.over(iris_col, iris_m)
    c.screen_add(gold, np.exp(-((iris_r - 0.128) ** 2) / (0.022 ** 2)) * em * 0.55)

    # Sharp vertical obsidian slit pupil + radiant crescent reflection inside
    slit_m = new_mask()
    ImageDraw.Draw(slit_m).polygon([px(0, -0.132), px(0.032, 0.0), px(0, 0.132), px(-0.032, 0.0)], fill=255)
    c.over(np.array([0.04, 0.02, 0.08], np.float32), mask_arr(slit_m))
    # Specular star glint in upper-left of pupil
    glint_m = new_mask()
    gdr = ImageDraw.Draw(glint_m)
    gx, gy = -0.042, -0.045
    gpts = [px(gx + math.cos(j * math.pi / 4) * (0.040 if j % 2 == 0 else 0.011),
               gy + math.sin(j * math.pi / 4) * (0.040 if j % 2 == 0 else 0.011)) for j in range(8)]
    gdr.polygon(gpts, fill=255)
    c.paint_glow_stroke(mask_arr(glint_m), gold_hi, np.array([1.0, 1.0, 1.0], np.float32), gold,
                        tight_sigma=2.5, mid_sigma=8, wide_sigma=18, halo_strength=0.65, mid_strength=0.80)

    # Crisp gilded eyelid trim
    lid_m = new_mask()
    ImageDraw.Draw(lid_m).line(eye_pts + [eye_pts[0]], fill=255, width=14, joint="curve")
    c.paint_bevel(mask_arr(lid_m), gold_dk, gold, gold_hi, bevel_px=6.0, fbm_med=fbm_m, fbm_fine=fbm_f,
                  rim_col=gold_hi, rim_strength=0.85, metallic=0.96, shadow_op=0.45)

    return c.finalize_radial_rgba(boost_sat=1.10)


# ---------------------------------------------------------------------------
# 3. db_124_rainha_aracnidea (#38BDF8 / #7C3AED)
#    6-segment gossamer rift web + 6 glowing cyan spider-eye jewels +
#    chitinous fang star.
# ---------------------------------------------------------------------------

def build_db_124_rainha_aracnidea():
    c = SigilCanvas()
    fbm_m = fbm_grid(1241)
    fbm_f = fbm_grid(1242, octaves=(16, 32, 64, 128, 256), weights=(0.30, 0.25, 0.20, 0.15, 0.10))
    swirl = radial_noise(1243, freq_r=12, freq_t=18)

    cyan = hex_rgb("#38BDF8")
    cyan_hi = hex_rgb("#DCF8FF")
    violet = hex_rgb("#7C3AED")
    violet_hi = hex_rgb("#DEC8FF")
    violet_dk = hex_rgb("#241046")
    chitin_dk = hex_rgb("#160B2B")

    # Eerie violet-cyan rift mist
    c.paint_mist_base(violet * 0.65, violet_dk * 0.85 + cyan * 0.16, cyan * 0.85, swirl, alpha_peak=0.56, r_outer=0.94)

    # Outer ornate segmented brood ring
    outer_m = new_mask()
    odr = ImageDraw.Draw(outer_m)
    draw_ring(odr, 0.88, 18, 255)
    draw_ring(odr, 0.80, 10, 255)
    for k in range(6):
        a = -math.pi * 0.5 + k * math.pi / 3.0
        # Anchor clasps
        cl = [
            rot_pt(0.76, -0.045, a),
            rot_pt(0.89, -0.055, a),
            rot_pt(0.955, 0.0, a),
            rot_pt(0.89, 0.055, a),
            rot_pt(0.76, 0.045, a),
        ]
        odr.polygon([px(x, y) for x, y in cl], fill=255)
    c.paint_bevel(mask_arr(outer_m), chitin_dk, violet * 0.82, violet_hi * 0.88, bevel_px=9.0,
                  fbm_med=fbm_m, fbm_fine=fbm_f, rim_col=cyan, rim_strength=0.45, metallic=0.80)

    # 6-segment gossamer rift web (7 catenary sagging concentric silk tiers + radial silk threads)
    web_m = new_mask()
    wdr = ImageDraw.Draw(web_m)
    dew_m = new_mask()
    ddr = ImageDraw.Draw(dew_m)
    tiers = [0.24, 0.34, 0.44, 0.54, 0.64, 0.74, 0.84]
    for r_t in tiers:
        for k in range(6):
            a0 = -math.pi * 0.5 + k * math.pi / 3.0
            a1 = a0 + math.pi / 3.0
            am = 0.5 * (a0 + a1)
            p0 = (math.cos(a0) * r_t, math.sin(a0) * r_t)
            p2 = (math.cos(a1) * r_t, math.sin(a1) * r_t)
            # Catenary inward sag control point
            sag = r_t * 0.785
            pm = (math.cos(am) * sag, math.sin(am) * sag)
            pts = bezier_pts(p0, pm, pm, p2, steps=28)
            w = 5 if r_t < 0.50 else 6
            wdr.line([px(x, y) for x, y in pts], fill=235, width=w, joint="curve")
            # Fine silk dew/rift spark node at radial crossings
            dp = px(*p0)
            rr = 7 if r_t > 0.50 else 5
            ddr.ellipse([dp[0] - rr, dp[1] - rr, dp[0] + rr, dp[1] + rr], fill=255)
    # 12 secondary sub-radial gossamer threads
    for k in range(12):
        a = -math.pi * 0.5 + k * math.pi / 6.0
        wdr.line([px(math.cos(a) * 0.16, math.sin(a) * 0.16), px(math.cos(a) * 0.88, math.sin(a) * 0.88)],
                 fill=210 if k % 2 else 255, width=4 if k % 2 else 8)
    c.paint_glow_stroke(mask_arr(web_m), cyan * 0.78 + violet_hi * 0.22, cyan_hi, violet,
                        tight_sigma=3.2, mid_sigma=11, wide_sigma=30, halo_strength=0.62, mid_strength=0.72, flicker=fbm_m)
    c.paint_glow_stroke(mask_arr(dew_m), cyan_hi, np.array([1.0, 1.0, 1.0], np.float32), cyan,
                        tight_sigma=2.5, mid_sigma=8, wide_sigma=20, halo_strength=0.68, mid_strength=0.80)

    # Chitinous fang star (6 bold curved tapering mandible/fang blades in symmetrical sweeping hooks)
    fang_m = new_mask()
    fdr = ImageDraw.Draw(fang_m)
    fang_edge = new_mask()
    fedr = ImageDraw.Draw(fang_edge)
    for k in range(6):
        a = -math.pi * 0.5 + k * math.pi / 3.0 + math.pi / 6.0
        dir_sign = 1.0 if (k % 2 == 0) else -1.0
        p0 = rot_pt(0.24, -0.04 * dir_sign, a)
        p1 = rot_pt(0.45, 0.15 * dir_sign, a)
        p2 = rot_pt(0.66, 0.16 * dir_sign, a)
        p3 = rot_pt(0.79, 0.02 * dir_sign, a)
        pts = bezier_pts(p0, p1, p2, p3, steps=40)
        draw_tapered_ribbon(fdr, pts, 0.095, 0.008, fill=255)
        fedr.line([px(x, y) for x, y in pts[6:]], fill=255, width=6, joint="curve")
    c.paint_bevel(mask_arr(fang_m), chitin_dk, violet * 0.72, violet_hi * 0.90, bevel_px=15.0, edge_px=3.0,
                  fbm_med=fbm_m, fbm_fine=fbm_f, shadow_op=0.72, shadow_sigma=16.0,
                  rim_col=cyan, rim_strength=0.62, metallic=0.86)
    c.paint_glow_stroke(mask_arr(fang_edge), cyan, cyan_hi, cyan, tight_sigma=3, mid_sigma=10, wide_sigma=24,
                        halo_strength=0.58, mid_strength=0.74)

    # Central dark chitinous carapace medallion with glowing cyan rift hourglass
    car_m = new_mask()
    ImageDraw.Draw(car_m).polygon([px(x, y) for x, y in poly_regular(0.0, 0.0, 0.255, 6, rot=-math.pi * 0.5)], fill=255)
    c.paint_bevel(mask_arr(car_m), chitin_dk, violet_dk * 1.45, violet, bevel_px=16.0,
                  fbm_med=fbm_m, fbm_fine=fbm_f, shadow_op=0.78, rim_col=violet_hi, rim_strength=0.62, metallic=0.85)

    # Glowing hourglass widow/queen rift mark
    hg_m = new_mask()
    hgdr = ImageDraw.Draw(hg_m)
    for y_s in (-1.0, 1.0):
        top_curve = bezier_pts((-0.095, y_s * 0.118), (-0.040, y_s * 0.148), (0.040, y_s * 0.148), (0.095, y_s * 0.118), steps=20)
        l_side = bezier_pts((0.095, y_s * 0.118), (0.048, y_s * 0.060), (0.018, y_s * 0.025), (0.0, y_s * 0.004), steps=16)
        r_side = bezier_pts((0.0, y_s * 0.004), (-0.018, y_s * 0.025), (-0.048, y_s * 0.060), (-0.095, y_s * 0.118), steps=16)
        hgdr.polygon([px(x, y) for x, y in (top_curve + l_side + r_side)], fill=255)
    c.paint_glow_stroke(mask_arr(hg_m), cyan, cyan_hi, violet, tight_sigma=5, mid_sigma=16, wide_sigma=42,
                        halo_strength=0.92, mid_strength=1.0)
    c.paint_crystal([(0.0, -0.135), (0.052, 0.0), (0.0, 0.135), (-0.052, 0.0)], (0.0, 0.0),
                    hex_rgb('#0369A1'), cyan, cyan_hi, np.array([1.0, 1.0, 1.0], np.float32), fbm_f, opacity=0.55)

    # 6 Prominent glowing cyan spider-eye jewels mounted on beveled chitin brow bezels
    eye_bezels = new_mask()
    ebdr = ImageDraw.Draw(eye_bezels)
    eye_specs = []
    for k in range(6):
        a = -math.pi * 0.5 + k * math.pi / 3.0
        r_eye = 0.285 if k % 2 == 0 else 0.30
        er = 0.068 if k % 2 == 0 else 0.054
        ex, ey = math.cos(a) * r_eye, math.sin(a) * r_eye
        ebdr.ellipse([px(ex - er * 1.24, ey - er * 1.24), px(ex + er * 1.24, ey + er * 1.24)], fill=255)
        eye_specs.append((ex, ey, er, a))
    c.paint_bevel(mask_arr(eye_bezels), chitin_dk, violet * 0.65, violet_hi * 0.85, bevel_px=9.0,
                  fbm_med=fbm_m, fbm_fine=fbm_f, shadow_op=0.68, rim_col=cyan, rim_strength=0.45, metallic=0.88)

    for ex, ey, er, a in eye_specs:
        poly = poly_regular(ex, ey, er, 12, rot=a)
        c.paint_crystal(poly, (ex - er * 0.18, ey - er * 0.18),
                        hex_rgb("#075985"), cyan, cyan_hi, np.array([1.0, 1.0, 1.0], np.float32), fbm_f)
        # Radiant cyan eye bloom + pinpoint specular glint
        gm = new_mask()
        gdr = ImageDraw.Draw(gm)
        gdr.ellipse([px(ex - er * 0.45, ey - er * 0.45), px(ex + er * 0.45, ey + er * 0.45)], fill=255)
        c.screen_add(cyan, fast_blur(mask_arr(gm), 22.0) * 0.72)
        sp = px(ex - er * 0.26, ey - er * 0.28)
        sp_m = new_mask()
        ImageDraw.Draw(sp_m).ellipse([sp[0] - 8, sp[1] - 8, sp[0] + 8, sp[1] + 8], fill=255)
        c.over(np.array([1.0, 1.0, 1.0], np.float32), mask_arr(sp_m) * 0.95)

    return c.finalize_radial_rgba(boost_sat=1.12)


# ---------------------------------------------------------------------------
# 4. db_125_colosso_fornalha (#FF6B2B / #6E4B3A)
#    Ribbed iron furnace grate + molten ember spiral + twin curved horn-crest arcs.
# ---------------------------------------------------------------------------

def build_db_125_colosso_fornalha():
    c = SigilCanvas()
    fbm_m = fbm_grid(1251)
    fbm_f = fbm_grid(1252, octaves=(16, 32, 64, 128, 256), weights=(0.30, 0.25, 0.20, 0.15, 0.10))
    swirl = radial_noise(1253, freq_r=14, freq_t=12)
    rng = np.random.default_rng(1250)

    orange = hex_rgb("#FF6B2B")
    ember_hot = hex_rgb("#FFE596")
    lava_dk = hex_rgb("#8F1F09")
    iron = hex_rgb("#6E4B3A")
    iron_hi = hex_rgb("#BA8767")
    iron_dk = hex_rgb("#241510")

    # Sooty molten furnace heat aura
    c.paint_mist_base(orange * 0.85, lava_dk * 0.85, orange, swirl, alpha_peak=0.64, r_outer=0.94)

    # Incandescent molten furnace backing inside grate chamber
    chamber_m = smoothstep(0.56, 0.45, NR)
    magma_t = np.clip(0.35 + 0.85 * swirl - 0.55 * (NR / 0.56), 0.0, 1.0)
    magma_col = mix_rgb(lava_dk, orange, smoothstep(0.05, 0.55, magma_t))
    magma_col = mix_rgb(magma_col, ember_hot, smoothstep(0.52, 0.96, magma_t))
    c.over(magma_col, chamber_m * 0.92)
    c.screen_add(orange, chamber_m * 0.35)

    # Molten ember spiral (6 swirling turbine slag arms radiating from center)
    sp_m = new_mask()
    sdr = ImageDraw.Draw(sp_m)
    for k in range(6):
        a0 = k * math.pi / 3.0
        pts = []
        for i in range(44):
            t = i / 43.0
            rr = 0.06 + 0.72 * t
            ang = a0 + 1.95 * (t ** 1.08)
            pts.append((math.cos(ang) * rr, math.sin(ang) * rr))
        draw_tapered_ribbon(sdr, pts, 0.052, 0.010, fill=255)
    c.paint_glow_stroke(mask_arr(sp_m), orange, ember_hot, lava_dk * 1.4 + orange * 0.5,
                        tight_sigma=6, mid_sigma=18, wide_sigma=42, halo_strength=0.82, mid_strength=0.95, flicker=fbm_m)

    # Drifting bright ember sparks around the spiral
    sparks = new_mask()
    pkdr = ImageDraw.Draw(sparks)
    for _ in range(72):
        rr = rng.uniform(0.20, 0.90)
        aa = rng.uniform(0.0, 2.0 * math.pi)
        sr = rng.uniform(4, 14)
        sx, sy = px(math.cos(aa) * rr, math.sin(aa) * rr)
        pkdr.ellipse([sx - sr, sy - sr, sx + sr, sy + sr], fill=int(rng.uniform(190, 255)))
    c.paint_glow_stroke(mask_arr(sparks), orange, ember_hot, orange, tight_sigma=3, mid_sigma=10, wide_sigma=22,
                        halo_strength=0.65, mid_strength=0.78)

    # Heavy riveted iron boiler ring (8 bolted armor plates with glowing ember gaps)
    boiler_m = new_mask()
    bdr = ImageDraw.Draw(boiler_m)
    rivets_m = new_mask()
    rvdr = ImageDraw.Draw(rivets_m)
    for k in range(8):
        a0 = k * math.pi / 4.0 + 0.065
        a1 = (k + 1) * math.pi / 4.0 - 0.065
        pts = []
        for s in range(17):
            aa = a0 + (a1 - a0) * (s / 16.0)
            pts.append(px(math.cos(aa) * 0.895, math.sin(aa) * 0.895))
        for s in range(17):
            aa = a1 - (a1 - a0) * (s / 16.0)
            pts.append(px(math.cos(aa) * 0.755, math.sin(aa) * 0.755))
        bdr.polygon(pts, fill=255)
        for frac in (0.18, 0.50, 0.82):
            aa = a0 + (a1 - a0) * frac
            for rr in (0.785, 0.865):
                rp = px(math.cos(aa) * rr, math.sin(aa) * rr)
                rvdr.ellipse([rp[0] - 9, rp[1] - 9, rp[0] + 9, rp[1] + 9], fill=255)
    c.paint_bevel(mask_arr(boiler_m), iron_dk, iron, iron_hi, bevel_px=15.0, edge_px=3.5,
                  fbm_med=fbm_m, fbm_fine=fbm_f, shadow_op=0.75, rim_col=orange, rim_strength=0.52, metallic=0.82)
    c.paint_bevel(mask_arr(rivets_m), iron_dk, iron_hi * 0.85, ember_hot * 0.85, bevel_px=6.0,
                  fbm_med=fbm_m, fbm_fine=fbm_f, shadow_op=0.65, metallic=0.92)

    # Ribbed iron furnace grate (thick forged circular collar + 7 vertical curved bars + horizontal brace)
    grate_m = new_mask()
    gdr = ImageDraw.Draw(grate_m)
    draw_ring(gdr, 0.505, 42, 255)
    # 7 heavy vertical arched bars spanning the furnace opening
    for idx, x_off in enumerate((-0.36, -0.24, -0.12, 0.0, 0.12, 0.24, 0.36)):
        y_lim = math.sqrt(max(0.0, 0.495**2 - x_off**2))
        bow = x_off * 0.14
        pts = bezier_pts((x_off, -y_lim), (x_off + bow, -y_lim * 0.35), (x_off + bow, y_lim * 0.35), (x_off, y_lim), steps=28)
        w = 0.044 if idx == 3 else 0.036
        draw_tapered_ribbon(gdr, pts, w, w, fill=255)
    # Horizontal reinforcing iron strap bar
    gdr.rectangle([px(-0.495, -0.032), px(0.495, 0.032)], fill=255)
    # Center forged collar rivet disc
    gdr.ellipse([px(-0.088, -0.088), px(0.088, 0.088)], fill=255)
    # Cut small hot ember eye-slot inside center collar
    cut = new_mask()
    ImageDraw.Draw(cut).polygon([px(0, -0.048), px(0.048, 0), px(0, 0.048), px(-0.048, 0)], fill=255)
    grate_arr = np.clip(mask_arr(grate_m) - mask_arr(cut), 0.0, 1.0)
    c.paint_bevel(grate_arr, iron_dk, iron * 0.92, iron_hi, bevel_px=12.0, edge_px=2.8,
                  fbm_med=fbm_m, fbm_fine=fbm_f, shadow_op=0.82, shadow_sigma=16.0,
                  rim_col=orange * 1.0, rim_strength=0.62, metallic=0.88)
    c.paint_glow_stroke(mask_arr(cut), orange, ember_hot, orange, tight_sigma=4, mid_sigma=12, wide_sigma=28,
                        halo_strength=0.85, mid_strength=1.0)

    # Twin massive curved horn-crest arcs (upper bull-horns + lower counter tusks for strong silhouette)
    horns_m = new_mask()
    hdr = ImageDraw.Draw(horns_m)
    ribs_m = new_mask()
    rbdr = ImageDraw.Draw(ribs_m)
    for y_sign, scale in ((-1.0, 1.0), (1.0, 0.84)):
        for x_sign in (-1.0, 1.0):
            p0 = (x_sign * 0.14 * scale, y_sign * 0.43 * scale)
            p1 = (x_sign * 0.49 * scale, y_sign * 0.42 * scale)
            p2 = (x_sign * 0.74 * scale, y_sign * 0.53 * scale)
            p3 = (x_sign * 0.56 * scale, y_sign * 0.71 * scale)
            pts = bezier_pts(p0, p1, p2, p3, steps=44)
            draw_tapered_ribbon(hdr, pts, 0.115 * scale, 0.012, fill=255)
            # Transverse iron rib grooves along each horn
            for j in range(4, 38, 4):
                xa, ya = pts[j - 1]
                xb, yb = pts[j + 1]
                tx, ty = xb - xa, yb - ya
                tn = max(1e-6, math.hypot(tx, ty))
                nx_v, ny_v = -ty / tn, tx / tn
                hw = 0.52 * (0.115 * scale * (1.0 - j / 43.0) + 0.012 * (j / 43.0))
                rbdr.line([px(xa + nx_v * hw, ya + ny_v * hw), px(xa - nx_v * hw, ya - ny_v * hw)], fill=255, width=6)
    c.paint_bevel(mask_arr(horns_m), iron_dk, iron * 1.08, iron_hi, bevel_px=18.0, edge_px=3.5,
                  fbm_med=fbm_m, fbm_fine=fbm_f, shadow_op=0.78, shadow_sigma=18.0,
                  rim_col=ember_hot * 0.95, rim_strength=0.68, metallic=0.88)
    # Glowing molten cracks along the horn ribs
    rb_clip = mask_arr(ribs_m) * mask_arr(horns_m)
    c.paint_glow_stroke(rb_clip, orange, ember_hot, orange, tight_sigma=2.5, mid_sigma=7, wide_sigma=18,
                        halo_strength=0.55, mid_strength=0.72)

    return c.finalize_radial_rgba(boost_sat=1.10)


# ---------------------------------------------------------------------------
# 5. db_126_beemote_glacial (#38E8FF / #4E7A42)
#    Hexagonal glacial frost crystal + mossy rune vine ring +
#    3 radiating ice-shard crowns.
# ---------------------------------------------------------------------------

def build_db_126_beemote_glacial():
    c = SigilCanvas()
    fbm_m = fbm_grid(1261)
    fbm_f = fbm_grid(1262, octaves=(16, 32, 64, 128, 256), weights=(0.30, 0.25, 0.20, 0.15, 0.10))
    swirl = radial_noise(1263, freq_r=10, freq_t=16)

    ice = hex_rgb("#38E8FF")
    ice_hi = hex_rgb("#E2FCFF")
    ice_dk = hex_rgb("#0E4E6E")
    moss = hex_rgb("#4E7A42")
    moss_hi = hex_rgb("#88BE70")
    moss_dk = hex_rgb("#1E3618")

    # Crisp glacial cyan mist infused with mossy forest depth
    c.paint_mist_base(ice * 0.62, ice_dk * 0.68 + moss * 0.35, ice * 0.90, swirl, alpha_peak=0.58, r_outer=0.94)

    # Outer etched frost filigree circle + delicate 12-point snowflake ticks
    frost_ring = new_mask()
    frdr = ImageDraw.Draw(frost_ring)
    draw_ring(frdr, 0.85, 8, 235)
    draw_ring(frdr, 0.77, 10, 255)
    draw_ring(frdr, 0.45, 7, 235)
    draw_ring_ticks(frdr, 0.77, 0.85, 36, 4, major_every=3, major_len=0.025)
    # 3 subtle connecting triangle chords linking the 3 shard crowns
    tri_pts = poly_regular(0.0, 0.0, 0.765, 3, rot=-math.pi * 0.5)
    frdr.polygon([px(x, y) for x, y in tri_pts], outline=240, width=9)
    tri_inv = poly_regular(0.0, 0.0, 0.52, 3, rot=math.pi * 0.5)
    frdr.polygon([px(x, y) for x, y in tri_inv], outline=220, width=7)
    c.paint_glow_stroke(mask_arr(frost_ring), ice, ice_hi, ice, tight_sigma=4, mid_sigma=13, wide_sigma=32,
                        halo_strength=0.62, mid_strength=0.78, flicker=fbm_m)

    # 3 Radiating ice-shard crowns (120 deg symmetry, 5 faceted spears per crown!)
    for k in range(3):
        base_a = -math.pi * 0.5 + k * (2.0 * math.pi / 3.0)
        spear_defs = [
            (0.0, 0.96, 0.48, 0.088),
            (-0.22, 0.88, 0.50, 0.064),
            (0.22, 0.88, 0.50, 0.064),
            (-0.42, 0.79, 0.54, 0.048),
            (0.42, 0.79, 0.54, 0.048),
        ]
        for da, r_tip, r_base, hw in spear_defs:
            a = base_a + da
            rmid = r_base + (r_tip - r_base) * 0.62
            poly = [
                rot_pt(r_base, 0.0, a),
                rot_pt(rmid, -hw, a),
                rot_pt(r_tip, 0.0, a),
                rot_pt(rmid, hw, a),
            ]
            apex = rot_pt(r_base + (r_tip - r_base) * 0.48, -hw * 0.08, a)
            c.paint_crystal(poly, apex, ice_dk, ice, ice_hi, np.array([1.0, 1.0, 1.0], np.float32), fbm_f)

    # Mossy rune vine ring (braided organic gnarled green vines + sculpted leaves + frost runes)
    vine_m = new_mask()
    vdr = ImageDraw.Draw(vine_m)
    leaf_m = new_mask()
    ldr = ImageDraw.Draw(leaf_m)
    for strand in (0, 1):
        pts = []
        phase = strand * math.pi
        for i in range(180):
            t = 2.0 * math.pi * i / 179.0
            rr = 0.64 + 0.052 * math.sin(t * 6.0 + phase)
            pts.append(px(math.cos(t) * rr, math.sin(t) * rr))
        vdr.line(pts, fill=255, width=26, joint="curve")
    # Sculpted ivy/moss leaf tufts along the ring
    for k in range(24):
        a = k * (2.0 * math.pi / 24.0)
        side = 1.0 if k % 2 == 0 else -1.0
        bx = math.cos(a) * (0.64 + 0.03 * side)
        by = math.sin(a) * (0.64 + 0.03 * side)
        draw_scale_shield(ldr, bx, by, a + side * 0.95, 0.058, 0.026)
    c.paint_bevel(mask_arr(vine_m), moss_dk, moss, moss_hi, bevel_px=13.0, edge_px=3.0,
                  fbm_med=fbm_m, fbm_fine=fbm_f, shadow_op=0.68, rim_col=ice * 0.85, rim_strength=0.35, metallic=0.25)
    c.paint_bevel(mask_arr(leaf_m), moss_dk, moss * 1.08, moss_hi, bevel_px=9.0,
                  fbm_med=fbm_m, fbm_fine=fbm_f, shadow_op=0.55, rim_col=ice_hi, rim_strength=0.30, metallic=0.20)

    # 9 glowing cyan rune stones tucked cleanly inside the vine loops
    rune_m = new_mask()
    rndr = ImageDraw.Draw(rune_m)
    stone_m = new_mask()
    stdr = ImageDraw.Draw(stone_m)
    for k in range(9):
        a = -math.pi * 0.5 + k * (2.0 * math.pi / 9.0) + math.pi / 9.0
        sx, sy = math.cos(a) * 0.64, math.sin(a) * 0.64
        stdr.polygon([px(x, y) for x, y in poly_regular(sx, sy, 0.048, 6, rot=a)], fill=255)
        draw_carved_rune(rndr, sx, sy, a + math.pi * 0.5, 0.028, k * 3 + 1, width_px=5)
    c.paint_bevel(mask_arr(stone_m), moss_dk, moss_dk * 0.6 + ice_dk * 0.9, moss_hi * 0.65, bevel_px=8.0,
                  fbm_med=fbm_m, fbm_fine=fbm_f, shadow_op=0.65, metallic=0.35)
    c.paint_glow_stroke(mask_arr(rune_m), ice, ice_hi, ice, tight_sigma=3, mid_sigma=10, wide_sigma=26,
                        halo_strength=0.72, mid_strength=0.90)

    # Mossy cradle roots gripping the central frost crystal
    cradle_m = new_mask()
    cdr = ImageDraw.Draw(cradle_m)
    for k in range(6):
        a = math.pi / 6.0 + k * math.pi / 3.0
        p0 = rot_pt(0.24, -0.05, a)
        p1 = rot_pt(0.37, -0.09, a)
        p2 = rot_pt(0.45, 0.0, a)
        p3 = rot_pt(0.36, 0.09, a)
        pts = bezier_pts(p0, p1, p2, p3, steps=24)
        draw_tapered_ribbon(cdr, pts, 0.048, 0.016, fill=255)
    c.paint_bevel(mask_arr(cradle_m), moss_dk, moss, moss_hi, bevel_px=10.0,
                  fbm_med=fbm_m, fbm_fine=fbm_f, shadow_op=0.68, rim_col=ice_hi, rim_strength=0.35, metallic=0.22)

    # Hero central hexagonal glacial frost crystal + 6 dendritic snowflake arms
    dend = new_mask()
    ddr = ImageDraw.Draw(dend)
    for k in range(6):
        a = -math.pi * 0.5 + k * math.pi / 3.0
        ddr.line([px(0, 0), px(math.cos(a) * 0.43, math.sin(a) * 0.43)], fill=255, width=10)
        for rr, bl in ((0.27, 0.085), (0.36, 0.065)):
            bx, by = math.cos(a) * rr, math.sin(a) * rr
            for sgn in (-1.0, 1.0):
                ba = a + sgn * 0.85
                ddr.line([px(bx, by), px(bx + math.cos(ba) * bl, by + math.sin(ba) * bl)], fill=255, width=6)
    c.paint_glow_stroke(mask_arr(dend), ice, ice_hi, ice, tight_sigma=4, mid_sigma=14, wide_sigma=36,
                        halo_strength=0.75, mid_strength=0.90)

    hero_hex = poly_regular(0.0, 0.0, 0.295, 6, rot=-math.pi * 0.5)
    c.paint_crystal(hero_hex, (0.0, 0.0), ice_dk, ice, ice_hi, np.array([1.0, 1.0, 1.0], np.float32), fbm_f)
    inner_hex = poly_regular(0.0, 0.0, 0.145, 6, rot=0.0)
    c.paint_crystal(inner_hex, (-0.015, -0.015), ice * 0.72, ice_hi * 0.92, np.array([1.0, 1.0, 1.0], np.float32),
                    np.array([1.0, 1.0, 1.0], np.float32), fbm_f)

    return c.finalize_radial_rgba(boost_sat=1.10)


# ---------------------------------------------------------------------------
# 6. db_127_hidra_tri_elemental (#22D3EE / #FF6B2B / #34D399)
#    HERO Tri-part elemental mandala: 3 intertwined dragon-scale arcs in
#    Fire amber, Frost cyan, and Venom emerald converging on a blazing cyan core!
# ---------------------------------------------------------------------------

def build_db_127_hidra_tri_elemental():
    c = SigilCanvas()
    fbm_m = fbm_grid(1271)
    fbm_f = fbm_grid(1272, octaves=(16, 32, 64, 128, 256), weights=(0.30, 0.25, 0.20, 0.15, 0.10))
    swirl = radial_noise(1273, freq_r=12, freq_t=18)

    frost = hex_rgb("#22D3EE")
    frost_hi = hex_rgb("#E0FBFF")
    frost_dk = hex_rgb("#084A63")

    fire = hex_rgb("#FF6B2B")
    fire_hi = hex_rgb("#FFE596")
    fire_dk = hex_rgb("#5A1608")

    venom = hex_rgb("#34D399")
    venom_hi = hex_rgb("#D8FFEA")
    venom_dk = hex_rgb("#0A422B")

    elements = [
        # (start_angle_rad, dk, mid, hi, label)
        (-math.pi * 0.5, frost_dk, frost, frost_hi, "frost"),
        (-math.pi * 0.5 + 2.0 * math.pi / 3.0, fire_dk, fire, fire_hi, "fire"),
        (-math.pi * 0.5 + 4.0 * math.pi / 3.0, venom_dk, venom, venom_hi, "venom"),
    ]

    # Tri-sector atmospheric mist blending seamlessly into cyan center
    d_ang = np.mod(NTH + math.pi * 0.5 + math.pi / 3.0, 2.0 * math.pi)
    w_frost = np.exp(-((np.minimum(np.abs(d_ang - math.pi / 3.0), 2 * math.pi - np.abs(d_ang - math.pi / 3.0))) ** 2) / 0.85)
    w_fire = np.exp(-((np.minimum(np.abs(d_ang - math.pi), 2 * math.pi - np.abs(d_ang - math.pi))) ** 2) / 0.85)
    w_venom = np.exp(-((np.minimum(np.abs(d_ang - 5 * math.pi / 3.0), 2 * math.pi - np.abs(d_ang - 5 * math.pi / 3.0))) ** 2) / 0.85)
    wsum = np.maximum(w_frost + w_fire + w_venom, 1e-4)
    sec_rgb = (w_frost[:, :, None] * frost[None, None, :] + w_fire[:, :, None] * fire[None, None, :] + w_venom[:, :, None] * venom[None, None, :]) / wsum[:, :, None]
    mist_rgb = mix_rgb(frost * 0.85, sec_rgb * 0.80, smoothstep(0.18, 0.72, NR))
    mist_a = smoothstep(0.975, 0.84, NR) * (0.40 + 0.75 * swirl) * 0.60
    c.over(mist_rgb, mist_a)

    # Outer tri-elemental segmented arcane ring with sector runes
    for idx, (a0, dk, mid, hi, kind) in enumerate(elements):
        deg0 = math.degrees(a0) - 56.0
        deg1 = math.degrees(a0) + 56.0
        rm = new_mask()
        rdr = ImageDraw.Draw(rm)
        draw_arc_norm(rdr, 0.885, deg0, deg1, 18, fill=255)
        draw_arc_norm(rdr, 0.775, deg0, deg1, 14, fill=255)
        c.paint_bevel(mask_arr(rm), dk, mid * 0.86, hi, bevel_px=8.0, fbm_med=fbm_m, fbm_fine=fbm_f,
                      rim_col=hi, rim_strength=0.72, metallic=0.80)
        # Elemental runes along each sector
        gr = new_mask()
        gdr = ImageDraw.Draw(gr)
        for j in range(6):
            ra = math.radians(deg0 + 11.0 + j * 18.0)
            draw_carved_rune(gdr, math.cos(ra) * 0.830, math.sin(ra) * 0.830, ra + math.pi * 0.5, 0.032, idx * 4 + j, width_px=6)
        c.paint_glow_stroke(mask_arr(gr), mid, hi, mid, tight_sigma=3.5, mid_sigma=12, wide_sigma=30,
                            halo_strength=0.70, mid_strength=0.88, flicker=fbm_m)

    # 3 Ornate dragon-fang divider medallions between elemental sectors
    med_m = new_mask()
    mdr = ImageDraw.Draw(med_m)
    for idx, (a0, dk, mid, hi, kind) in enumerate(elements):
        da = a0 + math.pi / 3.0
        p = [
            rot_pt(0.73, -0.042, da),
            rot_pt(0.84, -0.068, da),
            rot_pt(0.95, 0.0, da),
            rot_pt(0.84, 0.068, da),
            rot_pt(0.73, 0.042, da),
        ]
        mdr.polygon([px(x, y) for x, y in p], fill=255)
    c.paint_bevel(mask_arr(med_m), hex_rgb("#1B1626"), hex_rgb("#68708A"), hex_rgb("#E8F2FF"),
                  bevel_px=11.0, fbm_med=fbm_m, fbm_fine=fbm_f, rim_col=frost_hi, rim_strength=0.58, metallic=0.92)

    # Inner energy rings beneath the 3 dragon arcs
    ir_m = new_mask()
    irdr = ImageDraw.Draw(ir_m)
    draw_ring(irdr, 0.44, 9, 240)
    draw_ring(irdr, 0.30, 8, 255)
    c.paint_glow_stroke(mask_arr(ir_m), frost, frost_hi, frost, tight_sigma=4, mid_sigma=14, wide_sigma=36,
                        halo_strength=0.65, mid_strength=0.82)

    # 3 GRAND INTERTWINED DRAGON-SCALE ARCS spiraling into the blazing cyan core!
    # Pass 1: luminous sweeping body spines + elemental aura plumes (flame / ice / venom)
    for idx, (a0, dk, mid, hi, kind) in enumerate(elements):
        pts = []
        for i in range(64):
            t = i / 63.0
            # Graceful logarithmic-style spiral from r=0.73 inward to r=0.22
            rr = 0.725 - 0.505 * (t ** 0.92) + 0.045 * math.sin(t * math.pi)
            ang = a0 - 1.98 * t - 0.14 * math.sin(t * math.pi * 2.0)
            pts.append((math.cos(ang) * rr, math.sin(ang) * rr))

        # Back glow ribbon
        glow_rib = new_mask()
        draw_tapered_ribbon(ImageDraw.Draw(glow_rib), pts, 0.092, 0.055, fill=255)
        c.screen_add(mid, fast_blur(mask_arr(glow_rib), 28.0) * 0.62)

        # Elemental spine fins/plumes along the outer curve of each dragon arc
        fin_m = new_mask()
        fdr = ImageDraw.Draw(fin_m)
        for j in range(4, 54, 5):
            x, y = pts[j]
            x1, y1 = pts[j + 2]
            tang = math.atan2(y1 - y, x1 - x)
            out_a = tang + math.pi * 0.55
            scale_len = (0.095 if kind == "frost" else 0.088) * (1.0 - 0.35 * (j / 58.0))
            if kind == "fire":
                # Sweeping flame plume
                fp = bezier_pts(
                    (x, y),
                    (x + math.cos(out_a - 0.3) * scale_len * 0.8, y + math.sin(out_a - 0.3) * scale_len * 0.8),
                    (x + math.cos(out_a - 0.85) * scale_len * 1.15, y + math.sin(out_a - 0.85) * scale_len * 1.15),
                    (x + math.cos(out_a - 1.15) * scale_len * 1.35, y + math.sin(out_a - 1.15) * scale_len * 1.35),
                    steps=16,
                )
                draw_tapered_ribbon(fdr, fp, 0.044, 0.004, fill=255)
            elif kind == "frost":
                # Razor icicle crystal spike
                tip = (x + math.cos(out_a - 0.45) * scale_len * 1.25, y + math.sin(out_a - 0.45) * scale_len * 1.25)
                b1 = (x + math.cos(tang) * 0.025, y + math.sin(tang) * 0.025)
                b2 = (x - math.cos(tang) * 0.025, y - math.sin(tang) * 0.025)
                fdr.polygon([px(*b1), px(*tip), px(*b2)], fill=255)
            else:
                # Curved venom barb + glowing spore tip
                bp = bezier_pts(
                    (x, y),
                    (x + math.cos(out_a - 0.25) * scale_len * 0.7, y + math.sin(out_a - 0.25) * scale_len * 0.7),
                    (x + math.cos(out_a - 0.6) * scale_len, y + math.sin(out_a - 0.6) * scale_len),
                    (x + math.cos(out_a - 0.95) * scale_len * 1.18, y + math.sin(out_a - 0.95) * scale_len * 1.18),
                    steps=16,
                )
                draw_tapered_ribbon(fdr, bp, 0.032, 0.006, fill=255)
                tp = px(*bp[-1])
                fdr.ellipse([tp[0] - 9, tp[1] - 9, tp[0] + 9, tp[1] + 9], fill=255)
        c.paint_glow_stroke(mask_arr(fin_m), mid, hi, mid, tight_sigma=3.5, mid_sigma=12, wide_sigma=28,
                            halo_strength=0.68, mid_strength=0.86, flicker=fbm_m)

        # Solid armored dragon body ribbon underneath individual scales
        body_m = new_mask()
        draw_tapered_ribbon(ImageDraw.Draw(body_m), pts, 0.078, 0.048, fill=255)
        c.paint_bevel(mask_arr(body_m), dk, mid * 0.78, hi, bevel_px=13.0, edge_px=2.8,
                      fbm_med=fbm_m, fbm_fine=fbm_f, shadow_op=0.72, shadow_sigma=16.0,
                      rim_col=hi, rim_strength=0.70, metallic=0.86)

        # Dense fierce overlapping dragon chevron-scales with crisp individual ridges!
        sc_m = new_mask()
        scdr = ImageDraw.Draw(sc_m)
        crease_m = new_mask()
        crdr = ImageDraw.Draw(crease_m)
        for j in range(0, 58, 3):
            x, y = pts[j]
            x1, y1 = pts[min(63, j + 2)]
            tang = math.atan2(y1 - y, x1 - x)
            t = j / 63.0
            rx_s = 0.040 * (1.0 - 0.28 * t)
            ry_s = 0.056 * (1.0 - 0.28 * t)
            draw_scale_shield(scdr, x, y, tang, rx_s, ry_s, fill=255)
            p_tip = (x + math.cos(tang) * rx_s * 1.42, y + math.sin(tang) * rx_s * 1.42)
            p_l = (x + math.cos(tang) * rx_s * 0.36 - math.sin(tang) * (-ry_s * 0.62),
                   y + math.sin(tang) * rx_s * 0.36 + math.cos(tang) * (-ry_s * 0.62))
            p_r = (x + math.cos(tang) * rx_s * 0.36 - math.sin(tang) * (ry_s * 0.62),
                   y + math.sin(tang) * rx_s * 0.36 + math.cos(tang) * (ry_s * 0.62))
            crdr.line([px(*p_l), px(*p_tip), px(*p_r)], fill=255, width=4)
        sc_arr = np.clip(mask_arr(sc_m) - mask_arr(crease_m) * 0.72, 0.0, 1.0)
        c.paint_bevel(sc_arr, dk * 0.85, mid * 0.94, hi, bevel_px=9.0, edge_px=2.0,
                      fbm_med=fbm_m, fbm_fine=fbm_f, shadow_op=0.48, shadow_sigma=8.0,
                      rim_col=hi, rim_strength=0.80, metallic=0.92)

        # Fierce horned dragon crest-head converging on the blazing cyan core
        hx, hy = pts[-1]
        hx0, hy0 = pts[-5]
        ha = math.atan2(hy - hy0, hx - hx0)
        def hpt(lx, ly):
            ox, oy = rot_pt(lx, ly, ha)
            return (hx + ox, hy + oy)
        head_m = new_mask()
        hdr2 = ImageDraw.Draw(head_m)
        hdr2.polygon([px(*hpt(0.085, 0.0)), px(*hpt(0.015, -0.042)), px(*hpt(-0.088, -0.068)),
                      px(*hpt(-0.032, -0.022)), px(*hpt(-0.052, 0.0)), px(*hpt(-0.032, 0.022)),
                      px(*hpt(-0.088, 0.068)), px(*hpt(0.015, 0.042))], fill=255)
        c.paint_bevel(mask_arr(head_m), dk * 0.85, mid, hi, bevel_px=8.0, edge_px=2.2,
                      fbm_med=fbm_m, fbm_fine=fbm_f, shadow_op=0.65, rim_col=hi, rim_strength=0.90, metallic=0.95)
        eye_h = new_mask()
        ImageDraw.Draw(eye_h).polygon([px(*hpt(0.035, 0.0)), px(*hpt(0.008, -0.013)), px(*hpt(-0.012, 0.0)), px(*hpt(0.008, 0.013))], fill=255)
        c.paint_glow_stroke(mask_arr(eye_h), hi, np.array([1.0, 1.0, 1.0], np.float32), mid,
                            tight_sigma=2.5, mid_sigma=7, wide_sigma=18, halo_strength=0.80, mid_strength=0.95)

    # Blazing cyan tri-elemental convergence core!
    core_halo = np.exp(-(NR ** 2) / (0.20 ** 2))
    c.screen_add(frost, core_halo * 0.95)
    c.screen_add(frost_hi, np.exp(-(NR ** 2) / (0.095 ** 2)) * 1.15)
    # 6-point radiant cyan star burst + hero faceted plasma crystal
    star_m = new_mask()
    stdr = ImageDraw.Draw(star_m)
    star_pts = []
    for j in range(12):
        sa = -math.pi * 0.5 + j * math.pi / 6.0
        rr = 0.245 if j % 2 == 0 else 0.095
        star_pts.append(px(math.cos(sa) * rr, math.sin(sa) * rr))
    stdr.polygon(star_pts, fill=255)
    c.paint_glow_stroke(mask_arr(star_m), frost, frost_hi, frost, tight_sigma=5, mid_sigma=16, wide_sigma=40,
                        halo_strength=0.90, mid_strength=1.0)
    c.paint_crystal(poly_regular(0.0, 0.0, 0.145, 6, rot=-math.pi * 0.5), (0.0, 0.0),
                    frost_dk, frost, frost_hi, np.array([1.0, 1.0, 1.0], np.float32), fbm_f)

    return c.finalize_radial_rgba(boost_sat=1.22)


# ---------------------------------------------------------------------------
# 7. db_128_senhor_draconato (#D4AF37 / #A855F7)
#    Crowned gilded dragon-scales sunburst + violet sternum diamond +
#    twin spear-crest chevrons.
# ---------------------------------------------------------------------------

def build_db_128_senhor_draconato():
    c = SigilCanvas()
    fbm_m = fbm_grid(1281)
    fbm_f = fbm_grid(1282, octaves=(16, 32, 64, 128, 256), weights=(0.30, 0.25, 0.20, 0.15, 0.10))
    swirl = radial_noise(1283, freq_r=10, freq_t=18)

    gold = hex_rgb("#D4AF37")
    gold_hi = hex_rgb("#FFF1B8")
    gold_dk = hex_rgb("#4A340B")
    violet = hex_rgb("#A855F7")
    violet_hi = hex_rgb("#F0D2FF")
    violet_dk = hex_rgb("#35135C")

    # Regal gold-and-amethyst smoky aura
    c.paint_mist_base(violet * 0.65, gold * 0.45 + violet_dk * 0.55, gold * 0.90, swirl, alpha_peak=0.60, r_outer=0.94)

    # Gilded sunburst halo (16 alternating sculpted dragon-scale rays & blade flares)
    rays_m = new_mask()
    rdr = ImageDraw.Draw(rays_m)
    ray_inlay = new_mask()
    ridr = ImageDraw.Draw(ray_inlay)
    for k in range(16):
        a = -math.pi * 0.5 + k * math.pi / 8.0
        if k % 2 == 0:
            pts = [
                rot_pt(0.62, -0.056, a),
                rot_pt(0.76, -0.046, a),
                rot_pt(0.955 if k % 4 == 0 else 0.915, 0.0, a),
                rot_pt(0.76, 0.046, a),
                rot_pt(0.62, 0.056, a),
            ]
            rdr.polygon([px(x, y) for x, y in pts], fill=255)
            inlay = [
                rot_pt(0.69, 0.0, a),
                rot_pt(0.78, -0.018, a),
                rot_pt(0.88 if k % 4 == 0 else 0.85, 0.0, a),
                rot_pt(0.78, 0.018, a),
            ]
            ridr.polygon([px(x, y) for x, y in inlay], fill=255)
        else:
            pts = [
                rot_pt(0.62, -0.032, a),
                rot_pt(0.815, 0.0, a),
                rot_pt(0.62, 0.032, a),
            ]
            rdr.polygon([px(x, y) for x, y in pts], fill=255)
    c.paint_bevel(mask_arr(rays_m), gold_dk, gold, gold_hi, bevel_px=13.0, edge_px=3.0,
                  fbm_med=fbm_m, fbm_fine=fbm_f, shadow_op=0.66, rim_col=gold_hi, rim_strength=0.78, metallic=0.95)
    c.paint_glow_stroke(mask_arr(ray_inlay), violet, violet_hi, violet, tight_sigma=3, mid_sigma=10, wide_sigma=26,
                        halo_strength=0.72, mid_strength=0.90)

    # Outer double imperial gilded rune ring
    ring_m = new_mask()
    rgdr = ImageDraw.Draw(ring_m)
    draw_ring(rgdr, 0.72, 16, 255)
    draw_ring(rgdr, 0.61, 14, 255)
    c.paint_bevel(mask_arr(ring_m), gold_dk, gold, gold_hi, bevel_px=8.0, fbm_med=fbm_m, fbm_fine=fbm_f,
                  rim_col=gold_hi, rim_strength=0.72, metallic=0.96)
    runes_m = new_mask()
    rndr = ImageDraw.Draw(runes_m)
    for k in range(24):
        a = k * (2.0 * math.pi / 24.0) + math.pi / 24.0
        draw_carved_rune(rndr, math.cos(a) * 0.665, math.sin(a) * 0.665, a + math.pi * 0.5, 0.030, k + 5, width_px=5)
    c.paint_glow_stroke(mask_arr(runes_m), violet, violet_hi, violet, tight_sigma=3.5, mid_sigma=11, wide_sigma=28,
                        halo_strength=0.72, mid_strength=0.88, flicker=fbm_m)

    # Sculpted dark-bronze scale collar backing so overlapping dragon scales form cohesive armor
    collar_bg = new_mask()
    cbdr = ImageDraw.Draw(collar_bg)
    draw_ring(cbdr, 0.51, 210, 255)
    c.paint_bevel(mask_arr(collar_bg), gold_dk * 0.85, violet_dk * 1.15 + gold_dk * 0.55, gold * 0.72,
                  bevel_px=12.0, fbm_med=fbm_m, fbm_fine=fbm_f, shadow_op=0.58, rim_col=violet_hi, rim_strength=0.35, metallic=0.75)

    # Layered gilded dragon-scale collar rings (2 tight interlocking overlapping rows of sharp chevrons)
    for r_sc, n_sc, rx_s, ry_s, phase in [(0.565, 24, 0.058, 0.072, 0.0), (0.465, 24, 0.054, 0.066, math.pi / 24.0)]:
        sm = new_mask()
        sdr = ImageDraw.Draw(sm)
        grooves = new_mask()
        gdr = ImageDraw.Draw(grooves)
        for k in range(n_sc):
            a = phase + k * (2.0 * math.pi / n_sc)
            sx_c, sy_c = math.cos(a) * r_sc, math.sin(a) * r_sc
            draw_scale_shield(sdr, sx_c, sy_c, a, rx_s, ry_s, fill=255)
            p_a = (sx_c - math.cos(a) * rx_s * 0.48, sy_c - math.sin(a) * rx_s * 0.48)
            p_b = (sx_c + math.cos(a) * rx_s * 1.38, sy_c + math.sin(a) * rx_s * 1.38)
            gdr.line([px(*p_a), px(*p_b)], fill=200, width=4)
        sc_arr = np.clip(mask_arr(sm) - mask_arr(grooves) * 0.55, 0.0, 1.0)
        c.paint_bevel(sc_arr, gold_dk, gold * 0.98, gold_hi, bevel_px=9.5, edge_px=2.3,
                      fbm_med=fbm_m, fbm_fine=fbm_f, shadow_op=0.62, shadow_sigma=9.0,
                      rim_col=gold_hi, rim_strength=0.78, metallic=0.96)

    # Glowing violet arcane pulse ring tucked behind the sternum diamond
    inner_glow = new_mask()
    draw_ring(ImageDraw.Draw(inner_glow), 0.37, 10, 255)
    c.paint_glow_stroke(mask_arr(inner_glow), violet, violet_hi, violet, tight_sigma=4, mid_sigma=16, wide_sigma=42,
                        halo_strength=0.82, mid_strength=0.95)

    # Twin crown motifs (top imperial 5-spire crown + balanced bottom counter-crest)
    crown_m = new_mask()
    cdr = ImageDraw.Draw(crown_m)
    crown_gems = []
    for y_sign, sc in ((-1.0, 1.0), (1.0, 0.88)):
        pts = [
            (-0.24 * sc, y_sign * 0.56 * sc),
            (-0.29 * sc, y_sign * 0.78 * sc),
            (-0.15 * sc, y_sign * 0.67 * sc),
            (-0.11 * sc, y_sign * 0.84 * sc),
            (-0.04 * sc, y_sign * 0.71 * sc),
            (0.0, y_sign * 0.94 * sc),
            (0.04 * sc, y_sign * 0.71 * sc),
            (0.11 * sc, y_sign * 0.84 * sc),
            (0.15 * sc, y_sign * 0.67 * sc),
            (0.29 * sc, y_sign * 0.78 * sc),
            (0.24 * sc, y_sign * 0.56 * sc),
        ]
        cdr.polygon([px(x, y) for x, y in pts], fill=255)
        crown_gems.append((0.0, y_sign * 0.69 * sc, 0.040 * sc))
        crown_gems.append((-0.14 * sc, y_sign * 0.66 * sc, 0.025 * sc))
        crown_gems.append((0.14 * sc, y_sign * 0.66 * sc, 0.025 * sc))
    c.paint_bevel(mask_arr(crown_m), gold_dk, gold * 1.04, gold_hi, bevel_px=13.0, edge_px=3.0,
                  fbm_med=fbm_m, fbm_fine=fbm_f, shadow_op=0.72, shadow_sigma=14.0,
                  rim_col=gold_hi, rim_strength=0.82, metallic=0.96)
    for gx, gy, gr in crown_gems:
        c.paint_crystal(poly_regular(gx, gy, gr, 4, rot=0.0), (gx, gy),
                        violet_dk, violet, violet_hi, np.array([1.0, 0.92, 1.0], np.float32), fbm_f)

    # Twin spear-crest chevrons (bold sweeping gilded knightly side-spear brackets)
    chev_m = new_mask()
    cvdr = ImageDraw.Draw(chev_m)
    chev_v = new_mask()
    cvvdr = ImageDraw.Draw(chev_v)
    for x_sign in (-1.0, 1.0):
        # Upper & lower chevron blades meeting at left/right spear tip
        spear_body = [
            (x_sign * 0.16, -0.34),
            (x_sign * 0.42, -0.11),
            (x_sign * 0.87, 0.0),
            (x_sign * 0.42, 0.11),
            (x_sign * 0.16, 0.34),
            (x_sign * 0.25, 0.14),
            (x_sign * 0.50, 0.0),
            (x_sign * 0.25, -0.14),
        ]
        cvdr.polygon([px(x, y) for x, y in spear_body], fill=255)
        # Inlaid violet energy chevron groove
        cvvdr.line([px(x_sign * 0.22, -0.25), px(x_sign * 0.59, 0.0), px(x_sign * 0.22, 0.25)], fill=255, width=10)
    c.paint_bevel(mask_arr(chev_m), gold_dk, gold * 1.02, gold_hi, bevel_px=14.0, edge_px=3.0,
                  fbm_med=fbm_m, fbm_fine=fbm_f, shadow_op=0.72, shadow_sigma=15.0,
                  rim_col=gold_hi, rim_strength=0.80, metallic=0.96)
    c.paint_glow_stroke(mask_arr(chev_v), violet, violet_hi, violet, tight_sigma=4, mid_sigma=12, wide_sigma=28,
                        halo_strength=0.72, mid_strength=0.88)

    # Central hero gilded sternum cage + faceted Violet Sternum Diamond
    cage_m = new_mask()
    cgdr = ImageDraw.Draw(cage_m)
    cage_poly = [(0.0, -0.355), (0.245, 0.0), (0.0, 0.355), (-0.245, 0.0)]
    cgdr.polygon([px(x, y) for x, y in cage_poly], fill=255)
    c.paint_bevel(mask_arr(cage_m), gold_dk, gold * 1.04, gold_hi, bevel_px=15.0, edge_px=3.2,
                  fbm_med=fbm_m, fbm_fine=fbm_f, shadow_op=0.78, shadow_sigma=18.0,
                  rim_col=gold_hi, rim_strength=0.85, metallic=0.97)

    # Violet sternum diamond jewel blazing at the heart
    gem_poly = [(0.0, -0.265), (0.175, 0.0), (0.0, 0.265), (-0.175, 0.0)]
    c.screen_add(violet, np.exp(-(NR ** 2) / (0.22 ** 2)) * 0.72)
    c.paint_crystal(gem_poly, (-0.015, -0.02), violet_dk, violet, violet_hi, np.array([1.0, 0.94, 1.0], np.float32), fbm_f)
    # Crisp bright inner facet sparkle
    inner_gem = [(0.0, -0.105), (0.068, 0.0), (0.0, 0.105), (-0.068, 0.0)]
    c.paint_crystal(inner_gem, (0.0, -0.015), violet, violet_hi, np.array([1.0, 1.0, 1.0], np.float32),
                    np.array([1.0, 1.0, 1.0], np.float32), fbm_f)

    return c.finalize_radial_rgba(boost_sat=1.18)


# ---------------------------------------------------------------------------
# GUID & Unity .meta generation (exact schema match to db_110)
# ---------------------------------------------------------------------------

def collect_existing_guids(exclude_paths):
    guids = set()
    excl = {os.path.abspath(p) for p in exclude_paths}
    for p in glob.glob(os.path.join(REPO_ROOT, "Game/Assets/**/*.meta"), recursive=True):
        if os.path.abspath(p) in excl:
            continue
        try:
            with open(p, "r", encoding="utf-8", errors="ignore") as f:
                m = re.search(r"^guid:\s*([0-9a-fA-F]{32})", f.read(300), re.M)
            if m:
                guids.add(m.group(1).lower())
        except Exception:
            pass
    return guids


def deterministic_guid(seed, used):
    i = 0
    while True:
        g = hashlib.sha256(f"nb_sigil_v1:{seed}:{i}".encode("utf-8")).hexdigest()[:32].lower()
        if g not in used:
            used.add(g)
            return g
        i += 1


def write_sigil_meta(path, guid):
    with open(TEMPLATE_META, "r", encoding="utf-8") as f:
        txt = f.read()
    # Normalize LF and swap only the guid line while enforcing required fields
    txt = txt.replace("\r\n", "\n")
    txt, n = re.subn(r"^guid:\s*[0-9a-fA-F]{32}", f"guid: {guid}", txt, count=1, flags=re.M)
    assert n == 1, f"Failed to replace guid in template {TEMPLATE_META}"
    for key, val in [
        ("textureType", "8"),
        ("spriteMode", "1"),
        ("alphaIsTransparency", "1"),
        ("enableMipMap", "0"),
    ]:
        txt = re.sub(rf"(\b{key}:\s*)\d+", rf"\g<1>{val}", txt, count=1)
    txt = re.sub(r"(\bmaxTextureSize:\s*)\d+", r"\g<1>512", txt)
    with open(path, "w", encoding="utf-8", newline="\n") as f:
        f.write(txt)


# ---------------------------------------------------------------------------
# QA Contact Sheet (dark obsidian + checker background)
# ---------------------------------------------------------------------------

def make_checker(w, h, tile=16, c0=(190, 194, 204), c1=(232, 236, 242)):
    yy, xx = np.mgrid[0:h, 0:w]
    odd = ((xx // tile) + (yy // tile)) & 1
    arr = np.where(odd[:, :, None] == 0, np.array(c0, np.uint8), np.array(c1, np.uint8))
    return Image.fromarray(arr, mode="RGB")


def build_qa_sheet(entries):
    tw = 280
    th = 280
    pad_x = 12
    pad_t = 68
    pad_l = 18
    cols = len(entries)
    W = pad_l * 2 + cols * tw + (cols - 1) * pad_x
    H = pad_t + th * 2 + 56
    sheet = Image.new("RGB", (W, H), (14, 16, 24))
    dr = ImageDraw.Draw(sheet)
    try:
        fh = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 18)
        fl = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 13)
    except Exception:
        fh = fl = ImageFont.load_default()

    dr.text((W // 2, 22), "DriveBosses Wave-2 Arcane Sigils QA (512x512 RGBA, 4x supersampled)",
            fill=(152, 228, 255), font=fh, anchor="mm")
    dr.text((pad_l, 48), "Top row: dark obsidian (#0E111A)   |   Bottom row: alpha checkerboard",
            fill=(185, 195, 215), font=fl)

    checker_bg = make_checker(tw, th, tile=14).convert("RGBA")
    obs_bg = Image.new("RGBA", (tw, th), (14, 17, 26, 255))

    for i, (boss_id, path) in enumerate(entries):
        x0 = pad_l + i * (tw + pad_x)
        im = Image.open(path).convert("RGBA").resize((tw, th), Image.Resampling.LANCZOS)

        # Row 1: Dark obsidian
        y1 = pad_t
        sheet.paste(Image.alpha_composite(obs_bg, im).convert("RGB"), (x0, y1))
        dr.rectangle([x0, y1, x0 + tw - 1, y1 + th - 1], outline=(58, 72, 98))

        # Row 2: Checkerboard
        y2 = pad_t + th + 14
        sheet.paste(Image.alpha_composite(checker_bg, im).convert("RGB"), (x0, y2))
        dr.rectangle([x0, y2, x0 + tw - 1, y2 + th - 1], outline=(82, 96, 122))

        short = boss_id.replace("db_", "db")
        dr.text((x0 + tw // 2, y2 + th + 20), short, fill=(235, 240, 248), font=fl, anchor="mm")

    sheet.save(QA_OUT)
    print(f"[QA] Saved {QA_OUT} ({W}x{H})")


# ---------------------------------------------------------------------------
# Entrypoint & strict verification
# ---------------------------------------------------------------------------

SPECS = [
    ("db_122_pangolim_forja", build_db_122_pangolim_forja),
    ("db_123_sacerdote_abissal", build_db_123_sacerdote_abissal),
    ("db_124_rainha_aracnidea", build_db_124_rainha_aracnidea),
    ("db_125_colosso_fornalha", build_db_125_colosso_fornalha),
    ("db_126_beemote_glacial", build_db_126_beemote_glacial),
    ("db_127_hidra_tri_elemental", build_db_127_hidra_tri_elemental),
    ("db_128_senhor_draconato", build_db_128_senhor_draconato),
]


def main():
    os.makedirs(SIGILS_DIR, exist_ok=True)
    # Never create DriveBosses/Skills/
    skills_dir = os.path.join(os.path.dirname(SIGILS_DIR), "Skills")
    assert not os.path.exists(skills_dir), f"Forbidden Skills dir exists: {skills_dir}"

    target_metas = [
        os.path.join(SIGILS_DIR, f"vfx_db_sigil_{bid}.png.meta") for bid, _ in SPECS
    ]
    used_guids = collect_existing_guids(target_metas)
    import sys
    only = None
    if '--only' in sys.argv:
        idx_o = sys.argv.index('--only')
        if idx_o + 1 < len(sys.argv):
            only = {x.strip() for x in sys.argv[idx_o + 1].split(',') if x.strip()}
    entries = []

    for bid, builder in SPECS:
        out_png = os.path.join(SIGILS_DIR, f"vfx_db_sigil_{bid}.png")
        out_meta = out_png + ".meta"
        if only is not None and bid not in only:
            entries.append((bid, out_png))
            print(f"[SKIP] {bid}", flush=True)
            continue
        im = builder()
        assert im.size == (OUT, OUT) and im.mode == "RGBA", f"Bad image spec for {bid}: {im.size} {im.mode}"
        arr = np.asarray(im)
        al = arr[:, :, 3]
        assert int(al.min()) == 0 and int(al.max()) == 255, f"Alpha range failed for {bid}: [{al.min()}, {al.max()}]"
        for cx_i, cy_i in ((0, 0), (0, OUT - 1), (OUT - 1, 0), (OUT - 1, OUT - 1)):
            assert int(al[cy_i, cx_i]) == 0, f"Corner not transparent for {bid}"

        im.save(out_png, optimize=True)
        guid = deterministic_guid(bid, used_guids)
        write_sigil_meta(out_meta, guid)

        fsize = os.path.getsize(out_png)
        assert fsize > 1024, f"PNG suspiciously small for {bid}: {fsize}"
        print(f"[SIGIL] {bid}: {OUT}x{OUT} RGBA, {fsize} bytes, alpha=[{al.min()},{al.max()}], mean_a={al.mean():.1f}, guid={guid}", flush=True)
        entries.append((bid, out_png))

    build_qa_sheet(entries)
    print("[DONE] Generated 7 bespoke Wave-2 DriveBosses sigils + .meta files.")


if __name__ == "__main__":
    main()
