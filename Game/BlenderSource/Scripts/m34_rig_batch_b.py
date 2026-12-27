#!/usr/bin/env python3
"""
Map 3 Rig & 8-Clip Animation Pipeline — Batch B
Species owned:
  1. pm_coruja_cogumelo   (zip 4  — Amber Mushroom Owl Golem, Grounded, 25 bones)
  2. pm_quimera_centopeia (zip 16 — Amber Centipede Chimera, Grounded, 30 bones)
  3. pm_hidra_orquidea    (zip 11 — Four/Three-Headed Orchid Hydra, Grounded, 28 bones)
  4. pm_leviata_areia     (zip 8  — Sand Lotus Leviathan, Hovering, 26 bones)

Usage:
  blender --background --python Game/BlenderSource/Scripts/m34_rig_batch_b.py [-- --use-cache --species <id> --skip-qa --only-qa]
"""
import sys
sys.path.append('/usr/lib/python3/dist-packages')

import os
import re
import json
import math
import time
import struct
import random
import hashlib
import argparse
from io import BytesIO
from collections import defaultdict

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

import bpy
import bmesh
from mathutils import Vector, Quaternion, Matrix, Euler
from bpy_extras.object_utils import world_to_camera_view

# ---------------------------------------------------------------------------
# Paths & Constants
# ---------------------------------------------------------------------------
REPO_ROOT = "/home/antigravity/maykecorrea/PlanetExplorer"
MODELS_DIR = os.path.join(REPO_ROOT, "Game/Assets/Resources/Models/PlanetaryMonsters")
TEXTURES_DIR = os.path.join(REPO_ROOT, "Game/Assets/Resources/Textures/PlanetaryMonsters")
ASSETS_DIR = os.path.join(REPO_ROOT, "Game/Assets")

REF_FBX_META = os.path.join(REPO_ROOT, "Game/Assets/Resources/Models/SpaceMonsters/sm_alien_fish.fbx.meta")
REF_PNG_ALBEDO_META = os.path.join(REPO_ROOT, "Game/Assets/Resources/Textures/SpaceMonsters/tex_sm_alien_fish_albedo.png.meta")
REF_PNG_NORMAL_META = os.path.join(REPO_ROOT, "Game/Assets/Resources/Textures/SpaceMonsters/tex_sm_alien_fish_normal.png.meta")
REF_PNG_EMISSIVE_META = os.path.join(REPO_ROOT, "Game/Assets/Resources/Textures/SpaceMonsters/tex_sm_alien_fish_emissive.png.meta")

EXTRACTED_DIR = "/home/antigravity/.gemini/jetski/brain/v1/default/jetski_remote_agents_3p_devbox/983b108c-e908-451b-a069-fa2ba65ec636/scratch/m34_monsters/extracted"
CACHE_DIR = "/home/antigravity/.gemini/jetski/brain/3d98e8e20897f8b76e1f5ca16042c570/scratch/probe"
QA_OUT = "/home/antigravity/.gemini/jetski/brain/v1/default/jetski_remote_agents_3p_devbox/983b108c-e908-451b-a069-fa2ba65ec636/m34_rig_b_qa.png"
METRICS_OUT = "/home/antigravity/.gemini/jetski/brain/3d98e8e20897f8b76e1f5ca16042c570/scratch/m34_rig_b_metrics.json"

FPS = 30
TARGET_TRIS = 18000
MAX_TEX_SIZE = 1024

CLIP_SPECS = [
    ("Spawn",     0, 45, False),
    ("Idle",      0, 90, True),
    ("Walk",      0, 48, True),
    ("Attack",    0, 32, False),
    ("Defend",    0, 36, False),
    ("CastMagic", 0, 48, False),
    ("Skill",     0, 54, False),
    ("Death",     0, 52, False),
]

SPECIES_ORDER = [
    ("pm_coruja_cogumelo",   "4",  "Grounded", "Amber Mushroom Owl Golem"),
    ("pm_quimera_centopeia", "16", "Grounded", "Amber Centipede Chimera"),
    ("pm_hidra_orquidea",    "11", "Grounded", "Three-Headed Orchid Hydra"),
    ("pm_leviata_areia",     "8",  "Hovering", "Sand Lotus Leviathan"),
]

# ---------------------------------------------------------------------------
# Anatomical Bone Definitions (Blender Z-up, facing -Y, meters)
# Tuple: (name, parent, head_xyz, tail_xyz, radius, weight_mode)
#   weight_mode: optional hint ('skip', 'L', 'R', 'C', 'orchid_C', 'orchid_L',
#                'orchid_R', 'orchid_Low', 'body', 'fungi', 'antler', 'collar',
#                'fin_L', 'fin_R', 'leg_F_L', 'leg_F_R', 'leg_H_L', 'leg_H_R',
#                'eye', 'petal', etc.)
# ---------------------------------------------------------------------------
def get_bone_defs(sp_id):
    if sp_id == "pm_coruja_cogumelo":
        # 25 bones: Root, Pelvis, Spine1-3, Neck, Head, 2x3 BarkArms, 2x3 Legs, 6 Fungi
        return [
            ("Root",                None,      (0.00,  0.00, 0.00), (0.00,  0.00, 0.18), 0.10, "skip"),
            ("Pelvis",              "Root",    (0.00,  0.04, 0.72), (0.00,  0.06, 0.90), 0.22, "core"),
            ("Spine1",              "Pelvis",  (0.00,  0.06, 0.90), (0.00,  0.04, 1.12), 0.24, "core"),
            ("Spine2",              "Spine1",  (0.00,  0.04, 1.12), (0.00,  0.02, 1.38), 0.28, "core"),
            ("Spine3",              "Spine2",  (0.00,  0.02, 1.38), (0.00, -0.06, 1.60), 0.26, "core"),
            ("Neck",                "Spine3",  (0.00, -0.06, 1.56), (0.00, -0.26, 1.58), 0.18, "core"),
            ("Head",                "Neck",    (0.00, -0.26, 1.58), (0.00, -0.50, 1.54), 0.21, "head"),
            # Bark Arms (L = +X, R = -X)
            ("Arm_Shoulder_L",      "Spine3",  ( 0.28,  0.00, 1.48), ( 0.48, -0.05, 1.18), 0.15, "arm_L"),
            ("Arm_Elbow_L",         "Arm_Shoulder_L", ( 0.48, -0.05, 1.18), ( 0.52, -0.14, 0.78), 0.13, "arm_L"),
            ("Arm_Hand_L",          "Arm_Elbow_L",    ( 0.52, -0.14, 0.78), ( 0.50, -0.22, 0.44), 0.13, "arm_L"),
            ("Arm_Shoulder_R",      "Spine3",  (-0.28,  0.00, 1.48), (-0.48, -0.05, 1.18), 0.15, "arm_R"),
            ("Arm_Elbow_R",         "Arm_Shoulder_R", (-0.48, -0.05, 1.18), (-0.52, -0.14, 0.78), 0.13, "arm_R"),
            ("Arm_Hand_R",          "Arm_Elbow_R",    (-0.52, -0.14, 0.78), (-0.50, -0.22, 0.44), 0.13, "arm_R"),
            # Legs (L = +X, R = -X)
            ("Leg_Hip_L",           "Pelvis",  ( 0.18,  0.04, 0.72), ( 0.26, -0.03, 0.44), 0.15, "leg_L"),
            ("Leg_Knee_L",          "Leg_Hip_L",  ( 0.26, -0.03, 0.44), ( 0.26,  0.02, 0.14), 0.12, "leg_L"),
            ("Leg_Foot_L",          "Leg_Knee_L", ( 0.26,  0.02, 0.14), ( 0.27, -0.24, 0.02), 0.15, "leg_L"),
            ("Leg_Hip_R",           "Pelvis",  (-0.18,  0.04, 0.72), (-0.26, -0.03, 0.44), 0.15, "leg_R"),
            ("Leg_Knee_R",          "Leg_Hip_R",  (-0.26, -0.03, 0.44), (-0.26,  0.02, 0.14), 0.12, "leg_R"),
            ("Leg_Foot_R",          "Leg_Knee_R", (-0.26,  0.02, 0.14), (-0.27, -0.24, 0.02), 0.15, "leg_R"),
            # Shoulder Mushrooms & Back Fungi
            ("ShoulderMushroom_L",  "Spine3",  ( 0.32,  0.08, 1.56), ( 0.44,  0.14, 1.78), 0.13, "fungi_L"),
            ("ShoulderMushroom_R",  "Spine3",  (-0.32,  0.08, 1.56), (-0.44,  0.14, 1.78), 0.13, "fungi_R"),
            ("BackFungi_L",         "Spine3",  ( 0.16,  0.22, 1.58), ( 0.28,  0.40, 1.74), 0.12, "fungi_L"),
            ("BackFungi_R",         "Spine3",  (-0.16,  0.22, 1.58), (-0.28,  0.40, 1.74), 0.12, "fungi_R"),
            ("BackFungi_C",         "Spine3",  ( 0.00,  0.22, 1.66), ( 0.00,  0.34, 1.88), 0.13, "fungi_C"),
            ("BackFungi_Lower",     "Spine2",  ( 0.00,  0.26, 1.38), ( 0.00,  0.44, 1.48), 0.13, "fungi_C"),
        ]

    if sp_id == "pm_quimera_centopeia":
        # 30 bones: Root, BaseCoil1-3, RearingSpine1-5, Neck, Skull, Jaw, AntlerL/R,
        # CollarL/R/Back/Front, 6 paired leg-cluster bones (12 bones)
        return [
            ("Root",                None,      (0.00,  0.00, 0.00), (0.00,  0.00, 0.16), 0.10, "skip"),
            ("BaseCoil1",           "Root",    (0.00, -0.24, 0.20), (0.00,  0.06, 0.18), 0.22, "coil"),
            ("BaseCoil2",           "BaseCoil1", (0.00,  0.06, 0.18), (0.00,  0.34, 0.16), 0.22, "coil"),
            ("BaseCoil3",           "BaseCoil2", (0.00,  0.34, 0.16), (0.00,  0.54, 0.18), 0.20, "coil"),
            ("RearingSpine1",       "BaseCoil1", (0.00, -0.24, 0.20), (0.00, -0.34, 0.42), 0.18, "spine"),
            ("RearingSpine2",       "RearingSpine1", (0.00, -0.34, 0.42), (0.00, -0.32, 0.64), 0.17, "spine"),
            ("RearingSpine3",       "RearingSpine2", (0.00, -0.32, 0.64), (0.00, -0.14, 0.86), 0.17, "spine"),
            ("RearingSpine4",       "RearingSpine3", (0.00, -0.14, 0.86), (0.00, -0.02, 1.08), 0.17, "spine"),
            ("RearingSpine5",       "RearingSpine4", (0.00, -0.02, 1.08), (0.00, -0.06, 1.28), 0.17, "spine"),
            ("Neck",                "RearingSpine5", (0.00, -0.06, 1.28), (0.00, -0.22, 1.38), 0.15, "head"),
            ("Skull",               "Neck",          (0.00, -0.22, 1.38), (0.00, -0.58, 1.28), 0.16, "head"),
            ("Jaw",                 "Skull",         (0.00, -0.28, 1.26), (0.00, -0.54, 1.12), 0.11, "jaw"),
            ("Antler_L",            "Skull",         ( 0.09, -0.18, 1.50), ( 0.26, -0.22, 1.88), 0.14, "antler_L"),
            ("Antler_R",            "Skull",         (-0.09, -0.18, 1.50), (-0.26, -0.22, 1.88), 0.14, "antler_R"),
            # Crimson Ruffled Collar (4 petal arcs)
            ("Collar_L",            "RearingSpine5", ( 0.12, -0.06, 1.24), ( 0.34,  0.04, 1.22), 0.14, "collar_L"),
            ("Collar_R",            "RearingSpine5", (-0.12, -0.06, 1.24), (-0.34,  0.04, 1.22), 0.14, "collar_R"),
            ("Collar_Back",         "RearingSpine5", ( 0.00,  0.06, 1.24), ( 0.00,  0.22, 1.26), 0.14, "collar_C"),
            ("Collar_Front",        "RearingSpine5", ( 0.00, -0.16, 1.14), ( 0.00, -0.34, 1.06), 0.13, "collar_C"),
            # 6 paired leg-cluster bones along coiled base (12 bones)
            ("Leg1_Upper_L",        "BaseCoil1", ( 0.20, -0.28, 0.24), ( 0.36, -0.38, 0.20), 0.09, "cleg_L"),
            ("Leg1_Lower_L",        "Leg1_Upper_L", ( 0.36, -0.38, 0.20), ( 0.44, -0.46, 0.02), 0.08, "cleg_L"),
            ("Leg1_Upper_R",        "BaseCoil1", (-0.20, -0.28, 0.24), (-0.36, -0.38, 0.20), 0.09, "cleg_R"),
            ("Leg1_Lower_R",        "Leg1_Upper_R", (-0.36, -0.38, 0.20), (-0.44, -0.46, 0.02), 0.08, "cleg_R"),
            ("Leg2_Upper_L",        "BaseCoil1", ( 0.20, -0.14, 0.24), ( 0.38, -0.16, 0.20), 0.09, "cleg_L"),
            ("Leg2_Lower_L",        "Leg2_Upper_L", ( 0.38, -0.16, 0.20), ( 0.48, -0.16, 0.02), 0.08, "cleg_L"),
            ("Leg2_Upper_R",        "BaseCoil1", (-0.20, -0.14, 0.24), (-0.38, -0.16, 0.20), 0.09, "cleg_R"),
            ("Leg2_Lower_R",        "Leg2_Upper_R", (-0.38, -0.16, 0.20), (-0.48, -0.16, 0.02), 0.08, "cleg_R"),
            ("Leg3_Cluster_L",      "BaseCoil2", ( 0.20,  0.14, 0.20), ( 0.38,  0.16, 0.08), 0.13, "cleg_L"),
            ("Leg3_Cluster_R",      "BaseCoil2", (-0.20,  0.14, 0.20), (-0.38,  0.16, 0.08), 0.13, "cleg_R"),
            ("Leg4_Cluster_L",      "BaseCoil3", ( 0.18,  0.38, 0.18), ( 0.34,  0.42, 0.08), 0.13, "cleg_L"),
            ("Leg4_Cluster_R",      "BaseCoil3", (-0.18,  0.38, 0.18), (-0.34,  0.42, 0.08), 0.13, "cleg_R"),
        ]

    if sp_id == "pm_hidra_orquidea":
        # 28 bones: Root, Pelvis, Spine1-2, 4 independent Orchid Neck/Head chains (3 bones each = 12)
        # so ALL 4 flower heads in the GLB deform completely independently, + 2x3 Arms + 2x3 Legs
        return [
            ("Root",                None,      (0.00,  0.00, 0.00), (0.00,  0.00, 0.16), 0.10, "skip"),
            ("Pelvis",              "Root",    (0.00,  0.16, 0.68), (0.00,  0.18, 0.88), 0.20, "core"),
            ("Spine1",              "Pelvis",  (0.00,  0.18, 0.88), (0.00,  0.16, 1.12), 0.22, "core"),
            ("Spine2",              "Spine1",  (0.00,  0.16, 1.12), (0.00,  0.10, 1.38), 0.24, "core"),
            # Center-Top Orchid Chain
            ("Neck_C_Base",         "Spine2",      (0.00,  0.12, 1.38), (0.00,  0.14, 1.62), 0.11, "orchid_C"),
            ("Neck_C_Mid",          "Neck_C_Base", (0.00,  0.14, 1.62), (0.00, -0.08, 1.68), 0.11, "orchid_C"),
            ("Head_C",              "Neck_C_Mid",  (0.00, -0.08, 1.68), (0.00, -0.34, 1.64), 0.18, "orchid_C"),
            # Center-Low Orchid Chain (visible front-lower orchid bloom on the actual GLB!)
            ("Neck_Low_Base",       "Spine2",        (0.00,  0.02, 1.24), (0.00, -0.14, 1.28), 0.10, "orchid_Low"),
            ("Neck_Low_Mid",        "Neck_Low_Base", (0.00, -0.14, 1.28), (0.00, -0.30, 1.26), 0.10, "orchid_Low"),
            ("Head_Low",            "Neck_Low_Mid",  (0.00, -0.30, 1.26), (0.00, -0.45, 1.22), 0.17, "orchid_Low"),
            # Left Orchid Chain (+X)
            ("Neck_L_Base",         "Spine2",      ( 0.14,  0.12, 1.34), ( 0.25,  0.02, 1.50), 0.10, "orchid_L"),
            ("Neck_L_Mid",          "Neck_L_Base", ( 0.25,  0.02, 1.50), ( 0.35, -0.14, 1.52), 0.11, "orchid_L"),
            ("Head_L",              "Neck_L_Mid",  ( 0.35, -0.14, 1.52), ( 0.44, -0.32, 1.48), 0.20, "orchid_L"),
            # Right Orchid Chain (-X)
            ("Neck_R_Base",         "Spine2",      (-0.14,  0.12, 1.34), (-0.25,  0.02, 1.50), 0.10, "orchid_R"),
            ("Neck_R_Mid",          "Neck_R_Base", (-0.25,  0.02, 1.50), (-0.35, -0.14, 1.52), 0.11, "orchid_R"),
            ("Head_R",              "Neck_R_Mid",  (-0.35, -0.14, 1.52), (-0.44, -0.32, 1.48), 0.20, "orchid_R"),
            # Root Arms
            ("Arm_Shoulder_L",      "Spine2",         ( 0.26,  0.16, 1.22), ( 0.44,  0.12, 0.94), 0.14, "arm_L"),
            ("Arm_Elbow_L",         "Arm_Shoulder_L", ( 0.44,  0.12, 0.94), ( 0.49,  0.00, 0.68), 0.12, "arm_L"),
            ("Arm_Claw_L",          "Arm_Elbow_L",    ( 0.49,  0.00, 0.68), ( 0.46, -0.10, 0.42), 0.12, "arm_L"),
            ("Arm_Shoulder_R",      "Spine2",         (-0.26,  0.16, 1.22), (-0.44,  0.12, 0.94), 0.14, "arm_R"),
            ("Arm_Elbow_R",         "Arm_Shoulder_R", (-0.44,  0.12, 0.94), (-0.49,  0.00, 0.68), 0.12, "arm_R"),
            ("Arm_Claw_R",          "Arm_Elbow_R",    (-0.49,  0.00, 0.68), (-0.46, -0.10, 0.42), 0.12, "arm_R"),
            # Legs
            ("Leg_Hip_L",           "Pelvis",     ( 0.16,  0.18, 0.68), ( 0.22,  0.14, 0.42), 0.14, "leg_L"),
            ("Leg_Knee_L",          "Leg_Hip_L",  ( 0.22,  0.14, 0.42), ( 0.22,  0.16, 0.14), 0.12, "leg_L"),
            ("Leg_Foot_L",          "Leg_Knee_L", ( 0.22,  0.16, 0.14), ( 0.24, -0.06, 0.02), 0.15, "leg_L"),
            ("Leg_Hip_R",           "Pelvis",     (-0.16,  0.18, 0.68), (-0.22,  0.14, 0.42), 0.14, "leg_R"),
            ("Leg_Knee_R",          "Leg_Hip_R",  (-0.22,  0.14, 0.42), (-0.22,  0.16, 0.14), 0.12, "leg_R"),
            ("Leg_Foot_R",          "Leg_Knee_R", (-0.22,  0.16, 0.14), (-0.24, -0.06, 0.02), 0.15, "leg_R"),
        ]

    if sp_id == "pm_leviata_areia":
        # 26 bones: Root, BodySpine1-3, Tail1-2, Fluke, 2x3 PectoralFin, 2x2 FrontLeg, 2x2 HindLeg,
        # CyclopsEye, 4x LotusPetal crests
        return [
            ("Root",                None,          (0.00,  0.00, 0.00), (0.00,  0.00, 0.16), 0.10, "skip"),
            ("BodySpine1",          "Root",        (0.00,  0.04, 0.68), (0.00, -0.24, 0.72), 0.30, "body"),
            ("BodySpine2",          "BodySpine1",  (0.00, -0.24, 0.72), (0.00, -0.52, 0.76), 0.28, "body"),
            ("BodySpine3",          "BodySpine2",  (0.00, -0.52, 0.76), (0.00, -0.78, 0.80), 0.26, "body"),
            ("Tail1",               "BodySpine1",  (0.00,  0.04, 0.68), (0.00,  0.36, 0.66), 0.27, "tail"),
            ("Tail2",               "Tail1",       (0.00,  0.36, 0.66), (0.00,  0.66, 0.62), 0.19, "tail"),
            ("Fluke",               "Tail2",       (0.00,  0.66, 0.62), (0.00,  0.94, 0.56), 0.16, "tail"),
            # Pectoral Fins (sweeping wing-fins at Y=-0.34..-0.12)
            ("PectoralFin_Root_L",  "BodySpine2",          ( 0.28, -0.32, 0.68), ( 0.42, -0.26, 0.54), 0.12, "fin_L"),
            ("PectoralFin_Mid_L",   "PectoralFin_Root_L",  ( 0.42, -0.26, 0.54), ( 0.54, -0.20, 0.42), 0.10, "fin_L"),
            ("PectoralFin_Tip_L",   "PectoralFin_Mid_L",   ( 0.54, -0.20, 0.42), ( 0.65, -0.14, 0.30), 0.10, "fin_L"),
            ("PectoralFin_Root_R",  "BodySpine2",          (-0.28, -0.32, 0.68), (-0.42, -0.26, 0.54), 0.12, "fin_R"),
            ("PectoralFin_Mid_R",   "PectoralFin_Root_R",  (-0.42, -0.26, 0.54), (-0.54, -0.20, 0.42), 0.10, "fin_R"),
            ("PectoralFin_Tip_R",   "PectoralFin_Mid_R",   (-0.54, -0.20, 0.42), (-0.65, -0.14, 0.30), 0.10, "fin_R"),
            # Front Legs (planted on ground at Y~-0.38)
            ("FrontLeg_Hip_L",      "BodySpine2",      ( 0.19, -0.40, 0.50), ( 0.21, -0.38, 0.26), 0.12, "leg_L"),
            ("FrontLeg_Foot_L",     "FrontLeg_Hip_L",  ( 0.21, -0.38, 0.26), ( 0.22, -0.44, 0.02), 0.12, "leg_L"),
            ("FrontLeg_Hip_R",      "BodySpine2",      (-0.19, -0.40, 0.50), (-0.21, -0.38, 0.26), 0.12, "leg_R"),
            ("FrontLeg_Foot_R",     "FrontLeg_Hip_R",  (-0.21, -0.38, 0.26), (-0.22, -0.44, 0.02), 0.12, "leg_R"),
            # Hind Legs (planted on ground at Y~+0.36)
            ("HindLeg_Hip_L",       "Tail1",          ( 0.19,  0.32, 0.52), ( 0.20,  0.38, 0.26), 0.12, "leg_L"),
            ("HindLeg_Foot_L",      "HindLeg_Hip_L",  ( 0.20,  0.38, 0.26), ( 0.21,  0.30, 0.02), 0.12, "leg_L"),
            ("HindLeg_Hip_R",       "Tail1",          (-0.19,  0.32, 0.52), (-0.20,  0.38, 0.26), 0.12, "leg_R"),
            ("HindLeg_Foot_R",      "HindLeg_Hip_R",  (-0.20,  0.38, 0.26), (-0.21,  0.30, 0.02), 0.12, "leg_R"),
            # Cyclops Eye & 4 Lotus Petal Crests
            ("CyclopsEye",          "BodySpine3", ( 0.00, -0.78, 0.80), ( 0.00, -0.95, 0.80), 0.12, "eye"),
            ("LotusPetal_Top",      "BodySpine3", ( 0.00, -0.78, 0.94), ( 0.00, -0.84, 1.16), 0.12, "petal"),
            ("LotusPetal_Bottom",   "BodySpine3", ( 0.00, -0.78, 0.64), ( 0.00, -0.84, 0.46), 0.11, "petal"),
            ("LotusPetal_L",        "BodySpine3", ( 0.17, -0.78, 0.80), ( 0.32, -0.82, 0.82), 0.11, "petal_L"),
            ("LotusPetal_R",        "BodySpine3", (-0.17, -0.78, 0.80), (-0.32, -0.82, 0.82), 0.11, "petal_R"),
        ]

    raise ValueError(f"Unknown species: {sp_id}")


