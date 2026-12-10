"""
PLANET DISCOVER — Batch A1 Unarmed Personality Idle Evaluators (Classes 00–06).

Plug-in module auto-discovered by `arcana_pipeline.idle_core.load_idle_modules` via
`author_unarmed_personality_idles.py`. Covers Milestone 2 (Features F7–F13):
  - 00 sucateiro      (O Louco — Agile Orbital Explorer, L-high bracer check / R-low satchel)
  - 01 bio_alquimista (O Mago — Botanical Spore-Sensing, R-high open palm / L-low poised)
  - 02 luminar        (A Sacerdotisa — Serene Celestial Sanctuary, symmetric inward blessing)
  - 03 terraformador  (A Imperatriz — Rooted Tectonic Guardian, wide downward earth-sensing)
  - 04 vanguarda      (O Imperador — Unshakeable Imperial Bastion, wide flank gauntlets)
  - 05 emissario      (O Hierofante — Centered Aristocratic Orator, high R rhetoric / L sash)
  - 06 sintetizador   (Os Enamorados — Poised Harmonic Maestro, high dual counterpoint arcs)

Guarantees across all 7 classes:
  - 100% unarmed (zero phantom weapon grips, `blade_dir == [0.0, 0.0, 0.0]`)
  - Strictly integer-harmonic `2 * pi * t_norm` oscillators -> bit-exact F1 == F204 loop
  - Constant XY Foot-IK targets -> 0.0 mm bone slide and <= 0.5 mm mesh-sole slide
  - Upright Mixamo-compensated spine (`upright_spine_eulers`), centered hips, proud head
  - 7x7 distinct stances, hand altitudes, palm orientations, and rhythmic cadences
"""

from __future__ import annotations

import math
from typing import Dict

from mathutils import Vector

from arcana_pipeline.idle_core import (
    ArmSpec,
    FingerSpec,
    IdleProfile,
    PoseSpec,
    RigContext,
    upright_spine_eulers,
)


def eval_sucateiro(t_norm: float, ctx: RigContext) -> PoseSpec:
    """
    00 Sucateiro (Arcano 0 — O Louco, Explorador Orbital):
    Agile asymmetric scavenger unarmed idle — centered medium stance, left forearm
    raised inspecting wrist bracer/comms, right hand relaxed near belt satchel,
    lively 3.4s breathing and curious horizon scan.
    """
    ph = t_norm * math.pi * 2.0
    b = math.sin(ph)
    b2 = math.sin(ph * 2.0)
    r_wave = math.sin(ph * 2.0 - 0.35)
    l_wave = math.sin(ph + 0.45)
    sway = math.sin(ph)
    look = math.sin(ph + 0.85) * 0.72 + math.sin(ph * 2.0 + 0.25) * 0.28
    hs = ctx.hs

    # Rigid +1.35 cm visual-center alignment compensates the remaining raw trunk offset from the
    # native left wing (total +2.05 cm vs -1.62 cm raw -> centered plumb line & lr_iou >= 0.72)
    x_ctr = 0.0135 * hs
    half_x = 0.165 * hs
    l_foot = Vector((x_ctr + half_x, -0.016 * hs, ctx.calibrated_ankle_z["Left"]))
    r_foot = Vector((x_ctr - half_x, +0.016 * hs, ctx.calibrated_ankle_z["Right"]))

    # Right hand: relaxed low near front-outer belt/satchel (balanced silhouette width, 0/204 torso hits)
    r_pos = Vector((
        x_ctr + (-0.280 + sway * 0.002) * hs,
        (-0.180 - r_wave * 0.009) * hs,
        (0.992 + r_wave * 0.014) * hs,
    ))
    r_arm = ArmSpec(
        hand_pos_w=r_pos,
        elbow_pole_w=Vector((-0.64, 0.68, -0.35)).normalized(),
        fingers_dir_w=Vector((0.20, -0.42, -0.88)).normalized(),
        palm_dir_w=Vector((0.88, -0.26, -0.39)).normalized(),
        clav_down_deg=3.0 - b2 * 0.6,
        clav_back_deg=4.0,
        fingers=FingerSpec(
            curl_index=24.0 + r_wave * 4.0,
            curl_mid=28.0 + r_wave * 4.5,
            curl_ring=34.0 + r_wave * 4.0,
            curl_pinky=39.0 + r_wave * 4.0,
            thumb_curl=17.0,
            spread=3.0,
        ),
    )

    # Left hand: raised checking forearm bracer/scanner, strictly outside torso envelope
    # (both hand & forearm clear across all 204 frames -> 0/204 hits & <= 0.40 deg/f)
    l_pos = Vector((
        x_ctr + (+0.268 + l_wave * 0.008) * hs,
        (-0.268 - l_wave * 0.010) * hs,
        (1.048 + l_wave * 0.016) * hs,
    ))
    l_arm = ArmSpec(
        hand_pos_w=l_pos,
        elbow_pole_w=Vector((0.64, 0.68, -0.35)).normalized(),
        fingers_dir_w=Vector((-0.30, -0.84, 0.44 + l_wave * 0.05)).normalized(),
        palm_dir_w=Vector((-0.48, -0.22, 0.85)).normalized(),
        clav_down_deg=3.0 - b2 * 0.6,
        clav_back_deg=4.2,
        fingers=FingerSpec(
            curl_index=18.0 + l_wave * 5.0,
            curl_mid=23.0 + l_wave * 5.5,
            curl_ring=30.0 + l_wave * 5.0,
            curl_pinky=36.0 + l_wave * 4.5,
            thumb_curl=15.0,
            spread=4.0,
        ),
    )

    return PoseSpec(
        hips_offset=Vector((x_ctr + sway * 0.002 * hs, b2 * 0.003 * hs, 0.0)),
        hips_yaw_deg=sway * 1.4,
        hips_roll_deg=sway * 0.7,
        hips_pitch_deg=0.0,
        left_foot_world=l_foot,
        right_foot_world=r_foot,
        left_toe_out_deg=10.0,
        right_toe_out_deg=10.0,
        knee_ratio=0.986,
        spine_eulers=upright_spine_eulers(
            breath=b2,
            sway=sway,
            spine_pitch_comp=2.1,
            breath_pitch_amp=0.95,
            roll_amp=0.8,
            yaw_amp=1.1,
        ),
        neck_euler=(-0.9 + b2 * 0.35, sway * 0.5, look * 3.2),
        head_euler=(-2.0 + b2 * 0.7, math.sin(ph + 0.2) * 1.8, look * 7.5),
        left_arm_spec=l_arm,
        right_arm_spec=r_arm,
        hips_dz_extra=b * 0.0035 * hs,
    )


