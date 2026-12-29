#!/usr/bin/env python3
"""
Planet Discover — AAA Overhaul of All 23 Unique Playable Class Idles (Blender 4.0.2)

Re-authors all 23 Idle_Authored_<classId>.fbx clips (22 Arcana Classes + arconte_eter)
with Champion-Select grade anatomy, exact analytical 2-bone IK, automatic orthonormal hand
frames, natural sculpted fingers, organic multi-harmonic breathing waves, exact F1 == F204
loop seams (<= 1e-5 deg), 0.000mm foot slide grounded at Z=0.000m (Unity Y=0.000m),
and zero waving/surrender/T-pose/broken-elbow silhouettes.

Preserves all existing .fbx.meta files (GUIDs, firstFrame: 1, lastFrame: 204, loopTime: 1,
heightFromFeet: 0) strictly untouched.

Usage:
  blender --background --python Game/BlenderSource/Scripts/overhaul_23_class_idles_aaa.py -- \
      --build --render /path/to/class_idles_23_after_qa.png \
      --audit-json /path/to/class_idles_audit.json
"""

import argparse
import json
import math
import os
import sys
import tempfile

import bpy
from mathutils import Matrix, Quaternion, Vector

REPO_ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", ".."))
ANIM_DIR = os.path.join(REPO_ROOT, "Game", "Assets", "Resources", "Animations", "Hero")
MESH_DIR = os.path.join(REPO_ROOT, "Game", "Assets", "Resources", "Models", "Characters", "Classes")
TEX_DIR = os.path.join(MESH_DIR, "Textures")

FRAME_START = 1
FRAME_END = 204
FPS = 30

# Canonical 23 playable classes mapped to their actual visual mesh for clearance + QA rendering.
CLASSES = [
    ("00", "sucateiro", "Sucateiro", "Class_00_Sucateiro.fbx"),
    ("01", "bio_alquimista", "Bio-Alquimista", "Class_01_BioAlquimista.fbx"),
    ("02", "luminar", "Luminar", "Class_02_Luminar.fbx"),
    ("03", "terraformador", "Terraformador", "Class_03_Terraformador.fbx"),
    ("04", "vanguarda", "Vanguarda", "Class_04_Vanguarda.fbx"),
    ("05", "emissario", "Emissário", "Class_05_Emissario.fbx"),
    ("06", "sintetizador", "Sintetizador", "Class_06_Sintetizador.fbx"),
    ("07", "lancador_orbital", "Lançador Orbital", "Class_07_LancadorOrbital.fbx"),
    ("08", "cibermonge", "Cibermonge", "Class_08_Cibermonge.fbx"),
    ("09", "psionico", "Psiônico", "Class_09_Psionico.fbx"),
    ("10", "cronomante_estelar", "Cronomante", "Class_10_CronomanteEstelar.fbx"),
    ("11", "ronin_cristal", "Ronin Cristal", "Class_11_RoninCristal.fbx"),
    ("12", "saqueador", "Saqueador", "Class_12_Saqueador.fbx"),
    ("13", "cavaleiro_vazio", "Cav. do Vazio", "Class_13_CavaleiroVazio.fbx"),
    ("14", "oraculo_quantico", "Oráculo Quânt.", "Class_14_OraculoQuantico.fbx"),
    ("15", "arcanista_plasma", "Arc. Plasma", "Class_15_ArcanistaPlasma.fbx"),
    ("16", "atirador_fotons", "Atir. Fótons", "Class_16_AtiradorFotons.fbx"),
    ("17", "tecela_neon", "Tecelã Neon", "Class_17_TecelaNeon.fbx"),
    ("18", "espectro_fase", "Espectro Fase", "Class_18_EspectroFase.fbx"),
    ("19", "invocador_cosmico", "Invocador", "Class_19_InvocadorCosmico.fbx"),
    ("20", "holografico", "Holográfico", "Class_20_Holografico.fbx"),
    ("21", "nucleo_primordial", "Núcleo Prim.", "Class_21_NucleoPrimordial.fbx"),
    ("22", "arconte_eter", "Arconte Éter", "Class_21_NucleoPrimordial.fbx"),
]

# Reference height of the design coordinate table (Class_00 Sucateiro hipsZ ~ 0.845, scale 0.0086).
REF_SCALE = 0.0086


# ---------------------------------------------------------------------------
# Hand finger styles: (index, middle, ring, pinky, thumb_curl, thumb_splay)
# Each finger tuple is (proximal, intermediate, distal) curl in degrees.
# ---------------------------------------------------------------------------
FINGER_STYLES = {
    "relaxed": {
        "Index": (14.0, 20.0, 12.0),
        "Middle": (22.0, 26.0, 16.0),
        "Ring": (28.0, 32.0, 20.0),
        "Pinky": (34.0, 34.0, 22.0),
        "Thumb": (14.0, 16.0, 10.0),
        "splay": 2.5,
    },
    "poised_open": {
        "Index": (8.0, 12.0, 6.0),
        "Middle": (14.0, 16.0, 9.0),
        "Ring": (20.0, 22.0, 12.0),
        "Pinky": (26.0, 24.0, 14.0),
        "Thumb": (10.0, 12.0, 8.0),
        "splay": 4.5,
    },
    "soft_fist": {
        "Index": (62.0, 74.0, 52.0),
        "Middle": (68.0, 78.0, 56.0),
        "Ring": (72.0, 82.0, 58.0),
        "Pinky": (74.0, 82.0, 60.0),
        "Thumb": (28.0, 42.0, 22.0),
        "splay": 0.5,
    },
    "claw_ready": {
        "Index": (28.0, 36.0, 24.0),
        "Middle": (34.0, 42.0, 28.0),
        "Ring": (40.0, 46.0, 30.0),
        "Pinky": (44.0, 48.0, 32.0),
        "Thumb": (18.0, 24.0, 16.0),
        "splay": 5.5,
    },
    "channel": {
        "Index": (10.0, 14.0, 8.0),
        "Middle": (18.0, 22.0, 14.0),
        "Ring": (28.0, 32.0, 18.0),
        "Pinky": (35.0, 34.0, 20.0),
        "Thumb": (12.0, 14.0, 8.0),
        "splay": 5.0,
    },
    "crossed": {
        "Index": (12.0, 14.0, 8.0),
        "Middle": (14.0, 16.0, 10.0),
        "Ring": (16.0, 18.0, 10.0),
        "Pinky": (18.0, 18.0, 12.0),
        "Thumb": (10.0, 10.0, 6.0),
        "splay": 1.0,
    },
}


