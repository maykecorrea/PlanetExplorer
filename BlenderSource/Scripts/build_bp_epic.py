"""
build_bp_epic.py
Blender 4.0.2 builder for all 3 Epic Ship Forge Blueprints matching icon_blueprint_epic.png:
  - bp_ship_wpn_rail_missiles   (violet-cyan circular schematic of ship_wpn_rail_missiles.png)
  - bp_ship_mod_marshal_radar   (blue-violet-emerald circular schematic of ship_mod_marshal_radar.png)
  - bp_ship_ai_aether_core_v2   (emerald-cyan-violet circular schematic of gear_ship_regen_aether_v2.png)

Design: Floating Split Octahedral Data-Core Holocron
  - Upper & lower split-open dark obsidian_steel & brushed gold ornate octahedron pyramids
    separated by a glowing electric plasma gap (+/-0.11m), with hollow recessed inner plasma wells,
    stepped triangular armor plates, semicircular plasma arch cutouts, gold ridge trim ribs,
    apex crown caps, equatorial framing collars, 4 corner buttress tabs per half, and glowing
    internal circuit seam channels.
  - Central floating emissive energy core sphere + translucent plasma aura shell + gyroscopic
    energy rings bridged to upper & lower halves by 4 sculpted jagged 3D electric plasma lightning
    arcs plus 4 finer surface crackle arcs.
  - Twin angled concentric circular holographic schematic projection discs flanking left (-22 deg)
    and right (+22 deg), plus staggered rear secondary echo discs framing the upper shoulders,
    textured via P.build_blueprint_schematic_textures(..., circular=True, size=512) and bordered by
    delicate glowing violet/emerald/cyan outer holo rings, broken gimbal arcs, and telemetry nodes.

Usage (headless Blender 4.0.2):
  env -u PYTHONPATH -u PYTHONHOME /usr/bin/blender --background \\
      --python BlenderSource/Scripts/build_bp_epic.py -- [--no-qa] [--only id1,id2]
"""

import math
import random
import sys
from pathlib import Path

import bmesh
import bpy
from mathutils import Euler, Vector

SCRIPT_DIR = Path(__file__).resolve().parent
if str(SCRIPT_DIR) not in sys.path:
    sys.path.insert(0, str(SCRIPT_DIR))

import aaa_gem_bp_pipeline as P  # noqa: E402

QA_DIR = Path("/tmp/pe_jb_qa")
GAP_HALF_Z = 0.11
PYRAMID_APEX_Z = 0.63
PYRAMID_BASE_R = 0.355
PYRAMID_APEX_R = 0.018

BLUEPRINT_SPECS = [
    {
        "id": "bp_ship_wpn_rail_missiles",
        "seed": 3101,
        "primary_rgb": (108, 128, 255),
        "accent_rgb": (124, 244, 255),
        "bg_rgb": (16, 14, 52),
        "core_rgb": (0.64, 0.94, 1.0),
        "core_emit_unity": (0.95, 2.25, 3.05),
        "seam_rgb": (0.20, 0.78, 1.0),
        "seam_emit_unity": (0.28, 1.35, 2.15),
        "arc_rgb": (0.76, 0.96, 1.0),
        "arc_emit_unity": (1.25, 2.35, 2.95),
        "ring_outer_rgb": (0.62, 0.36, 1.0),
        "ring_outer_emit_unity": (1.15, 0.56, 2.25),
        "ring_mid_rgb": (0.22, 0.88, 1.0),
        "ring_mid_emit_unity": (0.34, 1.60, 2.20),
        "ring_alt_rgb": (0.48, 0.60, 1.0),
        "ring_alt_emit_unity": (0.78, 1.05, 2.15),
        "holo_emit_unity": (1.30, 1.30, 1.42),
        "telemetry_nodes": 6,
        "cardinal_ticks": True,
        "radar_sweep_arcs": False,
        "aether_orbit_rings": False,
    },
    {
        "id": "bp_ship_mod_marshal_radar",
        "seed": 3207,
        "primary_rgb": (66, 178, 255),
        "accent_rgb": (92, 255, 198),
        "bg_rgb": (8, 24, 46),
        "core_rgb": (0.58, 1.0, 0.94),
        "core_emit_unity": (0.72, 2.55, 2.30),
        "seam_rgb": (0.22, 0.90, 0.90),
        "seam_emit_unity": (0.30, 1.65, 1.75),
        "arc_rgb": (0.72, 0.98, 1.0),
        "arc_emit_unity": (1.15, 2.40, 2.75),
        "ring_outer_rgb": (0.58, 0.40, 1.0),
        "ring_outer_emit_unity": (1.05, 0.62, 2.20),
        "ring_mid_rgb": (0.18, 0.96, 0.68),
        "ring_mid_emit_unity": (0.26, 1.85, 1.25),
        "ring_alt_rgb": (0.26, 0.78, 1.0),
        "ring_alt_emit_unity": (0.40, 1.42, 2.15),
        "holo_emit_unity": (1.26, 1.38, 1.36),
        "telemetry_nodes": 8,
        "cardinal_ticks": True,
        "radar_sweep_arcs": True,
        "aether_orbit_rings": False,
    },
    {
        "id": "bp_ship_ai_aether_core_v2",
        "seed": 3319,
        "primary_rgb": (50, 234, 168),
        "accent_rgb": (166, 255, 232),
        "bg_rgb": (8, 34, 34),
        "core_rgb": (0.56, 1.0, 0.82),
        "core_emit_unity": (0.62, 2.80, 1.95),
        "seam_rgb": (0.20, 0.96, 0.74),
        "seam_emit_unity": (0.28, 1.82, 1.35),
        "arc_rgb": (0.76, 1.0, 0.92),
        "arc_emit_unity": (1.22, 2.65, 2.25),
        "ring_outer_rgb": (0.18, 1.0, 0.64),
        "ring_outer_emit_unity": (0.28, 1.95, 1.20),
        "ring_mid_rgb": (0.68, 0.42, 1.0),
        "ring_mid_emit_unity": (1.22, 0.68, 2.25),
        "ring_alt_rgb": (0.26, 0.92, 1.0),
        "ring_alt_emit_unity": (0.42, 1.72, 2.15),
        "holo_emit_unity": (1.22, 1.40, 1.32),
        "telemetry_nodes": 6,
        "cardinal_ticks": False,
        "radar_sweep_arcs": False,
        "aether_orbit_rings": True,
    },
]


# =============================================================================
# CLI & TRANSFORM HELPERS
# =============================================================================

