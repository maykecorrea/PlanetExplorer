"""
Milestone 4 — Batch B2 Unarmed Natural Idle Evaluators (Classes 15–21)
======================================================================
Auto-discovered by `arcana_pipeline.idle_core.load_idle_modules()` via
`idles_batch_*.py` exposing `IDLE_PROFILES: Dict[str, IdleProfile]`.

Seven unmistakably distinct, lore-faithful unarmed 204-frame periodic Foot-IK
idles (zero phantom weapons, `blade_dir = [0, 0, 0]`, `0.0 mm` foot slide,
proud gaze `head_pitch <= 0.0 deg`, upright spine, natural knees 145..168 deg):

  - 15 arcanista_plasma  : Broad 0.37m stance, R-HIGH pulsing elemental claw +
                           wide L-LOW counterbalance, volatile double-beat breath
  - 16 atirador_fotons   : Square 0.35m tactical sentinel stance, R relaxed at
                           thigh + L steady mid-low waist readiness (zero rifle!),
                           shallow calm sniper breath + dwell-plateau horizon scan
  - 17 tecela_neon       : Narrow 0.29m dancer stance (stiletto sole pitch leveled),
                           graceful forward-arcing ballerina arms (`|X|~0.458m`,
                           `front_w<=1.07m`) in anti-phase figure-8 ribbon wave
  - 18 espectro_fase     : Grounded athletic 0.35m shinobi stance, deepest knees
                           (146..150 deg), subtle forward-ready balance, BOTH hands
                           low & forward clear of lower-back scabbards (>=28cm),
                           whisper-quiet breath & crisp shadow-watcher head flicks
  - 19 invocador_cosmico : Stately 0.31m stance (left heel rocker leveled), ONLY
                           L-HIGH ceremonial solar-blessing palm in Batch B2 +
                           R-LOW open receptive arm clear of draped solar cloak,
                           majestic breath & dignified slow solar sweep
  - 20 holografico       : Sleek upright 0.33m stance (straightest knees 155..159),
                           R-HIGH flat palm-DOWN horizontal calibration scan +
                           L poised cleanly at side, curious out-of-phase head roll
  - 21 nucleo_primordial : Widest 0.39m commanding sovereign stance, lowered heroic
                           open-chest arms (`|X|~0.375m, Z~0.96m`, `front_w<=1.02m`)
                           clear of pauldrons & royal blue cape, slowest 1-cycle
                           monolithic imperial breath & regal gaze sweep

`08 cibermonge` is strictly excluded and absent from this module.
"""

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


def eval_arcanista_plasma(t_norm: float, ctx: RigContext) -> PoseSpec:
    """
    Class 15 — Arcanista de Plasma (Arcano XV: O Diabo — Destruidor Elemental):
    Broad power stance, right hand raised low-chest pulsing charged elemental claw,
    left arm flared wide in counterbalance clear of horned pauldrons & long coat,
    volatile double-beat deep chest breathing and sharp predatory scan.
    """
    ph = t_norm * math.pi * 2.0
    b = math.sin(ph)
    b2 = math.sin(ph * 2.0)
    pulse = 0.70 * math.sin(ph * 2.0 - 0.50) + 0.30 * math.sin(ph * 3.0 + 0.40)
    sway = math.sin(ph + 0.20)
    look = 0.72 * math.sin(ph + 0.85) + 0.28 * math.sin(ph * 2.0 - 0.40)
    hs = ctx.hs

    half_x = 0.185 * hs
    l_foot = Vector((+half_x, -0.015 * hs, ctx.calibrated_ankle_z["Left"]))
    r_foot = Vector((-half_x, +0.015 * hs, ctx.calibrated_ankle_z["Right"]))

    # Right hand: elevated chest-level volatile plasma claw (palm up-in, pulsing curl)
    r_pos = Vector((
        (-0.245 + 0.007 * sway) * hs,
        (-0.255 - 0.014 * pulse) * hs,
        (1.035 + 0.018 * pulse) * hs,
    ))
    r_arm = ArmSpec(
        hand_pos_w=r_pos,
        elbow_pole_w=Vector((-0.74, 0.58, -0.34)).normalized(),
        fingers_dir_w=Vector((0.28, -0.84, 0.46 + 0.06 * pulse)).normalized(),
        palm_dir_w=Vector((0.55, -0.22, 0.80)).normalized(),
        clav_down_deg=3.2 - b2 * 1.1,
        clav_back_deg=4.2,
        fingers=FingerSpec(
            curl_index=32.0 + 8.0 * pulse,
            curl_mid=36.0 + 8.0 * pulse,
            curl_ring=40.0 + 7.5 * pulse,
            curl_pinky=44.0 + 7.0 * pulse,
            thumb_curl=22.0 + 4.5 * pulse,
            spread=5.5,
        ),
    )

    # Left hand: wide flared low counterbalance clear of spiked pauldrons & coat
    l_pos = Vector((
        (+0.310 + 0.006 * sway) * hs,
        (-0.115 + 0.009 * b2) * hs,
        (0.915 - 0.012 * b2) * hs,
    ))
    l_arm = ArmSpec(
        hand_pos_w=l_pos,
        elbow_pole_w=Vector((0.76, 0.58, -0.28)).normalized(),
        fingers_dir_w=Vector((-0.08, -0.36, -0.93)).normalized(),
        palm_dir_w=Vector((-0.90, -0.22, -0.36)).normalized(),
        clav_down_deg=3.5 - b2 * 0.9,
        clav_back_deg=4.2,
        fingers=FingerSpec(
            curl_index=24.0 + 4.0 * b2,
            curl_mid=29.0 + 4.0 * b2,
            curl_ring=34.0 + 4.0 * b2,
            curl_pinky=38.0 + 4.0 * b2,
            thumb_curl=18.0,
            spread=3.5,
        ),
    )

    return PoseSpec(
        hips_offset=Vector((sway * 0.008 * hs, b2 * 0.003 * hs, 0.0)),
        hips_yaw_deg=sway * 1.4,
        hips_roll_deg=sway * 0.9,
        hips_pitch_deg=0.0,
        left_foot_world=l_foot,
        right_foot_world=r_foot,
        left_toe_out_deg=12.0,
        right_toe_out_deg=12.0,
        knee_ratio=0.970,
        spine_eulers=upright_spine_eulers(
            breath=b2,
            sway=sway,
            spine_pitch_comp=2.2,
            breath_pitch_amp=1.30,
            roll_amp=0.85,
            yaw_amp=1.0,
        ),
        neck_euler=(-0.9 + b2 * 0.35, sway * 0.4, look * 2.8),
        head_euler=(-2.0 + math.sin(ph * 2.0 + 0.3) * 0.8, math.sin(ph + 0.5) * 1.1, look * 6.8),
        left_arm_spec=l_arm,
        right_arm_spec=r_arm,
        hips_dz_extra=b * 0.0030 * hs,
    )