def eval_bio_alquimista(t_norm: float, ctx: RigContext) -> PoseSpec:
    """
    01 Bio-Alquimista (Arcano I — O Mago, Canalizadora Botânica):
    Graceful botanical spore-sensing unarmed idle — centered poised stance,
    right forearm raised at solar plexus with open upward palm sensing luminescent
    spores, left arm relaxed clear of lotus hip petals, curious gentle head tilt.
    """
    ph = t_norm * math.pi * 2.0
    b = math.sin(ph)
    b2 = math.sin(ph * 2.0)
    b2_lag = math.sin(ph * 2.0 - 0.55)
    l_wave = math.sin(ph * 2.0 + 0.10)
    sway = math.sin(ph + 0.30)
    look = math.sin(ph + 1.05) * 0.72 + math.sin(ph * 2.0 + 0.35) * 0.28
    hs = ctx.hs

    half_x = 0.160 * hs
    l_foot = Vector((+half_x, -0.015 * hs, ctx.calibrated_ankle_z["Left"]))
    r_foot = Vector((-half_x, +0.015 * hs, ctx.calibrated_ankle_z["Right"]))

    # Right hand: open upward-inward botanical spore-sensing gesture
    r_pos = Vector((
        (-0.225 + sway * 0.010) * hs,
        (-0.230 - b2_lag * 0.014) * hs,
        (1.025 + b2_lag * 0.018) * hs,
    ))
    r_arm = ArmSpec(
        hand_pos_w=r_pos,
        elbow_pole_w=Vector((-0.70, 0.62, -0.35)).normalized(),
        fingers_dir_w=Vector((0.36, -0.84, 0.40 + b2_lag * 0.06)).normalized(),
        palm_dir_w=Vector((0.42, -0.14, 0.90)).normalized(),
        clav_down_deg=3.0 - b2 * 0.8,
        clav_back_deg=4.0,
        fingers=FingerSpec(
            curl_index=18.0 + b2_lag * 5.0,
            curl_mid=23.0 + b2_lag * 6.0,
            curl_ring=29.0 + b2_lag * 5.5,
            curl_pinky=35.0 + b2_lag * 5.0,
            thumb_curl=14.0,
            spread=4.5,
        ),
    )

    # Left arm: poised wide clear of side lotus hip petals
    l_pos = Vector((
        (+0.268 + sway * 0.007) * hs,
        (-0.105 - l_wave * 0.009) * hs,
        (0.915 + l_wave * 0.012) * hs,
    ))
    l_arm = ArmSpec(
        hand_pos_w=l_pos,
        elbow_pole_w=Vector((0.68, 0.68, -0.25)).normalized(),
        fingers_dir_w=Vector((-0.08, -0.28, -0.95)).normalized(),
        palm_dir_w=Vector((-0.92, -0.22, -0.32)).normalized(),
        clav_down_deg=3.5 - b2 * 0.6,
        clav_back_deg=4.0,
        fingers=FingerSpec(
            curl_index=20.0 + b2 * 3.5,
            curl_mid=25.0 + b2 * 3.5,
            curl_ring=30.0 + b2 * 3.5,
            curl_pinky=35.0 + b2 * 3.5,
            thumb_curl=15.0,
            spread=3.5,
        ),
    )

    return PoseSpec(
        hips_offset=Vector((sway * 0.009 * hs, b2 * 0.003 * hs, 0.0)),
        hips_yaw_deg=sway * 1.5,
        hips_roll_deg=sway * 1.1,
        hips_pitch_deg=0.0,
        left_foot_world=l_foot,
        right_foot_world=r_foot,
        left_toe_out_deg=9.0,
        right_toe_out_deg=9.0,
        knee_ratio=0.976,
        spine_eulers=upright_spine_eulers(
            breath=b2,
            sway=sway,
            spine_pitch_comp=2.1,
            breath_pitch_amp=1.0,
            roll_amp=0.8,
            yaw_amp=1.1,
        ),
        neck_euler=(-1.0 + b2 * 0.4, sway * 0.5, look * 2.8),
        head_euler=(-2.2 + math.sin(ph * 2.0 + 0.6) * 0.9, 0.8 + math.sin(ph + 0.4) * 1.5, look * 6.2),
        left_arm_spec=l_arm,
        right_arm_spec=r_arm,
        hips_dz_extra=b * 0.0030 * hs,
    )


