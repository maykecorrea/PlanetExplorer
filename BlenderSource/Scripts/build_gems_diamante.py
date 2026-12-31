"""
build_gems_diamante.py
Production Blender 4.0.2 script generating all 6 AAA Diamond (Diamante) socketable gems:
  - gem_diamante_t1: Raw translucent rough cubic-octahedral diamond crystal
  - gem_diamante_t2: Cushion brilliant-cut icy diamond
  - gem_diamante_t3: Classic round brilliant-cut diamond (Tolkowsky starburst facets)
  - gem_diamante_t4: Inverted shield / trillion-shield diamond in heavy armored gold & silver bezel
  - gem_diamante_t5: 8-pointed celestial starburst diamond with interwoven gold & silver wire arcs
  - gem_diamante_t6: Pillowed octagonal sovereign medallion diamond with floral filigree collar & plasma vortex

Matches Game/Assets/Resources/Textures/UI/Items/gem_diamante_t{1..6}.png silhouettes,
material tiers, and core glows via aaa_gem_bp_pipeline.py.

CLI usage (headless Blender 4.0.2):
  blender --background --python BlenderSource/Scripts/build_gems_diamante.py
  blender --background --python BlenderSource/Scripts/build_gems_diamante.py -- --no-qa
  blender --background --python BlenderSource/Scripts/build_gems_diamante.py -- --only gem_diamante_t4,gem_diamante_t6
"""
import math
import random
import sys
from pathlib import Path

SCRIPTS_DIR = Path(__file__).resolve().parent
if str(SCRIPTS_DIR) not in sys.path:
    sys.path.insert(0, str(SCRIPTS_DIR))

import bpy
import bmesh
from mathutils import Vector

import aaa_gem_bp_pipeline as P

QA_DIR = Path("/tmp/pe_jb_qa")
SHEET_OUT = QA_DIR / "sheet_diamante.png"
ALL_IDS = [f"gem_diamante_t{t}" for t in range(1, 7)]


# =============================================================================
# CLI & MATERIAL HELPERS
# =============================================================================

def _parse_cli_args():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else sys.argv[1:]
    do_qa = "--no-qa" not in argv
    only = None
    for idx, arg in enumerate(argv):
        if arg == "--only" and idx + 1 < len(argv):
            only = {tok.strip() for tok in argv[idx + 1].split(",") if tok.strip()}
        elif arg.startswith("--only="):
            only = {tok.strip() for tok in arg.split("=", 1)[1].split(",") if tok.strip()}
    return do_qa, only


def _trim_spec(trims: dict, key: str) -> dict:
    info = trims[key]
    return P.register_unity_mat_spec(
        mat_name=info["mat_name"],
        kind="Gems",
        existing_mat_guid=info["mat_guid"],
    )


def _create_diamond_materials(
    gem_id: str,
    pbr_cfg: dict,
    unity_emission_color=(1.0, 1.0, 1.0),
    blender_emission_strength: float = 0.8,
    blender_roughness: float = 0.06,
    blender_transmission: float = 0.08,
    bump_strength: float = 0.65,
    unity_bump_scale: float = 0.9,
    unity_smoothness: float = 0.95,
):
    icon_path = P.UI_GEMS_DIR / f"{gem_id}.png"
    pbr = P.build_gem_pbr_from_icon(gem_id, icon_path, **pbr_cfg)
    mat_name = f"Mat_{gem_id}"
    bl_mat = P.make_blender_pbr_mat(
        name=mat_name,
        albedo_path=pbr["albedo"],
        normal_path=pbr["normal"],
        metallic_path=pbr["metallic"],
        emissive_path=pbr["emissive"],
        metallic=0.0,
        roughness=blender_roughness,
        ior=2.417,
        transmission=blender_transmission,
        coat_weight=0.95,
        emission_strength=blender_emission_strength,
        bump_strength=bump_strength,
    )
    unity_spec = P.register_unity_mat_spec(
        mat_name=mat_name,
        kind="Gems",
        albedo_guid=pbr["albedo_guid"],
        normal_guid=pbr["normal_guid"],
        metallic_guid=pbr["metallic_guid"],
        emissive_guid=pbr["emissive_guid"],
        base_color=(1.0, 1.0, 1.0, 1.0),
        emission_color=unity_emission_color,
        metallic=0.0,  # Strict dielectric; RGBA metallic map keeps R=G=B=0
        smoothness=unity_smoothness,
        bump_scale=unity_bump_scale,
        clear_coat_mask=0.9,
    )
    return bl_mat, unity_spec, pbr


# =============================================================================
# GEOMETRY HELPERS (PRECISION FACETS, POLYGON OFFSETS & JEWELRY METALWORK)
# =============================================================================

def _bounds_xz(objs):
    bpy.context.view_layer.update()
    xs, zs = [], []
    for o in objs:
        if o is None or o.type != "MESH":
            continue
        for corner in o.bound_box:
            wc = o.matrix_world @ Vector(corner)
            xs.append(wc.x)
            zs.append(wc.z)
    return (min(xs), max(xs), min(zs), max(zs))


def _poly_bbox_xz(pts):
    xs = [p[0] for p in pts]
    zs = [p[1] for p in pts]
    return (min(xs), max(xs), min(zs), max(zs))


def _poly_radius_at_angle(pts, angle_rad: float) -> float:
    """Exact ray-segment intersection radius of a star-shaped closed 2D X-Z polygon at angle_rad."""
    dx, dz = math.cos(angle_rad), math.sin(angle_rad)
    n = len(pts)
    best = None
    for i in range(n):
        ax, az = pts[i]
        bx, bz = pts[(i + 1) % n]
        ex, ez = bx - ax, bz - az
        denom = dx * ez - dz * ex
        if abs(denom) < 1e-8:
            continue
        t = (ax * ez - az * ex) / denom
        u = (ax * dz - az * dx) / denom
        if t > 0.0 and -1e-5 <= u <= 1.0 + 1e-5:
            if best is None or t < best:
                best = t
    return best if best is not None else 0.48


def _surface_y_front(scale_r: float, depth_front: float, table_scale: float, crown_mid_scale: float, crown_mid_y: float, girdle_thick: float) -> float:
    """Piecewise-linear crown surface Y (-Y front) matching P.make_cut_gem."""
    pts = [
        (0.0, -depth_front),
        (table_scale, -depth_front),
        (crown_mid_scale, -depth_front * crown_mid_y),
        (1.0, -girdle_thick * 0.5),
    ]
    s = max(0.0, min(1.05, scale_r))
    for i in range(len(pts) - 1):
        s0, y0 = pts[i]
        s1, y1 = pts[i + 1]
        if s <= s1 or i == len(pts) - 2:
            t = 0.0 if abs(s1 - s0) < 1e-6 else (s - s0) / (s1 - s0)
            return y0 + (y1 - y0) * t
    return -girdle_thick * 0.5


def _surface_y_back(scale_r: float, depth_back: float, pav_mid_scale: float, pav_mid_y: float, girdle_thick: float, culet_scale: float) -> float:
    """Piecewise-linear pavilion surface Y (+Y back) matching P.make_cut_gem."""
    pts = [
        (culet_scale, depth_back),
        (pav_mid_scale, depth_back * pav_mid_y),
        (1.0, girdle_thick * 0.5),
    ]
    s = max(0.0, min(1.05, scale_r))
    for i in range(len(pts) - 1):
        s0, y0 = pts[i]
        s1, y1 = pts[i + 1]
        if s <= s1 or i == len(pts) - 2:
            t = 0.0 if abs(s1 - s0) < 1e-6 else (s - s0) / (s1 - s0)
            return y0 + (y1 - y0) * t
    return girdle_thick * 0.5


