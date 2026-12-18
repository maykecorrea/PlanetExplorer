"""
M2-c Part 2 — Author 48 AAA Casting Time Channel-Loop & Apex Release Clips (Blender 4.0.2).

Produces 48 Mixamo 65-bone Humanoid FBX clips + Unity .fbx.meta bound to Mixamo_TPose_Avatar:
  12 ArcanaSpellSchools x {Channel (60f, loopTime=1), Release (36f, loopTime=0)} x {M, F}:
    1. AlchemyThrow        5. PsionicDominion     9. VanguardSeismic
    2. SolarSanctuary      6. CosmicSummon       10. OrbitalDive
    3. PlasmaNova          7. NeonPhantomDance   11. CyberMonkChi
    4. ChronoAstrolabe     8. BladeIaidoSlash    12. PhotonPrecision

Also renders 2 Cycles CPU (use_denoising=False) 4x3 QA contact sheets for visual inspection.

Usage:
  blender -b -t 2 -P BlenderSource/Scripts/author_cast_animations_m2.py -- --all
  blender -b -t 2 -P BlenderSource/Scripts/author_cast_animations_m2.py -- --build
  blender -b -t 2 -P BlenderSource/Scripts/author_cast_animations_m2.py -- --render-qa
"""

import math
import os
import sys
import bpy

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
if SCRIPT_DIR not in sys.path:
    sys.path.insert(0, SCRIPT_DIR)

import fix_avatar_neck_and_class_anims_aaa as F

REPO = os.path.abspath(os.path.join(SCRIPT_DIR, "..", ".."))
ANIM_DIR = os.path.join(REPO, "Game/Assets/Resources/Animations/Hero")
AVATAR_DIR = os.path.join(REPO, "Game/Assets/Resources/Models/Characters/Avatars")
QA_DIR = (
    "/home/antigravity/.gemini/jetski/brain/v1/default/jetski_remote_agents_3p_devbox/"
    "983b108c-e908-451b-a069-fa2ba65ec636/scratch/qa_renders/m2_cast_anims"
)


def smoothstep(e0, e1, x):
    t = max(0.0, min(1.0, (x - e0) / max(1e-9, float(e1 - e0))))
    return t * t * (3.0 - 2.0 * t)


def smootherstep(e0, e1, x):
    t = max(0.0, min(1.0, (x - e0) / max(1e-9, float(e1 - e0))))
    return t * t * t * (t * (t * 6.0 - 15.0) + 10.0)


def lerp(a, b, t):
    return a + (b - a) * t


def vlerp(a, b, t):
    return (
        a[0] + (b[0] - a[0]) * t,
        a[1] + (b[1] - a[1]) * t,
        a[2] + (b[2] - a[2]) * t,
    )


def rot_z(vec3, deg):
    rad = math.radians(deg)
    c, s = math.cos(rad), math.sin(rad)
    return (vec3[0] * c - vec3[1] * s, vec3[0] * s + vec3[1] * c, vec3[2])


def pulse3(t, t0=0.0, t_ant=0.28, t_peak=0.52, t_rec=0.76):
    """Returns (anticipation_01, apex_01) smooth envelopes for 3-phase release choreography."""
    if t < t_ant:
        ant = smootherstep(t0, t_ant, t)
        apex = 0.0
    elif t < t_peak:
        u = smootherstep(t_ant, t_peak, t)
        ant = 1.0 - u
        apex = u
    elif t < t_rec:
        ant = 0.0
        apex = 1.0 - 0.12 * smootherstep(t_peak, t_rec, t)
    else:
        ant = 0.0
        apex = 0.88 * (1.0 - smootherstep(t_rec, 1.0, t))
    return ant, apex


def _blend_pose_dicts(p_a, p_b, t):
    out = {}
    for k, va in p_a.items():
        vb = p_b[k]
        if isinstance(va, tuple):
            out[k] = vlerp(va, vb, t)
        elif isinstance(va, (int, float)):
            out[k] = lerp(va, vb, t)
        else:
            out[k] = vb if t >= 0.5 else va
    return out


def _base_stance(is_female, wide=1.0):
    w = (0.80 if is_female else 1.0) * wide
    return dict(
        hips_drop=0.085 if is_female else 0.115,
        hips_shift_x=-0.015 if is_female else 0.0,
        hips_shift_y=0.0,
        hips_yaw=10.0 if is_female else 12.0,
        hips_pitch=0.0,
        hips_roll=-3.2 if is_female else 0.0,
        spine_pitch=4.0 if is_female else 6.0,
        spine_yaw=-8.0 if is_female else -10.0,
        spine_roll=2.5 if is_female else 0.0,
        head_yaw=0.0,
        head_pitch=-2.0,
        head_roll=-2.0 if is_female else 0.0,
        l_leg_dir=(0.16 * w, -0.34 * w, -0.92),
        l_shin_dir=(0.06 * w, 0.16 * w, -0.98),
        l_foot_dir=(0.08, -0.95, -0.22),
        r_leg_dir=(-0.18 * w, 0.28 * w, -0.94),
        r_shin_dir=(-0.07 * w, 0.34 * w, -0.93),
        r_foot_dir=(-0.14, -0.93, -0.22),
        l_arm_dir=(0.30, -0.45, -0.84),
        l_fore_dir=(0.10, -0.86, 0.30),
        l_hand_dir=(0.08, -0.90, 0.28),
        l_roll=-12.0,
        r_arm_dir=(-0.32, -0.42, -0.85),
        r_fore_dir=(-0.12, -0.86, 0.28),
        r_hand_dir=(-0.08, -0.90, 0.26),
        r_roll=12.0,
        l_fingers="open_arcane",
        r_fingers="open_arcane",
        target_foot_z=0.0,
    )


def _apply_dict(arm, d):
    F.apply_fullbody_pose(arm, **d)


# ======================================================================================
# 12 ARCANA SPELL SCHOOLS — CHANNEL (60f LOOP) & RELEASE (36f ONE-SHOT) x (M, F)
# ======================================================================================