def eval_luminar(t_norm: float, ctx: RigContext) -> PoseSpec:
    """
    02 Luminar (Arcano II — A Sacerdotisa, Bênção Celestial):
    Serene celestial sanctuary unarmed idle — poised upright stance on flat high-heels,
    both hands brought softly inward-forward at waist level in synchronized open
    stellar blessing (eliminating stiff wide penguin arms), majestic slow 6.8s breath.
    """
    ph = t_norm * math.pi * 2.0
    b = math.sin(ph)
    b2 = math.sin(ph * 2.0)
    b_lag = math.sin(ph - 0.45)
    b_lag_l = math.sin(ph - 0.45 + 1.15)  # ~0.18-cycle phase offset -> organic bilateral life
    sway = math.sin(ph + 0.60)
    look = math.sin(ph + 0.85) * 0.78 + math.sin(ph * 2.0 + 1.45) * 0.22
    hs = ctx.hs

    half_x = 0.155 * hs
    l_foot = Vector((+half_x, -0.010 * hs, ctx.calibrated_ankle_z["Left"]))
    r_foot = Vector((-half_x, +0.010 * hs, ctx.calibrated_ankle_z["Right"]))

    # Both hands: serene inward-gathered celestial sanctuary blessing framed cleanly inside
    # robe silhouette (0/204 torso hits, ~127 deg elbows, palms angled softly inward-upward)
    r_pos = Vector((
        (-0.240 - b_lag * 0.005 + sway * 0.005) * hs,
        (-0.268 - b_lag * 0.010) * hs,
        (1.045 + b_lag * 0.016) * hs,
    ))
    r_arm = ArmSpec(
        hand_pos_w=r_pos,
        elbow_pole_w=Vector((-0.88, 0.22, -0.42)).normalized(),
        fingers_dir_w=Vector((0.46, -0.78, 0.42 + b_lag * 0.05)).normalized(),
        palm_dir_w=Vector((0.44, -0.18, 0.88)).normalized(),
        clav_down_deg=3.2 - b * 0.8,
        clav_back_deg=4.2,
        fingers=FingerSpec(
            curl_index=14.0 + b_lag * 4.0,
            curl_mid=18.0 + b_lag * 4.5,
            curl_ring=24.0 + b_lag * 4.0,
            curl_pinky=28.0 + b_lag * 4.0,
            thumb_curl=12.0,
            spread=5.0,
        ),
    )

    l_pos = Vector((
        (+0.240 + b_lag_l * 0.005 + sway * 0.005) * hs,
        (-0.268 - b_lag_l * 0.010) * hs,
        (1.045 + b_lag_l * 0.016) * hs,
    ))
    l_arm = ArmSpec(
        hand_pos_w=l_pos,
        elbow_pole_w=Vector((0.88, 0.22, -0.42)).normalized(),
        fingers_dir_w=Vector((-0.46, -0.78, 0.42 + b_lag_l * 0.05)).normalized(),
        palm_dir_w=Vector((-0.44, -0.18, 0.88)).normalized(),
        clav_down_deg=3.2 - b * 0.8,
        clav_back_deg=4.2,
        fingers=FingerSpec(
            curl_index=15.0 + b_lag_l * 4.0,
            curl_mid=19.0 + b_lag_l * 4.5,
            curl_ring=25.0 + b_lag_l * 4.0,
            curl_pinky=29.0 + b_lag_l * 4.0,
            thumb_curl=12.0,
            spread=4.8,
        ),
    )

    return PoseSpec(
        hips_offset=Vector((sway * 0.007 * hs, b * 0.003 * hs, 0.0)),
        hips_yaw_deg=sway * 1.2,
        hips_roll_deg=sway * 0.8,
        hips_pitch_deg=0.0,
        left_foot_world=l_foot,
        right_foot_world=r_foot,
        left_toe_out_deg=8.5,
        right_toe_out_deg=8.5,
        knee_ratio=0.980,
        spine_eulers=upright_spine_eulers(
            breath=b,
            sway=sway,
            spine_pitch_comp=2.1,
            breath_pitch_amp=1.05,
            roll_amp=0.7,
            yaw_amp=0.9,
        ),
        neck_euler=(-1.1 + b * 0.35, 0.0, look * 2.2),
        head_euler=(-2.5 + b2 * 0.6, math.sin(ph + 1.2) * 1.2, look * 5.0),
        left_arm_spec=l_arm,
        right_arm_spec=r_arm,
        hips_dz_extra=b * 0.0028 * hs,
    )