def _inset_polygon_2d(pts, dist: float, miter_cap: float = 1.9):
    """Inset a simple closed 2D X-Z polygon inward by uniform perpendicular offset with miter clamping."""
    n = len(pts)
    cx = sum(p[0] for p in pts) / n
    cz = sum(p[1] for p in pts) / n
    centroid = Vector((cx, cz))

    # Signed area check to orient inward edge normals cleanly
    area2 = 0.0
    for i in range(n):
        x0, z0 = pts[i]
        x1, z1 = pts[(i + 1) % n]
        area2 += x0 * z1 - x1 * z0
    sign = 1.0 if area2 >= 0.0 else -1.0

    edge_normals = []
    for i in range(n):
        p0 = Vector(pts[i])
        p1 = Vector(pts[(i + 1) % n])
        e = p1 - p0
        if e.length < 1e-6:
            n_in = (centroid - p0).normalized()
        else:
            e.normalize()
            n_in = Vector((-e.y * sign, e.x * sign))
        edge_normals.append(n_in)

    out = []
    for i in range(n):
        n_prev = edge_normals[(i - 1) % n]
        n_curr = edge_normals[i]
        bis = n_prev + n_curr
        if bis.length < 1e-5:
            bis = n_curr
            miter = 1.0
        else:
            bis.normalize()
            denom = max(0.35, bis.dot(n_curr))
            miter = min(miter_cap, 1.0 / denom)
        p = Vector(pts[i]) + bis * (dist * miter)
        out.append((p.x, p.y))
    return out


def _make_brilliant_cut_gem(
    name: str,
    poly_2d,
    depth_front: float = 0.17,
    depth_back: float = 0.36,
    table_scale: float = 0.56,
    crown_star_scale: float = 0.74,
    crown_star_y: float = 0.68,
    crown_mid_scale: float = 0.89,
    crown_mid_y: float = 0.34,
    girdle_thick: float = 0.042,
    pav_upper_scale: float = 0.82,
    pav_upper_y: float = 0.30,
    pav_mid_scale: float = 0.48,
    pav_mid_y: float = 0.68,
    culet_scale: float = 0.032,
    mat=None,
    bevel_w: float = 0.003,
    star_relief_y: float = 0.0,
    bbox_override=None,
):
    """
    True staggered multi-tier brilliant-cut diamond (table, star facets, kite bezels,
    faceted girdle, lower-girdle halves, deep pavilion mains, small culet).
    Half-step rotational staggering creates authentic triangular diamond scintillation facets.
    """
    n = len(poly_2d)
    half_step_rad = math.pi / n
    bm = bmesh.new()

    slices = [
        (-depth_front, table_scale, 0.0, 0.0),
        (-depth_front * crown_star_y, crown_star_scale, half_step_rad, -star_relief_y),
        (-depth_front * crown_mid_y, crown_mid_scale, 0.0, 0.0),
        (-girdle_thick * 0.5, 1.0, 0.0, 0.0),
        (girdle_thick * 0.5, 1.0, 0.0, 0.0),
        (depth_back * pav_upper_y, pav_upper_scale, half_step_rad, star_relief_y),
        (depth_back * pav_mid_y, pav_mid_scale, 0.0, 0.0),
        (depth_back, culet_scale, half_step_rad, 0.0),
    ]

    rings = []
    for yy, sc, rot, alt_y in slices:
        cr, sr = math.cos(rot), math.sin(rot)
        ring = []
        for idx, (px, pz) in enumerate(poly_2d):
            lx, lz = px * sc, pz * sc
            rx = lx * cr - lz * sr
            rz = lx * sr + lz * cr
            y_off = alt_y if (idx % 2 == 0) else -alt_y
            ring.append(bm.verts.new((rx, yy + y_off, rz)))
        rings.append(ring)

    front_center = bm.verts.new((0.0, -depth_front - 0.004, 0.0))
    for i in range(n):
        j = (i + 1) % n
        bm.faces.new((front_center, rings[0][j], rings[0][i]))

    for r_idx in range(len(rings) - 1):
        r0 = rings[r_idx]
        r1 = rings[r_idx + 1]
        for i in range(n):
            j = (i + 1) % n
            bm.faces.new((r0[i], r0[j], r1[j], r1[i]))

    back_center = bm.verts.new((0.0, depth_back + 0.008, 0.0))
    for i in range(n):
        j = (i + 1) % n
        bm.faces.new((back_center, rings[-1][i], rings[-1][j]))

    obj = P._finalize_bmesh(name, bm, mat=mat, flat_shade=True)
    if bevel_w > 0.0:
        P.apply_bevel(obj, width=bevel_w, segments=1, angle_limit_deg=18.0)
    P.assign_front_planar_uv(obj, pad=0.03, fit_square=True, bbox_override=bbox_override)
    return obj


def _make_chamfered_bezel_collar(name: str, outer_pts, inner_pts, profile, mat=None, flat_shade=True, uv_scale=2.4):
    """
    Loft a solid watertight chamfered armor collar ring from paired 2D contours.
    profile: list of (lerp_outer_to_inner_t, y_pos) ordered around the closed tube cross-section.
    """
    n = len(outer_pts)
    bm = bmesh.new()
    rings = []
    for t_in, y_pos in profile:
        ring = []
        for i in range(n):
            ox, oz = outer_pts[i]
            ix, iz = inner_pts[i]
            x = ox + (ix - ox) * t_in
            z = oz + (iz - oz) * t_in
            ring.append(bm.verts.new((x, y_pos, z)))
        rings.append(ring)

    m = len(rings)
    for r_idx in range(m):
        r0 = rings[r_idx]
        r1 = rings[(r_idx + 1) % m]
        for i in range(n):
            j = (i + 1) % n
            bm.faces.new((r0[i], r0[j], r1[j], r1[i]))

    obj = P._finalize_bmesh(name, bm, mat=mat, flat_shade=flat_shade)
    P.apply_bevel(obj, width=0.004, segments=1, angle_limit_deg=28.0)
    P.assign_box_uv(obj, scale=uv_scale)
    return obj


def _make_metal_bead(name: str, loc, radius: float, mat, scale=(1.0, 0.72, 1.0)):
    bead = P.make_uv_sphere(name, radius=radius, segs=14, rings=10, mat=mat, loc=loc, flat_shade=False, scale=scale)
    P.assign_box_uv(bead, scale=3.2)
    return bead


def _sample_polyline_catmull(ctrl_pts, samples_per_seg: int = 8):
    """Smooth open Catmull-Rom interpolation across 3D control points."""
    pts = [Vector(p) for p in ctrl_pts]
    if len(pts) < 2:
        return pts
    ext = [pts[0] + (pts[0] - pts[1])] + pts + [pts[-1] + (pts[-1] - pts[-2])]
    out = []
    for i in range(1, len(ext) - 2):
        p0, p1, p2, p3 = ext[i - 1], ext[i], ext[i + 1], ext[i + 2]
        steps = samples_per_seg if i < len(ext) - 3 else samples_per_seg + 1
        for k in range(steps):
            t = k / samples_per_seg
            t2 = t * t
            t3 = t2 * t
            pos = 0.5 * (
                (2.0 * p1)
                + (-p0 + p2) * t
                + (2.0 * p0 - 5.0 * p1 + 4.0 * p2 - p3) * t2
                + (-p0 + 3.0 * p1 - 3.0 * p2 + p3) * t3
            )
            out.append(pos)
    return out


