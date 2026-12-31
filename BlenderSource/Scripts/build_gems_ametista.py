"""
build_gems_ametista.py
Blender 4.0.2 AAA asset builder for all 6 Amethyst (Ametista) socketable gems:
  - gem_ametista_t1 : Natural multi-point amethyst crystal cluster on smoky rock matrix
  - gem_ametista_t2 : Trillion (curved-side triangular) faceted violet amethyst
  - gem_ametista_t3 : Tall kite/lozenge step-cut diamond amethyst (step_tiers=2)
  - gem_ametista_t4 : Heart-cut deep violet lightning amethyst with gold rune inlays & rim prongs
  - gem_ametista_t5 : Tall slender diamond cosmic amethyst with gold + obsidian-steel filigree wings
  - gem_ametista_t6 : Crescent moon cosmic amethyst with opulent gold scrollwork, medallions & beads

Usage (Blender 4.0.2 headless):
  blender --background --python BlenderSource/Scripts/build_gems_ametista.py -- [--no-qa] [--only id1,id2]
"""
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
QA_SHEET_PATH = QA_DIR / "sheet_ametista.png"

ALL_AMETISTA_IDS = [
    "gem_ametista_t1",
    "gem_ametista_t2",
    "gem_ametista_t3",
    "gem_ametista_t4",
    "gem_ametista_t5",
    "gem_ametista_t6",
]


# =============================================================================
# SHARED MATERIAL & CLI HELPERS
# =============================================================================

def _parse_cli_args():
    argv = sys.argv
    if "--" in argv:
        args = argv[argv.index("--") + 1:]
    else:
        args = []

    do_qa = True
    only = set()
    qa_tile = 280
    qa_samples = 12

    i = 0
    while i < len(args):
        tok = args[i]
        if tok == "--no-qa":
            do_qa = False
        elif tok == "--only" and i + 1 < len(args):
            i += 1
            for part in args[i].split(","):
                p = part.strip()
                if p:
                    only.add(p)
        elif tok.startswith("--only="):
            for part in tok.split("=", 1)[1].split(","):
                p = part.strip()
                if p:
                    only.add(p)
        elif tok == "--qa-tile" and i + 1 < len(args):
            i += 1
            qa_tile = max(128, int(args[i]))
        elif tok == "--qa-samples" and i + 1 < len(args):
            i += 1
            qa_samples = max(4, int(args[i]))
        i += 1

    return do_qa, only, qa_tile, qa_samples


def _make_gem_material(
    gem_id: str,
    icon_path: Path,
    emissive_thresh: float,
    emissive_boost: float,
    emission_color=(1.15, 1.02, 1.28),
    emission_strength: float = 1.5,
    smooth_base: int = 242,
    smooth_rough: int = 188,
    is_rough_raw: bool = False,
    normal_strength: float = 3.0,
    saturation: float = 1.15,
    contrast: float = 1.10,
    bump_strength: float = 0.52,
    bump_scale: float = 0.68,
    clear_coat: float = 0.85,
):
    pbr = P.build_gem_pbr_from_icon(
        gem_id=gem_id,
        icon_path=icon_path,
        size=512,
        emissive_thresh=emissive_thresh,
        emissive_boost=emissive_boost,
        smooth_base=smooth_base,
        smooth_rough=smooth_rough,
        is_rough_raw=is_rough_raw,
        normal_strength=normal_strength,
        saturation=saturation,
        contrast=contrast,
        border_pad=0.03,
    )
    mat_name = f"Mat_Gem_{gem_id}"
    bl_mat = P.make_blender_pbr_mat(
        name=mat_name,
        albedo_path=pbr["albedo"],
        normal_path=pbr["normal"],
        metallic_path=pbr["metallic"],
        emissive_path=pbr["emissive"],
        base_color=(1.0, 1.0, 1.0, 1.0),
        emission_color=emission_color,
        emission_strength=emission_strength,
        metallic=0.0,
        roughness=0.14 if is_rough_raw else 0.08,
        ior=1.544,  # Natural amethyst quartz IOR
        transmission=0.0,
        coat_weight=clear_coat,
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
        emission_color=emission_color,
        metallic=0.0,
        smoothness=(smooth_base / 255.0),
        bump_scale=bump_scale,
        clear_coat_mask=clear_coat,
    )
    return bl_mat, unity_spec


def _trim_spec(trim_info: dict) -> dict:
    return P.register_unity_mat_spec(
        mat_name=trim_info["mat_name"],
        kind="Gems",
        existing_mat_guid=trim_info["mat_guid"],
    )


def _catmull_rom(ctrl_pts, samples_per_seg: int = 8):
    """Smooth open Catmull-Rom spline through 3D control points."""
    pts = [Vector(p) for p in ctrl_pts]
    n = len(pts)
    if n < 2:
        return pts
    if n == 2:
        return [pts[0].lerp(pts[1], k / samples_per_seg) for k in range(samples_per_seg + 1)]
    out = []
    for i in range(n - 1):
        p0 = pts[max(0, i - 1)]
        p1 = pts[i]
        p2 = pts[i + 1]
        p3 = pts[min(n - 1, i + 2)]
        steps = samples_per_seg if i < n - 2 else samples_per_seg + 1
        for k in range(steps):
            t = k / samples_per_seg
            t2 = t * t
            t3 = t2 * t
            p = 0.5 * (
                (2.0 * p1)
                + (-p0 + p2) * t
                + (2.0 * p0 - 5.0 * p1 + 4.0 * p2 - p3) * t2
                + (-p0 + 3.0 * p1 - 3.0 * p2 + p3) * t3
            )
            out.append(p)
    return out


def _tapered_radii(n_pts: int, r_start: float, r_mid: float, r_end: float):
    radii = []
    for i in range(n_pts):
        t = i / max(1, n_pts - 1)
        if t < 0.5:
            f = t * 2.0
            r = r_start + (r_mid - r_start) * math.sin(f * math.pi * 0.5)
        else:
            f = (t - 0.5) * 2.0
            r = r_mid + (r_end - r_mid) * (1.0 - math.cos(f * math.pi * 0.5))
        radii.append(max(0.0018, r))
    return radii


def _dedupe_consecutive(pts, eps: float = 1e-5):
    if not pts:
        return []
    out = [Vector(pts[0])]
    for p in pts[1:]:
        vp = Vector(p)
        if (vp - out[-1]).length > eps:
            out.append(vp)
    return out


# =============================================================================
# T1: NATURAL MULTI-POINT AMETHYST CRYSTAL CLUSTER
# =============================================================================