# ---------------------------------------------------------------------------
# All 23 Champion-Select Pose Specs (Blender Z-up, Front = -Y, Left = +X, Right = -X)
# Arms are authored directly in anatomical angles relative to each class's real shoulder
# and segment lengths so EVERY class obeys strict human anatomy across all 204 frames:
#   - ua_pitch: forward pitch deg in [-6..+19] (+ swings forward -Y, - slightly back +Y)
#   - ua_splay: outward flare deg in [11..22.5] (clear of torso/robes/ribbons, zero cross-body!)
#   - elbow_deg: flexion deg in [12..25] (zero 40-96 deg T-Rex elbows!)
#   - pole: backward-and-slightly-outward elbow pole ((+-0.35..0.48, 0.86..0.92, -0.15))
#   - palm_twist_deg: signed pronation/supination vs neutral inward-thigh palm
#                     (+ supinates palm gently open forward, - turns slightly back).
#                     65% transfers to ForeArm (<= +-35 deg), <= 15 deg remains on Hand!
#   - wrist_pitch_deg: subtle flexion(+) / extension(-) along palm axis (total bend <= 11.5 deg)
#   - wrist_yaw_deg: subtle radial(+) / ulnar(-) deviation (total bend <= 11.5 deg)
#   - anim_amp: (pitch_amp, splay_amp, elbow_amp, twist_amp) organic breathing wave deg
#   - style: finger style key
# ---------------------------------------------------------------------------
POSE_SPECS = {
    "sucateiro": {
        "yaw": 12.0,
        "hip_pos": (0.010, 0.000, 0.832),
        "hip_tilt": (0.0, 2.8, 0.0),
        "spine_deg": (-2.5, -2.2, -5.0),
        "neck_deg": (1.0, 0.5, -3.5),
        "head_deg": (-1.5, -1.0, -5.0),
        "l_foot": (0.145, -0.025, 11.0),
        "r_foot": (-0.125, 0.045, -9.0),
        "l_clav": (-3.5, 1.5),
        "r_clav": (-3.0, -1.0),
        "l_arm": {
            "ua_pitch": 4.0,
            "ua_splay": 14.5,
            "elbow_deg": 15.0,
            "pole": (0.38, 0.91, -0.15),
            "palm_twist_deg": 6.0,
            "wrist_pitch_deg": 2.0,
            "wrist_yaw_deg": 0.0,
            "anim_amp": (1.2, 0.8, 1.4, 2.0),
            "style": "relaxed",
        },
        "r_arm": {
            "ua_pitch": 11.5,
            "ua_splay": 16.5,
            "elbow_deg": 22.5,
            "pole": (-0.42, 0.89, -0.15),
            "palm_twist_deg": -8.0,
            "wrist_pitch_deg": 3.0,
            "wrist_yaw_deg": -1.5,
            "anim_amp": (1.0, 0.9, 1.6, 2.5),
            "style": "soft_fist",
        },
        "breath": (1.8, 0.006, 0.009, 4.5, 1.8, 1),
    },
    "bio_alquimista": {
        "yaw": -11.0,
        "hip_pos": (-0.008, 0.000, 0.822),
        "hip_tilt": (0.0, -2.5, 0.0),
        "spine_deg": (-3.0, 2.0, 5.0),
        "neck_deg": (1.5, -0.5, 3.0),
        "head_deg": (1.5, 1.5, 3.5),
        "l_foot": (0.115, 0.030, 9.0),
        "r_foot": (-0.115, -0.025, -10.0),
        "l_clav": (-3.5, 1.0),
        "r_clav": (-2.5, 2.5),
        "l_arm": {
            "ua_pitch": 2.0,
            "ua_splay": 13.5,
            "elbow_deg": 13.5,
            "pole": (0.36, 0.92, -0.15),
            "palm_twist_deg": 10.0,
            "wrist_pitch_deg": 1.5,
            "wrist_yaw_deg": 0.0,
            "anim_amp": (1.1, 0.8, 1.2, 2.0),
            "style": "poised_open",
        },
        "r_arm": {
            "ua_pitch": 16.5,
            "ua_splay": 16.0,
            "elbow_deg": 23.5,
            "pole": (-0.42, 0.89, -0.15),
            "palm_twist_deg": 32.0,
            "wrist_pitch_deg": 4.0,
            "wrist_yaw_deg": 1.5,
            "anim_amp": (1.4, 0.8, 1.8, 3.0),
            "style": "channel",
        },
        "breath": (1.9, 0.005, 0.008, 3.5, 1.8, 1),
    },
    "luminar": {
        "yaw": 0.0,
        "hip_pos": (0.000, 0.000, 0.824),
        "hip_tilt": (0.0, 0.0, 0.0),
        "spine_deg": (-3.8, 0.0, 0.0),
        "neck_deg": (-1.0, 0.0, 0.0),
        "head_deg": (-2.5, 0.0, 0.0),
        "l_foot": (0.100, -0.015, 8.0),
        "r_foot": (-0.100, 0.015, -8.0),
        "l_clav": (-3.8, 1.5),
        "r_clav": (-3.8, 1.5),
        "l_arm": {
            "ua_pitch": 10.5,
            "ua_splay": 15.5,
            "elbow_deg": 16.5,
            "pole": (0.40, 0.90, -0.15),
            "palm_twist_deg": 28.0,
            "wrist_pitch_deg": 3.5,
            "wrist_yaw_deg": 1.0,
            "anim_amp": (1.2, 1.0, 1.5, 2.5),
            "style": "poised_open",
        },
        "r_arm": {
            "ua_pitch": 10.5,
            "ua_splay": 15.5,
            "elbow_deg": 16.5,
            "pole": (-0.40, 0.90, -0.15),
            "palm_twist_deg": 28.0,
            "wrist_pitch_deg": 3.5,
            "wrist_yaw_deg": 1.0,
            "anim_amp": (1.2, 1.0, 1.5, 2.5),
            "style": "poised_open",
        },
        "breath": (2.1, 0.006, 0.004, 2.5, 1.5, 1),
    },
    "terraformador": {
        "yaw": -6.0,
        "hip_pos": (0.000, 0.000, 0.822),
        "hip_tilt": (0.0, 0.0, 0.0),
        "spine_deg": (-3.5, 0.0, 3.0),
        "neck_deg": (-1.0, 0.0, 2.0),
        "head_deg": (-2.0, 0.0, 2.5),
        "l_foot": (0.185, -0.015, 12.0),
        "r_foot": (-0.180, 0.025, -12.0),
        "l_clav": (-3.0, 1.5),
        "r_clav": (-3.0, 1.5),
        "l_arm": {
            "ua_pitch": 7.5,
            "ua_splay": 18.5,
            "elbow_deg": 20.5,
            "pole": (0.44, 0.88, -0.15),
            "palm_twist_deg": -10.0,
            "wrist_pitch_deg": 3.0,
            "wrist_yaw_deg": -1.0,
            "anim_amp": (1.0, 0.8, 1.4, 2.0),
            "style": "soft_fist",
        },
        "r_arm": {
            "ua_pitch": 12.0,
            "ua_splay": 17.5,
            "elbow_deg": 18.0,
            "pole": (-0.44, 0.88, -0.15),
            "palm_twist_deg": -6.0,
            "wrist_pitch_deg": 2.5,
            "wrist_yaw_deg": -1.0,
            "anim_amp": (1.0, 0.8, 1.4, 2.0),
            "style": "soft_fist",
        },
        "breath": (1.9, 0.005, 0.005, 2.8, 1.2, 1),
    },
    "vanguarda": {
        "yaw": 10.0,
        "hip_pos": (0.005, 0.000, 0.822),
        "hip_tilt": (0.0, 1.2, 0.0),
        "spine_deg": (-3.5, -0.8, -4.0),
        "neck_deg": (-0.5, 0.0, -3.0),
        "head_deg": (-2.0, 0.0, -4.0),
        "l_foot": (0.180, -0.045, 12.0),
        "r_foot": (-0.170, 0.030, -10.0),
        "l_clav": (-2.8, 2.0),
        "r_clav": (-3.2, -1.0),
        "l_arm": {
            "ua_pitch": 14.5,
            "ua_splay": 17.0,
            "elbow_deg": 22.5,
            "pole": (0.45, 0.88, -0.15),
            "palm_twist_deg": -12.0,
            "wrist_pitch_deg": 3.5,
            "wrist_yaw_deg": -1.0,
            "anim_amp": (1.1, 0.8, 1.5, 2.0),
            "style": "soft_fist",
        },
        "r_arm": {
            "ua_pitch": 0.0,
            "ua_splay": 17.5,
            "elbow_deg": 14.5,
            "pole": (-0.38, 0.91, -0.15),
            "palm_twist_deg": -6.0,
            "wrist_pitch_deg": 2.0,
            "wrist_yaw_deg": 0.0,
            "anim_amp": (0.9, 0.8, 1.3, 1.5),
            "style": "soft_fist",
        },
        "breath": (2.2, 0.005, 0.006, 3.2, 1.2, 1),
    },
    "emissario": {
        "yaw": -13.0,
        "hip_pos": (-0.006, 0.000, 0.822),
        "hip_tilt": (0.0, -1.5, 0.0),
        "spine_deg": (-3.6, 1.2, 5.0),
        "neck_deg": (-0.5, -0.5, 3.5),
        "head_deg": (-2.5, 1.0, 4.5),
        "l_foot": (0.115, 0.025, 9.0),
        "r_foot": (-0.115, -0.020, -9.0),
        "l_clav": (-3.5, -2.0),
        "r_clav": (-3.2, 1.5),
        "l_arm": {
            "ua_pitch": -4.5,
            "ua_splay": 13.0,
            "elbow_deg": 13.5,
            "pole": (0.36, 0.92, -0.15),
            "palm_twist_deg": 4.0,
            "wrist_pitch_deg": 1.5,
            "wrist_yaw_deg": 0.0,
            "anim_amp": (0.9, 0.7, 1.1, 1.5),
            "style": "relaxed",
        },
        "r_arm": {
            "ua_pitch": 13.5,
            "ua_splay": 16.5,
            "elbow_deg": 21.5,
            "pole": (-0.42, 0.89, -0.15),
            "palm_twist_deg": 30.0,
            "wrist_pitch_deg": 3.5,
            "wrist_yaw_deg": 1.0,
            "anim_amp": (1.3, 0.9, 1.6, 2.5),
            "style": "poised_open",
        },
        "breath": (1.8, 0.005, 0.006, 4.0, 1.5, 1),
    },
    "sintetizador": {
        "yaw": 9.0,
        "hip_pos": (0.008, 0.000, 0.834),
        "hip_tilt": (0.0, 2.2, 0.0),
        "spine_deg": (-2.5, -1.8, -3.5),
        "neck_deg": (1.0, 1.0, -2.5),
        "head_deg": (-1.0, -2.0, -3.0),
        "l_foot": (0.130, -0.020, 10.0),
        "r_foot": (-0.120, 0.030, -9.0),
        "l_clav": (-3.5, 1.5),
        "r_clav": (-2.8, 2.0),
        "l_arm": {
            "ua_pitch": 9.5,
            "ua_splay": 15.5,
            "elbow_deg": 18.5,
            "pole": (0.40, 0.90, -0.15),
            "palm_twist_deg": 22.0,
            "wrist_pitch_deg": 3.5,
            "wrist_yaw_deg": 1.0,
            "anim_amp": (1.6, 1.0, 2.0, 3.5),
            "style": "channel",
        },
        "r_arm": {
            "ua_pitch": 15.5,
            "ua_splay": 17.5,
            "elbow_deg": 23.0,
            "pole": (-0.43, 0.89, -0.15),
            "palm_twist_deg": 32.0,
            "wrist_pitch_deg": 4.0,
            "wrist_yaw_deg": 1.5,
            "anim_amp": (1.8, 1.1, 2.2, 3.5),
            "style": "channel",
        },
        "breath": (1.9, 0.007, 0.010, 4.0, 2.0, 2),
    },
    "lancador_orbital": {
        "yaw": 18.0,
        "hip_pos": (0.005, 0.000, 0.818),
        "hip_tilt": (2.0, 1.0, 0.0),
        "spine_deg": (2.5, -0.5, -8.0),
        "neck_deg": (-2.0, 0.0, -5.0),
        "head_deg": (-3.0, 0.0, -6.5),
        "l_foot": (0.165, -0.090, 13.0),
        "r_foot": (-0.155, 0.095, -12.0),
        "l_clav": (-3.2, 2.0),
        "r_clav": (-3.2, -1.5),
        "l_arm": {
            "ua_pitch": 15.0,
            "ua_splay": 16.5,
            "elbow_deg": 22.0,
            "pole": (0.43, 0.89, -0.15),
            "palm_twist_deg": -10.0,
            "wrist_pitch_deg": 3.0,
            "wrist_yaw_deg": -1.0,
            "anim_amp": (1.3, 0.8, 1.6, 2.0),
            "style": "soft_fist",
        },
        "r_arm": {
            "ua_pitch": -3.5,
            "ua_splay": 14.5,
            "elbow_deg": 15.5,
            "pole": (-0.37, 0.91, -0.15),
            "palm_twist_deg": -6.0,
            "wrist_pitch_deg": 2.0,
            "wrist_yaw_deg": 0.0,
            "anim_amp": (1.1, 0.8, 1.4, 2.0),
            "style": "soft_fist",
        },
        "breath": (2.0, 0.008, 0.008, 3.5, 1.5, 1),
    },
    "cibermonge": {
        "yaw": 20.0,
        "hip_pos": (0.000, 0.010, 0.806),
        "hip_tilt": (2.0, 0.5, 0.0),
        "spine_deg": (2.5, -0.5, -8.0),
        "neck_deg": (-2.0, 0.0, -6.0),
        "head_deg": (-2.5, 0.0, -7.0),
        "l_foot": (0.165, -0.105, 13.0),
        "r_foot": (-0.160, 0.105, -14.0),
        "l_clav": (-3.0, 2.5),
        "r_clav": (-3.2, -1.0),
        "l_arm": {
            "ua_pitch": 16.5,
            "ua_splay": 15.5,
            "elbow_deg": 23.0,
            "pole": (0.42, 0.89, -0.15),
            "palm_twist_deg": 24.0,
            "wrist_pitch_deg": -3.0,
            "wrist_yaw_deg": 1.0,
            "anim_amp": (1.2, 0.7, 1.8, 2.5),
            "style": "poised_open",
        },
        "r_arm": {
            "ua_pitch": -3.0,
            "ua_splay": 14.0,
            "elbow_deg": 18.5,
            "pole": (-0.39, 0.91, -0.15),
            "palm_twist_deg": -10.0,
            "wrist_pitch_deg": 2.5,
            "wrist_yaw_deg": -1.0,
            "anim_amp": (1.0, 0.7, 1.6, 2.0),
            "style": "soft_fist",
        },
        "breath": (2.0, 0.008, 0.007, 2.5, 1.0, 1),
    },
    "psionico": {
        "yaw": -10.0,
        "hip_pos": (-0.004, 0.000, 0.822),
        "hip_tilt": (0.0, -1.2, 0.0),
        "spine_deg": (-3.0, 1.0, 4.0),
        "neck_deg": (-0.5, -0.5, 2.5),
        "head_deg": (-2.0, 0.5, 3.5),
        "l_foot": (0.120, 0.025, 9.0),
        "r_foot": (-0.120, -0.020, -9.0),
        "l_clav": (-3.5, 1.5),
        "r_clav": (-2.8, 2.0),
        "l_arm": {
            "ua_pitch": 6.0,
            "ua_splay": 14.0,
            "elbow_deg": 15.0,
            "pole": (0.37, 0.92, -0.15),
            "palm_twist_deg": 18.0,
            "wrist_pitch_deg": 2.5,
            "wrist_yaw_deg": 0.5,
            "anim_amp": (1.2, 0.8, 1.5, 2.5),
            "style": "channel",
        },
        "r_arm": {
            "ua_pitch": 17.0,
            "ua_splay": 16.0,
            "elbow_deg": 22.5,
            "pole": (-0.42, 0.89, -0.15),
            "palm_twist_deg": 33.0,
            "wrist_pitch_deg": -2.5,
            "wrist_yaw_deg": 1.0,
            "anim_amp": (1.5, 0.9, 1.9, 3.0),
            "style": "poised_open",
        },
        "breath": (1.8, 0.005, 0.006, 3.5, 1.5, 1),
    },
    "cronomante_estelar": {
        "yaw": 12.0,
        "hip_pos": (0.006, 0.000, 0.836),
        "hip_tilt": (0.0, 1.8, 0.0),
        "spine_deg": (-2.5, -1.2, -5.0),
        "neck_deg": (1.0, 0.5, -3.0),
        "head_deg": (1.0, -1.0, -4.0),
        "l_foot": (0.125, -0.025, 10.0),
        "r_foot": (-0.120, 0.030, -8.0),
        "l_clav": (-2.8, 2.0),
        "r_clav": (-3.5, 0.0),
        "l_arm": {
            "ua_pitch": 14.5,
            "ua_splay": 15.0,
            "elbow_deg": 21.5,
            "pole": (0.41, 0.90, -0.15),
            "palm_twist_deg": 28.0,
            "wrist_pitch_deg": 3.5,
            "wrist_yaw_deg": 1.0,
            "anim_amp": (1.3, 0.8, 1.6, 2.5),
            "style": "channel",
        },
        "r_arm": {
            "ua_pitch": 1.0,
            "ua_splay": 13.0,
            "elbow_deg": 13.5,
            "pole": (-0.36, 0.92, -0.15),
            "palm_twist_deg": 6.0,
            "wrist_pitch_deg": 1.5,
            "wrist_yaw_deg": 0.0,
            "anim_amp": (1.0, 0.7, 1.2, 1.8),
            "style": "relaxed",
        },
        "breath": (1.7, 0.004, 0.006, 3.5, 1.5, 1),
    },
    "ronin_cristal": {
        "yaw": -20.0,
        "hip_pos": (0.000, 0.005, 0.818),
        "hip_tilt": (1.0, -1.0, 0.0),
        "spine_deg": (1.5, 0.8, 9.0),
        "neck_deg": (-1.0, 0.0, 6.0),
        "head_deg": (-2.0, 0.0, 7.0),
        "l_foot": (0.160, 0.090, 11.0),
        "r_foot": (-0.155, -0.085, -13.0),
        "l_clav": (-3.5, 1.0),
        "r_clav": (-3.5, 2.0),
        "l_arm": {
            "ua_pitch": 3.0,
            "ua_splay": 14.0,
            "elbow_deg": 15.5,
            "pole": (0.37, 0.92, -0.15),
            "palm_twist_deg": -8.0,
            "wrist_pitch_deg": 2.0,
            "wrist_yaw_deg": 0.0,
            "anim_amp": (0.8, 0.6, 1.1, 1.5),
            "style": "soft_fist",
        },
        "r_arm": {
            "ua_pitch": 13.5,
            "ua_splay": 15.5,
            "elbow_deg": 20.5,
            "pole": (-0.42, 0.89, -0.15),
            "palm_twist_deg": -14.0,
            "wrist_pitch_deg": 3.5,
            "wrist_yaw_deg": -1.5,
            "anim_amp": (0.9, 0.7, 1.3, 1.8),
            "style": "claw_ready",
        },
        "breath": (1.6, 0.004, 0.004, 2.0, 0.8, 1),
    },
    "saqueador": {
        "yaw": -16.0,
        "hip_pos": (0.000, 0.015, 0.802),
        "hip_tilt": (3.0, -1.0, 0.0),
        "spine_deg": (4.0, 1.0, 7.0),
        "neck_deg": (-3.0, 0.0, 5.0),
        "head_deg": (-3.5, -1.0, 6.0),
        "l_foot": (0.150, 0.095, 13.0),
        "r_foot": (-0.150, -0.095, -13.0),
        "l_clav": (-3.2, 2.0),
        "r_clav": (-2.8, 2.5),
        "l_arm": {
            "ua_pitch": 9.0,
            "ua_splay": 18.0,
            "elbow_deg": 18.0,
            "pole": (0.43, 0.89, -0.15),
            "palm_twist_deg": -6.0,
            "wrist_pitch_deg": 3.5,
            "wrist_yaw_deg": -1.0,
            "anim_amp": (1.3, 0.9, 1.6, 2.2),
            "style": "claw_ready",
        },
        "r_arm": {
            "ua_pitch": 15.0,
            "ua_splay": 18.5,
            "elbow_deg": 22.5,
            "pole": (-0.45, 0.88, -0.15),
            "palm_twist_deg": 12.0,
            "wrist_pitch_deg": 3.5,
            "wrist_yaw_deg": 0.5,
            "anim_amp": (1.4, 0.9, 1.8, 2.5),
            "style": "claw_ready",
        },
        "breath": (2.2, 0.009, 0.009, 5.0, 1.5, 1),
    },
    "cavaleiro_vazio": {
        "yaw": 10.0,
        "hip_pos": (0.004, 0.000, 0.830),
        "hip_tilt": (0.0, 1.0, 0.0),
        "spine_deg": (-2.5, -0.8, -4.0),
        "neck_deg": (2.5, 0.0, -3.0),
        "head_deg": (2.5, 0.0, -4.0),
        "l_foot": (0.175, -0.040, 12.0),
        "r_foot": (-0.170, 0.030, -10.0),
        "l_clav": (-2.5, 2.0),
        "r_clav": (-2.8, -1.0),
        "l_arm": {
            "ua_pitch": 12.5,
            "ua_splay": 20.5,
            "elbow_deg": 19.5,
            "pole": (0.45, 0.88, -0.15),
            "palm_twist_deg": 8.0,
            "wrist_pitch_deg": 3.5,
            "wrist_yaw_deg": 0.0,
            "anim_amp": (1.2, 0.9, 1.5, 2.0),
            "style": "claw_ready",
        },
        "r_arm": {
            "ua_pitch": -2.0,
            "ua_splay": 19.5,
            "elbow_deg": 14.0,
            "pole": (-0.41, 0.90, -0.15),
            "palm_twist_deg": -8.0,
            "wrist_pitch_deg": 2.0,
            "wrist_yaw_deg": -0.5,
            "anim_amp": (1.0, 0.8, 1.2, 1.5),
            "style": "soft_fist",
        },
        "breath": (2.4, 0.006, 0.006, 3.0, 1.0, 1),
    },
    "oraculo_quantico": {
        "yaw": 0.0,
        "hip_pos": (0.000, 0.000, 0.822),
        "hip_tilt": (0.0, 0.0, 0.0),
        "spine_deg": (-3.0, 0.0, 0.0),
        "neck_deg": (-0.5, 0.0, 0.0),
        "head_deg": (-1.5, 0.0, 0.0),
        "l_foot": (0.115, 0.015, 8.0),
        "r_foot": (-0.115, -0.015, -8.0),
        "l_clav": (-3.5, 1.5),
        "r_clav": (-3.5, 1.5),
        "l_arm": {
            "ua_pitch": 14.5,
            "ua_splay": 18.0,
            "elbow_deg": 20.5,
            "pole": (0.42, 0.89, -0.15),
            "palm_twist_deg": 32.0,
            "wrist_pitch_deg": 3.5,
            "wrist_yaw_deg": 1.0,
            "anim_amp": (1.3, 0.9, 1.7, 3.0),
            "style": "poised_open",
        },
        "r_arm": {
            "ua_pitch": 6.0,
            "ua_splay": 18.5,
            "elbow_deg": 16.0,
            "pole": (-0.40, 0.90, -0.15),
            "palm_twist_deg": 12.0,
            "wrist_pitch_deg": 2.5,
            "wrist_yaw_deg": 0.5,
            "anim_amp": (-1.2, 0.9, -1.5, -2.5),
            "style": "poised_open",
        },
        "breath": (1.8, 0.005, 0.005, 2.5, 1.2, 1),
    },
    "arcanista_plasma": {
        "yaw": 14.0,
        "hip_pos": (0.006, 0.000, 0.820),
        "hip_tilt": (1.5, 1.2, 0.0),
        "spine_deg": (2.0, -1.0, -7.0),
        "neck_deg": (-1.5, 0.0, -4.0),
        "head_deg": (-2.0, 0.0, -5.0),
        "l_foot": (0.165, 0.065, 12.0),
        "r_foot": (-0.165, -0.065, -12.0),
        "l_clav": (-3.2, -1.5),
        "r_clav": (-2.5, 2.5),
        "l_arm": {
            "ua_pitch": -4.0,
            "ua_splay": 15.5,
            "elbow_deg": 15.5,
            "pole": (0.37, 0.92, -0.15),
            "palm_twist_deg": -8.0,
            "wrist_pitch_deg": 2.0,
            "wrist_yaw_deg": 0.0,
            "anim_amp": (1.0, 0.8, 1.4, 2.0),
            "style": "soft_fist",
        },
        "r_arm": {
            "ua_pitch": 17.5,
            "ua_splay": 17.5,
            "elbow_deg": 23.5,
            "pole": (-0.44, 0.88, -0.15),
            "palm_twist_deg": 28.0,
            "wrist_pitch_deg": -2.5,
            "wrist_yaw_deg": 1.0,
            "anim_amp": (1.6, 1.0, 2.0, 3.0),
            "style": "claw_ready",
        },
        "breath": (2.2, 0.007, 0.008, 3.5, 1.5, 1),
    },
    "atirador_fotons": {
        "yaw": -22.0,
        "hip_pos": (-0.008, 0.000, 0.826),
        "hip_tilt": (0.0, -2.2, 0.0),
        "spine_deg": (-2.0, 1.5, 9.0),
        "neck_deg": (0.5, -0.5, 6.0),
        "head_deg": (-1.5, 0.5, 8.0),
        "l_foot": (0.145, 0.085, 12.0),
        "r_foot": (-0.145, -0.075, -11.0),
        "l_clav": (-3.5, 1.5),
        "r_clav": (-3.5, -0.5),
        "l_arm": {
            "ua_pitch": 8.0,
            "ua_splay": 15.0,
            "elbow_deg": 17.5,
            "pole": (0.39, 0.91, -0.15),
            "palm_twist_deg": 8.0,
            "wrist_pitch_deg": 2.0,
            "wrist_yaw_deg": 0.0,
            "anim_amp": (1.1, 0.7, 1.3, 2.0),
            "style": "relaxed",
        },
        "r_arm": {
            "ua_pitch": -3.0,
            "ua_splay": 14.0,
            "elbow_deg": 14.0,
            "pole": (-0.36, 0.92, -0.15),
            "palm_twist_deg": -10.0,
            "wrist_pitch_deg": 2.5,
            "wrist_yaw_deg": -0.5,
            "anim_amp": (1.0, 0.7, 1.3, 1.8),
            "style": "claw_ready",
        },
        "breath": (1.8, 0.005, 0.007, 4.0, 1.2, 1),
    },
    "tecela_neon": {
        "yaw": -10.0,
        "hip_pos": (-0.012, 0.000, 0.822),
        "hip_tilt": (0.0, -3.0, 0.0),
        "spine_deg": (-3.0, 2.5, 5.0),
        "neck_deg": (1.0, -1.0, 3.0),
        "head_deg": (-1.5, 2.0, 4.0),
        "l_foot": (0.105, 0.030, 11.0),
        "r_foot": (-0.105, -0.030, -9.0),
        "l_clav": (-3.2, 1.5),
        "r_clav": (-3.5, 1.0),
        # Graceful forward glide passes cleanly IN FRONT of flowing side ribbons (y=+0.04..0.15)!
        "l_arm": {
            "ua_pitch": 18.0,
            "ua_splay": 19.5,
            "elbow_deg": 22.0,
            "pole": (0.44, 0.88, -0.15),
            "palm_twist_deg": 32.0,
            "wrist_pitch_deg": 3.5,
            "wrist_yaw_deg": 1.5,
            "anim_amp": (1.5, 1.0, 1.8, 3.0),
            "style": "channel",
        },
        "r_arm": {
            "ua_pitch": 14.0,
            "ua_splay": 18.5,
            "elbow_deg": 17.5,
            "pole": (-0.42, 0.89, -0.15),
            "palm_twist_deg": 22.0,
            "wrist_pitch_deg": 2.5,
            "wrist_yaw_deg": 1.0,
            "anim_amp": (1.4, 1.0, 1.6, 2.5),
            "style": "poised_open",
        },
        "breath": (1.9, 0.006, 0.012, 3.5, 1.8, 2),
    },
    "espectro_fase": {
        "yaw": 22.0,
        "hip_pos": (0.004, 0.010, 0.814),
        "hip_tilt": (2.0, 0.8, 0.0),
        "spine_deg": (3.0, -0.8, -10.0),
        "neck_deg": (-2.0, 0.0, -7.0),
        "head_deg": (-2.5, 1.0, -9.0),
        "l_foot": (0.145, -0.095, 12.0),
        "r_foot": (-0.145, 0.095, -13.0),
        "l_clav": (-3.0, -1.5),
        "r_clav": (-3.0, 2.0),
        "l_arm": {
            "ua_pitch": -4.5,
            "ua_splay": 16.0,
            "elbow_deg": 16.5,
            "pole": (0.38, 0.91, -0.15),
            "palm_twist_deg": -10.0,
            "wrist_pitch_deg": 2.5,
            "wrist_yaw_deg": 0.0,
            "anim_amp": (1.1, 0.8, 1.4, 2.0),
            "style": "claw_ready",
        },
        "r_arm": {
            "ua_pitch": 15.0,
            "ua_splay": 17.0,
            "elbow_deg": 21.5,
            "pole": (-0.43, 0.89, -0.15),
            "palm_twist_deg": 10.0,
            "wrist_pitch_deg": 3.0,
            "wrist_yaw_deg": 0.5,
            "anim_amp": (1.3, 0.9, 1.7, 2.2),
            "style": "claw_ready",
        },
        "breath": (1.8, 0.006, 0.008, 4.0, 1.2, 1),
    },
    "invocador_cosmico": {
        "yaw": -8.0,
        "hip_pos": (-0.004, 0.000, 0.822),
        "hip_tilt": (0.0, -1.0, 0.0),
        "spine_deg": (-3.5, 0.8, 3.5),
        "neck_deg": (-0.5, 0.0, 2.5),
        "head_deg": (-2.5, 0.0, 3.0),
        "l_foot": (0.120, 0.020, 9.0),
        "r_foot": (-0.120, -0.020, -9.0),
        "l_clav": (-3.5, 1.5),
        "r_clav": (-2.8, 2.0),
        "l_arm": {
            "ua_pitch": 9.0,
            "ua_splay": 19.0,
            "elbow_deg": 16.0,
            "pole": (0.42, 0.89, -0.15),
            "palm_twist_deg": 26.0,
            "wrist_pitch_deg": 3.0,
            "wrist_yaw_deg": 1.0,
            "anim_amp": (1.3, 1.0, 1.6, 2.5),
            "style": "poised_open",
        },
        "r_arm": {
            "ua_pitch": 16.5,
            "ua_splay": 20.0,
            "elbow_deg": 22.5,
            "pole": (-0.45, 0.88, -0.15),
            "palm_twist_deg": 34.0,
            "wrist_pitch_deg": 3.5,
            "wrist_yaw_deg": 1.5,
            "anim_amp": (1.5, 1.0, 1.9, 3.0),
            "style": "poised_open",
        },
        "breath": (2.0, 0.005, 0.006, 3.0, 1.4, 1),
    },
    "holografico": {
        "yaw": -10.0,
        "hip_pos": (-0.006, 0.000, 0.834),
        "hip_tilt": (0.0, -1.8, 0.0),
        "spine_deg": (-2.0, 1.5, 4.5),
        "neck_deg": (1.0, -0.8, 3.0),
        "head_deg": (0.5, 2.0, 4.0),
        "l_foot": (0.130, 0.025, 10.0),
        "r_foot": (-0.125, -0.025, -10.0),
        "l_clav": (-3.8, 2.0),
        "r_clav": (-3.8, 2.0),
        "l_arm": {
            "ua_pitch": 11.5,
            "ua_splay": 14.5,
            "elbow_deg": 19.0,
            "pole": (0.40, 0.90, -0.15),
            "palm_twist_deg": 26.0,
            "wrist_pitch_deg": 3.0,
            "wrist_yaw_deg": 1.0,
            "anim_amp": (1.3, 0.8, 1.6, 2.8),
            "style": "channel",
        },
        "r_arm": {
            "ua_pitch": 16.0,
            "ua_splay": 15.5,
            "elbow_deg": 23.0,
            "pole": (-0.42, 0.89, -0.15),
            "palm_twist_deg": 33.0,
            "wrist_pitch_deg": 3.5,
            "wrist_yaw_deg": 1.5,
            "anim_amp": (1.5, 0.9, 1.9, 3.0),
            "style": "channel",
        },
        "breath": (1.8, 0.005, 0.008, 4.5, 1.8, 1),
    },
    "nucleo_primordial": {
        "yaw": 0.0,
        "hip_pos": (0.000, 0.000, 0.834),
        "hip_tilt": (0.0, 0.0, 0.0),
        "spine_deg": (-3.8, 0.0, 0.0),
        "neck_deg": (-1.0, 0.0, 0.0),
        "head_deg": (-2.5, 0.0, 0.0),
        "l_foot": (0.155, -0.015, 10.0),
        "r_foot": (-0.155, 0.015, -10.0),
        "l_clav": (-3.2, 0.8),
        "r_clav": (-3.2, 0.8),
        "l_arm": {
            "ua_pitch": 7.5,
            "ua_splay": 20.5,
            "elbow_deg": 15.0,
            "pole": (0.44, 0.88, -0.15),
            "palm_twist_deg": 16.0,
            "wrist_pitch_deg": 2.5,
            "wrist_yaw_deg": 0.5,
            "anim_amp": (1.2, 1.0, 1.5, 2.2),
            "style": "poised_open",
        },
        "r_arm": {
            "ua_pitch": 7.5,
            "ua_splay": 20.5,
            "elbow_deg": 15.0,
            "pole": (-0.44, 0.88, -0.15),
            "palm_twist_deg": 16.0,
            "wrist_pitch_deg": 2.5,
            "wrist_yaw_deg": 0.5,
            "anim_amp": (1.2, 1.0, 1.5, 2.2),
            "style": "poised_open",
        },
        "breath": (2.2, 0.006, 0.004, 2.5, 1.2, 1),
    },
    "arconte_eter": {
        "yaw": 12.0,
        "hip_pos": (0.006, 0.000, 0.824),
        "hip_tilt": (0.0, 1.8, 0.0),
        "spine_deg": (-3.5, -1.2, -5.0),
        "neck_deg": (-1.0, 0.5, -3.5),
        "head_deg": (-2.5, -0.8, -4.5),
        "l_foot": (0.130, -0.025, 10.0),
        "r_foot": (-0.125, 0.025, -10.0),
        "l_clav": (-3.4, 1.0),
        "r_clav": (-2.8, 1.8),
        "l_arm": {
            "ua_pitch": 6.0,
            "ua_splay": 18.5,
            "elbow_deg": 16.0,
            "pole": (0.42, 0.89, -0.15),
            "palm_twist_deg": 20.0,
            "wrist_pitch_deg": 2.5,
            "wrist_yaw_deg": 0.5,
            "anim_amp": (1.3, 1.0, 1.6, 2.5),
            "style": "channel",
        },
        "r_arm": {
            "ua_pitch": 16.5,
            "ua_splay": 20.5,
            "elbow_deg": 21.5,
            "pole": (-0.45, 0.88, -0.15),
            "palm_twist_deg": 32.0,
            "wrist_pitch_deg": 3.5,
            "wrist_yaw_deg": 1.0,
            "anim_amp": (1.5, 1.1, 1.9, 3.0),
            "style": "poised_open",
        },
        "breath": (2.0, 0.006, 0.007, 3.5, 1.5, 1),
    },
}


