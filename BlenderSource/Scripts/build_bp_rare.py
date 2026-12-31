"""
build_bp_rare.py
Blender 4.0.2 builder for BOTH Rare Ship Forge Holo-Scroll Blueprints
matching Game/Assets/Resources/Textures/UI/ShipForge/icon_blueprint_rare.png:
  - bp_ship_wpn_heavy_torpedo  (cyan schematic of ship_wpn_heavy_torpedo.png)
  - bp_ship_arm_deflector_hull (cyan-teal schematic of ship_arm_deflector_hull.png)

Design: Steampunk-SciFi Industrial Holo-Scroll
  - Top & bottom rolled scroll cylinders (obsidian_steel fluted core, bronze ribbed
    sleeves, gold stepped endcap flanges, silver bevel accents, protruding toothed
    brass gears & pinion rings, claw-held glowing cyan crystal endcap core spheres)
  - Sculpted left & right curved side frame struts (obsidian_steel outer spine,
    bronze inner bezel rail, front/back glowing cyan conduit fibers, angled clamp
    brackets & socket gussets with front/back rivet bosses & corner clasps)
  - Slightly bowed translucent glowing holographic schematic plate framed by twin
    cyan emitter tube bars inside top/bottom scroll jaws with divider clips
  - Graceful -14 deg X backward tilt so silhouette reads heroically from all views

Usage:
  blender --background --python BlenderSource/Scripts/build_bp_rare.py
  blender --background --python BlenderSource/Scripts/build_bp_rare.py -- --only bp_ship_wpn_heavy_torpedo
  blender --background --python BlenderSource/Scripts/build_bp_rare.py -- --no-qa
"""
import math
import sys
from pathlib import Path

SCRIPT_DIR = Path(__file__).resolve().parent
if str(SCRIPT_DIR) not in sys.path:
    sys.path.insert(0, str(SCRIPT_DIR))

import bpy
from mathutils import Matrix

import aaa_gem_bp_pipeline as P


QA_DIR = Path("/tmp/pe_jb_qa")
SHEET_OUT = QA_DIR / "sheet_bp_rare.png"
REF_ICON_PATH = P.SHIPFORGE_UI_DIR / "icon_blueprint_rare.png"

BLUEPRINT_CONFIGS = [
    {
        "id": "bp_ship_wpn_heavy_torpedo",
        "primary_rgb": (45, 215, 255),
        "accent_rgb": (165, 250, 255),
        "bg_rgb": (6, 30, 54),
        "emitter_rgb": (0.18, 0.86, 1.00),
        "emitter_strength": 3.4,
        "holo_emission_strength": 0.85,
        "gear_teeth_main": 12,
        "gear_teeth_pinion": 10,
        "variant": "torpedo",
        "tilt_deg": -14.0,
    },
    {
        "id": "bp_ship_arm_deflector_hull",
        "primary_rgb": (32, 224, 216),
        "accent_rgb": (160, 255, 242),
        "bg_rgb": (6, 36, 48),
        "emitter_rgb": (0.14, 0.92, 0.86),
        "emitter_strength": 3.4,
        "holo_emission_strength": 0.85,
        "gear_teeth_main": 14,
        "gear_teeth_pinion": 10,
        "variant": "deflector",
        "tilt_deg": -14.0,
    },
]

# Shared holo-scroll proportions (pre-tilt, centered at world origin)
PLATE_W = 0.56
PLATE_H = 0.68
CURVE_Y = -0.034
ROLLER_Z = PLATE_H * 0.5 + 0.068  # 0.408


def _y_curve(z: float) -> float:
    """Gentle forward scroll bow matching make_uv_plane curve; clamped to 0 outside plate height."""
    t = max(0.0, min(1.0, (z / PLATE_H) + 0.5))
    return math.sin(t * math.pi) * CURVE_Y