def build_gem_ametista_t1(trims: dict, do_qa: bool, qa_tile: int, qa_samples: int) -> dict:
    gem_id = "gem_ametista_t1"
    icon_path = P.UI_GEMS_DIR / f"{gem_id}.png"
    P.reset_scene()

    gem_mat, gem_spec = _make_gem_material(
        gem_id=gem_id,
        icon_path=icon_path,
        emissive_thresh=0.58,
        emissive_boost=1.08,
        emission_color=(1.05, 0.88, 1.25),
        emission_strength=1.15,
        smooth_base=224,
        smooth_rough=118,
        is_rough_raw=True,
        normal_strength=3.6,
        saturation=1.16,
        contrast=1.10,
        bump_strength=0.68,
        bump_scale=0.85,
        clear_coat=0.72,
    )
    rock_mat = P.make_mat_from_trim(trims["rock_matrix"])

    objs = []
    # Smoky dark dielectric host rock base shaped as a V-tapered geode fragment
    objs.append(P.make_rock_matrix(
        f"{gem_id}_rock_main",
        scale_xyz=(0.28, 0.19, 0.16),
        seed=501,
        subdivisions=3,
        mat=rock_mat,
        loc=(0.0, 0.01, -0.02),
        rot_deg=(6.0, -4.0, 12.0),
    ))
    objs.append(P.make_rock_matrix(
        f"{gem_id}_rock_left",
        scale_xyz=(0.18, 0.14, 0.13),
        seed=507,
        subdivisions=3,
        mat=rock_mat,
        loc=(-0.16, 0.02, 0.02),
        rot_deg=(-12.0, 18.0, -20.0),
    ))
    objs.append(P.make_rock_matrix(
        f"{gem_id}_rock_right",
        scale_xyz=(0.17, 0.14, 0.12),
        seed=519,
        subdivisions=3,
        mat=rock_mat,
        loc=(0.16, -0.01, 0.01),
        rot_deg=(10.0, -22.0, 14.0),
    ))
    objs.append(P.make_rock_matrix(
        f"{gem_id}_rock_keel",
        scale_xyz=(0.14, 0.12, 0.11),
        seed=523,
        subdivisions=2,
        mat=rock_mat,
        loc=(0.0, 0.02, -0.10),
        rot_deg=(4.0, 8.0, -6.0),
    ))

    # 7 hexagonal purple-tipped amethyst spires fanning organically to match icon silhouette
    # (loc_xyz, rot_deg, radius, height, tip_h, base_taper, tip_skew, seed)
    spires = [
        # Tall hero spire (upper-right-back, iconic peak of gem_ametista_t1.png)
        ((0.08, 0.03, 0.03), (-6.0, 13.0, 18.0), 0.145, 0.44, 0.25, 0.84, (0.018, -0.008), 11),
        # Rich deep-violet hero spire (front-left-center)
        ((-0.09, -0.05, 0.02), (8.0, -14.0, -22.0), 0.135, 0.36, 0.22, 0.86, (-0.012, 0.010), 23),
        # Strong foreground-right companion spire
        ((0.15, -0.04, 0.02), (6.0, 22.0, 35.0), 0.125, 0.35, 0.20, 0.85, (0.014, 0.006), 37),
        # Far-right flaring angled crystal wing
        ((0.22, 0.03, 0.01), (-8.0, 34.0, 10.0), 0.108, 0.29, 0.18, 0.84, (0.012, -0.006), 47),
        # Far-left fanning wing crystal
        ((-0.21, 0.02, 0.02), (-5.0, -31.0, -14.0), 0.105, 0.29, 0.18, 0.82, (-0.015, 0.005), 59),
        # Mid-rear crest spire bridging left & hero peaks
        ((-0.04, 0.08, 0.03), (-11.0, -5.0, 42.0), 0.118, 0.37, 0.21, 0.86, (0.006, 0.012), 71),
        # Lower front-right accent point emerging from smoky matrix
        ((0.06, -0.10, -0.01), (18.0, 12.0, -8.0), 0.078, 0.22, 0.14, 0.88, (0.004, -0.005), 83),
    ]
    for idx, (loc, rot, rad, h, tip_h, bt, skew, seed) in enumerate(spires):
        objs.append(P.make_crystal_prism(
            name=f"{gem_id}_spire_{idx}",
            sides=6,
            radius=rad,
            height=h,
            tip_h=tip_h,
            base_taper=bt,
            tip_skew=skew,
            seed=seed,
            mat=gem_mat,
            loc=loc,
            rot_deg=rot,
        ))

    return P.export_asset_bundle(
        asset_id=gem_id,
        kind="Gems",
        mesh_objs=objs,
        mat_specs=[gem_spec, _trim_spec(trims["rock_matrix"])],
        target_extent=1.0,
        ref_2d_path=icon_path,
        qa_out_row=QA_DIR / f"row_{gem_id}.png",
        qa_tile=qa_tile,
        qa_samples=qa_samples,
        do_qa=do_qa,
    )


# =============================================================================
# T2: TRILLION (CURVED-SIDE TRIANGULAR) FACETED VIOLET AMETHYST
# =============================================================================

def build_gem_ametista_t2(trims: dict, do_qa: bool, qa_tile: int, qa_samples: int) -> dict:
    gem_id = "gem_ametista_t2"
    icon_path = P.UI_GEMS_DIR / f"{gem_id}.png"
    P.reset_scene()

    gem_mat, gem_spec = _make_gem_material(
        gem_id=gem_id,
        icon_path=icon_path,
        emissive_thresh=0.50,
        emissive_boost=1.45,
        emission_color=(1.18, 0.96, 1.38),
        emission_strength=1.45,
        smooth_base=244,
        smooth_rough=196,
        normal_strength=3.0,
        saturation=1.14,
        contrast=1.08,
        bump_strength=0.46,
        bump_scale=0.62,
        clear_coat=0.90,
    )

    poly = P.poly_trillion(n_per_side=10, r=0.50, bulge=0.14)
    gem = P.make_cut_gem(
        name=f"{gem_id}_body",
        poly_2d=poly,
        depth_front=0.155,
        depth_back=0.285,
        table_scale=0.54,
        crown_mid_scale=0.80,
        crown_mid_y=0.55,
        pav_mid_scale=0.66,
        pav_mid_y=0.54,
        girdle_thick=0.038,
        culet_scale=0.04,
        mat=gem_mat,
        flat_shade=True,
        bevel_w=0.004,
        step_tiers=0,
        center_offset=(0.0, -0.02),
    )

    return P.export_asset_bundle(
        asset_id=gem_id,
        kind="Gems",
        mesh_objs=[gem],
        mat_specs=[gem_spec],
        target_extent=1.0,
        ref_2d_path=icon_path,
        qa_out_row=QA_DIR / f"row_{gem_id}.png",
        qa_tile=qa_tile,
        qa_samples=qa_samples,
        do_qa=do_qa,
    )


# =============================================================================
# T3: TALL KITE / LOZENGE STEP-CUT DIAMOND AMETHYST
# =============================================================================

def build_gem_ametista_t3(trims: dict, do_qa: bool, qa_tile: int, qa_samples: int) -> dict:
    gem_id = "gem_ametista_t3"
    icon_path = P.UI_GEMS_DIR / f"{gem_id}.png"
    P.reset_scene()

    gem_mat, gem_spec = _make_gem_material(
        gem_id=gem_id,
        icon_path=icon_path,
        emissive_thresh=0.46,
        emissive_boost=1.55,
        emission_color=(1.22, 0.96, 1.42),
        emission_strength=1.55,
        smooth_base=246,
        smooth_rough=198,
        normal_strength=3.4,
        saturation=1.18,
        contrast=1.12,
        bump_strength=0.48,
        bump_scale=0.65,
        clear_coat=0.92,
    )

    poly = P.poly_kite(rx=0.38, rz_top=0.50, rz_bot=0.49, mid_z=0.04)
    gem = P.make_cut_gem(
        name=f"{gem_id}_body",
        poly_2d=poly,
        depth_front=0.18,
        depth_back=0.295,
        table_scale=0.48,
        girdle_thick=0.036,
        culet_scale=0.04,
        mat=gem_mat,
        flat_shade=True,
        bevel_w=0.0032,
        step_tiers=2,
        center_offset=(0.0, 0.02),
    )

    return P.export_asset_bundle(
        asset_id=gem_id,
        kind="Gems",
        mesh_objs=[gem],
        mat_specs=[gem_spec],
        target_extent=1.0,
        ref_2d_path=icon_path,
        qa_out_row=QA_DIR / f"row_{gem_id}.png",
        qa_tile=qa_tile,
        qa_samples=qa_samples,
        do_qa=do_qa,
    )