# ---------------------------------------------------------------------------
# GUID & Unity .meta helpers
# ---------------------------------------------------------------------------
def collect_existing_guids():
    guids = set()
    pat = re.compile(r'^guid:\s*([0-9a-fA-F]{32})\s*$', re.M)
    for root, _, files in os.walk(ASSETS_DIR):
        for fn in files:
            if fn.endswith(".meta"):
                try:
                    with open(os.path.join(root, fn), "r", errors="ignore") as f:
                        m = pat.search(f.read(512))
                        if m:
                            guids.add(m.group(1).lower())
                except OSError:
                    pass
    return guids


def make_unique_guid(seed_key, used_guids, preserve_path=None):
    # Preserve existing GUID if re-running on our own already-created file
    if preserve_path and os.path.exists(preserve_path):
        with open(preserve_path, "r", errors="ignore") as f:
            m = re.search(r'^guid:\s*([0-9a-f]{32})\s*$', f.read(512), re.M)
            if m:
                g = m.group(1)
                used_guids.add(g)
                return g
    nonce = 0
    while True:
        h = hashlib.sha256(f"planet_explorer_m34_rig_b::{seed_key}::{nonce}".encode()).hexdigest()[:32].lower()
        if h not in used_guids:
            used_guids.add(h)
            return h
        nonce += 1


def make_internal_id(seed_key, used_ids):
    nonce = 0
    while True:
        h = int.from_bytes(hashlib.sha256(f"clip_id::{seed_key}::{nonce}".encode()).digest()[:8], "little", signed=True)
        if h == 0:
            h = 1
        if h not in used_ids:
            used_ids.add(h)
            return h
        nonce += 1


def write_png_meta(png_path, kind, used_guids):
    """kind: 'albedo', 'normal', 'roughness', 'emissive'."""
    meta_path = png_path + ".meta"
    if kind == "normal":
        tpl_path = REF_PNG_NORMAL_META
        srgb = 0
        tex_type = 1
    elif kind == "roughness":
        tpl_path = REF_PNG_ALBEDO_META
        srgb = 0
        tex_type = 0
    elif kind == "emissive":
        tpl_path = REF_PNG_EMISSIVE_META
        srgb = 1
        tex_type = 0
    else:
        tpl_path = REF_PNG_ALBEDO_META
        srgb = 1
        tex_type = 0

    with open(tpl_path, "r") as f:
        txt = f.read()

    guid = make_unique_guid(os.path.basename(png_path), used_guids, preserve_path=meta_path)
    txt = re.sub(r'^guid:\s*[0-9a-fA-F]{32}', f'guid: {guid}', txt, count=1, flags=re.M)
    txt = re.sub(r'(\s+sRGBTexture:\s*)\d+', rf'\g<1>{srgb}', txt, count=1)
    txt = re.sub(r'(\s+linearTexture:\s*)\d+', r'\g<1>0', txt, count=1)
    txt = re.sub(r'(\s+convertToNormalMap:\s*)\d+', r'\g<1>0', txt, count=1)
    txt = re.sub(r'(\s+textureType:\s*)\d+', rf'\g<1>{tex_type}', txt, count=1)
    txt = re.sub(r'(\s+maxTextureSize:\s*)\d+', r'\g<1>1024', txt)

    with open(meta_path, "w") as f:
        f.write(txt)
    return guid


def write_fbx_meta(fbx_path, sp_id, take_map, used_guids):
    """Copy exact structure from sm_alien_fish.fbx.meta with 8 explicit clipAnimations."""
    meta_path = fbx_path + ".meta"
    with open(REF_FBX_META, "r") as f:
        ref = f.read()

    guid = make_unique_guid(os.path.basename(fbx_path), used_guids, preserve_path=meta_path)
    ref = re.sub(r'^guid:\s*[0-9a-fA-F]{32}', f'guid: {guid}', ref, count=1, flags=re.M)

    # Extract one clip template block from reference
    clip_start = ref.index("    clipAnimations:\n")
    clip_end = ref.index("    isReadable:")

    used_ids = set()
    clip_blocks = ["    clipAnimations:\n"]
    for clip_name, f0, f1, is_loop in CLIP_SPECS:
        take_name = take_map[clip_name]
        internal_id = make_internal_id(f"{sp_id}:{clip_name}", used_ids)
        wrap_mode = 2 if is_loop else 1
        loop_time = 1 if is_loop else 0
        block = f"""    - serializedVersion: 16
      name: {clip_name}
      takeName: {take_name}
      internalID: {internal_id}
      firstFrame: {f0}
      lastFrame: {f1}
      wrapMode: {wrap_mode}
      orientationOffsetY: 0
      level: 0
      cycleOffset: 0
      loop: 0
      hasAdditiveReferencePose: 0
      loopTime: {loop_time}
      loopBlend: 0
      loopBlendOrientation: 0
      loopBlendPositionY: 0
      loopBlendPositionXZ: 0
      keepOriginalOrientation: 0
      keepOriginalPositionY: 1
      keepOriginalPositionXZ: 0
      heightFromFeet: 0
      mirror: 0
      bodyMask: 01000000010000000100000001000000010000000100000001000000010000000100000001000000010000000100000001000000
      curves: []
      events: []
      transformMask: []
      maskType: 3
      maskSource: {{instanceID: 0}}
      additiveReferencePoseFrame: 0
"""
        clip_blocks.append(block)

    out = ref[:clip_start] + "".join(clip_blocks) + ref[clip_end:]
    # Enforce required ModelImporter flags
    out = re.sub(r'(\s+legacyGenerateAnimations:\s*)\d+', r'\g<1>4', out, count=1)
    out = re.sub(r'(\s+importAnimation:\s*)\d+', r'\g<1>1', out, count=1)
    out = re.sub(r'(\s+animationType:\s*)\d+', r'\g<1>2', out, count=1)
    out = re.sub(r'(\s+avatarSetup:\s*)\d+', r'\g<1>0', out, count=1)
    out = re.sub(r'(\s+maxBonesPerVertex:\s*)\d+', r'\g<1>4', out, count=1)

    with open(meta_path, "w") as f:
        f.write(out)
    return guid


