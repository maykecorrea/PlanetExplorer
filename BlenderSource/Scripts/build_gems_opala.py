"""
build_gems_opala.py
Blender 4.0.2 AAA gemstone generator for all 6 Opal socketable gems (T1-T6):
  - gem_opala_t1: Rough nodular precious opal mineral stone
  - gem_opala_t2: Smooth glossy oval cabochon opal
  - gem_opala_t3: Pear/teardrop faceted fire opal
  - gem_opala_t4: Diamond/square-rotated cushion iridescent opal + gold filigree rim & corner claws
  - gem_opala_t5: 5-pointed celestial star opal + chamfered silver & gold bezel, pastel nebula core
  - gem_opala_t6: Swirling 6-petal pinwheel/lotus cosmic opal + gold filigree edge vines & butterfly heart

Matches Game/Assets/Resources/Textures/UI/Items/gem_opala_t{1..6}.png.
Uses shared pipeline BlenderSource/Scripts/aaa_gem_bp_pipeline.py.

Usage:
  blender --background --python BlenderSource/Scripts/build_gems_opala.py -- [--no-qa] [--only id1,id2]
"""

import argparse
import math
import sys
from pathlib import Path

import bpy
import bmesh
from mathutils import Vector

SCRIPT_DIR = Path(__file__).resolve().parent
if str(SCRIPT_DIR) not in sys.path:
    sys.path.insert(0, str(SCRIPT_DIR))

import aaa_gem_bp_pipeline as P

QA_DIR = Path("/tmp/pe_jb_qa")
QA_SHEET_PATH = QA_DIR / "sheet_opala.png"
ALL_GEM_IDS = [f"gem_opala_t{i}" for i in range(1, 7)]


# =============================================================================
# PURE GEOMETRY & UV HELPERS (BLENDER 4.0.2 SAFE)
# =============================================================================

def _ang_diff_deg(a: float, b: float) -> float:
    return (a - b + 180.0) % 360.0 - 180.0


def _rotate_poly_2d(poly_2d, deg: float):
    rad = math.radians(deg)
    ca, sa = math.cos(rad), math.sin(rad)
    return [(x * ca - z * sa, x * sa + z * ca) for (x, z) in poly_2d]


def _scale_poly_2d(poly_2d, sx: float, sz: float):
    return [(x * sx, z * sz) for (x, z) in poly_2d]


def _poly_bbox(poly_2d):
    xs = [p[0] for p in poly_2d]
    zs = [p[1] for p in poly_2d]
    return (min(xs), max(xs), min(zs), max(zs))


def _ensure_ccw_2d(poly_2d):
    """Ensure 2D (x, z) polygon winds counter-clockwise so outward edge normals are (dz, -dx)."""
    area2 = 0.0
    n = len(poly_2d)
    for i in range(n):
        x0, z0 = poly_2d[i]
        x1, z1 = poly_2d[(i + 1) % n]
        area2 += x0 * z1 - x1 * z0
    return list(poly_2d) if area2 >= 0.0 else list(reversed(poly_2d))


def _offset_poly_miter(poly_2d, offset: float, min_denom: float = 0.40):
    """Offset a closed 2D (x, z) polygon outward (>0) or inward (<0) using clamped miter bisectors."""
    pts = _ensure_ccw_2d(poly_2d)
    n = len(pts)
    out = []
    for i in range(n):
        p0 = pts[(i - 1) % n]
        p1 = pts[i]
        p2 = pts[(i + 1) % n]

        e0x, e0z = p1[0] - p0[0], p1[1] - p0[1]
        l0 = math.hypot(e0x, e0z) or 1e-6
        n0x, n0z = e0z / l0, -e0x / l0

        e1x, e1z = p2[0] - p1[0], p2[1] - p1[1]
        l1 = math.hypot(e1x, e1z) or 1e-6
        n1x, n1z = e1z / l1, -e1x / l1

        mx, mz = n0x + n1x, n0z + n1z
        ml = math.hypot(mx, mz)
        if ml < 1e-6:
            mx, mz = n0x, n0z
        else:
            mx, mz = mx / ml, mz / ml

        denom = max(min_denom, mx * n0x + mz * n0z)
        dist = offset / denom
        out.append((p1[0] + mx * dist, p1[1] + mz * dist))
    return out


def _chamfer_polygon(poly_2d, ch_frac: float = 0.036):
    """Chamfer every sharp corner of a closed 2D polygon by a fraction of adjacent edge lengths."""
    n = len(poly_2d)
    out = []
    for i in range(n):
        p_prev = poly_2d[(i - 1) % n]
        p = poly_2d[i]
        p_next = poly_2d[(i + 1) % n]
        a = (p[0] + (p_prev[0] - p[0]) * ch_frac, p[1] + (p_prev[1] - p[1]) * ch_frac)
        b = (p[0] + (p_next[0] - p[0]) * ch_frac, p[1] + (p_next[1] - p[1]) * ch_frac)
        out.append(a)
        out.append(b)
    return out