# =============================================================================
# T4: HEART-CUT DEEP VIOLET LIGHTNING AMETHYST WITH GOLDEN RUNES & RIM PRONGS
# =============================================================================

def _plump_heart_poly(n: int = 48, rx: float = 0.48, rz: float = 0.48):
    """Start from P.poly_heart(n=48, rx=0.48, rz=0.48) and softly relax lower flanks & cleft
    to match the fuller jeweler heart-cut silhouette of gem_ametista_t4.png so all 6 runes stay crisp."""
    raw = P.poly_heart(n=n, rx=rx, rz=rz)
    zs = [p[1] for p in raw]
    z_min, z_max = min(zs), max(zs)
    z_span = max(1e-5, z_max - z_min)
    pts = []
    for (x, z) in raw:
        v = (z - z_min) / z_span  # 0 at bottom apex, 1 at top lobe crest
        # Gently plump the lower V flanks so BL/BR golden runes sit comfortably on crown bevels
        if v < 0.62:
            widen = 1.0 + 0.24 * math.sin((v / 0.62) * math.pi)
            x *= widen
        # Slightly soften the deep central cleft to match the icon's shallow heart notch
        if abs(x) < 0.14 and z > 0.12:
            notch_blend = (1.0 - abs(x) / 0.14) ** 1.4
            z += 0.088 * notch_blend
        pts.append((x, z))
    return pts


def _heart_crown_y(x: float, z: float, poly, center_offset, depth_front: float,
                   table_scale: float, crown_mid_scale: float, crown_mid_y: float, girdle_thick: float):
    """Estimate exact front crown surface Y coordinate on a make_cut_gem heart at (x, z)."""
    cx, cz = center_offset
    vx, vz = x - cx, z - cz
    ang = math.atan2(vz, vx)
    # Closest polygon edge vertex along ray direction
    best_p = min(poly, key=lambda p: abs(math.atan2(math.sin(math.atan2(p[1] - cz, p[0] - cx) - ang),
                                                     math.cos(math.atan2(p[1] - cz, p[0] - cx) - ang))))
    edge_r = max(1e-5, math.hypot(best_p[0] - cx, best_p[1] - cz))
    rf = math.hypot(vx, vz) / edge_r
    y_g = -girdle_thick * 0.5
    y_m = -depth_front * crown_mid_y
    y_t = -depth_front
    if rf <= table_scale:
        return y_t - 0.006 * (1.0 - rf / max(table_scale, 1e-4))
    if rf <= crown_mid_scale:
        f = (rf - table_scale) / max(crown_mid_scale - table_scale, 1e-4)
        return y_t + (y_m - y_t) * f
    f = min(1.0, (rf - crown_mid_scale) / max(1.0 - crown_mid_scale, 1e-4))
    return y_m + (y_g - y_m) * f


def build_gem_ametista_t4(trims: dict, do_qa: bool, qa_tile: int, qa_samples: int) -> dict:
    gem_id = "gem_ametista_t4"
    icon_path = P.UI_GEMS_DIR / f"{gem_id}.png"
    P.reset_scene()

    gem_mat, gem_spec = _make_gem_material(
        gem_id=gem_id,
        icon_path=icon_path,
        emissive_thresh=0.40,
        emissive_boost=1.9,
        # Neutral warm-violet glow so both electric purple lightning AND golden runes pop brightly!
        emission_color=(1.32, 1.18, 1.38),
        emission_strength=1.75,
        smooth_base=246,
        smooth_rough=196,
        normal_strength=3.0,
        saturation=1.18,
        contrast=1.14,
        bump_strength=0.48,
        bump_scale=0.62,
        clear_coat=0.92,
    )
    gold_mat = P.make_mat_from_trim(trims["gold"])

    poly = _plump_heart_poly(n=48, rx=0.48, rz=0.48)
    depth_front = 0.145
    depth_back = 0.255
    table_scale = 0.60
    crown_mid_scale = 0.83
    crown_mid_y = 0.56
    girdle_thick = 0.036
    center_offset = (0.0, -0.04)

    objs = []
    objs.append(P.make_cut_gem(
        name=f"{gem_id}_body",
        poly_2d=poly,
        depth_front=depth_front,
        depth_back=depth_back,
        table_scale=table_scale,
        crown_mid_scale=crown_mid_scale,
        crown_mid_y=crown_mid_y,
        pav_mid_scale=0.68,
        pav_mid_y=0.55,
        girdle_thick=girdle_thick,
        culet_scale=0.05,
        mat=gem_mat,
        flat_shade=True,
        bevel_w=0.0032,
        step_tiers=0,
        center_offset=center_offset,
    ))

    # Subtle thin raised gold rune-like bevel inlays sitting flush on the 6 icon rune facets
    def _rune_strokes(label, cx, cz, sc, strokes):
        for s_idx, stroke in enumerate(strokes):
            pts = []
            for (lx, lz) in stroke:
                wx = cx + lx * sc
                wz = cz + lz * sc
                wy = _heart_crown_y(
                    wx, wz, poly, center_offset,
                    depth_front, table_scale, crown_mid_scale, crown_mid_y, girdle_thick,
                ) - 0.0035
                pts.append((wx, wy, wz))
            objs.append(P.make_curve_tube(
                name=f"{gem_id}_rune_{label}_{s_idx}",
                points=pts,
                radius=0.0040,
                segs=8,
                mat=gold_mat,
                closed=False,
            ))

    # Positions measured directly from gem_ametista_t4.png gold rune centroids
    _rune_strokes("tl", -0.298, 0.228, 0.034, [
        [(-0.35, -0.95), (0.35, 0.95)],
        [(0.18, 0.55), (0.95, 0.22)],
        [(-0.08, 0.0), (0.68, -0.28)],
    ])
    _rune_strokes("tr", 0.292, 0.246, 0.034, [
        [(-0.38, -0.95), (-0.38, 0.95), (0.55, 0.55), (-0.38, 0.05), (0.58, -0.92)],
    ])
    _rune_strokes("ml", -0.342, 0.048, 0.032, [
        [(-0.68, -0.78), (-0.68, 0.78), (0.68, -0.78), (0.68, 0.78), (-0.68, -0.78)],
    ])
    _rune_strokes("mr", 0.336, 0.046, 0.032, [
        [(-0.65, -0.75), (0.65, 0.75)],
        [(-0.65, 0.75), (0.65, -0.75)],
        [(-0.22, -0.82), (0.22, -0.82)],
        [(-0.22, 0.82), (0.22, 0.82)],
    ])
    _rune_strokes("bl", -0.226, -0.172, 0.030, [
        [(-0.55, 0.85), (0.45, 0.25), (-0.45, -0.25), (0.55, -0.85)],
    ])
    _rune_strokes("br", 0.222, -0.172, 0.030, [
        [(-0.55, 0.85), (0.55, 0.30), (-0.42, -0.30), (0.48, -0.85)],
    ])

    # 6 delicate sculpted gold mini rim prongs hugging the heart girdle cleanly
    prong_indices = [0, 7, 14, 24, 34, 41]  # cleft, upper-left, lower-left, bottom apex, lower-right, upper-right
    for p_idx, vi in enumerate(prong_indices):
        px, pz = poly[vi]
        r_len = max(1e-5, math.hypot(px - center_offset[0], pz - center_offset[1]))
        dx = (px - center_offset[0]) / r_len
        dz = (pz - center_offset[1]) / r_len
        # For the cleft valley, push prong softly inward rather than outward
        if p_idx == 0:
            sign = 1.0
            rad_tip = 0.011
        else:
            sign = 1.0
            rad_tip = 0.012 if p_idx == 3 else 0.010

        ctrl = [
            (px - dx * 0.036 * sign, -depth_front * 0.62 - 0.010, pz - dz * 0.036 * sign),
            (px + dx * 0.010 * sign, -girdle_thick * 0.90, pz + dz * 0.010 * sign),
            (px + dx * 0.016 * sign, 0.0, pz + dz * 0.016 * sign),
            (px + dx * 0.010 * sign, girdle_thick * 1.10, pz + dz * 0.010 * sign),
            (px - dx * 0.085 * sign, depth_back * 0.42, pz - dz * 0.085 * sign),
        ]
        curve = _catmull_rom(ctrl, samples_per_seg=6)
        rads = _tapered_radii(len(curve), 0.0085, rad_tip, 0.0075)
        objs.append(P.make_curve_tube(
            name=f"{gem_id}_prong_{p_idx}",
            points=curve,
            radii=rads,
            segs=10,
            mat=gold_mat,
            closed=False,
        ))
        # Tiny gold bead cap at front prong tip
        objs.append(P.make_uv_sphere(
            name=f"{gem_id}_prong_bead_{p_idx}",
            radius=0.0105,
            segs=12,
            rings=8,
            mat=gold_mat,
            loc=ctrl[0],
        ))

    return P.export_asset_bundle(
        asset_id=gem_id,
        kind="Gems",
        mesh_objs=objs,
        mat_specs=[gem_spec, _trim_spec(trims["gold"])],
        target_extent=1.0,
        ref_2d_path=icon_path,
        qa_out_row=QA_DIR / f"row_{gem_id}.png",
        qa_tile=qa_tile,
        qa_samples=qa_samples,
        do_qa=do_qa,
    )


