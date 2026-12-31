"""
build_gems_esmeralda.py
Blender 4.0.2 -> Unity 6.7 (URP/Lit) AAA builder for all 6 Emerald socketable gems:
  - gem_esmeralda_t1: Rough natural hexagonal beryl prism on dark dielectric rock_matrix (+ 2 side crystals)
  - gem_esmeralda_t2: Classic rectangular emerald step-cut (step_tiers=4)
  - gem_esmeralda_t3: Sharp elongated marquise / navette emerald with crisp ridge facets
  - gem_esmeralda_t4: Diagonal curved S-leaf wind-blade emerald with tapered gold blade rails & S-swirl filaments
  - gem_esmeralda_t5: Diagonal framed marquise cosmic emerald in asymmetric gold leaf-claw bezels + beaded tips
  - gem_esmeralda_t6: Upright side-view brilliant diamond-cut emerald with ornate gold filigree scrollwork & beads

CLI examples:
  env -u PYTHONPATH -u PYTHONHOME /usr/bin/blender --background --python BlenderSource/Scripts/build_gems_esmeralda.py
  env -u PYTHONPATH -u PYTHONHOME /usr/bin/blender --background --python BlenderSource/Scripts/build_gems_esmeralda.py -- --no-qa
  env -u PYTHONPATH -u PYTHONHOME /usr/bin/blender --background --python BlenderSource/Scripts/build_gems_esmeralda.py -- --only gem_esmeralda_t4,gem_esmeralda_t6
"""
import sys
import math
import argparse
from pathlib import Path

import bpy
import bmesh
from mathutils import Vector

SCRIPT_DIR = Path(__file__).resolve().parent
if str(SCRIPT_DIR) not in sys.path:
    sys.path.insert(0, str(SCRIPT_DIR))

import aaa_gem_bp_pipeline as P  # noqa: E402

QA_DIR = Path("/tmp/pe_jb_qa")
SHEET_PATH = QA_DIR / "sheet_esmeralda.png"
ALL_GEM_IDS = [f"gem_esmeralda_t{t}" for t in range(1, 7)]

# Shared geometry dimensions for gem_esmeralda_t6 upright brilliant diamond-cut
T6_RX_GIRDLE = 0.495
T6_RY_RATIO = 0.90
T6_Z_TABLE = 0.345
T6_Z_CROWN_MID = 0.215
T6_Z_GIRDLE_HI = 0.105
T6_Z_GIRDLE_LO = 0.065
T6_Z_PAV_MID = -0.155
T6_Z_CULET = -0.415
T6_S_TABLE = 0.52
T6_S_CROWN_MID = 0.78
T6_S_PAV_MID = 0.54


# =============================================================================
# LOCAL GEOMETRY & UV ALIGNMENT HELPERS
# =============================================================================

def _rot_xz(x: float, z: float, deg_cw: float):
    """Rotate (x, z) clockwise around +Y in Blender right-handed coords (front facing -Y)."""
    rad = math.radians(deg_cw)
    c, s = math.cos(rad), math.sin(rad)
    return (x * c + z * s, -x * s + z * c)


def _rotate_poly_xz(poly, deg_cw: float):
    return [_rot_xz(x, z, deg_cw) for (x, z) in poly]


def _combined_bbox_xz(objs):
    """Compute world-space (x0, x1, z0, z1) bbox across mesh objects for 1:1 icon UV projection."""
    bpy.context.view_layer.update()
    xs, zs = [], []
    for obj in objs:
        if obj is None or obj.type != "MESH":
            continue
        mw = obj.matrix_world
        for corner in obj.bound_box:
            co = mw @ Vector(corner)
            xs.append(co.x)
            zs.append(co.z)
    if not xs:
        return (-0.5, 0.5, -0.5, 0.5)
    return (min(xs), max(xs), min(zs), max(zs))


def _apply_safe_bevel(obj, width: float = 0.0032, segments: int = 1, angle_limit_deg: float = 20.0):
    """Angle-limited bevel with overlap clamping so razor marquise/culet tips never self-intersect."""
    mod = obj.modifiers.new(name="Bevel", type="BEVEL")
    mod.width = width
    mod.segments = segments
    mod.limit_method = "ANGLE"
    mod.angle_limit = math.radians(angle_limit_deg)
    mod.use_clamp_overlap = True
    mod.harden_normals = False
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.modifier_apply(modifier=mod.name)
    return obj


def _make_emerald_materials(gem_id: str, trims: dict, pbr_cfg: dict, mat_cfg: dict, use_gold: bool = False, use_rock: bool = False):
    """Generate dielectric PBR maps from the real 2D icon PNG and build matching Blender & Unity mat specs."""
    icon_path = P.UI_GEMS_DIR / f"{gem_id}.png"
    if not icon_path.exists():
        raise FileNotFoundError(f"Missing emerald reference icon: {icon_path}")

    pbr = P.build_gem_pbr_from_icon(gem_id, icon_path, **pbr_cfg)
    gem_mat_name = f"Mat_Gems_{gem_id}"
    gem_mat = P.make_blender_pbr_mat(
        name=gem_mat_name,
        albedo_path=pbr["albedo"],
        normal_path=pbr["normal"],
        metallic_path=pbr["metallic"],
        emissive_path=pbr["emissive"],
        emission_strength=mat_cfg["bl_emission_strength"],
        metallic=0.0,
        roughness=mat_cfg["bl_roughness"],
        ior=1.57,  # natural emerald beryl refractive index
        transmission=0.0,  # crisp noise-free Cycles CPU QA matching opaque URP/Lit
        coat_weight=mat_cfg["bl_coat_weight"],
        bump_strength=mat_cfg["bl_bump_strength"],
    )

    mat_specs = [
        P.register_unity_mat_spec(
            mat_name=gem_mat_name,
            kind="Gems",
            albedo_guid=pbr["albedo_guid"],
            normal_guid=pbr["normal_guid"],
            metallic_guid=pbr["metallic_guid"],
            emissive_guid=pbr["emissive_guid"],
            base_color=(1.0, 1.0, 1.0, 1.0),
            emission_color=mat_cfg["unity_emission_color"],
            metallic=0.0,  # STRICT dielectric
            smoothness=mat_cfg["unity_smoothness"],
            bump_scale=mat_cfg["unity_bump_scale"],
            clear_coat_mask=mat_cfg["unity_clear_coat"],
        )
    ]

    gold_mat = None
    if use_gold:
        g_info = trims["gold"]
        gold_mat = P.make_mat_from_trim(g_info)
        mat_specs.append(
            P.register_unity_mat_spec(
                mat_name=g_info["mat_name"],
                kind="Gems",
                existing_mat_guid=g_info["mat_guid"],
            )
        )

    rock_mat = None
    if use_rock:
        r_info = trims["rock_matrix"]
        rock_mat = P.make_mat_from_trim(r_info)
        mat_specs.append(
            P.register_unity_mat_spec(
                mat_name=r_info["mat_name"],
                kind="Gems",
                existing_mat_guid=r_info["mat_guid"],
            )
        )

    return icon_path, gem_mat, gold_mat, rock_mat, mat_specs


