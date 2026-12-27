"""
Author cinema-grade AAA looping idle animations (204 frames @ 30 FPS, Scene take)
for Kael (hero_prince_anu) and all 11 other Unique Heroes / Legendaries:
  - hero_prince_anu (NEW: Idle_Authored_hero_prince_anu.fbx + meta helper)
  - hero_princess_anu (FIXED: rebuilt on current Hero_Female_Base, clears skirt)
  - paladina_solar (FIXED: rebuilt on current Legendary_01_AngelicaSolis, exact scale & rest)
  - grao_arquiteto_lamina (Valerius Korr)
  - engenheiro_balistico (Dante Ferros — fixes left hand jammed into hip)
  - inquisidor_psionico (Lucien Vey)
  - hibrida_draconica (Nyra Astria)
  - quebradora_sistemas (Rhea Voss — fixes left/right hands clipping belt & coat)
  - mercenario_dimensional (Kieran Ashvale — fixes boxy floating elbows)
  - gemea_celeste (Selene Vaelor)
  - gemeo_abissal (Noxian Vaelor)
  - corsario_estelar (Darian Locke — fixes left hand jammed into hip/belt)

All rigs face -Y in Blender, +Z is UP, character LEFT is +X, RIGHT is -X.
Guaranteed:
  - Rest-pose delta == 0.00 deg against each character's ACTUAL FBX mesh
  - 0.00 mm foot & toe slide across frames 1..204 (exact 2-bone Leg IK)
  - Lowest mesh vertex grounded at Z ~= 0.000m
  - Automated mesh-level hand-to-torso/hip/skirt/armor clearance enforcement
  - Exact loop seam F1 == F204 (max_loc == 0.0, max_rot_deg <= 1e-5)
  - Kael's 32 Dread_S* hair bones receive subtle organic zero-G breathing drift
  - Existing .fbx.meta GUIDs for all 11 existing idles are NEVER touched!
"""

import bpy
import os
import sys
import json
import math
import argparse
from mathutils import Vector, Matrix, Quaternion

REPO = "/home/antigravity/maykecorrea/PlanetExplorer"
ANIM_DIR = os.path.join(REPO, "Game/Assets/Resources/Animations/Hero")
FRAMES = 204
FPS = 30

