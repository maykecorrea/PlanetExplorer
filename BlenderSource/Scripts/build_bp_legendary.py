"""
build_bp_legendary.py
Blender 4.0.2 -> Unity 6.7 (URP/Lit) builder for the 4 Legendary Ship Forge Blueprints.

Design: Winged Sovereign Celestial Astrolabe Codex (matching icon_blueprint_legendary.png):
  - Double-framed beveled gold, bronze & obsidian_steel rectangular codex with real
    circular center portal aperture, top crown arch peak, bottom sovereign tip,
    stepped inner molding, corner star bosses, riveted scrollwork vines, and quadrant
    celestial sun-star medallions.
  - Sweeping sculpted feathered golden seraph wings (left & right): 2 layered tiers of
    7 individually curved sculpted feather blades (`make_sculpted_feather`, 28 feathers total)
    fanning upward and outward from armored shoulder wing-mounts with curved crest arches.
  - 3 interlocking tilted gold & bronze astrolabe/orrery gimbal rings (`make_torus_ring`)
    with graduation tick studs, 4 mounted celestial clockwork gears (`make_gear_ring`),
    and glowing cyan-gold star beads & bezel clasps placed mathematically along the rings.
  - Central radiant circular holographic portal disc (`make_uv_disc`, transparent & double-sided)
    displaying each blueprint's unique target weapon/shield/warp/AI schematic extracted directly
    from its real 2D UI icon via `build_blueprint_schematic_textures`.

Usage:
  blender --background --python BlenderSource/Scripts/build_bp_legendary.py -- [--no-qa] [--only id1,id2]
"""

import math
import sys
from pathlib import Path

SCRIPT_DIR = Path(__file__).resolve().parent
if str(SCRIPT_DIR) not in sys.path:
    sys.path.insert(0, str(SCRIPT_DIR))

import bpy
import bmesh
from mathutils import Euler, Vector

import aaa_gem_bp_pipeline as P


QA_DIR = Path("/tmp/pe_jb_qa")
QA_SHEET_PATH = QA_DIR / "sheet_bp_legendary.png"

# All 4 Legendary Ship Forge blueprints in canonical showcase order
LEGENDARY_SPECS = [
    {
        "id": "bp_ship_wpn_nova_plasma_cannon",
        "label": "Nova Plasma Cannon",
        "primary_rgb": (75, 210, 255),     # radiant cyan-gold
        "accent_rgb": (255, 222, 125),
        "bg_rgb": (22, 28, 48),
        "gem_rgb": (0.24, 0.86, 1.00),
        "gem_em": (0.36, 1.85, 2.55),
        "star_rgb": (1.00, 0.88, 0.46),
        "star_em": (2.35, 1.82, 0.68),
        "ring_tilt_offset": (0.0, 0.0, 0.0),
    },
    {
        "id": "bp_ship_shield_aegis_prism",
        "label": "Aegis Prism Shield",
        "primary_rgb": (105, 228, 255),    # radiant iceblue-gold
        "accent_rgb": (255, 232, 152),
        "bg_rgb": (20, 30, 52),
        "gem_rgb": (0.42, 0.92, 1.00),
        "gem_em": (0.62, 1.95, 2.60),
        "star_rgb": (1.00, 0.91, 0.58),
        "star_em": (2.40, 1.96, 0.84),
        "ring_tilt_offset": (3.0, -4.0, 5.0),
    },
    {
        "id": "bp_ship_warp_tachyon_core",
        "label": "Tachyon Warp Core",
        "primary_rgb": (68, 192, 255),     # radiant azure-gold
        "accent_rgb": (255, 218, 118),
        "bg_rgb": (18, 26, 52),
        "gem_rgb": (0.22, 0.78, 1.00),
        "gem_em": (0.34, 1.65, 2.65),
        "star_rgb": (1.00, 0.85, 0.42),
        "star_em": (2.30, 1.76, 0.62),
        "ring_tilt_offset": (-3.0, 4.0, -4.0),
    },
    {
        "id": "bp_ship_ai_sovereign_singularity",
        "label": "Sovereign Singularity AI",
        "primary_rgb": (135, 220, 255),    # radiant starlight-gold
        "accent_rgb": (255, 236, 165),
        "bg_rgb": (24, 24, 52),
        "gem_rgb": (0.56, 0.90, 1.00),
        "gem_em": (0.86, 1.90, 2.70),
        "star_rgb": (1.00, 0.94, 0.68),
        "star_em": (2.55, 2.15, 1.05),
        "ring_tilt_offset": (2.0, 3.0, 7.0),
    },
]


# =============================================================================
# CLI PARSING & TRANSFORM HELPERS
# =============================================================================

def parse_args():
    raw = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else sys.argv[1:]
    do_qa = True
    only_ids = []
    i = 0
    while i < len(raw):
        arg = raw[i]
        if arg == "--no-qa":
            do_qa = False
        elif arg == "--only" and i + 1 < len(raw):
            i += 1
            for token in raw[i].split(","):
                t = token.strip()
                if t:
                    only_ids.append(t)
        elif arg.startswith("--only="):
            for token in arg.split("=", 1)[1].split(","):
                t = token.strip()
                if t:
                    only_ids.append(t)
        i += 1
    return do_qa, set(only_ids)


def _apply_transform(obj, loc=(0.0, 0.0, 0.0), rot_deg=(0.0, 0.0, 0.0), scale=(1.0, 1.0, 1.0)):
    obj.location = loc
    obj.rotation_euler = tuple(math.radians(a) for a in rot_deg)
    obj.scale = scale
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    return obj


def _ring_point_and_tangent(major_r, angle_deg, rot_deg, loc):
    """Return world-space (point, tangent, normal) on a torus built by P.make_torus_ring (local X-Z plane)."""
    a = math.radians(angle_deg)
    p_local = Vector((math.cos(a) * major_r, 0.0, math.sin(a) * major_r))
    t_local = Vector((-math.sin(a), 0.0, math.cos(a)))
    n_local = Vector((0.0, 1.0, 0.0))  # ring face normal
    rot_m = Euler(tuple(math.radians(v) for v in rot_deg), "XYZ").to_matrix()
    center = Vector(loc)
    return center + (rot_m @ p_local), (rot_m @ t_local).normalized(), (rot_m @ n_local).normalized()