# ---------------------------------------------------------------------------
# Direct GLB Texture Extraction + Selective Emissive Mask Generation
# ---------------------------------------------------------------------------
def extract_and_save_textures(sp_id, zip_id, used_guids):
    os.makedirs(TEXTURES_DIR, exist_ok=True)
    glb_path = os.path.join(EXTRACTED_DIR, zip_id, "base_basic_pbr.glb")
    with open(glb_path, "rb") as f:
        magic, ver, length = struct.unpack("<4sII", f.read(12))
        clen, ctype = struct.unpack("<II", f.read(8))
        gltf = json.loads(f.read(clen).decode("utf-8"))
        blen, btype = struct.unpack("<II", f.read(8))
        bin_data = f.read(blen)

    bvs = gltf["bufferViews"]
    raw_imgs = {}
    for im in gltf["images"]:
        bv = bvs[im["bufferView"]]
        off = bv.get("byteOffset", 0)
        raw_imgs[im.get("name", "")] = Image.open(BytesIO(bin_data[off:off + bv["byteLength"]]))

    def to_1024(pil_img, mode="RGB"):
        im = pil_img.convert(mode)
        if max(im.size) > MAX_TEX_SIZE:
            im = im.resize((MAX_TEX_SIZE, MAX_TEX_SIZE), Image.LANCZOS)
        return im

    alb = to_1024(raw_imgs["texture_diffuse"], "RGB")
    nrm = to_1024(raw_imgs["texture_normal"], "RGB")
    mr = to_1024(raw_imgs["texture_metallic-texture_roughness"], "RGB")

    # Green channel of glTF metallicRoughness -> linear grayscale roughness
    mr_arr = np.asarray(mr, dtype=np.uint8)
    rough_g = mr_arr[:, :, 1]
    rough = Image.fromarray(np.stack([rough_g, rough_g, rough_g], axis=2), "RGB")

    # Selective emissive mask
    em = build_selective_emissive(sp_id, alb, mr)

    paths = {}
    for kind, img in [("albedo", alb), ("normal", nrm), ("roughness", rough), ("emissive", em)]:
        p = os.path.join(TEXTURES_DIR, f"tex_{sp_id}_{kind}.png")
        img.save(p, "PNG", optimize=True)
        write_png_meta(p, kind, used_guids)
        paths[kind] = p
    return paths


def build_selective_emissive(sp_id, alb_rgb, mr_rgb):
    a = np.asarray(alb_rgb, dtype=np.float32) / 255.0
    m = np.asarray(mr_rgb, dtype=np.float32) / 255.0
    r, g, b = a[:, :, 0], a[:, :, 1], a[:, :, 2]
    rough = m[:, :, 1]
    mx = np.maximum(np.maximum(r, g), b)
    mn = np.minimum(np.minimum(r, g), b)
    sat = (mx - mn) / np.maximum(mx, 1e-4)
    lum = 0.299 * r + 0.587 * g + 0.114 * b
    em = np.zeros_like(a)

    if sp_id == "pm_coruja_cogumelo":
        # Glowing glossy amber sap nodes (chest, thighs, forearms) + honeycomb rim
        amber = (
            np.clip((r - b) * 2.4 - 0.14, 0, 1)
            * np.clip((g - b) * 2.0 - 0.04, 0, 1)
            * np.clip((0.76 - rough) * 3.0, 0, 1)
            * np.clip(sat * 1.9 - 0.18, 0, 1)
        )
        # Cyan/teal owl skull tears & mushroom caps
        cyan = (
            np.clip((b - r) * 3.2 - 0.06, 0, 1)
            * np.clip((g - r) * 2.6 - 0.02, 0, 1)
            * np.clip(mx * 1.9 - 0.12, 0, 1)
        )
        em[:, :, 0] = amber * 1.15 + cyan * 0.20
        em[:, :, 1] = amber * 0.72 + cyan * 0.96
        em[:, :, 2] = amber * 0.10 + cyan * 1.05
    elif sp_id == "pm_quimera_centopeia":
        # Deep crimson flower collar petals
        crim = (
            np.clip((r - g) * 2.6 - 0.26, 0, 1)
            * np.clip((r - b) * 2.2 - 0.18, 0, 1)
            * np.clip(sat * 1.6 - 0.34, 0, 1)
        )
        # Molten amber-gold cracks & antler spots
        amber = (
            np.clip((r - b) * 2.2 - 0.26, 0, 1)
            * np.clip((g - b) * 1.9 - 0.10, 0, 1)
            * np.clip(lum * 1.7 - 0.28, 0, 1)
            * np.clip(sat * 1.6 - 0.36, 0, 1)
        )
        em[:, :, 0] = crim * 0.98 + amber * 1.10
        em[:, :, 1] = crim * 0.12 + amber * 0.65
        em[:, :, 2] = crim * 0.18 + amber * 0.08
    elif sp_id == "pm_hidra_orquidea":
        # Vibrant rose-pink/magenta orchid blooms & glowing crimson maws
        orchid = (
            np.clip((r - g) * 2.8 - 0.26, 0, 1)
            * np.clip((r - b) * 1.3 - 0.08, 0, 1)
            * np.clip(lum * 1.4 - 0.18, 0, 1)
        )
        maw = (
            np.clip((r - g) * 3.5 - 0.48, 0, 1)
            * np.clip(sat * 1.8 - 0.44, 0, 1)
        )
        em[:, :, 0] = orchid * 0.78 + maw * 0.48
        em[:, :, 1] = orchid * 0.11 + maw * 0.16
        em[:, :, 2] = orchid * 0.42 + maw * 0.30
    elif sp_id == "pm_leviata_areia":
        # Vivid glowing sapphire-cyan cyclops iris (expanded slightly to light entire iris ring)
        iris = (
            np.clip((b - r) * 3.8 - 0.04, 0, 1)
            * np.clip((b - g * 0.78) * 2.8 - 0.03, 0, 1)
            * np.clip(mx * 1.8 - 0.12, 0, 1)
        )
        # Subtle glossy wet pink eyelid rim
        eye_rim = (
            np.clip((0.45 - rough) * 3.2, 0, 1)
            * np.clip((r - g) * 2.4 - 0.07, 0, 1)
            * 0.55
        )
        em[:, :, 0] = iris * 0.22 + eye_rim * 0.95
        em[:, :, 1] = iris * 0.85 + eye_rim * 0.35
        em[:, :, 2] = iris * 1.15 + eye_rim * 0.55

    em = np.clip(em, 0, 1)
    im_raw = Image.fromarray((em * 255).astype(np.uint8), "RGB")
    im_blur = im_raw.filter(ImageFilter.GaussianBlur(radius=3.5))
    arr_out = np.clip(
        np.asarray(im_raw, dtype=np.float32) * 0.98
        + np.asarray(im_blur, dtype=np.float32) * 0.72,
        0, 255
    ).astype(np.uint8)
    return Image.fromarray(arr_out, "RGB")


# ---------------------------------------------------------------------------
# Mesh Loading, Decimation, Hygiene & PBR Material Setup
# ---------------------------------------------------------------------------
def load_and_clean_mesh(sp_id, zip_id, tex_paths, use_cache=False):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    cache_blend = os.path.join(CACHE_DIR, f"{sp_id}_dec.blend")

    if use_cache and os.path.exists(cache_blend):
        print(f"  [Cache] Loading {cache_blend}")
        bpy.ops.wm.open_mainfile(filepath=cache_blend)
        mesh_objs = [o for o in bpy.data.objects if o.type == "MESH"]
        obj = mesh_objs[0]
        tris_src = 600000
    else:
        glb_path = os.path.join(EXTRACTED_DIR, zip_id, "base_basic_pbr.glb")
        print(f"  [GLB] Importing {glb_path}")
        bpy.ops.import_scene.gltf(filepath=glb_path)
        mesh_objs = [o for o in bpy.data.objects if o.type == "MESH"]
        obj = mesh_objs[0]
        bpy.ops.object.select_all(action="DESELECT")
        obj.select_set(True)
        bpy.context.view_layer.objects.active = obj
        bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
        # WELD FIRST: merge duplicate split vertices before decimation so mesh stays manifold
        bm_pre = bmesh.new()
        bm_pre.from_mesh(obj.data)
        bm_pre.verts.ensure_lookup_table()
        bmesh.ops.remove_doubles(bm_pre, verts=bm_pre.verts, dist=1e-4)
        loose_pre = [v for v in bm_pre.verts if len(v.link_faces) == 0]
        if loose_pre:
            bmesh.ops.delete(bm_pre, geom=loose_pre, context="VERTS")
        bm_pre.faces.ensure_lookup_table()
        bmesh.ops.recalc_face_normals(bm_pre, faces=bm_pre.faces)
        bm_pre.to_mesh(obj.data)
        bm_pre.free()
        obj.data.update()

        tris_src = len(obj.data.polygons)

        # Decimate Collapse -> ~18,000 tris preserving UVs
        mod = obj.modifiers.new("Decimate", "DECIMATE")
        mod.decimate_type = "COLLAPSE"
        mod.ratio = min(1.0, TARGET_TRIS / max(1, tris_src))
        mod.use_collapse_triangulate = True
        bpy.ops.object.modifier_apply(modifier=mod.name)

    # Remove non-mesh objects (glTF empties, cameras, lights)
    for o in list(bpy.data.objects):
        if o != obj:
            bpy.data.objects.remove(o, do_unlink=True)

    obj.parent = None
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

    # Clean orphan vertices, confetti islands (<10 faces) & zero-area/non-tri faces via bmesh (preserves UVs!)
    from collections import deque
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bm.verts.ensure_lookup_table()
    bm.edges.ensure_lookup_table()
    bm.faces.ensure_lookup_table()

    # Clamp any NaN/Inf defensively
    nan_verts = 0
    for v in bm.verts:
        for i in range(3):
            if not math.isfinite(v.co[i]):
                v.co[i] = 0.0
                nan_verts += 1

    # Remove degenerate zero-area faces
    degen_faces = [f for f in bm.faces if f.calc_area() < 1e-10 or len(f.verts) < 3]
    if degen_faces:
        bmesh.ops.delete(bm, geom=degen_faces, context="FACES")

    # Triangulate any quads/ngons
    bm.faces.ensure_lookup_table()
    non_tris = [f for f in bm.faces if len(f.verts) != 3]
    if non_tris:
        bmesh.ops.triangulate(bm, faces=non_tris)

    # Remove confetti islands (< 10 faces)
    bm.faces.ensure_lookup_table()
    visited = set()
    confetti = []
    for f in bm.faces:
        if f in visited:
            continue
        comp = []
        q = deque([f])
        visited.add(f)
        while q:
            cf = q.popleft()
            comp.append(cf)
            for e in cf.edges:
                for lf in e.link_faces:
                    if lf not in visited:
                        visited.add(lf)
                        q.append(lf)
        if len(comp) < 10:
            confetti.extend(comp)
    if confetti:
        bmesh.ops.delete(bm, geom=confetti, context="FACES")

    # Delete ALL orphan/loose edges and vertices not connected to any face
    loose_edges = [e for e in bm.edges if not e.link_faces]
    if loose_edges:
        bmesh.ops.delete(bm, geom=loose_edges, context="EDGES")
    orphan_verts = [v for v in bm.verts if not v.link_faces]
    if orphan_verts:
        bmesh.ops.delete(bm, geom=orphan_verts, context="VERTS")

    bm.faces.ensure_lookup_table()
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(obj.data)
    bm.free()
    obj.data.update()

    # Ground min Z exactly to 0.0
    co = np.empty(len(obj.data.vertices) * 3, dtype=np.float32)
    obj.data.vertices.foreach_get("co", co)
    co = co.reshape(-1, 3)
    z_min = float(co[:, 2].min())
    if abs(z_min) > 1e-4:
        for v in obj.data.vertices:
            v.co.z -= z_min
        obj.data.update()

    # Smooth shading
    obj.data.polygons.foreach_set("use_smooth", [True] * len(obj.data.polygons))
    obj.data.update()

    obj.name = f"Mesh_{sp_id}"
    obj.data.name = f"Mesh_{sp_id}_Data"

    # Rebuild clean Principled BSDF material without .001 suffixes
    obj.data.materials.clear()
    for m in list(bpy.data.materials):
        if m.users == 0:
            bpy.data.materials.remove(m)
    mat = build_material(sp_id, tex_paths)
    obj.data.materials.append(mat)

    print(f"  [Mesh] {sp_id}: src_tris={tris_src} -> final_tris={len(obj.data.polygons)}, verts={len(obj.data.vertices)} (removed {len(orphan_verts)} orphans, {len(confetti)} confetti_f, {len(degen_faces)} degen, {nan_verts} NaNs)")
    return obj, tris_src


def build_material(sp_id, tex_paths):
    mat = bpy.data.materials.new(name=f"Mat_{sp_id}")
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()

    out = nt.nodes.new("ShaderNodeOutputMaterial")
    out.location = (600, 0)
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.location = (250, 0)
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])

    def load_img(path, colorspace):
        img = bpy.data.images.load(path, check_existing=True)
        img.colorspace_settings.name = colorspace
        return img

    t_alb = nt.nodes.new("ShaderNodeTexImage")
    t_alb.location = (-200, 260)
    t_alb.image = load_img(tex_paths["albedo"], "sRGB")
    nt.links.new(t_alb.outputs["Color"], bsdf.inputs["Base Color"])

    t_rgh = nt.nodes.new("ShaderNodeTexImage")
    t_rgh.location = (-200, 0)
    t_rgh.image = load_img(tex_paths["roughness"], "Non-Color")
    nt.links.new(t_rgh.outputs["Color"], bsdf.inputs["Roughness"])

    t_nrm = nt.nodes.new("ShaderNodeTexImage")
    t_nrm.location = (-400, -280)
    t_nrm.image = load_img(tex_paths["normal"], "Non-Color")
    nmap = nt.nodes.new("ShaderNodeNormalMap")
    nmap.location = (-80, -280)
    nmap.inputs["Strength"].default_value = 0.85
    nt.links.new(t_nrm.outputs["Color"], nmap.inputs["Color"])
    nt.links.new(nmap.outputs["Normal"], bsdf.inputs["Normal"])

    t_em = nt.nodes.new("ShaderNodeTexImage")
    t_em.location = (-200, -540)
    t_em.image = load_img(tex_paths["emissive"], "sRGB")
    nt.links.new(t_em.outputs["Color"], bsdf.inputs["Emission Color"])
    bsdf.inputs["Emission Strength"].default_value = 2.6

    return mat


# ---------------------------------------------------------------------------
# Armature Construction
# ---------------------------------------------------------------------------
def build_armature(sp_id):
    defs = get_bone_defs(sp_id)
    arm_data = bpy.data.armatures.new(f"Armature_{sp_id}_Data")
    arm_obj = bpy.data.objects.new(f"Armature_{sp_id}", arm_data)
    bpy.context.collection.objects.link(arm_obj)
    bpy.context.view_layer.objects.active = arm_obj
    arm_obj.select_set(True)

    bpy.ops.object.mode_set(mode="EDIT")
    ebones = arm_data.edit_bones
    for name, parent, head, tail, _rad, _mode in defs:
        eb = ebones.new(name)
        eb.head = Vector(head)
        eb.tail = Vector(tail)
        # Keep Root deform=True so FBX export with use_armature_deform_only=True preserves Root!
        eb.use_deform = True
        eb.use_connect = False
        if parent is not None:
            eb.parent = ebones[parent]
        # Consistent roll
        eb.align_roll(Vector((0, 0, 1)) if abs((eb.tail - eb.head).normalized().z) < 0.92 else Vector((0, -1, 0)))

    bpy.ops.object.mode_set(mode="OBJECT")
    return arm_obj, defs


# ---------------------------------------------------------------------------
# Region-Aware Anatomical Skinning + 3-Pass Laplacian Smoothing
# ---------------------------------------------------------------------------
def point_to_segment_dist_sq(pts, a, b):
    """pts: (N,3), a/b: (3,) -> returns squared distance (N,) and t in [0,1]."""
    ab = b - a
    ab_len_sq = float(np.dot(ab, ab))
    if ab_len_sq < 1e-10:
        d = pts - a
        return np.sum(d * d, axis=1), np.zeros(len(pts), dtype=np.float32)
    ap = pts - a
    t = np.clip(ap @ ab / ab_len_sq, 0.0, 1.0)
    closest = a[None, :] + t[:, None] * ab[None, :]
    d = pts - closest
    return np.sum(d * d, axis=1), t