# =============================================================================
# T5: TALL SLENDER DIAMOND COSMIC AMETHYST WITH GOLD + STEEL FILIGREE WINGS
# =============================================================================

def _kite_surface_y(
    x: float,
    z: float,
    rx: float,
    rz: float,
    depth_front: float,
    table_scale: float,
    crown_mid_scale: float,
    crown_mid_y: float,
    girdle_thick: float,
) -> float:
    """Exact front crown Y coordinate on poly_kite(rx, rz, rz, 0) for surface-hugging filigree."""
    rf = abs(x) / max(1e-5, rx) + abs(z) / max(1e-5, rz)
    y_g = -girdle_thick * 0.5
    y_m = -depth_front * crown_mid_y
    y_t = -depth_front
    if rf <= table_scale:
        return y_t - 0.006 * (1.0 - rf / max(table_scale, 1e-4))
    if rf <= crown_mid_scale:
        f = (rf - table_scale) / max(crown_mid_scale - table_scale, 1e-4)
        return y_t + (y_m - y_t) * f
    if rf <= 1.0:
        f = (rf - crown_mid_scale) / max(1.0 - crown_mid_scale, 1e-4)
        return y_m + (y_g - y_m) * f
    return 0.0


def build_gem_ametista_t5(trims: dict, do_qa: bool, qa_tile: int, qa_samples: int) -> dict:
    gem_id = "gem_ametista_t5"
    icon_path = P.UI_GEMS_DIR / f"{gem_id}.png"
    P.reset_scene()

    gem_mat, gem_spec = _make_gem_material(
        gem_id=gem_id,
        icon_path=icon_path,
        emissive_thresh=0.40,
        emissive_boost=1.85,
        emission_color=(1.38, 1.12, 1.50),
        emission_strength=1.85,
        smooth_base=246,
        smooth_rough=192,
        normal_strength=2.9,
        saturation=1.18,
        contrast=1.14,
        bump_strength=0.44,
        bump_scale=0.60,
        clear_coat=0.92,
    )
    gold_mat = P.make_mat_from_trim(trims["gold"])
    steel_mat = P.make_mat_from_trim(trims["obsidian_steel"])

    rx, rz = 0.31, 0.52
    depth_front = 0.14
    depth_back = 0.22
    table_scale = 0.62
    crown_mid_scale = 0.84
    crown_mid_y = 0.52
    girdle_thick = 0.032

    poly = P.poly_kite(rx=rx, rz_top=rz, rz_bot=rz, mid_z=0.0)
    objs = []
    objs.append(P.make_cut_gem(
        name=f"{gem_id}_body",
        poly_2d=poly,
        depth_front=depth_front,
        depth_back=depth_back,
        table_scale=table_scale,
        crown_mid_scale=crown_mid_scale,
        crown_mid_y=crown_mid_y,
        pav_mid_scale=0.68,
        pav_mid_y=0.56,
        girdle_thick=girdle_thick,
        culet_scale=0.04,
        mat=gem_mat,
        flat_shade=True,
        bevel_w=0.0030,
        step_tiers=0,
        center_offset=(0.0, 0.0),
    ))

    def _kpt(x, z, y_off=0.006, y_override=None):
        y = y_override if y_override is not None else (
            _kite_surface_y(x, z, rx, rz, depth_front, table_scale, crown_mid_scale, crown_mid_y, girdle_thick) - y_off
        )
        return (x, y, z)

    # Sculpted 4-quadrant antique-gold & obsidian-steel filigree wings hugging the diamond edges
    # Keeps the central glowing purple spiral galaxy completely open and unobstructed!
    for sx in (-1.0, 1.0):
        for sz in (-1.0, 1.0):
            tag = f"{'r' if sx > 0 else 'l'}{'t' if sz > 0 else 'b'}"

            # Outer gothic obsidian-steel wing arch wrapping flush along the diamond girdle edge
            steel_arch_ctrl = [
                _kpt(sx * 0.056, sz * 0.432, y_override=-0.006),
                _kpt(sx * 0.128, sz * 0.326, y_override=-0.008),
                _kpt(sx * 0.212, sz * 0.196, y_override=-0.008),
                _kpt(sx * 0.286, sz * 0.088, y_override=-0.006),
                _kpt(sx * 0.322, sz * 0.006, y_override=0.0),
            ]
            steel_arch = _catmull_rom(steel_arch_ctrl, samples_per_seg=8)
            objs.append(P.make_curve_tube(
                name=f"{gem_id}_steel_arch_{tag}",
                points=steel_arch,
                radii=_tapered_radii(len(steel_arch), 0.0070, 0.0145, 0.0095),
                segs=10,
                mat=steel_mat,
                closed=False,
            ))

            # Secondary obsidian-steel S-scroll curl hugging the outer bevel shoulder
            steel_curl_ctrl = [
                _kpt(sx * 0.156, sz * 0.280, y_off=0.006),
                _kpt(sx * 0.198, sz * 0.220, y_off=0.007),
                _kpt(sx * 0.224, sz * 0.146, y_off=0.007),
                _kpt(sx * 0.188, sz * 0.118, y_off=0.008),
                _kpt(sx * 0.168, sz * 0.152, y_off=0.008),
            ]
            steel_curl = _catmull_rom(steel_curl_ctrl, samples_per_seg=7)
            objs.append(P.make_curve_tube(
                name=f"{gem_id}_steel_curl_{tag}",
                points=steel_curl,
                radii=_tapered_radii(len(steel_curl), 0.0068, 0.0098, 0.0042),
                segs=8,
                mat=steel_mat,
                closed=False,
            ))

            # Primary antique-gold inner sweeping wing tendril hugging the crown bevel
            gold_arch_ctrl = [
                _kpt(sx * 0.048, sz * 0.404, y_off=0.007),
                _kpt(sx * 0.112, sz * 0.282, y_off=0.008),
                _kpt(sx * 0.172, sz * 0.156, y_off=0.009),
                _kpt(sx * 0.214, sz * 0.056, y_off=0.008),
                _kpt(sx * 0.218, sz * 0.004, y_off=0.007),
            ]
            gold_arch = _catmull_rom(gold_arch_ctrl, samples_per_seg=8)
            objs.append(P.make_curve_tube(
                name=f"{gem_id}_gold_arch_{tag}",
                points=gold_arch,
                radii=_tapered_radii(len(gold_arch), 0.0060, 0.0126, 0.0090),
                segs=10,
                mat=gold_mat,
                closed=False,
            ))

            # Delicate gold S-scroll flourish bridging inner gold arch and outer steel wing
            gold_scroll_ctrl = [
                _kpt(sx * 0.132, sz * 0.264, y_off=0.008),
                _kpt(sx * 0.172, sz * 0.228, y_off=0.008),
                _kpt(sx * 0.244, sz * 0.140, y_override=-0.012),
                _kpt(sx * 0.270, sz * 0.082, y_override=-0.010),
                _kpt(sx * 0.228, sz * 0.062, y_off=0.007),
                _kpt(sx * 0.204, sz * 0.094, y_off=0.008),
            ]
            gold_scroll = _catmull_rom(gold_scroll_ctrl, samples_per_seg=7)
            objs.append(P.make_curve_tube(
                name=f"{gem_id}_gold_scroll_{tag}",
                points=gold_scroll,
                radii=_tapered_radii(len(gold_scroll), 0.0055, 0.0095, 0.0038),
                segs=8,
                mat=gold_mat,
                closed=False,
            ))

            # Small gold scroll-eye pearl seated flush on each crown shoulder
            objs.append(P.make_uv_sphere(
                name=f"{gem_id}_gold_pearl_{tag}",
                radius=0.0092,
                segs=12,
                rings=8,
                mat=gold_mat,
                loc=_kpt(sx * 0.190, sz * 0.142, y_off=0.009),
            ))

            # Back-side (+Y) structural obsidian-steel & gold cradle ribs wrapping through the girdle
            back_rib_ctrl = [
                (sx * 0.056, -0.006, sz * 0.432),
                (sx * 0.072, 0.022, sz * 0.402),
                (sx * 0.146, 0.082, sz * 0.268),
                (sx * 0.242, 0.078, sz * 0.120),
                (sx * 0.322, 0.000, sz * 0.006),
            ]
            back_rib = _catmull_rom(back_rib_ctrl, samples_per_seg=6)
            objs.append(P.make_curve_tube(
                name=f"{gem_id}_back_rib_{tag}",
                points=back_rib,
                radii=_tapered_radii(len(back_rib), 0.0068, 0.0110, 0.0090),
                segs=8,
                mat=steel_mat,
                closed=False,
            ))
            back_gold_ctrl = [
                (sx * 0.048, 0.042, sz * 0.398),
                (sx * 0.126, 0.106, sz * 0.242),
                (sx * 0.214, 0.092, sz * 0.062),
                (sx * 0.232, 0.000, sz * 0.000),
            ]
            back_gold = _catmull_rom(back_gold_ctrl, samples_per_seg=6)
            objs.append(P.make_curve_tube(
                name=f"{gem_id}_back_gold_{tag}",
                points=back_gold,
                radii=_tapered_radii(len(back_gold), 0.0055, 0.0090, 0.0072),
                segs=8,
                mat=gold_mat,
                closed=False,
            ))

    # Left & right waist gold clasp nodes wrapping around the side diamond points
    for sx, tag in ((-1.0, "l"), (1.0, "r")):
        objs.append(P.make_uv_sphere(
            name=f"{gem_id}_waist_clasp_{tag}",
            radius=0.0185,
            segs=14,
            rings=10,
            mat=gold_mat,
            loc=(sx * 0.318, -0.006, 0.0),
            scale=(0.85, 1.45, 1.15),
        ))
        # Inner clasp collar bridge tying front gold arch to outer steel clasp
        bridge = [
            _kpt(sx * 0.218, 0.0, y_off=0.007),
            _kpt(sx * 0.270, 0.0, y_off=0.006),
            (sx * 0.318, -0.014, 0.0),
            (sx * 0.272, 0.040, 0.0),
            (sx * 0.232, 0.000, 0.0),
        ]
        objs.append(P.make_curve_tube(
            name=f"{gem_id}_waist_bridge_{tag}",
            points=_catmull_rom(bridge, samples_per_seg=5),
            radius=0.0082,
            segs=8,
            mat=gold_mat,
            closed=False,
        ))

    # Tiny gold finial pearls framing the top & bottom diamond points
    for sz, tag in ((1.0, "t"), (-1.0, "b")):
        for sx, st in ((-1.0, "l"), (1.0, "r")):
            objs.append(P.make_uv_sphere(
                name=f"{gem_id}_tip_bead_{tag}_{st}",
                radius=0.0095,
                segs=10,
                rings=8,
                mat=gold_mat,
                loc=_kpt(sx * 0.052, sz * 0.412, y_off=0.008),
            ))

    return P.export_asset_bundle(
        asset_id=gem_id,
        kind="Gems",
        mesh_objs=objs,
        mat_specs=[gem_spec, _trim_spec(trims["gold"]), _trim_spec(trims["obsidian_steel"])],
        target_extent=1.0,
        ref_2d_path=icon_path,
        qa_out_row=QA_DIR / f"row_{gem_id}.png",
        qa_tile=qa_tile,
        qa_samples=qa_samples,
        do_qa=do_qa,
    )