# ---------------------------------------------------------------------------
# Math & Rig Helpers
# ---------------------------------------------------------------------------
def _safe_norm(v, fallback=Vector((0.0, 0.0, 1.0))):
    n = v.length
    if n < 1e-8:
        return fallback.copy()
    return v / n


def _rot_z(deg):
    return Matrix.Rotation(math.radians(deg), 3, "Z")


def _euler_world_mat(pitch_deg, roll_deg, yaw_deg):
    # Character front is -Y, Left is +X, Up is +Z:
    #   +pitch (around +X): moves +Z toward -Y (leans forward!)
    #   +roll  (around +Y): moves +Z toward +X (tilts toward character LEFT!)
    #   +yaw   (around +Z): moves -Y toward +X (turns face toward character LEFT!)
    return (
        Matrix.Rotation(math.radians(yaw_deg), 3, "Z")
        @ Matrix.Rotation(math.radians(roll_deg), 3, "Y")
        @ Matrix.Rotation(math.radians(pitch_deg), 3, "X")
    )


def _pose_bone_set_world_rot(arm, pb, target_world_rot3):
    """Set pose bone rotation so its world-space 3x3 basis matches target_world_rot3."""
    mw3 = arm.matrix_world.to_3x3()
    m_cur = pb.matrix.copy()
    t = m_cur.to_translation()
    new_arm_rot = mw3.inverted() @ target_world_rot3
    new_arm_mat = Matrix.Translation(t) @ new_arm_rot.to_4x4()
    # Keep bone scale
    s = m_cur.to_scale()
    for i in range(3):
        new_arm_mat[0][i] *= s.x if i == 0 else (s.y if i == 1 else s.z)
    pb.matrix = Matrix.LocRotScale(t, new_arm_rot.to_quaternion(), s)
    bpy.context.view_layer.update()