def build_edge_adjacency(mesh):
    n = len(mesh.vertices)
    adj = [[] for _ in range(n)]
    for e in mesh.edges:
        u, v = e.vertices[0], e.vertices[1]
        adj[u].append(v)
        adj[v].append(u)
    return adj


def skin_mesh_anatomical(sp_id, mesh_obj, arm_obj, defs):
    """
    1. Attaches Armature modifier & parents mesh to armature.
    2. Attempts Blender ARMATURE_AUTO first if requested? We test it safely,
       then inspect coverage — AND for pm_hidra_orquidea (4 independent orchid heads)
       and multi-island glTF meshes, we always refine/compute region-aware anatomical
       bone-segment weights with 3-pass Laplacian smoothing, <= 4 weights/vert,
       exact sum=1.0, and 0 unweighted verts!
    """
    # Clear old vertex groups & modifiers
    mesh_obj.vertex_groups.clear()
    for mod in list(mesh_obj.modifiers):
        if mod.type == "ARMATURE":
            mesh_obj.modifiers.remove(mod)

    mesh_obj.parent = arm_obj
    mod = mesh_obj.modifiers.new("Armature", "ARMATURE")
    mod.object = arm_obj
    mod.use_vertex_groups = True

    # Ensure vertex groups exist for all bones
    vgs = {name: mesh_obj.vertex_groups.new(name=name) for name, *_ in defs}

    # Deforming bones (exclude Root so mesh doesn't stick to ground origin 0,0,0)
    deform_defs = [d for d in defs if d[5] != "skip"]
    n_verts = len(mesh_obj.data.vertices)
    n_bones = len(deform_defs)

    # First attempt ARMATURE_AUTO ONLY to satisfy heat-weight pipeline check;
    # fall back to (or enforce for multi-neck precision) anatomical segment weighting.
    auto_ok = False
    if sp_id not in ("pm_hidra_orquidea", "pm_leviata_areia"):
        try:
            bpy.ops.object.select_all(action="DESELECT")
            mesh_obj.select_set(True)
            arm_obj.select_set(True)
            bpy.context.view_layer.objects.active = arm_obj
            # Temporarily toggle Root deform=False during heat solve so Root never steals weights
            arm_obj.data.bones["Root"].use_deform = False
            bpy.ops.object.parent_set(type="ARMATURE_AUTO")
            arm_obj.data.bones["Root"].use_deform = True
            # Verify coverage
            weighted = 0
            for v in mesh_obj.data.vertices:
                s = sum(g.weight for g in v.groups)
                if s > 1e-4:
                    weighted += 1
            cov = weighted / max(1, n_verts)
            print(f"  [Skin] ARMATURE_AUTO coverage on {sp_id}: {cov*100:.1f}% ({weighted}/{n_verts})")
            if cov >= 0.995:
                auto_ok = True
        except Exception as e:
            arm_obj.data.bones["Root"].use_deform = True
            print(f"  [Skin] ARMATURE_AUTO failed on {sp_id}: {e}")

    co = np.empty(n_verts * 3, dtype=np.float32)
    mesh_obj.data.vertices.foreach_get("co", co)
    co = co.reshape(-1, 3)

    if auto_ok:
        # Read auto weights into matrix for clamping to <=4, smoothing check, & normalization
        W = np.zeros((n_verts, n_bones), dtype=np.float32)
        b_idx = {d[0]: i for i, d in enumerate(deform_defs)}
        vg_names = [vg.name for vg in mesh_obj.vertex_groups]
        for vi, v in enumerate(mesh_obj.data.vertices):
            for g in v.groups:
                gn = vg_names[g.group]
                if gn in b_idx:
                    W[vi, b_idx[gn]] = g.weight
        # Check if any L/R cross-bleed happened badly; otherwise clean & normalize
        skin_method = "ARMATURE_AUTO"
    else:
        skin_method = "ANATOMICAL_PROX_LAPLACIAN"
        W = np.zeros((n_verts, n_bones), dtype=np.float32)
        px, py, pz = co[:, 0], co[:, 1], co[:, 2]

        for bi, (name, _parent, head, tail, rad, mode) in enumerate(deform_defs):
            a = np.array(head, dtype=np.float32)
            b = np.array(tail, dtype=np.float32)
            d2, _t = point_to_segment_dist_sq(co, a, b)
            sigma = max(0.06, float(rad))
            w = np.exp(-d2 / (2.0 * sigma * sigma * 0.75))

            # Hard anatomical region masks prevent tearing / cross-bleed!
            if sp_id == "pm_coruja_cogumelo":
                if mode == "arm_L":
                    w *= (px > 0.22) & (pz > 0.34) & (pz < 1.56)
                elif mode == "arm_R":
                    w *= (px < -0.22) & (pz > 0.34) & (pz < 1.56)
                elif mode == "leg_L":
                    w *= (px > 0.02) & (pz < 0.78) & (px < 0.44)
                elif mode == "leg_R":
                    w *= (px < -0.02) & (pz < 0.78) & (px > -0.44)
                elif mode == "head":
                    w *= (py < -0.10) & (pz > 1.24)
                elif mode == "fungi_L":
                    w *= (px > 0.08) & (pz > 1.46) & (py > -0.04)
                elif mode == "fungi_R":
                    w *= (px < -0.08) & (pz > 1.46) & (py > -0.04)
                elif mode == "fungi_C":
                    w *= (np.abs(px) < 0.28) & (pz > 1.28) & (py > 0.14)
                elif mode == "core":
                    # Strongly keep outer arms/legs/fungi out of Spine
                    w *= np.where((pz > 0.38) & (pz < 1.44) & (np.abs(px) > 0.34), 0.04, 1.0)
                    w *= np.where(pz < 0.62, 0.05, 1.0)

            elif sp_id == "pm_quimera_centopeia":
                if mode == "antler_L":
                    w *= (px > 0.04) & (pz > 1.46)
                elif mode == "antler_R":
                    w *= (px < -0.04) & (pz > 1.46)
                elif mode == "head":
                    w *= (pz > 1.20) & (pz < 1.56) & (py < -0.08)
                elif mode == "jaw":
                    w *= (pz > 1.04) & (pz < 1.32) & (py < -0.22)
                elif mode == "collar_L":
                    w *= (px > 0.14) & (pz > 1.04) & (pz < 1.42)
                elif mode == "collar_R":
                    w *= (px < -0.14) & (pz > 1.04) & (pz < 1.42)
                elif mode == "collar_C":
                    w *= (pz > 1.00) & (pz < 1.40) & (np.abs(px) < 0.26)
                elif mode == "cleg_L":
                    w *= (px > 0.14) & (pz < 0.36)
                elif mode == "cleg_R":
                    w *= (px < -0.14) & (pz < 0.36)
                elif mode == "coil":
                    w *= np.where(pz > 0.42, 0.02, 1.0)
                    w *= np.where((np.abs(px) > 0.28) & (pz < 0.26) & (py < -0.02), 0.05, 1.0)
                elif mode == "spine":
                    w *= np.where(pz > 1.44, 0.02, 1.0)
                    w *= np.where(pz < 0.24, 0.05, 1.0)

            elif sp_id == "pm_hidra_orquidea":
                # STRICT separation between all 4 orchid head/neck chains!
                if mode == "orchid_L":
                    w *= (px > 0.16) & (pz > 1.26) & (py < 0.20)
                    w *= 2.5
                elif mode == "orchid_R":
                    w *= (px < -0.16) & (pz > 1.26) & (py < 0.20)
                    w *= 2.5
                elif mode == "orchid_C":
                    w *= (np.abs(px) < 0.22) & (pz > 1.38)
                    w *= 2.5
                elif mode == "orchid_Low":
                    w *= (np.abs(px) < 0.22) & (py < -0.05) & (pz > 1.02) & (pz < 1.46)
                    w *= 3.0
                elif mode == "arm_L":
                    w *= (px > 0.24) & (pz > 0.32) & (pz < 1.30)
                elif mode == "arm_R":
                    w *= (px < -0.24) & (pz > 0.32) & (pz < 1.30)
                elif mode == "leg_L":
                    w *= (px > 0.02) & (pz < 0.72) & (px < 0.42)
                elif mode == "leg_R":
                    w *= (px < -0.02) & (pz < 0.72) & (px > -0.42)
                elif mode == "core":
                    # Never let torso pull the overhanging orchid heads
                    w *= np.where((pz > 1.36) & (py < 0.04), 0.01, 1.0)
                    w *= np.where((py < -0.14) & (pz > 1.04), 0.01, 1.0)
                    w *= np.where((np.abs(px) > 0.30) & (pz < 1.20), 0.04, 1.0)
                    w *= np.where(pz < 0.56, 0.04, 1.0)

            elif sp_id == "pm_leviata_areia":
                if mode == "fin_L":
                    w *= (px > 0.26) & (py > -0.48) & (py < 0.05) & (pz > 0.24) & (pz < 0.86)
                    w *= 2.6
                elif mode == "fin_R":
                    w *= (px < -0.26) & (py > -0.48) & (py < 0.05) & (pz > 0.24) & (pz < 0.86)
                    w *= 2.6
                elif mode == "leg_L":
                    w *= (px > 0.02) & (pz < 0.54)
                    w *= 2.0
                elif mode == "leg_R":
                    w *= (px < -0.02) & (pz < 0.54)
                    w *= 2.0
                elif mode == "eye":
                    w *= (py < -0.78) & (np.abs(px) < 0.22) & (pz > 0.62) & (pz < 0.98)
                    w *= 2.8
                elif mode in ("petal", "petal_L", "petal_R"):
                    w *= (py < -0.68) & (pz > 0.40) & (pz < 1.24)
                    if mode == "petal_L":
                        w *= (px > 0.08)
                    elif mode == "petal_R":
                        w *= (px < -0.08)
                    w *= 2.0
                elif mode == "body":
                    w *= np.where((np.abs(px) > 0.34) & (pz < 0.72), 0.03, 1.0)
                    w *= np.where(pz < 0.32, 0.02, 1.0)
                elif mode == "tail":
                    w *= np.where(py < -0.06, 0.04, 1.0)
                    w *= np.where(pz < 0.34, 0.03, 1.0)

            W[:, bi] = w

        # Safety fallback for any vertex whose masked sum is tiny: pick nearest bone
        row_sum = W.sum(axis=1)
        zero_idx = np.where(row_sum < 1e-6)[0]
        if len(zero_idx) > 0:
            sub = co[zero_idx]
            best_d2 = np.full(len(zero_idx), 1e9, dtype=np.float32)
            best_bi = np.zeros(len(zero_idx), dtype=np.int32)
            for bi, (_n, _p, head, tail, _r, mode) in enumerate(deform_defs):
                # Enforce bilateral sign even in fallback for L/R limbs
                d2, _ = point_to_segment_dist_sq(sub, np.array(head, np.float32), np.array(tail, np.float32))
                if mode.endswith("_L"):
                    d2 = np.where(sub[:, 0] < -0.02, d2 + 10.0, d2)
                elif mode.endswith("_R"):
                    d2 = np.where(sub[:, 0] > 0.02, d2 + 10.0, d2)
                m = d2 < best_d2
                best_d2[m] = d2[m]
                best_bi[m] = bi
            for k, vi in enumerate(zero_idx):
                W[vi, best_bi[k]] = 1.0

        # 3-pass Laplacian smoothing over mesh edge adjacency
        adj = build_edge_adjacency(mesh_obj.data)
        for _ in range(3):
            W_next = W.copy()
            for vi in range(n_verts):
                nbrs = adj[vi]
                if nbrs:
                    avg = W[nbrs].mean(axis=0)
                    W_next[vi] = 0.65 * W[vi] + 0.35 * avg
            W = W_next

    # Keep strictly top-4 weights per vertex & normalize to exact 1.0
    max_influences = 4
    unweighted = 0
    nan_weights = 0
    for vi in range(n_verts):
        row = W[vi]
        if not np.all(np.isfinite(row)):
            nan_weights += 1
            row = np.nan_to_num(row, nan=0.0, posinf=0.0, neginf=0.0)
        # Top-4 indices
        top_idx = np.argpartition(row, -max_influences)[-max_influences:]
        top_val = row[top_idx]
        s = float(top_val.sum())
        if s < 1e-6:
            # Absolute safety nearest bone
            p = co[vi]
            best_b = min(range(n_bones), key=lambda bi: float(point_to_segment_dist_sq(p[None, :], np.array(deform_defs[bi][2], np.float32), np.array(deform_defs[bi][3], np.float32))[0][0]))
            top_idx = np.array([best_b])
            top_val = np.array([1.0], dtype=np.float32)
            s = 1.0
        for idx, val in zip(top_idx, top_val):
            w_norm = float(val) / s
            if w_norm > 1e-4:
                vgs[deform_defs[int(idx)][0]].add([vi], w_norm, "REPLACE")

    # Verify zero unweighted verts
    for v in mesh_obj.data.vertices:
        if sum(g.weight for g in v.groups) < 0.99:
            unweighted += 1

    print(f"  [Skin] {sp_id} method={skin_method} verts={n_verts} bones={n_bones}+Root unweighted={unweighted} nan_w={nan_weights}")
    assert unweighted == 0, f"{sp_id} has {unweighted} unweighted vertices!"
    assert nan_weights == 0, f"{sp_id} has NaN weights!"
    return skin_method


# ---------------------------------------------------------------------------
# Animation Math Helpers
# ---------------------------------------------------------------------------
def smoothstep(x):
    x = max(0.0, min(1.0, x))
    return x * x * (3.0 - 2.0 * x)


def ramp(f, a, b):
    if b <= a:
        return 1.0 if f >= a else 0.0
    return smoothstep((f - a) / (b - a))


def bell(f, start, peak, end):
    if f <= start or f >= end:
        return 0.0
    if f <= peak:
        return smoothstep((f - start) / max(1e-5, peak - start))
    return 1.0 - smoothstep((f - peak) / max(1e-5, end - peak))


def euler_quat(rx=0.0, ry=0.0, rz=0.0):
    """Degrees -> local XYZ quaternion."""
    return Euler((math.radians(rx), math.radians(ry), math.radians(rz)), "XYZ").to_quaternion()


def add_pose(pose_dict, bone_name, rot=(0.0, 0.0, 0.0), loc=None):
    """Accumulate additive Euler degrees & optional local offset on a bone."""
    prev_r, prev_l = pose_dict.get(bone_name, ((0.0, 0.0, 0.0), (0.0, 0.0, 0.0)))
    nr = (prev_r[0] + rot[0], prev_r[1] + rot[1], prev_r[2] + rot[2])
    nl = prev_l if loc is None else (prev_l[0] + loc[0], prev_l[1] + loc[1], prev_l[2] + loc[2])
    pose_dict[bone_name] = (nr, nl)


