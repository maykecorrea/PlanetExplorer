#!/usr/bin/env python3
"""
Rebuilds Phase1/kd_obelisk_xulazar.fbx and Phase9/f9_obelisk_of_xulazar.fbx
as clean, watertight, monumental Anunnaki obelisks with rich 1024x1024 PBR maps.

Eliminates the broken Sketchfab dioramas (floating blob monolith, embedded terrain,
mini-trees, and Lightrays_m/Lotus_m transparent+emissive flat curtains).

Preserves existing FBX GUIDs, kept .mat GUIDs, and kept .png.meta GUIDs in-place.

Run:
  blender --background --python Game/BlenderSource/Scripts/rebuild_xulazar_obelisks_aaa.py
"""

import math
import os
import bmesh
import bpy
import numpy as np
from mathutils import Euler, Matrix, Vector
from PIL import Image, ImageDraw, ImageFilter

REPO_ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", ".."))
ASSETS_DIR = os.path.join(REPO_ROOT, "Game", "Assets")
MODELS_DIR = os.path.join(ASSETS_DIR, "Resources", "Models", "EnvironmentKit")
TEX_DIR = os.path.join(ASSETS_DIR, "Resources", "Textures", "EnvironmentKit")


# ---------------------------------------------------------------------------
# Procedural Noise & Height -> Tangent Normal Helpers
# ---------------------------------------------------------------------------

def tileable_fbm(size: int, seed: int, octaves=5, base_freq=4) -> np.ndarray:
    rng = np.random.default_rng(seed)
    acc = np.zeros((size, size), dtype=np.float32)
    amp = 1.0
    norm = 0.0
    for o in range(octaves):
        freq = base_freq * (2 ** o)
        grid = rng.random((freq, freq), dtype=np.float32)
        im = Image.fromarray((grid * 255.0).astype(np.uint8), mode="L")
        # Tile-safe upsample using padded wrap
        pad = np.pad(grid, 1, mode="wrap")
        im_p = Image.fromarray((pad * 255.0).astype(np.uint8), mode="L")
        scale = size / float(freq)
        up_w = int(round((freq + 2) * scale))
        im_up = im_p.resize((up_w, up_w), resample=Image.BICUBIC)
        off = int(round(scale))
        crop = np.array(im_up, dtype=np.float32)[off:off + size, off:off + size] / 255.0
        if crop.shape != (size, size):
            crop = np.array(im.resize((size, size), resample=Image.BICUBIC), dtype=np.float32) / 255.0
        acc += crop * amp
        norm += amp
        amp *= 0.52
    acc /= max(norm, 1e-6)
    acc = (acc - acc.min()) / max(acc.max() - acc.min(), 1e-6)
    return acc


def height_to_normal_png(height: np.ndarray, strength: float, out_path: str):
    # OpenGL tangent-space normal map (+Y up)
    dx = (np.roll(height, -1, axis=1) - np.roll(height, 1, axis=1)) * 0.5 * strength
    dy = (np.roll(height, 1, axis=0) - np.roll(height, -1, axis=0)) * 0.5 * strength
    nx = -dx
    ny = -dy
    nz = np.ones_like(height)
    length = np.sqrt(nx * nx + ny * ny + nz * nz) + 1e-6
    r = np.clip((nx / length * 0.5 + 0.5) * 255.0, 0, 255).astype(np.uint8)
    g = np.clip((ny / length * 0.5 + 0.5) * 255.0, 0, 255).astype(np.uint8)
    b = np.clip((nz / length * 0.5 + 0.5) * 255.0, 0, 255).astype(np.uint8)
    rgb = np.stack([r, g, b], axis=-1)
    Image.fromarray(rgb, mode="RGB").save(out_path, optimize=False)


def save_rgb_png(arr01: np.ndarray, out_path: str):
    u8 = np.clip(arr01 * 255.0, 0, 255).astype(np.uint8)
    Image.fromarray(u8, mode="RGB").save(out_path, optimize=False)


def save_metallic_gloss_png(metallic01: np.ndarray, smoothness01: np.ndarray, out_path: str):
    m = np.clip(metallic01 * 255.0, 0, 255).astype(np.uint8)
    s = np.clip(smoothness01 * 255.0, 0, 255).astype(np.uint8)
    rgba = np.stack([m, m, m, s], axis=-1)
    Image.fromarray(rgba, mode="RGBA").save(out_path, optimize=False)