def make_alchemy_throw(release, is_female):
    f = is_female
    if not release:
        def fn(arm, frame, t):
            s = math.sin(t * 2.0 * math.pi)
            c = math.cos(t * 2.0 * math.pi)
            d = _base_stance(f, wide=0.95)
            d.update(
                hips_drop=(0.10 if f else 0.13) + 0.010 * s,
                hips_yaw=(-14.0 if f else -18.0) + 3.0 * s,
                hips_roll=(3.8 if f else 1.2) + 1.0 * c,
                spine_pitch=(7.0 if f else 9.5) + 1.5 * s,
                spine_yaw=(12.0 if f else 15.0) - 2.5 * s,
                head_yaw=-3.0 + 1.5 * s,
                head_pitch=-4.0 - 1.0 * s,
                # Left hand swirls volatile flask forward-left; right hand steadies catalyst out-right
                l_arm_dir=(0.44 + 0.08 * c, -0.58 + 0.06 * s, -0.56 + 0.06 * s),
                l_fore_dir=(0.18 + 0.12 * s, -0.82, 0.48 + 0.10 * c),
                l_hand_dir=(0.14 + 0.10 * s, -0.84, 0.50 + 0.12 * c),
                r_arm_dir=(-0.64, -0.20, -0.72 + 0.05 * s),
                r_fore_dir=(-0.44, -0.74, 0.48 + 0.06 * s),
                r_hand_dir=(-0.30, -0.88, 0.36),
                l_fingers="open_arcane",
                r_fingers="weapon_grip",
            )
            _apply_dict(arm, d)
        return fn
    else:
        def fn(arm, frame, t):
            ant, apex = pulse3(t, 0.0, 0.28, 0.52, 0.78)
            base = _base_stance(f, wide=1.0)
            wind = dict(base)
            wind.update(
                hips_drop=0.14 if f else 0.18,
                hips_yaw=34.0 if f else 38.0,
                spine_pitch=-4.0,
                spine_yaw=22.0 if f else 26.0,
                head_yaw=-20.0,
                l_arm_dir=(0.76, 0.32, 0.42),
                l_fore_dir=(0.60, 0.28, 0.75),
                l_hand_dir=(0.48, 0.18, 0.85),
                r_arm_dir=(-0.38, -0.78, -0.30),
                r_fore_dir=(-0.18, -0.94, 0.24),
                r_hand_dir=(-0.12, -0.96, 0.20),
            )
            throw = dict(base)
            throw.update(
                hips_drop=0.15 if f else 0.19,
                hips_shift_y=-0.08,
                hips_yaw=-30.0 if f else -34.0,
                hips_roll=(4.2 if f else 1.5),
                spine_pitch=16.0 if f else 19.0,
                spine_yaw=-24.0 if f else -28.0,
                head_yaw=16.0,
                head_pitch=-8.0,
                l_leg_dir=(0.14, -0.52, -0.84),
                l_shin_dir=(0.06, 0.22, -0.97),
                r_leg_dir=(-0.22, 0.46, -0.86),
                r_shin_dir=(-0.08, 0.52, -0.85),
                l_arm_dir=(-0.10, -0.96, 0.18 if f else 0.08),
                l_fore_dir=(-0.16, -0.97, -0.14),
                l_hand_dir=(-0.14, -0.98, -0.10),
                r_arm_dir=(-0.74, 0.34, -0.56),
                r_fore_dir=(-0.76, 0.48, -0.34),
                r_hand_dir=(-0.74, 0.52, -0.28),
            )
            p = _blend_pose_dicts(base, wind, ant) if ant > 0.0 else _blend_pose_dicts(base, throw, apex)
            if ant > 0.0 and apex > 0.0:
                p = _blend_pose_dicts(wind, throw, apex)
            _apply_dict(arm, p)
        return fn


def make_solar_sanctuary(release, is_female):
    f = is_female
    if not release:
        def fn(arm, frame, t):
            s = math.sin(t * 2.0 * math.pi)
            c = math.cos(t * 2.0 * math.pi)
            d = _base_stance(f, wide=0.90)
            d.update(
                hips_drop=(0.055 if f else 0.075) + 0.008 * s,
                hips_yaw=(6.0 if f else 0.0) + 2.0 * c,
                hips_roll=(-3.5 if f else 0.0) + 1.0 * s,
                spine_pitch=(-6.0 if f else -4.0) - 2.0 * s,
                spine_yaw=(-4.0 if f else 0.0) - 1.5 * c,
                head_pitch=(-10.0 if f else -8.0) - 2.0 * s,
                head_roll=(-3.5 if f else 0.0),
                # Radiant upright cathedral palms open skyward (ZERO kneeling!)
                l_arm_dir=(0.64, -0.26, 0.52 + 0.08 * s),
                l_fore_dir=(0.50, -0.34, 0.78 + 0.06 * c),
                l_hand_dir=(0.42, -0.30, 0.85),
                r_arm_dir=(-0.64, -0.26, 0.52 + 0.08 * s),
                r_fore_dir=(-0.50, -0.34, 0.78 + 0.06 * c),
                r_hand_dir=(-0.42, -0.30, 0.85),
                l_fingers="open_arcane",
                r_fingers="open_arcane",
            )
            _apply_dict(arm, d)
        return fn
    else:
        def fn(arm, frame, t):
            ant, apex = pulse3(t, 0.0, 0.30, 0.56, 0.80)
            base = _base_stance(f, wide=0.92)
            gather = dict(base)
            gather.update(
                hips_drop=0.10 if f else 0.12,
                spine_pitch=8.0,
                head_pitch=6.0,
                l_arm_dir=(0.24, -0.78, -0.44),
                l_fore_dir=(-0.22, -0.82, 0.50),
                l_hand_dir=(-0.18, -0.74, 0.64),
                r_arm_dir=(-0.24, -0.78, -0.44),
                r_fore_dir=(0.22, -0.82, 0.50),
                r_hand_dir=(0.18, -0.74, 0.64),
            )
            bloom = dict(base)
            bloom.update(
                hips_drop=0.04 if f else 0.06,
                spine_pitch=-11.0 if f else -9.0,
                head_pitch=-14.0,
                hips_roll=(-4.5 if f else 0.0),
                l_arm_dir=(0.90, -0.18, 0.36 if f else 0.24),
                l_fore_dir=(0.92, -0.16, 0.36),
                l_hand_dir=(0.88, -0.14, 0.44),
                r_arm_dir=(-0.90, -0.18, 0.36 if f else 0.24),
                r_fore_dir=(-0.92, -0.16, 0.36),
                r_hand_dir=(-0.88, -0.14, 0.44),
                target_foot_z=0.10 if f else 0.05,
            )
            p = _blend_pose_dicts(wind_or_base := base, gather, ant) if ant > 0.0 and apex == 0.0 else (
                _blend_pose_dicts(gather, bloom, apex) if ant > 0.0 else _blend_pose_dicts(base, bloom, apex)
            )
            _apply_dict(arm, p)
        return fn


