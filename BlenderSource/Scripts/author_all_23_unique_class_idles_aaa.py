"""
PLANET DISCOVER — Authoring AAA de 23 Posturas Idle Únicas por Classe
(22 Classes Arcanas + 23ª Classe Secreta `arconte_eter`).

Gera 23 animações FBX Humanoid 100% únicas e inconfundíveis em:
  Game/Assets/Resources/Animations/Hero/Idle_Authored_<classId>.fbx

Garantias técnicas (compatíveis com todos os .fbx.meta existentes):
  - Rig fonte exato de cada classe (`Class_XX_*.fbx`, e `Class_21_NucleoPrimordial.fbx`
    para `arconte_eter`) garantindo 100% de paridade com `CopyFromOtherAvatar`.
  - Frame 0 = T-Pose canônica (`CONSTANT`), Take `Scene` = Frames 1..204 @ 30 FPS
    (`LINEAR`, `key_step=1`, `simplify=0.0`, fechamento bit-exato F204 == F1).
  - Foot-IK analítico de 2 ossos com 0.0 mm de deslize ósseo e calibração em 2
    iterações na malha deformada (solas assentadas em Z ≈ 0 mm).
  - Arm-IK hinge-neutral (72% antebraço / 28% punho, clamp <= 34° no punho,
    proteção anti-clipping de torso e 30 ossos de dedos posados por classe).
  - Verificação binária pós-export (`verify_exported_fbx_binary`) em 23/23 FBXs.
  - Renderização automática de contact sheet 6×4 (`class_idles_23_contact_sheet.png`)
    para auditoria visual obrigatória das 23 silhuetas lado a lado.
"""

from __future__ import annotations

import json
import math
import os
import sys
from typing import Any, Callable, Dict, List, Optional, Tuple

import bpy
import numpy as np
from mathutils import Matrix, Quaternion, Vector

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
REPO_ROOT = os.path.abspath(os.path.join(SCRIPT_DIR, "..", ".."))
if SCRIPT_DIR not in sys.path:
    sys.path.insert(0, SCRIPT_DIR)

from arcana_pipeline.idle_core import (
    FPS,
    FRAME_END,
    FRAME_START,
    FRAME_TPOSE,
    W_B,
    W_D,
    W_F,
    W_L,
    W_R,
    W_U,
    ArmSpec,
    FingerSpec,
    PoseSpec,
    RigContext,
    _eval_deformed_world_verts,
    _measure_foot_sole_z,
    rot_axis_deg,
    upright_spine_eulers,
    verify_exported_fbx_binary,
)

CLASSES_DIR = os.path.join(REPO_ROOT, "Game", "Assets", "Resources", "Models", "Characters", "Classes")
OUT_ANIM_DIR = os.path.join(REPO_ROOT, "Game", "Assets", "Resources", "Animations", "Hero")

ARTIFACT_DIR = os.environ.get(
    "PLANET_ARTIFACT_DIR",
    "/home/antigravity/.gemini/jetski/brain/v1/default/jetski_remote_agents_3p_devbox/983b108c-e908-451b-a069-fa2ba65ec636",
)
CONTACT_SHEET_PATH = os.path.join(ARTIFACT_DIR, "class_idles_23_contact_sheet.png")
SCRATCH_RENDERS_DIR = os.path.join(ARTIFACT_DIR, "scratch", "class_idles_23_renders")


# ---------------------------------------------------------------------------
# Helpers geométricos para posar no referencial do tronco rotacionado (yaw)
# ---------------------------------------------------------------------------


def _rot_z_vec(v: Vector, deg: float) -> Vector:
    if abs(deg) < 1e-6:
        return v.copy()
    return rot_axis_deg(W_U, deg) @ v


def _torso_pt(
    ctx: RigContext,
    x_loc: float,
    y_loc: float,
    z_abs: float,
    hips_xy: Tuple[float, float],
    yaw_deg: float,
) -> Vector:
    """Converte ponto (x_loc, y_loc) relativo ao tronco com `yaw_deg` em coordenadas de mundo."""
    r = _rot_z_vec(Vector((x_loc, y_loc, 0.0)), yaw_deg)
    return Vector((hips_xy[0] + r.x, hips_xy[1] + r.y, z_abs))


def _torso_dir(x: float, y: float, z: float, yaw_deg: float) -> Vector:
    return _rot_z_vec(Vector((x, y, z)), yaw_deg).normalized()


def _landmarks(ctx: RigContext) -> Dict[str, float]:
    """Lê alturas reais do esqueleto importado para proporcionalidade 100% limpa."""
    hips_z = float(ctx.rest_world["mixamorig:Hips"].translation.z)
    sh_z = 0.5 * (
        float(ctx.rest_world["mixamorig:LeftArm"].translation.z)
        + float(ctx.rest_world["mixamorig:RightArm"].translation.z)
    )
    head_z = float(ctx.rest_world["mixamorig:Head"].translation.z)
    sp1_z = float(ctx.rest_world["mixamorig:Spine1"].translation.z)
    sp2_z = float(ctx.rest_world["mixamorig:Spine2"].translation.z)
    arm_reach = 0.5 * (
        ctx.bone_len["mixamorig:LeftArm"]
        + ctx.bone_len["mixamorig:LeftForeArm"]
        + ctx.bone_len["mixamorig:RightArm"]
        + ctx.bone_len["mixamorig:RightForeArm"]
    )
    return {
        "hips": hips_z,
        "waist": sp1_z,
        "chest": sp2_z,
        "sh": sh_z,
        "head": head_z,
        "reach": arm_reach,
        "hs": ctx.hs,
    }


def _make_spine(
    breath: float,
    sway: float,
    pitch_comp: float = 2.0,
    breath_amp: float = 0.9,
    roll_bias: float = 0.0,
    yaw_bias: float = 0.0,
    roll_amp: float = 0.8,
    yaw_amp: float = 1.0,
) -> Dict[str, Tuple[float, float, float]]:
    base = upright_spine_eulers(
        breath=breath,
        sway=sway,
        spine_pitch_comp=pitch_comp,
        breath_pitch_amp=breath_amp,
        roll_amp=roll_amp,
        yaw_amp=yaw_amp,
    )
    if abs(roll_bias) > 1e-4 or abs(yaw_bias) > 1e-4:
        w = {"mixamorig:Spine": 0.30, "mixamorig:Spine1": 0.35, "mixamorig:Spine2": 0.35}
        for bn, frac in w.items():
            p, r, y = base[bn]
            base[bn] = (p, r + roll_bias * frac, y + yaw_bias * frac)
    return base


# ---------------------------------------------------------------------------
# 23 Posturas Únicas, Icônicas e Inconfundíveis (AAA)
# ---------------------------------------------------------------------------


def eval_00_sucateiro(t: float, ctx: RigContext) -> PoseSpec:
    """00 Sucateiro — Aventureiro relaxado: contrapposto + mão direita firme no quadril, cotovelo aberto!"""
    ph = t * math.tau
    b, b2 = math.sin(ph), math.sin(ph * 2.0)
    sw = math.sin(ph + 0.25)
    look = math.sin(ph + 0.7) * 0.7 + math.sin(ph * 2.0) * 0.3
    lm = _landmarks(ctx)
    hs = lm["hs"]

    yaw = 14.0 + sw * 1.4
    hx, hy = -0.024 * hs + sw * 0.008 * hs, 0.0
    l_foot = Vector((+0.155 * hs, -0.115 * hs, ctx.calibrated_ankle_z["Left"]))
    r_foot = Vector((-0.140 * hs, +0.055 * hs, ctx.calibrated_ankle_z["Right"]))

    # Mão direita firme apoiada na crista do quadril direito (cotovelo projetado nitidamente para fora!)
    r_pos = _torso_pt(ctx, -0.220 * hs, +0.020 * hs, lm["hips"] + 0.085 * hs + b2 * 0.005 * hs, (hx, hy), yaw)
    r_arm = ArmSpec(
        hand_pos_w=r_pos,
        elbow_pole_w=_torso_dir(-0.98, 0.16, 0.06, yaw),
        fingers_dir_w=_torso_dir(0.32, -0.42, -0.85, yaw),
        palm_dir_w=_torso_dir(0.95, 0.08, -0.30, yaw),
        clav_down_deg=3.0 - b2 * 0.5,
        clav_back_deg=6.0,
        min_elbow_deg=62.0,
        max_elbow_deg=150.0,
        fingers=FingerSpec(curl_index=52, curl_mid=58, curl_ring=64, curl_pinky=70, thumb_curl=28, spread=2.0),
    )

    # Braço esquerdo solto e confiante ao lado da coxa
    l_pos = _torso_pt(ctx, +0.285 * hs + sw * 0.010 * hs, -0.075 * hs - b * 0.016 * hs, lm["hips"] + 0.025 * hs + b2 * 0.010 * hs, (hx, hy), yaw)
    l_arm = ArmSpec(
        hand_pos_w=l_pos,
        elbow_pole_w=_torso_dir(0.65, 0.72, -0.22, yaw),
        fingers_dir_w=_torso_dir(-0.14, -0.28, -0.95, yaw),
        palm_dir_w=_torso_dir(-0.96, -0.16, 0.22, yaw),
        clav_down_deg=4.5,
        clav_back_deg=4.0,
        min_elbow_deg=118.0,
        max_elbow_deg=166.0,
        fingers=FingerSpec(curl_index=24 + b * 4, curl_mid=28 + b * 4, curl_ring=34, curl_pinky=40, thumb_curl=16, spread=3.0),
    )

    return PoseSpec(
        hips_offset=Vector((hx, hy, 0.0)),
        hips_yaw_deg=yaw,
        hips_roll_deg=-4.2 + sw * 0.9,
        hips_pitch_deg=0.0,
        left_foot_world=l_foot,
        right_foot_world=r_foot,
        left_toe_out_deg=14.0,
        right_toe_out_deg=18.0,
        knee_ratio=0.985,
        spine_eulers=_make_spine(b2, sw, pitch_comp=2.0, roll_bias=4.0, yaw_bias=-5.0),
        neck_euler=(-1.2, 1.5, look * 4.5),
        head_euler=(-2.4 + b2 * 0.6, 2.8 + sw * 1.4, look * 9.5),
        left_arm_spec=l_arm,
        right_arm_spec=r_arm,
        hips_dz_extra=b * 0.004 * hs,
    )


def eval_01_bio_alquimista(t: float, ctx: RigContext) -> PoseSpec:
    """01 Bio-Alquimista — Cientista botânica: mão direita alta perto do rosto com palma p/ cima examinando esporo."""
    ph = t * math.tau
    b, b2 = math.sin(ph), math.sin(ph * 2.0)
    sw = math.sin(ph + 0.35)
    orb = math.cos(ph)
    lm = _landmarks(ctx)
    hs = lm["hs"]

    yaw = -10.0 + sw * 1.2
    hx, hy = +0.016 * hs + sw * 0.006 * hs, 0.0
    l_foot = Vector((+0.130 * hs, +0.045 * hs, ctx.calibrated_ankle_z["Left"]))
    r_foot = Vector((-0.135 * hs, -0.055 * hs, ctx.calibrated_ankle_z["Right"]))

    # Mão direita erguida alta (nível ombro/queixo), palma aberta para cima examinando esporo brilhante
    r_pos = _torso_pt(
        ctx,
        -0.215 * hs + orb * 0.012 * hs,
        -0.315 * hs - b * 0.014 * hs,
        lm["sh"] + 0.045 * hs + b2 * 0.016 * hs,
        (hx, hy),
        yaw,
    )
    r_arm = ArmSpec(
        hand_pos_w=r_pos,
        elbow_pole_w=_torso_dir(-0.55, 0.30, -0.78, yaw),
        fingers_dir_w=_torso_dir(0.28, -0.88, 0.38, yaw),
        palm_dir_w=_torso_dir(0.24, 0.38, 0.89, yaw),
        clav_down_deg=-4.0 - b2 * 0.8,
        clav_back_deg=3.0,
        min_elbow_deg=60.0,
        max_elbow_deg=155.0,
        fingers=FingerSpec(curl_index=14 + b * 5, curl_mid=18 + b * 6, curl_ring=22 + b * 5, curl_pinky=26 + b * 4, thumb_curl=10, spread=6.5),
    )

    # Mão esquerda recolhida junto ao cinto de frascos/reagentes
    l_pos = _torso_pt(ctx, +0.200 * hs, -0.175 * hs, lm["waist"] + 0.035 * hs + b * 0.008 * hs, (hx, hy), yaw)
    l_arm = ArmSpec(
        hand_pos_w=l_pos,
        elbow_pole_w=_torso_dir(0.80, 0.54, -0.25, yaw),
        fingers_dir_w=_torso_dir(-0.62, -0.58, -0.52, yaw),
        palm_dir_w=_torso_dir(-0.52, 0.72, -0.45, yaw),
        clav_down_deg=3.5,
        clav_back_deg=4.5,
        min_elbow_deg=72.0,
        max_elbow_deg=155.0,
        fingers=FingerSpec(curl_index=34, curl_mid=40, curl_ring=46, curl_pinky=52, thumb_curl=22, spread=2.0),
    )

    return PoseSpec(
        hips_offset=Vector((hx, hy, 0.0)),
        hips_yaw_deg=yaw,
        hips_roll_deg=2.6 + sw * 0.7,
        hips_pitch_deg=0.0,
        left_foot_world=l_foot,
        right_foot_world=r_foot,
        left_toe_out_deg=10.0,
        right_toe_out_deg=12.0,
        knee_ratio=0.986,
        spine_eulers=_make_spine(b2, sw, pitch_comp=1.8, roll_bias=-2.2, yaw_bias=4.0),
        neck_euler=(-1.0, -2.5, -5.0 + sw * 2.5),
        head_euler=(-1.8 + b2 * 0.5, -5.5 + sw * 1.8, -11.0 + sw * 4.0),
        left_arm_spec=l_arm,
        right_arm_spec=r_arm,
        hips_dz_extra=b * 0.003 * hs,
    )