def eval_atirador_fotons(t_norm: float, ctx: RigContext) -> PoseSpec:
    """
    Class 16 — Atirador de Fótons (Arcano XVI: A Torre — Sentinela Fotônica):
    Square 0-deg front-aligned sentinel stance, relaxed free right arm along thigh,
    left hand steady at outer waist readiness (zero cross-chest rifle stance!),
    calm shallow sniper breathing and dwell-plateau horizon scan.
    """
    # Gentle heel leveling for high-arch armored boots (brings heelZ from 4.2mm down to ~1.3mm)
    ctx.sole_pitch_corr["Left"] = -1.0
    ctx.sole_pitch_corr["Right"] = -1.0

    ph = t_norm * math.pi * 2.0
    b = math.sin(ph)
    b2 = math.sin(ph * 2.0)
    b2_lag = math.sin(ph * 2.0 - 0.85)
    sway = math.sin(ph - 0.15)
    # Dwell-plateau optical horizon scan (slight 3rd harmonic flattens peaks)
    scan = 0.82 * math.sin(ph + 0.40) + 0.18 * math.sin(ph * 3.0 + 1.20)
    hs = ctx.hs

    half_x = 0.172 * hs
    l_foot = Vector((+half_x, -0.005 * hs, ctx.calibrated_ankle_z["Left"]))
    r_foot = Vector((-half_x, +0.005 * hs, ctx.calibrated_ankle_z["Right"]))

    # Right arm: naturally lowered along outer right thigh with soft inline neutral wrist (zero scarecrow/droop!)
    # Mirror-balanced |X| and elbow pole with left arm so front/back silhouette stays symmetrical against left golden wing.
    r_pos = Vector((
        (-0.274 + 0.0020 * sway) * hs,
        (-0.145 - 0.011 * b2) * hs,
        (0.944 + 0.014 * b2) * hs,
    ))
    r_arm = ArmSpec(
        hand_pos_w=r_pos,
        elbow_pole_w=Vector((-0.58, 0.76, -0.29)).normalized(),
        fingers_dir_w=Vector((0.06, -0.44, -0.89)).normalized(),
        palm_dir_w=Vector((0.94, -0.16, -0.30)).normalized(),
        clav_down_deg=3.4 - b2 * 0.5,
        clav_back_deg=4.0,
        fingers=FingerSpec(
            curl_index=20.0 + 2.5 * b2,
            curl_mid=24.0 + 2.5 * b2,
            curl_ring=29.0 + 2.5 * b2,
            curl_pinky=34.0 + 2.5 * b2,
            thumb_curl=14.0,
            spread=2.2,
        ),
    )

    # Left arm: composed waist/hip-level sentinel readiness (strictly outboard of wing, zero cross-chest rifle!)
    l_pos = Vector((
        (+0.274 + 0.0020 * sway) * hs,
        (-0.175 - 0.014 * b) * hs,
        (0.948 + 0.015 * b2_lag) * hs,
    ))
    l_arm = ArmSpec(
        hand_pos_w=l_pos,
        elbow_pole_w=Vector((0.58, 0.76, -0.29)).normalized(),
        fingers_dir_w=Vector((-0.07, -0.54, -0.84)).normalized(),
        palm_dir_w=Vector((-0.94, -0.20, -0.28)).normalized(),
        clav_down_deg=3.2 - b2 * 0.5,  # Calm left clavicle keeps golden left wing pristine
        clav_back_deg=4.0,
        fingers=FingerSpec(
            curl_index=18.0 + 2.5 * b2_lag,
            curl_mid=22.0 + 2.5 * b2_lag,
            curl_ring=27.0 + 2.5 * b2_lag,
            curl_pinky=32.0 + 2.5 * b2_lag,
            thumb_curl=14.0,
            spread=2.8,
        ),
    )

    return PoseSpec(
        hips_offset=Vector((sway * 0.0020 * hs, b2 * 0.002 * hs, 0.0)),
        hips_yaw_deg=sway * 0.35,
        hips_roll_deg=sway * 0.25,
        hips_pitch_deg=0.0,
        left_foot_world=l_foot,
        right_foot_world=r_foot,
        left_toe_out_deg=9.0,
        right_toe_out_deg=9.0,
        knee_ratio=0.974,
        spine_eulers=upright_spine_eulers(
            breath=b2,
            sway=sway,
            spine_pitch_comp=2.1,
            breath_pitch_amp=1.95,
            roll_amp=0.35,
            yaw_amp=0.50,
        ),
        neck_euler=(-0.9 + b2 * 0.25, sway * 0.15, scan * 2.6),
        head_euler=(-2.2 + math.sin(ph * 2.0 + 0.2) * 0.5, math.sin(ph + 0.8) * 0.45, scan * 6.8),
        left_arm_spec=l_arm,
        right_arm_spec=r_arm,
        hips_dz_extra=b * 0.0020 * hs,
    )