def parse_args():
    raw = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else sys.argv[1:]
    do_qa = True
    only_ids = None
    qa_tile = 280
    qa_samples = 12
    i = 0
    while i < len(raw):
        arg = raw[i]
        if arg == "--no-qa":
            do_qa = False
        elif arg == "--only" and i + 1 < len(raw):
            i += 1
            tokens = [t.strip() for t in raw[i].split(",") if t.strip()]
            only_ids = set(tokens) if only_ids is None else (only_ids | set(tokens))
        elif arg.startswith("--only="):
            tokens = [t.strip() for t in arg.split("=", 1)[1].split(",") if t.strip()]
            only_ids = set(tokens) if only_ids is None else (only_ids | set(tokens))
        elif arg == "--tile" and i + 1 < len(raw):
            i += 1
            qa_tile = max(128, int(raw[i]))
        elif arg == "--samples" and i + 1 < len(raw):
            i += 1
            qa_samples = max(4, int(raw[i]))
        i += 1
    return do_qa, only_ids, qa_tile, qa_samples


def _xform_pt(local_pt, loc, rot_deg):
    mat = Euler(tuple(math.radians(a) for a in rot_deg), "XYZ").to_matrix()
    return tuple(mat @ Vector(local_pt) + Vector(loc))


def _make_emissive_mat(
    name: str,
    rgb,
    emit_unity,
    emit_strength_blender: float,
    alpha: float = 1.0,
    transparent: bool = False,
    double_sided: bool = False,
    smoothness: float = 0.90,
):
    base_rgba = (
        min(1.0, rgb[0] * 0.72 + 0.24),
        min(1.0, rgb[1] * 0.72 + 0.24),
        min(1.0, rgb[2] * 0.72 + 0.24),
        alpha,
    )
    bl_mat = P.make_blender_pbr_mat(
        name=name,
        base_color=base_rgba,
        emission_color=rgb,
        emission_strength=emit_strength_blender,
        metallic=0.0,
        roughness=max(0.04, 1.0 - smoothness),
        ior=1.46,
        coat_weight=0.25 if not transparent else 0.0,
        alpha_val=alpha,
        double_sided=double_sided,
    )
    spec = P.register_unity_mat_spec(
        mat_name=name,
        kind="Blueprints",
        base_color=base_rgba,
        emission_color=emit_unity,
        metallic=0.0,
        smoothness=smoothness,
        clear_coat_mask=0.25 if not transparent else 0.0,
        transparent=transparent,
        double_sided=double_sided,
    )
    return bl_mat, spec


def _face_frame(corner_a_xy, corner_b_xy, sign: float):
    """Return orthonormal (mid, u_hat, v_hat, n_hat, half_base, slope_len) for one pyramid face."""
    z_base = sign * GAP_HALF_Z
    z_apex = sign * PYRAMID_APEX_Z
    b0 = Vector((corner_a_xy[0], corner_a_xy[1], z_base))
    b1 = Vector((corner_b_xy[0], corner_b_xy[1], z_base))
    apex = Vector((0.0, 0.0, z_apex))
    mid = 0.5 * (b0 + b1)
    u_vec = b1 - b0
    half_base = 0.5 * u_vec.length
    u_hat = u_vec.normalized()
    v_vec = apex - mid
    slope_len = v_vec.length
    v_hat = v_vec.normalized()
    n_hat = u_hat.cross(v_hat).normalized()
    out_hint = Vector((mid.x, mid.y, 0.0))
    if n_hat.dot(out_hint) < 0.0:
        n_hat = -n_hat
    return mid, u_hat, v_hat, n_hat, half_base, slope_len


def _face_pt(mid, u_hat, v_hat, n_hat, u: float, v: float, n: float) -> Vector:
    return mid + u_hat * u + v_hat * v + n_hat * n


def _make_chamfered_face_plate(
    name: str,
    mid,
    u_hat,
    v_hat,
    n_hat,
    pts_uv,
    n_start: float,
    thick: float,
    chamfer_frac: float = 0.14,
    chamfer_height_frac: float = 0.58,
    mat=None,
):
    """Build a watertight beveled armor plate seated flush on a triangular pyramid face."""
    if len(pts_uv) < 3:
        return None
    bm = bmesh.new()
    cu = sum(p[0] for p in pts_uv) / len(pts_uv)
    cv = sum(p[1] for p in pts_uv) / len(pts_uv)

    ring_bot = [bm.verts.new(_face_pt(mid, u_hat, v_hat, n_hat, u, v, n_start)) for (u, v) in pts_uv]
    ring_mid = [
        bm.verts.new(_face_pt(mid, u_hat, v_hat, n_hat, u, v, n_start + thick * chamfer_height_frac))
        for (u, v) in pts_uv
    ]
    ring_top = [
        bm.verts.new(
            _face_pt(
                mid,
                u_hat,
                v_hat,
                n_hat,
                cu + (u - cu) * (1.0 - chamfer_frac),
                cv + (v - cv) * (1.0 - chamfer_frac),
                n_start + thick,
            )
        )
        for (u, v) in pts_uv
    ]

    n = len(pts_uv)
    for i in range(n):
        j = (i + 1) % n
        bm.faces.new((ring_bot[i], ring_bot[j], ring_mid[j], ring_mid[i]))
        bm.faces.new((ring_mid[i], ring_mid[j], ring_top[j], ring_top[i]))
    bm.faces.new(list(reversed(ring_bot)))
    bm.faces.new(ring_top)

    obj = P._finalize_bmesh(name, bm, mat=mat, flat_shade=True)
    P.assign_box_uv(obj, scale=2.6)
    return obj


def _make_beam_between(name: str, p0, p1, radius0: float, radius1: float = None, sides: int = 6, mat=None):
    """Build a crisp tapered faceted/beveled architectural rib between two 3D points."""
    a = Vector(p0)
    b = Vector(p1)
    r1 = radius0 if radius1 is None else radius1
    axis = b - a
    if axis.length < 1e-6:
        return None
    axis.normalize()
    ref = Vector((0.0, 0.0, 1.0)) if abs(axis.z) < 0.9 else Vector((1.0, 0.0, 0.0))
    t1 = axis.cross(ref).normalized()
    t2 = axis.cross(t1).normalized()

    bm = bmesh.new()
    rb = []
    rt = []
    for i in range(sides):
        ang = (2.0 * math.pi * i / sides) + (math.pi / sides)
        d = t1 * math.cos(ang) + t2 * math.sin(ang)
        rb.append(bm.verts.new(a + d * radius0))
        rt.append(bm.verts.new(b + d * r1))
    for i in range(sides):
        j = (i + 1) % sides
        bm.faces.new((rb[i], rb[j], rt[j], rt[i]))
    bm.faces.new(list(reversed(rb)))
    bm.faces.new(rt)

    obj = P._finalize_bmesh(name, bm, mat=mat, flat_shade=True)
    P.assign_box_uv(obj, scale=2.8)
    return obj