def _make_chamfered_bezel_band(name: str, poly_2d, profile_off_y, mat=None, bevel_w: float = 0.0022, min_denom: float = 0.40):
    """
    Build a crisp architectural chamfered bezel collar sweeping a closed (miter_offset, y)
    cross-section around a 2D (x, z) contour with razor-clean mitered corners.
    """
    pts = _ensure_ccw_2d(poly_2d)
    n_p = len(pts)
    n_s = len(profile_off_y)

    # Precompute miter offset vectors per contour vertex
    miters = []
    for i in range(n_p):
        p0 = pts[(i - 1) % n_p]
        p1 = pts[i]
        p2 = pts[(i + 1) % n_p]
        e0x, e0z = p1[0] - p0[0], p1[1] - p0[1]
        l0 = math.hypot(e0x, e0z) or 1e-6
        n0x, n0z = e0z / l0, -e0x / l0
        e1x, e1z = p2[0] - p1[0], p2[1] - p1[1]
        l1 = math.hypot(e1x, e1z) or 1e-6
        n1x, n1z = e1z / l1, -e1x / l1
        mx, mz = n0x + n1x, n0z + n1z
        ml = math.hypot(mx, mz)
        if ml < 1e-6:
            mx, mz = n0x, n0z
        else:
            mx, mz = mx / ml, mz / ml
        denom = max(min_denom, mx * n0x + mz * n0z)
        miters.append((mx / denom, mz / denom))

    bm = bmesh.new()
    rings = []
    for i in range(n_p):
        px, pz = pts[i]
        mx, mz = miters[i]
        ring = [bm.verts.new((px + mx * off, yy, pz + mz * off)) for (off, yy) in profile_off_y]
        rings.append(ring)

    for i in range(n_p):
        r0 = rings[i]
        r1 = rings[(i + 1) % n_p]
        for s in range(n_s):
            t = (s + 1) % n_s
            try:
                bm.faces.new((r0[s], r0[t], r1[t], r1[s]))
            except ValueError:
                pass

    obj = P._finalize_bmesh(name, bm, mat=mat, flat_shade=True)
    if bevel_w > 0.0:
        P.apply_bevel(obj, width=bevel_w, segments=1, angle_limit_deg=28.0)
    P.assign_box_uv(obj, scale=2.4)
    return obj


def _make_gem_material(
    gem_id: str,
    pbr: dict,
    emission_strength: float,
    unity_emission_rgb,
    ior: float = 1.46,
    coat_weight: float = 0.85,
    bump_strength: float = 0.72,
    unity_bump_scale: float = 0.78,
):
    mat_name = f"Mat_Gems_{gem_id}"
    bl_mat = P.make_blender_pbr_mat(
        name=mat_name,
        albedo_path=pbr["albedo"],
        normal_path=pbr["normal"],
        metallic_path=pbr["metallic"],
        emissive_path=pbr["emissive"],
        emission_strength=emission_strength,
        metallic=0.0,
        roughness=0.10,
        ior=ior,
        coat_weight=coat_weight,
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
        emission_color=unity_emission_rgb,
        metallic=0.0,
        smoothness=0.92,
        bump_scale=unity_bump_scale,
        clear_coat_mask=coat_weight,
    )
    return bl_mat, unity_spec


def _trim_spec(trim_info: dict) -> dict:
    return P.register_unity_mat_spec(
        mat_name=trim_info["mat_name"],
        kind="Gems",
        existing_mat_guid=trim_info["mat_guid"],
    )


def _laplacian_smooth_mesh(obj, iterations: int = 3, factor: float = 0.45):
    """Smooth high-frequency vertex jitter while preserving low-frequency organic contours."""
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bm.verts.ensure_lookup_table()
    for _ in range(iterations):
        deltas = []
        for v in bm.verts:
            nbrs = [e.other_vert(v).co for e in v.link_edges]
            if nbrs:
                avg = sum(nbrs, Vector((0.0, 0.0, 0.0))) / len(nbrs)
                deltas.append((avg - v.co) * factor)
            else:
                deltas.append(Vector((0.0, 0.0, 0.0)))
        for v, d in zip(bm.verts, deltas):
            v.co += d
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(obj.data)
    bm.free()
    obj.data.update()


def _export_gem(gem_id: str, mesh_objs, mat_specs, do_qa: bool, qa_tile: int = 280, qa_samples: int = 12):
    ref_icon = P.UI_GEMS_DIR / f"{gem_id}.png"
    qa_row = QA_DIR / f"row_{gem_id}.png"
    return P.export_asset_bundle(
        asset_id=gem_id,
        kind="Gems",
        mesh_objs=mesh_objs,
        mat_specs=mat_specs,
        target_extent=1.0,
        ref_2d_path=ref_icon,
        qa_out_row=qa_row,
        qa_tile=qa_tile,
        qa_samples=qa_samples,
        do_qa=do_qa,
    )


def _step_crown_y(s: float, depth_front: float, girdle_thick: float, table_scale: float, step_tiers: int = 2) -> float:
    """Exact piecewise-linear front Y height matching make_cut_gem(..., step_tiers=step_tiers)."""
    pts = [(1.0, -girdle_thick * 0.5)]
    for k in range(1, step_tiers + 1):
        f = k / step_tiers
        sc = table_scale + (1.0 - table_scale) * (1.0 - f ** 0.9)
        yy = -depth_front * (0.28 + 0.72 * f)
        pts.append((sc, yy))
    # pts goes from high scale (1.0) down to table_scale
    if s >= pts[0][0]:
        return pts[0][1]
    for i in range(len(pts) - 1):
        s0, y0 = pts[i]
        s1, y1 = pts[i + 1]
        if s1 <= s <= s0:
            t = (s0 - s) / max(s0 - s1, 1e-6)
            return y0 + (y1 - y0) * t
    return pts[-1][1]


def _brilliant_crown_y(s: float, depth_front: float, girdle_thick: float, table_scale: float, crown_mid_scale: float, crown_mid_y: float) -> float:
    """Exact piecewise-linear front Y height matching make_cut_gem(..., step_tiers=0)."""
    y_girdle = -girdle_thick * 0.5
    y_mid = -depth_front * crown_mid_y
    y_table = -depth_front
    if s >= crown_mid_scale:
        t = (1.0 - s) / max(1.0 - crown_mid_scale, 1e-6)
        return y_girdle + (y_mid - y_girdle) * max(0.0, min(1.0, t))
    t = (crown_mid_scale - s) / max(crown_mid_scale - table_scale, 1e-6)
    return y_mid + (y_table - y_mid) * max(0.0, min(1.0, t))


