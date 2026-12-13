#!/usr/bin/env python3
"""
fix_all_unique_characters_aaa_v4.py — Reconstrução Cirúrgica AAA de Todos os Personagens Únicos

Corrige integralmente todos os personagens únicos com distorção, "retornação", torção de braços/mãos,
esmagamento de ombros/ombreiras, spikes de capa/cintura ou clipping em Idle/Combate:

Grupo A — Re-rig Completo AAA a partir das malhas esculpidas pristinas em A-Pose (read-only, preservando
          100% das UVs 2K PBR e nomes de material `Mat_<stem>`):
  1.  Legendary_01_AngelicaSolis  (F) — Asas douradas nos ombros + saia/tabardo + T-Pose horizontal -1.0°
  2.  Legendary_02_ValeriusKorr   (M) — Ombreiras triplas protegidas (Spine2+Shoulder) + braços limpos -2.0°
  3.  Legendary_03_DanteFerros    (M) — Cápsula de braço justa (elimina spike de quadril) + T-Pose -2.0°
  4.  Legendary_04_LucienVey      (M) — Capa vermelha isolada em Z-spline C1 (zero cola no cotovelo) + -2.0°
  5.  Legendary_05_NyraAstria     (F) — Asas dracônicas isoladas + braços finos sem clip de quadril + -1.0°
  6.  Legendary_06_RheaVoss       (F) — Encaixe joint-guided de antebraços erguidos + pronação anatômica
                                        distribuída (sem torção 180°/holonomia!) + casaco isolado + -1.0°
  7.  Legendary_07_KieranAshvale  (M) — Ombreira assimétrica de lobo esquerdo rígida + braços limpos -2.0°
  8.  Legendary_08A_SeleneVaelor  (F) — Pronação suave + gradiente de mangas fluidas + vestido isolado -1.0°
  9.  Legendary_08B_NoxianVaelor  (M) — Ombreiras roxas + túnica/tabardo isolados + T-Pose -2.0°
  10. Legendary_09_DarianLocke    (M) — Sobretudo pirata & coldre direito isolados (elimina spike gigante) + -2.0°
  11. Class_08_Cibermonge         (M) — Halo dorsal rígido em Spine2 + manoplas calibradas + contas isoladas -2.0°

Grupo B — Protagonista Feminina (Hero_Female_Base / Princesa Aelira):
  12. Hero_Female_Base            (F) — Nivelamento horizontal simétrico dos braços (-10.3°/-6.9° yaw +15.5°
                                        -> -1.5° yaw 0.0°) preservando 100% dos 78 ossos, 30 dedos + pesos,
                                        braceletes e Mat_Hero_Female_V2.

Grupo C — Ajustes Cirúrgicos nas 4 Classes Arcanas com defeitos visuais remanescentes:
  13. Class_06_Sintetizador       (M) — Isola os 2 laços/fitas azuis dorsais em Spine2+Shoulder (0% Arm/ForeArm)
  14. Class_14_OraculoQuantico    (F) — Repara deltoides rasgados na dobra do ombro + T-Pose 0.0° + pronação suave
  15. Class_01_BioAlquimista      (F) — Nivelamento suave para 0.0° + limpeza de lâminas do antebraço
  16. Class_02_Luminar            (F) — Nivelamento suave para 0.0° + pronação suave de punhos

Invariantes AAA obrigatórias em TODOS os 16 exports:
  - Escala anatômica real do esqueleto Mixamo (calibrada pela altura REAL do ombro, eliminando o bug -14% de HeadTop_End!)
  - Bake T-Pose 100% livre de holonomia usando matriz 3x3 canônica exata (+Z = -Z mundo, palmas para baixo)
  - Smooth shading 100% (use_auto_smooth=False, sharp_edges==0, mesh_smooth_type='FACE')
  - Armature.location == (0,0,0), Zmin == 0.000 ± 0.001 m, 0 vértices sem peso, <= 4 ossos/vértice
  - Preservação absoluta dos arquivos-fonte A-Pose em RiggedAll/ e RiggedClasses/ (read-only) e GUIDs/.meta
"""

from __future__ import annotations

import argparse
import heapq
import json
import math
import os
import re
import sys
import tempfile
from typing import Any, Dict, List, Optional, Tuple

import bmesh
import bpy
import mathutils
import numpy as np
from mathutils import Matrix, Vector

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
REPO_ROOT = os.path.abspath(os.path.join(SCRIPT_DIR, "..", ".."))
if SCRIPT_DIR not in sys.path:
    sys.path.insert(0, SCRIPT_DIR)

from arcana_pipeline import DEFORM_BONES, MIXAMO_TPOSE_FBX
from arcana_pipeline.mesh_ops import compute_feathered_alpha, smoothstep, wrist_veil_gradient
from arcana_pipeline.rig_core import (
    _enforce_weight_barriers,
    _seg_closest_points,
    compute_leg_center_y_for_z,
    get_world_coords_np,
    rotate_subtree_snapshot_rigid,
    smooth_weight_cliffs,
)

# Canonical shoulder socket Z in unscaled Hero_TPose_Avatar.fbx (meters)
RAW_MIXAMO_SHOULDER_Z = 1.5292
RAW_MIXAMO_HIPS_Z = 0.9805

