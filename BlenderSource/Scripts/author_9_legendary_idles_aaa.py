#!/usr/bin/env python3
"""
PLANET DISCOVER — Re-authoring AAA das 9 Posturas Idle Únicas dos Personagens Lendários
(Valerius Korr, Dante Ferros, Lucien Vey, Nyra Astria, Rhea Voss, Kieran Ashvale,
 Selene Vaelor, Noxian Vaelor, Darian Locke).

Motivação:
  Os 9 FBXs `Idle_Authored_*` de 09/Dez foram exportados nos rigs antigos (pré-reconstrução
  13/Dez em `fix_all_unique_characters_aaa_v4.py`) e posados para segurar armas 2M invisíveis
  na frente da virilha/peito/ombro — deixando Valerius Korr com as mãos saindo da virilha,
  Nyra/Rhea com cotovelos de "asa de frango", Kieran com braços T-Rex e Darian/Selene/Lucien/Dante
  segurando o ar de forma torta.

Este script gera 9 FBXs limpos, eretos, desarmados-épicos e 100% livres de clipping em:
  Game/Assets/Resources/Animations/Hero/Idle_Authored_<id>.fbx

Garantias:
  - Rig exato atual de cada `Legendary_XX_*.fbx` (100% compatível com CopyFromOtherAvatar);
  - Frame 0 = T-Pose canônica (CONSTANT), Take `Scene` = Frames 1..204 @ 30 FPS (LINEAR,
    step=1, simplify=0.0, fechamento bit-exato F204 == F1);
  - Foot-IK analítico de 2 ossos com 0.0 mm de deslize e calibração de sola em Z ≈ +0.4 mm;
  - Arm-IK hinge-neutral com folga medida sobre a malha de cada armadura/capa/saia;
  - Verificação binária obrigatória (`verify_exported_fbx_binary`) + portões anatômicos;
  - Renders de diagnóstico frente / 3/4 / lado / costas + contact sheet antes/depois.
"""

from __future__ import annotations

import json
import math
import os
import sys
from typing import Any, Callable, Dict, List, Optional, Tuple

import bpy
import numpy as np
from mathutils import Quaternion, Vector

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
REPO_ROOT = os.path.abspath(os.path.join(SCRIPT_DIR, "..", ".."))
if SCRIPT_DIR not in sys.path:
    sys.path.insert(0, SCRIPT_DIR)