def _rot_deg_from_basis(y_normal: Vector, z_hint: Vector = Vector((0.0, 0.0, 1.0))):
    """Compute XYZ Euler degrees aligning local +Y axis to y_normal (for make_gear_ring facing out of ring plane)."""
    yn = y_normal.normalized()
    zh = z_hint.normalized()
    if abs(yn.dot(zh)) > 0.94:
        zh = Vector((1.0, 0.0, 0.0))
    xn = yn.cross(zh).normalized()
    zn = xn.cross(yn).normalized()
    # Blender basis columns: X=xn, Y=yn, Z=zn -> check handedness: xn x yn = zn (Wait: yn x zn = xn)
    xn = yn.cross(zn).normalized()
    from mathutils import Matrix
    mat = Matrix((
        (xn.x, yn.x, zn.x),
        (xn.y, yn.y, zn.y),
        (xn.z, yn.z, zn.z),
    ))
    eu = mat.to_euler("XYZ")
    return (math.degrees(eu.x), math.degrees(eu.y), math.degrees(eu.z))


def _ray_chamfer_rect_hit(cos_a: float, sin_a: float, rx: float, rz: float, ch: float):
    """Exact ray intersection from origin along (cos_a, sin_a) against centered chamfered rectangle."""
    poly = P.poly_chamfer_rect(rx=rx, rz=rz, ch=ch)
    n = len(poly)
    best_t = None
    dx, dz = cos_a, sin_a
    for i in range(n):
        x1, z1 = poly[i]
        x2, z2 = poly[(i + 1) % n]
        ex, ez = x2 - x1, z2 - z1
        denom = dx * ez - dz * ex
        if abs(denom) < 1e-9:
            continue
        t = (x1 * ez - z1 * ex) / denom
        u = (x1 * dz - z1 * dx) / denom
        if t > 0.0 and -1e-6 <= u <= 1.0 + 1e-6:
            if best_t is None or t < best_t:
                best_t = t
    if best_t is None:
        return (cos_a * rx, sin_a * rz)
    return (cos_a * best_t, sin_a * best_t)


def make_codex_plate_with_aperture(
    name: str,
    rx: float = 0.278,
    rz: float = 0.376,
    ch: float = 0.048,
    r_hole: float = 0.222,
    depth: float = 0.046,
    segs: int = 64,
    bevel_w: float = 0.0045,
    mat=None,
):
    """
    Manifold upright rectangular chamfered codex plate (in X-Z plane) with a true circular
    portal aperture through the center so the holographic disc gleams from front AND back.
    Inserts the exact 8 chamfer corners sorted by polar angle to preserve razor-sharp edges.
    """
    corner_angles = [math.atan2(pz, px) for (px, pz) in P.poly_chamfer_rect(rx=rx, rz=rz, ch=ch)]
    angles = [2.0 * math.pi * i / segs - math.pi for i in range(segs)]
    for ca in corner_angles:
        if all(abs(math.atan2(math.sin(ca - a), math.cos(ca - a))) > 0.008 for a in angles):
            angles.append(ca)
    angles.sort()

    hy = depth * 0.5
    bm = bmesh.new()
    in_f, in_b, out_f, out_b = [], [], [], []
    for a in angles:
        ca, sa = math.cos(a), math.sin(a)
        ix, iz = ca * r_hole, sa * r_hole
        ox, oz = _ray_chamfer_rect_hit(ca, sa, rx, rz, ch)
        in_f.append(bm.verts.new((ix, -hy, iz)))
        in_b.append(bm.verts.new((ix, hy, iz)))
        out_f.append(bm.verts.new((ox, -hy, oz)))
        out_b.append(bm.verts.new((ox, hy, oz)))

    n = len(angles)
    for i in range(n):
        j = (i + 1) % n
        bm.faces.new((in_f[i], out_f[i], out_f[j], in_f[j]))    # front
        bm.faces.new((out_b[i], in_b[i], in_b[j], out_b[j]))    # back
        bm.faces.new((out_f[i], out_b[i], out_b[j], out_f[j]))  # outer wall
        bm.faces.new((in_b[i], in_f[i], in_f[j], in_b[j]))      # inner circular aperture wall

    obj = P._finalize_bmesh(name, bm, mat=mat, flat_shade=True)
    if bevel_w > 0.0:
        P.apply_bevel(obj, width=bevel_w, segments=2, angle_limit_deg=28.0)
    P.assign_box_uv(obj, scale=2.2)
    return obj


def make_kite_plate(name: str, rx=0.048, rz_top=0.088, rz_bot=0.056, mid_z=0.0, depth=0.036, bevel_w=0.004, mat=None, loc=(0, 0, 0), rot_deg=(0, 0, 0)):
    """Beveled solid sovereign kite/diamond housing plate (for crown peak, bottom tip & finials)."""
    poly = P.poly_kite(rx=rx, rz_top=rz_top, rz_bot=rz_bot, mid_z=mid_z)
    hy = depth * 0.5
    bm = bmesh.new()
    vf = [bm.verts.new((px, -hy, pz)) for (px, pz) in poly]
    vb = [bm.verts.new((px, hy, pz)) for (px, pz) in poly]
    cf = bm.verts.new((0.0, -hy - depth * 0.18, mid_z))
    cb = bm.verts.new((0.0, hy + depth * 0.18, mid_z))
    n = len(poly)
    for i in range(n):
        j = (i + 1) % n
        bm.faces.new((cf, vf[j], vf[i]))
        bm.faces.new((cb, vb[i], vb[j]))
        bm.faces.new((vf[i], vf[j], vb[j], vb[i]))
    obj = P._finalize_bmesh(name, bm, mat=mat, flat_shade=True)
    if bevel_w > 0.0:
        P.apply_bevel(obj, width=bevel_w, segments=1, angle_limit_deg=22.0)
    _apply_transform(obj, loc=loc, rot_deg=rot_deg)
    P.assign_box_uv(obj, scale=2.6)
    return obj


def make_mirrored_pair_curves(prefix: str, pts_right, radius: float, mat, closed: bool = False, depth_scale: float = 1.0):
    """Build left/right X-mirrored smooth curve tubes front & back where requested."""
    objs = []
    objs.append(P.make_curve_tube(f"{prefix}_R", pts_right, radius=radius, segs=10, mat=mat, closed=closed, depth_scale=depth_scale))
    pts_left = [(-p[0], p[1], p[2]) for p in pts_right]
    objs.append(P.make_curve_tube(f"{prefix}_L", pts_left, radius=radius, segs=10, mat=mat, closed=closed, depth_scale=depth_scale))
    return objs


