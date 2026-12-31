"""
build_gems_safira.py
Production Blender 4.0.2 builder for all 6 Sapphire (Safira) socketable gems
matching the 2D reference PNGs in Game/Assets/Resources/Textures/UI/Items/gem_safira_t{1..6}.png.

Assets built:
  - gem_safira_t1: Tall hexagonal natural sapphire prism with frosted/craggy lower base
                   collar transitioning to royal-blue pointed apex + tiny twin side crystal buds
  - gem_safira_t2: Classic pear/teardrop brilliant-cut blue sapphire (44-seg refined pear,
                   optical belly center offset, crisp crown+pavilion facets & micro-bevels)
  - gem_safira_t3: Elongated hexagonal step-cut sapphire (step_tiers=2) with luminous
                   swirling cyan core window & subtle internal caustic edge accents
  - gem_safira_t4: Tall pointed obelisk/dagger-prism sapphire framed in double-layered
                   sculpted silver + gold corner armor ribs, waist clasps & inlaid glowing rune plate
  - gem_safira_t5: 5-pointed celestial star sapphire (with exact 6th bottom diamond finial matching
                   the 2D icon) wrapped in sculpted silver raised beveled bezel frame & filigree
                   framing an unobstructed luminous swirling cosmic galaxy core
  - gem_safira_t6: 12-sided celestial medallion sapphire encased in ornate sculpted silver & gold
                   collar rings, 12 gold bezel beads, 8-pointed star-octagon silver filigree frame,
                   8 diagonal gold scrollwork arches, and thin inner silver halo leaving the central
                   cyan Metatron's cube completely unobstructed

Usage:
  blender --background --python BlenderSource/Scripts/build_gems_safira.py [-- --only gem_safira_t1,gem_safira_t4] [--no-qa]
"""
import sys
import math
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import aaa_gem_bp_pipeline as P

import bpy
import bmesh
from mathutils import Vector

QA_DIR = Path("/tmp/pe_jb_qa")
QA_SHEET_PATH = QA_DIR / "sheet_safira.png"
GEM_IDS = [f"gem_safira_t{t}" for t in range(1, 7)]
SAPPHIRE_IOR = 1.77  # Corundum refractive index


# =============================================================================
# SHARED GEOMETRY & SURFACE-CONFORMING HELPERS
# =============================================================================

def _dedupe_poly(pts, eps: float = 1e-4):
    cleaned = []
    for p in pts:
        if not cleaned or math.hypot(p[0] - cleaned[-1][0], p[1] - cleaned[-1][1]) > eps:
            cleaned.append((float(p[0]), float(p[1])))
    if len(cleaned) > 2 and math.hypot(cleaned[0][0] - cleaned[-1][0], cleaned[0][1] - cleaned[-1][1]) <= eps:
        cleaned.pop()
    return cleaned


def _rot_2d(pts, deg: float):
    rad = math.radians(deg)
    ca, sa = math.cos(rad), math.sin(rad)
    return [(x * ca - z * sa, x * sa + z * ca) for (x, z) in pts]


def _mirror_xz(pts, flip_x: bool = False):
    return [(-x if flip_x else x, z) for (x, z) in pts]


def _taper_radii(n: int, r_start: float, r_end: float, bulge: float = 0.0):
    if n <= 1:
        return [r_start]
    out = []
    for i in range(n):
        t = i / (n - 1)
        r = r_start + (r_end - r_start) * t + math.sin(t * math.pi) * bulge
        out.append(max(0.002, r))
    return out


def _subdivide_polyline(pts_xz, max_step: float = 0.032):
    if len(pts_xz) < 2:
        return list(pts_xz)
    out = [pts_xz[0]]
    for i in range(len(pts_xz) - 1):
        p0, p1 = pts_xz[i], pts_xz[i + 1]
        dist = math.hypot(p1[0] - p0[0], p1[1] - p0[1])
        steps = max(1, int(math.ceil(dist / max_step)))
        for s in range(1, steps + 1):
            t = s / steps
            out.append((p0[0] + (p1[0] - p0[0]) * t, p0[1] + (p1[1] - p0[1]) * t))
    return out


def _poly_bbox(pts_2d):
    xs = [p[0] for p in pts_2d]
    zs = [p[1] for p in pts_2d]
    return (min(xs), max(xs), min(zs), max(zs))


def _objs_xz_bbox(objs):
    bpy.context.view_layer.update()
    xs, zs = [], []
    for o in objs:
        if o is None or o.type != "MESH":
            continue
        mw = o.matrix_world
        for c in o.bound_box:
            wc = mw @ Vector(c)
            xs.append(wc.x)
            zs.append(wc.z)
    if not xs:
        return (-0.5, 0.5, -0.5, 0.5)
    return (min(xs), max(xs), min(zs), max(zs))


def _poly_radial_s(x: float, z: float, poly_2d, center=(0.0, 0.0)) -> float:
    """Exact radial fraction s (0 at center, 1.0 on poly_2d edge) for convex & star-shaped contours."""
    cx, cz = center
    dx, dz = x - cx, z - cz
    if abs(dx) < 1e-7 and abs(dz) < 1e-7:
        return 0.0

    best_t = None
    n = len(poly_2d)
    for i in range(n):
        ax, az = poly_2d[i][0] - cx, poly_2d[i][1] - cz
        bx, bz = poly_2d[(i + 1) % n][0] - cx, poly_2d[(i + 1) % n][1] - cz
        ex, ez = bx - ax, bz - az
        denom = dx * ez - dz * ex
        if abs(denom) < 1e-9:
            continue
        t = (ax * ez - az * ex) / denom
        u = (ax * dz - az * dx) / denom
        if t > 1e-7 and -1e-5 <= u <= 1.0 + 1e-5:
            if best_t is None or t < best_t:
                best_t = t
    if best_t is None or best_t <= 1e-6:
        return 1.0
    return max(0.0, min(1.35, 1.0 / best_t))


def _eval_piecewise_y(s: float, profile_sy):
    """Interpolate Y from sorted list of (scale, y) pairs starting at table/culet scale."""
    pts = sorted(profile_sy, key=lambda kv: kv[0])
    if s <= pts[0][0]:
        return pts[0][1]
    for i in range(len(pts) - 1):
        s0, y0 = pts[i]
        s1, y1 = pts[i + 1]
        if s <= s1:
            t = (s - s0) / max(s1 - s0, 1e-6)
            return y0 + (y1 - y0) * t
    return pts[-1][1]


def _make_crown_profile(depth_front, table_scale, crown_mid_scale, crown_mid_y, girdle_thick, step_tiers=0):
    if step_tiers > 0:
        prof = []
        for k in range(step_tiers, 0, -1):
            f = k / step_tiers
            sc = table_scale + (1.0 - table_scale) * (1.0 - f ** 0.9)
            yy = -depth_front * (0.28 + 0.72 * f)
            prof.append((sc, yy))
        prof.append((1.0, -girdle_thick * 0.5))
        return prof
    return [
        (table_scale, -depth_front),
        (crown_mid_scale, -depth_front * crown_mid_y),
        (1.0, -girdle_thick * 0.5),
    ]


