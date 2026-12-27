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
# Coordinates are defined for REF_SCALE=0.0086 (Hips~0.845, Shoulder~1.318) and auto-scaled
# to each class mesh's exact armature scale.
#
# Field guide:
#   yaw: body yaw deg (+ turns toward character LEFT / +X, - turns toward RIGHT / -X)
#   hip_pos: (x, y, z) base hip position (relative y,x; absolute z)
#   hip_tilt: (pitch, roll, yaw) deg
#   spine_deg: (pitch, roll, yaw) total distributed across Spine/Spine1/Spine2 (+pitch = slight bow, -pitch = proud chest!)
#   neck_deg: (pitch, roll, yaw)
#   head_deg: (pitch, roll, yaw)
#   l_foot / r_foot: (x, y) ankle XY position, plus toe_yaw deg (+ out for L, - out for R)
#   l_hand / r_hand: dict with:
#       pos: (x, y, z) wrist world target (in ref scale)
#       pole: (x, y, z) elbow pole direction vector (outward/back/down!)
#       palm: (x, y, z) desired palm facing direction (normal out of palm)
#       fdir: (x, y, z) desired finger pointing hint (clamped <= 42 deg from forearm)
#       style: finger style key
#       float_amp: (ax, ay, az) subtle breathing hand drift (m)
#   l_clav / r_clav: (shrug_deg, fwd_deg) small clavicle drop/lift/protraction
#   breath: (chest_pitch_deg, hip_dz, sway_x, head_yaw_sweep_deg, head_pitch_sweep_deg, cycles)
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
        "l_hand": {
            "pos": (0.295, -0.065, 0.855),
            "pole": (0.65, 0.65, -0.25),
            "palm": (-0.85, -0.20, -0.45),
            "fdir": (0.15, -0.25, -0.95),
            "style": "relaxed",
            "float_amp": (0.005, 0.004, 0.008),
        },
        "r_hand": {
            "pos": (-0.275, -0.095, 0.945),
            "pole": (-0.78, 0.60, -0.10),
            "palm": (0.85, -0.25, -0.40),
            "fdir": (0.15, -0.45, -0.88),
            "style": "soft_fist",
            "float_amp": (0.004, 0.005, 0.007),
        },
        "breath": (1.8, 0.006, 0.009, 4.5, 1.8, 1),
    },
    "bio_alquimista": {
        "yaw": -10.0,
        "hip_pos": (-0.008, 0.000, 0.820),
        "hip_tilt": (0.0, -2.5, 0.0),
        "spine_deg": (-3.0, 2.0, 5.0),
        "neck_deg": (1.5, -0.5, 3.0),
        "head_deg": (1.5, 1.5, 3.5),
        "l_foot": (0.115, 0.030, 9.0),
        "r_foot": (-0.115, -0.025, -10.0),
        "l_clav": (-3.5, 1.0),
        "r_clav": (-2.0, 3.5),
        "l_hand": {
            "pos": (0.315, -0.030, 0.855),
            "pole": (0.65, 0.65, -0.25),
            "palm": (-0.80, -0.35, -0.45),
            "fdir": (0.25, -0.25, -0.93),
            "style": "poised_open",
            "float_amp": (0.006, 0.004, 0.009),
        },
        "r_hand": {
            "pos": (-0.195, -0.285, 1.065),
            "pole": (-0.75, 0.40, -0.55),
            "palm": (0.25, -0.15, 0.95),
            "fdir": (0.20, -0.94, 0.25),
            "style": "channel",
            "float_amp": (0.005, 0.006, 0.012),
        },
        "breath": (1.9, 0.005, 0.008, 3.5, 1.8, 1),
    },
    "luminar": {
        "yaw": 0.0,
        "hip_pos": (0.000, 0.000, 0.822),
        "hip_tilt": (0.0, 0.0, 0.0),
        "spine_deg": (-3.5, 0.0, 0.0),
        "neck_deg": (-1.0, 0.0, 0.0),
        "head_deg": (-2.5, 0.0, 0.0),
        "l_foot": (0.095, -0.015, 7.0),
        "r_foot": (-0.095, 0.015, -7.0),
        "l_clav": (-4.0, 2.5),
        "r_clav": (-4.0, 2.5),
        "l_hand": {
            "pos": (0.175, -0.320, 0.960),
            "pole": (0.85, 0.30, -0.45),
            "palm": (-0.45, -0.20, 0.87),
            "fdir": (-0.30, -0.90, 0.30),
            "style": "poised_open",
            "float_amp": (0.004, 0.005, 0.010),
        },
        "r_hand": {
            "pos": (-0.175, -0.320, 0.960),
            "pole": (-0.85, 0.30, -0.45),
            "palm": (0.45, -0.20, 0.87),
            "fdir": (0.30, -0.90, 0.30),
            "style": "poised_open",
            "float_amp": (-0.004, 0.005, 0.010),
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
        "l_foot": (0.190, -0.015, 12.0),
        "r_foot": (-0.185, 0.025, -12.0),
        "l_clav": (-3.0, 5.5),
        "r_clav": (-2.5, 6.0),
        # Arms cleanly crossed across mid-chest/lower-pectoral with crisp air offset!
        "l_hand": {
            "pos": (-0.105, -0.265, 1.075),
            "pole": (0.80, 0.15, -0.55),
            "palm": (-0.15, 0.85, -0.50),
            "fdir": (-0.95, 0.15, 0.25),
            "style": "crossed",
            "float_amp": (0.002, 0.003, 0.005),
        },
        "r_hand": {
            "pos": (0.130, -0.315, 1.115),
            "pole": (-0.80, 0.10, -0.55),
            "palm": (0.15, 0.80, -0.55),
            "fdir": (0.95, 0.10, 0.28),
            "style": "crossed",
            "float_amp": (0.002, 0.003, 0.006),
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
        "l_clav": (-2.5, 3.5),
        "r_clav": (-3.0, -1.5),
        "l_hand": {
            "pos": (0.125, -0.295, 1.055),
            "pole": (0.85, 0.25, -0.45),
            "palm": (0.05, 0.70, -0.70),
            "fdir": (-0.90, -0.35, -0.15),
            "style": "soft_fist",
            "float_amp": (0.003, 0.004, 0.006),
        },
        "r_hand": {
            "pos": (-0.345, -0.040, 0.865),
            "pole": (-0.70, 0.65, -0.20),
            "palm": (0.85, -0.20, -0.40),
            "fdir": (-0.10, -0.20, -0.97),
            "style": "soft_fist",
            "float_amp": (0.004, 0.004, 0.006),
        },
        "breath": (2.2, 0.005, 0.006, 3.2, 1.2, 1),
    },
    "emissario": {
        "yaw": -12.0,
        "hip_pos": (-0.006, 0.000, 0.820),
        "hip_tilt": (0.0, -1.5, 0.0),
        "spine_deg": (-3.5, 1.2, 5.0),
        "neck_deg": (-0.5, -0.5, 3.5),
        "head_deg": (-2.5, 1.0, 4.5),
        "l_foot": (0.115, 0.025, 9.0),
        "r_foot": (-0.115, -0.020, -9.0),
        "l_clav": (-3.5, -4.5),
        "r_clav": (-3.0, 2.0),
        # Aristocratic left arm folded cleanly behind lower back!
        "l_hand": {
            "pos": (-0.030, 0.215, 0.905),
            "pole": (0.75, 0.65, -0.20),
            "palm": (0.10, -0.95, 0.20),
            "fdir": (-0.95, 0.25, -0.15),
            "style": "relaxed",
            "float_amp": (0.003, 0.002, 0.005),
        },
        # Right hand calm sovereign poise at waist-low-rib height (NO waving!)
        "r_hand": {
            "pos": (-0.285, -0.205, 0.945),
            "pole": (-0.75, 0.55, -0.35),
            "palm": (0.65, -0.35, 0.65),
            "fdir": (-0.15, -0.92, -0.35),
            "style": "poised_open",
            "float_amp": (0.005, 0.005, 0.008),
        },
        "breath": (1.8, 0.005, 0.006, 4.0, 1.5, 1),
    },
    "sintetizador": {
        "yaw": 8.0,
        "hip_pos": (0.008, 0.000, 0.834),
        "hip_tilt": (0.0, 2.2, 0.0),
        "spine_deg": (-2.5, -1.8, -3.5),
        "neck_deg": (1.0, 1.0, -2.5),
        "head_deg": (-1.0, -2.0, -3.0),
        "l_foot": (0.130, -0.020, 10.0),
        "r_foot": (-0.120, 0.030, -9.0),
        "l_clav": (-3.5, 2.0),
        "r_clav": (-2.5, 2.5),
        # Sleek calm maestro poise — elbows low/natural near ribs, hands mid-torso!
        "l_hand": {
            "pos": (0.310, -0.195, 0.955),
            "pole": (0.75, 0.50, -0.40),
            "palm": (-0.25, -0.35, -0.90),
            "fdir": (0.35, -0.90, -0.25),
            "style": "channel",
            "float_amp": (0.010, 0.008, 0.015),
        },
        "r_hand": {
            "pos": (-0.295, -0.275, 1.065),
            "pole": (-0.78, 0.45, -0.45),
            "palm": (0.25, -0.25, 0.94),
            "fdir": (-0.25, -0.94, 0.20),
            "style": "channel",
            "float_amp": (-0.010, 0.008, 0.016),
        },
        "breath": (1.9, 0.007, 0.010, 4.0, 2.0, 2),
    },
    "lancador_orbital": {
        "yaw": 18.0,
        "hip_pos": (0.005, 0.000, 0.818),
        "hip_tilt": (2.0, 1.0, 0.0),
        "spine_deg": (3.0, -0.5, -8.0),
        "neck_deg": (-2.0, 0.0, -5.0),
        "head_deg": (-3.0, 0.0, -6.5),
        "l_foot": (0.165, -0.090, 13.0),
        "r_foot": (-0.155, 0.095, -12.0),
        "l_clav": (-3.0, 3.0),
        "r_clav": (-3.0, -2.5),
        # Clean athletic dragoon — zero broken twisted elbow!
        "l_hand": {
            "pos": (0.255, -0.250, 0.985),
            "pole": (0.80, 0.45, -0.40),
            "palm": (-0.80, -0.35, -0.45),
            "fdir": (-0.15, -0.90, -0.40),
            "style": "soft_fist",
            "float_amp": (0.005, 0.005, 0.008),
        },
        "r_hand": {
            "pos": (-0.315, 0.055, 0.875),
            "pole": (-0.65, 0.70, -0.20),
            "palm": (0.85, -0.20, -0.45),
            "fdir": (-0.10, -0.40, -0.91),
            "style": "soft_fist",
            "float_amp": (0.005, 0.006, 0.008),
        },
        "breath": (2.0, 0.008, 0.008, 3.5, 1.5, 1),
    },
    "cibermonge": {
        "yaw": 20.0,
        "hip_pos": (0.000, 0.010, 0.802),
        "hip_tilt": (2.0, 0.5, 0.0),
        "spine_deg": (3.0, -0.5, -8.0),
        "neck_deg": (-2.0, 0.0, -6.0),
        "head_deg": (-2.5, 0.0, -7.0),
        "l_foot": (0.165, -0.105, 13.0),
        "r_foot": (-0.160, 0.105, -14.0),
        "l_clav": (-3.0, 4.0),
        "r_clav": (-3.0, -1.0),
        # Classic grounded Wing Chun guard — palm forward at solar plexus, fist chambered at ribs!
        "l_hand": {
            "pos": (0.165, -0.355, 1.085),
            "pole": (0.75, 0.25, -0.60),
            "palm": (-0.50, -0.82, 0.25),
            "fdir": (-0.18, -0.32, 0.93),
            "style": "poised_open",
            "float_amp": (0.004, 0.006, 0.008),
        },
        "r_hand": {
            "pos": (-0.255, -0.125, 0.975),
            "pole": (-0.75, 0.65, -0.15),
            "palm": (0.15, -0.25, 0.95),
            "fdir": (0.10, -0.96, 0.25),
            "style": "soft_fist",
            "float_amp": (0.003, 0.004, 0.006),
        },
        "breath": (2.0, 0.008, 0.007, 2.5, 1.0, 1),
    },
    "psionico": {
        "yaw": -10.0,
        "hip_pos": (-0.004, 0.000, 0.820),
        "hip_tilt": (0.0, -1.2, 0.0),
        "spine_deg": (-3.0, 1.0, 4.0),
        "neck_deg": (-0.5, -0.5, 2.5),
        "head_deg": (-2.0, 0.5, 3.5),
        "l_foot": (0.120, 0.025, 9.0),
        "r_foot": (-0.120, -0.020, -9.0),
        "l_clav": (-3.5, 1.5),
        "r_clav": (-2.5, 3.0),
        # Serene telekinetic sage — NO scratching temple!
        "l_hand": {
            "pos": (0.310, -0.155, 0.915),
            "pole": (0.75, 0.55, -0.35),
            "palm": (-0.30, -0.25, -0.92),
            "fdir": (0.25, -0.88, -0.40),
            "style": "channel",
            "float_amp": (0.006, 0.005, 0.011),
        },
        "r_hand": {
            "pos": (-0.245, -0.340, 1.125),
            "pole": (-0.78, 0.35, -0.52),
            "palm": (0.45, -0.78, 0.42),
            "fdir": (-0.12, -0.45, 0.88),
            "style": "poised_open",
            "float_amp": (0.005, 0.007, 0.012),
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
        "l_clav": (-2.5, 3.0),
        "r_clav": (-3.5, 0.0),
        # Calm watchmaker turning invisible astrolabe at chest height (NOT near ear!)
        "l_hand": {
            "pos": (0.175, -0.295, 1.090),
            "pole": (0.78, 0.35, -0.52),
            "palm": (-0.20, -0.15, 0.96),
            "fdir": (-0.25, -0.92, 0.28),
            "style": "channel",
            "float_amp": (0.006, 0.005, 0.009),
        },
        "r_hand": {
            "pos": (-0.295, -0.035, 0.855),
            "pole": (-0.65, 0.65, -0.25),
            "palm": (0.85, -0.20, -0.45),
            "fdir": (-0.15, -0.25, -0.95),
            "style": "relaxed",
            "float_amp": (0.004, 0.004, 0.007),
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
        "r_clav": (-3.5, 2.5),
        # Legendary samurai Zanshin / Iaido — left on obi, right poised low draw-ready!
        "l_hand": {
            "pos": (0.285, -0.145, 0.905),
            "pole": (0.75, 0.60, -0.25),
            "palm": (-0.75, -0.20, -0.60),
            "fdir": (-0.10, -0.82, -0.55),
            "style": "soft_fist",
            "float_amp": (0.002, 0.002, 0.004),
        },
        "r_hand": {
            "pos": (-0.105, -0.310, 0.925),
            "pole": (-0.82, 0.45, -0.35),
            "palm": (0.35, -0.30, -0.88),
            "fdir": (0.75, -0.55, -0.35),
            "style": "claw_ready",
            "float_amp": (0.002, 0.003, 0.005),
        },
        "breath": (1.6, 0.004, 0.004, 2.0, 0.8, 1),
    },
    "saqueador": {
        "yaw": -16.0,
        "hip_pos": (0.000, 0.015, 0.798),
        "hip_tilt": (3.0, -1.0, 0.0),
        "spine_deg": (5.0, 1.0, 7.0),
        "neck_deg": (-3.5, 0.0, 5.0),
        "head_deg": (-3.5, -1.0, 6.0),
        # Sleek athletic staggered stance (NOT wide bow-legged squat!)
        "l_foot": (0.150, 0.095, 13.0),
        "r_foot": (-0.150, -0.095, -13.0),
        "l_clav": (-3.0, 2.5),
        "r_clav": (-2.5, 3.0),
        "l_hand": {
            "pos": (0.355, -0.175, 0.845),
            "pole": (0.75, 0.60, -0.25),
            "palm": (-0.80, -0.30, -0.50),
            "fdir": (0.15, -0.80, -0.58),
            "style": "claw_ready",
            "float_amp": (0.006, 0.006, 0.009),
        },
        "r_hand": {
            "pos": (-0.285, -0.265, 0.890),
            "pole": (-0.78, 0.55, -0.25),
            "palm": (0.75, -0.35, -0.55),
            "fdir": (0.05, -0.88, -0.45),
            "style": "claw_ready",
            "float_amp": (0.006, 0.006, 0.010),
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
        "l_clav": (-2.0, 3.0),
        "r_clav": (-2.5, -1.5),
        # Towering dark knight — calm crushing poise (NOT monster boo!)
        "l_hand": {
            "pos": (0.355, -0.255, 1.015),
            "pole": (0.80, 0.45, -0.40),
            "palm": (-0.30, -0.40, -0.86),
            "fdir": (0.15, -0.88, -0.45),
            "style": "claw_ready",
            "float_amp": (0.005, 0.005, 0.010),
        },
        "r_hand": {
            "pos": (-0.415, 0.035, 0.855),
            "pole": (-0.65, 0.70, -0.25),
            "palm": (0.85, -0.15, -0.45),
            "fdir": (-0.15, -0.25, -0.95),
            "style": "soft_fist",
            "float_amp": (0.004, 0.004, 0.006),
        },
        "breath": (2.4, 0.006, 0.006, 3.0, 1.0, 1),
    },
    "oraculo_quantico": {
        "yaw": 0.0,
        "hip_pos": (0.000, 0.000, 0.820),
        "hip_tilt": (0.0, 0.0, 0.0),
        "spine_deg": (-3.0, 0.0, 0.0),
        "neck_deg": (-0.5, 0.0, 0.0),
        "head_deg": (-1.5, 0.0, 0.0),
        "l_foot": (0.115, 0.015, 8.0),
        "r_foot": (-0.115, -0.015, -8.0),
        "l_clav": (-3.5, 2.0),
        "r_clav": (-3.5, 2.0),
        # Clean yin-yang balance with wide clearance from torso & cape!
        "l_hand": {
            "pos": (0.315, -0.255, 1.065),
            "pole": (0.80, 0.45, -0.40),
            "palm": (-0.25, -0.20, 0.94),
            "fdir": (-0.25, -0.92, 0.25),
            "style": "poised_open",
            "float_amp": (0.005, 0.005, 0.012),
        },
        "r_hand": {
            "pos": (-0.335, -0.220, 0.920),
            "pole": (-0.75, 0.55, -0.35),
            "palm": (0.25, -0.25, -0.93),
            "fdir": (0.20, -0.90, -0.35),
            "style": "poised_open",
            "float_amp": (-0.005, 0.005, -0.012),
        },
        "breath": (1.8, 0.005, 0.005, 2.5, 1.2, 1),
    },
    "arcanista_plasma": {
        "yaw": 14.0,
        "hip_pos": (0.006, 0.000, 0.818),
        "hip_tilt": (1.5, 1.2, 0.0),
        "spine_deg": (2.5, -1.0, -7.0),
        "neck_deg": (-1.5, 0.0, -4.0),
        "head_deg": (-2.0, 0.0, -5.0),
        "l_foot": (0.165, 0.065, 12.0),
        "r_foot": (-0.165, -0.065, -12.0),
        "l_clav": (-3.0, -2.0),
        "r_clav": (-2.0, 4.0),
        # Forward volatile plasma poise at mid-chest height (NO classroom waving arm!)
        "l_hand": {
            "pos": (0.315, 0.045, 0.885),
            "pole": (0.68, 0.68, -0.22),
            "palm": (-0.85, -0.20, -0.45),
            "fdir": (0.10, -0.35, -0.93),
            "style": "soft_fist",
            "float_amp": (0.004, 0.005, 0.007),
        },
        "r_hand": {
            "pos": (-0.290, -0.355, 1.105),
            "pole": (-0.75, 0.35, -0.55),
            "palm": (0.35, -0.55, 0.75),
            "fdir": (0.12, -0.82, 0.55),
            "style": "claw_ready",
            "float_amp": (0.006, 0.008, 0.013),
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
        # Razor-sharp photon gunslinger — NO shrugged shoulder or hand by neck!
        "l_hand": {
            "pos": (0.305, -0.220, 0.910),
            "pole": (0.75, 0.55, -0.35),
            "palm": (-0.80, -0.25, -0.52),
            "fdir": (0.08, -0.82, -0.56),
            "style": "relaxed",
            "float_amp": (0.004, 0.005, 0.007),
        },
        "r_hand": {
            "pos": (-0.305, -0.055, 0.875),
            "pole": (-0.70, 0.65, -0.25),
            "palm": (0.85, -0.20, -0.45),
            "fdir": (-0.10, -0.35, -0.93),
            "style": "claw_ready",
            "float_amp": (0.003, 0.004, 0.006),
        },
        "breath": (1.8, 0.005, 0.007, 4.0, 1.2, 1),
    },
    "tecela_neon": {
        "yaw": -10.0,
        "hip_pos": (-0.014, 0.000, 0.818),
        "hip_tilt": (0.0, -3.5, 0.0),
        "spine_deg": (-3.0, 3.0, 5.0),
        "neck_deg": (1.0, -1.0, 3.0),
        "head_deg": (-1.5, 2.2, 4.0),
        "l_foot": (0.105, 0.030, 11.0),
        "r_foot": (-0.105, -0.030, -9.0),
        "l_clav": (-3.0, 1.0),
        "r_clav": (-3.5, -1.0),
        # Graceful dancer clearing wide flowing ribbons (hipW=0.505!) without overhead waving!
        "l_hand": {
            "pos": (0.455, -0.165, 1.135),
            "pole": (0.75, 0.35, -0.55),
            "palm": (-0.25, -0.45, -0.85),
            "fdir": (0.65, -0.60, 0.45),
            "style": "channel",
            "float_amp": (0.009, 0.008, 0.014),
        },
        "r_hand": {
            "pos": (-0.435, -0.085, 0.915),
            "pole": (-0.70, 0.55, -0.40),
            "palm": (0.35, -0.35, -0.86),
            "fdir": (-0.45, -0.55, -0.70),
            "style": "poised_open",
            "float_amp": (-0.009, 0.006, 0.012),
        },
        "breath": (1.9, 0.006, 0.012, 3.5, 1.8, 2),
    },
    "espectro_fase": {
        "yaw": 22.0,
        "hip_pos": (0.004, 0.010, 0.812),
        "hip_tilt": (2.0, 0.8, 0.0),
        "spine_deg": (3.5, -0.8, -10.0),
        "neck_deg": (-2.0, 0.0, -7.0),
        "head_deg": (-2.5, 1.0, -9.0),
        "l_foot": (0.145, -0.095, 12.0),
        "r_foot": (-0.145, 0.095, -13.0),
        "l_clav": (-3.0, -2.5),
        "r_clav": (-3.0, 2.5),
        # Sleek shinobi clearing side holsters (hipW=0.430!) — NO broken arm across chest!
        "l_hand": {
            "pos": (0.365, 0.145, 0.880),
            "pole": (0.65, 0.70, -0.25),
            "palm": (-0.80, 0.15, -0.55),
            "fdir": (0.20, 0.45, -0.87),
            "style": "claw_ready",
            "float_amp": (0.005, 0.005, 0.008),
        },
        "r_hand": {
            "pos": (-0.285, -0.305, 0.910),
            "pole": (-0.78, 0.50, -0.35),
            "palm": (0.70, -0.40, -0.58),
            "fdir": (-0.05, -0.88, -0.45),
            "style": "claw_ready",
            "float_amp": (0.005, 0.006, 0.009),
        },
        "breath": (1.8, 0.006, 0.008, 4.0, 1.2, 1),
    },
    "invocador_cosmico": {
        "yaw": -8.0,
        "hip_pos": (-0.004, 0.000, 0.820),
        "hip_tilt": (0.0, -1.0, 0.0),
        "spine_deg": (-3.5, 0.8, 3.5),
        "neck_deg": (-0.5, 0.0, 2.5),
        "head_deg": (-2.5, 0.0, 3.0),
        "l_foot": (0.120, 0.020, 9.0),
        "r_foot": (-0.120, -0.020, -9.0),
        "l_clav": (-3.5, 1.5),
        "r_clav": (-2.5, 2.5),
        # Majestic celestial herald — NO classroom hand raise overhead!
        "l_hand": {
            "pos": (0.315, -0.220, 0.945),
            "pole": (0.78, 0.50, -0.38),
            "palm": (-0.40, -0.35, 0.85),
            "fdir": (-0.10, -0.92, -0.35),
            "style": "poised_open",
            "float_amp": (0.005, 0.005, 0.010),
        },
        "r_hand": {
            "pos": (-0.365, -0.285, 1.115),
            "pole": (-0.78, 0.38, -0.50),
            "palm": (0.30, -0.45, 0.84),
            "fdir": (-0.25, -0.82, 0.50),
            "style": "poised_open",
            "float_amp": (0.006, 0.007, 0.014),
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
        # Dropped shoulders! (old clip had L_SH_Z=1.383 shrugged way up!)
        "l_clav": (-4.0, 2.5),
        "r_clav": (-4.0, 2.5),
        "l_hand": {
            "pos": (0.240, -0.310, 0.995),
            "pole": (0.78, 0.40, -0.48),
            "palm": (-0.40, -0.35, 0.84),
            "fdir": (-0.15, -0.94, 0.25),
            "style": "channel",
            "float_amp": (0.008, 0.006, 0.009),
        },
        "r_hand": {
            "pos": (-0.230, -0.320, 1.075),
            "pole": (-0.78, 0.35, -0.52),
            "palm": (0.45, -0.45, 0.77),
            "fdir": (0.20, -0.92, 0.30),
            "style": "channel",
            "float_amp": (-0.008, 0.006, 0.010),
        },
        "breath": (1.8, 0.005, 0.008, 4.5, 1.8, 1),
    },
    "nucleo_primordial": {
        "yaw": 0.0,
        "hip_pos": (0.000, 0.000, 0.834),
        "hip_tilt": (0.0, 0.0, 0.0),
        "spine_deg": (-3.5, 0.0, 0.0),
        "neck_deg": (-1.0, 0.0, 0.0),
        "head_deg": (-2.5, 0.0, 0.0),
        "l_foot": (0.150, -0.015, 10.0),
        "r_foot": (-0.150, 0.015, -10.0),
        "l_clav": (-3.5, 0.5),
        "r_clav": (-3.5, 0.5),
        # Godlike sovereign ANU emperor — downward-sweeping commanding poise (ZERO T-pose/surrender!)
        "l_hand": {
            "pos": (0.415, -0.205, 0.885),
            "pole": (0.72, 0.62, -0.28),
            "palm": (-0.65, -0.45, -0.60),
            "fdir": (0.22, -0.45, -0.86),
            "style": "poised_open",
            "float_amp": (0.006, 0.005, 0.011),
        },
        "r_hand": {
            "pos": (-0.415, -0.205, 0.885),
            "pole": (-0.72, 0.62, -0.28),
            "palm": (0.65, -0.45, -0.60),
            "fdir": (-0.22, -0.45, -0.86),
            "style": "poised_open",
            "float_amp": (-0.006, 0.005, 0.011),
        },
        "breath": (2.2, 0.006, 0.004, 2.5, 1.2, 1),
    },
    "arconte_eter": {
        "yaw": 12.0,
        "hip_pos": (0.006, 0.000, 0.822),
        "hip_tilt": (0.0, 1.6, 0.0),
        "spine_deg": (-3.5, -1.2, -5.0),
        "neck_deg": (-1.0, 0.5, -3.5),
        "head_deg": (-2.5, -0.8, -4.5),
        "l_foot": (0.130, -0.025, 10.0),
        "r_foot": (-0.125, 0.025, -10.0),
        "l_clav": (-3.5, 1.0),
        "r_clav": (-2.5, 2.0),
        # Transcendent cosmic archon — sweeping BELOW-SHOULDER ethereal crescent (ZERO cheerleader wave!)
        "l_hand": {
            "pos": (0.365, -0.175, 0.910),
            "pole": (0.75, 0.58, -0.32),
            "palm": (-0.35, -0.35, 0.86),
            "fdir": (0.28, -0.82, -0.48),
            "style": "channel",
            "float_amp": (0.008, 0.006, 0.013),
        },
        "r_hand": {
            "pos": (-0.355, -0.285, 1.125),
            "pole": (-0.78, 0.40, -0.48),
            "palm": (0.30, -0.45, 0.84),
            "fdir": (-0.30, -0.82, 0.48),
            "style": "poised_open",
            "float_amp": (-0.008, 0.007, 0.015),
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


def _solve_2bone_mid(root, target, l1, l2, pole_dir):
    """Exact analytical 2-bone IK returning (mid_pos, clamped_target)."""
    diff = target - root
    d_raw = diff.length
    min_d = abs(l1 - l2) + 0.008
    max_d = (l1 + l2) * 0.985  # prevent hyperextension (always natural slight bend!)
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
    target_y = _safe_norm(target_dir)
    mw3 = arm.matrix_world.to_3x3()
    cur_w3 = (mw3 @ pb.matrix.to_3x3()).to_quaternion().to_matrix()
    cur_y = _safe_norm(cur_w3.col[1])

    q_swing = cur_y.rotation_difference(target_y)
    new_w3 = q_swing.to_matrix() @ cur_w3

    if hint_dir is not None and hint_local_axis is not None:
        h_world = hint_dir - target_y * hint_dir.dot(target_y)
        if h_world.length > 1e-4:
            h_world.normalize()
            cur_axis = new_w3 @ hint_local_axis
            cur_axis = cur_axis - target_y * cur_axis.dot(target_y)
            if cur_axis.length > 1e-4:
                cur_axis.normalize()
                sin_t = target_y.dot(cur_axis.cross(h_world))
                cos_t = max(-1.0, min(1.0, cur_axis.dot(h_world)))
                ang = math.atan2(sin_t, cos_t)
                new_w3 = Matrix.Rotation(ang, 3, target_y) @ new_w3

    _pose_bone_set_world_rot(arm, pb, new_w3)


def _detect_hand_rest_axes(arm, side):
    """
    Automatically measure the hand bone's anatomical local axes in rest pose:
      - palm_local: vector pointing out of the palm (toward -Z in Mixamo T-pose)
      - thumb_local: vector pointing toward the thumb (radial side)
      - finger_local: vector pointing along Middle finger (+Y bone axis)
    """
    prefix = f"mixamorig:{side}Hand"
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

    # Convert to hand bone local frame
    hand_w3 = (mw.to_3x3() @ pb_h.matrix.to_3x3()).to_quaternion().to_matrix()
    inv = hand_w3.inverted()
    return {
        "finger_local": _safe_norm(inv @ f_world),
        "palm_local": _safe_norm(inv @ palm_world),
        "thumb_local": _safe_norm(inv @ ip_world),
        "curl_axis_local": _safe_norm(inv @ ip_world),  # curling fingers moves f_world toward palm_world
    }


def _detect_finger_curl_sign(arm, pb_bone, palm_local_world, finger_dir_world):
    """Find which sign (+/-) around bone local X or Z curls the finger toward palm_dir."""
    mw3 = arm.matrix_world.to_3x3()
    b_w3 = (mw3 @ pb_bone.matrix.to_3x3()).to_quaternion().to_matrix()
    # Test rotating around local X and local Z by +10 deg, pick the axis+sign that pushes +Y toward palm_dir
    best = (Vector((1.0, 0.0, 0.0)), 1.0, -999.0)
    for ax in [Vector((1.0, 0.0, 0.0)), Vector((0.0, 0.0, 1.0))]:
        for sgn in [1.0, -1.0]:
            r_loc = Matrix.Rotation(math.radians(15.0 * sgn), 3, ax)
            new_y = (b_w3 @ r_loc).col[1].normalized()
            score = new_y.dot(palm_local_world)
            if score > best[2]:
                best = (ax, sgn, score)
    return best[0], best[1]


def _orient_hand_world(arm, side, forearm_dir, palm_target, finger_hint, rest_axes):
    """
    Orient hand cleanly:
      1) Blend finger direction so wrist angle never exceeds 42 deg from forearm!
      2) Twist hand around finger axis so anatomical palm normal matches palm_target.
    """
    pb_h = arm.pose.bones[f"mixamorig:{side}Hand"]
    fd_base = _safe_norm(forearm_dir)
    fh = _safe_norm(finger_hint, fd_base)
    ang = math.degrees(math.acos(max(-1.0, min(1.0, fd_base.dot(fh)))))
    if ang > 42.0:
        # Clamp deviation from forearm smoothly to 42 deg
        axis = _safe_norm(fd_base.cross(fh), Vector((0.0, 0.0, 1.0)))
        fh = (Matrix.Rotation(math.radians(42.0), 3, axis) @ fd_base).normalized()

    _aim_bone_world(
        arm,
        pb_h,
        fh,
        hint_dir=_safe_norm(palm_target),
        hint_local_axis=rest_axes["palm_local"],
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
        knee_pos, foot_clamped = _solve_2bone_mid(hip_j, foot_pos, l1, l2, knee_pole)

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
        # Align foot horizontal forward direction toward toe_yaw
        foot_horiz = (yaw_m @ _rot_z(toe_yaw) @ Vector((0.0, -1.0, 0.0))).normalized()
        # Reset foot rotation relative to world rest orientation by setting world rot = rot_z(yaw+toe_yaw) * rest_foot_rot
        mw3 = arm.matrix_world.to_3x3()
        rest_f_mat = (mw3 @ pb_foot.bone.matrix_local.to_3x3()).to_quaternion().to_matrix()
        target_f_mat = _rot_z(spec["yaw"] + toe_yaw) @ rest_f_mat
        _pose_bone_set_world_rot(arm, pb_foot, target_f_mat)
        # Ensure toe base is perfectly level too
        rest_t_mat = (mw3 @ pb_toe.bone.matrix_local.to_3x3()).to_quaternion().to_matrix()
        _pose_bone_set_world_rot(arm, pb_toe, _rot_z(spec["yaw"] + toe_yaw) @ rest_t_mat)

    # 6. Arms — Exact Analytical 2-Bone IK + Anatomical Palm Orientation + Natural Fingers
    for side, key in (("Left", "l_hand"), ("Right", "r_hand")):
        hspec = spec[key]
        px, py, pz = hspec["pos"]
        ax, ay, az = hspec["float_amp"]
        # Delayed smooth breathing float (exact 0 at t=0 and t=2pi!)
        hand_local = Vector((
            px + ax * wb_del * 0.5,
            py + ay * wb_del * 0.5,
            pz + az * wb_del * 0.5,
        )) * scale_ratio
        hand_pos = yaw_m @ Vector((hand_local.x, hand_local.y, 0.0))
        hand_pos.z = hand_local.z + ground_dz

        sh_j = _bone_world_head(arm, f"mixamorig:{side}Arm")
        l1 = rest_len["L_upper_arm" if side == "Left" else "R_upper_arm"]
        l2 = rest_len["L_fore_arm" if side == "Left" else "R_fore_arm"]
        pole = (yaw_m @ Vector(hspec["pole"])).normalized()
        elbow_pos, hand_clamped = _solve_2bone_mid(sh_j, hand_pos, l1, l2, pole)

        # Upper arm points shoulder -> elbow, twisting so elbow bends cleanly away from pole!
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
        _aim_bone_world(
            arm,
            arm.pose.bones[f"mixamorig:{side}ForeArm"],
            forearm_dir,
            hint_dir=elbow_back,
            hint_local_axis=limb_hints[f"{side}ForeArm_back"],
        )

        # Orient hand with clamped wrist deviation (<= 42 deg!) and exact palm normal
        palm_w = (yaw_m @ Vector(hspec["palm"])).normalized()
        fdir_w = (yaw_m @ Vector(hspec["fdir"])).normalized()
        _orient_hand_world(arm, side, forearm_dir, palm_w, fdir_w, hand_axes[side])

        # Sculpt natural breathing fingers
        _apply_hand_fingers(arm, side, hspec["style"], wb, finger_curl_axes[side])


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


def _audit_current_pose(arm, meshes, hand_axes):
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
    sole_z = _compute_mesh_sole_z(arm, meshes)
    return {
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
        "sole_z": sole_z,
    }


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
    a0 = None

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

        if f == FRAME_START:
            frame_rots_1 = {pb.name: pb.rotation_quaternion.copy() for pb in arm.pose.bones}
            frame_locs_1 = {pb.name: pb.location.copy() for pb in arm.pose.bones}
        if f in (1, 68, 136, 204):
            lfts.append(_bone_world_head(arm, "mixamorig:LeftFoot").copy())
            rfts.append(_bone_world_head(arm, "mixamorig:RightFoot").copy())
            if f == 1:
                a0 = _audit_current_pose(arm, [], hand_axes)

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
        "l_elb_deg": round(a0["l_elb"], 1),
        "r_elb_deg": round(a0["r_elb"], 1),
        "l_wrist_deg": round(a0["l_wrist"], 1),
        "r_wrist_deg": round(a0["r_wrist"], 1),
        "l_hnd_vs_sh_m": round(a0["l_hnd_z"] - a0["l_sh_z"], 3),
        "r_hnd_vs_sh_m": round(a0["r_hnd_z"] - a0["r_sh_z"], 3),
        "stance_w_m": round((lfts[0] - rfts[0]).xy.length, 3),
    }

    # Remove mesh before exporting animation-only FBX (matches existing Idle_Authored_*.fbx structure!)
    for m in list(meshes):
        bpy.data.objects.remove(m, do_unlink=True)

    # CRITICAL Blender 4.0.2 fix:
    # Exporting an ARMATURE-only FBX while an action is active bakes the current pose into the
    # armature's static LclRotation (corrupting the rest frame so Unity/Blender mount it as T-pose!).
    # Resetting pose bones to identity with active action cleared + fake_user + bake_anim_use_all_actions=True
    # keeps the exact T-pose rest frame AND exports every baked keyframe cleanly!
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


def _setup_studio_scene(scene, tile_w, tile_h):
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = 14
    scene.cycles.use_adaptive_sampling = True
    scene.cycles.adaptive_threshold = 0.05
    scene.cycles.use_denoising = False
    scene.cycles.max_bounces = 2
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
    scene.view_settings.exposure = -0.15

    # Clean deep slate-blue studio world
    world = bpy.data.worlds.new("StudioWorld")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs[0].default_value = (0.045, 0.068, 0.115, 1.0)
        bg.inputs[1].default_value = 1.0

    # Ground disc pedestal
    bpy.ops.mesh.primitive_cylinder_add(vertices=48, radius=0.46, depth=0.024, location=(0.0, 0.0, -0.012))
    disc = bpy.context.active_object
    mat_disc = bpy.data.materials.new("PedestalMat")
    mat_disc.use_nodes = True
    bsdf = mat_disc.node_tree.nodes.get("Principled BSDF")
    bsdf.inputs["Base Color"].default_value = (0.12, 0.17, 0.25, 1.0)
    bsdf.inputs["Roughness"].default_value = 0.50
    bsdf.inputs["Metallic"].default_value = 0.22
    disc.data.materials.append(mat_disc)

    # Crisp 3-point studio lights (Character faces -Y!)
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

    add_area("Key", (-2.0, -2.5, 2.55), (0.0, 0.0, 1.0), 115.0, 2.2, (1.0, 0.96, 0.91))
    add_area("Fill", (2.2, -1.8, 1.7), (0.0, 0.0, 1.0), 68.0, 2.6, (0.76, 0.86, 1.0))
    add_area("Rim", (0.9, 2.2, 2.25), (0.0, 0.0, 1.15), 115.0, 1.8, (0.72, 0.90, 1.0))

    # Front crisp portrait-full-body camera
    cdata = bpy.data.cameras.new("Cam")
    cdata.lens = 52.0
    cam = bpy.data.objects.new("Cam", cdata)
    scene.collection.objects.link(cam)
    cam.location = Vector((0.0, -3.55, 1.02))
    direction = Vector((0.0, 0.0, 0.97)) - cam.location
    cam.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()
    scene.camera = cam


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
    """Use crisp real class albedo texture if present, slightly brightened by studio clay mix for readable silhouettes."""
    base = os.path.splitext(mesh_file)[0]
    alb = os.path.join(TEX_DIR, f"{base}_albedo.png")
    if not os.path.exists(alb):
        _apply_clean_clay_mat(meshes)
        return
    mat = bpy.data.materials.new(f"Mat_{base}")
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = nt.nodes.get("Principled BSDF")
    tex = nt.nodes.new("ShaderNodeTexImage")
    tex.image = bpy.data.images.load(alb)
    nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = 0.50
    bsdf.inputs["Metallic"].default_value = 0.12
    for m in meshes:
        m.data.materials.clear()
        m.data.materials.append(mat)


def render_contact_sheet(out_png, only_ids=None, use_textures=False):
    """Render all 23 classes mounted with their actual exported Idle_Authored_*.fbx clips into a labeled contact sheet."""
    from PIL import Image, ImageDraw, ImageFont

    tile_w, tile_h = 340, 440
    cols = 6
    selected = [c for c in CLASSES if only_ids is None or c[1] in only_ids]
    rows = (len(selected) + cols - 1) // cols

    tmpdir = tempfile.mkdtemp(prefix="pd_class_idles_qa_")
    tiles = []

    for idx, cid, label, mesh_file in selected:
        # Import real class mesh
        bpy.ops.wm.read_factory_settings(use_empty=True)
        bpy.ops.import_scene.fbx(filepath=os.path.join(MESH_DIR, mesh_file))
        mesh_arm = [o for o in bpy.data.objects if o.type == "ARMATURE"][0]
        meshes = [o for o in bpy.data.objects if o.type == "MESH"]

        # Import exported Idle_Authored_<classId>.fbx and retarget its action onto mesh_arm!
        clip_fbx = os.path.join(ANIM_DIR, f"Idle_Authored_{cid}.fbx")
        bpy.ops.import_scene.fbx(filepath=clip_fbx, anim_offset=0.0)
        clip_arms = [o for o in bpy.data.objects if o.type == "ARMATURE" and o != mesh_arm]
        if clip_arms:
            ca = clip_arms[0]
            if ca.animation_data and ca.animation_data.action:
                mesh_arm.animation_data_create()
                mesh_arm.animation_data.action = ca.animation_data.action
            bpy.data.objects.remove(ca, do_unlink=True)

        bpy.context.scene.frame_set(1)
        bpy.context.view_layer.update()

        if use_textures:
            _apply_albedo_if_available(meshes, mesh_file)
        else:
            _apply_clean_clay_mat(meshes)

        _setup_studio_scene(bpy.context.scene, tile_w, tile_h)
        tile_path = os.path.join(tmpdir, f"{idx}_{cid}.png")
        bpy.context.scene.render.filepath = tile_path
        bpy.ops.render.render(write_still=True)
        tiles.append((idx, cid, label, tile_path))

    # Compose crisp contact sheet via Pillow
    pad = 8
    header_h = 54
    sheet_w = cols * tile_w + (cols + 1) * pad
    sheet_h = header_h + rows * tile_h + (rows + 1) * pad
    sheet = Image.new("RGB", (sheet_w, sheet_h), (12, 18, 30))
    draw = ImageDraw.Draw(sheet)

    try:
        font_hdr = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 26)
        font_lbl = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 16)
        font_sub = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf", 12)
    except Exception:
        font_hdr = font_lbl = font_sub = ImageFont.load_default()

    draw.text(
        (pad + 6, 12),
        "PLANET DISCOVER — 23 CLASS IDLES OVERHAUL (AFTER QA · EXPORTED FBX · BLENDER 4.0.2)",
        fill=(228, 240, 255),
        font=font_hdr,
    )

    for i, (idx, cid, label, tile_path) in enumerate(tiles):
        r = i // cols
        c = i % cols
        x = pad + c * (tile_w + pad)
        y = header_h + pad + r * (tile_h + pad)
        im = Image.open(tile_path).convert("RGB")
        sheet.paste(im, (x, y))
        draw.rectangle([x, y, x + tile_w - 1, y + tile_h - 1], outline=(70, 118, 178), width=2)
        draw.rectangle([x + 1, y + tile_h - 32, x + tile_w - 2, y + tile_h - 2], fill=(10, 16, 28))
        draw.text((x + 8, y + tile_h - 26), f"{idx} {label}", fill=(242, 248, 255), font=font_lbl)
        # Compact id tag top-left
        draw.rectangle([x + 2, y + 2, x + tile_w - 3, y + 20], fill=(14, 24, 42))
        draw.text((x + 7, y + 4), cid, fill=(145, 195, 250), font=font_sub)

    os.makedirs(os.path.dirname(os.path.abspath(out_png)), exist_ok=True)
    sheet.save(out_png)
    print(f"[QA SHEET] Saved {out_png} ({sheet_w}x{sheet_h}, {len(tiles)} tiles)", flush=True)

    # Cleanup temp tiles
    for _, _, _, p in tiles:
        try:
            os.remove(p)
        except OSError:
            pass
    try:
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
            elif m["l_elb_deg"] > 125 or m["r_elb_deg"] > 125:
                flag = "WARN_ELB"
            elif m["l_wrist_deg"] > 50 or m["r_wrist_deg"] > 50:
                flag = "WARN_WRIST"
            elif m["l_hnd_vs_sh_m"] > 0.02 or m["r_hnd_vs_sh_m"] > 0.02:
                flag = "WARN_HIGH"
            print(
                f"[{flag}] {idx} {cid:20s} | seam={m['seam_rot_deg']:.6f}d | sld={m['foot_slide_mm']:.4f}mm "
                f"| sole={m['sole_min_z_mm']:+.2f}mm | elb={m['l_elb_deg']:4.1f}/{m['r_elb_deg']:4.1f} "
                f"| wr={m['l_wrist_deg']:4.1f}/{m['r_wrist_deg']:4.1f} | h-sh={m['l_hnd_vs_sh_m']:+.2f}/{m['r_hnd_vs_sh_m']:+.2f} "
                f"| stW={m['stance_w_m']:.2f} | bytes={m['fbx_bytes']}",
                flush=True,
            )
        if args.audit_json:
            os.makedirs(os.path.dirname(os.path.abspath(args.audit_json)), exist_ok=True)
            with open(args.audit_json, "w", encoding="utf-8") as fp:
                json.dump(results, fp, indent=2, ensure_ascii=False)
            print(f"[AUDIT] Wrote {args.audit_json}", flush=True)

    if args.render:
        render_contact_sheet(args.render, only_ids=only_ids, use_textures=args.textured)


if __name__ == "__main__":
    main()