def eval_terraformador(t_norm: float, ctx: RigContext) -> PoseSpec:
    """
    03 Terraformador (Arcano III — A Imperatriz, Guardião Tectônico):
    Wide rooted elemental guardian unarmed idle — broad grounded stance, both arms
    anchored wide outboard clear of hip leaf-plates with open palms angled DOWNWARD
    pressing planetary tectonic resonance in counter-phase 2*ph + 1*ph seismic waves.
    """
    ph = t_norm * math.pi * 2.0
    b = math.sin(ph)
    b2 = math.sin(ph * 2.0)
    # Counter-phase 2*ph + 1*ph seismic resonance (distinct 3D niche & cadence vs all 20 peers)
    r_z = 0.65 * math.cos(ph * 2.0 - 0.40) + 0.35 * math.sin(ph - 0.30)
    r_y = 0.65 * math.sin(ph * 2.0 - 0.40) + 0.35 * math.cos(ph - 0.30)
    r_x = math.sin(ph * 2.0 + 0.60)
    l_z = -0.65 * math.cos(ph * 2.0 - 0.40) + 0.35 * math.sin(ph + 2.84)
    l_y = -0.65 * math.sin(ph * 2.0 - 0.40) + 0.35 * math.cos(ph + 2.84)
    l_x = -math.sin(ph * 2.0 + 0.60)
    br = 0.70 * b + 0.30 * b2
    sway = math.sin(ph + 0.15)
    look = math.sin(ph + 0.70) * 0.76 + math.sin(ph * 2.0 + 1.10) * 0.24
    hs = ctx.hs

    half_x = 0.212 * hs
    l_foot = Vector((+half_x, -0.014 * hs, ctx.calibrated_ankle_z["Left"]))
    r_foot = Vector((-half_x, +0.014 * hs, ctx.calibrated_ankle_z["Right"]))

    # Right arm: broad outward earth-anchoring palm-down clear of hip leaf-plates
    r_pos = Vector((
        (-0.438 + sway * 0.008 + r_x * 0.016) * hs,
        (-0.150 - r_y * 0.020) * hs,
        (1.036 + r_z * 0.028) * hs,
    ))
    r_arm = ArmSpec(
        hand_pos_w=r_pos,
        elbow_pole_w=Vector((-0.82, 0.38, -0.42)).normalized(),
        fingers_dir_w=Vector((-0.35, -0.58, -0.73 + r_z * 0.05)).normalized(),
        palm_dir_w=Vector((0.38, 0.42, -0.82)).normalized(),
        clav_down_deg=4.5 - br * 0.8,
        clav_back_deg=4.5,
        fingers=FingerSpec(
            curl_index=16.0 + r_z * 5.0,
            curl_mid=20.0 + r_z * 5.5,
            curl_ring=25.0 + r_z * 5.0,
            curl_pinky=30.0 + r_z * 4.5,
            thumb_curl=14.0,
            spread=5.2,
        ),
    )

    # Left arm: mirrored broad outward counter-phase earth-anchoring palm-down
    l_pos = Vector((
        (+0.438 + sway * 0.008 + l_x * 0.016) * hs,
        (-0.150 - l_y * 0.020) * hs,
        (1.036 + l_z * 0.028) * hs,
    ))
    l_arm = ArmSpec(
        hand_pos_w=l_pos,
        elbow_pole_w=Vector((0.82, 0.38, -0.42)).normalized(),
        fingers_dir_w=Vector((0.35, -0.58, -0.73 + l_z * 0.05)).normalized(),
        palm_dir_w=Vector((-0.38, 0.42, -0.82)).normalized(),
        clav_down_deg=4.5 - br * 0.8,
        clav_back_deg=4.5,
        fingers=FingerSpec(
            curl_index=17.0 + l_z * 4.5,
            curl_mid=21.0 + l_z * 5.0,
            curl_ring=26.0 + l_z * 4.5,
            curl_pinky=31.0 + l_z * 4.5,
            thumb_curl=14.0,
            spread=5.0,
        ),
    )

    return PoseSpec(
        hips_offset=Vector((sway * 0.006 * hs, br * 0.003 * hs, 0.0)),
        hips_yaw_deg=sway * 1.0,
        hips_roll_deg=sway * 0.7,
        hips_pitch_deg=0.0,
        left_foot_world=l_foot,
        right_foot_world=r_foot,
        left_toe_out_deg=12.0,
        right_toe_out_deg=12.0,
        knee_ratio=0.968,
        spine_eulers=upright_spine_eulers(
            breath=br,
            sway=sway,
            spine_pitch_comp=2.2,
            breath_pitch_amp=1.25,
            roll_amp=0.6,
            yaw_amp=0.8,
        ),
        neck_euler=(-1.0 + br * 0.4, 0.0, look * 2.2),
        head_euler=(-2.2 + b2 * 0.5, math.sin(ph + 1.0) * 1.0, look * 5.2),
        left_arm_spec=l_arm,
        right_arm_spec=r_arm,
        hips_dz_extra=br * 0.0034 * hs,
    )