def _make_square_collar(name: str, z_center: float, outer_r: float, inner_r: float, height: float, bevel: float = 0.008, mat=None):
    """Create a beveled diamond-oriented (45 deg) square equatorial framing collar."""
    bm = bmesh.new()
    hz = height * 0.5
    outer_xy = [(outer_r, 0.0), (0.0, outer_r), (-outer_r, 0.0), (0.0, -outer_r)]
    inner_xy = [(inner_r, 0.0), (0.0, inner_r), (-inner_r, 0.0), (0.0, -inner_r)]

    ob = [bm.verts.new((x, y, z_center - hz)) for (x, y) in outer_xy]
    ot = [bm.verts.new((x, y, z_center + hz)) for (x, y) in outer_xy]
    ib = [bm.verts.new((x, y, z_center - hz)) for (x, y) in inner_xy]
    it = [bm.verts.new((x, y, z_center + hz)) for (x, y) in inner_xy]

    for i in range(4):
        j = (i + 1) % 4
        bm.faces.new((ob[i], ob[j], ot[j], ot[i]))
        bm.faces.new((ib[j], ib[i], it[i], it[j]))
        bm.faces.new((it[i], ot[i], ot[j], it[j]))
        bm.faces.new((ib[j], ob[j], ob[i], ib[i]))

    obj = P._finalize_bmesh(name, bm, mat=mat, flat_shade=True)
    if bevel > 0.0:
        P.apply_bevel(obj, width=bevel, segments=2, angle_limit_deg=26.0)
    P.assign_box_uv(obj, scale=2.4)
    return obj


def _make_hollow_pyramid_body(name: str, sign: float, mat=None):
    """
    Build one half of the split octahedron with a sloped exterior body and a recessed
    inner cavity chamber facing the equatorial plasma gap.
    """
    z_base = sign * GAP_HALF_Z
    z_apex = sign * PYRAMID_APEX_Z
    z_well = sign * (GAP_HALF_Z + 0.068)
    r_out = PYRAMID_BASE_R
    r_apex = PYRAMID_APEX_R
    r_shelf = 0.242
    r_well = 0.172

    bm = bmesh.new()
    dirs = [(1.0, 0.0), (0.0, 1.0), (-1.0, 0.0), (0.0, -1.0)]
    v_out = [bm.verts.new((dx * r_out, dy * r_out, z_base)) for (dx, dy) in dirs]
    v_apex = [bm.verts.new((dx * r_apex, dy * r_apex, z_apex)) for (dx, dy) in dirs]
    v_shelf = [bm.verts.new((dx * r_shelf, dy * r_shelf, z_base)) for (dx, dy) in dirs]
    v_well = [bm.verts.new((dx * r_well, dy * r_well, z_well)) for (dx, dy) in dirs]
    v_well_c = bm.verts.new((0.0, 0.0, z_well))
    v_apex_c = bm.verts.new((0.0, 0.0, z_apex + sign * 0.004))

    for i in range(4):
        j = (i + 1) % 4
        if sign > 0:
            bm.faces.new((v_out[i], v_out[j], v_apex[j], v_apex[i]))
            bm.faces.new((v_shelf[i], v_shelf[j], v_out[j], v_out[i]))
            bm.faces.new((v_well[i], v_well[j], v_shelf[j], v_shelf[i]))
            bm.faces.new((v_well_c, v_well[j], v_well[i]))
            bm.faces.new((v_apex_c, v_apex[i], v_apex[j]))
        else:
            bm.faces.new((v_out[j], v_out[i], v_apex[i], v_apex[j]))
            bm.faces.new((v_shelf[j], v_shelf[i], v_out[i], v_out[j]))
            bm.faces.new((v_well[j], v_well[i], v_shelf[i], v_shelf[j]))
            bm.faces.new((v_well_c, v_well[i], v_well[j]))
            bm.faces.new((v_apex_c, v_apex[j], v_apex[i]))

    obj = P._finalize_bmesh(name, bm, mat=mat, flat_shade=True)
    P.apply_bevel(obj, width=0.004, segments=1, angle_limit_deg=28.0)
    P.assign_box_uv(obj, scale=2.2)
    return obj


def _make_apex_crown_cap(name: str, sign: float, mat=None):
    """Build the ornate sculpted gold pointed cap covering the tip of each octahedron half."""
    z_start = sign * (PYRAMID_APEX_Z - 0.145)
    z_mid = sign * (PYRAMID_APEX_Z - 0.055)
    z_tip = sign * (PYRAMID_APEX_Z + 0.022)
    t_start = abs(z_start - sign * GAP_HALF_Z) / abs(sign * PYRAMID_APEX_Z - sign * GAP_HALF_Z)
    t_mid = abs(z_mid - sign * GAP_HALF_Z) / abs(sign * PYRAMID_APEX_Z - sign * GAP_HALF_Z)
    r0 = (PYRAMID_BASE_R * (1.0 - t_start) + PYRAMID_APEX_R * t_start) + 0.017
    r1 = (PYRAMID_BASE_R * (1.0 - t_mid) + PYRAMID_APEX_R * t_mid) + 0.015

    bm = bmesh.new()
    dirs = [(1.0, 0.0), (0.0, 1.0), (-1.0, 0.0), (0.0, -1.0)]
    ring0 = [bm.verts.new((dx * r0, dy * r0, z_start)) for (dx, dy) in dirs]
    ring1 = [bm.verts.new((dx * r1, dy * r1, z_mid)) for (dx, dy) in dirs]
    tip = bm.verts.new((0.0, 0.0, z_tip))
    base_c = bm.verts.new((0.0, 0.0, z_start))

    for i in range(4):
        j = (i + 1) % 4
        if sign > 0:
            bm.faces.new((ring0[i], ring0[j], ring1[j], ring1[i]))
            bm.faces.new((ring1[i], ring1[j], tip))
            bm.faces.new((base_c, ring0[j], ring0[i]))
        else:
            bm.faces.new((ring0[j], ring0[i], ring1[i], ring1[j]))
            bm.faces.new((ring1[j], ring1[i], tip))
            bm.faces.new((base_c, ring0[i], ring0[j]))

    obj = P._finalize_bmesh(name, bm, mat=mat, flat_shade=True)
    P.apply_bevel(obj, width=0.005, segments=1, angle_limit_deg=24.0)
    P.assign_box_uv(obj, scale=2.6)
    return obj