def eval_02_luminar(t: float, ctx: RigContext) -> PoseSpec:
    """02 Luminar — Sacerdotisa solar: pés juntos serenos, ambas as mãos unidas em cálice luminoso no esterno."""
    ph = t * math.tau
    b = math.sin(ph)
    b_lag = math.sin(ph - 0.35)
    sw = math.sin(ph + 0.5) * 0.5
    lm = _landmarks(ctx)
    hs = lm["hs"]

    yaw = sw * 1.2
    hx, hy = sw * 0.005 * hs, 0.0
    l_foot = Vector((+0.115 * hs, -0.010 * hs, ctx.calibrated_ankle_z["Left"]))
    r_foot = Vector((-0.115 * hs, +0.010 * hs, ctx.calibrated_ankle_z["Right"]))

    # Mãos juntas formando cálice sagrado à frente do peito (respiração harmônica sincronizada)
    chalice_z = lm["chest"] + 0.015 * hs + b_lag * 0.018 * hs
    chalice_y = -0.275 * hs - b * 0.010 * hs
    chalice_x = 0.095 * hs + b_lag * 0.008 * hs

    r_arm = ArmSpec(
        hand_pos_w=_torso_pt(ctx, -chalice_x, chalice_y, chalice_z, (hx, hy), yaw),
        elbow_pole_w=_torso_dir(-0.78, 0.25, -0.57, yaw),
        fingers_dir_w=_torso_dir(0.68, -0.56, 0.47, yaw),
        palm_dir_w=_torso_dir(0.45, 0.28, 0.85, yaw),
        clav_down_deg=1.5 - b * 0.7,
        clav_back_deg=4.5,
        min_elbow_deg=60.0,
        max_elbow_deg=155.0,
        fingers=FingerSpec(curl_index=16 + b * 4, curl_mid=20 + b * 4, curl_ring=24 + b * 4, curl_pinky=28 + b * 3, thumb_curl=12, spread=3.5),
    )
    l_arm = ArmSpec(
        hand_pos_w=_torso_pt(ctx, +chalice_x, chalice_y, chalice_z, (hx, hy), yaw),
        elbow_pole_w=_torso_dir(0.78, 0.25, -0.57, yaw),
        fingers_dir_w=_torso_dir(-0.68, -0.56, 0.47, yaw),
        palm_dir_w=_torso_dir(-0.45, 0.28, 0.85, yaw),
        clav_down_deg=1.5 - b * 0.7,
        clav_back_deg=4.5,
        min_elbow_deg=60.0,
        max_elbow_deg=155.0,
        fingers=FingerSpec(curl_index=16 + b * 4, curl_mid=20 + b * 4, curl_ring=24 + b * 4, curl_pinky=28 + b * 3, thumb_curl=12, spread=3.5),
    )

    return PoseSpec(
        hips_offset=Vector((hx, hy, 0.0)),
        hips_yaw_deg=yaw,
        hips_roll_deg=sw * 0.4,
        hips_pitch_deg=0.0,
        left_foot_world=l_foot,
        right_foot_world=r_foot,
        left_toe_out_deg=7.0,
        right_toe_out_deg=7.0,
        knee_ratio=0.989,
        spine_eulers=_make_spine(b, sw, pitch_comp=1.6, breath_amp=1.0, roll_amp=0.4, yaw_amp=0.5),
        neck_euler=(-1.8 + b * 0.4, 0.0, sw * 2.0),
        head_euler=(-3.2 + b * 0.7, math.sin(ph + 0.4) * 1.4, sw * 4.0),
        left_arm_spec=l_arm,
        right_arm_spec=r_arm,
        hips_dz_extra=b * 0.003 * hs,
    )


def eval_03_terraformador(t: float, ctx: RigContext) -> PoseSpec:
    """03 Terraformador — Colosso inabalável: base larga e BRAÇOS CRUZADOS firmes sobre o peito!"""
    ph = t * math.tau
    b = math.sin(ph)
    sw = math.sin(ph + 0.2) * 0.45
    lm = _landmarks(ctx)
    hs = lm["hs"]

    yaw = -7.0 + sw * 0.8
    hx, hy = sw * 0.004 * hs, 0.0
    l_foot = Vector((+0.225 * hs, -0.025 * hs, ctx.calibrated_ankle_z["Left"]))
    r_foot = Vector((-0.225 * hs, +0.025 * hs, ctx.calibrated_ankle_z["Right"]))

    # Braço direito cruza por cima em direção ao bíceps esquerdo; esquerdo cruza por baixo em direção ao direito!
    r_pos = _torso_pt(ctx, +0.155 * hs, -0.265 * hs - b * 0.006 * hs, lm["chest"] + 0.015 * hs + b * 0.010 * hs, (hx, hy), yaw)
    r_arm = ArmSpec(
        hand_pos_w=r_pos,
        elbow_pole_w=_torso_dir(-0.92, -0.18, -0.35, yaw),
        fingers_dir_w=_torso_dir(0.92, 0.25, 0.28, yaw),
        palm_dir_w=_torso_dir(-0.22, 0.96, -0.18, yaw),
        clav_down_deg=3.0 - b * 0.7,
        clav_back_deg=2.0,
        min_elbow_deg=48.0,
        max_elbow_deg=140.0,
        fingers=FingerSpec(curl_index=56, curl_mid=62, curl_ring=68, curl_pinky=72, thumb_curl=34, spread=1.0),
    )

    l_pos = _torso_pt(ctx, -0.145 * hs, -0.235 * hs - b * 0.006 * hs, lm["chest"] - 0.055 * hs + b * 0.010 * hs, (hx, hy), yaw)
    l_arm = ArmSpec(
        hand_pos_w=l_pos,
        elbow_pole_w=_torso_dir(0.92, -0.12, -0.37, yaw),
        fingers_dir_w=_torso_dir(-0.92, 0.26, -0.26, yaw),
        palm_dir_w=_torso_dir(0.24, 0.94, 0.20, yaw),
        clav_down_deg=3.5 - b * 0.7,
        clav_back_deg=2.0,
        min_elbow_deg=48.0,
        max_elbow_deg=140.0,
        fingers=FingerSpec(curl_index=56, curl_mid=62, curl_ring=68, curl_pinky=72, thumb_curl=34, spread=1.0),
    )

    return PoseSpec(
        hips_offset=Vector((hx, hy, 0.0)),
        hips_yaw_deg=yaw,
        hips_roll_deg=sw * 0.5,
        hips_pitch_deg=0.0,
        left_foot_world=l_foot,
        right_foot_world=r_foot,
        left_toe_out_deg=14.0,
        right_toe_out_deg=14.0,
        knee_ratio=0.976,
        spine_eulers=_make_spine(b, sw, pitch_comp=1.6, breath_amp=1.25, roll_amp=0.4, yaw_amp=0.5),
        neck_euler=(-1.8, 0.0, 4.0 + sw * 1.5),
        head_euler=(-3.4 + b * 0.6, 0.0, 6.5 + sw * 3.0),
        left_arm_spec=l_arm,
        right_arm_spec=r_arm,
        hips_dz_extra=b * 0.004 * hs,
    )


def eval_04_vanguarda(t: float, ctx: RigContext) -> PoseSpec:
    """04 Vanguarda — General imperial: punho direito firme no cinto + antebraço esquerdo em guarda de escudo."""
    ph = t * math.tau
    b = math.sin(ph)
    sw = math.sin(ph + 0.1) * 0.45
    lm = _landmarks(ctx)
    hs = lm["hs"]

    yaw = 10.0 + sw * 1.0
    hx, hy = sw * 0.005 * hs, 0.0
    l_foot = Vector((+0.205 * hs, -0.085 * hs, ctx.calibrated_ankle_z["Left"]))
    r_foot = Vector((-0.200 * hs, +0.075 * hs, ctx.calibrated_ankle_z["Right"]))

    # Braço direito: punho cerrado poderoso no cinto/flanco direito
    r_pos = _torso_pt(ctx, -0.265 * hs, -0.075 * hs, lm["waist"] + 0.015 * hs + b * 0.008 * hs, (hx, hy), yaw)
    r_arm = ArmSpec(
        hand_pos_w=r_pos,
        elbow_pole_w=_torso_dir(-0.85, 0.48, -0.20, yaw),
        fingers_dir_w=_torso_dir(0.28, -0.42, -0.86, yaw),
        palm_dir_w=_torso_dir(0.92, 0.25, -0.30, yaw),
        clav_down_deg=3.5 - b * 0.6,
        clav_back_deg=6.0,
        min_elbow_deg=78.0,
        max_elbow_deg=155.0,
        fingers=FingerSpec(curl_index=88, curl_mid=92, curl_ring=95, curl_pinky=96, thumb_curl=52, spread=0.5),
    )

    # Braço esquerdo: antebraço erguido em guarda horizontal de bastião à frente do peito
    l_pos = _torso_pt(ctx, +0.065 * hs, -0.300 * hs - b * 0.008 * hs, lm["chest"] + 0.030 * hs + b * 0.012 * hs, (hx, hy), yaw)
    l_arm = ArmSpec(
        hand_pos_w=l_pos,
        elbow_pole_w=_torso_dir(0.84, -0.18, -0.52, yaw),
        fingers_dir_w=_torso_dir(-0.86, -0.22, 0.46, yaw),
        palm_dir_w=_torso_dir(0.24, 0.84, 0.48, yaw),
        clav_down_deg=2.0 - b * 0.6,
        clav_back_deg=4.5,
        min_elbow_deg=62.0,
        max_elbow_deg=145.0,
        fingers=FingerSpec(curl_index=88, curl_mid=92, curl_ring=95, curl_pinky=96, thumb_curl=52, spread=0.5),
    )

    return PoseSpec(
        hips_offset=Vector((hx, hy, 0.0)),
        hips_yaw_deg=yaw,
        hips_roll_deg=sw * 0.4,
        hips_pitch_deg=0.0,
        left_foot_world=l_foot,
        right_foot_world=r_foot,
        left_toe_out_deg=12.0,
        right_toe_out_deg=16.0,
        knee_ratio=0.978,
        spine_eulers=_make_spine(b, sw, pitch_comp=1.5, breath_amp=1.15, yaw_bias=-4.0),
        neck_euler=(-1.8, 0.0, -4.0 + sw * 1.5),
        head_euler=(-3.2 + b * 0.5, 0.0, -7.5 + sw * 3.0),
        left_arm_spec=l_arm,
        right_arm_spec=r_arm,
        hips_dz_extra=b * 0.004 * hs,
    )


def eval_05_emissario(t: float, ctx: RigContext) -> PoseSpec:
    """05 Emissário — Diplomata aristocrático: braço esquerdo dobrado ATRÁS DAS COSTAS + mão direita em gesto orador."""
    ph = t * math.tau
    b = math.sin(ph)
    b2 = math.sin(ph * 2.0)
    sw = math.sin(ph + 0.3)
    lm = _landmarks(ctx)
    hs = lm["hs"]

    yaw = -13.0 + sw * 1.2
    hx, hy = +0.015 * hs + sw * 0.006 * hs, 0.0
    l_foot = Vector((+0.135 * hs, +0.045 * hs, ctx.calibrated_ankle_z["Left"]))
    r_foot = Vector((-0.140 * hs, -0.065 * hs, ctx.calibrated_ankle_z["Right"]))

    # Mão direita erguida elegante em gesto retórico aberto à frente
    r_pos = _torso_pt(
        ctx,
        -0.255 * hs + sw * 0.012 * hs,
        -0.285 * hs - b * 0.014 * hs,
        lm["chest"] + 0.030 * hs + b2 * 0.016 * hs,
        (hx, hy),
        yaw,
    )
    r_arm = ArmSpec(
        hand_pos_w=r_pos,
        elbow_pole_w=_torso_dir(-0.72, 0.46, -0.52, yaw),
        fingers_dir_w=_torso_dir(0.18, -0.88, 0.44, yaw),
        palm_dir_w=_torso_dir(0.54, 0.38, 0.75, yaw),
        clav_down_deg=2.0 - b * 0.6,
        clav_back_deg=5.0,
        min_elbow_deg=78.0,
        max_elbow_deg=155.0,
        fingers=FingerSpec(curl_index=12 + b2 * 4, curl_mid=18 + b2 * 5, curl_ring=28 + b2 * 4, curl_pinky=34 + b2 * 4, thumb_curl=12, spread=5.0),
    )

    # Braço esquerdo dobrado aristocrático ATRÁS da lombar (claramente fora do envelope dorsal!)
    l_pos = _torso_pt(ctx, +0.100 * hs, +0.235 * hs, lm["hips"] + 0.085 * hs + b * 0.006 * hs, (hx, hy), yaw)
    l_arm = ArmSpec(
        hand_pos_w=l_pos,
        elbow_pole_w=_torso_dir(0.84, 0.46, -0.28, yaw),
        fingers_dir_w=_torso_dir(-0.78, 0.35, -0.52, yaw),
        palm_dir_w=_torso_dir(-0.18, 0.90, 0.40, yaw),
        clav_down_deg=3.0,
        clav_back_deg=10.0,
        min_elbow_deg=75.0,
        max_elbow_deg=155.0,
        fingers=FingerSpec(curl_index=24, curl_mid=28, curl_ring=34, curl_pinky=40, thumb_curl=16, spread=2.0),
    )

    return PoseSpec(
        hips_offset=Vector((hx, hy, 0.0)),
        hips_yaw_deg=yaw,
        hips_roll_deg=2.2 + sw * 0.6,
        hips_pitch_deg=0.0,
        left_foot_world=l_foot,
        right_foot_world=r_foot,
        left_toe_out_deg=12.0,
        right_toe_out_deg=10.0,
        knee_ratio=0.988,
        spine_eulers=_make_spine(b, sw, pitch_comp=1.6, roll_bias=-1.8, yaw_bias=5.0),
        neck_euler=(-1.8, -1.0, 4.5 + sw * 2.0),
        head_euler=(-3.2 + b * 0.5, -1.8 + sw * 1.4, 9.5 + sw * 5.0),
        left_arm_spec=l_arm,
        right_arm_spec=r_arm,
        hips_dz_extra=b * 0.003 * hs,
    )