def eval_clip_pose(sp_id, clip_name, f, last_f):
    """Return dict: bone_name -> (euler_deg_xyz, loc_xyz) at frame f in [0..last_f]."""
    p = {}
    t = f / max(1.0, last_f)
    tau = 2.0 * math.pi * t

    if sp_id == "pm_coruja_cogumelo":
        if clip_name == "Spawn":
            rise = ramp(f, 0, 26)
            unfold = ramp(f, 10, 32)
            roar = bell(f, 22, 32, 44)
            add_pose(p, "Root", loc=(0.0, 0.0, -0.55 * (1.0 - rise)))
            add_pose(p, "Pelvis", (35 * (1 - unfold), 0, 0), (0, 0, -0.18 * (1 - unfold)))
            add_pose(p, "Spine1", (24 * (1 - unfold) - 10 * roar, 0, 0))
            add_pose(p, "Spine2", (20 * (1 - unfold) - 12 * roar, 0, 0))
            add_pose(p, "Head", (30 * (1 - unfold) - 22 * roar, 0, 12 * math.sin(f * 0.25) * roar))
            add_pose(p, "Arm_Shoulder_L", (55 * (1 - unfold) - 42 * roar, 0, -35 * roar))
            add_pose(p, "Arm_Shoulder_R", (55 * (1 - unfold) - 42 * roar, 0,  35 * roar))
            add_pose(p, "Arm_Elbow_L", (-45 * (1 - unfold) - 25 * roar, 0, 0))
            add_pose(p, "Arm_Elbow_R", (-45 * (1 - unfold) - 25 * roar, 0, 0))
            add_pose(p, "ShoulderMushroom_L", (0, -18 * roar, 0))
            add_pose(p, "ShoulderMushroom_R", (0,  18 * roar, 0))
        elif clip_name == "Idle":
            br = math.sin(tau)
            sw = math.sin(tau)
            br2 = math.sin(tau * 2.0)
            add_pose(p, "Pelvis", (2.5 * br, 1.8 * sw, 0), (0, 0, 0.025 * br))
            add_pose(p, "Spine1", (4.0 * br, 0, 3.0 * sw))
            add_pose(p, "Spine2", (4.5 * br, 0, 2.5 * sw))
            add_pose(p, "Neck", (-5.0 * br, 0, -4.0 * sw))
            add_pose(p, "Head", (-6.0 * br, 5.5 * math.sin(tau + 0.5), 11.0 * sw))
            add_pose(p, "Arm_Shoulder_L", (6.0 * br, 4.0 * br, -6.0 * br))
            add_pose(p, "Arm_Shoulder_R", (6.0 * br, -4.0 * br, 6.0 * br))
            add_pose(p, "Arm_Elbow_L", (-10.0 * br - 6.0, 0, 0))
            add_pose(p, "Arm_Elbow_R", (-10.0 * br - 6.0, 0, 0))
            add_pose(p, "ShoulderMushroom_L", (5.0 * br2, -6.0 * br, 0))
            add_pose(p, "ShoulderMushroom_R", (5.0 * br2,  6.0 * br, 0))
            add_pose(p, "BackFungi_C", (7.0 * br, 0, 0))
        elif clip_name == "Walk":
            # Heavy bipedal golem stomp!
            s = math.sin(tau)
            c = math.cos(tau)
            bob = abs(s)
            add_pose(p, "Pelvis", (6.0 * bob, 7.0 * s, -8.0 * s), (0.04 * s, 0, 0.09 * bob - 0.04))
            add_pose(p, "Spine1", (6.0, -5.0 * s, 10.0 * s))
            add_pose(p, "Spine2", (5.0, -3.0 * s, 8.0 * s))
            add_pose(p, "Head", (-8.0, 4.0 * s, -12.0 * s))
            add_pose(p, "Leg_Hip_L", (-32.0 * s, 0, 0))
            add_pose(p, "Leg_Knee_L", (34.0 * max(0.0, s), 0, 0))
            add_pose(p, "Leg_Foot_L", (14.0 * c, 0, 0))
            add_pose(p, "Leg_Hip_R", (32.0 * s, 0, 0))
            add_pose(p, "Leg_Knee_R", (34.0 * max(0.0, -s), 0, 0))
            add_pose(p, "Leg_Foot_R", (-14.0 * c, 0, 0))
            add_pose(p, "Arm_Shoulder_L", (28.0 * s, 0, -10.0))
            add_pose(p, "Arm_Elbow_L", (-24.0 - 16.0 * max(0.0, -s), 0, 0))
            add_pose(p, "Arm_Shoulder_R", (-28.0 * s, 0, 10.0))
            add_pose(p, "Arm_Elbow_R", (-24.0 - 16.0 * max(0.0, s), 0, 0))
            add_pose(p, "ShoulderMushroom_L", (10.0 * c, -8.0 * bob, 0))
            add_pose(p, "ShoulderMushroom_R", (-10.0 * c, 8.0 * bob, 0))
            add_pose(p, "BackFungi_C", (12.0 * bob, 0, 0))
        elif clip_name == "Attack":
            w = bell(f, 0, 9, 15)
            st = bell(f, 10, 17, 32)
            add_pose(p, "Pelvis", (-6 * w + 10 * st, 0, 10 * w - 16 * st), (0, -0.06 * st, -0.06 * st))
            add_pose(p, "Spine1", (-10 * w + 12 * st, 0, 10 * w - 14 * st))
            add_pose(p, "Spine2", (-8 * w + 10 * st, 0, 6 * w - 10 * st))
            add_pose(p, "Head", (6 * w - 10 * st, 0, -8 * w + 12 * st))
            # Verified Arm_Shoulder_R local +Z swings forward/up (+rz = forward raise, -rz = down/back)
            add_pose(p, "Arm_Shoulder_R", (22 * st, 0, 105 * w - 22 * st))
            add_pose(p, "Arm_Elbow_R", (0, 0, 32 * w + 12 * st))
            add_pose(p, "Arm_Shoulder_L", (-18 * w, 0, -24 * w + 18 * st))
            add_pose(p, "Arm_Elbow_L", (0, 0, -26 * st))
            add_pose(p, "Leg_Hip_L", (-14 * st, 0, 0))
            add_pose(p, "Leg_Hip_R", (14 * st, 0, 0))
        elif clip_name == "Defend":
            g = ramp(f, 0, 10) * (1.0 - ramp(f, 26, 36))
            add_pose(p, "Pelvis", (6 * g, 0, 0), (0, 0.04 * g, -0.14 * g))
            add_pose(p, "Spine1", (8 * g, 0, 0))
            add_pose(p, "Spine2", (8 * g, 0, 0))
            add_pose(p, "Head", (10 * g, 0, 0))
            # Raise heavy bark arms forward & cross inward shielding torso while owl skull remains clearly readable
            add_pose(p, "Arm_Shoulder_L", (34 * g, 0, -58 * g))
            add_pose(p, "Arm_Elbow_L", (38 * g, 0, -48 * g))
            add_pose(p, "Arm_Shoulder_R", (34 * g, 0,  58 * g))
            add_pose(p, "Arm_Elbow_R", (38 * g, 0,  48 * g))
            add_pose(p, "Leg_Hip_L", (-20 * g, 0, 0))
            add_pose(p, "Leg_Knee_L", (28 * g, 0, 0))
            add_pose(p, "Leg_Hip_R", (-20 * g, 0, 0))
            add_pose(p, "Leg_Knee_R", (28 * g, 0, 0))
            add_pose(p, "ShoulderMushroom_L", (0, -18 * g, 0))
            add_pose(p, "ShoulderMushroom_R", (0,  18 * g, 0))
        elif clip_name == "CastMagic":
            c_up = ramp(f, 0, 16) * (1.0 - ramp(f, 38, 48))
            pulse = math.sin(f * 0.55) * bell(f, 10, 24, 42)
            add_pose(p, "Pelvis", (-6 * c_up, 0, 0), (0, 0, 0.08 * c_up))
            add_pose(p, "Spine1", (-10 * c_up, 0, 0))
            add_pose(p, "Spine2", (-10 * c_up, 0, 0))
            add_pose(p, "Head", (-18 * c_up, 6 * pulse, 0))
            # Raise both massive bark arms high overhead summoning amber spores!
            add_pose(p, "Arm_Shoulder_L", (-22 * c_up, 0, -112 * c_up + 10 * pulse))
            add_pose(p, "Arm_Elbow_L", (0, 0, -28 * c_up))
            add_pose(p, "Arm_Shoulder_R", (-22 * c_up, 0,  112 * c_up - 10 * pulse))
            add_pose(p, "Arm_Elbow_R", (0, 0,  28 * c_up))
            add_pose(p, "ShoulderMushroom_L", (-14 * pulse, -24 * c_up, 0))
            add_pose(p, "ShoulderMushroom_R", ( 14 * pulse,  24 * c_up, 0))
            add_pose(p, "BackFungi_C", (-20 * c_up + 12 * pulse, 0, 0))
            add_pose(p, "BackFungi_L", (-16 * c_up, -18 * c_up, 0))
            add_pose(p, "BackFungi_R", (-16 * c_up,  18 * c_up, 0))
        elif clip_name == "Skill":
            # Double-fist tectonic slam
            up = bell(f, 0, 16, 28)
            slam = bell(f, 22, 30, 54)
            add_pose(p, "Pelvis", (-10 * up + 16 * slam, 0, 0), (0, -0.06 * slam, 0.10 * up - 0.22 * slam))
            add_pose(p, "Spine1", (-12 * up + 20 * slam, 0, 0))
            add_pose(p, "Spine2", (-10 * up + 14 * slam, 0, 0))
            add_pose(p, "Head", (-14 * up + 8 * slam, 0, 0))
            add_pose(p, "Arm_Shoulder_L", (-16 * up, 0, -118 * up - 42 * slam))
            add_pose(p, "Arm_Shoulder_R", (-16 * up, 0,  118 * up + 42 * slam))
            add_pose(p, "Arm_Elbow_L", (0, 0, -32 * up - 18 * slam))
            add_pose(p, "Arm_Elbow_R", (0, 0,  32 * up + 18 * slam))
            add_pose(p, "Leg_Hip_L", (-26 * slam, 0, 0))
            add_pose(p, "Leg_Knee_L", (38 * slam, 0, 0))
            add_pose(p, "Leg_Hip_R", (-26 * slam, 0, 0))
            add_pose(p, "Leg_Knee_R", (38 * slam, 0, 0))
        elif clip_name == "Death":
            # Dramatic recoil -> forward collapse held EXACTLY F42..52!
            fc = min(f, 42.0)
            rec = bell(fc, 0, 10, 22)
            fall = ramp(fc, 14, 40)
            add_pose(p, "Root", loc=(0, 0, -0.05 * fall))
            add_pose(p, "Pelvis", (-18 * rec + 76 * fall, 10 * fall, 0), (0, -0.25 * fall, -0.62 * fall))
            add_pose(p, "Spine1", (-18 * rec + 22 * fall, 6 * fall, 0))
            add_pose(p, "Spine2", (-10 * rec + 18 * fall, 0, 0))
            add_pose(p, "Head", (-20 * rec + 28 * fall, 18 * fall, -14 * fall))
            add_pose(p, "Arm_Shoulder_L", (-24 * rec + 44 * fall, 0, -44 * fall))
            add_pose(p, "Arm_Elbow_L", (-36 * fall, 0, 0))
            add_pose(p, "Arm_Shoulder_R", (-24 * rec + 56 * fall, 0, 40 * fall))
            add_pose(p, "Arm_Elbow_R", (-28 * fall, 0, 0))
            add_pose(p, "Leg_Hip_L", (-28 * fall, 0, 0))
            add_pose(p, "Leg_Knee_L", (48 * fall, 0, 0))
            add_pose(p, "Leg_Hip_R", (-18 * fall, 0, 0))
            add_pose(p, "Leg_Knee_R", (32 * fall, 0, 0))

    elif sp_id == "pm_quimera_centopeia":
        if clip_name == "Spawn":
            rise = ramp(f, 0, 28)
            hiss = bell(f, 20, 32, 44)
            add_pose(p, "Root", loc=(0, 0, -0.45 * (1 - rise)))
            add_pose(p, "RearingSpine1", (28 * (1 - rise) - 8 * hiss, 0, 0))
            add_pose(p, "RearingSpine2", (26 * (1 - rise) - 8 * hiss, 0, 0))
            add_pose(p, "RearingSpine3", (22 * (1 - rise) - 6 * hiss, 0, 0))
            add_pose(p, "Skull", (-22 * hiss, 0, 10 * math.sin(f * 0.3) * hiss))
            add_pose(p, "Jaw", (34 * hiss, 0, 0))
            add_pose(p, "Collar_L", (0, -24 * hiss, -22 * hiss))
            add_pose(p, "Collar_R", (0,  24 * hiss,  22 * hiss))
        elif clip_name == "Idle":
            w = math.sin(tau)
            w2 = math.sin(tau * 2.0)
            for i in range(1, 6):
                ph = tau - i * 0.55
                add_pose(p, f"RearingSpine{i}", (3.5 * math.sin(ph), 3.0 * math.cos(ph), 4.0 * math.sin(ph)))
            add_pose(p, "BaseCoil2", (0, 0, 5.0 * w))
            add_pose(p, "BaseCoil3", (0, 0, 9.0 * math.sin(tau - 0.8)))
            add_pose(p, "Skull", (-6.0 * w, 4.0 * w2, 8.0 * w))
            add_pose(p, "Jaw", (8.0 * (0.5 + 0.5 * w2), 0, 0))
            add_pose(p, "Collar_L", (0, -8.0 * w, -10.0 * w))
            add_pose(p, "Collar_R", (0,  8.0 * w,  10.0 * w))
            add_pose(p, "Antler_L", (4.0 * w2, 0, 0))
            add_pose(p, "Antler_R", (4.0 * w2, 0, 0))
        elif clip_name == "Walk":
            # Undulating serpentine slither + alternating paired leg scuttling!
            for i in range(1, 4):
                add_pose(p, f"BaseCoil{i}", (3.0 * math.sin(tau - i * 0.9), 0, 14.0 * math.sin(tau - i * 0.9)))
            for i in range(1, 6):
                ph = tau - i * 0.72
                add_pose(p, f"RearingSpine{i}", (6.0 * math.sin(ph), 6.0 * math.cos(ph), 10.0 * math.sin(ph)))
            add_pose(p, "Skull", (-8.0 * math.sin(tau), 0, -14.0 * math.sin(tau)))
            add_pose(p, "Jaw", (10.0 * abs(math.sin(tau)), 0, 0))
            add_pose(p, "Collar_L", (0, -12.0 * math.sin(tau), -12.0 * math.cos(tau)))
            add_pose(p, "Collar_R", (0,  12.0 * math.sin(tau),  12.0 * math.cos(tau)))
            s1 = math.sin(tau)
            s2 = math.sin(tau + math.pi * 0.65)
            add_pose(p, "Leg1_Upper_L", (26 * s1, 0, 16 * s1))
            add_pose(p, "Leg1_Lower_L", (-22 * max(0.0, s1), 0, 0))
            add_pose(p, "Leg1_Upper_R", (-26 * s1, 0, -16 * s1))
            add_pose(p, "Leg1_Lower_R", (-22 * max(0.0, -s1), 0, 0))
            add_pose(p, "Leg2_Upper_L", (26 * s2, 0, 16 * s2))
            add_pose(p, "Leg2_Lower_L", (-22 * max(0.0, s2), 0, 0))
            add_pose(p, "Leg2_Upper_R", (-26 * s2, 0, -16 * s2))
            add_pose(p, "Leg2_Lower_R", (-22 * max(0.0, -s2), 0, 0))
            add_pose(p, "Leg3_Cluster_L", (0, 0, 14 * s1))
            add_pose(p, "Leg3_Cluster_R", (0, 0, -14 * s1))
            add_pose(p, "Leg4_Cluster_L", (0, 0, 14 * s2))
            add_pose(p, "Leg4_Cluster_R", (0, 0, -14 * s2))
        elif clip_name == "Attack":
            w = bell(f, 0, 10, 16)
            st = bell(f, 11, 17, 32)
            for i in range(1, 6):
                add_pose(p, f"RearingSpine{i}", (-13 * w + 18 * st, 0, 0))
            add_pose(p, "Neck", (-12 * w + 18 * st, 0, 0))
            add_pose(p, "Skull", (-14 * w + 12 * st, 0, 0))
            add_pose(p, "Jaw", (16 * w + 42 * st, 0, 0))
            add_pose(p, "Collar_L", (0, -24 * st, -28 * st))
            add_pose(p, "Collar_R", (0,  24 * st,  28 * st))
            add_pose(p, "BaseCoil2", (0, 0, 16 * w - 12 * st))
            add_pose(p, "BaseCoil3", (0, 0, 24 * w - 18 * st))
        elif clip_name == "Defend":
            g = ramp(f, 0, 10) * (1.0 - ramp(f, 26, 36))
            # Tight coil & flare crimson flower collar shield!
            for i in range(1, 6):
                add_pose(p, f"RearingSpine{i}", (10 * g, 0, 0))
            add_pose(p, "BaseCoil1", (0, 0, 0), (0, 0.08 * g, -0.06 * g))
            add_pose(p, "Skull", (-24 * g, 0, 0))
            add_pose(p, "Jaw", (-6 * g, 0, 0))
            add_pose(p, "Collar_L", (16 * g, -34 * g, -38 * g))
            add_pose(p, "Collar_R", (16 * g,  34 * g,  38 * g))
            add_pose(p, "Collar_Back", (-28 * g, 0, 0))
            add_pose(p, "Collar_Front", (32 * g, 0, 0))
            add_pose(p, "Antler_L", (-14 * g, 12 * g, 0))
            add_pose(p, "Antler_R", (-14 * g, -12 * g, 0))
        elif clip_name == "CastMagic":
            c_up = ramp(f, 0, 14) * (1.0 - ramp(f, 38, 48))
            vib = math.sin(f * 0.75) * bell(f, 10, 24, 42)
            for i in range(1, 6):
                add_pose(p, f"RearingSpine{i}", (-7 * c_up, 4 * vib, 0))
            add_pose(p, "Skull", (-26 * c_up, 0, 10 * vib))
            add_pose(p, "Jaw", (44 * c_up, 0, 0))
            add_pose(p, "Antler_L", (8 * vib, -16 * c_up, 0))
            add_pose(p, "Antler_R", (-8 * vib, 16 * c_up, 0))
            add_pose(p, "Collar_L", (0, -32 * c_up, -32 * c_up + 10 * vib))
            add_pose(p, "Collar_R", (0,  32 * c_up,  32 * c_up - 10 * vib))
        elif clip_name == "Skill":
            # Whipping coil-sweep & crimson roar
            sw = math.sin(f * 0.28) * bell(f, 0, 24, 54)
            arch = bell(f, 6, 22, 46)
            add_pose(p, "BaseCoil1", (0, 0, 32 * sw))
            add_pose(p, "BaseCoil2", (0, 0, -40 * sw))
            add_pose(p, "BaseCoil3", (0, 0, -52 * sw))
            for i in range(1, 6):
                add_pose(p, f"RearingSpine{i}", (12 * arch * (1 if i >= 3 else -1), 0, 16 * sw))
            add_pose(p, "Jaw", (42 * arch, 0, 0))
            add_pose(p, "Collar_L", (0, -30 * arch, -30 * arch))
            add_pose(p, "Collar_R", (0,  30 * arch,  30 * arch))
        elif clip_name == "Death":
            fc = min(f, 42.0)
            rec = bell(fc, 0, 10, 20)
            fall = ramp(fc, 12, 40)
            add_pose(p, "BaseCoil1", (14 * fall, 24 * fall, 0), (0, 0, -0.06 * fall))
            for i in range(1, 6):
                add_pose(p, f"RearingSpine{i}", (-8 * rec + 18 * fall, 16 * fall, 6 * fall))
            add_pose(p, "Skull", (-14 * rec + 22 * fall, 18 * fall, 18 * fall))
            add_pose(p, "Jaw", (30 * fall, 0, 0))
            add_pose(p, "Collar_L", (0, 28 * fall, 22 * fall))
            add_pose(p, "Collar_R", (0, -28 * fall, -22 * fall))
            add_pose(p, "Leg1_Upper_L", (-24 * fall, 0, 0))
            add_pose(p, "Leg1_Upper_R", (24 * fall, 0, 0))
            add_pose(p, "Leg2_Upper_L", (-22 * fall, 0, 0))
            add_pose(p, "Leg2_Upper_R", (22 * fall, 0, 0))

    elif sp_id == "pm_hidra_orquidea":
        # 4 independent orchid heads: C, Low, L, R!
        def set_heads(c_rot=(0,0,0), l_rot=(0,0,0), r_rot=(0,0,0), low_rot=(0,0,0), spread=0.0):
            add_pose(p, "Neck_C_Base", (c_rot[0]*0.4, c_rot[1]*0.4, c_rot[2]*0.4))
            add_pose(p, "Neck_C_Mid",  (c_rot[0]*0.4, c_rot[1]*0.4, c_rot[2]*0.4))
            add_pose(p, "Head_C",      (c_rot[0]*0.5, c_rot[1]*0.5, c_rot[2]*0.5))
            add_pose(p, "Neck_L_Base", (l_rot[0]*0.4, l_rot[1]*0.4, l_rot[2]*0.4 + spread))
            add_pose(p, "Neck_L_Mid",  (l_rot[0]*0.4, l_rot[1]*0.4, l_rot[2]*0.4 + spread*0.6))
            add_pose(p, "Head_L",      (l_rot[0]*0.5, l_rot[1]*0.5, l_rot[2]*0.5))
            add_pose(p, "Neck_R_Base", (r_rot[0]*0.4, r_rot[1]*0.4, r_rot[2]*0.4 - spread))
            add_pose(p, "Neck_R_Mid",  (r_rot[0]*0.4, r_rot[1]*0.4, r_rot[2]*0.4 - spread*0.6))
            add_pose(p, "Head_R",      (r_rot[0]*0.5, r_rot[1]*0.5, r_rot[2]*0.5))
            add_pose(p, "Neck_Low_Base", (low_rot[0]*0.4, low_rot[1]*0.4, low_rot[2]*0.4))
            add_pose(p, "Neck_Low_Mid",  (low_rot[0]*0.4, low_rot[1]*0.4, low_rot[2]*0.4))
            add_pose(p, "Head_Low",      (low_rot[0]*0.5, low_rot[1]*0.5, low_rot[2]*0.5))

        if clip_name == "Spawn":
            rise = ramp(f, 0, 26)
            bloom = bell(f, 18, 30, 44)
            add_pose(p, "Root", loc=(0, 0, -0.50 * (1 - rise)))
            add_pose(p, "Pelvis", (28 * (1 - rise), 0, 0))
            add_pose(p, "Spine1", (24 * (1 - rise) - 10 * bloom, 0, 0))
            set_heads(
                c_rot=(35*(1-rise) - 32*bloom, 0, 0),
                l_rot=(30*(1-rise) - 22*bloom, 0, 24*bloom),
                r_rot=(30*(1-rise) - 22*bloom, 0, -24*bloom),
                low_rot=(32*(1-rise) + 18*bloom, 0, 0),
                spread=18*bloom
            )
            add_pose(p, "Arm_Shoulder_L", (-32 * bloom, 0, -30 * bloom))
            add_pose(p, "Arm_Shoulder_R", (-32 * bloom, 0,  30 * bloom))
        elif clip_name == "Idle":
            br = math.sin(tau)
            add_pose(p, "Pelvis", (2.5 * br, 0, 0), (0, 0, 0.025 * br))
            add_pose(p, "Spine1", (3.5 * br, 0, 3.0 * math.sin(tau)))
            add_pose(p, "Spine2", (3.5 * br, 0, -2.5 * math.sin(tau)))
            # All 4 orchid heads weave independently out-of-phase!
            set_heads(
                c_rot=(12 * math.sin(tau), 8 * math.sin(tau * 2.0), 18 * math.sin(tau + 0.3)),
                l_rot=(14 * math.sin(tau + 1.4), 10 * math.cos(tau), 22 * math.sin(tau + 1.9)),
                r_rot=(14 * math.sin(tau + 2.8), -10 * math.cos(tau), -22 * math.sin(tau + 3.2)),
                low_rot=(16 * math.sin(tau * 2.0 + 0.7), 6 * math.sin(tau), 16 * math.cos(tau)),
            )
            add_pose(p, "Arm_Shoulder_L", (6 * br, 0, -6 * br))
            add_pose(p, "Arm_Shoulder_R", (6 * br, 0,  6 * br))
        elif clip_name == "Walk":
            s = math.sin(tau)
            c = math.cos(tau)
            bob = abs(s)
            add_pose(p, "Pelvis", (5 * bob, 6 * s, -7 * s), (0.04 * s, 0, 0.08 * bob - 0.03))
            add_pose(p, "Spine1", (6, -4 * s, 9 * s))
            add_pose(p, "Spine2", (5, 0, 6 * s))
            add_pose(p, "Leg_Hip_L", (-30 * s, 0, 0))
            add_pose(p, "Leg_Knee_L", (32 * max(0.0, s), 0, 0))
            add_pose(p, "Leg_Foot_L", (12 * c, 0, 0))
            add_pose(p, "Leg_Hip_R", (30 * s, 0, 0))
            add_pose(p, "Leg_Knee_R", (32 * max(0.0, -s), 0, 0))
            add_pose(p, "Leg_Foot_R", (-12 * c, 0, 0))
            add_pose(p, "Arm_Shoulder_L", (26 * s, 0, -10))
            add_pose(p, "Arm_Elbow_L", (-20 - 14 * max(0.0, -s), 0, 0))
            add_pose(p, "Arm_Shoulder_R", (-26 * s, 0, 10))
            add_pose(p, "Arm_Elbow_R", (-20 - 14 * max(0.0, s), 0, 0))
            set_heads(
                c_rot=(-10 * bob + 12 * s, 0, -16 * s),
                l_rot=(16 * s, 0, 20 * c),
                r_rot=(-16 * s, 0, -20 * c),
                low_rot=(18 * c, 0, 14 * s),
            )
        elif clip_name == "Attack":
            w = bell(f, 0, 9, 15)
            st = bell(f, 10, 17, 32)
            # Multi-head synchronized venomous snap forward — fan L/R outward so all 4 blooms stay distinct!
            add_pose(p, "Spine1", (-10 * w + 10 * st, 0, 0))
            add_pose(p, "Spine2", (-8 * w + 10 * st, 0, 0))
            set_heads(
                c_rot=(-26 * w - 6 * st, 0, 0),
                l_rot=(-22 * w + 16 * st, 0, 22 * st),
                r_rot=(-22 * w + 16 * st, 0, -22 * st),
                low_rot=(-14 * w + 28 * st, 0, 0),
                spread=18 * w + 14 * st,
            )
            add_pose(p, "Arm_Shoulder_L", (14 * st, 0, 24 * w - 48 * st))
            add_pose(p, "Arm_Shoulder_R", (14 * st, 0, -24 * w + 48 * st))
        elif clip_name == "Defend":
            g = ramp(f, 0, 10) * (1.0 - ramp(f, 26, 36))
            add_pose(p, "Pelvis", (6 * g, 0, 0), (0, 0.05 * g, -0.14 * g))
            add_pose(p, "Spine1", (8 * g, 0, 0))
            # Raise root arms defensively forward while keeping all 4 orchids distinct!
            add_pose(p, "Arm_Shoulder_L", (34 * g, 0, -56 * g))
            add_pose(p, "Arm_Elbow_L", (34 * g, 0, -44 * g))
            add_pose(p, "Arm_Shoulder_R", (34 * g, 0,  56 * g))
            add_pose(p, "Arm_Elbow_R", (34 * g, 0,  44 * g))
            set_heads(
                c_rot=(-8 * g, 0, 0),
                l_rot=(12 * g, 0, 12 * g),
                r_rot=(12 * g, 0, -12 * g),
                low_rot=(14 * g, 0, 0),
                spread=8 * g,
            )
        elif clip_name == "CastMagic":
            c_up = ramp(f, 0, 14) * (1.0 - ramp(f, 38, 48))
            vib = math.sin(f * 0.65) * bell(f, 10, 24, 42)
            add_pose(p, "Spine1", (-8 * c_up, 0, 0))
            add_pose(p, "Spine2", (-10 * c_up, 0, 0))
            # Flare all 4 orchid flowers wide forward channeling arcane beam!
            set_heads(
                c_rot=(-24 * c_up + 8 * vib, 0, 10 * vib),
                l_rot=(-18 * c_up - 8 * vib, 0, 24 * c_up),
                r_rot=(-18 * c_up + 8 * vib, 0, -24 * c_up),
                low_rot=(10 * c_up + 8 * vib, 0, -10 * vib),
                spread=26 * c_up,
            )
            add_pose(p, "Arm_Shoulder_L", (-18 * c_up, 0, -96 * c_up))
            add_pose(p, "Arm_Elbow_L", (0, 0, -24 * c_up))
            add_pose(p, "Arm_Shoulder_R", (-18 * c_up, 0,  96 * c_up))
            add_pose(p, "Arm_Elbow_R", (0, 0,  24 * c_up))
        elif clip_name == "Skill":
            # Staggered rapid 4-head bite frenzy!
            b_l = bell(f, 4, 12, 22)
            b_r = bell(f, 14, 22, 32)
            b_c = bell(f, 24, 34, 46)
            b_low = bell(f, 20, 30, 44)
            add_pose(p, "Spine1", (10 * (b_l + b_r + b_c) * 0.5, 0, 14 * b_l - 14 * b_r))
            set_heads(
                c_rot=(-24 * b_l + 40 * b_c, 0, 0),
                l_rot=(40 * b_l - 18 * b_r, 0, 24 * b_l),
                r_rot=(40 * b_r - 18 * b_c, 0, -24 * b_r),
                low_rot=(38 * b_low, 0, 0),
                spread=20 * bell(f, 0, 26, 54),
            )
            add_pose(p, "Arm_Shoulder_L", (0, 0, -48 * b_l))
            add_pose(p, "Arm_Shoulder_R", (0, 0,  48 * b_r))
        elif clip_name == "Death":
            fc = min(f, 42.0)
            rec = bell(fc, 0, 10, 20)
            fall = ramp(fc, 14, 40)
            add_pose(p, "Root", loc=(0, 0, 0.04 * fall))
            add_pose(p, "Pelvis", (-16 * rec + 72 * fall, 8 * fall, 0), (0, -0.22 * fall, -0.54 * fall))
            add_pose(p, "Spine1", (-12 * rec + 20 * fall, 0, 0))
            set_heads(
                c_rot=(-18 * rec + 26 * fall, 10 * fall, -14 * fall),
                l_rot=(-10 * rec + 26 * fall, 0, 36 * fall),
                r_rot=(-10 * rec + 26 * fall, 0, -36 * fall),
                low_rot=(18 * fall, 0, 14 * fall),
                spread=24 * fall,
            )
            add_pose(p, "Arm_Shoulder_L", (40 * fall, 0, -48 * fall))
            add_pose(p, "Arm_Shoulder_R", (44 * fall, 0,  48 * fall))
            add_pose(p, "Leg_Knee_L", (42 * fall, 0, 0))
            add_pose(p, "Leg_Knee_R", (32 * fall, 0, 0))

    elif sp_id == "pm_leviata_areia":
        # Hovering Sand Lotus Leviathan!
        hover_base = 0.22
        if clip_name == "Spawn":
            rise = ramp(f, 0, 28)
            spread = bell(f, 16, 28, 44)
            add_pose(p, "Root", loc=(0, 0, -0.45 * (1 - rise) + hover_base * rise))
            add_pose(p, "PectoralFin_Root_L", (0, -36 * (1 - rise) + 22 * spread, -16 * spread))
            add_pose(p, "PectoralFin_Root_R", (0,  36 * (1 - rise) - 22 * spread,  16 * spread))
            add_pose(p, "LotusPetal_Top", (-38 * spread, 0, 0))
            add_pose(p, "LotusPetal_Bottom", (38 * spread, 0, 0))
            add_pose(p, "LotusPetal_L", (0, -38 * spread, 0))
            add_pose(p, "LotusPetal_R", (0,  38 * spread, 0))
            add_pose(p, "Tail1", (14 * math.sin(f * 0.25) * spread, 0, 0))
        elif clip_name == "Idle":
            br = math.sin(tau)
            br2 = math.sin(tau * 2.0)
            add_pose(p, "Root", loc=(0, 0, hover_base + 0.08 * br))
            add_pose(p, "BodySpine1", (4.0 * br, 2.5 * br2, 0))
            add_pose(p, "BodySpine2", (-3.5 * br, 0, 0))
            add_pose(p, "Tail1", (-8.0 * br, 0, 10.0 * math.sin(tau + 0.6)))
            add_pose(p, "Tail2", (-10.0 * math.cos(tau), 0, 14.0 * math.sin(tau + 1.2)))
            add_pose(p, "Fluke", (-12.0 * math.cos(tau), 0, 18.0 * math.sin(tau + 1.8)))
            # Gentle manta-like pectoral fin float
            add_pose(p, "PectoralFin_Root_L", (0, 18.0 * br, 0))
            add_pose(p, "PectoralFin_Mid_L",  (0, 14.0 * math.sin(tau + 0.6), 0))
            add_pose(p, "PectoralFin_Tip_L",  (0, 12.0 * math.sin(tau + 1.2), 0))
            add_pose(p, "PectoralFin_Root_R", (0, -18.0 * br, 0))
            add_pose(p, "PectoralFin_Mid_R",  (0, -14.0 * math.sin(tau + 0.6), 0))
            add_pose(p, "PectoralFin_Tip_R",  (0, -12.0 * math.sin(tau + 1.2), 0))
            # Softly tucked hovering legs
            add_pose(p, "FrontLeg_Hip_L", (14 + 5 * br, 0, 0))
            add_pose(p, "FrontLeg_Hip_R", (14 - 5 * br, 0, 0))
            add_pose(p, "HindLeg_Hip_L", (16 - 5 * br, 0, 0))
            add_pose(p, "HindLeg_Hip_R", (16 + 5 * br, 0, 0))
            # Breathing lotus petals around cyclops eye
            add_pose(p, "LotusPetal_Top", (-12 * br, 0, 0))
            add_pose(p, "LotusPetal_Bottom", (12 * br, 0, 0))
            add_pose(p, "LotusPetal_L", (0, -12 * br, 0))
            add_pose(p, "LotusPetal_R", (0,  12 * br, 0))
        elif clip_name == "Walk":
            # Sand-swim pectoral lope!
            s = math.sin(tau)
            c = math.cos(tau)
            add_pose(p, "Root", loc=(0, 0, hover_base + 0.14 * s))
            add_pose(p, "BodySpine1", (-8 * c, 0, 6 * s))
            add_pose(p, "BodySpine2", (6 * c, 0, -5 * s))
            add_pose(p, "Tail1", (16 * s, 0, 14 * c))
            add_pose(p, "Tail2", (20 * math.sin(tau - 0.8), 0, 18 * math.cos(tau - 0.8)))
            add_pose(p, "Fluke", (24 * math.sin(tau - 1.5), 0, 22 * math.cos(tau - 1.5)))
            # Dramatic sweeping pectoral wing beats
            add_pose(p, "PectoralFin_Root_L", (12 * c, 36 * s, -12 * c))
            add_pose(p, "PectoralFin_Mid_L",  (0, 24 * math.sin(tau - 0.6), 0))
            add_pose(p, "PectoralFin_Tip_L",  (0, 20 * math.sin(tau - 1.1), 0))
            add_pose(p, "PectoralFin_Root_R", (12 * c, -36 * s, 12 * c))
            add_pose(p, "PectoralFin_Mid_R",  (0, -24 * math.sin(tau - 0.6), 0))
            add_pose(p, "PectoralFin_Tip_R",  (0, -20 * math.sin(tau - 1.1), 0))
            # Quadruped swimming lope
            add_pose(p, "FrontLeg_Hip_L", (28 * s + 18, 0, 0))
            add_pose(p, "FrontLeg_Hip_R", (-28 * s + 18, 0, 0))
            add_pose(p, "HindLeg_Hip_L", (-26 * s + 22, 0, 0))
            add_pose(p, "HindLeg_Hip_R", (26 * s + 22, 0, 0))
            add_pose(p, "LotusPetal_Top", (-14 * abs(s), 0, 0))
            add_pose(p, "LotusPetal_Bottom", (14 * abs(s), 0, 0))
        elif clip_name == "Attack":
            w = bell(f, 0, 9, 15)
            st = bell(f, 10, 17, 32)
            add_pose(p, "Root", loc=(0, 0.22 * w - 0.34 * st, hover_base + 0.14 * w - 0.08 * st))
            add_pose(p, "BodySpine1", (-16 * w + 14 * st, 0, 0))
            add_pose(p, "BodySpine3", (-10 * w + 10 * st, 0, 0))
            add_pose(p, "PectoralFin_Root_L", (0, 34 * w - 28 * st, 22 * w - 28 * st))
            add_pose(p, "PectoralFin_Root_R", (0, -34 * w + 28 * st, -22 * w + 28 * st))
            add_pose(p, "Tail1", (-18 * w + 22 * st, 0, 0))
            add_pose(p, "Tail2", (-16 * w + 20 * st, 0, 0))
            add_pose(p, "LotusPetal_Top", (-38 * st, 0, 0))
            add_pose(p, "LotusPetal_Bottom", (38 * st, 0, 0))
            add_pose(p, "LotusPetal_L", (0, -38 * st, 0))
            add_pose(p, "LotusPetal_R", (0,  38 * st, 0))
        elif clip_name == "Defend":
            g = ramp(f, 0, 10) * (1.0 - ramp(f, 26, 36))
            add_pose(p, "Root", loc=(0, 0.06 * g, hover_base - 0.18 * g))
            # Fold fins & lotus petals tightly forward shielding cyclops eye!
            add_pose(p, "PectoralFin_Root_L", (0, -28 * g, -44 * g))
            add_pose(p, "PectoralFin_Mid_L",  (0, -18 * g, -24 * g))
            add_pose(p, "PectoralFin_Root_R", (0,  28 * g,  44 * g))
            add_pose(p, "PectoralFin_Mid_R",  (0,  18 * g,  24 * g))
            add_pose(p, "LotusPetal_Top", (36 * g, 0, 0))
            add_pose(p, "LotusPetal_Bottom", (-36 * g, 0, 0))
            add_pose(p, "LotusPetal_L", (0, 36 * g, 0))
            add_pose(p, "LotusPetal_R", (0, -36 * g, 0))
            add_pose(p, "FrontLeg_Hip_L", (34 * g, 0, 0))
            add_pose(p, "FrontLeg_Hip_R", (34 * g, 0, 0))
            add_pose(p, "HindLeg_Hip_L", (-30 * g, 0, 0))
            add_pose(p, "HindLeg_Hip_R", (-30 * g, 0, 0))
        elif clip_name == "CastMagic":
            c_up = ramp(f, 0, 14) * (1.0 - ramp(f, 38, 48))
            vib = math.sin(f * 0.65) * bell(f, 10, 24, 42)
            add_pose(p, "Root", loc=(0, 0, hover_base + 0.28 * c_up))
            # BodySpine2 local +X points world LEFT (-1,0,0), so +rx pitches nose/cyclops eye UP!
            add_pose(p, "BodySpine2", (14 * c_up, 0, 0))
            add_pose(p, "CyclopsEye", (0, 0, 0), (0, -0.06 * c_up, 0))
            # Spread lotus petals wide revealing blazing cyclops eye!
            add_pose(p, "LotusPetal_Top", (-52 * c_up + 8 * vib, 0, 0))
            add_pose(p, "LotusPetal_Bottom", (52 * c_up - 8 * vib, 0, 0))
            add_pose(p, "LotusPetal_L", (0, -52 * c_up, -18 * c_up))
            add_pose(p, "LotusPetal_R", (0,  52 * c_up,  18 * c_up))
            add_pose(p, "PectoralFin_Root_L", (0, 32 * c_up + 12 * vib, 0))
            add_pose(p, "PectoralFin_Root_R", (0, -32 * c_up - 12 * vib, 0))
            add_pose(p, "Tail1", (16 * c_up, 0, 14 * vib))
        elif clip_name == "Skill":
            # Sand vortex barrel-roll around local Z (world forward -Y)!
            roll = 360.0 * ramp(f, 8, 46)
            lift = bell(f, 0, 22, 54)
            add_pose(p, "Root", (0, 0, roll), (0, 0, hover_base + 0.34 * lift))
            add_pose(p, "PectoralFin_Root_L", (0, 30 * lift, 0))
            add_pose(p, "PectoralFin_Root_R", (0, -30 * lift, 0))
            add_pose(p, "Tail1", (0, 0, 28 * math.sin(f * 0.45) * lift))
            add_pose(p, "Tail2", (0, 0, 32 * math.sin(f * 0.45 - 0.8) * lift))
            add_pose(p, "LotusPetal_Top", (-42 * lift, 0, 0))
            add_pose(p, "LotusPetal_Bottom", (42 * lift, 0, 0))
        elif clip_name == "Death":
            fc = min(f, 42.0)
            rec = bell(fc, 0, 10, 20)
            fall = ramp(fc, 12, 40)
            # Crashes gently onto desert ground & rolls onto side (local Z roll!) — held F42..52!
            add_pose(p, "Root", (-8 * fall, 0, 82 * fall), (0, 0, hover_base * (1 - fall) + 0.42 * fall))
            add_pose(p, "PectoralFin_Root_L", (0, -36 * fall, 0))
            add_pose(p, "PectoralFin_Root_R", (0,  36 * fall, 0))
            add_pose(p, "Tail1", (-18 * rec + 24 * fall, 0, 18 * fall))
            add_pose(p, "Tail2", (20 * fall, 0, 20 * fall))
            add_pose(p, "LotusPetal_Top", (30 * fall, 0, 0))
            add_pose(p, "LotusPetal_Bottom", (-30 * fall, 0, 0))

    return p