# =============================================================================
# T6: CRESCENT MOON COSMIC AMETHYST WITH OPULENT GOLD SCROLLWORK FILIGREE
# =============================================================================

# Dual-circle crescent parameters fitted directly to gem_ametista_t6.png (~0.6% error):
# Outer circle center (+0.09, 0), radius 0.48, spanning 56 deg -> 304 deg (248 deg arc).
# Inner circle passes through exact horn tips and concave waist (+0.20, 0).
_CRESC_OX = 0.09
_CRESC_RO = 0.48
_CRESC_HORN_DEG = 56.0
_CRESC_WAIST_X = 0.20
_CRESC_HX = _CRESC_OX + _CRESC_RO * math.cos(math.radians(_CRESC_HORN_DEG))
_CRESC_HZ = _CRESC_RO * math.sin(math.radians(_CRESC_HORN_DEG))
_CRESC_IX = (_CRESC_HX * _CRESC_HX + _CRESC_HZ * _CRESC_HZ - _CRESC_WAIST_X * _CRESC_WAIST_X) / (
    2.0 * (_CRESC_HX - _CRESC_WAIST_X)
)
_CRESC_RI = _CRESC_IX - _CRESC_WAIST_X
_CRESC_INNER_MAX_ANG = math.asin(max(-1.0, min(1.0, _CRESC_HZ / _CRESC_RI)))


def _crescent_arc_pair(t: float):
    """Return ((xo, zo), (xi, zi)) for spine fraction t in [0..1] (top horn -> bottom horn)."""
    ang_o = math.radians(_CRESC_HORN_DEG + t * (360.0 - 2.0 * _CRESC_HORN_DEG))
    xo = _CRESC_OX + _CRESC_RO * math.cos(ang_o)
    zo = _CRESC_RO * math.sin(ang_o)

    ang_i = _CRESC_INNER_MAX_ANG * (1.0 - 2.0 * t)
    xi = _CRESC_IX - _CRESC_RI * math.cos(ang_i)
    zi = _CRESC_RI * math.sin(ang_i)
    return (xo, zo), (xi, zi)