def make_plasma_nova(release, is_female):
    f = is_female
    if not release:
        def fn(arm, frame, t):
            s = math.sin(t * 2.0 * math.pi)
            v = math.sin(t * 6.0 * math.pi)  # 3x harmonic energy tremor (still exact 0 at t=0 and t=1!)
            d = _base_stance(f, wide=1.12)
            d.update(
                hips_drop=(0.13 if f else 0.17) + 0.012 * s,
                hips_yaw=8.0 if f else 4.0,
                hips_roll=(-3.6 if f else 0.0),
                spine_pitch=(11.0 if f else 14.0) + 1.8 * s,
                spine_yaw=-6.0 if f else -3.0,
                head_pitch=-6.0,
                # Compressing volatile plasma sphere between flared elbows at solar plexus
                l_arm_dir=(0.56, -0.62, -0.48 + 0.03 * v),
                l_fore_dir=(-0.34, -0.84, 0.28 + 0.04 * s),
                l_hand_dir=(-0.44, -0.82, 0.24),
                r_arm_dir=(-0.56, -0.62, -0.48 - 0.03 * v),
                r_fore_dir=(0.34, -0.84, 0.28 + 0.04 * s),
                r_hand_dir=(0.44, -0.82, 0.24),
                l_fingers="open_arcane",
                r_fingers="open_arcane",
            )
            _apply_dict(arm, d)
        return fn
    else:
        def fn(arm, frame, t):
            ant, apex = pulse3(t, 0.0, 0.28, 0.50, 0.76)
            base = _base_stance(f, wide=1.10)
            compress = dict(base)
            compress.update(
                hips_drop=0.17 if f else 0.22,
                spine_pitch=16.0,
                l_arm_dir=(0.52, -0.58, -0.56),
                l_fore_dir=(-0.42, -0.78, 0.28),
                l_hand_dir=(-0.52, -0.74, 0.26),
                r_arm_dir=(-0.52, -0.58, -0.56),
                r_fore_dir=(0.42, -0.78, 0.28),
                r_hand_dir=(0.52, -0.74, 0.26),
            )
            blast = dict(base)
            blast.update(
                hips_drop=0.11 if f else 0.14,
                hips_shift_y=0.05,
                spine_pitch=-7.0 if f else -5.0,
                head_pitch=-4.0,
                l_arm_dir=(0.24 if f else 0.16, -0.96, 0.16),
                l_fore_dir=(0.14, -0.98, 0.12),
                l_hand_dir=(0.06, -0.92, 0.38),
                r_arm_dir=(-0.24 if f else -0.16, -0.96, 0.16),
                r_fore_dir=(-0.14, -0.98, 0.12),
                r_hand_dir=(-0.06, -0.92, 0.38),
                l_fingers="martial_palm",
                r_fingers="martial_palm",
            )
            p = _blend_pose_dicts(base, compress, ant) if ant > 0.0 and apex == 0.0 else (
                _blend_pose_dicts(compress, blast, apex) if ant > 0.0 else _blend_pose_dicts(base, blast, apex)
            )
            _apply_dict(arm, p)
        return fn


def make_chrono_astrolabe(release, is_female):
    f = is_female
    if not release:
        def fn(arm, frame, t):
            a = t * 2.0 * math.pi
            s, c = math.sin(a), math.cos(a)
            d = _base_stance(f, wide=0.88)
            d.update(
                hips_drop=(0.05 if f else 0.07) + 0.008 * s,
                hips_yaw=(-10.0 if f else -8.0) + 4.0 * s,
                hips_roll=(3.6 if f else 1.2) * c,
                spine_pitch=-3.0 + 1.5 * s,
                spine_yaw=(8.0 if f else 6.0) - 3.0 * s,
                head_pitch=-4.0 + 1.5 * c,
                head_roll=(4.5 if f else 2.0) * s,
                # Right arm elevated like clock-hand 12-o'clock tracing orbital circle; left tracing equatorial plane!
                r_arm_dir=(-0.38 + 0.14 * c, -0.44 + 0.10 * s, 0.78),
                r_fore_dir=(-0.24 + 0.16 * c, -0.34 + 0.14 * s, 0.90),
                r_hand_dir=(-0.14 + 0.14 * c, -0.32, 0.92),
                l_arm_dir=(0.48 + 0.12 * s, -0.70, -0.32 + 0.08 * c),
                l_fore_dir=(0.14 + 0.22 * c, -0.92, 0.14 + 0.10 * s),
                l_hand_dir=(0.10 + 0.20 * c, -0.94, 0.12),
                target_foot_z=0.06 if f else 0.0,
            )
            _apply_dict(arm, d)
        return fn
    else:
        def fn(arm, frame, t):
            ant, apex = pulse3(t, 0.0, 0.30, 0.54, 0.78)
            base = _base_stance(f, wide=0.90)
            zenith = dict(base)
            zenith.update(
                hips_drop=0.04,
                spine_pitch=-8.0,
                hips_yaw=16.0 if f else 12.0,
                r_arm_dir=(-0.24, -0.34, 0.90),
                r_fore_dir=(-0.12, -0.22, 0.96),
                r_hand_dir=(-0.08, -0.20, 0.97),
                l_arm_dir=(0.68, -0.42, 0.56),
                l_fore_dir=(0.56, -0.48, 0.68),
                l_hand_dir=(0.48, -0.44, 0.76),
                target_foot_z=0.14 if f else 0.08,
            )
            snap = dict(base)
            snap.update(
                hips_drop=0.13 if f else 0.16,
                hips_yaw=-24.0 if f else -20.0,
                spine_pitch=12.0,
                spine_yaw=-18.0,
                head_yaw=14.0,
                r_arm_dir=(0.30, -0.82, -0.46),
                r_fore_dir=(0.38, -0.86, -0.34),
                r_hand_dir=(0.36, -0.88, -0.28),
                l_arm_dir=(0.86, -0.24, 0.38 if f else 0.26),
                l_fore_dir=(0.90, -0.20, 0.32),
                l_hand_dir=(0.88, -0.18, 0.38),
                target_foot_z=0.0,
            )
            p = _blend_pose_dicts(base, zenith, ant) if ant > 0.0 and apex == 0.0 else (
                _blend_pose_dicts(zenith, snap, apex) if ant > 0.0 else _blend_pose_dicts(base, snap, apex)
            )
            _apply_dict(arm, p)
        return fn


