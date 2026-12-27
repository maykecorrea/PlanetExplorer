#!/usr/bin/env python3
"""
AAA 2D Item Icon Background Removal & Full-Frame Normalization Pipeline.

Removes opaque studio/black/grey backgrounds from all item icons under
Game/Assets/Resources/Textures/UI/Items/ and ship gear icons under
Game/Assets/Resources/Textures/UI/SpaceCombat/gear_ship_*.png, preserving:
  - 100% of dark leather/cloth/obsidian armor details (two-regime background model)
  - Smooth unpremultiplied colored glow halos (rings, potions, shields)
  - 3px RGB color bleed into transparent margins (zero Unity bilinear dark fringe)
  - Tight framing (~95-96% longest axis on 512x512 RGBA canvas, full-bleed in UI slots)
  - Also reframes any already-transparent icon in Items/ whose fill is < 0.89 so every
    single item icon fills its inventory slot cleanly and satisfies EditMode >= 0.88 checks.

Preserves all existing Unity .meta files untouched (zero GUID changes).
"""
import os
import sys
import numpy as np
from PIL import Image, ImageDraw
from scipy import ndimage

REPO = "/home/antigravity/maykecorrea/PlanetExplorer"
UI_ROOT = os.path.join(REPO, "Game/Assets/Resources/Textures/UI")
ITEMS_ROOT = os.path.join(UI_ROOT, "Items")
SPACE_ROOT = os.path.join(UI_ROOT, "SpaceCombat")


def make_disk(r: int) -> np.ndarray:
    y, x = np.ogrid[-r:r + 1, -r:r + 1]
    return (x * x + y * y) <= r * r


def remove_thin_dark_filaments(mask: np.ndarray, luma: np.ndarray, radius: int = 1, max_luma: float = 34.0) -> np.ndarray:
    opened = ndimage.binary_opening(mask, structure=make_disk(radius))
    thin = mask & (~opened)
    return mask & (~(thin & (luma < max_luma)))


def is_opaque_bg(im: Image.Image) -> bool:
    if im.mode not in ("RGBA", "LA"):
        return True
    arr = np.array(im.convert("RGBA"))
    a = arr[:, :, 3]
    ba = np.concatenate([a[:4, :].ravel(), a[-4:, :].ravel(), a[:, :4].ravel(), a[:, -4:].ravel()])
    return float(np.mean(ba > 20)) > 0.35