# ==============================================================================
# PROFILES — GROUP A (10 LEGENDARIES + CLASS_08_CIBERMONGE)
# ==============================================================================
GROUP_A_PROFILES: Dict[str, Dict[str, Any]] = {
    "Legendary_01_AngelicaSolis": {
        "gender": "F",
        "source_blend": "BlenderSource/Characters/RiggedAll/Legendary_01_AngelicaSolis_Rigged.blend",
        "out_fbx": "Game/Assets/Resources/Models/Characters/Legendaries/Legendary_01_AngelicaSolis.fbx",
        "mat_name": "Mat_Legendary_01_AngelicaSolis",
        "target_shoulder_z": 1.415,
        "tpose_elev_deg": -1.0,
        "arm_length_scale": 1.02,
        "mode": "apose_auto",
        "arm_capsule_radius": 0.074,
        "forearm_capsule_radius": 0.090,
        "hand_capsule_radius": 0.115,
        "arm_back_y_margin": 0.072,
        "arm_z_top_margin": 0.070,
        "ribcage_guard_x_pad": 0.032,
        "cloth_masks": {
            "feather_m": 0.065,
            "rigid_head": True,
            "head_x_max": 0.19,
            "head_y_max": 0.18,
            "protect_pauldrons": True,
            "pauldron_x_min": 0.165,
            "pauldron_arm_clearance": 0.050,
            "pauldron_z_floor_below_sh": 0.06,
            "pauldron_feather_m": 0.085,
            "protect_front_tabard": True,
            "front_tabard_x": 0.145,
            "front_tabard_z_min": 0.34,
            "front_tabard_y_offset": -0.032,
            "front_tabard_exclude_knees": True,
            "protect_back_cloak": True,
            "back_cloak_x_max": 0.30,
            "back_cloak_y_offset": 0.045,
            "back_cloak_z_min": 0.30,
            "back_cloak_z_top_offset": -0.05,
        },
    },
    "Legendary_02_ValeriusKorr": {
        "gender": "M",
        "source_blend": "BlenderSource/Characters/RiggedAll/Legendary_02_ValeriusKorr_Rigged.blend",
        "out_fbx": "Game/Assets/Resources/Models/Characters/Legendaries/Legendary_02_ValeriusKorr.fbx",
        "mat_name": "Mat_Legendary_02_ValeriusKorr",
        "target_shoulder_z": 1.445,
        "shoulder_x_scale": 1.08,  # Broad armored shoulders!
        "tpose_elev_deg": -2.0,
        "arm_length_scale": 1.04,
        "mode": "apose_auto",
        "arm_capsule_radius": 0.095,
        "forearm_capsule_radius": 0.115,
        "hand_capsule_radius": 0.125,
        "arm_back_y_margin": 0.090,
        "arm_z_top_margin": 0.055,  # Strict ceiling below massive 3-tier pauldrons!
        "ribcage_guard_x_pad": 0.022,
        "cloth_masks": {
            "feather_m": 0.070,
            "rigid_head": True,
            "head_x_max": 0.165,
            "head_y_max": 0.175,
            "protect_pauldrons": True,
            "pauldron_x_min": 0.175,
            "pauldron_arm_clearance": 0.055,
            "pauldron_z_floor_below_sh": 0.09,
            "pauldron_feather_m": 0.100,
            "protect_back_fixture": True,
            "back_fixture_y_min": 0.090,
            "back_fixture_z_min": 1.25,
            "protect_front_tabard": True,
            "front_tabard_x": 0.150,
            "front_tabard_z_min": 0.35,
            "front_tabard_y_offset": -0.040,
            "front_tabard_exclude_knees": True,
            "protect_back_cloak": True,
            "back_cloak_x_max": 0.30,
            "back_cloak_y_offset": 0.055,
            "back_cloak_z_min": 0.24,
            "back_cloak_z_top_offset": -0.06,
        },
    },
    "Legendary_03_DanteFerros": {
        "gender": "M",
        "source_blend": "BlenderSource/Characters/RiggedAll/Legendary_03_DanteFerros_Rigged.blend",
        "out_fbx": "Game/Assets/Resources/Models/Characters/Legendaries/Legendary_03_DanteFerros.fbx",
        "mat_name": "Mat_Legendary_03_DanteFerros",
        "target_shoulder_z": 1.450,
        "tpose_elev_deg": -2.0,
        "arm_length_scale": 1.00,
        "mode": "apose_auto",
        "arm_capsule_radius": 0.076,
        "forearm_capsule_radius": 0.092,
        "hand_capsule_radius": 0.110,
        "arm_back_y_margin": 0.075,
        "arm_z_top_margin": 0.085,
        "ribcage_guard_x_pad": 0.036,
        "cloth_masks": {
            "feather_m": 0.065,
            "rigid_head": True,
            "head_x_max": 0.160,
            "head_y_max": 0.170,
            "protect_pauldrons": True,
            "pauldron_x_min": 0.180,
            "pauldron_arm_clearance": 0.065,
            "pauldron_z_floor_below_sh": 0.03,
            "pauldron_feather_m": 0.080,
            "protect_back_fixture": True,
            "back_fixture_y_min": 0.085,
            "back_fixture_z_min": 1.25,
            "protect_front_tabard": False,
            "protect_back_cloak": True,
            "back_cloak_x_max": 0.25,
            "back_cloak_y_offset": 0.050,
            "back_cloak_z_min": 0.42,
            "back_cloak_z_top_offset": -0.10,
        },
    },
    "Legendary_04_LucienVey": {
        "gender": "M",
        "source_blend": "BlenderSource/Characters/RiggedAll/Legendary_04_LucienVey_Rigged.blend",
        "out_fbx": "Game/Assets/Resources/Models/Characters/Legendaries/Legendary_04_LucienVey.fbx",
        "mat_name": "Mat_Legendary_04_LucienVey",
        "target_shoulder_z": 1.430,
        "tpose_elev_deg": -2.0,
        "arm_length_scale": 1.03,
        "mode": "apose_auto",
        "arm_capsule_radius": 0.086,
        "forearm_capsule_radius": 0.096,
        "hand_capsule_radius": 0.115,
        "arm_back_y_margin": 0.065,
        "arm_z_top_margin": 0.070,
        "ribcage_guard_x_pad": 0.025,
        "cloth_masks": {
            "feather_m": 0.075,
            "rigid_head": True,
            "head_x_max": 0.165,
            "head_y_max": 0.165,
            "protect_collar_petals": True,
            "protect_pauldrons": True,
            "pauldron_x_min": 0.175,
            "pauldron_arm_clearance": 0.055,
            "pauldron_z_floor_below_sh": 0.05,
            "pauldron_feather_m": 0.090,
            "protect_back_fixture": True,
            "back_fixture_y_min": 0.070,
            "back_fixture_z_min": 1.22,
            "protect_front_tabard": True,
            "front_tabard_x": 0.145,
            "front_tabard_z_min": 0.26,
            "front_tabard_y_offset": -0.035,
            "front_tabard_exclude_knees": True,
            "protect_back_cloak": True,
            "back_cloak_x_max": 0.56,
            "back_cloak_y_min": 0.075,
            "back_cloak_y_offset": 0.050,
            "back_cloak_z_min": 0.20,
            "back_cloak_z_top_offset": 0.02,
        },
    },
    "Legendary_05_NyraAstria": {
        "gender": "F",
        "source_blend": "BlenderSource/Characters/RiggedAll/Legendary_05_NyraAstria_Rigged.blend",
        "out_fbx": "Game/Assets/Resources/Models/Characters/Legendaries/Legendary_05_NyraAstria.fbx",
        "mat_name": "Mat_Legendary_05_NyraAstria",
        "target_shoulder_z": 1.380,
        "shoulder_x_scale": 0.90,
        "tpose_elev_deg": -0.5,
        "arm_length_scale": 0.96,
        "mode": "apose_auto",
        "arm_capsule_radius": 0.080,
        "forearm_capsule_radius": 0.088,
        "hand_capsule_radius": 0.105,
        "arm_back_y_margin": 0.075,
        "arm_z_top_margin": 0.060,
        "cloth_masks": {
            "feather_m": 0.060,
            "rigid_head": True,
            "head_x_max": 0.185,
            "head_y_max": 0.180,
            "protect_pauldrons": True,
            "pauldron_x_min": 0.155,
            "pauldron_arm_clearance": 0.048,
            "pauldron_z_floor_below_sh": 0.05,
            "pauldron_feather_m": 0.085,
            "protect_back_fixture": True,
            "back_fixture_y_min": 0.075,
            "back_fixture_z_min": 1.22,
            "protect_front_tabard": False,
            "protect_back_cloak": False,
        },
    },
    "Legendary_06_RheaVoss": {
        "gender": "F",
        "source_blend": "BlenderSource/Characters/RiggedAll/Legendary_06_RheaVoss_Rigged.blend",
        "out_fbx": "Game/Assets/Resources/Models/Characters/Legendaries/Legendary_06_RheaVoss.fbx",
        "mat_name": "Mat_Legendary_06_RheaVoss",
        "target_shoulder_z": 1.465,
        "shoulder_x_scale": 0.93,
        "tpose_elev_deg": 2.5,
        "arm_length_scale": 1.00,  # Exact lengths auto-fitted in joint_guided mode!
        "mode": "joint_guided",
        "arm_joints": {
            "Left": {
                "elbow": [0.405, -0.015, 1.350],
                "wrist": [0.605, -0.105, 1.525],
                "tip": [0.715, -0.145, 1.590],
            },
            "Right": {
                "elbow": [-0.405, -0.015, 1.350],
                "wrist": [-0.605, -0.105, 1.525],
                "tip": [-0.715, -0.145, 1.590],
            },
        },
        "pre_pronation_deg": (35.0, 65.0, 35.0),
        "arm_capsule_radius": 0.110,
        "forearm_capsule_radius": 0.125,
        "hand_capsule_radius": 0.165,
        "arm_back_y_margin": 0.160,
        "arm_z_top_margin": 0.240,
        "force_raised_arm_capture": True,
        "cloth_masks": {
            "feather_m": 0.065,
            "rigid_head": True,
            "head_x_max": 0.155,
            "head_y_max": 0.165,
            "protect_pauldrons": False,
            "protect_front_tabard": False,
            "protect_back_cloak": True,
            "back_cloak_x_max": 0.34,
            "back_cloak_y_offset": 0.045,
            "back_cloak_z_min": 0.25,
            "back_cloak_z_top_offset": -0.40,
        },
    },
    "Legendary_07_KieranAshvale": {
        "gender": "M",
        "source_blend": "BlenderSource/Characters/RiggedAll/Legendary_07_KieranAshvale_Rigged.blend",
        "out_fbx": "Game/Assets/Resources/Models/Characters/Legendaries/Legendary_07_KieranAshvale.fbx",
        "mat_name": "Mat_Legendary_07_KieranAshvale",
        "target_shoulder_z": 1.430,
        "tpose_elev_deg": -2.0,
        "arm_length_scale": 1.00,
        "mode": "apose_auto",
        "arm_capsule_radius": 0.075,
        "forearm_capsule_radius": 0.092,
        "hand_capsule_radius": 0.115,
        "arm_back_y_margin": 0.078,
        "arm_z_top_margin": 0.070,
        "ribcage_guard_x_pad": 0.036,
        "cloth_masks": {
            "feather_m": 0.065,
            "rigid_head": True,
            "head_x_max": 0.155,
            "head_y_max": 0.165,
            "protect_pauldrons_left_only": True,
            "pauldron_x_min": 0.150,
            "pauldron_arm_clearance": 0.055,
            "pauldron_z_floor_below_sh": 0.06,
            "pauldron_feather_m": 0.085,
            "protect_front_tabard": False,
            "protect_back_cloak": False,
        },
    },
    "Legendary_08A_SeleneVaelor": {
        "gender": "F",
        "source_blend": "BlenderSource/Characters/RiggedAll/Legendary_08A_SeleneVaelor_Rigged.blend",
        "out_fbx": "Game/Assets/Resources/Models/Characters/Legendaries/Legendary_08A_SeleneVaelor.fbx",
        "mat_name": "Mat_Legendary_08A_SeleneVaelor",
        "target_shoulder_z": 1.385,
        "shoulder_x_scale": 0.90,
        "tpose_elev_deg": -0.5,
        "arm_length_scale": 0.98,
        "mode": "apose_auto",
        # Palms sculpted ~45 deg forward-open -> gentle pronation puts palms cleanly DOWN (-Z)
        "pre_pronation_deg": (10.0, 25.0, 10.0),
        "arm_capsule_radius": 0.088,
        "forearm_capsule_radius": 0.092,
        "hand_capsule_radius": 0.112,
        "arm_back_y_margin": 0.080,
        "arm_z_top_margin": 0.080,
        "cloth_masks": {
            "feather_m": 0.070,
            "rigid_head": True,
            "head_x_max": 0.21,
            "head_y_max": 0.18,
            "protect_pauldrons": False,
            "protect_front_tabard": True,
            "front_tabard_x": 0.22,
            "front_tabard_z_min": 0.14,
            "front_tabard_y_offset": -0.025,
            "front_tabard_exclude_knees": False,
            "protect_back_cloak": True,
            "back_cloak_x_max": 0.34,
            "back_cloak_y_offset": 0.045,
            "back_cloak_z_min": 0.14,
            "back_cloak_z_top_offset": -0.18,
            # Hanging blue chiffon sleeves drape smoothly from forearms down toward torso/hips!
            "wrist_veil_gradient": {
                "arm_clearance": 0.045,
                "waist_x_min": 0.175,
                "cuff_x_max": 0.56,
                "z_min": 0.52,
                "y_min": -0.18,
                "y_max": 0.22,
                "feather_m": 0.055,
                "power": 1.0,
                "cuff_seed_radius": 0.12,
                "scalar_smooth_iters": 45,
            },
        },
    },
    "Legendary_08B_NoxianVaelor": {
        "gender": "M",
        "source_blend": "BlenderSource/Characters/RiggedAll/Legendary_08B_NoxianVaelor_Rigged.blend",
        "out_fbx": "Game/Assets/Resources/Models/Characters/Legendaries/Legendary_08B_NoxianVaelor.fbx",
        "mat_name": "Mat_Legendary_08B_NoxianVaelor",
        "target_shoulder_z": 1.425,
        "tpose_elev_deg": -2.0,
        "arm_length_scale": 1.00,
        "mode": "apose_auto",
        "arm_capsule_radius": 0.095,
        "forearm_capsule_radius": 0.105,
        "hand_capsule_radius": 0.115,
        "arm_back_y_margin": 0.080,
        "arm_z_top_margin": 0.070,
        "cloth_masks": {
            "feather_m": 0.070,
            "rigid_head": True,
            "head_x_max": 0.18,
            "head_y_max": 0.18,
            "protect_pauldrons": True,
            "pauldron_x_min": 0.170,
            "pauldron_arm_clearance": 0.055,
            "pauldron_z_floor_below_sh": 0.06,
            "pauldron_feather_m": 0.085,
            "protect_front_tabard": True,
            "front_tabard_x": 0.18,
            "front_tabard_z_min": 0.20,
            "front_tabard_y_offset": -0.030,
            "front_tabard_exclude_knees": False,
            "protect_back_cloak": True,
            "back_cloak_x_max": 0.34,
            "back_cloak_y_offset": 0.045,
            "back_cloak_z_min": 0.20,
            "back_cloak_z_top_offset": -0.10,
        },
    },
    "Legendary_09_DarianLocke": {
        "gender": "M",
        "source_blend": "BlenderSource/Characters/RiggedAll/Legendary_09_DarianLocke_Rigged.blend",
        "out_fbx": "Game/Assets/Resources/Models/Characters/Legendaries/Legendary_09_DarianLocke.fbx",
        "mat_name": "Mat_Legendary_09_DarianLocke",
        "target_shoulder_z": 1.410,
        "tpose_elev_deg": -2.0,
        "arm_length_scale": 1.02,
        "mode": "apose_auto",
        "arm_capsule_radius": 0.095,
        "forearm_capsule_radius": 0.095,
        "hand_capsule_radius": 0.112,
        "arm_back_y_margin": 0.080,
        "arm_z_top_margin": 0.075,
        "cloth_masks": {
            "feather_m": 0.070,
            "rigid_head": True,
            "head_x_max": 0.23,  # Wide pirate hat brim!
            "head_y_max": 0.24,
            "protect_pauldrons": True,
            "pauldron_x_min": 0.175,
            "pauldron_arm_clearance": 0.060,
            "pauldron_z_floor_below_sh": 0.04,
            "pauldron_feather_m": 0.080,
            "protect_front_tabard": False,
            "protect_back_cloak": True,
            "back_cloak_x_max": 0.36,   # Long flared pirate coat & right-hip holster!
            "back_cloak_y_offset": 0.045,
            "back_cloak_z_min": 0.24,
            "back_cloak_z_top_offset": -0.25,
            "back_cloak_side_skirt_x_min": 0.170,
            "back_cloak_side_skirt_y_min": -0.16,  # Includes right-hip holster cleanly on Hips!
        },
    },
    "Class_08_Cibermonge": {
        "gender": "M",
        "source_blend": "BlenderSource/Characters/RiggedClasses/Class_08_Cibermonge_Rigged.blend",
        "out_fbx": "Game/Assets/Resources/Models/Characters/Classes/Class_08_Cibermonge.fbx",
        "mat_name": "Mat_Class_08_Cibermonge",
        "target_shoulder_z": 1.385,
        "shoulder_x_scale": 1.04,
        "tpose_elev_deg": -2.0,
        "arm_length_scale": 1.12,  # Massive oversized monk gauntlets reach +0.66m in A-pose!
        "mode": "apose_auto",
        "arm_capsule_radius": 0.105,
        "forearm_capsule_radius": 0.145,  # Encloses entire massive bronze gauntlet!
        "hand_capsule_radius": 0.155,
        "arm_back_y_margin": 0.115,
        "arm_z_top_margin": 0.085,
        "cloth_masks": {
            "feather_m": 0.065,
            "rigid_head": True,
            "head_x_max": 0.135,   # Strictly head/face; halo behind sits in back_fixture (Spine2)!
            "head_y_max": 0.095,
            "head_z_max": 1.72,
            "protect_back_fixture": True,
            "back_fixture_y_min": 0.085,
            "back_fixture_z_min": 1.24,
            "back_fixture_wing_x_min": 0.140,
            "back_fixture_wing_z_min": 1.48,  # Entire golden sun halo locked cleanly to Spine2!
            "protect_front_tabard": True,
            "front_tabard_x": 0.175,
            "front_tabard_z_min": 0.38,
            "front_tabard_y_offset": -0.040,
            "front_tabard_exclude_knees": True,
            "protect_back_cloak": True,
            "back_cloak_x_max": 0.28,
            "back_cloak_y_offset": 0.050,
            "back_cloak_z_min": 0.38,
            "back_cloak_z_top_offset": -0.30,
        },
    },
}


# ==============================================================================
# UTILITIES: SMOOTH SHADING, CENTERING, EXPORT, META SYNC
# ==============================================================================
def enforce_aaa_smooth_normals(mesh: bpy.types.Object) -> int:
    """Enforce 100% smooth shading, 0 sharp edges, clear stale split normals (Blender 4.0 safe)."""
    me = mesh.data
    bpy.ops.object.select_all(action="DESELECT")
    mesh.select_set(True)
    bpy.context.view_layer.objects.active = mesh
    if me.has_custom_normals:
        bpy.ops.mesh.customdata_custom_splitnormals_clear()
    me.use_auto_smooth = False
    for e in me.edges:
        e.use_edge_sharp = False
    for p in me.polygons:
        p.use_smooth = True
    me.update()
    sharp_cnt = sum(1 for e in me.edges if e.use_edge_sharp)
    if sharp_cnt != 0:
        raise RuntimeError(f"{mesh.name}: expected 0 sharp edges, got {sharp_cnt}")
    return sharp_cnt


def ground_mesh_zmin_exact(mesh: bpy.types.Object) -> float:
    n = len(mesh.data.vertices)
    if n == 0:
        return 0.0
    co = np.empty(n * 3, dtype=np.float32)
    mesh.data.vertices.foreach_get("co", co)
    co = co.reshape((n, 3))
    zmin = float(co[:, 2].min())
    if abs(zmin) > 1e-5:
        co[:, 2] -= zmin
        mesh.data.vertices.foreach_set("co", co.ravel())
        mesh.data.update()
    return zmin