def make_star_octa(name: str, radius: float = 0.022, mat=None, loc=(0, 0, 0), rot_deg=(0, 0, 0)):
    """Tiny 6-point sculpted celestial star-diamond bead (radiant silhouette on rings & medallions)."""
    bm = bmesh.new()
    w = radius * 0.36
    tips = [
        bm.verts.new((0, 0, radius)),
        bm.verts.new((0, 0, -radius)),
        bm.verts.new((radius, 0, 0)),
        bm.verts.new((-radius, 0, 0)),
        bm.verts.new((0, radius * 0.65, 0)),
        bm.verts.new((0, -radius * 0.65, 0)),
    ]
    mids = [
        bm.verts.new((w, -w * 0.6, w)),
        bm.verts.new((-w, -w * 0.6, w)),
        bm.verts.new((-w, -w * 0.6, -w)),
        bm.verts.new((w, -w * 0.6, -w)),
        bm.verts.new((w, w * 0.6, w)),
        bm.verts.new((-w, w * 0.6, w)),
        bm.verts.new((-w, w * 0.6, -w)),
        bm.verts.new((w, w * 0.6, -w)),
    ]
    # Top pyramid + Bottom pyramid + sides
    top, bot, xp, xm, yp, ym = tips
    mf0, mf1, mf2, mf3, mb0, mb1, mb2, mb3 = mids
    tris = [
        (top, mf0, mf1), (top, mf1, mb1), (top, mb1, mb0), (top, mb0, mf0),
        (bot, mf2, mf3), (bot, mf3, mb3), (bot, mb3, mb2), (bot, mb2, mf2),
        (xp, mf3, mf0), (xp, mf0, mb0), (xp, mb0, mb3), (xp, mb3, mf3),
        (xm, mf1, mf2), (xm, mf2, mb2), (xm, mb2, mb1), (xm, mb1, mf1),
        (ym, mf1, mf0), (ym, mf0, mf3), (ym, mf3, mf2), (ym, mf2, mf1),
        (yp, mb0, mb1), (yp, mb1, mb2), (yp, mb2, mb3), (yp, mb3, mb0),
    ]
    for tri in tris:
        try:
            bm.faces.new(tri)
        except ValueError:
            pass
    obj = P._finalize_bmesh(name, bm, mat=mat, flat_shade=True)
    _apply_transform(obj, loc=loc, rot_deg=rot_deg)
    P.assign_front_planar_uv(obj, pad=0.05, fit_square=True)
    return obj


# =============================================================================
# SUB-ASSEMBLY BUILDERS
# =============================================================================