# =============================================================================
# T1: RAW TRANSLUCENT ROUGH CUBIC-OCTAHEDRAL DIAMOND CRYSTAL
# =============================================================================

def _make_rough_cubocta_diamond(name: str, mat, seed: int = 101):
    """
    Raw cubic-octahedral diamond matching gem_diamante_t1.png:
    prominent inverted-triangle octahedral cleavage face on the front (-Y),
    hexagonal-octahedral silhouette, low-amplitude crystalline displacement,
    and sharp flat frosted bevels.
    """
    rng = random.Random(seed)
    bm = bmesh.new()

    # Exact silhouette rings matched to gem_diamante_t1.png (w/h = 0.964)
    # Front inverted triangle (broad flat top edge at Z=+0.24, sharp point at Z=-0.42)
    f_tl = bm.verts.new((-0.365, -0.255, 0.242))
    f_tm = bm.verts.new((0.002, -0.272, 0.252))
    f_tr = bm.verts.new((0.352, -0.252, 0.236))
    f_ml = bm.verts.new((-0.205, -0.268, -0.095))
    f_mr = bm.verts.new((0.198, -0.264, -0.102))
    f_bt = bm.verts.new((-0.006, -0.250, -0.428))

    # Girdle band (8 rough octagonal corners forming cubic-octahedral crystal habit)
    g_raw = [
        (0.000, -0.030, 0.495),   # 0 top apex
        (-0.245, -0.015, 0.415),  # 1 top-left shoulder
        (-0.468, -0.028, 0.238),  # 2 upper-left cheek
        (-0.476, 0.012, -0.015),  # 3 mid-left flank
        (-0.448, -0.010, -0.248), # 4 lower-left cheek
        (-0.235, 0.008, -0.418),  # 5 bottom-left bevel
        (-0.004, 0.022, -0.492),  # 6 bottom apex
        (0.228, -0.006, -0.414),  # 7 bottom-right bevel
        (0.456, 0.014, -0.242),   # 8 lower-right cheek
        (0.468, -0.018, 0.006),   # 9 mid-right flank
        (0.448, 0.010, 0.246),    # 10 upper-right cheek
        (0.226, -0.012, 0.416),   # 11 top-right shoulder
    ]
    g = [bm.verts.new((x + rng.uniform(-0.008, 0.008), y + rng.uniform(-0.010, 0.010), z + rng.uniform(-0.008, 0.008))) for (x, y, z) in g_raw]

    # Back (+Y) octahedral upright triangle opposite the front inverted triangle
    b_bm = bm.verts.new((0.008, 0.268, -0.258))
    b_bl = bm.verts.new((-0.345, 0.250, -0.235))
    b_br = bm.verts.new((0.355, 0.248, -0.228))
    b_ml = bm.verts.new((-0.195, 0.266, 0.105))
    b_mr = bm.verts.new((0.188, 0.262, 0.098))
    b_tp = bm.verts.new((0.002, 0.255, 0.432))

    # Front inverted triangle cleavage face (crisp flat inner table)
    bm.faces.new((f_tl, f_tm, f_mr, f_ml))
    bm.faces.new((f_tm, f_tr, f_mr))
    bm.faces.new((f_ml, f_mr, f_bt))

    # Front octahedral shoulder facets connecting inner triangle to 12-corner rough girdle
    front_tris_quads = [
        (f_tl, g[1], g[0], f_tm),
        (f_tm, g[0], g[11], f_tr),
        (f_tl, g[2], g[1]),
        (f_tr, g[11], g[10]),
        (f_tl, f_ml, g[3], g[2]),
        (f_tr, g[10], g[9], f_mr),
        (f_ml, g[4], g[3]),
        (f_mr, g[9], g[8]),
        (f_ml, f_bt, g[5], g[4]),
        (f_mr, g[8], g[7], f_bt),
        (f_bt, g[6], g[5]),
        (f_bt, g[7], g[6]),
    ]
    for fverts in front_tris_quads:
        bm.faces.new(fverts)

    # Back (+Y) octahedral cleavage face & facets
    bm.faces.new((b_br, b_bm, b_ml, b_mr))
    bm.faces.new((b_bm, b_bl, b_ml))
    bm.faces.new((b_mr, b_ml, b_tp))

    back_tris_quads = [
        (b_tp, g[0], g[1], b_ml),
        (b_tp, b_mr, g[11], g[0]),
        (b_ml, g[1], g[2]),
        (b_mr, g[10], g[11]),
        (b_ml, g[2], g[3], b_bl),
        (b_mr, b_br, g[9], g[10]),
        (b_bl, g[3], g[4]),
        (b_br, g[8], g[9]),
        (b_bl, g[4], g[5], b_bm),
        (b_br, b_bm, g[7], g[8]),
        (b_bm, g[5], g[6]),
        (b_bm, g[6], g[7]),
    ]
    for fverts in back_tris_quads:
        bm.faces.new(fverts)

    # Subtle low-amplitude crystalline fracture jitter preserving flat front triangle
    front_core = {f_tl, f_tm, f_tr, f_ml, f_mr, f_bt}
    for v in bm.verts:
        if v in front_core:
            v.co += Vector((rng.uniform(-0.004, 0.004), rng.uniform(-0.003, 0.003), rng.uniform(-0.004, 0.004)))
        else:
            p = v.co
            d = 1.0 + 0.018 * math.sin(p.x * 7.2 + 0.4) * math.cos(p.z * 6.8 - 0.3) + 0.012 * math.sin(p.y * 8.4 + 1.2)
            v.co = p * d

    obj = P._finalize_bmesh(name, bm, mat=mat, flat_shade=True)
    # Frosted rough primary bevel + micro chipped edge bevel
    P.apply_bevel(obj, width=0.020, segments=1, angle_limit_deg=20.0)
    P.apply_bevel(obj, width=0.006, segments=1, angle_limit_deg=24.0)
    return obj


def build_diamante_t1(trims: dict, do_qa: bool = True):
    gid = "gem_diamante_t1"
    P.reset_scene()
    bl_mat, unity_spec, _ = _create_diamond_materials(
        gid,
        pbr_cfg=dict(
            size=512,
            emissive_thresh=0.82,
            emissive_boost=0.55,
            smooth_base=224,
            smooth_rough=114,
            is_rough_raw=True,
            normal_strength=4.0,
            saturation=1.05,
            contrast=1.10,
            border_pad=0.03,
        ),
        unity_emission_color=(0.45, 0.50, 0.58),
        blender_emission_strength=0.22,
        blender_roughness=0.14,
        blender_transmission=0.22,
        bump_strength=0.85,
        unity_bump_scale=1.1,
        unity_smoothness=0.82,
    )

    core = _make_rough_cubocta_diamond(f"{gid}_core", mat=bl_mat, seed=101)

    # Low-amplitude crystalline rock-matrix growth chips embedded along side/shoulder edges (pure icy diamond mat)
    chips = [
        P.make_rock_matrix(f"{gid}_chip_ul", scale_xyz=(0.14, 0.12, 0.11), seed=211, subdivisions=2, mat=bl_mat, loc=(-0.31, 0.04, 0.27), rot_deg=(18, 22, -14)),
        P.make_rock_matrix(f"{gid}_chip_ur", scale_xyz=(0.13, 0.11, 0.10), seed=223, subdivisions=2, mat=bl_mat, loc=(0.30, 0.05, 0.26), rot_deg=(-12, -19, 16)),
        P.make_rock_matrix(f"{gid}_chip_lr", scale_xyz=(0.12, 0.11, 0.11), seed=237, subdivisions=2, mat=bl_mat, loc=(0.31, 0.04, -0.22), rot_deg=(24, 15, -20)),
        P.make_rock_matrix(f"{gid}_chip_ll", scale_xyz=(0.12, 0.10, 0.10), seed=249, subdivisions=2, mat=bl_mat, loc=(-0.30, 0.05, -0.21), rot_deg=(-16, -24, 11)),
    ]
    # Soften rock-matrix displacement slightly to read like natural frosted crystal ledges
    for ch in chips:
        center = Vector((sum(v.co.x for v in ch.data.vertices), sum(v.co.y for v in ch.data.vertices), sum(v.co.z for v in ch.data.vertices))) / max(1, len(ch.data.vertices))
        for v in ch.data.vertices:
            v.co = center + (v.co - center) * 0.90
        ch.data.update()

    # Keep crystal growth chips neatly recessed inside outer octahedral envelope
    full_bbox = _bounds_xz([core])
    for o in [core] + chips:
        P.assign_front_planar_uv(o, pad=0.03, fit_square=True, bbox_override=full_bbox)

    return P.export_asset_bundle(
        asset_id=gid,
        kind="Gems",
        mesh_objs=[core] + chips,
        mat_specs=[unity_spec],
        target_extent=1.0,
        ref_2d_path=P.UI_GEMS_DIR / f"{gid}.png",
        qa_out_row=QA_DIR / f"row_{gid}.png",
        qa_tile=260,
        qa_samples=10,
        do_qa=do_qa,
    )