def recenter_unbiased_ankle_head(mesh: bpy.types.Object) -> Tuple[float, float, float]:
    """
    Center mesh cleanly on X=0, Y=0, Zmin=0 using ankles + head centerline for X
    (100% immune to asymmetric wolf pauldrons, holsters, capes, or shields!).
    """
    bpy.ops.object.select_all(action="DESELECT")
    mesh.select_set(True)
    bpy.context.view_layer.objects.active = mesh
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

    n = len(mesh.data.vertices)
    co = np.empty(n * 3, dtype=np.float64)
    mesh.data.vertices.foreach_get("co", co)
    co = co.reshape((n, 3))

    zmin = float(co[:, 2].min())
    co[:, 2] -= zmin
    zmax = float(co[:, 2].max())

    ank = co[(co[:, 2] > 0.05) & (co[:, 2] < 0.25)]
    ank_cx = 0.5 * (float(np.percentile(ank[:, 0], 5)) + float(np.percentile(ank[:, 0], 95))) if len(ank) > 20 else 0.0
    hd = co[(co[:, 2] > 0.80 * zmax) & (co[:, 2] < 0.92 * zmax) & (np.abs(co[:, 0] - ank_cx) < 0.16)]
    hd_cx = float(np.median(hd[:, 0])) if len(hd) > 20 else ank_cx
    cx = 0.5 * (ank_cx + hd_cx)

    core = co[(co[:, 2] > 0.35 * zmax) & (co[:, 2] < 0.65 * zmax) & (np.abs(co[:, 0] - cx) < 0.16)]
    cy = 0.5 * (float(np.percentile(core[:, 1], 5)) + float(np.percentile(core[:, 1], 95))) if len(core) > 20 else 0.0

    co[:, 0] -= cx
    co[:, 1] -= cy
    mesh.data.vertices.foreach_set("co", co.astype(np.float32).ravel())
    mesh.data.update()
    return cx, cy, zmin


def clean_micro_floating_islands(mesh: bpy.types.Object, max_island_verts: int = 35) -> int:
    """Remove tiny stray disconnected floating debris triangles (< 35 verts) if any exist."""
    bm = bmesh.new()
    bm.from_mesh(mesh.data)
    bm.verts.ensure_lookup_table()
    n = len(bm.verts)
    vis = [False] * n
    comps = []
    for i, v in enumerate(bm.verts):
        if not vis[i]:
            st = [v]
            vis[i] = True
            comp = []
            while st:
                u = st.pop()
                comp.append(u)
                for e in u.link_edges:
                    w = e.other_vert(u)
                    if not vis[w.index]:
                        vis[w.index] = True
                        st.append(w)
            comps.append(comp)
    comps.sort(key=len, reverse=True)
    to_del = []
    for comp in comps[1:]:
        if len(comp) <= max_island_verts:
            to_del.extend(comp)
    if to_del:
        bmesh.ops.delete(bm, geom=to_del, context="VERTS")
        bm.to_mesh(mesh.data)
        mesh.data.update()
    bm.free()
    return len(to_del)


def export_unity_fbx(out_fbx: str) -> None:
    os.makedirs(os.path.dirname(os.path.abspath(out_fbx)), exist_ok=True)
    bpy.ops.export_scene.fbx(
        filepath=out_fbx,
        use_selection=False,
        apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_UNITS",
        bake_space_transform=False,
        object_types={"ARMATURE", "MESH"},
        use_mesh_modifiers=True,
        mesh_smooth_type="FACE",
        add_leaf_bones=False,
        bake_anim=False,
        path_mode="AUTO",
        embed_textures=False,
        axis_forward="-Z",
        axis_up="Y",
    )


def ensure_clean_meta(fbx_path: str) -> None:
    """Keep GUID & externalObjects byte-exact; guarantee human=[], skeleton=[], armTwist/foreArmTwist=0.5."""
    meta_path = fbx_path + ".meta"
    if not os.path.exists(meta_path):
        return
    with open(meta_path, "r", encoding="utf-8", newline="") as rf:
        text = rf.read()
    eol = "\r\n" if "\r\n" in text else "\n"
    m_guid_b = re.search(r"^guid:\s*([0-9a-fA-F]{32})", text, re.MULTILINE)
    m_ext_b = re.search(r"(  externalObjects:[\s\S]*?)(?=\r?\n  materials:)", text)

    t = re.sub(
        r"(  humanDescription:\r?\n    serializedVersion: \d+\r?\n    human:)\r?\n(?:    - [\s\S]*?)(?=\r?\n    skeleton:)",
        r"\1 []",
        text,
        count=1,
    )
    t = re.sub(
        r"(    skeleton:)\r?\n(?:    - [\s\S]*?)(?=\r?\n    armTwist:)",
        r"\1 []",
        t,
        count=1,
    )
    for k in ("armTwist", "foreArmTwist", "upperLegTwist", "legTwist"):
        t = re.sub(rf"(    {k}:\s*)[0-9.]+", rf"\g<1>0.5", t)

    if t != text:
        m_guid_a = re.search(r"^guid:\s*([0-9a-fA-F]{32})", t, re.MULTILINE)
        m_ext_a = re.search(r"(  externalObjects:[\s\S]*?)(?=\r?\n  materials:)", t)
        if m_guid_b and (not m_guid_a or m_guid_b.group(1) != m_guid_a.group(1)):
            raise RuntimeError(f"GUID mismatch in {meta_path}")
        if m_ext_b and (not m_ext_a or m_ext_b.group(1) != m_ext_a.group(1)):
            raise RuntimeError(f"externalObjects mismatch in {meta_path}")
        tmp_fd, tmp_p = tempfile.mkstemp(dir=os.path.dirname(os.path.abspath(meta_path)), suffix=".meta.tmp")
        try:
            with os.fdopen(tmp_fd, "w", encoding="utf-8", newline="") as wf:
                wf.write(t.replace("\r\n", "\n").replace("\n", eol))
            os.replace(tmp_p, meta_path)
        finally:
            if os.path.exists(tmp_p):
                os.remove(tmp_p)


# ==============================================================================
# CANONICAL ORIENTATION & TWIST-FREE ARM FITTING + BAKE (ZERO HOLONOMY!)
# ==============================================================================
def build_canonical_bone_rot_world(dir_w: Vector, z_hint_w: Vector = Vector((0.0, 0.0, -1.0))) -> Matrix:
    """
    Build exact orthonormal 3x3 world rotation matrix for a Blender EditBone/PoseBone:
      col 1 (+Y) = bone direction `dir_w`
      col 2 (+Z) = component of `z_hint_w` orthogonal to +Y (for Mixamo arms: world -Z = palms down!)
      col 0 (+X) = +Y cross +Z (right-handed!)
    """
    y = dir_w.normalized()
    z = (z_hint_w - y * z_hint_w.dot(y)).normalized()
    x = y.cross(z).normalized()
    z = x.cross(y).normalized()
    return Matrix((
        (x.x, y.x, z.x),
        (x.y, y.y, z.y),
        (x.z, y.z, z.z),
    ))


def align_subtree_to_target_matrix(
    eb: bpy.types.ArmatureEditBones,
    root_name: str,
    target_R_local: Matrix,
) -> None:
    """Rigidly rotate an EditBone subtree so root's 3x3 local orientation equals `target_R_local`."""
    root = eb.get(root_name)
    if not root:
        return
    cur_R = root.matrix.to_3x3().normalized()
    delta_R = target_R_local @ cur_R.inverted()
    rotate_subtree_snapshot_rigid(eb, root_name, root.head.copy(), delta_R)


def scale_bone_length_and_shift_descendants(
    eb: bpy.types.ArmatureEditBones,
    bone_name: str,
    scale_factor: float,
) -> None:
    """Scale a bone's length along its current axis and translate all descendants cleanly."""
    b = eb.get(bone_name)
    if not b or abs(scale_factor - 1.0) < 1e-4:
        return
    old_tail = b.tail.copy()
    new_tail = b.head + (b.tail - b.head) * scale_factor
    delta = new_tail - old_tail
    b.tail = new_tail
    # Recursively translate children
    stack = list(b.children)
    while stack:
        ch = stack.pop()
        uc = ch.use_connect
        ch.use_connect = False
        ch.head += delta
        ch.tail += delta
        ch.use_connect = uc
        stack.extend(ch.children)


def trace_side_hand_target(V: np.ndarray, sign: float, sh_w: np.ndarray) -> Tuple[np.ndarray, np.ndarray]:
    """
    Find exact sculpted wrist and fingertip world coords on side `sign` (+1=Left, -1=Right)
    by scanning from the outermost arm vertex (always the hand!) cleanly inward.
    """
    cand = V[
        (sign * V[:, 0] > abs(sh_w[0]) + 0.08)
        & (V[:, 2] > 0.72)
        & (V[:, 2] < sh_w[2] + 0.30)
        & (V[:, 1] < 0.14)
    ]
    if len(cand) < 15:
        return sh_w + np.array([sign * 0.32, -0.05, -0.38]), sh_w + np.array([sign * 0.38, -0.06, -0.45])
    xmax = float(np.percentile(sign * cand[:, 0], 99.6))
    tip_pts = cand[sign * cand[:, 0] >= xmax - 0.035]
    tip = tip_pts.mean(axis=0)
    # Wrist sits ~7–9 cm inward along the arm from fingertip toward shoulder
    d_to_tip = np.linalg.norm(cand - tip[None, :], axis=1)
    wr_band = cand[(d_to_tip >= 0.065) & (d_to_tip <= 0.125)]
    wr = np.median(wr_band, axis=0) if len(wr_band) >= 8 else (tip * 0.85 + sh_w * 0.15)
    return wr, tip