def eval_06_sintetizador(t: float, ctx: RigContext) -> PoseSpec:
    """06 Sintetizador — Maestro harmônico: braço direito alto + esquerdo médio regendo ondas em contraponto."""
    ph = t * math.tau
    b = math.sin(ph)
    b2 = math.sin(ph * 2.0)
    c2 = math.cos(ph * 2.0)
    sw = math.sin(ph)
    lm = _landmarks(ctx)
    hs = lm["hs"]

    yaw = 8.0 + sw * 3.0
    hx, hy = sw * 0.018 * hs, 0.0
    l_foot = Vector((+0.155 * hs, -0.045 * hs, ctx.calibrated_ankle_z["Left"]))
    r_foot = Vector((-0.155 * hs, +0.045 * hs, ctx.calibrated_ankle_z["Right"]))

    # Mão direita alta e aberta regendo em arco fluido (figura-8)
    r_pos = _torso_pt(
        ctx,
        -0.410 * hs + c2 * 0.032 * hs,
        -0.210 * hs - b * 0.025 * hs,
        lm["sh"] + 0.095 * hs + b2 * 0.032 * hs,
        (hx, hy),
        yaw,
    )
    r_arm = ArmSpec(
        hand_pos_w=r_pos,
        elbow_pole_w=_torso_dir(-0.85, 0.25, -0.46, yaw),
        fingers_dir_w=_torso_dir(-0.22, -0.76, 0.61, yaw),
        palm_dir_w=_torso_dir(0.68, -0.35, -0.64, yaw),
        clav_down_deg=-8.0 - b2 * 1.2,
        clav_back_deg=4.0,
        min_elbow_deg=110.0,
        max_elbow_deg=162.0,
        fingers=FingerSpec(curl_index=10 + b2 * 8, curl_mid=16 + b2 * 9, curl_ring=22 + b2 * 8, curl_pinky=26 + b2 * 7, thumb_curl=12, spread=7.5),
    )

    # Mão esquerda média-aberta em contraponto antifásico largo
    l_pos = _torso_pt(
        ctx,
        +0.420 * hs - c2 * 0.028 * hs,
        -0.190 * hs + b * 0.024 * hs,
        lm["chest"] - 0.050 * hs - b2 * 0.028 * hs,
        (hx, hy),
        yaw,
    )
    l_arm = ArmSpec(
        hand_pos_w=l_pos,
        elbow_pole_w=_torso_dir(0.84, 0.40, -0.36, yaw),
        fingers_dir_w=_torso_dir(0.55, -0.78, 0.30, yaw),
        palm_dir_w=_torso_dir(-0.30, 0.34, 0.89, yaw),
        clav_down_deg=1.5 + b2 * 1.0,
        clav_back_deg=4.0,
        min_elbow_deg=114.0,
        max_elbow_deg=164.0,
        fingers=FingerSpec(curl_index=14 - b2 * 7, curl_mid=20 - b2 * 8, curl_ring=26 - b2 * 7, curl_pinky=30 - b2 * 6, thumb_curl=12, spread=7.0),
    )

    return PoseSpec(
        hips_offset=Vector((hx, hy, 0.0)),
        hips_yaw_deg=yaw,
        hips_roll_deg=sw * 2.5,
        hips_pitch_deg=0.0,
        left_foot_world=l_foot,
        right_foot_world=r_foot,
        left_toe_out_deg=14.0,
        right_toe_out_deg=14.0,
        knee_ratio=0.980,
        spine_eulers=_make_spine(b2, sw, pitch_comp=1.8, roll_amp=1.8, yaw_amp=2.2),
        neck_euler=(-1.2, sw * 2.2, -3.5 + sw * 3.0),
        head_euler=(-2.4 + b2 * 0.8, sw * 4.5, -5.5 + c2 * 5.0),
        left_arm_spec=l_arm,
        right_arm_spec=r_arm,
        hips_dz_extra=b2 * 0.008 * hs,
    )


def eval_07_lancador_orbital(t: float, ctx: RigContext) -> PoseSpec:
    """07 Lançador Orbital — Dragoon aerodinâmico: base diagonal pronta para salto, braço direito aberto-recuado em asa e esquerdo à frente."""
    ph = t * math.tau
    b = math.sin(ph)
    b2 = math.sin(ph * 2.0)
    sw = math.sin(ph + 0.2)
    lm = _landmarks(ctx)
    hs = lm["hs"]

    yaw = 20.0 + sw * 1.6
    hx, hy = +0.010 * hs, -0.025 * hs + b * 0.008 * hs
    l_foot = Vector((+0.180 * hs, -0.175 * hs, ctx.calibrated_ankle_z["Left"]))
    r_foot = Vector((-0.175 * hs, +0.165 * hs, ctx.calibrated_ankle_z["Right"]))

    # Braço direito estendido limpo para fora-atrás a 45° como asa estabilizadora (zero dobra torta!)
    r_pos = _torso_pt(ctx, -0.420 * hs, +0.165 * hs + b * 0.012 * hs, lm["hips"] + 0.135 * hs + b2 * 0.012 * hs, (hx, hy), yaw)
    r_arm = ArmSpec(
        hand_pos_w=r_pos,
        elbow_pole_w=_torso_dir(-0.84, 0.50, 0.20, yaw),
        fingers_dir_w=_torso_dir(-0.62, 0.52, -0.58, yaw),
        palm_dir_w=_torso_dir(0.68, 0.62, 0.38, yaw),
        clav_down_deg=3.0,
        clav_back_deg=11.0,
        min_elbow_deg=142.0,
        max_elbow_deg=166.0,
        fingers=FingerSpec(curl_index=24, curl_mid=30, curl_ring=36, curl_pinky=42, thumb_curl=18, spread=3.5),
    )

    # Braço esquerdo projetado limpo à frente-baixo em prontidão de lançamento
    l_pos = _torso_pt(ctx, +0.265 * hs, -0.340 * hs - b * 0.014 * hs, lm["waist"] + 0.085 * hs + b2 * 0.014 * hs, (hx, hy), yaw)
    l_arm = ArmSpec(
        hand_pos_w=l_pos,
        elbow_pole_w=_torso_dir(0.76, 0.42, -0.50, yaw),
        fingers_dir_w=_torso_dir(-0.18, -0.94, 0.28, yaw),
        palm_dir_w=_torso_dir(-0.92, 0.26, -0.28, yaw),
        clav_down_deg=2.0 - b2 * 0.6,
        clav_back_deg=2.0,
        min_elbow_deg=118.0,
        max_elbow_deg=160.0,
        fingers=FingerSpec(curl_index=34, curl_mid=40, curl_ring=46, curl_pinky=52, thumb_curl=22, spread=2.5),
    )

    return PoseSpec(
        hips_offset=Vector((hx, hy, 0.0)),
        hips_yaw_deg=yaw,
        hips_roll_deg=1.2 + sw * 0.8,
        hips_pitch_deg=0.0,
        left_foot_world=l_foot,
        right_foot_world=r_foot,
        left_toe_out_deg=10.0,
        right_toe_out_deg=26.0,
        knee_ratio=0.950,
        spine_eulers=_make_spine(b2, sw, pitch_comp=2.8, breath_amp=1.0, yaw_bias=-6.0),
        neck_euler=(-1.2, 0.0, -7.0),
        head_euler=(-2.4 + b2 * 0.6, 0.0, -14.5 + sw * 2.5),
        left_arm_spec=l_arm,
        right_arm_spec=r_arm,
        hips_dz_extra=b2 * 0.008 * hs,
    )


def eval_08_cibermonge(t: float, ctx: RigContext) -> PoseSpec:
    """08 Cibermonge — Guarda de Kung Fu / Chi: base marcial baixa, palma esquerda alta à frente + punho direito na costela."""
    ph = t * math.tau
    b = math.sin(ph)
    b2 = math.sin(ph * 2.0)
    sw = math.sin(ph)
    lm = _landmarks(ctx)
    hs = lm["hs"]

    yaw = 24.0 + sw * 1.5
    hx, hy = 0.0, -0.015 * hs + b2 * 0.006 * hs
    l_foot = Vector((+0.205 * hs, -0.165 * hs, ctx.calibrated_ankle_z["Left"]))
    r_foot = Vector((-0.200 * hs, +0.155 * hs, ctx.calibrated_ankle_z["Right"]))

    # Punho direito cerrado recuado na costela (pronto para soco explosivo de Chi!)
    r_pos = _torso_pt(ctx, -0.235 * hs, -0.085 * hs + b2 * 0.008 * hs, lm["waist"] + 0.095 * hs + b * 0.010 * hs, (hx, hy), yaw)
    r_arm = ArmSpec(
        hand_pos_w=r_pos,
        elbow_pole_w=_torso_dir(-0.62, 0.76, -0.18, yaw),
        fingers_dir_w=_torso_dir(0.18, -0.96, 0.22, yaw),
        palm_dir_w=_torso_dir(0.28, 0.26, 0.92, yaw),
        clav_down_deg=3.0,
        clav_back_deg=9.0,
        min_elbow_deg=55.0,
        max_elbow_deg=140.0,
        fingers=FingerSpec(curl_index=92, curl_mid=96, curl_ring=98, curl_pinky=100, thumb_curl=56, spread=0.0),
    )

    # Palma esquerda marcial aberta estendida à frente na altura do ombro/queixo (Wing Chun guard!)
    l_pos = _torso_pt(ctx, +0.120 * hs, -0.375 * hs - b2 * 0.012 * hs, lm["sh"] - 0.015 * hs + b * 0.014 * hs, (hx, hy), yaw)
    l_arm = ArmSpec(
        hand_pos_w=l_pos,
        elbow_pole_w=_torso_dir(0.45, 0.25, -0.86, yaw),
        fingers_dir_w=_torso_dir(-0.18, -0.45, 0.87, yaw),
        palm_dir_w=_torso_dir(-0.42, -0.80, -0.42, yaw),
        clav_down_deg=-1.0 - b * 0.5,
        clav_back_deg=1.0,
        min_elbow_deg=85.0,
        max_elbow_deg=155.0,
        fingers=FingerSpec(curl_index=6, curl_mid=8, curl_ring=10, curl_pinky=14, thumb_curl=14, spread=2.5),
    )

    return PoseSpec(
        hips_offset=Vector((hx, hy, 0.0)),
        hips_yaw_deg=yaw,
        hips_roll_deg=0.8,
        hips_pitch_deg=0.0,
        left_foot_world=l_foot,
        right_foot_world=r_foot,
        left_toe_out_deg=8.0,
        right_toe_out_deg=30.0,
        knee_ratio=0.925,
        spine_eulers=_make_spine(b2, sw, pitch_comp=2.6, breath_amp=0.95, yaw_bias=-5.0),
        neck_euler=(-1.2, 0.0, -9.0),
        head_euler=(-2.2 + b2 * 0.5, 0.0, -18.5 + sw * 2.0),
        left_arm_spec=l_arm,
        right_arm_spec=r_arm,
        hips_dz_extra=b2 * 0.010 * hs,
    )


def eval_09_psionico(t: float, ctx: RigContext) -> PoseSpec:
    """09 Psiônico — Sábio telecinético: mão direita próxima à têmpora + braço esquerdo aberto controlando campo gravitacional."""
    ph = t * math.tau
    b = math.sin(ph)
    sw = math.sin(ph + 0.3) * 0.6
    lm = _landmarks(ctx)
    hs = lm["hs"]

    yaw = -10.0 + sw * 1.0
    hx, hy = +0.012 * hs + sw * 0.006 * hs, 0.0
    l_foot = Vector((+0.145 * hs, -0.025 * hs, ctx.calibrated_ankle_z["Left"]))
    r_foot = Vector((-0.145 * hs, +0.035 * hs, ctx.calibrated_ankle_z["Right"]))

    # Mão direita erguida junto à têmpora direita (indicador e médio estendidos!)
    r_pos = _torso_pt(ctx, -0.185 * hs, -0.145 * hs, lm["head"] + 0.085 * hs + b * 0.008 * hs, (hx, hy), yaw)
    r_arm = ArmSpec(
        hand_pos_w=r_pos,
        elbow_pole_w=_torso_dir(-0.78, -0.48, -0.40, yaw),
        fingers_dir_w=_torso_dir(0.65, 0.30, 0.70, yaw),
        palm_dir_w=_torso_dir(0.62, -0.68, -0.38, yaw),
        clav_down_deg=-8.0 - b * 0.6,
        clav_back_deg=2.0,
        min_elbow_deg=44.0,
        max_elbow_deg=140.0,
        fingers=FingerSpec(curl_index=6, curl_mid=8, curl_ring=86, curl_pinky=92, thumb_curl=42, spread=2.0),
    )

    # Braço esquerdo aberto para fora/frente com palma aberta projetando telecinese
    l_pos = _torso_pt(
        ctx,
        +0.395 * hs + b * 0.014 * hs,
        -0.215 * hs - math.cos(ph) * 0.014 * hs,
        lm["chest"] + 0.040 * hs + b * 0.022 * hs,
        (hx, hy),
        yaw,
    )
    l_arm = ArmSpec(
        hand_pos_w=l_pos,
        elbow_pole_w=_torso_dir(0.62, 0.50, -0.60, yaw),
        fingers_dir_w=_torso_dir(0.42, -0.78, 0.46, yaw),
        palm_dir_w=_torso_dir(0.28, -0.68, -0.68, yaw),
        clav_down_deg=-1.0 - b * 0.8,
        clav_back_deg=3.0,
        min_elbow_deg=110.0,
        max_elbow_deg=164.0,
        fingers=FingerSpec(curl_index=10 + b * 5, curl_mid=14 + b * 5, curl_ring=18 + b * 5, curl_pinky=22 + b * 4, thumb_curl=10, spread=8.0),
    )

    return PoseSpec(
        hips_offset=Vector((hx, hy, 0.0)),
        hips_yaw_deg=yaw,
        hips_roll_deg=1.5 + sw * 0.5,
        hips_pitch_deg=0.0,
        left_foot_world=l_foot,
        right_foot_world=r_foot,
        left_toe_out_deg=10.0,
        right_toe_out_deg=10.0,
        knee_ratio=0.988,
        spine_eulers=_make_spine(b, sw, pitch_comp=1.6, breath_amp=0.9, yaw_bias=4.0),
        neck_euler=(-1.8, -1.5, 4.0),
        head_euler=(-3.0 + b * 0.5, -3.5 + sw * 1.2, 8.5 + sw * 2.5),
        left_arm_spec=l_arm,
        right_arm_spec=r_arm,
        hips_dz_extra=b * 0.004 * hs,
    )