# =============================================================================
# T2: CUSHION BRILLIANT-CUT ICY DIAMOND
# =============================================================================

def build_diamante_t2(trims: dict, do_qa: bool = True):
    gid = "gem_diamante_t2"
    P.reset_scene()
    bl_mat, unity_spec, _ = _create_diamond_materials(
        gid,
        pbr_cfg=dict(
            size=512,
            emissive_thresh=0.80,
            emissive_boost=0.85,
            smooth_base=248,
            smooth_rough=196,
            is_rough_raw=False,
            normal_strength=3.6,
            saturation=1.10,
            contrast=1.12,
            border_pad=0.03,
        ),
        unity_emission_color=(0.75, 0.86, 1.0),
        blender_emission_strength=0.45,
        blender_roughness=0.06,
        blender_transmission=0.12,
        bump_strength=0.65,
        unity_bump_scale=0.85,
        unity_smoothness=0.96,
    )

    # Rounded square cushion matching gem_diamante_t2.png (w/h = 1.000)
    poly = P.poly_cushion(n=40, rx=0.45, rz=0.45, corner_pow=0.44)
    gem = _make_brilliant_cut_gem(
        f"{gid}_body",
        poly,
        depth_front=0.155,
        depth_back=0.315,
        table_scale=0.58,
        crown_star_scale=0.76,
        crown_star_y=0.68,
        crown_mid_scale=0.90,
        crown_mid_y=0.34,
        girdle_thick=0.044,
        pav_upper_scale=0.82,
        pav_upper_y=0.32,
        pav_mid_scale=0.48,
        pav_mid_y=0.69,
        culet_scale=0.040,
        mat=bl_mat,
        bevel_w=0.0028,
        star_relief_y=0.003,
    )

    return P.export_asset_bundle(
        asset_id=gid,
        kind="Gems",
        mesh_objs=[gem],
        mat_specs=[unity_spec],
        target_extent=1.0,
        ref_2d_path=P.UI_GEMS_DIR / f"{gid}.png",
        qa_out_row=QA_DIR / f"row_{gid}.png",
        qa_tile=260,
        qa_samples=10,
        do_qa=do_qa,
    )


# =============================================================================
# T3: CLASSIC ROUND BRILLIANT-CUT DIAMOND
# =============================================================================

def build_diamante_t3(trims: dict, do_qa: bool = True):
    gid = "gem_diamante_t3"
    P.reset_scene()
    bl_mat, unity_spec, _ = _create_diamond_materials(
        gid,
        pbr_cfg=dict(
            size=512,
            emissive_thresh=0.68,
            emissive_boost=1.40,
            smooth_base=250,
            smooth_rough=204,
            is_rough_raw=False,
            normal_strength=3.8,
            saturation=1.18,
            contrast=1.14,
            border_pad=0.03,
        ),
        unity_emission_color=(0.88, 0.98, 1.10),
        blender_emission_strength=1.15,
        blender_roughness=0.05,
        blender_transmission=0.08,
        bump_strength=0.68,
        unity_bump_scale=0.90,
        unity_smoothness=0.98,
    )

    # Classic 32-segment Tolkowsky round brilliant cut
    poly = P.poly_ngon(n=32, rx=0.48, rz=0.48, rot_deg=0.0)
    gem = _make_brilliant_cut_gem(
        f"{gid}_body",
        poly,
        depth_front=0.165,
        depth_back=0.405,
        table_scale=0.56,
        crown_star_scale=0.75,
        crown_star_y=0.69,
        crown_mid_scale=0.91,
        crown_mid_y=0.33,
        girdle_thick=0.038,
        pav_upper_scale=0.83,
        pav_upper_y=0.30,
        pav_mid_scale=0.46,
        pav_mid_y=0.68,
        culet_scale=0.030,
        mat=bl_mat,
        bevel_w=0.0026,
        star_relief_y=0.0035,
    )

    return P.export_asset_bundle(
        asset_id=gid,
        kind="Gems",
        mesh_objs=[gem],
        mat_specs=[unity_spec],
        target_extent=1.0,
        ref_2d_path=P.UI_GEMS_DIR / f"{gid}.png",
        qa_out_row=QA_DIR / f"row_{gid}.png",
        qa_tile=260,
        qa_samples=10,
        do_qa=do_qa,
    )


# =============================================================================
# T4: INVERTED SHIELD / TRILLION-SHIELD DIAMOND IN ARMORED GOLD & SILVER BEZEL
# =============================================================================

def _poly_inverted_shield():
    """
    Heraldic inverted shield contour matched pixel-for-pixel to gem_diamante_t4.png
    (w/h = 0.951; broad flat beveled top edge, wide upper cheeks, sharp bottom apex).
    Ordered CCW in X-Z plane with no duplicate endpoints.
    """
    right = [
        (0.000, 0.492),
        (0.344, 0.492),
        (0.436, 0.392),
        (0.471, 0.308),
        (0.456, 0.200),
        (0.430, 0.092),
        (0.376, -0.028),
        (0.298, -0.175),
        (0.214, -0.308),
        (0.118, -0.415),
        (0.000, -0.495),
    ]
    left = [(-x, z) for (x, z) in reversed(right[1:-1])]
    # Reverse so whole loop runs CCW around centroid
    return list(reversed(right + left))