def _marquise_point(t_rad: float, rx: float, rz: float, curve_s: float, side_sign: float, inset: float = 1.0):
    """Analytical point matching P.poly_marquise, with inset scaled from the S-curve centerline."""
    ct, st = math.cos(t_rad), math.sin(t_rad)
    cx = math.sin(ct * math.pi) * curve_s * rz if abs(curve_s) > 1e-5 else 0.0
    hw = (abs(st) ** 1.35) * rx
    return (cx + side_sign * hw * inset, ct * rz)


def _marquise_crown_y(inset: float, depth_front: float, table_scale: float, crown_mid_scale: float, crown_mid_y: float, girdle_half: float):
    """Exact front (-Y) surface coordinate on a make_cut_gem marquise crown for a given radial inset."""
    if inset <= table_scale:
        return -depth_front
    if inset <= crown_mid_scale:
        f = (inset - table_scale) / max(crown_mid_scale - table_scale, 1e-5)
        return -depth_front * (1.0 - f * (1.0 - crown_mid_y))
    f = (min(1.0, inset) - crown_mid_scale) / max(1.0 - crown_mid_scale, 1e-5)
    return -(depth_front * crown_mid_y * (1.0 - f) + girdle_half * f)


def _taper_radii(n: int, r_end: float, r_mid: float, power: float = 0.72):
    out = []
    for i in range(n):
        f = i / max(n - 1, 1)
        out.append(r_end + (r_mid - r_end) * (math.sin(f * math.pi) ** power))
    return out


def _t6_rx_at_z(z: float) -> float:
    """Piecewise-linear horizontal X radius matching the 16-sided brilliant-cut emerald profile."""
    pts = [
        (T6_Z_TABLE, T6_RX_GIRDLE * T6_S_TABLE),
        (T6_Z_CROWN_MID, T6_RX_GIRDLE * T6_S_CROWN_MID),
        (T6_Z_GIRDLE_HI, T6_RX_GIRDLE),
        (T6_Z_GIRDLE_LO, T6_RX_GIRDLE),
        (T6_Z_PAV_MID, T6_RX_GIRDLE * T6_S_PAV_MID),
        (T6_Z_CULET, 0.0),
    ]
    if z >= pts[0][0]:
        return pts[0][1]
    if z <= pts[-1][0]:
        return pts[-1][1]
    for (z0, r0), (z1, r1) in zip(pts[:-1], pts[1:]):
        if z1 <= z <= z0:
            f = (z - z1) / max(z0 - z1, 1e-6)
            return r1 + f * (r0 - r1)
    return T6_RX_GIRDLE


def _t6_surface_pt(x: float, z: float, side_sign: float, offset: float = 0.005):
    """Project (x, z) onto the front (-1) or back (+1) faceted elliptical envelope of gem_esmeralda_t6."""
    rx = max(_t6_rx_at_z(z), 0.015)
    ry = rx * T6_RY_RATIO
    xn = min(0.955, abs(x) / rx)
    x_clamped = math.copysign(xn * rx, x)
    # 0.985 accounts for the inscribed 16-gon chord offset so filigree seats snugly with zero floating
    y = side_sign * (ry * 0.985 * math.sqrt(max(0.0, 1.0 - xn * xn)) + offset)
    return (x_clamped, y, z)


def _spiral_points_xz(cx: float, cz: float, r_start: float, r_end: float, ang_start_deg: float, ang_sweep_deg: float, steps: int = 20):
    pts = []
    for i in range(steps):
        f = i / max(steps - 1, 1)
        ang = math.radians(ang_start_deg + f * ang_sweep_deg)
        r = r_start + (r_end - r_start) * (f ** 0.92)
        pts.append((cx + math.cos(ang) * r, cz + math.sin(ang) * r))
    return pts