def build_codex_frame(prefix: str, m_gold, m_bronze, m_obsidian, m_cyan, m_star):
    """
    Ornate double-framed beveled rectangular codex chassis with true circular portal cutout,
    top crown arch peak, bottom sovereign tip, corner star bosses, compass arrow finials,
    riveted scrollwork vines, and quadrant celestial sun-star medallions.
    """
    parts = []

    # 1. Core codex chassis plate (valid[0] centered at origin with identity transform!)
    chassis = make_codex_plate_with_aperture(
        f"{prefix}_Chassis",
        rx=0.278, rz=0.376, ch=0.048, r_hole=0.222,
        depth=0.044, segs=64, bevel_w=0.0045, mat=m_obsidian,
    )
    parts.append(chassis)

    # Raised inner engraved bronze panel (slightly proud on front & back inside outer rail)
    bronze_plate = make_codex_plate_with_aperture(
        f"{prefix}_BronzePanel",
        rx=0.254, rz=0.350, ch=0.036, r_hole=0.222,
        depth=0.052, segs=64, bevel_w=0.0038, mat=m_bronze,
    )
    parts.append(bronze_plate)

    # 2. Double-framed beveled molding rails (outer gold + inner bronze stepped rail)
    outer_poly = P.poly_chamfer_rect(rx=0.274, rz=0.372, ch=0.046)
    inner_poly = P.poly_chamfer_rect(rx=0.242, rz=0.338, ch=0.032)
    for tag, y_off in (("F", -0.024), ("B", 0.024)):
        parts.append(P.make_bezel_frame(
            f"{prefix}_OuterGoldRail_{tag}", outer_poly,
            radius=0.0155, y_pos=y_off, scale_xz=1.0, minor_seg=10, mat=m_gold, depth_scale=1.15,
        ))
        parts.append(P.make_bezel_frame(
            f"{prefix}_InnerBronzeRail_{tag}", inner_poly,
            radius=0.0095, y_pos=y_off * 1.12, scale_xz=1.0, minor_seg=8, mat=m_bronze, depth_scale=1.1,
        ))
    # Thick outer perimeter edge guard collar wrapping the seam at y=0
    parts.append(P.make_bezel_frame(
        f"{prefix}_MidRimGold", P.poly_chamfer_rect(rx=0.284, rz=0.382, ch=0.050),
        radius=0.012, y_pos=0.0, scale_xz=1.0, minor_seg=8, mat=m_gold, depth_scale=1.35,
    ))

    # Glowing cyan inlay edge channels (top, bottom, left & right mid borders matching icon!)
    for sy_side, s_tag in ((-1.0, "F"), (1.0, "B")):
        y_in = sy_side * 0.030
        for sz, z_tag in ((1.0, "T"), (-1.0, "B")):
            # Horizontal cyan trim bars flanking the crown/tip spine
            for sx in (-1.0, 1.0):
                parts.append(P.make_beveled_box(
                    f"{prefix}_CyanEdgeH_{s_tag}_{z_tag}_{int(sx)}",
                    size=(0.088, 0.008, 0.010), bevel=0.002, segs=1, mat=m_cyan,
                    loc=(sx * 0.118, y_in, sz * 0.354),
                ))
            # Vertical cyan spine groove leading from portal collar to crown/tip crystal
            parts.append(P.make_beveled_box(
                f"{prefix}_CyanSpineV_{s_tag}_{z_tag}",
                size=(0.013, 0.009, 0.104), bevel=0.002, segs=1, mat=m_cyan,
                loc=(0.0, sy_side * 0.034, sz * 0.308),
            ))
        # Side vertical cyan trim slits flanking the wings
        for sx in (-1.0, 1.0):
            for sz_bar in (0.195, -0.195):
                parts.append(P.make_beveled_box(
                    f"{prefix}_CyanEdgeV_{s_tag}_{int(sx)}_{int(sz_bar*100)}",
                    size=(0.009, 0.008, 0.072), bevel=0.002, segs=1, mat=m_cyan,
                    loc=(sx * 0.258, y_in, sz_bar),
                ))

    # 3. Top Crown Arch Peak (+Z) & Bottom Sovereign Tip (-Z)
    for sz, c_tag in ((1.0, "Crown"), (-1.0, "Tip")):
        # Central vertical sculpted rib wrapping the glowing cyan spine
        for sx in (-1.0, 1.0):
            parts.append(P.make_beveled_box(
                f"{prefix}_{c_tag}Rib_{int(sx)}",
                size=(0.020, 0.070, 0.128), bevel=0.004, segs=2, mat=m_gold,
                loc=(sx * 0.022, 0.0, sz * 0.308),
            ))
        # Outer sovereign diamond/kite frame housing + bronze inner cup
        parts.append(make_kite_plate(
            f"{prefix}_{c_tag}HousingGold",
            rx=0.056, rz_top=(0.092 if sz > 0 else 0.068), rz_bot=(0.068 if sz > 0 else 0.092),
            depth=0.054, bevel_w=0.005, mat=m_gold, loc=(0.0, 0.0, sz * 0.398),
        ))
        parts.append(make_kite_plate(
            f"{prefix}_{c_tag}CupBronze",
            rx=0.036, rz_top=(0.060 if sz > 0 else 0.044), rz_bot=(0.044 if sz > 0 else 0.060),
            depth=0.062, bevel_w=0.003, mat=m_bronze, loc=(0.0, 0.0, sz * 0.398),
        ))
        # Glowing cyan sovereign lozenge crystal peeking cleanly out front & back
        gem_kite = P.make_cut_gem(
            f"{prefix}_{c_tag}Gem",
            P.poly_kite(rx=0.023, rz_top=0.040, rz_bot=0.034, mid_z=0.0),
            depth_front=0.042, depth_back=0.042, table_scale=0.45,
            mat=m_cyan, flat_shade=True, bevel_w=0.0018,
        )
        _apply_transform(gem_kite, loc=(0.0, 0.0, sz * 0.398), rot_deg=(0.0, 0.0 if sz > 0 else 180.0, 0.0))
        parts.append(gem_kite)

        # Sweeping arched crown/tip shoulder moldings curving into the outer chamfered frame
        arch_pts_r = [
            (0.032, 0.0, sz * 0.448),
            (0.072, 0.0, sz * 0.412),
            (0.118, 0.0, sz * 0.386),
            (0.175, 0.0, sz * 0.376),
        ]
        parts.extend(make_mirrored_pair_curves(f"{prefix}_{c_tag}Arch", arch_pts_r, radius=0.015, mat=m_gold, depth_scale=1.3))
        parts.extend(make_mirrored_pair_curves(
            f"{prefix}_{c_tag}ArchF", [(x, -0.020, z * 0.99) for (x, _, z) in arch_pts_r],
            radius=0.009, mat=m_bronze, depth_scale=1.1,
        ))
        parts.extend(make_mirrored_pair_curves(
            f"{prefix}_{c_tag}ArchB", [(x, 0.020, z * 0.99) for (x, _, z) in arch_pts_r],
            radius=0.009, mat=m_bronze, depth_scale=1.1,
        ))

    # 4. Left & Right Meridian Compass Arrow Finials (pointing inward toward portal collar)
    for sx, s_tag in ((1.0, "R"), (-1.0, "L")):
        inward_rot_y = -90.0 if sx > 0 else 90.0
        parts.append(make_kite_plate(
            f"{prefix}_MeridianFinial_{s_tag}",
            rx=0.034, rz_top=0.044, rz_bot=0.044,
            depth=0.056, bevel_w=0.0035, mat=m_gold,
            loc=(sx * 0.258, 0.0, 0.0), rot_deg=(0.0, inward_rot_y, 0.0),
        ))
        m_gem = P.make_cut_gem(
            f"{prefix}_MeridianGem_{s_tag}",
            P.poly_kite(rx=0.016, rz_top=0.030, rz_bot=0.022),
            depth_front=0.036, depth_back=0.036, table_scale=0.45,
            mat=m_cyan, flat_shade=True, bevel_w=0.0012,
        )
        _apply_transform(m_gem, loc=(sx * 0.242, 0.0, 0.0), rot_deg=(0.0, inward_rot_y, 0.0))
        parts.append(m_gem)

    # 5. Four Corner Star Bosses (stepped square gold mounts + octagonal bronze cup + glowing cyan cabochon)
    for sx in (-1.0, 1.0):
        for sz in (-1.0, 1.0):
            cx, cz = sx * 0.228, sz * 0.326
            tag = f"{'R' if sx > 0 else 'L'}{'T' if sz > 0 else 'B'}"
            parts.append(P.make_beveled_box(
                f"{prefix}_CornerBoss_{tag}",
                size=(0.068, 0.064, 0.068), bevel=0.007, segs=2, mat=m_gold,
                loc=(cx, 0.0, cz), rot_deg=(0.0, 0.0, 0.0),
            ))
            for sy_f, fb in ((-1.0, "F"), (1.0, "B")):
                parts.append(P.make_cylinder(
                    f"{prefix}_CornerCup_{tag}_{fb}",
                    radius=0.024, length=0.016, segs=8, mat=m_obsidian,
                    loc=(cx, sy_f * 0.030, cz), rot_deg=(90.0, 22.5, 0.0), bevel=0.002,
                ))
                parts.append(P.make_uv_sphere(
                    f"{prefix}_CornerGem_{tag}_{fb}",
                    radius=0.016, segs=16, rings=10, mat=m_cyan,
                    loc=(cx, sy_f * 0.035, cz), scale=(1.0, 0.72, 1.0),
                ))
            # Rivet dots beside each corner boss
            for rx_o, rz_o in ((-sx * 0.052, 0.0), (0.0, -sz * 0.052)):
                for sy_f, fb in ((-1.0, "F"), (1.0, "B")):
                    parts.append(P.make_uv_sphere(
                        f"{prefix}_CornerRivet_{tag}_{fb}_{int(rx_o*1000)}_{int(rz_o*1000)}",
                        radius=0.0075, segs=10, rings=8, mat=m_gold,
                        loc=(cx + rx_o, sy_f * 0.029, cz + rz_o), scale=(1.0, 0.65, 1.0),
                    ))

    # 6. Riveted Scrollwork Vines & Quadrant Celestial Sun-Star Medallions (front & back!)
    for sy_f, fb in ((-1.0, "F"), (1.0, "B")):
        yv = sy_f * 0.029
        for sz, z_tag in ((1.0, "T"), (-1.0, "B")):
            # Sweeping symmetrical golden vine wrapping from corner boss around portal arc
            vine_pts = [
                (0.188, yv, sz * 0.308),
                (0.168, yv * 1.04, sz * 0.258),
                (0.198, yv * 1.04, sz * 0.214),
                (0.228, yv, sz * 0.200),
            ]
            parts.extend(make_mirrored_pair_curves(f"{prefix}_VineA_{fb}_{z_tag}", vine_pts, radius=0.0068, mat=m_gold))
            vine_pts_2 = [
                (0.052, yv, sz * 0.328),
                (0.088, yv * 1.03, sz * 0.305),
                (0.104, yv * 1.03, sz * 0.258),
                (0.072, yv, sz * 0.244),
            ]
            parts.extend(make_mirrored_pair_curves(f"{prefix}_VineB_{fb}_{z_tag}", vine_pts_2, radius=0.0055, mat=m_gold))

            # Miniature engraved celestial sun-star medallions in all 4 spandrel quadrants
            for sx, x_tag in ((1.0, "R"), (-1.0, "L")):
                mx, mz = sx * 0.132, sz * 0.292
                parts.append(P.make_torus_ring(
                    f"{prefix}_MedallionRing_{fb}_{x_tag}{z_tag}",
                    major_r=0.029, minor_r=0.0046, major_seg=24, minor_seg=8, mat=m_gold,
                    loc=(mx, yv, mz),
                ))
                parts.append(P.make_uv_sphere(
                    f"{prefix}_MedallionStar_{fb}_{x_tag}{z_tag}",
                    radius=0.010, segs=12, rings=8, mat=m_star,
                    loc=(mx, sy_f * 0.032, mz), scale=(1.0, 0.72, 1.0),
                ))
                # Crosshair spokes
                for rot_z in (0.0, 90.0):
                    parts.append(P.make_beveled_box(
                        f"{prefix}_MedSpoke_{fb}_{x_tag}{z_tag}_{int(rot_z)}",
                        size=(0.068, 0.005, 0.0045), bevel=0.001, segs=1, mat=m_gold,
                        loc=(mx, yv, mz), rot_deg=(0.0, rot_z, 0.0),
                    ))

        # Fine border rivets down left/right inner bronze molding rails
        for sx in (-1.0, 1.0):
            for rz in (-0.255, -0.145, -0.075, 0.075, 0.145, 0.255):
                parts.append(P.make_uv_sphere(
                    f"{prefix}_RailRivet_{fb}_{int(sx)}_{int(rz*1000)}",
                    radius=0.0062, segs=10, rings=6, mat=m_gold,
                    loc=(sx * 0.242, sy_f * 0.031, rz), scale=(1.0, 0.65, 1.0),
                ))

    # 7. Central Circular Portal Bezel Collar + 8 Compass Starburst Rays + Glowing Inner Halo
    parts.append(P.make_torus_ring(
        f"{prefix}_PortalOuterGold", major_r=0.238, minor_r=0.021, major_seg=56, minor_seg=14, mat=m_gold,
    ))
    parts.append(P.make_torus_ring(
        f"{prefix}_PortalMidObsidian", major_r=0.224, minor_r=0.011, major_seg=56, minor_seg=10, mat=m_obsidian,
    ))
    parts.append(P.make_torus_ring(
        f"{prefix}_PortalInnerGlow", major_r=0.214, minor_r=0.0058, major_seg=56, minor_seg=10, mat=m_cyan,
    ))
    # Front & back stepped chamfer bezel lips around portal opening
    for sy_f, fb in ((-1.0, "F"), (1.0, "B")):
        parts.append(P.make_torus_ring(
            f"{prefix}_PortalLip_{fb}", major_r=0.246, minor_r=0.0085, major_seg=56, minor_seg=10,
            mat=m_bronze, loc=(0.0, sy_f * 0.019, 0.0),
        ))
    # 8 compass starburst rays around portal ring (4 longer cardinal + 4 diagonal radiant spikes)
    for k in range(8):
        ang_deg = k * 45.0
        rad = math.radians(ang_deg)
        is_cardinal = (k % 2 == 0)
        dist = 0.268 if is_cardinal else 0.260
        spike = make_kite_plate(
            f"{prefix}_PortalRay_{k}",
            rx=(0.017 if is_cardinal else 0.013),
            rz_top=(0.036 if is_cardinal else 0.028),
            rz_bot=0.018,
            depth=(0.044 if is_cardinal else 0.036),
            bevel_w=0.0022,
            mat=m_gold if is_cardinal else m_star,
            loc=(math.cos(rad) * dist, 0.0, math.sin(rad) * dist),
            rot_deg=(0.0, 90.0 - ang_deg, 0.0),
        )
        parts.append(spike)
    # 12 delicate degree rivets around the golden portal ring (front & back)
    for k in range(12):
        ang = math.radians(k * 30.0 + 15.0)
        rx_r, rz_r = math.cos(ang) * 0.238, math.sin(ang) * 0.238
        for sy_f, fb in ((-1.0, "F"), (1.0, "B")):
            parts.append(P.make_uv_sphere(
                f"{prefix}_PortalStud_{fb}_{k}",
                radius=0.0068, segs=10, rings=6, mat=m_star if k % 3 == 0 else m_gold,
                loc=(rx_r, sy_f * 0.022, rz_r), scale=(1.0, 0.72, 1.0),
            ))

    return parts