def _slope_rot_x_deg(z: float) -> float:
    """Return X-axis rotation (deg) aligning a horizontal bracket perpendicular to the curved rail."""
    t = (z / PLATE_H) + 0.5
    if t <= 0.0 or t >= 1.0:
        return 0.0
    dy_dz = (math.pi / PLATE_H) * CURVE_Y * math.cos(t * math.pi)
    # Rotating +Z by +theta around +X produces y' = -sin(theta), z' = cos(theta) => dy/dz = -tan(theta)
    return math.degrees(math.atan(-dy_dz))


def _parse_cli_args():
    argv = sys.argv
    if "--" in argv:
        args = argv[argv.index("--") + 1:]
    else:
        args = argv[1:]

    do_qa = "--no-qa" not in argv and "--no-qa" not in args
    only_ids = set()
    i = 0
    while i < len(args):
        tok = args[i]
        if tok == "--only" and i + 1 < len(args):
            for part in args[i + 1].split(","):
                if part.strip():
                    only_ids.add(part.strip())
            i += 2
            continue
        if tok.startswith("--only="):
            for part in tok.split("=", 1)[1].split(","):
                if part.strip():
                    only_ids.add(part.strip())
        i += 1
    return only_ids, do_qa


def _add_rivet_dome(parts: list, name: str, loc, radius: float, mat, scale=(1.0, 1.0, 1.0)):
    parts.append(
        P.make_uv_sphere(
            name,
            radius=radius,
            segs=10,
            rings=6,
            mat=mat,
            loc=loc,
            flat_shade=False,
            scale=scale,
        )
    )