def eval_10_cronomante_estelar(t: float, ctx: RigContext) -> PoseSpec:
    """10 Cronomante Estelar — Relojoeiro temporal: mão esquerda alta girando relógio/ampulheta no ar + braço direito relaxado baixo."""
    ph = t * math.tau
    b = math.sin(ph)
    c = math.cos(ph)
    sw = math.sin(ph + 0.4) * 0.5
    lm = _landmarks(ctx)
    hs = lm["hs"]

    yaw = 13.0 + sw * 1.0
    hx, hy = -0.012 * hs + sw * 0.005 * hs, 0.0
    l_foot = Vector((+0.145 * hs, -0.065 * hs, ctx.calibrated_ankle_z["Left"]))
    r_foot = Vector((-0.145 * hs, +0.055 * hs, ctx.calibrated_ankle_z["Right"]))

    # Mão esquerda elevada à altura do rosto/ombro esquerdo segurando e girando ampulheta/ponteiro temporal!
    l_pos = _torso_pt(
        ctx,
        +0.265 * hs + c * 0.022 * hs,
        -0.295 * hs + b * 0.018 * hs,
        lm["head"] + 0.045 * hs + b * 0.016 * hs,
        (hx, hy),
        yaw,
    )
    l_arm = ArmSpec(
        hand_pos_w=l_pos,
        elbow_pole_w=_torso_dir(0.68, 0.15, -0.72, yaw),
        fingers_dir_w=_torso_dir(-0.35, -0.68, 0.64, yaw),
        palm_dir_w=_torso_dir(-0.82, 0.42, 0.38, yaw),
        clav_down_deg=-6.0 - b * 0.6,
        clav_back_deg=3.0,
        min_elbow_deg=68.0,
        max_elbow_deg=152.0,
        fingers=FingerSpec(curl_index=12, curl_mid=20, curl_ring=48, curl_pinky=58, thumb_curl=22, spread=5.0),
    )

    # Braço direito sereno e baixo ao lado do casaco (pêndulo calmo — oposto de Bio-Alquimista!)
    r_pos = _torso_pt(
        ctx,
        -0.295 * hs,
        -0.060 * hs - b * 0.014 * hs,
        lm["hips"] + 0.045 * hs + b * 0.008 * hs,
        (hx, hy),
        yaw,
    )
    r_arm = ArmSpec(
        hand_pos_w=r_pos,
        elbow_pole_w=_torso_dir(-0.68, 0.70, -0.22, yaw),
        fingers_dir_w=_torso_dir(0.14, -0.26, -0.95, yaw),
        palm_dir_w=_torso_dir(0.95, -0.20, 0.22, yaw),
        clav_down_deg=4.5,
        clav_back_deg=4.5,
        min_elbow_deg=124.0,
        max_elbow_deg=166.0,
        fingers=FingerSpec(curl_index=24, curl_mid=28, curl_ring=34, curl_pinky=40, thumb_curl=16, spread=2.5),
    )

    return PoseSpec(
        hips_offset=Vector((hx, hy, 0.0)),
        hips_yaw_deg=yaw,
        hips_roll_deg=-1.8 + sw * 0.5,
        hips_pitch_deg=0.0,
        left_foot_world=l_foot,
        right_foot_world=r_foot,
        left_toe_out_deg=12.0,
        right_toe_out_deg=14.0,
        knee_ratio=0.986,
        spine_eulers=_make_spine(b, sw, pitch_comp=1.8, yaw_bias=-4.0),
        neck_euler=(-1.4, 2.2, 4.5),
        head_euler=(-2.4 + b * 0.5, 4.5 + sw * 1.2, 8.5 + sw * 3.0),
        left_arm_spec=l_arm,
        right_arm_spec=r_arm,
        hips_dz_extra=b * 0.003 * hs,
    )


def eval_11_ronin_cristal(t: float, ctx: RigContext) -> PoseSpec:
    """11 Ronin de Cristal — Samurai Zanshin / Iaido: perfil 3/4, mão esq. na bainha no quadril + mão dir. cruzada pronta p/ sacar."""
    ph = t * math.tau
    b = math.sin(ph)
    sw = math.sin(ph) * 0.3
    lm = _landmarks(ctx)
    hs = lm["hs"]

    yaw = -22.0 + sw * 0.6
    hx, hy = 0.0, 0.0
    l_foot = Vector((+0.180 * hs, +0.135 * hs, ctx.calibrated_ankle_z["Left"]))
    r_foot = Vector((-0.175 * hs, -0.140 * hs, ctx.calibrated_ankle_z["Right"]))

    # Mão esquerda junto ao quadril esquerdo segurando a bainha invisível (saya)
    l_pos = _torso_pt(ctx, +0.235 * hs, -0.105 * hs, lm["waist"] + 0.005 * hs + b * 0.006 * hs, (hx, hy), yaw)
    l_arm = ArmSpec(
        hand_pos_w=l_pos,
        elbow_pole_w=_torso_dir(0.75, 0.60, -0.26, yaw),
        fingers_dir_w=_torso_dir(-0.35, -0.78, -0.52, yaw),
        palm_dir_w=_torso_dir(-0.88, 0.25, 0.40, yaw),
        clav_down_deg=3.5,
        clav_back_deg=6.0,
        min_elbow_deg=85.0,
        max_elbow_deg=155.0,
        fingers=FingerSpec(curl_index=64, curl_mid=70, curl_ring=76, curl_pinky=82, thumb_curl=38, spread=1.0),
    )

    # Mão direita cruzando diante do cinto/lado esquerdo pronta para o saque Iaido!
    r_pos = _torso_pt(ctx, +0.040 * hs, -0.245 * hs, lm["waist"] + 0.055 * hs + b * 0.008 * hs, (hx, hy), yaw)
    r_arm = ArmSpec(
        hand_pos_w=r_pos,
        elbow_pole_w=_torso_dir(-0.76, -0.22, -0.61, yaw),
        fingers_dir_w=_torso_dir(0.82, -0.35, -0.45, yaw),
        palm_dir_w=_torso_dir(0.28, 0.88, -0.38, yaw),
        clav_down_deg=3.0,
        clav_back_deg=3.0,
        min_elbow_deg=72.0,
        max_elbow_deg=150.0,
        fingers=FingerSpec(curl_index=54, curl_mid=62, curl_ring=68, curl_pinky=74, thumb_curl=32, spread=1.5),
    )

    return PoseSpec(
        hips_offset=Vector((hx, hy, 0.0)),
        hips_yaw_deg=yaw,
        hips_roll_deg=0.0,
        hips_pitch_deg=0.0,
        left_foot_world=l_foot,
        right_foot_world=r_foot,
        left_toe_out_deg=26.0,
        right_toe_out_deg=8.0,
        knee_ratio=0.962,
        spine_eulers=_make_spine(b, sw, pitch_comp=1.8, breath_amp=1.1, roll_amp=0.25, yaw_amp=0.3, yaw_bias=5.0),
        neck_euler=(-1.6, 0.0, 9.0),
        head_euler=(-2.6 + b * 0.4, 0.0, 18.0 + sw * 1.5),
        left_arm_spec=l_arm,
        right_arm_spec=r_arm,
        hips_dz_extra=b * 0.003 * hs,
    )


def eval_12_saqueador(t: float, ctx: RigContext) -> PoseSpec:
    """12 Saqueador — Ladino felino agachado: base baixa ágil, braços baixos/abertos prontos para adagas reversas."""
    ph = t * math.tau
    b = math.sin(ph)
    b2 = math.sin(ph * 2.0)
    sw = math.sin(ph + 0.15)
    lm = _landmarks(ctx)
    hs = lm["hs"]

    yaw = -18.0 + sw * 2.4
    hx, hy = sw * 0.016 * hs, -0.025 * hs + b2 * 0.008 * hs
    l_foot = Vector((+0.205 * hs, +0.155 * hs, ctx.calibrated_ankle_z["Left"]))
    r_foot = Vector((-0.195 * hs, -0.175 * hs, ctx.calibrated_ankle_z["Right"]))

    # Braço direito baixo à frente-fora (pronto para corte rápido de adaga)
    r_pos = _torso_pt(ctx, -0.335 * hs, -0.235 * hs - b2 * 0.015 * hs, lm["hips"] + 0.065 * hs + b * 0.016 * hs, (hx, hy), yaw)
    r_arm = ArmSpec(
        hand_pos_w=r_pos,
        elbow_pole_w=_torso_dir(-0.82, 0.52, 0.24, yaw),
        fingers_dir_w=_torso_dir(-0.22, -0.72, -0.66, yaw),
        palm_dir_w=_torso_dir(0.88, -0.38, 0.28, yaw),
        clav_down_deg=3.5,
        clav_back_deg=4.0,
        min_elbow_deg=90.0,
        max_elbow_deg=155.0,
        fingers=FingerSpec(curl_index=74, curl_mid=80, curl_ring=86, curl_pinky=90, thumb_curl=44, spread=1.5),
    )

    # Braço esquerdo recuado-aberto em contrapeso felino
    l_pos = _torso_pt(ctx, +0.365 * hs, +0.125 * hs + b2 * 0.014 * hs, lm["hips"] + 0.095 * hs - b * 0.014 * hs, (hx, hy), yaw)
    l_arm = ArmSpec(
        hand_pos_w=l_pos,
        elbow_pole_w=_torso_dir(0.66, 0.72, 0.22, yaw),
        fingers_dir_w=_torso_dir(0.32, 0.56, -0.76, yaw),
        palm_dir_w=_torso_dir(-0.86, 0.44, 0.24, yaw),
        clav_down_deg=3.5,
        clav_back_deg=8.0,
        min_elbow_deg=98.0,
        max_elbow_deg=160.0,
        fingers=FingerSpec(curl_index=68, curl_mid=74, curl_ring=80, curl_pinky=86, thumb_curl=40, spread=2.0),
    )

    return PoseSpec(
        hips_offset=Vector((hx, hy, 0.0)),
        hips_yaw_deg=yaw,
        hips_roll_deg=sw * 1.6,
        hips_pitch_deg=0.0,
        left_foot_world=l_foot,
        right_foot_world=r_foot,
        left_toe_out_deg=24.0,
        right_toe_out_deg=10.0,
        knee_ratio=0.908,
        spine_eulers=_make_spine(b2, sw, pitch_comp=3.0, breath_amp=1.0, yaw_bias=5.0),
        neck_euler=(-1.0, sw * 1.5, 7.0),
        head_euler=(-1.8 + b2 * 0.6, sw * 2.5, 14.5 + math.sin(ph * 2.0 + 0.5) * 4.5),
        left_arm_spec=l_arm,
        right_arm_spec=r_arm,
        hips_dz_extra=b2 * 0.012 * hs,
    )


def eval_13_cavaleiro_vazio(t: float, ctx: RigContext) -> PoseSpec:
    """13 Cavaleiro do Vazio — Soberano abissal: base intimidadora, braço esq. erguido c/ palma p/ baixo esmagando o ar + garra dir. baixa."""
    ph = t * math.tau
    b = math.sin(ph)
    clench = 0.5 + 0.5 * math.sin(ph - 0.5)
    sw = math.sin(ph + 0.2) * 0.4
    lm = _landmarks(ctx)
    hs = lm["hs"]

    yaw = 10.0 + sw * 0.8
    hx, hy = sw * 0.005 * hs, 0.0
    l_foot = Vector((+0.225 * hs, -0.040 * hs, ctx.calibrated_ankle_z["Left"]))
    r_foot = Vector((-0.220 * hs, +0.055 * hs, ctx.calibrated_ankle_z["Right"]))

    # Braço direito pesado e baixo pulsando garra gravitacional
    r_pos = _torso_pt(ctx, -0.330 * hs, -0.115 * hs, lm["hips"] + 0.065 * hs + b * 0.014 * hs, (hx, hy), yaw)
    r_arm = ArmSpec(
        hand_pos_w=r_pos,
        elbow_pole_w=_torso_dir(-0.78, 0.58, -0.22, yaw),
        fingers_dir_w=_torso_dir(0.10, -0.45, -0.89, yaw),
        palm_dir_w=_torso_dir(0.92, -0.32, 0.22, yaw),
        clav_down_deg=4.5,
        clav_back_deg=6.0,
        min_elbow_deg=120.0,
        max_elbow_deg=164.0,
        fingers=FingerSpec(
            curl_index=32 + clench * 42,
            curl_mid=38 + clench * 44,
            curl_ring=42 + clench * 44,
            curl_pinky=46 + clench * 42,
            thumb_curl=24 + clench * 24,
            spread=5.0 - clench * 3.0,
        ),
    )

    # Braço esquerdo erguido aberto para o lado-frente com palma voltada para baixo esmagando gravidade!
    l_pos = _torso_pt(
        ctx,
        +0.390 * hs,
        -0.255 * hs - b * 0.014 * hs,
        lm["sh"] - 0.040 * hs + b * 0.022 * hs,
        (hx, hy),
        yaw,
    )
    l_arm = ArmSpec(
        hand_pos_w=l_pos,
        elbow_pole_w=_torso_dir(0.75, 0.42, -0.50, yaw),
        fingers_dir_w=_torso_dir(0.32, -0.88, -0.35, yaw),
        palm_dir_w=_torso_dir(-0.18, -0.38, -0.91, yaw),
        clav_down_deg=-2.0 - b * 0.8,
        clav_back_deg=4.0,
        min_elbow_deg=110.0,
        max_elbow_deg=162.0,
        fingers=FingerSpec(curl_index=28 + clench * 20, curl_mid=34 + clench * 22, curl_ring=40 + clench * 20, curl_pinky=44 + clench * 18, thumb_curl=22, spread=7.5),
    )

    return PoseSpec(
        hips_offset=Vector((hx, hy, 0.0)),
        hips_yaw_deg=yaw,
        hips_roll_deg=sw * 0.4,
        hips_pitch_deg=0.0,
        left_foot_world=l_foot,
        right_foot_world=r_foot,
        left_toe_out_deg=15.0,
        right_toe_out_deg=16.0,
        knee_ratio=0.976,
        spine_eulers=_make_spine(b, sw, pitch_comp=1.5, breath_amp=1.35, yaw_bias=-4.0),
        neck_euler=(-2.2, 1.2, -4.0),
        head_euler=(-4.0 + b * 0.6, 2.5, -8.0 + sw * 2.0),
        left_arm_spec=l_arm,
        right_arm_spec=r_arm,
        hips_dz_extra=b * 0.005 * hs,
    )