def eval_vanguarda(t_norm: float, ctx: RigContext) -> PoseSpec:
    """
    04 Vanguarda (Arcano IV — O Imperador, Bastião Solar):
    Unshakeable armored sovereign unarmed idle — widest commanding base, 100%
    unobstructed glowing solar chest, heavy armored arms poised lower along outer
    flanks in loose serene fists, monolithic slow breath and proud chin-up gaze.
    """
    ph = t_norm * math.pi * 2.0
    b = math.sin(ph)
    b2 = math.sin(ph * 2.0)
    l_wave = math.sin(ph + 0.75)
    sway = math.sin(ph - 0.35)
    look = math.sin(ph + 0.55) * 0.78 + math.sin(ph * 2.0 + 1.30) * 0.22
    clench = 0.5 + 0.5 * math.sin(ph + 0.80)
    hs = ctx.hs

    half_x = 0.225 * hs
    l_foot = Vector((+half_x, -0.010 * hs, ctx.calibrated_ankle_z["Left"]))
    r_foot = Vector((-half_x, +0.010 * hs, ctx.calibrated_ankle_z["Right"]))

    # Right arm: grounded heavy flank gauntlet cleanly clear of right hip fauld
    r_pos = Vector((
        (-0.350 + sway * 0.005) * hs,
        (-0.130 - b * 0.009) * hs,
        (0.920 + b * 0.013) * hs,
    ))
    r_arm = ArmSpec(
        hand_pos_w=r_pos,
        elbow_pole_w=Vector((-0.82, 0.50, -0.28)).normalized(),
        fingers_dir_w=Vector((-0.08, -0.30, -0.95)).normalized(),
        palm_dir_w=Vector((0.92, -0.22, -0.32)).normalized(),
        clav_down_deg=6.0 - b * 0.8,
        clav_back_deg=5.0,
        fingers=FingerSpec(
            curl_index=32.0 + clench * 6.0,
            curl_mid=36.0 + clench * 6.0,
            curl_ring=40.0 + clench * 5.0,
            curl_pinky=44.0 + clench * 5.0,
            thumb_curl=22.0 + clench * 4.0,
            spread=2.0,
        ),
    )

    # Left arm: slightly higher heavy flank counterbalance clear of waist armor
    l_pos = Vector((
        (+0.318 + sway * 0.005) * hs,
        (-0.135 - l_wave * 0.011) * hs,
        (0.928 + l_wave * 0.015) * hs,
    ))
    l_arm = ArmSpec(
        hand_pos_w=l_pos,
        elbow_pole_w=Vector((0.80, 0.54, -0.26)).normalized(),
        fingers_dir_w=Vector((-0.10, -0.38, -0.92)).normalized(),
        palm_dir_w=Vector((-0.90, -0.25, -0.35)).normalized(),
        clav_down_deg=5.8 - b * 0.7,
        clav_back_deg=5.0,
        fingers=FingerSpec(
            curl_index=30.0 + l_wave * 4.0,
            curl_mid=34.0 + l_wave * 4.0,
            curl_ring=38.0 + l_wave * 4.0,
            curl_pinky=42.0 + l_wave * 4.0,
            thumb_curl=20.0,
            spread=2.2,
        ),
    )

    return PoseSpec(
        hips_offset=Vector((sway * 0.005 * hs, b * 0.0025 * hs, 0.0)),
        hips_yaw_deg=sway * 0.8,
        hips_roll_deg=sway * 0.5,
        hips_pitch_deg=0.0,
        left_foot_world=l_foot,
        right_foot_world=r_foot,
        left_toe_out_deg=13.0,
        right_toe_out_deg=13.0,
        knee_ratio=0.972,
        spine_eulers=upright_spine_eulers(
            breath=b,
            sway=sway,
            spine_pitch_comp=2.3,
            breath_pitch_amp=1.15,
            roll_amp=0.5,
            yaw_amp=0.6,
        ),
        neck_euler=(-1.1 + b * 0.35, 0.0, look * 2.0),
        head_euler=(-2.8 + b2 * 0.4, math.sin(ph + 0.5) * 0.7, look * 4.6),
        left_arm_spec=l_arm,
        right_arm_spec=r_arm,
        hips_dz_extra=b * 0.0022 * hs,
    )