def _make_partial_arc_tube(
    name: str,
    loc,
    rot_deg,
    major_r: float,
    minor_r: float,
    start_deg: float,
    end_deg: float,
    steps: int = 18,
    segs: int = 8,
    taper_ends: bool = True,
    mat=None,
):
    pts = []
    radii = []
    for i in range(steps + 1):
        t = i / steps
        ang = math.radians(start_deg + (end_deg - start_deg) * t)
        pts.append(_xform_pt((math.cos(ang) * major_r, 0.0, math.sin(ang) * major_r), loc, rot_deg))
        if taper_ends:
            edge = math.sin(max(0.06, min(0.94, t)) * math.pi)
            radii.append(minor_r * (0.42 + 0.68 * (edge ** 0.55)))
        else:
            radii.append(minor_r)
    return P.make_curve_tube(name, pts, radius=minor_r, radii=radii, segs=segs, mat=mat, closed=False)


def _make_lightning_arc(name: str, p0, p1, bow_vec, rng: random.Random, radius: float, segs_along: int = 8, jitter: float = 0.036, mat=None):
    """Build a sculpted jagged 3D plasma lightning bolt between p0 and p1 with tapered tips."""
    a = Vector(p0)
    b = Vector(p1)
    bow = Vector(bow_vec)
    direction = (b - a).normalized()
    ref = Vector((0.0, 0.0, 1.0)) if abs(direction.z) < 0.85 else Vector((1.0, 0.0, 0.0))
    perp1 = direction.cross(ref).normalized()
    perp2 = direction.cross(perp1).normalized()

    pts = []
    radii = []
    for i in range(segs_along + 1):
        t = i / segs_along
        env = math.sin(t * math.pi)
        base = a.lerp(b, t) + bow * env
        if 0 < i < segs_along:
            j1 = rng.uniform(-jitter, jitter) * (0.55 + 0.65 * env)
            j2 = rng.uniform(-jitter, jitter) * (0.55 + 0.65 * env)
            base += perp1 * j1 + perp2 * j2
        pts.append(tuple(base))
        mid_boost = 0.55 + 0.55 * env + (0.20 if (i % 2 == 1 and 0 < i < segs_along) else 0.0)
        radii.append(radius * mid_boost)
    return P.make_curve_tube(name, pts, radius=radius, radii=radii, segs=7, mat=mat, closed=False)


# =============================================================================
# SPLIT OCTAHEDRON HOLOCRON ASSEMBLY
# =============================================================================