def _build_t6_brilliant_emerald(name: str, mat):
    """Handcrafted 16-sided upright side-view brilliant diamond-cut emerald (flat table, horizontal girdle, inverted pavilion)."""
    bm = bmesh.new()
    segs = 16
    slices = [
        (T6_Z_TABLE, T6_S_TABLE, 0.0),
        (T6_Z_CROWN_MID, T6_S_CROWN_MID, 180.0 / segs),
        (T6_Z_GIRDLE_HI, 1.0, 0.0),
        (T6_Z_GIRDLE_LO, 1.0, 0.0),
        (T6_Z_PAV_MID, T6_S_PAV_MID, 180.0 / segs),
    ]

    rings = []
    for (z_val, sc, rot_deg) in slices:
        rx = T6_RX_GIRDLE * sc
        ry = rx * T6_RY_RATIO
        ring = []
        for i in range(segs):
            a = math.radians(i * (360.0 / segs) + rot_deg)
            ring.append(bm.verts.new((math.cos(a) * rx, math.sin(a) * ry, z_val)))
        rings.append(ring)

    # Flat crown table center fan (tiny +0.002 crown lift keeps crisp facet normals without n-gon artifacts)
    table_center = bm.verts.new((0.0, 0.0, T6_Z_TABLE + 0.002))
    for i in range(segs):
        j = (i + 1) % segs
        bm.faces.new((table_center, rings[0][i], rings[0][j]))

    # Interlocking star/kite crown, horizontal girdle, and kite pavilion facet rings
    for r_idx in range(len(rings) - 1):
        r0 = rings[r_idx]
        r1 = rings[r_idx + 1]
        for i in range(segs):
            j = (i + 1) % segs
            bm.faces.new((r0[i], r0[j], r1[j], r1[i]))

    # Sharp inverted pyramid pavilion converging to culet apex
    culet = bm.verts.new((0.0, 0.0, T6_Z_CULET))
    last_ring = rings[-1]
    for i in range(segs):
        j = (i + 1) % segs
        bm.faces.new((last_ring[i], culet, last_ring[j]))

    obj = P._finalize_bmesh(name, bm, mat=mat, flat_shade=True)
    _apply_safe_bevel(obj, width=0.0032, segments=1, angle_limit_deg=20.0)
    return obj


def _assign_t6_crown_safe_planar_uv(obj, bbox_override, pad: float = 0.03):
    """Front/back planar XZ UV matching gem_esmeralda_t6.png, plus radial sunburst UV on the flat top crown table."""
    mesh = obj.data
    if not mesh.uv_layers:
        mesh.uv_layers.new(name="UVMap")
    uv_layer = mesh.uv_layers.active.data

    x0, x1, z0, z1 = bbox_override
    cx, cz = 0.5 * (x0 + x1), 0.5 * (z0 + z1)
    span = max(x1 - x0, z1 - z0, 1e-5)
    avail = 1.0 - 2.0 * pad

    # Measured luminous starburst center in gem_esmeralda_t6.png cropped canvas space
    star_u, star_v = 0.494, 0.612
    rx_table = max(T6_RX_GIRDLE * T6_S_TABLE, 1e-4)
    ry_table = max(rx_table * T6_RY_RATIO, 1e-4)

    for poly in mesh.polygons:
        is_top_table = poly.normal.z > 0.78
        for li in poly.loop_indices:
            co = mesh.vertices[mesh.loops[li].vertex_index].co
            if is_top_table:
                u = star_u + (co.x / rx_table) * 0.20
                w = star_v + (co.y / ry_table) * 0.20
            else:
                u = 0.5 + ((co.x - cx) / span) * avail
                w = 0.5 + ((co.z - cz) / span) * avail
            uv_layer[li].uv = (max(0.0, min(1.0, u)), max(0.0, min(1.0, w)))


# =============================================================================
# 6 EMERALD TIER BUILDERS
# =============================================================================

def build_gem_esmeralda_t1(trims: dict, do_qa: bool = True, qa_tile: int = 280, qa_samples: int = 12):
    """T1: Rough natural hexagonal emerald beryl prism tilted slightly out of craggy dark rock_matrix (+ 2 side crystals)."""
    gem_id = "gem_esmeralda_t1"
    P.reset_scene()
    icon_path, gem_mat, _, rock_mat, mat_specs = _make_emerald_materials(
        gem_id, trims,
        pbr_cfg=dict(
            emissive_thresh=0.74, emissive_boost=0.55,
            smooth_base=208, smooth_rough=108, is_rough_raw=True,
            normal_strength=3.6, saturation=1.12, contrast=1.08,
        ),
        mat_cfg=dict(
            bl_emission_strength=0.45, bl_roughness=0.38, bl_coat_weight=0.26, bl_bump_strength=0.95,
            unity_emission_color=(0.45, 0.72, 0.55), unity_smoothness=0.62,
            unity_bump_scale=1.15, unity_clear_coat=0.18,
        ),
        use_rock=True,
    )

    # Chunky hexagonal beryl crystal tilted +14.5 deg clockwise (stubby natural basal termination)
    main_prism = P.make_crystal_prism(
        f"{gem_id}_MainPrism", sides=6, radius=0.265, height=0.72, tip_h=0.082,
        base_taper=0.94, tip_skew=(0.015, -0.012), seed=301, mat=gem_mat,
        loc=(-0.06, 0.0, -0.32), rot_deg=(4.0, 14.5, 16.0),
    )
    # 2 small emerald side crystals emerging cleanly from the host rock base
    side_front = P.make_crystal_prism(
        f"{gem_id}_SideCrystal_Front", sides=6, radius=0.072, height=0.22, tip_h=0.038,
        base_taper=0.90, tip_skew=(0.008, -0.006), seed=307, mat=gem_mat,
        loc=(0.095, -0.148, -0.35), rot_deg=(-20.0, 26.0, -18.0),
    )
    side_left = P.make_crystal_prism(
        f"{gem_id}_SideCrystal_Left", sides=6, radius=0.088, height=0.28, tip_h=0.045,
        base_taper=0.92, tip_skew=(-0.006, 0.008), seed=313, mat=gem_mat,
        loc=(-0.205, -0.035, -0.36), rot_deg=(-7.0, -15.0, 24.0),
    )
    # Secondary fused beryl growth prism on the back-right shoulder for 360-degree mineral silhouette
    side_shoulder = P.make_crystal_prism(
        f"{gem_id}_GrowthShoulder", sides=6, radius=0.115, height=0.44, tip_h=0.056,
        base_taper=0.95, tip_skew=(0.010, 0.006), seed=319, mat=gem_mat,
        loc=(0.115, 0.065, -0.27), rot_deg=(6.0, 19.0, -12.0),
    )

    emeralds = [main_prism, side_front, side_left, side_shoulder]

    # Dark craggy strictly-dielectric host rock matrix base cluster
    rocks = [
        P.make_rock_matrix(
            f"{gem_id}_RockCore", scale_xyz=(0.245, 0.215, 0.145), seed=401, subdivisions=3,
            mat=rock_mat, loc=(-0.045, 0.018, -0.345), rot_deg=(6.0, -8.0, 12.0),
        ),
        P.make_rock_matrix(
            f"{gem_id}_RockLeft", scale_xyz=(0.142, 0.148, 0.112), seed=409, subdivisions=2,
            mat=rock_mat, loc=(-0.185, 0.032, -0.375), rot_deg=(-12.0, 18.0, -22.0),
        ),
        P.make_rock_matrix(
            f"{gem_id}_RockRight", scale_xyz=(0.132, 0.142, 0.098), seed=419, subdivisions=2,
            mat=rock_mat, loc=(0.112, -0.028, -0.382), rot_deg=(10.0, -14.0, 30.0),
        ),
    ]

    full_bbox = _combined_bbox_xz(emeralds + rocks)
    for em_obj in emeralds:
        P.assign_front_planar_uv(em_obj, pad=0.03, fit_square=True, bbox_override=full_bbox)

    return P.export_asset_bundle(
        asset_id=gem_id, kind="Gems", mesh_objs=emeralds + rocks, mat_specs=mat_specs,
        target_extent=1.0, ref_2d_path=icon_path, qa_out_row=QA_DIR / f"row_{gem_id}.png",
        qa_tile=qa_tile, qa_samples=qa_samples, do_qa=do_qa,
    )