def make_psionic_dominion(release, is_female):
    f = is_female
    if not release:
        def fn(arm, frame, t):
            a = t * 2.0 * math.pi
            s, c = math.sin(a), math.cos(a)
            d = _base_stance(f, wide=0.72)
            d.update(
                hips_drop=0.04 + 0.015 * s,
                hips_yaw=(8.0 if f else -4.0) + 4.0 * c,
                hips_roll=(-4.5 if f else 1.5) * s,
                spine_pitch=-7.0 + 2.0 * s,
                spine_yaw=(-6.0 if f else 4.0) - 3.0 * c,
                head_pitch=-5.0 - 2.0 * s,
                # Floating telekinetic legs tucked gracefully in zero-G hover!
                l_leg_dir=(0.14 if f else 0.18, -0.42, -0.89),
                l_shin_dir=(0.06, 0.36, -0.93),
                l_foot_dir=(0.06, -0.60, -0.80),
                r_leg_dir=(-0.12 if f else -0.18, -0.14, -0.98),
                r_shin_dir=(-0.06, 0.44, -0.89),
                r_foot_dir=(-0.08, -0.58, -0.81),
                # Telekinetic palms hovering outward-forward pulsing symmetrically
                l_arm_dir=(0.68, -0.52, 0.16 + 0.08 * s),
                l_fore_dir=(0.36, -0.84, 0.40 + 0.08 * c),
                l_hand_dir=(0.24, -0.86, 0.44),
                r_arm_dir=(-0.68, -0.52, 0.16 - 0.08 * s),
                r_fore_dir=(-0.36, -0.84, 0.40 - 0.08 * c),
                r_hand_dir=(-0.24, -0.86, 0.44),
                target_foot_z=(0.26 if f else 0.20) + 0.04 * s,
            )
            _apply_dict(arm, d)
        return fn
    else:
        def fn(arm, frame, t):
            ant, apex = pulse3(t, 0.0, 0.28, 0.52, 0.78)
            base = _base_stance(f, wide=0.84)
            coil = dict(base)
            coil.update(
                hips_drop=0.05,
                spine_pitch=-10.0,
                l_leg_dir=(0.12, -0.44, -0.88),
                l_shin_dir=(0.06, 0.42, -0.90),
                r_leg_dir=(-0.14, -0.10, -0.98),
                r_shin_dir=(-0.06, 0.46, -0.88),
                l_arm_dir=(0.48, -0.48, 0.66),
                l_fore_dir=(-0.22, -0.66, 0.72),
                l_hand_dir=(-0.24, -0.60, 0.76),
                r_arm_dir=(-0.48, -0.48, 0.66),
                r_fore_dir=(0.22, -0.66, 0.72),
                r_hand_dir=(0.24, -0.60, 0.76),
                target_foot_z=0.30 if f else 0.24,
            )
            shock = dict(base)
            shock.update(
                hips_drop=0.09,
                spine_pitch=10.0 if f else 13.0,
                head_pitch=-8.0,
                l_arm_dir=(0.56, -0.82, 0.10),
                l_fore_dir=(0.42, -0.90, 0.14),
                l_hand_dir=(0.30, -0.84, 0.45),
                r_arm_dir=(-0.56, -0.82, 0.10),
                r_fore_dir=(-0.42, -0.90, 0.14),
                r_hand_dir=(-0.30, -0.84, 0.45),
                target_foot_z=0.08 if f else 0.04,
            )
            p = _blend_pose_dicts(base, coil, ant) if ant > 0.0 and apex == 0.0 else (
                _blend_pose_dicts(coil, shock, apex) if ant > 0.0 else _blend_pose_dicts(base, shock, apex)
            )
            _apply_dict(arm, p)
        return fn


def make_cosmic_summon(release, is_female):
    f = is_female
    if not release:
        def fn(arm, frame, t):
            a = t * 2.0 * math.pi
            s, c = math.sin(a), math.cos(a)
            d = _base_stance(f, wide=1.02)
            d.update(
                hips_drop=(0.07 if f else 0.095) + 0.010 * s,
                hips_yaw=14.0 if f else 10.0,
                hips_roll=(-3.8 if f else 0.0),
                spine_pitch=-8.0 - 2.0 * s,
                spine_yaw=-10.0 + 2.5 * c,
                head_pitch=-14.0 - 2.0 * s,
                # Right arm raised high beckoning constellations; left hand anchoring summoning ring forward-low
                r_arm_dir=(-0.34, -0.22, 0.90 + 0.04 * s),
                r_fore_dir=(-0.22 + 0.08 * c, -0.18, 0.95),
                r_hand_dir=(-0.18, -0.14, 0.97),
                l_arm_dir=(0.48, -0.72, -0.44 + 0.06 * c),
                l_fore_dir=(0.24 + 0.12 * s, -0.92, 0.14 + 0.08 * c),
                l_hand_dir=(0.20, -0.94, 0.18),
                l_fingers="open_arcane",
                r_fingers="open_arcane",
            )
            _apply_dict(arm, d)
        return fn
    else:
        def fn(arm, frame, t):
            ant, apex = pulse3(t, 0.0, 0.30, 0.56, 0.80)
            base = _base_stance(f, wide=1.04)
            sky = dict(base)
            sky.update(
                hips_drop=0.03,
                spine_pitch=-13.0,
                head_pitch=-16.0,
                l_arm_dir=(0.36, -0.22, 0.90),
                l_fore_dir=(0.22, -0.18, 0.96),
                l_hand_dir=(0.16, -0.14, 0.97),
                r_arm_dir=(-0.36, -0.22, 0.90),
                r_fore_dir=(-0.22, -0.18, 0.96),
                r_hand_dir=(-0.16, -0.14, 0.97),
                target_foot_z=0.12 if f else 0.06,
            )
            slam = dict(base)
            slam.update(
                hips_drop=0.18 if f else 0.22,
                spine_pitch=18.0 if f else 22.0,
                head_pitch=-6.0,
                l_arm_dir=(0.42, -0.78, -0.46),
                l_fore_dir=(0.30, -0.84, -0.44),
                l_hand_dir=(0.26, -0.86, -0.42),
                r_arm_dir=(-0.42, -0.78, -0.46),
                r_fore_dir=(-0.30, -0.84, -0.44),
                r_hand_dir=(-0.26, -0.86, -0.42),
                target_foot_z=0.0,
            )
            p = _blend_pose_dicts(base, sky, ant) if ant > 0.0 and apex == 0.0 else (
                _blend_pose_dicts(sky, slam, apex) if ant > 0.0 else _blend_pose_dicts(base, slam, apex)
            )
            _apply_dict(arm, p)
        return fn