def eval_emissario(t_norm: float, ctx: RigContext) -> PoseSpec:
    """
    05 Emissário (Arcano V — O Hierofante, Orador Vocal):
    Centered aristocratic diplomat unarmed idle — square shoulders framing the tall
    cyan acoustic fan dead-level, right forearm elevated at lower-chest height in
    expressive rhythmic vocal cadences, left hand composed close near the waist sash.
    """
    ph = t_norm * math.pi * 2.0
    b = math.sin(ph)
    b2 = math.sin(ph * 2.0)
    l_wave = math.sin(ph - 0.55)
    sway = math.sin(ph - 0.30)
    look = math.sin(ph + 0.50) * 0.70 + math.sin(ph * 2.0 + 1.10) * 0.30
    gest = math.sin(ph + 0.55) * 0.80 + math.sin(ph * 2.0 - 0.35) * 0.20
    hs = ctx.hs

    half_x = 0.180 * hs
    l_foot = Vector((+half_x, -0.016 * hs, ctx.calibrated_ankle_z["Left"]))
    r_foot = Vector((-half_x, +0.016 * hs, ctx.calibrated_ankle_z["Right"]))

    # Right arm: projected regal 1*ph rhetorical orator gesture (distinct from 06 conductor & 01 botanical)
    r_pos = Vector((
        (-0.278 + gest * 0.014) * hs,
        (-0.240 - gest * 0.014) * hs,
        (1.092 + gest * 0.018) * hs,
    ))
    r_arm = ArmSpec(
        hand_pos_w=r_pos,
        elbow_pole_w=Vector((-0.72, 0.60, -0.34)).normalized(),
        fingers_dir_w=Vector((0.34, -0.82, 0.46 + gest * 0.07)).normalized(),
        palm_dir_w=Vector((0.50, -0.18, 0.85)).normalized(),
        clav_down_deg=2.8 - b * 0.7,
        clav_back_deg=4.5,
        fingers=FingerSpec(
            curl_index=15.0 + gest * 6.0,
            curl_mid=21.0 + gest * 6.5,
            curl_ring=29.0 + gest * 5.5,
            curl_pinky=35.0 + gest * 5.0,
            thumb_curl=14.0,
            spread=4.4,
        ),
    )

    # Left arm: composed aristocratic poise low along outer waist sash (strictly outside x_lim=0.252 -> 0/204 torso hits, natural ~136 deg elbow)
    l_pos = Vector((
        (+0.268 + sway * 0.006) * hs,
        (-0.150 - l_wave * 0.008) * hs,
        (0.955 + l_wave * 0.010) * hs,
    ))
    l_arm = ArmSpec(
        hand_pos_w=l_pos,
        elbow_pole_w=Vector((0.74, 0.62, -0.26)).normalized(),
        fingers_dir_w=Vector((-0.18, -0.40, -0.90)).normalized(),
        palm_dir_w=Vector((-0.90, -0.32, -0.28)).normalized(),
        clav_down_deg=3.4 - b * 0.6,
        clav_back_deg=4.5,
        fingers=FingerSpec(
            curl_index=22.0 + b * 3.5,
            curl_mid=26.0 + b * 3.5,
            curl_ring=32.0 + b * 3.5,
            curl_pinky=38.0 + b * 3.5,
            thumb_curl=16.0,
            spread=2.8,
        ),
    )

    return PoseSpec(
        hips_offset=Vector((sway * 0.007 * hs, b2 * 0.003 * hs, 0.0)),
        hips_yaw_deg=sway * 1.3,
        hips_roll_deg=sway * 0.7,
        hips_pitch_deg=0.0,
        left_foot_world=l_foot,
        right_foot_world=r_foot,
        left_toe_out_deg=10.0,
        right_toe_out_deg=10.0,
        knee_ratio=0.980,
        spine_eulers=upright_spine_eulers(
            breath=b2,
            sway=sway,
            spine_pitch_comp=2.1,
            breath_pitch_amp=0.95,
            roll_amp=0.7,
            yaw_amp=1.0,
        ),
        neck_euler=(-1.0 + b2 * 0.35, 0.0, look * 2.8),
        head_euler=(-2.0 + math.sin(ph * 2.0 + 0.3) * 0.8, math.sin(ph + 0.9) * 1.1, look * 6.4),
        left_arm_spec=l_arm,
        right_arm_spec=r_arm,
        hips_dz_extra=b * 0.0024 * hs,
    )