def _pinwheel_radius_at(deg: float, rot_offset_deg: float = 15.0, petals: int = 6, outer_r: float = 0.49, inner_r: float = 0.33, swirl: float = 0.28) -> float:
    """Lookup outer contour radius of rotated poly_lotus_pinwheel via dense polar table."""
    pts = _rotate_poly_2d(
        P.poly_lotus_pinwheel(petals=petals, n_total=240, outer_r=outer_r, inner_r=inner_r, swirl=swirl),
        rot_offset_deg,
    )
    target = deg % 360.0
    best_r = outer_r
    best_d = 999.0
    for (x, z) in pts:
        a = math.degrees(math.atan2(z, x)) % 360.0
        d = abs(_ang_diff_deg(a, target))
        if d < best_d:
            best_d = d
            best_r = math.hypot(x, z)
    return best_r


# =============================================================================
# T1: ROUGH NODULAR PRECIOUS OPAL MINERAL STONE
# =============================================================================

def build_gem_opala_t1(trims: dict, do_qa: bool = True):
    gem_id = "gem_opala_t1"
    P.reset_scene()
    pbr = P.build_gem_pbr_from_icon(
        gem_id=gem_id,
        icon_path=P.UI_GEMS_DIR / f"{gem_id}.png",
        size=512,
        emissive_thresh=0.72,
        emissive_boost=0.85,
        smooth_base=205,
        smooth_rough=145,
        is_rough_raw=True,
        normal_strength=2.8,
        saturation=1.22,
        contrast=1.12,
        border_pad=0.03,
    )
    gem_mat, gem_spec = _make_gem_material(
        gem_id, pbr,
        emission_strength=0.45,
        unity_emission_rgb=(0.35, 0.36, 0.38),
        ior=1.45,
        coat_weight=0.35,
        bump_strength=0.78,
        unity_bump_scale=0.95,
    )
    rock_mat = P.make_mat_from_trim(trims["rock_matrix"])

    # Organic undulating opal nodule (subdivisions=4 for silky mineral waves, no spiky jitter)
    stone = P.make_rock_matrix(
        f"{gem_id}_nodule",
        scale_xyz=(0.48, 0.27, 0.47),
        seed=6101,
        subdivisions=4,
        mat=gem_mat,
    )
    # Remove per-vertex random spikes from make_rock_matrix while preserving organic fbm swells
    _laplacian_smooth_mesh(stone, iterations=4, factor=0.48)

    # Sculpt subtle radial silhouette matching gem_opala_t1.png + gentle conchoidal fracture planes
    fracture_planes = [
        (Vector((0.26, -0.92, 0.28)).normalized(), 0.22, 0.38),
        (Vector((-0.58, -0.64, 0.50)).normalized(), 0.31, 0.32),
        (Vector((0.68, -0.56, -0.47)).normalized(), 0.34, 0.28),
        (Vector((-0.18, 0.88, -0.44)).normalized(), 0.24, 0.30),
        (Vector((0.12, 0.90, 0.42)).normalized(), 0.25, 0.26),
    ]
    bm = bmesh.new()
    bm.from_mesh(stone.data)
    for v in bm.verts:
        p = v.co
        ang = math.degrees(math.atan2(p.z, p.x)) % 360.0
        # Contour lobes matching measured t1 icon alpha (peak ~60, 210-240, 330; gentle slope ~120)
        r_mul = (
            1.0
            + 0.08 * math.exp(-(_ang_diff_deg(ang, 62.0) / 36.0) ** 2)
            - 0.14 * math.exp(-(_ang_diff_deg(ang, 124.0) / 34.0) ** 2)
            + 0.07 * math.exp(-(_ang_diff_deg(ang, 224.0) / 42.0) ** 2)
            + 0.06 * math.exp(-(_ang_diff_deg(ang, 328.0) / 36.0) ** 2)
        )
        np_vec = Vector((p.x * r_mul, p.y, p.z * r_mul))
        # Subtle soft conchoidal facet flattening (waxy natural opal cleavage, NOT boxy!)
        for nrm, limit, blend in fracture_planes:
            proj = np_vec.dot(nrm)
            if proj > limit:
                np_vec -= nrm * ((proj - limit) * blend)
        # Gentle organic nodular swell on both faces
        swell = 1.0 + 0.032 * math.sin(np_vec.x * 11.0 + np_vec.z * 8.5) * math.cos(np_vec.z * 9.0 - 0.6)
        v.co = Vector((np_vec.x * swell, np_vec.y * (0.94 + 0.08 * math.cos(np_vec.x * 5.0)), np_vec.z * swell))

    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(stone.data)
    bm.free()
    for poly in stone.data.polygons:
        poly.use_smooth = True
    stone.data.update()
    P.assign_front_planar_uv(stone, pad=0.03, fit_square=True)

    # Tiny low-profile natural dielectric sandy/quartz host-rock crusts nestled on outer base edge
    objs = [stone]
    crust_specs = [
        (0, (0.085, 0.065, 0.055), (0.16, 0.04, -0.40), (14, -18, 22)),
        (1, (0.070, 0.055, 0.052), (-0.28, 0.05, -0.34), (-12, 24, -16)),
        (2, (0.058, 0.048, 0.046), (0.37, 0.06, -0.14), (20, 12, 35)),
    ]
    for idx, sc, loc, rot in crust_specs:
        crust = P.make_rock_matrix(
            f"{gem_id}_crust_{idx}",
            scale_xyz=sc,
            seed=6120 + idx * 17,
            subdivisions=2,
            mat=rock_mat,
            loc=loc,
            rot_deg=rot,
        )
        _laplacian_smooth_mesh(crust, iterations=2, factor=0.4)
        for poly in crust.data.polygons:
            poly.use_smooth = False
        objs.append(crust)

    return _export_gem(gem_id, objs, [gem_spec, _trim_spec(trims["rock_matrix"])], do_qa=do_qa)