def build_seraph_wings(prefix: str, m_gold, m_bronze, m_obsidian, m_cyan):
    """
    Sweeping sculpted feathered golden seraph wings on both Left (-X) and Right (+X) sides:
      - Armored sculpted shoulder wing-mount + curved C-crest arch + bronze pivot hub
      - 2 layered tiers of 7 individually curved sculpted feather blades (`P.make_sculpted_feather`)
        per side (14 per wing, 28 total!), mirror-symmetric in X, Y and Z curvature!
    """
    parts = []

    # Primary outer tier (7 long soaring golden flight feathers per wing)
    # Tapered soaring curve where uppermost plume f0 reaches highest AND widest like icon_blueprint_legendary.png
    # Tuple: (angle_deg_up, length, width, thick, curve_z_abs, root_dx, root_dz, root_y)
    primary_tier = [
        (49.0, 0.545, 0.088, 0.019, 0.056, 0.298, 0.118, 0.016),
        (39.0, 0.448, 0.085, 0.018, 0.048, 0.310, 0.098, 0.018),
        (28.0, 0.370, 0.081, 0.018, 0.041, 0.318, 0.078, 0.020),
        (17.0, 0.310, 0.077, 0.017, 0.034, 0.322, 0.060, 0.022),
        (5.0,  0.260, 0.073, 0.016, 0.028, 0.320, 0.042, 0.024),
        (-8.0, 0.216, 0.068, 0.015, 0.022, 0.315, 0.024, 0.026),
        (-21.0, 0.178, 0.062, 0.014, 0.018, 0.306, 0.006, 0.028),
    ]

    # Secondary inner covert tier (7 shorter overlapping golden feathers per wing, layered forward)
    covert_tier = [
        (46.0, 0.286, 0.074, 0.017, 0.035, 0.294, 0.098, -0.016),
        (34.0, 0.256, 0.072, 0.017, 0.031, 0.304, 0.080, -0.014),
        (22.0, 0.232, 0.070, 0.016, 0.027, 0.310, 0.064, -0.012),
        (11.0, 0.208, 0.067, 0.016, 0.023, 0.312, 0.048, -0.010),
        (-1.0, 0.184, 0.065, 0.015, 0.019, 0.308, 0.032, -0.008),
        (-14.0, 0.162, 0.061, 0.015, 0.016, 0.302, 0.016, -0.006),
        (-27.0, 0.140, 0.057, 0.014, 0.013, 0.294, 0.000, -0.004),
    ]

    for side, s_tag in ((1.0, "R"), (-1.0, "L")):
        # 1. Armored sculpted shoulder wing-mount bolted directly into codex side frame
        parts.append(P.make_beveled_box(
            f"{prefix}_WingMount_{s_tag}",
            size=(0.082, 0.062, 0.152), bevel=0.008, segs=2, mat=m_bronze,
            loc=(side * 0.292, 0.0, 0.068), rot_deg=(0.0, side * 6.0, 0.0),
        ))
        parts.append(P.make_beveled_box(
            f"{prefix}_WingCuffGold_{s_tag}",
            size=(0.062, 0.072, 0.118), bevel=0.007, segs=2, mat=m_gold,
            loc=(side * 0.308, 0.0, 0.066), rot_deg=(0.0, side * 10.0, 0.0),
        ))
        # Pivot drum + glowing cyan hinge core (front & back)
        parts.append(P.make_cylinder(
            f"{prefix}_WingPivot_{s_tag}",
            radius=0.030, length=0.078, segs=16, mat=m_obsidian,
            loc=(side * 0.304, 0.0, 0.068), rot_deg=(90.0, 0.0, 0.0), bevel=0.003,
        ))
        for sy_f, fb in ((-1.0, "F"), (1.0, "B")):
            parts.append(P.make_uv_sphere(
                f"{prefix}_WingPivotGem_{s_tag}_{fb}",
                radius=0.013, segs=12, rings=8, mat=m_cyan,
                loc=(side * 0.304, sy_f * 0.041, 0.068), scale=(1.0, 0.65, 1.0),
            ))

        # Sculpted curved golden shoulder crest arch (the swooping upper hook framing feather roots!)
        crest_pts = [
            (side * 0.268, 0.0, 0.145),
            (side * 0.312, -0.008, 0.184),
            (side * 0.356, -0.004, 0.192),
            (side * 0.344, 0.006, 0.132),
            (side * 0.328, 0.008, 0.062),
            (side * 0.296, 0.002, -0.012),
        ]
        crest_radii = [0.018, 0.022, 0.019, 0.017, 0.015, 0.011]
        parts.append(P.make_curve_tube(
            f"{prefix}_WingCrestArch_{s_tag}",
            crest_pts, radii=crest_radii, segs=10, mat=m_gold, depth_scale=1.18,
        ))
        # Bronze covert ridge bar behind the upper root arc for layered metallic contrast
        ridge_pts = [(x * 0.99, y - 0.020, z - 0.010) for (x, y, z) in crest_pts[1:5]]
        parts.append(P.make_curve_tube(
            f"{prefix}_WingCovertRidge_{s_tag}",
            ridge_pts, radius=0.011, segs=8, mat=m_bronze, depth_scale=1.1,
        ))

        # 2. Primary outer tier: 7 long sculpted feathers
        # Verified mirror symmetry: right uses rot_y=-ang & +curve_z; left uses rot_y=180+ang & -curve_z
        # so x_L == -x_R, y_L == y_R (both sweep gently back!), z_L == z_R!
        for idx, (ang, length, width, thick, cz, rx, rz, ry) in enumerate(primary_tier):
            rot_y = -ang if side > 0 else (180.0 + ang)
            curve_z = cz if side > 0 else -cz
            parts.append(P.make_sculpted_feather(
                f"{prefix}_FeatherPrimary_{s_tag}_{idx}",
                length=length, width=width, thick=thick, curve_z=curve_z,
                mat=m_gold, loc=(side * rx, ry, rz), rot_deg=(0.0, rot_y, 0.0),
            ))

        # 3. Secondary inner covert tier: 7 overlapping sculpted feathers
        for idx, (ang, length, width, thick, cz, rx, rz, ry) in enumerate(covert_tier):
            rot_y = -ang if side > 0 else (180.0 + ang)
            curve_z = cz if side > 0 else -cz
            parts.append(P.make_sculpted_feather(
                f"{prefix}_FeatherCovert_{s_tag}_{idx}",
                length=length, width=width, thick=thick, curve_z=curve_z,
                mat=m_gold, loc=(side * rx, ry, rz), rot_deg=(0.0, rot_y, 0.0),
            ))
            # Tiny bronze quill collar capping each covert root into the shoulder hinge
            parts.append(P.make_uv_sphere(
                f"{prefix}_FeatherRootBead_{s_tag}_{idx}",
                radius=0.012, segs=8, rings=6, mat=m_bronze,
                loc=(side * (rx - 0.004), ry - 0.006, rz), scale=(1.0, 0.85, 1.0),
            ))

    return parts