def build_gem_esmeralda_t2(trims: dict, do_qa: bool = True, qa_tile: int = 280, qa_samples: int = 12):
    """T2: Classic rectangular emerald step-cut with 4 deep crisp terraced step tiers."""
    gem_id = "gem_esmeralda_t2"
    P.reset_scene()
    icon_path, gem_mat, _, _, mat_specs = _make_emerald_materials(
        gem_id, trims,
        pbr_cfg=dict(
            emissive_thresh=0.62, emissive_boost=1.08,
            smooth_base=244, smooth_rough=170, is_rough_raw=False,
            normal_strength=2.9, saturation=1.15, contrast=1.10,
        ),
        mat_cfg=dict(
            bl_emission_strength=0.85, bl_roughness=0.09, bl_coat_weight=0.92, bl_bump_strength=0.58,
            unity_emission_color=(0.75, 1.0, 0.85), unity_smoothness=0.92,
            unity_bump_scale=0.85, unity_clear_coat=0.85,
        ),
    )

    poly = P.poly_chamfer_rect(rx=0.37, rz=0.48, ch=0.09)
    gem = P.make_cut_gem(
        gem_id, poly,
        depth_front=0.19, depth_back=0.27,
        table_scale=0.50, girdle_thick=0.045, culet_scale=0.10,
        step_tiers=4, bevel_w=0.0, flat_shade=True, mat=gem_mat,
    )
    _apply_safe_bevel(gem, width=0.004, segments=1, angle_limit_deg=20.0)
    P.assign_front_planar_uv(gem, pad=0.03, fit_square=True)

    return P.export_asset_bundle(
        asset_id=gem_id, kind="Gems", mesh_objs=[gem], mat_specs=mat_specs,
        target_extent=1.0, ref_2d_path=icon_path, qa_out_row=QA_DIR / f"row_{gem_id}.png",
        qa_tile=qa_tile, qa_samples=qa_samples, do_qa=do_qa,
    )


def build_gem_esmeralda_t3(trims: dict, do_qa: bool = True, qa_tile: int = 280, qa_samples: int = 12):
    """T3: Sharp elongated marquise/navette emerald with crisp ridge crown & pavilion facets."""
    gem_id = "gem_esmeralda_t3"
    P.reset_scene()
    icon_path, gem_mat, _, _, mat_specs = _make_emerald_materials(
        gem_id, trims,
        pbr_cfg=dict(
            emissive_thresh=0.60, emissive_boost=1.32,
            smooth_base=246, smooth_rough=175, is_rough_raw=False,
            normal_strength=3.1, saturation=1.15, contrast=1.12,
        ),
        mat_cfg=dict(
            bl_emission_strength=1.05, bl_roughness=0.08, bl_coat_weight=0.94, bl_bump_strength=0.62,
            unity_emission_color=(0.82, 1.0, 0.92), unity_smoothness=0.94,
            unity_bump_scale=0.90, unity_clear_coat=0.88,
        ),
    )

    # rx=0.248 / rz=0.50 = 0.496 closely matches the real cropped icon aspect (0.504) with sharp pointed tips
    poly = P.poly_marquise(n=40, rx=0.248, rz=0.50)
    gem = P.make_cut_gem(
        gem_id, poly,
        depth_front=0.175, depth_back=0.235,
        table_scale=0.35, crown_mid_scale=0.70, crown_mid_y=0.52,
        pav_mid_scale=0.60, pav_mid_y=0.56,
        girdle_thick=0.034, culet_scale=0.025,
        bevel_w=0.0, flat_shade=True, mat=gem_mat,
    )
    _apply_safe_bevel(gem, width=0.0032, segments=1, angle_limit_deg=20.0)
    P.assign_front_planar_uv(gem, pad=0.03, fit_square=True)

    return P.export_asset_bundle(
        asset_id=gem_id, kind="Gems", mesh_objs=[gem], mat_specs=mat_specs,
        target_extent=1.0, ref_2d_path=icon_path, qa_out_row=QA_DIR / f"row_{gem_id}.png",
        qa_tile=qa_tile, qa_samples=qa_samples, do_qa=do_qa,
    )