# =============================================================================
# T2: SMOOTH GLOSSY OVAL CABOCHON OPAL
# =============================================================================

def build_gem_opala_t2(trims: dict, do_qa: bool = True):
    gem_id = "gem_opala_t2"
    P.reset_scene()
    pbr = P.build_gem_pbr_from_icon(
        gem_id=gem_id,
        icon_path=P.UI_GEMS_DIR / f"{gem_id}.png",
        size=512,
        emissive_thresh=0.74,
        emissive_boost=0.95,
        smooth_base=248,
        smooth_rough=220,
        is_rough_raw=False,
        normal_strength=1.15,
        saturation=1.22,
        contrast=1.10,
        border_pad=0.03,
    )
    gem_mat, gem_spec = _make_gem_material(
        gem_id, pbr,
        emission_strength=0.50,
        unity_emission_rgb=(0.35, 0.38, 0.42),
        ior=1.46,
        coat_weight=1.0,
        bump_strength=0.28,
        unity_bump_scale=0.35,
    )

    rx, rz = 0.38, 0.50
    depth_front = 0.225
    depth_back = 0.145
    girdle_thick = 0.042
    oval = P.poly_oval(n=40, rx=rx, rz=rz)
    cab = P.make_cut_gem(
        name=f"{gem_id}_cabochon",
        poly_2d=oval,
        depth_front=depth_front,
        depth_back=depth_back,
        girdle_thick=girdle_thick,
        pav_mid_scale=0.78,
        pav_mid_y=0.44,
        culet_scale=0.26,
        dome_front=True,
        back_is_dome=False,
        dome_rings=7,
        mat=gem_mat,
        flat_shade=False,
        bevel_w=0,
    )

    # Project front dome verts onto an exact smooth ellipsoid to eliminate any polar nipple bump
    half_g = girdle_thick * 0.5
    bm = bmesh.new()
    bm.from_mesh(cab.data)
    for v in bm.verts:
        if v.co.y < -half_g - 1e-4:
            r2 = (v.co.x / rx) ** 2 + (v.co.z / rz) ** 2
            v.co.y = -half_g - depth_front * math.sqrt(max(0.0, 1.0 - min(r2, 1.0)))
        elif v.co.y > depth_back + 0.002 and (v.co.x ** 2 + v.co.z ** 2) < 0.002:
            v.co.y = depth_back + 0.002
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(cab.data)
    bm.free()
    for poly in cab.data.polygons:
        poly.use_smooth = True
    cab.data.update()
    P.assign_front_planar_uv(cab, pad=0.03, fit_square=True)

    return _export_gem(gem_id, [cab], [gem_spec], do_qa=do_qa)


# =============================================================================
# T3: PEAR / TEARDROP FACETED FIRE OPAL
# =============================================================================

def build_gem_opala_t3(trims: dict, do_qa: bool = True):
    gem_id = "gem_opala_t3"
    P.reset_scene()
    pbr = P.build_gem_pbr_from_icon(
        gem_id=gem_id,
        icon_path=P.UI_GEMS_DIR / f"{gem_id}.png",
        size=512,
        emissive_thresh=0.66,
        emissive_boost=1.25,
        smooth_base=246,
        smooth_rough=205,
        is_rough_raw=False,
        normal_strength=3.0,
        saturation=1.28,
        contrast=1.14,
        border_pad=0.03,
    )
    gem_mat, gem_spec = _make_gem_material(
        gem_id, pbr,
        emission_strength=0.72,
        unity_emission_rgb=(0.52, 0.50, 0.55),
        ior=1.47,
        coat_weight=0.95,
        bump_strength=0.68,
        unity_bump_scale=0.78,
    )

    # Match gem_opala_t3.png exact aspect ratio (0.728) while using poly_pear(n=44, rx=0.38, rz=0.50, sharpness=0.82)
    pear = _scale_poly_2d(P.poly_pear(n=44, rx=0.38, rz=0.50, sharpness=0.82), 0.90, 1.0)
    gem = P.make_cut_gem(
        name=f"{gem_id}_body",
        poly_2d=pear,
        depth_front=0.175,
        depth_back=0.255,
        table_scale=0.55,
        crown_mid_scale=0.79,
        crown_mid_y=0.56,
        pav_mid_scale=0.66,
        pav_mid_y=0.54,
        girdle_thick=0.040,
        culet_scale=0.04,
        mat=gem_mat,
        flat_shade=True,
        bevel_w=0.0018,
        twist_deg=0.0,
        center_offset=(0.0, -0.09),
    )

    return _export_gem(gem_id, [gem], [gem_spec], do_qa=do_qa)


# =============================================================================
# T4: DIAMOND / SQUARE-ROTATED CUSHION OPAL + GOLD FILIGREE & CLAW BOSSES
# =============================================================================