def _build_split_octahedron(prefix: str, spec: dict, mats: dict) -> list:
    objs = []
    obsidian = mats["obsidian"]
    gold = mats["gold"]
    seam = mats["seam"]
    arc = mats["arc"]

    corners = [
        (PYRAMID_BASE_R, 0.0),
        (0.0, PYRAMID_BASE_R),
        (-PYRAMID_BASE_R, 0.0),
        (0.0, -PYRAMID_BASE_R),
    ]

    for sign in (1.0, -1.0):
        tag = "U" if sign > 0 else "L"
        z_base = sign * GAP_HALF_Z
        z_apex = sign * PYRAMID_APEX_Z

        # 1. Hollow obsidian pyramid core with recessed equatorial plasma cavity
        objs.append(_make_hollow_pyramid_body(f"{prefix}_{tag}_Body", sign, mat=obsidian))

        # 2. Horizontal equatorial framing collars (gold outer frame + recessed inner containment ring)
        collar_z = z_base + sign * 0.017
        objs.append(_make_square_collar(f"{prefix}_{tag}_EqGold", collar_z, PYRAMID_BASE_R + 0.017, PYRAMID_BASE_R - 0.056, 0.036, bevel=0.006, mat=gold))
        objs.append(_make_square_collar(f"{prefix}_{tag}_EqLip", z_base + sign * 0.007, 0.246, 0.194, 0.016, bevel=0.003, mat=gold))

        # Recessed cavity glowing emitter well disc & surrounding gold containment torus
        well_z = sign * (GAP_HALF_Z + 0.060)
        objs.append(P.make_uv_disc(f"{prefix}_{tag}_WellGlow", radius=0.162, segs=36, thick=0.005, mat=seam, loc=(0.0, 0.0, well_z), rot_deg=(90.0, 0.0, 0.0)))
        objs.append(P.make_torus_ring(f"{prefix}_{tag}_WellGoldRing", major_r=0.170, minor_r=0.011, major_seg=36, minor_seg=10, mat=gold, loc=(0.0, 0.0, well_z - sign * 0.006), rot_deg=(90.0, 0.0, 0.0)))

        # 3. Apex sculpted gold crown cap + stepped collar band
        objs.append(_make_apex_crown_cap(f"{prefix}_{tag}_ApexCap", sign, mat=gold))
        z_band = sign * (PYRAMID_APEX_Z - 0.145)
        t_band = abs(z_band - z_base) / abs(z_apex - z_base)
        r_band = (PYRAMID_BASE_R * (1.0 - t_band) + PYRAMID_APEX_R * t_band) + 0.014
        objs.append(_make_square_collar(f"{prefix}_{tag}_ApexCollar", z_band, r_band + 0.010, r_band - 0.022, 0.022, bevel=0.004, mat=gold))

        # 4. Ornate beveled gold edge trim ribs along all 4 ridge edges + 4 corner buttress tabs
        for ci, (cx, cy) in enumerate(corners):
            p_eq = Vector((cx * 1.045, cy * 1.045, z_base + sign * 0.004))
            p_top = Vector((cx * 0.06, cy * 0.06, z_apex - sign * 0.020))
            objs.append(_make_beam_between(f"{prefix}_{tag}_Ridge{ci}", p_eq, p_top, 0.022, 0.013, sides=6, mat=gold))
            # Accent lower flare brace along ridge edge
            p_mid_rib = p_eq.lerp(p_top, 0.34)
            objs.append(_make_beam_between(f"{prefix}_{tag}_RidgeFlare{ci}", p_eq, p_mid_rib, 0.028, 0.020, sides=6, mat=gold))

            # Corner buttress bracket tab projecting outward at equator
            ang_deg = math.degrees(math.atan2(cy, cx))
            rad_dir = Vector((cx, cy, 0.0)).normalized()
            butt_pos = rad_dir * (PYRAMID_BASE_R + 0.020) + Vector((0.0, 0.0, z_base + sign * 0.020))
            objs.append(
                P.make_beveled_box(
                    f"{prefix}_{tag}_Buttress{ci}",
                    size=(0.056, 0.088, 0.048),
                    bevel=0.007,
                    segs=2,
                    mat=gold,
                    loc=tuple(butt_pos),
                    rot_deg=(0.0, 0.0, ang_deg),
                )
            )
            # Obsidian steel clamp cap nested onto buttress tab
            cap_pos = rad_dir * (PYRAMID_BASE_R + 0.032) + Vector((0.0, 0.0, z_base + sign * 0.020))
            objs.append(
                P.make_beveled_box(
                    f"{prefix}_{tag}_ButtCap{ci}",
                    size=(0.024, 0.052, 0.026),
                    bevel=0.004,
                    segs=1,
                    mat=obsidian,
                    loc=tuple(cap_pos),
                    rot_deg=(0.0, 0.0, ang_deg),
                )
            )
            # Glowing slit pip on outer buttress tip
            slit_pos = rad_dir * (PYRAMID_BASE_R + 0.046) + Vector((0.0, 0.0, z_base + sign * 0.020))
            objs.append(
                P.make_beveled_box(
                    f"{prefix}_{tag}_ButtGlow{ci}",
                    size=(0.008, 0.030, 0.008),
                    bevel=0.001,
                    segs=1,
                    mat=seam,
                    loc=tuple(slit_pos),
                    rot_deg=(0.0, 0.0, ang_deg),
                )
            )
            # Short tapered inner fang pointing across the equatorial gap
            fang_a = rad_dir * 0.250 + Vector((0.0, 0.0, z_base))
            fang_b = rad_dir * 0.232 + Vector((0.0, 0.0, z_base - sign * 0.030))
            objs.append(_make_beam_between(f"{prefix}_{tag}_Fang{ci}", fang_a, fang_b, 0.014, 0.005, sides=6, mat=gold))

        # 5. Stepped triangular armor plates, glowing inner seams & semicircular arch cutouts per face
        for fi in range(4):
            c0 = corners[fi]
            c1 = corners[(fi + 1) % 4]
            mid, u_hat, v_hat, n_hat, hb, sl = _face_frame(c0, c1, sign)

            # Face shelf indicator socket button (visible across the split gap in 3/4 views)
            shelf_xy = Vector((0.5 * (c0[0] + c1[0]), 0.5 * (c0[1] + c1[1]), 0.0)).normalized() * 0.192
            shelf_pos = (shelf_xy.x, shelf_xy.y, z_base - sign * 0.002)
            objs.append(P.make_cylinder(f"{prefix}_{tag}_ShelfRing{fi}", radius=0.017, length=0.010, segs=16, mat=gold, loc=shelf_pos, bevel=0.002))
            objs.append(P.make_uv_sphere(f"{prefix}_{tag}_ShelfPip{fi}", radius=0.010, segs=14, rings=10, mat=seam, loc=(shelf_xy.x, shelf_xy.y, z_base - sign * 0.005), scale=(1.0, 1.0, 0.45)))

            # Glowing luminous backing triangle recessed just behind the stepped armor plates
            seam_tri = [
                (-hb * 0.72, sl * 0.06),
                (hb * 0.72, sl * 0.06),
                (hb * 0.14, sl * 0.72),
                (-hb * 0.14, sl * 0.72),
            ]
            objs.append(
                _make_chamfered_face_plate(
                    f"{prefix}_{tag}_F{fi}_Seam",
                    mid, u_hat, v_hat, n_hat,
                    seam_tri,
                    n_start=0.000,
                    thick=0.007,
                    chamfer_frac=0.06,
                    mat=seam,
                )
            )

            # Left & right stepped obsidian armor flank plates cradling the glowing central arch window
            for side in (-1.0, 1.0):
                flank_pts = [
                    (side * hb * 0.24, sl * 0.08),
                    (side * hb * 0.76, sl * 0.08),
                    (side * hb * 0.56, sl * 0.34),
                    (side * hb * 0.24, sl * 0.62),
                    (side * hb * 0.18, sl * 0.25),
                ]
                if side < 0:
                    flank_pts.reverse()
                objs.append(
                    _make_chamfered_face_plate(
                        f"{prefix}_{tag}_F{fi}_Flank{'R' if side > 0 else 'L'}",
                        mid, u_hat, v_hat, n_hat,
                        flank_pts,
                        n_start=0.006,
                        thick=0.019,
                        chamfer_frac=0.14,
                        mat=obsidian,
                    )
                )
                # Subtle gold framing border bar running up the outer seam of each flank plate
                gb_a = _face_pt(mid, u_hat, v_hat, n_hat, side * hb * 0.68, sl * 0.11, 0.018)
                gb_b = _face_pt(mid, u_hat, v_hat, n_hat, side * hb * 0.22, sl * 0.66, 0.018)
                objs.append(_make_beam_between(f"{prefix}_{tag}_F{fi}_GoldTrim{'R' if side > 0 else 'L'}", gb_a, gb_b, 0.009, 0.006, sides=6, mat=gold))

                # Fine luminous circuit trace running inside the panel channel
                ct_pts = [
                    tuple(_face_pt(mid, u_hat, v_hat, n_hat, side * hb * 0.44, sl * 0.17, 0.012)),
                    tuple(_face_pt(mid, u_hat, v_hat, n_hat, side * hb * 0.34, sl * 0.34, 0.012)),
                    tuple(_face_pt(mid, u_hat, v_hat, n_hat, side * hb * 0.18, sl * 0.48, 0.012)),
                ]
                objs.append(P.make_curve_tube(f"{prefix}_{tag}_F{fi}_Circuit{'R' if side > 0 else 'L'}", ct_pts, radius=0.004, segs=6, mat=arc, closed=False))

                # Small gold rivet stud on flank corner
                rv = _face_pt(mid, u_hat, v_hat, n_hat, side * hb * 0.50, sl * 0.20, 0.024)
                objs.append(P.make_uv_sphere(f"{prefix}_{tag}_F{fi}_Rivet{'R' if side > 0 else 'L'}", radius=0.007, segs=10, rings=6, mat=gold, loc=tuple(rv)))

            # Upper stepped central obsidian keystone plate above the glowing arch window
            key_pts = [
                (-hb * 0.16, sl * 0.26),
                (hb * 0.16, sl * 0.26),
                (hb * 0.19, sl * 0.56),
                (0.0, sl * 0.72),
                (-hb * 0.19, sl * 0.56),
            ]
            objs.append(
                _make_chamfered_face_plate(
                    f"{prefix}_{tag}_F{fi}_Keystone",
                    mid, u_hat, v_hat, n_hat,
                    key_pts,
                    n_start=0.007,
                    thick=0.022,
                    chamfer_frac=0.16,
                    mat=obsidian,
                )
            )
            # Crisp central gold spine rib splitting the keystone above the arch
            sp_a = _face_pt(mid, u_hat, v_hat, n_hat, 0.0, sl * 0.24, 0.022)
            sp_b = _face_pt(mid, u_hat, v_hat, n_hat, 0.0, sl * 0.73, 0.021)
            objs.append(_make_beam_between(f"{prefix}_{tag}_F{fi}_Spine", sp_a, sp_b, 0.010, 0.006, sides=6, mat=gold))

            # Semicircular luminous plasma arch cutout framed by a sculpted gold collar
            arch_r = 0.058
            arch_v0 = sl * 0.075
            arch_gold_pts = []
            arch_glow_pts = []
            for k in range(11):
                ang = math.pi * (k / 10.0)
                au = math.cos(ang) * arch_r
                av = arch_v0 + math.sin(ang) * arch_r
                arch_gold_pts.append(tuple(_face_pt(mid, u_hat, v_hat, n_hat, au, av, 0.021)))
                arch_glow_pts.append(tuple(_face_pt(mid, u_hat, v_hat, n_hat, au * 0.80, av - 0.004, 0.011)))
            objs.append(P.make_curve_tube(f"{prefix}_{tag}_F{fi}_ArchGold", arch_gold_pts, radius=0.010, segs=8, mat=gold, closed=False))
            objs.append(P.make_curve_tube(f"{prefix}_{tag}_F{fi}_ArchGlow", arch_glow_pts, radius=0.009, segs=8, mat=arc, closed=False))

            # Tiny projector emitter lens nub mounted near lower outer arch to anchor the 4 holo discs
            emit_p = _face_pt(mid, u_hat, v_hat, n_hat, 0.0, arch_v0 + 0.020, 0.020)
            objs.append(P.make_uv_sphere(f"{prefix}_{tag}_F{fi}_LensGold", radius=0.015, segs=12, rings=8, mat=gold, loc=tuple(emit_p)))
            objs.append(P.make_uv_sphere(f"{prefix}_{tag}_F{fi}_LensGlow", radius=0.010, segs=12, rings=8, mat=arc, loc=tuple(emit_p + n_hat * 0.008)))

    return objs