def build_gem_esmeralda_t4(trims: dict, do_qa: bool = True, qa_tile: int = 280, qa_samples: int = 12):
    """T4: Diagonal curved S-leaf wind-blade emerald with tapered gold edge ribs & delicate twin S-swirl accents."""
    gem_id = "gem_esmeralda_t4"
    P.reset_scene()
    icon_path, gem_mat, gold_mat, _, mat_specs = _make_emerald_materials(
        gem_id, trims,
        pbr_cfg=dict(
            emissive_thresh=0.52, emissive_boost=1.48,
            smooth_base=246, smooth_rough=172, is_rough_raw=False,
            normal_strength=3.4, saturation=1.14, contrast=1.10,
        ),
        mat_cfg=dict(
            bl_emission_strength=1.25, bl_roughness=0.08, bl_coat_weight=0.95, bl_bump_strength=0.68,
            unity_emission_color=(0.88, 1.0, 0.90), unity_smoothness=0.94,
            unity_bump_scale=0.95, unity_clear_coat=0.90,
        ),
        use_gold=True,
    )

    rx, rz, curve_s = 0.245, 0.52, 0.055
    rot_deg = 44.3  # bottom-left -> top-right diagonal matching gem_esmeralda_t4.png
    depth_f, depth_b = 0.165, 0.215
    table_s, crown_mid_s, crown_mid_y = 0.54, 0.80, 0.54
    pav_mid_s, pav_mid_y, girdle_t = 0.68, 0.56, 0.036

    raw_poly = P.poly_marquise(n=44, rx=rx, rz=rz, curve_s=curve_s)
    poly = _rotate_poly_xz(raw_poly, rot_deg)
    gem = P.make_cut_gem(
        gem_id, poly,
        depth_front=depth_f, depth_back=depth_b,
        table_scale=table_s, crown_mid_scale=crown_mid_s, crown_mid_y=crown_mid_y,
        pav_mid_scale=pav_mid_s, pav_mid_y=pav_mid_y,
        girdle_thick=girdle_t, culet_scale=0.04,
        bevel_w=0.0, flat_shade=True, mat=gem_mat,
    )
    _apply_safe_bevel(gem, width=0.003, segments=1, angle_limit_deg=21.0)

    parts = [gem]
    rail_steps = 30

    # Sleek twin tapered gold blade edge ribs hugging crown shoulder (front -Y & back +Y)
    for face_label, y_sign, base_depth, mid_s, mid_y in (
        ("F", -1.0, depth_f, crown_mid_s, crown_mid_y),
        ("B", 1.0, depth_b, pav_mid_s, pav_mid_y),
    ):
        for side_label, s_sign in (("R", 1.0), ("L", -1.0)):
            pts = []
            radii = []
            for i in range(rail_steps):
                f = i / (rail_steps - 1)
                t_val = (0.04 + f * 0.92) * math.pi
                inset = 0.82
                lx, lz = _marquise_point(t_val, rx, rz, curve_s, s_sign, inset=inset)
                wx, wz = _rot_xz(lx, lz, rot_deg)
                wy_abs = abs(_marquise_crown_y(inset, base_depth, table_s, mid_s, mid_y, girdle_t * 0.5))
                pts.append((wx, y_sign * (wy_abs + 0.003), wz))
                # Subtle diamond-blade flare near shoulder mid-points (matching the painted geometric notches)
                notch = math.exp(-((f - 0.30) / 0.07) ** 2) + math.exp(-((f - 0.70) / 0.07) ** 2)
                env = math.sin(f * math.pi) ** 0.65
                radii.append(0.005 + 0.0085 * env + 0.0045 * notch)
            parts.append(
                P.make_curve_tube(
                    f"{gem_id}_BladeRail_{face_label}_{side_label}", pts,
                    radii=radii, segs=8, mat=gold_mat, closed=False, depth_scale=0.72,
                )
            )

    # Delicate sculpted S-shaped inner wind-swirl gold accent filaments echoing the painted vortex
    for face_label, y_sign, y_surf in (("F", -1.0, -(depth_f + 0.003)), ("B", 1.0, depth_b + 0.002)):
        swirl_primary_local = []
        swirl_secondary_local = []
        n_sw = 34
        for i in range(n_sw):
            f = i / (n_sw - 1)
            s = (f - 0.5) * 2.0  # [-1 .. +1]
            # Sweeping S-spine curling cleanly into upper and lower vortices
            v_pos = s * 0.25
            u_pos = math.sin(s * math.pi * 1.15) * 0.068
            if abs(s) > 0.58:
                tail = (abs(s) - 0.58) / 0.42
                ang = tail * math.pi * 1.25
                sgn = 1.0 if s > 0 else -1.0
                u_pos += sgn * math.cos(ang) * 0.022 * tail
                v_pos -= sgn * math.sin(ang) * 0.018 * tail
            swirl_primary_local.append((u_pos, v_pos))
            swirl_secondary_local.append((-u_pos * 0.72, v_pos * 0.78))

        pts_p = [(_rot_xz(u, v, rot_deg)[0], y_surf, _rot_xz(u, v, rot_deg)[1]) for (u, v) in swirl_primary_local]
        pts_s = [(_rot_xz(u, v, rot_deg)[0], y_surf + y_sign * 0.001, _rot_xz(u, v, rot_deg)[1]) for (u, v) in swirl_secondary_local]
        parts.append(
            P.make_curve_tube(
                f"{gem_id}_SwirlGoldMain_{face_label}", pts_p,
                radii=_taper_radii(n_sw, 0.0035, 0.0085, power=0.80),
                segs=8, mat=gold_mat, closed=False, depth_scale=0.52,
            )
        )
        parts.append(
            P.make_curve_tube(
                f"{gem_id}_SwirlGoldSub_{face_label}", pts_s,
                radii=_taper_radii(n_sw, 0.003, 0.0062, power=0.85),
                segs=8, mat=gold_mat, closed=False, depth_scale=0.48,
            )
        )

    # Project emerald UV across the combined rotated silhouette so the painted vortex & rails align 1:1
    full_bbox = _combined_bbox_xz(parts)
    P.assign_front_planar_uv(gem, pad=0.03, fit_square=True, bbox_override=full_bbox)

    return P.export_asset_bundle(
        asset_id=gem_id, kind="Gems", mesh_objs=parts, mat_specs=mat_specs,
        target_extent=1.0, ref_2d_path=icon_path, qa_out_row=QA_DIR / f"row_{gem_id}.png",
        qa_tile=qa_tile, qa_samples=qa_samples, do_qa=do_qa,
    )