def _make_pavilion_profile(depth_back, pav_mid_scale, pav_mid_y, culet_scale, girdle_thick, step_tiers=0):
    if step_tiers > 0:
        prof = [(1.0, girdle_thick * 0.5)]
        for k in range(1, step_tiers + 1):
            f = k / step_tiers
            sc = max(culet_scale, 1.0 - (1.0 - culet_scale) * (f ** 1.05))
            yy = depth_back * (0.22 + 0.78 * f)
            prof.append((sc, yy))
        return prof
    return [
        (1.0, girdle_thick * 0.5),
        (pav_mid_scale, depth_back * pav_mid_y),
        (culet_scale, depth_back),
    ]


def _sample_crown_polyline(pts_xz, poly_2d, profile_sy, lift=0.010, max_step=0.032, center=(0.0, 0.0)):
    sub = _subdivide_polyline(pts_xz, max_step=max_step)
    out = []
    for (x, z) in sub:
        s = _poly_radial_s(x, z, poly_2d, center=center)
        y = _eval_piecewise_y(s, profile_sy) - lift
        out.append((x, y, z))
    return out


def _sample_pavilion_polyline(pts_xz, poly_2d, profile_sy, lift=0.010, max_step=0.035, center=(0.0, 0.0)):
    sub = _subdivide_polyline(pts_xz, max_step=max_step)
    out = []
    for (x, z) in sub:
        s = _poly_radial_s(x, z, poly_2d, center=center)
        y = _eval_piecewise_y(s, profile_sy) + lift
        out.append((x, y, z))
    return out


def _make_conformal_plate(
    name: str,
    poly_xz,
    y_front_fn,
    thickness: float = 0.010,
    mat=None,
    bevel_w: float = 0.002,
    flat_shade: bool = True,
    uv_bbox=None,
    facing: str = "front",
):
    """Thin faceted inlay/rune plate conforming cleanly to a crown or pavilion height function."""
    bm = bmesh.new()
    pts = _dedupe_poly(poly_xz)
    n = len(pts)
    cx = sum(p[0] for p in pts) / n
    cz = sum(p[1] for p in pts) / n
    sign = 1.0 if facing == "front" else -1.0

    front_ring = []
    back_ring = []
    for (x, z) in pts:
        yf = y_front_fn(x, z)
        front_ring.append(bm.verts.new((x, yf, z)))
        back_ring.append(bm.verts.new((x, yf + sign * thickness, z)))

    cf_y = y_front_fn(cx, cz)
    cf = bm.verts.new((cx, cf_y, cz))
    cb = bm.verts.new((cx, cf_y + sign * thickness, cz))

    for i in range(n):
        j = (i + 1) % n
        if facing == "front":
            bm.faces.new((cf, front_ring[j], front_ring[i]))
            bm.faces.new((cb, back_ring[i], back_ring[j]))
            bm.faces.new((front_ring[i], front_ring[j], back_ring[j], back_ring[i]))
        else:
            bm.faces.new((cf, front_ring[i], front_ring[j]))
            bm.faces.new((cb, back_ring[j], back_ring[i]))
            bm.faces.new((front_ring[j], front_ring[i], back_ring[i], back_ring[j]))

    obj = P._finalize_bmesh(name, bm, mat=mat, flat_shade=flat_shade)
    if bevel_w > 0:
        P.apply_bevel(obj, width=bevel_w, segments=1, angle_limit_deg=28.0)
    P.assign_front_planar_uv(obj, pad=0.03, fit_square=True, bbox_override=uv_bbox)
    return obj


# =============================================================================
# MATERIAL HELPERS (STRICT DIELECTRIC ON GEMS, SHARED TRIM ON METALS)
# =============================================================================

def _make_sapphire_mat(
    mat_name: str,
    pbr: dict,
    emission_strength: float = 1.0,
    roughness: float = 0.08,
    coat_weight: float = 0.92,
    bump_strength: float = 0.65,
    use_metallic_map: bool = True,
    use_emissive_map: bool = True,
):
    return P.make_blender_pbr_mat(
        name=mat_name,
        albedo_path=pbr["albedo"],
        normal_path=pbr["normal"],
        metallic_path=pbr["metallic"] if use_metallic_map else None,
        emissive_path=pbr["emissive"] if use_emissive_map else None,
        metallic=0.0,  # STRICT dielectric sapphire
        roughness=roughness,
        ior=SAPPHIRE_IOR,
        coat_weight=coat_weight,
        bump_strength=bump_strength,
        emission_strength=emission_strength,
    )


def _sapphire_mat_spec(
    mat_name: str,
    pbr: dict,
    emission_color=(0.85, 0.94, 1.0),
    smoothness: float = 0.94,
    bump_scale: float = 0.95,
    clear_coat_mask: float = 0.88,
    use_metallic_map: bool = True,
    use_emissive_map: bool = True,
):
    return P.register_unity_mat_spec(
        mat_name=mat_name,
        kind="Gems",
        albedo_guid=pbr["albedo_guid"],
        normal_guid=pbr["normal_guid"],
        metallic_guid=pbr["metallic_guid"] if use_metallic_map else None,
        emissive_guid=pbr["emissive_guid"] if use_emissive_map else None,
        metallic=0.0,  # STRICT dielectric R=G=B=0
        smoothness=smoothness,
        bump_scale=bump_scale,
        clear_coat_mask=clear_coat_mask,
        emission_color=emission_color if use_emissive_map else (0.0, 0.0, 0.0),
    )


def _trim_mat_spec(trim_info: dict):
    return P.register_unity_mat_spec(
        mat_name=trim_info["mat_name"],
        kind="Gems",
        existing_mat_guid=trim_info["mat_guid"],
    )


# =============================================================================
# SILHOUETTE CONTOURS (EXACTLY MATCHED TO gem_safira_t{1..6}.png BBOXES)
# =============================================================================

def _make_refined_pear_poly():
    """
    Start from P.poly_pear(n=44, rx=0.37, rz=0.50, sharpness=0.84) and normalize
    horizontal width & upper-shoulder fullness to match cropped gem_safira_t2.png
    (aspect x/z = 0.7277, half_x = 0.3638, half_z = 0.5000).
    """
    raw = P.poly_pear(n=44, rx=0.37, rz=0.50, sharpness=0.84)
    # Measured reference half-widths along Z from cropped gem_safira_t2.png
    ref_profile = [
        (-0.50, 0.000),
        (-0.47, 0.146),
        (-0.42, 0.229),
        (-0.36, 0.291),
        (-0.30, 0.327),
        (-0.23, 0.354),
        (-0.12, 0.363),
        (0.00,  0.345),
        (0.12,  0.305),
        (0.23,  0.256),
        (0.30,  0.211),
        (0.36,  0.161),
        (0.42,  0.103),
        (0.47,  0.045),
        (0.50,  0.000),
    ]

    def interp_hw(z_val: float) -> float:
        if z_val <= ref_profile[0][0]:
            return ref_profile[0][1]
        for i in range(len(ref_profile) - 1):
            z0, w0 = ref_profile[i]
            z1, w1 = ref_profile[i + 1]
            if z_val <= z1:
                t = (z_val - z0) / max(z1 - z0, 1e-6)
                return w0 + (w1 - w0) * t
        return ref_profile[-1][1]

    pts = []
    for (x, z) in raw:
        if abs(z) >= 0.499:
            pts.append((0.0, z))
            continue
        target_hw = interp_hw(z)
        # Smooth blend keeps organic pear spline spacing while locking UV outline 1:1
        nx = math.copysign(target_hw, x) if abs(x) > 1e-5 else 0.0
        pts.append((nx, z))
    pts = _dedupe_poly(pts)
    area = 0.5 * sum(
        pts[i][0] * pts[(i + 1) % len(pts)][1] - pts[(i + 1) % len(pts)][0] * pts[i][1]
        for i in range(len(pts))
    )
    if area < 0.0:
        pts.reverse()
    return pts