def eval_tecela_neon(t_norm: float, ctx: RigContext) -> PoseSpec:
    """
    Class 17 — Tecelã de Néon (Arcano XVII: A Estrela — Dançarina da Entropia):
    Narrow centered dancer base with stiletto heels leveled flat, BOTH arms held
    in a graceful forward-arcing ballerina frame (`|X| ~ 0.458m, Y ~ -0.220m,
    Z ~ 1.105..1.115m`, `front_w <= 1.07m`) with softly extended elbows (~122..142 deg)
    preserving 3D waist-to-wrist silk veil tension in anti-phase figure-8 waves.
    """
    # MANDATORY stiletto heel pitch correction (raw rest slope -2.31/-2.77 deg sits inside -3.0 auto deadband)
    ctx.sole_pitch_corr["Left"] = -2.4
    ctx.sole_pitch_corr["Right"] = -2.6

    ph = t_norm * math.pi * 2.0
    b = math.sin(ph)
    b2 = math.sin(ph * 2.0)
    sway = math.sin(ph + 0.25)
    wave_r = math.sin(ph + 0.45)
    wave_l = math.sin(ph + math.pi + 0.45)
    fig8_r = math.sin(ph * 2.0 + 0.45)
    fig8_l = math.sin(ph * 2.0 + math.pi + 0.45)
    look = 0.78 * math.sin(ph + 0.65) + 0.22 * math.sin(ph * 2.0 + 0.20)
    hs = ctx.hs

    half_x = 0.145 * hs
    l_foot = Vector((+half_x, -0.012 * hs, ctx.calibrated_ankle_z["Left"]))
    r_foot = Vector((-half_x, +0.012 * hs, ctx.calibrated_ankle_z["Right"]))

    # Both arms in graceful forward-extended ballerina palm-down ribbon-dancer frame (anti-phase figure-8 wave;
    # |X|=0.458m, Y=-0.220m, Z=1.115m keeps front_w <= 1.06m, veil lt04 <= 5, and maxStretch <= 2.05x!)
    r_pos = Vector((
        (-0.458 + 0.010 * sway + 0.008 * fig8_r) * hs,
        (-0.220 - 0.015 * wave_r) * hs,
        (1.115 + 0.020 * wave_r) * hs,
    ))
    r_arm = ArmSpec(
        hand_pos_w=r_pos,
        elbow_pole_w=Vector((-0.62, 0.58, -0.52)).normalized(),
        fingers_dir_w=Vector((-0.42, -0.74, -0.52 + 0.07 * wave_r)).normalized(),
        palm_dir_w=Vector((0.28, -0.46, -0.84)).normalized(),  # Natural graceful palm-down (0 veil torque!)
        clav_down_deg=2.5 - b2 * 0.7,
        clav_back_deg=3.5,
        fingers=FingerSpec(
            curl_index=10.0 + 3.5 * wave_r,
            curl_mid=14.0 + 3.5 * wave_r,
            curl_ring=19.0 + 3.5 * wave_r,
            curl_pinky=23.0 + 3.5 * wave_r,
            thumb_curl=10.0,
            spread=6.0,
        ),
    )

    l_pos = Vector((
        (+0.458 + 0.010 * sway + 0.008 * fig8_l) * hs,
        (-0.220 - 0.015 * wave_l) * hs,
        (1.105 + 0.020 * wave_l) * hs,
    ))
    l_arm = ArmSpec(
        hand_pos_w=l_pos,
        elbow_pole_w=Vector((0.62, 0.58, -0.52)).normalized(),
        fingers_dir_w=Vector((0.42, -0.74, -0.52 + 0.07 * wave_l)).normalized(),
        palm_dir_w=Vector((-0.28, -0.46, -0.84)).normalized(),  # Natural graceful palm-down (0 veil torque!)
        clav_down_deg=2.5 - b2 * 0.7,
        clav_back_deg=3.5,
        fingers=FingerSpec(
            curl_index=10.0 + 3.5 * wave_l,
            curl_mid=14.0 + 3.5 * wave_l,
            curl_ring=19.0 + 3.5 * wave_l,
            curl_pinky=23.0 + 3.5 * wave_l,
            thumb_curl=10.0,
            spread=6.0,
        ),
    )

    return PoseSpec(
        hips_offset=Vector((sway * 0.012 * hs, b2 * 0.004 * hs, 0.0)),
        hips_yaw_deg=sway * 2.0,
        hips_roll_deg=sway * 1.6,
        hips_pitch_deg=0.0,
        left_foot_world=l_foot,
        right_foot_world=r_foot,
        left_toe_out_deg=12.0,
        right_toe_out_deg=12.0,
        knee_ratio=0.976,
        spine_eulers=upright_spine_eulers(
            breath=b2,
            sway=sway,
            spine_pitch_comp=2.1,
            breath_pitch_amp=0.85,
            roll_amp=1.35,
            yaw_amp=1.40,
        ),
        neck_euler=(-1.0 + b2 * 0.35, -0.9 * sway, look * 2.4),
        head_euler=(-2.2 + math.sin(ph * 2.0 + 0.4) * 0.8, -1.8 * sway + math.sin(ph * 2.0) * 0.6, look * 5.4),
        left_arm_spec=l_arm,
        right_arm_spec=r_arm,
        hips_dz_extra=b * 0.0030 * hs,
    )