def eval_14_oraculo_quantico(t: float, ctx: RigContext) -> PoseSpec:
    """14 Oráculo Quântico — Meditação Ampulheta Vertical (Tai-Chi): mão dir. alta palma p/ baixo e mão esq. baixa palma p/ cima no centro."""
    ph = t * math.tau
    b = math.sin(ph)
    sw = math.sin(ph + 0.5) * 0.35
    lm = _landmarks(ctx)
    hs = lm["hs"]

    yaw = sw * 1.0
    hx, hy = sw * 0.004 * hs, 0.0
    l_foot = Vector((+0.145 * hs, 0.0, ctx.calibrated_ankle_z["Left"]))
    r_foot = Vector((-0.145 * hs, 0.0, ctx.calibrated_ankle_z["Right"]))

    # Mão direita alta no eixo central com palma voltada para baixo (ampulheta superior)
    r_pos = _torso_pt(ctx, -0.070 * hs, -0.310 * hs, lm["sh"] - 0.010 * hs + b * 0.024 * hs, (hx, hy), yaw)
    r_arm = ArmSpec(
        hand_pos_w=r_pos,
        elbow_pole_w=_torso_dir(-0.84, 0.10, -0.53, yaw),
        fingers_dir_w=_torso_dir(0.80, -0.58, -0.15, yaw),
        palm_dir_w=_torso_dir(0.10, 0.15, -0.98, yaw),
        clav_down_deg=-1.0 - b * 0.7,
        clav_back_deg=4.0,
        min_elbow_deg=66.0,
        max_elbow_deg=150.0,
        fingers=FingerSpec(curl_index=12, curl_mid=16, curl_ring=20, curl_pinky=24, thumb_curl=10, spread=4.0),
    )

    # Mão esquerda baixa no eixo central com palma voltada para cima (ampulheta inferior em antifase!)
    l_pos = _torso_pt(ctx, +0.070 * hs, -0.305 * hs, lm["waist"] + 0.045 * hs - b * 0.024 * hs, (hx, hy), yaw)
    l_arm = ArmSpec(
        hand_pos_w=l_pos,
        elbow_pole_w=_torso_dir(0.84, 0.15, -0.52, yaw),
        fingers_dir_w=_torso_dir(-0.80, -0.58, 0.15, yaw),
        palm_dir_w=_torso_dir(-0.10, 0.15, 0.98, yaw),
        clav_down_deg=2.5 + b * 0.6,
        clav_back_deg=4.0,
        min_elbow_deg=72.0,
        max_elbow_deg=152.0,
        fingers=FingerSpec(curl_index=12, curl_mid=16, curl_ring=20, curl_pinky=24, thumb_curl=10, spread=4.0),
    )

    return PoseSpec(
        hips_offset=Vector((hx, hy, 0.0)),
        hips_yaw_deg=yaw,
        hips_roll_deg=0.0,
        hips_pitch_deg=0.0,
        left_foot_world=l_foot,
        right_foot_world=r_foot,
        left_toe_out_deg=10.0,
        right_toe_out_deg=10.0,
        knee_ratio=0.986,
        spine_eulers=_make_spine(b, sw, pitch_comp=1.6, breath_amp=0.85, roll_amp=0.3, yaw_amp=0.4),
        neck_euler=(-1.8, 0.0, 0.0),
        head_euler=(-3.0 + b * 0.5, sw * 1.2, sw * 3.0),
        left_arm_spec=l_arm,
        right_arm_spec=r_arm,
        hips_dz_extra=b * 0.004 * hs,
    )


def eval_15_arcanista_plasma(t: float, ctx: RigContext) -> PoseSpec:
    """15 Arcanista de Plasma — Piromante supernova: braço direito erguido ACIMA DA CABEÇA em garra de plasma + esq. em contrapeso."""
    ph = t * math.tau
    b = math.sin(ph)
    b2 = math.sin(ph * 2.0)
    sw = math.sin(ph + 0.25)
    lm = _landmarks(ctx)
    hs = lm["hs"]

    yaw = 15.0 + sw * 1.4
    hx, hy = -0.012 * hs + sw * 0.008 * hs, 0.0
    l_foot = Vector((+0.195 * hs, -0.075 * hs, ctx.calibrated_ankle_z["Left"]))
    r_foot = Vector((-0.190 * hs, +0.065 * hs, ctx.calibrated_ankle_z["Right"]))

    # Braço direito estendido bem ALTO na diagonal acima do ombro direito sustentando sol de plasma!
    r_pos = _torso_pt(
        ctx,
        -0.385 * hs + math.cos(ph * 2.0) * 0.014 * hs,
        -0.165 * hs - b * 0.016 * hs,
        lm["head"] + 0.245 * hs + b2 * 0.020 * hs,
        (hx, hy),
        yaw,
    )
    r_arm = ArmSpec(
        hand_pos_w=r_pos,
        elbow_pole_w=_torso_dir(-0.82, 0.22, -0.52, yaw),
        fingers_dir_w=_torso_dir(-0.28, -0.25, 0.93, yaw),
        palm_dir_w=_torso_dir(0.62, -0.75, -0.22, yaw),
        clav_down_deg=-16.0 - b2 * 1.0,
        clav_back_deg=4.0,
        min_elbow_deg=128.0,
        max_elbow_deg=164.0,
        fingers=FingerSpec(curl_index=36 + b2 * 12, curl_mid=42 + b2 * 14, curl_ring=46 + b2 * 12, curl_pinky=50 + b2 * 10, thumb_curl=28, spread=10.0),
    )

    # Braço esquerdo aberto baixo-fora em contrapeso de poder
    l_pos = _torso_pt(ctx, +0.375 * hs, +0.065 * hs + b * 0.014 * hs, lm["hips"] + 0.055 * hs - b2 * 0.010 * hs, (hx, hy), yaw)
    l_arm = ArmSpec(
        hand_pos_w=l_pos,
        elbow_pole_w=_torso_dir(0.75, 0.64, -0.16, yaw),
        fingers_dir_w=_torso_dir(0.32, -0.22, -0.92, yaw),
        palm_dir_w=_torso_dir(-0.88, -0.36, -0.30, yaw),
        clav_down_deg=4.0,
        clav_back_deg=7.0,
        min_elbow_deg=126.0,
        max_elbow_deg=165.0,
        fingers=FingerSpec(curl_index=48, curl_mid=54, curl_ring=60, curl_pinky=66, thumb_curl=30, spread=4.5),
    )

    return PoseSpec(
        hips_offset=Vector((hx, hy, 0.0)),
        hips_yaw_deg=yaw,
        hips_roll_deg=-1.8 + sw * 0.8,
        hips_pitch_deg=0.0,
        left_foot_world=l_foot,
        right_foot_world=r_foot,
        left_toe_out_deg=14.0,
        right_toe_out_deg=18.0,
        knee_ratio=0.974,
        spine_eulers=_make_spine(b2, sw, pitch_comp=1.5, breath_amp=1.2, yaw_bias=-5.0),
        neck_euler=(-2.2, 0.0, -5.0),
        head_euler=(-4.0 + b2 * 0.7, 1.5, -10.5 + sw * 3.0),
        left_arm_spec=l_arm,
        right_arm_spec=r_arm,
        hips_dz_extra=b2 * 0.005 * hs,
    )


def eval_16_atirador_fotons(t: float, ctx: RigContext) -> PoseSpec:
    """16 Atirador de Fótons — Franco-atirador tático: perfil lateral -26°, braço esq. estendido na mira + mão dir. pronta no coldre do quadril."""
    ph = t * math.tau
    b = math.sin(ph)
    sw = math.sin(ph + 0.4) * 0.4
    lm = _landmarks(ctx)
    hs = lm["hs"]

    yaw = -26.0 + sw * 0.9
    hx, hy = 0.0, 0.0
    l_foot = Vector((+0.195 * hs, -0.135 * hs, ctx.calibrated_ankle_z["Left"]))
    r_foot = Vector((-0.185 * hs, +0.145 * hs, ctx.calibrated_ankle_z["Right"]))

    # Braço esquerdo estendido longo e firme na linha de mira/sinalização!
    l_pos = _torso_pt(ctx, +0.265 * hs, -0.405 * hs, lm["sh"] - 0.025 * hs + b * 0.008 * hs, (hx, hy), yaw)
    l_arm = ArmSpec(
        hand_pos_w=l_pos,
        elbow_pole_w=_torso_dir(0.65, 0.35, -0.67, yaw),
        fingers_dir_w=_torso_dir(0.18, -0.96, 0.20, yaw),
        palm_dir_w=_torso_dir(-0.88, -0.18, 0.44, yaw),
        clav_down_deg=-1.0,
        clav_back_deg=2.0,
        min_elbow_deg=146.0,
        max_elbow_deg=166.0,
        fingers=FingerSpec(curl_index=10, curl_mid=14, curl_ring=74, curl_pinky=80, thumb_curl=32, spread=2.0),
    )

    # Mão direita recuada pronta no coldre do quadril (quick-draw de pistoleiro/sniper!)
    r_pos = _torso_pt(ctx, -0.265 * hs, +0.035 * hs, lm["hips"] + 0.085 * hs + b * 0.006 * hs, (hx, hy), yaw)
    r_arm = ArmSpec(
        hand_pos_w=r_pos,
        elbow_pole_w=_torso_dir(-0.82, 0.56, -0.12, yaw),
        fingers_dir_w=_torso_dir(0.24, -0.35, -0.90, yaw),
        palm_dir_w=_torso_dir(0.94, 0.20, -0.28, yaw),
        clav_down_deg=3.5,
        clav_back_deg=7.0,
        min_elbow_deg=92.0,
        max_elbow_deg=155.0,
        fingers=FingerSpec(curl_index=24, curl_mid=58, curl_ring=66, curl_pinky=72, thumb_curl=32, spread=2.5),
    )

    return PoseSpec(
        hips_offset=Vector((hx, hy, 0.0)),
        hips_yaw_deg=yaw,
        hips_roll_deg=0.5,
        hips_pitch_deg=0.0,
        left_foot_world=l_foot,
        right_foot_world=r_foot,
        left_toe_out_deg=10.0,
        right_toe_out_deg=28.0,
        knee_ratio=0.968,
        spine_eulers=_make_spine(b, sw, pitch_comp=2.0, breath_amp=0.8, yaw_bias=6.0),
        neck_euler=(-1.2, 0.0, 11.0),
        head_euler=(-2.0 + b * 0.4, 0.0, 22.0 + sw * 3.0),
        left_arm_spec=l_arm,
        right_arm_spec=r_arm,
        hips_dz_extra=b * 0.003 * hs,
    )


def eval_17_tecela_neon(t: float, ctx: RigContext) -> PoseSpec:
    """17 Tecelã Neon — Dançarina estelar em curva S: contrapposto acentuado, braço esq. arqueado ALTO em arco de balé + mão dir. fluida na cintura."""
    ph = t * math.tau
    b = math.sin(ph)
    c = math.cos(ph)
    sw = math.sin(ph)
    lm = _landmarks(ctx)
    hs = lm["hs"]

    yaw = -12.0 + sw * 3.2
    hx, hy = +0.036 * hs + sw * 0.014 * hs, 0.0
    l_foot = Vector((+0.130 * hs, +0.055 * hs, ctx.calibrated_ankle_z["Left"]))
    r_foot = Vector((-0.115 * hs, -0.115 * hs, ctx.calibrated_ankle_z["Right"]))

    # Braço esquerdo arqueado alto em moldura graciosa de dança acima do ombro/cabeça!
    l_pos = _torso_pt(
        ctx,
        +0.305 * hs + c * 0.025 * hs,
        -0.135 * hs - b * 0.022 * hs,
        lm["head"] + 0.165 * hs + b * 0.025 * hs,
        (hx, hy),
        yaw,
    )
    l_arm = ArmSpec(
        hand_pos_w=l_pos,
        elbow_pole_w=_torso_dir(0.92, 0.18, 0.34, yaw),
        fingers_dir_w=_torso_dir(-0.72, -0.42, 0.55, yaw),
        palm_dir_w=_torso_dir(-0.45, -0.45, -0.77, yaw),
        clav_down_deg=-13.0 - b * 1.2,
        clav_back_deg=4.0,
        min_elbow_deg=88.0,
        max_elbow_deg=155.0,
        fingers=FingerSpec(curl_index=8 + b * 6, curl_mid=14 + b * 7, curl_ring=22 + b * 6, curl_pinky=26 + b * 5, thumb_curl=10, spread=8.0),
    )

    # Mão direita varrendo fitas de neon na altura da cintura com elegância
    r_pos = _torso_pt(
        ctx,
        -0.365 * hs - c * 0.022 * hs,
        -0.195 * hs + b * 0.024 * hs,
        lm["waist"] + 0.065 * hs - b * 0.022 * hs,
        (hx, hy),
        yaw,
    )
    r_arm = ArmSpec(
        hand_pos_w=r_pos,
        elbow_pole_w=_torso_dir(-0.85, 0.45, -0.26, yaw),
        fingers_dir_w=_torso_dir(-0.48, -0.72, -0.50, yaw),
        palm_dir_w=_torso_dir(0.32, 0.46, 0.83, yaw),
        clav_down_deg=2.0 + b * 0.8,
        clav_back_deg=5.0,
        min_elbow_deg=105.0,
        max_elbow_deg=162.0,
        fingers=FingerSpec(curl_index=10 - b * 5, curl_mid=16 - b * 6, curl_ring=24 - b * 5, curl_pinky=28 - b * 4, thumb_curl=10, spread=7.5),
    )

    return PoseSpec(
        hips_offset=Vector((hx, hy, 0.0)),
        hips_yaw_deg=yaw,
        hips_roll_deg=5.5 + sw * 1.6,
        hips_pitch_deg=0.0,
        left_foot_world=l_foot,
        right_foot_world=r_foot,
        left_toe_out_deg=14.0,
        right_toe_out_deg=18.0,
        knee_ratio=0.984,
        spine_eulers=_make_spine(b, sw, pitch_comp=1.6, roll_bias=-6.0, roll_amp=1.8, yaw_bias=5.0),
        neck_euler=(-1.8, -2.5, 4.5),
        head_euler=(-3.0 + b * 0.6, -6.5 + sw * 2.2, 10.5 + c * 4.5),
        left_arm_spec=l_arm,
        right_arm_spec=r_arm,
        hips_dz_extra=b * 0.005 * hs,
    )