def build_gem_esmeralda_t5(trims: dict, do_qa: bool = True, qa_tile: int = 280, qa_samples: int = 12):
    """T5: Diagonal framed marquise cosmic emerald cradled inside asymmetric sculpted gold leaf-claw bezels + beaded tips."""
    gem_id = "gem_esmeralda_t5"
    P.reset_scene()
    icon_path, gem_mat, gold_mat, _, mat_specs = _make_emerald_materials(
        gem_id, trims,
        pbr_cfg=dict(
            emissive_thresh=0.42, emissive_boost=1.85,
            smooth_base=248, smooth_rough=178, is_rough_raw=False,
            normal_strength=3.2, saturation=1.18, contrast=1.12,
        ),
        mat_cfg=dict(
            bl_emission_strength=1.55, bl_roughness=0.07, bl_coat_weight=0.96, bl_bump_strength=0.65,
            unity_emission_color=(0.95, 1.08, 0.96), unity_smoothness=0.95,
            unity_bump_scale=0.92, unity_clear_coat=0.92,
        ),
        use_gold=True,
    )

    rx, rz, curve_s = 0.295, 0.51, 0.035
    rot_deg = -43.0  # top-left -> bottom-right diagonal matching gem_esmeralda_t5.png
    depth_f, depth_b = 0.17, 0.23
    table_s, crown_mid_s, crown_mid_y = 0.52, 0.80, 0.52
    pav_mid_s, pav_mid_y, girdle_t = 0.68, 0.56, 0.042

    raw_poly = P.poly_marquise(n=44, rx=rx, rz=rz, curve_s=curve_s)
    poly = _rotate_poly_xz(raw_poly, rot_deg)
    gem = P.make_cut_gem(
        gem_id, poly,
        depth_front=depth_f, depth_back=depth_b,
        table_scale=table_s, crown_mid_scale=crown_mid_s, crown_mid_y=crown_mid_y,
        pav_mid_scale=pav_mid_s, pav_mid_y=pav_mid_y,
        girdle_thick=girdle_t, culet_scale=0.04,
        bevel_w=0.0, flat_shade=True, mat=gem_mat,
    )
    _apply_safe_bevel(gem, width=0.0032, segments=1, angle_limit_deg=21.0)

    parts = [gem]
    # Asymmetric gold leaf-claw bezel cuffs hugging top-right (+u) and bottom-left (-u), leaving crystal tips bare
    cuffs = [
        ("TopRight", 1.0, 0.14 * math.pi, 0.88 * math.pi),
        ("BotLeft", -1.0, 0.12 * math.pi, 0.86 * math.pi),
    ]
    arc_steps = 28

    for cname, s_sign, t0, t1 in cuffs:
        cuff_pts = []
        cuff_radii = []
        lip_f_pts = []
        lip_b_pts = []
        lip_radii = []
        for i in range(arc_steps):
            f = i / (arc_steps - 1)
            t_val = t0 + f * (t1 - t0)
            env = math.sin(f * math.pi) ** 0.58

            # Outer sculpted wrap-around girdle bezel collar
            lx, lz = _marquise_point(t_val, rx, rz, curve_s, s_sign, inset=1.015)
            wx, wz = _rot_xz(lx, lz, rot_deg)
            cuff_pts.append((wx, 0.0, wz))
            cuff_radii.append(0.014 + 0.022 * env)

            # Raised front & back inner lip rails (leaving central spiral galaxy completely unobstructed)
            ix, iz = _marquise_point(t_val, rx, rz, curve_s, s_sign, inset=0.885)
            iwx, iwz = _rot_xz(ix, iz, rot_deg)
            yf = _marquise_crown_y(0.885, depth_f, table_s, crown_mid_s, crown_mid_y, girdle_t * 0.5)
            yb = -_marquise_crown_y(0.885, depth_b, table_s, pav_mid_s, pav_mid_y, girdle_t * 0.5)
            lip_f_pts.append((iwx, yf - 0.010, iwz))
            lip_b_pts.append((iwx, yb + 0.010, iwz))
            lip_radii.append(0.0085 + 0.0095 * env)

        parts.append(
            P.make_curve_tube(
                f"{gem_id}_BezelCuff_{cname}", cuff_pts,
                radii=cuff_radii, segs=10, mat=gold_mat, closed=False, depth_scale=2.55,
            )
        )
        parts.append(
            P.make_curve_tube(
                f"{gem_id}_BezelLipF_{cname}", lip_f_pts,
                radii=lip_radii, segs=8, mat=gold_mat, closed=False, depth_scale=0.90,
            )
        )
        parts.append(
            P.make_curve_tube(
                f"{gem_id}_BezelLipB_{cname}", lip_b_pts,
                radii=lip_radii, segs=8, mat=gold_mat, closed=False, depth_scale=0.90,
            )
        )

        # Tiny sculpted gold beaded claw tips anchoring both ends of each leaf bezel
        for end_label, end_pt in (("A", cuff_pts[0]), ("B", cuff_pts[-1])):
            parts.append(
                P.make_uv_sphere(
                    f"{gem_id}_ClawBead_{cname}_{end_label}", radius=0.019, segs=12, rings=8,
                    mat=gold_mat, loc=end_pt, flat_shade=False, scale=(1.0, 1.35, 1.0),
                )
            )
        # Three delicate engraved circuit-node beads along the bezel front ridge
        for node_idx, f_node in enumerate((0.28, 0.50, 0.72)):
            idx = int(round(f_node * (arc_steps - 1)))
            px, py, pz = lip_f_pts[idx]
            parts.append(
                P.make_uv_sphere(
                    f"{gem_id}_CircuitBead_{cname}_{node_idx}", radius=0.0115, segs=10, rings=6,
                    mat=gold_mat, loc=(px, py - 0.008, pz), flat_shade=False,
                )
            )

    full_bbox = _combined_bbox_xz(parts)
    P.assign_front_planar_uv(gem, pad=0.03, fit_square=True, bbox_override=full_bbox)

    return P.export_asset_bundle(
        asset_id=gem_id, kind="Gems", mesh_objs=parts, mat_specs=mat_specs,
        target_extent=1.0, ref_2d_path=icon_path, qa_out_row=QA_DIR / f"row_{gem_id}.png",
        qa_tile=qa_tile, qa_samples=qa_samples, do_qa=do_qa,
    )