def import_and_fit_armature_v4(
    mesh: bpy.types.Object,
    profile: Dict[str, Any],
) -> Tuple[bpy.types.Object, Dict[str, Matrix], Dict[str, Any]]:
    """
    1. Import canonical 78-bone Mixamo armature.
    2. Scale uniformly by `target_shoulder_z / RAW_MIXAMO_SHOULDER_Z` (EXACT real anatomy — NO -14% bug!).
    3. Optionally calibrate shoulder width (`shoulder_x_scale`) and arm lengths (`arm_length_scale`).
    4. Straighten Arm -> ForeArm -> Hand to EXACT canonical horizontal collinear T-Pose (`tpose_elev_deg`,
       yaw=0, palms DOWN `bone +Z = world -Z`) and snapshot exact canonical 3x3 orientations `canon_R_w`!
    5. Fit armature to the pristine sculpted mesh (A-pose per-side or joint-guided + explicit anatomical
       forearm/hand pronation roll for Rhea Voss / Selene Vaelor!).
    """
    V = get_world_coords_np(mesh)
    target_sh_z = float(profile["target_shoulder_z"])
    tpose_elev = float(profile.get("tpose_elev_deg", -2.0))
    sh_x_scale = float(profile.get("shoulder_x_scale", 1.0))
    arm_len_scale = float(profile.get("arm_length_scale", 1.0))

    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=MIXAMO_TPOSE_FBX)
    new_objs = [o for o in bpy.data.objects if o not in before]
    arm = next(o for o in new_objs if o.type == "ARMATURE")
    for o in new_objs:
        if o != arm:
            bpy.data.objects.remove(o, do_unlink=True)
    arm.name = "Armature"
    arm.location = (0.0, 0.0, 0.0)
    bpy.context.view_layer.update()

    # Exact anatomical uniform scale from real Mixamo shoulder Z (1.5292 m) — NEVER HeadTop_End.tail (2.089 m)!
    cur_sh_z = float((arm.matrix_world @ arm.data.bones["mixamorig:LeftArm"].head_local).z)
    ratio = target_sh_z / max(0.5, cur_sh_z)
    arm.scale = (arm.scale[0] * ratio, arm.scale[1] * ratio, arm.scale[2] * ratio)
    bpy.context.view_layer.update()

    bpy.ops.object.select_all(action="DESELECT")
    arm.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode="EDIT")
    eb = arm.data.edit_bones
    mw3 = arm.matrix_world.to_3x3()
    mw3_inv = mw3.inverted()

    # Optional shoulder width & arm length calibration while still in straight canonical T-pose!
    for s in ("Left", "Right"):
        if abs(sh_x_scale - 1.0) > 1e-3:
            scale_bone_length_and_shift_descendants(eb, f"mixamorig:{s}Shoulder", sh_x_scale)
        if abs(arm_len_scale - 1.0) > 1e-3:
            scale_bone_length_and_shift_descendants(eb, f"mixamorig:{s}Arm", arm_len_scale)
            scale_bone_length_and_shift_descendants(eb, f"mixamorig:{s}ForeArm", arm_len_scale)
            scale_bone_length_and_shift_descendants(eb, f"mixamorig:{s}Hand", min(1.08, arm_len_scale))

    # Step A: Straighten Arm -> ForeArm -> Hand to EXACT canonical horizontal collinear T-Pose
    # with EXACT Mixamo palm-down roll (+Z = world -Z) and save `canon_R_w` for twist-free bake!
    canon_R_w: Dict[str, Matrix] = {}
    for s, sign in (("Left", 1.0), ("Right", -1.0)):
        dir_w = Vector((
            sign * math.cos(math.radians(tpose_elev)),
            0.0,
            math.sin(math.radians(tpose_elev)),
        )).normalized()
        R_w = build_canonical_bone_rot_world(dir_w, z_hint_w=Vector((0.0, 0.0, -1.0)))
        R_l = (mw3_inv @ R_w).normalized()
        for part in ("Arm", "ForeArm", "Hand"):
            bn = f"mixamorig:{s}{part}"
            canon_R_w[bn] = R_w.copy()
            align_subtree_to_target_matrix(eb, bn, R_l)

    # Step B: Fit Edit-Mode arms to the pristine sculpted mesh
    mode = str(profile.get("mode", "apose_auto"))
    pre_pron = profile.get("pre_pronation_deg", (0.0, 0.0, 0.0))
    fit_info: Dict[str, Any] = {
        "ratio": round(ratio, 4),
        "target_shoulder_z": target_sh_z,
        "tpose_elev_deg": tpose_elev,
        "mode": mode,
    }

    if mode == "joint_guided":
        joints_cfg = profile["arm_joints"]
        for s, sign in (("Left", 1.0), ("Right", -1.0)):
            jcfg = joints_cfg[s]
            el_w = Vector(jcfg["elbow"])
            wr_w = Vector(jcfg["wrist"])
            tp_w = Vector(jcfg["tip"])
            for part, tgt_w, len_frac in (("Arm", el_w, 1.0), ("ForeArm", wr_w, 1.0), ("Hand", tp_w, 0.72)):
                b = eb[f"mixamorig:{s}{part}"]
                head_w = arm.matrix_world @ b.head
                vec_w = tgt_w - head_w
                cur_len_w = ((arm.matrix_world @ b.tail) - head_w).length
                want_len_w = vec_w.length * len_frac
                if cur_len_w > 1e-4 and want_len_w > 0.04:
                    scale_bone_length_and_shift_descendants(eb, b.name, want_len_w / cur_len_w)
                dir_w = vec_w.normalized()
                cur_l = (b.tail - b.head).normalized()
                tgt_l = (mw3_inv @ dir_w).normalized()
                R = cur_l.rotation_difference(tgt_l).to_matrix()
                rotate_subtree_snapshot_rigid(eb, b.name, b.head.copy(), R)
            # Apply distributed supination/pronation roll matching the sculpted palms BEFORE skinning!
            for part, deg in zip(("Arm", "ForeArm", "Hand"), pre_pron):
                if abs(deg) > 0.5:
                    b = eb[f"mixamorig:{s}{part}"]
                    axis_l = (b.tail - b.head).normalized()
                    R_roll = Matrix.Rotation(math.radians(-sign * deg), 3, axis_l)
                    rotate_subtree_snapshot_rigid(eb, b.name, b.head.copy(), R_roll)
    else:
        # Mode "apose_auto": measure each side's sculpted arm (shoulder -> wrist -> fingertip)
        axis_y_l = (mw3_inv @ Vector((0.0, 1.0, 0.0))).normalized()
        axis_z_l = (mw3_inv @ Vector((0.0, 0.0, 1.0))).normalized()
        for s, sign in (("Left", 1.0), ("Right", -1.0)):
            a_b = eb[f"mixamorig:{s}Arm"]
            sh_w = np.array(arm.matrix_world @ a_b.head, dtype=np.float64)
            wr_w, tip_w = trace_side_hand_target(V, sign, sh_w)
            # Compute target elevation & forward sweep from shoulder to wrist
            dx = max(0.10, sign * (wr_w[0] - sh_w[0]))
            dz = wr_w[2] - sh_w[2]
            dy = wr_w[1] - sh_w[1]
            tgt_elev = max(-72.0, min(10.0, math.degrees(math.atan2(dz, dx))))
            delta_elev = tgt_elev - tpose_elev
            tgt_fwd = max(-14.0, min(24.0, math.degrees(math.atan2(-dy, max(0.12, math.hypot(dx, dz))))))

            # Rotate Arm rigidly (elevation around world +Y, then forward sweep around world +Z)
            piv = a_b.head.copy()
            R_el = Matrix.Rotation(math.radians(-sign * delta_elev), 3, axis_y_l)
            rotate_subtree_snapshot_rigid(eb, a_b.name, piv, R_el)
            if abs(tgt_fwd) > 1.0:
                R_fw = Matrix.Rotation(math.radians(-sign * tgt_fwd), 3, axis_z_l)
                rotate_subtree_snapshot_rigid(eb, a_b.name, piv, R_fw)

            # Fine-tune Hand orientation toward actual fingertip
            h_b = eb[f"mixamorig:{s}Hand"]
            wr_now = arm.matrix_world @ h_b.head
            tip_vec = Vector(tip_w.tolist()) - wr_now
            if tip_vec.length > 0.03:
                cur_l = (h_b.tail - h_b.head).normalized()
                tgt_l = (mw3_inv @ tip_vec.normalized()).normalized()
                if cur_l.dot(tgt_l) > 0.5:
                    R_h = cur_l.rotation_difference(tgt_l).to_matrix()
                    rotate_subtree_snapshot_rigid(eb, h_b.name, h_b.head.copy(), R_h)

            # Optional gentle pronation pre-roll (e.g. Selene Vaelor open-palms-forward)
            for part, deg in zip(("Arm", "ForeArm", "Hand"), pre_pron):
                if abs(deg) > 0.5:
                    b = eb[f"mixamorig:{s}{part}"]
                    axis_l = (b.tail - b.head).normalized()
                    R_roll = Matrix.Rotation(math.radians(-sign * deg), 3, axis_l)
                    rotate_subtree_snapshot_rigid(eb, b.name, b.head.copy(), R_roll)

            fit_info[s] = {
                "sh_w": [round(float(x), 3) for x in sh_w],
                "wr_w": [round(float(x), 3) for x in wr_w],
                "elev_deg": round(tgt_elev, 1),
                "fwd_deg": round(tgt_fwd, 1),
            }

    bpy.ops.object.mode_set(mode="OBJECT")
    bpy.context.view_layer.update()
    return arm, canon_R_w, fit_info