def build_astrolabe_orrery(prefix: str, m_gold, m_bronze, m_obsidian, m_cyan, m_star, tilt_offset=(0.0, 0.0, 0.0)):
    """
    3 interlocking tilted gold & bronze astrolabe/orrery gimbal rings orbiting the codex
    (mathematically verified so both front AND back views keep the central holographic portal
    completely unobstructed!) + graduation tick studs + 4 mounted clockwork gears + cyan/gold star beads!
    """
    parts = []
    ox, oy, oz = tilt_offset

    rings = [
        # (tag, major_r, minor_r, rot_deg, loc, mat, accent_mat, tick_step_deg)
        ("OuterGold", 0.550, 0.0175, (-54.0 + ox, 20.0 + oy, -10.0 + oz), (0.0, 0.0, -0.025), m_gold, m_bronze, 30.0),
        ("HighBronze", 0.510, 0.0155, (-35.0 - ox * 0.6, -21.0 + oy, 15.0 + oz), (0.0, 0.025, 0.030), m_bronze, m_gold, 36.0),
        ("HaloGold", 0.590, 0.0130, (-56.0 + ox * 0.5, -16.0 - oy * 0.5, 12.0 - oz), (0.0, -0.008, -0.010), m_gold, m_bronze, 45.0),
    ]

    ring_map = {}
    for tag, maj_r, min_r, rot_d, loc, rmat, amat, tick_step in rings:
        ring_map[tag] = (maj_r, min_r, rot_d, loc)
        parts.append(P.make_torus_ring(
            f"{prefix}_Orrery_{tag}",
            major_r=maj_r, minor_r=min_r, major_seg=64, minor_seg=14,
            mat=rmat, rot_deg=rot_d, loc=loc,
        ))
        # Graduation astrolabe band ticks / rivets spaced neatly along the ring
        n_ticks = int(round(360.0 / tick_step))
        for k in range(n_ticks):
            ang = k * tick_step
            pt, tang, norm = _ring_point_and_tangent(maj_r, ang, rot_d, loc)
            t_rot = _rot_deg_from_basis(norm, tang)
            parts.append(P.make_beveled_box(
                f"{prefix}_OrreryTick_{tag}_{k}",
                size=(min_r * 2.5, min_r * 2.4, min_r * 0.85), bevel=0.0018, segs=1,
                mat=amat, loc=tuple(pt), rot_deg=t_rot,
            ))

    # 4 tiny mounted celestial clockwork gears anchored directly on the astrolabe rings!
    gear_mounts = [
        # (name, ring_tag, angle_deg, outer_r, inner_r, teeth, tooth_depth, gear_mat, core_mat)
        ("TopRight", "HighBronze", 34.0, 0.052, 0.022, 12, 0.011, m_gold, m_star),
        ("BotRight", "OuterGold", -24.0, 0.046, 0.019, 10, 0.010, m_bronze, m_cyan),
        ("TopLeft", "HighBronze", 108.0, 0.042, 0.018, 10, 0.009, m_gold, m_cyan),
        ("BotLeft", "HaloGold", -148.0, 0.045, 0.019, 10, 0.010, m_gold, m_star),
    ]
    for gname, rtag, ang, o_r, i_r, teeth, t_dep, gmat, cmat in gear_mounts:
        maj_r, min_r, rot_d, loc = ring_map[rtag]
        pt, tang, norm = _ring_point_and_tangent(maj_r, ang, rot_d, loc)
        # Keep gear visually crisp toward the front-camera plane while seated on ring
        g_rot = _rot_deg_from_basis(Vector((norm.x * 0.35, -0.88 if pt.y <= 0.08 else 0.88, norm.z * 0.35)))
        parts.append(P.make_gear_ring(
            f"{prefix}_Gear_{gname}",
            outer_r=o_r, inner_r=i_r, teeth=teeth, thickness=0.024, tooth_depth=t_dep,
            mat=gmat, loc=tuple(pt), rot_deg=g_rot,
        ))
        parts.append(P.make_torus_ring(
            f"{prefix}_GearHub_{gname}",
            major_r=i_r * 1.15, minor_r=0.007, major_seg=20, minor_seg=8,
            mat=m_obsidian, loc=tuple(pt), rot_deg=g_rot,
        ))
        parts.append(P.make_uv_sphere(
            f"{prefix}_GearJewel_{gname}",
            radius=i_r * 0.78, segs=14, rings=10, mat=cmat, loc=tuple(pt),
        ))

    # Glowing cyan-gold bezel clasps & radiant star beads mounted directly along all 3 rings
    beads = [
        ("OuterGold", -118.0, 0.028, m_cyan, True),
        ("OuterGold", -72.0, 0.024, m_star, False),
        ("OuterGold", 28.0, 0.026, m_star, False),
        ("OuterGold", 156.0, 0.025, m_cyan, True),
        ("HighBronze", 18.0, 0.025, m_cyan, True),
        ("HighBronze", 88.0, 0.026, m_star, False),
        ("HighBronze", -86.0, 0.024, m_cyan, True),
        ("HaloGold", -48.0, 0.024, m_star, False),
        ("HaloGold", -102.0, 0.026, m_star, False),
        ("HaloGold", 112.0, 0.022, m_cyan, True),
    ]
    for idx, (rtag, ang, rad, bmat, is_bezel_orb) in enumerate(beads):
        maj_r, min_r, rot_d, loc = ring_map[rtag]
        pt, tang, norm = _ring_point_and_tangent(maj_r, ang, rot_d, loc)
        if is_bezel_orb:
            n_rot = _rot_deg_from_basis(norm, tang)
            parts.append(P.make_torus_ring(
                f"{prefix}_RingClasp_{idx}",
                major_r=rad * 1.05, minor_r=0.0075, major_seg=20, minor_seg=8,
                mat=m_gold, loc=tuple(pt), rot_deg=n_rot,
            ))
            parts.append(P.make_uv_sphere(
                f"{prefix}_RingOrb_{idx}",
                radius=rad * 0.80, segs=14, rings=10, mat=bmat, loc=tuple(pt),
            ))
        else:
            parts.append(make_star_octa(
                f"{prefix}_RingStar_{idx}",
                radius=rad * 1.25, mat=bmat, loc=tuple(pt), rot_deg=(12.0, ang * 0.5, 24.0),
            ))

    return parts