def build_diamante_t4(trims: dict, do_qa: bool = True):
    gid = "gem_diamante_t4"
    P.reset_scene()
    bl_mat, unity_spec, _ = _create_diamond_materials(
        gid,
        pbr_cfg=dict(
            size=512,
            emissive_thresh=0.58,
            emissive_boost=1.90,
            smooth_base=248,
            smooth_rough=194,
            is_rough_raw=False,
            normal_strength=3.6,
            saturation=1.18,
            contrast=1.12,
            border_pad=0.03,
        ),
        unity_emission_color=(1.15, 1.02, 0.78),
        blender_emission_strength=1.55,
        blender_roughness=0.06,
        blender_transmission=0.05,
        bump_strength=0.62,
        unity_bump_scale=0.88,
        unity_smoothness=0.96,
    )
    silver_mat = P.make_mat_from_trim(trims["silver"])
    gold_mat = P.make_mat_from_trim(trims["gold"])

    outer_shield = _poly_inverted_shield()
    mid_gold_ring = _inset_polygon_2d(outer_shield, dist=0.048, miter_cap=1.65)
    inner_stone_poly = _inset_polygon_2d(outer_shield, dist=0.066, miter_cap=1.65)
    full_bbox = _poly_bbox_xz(outer_shield)

    # Compute center of inner diamond so table fan centers cleanly on the golden heart core
    icx = sum(p[0] for p in inner_stone_poly) / len(inner_stone_poly)
    icz = 0.045  # Visually centered on the golden radiant starburst inside gem_diamante_t4.png

    # 1. Inner faceted shield-trillion diamond stone (UV mapped against full outer frame bbox so gold rim isn't painted on crystal!)
    gem = P.make_cut_gem(
        f"{gid}_stone",
        inner_stone_poly,
        depth_front=0.145,
        depth_back=0.310,
        table_scale=0.58,
        crown_mid_scale=0.82,
        crown_mid_y=0.52,
        pav_mid_scale=0.60,
        pav_mid_y=0.55,
        girdle_thick=0.048,
        culet_scale=0.045,
        mat=bl_mat,
        flat_shade=True,
        bevel_w=0.0028,
        center_offset=(icx, icz),
    )
    P.assign_front_planar_uv(gem, pad=0.03, fit_square=True, bbox_override=full_bbox)

    parts = [gem]

    # 2. Heavy chamfered silver outer armored bezel collar
    silver_profile = [
        (0.96, -0.095),  # Front inner lip touching gold trim
        (0.70, -0.118),  # Raised front armor bevel ridge
        (0.24, -0.096),  # Outer front chamfer slope
        (0.00, -0.030),  # Wide armored girdle outer front edge
        (0.00, 0.072),   # Wide armored girdle outer back edge
        (0.26, 0.142),   # Back armor bevel slope
        (0.96, 0.115),   # Back inner cradle seat
    ]
    parts.append(_make_chamfered_bezel_collar(f"{gid}_silver_collar", outer_shield, mid_gold_ring, silver_profile, mat=silver_mat, flat_shade=True, uv_scale=2.2))

    # 3. Continuous stepped gold inner bezel trim lip (front & back framing the diamond cleanly)
    gold_lip_profile = [
        (0.96, -0.122),
        (0.55, -0.136),
        (0.00, -0.106),
        (0.00, 0.124),
        (0.55, 0.138),
        (0.96, 0.118),
    ]
    parts.append(_make_chamfered_bezel_collar(f"{gid}_gold_inner_lip", mid_gold_ring, inner_stone_poly, gold_lip_profile, mat=gold_mat, flat_shade=True, uv_scale=2.8))

    # 4. Sculpted gold top crown bridge clasp plate along the broad flat top edge
    parts.append(P.make_beveled_box(
        f"{gid}_gold_top_plate",
        size=(0.30, 0.268, 0.044),
        bevel=0.008,
        segs=2,
        mat=gold_mat,
        loc=(0.0, 0.012, 0.476),
    ))

    # 5. Flanking armored gold lower-cheek fin plates hugging both diagonal sides
    for side_idx, sx in enumerate((-1.0, 1.0)):
        wing_pts = [
            Vector((sx * 0.452, -0.008, 0.185)),
            Vector((sx * 0.415, -0.010, 0.055)),
            Vector((sx * 0.340, -0.010, -0.105)),
            Vector((sx * 0.245, -0.008, -0.265)),
        ]
        parts.append(P.make_curve_tube(
            f"{gid}_gold_cheek_{side_idx}",
            wing_pts,
            radii=[0.020, 0.032, 0.034, 0.020],
            segs=8,
            mat=gold_mat,
            closed=False,
            depth_scale=2.8,  # Thick front-to-back armored flange plate
        ))

    # 6. Corner armor rivet tabs (4 upper chamfer bosses + 2 mid-flank locks + bottom tip chevron)
    rivet_locs = [
        (-0.342, -0.102, 0.456, 22),
        (0.342, -0.102, 0.456, -22),
        (-0.440, -0.095, 0.312, 72),
        (0.440, -0.095, 0.312, -72),
        (-0.398, -0.092, 0.030, 62),
        (0.398, -0.092, 0.030, -62),
    ]
    for r_i, (rx, ry, rz, roll) in enumerate(rivet_locs):
        parts.append(P.make_beveled_box(
            f"{gid}_rivet_{r_i}",
            size=(0.044, 0.046, 0.028),
            bevel=0.006,
            segs=1,
            mat=gold_mat,
            loc=(rx, ry, rz),
            rot_deg=(0, roll, 0),
        ))
        # Mirror subtle rivet boss proud of the back armor bevel too
        parts.append(P.make_beveled_box(
            f"{gid}_rivet_back_{r_i}",
            size=(0.042, 0.040, 0.026),
            bevel=0.005,
            segs=1,
            mat=gold_mat,
            loc=(rx, 0.138, rz),
            rot_deg=(0, roll, 0),
        ))

    # Bottom tip armored gold chevron cap
    parts.append(P.make_beveled_box(
        f"{gid}_bottom_tip_gold",
        size=(0.068, 0.185, 0.056),
        bevel=0.008,
        segs=1,
        mat=gold_mat,
        loc=(0.0, 0.012, -0.474),
        rot_deg=(0, 45, 0),
    ))

    # 7. Structural rear silver gallery basket ribs (so BACK & 3/4 views look museum-grade)
    culet_ring_loc = (icx, 0.265, icz)
    parts.append(P.make_torus_ring(
        f"{gid}_back_culet_ring",
        major_r=0.105,
        minor_r=0.016,
        major_seg=24,
        minor_seg=10,
        mat=silver_mat,
        loc=culet_ring_loc,
    ))
    back_anchors = [
        (-0.31, 0.12, 0.44),
        (0.31, 0.12, 0.44),
        (-0.39, 0.12, 0.06),
        (0.39, 0.12, 0.06),
        (0.00, 0.12, -0.42),
    ]
    for bi, anc in enumerate(back_anchors):
        ang = math.atan2(anc[2] - icz, anc[0] - icx)
        tgt = (icx + math.cos(ang) * 0.105, 0.265, icz + math.sin(ang) * 0.105)
        mid = ((anc[0] + tgt[0]) * 0.5, 0.232, (anc[2] + tgt[2]) * 0.5)
        pts = _sample_polyline_catmull([anc, mid, tgt], samples_per_seg=6)
        parts.append(P.make_curve_tube(f"{gid}_back_strut_{bi}", pts, radius=0.015, segs=8, mat=silver_mat, depth_scale=0.85))

    return P.export_asset_bundle(
        asset_id=gid,
        kind="Gems",
        mesh_objs=parts,
        mat_specs=[unity_spec, _trim_spec(trims, "silver"), _trim_spec(trims, "gold")],
        target_extent=1.0,
        ref_2d_path=P.UI_GEMS_DIR / f"{gid}.png",
        qa_out_row=QA_DIR / f"row_{gid}.png",
        qa_tile=260,
        qa_samples=10,
        do_qa=do_qa,
    )


# =============================================================================
# T5: 8-POINTED CELESTIAL STARBURST DIAMOND WITH INTERWOVEN GOLD & SILVER ARCS
# =============================================================================