def _make_obelisk_poly():
    """
    Tall asymmetric pointed obelisk / dagger-prism silhouette matching gem_safira_t4.png
    (aspect x/z = 0.5134, half_x = 0.2567, half_z = 0.5000).
    """
    right_side = [
        (0.000,  0.500),  # crisp top dagger apex
        (0.090,  0.420),
        (0.175,  0.340),  # upper shoulder chamfer
        (0.184,  0.280),
        (0.195,  0.200),
        (0.211,  0.100),
        (0.224,  0.000),  # mid-body subtle waist flare
        (0.242, -0.130),
        (0.256, -0.245),  # widest lower shoulder
        (0.206, -0.300),
        (0.126, -0.380),
        (0.045, -0.460),
    ]
    pts = [right_side[0]]
    for x, z in right_side[1:]:
        pts.append((-x, z))
    pts.append((0.000, -0.500))  # sharp bottom dagger apex
    for x, z in reversed(right_side[1:]):
        pts.append((x, z))
    return _dedupe_poly(pts)


def _make_celestial_star_poly():
    """
    Exact celestial star contour matching gem_safira_t5.png (aspect x/z = 0.9554):
    5 primary star arms aligned to poly_star(5, outer_r=0.50, inner_r=0.25, rot_deg=90)
    plus the smaller 6th bottom diamond finial point tucked neatly at (0, -0.500).
    """
    pts = [
        (0.000,   0.500),  # 12 o'clock primary arm
        (-0.194,  0.270),  # upper-left valley
        (-0.478,  0.164),  # upper-left primary arm
        (-0.334, -0.074),  # left valley
        (-0.348, -0.343),  # lower-left primary arm
        (-0.158, -0.328),  # bottom-left notch
        (0.000,  -0.500),  # bottom diamond finial point (6th lobe in 2D art)
        (0.158,  -0.328),  # bottom-right notch
        (0.348,  -0.343),  # lower-right primary arm
        (0.334,  -0.074),  # right valley
        (0.478,   0.164),  # upper-right primary arm
        (0.194,   0.270),  # upper-right valley
    ]
    return _dedupe_poly(pts)


# =============================================================================
# INDIVIDUAL SAPPHIRE BUILDERS (T1 .. T6)
# =============================================================================

def build_gem_safira_t1(trims: dict, do_qa: bool = True) -> dict:
    """Rough natural hexagonal sapphire prism with frosted craggy base collar & twin side buds."""
    gid = "gem_safira_t1"
    icon = P.UI_GEMS_DIR / f"{gid}.png"
    pbr = P.build_gem_pbr_from_icon(
        gid, icon, size=512,
        emissive_thresh=0.68, emissive_boost=0.80,
        smooth_base=224, smooth_rough=88,
        is_rough_raw=True, normal_strength=4.2,
        saturation=1.18, contrast=1.12, border_pad=0.03,
    )

    mat_name = f"Mat_{gid}"
    frost_name = f"Mat_{gid}_Frost"
    gem_mat = _make_sapphire_mat(
        mat_name, pbr,
        emission_strength=0.65, roughness=0.14,
        coat_weight=0.78, bump_strength=0.92,
    )
    frost_mat = _make_sapphire_mat(
        frost_name, pbr,
        emission_strength=0.0, roughness=0.46,
        coat_weight=0.22, bump_strength=1.25,
        use_metallic_map=False, use_emissive_map=False,
    )

    objs = []
    # Main tall natural hexagonal crystal prism (front flat facet faces -Y)
    main_prism = P.make_crystal_prism(
        f"{gid}_main",
        sides=6, radius=0.304, height=0.685, tip_h=0.275,
        base_taper=0.91, tip_skew=(0.004, -0.006), seed=101,
        mat=gem_mat, loc=(0.0, 0.0, -0.460), rot_deg=(0.0, 0.0, 0.0),
    )
    objs.append(main_prism)

    # Frosted craggy lower base collar hugging the natural sapphire bottom fracture
    collar_main = P.make_rock_matrix(
        f"{gid}_frosted_collar",
        scale_xyz=(0.300, 0.258, 0.205), seed=207, subdivisions=3,
        mat=frost_mat, loc=(0.004, 0.004, -0.300), rot_deg=(4.0, -3.0, 8.0),
    )
    objs.append(collar_main)

    # Secondary small frosted fracture lump tucked on lower-right heel matching 2D silhouette bulge
    collar_heel = P.make_rock_matrix(
        f"{gid}_frosted_heel",
        scale_xyz=(0.145, 0.140, 0.120), seed=219, subdivisions=2,
        mat=frost_mat, loc=(0.130, 0.015, -0.375), rot_deg=(-8.0, 14.0, -18.0),
    )
    objs.append(collar_heel)

    # Tiny twin natural sapphire side crystal buds emerging from the frosted base
    bud_l = P.make_crystal_prism(
        f"{gid}_bud_L",
        sides=6, radius=0.072, height=0.175, tip_h=0.078,
        base_taper=0.95, tip_skew=(-0.008, 0.004), seed=311,
        mat=gem_mat, loc=(-0.215, -0.025, -0.375), rot_deg=(-6.0, -17.0, 22.0),
    )
    bud_r = P.make_crystal_prism(
        f"{gid}_bud_R",
        sides=6, radius=0.068, height=0.160, tip_h=0.072,
        base_taper=0.94, tip_skew=(0.008, -0.005), seed=317,
        mat=gem_mat, loc=(0.220, 0.020, -0.388), rot_deg=(7.0, 15.0, -16.0),
    )
    objs.extend([bud_l, bud_r])

    # Shared front planar UV keeps frosted pale-blue base texture locked to collar & buds
    gem_bbox = _objs_xz_bbox(objs)
    for o in objs:
        P.assign_front_planar_uv(o, pad=0.03, fit_square=True, bbox_override=gem_bbox)

    specs = [
        _sapphire_mat_spec(
            mat_name, pbr,
            emission_color=(0.55, 0.72, 1.0),
            smoothness=0.88, bump_scale=1.18, clear_coat_mask=0.72,
        ),
        _sapphire_mat_spec(
            frost_name, pbr,
            smoothness=0.46, bump_scale=1.40, clear_coat_mask=0.18,
            use_metallic_map=False, use_emissive_map=False,
        ),
    ]
    return P.export_asset_bundle(
        gid, "Gems", objs, specs,
        target_extent=1.0, ref_2d_path=icon,
        qa_out_row=QA_DIR / f"row_{gid}.png",
        qa_tile=260, qa_samples=10, do_qa=do_qa,
    )