def make_neon_phantom_dance(release, is_female):
    f = is_female
    if not release:
        def fn(arm, frame, t):
            a = t * 2.0 * math.pi
            s, c = math.sin(a), math.cos(a)
            d = _base_stance(f, wide=1.08)
            d.update(
                hips_drop=(0.14 if f else 0.17) + 0.020 * c,
                hips_shift_x=0.04 * s,
                hips_yaw=18.0 * s,
                hips_roll=(-5.5 if f else -2.5) * s,
                spine_pitch=(8.0 if f else 11.0) + 2.0 * c,
                spine_yaw=-14.0 * s,
                head_yaw=-4.0 * s,
                head_roll=(5.0 if f else 2.5) * s,
                # Flowing figure-8 ribbon arms
                l_arm_dir=(0.74, -0.42 + 0.22 * s, 0.12 + 0.24 * c),
                l_fore_dir=(0.78, -0.44 + 0.24 * c, 0.28 + 0.20 * s),
                l_hand_dir=(0.76, -0.40, 0.36 + 0.18 * s),
                r_arm_dir=(-0.74, -0.42 - 0.22 * s, 0.12 - 0.24 * c),
                r_fore_dir=(-0.78, -0.44 - 0.24 * c, 0.28 - 0.20 * s),
                r_hand_dir=(-0.76, -0.40, 0.36 - 0.18 * s),
            )
            _apply_dict(arm, d)
        return fn
    else:
        def fn(arm, frame, t):
            # Explosive 360-deg phantom dance pirouette slash!
            w = 0.84 if f else 1.0
            if t < 0.16:
                yaw = lerp(0.0, 32.0, smootherstep(0.0, 0.16, t))
                flare = smoothstep(0.0, 0.16, t) * 0.5
            elif t < 0.72:
                u = smootherstep(0.16, 0.72, t)
                yaw = 32.0 - 392.0 * u
                flare = 0.5 + 0.5 * math.sin(u * math.pi)
            else:
                u = smootherstep(0.72, 1.0, t)
                yaw = -360.0
                flare = lerp(0.5, 0.0, u)

            l_arm_loc = vlerp((0.40, -0.58, -0.68), (0.94, -0.18, 0.24 if f else 0.12), flare)
            l_fore_loc = vlerp((0.18, -0.88, 0.34), (0.96, -0.12, 0.26), flare)
            l_hand_loc = vlerp((0.14, -0.92, 0.30), (0.95, -0.10, 0.28), flare)
            r_arm_loc = vlerp((-0.40, -0.58, -0.68), (-0.94, -0.18, 0.24 if f else 0.12), flare)
            r_fore_loc = vlerp((-0.18, -0.88, 0.34), (-0.96, -0.12, 0.26), flare)
            r_hand_loc = vlerp((-0.14, -0.92, 0.30), (-0.95, -0.10, 0.28), flare)

            lift = (0.24 if f else 0.18) * math.sin(smoothstep(0.16, 0.72, t) * math.pi)
            F.apply_fullbody_pose(
                arm,
                hips_drop=(0.14 if f else 0.17) * (1.0 - 0.5 * flare),
                hips_yaw=yaw,
                hips_roll=(-5.0 if f else -2.0) * flare,
                spine_pitch=10.0 * (1.0 - flare) + 4.0 * flare,
                spine_yaw=-12.0 * flare,
                head_yaw=-14.0 * flare,
                l_leg_dir=rot_z((0.16 * w, -0.34, -0.92), yaw),
                l_shin_dir=rot_z((0.06 * w, 0.24, -0.96), yaw),
                l_foot_dir=rot_z((0.08, -0.94, -0.24), yaw),
                r_leg_dir=rot_z((-0.18 * w, 0.28, -0.94), yaw),
                r_shin_dir=rot_z((-0.08 * w, 0.34, -0.93), yaw),
                r_foot_dir=rot_z((-0.14, -0.92, -0.24), yaw),
                l_arm_dir=rot_z(l_arm_loc, yaw),
                l_fore_dir=rot_z(l_fore_loc, yaw),
                l_hand_dir=rot_z(l_hand_loc, yaw),
                r_arm_dir=rot_z(r_arm_loc, yaw),
                r_fore_dir=rot_z(r_fore_loc, yaw),
                r_hand_dir=rot_z(r_hand_loc, yaw),
                l_fingers="weapon_grip",
                r_fingers="weapon_grip",
                target_foot_z=lift,
            )
        return fn


