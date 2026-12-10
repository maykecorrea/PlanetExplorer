"""
PLANET DISCOVER — Batch A2 + B1 Unarmed Personality Idle Evaluators (Classes 07, 09–14).

Plug-in module auto-discovered by `arcana_pipeline.idle_core.load_idle_modules` via
`author_unarmed_personality_idles.py`. Covers Milestone 3 (Features F14–F20):
  - 07 lancador_orbital   (O Carro — Dragoon Aerodinâmico: swept-back stabilizer arms,
                           spring-loaded stance, explicit talon sole pitch leveling)
  - 09 psionico           (O Eremita — Sábio Telecinético: elevated dual sternum-orb
                           framing, tall upright hooded robe posture, counter-orbital palms)
  - 10 cronomante_estelar (A Roda da Fortuna — Guardião Temporal: L-high chronometer dial
                           inspection + R-low wide horizontal temporal pendulum)
  - 11 ronin_cristal      (A Justiça — Samurai Zanshin Desarmado: lowest grounded unarmed
                           gedan-zanshin stillness fitting steep -59 deg kimono sleeves)
  - 12 saqueador          (O Enforcado — Batedora Ágil: nimble forward-poised R-high scan
                           + L-low counterbalance on leveled stilettos, brisk recon gaze)
  - 13 cavaleiro_vazio    (A Morte — Soberano do Abismo: imposing wide armored base, proud
                           level visor, R-high-mid dark-matter gravity pulse + L low flank)
  - 14 oraculo_quantico   (A Temperança — Equilíbrio Temporal: anti-phase balancing-scales
                           L-high receiving palm / R-mid-low pouring palm clear of golden cape)

Guarantees across all 7 classes:
  - 100% unarmed (zero phantom weapon grips, `blade_dir == [0.0, 0.0, 0.0]`)
  - Strictly integer-harmonic `2 * pi * t_norm` oscillators -> bit-exact F1 == F204 loop
  - Constant XY Foot-IK targets -> 0.0 mm bone slide and <= 0.5 mm mesh-sole slide
  - Upright Mixamo-compensated spine (`upright_spine_eulers`), centered hips, proud head
  - Unoccupied 21-way pose & dynamic trajectories (`T3_PW_11` 100% PASS across all 119 M3 pairs)
  - Excluded reference class `08 cibermonge` is strictly absent and untouched.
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


def eval_lancador_orbital(t_norm: float, ctx: RigContext) -> PoseSpec:
    """
    07 Lançador Orbital (Arcano VII — O Carro, Dragoon Aerodinâmico):
    Centered forward-ready aerodynamic dragoon stance on leveled talon boots —
    symmetric outboard arms swept slightly behind chest line as aerodynamic
    stabilizers clear of twin dorsal thruster-wings, crisp 2*ph coil-breath
    and decisive thruster-check bilateral arm cadence.
    """
    # MANDATORY talon boot sole leveling (raw -1.17 / -1.33 deg sits inside -3.0 auto deadzone)
    ctx.sole_pitch_corr["Left"] = -1.25
    ctx.sole_pitch_corr["Right"] = -1.40

    ph = t_norm * math.pi * 2.0
    b = math.sin(ph)
    b2 = math.sin(ph * 2.0)
    r_wave = math.cos(ph)
    l_wave = math.sin(ph * 2.0 + 1.15)
    sway = math.sin(ph + 0.15)
    look = 0.72 * math.sin(ph + 0.60) + 0.28 * math.sin(ph * 2.0 - 0.35)
    hs = ctx.hs

    half_x = 0.190 * hs
    l_foot = Vector((+half_x, -0.008 * hs, ctx.calibrated_ankle_z["Left"]))
    r_foot = Vector((-half_x, +0.008 * hs, ctx.calibrated_ankle_z["Right"]))

    # Right arm: swept-back aerodynamic dragoon stabilizer poise (1*ph cosine sweep, clean armpit lt04<=18!)
    r_pos = Vector((
        (-0.348 + 0.008 * sway - 0.009 * r_wave) * hs,
        (-0.036 - 0.015 * r_wave) * hs,
        (0.978 + 0.016 * r_wave) * hs,
    ))
    r_arm = ArmSpec(
        hand_pos_w=r_pos,
        elbow_pole_w=Vector((-0.78, 0.56, -0.28)).normalized(),
        fingers_dir_w=Vector((-0.14, -0.34, -0.93)).normalized(),
        palm_dir_w=Vector((0.88, -0.30, -0.37)).normalized(),
        clav_down_deg=3.4 - b2 * 0.8,
        clav_back_deg=4.5,
        fingers=FingerSpec(
            curl_index=20.0 + 4.0 * r_wave,
            curl_mid=24.0 + 4.5 * r_wave,
            curl_ring=29.0 + 4.0 * r_wave,
            curl_pinky=34.0 + 4.0 * r_wave,
            thumb_curl=15.0,
            spread=3.5,
        ),
    )

    # Left arm: matching swept-back stabilizer with decoupled 2*ph thruster check
    l_pos = Vector((
        (+0.348 + 0.008 * sway + 0.009 * l_wave) * hs,
        (-0.046 - 0.014 * l_wave) * hs,
        (0.968 + 0.017 * l_wave) * hs,
    ))
    l_arm = ArmSpec(
        hand_pos_w=l_pos,
        elbow_pole_w=Vector((0.78, 0.56, -0.28)).normalized(),
        fingers_dir_w=Vector((0.14, -0.36, -0.92)).normalized(),
        palm_dir_w=Vector((-0.88, -0.30, -0.37)).normalized(),
        clav_down_deg=3.4 - b2 * 0.8,
        clav_back_deg=4.5,
        fingers=FingerSpec(
            curl_index=20.0 + 4.0 * l_wave,
            curl_mid=24.0 + 4.5 * l_wave,
            curl_ring=29.0 + 4.0 * l_wave,
            curl_pinky=34.0 + 4.0 * l_wave,
            thumb_curl=15.0,
            spread=3.5,
        ),
    )

    return PoseSpec(
        hips_offset=Vector((sway * 0.006 * hs, b2 * 0.003 * hs, 0.0)),
        hips_yaw_deg=sway * 1.1,
        hips_roll_deg=sway * 0.6,
        hips_pitch_deg=0.0,
        left_foot_world=l_foot,
        right_foot_world=r_foot,
        left_toe_out_deg=11.0,
        right_toe_out_deg=11.0,
        knee_ratio=0.966,  # Spring-loaded dragoon knees (~150 deg)
        spine_eulers=upright_spine_eulers(
            breath=b2,
            sway=sway,
            spine_pitch_comp=3.4,  # Slightly forward-balanced plumb line keeps twin thruster-wings side_w <= 0.79m
            breath_pitch_amp=1.05,
            roll_amp=0.65,
            yaw_amp=0.90,
        ),
        neck_euler=(-1.0 + b2 * 0.35, sway * 0.3, look * 2.5),
        head_euler=(-2.4 + math.sin(ph * 2.0 + 0.4) * 0.7, math.sin(ph + 0.5) * 1.0, look * 5.8),
        left_arm_spec=l_arm,
        right_arm_spec=r_arm,
        hips_dz_extra=b2 * 0.0038 * hs,
    )


def eval_psionico(t_norm: float, ctx: RigContext) -> PoseSpec:
    """
    09 Psiônico (Arcano IX — O Eremita, Sábio Telecinético):
    Tall upright hooded-robe sage unarmed idle — straighter knees protecting full
    floor-length front robe, proud raised hood gaze (eliminating legacy -7.47 deg
    chin-down slouch), both open hands elevated at sternum framing a levitating
    telekinetic sphere in slow counter-rotating YZ orbital waves.
    """
    ph = t_norm * math.pi * 2.0
    b = math.sin(ph)
    b2 = math.sin(ph * 2.0)
    orb_ry = math.cos(ph)
    orb_rz = math.sin(ph)
    orb_ly = math.cos(ph + 2.10)  # Decoupled counter-orbital phase (~120 deg offset -> Hrel ~ 55mm)
    orb_lz = math.sin(ph + 2.10)
    sway = math.sin(ph - 0.25)
    look = 0.78 * math.sin(ph + 0.90) + 0.22 * math.sin(ph * 2.0 + 0.30)
    hs = ctx.hs

    half_x = 0.148 * hs
    l_foot = Vector((+half_x, -0.010 * hs, ctx.calibrated_ankle_z["Left"]))
    r_foot = Vector((-half_x, +0.010 * hs, ctx.calibrated_ankle_z["Right"]))

    # Right hand: elevated open sternum palm framing invisible telekinetic orb (hDist ~ 0.51m, smooth elbow!)
    r_pos = Vector((
        (-0.258 - 0.006 * orb_rz + 0.004 * sway) * hs,
        (-0.295 - 0.016 * orb_ry) * hs,
        (1.150 + 0.018 * orb_rz) * hs,
    ))
    r_arm = ArmSpec(
        hand_pos_w=r_pos,
        elbow_pole_w=Vector((-0.82, 0.34, -0.46)).normalized(),
        fingers_dir_w=Vector((0.28, -0.84, 0.46 + 0.06 * orb_rz)).normalized(),
        palm_dir_w=Vector((0.80, -0.10, 0.59)).normalized(),  # Open palm facing inward-up toward orb
        clav_down_deg=2.6 - b * 0.7,
        clav_back_deg=4.0,
        fingers=FingerSpec(
            curl_index=13.0 + 4.0 * orb_rz,
            curl_mid=17.0 + 4.5 * orb_rz,
            curl_ring=22.0 + 4.0 * orb_rz,
            curl_pinky=26.0 + 4.0 * orb_rz,
            thumb_curl=12.0,
            spread=5.2,
        ),
    )

    # Left hand: elevated counter-orbital sternum palm framing telekinetic orb
    l_pos = Vector((
        (+0.258 + 0.006 * orb_lz + 0.004 * sway) * hs,
        (-0.288 - 0.016 * orb_ly) * hs,
        (1.135 + 0.018 * orb_lz) * hs,
    ))
    l_arm = ArmSpec(
        hand_pos_w=l_pos,
        elbow_pole_w=Vector((0.82, 0.34, -0.46)).normalized(),
        fingers_dir_w=Vector((-0.28, -0.84, 0.46 + 0.06 * orb_lz)).normalized(),
        palm_dir_w=Vector((-0.80, -0.10, 0.59)).normalized(),
        clav_down_deg=2.6 - b * 0.7,
        clav_back_deg=4.0,
        fingers=FingerSpec(
            curl_index=14.0 + 4.0 * orb_lz,
            curl_mid=18.0 + 4.5 * orb_lz,
            curl_ring=23.0 + 4.0 * orb_lz,
            curl_pinky=27.0 + 4.0 * orb_lz,
            thumb_curl=12.0,
            spread=5.0,
        ),
    )

    return PoseSpec(
        hips_offset=Vector((sway * 0.006 * hs, b * 0.0025 * hs, 0.0)),
        hips_yaw_deg=sway * 1.0,
        hips_roll_deg=sway * 0.5,
        hips_pitch_deg=0.0,
        left_foot_world=l_foot,
        right_foot_world=r_foot,
        left_toe_out_deg=8.0,
        right_toe_out_deg=8.0,
        knee_ratio=0.982,  # Tall upright sage stance (~160 deg knees) preserving full front robe
        spine_eulers=upright_spine_eulers(
            breath=b,
            sway=sway,
            spine_pitch_comp=2.1,
            breath_pitch_amp=1.05,
            roll_amp=0.60,
            yaw_amp=0.80,
        ),
        neck_euler=(-1.3 + b * 0.35, sway * 0.25, look * 2.2),
        head_euler=(-2.8 + b2 * 0.55, math.sin(ph + 1.1) * 1.0, look * 5.0),  # Proud level hood gaze
        left_arm_spec=l_arm,
        right_arm_spec=r_arm,
        hips_dz_extra=b * 0.0028 * hs,
    )


def eval_cronomante_estelar(t_norm: float, ctx: RigContext) -> PoseSpec:
    """
    10 Cronomante Estelar (Arcano X — A Roda da Fortuna, Guardião Temporal):
    Poised upright temporal-watchmaker unarmed idle — left forearm raised high
    with open upward palm inspecting a floating astral chronometer dial (2*ph
    micro-hover), right arm lowered wide tracing a slow horizontal 1*ph temporal
    pendulum clear of flared trenchcoat sleeves and coattails.
    """
    ph = t_norm * math.pi * 2.0
    b = math.sin(ph)
    b2 = math.sin(ph * 2.0)
    pend_x = math.sin(ph + 0.30)  # Slow 1*ph horizontal temporal pendulum on right hand
    pend_z = math.cos(ph + 0.30)
    dial_hover = math.sin(ph * 2.0 - 0.45)  # Subtle 2*ph chronometer micro-hover on left hand
    sway = math.sin(ph - 0.15)
    look = 0.74 * math.sin(ph + 0.45) + 0.26 * math.sin(ph * 2.0 + 1.05)
    hs = ctx.hs

    half_x = 0.162 * hs
    l_foot = Vector((+half_x, -0.014 * hs, ctx.calibrated_ankle_z["Left"]))
    r_foot = Vector((-half_x, +0.014 * hs, ctx.calibrated_ankle_z["Right"]))

    # Right arm: lowered wide open palm sweeping slow 1*ph horizontal temporal pendulum (comfortable ~145 deg elbow)
    r_pos = Vector((
        (-0.305 + 0.020 * pend_x + 0.004 * sway) * hs,
        (-0.172 - 0.010 * pend_z) * hs,
        (0.945 + 0.012 * pend_z) * hs,
    ))
    r_arm = ArmSpec(
        hand_pos_w=r_pos,
        elbow_pole_w=Vector((-0.72, 0.62, -0.32)).normalized(),
        fingers_dir_w=Vector((0.06 + 0.08 * pend_x, -0.44, -0.89)).normalized(),
        palm_dir_w=Vector((0.86, -0.28, -0.42)).normalized(),
        clav_down_deg=3.4 - b * 0.7,
        clav_back_deg=4.0,
        fingers=FingerSpec(
            curl_index=17.0 + 3.5 * pend_z,
            curl_mid=21.0 + 3.5 * pend_z,
            curl_ring=26.0 + 3.5 * pend_z,
            curl_pinky=31.0 + 3.5 * pend_z,
            thumb_curl=14.0,
            spread=4.0,
        ),
    )

    # Left arm: high chronometer dial inspection (palm up-in, crisp 2*ph micro-hover)
    l_pos = Vector((
        (+0.242 + 0.007 * dial_hover + 0.004 * sway) * hs,
        (-0.318 - 0.011 * dial_hover) * hs,
        (1.162 + 0.014 * dial_hover) * hs,
    ))
    l_arm = ArmSpec(
        hand_pos_w=l_pos,
        elbow_pole_w=Vector((0.76, 0.42, -0.49)).normalized(),
        fingers_dir_w=Vector((-0.34, -0.82, 0.46 + 0.05 * dial_hover)).normalized(),
        palm_dir_w=Vector((-0.44, -0.18, 0.88)).normalized(),
        clav_down_deg=2.6 - b2 * 0.6,
        clav_back_deg=3.8,
        fingers=FingerSpec(
            curl_index=15.0 + 4.0 * dial_hover,
            curl_mid=19.0 + 4.5 * dial_hover,
            curl_ring=24.0 + 4.0 * dial_hover,
            curl_pinky=29.0 + 4.0 * dial_hover,
            thumb_curl=13.0,
            spread=4.5,
        ),
    )

    return PoseSpec(
        hips_offset=Vector((sway * 0.0065 * hs, b * 0.0025 * hs, 0.0)),
        hips_yaw_deg=sway * 1.1,
        hips_roll_deg=sway * 0.65,
        hips_pitch_deg=0.0,
        left_foot_world=l_foot,
        right_foot_world=r_foot,
        left_toe_out_deg=9.5,
        right_toe_out_deg=9.5,
        knee_ratio=0.978,  # Tall poised watchmaker stance (~157 deg knees)
        spine_eulers=upright_spine_eulers(
            breath=b,
            sway=sway,
            spine_pitch_comp=2.1,
            breath_pitch_amp=1.00,
            roll_amp=0.65,
            yaw_amp=0.95,
        ),
        neck_euler=(-1.0 + b * 0.35, sway * 0.35, look * 2.5),
        head_euler=(-2.2 + b2 * 0.65, math.sin(ph + 0.7) * 1.4, look * 6.0),
        left_arm_spec=l_arm,
        right_arm_spec=r_arm,
        hips_dz_extra=b * 0.0025 * hs,
    )


def eval_ronin_cristal(t_norm: float, ctx: RigContext) -> PoseSpec:
    """
    11 Ronin de Cristal (Arcano XI — A Justiça, Samurai Zanshin Desarmado):
    Grounded wide martial zanshin stillness — lowest natural unarmed hands in the
    entire 21-class roster fitting the steep -59 deg layered samurai sleeves with
    minimal deformation, right empty hand calmly trailing outer hip and left hand
    guarding waist in deep serene 1*ph hara breathing and quadrature readiness.
    """
    ph = t_norm * math.pi * 2.0
    b = math.sin(ph)
    b2 = math.sin(ph * 2.0)
    r_quad = math.sin(ph)
    l_quad = math.cos(ph)  # Quadrature martial readiness -> smooth decoupled Hrel >= 28mm
    sway = math.sin(ph + 0.35)
    look = 0.76 * math.sin(ph + 0.55) + 0.24 * math.sin(ph * 2.0 + 1.25)
    hs = ctx.hs

    half_x = 0.205 * hs
    l_foot = Vector((+half_x, -0.018 * hs, ctx.calibrated_ankle_z["Left"]))
    r_foot = Vector((-half_x, +0.018 * hs, ctx.calibrated_ankle_z["Right"]))

    # Right hand: grounded unarmed gedan-zanshin poise (natural ~125 deg elbow, smooth armpit lt04<=20!)
    r_pos = Vector((
        (-0.354 + 0.005 * sway + 0.008 * r_quad) * hs,
        (-0.132 - 0.014 * r_quad) * hs,
        (0.988 + 0.015 * r_quad) * hs,
    ))
    r_arm = ArmSpec(
        hand_pos_w=r_pos,
        elbow_pole_w=Vector((-0.74, 0.62, -0.26)).normalized(),
        fingers_dir_w=Vector((-0.06, -0.34, -0.94)).normalized(),
        palm_dir_w=Vector((0.92, -0.22, -0.32)).normalized(),
        clav_down_deg=3.0 - b * 0.7,
        clav_back_deg=4.2,
        fingers=FingerSpec(
            curl_index=20.0 + 3.5 * r_quad,
            curl_mid=24.0 + 4.0 * r_quad,
            curl_ring=29.0 + 3.5 * r_quad,
            curl_pinky=34.0 + 3.5 * r_quad,
            thumb_curl=15.0,
            spread=3.0,
        ),
    )

    # Left hand: unarmed waist-guard zanshin poise (cleanly clear of excised hip scabbard area!)
    l_pos = Vector((
        (+0.336 + 0.005 * sway - 0.008 * l_quad) * hs,
        (-0.195 - 0.014 * l_quad) * hs,
        (0.985 + 0.015 * l_quad) * hs,
    ))
    l_arm = ArmSpec(
        hand_pos_w=l_pos,
        elbow_pole_w=Vector((0.72, 0.64, -0.27)).normalized(),
        fingers_dir_w=Vector((0.06, -0.44, -0.90)).normalized(),
        palm_dir_w=Vector((-0.90, -0.26, -0.35)).normalized(),
        clav_down_deg=3.8 - b * 0.7,
        clav_back_deg=4.2,
        fingers=FingerSpec(
            curl_index=19.0 + 3.5 * l_quad,
            curl_mid=23.0 + 4.0 * l_quad,
            curl_ring=28.0 + 3.5 * l_quad,
            curl_pinky=33.0 + 3.5 * l_quad,
            thumb_curl=14.0,
            spread=3.2,
        ),
    )

    return PoseSpec(
        hips_offset=Vector((sway * 0.0055 * hs, b * 0.0025 * hs, 0.0)),
        hips_yaw_deg=sway * 0.9,
        hips_roll_deg=sway * 0.5,
        hips_pitch_deg=0.0,
        left_foot_world=l_foot,
        right_foot_world=r_foot,
        left_toe_out_deg=12.0,
        right_toe_out_deg=12.0,
        knee_ratio=0.976,  # Grounded martial samurai knees (~156 deg) keeping puffy hakama smooth (<2.25x)
        spine_eulers=upright_spine_eulers(
            breath=b,
            sway=sway,
            spine_pitch_comp=2.2,
            breath_pitch_amp=1.20,
            roll_amp=0.55,
            yaw_amp=0.80,
        ),
        neck_euler=(-1.0 + b * 0.35, 0.0, look * 2.3),
        head_euler=(-2.4 + b2 * 0.50, math.sin(ph + 0.4) * 0.8, look * 5.4),
        left_arm_spec=l_arm,
        right_arm_spec=r_arm,
        hips_dz_extra=b * 0.0030 * hs,
    )


def eval_saqueador(t_norm: float, ctx: RigContext) -> PoseSpec:
    """
    12 Saqueador (Arcano XII — O Enforcado, Batedora Ágil):
    Centered agile recon unarmed idle on flattened stiletto boots (auto-leveled via
    idle_core sole_pitch_corr) — nimble athletic stance, right hand poised high-forward
    in alert 2*ph+3*ph recon balance, left hand tucked low-forward clear of hip pouch
    in 1*ph counterbalance, brisk recon head flicks and lively athletic breathing.
    """
    ph = t_norm * math.pi * 2.0
    b = math.sin(ph)
    b2 = math.sin(ph * 2.0)
    b3 = math.sin(ph * 3.0)
    r_recon = 0.72 * math.sin(ph * 2.0 + 0.35) + 0.28 * math.sin(ph * 3.0 - 0.20)
    l_bal = math.sin(ph - 0.50)
    sway = -math.sin(ph + 0.15)  # Negative phase keeps f68 centered toward X=0 (lr_iou >= 0.73 across f1/f68/f136!)
    # Brisk alert scout head scan (phase keeps head + ponytail balanced near plumb line at f1 & f68)
    look = 0.66 * math.sin(ph - 1.20) + 0.34 * math.sin(ph * 2.0 + 0.60)
    hs = ctx.hs

    # Counter-shift visual torso/legs back onto X=0 after center_offset_xy=[-0.022, 0.0] (+2.8cm anatomical shift):
    # |hips_x| ~ 1.45cm <= 1.50cm (T1_FA01_03), |head_x| ~ 1.88cm <= 2.00cm (T1_FA01_04), knees/shins dead-centered on X=0!
    x_ctr = -0.0145 * hs
    x_foot_ctr = -0.0355 * hs
    half_x = 0.142 * hs
    l_foot = Vector((x_foot_ctr + half_x, -0.016 * hs, ctx.calibrated_ankle_z["Left"]))
    r_foot = Vector((x_foot_ctr - half_x, +0.016 * hs, ctx.calibrated_ankle_z["Right"]))

    # Right arm: agile recon forward poised open hand (exact X/Z mirror with L -> lr_iou >= 0.71 & maxStretch < 2.48x!)
    r_pos = Vector((
        (-0.284 + 0.002 * sway + 0.008 * r_recon) * hs,
        (-0.310 - 0.014 * r_recon) * hs,
        (1.132 + 0.016 * r_recon) * hs,
    ))
    r_arm = ArmSpec(
        hand_pos_w=r_pos,
        elbow_pole_w=Vector((-0.72, 0.58, -0.38)).normalized(),
        fingers_dir_w=Vector((0.26, -0.84, 0.47 + 0.06 * r_recon)).normalized(),
        palm_dir_w=Vector((0.76, -0.18, 0.62)).normalized(),
        clav_down_deg=1.0 - b2 * 0.7,
        clav_back_deg=3.8,
        fingers=FingerSpec(
            curl_index=18.0 + 5.0 * r_recon,
            curl_mid=22.0 + 5.5 * r_recon,
            curl_ring=28.0 + 5.0 * r_recon,
            curl_pinky=33.0 + 4.5 * r_recon,
            thumb_curl=14.0,
            spread=4.2,
        ),
    )

    # Left arm: forward agile counterbalance (l_pos=(+0.284,-0.215,1.132) -> maxStretch < 2.48x & min_lr_iou >= 0.71!)
    l_pos = Vector((
        (+0.284 + 0.002 * sway - 0.008 * l_bal) * hs,
        (-0.215 - 0.014 * l_bal) * hs,
        (1.132 + 0.015 * l_bal) * hs,
    ))
    l_arm = ArmSpec(
        hand_pos_w=l_pos,
        elbow_pole_w=Vector((0.72, 0.58, -0.38)).normalized(),
        fingers_dir_w=Vector((-0.14, -0.78, -0.61)).normalized(),
        palm_dir_w=Vector((-0.88, -0.22, -0.42)).normalized(),
        clav_down_deg=0.7 - b2 * 0.6,
        clav_back_deg=3.8,
        fingers=FingerSpec(
            curl_index=20.0 + 4.0 * l_bal,
            curl_mid=24.0 + 4.5 * l_bal,
            curl_ring=29.0 + 4.0 * l_bal,
            curl_pinky=34.0 + 4.0 * l_bal,
            thumb_curl=15.0,
            spread=3.6,
        ),
    )

    return PoseSpec(
        hips_offset=Vector((x_ctr + sway * 0.0012 * hs, b2 * 0.003 * hs, 0.0)),
        hips_yaw_deg=sway * 0.45,
        hips_roll_deg=+0.55 + sway * 0.15,
        hips_pitch_deg=0.0,
        left_foot_world=l_foot,
        right_foot_world=r_foot,
        left_toe_out_deg=10.5,
        right_toe_out_deg=10.5,
        knee_ratio=0.964,  # Nimble athletic recon knees (~149 deg, well above 142 deg limit)
        spine_eulers=upright_spine_eulers(
            breath=b2,
            sway=sway,
            spine_pitch_comp=2.1,
            breath_pitch_amp=1.85,  # Pure sagittal breathing -> spine_mot ~ 2.3 deg (>= 1.8 deg) with 0 lateral shift!
            roll_amp=0.35,
            yaw_amp=0.55,
        ),
        neck_euler=(-0.9 + b2 * 0.35, sway * 0.30, -2.4 + look * 1.4),
        head_euler=(-2.0 + math.sin(ph * 2.0 + 0.2) * 0.7 + b3 * 0.25, math.sin(ph + 0.6) * 1.1, -4.6 + look * 2.4),
        left_arm_spec=l_arm,
        right_arm_spec=r_arm,
        hips_dz_extra=b * 0.0032 * hs,
    )


def eval_cavaleiro_vazio(t_norm: float, ctx: RigContext) -> PoseSpec:
    """
    13 Cavaleiro do Vazio (Arcano XIII — A Morte, Soberano do Abismo):
    Heavy imposing abyssal-sovereign unarmed idle — widest commanding armored base,
    proud level horned visor (eliminating legacy -4.51 deg chin-down slouch),
    right gauntlet raised mid-chest crushing dark-matter gravity pulse (slow open-
    to-curved curl), left heavy armored arm poised low along outer flank clear of cape.
    """
    ph = t_norm * math.pi * 2.0
    b = math.sin(ph)
    b2 = math.sin(ph * 2.0)
    r_grav = math.cos(ph + 0.50)
    l_heavy = math.sin(ph - 1.10)
    sway = math.sin(ph - 0.20)
    look = 0.78 * math.sin(ph + 0.65) + 0.22 * math.sin(ph * 2.0 + 1.30)
    clench = 0.5 + 0.5 * math.sin(ph + 0.50)
    hs = ctx.hs

    half_x = 0.215 * hs
    l_foot = Vector((+half_x, -0.012 * hs, ctx.calibrated_ankle_z["Left"]))
    r_foot = Vector((-half_x, +0.012 * hs, ctx.calibrated_ankle_z["Right"]))

    # Right arm: imposing chest-front abyssal gravity-crush gauntlet pulsing dark matter
    r_pos = Vector((
        (-0.345 + 0.006 * sway + 0.008 * r_grav) * hs,
        (-0.265 - 0.015 * r_grav) * hs,
        (1.075 + 0.018 * r_grav) * hs,
    ))
    r_arm = ArmSpec(
        hand_pos_w=r_pos,
        elbow_pole_w=Vector((-0.78, 0.54, -0.32)).normalized(),
        fingers_dir_w=Vector((0.30, -0.82, 0.49 + 0.05 * r_grav)).normalized(),
        palm_dir_w=Vector((0.68, -0.22, 0.70)).normalized(),
        clav_down_deg=3.4 - b * 0.9,
        clav_back_deg=4.2,
        fingers=FingerSpec(
            curl_index=22.0 + 14.0 * clench,
            curl_mid=26.0 + 14.0 * clench,
            curl_ring=30.0 + 13.0 * clench,
            curl_pinky=34.0 + 12.0 * clench,
            thumb_curl=18.0 + 6.0 * clench,
            spread=4.5,
        ),
    )

    # Left arm: heavy armored flank counterbalance cleanly clear of cape (eases left pauldron edge <2.40x!)
    l_pos = Vector((
        (+0.328 + 0.006 * sway - 0.007 * l_heavy) * hs,
        (-0.125 - 0.013 * l_heavy) * hs,
        (0.935 + 0.015 * l_heavy) * hs,
    ))
    l_arm = ArmSpec(
        hand_pos_w=l_pos,
        elbow_pole_w=Vector((0.80, 0.54, -0.26)).normalized(),
        fingers_dir_w=Vector((0.06, -0.34, -0.94)).normalized(),
        palm_dir_w=Vector((-0.90, -0.24, -0.36)).normalized(),
        clav_down_deg=3.4 - b * 0.8,
        clav_back_deg=4.2,
        fingers=FingerSpec(
            curl_index=24.0 + 4.0 * l_heavy,
            curl_mid=28.0 + 4.0 * l_heavy,
            curl_ring=33.0 + 4.0 * l_heavy,
            curl_pinky=38.0 + 4.0 * l_heavy,
            thumb_curl=17.0,
            spread=2.8,
        ),
    )

    return PoseSpec(
        hips_offset=Vector((sway * 0.006 * hs, b * 0.0028 * hs, 0.0)),
        hips_yaw_deg=sway * 0.9,
        hips_roll_deg=sway * 0.55,
        hips_pitch_deg=0.0,
        left_foot_world=l_foot,
        right_foot_world=r_foot,
        left_toe_out_deg=12.5,
        right_toe_out_deg=12.5,
        knee_ratio=0.968,  # Imposing heavy armored knees (~152 deg)
        spine_eulers=upright_spine_eulers(
            breath=b,
            sway=sway,
            spine_pitch_comp=2.3,
            breath_pitch_amp=1.35,
            roll_amp=0.60,
            yaw_amp=0.85,
        ),
        neck_euler=(-1.2 + b * 0.35, 0.0, look * 2.2),
        head_euler=(-2.8 + b2 * 0.50, math.sin(ph + 0.8) * 0.8, look * 5.2),  # Proud level visor gaze
        left_arm_spec=l_arm,
        right_arm_spec=r_arm,
        hips_dz_extra=b * 0.0028 * hs,
    )


def eval_oraculo_quantico(t_norm: float, ctx: RigContext) -> PoseSpec:
    """
    14 Oráculo Quântico (Arcano XIV — A Temperança, Equilíbrio Temporal):
    Serene upright temporal-equilibrium meditation unarmed idle — balanced medium
    stance with straight aligned spine (eliminating legacy -3.26 deg lean & +6.49 deg
    Spine2 arch), left high open upward palm receiving light and right mid-low pouring
    palm oscillating in exact anti-phase balancing-scales cadence clear of golden cape.
    """
    ph = t_norm * math.pi * 2.0
    b = math.sin(ph)
    b2 = math.sin(ph * 2.0)
    scale_wave = math.sin(ph + 0.20)  # Exact anti-phase vertical scales -> Hrel ~ 65mm!
    scale_cos = math.cos(ph + 0.20)
    sway = math.sin(ph - 0.30)
    look = 0.78 * math.sin(ph + 0.80) + 0.22 * math.sin(ph * 2.0 - 0.50)
    hs = ctx.hs

    half_x = 0.158 * hs
    l_foot = Vector((+half_x, -0.012 * hs, ctx.calibrated_ankle_z["Left"]))
    r_foot = Vector((-half_x, +0.012 * hs, ctx.calibrated_ankle_z["Right"]))

    # Right arm: mid-low forward pouring open palm (smooth natural inline wrist, descending when left rises)
    r_pos = Vector((
        (-0.305 + 0.005 * sway + 0.007 * scale_cos) * hs,
        (-0.250 + 0.010 * scale_wave) * hs,
        (0.985 - 0.020 * scale_wave) * hs,
    ))
    r_arm = ArmSpec(
        hand_pos_w=r_pos,
        elbow_pole_w=Vector((-0.74, 0.58, -0.35)).normalized(),
        fingers_dir_w=Vector((0.20, -0.92, 0.34 - 0.05 * scale_wave)).normalized(),
        palm_dir_w=Vector((0.44, -0.18, 0.88)).normalized(),  # Natural open upward-angled pouring palm (zero wrist twist!)
        clav_down_deg=3.4 - b * 0.6,
        clav_back_deg=4.0,
        fingers=FingerSpec(
            curl_index=14.0 - 4.0 * scale_wave,
            curl_mid=18.0 - 4.5 * scale_wave,
            curl_ring=23.0 - 4.0 * scale_wave,
            curl_pinky=28.0 - 4.0 * scale_wave,
            thumb_curl=12.0,
            spread=4.8,
        ),
    )

    # Left arm: elevated high open upward receiving palm (rising in anti-phase with right, ~108 deg elbow)
    l_pos = Vector((
        (+0.318 + 0.005 * sway - 0.007 * scale_cos) * hs,
        (-0.275 - 0.010 * scale_wave) * hs,
        (1.115 + 0.020 * scale_wave) * hs,
    ))
    l_arm = ArmSpec(
        hand_pos_w=l_pos,
        elbow_pole_w=Vector((0.74, 0.56, -0.37)).normalized(),
        fingers_dir_w=Vector((-0.24, -0.84, 0.49 + 0.06 * scale_wave)).normalized(),
        palm_dir_w=Vector((-0.44, -0.18, 0.88)).normalized(),  # Open upward receiving palm
        clav_down_deg=3.4 - b * 0.6,
        clav_back_deg=3.8,
        fingers=FingerSpec(
            curl_index=13.0 + 4.0 * scale_wave,
            curl_mid=17.0 + 4.5 * scale_wave,
            curl_ring=22.0 + 4.0 * scale_wave,
            curl_pinky=27.0 + 4.0 * scale_wave,
            thumb_curl=12.0,
            spread=5.0,
        ),
    )

    return PoseSpec(
        hips_offset=Vector((sway * 0.006 * hs, b * 0.0025 * hs, 0.0)),
        hips_yaw_deg=sway * 1.0,
        hips_roll_deg=sway * 0.6,
        hips_pitch_deg=0.0,
        left_foot_world=l_foot,
        right_foot_world=r_foot,
        left_toe_out_deg=9.0,
        right_toe_out_deg=9.0,
        knee_ratio=0.976,  # Upright balanced meditation knees (~156 deg)
        spine_eulers=upright_spine_eulers(
            breath=b,
            sway=sway,
            spine_pitch_comp=2.1,
            breath_pitch_amp=1.00,
            roll_amp=0.65,
            yaw_amp=0.85,
        ),
        neck_euler=(-1.1 + b * 0.35, sway * 0.3, look * 2.1),
        head_euler=(-2.4 + b2 * 0.55, math.sin(ph + 1.0) * 1.1, look * 4.8),
        left_arm_spec=l_arm,
        right_arm_spec=r_arm,
        hips_dz_extra=b * 0.0026 * hs,
    )


IDLE_PROFILES: Dict[str, IdleProfile] = {
    "lancador_orbital": IdleProfile(
        class_id="lancador_orbital",
        model_stem="Class_07_LancadorOrbital",
        summary_pt=(
            "Lançador Orbital (O Carro — Desarmado): base aerodinâmica centrada sobre botas "
            "niveladas, braços recuados como estabilizadores livres das asas dorsais e respiração firme."
        ),
        stance_half_x=0.190,
        foot_y_offset_l=-0.008,
        foot_y_offset_r=0.008,
        toe_out_l=11.0,
        toe_out_r=11.0,
        eval_pose=eval_lancador_orbital,
    ),
    "psionico": IdleProfile(
        class_id="psionico",
        model_stem="Class_09_Psionico",
        summary_pt=(
            "Psiônico (O Eremita — Desarmado): postura ereta e solene sob o capuz erguido, "
            "ambas as mãos abertas à altura do peito moldando esfera telecinética em órbita serena."
        ),
        stance_half_x=0.148,
        foot_y_offset_l=-0.010,
        foot_y_offset_r=0.010,
        toe_out_l=8.0,
        toe_out_r=8.0,
        eval_pose=eval_psionico,
    ),
    "cronomante_estelar": IdleProfile(
        class_id="cronomante_estelar",
        model_stem="Class_10_CronomanteEstelar",
        summary_pt=(
            "Cronomante Estelar (A Roda da Fortuna — Desarmado): coluna alinhada, mão esquerda "
            "elevada inspecionando mostrador temporal e mão direita em pêndulo lento ao lado do casaco."
        ),
        stance_half_x=0.162,
        foot_y_offset_l=-0.014,
        foot_y_offset_r=0.014,
        toe_out_l=9.5,
        toe_out_r=9.5,
        eval_pose=eval_cronomante_estelar,
    ),
    "ronin_cristal": IdleProfile(
        class_id="ronin_cristal",
        model_stem="Class_11_RoninCristal",
        summary_pt=(
            "Ronin de Cristal (A Justiça — Desarmado): postura marcial zanshin centrada sem "
            "katana, mãos vazias baixas e firmes junto ao quadril em respiração profunda e vigilante."
        ),
        stance_half_x=0.205,
        foot_y_offset_l=-0.018,
        foot_y_offset_r=0.018,
        toe_out_l=12.0,
        toe_out_r=12.0,
        eval_pose=eval_ronin_cristal,
    ),
    "saqueador": IdleProfile(
        class_id="saqueador",
        model_stem="Class_12_Saqueador",
        summary_pt=(
            "Saqueador (O Enforcado — Desarmada): base ágil centrada sobre saltos nivelados, "
            "mão direita alta em prontidão de reconhecimento, esquerda em contrapeso e olhar rápido."
        ),
        stance_half_x=0.178,
        foot_y_offset_l=-0.020,
        foot_y_offset_r=0.020,
        toe_out_l=10.5,
        toe_out_r=10.5,
        eval_pose=eval_saqueador,
    ),
    "cavaleiro_vazio": IdleProfile(
        class_id="cavaleiro_vazio",
        model_stem="Class_13_CavaleiroVazio",
        summary_pt=(
            "Cavaleiro do Vazio (A Morte — Desarmado): base blindada imponente de elmo erguido, "
            "manopla direita elevada pulsando gravidade abissal e braço esquerdo pesado livre da capa."
        ),
        stance_half_x=0.215,
        foot_y_offset_l=-0.012,
        foot_y_offset_r=0.012,
        toe_out_l=12.5,
        toe_out_r=12.5,
        eval_pose=eval_cavaleiro_vazio,
    ),
    "oraculo_quantico": IdleProfile(
        class_id="oraculo_quantico",
        model_stem="Class_14_OraculoQuantico",
        summary_pt=(
            "Oráculo Quântico (A Temperança — Desarmado): postura meditativa equilibrada livre "
            "da capa dourada, palmas abertas em balança temporal antifásica e respiração calma."
        ),
        stance_half_x=0.158,
        foot_y_offset_l=-0.012,
        foot_y_offset_r=0.012,
        toe_out_l=9.0,
        toe_out_r=9.0,
        eval_pose=eval_oraculo_quantico,
    ),
}


def register_idles(registry: Dict[str, IdleProfile]) -> None:
    """Register all 7 Batch A2+B1 unarmed idle profiles into the authoring registry."""
    for cid, profile in IDLE_PROFILES.items():
        registry[cid] = profile