def eval_18_espectro_fase(t: float, ctx: RigContext) -> PoseSpec:
    """18 Espectro de Fase — Shinobi lunar de perfil estreito (+26°): braço dir. dobrado no colarinho, braço esq. estendido atrás + olhar sobre o ombro."""
    ph = t * math.tau
    b = math.sin(ph)
    b2 = math.sin(ph * 2.0)
    sw = math.sin(ph + 0.3) * 0.7
    lm = _landmarks(ctx)
    hs = lm["hs"]

    yaw = 26.0 + sw * 1.4
    hx, hy = -0.010 * hs, 0.0
    l_foot = Vector((+0.150 * hs, +0.135 * hs, ctx.calibrated_ankle_z["Left"]))
    r_foot = Vector((-0.145 * hs, -0.145 * hs, ctx.calibrated_ankle_z["Right"]))

    # Braço direito dobrado alto cruzando junto ao peito/colarinho (lâmina oculta / selo lunar)
    r_pos = _torso_pt(ctx, +0.025 * hs, -0.255 * hs, lm["sh"] - 0.055 * hs + b * 0.010 * hs, (hx, hy), yaw)
    r_arm = ArmSpec(
        hand_pos_w=r_pos,
        elbow_pole_w=_torso_dir(-0.78, -0.20, -0.59, yaw),
        fingers_dir_w=_torso_dir(0.68, -0.28, 0.68, yaw),
        palm_dir_w=_torso_dir(0.25, 0.92, 0.30, yaw),
        clav_down_deg=1.5,
        clav_back_deg=3.0,
        min_elbow_deg=50.0,
        max_elbow_deg=140.0,
        fingers=FingerSpec(curl_index=10, curl_mid=12, curl_ring=82, curl_pinky=88, thumb_curl=40, spread=1.5),
    )

    # Braço esquerdo varrido baixo-atrás do quadril em silhueta afiada de shinobi
    l_pos = _torso_pt(ctx, +0.265 * hs, +0.225 * hs + b2 * 0.012 * hs, lm["hips"] + 0.085 * hs - b * 0.010 * hs, (hx, hy), yaw)
    l_arm = ArmSpec(
        hand_pos_w=l_pos,
        elbow_pole_w=_torso_dir(0.55, 0.80, -0.22, yaw),
        fingers_dir_w=_torso_dir(0.18, 0.62, -0.76, yaw),
        palm_dir_w=_torso_dir(-0.92, 0.34, 0.18, yaw),
        clav_down_deg=3.5,
        clav_back_deg=10.0,
        min_elbow_deg=124.0,
        max_elbow_deg=166.0,
        fingers=FingerSpec(curl_index=24, curl_mid=28, curl_ring=34, curl_pinky=40, thumb_curl=18, spread=3.0),
    )

    return PoseSpec(
        hips_offset=Vector((hx, hy, 0.0)),
        hips_yaw_deg=yaw,
        hips_roll_deg=-1.2,
        hips_pitch_deg=0.0,
        left_foot_world=l_foot,
        right_foot_world=r_foot,
        left_toe_out_deg=28.0,
        right_toe_out_deg=8.0,
        knee_ratio=0.955,
        spine_eulers=_make_spine(b, sw, pitch_comp=2.2, yaw_bias=-5.0),
        neck_euler=(-1.4, 0.0, -11.0),
        head_euler=(-2.4 + b * 0.5, 2.0, -23.0 + sw * 2.5),
        left_arm_spec=l_arm,
        right_arm_spec=r_arm,
        hips_dz_extra=b * 0.004 * hs,
    )


def eval_19_invocador_cosmico(t: float, ctx: RigContext) -> PoseSpec:
    """19 Invocador Cósmico — Arauto celestial: braço dir. erguido bem ALTO chamando as estrelas + mão esq. sobre o coração."""
    ph = t * math.tau
    b = math.sin(ph)
    sw = math.sin(ph + 0.35) * 0.5
    lm = _landmarks(ctx)
    hs = lm["hs"]

    yaw = -7.0 + sw * 1.0
    hx, hy = sw * 0.005 * hs, 0.0
    l_foot = Vector((+0.150 * hs, -0.025 * hs, ctx.calibrated_ankle_z["Left"]))
    r_foot = Vector((-0.150 * hs, +0.025 * hs, ctx.calibrated_ankle_z["Right"]))

    # Braço direito erguido majestosamente bem ALTO em direção às constelações!
    r_pos = _torso_pt(
        ctx,
        -0.255 * hs + math.cos(ph) * 0.016 * hs,
        -0.225 * hs - b * 0.014 * hs,
        lm["head"] + 0.215 * hs + b * 0.022 * hs,
        (hx, hy),
        yaw,
    )
    r_arm = ArmSpec(
        hand_pos_w=r_pos,
        elbow_pole_w=_torso_dir(-0.82, -0.25, -0.52, yaw),
        fingers_dir_w=_torso_dir(-0.14, -0.25, 0.96, yaw),
        palm_dir_w=_torso_dir(0.68, -0.72, -0.14, yaw),
        clav_down_deg=-15.0 - b * 1.0,
        clav_back_deg=4.0,
        min_elbow_deg=110.0,
        max_elbow_deg=164.0,
        fingers=FingerSpec(curl_index=8 + b * 4, curl_mid=12 + b * 4, curl_ring=16 + b * 4, curl_pinky=20 + b * 3, thumb_curl=8, spread=8.5),
    )

    # Mão esquerda pousada serenamente sobre o coração/esterno
    l_pos = _torso_pt(ctx, +0.045 * hs, -0.245 * hs, lm["chest"] + 0.030 * hs + b * 0.008 * hs, (hx, hy), yaw)
    l_arm = ArmSpec(
        hand_pos_w=l_pos,
        elbow_pole_w=_torso_dir(0.84, 0.15, -0.52, yaw),
        fingers_dir_w=_torso_dir(-0.88, 0.24, 0.40, yaw),
        palm_dir_w=_torso_dir(0.24, 0.94, -0.22, yaw),
        clav_down_deg=2.5,
        clav_back_deg=4.0,
        min_elbow_deg=54.0,
        max_elbow_deg=145.0,
        fingers=FingerSpec(curl_index=14, curl_mid=18, curl_ring=22, curl_pinky=26, thumb_curl=12, spread=2.0),
    )

    return PoseSpec(
        hips_offset=Vector((hx, hy, 0.0)),
        hips_yaw_deg=yaw,
        hips_roll_deg=sw * 0.5,
        hips_pitch_deg=0.0,
        left_foot_world=l_foot,
        right_foot_world=r_foot,
        left_toe_out_deg=10.0,
        right_toe_out_deg=10.0,
        knee_ratio=0.988,
        spine_eulers=_make_spine(b, sw, pitch_comp=1.4, breath_amp=1.05, yaw_bias=3.0),
        neck_euler=(-2.5, 0.0, 3.0),
        head_euler=(-4.6 + b * 0.8, 1.2, 5.5 + sw * 2.5),
        left_arm_spec=l_arm,
        right_arm_spec=r_arm,
        hips_dz_extra=b * 0.004 * hs,
    )


def eval_20_holografico(t: float, ctx: RigContext) -> PoseSpec:
    """20 Holográfico — Artífice digital: ambas as mãos à frente manipulando/deslizando console holográfico com dedos assíncronos."""
    ph = t * math.tau
    b = math.sin(ph)
    b2 = math.sin(ph * 2.0)
    b3 = math.sin(ph * 3.0)
    c2 = math.cos(ph * 2.0)
    sw = math.sin(ph + 0.2) * 0.6
    lm = _landmarks(ctx)
    hs = lm["hs"]

    yaw = -11.0 + sw * 1.4
    hx, hy = sw * 0.008 * hs, 0.0
    l_foot = Vector((+0.155 * hs, -0.045 * hs, ctx.calibrated_ankle_z["Left"]))
    r_foot = Vector((-0.155 * hs, +0.055 * hs, ctx.calibrated_ankle_z["Right"]))

    # Mão direita aberta-alta deslizando no canto superior do painel holográfico largo
    r_pos = _torso_pt(
        ctx,
        -0.315 * hs + c2 * 0.036 * hs,
        -0.355 * hs - b2 * 0.016 * hs,
        lm["sh"] - 0.030 * hs + b * 0.020 * hs,
        (hx, hy),
        yaw,
    )
    r_arm = ArmSpec(
        hand_pos_w=r_pos,
        elbow_pole_w=_torso_dir(-0.78, 0.30, -0.55, yaw),
        fingers_dir_w=_torso_dir(0.18, -0.96, 0.20, yaw),
        palm_dir_w=_torso_dir(0.18, -0.20, -0.96, yaw),
        clav_down_deg=0.5,
        clav_back_deg=2.5,
        min_elbow_deg=98.0,
        max_elbow_deg=158.0,
        fingers=FingerSpec(
            curl_index=8 + b3 * 8,
            curl_mid=18 - b3 * 10,
            curl_ring=44 + b2 * 10,
            curl_pinky=52 + b2 * 8,
            thumb_curl=18,
            spread=6.0,
        ),
    )

    # Mão esquerda aberta-baixa projetando base lateral do holopainel (palma p/ cima estável)
    l_pos = _torso_pt(
        ctx,
        +0.335 * hs - b * 0.016 * hs,
        -0.335 * hs + b2 * 0.010 * hs,
        lm["waist"] + 0.085 * hs + b * 0.014 * hs,
        (hx, hy),
        yaw,
    )
    l_arm = ArmSpec(
        hand_pos_w=l_pos,
        elbow_pole_w=_torso_dir(0.78, 0.35, -0.52, yaw),
        fingers_dir_w=_torso_dir(-0.22, -0.95, 0.22, yaw),
        palm_dir_w=_torso_dir(-0.20, 0.22, 0.95, yaw),
        clav_down_deg=2.5,
        clav_back_deg=3.0,
        min_elbow_deg=102.0,
        max_elbow_deg=158.0,
        fingers=FingerSpec(curl_index=12, curl_mid=16, curl_ring=22, curl_pinky=26, thumb_curl=12, spread=6.0),
    )

    return PoseSpec(
        hips_offset=Vector((hx, hy, 0.0)),
        hips_yaw_deg=yaw,
        hips_roll_deg=sw * 0.7,
        hips_pitch_deg=0.0,
        left_foot_world=l_foot,
        right_foot_world=r_foot,
        left_toe_out_deg=12.0,
        right_toe_out_deg=12.0,
        knee_ratio=0.984,
        spine_eulers=_make_spine(b, sw, pitch_comp=1.9, yaw_bias=4.0),
        neck_euler=(-1.0, 2.8 + b2 * 1.5, 4.5 + c2 * 2.5),
        head_euler=(-1.6 + b * 0.5, 7.5 + b2 * 3.5, 9.0 + c2 * 5.0),
        left_arm_spec=l_arm,
        right_arm_spec=r_arm,
        hips_dz_extra=b * 0.003 * hs,
    )


def eval_21_nucleo_primordial(t: float, ctx: RigContext) -> PoseSpec:
    """21 Núcleo Primordial — Soberano de ANU: postura imperial simétrica, AMBOS os braços abertos largos em V descendente majestoso c/ palmas à frente!"""
    ph = t * math.tau
    b = math.sin(ph)
    sw = math.sin(ph + 0.2) * 0.3
    lm = _landmarks(ctx)
    hs = lm["hs"]

    yaw = sw * 0.8
    hx, hy = 0.0, 0.0
    l_foot = Vector((+0.215 * hs, 0.0, ctx.calibrated_ankle_z["Left"]))
    r_foot = Vector((-0.215 * hs, 0.0, ctx.calibrated_ankle_z["Right"]))

    # Braços bem abertos em V soberano descendente (presença imperial majestosa!)
    spread_x = 0.430 * hs + b * 0.016 * hs
    spread_y = -0.105 * hs - b * 0.012 * hs
    spread_z = lm["waist"] + 0.035 * hs + b * 0.020 * hs

    r_arm = ArmSpec(
        hand_pos_w=_torso_pt(ctx, -spread_x, spread_y, spread_z, (hx, hy), yaw),
        elbow_pole_w=_torso_dir(-0.55, 0.72, -0.42, yaw),
        fingers_dir_w=_torso_dir(-0.62, -0.35, -0.70, yaw),
        palm_dir_w=_torso_dir(0.32, -0.88, 0.35, yaw),
        clav_down_deg=2.5 - b * 0.9,
        clav_back_deg=7.0,
        min_elbow_deg=134.0,
        max_elbow_deg=165.0,
        fingers=FingerSpec(curl_index=10 + b * 4, curl_mid=14 + b * 4, curl_ring=18 + b * 4, curl_pinky=22 + b * 3, thumb_curl=8, spread=7.5),
    )
    l_arm = ArmSpec(
        hand_pos_w=_torso_pt(ctx, +spread_x, spread_y, spread_z, (hx, hy), yaw),
        elbow_pole_w=_torso_dir(0.55, 0.72, -0.42, yaw),
        fingers_dir_w=_torso_dir(0.62, -0.35, -0.70, yaw),
        palm_dir_w=_torso_dir(-0.32, -0.88, 0.35, yaw),
        clav_down_deg=2.5 - b * 0.9,
        clav_back_deg=7.0,
        min_elbow_deg=134.0,
        max_elbow_deg=165.0,
        fingers=FingerSpec(curl_index=10 + b * 4, curl_mid=14 + b * 4, curl_ring=18 + b * 4, curl_pinky=22 + b * 3, thumb_curl=8, spread=7.5),
    )

    return PoseSpec(
        hips_offset=Vector((hx, hy, 0.0)),
        hips_yaw_deg=yaw,
        hips_roll_deg=0.0,
        hips_pitch_deg=0.0,
        left_foot_world=l_foot,
        right_foot_world=r_foot,
        left_toe_out_deg=15.0,
        right_toe_out_deg=15.0,
        knee_ratio=0.986,
        spine_eulers=_make_spine(b, sw, pitch_comp=1.3, breath_amp=1.3, roll_amp=0.2, yaw_amp=0.3),
        neck_euler=(-2.2, 0.0, 0.0),
        head_euler=(-4.0 + b * 0.7, 0.0, sw * 2.5),
        left_arm_spec=l_arm,
        right_arm_spec=r_arm,
        hips_dz_extra=b * 0.005 * hs,
    )