def make_rune_mask_obelisk(size: int, seed: int) -> np.ndarray:
    """Draws crisp geometric Anunnaki vertical rune channels & border trim."""
    im = Image.new("L", (size, size), 0)
    dr = ImageDraw.Draw(im)
    cx = size // 2

    # Outer carved frame borders
    pad_x = int(size * 0.14)
    dr.rectangle([pad_x, int(size * 0.04), size - pad_x, int(size * 0.96)], outline=185, width=max(4, size // 96))
    pad_x2 = int(size * 0.21)
    dr.rectangle([pad_x2, int(size * 0.08), size - pad_x2, int(size * 0.92)], outline=140, width=max(2, size // 160))

    # Central vertical spine conduit
    dr.line([(cx, int(size * 0.10)), (cx, int(size * 0.90))], fill=255, width=max(5, size // 90))

    # Geometric glyphs stacked cleanly along spine
    y_positions = [0.16, 0.26, 0.36, 0.46, 0.56, 0.66, 0.76, 0.85]
    for i, yf in enumerate(y_positions):
        yc = int(size * yf)
        span = int(size * (0.11 if i % 2 == 0 else 0.085))
        lw = max(4, size // 110)
        if i % 3 == 0:
            # Winged diamond sigil
            pts = [(cx, yc - span), (cx + span, yc), (cx, yc + span), (cx - span, yc)]
            dr.polygon(pts, outline=255)
            dr.line(pts + [pts[0]], fill=255, width=lw)
            dr.ellipse([cx - lw * 2, yc - lw * 2, cx + lw * 2, yc + lw * 2], fill=255)
        elif i % 3 == 1:
            # Stepped chevron bar
            dr.line([(cx - span, yc - span // 2), (cx, yc + span // 3), (cx + span, yc - span // 2)], fill=255, width=lw)
            dr.line([(cx - span * 3 // 4, yc - span * 3 // 4), (cx + span * 3 // 4, yc - span * 3 // 4)], fill=220, width=lw)
            dr.line([(cx - span // 2, yc + span // 2), (cx + span // 2, yc + span // 2)], fill=200, width=lw)
        else:
            # Sun-ring glyph
            r = int(span * 0.72)
            dr.ellipse([cx - r, yc - r, cx + r, yc + r], outline=245, width=lw)
            dr.line([(cx - span, yc), (cx + span, yc)], fill=235, width=lw)
            dr.rectangle([cx - r // 3, yc - r // 3, cx + r // 3, yc + r // 3], fill=255)

    # Horizontal decorative frieze ticks
    for yf in (0.06, 0.21, 0.41, 0.61, 0.81, 0.94):
        yy = int(size * yf)
        dr.line([(int(size * 0.14), yy), (int(size * 0.26), yy)], fill=210, width=max(3, size // 140))
        dr.line([(int(size * 0.74), yy), (int(size * 0.86), yy)], fill=210, width=max(3, size // 140))

    return np.array(im, dtype=np.float32) / 255.0


def make_ring_rune_mask(size: int) -> np.ndarray:
    im = Image.new("L", (size, size), 0)
    dr = ImageDraw.Draw(im)
    # Continuous double degree rails along U (horizontal)
    for yf in (0.18, 0.82):
        yy = int(size * yf)
        dr.line([(0, yy), (size, yy)], fill=220, width=max(4, size // 110))
    # Central dashed astrolabe ticks
    n_ticks = 24
    for i in range(n_ticks):
        x0 = int((i + 0.15) * size / n_ticks)
        x1 = int((i + 0.85) * size / n_ticks)
        yc = size // 2
        if i % 3 == 0:
            r = size // 16
            dr.polygon([( (x0 + x1) // 2, yc - r), (x1, yc), ((x0 + x1) // 2, yc + r), (x0, yc)], outline=255)
            dr.line([((x0 + x1) // 2, yc - r), (x1, yc), ((x0 + x1) // 2, yc + r), (x0, yc), ((x0 + x1) // 2, yc - r)], fill=255, width=max(3, size // 140))
        else:
            dr.line([(x0, yc), (x1, yc)], fill=230, width=max(4, size // 120))
            dr.line([((x0 + x1) // 2, int(size * 0.25)), ((x0 + x1) // 2, int(size * 0.36))], fill=180, width=max(2, size // 190))
            dr.line([((x0 + x1) // 2, int(size * 0.64)), ((x0 + x1) // 2, int(size * 0.75))], fill=180, width=max(2, size // 190))
    return np.array(im, dtype=np.float32) / 255.0


def generate_textures(phase: str, prefix_map: dict, palette: dict, seed: int):
    out_dir = os.path.join(TEX_DIR, phase)
    os.makedirs(out_dir, exist_ok=True)
    S = 1024

    # 1) Pedestal Stone (lambert1) — weathered carved masonry blocks
    n_macro = tileable_fbm(S, seed + 1, octaves=5, base_freq=4)
    n_fine = tileable_fbm(S, seed + 2, octaves=4, base_freq=16)
    n_grime = tileable_fbm(S, seed + 3, octaves=4, base_freq=6)
    stone_h = 0.65 * n_macro + 0.35 * n_fine

    # Subtle ashlar mortar grid
    yy, xx = np.mgrid[0:S, 0:S]
    rows = 6
    row_h = S / rows
    row_idx = (yy / row_h).astype(np.int32)
    vy = (yy % row_h) / row_h
    cols = 3
    col_w = S / cols
    x_shift = (xx + (row_idx % 2) * (col_w * 0.5)) % S
    vx = (x_shift % col_w) / col_w
    mortar = np.minimum(np.minimum(vy, 1.0 - vy) * rows, np.minimum(vx, 1.0 - vx) * cols)
    seam = np.clip(mortar / 0.09, 0.0, 1.0)
    stone_h = stone_h * (0.55 + 0.45 * seam)

    c_dark = np.array(palette["ped_dark"], dtype=np.float32)
    c_light = np.array(palette["ped_light"], dtype=np.float32)
    c_dust = np.array(palette["ped_dust"], dtype=np.float32)
    ped_rgb = c_dark[None, None, :] + (c_light - c_dark)[None, None, :] * stone_h[..., None]
    dust_w = np.clip((n_grime - 0.55) * 1.6, 0.0, 0.45)[..., None]
    ped_rgb = ped_rgb * (1.0 - dust_w) + c_dust[None, None, :] * dust_w
    ped_rgb *= (0.72 + 0.28 * seam[..., None])
    ped_smooth = np.clip(0.18 + 0.22 * (1.0 - n_fine) * seam, 0.08, 0.42)
    ped_met = np.zeros((S, S), dtype=np.float32)

    p_l1 = prefix_map["lambert1"]
    save_rgb_png(ped_rgb, os.path.join(out_dir, f"{p_l1}_albedo.png"))
    height_to_normal_png(stone_h, 7.5, os.path.join(out_dir, f"{p_l1}_normal.png"))
    save_metallic_gloss_png(ped_met, ped_smooth, os.path.join(out_dir, f"{p_l1}_metallic.png"))

    # 2) Obelisk Body (Obelisk_m) — dark carved stone with recessed gold/cyan rune veins
    om_macro = tileable_fbm(S, seed + 11, octaves=5, base_freq=5)
    om_fine = tileable_fbm(S, seed + 12, octaves=4, base_freq=20)
    rune = make_rune_mask_obelisk(S, seed + 13)
    rune_soft = np.array(Image.fromarray((rune * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(radius=3.5)), dtype=np.float32) / 255.0

    om_base_h = 0.6 * om_macro + 0.4 * om_fine
    om_h = om_base_h * (1.0 - 0.48 * rune) - 0.18 * rune
    oc_dark = np.array(palette["ob_dark"], dtype=np.float32)
    oc_light = np.array(palette["ob_light"], dtype=np.float32)
    oc_inlay = np.array(palette["ob_inlay"], dtype=np.float32)
    oc_em = np.array(palette["ob_emissive"], dtype=np.float32)

    om_rgb = oc_dark[None, None, :] + (oc_light - oc_dark)[None, None, :] * om_base_h[..., None]
    # Dark bevel occlusion right around carved runes
    om_rgb *= (1.0 - 0.25 * np.clip(rune_soft - rune, 0.0, 1.0)[..., None])
    inlay_w = np.clip(rune * 0.92, 0.0, 1.0)[..., None]
    om_rgb = om_rgb * (1.0 - inlay_w) + oc_inlay[None, None, :] * inlay_w

    # Keep rock body strictly dielectric (R=0); faint metallic sheen only inside rune inlay
    om_met = np.clip(rune * 0.28, 0.0, 0.28)
    om_smooth = np.clip(0.24 + 0.24 * (1.0 - om_fine) + 0.30 * rune, 0.15, 0.78)
    om_em = np.clip((rune * 0.85 + rune_soft * 0.22)[..., None] * oc_em[None, None, :], 0.0, 1.0)

    p_ob = prefix_map["Obelisk_m"]
    save_rgb_png(om_rgb, os.path.join(out_dir, f"{p_ob}_albedo.png"))
    height_to_normal_png(om_h, 9.0, os.path.join(out_dir, f"{p_ob}_normal.png"))
    save_metallic_gloss_png(om_met, om_smooth, os.path.join(out_dir, f"{p_ob}_metallic.png"))
    save_rgb_png(om_em, os.path.join(out_dir, f"{p_ob}_emissive.png"))

    # 3) Astrolabe Rings (Rings_m) — aged Anunnaki bronze/oxidized brass + rune ticks
    rg_macro = tileable_fbm(S, seed + 21, octaves=4, base_freq=8)
    rg_brush = np.array(
        Image.fromarray((tileable_fbm(S, seed + 22, octaves=3, base_freq=16) * 255).astype(np.uint8))
        .resize((S // 6, S), resample=Image.BILINEAR)
        .resize((S, S), resample=Image.BILINEAR),
        dtype=np.float32
    ) / 255.0
    rg_rune = make_ring_rune_mask(S)
    rg_h = 0.45 * rg_macro + 0.35 * rg_brush - 0.30 * rg_rune

    rc_dark = np.array(palette["ring_dark"], dtype=np.float32)
    rc_light = np.array(palette["ring_light"], dtype=np.float32)
    rc_patina = np.array(palette["ring_patina"], dtype=np.float32)
    rc_em = np.array(palette["ring_emissive"], dtype=np.float32)

    rg_rgb = rc_dark[None, None, :] + (rc_light - rc_dark)[None, None, :] * (0.55 * rg_brush + 0.45 * rg_macro)[..., None]
    pat_w = np.clip((rg_macro - 0.62) * 1.8, 0.0, 0.42)[..., None]
    rg_rgb = rg_rgb * (1.0 - pat_w) + rc_patina[None, None, :] * pat_w
    rg_rgb = rg_rgb * (1.0 - rg_rune[..., None] * 0.75) + rc_em[None, None, :] * (rg_rune[..., None] * 0.75)

    # Realistic aged bronze/brass metallic (<= 0.70, R <= 178 -> never chrome-mirror)
    rg_met = np.clip(0.68 * (1.0 - pat_w[..., 0] * 0.85) * (1.0 - rg_rune * 0.6), 0.15, 0.70)
    rg_smooth = np.clip(0.56 + 0.22 * rg_brush - 0.24 * pat_w[..., 0] + 0.15 * rg_rune, 0.28, 0.84)
    rg_em = np.clip(rg_rune[..., None] * rc_em[None, None, :] * 0.90, 0.0, 1.0)

    p_rg = prefix_map["Rings_m"]
    save_rgb_png(rg_rgb, os.path.join(out_dir, f"{p_rg}_albedo.png"))
    height_to_normal_png(rg_h, 6.5, os.path.join(out_dir, f"{p_rg}_normal.png"))
    save_metallic_gloss_png(rg_met, rg_smooth, os.path.join(out_dir, f"{p_rg}_metallic.png"))
    save_rgb_png(rg_em, os.path.join(out_dir, f"{p_rg}_emissive.png"))

    print(f"[{phase}] Generated 11 PBR textures cleanly in {out_dir}")


# ---------------------------------------------------------------------------
# Blender Geometry Builders (Z-up, watertight, crisp bevels, clean UVs)
# ---------------------------------------------------------------------------

def make_mat(name: str, rgba=(0.5, 0.5, 0.5, 1.0)):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.use_nodes = True
    bsdf = m.node_tree.nodes.get("Principled BSDF")
    if bsdf:
        bsdf.inputs["Base Color"].default_value = rgba
    return m


def add_box_uv(bm, scale=0.45):
    uv_layer = bm.loops.layers.uv.verify()
    for f in bm.faces:
        n = f.normal
        ax, ay, az = abs(n.x), abs(n.y), abs(n.z)
        for loop in f.loops:
            co = loop.vert.co
            if az >= ax and az >= ay:
                u, v = co.x * scale, co.y * scale
            elif ax >= ay:
                u, v = co.y * scale, co.z * scale
            else:
                u, v = co.x * scale, co.z * scale
            loop[uv_layer].uv = (u, v)


def add_obelisk_face_uv(bm, z_min: float, z_max: float, max_half_w: float):
    """Centers U=0.5 cleanly on each cardinal shaft face so runes align symmetrically."""
    uv_layer = bm.loops.layers.uv.verify()
    zh = max(z_max - z_min, 1e-4)
    for f in bm.faces:
        n = f.normal
        ax, ay, az = abs(n.x), abs(n.y), abs(n.z)
        if az >= 0.72:
            for loop in f.loops:
                co = loop.vert.co
                loop[uv_layer].uv = (0.5 + co.x / (max_half_w * 2.4), 0.5 + co.y / (max_half_w * 2.4))
        elif ax >= ay:
            for loop in f.loops:
                co = loop.vert.co
                u = 0.5 + co.y / (max_half_w * 2.0)
                v = (co.z - z_min) / zh
                loop[uv_layer].uv = (u, v)
        else:
            for loop in f.loops:
                co = loop.vert.co
                u = 0.5 + co.x / (max_half_w * 2.0)
                v = (co.z - z_min) / zh
                loop[uv_layer].uv = (u, v)


def create_beveled_octagon_tier(name: str, z0: float, z1: float, r0: float, r1: float, bevel: float, mat, rot_deg=22.5):
    bm = bmesh.new()
    segs = 8
    rot = math.radians(rot_deg)
    bottom = []
    top = []
    for i in range(segs):
        a = rot + i * (2.0 * math.pi / segs)
        bottom.append(bm.verts.new((math.cos(a) * r0, math.sin(a) * r0, z0)))
        top.append(bm.verts.new((math.cos(a) * r1, math.sin(a) * r1, z1)))
    bm.faces.new(list(reversed(bottom)))
    bm.faces.new(top)
    for i in range(segs):
        ni = (i + 1) % segs
        bm.faces.new([bottom[i], bottom[ni], top[ni], top[i]])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    if bevel > 0.0:
        bmesh.ops.bevel(bm, geom=list(bm.edges), offset=bevel, segments=2, affect='EDGES', clamp_overlap=True)
    add_box_uv(bm, scale=0.42)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    obj = bpy.data.objects.new(name, me)
    obj.data.materials.append(mat)
    bpy.context.collection.objects.link(obj)
    return obj


def create_buttress(name: str, angle_deg: float, inner_r: float, outer_r: float, z0: float, z1: float, width: float, mat):
    bm = bmesh.new()
    hw = width * 0.5
    # Tapered wedge profile in local (+X outward, Y width, Z height)
    pts = [
        (inner_r, -hw, z0), (outer_r, -hw * 0.85, z0), (outer_r, hw * 0.85, z0), (inner_r, hw, z0),
        (inner_r, -hw * 0.78, z1), (inner_r + (outer_r - inner_r) * 0.34, -hw * 0.58, z1 * 0.72 + z0 * 0.28),
        (inner_r + (outer_r - inner_r) * 0.34, hw * 0.58, z1 * 0.72 + z0 * 0.28), (inner_r, hw * 0.78, z1),
    ]
    v = [bm.verts.new(p) for p in pts]
    bm.faces.new([v[0], v[3], v[2], v[1]])
    bm.faces.new([v[4], v[5], v[6], v[7]])
    bm.faces.new([v[0], v[1], v[5], v[4]])
    bm.faces.new([v[2], v[3], v[7], v[6]])
    bm.faces.new([v[1], v[2], v[6], v[5]])
    bm.faces.new([v[3], v[0], v[4], v[7]])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bmesh.ops.bevel(bm, geom=list(bm.edges), offset=0.032, segments=2, affect='EDGES', clamp_overlap=True)
    add_box_uv(bm, scale=0.50)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    obj = bpy.data.objects.new(name, me)
    obj.rotation_euler = (0.0, 0.0, math.radians(angle_deg))
    obj.data.materials.append(mat)
    bpy.context.collection.objects.link(obj)
    return obj


def create_corner_bollard(name: str, x: float, y: float, z0: float, h: float, w0: float, mat):
    bm = bmesh.new()
    w1 = w0 * 0.72
    zm = z0 + h * 0.78
    zt = z0 + h
    b = [bm.verts.new((-w0, -w0, z0)), bm.verts.new((w0, -w0, z0)), bm.verts.new((w0, w0, z0)), bm.verts.new((-w0, w0, z0))]
    m = [bm.verts.new((-w1, -w1, zm)), bm.verts.new((w1, -w1, zm)), bm.verts.new((w1, w1, zm)), bm.verts.new((-w1, w1, zm))]
    apex = bm.verts.new((0.0, 0.0, zt))
    bm.faces.new(list(reversed(b)))
    for i in range(4):
        ni = (i + 1) % 4
        bm.faces.new([b[i], b[ni], m[ni], m[i]])
        bm.faces.new([m[i], m[ni], apex])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bmesh.ops.bevel(bm, geom=list(bm.edges), offset=0.022, segments=1, affect='EDGES', clamp_overlap=True)
    add_box_uv(bm, scale=0.65)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    obj = bpy.data.objects.new(name, me)
    obj.location = (x, y, 0.0)
    obj.rotation_euler = (0.0, 0.0, math.atan2(y, x) + math.pi * 0.25)
    obj.data.materials.append(mat)
    bpy.context.collection.objects.link(obj)
    return obj


def chamfered_square_ring(bm, z: float, hw: float, ch: float):
    c = hw - ch
    pts = [
        (hw, -c, z), (c, -hw, z),
        (-c, -hw, z), (-hw, -c, z),
        (-hw, c, z), (-c, hw, z),
        (c, hw, z), (hw, c, z),
    ]
    return [bm.verts.new(p) for p in pts]


def create_lofted_obelisk_shaft(name: str, levels, mat, z_uv_min: float, z_uv_max: float, max_hw: float):
    bm = bmesh.new()
    rings = [chamfered_square_ring(bm, z, hw, ch) for (z, hw, ch) in levels]
    bm.faces.new(list(reversed(rings[0])))
    for ri in range(len(rings) - 1):
        a, b = rings[ri], rings[ri + 1]
        for i in range(8):
            ni = (i + 1) % 8
            bm.faces.new([a[i], a[ni], b[ni], b[i]])
    bm.faces.new(rings[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    add_obelisk_face_uv(bm, z_uv_min, z_uv_max, max_hw)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    obj = bpy.data.objects.new(name, me)
    obj.data.materials.append(mat)
    bpy.context.collection.objects.link(obj)
    return obj


def create_prong(name: str, x_sign: float, base_x: float, base_z: float, tip_x: float, tip_z: float,
                 base_wx: float, base_wy: float, mat, z_uv_min: float, z_uv_max: float, max_hw: float):
    """Sculpted curving fork-horn prong cradling the central glowing crystal."""
    bm = bmesh.new()
    # 5 segments rising with outward bow and sharp inward needle tip
    segs = [
        (0.00, base_x, base_z, base_wx, base_wy),
        (0.28, base_x + 0.16 * x_sign, base_z + (tip_z - base_z) * 0.25, base_wx * 0.96, base_wy * 0.88),
        (0.60, base_x + 0.24 * x_sign, base_z + (tip_z - base_z) * 0.56, base_wx * 0.82, base_wy * 0.72),
        (0.84, tip_x + 0.10 * x_sign, base_z + (tip_z - base_z) * 0.82, base_wx * 0.54, base_wy * 0.48),
    ]
    rings = []
    for _, cx, cz, hx, hy in segs:
        ch = min(hx, hy) * 0.30
        pts = [
            (cx + hx, -hy + ch, cz), (cx + hx - ch, -hy, cz),
            (cx - hx + ch, -hy, cz), (cx - hx, -hy + ch, cz),
            (cx - hx, hy - ch, cz), (cx - hx + ch, hy, cz),
            (cx + hx - ch, hy, cz), (cx + hx, hy - ch, cz),
        ]
        rings.append([bm.verts.new(p) for p in pts])
    bm.faces.new(list(reversed(rings[0])))
    for ri in range(len(rings) - 1):
        a, b = rings[ri], rings[ri + 1]
        for i in range(8):
            ni = (i + 1) % 8
            bm.faces.new([a[i], a[ni], b[ni], b[i]])
    apex = bm.verts.new((tip_x, 0.0, tip_z))
    top_r = rings[-1]
    for i in range(8):
        ni = (i + 1) % 8
        bm.faces.new([top_r[i], top_r[ni], apex])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    add_obelisk_face_uv(bm, z_uv_min, z_uv_max, max_hw)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    obj = bpy.data.objects.new(name, me)
    obj.data.materials.append(mat)
    bpy.context.collection.objects.link(obj)
    return obj


def create_side_fin(name: str, y_sign: float, base_y: float, z0: float, z1: float, mat, z_uv_min: float, z_uv_max: float, max_hw: float):
    """Secondary shorter sculpted fin on +/-Y for 360-degree silhouette depth."""
    bm = bmesh.new()
    segs = [
        (base_y, z0, 0.24, 0.16),
        (base_y + 0.12 * y_sign, z0 + (z1 - z0) * 0.45, 0.20, 0.14),
        (base_y + 0.06 * y_sign, z0 + (z1 - z0) * 0.80, 0.12, 0.09),
    ]
    rings = []
    for cy, cz, hx, hy in segs:
        ch = min(hx, hy) * 0.25
        pts = [
            (hx, cy - hy + ch, cz), (hx - ch, cy - hy, cz),
            (-hx + ch, cy - hy, cz), (-hx, cy - hy + ch, cz),
            (-hx, cy + hy - ch, cz), (-hx + ch, cy + hy, cz),
            (hx - ch, cy + hy, cz), (hx, cy + hy - ch, cz),
        ]
        rings.append([bm.verts.new(p) for p in pts])
    bm.faces.new(list(reversed(rings[0])))
    for ri in range(len(rings) - 1):
        a, b = rings[ri], rings[ri + 1]
        for i in range(8):
            ni = (i + 1) % 8
            bm.faces.new([a[i], a[ni], b[ni], b[i]])
    apex = bm.verts.new((0.0, base_y + 0.02 * y_sign, z1))
    top_r = rings[-1]
    for i in range(8):
        ni = (i + 1) % 8
        bm.faces.new([top_r[i], top_r[ni], apex])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    add_obelisk_face_uv(bm, z_uv_min, z_uv_max, max_hw)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    obj = bpy.data.objects.new(name, me)
    obj.data.materials.append(mat)
    bpy.context.collection.objects.link(obj)
    return obj


def create_astrolabe_ring(name: str, center: Vector, major_r: float, thick_r: float, thick_z: float,
                          rot_deg: tuple, mat, n_seg=48):
    """Watertight chamfered metallic ring with clean cylindrical UV wrapping along circumference."""
    bm = bmesh.new()
    # 8-point chamfered rectangular cross-section
    c = min(thick_r, thick_z) * 0.28
    profile = [
        (thick_r, -thick_z + c), (thick_r - c, -thick_z),
        (-thick_r + c, -thick_z), (-thick_r, -thick_z + c),
        (-thick_r, thick_z - c), (-thick_r + c, thick_z),
        (thick_r - c, thick_z), (thick_r, thick_z - c),
    ]
    n_p = len(profile)
    rings = []
    for i in range(n_seg):
        theta = i * (2.0 * math.pi / n_seg)
        ca, sa = math.cos(theta), math.sin(theta)
        # Subtle raised astrolabe clasp bulge at cardinal angles
        clasp = 1.24 if (i % (n_seg // 4) in (0, 1)) else 1.0
        verts_i = []
        for (pr, pz) in profile:
            rr = major_r + pr * clasp
            zz = pz * clasp
            verts_i.append(bm.verts.new((ca * rr, sa * rr, zz)))
        rings.append(verts_i)

    uv_layer = bm.loops.layers.uv.verify()
    for i in range(n_seg):
        ni = (i + 1) % n_seg
        u0 = (i / float(n_seg)) * 2.0
        u1 = ((i + 1) / float(n_seg)) * 2.0
        for j in range(n_p):
            nj = (j + 1) % n_p
            v0 = j / float(n_p)
            v1 = (j + 1) / float(n_p)
            f = bm.faces.new([rings[i][j], rings[ni][j], rings[ni][nj], rings[i][nj]])
            f.loops[0][uv_layer].uv = (u0, v0)
            f.loops[1][uv_layer].uv = (u1, v0)
            f.loops[2][uv_layer].uv = (u1, v1)
            f.loops[3][uv_layer].uv = (u0, v1)

    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    obj = bpy.data.objects.new(name, me)
    obj.location = center
    obj.rotation_euler = Euler([math.radians(a) for a in rot_deg], 'XYZ')
    obj.data.materials.append(mat)
    bpy.context.collection.objects.link(obj)
    return obj


def create_shaft_collar(name: str, z0: float, z1: float, hw: float, ch: float, mat):
    bm = bmesh.new()
    pad_ch = ch * 1.15
    a = chamfered_square_ring(bm, z0, hw * 0.94, pad_ch)
    b = chamfered_square_ring(bm, z0 + (z1 - z0) * 0.25, hw, pad_ch)
    c = chamfered_square_ring(bm, z1 - (z1 - z0) * 0.25, hw, pad_ch)
    d = chamfered_square_ring(bm, z1, hw * 0.94, pad_ch)
    bm.faces.new(list(reversed(a)))
    for r0, r1 in ((a, b), (b, c), (c, d)):
        for i in range(8):
            ni = (i + 1) % 8
            bm.faces.new([r0[i], r0[ni], r1[ni], r1[i]])
    bm.faces.new(d)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    uv_layer = bm.loops.layers.uv.verify()
    for f in bm.faces:
        for loop in f.loops:
            co = loop.vert.co
            ang = math.atan2(co.y, co.x)
            loop[uv_layer].uv = ((ang / (2.0 * math.pi) + 0.5) * 2.0, (co.z - z0) / max(z1 - z0, 1e-4))
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    obj = bpy.data.objects.new(name, me)
    obj.data.materials.append(mat)
    bpy.context.collection.objects.link(obj)
    return obj


def create_crystal_diamond(name: str, center: Vector, radius: float, height_scale: float, n_sides: int, mat, rot_deg=(0, 0, 0)):
    bm = bmesh.new()
    hz = radius * height_scale
    mid_top = []
    mid_bot = []
    for i in range(n_sides):
        a = i * (2.0 * math.pi / n_sides)
        mid_top.append(bm.verts.new((math.cos(a) * radius * 0.90, math.sin(a) * radius * 0.90, hz * 0.28)))
        a2 = a + math.pi / n_sides
        mid_bot.append(bm.verts.new((math.cos(a2) * radius * 0.90, math.sin(a2) * radius * 0.90, -hz * 0.28)))
    apex_top = bm.verts.new((0.0, 0.0, hz))
    apex_bot = bm.verts.new((0.0, 0.0, -hz))
    for i in range(n_sides):
        ni = (i + 1) % n_sides
        bm.faces.new([mid_top[i], mid_top[ni], apex_top])
        bm.faces.new([mid_bot[ni], mid_bot[i], apex_bot])
        bm.faces.new([mid_bot[i], mid_top[i], mid_top[ni]])
        bm.faces.new([mid_bot[i], mid_top[ni], mid_bot[ni]])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    add_box_uv(bm, scale=1.0)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    obj = bpy.data.objects.new(name, me)
    obj.location = center
    obj.rotation_euler = Euler([math.radians(a) for a in rot_deg], 'XYZ')
    obj.data.materials.append(mat)
    bpy.context.collection.objects.link(obj)
    return obj


def build_and_export_obelisk(phase: str, stem: str, variant_cfg: dict, tex_prefix_map: dict, palette: dict, seed: int):
    generate_textures(phase, tex_prefix_map, palette, seed)

    bpy.ops.wm.read_factory_settings(use_empty=True)

    # Exact material slot names preserved for Unity .fbx.meta externalObjects
    m_ped = make_mat("lambert1", (*palette["ped_light"], 1.0))
    m_ob = make_mat("Obelisk_m", (*palette["ob_light"], 1.0))
    m_ring = make_mat("Rings_m", (*palette["ring_light"], 1.0))
    m_orb = make_mat("Orb_glow", (*palette["orb_base"], 1.0))

    h_scale = variant_cfg["h_scale"]
    prong_spread = variant_cfg["prong_spread"]
    orb_z = 5.42 * h_scale

    parts = []
    # 1) Stepped octagonal pedestal (lambert1) — grounded cleanly at z=0.00
    parts.append(create_beveled_octagon_tier("Ped_Base", 0.00, 0.36, 1.62, 1.56, 0.055, m_ped))
    parts.append(create_beveled_octagon_tier("Ped_Mid", 0.33, 0.68, 1.28, 1.20, 0.048, m_ped))
    parts.append(create_beveled_octagon_tier("Ped_Top", 0.65, 1.06, 0.96, 0.84, 0.042, m_ped))

    for ang in (0.0, 90.0, 180.0, 270.0):
        parts.append(create_buttress(f"Ped_Buttress_{int(ang)}", ang, 0.62, 1.48, 0.04, 1.52 * h_scale, 0.38, m_ped))

    for ang in (45.0, 135.0, 225.0, 315.0):
        rad = math.radians(ang)
        bx, by = math.cos(rad) * 1.30, math.sin(rad) * 1.30
        parts.append(create_corner_bollard(f"Ped_Bollard_{int(ang)}", bx, by, 0.30, 0.96, 0.145, m_ped))

    # 2) Monolithic chamfered obelisk shaft + forked cradle (Obelisk_m)
    z_uv_min = 0.90
    z_uv_max = 6.95 * h_scale
    shaft_levels = [
        (0.90, 0.72, 0.19),
        (1.22, 0.64, 0.17),
        (2.40 * h_scale, 0.57, 0.16),
        (3.85 * h_scale, 0.50, 0.145),
        (4.35 * h_scale, 0.56, 0.16),  # Slight flaring crown saddle
        (4.62 * h_scale, 0.44, 0.13),  # Saddle top cradling the crystal
    ]
    parts.append(create_lofted_obelisk_shaft("Ob_Shaft", shaft_levels, m_ob, z_uv_min, z_uv_max, 0.72))

    # Twin tall curving fork prongs on +/-X cradling the glowing orb
    parts.append(create_prong(
        "Ob_Prong_PosX", +1.0, 0.34, 4.30 * h_scale, 0.52 * prong_spread, 6.95 * h_scale,
        0.18, 0.28, m_ob, z_uv_min, z_uv_max, 0.72
    ))
    parts.append(create_prong(
        "Ob_Prong_NegX", -1.0, -0.34, 4.30 * h_scale, -0.52 * prong_spread, 6.95 * h_scale,
        0.18, 0.28, m_ob, z_uv_min, z_uv_max, 0.72
    ))
    # Secondary sculpted guardian fins on +/-Y for strong 360-degree silhouette
    parts.append(create_side_fin("Ob_Fin_PosY", +1.0, 0.40, 3.65 * h_scale, 5.75 * h_scale, m_ob, z_uv_min, z_uv_max, 0.72))
    parts.append(create_side_fin("Ob_Fin_NegY", -1.0, -0.40, 3.65 * h_scale, 5.75 * h_scale, m_ob, z_uv_min, z_uv_max, 0.72))

    # 3) Machined metallic collar bands + 2 concentric astrolabe rings (Rings_m)
    parts.append(create_shaft_collar("Ring_Collar_Low", 1.12, 1.32, 0.72, 0.19, m_ring))
    parts.append(create_shaft_collar("Ring_Collar_Mid", 2.32 * h_scale, 2.52 * h_scale, 0.635, 0.17, m_ring))
    parts.append(create_shaft_collar("Ring_Collar_High", 4.18 * h_scale, 4.40 * h_scale, 0.615, 0.17, m_ring))
    if variant_cfg.get("extra_collar"):
        parts.append(create_shaft_collar("Ring_Collar_Extra", 3.22 * h_scale, 3.38 * h_scale, 0.59, 0.16, m_ring))

    orb_center = Vector((0.0, 0.0, orb_z))
    parts.append(create_astrolabe_ring(
        "Ring_Outer", orb_center, 1.46 * variant_cfg["ring_scale"], 0.068, 0.125,
        variant_cfg["ring1_rot"], m_ring, n_seg=48
    ))
    parts.append(create_astrolabe_ring(
        "Ring_Inner", orb_center, 1.08 * variant_cfg["ring_scale"], 0.052, 0.095,
        variant_cfg["ring2_rot"], m_ring, n_seg=44
    ))

    # 4) Glowing faceted Anunnaki crystal core + 4 symmetric orbiting crystal shards (Orb_glow)
    parts.append(create_crystal_diamond("Orb_Core", orb_center, 0.31, 1.48, 8, m_orb))
    for i in range(4):
        ang = math.radians(i * 90.0 + 45.0)
        sx = math.cos(ang) * 0.72
        sy = math.sin(ang) * 0.72
        sz = orb_z + (0.14 if i % 2 == 0 else -0.14)
        parts.append(create_crystal_diamond(f"Orb_Shard_{i}", Vector((sx, sy, sz)), 0.085, 1.9, 6, m_orb, rot_deg=(12 * (1 if i % 2 == 0 else -1), 0, i * 90)))

    # Join all parts cleanly into a single mesh object preserving all 4 material slots
    bpy.ops.object.select_all(action='DESELECT')
    for o in parts:
        o.select_set(True)
    bpy.context.view_layer.objects.active = parts[0]
    bpy.ops.object.join()
    joined = bpy.context.view_layer.objects.active
    joined.name = stem
    joined.data.name = stem

    # Apply transforms cleanly & clamp exact min_z = 0.000
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    bm = bmesh.new()
    bm.from_mesh(joined.data)
    min_z = min(v.co.z for v in bm.verts)
    bmesh.ops.translate(bm, verts=bm.verts, vec=Vector((0.0, 0.0, -min_z)))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(joined.data)
    bm.free()

    # Stats check
    me = joined.data
    xs = [v.co.x for v in me.vertices]
    ys = [v.co.y for v in me.vertices]
    zs = [v.co.z for v in me.vertices]
    mats = [s.material.name for s in joined.material_slots if s.material]
    print(f"[{phase}/{stem}] verts={len(me.vertices)} polys={len(me.polygons)} "
          f"dim=({max(xs)-min(xs):.2f} x {max(ys)-min(ys):.2f} x {max(zs)-min(zs):.2f}) "
          f"minZ={min(zs):.4f} mats={mats}")

    out_fbx = os.path.join(MODELS_DIR, phase, f"{stem}.fbx")
    bpy.ops.object.select_all(action='DESELECT')
    joined.select_set(True)
    bpy.context.view_layer.objects.active = joined
    bpy.ops.export_scene.fbx(
        filepath=out_fbx,
        use_selection=True,
        apply_scale_options='FBX_SCALE_UNITS',
        axis_forward='-Z',
        axis_up='Y',
        use_mesh_modifiers=True,
        mesh_smooth_type='FACE',
        add_leaf_bones=False,
        bake_anim=False,
        path_mode='AUTO',
    )
    print(f"  EXPORTED -> {out_fbx} ({os.path.getsize(out_fbx):,} bytes)")


def main():
    # Phase 1 — Khar-Dûn Desert Sandstone & Solar Amber/Gold Obelisk
    build_and_export_obelisk(
        phase="Phase1",
        stem="kd_obelisk_xulazar",
        variant_cfg={
            "h_scale": 1.00,
            "prong_spread": 1.00,
            "ring_scale": 1.00,
            "ring1_rot": (24.0, -18.0, 12.0),
            "ring2_rot": (-34.0, 26.0, -16.0),
            "extra_collar": False,
        },
        tex_prefix_map={
            "lambert1": "kd_obelisk_xulazar_0_lambert1",
            "Obelisk_m": "kd_obelisk_xulazar_4_obelisk_m",
            "Rings_m": "kd_obelisk_xulazar_6_rings_m",
        },
        palette={
            "ped_dark": (0.24, 0.19, 0.15),
            "ped_light": (0.50, 0.40, 0.30),
            "ped_dust": (0.62, 0.49, 0.34),
            "ob_dark": (0.11, 0.10, 0.11),
            "ob_light": (0.28, 0.23, 0.19),
            "ob_inlay": (0.86, 0.63, 0.24),
            "ob_emissive": (1.00, 0.64, 0.18),
            "ring_dark": (0.30, 0.21, 0.12),
            "ring_light": (0.76, 0.56, 0.28),
            "ring_patina": (0.22, 0.38, 0.36),
            "ring_emissive": (0.30, 0.92, 0.98),
            "orb_base": (1.00, 0.68, 0.22),
        },
        seed=101,
    )

    # Phase 9 — Mar de Névoa Ômega Sea-Worn Basalt, Oxidized Brass & Turquoise-Cyan Obelisk
    build_and_export_obelisk(
        phase="Phase9",
        stem="f9_obelisk_of_xulazar",
        variant_cfg={
            "h_scale": 1.06,
            "prong_spread": 1.12,
            "ring_scale": 1.05,
            "ring1_rot": (-22.0, 20.0, -14.0),
            "ring2_rot": (36.0, -24.0, 18.0),
            "extra_collar": True,
        },
        tex_prefix_map={
            "lambert1": "f9_obelisk_of_xulazar_0_lambert1",
            "Obelisk_m": "f9_obelisk_of_xulazar_2_obelisk_m",
            "Rings_m": "f9_obelisk_of_xulazar_4_rings_m",
        },
        palette={
            "ped_dark": (0.14, 0.17, 0.20),
            "ped_light": (0.34, 0.39, 0.42),
            "ped_dust": (0.48, 0.54, 0.55),
            "ob_dark": (0.07, 0.10, 0.13),
            "ob_light": (0.18, 0.24, 0.29),
            "ob_inlay": (0.24, 0.78, 0.84),
            "ob_emissive": (0.20, 0.92, 0.98),
            "ring_dark": (0.20, 0.24, 0.20),
            "ring_light": (0.64, 0.54, 0.34),
            "ring_patina": (0.18, 0.48, 0.44),
            "ring_emissive": (0.22, 0.95, 0.88),
            "orb_base": (0.24, 0.94, 0.96),
        },
        seed=909,
    )


if __name__ == "__main__":
    main()