def _crescent_depth_factor(t: float) -> float:
    """Smooth fullness profile: 1.0 at mid-waist, tapering cleanly to 0 at both sharp horn tips."""
    return math.sin(max(0.0, min(1.0, t)) * math.pi) ** 0.72


def _crescent_surface_pt(
    t: float,
    u: float,
    side: float = -1.0,
    depth_front: float = 0.145,
    depth_back: float = 0.215,
    girdle_thick: float = 0.036,
    y_offset: float = 0.0,
):
    """
    Exact 3D surface point on our manifold faceted crescent gem for:
      - t in [0..1]: spine from top horn tip (0) to bottom horn tip (1)
      - u in [0..1]: cross-section from outer convex rim (0) to inner concave rim (1)
      - side: -1.0 for front crown (-Y), +1.0 for back pavilion (+Y)
    """
    (xo, zo), (xi, zi) = _crescent_arc_pair(t)
    x = xo + (xi - xo) * u
    z = zo + (zi - zo) * u
    df = _crescent_depth_factor(t)
    hg = girdle_thick * 0.5 * (0.28 + 0.72 * df)

    if side < 0.0:
        # Front crown profile matching the mesh cross-section knots
        y_t = -(hg + (depth_front - hg) * df)
        y_m = -(hg + (depth_front * 0.62 - hg) * df)
        if u <= 0.11:
            f = u / 0.11
            y = -hg + (y_m + hg) * f
        elif u <= 0.26:
            f = (u - 0.11) / 0.15
            y = y_m + (y_t - y_m) * f
        elif u <= 0.74:
            # Gentle flat-domed cosmic vortex table so texture reads ultra-clear
            f = (u - 0.50) / 0.24
            y = y_t - 0.012 * df * (1.0 - f * f)
        elif u <= 0.89:
            f = (u - 0.74) / 0.15
            y = y_t + (y_m - y_t) * f
        else:
            f = (u - 0.89) / 0.11
            y = y_m + (-hg - y_m) * f
        return Vector((x, y - y_offset, z))

    # Back faceted pavilion tapering to curved keel spine
    y_k = hg + (depth_back - hg) * df
    y_pm = hg + (depth_back * 0.56 - hg) * df
    if u <= 0.24:
        f = u / 0.24
        y = hg + (y_pm - hg) * f
    elif u <= 0.50:
        f = (u - 0.24) / 0.26
        y = y_pm + (y_k - y_pm) * f
    elif u <= 0.76:
        f = (u - 0.50) / 0.26
        y = y_k + (y_pm - y_k) * f
    else:
        f = (u - 0.76) / 0.24
        y = y_pm + (hg - y_pm) * f
    return Vector((x, y + y_offset, z))


def _make_faceted_crescent_gem(
    name: str,
    n_seg: int = 36,
    depth_front: float = 0.145,
    depth_back: float = 0.215,
    girdle_thick: float = 0.036,
    mat=None,
):
    """
    Build a watertight, non-self-intersecting manifold faceted crescent gemstone directly via spine lofting.
    Avoids the reversed inner-arc winding bug in P.poly_crescent and concave center-fan collapse in P.make_cut_gem.
    """
    # Cross-section loop around the crescent slice (CCW looking from top horn toward bottom horn)
    # Front knots: outer girdle -> outer mid-bevel -> outer table -> table center -> inner table -> inner mid-bevel -> inner girdle
    # Back knots: inner back girdle -> inner pav mid -> keel -> outer pav mid -> outer back girdle
    front_u = [0.0, 0.11, 0.26, 0.50, 0.74, 0.89, 1.0]
    back_u = [1.0, 0.76, 0.50, 0.24, 0.0]

    bm = bmesh.new()
    (hx_top, hz_top), _ = _crescent_arc_pair(0.0)
    (hx_bot, hz_bot), _ = _crescent_arc_pair(1.0)
    tip_top = bm.verts.new((hx_top, 0.0, hz_top))
    tip_bot = bm.verts.new((hx_bot, 0.0, hz_bot))

    rings = []
    for i in range(1, n_seg):
        t = i / n_seg
        ring = []
        for u in front_u:
            ring.append(bm.verts.new(_crescent_surface_pt(t, u, -1.0, depth_front, depth_back, girdle_thick)))
        for u in back_u:
            ring.append(bm.verts.new(_crescent_surface_pt(t, u, 1.0, depth_front, depth_back, girdle_thick)))
        rings.append(ring)

    m = len(rings[0])
    # Top horn tip fan (single shared tip vertex -> clean watertight manifold!)
    for s in range(m):
        sn = (s + 1) % m
        bm.faces.new((tip_top, rings[0][sn], rings[0][s]))
    # Body facet quads
    for ri in range(len(rings) - 1):
        r0 = rings[ri]
        r1 = rings[ri + 1]
        for s in range(m):
            sn = (s + 1) % m
            bm.faces.new((r0[s], r0[sn], r1[sn], r1[s]))
    # Bottom horn tip fan
    for s in range(m):
        sn = (s + 1) % m
        bm.faces.new((tip_bot, rings[-1][s], rings[-1][sn]))

    obj = P._finalize_bmesh(name, bm, mat=mat, flat_shade=True)
    # Crisp micro-chamfers along the longitudinal facet ridges; clamp_overlap keeps horn tips needle-sharp
    P.apply_bevel(obj, width=0.0024, segments=1, angle_limit_deg=22.0)
    P.assign_front_planar_uv(obj, pad=0.03, fit_square=True)
    return obj


def _add_crescent_medallion(objs, prefix: str, t0: float, u0: float, scale: float, mat, depth_front, depth_back, girdle_thick):
    """Sculpted antique-gold starburst/sun medallion with raised pearl core and 8 radiating filigree petals."""
    center = _crescent_surface_pt(t0, u0, -1.0, depth_front, depth_back, girdle_thick, y_offset=0.0065)
    # Central domed gold cabochon pearl
    objs.append(P.make_uv_sphere(
        name=f"{prefix}_core",
        radius=0.022 * scale,
        segs=14,
        rings=10,
        mat=mat,
        loc=center + Vector((0.0, -0.005 * scale, 0.0)),
        scale=(1.0, 0.72, 1.0),
    ))
    # Surrounding sculpted bezel collar ring following the curved surface
    ring_pts = []
    for i in range(18):
        a = 2.0 * math.pi * i / 18
        dt = math.sin(a) * 0.044 * scale
        du = math.cos(a) * 0.068 * scale
        ring_pts.append(_crescent_surface_pt(
            max(0.05, min(0.95, t0 + dt)),
            max(0.03, min(0.97, u0 + du)),
            -1.0, depth_front, depth_back, girdle_thick, y_offset=0.007,
        ))
    objs.append(P.make_curve_tube(
        name=f"{prefix}_ring",
        points=ring_pts,
        radius=0.0055 * scale,
        segs=8,
        mat=mat,
        closed=True,
    ))
    # 8 radiating tapered gold leaf-spokes
    for k in range(8):
        a = 2.0 * math.pi * k / 8
        reach = 1.15 if k % 2 == 0 else 0.78
        pts = []
        for s in (0.35, 0.75, 1.18):
            dt = math.sin(a) * 0.066 * scale * s * reach
            du = math.cos(a) * 0.098 * scale * s * reach
            pts.append(_crescent_surface_pt(
                max(0.04, min(0.96, t0 + dt)),
                max(0.03, min(0.97, u0 + du)),
                -1.0, depth_front, depth_back, girdle_thick, y_offset=0.0085,
            ))
        sp = _catmull_rom(pts, samples_per_seg=4)
        objs.append(P.make_curve_tube(
            name=f"{prefix}_spoke_{k}",
            points=sp,
            radii=_tapered_radii(len(sp), 0.0075 * scale, 0.0062 * scale, 0.0022 * scale),
            segs=7,
            mat=mat,
            closed=False,
        ))