def eval_22_arconte_eter(t: float, ctx: RigContext) -> PoseSpec:
    """22 Arconte do Éter (Classe Secreta) — Asas cósmicas ascendentes assimétricas: braço dir. coroa celeste bem alta + braço esq. varredura orbital ascendente!"""
    ph = t * math.tau
    b = math.sin(ph)
    c = math.cos(ph)
    sw = math.sin(ph + 0.3) * 0.6
    lm = _landmarks(ctx)
    hs = lm["hs"]

    yaw = 14.0 + sw * 1.4
    hx, hy = -0.016 * hs + sw * 0.010 * hs, 0.0
    l_foot = Vector((+0.175 * hs, -0.085 * hs, ctx.calibrated_ankle_z["Left"]))
    r_foot = Vector((-0.165 * hs, +0.075 * hs, ctx.calibrated_ankle_z["Right"]))

    # Braço direito erguido bem alto em coroa astral celeste (palma p/ frente-cima)
    r_pos = _torso_pt(
        ctx,
        -0.335 * hs + c * 0.018 * hs,
        -0.175 * hs - b * 0.016 * hs,
        lm["head"] + 0.225 * hs + b * 0.024 * hs,
        (hx, hy),
        yaw,
    )
    r_arm = ArmSpec(
        hand_pos_w=r_pos,
        elbow_pole_w=_torso_dir(-0.85, 0.15, -0.50, yaw),
        fingers_dir_w=_torso_dir(-0.22, -0.35, 0.91, yaw),
        palm_dir_w=_torso_dir(0.55, -0.78, 0.28, yaw),
        clav_down_deg=-14.0 - b * 1.0,
        clav_back_deg=5.0,
        min_elbow_deg=118.0,
        max_elbow_deg=164.0,
        fingers=FingerSpec(curl_index=10 + b * 6, curl_mid=14 + b * 6, curl_ring=18 + b * 5, curl_pinky=22 + b * 4, thumb_curl=10, spread=8.5),
    )

    # Braço esquerdo aberto largo em arco ascendente sustentando meteoro orbital (palma p/ cima!)
    l_pos = _torso_pt(
        ctx,
        +0.440 * hs - c * 0.016 * hs,
        -0.195 * hs + b * 0.016 * hs,
        lm["sh"] + 0.075 * hs - b * 0.020 * hs,
        (hx, hy),
        yaw,
    )
    l_arm = ArmSpec(
        hand_pos_w=l_pos,
        elbow_pole_w=_torso_dir(0.68, 0.35, -0.64, yaw),
        fingers_dir_w=_torso_dir(0.75, -0.45, 0.48, yaw),
        palm_dir_w=_torso_dir(-0.22, 0.22, 0.95, yaw),
        clav_down_deg=-8.5 + b * 0.8,
        clav_back_deg=4.5,
        min_elbow_deg=124.0,
        max_elbow_deg=164.0,
        fingers=FingerSpec(curl_index=12 - b * 5, curl_mid=16 - b * 5, curl_ring=20 - b * 5, curl_pinky=24 - b * 4, thumb_curl=10, spread=8.0),
    )

    return PoseSpec(
        hips_offset=Vector((hx, hy, 0.0)),
        hips_yaw_deg=yaw,
        hips_roll_deg=sw * 0.8,
        hips_pitch_deg=0.0,
        left_foot_world=l_foot,
        right_foot_world=r_foot,
        left_toe_out_deg=12.0,
        right_toe_out_deg=14.0,
        knee_ratio=0.985,
        spine_eulers=_make_spine(b, sw, pitch_comp=1.4, breath_amp=1.15, yaw_bias=-4.0),
        neck_euler=(-2.2, 1.0, -4.0),
        head_euler=(-3.8 + b * 0.7, 2.2 + sw * 1.2, -8.5 + sw * 3.0),
        left_arm_spec=l_arm,
        right_arm_spec=r_arm,
        hips_dz_extra=b * 0.005 * hs,
    )


# ---------------------------------------------------------------------------
# Catálogo completo das 23 Classes
# ---------------------------------------------------------------------------

CLASS_SPECS: List[Tuple[str, str, str, Callable[[float, RigContext], PoseSpec]]] = [
    ("sucateiro",          "Class_00_Sucateiro",        "00 Sucateiro (Mão na Cintura)",         eval_00_sucateiro),
    ("bio_alquimista",     "Class_01_BioAlquimista",    "01 Bio-Alquimista (Esporo Alto)",       eval_01_bio_alquimista),
    ("luminar",            "Class_02_Luminar",          "02 Luminar (Cálice Solar)",             eval_02_luminar),
    ("terraformador",      "Class_03_Terraformador",    "03 Terraformador (Braços Cruzados)",    eval_03_terraformador),
    ("vanguarda",          "Class_04_Vanguarda",        "04 Vanguarda (Guarda Escudo)",          eval_04_vanguarda),
    ("emissario",          "Class_05_Emissario",        "05 Emissário (Mão Atrás Costas)",       eval_05_emissario),
    ("sintetizador",       "Class_06_Sintetizador",     "06 Sintetizador (Maestro)",             eval_06_sintetizador),
    ("lancador_orbital",   "Class_07_LancadorOrbital",  "07 Lançador Orbital (Impulso)",         eval_07_lancador_orbital),
    ("cibermonge",         "Class_08_Cibermonge",       "08 Cibermonge (Kung Fu Chi)",           eval_08_cibermonge),
    ("psionico",           "Class_09_Psionico",         "09 Psiônico (Dedos na Têmpora)",        eval_09_psionico),
    ("cronomante_estelar", "Class_10_CronomanteEstelar","10 Cronomante (Astrolábio Pulso)",      eval_10_cronomante_estelar),
    ("ronin_cristal",      "Class_11_RoninCristal",     "11 Ronin Cristal (Samurai Iaido)",      eval_11_ronin_cristal),
    ("saqueador",          "Class_12_Saqueador",        "12 Saqueador (Agachado Felino)",        eval_12_saqueador),
    ("cavaleiro_vazio",    "Class_13_CavaleiroVazio",   "13 Cavaleiro Vazio (Garra Abissal)",    eval_13_cavaleiro_vazio),
    ("oraculo_quantico",   "Class_14_OraculoQuantico",  "14 Oráculo Quântico (Ampulheta)",       eval_14_oraculo_quantico),
    ("arcanista_plasma",   "Class_15_ArcanistaPlasma",  "15 Arcanista Plasma (Mão no Alto)",     eval_15_arcanista_plasma),
    ("atirador_fotons",    "Class_16_AtiradorFotons",   "16 Atirador Fótons (Sniper Perfil)",    eval_16_atirador_fotons),
    ("tecela_neon",        "Class_17_TecelaNeon",       "17 Tecelã Neon (Arco Dança S)",         eval_17_tecela_neon),
    ("espectro_fase",      "Class_18_EspectroFase",     "18 Espectro Fase (Shinobi Perfil)",     eval_18_espectro_fase),
    ("invocador_cosmico",  "Class_19_InvocadorCosmico", "19 Invocador (Coração + Céu)",          eval_19_invocador_cosmico),
    ("holografico",        "Class_20_Holografico",      "20 Holográfico (Console Holo)",         eval_20_holografico),
    ("nucleo_primordial",  "Class_21_NucleoPrimordial", "21 Núcleo Primordial (V Soberano)",     eval_21_nucleo_primordial),
    ("arconte_eter",       "Class_21_NucleoPrimordial", "22 Arconte Éter (Asas Cósmicas)",       eval_22_arconte_eter),
]


# ---------------------------------------------------------------------------
# Render de preview rápido por classe (Cycles CPU) para contact sheet QA
# ---------------------------------------------------------------------------


def _render_studio_preview(arm: bpy.types.Object, mesh: Optional[bpy.types.Object], out_png: str) -> None:
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = 12
    scene.cycles.use_denoising = False
    scene.cycles.max_bounces = 2
    scene.cycles.diffuse_bounces = 1
    scene.cycles.glossy_bounces = 1
    scene.render.resolution_x = 400
    scene.render.resolution_y = 500
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = "PNG"
    scene.render.filepath = out_png

    # Fundo de estúdio escuro elegante (contraste alto para silhueta)
    world = bpy.data.worlds.new("QAStudioWorld")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs[0].default_value = (0.045, 0.065, 0.115, 1.0)
        bg.inputs[1].default_value = 0.75

    # Pedestal circular fino no piso Y=0 / Z=0 para validar aterramento real dos pés
    bpy.ops.mesh.primitive_cylinder_add(vertices=40, radius=0.58, depth=0.02, location=(0.0, 0.0, -0.011))
    pad = bpy.context.active_object
    pad_mat = bpy.data.materials.new("PadMat")
    pad_mat.use_nodes = True
    p_bsdf = pad_mat.node_tree.nodes.get("Principled BSDF")
    if p_bsdf:
        p_bsdf.inputs["Base Color"].default_value = (0.12, 0.22, 0.34, 1.0)
        p_bsdf.inputs["Roughness"].default_value = 0.45
    pad.data.materials.append(pad_mat)

    # Override de material clay-metálico azul-prata limpo se malha não tiver texturas empacotadas
    if mesh is not None:
        clay = bpy.data.materials.new("SilhouetteClayMat")
        clay.use_nodes = True
        bsdf = clay.node_tree.nodes.get("Principled BSDF")
        if bsdf:
            bsdf.inputs["Base Color"].default_value = (0.76, 0.80, 0.88, 1.0)
            bsdf.inputs["Metallic"].default_value = 0.18
            bsdf.inputs["Roughness"].default_value = 0.38
        mesh.data.materials.clear()
        mesh.data.materials.append(clay)

    # Iluminação 3 pontos
    def _add_light(name: str, loc: Tuple[float, float, float], energy: float, color: Tuple[float, float, float], size: float) -> None:
        ld = bpy.data.lights.new(name=name, type="AREA")
        ld.energy = energy
        ld.color = color
        ld.size = size
        lo = bpy.data.objects.new(name=name, object_data=ld)
        scene.collection.objects.link(lo)
        lo.location = loc
        direction = Vector((0.0, 0.0, 0.95)) - Vector(loc)
        lo.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()

    _add_light("KeyLight", (-1.8, -2.6, 2.5), 260.0, (1.0, 0.95, 0.88), 1.4)
    _add_light("FillLight", (2.1, -2.0, 1.4), 110.0, (0.55, 0.78, 1.0), 1.8)
    _add_light("RimLight", (0.8, 2.4, 2.3), 320.0, (0.35, 0.88, 1.0), 1.2)

    # Câmera frontal enquadrando corpo inteiro (dos pés Z=0 até mãos erguidas Z=1.85)
    cam_d = bpy.data.cameras.new("QACam")
    cam_d.lens = 50.0
    cam_o = bpy.data.objects.new("QACam", cam_d)
    scene.collection.objects.link(cam_o)
    cam_o.location = Vector((0.0, -3.15, 0.96))
    direction = Vector((0.0, 0.0, 0.90)) - cam_o.location
    cam_o.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()
    scene.camera = cam_o

    bpy.ops.render.render(write_still=True)


# ---------------------------------------------------------------------------
# Pipeline principal de exportação + verificação + contact sheet
# ---------------------------------------------------------------------------