def eval_espectro_fase(t_norm: float, ctx: RigContext) -> PoseSpec:
    """
    Class 18 — Espectro de Fase (Arcano XVIII: A Lua — Assassino Lunar):
    Grounded athletic shinobi stance with deepest knees (`146..150 deg`) and
    subtle forward-ready upright balance, BOTH empty hands held low & forward
    in staggered martial shadow guard (`|X| ~ 0.30..0.31m, Y ~ -0.195..-0.215m,
    Z ~ 0.96..1.02m`, >= 28cm clear of crossed lower-back scabbards!), elusive
    lateral glide & crisp stealth head flicks.
    """
    # Subtle toe-down sole leveling brings slightly raised tabi toes (2.56mm) flush (<=1.5mm) while keeping heels at 0.4mm
    ctx.sole_pitch_corr["Left"] = +0.55
    ctx.sole_pitch_corr["Right"] = +0.60

    ph = t_norm * math.pi * 2.0
    b = math.sin(ph)
    b2 = math.sin(ph * 2.0)
    glide = math.sin(ph - 0.30)
    # Crisp shadow-watcher saccade feel
    scan = 0.68 * math.sin(ph + 0.70) + 0.32 * math.sin(ph * 2.0 + 0.85)
    hs = ctx.hs

    half_x = 0.175 * hs
    l_foot = Vector((+half_x, -0.020 * hs, ctx.calibrated_ankle_z["Left"]))
    r_foot = Vector((-half_x, +0.020 * hs, ctx.calibrated_ankle_z["Right"]))

    # Right hand: low forward staggered martial shadow guard (inside Frame-20 reach & >=28cm clear of scabbards!)
    r_pos = Vector((
        (-0.310 + 0.012 * glide + 0.008 * b2) * hs,
        (-0.215 - 0.014 * b2) * hs,
        (0.960 + 0.016 * b2) * hs,
    ))
    r_arm = ArmSpec(
        hand_pos_w=r_pos,
        elbow_pole_w=Vector((-0.68, 0.64, -0.36)).normalized(),
        fingers_dir_w=Vector((0.14, -0.82, -0.55)).normalized(),
        palm_dir_w=Vector((0.88, -0.18, -0.44)).normalized(),
        clav_down_deg=3.2 - b * 0.6,
        clav_back_deg=3.5,
        fingers=FingerSpec(
            curl_index=24.0 + 3.5 * b2,
            curl_mid=28.0 + 3.5 * b2,
            curl_ring=33.0 + 3.5 * b2,
            curl_pinky=37.0 + 3.5 * b2,
            thumb_curl=17.0,
            spread=3.8,
        ),
    )

    # Left hand: staggered slightly higher forward counter-guard (distinct rhythm from right & from Class 16!)
    l_pos = Vector((
        (+0.300 + 0.010 * glide - 0.008 * b) * hs,
        (-0.195 - 0.015 * b) * hs,
        (1.020 + 0.018 * b) * hs,
    ))
    l_arm = ArmSpec(
        hand_pos_w=l_pos,
        elbow_pole_w=Vector((0.68, 0.64, -0.36)).normalized(),
        fingers_dir_w=Vector((-0.18, -0.84, -0.51)).normalized(),
        palm_dir_w=Vector((-0.88, -0.18, -0.44)).normalized(),
        clav_down_deg=3.6 - b * 0.6,
        clav_back_deg=3.8,
        fingers=FingerSpec(
            curl_index=18.0 + 3.0 * b2,
            curl_mid=22.0 + 3.0 * b2,
            curl_ring=27.0 + 3.0 * b2,
            curl_pinky=31.0 + 3.0 * b2,
            thumb_curl=15.0,
            spread=3.2,
        ),
    )

    return PoseSpec(
        hips_offset=Vector((glide * 0.013 * hs, b2 * 0.003 * hs, 0.0)),
        hips_yaw_deg=glide * 1.7,
        hips_roll_deg=glide * 0.8,
        hips_pitch_deg=0.0,
        left_foot_world=l_foot,
        right_foot_world=r_foot,
        left_toe_out_deg=11.0,
        right_toe_out_deg=11.0,
        knee_ratio=0.962,  # Athletic grounded shinobi knees (~146..151 deg)
        spine_eulers=upright_spine_eulers(
            breath=b,
            sway=glide,
            spine_pitch_comp=2.85,  # Subtle forward-ready upright balance
            breath_pitch_amp=0.70,
            roll_amp=0.75,
            yaw_amp=1.05,
        ),
        neck_euler=(-0.7 + b * 0.25, glide * 0.35, scan * 3.4),
        head_euler=(-1.6 + math.sin(ph * 2.0 + 0.5) * 0.55, math.sin(ph + 0.3) * 0.9, scan * 8.6),
        left_arm_spec=l_arm,
        right_arm_spec=r_arm,
        hips_dz_extra=b * 0.0022 * hs,
    )