def _add_crescent_scroll(objs, name: str, tu_ctrl, r_start, r_mid, r_end, mat, depth_front, depth_back, girdle_thick, side=-1.0, y_off=0.0075, samples=6):
    pts_3d = [
        _crescent_surface_pt(
            max(0.02, min(0.98, t)),
            max(0.015, min(0.985, u)),
            side, depth_front, depth_back, girdle_thick, y_offset=y_off,
        )
        for (t, u) in tu_ctrl
    ]
    curve = _dedupe_consecutive(_catmull_rom(pts_3d, samples_per_seg=samples))
    if len(curve) < 2:
        return
    objs.append(P.make_curve_tube(
        name=name,
        points=curve,
        radii=_tapered_radii(len(curve), r_start, r_mid, r_end),
        segs=8,
        mat=mat,
        closed=False,
    ))


def build_gem_ametista_t6(trims: dict, do_qa: bool, qa_tile: int, qa_samples: int) -> dict:
    gem_id = "gem_ametista_t6"
    icon_path = P.UI_GEMS_DIR / f"{gem_id}.png"
    P.reset_scene()

    gem_mat, gem_spec = _make_gem_material(
        gem_id=gem_id,
        icon_path=icon_path,
        emissive_thresh=0.38,
        emissive_boost=1.85,
        # Balanced warm-violet luminance so both cosmic gold swirl and deep purple vortex radiate!
        emission_color=(1.40, 1.24, 1.38),
        emission_strength=1.85,
        smooth_base=246,
        smooth_rough=192,
        normal_strength=2.9,
        saturation=1.18,
        contrast=1.14,
        bump_strength=0.42,
        bump_scale=0.58,
        clear_coat=0.92,
    )
    gold_mat = P.make_mat_from_trim(trims["gold"])
    bronze_mat = P.make_mat_from_trim(trims["bronze"])

    depth_front = 0.145
    depth_back = 0.215
    girdle_thick = 0.036

    objs = []
    objs.append(_make_faceted_crescent_gem(
        name=f"{gem_id}_body",
        n_seg=36,
        depth_front=depth_front,
        depth_back=depth_back,
        girdle_thick=girdle_thick,
        mat=gem_mat,
    ))

    # --- OUTER CRESCENT BEVEL FILIGREE (u in 0.05..0.24, leaving vortex u in 0.28..0.75 clear!) ---
    # Twin sculpted gold sweeping vines framing the entire outer arc from horn to horn
    vine_outer_a = [(0.06 + 0.88 * (k / 20), 0.11 + 0.045 * math.sin(k * 0.95)) for k in range(21)]
    vine_outer_b = [(0.08 + 0.84 * (k / 20), 0.18 - 0.042 * math.sin(k * 0.95)) for k in range(21)]
    _add_crescent_scroll(objs, f"{gem_id}_outer_vine_a", vine_outer_a, 0.0042, 0.0092, 0.0042, gold_mat, depth_front, depth_back, girdle_thick, y_off=0.0068, samples=4)
    _add_crescent_scroll(objs, f"{gem_id}_outer_vine_b", vine_outer_b, 0.0038, 0.0076, 0.0038, gold_mat, depth_front, depth_back, girdle_thick, y_off=0.0072, samples=4)

    # Outer delicate S-scroll flourishes & C-scroll spiral tendrils between the 3 starburst medallions
    for sgn, tag in ((-1.0, "top"), (1.0, "bot")):
        # Upper/lower long sweeping scroll toward horn tips
        _add_crescent_scroll(
            objs, f"{gem_id}_outer_horn_scroll_{tag}",
            [
                (0.50 + sgn * 0.26, 0.14),
                (0.50 + sgn * 0.33, 0.21),
                (0.50 + sgn * 0.41, 0.17),
                (0.50 + sgn * 0.44, 0.26),
                (0.50 + sgn * 0.38, 0.30),
            ],
            0.0072, 0.0085, 0.0030, gold_mat, depth_front, depth_back, girdle_thick, y_off=0.0075,
        )
        # Inner-side horn tip tendril curl framing top/bottom crescent curve
        _add_crescent_scroll(
            objs, f"{gem_id}_outer_horn_curl_{tag}",
            [
                (0.50 + sgn * 0.37, 0.13),
                (0.50 + sgn * 0.43, 0.08),
                (0.50 + sgn * 0.46, 0.19),
                (0.50 + sgn * 0.44, 0.42),
            ],
            0.0058, 0.0068, 0.0030, gold_mat, depth_front, depth_back, girdle_thick, y_off=0.0070,
        )
        # Connecting mid S-scroll between center medallion and upper/lower medallion
        _add_crescent_scroll(
            objs, f"{gem_id}_outer_mid_scroll_a_{tag}",
            [
                (0.50 + sgn * 0.05, 0.14),
                (0.50 + sgn * 0.11, 0.23),
                (0.50 + sgn * 0.17, 0.22),
                (0.50 + sgn * 0.21, 0.14),
            ],
            0.0068, 0.0092, 0.0052, gold_mat, depth_front, depth_back, girdle_thick, y_off=0.0078,
        )
        _add_crescent_scroll(
            objs, f"{gem_id}_outer_mid_scroll_b_{tag}",
            [
                (0.50 + sgn * 0.08, 0.09),
                (0.50 + sgn * 0.13, 0.04),
                (0.50 + sgn * 0.18, 0.07),
                (0.50 + sgn * 0.19, 0.12),
            ],
            0.0058, 0.0080, 0.0040, gold_mat, depth_front, depth_back, girdle_thick, y_off=0.0075,
        )

    # 3 ornate sculpted outer starburst medallions matching gem_ametista_t6.png
    _add_crescent_medallion(objs, f"{gem_id}_med_outer_mid", 0.50, 0.13, 1.05, gold_mat, depth_front, depth_back, girdle_thick)
    _add_crescent_medallion(objs, f"{gem_id}_med_outer_top", 0.25, 0.15, 0.80, gold_mat, depth_front, depth_back, girdle_thick)
    _add_crescent_medallion(objs, f"{gem_id}_med_outer_bot", 0.75, 0.15, 0.80, gold_mat, depth_front, depth_back, girdle_thick)

    # --- INNER CONCAVE BEVEL FILIGREE (u in 0.81..0.93, keeping cosmic vortex bright & unobstructed!) ---
    vine_inner = [(0.12 + 0.76 * (k / 16), 0.86 + 0.032 * math.sin(k * 1.15)) for k in range(17)]
    _add_crescent_scroll(objs, f"{gem_id}_inner_vine", vine_inner, 0.0038, 0.0082, 0.0038, gold_mat, depth_front, depth_back, girdle_thick, y_off=0.0068, samples=4)
    _add_crescent_medallion(objs, f"{gem_id}_med_inner_mid", 0.50, 0.86, 0.82, gold_mat, depth_front, depth_back, girdle_thick)

    for sgn, tag in ((-1.0, "top"), (1.0, "bot")):
        _add_crescent_scroll(
            objs, f"{gem_id}_inner_curl_{tag}",
            [
                (0.50 + sgn * 0.06, 0.87),
                (0.50 + sgn * 0.15, 0.81),
                (0.50 + sgn * 0.24, 0.86),
                (0.50 + sgn * 0.30, 0.80),
                (0.50 + sgn * 0.28, 0.74),
            ],
            0.0060, 0.0074, 0.0030, gold_mat, depth_front, depth_back, girdle_thick, y_off=0.0070,
        )

    # --- TINY RAISED GOLD BEADS / PEARLS ALONG OUTER ARC, SCROLL EYES & HORN TIPS ---
    bead_tu = [
        (0.11, 0.16), (0.16, 0.10), (0.33, 0.21), (0.37, 0.07),
        (0.41, 0.22), (0.43, 0.06), (0.57, 0.06), (0.59, 0.22),
        (0.63, 0.07), (0.67, 0.21), (0.84, 0.10), (0.89, 0.16),
        (0.28, 0.80), (0.38, 0.88), (0.62, 0.88), (0.72, 0.80),
        (0.05, 0.32), (0.95, 0.32),
    ]
    for bi, (bt, bu) in enumerate(bead_tu):
        loc = _crescent_surface_pt(bt, bu, -1.0, depth_front, depth_back, girdle_thick, y_offset=0.0085)
        objs.append(P.make_uv_sphere(
            name=f"{gem_id}_bead_{bi}",
            radius=0.0092 if bu < 0.5 else 0.0076,
            segs=10,
            rings=8,
            mat=gold_mat,
            loc=loc,
        ))

    # --- HORN TIP GOLD FILIGREE CAPS (hugging top and bottom points across front-to-back) ---
    for t_end, sgn, tag in ((0.0, 1.0, "top"), (1.0, -1.0, "bot")):
        (hx, hz), _ = _crescent_arc_pair(t_end)
        cap_pts = [
            _crescent_surface_pt(abs(t_end - 0.045), 0.14, -1.0, depth_front, depth_back, girdle_thick, y_offset=0.006),
            Vector((hx + 0.008, -0.012, hz + sgn * 0.006)),
            Vector((hx + 0.014, 0.0, hz + sgn * 0.010)),
            Vector((hx + 0.008, 0.012, hz + sgn * 0.006)),
            _crescent_surface_pt(abs(t_end - 0.045), 0.14, 1.0, depth_front, depth_back, girdle_thick, y_offset=0.006),
        ]
        cap_curve = _catmull_rom(cap_pts, samples_per_seg=5)
        objs.append(P.make_curve_tube(
            name=f"{gem_id}_horn_cap_{tag}",
            points=cap_curve,
            radii=_tapered_radii(len(cap_curve), 0.006, 0.012, 0.006),
            segs=8,
            mat=gold_mat,
            closed=False,
        ))
        objs.append(P.make_uv_sphere(
            name=f"{gem_id}_horn_tip_bead_{tag}",
            radius=0.0125,
            segs=12,
            rings=8,
            mat=gold_mat,
            loc=(hx + 0.014, 0.0, hz + sgn * 0.010),
        ))

    # --- RECESSED BRONZE GIRDLE UNDER-RAIL + BACK GOLD CRADLE VINES (360-degree craft!) ---
    outer_rail = [_crescent_surface_pt(k / 30, 0.0, 1.0, depth_front, depth_back, girdle_thick, y_offset=0.0) for k in range(31)]
    outer_rail = [Vector((p.x - 0.004, 0.006, p.z)) for p in outer_rail]
    inner_rail = [_crescent_surface_pt(k / 24, 1.0, 1.0, depth_front, depth_back, girdle_thick, y_offset=0.0) for k in range(25)]
    inner_rail = [Vector((p.x + 0.004, 0.006, p.z)) for p in inner_rail]
    objs.append(P.make_curve_tube(
        name=f"{gem_id}_bronze_rail_outer",
        points=_dedupe_consecutive(outer_rail),
        radius=0.0085,
        segs=8,
        mat=bronze_mat,
        closed=False,
    ))
    objs.append(P.make_curve_tube(
        name=f"{gem_id}_bronze_rail_inner",
        points=_dedupe_consecutive(inner_rail),
        radius=0.0072,
        segs=8,
        mat=bronze_mat,
        closed=False,
    ))

    # Back-side (+Y) curved gold structural vines bridging outer & inner rails
    _add_crescent_scroll(
        objs, f"{gem_id}_back_spine_outer",
        [(0.08 + 0.84 * (k / 16), 0.16) for k in range(17)],
        0.0045, 0.0095, 0.0045, gold_mat, depth_front, depth_back, girdle_thick, side=1.0, y_off=0.006, samples=4,
    )
    _add_crescent_scroll(
        objs, f"{gem_id}_back_spine_inner",
        [(0.12 + 0.76 * (k / 14), 0.84) for k in range(15)],
        0.0040, 0.0082, 0.0040, gold_mat, depth_front, depth_back, girdle_thick, side=1.0, y_off=0.006, samples=4,
    )
    for idx, bt in enumerate((0.25, 0.50, 0.75)):
        _add_crescent_scroll(
            objs, f"{gem_id}_back_bridge_{idx}",
            [(bt, 0.02), (bt, 0.25), (bt, 0.50), (bt, 0.75), (bt, 0.98)],
            0.0065, 0.0092, 0.0065, gold_mat, depth_front, depth_back, girdle_thick, side=1.0, y_off=0.0065, samples=4,
        )

    return P.export_asset_bundle(
        asset_id=gem_id,
        kind="Gems",
        mesh_objs=objs,
        mat_specs=[gem_spec, _trim_spec(trims["gold"]), _trim_spec(trims["bronze"])],
        target_extent=1.0,
        ref_2d_path=icon_path,
        qa_out_row=QA_DIR / f"row_{gem_id}.png",
        qa_tile=qa_tile,
        qa_samples=qa_samples,
        do_qa=do_qa,
    )