def build_gem_opala_t4(trims: dict, do_qa: bool = True):
    gem_id = "gem_opala_t4"
    P.reset_scene()
    pbr = P.build_gem_pbr_from_icon(
        gem_id=gem_id,
        icon_path=P.UI_GEMS_DIR / f"{gem_id}.png",
        size=512,
        emissive_thresh=0.64,
        emissive_boost=1.35,
        smooth_base=246,
        smooth_rough=205,
        is_rough_raw=False,
        normal_strength=2.8,
        saturation=1.24,
        contrast=1.12,
        border_pad=0.03,
    )
    gem_mat, gem_spec = _make_gem_material(
        gem_id, pbr,
        emission_strength=0.78,
        unity_emission_rgb=(0.55, 0.54, 0.60),
        ior=1.47,
        coat_weight=0.92,
        bump_strength=0.66,
        unity_bump_scale=0.75,
    )
    gold_mat = P.make_mat_from_trim(trims["gold"])

    # Rotated square/diamond matching gem_opala_t4.png (aspect 0.933) with subtle chamfered corners
    base_kite = _scale_poly_2d(P.poly_kite(rx=0.47, rz_top=0.47, rz_bot=0.47, mid_z=0.0), 0.935, 1.0)
    kite_ch = _ensure_ccw_2d(_chamfer_polygon(base_kite, ch_frac=0.034))
    depth_front = 0.168
    depth_back = 0.250
    girdle_thick = 0.044
    table_scale = 0.60
    step_tiers = 2

    core = P.make_cut_gem(
        name=f"{gem_id}_core",
        poly_2d=kite_ch,
        depth_front=depth_front,
        depth_back=depth_back,
        table_scale=table_scale,
        girdle_thick=girdle_thick,
        culet_scale=0.04,
        step_tiers=step_tiers,
        mat=gem_mat,
        flat_shade=True,
        bevel_w=0.0028,
    )

    objs = [core]

    # Crisp outer chamfered gold border rim hugging all 4 diamond edges + slim back gallery rim
    bezel_profile = [
        (0.015, -0.020),
        (0.006, -0.040),
        (-0.008, -0.044),
        (-0.018, -0.028),
        (-0.016, 0.032),
        (-0.004, 0.044),
        (0.013, 0.026),
    ]
    rim_front = _make_chamfered_bezel_band(
        f"{gem_id}_gold_rim",
        kite_ch,
        bezel_profile,
        mat=gold_mat,
        bevel_w=0.0018,
        min_denom=0.55,
    )
    objs.append(rim_front)

    # Slight UV expansion so painted outer gold border sits under the sculpted 3D bezel
    x0, x1, z0, z1 = _poly_bbox(kite_ch)
    pad_u = 0.014
    P.assign_front_planar_uv(core, pad=0.03, fit_square=True, bbox_override=(x0 - pad_u, x1 + pad_u, z0 - pad_u, z1 + pad_u))

    # Sculpted art-deco gold filigree lattice chevrons along all 4 diagonal edges (leaving central table clear!)
    corners = base_kite  # [top, left, bottom, right] or [top, right, bottom, left]
    corners = _ensure_ccw_2d(corners)
    for edge_idx in range(4):
        c0 = Vector((corners[edge_idx][0], corners[edge_idx][1]))
        c1 = Vector((corners[(edge_idx + 1) % 4][0], corners[(edge_idx + 1) % 4][1]))

        def _crown_pt(t_edge: float, s_in: float, y_proud: float = -0.006):
            p = c0.lerp(c1, t_edge) * s_in
            yy = _step_crown_y(s_in, depth_front, girdle_thick, table_scale, step_tiers=step_tiers) + y_proud
            return (p.x, yy, p.y)

        # Symmetrical crossing diamond-lattice arcs along the middle of each edge (s in [0.76, 1.00])
        arc_paths = [
            [(0.18, 0.99), (0.32, 0.87), (0.44, 0.77)],
            [(0.82, 0.99), (0.68, 0.87), (0.56, 0.77)],
            [(0.28, 0.98), (0.41, 0.88), (0.50, 0.78), (0.59, 0.88), (0.72, 0.98)],
            [(0.34, 0.85), (0.50, 0.96), (0.66, 0.85)],
        ]
        for a_idx, path in enumerate(arc_paths):
            pts_3d = [_crown_pt(te, si, -0.0065) for (te, si) in path]
            radii = [0.0072 if 0 < k < len(path) - 1 else 0.0058 for k in range(len(path))]
            wire = P.make_curve_tube(
                f"{gem_id}_filigree_e{edge_idx}_{a_idx}",
                pts_3d,
                radii=radii,
                segs=8,
                mat=gold_mat,
                closed=False,
                depth_scale=1.18,
            )
            objs.append(wire)

        # Crisp back V-brace bar connecting edge midpoint to gallery rim
        mid_2d = c0.lerp(c1, 0.50)
        back_bar = P.make_curve_tube(
            f"{gem_id}_back_rib_e{edge_idx}",
            [
                (mid_2d.x * 0.99, 0.030, mid_2d.y * 0.99),
                (mid_2d.x * 0.74, 0.118, mid_2d.y * 0.74),
                (mid_2d.x * 0.45, 0.184, mid_2d.y * 0.45),
            ],
            radii=[0.009, 0.0075, 0.006],
            segs=8,
            mat=gold_mat,
        )
        objs.append(back_bar)

    # 4 sculpted corner claw bosses clasping the chamfered diamond tips
    for c_idx, (cx, cz) in enumerate(corners):
        dir_v = Vector((cx, cz)).normalized()
        claw_pts = [
            (cx * 0.90, 0.088, cz * 0.90),
            (cx * 1.008, 0.030, cz * 1.008),
            (cx * 1.018, -0.010, cz * 1.018),
            (cx * 0.972, -0.044, cz * 0.972),
            (cx * 0.915, -0.068, cz * 0.915),
        ]
        claw = P.make_curve_tube(
            f"{gem_id}_claw_{c_idx}",
            claw_pts,
            radii=[0.013, 0.016, 0.017, 0.015, 0.012],
            segs=10,
            mat=gold_mat,
        )
        objs.append(claw)
        boss = P.make_uv_sphere(
            f"{gem_id}_claw_boss_{c_idx}",
            radius=0.0165,
            segs=14,
            rings=10,
            mat=gold_mat,
            loc=(cx * 0.940 + dir_v.x * 0.004, -0.058, cz * 0.940 + dir_v.y * 0.004),
            flat_shade=False,
        )
        objs.append(boss)

    # Subtle back gallery ring for complete jewelry silhouette from behind
    back_gallery = P.make_bezel_frame(
        f"{gem_id}_back_gallery",
        kite_ch,
        radius=0.010,
        y_pos=0.118,
        scale_xz=0.72,
        minor_seg=8,
        mat=gold_mat,
    )
    objs.append(back_gallery)

    return _export_gem(gem_id, objs, [gem_spec, _trim_spec(trims["gold"])], do_qa=do_qa)