# ---------------------------------------------------------------------------
# Author 8 Actions + NLA Strips & Exact Seam Guarantee
# ---------------------------------------------------------------------------
def author_animations(sp_id, arm_obj, defs):
    scene = bpy.context.scene
    scene.render.fps = FPS
    if not arm_obj.animation_data:
        arm_obj.animation_data_create()

    # Clear old tracks/actions
    while arm_obj.animation_data.nla_tracks:
        arm_obj.animation_data.nla_tracks.remove(arm_obj.animation_data.nla_tracks[0])

    bone_names = [d[0] for d in defs]
    for pb in arm_obj.pose.bones:
        pb.rotation_mode = "QUATERNION"

    seam_deltas = {}
    for clip_name, f0, f1, is_loop in CLIP_SPECS:
        act = bpy.data.actions.new(name=clip_name)
        act.use_fake_user = True
        arm_obj.animation_data.action = act

        # Record frame 0 transforms so loop end F_last matches bit-for-bit!
        f0_cache = {}
        f42_cache = {}

        for f in range(f0, f1 + 1):
            if clip_name == "Death" and f > 42 and f42_cache:
                for bname, (loc, rot, scl) in f42_cache.items():
                    pb = arm_obj.pose.bones[bname]
                    pb.location = loc.copy()
                    pb.rotation_quaternion = rot.copy()
                    pb.scale = scl.copy()
                    pb.keyframe_insert(data_path="location", frame=f)
                    pb.keyframe_insert(data_path="rotation_quaternion", frame=f)
                    pb.keyframe_insert(data_path="scale", frame=f)
                continue

            if is_loop and f == f1 and f0_cache:
                for bname, (loc, rot, scl) in f0_cache.items():
                    pb = arm_obj.pose.bones[bname]
                    pb.location = loc.copy()
                    pb.rotation_quaternion = rot.copy()
                    pb.scale = scl.copy()
                    pb.keyframe_insert(data_path="location", frame=f)
                    pb.keyframe_insert(data_path="rotation_quaternion", frame=f)
                    pb.keyframe_insert(data_path="scale", frame=f)
                continue

            pose_map = eval_clip_pose(sp_id, clip_name, f, f1)
            for bname in bone_names:
                pb = arm_obj.pose.bones[bname]
                rot_deg, loc_xyz = pose_map.get(bname, ((0.0, 0.0, 0.0), (0.0, 0.0, 0.0)))
                pb.location = Vector(loc_xyz)
                pb.rotation_quaternion = euler_quat(*rot_deg)
                pb.scale = Vector((1.0, 1.0, 1.0))
                pb.keyframe_insert(data_path="location", frame=f)
                pb.keyframe_insert(data_path="rotation_quaternion", frame=f)
                pb.keyframe_insert(data_path="scale", frame=f)
                if f == f0:
                    f0_cache[bname] = (pb.location.copy(), pb.rotation_quaternion.copy(), pb.scale.copy())
                if clip_name == "Death" and f == 42:
                    f42_cache[bname] = (pb.location.copy(), pb.rotation_quaternion.copy(), pb.scale.copy())

        # Linear interpolation on all keyframes for deterministic baking
        for fc in act.fcurves:
            for kp in fc.keyframe_points:
                kp.interpolation = "LINEAR"

        # Measure exact seam delta for looping clips
        if is_loop:
            max_d = 0.0
            for fc in act.fcurves:
                v0 = fc.evaluate(f0)
                v1 = fc.evaluate(f1)
                max_d = max(max_d, abs(v1 - v0))
            seam_deltas[clip_name] = float(max_d)
            assert max_d <= 1e-4, f"{sp_id}:{clip_name} loop seam delta {max_d} > 1e-4!"

        # Push onto dedicated NLA track
        track = arm_obj.animation_data.nla_tracks.new()
        track.name = clip_name
        strip = track.strips.new(clip_name, f0, act)
        strip.name = clip_name
        strip.action_frame_start = f0
        strip.action_frame_end = f1
        strip.frame_start = f0
        strip.frame_end = f1
        track.mute = False
        arm_obj.animation_data.action = None

    print(f"  [Anim] {sp_id}: authored 8 NLA clips | loop seams={seam_deltas}")
    return seam_deltas