def _add_roller_assembly(parts: list, bp_id: str, zs: int, cfg: dict, mats: dict):
    """Build one complete top (zs=+1) or bottom (zs=-1) steampunk industrial scroll roller."""
    tag = "Top" if zs > 0 else "Bot"
    z_c = zs * ROLLER_Z
    is_deflector = cfg["variant"] == "deflector"

    m_steel = mats["obsidian_steel"]
    m_bronze = mats["bronze"]
    m_gold = mats["gold"]
    m_silver = mats["silver"]
    m_glow = mats["emitter"]

    # 1. Core dark obsidian steel drum (aligned along X axis via rot_y=90)
    core_r = 0.056
    parts.append(
        P.make_cylinder(
            f"{bp_id}_{tag}_CoreDrum",
            radius=core_r,
            length=0.78,
            segs=32,
            mat=m_steel,
            loc=(0.0, 0.0, z_c),
            rot_deg=(0.0, 90.0, 0.0),
            bevel=0.004,
        )
    )

    # Fluted longitudinal ribs around the outward arc (avoiding the inner jaw seam facing the plate)
    rib_angles = (15, 45, 75, 105, 135, 165, 200, 340) if zs > 0 else (-15, -45, -75, -105, -135, -165, -200, -340)
    for ri, deg in enumerate(rib_angles):
        ang = math.radians(deg)
        ry = math.cos(ang) * (core_r - 0.001)
        rz = z_c + math.sin(ang) * (core_r - 0.001)
        parts.append(
            P.make_cylinder(
                f"{bp_id}_{tag}_Rib_{ri}",
                radius=0.0068,
                length=0.69,
                segs=8,
                mat=m_steel,
                loc=(0.0, ry, rz),
                rot_deg=(0.0, 90.0, 0.0),
                bevel=0.0,
            )
        )

    # 2. Central ribbed bronze collar + gold/silver stepped rings + radial rivets
    parts.append(
        P.make_cylinder(
            f"{bp_id}_{tag}_CenterSleeve",
            radius=0.068,
            length=0.096,
            segs=32,
            mat=m_bronze,
            loc=(0.0, 0.0, z_c),
            rot_deg=(0.0, 90.0, 0.0),
            bevel=0.003,
        )
    )
    parts.append(
        P.make_cylinder(
            f"{bp_id}_{tag}_CenterGoldBand",
            radius=0.072,
            length=0.018,
            segs=32,
            mat=m_gold,
            loc=(0.0, 0.0, z_c),
            rot_deg=(0.0, 90.0, 0.0),
            bevel=0.002,
        )
    )
    for sx in (-1, 1):
        stag = "L" if sx < 0 else "R"
        parts.append(
            P.make_torus_ring(
                f"{bp_id}_{tag}_CenterRing_{stag}",
                major_r=0.068,
                minor_r=0.0085,
                major_seg=32,
                minor_seg=10,
                mat=m_gold,
                rot_deg=(0.0, 0.0, 90.0),
                loc=(sx * 0.046, 0.0, z_c),
            )
        )
        parts.append(
            P.make_torus_ring(
                f"{bp_id}_{tag}_CenterSilver_{stag}",
                major_r=0.061,
                minor_r=0.0055,
                major_seg=28,
                minor_seg=8,
                mat=m_silver,
                rot_deg=(0.0, 0.0, 90.0),
                loc=(sx * 0.056, 0.0, z_c),
            )
        )
        for ai, deg in enumerate((15, 75, 165, 200) if zs > 0 else (-15, -75, -165, -200)):
            ang = math.radians(deg)
            _add_rivet_dome(
                parts,
                f"{bp_id}_{tag}_CenterRivet_{stag}_{ai}",
                loc=(sx * 0.028, math.cos(ang) * 0.0685, z_c + math.sin(ang) * 0.0685),
                radius=0.0075,
                mat=m_gold,
            )

    # 3. Left & right outer sleeve assemblies, inlaid cyan rings, flanges, gears & glowing endcaps
    for sx in (-1, 1):
        stag = "L" if sx < 0 else "R"

        # Glowing cyan ring inlaid in recessed drum groove near x=+-0.115
        parts.append(
            P.make_torus_ring(
                f"{bp_id}_{tag}_InlayGlowIn_{stag}",
                major_r=0.0595,
                minor_r=0.0058,
                major_seg=32,
                minor_seg=8,
                mat=m_glow,
                rot_deg=(0.0, 0.0, 90.0),
                loc=(sx * 0.115, 0.0, z_c),
            )
        )
        for gx, gi in ((0.103, "A"), (0.127, "B")):
            parts.append(
                P.make_torus_ring(
                    f"{bp_id}_{tag}_InlayTrimIn_{stag}_{gi}",
                    major_r=0.0625,
                    minor_r=0.0055,
                    major_seg=28,
                    minor_seg=8,
                    mat=m_steel,
                    rot_deg=(0.0, 0.0, 90.0),
                    loc=(sx * gx, 0.0, z_c),
                )
            )

        # Mid-outer bronze ribbed sleeve collar
        parts.append(
            P.make_cylinder(
                f"{bp_id}_{tag}_Sleeve_{stag}",
                radius=0.070,
                length=0.118,
                segs=32,
                mat=m_bronze,
                loc=(sx * 0.215, 0.0, z_c),
                rot_deg=(0.0, 90.0, 0.0),
                bevel=0.0035,
            )
        )
        for rx_pos, rr, rm, rtag in (
            (0.160, 0.0715, 0.0085, "0"),
            (0.215, 0.0730, 0.0080, "1"),
            (0.270, 0.0715, 0.0085, "2"),
        ):
            parts.append(
                P.make_torus_ring(
                    f"{bp_id}_{tag}_SleeveRing_{stag}_{rtag}",
                    major_r=rr,
                    minor_r=rm,
                    major_seg=32,
                    minor_seg=10,
                    mat=m_gold,
                    rot_deg=(0.0, 0.0, 90.0),
                    loc=(sx * rx_pos, 0.0, z_c),
                )
            )
        for rxi, x_off in enumerate((0.188, 0.242)):
            for ai, deg in enumerate((18, 90, 162, 200) if zs > 0 else (-18, -90, -162, -200)):
                ang = math.radians(deg)
                _add_rivet_dome(
                    parts,
                    f"{bp_id}_{tag}_SleeveRivet_{stag}_{rxi}_{ai}",
                    loc=(sx * x_off, math.cos(ang) * 0.0705, z_c + math.sin(ang) * 0.0705),
                    radius=0.0072,
                    mat=m_gold if rxi == 0 else m_silver,
                )

        # Outer glowing cyan ring inlay between sleeve and side-strut hub
        parts.append(
            P.make_torus_ring(
                f"{bp_id}_{tag}_InlayGlowOut_{stag}",
                major_r=0.0605,
                minor_r=0.0062,
                major_seg=32,
                minor_seg=8,
                mat=m_glow,
                rot_deg=(0.0, 0.0, 90.0),
                loc=(sx * 0.289, 0.0, z_c),
            )
        )

        # Side-strut collar hub where left/right frame rails anchor cleanly
        parts.append(
            P.make_cylinder(
                f"{bp_id}_{tag}_StrutHub_{stag}",
                radius=0.074,
                length=0.036,
                segs=6 if is_deflector else 28,
                mat=m_bronze,
                loc=(sx * 0.312, 0.0, z_c),
                rot_deg=(0.0, 90.0, 0.0),
                bevel=0.003,
            )
        )

        # Stepped gold endcap flange
        parts.append(
            P.make_cylinder(
                f"{bp_id}_{tag}_FlangeGold_{stag}",
                radius=0.088,
                length=0.022,
                segs=6 if is_deflector else 32,
                mat=m_gold,
                loc=(sx * 0.339, 0.0, z_c),
                rot_deg=(0.0, 90.0, 0.0),
                bevel=0.0035,
            )
        )
        parts.append(
            P.make_torus_ring(
                f"{bp_id}_{tag}_FlangeRim_{stag}",
                major_r=0.072 if is_deflector else 0.087,
                minor_r=0.0065,
                major_seg=32,
                minor_seg=8,
                mat=m_silver,
                rot_deg=(0.0, 0.0, 90.0),
                loc=(sx * 0.349, 0.0, z_c),
            )
        )

        # Protruding toothed brass gear (align Y hole axis -> X via rot_z=90)
        parts.append(
            P.make_gear_ring(
                f"{bp_id}_{tag}_MainGear_{stag}",
                outer_r=0.086,
                inner_r=0.052,
                teeth=cfg["gear_teeth_main"],
                thickness=0.024,
                tooth_depth=0.020,
                mat=m_bronze,
                loc=(sx * 0.362, 0.0, z_c),
                rot_deg=(0.0, 0.0, 90.0),
            )
        )
        # Secondary stepped gold pinion gear rotated cleanly around hole axis (R_z(90) * R_y(18))
        parts.append(
            P.make_gear_ring(
                f"{bp_id}_{tag}_PinionGear_{stag}",
                outer_r=0.066,
                inner_r=0.036,
                teeth=cfg["gear_teeth_pinion"],
                thickness=0.016,
                tooth_depth=0.013,
                mat=m_gold,
                loc=(sx * 0.382, 0.0, z_c),
                rot_deg=(0.0, 18.0, 90.0),
            )
        )

        # Outer obsidian steel endcap housing + gold bezel + 4 retaining claws
        parts.append(
            P.make_cylinder(
                f"{bp_id}_{tag}_EndCap_{stag}",
                radius=0.058,
                length=0.024,
                segs=24,
                mat=m_steel,
                loc=(sx * 0.398, 0.0, z_c),
                rot_deg=(0.0, 90.0, 0.0),
                bevel=0.003,
            )
        )
        parts.append(
            P.make_torus_ring(
                f"{bp_id}_{tag}_EndBezel_{stag}",
                major_r=0.042,
                minor_r=0.0085,
                major_seg=24,
                minor_seg=10,
                mat=m_gold,
                rot_deg=(0.0, 0.0, 90.0),
                loc=(sx * 0.409, 0.0, z_c),
            )
        )
        for ci, deg in enumerate((45, 135, 225, 315)):
            ang = math.radians(deg)
            cy = math.cos(ang) * 0.038
            cz = z_c + math.sin(ang) * 0.038
            parts.append(
                P.make_beveled_box(
                    f"{bp_id}_{tag}_EndClaw_{stag}_{ci}",
                    size=(0.024, 0.010, 0.010),
                    bevel=0.002,
                    segs=1,
                    mat=m_gold,
                    loc=(sx * 0.415, cy, cz),
                    rot_deg=(deg, 0.0, 0.0),
                )
            )

        # Glowing cyan crystal endcap core sphere protruding slightly from bezel
        parts.append(
            P.make_uv_sphere(
                f"{bp_id}_{tag}_CoreOrb_{stag}",
                radius=0.036,
                segs=20,
                rings=12,
                mat=m_glow,
                loc=(sx * 0.408, 0.0, z_c),
                flat_shade=False,
                scale=(0.84, 1.0, 1.0),
            )
        )

    # 4. Scroll jaw housing, clamping lips, rivets, divider clips & glowing emitter tube bars
    parts.append(
        P.make_beveled_box(
            f"{bp_id}_{tag}_JawBody",
            size=(PLATE_W + 0.064, 0.072, 0.048),
            bevel=0.006,
            segs=2,
            mat=m_steel,
            loc=(0.0, 0.0, zs * 0.366),
        )
    )
    for fy in (-1, 1):
        ftag = "F" if fy < 0 else "B"
        parts.append(
            P.make_beveled_box(
                f"{bp_id}_{tag}_JawLip_{ftag}",
                size=(PLATE_W + 0.044, 0.026, 0.022),
                bevel=0.0035,
                segs=1,
                mat=m_bronze,
                loc=(0.0, fy * 0.024, zs * 0.344),
            )
        )
        # Glowing cyan emitter tube bar mounted cleanly inside the scroll jaw seam
        parts.append(
            P.make_cylinder(
                f"{bp_id}_{tag}_EmitterBar_{ftag}",
                radius=0.0095,
                length=PLATE_W + 0.006,
                segs=18,
                mat=m_glow,
                loc=(0.0, fy * 0.014, zs * 0.332),
                rot_deg=(0.0, 90.0, 0.0),
                bevel=0.0,
            )
        )
        # Central brass/gold emitter lens node seated clear of CenterGoldBand on front & back lips
        parts.append(
            P.make_beveled_box(
                f"{bp_id}_{tag}_CenterNode_{ftag}",
                size=(0.072, 0.020, 0.030),
                bevel=0.003,
                segs=1,
                mat=m_gold,
                loc=(0.0, fy * 0.036, zs * 0.340),
            )
        )
        parts.append(
            P.make_uv_sphere(
                f"{bp_id}_{tag}_CenterLens_{ftag}",
                radius=0.012,
                segs=14,
                rings=8,
                mat=m_glow,
                loc=(0.0, fy * 0.046, zs * 0.340),
                scale=(1.2, 0.6, 0.9),
            )
        )

    # Jaw rivets and thin dark divider clips gripping the glowing emitter bars
    for ci, cx in enumerate((-0.22, -0.11, 0.0, 0.11, 0.22)):
        parts.append(
            P.make_beveled_box(
                f"{bp_id}_{tag}_EmitterClip_{ci}",
                size=(0.016, 0.052, 0.026),
                bevel=0.0025,
                segs=1,
                mat=m_steel,
                loc=(cx, 0.0, zs * 0.332),
            )
        )
        for fy in (-1, 1):
            ftag = "F" if fy < 0 else "B"
            if abs(cx) > 0.01:
                _add_rivet_dome(
                    parts,
                    f"{bp_id}_{tag}_JawRivet_{ftag}_{ci}",
                    loc=(cx, fy * 0.0385, zs * 0.346),
                    radius=0.0068,
                    mat=m_gold,
                )