def _pose_bone_rotate_world_delta(arm, pb, delta_world_rot3):
    """Multiply pose bone's current world orientation on the left by delta_world_rot3."""
    mw3 = arm.matrix_world.to_3x3()
    cur_w3 = mw3 @ pb.matrix.to_3x3()
    # Orthonormalize to avoid drift from non-uniform scaling
    cur_w3 = cur_w3.to_quaternion().to_matrix()
    target_w3 = delta_world_rot3 @ cur_w3
    _pose_bone_set_world_rot(arm, pb, target_w3)


def _bone_world_head(arm, name):
    return arm.matrix_world @ arm.pose.bones[name].head


def _bone_world_tail(arm, name):
    return arm.matrix_world @ arm.pose.bones[name].tail


def _solve_2bone_mid(root, target, l1, l2, pole_dir, min_bend_deg=None, max_bend_deg=None):
    """Exact analytical 2-bone IK returning (mid_pos, clamped_target) with optional bend limits."""
    diff = target - root
    d_raw = diff.length
    min_d = abs(l1 - l2) + 0.008
    max_d = (l1 + l2) * 0.996  # prevent hyperextension (gentle natural minimum bend!)
    if max_bend_deg is not None:
        # Law of cosines: d^2 = l1^2 + l2^2 + 2*l1*l2*cos(flexion_deg)
        d_for_max = math.sqrt(max(1e-8, l1 * l1 + l2 * l2 + 2.0 * l1 * l2 * math.cos(math.radians(max_bend_deg))))
        min_d = max(min_d, d_for_max)
    if min_bend_deg is not None:
        d_for_min = math.sqrt(max(1e-8, l1 * l1 + l2 * l2 + 2.0 * l1 * l2 * math.cos(math.radians(min_bend_deg))))
        max_d = min(max_d, d_for_min)
    d = max(min_d, min(max_d, d_raw))
    axis = _safe_norm(diff, Vector((0.0, 0.0, -1.0)))
    clamped_target = root + axis * d

    cos_a = max(-1.0, min(1.0, (l1 * l1 + d * d - l2 * l2) / (2.0 * l1 * d)))
    sin_a = math.sqrt(max(0.0, 1.0 - cos_a * cos_a))

    # Project pole direction perpendicular to limb axis
    p = pole_dir - axis * pole_dir.dot(axis)
    if p.length < 1e-5:
        p = axis.cross(Vector((0.0, 0.0, 1.0)))
        if p.length < 1e-5:
            p = Vector((0.0, 1.0, 0.0))
    p = p.normalized()

    mid = root + axis * (l1 * cos_a) + p * (l1 * sin_a)
    return mid, clamped_target


def _aim_bone_world(arm, pb, target_dir, hint_dir=None, hint_local_axis=None):
    """
    Rotate pose bone so its local +Y axis (head->tail) aligns with target_dir (world).
    If hint_dir & hint_local_axis are provided, twists around target_dir so that the
    chosen local axis aligns as closely as possible to hint_dir (world).
    """
    _aim_bone_local_axis_world(
        arm,
        pb,
        primary_local_axis=Vector((0.0, 1.0, 0.0)),
        primary_target_world=target_dir,
        hint_local_axis=hint_local_axis,
        hint_target_world=hint_dir,
    )


def _aim_bone_local_axis_world(arm, pb, primary_local_axis, primary_target_world, hint_local_axis=None, hint_target_world=None):
    """
    Rotate pose bone so primary_local_axis aligns with primary_target_world,
    then twist around primary_target_world so hint_local_axis aligns with hint_target_world.
    """
    t_prim = _safe_norm(primary_target_world)
    p_loc = _safe_norm(primary_local_axis)
    mw3 = arm.matrix_world.to_3x3()
    cur_w3 = (mw3 @ pb.matrix.to_3x3()).to_quaternion().to_matrix()
    cur_prim = _safe_norm(cur_w3 @ p_loc)

    q_swing = cur_prim.rotation_difference(t_prim)
    new_w3 = q_swing.to_matrix() @ cur_w3

    if hint_local_axis is not None and hint_target_world is not None:
        h_world = hint_target_world - t_prim * hint_target_world.dot(t_prim)
        if h_world.length > 1e-4:
            h_world.normalize()
            cur_axis = new_w3 @ _safe_norm(hint_local_axis)
            cur_axis = cur_axis - t_prim * cur_axis.dot(t_prim)
            if cur_axis.length > 1e-4:
                cur_axis.normalize()
                sin_t = t_prim.dot(cur_axis.cross(h_world))
                cos_t = max(-1.0, min(1.0, cur_axis.dot(h_world)))
                ang = math.atan2(sin_t, cos_t)
                new_w3 = Matrix.Rotation(ang, 3, t_prim) @ new_w3

    _pose_bone_set_world_rot(arm, pb, new_w3)


def _compute_anatomical_arm_target(sh_j, l1, l2, yaw_m, side, ua_pitch_deg, ua_splay_deg, elbow_deg, pole_char):
    """
    Compute world wrist target strictly from anatomical upper-arm angles + elbow flexion:
      - ua_pitch_deg > 0 swings upper arm forward (-Y in character frame)
      - ua_splay_deg > 0 swings upper arm outward (+X Left, -X Right)
      - elbow_deg flexes forearm away from pole_char (backward + slightly outward).
    """
    sgn = 1.0 if side == "Left" else -1.0
    tp = math.tan(math.radians(ua_pitch_deg))
    ts = math.tan(math.radians(ua_splay_deg))
    ua_char = _safe_norm(Vector((sgn * ts, -tp, -1.0)))
    ua_w = (yaw_m @ ua_char).normalized()

    elbow_pos = sh_j + ua_w * l1
    pole_w = (yaw_m @ Vector(pole_char)).normalized()
    p_perp = pole_w - ua_w * pole_w.dot(ua_w)
    if p_perp.length < 1e-5:
        p_perp = ua_w.cross(Vector((0.0, 0.0, 1.0))).normalized()
    else:
        p_perp.normalize()
    bend_dir = -p_perp  # forearm swings forward/inward opposite backward-outward elbow pole
    ang = math.radians(elbow_deg)
    fa_w = (ua_w * math.cos(ang) + bend_dir * math.sin(ang)).normalized()
    wrist_pos = elbow_pos + fa_w * l2
    return wrist_pos, pole_w


def _detect_hand_rest_axes(arm, side):
    """
    Automatically measure the hand & forearm anatomical local axes in rest pose:
      - palm_local: vector pointing out of the palm (toward -Z in Mixamo T-pose)
      - thumb_local: vector pointing toward the thumb (radial side)
      - finger_local: vector pointing along Middle finger (Middle1 - Hand)
      - fa_palm_local / fa_thumb_local: same anatomical directions in ForeArm local space
    """
    prefix = f"mixamorig:{side}Hand"
    pb_fa = arm.pose.bones[f"mixamorig:{side}ForeArm"]
    pb_h = arm.pose.bones[prefix]
    pb_i = arm.pose.bones[f"{prefix}Index1"]
    pb_m = arm.pose.bones[f"{prefix}Middle1"]
    pb_p = arm.pose.bones[f"{prefix}Pinky1"]

    mw = arm.matrix_world
    wh = mw @ pb_h.head
    wi = mw @ pb_i.head
    wm = mw @ pb_m.head
    wp = mw @ pb_p.head

    f_world = _safe_norm(wm - wh)
    ip_world = _safe_norm(wi - wp)  # points toward index/thumb side

    # Cross product gives palm normal; verify sign so it points downward (-Z) in T-pose!
    if side == "Left":
        palm_world = _safe_norm(f_world.cross(ip_world))
    else:
        palm_world = _safe_norm(ip_world.cross(f_world))
    if palm_world.z > 0.0:
        palm_world = -palm_world

    hand_w3 = (mw.to_3x3() @ pb_h.matrix.to_3x3()).to_quaternion().to_matrix()
    fa_w3 = (mw.to_3x3() @ pb_fa.matrix.to_3x3()).to_quaternion().to_matrix()
    inv_h = hand_w3.inverted()
    inv_fa = fa_w3.inverted()
    return {
        "finger_local": _safe_norm(inv_h @ f_world),
        "palm_local": _safe_norm(inv_h @ palm_world),
        "thumb_local": _safe_norm(inv_h @ ip_world),
        "curl_axis_local": _safe_norm(inv_h @ ip_world),
        "fa_palm_local": _safe_norm(inv_fa @ palm_world),
        "fa_thumb_local": _safe_norm(inv_fa @ ip_world),
    }


def _detect_finger_curl_sign(arm, pb_bone, palm_local_world, finger_dir_world):
    """Find which sign (+/-) around bone local X or Z curls the finger toward palm_dir."""
    mw3 = arm.matrix_world.to_3x3()
    b_w3 = (mw3 @ pb_bone.matrix.to_3x3()).to_quaternion().to_matrix()
    # Test rotating around local X and local Z by +15 deg, pick the axis+sign that pushes +Y toward palm_dir
    best = (Vector((1.0, 0.0, 0.0)), 1.0, -999.0)
    for ax in [Vector((1.0, 0.0, 0.0)), Vector((0.0, 0.0, 1.0))]:
        for sgn in [1.0, -1.0]:
            r_loc = Matrix.Rotation(math.radians(15.0 * sgn), 3, ax)
            new_y = (b_w3 @ r_loc).col[1].normalized()
            score = new_y.dot(palm_local_world)
            if score > best[2]:
                best = (ax, sgn, score)
    return best[0], best[1]


def _split_forearm_twist(desired_twist_rad, fa_share=0.65, max_fa_deg=35.0, max_hand_deg=15.0):
    """Distribute axial twist anatomically: 65% to ForeArm (+-35 deg), residual <= +-15 deg on Hand."""
    fa_lim = math.radians(max_fa_deg)
    hand_lim = math.radians(max_hand_deg)
    fa_twist_rad = max(-fa_lim, min(fa_lim, desired_twist_rad * fa_share))
    hand_twist_rad = max(-hand_lim, min(hand_lim, desired_twist_rad - fa_twist_rad))
    return fa_twist_rad, hand_twist_rad