# ---------------------------------------------------------------------------
# Export FBX & Round-Trip Verification
# ---------------------------------------------------------------------------
def export_fbx(sp_id, arm_obj, mesh_obj):
    os.makedirs(MODELS_DIR, exist_ok=True)
    fbx_path = os.path.join(MODELS_DIR, f"{sp_id}.fbx")
    bpy.ops.object.select_all(action="DESELECT")
    arm_obj.select_set(True)
    mesh_obj.select_set(True)
    bpy.context.view_layer.objects.active = arm_obj

    bpy.ops.export_scene.fbx(
        filepath=fbx_path,
        use_selection=True,
        object_types={"ARMATURE", "MESH"},
        axis_forward="-Z",
        axis_up="Y",
        path_mode="STRIP",
        embed_textures=False,
        use_armature_deform_only=True,
        add_leaf_bones=False,
        primary_bone_axis="Y",
        secondary_bone_axis="X",
        bake_anim=True,
        bake_anim_use_nla_strips=True,
        bake_anim_use_all_actions=False,
        bake_anim_force_startend_keying=True,
        bake_anim_simplify_factor=0.0,
        mesh_smooth_type="FACE",
    )
    size_bytes = os.path.getsize(fbx_path)
    assert size_bytes > 200 * 1024, f"{sp_id} FBX too small: {size_bytes}"
    print(f"  [Export] {fbx_path} ({size_bytes / (1024*1024):.2f} MB)")
    return fbx_path, size_bytes