def _add_side_struts(parts: list, bp_id: str, cfg: dict, mats: dict):
    """Build left & right sculpted curved frame rails, cyan conduits, clamping brackets & rivets."""
    m_steel = mats["obsidian_steel"]
    m_bronze = mats["bronze"]
    m_gold = mats["gold"]
    m_silver = mats["silver"]
    m_glow = mats["emitter"]
    is_deflector = cfg["variant"] == "deflector"

    z_end = ROLLER_Z - 0.010
    n_pts = 21
    zs_samples = [-z_end + (2.0 * z_end) * (i / (n_pts - 1)) for i in range(n_pts)]

    for sx in (-1, 1):
        stag = "L" if sx < 0 else "R"

        # Outer obsidian_steel curved structural spine anchored directly in roller strut hubs
        spine_pts = [(sx * 0.314, _y_curve(z), z) for z in zs_samples]
        parts.append(
            P.make_curve_tube(
                f"{bp_id}_SideSpine_{stag}",
                spine_pts,
                radius=0.020,
                segs=12,
                mat=m_steel,
                closed=False,
            )
        )

        # Inner bronze contoured rail framing the translucent holographic schematic plate
        inner_pts = [(sx * 0.289, _y_curve(z), z) for z in zs_samples]
        parts.append(
            P.make_curve_tube(
                f"{bp_id}_SideInnerRail_{stag}",
                inner_pts,
                radius=0.014,
                segs=10,
                mat=m_bronze,
                closed=False,
            )
        )

        # Front & back glowing cyan conduit fiber lines nestled between inner rail & outer spine
        for fy in (-1, 1):
            ftag = "F" if fy < 0 else "B"
            conduit_pts = [(sx * 0.303, _y_curve(z) + fy * 0.0155, z) for z in zs_samples]
            parts.append(
                P.make_curve_tube(
                    f"{bp_id}_SideConduit_{stag}_{ftag}",
                    conduit_pts,
                    radius=0.0062,
                    segs=8,
                    mat=m_glow,
                    closed=False,
                )
            )

        # Sculpted clamping brackets along the curve
        for bi, bz in enumerate((-0.22, 0.0, 0.22)):
            by = _y_curve(bz)
            tilt_x = _slope_rot_x_deg(bz)
            parts.append(
                P.make_beveled_box(
                    f"{bp_id}_ClampBody_{stag}_{bi}",
                    size=(0.056, 0.050, 0.052),
                    bevel=0.005,
                    segs=2,
                    mat=m_steel,
                    loc=(sx * 0.303, by, bz),
                    rot_deg=(tilt_x, 0.0, 0.0),
                )
            )
            parts.append(
                P.make_beveled_box(
                    f"{bp_id}_ClampStrap_{stag}_{bi}",
                    size=(0.062, 0.056, 0.022),
                    bevel=0.0035,
                    segs=1,
                    mat=m_bronze,
                    loc=(sx * 0.303, by, bz),
                    rot_deg=(tilt_x, 0.0, 0.0),
                )
            )
            parts.append(
                P.make_beveled_box(
                    f"{bp_id}_ClampTab_{stag}_{bi}",
                    size=(0.018, 0.042, 0.036),
                    bevel=0.003,
                    segs=1,
                    mat=m_gold,
                    loc=(sx * 0.336, by, bz),
                    rot_deg=(tilt_x, 0.0, 0.0),
                )
            )
            if is_deflector and bi == 1:
                # Hexagonal deflector boss echo on center side clamps
                parts.append(
                    P.make_cylinder(
                        f"{bp_id}_HexBoss_{stag}",
                        radius=0.024,
                        length=0.018,
                        segs=6,
                        mat=m_gold,
                        loc=(sx * 0.344, by, bz),
                        rot_deg=(0.0, 90.0, 0.0),
                        bevel=0.0025,
                    )
                )
                parts.append(
                    P.make_uv_sphere(
                        f"{bp_id}_HexBossOrb_{stag}",
                        radius=0.010,
                        segs=12,
                        rings=8,
                        mat=m_glow,
                        loc=(sx * 0.354, by, bz),
                        scale=(0.6, 1.0, 1.0),
                    )
                )

            # Front & back rivet bosses on each clamp
            for fy in (-1, 1):
                ftag = "F" if fy < 0 else "B"
                for rxi, rx in enumerate((0.289, 0.318)):
                    _add_rivet_dome(
                        parts,
                        f"{bp_id}_ClampRivet_{stag}_{bi}_{ftag}_{rxi}",
                        loc=(sx * rx, by + fy * 0.0285, bz),
                        radius=0.0065,
                        mat=m_gold if rxi == 0 else m_silver,
                    )

        # Heavy upper & lower socket gusset brackets bridging rails into roller collar hubs
        for sz in (-1, 1):
            ztag = "Top" if sz > 0 else "Bot"
            parts.append(
                P.make_beveled_box(
                    f"{bp_id}_SocketGusset_{stag}_{ztag}",
                    size=(0.064, 0.072, 0.072),
                    bevel=0.006,
                    segs=2,
                    mat=m_steel,
                    loc=(sx * 0.312, 0.0, sz * 0.344),
                )
            )
            parts.append(
                P.make_beveled_box(
                    f"{bp_id}_SocketCollar_{stag}_{ztag}",
                    size=(0.072, 0.078, 0.020),
                    bevel=0.0035,
                    segs=1,
                    mat=m_gold,
                    loc=(sx * 0.312, 0.0, sz * 0.326),
                )
            )
            parts.append(
                P.make_cylinder(
                    f"{bp_id}_SocketPin_{stag}_{ztag}",
                    radius=0.013,
                    length=0.020,
                    segs=12,
                    mat=m_silver,
                    loc=(sx * 0.347, 0.0, sz * 0.348),
                    rot_deg=(0.0, 90.0, 0.0),
                    bevel=0.002,
                )
            )
            for fy in (-1, 1):
                ftag = "F" if fy < 0 else "B"
                _add_rivet_dome(
                    parts,
                    f"{bp_id}_SocketRivet_{stag}_{ztag}_{ftag}",
                    loc=(sx * 0.312, fy * 0.039, sz * 0.352),
                    radius=0.0080,
                    mat=m_gold,
                )

            # Small corner retention clasps framing the holo plate corners
            parts.append(
                P.make_beveled_box(
                    f"{bp_id}_CornerClasp_{stag}_{ztag}",
                    size=(0.040, 0.024, 0.018),
                    bevel=0.003,
                    segs=1,
                    mat=m_gold,
                    loc=(sx * 0.258, _y_curve(sz * 0.320), sz * 0.320),
                )
            )