def build_anatomical_skinning_v4(
    mesh: bpy.types.Object,
    arm: bpy.types.Object,
    profile: Dict[str, Any],
) -> Dict[str, Any]:
    """
    AAA anatomically isolated geodesic + feathered skinning:
      - Tight arm-capsule computed FIRST (protects pauldrons, back cloaks, dorsal halos, hips/holsters).
      - Armpit/ribcage wall guard eliminates underarm webs in T-Pose.
      - Asymmetric left-only pauldron support (Kieran Ashvale wolf head!).
      - C1 continuous Z-spline back cloak + front tabard + wrist_veil_gradient (Selene Vaelor!).
      - Foot-sole 0% UpLeg/Leg lock.
      - Barrier-respecting cliff smoother (`max_grad=4.0`, `cliff_thresh=0.14`), top-4 normalized.
    """
    V = get_world_coords_np(mesh)
    N = V.shape[0]
    me = mesh.data
    cm = profile.get("cloth_masks") or {}

    for vg in list(mesh.vertex_groups):
        mesh.vertex_groups.remove(vg)

    ne = len(me.edges)
    ev = np.empty(ne * 2, dtype=np.int64)
    me.edges.foreach_get("vertices", ev)
    ev = ev.reshape((ne, 2))
    elen = np.linalg.norm(V[ev[:, 0]] - V[ev[:, 1]], axis=1)
    adj: List[List[Tuple[int, float]]] = [[] for _ in range(N)]
    for (a_i, b_i), l in zip(ev.tolist(), elen.tolist()):
        adj[a_i].append((b_i, l))
        adj[b_i].append((a_i, l))

    hips_z = float((arm.matrix_world @ arm.data.bones["mixamorig:Hips"].head_local).z)
    neck_z = float((arm.matrix_world @ arm.data.bones["mixamorig:Neck"].head_local).z)
    shoulder_z = float((arm.matrix_world @ arm.data.bones["mixamorig:LeftArm"].head_local).z)
    knee_z = float((arm.matrix_world @ arm.data.bones["mixamorig:LeftLeg"].head_local).z)

    bone_segs = []
    bidx: Dict[str, int] = {}
    for bname in DEFORM_BONES:
        b = arm.data.bones.get(bname)
        if not b:
            continue
        h = np.array(arm.matrix_world @ b.head_local, dtype=np.float64)
        t = np.array(arm.matrix_world @ b.tail_local, dtype=np.float64)
        side = 0
        if "Left" in bname or "Right" in bname:
            side = 1 if (h[0] + t[0]) * 0.5 >= 0.0 else -1
        is_leg = any(k in bname for k in ("UpLeg", "Leg", "Foot", "ToeBase"))
        is_arm = any(k in bname for k in ("Arm", "Hand"))
        is_hand = "Hand" in bname
        is_upper_arm = bname in ("mixamorig:LeftArm", "mixamorig:RightArm")
        is_head = bname == "mixamorig:Head"
        sigma = 0.088 if is_hand else (0.078 if is_upper_arm else (0.074 if is_arm else (0.078 if is_leg else (0.105 if is_head else 0.095))))
        vg = mesh.vertex_groups.new(name=bname)
        bidx[bname] = len(bone_segs)
        bone_segs.append((bname, h, t, side, is_leg, is_arm, is_hand, is_head, sigma, vg))

    B = len(bone_segs)
    W = np.zeros((N, B), dtype=np.float64)

    # Step 1: Tight Arm Capsules + Ribcage Underarm Guard + Pauldron Protection
    r_arm = float(profile.get("arm_capsule_radius", 0.095))
    r_fa = float(profile.get("forearm_capsule_radius", 0.100))
    r_hnd = float(profile.get("hand_capsule_radius", 0.115))
    back_y_margin = float(profile.get("arm_back_y_margin", 0.080))
    arm_z_top_margin = float(profile.get("arm_z_top_margin", 0.080))
    rib_pad = float(profile.get("ribcage_guard_x_pad", 0.018))
    force_raised = bool(profile.get("force_raised_arm_capture", False))
    y_back_hard_cut = float(cm["back_cloak_y_min"]) if cm.get("back_cloak_y_min") is not None else 9.0

    in_arm_core: Dict[str, np.ndarray] = {}
    in_arm_env: Dict[str, np.ndarray] = {}
    in_distal_arm: Dict[str, np.ndarray] = {}
    hand_ext_by_side: Dict[str, Tuple[np.ndarray, np.ndarray]] = {}
    pauldron_L_pre = np.zeros(N, dtype=bool)
    pauldron_R_pre = np.zeros(N, dtype=bool)

    for s, sign in (("Left", 1.0), ("Right", -1.0)):
        sh = np.array(arm.matrix_world @ arm.data.bones[f"mixamorig:{s}Arm"].head_local, dtype=np.float64)
        el = np.array(arm.matrix_world @ arm.data.bones[f"mixamorig:{s}ForeArm"].head_local, dtype=np.float64)
        wr = np.array(arm.matrix_world @ arm.data.bones[f"mixamorig:{s}Hand"].head_local, dtype=np.float64)
        ht = np.array(arm.matrix_world @ arm.data.bones[f"mixamorig:{s}Hand"].tail_local, dtype=np.float64)
        hvec = ht - wr
        hdir = hvec / max(float(np.linalg.norm(hvec)), 1e-8)
        hand_ext_tip = wr + hdir * max(float(np.linalg.norm(hvec)) + 0.11, 0.21)
        hand_ext_by_side[s] = (wr, hand_ext_tip)

        d0, P0, u0 = _seg_closest_points(V, sh, el)
        d1, P1, u1 = _seg_closest_points(V, el, wr)
        d2, P2, u2 = _seg_closest_points(V, wr, hand_ext_tip)

        d_stack = np.stack([d0, d1, d2], axis=1)
        k_star = np.argmin(d_stack, axis=1)
        d_perp = d_stack[np.arange(N), k_star]
        P_close = np.where((k_star == 0)[:, None], P0, np.where((k_star == 1)[:, None], P1, P2))
        r_cap_v = np.where(k_star == 0, r_arm, np.where(k_star == 1, r_fa, r_hnd))
        u_chain = np.where(k_star == 0, u0, np.where(k_star == 1, 1.0 + u1, 2.0 + u2))

        not_behind = V[:, 1] <= (P_close[:, 1] + back_y_margin)
        if y_back_hard_cut < 5.0:
            outside_sh = sign * V[:, 0] > abs(float(sh[0])) + 0.05
            not_behind &= (~outside_sh) | (V[:, 1] < y_back_hard_cut)

        sh_abs_x = abs(float(sh[0]))
        torso_arm_x_cut = max(0.24, sh_abs_x + 0.055)
        in_medial_hip = (sign * V[:, 0] < torso_arm_x_cut) & (V[:, 2] < hips_z + 0.15)
        # Underarm ribcage/lat guard: below armpit, block ribcage/waist flaps near torso wall from arm capture!
        in_ribcage = (
            (sign * V[:, 0] < sh_abs_x + rib_pad)
            & (V[:, 2] < shoulder_z - 0.080)
            & (V[:, 2] > hips_z - 0.05)
            & (d0 > 0.055)
        ) if not force_raised else np.zeros(N, dtype=bool)

        hand_z_floor = min(float(hand_ext_tip[2]) - 0.08, hips_z - 0.18)
        arm_z_ceil = max(
            shoulder_z + arm_z_top_margin,
            float(el[2]) + r_fa + 0.04,
            float(wr[2]) + r_hnd + 0.04,
            float(hand_ext_tip[2]) + r_hnd + 0.05,
        )

        # Pauldron ceiling strictly above upper arm centerline!
        prot_pld = bool(cm.get("protect_pauldrons", False)) or (
            s == "Left" and bool(cm.get("protect_pauldrons_left_only", False))
        )
        pld_s = np.zeros(N, dtype=bool)
        if prot_pld:
            px_min = float(cm.get("pauldron_x_min", 0.170))
            p_clr = float(cm.get("pauldron_arm_clearance", 0.055))
            p_z_floor = shoulder_z - float(cm.get("pauldron_z_floor_below_sh", 0.08))
            t_sh_el = np.clip((sign * V[:, 0] - sh_abs_x) / max(0.05, sign * (el[0] - sh[0])), 0.0, 1.35)
            z_arm_line = sh[2] + t_sh_el * (el[2] - sh[2])
            pld_s = (
                (sign * V[:, 0] > px_min)
                & (V[:, 2] > np.maximum(z_arm_line + p_clr, p_z_floor))
                & (V[:, 2] <= shoulder_z + 0.42)
            )
        if s == "Left":
            pauldron_L_pre = pld_s
        else:
            pauldron_R_pre = pld_s

        core_s = (
            (d_perp <= r_cap_v)
            & (sign * V[:, 0] > sh_abs_x - 0.010)
            & not_behind
            & (~in_medial_hip)
            & (~in_ribcage)
            & (~pld_s)
            & (V[:, 2] >= hand_z_floor)
            & (V[:, 2] <= arm_z_ceil)
        )
        env_s = (
            (d_perp <= (r_cap_v + 0.045))
            & (sign * V[:, 0] > sh_abs_x - 0.025)
            & not_behind
            & (~in_medial_hip)
            & (~in_ribcage)
            & (~pld_s)
            & (V[:, 2] >= hand_z_floor - 0.03)
            & (V[:, 2] <= arm_z_ceil + 0.04)
        )
        if force_raised:
            # For raised-forearm sculpts (Rhea Voss), guarantee 100% of vertices outside |X|>0.24 & Z>1.22 are arm!
            raised_out = (sign * V[:, 0] > sh_abs_x + 0.045) & (V[:, 2] > 1.22)
            core_s |= raised_out
            env_s |= raised_out
        in_arm_core[s] = core_s
        in_arm_env[s] = env_s
        in_distal_arm[s] = core_s & ((u_chain >= 0.45) | (sign * V[:, 0] > sh_abs_x + 0.08 if force_raised else False))

    arm_core_union = in_arm_core["Left"] | in_arm_core["Right"]
    arm_env_union = in_arm_env["Left"] | in_arm_env["Right"]
    distal_arm_union = in_distal_arm["Left"] | in_distal_arm["Right"]

    # Step 2: Semantic Cloth, Head, Pauldron & Back-Fixture Masks
    head_rigid_mask = np.zeros(N, dtype=bool)
    neck_blend_mask = np.zeros(N, dtype=bool)
    if cm.get("rigid_head", True):
        hx = float(cm.get("head_x_max", 0.17))
        hy = float(cm.get("head_y_max", 0.18))
        hz_max = float(cm.get("head_z_max", 2.50))
        head_rigid_mask = (
            (V[:, 2] > neck_z + 0.020)
            & (V[:, 2] <= hz_max)
            & (np.abs(V[:, 0]) < hx)
            & (V[:, 1] < hy)
            & (~arm_core_union)
        )
        neck_blend_mask = (
            (V[:, 2] >= neck_z - 0.045)
            & (V[:, 2] <= neck_z + 0.035)
            & (np.abs(V[:, 0]) < min(0.14, hx))
            & (V[:, 1] < hy)
            & (~head_rigid_mask)
            & (~arm_core_union)
        )

    back_fixture_mask = np.zeros(N, dtype=bool)
    if cm.get("protect_back_fixture", False):
        bf_y = float(cm.get("back_fixture_y_min", 0.085))
        bf_z = float(cm.get("back_fixture_z_min", 1.24))
        bf_wx = float(cm.get("back_fixture_wing_x_min", 0.99))
        bf_wz = float(cm.get("back_fixture_wing_z_min", 2.50))
        back_fixture_mask = (
            ((V[:, 1] >= bf_y) & (V[:, 2] >= bf_z))
            | ((np.abs(V[:, 0]) >= bf_wx) & (V[:, 2] >= bf_wz))
        ) & (~head_rigid_mask) & (~arm_core_union)

    pauldron_L_mask = pauldron_L_pre & (~head_rigid_mask) & (~neck_blend_mask) & (~arm_core_union)
    pauldron_R_mask = pauldron_R_pre & (~head_rigid_mask) & (~neck_blend_mask) & (~arm_core_union)

    collar_petals_mask = np.zeros(N, dtype=bool)
    if cm.get("protect_collar_petals", False):
        collar_petals_mask = (
            (V[:, 2] >= shoulder_z - 0.04)
            & (V[:, 2] <= neck_z + 0.06)
            & (np.abs(V[:, 0]) >= 0.08)
            & (np.abs(V[:, 0]) <= 0.24)
            & (~head_rigid_mask)
            & (~arm_core_union)
        )

    leg_y = compute_leg_center_y_for_z(arm, V[:, 2])
    front_tabard_mask = np.zeros(N, dtype=bool)
    tz_min = float(cm.get("front_tabard_z_min", 0.30))
    if cm.get("protect_front_tabard", False):
        tx = float(cm.get("front_tabard_x", 0.145))
        ty_off = float(cm.get("front_tabard_y_offset", -0.035))
        front_tabard_mask = (
            (np.abs(V[:, 0]) <= tx)
            & (V[:, 2] >= tz_min)
            & (V[:, 2] <= hips_z + 0.06)
            & (V[:, 1] <= leg_y + ty_off)
            & (~arm_core_union)
        )
        if cm.get("front_tabard_exclude_knees", True):
            knee_l = (np.abs(V[:, 0] - 0.11) < 0.075) & (np.abs(V[:, 2] - knee_z) < 0.09)
            knee_r = (np.abs(V[:, 0] + 0.11) < 0.075) & (np.abs(V[:, 2] - knee_z) < 0.09)
            front_tabard_mask &= (~knee_l) & (~knee_r)

    back_cloak_mask = np.zeros(N, dtype=bool)
    if cm.get("protect_back_cloak", False):
        bc_x = float(cm.get("back_cloak_x_max", 0.34))
        bc_y_off = float(cm.get("back_cloak_y_offset", 0.045))
        bc_z_min = float(cm.get("back_cloak_z_min", 0.24))
        bc_z_top = shoulder_z + float(cm.get("back_cloak_z_top_offset", -0.08))
        bc_base = (
            (np.abs(V[:, 0]) <= bc_x)
            & (V[:, 2] >= bc_z_min)
            & (V[:, 2] <= bc_z_top)
            & (V[:, 1] >= leg_y + bc_y_off)
        )
        if cm.get("back_cloak_y_min") is not None:
            bc_base &= V[:, 1] >= float(cm["back_cloak_y_min"])
        if cm.get("back_cloak_side_skirt_x_min") is not None:
            sx_min = float(cm["back_cloak_side_skirt_x_min"])
            sy_min = float(cm.get("back_cloak_side_skirt_y_min", -0.14))
            bc_side = (
                (np.abs(V[:, 0]) >= sx_min)
                & (np.abs(V[:, 0]) <= bc_x)
                & (V[:, 2] >= bc_z_min)
                & (V[:, 2] <= hips_z + 0.08)
                & (V[:, 1] >= sy_min)
            )
            bc_base |= bc_side
        back_cloak_mask = bc_base & (~arm_core_union) & (~head_rigid_mask)

    cloth_arm_barrier = back_cloak_mask | back_fixture_mask | pauldron_L_mask | pauldron_R_mask | head_rigid_mask

    # Step 3: Geodesic-Isolated Multi-Bone Weighting (Vectorized + Dijkstra)
    leg_crotch_z = hips_z + 0.02
    left_leg_zone = (V[:, 0] > 0.015) & (V[:, 2] < leg_crotch_z) & (~arm_core_union) & (~back_cloak_mask) & (~front_tabard_mask)
    right_leg_zone = (V[:, 0] < -0.015) & (V[:, 2] < leg_crotch_z) & (~arm_core_union) & (~back_cloak_mask) & (~front_tabard_mask)

    for bi, (bname, h, t, side, is_leg, is_arm, is_hand, is_head, sigma, _) in enumerate(bone_segs):
        if is_hand:
            s_key = "Left" if side > 0 else "Right"
            wr_e, tip_e = hand_ext_by_side[s_key]
            d_seg, _, _ = _seg_closest_points(V, wr_e, tip_e)
        else:
            d_seg, _, _ = _seg_closest_points(V, h, t)
        if is_arm:
            s_key = "Left" if side > 0 else "Right"
            allowed = in_arm_env[s_key] & (~cloth_arm_barrier)
            seeds = np.where(allowed & (d_seg < (0.115 if is_hand else 0.085)))[0]
            if len(seeds) < 10:
                cand_idx = np.where(allowed)[0]
                if len(cand_idx) > 0:
                    order = np.argsort(d_seg[cand_idx])[:25]
                    seeds = cand_idx[order]
            dist_g = np.full(N, 9.0, dtype=np.float64)
            pq = []
            for sv in seeds.tolist():
                dist_g[sv] = float(d_seg[sv])
                heapq.heappush(pq, (dist_g[sv], sv))
            while pq:
                d_u, u_i = heapq.heappop(pq)
                if d_u > dist_g[u_i] or d_u > 0.42:
                    continue
                for v_i, l_e in adj[u_i]:
                    if not allowed[v_i]:
                        continue
                    nd = d_u + l_e
                    if nd < dist_g[v_i]:
                        dist_g[v_i] = nd
                        heapq.heappush(pq, (nd, v_i))
            d_eff = np.where(allowed, 0.55 * d_seg + 0.45 * dist_g, 9.0)
            w_b = np.where(d_eff < 0.50, np.exp(-((d_eff / sigma) ** 2.15)), 0.0)
            W[:, bi] = w_b
        else:
            d_eff = d_seg.copy()
            if is_leg:
                # Strong cross-leg separation below crotch
                wrong_side = (right_leg_zone if side > 0 else left_leg_zone) | arm_core_union | head_rigid_mask
                d_eff = np.where(wrong_side, 9.0, d_eff)
                if "Foot" in bname or "ToeBase" in bname:
                    d_eff = np.where(V[:, 2] > knee_z * 0.85, 9.0, d_eff)
            elif is_head:
                d_eff = np.where(V[:, 2] < neck_z - 0.08, 9.0, d_eff)
            elif "Shoulder" in bname:
                wrong_sh = (V[:, 0] * side < -0.02) | (V[:, 2] < shoulder_z - 0.28) | distal_arm_union | head_rigid_mask
                d_eff = np.where(wrong_sh, 9.0, d_eff)
            else:
                # Spine / Hips / Neck: block distal arms
                d_eff = np.where(distal_arm_union, 9.0, d_eff)
            W[:, bi] = np.where(d_eff < 1.5, np.exp(-((d_eff / sigma) ** 2.10)), 0.0)

    # Ensure every vertex has non-zero fallback weight
    row_s = np.sum(W, axis=1)
    zero_v = row_s < 1e-8
    if np.any(zero_v):
        # Assign to nearest non-arm bone (or nearest arm bone if inside arm_core)
        z_idx = np.where(zero_v)[0]
        for vi in z_idx.tolist():
            best_b, best_d = bidx["mixamorig:Spine1"], 1e9
            for bi, (bname, h, t, side, is_leg, is_arm, is_hand, is_head, sigma, _) in enumerate(bone_segs):
                if is_arm and not arm_env_union[vi]:
                    continue
                if is_leg and arm_core_union[vi]:
                    continue
                ab = t - h
                u_p = np.clip(np.dot(V[vi] - h, ab) / (np.dot(ab, ab) + 1e-10), 0.0, 1.0)
                dd = float(np.linalg.norm(V[vi] - (h + u_p * ab)))
                if dd < best_d:
                    best_d = dd
                    best_b = bi
            W[vi, best_b] = 1.0
    W /= np.maximum(np.sum(W, axis=1, keepdims=True), 1e-8)

    # Step 4: Feathered Surgical Zone Blends
    feather_m = float(cm.get("feather_m", 0.065))
    arm_only_cols = [bidx[bn] for bn in ("mixamorig:LeftArm", "mixamorig:LeftForeArm", "mixamorig:LeftHand",
                                         "mixamorig:RightArm", "mixamorig:RightForeArm", "mixamorig:RightHand") if bn in bidx]
    arm_sh_cols = arm_only_cols + [bidx[bn] for bn in ("mixamorig:LeftShoulder", "mixamorig:RightShoulder") if bn in bidx]
    all_leg_cols = [bidx[bn] for bn in ("mixamorig:LeftUpLeg", "mixamorig:LeftLeg", "mixamorig:LeftFoot", "mixamorig:LeftToeBase",
                                        "mixamorig:RightUpLeg", "mixamorig:RightLeg", "mixamorig:RightFoot", "mixamorig:RightToeBase") if bn in bidx]

    def _blend_uniform(mask, weights_dict, f_m=feather_m, block_out=None, zero_cols=None, zero_thresh=0.90):
        alpha = compute_feathered_alpha(mask, adj, feather_m=f_m, block_outside_mask=block_out)
        tgt = np.zeros(B, dtype=np.float64)
        for bn, wv in weights_dict.items():
            if bn in bidx:
                tgt[bidx[bn]] = wv
        tgt /= max(float(np.sum(tgt)), 1e-8)
        for vi in np.where(alpha > 1e-4)[0].tolist():
            a = float(alpha[vi])
            row = (1.0 - a) * W[vi] + a * tgt
            if zero_cols and a >= zero_thresh:
                row[zero_cols] = 0.0
            rs = float(np.sum(row))
            W[vi] = (row / rs) if rs > 1e-8 else tgt
        return alpha

    alpha_head = np.zeros(N, dtype=np.float64)
    if np.any(head_rigid_mask):
        alpha_head = _blend_uniform(head_rigid_mask, {"mixamorig:Head": 1.0}, f_m=0.045, block_out=arm_core_union, zero_cols=arm_sh_cols, zero_thresh=0.15)
    if np.any(neck_blend_mask):
        alpha_nk = compute_feathered_alpha(neck_blend_mask, adj, feather_m=0.040, block_outside_mask=arm_core_union)
        sp2_c, nk_c, hd_c = bidx["mixamorig:Spine2"], bidx["mixamorig:Neck"], bidx["mixamorig:Head"]
        for vi in np.where(alpha_nk > 1e-4)[0].tolist():
            a = float(alpha_nk[vi])
            u_nk = float(smoothstep(neck_z - 0.040, neck_z + 0.040, V[vi, 2]))
            tgt = np.zeros(B, dtype=np.float64)
            tgt[hd_c] = float(smoothstep(0.35, 1.0, u_nk))
            tgt[sp2_c] = max(0.0, 1.0 - float(smoothstep(0.0, 0.65, u_nk))) * 0.70
            tgt[nk_c] = max(0.0, 1.0 - tgt[hd_c] - tgt[sp2_c])
            tgt /= max(float(np.sum(tgt)), 1e-8)
            row = (1.0 - a) * W[vi] + a * tgt
            if a > 0.05:
                row[arm_sh_cols] = 0.0
            rs = float(np.sum(row))
            W[vi] = (row / rs) if rs > 1e-8 else tgt

    if np.any(back_fixture_mask):
        _blend_uniform(back_fixture_mask, {"mixamorig:Spine2": 1.0}, f_m=feather_m, block_out=head_rigid_mask | arm_core_union, zero_cols=arm_only_cols, zero_thresh=0.50)

    alpha_pld = np.zeros(N, dtype=np.float64)
    pld_f = max(0.075, float(cm.get("pauldron_feather_m", 0.090)))
    if np.any(pauldron_L_mask):
        a_l = _blend_uniform(pauldron_L_mask, {"mixamorig:Spine2": 0.78, "mixamorig:LeftShoulder": 0.22}, f_m=pld_f, block_out=head_rigid_mask, zero_cols=arm_only_cols, zero_thresh=0.92)
        alpha_pld = np.maximum(alpha_pld, a_l)
    if np.any(pauldron_R_mask):
        a_r = _blend_uniform(pauldron_R_mask, {"mixamorig:Spine2": 0.78, "mixamorig:RightShoulder": 0.22}, f_m=pld_f, block_out=head_rigid_mask, zero_cols=arm_only_cols, zero_thresh=0.92)
        alpha_pld = np.maximum(alpha_pld, a_r)

    if np.any(collar_petals_mask):
        _blend_uniform(collar_petals_mask, {"mixamorig:Spine2": 0.82, "mixamorig:Neck": 0.18}, f_m=feather_m, block_out=head_rigid_mask | arm_core_union, zero_cols=arm_sh_cols, zero_thresh=0.80)

    alpha_ft = np.zeros(N, dtype=np.float64)
    if np.any(front_tabard_mask):
        alpha_ft = compute_feathered_alpha(front_tabard_mask, adj, feather_m=feather_m, block_outside_mask=arm_core_union)
        hip_c, lul_c, rul_c = bidx["mixamorig:Hips"], bidx["mixamorig:LeftUpLeg"], bidx["mixamorig:RightUpLeg"]
        for vi in np.where(alpha_ft > 1e-4)[0].tolist():
            a = float(alpha_ft[vi])
            down = float(smoothstep(hips_z + 0.02, tz_min, V[vi, 2]))
            leg_share = 0.22 * (down ** 1.3)
            tgt = np.zeros(B, dtype=np.float64)
            tgt[hip_c] = 1.0 - leg_share
            tgt[lul_c] = 0.5 * leg_share
            tgt[rul_c] = 0.5 * leg_share
            row = (1.0 - a) * W[vi] + a * tgt
            if a >= 0.85:
                row[arm_only_cols] = 0.0
            rs = float(np.sum(row))
            W[vi] = (row / rs) if rs > 1e-8 else tgt

    alpha_bc = np.zeros(N, dtype=np.float64)
    if np.any(back_cloak_mask):
        alpha_bc = compute_feathered_alpha(back_cloak_mask, adj, feather_m=max(0.060, feather_m), block_outside_mask=arm_core_union)
        hip_c, sp0_c, sp1_c, sp2_c = bidx["mixamorig:Hips"], bidx["mixamorig:Spine"], bidx["mixamorig:Spine1"], bidx["mixamorig:Spine2"]
        for vi in np.where(alpha_bc > 1e-4)[0].tolist():
            a = float(alpha_bc[vi])
            z = float(V[vi, 2])
            w_sp2 = float(smoothstep(hips_z + 0.14, hips_z + 0.34, z))
            w_sp1 = float(smoothstep(hips_z + 0.02, hips_z + 0.18, z)) * (1.0 - 0.65 * w_sp2)
            w_sp0 = float(smoothstep(hips_z - 0.12, hips_z + 0.06, z)) * (1.0 - float(smoothstep(hips_z + 0.12, hips_z + 0.26, z)))
            w_hip = max(0.0, 1.0 - float(smoothstep(hips_z - 0.06, hips_z + 0.14, z)))
            st = max(1e-8, w_hip + w_sp0 + w_sp1 + w_sp2)
            tgt = np.zeros(B, dtype=np.float64)
            tgt[hip_c], tgt[sp0_c], tgt[sp1_c], tgt[sp2_c] = w_hip / st, w_sp0 / st, w_sp1 / st, w_sp2 / st
            row = (1.0 - a) * W[vi] + a * tgt
            if a >= 0.90:
                row[arm_only_cols] = 0.0
            if a >= 0.96:
                row[all_leg_cols] = 0.0
            rs = float(np.sum(row))
            W[vi] = (row / rs) if rs > 1e-8 else tgt

    # Foot-sole lock (0% UpLeg/Leg on soles so feet stay flat!)
    z_rel = V[:, 2] - float(V[:, 2].min())
    up_shin_cols = [bidx[bn] for bn in ("mixamorig:LeftUpLeg", "mixamorig:LeftLeg", "mixamorig:RightUpLeg", "mixamorig:RightLeg") if bn in bidx]
    torso_cols = [bidx[bn] for bn in ("mixamorig:Hips", "mixamorig:Spine", "mixamorig:Spine1", "mixamorig:Spine2", "mixamorig:Neck", "mixamorig:Head") if bn in bidx]
    sole_mask = (z_rel <= 0.042) & (~arm_env_union) & (~front_tabard_mask) & (~back_cloak_mask)
    for s, s_cond in (("Left", V[:, 0] >= 0.0), ("Right", V[:, 0] < 0.0)):
        f_col = bidx[f"mixamorig:{s}Foot"]
        ank_z = float((arm.matrix_world @ arm.data.bones[f"mixamorig:{s}Foot"].head_local).z)
        z_top = max(0.068, ank_z - 0.015)
        band = s_cond & (z_rel <= z_top) & (~arm_env_union) & (~front_tabard_mask) & (~back_cloak_mask)
        idx = np.where(band)[0]
        kl = smoothstep(0.042, z_top, z_rel[idx])
        for k_i, vi in enumerate(idx.tolist()):
            row = W[vi].copy()
            row[up_shin_cols] *= float(kl[k_i])
            if z_rel[vi] <= 0.042:
                row[up_shin_cols] = 0.0
                row[arm_sh_cols] = 0.0
                row[torso_cols] = 0.0
            rs = float(np.sum(row))
            if rs > 1e-6:
                W[vi] = row / rs
            else:
                W[vi, :] = 0.0
                W[vi, f_col] = 1.0

    # Barriers for cliff smoother
    torso_core_no_arm = (np.abs(V[:, 0]) < 0.165) & (V[:, 2] < shoulder_z - 0.12) & (~arm_core_union)
    barriers: Dict[str, np.ndarray] = {
        "head_zone": head_rigid_mask | neck_blend_mask,
        "no_arm_zone": (alpha_bc >= 0.92) | (alpha_ft >= 0.92) | (alpha_pld >= 0.92) | torso_core_no_arm | back_fixture_mask,
        "no_arm_sh_zone": np.zeros(N, dtype=bool),
        "no_leg_zone": (alpha_bc >= 0.95) | head_rigid_mask | neck_blend_mask | back_fixture_mask,
        "sole_no_leg_zone": sole_mask,
        "arm_core_union": arm_core_union,
        "left_leg_zone": left_leg_zone,
        "right_leg_zone": right_leg_zone,
        "distal_arm_zone": distal_arm_union & (~cloth_arm_barrier) & (alpha_bc < 0.05),
    }

    # Optional hanging-sleeve veil gradient (Selene Vaelor!)
    if cm.get("wrist_veil_gradient"):
        res_v = wrist_veil_gradient(V, adj, arm, W, bidx, cm["wrist_veil_gradient"])
        veil_m = np.asarray(res_v.pop("_veil_mask", np.zeros(N, dtype=bool)), dtype=bool)
        veil_a = np.asarray(res_v.pop("_veil_alpha", np.zeros(N, dtype=np.float64)), dtype=np.float64)
        veil_prox = compute_feathered_alpha(veil_m, adj, feather_m=0.12)
        veil_prot = veil_m | (veil_a >= 0.02)
        barriers["no_leg_zone"] |= veil_m
        barriers["no_arm_zone"] &= ~veil_prot
        barriers["distal_arm_zone"] &= (veil_prox <= 0.01)

    # Step 5: Distance-Aware Barrier-Respecting Weight-Cliff Smoother
    W, max_jump, edges_gt_05 = smooth_weight_cliffs(
        W, ev, elen, N, bidx, barriers,
        cliff_thresh=0.14, max_grad=4.0, iters=64, factor=0.50,
        freeze_mask=(alpha_head >= 0.98),
    )
    _enforce_weight_barriers(W, bidx, barriers)
    W /= np.maximum(np.sum(W, axis=1, keepdims=True), 1e-8)

    # Top-4 truncation + exact sum == 1.0
    k_top = min(4, B)
    top_idx = np.argpartition(-W, k_top - 1, axis=1)[:, :k_top]
    rows = np.arange(N)[:, None]
    top_w = np.where(W[rows, top_idx] > 0.002, W[rows, top_idx], 0.0)
    tw_s = np.sum(top_w, axis=1, keepdims=True)
    bad = tw_s[:, 0] <= 1e-8
    if np.any(bad):
        best_b = np.argmax(W[bad], axis=1)
        top_idx[bad, 0] = best_b
        top_w[bad, :] = 0.0
        top_w[bad, 0] = 1.0
        tw_s = np.sum(top_w, axis=1, keepdims=True)
    top_w /= np.maximum(tw_s, 1e-8)
    W_fin = np.zeros_like(W)
    W_fin[rows, top_idx] = top_w

    for bi in range(B):
        vg = bone_segs[bi][9]
        vs = np.where(W_fin[:, bi] > 0.002)[0]
        for vi in vs.tolist():
            vg.add([vi], float(W_fin[vi, bi]), "REPLACE")

    lh_c, rh_c = bidx["mixamorig:LeftHand"], bidx["mixamorig:RightHand"]
    wLH = int(np.sum(W_fin[:, lh_c] > 0.05))
    wRH = int(np.sum(W_fin[:, rh_c] > 0.05))
    return {
        "wLH": wLH, "wRH": wRH,
        "max_edge_jump": round(max_jump, 3),
        "edges_gt_05": edges_gt_05,
    }