def make_blade_iaido_slash(release, is_female):
    f = is_female
    if not release:
        def fn(arm, frame, t):
            s = math.sin(t * 2.0 * math.pi)
            d = _base_stance(f, wide=1.12)
            d.update(
                hips_drop=(0.16 if f else 0.20) + 0.006 * s,
                hips_yaw=-26.0 if f else -30.0,
                hips_roll=(3.5 if f else 0.0),
                spine_pitch=(12.0 if f else 15.0) + 1.0 * s,
                spine_yaw=14.0 if f else 16.0,
                head_yaw=12.0,
                head_pitch=-8.0,
                # Classic razor-tense Iaido scabbard draw stance: right hand gripping hilt at left hip!
                r_arm_dir=(0.24, -0.64, -0.73),
                r_fore_dir=(0.64, -0.68, -0.34),
                r_hand_dir=(0.70, -0.66, -0.26),
                l_arm_dir=(0.54, -0.38, -0.75),
                l_fore_dir=(0.36, -0.82, -0.44),
                l_hand_dir=(0.26, -0.88, -0.38),
                l_fingers="weapon_grip",
                r_fingers="weapon_grip",
            )
            _apply_dict(arm, d)
        return fn
    else:
        def fn(arm, frame, t):
            ant, apex = pulse3(t, 0.0, 0.24, 0.46, 0.74)
            base = _base_stance(f, wide=1.10)
            coil = dict(base)
            coil.update(
                hips_drop=0.20 if f else 0.24,
                hips_yaw=-34.0,
                spine_pitch=16.0,
                spine_yaw=18.0,
                head_yaw=14.0,
                r_arm_dir=(0.30, -0.62, -0.72),
                r_fore_dir=(0.72, -0.64, -0.26),
                r_hand_dir=(0.76, -0.60, -0.22),
                l_arm_dir=(0.56, -0.36, -0.74),
                l_fore_dir=(0.34, -0.84, -0.42),
                l_hand_dir=(0.24, -0.88, -0.38),
            )
            slash = dict(base)
            slash.update(
                hips_drop=0.14 if f else 0.17,
                hips_shift_y=-0.10,
                hips_yaw=32.0 if f else 36.0,
                spine_pitch=8.0 if f else 11.0,
                spine_yaw=26.0 if f else 30.0,
                head_yaw=-20.0,
                # Massive horizontal-upward Iaido crescent cut swept wide to outer-right!
                r_arm_dir=(-0.86, -0.44, 0.26 if f else 0.18),
                r_fore_dir=(-0.90, -0.34, 0.28),
                r_hand_dir=(-0.88, -0.32, 0.34),
                l_arm_dir=(0.68, 0.36, -0.64),
                l_fore_dir=(0.66, 0.54, -0.48),
                l_hand_dir=(0.62, 0.58, -0.44),
                l_fingers="weapon_grip",
                r_fingers="weapon_grip",
            )
            p = _blend_pose_dicts(base, coil, ant) if ant > 0.0 and apex == 0.0 else (
                _blend_pose_dicts(coil, slash, apex) if ant > 0.0 else _blend_pose_dicts(base, slash, apex)
            )
            _apply_dict(arm, p)
        return fn


def make_vanguard_seismic(release, is_female):
    f = is_female
    if not release:
        def fn(arm, frame, t):
            s = math.sin(t * 2.0 * math.pi)
            d = _base_stance(f, wide=1.22)
            d.update(
                hips_drop=(0.17 if f else 0.22) + 0.012 * s,
                hips_yaw=-16.0 if f else -20.0,
                hips_roll=(3.2 if f else 0.0),
                spine_pitch=(10.0 if f else 13.0) + 1.5 * s,
                spine_yaw=-10.0,
                head_yaw=14.0,
                head_pitch=-6.0,
                # Fortress charging pose: right arm raised heavy behind right shoulder, left bracing shield front-left!
                r_arm_dir=(-0.66, 0.30, 0.68 + 0.05 * s),
                r_fore_dir=(-0.48, 0.18, 0.86 + 0.04 * s),
                r_hand_dir=(-0.38, 0.10, 0.92),
                l_arm_dir=(0.42, -0.78, -0.46),
                l_fore_dir=(0.14, -0.94, 0.28),
                l_hand_dir=(0.06, -0.96, 0.26),
                l_fingers="weapon_grip",
                r_fingers="weapon_grip",
            )
            _apply_dict(arm, d)
        return fn
    else:
        def fn(arm, frame, t):
            ant, apex = pulse3(t, 0.0, 0.28, 0.50, 0.78)
            base = _base_stance(f, wide=1.18)
            heave = dict(base)
            heave.update(
                hips_drop=0.10 if f else 0.12,
                hips_yaw=-24.0,
                spine_pitch=-10.0,
                r_arm_dir=(-0.42, 0.22, 0.88),
                r_fore_dir=(-0.22, 0.14, 0.96),
                r_hand_dir=(-0.16, 0.08, 0.98),
                l_arm_dir=(0.36, -0.40, 0.84),
                l_fore_dir=(0.18, -0.34, 0.92),
                l_hand_dir=(0.12, -0.30, 0.94),
                target_foot_z=0.10 if f else 0.06,
            )
            slam = dict(base)
            slam.update(
                hips_drop=0.26 if f else 0.30,
                hips_shift_y=-0.12,
                hips_yaw=18.0,
                spine_pitch=24.0 if f else 28.0,
                spine_yaw=16.0,
                head_pitch=-10.0,
                r_arm_dir=(-0.14, -0.84, -0.52),
                r_fore_dir=(-0.08, -0.76, -0.64),
                r_hand_dir=(-0.06, -0.72, -0.68),
                l_arm_dir=(0.58, 0.26, -0.76),
                l_fore_dir=(0.54, 0.42, -0.70),
                l_hand_dir=(0.50, 0.48, -0.68),
                l_fingers="weapon_grip",
                r_fingers="weapon_grip",
                target_foot_z=0.0,
            )
            p = _blend_pose_dicts(base, heave, ant) if ant > 0.0 and apex == 0.0 else (
                _blend_pose_dicts(heave, slam, apex) if ant > 0.0 else _blend_pose_dicts(base, slam, apex)
            )
            _apply_dict(arm, p)
        return fn