def author_single_class(
    class_id: str,
    model_stem: str,
    label_pt: str,
    eval_fn: Callable[[float, RigContext], PoseSpec],
    render_png: Optional[str] = None,
) -> Dict[str, Any]:
    model_fbx = os.path.join(CLASSES_DIR, f"{model_stem}.fbx")
    out_fbx = os.path.join(OUT_ANIM_DIR, f"Idle_Authored_{class_id}.fbx")
    if not os.path.exists(model_fbx):
        raise FileNotFoundError(f"Modelo fonte ausente: {model_fbx}")

    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.render.fps = FPS
    scene.render.fps_base = 1.0

    bpy.ops.import_scene.fbx(filepath=model_fbx)
    arm = next((o for o in bpy.data.objects if o.type == "ARMATURE"), None)
    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    mesh = max(meshes, key=lambda o: len(o.data.vertices)) if meshes else None
    if arm is None:
        raise RuntimeError(f"Sem Armature em {model_fbx}")
    for o in list(bpy.data.objects):
        if o != arm and o != mesh:
            bpy.data.objects.remove(o, do_unlink=True)

    arm.name = "Armature"
    arm.animation_data_clear()
    for pb in arm.pose.bones:
        pb.rotation_mode = "QUATERNION"
        pb.location = (0.0, 0.0, 0.0)
        pb.rotation_quaternion = (1.0, 0.0, 0.0, 0.0)
        pb.scale = (1.0, 1.0, 1.0)
    bpy.context.view_layer.update()

    ctx = RigContext(arm, mesh)
    arm_mod = next((m for m in mesh.modifiers if m.type == "ARMATURE"), None) if mesh else None

    # 1. Calibração Z das solas em 2 iterações na malha deformada (alvo +0.4 mm)
    if mesh is not None and arm_mod is not None:
        arm_mod.show_viewport = True
        for _ in range(2):
            spec0 = eval_fn(0.0, ctx)
            ctx.solve_pose(spec0)
            ctx.apply_to_armature()
            bpy.context.view_layer.update()
            V_def0 = _eval_deformed_world_verts(mesh)
            fz0, _, _ = _measure_foot_sole_z(V_def0, ctx)
            for s in ("Left", "Right"):
                ctx.calibrated_ankle_z[s] += 0.0004 - fz0[s]
        arm_mod.show_viewport = False

    # 2. Amostragem matemática pura dos 204 frames (Frames 1..203 + fechamento exato F204 == F1)
    sampled_loc: Dict[int, Vector] = {}
    sampled_quat: Dict[int, Dict[str, Quaternion]] = {}
    ankle_xy_L: List[Tuple[float, float]] = []
    ankle_xy_R: List[Tuple[float, float]] = []
    elbow_list: List[float] = []
    knee_list: List[float] = []
    wrist_max = 0.0
    head_pitch_list: List[float] = []
    hips_yaw_list: List[float] = []

    hips_fwd_local = ctx.rest_R["mixamorig:Hips"].transposed() @ W_F
    head_fwd_local = ctx.rest_R["mixamorig:Head"].transposed() @ W_F

    for f in range(FRAME_START, FRAME_END):
        t_norm = float(f - FRAME_START) / float(FRAME_END - FRAME_START)
        spec = eval_fn(t_norm, ctx)
        ctx.solve_pose(spec)
        sampled_loc[f] = ctx.loc["mixamorig:Hips"].copy()
        sampled_quat[f] = {bn: ctx.quat[bn].copy() for bn in ctx.topo_bones}

        lf_p = ctx.M_world["mixamorig:LeftFoot"].translation
        rf_p = ctx.M_world["mixamorig:RightFoot"].translation
        ankle_xy_L.append((float(lf_p.x), float(lf_p.y)))
        ankle_xy_R.append((float(rf_p.x), float(rf_p.y)))

        hips_M = ctx.M_world["mixamorig:Hips"]
        head_M = ctx.M_world["mixamorig:Head"]
        h_fwd = (hips_M.to_quaternion().to_matrix() @ hips_fwd_local).normalized()
        hips_yaw_list.append(math.degrees(math.atan2(h_fwd.x, -h_fwd.y)))
        hd_fwd = (head_M.to_quaternion().to_matrix() @ head_fwd_local).normalized()
        head_pitch_list.append(math.degrees(math.atan2(-hd_fwd.z, max(1e-6, math.hypot(hd_fwd.x, hd_fwd.y)))))

        knee_list.extend([ctx.last_knee_deg["Left"], ctx.last_knee_deg["Right"]])
        elbow_list.extend([ctx.last_elbow_deg["Left"], ctx.last_elbow_deg["Right"]])
        wrist_max = max(wrist_max, ctx.last_wrist_total_deg["Left"], ctx.last_wrist_total_deg["Right"])

    sampled_loc[FRAME_END] = sampled_loc[FRAME_START].copy()
    sampled_quat[FRAME_END] = {bn: q.copy() for bn, q in sampled_quat[FRAME_START].items()}

    # Continuidade de hemisfério de quatérnios (Frames 1..204)
    for bn in ctx.topo_bones:
        prev_q: Optional[Quaternion] = None
        for f in range(FRAME_START, FRAME_END + 1):
            q = sampled_quat[f][bn]
            if prev_q is not None and prev_q.dot(q) < 0.0:
                q = -q
                sampled_quat[f][bn] = q
            prev_q = q
        if sampled_quat[FRAME_START][bn].dot(sampled_quat[FRAME_END][bn]) < 0.999:
            raise RuntimeError(f"Quebra de hemisfério entre F1 e F204 em {class_id}/{bn}")

    # 3. Medição real de altura da sola no Frame 1 e render opcional de preview
    foot_z_mm = [0.0, 0.0]
    if mesh is not None and arm_mod is not None:
        arm_mod.show_viewport = True
        ctx.loc["mixamorig:Hips"] = sampled_loc[FRAME_START]
        for bn in ctx.topo_bones:
            ctx.quat[bn] = sampled_quat[FRAME_START][bn]
        ctx.update_fk()
        ctx.apply_to_armature()
        bpy.context.view_layer.update()
        V_def1 = _eval_deformed_world_verts(mesh)
        fz, _, _ = _measure_foot_sole_z(V_def1, ctx)
        foot_z_mm = [round(fz["Left"] * 1000.0, 2), round(fz["Right"] * 1000.0, 2)]
        if render_png:
            os.makedirs(os.path.dirname(render_png), exist_ok=True)
            _render_studio_preview(arm, mesh, render_png)
        arm_mod.show_viewport = False

    # 4. Construção da Action "Scene": Frame 0 = T-Pose (CONSTANT), Frames 1..204 = LINEAR
    arm.animation_data_clear()
    arm.animation_data_create()
    act = bpy.data.actions.new(name="Scene")
    arm.animation_data.action = act

    id_q = Quaternion((1.0, 0.0, 0.0, 0.0))
    for bn in ctx.topo_bones:
        dp_rot = f'pose.bones["{bn}"].rotation_quaternion'
        fcs_rot = [act.fcurves.new(data_path=dp_rot, index=i) for i in range(4)]
        for i in range(4):
            kp0 = fcs_rot[i].keyframe_points.insert(FRAME_TPOSE, id_q[i])
            kp0.interpolation = "CONSTANT"
        for f in range(FRAME_START, FRAME_END + 1):
            q = sampled_quat[f][bn]
            for i in range(4):
                kp = fcs_rot[i].keyframe_points.insert(f, q[i])
                kp.interpolation = "LINEAR"

        if bn == "mixamorig:Hips":
            dp_loc = f'pose.bones["{bn}"].location'
            fcs_loc = [act.fcurves.new(data_path=dp_loc, index=i) for i in range(3)]
            for i in range(3):
                kp0 = fcs_loc[i].keyframe_points.insert(FRAME_TPOSE, 0.0)
                kp0.interpolation = "CONSTANT"
            for f in range(FRAME_START, FRAME_END + 1):
                loc = sampled_loc[f]
                for i in range(3):
                    kp = fcs_loc[i].keyframe_points.insert(f, loc[i])
                    kp.interpolation = "LINEAR"

    for fc in act.fcurves:
        fc.update()

    # 5. Exportar FBX (Frame 0 = bind pose, Frames 1..204 = take Scene sem simplificação)
    scene.render.fps = FPS
    scene.render.fps_base = 1.0
    scene.frame_start = FRAME_START
    scene.frame_end = FRAME_END
    scene.frame_set(FRAME_TPOSE)
    bpy.context.view_layer.update()

    os.makedirs(OUT_ANIM_DIR, exist_ok=True)
    bpy.ops.object.select_all(action="DESELECT")
    arm.select_set(True)
    bpy.context.view_layer.objects.active = arm

    bpy.ops.export_scene.fbx(
        filepath=out_fbx,
        use_selection=True,
        apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_UNITS",
        bake_space_transform=False,
        object_types={"ARMATURE"},
        add_leaf_bones=False,
        bake_anim=True,
        bake_anim_use_all_bones=True,
        bake_anim_use_nla_strips=False,
        bake_anim_use_all_actions=False,
        bake_anim_force_startend_keying=True,
        bake_anim_step=1.0,
        bake_anim_simplify_factor=0.0,
        axis_forward="-Z",
        axis_up="Y",
    )

    # 6. Verificação binária obrigatória
    fbx_chk = verify_exported_fbx_binary(out_fbx)

    def _slide_mm(pts: List[Tuple[float, float]]) -> float:
        arr = np.asarray(pts, dtype=np.float64)
        return float(np.linalg.norm(arr[:, None, :] - arr[None, :, :], axis=2).max()) * 1000.0

    slide_L = _slide_mm(ankle_xy_L)
    slide_R = _slide_mm(ankle_xy_R)
    head_pitch_mean = float(np.mean(head_pitch_list))
    hips_yaw_mean = float(np.mean(hips_yaw_list))

    # Portões de segurança anatômica reais
    hard_errs: List[str] = []
    if max(slide_L, slide_R) > 0.5:
        hard_errs.append(f"foot_slide=[{slide_L:.2f},{slide_R:.2f}]mm > 0.5mm")
    if fbx_chk["tpose_pop"]:
        hard_errs.append("tpose_pop=True")
    if not (-3.0 <= foot_z_mm[0] <= 4.0 and -3.0 <= foot_z_mm[1] <= 4.0):
        hard_errs.append(f"foot_z_mm={foot_z_mm} fora de [-3,+4]mm")
    if head_pitch_mean > 0.5:
        hard_errs.append(f"head_pitch_mean={head_pitch_mean:+.2f}d > +0.5d (queixo baixo)")
    if wrist_max > 35.0:
        hard_errs.append(f"wrist_max={wrist_max:.1f}d > 35d")
    if hard_errs:
        raise RuntimeError(f"FALHA ANATÔMICA em {class_id}: " + "; ".join(hard_errs))

    res = {
        "class_id": class_id,
        "label_pt": label_pt,
        "fbx": out_fbx,
        "kb": round(os.path.getsize(out_fbx) / 1024.0, 1),
        "foot_z_mm": foot_z_mm,
        "slide_mm": [round(slide_L, 3), round(slide_R, 3)],
        "hips_yaw_deg": round(hips_yaw_mean, 1),
        "head_pitch_deg": round(head_pitch_mean, 1),
        "knee_range": [round(min(knee_list), 1), round(max(knee_list), 1)],
        "elbow_range": [round(min(elbow_list), 1), round(max(elbow_list), 1)],
        "wrist_max_deg": round(wrist_max, 1),
        "tpose_pop": bool(fbx_chk["tpose_pop"]),
    }
    print(
        f"[OK] {class_id:20s} | {res['kb']:6.1f} KB | yaw={res['hips_yaw_deg']:+5.1f}d | "
        f"footZ={foot_z_mm}mm | slide={res['slide_mm']}mm | knees={res['knee_range']} | "
        f"elbows={res['elbow_range']} | wristMax={res['wrist_max_deg']:.1f}d | headP={res['head_pitch_deg']:+.1f}d"
    )
    return res


def _build_contact_sheet(rendered_items: List[Tuple[str, str]], out_path: str) -> None:
    """Monta grade 6×4 com legenda de cada uma das 23 classes usando Pillow (PIL)."""
    try:
        from PIL import Image, ImageDraw, ImageFont
    except ImportError:
        print("[WARN] Pillow não disponível no Python do Blender — pulando montagem aqui (use python3 externo).")
        return

    cols, rows = 6, 4
    cell_w, cell_h = 400, 500
    pad = 12
    header_h = 64
    canvas = Image.new("RGB", (cols * cell_w + (cols + 1) * pad, header_h + rows * cell_h + (rows + 1) * pad), (10, 14, 24))
    draw = ImageDraw.Draw(canvas)

    try:
        font_title = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 26)
        font_label = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 16)
    except Exception:
        font_title = ImageFont.load_default()
        font_label = ImageFont.load_default()

    draw.text(
        (pad + 6, 18),
        "PLANET DISCOVER — 23 POSTURAS IDLE ÚNICAS POR CLASSE (QA VISUAL BLENDER 4.0.2)",
        fill=(242, 214, 132),
        font=font_title,
    )

    for idx, (label, png_path) in enumerate(rendered_items):
        if not os.path.exists(png_path):
            continue
        r = idx // cols
        c = idx % cols
        x0 = pad + c * (cell_w + pad)
        y0 = header_h + pad + r * (cell_h + pad)
        im = Image.open(png_path).convert("RGB").resize((cell_w, cell_h))
        canvas.paste(im, (x0, y0))
        # Barra de legenda na base do card
        draw.rectangle([x0, y0 + cell_h - 36, x0 + cell_w, y0 + cell_h], fill=(8, 12, 22))
        draw.rectangle([x0, y0, x0 + cell_w - 1, y0 + cell_h - 1], outline=(76, 152, 205), width=2)
        draw.text((x0 + 10, y0 + cell_h - 27), label, fill=(235, 246, 255), font=font_label)

    os.makedirs(os.path.dirname(out_path), exist_ok=True)
    canvas.save(out_path)
    print(f"[CONTACT SHEET] Salvo em: {out_path}")


def main() -> None:
    only_filter = os.environ.get("ONLY_CLASSES", "").strip()
    selected = {s.strip() for s in only_filter.split(",") if s.strip()} if only_filter else None
    do_render = os.environ.get("SKIP_RENDER", "0") != "1"

    results: List[Dict[str, Any]] = []
    rendered_items: List[Tuple[str, str]] = []

    for class_id, model_stem, label_pt, eval_fn in CLASS_SPECS:
        png_path = os.path.join(SCRATCH_RENDERS_DIR, f"{class_id}.png") if do_render else None
        if selected is None or class_id in selected:
            res = author_single_class(class_id, model_stem, label_pt, eval_fn, render_png=png_path)
            results.append(res)
        if png_path and os.path.exists(png_path):
            rendered_items.append((label_pt, png_path))

    report_path = os.path.join(SCRATCH_RENDERS_DIR, "report_23_idles.json")
    os.makedirs(os.path.dirname(report_path), exist_ok=True)
    with open(report_path, "w", encoding="utf-8") as wf:
        json.dump(results, wf, indent=2, ensure_ascii=False)
    print(f"\n[DONE] {len(results)} classes atualizadas e verificadas com sucesso! Relatório: {report_path}")

    if do_render and rendered_items:
        _build_contact_sheet(rendered_items, CONTACT_SHEET_PATH)


if __name__ == "__main__":
    main()