def bake_twist_free_tpose_v4(
    mesh: bpy.types.Object,
    arm: bpy.types.Object,
    canon_R_w: Dict[str, Matrix],
) -> Dict[str, Any]:
    """
    Bake fitted pose -> EXACT canonical 3x3 world orientations `canon_R_w` (ZERO Holonomy twist!),
    unfold any shoulder crease compressed < 0.80x (capped <= 10 mm), apply pose as Rest Pose,
    re-attach Armature modifier, keep Armature.location == (0,0,0), and ground Zmin == 0.000!
    """
    V_pre = get_world_coords_np(mesh)
    me_pre = mesh.data
    ne_pre = len(me_pre.edges)
    ev_pre = np.empty(ne_pre * 2, dtype=np.int64)
    me_pre.edges.foreach_get("vertices", ev_pre)
    ev_pre = ev_pre.reshape((ne_pre, 2))
    L_pre = np.linalg.norm(V_pre[ev_pre[:, 0]] - V_pre[ev_pre[:, 1]], axis=1) if ne_pre > 0 else np.zeros(0)

    bpy.ops.object.select_all(action="DESELECT")
    arm.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode="POSE")

    mw3_inv = arm.matrix_world.to_3x3().inverted()
    for s in ("Left", "Right"):
        for part in ("Arm", "ForeArm", "Hand"):
            bn = f"mixamorig:{s}{part}"
            pb = arm.pose.bones.get(bn)
            if not pb or bn not in canon_R_w:
                continue
            bpy.context.view_layer.update()
            head = pb.head.copy()
            # Exact target 3x3 orientation in armature space (preserves BOTH direction AND exact palm-down roll!)
            tgt_R_l = (mw3_inv @ canon_R_w[bn]).normalized()
            cur_R_l = pb.matrix.to_3x3().normalized()
            R_delta = (tgt_R_l @ cur_R_l.inverted()).to_4x4()
            pb.matrix = Matrix.Translation(head) @ R_delta @ Matrix.Translation(-head) @ pb.matrix
            bpy.context.view_layer.update()

    bpy.ops.object.mode_set(mode="OBJECT")

    # Apply Armature modifier to mesh
    bpy.ops.object.select_all(action="DESELECT")
    mesh.select_set(True)
    bpy.context.view_layer.objects.active = mesh
    mod = next((m for m in mesh.modifiers if m.type == "ARMATURE"), None)
    if mod:
        bpy.ops.object.modifier_apply(modifier=mod.name)

    # Gentle shoulder-crease relax ONLY on edges compressed < 0.80x (capped <= 10mm)
    relaxed_cnt = 0
    if ne_pre > 0 and len(mesh.data.vertices) == len(V_pre):
        co_t = np.empty(len(mesh.data.vertices) * 3, dtype=np.float64)
        mesh.data.vertices.foreach_get("co", co_t)
        co_t = co_t.reshape((-1, 3))
        co_orig = co_t.copy()
        u_e, v_e = ev_pre[:, 0], ev_pre[:, 1]
        valid = L_pre > 0.0005
        for _ in range(30):
            L_cur = np.linalg.norm(co_t[u_e] - co_t[v_e], axis=1)
            col = valid & (L_cur < 0.80 * L_pre)
            if not np.any(col):
                break
            ci = np.where(col)[0]
            uu, vv = u_e[ci], v_e[ci]
            diff = co_t[vv] - co_t[uu]
            dist = np.linalg.norm(diff, axis=1, keepdims=True)
            pdir = V_pre[vv] - V_pre[uu]
            pdir /= np.maximum(np.linalg.norm(pdir, axis=1, keepdims=True), 1e-8)
            du = np.where(dist > 1e-5, diff / np.maximum(dist, 1e-8), pdir)
            push = 0.45 * np.maximum(0.0, 0.82 * L_pre[ci][:, None] - dist) * du
            disp = np.zeros_like(co_t)
            cnt = np.zeros(len(co_t), dtype=np.float64)
            np.add.at(disp, uu, -push)
            np.add.at(cnt, uu, 1.0)
            np.add.at(disp, vv, +push)
            np.add.at(cnt, vv, 1.0)
            upd = cnt > 0.0
            co_t[upd] += disp[upd] / cnt[upd, None]
            tot_d = co_t - co_orig
            tot_n = np.linalg.norm(tot_d, axis=1, keepdims=True)
            over = tot_n[:, 0] > 0.010
            if np.any(over):
                co_t[over] = co_orig[over] + tot_d[over] * (0.010 / np.maximum(tot_n[over], 1e-8))
        relaxed_cnt = int(np.sum(np.linalg.norm(co_t - co_orig, axis=1) > 1e-6))
        if relaxed_cnt > 0:
            mesh.data.vertices.foreach_set("co", co_t.astype(np.float32).ravel())
            mesh.data.update()

    # Apply Pose as Rest Pose & re-attach Armature modifier
    bpy.ops.object.select_all(action="DESELECT")
    arm.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode="POSE")
    bpy.ops.pose.armature_apply(selected=False)
    bpy.ops.object.mode_set(mode="OBJECT")

    nm = mesh.modifiers.new(name="Armature", type="ARMATURE")
    nm.object = arm
    arm.location = (0.0, 0.0, 0.0)
    ground_mesh_zmin_exact(mesh)
    bpy.context.view_layer.update()

    def _ang(bn: str) -> float:
        b = arm.data.bones[bn]
        d = ((arm.matrix_world @ b.tail_local) - (arm.matrix_world @ b.head_local)).normalized()
        return round(math.degrees(math.atan2(d.z, abs(d.x))), 2)

    return {
        "LA": _ang("mixamorig:LeftArm"),
        "LFA": _ang("mixamorig:LeftForeArm"),
        "RA": _ang("mixamorig:RightArm"),
        "RFA": _ang("mixamorig:RightForeArm"),
        "relaxed_crease_verts": relaxed_cnt,
    }