def build_diamante_t5(trims: dict, do_qa: bool = True):
    gid = "gem_diamante_t5"
    P.reset_scene()
    bl_mat, unity_spec, _ = _create_diamond_materials(
        gid,
        pbr_cfg=dict(
            size=512,
            emissive_thresh=0.62,
            emissive_boost=1.65,
            smooth_base=250,
            smooth_rough=196,
            is_rough_raw=False,
            normal_strength=3.6,
            saturation=1.18,
            contrast=1.12,
            border_pad=0.03,
        ),
        unity_emission_color=(0.95, 1.06, 1.20),
        blender_emission_strength=1.40,
        blender_roughness=0.05,
        blender_transmission=0.06,
        bump_strength=0.62,
        unity_bump_scale=0.86,
        unity_smoothness=0.98,
    )
    gold_mat = P.make_mat_from_trim(trims["gold"])
    silver_mat = P.make_mat_from_trim(trims["silver"])

    full_bbox = (-0.50, 0.50, -0.50, 0.50)

    # 1. Outer icy crystal bed matching the subtle notched 8-point silhouette corners (valley r~0.395)
    bed_poly = P.poly_star(points=8, outer_r=0.498, inner_r=0.394, rot_deg=90.0)
    bed = P.make_cut_gem(
        f"{gid}_bed",
        bed_poly,
        depth_front=0.102,
        depth_back=0.140,
        table_scale=0.58,
        crown_mid_scale=0.82,
        crown_mid_y=0.52,
        pav_mid_scale=0.66,
        pav_mid_y=0.58,
        girdle_thick=0.036,
        culet_scale=0.05,
        mat=bl_mat,
        flat_shade=True,
        bevel_w=0.0024,
    )
    P.assign_front_planar_uv(bed, pad=0.03, fit_square=True, bbox_override=full_bbox)

    # 2. Proud sculpted inner 8-pointed celestial starburst crown (poly_star points=8, outer_r=0.50, inner_r=0.31)
    star_poly = P.poly_star(points=8, outer_r=0.500, inner_r=0.310, rot_deg=90.0)
    star = P.make_cut_gem(
        f"{gid}_star",
        star_poly,
        depth_front=0.152,
        depth_back=0.188,
        table_scale=0.46,
        crown_mid_scale=0.74,
        crown_mid_y=0.54,
        pav_mid_scale=0.62,
        pav_mid_y=0.56,
        girdle_thick=0.040,
        culet_scale=0.035,
        mat=bl_mat,
        flat_shade=True,
        bevel_w=0.0022,
    )
    P.assign_front_planar_uv(star, pad=0.03, fit_square=True, bbox_override=full_bbox)

    parts = [bed, star]

    def surf_y(r_val: float, ang_rad: float, is_front: bool) -> float:
        """Exact outermost surface Y across both the outer bed and proud 8-pointed star at polar (r_val, ang_rad)."""
        r_bed = max(1e-4, _poly_radius_at_angle(bed_poly, ang_rad))
        r_star = max(1e-4, _poly_radius_at_angle(star_poly, ang_rad))
        s_bed = min(1.02, max(0.0, r_val / r_bed))
        s_star = min(1.02, max(0.0, r_val / r_star))
        if is_front:
            yb = _surface_y_front(s_bed, 0.102, 0.58, 0.82, 0.52, 0.036)
            ys = _surface_y_front(s_star, 0.152, 0.46, 0.74, 0.54, 0.040)
            return min(yb, ys) if r_val <= r_star + 0.008 else yb
        yb = _surface_y_back(s_bed, 0.140, 0.66, 0.58, 0.036, 0.05)
        ys = _surface_y_back(s_star, 0.188, 0.62, 0.56, 0.040, 0.035)
        return max(yb, ys) if r_val <= r_star + 0.008 else yb

    # 3. Interwoven gold star-valley wireframe loops hugging all 8 star points & dipping into valleys (front & back)
    for side_tag, is_front, y_sign in (("f", True, -1.0), ("b", False, 1.0)):
        n_loop = 160
        gold_star_pts = []
        gold_star_radii = []
        for i in range(n_loop):
            t = 2.0 * math.pi * i / n_loop
            ang = t + math.pi * 0.5  # Peak at 90 deg matching rot_deg=90
            # Sharp star-valley curve oscillating between r=0.272 (valley) and r=0.494 (tip)
            c8 = math.cos(8.0 * t)
            wave = (0.5 + 0.5 * c8) ** 0.72
            r = 0.272 + (0.494 - 0.272) * wave
            # Gentle sinusoidal weave in depth Y hugging the exact faceted crystal slope
            y_weave = surf_y(r, ang, is_front) + y_sign * (0.011 + 0.009 * (0.5 - 0.5 * c8))
            gold_star_pts.append((math.cos(ang) * r, y_weave, math.sin(ang) * r))
            gold_star_radii.append(0.0082 + 0.0038 * (1.0 - wave))
        parts.append(P.make_curve_tube(
            f"{gid}_gold_star_wire_{side_tag}",
            gold_star_pts,
            radii=gold_star_radii,
            segs=10,
            mat=gold_mat,
            closed=True,
            depth_scale=0.82,
        ))

        # Secondary delicate interwoven gold & silver sinusoidal halo loops threading cleanly over/under each other
        gold_halo_pts = []
        silver_halo_pts = []
        n_halo = 128
        for i in range(n_halo):
            t = 2.0 * math.pi * i / n_halo
            ang = t + math.pi * 0.5
            r_g = 0.352 + 0.044 * math.cos(8.0 * t)
            y_g = surf_y(r_g, ang, is_front) + y_sign * (0.015 + 0.009 * math.sin(8.0 * t))
            gold_halo_pts.append((math.cos(ang) * r_g, y_g, math.sin(ang) * r_g))

            # Opposite-phase silver woven halo loop threading under/over the gold wire
            r_s = 0.352 - 0.044 * math.cos(8.0 * t)
            y_s = surf_y(r_s, ang, is_front) + y_sign * (0.015 - 0.009 * math.sin(8.0 * t))
            silver_halo_pts.append((math.cos(ang) * r_s, y_s, math.sin(ang) * r_s))

        parts.append(P.make_curve_tube(
            f"{gid}_gold_woven_halo_{side_tag}",
            gold_halo_pts,
            radius=0.0070,
            segs=8,
            mat=gold_mat,
            closed=True,
            depth_scale=0.80,
        ))
        parts.append(P.make_curve_tube(
            f"{gid}_silver_woven_halo_{side_tag}",
            silver_halo_pts,
            radius=0.0066,
            segs=8,
            mat=silver_mat,
            closed=True,
            depth_scale=0.80,
        ))

        # 8 sculpted brushed silver ray-spine blade ribs radiating toward each tip (keep center r < 0.21 open!)
        for k in range(8):
            ang = math.radians(90.0 + k * 45.0)
            ca, sa = math.cos(ang), math.sin(ang)
            r_samples = [0.225, 0.295, 0.375, 0.448, 0.498]
            rib_pts = [(ca * rr, surf_y(rr, ang, is_front) + y_sign * 0.009, sa * rr) for rr in r_samples]
            rib_radii = [0.006, 0.013, 0.012, 0.0085, 0.0038]
            parts.append(P.make_curve_tube(
                f"{gid}_silver_ray_{side_tag}_{k}",
                rib_pts,
                radii=rib_radii,
                segs=8,
                mat=silver_mat,
                closed=False,
                depth_scale=0.68,
            ))

        # 8 tiny gold valley clasp beads anchoring the woven arcs
        for k in range(8):
            vang = math.radians(90.0 + 22.5 + k * 45.0)
            rv = 0.272
            yv = surf_y(rv, vang, is_front) + y_sign * 0.017
            parts.append(_make_metal_bead(
                f"{gid}_valley_bead_{side_tag}_{k}",
                loc=(math.cos(vang) * rv, yv, math.sin(vang) * rv),
                radius=0.0125,
                mat=gold_mat,
                scale=(1.0, 0.78, 1.0),
            ))

    return P.export_asset_bundle(
        asset_id=gid,
        kind="Gems",
        mesh_objs=parts,
        mat_specs=[unity_spec, _trim_spec(trims, "gold"), _trim_spec(trims, "silver")],
        target_extent=1.0,
        ref_2d_path=P.UI_GEMS_DIR / f"{gid}.png",
        qa_out_row=QA_DIR / f"row_{gid}.png",
        qa_tile=260,
        qa_samples=10,
        do_qa=do_qa,
    )