def make_orbital_dive(release, is_female):
    f = is_female
    if not release:
        def fn(arm, frame, t):
            s = math.sin(t * 2.0 * math.pi)
            d = _base_stance(f, wide=1.14)
            d.update(
                hips_drop=(0.14 if f else 0.18) + 0.012 * s,
                hips_yaw=-24.0 if f else -28.0,
                hips_roll=(3.8 if f else 1.0),
                spine_pitch=-4.0 - 1.5 * s,
                spine_yaw=-10.0,
                head_yaw=18.0,
                # Dragoon targeting lock: left arm laser-pointing forward; right arm cocked high behind ear with lance!
                l_arm_dir=(0.14, -0.96, 0.22 + 0.04 * s),
                l_fore_dir=(0.06, -0.98, 0.16),
                l_hand_dir=(0.04, -0.98, 0.14),
                r_arm_dir=(-0.54, 0.56, 0.62 + 0.06 * s),
                r_fore_dir=(-0.44, 0.42, 0.78),
                r_hand_dir=(-0.34, -0.62, 0.70),
                l_fingers="open_arcane",
                r_fingers="weapon_grip",
            )
            _apply_dict(arm, d)
        return fn
    else:
        def fn(arm, frame, t):
            ant, apex = pulse3(t, 0.0, 0.24, 0.50, 0.78)
            base = _base_stance(f, wide=1.10)
            coil = dict(base)
            coil.update(
                hips_drop=0.22 if f else 0.26,
                hips_yaw=-30.0,
                spine_pitch=10.0,
                r_arm_dir=(-0.52, 0.62, 0.58),
                r_fore_dir=(-0.42, 0.48, 0.76),
                r_hand_dir=(-0.30, -0.58, 0.74),
                l_arm_dir=(0.16, -0.94, 0.26),
                l_fore_dir=(0.08, -0.98, 0.18),
                l_hand_dir=(0.04, -0.98, 0.16),
            )
            lunge = dict(base)
            lunge.update(
                hips_drop=0.06,
                hips_shift_y=-0.16,
                hips_yaw=24.0 if f else 28.0,
                spine_pitch=18.0 if f else 22.0,
                spine_yaw=18.0,
                head_yaw=-16.0,
                l_leg_dir=(0.12, -0.58, -0.80),
                l_shin_dir=(0.06, 0.28, -0.95),
                r_leg_dir=(-0.18, 0.56, -0.81),
                r_shin_dir=(-0.08, 0.62, -0.78),
                # Meteoric forward lance thrust while airborne!
                r_arm_dir=(-0.12, -0.98, 0.10 if f else 0.04),
                r_fore_dir=(-0.06, -0.99, -0.06),
                r_hand_dir=(-0.04, -0.99, -0.08),
                l_arm_dir=(0.76, 0.46, -0.44),
                l_fore_dir=(0.78, 0.56, -0.26),
                l_hand_dir=(0.74, 0.60, -0.22),
                l_fingers="open_arcane",
                r_fingers="weapon_grip",
                target_foot_z=0.34 if f else 0.28,
            )
            p = _blend_pose_dicts(base, coil, ant) if ant > 0.0 and apex == 0.0 else (
                _blend_pose_dicts(coil, lunge, apex) if ant > 0.0 else _blend_pose_dicts(base, lunge, apex)
            )
            _apply_dict(arm, p)
        return fn


def make_cyber_monk_chi(release, is_female):
    f = is_female
    if not release:
        def fn(arm, frame, t):
            s = math.sin(t * 2.0 * math.pi)
            v = math.sin(t * 6.0 * math.pi)
            d = _base_stance(f, wide=1.24)
            d.update(
                hips_drop=(0.19 if f else 0.24) + 0.010 * s,
                hips_yaw=-18.0 if f else -22.0,
                hips_roll=(3.2 if f else 0.0),
                spine_pitch=(8.0 if f else 11.0) + 1.2 * s,
                spine_yaw=8.0,
                head_yaw=10.0,
                # Deep horse stance: left palm extended guard, right chi-fist chambered tight at ribs vibrating!
                l_arm_dir=(0.24, -0.86, -0.44 + 0.04 * s),
                l_fore_dir=(0.06, -0.96, 0.22 + 0.04 * s),
                l_hand_dir=(0.02, -0.88, 0.46),
                r_arm_dir=(-0.54, 0.46 + 0.03 * v, -0.68),
                r_fore_dir=(-0.22, -0.94, 0.14 + 0.03 * v),
                r_hand_dir=(-0.14, -0.96, 0.20),
                l_fingers="martial_palm",
                r_fingers="martial_fist",
            )
            _apply_dict(arm, d)
        return fn
    else:
        def fn(arm, frame, t):
            ant, apex = pulse3(t, 0.0, 0.24, 0.48, 0.76)
            base = _base_stance(f, wide=1.20)
            chamber = dict(base)
            chamber.update(
                hips_drop=0.22 if f else 0.26,
                hips_yaw=-26.0,
                spine_pitch=10.0,
                l_arm_dir=(0.28, -0.84, -0.46),
                l_fore_dir=(0.08, -0.96, 0.20),
                l_hand_dir=(0.04, -0.88, 0.46),
                r_arm_dir=(-0.58, 0.52, -0.62),
                r_fore_dir=(-0.20, -0.94, 0.16),
                r_hand_dir=(-0.14, -0.96, 0.20),
                l_fingers="martial_palm",
                r_fingers="martial_fist",
            )
            strike = dict(base)
            strike.update(
                hips_drop=0.16 if f else 0.20,
                hips_shift_y=-0.10,
                hips_yaw=28.0 if f else 32.0,
                spine_pitch=12.0 if f else 15.0,
                spine_yaw=20.0,
                head_yaw=-18.0,
                # Explosive dragon-palm kinetic wave thrust!
                r_arm_dir=(-0.08, -0.98, 0.14 if f else 0.08),
                r_fore_dir=(-0.04, -0.99, 0.08),
                r_hand_dir=(-0.02, -0.86, 0.50),
                l_arm_dir=(0.56, 0.48, -0.66),
                l_fore_dir=(0.26, -0.90, -0.28),
                l_hand_dir=(0.18, -0.94, -0.22),
                l_fingers="martial_fist",
                r_fingers="martial_palm",
            )
            p = _blend_pose_dicts(base, chamber, ant) if ant > 0.0 and apex == 0.0 else (
                _blend_pose_dicts(chamber, strike, apex) if ant > 0.0 else _blend_pose_dicts(base, strike, apex)
            )
            _apply_dict(arm, p)
        return fn