def remove_bg_aaa(im: Image.Image, fname: str) -> Image.Image:
    rgba = im.convert("RGBA")
    arr = np.array(rgba, dtype=np.float32)
    h, w, _ = arr.shape
    rgb = arr[:, :, :3]
    luma = 0.299 * rgb[:, :, 0] + 0.587 * rgb[:, :, 1] + 0.114 * rgb[:, :, 2]
    sat = rgb.max(axis=2) - rgb.min(axis=2)

    # Smooth vertical background profile from left/right outer strips
    strip = max(4, min(14, w // 32))
    border_cols = np.concatenate([rgb[:, :strip, :], rgb[:, w - strip:, :]], axis=1)
    row_bg = np.median(border_cols, axis=1)
    for c in range(3):
        row_bg[:, c] = ndimage.median_filter(row_bg[:, c], size=21, mode="nearest")
        row_bg[:, c] = ndimage.gaussian_filter1d(row_bg[:, c], sigma=6, mode="nearest")
    row_bg_luma = 0.299 * row_bg[:, 0] + 0.587 * row_bg[:, 1] + 0.114 * row_bg[:, 2]
    top_bg_luma = float(np.median(row_bg_luma[:max(8, h // 16)]))
    max_bg_luma = float(np.percentile(row_bg_luma, 95))
    bg_is_midgrey = top_bg_luma > 55.0

    # Local 5x5 std + Sobel color gradient
    mean5 = ndimage.uniform_filter(luma, size=5)
    mean5_sq = ndimage.uniform_filter(luma * luma, size=5)
    local_std = np.sqrt(np.maximum(0.0, mean5_sq - mean5 * mean5))

    cgrad = np.zeros((h, w), dtype=np.float32)
    for c in range(3):
        gx = ndimage.sobel(rgb[:, :, c], axis=1) / 8.0
        gy = ndimage.sobel(rgb[:, :, c], axis=0) / 8.0
        cgrad = np.maximum(cgrad, np.hypot(gx, gy))

    diff_row = np.linalg.norm(rgb - row_bg[:, None, :], axis=2)
    luma_above_bg = luma - row_bg_luma[:, None]

    is_ship_glow = fname.startswith(("gear_ship_", "ship_"))
    is_ring = fname.startswith(("anl_", "ring_"))
    is_potion = fname.startswith("pot_")
    single_object = is_ring or is_potion

    lower = slice(int(h * 0.58), h)
    smooth_floor_px = (
        (luma[lower, :] > 12.0)
        & (luma[lower, :] < 36.0)
        & (sat[lower, :] < 10.0)
        & (local_std[lower, :] < 2.2)
        & (cgrad[lower, :] < 2.5)
    )
    has_studio_floor = (not is_ship_glow) and ((max_bg_luma > 8.5) or (float(np.mean(smooth_floor_px)) > 0.025))

    if bg_is_midgrey:
        bg_cand = (diff_row < 20.0) & (cgrad < 7.0)
        seed = np.zeros((h, w), dtype=bool)
        seed[0, :] = bg_cand[0, :]
        seed[-1, :] = bg_cand[-1, :]
        seed[:, 0] = bg_cand[:, 0]
        seed[:, -1] = bg_cand[:, -1]
        bg_mask = ndimage.binary_propagation(seed, mask=bg_cand, structure=np.ones((3, 3)))
        solid_mask = ~bg_mask
        lbl, ncomp = ndimage.label(solid_mask, structure=np.ones((3, 3)))
        if ncomp > 1:
            sizes = ndimage.sum(solid_mask, lbl, range(1, ncomp + 1))
            max_sz = float(np.max(sizes))
            solid_mask = np.isin(lbl, [i for i, s in enumerate(sizes, 1) if s >= max(50.0, max_sz * 0.005)])
        dist_in = ndimage.distance_transform_edt(solid_mask)
        dist_out = ndimage.distance_transform_edt(~solid_mask)
        alpha = np.clip((dist_in - dist_out + 0.35) / 1.5, 0.0, 1.0)
        edge = (alpha > 0.02) & (alpha < 0.98)
        rgb_out = rgb.copy()
        for c in range(3):
            bg_c = row_bg[:, None, c]
            rgb_out[:, :, c] = np.where(
                edge,
                np.clip((rgb[:, :, c] - (1.0 - alpha) * bg_c) / np.maximum(alpha, 0.14), 0, 255),
                rgb[:, :, c],
            )
    elif not has_studio_floor:
        # REGIME 1: PURE BLACK VOID / DARK SPACE NEBULA
        if is_ship_glow:
            solid_core = (
                ((luma > 46.0) & (local_std > 2.6))
                | (luma > 68.0)
                | ((local_std > 4.5) & (cgrad > 4.8) & (luma > 22.0))
            )
            rlbl, rn = ndimage.label(solid_core, structure=np.ones((3, 3)))
            if rn > 0:
                rs = ndimage.sum(solid_core, rlbl, range(1, rn + 1))
                solid_core = np.isin(rlbl, [i for i, s in enumerate(rs, 1) if s >= 36])
            closed = ndimage.binary_closing(solid_core, structure=make_disk(3))
            bg_allow = (~closed) & ((luma < 52.0) | ((luma < 66.0) & (local_std < 3.6)))
        else:
            bg_allow = (luma < 11.5) & (sat < 12.0) & (cgrad < 3.0)

        seed = np.zeros((h, w), dtype=bool)
        seed[0, :] = True
        seed[-1, :] = True
        seed[:, 0] = True
        seed[:, -1] = True
        seed &= bg_allow
        bg_mask = ndimage.binary_propagation(seed, mask=bg_allow, structure=np.ones((3, 3)))

        if is_ring:
            # Punch out hollow finger holes of rings (dark smooth interior inside ring band)
            # Exclude top half of anl_t4_anel_eclipse (black obsidian gem!) by requiring lower/center placement & smooth pure dark
            y_grid = np.arange(h)[:, None]
            inner_dark = (
                (~bg_mask)
                & (luma < 21.0)
                & (sat < 15.0)
                & (local_std < 3.8)
                & (cgrad < 3.5)
            )
            if fname == "anl_t4_anel_eclipse.png":
                # Keep black obsidian gem in upper-center intact; only open lower band hole
                inner_dark &= (y_grid > int(h * 0.50))
            ilbl, incomp = ndimage.label(inner_dark)
            if incomp > 0:
                isizes = ndimage.sum(inner_dark, ilbl, range(1, incomp + 1))
                for idx, sz in enumerate(isizes, 1):
                    if sz >= 115:
                        bg_mask |= (ilbl == idx)

        solid_mask = ~bg_mask

        # Peel smooth dark halo / floor reflection outside rings, potions, and ship gear
        if is_ship_glow:
            peel_depth, peel_luma, peel_std = 18, 42.0, 3.8
        elif is_ring or is_potion:
            peel_depth, peel_luma, peel_std = 22, 36.0, 3.9
        else:
            peel_depth, peel_luma, peel_std = 3, 16.0, 2.2

        eroded = ndimage.binary_erosion(solid_mask, structure=make_disk(peel_depth))
        outer_band = solid_mask & (~eroded)
        dark_halo = outer_band & (luma < peel_luma) & (local_std < peel_std)
        halo_seed = ndimage.binary_dilation(~solid_mask, structure=np.ones((3, 3))) & dark_halo
        peeled = ndimage.binary_propagation(halo_seed, mask=dark_halo, structure=np.ones((3, 3)))
        solid_mask = solid_mask & (~peeled)

        # Extra floor-shadow peel on bottom 25% of potions & rings (catches pot_fury_t1, pot_heal_t6, pot_xp_boost, pot_panacea, ring_str_t6)
        if is_potion or is_ring:
            y_grid = np.arange(h)[:, None]
            bot_shadow = solid_mask & (y_grid >= int(h * 0.72)) & (luma < 36.0) & (local_std < 4.0) & (cgrad < 4.5)
            bseed = ndimage.binary_dilation(~solid_mask, structure=np.ones((3, 3))) & bot_shadow
            if np.any(bseed):
                solid_mask &= ~ndimage.binary_propagation(bseed, mask=bot_shadow, structure=np.ones((3, 3)))

        solid_mask = remove_thin_dark_filaments(solid_mask, luma, radius=2 if single_object else 1, max_luma=36.0)

        lbl, ncomp = ndimage.label(solid_mask, structure=np.ones((3, 3)))
        if ncomp > 1:
            sizes = ndimage.sum(solid_mask, lbl, range(1, ncomp + 1))
            max_idx = int(np.argmax(sizes)) + 1
            max_sz = float(np.max(sizes))
            if single_object:
                # Rings and potions are a single cohesive item — drop ALL detached shadow arcs underneath!
                solid_mask = (lbl == max_idx)
            else:
                solid_mask = np.isin(lbl, [i for i, s in enumerate(sizes, 1) if s >= max(90.0, max_sz * 0.008)])

        if not is_ring:
            filled = ndimage.binary_fill_holes(solid_mask)
            holes = filled & (~solid_mask)
            hlbl, hn = ndimage.label(holes)
            if hn > 0:
                hsizes = ndimage.sum(holes, hlbl, range(1, hn + 1))
                for idx, sz in enumerate(hsizes, 1):
                    if sz < 2200:
                        solid_mask |= (hlbl == idx)

        dist_in = ndimage.distance_transform_edt(solid_mask)
        dist_out = ndimage.distance_transform_edt(~solid_mask)
        alpha = np.clip((dist_in - dist_out + 0.25) / 1.45, 0.0, 1.0)
        rgb_out = rgb.copy()

        # Re-add smooth unpremultiplied glowing energy outside solid_mask
        max_glow_dist = 24.0 if is_ship_glow else 16.0
        near_obj = dist_out <= max_glow_dist
        border_px = np.vstack([
            rgb[:14, :].reshape(-1, 3), rgb[-14:, :].reshape(-1, 3),
            rgb[:, :14].reshape(-1, 3), rgb[:, -14:].reshape(-1, 3),
        ])
        bg_ref = np.percentile(border_px, 85, axis=0)
        rgb_excess = np.maximum(rgb - bg_ref[None, None, :] - (14.0 if is_ship_glow else 10.0), 0.0)
        glow_mag = rgb_excess.max(axis=2)
        glow_sat = rgb_excess.max(axis=2) - rgb_excess.min(axis=2)
        is_glow = (
            (~solid_mask)
            & near_obj
            & (glow_mag > (24.0 if is_ship_glow else 22.0))
            & (glow_sat > (20.0 if is_ship_glow else 18.0))
        )
        if np.any(is_glow):
            norm_g = np.clip((glow_mag - (22.0 if is_ship_glow else 20.0)) / 115.0, 0.0, 1.0)
            raw_ga = (norm_g ** 1.4) * 0.88
            taper = np.clip(1.0 - dist_out / max_glow_dist, 0.0, 1.0) ** 1.25
            glow_a = ndimage.gaussian_filter(np.where(is_glow, raw_ga * taper, 0.0), sigma=1.0)
            use_glow = glow_a > alpha
            alpha = np.maximum(alpha, glow_a)
            for c in range(3):
                unmul = np.clip(rgb_excess[:, :, c] / np.maximum(alpha, 0.20), 0.0, 255.0)
                rgb_out[:, :, c] = np.where(use_glow, unmul, rgb_out[:, :, c])
    else:
        # REGIME 2: STUDIO FLOOR GRADIENT / BOTTOM REFLECTION PUDDLE
        is_bright_body = (luma > 37.0) & (luma_above_bg > 8.0)
        is_colored_body = (sat > 16.0) & (luma > 20.0)
        is_textured_body = ((local_std > 2.4) & (cgrad > 2.7) & (luma > 13.0)) | ((cgrad > 4.2) & (luma > 10.0))
        raw_solid = is_bright_body | is_colored_body | is_textured_body

        rlbl, rn = ndimage.label(raw_solid, structure=np.ones((3, 3)))
        if rn > 0:
            rs = ndimage.sum(raw_solid, rlbl, range(1, rn + 1))
            raw_solid = np.isin(rlbl, [i for i, s in enumerate(rs, 1) if s >= 30])

        closed_solid = ndimage.binary_closing(raw_solid, structure=make_disk(4))

        smooth_bg = (~closed_solid) & (sat < 14.0) & (luma < 38.0) & (local_std < 3.4)
        bg_allow = smooth_bg | ((~closed_solid) & (luma < 12.0) & (sat < 12.0))

        seed = np.zeros((h, w), dtype=bool)
        seed[0, :] = True
        seed[-1, :] = True
        seed[:, 0] = True
        seed[:, -1] = True
        seed &= bg_allow
        bg_mask = ndimage.binary_propagation(seed, mask=bg_allow, structure=np.ones((3, 3)))

        y_grid = np.arange(h)[:, None]
        apron_mask = (~raw_solid) & (y_grid >= int(h * 0.56)) & (luma < 40.0) & (sat < 13.0) & (local_std < 3.2)
        near_bg = ndimage.binary_dilation(bg_mask, structure=make_disk(4))
        apron_seed = apron_mask & near_bg
        if np.any(apron_seed):
            apron_grown = ndimage.binary_propagation(apron_seed, mask=apron_mask, structure=np.ones((3, 3)))
            bg_mask |= apron_grown

        solid_mask = ~bg_mask

        # Gentle 1px thin-filament cleanup (preserves rubber boot sole lugs!) + 3px dark border strip cleanup
        solid_mask = remove_thin_dark_filaments(solid_mask, luma, radius=1, max_luma=30.0)
        border3 = np.zeros((h, w), dtype=bool)
        border3[:3, :] = True
        border3[-3:, :] = True
        border3[:, :3] = True
        border3[:, -3:] = True
        solid_mask &= ~(border3 & (luma < 38.0) & (sat < 12.0))

        lbl, ncomp = ndimage.label(solid_mask, structure=np.ones((3, 3)))
        if ncomp > 1:
            sizes = ndimage.sum(solid_mask, lbl, range(1, ncomp + 1))
            max_idx = int(np.argmax(sizes)) + 1
            max_sz = float(np.max(sizes))
            if single_object:
                solid_mask = (lbl == max_idx)
            else:
                solid_mask = np.isin(lbl, [i for i, s in enumerate(sizes, 1) if s >= max(240.0, max_sz * 0.02)])

        filled = ndimage.binary_fill_holes(solid_mask)
        holes = filled & (~solid_mask)
        hlbl, hn = ndimage.label(holes)
        if hn > 0:
            hsizes = ndimage.sum(holes, hlbl, range(1, hn + 1))
            for idx, sz in enumerate(hsizes, 1):
                if sz < 2500:
                    solid_mask |= (hlbl == idx)

        eroded = ndimage.binary_erosion(solid_mask, structure=make_disk(1))
        rim = solid_mask & (~eroded)
        solid_mask = solid_mask & (~(rim & (luma < 16.0) & (sat < 10.0) & (local_std < 2.6)))

        dist_in = ndimage.distance_transform_edt(solid_mask)
        dist_out = ndimage.distance_transform_edt(~solid_mask)
        alpha = np.clip((dist_in - dist_out + 0.25) / 1.4, 0.0, 1.0)
        rgb_out = rgb.copy()

    # Color bleed 3px outward into transparent zone so Unity bilinear filtering has ZERO dark fringe
    a_u8 = np.clip(np.round(alpha * 255.0), 0, 255).astype(np.uint8)
    valid = a_u8 > 28
    if np.any(valid):
        dist_from_valid, nearest_idx = ndimage.distance_transform_edt(~valid, return_indices=True)
        rgb_u8 = np.clip(np.round(rgb_out), 0, 255).astype(np.uint8)
        bled = np.zeros((h, w, 3), dtype=np.uint8)
        for c in range(3):
            bled[:, :, c] = rgb_u8[nearest_idx[0], nearest_idx[1], c]
        final_rgb = np.where(valid[:, :, None], rgb_u8, bled)
        final_rgb[dist_from_valid > 4.0] = 0
    else:
        final_rgb = np.clip(np.round(rgb_out), 0, 255).astype(np.uint8)

    out = np.dstack([final_rgb, a_u8])
    return reframe_full_bleed(Image.fromarray(out, "RGBA"), target_size=512, fill_ratio=0.96)


def reframe_full_bleed(im: Image.Image, target_size: int = 512, fill_ratio: float = 0.95) -> Image.Image:
    rgba = im.convert("RGBA")
    arr = np.array(rgba)
    a = arr[:, :, 3]
    ys, xs = np.where(a > 16)
    if len(xs) == 0:
        return rgba
    x0, x1 = int(xs.min()), int(xs.max())
    y0, y1 = int(ys.min()), int(ys.max())
    cropped = Image.fromarray(arr[y0:y1 + 1, x0:x1 + 1], "RGBA")
    cw, ch = cropped.size
    target_max = int(round(target_size * fill_ratio))
    scale = target_max / max(cw, ch)
    nw = max(1, int(round(cw * scale)))
    nh = max(1, int(round(ch * scale)))
    resized = cropped.resize((nw, nh), Image.Resampling.LANCZOS)
    canvas = Image.new("RGBA", (target_size, target_size), (0, 0, 0, 0))
    canvas.paste(resized, ((target_size - nw) // 2, (target_size - nh) // 2), resized)
    return canvas


def make_sheet(entries, out_path, cell=144, cols=8):
    if not entries:
        return
    rows = (len(entries) + cols - 1) // cols
    sheet = Image.new("RGB", (cols * cell, rows * cell), (60, 110, 140))
    draw = ImageDraw.Draw(sheet)
    for idx, (fname, path) in enumerate(entries):
        r, c = divmod(idx, cols)
        x, y = c * cell, r * cell
        for cy in range(0, cell, 16):
            for cx in range(0, cell, 16):
                col = (95, 130, 155) if ((cx // 16 + cy // 16) % 2 == 0) else (65, 98, 122)
                draw.rectangle([x + cx, y + cy, x + cx + 15, y + cy + 15], fill=col)
        im = Image.open(path).convert("RGBA")
        im.thumbnail((cell - 10, cell - 20), Image.Resampling.LANCZOS)
        ox = x + (cell - im.width) // 2
        oy = y + (cell - 16 - im.height) // 2
        sheet.paste(im, (ox, oy), im)
        draw.rectangle([x, y + cell - 15, x + cell - 1, y + cell - 1], fill=(12, 16, 22))
        draw.text((x + 3, y + cell - 13), fname[:19], fill=(235, 245, 255))
    sheet.save(out_path)
    print(f"SHEET {out_path} ({len(entries)} items, {sheet.size})")


def main():
    dry_run = "--dry-run" in sys.argv
    cut_items = []
    reframed_items = []

    # 1. Process all PNGs in Textures/UI/Items/
    for dp, _, fs in os.walk(ITEMS_ROOT):
        for f in sorted(fs):
            if not f.lower().endswith(".png"):
                continue
            p = os.path.join(dp, f)
            im = Image.open(p)
            if is_opaque_bg(im):
                res = remove_bg_aaa(im, f)
                if not dry_run:
                    res.save(p, optimize=True)
                cut_items.append((f, p))
            else:
                # Check fill ratio on already-transparent PNGs (ItemTooltipArtAndIconTests requires >= 0.88!)
                arr = np.array(im.convert("RGBA"))
                a = arr[:, :, 3]
                ys, xs = np.where(a > 16)
                if len(xs) > 0:
                    fill = max(xs.max() - xs.min() + 1, ys.max() - ys.min() + 1) / float(max(im.width, im.height))
                    if fill < 0.89:
                        target_sz = max(im.width, im.height)
                        res = reframe_full_bleed(im, target_size=target_sz, fill_ratio=0.94)
                        if not dry_run:
                            res.save(p, optimize=True)
                        reframed_items.append((f, p, round(fill, 3)))

    # 2. Process all 9 opaque ship gear PNGs in Textures/UI/SpaceCombat/gear_ship_*.png
    for f in sorted(os.listdir(SPACE_ROOT)):
        if not (f.startswith("gear_ship_") and f.endswith(".png")):
            continue
        p = os.path.join(SPACE_ROOT, f)
        im = Image.open(p)
        if is_opaque_bg(im):
            res = remove_bg_aaa(im, f)
            if not dry_run:
                res.save(p, optimize=True)
            cut_items.append((f, p))

    print(f"DONE cut_opaque={len(cut_items)} reframed_underfill={len(reframed_items)} dry_run={dry_run}")
    for f, _, old_fill in reframed_items[:20]:
        print(f"  REFRAMED {f} (old_fill={old_fill})")

    if not dry_run:
        grp_gear = [(f, p) for f, p in cut_items if not f.startswith(("pot_", "ring_", "res_", "seed_", "ship_", "gear_ship_"))]
        grp_pot_ship = [(f, p) for f, p in cut_items if f.startswith(("pot_", "res_", "seed_", "ship_", "gear_ship_"))]
        grp_rings = [(f, p) for f, p in cut_items if f.startswith("ring_")]
        make_sheet(grp_gear, "/tmp/qa_final_1_gear.png", cell=144, cols=8)
        make_sheet(grp_pot_ship, "/tmp/qa_final_2_pot_ship.png", cell=144, cols=8)
        make_sheet(grp_rings, "/tmp/qa_final_3_rings.png", cell=144, cols=6)
        make_sheet([(f, p) for f, p, _ in reframed_items], "/tmp/qa_final_4_reframed.png", cell=128, cols=8)


if __name__ == "__main__":
    main()