def build_gem_esmeralda_t6(trims: dict, do_qa: bool = True, qa_tile: int = 280, qa_samples: int = 12):
    """T6: Upright side-view brilliant diamond-cut emerald adorned with ornate gold filigree lacework & milgrain beads."""
    gem_id = "gem_esmeralda_t6"
    P.reset_scene()
    icon_path, gem_mat, gold_mat, _, mat_specs = _make_emerald_materials(
        gem_id, trims,
        pbr_cfg=dict(
            emissive_thresh=0.40, emissive_boost=2.10,
            smooth_base=250, smooth_rough=180, is_rough_raw=False,
            normal_strength=3.3, saturation=1.18, contrast=1.12,
        ),
        mat_cfg=dict(
            bl_emission_strength=1.75, bl_roughness=0.06, bl_coat_weight=0.98, bl_bump_strength=0.65,
            unity_emission_color=(0.98, 1.15, 0.92), unity_smoothness=0.96,
            unity_bump_scale=0.95, unity_clear_coat=0.95,
        ),
        use_gold=True,
    )

    gem = _build_t6_brilliant_emerald(gem_id, mat=gem_mat)
    parts = [gem]

    def add_surface_tube(label: str, xz_pts, r_end: float, r_mid: float, side_sign: float, offset: float = 0.005, segs: int = 8, depth_scale: float = 0.85):
        pts_3d = [_t6_surface_pt(x, z, side_sign, offset=offset) for (x, z) in xz_pts]
        radii = _taper_radii(len(pts_3d), r_end, r_mid, power=0.68)
        parts.append(
            P.make_curve_tube(label, pts_3d, radii=radii, segs=segs, mat=gold_mat, closed=False, depth_scale=depth_scale)
        )

    def add_surface_bead(label: str, x: float, z: float, side_sign: float, radius: float = 0.013, offset: float = 0.007):
        loc = _t6_surface_pt(x, z, side_sign, offset=offset)
        parts.append(
            P.make_uv_sphere(label, radius=radius, segs=10, rings=6, mat=gold_mat, loc=loc, flat_shade=False)
        )

    # Ornate symmetrical gold filigree lacework wings on BOTH Front (-Y) and Back (+Y)
    for face_label, y_sign in (("F", -1.0), ("B", 1.0)):
        for side_label, sx in (("R", 1.0), ("L", -1.0)):
            tag = f"{gem_id}_Filigree_{face_label}_{side_label}"

            # 1) Lower pavilion chevron V-edge spine (leaves emerald girdle points & culet exposed)
            pav_spine = []
            for i in range(18):
                f = i / 17.0
                z = 0.025 + f * (-0.335 - 0.025)
                x = sx * (_t6_rx_at_z(z) * 0.90)
                pav_spine.append((x, z))
            add_surface_tube(f"{tag}_PavSpine", pav_spine, r_end=0.0065, r_mid=0.0135, side_sign=y_sign, offset=0.006)

            # 2) Upper pavilion spiral scroll volute curling inside the V-chevron
            pav_scroll_hi = _spiral_points_xz(
                cx=sx * 0.255, cz=-0.040, r_start=0.072, r_end=0.014,
                ang_start_deg=(95.0 if sx > 0 else 85.0),
                ang_sweep_deg=(-315.0 if sx > 0 else 315.0),
                steps=18,
            )
            add_surface_tube(f"{tag}_PavScrollHi", pav_scroll_hi, r_end=0.0045, r_mid=0.0105, side_sign=y_sign, offset=0.006)

            # 3) Lower pavilion nested scroll curl echoing baroque lacework toward the culet shoulder
            pav_scroll_lo = _spiral_points_xz(
                cx=sx * 0.165, cz=-0.185, r_start=0.056, r_end=0.012,
                ang_start_deg=(50.0 if sx > 0 else 130.0),
                ang_sweep_deg=(-295.0 if sx > 0 else 295.0),
                steps=16,
            )
            add_surface_tube(f"{tag}_PavScrollLo", pav_scroll_lo, r_end=0.004, r_mid=0.009, side_sign=y_sign, offset=0.006)

            # 4) Upper crown bezel filigree frame rib (wide central crown table left wide open!)
            crown_rib = []
            for i in range(16):
                f = i / 15.0
                z = 0.338 + f * (0.155 - 0.338)
                x = sx * (_t6_rx_at_z(z) * (0.64 + 0.24 * math.sin(f * math.pi * 0.72)))
                crown_rib.append((x, z))
            add_surface_tube(f"{tag}_CrownRib", crown_rib, r_end=0.006, r_mid=0.013, side_sign=y_sign, offset=0.006)

            # 5) Upper crown swirling arabesque tendril nested cleanly inside the shoulder rib
            crown_scroll = _spiral_points_xz(
                cx=sx * 0.242, cz=0.238, r_start=0.056, r_end=0.012,
                ang_start_deg=(-25.0 if sx > 0 else 205.0),
                ang_sweep_deg=(305.0 if sx > 0 else -305.0),
                steps=16,
            )
            add_surface_tube(f"{tag}_CrownScroll", crown_scroll, r_end=0.004, r_mid=0.0095, side_sign=y_sign, offset=0.006)

            # 6) Milgrain filigree beads accenting chevron V-edges, scroll crests & crown shoulders
            bead_coords = [
                (sx * _t6_rx_at_z(0.020) * 0.90, 0.020, 0.0135),
                (sx * _t6_rx_at_z(-0.110) * 0.90, -0.110, 0.0145),
                (sx * _t6_rx_at_z(-0.235) * 0.90, -0.235, 0.0135),
                (sx * _t6_rx_at_z(-0.330) * 0.89, -0.330, 0.0120),
                (sx * 0.255, -0.040, 0.0110),
                (sx * 0.165, -0.185, 0.0105),
                (sx * 0.155, 0.332, 0.0130),
                (sx * 0.305, 0.248, 0.0135),
                (sx * 0.242, 0.238, 0.0105),
            ]
            for b_idx, (bx, bz, br) in enumerate(bead_coords):
                add_surface_bead(f"{tag}_Bead_{b_idx}", bx, bz, side_sign=y_sign, radius=br, offset=0.007)

    # Subtle curved horizontal gold girdle clasps linking front/back filigree wings on each waist flank
    for side_label, sx in (("R", 1.0), ("L", -1.0)):
        clasp_pts = []
        rx_g = T6_RX_GIRDLE
        ry_g = rx_g * T6_RY_RATIO
        for i in range(13):
            f = i / 12.0
            ang = math.radians(-38.0 + f * 76.0)
            cx = sx * math.cos(ang) * (rx_g * 1.01)
            cy = math.sin(ang) * (ry_g * 1.01)
            clasp_pts.append((cx, cy, 0.085))
        parts.append(
            P.make_curve_tube(
                f"{gem_id}_GirdleClasp_{side_label}", clasp_pts,
                radii=_taper_radii(len(clasp_pts), 0.006, 0.0115, power=0.72),
                segs=8, mat=gold_mat, closed=False, depth_scale=1.15,
            )
        )

    full_bbox = _combined_bbox_xz(parts)
    _assign_t6_crown_safe_planar_uv(gem, bbox_override=full_bbox, pad=0.03)

    return P.export_asset_bundle(
        asset_id=gem_id, kind="Gems", mesh_objs=parts, mat_specs=mat_specs,
        target_extent=1.0, ref_2d_path=icon_path, qa_out_row=QA_DIR / f"row_{gem_id}.png",
        qa_tile=qa_tile, qa_samples=qa_samples, do_qa=do_qa,
    )