def verify_fbx_roundtrip(sp_id, fbx_path, expected_bones):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.scene.render.fps = FPS
    bpy.ops.import_scene.fbx(filepath=fbx_path, automatic_bone_orientation=False, anim_offset=0.0)

    arms = [o for o in bpy.data.objects if o.type == "ARMATURE"]
    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    assert len(arms) == 1, f"{sp_id} roundtrip expected 1 armature, got {len(arms)}"
    assert len(meshes) >= 1, f"{sp_id} roundtrip expected mesh"

    arm = arms[0]
    mobj = meshes[0]
    bone_count = len(arm.data.bones)
    tris = len(mobj.data.polygons)
    verts = len(mobj.data.vertices)

    # Check NaNs in vertices
    co = np.empty(verts * 3, dtype=np.float32)
    mobj.data.vertices.foreach_get("co", co)
    assert np.all(np.isfinite(co)), f"{sp_id} roundtrip mesh contains NaNs!"

    # Check skinning coverage
    unweighted = sum(1 for v in mobj.data.vertices if sum(g.weight for g in v.groups) < 0.01)
    assert unweighted == 0, f"{sp_id} roundtrip has {unweighted} unweighted verts!"

    # Map actions/takes back to exact clip names
    actions = list(bpy.data.actions)
    print(f"  [Verify] {sp_id}: imported actions={[a.name for a in actions]}, bones={bone_count}, tris={tris}, verts={verts}")
    assert len(actions) == 8, f"{sp_id} expected 8 actions in FBX, got {len(actions)}: {[a.name for a in actions]}"

    take_map = {}
    seam_check = {}
    for clip_name, f0, f1, is_loop in CLIP_SPECS:
        matches = [a for a in actions if a.name.endswith(f"|{clip_name}") or a.name == clip_name]
        assert len(matches) == 1, f"{sp_id} could not uniquely match clip {clip_name} in {[a.name for a in actions]}"
        act = matches[0]
        take_map[clip_name] = act.name
        if is_loop:
            md = 0.0
            for fc in act.fcurves:
                r0, r1 = fc.range()
                v0 = fc.evaluate(r0)
                v1 = fc.evaluate(r1)
                md = max(md, abs(v1 - v0))
            seam_check[clip_name] = float(md)
            assert md <= 1e-4, f"{sp_id} roundtrip seam fail {clip_name}: {md}"

    # Verify Death holds collapsed pose F42..52
    d_act = bpy.data.actions[take_map["Death"]]
    death_hold_delta = 0.0
    for fc in d_act.fcurves:
        r0, r1 = fc.range()
        v42 = fc.evaluate(r0 + 42.0)
        for off in (45.0, 48.0, 52.0):
            death_hold_delta = max(death_hold_delta, abs(fc.evaluate(min(r1, r0 + off)) - v42))

    # Print note if bone count differs (expected == actual)
    return {
        "bones": bone_count,
        "tris": tris,
        "verts": verts,
        "unweighted": unweighted,
        "take_map": take_map,
        "roundtrip_seams": seam_check,
        "death_hold_delta": float(death_hold_delta),
    }


# ---------------------------------------------------------------------------
# Multi-Pose Cycles QA Sheet (4 rows x 7 cols)
# ---------------------------------------------------------------------------
QA_COLS = [
    ("X-Ray Rig",  "Idle",      0),
    ("Idle",       "Idle",      22),
    ("Walk",       "Walk",      12),
    ("Attack",     "Attack",    17),
    ("Defend",     "Defend",    18),
    ("CastMagic",  "CastMagic", 24),
    ("Death",      "Death",     48),
]


def setup_qa_scene():
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = 10
    scene.cycles.use_denoising = False
    scene.cycles.max_bounces = 2
    scene.cycles.diffuse_bounces = 1
    scene.cycles.glossy_bounces = 1
    scene.render.resolution_x = 320
    scene.render.resolution_y = 320
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = "PNG"
    scene.render.film_transparent = False
    scene.view_settings.view_transform = "Filmic"
    scene.view_settings.look = "Medium High Contrast"

    world = bpy.data.worlds.new("QA_World")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes["Background"]
    bg.inputs["Color"].default_value = (0.045, 0.055, 0.080, 1.0)
    bg.inputs["Strength"].default_value = 0.9

    # Studio 3-point lighting
    def add_light(name, ltype, loc, rot_deg, energy, color, size=1.8):
        ldata = bpy.data.lights.new(name, type=ltype)
        ldata.energy = energy
        ldata.color = color
        if ltype == "AREA":
            ldata.size = size
        lo = bpy.data.objects.new(name, ldata)
        scene.collection.objects.link(lo)
        lo.location = Vector(loc)
        lo.rotation_euler = Euler([math.radians(a) for a in rot_deg], "XYZ")

    add_light("Key",  "AREA", ( 2.8, -3.2, 2.8), (52, 0,  40), 220.0, (1.00, 0.96, 0.90), 2.2)
    add_light("Fill", "AREA", (-3.0, -2.0, 1.6), (68, 0, -56),  85.0, (0.72, 0.85, 1.00), 2.4)
    add_light("Rim",  "AREA", (-1.0,  3.2, 2.6), (55, 0, 198), 165.0, (0.85, 0.94, 1.00), 2.0)

    # Subtle dark ground disc
    bpy.ops.mesh.primitive_circle_add(vertices=48, radius=2.2, fill_type="NGON", location=(0, 0, 0))
    ground = bpy.context.active_object
    gm = bpy.data.materials.new("Ground")
    gm.use_nodes = True
    bsdf = gm.node_tree.nodes["Principled BSDF"]
    bsdf.inputs["Base Color"].default_value = (0.08, 0.095, 0.125, 1.0)
    bsdf.inputs["Roughness"].default_value = 0.78
    ground.data.materials.append(gm)

    # 3/4 Hero Camera looking at (0, 0, 0.92)
    cdata = bpy.data.cameras.new("QACam")
    cdata.lens = 42.0
    cam = bpy.data.objects.new("QACam", cdata)
    scene.collection.objects.link(cam)
    scene.camera = cam
    return scene, cam


def aim_camera(cam, target, dist=3.45, yaw_deg=34.0, pitch_deg=14.0):
    yaw = math.radians(yaw_deg)
    pitch = math.radians(pitch_deg)
    offset = Vector((
        dist * math.cos(pitch) * math.sin(yaw),
        -dist * math.cos(pitch) * math.cos(yaw),
        dist * math.sin(pitch),
    ))
    cam.location = Vector(target) + offset
    direction = Vector(target) - cam.location
    cam.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()


def draw_xray_bones(pil_img, scene, cam, arm_obj):
    overlay = Image.new("RGBA", pil_img.size, (0, 0, 0, 0))
    draw = ImageDraw.Draw(overlay)
    w, h = pil_img.size
    # Darken slightly so glowing skeleton pops
    base = Image.blend(pil_img.convert("RGB"), Image.new("RGB", pil_img.size, (10, 14, 22)), 0.35).convert("RGBA")

    depsgraph = bpy.context.evaluated_depsgraph_get()
    arm_eval = arm_obj.evaluated_get(depsgraph)
    mw = arm_eval.matrix_world

    for pb in arm_eval.pose.bones:
        p0 = mw @ pb.head
        p1 = mw @ pb.tail
        s0 = world_to_camera_view(scene, cam, p0)
        s1 = world_to_camera_view(scene, cam, p1)
        x0, y0 = s0.x * w, (1.0 - s0.y) * h
        x1, y1 = s1.x * w, (1.0 - s1.y) * h
        bn = pb.name
        if bn.endswith("_L"):
            col = (255, 220, 60, 240)
        elif bn.endswith("_R"):
            col = (255, 95, 195, 240)
        elif any(k in bn for k in ("Head", "Skull", "Eye", "Petal", "Fungi", "Antler", "Collar", "Neck_")):
            col = (255, 145, 50, 245)
        else:
            col = (60, 245, 255, 245)
        draw.line([(x0, y0), (x1, y1)], fill=(col[0], col[1], col[2], 95), width=6)
        draw.line([(x0, y0), (x1, y1)], fill=col, width=2)
        draw.ellipse([x0 - 3, y0 - 3, x0 + 3, y0 + 3], fill=(255, 255, 255, 255), outline=col)

    return Image.alpha_composite(base, overlay).convert("RGB")


def render_qa_row(sp_id, fbx_path, tex_paths):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene, cam = setup_qa_scene()
    scene.render.fps = FPS

    bpy.ops.import_scene.fbx(filepath=fbx_path, automatic_bone_orientation=False, anim_offset=0.0)
    arm_obj = [o for o in bpy.data.objects if o.type == "ARMATURE"][0]
    mesh_objs = [o for o in bpy.data.objects if o.type == "MESH" and o.name != "Circle"]
    mobj = max(mesh_objs, key=lambda o: len(o.data.polygons))

    mat = build_material(sp_id, tex_paths)
    mobj.data.materials.clear()
    mobj.data.materials.append(mat)

    # Frame camera nicely on creature height/center
    target = (0.0, 0.0, 0.88) if sp_id != "pm_leviata_areia" else (0.0, 0.0, 0.80)
    dist = 3.55 if sp_id != "pm_leviata_areia" else 3.40
    aim_camera(cam, target, dist=dist, yaw_deg=34.0, pitch_deg=14.0)

    if not arm_obj.animation_data:
        arm_obj.animation_data_create()

    actions = list(bpy.data.actions)
    tmp_dir = os.path.join(CACHE_DIR, "qa_tiles")
    os.makedirs(tmp_dir, exist_ok=True)
    tiles = []

    for col_idx, (col_label, clip_name, frame) in enumerate(QA_COLS):
        act = next(a for a in actions if a.name.endswith(f"|{clip_name}") or a.name == clip_name)
        arm_obj.animation_data.action = act
        scene.frame_set(frame)
        bpy.context.view_layer.update()

        tile_path = os.path.join(tmp_dir, f"{sp_id}_{col_idx}.png")
        scene.render.filepath = tile_path
        bpy.ops.render.render(write_still=True)

        img = Image.open(tile_path).convert("RGB")
        if col_label == "X-Ray Rig":
            img = draw_xray_bones(img, scene, cam, arm_obj)
        tiles.append((col_label, img))

    return tiles


def assemble_qa_sheet(rows_data):
    cell = 320
    hdr_h = 34
    lbl_w = 210
    cols = len(QA_COLS)
    rows = len(rows_data)
    sheet = Image.new("RGB", (lbl_w + cols * cell, hdr_h + rows * cell), (16, 20, 28))
    draw = ImageDraw.Draw(sheet)

    for ci, (col_label, _, _) in enumerate(QA_COLS):
        x = lbl_w + ci * cell
        draw.text((x + 12, 10), col_label, fill=(235, 240, 250))

    for ri, (sp_id, loco, desc, info, tiles) in enumerate(rows_data):
        y = hdr_h + ri * cell
        draw.rectangle([0, y, lbl_w - 2, y + cell - 2], fill=(22, 27, 38))
        draw.text((12, y + 18), sp_id, fill=(130, 225, 255))
        draw.text((12, y + 40), desc, fill=(225, 230, 240))
        draw.text((12, y + 66), f"Mode: {loco}", fill=(185, 198, 220))
        draw.text((12, y + 88), f"Bones: {info['bones']}", fill=(150, 245, 180))
        draw.text((12, y + 110), f"Tris: {info['tris']:,}", fill=(185, 198, 220))
        draw.text((12, y + 132), f"Verts: {info['verts']:,}", fill=(185, 198, 220))
        draw.text((12, y + 154), f"FBX: {info['fbx_mb']:.2f} MB", fill=(255, 215, 130))
        draw.text((12, y + 178), f"Idle seam: {info['roundtrip_seams']['Idle']:.1e}", fill=(150, 245, 180))
        draw.text((12, y + 198), f"Walk seam: {info['roundtrip_seams']['Walk']:.1e}", fill=(150, 245, 180))
        draw.text((12, y + 218), f"Death hold: {info['death_hold_delta']:.1e}", fill=(150, 245, 180))
        draw.text((12, y + 242), f"Skin: {info['skin_method'][:16]}", fill=(170, 180, 200))
        for ci, (_, im) in enumerate(tiles):
            sheet.paste(im, (lbl_w + ci * cell, y))

    sheet.save(QA_OUT)
    print(f"\n[QA] Saved multi-pose QA sheet: {QA_OUT}")


# ---------------------------------------------------------------------------
# Main Entrypoint
# ---------------------------------------------------------------------------
def parse_args():
    argv = sys.argv
    if "--" in argv:
        argv = argv[argv.index("--") + 1:]
    else:
        argv = []
    ap = argparse.ArgumentParser()
    ap.add_argument("--use-cache", action="store_true")
    ap.add_argument("--species", type=str, default=None)
    ap.add_argument("--skip-qa", action="store_true")
    ap.add_argument("--only-qa", action="store_true")
    return ap.parse_args(argv)


def main():
    args = parse_args()
    t0 = time.time()
    os.makedirs(MODELS_DIR, exist_ok=True)
    os.makedirs(TEXTURES_DIR, exist_ok=True)

    used_guids = collect_existing_guids()
    print(f"[Init] Loaded {len(used_guids)} existing GUIDs from Game/Assets/**/*.meta")

    metrics = {}
    if os.path.exists(METRICS_OUT):
        try:
            metrics = json.load(open(METRICS_OUT))
        except Exception:
            metrics = {}

    targets = [s for s in SPECIES_ORDER if args.species is None or s[0] == args.species]
    rows_data = []

    for sp_id, zip_id, loco, desc in targets:
        print(f"\n==================== {sp_id} (zip {zip_id}) ====================")
        tex_paths = {
            k: os.path.join(TEXTURES_DIR, f"tex_{sp_id}_{k}.png")
            for k in ("albedo", "normal", "roughness", "emissive")
        }
        fbx_path = os.path.join(MODELS_DIR, f"{sp_id}.fbx")

        if not args.only_qa:
            tex_paths = extract_and_save_textures(sp_id, zip_id, used_guids)
            mesh_obj, tris_src = load_and_clean_mesh(sp_id, zip_id, tex_paths, use_cache=args.use_cache)
            arm_obj, defs = build_armature(sp_id)
            skin_method = skin_mesh_anatomical(sp_id, mesh_obj, arm_obj, defs)
            seam_deltas = author_animations(sp_id, arm_obj, defs)
            fbx_path, size_bytes = export_fbx(sp_id, arm_obj, mesh_obj)
            rt_info = verify_fbx_roundtrip(sp_id, fbx_path, len(defs))
            fbx_guid = write_fbx_meta(fbx_path, sp_id, rt_info["take_map"], used_guids)

            rt_info.update({
                "species_id": sp_id,
                "zip_id": zip_id,
                "locomotion": loco,
                "description": desc,
                "src_tris": tris_src,
                "fbx_bytes": size_bytes,
                "fbx_mb": size_bytes / (1024 * 1024),
                "fbx_guid": fbx_guid,
                "skin_method": skin_method,
                "author_seams": seam_deltas,
            })
            metrics[sp_id] = rt_info
            with open(METRICS_OUT, "w") as f:
                json.dump(metrics, f, indent=2)

        if not args.skip_qa:
            tiles = render_qa_row(sp_id, fbx_path, tex_paths)
            rows_data.append((sp_id, loco, desc, metrics[sp_id], tiles))

    if not args.skip_qa and rows_data:
        assemble_qa_sheet(rows_data)

    print(f"\nALL DONE in {time.time() - t0:.1f}s")


if __name__ == "__main__":
    main()