def build_gem_safira_t2(trims: dict, do_qa: bool = True) -> dict:
    """Classic pear / teardrop brilliant-cut blue sapphire with sharp crown+pavilion facets."""
    gid = "gem_safira_t2"
    icon = P.UI_GEMS_DIR / f"{gid}.png"
    pbr = P.build_gem_pbr_from_icon(
        gid, icon, size=512,
        emissive_thresh=0.60, emissive_boost=1.42,
        smooth_base=246, smooth_rough=192,
        is_rough_raw=False, normal_strength=3.0,
        saturation=1.16, contrast=1.10, border_pad=0.03,
    )

    mat_name = f"Mat_{gid}"
    gem_mat = _make_sapphire_mat(
        mat_name, pbr,
        emission_strength=1.15, roughness=0.06,
        coat_weight=0.95, bump_strength=0.62,
    )

    pear_poly = _make_refined_pear_poly()
    # Center offset (0, -0.095) places optical table & culet at the widest pear belly
    body = P.make_cut_gem(
        f"{gid}_body",
        pear_poly,
        depth_front=0.165,
        depth_back=0.255,
        table_scale=0.53,
        crown_mid_scale=0.80,
        crown_mid_y=0.56,
        pav_mid_scale=0.66,
        pav_mid_y=0.56,
        girdle_thick=0.042,
        culet_scale=0.045,
        mat=gem_mat,
        flat_shade=True,
        bevel_w=0.0045,
        center_offset=(0.0, -0.095),
    )

    specs = [
        _sapphire_mat_spec(
            mat_name, pbr,
            emission_color=(0.45, 0.78, 1.0),
            smoothness=0.96, bump_scale=0.88, clear_coat_mask=0.92,
        ),
    ]
    return P.export_asset_bundle(
        gid, "Gems", [body], specs,
        target_extent=1.0, ref_2d_path=icon,
        qa_out_row=QA_DIR / f"row_{gid}.png",
        qa_tile=260, qa_samples=10, do_qa=do_qa,
    )


def build_gem_safira_t3(trims: dict, do_qa: bool = True) -> dict:
    """Elongated hexagonal step-cut sapphire (step_tiers=2) + glowing cyan energy core."""
    gid = "gem_safira_t3"
    icon = P.UI_GEMS_DIR / f"{gid}.png"
    pbr = P.build_gem_pbr_from_icon(
        gid, icon, size=512,
        emissive_thresh=0.45, emissive_boost=1.70,
        smooth_base=246, smooth_rough=192,
        is_rough_raw=False, normal_strength=3.4,
        saturation=1.18, contrast=1.12, border_pad=0.03,
    )

    mat_name = f"Mat_{gid}"
    core_mat_name = f"Mat_{gid}_Core"
    caustic_mat_name = f"Mat_{gid}_Caustic"

    gem_mat = _make_sapphire_mat(
        mat_name, pbr,
        emission_strength=1.55, roughness=0.07,
        coat_weight=0.94, bump_strength=0.68,
    )
    core_mat = _make_sapphire_mat(
        core_mat_name, pbr,
        emission_strength=2.35, roughness=0.05,
        coat_weight=0.96, bump_strength=0.45,
    )
    caustic_mat = P.make_blender_pbr_mat(
        name=caustic_mat_name,
        base_color=(0.14, 0.78, 1.0, 1.0),
        emission_color=(0.10, 0.82, 1.0),
        emission_strength=2.65,
        metallic=0.0,  # Pure dielectric luminous crystal refraction accent
        roughness=0.06,
        ior=SAPPHIRE_IOR,
        coat_weight=0.95,
    )

    # rx=0.360, rz=0.500 -> shoulders at (+-0.3118, +-0.250), exact 1:1 match to t3.png (0.3125)
    hex_poly = P.poly_ngon(n=6, rx=0.360, rz=0.500, rot_deg=90.0)
    df, db, gt = 0.185, 0.225, 0.058
    table_sc = 0.56
    crown_prof = _make_crown_profile(df, table_sc, 0.78, 0.55, gt, step_tiers=2)
    pav_prof = _make_pavilion_profile(db, 0.66, 0.55, 0.06, gt, step_tiers=2)

    objs = []
    body = P.make_cut_gem(
        f"{gid}_body",
        hex_poly,
        depth_front=df, depth_back=db,
        table_scale=table_sc,
        girdle_thick=gt,
        culet_scale=0.06,
        mat=gem_mat,
        flat_shade=True,
        bevel_w=0.0055,
        step_tiers=2,
    )
    objs.append(body)
    gem_bbox = _poly_bbox(hex_poly)

    # Front & back inset hexagonal luminous energy-core lens plates (zero transparency artifacts!)
    inner_hex = [(x * 0.50, z * 0.50) for (x, z) in hex_poly]
    objs.append(_make_conformal_plate(
        f"{gid}_core_front",
        inner_hex,
        lambda x, z: -df - 0.006,
        thickness=0.012, mat=core_mat, bevel_w=0.0025,
        flat_shade=True, uv_bbox=gem_bbox, facing="front",
    ))
    objs.append(_make_conformal_plate(
        f"{gid}_core_back",
        inner_hex,
        lambda x, z: db * 0.80 + 0.008,
        thickness=0.014, mat=core_mat, bevel_w=0.0025,
        flat_shade=True, uv_bbox=gem_bbox, facing="back",
    ))

    # Subtle internal cyan caustic lines tracing the inner hexagonal table perimeter & 6 ridge rays
    table_ring_f = [(x * 0.555, -df - 0.001, z * 0.555) for (x, z) in hex_poly]
    objs.append(P.make_curve_tube(
        f"{gid}_caustic_ring_F",
        table_ring_f, radius=0.0042, segs=8, mat=caustic_mat, closed=True, depth_scale=0.85,
    ))
    for i, (vx, vz) in enumerate(hex_poly):
        ray_xz = [(vx * 0.555, vz * 0.555), (vx * 0.764, vz * 0.764), (vx * 0.992, vz * 0.992)]
        ray_f_pts = _sample_crown_polyline(ray_xz, hex_poly, crown_prof, lift=0.002, max_step=0.05)
        n_rf = max(1, len(ray_f_pts) - 1)
        ray_f_radii = [0.0040 + (0.0026 - 0.0040) * (k / n_rf) for k in range(len(ray_f_pts))]
        objs.append(P.make_curve_tube(
            f"{gid}_caustic_ray_F_{i}",
            ray_f_pts,
            radii=ray_f_radii, segs=6, mat=caustic_mat, closed=False, depth_scale=0.80,
        ))
        ray_b_xz = [(vx * 0.985, vz * 0.985), (vx * 0.56, vz * 0.56)]
        ray_b_pts = _sample_pavilion_polyline(ray_b_xz, hex_poly, pav_prof, lift=0.002, max_step=0.05)
        n_rb = max(1, len(ray_b_pts) - 1)
        ray_b_radii = [0.0028 + (0.0038 - 0.0028) * (k / n_rb) for k in range(len(ray_b_pts))]
        objs.append(P.make_curve_tube(
            f"{gid}_caustic_ray_B_{i}",
            ray_b_pts,
            radii=ray_b_radii, segs=6, mat=caustic_mat, closed=False, depth_scale=0.80,
        ))

    specs = [
        _sapphire_mat_spec(
            mat_name, pbr,
            emission_color=(0.35, 0.85, 1.0),
            smoothness=0.95, bump_scale=0.95, clear_coat_mask=0.90,
        ),
        _sapphire_mat_spec(
            core_mat_name, pbr,
            emission_color=(0.20, 0.88, 1.0),
            smoothness=0.97, bump_scale=0.55, clear_coat_mask=0.95,
        ),
        P.register_unity_mat_spec(
            mat_name=caustic_mat_name,
            kind="Gems",
            base_color=(0.14, 0.78, 1.0, 1.0),
            emission_color=(0.18, 0.92, 1.0),
            metallic=0.0,
            smoothness=0.96,
            clear_coat_mask=0.92,
        ),
    ]
    return P.export_asset_bundle(
        gid, "Gems", objs, specs,
        target_extent=1.0, ref_2d_path=icon,
        qa_out_row=QA_DIR / f"row_{gid}.png",
        qa_tile=260, qa_samples=10, do_qa=do_qa,
    )