def _apply_presentation_tilt(objs: list, tilt_deg: float):
    """Tilt the entire holo-scroll backward around X so front/3-4/back/top silhouettes shine."""
    if abs(tilt_deg) < 1e-4:
        return
    tilt_mat = Matrix.Rotation(math.radians(tilt_deg), 4, "X")
    bpy.context.view_layer.update()
    for o in objs:
        o.matrix_world = tilt_mat @ o.matrix_world
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)


def build_one_blueprint(cfg: dict, trims: dict, do_qa: bool = True) -> dict:
    bp_id = cfg["id"]
    target_icon = P.BLUEPRINT_TARGET_ICONS[bp_id]
    if not target_icon.exists():
        raise FileNotFoundError(f"Missing target icon for {bp_id}: {target_icon}")

    P.reset_scene()

    # Generate custom holographic schematic PBR textures from the real ship module icon
    holo_tex = P.build_blueprint_schematic_textures(
        bp_id,
        target_icon,
        primary_rgb=cfg["primary_rgb"],
        accent_rgb=cfg["accent_rgb"],
        bg_rgb=cfg["bg_rgb"],
        circular=False,
        size=512,
    )

    # Shared trim Blender materials + Unity specs
    mats = {}
    mat_specs = []
    for key in ("obsidian_steel", "bronze", "gold", "silver"):
        mats[key] = P.make_mat_from_trim(trims[key])
        mat_specs.append(
            P.register_unity_mat_spec(
                trims[key]["mat_name"],
                "Blueprints",
                existing_mat_guid=trims[key]["mat_guid"],
            )
        )

    # Translucent double-sided holographic schematic plate material
    holo_mat_name = f"Mat_{bp_id}_HoloPlate"
    mats["holo"] = P.make_blender_pbr_mat(
        name=holo_mat_name,
        albedo_path=holo_tex["albedo"],
        normal_path=holo_tex["normal"],
        metallic_path=holo_tex["metallic"],
        emissive_path=holo_tex["emissive"],
        base_color=(1.0, 1.0, 1.0, 0.92),
        emission_strength=cfg["holo_emission_strength"],
        metallic=0.0,
        roughness=0.10,
        ior=1.45,
        coat_weight=0.45,
        alpha_from_tex=True,
        double_sided=True,
        bump_strength=0.45,
    )
    mat_specs.append(
        P.register_unity_mat_spec(
            holo_mat_name,
            "Blueprints",
            albedo_guid=holo_tex["albedo_guid"],
            normal_guid=holo_tex["normal_guid"],
            metallic_guid=holo_tex["metallic_guid"],
            emissive_guid=holo_tex["emissive_guid"],
            base_color=(1.0, 1.0, 1.0, 0.92),
            emission_color=(1.25, 1.25, 1.25),
            metallic=0.0,
            smoothness=0.92,
            bump_scale=0.60,
            clear_coat_mask=0.35,
            transparent=True,
            double_sided=True,
        )
    )

    # Emissive cyan / cyan-teal hardware emitter bars, conduit fibers & core orbs
    er, eg, eb = cfg["emitter_rgb"]
    emit_mat_name = f"Mat_{bp_id}_Emitter"
    mats["emitter"] = P.make_blender_pbr_mat(
        name=emit_mat_name,
        base_color=(er, eg, eb, 1.0),
        emission_color=(er, eg, eb),
        emission_strength=cfg["emitter_strength"],
        metallic=0.0,
        roughness=0.08,
        ior=1.55,
        coat_weight=0.80,
    )
    mat_specs.append(
        P.register_unity_mat_spec(
            emit_mat_name,
            "Blueprints",
            base_color=(er, eg, eb, 1.0),
            emission_color=(er * 2.6, eg * 2.6, eb * 2.6),
            metallic=0.0,
            smoothness=0.95,
            clear_coat_mask=0.70,
        )
    )

    parts = []

    # Central slightly-curved glowing holographic schematic plate
    parts.append(
        P.make_uv_plane(
            f"{bp_id}_HoloPlate",
            width=PLATE_W,
            height=PLATE_H,
            segs_x=16,
            segs_z=20,
            curve_y=CURVE_Y,
            double_sided_solid=0.006,
            mat=mats["holo"],
            loc=(0.0, 0.0, 0.0),
        )
    )

    # Top & bottom industrial holo-scroll roller assemblies
    _add_roller_assembly(parts, bp_id, zs=+1, cfg=cfg, mats=mats)
    _add_roller_assembly(parts, bp_id, zs=-1, cfg=cfg, mats=mats)

    # Left & right curved side frame struts, conduits, clamps & rivets
    _add_side_struts(parts, bp_id, cfg=cfg, mats=mats)

    # Graceful backward tilt so front, 3/4, back & top views all read heroically
    _apply_presentation_tilt(parts, cfg["tilt_deg"])

    qa_row_path = QA_DIR / f"row_{bp_id}.png"
    res = P.export_asset_bundle(
        bp_id,
        kind="Blueprints",
        mesh_objs=parts,
        mat_specs=mat_specs,
        target_extent=1.0,
        ref_2d_path=REF_ICON_PATH,
        qa_out_row=qa_row_path,
        qa_tile=280,
        qa_samples=12,
        do_qa=do_qa,
    )
    res["qa_row"] = str(qa_row_path)
    return res


def main():
    only_ids, do_qa = _parse_cli_args()
    trims = P.ensure_shared_trim_pbr("Blueprints")

    selected = [c for c in BLUEPRINT_CONFIGS if not only_ids or c["id"] in only_ids]
    if not selected:
        raise ValueError(f"No rare blueprint matched --only={sorted(only_ids)}")

    for cfg in selected:
        build_one_blueprint(cfg, trims=trims, do_qa=do_qa)

    if do_qa:
        all_rows = [QA_DIR / f"row_{c['id']}.png" for c in BLUEPRINT_CONFIGS]
        P.compose_vertical_sheet(all_rows, SHEET_OUT)
        print(f"[AAA_QA] Composed sheet: {SHEET_OUT}")


if __name__ == "__main__":
    main()