def _orient_hand_world(arm, side, forearm_dir, palm_target, finger_hint, rest_axes, max_bend_deg=12.0):
    """
    Orient hand cleanly with anatomical wrist deviation clamped strictly to max_bend_deg (12 deg).
    Splits axial pronation/supination twist anatomically via _split_forearm_twist (65% ForeArm / <=15 deg Hand).
    """
    pb_fa = arm.pose.bones[f"mixamorig:{side}ForeArm"]
    pb_h = arm.pose.bones[f"mixamorig:{side}Hand"]
    fd_base = _safe_norm(forearm_dir)
    mw3 = arm.matrix_world.to_3x3()

    fa_w3 = (mw3 @ pb_fa.matrix.to_3x3()).to_quaternion().to_matrix()
    p_neutral = fa_w3 @ rest_axes["fa_palm_local"]
    p_neutral = _safe_norm(p_neutral - fd_base * p_neutral.dot(fd_base))
    p_des = _safe_norm(palm_target - fd_base * palm_target.dot(fd_base), p_neutral)

    twist_rad = math.atan2(
        fd_base.dot(p_neutral.cross(p_des)),
        max(-1.0, min(1.0, p_neutral.dot(p_des))),
    )
    fa_twist_rad, rem_twist_rad = _split_forearm_twist(twist_rad)

    _pose_bone_set_world_rot(arm, pb_fa, Matrix.Rotation(fa_twist_rad, 3, fd_base) @ fa_w3)
    clamped_palm = (Matrix.Rotation(fa_twist_rad + rem_twist_rad, 3, fd_base) @ p_neutral).normalized()

    fh = _safe_norm(finger_hint, fd_base)
    ang = math.degrees(math.acos(max(-1.0, min(1.0, fd_base.dot(fh)))))
    if ang > max_bend_deg:
        axis = _safe_norm(fd_base.cross(fh), clamped_palm)
        fh = (Matrix.Rotation(math.radians(max_bend_deg), 3, axis) @ fd_base).normalized()

    _aim_bone_local_axis_world(
        arm,
        pb_h,
        primary_local_axis=rest_axes["finger_local"],
        primary_target_world=fh,
        hint_local_axis=rest_axes["palm_local"],
        hint_target_world=clamped_palm,
    )


def _orient_forearm_and_hand_world(
    arm, side, forearm_dir, elbow_back, limb_hints, rest_axes,
    palm_twist_deg, wrist_pitch_deg, wrist_yaw_deg, max_bend_deg=11.5,
):
    """
    Solve ForeArm + Hand together with anatomical twist distribution:
      1) Aim ForeArm along forearm_dir with zero twist (hint = elbow_back).
      2) Compute desired palm from neutral forearm palm + palm_twist_deg (+ = open forward supination).
      3) Transfer 65% of axial twist to ForeArm (clamped +-35 deg); keep <= 15 deg on Hand.
      4) Orient Hand's anatomical finger_local (Middle1 - Hand) within max_bend_deg (<= 11.5 deg).
    """
    fa_dir = _safe_norm(forearm_dir)
    pb_fa = arm.pose.bones[f"mixamorig:{side}ForeArm"]
    pb_h = arm.pose.bones[f"mixamorig:{side}Hand"]
    mw3 = arm.matrix_world.to_3x3()

    _aim_bone_world(
        arm,
        pb_fa,
        fa_dir,
        hint_dir=elbow_back,
        hint_local_axis=limb_hints[f"{side}ForeArm_back"],
    )
    fa_w3 = (mw3 @ pb_fa.matrix.to_3x3()).to_quaternion().to_matrix()

    p_neutral = fa_w3 @ rest_axes["fa_palm_local"]
    p_neutral = _safe_norm(p_neutral - fa_dir * p_neutral.dot(fa_dir))
    t_neutral = fa_w3 @ rest_axes["fa_thumb_local"]
    t_neutral = _safe_norm(t_neutral - fa_dir * t_neutral.dot(fa_dir))

    # Turning palm toward thumb direction opens palm forward (supination) symmetrically on L/R!
    sgn_sup = 1.0 if fa_dir.dot(p_neutral.cross(t_neutral)) >= 0.0 else -1.0
    desired_twist_rad = math.radians(palm_twist_deg) * sgn_sup

    fa_twist_rad, hand_twist_rad = _split_forearm_twist(desired_twist_rad)

    fa_w3_tw = Matrix.Rotation(fa_twist_rad, 3, fa_dir) @ fa_w3
    _pose_bone_set_world_rot(arm, pb_fa, fa_w3_tw)

    total_twist_rad = fa_twist_rad + hand_twist_rad
    palm_target = (Matrix.Rotation(total_twist_rad, 3, fa_dir) @ p_neutral).normalized()
    thumb_target = (Matrix.Rotation(total_twist_rad, 3, fa_dir) @ t_neutral).normalized()

    wp = math.radians(wrist_pitch_deg)
    wy = math.radians(wrist_yaw_deg)
    fh = (fa_dir + palm_target * math.tan(wp) + thumb_target * math.tan(wy)).normalized()
    ang = math.degrees(math.acos(max(-1.0, min(1.0, fa_dir.dot(fh)))))
    if ang > max_bend_deg:
        rot_ax = _safe_norm(fa_dir.cross(fh), palm_target)
        fh = (Matrix.Rotation(math.radians(max_bend_deg), 3, rot_ax) @ fa_dir).normalized()

    _aim_bone_local_axis_world(
        arm,
        pb_h,
        primary_local_axis=rest_axes["finger_local"],
        primary_target_world=fh,
        hint_local_axis=rest_axes["palm_local"],
        hint_target_world=palm_target,
    )


def _apply_hand_fingers(arm, side, style_name, breath_wave, finger_curl_axes):
    style = FINGER_STYLES[style_name]
    b_mod = 1.0 + 0.07 * breath_wave
    splay = style["splay"]
    spread_map = {"Index": splay, "Middle": 0.2, "Ring": -splay * 0.65, "Pinky": -splay * 1.15}
    for fname in ["Index", "Middle", "Ring", "Pinky"]:
        angles = style[fname]
        for seg in (1, 2, 3):
            bname = f"mixamorig:{side}Hand{fname}{seg}"
            if bname not in arm.pose.bones:
                continue
            pb = arm.pose.bones[bname]
            ax, sgn = finger_curl_axes[bname]
            deg = angles[seg - 1] * b_mod
            q = Quaternion(ax, math.radians(deg * sgn))
            if seg == 1:
                sp_ax = Vector((0.0, 0.0, 1.0)) if abs(ax.x) > 0.5 else Vector((1.0, 0.0, 0.0))
                sp_deg = spread_map[fname] * (1.0 if side == "Left" else -1.0)
                q = Quaternion(sp_ax, math.radians(sp_deg)) @ q
            pb.rotation_mode = "QUATERNION"
            pb.rotation_quaternion = q

    # Thumb natural curve
    t_angles = style["Thumb"]
    for seg in (1, 2, 3):
        bname = f"mixamorig:{side}HandThumb{seg}"
        if bname not in arm.pose.bones:
            continue
        pb = arm.pose.bones[bname]
        ax, sgn = finger_curl_axes[bname]
        deg = t_angles[seg - 1] * b_mod
        pb.rotation_mode = "QUATERNION"
        pb.rotation_quaternion = Quaternion(ax, math.radians(deg * sgn))


def _reset_pose(arm):
    for pb in arm.pose.bones:
        pb.location = Vector((0.0, 0.0, 0.0))
        pb.rotation_mode = "QUATERNION"
        pb.rotation_quaternion = Quaternion((1.0, 0.0, 0.0, 0.0))
        pb.scale = Vector((1.0, 1.0, 1.0))
    bpy.context.view_layer.update()


def _detect_limb_rest_hints(arm):
    """Detect rest-pose anatomical local axes for arm elbow-bend and leg knee-bend."""
    mw = arm.matrix_world
    hints = {}
    for side in ("Left", "Right"):
        # Upper Arm: in Mixamo T-pose, elbow bends toward FRONT (-Y in Blender) when flexing!
        pb_ua = arm.pose.bones[f"mixamorig:{side}Arm"]
        w3 = (mw.to_3x3() @ pb_ua.matrix.to_3x3()).to_quaternion().to_matrix()
        # Local axis closest to world -Y (front) or +Y (back)
        hints[f"{side}Arm_back"] = _safe_norm(w3.inverted() @ Vector((0.0, 1.0, 0.0)))
        hints[f"{side}Arm_up"] = _safe_norm(w3.inverted() @ Vector((0.0, 0.0, 1.0)))

        pb_fa = arm.pose.bones[f"mixamorig:{side}ForeArm"]
        fw3 = (mw.to_3x3() @ pb_fa.matrix.to_3x3()).to_quaternion().to_matrix()
        hints[f"{side}ForeArm_back"] = _safe_norm(fw3.inverted() @ Vector((0.0, 1.0, 0.0)))
        hints[f"{side}ForeArm_up"] = _safe_norm(fw3.inverted() @ Vector((0.0, 0.0, 1.0)))

        # Leg: knee bends BACK (+Y), kneecap points FRONT (-Y)
        pb_ul = arm.pose.bones[f"mixamorig:{side}UpLeg"]
        lw3 = (mw.to_3x3() @ pb_ul.matrix.to_3x3()).to_quaternion().to_matrix()
        hints[f"{side}UpLeg_fwd"] = _safe_norm(lw3.inverted() @ Vector((0.0, -1.0, 0.0)))

        pb_ll = arm.pose.bones[f"mixamorig:{side}Leg"]
        llw3 = (mw.to_3x3() @ pb_ll.matrix.to_3x3()).to_quaternion().to_matrix()
        hints[f"{side}Leg_fwd"] = _safe_norm(llw3.inverted() @ Vector((0.0, -1.0, 0.0)))
    return hints


def _compute_mesh_sole_z(arm, mesh_objs):
    """Evaluate deformed mesh vertices and return minimum Z (sole contact with floor)."""
    if not mesh_objs:
        return 0.0
    deps = bpy.context.evaluated_depsgraph_get()
    min_z = 999.0
    for mo in mesh_objs:
        eval_obj = mo.evaluated_get(deps)
        mesh = eval_obj.to_mesh()
        mw = eval_obj.matrix_world
        for v in mesh.vertices:
            wz = (mw @ v.co).z
            if wz < min_z:
                min_z = wz
        eval_obj.to_mesh_clear()
    return min_z if min_z < 900.0 else 0.0


def _import_class_scene(mesh_file, keep_mesh=True):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.scene.render.fps = FPS
    bpy.context.scene.frame_start = FRAME_START
    bpy.context.scene.frame_end = FRAME_END
    path = os.path.join(MESH_DIR, mesh_file)
    bpy.ops.import_scene.fbx(filepath=path)
    arm = [o for o in bpy.data.objects if o.type == "ARMATURE"][0]
    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    bpy.context.view_layer.update()
    if not keep_mesh:
        for m in list(meshes):
            bpy.data.objects.remove(m, do_unlink=True)
        meshes = []
    return arm, meshes


def _measure_rest_lengths(arm):
    return {
        "L_upper_arm": (_bone_world_head(arm, "mixamorig:LeftForeArm") - _bone_world_head(arm, "mixamorig:LeftArm")).length,
        "L_fore_arm": (_bone_world_head(arm, "mixamorig:LeftHand") - _bone_world_head(arm, "mixamorig:LeftForeArm")).length,
        "R_upper_arm": (_bone_world_head(arm, "mixamorig:RightForeArm") - _bone_world_head(arm, "mixamorig:RightArm")).length,
        "R_fore_arm": (_bone_world_head(arm, "mixamorig:RightHand") - _bone_world_head(arm, "mixamorig:RightForeArm")).length,
        "L_thigh": (_bone_world_head(arm, "mixamorig:LeftLeg") - _bone_world_head(arm, "mixamorig:LeftUpLeg")).length,
        "L_shin": (_bone_world_head(arm, "mixamorig:LeftFoot") - _bone_world_head(arm, "mixamorig:LeftLeg")).length,
        "R_thigh": (_bone_world_head(arm, "mixamorig:RightLeg") - _bone_world_head(arm, "mixamorig:RightUpLeg")).length,
        "R_shin": (_bone_world_head(arm, "mixamorig:RightFoot") - _bone_world_head(arm, "mixamorig:RightLeg")).length,
        "L_foot_rest_z": _bone_world_head(arm, "mixamorig:LeftFoot").z,
        "R_foot_rest_z": _bone_world_head(arm, "mixamorig:RightFoot").z,
    }