def build_gem_safira_t4(trims: dict, do_qa: bool = True) -> dict:
    """Tall pointed obelisk/dagger-prism sapphire with sculpted gold+silver armor ribs & glowing rune plate."""
    gid = "gem_safira_t4"
    icon = P.UI_GEMS_DIR / f"{gid}.png"
    pbr = P.build_gem_pbr_from_icon(
        gid, icon, size=512,
        emissive_thresh=0.46, emissive_boost=1.90,
        smooth_base=244, smooth_rough=178,
        is_rough_raw=False, normal_strength=3.6,
        saturation=1.18, contrast=1.12, border_pad=0.03,
    )

    mat_name = f"Mat_{gid}"
    rune_mat_name = f"Mat_{gid}_RunePlate"
    gem_mat = _make_sapphire_mat(
        mat_name, pbr,
        emission_strength=1.45, roughness=0.07,
        coat_weight=0.94, bump_strength=0.72,
    )
    rune_mat = _make_sapphire_mat(
        rune_mat_name, pbr,
        emission_strength=2.25, roughness=0.16,
        coat_weight=0.86, bump_strength=0.58,
    )
    silver_mat = P.make_mat_from_trim(trims["silver"])
    gold_mat = P.make_mat_from_trim(trims["gold"])

    obelisk_poly = _make_obelisk_poly()
    df, db, gt = 0.148, 0.196, 0.056
    table_sc, cms, cmy, pms, pmy, cs = 0.58, 0.80, 0.52, 0.68, 0.56, 0.05
    crown_prof = _make_crown_profile(df, table_sc, cms, cmy, gt)
    pav_prof = _make_pavilion_profile(db, pms, pmy, cs, gt)

    objs = []
    body = P.make_cut_gem(
        f"{gid}_body",
        obelisk_poly,
        depth_front=df, depth_back=db,
        table_scale=table_sc,
        crown_mid_scale=cms, crown_mid_y=cmy,
        pav_mid_scale=pms, pav_mid_y=pmy,
        girdle_thick=gt, culet_scale=cs,
        mat=gem_mat, flat_shade=True, bevel_w=0.005,
    )
    objs.append(body)
    gem_bbox = _poly_bbox(obelisk_poly)

    # Subtle stepped front glowing arcane rune tablet (planar UV maps exact glowing runes!)
    rune_poly = [
        (0.000,   0.335),
        (-0.088,  0.290),
        (-0.106,  0.000),
        (-0.126, -0.220),
        (0.000,  -0.298),
        (0.126,  -0.220),
        (0.106,   0.000),
        (0.088,   0.290),
    ]
    objs.append(_make_conformal_plate(
        f"{gid}_rune_plate_F",
        rune_poly,
        lambda x, z: _eval_piecewise_y(_poly_radial_s(x, z, obelisk_poly), crown_prof) - 0.0055,
        thickness=0.012, mat=rune_mat, bevel_w=0.0022,
        flat_shade=True, uv_bbox=gem_bbox, facing="front",
    ))

    # Matching sleek rear energy tablet for AAA back-view richness
    objs.append(_make_conformal_plate(
        f"{gid}_rune_plate_B",
        [(x * 0.85, z * 0.85) for (x, z) in rune_poly],
        lambda x, z: _eval_piecewise_y(_poly_radial_s(x, z, obelisk_poly), pav_prof) + 0.0055,
        thickness=0.012, mat=rune_mat, bevel_w=0.0022,
        flat_shade=True, uv_bbox=gem_bbox, facing="back",
    ))

    # Outer silver sculpted girdle collar embracing flanks cleanly
    objs.append(P.make_bezel_frame(
        f"{gid}_girdle_silver",
        obelisk_poly, radius=0.010, y_pos=0.0, scale_xz=1.008, minor_seg=8,
        mat=silver_mat, closed=True, depth_scale=1.65,
    ))

    # Double-layered Silver (outer) + Gold (inner) sculpted corner armor ribs wrapping top & bottom bevels
    upper_silver_right = [
        (0.056, 0.438),
        (0.118, 0.390),
        (0.174, 0.336),
        (0.186, 0.235),
        (0.194, 0.120),
        (0.180, 0.045),
        (0.205, -0.010),
    ]
    lower_silver_right = [
        (0.205, -0.032),
        (0.194, -0.095),
        (0.246, -0.238),
        (0.175, -0.332),
        (0.104, -0.405),
        (0.052, -0.452),
    ]
    gold_rib_right = [
        (0.040,  0.422),
        (0.102,  0.374),
        (0.150,  0.324),
        (0.160,  0.220),
        (0.164,  0.110),
        (0.148,  0.032),
        (0.166, -0.022),
        (0.158, -0.088),
        (0.214, -0.232),
        (0.150, -0.320),
        (0.086, -0.390),
        (0.038, -0.434),
    ]

    for sign in (-1.0, 1.0):
        flip = sign < 0
        tag = "L" if flip else "R"

        us_xz = _mirror_xz(upper_silver_right, flip_x=flip)
        ls_xz = _mirror_xz(lower_silver_right, flip_x=flip)
        gr_xz = _mirror_xz(gold_rib_right, flip_x=flip)

        # Front armor ribs (hugging crown slope)
        objs.append(P.make_curve_tube(
            f"{gid}_silver_up_F_{tag}",
            _sample_crown_polyline(us_xz, obelisk_poly, crown_prof, lift=0.013, max_step=0.032),
            radii=_taper_radii(len(_subdivide_polyline(us_xz, 0.032)), 0.0085, 0.0135, bulge=0.004),
            segs=8, mat=silver_mat, closed=False, depth_scale=1.35,
        ))
        objs.append(P.make_curve_tube(
            f"{gid}_silver_lo_F_{tag}",
            _sample_crown_polyline(ls_xz, obelisk_poly, crown_prof, lift=0.013, max_step=0.032),
            radii=_taper_radii(len(_subdivide_polyline(ls_xz, 0.032)), 0.0135, 0.0085, bulge=0.004),
            segs=8, mat=silver_mat, closed=False, depth_scale=1.35,
        ))
        objs.append(P.make_curve_tube(
            f"{gid}_gold_rib_F_{tag}",
            _sample_crown_polyline(gr_xz, obelisk_poly, crown_prof, lift=0.012, max_step=0.030),
            radii=_taper_radii(len(_subdivide_polyline(gr_xz, 0.030)), 0.0065, 0.0065, bulge=0.0055),
            segs=8, mat=gold_mat, closed=False, depth_scale=1.28,
        ))

        # Back armor ribs (mirroring silhouette cleanly on rear pavilion)
        objs.append(P.make_curve_tube(
            f"{gid}_silver_up_B_{tag}",
            _sample_pavilion_polyline(us_xz, obelisk_poly, pav_prof, lift=0.012, max_step=0.038),
            radii=_taper_radii(len(_subdivide_polyline(us_xz, 0.038)), 0.0080, 0.0125, bulge=0.003),
            segs=8, mat=silver_mat, closed=False, depth_scale=1.30,
        ))
        objs.append(P.make_curve_tube(
            f"{gid}_silver_lo_B_{tag}",
            _sample_pavilion_polyline(ls_xz, obelisk_poly, pav_prof, lift=0.012, max_step=0.038),
            radii=_taper_radii(len(_subdivide_polyline(ls_xz, 0.038)), 0.0125, 0.0080, bulge=0.003),
            segs=8, mat=silver_mat, closed=False, depth_scale=1.30,
        ))
        objs.append(P.make_curve_tube(
            f"{gid}_gold_rib_B_{tag}",
            _sample_pavilion_polyline(gr_xz, obelisk_poly, pav_prof, lift=0.010, max_step=0.038),
            radii=_taper_radii(len(_subdivide_polyline(gr_xz, 0.038)), 0.0058, 0.0058, bulge=0.0045),
            segs=8, mat=gold_mat, closed=False, depth_scale=1.22,
        ))

        # Sculpted silver mid-waist armor clasp pinching the sides together
        objs.append(P.make_beveled_box(
            f"{gid}_waist_clasp_{tag}",
            size=(0.042, 0.155, 0.072), bevel=0.008, segs=2, mat=silver_mat,
            loc=(sign * 0.220, 0.008, -0.020), rot_deg=(0.0, sign * -7.0, 0.0),
        ))
        # Gold chevron inlay pip on front face of each waist clasp
        objs.append(P.make_beveled_box(
            f"{gid}_waist_gold_{tag}",
            size=(0.022, 0.028, 0.048), bevel=0.004, segs=1, mat=gold_mat,
            loc=(sign * 0.200, -0.064, -0.020), rot_deg=(0.0, sign * -7.0, 0.0),
        ))

    # Rear vertical silver spine strut + tiny gold collar ring for balanced 360-degree craft
    spine_xz = [(0.0, 0.340), (0.0, 0.180), (0.0, -0.180), (0.0, -0.340)]
    objs.append(P.make_curve_tube(
        f"{gid}_back_spine",
        _sample_pavilion_polyline(spine_xz, obelisk_poly, pav_prof, lift=0.016, max_step=0.06),
        radii=_taper_radii(len(_subdivide_polyline(spine_xz, 0.06)), 0.007, 0.007, bulge=0.004),
        segs=8, mat=silver_mat, closed=False, depth_scale=1.18,
    ))
    objs.append(P.make_torus_ring(
        f"{gid}_back_collar_gold",
        major_r=0.052, minor_r=0.009, major_seg=24, minor_seg=8,
        mat=gold_mat, loc=(0.0, db * 0.86, 0.0),
    ))

    specs = [
        _sapphire_mat_spec(
            mat_name, pbr,
            emission_color=(0.35, 0.86, 1.0),
            smoothness=0.95, bump_scale=0.98, clear_coat_mask=0.90,
        ),
        _sapphire_mat_spec(
            rune_mat_name, pbr,
            emission_color=(0.24, 0.90, 1.0),
            smoothness=0.84, bump_scale=0.72, clear_coat_mask=0.82,
        ),
        _trim_mat_spec(trims["silver"]),
        _trim_mat_spec(trims["gold"]),
    ]
    return P.export_asset_bundle(
        gid, "Gems", objs, specs,
        target_extent=1.0, ref_2d_path=icon,
        qa_out_row=QA_DIR / f"row_{gid}.png",
        qa_tile=260, qa_samples=10, do_qa=do_qa,
    )