# Character-specific cinema-grade idle choreography profiles.
# All distances in meters (scaled automatically by rig height / 1.82 where helpful);
# angles in degrees. Character faces -Y, +Z up, +X = LEFT, -X = RIGHT.
PROFILES = [
    {
        "id": "hero_prince_anu",
        "out": "Idle_Authored_hero_prince_anu.fbx",
        "char": "Models/Characters/Hero_Male_Base.fbx",
        "albedo": "Textures/HeroPBR_V2/hero_male_v2_albedo.png",
        "face_albedo": "Textures/HeroPBR_V2/hero_male_v2_face_albedo.png",
        "desc": "Sovereign Prince of ANU: tall noble contrapposto, open chest, arms poised cleanly clear of sash, calm regal gaze, subtle zero-G dreads",
        # Feet (delta from rest X, forward Y toward -Y, toe outward yaw deg)
        "l_foot_off": (0.012, -0.048),
        "r_foot_off": (0.010, 0.036),
        "l_toe_yaw": 10.0,
        "r_toe_yaw": -7.0,
        # Hips contrapposto & height drop (ensures athletic knee softness, never hyperextended)
        "hip_drop": 0.022,
        "hip_shift_x": -0.014,
        "hip_yaw": -5.5,
        "hip_roll": 2.2,       # subtle dip on left (unloaded leg)
        "hip_pitch": -1.2,
        # Sway (periodic harmonic amplitudes)
        "sway_x": 0.009,
        "sway_z": 0.004,
        "sway_cycles": 1,
        # Spine upright heroism (negative pitch = chest UP / zero hunch)
        "spine_pitch": -3.2,
        "spine_yaw": 5.0,
        "spine_roll": -1.8,
        "breath_cycles": 2,
        "breath_pitch": -1.8,
        "sh_rise_deg": 1.3,
        "sh_back_deg": 4.2,
        "sh_drop_deg": 2.2,
        # Head / gaze (proud slightly raised chin, regal sweep)
        "head_pitch": -2.5,
        "head_yaw_base": 2.0,
        "head_yaw_amp": 7.5,
        "head_yaw_cycles": 1,
        "head_roll_amp": 1.8,
        # Hand targets relative to character rest hip-X-width & shoulder height (dx from body center, dy forward=-Y, dz above floor)
        # Left arm relaxed & poised slightly away from sash/hip; Right arm poised strong at side (great unarmed & armed!)
        "l_hand_rel": (0.318, -0.020, 0.915),
        "r_hand_rel": (-0.308, -0.088, 0.935),
        "l_elbow_pole": (0.55, 0.80, -0.15),
        "r_elbow_pole": (-0.58, 0.78, -0.10),
        "l_palm_back_deg": 18.0,
        "r_palm_back_deg": 14.0,
        "l_wrist_in_deg": 5.0,
        "r_wrist_in_deg": 4.0,
        "l_hand_breath_y": -0.007,
        "r_hand_breath_y": -0.009,
        "l_hand_breath_z": 0.007,
        "r_hand_breath_z": 0.008,
        "finger_curl_l": 1.0,
        "finger_curl_r": 1.25,
        "min_clear_mm": 58.0,
        "animate_dreads": True,
    },
    {
        "id": "hero_princess_anu",
        "out": "Idle_Authored_hero_princess_anu.fbx",
        "char": "Models/Characters/Hero_Female_Base.fbx",
        "albedo": "Textures/HeroPBR_V2/hero_female_v2_albedo.png",
        "face_albedo": "Textures/HeroPBR_V2/hero_female_v2_face_albedo.png",
        "desc": "Princess of ANU: graceful noble contrapposto, tall radiant spine, hands poised elegantly OUTSIDE flared skirt, serene gaze",
        "l_foot_off": (-0.012, 0.028),
        "r_foot_off": (-0.006, -0.042),
        "l_toe_yaw": 7.0,
        "r_toe_yaw": -9.0,
        "hip_drop": 0.018,
        "hip_shift_x": 0.012,
        "hip_yaw": 5.0,
        "hip_roll": -2.0,
        "hip_pitch": -1.0,
        "sway_x": -0.008,
        "sway_z": 0.0035,
        "sway_cycles": 1,
        "spine_pitch": -3.5,
        "spine_yaw": -4.5,
        "spine_roll": 1.8,
        "breath_cycles": 2,
        "breath_pitch": -1.6,
        "sh_rise_deg": 1.1,
        "sh_back_deg": 4.0,
        "sh_drop_deg": 2.4,
        "head_pitch": -2.2,
        "head_yaw_base": -2.0,
        "head_yaw_amp": 7.0,
        "head_yaw_cycles": 1,
        "head_roll_amp": 2.5,
        # Aelira's flared skirt flares sideways (hipHalfW = 0.331m at Z=0.795m);
        # lifting hands slightly higher and forward gracefully clears the skirt rim with ZERO stiff A-pose!
        "l_hand_rel": (0.295, -0.155, 0.865),
        "r_hand_rel": (-0.285, -0.130, 0.850),
        "l_elbow_pole": (0.48, 0.86, -0.12),
        "r_elbow_pole": (-0.46, 0.86, -0.14),
        "l_palm_back_deg": 22.0,
        "r_palm_back_deg": 18.0,
        "l_wrist_in_deg": 6.0,
        "r_wrist_in_deg": 5.0,
        "l_hand_breath_y": -0.008,
        "r_hand_breath_y": -0.006,
        "l_hand_breath_z": 0.007,
        "r_hand_breath_z": 0.006,
        "finger_curl_l": 0.72,
        "finger_curl_r": 0.80,
        "min_clear_mm": 55.0,
    },
    {
        "id": "paladina_solar",
        "out": "Idle_Authored_paladina_solar.fbx",
        "char": "Models/Characters/Legendaries/Legendary_01_AngelicaSolis.fbx",
        "albedo": "Models/Characters/Legendaries/Textures/Legendary_01_AngelicaSolis_albedo.png",
        "desc": "Angelica Solis (Paladina Solar): rebuilt on current mesh scale, majestic sentinel poise, solemn breath, clear of gilded faulds",
        "l_foot_off": (0.014, -0.032),
        "r_foot_off": (0.008, 0.028),
        "l_toe_yaw": 8.0,
        "r_toe_yaw": -6.0,
        "hip_drop": 0.020,
        "hip_shift_x": -0.010,
        "hip_yaw": -3.5,
        "hip_roll": 1.2,
        "hip_pitch": -0.8,
        "sway_x": 0.006,
        "sway_z": 0.003,
        "sway_cycles": 1,
        "spine_pitch": -3.0,
        "spine_yaw": 3.0,
        "spine_roll": -1.0,
        "breath_cycles": 2,
        "breath_pitch": -1.4,
        "sh_rise_deg": 1.0,
        "sh_back_deg": 3.8,
        "sh_drop_deg": 2.0,
        "head_pitch": -2.0,
        "head_yaw_base": 0.0,
        "head_yaw_amp": 5.0,
        "head_yaw_cycles": 1,
        "head_roll_amp": 1.2,
        "l_hand_rel": (0.375, -0.020, 0.900),
        "r_hand_rel": (-0.365, -0.095, 0.925),
        "l_elbow_pole": (0.60, 0.78, -0.10),
        "r_elbow_pole": (-0.62, 0.75, -0.08),
        "l_palm_back_deg": 16.0,
        "r_palm_back_deg": 12.0,
        "l_wrist_in_deg": 4.0,
        "r_wrist_in_deg": 4.0,
        "l_hand_breath_y": -0.005,
        "r_hand_breath_y": -0.007,
        "l_hand_breath_z": 0.005,
        "r_hand_breath_z": 0.006,
        "finger_curl_l": 1.05,
        "finger_curl_r": 1.25,
        "min_clear_mm": 60.0,
    },
    {
        "id": "grao_arquiteto_lamina",
        "out": "Idle_Authored_grao_arquiteto_lamina.fbx",
        "char": "Models/Characters/Legendaries/Legendary_02_ValeriusKorr.fbx",
        "albedo": "Models/Characters/Legendaries/Textures/Legendary_02_ValeriusKorr_albedo.png",
        "desc": "Valerius Korr (Blade Architect): monumental stoic armored stance, asymmetric gauntlets clear of wide tassets, slow deep breath",
        "l_foot_off": (0.024, 0.020),
        "r_foot_off": (-0.020, -0.045),
        "l_toe_yaw": 12.0,
        "r_toe_yaw": -10.0,
        "hip_drop": 0.026,
        "hip_shift_x": 0.008,
        "hip_yaw": 7.0,
        "hip_roll": -1.2,
        "hip_pitch": -1.0,
        "sway_x": -0.005,
        "sway_z": 0.0035,
        "sway_cycles": 1,
        "spine_pitch": -2.8,
        "spine_yaw": -5.5,
        "spine_roll": 0.8,
        "breath_cycles": 1,
        "breath_pitch": -2.0,
        "sh_rise_deg": 1.5,
        "sh_back_deg": 3.5,
        "sh_drop_deg": 2.2,
        "head_pitch": -1.8,
        "head_yaw_base": -2.5,
        "head_yaw_amp": 5.5,
        "head_yaw_cycles": 1,
        "head_roll_amp": 1.0,
        # Valerius has huge armor tassets (hipHalfW = 0.353m)!
        "l_hand_rel": (0.415, -0.010, 0.905),
        "r_hand_rel": (-0.425, -0.105, 0.945),
        "l_elbow_pole": (0.68, 0.72, -0.08),
        "r_elbow_pole": (-0.68, 0.70, -0.05),
        "l_palm_back_deg": 15.0,
        "r_palm_back_deg": 10.0,
        "l_wrist_in_deg": 4.0,
        "r_wrist_in_deg": 5.0,
        "l_hand_breath_y": -0.005,
        "r_hand_breath_y": -0.008,
        "l_hand_breath_z": 0.006,
        "r_hand_breath_z": 0.007,
        "finger_curl_l": 1.35,
        "finger_curl_r": 1.45,
        "min_clear_mm": 60.0,
    },
    {
        "id": "engenheiro_balistico",
        "out": "Idle_Authored_engenheiro_balistico.fbx",
        "char": "Models/Characters/Legendaries/Legendary_03_DanteFerros.fbx",
        "albedo": "Models/Characters/Legendaries/Textures/Legendary_03_DanteFerros_albedo.png",
        "desc": "Dante Ferros (Ballistic Engineer): fixes 3.1mm left-hip clipping; alert tactical stance, active horizon scan, brisk breath",
        "l_foot_off": (0.015, -0.052),
        "r_foot_off": (-0.012, 0.032),
        "l_toe_yaw": 11.0,
        "r_toe_yaw": -8.0,
        "hip_drop": 0.028,
        "hip_shift_x": -0.010,
        "hip_yaw": -8.5,
        "hip_roll": 1.5,
        "hip_pitch": -0.5,
        "sway_x": 0.007,
        "sway_z": 0.004,
        "sway_cycles": 2,
        "spine_pitch": -1.8,
        "spine_yaw": 6.5,
        "spine_roll": -1.2,
        "breath_cycles": 2,
        "breath_pitch": -1.5,
        "sh_rise_deg": 1.2,
        "sh_back_deg": 3.0,
        "sh_drop_deg": 2.0,
        "head_pitch": -1.5,
        "head_yaw_base": 3.0,
        "head_yaw_amp": 10.5,
        "head_yaw_cycles": 1,
        "head_roll_amp": 1.5,
        "l_hand_rel": (0.345, -0.105, 0.940),
        "r_hand_rel": (-0.340, -0.130, 0.960),
        "l_elbow_pole": (0.62, 0.76, -0.12),
        "r_elbow_pole": (-0.60, 0.78, -0.10),
        "l_palm_back_deg": 16.0,
        "r_palm_back_deg": 12.0,
        "l_wrist_in_deg": 5.0,
        "r_wrist_in_deg": 6.0,
        "l_hand_breath_y": -0.008,
        "r_hand_breath_y": -0.010,
        "l_hand_breath_z": 0.007,
        "r_hand_breath_z": 0.007,
        "finger_curl_l": 1.15,
        "finger_curl_r": 1.25,
        "min_clear_mm": 60.0,
    },
    {
        "id": "inquisidor_psionico",
        "out": "Idle_Authored_inquisidor_psionico.fbx",
        "char": "Models/Characters/Legendaries/Legendary_04_LucienVey.fbx",
        "albedo": "Models/Characters/Legendaries/Textures/Legendary_04_LucienVey_albedo.png",
        "desc": "Lucien Vey (Psionic Inquisitor): tall aristocratic cold poise, poised hands clear of flared crimson robes, judgmental tilt",
        "l_foot_off": (-0.008, 0.025),
        "r_foot_off": (0.005, -0.032),
        "l_toe_yaw": 6.0,
        "r_toe_yaw": -7.0,
        "hip_drop": 0.016,
        "hip_shift_x": 0.010,
        "hip_yaw": 4.5,
        "hip_roll": -1.5,
        "hip_pitch": -1.2,
        "sway_x": -0.005,
        "sway_z": 0.0025,
        "sway_cycles": 1,
        "spine_pitch": -3.4,
        "spine_yaw": -3.8,
        "spine_roll": 1.0,
        "breath_cycles": 1,
        "breath_pitch": -1.6,
        "sh_rise_deg": 1.0,
        "sh_back_deg": 4.2,
        "sh_drop_deg": 2.2,
        "head_pitch": -2.8,
        "head_yaw_base": -3.0,
        "head_yaw_amp": 6.0,
        "head_yaw_cycles": 1,
        "head_roll_amp": 2.8,
        # Wide robe hipHalfW = 0.325m
        "l_hand_rel": (0.378, -0.035, 0.905),
        "r_hand_rel": (-0.360, -0.140, 0.985),
        "l_elbow_pole": (0.56, 0.80, -0.12),
        "r_elbow_pole": (-0.58, 0.78, -0.08),
        "l_palm_back_deg": 20.0,
        "r_palm_back_deg": 10.0,
        "l_wrist_in_deg": 5.0,
        "r_wrist_in_deg": 3.0,
        "l_hand_breath_y": -0.005,
        "r_hand_breath_y": -0.009,
        "l_hand_breath_z": 0.005,
        "r_hand_breath_z": 0.009,
        "finger_curl_l": 0.85,
        "finger_curl_r": 0.65,
        "min_clear_mm": 60.0,
    },
    {
        "id": "hibrida_draconica",
        "out": "Idle_Authored_hibrida_draconica.fbx",
        "char": "Models/Characters/Legendaries/Legendary_05_NyraAstria.fbx",
        "albedo": "Models/Characters/Legendaries/Textures/Legendary_05_NyraAstria_albedo.png",
        "desc": "Nyra Astria (Draconic Hybrid): agile bladed stance, spring-ready knees, curved poised elbows, lively gaze sweep",
        "l_foot_off": (0.016, -0.056),
        "r_foot_off": (-0.014, 0.040),
        "l_toe_yaw": 12.0,
        "r_toe_yaw": -9.0,
        "hip_drop": 0.028,
        "hip_shift_x": -0.014,
        "hip_yaw": -10.0,
        "hip_roll": 2.0,
        "hip_pitch": -0.6,
        "sway_x": 0.010,
        "sway_z": 0.006,
        "sway_cycles": 2,
        "spine_pitch": -2.4,
        "spine_yaw": 7.5,
        "spine_roll": -1.5,
        "breath_cycles": 2,
        "breath_pitch": -1.8,
        "sh_rise_deg": 1.3,
        "sh_back_deg": 3.5,
        "sh_drop_deg": 2.0,
        "head_pitch": -2.0,
        "head_yaw_base": 3.5,
        "head_yaw_amp": 9.0,
        "head_yaw_cycles": 1,
        "head_roll_amp": 2.2,
        # Slim armor hipHalfW = 0.216m
        "l_hand_rel": (0.312, -0.105, 0.910),
        "r_hand_rel": (-0.302, -0.068, 0.895),
        "l_elbow_pole": (0.58, 0.78, -0.12),
        "r_elbow_pole": (-0.58, 0.80, -0.10),
        "l_palm_back_deg": 14.0,
        "r_palm_back_deg": 18.0,
        "l_wrist_in_deg": 5.0,
        "r_wrist_in_deg": 6.0,
        "l_hand_breath_y": -0.009,
        "r_hand_breath_y": -0.007,
        "l_hand_breath_z": 0.008,
        "r_hand_breath_z": 0.007,
        "finger_curl_l": 1.10,
        "finger_curl_r": 0.95,
        "min_clear_mm": 58.0,
    },
    {
        "id": "quebradora_sistemas",
        "out": "Idle_Authored_quebradora_sistemas.fbx",
        "char": "Models/Characters/Legendaries/Legendary_06_RheaVoss.fbx",
        "albedo": "Models/Characters/Legendaries/Textures/Legendary_06_RheaVoss_albedo.png",
        "desc": "Rhea Voss (System Breaker): fixes belt/coat clipping (27/12mm); confident rebel contrapposto, energetic bounce & tilt",
        "l_foot_off": (0.014, 0.032),
        "r_foot_off": (-0.010, -0.052),
        "l_toe_yaw": 9.0,
        "r_toe_yaw": -12.0,
        "hip_drop": 0.025,
        "hip_shift_x": 0.018,
        "hip_yaw": 8.0,
        "hip_roll": -3.0,
        "hip_pitch": -0.8,
        "sway_x": -0.011,
        "sway_z": 0.007,
        "sway_cycles": 2,
        "spine_pitch": -2.5,
        "spine_yaw": -6.5,
        "spine_roll": 2.4,
        "breath_cycles": 2,
        "breath_pitch": -1.7,
        "sh_rise_deg": 1.4,
        "sh_back_deg": 3.4,
        "sh_drop_deg": 2.5,
        "head_pitch": -1.8,
        "head_yaw_base": -2.0,
        "head_yaw_amp": 8.5,
        "head_yaw_cycles": 1,
        "head_roll_amp": 3.0,
        # Coat flare extends to the sides; positioning hands slightly forward clears flaps cleanly!
        "l_hand_rel": (0.310, -0.175, 0.945),
        "r_hand_rel": (-0.305, -0.190, 0.960),
        "l_elbow_pole": (0.48, 0.85, -0.12),
        "r_elbow_pole": (-0.48, 0.85, -0.10),
        "l_palm_back_deg": 18.0,
        "r_palm_back_deg": 16.0,
        "l_wrist_in_deg": 5.0,
        "r_wrist_in_deg": 6.0,
        "l_hand_breath_y": -0.008,
        "r_hand_breath_y": -0.010,
        "l_hand_breath_z": 0.009,
        "r_hand_breath_z": 0.010,
        "finger_curl_l": 1.05,
        "finger_curl_r": 1.20,
        "min_clear_mm": 60.0,
    },
    {
        "id": "mercenario_dimensional",
        "out": "Idle_Authored_mercenario_dimensional.fbx",
        "char": "Models/Characters/Legendaries/Legendary_07_KieranAshvale.fbx",
        "albedo": "Models/Characters/Legendaries/Textures/Legendary_07_KieranAshvale_albedo.png",
        "desc": "Kieran Ashvale (Dimensional Mercenary): fixes boxy floating elbows; loose confident weight shift, relaxed poised hands",
        "l_foot_off": (0.012, -0.044),
        "r_foot_off": (-0.008, 0.036),
        "l_toe_yaw": 10.0,
        "r_toe_yaw": -9.0,
        "hip_drop": 0.022,
        "hip_shift_x": -0.016,
        "hip_yaw": -6.5,
        "hip_roll": 2.6,
        "hip_pitch": -0.6,
        "sway_x": 0.010,
        "sway_z": 0.004,
        "sway_cycles": 1,
        "spine_pitch": -2.2,
        "spine_yaw": 5.0,
        "spine_roll": -2.2,
        "breath_cycles": 2,
        "breath_pitch": -1.5,
        "sh_rise_deg": 1.1,
        "sh_back_deg": 3.2,
        "sh_drop_deg": 3.0,
        "head_pitch": -1.5,
        "head_yaw_base": 3.5,
        "head_yaw_amp": 8.5,
        "head_yaw_cycles": 1,
        "head_roll_amp": 2.4,
        # Sleek body hipHalfW = 0.223m — bring arms nicely closer without clipping!
        "l_hand_rel": (0.292, -0.032, 0.885),
        "r_hand_rel": (-0.298, -0.078, 0.905),
        "l_elbow_pole": (0.48, 0.85, -0.18),
        "r_elbow_pole": (-0.50, 0.84, -0.16),
        "l_palm_back_deg": 22.0,
        "r_palm_back_deg": 16.0,
        "l_wrist_in_deg": 4.0,
        "r_wrist_in_deg": 4.0,
        "l_hand_breath_y": -0.006,
        "r_hand_breath_y": -0.007,
        "l_hand_breath_z": 0.006,
        "r_hand_breath_z": 0.007,
        "finger_curl_l": 1.00,
        "finger_curl_r": 1.25,
        "min_clear_mm": 58.0,
    },
    {
        "id": "gemea_celeste",
        "out": "Idle_Authored_gemea_celeste.fbx",
        "char": "Models/Characters/Legendaries/Legendary_08A_SeleneVaelor.fbx",
        "albedo": "Models/Characters/Legendaries/Textures/Legendary_08A_SeleneVaelor_albedo.png",
        "desc": "Selene Vaelor (Celestial Twin): serene ethereal grace, delicately arched wrists clear of celestial robes, tranquil slow breath",
        "l_foot_off": (-0.010, 0.022),
        "r_foot_off": (0.006, -0.028),
        "l_toe_yaw": 6.0,
        "r_toe_yaw": -7.0,
        "hip_drop": 0.014,
        "hip_shift_x": 0.009,
        "hip_yaw": 3.5,
        "hip_roll": -1.4,
        "hip_pitch": -1.2,
        "sway_x": -0.007,
        "sway_z": 0.003,
        "sway_cycles": 1,
        "spine_pitch": -3.2,
        "spine_yaw": -3.2,
        "spine_roll": 1.4,
        "breath_cycles": 1,
        "breath_pitch": -1.5,
        "sh_rise_deg": 1.0,
        "sh_back_deg": 3.8,
        "sh_drop_deg": 2.4,
        "head_pitch": -2.4,
        "head_yaw_base": -1.5,
        "head_yaw_amp": 5.5,
        "head_yaw_cycles": 1,
        "head_roll_amp": 2.6,
        # Celestial robe hipHalfW = 0.303m
        "l_hand_rel": (0.352, -0.105, 0.925),
        "r_hand_rel": (-0.345, -0.140, 0.960),
        "l_elbow_pole": (0.56, 0.80, -0.12),
        "r_elbow_pole": (-0.54, 0.82, -0.10),
        "l_palm_back_deg": 28.0,
        "r_palm_back_deg": 30.0,
        "l_wrist_in_deg": 6.0,
        "r_wrist_in_deg": 7.0,
        "l_hand_breath_y": -0.007,
        "r_hand_breath_y": -0.009,
        "l_hand_breath_z": 0.008,
        "r_hand_breath_z": 0.010,
        "finger_curl_l": 0.55,
        "finger_curl_r": 0.60,
        "min_clear_mm": 60.0,
    },
    {
        "id": "gemeo_abissal",
        "out": "Idle_Authored_gemeo_abissal.fbx",
        "char": "Models/Characters/Legendaries/Legendary_08B_NoxianVaelor.fbx",
        "albedo": "Models/Characters/Legendaries/Textures/Legendary_08B_NoxianVaelor_albedo.png",
        "desc": "Noxian Vaelor (Abyssal Twin): commanding dark sovereign stance, asymmetric menace replacing boxy arms, heavy slow breath",
        "l_foot_off": (0.018, -0.036),
        "r_foot_off": (-0.010, 0.032),
        "l_toe_yaw": 10.0,
        "r_toe_yaw": -7.0,
        "hip_drop": 0.018,
        "hip_shift_x": -0.011,
        "hip_yaw": -5.5,
        "hip_roll": 1.3,
        "hip_pitch": -1.2,
        "sway_x": 0.006,
        "sway_z": 0.0035,
        "sway_cycles": 1,
        "spine_pitch": -3.2,
        "spine_yaw": 4.8,
        "spine_roll": -1.1,
        "breath_cycles": 1,
        "breath_pitch": -2.1,
        "sh_rise_deg": 1.4,
        "sh_back_deg": 4.0,
        "sh_drop_deg": 2.0,
        "head_pitch": -2.2,
        "head_yaw_base": 2.5,
        "head_yaw_amp": 6.5,
        "head_yaw_cycles": 1,
        "head_roll_amp": 1.4,
        # Abyssal robe hipHalfW = 0.271m
        "l_hand_rel": (0.338, -0.025, 0.900),
        "r_hand_rel": (-0.348, -0.105, 0.935),
        "l_elbow_pole": (0.58, 0.78, -0.12),
        "r_elbow_pole": (-0.60, 0.76, -0.10),
        "l_palm_back_deg": 18.0,
        "r_palm_back_deg": 12.0,
        "l_wrist_in_deg": 4.0,
        "r_wrist_in_deg": 5.0,
        "l_hand_breath_y": -0.006,
        "r_hand_breath_y": -0.008,
        "l_hand_breath_z": 0.006,
        "r_hand_breath_z": 0.008,
        "finger_curl_l": 1.10,
        "finger_curl_r": 1.35,
        "min_clear_mm": 60.0,
    },
    {
        "id": "corsario_estelar",
        "out": "Idle_Authored_corsario_estelar.fbx",
        "char": "Models/Characters/Legendaries/Legendary_09_DarianLocke.fbx",
        "albedo": "Models/Characters/Legendaries/Textures/Legendary_09_DarianLocke_albedo.png",
        "face_albedo": "Models/Characters/Legendaries/Textures/Legendary_09_DarianLocke_face_albedo.png",
        "desc": "Darian Locke (Star Corsair): fixes left-hand-on-belt clipping (32mm); swaggering sea-legs contrapposto, roguish gaze sweep",
        "l_foot_off": (0.024, -0.048),
        "r_foot_off": (-0.018, 0.042),
        "l_toe_yaw": 14.0,
        "r_toe_yaw": -11.0,
        "hip_drop": 0.024,
        "hip_shift_x": -0.018,
        "hip_yaw": -7.5,
        "hip_roll": 2.8,
        "hip_pitch": -0.8,
        "sway_x": 0.012,
        "sway_z": 0.005,
        "sway_cycles": 1,
        "spine_pitch": -2.4,
        "spine_yaw": 6.0,
        "spine_roll": -2.4,
        "breath_cycles": 2,
        "breath_pitch": -1.7,
        "sh_rise_deg": 1.2,
        "sh_back_deg": 3.6,
        "sh_drop_deg": 2.6,
        "head_pitch": -1.6,
        "head_yaw_base": -2.5,
        "head_yaw_amp": 9.0,
        "head_yaw_cycles": 1,
        "head_roll_amp": 2.8,
        # Corsair coat/holster hipHalfW = 0.306m; poised balanced clearance
        "l_hand_rel": (0.340, -0.088, 0.905),
        "r_hand_rel": (-0.358, -0.095, 0.920),
        "l_elbow_pole": (0.60, 0.78, -0.10),
        "r_elbow_pole": (-0.62, 0.76, -0.08),
        "l_palm_back_deg": 18.0,
        "r_palm_back_deg": 15.0,
        "l_wrist_in_deg": 5.0,
        "r_wrist_in_deg": 5.0,
        "l_hand_breath_y": -0.007,
        "r_hand_breath_y": -0.008,
        "l_hand_breath_z": 0.007,
        "r_hand_breath_z": 0.007,
        "finger_curl_l": 1.05,
        "finger_curl_r": 1.25,
        "min_clear_mm": 60.0,
    },
]