def eval_sintetizador(t_norm: float, ctx: RigContext) -> PoseSpec:
    """
    06 Sintetizador (Arcano VI — Os Enamorados, Maestro Harmônico):
    Poised concert conductor unarmed idle on flat high-heeled boots — narrowest
    graceful stance, tall natural knees (~156 deg eliminating legacy 123 deg buckle),
    both hands floating high & forward asynchronously weaving harmonic air-chords
    with 2*ph + 3*ph musical counterpoint and expressive rhythmic head sway.
    """
    ph = t_norm * math.pi * 2.0
    b = math.sin(ph)
    b2 = math.sin(ph * 2.0)
    b3 = math.sin(ph * 3.0)
    musical_breath = b2 * 0.80 + b3 * 0.20
    r_arc = math.sin(ph * 2.0 + 0.40)
    l_arc = math.sin(ph * 2.0 + 1.95)  # quarter-cycle counterpoint
    sway = math.sin(ph + 0.40)
    look = math.sin(ph + 0.75) * 0.72 + math.sin(ph * 2.0 + 1.35) * 0.28
    hs = ctx.hs

    half_x = 0.142 * hs
    l_foot = Vector((+half_x, -0.018 * hs, ctx.calibrated_ankle_z["Left"]))
    r_foot = Vector((-half_x, +0.018 * hs, ctx.calibrated_ankle_z["Right"]))

    # Right hand: elevated graceful concert-maestro chord conduction (2*ph + 3*ph counterpoint)
    r_pos = Vector((
        (-0.320 + r_arc * 0.020) * hs,
        (-0.195 - r_arc * 0.014) * hs,
        (1.120 + r_arc * 0.022 + b3 * 0.005) * hs,
    ))
    r_arm = ArmSpec(
        hand_pos_w=r_pos,
        elbow_pole_w=Vector((-0.86, 0.50, -0.10)).normalized(),
        fingers_dir_w=Vector((0.36, -0.84, 0.40 + b2 * 0.07)).normalized(),
        palm_dir_w=Vector((0.46, -0.24, 0.85)).normalized(),
        clav_down_deg=2.2 - b2 * 0.6,
        clav_back_deg=4.0,
        fingers=FingerSpec(
            curl_index=14.0 + r_arc * 6.5,
            curl_mid=19.0 + r_arc * 7.0,
            curl_ring=25.0 + r_arc * 6.0,
            curl_pinky=31.0 + r_arc * 5.5,
            thumb_curl=13.0,
            spread=5.2,
        ),
    )

    # Left hand: elevated wide counterpoint harmonic air-pluck (>13 cm higher/wider than 05 emissario L hand)
    l_pos = Vector((
        (+0.322 + l_arc * 0.020) * hs,
        (-0.175 - l_arc * 0.014) * hs,
        (1.095 + l_arc * 0.020 - b3 * 0.004) * hs,
    ))
    l_arm = ArmSpec(
        hand_pos_w=l_pos,
        elbow_pole_w=Vector((0.86, 0.50, -0.10)).normalized(),
        fingers_dir_w=Vector((-0.34, -0.86, 0.38 - b2 * 0.06)).normalized(),
        palm_dir_w=Vector((-0.44, -0.24, 0.86)).normalized(),
        clav_down_deg=3.2 - b2 * 0.7,
        clav_back_deg=4.0,
        fingers=FingerSpec(
            curl_index=15.0 + l_arc * 6.0,
            curl_mid=20.0 + l_arc * 6.5,
            curl_ring=26.0 + l_arc * 6.0,
            curl_pinky=32.0 + l_arc * 5.5,
            thumb_curl=13.0,
            spread=5.0,
        ),
    )

    return PoseSpec(
        hips_offset=Vector((sway * 0.010 * hs, b2 * 0.003 * hs, 0.0)),
        hips_yaw_deg=sway * 1.5,
        hips_roll_deg=sway * 1.1,
        hips_pitch_deg=0.0,
        left_foot_world=l_foot,
        right_foot_world=r_foot,
        left_toe_out_deg=8.0,
        right_toe_out_deg=8.0,
        knee_ratio=0.978,
        spine_eulers=upright_spine_eulers(
            breath=musical_breath,
            sway=sway,
            spine_pitch_comp=2.0,
            breath_pitch_amp=0.90,
            roll_amp=0.9,
            yaw_amp=1.0,
        ),
        neck_euler=(-1.0 + b2 * 0.35, sway * 0.6, look * 2.5),
        head_euler=(-2.2 + b2 * 0.7, math.sin(ph + 0.8) * 2.8, look * 5.4),
        left_arm_spec=l_arm,
        right_arm_spec=r_arm,
        hips_dz_extra=b * 0.0025 * hs,
    )