BUILDERS = {
    "gem_esmeralda_t1": build_gem_esmeralda_t1,
    "gem_esmeralda_t2": build_gem_esmeralda_t2,
    "gem_esmeralda_t3": build_gem_esmeralda_t3,
    "gem_esmeralda_t4": build_gem_esmeralda_t4,
    "gem_esmeralda_t5": build_gem_esmeralda_t5,
    "gem_esmeralda_t6": build_gem_esmeralda_t6,
}


def _parse_args():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    parser = argparse.ArgumentParser(description="Build AAA Emerald gem FBX/PBR/Unity bundles.")
    parser.add_argument("--no-qa", action="store_true", help="Skip Cycles CPU multi-view QA renders.")
    parser.add_argument("--only", type=str, default="", help="Comma-separated gem IDs (or t1..t6 aliases).")
    parser.add_argument("--qa-tile", type=int, default=280, help="QA render tile size in pixels.")
    parser.add_argument("--qa-samples", type=int, default=12, help="Cycles CPU QA samples per view.")
    return parser.parse_args(argv)


def _resolve_targets(only_arg: str):
    if not only_arg.strip():
        return list(ALL_GEM_IDS)
    targets = []
    for raw in only_arg.split(","):
        tok = raw.strip().lower()
        if not tok:
            continue
        if tok in BUILDERS:
            targets.append(tok)
        elif tok in ("t1", "t2", "t3", "t4", "t5", "t6"):
            targets.append(f"gem_esmeralda_{tok}")
        else:
            raise ValueError(f"Unknown emerald gem id in --only: {raw!r} (expected gem_esmeralda_t1..t6)")
    return targets


def main():
    args = _parse_args()
    targets = _resolve_targets(args.only)
    do_qa = not args.no_qa

    trims = P.ensure_shared_trim_pbr("Gems")
    QA_DIR.mkdir(parents=True, exist_ok=True)

    results = []
    row_paths = []
    for gem_id in targets:
        res = BUILDERS[gem_id](trims, do_qa=do_qa, qa_tile=args.qa_tile, qa_samples=args.qa_samples)
        results.append(res)
        row_paths.append(QA_DIR / f"row_{gem_id}.png")

    if do_qa and row_paths:
        P.compose_vertical_sheet(row_paths, SHEET_PATH)
        print(f"[AAA_QA] Composed contact sheet: {SHEET_PATH}")

    print(f"[AAA_DONE] Built {len(results)}/{len(ALL_GEM_IDS)} Emerald gems.")


if __name__ == "__main__":
    main()