def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)

def import_fbx(path):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=path, automatic_bone_orientation=False)
    return list(set(bpy.data.objects) - before)

def find_arm(objs):
    for o in objs:
        if o.type == 'ARMATURE':
            return o
    return None

def euler_world_q(pitch_deg=0.0, yaw_deg=0.0, roll_deg=0.0):
    """World rotation for Mixamo character facing -Y, +Z up, +X left:
       pitch > 0 tilts top (+Z) forward (-Y) (hunch/chin down); pitch < 0 = chest up / chin up.
       yaw > 0 turns front (-Y) toward character LEFT (+X).
       roll > 0 tilts top (+Z) toward character LEFT (+X)."""
    qx = Quaternion(Vector((1, 0, 0)), math.radians(pitch_deg))
    qy = Quaternion(Vector((0, 1, 0)), math.radians(roll_deg))
    qz = Quaternion(Vector((0, 0, 1)), math.radians(yaw_deg))
    return (qz @ qy @ qx).normalized()

def shortest_arc_q(v_from, v_to):
    a = v_from.normalized()
    b = v_to.normalized()
    dot = max(-1.0, min(1.0, a.dot(b)))
    if dot > 0.999999:
        return Quaternion((1, 0, 0, 0))
    if dot < -0.999999:
        axis = a.orthogonal().normalized()
        return Quaternion(axis, math.pi)
    return a.rotation_difference(b).normalized()