# =============================================================================
# T6: SOVEREIGN MEDALLION DIAMOND WITH FLORAL FILIGREE COLLAR & PLASMA VORTEX
# =============================================================================

def _poly_t6_medallion():
    """
    16-vertex pillowed octagonal medallion matched pixel-for-pixel to gem_diamante_t6.png
    (8 crisp corner points at k*45 deg with r=0.498, 8 softly proud mid-chords at k*45+22.5 deg with r=0.470).
    Aligns all 8 sculpted gold & silver floral/scroll arches cleanly over the 2D art.
    """
    pts = []
    for i in range(16):
        ang = math.radians(i * 22.5)
        r = 0.498 if (i % 2 == 0) else 0.470
        pts.append((math.cos(ang) * r, math.sin(ang) * r))
    return pts


def _polar_on_crown(angle_rad: float, r_val: float, y_base_fn, y_offset: float):
    return (math.cos(angle_rad) * r_val, y_base_fn(r_val, angle_rad) + y_offset, math.sin(angle_rad) * r_val)


def build_diamante_t6(trims: dict, do_qa: bool = True):
    gid = "gem_diamante_t6"
    P.reset_scene()
    bl_mat, unity_spec, _ = _create_diamond_materials(
        gid,
        pbr_cfg=dict(
            size=512,
            emissive_thresh=0.56,
            emissive_boost=1.60,
            smooth_base=250,
            smooth_rough=196,
            is_rough_raw=False,
            normal_strength=3.4,
            saturation=1.22,
            contrast=1.14,
            border_pad=0.03,
        ),
        unity_emission_color=(0.95, 1.08, 1.08),
        blender_emission_strength=1.35,
        blender_roughness=0.05,
        blender_transmission=0.05,
        bump_strength=0.60,
        unity_bump_scale=0.84,
        unity_smoothness=0.98,
    )
    gold_mat = P.make_mat_from_trim(trims["gold"])
    silver_mat = P.make_mat_from_trim(trims["silver"])

    med_poly = _poly_t6_medallion()
    full_bbox = (-0.50, 0.50, -0.50, 0.50)

    depth_front = 0.125
    depth_back = 0.235
    table_scale = 0.61
    crown_mid_scale = 0.83
    crown_mid_y = 0.54
    pav_mid_scale = 0.68
    pav_mid_y = 0.56
    girdle_thick = 0.044
    culet_scale = 0.055

    # 1. Sovereign medallion diamond body (central teal-gold plasma vortex table kept completely clean & flat!)
    gem = P.make_cut_gem(
        f"{gid}_body",
        med_poly,
        depth_front=depth_front,
        depth_back=depth_back,
        table_scale=table_scale,
        crown_mid_scale=crown_mid_scale,
        crown_mid_y=crown_mid_y,
        pav_mid_scale=pav_mid_scale,
        pav_mid_y=pav_mid_y,
        girdle_thick=girdle_thick,
        culet_scale=culet_scale,
        mat=bl_mat,
        flat_shade=True,
        bevel_w=0.0024,
    )
    P.assign_front_planar_uv(gem, pad=0.03, fit_square=True, bbox_override=full_bbox)
    parts = [gem]

    def y_front(r_val: float, ang_rad: float) -> float:
        r_edge = max(1e-4, _poly_radius_at_angle(med_poly, ang_rad))
        return _surface_y_front(r_val / r_edge, depth_front, table_scale, crown_mid_scale, crown_mid_y, girdle_thick)

    def y_back(r_val: float, ang_rad: float) -> float:
        r_edge = max(1e-4, _poly_radius_at_angle(med_poly, ang_rad))
        return _surface_y_back(r_val / r_edge, depth_back, pav_mid_scale, pav_mid_y, girdle_thick, culet_scale)

    # 2. Outer sculpted gold girdle bezel frame (front rim + back cradle)
    parts.append(P.make_bezel_frame(
        f"{gid}_gold_outer_f",
        med_poly,
        radius=0.0115,
        y_pos=-0.022,
        scale_xz=1.006,
        minor_seg=10,
        mat=gold_mat,
        closed=True,
        depth_scale=0.88,
    ))
    parts.append(P.make_bezel_frame(
        f"{gid}_gold_outer_b",
        med_poly,
        radius=0.0125,
        y_pos=0.038,
        scale_xz=1.008,
        minor_seg=10,
        mat=gold_mat,
        closed=True,
        depth_scale=0.92,
    ))

    # 3. Raised subtle inner bezel collar ring framing the swirling plasma vortex WITHOUT crossing over it (r=0.330)
    inner_bezel_pts = []
    for i in range(64):
        a = 2.0 * math.pi * i / 64
        r = 0.328 + 0.008 * math.cos(8.0 * a)
        inner_bezel_pts.append((math.cos(a) * r, y_front(r, a) - 0.008, math.sin(a) * r))
    parts.append(P.make_curve_tube(
        f"{gid}_inner_vortex_ring_f",
        inner_bezel_pts,
        radius=0.0068,
        segs=8,
        mat=gold_mat,
        closed=True,
        depth_scale=0.72,
    ))

    # Subtle matching silver inner accent halo tightly outside the gold inner bezel (r=0.340)
    inner_silver_pts = []
    for i in range(64):
        a = 2.0 * math.pi * i / 64
        r = 0.342 + 0.008 * math.cos(8.0 * a)
        inner_silver_pts.append((math.cos(a) * r, y_front(r, a) - 0.006, math.sin(a) * r))
    parts.append(P.make_curve_tube(
        f"{gid}_inner_silver_ring_f",
        inner_silver_pts,
        radius=0.0046,
        segs=8,
        mat=silver_mat,
        closed=True,
        depth_scale=0.65,
    ))

    # 4. Elaborate sculpted gold & silver floral/filigree outer collar arches (strictly inside annulus r=[0.335..0.494])
    for side_tag, y_fn, y_sign in (("f", y_front, -1.0), ("b", y_back, 1.0)):
        # 4 Cardinal Lotus-Crown Arches (0, 90, 180, 270 deg)
        for k in range(4):
            base_deg = k * 90.0
            base_a = math.radians(base_deg)

            # Outer pointed gold lotus ogive arch
            arch_ctrl = [
                (base_a - math.radians(17.5), 0.342),
                (base_a - math.radians(16.0), 0.415),
                (base_a - math.radians(8.5), 0.464),
                (base_a, 0.492),
                (base_a + math.radians(8.5), 0.464),
                (base_a + math.radians(16.0), 0.415),
                (base_a + math.radians(17.5), 0.342),
            ]
            arch_pts = _sample_polyline_catmull(
                [_polar_on_crown(a, r, y_fn, y_sign * 0.011) for (a, r) in arch_ctrl],
                samples_per_seg=5,
            )
            parts.append(P.make_curve_tube(
                f"{gid}_lotus_gold_{side_tag}_{k}",
                arch_pts,
                radius=0.0076 if side_tag == "f" else 0.0085,
                segs=8,
                mat=gold_mat,
                closed=False,
                depth_scale=0.72,
            ))

            # Twin mirrored inner gold petal loops + silver counter-scroll leaf ribs
            for sgn in (-1.0, 1.0):
                petal_ctrl = [
                    (base_a, 0.346),
                    (base_a + sgn * math.radians(6.5), 0.382),
                    (base_a + sgn * math.radians(9.0), 0.422),
                    (base_a + sgn * math.radians(4.5), 0.448),
                    (base_a, 0.462),
                ]
                petal_pts = _sample_polyline_catmull(
                    [_polar_on_crown(a, r, y_fn, y_sign * 0.009) for (a, r) in petal_ctrl],
                    samples_per_seg=4,
                )
                parts.append(P.make_curve_tube(
                    f"{gid}_lotus_petal_{side_tag}_{k}_{int(sgn+1)}",
                    petal_pts,
                    radius=0.0056,
                    segs=7,
                    mat=gold_mat,
                    closed=False,
                    depth_scale=0.68,
                ))

                leaf_ctrl = [
                    (base_a + sgn * math.radians(13.5), 0.352),
                    (base_a + sgn * math.radians(12.0), 0.398),
                    (base_a + sgn * math.radians(6.2), 0.428),
                ]
                leaf_pts = _sample_polyline_catmull(
                    [_polar_on_crown(a, r, y_fn, y_sign * 0.0075) for (a, r) in leaf_ctrl],
                    samples_per_seg=4,
                )
                parts.append(P.make_curve_tube(
                    f"{gid}_lotus_silver_{side_tag}_{k}_{int(sgn+1)}",
                    leaf_pts,
                    radius=0.0048,
                    segs=6,
                    mat=silver_mat,
                    closed=False,
                    depth_scale=0.65,
                ))

            # Peak & base lotus bud beads
            parts.append(_make_metal_bead(
                f"{gid}_lotus_tip_{side_tag}_{k}",
                loc=_polar_on_crown(base_a, 0.484, y_fn, y_sign * 0.013),
                radius=0.011,
                mat=gold_mat,
                scale=(1.0, 0.72, 1.0),
            ))
            if side_tag == "f":
                parts.append(_make_metal_bead(
                    f"{gid}_lotus_base_{side_tag}_{k}",
                    loc=_polar_on_crown(base_a, 0.336, y_fn, y_sign * 0.012),
                    radius=0.0095,
                    mat=gold_mat,
                    scale=(1.0, 0.72, 1.0),
                ))

        # 4 Diagonal Scrollwork Filigree Arches (45, 135, 225, 315 deg)
        for k in range(4):
            base_a = math.radians(45.0 + k * 90.0)
            for sgn in (-1.0, 1.0):
                # Gold S-scroll tendril curving from outer corner inward
                scroll_ctrl = [
                    (base_a, 0.482),
                    (base_a + sgn * math.radians(10.5), 0.456),
                    (base_a + sgn * math.radians(16.5), 0.405),
                    (base_a + sgn * math.radians(11.0), 0.362),
                    (base_a + sgn * math.radians(4.8), 0.354),
                ]
                scroll_pts = _sample_polyline_catmull(
                    [_polar_on_crown(a, r, y_fn, y_sign * 0.0105) for (a, r) in scroll_ctrl],
                    samples_per_seg=4,
                )
                parts.append(P.make_curve_tube(
                    f"{gid}_scroll_gold_{side_tag}_{k}_{int(sgn+1)}",
                    scroll_pts,
                    radius=0.0068,
                    segs=7,
                    mat=gold_mat,
                    closed=False,
                    depth_scale=0.70,
                ))

                # Silver counter-vine scroll hugging inside the gold arch
                vine_ctrl = [
                    (base_a + sgn * math.radians(3.5), 0.464),
                    (base_a + sgn * math.radians(11.5), 0.422),
                    (base_a + sgn * math.radians(8.2), 0.378),
                    (base_a + sgn * math.radians(2.8), 0.398),
                ]
                vine_pts = _sample_polyline_catmull(
                    [_polar_on_crown(a, r, y_fn, y_sign * 0.008) for (a, r) in vine_ctrl],
                    samples_per_seg=4,
                )
                parts.append(P.make_curve_tube(
                    f"{gid}_scroll_silver_{side_tag}_{k}_{int(sgn+1)}",
                    vine_pts,
                    radius=0.0050,
                    segs=6,
                    mat=silver_mat,
                    closed=False,
                    depth_scale=0.65,
                ))

            # Central diamond-bud finial nestled in diagonal filigree bay
            parts.append(_make_metal_bead(
                f"{gid}_scroll_finial_{side_tag}_{k}",
                loc=_polar_on_crown(base_a, 0.396, y_fn, y_sign * 0.012),
                radius=0.012,
                mat=gold_mat,
                scale=(1.0, 0.72, 1.0),
            ))

    # 5. Subtle structural back gallery culet ring + 8 silver struts for finished 360-degree jewelry rear view
    parts.append(P.make_torus_ring(
        f"{gid}_back_culet_ring",
        major_r=0.145,
        minor_r=0.013,
        major_seg=32,
        minor_seg=10,
        mat=gold_mat,
        loc=(0.0, 0.215, 0.0),
    ))
    for k in range(8):
        a = math.radians(k * 45.0)
        p0 = (math.cos(a) * 0.482, 0.040, math.sin(a) * 0.482)
        p1 = (math.cos(a) * 0.320, 0.145, math.sin(a) * 0.320)
        p2 = (math.cos(a) * 0.145, 0.215, math.sin(a) * 0.145)
        pts = _sample_polyline_catmull([p0, p1, p2], samples_per_seg=5)
        parts.append(P.make_curve_tube(f"{gid}_back_strut_{k}", pts, radius=0.0082, segs=7, mat=silver_mat, depth_scale=0.80))

    return P.export_asset_bundle(
        asset_id=gid,
        kind="Gems",
        mesh_objs=parts,
        mat_specs=[unity_spec, _trim_spec(trims, "gold"), _trim_spec(trims, "silver")],
        target_extent=1.0,
        ref_2d_path=P.UI_GEMS_DIR / f"{gid}.png",
        qa_out_row=QA_DIR / f"row_{gid}.png",
        qa_tile=260,
        qa_samples=10,
        do_qa=do_qa,
    )


