"""
build_gems_rubi.py
Production Blender 4.0.2 builder for all 6 Ruby (Rubi) socketable gems
matching the 2D reference PNGs in Game/Assets/Resources/Textures/UI/Items/gem_rubi_t{1..6}.png.

Assets built:
  - gem_rubi_t1: Rough natural crimson ruby crystal cluster (1 main + 3 angled side faceted
                 crystal prisms emerging from craggy dielectric basalt host-rock matrix)
  - gem_rubi_t2: Precision oval brilliant cut (36-seg oval, crisp crown+pavilion, 0.005 micro-bevels)
  - gem_rubi_t3: Octagonal/Asscher square emerald step-cut (4 deep concentric step tiers)
  - gem_rubi_t4: Heart-cut crimson ruby with molten golden-lava emissive veins & sculpted
                 gold/bronze corner filigree bezel, shoulder key-caps, and corner bosses
  - gem_rubi_t5: Six-pointed star / hexagram ruby with radiant inner molten sun-orb core,
                 corona ring, sculpted gold flame-claw prongs & double-ribbed valley filigree
  - gem_rubi_t6: Octagonal cosmic sovereign ANU ruby with opulent gold sovereign crown bezel,
                 8 corner claw bosses, 4 cardinal crown cusps with royal violet enamel & glow studs,
                 raised spearhead diamond-chevron crest with inset crimson diamond, & scrollwork arches

Usage:
  blender --background --python BlenderSource/Scripts/build_gems_rubi.py [-- --only gem_rubi_t1,gem_rubi_t4] [--no-qa]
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
QA_SHEET_PATH = QA_DIR / "sheet_rubi.png"
GEM_IDS = [f"gem_rubi_t{t}" for t in range(1, 7)]
RUBY_IOR = 1.77  # Corundum refractive index


# =============================================================================
# SHARED GEOMETRY & SURFACE-CONFORMING HELPERS
# =============================================================================

def _make_faceted_heart_poly(rx: float = 0.48, rz: float = 0.47, n_per_seg: int = 3):
    """
    48-vertex crisp geometric shield-heart contour aligned 1:1 with gem_rubi_t4.png
    (deep top V-cleft, angular faceted upper lobes peaking at (+-0.34, +0.47),
     broad shoulders at (+-0.48, +0.26), tapered straight-faceted lower flanks to sharp tip).
    Returned in CCW order in the X-Z plane centered near (0, 0).
    """
    # Exact keyframe silhouette sampled from cropped gem_rubi_t4.png (right side top-cleft -> bottom tip)
    right_ctrl = [
        (0.000, 0.318),   # top V-cleft center
        (0.115, 0.376),
        (0.235, 0.432),
        (0.328, 0.470),   # upper-right lobe peak (inner bevel)
        (0.354, 0.465),   # upper-right lobe peak (outer bevel)
        (0.415, 0.382),
        (0.472, 0.286),
        (0.480, 0.252),   # widest shoulder
        (0.448, 0.175),
        (0.388, 0.030),
        (0.305, -0.132),
        (0.200, -0.288),
        (0.092, -0.408),
        (0.018, -0.468),
    ]
    # Build CCW loop: cleft -> left lobe -> left shoulder -> bottom tip -> right shoulder -> right lobe
    raw = [(0.0, 0.318)]
    for x, z in right_ctrl[1:]:
        raw.append((-x, z))
    raw.append((0.0, -0.470))
    for x, z in reversed(right_ctrl[1:]):
        raw.append((x, z))

    # Lightly subdivide long straight flanks while preserving crisp angular silhouette
    sx, sz = rx / 0.48, rz / 0.47
    pts = [(x * sx, z * sz) for (x, z) in raw]
    if n_per_seg > 1 and len(pts) < 48:
        # Collect edge indices sorted longest-first in symmetric pairs to stay crisp & symmetric
        m = len(pts)
        edges = sorted(
            [(math.hypot(pts[(i + 1) % m][0] - pts[i][0], pts[(i + 1) % m][1] - pts[i][1]), i) for i in range(m)],
            reverse=True,
        )
        split_set = set()
        need = 48 - m
        for _, ei in edges:
            if len(split_set) >= need:
                break
            split_set.add(ei)
        refined = []
        for i in range(m):
            p0 = pts[i]
            refined.append(p0)
            if i in split_set:
                p1 = pts[(i + 1) % m]
                refined.append(((p0[0] + p1[0]) * 0.5, (p0[1] + p1[1]) * 0.5))
        pts = refined

    # Deduplicate any near-coincident consecutive points
    cleaned = []
    for p in pts:
        if not cleaned or math.hypot(p[0] - cleaned[-1][0], p[1] - cleaned[-1][1]) > 1e-4:
            cleaned.append(p)
    if len(cleaned) > 2 and math.hypot(cleaned[0][0] - cleaned[-1][0], cleaned[0][1] - cleaned[-1][1]) <= 1e-4:
        cleaned.pop()
    return cleaned


def _poly_radial_s(x: float, z: float, poly_2d, center=(0.0, 0.0)) -> float:
    """
    Compute exact radial fraction s (0 at center, 1.0 on poly_2d boundary) for point (x, z).
    Works cleanly for convex and star-shaped polygons (octagon, star, heart).
    """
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
        if t > 1e-6 and -1e-6 <= u <= 1.0 + 1e-6:
            if best_t is None or t < best_t:
                best_t = t

    if best_t is None or best_t <= 1e-6:
        return 1.0
    return 1.0 / best_t


def _gem_front_y(
    s: float,
    depth_front: float,
    table_scale: float,
    crown_mid_scale: float,
    crown_mid_y: float,
    girdle_thick: float,
) -> float:
    """Return exact Y coordinate on the front crown/table/girdle surface of make_cut_gem()."""
    y_table = -depth_front
    y_mid = -depth_front * crown_mid_y
    y_girdle = -girdle_thick * 0.5
    if s <= table_scale:
        # Match subtle center table fan height (-depth_front - 0.006 at center)
        f = s / max(table_scale, 1e-5)
        return y_table - 0.006 * (1.0 - f)
    if s <= crown_mid_scale:
        t = (s - table_scale) / max(crown_mid_scale - table_scale, 1e-5)
        return y_table + (y_mid - y_table) * t
    if s <= 1.0:
        t = (s - crown_mid_scale) / max(1.0 - crown_mid_scale, 1e-5)
        return y_mid + (y_girdle - y_mid) * t
    return y_girdle + 0.012


def _gem_back_y(
    s: float,
    depth_back: float,
    pav_mid_scale: float,
    pav_mid_y: float,
    culet_scale: float,
    girdle_thick: float,
) -> float:
    """Return exact Y coordinate on the back pavilion/girdle surface of make_cut_gem()."""
    y_girdle = girdle_thick * 0.5
    y_mid = depth_back * pav_mid_y
    y_culet = depth_back
    if s >= 1.0:
        return y_girdle
    if s >= pav_mid_scale:
        t = (1.0 - s) / max(1.0 - pav_mid_scale, 1e-5)
        return y_girdle + (y_mid - y_girdle) * t
    if s >= culet_scale:
        t = (pav_mid_scale - s) / max(pav_mid_scale - culet_scale, 1e-5)
        return y_mid + (y_culet - y_mid) * t
    return y_culet + 0.008


def _sample_polyline_on_crown(
    pts_xz,
    poly_2d,
    depth_front: float,
    table_scale: float,
    crown_mid_scale: float,
    crown_mid_y: float,
    girdle_thick: float,
    y_lift: float = 0.008,
    center=(0.0, 0.0),
):
    """Project a 2D polyline (x, z) onto the gem front crown surface lifted outward by y_lift."""
    out = []
    for (x, z) in pts_xz:
        s = _poly_radial_s(x, z, poly_2d, center=center)
        yy = _gem_front_y(s, depth_front, table_scale, crown_mid_scale, crown_mid_y, girdle_thick) - y_lift
        out.append((x, yy, z))
    return out


def _sample_polyline_on_pavilion(
    pts_xz,
    poly_2d,
    depth_back: float,
    pav_mid_scale: float,
    pav_mid_y: float,
    culet_scale: float,
    girdle_thick: float,
    y_lift: float = 0.008,
    center=(0.0, 0.0),
):
    """Project a 2D polyline (x, z) onto the gem rear pavilion surface lifted outward by y_lift."""
    out = []
    for (x, z) in pts_xz:
        s = _poly_radial_s(x, z, poly_2d, center=center)
        yy = _gem_back_y(s, depth_back, pav_mid_scale, pav_mid_y, culet_scale, girdle_thick) + y_lift
        out.append((x, yy, z))
    return out


def _make_surface_plate(
    name: str,
    poly_front_xz,
    y_front_fn,
    thickness: float = 0.016,
    mat=None,
    flat_shade: bool = True,
    bevel_w: float = 0.0025,
    uv_scale: float = 2.6,
):
    """
    Build a closed, manifold 3D solid plate conforming to a curved/faceted front surface heightfield.
    Use only for convex/star-shaped polygons (triangles, convex inlays).
    """
    bm = bmesh.new()
    n = len(poly_front_xz)
    cx = sum(p[0] for p in poly_front_xz) / n
    cz = sum(p[1] for p in poly_front_xz) / n
    cy_f = y_front_fn(cx, cz)

    f_verts = [bm.verts.new((x, y_front_fn(x, z), z)) for (x, z) in poly_front_xz]
    b_verts = [bm.verts.new((x, y_front_fn(x, z) + thickness, z)) for (x, z) in poly_front_xz]
    cf = bm.verts.new((cx, cy_f, cz))
    cb = bm.verts.new((cx, cy_f + thickness, cz))

    for i in range(n):
        j = (i + 1) % n
        bm.faces.new((cf, f_verts[j], f_verts[i]))
        bm.faces.new((cb, b_verts[i], b_verts[j]))
        bm.faces.new((f_verts[i], f_verts[j], b_verts[j], b_verts[i]))

    obj = P._finalize_bmesh(name, bm, mat=mat, flat_shade=flat_shade)
    if bevel_w > 0:
        P.apply_bevel(obj, width=bevel_w, segments=1, angle_limit_deg=35.0)
    P.assign_box_uv(obj, scale=uv_scale)
    return obj


def _make_surface_strip(
    name: str,
    outer_xz,
    inner_xz,
    y_front_fn,
    thickness: float = 0.018,
    mat=None,
    flat_shade: bool = True,
    bevel_w: float = 0.002,
    uv_scale: float = 2.6,
):
    """
    Build a closed, manifold solid quad/tri strip between matched outer_xz and inner_xz curves
    (handles shared apex when outer_xz[0] == inner_xz[0]). Guarantees zero concave centroid folds.
    """
    assert len(outer_xz) == len(inner_xz) and len(outer_xz) >= 3
    bm = bmesh.new()
    m = len(outer_xz)
    shared_start = math.hypot(outer_xz[0][0] - inner_xz[0][0], outer_xz[0][1] - inner_xz[0][1]) < 1e-5

    fo = [bm.verts.new((x, y_front_fn(x, z), z)) for (x, z) in outer_xz]
    bo = [bm.verts.new((x, y_front_fn(x, z) + thickness, z)) for (x, z) in outer_xz]
    fi = [fo[0]] if shared_start else [bm.verts.new((inner_xz[0][0], y_front_fn(*inner_xz[0]), inner_xz[0][1]))]
    bi = [bo[0]] if shared_start else [bm.verts.new((inner_xz[0][0], y_front_fn(*inner_xz[0]) + thickness, inner_xz[0][1]))]
    for k in range(1, m):
        x, z = inner_xz[k]
        fi.append(bm.verts.new((x, y_front_fn(x, z), z)))
        bi.append(bm.verts.new((x, y_front_fn(x, z) + thickness, z)))

    for k in range(m - 1):
        if k == 0 and shared_start:
            bm.faces.new((fo[0], fo[1], fi[1]))
            bm.faces.new((bo[0], bi[1], bo[1]))
            bm.faces.new((fo[0], fo[1], bo[1], bo[0]))
            bm.faces.new((fi[1], fo[0], bo[0], bi[1]))
        else:
            bm.faces.new((fo[k], fo[k + 1], fi[k + 1], fi[k]))
            bm.faces.new((bo[k], bi[k], bi[k + 1], bo[k + 1]))
            bm.faces.new((fo[k], fo[k + 1], bo[k + 1], bo[k]))
            bm.faces.new((fi[k + 1], fi[k], bi[k], bi[k + 1]))

    if not shared_start:
        bm.faces.new((fi[0], fo[0], bo[0], bi[0]))
    bm.faces.new((fo[-1], fi[-1], bi[-1], bo[-1]))

    obj = P._finalize_bmesh(name, bm, mat=mat, flat_shade=flat_shade)
    if bevel_w > 0:
        P.apply_bevel(obj, width=bevel_w, segments=1, angle_limit_deg=35.0)
    P.assign_box_uv(obj, scale=uv_scale)
    return obj


def _make_gem_material(
    gid: str,
    pbr: dict,
    roughness: float,
    coat_weight: float = 0.90,
    emission_strength: float = 1.0,
    bump_strength: float = 0.65,
    unity_emission_color=(1.15, 0.45, 0.22),
    unity_smoothness: float = 0.94,
    unity_clear_coat: float = 0.90,
):
    mat_name = f"Mat_Gems_{gid}"
    bmat = P.make_blender_pbr_mat(
        name=mat_name,
        albedo_path=pbr["albedo"],
        normal_path=pbr["normal"],
        metallic_path=pbr["metallic"],
        emissive_path=pbr["emissive"],
        base_color=(1.0, 1.0, 1.0, 1.0),
        emission_strength=emission_strength,
        metallic=0.0,
        roughness=roughness,
        ior=RUBY_IOR,
        transmission=0.0,
        coat_weight=coat_weight,
        bump_strength=bump_strength,
    )
    uspec = P.register_unity_mat_spec(
        mat_name=mat_name,
        kind="Gems",
        albedo_guid=pbr["albedo_guid"],
        normal_guid=pbr["normal_guid"],
        metallic_guid=pbr["metallic_guid"],
        emissive_guid=pbr["emissive_guid"],
        base_color=(1.0, 1.0, 1.0, 1.0),
        emission_color=unity_emission_color,
        metallic=0.0,
        smoothness=unity_smoothness,
        bump_scale=bump_strength * 1.15,
        clear_coat_mask=unity_clear_coat,
    )
    return bmat, uspec


def _trim_spec(trim_info: dict) -> dict:
    return P.register_unity_mat_spec(
        mat_name=trim_info["mat_name"],
        kind="Gems",
        existing_mat_guid=trim_info["mat_guid"],
    )


def _export_gem(gid: str, mesh_objs, mat_specs, ref_icon: Path, do_qa: bool):
    return P.export_asset_bundle(
        asset_id=gid,
        kind="Gems",
        mesh_objs=mesh_objs,
        mat_specs=mat_specs,
        target_extent=1.0,
        ref_2d_path=ref_icon,
        qa_out_row=QA_DIR / f"row_{gid}.png",
        qa_tile=260,
        qa_samples=10,
        do_qa=do_qa,
    )


def _assign_shared_planar_uv(objs, pad: float = 0.03):
    """Project X,Z across the combined bbox of multiple ruby objects so one 2D icon maps seamlessly."""
    xs, zs = [], []
    for o in objs:
        for v in o.data.vertices:
            wco = o.matrix_world @ v.co
            xs.append(wco.x)
            zs.append(wco.z)
    bbox = (min(xs), max(xs), min(zs), max(zs))
    for o in objs:
        P.assign_front_planar_uv(o, pad=pad, fit_square=True, bbox_override=bbox)


def _mirror_xz(pts, flip_x: bool = False, flip_z: bool = False):
    sx = -1.0 if flip_x else 1.0
    sz = -1.0 if flip_z else 1.0
    return [(x * sx, z * sz) for (x, z) in pts]


def _rot_2d(pts, deg: float):
    r = math.radians(deg)
    ca, sa = math.cos(r), math.sin(r)
    return [(x * ca - z * sa, x * sa + z * ca) for (x, z) in pts]


def _taper_radii(n: int, r_start: float, r_end: float, bulge: float = 0.0):
    if n <= 1:
        return [r_start]
    out = []
    for i in range(n):
        t = i / (n - 1)
        r = r_start + (r_end - r_start) * t + bulge * math.sin(t * math.pi)
        out.append(max(0.002, r))
    return out


# =============================================================================
# T1: ROUGH NATURAL CRIMSON RUBY CRYSTAL CLUSTER
# =============================================================================

def build_gem_rubi_t1(trims: dict, do_qa: bool = True) -> dict:
    gid = "gem_rubi_t1"
    icon = P.UI_GEMS_DIR / f"{gid}.png"
    P.reset_scene()

    pbr = P.build_gem_pbr_from_icon(
        gid, icon,
        size=512,
        emissive_thresh=0.58,
        emissive_boost=1.08,
        smooth_base=216,
        smooth_rough=92,
        is_rough_raw=True,
        normal_strength=4.2,
        saturation=1.18,
        contrast=1.12,
        border_pad=0.03,
    )
    gem_mat, gem_spec = _make_gem_material(
        gid, pbr,
        roughness=0.14,
        coat_weight=0.88,
        emission_strength=0.95,
        bump_strength=0.95,
        unity_emission_color=(1.15, 0.54, 0.24),
        unity_smoothness=0.78,
        unity_clear_coat=0.60,
    )
    rock_mat = P.make_mat_from_trim(trims["rock_matrix"])

    # 1 main tall faceted crimson spire leaning slightly right (+18 deg) matching gem_rubi_t1.png
    spire_main = P.make_crystal_prism(
        f"{gid}_spire_main",
        sides=7, radius=0.215, height=0.58, tip_h=0.27,
        base_taper=0.88, tip_skew=(0.030, -0.020), seed=101,
        mat=gem_mat, loc=(-0.10, 0.00, -0.34), rot_deg=(4.0, 18.0, 10.0),
    )
    # 3 angled side spires forming natural cluster silhouette & full 360-degree mass
    spire_right = P.make_crystal_prism(
        f"{gid}_spire_right",
        sides=6, radius=0.115, height=0.45, tip_h=0.17,
        base_taper=0.80, tip_skew=(-0.012, -0.018), seed=202,
        mat=gem_mat, loc=(0.08, -0.028, -0.38), rot_deg=(-5.0, 22.0, -16.0),
    )
    spire_left = P.make_crystal_prism(
        f"{gid}_spire_left",
        sides=6, radius=0.108, height=0.33, tip_h=0.13,
        base_taper=0.85, tip_skew=(-0.018, 0.010), seed=303,
        mat=gem_mat, loc=(-0.29, 0.018, -0.18), rot_deg=(6.0, 16.0, 12.0),
    )
    spire_root = P.make_crystal_prism(
        f"{gid}_spire_root",
        sides=6, radius=0.122, height=0.22, tip_h=0.10,
        base_taper=0.82, tip_skew=(0.012, 0.014), seed=404,
        mat=gem_mat, loc=(-0.04, 0.045, -0.17), rot_deg=(16.0, 168.0, -10.0),
    )
    spires = [spire_main, spire_right, spire_left, spire_root]

    # Craggy dielectric basalt host-rock base cradling the lower-left and rear-bottom cluster
    rocks = [
        P.make_rock_matrix(
            f"{gid}_rock_left",
            scale_xyz=(0.155, 0.145, 0.125), seed=71, subdivisions=3,
            mat=rock_mat, loc=(-0.22, -0.055, -0.18), rot_deg=(14.0, -22.0, 18.0),
        ),
        P.make_rock_matrix(
            f"{gid}_rock_base",
            scale_xyz=(0.175, 0.140, 0.112), seed=83, subdivisions=3,
            mat=rock_mat, loc=(-0.09, -0.030, -0.32), rot_deg=(-8.0, 15.0, -12.0),
        ),
        P.make_rock_matrix(
            f"{gid}_rock_rear",
            scale_xyz=(0.155, 0.135, 0.115), seed=97, subdivisions=3,
            mat=rock_mat, loc=(0.04, 0.085, -0.27), rot_deg=(20.0, 12.0, 24.0),
        ),
        P.make_rock_matrix(
            f"{gid}_rock_chip",
            scale_xyz=(0.092, 0.082, 0.078), seed=109, subdivisions=2,
            mat=rock_mat, loc=(0.01, -0.095, -0.34), rot_deg=(-14.0, -18.0, 28.0),
        ),
    ]

    # Map the 2D reference across the full cluster extent so upper crimson & lower fiery amber align 1:1
    bpy.context.view_layer.update()
    xs, zs = [], []
    for o in spires + rocks:
        for v in o.data.vertices:
            wco = o.matrix_world @ v.co
            xs.append(wco.x)
            zs.append(wco.z)
    cluster_bbox = (min(xs), max(xs), min(zs), max(zs))
    for s in spires:
        P.assign_front_planar_uv(s, pad=0.03, fit_square=True, bbox_override=cluster_bbox)

    return _export_gem(gid, spires + rocks, [gem_spec, _trim_spec(trims["rock_matrix"])], icon, do_qa)


# =============================================================================
# T2: PRECISION OVAL BRILLIANT CUT
# =============================================================================

def build_gem_rubi_t2(trims: dict, do_qa: bool = True) -> dict:
    gid = "gem_rubi_t2"
    icon = P.UI_GEMS_DIR / f"{gid}.png"
    P.reset_scene()

    pbr = P.build_gem_pbr_from_icon(
        gid, icon,
        size=512,
        emissive_thresh=0.72,
        emissive_boost=0.88,
        smooth_base=244,
        smooth_rough=192,
        is_rough_raw=False,
        normal_strength=2.6,
        saturation=1.18,
        contrast=1.10,
        border_pad=0.03,
    )
    gem_mat, gem_spec = _make_gem_material(
        gid, pbr,
        roughness=0.06,
        coat_weight=0.92,
        emission_strength=0.68,
        bump_strength=0.55,
        unity_emission_color=(1.05, 0.36, 0.18),
        unity_smoothness=0.96,
        unity_clear_coat=0.94,
    )

    oval_poly = P.poly_oval(n=36, rx=0.36, rz=0.50)
    body = P.make_cut_gem(
        f"{gid}_body",
        oval_poly,
        depth_front=0.16,
        depth_back=0.28,
        table_scale=0.56,
        crown_mid_scale=0.82,
        crown_mid_y=0.54,
        pav_mid_scale=0.66,
        pav_mid_y=0.56,
        girdle_thick=0.038,
        culet_scale=0.04,
        back_is_dome=False,
        mat=gem_mat,
        flat_shade=True,
        bevel_w=0.005,
        step_tiers=0,
        twist_deg=0.0,
    )
    return _export_gem(gid, [body], [gem_spec], icon, do_qa)


# =============================================================================
# T3: OCTAGONAL / ASSCHER SQUARE EMERALD STEP-CUT (4 STEP TIERS)
# =============================================================================

def build_gem_rubi_t3(trims: dict, do_qa: bool = True) -> dict:
    gid = "gem_rubi_t3"
    icon = P.UI_GEMS_DIR / f"{gid}.png"
    P.reset_scene()

    pbr = P.build_gem_pbr_from_icon(
        gid, icon,
        size=512,
        emissive_thresh=0.50,
        emissive_boost=1.12,
        smooth_base=242,
        smooth_rough=186,
        is_rough_raw=False,
        normal_strength=2.8,
        saturation=1.16,
        contrast=1.10,
        border_pad=0.03,
    )
    gem_mat, gem_spec = _make_gem_material(
        gid, pbr,
        roughness=0.06,
        coat_weight=0.92,
        emission_strength=0.86,
        bump_strength=0.55,
        unity_emission_color=(1.18, 0.42, 0.14),
        unity_smoothness=0.95,
        unity_clear_coat=0.92,
    )

    # Measured from gem_rubi_t3.png: cardinal edges ~54% span, 45-deg chamfers ~23% -> ch=0.19 on rx=0.43
    asscher_poly = P.poly_chamfer_rect(rx=0.43, rz=0.43, ch=0.19)
    body = P.make_cut_gem(
        f"{gid}_body",
        asscher_poly,
        depth_front=0.19,
        depth_back=0.29,
        table_scale=0.42,
        girdle_thick=0.044,
        culet_scale=0.04,
        back_is_dome=False,
        mat=gem_mat,
        flat_shade=True,
        bevel_w=0.005,
        step_tiers=4,
    )
    return _export_gem(gid, [body], [gem_spec], icon, do_qa)


# =============================================================================
# T4: HEART-CUT CRIMSON RUBY + MOLTEN LAVA VEINS + GOLD/BRONZE FILIGREE BEZEL
# =============================================================================

def build_gem_rubi_t4(trims: dict, do_qa: bool = True) -> dict:
    gid = "gem_rubi_t4"
    icon = P.UI_GEMS_DIR / f"{gid}.png"
    P.reset_scene()

    pbr = P.build_gem_pbr_from_icon(
        gid, icon,
        size=512,
        emissive_thresh=0.45,
        emissive_boost=1.85,
        smooth_base=240,
        smooth_rough=170,
        is_rough_raw=False,
        normal_strength=3.6,
        saturation=1.18,
        contrast=1.14,
        border_pad=0.03,
    )
    gem_mat, gem_spec = _make_gem_material(
        gid, pbr,
        roughness=0.07,
        coat_weight=0.90,
        emission_strength=1.55,
        bump_strength=0.72,
        unity_emission_color=(1.55, 0.88, 0.25),
        unity_smoothness=0.94,
        unity_clear_coat=0.90,
    )
    gold_mat = P.make_mat_from_trim(trims["gold"])
    bronze_mat = P.make_mat_from_trim(trims["bronze"])

    heart_poly = _make_faceted_heart_poly(rx=0.48, rz=0.47)
    center = (0.0, 0.08)
    df, db = 0.16, 0.25
    ts, cms, cmy = 0.58, 0.80, 0.55
    pms, pmy, cs = 0.66, 0.58, 0.04
    gt = 0.044

    body = P.make_cut_gem(
        f"{gid}_body",
        heart_poly,
        depth_front=df,
        depth_back=db,
        table_scale=ts,
        crown_mid_scale=cms,
        crown_mid_y=cmy,
        pav_mid_scale=pms,
        pav_mid_y=pmy,
        girdle_thick=gt,
        culet_scale=cs,
        back_is_dome=False,
        mat=gem_mat,
        flat_shade=True,
        bevel_w=0.005,
        center_offset=center,
    )

    objs = [body]

    def crown_pts(pts_xz, lift=0.009):
        return _sample_polyline_on_crown(pts_xz, heart_poly, df, ts, cms, cmy, gt, y_lift=lift, center=center)

    def back_pts(pts_xz, lift=0.009):
        return _sample_polyline_on_pavilion(pts_xz, heart_poly, db, pms, pmy, cs, gt, y_lift=lift, center=center)

    # Full perimeter structural bronze under-bezel gripping girdle (gives crisp metal thickness from 3/4 & back)
    objs.append(P.make_bezel_frame(
        f"{gid}_bronze_girdle",
        heart_poly, radius=0.015, y_pos=0.014, scale_xz=1.008, minor_seg=10,
        mat=bronze_mat, closed=True, depth_scale=1.35,
    ))

    # Top V-cleft double-ribbed gold chevron collar wrapping the heart cleft
    v_outer_xz = [(-0.232, 0.415), (-0.118, 0.358), (0.0, 0.298), (0.118, 0.358), (0.232, 0.415)]
    objs.append(P.make_curve_tube(
        f"{gid}_cleft_gold_outer",
        crown_pts(v_outer_xz, lift=0.011),
        radii=_taper_radii(len(v_outer_xz), 0.006, 0.006, bulge=0.009),
        segs=10, mat=gold_mat, closed=False, depth_scale=1.35,
    ))
    v_inner_xz = [(-0.180, 0.355), (-0.090, 0.305), (0.0, 0.246), (0.090, 0.305), (0.180, 0.355)]
    objs.append(P.make_curve_tube(
        f"{gid}_cleft_gold_inner",
        crown_pts(v_inner_xz, lift=0.010),
        radii=_taper_radii(len(v_inner_xz), 0.0045, 0.0045, bulge=0.0065),
        segs=8, mat=gold_mat, closed=False, depth_scale=1.25,
    ))

    # Left & Right upper-lobe geometric corner shoulder caps, inlaid key-frames, & stepped flank rails
    for side_idx, sign in enumerate((-1.0, 1.0)):
        tag = "L" if sign < 0 else "R"

        # Segmented gold outer shoulder cap (hugging lobe peak -> outer shoulder corner)
        cap_xz = _mirror_xz([
            (0.285, 0.448), (0.340, 0.470), (0.415, 0.382), (0.478, 0.258), (0.438, 0.165)
        ], flip_x=(sign < 0))
        objs.append(P.make_bezel_frame(
            f"{gid}_shoulder_cap_{tag}",
            cap_xz, radius=0.014, y_pos=-0.018, scale_xz=1.012, minor_seg=10,
            mat=gold_mat, closed=False, depth_scale=1.45,
        ))

        # Geometric square/diamond key-frame bezel on each upper lobe face (matches t4 PNG corner motifs)
        key_frame_xz = _mirror_xz([
            (0.320, 0.412), (0.386, 0.336), (0.352, 0.268), (0.286, 0.332)
        ], flip_x=(sign < 0))
        objs.append(P.make_curve_tube(
            f"{gid}_corner_keyframe_{tag}",
            crown_pts(key_frame_xz, lift=0.011),
            radius=0.0082, segs=8, mat=gold_mat, closed=True, depth_scale=1.25,
        ))

        # Tiny beveled gold corner boss seated on the upper-lobe peak & inner corner key center
        peak_y = _gem_front_y(1.0, df, ts, cms, cmy, gt) - 0.008
        objs.append(P.make_beveled_box(
            f"{gid}_lobe_boss_{tag}",
            size=(0.036, 0.030, 0.032), bevel=0.006, segs=2, mat=gold_mat,
            loc=(sign * 0.340, peak_y, 0.464), rot_deg=(0.0, sign * 28.0, 0.0),
        ))
        inner_x, inner_z = sign * 0.336, 0.338
        inner_s = _poly_radial_s(inner_x, inner_z, heart_poly, center=center)
        inner_y = _gem_front_y(inner_s, df, ts, cms, cmy, gt) - 0.012
        objs.append(P.make_beveled_box(
            f"{gid}_key_boss_{tag}",
            size=(0.024, 0.020, 0.024), bevel=0.004, segs=2, mat=bronze_mat,
            loc=(inner_x, inner_y, inner_z), rot_deg=(0.0, sign * 40.0, 0.0),
        ))

        # Sweeping stepped double lower-flank gold rail seated cleanly on the front crown bevel (s~0.95)
        flank_outer_xz = _mirror_xz([
            (0.432, 0.192), (0.372, 0.044), (0.296, -0.112), (0.196, -0.264), (0.088, -0.388), (0.008, -0.446)
        ], flip_x=(sign < 0))
        objs.append(P.make_curve_tube(
            f"{gid}_flank_gold_outer_{tag}",
            crown_pts(flank_outer_xz, lift=0.011),
            radii=_taper_radii(len(flank_outer_xz), 0.011, 0.009, bulge=0.003),
            segs=10, mat=gold_mat, closed=False, depth_scale=1.35,
        ))
        # Inner stepped geometric key-shoulder rail (exact jog visible midway on gem_rubi_t4.png)
        flank_inner_xz = _mirror_xz([
            (0.405, 0.140), (0.356, 0.020), (0.285, -0.042), (0.242, -0.128), (0.155, -0.262), (0.052, -0.392)
        ], flip_x=(sign < 0))
        objs.append(P.make_curve_tube(
            f"{gid}_flank_gold_inner_{tag}",
            crown_pts(flank_inner_xz, lift=0.012),
            radii=_taper_radii(len(flank_inner_xz), 0.007, 0.0055, bulge=0.002),
            segs=8, mat=gold_mat, closed=False, depth_scale=1.20,
        ))

        # Rear pavilion structural bronze rib converging to culet for ornate back view
        rear_rib_xz = _mirror_xz([(0.340, 0.455), (0.220, 0.280), (0.065, 0.125)], flip_x=(sign < 0))
        objs.append(P.make_curve_tube(
            f"{gid}_rear_rib_top_{tag}",
            back_pts(rear_rib_xz, lift=0.008),
            radii=[0.011, 0.010, 0.008], segs=8, mat=bronze_mat, closed=False, depth_scale=1.25,
        ))
        rear_rib_low_xz = _mirror_xz([(0.440, 0.210), (0.240, 0.140), (0.075, 0.095)], flip_x=(sign < 0))
        objs.append(P.make_curve_tube(
            f"{gid}_rear_rib_side_{tag}",
            back_pts(rear_rib_low_xz, lift=0.008),
            radii=[0.010, 0.009, 0.007], segs=8, mat=bronze_mat, closed=False, depth_scale=1.20,
        ))

    # Bottom tip gold cradle cap + beveled tip boss + rear spine to culet
    tip_cap_xz = [(-0.115, -0.382), (-0.048, -0.445), (0.0, -0.478), (0.048, -0.445), (0.115, -0.382)]
    objs.append(P.make_bezel_frame(
        f"{gid}_tip_cap",
        tip_cap_xz, radius=0.014, y_pos=-0.016, scale_xz=1.01, minor_seg=10,
        mat=gold_mat, closed=False, depth_scale=1.45,
    ))
    objs.append(P.make_beveled_box(
        f"{gid}_tip_boss",
        size=(0.036, 0.036, 0.036), bevel=0.006, segs=2, mat=gold_mat,
        loc=(0.0, -0.020, -0.474), rot_deg=(0.0, 45.0, 0.0),
    ))
    objs.append(P.make_curve_tube(
        f"{gid}_rear_spine_bot",
        back_pts([(0.0, -0.455), (0.0, -0.220), (0.0, 0.030)], lift=0.008),
        radii=[0.012, 0.011, 0.009], segs=8, mat=bronze_mat, closed=False, depth_scale=1.25,
    ))
    # Rear culet rosette collar
    objs.append(P.make_torus_ring(
        f"{gid}_rear_rosette",
        major_r=0.072, minor_r=0.011, major_seg=32, minor_seg=10,
        mat=gold_mat, loc=(0.0, db * 0.88, center[1]),
    ))

    mat_specs = [gem_spec, _trim_spec(trims["gold"]), _trim_spec(trims["bronze"])]
    return _export_gem(gid, objs, mat_specs, icon, do_qa)


# =============================================================================
# T5: SIX-POINTED STAR / HEXAGRAM RUBY + SUN-ORB CORE + GOLD FLAME-CLAW PRONGS
# =============================================================================

def build_gem_rubi_t5(trims: dict, do_qa: bool = True) -> dict:
    gid = "gem_rubi_t5"
    icon = P.UI_GEMS_DIR / f"{gid}.png"
    P.reset_scene()

    pbr = P.build_gem_pbr_from_icon(
        gid, icon,
        size=512,
        emissive_thresh=0.46,
        emissive_boost=1.65,
        smooth_base=240,
        smooth_rough=165,
        is_rough_raw=False,
        normal_strength=3.4,
        saturation=1.20,
        contrast=1.14,
        border_pad=0.03,
    )
    gem_mat, gem_spec = _make_gem_material(
        gid, pbr,
        roughness=0.07,
        coat_weight=0.92,
        emission_strength=1.35,
        bump_strength=0.68,
        unity_emission_color=(1.50, 0.68, 0.18),
        unity_smoothness=0.95,
        unity_clear_coat=0.92,
    )
    gold_mat = P.make_mat_from_trim(trims["gold"])
    bronze_mat = P.make_mat_from_trim(trims["bronze"])

    # Dedicated incandescent solar core & fiery corona materials
    sun_mat_name = f"Mat_Gems_{gid}_sun_core"
    sun_mat = P.make_blender_pbr_mat(
        name=sun_mat_name,
        base_color=(0.95, 0.26, 0.03, 1.0),
        emission_color=(1.0, 0.30, 0.04),
        emission_strength=1.75,
        metallic=0.0,
        roughness=0.16,
        ior=1.55,
        coat_weight=0.65,
    )
    sun_spec = P.register_unity_mat_spec(
        mat_name=sun_mat_name,
        kind="Gems",
        base_color=(0.95, 0.26, 0.03, 1.0),
        emission_color=(1.9, 0.52, 0.08),
        metallic=0.0,
        smoothness=0.88,
        clear_coat_mask=0.65,
    )

    corona_mat_name = f"Mat_Gems_{gid}_corona"
    corona_mat = P.make_blender_pbr_mat(
        name=corona_mat_name,
        base_color=(1.0, 0.40, 0.08, 1.0),
        emission_color=(1.0, 0.34, 0.04),
        emission_strength=2.2,
        metallic=0.0,
        roughness=0.22,
        ior=1.50,
        coat_weight=0.40,
    )
    corona_spec = P.register_unity_mat_spec(
        mat_name=corona_mat_name,
        kind="Gems",
        base_color=(1.0, 0.40, 0.08, 1.0),
        emission_color=(1.85, 0.65, 0.10),
        metallic=0.0,
        smoothness=0.78,
        clear_coat_mask=0.40,
    )

    outer_r, inner_r = 0.50, 0.30
    star_poly = P.poly_star(points=6, outer_r=outer_r, inner_r=inner_r, rot_deg=90.0)
    df, db = 0.16, 0.24
    ts, cms, cmy = 0.58, 0.80, 0.54
    pms, pmy, cs = 0.66, 0.56, 0.05
    gt = 0.044

    body = P.make_cut_gem(
        f"{gid}_body",
        star_poly,
        depth_front=df,
        depth_back=db,
        table_scale=ts,
        crown_mid_scale=cms,
        crown_mid_y=cmy,
        pav_mid_scale=pms,
        pav_mid_y=pmy,
        girdle_thick=gt,
        culet_scale=cs,
        back_is_dome=False,
        mat=gem_mat,
        flat_shade=True,
        bevel_w=0.005,
    )

    objs = [body]

    # Radiant molten sun-orb core (slightly proud front cabochon + rear core + fiery corona torus)
    objs.append(P.make_uv_sphere(
        f"{gid}_sun_orb_front",
        radius=0.106, segs=32, rings=20, mat=sun_mat,
        loc=(0.0, -0.145, 0.0), scale=(1.0, 0.72, 1.0),
    ))
    objs.append(P.make_torus_ring(
        f"{gid}_sun_corona_front",
        major_r=0.116, minor_r=0.009, major_seg=48, minor_seg=12,
        mat=corona_mat, loc=(0.0, -0.166, 0.0),
    ))
    objs.append(P.make_uv_sphere(
        f"{gid}_sun_orb_back",
        radius=0.088, segs=24, rings=16, mat=sun_mat,
        loc=(0.0, 0.205, 0.0), scale=(1.0, 0.65, 1.0),
    ))

    # Double-ribbed sculpted gold hexagram bezel & rear bronze structural collar
    objs.append(P.make_bezel_frame(
        f"{gid}_outer_bezel",
        star_poly, radius=0.015, y_pos=-0.004, scale_xz=1.012, minor_seg=10,
        mat=gold_mat, closed=True, depth_scale=1.40,
    ))
    objs.append(P.make_bezel_frame(
        f"{gid}_inner_filigree",
        star_poly, radius=0.0085, y_pos=-0.068, scale_xz=0.915, minor_seg=8,
        mat=gold_mat, closed=True, depth_scale=1.18,
    ))
    objs.append(P.make_bezel_frame(
        f"{gid}_bronze_backing",
        star_poly, radius=0.012, y_pos=0.022, scale_xz=1.006, minor_seg=8,
        mat=bronze_mat, closed=True, depth_scale=1.30,
    ))

    # 6 sculpted gold tip-ridge spear claws (at 90, 150, 210, 270, 330, 30 deg)
    # and 6 sculpted valley flame-claw curves + cusp bosses (at 120, 180, 240, 300, 0, 60 deg)
    for k in range(6):
        tip_deg = 90.0 + k * 60.0
        val_deg = tip_deg + 30.0
        tr = math.radians(tip_deg)
        vr = math.radians(val_deg)

        # Front gold ridge claw clasping outer tip radially inward onto star crown facet
        tip_front_xz = [
            (math.cos(tr) * (outer_r * 1.028), math.sin(tr) * (outer_r * 1.028)),
            (math.cos(tr) * (outer_r * 0.90),  math.sin(tr) * (outer_r * 0.90)),
            (math.cos(tr) * (outer_r * 0.77),  math.sin(tr) * (outer_r * 0.77)),
            (math.cos(tr) * (outer_r * 0.64),  math.sin(tr) * (outer_r * 0.64)),
        ]
        tip_front_pts = _sample_polyline_on_crown(
            tip_front_xz, star_poly, df, ts, cms, cmy, gt, y_lift=0.013
        )
        # Anchor outermost point flush on girdle centerline so claw wraps tip cleanly
        tip_front_pts[0] = (tip_front_xz[0][0], -0.004, tip_front_xz[0][1])
        objs.append(P.make_curve_tube(
            f"{gid}_tip_claw_front_{k}",
            tip_front_pts,
            radii=[0.018, 0.020, 0.014, 0.006],
            segs=8, mat=gold_mat, closed=False, depth_scale=1.35,
        ))

        # Rear tip claw & pavilion gallery rib tying into bronze backing collar & central sun rosette
        tip_back_xz = [
            (math.cos(tr) * (outer_r * 1.022), math.sin(tr) * (outer_r * 1.022)),
            (math.cos(tr) * (outer_r * 0.80),  math.sin(tr) * (outer_r * 0.80)),
            (math.cos(tr) * (outer_r * 0.48),  math.sin(tr) * (outer_r * 0.48)),
            (math.cos(tr) * 0.115,             math.sin(tr) * 0.115),
        ]
        tip_back_pts = _sample_polyline_on_pavilion(
            tip_back_xz, star_poly, db, pms, pmy, cs, gt, y_lift=0.010
        )
        tip_back_pts[0] = (tip_back_xz[0][0], 0.012, tip_back_xz[0][1])
        objs.append(P.make_curve_tube(
            f"{gid}_tip_claw_back_{k}",
            tip_back_pts,
            radii=[0.015, 0.014, 0.011, 0.008],
            segs=8, mat=gold_mat, closed=False, depth_scale=1.25,
        ))

        # Curved twin flame-claw prongs hugging the actual star bevel edges into each valley notch
        val_idx = (2 * k + 1) % 12
        v_pt = star_poly[val_idx]
        adj_tips = (star_poly[(val_idx - 1) % 12], star_poly[(val_idx + 1) % 12])
        for s_idx, tip_pt in enumerate(adj_tips):
            arc_xz = []
            for frac, sc_in in ((0.0, 0.915), (0.35, 0.945), (0.70, 0.975), (1.0, 0.995)):
                edge_x = tip_pt[0] * (0.48 * (1.0 - frac)) + v_pt[0] * (0.52 + 0.48 * frac)
                edge_z = tip_pt[1] * (0.48 * (1.0 - frac)) + v_pt[1] * (0.52 + 0.48 * frac)
                arc_xz.append((edge_x * sc_in, edge_z * sc_in))
            arc_pts = _sample_polyline_on_crown(arc_xz, star_poly, df, ts, cms, cmy, gt, y_lift=0.011)
            objs.append(P.make_curve_tube(
                f"{gid}_valley_flame_{k}_{s_idx}",
                arc_pts,
                radii=[0.0055, 0.0095, 0.011, 0.0080],
                segs=8, mat=gold_mat, closed=False, depth_scale=1.30,
            ))

        # Glowing ember cusp accent nested tightly in each star valley notch
        vx, vz = math.cos(vr) * (inner_r + 0.012), math.sin(vr) * (inner_r + 0.012)
        objs.append(P.make_beveled_box(
            f"{gid}_valley_boss_{k}",
            size=(0.024, 0.026, 0.024), bevel=0.005, segs=2, mat=corona_mat,
            loc=(vx, -0.008, vz), rot_deg=(0.0, -val_deg + 45.0, 0.0),
        ))

    # Rear gold halo ring surrounding back sun-orb core
    objs.append(P.make_torus_ring(
        f"{gid}_rear_halo",
        major_r=0.118, minor_r=0.013, major_seg=36, minor_seg=10,
        mat=gold_mat, loc=(0.0, db * 0.88, 0.0),
    ))

    mat_specs = [
        gem_spec,
        _trim_spec(trims["gold"]),
        _trim_spec(trims["bronze"]),
        sun_spec,
        corona_spec,
    ]
    return _export_gem(gid, objs, mat_specs, icon, do_qa)


# =============================================================================
# T6: OCTAGONAL COSMIC SOVEREIGN ANU RUBY + CROWN BEZEL + CREST + SCROLLWORK
# =============================================================================

def build_gem_rubi_t6(trims: dict, do_qa: bool = True) -> dict:
    gid = "gem_rubi_t6"
    icon = P.UI_GEMS_DIR / f"{gid}.png"
    P.reset_scene()

    pbr = P.build_gem_pbr_from_icon(
        gid, icon,
        size=512,
        emissive_thresh=0.58,
        emissive_boost=1.40,
        smooth_base=244,
        smooth_rough=178,
        is_rough_raw=False,
        normal_strength=3.0,
        saturation=1.18,
        contrast=1.12,
        border_pad=0.03,
    )
    gem_mat, gem_spec = _make_gem_material(
        gid, pbr,
        roughness=0.06,
        coat_weight=0.94,
        emission_strength=1.15,
        bump_strength=0.62,
        unity_emission_color=(1.35, 0.88, 0.45),
        unity_smoothness=0.96,
        unity_clear_coat=0.95,
    )
    gold_mat = P.make_mat_from_trim(trims["gold"])
    bronze_mat = P.make_mat_from_trim(trims["bronze"])

    # Royal violet-indigo enamel inlay (strict dielectric lacquer matching gem_rubi_t6.png!)
    enamel_mat_name = f"Mat_Gems_{gid}_enamel"
    enamel_mat = P.make_blender_pbr_mat(
        name=enamel_mat_name,
        base_color=(0.24, 0.11, 0.36, 1.0),
        metallic=0.0,
        roughness=0.14,
        ior=1.54,
        coat_weight=0.88,
    )
    enamel_spec = P.register_unity_mat_spec(
        mat_name=enamel_mat_name,
        kind="Gems",
        base_color=(0.24, 0.11, 0.36, 1.0),
        metallic=0.0,
        smoothness=0.88,
        clear_coat_mask=0.88,
    )

    # Radiant sovereign crest gold-amber energy trim (4 cardinal diamond spikes + lozenge glow rim)
    glow_mat_name = f"Mat_Gems_{gid}_crest_glow"
    glow_mat = P.make_blender_pbr_mat(
        name=glow_mat_name,
        base_color=(1.0, 0.78, 0.34, 1.0),
        emission_color=(1.0, 0.58, 0.16),
        emission_strength=2.8,
        metallic=0.0,
        roughness=0.12,
        ior=1.60,
        coat_weight=0.70,
    )
    glow_spec = P.register_unity_mat_spec(
        mat_name=glow_mat_name,
        kind="Gems",
        base_color=(1.0, 0.78, 0.34, 1.0),
        emission_color=(2.1, 1.15, 0.30),
        metallic=0.0,
        smoothness=0.90,
        clear_coat_mask=0.70,
    )

    # Faceted crimson inset diamond ruby inside the front sovereign chevron crest
    inset_mat_name = f"Mat_Gems_{gid}_inset_ruby"
    inset_mat = P.make_blender_pbr_mat(
        name=inset_mat_name,
        base_color=(0.82, 0.04, 0.07, 1.0),
        emission_color=(0.85, 0.08, 0.04),
        emission_strength=1.10,
        metallic=0.0,
        roughness=0.05,
        ior=RUBY_IOR,
        coat_weight=1.0,
    )
    inset_spec = P.register_unity_mat_spec(
        mat_name=inset_mat_name,
        kind="Gems",
        base_color=(0.82, 0.04, 0.07, 1.0),
        emission_color=(1.20, 0.14, 0.06),
        metallic=0.0,
        smoothness=0.97,
        clear_coat_mask=1.0,
    )

    oct_poly = P.poly_octagon(rx=0.47, rz=0.47, rot_deg=22.5)
    r_flat = 0.47 * math.cos(math.radians(22.5))  # ~0.4342
    df, db = 0.17, 0.27
    ts, cms, cmy = 0.58, 0.80, 0.54
    pms, pmy, cs = 0.66, 0.58, 0.05
    gt = 0.048

    body = P.make_cut_gem(
        f"{gid}_body",
        oct_poly,
        depth_front=df,
        depth_back=db,
        table_scale=ts,
        crown_mid_scale=cms,
        crown_mid_y=cmy,
        pav_mid_scale=pms,
        pav_mid_y=pmy,
        girdle_thick=gt,
        culet_scale=cs,
        back_is_dome=False,
        mat=gem_mat,
        flat_shade=True,
        bevel_w=0.005,
    )

    objs = [body]

    def crown_y(x, z, lift=0.012):
        s = _poly_radial_s(x, z, oct_poly)
        return _gem_front_y(s, df, ts, cms, cmy, gt) - lift

    def crown_pts(pts_xz, lift=0.012):
        return [(x, crown_y(x, z, lift=lift), z) for (x, z) in pts_xz]

    def back_pts(pts_xz, lift=0.010):
        return _sample_polyline_on_pavilion(pts_xz, oct_poly, db, pms, pmy, cs, gt, y_lift=lift)

    # Opulent double-tiered sovereign octagon gold bezel + back gallery ring
    objs.append(P.make_bezel_frame(
        f"{gid}_bezel_outer",
        oct_poly, radius=0.020, y_pos=-0.010, scale_xz=1.015, minor_seg=12,
        mat=gold_mat, closed=True, depth_scale=1.55,
    ))
    objs.append(P.make_bezel_frame(
        f"{gid}_bezel_inner",
        oct_poly, radius=0.011, y_pos=-0.072, scale_xz=0.935, minor_seg=10,
        mat=gold_mat, closed=True, depth_scale=1.20,
    ))
    objs.append(P.make_bezel_frame(
        f"{gid}_bezel_back",
        oct_poly, radius=0.016, y_pos=0.030, scale_xz=1.008, minor_seg=10,
        mat=gold_mat, closed=True, depth_scale=1.40,
    ))

    # 8 corner claw bosses + rear pavilion gallery ribs converging to back rosette
    for idx, (vx, vz) in enumerate(oct_poly):
        ang_deg = math.degrees(math.atan2(vz, vx))
        # Corner claw boss clasping vertex
        objs.append(P.make_beveled_box(
            f"{gid}_corner_boss_{idx}",
            size=(0.034, 0.030, 0.034), bevel=0.006, segs=2, mat=gold_mat,
            loc=(vx * 1.015, -0.020, vz * 1.015), rot_deg=(0.0, -ang_deg + 45.0, 0.0),
        ))
        # Front claw strap wrapping inward onto octagon corner bevel
        f_strap_xz = [(vx * 1.01, vz * 1.01), (vx * 0.92, vz * 0.92), (vx * 0.84, vz * 0.84)]
        f_strap_pts = crown_pts(f_strap_xz, lift=0.012)
        f_strap_pts[0] = (vx * 1.01, -0.010, vz * 1.01)
        objs.append(P.make_curve_tube(
            f"{gid}_corner_claw_{idx}",
            f_strap_pts, radii=[0.016, 0.014, 0.007], segs=8,
            mat=gold_mat, closed=False, depth_scale=1.30,
        ))
        # Rear pavilion gallery rib
        b_rib_xz = [(vx * 1.00, vz * 1.00), (vx * 0.65, vz * 0.65), (vx * 0.25, vz * 0.25)]
        b_rib_pts = back_pts(b_rib_xz, lift=0.010)
        b_rib_pts[0] = (vx * 1.00, 0.030, vz * 1.00)
        objs.append(P.make_curve_tube(
            f"{gid}_back_rib_{idx}",
            b_rib_pts, radii=[0.012, 0.010, 0.008], segs=8,
            mat=bronze_mat, closed=False, depth_scale=1.22,
        ))

    # Rear ornate sovereign medallion rosette
    objs.append(P.make_torus_ring(
        f"{gid}_back_rosette",
        major_r=0.115, minor_r=0.015, major_seg=36, minor_seg=10,
        mat=gold_mat, loc=(0.0, db * 0.88, 0.0),
    ))

    # 4 Cardinal Sovereign Crown V-Cusps (top, left, bottom, right) with violet enamel & glowing studs
    cusp_base_arch = [
        (-0.145, r_flat + 0.004),
        (-0.088, r_flat - 0.022),
        (-0.034, r_flat - 0.088),
        (0.000,  r_flat - 0.160),
        (0.034,  r_flat - 0.088),
        (0.088,  r_flat - 0.022),
        (0.145,  r_flat + 0.004),
    ]
    cusp_enamel_base = [
        (-0.092, r_flat - 0.006),
        (0.000,  r_flat - 0.128),
        (0.092,  r_flat - 0.006),
    ]
    cusp_stud_base = [
        (0.000, r_flat - 0.014),
        (0.000, r_flat - 0.068),
        (0.000, r_flat - 0.118),
    ]
    for c_idx, rot_deg in enumerate((0.0, 90.0, 180.0, 270.0)):
        arch_xz = _rot_2d(cusp_base_arch, rot_deg)
        objs.append(P.make_curve_tube(
            f"{gid}_cardinal_cusp_{c_idx}",
            crown_pts(arch_xz, lift=0.017),
            radii=[0.012, 0.014, 0.013, 0.009, 0.013, 0.014, 0.012],
            segs=10, mat=gold_mat, closed=False, depth_scale=1.35,
        ))
        # Royal violet enamel triangular backing inside each cardinal notch
        en_xz = _rot_2d(cusp_enamel_base, rot_deg)
        objs.append(_make_surface_plate(
            f"{gid}_cardinal_enamel_{c_idx}",
            en_xz,
            lambda x, z: crown_y(x, z, lift=0.014),
            thickness=0.014, mat=enamel_mat, flat_shade=True, bevel_w=0.002,
        ))
        # Glowing cardinal energy spike stud
        st_xz = _rot_2d(cusp_stud_base, rot_deg)
        objs.append(P.make_curve_tube(
            f"{gid}_cardinal_glow_{c_idx}",
            crown_pts(st_xz, lift=0.022),
            radii=[0.005, 0.012, 0.004],
            segs=8, mat=glow_mat, closed=False, depth_scale=1.35,
        ))

    # -------------------------------------------------------------------------
    # Raised Front Sovereign Diamond-Chevron Crest (exact landmarks from t6.png)
    # -------------------------------------------------------------------------
    dz_mid = -0.200

    # Two clean strictly-convex quad/tri enamel strips wrapping left & right of central diamond inset
    for sign in (-1.0, 1.0):
        tag = "L" if sign < 0 else "R"
        outer_wing_xz = [
            (0.0, 0.145),
            (sign * 0.056, -0.005),
            (sign * 0.125, -0.140),
            (sign * 0.195, -0.215),
            (sign * 0.105, -0.295),
            (0.0, -0.352),
        ]
        inner_wing_xz = [
            (0.0, 0.145),
            (0.0, -0.058),
            (sign * 0.048, -0.128),
            (sign * 0.095, dz_mid),
            (sign * 0.048, -0.268),
            (0.0, -0.335),
        ]
        objs.append(_make_surface_strip(
            f"{gid}_crest_enamel_{tag}",
            outer_wing_xz,
            inner_wing_xz,
            lambda x, z: crown_y(x, z, lift=0.022),
            thickness=0.018, mat=enamel_mat, flat_shade=True, bevel_w=0.002,
        ))

        # Sculpted gold spearhead chevron outer arch rib rising to tall sharp apex at (0, +0.165)
        chev_xz = _mirror_xz([
            (0.0, 0.168),
            (0.040, 0.055),
            (0.092, -0.072),
            (0.162, -0.175),
            (0.242, -0.228),
        ], flip_x=(sign < 0))
        objs.append(P.make_curve_tube(
            f"{gid}_crest_arch_{tag}",
            crown_pts(chev_xz, lift=0.028),
            radii=[0.007, 0.013, 0.016, 0.015, 0.008],
            segs=10, mat=gold_mat, closed=False, depth_scale=1.35,
        ))

        # Delicate filigree scrollwork arches wrapping lower-left / lower-right cheeks
        scroll_low_xz = _mirror_xz([
            (0.010, -0.365),
            (0.095, -0.335),
            (0.192, -0.298),
            (0.278, -0.242),
            (0.295, -0.178),
            (0.248, -0.148),
            (0.214, -0.180),
        ], flip_x=(sign < 0))
        objs.append(P.make_curve_tube(
            f"{gid}_scroll_lower_{tag}",
            crown_pts(scroll_low_xz, lift=0.026),
            radii=_taper_radii(len(scroll_low_xz), 0.011, 0.0055, bulge=0.004),
            segs=8, mat=gold_mat, closed=False, depth_scale=1.28,
        ))

        # Secondary outer cradle scroll hugging the lower octagon bevel down to bottom cusp
        scroll_cradle_xz = _mirror_xz([
            (0.042, -0.388),
            (0.135, -0.380),
            (0.232, -0.336),
            (0.305, -0.268),
        ], flip_x=(sign < 0))
        objs.append(P.make_curve_tube(
            f"{gid}_scroll_cradle_{tag}",
            crown_pts(scroll_cradle_xz, lift=0.020),
            radii=_taper_radii(len(scroll_cradle_xz), 0.010, 0.005, bulge=0.003),
            segs=8, mat=gold_mat, closed=False, depth_scale=1.25,
        ))

        # Delicate raised filigree curl riding up the royal violet chevron shoulder
        scroll_inner_xz = _mirror_xz([
            (0.125, -0.205),
            (0.105, -0.142),
            (0.068, -0.088),
            (0.042, -0.028),
            (0.016, 0.052),
        ], flip_x=(sign < 0))
        objs.append(P.make_curve_tube(
            f"{gid}_scroll_inner_{tag}",
            crown_pts(scroll_inner_xz, lift=0.027),
            radii=_taper_radii(len(scroll_inner_xz), 0.0055, 0.004, bulge=0.003),
            segs=8, mat=gold_mat, closed=False, depth_scale=1.20,
        ))

    # Central raised gold & glowing lozenge diamond bezel framing the inset ruby
    lozenge_xz = [(0.0, -0.055), (0.098, dz_mid), (0.0, -0.348), (-0.098, dz_mid)]
    objs.append(P.make_curve_tube(
        f"{gid}_lozenge_gold",
        crown_pts(lozenge_xz, lift=0.032),
        radius=0.014, segs=10, mat=gold_mat, closed=True, depth_scale=1.40,
    ))
    lozenge_glow_xz = [(0.0, -0.072), (0.082, dz_mid), (0.0, -0.330), (-0.082, dz_mid)]
    objs.append(P.make_curve_tube(
        f"{gid}_lozenge_glow",
        crown_pts(lozenge_glow_xz, lift=0.036),
        radius=0.0065, segs=8, mat=glow_mat, closed=True, depth_scale=1.25,
    ))

    # Radiant crest spearhead ridge spine rising from lozenge top to apex
    objs.append(P.make_curve_tube(
        f"{gid}_crest_spire_glow",
        crown_pts([(0.0, -0.055), (0.0, 0.052), (0.0, 0.155)], lift=0.030),
        radii=[0.008, 0.007, 0.0035], segs=8, mat=glow_mat, closed=False, depth_scale=1.30,
    ))

    # Inset faceted crimson ruby diamond cabochon proud inside the gold lozenge
    kite_poly = P.poly_kite(rx=0.074, rz_top=0.118, rz_bot=0.118, mid_z=0.0)
    inset_ruby = P.make_cut_gem(
        f"{gid}_inset_ruby",
        kite_poly,
        depth_front=0.038,
        depth_back=0.018,
        table_scale=0.32,
        crown_mid_scale=0.68,
        crown_mid_y=0.52,
        girdle_thick=0.016,
        culet_scale=0.10,
        mat=inset_mat,
        flat_shade=True,
        bevel_w=0.002,
    )
    inset_ruby.location = (0.0, crown_y(0.0, dz_mid, lift=0.024), dz_mid)
    bpy.context.view_layer.objects.active = inset_ruby
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    objs.append(inset_ruby)

    mat_specs = [
        gem_spec,
        _trim_spec(trims["gold"]),
        _trim_spec(trims["bronze"]),
        enamel_spec,
        glow_spec,
        inset_spec,
    ]
    return _export_gem(gid, objs, mat_specs, icon, do_qa)


# =============================================================================
# CLI ENTRYPOINT
# =============================================================================

BUILDERS = {
    "gem_rubi_t1": build_gem_rubi_t1,
    "gem_rubi_t2": build_gem_rubi_t2,
    "gem_rubi_t3": build_gem_rubi_t3,
    "gem_rubi_t4": build_gem_rubi_t4,
    "gem_rubi_t5": build_gem_rubi_t5,
    "gem_rubi_t6": build_gem_rubi_t6,
}


def _parse_only_filter(argv):
    for i, arg in enumerate(argv):
        if arg.startswith("--only="):
            raw = arg.split("=", 1)[1]
            return {x.strip() for x in raw.split(",") if x.strip()}
        if arg == "--only" and i + 1 < len(argv):
            return {x.strip() for x in argv[i + 1].split(",") if x.strip()}
    return None


def main():
    do_qa = "--no-qa" not in sys.argv
    only = _parse_only_filter(sys.argv)
    targets = [gid for gid in GEM_IDS if (only is None or gid in only)]
    if not targets:
        print(f"[build_gems_rubi] No matching gem IDs for --only filter: {only}")
        return

    trims = P.ensure_shared_trim_pbr("Gems")
    row_paths = []
    results = []
    for gid in targets:
        res = BUILDERS[gid](trims, do_qa=do_qa)
        results.append(res)
        row_p = QA_DIR / f"row_{gid}.png"
        if do_qa and row_p.exists():
            row_paths.append(row_p)

    if do_qa and row_paths:
        P.compose_vertical_sheet(row_paths, QA_SHEET_PATH)
        print(f"[build_gems_rubi] Composed QA sheet: {QA_SHEET_PATH} ({len(row_paths)} rows)")

    print(f"[build_gems_rubi] Completed {len(results)} Ruby gems: {[r['id'] for r in results]}")


if __name__ == "__main__":
    main()