def build_gem_safira_t5(trims: dict, do_qa: bool = True) -> dict:
    """5-pointed celestial star sapphire (+ bottom diamond finial) in sculpted silver bezel & cosmic core."""
    gid = "gem_safira_t5"
    icon = P.UI_GEMS_DIR / f"{gid}.png"
    pbr = P.build_gem_pbr_from_icon(
        gid, icon, size=512,
        emissive_thresh=0.40, emissive_boost=1.80,
        smooth_base=246, smooth_rough=194,
        is_rough_raw=False, normal_strength=3.2,
        saturation=1.18, contrast=1.12, border_pad=0.03,
    )

    mat_name = f"Mat_{gid}"
    gem_mat = _make_sapphire_mat(
        mat_name, pbr,
        emission_strength=1.65, roughness=0.07,
        coat_weight=0.95, bump_strength=0.68,
    )
    silver_mat = P.make_mat_from_trim(trims["silver"])

    # Exact star contour combining P.poly_star(5, outer_r=0.50, inner_r=0.25, rot_deg=90)
    # proportions with the 2D art's 6th bottom diamond finial point
    _ = P.poly_star(points=5, outer_r=0.50, inner_r=0.25, rot_deg=90.0)
    star_poly = _make_celestial_star_poly()

    df, db, gt = 0.142, 0.200, 0.050
    table_sc, cms, cmy, pms, pmy, cs = 0.58, 0.82, 0.55, 0.66, 0.56, 0.06
    crown_prof = _make_crown_profile(df, table_sc, cms, cmy, gt)
    pav_prof = _make_pavilion_profile(db, pms, pmy, cs, gt)

    objs = []
    body = P.make_cut_gem(
        f"{gid}_body",
        star_poly,
        depth_front=df, depth_back=db,
        table_scale=table_sc,
        crown_mid_scale=cms, crown_mid_y=cmy,
        pav_mid_scale=pms, pav_mid_y=pmy,
        girdle_thick=gt, culet_scale=cs,
        mat=gem_mat, flat_shade=True, bevel_w=0.0045,
    )
    objs.append(body)

    # Outer sculpted silver raised beveled bezel frame hugging the full star silhouette
    objs.append(P.make_bezel_frame(
        f"{gid}_bezel_outer",
        star_poly, radius=0.013, y_pos=-0.016, scale_xz=1.006, minor_seg=10,
        mat=silver_mat, closed=True, depth_scale=1.42,
    ))
    objs.append(P.make_bezel_frame(
        f"{gid}_bezel_back",
        star_poly, radius=0.011, y_pos=0.024, scale_xz=1.004, minor_seg=8,
        mat=silver_mat, closed=True, depth_scale=1.30,
    ))

    # Raised inner 5-pointed star silver bezel framing the luminous cosmic galaxy core (unobstructed!)
    inner_5star = [
        (0.000,   0.378),
        (-0.142,  0.205),
        (-0.362,  0.128),
        (-0.238, -0.052),
        (-0.268, -0.262),
        (0.000,  -0.212),
        (0.268,  -0.262),
        (0.238,  -0.052),
        (0.362,   0.128),
        (0.142,   0.205),
    ]
    inner_5star_f = _sample_crown_polyline(
        inner_5star + [inner_5star[0]], star_poly, crown_prof, lift=0.012, max_step=0.036,
    )[:-1]
    objs.append(P.make_curve_tube(
        f"{gid}_inner_star_F",
        inner_5star_f, radius=0.0105, segs=10, mat=silver_mat, closed=True, depth_scale=1.32,
    ))
    inner_5star_b = _sample_pavilion_polyline(
        inner_5star + [inner_5star[0]], star_poly, pav_prof, lift=0.010, max_step=0.045,
    )[:-1]
    objs.append(P.make_curve_tube(
        f"{gid}_inner_star_B",
        inner_5star_b, radius=0.0095, segs=8, mat=silver_mat, closed=True, depth_scale=1.22,
    ))

    # Fine silver chevron collar outlining the 6th bottom diamond finial point
    bottom_chev = [(-0.146, -0.308), (-0.078, -0.392), (0.000, -0.468), (0.078, -0.392), (0.146, -0.308)]
    objs.append(P.make_curve_tube(
        f"{gid}_bottom_finial_F",
        _sample_crown_polyline(bottom_chev, star_poly, crown_prof, lift=0.011, max_step=0.028),
        radii=_taper_radii(len(_subdivide_polyline(bottom_chev, 0.028)), 0.0085, 0.0085, bulge=0.003),
        segs=8, mat=silver_mat, closed=False, depth_scale=1.25,
    ))
    bottom_cap = [(-0.118, -0.296), (0.000, -0.228), (0.118, -0.296)]
    objs.append(P.make_curve_tube(
        f"{gid}_bottom_arch_F",
        _sample_crown_polyline(bottom_cap, star_poly, crown_prof, lift=0.011, max_step=0.030),
        radii=_taper_radii(len(_subdivide_polyline(bottom_cap, 0.030)), 0.0075, 0.0075, bulge=0.0025),
        segs=8, mat=silver_mat, closed=False, depth_scale=1.20,
    ))

    # Tapered silver filigree shoulder arcs nested in the 5 primary valleys + outer tip ridge ribs
    primary_tips = [(0.0, 0.500), (-0.478, 0.164), (-0.348, -0.343), (0.348, -0.343), (0.478, 0.164)]
    for i, (tx, tz) in enumerate(primary_tips):
        ix, iz = inner_5star[i * 2]
        rib_xz = [(ix, iz), (tx * 0.96, tz * 0.96)]
        objs.append(P.make_curve_tube(
            f"{gid}_arm_rib_F_{i}",
            _sample_crown_polyline(rib_xz, star_poly, crown_prof, lift=0.009, max_step=0.030),
            radii=_taper_radii(len(_subdivide_polyline(rib_xz, 0.030)), 0.0080, 0.0045),
            segs=8, mat=silver_mat, closed=False, depth_scale=1.20,
        ))
        # Tiny silver bead tip cap on each primary star point
        objs.append(P.make_uv_sphere(
            f"{gid}_tip_cap_{i}",
            radius=0.011, segs=10, rings=8, mat=silver_mat,
            loc=(tx * 0.99, -0.016, tz * 0.99),
        ))

    # Rear pavilion gallery ribs converging to sculpted hexagonal rosette
    valley_indices = [1, 3, 5, 7, 9, 11]
    for k, vi in enumerate(valley_indices):
        vx, vz = star_poly[vi]
        back_rib_xz = [(vx * 0.98, vz * 0.98), (vx * 0.58, vz * 0.58), (vx * 0.25, vz * 0.25)]
        objs.append(P.make_curve_tube(
            f"{gid}_back_rib_{k}",
            _sample_pavilion_polyline(back_rib_xz, star_poly, pav_prof, lift=0.010, max_step=0.045),
            radii=_taper_radii(len(_subdivide_polyline(back_rib_xz, 0.045)), 0.009, 0.0065),
            segs=8, mat=silver_mat, closed=False, depth_scale=1.20,
        ))
    objs.append(P.make_torus_ring(
        f"{gid}_back_rosette",
        major_r=0.088, minor_r=0.012, major_seg=32, minor_seg=10,
        mat=silver_mat, loc=(0.0, db * 0.86, 0.0),
    ))

    specs = [
        _sapphire_mat_spec(
            mat_name, pbr,
            emission_color=(0.30, 0.86, 1.0),
            smoothness=0.96, bump_scale=0.92, clear_coat_mask=0.92,
        ),
        _trim_mat_spec(trims["silver"]),
    ]
    return P.export_asset_bundle(
        gid, "Gems", objs, specs,
        target_extent=1.0, ref_2d_path=icon,
        qa_out_row=QA_DIR / f"row_{gid}.png",
        qa_tile=260, qa_samples=10, do_qa=do_qa,
    )