# =============================================================================
# T5: 5-POINTED CELESTIAL STAR OPAL + SILVER & GOLD CHAMFERED BEZEL
# =============================================================================

def build_gem_opala_t5(trims: dict, do_qa: bool = True):
    gem_id = "gem_opala_t5"
    P.reset_scene()
    pbr = P.build_gem_pbr_from_icon(
        gem_id=gem_id,
        icon_path=P.UI_GEMS_DIR / f"{gem_id}.png",
        size=512,
        emissive_thresh=0.44,
        emissive_boost=1.8,
        smooth_base=246,
        smooth_rough=205,
        is_rough_raw=False,
        normal_strength=2.9,
        saturation=1.24,
        contrast=1.12,
        border_pad=0.03,
    )
    gem_mat, gem_spec = _make_gem_material(
        gem_id, pbr,
        emission_strength=0.85,
        unity_emission_rgb=(0.56, 0.54, 0.64),
        ior=1.47,
        coat_weight=0.95,
        bump_strength=0.70,
        unity_bump_scale=0.78,
    )
    silver_mat = P.make_mat_from_trim(trims["silver"])
    gold_mat = P.make_mat_from_trim(trims["gold"])

    star_base = _ensure_ccw_2d(P.poly_star(points=5, outer_r=0.50, inner_r=0.25, rot_deg=90.0))
    star_core = _offset_poly_miter(star_base, -0.016, min_denom=0.40)

    depth_front = 0.148
    depth_back = 0.232
    girdle_thick = 0.042
    core = P.make_cut_gem(
        name=f"{gem_id}_core",
        poly_2d=star_core,
        depth_front=depth_front,
        depth_back=depth_back,
        table_scale=0.62,
        crown_mid_scale=0.84,
        crown_mid_y=0.50,
        pav_mid_scale=0.68,
        pav_mid_y=0.56,
        girdle_thick=girdle_thick,
        culet_scale=0.04,
        mat=gem_mat,
        flat_shade=True,
        bevel_w=0.0020,
        center_offset=(0.0, 0.0),
    )

    objs = [core]

    # Outer sleek chamfered silver bezel wrapping all 5 star points & valleys sharply
    silver_profile = [
        (0.022, -0.024),
        (0.006, -0.068),
        (-0.014, -0.082),
        (-0.028, -0.056),
        (-0.032, 0.044),
        (-0.006, 0.064),
        (0.020, 0.036),
    ]
    bezel_silver = _make_chamfered_bezel_band(
        f"{gem_id}_silver_bezel",
        star_base,
        silver_profile,
        mat=silver_mat,
        bevel_w=0.0020,
        min_denom=0.40,
    )
    objs.append(bezel_silver)

    # Recessed/proud crisp gold chamfered accent strip framing the cosmic nebula star
    gold_profile_front = [
        (0.009, -0.062),
        (-0.002, -0.086),
        (-0.013, -0.090),
        (-0.020, -0.072),
        (-0.006, -0.052),
    ]
    bezel_gold_front = _make_chamfered_bezel_band(
        f"{gem_id}_gold_bezel_front",
        star_base,
        gold_profile_front,
        mat=gold_mat,
        bevel_w=0.0012,
        min_denom=0.40,
    )
    objs.append(bezel_gold_front)

    # Matching slim back gold accent collar so back view reads as luxury two-tone celestial star
    gold_profile_back = [
        (0.011, 0.042),
        (-0.002, 0.066),
        (-0.016, 0.066),
        (-0.018, 0.046),
        (-0.004, 0.036),
    ]
    bezel_gold_back = _make_chamfered_bezel_band(
        f"{gem_id}_gold_bezel_back",
        star_base,
        gold_profile_back,
        mat=gold_mat,
        bevel_w=0.0012,
        min_denom=0.40,
    )
    objs.append(bezel_gold_back)

    # Subtle sculpted silver+gold valley cap ridges + slim star back struts
    for i in range(10):
        vx, vz = star_base[i]
        is_tip = (i % 2 == 0)
        if not is_tip:
            cap = P.make_uv_sphere(
                f"{gem_id}_valley_rivet_{i}",
                radius=0.014,
                segs=12,
                rings=8,
                mat=gold_mat,
                loc=(vx * 0.99, -0.084, vz * 0.99),
                flat_shade=False,
                scale=(0.85, 0.72, 0.85),
            )
            objs.append(cap)
        else:
            rib = P.make_curve_tube(
                f"{gem_id}_back_rib_{i}",
                [
                    (vx * 0.96, 0.048, vz * 0.96),
                    (vx * 0.56, 0.155, vz * 0.56),
                    (vx * 0.28, 0.198, vz * 0.28),
                ],
                radii=[0.010, 0.008, 0.006],
                segs=8,
                mat=silver_mat,
            )
            objs.append(rib)

    # Map UV on core using the outer silver bezel bbox so painted rim stays hidden behind 3D bezel
    bezel_outer = _offset_poly_miter(star_base, 0.022, min_denom=0.40)
    P.assign_front_planar_uv(core, pad=0.03, fit_square=True, bbox_override=_poly_bbox(bezel_outer))

    return _export_gem(
        gem_id,
        objs,
        [gem_spec, _trim_spec(trims["silver"]), _trim_spec(trims["gold"])],
        do_qa=do_qa,
    )