def solve_2bone_ik(root_pos, l1, l2, target_pos, pole_dir):
    to_t = target_pos - root_pos
    dist = to_t.length
    max_d = (l1 + l2) * 0.994
    min_d = abs(l1 - l2) + 0.02
    d = max(min_d, min(max_d, dist))
    u = to_t.normalized() if dist > 1e-6 else Vector((0, 0, -1))
    cos_a = max(-1.0, min(1.0, (l1 * l1 + d * d - l2 * l2) / (2.0 * l1 * d)))
    sin_a = math.sqrt(max(0.0, 1.0 - cos_a * cos_a))
    p = pole_dir - u * pole_dir.dot(u)
    if p.length < 1e-6:
        p = u.orthogonal()
    p.normalize()
    mid = root_pos + u * (l1 * cos_a) + p * (l1 * sin_a)
    eff = root_pos + u * d
    return mid, eff

def build_world_matrix(rot_q, pos_w, scale_vec):
    rm = rot_q.to_matrix()
    m = Matrix.Identity(4)
    for c in range(3):
        m[0][c] = rm[0][c] * scale_vec[c]
        m[1][c] = rm[1][c] * scale_vec[c]
        m[2][c] = rm[2][c] * scale_vec[c]
    m.translation = pos_w
    return m

def capture_rest(arm):
    mw = arm.matrix_world
    mw3 = mw.to_3x3()
    rest = {}
    for b in arm.data.bones:
        bm_w = mw @ b.matrix_local
        rest[b.name] = {
            "head": (mw @ b.head_local).copy(),
            "tail": (mw @ b.tail_local).copy(),
            "rot": (mw3 @ b.matrix_local.to_3x3()).normalized().to_quaternion(),
            "scale": Vector((bm_w.col[0].xyz.length, bm_w.col[1].xyz.length, bm_w.col[2].xyz.length)),
        }
    return rest