def build_gem_safira_t6(trims: dict, do_qa: bool = True) -> dict:
    """
    12-sided celestial medallion sapphire with ornate gold & silver collar rings,
    12 gold bezel beads, 8-pointed star-octagon silver filigree, 8 gold scrollwork loops,
    and thin inner silver halo framing the unobstructed glowing cyan Metatron's cube.
    """
    gid = "gem_safira_t6"
    icon = P.UI_GEMS_DIR / f"{gid}.png"
    pbr = P.build_gem_pbr_from_icon(
        gid, icon, size=512,
        emissive_thresh=0.40, emissive_boost=2.00,
        smooth_base=248, smooth_rough=196,
        is_rough_raw=False, normal_strength=3.3,
        saturation=1.18, contrast=1.12, border_pad=0.03,
    )

    mat_name = f"Mat_{gid}"
    gem_mat = _make_sapphire_mat(
        mat_name, pbr,
        emission_strength=1.80, roughness=0.06,
        coat_weight=0.96, bump_strength=0.66,
    )
    gold_mat = P.make_mat_from_trim(trims["gold"])
    silver_mat = P.make_mat_from_trim(trims["silver"])

    med_poly = P.poly_ngon(n=12, rx=0.468, rz=0.468, rot_deg=15.0)
    df, db, gt = 0.148, 0.222, 0.056
    table_sc, cms, cmy, pms, pmy, cs = 0.56, 0.80, 0.56, 0.66, 0.56, 0.06
    crown_prof = _make_crown_profile(df, table_sc, cms, cmy, gt)
    pav_prof = _make_pavilion_profile(db, pms, pmy, cs, gt)

    objs = []
    body = P.make_cut_gem(
        f"{gid}_body",
        med_poly,
        depth_front=df, depth_back=db,
        table_scale=table_sc,
        crown_mid_scale=cms, crown_mid_y=cmy,
        pav_mid_scale=pms, pav_mid_y=pmy,
        girdle_thick=gt, culet_scale=cs,
        mat=gem_mat, flat_shade=True, bevel_w=0.0045,
    )
    objs.append(body)

    # Ornate outer silver & gold collar rings encasing the medallion
    objs.append(P.make_torus_ring(
        f"{gid}_collar_silver_outer",
        major_r=0.478, minor_r=0.0185, major_seg=48, minor_seg=12,
        mat=silver_mat, loc=(0.0, -0.004, 0.0),
    ))
    objs.append(P.make_torus_ring(
        f"{gid}_collar_gold_mid",
        major_r=0.462, minor_r=0.0125, major_seg=48, minor_seg=10,
        mat=gold_mat, loc=(0.0, -0.025, 0.0),
    ))
    objs.append(P.make_torus_ring(
        f"{gid}_collar_gold_back",
        major_r=0.456, minor_r=0.0135, major_seg=48, minor_seg=10,
        mat=gold_mat, loc=(0.0, 0.026, 0.0),
    ))

    # 12 sculpted gold bezel beads evenly spaced on the 12 facet corners
    for i in range(12):
        ang = math.radians(i * 30.0 + 15.0)
        bx = math.cos(ang) * 0.474
        bz = math.sin(ang) * 0.474
        objs.append(P.make_uv_sphere(
            f"{gid}_bezel_bead_{i}",
            radius=0.0165, segs=12, rings=8, mat=gold_mat,
            loc=(bx, -0.024, bz),
        ))

    # 8-pointed star-octagon silver front filigree frame (4 strong cardinal peaks + 4 diagonal arches)
    star_oct_xz = []
    for k in range(16):
        deg = k * 22.5
        rad = math.radians(deg)
        if k % 4 == 0:
            r = 0.476  # cardinal diamond peak (0, 90, 180, 270 deg)
        elif k % 2 == 0:
            r = 0.456  # diagonal outer peak (45, 135, 225, 315 deg)
        else:
            r = 0.402  # graceful scalloped dip leaving gold bays open
        star_oct_xz.append((math.cos(rad) * r, math.sin(rad) * r))
    star_oct_f = _sample_crown_polyline(
        star_oct_xz + [star_oct_xz[0]], med_poly, crown_prof, lift=0.014, max_step=0.032,
    )[:-1]
    objs.append(P.make_curve_tube(
        f"{gid}_filigree_star_oct_F",
        star_oct_f, radius=0.0105, segs=10, mat=silver_mat, closed=True, depth_scale=1.35,
    ))

    # 8 ornate gold scrollwork loops clustered in pairs inside the 4 diagonal outer bays
    # (matches measured angle peaks at ~22/68, 112/158, 202/248, 292/338 deg; max r <= 0.459 inside silver collar)
    base_scroll_local = [
        (0.402, 0.088),
        (0.428, 0.136),
        (0.418, 0.190),
        (0.382, 0.210),
        (0.354, 0.178),
        (0.366, 0.136),
    ]
    for q_idx, rot_deg in enumerate((0.0, 90.0, 180.0, 270.0)):
        for mirror_flag, tag in ((False, "A"), (True, "B")):
            # Flip around the 45-degree diagonal by swapping (x, z)
            raw_pts = [(z, x) for (x, z) in base_scroll_local] if mirror_flag else list(base_scroll_local)
            sc_xz = _rot_2d(raw_pts, rot_deg)
            sc_f = _sample_crown_polyline(sc_xz, med_poly, crown_prof, lift=0.015, max_step=0.025)
            objs.append(P.make_curve_tube(
                f"{gid}_gold_scroll_{q_idx}_{tag}",
                sc_f,
                radii=_taper_radii(len(sc_f), 0.0085, 0.0055, bulge=0.004),
                segs=8, mat=gold_mat, closed=False, depth_scale=1.30,
            ))

    # Thin front concentric silver inner filigree halo accent seated flush on crown slope
    # r=0.332 keeps the entire central cyan Metatron's cube (r<=0.24) completely unobstructed!
    halo_r = 0.332
    halo_y = _eval_piecewise_y(halo_r / 0.468, crown_prof) - 0.008
    objs.append(P.make_torus_ring(
        f"{gid}_inner_halo_silver",
        major_r=halo_r, minor_r=0.0055, major_seg=48, minor_seg=8,
        mat=silver_mat, loc=(0.0, halo_y, 0.0),
    ))

    # Ornate rear pavilion gallery: 12 radial ribs + double silver/gold back rosette
    for i in range(12):
        ang = math.radians(i * 30.0 + 15.0)
        ca, sa = math.cos(ang), math.sin(ang)
        rib_xz = [(ca * 0.448, sa * 0.448), (ca * 0.285, sa * 0.285), (ca * 0.145, sa * 0.145)]
        rib_mat = gold_mat if i % 2 == 0 else silver_mat
        objs.append(P.make_curve_tube(
            f"{gid}_back_rib_{i}",
            _sample_pavilion_polyline(rib_xz, med_poly, pav_prof, lift=0.010, max_step=0.045),
            radii=_taper_radii(len(_subdivide_polyline(rib_xz, 0.045)), 0.0095, 0.0065),
            segs=8, mat=rib_mat, closed=False, depth_scale=1.22,
        ))
    objs.append(P.make_torus_ring(
        f"{gid}_back_rosette_silver",
        major_r=0.142, minor_r=0.012, major_seg=36, minor_seg=10,
        mat=silver_mat, loc=(0.0, db * 0.80, 0.0),
    ))
    objs.append(P.make_torus_ring(
        f"{gid}_back_rosette_gold",
        major_r=0.082, minor_r=0.010, major_seg=28, minor_seg=8,
        mat=gold_mat, loc=(0.0, db * 0.90, 0.0),
    ))

    specs = [
        _sapphire_mat_spec(
            mat_name, pbr,
            emission_color=(0.28, 0.90, 1.0),
            smoothness=0.97, bump_scale=0.90, clear_coat_mask=0.94,
        ),
        _trim_mat_spec(trims["gold"]),
        _trim_mat_spec(trims["silver"]),
    ]
    return P.export_asset_bundle(
        gid, "Gems", objs, specs,
        target_extent=1.0, ref_2d_path=icon,
        qa_out_row=QA_DIR / f"row_{gid}.png",
        qa_tile=260, qa_samples=10, do_qa=do_qa,
    )