# =============================================================================
# FLOATING CORE, PLASMA LIGHTNING ARCS & HOLOGRAPHIC SCHEMATIC DISCS
# =============================================================================

def _build_core_and_arcs(prefix: str, spec: dict, mats: dict) -> list:
    objs = []
    rng = random.Random(spec["seed"])

    # Blazing central floating energy core sphere + soft translucent plasma corona shell
    objs.append(P.make_uv_sphere(f"{prefix}_CoreSphere", radius=0.088, segs=28, rings=18, mat=mats["core"], loc=(0.0, 0.0, 0.0)))
    objs.append(P.make_uv_sphere(f"{prefix}_CoreAura", radius=0.122, segs=24, rings=16, mat=mats["aura"], loc=(0.0, 0.0, 0.0)))

    # Delicate orbital containment plasma rings around the floating core
    objs.append(P.make_torus_ring(f"{prefix}_CoreRingEq", major_r=0.146, minor_r=0.0055, major_seg=42, minor_seg=8, mat=mats["arc"], rot_deg=(90.0, 0.0, 0.0)))
    objs.append(P.make_torus_ring(f"{prefix}_CoreRingTilt", major_r=0.158, minor_r=0.0042, major_seg=42, minor_seg=8, mat=mats["ring_outer"], rot_deg=(72.0, 20.0, 14.0)))
    if spec.get("aether_orbit_rings"):
        # Echoes the spherical gyroscopic rings of gear_ship_regen_aether_v2.png
        objs.append(P.make_torus_ring(f"{prefix}_CoreAetherRingA", major_r=0.172, minor_r=0.0046, major_seg=42, minor_seg=8, mat=mats["ring_mid"], rot_deg=(68.0, -24.0, -18.0)))
        objs.append(P.make_torus_ring(f"{prefix}_CoreAetherRingB", major_r=0.132, minor_r=0.0042, major_seg=38, minor_seg=8, mat=mats["ring_alt"], rot_deg=(108.0, 14.0, 32.0)))

    # 4 sculpted hero jagged 3D electric plasma lightning arcs bridging upper & lower pyramids
    # anchored inside the glowing equatorial lips across the open plasma gap
    gap_anchors = [
        ((0.165, -0.165, -0.112), (0.145, -0.155, 0.112), (0.048, -0.052, 0.0)),
        ((-0.165, -0.165, -0.112), (-0.150, -0.145, 0.112), (-0.050, -0.048, 0.0)),
        ((0.165, 0.165, -0.112), (0.150, 0.145, 0.112), (0.048, 0.050, 0.0)),
        ((-0.165, 0.165, -0.112), (-0.155, 0.150, 0.112), (-0.048, 0.048, 0.0)),
    ]
    for idx, (p0, p1, bow) in enumerate(gap_anchors):
        objs.append(_make_lightning_arc(f"{prefix}_GapArc{idx}", p0, p1, bow, rng, radius=0.0075, segs_along=8, jitter=0.030, mat=mats["arc"]))

    # 4 finer diagonal surface crackle arcs hugging the pyramid armor slope like icon_blueprint_epic.png
    surf_arcs = [
        ((0.030, -0.295, 0.18), (0.145, -0.045, 0.42), (0.036, -0.042, 0.015)),
        ((-0.030, -0.295, -0.18), (-0.145, -0.045, -0.42), (-0.036, -0.042, -0.015)),
        ((-0.030, 0.295, 0.18), (-0.145, 0.045, 0.42), (-0.036, 0.042, 0.015)),
        ((0.030, 0.295, -0.18), (0.145, 0.045, -0.42), (0.036, 0.042, -0.015)),
    ]
    for idx, (p0, p1, bow) in enumerate(surf_arcs):
        objs.append(_make_lightning_arc(f"{prefix}_SurfArc{idx}", p0, p1, bow, rng, radius=0.0048, segs_along=9, jitter=0.022, mat=mats["arc"]))

    return objs