def _apply_pose_frame(arm, spec, scale_ratio, rest_len, hand_axes, finger_curl_axes, limb_hints, t_rad, ground_dz=0.0):
    """Apply full Champion-Select pose + breathing harmonics at loop phase t_rad in [0, 2*pi]."""
    _reset_pose(arm)

    yaw_m = _rot_z(spec["yaw"])
    chest_amp, hip_dz_amp, sway_x_amp, head_yaw_amp, head_pitch_amp, cycles = spec["breath"]

    w1 = math.sin(t_rad)
    w1c = math.cos(t_rad) - 1.0  # 0 at t=0 and t=2pi!
    w2 = math.sin(2.0 * t_rad)
    wb = math.sin(cycles * t_rad)  # breathing wave (exact 0 at start & end)
    wb_del = math.sin(cycles * t_rad - 0.55) - math.sin(-0.55)  # zero at 0 and 2pi!

    # 1. Hips (root translation + tilt + subtle breathing sway)
    hx, hy, hz = spec["hip_pos"]
    hip_target_local = Vector((hx + sway_x_amp * w1, hy + 0.004 * w1c, hz - hip_dz_amp * (0.5 - 0.5 * math.cos(cycles * t_rad)))) * scale_ratio
    hip_target_world = yaw_m @ Vector((hip_target_local.x, hip_target_local.y, 0.0))
    hip_target_world.z = hip_target_local.z + ground_dz

    pb_hips = arm.pose.bones["mixamorig:Hips"]
    rest_hip_w = _bone_world_head(arm, "mixamorig:Hips")
    # Convert world delta into hips bone local location
    hip_w3 = (arm.matrix_world.to_3x3() @ pb_hips.matrix.to_3x3()).to_quaternion().to_matrix()
    # Account for bone scale (0.0086 -> divides world meters)
    arm_sc = arm.scale.x
    local_delta = (hip_w3.inverted() @ (hip_target_world - rest_hip_w)) / arm_sc
    pb_hips.location = local_delta
    bpy.context.view_layer.update()

    hp, hr, hyw = spec["hip_tilt"]
    hip_rot = yaw_m @ _euler_world_mat(hp + 0.5 * wb, hr - 0.9 * w1, hyw + 0.8 * w1)
    _pose_bone_rotate_world_delta(arm, pb_hips, hip_rot)

    # 2. Spine / Spine1 / Spine2 (proud open chest + counter-rotation + organic breathing!)
    sp_p, sp_r, sp_y = spec["spine_deg"]
    sp_ratios = [("mixamorig:Spine", 0.30), ("mixamorig:Spine1", 0.34), ("mixamorig:Spine2", 0.36)]
    for bname, frac in sp_ratios:
        pb = arm.pose.bones[bname]
        breath_p = -chest_amp * (0.5 - 0.5 * math.cos(cycles * t_rad)) * frac
        dp = sp_p * frac + breath_p
        dr = sp_r * frac + 0.65 * w1 * frac
        dy = sp_y * frac - 0.85 * w1 * frac
        _pose_bone_rotate_world_delta(arm, pb, yaw_m @ _euler_world_mat(dp, dr, dy) @ yaw_m.inverted())

    # 3. Neck & Head (level regal gaze, counter-stabilized, subtle calm sweep)
    np, nr, ny = spec["neck_deg"]
    hdp, hdr, hdy = spec["head_deg"]
    _pose_bone_rotate_world_delta(
        arm,
        arm.pose.bones["mixamorig:Neck"],
        yaw_m @ _euler_world_mat(np + 0.3 * wb, nr + 0.25 * w1, ny + head_yaw_amp * 0.4 * w1) @ yaw_m.inverted(),
    )
    _pose_bone_rotate_world_delta(
        arm,
        arm.pose.bones["mixamorig:Head"],
        yaw_m @ _euler_world_mat(hdp + head_pitch_amp * w2 * 0.5 + 0.4 * wb, hdr + 0.35 * w1, hdy + head_yaw_amp * 0.6 * w1) @ yaw_m.inverted(),
    )

    # 4. Clavicles (dropped relaxed shoulders + tiny breathing lift!)
    for side, key in (("Left", "l_clav"), ("Right", "r_clav")):
        shrug, fwd = spec[key]
        sgn = 1.0 if side == "Left" else -1.0
        # Shrug: around world Y tilts Left shoulder (+X) UP for -roll, Right shoulder (-X) UP for +roll
        shrug_cur = shrug + 1.4 * (0.5 - 0.5 * math.cos(cycles * t_rad))
        roll_world = -shrug_cur * sgn
        yaw_world = fwd * sgn
        _pose_bone_rotate_world_delta(
            arm,
            arm.pose.bones[f"mixamorig:{side}Shoulder"],
            yaw_m @ _euler_world_mat(0.0, roll_world, yaw_world) @ yaw_m.inverted(),
        )

    # 5. Legs — Exact Analytical 2-Bone IK with FIXED world-space feet (0.000mm slide!)
    for side, key in (("Left", "l_foot"), ("Right", "r_foot")):
        fx, fy, toe_yaw = spec[key]
        foot_z = rest_len["L_foot_rest_z" if side == "Left" else "R_foot_rest_z"] + ground_dz
        foot_pos = yaw_m @ Vector((fx * scale_ratio, fy * scale_ratio, 0.0))
        foot_pos.z = foot_z

        hip_j = _bone_world_head(arm, f"mixamorig:{side}UpLeg")
        l1 = rest_len["L_thigh" if side == "Left" else "R_thigh"]
        l2 = rest_len["L_shin" if side == "Left" else "R_shin"]
        # Knee bends forward along character facing (-Y) with slight outward splay matching toe_yaw
        knee_pole = (yaw_m @ _rot_z(toe_yaw * 0.7) @ Vector((0.0, -1.0, 0.0))).normalized()
        knee_pos, foot_clamped = _solve_2bone_mid(hip_j, foot_pos, l1, l2, knee_pole, min_bend_deg=2.0, max_bend_deg=45.0)

        _aim_bone_world(
            arm,
            arm.pose.bones[f"mixamorig:{side}UpLeg"],
            knee_pos - hip_j,
            hint_dir=knee_pole,
            hint_local_axis=limb_hints[f"{side}UpLeg_fwd"],
        )
        _aim_bone_world(
            arm,
            arm.pose.bones[f"mixamorig:{side}Leg"],
            foot_clamped - knee_pos,
            hint_dir=knee_pole,
            hint_local_axis=limb_hints[f"{side}Leg_fwd"],
        )
        # Keep foot completely flat on floor (exact toe yaw orientation, zero pitch/roll tilt!)
        pb_foot = arm.pose.bones[f"mixamorig:{side}Foot"]
        pb_toe = arm.pose.bones[f"mixamorig:{side}ToeBase"]
        # Reset foot rotation relative to world rest orientation by setting world rot = rot_z(yaw+toe_yaw) * rest_foot_rot
        mw3 = arm.matrix_world.to_3x3()
        rest_f_mat = (mw3 @ pb_foot.bone.matrix_local.to_3x3()).to_quaternion().to_matrix()
        target_f_mat = _rot_z(spec["yaw"] + toe_yaw) @ rest_f_mat
        _pose_bone_set_world_rot(arm, pb_foot, target_f_mat)
        # Ensure toe base is perfectly level too
        rest_t_mat = (mw3 @ pb_toe.bone.matrix_local.to_3x3()).to_quaternion().to_matrix()
        _pose_bone_set_world_rot(arm, pb_toe, _rot_z(spec["yaw"] + toe_yaw) @ rest_t_mat)

    # 6. Arms — Anatomical Angle Targeting + 2-Bone IK + 65%/35% Twist Split + Natural Fingers
    for side, key in (("Left", "l_arm"), ("Right", "r_arm")):
        aspec = spec[key]
        p_amp, s_amp, e_amp, t_amp = aspec["anim_amp"]
        # Delayed smooth breathing wave (exact 0 at t=0 and t=2pi!)
        ua_pitch = max(-6.5, min(20.0, aspec["ua_pitch"] + p_amp * wb_del * 0.5))
        ua_splay = max(10.5, min(23.0, aspec["ua_splay"] + s_amp * wb_del * 0.5))
        elbow_deg = max(11.0, min(26.0, aspec["elbow_deg"] + e_amp * wb_del * 0.5))
        palm_twist = aspec["palm_twist_deg"] + t_amp * wb_del * 0.5

        sh_j = _bone_world_head(arm, f"mixamorig:{side}Arm")
        l1 = rest_len["L_upper_arm" if side == "Left" else "R_upper_arm"]
        l2 = rest_len["L_fore_arm" if side == "Left" else "R_fore_arm"]
        hand_pos, pole = _compute_anatomical_arm_target(
            sh_j, l1, l2, yaw_m, side, ua_pitch, ua_splay, elbow_deg, aspec["pole"]
        )
        elbow_pos, hand_clamped = _solve_2bone_mid(
            sh_j, hand_pos, l1, l2, pole, min_bend_deg=10.5, max_bend_deg=26.5
        )

        # In anatomical arm flexion, the back of the elbow points toward `elbow_pos - chord_mid`.
        chord_mid = (sh_j + hand_clamped) * 0.5
        elbow_back = _safe_norm(elbow_pos - chord_mid, pole)

        _aim_bone_world(
            arm,
            arm.pose.bones[f"mixamorig:{side}Arm"],
            elbow_pos - sh_j,
            hint_dir=elbow_back,
            hint_local_axis=limb_hints[f"{side}Arm_back"],
        )
        forearm_dir = _safe_norm(hand_clamped - elbow_pos)

        # Solve ForeArm twist (65%, clamped +-35 deg) + Hand twist (<= 15 deg) + wrist bend (<= 11.5 deg)
        _orient_forearm_and_hand_world(
            arm,
            side,
            forearm_dir,
            elbow_back,
            limb_hints,
            hand_axes[side],
            palm_twist_deg=palm_twist,
            wrist_pitch_deg=aspec["wrist_pitch_deg"],
            wrist_yaw_deg=aspec["wrist_yaw_deg"],
            max_bend_deg=11.5,
        )

        # Sculpt natural breathing fingers
        _apply_hand_fingers(arm, side, aspec["style"], wb, finger_curl_axes[side])


def _prepare_rig_analysis(arm):
    """Detect rest lengths, hand axes, limb hints, and finger curl signs in rest pose."""
    _reset_pose(arm)
    rest_len = _measure_rest_lengths(arm)
    hand_axes = {
        "Left": _detect_hand_rest_axes(arm, "Left"),
        "Right": _detect_hand_rest_axes(arm, "Right"),
    }
    limb_hints = _detect_limb_rest_hints(arm)

    # Convert palm_local to world rest direction to detect exact curl axis/sign for each finger bone
    mw3 = arm.matrix_world.to_3x3()
    finger_curl_axes = {"Left": {}, "Right": {}}
    for side in ("Left", "Right"):
        pb_h = arm.pose.bones[f"mixamorig:{side}Hand"]
        hw3 = (mw3 @ pb_h.matrix.to_3x3()).to_quaternion().to_matrix()
        palm_w = _safe_norm(hw3 @ hand_axes[side]["palm_local"])
        fdir_w = _safe_norm(hw3 @ hand_axes[side]["finger_local"])
        for fname in ("Index", "Middle", "Ring", "Pinky", "Thumb"):
            for seg in (1, 2, 3):
                bname = f"mixamorig:{side}Hand{fname}{seg}"
                if bname in arm.pose.bones:
                    p_target = palm_w if fname != "Thumb" else _safe_norm(palm_w * 0.7 + (hw3 @ (-hand_axes[side]["thumb_local"])) * 0.5)
                    finger_curl_axes[side][bname] = _detect_finger_curl_sign(arm, arm.pose.bones[bname], p_target, fdir_w)
    return rest_len, hand_axes, limb_hints, finger_curl_axes


def _vec_ang_deg(a, b):
    if a.length < 1e-6 or b.length < 1e-6:
        return 0.0
    d = max(-1.0, min(1.0, a.normalized().dot(b.normalized())))
    return math.degrees(math.acos(d))


def _swing_twist_angle_deg(q, local_axis):
    """Exact signed twist angle (deg) of quaternion q around unit local_axis."""
    ax = _safe_norm(local_axis)
    v = Vector((q.x, q.y, q.z))
    proj = ax * v.dot(ax)
    qt = Quaternion((q.w, proj.x, proj.y, proj.z))
    if qt.magnitude < 1e-8:
        return 0.0
    qt.normalize()
    if qt.w < 0.0:
        qt.negate()
    ang = math.degrees(2.0 * math.atan2(proj.dot(ax) * (1.0 if q.w >= 0.0 else -1.0), abs(q.w)))
    # Normalize to [-180, 180]
    while ang > 180.0:
        ang -= 360.0
    while ang < -180.0:
        ang += 360.0
    return ang