# =============================================================================
# T6: SWIRLING 6-PETAL PINWHEEL / LOTUS COSMIC OPAL + GOLD FILIGREE VINES
# =============================================================================

def build_gem_opala_t6(trims: dict, do_qa: bool = True):
    gem_id = "gem_opala_t6"
    P.reset_scene()
    pbr = P.build_gem_pbr_from_icon(
        gem_id=gem_id,
        icon_path=P.UI_GEMS_DIR / f"{gem_id}.png",
        size=512,
        emissive_thresh=0.62,
        emissive_boost=1.55,
        smooth_base=248,
        smooth_rough=205,
        is_rough_raw=False,
        normal_strength=2.9,
        saturation=1.26,
        contrast=1.14,
        border_pad=0.03,
    )
    gem_mat, gem_spec = _make_gem_material(
        gem_id, pbr,
        emission_strength=0.82,
        unity_emission_rgb=(0.60, 0.58, 0.66),
        ior=1.47,
        coat_weight=0.95,
        bump_strength=0.68,
        unity_bump_scale=0.78,
    )
    gold_mat = P.make_mat_from_trim(trims["gold"])

    # Rotate poly_lotus_pinwheel by +15 deg so the 6 peaks land at 30, 90, 150, 210, 270, 330 deg
    rot_deg = 15.0
    pinwheel_pts = _ensure_ccw_2d(
        _rotate_poly_2d(
            P.poly_lotus_pinwheel(petals=6, n_total=72, outer_r=0.49, inner_r=0.33, swirl=0.28),
            rot_deg,
        )
    )
    depth_front = 0.160
    depth_back = 0.240
    table_scale = 0.58
    crown_mid_scale = 0.80
    crown_mid_y = 0.54
    girdle_thick = 0.044

    core = P.make_cut_gem(
        name=f"{gem_id}_core",
        poly_2d=pinwheel_pts,
        depth_front=depth_front,
        depth_back=depth_back,
        table_scale=table_scale,
        crown_mid_scale=crown_mid_scale,
        crown_mid_y=crown_mid_y,
        pav_mid_scale=0.66,
        pav_mid_y=0.55,
        girdle_thick=girdle_thick,
        culet_scale=0.04,
        mat=gem_mat,
        flat_shade=True,
        bevel_w=0.0018,
        twist_deg=10.0,
    )

    # Flatten the central table pole slightly so the glowing iridescent butterfly heart reads undistorted
    bm = bmesh.new()
    bm.from_mesh(core.data)
    for v in bm.verts:
        if v.co.y < -depth_front - 0.002 and (v.co.x ** 2 + v.co.z ** 2) < 0.004:
            v.co.y = -depth_front - 0.0015
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(core.data)
    bm.free()
    core.data.update()

    objs = [core]

    # Sculpted gold bezel framing the swirling 6-petal outer contour + slim back gallery rim
    bezel = P.make_bezel_frame(
        f"{gem_id}_gold_bezel",
        pinwheel_pts,
        radius=0.0135,
        y_pos=0.002,
        scale_xz=1.012,
        minor_seg=10,
        mat=gold_mat,
        depth_scale=1.28,
    )
    objs.append(bezel)

    back_rim = P.make_bezel_frame(
        f"{gem_id}_gold_back_rim",
        pinwheel_pts,
        radius=0.010,
        y_pos=0.048,
        scale_xz=0.92,
        minor_seg=8,
        mat=gold_mat,
    )
    objs.append(back_rim)

    # Map UV with slight outer bezel margin so painted gold rim tucks under 3D gold filigree
    x0, x1, z0, z1 = _poly_bbox(pinwheel_pts)
    pad_u = 0.015
    P.assign_front_planar_uv(core, pad=0.03, fit_square=True, bbox_override=(x0 - pad_u, x1 + pad_u, z0 - pad_u, z1 + pad_u))

    # 6 sculpted baroque gold filigree edge vines & curling tendrils hugging ONLY the outer petal lobes
    # (strictly r_frac >= 0.72 so the glowing butterfly heart inside r < 0.25 stays 100% unobstructed!)
    for k in range(6):
        peak_deg = 30.0 + k * 60.0

        # 1) Outer sweeping vine climbing the long petal shoulder up to the tip
        vine_pts = []
        vine_rads = []
        steps = 10
        for s_i in range(steps):
            t = s_i / (steps - 1)
            deg = peak_deg - 28.0 + t * 29.0
            r_out = _pinwheel_radius_at(deg, rot_offset_deg=rot_deg)
            s_frac = 0.99 - 0.14 * math.sin(t * math.pi * 0.85) + 0.03 * t
            r = r_out * min(1.015, max(0.84, s_frac))
            rad = math.radians(deg)
            yy = _brilliant_crown_y(min(1.0, s_frac), depth_front, girdle_thick, table_scale, crown_mid_scale, crown_mid_y) - 0.008
            vine_pts.append((math.cos(rad) * r, yy, math.sin(rad) * r))
            vine_rads.append(0.0105 * (1.0 - 0.42 * (t ** 1.6)) + 0.0025)
        objs.append(
            P.make_curve_tube(
                f"{gem_id}_vine_main_{k}",
                vine_pts,
                radii=vine_rads,
                segs=8,
                mat=gold_mat,
                depth_scale=1.18,
            )
        )

        # 2) Delicate inward S-scroll curl hugging the outer lobe ridge (stays outside butterfly core!)
        curl_pts = []
        curl_rads = []
        c_steps = 9
        for s_i in range(c_steps):
            t = s_i / (c_steps - 1)
            deg = peak_deg + 8.0 + t * 26.0 + 3.2 * math.sin(t * math.pi * 2.0)
            r_out = _pinwheel_radius_at(deg, rot_offset_deg=rot_deg)
            s_frac = 0.97 - 0.21 * t + 0.035 * math.sin(t * math.pi * 2.2)
            r = max(0.285, r_out * min(1.0, s_frac))
            eff_s = min(1.0, r / max(r_out, 1e-5))
            rad = math.radians(deg)
            yy = _brilliant_crown_y(eff_s, depth_front, girdle_thick, table_scale, crown_mid_scale, crown_mid_y) - 0.0075
            curl_pts.append((math.cos(rad) * r, yy, math.sin(rad) * r))
            curl_rads.append(0.0082 * (1.0 - 0.48 * t) + 0.0022)
        objs.append(
            P.make_curve_tube(
                f"{gem_id}_vine_curl_{k}",
                curl_pts,
                radii=curl_rads,
                segs=8,
                mat=gold_mat,
                depth_scale=1.15,
            )
        )

        # 3) Sculpted gold dewdrop bead accent nestled at each swirling petal valley
        valley_deg = peak_deg + 37.2
        v_r = _pinwheel_radius_at(valley_deg, rot_offset_deg=rot_deg)
        v_rad = math.radians(valley_deg)
        bead = P.make_uv_sphere(
            f"{gem_id}_valley_bead_{k}",
            radius=0.014,
            segs=12,
            rings=8,
            mat=gold_mat,
            loc=(math.cos(v_rad) * (v_r * 0.985), -0.028, math.sin(v_rad) * (v_r * 0.985)),
            flat_shade=False,
        )
        objs.append(bead)

        # 4) Sculpted back petal rib supporting the lotus swirl from behind
        p_r = _pinwheel_radius_at(peak_deg, rot_offset_deg=rot_deg)
        p_rad = math.radians(peak_deg)
        mid_rad = math.radians(peak_deg + 9.0)
        objs.append(
            P.make_curve_tube(
                f"{gem_id}_back_rib_{k}",
                [
                    (math.cos(p_rad) * p_r * 0.97, 0.028, math.sin(p_rad) * p_r * 0.97),
                    (math.cos(mid_rad) * p_r * 0.62, 0.146, math.sin(mid_rad) * p_r * 0.62),
                    (math.cos(math.radians(peak_deg + 16.0)) * p_r * 0.28, 0.205, math.sin(math.radians(peak_deg + 16.0)) * p_r * 0.28),
                ],
                radii=[0.0095, 0.0075, 0.0055],
                segs=8,
                mat=gold_mat,
            )
        )

    return _export_gem(gem_id, objs, [gem_spec, _trim_spec(trims["gold"])], do_qa=do_qa)