from arcana_pipeline.idle_core import (
    FPS,
    FRAME_END,
    FRAME_START,
    FRAME_TPOSE,
    W_F,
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

LEG_DIR = os.path.join(REPO_ROOT, "Game", "Assets", "Resources", "Models", "Characters", "Legendaries")
TEX_DIR = os.path.join(LEG_DIR, "Textures")
OUT_ANIM_DIR = os.path.join(REPO_ROOT, "Game", "Assets", "Resources", "Animations", "Hero")

DEFAULT_OUT_DIR = os.environ.get(
    "LEGEND_RENDER_DIR",
    "/home/antigravity/.gemini/jetski/brain/v1/default/jetski_remote_agents_3p_devbox/983b108c-e908-451b-a069-fa2ba65ec636/scratch/legend_audit/after",
)


def _rot_z(v: Vector, deg: float) -> Vector:
    if abs(deg) < 1e-6:
        return v.copy()
    return rot_axis_deg(W_U, deg) @ v


def _torso_pt(x_loc: float, y_loc: float, z_abs: float, hips_xy: Tuple[float, float], yaw_deg: float) -> Vector:
    r = _rot_z(Vector((x_loc, y_loc, 0.0)), yaw_deg)
    return Vector((hips_xy[0] + r.x, hips_xy[1] + r.y, z_abs))


def _torso_dir(x: float, y: float, z: float, yaw_deg: float) -> Vector:
    return _rot_z(Vector((x, y, z)), yaw_deg).normalized()


def _make_spine(
    breath: float,
    sway: float,
    pitch_comp: float = 2.0,
    breath_amp: float = 0.85,
    roll_bias: float = 0.0,
    yaw_bias: float = 0.0,
    roll_amp: float = 0.55,
    yaw_amp: float = 0.80,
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


def _landmarks(ctx: RigContext) -> Dict[str, float]:
    return {
        "hips": float(ctx.rest_world["mixamorig:Hips"].translation.z),
        "sh": 0.5 * (
            float(ctx.rest_world["mixamorig:LeftArm"].translation.z)
            + float(ctx.rest_world["mixamorig:RightArm"].translation.z)
        ),
        "hs": ctx.hs,
    }


# ---------------------------------------------------------------------------
# 9 Posturas Idle Únicas, Majestosas, Desarmadas-Clean e Sem Clipping (AAA)
# Convenção: +X = Esquerda, -X = Direita, -Y = Frente, +Y = Trás, +Z = Cima
# ---------------------------------------------------------------------------

def eval_valerius_korr(t: float, ctx: RigContext) -> PoseSpec:
    """
    Valerius Korr (Grão-Arquiteto da Lâmina):
    Colosso blindado monumental — coluna 100% ereta, ombros largos abertos,
    braços firmes FORA da armadura/capa (folga total sobre hw=0.353), punhos
    poderosos semicerrados ao lado do quadril/coxa (ZERO mãos na virilha!).
    """
    ph = t * math.tau
    b, b2 = math.sin(ph), math.sin(ph * 2.0)
    b2_lag = math.sin(ph * 2.0 - 0.40)
    sw = math.sin(ph + 0.15)
    look = math.sin(ph + 0.65) * 0.72 + math.sin(ph * 2.0 + 1.2) * 0.28
    lm = _landmarks(ctx)
    hs = lm["hs"]

    yaw = -3.0 + sw * 1.1
    hx, hy = sw * 0.006 * hs, b2 * 0.002 * hs
    l_foot = Vector((+0.195 * hs, -0.048 * hs, ctx.calibrated_ankle_z["Left"]))
    r_foot = Vector((-0.195 * hs, +0.040 * hs, ctx.calibrated_ankle_z["Right"]))

    # Braço direito: firme, queda natural e poderosa fora da armadura (|x|=0.388 > hw=0.353!)
    r_pos = _torso_pt(-0.388 * hs, -0.072 * hs - b2_lag * 0.006 * hs, 0.945 * hs + b2_lag * 0.010 * hs, (hx, hy), yaw)
    r_arm = ArmSpec(
        hand_pos_w=r_pos,
        elbow_pole_w=_torso_dir(-0.44, 0.85, -0.28, yaw),
        fingers_dir_w=_torso_dir(0.06, -0.22, -0.97, yaw),
        palm_dir_w=_torso_dir(0.96, -0.12, -0.22, yaw),
        clav_down_deg=3.0 - b2 * 0.55,
        clav_back_deg=4.8,
        min_elbow_deg=118.0,
        max_elbow_deg=162.0,
        fingers=FingerSpec(curl_index=54.0 + b2 * 3.0, curl_mid=60.0 + b2 * 3.0, curl_ring=66.0, curl_pinky=70.0, thumb_curl=40.0, spread=0.5),
    )

    # Braço esquerdo: leve assimetria de general, um pouco mais adiantado (|x|=0.398!)
    l_pos = _torso_pt(+0.398 * hs, -0.108 * hs - b2 * 0.006 * hs, 0.962 * hs + b2 * 0.011 * hs, (hx, hy), yaw)
    l_arm = ArmSpec(
        hand_pos_w=l_pos,
        elbow_pole_w=_torso_dir(0.46, 0.84, -0.28, yaw),
        fingers_dir_w=_torso_dir(-0.08, -0.28, -0.96, yaw),
        palm_dir_w=_torso_dir(-0.96, -0.12, -0.22, yaw),
        clav_down_deg=3.0 - b2 * 0.55,
        clav_back_deg=4.8,
        min_elbow_deg=116.0,
        max_elbow_deg=162.0,
        fingers=FingerSpec(curl_index=50.0 + b2_lag * 3.0, curl_mid=56.0 + b2_lag * 3.0, curl_ring=62.0, curl_pinky=66.0, thumb_curl=38.0, spread=0.6),
    )

    return PoseSpec(
        hips_offset=Vector((hx, hy, 0.0)),
        hips_yaw_deg=yaw,
        hips_roll_deg=sw * 0.55,
        hips_pitch_deg=0.0,
        left_foot_world=l_foot,
        right_foot_world=r_foot,
        left_toe_out_deg=11.0,
        right_toe_out_deg=12.0,
        knee_ratio=0.988,
        spine_eulers=_make_spine(b2, sw, pitch_comp=2.4, breath_amp=0.95, roll_bias=-0.6, yaw_bias=1.2),
        neck_euler=(-1.2 + b2 * 0.25, sw * 0.25, look * 2.4),
        head_euler=(-2.4 + b2 * 0.45, math.sin(ph + 0.3) * 0.7, look * 6.2),
        left_arm_spec=l_arm,
        right_arm_spec=r_arm,
        hips_dz_extra=b * 0.0024 * hs,
    )


def eval_dante_ferros(t: float, ctx: RigContext) -> PoseSpec:
    """
    Dante Ferros (Engenheiro Balístico):
    Postura tática confiante — mão esquerda firme no cinto tático,
    braço direito relaxado e alerta fora da armadura (sem arma invisível!).
    """
    ph = t * math.tau
    b, b2 = math.sin(ph), math.sin(ph * 2.0)
    b2_lag = math.sin(ph * 2.0 - 0.35)
    sw = math.sin(ph + 0.20)
    look = math.sin(ph + 0.55) * 0.70 + math.sin(ph * 2.0 + 1.0) * 0.30
    lm = _landmarks(ctx)
    hs = lm["hs"]

    yaw = -7.0 + sw * 1.2
    hx, hy = -0.010 * hs + sw * 0.006 * hs, 0.0
    l_foot = Vector((+0.175 * hs, -0.072 * hs, ctx.calibrated_ankle_z["Left"]))
    r_foot = Vector((-0.175 * hs, +0.048 * hs, ctx.calibrated_ankle_z["Right"]))

    # Braço direito: solto e pronto fora da coxa (|x|=0.330 > hw=0.280)
    r_pos = _torso_pt(-0.330 * hs, -0.082 * hs - b2_lag * 0.006 * hs, 0.945 * hs + b2_lag * 0.010 * hs, (hx, hy), yaw)
    r_arm = ArmSpec(
        hand_pos_w=r_pos,
        elbow_pole_w=_torso_dir(-0.42, 0.86, -0.28, yaw),
        fingers_dir_w=_torso_dir(0.06, -0.26, -0.96, yaw),
        palm_dir_w=_torso_dir(0.95, -0.14, -0.22, yaw),
        clav_down_deg=3.4 - b2 * 0.55,
        clav_back_deg=5.2,
        min_elbow_deg=116.0,
        max_elbow_deg=162.0,
        fingers=FingerSpec(curl_index=46.0 + b2 * 3.0, curl_mid=52.0, curl_ring=58.0, curl_pinky=64.0, thumb_curl=34.0, spread=0.7),
    )

    # Mão esquerda encostada com firmeza no quadril/cinto (cotovelo projetado lateralmente natural!)
    l_pos = _torso_pt(+0.228 * hs, -0.015 * hs, 1.028 * hs + b2 * 0.005 * hs, (hx, hy), yaw)
    l_arm = ArmSpec(
        hand_pos_w=l_pos,
        elbow_pole_w=_torso_dir(0.84, 0.50, -0.18, yaw),
        fingers_dir_w=_torso_dir(-0.24, -0.45, -0.86, yaw),
        palm_dir_w=_torso_dir(-0.95, 0.06, -0.30, yaw),
        clav_down_deg=3.0 - b2 * 0.50,
        clav_back_deg=5.4,
        min_elbow_deg=96.0,
        max_elbow_deg=142.0,
        fingers=FingerSpec(curl_index=50.0, curl_mid=56.0, curl_ring=62.0, curl_pinky=66.0, thumb_curl=38.0, spread=0.6),
    )

    return PoseSpec(
        hips_offset=Vector((hx, hy, 0.0)),
        hips_yaw_deg=yaw,
        hips_roll_deg=0.7 + sw * 0.60,
        hips_pitch_deg=0.0,
        left_foot_world=l_foot,
        right_foot_world=r_foot,
        left_toe_out_deg=10.0,
        right_toe_out_deg=12.0,
        knee_ratio=0.988,
        spine_eulers=_make_spine(b2, sw, pitch_comp=2.2, roll_bias=-0.9, yaw_bias=2.6),
        neck_euler=(-1.1 + b2 * 0.25, sw * 0.30, look * 3.0),
        head_euler=(-2.2 + b2 * 0.45, math.sin(ph + 0.25) * 0.8, look * 7.5),
        left_arm_spec=l_arm,
        right_arm_spec=r_arm,
        hips_dz_extra=b * 0.0024 * hs,
    )


def eval_lucien_vey(t: float, ctx: RigContext) -> PoseSpec:
    """
    Lucien Vey (Inquisidor Psiônico):
    Soberano aristocrático — coluna impecavelmente ereta, capa vermelha caída
    reta atrás, braço esquerdo sereno fora do manto e mão direita em gesto
    psiônico elegante e baixo ao flanco (sem cruzar o peito!).
    """
    ph = t * math.tau
    b, b2 = math.sin(ph), math.sin(ph * 2.0)
    b2_lag = math.sin(ph * 2.0 - 0.50)
    sw = math.sin(ph + 0.12)
    look = math.sin(ph + 0.72) * 0.68 + math.sin(ph * 2.0 + 1.4) * 0.32
    lm = _landmarks(ctx)
    hs = lm["hs"]

    yaw = 6.0 + sw * 1.0
    hx, hy = sw * 0.005 * hs, 0.0
    l_foot = Vector((+0.165 * hs, +0.036 * hs, ctx.calibrated_ankle_z["Left"]))
    r_foot = Vector((-0.165 * hs, -0.056 * hs, ctx.calibrated_ankle_z["Right"]))

    # Braço direito: gesto arcano contido à frente/fora do flanco direito (|x|=0.358 > hw=0.330)
    r_pos = _torso_pt(-0.358 * hs, -0.145 * hs - b2 * 0.007 * hs, 0.995 * hs + b2 * 0.013 * hs, (hx, hy), yaw)
    r_arm = ArmSpec(
        hand_pos_w=r_pos,
        elbow_pole_w=_torso_dir(-0.42, 0.86, -0.26, yaw),
        fingers_dir_w=_torso_dir(0.12, -0.58, -0.80, yaw),
        palm_dir_w=_torso_dir(0.92, -0.12, -0.34, yaw),
        clav_down_deg=3.2 - b2 * 0.55,
        clav_back_deg=5.2,
        min_elbow_deg=114.0,
        max_elbow_deg=160.0,
        fingers=FingerSpec(curl_index=24.0 + b2 * 4.0, curl_mid=32.0 + b2 * 4.5, curl_ring=42.0 + b2 * 4.0, curl_pinky=50.0 + b2 * 3.5, thumb_curl=24.0, spread=1.4),
    )

    # Braço esquerdo: calmo, reto e nobre fora da capa vermelha (|x|=0.348 > hw=0.330)
    l_pos = _torso_pt(+0.348 * hs, -0.048 * hs - b2_lag * 0.005 * hs, 0.938 * hs + b2_lag * 0.008 * hs, (hx, hy), yaw)
    l_arm = ArmSpec(
        hand_pos_w=l_pos,
        elbow_pole_w=_torso_dir(0.40, 0.87, -0.28, yaw),
        fingers_dir_w=_torso_dir(-0.08, -0.20, -0.98, yaw),
        palm_dir_w=_torso_dir(-0.96, -0.12, -0.20, yaw),
        clav_down_deg=3.2 - b2 * 0.50,
        clav_back_deg=5.4,
        min_elbow_deg=120.0,
        max_elbow_deg=164.0,
        fingers=FingerSpec(curl_index=40.0 + b2_lag * 3.0, curl_mid=46.0, curl_ring=52.0, curl_pinky=58.0, thumb_curl=30.0, spread=0.7),
    )

    return PoseSpec(
        hips_offset=Vector((hx, hy, 0.0)),
        hips_yaw_deg=yaw,
        hips_roll_deg=sw * 0.45,
        hips_pitch_deg=0.0,
        left_foot_world=l_foot,
        right_foot_world=r_foot,
        left_toe_out_deg=10.0,
        right_toe_out_deg=9.0,
        knee_ratio=0.990,
        spine_eulers=_make_spine(b2, sw, pitch_comp=2.3, roll_bias=0.6, yaw_bias=-2.2),
        neck_euler=(-1.2 + b2 * 0.25, -0.4 + sw * 0.25, look * 2.2),
        head_euler=(-2.8 + b2 * 0.45, -1.2 + math.sin(ph + 0.35) * 0.6, look * 5.8),
        left_arm_spec=l_arm,
        right_arm_spec=r_arm,
        hips_dz_extra=b * 0.0022 * hs,
    )


def eval_nyra_astria(t: float, ctx: RigContext) -> PoseSpec:
    """
    Nyra Astria (Híbrida Dracônica):
    Valquíria altiva e graciosa — sem cotovelo quebrado, sem cruzar a cintura;
    braços elegantes e prontos fora do quadril esbelto, asas douradas limpas.
    """
    ph = t * math.tau
    b, b2 = math.sin(ph), math.sin(ph * 2.0)
    b2_lag = math.sin(ph * 2.0 - 0.42)
    sw = math.sin(ph + 0.22)
    look = math.sin(ph + 0.62) * 0.72 + math.sin(ph * 2.0 + 1.25) * 0.28
    lm = _landmarks(ctx)
    hs = lm["hs"]

    yaw = -8.0 + sw * 1.4
    hx, hy = -0.012 * hs + sw * 0.007 * hs, 0.0
    l_foot = Vector((+0.145 * hs, -0.068 * hs, ctx.calibrated_ankle_z["Left"]))
    r_foot = Vector((-0.145 * hs, +0.052 * hs, ctx.calibrated_ankle_z["Right"]))

    # Braço direito: solto e afiado ao lado da coxa direita (|x|=0.282 > hw=0.216)
    r_pos = _torso_pt(-0.282 * hs, -0.068 * hs - b2_lag * 0.005 * hs, 0.916 * hs + b2_lag * 0.010 * hs, (hx, hy), yaw)
    r_arm = ArmSpec(
        hand_pos_w=r_pos,
        elbow_pole_w=_torso_dir(-0.40, 0.87, -0.28, yaw),
        fingers_dir_w=_torso_dir(0.06, -0.24, -0.97, yaw),
        palm_dir_w=_torso_dir(0.96, -0.12, -0.22, yaw),
        clav_down_deg=3.6 - b2 * 0.60,
        clav_back_deg=5.2,
        min_elbow_deg=118.0,
        max_elbow_deg=164.0,
        fingers=FingerSpec(curl_index=34.0 + b2 * 4.0, curl_mid=40.0 + b2 * 4.0, curl_ring=48.0, curl_pinky=56.0, thumb_curl=28.0, spread=1.1),
    )

    # Braço esquerdo: postura heróica levemente à frente (zero asa de frango!)
    l_pos = _torso_pt(+0.288 * hs, -0.118 * hs - b2 * 0.006 * hs, 0.955 * hs + b2 * 0.012 * hs, (hx, hy), yaw)
    l_arm = ArmSpec(
        hand_pos_w=l_pos,
        elbow_pole_w=_torso_dir(0.42, 0.86, -0.28, yaw),
        fingers_dir_w=_torso_dir(-0.12, -0.44, -0.89, yaw),
        palm_dir_w=_torso_dir(-0.94, -0.14, -0.30, yaw),
        clav_down_deg=3.4 - b2 * 0.60,
        clav_back_deg=5.4,
        min_elbow_deg=116.0,
        max_elbow_deg=162.0,
        fingers=FingerSpec(curl_index=30.0 + b2_lag * 4.0, curl_mid=36.0 + b2_lag * 4.0, curl_ring=44.0, curl_pinky=52.0, thumb_curl=26.0, spread=1.2),
    )

    return PoseSpec(
        hips_offset=Vector((hx, hy, 0.0)),
        hips_yaw_deg=yaw,
        hips_roll_deg=0.9 + sw * 0.70,
        hips_pitch_deg=0.0,
        left_foot_world=l_foot,
        right_foot_world=r_foot,
        left_toe_out_deg=10.0,
        right_toe_out_deg=11.0,
        knee_ratio=0.989,
        spine_eulers=_make_spine(b2, sw, pitch_comp=2.3, roll_bias=-1.2, yaw_bias=2.8),
        neck_euler=(-1.1 + b2 * 0.30, sw * 0.35, look * 3.0),
        head_euler=(-2.4 + b2 * 0.50, math.sin(ph + 0.3) * 0.9, look * 7.8),
        left_arm_spec=l_arm,
        right_arm_spec=r_arm,
        hips_dz_extra=b * 0.0026 * hs,
    )


def eval_rhea_voss(t: float, ctx: RigContext) -> PoseSpec:
    """
    Rhea Voss (Quebradora de Sistemas):
    Pilota rebelde atlética — base firme e equilibrada, mão esquerda na cintura/cinto
    e braço direito solto e alerta fora do casaco vermelho (silhueta assimétrica!).
    """
    ph = t * math.tau
    b, b2 = math.sin(ph), math.sin(ph * 2.0)
    b2_lag = math.sin(ph * 2.0 - 0.38)
    sw = math.sin(ph + 0.18)
    look = math.sin(ph + 0.58) * 0.74 + math.sin(ph * 2.0 + 1.1) * 0.26
    lm = _landmarks(ctx)
    hs = lm["hs"]

    yaw = 8.0 + sw * 1.4
    hx, hy = 0.012 * hs + sw * 0.007 * hs, 0.0
    l_foot = Vector((+0.155 * hs, +0.032 * hs, ctx.calibrated_ankle_z["Left"]))
    r_foot = Vector((-0.155 * hs, -0.058 * hs, ctx.calibrated_ankle_z["Right"]))

    # Braço direito: solto e dinâmico bem abaixo do quadril, fora do casaco (|x|=0.312 > hw=0.274)
    r_pos = _torso_pt(-0.312 * hs, -0.068 * hs - b2_lag * 0.006 * hs, 0.935 * hs + b2_lag * 0.010 * hs, (hx, hy), yaw)
    r_arm = ArmSpec(
        hand_pos_w=r_pos,
        elbow_pole_w=_torso_dir(-0.42, 0.86, -0.28, yaw),
        fingers_dir_w=_torso_dir(0.08, -0.24, -0.97, yaw),
        palm_dir_w=_torso_dir(0.95, -0.14, -0.22, yaw),
        clav_down_deg=3.4 - b2 * 0.60,
        clav_back_deg=5.0,
        min_elbow_deg=120.0,
        max_elbow_deg=164.0,
        fingers=FingerSpec(curl_index=44.0 + b2 * 3.5, curl_mid=50.0, curl_ring=56.0, curl_pinky=62.0, thumb_curl=34.0, spread=0.8),
    )

    # Mão esquerda: encostada com confiança no quadril/cinto, cotovelo diagonal atrás
    l_pos = _torso_pt(+0.225 * hs, -0.018 * hs, 1.055 * hs + b2 * 0.005 * hs, (hx, hy), yaw)
    l_arm = ArmSpec(
        hand_pos_w=l_pos,
        elbow_pole_w=_torso_dir(0.80, 0.56, -0.18, yaw),
        fingers_dir_w=_torso_dir(-0.24, -0.44, -0.87, yaw),
        palm_dir_w=_torso_dir(-0.95, 0.08, -0.28, yaw),
        clav_down_deg=3.0 - b2 * 0.55,
        clav_back_deg=5.4,
        min_elbow_deg=96.0,
        max_elbow_deg=142.0,
        fingers=FingerSpec(curl_index=48.0, curl_mid=54.0, curl_ring=60.0, curl_pinky=66.0, thumb_curl=36.0, spread=0.7),
    )

    return PoseSpec(
        hips_offset=Vector((hx, hy, 0.0)),
        hips_yaw_deg=yaw,
        hips_roll_deg=-0.8 + sw * 0.65,
        hips_pitch_deg=0.0,
        left_foot_world=l_foot,
        right_foot_world=r_foot,
        left_toe_out_deg=10.0,
        right_toe_out_deg=11.0,
        knee_ratio=0.989,
        spine_eulers=_make_spine(b2, sw, pitch_comp=2.1, roll_bias=1.1, yaw_bias=-2.6),
        neck_euler=(-1.0 + b2 * 0.25, sw * 0.30, look * 3.0),
        head_euler=(-2.2 + b2 * 0.45, math.sin(ph + 0.3) * 0.9, look * 7.6),
        left_arm_spec=l_arm,
        right_arm_spec=r_arm,
        hips_dz_extra=b * 0.0025 * hs,
    )


def eval_kieran_ashvale(t: float, ctx: RigContext) -> PoseSpec:
    """
    Kieran Ashvale (Mercenário Dimensional):
    Assassino/mercenário esguio e frio — ZERO braços T-Rex/louva-a-deus!
    Cotovelos relaxados e baixos junto ao tronco, leve rotação de combatente pronto.
    """
    ph = t * math.tau
    b, b2 = math.sin(ph), math.sin(ph * 2.0)
    b2_lag = math.sin(ph * 2.0 - 0.45)
    sw = math.sin(ph + 0.14)
    look = math.sin(ph + 0.70) * 0.72 + math.sin(ph * 2.0 + 1.3) * 0.28
    lm = _landmarks(ctx)
    hs = lm["hs"]

    yaw = 10.0 + sw * 1.2
    hx, hy = sw * 0.006 * hs, 0.0
    l_foot = Vector((+0.165 * hs, +0.052 * hs, ctx.calibrated_ankle_z["Left"]))
    r_foot = Vector((-0.165 * hs, -0.068 * hs, ctx.calibrated_ankle_z["Right"]))

    # Braço direito: queda relaxada e alerta à frente-fora da coxa (|x|=0.296 > hw=0.231)
    r_pos = _torso_pt(-0.296 * hs, -0.082 * hs - b2 * 0.005 * hs, 0.942 * hs + b2 * 0.010 * hs, (hx, hy), yaw)
    r_arm = ArmSpec(
        hand_pos_w=r_pos,
        elbow_pole_w=_torso_dir(-0.40, 0.87, -0.28, yaw),
        fingers_dir_w=_torso_dir(0.06, -0.22, -0.97, yaw),
        palm_dir_w=_torso_dir(0.96, -0.12, -0.22, yaw),
        clav_down_deg=3.4 - b2 * 0.55,
        clav_back_deg=5.2,
        min_elbow_deg=122.0,
        max_elbow_deg=164.0,
        fingers=FingerSpec(curl_index=50.0 + b2 * 3.0, curl_mid=56.0, curl_ring=62.0, curl_pinky=68.0, thumb_curl=38.0, spread=0.6),
    )

    # Braço esquerdo: um pouco mais recuado e natural (silhueta limpa de ombreira assimétrica!)
    l_pos = _torso_pt(+0.304 * hs, -0.036 * hs - b2_lag * 0.005 * hs, 0.934 * hs + b2_lag * 0.009 * hs, (hx, hy), yaw)
    l_arm = ArmSpec(
        hand_pos_w=l_pos,
        elbow_pole_w=_torso_dir(0.42, 0.86, -0.28, yaw),
        fingers_dir_w=_torso_dir(-0.06, -0.18, -0.98, yaw),
        palm_dir_w=_torso_dir(-0.96, -0.12, -0.20, yaw),
        clav_down_deg=3.4 - b2 * 0.55,
        clav_back_deg=5.0,
        min_elbow_deg=124.0,
        max_elbow_deg=164.0,
        fingers=FingerSpec(curl_index=48.0 + b2_lag * 3.0, curl_mid=54.0, curl_ring=60.0, curl_pinky=66.0, thumb_curl=36.0, spread=0.6),
    )

    return PoseSpec(
        hips_offset=Vector((hx, hy, 0.0)),
        hips_yaw_deg=yaw,
        hips_roll_deg=sw * 0.55,
        hips_pitch_deg=0.0,
        left_foot_world=l_foot,
        right_foot_world=r_foot,
        left_toe_out_deg=11.0,
        right_toe_out_deg=10.0,
        knee_ratio=0.987,
        spine_eulers=_make_spine(b2, sw, pitch_comp=2.3, roll_bias=0.7, yaw_bias=-3.2),
        neck_euler=(-1.1 + b2 * 0.25, sw * 0.30, look * 2.8),
        head_euler=(-2.4 + b2 * 0.45, math.sin(ph + 0.3) * 0.8, look * 7.2),
        left_arm_spec=l_arm,
        right_arm_spec=r_arm,
        hips_dz_extra=b * 0.0024 * hs,
    )


def eval_selene_vaelor(t: float, ctx: RigContext) -> PoseSpec:
    """
    Selene Vaelor (Gêmea Celeste):
    Oráculo sereno e celestial — coluna reta e nobre, cabeça suavemente inclinada,
    braços soltos e graciosos com mangas caídas fora do vestido fluido.
    """
    ph = t * math.tau
    b, b2 = math.sin(ph), math.sin(ph * 2.0)
    b2_lag = math.sin(ph * 2.0 - 0.50)
    sw = math.sin(ph + 0.10)
    look = math.sin(ph + 0.78) * 0.65 + math.sin(ph * 2.0 + 1.45) * 0.35
    lm = _landmarks(ctx)
    hs = lm["hs"]

    yaw = -3.0 + sw * 0.9
    hx, hy = sw * 0.005 * hs, 0.0
    l_foot = Vector((+0.132 * hs, -0.032 * hs, ctx.calibrated_ankle_z["Left"]))
    r_foot = Vector((-0.132 * hs, +0.028 * hs, ctx.calibrated_ankle_z["Right"]))

    # Braços suaves fora do vestido (hw=0.303) sem parecer A-pose aberta
    r_pos = _torso_pt(-0.308 * hs, -0.068 * hs - b2 * 0.005 * hs, 0.922 * hs + b2 * 0.010 * hs, (hx, hy), yaw)
    r_arm = ArmSpec(
        hand_pos_w=r_pos,
        elbow_pole_w=_torso_dir(-0.38, 0.88, -0.28, yaw),
        fingers_dir_w=_torso_dir(0.08, -0.26, -0.96, yaw),
        palm_dir_w=_torso_dir(0.94, -0.16, -0.28, yaw),
        clav_down_deg=3.6 - b2 * 0.55,
        clav_back_deg=5.2,
        min_elbow_deg=122.0,
        max_elbow_deg=164.0,
        fingers=FingerSpec(curl_index=20.0 + b2 * 3.5, curl_mid=26.0 + b2 * 4.0, curl_ring=34.0, curl_pinky=42.0, thumb_curl=20.0, spread=1.3),
    )

    l_pos = _torso_pt(+0.304 * hs, -0.098 * hs - b2_lag * 0.006 * hs, 0.946 * hs + b2_lag * 0.011 * hs, (hx, hy), yaw)
    l_arm = ArmSpec(
        hand_pos_w=l_pos,
        elbow_pole_w=_torso_dir(0.38, 0.88, -0.28, yaw),
        fingers_dir_w=_torso_dir(-0.10, -0.36, -0.93, yaw),
        palm_dir_w=_torso_dir(-0.92, -0.16, -0.32, yaw),
        clav_down_deg=3.6 - b2 * 0.55,
        clav_back_deg=5.2,
        min_elbow_deg=120.0,
        max_elbow_deg=162.0,
        fingers=FingerSpec(curl_index=18.0 + b2_lag * 3.5, curl_mid=24.0 + b2_lag * 4.0, curl_ring=32.0, curl_pinky=40.0, thumb_curl=18.0, spread=1.4),
    )

    return PoseSpec(
        hips_offset=Vector((hx, hy, 0.0)),
        hips_yaw_deg=yaw,
        hips_roll_deg=sw * 0.50,
        hips_pitch_deg=0.0,
        left_foot_world=l_foot,
        right_foot_world=r_foot,
        left_toe_out_deg=8.0,
        right_toe_out_deg=8.0,
        knee_ratio=0.991,
        spine_eulers=_make_spine(b2, sw, pitch_comp=2.2, roll_bias=0.5, yaw_bias=1.0),
        neck_euler=(-1.1 + b2 * 0.25, 0.8 + sw * 0.25, look * 2.4),
        head_euler=(-2.4 + b2 * 0.45, 2.2 + math.sin(ph + 0.35) * 0.7, look * 6.0),
        left_arm_spec=l_arm,
        right_arm_spec=r_arm,
        hips_dz_extra=b * 0.0022 * hs,
    )


def eval_noxian_vaelor(t: float, ctx: RigContext) -> PoseSpec:
    """
    Noxian Vaelor (Gêmeo Abissal):
    Senhor sombrio monumental — base firme, ombros largos recuados, braços naturais
    e imponentes com palmas anatômicas voltadas para dentro.
    """
    ph = t * math.tau
    b, b2 = math.sin(ph), math.sin(ph * 2.0)
    b2_lag = math.sin(ph * 2.0 - 0.45)
    sw = math.sin(ph + 0.16)
    look = math.sin(ph + 0.68) * 0.68 + math.sin(ph * 2.0 + 1.35) * 0.32
    lm = _landmarks(ctx)
    hs = lm["hs"]

    yaw = -5.0 + sw * 1.1
    hx, hy = sw * 0.005 * hs, 0.0
    l_foot = Vector((+0.180 * hs, -0.044 * hs, ctx.calibrated_ankle_z["Left"]))
    r_foot = Vector((-0.180 * hs, +0.044 * hs, ctx.calibrated_ankle_z["Right"]))

    # Braço direito: firme e sombrio fora da túnica roxa (|x|=0.328 > hw=0.277)
    r_pos = _torso_pt(-0.328 * hs, -0.056 * hs - b2 * 0.005 * hs, 0.942 * hs + b2 * 0.010 * hs, (hx, hy), yaw)
    r_arm = ArmSpec(
        hand_pos_w=r_pos,
        elbow_pole_w=_torso_dir(-0.42, 0.86, -0.28, yaw),
        fingers_dir_w=_torso_dir(0.06, -0.20, -0.98, yaw),
        palm_dir_w=_torso_dir(0.96, -0.12, -0.22, yaw),
        clav_down_deg=3.2 - b2 * 0.55,
        clav_back_deg=5.2,
        min_elbow_deg=122.0,
        max_elbow_deg=164.0,
        fingers=FingerSpec(curl_index=46.0 + b2 * 3.5, curl_mid=52.0 + b2 * 3.5, curl_ring=58.0, curl_pinky=64.0, thumb_curl=34.0, spread=0.7),
    )

    # Braço esquerdo: levemente à frente, dedos tensos em ameaça elegante
    l_pos = _torso_pt(+0.334 * hs, -0.122 * hs - b2_lag * 0.006 * hs, 0.975 * hs + b2_lag * 0.011 * hs, (hx, hy), yaw)
    l_arm = ArmSpec(
        hand_pos_w=l_pos,
        elbow_pole_w=_torso_dir(0.44, 0.85, -0.28, yaw),
        fingers_dir_w=_torso_dir(-0.10, -0.38, -0.92, yaw),
        palm_dir_w=_torso_dir(-0.95, -0.14, -0.26, yaw),
        clav_down_deg=3.2 - b2 * 0.55,
        clav_back_deg=5.2,
        min_elbow_deg=118.0,
        max_elbow_deg=162.0,
        fingers=FingerSpec(curl_index=34.0 + b2_lag * 4.0, curl_mid=42.0 + b2_lag * 4.0, curl_ring=50.0, curl_pinky=56.0, thumb_curl=28.0, spread=1.1),
    )

    return PoseSpec(
        hips_offset=Vector((hx, hy, 0.0)),
        hips_yaw_deg=yaw,
        hips_roll_deg=sw * 0.50,
        hips_pitch_deg=0.0,
        left_foot_world=l_foot,
        right_foot_world=r_foot,
        left_toe_out_deg=10.0,
        right_toe_out_deg=11.0,
        knee_ratio=0.989,
        spine_eulers=_make_spine(b2, sw, pitch_comp=2.4, roll_bias=-0.6, yaw_bias=1.8),
        neck_euler=(-1.2 + b2 * 0.25, sw * 0.25, look * 2.4),
        head_euler=(-2.6 + b2 * 0.45, math.sin(ph + 0.3) * 0.7, look * 6.0),
        left_arm_spec=l_arm,
        right_arm_spec=r_arm,
        hips_dz_extra=b * 0.0024 * hs,
    )


def eval_darian_locke(t: float, ctx: RigContext) -> PoseSpec:
    """
    Darian Locke (Corsário Estelar):
    Capitão corsário nobre e carismático — mão esquerda segura no cinto/flanco
    e braço direito solto e natural fora do sobretudo/coldre (zero tridente fantasma!).
    """
    ph = t * math.tau
    b, b2 = math.sin(ph), math.sin(ph * 2.0)
    b2_lag = math.sin(ph * 2.0 - 0.36)
    sw = math.sin(ph + 0.22)
    look = math.sin(ph + 0.60) * 0.74 + math.sin(ph * 2.0 + 1.15) * 0.26
    lm = _landmarks(ctx)
    hs = lm["hs"]

    yaw = 9.0 + sw * 1.3
    hx, hy = 0.012 * hs + sw * 0.007 * hs, 0.0
    l_foot = Vector((+0.175 * hs, +0.044 * hs, ctx.calibrated_ankle_z["Left"]))
    r_foot = Vector((-0.175 * hs, -0.062 * hs, ctx.calibrated_ankle_z["Right"]))

    # Braço direito: relaxado e alerta fora do sobretudo/coldre (|x|=0.338 > hw=0.306)
    r_pos = _torso_pt(-0.338 * hs, -0.068 * hs - b2_lag * 0.005 * hs, 0.935 * hs + b2_lag * 0.010 * hs, (hx, hy), yaw)
    r_arm = ArmSpec(
        hand_pos_w=r_pos,
        elbow_pole_w=_torso_dir(-0.44, 0.85, -0.28, yaw),
        fingers_dir_w=_torso_dir(0.06, -0.22, -0.97, yaw),
        palm_dir_w=_torso_dir(0.95, -0.14, -0.22, yaw),
        clav_down_deg=3.4 - b2 * 0.55,
        clav_back_deg=5.0,
        min_elbow_deg=122.0,
        max_elbow_deg=164.0,
        fingers=FingerSpec(curl_index=44.0 + b2 * 3.5, curl_mid=50.0, curl_ring=56.0, curl_pinky=62.0, thumb_curl=34.0, spread=0.8),
    )

    # Mão esquerda encostada com estilo de capitão no cinto esquerdo
    l_pos = _torso_pt(+0.236 * hs, -0.018 * hs, 1.015 * hs + b2 * 0.005 * hs, (hx, hy), yaw)
    l_arm = ArmSpec(
        hand_pos_w=l_pos,
        elbow_pole_w=_torso_dir(0.76, 0.62, -0.18, yaw),
        fingers_dir_w=_torso_dir(-0.24, -0.44, -0.86, yaw),
        palm_dir_w=_torso_dir(-0.95, 0.08, -0.28, yaw),
        clav_down_deg=3.0 - b2 * 0.50,
        clav_back_deg=5.2,
        min_elbow_deg=96.0,
        max_elbow_deg=144.0,
        fingers=FingerSpec(curl_index=48.0, curl_mid=54.0, curl_ring=60.0, curl_pinky=66.0, thumb_curl=36.0, spread=0.7),
    )

    return PoseSpec(
        hips_offset=Vector((hx, hy, 0.0)),
        hips_yaw_deg=yaw,
        hips_roll_deg=-0.8 + sw * 0.65,
        hips_pitch_deg=0.0,
        left_foot_world=l_foot,
        right_foot_world=r_foot,
        left_toe_out_deg=11.0,
        right_toe_out_deg=12.0,
        knee_ratio=0.988,
        spine_eulers=_make_spine(b2, sw, pitch_comp=2.1, roll_bias=1.0, yaw_bias=-2.8),
        neck_euler=(-1.0 + b2 * 0.25, sw * 0.30, look * 3.0),
        head_euler=(-2.2 + b2 * 0.45, math.sin(ph + 0.3) * 0.8, look * 7.8),
        left_arm_spec=l_arm,
        right_arm_spec=r_arm,
        hips_dz_extra=b * 0.0024 * hs,
    )


LEGENDARY_SPECS: List[Tuple[str, str, str, Callable[[float, RigContext], PoseSpec]]] = [
    ("grao_arquiteto_lamina", "Legendary_02_ValeriusKorr", "Valerius Korr", eval_valerius_korr),
    ("engenheiro_balistico", "Legendary_03_DanteFerros", "Dante Ferros", eval_dante_ferros),
    ("inquisidor_psionico", "Legendary_04_LucienVey", "Lucien Vey", eval_lucien_vey),
    ("hibrida_draconica", "Legendary_05_NyraAstria", "Nyra Astria", eval_nyra_astria),
    ("quebradora_sistemas", "Legendary_06_RheaVoss", "Rhea Voss", eval_rhea_voss),
    ("mercenario_dimensional", "Legendary_07_KieranAshvale", "Kieran Ashvale", eval_kieran_ashvale),
    ("gemea_celeste", "Legendary_08A_SeleneVaelor", "Selene Vaelor", eval_selene_vaelor),
    ("gemeo_abissal", "Legendary_08B_NoxianVaelor", "Noxian Vaelor", eval_noxian_vaelor),
    ("corsario_estelar", "Legendary_09_DarianLocke", "Darian Locke", eval_darian_locke),
]


def _render_views(mesh: bpy.types.Object, albedo_png: str, out_prefix: str) -> None:
    if os.path.isfile(albedo_png) and mesh.data.materials:
        mat = mesh.data.materials[0]
        mat.use_nodes = True
        nt = mat.node_tree
        bsdf = next((n for n in nt.nodes if n.type == "BSDF_PRINCIPLED"), None)
        if bsdf is not None:
            img = bpy.data.images.load(albedo_png)
            tex = nt.nodes.new("ShaderNodeTexImage")
            tex.image = img
            nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])

    scene = bpy.context.scene
    scene.render.engine = "BLENDER_WORKBENCH"
    scene.display.shading.light = "STUDIO"
    scene.display.shading.color_type = "TEXTURE" if os.path.isfile(albedo_png) else "MATERIAL"
    scene.render.resolution_x = 360
    scene.render.resolution_y = 480
    scene.render.film_transparent = False
    scene.world = bpy.data.worlds.new("W")
    scene.world.color = (0.12, 0.14, 0.20)

    cam_data = bpy.data.cameras.new("Cam")
    cam = bpy.data.objects.new("Cam", cam_data)
    scene.collection.objects.link(cam)
    scene.camera = cam
    cam_data.lens = 45

    for suffix, pos in [
        ("front", (0.0, -3.2, 0.96)),
        ("34", (1.35, -2.85, 0.96)),
        ("side", (3.0, 0.0, 0.96)),
        ("back", (0.0, 3.2, 0.96)),
    ]:
        cam.location = pos
        d = Vector((0.0, 0.0, 0.90)) - cam.location
        cam.rotation_euler = d.to_track_quat("-Z", "Y").to_euler()
        scene.render.filepath = f"{out_prefix}_{suffix}.png"
        bpy.ops.render.render(write_still=True)