def _build_holo_disc_cluster(
    prefix: str,
    loc,
    rot_deg,
    radius: float,
    thick: float,
    mat_holo,
    mat_inner,
    mat_outer,
    mat_alt,
    mat_arc,
    telemetry_nodes: int,
    cardinal_ticks: bool,
    radar_sweep_arcs: bool,
    is_secondary: bool = False,
) -> list:
    objs = []

    # Circular holographic schematic projection disc
    objs.append(
        P.make_uv_disc(
            f"{prefix}_Disc",
            radius=radius,
            segs=48,
            thick=thick,
            mat=mat_holo,
            loc=loc,
            rot_deg=rot_deg,
        )
    )

    # Inner glowing rim ring directly hugging the circular schematic
    objs.append(
        P.make_torus_ring(
            f"{prefix}_RingInner",
            major_r=radius * 1.03,
            minor_r=0.0052 if not is_secondary else 0.0044,
            major_seg=48,
            minor_seg=8,
            mat=mat_inner,
            loc=loc,
            rot_deg=rot_deg,
        )
    )

    # Outer concentric violet/emerald/cyan halo ring
    outer_r = radius * 1.135
    objs.append(
        P.make_torus_ring(
            f"{prefix}_RingOuter",
            major_r=outer_r,
            minor_r=0.0044 if not is_secondary else 0.0036,
            major_seg=48,
            minor_seg=8,
            mat=mat_outer,
            loc=loc,
            rot_deg=rot_deg,
        )
    )

    # Floating broken outer gimbal arc segments
    if not is_secondary:
        arc_specs = [(18.0, 86.0, mat_alt), (138.0, 206.0, mat_outer), (258.0, 326.0, mat_inner)]
        arc_r = radius * 1.21
        arc_mr = 0.0060
    elif radar_sweep_arcs:
        arc_specs = [(-22.0, 108.0, mat_alt), (156.0, 286.0, mat_outer)]
        arc_r = radius * 1.225
        arc_mr = 0.0052
    else:
        arc_specs = [(24.0, 136.0, mat_alt), (204.0, 316.0, mat_inner)]
        arc_r = radius * 1.20
        arc_mr = 0.0044

    for ai, (s_deg, e_deg, a_mat) in enumerate(arc_specs):
        objs.append(
            _make_partial_arc_tube(
                f"{prefix}_Arc{ai}",
                loc=loc,
                rot_deg=rot_deg,
                major_r=arc_r,
                minor_r=arc_mr,
                start_deg=s_deg,
                end_deg=e_deg,
                steps=16,
                segs=7,
                taper_ends=True,
                mat=a_mat,
            )
        )

    # Telemetry node beads spaced cleanly along the outer halo ring
    node_count = telemetry_nodes if not is_secondary else 4
    for ni in range(node_count):
        ang = math.radians(ni * (360.0 / node_count) + (22.5 if is_secondary else 15.0))
        np_local = (math.cos(ang) * outer_r, 0.0, math.sin(ang) * outer_r)
        objs.append(
            P.make_uv_sphere(
                f"{prefix}_Node{ni}",
                radius=0.0095 if not is_secondary else 0.0075,
                segs=10,
                rings=7,
                mat=mat_arc,
                loc=_xform_pt(np_local, loc, rot_deg),
            )
        )

    # Crisp cardinal lock-on crosshair ticks bridging inner and outer rings
    if cardinal_ticks and not is_secondary:
        for ti, deg in enumerate((0.0, 90.0, 180.0, 270.0)):
            ang = math.radians(deg)
            p_in = _xform_pt((math.cos(ang) * radius * 0.99, 0.0, math.sin(ang) * radius * 0.99), loc, rot_deg)
            p_out = _xform_pt((math.cos(ang) * radius * 1.18, 0.0, math.sin(ang) * radius * 1.18), loc, rot_deg)
            objs.append(_make_beam_between(f"{prefix}_Tick{ti}", p_in, p_out, 0.0042, 0.0026, sides=6, mat=mat_arc))

    return objs


def _build_holo_discs(prefix: str, spec: dict, mats: dict) -> list:
    objs = []
    # Twin primary front-flanking holographic schematic projection discs (angled -22 deg / +22 deg)
    # Positioned strictly outside |x|+|y| <= 0.40 so zero geometry clips the pyramid corners!
    prim_configs = [
        ("FrontL", (-0.38, -0.31, -0.04), (-4.0, 0.0, -22.0), 0.275),
        ("FrontR", (0.38, -0.31, -0.04), (-4.0, 0.0, 22.0), 0.275),
    ]
    for label, loc, rot_deg, rad in prim_configs:
        objs.extend(
            _build_holo_disc_cluster(
                f"{prefix}_{label}",
                loc=loc,
                rot_deg=rot_deg,
                radius=rad,
                thick=0.005,
                mat_holo=mats["holo"],
                mat_inner=mats["ring_mid"],
                mat_outer=mats["ring_outer"],
                mat_alt=mats["ring_alt"],
                mat_arc=mats["arc"],
                telemetry_nodes=spec["telemetry_nodes"],
                cardinal_ticks=spec["cardinal_ticks"],
                radar_sweep_arcs=spec["radar_sweep_arcs"],
                is_secondary=False,
            )
        )

    # Staggered secondary rear holographic echo discs peeking cleanly above the upper shoulders
    # and mirroring symmetrically in back & 3/4 views (matching icon_blueprint_epic.png!).
    sec_configs = [
        ("RearL", (-0.33, 0.30, 0.11), (5.0, 0.0, 24.0), 0.222),
        ("RearR", (0.33, 0.30, 0.11), (5.0, 0.0, -24.0), 0.222),
    ]
    for label, loc, rot_deg, rad in sec_configs:
        objs.extend(
            _build_holo_disc_cluster(
                f"{prefix}_{label}",
                loc=loc,
                rot_deg=rot_deg,
                radius=rad,
                thick=0.004,
                mat_holo=mats["holo"],
                mat_inner=mats["ring_alt"],
                mat_outer=mats["ring_mid"],
                mat_alt=mats["ring_outer"],
                mat_arc=mats["arc"],
                telemetry_nodes=spec["telemetry_nodes"],
                cardinal_ticks=spec["cardinal_ticks"],
                radar_sweep_arcs=spec["radar_sweep_arcs"],
                is_secondary=True,
            )
        )

    return objs