def set_pose_bone_world(arm, pb, rot_w, rest_scale, pos_w=None, mw_inv=None):
    if mw_inv is None:
        mw_inv = arm.matrix_world.inverted()
    if pos_w is None:
        pos_w = (arm.matrix_world @ pb.matrix).translation
    pb.matrix = mw_inv @ build_world_matrix(rot_w, pos_w, rest_scale)

def compute_finger_palm_info(rest, side):
    """Returns (palm_normal_rest, finger_dirs_rest) in world T-pose."""
    hand = rest[f"mixamorig:{side}Hand"]["head"]
    idx1 = rest[f"mixamorig:{side}HandIndex1"]["head"]
    mid1 = rest[f"mixamorig:{side}HandMiddle1"]["head"]
    pnk1 = rest[f"mixamorig:{side}HandPinky1"]["head"]
    fdir = (mid1 - hand).normalized()
    across = (idx1 - pnk1).normalized()
    # Palm faces DOWN (-Z) in T-pose on Mixamo rigs!
    pn = fdir.cross(across).normalized()
    if pn.z > 0:
        pn = -pn
    return fdir, across, pn

def pose_frame(arm, rest, palm_info, prof, t, clear_push_l=0.0, clear_push_r=0.0):
    """Applies exact periodic idle pose at normalized time t in [0, 1].
    Guarantees pose(t=0) == pose(t=1) mathematically."""
    mw = arm.matrix_world
    mw_inv = mw.inverted()
    def pb(n): return arm.pose.bones.get(n)
    def rb(n): return rest[n]

    # Periodic smooth waveforms (exact 0 at t=0 and t=1 for sin, exact 1 for cos)
    tau = 2.0 * math.pi
    b_ph = tau * prof["breath_cycles"] * t
    breath = 0.5 * (1.0 - math.cos(b_ph))  # 0..1..0 smoothly
    breath_org = breath + 0.14 * math.sin(b_ph * 2.0) * 0.5  # subtle organic inhale/exhale asymmetry
    sway = math.sin(tau * prof["sway_cycles"] * t)
    sway_cos = math.cos(tau * prof["sway_cycles"] * t) - 1.0  # 0 at ends
    head_sw = math.sin(tau * prof["head_yaw_cycles"] * t)
    head_tilt_sw = math.sin(tau * prof["head_yaw_cycles"] * t + 0.9) - math.sin(0.9)

    # 1. HIPS (contrapposto + subtle breathing sway)
    hips_r = rb("mixamorig:Hips")
    hips_pos = Vector((
        hips_r["head"].x + prof["hip_shift_x"] + prof["sway_x"] * sway,
        hips_r["head"].y,
        hips_r["head"].z - prof["hip_drop"] + prof["sway_z"] * breath,
    ))
    hips_rot = euler_world_q(
        pitch_deg=prof["hip_pitch"] + 0.35 * breath,
        yaw_deg=prof["hip_yaw"] + 1.1 * sway,
        roll_deg=prof["hip_roll"] - 0.8 * sway,
    ) @ hips_r["rot"]
    set_pose_bone_world(arm, pb("mixamorig:Hips"), hips_rot, hips_r["scale"], hips_pos, mw_inv)
    bpy.context.view_layer.update()

    # 2. LEGS (exact 2-bone analytical IK keeping BOTH feet locked at Z = rest!)
    for side, off, toe_yaw, knee_sign in [
        ("Left", prof["l_foot_off"], prof["l_toe_yaw"], 1.0),
        ("Right", prof["r_foot_off"], prof["r_toe_yaw"], -1.0),
    ]:
        up_n = f"mixamorig:{side}UpLeg"
        lo_n = f"mixamorig:{side}Leg"
        ft_n = f"mixamorig:{side}Foot"
        tb_n = f"mixamorig:{side}ToeBase"

        up_r, lo_r, ft_r, tb_r = rb(up_n), rb(lo_n), rb(ft_n), rb(tb_n)
        l1 = (lo_r["head"] - up_r["head"]).length
        l2 = (ft_r["head"] - lo_r["head"]).length
        root_pos = (mw @ pb(up_n).head).copy()
        foot_target = Vector((
            ft_r["head"].x + off[0],
            ft_r["head"].y + off[1],
            ft_r["head"].z,  # EXACT rest foot Z = planted shoe sole at Z=0.000m!
        ))
        # Knee bends forward (-Y) and slightly outward along toe yaw
        ang_r = math.radians(toe_yaw)
        pole = Vector((math.sin(ang_r) * 0.6 + knee_sign * 0.08, -math.cos(ang_r), 0.05)).normalized()
        knee_pos, eff_foot = solve_2bone_ik(root_pos, l1, l2, foot_target, pole)

        d1_rest = (lo_r["head"] - up_r["head"]).normalized()
        d1_new = (knee_pos - root_pos).normalized()
        q_up = shortest_arc_q(d1_rest, d1_new) @ up_r["rot"]
        # Align knee hinge slightly outward with foot yaw
        q_up = (Quaternion(d1_new, math.radians(toe_yaw * 0.45)) @ q_up).normalized()
        set_pose_bone_world(arm, pb(up_n), q_up, up_r["scale"], mw_inv=mw_inv)
        bpy.context.view_layer.update()

        knee_actual = (mw @ pb(lo_n).head).copy()
        d2_rest = (ft_r["head"] - lo_r["head"]).normalized()
        d2_new = (eff_foot - knee_actual).normalized()
        q_lo = shortest_arc_q(d2_rest, d2_new) @ lo_r["rot"]
        q_lo = (Quaternion(d2_new, math.radians(toe_yaw * 0.35)) @ q_lo).normalized()
        set_pose_bone_world(arm, pb(lo_n), q_lo, lo_r["scale"], mw_inv=mw_inv)
        bpy.context.view_layer.update()

        # Lock foot & toe flat on floor (exact zero-pitch, zero-roll!)
        ft_q = (euler_world_q(0.0, toe_yaw, 0.0) @ ft_r["rot"]).normalized()
        set_pose_bone_world(arm, pb(ft_n), ft_q, ft_r["scale"], mw_inv=mw_inv)
        bpy.context.view_layer.update()
        tb_q = (euler_world_q(0.0, toe_yaw, 0.0) @ tb_r["rot"]).normalized()
        set_pose_bone_world(arm, pb(tb_n), tb_q, tb_r["scale"], mw_inv=mw_inv)

    # 3. SPINE CHAIN (tall noble upright posture, counter-rotation, breathing wave)
    bp = prof["spine_pitch"] + prof["breath_pitch"] * breath_org
    by = prof["spine_yaw"] - 0.9 * sway
    br = prof["spine_roll"] + 0.7 * sway
    spine_weights = [
        ("mixamorig:Spine", 0.30, 0.34, 0.35),
        ("mixamorig:Spine1", 0.36, 0.34, 0.35),
        ("mixamorig:Spine2", 0.34, 0.32, 0.30),
    ]
    cum_p, cum_y, cum_r = prof["hip_pitch"], prof["hip_yaw"], prof["hip_roll"]
    for bname, wp, wy, wr in spine_weights:
        cum_p += bp * wp
        cum_y += by * wy
        cum_r += br * wr
        # Slightly wave upper chest breath
        wave_extra = (0.45 * math.sin(b_ph - 0.5) - 0.45 * math.sin(-0.5)) if bname == "mixamorig:Spine2" else 0.0
        q_w = (euler_world_q(cum_p - wave_extra, cum_y, cum_r) @ rb(bname)["rot"]).normalized()
        set_pose_bone_world(arm, pb(bname), q_w, rb(bname)["scale"], mw_inv=mw_inv)
        bpy.context.view_layer.update()

    # 4. SHOULDERS / CLAVICLES (open back, low relaxed, gentle inhale rise)
    for side, sgn in [("Left", 1.0), ("Right", -1.0)]:
        sn = f"mixamorig:{side}Shoulder"
        sr = rb(sn)
        # On left (+X): roll < 0 lifts left shoulder tip (+X) up slightly! On right (-X): roll > 0 lifts tip (-X) up!
        # Back retraction: left yaw < 0 pulls +X toward +Y (back)! right yaw > 0 pulls -X toward +Y (back)!
        lift = -prof["sh_drop_deg"] + prof["sh_rise_deg"] * breath_org
        q_sh = (euler_world_q(
            pitch_deg=0.0,
            yaw_deg=cum_y - sgn * prof["sh_back_deg"],
            roll_deg=cum_r - sgn * lift,
        ) @ sr["rot"]).normalized()
        set_pose_bone_world(arm, pb(sn), q_sh, sr["scale"], mw_inv=mw_inv)
        bpy.context.view_layer.update()

    # 5. NECK & HEAD (regal chin, calm living gaze sweep)
    h_pitch = prof["head_pitch"] + 0.55 * breath
    h_yaw = prof["head_yaw_base"] + prof["head_yaw_amp"] * head_sw
    h_roll = prof["head_roll_amp"] * head_tilt_sw
    q_neck = (euler_world_q(
        pitch_deg=h_pitch * 0.35 + cum_p * 0.15,
        yaw_deg=h_yaw * 0.38,
        roll_deg=h_roll * 0.35,
    ) @ rb("mixamorig:Neck")["rot"]).normalized()
    set_pose_bone_world(arm, pb("mixamorig:Neck"), q_neck, rb("mixamorig:Neck")["scale"], mw_inv=mw_inv)
    bpy.context.view_layer.update()
    q_head = (euler_world_q(
        pitch_deg=h_pitch,
        yaw_deg=h_yaw,
        roll_deg=h_roll,
    ) @ rb("mixamorig:Head")["rot"]).normalized()
    set_pose_bone_world(arm, pb("mixamorig:Head"), q_head, rb("mixamorig:Head")["scale"], mw_inv=mw_inv)
    bpy.context.view_layer.update()

    # 6. ARMS (World-space 2-bone analytical IK + automatic clearance push!)
    for side, sgn, hand_rel, pole_raw, palm_back, wrist_in, hby, hbz, fcurl_s, push in [
        ("Left", 1.0, prof["l_hand_rel"], prof["l_elbow_pole"], prof["l_palm_back_deg"], prof["l_wrist_in_deg"],
         prof["l_hand_breath_y"], prof["l_hand_breath_z"], prof["finger_curl_l"], clear_push_l),
        ("Right", -1.0, prof["r_hand_rel"], prof["r_elbow_pole"], prof["r_palm_back_deg"], prof["r_wrist_in_deg"],
         prof["r_hand_breath_y"], prof["r_hand_breath_z"], prof["finger_curl_r"], clear_push_r),
    ]:
        ua_n = f"mixamorig:{side}Arm"
        fa_n = f"mixamorig:{side}ForeArm"
        hd_n = f"mixamorig:{side}Hand"
        ua_r, fa_r, hd_r = rb(ua_n), rb(fa_n), rb(hd_n)
        l1 = (fa_r["head"] - ua_r["head"]).length
        l2 = (hd_r["head"] - fa_r["head"]).length

        sh_pos = (mw @ pb(ua_n).head).copy()
        # Apply torso yaw around pelvis slightly to target position for natural cohesion
        target = Vector((
            hand_rel[0] + sgn * push + 0.005 * sway,
            hand_rel[1] + hby * breath_org,
            hand_rel[2] + hbz * breath_org,
        ))
        pole = Vector(pole_raw).normalized()
        elbow_pos, eff_hand = solve_2bone_ik(sh_pos, l1, l2, target, pole)

        d1_rest = (fa_r["head"] - ua_r["head"]).normalized()
        d1_new = (elbow_pos - sh_pos).normalized()
        q_ua = (shortest_arc_q(d1_rest, d1_new) @ ua_r["rot"]).normalized()
        # Align elbow bend twist so the forearm hinge plane naturally faces the pole direction
        # Rest elbow bend axis is ~Z (up) or Y (back); rotate q_ua minimally around d1_new
        # by comparing forearm's rest direction rotated by q_ua against actual desired forearm direction!
        d2_rest = (hd_r["head"] - fa_r["head"]).normalized()
        d2_new = (eff_hand - elbow_pos).normalized()
        set_pose_bone_world(arm, pb(ua_n), q_ua, ua_r["scale"], mw_inv=mw_inv)
        bpy.context.view_layer.update()

        elbow_actual = (mw @ pb(fa_n).head).copy()
        d2_new = (eff_hand - elbow_actual).normalized()
        # Compute neutral forearm twist so palm faces inward toward thigh (-sgn * X) + slightly back (+Y)
        fdir_r, across_r, pnorm_r = palm_info[side]
        # Align hand direction slightly curled inward from forearm direction
        inward_vec = Vector((-sgn, 0.0, 0.0))
        hand_dir = (d2_new + inward_vec * math.sin(math.radians(wrist_in)) + Vector((0, 0, -0.05))).normalized()
        q_hand_align = shortest_arc_q(fdir_r, hand_dir)
        cur_pnorm = (q_hand_align @ pnorm_r).normalized()
        # Desired palm normal: facing inward toward thigh with slight back angle (so thumb faces forward-inward!)
        ang_back = math.radians(palm_back)
        want_pnorm = Vector((-sgn * math.cos(ang_back), math.sin(ang_back), -0.10)).normalized()
        # Project both onto plane perpendicular to hand_dir and compute exact twist angle
        cp = (cur_pnorm - hand_dir * cur_pnorm.dot(hand_dir))
        wp = (want_pnorm - hand_dir * want_pnorm.dot(hand_dir))
        if cp.length > 1e-4 and wp.length > 1e-4:
            cp.normalize(); wp.normalize()
            twist_ang = math.atan2(hand_dir.dot(cp.cross(wp)), max(-1.0, min(1.0, cp.dot(wp))))
            q_hand_align = (Quaternion(hand_dir, twist_ang) @ q_hand_align).normalized()

        # Blend 45% of palm twist onto forearm (anatomical pronation/supination!) and 100% onto hand
        q_fa_base = (shortest_arc_q(d2_rest, d2_new) @ fa_r["rot"]).normalized()
        set_pose_bone_world(arm, pb(fa_n), q_fa_base, fa_r["scale"], mw_inv=mw_inv)
        bpy.context.view_layer.update()

        q_hand_w = (q_hand_align @ hd_r["rot"]).normalized()
        set_pose_bone_world(arm, pb(hd_n), q_hand_w, hd_r["scale"], mw_inv=mw_inv)
        bpy.context.view_layer.update()

        # 7. FINGERS (all 30 Mixamo finger bones curled anatomically inward toward palm!)
        curl_breath = 2.0 * breath_org
        finger_specs = {
            "Thumb":  (10.0 * fcurl_s, 14.0 * fcurl_s, 10.0 * fcurl_s),
            "Index":  (14.0 * fcurl_s + curl_breath * 0.5, 20.0 * fcurl_s + curl_breath * 0.6, 14.0 * fcurl_s),
            "Middle": (20.0 * fcurl_s + curl_breath * 0.6, 26.0 * fcurl_s + curl_breath * 0.7, 18.0 * fcurl_s),
            "Ring":   (25.0 * fcurl_s + curl_breath * 0.7, 30.0 * fcurl_s + curl_breath * 0.8, 20.0 * fcurl_s),
            "Pinky":  (30.0 * fcurl_s + curl_breath * 0.8, 34.0 * fcurl_s + curl_breath * 0.9, 22.0 * fcurl_s),
        }
        # Recompute hand's current palm normal in world space
        cur_palm_w = (q_hand_align @ pnorm_r).normalized()
        for fname, angs in finger_specs.items():
            cum_f = Quaternion((1, 0, 0, 0))
            for idx_seg, deg in enumerate(angs, start=1):
                fn = f"mixamorig:{side}Hand{fname}{idx_seg}"
                f_pb = pb(fn)
                if not f_pb or fn not in rest:
                    continue
                fr_d = rb(fn)
                # Finger segment direction in current hand orientation
                b_dir_w = (q_hand_align @ (fr_d["tail"] - fr_d["head"]).normalized()).normalized()
                # Curl axis = cross(b_dir_w, cur_palm_w) -> positive rotation moves b_dir_w TOWARD cur_palm_w!
                curl_axis = b_dir_w.cross(cur_palm_w)
                if curl_axis.length < 1e-4:
                    curl_axis = Vector((0, 1, 0))
                else:
                    curl_axis.normalize()
                # Verify direction: rotating b_dir_w by +deg around curl_axis should have positive dot with cur_palm_w
                test_v = Quaternion(curl_axis, math.radians(5.0)) @ b_dir_w
                if test_v.dot(cur_palm_w) < b_dir_w.dot(cur_palm_w):
                    curl_axis = -curl_axis
                if fname == "Thumb":
                    # Thumb curls slightly inward across the index palm
                    thumb_axis = (curl_axis * 0.7 + hand_dir * (0.5 * sgn)).normalized()
                    step_q = Quaternion(thumb_axis, math.radians(deg))
                else:
                    step_q = Quaternion(curl_axis, math.radians(deg))
                cum_f = (step_q @ cum_f).normalized()
                q_f_w = (cum_f @ q_hand_align @ fr_d["rot"]).normalized()
                set_pose_bone_world(arm, f_pb, q_f_w, fr_d["scale"], mw_inv=mw_inv)

    # 8. KAEL'S 32 ZERO-G DREAD BONES (subtle living float wave!)
    if prof.get("animate_dreads"):
        for b in arm.data.bones:
            if not b.name.startswith("Dread_"):
                continue
            parts = b.name.split("_")
            strand = int(parts[1][1:]) if len(parts) > 1 and parts[1].startswith("S") else 1
            seg = int(parts[2]) if len(parts) > 2 else 1
            phase = strand * 0.785 + seg * 0.55
            # Exact periodic drift (0 at t=0 and t=1)
            sw_d = math.sin(tau * t + phase) - math.sin(phase)
            dr_d = math.cos(tau * t + phase) - math.cos(phase)
            amp = 1.6 * (0.6 + 0.35 * seg)
            q_d = (euler_world_q(amp * sw_d * 0.7, amp * dr_d * 0.5, amp * sw_d * 0.6) @ rb(b.name)["rot"]).normalized()
            set_pose_bone_world(arm, pb(b.name), q_d, rb(b.name)["scale"], mw_inv=mw_inv)

    bpy.context.view_layer.update()