def run_group_a_character(stem: str, prof: Dict[str, Any]) -> Dict[str, Any]:
    src_blend = os.path.join(REPO_ROOT, prof["source_blend"])
    out_fbx = os.path.join(REPO_ROOT, prof["out_fbx"])
    print(f"\n========== [GROUP A] {stem} ==========")
    bpy.ops.wm.open_mainfile(filepath=src_blend)

    # Remove old armature/cameras/lights; keep pristine sculpted mesh!
    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    if not meshes:
        raise RuntimeError(f"No mesh found in {src_blend}")
    mesh = max(meshes, key=lambda o: len(o.data.vertices))
    for o in list(bpy.data.objects):
        if o != mesh:
            bpy.data.objects.remove(o, do_unlink=True)
    for mod in list(mesh.modifiers):
        mesh.modifiers.remove(mod)
    mesh.parent = None
    mesh.name = f"{stem}_Mesh"

    # Preserve exact Unity material slot name `Mat_<stem>`
    if mesh.data.materials:
        mesh.data.materials[0].name = prof["mat_name"]

    # Unbiased recentering + tiny micro-debris cleanup (never touches real parts!)
    cx, cy, zmin = recenter_unbiased_ankle_head(mesh)
    removed_debris = clean_micro_floating_islands(mesh, max_island_verts=30)

    # Fit exact anatomical Mixamo armature (NO -14% shrink bug!)
    arm, canon_R_w, fit_info = import_and_fit_armature_v4(mesh, prof)

    # Parent mesh to armature
    bpy.ops.object.select_all(action="DESELECT")
    mesh.select_set(True)
    arm.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.parent_set(type="ARMATURE_NAME")

    # Build AAA isolated skinning
    skin_info = build_anatomical_skinning_v4(mesh, arm, prof)

    # Twist-free T-Pose bake
    bake_info = bake_twist_free_tpose_v4(mesh, arm, canon_R_w)

    # 100% smooth normals (0 sharp edges)
    sharp = enforce_aaa_smooth_normals(mesh)

    # Export FBX & verify .meta (NEVER overwrite source_blend!)
    export_unity_fbx(out_fbx)
    ensure_clean_meta(out_fbx)

    V_fin = get_world_coords_np(mesh)
    sh_z = float((arm.matrix_world @ arm.data.bones["mixamorig:LeftArm"].head_local).z)
    hip_z = float((arm.matrix_world @ arm.data.bones["mixamorig:Hips"].head_local).z)
    lh = arm.data.bones["mixamorig:LeftHand"]
    amw3 = arm.matrix_world.to_3x3().normalized()
    palm_z = float((amw3 @ (lh.matrix_local.to_3x3() @ Vector((0, 0, 1)))).z)

    rep = {
        "stem": stem,
        "verts": len(mesh.data.vertices),
        "tris": len(mesh.data.polygons),
        "removed_debris": removed_debris,
        "sharp": sharp,
        "Zmin": round(float(V_fin[:, 2].min()), 4),
        "Zmax": round(float(V_fin[:, 2].max()), 3),
        "BoneShZ": round(sh_z, 3),
        "BoneHipZ": round(hip_z, 3),
        "PalmZ": round(palm_z, 3),
        "fit": fit_info,
        "skin": skin_info,
        "bake": bake_info,
    }
    print(f"  [OK] {stem}: Z=[{rep['Zmin']},{rep['Zmax']}] ShZ={sh_z:.3f} HipZ={hip_z:.3f} PalmZ={palm_z:+.3f} "
          f"LA={bake_info['LA']:+.1f}d RA={bake_info['RA']:+.1f}d wLH={skin_info['wLH']} wRH={skin_info['wRH']} sharp={sharp}")
    return rep


# ==============================================================================
# GROUP B — HERO_FEMALE_BASE (GENTLE T-POSE LEVELING PRESERVING ALL 30 FINGERS!)
# ==============================================================================
def run_hero_female_leveling(target_elev_deg: float = -1.0) -> Dict[str, Any]:
    """
    Level Hero_Female_Base (Princesa Aelira) arms & forearms from (-10.3°, -6.9°, yaw +15.5°)
    to clean symmetrical horizontal collinear T-Pose (-1.0°, yaw 0.0°), preserving 100% of her
    78 bones, all 30 finger bones + vertex weights, sculpted bracelets, and Mat_Hero_Female_V2!
    """
    fbx_path = os.path.join(REPO_ROOT, "Game/Assets/Resources/Models/Characters/Hero_Female_Base.fbx")
    backup_src = os.path.join(BACKUP_DIR, "Hero_Female_Base.fbx")
    src_path = backup_src if os.path.exists(backup_src) else fbx_path
    print(f"\n========== [GROUP B] Hero_Female_Base (Target elev={target_elev_deg:+.1f}d, src={'backup' if src_path == backup_src else 'live'}) ==========")
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=src_path)
    arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
    mesh = next(o for o in bpy.data.objects if o.type == "MESH")

    bpy.ops.object.select_all(action="DESELECT")
    arm.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode="POSE")

    mw3_inv = arm.matrix_world.to_3x3().inverted()
    for s, sign in (("Left", 1.0), ("Right", -1.0)):
        tgt_dir_w = Vector((
            sign * math.cos(math.radians(target_elev_deg)),
            0.0,
            math.sin(math.radians(target_elev_deg)),
        )).normalized()
        tgt_dir_l = (mw3_inv @ tgt_dir_w).normalized()
        for part in ("Arm", "ForeArm", "Hand"):
            pb = arm.pose.bones[f"mixamorig:{s}{part}"]
            bpy.context.view_layer.update()
            head = pb.head.copy()
            cur_dir = (pb.tail - pb.head).normalized()
            R = cur_dir.rotation_difference(tgt_dir_l).to_matrix().to_4x4()
            pb.matrix = Matrix.Translation(head) @ R @ Matrix.Translation(-head) @ pb.matrix
            bpy.context.view_layer.update()

    bpy.ops.object.mode_set(mode="OBJECT")

    # Apply Armature -> Apply Pose as Rest Pose -> Re-add Armature
    bpy.ops.object.select_all(action="DESELECT")
    mesh.select_set(True)
    bpy.context.view_layer.objects.active = mesh
    mod = next(m for m in mesh.modifiers if m.type == "ARMATURE")
    bpy.ops.object.modifier_apply(modifier=mod.name)

    bpy.ops.object.select_all(action="DESELECT")
    arm.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode="POSE")
    bpy.ops.pose.armature_apply(selected=False)
    bpy.ops.object.mode_set(mode="OBJECT")

    nm = mesh.modifiers.new(name="Armature", type="ARMATURE")
    nm.object = arm
    arm.location = (0.0, 0.0, 0.0)
    ground_mesh_zmin_exact(mesh)
    sharp = enforce_aaa_smooth_normals(mesh)

    # Enforce top-4 bone limit per vertex + normalize (0 over-4 vertices while keeping all 30 finger groups!)
    W_hf, names_hf, _ = _read_dense_weights(mesh)
    _write_dense_weights(mesh, W_hf, names_hf)

    # Verify all 30 finger bones still have vertex weights!
    f_nonzero = 0
    for vg in mesh.vertex_groups:
        if any(k in vg.name for k in ("Thumb", "Index", "Middle", "Ring", "Pinky")):
            cnt = sum(1 for v in mesh.data.vertices if any(g.group == vg.index and g.weight > 0.01 for g in v.groups))
            if cnt > 0:
                f_nonzero += 1
    if f_nonzero != 30:
        raise RuntimeError(f"Hero_Female_Base lost finger weights! Expected 30, got {f_nonzero}")

    export_unity_fbx(fbx_path)
    ensure_clean_meta(fbx_path)

    la_b = arm.data.bones["mixamorig:LeftArm"]
    ld = ((arm.matrix_world @ la_b.tail_local) - (arm.matrix_world @ la_b.head_local)).normalized()
    la_deg = round(math.degrees(math.atan2(ld.z, abs(ld.x))), 2)
    print(f"  [OK] Hero_Female_Base: LA={la_deg:+.1f}d, finger_vgs={f_nonzero}/30, sharp={sharp}")
    return {"stem": "Hero_Female_Base", "LA": la_deg, "finger_vgs": f_nonzero, "sharp": sharp}


# ==============================================================================
# GROUP C — SURGICAL UPGRADES FOR 4 ARCANA CLASSES (01, 02, 06, 14)
# ==============================================================================
BACKUP_DIR = "/home/antigravity/.gemini/jetski/brain/v1/default/jetski_remote_agents_3p_devbox/983b108c-e908-451b-a069-fa2ba65ec636/scratch/unique_chars_backup"