# =============================================================================
# ENTRYPOINT
# =============================================================================

BUILDERS = [
    ("gem_diamante_t1", build_diamante_t1),
    ("gem_diamante_t2", build_diamante_t2),
    ("gem_diamante_t3", build_diamante_t3),
    ("gem_diamante_t4", build_diamante_t4),
    ("gem_diamante_t5", build_diamante_t5),
    ("gem_diamante_t6", build_diamante_t6),
]


def main():
    do_qa, only = _parse_cli_args()
    trims = P.ensure_shared_trim_pbr("Gems")
    QA_DIR.mkdir(parents=True, exist_ok=True)

    results = []
    for gid, fn in BUILDERS:
        if only is not None and gid not in only:
            continue
        res = fn(trims, do_qa=do_qa)
        results.append(res)

    if do_qa:
        existing_rows = [QA_DIR / f"row_{gid}.png" for gid in ALL_IDS if (QA_DIR / f"row_{gid}.png").exists()]
        if existing_rows:
            P.compose_vertical_sheet(existing_rows, SHEET_OUT)
            print(f"[AAA_QA] Composed contact sheet: {SHEET_OUT} ({len(existing_rows)} rows)")

    print(f"[AAA_DONE] build_gems_diamante built {len(results)} asset(s).")


if __name__ == "__main__":
    main()