def eval_invocador_cosmico(t_norm: float, ctx: RigContext) -> PoseSpec:
    """
    Class 19 — Invocador Cósmico (Arcano XIX: O Sol — Arauto das Constelações):
    Tall stately solar-herald stance with leveled boots, ONLY class in Batch B2
    with LEFT hand raised high in ceremonial solar-blessing palm (palm up-in,
    gentle celestial ellipse), right arm open & receptive clear of draped cloak,
    majestic ceremonial breathing and dignified slow solar gaze sweep.
    """
    # MANDATORY boot heel rocker correction (raw left heel 5.0mm / -1.77 deg sits inside -3.0 auto deadband)
    ctx.sole_pitch_corr["Left"] = -1.75
    ctx.sole_pitch_corr["Right"] = -1.20

    ph = t_norm * math.pi * 2.0
    b = math.sin(ph)
    b2 = math.sin(ph * 2.0)
    b2_lag = math.sin(ph * 2.0 - 0.50)
    orbit_x = math.cos(ph + 0.40)
    orbit_z = math.sin(ph + 0.40)
    sway = math.sin(ph + 0.15)
    look = math.sin(ph + 0.80)
    hs = ctx.hs

    half_x = 0.155 * hs
    l_foot = Vector((+half_x, -0.010 * hs, ctx.calibrated_ankle_z["Left"]))
    r_foot = Vector((-half_x, +0.010 * hs, ctx.calibrated_ankle_z["Right"]))

    # Left hand: RAISED ceremonial solar-blessing palm (up-in, slow celestial ellipse;
    # tucked cleanly to +0.345m so front_w <= 0.96m while preserving regal solar invocation!)
    l_pos = Vector((
        (+0.345 + 0.014 * orbit_x) * hs,
        (-0.245 - 0.012 * b2) * hs,
        (1.215 + 0.020 * orbit_z) * hs,
    ))
    l_arm = ArmSpec(
        hand_pos_w=l_pos,
        elbow_pole_w=Vector((0.58, 0.56, -0.59)).normalized(),
        fingers_dir_w=Vector((-0.22, -0.84, 0.50 + 0.06 * orbit_z)).normalized(),
        palm_dir_w=Vector((-0.42, -0.24, 0.87)).normalized(),
        clav_down_deg=2.2 - b2 * 0.7,
        clav_back_deg=3.6,
        fingers=FingerSpec(
            curl_index=12.0 + 3.5 * b2_lag,
            curl_mid=16.0 + 3.5 * b2_lag,
            curl_ring=20.0 + 3.5 * b2_lag,
            curl_pinky=24.0 + 3.5 * b2_lag,
            thumb_curl=11.0,
            spread=4.8,
        ),
    )

    # Right hand: forward-receptive ceremonial counterweight with open palm & zero wrist droop (<0.4x<=19!)
    r_pos = Vector((
        (-0.370 + 0.007 * sway) * hs,
        (-0.280 - 0.011 * b2_lag) * hs,
        (1.115 + 0.016 * b2) * hs,
    ))
    r_arm = ArmSpec(
        hand_pos_w=r_pos,
        elbow_pole_w=Vector((-0.62, 0.56, -0.55)).normalized(),
        fingers_dir_w=Vector((-0.08, -0.92, -0.38)).normalized(),
        palm_dir_w=Vector((0.72, -0.26, 0.64)).normalized(),
        clav_down_deg=2.6 - b2 * 0.6,
        clav_back_deg=3.8,
        fingers=FingerSpec(
            curl_index=15.0 + 3.0 * b2,
            curl_mid=19.0 + 3.0 * b2,
            curl_ring=24.0 + 3.0 * b2,
            curl_pinky=28.0 + 3.0 * b2,
            thumb_curl=12.0,
            spread=4.2,
        ),
    )

    return PoseSpec(
        hips_offset=Vector((sway * 0.0075 * hs, b2 * 0.003 * hs, 0.0)),
        hips_yaw_deg=sway * 1.1,
        hips_roll_deg=sway * 0.7,
        hips_pitch_deg=0.0,
        left_foot_world=l_foot,
        right_foot_world=r_foot,
        left_toe_out_deg=12.0,
        right_toe_out_deg=12.0,
        knee_ratio=0.974,
        spine_eulers=upright_spine_eulers(
            breath=b2,
            sway=sway,
            spine_pitch_comp=2.1,
            breath_pitch_amp=1.05,
            roll_amp=0.65,
            yaw_amp=0.85,
        ),
        neck_euler=(-1.1 + b2 * 0.30, sway * 0.35, look * 1.9),
        head_euler=(-2.4 + math.sin(ph * 2.0 + 0.3) * 0.55, math.sin(ph + 0.6) * 0.85, look * 4.5),
        left_arm_spec=l_arm,
        right_arm_spec=r_arm,
        hips_dz_extra=b * 0.0028 * hs,
    )