def _read_dense_weights(mesh: bpy.types.Object) -> Tuple[np.ndarray, List[str], Dict[str, int]]:
    N = len(mesh.data.vertices)
    names = [vg.name for vg in mesh.vertex_groups]
    bidx = {n: i for i, n in enumerate(names)}
    W = np.zeros((N, len(names)), dtype=np.float64)
    for v in mesh.data.vertices:
        for g in v.groups:
            if g.weight > 1e-6:
                W[v.index, g.group] = g.weight
    return W, names, bidx


def _write_dense_weights(mesh: bpy.types.Object, W: np.ndarray, names: List[str]) -> None:
    N, B = W.shape
    k_top = min(4, B)
    top_idx = np.argpartition(-W, k_top - 1, axis=1)[:, :k_top]
    rows = np.arange(N)[:, None]
    top_w = np.where(W[rows, top_idx] > 0.002, W[rows, top_idx], 0.0)
    tw_s = np.sum(top_w, axis=1, keepdims=True)
    bad = tw_s[:, 0] <= 1e-8
    if np.any(bad):
        best_b = np.argmax(W[bad], axis=1)
        top_idx[bad, 0] = best_b
        top_w[bad, :] = 0.0
        top_w[bad, 0] = 1.0
        tw_s = np.sum(top_w, axis=1, keepdims=True)
    top_w /= np.maximum(tw_s, 1e-8)
    W_fin = np.zeros_like(W)
    W_fin[rows, top_idx] = top_w

    for vg in list(mesh.vertex_groups):
        mesh.vertex_groups.remove(vg)
    for bi, bn in enumerate(names):
        vg = mesh.vertex_groups.new(name=bn)
        vs = np.where(W_fin[:, bi] > 0.002)[0]
        for vi in vs.tolist():
            vg.add([vi], float(W_fin[vi, bi]), "REPLACE")


def _level_and_pronate_arms_in_place(
    mesh: bpy.types.Object,
    arm: bpy.types.Object,
    target_elev_deg: float = 0.0,
    pronation_deg: Tuple[float, float, float] = (0.0, 0.0, 0.0),
) -> float:
    """
    Gently level already-clean T-pose arms & optionally pronate the hand/forearm MESH
    while strictly preserving exact canonical Mixamo bone roll (`PalmZ = -1.000`, +Z = world -Z)!
    """
    bpy.ops.object.select_all(action="DESELECT")
    arm.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode="POSE")

    mw3_inv = arm.matrix_world.to_3x3().inverted()
    # Step 1: Pose arms WITH pronation roll to deform the MESH cleanly into palms-down horizontal T-Pose
    for s, sign in (("Left", 1.0), ("Right", -1.0)):
        tgt_dir_w = Vector((
            sign * math.cos(math.radians(target_elev_deg)),
            0.0,
            math.sin(math.radians(target_elev_deg)),
        )).normalized()
        tgt_dir_l = (mw3_inv @ tgt_dir_w).normalized()
        for part, p_deg in zip(("Arm", "ForeArm", "Hand"), pronation_deg):
            pb = arm.pose.bones[f"mixamorig:{s}{part}"]
            bpy.context.view_layer.update()
            head = pb.head.copy()
            cur_dir = (pb.tail - pb.head).normalized()
            R = cur_dir.rotation_difference(tgt_dir_l).to_matrix()
            if abs(p_deg) > 0.5:
                R_roll = Matrix.Rotation(math.radians(sign * p_deg), 3, tgt_dir_l)
                R = R_roll @ R
            pb.matrix = Matrix.Translation(head) @ R.to_4x4() @ Matrix.Translation(-head) @ pb.matrix
            bpy.context.view_layer.update()

    bpy.ops.object.mode_set(mode="OBJECT")

    # Apply Armature modifier (bakes leveled + pronated MESH!)
    bpy.ops.object.select_all(action="DESELECT")
    mesh.select_set(True)
    bpy.context.view_layer.objects.active = mesh
    mod = next(m for m in mesh.modifiers if m.type == "ARMATURE")
    bpy.ops.object.modifier_apply(modifier=mod.name)

    # Step 2: Reset Pose Mode to UN-ROLLED canonical horizontal orientation (`PalmZ = -1.000`!) before armature_apply!
    bpy.ops.object.select_all(action="DESELECT")
    arm.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode="POSE")
    for pb in arm.pose.bones:
        pb.rotation_quaternion = (1, 0, 0, 0)
        pb.rotation_euler = (0, 0, 0)
        pb.location = (0, 0, 0)
        pb.scale = (1, 1, 1)
    bpy.context.view_layer.update()
    for s, sign in (("Left", 1.0), ("Right", -1.0)):
        tgt_dir_w = Vector((
            sign * math.cos(math.radians(target_elev_deg)),
            0.0,
            math.sin(math.radians(target_elev_deg)),
        )).normalized()
        R_w = build_canonical_bone_rot_world(tgt_dir_w, z_hint_w=Vector((0.0, 0.0, -1.0)))
        R_l = (mw3_inv @ R_w).normalized()
        for part in ("Arm", "ForeArm", "Hand"):
            pb = arm.pose.bones[f"mixamorig:{s}{part}"]
            bpy.context.view_layer.update()
            head = pb.head.copy()
            cur_R = pb.matrix.to_3x3().normalized()
            R_delta = (R_l @ cur_R.inverted()).to_4x4()
            pb.matrix = Matrix.Translation(head) @ R_delta @ Matrix.Translation(-head) @ pb.matrix
            bpy.context.view_layer.update()
    bpy.ops.pose.armature_apply(selected=False)
    bpy.ops.object.mode_set(mode="OBJECT")

    nm = mesh.modifiers.new(name="Armature", type="ARMATURE")
    nm.object = arm
    arm.location = (0.0, 0.0, 0.0)
    ground_mesh_zmin_exact(mesh)

    b = arm.data.bones["mixamorig:LeftArm"]
    d = ((arm.matrix_world @ b.tail_local) - (arm.matrix_world @ b.head_local)).normalized()
    return round(math.degrees(math.atan2(d.z, abs(d.x))), 2)


def run_group_c_class(stem: str) -> Dict[str, Any]:
    fbx_path = os.path.join(REPO_ROOT, f"Game/Assets/Resources/Models/Characters/Classes/{stem}.fbx")
    backup_src = os.path.join(BACKUP_DIR, "Classes", f"{stem}.fbx")
    src_path = backup_src if os.path.exists(backup_src) else fbx_path
    print(f"\n========== [GROUP C] {stem} (src={'backup' if src_path == backup_src else 'live'}) ==========")
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=src_path)
    arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
    mesh = next(o for o in bpy.data.objects if o.type == "MESH")
    V = get_world_coords_np(mesh)
    N = len(V)

    me = mesh.data
    ne = len(me.edges)
    ev = np.empty(ne * 2, dtype=np.int64)
    me.edges.foreach_get("vertices", ev)
    ev = ev.reshape((ne, 2))
    elen = np.linalg.norm(V[ev[:, 0]] - V[ev[:, 1]], axis=1)
    adj: List[List[Tuple[int, float]]] = [[] for _ in range(N)]
    for (a_i, b_i), l in zip(ev.tolist(), elen.tolist()):
        adj[a_i].append((b_i, l))
        adj[b_i].append((a_i, l))

    W, names, bidx = _read_dense_weights(mesh)
    modified_weights = False

    if stem == "Class_06_Sintetizador":
        # Original arcana_pipeline weights already keep his cohesive blue synth arches 91% on Spine2/Spine1/Shoulder!
        # Preserve them intact (no Y-plane split) and gently level arms from -4.0° -> -2.0° for clean hip clearance!
        la_deg = _level_and_pronate_arms_in_place(mesh, arm, target_elev_deg=-2.0, pronation_deg=(0.0, 0.0, 0.0))

    elif stem == "Class_14_OraculoQuantico":
        sp2_c = bidx["mixamorig:Spine2"]
        for s, sign in (("Left", 1.0), ("Right", -1.0)):
            sh = np.array(arm.matrix_world @ arm.data.bones[f"mixamorig:{s}Arm"].head_local, dtype=np.float64)
            el = np.array(arm.matrix_world @ arm.data.bones[f"mixamorig:{s}ForeArm"].head_local, dtype=np.float64)
            d_arm, P_arm, u_arm = _seg_closest_points(V, sh, el)
            sh_c = bidx[f"mixamorig:{s}Shoulder"]
            arm_c = bidx[f"mixamorig:{s}Arm"]
            fa_c = bidx[f"mixamorig:{s}ForeArm"]
            delt = (
                (sign * V[:, 0] > abs(sh[0]) - 0.025)
                & (sign * V[:, 0] < abs(el[0]) + 0.04)
                & (d_arm < 0.105)
                & (V[:, 2] < sh[2] + 0.095)
                & (V[:, 2] > sh[2] - 0.12)
                & (V[:, 1] < 0.095)
            )
            for vi in np.where(delt)[0].tolist():
                ux = float(smoothstep(abs(sh[0]) - 0.02, abs(sh[0]) + 0.085, sign * V[vi, 0]))
                ufe = float(smoothstep(0.65, 1.0, float(u_arm[vi])))
                tgt = np.zeros(len(names), dtype=np.float64)
                tgt[sp2_c] = (1.0 - ux) * 0.40
                tgt[sh_c] = (1.0 - ux) * 0.60
                tgt[arm_c] = ux * (1.0 - 0.45 * ufe)
                tgt[fa_c] = ux * (0.45 * ufe)
                tgt /= max(float(np.sum(tgt)), 1e-8)
                W[vi] = 0.20 * W[vi] + 0.80 * tgt
                W[vi] /= max(float(np.sum(W[vi])), 1e-8)
            print(f"  [Class_14] Restored smooth deltoid weights on {int(delt.sum())} {s} upper-arm verts")
        W, _, _ = smooth_weight_cliffs(W, ev, elen, N, bidx, {}, cliff_thresh=0.14, max_grad=4.0, iters=32, factor=0.45)
        modified_weights = True

    if modified_weights:
        _write_dense_weights(mesh, W, names)

    if stem == "Class_14_OraculoQuantico":
        la_deg = _level_and_pronate_arms_in_place(mesh, arm, target_elev_deg=0.0, pronation_deg=(5.0, 20.0, 15.0))
    elif stem == "Class_01_BioAlquimista":
        # Clean 0.0° horizontal level with ZERO pronation so her sculpted forearm blades stay sleek!
        la_deg = _level_and_pronate_arms_in_place(mesh, arm, target_elev_deg=0.0, pronation_deg=(0.0, 0.0, 0.0))
    elif stem == "Class_02_Luminar":
        la_deg = _level_and_pronate_arms_in_place(mesh, arm, target_elev_deg=0.0, pronation_deg=(5.0, 20.0, 15.0))

    sharp = enforce_aaa_smooth_normals(mesh)
    export_unity_fbx(fbx_path)
    ensure_clean_meta(fbx_path)
    print(f"  [OK] {stem}: LA={la_deg:+.1f}d sharp={sharp}")
    return {"stem": stem, "LA": la_deg, "sharp": sharp}


def run_group_d_smooth_only(stem: str) -> Dict[str, Any]:
    """Clear stray sharp edges on already-clean classes without touching rig or weights."""
    fbx_path = os.path.join(REPO_ROOT, f"Game/Assets/Resources/Models/Characters/Classes/{stem}.fbx")
    print(f"\n========== [GROUP D SMOOTH] {stem} ==========")
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=fbx_path)
    mesh = next(o for o in bpy.data.objects if o.type == "MESH")
    sharp = enforce_aaa_smooth_normals(mesh)
    export_unity_fbx(fbx_path)
    ensure_clean_meta(fbx_path)
    print(f"  [OK] {stem}: sharp={sharp}")
    return {"stem": stem, "sharp": sharp}


def main() -> None:
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    ap = argparse.ArgumentParser()
    ap.add_argument("--only", nargs="*", default=None, help="Run only specific character stems")
    args = ap.parse_args(argv)
    only_set = set(args.only) if args.only else None

    results = []
    # Group A: 10 Legendaries + Class_08_Cibermonge
    for stem, prof in GROUP_A_PROFILES.items():
        if only_set and stem not in only_set:
            continue
        results.append(run_group_a_character(stem, prof))

    # Group B: Hero_Female_Base
    if not only_set or "Hero_Female_Base" in only_set:
        results.append(run_hero_female_leveling(target_elev_deg=-1.0))

    # Group C: 4 Flagged Arcana Classes
    for stem in ("Class_01_BioAlquimista", "Class_02_Luminar", "Class_06_Sintetizador", "Class_14_OraculoQuantico"):
        if only_set and stem not in only_set:
            continue
        results.append(run_group_c_class(stem))

    # Group D: Clear 3–6 stray sharp edges on Class_00, Class_13, Class_18
    for stem in ("Class_00_Sucateiro", "Class_13_CavaleiroVazio", "Class_18_EspectroFase"):
        if only_set and stem not in only_set:
            continue
        results.append(run_group_d_smooth_only(stem))

    print("\n================ AAA V4 SUMMARY ================")
    for r in results:
        print(" ", r)


if __name__ == "__main__":
    main()