BUILDERS = {
    "gem_opala_t1": build_gem_opala_t1,
    "gem_opala_t2": build_gem_opala_t2,
    "gem_opala_t3": build_gem_opala_t3,
    "gem_opala_t4": build_gem_opala_t4,
    "gem_opala_t5": build_gem_opala_t5,
    "gem_opala_t6": build_gem_opala_t6,
}


def _parse_args():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    parser = argparse.ArgumentParser(description="Build AAA Opal gems (T1-T6).")
    parser.add_argument("--no-qa", action="store_true", help="Skip Cycles QA contact-row renders.")
    parser.add_argument("--only", type=str, default="", help="Comma-separated gem IDs to build (e.g. gem_opala_t1,gem_opala_t6).")
    return parser.parse_args(argv)


def main():
    args = _parse_args()
    do_qa = not args.no_qa

    if args.only.strip():
        selected = [tok.strip() for tok in args.only.split(",") if tok.strip()]
        invalid = [tok for tok in selected if tok not in BUILDERS]
        if invalid:
            raise ValueError(f"Unknown gem ID(s): {invalid}. Valid: {ALL_GEM_IDS}")
    else:
        selected = list(ALL_GEM_IDS)

    trims = P.ensure_shared_trim_pbr("Gems")
    results = []
    for gem_id in selected:
        results.append(BUILDERS[gem_id](trims, do_qa=do_qa))

    if do_qa:
        row_paths = [QA_DIR / f"row_{gid}.png" for gid in ALL_GEM_IDS if (QA_DIR / f"row_{gid}.png").exists()]
        if row_paths:
            P.compose_vertical_sheet(row_paths, QA_SHEET_PATH)
            print(f"[AAA_QA] Composed sheet: {QA_SHEET_PATH} ({len(row_paths)} rows)")

    print(f"[AAA_DONE] Built {len(results)} opal gems: {[r['id'] for r in results]}")


if __name__ == "__main__":
    main()