def eval_holografico(t_norm: float, ctx: RigContext) -> PoseSpec:
    """
    Class 20 — Holográfico (Arcano XX: O Julgamento — Espelho Quântico):
    Sleek centered upright stance with straightest knees (`155..159 deg`),
    right hand raised forward in flat palm-DOWN horizontal calibration scan,
    left arm poised cleanly at side, rhythmic light-pulse & curious out-of-phase
    holographic head roll micro-scans.
    """
    ph = t_norm * math.pi * 2.0
    b = math.sin(ph)
    b2 = math.sin(ph * 2.0)
    scan_x = math.sin(ph + 0.35)
    scan_z = math.sin(ph * 2.0 - 0.30)
    sway = math.sin(ph - 0.10)
    look = 0.70 * math.sin(ph + 0.50) + 0.30 * math.sin(ph * 2.0 + 1.10)
    head_tilt = math.cos(ph + 0.25)  # Out-of-phase curious holographic tilt
    hs = ctx.hs

    half_x = 0.165 * hs
    l_foot = Vector((+half_x, -0.008 * hs, ctx.calibrated_ankle_z["Left"]))
    r_foot = Vector((-half_x, +0.008 * hs, ctx.calibrated_ankle_z["Right"]))

    # Right hand: flat palm-DOWN forward calibration scan sweeping horizontally along X
    # (kept cleanly outboard so forearm stays smoothly outside torso envelope & <0.4x<=15!)
    r_pos = Vector((
        (-0.310 + 0.022 * scan_x) * hs,
        (-0.275 - 0.008 * b2) * hs,
        (1.065 + 0.012 * scan_z) * hs,
    ))
    r_arm = ArmSpec(
        hand_pos_w=r_pos,
        elbow_pole_w=Vector((-0.76, 0.56, -0.34)).normalized(),
        fingers_dir_w=Vector((-0.14 + 0.08 * scan_x, -0.96, -0.22)).normalized(),
        palm_dir_w=Vector((0.35, -0.15, -0.92)).normalized(),  # Comfortable flat palm-down pronation
        clav_down_deg=2.8 - b2 * 0.6,
        clav_back_deg=3.8,
        fingers=FingerSpec(
            curl_index=10.0 + 2.0 * scan_z,
            curl_mid=12.0 + 2.0 * scan_z,
            curl_ring=16.0 + 2.0 * scan_z,
            curl_pinky=20.0 + 2.0 * scan_z,
            thumb_curl=11.0,
            spread=3.0,
        ),
    )

    # Left arm: sleek cyber-arm cleanly poised outboard at hip/side
    l_pos = Vector((
        (+0.415 + 0.006 * sway) * hs,
        (-0.140 - 0.007 * b2) * hs,
        (1.055 + 0.011 * b2) * hs,
    ))
    l_arm = ArmSpec(
        hand_pos_w=l_pos,
        elbow_pole_w=Vector((0.72, 0.64, -0.26)).normalized(),
        fingers_dir_w=Vector((-0.06, -0.24, -0.97)).normalized(),
        palm_dir_w=Vector((-0.94, -0.18, -0.28)).normalized(),
        clav_down_deg=3.4 - b2 * 0.5,
        clav_back_deg=4.0,
        fingers=FingerSpec(
            curl_index=18.0 + 2.5 * b2,
            curl_mid=22.0 + 2.5 * b2,
            curl_ring=26.0 + 2.5 * b2,
            curl_pinky=31.0 + 2.5 * b2,
            thumb_curl=14.0,
            spread=2.2,
        ),
    )

    return PoseSpec(
        hips_offset=Vector((sway * 0.0085 * hs, b2 * 0.0025 * hs, 0.0)),
        hips_yaw_deg=sway * 1.2,
        hips_roll_deg=sway * 0.6,
        hips_pitch_deg=0.0,
        left_foot_world=l_foot,
        right_foot_world=r_foot,
        left_toe_out_deg=9.0,
        right_toe_out_deg=9.0,
        knee_ratio=0.980,  # Straightest sleek upright stance (~158..165 deg)
        spine_eulers=upright_spine_eulers(
            breath=b2,
            sway=sway,
            spine_pitch_comp=2.1,
            breath_pitch_amp=0.85,
            roll_amp=0.60,
            yaw_amp=0.85,
        ),
        neck_euler=(-0.9 + b2 * 0.30, head_tilt * 0.9, look * 2.8),
        head_euler=(-1.9 + math.sin(ph * 2.0 + 0.5) * 0.65, head_tilt * 2.6, look * 7.0),
        left_arm_spec=l_arm,
        right_arm_spec=r_arm,
        hips_dz_extra=b * 0.0022 * hs,
    )