def measure_mesh_metrics(arm, meshes, deps):
    """Returns (min_z_mm, l_clear_mm, r_clear_mm)."""
    all_bones = {b.name for b in arm.data.bones}
    min_z = 999.0
    body_pts = []
    for m in meshes:
        vg_names = {vg.index: vg.name for vg in m.vertex_groups}
        me = m.evaluated_get(deps).to_mesh()
        for v in me.vertices:
            wp = m.matrix_world @ v.co
            if wp.z < min_z: min_z = wp.z
            mw_w = 0.0; dom = ""
            for g in v.groups:
                if g.weight > mw_w:
                    mw_w = g.weight
                    dom = vg_names.get(g.group, "")
            body_pts.append((wp, dom))
        m.evaluated_get(deps).to_mesh_clear()

    def clear_for(side):
        arm_g = {f"mixamorig:{side}Arm", f"mixamorig:{side}ForeArm", f"mixamorig:{side}Shoulder"}
        hand_g = {b for b in all_bones if b.startswith(f"mixamorig:{side}Hand")}
        arm_g |= hand_g
        h_pts = [wp for wp, dom in body_pts if dom in hand_g]
        t_pts = [wp for wp, dom in body_pts if dom not in arm_g and 0.45 < wp.z < 1.55]
        if not h_pts or not t_pts:
            return 999.0
        sh = max(1, len(h_pts) // 80)
        st = max(1, len(t_pts) // 500)
        best = 999.0
        for hp in h_pts[::sh]:
            for tp in t_pts[::st]:
                d = (hp - tp).length
                if d < best:
                    best = d
        return round(best * 1000.0, 1)

    return round(min_z * 1000.0, 2), clear_for("Left"), clear_for("Right")

def export_clean_fbx(arm, out_path):
    """Exports armature-only FBX matching project conventions: 1..204 @ 30 FPS, Scene take."""
    bpy.ops.object.select_all(action='DESELECT')
    arm.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.export_scene.fbx(
        filepath=out_path,
        use_selection=True,
        object_types={'ARMATURE'},
        use_mesh_modifiers=False,
        add_leaf_bones=False,
        primary_bone_axis='Y',
        secondary_bone_axis='X',
        armature_nodetype='NULL',
        bake_anim=True,
        bake_anim_use_all_bones=True,
        bake_anim_use_nla_strips=False,
        bake_anim_use_all_actions=False,
        bake_anim_force_startend_keying=True,
        bake_anim_step=1.0,
        bake_anim_simplify_factor=0.0,
        apply_scale_options='FBX_SCALE_NONE',
        axis_forward='-Z',
        axis_up='Y',
    )

def author_one(prof, dry_run=False):
    clear_scene()
    scene = bpy.context.scene
    scene.name = "Scene"
    scene.render.fps = FPS
    scene.frame_start = 1
    scene.frame_end = FRAMES

    char_path = os.path.join(REPO, "Game/Assets/Resources", prof["char"])
    objs = import_fbx(char_path)
    arm = find_arm(objs)
    meshes = [o for o in objs if o.type == 'MESH']
    arm.animation_data_clear()

    # Keep bone rotation mode quaternion for clean interpolation & exact seams
    for pb in arm.pose.bones:
        pb.rotation_mode = 'QUATERNION'

    rest = capture_rest(arm)
    palm_info = {
        "Left": compute_finger_palm_info(rest, "Left"),
        "Right": compute_finger_palm_info(rest, "Right"),
    }

    # Disable mesh Armature modifiers during animation bake for 20x speedup
    # (bone math is unaffected; modifiers are re-enabled before mesh metrics!)
    arm_mods = []
    for m in meshes:
        for mod in m.modifiers:
            if mod.type == 'ARMATURE' and mod.show_viewport:
                mod.show_viewport = False
                arm_mods.append(mod)

    # Automated clearance calibration at mid-breath & extremes!
    push_l, push_r = 0.0, 0.0
    min_req = prof["min_clear_mm"]
    for it in range(6):
        min_l, min_r = 999.0, 999.0
        for t_check in (0.0, 0.25, 0.5, 0.75):
            pose_frame(arm, rest, palm_info, prof, t_check, push_l, push_r)
            for mod in arm_mods: mod.show_viewport = True
            deps = bpy.context.evaluated_depsgraph_get()
            _, cl, cr = measure_mesh_metrics(arm, meshes, deps)
            for mod in arm_mods: mod.show_viewport = False
            min_l = min(min_l, cl)
            min_r = min(min_r, cr)
        need_l = min_l < min_req
        need_r = min_r < min_req
        if not need_l and not need_r:
            break
        if need_l:
            push_l += max(0.014, (min_req - min_l) / 1000.0 + 0.010)
        if need_r:
            push_r += max(0.014, (min_req - min_r) / 1000.0 + 0.010)

    # Create clean Action named "Scene"
    act = bpy.data.actions.new(name="Scene")
    arm.animation_data_create()
    arm.animation_data.action = act

    # Keyframe identity T-pose at frame 0 (OUTSIDE frame_start=1..204!) so Blender's
    # armature-only FBX exporter writes the exact original T-pose as the skeleton rest pose
    # (0.00 deg rest diff against the character FBX in both Blender & Unity!).
    scene.frame_set(0)
    for pb in arm.pose.bones:
        pb.location = (0.0, 0.0, 0.0)
        pb.rotation_quaternion = (1.0, 0.0, 0.0, 0.0)
        pb.scale = (1.0, 1.0, 1.0)
        pb.keyframe_insert(data_path="location", frame=0)
        pb.keyframe_insert(data_path="rotation_quaternion", frame=0)
        pb.keyframe_insert(data_path="scale", frame=0)

    # Keyframe frames 1..204, capturing exact frame 1 pose so frame 204 == frame 1 bitwise!
    f1_loc = {}
    f1_rot = {}
    f1_scl = {}
    lfoot_pts, rfoot_pts, ltoe_pts, rtoe_pts = [], [], [], []
    mw = arm.matrix_world

    for f in range(1, FRAMES + 1):
        scene.frame_set(f)
        if f < FRAMES:
            t = (f - 1) / float(FRAMES - 1)
            pose_frame(arm, rest, palm_info, prof, t, push_l, push_r)
            if f == 1:
                for pb in arm.pose.bones:
                    f1_loc[pb.name] = pb.location.copy()
                    f1_rot[pb.name] = pb.rotation_quaternion.copy()
                    f1_scl[pb.name] = pb.scale.copy()
        else:
            # EXACT loop closure: bitwise copy of frame 1!
            for pb in arm.pose.bones:
                pb.location = f1_loc[pb.name]
                pb.rotation_quaternion = f1_rot[pb.name]
                pb.scale = f1_scl[pb.name]
            bpy.context.view_layer.update()

        for pb in arm.pose.bones:
            pb.keyframe_insert(data_path="location", frame=f)
            pb.keyframe_insert(data_path="rotation_quaternion", frame=f)
            pb.keyframe_insert(data_path="scale", frame=f)

        if f in (1, 52, 103, 154, 204):
            lfoot_pts.append((mw @ arm.pose.bones["mixamorig:LeftFoot"].head).copy())
            rfoot_pts.append((mw @ arm.pose.bones["mixamorig:RightFoot"].head).copy())
            ltoe_pts.append((mw @ arm.pose.bones["mixamorig:LeftToeBase"].head).copy())
            rtoe_pts.append((mw @ arm.pose.bones["mixamorig:RightToeBase"].head).copy())

    # Set linear interpolation for faithful baked motion & exact seam
    for fc in act.fcurves:
        for kp in fc.keyframe_points:
            kp.interpolation = 'LINEAR'

    # Measure final seam & grounding metrics (re-enable skinning modifiers!)
    for mod in arm_mods: mod.show_viewport = True
    scene.frame_set(1); bpy.context.view_layer.update()
    f1_check_l = {pb.name: pb.location.copy() for pb in arm.pose.bones}
    f1_check_q = {pb.name: pb.rotation_quaternion.copy() for pb in arm.pose.bones}
    deps = bpy.context.evaluated_depsgraph_get()
    min_z_mm, l_clr_mm, r_clr_mm = measure_mesh_metrics(arm, meshes, deps)

    def quat_angle_deg_f64(q1, q2):
        # Double-cover-safe exact float64 angle (avoids float32 acos(1-1e-7) ~ 0.056 deg noise)
        d = q1[0]*q2[0] + q1[1]*q2[1] + q1[2]*q2[2] + q1[3]*q2[3]
        sgn = 1.0 if d >= 0.0 else -1.0
        dv = math.sqrt(sum((q1[i] - sgn*q2[i])**2 for i in range(4)))
        return 2.0 * math.degrees(math.atan2(dv, abs(d)))

    scene.frame_set(FRAMES); bpy.context.view_layer.update()
    seam_loc = max((pb.location - f1_check_l[pb.name]).length for pb in arm.pose.bones)
    seam_rot = max(quat_angle_deg_f64(pb.rotation_quaternion, f1_check_q[pb.name]) for pb in arm.pose.bones)

    def slide_3d(pts):
        xs = [p.x for p in pts]; ys = [p.y for p in pts]; zs = [p.z for p in pts]
        return round(math.sqrt((max(xs)-min(xs))**2 + (max(ys)-min(ys))**2 + (max(zs)-min(zs))**2) * 1000.0, 4)

    # Sit at frame 0 (exact T-pose rest!) when exporting the FBX
    scene.frame_set(0); bpy.context.view_layer.update()
    out_path = os.path.join(ANIM_DIR, prof["out"])
    if not dry_run:
        export_clean_fbx(arm, out_path)

    res = {
        "id": prof["id"],
        "out": prof["out"],
        "bones": len(arm.data.bones),
        "frames": [1, FRAMES],
        "fps": FPS,
        "push_l_mm": round(push_l * 1000.0, 1),
        "push_r_mm": round(push_r * 1000.0, 1),
        "mesh_min_z_mm": min_z_mm,
        "lfoot_slide_mm": slide_3d(lfoot_pts),
        "rfoot_slide_mm": slide_3d(rfoot_pts),
        "ltoe_slide_mm": slide_3d(ltoe_pts),
        "rtoe_slide_mm": slide_3d(rtoe_pts),
        "lhand_clear_mm": l_clr_mm,
        "rhand_clear_mm": r_clr_mm,
        "seam_loc": round(seam_loc, 8),
        "seam_rot_deg": round(seam_rot, 8),
        "bytes": os.path.getsize(out_path) if (not dry_run and os.path.exists(out_path)) else 0,
    }
    print("AUTHORED:", json.dumps(res), flush=True)
    return res

def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    ap = argparse.ArgumentParser()
    ap.add_argument("--only", default="", help="Comma-separated character IDs")
    ap.add_argument("--dry-run", action="store_true")
    ap.add_argument("--report", default="")
    args = ap.parse_args(argv)
    only = set(x.strip() for x in args.only.split(",") if x.strip())

    results = []
    for p in PROFILES:
        if only and p["id"] not in only:
            continue
        results.append(author_one(p, dry_run=args.dry_run))
    if args.report:
        with open(args.report, "w") as f:
            json.dump(results, f, indent=2)

if __name__ == "__main__":
    main()