IDLE_PROFILES: Dict[str, IdleProfile] = {
    "sucateiro": IdleProfile(
        class_id="sucateiro",
        model_stem="Class_00_Sucateiro",
        summary_pt=(
            "Sucateiro (O Louco — Desarmado): base ágil centrada, mão esquerda erguida "
            "conferindo o bracelete, mão direita solta junto à bolsa e olhar curioso pelo horizonte."
        ),
        stance_half_x=0.165,
        foot_y_offset_l=-0.014,
        foot_y_offset_r=0.014,
        toe_out_l=10.0,
        toe_out_r=10.0,
        eval_pose=eval_sucateiro,
    ),
    "bio_alquimista": IdleProfile(
        class_id="bio_alquimista",
        model_stem="Class_01_BioAlquimista",
        summary_pt=(
            "Bio-Alquimista (O Mago — Desarmada): postura botânica centrada, mão direita "
            "erguida com palma aberta sentindo esporos luminosos e mão esquerda relaxada livre das pétalas."
        ),
        stance_half_x=0.160,
        foot_y_offset_l=-0.015,
        foot_y_offset_r=0.015,
        toe_out_l=9.0,
        toe_out_r=9.0,
        eval_pose=eval_bio_alquimista,
    ),
    "luminar": IdleProfile(
        class_id="luminar",
        model_stem="Class_02_Luminar",
        summary_pt=(
            "Luminar (A Sacerdotisa — Desarmada): coluna altiva sob os halos dourados, mãos "
            "aproximadas à frente em bênção estelar serena com palmas abertas e respiração majestosa."
        ),
        stance_half_x=0.155,
        foot_y_offset_l=-0.010,
        foot_y_offset_r=0.010,
        toe_out_l=8.5,
        toe_out_r=8.5,
        eval_pose=eval_luminar,
    ),
    "terraformador": IdleProfile(
        class_id="terraformador",
        model_stem="Class_03_Terraformador",
        summary_pt=(
            "Terraformador (A Imperatriz — Desarmado): base ampla enraizada, braços livres "
            "das folhas do quadril com palmas voltadas para o solo sentindo o pulso tectônico."
        ),
        stance_half_x=0.212,
        foot_y_offset_l=-0.014,
        foot_y_offset_r=0.014,
        toe_out_l=12.0,
        toe_out_r=12.0,
        eval_pose=eval_terraformador,
    ),
    "vanguarda": IdleProfile(
        class_id="vanguarda",
        model_stem="Class_04_Vanguarda",
        summary_pt=(
            "Vanguarda (O Imperador — Desarmado): bastião imperial de base larga e peito solar "
            "desobstruído, braços blindados firmes nas laterais em punhos serenos e respiração sólida."
        ),
        stance_half_x=0.225,
        foot_y_offset_l=-0.010,
        foot_y_offset_r=0.010,
        toe_out_l=13.0,
        toe_out_r=13.0,
        eval_pose=eval_vanguarda,
    ),
    "emissario": IdleProfile(
        class_id="emissario",
        model_stem="Class_05_Emissario",
        summary_pt=(
            "Emissário (O Hierofante — Desarmado): coluna aristocrática centrada diante do leque "
            "ciano, mão direita elevada em gesto retórico expressivo e mão esquerda composta junto à faixa."
        ),
        stance_half_x=0.180,
        foot_y_offset_l=-0.016,
        foot_y_offset_r=0.016,
        toe_out_l=10.0,
        toe_out_r=10.0,
        eval_pose=eval_emissario,
    ),
    "sintetizador": IdleProfile(
        class_id="sintetizador",
        model_stem="Class_06_Sintetizador",
        summary_pt=(
            "Sintetizador (Os Enamorados — Desarmado): postura musical graciosa centrada sobre "
            "os saltos, ambas as mãos flutuando à frente em regência harmônica contrapontística e leve balanço rítmico."
        ),
        stance_half_x=0.142,
        foot_y_offset_l=-0.018,
        foot_y_offset_r=0.018,
        toe_out_l=8.0,
        toe_out_r=8.0,
        eval_pose=eval_sintetizador,
    ),
}


def register_idles(registry: Dict[str, IdleProfile]) -> None:
    """Register all 7 Batch A1 unarmed idle profiles into the authoring registry."""
    for cid, profile in IDLE_PROFILES.items():
        registry[cid] = profile