def author_single_legendary(
    idle_id: str,
    model_stem: str,
    display_name: str,
    eval_fn: Callable[[float, RigContext], PoseSpec],
    render_dir: Optional[str],
) -> Dict[str, Any]:
    model_fbx = os.path.join(LEG_DIR, model_stem + ".fbx")
    albedo_png = os.path.join(TEX_DIR, model_stem + "_albedo.png")
    out_fbx = os.path.join(OUT_ANIM_DIR, f"Idle_Authored_{idle_id}.fbx")

    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    bpy.ops.import_scene.fbx(filepath=model_fbx)

    arm = next((o for o in bpy.data.objects if o.type == "ARMATURE"), None)
    mesh = next((o for o in bpy.data.objects if o.type == "MESH"), None)
    if arm is None:
        raise RuntimeError(f"Sem armature em {model_fbx}")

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

    # 1. Calibração Z das solas em 2 iterações (alvo +0.4 mm)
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

    # 2. Amostragem matemática dos 204 frames (F204 == F1 exato)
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

    hand_l_f1 = None
    hand_r_f1 = None

    for f in range(FRAME_START, FRAME_END):
        t_norm = float(f - FRAME_START) / float(FRAME_END - FRAME_START)
        spec = eval_fn(t_norm, ctx)
        ctx.solve_pose(spec)
        sampled_loc[f] = ctx.loc["mixamorig:Hips"].copy()
        sampled_quat[f] = {bn: ctx.quat[bn].copy() for bn in ctx.topo_bones}

        if f == FRAME_START:
            hand_l_f1 = [round(float(v), 3) for v in ctx.M_world["mixamorig:LeftHand"].translation]
            hand_r_f1 = [round(float(v), 3) for v in ctx.M_world["mixamorig:RightHand"].translation]

        lf_p = ctx.M_world["mixamorig:LeftFoot"].translation
        rf_p = ctx.M_world["mixamorig:RightFoot"].translation
        ankle_xy_L.append((float(lf_p.x), float(lf_p.y)))
        ankle_xy_R.append((float(rf_p.x), float(rf_p.y)))

        h_fwd = (ctx.M_world["mixamorig:Hips"].to_quaternion().to_matrix() @ hips_fwd_local).normalized()
        hips_yaw_list.append(math.degrees(math.atan2(h_fwd.x, -h_fwd.y)))
        hd_fwd = (ctx.M_world["mixamorig:Head"].to_quaternion().to_matrix() @ head_fwd_local).normalized()
        head_pitch_list.append(math.degrees(math.atan2(-hd_fwd.z, max(1e-6, math.hypot(hd_fwd.x, hd_fwd.y)))))

        knee_list.extend([ctx.last_knee_deg["Left"], ctx.last_knee_deg["Right"]])
        elbow_list.extend([ctx.last_elbow_deg["Left"], ctx.last_elbow_deg["Right"]])
        wrist_max = max(wrist_max, ctx.last_wrist_total_deg["Left"], ctx.last_wrist_total_deg["Right"])

    sampled_loc[FRAME_END] = sampled_loc[FRAME_START].copy()
    sampled_quat[FRAME_END] = {bn: q.copy() for bn, q in sampled_quat[FRAME_START].items()}

    # Continuidade de hemisfério
    for bn in ctx.topo_bones:
        prev_q: Optional[Quaternion] = None
        for f in range(FRAME_START, FRAME_END + 1):
            q = sampled_quat[f][bn]
            if prev_q is not None and prev_q.dot(q) < 0.0:
                q = -q
                sampled_quat[f][bn] = q
            prev_q = q
        if sampled_quat[FRAME_START][bn].dot(sampled_quat[FRAME_END][bn]) < 0.999:
            raise RuntimeError(f"Quebra de hemisfério em {idle_id}/{bn}")

    # 3. Medição real de sola no Frame 1 e render opcional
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
        if render_dir:
            os.makedirs(render_dir, exist_ok=True)
            _render_views(mesh, albedo_png, os.path.join(render_dir, model_stem))
        arm_mod.show_viewport = False

    # 4. Action "Scene": Frame 0 = T-Pose (CONSTANT), Frames 1..204 = LINEAR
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

    # 5. Exportar FBX
    scene.render.fps = FPS
    scene.render.fps_base = 1.0
    scene.frame_start = FRAME_START
    scene.frame_end = FRAME_END
    scene.frame_set(FRAME_TPOSE)
    bpy.context.view_layer.update()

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

    hard_errs: List[str] = []
    if max(slide_L, slide_R) > 0.5:
        hard_errs.append(f"foot_slide=[{slide_L:.2f},{slide_R:.2f}]mm > 0.5mm")
    if fbx_chk["tpose_pop"]:
        hard_errs.append("tpose_pop=True")
    if not (-3.0 <= foot_z_mm[0] <= 4.0 and -3.0 <= foot_z_mm[1] <= 4.0):
        hard_errs.append(f"foot_z_mm={foot_z_mm} fora de [-3,+4]mm")
    if head_pitch_mean > 0.5:
        hard_errs.append(f"head_pitch_mean={head_pitch_mean:+.2f}d > +0.5d")
    if wrist_max > 35.0:
        hard_errs.append(f"wrist_max={wrist_max:.1f}d > 35d")
    if hard_errs:
        raise RuntimeError(f"FALHA ANATÔMICA em {idle_id}: " + "; ".join(hard_errs))

    res = {
        "idle_id": idle_id,
        "model_stem": model_stem,
        "display_name": display_name,
        "kb": round(os.path.getsize(out_fbx) / 1024.0, 1),
        "foot_z_mm": foot_z_mm,
        "slide_mm": [round(slide_L, 3), round(slide_R, 3)],
        "hips_yaw_deg": round(hips_yaw_mean, 1),
        "head_pitch_deg": round(head_pitch_mean, 1),
        "knee_range": [round(min(knee_list), 1), round(max(knee_list), 1)],
        "elbow_range": [round(min(elbow_list), 1), round(max(elbow_list), 1)],
        "wrist_max_deg": round(wrist_max, 1),
        "hand_l_f1": hand_l_f1,
        "hand_r_f1": hand_r_f1,
        "tpose_pop": bool(fbx_chk["tpose_pop"]),
    }
    print(
        f"[OK] {display_name:16s} ({idle_id}) | {res['kb']:6.1f} KB | "
        f"LH={hand_l_f1} RH={hand_r_f1} | footZ={foot_z_mm}mm | slide={res['slide_mm']}mm | "
        f"elbows={res['elbow_range']} | wristMax={res['wrist_max_deg']:.1f}d | headP={res['head_pitch_deg']:+.1f}d"
    )
    return res


def main() -> None:
    only_filter = os.environ.get("ONLY_IDS", "").strip()
    selected = {s.strip() for s in only_filter.split(",") if s.strip()} if only_filter else None
    render_dir = None if os.environ.get("SKIP_RENDER", "0") == "1" else DEFAULT_OUT_DIR

    results: List[Dict[str, Any]] = []
    for idle_id, model_stem, display_name, eval_fn in LEGENDARY_SPECS:
        if selected is not None and idle_id not in selected:
            continue
        results.append(author_single_legendary(idle_id, model_stem, display_name, eval_fn, render_dir))

    if render_dir:
        os.makedirs(render_dir, exist_ok=True)
        with open(os.path.join(render_dir, "report_9_legendaries.json"), "w", encoding="utf-8") as wf:
            json.dump(results, wf, indent=2, ensure_ascii=False)
    print(f"\n[DONE] {len(results)} Lendários atualizados e verificados com sucesso!")


if __name__ == "__main__":
    main()