def _audit_current_pose(arm, meshes, hand_axes, yaw_deg=0.0):
    inv_yaw = _rot_z(-yaw_deg)
    mw3 = arm.matrix_world.to_3x3()

    lsh = _bone_world_head(arm, "mixamorig:LeftArm")
    rsh = _bone_world_head(arm, "mixamorig:RightArm")
    le = _bone_world_head(arm, "mixamorig:LeftForeArm")
    re = _bone_world_head(arm, "mixamorig:RightForeArm")
    lh = _bone_world_head(arm, "mixamorig:LeftHand")
    rh = _bone_world_head(arm, "mixamorig:RightHand")
    lm = _bone_world_head(arm, "mixamorig:LeftHandMiddle1")
    rm = _bone_world_head(arm, "mixamorig:RightHandMiddle1")
    lf = _bone_world_head(arm, "mixamorig:LeftFoot")
    rf = _bone_world_head(arm, "mixamorig:RightFoot")
    head_z = _bone_world_head(arm, "mixamorig:Head").z

    l_elb = _vec_ang_deg(le - lsh, lh - le)
    r_elb = _vec_ang_deg(re - rsh, rh - re)
    l_wrist = _vec_ang_deg(lh - le, lm - lh)
    r_wrist = _vec_ang_deg(rh - re, rm - rh)

    out = {
        "l_sh_z": lsh.z,
        "r_sh_z": rsh.z,
        "l_hnd_z": lh.z,
        "r_hnd_z": rh.z,
        "head_z": head_z,
        "l_elb": l_elb,
        "r_elb": r_elb,
        "l_wrist": l_wrist,
        "r_wrist": r_wrist,
        "l_foot": lf.copy(),
        "r_foot": rf.copy(),
        "sole_z": _compute_mesh_sole_z(arm, meshes),
    }

    for side, pfx, sgn, sh, el, hd in (
        ("Left", "l", 1.0, lsh, le, lh),
        ("Right", "r", -1.0, rsh, re, rh),
    ):
        ua_c = _safe_norm(inv_yaw @ (el - sh))
        fa_c = _safe_norm(inv_yaw @ (hd - el))
        hd_c = inv_yaw @ (hd - _bone_world_head(arm, "mixamorig:Hips"))
        down_z = max(1e-4, -ua_c.z)
        out[f"{pfx}_splay"] = math.degrees(math.atan2(sgn * ua_c.x, down_z))
        out[f"{pfx}_pitch"] = math.degrees(math.atan2(-ua_c.y, down_z))
        out[f"{pfx}_cross"] = (sgn * hd_c.x) < 0.08

        # World-space ForeArm->Hand relative twist around forearm longitudinal axis
        fa_dir = _safe_norm(hd - el)
        pb_fa = arm.pose.bones[f"mixamorig:{side}ForeArm"]
        pb_h = arm.pose.bones[f"mixamorig:{side}Hand"]
        fa_w3 = (mw3 @ pb_fa.matrix.to_3x3()).to_quaternion().to_matrix()
        h_w3 = (mw3 @ pb_h.matrix.to_3x3()).to_quaternion().to_matrix()
        p_fa = _safe_norm((fa_w3 @ hand_axes[side]["fa_palm_local"]) - fa_dir * (fa_w3 @ hand_axes[side]["fa_palm_local"]).dot(fa_dir))
        p_h = _safe_norm((h_w3 @ hand_axes[side]["palm_local"]) - fa_dir * (h_w3 @ hand_axes[side]["palm_local"]).dot(fa_dir))
        tw_w = math.degrees(math.atan2(fa_dir.dot(p_fa.cross(p_h)), max(-1.0, min(1.0, p_fa.dot(p_h)))))
        out[f"{pfx}_wr_tw"] = tw_w

        # ForeArm axial twist relative to UpperArm elbow-hinge frame (back of elbow!)
        pb_ua = arm.pose.bones[f"mixamorig:{side}Arm"]
        chord_mid = (sh + hd) * 0.5
        eb = _safe_norm(el - chord_mid, inv_yaw.inverted() @ Vector((sgn * 0.4, 0.9, -0.15)))
        eb_p = _safe_norm(eb - fa_dir * eb.dot(fa_dir))
        fa_back_axis = (mw3 @ pb_fa.bone.matrix_local.to_3x3()).to_quaternion().to_matrix().inverted() @ Vector((0.0, 1.0, 0.0))
        fa_back_cur = _safe_norm((fa_w3 @ fa_back_axis) - fa_dir * (fa_w3 @ fa_back_axis).dot(fa_dir))
        fa_tw = math.degrees(math.atan2(fa_dir.dot(eb_p.cross(fa_back_cur)), max(-1.0, min(1.0, eb_p.dot(fa_back_cur)))))
        out[f"{pfx}_fa_tw"] = fa_tw
        out[f"{pfx}_hd_q_tw"] = _swing_twist_angle_deg(pb_h.rotation_quaternion, hand_axes[side]["finger_local"])
        out[f"{pfx}_fa_q_tw"] = _swing_twist_angle_deg(pb_fa.rotation_quaternion, Vector((0.0, 1.0, 0.0)))
        out[f"{pfx}_fa_out"] = math.degrees(math.atan2(sgn * fa_c.x, max(1e-4, -fa_c.z)))

    return out


def build_and_export_class(idx, cid, label, mesh_file):
    """Build exact 204-frame looping idle on real class armature, verify metrics, export armature-only FBX."""
    arm, meshes = _import_class_scene(mesh_file, keep_mesh=True)
    scale_ratio = arm.scale.x / REF_SCALE
    rest_len, hand_axes, limb_hints, finger_curl_axes = _prepare_rig_analysis(arm)
    spec = POSE_SPECS[cid]

    # Measure exact deformed mesh sole Z at frame 1 so soles sit squarely at Z = 0.000m!
    _apply_pose_frame(arm, spec, scale_ratio, rest_len, hand_axes, finger_curl_axes, limb_hints, 0.0, ground_dz=0.0)
    raw_sole = _compute_mesh_sole_z(arm, meshes)
    ground_dz = -raw_sole

    # Pause Armature modifiers during the 204-frame bake so view_layer.update() doesn't re-skin 20k verts 4,000+ times!
    arm_mods = []
    for m in meshes:
        for mod in m.modifiers:
            if mod.type == "ARMATURE":
                arm_mods.append((mod, mod.show_viewport))
                mod.show_viewport = False

    # Author action across frames 1..204 (exact loop: t=0 at F1, t=2*pi at F204!)
    arm.animation_data_create()
    action = bpy.data.actions.new(name="Scene")
    arm.animation_data.action = action

    frame_rots_1 = None
    frame_locs_1 = None
    lfts, rfts = [], []
    a_mid = None
    pk = {
        "elb": 0.0,
        "min_elb": 180.0,
        "wr_bend": 0.0,
        "wr_tw": 0.0,
        "fa_tw": 0.0,
        "min_splay": 180.0,
        "max_splay": -180.0,
        "min_pitch": 180.0,
        "max_pitch": -180.0,
        "cross": 0,
    }
    mid_frame = (FRAME_START + FRAME_END) // 2

    for f in range(FRAME_START, FRAME_END + 1):
        bpy.context.scene.frame_set(f)
        t_rad = ((f - FRAME_START) / float(FRAME_END - FRAME_START)) * (2.0 * math.pi)
        # Snap exact 2*pi endpoint back to 0.0 so floating-point sin/cos gives EXACT F1 == F204!
        if f == FRAME_END:
            t_rad = 0.0
        _apply_pose_frame(arm, spec, scale_ratio, rest_len, hand_axes, finger_curl_axes, limb_hints, t_rad, ground_dz=ground_dz)

        for pb in arm.pose.bones:
            pb.keyframe_insert(data_path="rotation_quaternion", frame=f)
            if pb.name == "mixamorig:Hips":
                pb.keyframe_insert(data_path="location", frame=f)

        af = _audit_current_pose(arm, [], hand_axes, yaw_deg=spec["yaw"])
        pk["elb"] = max(pk["elb"], af["l_elb"], af["r_elb"])
        pk["min_elb"] = min(pk["min_elb"], af["l_elb"], af["r_elb"])
        pk["wr_bend"] = max(pk["wr_bend"], af["l_wrist"], af["r_wrist"])
        pk["wr_tw"] = max(pk["wr_tw"], abs(af["l_wr_tw"]), abs(af["r_wr_tw"]))
        pk["fa_tw"] = max(pk["fa_tw"], abs(af["l_fa_tw"]), abs(af["r_fa_tw"]))
        pk["min_splay"] = min(pk["min_splay"], af["l_splay"], af["r_splay"])
        pk["max_splay"] = max(pk["max_splay"], af["l_splay"], af["r_splay"])
        pk["min_pitch"] = min(pk["min_pitch"], af["l_pitch"], af["r_pitch"])
        pk["max_pitch"] = max(pk["max_pitch"], af["l_pitch"], af["r_pitch"])
        if af["l_cross"] or af["r_cross"]:
            pk["cross"] += 1

        if f == FRAME_START:
            frame_rots_1 = {pb.name: pb.rotation_quaternion.copy() for pb in arm.pose.bones}
            frame_locs_1 = {pb.name: pb.location.copy() for pb in arm.pose.bones}
        if f == mid_frame:
            a_mid = af
        if f in (1, 68, 136, 204):
            lfts.append(_bone_world_head(arm, "mixamorig:LeftFoot").copy())
            rfts.append(_bone_world_head(arm, "mixamorig:RightFoot").copy())

    # Make keyframes linear cleanly (no overshoot between baked 30fps samples!)
    for fc in action.fcurves:
        for kp in fc.keyframe_points:
            kp.interpolation = "LINEAR"

    # Compute exact loop seam error (F1 vs F204)
    seam_rot_deg = max(
        math.degrees(frame_rots_1[pb.name].rotation_difference(pb.rotation_quaternion).angle)
        for pb in arm.pose.bones
    )
    seam_loc_m = max(
        (frame_locs_1[pb.name] - pb.location).length
        for pb in arm.pose.bones
    )
    foot_slide_mm = max(
        max((p - lfts[0]).length for p in lfts),
        max((p - rfts[0]).length for p in rfts),
    ) * 1000.0

    # Re-enable Armature modifiers briefly to audit real deformed sole Z on frames 1, 68, 136, 204
    for mod, prev in arm_mods:
        mod.show_viewport = prev
    sole_zs = []
    for f in (1, 68, 136, 204):
        bpy.context.scene.frame_set(f)
        bpy.context.view_layer.update()
        sole_zs.append(_compute_mesh_sole_z(arm, meshes))

    metrics = {
        "idx": idx,
        "classId": cid,
        "label": label,
        "mesh": mesh_file,
        "scale": round(arm.scale.x, 5),
        "frames": f"{FRAME_START}..{FRAME_END}",
        "fps": FPS,
        "seam_rot_deg": round(seam_rot_deg, 6),
        "seam_loc_mm": round(seam_loc_m * 1000.0, 6),
        "foot_slide_mm": round(foot_slide_mm, 4),
        "sole_min_z_mm": round(min(sole_zs) * 1000.0, 3),
        "mid_l_elb": round(a_mid["l_elb"], 1),
        "mid_r_elb": round(a_mid["r_elb"], 1),
        "pk_elb": round(pk["elb"], 1),
        "min_elb": round(pk["min_elb"], 1),
        "mid_l_wr": round(a_mid["l_wrist"], 1),
        "mid_r_wr": round(a_mid["r_wrist"], 1),
        "pk_wr": round(pk["wr_bend"], 1),
        "mid_l_wr_tw": round(a_mid["l_wr_tw"], 1),
        "mid_r_wr_tw": round(a_mid["r_wr_tw"], 1),
        "pk_wr_tw": round(pk["wr_tw"], 1),
        "mid_l_fa_tw": round(a_mid["l_fa_tw"], 1),
        "mid_r_fa_tw": round(a_mid["r_fa_tw"], 1),
        "pk_fa_tw": round(pk["fa_tw"], 1),
        "mid_l_splay": round(a_mid["l_splay"], 1),
        "mid_r_splay": round(a_mid["r_splay"], 1),
        "min_splay": round(pk["min_splay"], 1),
        "max_splay": round(pk["max_splay"], 1),
        "mid_l_pitch": round(a_mid["l_pitch"], 1),
        "mid_r_pitch": round(a_mid["r_pitch"], 1),
        "min_pitch": round(pk["min_pitch"], 1),
        "max_pitch": round(pk["max_pitch"], 1),
        "cross_frames": pk["cross"],
        "l_hnd_vs_sh_m": round(a_mid["l_hnd_z"] - a_mid["l_sh_z"], 3),
        "r_hnd_vs_sh_m": round(a_mid["r_hnd_z"] - a_mid["r_sh_z"], 3),
        "stance_w_m": round((lfts[0] - rfts[0]).xy.length, 3),
    }

    # Remove mesh before exporting animation-only FBX (matches existing Idle_Authored_*.fbx structure!)
    for m in list(meshes):
        bpy.data.objects.remove(m, do_unlink=True)

    # CRITICAL Blender 4.0.2 fix:
    # Exporting an ARMATURE-only FBX while an action is active bakes the current pose into the
    # armature's static LclRotation (corrupting the rest frame so Unity/Blender mount it as T-pose!).
    # Resetting pose bones to identity with active action cleared + fake_user + bake_anim_use_all_actions=True
    # keeps the exact rest frame AND exports every baked keyframe cleanly!
    action.use_fake_user = True
    action.name = "Scene"
    arm.animation_data.action = None
    for other_act in list(bpy.data.actions):
        if other_act != action:
            bpy.data.actions.remove(other_act, do_unlink=True)
    _reset_pose(arm)
    bpy.context.scene.frame_set(FRAME_START)
    bpy.context.view_layer.update()

    bpy.ops.object.select_all(action="DESELECT")
    arm.select_set(True)
    bpy.context.view_layer.objects.active = arm

    out_fbx = os.path.join(ANIM_DIR, f"Idle_Authored_{cid}.fbx")
    import io_scene_fbx.export_fbx_bin as efb

    orig_anim_fn = efb.fbx_animations_do

    def _scene_take_wrapper(scene_data, ref_id, f_start, f_end, start_zero, objects=None, force_keep=False):
        return orig_anim_fn(scene_data, None, f_start, f_end, False, objects=objects, force_keep=True)

    efb.fbx_animations_do = _scene_take_wrapper
    try:
        bpy.ops.export_scene.fbx(
            filepath=out_fbx,
            use_selection=True,
            object_types={"ARMATURE"},
            use_armature_deform_only=False,
            add_leaf_bones=False,
            bake_anim=True,
            bake_anim_use_all_bones=True,
            bake_anim_use_nla_strips=False,
            bake_anim_use_all_actions=True,
            bake_anim_force_startend_keying=True,
            bake_anim_step=1.0,
            bake_anim_simplify_factor=0.0,
            axis_forward="-Z",
            axis_up="Y",
            apply_unit_scale=True,
            bake_space_transform=False,
        )
    finally:
        efb.fbx_animations_do = orig_anim_fn
    metrics["fbx_bytes"] = os.path.getsize(out_fbx)
    return metrics