# =============================================================================
# CLI ENTRYPOINT
# =============================================================================

BUILDERS = {
    "gem_safira_t1": build_gem_safira_t1,
    "gem_safira_t2": build_gem_safira_t2,
    "gem_safira_t3": build_gem_safira_t3,
    "gem_safira_t4": build_gem_safira_t4,
    "gem_safira_t5": build_gem_safira_t5,
    "gem_safira_t6": build_gem_safira_t6,
}


def _parse_cli_args():
    argv = sys.argv
    if "--" in argv:
        argv = argv[argv.index("--") + 1:]
    else:
        argv = []

    do_qa = "--no-qa" not in argv
    only = None
    i = 0
    while i < len(argv):
        tok = argv[i]
        if tok == "--only" and i + 1 < len(argv):
            only = {s.strip() for s in argv[i + 1].split(",") if s.strip()}
            i += 2
            continue
        if tok.startswith("--only="):
            only = {s.strip() for s in tok.split("=", 1)[1].split(",") if s.strip()}
        i += 1
    return only, do_qa


def main():
    only, do_qa = _parse_cli_args()
    targets = [gid for gid in GEM_IDS if (only is None or gid in only)]
    if not targets:
        print(f"[build_gems_safira] No matching gem IDs for filter: {only}")
        return

    trims = P.ensure_shared_trim_pbr("Gems")
    QA_DIR.mkdir(parents=True, exist_ok=True)
    row_paths = []

    for gid in targets:
        P.reset_scene()
        res = BUILDERS[gid](trims, do_qa=do_qa)
        print(f"[build_gems_safira] Built {res['id']} -> {res['fbx']} ({res['tris']} tris / {res['verts']} verts)")
        row_p = QA_DIR / f"row_{gid}.png"
        if do_qa and row_p.exists():
            row_paths.append(row_p)

    if do_qa and row_paths:
        # Compose full sheet including any previously rendered rows for this family
        all_rows = [QA_DIR / f"row_{gid}.png" for gid in GEM_IDS if (QA_DIR / f"row_{gid}.png").exists()]
        P.compose_vertical_sheet(all_rows or row_paths, QA_SHEET_PATH)
        print(f"[build_gems_safira] QA sheet composed -> {QA_SHEET_PATH}")


if __name__ == "__main__":
    main()