def make_photon_precision(release, is_female):
    f = is_female
    if not release:
        def fn(arm, frame, t):
            s = math.sin(t * 2.0 * math.pi)
            d = _base_stance(f, wide=1.06)
            d.update(
                hips_drop=(0.11 if f else 0.14) + 0.006 * s,
                hips_yaw=-32.0 if f else -36.0,
                hips_roll=(3.6 if f else 0.0),
                spine_pitch=(5.0 if f else 7.0) + 0.8 * s,
                spine_yaw=8.0,
                head_yaw=22.0,
                head_pitch=-2.0,
                head_roll=(-4.5 if f else -3.0),
                # Precision rail/bow lock: left arm locked straight at target, right drawing energy near cheek!
                l_arm_dir=(0.06, -0.98, 0.18 + 0.02 * s),
                l_fore_dir=(0.02, -0.99, 0.12),
                l_hand_dir=(0.00, -0.99, 0.10),
                r_arm_dir=(-0.64, -0.44, 0.62 + 0.03 * s),
                r_fore_dir=(0.38, -0.82, 0.42),
                r_hand_dir=(0.28, -0.90, 0.32),
                l_fingers="weapon_grip",
                r_fingers="weapon_grip",
            )
            _apply_dict(arm, d)
        return fn
    else:
        def fn(arm, frame, t):
            ant, apex = pulse3(t, 0.0, 0.28, 0.48, 0.78)
            base = _base_stance(f, wide=1.06)
            lock = dict(base)
            lock.update(
                hips_drop=0.14 if f else 0.17,
                hips_yaw=-36.0,
                spine_pitch=6.0,
                spine_yaw=10.0,
                head_yaw=24.0,
                l_arm_dir=(0.06, -0.98, 0.18),
                l_fore_dir=(0.02, -0.99, 0.12),
                l_hand_dir=(0.00, -0.99, 0.10),
                r_arm_dir=(-0.66, -0.36, 0.66),
                r_fore_dir=(0.42, -0.80, 0.44),
                r_hand_dir=(0.30, -0.88, 0.34),
            )
            fire = dict(base)
            fire.update(
                hips_drop=0.12 if f else 0.15,
                hips_shift_y=0.06,
                hips_yaw=-32.0,
                spine_pitch=-9.0 if f else -12.0,
                spine_yaw=4.0,
                head_yaw=22.0,
                head_pitch=-6.0,
                # Rail-cannon recoil kickback: left arm kicks up, right arm whips back cleanly!
                l_arm_dir=(0.08, -0.90, 0.42),
                l_fore_dir=(0.04, -0.88, 0.46),
                l_hand_dir=(0.02, -0.86, 0.50),
                r_arm_dir=(-0.78, 0.44, 0.42),
                r_fore_dir=(-0.80, 0.50, 0.32),
                r_hand_dir=(-0.78, 0.54, 0.28),
                l_fingers="weapon_grip",
                r_fingers="open_arcane",
            )
            p = _blend_pose_dicts(base, lock, ant) if ant > 0.0 and apex == 0.0 else (
                _blend_pose_dicts(lock, fire, apex) if ant > 0.0 else _blend_pose_dicts(base, fire, apex)
            )
            _apply_dict(arm, p)
        return fn


SCHOOL_BUILDERS = [
    ("AlchemyThrow",     make_alchemy_throw,     (0.32, 0.94, 0.68)),
    ("SolarSanctuary",   make_solar_sanctuary,   (1.00, 0.86, 0.36)),
    ("PlasmaNova",       make_plasma_nova,       (1.00, 0.40, 0.28)),
    ("ChronoAstrolabe",  make_chrono_astrolabe,  (0.42, 0.86, 1.00)),
    ("PsionicDominion",  make_psionic_dominion,  (0.76, 0.44, 1.00)),
    ("CosmicSummon",     make_cosmic_summon,     (0.96, 0.72, 0.28)),
    ("NeonPhantomDance", make_neon_phantom_dance,(0.28, 0.96, 0.96)),
    ("BladeIaidoSlash",  make_blade_iaido_slash, (0.52, 0.86, 1.00)),
    ("VanguardSeismic",  make_vanguard_seismic,  (0.94, 0.62, 0.24)),
    ("OrbitalDive",      make_orbital_dive,      (0.38, 0.74, 1.00)),
    ("CyberMonkChi",     make_cyber_monk_chi,    (1.00, 0.76, 0.24)),
    ("PhotonPrecision",  make_photon_precision,  (0.46, 0.94, 0.98)),
]


def build_all_cast_animations():
    for school, builder, _ in SCHOOL_BUILDERS:
        for is_female in (False, True):
            sfx = "F" if is_female else "M"
            F.export_class_anim_clip(
                f"CastAnim_{school}_Channel_{sfx}", 60, True, builder(False, is_female)
            )
            F.export_class_anim_clip(
                f"CastAnim_{school}_Release_{sfx}", 36, False, builder(True, is_female)
            )
    print("=== All 48 M2-c CastAnim_* (12 schools x Channel/Release x M/F) FBXs & .meta exported! ===")


# ======================================================================================
# CYCLES CPU QA CONTACT SHEETS (2 x 4x3 = 24 panels inspecting ALL 12 schools in M & F)
# ======================================================================================

def render_qa_sheets():
    os.makedirs(QA_DIR, exist_ok=True)
    male_avatars = ["Avatar_M01", "Avatar_M02", "Avatar_M04", "Avatar_M05"]
    female_avatars = ["Avatar_F01", "Avatar_F02", "Avatar_F03", "Avatar_F04"]

    for phase_label, is_release, frame_n, out_name in (
        ("CHANNEL LOOP (f22)", False, 22, "m2_cast_channel_12schools_sheet.png"),
        ("APEX RELEASE (f19)", True,  19, "m2_cast_release_12schools_sheet.png"),
    ):
        tmp_dir = os.path.join(QA_DIR, "_tmp_" + ("rel" if is_release else "ch"))
        os.makedirs(tmp_dir, exist_ok=True)
        panels = []
        for idx, (school, _, rgb) in enumerate(SCHOOL_BUILDERS):
            # Alternate M and F cleanly so every school is shown in M on one sheet and F on the other!
            is_f = ((idx + (1 if is_release else 0)) % 2 == 1)
            av = female_avatars[idx % len(female_avatars)] if is_f else male_avatars[idx % len(male_avatars)]
            sfx = "F" if is_f else "M"
            clip = f"CastAnim_{school}_{'Release' if is_release else 'Channel'}_{sfx}"

            bpy.ops.wm.read_factory_settings(use_empty=True)
            F._setup_cycles_studio(res_x=360, res_y=450, samples=16)
            bpy.ops.import_scene.fbx(filepath=os.path.join(AVATAR_DIR, f"{av}.fbx"))
            arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
            me = next(o for o in bpy.data.objects if o.type == "MESH")
            F._apply_avatar_texture(me, av)
            F._apply_anim_frame_to_avatar(arm, os.path.join(ANIM_DIR, f"{clip}.fbx"), frame_n)

            F._set_camera_lookat((1.16, -2.75, 1.38), (0.0, 0.0, 0.96), lens=42.0)
            out_p = os.path.join(tmp_dir, f"cast_{idx:02d}.png")
            F._render_panel(out_p)
            accent = tuple(int(c * 255) for c in rgb)
            panels.append((out_p, f"{school} ({sfx})", accent))

        F._stitch_sheet(
            panels, 4, 3,
            f"M2-c CAST QA · 12 ARCANA SCHOOLS · {phase_label} · CYCLES CPU",
            os.path.join(QA_DIR, out_name),
        )


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else ["--all"]
    run_all = "--all" in argv
    if run_all or "--build" in argv:
        build_all_cast_animations()
    if run_all or "--render-qa" in argv:
        render_qa_sheets()


if __name__ == "__main__":
    main()