# =============================================================================
# FULL BLUEPRINT BUILDER
# =============================================================================

def build_one_legendary(spec: dict, trims: dict, do_qa: bool = True) -> dict:
    bp_id = spec["id"]
    target_icon = P.BLUEPRINT_TARGET_ICONS[bp_id]
    if not target_icon.exists():
        raise FileNotFoundError(f"Missing target UI icon for {bp_id}: {target_icon}")

    P.reset_scene()

    # Shared trim PBR materials (pass existing_mat_guid so shared .mat files remain untouched!)
    m_gold = P.make_mat_from_trim(trims["gold"])
    m_bronze = P.make_mat_from_trim(trims["bronze"])
    m_obsidian = P.make_mat_from_trim(trims["obsidian_steel"])

    # Per-blueprint circular holographic portal schematic textures (strict dielectric RGB=0!)
    holo_tex = P.build_blueprint_schematic_textures(
        bp_id=bp_id,
        target_icon_path=target_icon,
        primary_rgb=spec["primary_rgb"],
        accent_rgb=spec["accent_rgb"],
        bg_rgb=spec["bg_rgb"],
        circular=True,
        size=512,
    )
    holo_mat_name = f"Mat_Blueprints_{bp_id}_Holo"
    m_holo = P.make_blender_pbr_mat(
        name=holo_mat_name,
        albedo_path=holo_tex["albedo"],
        normal_path=holo_tex["normal"],
        metallic_path=holo_tex["metallic"],
        emissive_path=holo_tex["emissive"],
        emission_strength=0.82,
        metallic=0.0,
        roughness=0.08,
        alpha_from_tex=True,
        double_sided=True,
        bump_strength=0.45,
    )
    if hasattr(m_holo, "blend_method"):
        m_holo.blend_method = "BLEND"

    # Glowing dielectric crystal accent materials (solid PBR specs, no custom *_metallic.png!)
    cyan_mat_name = f"Mat_Blueprints_{bp_id}_CyanGlow"
    m_cyan = P.make_blender_pbr_mat(
        name=cyan_mat_name,
        base_color=(*spec["gem_rgb"], 1.0),
        emission_color=spec["gem_rgb"],
        emission_strength=3.4,
        metallic=0.0,
        roughness=0.10,
        coat_weight=0.65,
    )
    star_mat_name = f"Mat_Blueprints_{bp_id}_StarGlow"
    m_star = P.make_blender_pbr_mat(
        name=star_mat_name,
        base_color=(*spec["star_rgb"], 1.0),
        emission_color=spec["star_rgb"],
        emission_strength=2.8,
        metallic=0.0,
        roughness=0.08,
        coat_weight=0.55,
    )

    # Assemble all sub-structures
    parts = []
    parts.extend(build_codex_frame(bp_id, m_gold, m_bronze, m_obsidian, m_cyan, m_star))
    parts.extend(build_seraph_wings(bp_id, m_gold, m_bronze, m_obsidian, m_cyan))
    parts.extend(build_astrolabe_orrery(
        bp_id, m_gold, m_bronze, m_obsidian, m_cyan, m_star,
        tilt_offset=spec["ring_tilt_offset"],
    ))

    # Central radiant circular holographic portal disc (upright facing -Y, double-sided & transparent!)
    portal_disc = P.make_uv_disc(
        f"{bp_id}_HoloPortalDisc",
        radius=0.220, segs=64, thick=0.006, mat=m_holo, loc=(0.0, 0.0, 0.0),
    )
    parts.append(portal_disc)

    # Unity URP/Lit material specifications matching Blender material slot names exactly
    mat_specs = [
        P.register_unity_mat_spec(
            trims["gold"]["mat_name"], "Blueprints",
            existing_mat_guid=trims["gold"]["mat_guid"],
        ),
        P.register_unity_mat_spec(
            trims["bronze"]["mat_name"], "Blueprints",
            existing_mat_guid=trims["bronze"]["mat_guid"],
        ),
        P.register_unity_mat_spec(
            trims["obsidian_steel"]["mat_name"], "Blueprints",
            existing_mat_guid=trims["obsidian_steel"]["mat_guid"],
        ),
        P.register_unity_mat_spec(
            holo_mat_name, "Blueprints",
            albedo_guid=holo_tex["albedo_guid"],
            normal_guid=holo_tex["normal_guid"],
            metallic_guid=holo_tex["metallic_guid"],
            emissive_guid=holo_tex["emissive_guid"],
            base_color=(1.0, 1.0, 1.0, 1.0),
            emission_color=(0.88, 0.94, 1.0),
            metallic=0.0,
            smoothness=0.92,
            bump_scale=0.65,
            transparent=True,
            double_sided=True,
        ),
        P.register_unity_mat_spec(
            cyan_mat_name, "Blueprints",
            base_color=(*spec["gem_rgb"], 1.0),
            emission_color=spec["gem_em"],
            metallic=0.0,
            smoothness=0.94,
            clear_coat_mask=0.5,
        ),
        P.register_unity_mat_spec(
            star_mat_name, "Blueprints",
            base_color=(*spec["star_rgb"], 1.0),
            emission_color=spec["star_em"],
            metallic=0.0,
            smoothness=0.96,
            clear_coat_mask=0.4,
        ),
    ]

    qa_row_path = QA_DIR / f"row_{bp_id}.png"
    res = P.export_asset_bundle(
        asset_id=bp_id,
        kind="Blueprints",
        mesh_objs=parts,
        mat_specs=mat_specs,
        target_extent=1.0,
        ref_2d_path=target_icon,
        qa_out_row=qa_row_path,
        qa_tile=300,
        qa_samples=14,
        do_qa=do_qa,
    )
    res["qa_row"] = str(qa_row_path)
    return res


def main():
    do_qa, only_ids = parse_args()
    trims = P.ensure_shared_trim_pbr("Blueprints")

    specs = [s for s in LEGENDARY_SPECS if (not only_ids or s["id"] in only_ids)]
    if not specs:
        raise SystemExit(f"No legendary blueprints matched --only={sorted(only_ids)}")

    QA_DIR.mkdir(parents=True, exist_ok=True)
    results = []
    row_paths = []
    for spec in specs:
        res = build_one_legendary(spec, trims, do_qa=do_qa)
        results.append(res)
        if do_qa:
            row_paths.append(Path(res["qa_row"]))

    if do_qa and row_paths:
        P.compose_vertical_sheet(row_paths, QA_SHEET_PATH)
        print(f"[QA_SHEET] Wrote {QA_SHEET_PATH}")

    tot_tris = sum(r["tris"] for r in results)
    tot_bytes = sum(r["bytes"] for r in results)
    print(f"[SUMMARY] Built {len(results)} legendary blueprints | total_tris={tot_tris} | total_bytes={tot_bytes}")


if __name__ == "__main__":
    main()