# =============================================================================
# MAIN BUILDER
# =============================================================================

def build_one_epic_blueprint(spec: dict, trims: dict, do_qa: bool, qa_tile: int, qa_samples: int) -> Path:
    bp_id = spec["id"]
    target_icon = P.BLUEPRINT_TARGET_ICONS[bp_id]
    if not target_icon.exists():
        raise FileNotFoundError(f"Missing blueprint target icon for {bp_id}: {target_icon}")

    P.reset_scene()

    holo_tex = P.build_blueprint_schematic_textures(
        bp_id=bp_id,
        target_icon_path=target_icon,
        primary_rgb=spec["primary_rgb"],
        accent_rgb=spec["accent_rgb"],
        bg_rgb=spec["bg_rgb"],
        circular=True,
        size=512,
    )

    obsidian_mat = P.make_mat_from_trim(trims["obsidian_steel"])
    gold_mat = P.make_mat_from_trim(trims["gold"])
    mat_specs = [
        P.register_unity_mat_spec(trims["obsidian_steel"]["mat_name"], "Blueprints", existing_mat_guid=trims["obsidian_steel"]["mat_guid"]),
        P.register_unity_mat_spec(trims["gold"]["mat_name"], "Blueprints", existing_mat_guid=trims["gold"]["mat_guid"]),
    ]

    holo_mat_name = f"Mat_{bp_id}_Holo"
    holo_mat = P.make_blender_pbr_mat(
        name=holo_mat_name,
        albedo_path=holo_tex["albedo"],
        normal_path=holo_tex["normal"],
        metallic_path=holo_tex["metallic"],
        emissive_path=holo_tex["emissive"],
        emission_strength=0.78,
        metallic=0.0,
        roughness=0.08,
        ior=1.45,
        alpha_from_tex=True,
        double_sided=True,
        bump_strength=0.45,
    )
    mat_specs.append(
        P.register_unity_mat_spec(
            mat_name=holo_mat_name,
            kind="Blueprints",
            albedo_guid=holo_tex["albedo_guid"],
            normal_guid=holo_tex["normal_guid"],
            metallic_guid=holo_tex["metallic_guid"],
            emissive_guid=holo_tex["emissive_guid"],
            base_color=(1.0, 1.0, 1.0, 0.92),
            emission_color=spec["holo_emit_unity"],
            metallic=0.0,
            smoothness=0.92,
            bump_scale=0.45,
            transparent=True,
            double_sided=True,
        )
    )

    core_mat, core_spec = _make_emissive_mat(
        f"Mat_{bp_id}_Core", spec["core_rgb"], spec["core_emit_unity"], emit_strength_blender=5.0, smoothness=0.95
    )
    aura_emit_unity = tuple(c * 0.55 for c in spec["core_emit_unity"])
    aura_mat, aura_spec = _make_emissive_mat(
        f"Mat_{bp_id}_Aura", spec["core_rgb"], aura_emit_unity, emit_strength_blender=1.7, alpha=0.26, transparent=True, double_sided=True, smoothness=0.92
    )
    seam_mat, seam_spec = _make_emissive_mat(
        f"Mat_{bp_id}_Seam", spec["seam_rgb"], spec["seam_emit_unity"], emit_strength_blender=2.8, smoothness=0.90
    )
    arc_mat, arc_spec = _make_emissive_mat(
        f"Mat_{bp_id}_Arc", spec["arc_rgb"], spec["arc_emit_unity"], emit_strength_blender=4.2, smoothness=0.95
    )
    ring_outer_mat, ring_outer_spec = _make_emissive_mat(
        f"Mat_{bp_id}_RingOuter", spec["ring_outer_rgb"], spec["ring_outer_emit_unity"], emit_strength_blender=2.4, smoothness=0.92
    )
    ring_mid_mat, ring_mid_spec = _make_emissive_mat(
        f"Mat_{bp_id}_RingMid", spec["ring_mid_rgb"], spec["ring_mid_emit_unity"], emit_strength_blender=2.4, smoothness=0.92
    )
    ring_alt_mat, ring_alt_spec = _make_emissive_mat(
        f"Mat_{bp_id}_RingAlt", spec["ring_alt_rgb"], spec["ring_alt_emit_unity"], emit_strength_blender=2.2, smoothness=0.92
    )

    mat_specs.extend([core_spec, aura_spec, seam_spec, arc_spec, ring_outer_spec, ring_mid_spec, ring_alt_spec])
    mats = {
        "obsidian": obsidian_mat,
        "gold": gold_mat,
        "holo": holo_mat,
        "core": core_mat,
        "aura": aura_mat,
        "seam": seam_mat,
        "arc": arc_mat,
        "ring_outer": ring_outer_mat,
        "ring_mid": ring_mid_mat,
        "ring_alt": ring_alt_mat,
    }

    objs = []
    objs.extend(_build_split_octahedron(bp_id, spec, mats))
    objs.extend(_build_core_and_arcs(bp_id, spec, mats))
    objs.extend(_build_holo_discs(bp_id, spec, mats))

    qa_row = QA_DIR / f"row_{bp_id}.png"
    ref_2d = P.SHIPFORGE_UI_DIR / "icon_blueprint_epic.png"
    if not ref_2d.exists():
        ref_2d = target_icon

    P.export_asset_bundle(
        asset_id=bp_id,
        kind="Blueprints",
        mesh_objs=objs,
        mat_specs=mat_specs,
        target_extent=1.0,
        ref_2d_path=ref_2d,
        qa_out_row=qa_row,
        qa_tile=qa_tile,
        qa_samples=qa_samples,
        do_qa=do_qa,
    )
    return qa_row


def main():
    do_qa, only_ids, qa_tile, qa_samples = parse_args()
    trims = P.ensure_shared_trim_pbr("Blueprints")

    selected = [s for s in BLUEPRINT_SPECS if (only_ids is None or s["id"] in only_ids)]
    if not selected:
        raise RuntimeError(f"No matching Epic blueprint specs for --only={only_ids}")

    row_paths = []
    for spec in selected:
        row_paths.append(build_one_epic_blueprint(spec, trims, do_qa, qa_tile, qa_samples))

    if do_qa:
        QA_DIR.mkdir(parents=True, exist_ok=True)
        sheet_path = QA_DIR / "sheet_bp_epic.png"
        P.compose_vertical_sheet(row_paths, sheet_path)
        print(f"[QA_SHEET] {sheet_path}")


if __name__ == "__main__":
    main()