def _setup_studio_scene(scene, tile_w, tile_h, samples=10):
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = samples
    scene.cycles.use_adaptive_sampling = True
    scene.cycles.adaptive_threshold = 0.06
    scene.cycles.use_denoising = False
    scene.cycles.max_bounces = 1
    scene.cycles.diffuse_bounces = 1
    scene.cycles.glossy_bounces = 1
    scene.cycles.transparent_max_bounces = 1
    scene.render.resolution_x = tile_w
    scene.render.resolution_y = tile_h
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = "PNG"
    scene.render.film_transparent = False
    scene.view_settings.view_transform = "Standard"
    scene.view_settings.look = "None"
    scene.view_settings.exposure = -0.10

    # Clean deep slate-blue studio world
    world = bpy.data.worlds.new("StudioWorld")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs[0].default_value = (0.055, 0.080, 0.130, 1.0)
        bg.inputs[1].default_value = 1.15

    # Ground disc pedestal
    bpy.ops.mesh.primitive_cylinder_add(vertices=48, radius=0.46, depth=0.024, location=(0.0, 0.0, -0.012))
    disc = bpy.context.active_object
    mat_disc = bpy.data.materials.new("PedestalMat")
    mat_disc.use_nodes = True
    bsdf = mat_disc.node_tree.nodes.get("Principled BSDF")
    bsdf.inputs["Base Color"].default_value = (0.14, 0.19, 0.28, 1.0)
    bsdf.inputs["Roughness"].default_value = 0.50
    bsdf.inputs["Metallic"].default_value = 0.20
    disc.data.materials.append(mat_disc)

    # Balanced 4-point studio lighting so Front, Right Side, and Back are all crisp!
    def add_area(name, loc, target, energy, size, color):
        ldata = bpy.data.lights.new(name=name, type="AREA")
        ldata.energy = energy
        ldata.size = size
        ldata.color = color
        lobj = bpy.data.objects.new(name, ldata)
        scene.collection.objects.link(lobj)
        lobj.location = Vector(loc)
        direction = Vector(target) - Vector(loc)
        lobj.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()

    add_area("KeyFront", (-1.8, -2.5, 2.55), (0.0, 0.0, 1.0), 110.0, 2.2, (1.0, 0.96, 0.92))
    add_area("FillLeft", (2.4, -1.5, 1.8), (0.0, 0.0, 1.0), 75.0, 2.6, (0.80, 0.88, 1.0))
    add_area("KeyRight", (-2.8, 0.4, 1.85), (0.0, 0.0, 1.0), 90.0, 2.2, (0.95, 0.96, 1.0))
    add_area("RimBack", (0.8, 2.6, 2.25), (0.0, 0.0, 1.05), 115.0, 2.2, (0.84, 0.92, 1.0))

    cdata = bpy.data.cameras.new("Cam")
    cdata.lens = 50.0
    cam = bpy.data.objects.new("Cam", cdata)
    scene.collection.objects.link(cam)
    cam.location = Vector((0.0, -3.55, 1.02))
    direction = Vector((0.0, 0.0, 0.97)) - cam.location
    cam.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()
    scene.camera = cam


def _set_camera_view(cam, cam_pos, target=(0.0, 0.0, 0.97)):
    cam.location = Vector(cam_pos)
    direction = Vector(target) - cam.location
    cam.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()


def _apply_clean_clay_mat(meshes):
    """Apply crisp satin-cool studio clay material so silhouette, elbows, wrists, fingers pop razor-sharp!"""
    mat = bpy.data.materials.new("StudioClay")
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    bsdf.inputs["Base Color"].default_value = (0.68, 0.74, 0.82, 1.0)
    bsdf.inputs["Roughness"].default_value = 0.44
    bsdf.inputs["Metallic"].default_value = 0.08
    for m in meshes:
        m.data.materials.clear()
        m.data.materials.append(mat)


def _apply_albedo_if_available(meshes, mesh_file):
    """Bind Classes/Textures/<Stem>_albedo.png (and _face_albedo.png if present) directly in-memory."""
    base = os.path.splitext(mesh_file)[0]
    alb = os.path.join(TEX_DIR, f"{base}_albedo.png")
    face_alb = os.path.join(TEX_DIR, f"{base}_face_albedo.png")
    if not os.path.exists(alb):
        _apply_clean_clay_mat(meshes)
        return

    def _make_mat(name, path):
        mat = bpy.data.materials.new(name)
        mat.use_nodes = True
        nt = mat.node_tree
        bsdf = nt.nodes.get("Principled BSDF")
        tex = nt.nodes.new("ShaderNodeTexImage")
        tex.image = bpy.data.images.load(path, check_existing=True)
        nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
        bsdf.inputs["Roughness"].default_value = 0.52
        bsdf.inputs["Metallic"].default_value = 0.10
        return mat

    mat_body = _make_mat(f"Mat_{base}", alb)
    mat_face = _make_mat(f"Mat_{base}_face", face_alb) if os.path.exists(face_alb) else None

    for m in meshes:
        if mat_face is not None and len(m.data.materials) > 0:
            orig_names = [ms.name if ms else "" for ms in m.data.materials]
            m.data.materials.clear()
            for on in orig_names:
                m.data.materials.append(mat_face if "face" in on.lower() else mat_body)
        else:
            m.data.materials.clear()
            m.data.materials.append(mat_body)


def render_contact_sheet(out_png, only_ids=None, use_textures=True, views=3):
    """Render all 23 classes mounted with their actual exported Idle_Authored_*.fbx clips."""
    from PIL import Image, ImageDraw, ImageFont

    selected = [c for c in CLASSES if only_ids is None or c[1] in only_ids]
    mid_frame = (FRAME_START + FRAME_END) // 2

    if views == 3:
        tile_w, tile_h = 200, 320
        panel_w = tile_w * 3
        panel_h = tile_h
        cols = 4
        view_defs = [
            ("F", (0.0, -3.55, 1.00)),
            ("R", (-3.55, 0.0, 1.00)),
            ("B", (0.0, 3.55, 1.00)),
        ]
    else:
        tile_w, tile_h = 340, 440
        panel_w = tile_w
        panel_h = tile_h
        cols = 6
        view_defs = [("F", (0.0, -3.55, 1.00))]

    rows = (len(selected) + cols - 1) // cols
    tmpdir = tempfile.mkdtemp(prefix="pd_class_idles_qa_")
    panels = []

    try:
        for idx, cid, label, mesh_file in selected:
            bpy.ops.wm.read_factory_settings(use_empty=True)
            bpy.ops.import_scene.fbx(filepath=os.path.join(MESH_DIR, mesh_file))
            mesh_arm = [o for o in bpy.data.objects if o.type == "ARMATURE"][0]
            meshes = [o for o in bpy.data.objects if o.type == "MESH"]

            clip_fbx = os.path.join(ANIM_DIR, f"Idle_Authored_{cid}.fbx")
            bpy.ops.import_scene.fbx(filepath=clip_fbx, anim_offset=0.0)
            clip_arms = [o for o in bpy.data.objects if o.type == "ARMATURE" and o != mesh_arm]
            if clip_arms:
                ca = clip_arms[0]
                if ca.animation_data and ca.animation_data.action:
                    mesh_arm.animation_data_create()
                    mesh_arm.animation_data.action = ca.animation_data.action
                bpy.data.objects.remove(ca, do_unlink=True)

            bpy.context.scene.frame_set(mid_frame)
            bpy.context.view_layer.update()

            if use_textures:
                _apply_albedo_if_available(meshes, mesh_file)
            else:
                _apply_clean_clay_mat(meshes)

            _setup_studio_scene(bpy.context.scene, tile_w, tile_h, samples=10 if views == 3 else 14)
            cam = bpy.context.scene.camera
            vpaths = []
            for vtag, cpos in view_defs:
                _set_camera_view(cam, cpos, target=(0.0, 0.0, 0.96))
                tp = os.path.join(tmpdir, f"{idx}_{cid}_{vtag}.png")
                bpy.context.scene.render.filepath = tp
                bpy.ops.render.render(write_still=True)
                vpaths.append((vtag, tp))
            panels.append((idx, cid, label, vpaths))

        pad = 10
        header_h = 56
        sheet_w = cols * panel_w + (cols + 1) * pad
        sheet_h = header_h + rows * (panel_h + 26) + (rows + 1) * pad
        sheet = Image.new("RGB", (sheet_w, sheet_h), (12, 18, 30))
        draw = ImageDraw.Draw(sheet)

        try:
            font_hdr = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 26)
            font_lbl = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 14)
            font_sub = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf", 11)
        except Exception:
            font_hdr = font_lbl = font_sub = ImageFont.load_default()

        title_txt = (
            f"PLANET DISCOVER — 23 CLASS IDLES AFTER FIX (FRONT / RIGHT SIDE / BACK · f{mid_frame} · BLENDER 4.0.2)"
            if views == 3
            else f"PLANET DISCOVER — 23 CLASS IDLES AFTER FIX (FRONT · f{mid_frame} · BLENDER 4.0.2)"
        )
        draw.text((pad + 6, 14), title_txt, fill=(228, 240, 255), font=font_hdr)

        for i, (idx, cid, label, vpaths) in enumerate(panels):
            r = i // cols
            c = i % cols
            px = pad + c * (panel_w + pad)
            py = header_h + pad + r * (panel_h + 26 + pad)
            # Label header bar
            draw.rectangle([px, py, px + panel_w - 1, py + 24], fill=(16, 26, 44))
            draw.text((px + 8, py + 5), f"{idx} {label}  ({cid})", fill=(238, 246, 255), font=font_lbl)
            for j, (vtag, tp) in enumerate(vpaths):
                im = Image.open(tp).convert("RGB")
                tx = px + j * tile_w
                ty = py + 24
                sheet.paste(im, (tx, ty))
                draw.rectangle([tx + 2, ty + 2, tx + 22, ty + 18], fill=(10, 16, 28))
                draw.text((tx + 7, ty + 4), vtag, fill=(155, 208, 255), font=font_sub)
            draw.rectangle([px, py, px + panel_w - 1, py + panel_h + 24 - 1], outline=(70, 118, 178), width=2)

        os.makedirs(os.path.dirname(os.path.abspath(out_png)), exist_ok=True)
        sheet.save(out_png)
        print(f"[QA SHEET] Saved {out_png} ({sheet_w}x{sheet_h}, {len(panels)} classes x {views} views)", flush=True)
    finally:
        for _, _, _, vpaths in panels:
            for _, p in vpaths:
                try:
                    os.remove(p)
                except OSError:
                    pass
        try:
            for rem in os.listdir(tmpdir):
                os.remove(os.path.join(tmpdir, rem))
            os.rmdir(tmpdir)
        except OSError:
            pass


def main():
    argv = sys.argv
    if "--" in argv:
        argv = argv[argv.index("--") + 1:]
    else:
        argv = []

    ap = argparse.ArgumentParser()
    ap.add_argument("--build", action="store_true")
    ap.add_argument("--render", type=str, default="")
    ap.add_argument("--audit-json", type=str, default="")
    ap.add_argument("--only", type=str, default="")
    ap.add_argument("--textured", action="store_true")
    ap.add_argument("--views", type=int, default=3)
    args = ap.parse_args(argv)

    only_ids = set(x.strip() for x in args.only.split(",") if x.strip()) if args.only else None

    if args.build:
        results = []
        for idx, cid, label, mesh_file in CLASSES:
            if only_ids is not None and cid not in only_ids:
                continue
            m = build_and_export_class(idx, cid, label, mesh_file)
            results.append(m)
            flag = "OK"
            if m["seam_rot_deg"] > 0.001 or m["foot_slide_mm"] > 0.05:
                flag = "FAIL_LOOP"
            elif m["pk_elb"] > 30.0 or m["min_elb"] < 8.0:
                flag = "FAIL_ELB"
            elif m["pk_wr"] > 14.0 or m["pk_wr_tw"] > 18.0:
                flag = "FAIL_WRIST"
            elif m["min_splay"] < 6.0 or m["max_splay"] > 26.0 or m["cross_frames"] > 0:
                flag = "FAIL_SPLAY"
            elif m["min_pitch"] < -8.0 or m["max_pitch"] > 22.0:
                flag = "FAIL_PITCH"
            print(
                f"[{flag}] {idx} {cid:19s} | seam={m['seam_rot_deg']:.5f}d | sld={m['foot_slide_mm']:.3f}mm "
                f"| sole={m['sole_min_z_mm']:+.1f}mm | elb={m['mid_l_elb']:4.1f}/{m['mid_r_elb']:4.1f}(pk{m['pk_elb']:4.1f}) "
                f"| faTw={m['mid_l_fa_tw']:+5.1f}/{m['mid_r_fa_tw']:+5.1f} | wr={m['pk_wr']:4.1f}/tw{m['pk_wr_tw']:4.1f} "
                f"| sp={m['min_splay']:4.1f}..{m['max_splay']:4.1f} | pi={m['min_pitch']:+5.1f}..{m['max_pitch']:+5.1f} | x={m['cross_frames']}",
                flush=True,
            )
        if args.audit_json:
            os.makedirs(os.path.dirname(os.path.abspath(args.audit_json)), exist_ok=True)
            with open(args.audit_json, "w", encoding="utf-8") as fp:
                json.dump(results, fp, indent=2, ensure_ascii=False)
            print(f"[AUDIT] Wrote {args.audit_json}", flush=True)

    if args.render:
        render_contact_sheet(args.render, only_ids=only_ids, use_textures=args.textured, views=args.views)


if __name__ == "__main__":
    main()