# =============================================================================
# ENTRY POINT
# =============================================================================

BUILDERS = {
    "gem_ametista_t1": build_gem_ametista_t1,
    "gem_ametista_t2": build_gem_ametista_t2,
    "gem_ametista_t3": build_gem_ametista_t3,
    "gem_ametista_t4": build_gem_ametista_t4,
    "gem_ametista_t5": build_gem_ametista_t5,
    "gem_ametista_t6": build_gem_ametista_t6,
}


def main():
    do_qa, only, qa_tile, qa_samples = _parse_cli_args()
    trims = P.ensure_shared_trim_pbr("Gems")
    QA_DIR.mkdir(parents=True, exist_ok=True)

    targets = [gid for gid in ALL_AMETISTA_IDS if (not only or gid in only)]
    if not targets:
        print(f"[build_gems_ametista] No matching IDs for --only={sorted(only)}")
        return

    results = []
    row_paths = []
    for gid in targets:
        res = BUILDERS[gid](trims, do_qa=do_qa, qa_tile=qa_tile, qa_samples=qa_samples)
        results.append(res)
        rp = QA_DIR / f"row_{gid}.png"
        if rp.exists():
            row_paths.append(rp)

    if do_qa:
        # Compose full sheet from any existing row PNGs (supports incremental --only re-runs)
        all_rows = [QA_DIR / f"row_{gid}.png" for gid in ALL_AMETISTA_IDS if (QA_DIR / f"row_{gid}.png").exists()]
        if all_rows:
            P.compose_vertical_sheet(all_rows, QA_SHEET_PATH)
            print(f"[build_gems_ametista] QA sheet composed: {QA_SHEET_PATH} ({len(all_rows)} rows)")

    print(f"[build_gems_ametista] Built {len(results)} amethyst gems successfully.")


if __name__ == "__main__":
    main()