def eval_nucleo_primordial(t_norm: float, ctx: RigContext) -> PoseSpec:
    """
    Class 21 — Núcleo Primordial (Arcano XXI: O Mundo — Soberano Primordial):
    Widest commanding 0.39m heroic stance, lowered mirror-balanced sovereign arms
    (`|X| ~ 0.375m, Y ~ -0.160m, Z ~ 0.960m`, `front_w <= 1.02m`) opening the
    imperial chest clear of rounded pauldrons & royal blue trailing cape,
    slowest 1-cycle monolithic imperial breathing and regal slow gaze sweep.
    """
    ph = t_norm * math.pi * 2.0
    b = math.sin(ph)  # Slowest 1-cycle monolithic imperial breath over 6.80s
    b_r = math.sin(ph - 0.30)  # Gentle bilateral phase offset prevents robotic lockstep
    b_l = math.sin(ph - 1.25)
    b2_r = math.sin(ph * 2.0 + 0.35)
    b2_l = math.sin(ph * 2.0 - 0.85)
    sway = math.sin(ph + 0.25)
    look = math.sin(ph + 0.60)
    hs = ctx.hs

    half_x = 0.195 * hs  # Widest commanding sovereign stance (0.39m)
    l_foot = Vector((+half_x, -0.010 * hs, ctx.calibrated_ankle_z["Left"]))
    r_foot = Vector((-half_x, +0.010 * hs, ctx.calibrated_ankle_z["Right"]))

    # Lowered commanding heroic sovereign arms with natural organic bilateral breathing lag
    # (|X|=0.375m, Y=-0.185m, Z=0.980m -> arm_angle >= 46 deg, front_w <= 0.98m, zero scarecrow T-pose!)
    r_pos = Vector((
        (-0.375 + 0.006 * sway + 0.006 * b2_r) * hs,
        (-0.185 - 0.014 * b_r) * hs,
        (0.980 + 0.018 * b_r) * hs,
    ))
    r_arm = ArmSpec(
        hand_pos_w=r_pos,
        elbow_pole_w=Vector((-0.68, 0.64, -0.36)).normalized(),
        fingers_dir_w=Vector((-0.14, -0.54, -0.83)).normalized(),
        palm_dir_w=Vector((0.88, -0.34, -0.33)).normalized(),
        clav_down_deg=3.0 - b * 0.9,
        clav_back_deg=4.2,
        fingers=FingerSpec(
            curl_index=18.0 + 3.5 * b_r,
            curl_mid=22.0 + 3.5 * b_r,
            curl_ring=27.0 + 3.5 * b_r,
            curl_pinky=32.0 + 3.5 * b_r,
            thumb_curl=14.0,
            spread=3.8,
        ),
    )

    l_pos = Vector((
        (+0.375 + 0.006 * sway - 0.006 * b2_l) * hs,
        (-0.185 - 0.014 * b_l) * hs,
        (0.980 + 0.018 * b_l) * hs,
    ))
    l_arm = ArmSpec(
        hand_pos_w=l_pos,
        elbow_pole_w=Vector((0.68, 0.64, -0.36)).normalized(),
        fingers_dir_w=Vector((0.14, -0.54, -0.83)).normalized(),
        palm_dir_w=Vector((-0.88, -0.34, -0.33)).normalized(),
        clav_down_deg=3.0 - b * 0.9,
        clav_back_deg=4.2,
        fingers=FingerSpec(
            curl_index=18.0 + 3.5 * b_l,
            curl_mid=22.0 + 3.5 * b_l,
            curl_ring=27.0 + 3.5 * b_l,
            curl_pinky=32.0 + 3.5 * b_l,
            thumb_curl=14.0,
            spread=3.8,
        ),
    )

    return PoseSpec(
        hips_offset=Vector((sway * 0.006 * hs, b * 0.0025 * hs, 0.0)),
        hips_yaw_deg=sway * 1.0,
        hips_roll_deg=sway * 0.6,
        hips_pitch_deg=0.0,
        left_foot_world=l_foot,
        right_foot_world=r_foot,
        left_toe_out_deg=11.0,
        right_toe_out_deg=11.0,
        knee_ratio=0.972,
        spine_eulers=upright_spine_eulers(
            breath=b,
            sway=sway,
            spine_pitch_comp=2.2,
            breath_pitch_amp=1.65,
            roll_amp=0.85,
            yaw_amp=1.15,
        ),
        neck_euler=(-1.0 + b * 0.30, sway * 0.25, look * 2.1),
        head_euler=(-2.2 + math.sin(ph + 0.3) * 0.5, math.sin(ph + 0.9) * 0.6, look * 5.0),
        left_arm_spec=l_arm,
        right_arm_spec=r_arm,
        hips_dz_extra=b * 0.0032 * hs,
    )


IDLE_PROFILES: Dict[str, IdleProfile] = {
    "arcanista_plasma": IdleProfile(
        class_id="arcanista_plasma",
        model_stem="Class_15_ArcanistaPlasma",
        summary_pt=(
            "Base ampla de poder desarmada, mão direita à frente pulsando "
            "plasma elemental e braço esquerdo em contrapeso firme."
        ),
        stance_half_x=0.185,
        foot_y_offset_l=-0.015,
        foot_y_offset_r=+0.015,
        toe_out_l=12.0,
        toe_out_r=12.0,
        eval_pose=eval_arcanista_plasma,
    ),
    "atirador_fotons": IdleProfile(
        class_id="atirador_fotons",
        model_stem="Class_16_AtiradorFotons",
        summary_pt=(
            "Postura quadrada de sentinela fotônica desarmada, braços livres "
            "relaxados, respiração controlada e varredura precisa do horizonte."
        ),
        stance_half_x=0.172,
        foot_y_offset_l=-0.005,
        foot_y_offset_r=+0.005,
        toe_out_l=9.0,
        toe_out_r=9.0,
        eval_pose=eval_atirador_fotons,
    ),
    "tecela_neon": IdleProfile(
        class_id="tecela_neon",
        model_stem="Class_17_TecelaNeon",
        summary_pt=(
            "Dança fluida centrada com os braços abertos em moldura baixa-média "
            "preservando os véus de fibra óptica em balanço contínuo."
        ),
        stance_half_x=0.145,
        foot_y_offset_l=-0.012,
        foot_y_offset_r=+0.012,
        toe_out_l=12.0,
        toe_out_r=12.0,
        eval_pose=eval_tecela_neon,
    ),
    "espectro_fase": IdleProfile(
        class_id="espectro_fase",
        model_stem="Class_18_EspectroFase",
        summary_pt=(
            "Base atlética aterrada de assassino lunar desarmado, mãos baixas "
            "à frente livres das bainhas dorsais e olhar atento."
        ),
        stance_half_x=0.175,
        foot_y_offset_l=-0.020,
        foot_y_offset_r=+0.020,
        toe_out_l=11.0,
        toe_out_r=11.0,
        eval_pose=eval_espectro_fase,
    ),
    "invocador_cosmico": IdleProfile(
        class_id="invocador_cosmico",
        model_stem="Class_19_InvocadorCosmico",
        summary_pt=(
            "Postura solar cerimonial altiva e centrada, mão esquerda erguida "
            "em bênção astral e braço direito aberto livre do manto."
        ),
        stance_half_x=0.155,
        foot_y_offset_l=-0.010,
        foot_y_offset_r=+0.010,
        toe_out_l=12.0,
        toe_out_r=12.0,
        eval_pose=eval_invocador_cosmico,
    ),
    "holografico": IdleProfile(
        class_id="holografico",
        model_stem="Class_20_Holografico",
        summary_pt=(
            "Postura esguia de espelho quântico desarmado, mão direita em "
            "varredura horizontal de calibração e inclinações curiosas da cabeça."
        ),
        stance_half_x=0.165,
        foot_y_offset_l=-0.008,
        foot_y_offset_r=+0.008,
        toe_out_l=9.0,
        toe_out_r=9.0,
        eval_pose=eval_holografico,
    ),
    "nucleo_primordial": IdleProfile(
        class_id="nucleo_primordial",
        model_stem="Class_21_NucleoPrimordial",
        summary_pt=(
            "Presença soberana primordial simétrica em base ampla, braços "
            "abertos livres da capa e respiração imperial cadenciada."
        ),
        stance_half_x=0.195,
        foot_y_offset_l=-0.010,
        foot_y_offset_r=+0.010,
        toe_out_l=11.0,
        toe_out_r=11.0,
        eval_pose=eval_nucleo_primordial,
    ),
}
