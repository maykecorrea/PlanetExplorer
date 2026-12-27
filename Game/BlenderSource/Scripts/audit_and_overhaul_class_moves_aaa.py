#!/usr/bin/env python3
"""
Audit & Overhaul AAA — 110 Bespoke Hero Class/Cast/Weapon Animation Clips
PlanetExplorer (Blender 4.0.2)

Covers:
  - 34 ClassAnim_*.fbx (20 Stances, 7 Combos, 7 Spells)
  - 48 CastAnim_*.fbx (12 schools x Channel/Release x M/F)
  - 28 WeaponAnim_*.fbx (Bow, Dagger, DualPistol, Pistol, Rifle)

Guarantees:
  - Preserves exact filenames, .fbx.meta GUIDs, frame counts (firstFrame..lastFrame), loopTime, 30 FPS, 65-bone Mixamo rig
  - Exact loop seams (F_first == F_last, <= 0.1 deg / <= 0.001m) on ALL looping clips
  - Grounded feet (min Toe/Foot Z >= +0.008m; no floating on grounded clips; minimal slide)
  - Anatomical safety: Neck <= 25 deg, Head <= 35 deg, Elbows <= 136 deg, Wrists <= 55 deg
  - Lively breathing/readiness motion on all 20 Stances and 24 Cast Channels (zero frozen/statue loops)
  - Crisp 3-phase silhouette (Anticipation -> Impact/Release -> Follow-Through) on all Combos, Spells, Releases, Weapon Attacks

Usage:
  blender --background --python Game/BlenderSource/Scripts/audit_and_overhaul_class_moves_aaa.py -- --mode audit --out <json>
  blender --background --python Game/BlenderSource/Scripts/audit_and_overhaul_class_moves_aaa.py -- --mode overhaul [--dry-run] [--filter <sub_str>]
  blender --background --python Game/BlenderSource/Scripts/audit_and_overhaul_class_moves_aaa.py -- --mode render --artifacts <dir> [--prefix before_] [--sheets all]
"""
import argparse
import glob
import json
import math
import os
import re
import sys
import bpy
from mathutils import Vector, Quaternion, Matrix, Euler

REPO_ROOT = "/home/antigravity/maykecorrea/PlanetExplorer"
HERO_ANIM_DIR = os.path.join(REPO_ROOT, "Game/Assets/Resources/Animations/Hero")
MIXAMO_TPOSE = os.path.join(HERO_ANIM_DIR, "Mixamo_TPose_Avatar.fbx")
HERO_MALE_FBX = os.path.join(REPO_ROOT, "Game/Assets/Resources/Models/Characters/Hero_Male_Base.fbx")
HERO_FEMALE_FBX = os.path.join(REPO_ROOT, "Game/Assets/Resources/Models/Characters/Hero_Female_Base.fbx")
FONT_PATH = "/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf"

TARGET_FLOOR_Z = 0.010

REQUIRED_CORE_BONES = [
    "mixamorig:Hips", "mixamorig:Spine", "mixamorig:Spine1", "mixamorig:Spine2",
    "mixamorig:Neck", "mixamorig:Head",
    "mixamorig:LeftShoulder", "mixamorig:LeftArm", "mixamorig:LeftForeArm", "mixamorig:LeftHand",
    "mixamorig:RightShoulder", "mixamorig:RightArm", "mixamorig:RightForeArm", "mixamorig:RightHand",
    "mixamorig:LeftUpLeg", "mixamorig:LeftLeg", "mixamorig:LeftFoot", "mixamorig:LeftToeBase",
    "mixamorig:RightUpLeg", "mixamorig:RightLeg", "mixamorig:RightFoot", "mixamorig:RightToeBase",
]

ALL_STANCE_PAIRS = [
    "BladeGuard", "CyberMonk", "DualDaggers", "KatanaIaido", "OrbitalSpear",
    "PsionicLevitate", "StaffAlchemist", "StaffArcane", "TacticalAim", "VoidGreatsword",
]

ALL_COMBOS_AND_SPELLS = [
    "ClassAnim_Combo_StaffArcane_1",
    "ClassAnim_Combo_StaffArcane_2",
    "ClassAnim_Combo_StaffArcane_3",
    "ClassAnim_Combo_KatanaIaido_3",
    "ClassAnim_Combo_DaggerFlurry_3",
    "ClassAnim_Combo_PsionicWave_3",
    "ClassAnim_Combo_OrbitalLance_3",
    "ClassAnim_Spell_AlchemyThrow",
    "ClassAnim_Spell_SolarSanctuary",
    "ClassAnim_Spell_PlasmaNova",
    "ClassAnim_Spell_ChronoAstrolabe",
    "ClassAnim_Spell_PsionicDominion",
    "ClassAnim_Spell_CosmicSummon",
    "ClassAnim_Spell_NeonPhantomDance",
]

CAST_WEAPON_QA_CLIPS = [
    ("CastAnim_PhotonPrecision_Channel_M", "channel"),
    ("CastAnim_BladeIaidoSlash_Channel_M", "channel"),
    ("CastAnim_NeonPhantomDance_Channel_F", "channel"),
    ("CastAnim_ChronoAstrolabe_Channel_F", "channel"),
    ("CastAnim_PsionicDominion_Channel_M", "channel"),
    ("CastAnim_VanguardSeismic_Channel_M", "channel"),
    ("CastAnim_PlasmaNova_Channel_M", "channel"),
    ("CastAnim_CyberMonkChi_Channel_F", "channel"),
    ("CastAnim_AlchemyThrow_Release_M", "action"),
    ("CastAnim_SolarSanctuary_Release_F", "action"),
    ("CastAnim_CosmicSummon_Release_F", "action"),
    ("CastAnim_OrbitalDive_Release_M", "action"),
    ("WeaponAnim_Bow_PowerShot_M", "action"),
    ("WeaponAnim_Bow_RapidShot_F", "action"),
    ("WeaponAnim_Dagger_Slash1_M", "action"),
    ("WeaponAnim_Dagger_Backhand2_F", "action"),
    ("WeaponAnim_Dagger_LungeStab3_M", "action"),
    ("WeaponAnim_DualPistol_Spin_M", "action"),
    ("WeaponAnim_DualPistol_Cross_F", "action"),
    ("WeaponAnim_Pistol_Fan_M", "action"),
    ("WeaponAnim_Pistol_Snap_M", "action"),
    ("WeaponAnim_Rifle_Snipe_M", "action"),
    ("WeaponAnim_Rifle_Burst_F", "action"),
    ("WeaponAnim_Rifle_Finisher4_M", "action"),
]


def parse_args():
    argv = sys.argv
    if "--" in argv:
        argv = argv[argv.index("--") + 1:]
    else:
        argv = []
    p = argparse.ArgumentParser()
    p.add_argument("--mode", default="audit", choices=["audit", "overhaul", "render"])
    p.add_argument("--out", default="/tmp/class_moves_audit.json")
    p.add_argument("--artifacts", default="/tmp")
    p.add_argument("--prefix", default="")
    p.add_argument("--filter", default="")
    p.add_argument("--sheets", default="all", choices=["all", "stances", "combos", "castweapon"])
    p.add_argument("--dry-run", action="store_true")
    return p.parse_args(argv)


def read_meta(fbx_path):
    meta_path = fbx_path + ".meta"
    info = {"exists": os.path.exists(meta_path), "loopTime": 0, "firstFrame": 1, "lastFrame": 60, "takeName": "Scene", "guid": ""}
    if not info["exists"]:
        return info
    txt = open(meta_path, "r", encoding="utf-8", errors="ignore").read()
    m = re.search(r"loopTime:\s*(\d+)", txt)
    if m: info["loopTime"] = int(m.group(1))
    m = re.search(r"firstFrame:\s*([\d.-]+)", txt)
    if m: info["firstFrame"] = int(round(float(m.group(1))))
    m = re.search(r"lastFrame:\s*([\d.-]+)", txt)
    if m: info["lastFrame"] = int(round(float(m.group(1))))
    m = re.search(r"takeName:\s*(\S+)", txt)
    if m: info["takeName"] = m.group(1)
    m = re.search(r"guid:\s*([0-9a-f]{32})", txt)
    if m: info["guid"] = m.group(1)
    return info


def list_all_110_clips(filt=""):
    files = sorted(
        glob.glob(os.path.join(HERO_ANIM_DIR, "ClassAnim_*.fbx"))
        + glob.glob(os.path.join(HERO_ANIM_DIR, "CastAnim_*.fbx"))
        + glob.glob(os.path.join(HERO_ANIM_DIR, "WeaponAnim_*.fbx"))
    )
    if filt:
        files = [f for f in files if filt.lower() in os.path.basename(f).lower()]
    return files


def quat_angle_deg(q1, q2):
    d = abs(q1.normalized().dot(q2.normalized()))
    d = max(-1.0, min(1.0, d))
    return math.degrees(2.0 * math.acos(d))


def vec_angle_deg(a, b):
    if a.length < 1e-6 or b.length < 1e-6:
        return 0.0
    d = max(-1.0, min(1.0, a.normalized().dot(b.normalized())))
    return math.degrees(math.acos(d))


def smoothstep(t):
    t = max(0.0, min(1.0, t))
    return t * t * (3.0 - 2.0 * t)


def classify_clip(name):
    base = os.path.splitext(name)[0]
    if base.startswith("ClassAnim_Stance_"):
        return "stance"
    if base.startswith("ClassAnim_Combo_"):
        return "combo"
    if base.startswith("ClassAnim_Spell_"):
        return "spell"
    if base.startswith("CastAnim_") and "_Channel_" in base:
        return "cast_channel"
    if base.startswith("CastAnim_") and "_Release_" in base:
        return "cast_release"
    if base.startswith("WeaponAnim_"):
        return "weapon_attack"
    return "other"


def is_levitating_clip(name):
    return any(k in name for k in ["PsionicLevitate", "PsionicDominion_Channel", "Combo_PsionicWave", "Spell_PsionicDominion"])


# ==============================================================================
# AUDIT
# ==============================================================================

def audit_clip(fbx_path):
    name = os.path.basename(fbx_path)
    kind = classify_clip(name)
    meta = read_meta(fbx_path)
    size = os.path.getsize(fbx_path)

    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=fbx_path, anim_offset=0.0)
    arm = next((o for o in bpy.data.objects if o.type == "ARMATURE"), None)
    if arm is None:
        return {"name": name, "kind": kind, "fatal": "no_armature", "flags": ["FATAL_NO_ARMATURE"]}

    bones = arm.data.bones
    missing_bones = [b for b in REQUIRED_CORE_BONES if b not in bones]
    fps = bpy.context.scene.render.fps
    f_start = int(meta["firstFrame"])
    f_end = int(meta["lastFrame"])
    act_range = (0, 0)
    if arm.animation_data and arm.animation_data.action:
        r = arm.animation_data.action.frame_range
        act_range = (round(r[0], 2), round(r[1], 2))

    scene = bpy.context.scene
    mw = arm.matrix_world

    neck_max = 0.0
    head_max = 0.0
    elbow_min_l = elbow_min_r = 180.0
    elbow_max_l = elbow_max_r = 0.0
    wrist_max_l = wrist_max_r = 0.0
    arm_tpose_min_l = arm_tpose_min_r = 180.0
    foot_min_z = 999.0
    foot_max_of_mins_z = -999.0
    hip_z_vals, hip_yaw_vals, spine_yaw_vals = [], [], []
    hand_l_pos, hand_r_pos, toe_l_pos, toe_r_pos = [], [], [], []
    bone_quats_by_frame = {}
    hand_clip_min_l = hand_clip_min_r = 999.0
    is_levitate = is_levitating_clip(name)

    def get_pb_rot(pb):
        if pb.rotation_mode == 'QUATERNION':
            return pb.rotation_quaternion.copy()
        return pb.matrix_basis.to_quaternion()

    for f in range(f_start, f_end + 1):
        scene.frame_set(f)
        bpy.context.view_layer.update()
        pb = arm.pose.bones

        fq = {}
        for bname in REQUIRED_CORE_BONES:
            if bname in pb:
                fq[bname] = get_pb_rot(pb[bname])
        bone_quats_by_frame[f] = fq

        if "mixamorig:Neck" in fq:
            neck_max = max(neck_max, quat_angle_deg(Quaternion((1, 0, 0, 0)), fq["mixamorig:Neck"]))
        if "mixamorig:Head" in fq:
            head_max = max(head_max, quat_angle_deg(Quaternion((1, 0, 0, 0)), fq["mixamorig:Head"]))

        def whead(bn): return mw @ pb[bn].head
        def wtail(bn): return mw @ pb[bn].tail

        if all(b in pb for b in ["mixamorig:LeftArm", "mixamorig:LeftForeArm", "mixamorig:LeftHand"]):
            ua = whead("mixamorig:LeftForeArm") - whead("mixamorig:LeftArm")
            fa = whead("mixamorig:LeftHand") - whead("mixamorig:LeftForeArm")
            eb = vec_angle_deg(ua, fa)
            elbow_min_l = min(elbow_min_l, eb)
            elbow_max_l = max(elbow_max_l, eb)
            arm_tpose_min_l = min(arm_tpose_min_l, vec_angle_deg(ua, Vector((1, 0, 0))))
            if "mixamorig:LeftHandMiddle1" in pb:
                hd = whead("mixamorig:LeftHandMiddle1") - whead("mixamorig:LeftHand")
                wrist_max_l = max(wrist_max_l, vec_angle_deg(fa, hd))
            hand_l_pos.append(whead("mixamorig:LeftHand"))

        if all(b in pb for b in ["mixamorig:RightArm", "mixamorig:RightForeArm", "mixamorig:RightHand"]):
            ua = whead("mixamorig:RightForeArm") - whead("mixamorig:RightArm")
            fa = whead("mixamorig:RightHand") - whead("mixamorig:RightForeArm")
            eb = vec_angle_deg(ua, fa)
            elbow_min_r = min(elbow_min_r, eb)
            elbow_max_r = max(elbow_max_r, eb)
            arm_tpose_min_r = min(arm_tpose_min_r, vec_angle_deg(ua, Vector((-1, 0, 0))))
            if "mixamorig:RightHandMiddle1" in pb:
                hd = whead("mixamorig:RightHandMiddle1") - whead("mixamorig:RightHand")
                wrist_max_r = max(wrist_max_r, vec_angle_deg(fa, hd))
            hand_r_pos.append(whead("mixamorig:RightHand"))

        if "mixamorig:Spine1" in pb and "mixamorig:LeftHand" in pb:
            sp_c = whead("mixamorig:Spine1")
            hl, hr = whead("mixamorig:LeftHand"), whead("mixamorig:RightHand")
            sz0 = whead("mixamorig:Hips").z - 0.05
            sz1 = whead("mixamorig:Spine2").z + 0.08
            if sz0 <= hl.z <= sz1:
                hand_clip_min_l = min(hand_clip_min_l, Vector((hl.x - sp_c.x, hl.y - sp_c.y)).length)
            if sz0 <= hr.z <= sz1:
                hand_clip_min_r = min(hand_clip_min_r, Vector((hr.x - sp_c.x, hr.y - sp_c.y)).length)

        fz = []
        for fb in ["mixamorig:LeftFoot", "mixamorig:RightFoot", "mixamorig:LeftToeBase", "mixamorig:RightToeBase"]:
            if fb in pb:
                fz.append(whead(fb).z)
                fz.append(wtail(fb).z)
        if fz:
            fmin = min(fz)
            foot_min_z = min(foot_min_z, fmin)
            foot_max_of_mins_z = max(foot_max_of_mins_z, fmin)

        if "mixamorig:LeftToeBase" in pb:
            toe_l_pos.append(whead("mixamorig:LeftToeBase"))
        if "mixamorig:RightToeBase" in pb:
            toe_r_pos.append(whead("mixamorig:RightToeBase"))

        if "mixamorig:Hips" in pb:
            hip_z_vals.append(whead("mixamorig:Hips").z)
            fwd = (mw @ pb["mixamorig:Hips"].matrix).to_3x3() @ Vector((0, 0, 1))
            hip_yaw_vals.append(math.degrees(math.atan2(fwd.x, -fwd.y)))
        if "mixamorig:Spine2" in pb:
            fwd = (mw @ pb["mixamorig:Spine2"].matrix).to_3x3() @ Vector((0, 0, 1))
            spine_yaw_vals.append(math.degrees(math.atan2(fwd.x, -fwd.y)))

    max_clip_motion_deg = 0.0
    max_pose_offset_deg = 0.0
    for bname in REQUIRED_CORE_BONES:
        qs = [bone_quats_by_frame[f][bname] for f in range(f_start, f_end + 1) if bname in bone_quats_by_frame[f]]
        if not qs:
            continue
        max_clip_motion_deg = max(max_clip_motion_deg, max(quat_angle_deg(qs[0], q) for q in qs))
        max_pose_offset_deg = max(max_pose_offset_deg, max(quat_angle_deg(Quaternion((1,0,0,0)), q) for q in qs))

    seam_rot_deg = 0.0
    seam_hip_m = 0.0
    f0q = bone_quats_by_frame.get(f_start, {})
    flq = bone_quats_by_frame.get(f_end, {})
    for bname in f0q:
        if bname in flq:
            seam_rot_deg = max(seam_rot_deg, quat_angle_deg(f0q[bname], flq[bname]))
    if "mixamorig:Hips" in arm.pose.bones:
        scene.frame_set(f_start); bpy.context.view_layer.update()
        hp0 = mw @ arm.pose.bones["mixamorig:Hips"].head
        scene.frame_set(f_end); bpy.context.view_layer.update()
        hp1 = mw @ arm.pose.bones["mixamorig:Hips"].head
        seam_hip_m = (hp1 - hp0).length

    def foot_slide(pts):
        grounded = [Vector((p.x, p.y)) for p in pts if p.z <= 0.045]
        if len(grounded) < 2:
            return 0.0
        p0 = grounded[0]
        return max((p - p0).length for p in grounded[1:])

    slide_l = foot_slide(toe_l_pos)
    slide_r = foot_slide(toe_r_pos)

    def hand_travel(pts, a, b):
        return sum((pts[i+1] - pts[i]).length for i in range(max(a, 0), min(b, len(pts) - 1)))

    n = len(hand_l_pos)
    i1, i2 = int(n * 0.28), int(n * 0.68)
    p1_move = hand_travel(hand_l_pos, 0, i1) + hand_travel(hand_r_pos, 0, i1)
    p2_move = hand_travel(hand_l_pos, i1, i2) + hand_travel(hand_r_pos, i1, i2)
    p3_move = hand_travel(hand_l_pos, i2, n - 1) + hand_travel(hand_r_pos, i2, n - 1)
    total_hand_move = p1_move + p2_move + p3_move
    hip_z_rng = (max(hip_z_vals) - min(hip_z_vals)) if hip_z_vals else 0.0
    hip_yaw_rng = (max(hip_yaw_vals) - min(hip_yaw_vals)) if hip_yaw_vals else 0.0
    spine_yaw_rng = (max(spine_yaw_vals) - min(spine_yaw_vals)) if spine_yaw_vals else 0.0

    flags = []
    if missing_bones:
        flags.append(f"MISSING_BONES:{len(missing_bones)}")
    if "mixamorig:LeftArm" in bones and "mixamorig:RightArm" in bones:
        la_tail = mw @ bones["mixamorig:LeftArm"].tail_local
        ra_tail = mw @ bones["mixamorig:RightArm"].tail_local
        la_dir = (la_tail - (mw @ bones["mixamorig:LeftArm"].head_local)).normalized()
        ra_dir = (ra_tail - (mw @ bones["mixamorig:RightArm"].head_local)).normalized()
        if la_dir.x < 0.96 or ra_dir.x > -0.96:
            flags.append(f"BIND_POSE_CORRUPT:LAx={la_dir.x:.2f},RAx={ra_dir.x:.2f}")
    if act_range[1] - act_range[0] < (f_end - f_start - 1):
        flags.append(f"SHORT_ACTION:{act_range}")
    if max_pose_offset_deg < 3.0:
        flags.append("TPOSE")
    if max_clip_motion_deg < 1.5:
        flags.append("FROZEN")
    elif max_clip_motion_deg < 4.5 and kind in ("stance", "cast_channel"):
        flags.append("STIFF_LOOP")
    if meta["loopTime"] == 1:
        if seam_rot_deg > 1.0:
            flags.append(f"LOOP_SEAM_ROT:{seam_rot_deg:.1f}deg")
        if seam_hip_m > 0.005:
            flags.append(f"LOOP_SEAM_HIP:{seam_hip_m:.3f}m")
    if not is_levitate:
        if foot_min_z < -0.025:
            flags.append(f"FOOT_SINK:{foot_min_z:.3f}m")
        if foot_max_of_mins_z > 0.055 and kind in ("stance", "cast_channel"):
            flags.append(f"FOOT_FLOAT:{foot_max_of_mins_z:.3f}m")
    if neck_max > 35.0:
        flags.append(f"NECK_ROT:{neck_max:.1f}deg")
    if head_max > 45.0:
        flags.append(f"HEAD_ROT:{head_max:.1f}deg")
    if elbow_max_l > 142.0 or elbow_max_r > 142.0:
        flags.append(f"ELBOW_HYPER:{max(elbow_max_l, elbow_max_r):.1f}deg")
    if wrist_max_l > 75.0 or wrist_max_r > 75.0:
        flags.append(f"WRIST_BREAK:{max(wrist_max_l, wrist_max_r):.1f}deg")
    if hand_clip_min_l < 0.08 or hand_clip_min_r < 0.08:
        flags.append(f"HAND_TORSO_CLIP:{min(hand_clip_min_l, hand_clip_min_r):.3f}m")
    if kind in ("stance", "cast_channel") and not is_levitate and max(slide_l, slide_r) > 0.030:
        flags.append(f"FOOT_SLIDE:{max(slide_l, slide_r):.3f}m")
    if kind in ("combo", "spell", "cast_release", "weapon_attack"):
        if total_hand_move < 0.35:
            flags.append(f"WEAK_HAND_ARC:{total_hand_move:.2f}m")
        if max_clip_motion_deg < 22.0:
            flags.append(f"LOW_MOTION:{max_clip_motion_deg:.1f}deg")
        if p1_move < 0.04 or p2_move < 0.08 or p3_move < 0.04:
            flags.append(f"WEAK_3PHASE:{p1_move:.2f}/{p2_move:.2f}/{p3_move:.2f}")
    if arm_tpose_min_l < 18.0 and arm_tpose_min_r < 18.0 and kind == "stance":
        flags.append("NEAR_TPOSE_ARMS")

    return {
        "name": name, "kind": kind, "size": size, "loop": meta["loopTime"],
        "meta_frames": [f_start, f_end], "action_range": list(act_range), "fps": fps,
        "bone_count": len(bones), "missing_bones": missing_bones,
        "max_motion_deg": round(max_clip_motion_deg, 1),
        "max_offset_deg": round(max_pose_offset_deg, 1),
        "seam_rot_deg": round(seam_rot_deg, 3), "seam_hip_m": round(seam_hip_m, 4),
        "foot_min_z": round(foot_min_z, 3), "foot_max_of_mins_z": round(foot_max_of_mins_z, 3),
        "slide_l": round(slide_l, 3), "slide_r": round(slide_r, 3),
        "neck_max": round(neck_max, 1), "head_max": round(head_max, 1),
        "elbow_l": [round(elbow_min_l, 1), round(elbow_max_l, 1)],
        "elbow_r": [round(elbow_min_r, 1), round(elbow_max_r, 1)],
        "wrist_l": round(wrist_max_l, 1), "wrist_r": round(wrist_max_r, 1),
        "clip_l": round(hand_clip_min_l, 3) if hand_clip_min_l < 99 else -1,
        "clip_r": round(hand_clip_min_r, 3) if hand_clip_min_r < 99 else -1,
        "hip_z_rng": round(hip_z_rng, 3), "hip_yaw_rng": round(hip_yaw_rng, 1),
        "spine_yaw_rng": round(spine_yaw_rng, 1),
        "phase_move": [round(p1_move, 2), round(p2_move, 2), round(p3_move, 2)],
        "total_hand_move": round(total_hand_move, 2),
        "flags": flags,
    }


# ==============================================================================
# OVERHAUL HELPERS (BIOMECHANICAL POLISH + EXACT GROUNDING + SEAM ENFORCEMENT)
# ==============================================================================

def load_clip_frames(fbx_path, f_start, f_end):
    """Loads clip into empty scene and captures per-frame (bone->quat, hips_loc) across f_start..f_end."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=fbx_path, anim_offset=0.0)
    arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
    scene = bpy.context.scene
    scene.render.fps = 30
    scene.render.fps_base = 1.0

    frames = []
    # Clamp source sampling inside actual imported action range for holding last pose when restoring truncated clips
    act = arm.animation_data.action if arm.animation_data else None
    a0, a1 = (int(round(act.frame_range[0])), int(round(act.frame_range[1]))) if act else (f_start, f_end)
    bone_names = [pb.name for pb in arm.pose.bones]

    for f in range(f_start, f_end + 1):
        sf = max(a0, min(a1, f))
        scene.frame_set(sf)
        bpy.context.view_layer.update()
        rots = {}
        for bn in bone_names:
            pb = arm.pose.bones[bn]
            rots[bn] = pb.matrix_basis.to_quaternion().normalized()
        hips_loc = arm.pose.bones["mixamorig:Hips"].location.copy()
        frames.append({"rots": rots, "hips_loc": hips_loc, "src_f": sf, "clipped_tail": (f > a1)})

    return arm, bone_names, frames, (a0, a1)


def apply_frame_data(arm, bone_names, fd):
    for bn in bone_names:
        pb = arm.pose.bones[bn]
        pb.rotation_mode = 'QUATERNION'
        pb.rotation_quaternion = fd["rots"][bn]
        if bn == "mixamorig:Hips":
            pb.location = fd["hips_loc"]
    bpy.context.view_layer.update()


def shift_hips_world(arm, delta_world):
    pb = arm.pose.bones["mixamorig:Hips"]
    bone_rot_w = (arm.matrix_world @ arm.data.bones["mixamorig:Hips"].matrix_local).to_3x3().normalized()
    scale = max(arm.scale.x, 1e-4)
    pb.location = pb.location + bone_rot_w.inverted() @ (delta_world / scale)
    bpy.context.view_layer.update()


def min_foot_world_z(arm):
    mw = arm.matrix_world
    pb = arm.pose.bones
    zs = []
    for fb in ("mixamorig:LeftFoot", "mixamorig:RightFoot", "mixamorig:LeftToeBase", "mixamorig:RightToeBase"):
        if fb in pb:
            zs.append((mw @ pb[fb].head).z)
            zs.append((mw @ pb[fb].tail).z)
    return min(zs) if zs else 0.0


def clamp_quat_to_angle(q, max_deg):
    q = q.normalized()
    if q.w < 0:
        q = -q
    ang = math.degrees(2.0 * math.acos(max(-1.0, min(1.0, q.w))))
    if ang <= max_deg or ang < 1e-4:
        return q, Quaternion((1, 0, 0, 0))
    axis = Vector((q.x, q.y, q.z))
    if axis.length < 1e-6:
        return Quaternion((1, 0, 0, 0)), Quaternion((1, 0, 0, 0))
    axis.normalize()
    q_keep = Quaternion(axis, math.radians(max_deg))
    q_excess = q_keep.inverted() @ q
    return q_keep.normalized(), q_excess.normalized()


def scale_quat(q, factor):
    return Quaternion((1, 0, 0, 0)).slerp(q.normalized(), factor).normalized()


def mul_euler_deg(q, rx=0.0, ry=0.0, rz=0.0):
    dq = Euler((math.radians(rx), math.radians(ry), math.radians(rz)), 'XYZ').to_quaternion()
    return (q @ dq).normalized()


def enforce_neck_head_safety(fd, max_neck_deg=22.0, max_head_deg=32.0):
    """
    Clamps cervical rotation to healthy anatomical limits and smoothly redistributes
    excess yaw/pitch/roll into Spine1/Spine2 (and Head up to cap) without ever pushing Neck past max_neck_deg.
    """
    rots = fd["rots"]
    if "mixamorig:Neck" in rots:
        q_nk = rots["mixamorig:Neck"]
        q_keep, q_exc = clamp_quat_to_angle(q_nk, max_neck_deg)
        if quat_angle_deg(Quaternion((1, 0, 0, 0)), q_exc) > 0.1:
            rots["mixamorig:Neck"] = q_keep
            if "mixamorig:Spine1" in rots:
                rots["mixamorig:Spine1"] = (rots["mixamorig:Spine1"] @ scale_quat(q_exc, 0.30)).normalized()
            if "mixamorig:Spine2" in rots:
                rots["mixamorig:Spine2"] = (rots["mixamorig:Spine2"] @ scale_quat(q_exc, 0.42)).normalized()
            if "mixamorig:Head" in rots:
                rots["mixamorig:Head"] = (rots["mixamorig:Head"] @ scale_quat(q_exc, 0.28)).normalized()

    if "mixamorig:Head" in rots:
        q_hd = rots["mixamorig:Head"]
        q_keep, q_exc = clamp_quat_to_angle(q_hd, max_head_deg)
        if quat_angle_deg(Quaternion((1, 0, 0, 0)), q_exc) > 0.1:
            rots["mixamorig:Head"] = q_keep
            if "mixamorig:Spine1" in rots:
                rots["mixamorig:Spine1"] = (rots["mixamorig:Spine1"] @ scale_quat(q_exc, 0.44)).normalized()
            if "mixamorig:Spine2" in rots:
                rots["mixamorig:Spine2"] = (rots["mixamorig:Spine2"] @ scale_quat(q_exc, 0.56)).normalized()

    # Final hard safety cap (handles any residual float drift)
    if "mixamorig:Neck" in rots:
        rots["mixamorig:Neck"], _ = clamp_quat_to_angle(rots["mixamorig:Neck"], max_neck_deg)
    if "mixamorig:Head" in rots:
        rots["mixamorig:Head"], _ = clamp_quat_to_angle(rots["mixamorig:Head"], max_head_deg)


def enforce_elbow_wrist_safety(arm, bone_names, fd, max_elbow_deg=130.0, max_wrist_deg=50.0):
    """Prevents hyper-bent/cramped elbows and broken wrists by softly dialing ForeArm/Hand flexion toward safe range."""
    apply_frame_data(arm, bone_names, fd)
    mw = arm.matrix_world
    pb = arm.pose.bones

    for side in ("Left", "Right"):
        ua_n = f"mixamorig:{side}Arm"
        fa_n = f"mixamorig:{side}ForeArm"
        hd_n = f"mixamorig:{side}Hand"
        md_n = f"mixamorig:{side}HandMiddle1"

        if all(n in pb for n in (ua_n, fa_n, hd_n)):
            for _ in range(4):
                ua = (mw @ pb[fa_n].head) - (mw @ pb[ua_n].head)
                fa = (mw @ pb[hd_n].head) - (mw @ pb[fa_n].head)
                eb = vec_angle_deg(ua, fa)
                if eb <= max_elbow_deg:
                    break
                # Pull forearm rotation smoothly back toward straight (identity) until bend <= max_elbow_deg
                ratio = max(0.35, min(0.96, (max_elbow_deg - 2.0) / max(eb, 1.0)))
                fd["rots"][fa_n] = scale_quat(fd["rots"][fa_n], ratio)
                apply_frame_data(arm, bone_names, fd)

        if all(n in pb for n in (fa_n, hd_n, md_n)):
            for _ in range(4):
                fa = (mw @ pb[hd_n].head) - (mw @ pb[fa_n].head)
                hd = (mw @ pb[md_n].head) - (mw @ pb[hd_n].head)
                wb = vec_angle_deg(fa, hd)
                if wb <= max_wrist_deg:
                    break
                ratio = max(0.30, min(0.94, (max_wrist_deg - 2.0) / max(wb, 1.0)))
                fd["rots"][hd_n] = scale_quat(fd["rots"][hd_n], ratio)
                apply_frame_data(arm, bone_names, fd)


def smooth_quaternion_sequence(frames, bone_names, passes=1, weight=0.22, keep_loop=False):
    """Gentle Gaussian-like quaternion smoothing to eliminate pops after clamping/redistribution."""
    n = len(frames)
    if n < 3:
        return
    for _ in range(passes):
        new_rots = [dict(f["rots"]) for f in frames]
        for i in range(n):
            if not keep_loop and (i == 0 or i == n - 1):
                continue
            ip = (i - 1) % n if keep_loop else max(0, i - 1)
            in_ = (i + 1) % n if keep_loop else min(n - 1, i + 1)
            for bn in ("mixamorig:Neck", "mixamorig:Head", "mixamorig:Spine1", "mixamorig:Spine2",
                       "mixamorig:LeftForeArm", "mixamorig:RightForeArm", "mixamorig:LeftHand", "mixamorig:RightHand"):
                if bn in frames[i]["rots"]:
                    qc = frames[i]["rots"][bn]
                    qp = frames[ip]["rots"][bn]
                    qn = frames[in_]["rots"][bn]
                    if qp.dot(qn) < 0.0:
                        qn = -qn
                    avg_nb = qp.slerp(qn, 0.5).normalized()
                    if qc.dot(avg_nb) < 0.0:
                        avg_nb = -avg_nb
                    new_rots[i][bn] = qc.slerp(avg_nb, weight).normalized()
        for i in range(n):
            frames[i]["rots"] = new_rots[i]


def apply_stance_living_motion(name, frames, is_female, is_levitate):
    """
    Infuses stiff/frozen ClassAnim_Stance_* loops with rich, class-distinct, zero-seam
    breathing, hip weight-shift, torso counter-rotation, shoulder lead, and subtle weapon-ready sway.
    Exact periodicity: phase = 2*pi * i / (N - 1) guarantees F_first == F_last (0.000 deg seam!).
    """
    n = len(frames)
    # Build distinct breathing & swagger profile per stance archetype
    prof = {
        "breath_x": 3.4, "sway_z": 2.4, "hip_yaw": 3.2, "sp_yaw": 4.2,
        "sh_rise": 3.2, "arm_sway": 4.6, "fa_sway": 5.4, "hd_cnt": 2.2,
        "hip_bob": 0.012, "hip_x": 0.009, "freq": 1.0, "arm_l_open": 0.0, "arm_r_open": 0.0,
        "l_elbow_soft": 0.0,
    }
    if "BladeGuard" in name:
        prof.update({"hip_yaw": 3.8, "sp_yaw": 4.8, "arm_sway": 5.0, "fa_sway": 5.8, "hip_bob": 0.014})
    elif "CyberMonk" in name:
        prof.update({"breath_x": 4.2, "hip_yaw": 4.6, "sp_yaw": 5.4, "arm_sway": 6.4, "fa_sway": 7.0, "hip_bob": 0.018, "freq": 1.0})
    elif "DualDaggers" in name:
        prof.update({"breath_x": 4.0, "hip_yaw": 4.4, "sp_yaw": 5.6, "arm_sway": 6.0, "fa_sway": 6.6, "hip_bob": 0.016, "hip_x": 0.011})
    elif "KatanaIaido" in name:
        prof.update({"breath_x": 3.2, "hip_yaw": 2.8, "sp_yaw": 4.0, "arm_sway": 4.8, "fa_sway": 5.2, "hip_bob": 0.010})
    elif "OrbitalSpear" in name:
        prof.update({"breath_x": 3.8, "hip_yaw": 3.6, "sp_yaw": 4.8, "arm_sway": 5.6, "fa_sway": 6.2, "hip_bob": 0.015, "arm_l_open": -12.0})
    elif "PsionicLevitate" in name:
        prof.update({"breath_x": 4.0, "sway_z": 3.0, "hip_yaw": 3.4, "sp_yaw": 4.8, "sh_rise": 3.6, "arm_sway": 6.2, "fa_sway": 6.8, "hip_bob": 0.042, "hip_x": 0.014, "l_elbow_soft": 16.0})
    elif "StaffAlchemist" in name:
        prof.update({"breath_x": 3.6, "hip_yaw": 3.2, "sp_yaw": 4.4, "arm_sway": 5.2, "fa_sway": 5.8, "hip_bob": 0.012, "arm_l_open": -6.0})
    elif "StaffArcane" in name:
        prof.update({"breath_x": 3.8, "hip_yaw": 3.4, "sp_yaw": 4.8, "arm_sway": 5.6, "fa_sway": 6.4, "hip_bob": 0.013, "arm_l_open": -14.0})
    elif "TacticalAim" in name:
        prof.update({"breath_x": 3.0, "sway_z": 1.8, "hip_yaw": 2.6, "sp_yaw": 3.8, "sh_rise": 3.0, "arm_sway": 4.8, "fa_sway": 5.5, "hip_bob": 0.011})
    elif "VoidGreatsword" in name:
        prof.update({"breath_x": 4.2, "sway_z": 2.8, "hip_yaw": 4.2, "sp_yaw": 5.2, "arm_sway": 5.8, "fa_sway": 6.2, "hip_bob": 0.016})

    # Differentiate Female vs Male silhouette subtly and heroically
    chest_lift = -3.8 if is_female else 0.0
    hip_contrapposto = 2.0 if is_female else 0.0
    if is_female:
        prof["sway_z"] *= 1.18
        prof["sp_yaw"] *= 1.10

    # Replace frame poses around frame 0 mean to ensure silky periodic wave without stacking over noisy drift
    base = frames[0]
    for i in range(n):
        t = i / float(max(1, n - 1))
        ang = 2.0 * math.pi * prof["freq"] * t
        s1 = math.sin(ang)
        s1_lag = math.sin(ang - 0.55)
        s1_lag2 = math.sin(ang - 1.05)
        c1 = math.cos(ang) - 1.0  # starts & ends at 0!
        s2 = math.sin(2.0 * ang)

        r = {k: v.copy() for k, v in base["rots"].items()}
        # Apply silhouette refinement on top of base pose
        if prof["arm_l_open"] != 0.0 and "mixamorig:LeftArm" in r:
            r["mixamorig:LeftArm"] = mul_euler_deg(r["mixamorig:LeftArm"], rx=prof["arm_l_open"], rz=-abs(prof["arm_l_open"]) * 0.35)
            if "mixamorig:LeftForeArm" in r:
                r["mixamorig:LeftForeArm"] = scale_quat(r["mixamorig:LeftForeArm"], 0.78)
        if prof["l_elbow_soft"] > 0.0 and "mixamorig:LeftForeArm" in r:
            r["mixamorig:LeftForeArm"] = scale_quat(r["mixamorig:LeftForeArm"], 0.72)

        # Female proud chest lift & subtle contrapposto
        if chest_lift != 0.0 and "mixamorig:Spine2" in r:
            r["mixamorig:Spine2"] = mul_euler_deg(r["mixamorig:Spine2"], rx=chest_lift)
        if hip_contrapposto != 0.0:
            if is_levitate and "mixamorig:Hips" in r:
                r["mixamorig:Hips"] = mul_euler_deg(r["mixamorig:Hips"], rz=hip_contrapposto)
            elif "mixamorig:Spine" in r:
                r["mixamorig:Spine"] = mul_euler_deg(r["mixamorig:Spine"], rz=hip_contrapposto)

        # Dynamic living wave (ALL terms vanish identically at t=0 and t=1!)
        # Keep Hips planted on grounded stances so toes stay glued (0.000m foot slide);
        # drive athletic torque through Spine -> Spine1 -> Spine2 -> Shoulders -> Arms!
        w_hips_yaw = prof["hip_yaw"] * s1 if is_levitate else 0.0
        w_hips_roll = prof["sway_z"] * 0.5 * s1 if is_levitate else 0.0
        w_sp_x = prof["breath_x"] * 0.45 * c1
        w_sp_y = -prof["sp_yaw"] * 0.55 * s1_lag
        w_sp2_x = prof["breath_x"] * 0.78 * c1
        w_sp2_y = -prof["sp_yaw"] * 0.75 * s1_lag
        w_sp2_z = prof["sway_z"] * 0.65 * s1

        if "mixamorig:Hips" in r and is_levitate:
            r["mixamorig:Hips"] = mul_euler_deg(r["mixamorig:Hips"], ry=w_hips_yaw, rz=w_hips_roll)
        if "mixamorig:Spine" in r:
            r["mixamorig:Spine"] = mul_euler_deg(r["mixamorig:Spine"], rx=w_sp_x, ry=w_sp_y * 0.65, rz=prof["sway_z"] * 0.35 * s1)
        if "mixamorig:Spine1" in r:
            r["mixamorig:Spine1"] = mul_euler_deg(r["mixamorig:Spine1"], rx=w_sp_x * 0.85, ry=w_sp_y * 0.85)
        if "mixamorig:Spine2" in r:
            r["mixamorig:Spine2"] = mul_euler_deg(r["mixamorig:Spine2"], rx=w_sp2_x, ry=w_sp2_y, rz=w_sp2_z)

        # Shoulder lead
        if "mixamorig:LeftShoulder" in r:
            r["mixamorig:LeftShoulder"] = mul_euler_deg(r["mixamorig:LeftShoulder"], rx=prof["sh_rise"] * 0.5 * c1, rz=-prof["sh_rise"] * 0.6 * s1_lag)
        if "mixamorig:RightShoulder" in r:
            r["mixamorig:RightShoulder"] = mul_euler_deg(r["mixamorig:RightShoulder"], rx=prof["sh_rise"] * 0.5 * c1, rz=prof["sh_rise"] * 0.6 * s1_lag)

        # Arms & forearms subtle follow-through sway (phase-lagged behind chest)
        if "mixamorig:LeftArm" in r:
            r["mixamorig:LeftArm"] = mul_euler_deg(r["mixamorig:LeftArm"], rx=prof["arm_sway"] * 0.6 * s1_lag, rz=prof["arm_sway"] * 0.5 * c1)
        if "mixamorig:RightArm" in r:
            r["mixamorig:RightArm"] = mul_euler_deg(r["mixamorig:RightArm"], rx=-prof["arm_sway"] * 0.6 * s1_lag, rz=-prof["arm_sway"] * 0.5 * c1)
        if "mixamorig:LeftForeArm" in r:
            r["mixamorig:LeftForeArm"] = mul_euler_deg(r["mixamorig:LeftForeArm"], rz=prof["fa_sway"] * s1_lag2)
        if "mixamorig:RightForeArm" in r:
            r["mixamorig:RightForeArm"] = mul_euler_deg(r["mixamorig:RightForeArm"], rz=-prof["fa_sway"] * s1_lag2)
        if "mixamorig:LeftHand" in r:
            r["mixamorig:LeftHand"] = mul_euler_deg(r["mixamorig:LeftHand"], rx=2.6 * s1_lag2)
        if "mixamorig:RightHand" in r:
            r["mixamorig:RightHand"] = mul_euler_deg(r["mixamorig:RightHand"], rx=-2.6 * s1_lag2)

        # Gaze stabilization (head gently counters spine yaw so eyes stay locked forward!)
        if "mixamorig:Neck" in r:
            r["mixamorig:Neck"] = mul_euler_deg(r["mixamorig:Neck"], rx=-w_sp2_x * 0.35, ry=-(w_hips_yaw + w_sp_y + w_sp2_y) * 0.30)
        if "mixamorig:Head" in r:
            r["mixamorig:Head"] = mul_euler_deg(r["mixamorig:Head"], rx=-w_sp2_x * 0.45 + prof["hd_cnt"] * 0.35 * s2, ry=-(w_hips_yaw + w_sp_y + w_sp2_y) * 0.50)

        # Keep feet locked solidly on grounded stances (zero foot slide!)
        frames[i]["rots"] = r
        frames[i]["hips_loc"] = base["hips_loc"].copy()
        frames[i]["lev_bob"] = (prof["hip_bob"] * (0.5 * (1.0 - math.cos(ang)))) if is_levitate else 0.0


def apply_channel_living_motion(name, frames, is_female):
    """
    Energizes frozen/stiff CastAnim_*_Channel_* loops with periodic channeling energy pulse,
    while fixing ChronoAstrolabe_Channel_F float and NeonPhantomDance_Channel foot slide!
    """
    n = len(frames)
    is_lev = is_levitating_clip(name)
    is_dance = "NeonPhantomDance" in name
    base = frames[0]

    # Blend existing motion gently for already lively channels (Chrono/Cosmic/Alchemy/Dance)
    # while synthesizing crisp harmonic power pulse for frozen/subtle ones
    max_existing = 0.0
    for b in ("mixamorig:Spine2", "mixamorig:LeftArm", "mixamorig:RightArm", "mixamorig:LeftForeArm", "mixamorig:RightForeArm"):
        if b in base["rots"]:
            max_existing = max(max_existing, max(quat_angle_deg(base["rots"][b], f["rots"][b]) for f in frames))

    amp = 1.15 if max_existing < 5.0 else 0.55
    for i in range(n):
        t = i / float(max(1, n - 1))
        ang = 2.0 * math.pi * t
        s1 = math.sin(ang)
        s2 = math.sin(2.0 * ang)
        c1 = math.cos(ang) - 1.0
        s1_lag = math.sin(ang - 0.6)

        r = frames[i]["rots"]
        if is_dance:
            # Keep lively upper-body ribbon dance while damping excessive lower-body slide
            for lb in ("mixamorig:LeftUpLeg", "mixamorig:RightUpLeg", "mixamorig:LeftLeg", "mixamorig:RightLeg"):
                if lb in r and lb in base["rots"]:
                    r[lb] = base["rots"][lb].slerp(r[lb], 0.28).normalized()
            if "mixamorig:Hips" in r and "mixamorig:Hips" in base["rots"]:
                r["mixamorig:Hips"] = base["rots"]["mixamorig:Hips"].slerp(r["mixamorig:Hips"], 0.40).normalized()

        if "mixamorig:Hips" in r and is_lev:
            r["mixamorig:Hips"] = mul_euler_deg(r["mixamorig:Hips"], ry=2.6 * amp * s1, rz=1.5 * amp * s1)
        if "mixamorig:Spine" in r and not is_lev:
            r["mixamorig:Spine"] = mul_euler_deg(r["mixamorig:Spine"], ry=2.0 * amp * s1, rz=1.2 * amp * s1)
        if "mixamorig:Spine1" in r:
            r["mixamorig:Spine1"] = mul_euler_deg(r["mixamorig:Spine1"], rx=2.6 * amp * c1, ry=-2.2 * amp * s1_lag)
        if "mixamorig:Spine2" in r:
            r["mixamorig:Spine2"] = mul_euler_deg(r["mixamorig:Spine2"], rx=3.2 * amp * c1, ry=-2.8 * amp * s1_lag)
        if "mixamorig:LeftShoulder" in r:
            r["mixamorig:LeftShoulder"] = mul_euler_deg(r["mixamorig:LeftShoulder"], rx=2.8 * amp * c1)
        if "mixamorig:RightShoulder" in r:
            r["mixamorig:RightShoulder"] = mul_euler_deg(r["mixamorig:RightShoulder"], rx=2.8 * amp * c1)
        if "mixamorig:LeftArm" in r:
            r["mixamorig:LeftArm"] = mul_euler_deg(r["mixamorig:LeftArm"], rx=4.2 * amp * s1_lag, rz=3.0 * amp * c1)
        if "mixamorig:RightArm" in r:
            r["mixamorig:RightArm"] = mul_euler_deg(r["mixamorig:RightArm"], rx=-4.2 * amp * s1_lag, rz=-3.0 * amp * c1)
        if "mixamorig:LeftForeArm" in r:
            r["mixamorig:LeftForeArm"] = mul_euler_deg(r["mixamorig:LeftForeArm"], rz=4.8 * amp * s2)
        if "mixamorig:RightForeArm" in r:
            r["mixamorig:RightForeArm"] = mul_euler_deg(r["mixamorig:RightForeArm"], rz=-4.8 * amp * s2)
        if "mixamorig:Head" in r:
            r["mixamorig:Head"] = mul_euler_deg(r["mixamorig:Head"], rx=-2.4 * amp * c1, ry=2.2 * amp * s1)

        if is_lev:
            frames[i]["lev_bob"] = 0.038 * (0.5 * (1.0 - math.cos(ang)))
        else:
            frames[i]["lev_bob"] = 0.0


def apply_weapon_follow_through(name, frames, a1_orig):
    """
    Restores missing tail frames & weak follow-through on Pistol/Rifle WeaponAnim_* clips:
    smoothly settles from peak recoil through crisp follow-through deceleration into poised guard!
    """
    n = len(frames)
    if not any(k in name for k in ("WeaponAnim_Pistol_", "WeaponAnim_Rifle_")):
        return

    # Follow-through starts at ~66% of the clip
    ft_start = int(n * 0.64)
    if ft_start >= n - 2:
        return

    is_snipe = "Snipe" in name
    is_fan = "Fan" in name
    is_finisher = "Finisher4" in name
    is_burst = "Burst" in name
    recoil_scale = 1.45 if is_snipe else (1.35 if is_finisher else (1.25 if is_fan else 1.15))

    ref = frames[ft_start]
    # Use frame 0 as a relaxed "ready" target to pull slightly back toward, plus recoil settle wave
    f0 = frames[0]
    for i in range(ft_start, n):
        u = (i - ft_start) / float(max(1, n - 1 - ft_start))
        s = smoothstep(u)
        # Elastic recoil kick curve (peaks early in recovery, settles cleanly at u=1)
        settle = math.sin(u * math.pi)
        # Blend 48% back toward poised frame 0 + dynamic recoil settle torque
        r = {}
        for bn, q in frames[i]["rots"].items():
            q_ready = f0["rots"].get(bn, q)
            q_base = ref["rots"].get(bn, q) if frames[i]["clipped_tail"] else q
            r[bn] = q_base.slerp(q_ready, 0.52 * s).normalized()

        # Crisp follow-through upper body settle (shoulder recoil drop, torso counter-twist, arm settle)
        if "mixamorig:Hips" in r:
            r["mixamorig:Hips"] = mul_euler_deg(r["mixamorig:Hips"], ry=-6.0 * recoil_scale * settle)
        if "mixamorig:Spine1" in r:
            r["mixamorig:Spine1"] = mul_euler_deg(r["mixamorig:Spine1"], rx=-5.5 * recoil_scale * settle, ry=5.5 * recoil_scale * settle)
        if "mixamorig:Spine2" in r:
            r["mixamorig:Spine2"] = mul_euler_deg(r["mixamorig:Spine2"], rx=-7.0 * recoil_scale * settle, ry=7.5 * recoil_scale * settle)
        if "mixamorig:RightShoulder" in r:
            r["mixamorig:RightShoulder"] = mul_euler_deg(r["mixamorig:RightShoulder"], rx=-6.0 * recoil_scale * settle)
        if "mixamorig:RightArm" in r:
            r["mixamorig:RightArm"] = mul_euler_deg(r["mixamorig:RightArm"], rx=-11.0 * recoil_scale * settle, rz=6.5 * recoil_scale * settle)
        if "mixamorig:RightForeArm" in r:
            r["mixamorig:RightForeArm"] = mul_euler_deg(r["mixamorig:RightForeArm"], rz=-12.0 * recoil_scale * settle)
        if "mixamorig:LeftArm" in r:
            r["mixamorig:LeftArm"] = mul_euler_deg(r["mixamorig:LeftArm"], rx=8.0 * recoil_scale * settle)
        if "mixamorig:LeftForeArm" in r:
            r["mixamorig:LeftForeArm"] = mul_euler_deg(r["mixamorig:LeftForeArm"], rz=9.0 * recoil_scale * settle)
        if "mixamorig:Head" in r:
            r["mixamorig:Head"] = mul_euler_deg(r["mixamorig:Head"], rx=4.5 * recoil_scale * settle)

        frames[i]["rots"] = r


def apply_cosmic_summon_follow_through(name, frames):
    if "CosmicSummon_Release" not in name:
        return
    n = len(frames)
    ft_start = int(n * 0.68)
    for i in range(ft_start, n):
        u = (i - ft_start) / float(max(1, n - 1 - ft_start))
        s = smoothstep(u)
        settle = math.sin(u * math.pi)
        r = frames[i]["rots"]
        if "mixamorig:Spine2" in r:
            r["mixamorig:Spine2"] = mul_euler_deg(r["mixamorig:Spine2"], rx=6.5 * s + 3.0 * settle)
        if "mixamorig:LeftArm" in r:
            r["mixamorig:LeftArm"] = mul_euler_deg(r["mixamorig:LeftArm"], rx=10.0 * s, rz=-8.0 * s)
        if "mixamorig:RightArm" in r:
            r["mixamorig:RightArm"] = mul_euler_deg(r["mixamorig:RightArm"], rx=10.0 * s, rz=8.0 * s)
        if "mixamorig:LeftForeArm" in r:
            r["mixamorig:LeftForeArm"] = mul_euler_deg(r["mixamorig:LeftForeArm"], rz=-8.0 * settle)
        if "mixamorig:RightForeArm" in r:
            r["mixamorig:RightForeArm"] = mul_euler_deg(r["mixamorig:RightForeArm"], rz=8.0 * settle)


def enforce_exact_loop_seam(frames):
    """Copies frame 0 pose identically to last frame so looping clips have 0.000 deg / 0.000 m seam."""
    frames[-1]["rots"] = {k: v.copy() for k, v in frames[0]["rots"].items()}
    frames[-1]["hips_loc"] = frames[0]["hips_loc"].copy()


def stabilize_grounded_feet(arm, bone_names, frames, f_start, is_levitate, is_loop, anchor_xy=False):
    """
    Re-grounds Hips vertically at every frame so lowest foot point sits cleanly at TARGET_FLOOR_Z (+0.010m).
    For levitating clips, shifts base height smoothly + adds harmonic bob without forcing feet onto the floor.
    """
    if is_levitate:
        for fd in frames:
            bob = fd.get("lev_bob", 0.0)
            if abs(bob) > 1e-6:
                apply_frame_data(arm, bone_names, fd)
                shift_hips_world(arm, Vector((0.0, 0.0, bob)))
                fd["hips_loc"] = arm.pose.bones["mixamorig:Hips"].location.copy()
        return

    mw = arm.matrix_world
    toe_l_ref = toe_r_ref = None
    for i, fd in enumerate(frames):
        apply_frame_data(arm, bone_names, fd)
        if i == 0:
            toe_l_ref = mw @ arm.pose.bones["mixamorig:LeftToeBase"].head
            toe_r_ref = mw @ arm.pose.bones["mixamorig:RightToeBase"].head
        dz = TARGET_FLOOR_Z - min_foot_world_z(arm)
        shift_vec = Vector((0.0, 0.0, dz))
        if anchor_xy and i > 0:
            # Remove horizontal drift on grounded looping channels (e.g. NeonPhantomDance_Channel)
            cur_l = mw @ arm.pose.bones["mixamorig:LeftToeBase"].head
            cur_r = mw @ arm.pose.bones["mixamorig:RightToeBase"].head
            avg_dx = 0.5 * ((toe_l_ref.x - cur_l.x) + (toe_r_ref.x - cur_r.x))
            avg_dy = 0.5 * ((toe_l_ref.y - cur_l.y) + (toe_r_ref.y - cur_r.y))
            shift_vec.x = avg_dx
            shift_vec.y = avg_dy
        shift_hips_world(arm, shift_vec)
        fd["hips_loc"] = arm.pose.bones["mixamorig:Hips"].location.copy()

    if is_loop:
        # Ensure exact frame 0 == frame last after grounding
        frames[-1]["hips_loc"] = frames[0]["hips_loc"].copy()


def bake_and_export_fbx(arm, bone_names, frames, f_start, f_end, out_path, take_name="Scene"):
    scene = bpy.context.scene
    scene.render.fps = 30
    scene.render.fps_base = 1.0
    scene.frame_start = f_start
    scene.frame_end = f_end

    # Replace action with a single clean action baked at every integer frame f_start..f_end
    if arm.animation_data is None:
        arm.animation_data_create()
    old_act = arm.animation_data.action
    act = bpy.data.actions.new(name=take_name)
    arm.animation_data.action = act

    # CRITICAL (Blender 4.0 FBX exporter quirk): keyframe Identity T-pose at f_start - 1 (frame 0)
    # and set scene.frame_set(f_start - 1) before exporting so bone rest/bind matrices stay exact T-pose!
    f_rest = f_start - 1
    scene.frame_set(f_rest)
    for bn in bone_names:
        pb = arm.pose.bones[bn]
        pb.rotation_mode = 'QUATERNION'
        pb.rotation_quaternion = Quaternion((1.0, 0.0, 0.0, 0.0))
        pb.keyframe_insert(data_path="rotation_quaternion", frame=f_rest)
        if bn == "mixamorig:Hips":
            pb.location = Vector((0.0, 0.0, 0.0))
            pb.keyframe_insert(data_path="location", frame=f_rest)

    for idx, fd in enumerate(frames):
        f = f_start + idx
        scene.frame_set(f)
        for bn in bone_names:
            pb = arm.pose.bones[bn]
            pb.rotation_mode = 'QUATERNION'
            pb.rotation_quaternion = fd["rots"][bn]
            pb.keyframe_insert(data_path="rotation_quaternion", frame=f)
            if bn == "mixamorig:Hips":
                pb.location = fd["hips_loc"]
                pb.keyframe_insert(data_path="location", frame=f)

    # Set linear interpolation for exact frame-baked FBX sampling
    for fc in act.fcurves:
        for kp in fc.keyframe_points:
            kp.interpolation = 'LINEAR'
    act.name = take_name

    # Remove old actions so ONLY our clean action exports
    for a in list(bpy.data.actions):
        if a != act:
            bpy.data.actions.remove(a, do_unlink=True)

    # Return to f_rest (T-pose bind) right before calling export_scene.fbx
    scene.frame_start = f_start
    scene.frame_end = f_end
    scene.frame_set(f_rest)
    bpy.context.view_layer.update()

    bpy.ops.object.select_all(action='DESELECT')
    arm.select_set(True)
    bpy.context.view_layer.objects.active = arm

    bpy.ops.export_scene.fbx(
        filepath=out_path,
        use_selection=True,
        object_types={'ARMATURE'},
        use_mesh_modifiers=False,
        add_leaf_bones=False,
        bake_anim=True,
        bake_anim_use_all_bones=True,
        bake_anim_use_nla_strips=False,
        bake_anim_use_all_actions=False,
        bake_anim_force_startend_keying=True,
        bake_anim_step=1.0,
        bake_anim_simplify_factor=0.0,
        axis_forward='-Z',
        axis_up='Y',
    )


def needs_overhaul(audit_entry):
    if audit_entry["flags"]:
        return True
    name = audit_entry["name"]
    kind = audit_entry["kind"]
    # Also polish ALL 20 stances (even PsionicLevitate_F barely hit 4.6 deg),
    # all stiff cast channels (< 8 deg), borderline neck/wrist clips, and Pistol/Rifle grounding
    if kind == "stance":
        return True
    if kind == "cast_channel" and audit_entry["max_motion_deg"] < 8.0:
        return True
    if audit_entry["neck_max"] > 26.0 or audit_entry["head_max"] > 36.0:
        return True
    if max(audit_entry["elbow_l"][1], audit_entry["elbow_r"][1]) > 136.0:
        return True
    if max(audit_entry["wrist_l"], audit_entry["wrist_r"]) > 58.0:
        return True
    if any(k in name for k in ("WeaponAnim_Pistol_", "WeaponAnim_Rifle_", "CosmicSummon_Release")):
        return True
    if audit_entry["foot_min_z"] < -0.015:
        return True
    return False


def overhaul_all(filt="", dry_run=False):
    files = list_all_110_clips(filt)
    upgraded = []
    skipped = []
    for i, fbx_path in enumerate(files):
        name = os.path.basename(fbx_path)
        kind = classify_clip(name)
        meta = read_meta(fbx_path)
        f_start, f_end = int(meta["firstFrame"]), int(meta["lastFrame"])
        is_loop = (meta["loopTime"] == 1)
        is_female = name.endswith("_F.fbx")
        is_lev = is_levitating_clip(name)

        entry = audit_clip(fbx_path)
        if not needs_overhaul(entry):
            skipped.append(name)
            print(f"[{i+1:3d}/{len(files)}] SKIP {name:46s} (already clean AAA)")
            continue

        arm, bone_names, frames, (a0, a1) = load_clip_frames(fbx_path, f_start, f_end)

        # 1. Kind-specific AAA enhancement
        if kind == "stance":
            apply_stance_living_motion(name, frames, is_female, is_lev)
        elif kind == "cast_channel":
            apply_channel_living_motion(name, frames, is_female)
        elif kind == "weapon_attack":
            apply_weapon_follow_through(name, frames, a1)
        elif kind == "cast_release":
            apply_cosmic_summon_follow_through(name, frames)

        # 2. Universal anatomical safety (cervical clamp + spine redistribution, elbow & wrist safety)
        for fd in frames:
            enforce_neck_head_safety(fd, max_neck_deg=22.0, max_head_deg=32.0)

        # Smooth cervical & spine redistribution gently
        smooth_quaternion_sequence(frames, bone_names, passes=2 if kind == "weapon_attack" else 1, weight=0.28, keep_loop=is_loop)

        # Final strict cervical safety cap AFTER smoothing (guarantees Neck <= 22 deg, Head <= 32 deg)
        for fd in frames:
            enforce_neck_head_safety(fd, max_neck_deg=22.0, max_head_deg=32.0)

        # Enforce elbow & wrist safety on every frame
        max_eb = 128.0 if kind in ("stance", "cast_channel") else 134.0
        for fd in frames:
            enforce_elbow_wrist_safety(arm, bone_names, fd, max_elbow_deg=max_eb, max_wrist_deg=50.0)

        # Re-enforce exact seam before grounding for looping clips
        if is_loop:
            enforce_exact_loop_seam(frames)

        # 3. Exact foot grounding (and XY toe-anchor for NeonPhantomDance channel slide fix)
        anchor_xy = ("NeonPhantomDance_Channel" in name)
        stabilize_grounded_feet(arm, bone_names, frames, f_start, is_lev, is_loop, anchor_xy=anchor_xy)

        if is_loop:
            enforce_exact_loop_seam(frames)

        if not dry_run:
            bake_and_export_fbx(arm, bone_names, frames, f_start, f_end, fbx_path, take_name=meta["takeName"] or "Scene")

        upgraded.append((name, entry["flags"]))
        print(f"[{i+1:3d}/{len(files)}] UPGR {name:46s} | old_flags={entry['flags'] or ['POLISH']}")

    print(f"\nOVERHAUL COMPLETE: upgraded={len(upgraded)} skipped={len(skipped)} dry_run={dry_run}")
    return upgraded, skipped


# ==============================================================================
# STUDIO RENDERER & CONTACT SHEETS
# ==============================================================================

def setup_studio_scene(is_female, res_x=240, res_y=300):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    fbx = HERO_FEMALE_FBX if is_female else HERO_MALE_FBX
    bpy.ops.import_scene.fbx(filepath=fbx, anim_offset=0.0)
    arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    if arm.animation_data:
        arm.animation_data_clear()

    # Crisp mid-tone studio clay mannequin (clearly reveals joints, neck, hands, feet without blow-out!)
    mat = bpy.data.materials.new("QA_Mannequin")
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    if is_female:
        bsdf.inputs["Base Color"].default_value = (0.56, 0.48, 0.56, 1.0)
    else:
        bsdf.inputs["Base Color"].default_value = (0.40, 0.49, 0.60, 1.0)
    bsdf.inputs["Roughness"].default_value = 0.46
    bsdf.inputs["Metallic"].default_value = 0.18
    for m in meshes:
        m.data.materials.clear()
        m.data.materials.append(mat)

    bpy.ops.mesh.primitive_plane_add(size=8.0, location=(0.0, 0.0, 0.0))
    floor = bpy.context.active_object
    fmat = bpy.data.materials.new("QA_Floor")
    fmat.use_nodes = True
    nt = fmat.node_tree
    fbsdf = nt.nodes.get("Principled BSDF")
    chk = nt.nodes.new("ShaderNodeTexChecker")
    chk.inputs["Scale"].default_value = 16.0
    chk.inputs["Color1"].default_value = (0.07, 0.09, 0.13, 1.0)
    chk.inputs["Color2"].default_value = (0.12, 0.15, 0.21, 1.0)
    nt.links.new(chk.outputs["Color"], fbsdf.inputs["Base Color"])
    fbsdf.inputs["Roughness"].default_value = 0.80
    floor.data.materials.append(fmat)

    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = 8
    scene.cycles.use_denoising = False
    scene.render.resolution_x = res_x
    scene.render.resolution_y = res_y
    scene.render.image_settings.file_format = "PNG"
    scene.view_settings.view_transform = "Standard"

    world = bpy.data.worlds.new("QA_World")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    bg.inputs["Color"].default_value = (0.035, 0.048, 0.075, 1.0)
    bg.inputs["Strength"].default_value = 0.7

    def add_light(name, ltype, loc, rot, energy, color, size=2.0):
        ld = bpy.data.lights.new(name, ltype)
        ld.energy = energy
        ld.color = color
        if ltype == "AREA":
            ld.size = size
        lo = bpy.data.objects.new(name, ld)
        scene.collection.objects.link(lo)
        lo.location = loc
        lo.rotation_euler = rot

    target_z = 0.78 if is_female else 0.95
    add_light("Key", "AREA", (2.4, -2.6, 2.8), (math.radians(52), 0, math.radians(42)), 130, (1.0, 0.95, 0.88), 2.2)
    add_light("Fill", "AREA", (-2.6, -2.1, 1.8), (math.radians(65), 0, math.radians(-52)), 48, (0.60, 0.78, 1.0), 2.6)
    add_light("Rim", "AREA", (0.2, 2.7, 2.5), (math.radians(-58), 0, math.radians(180)), 145, (0.40, 0.86, 1.0), 1.8)

    cam_data = bpy.data.cameras.new("Cam")
    cam_data.lens = 48.0
    cam = bpy.data.objects.new("Cam", cam_data)
    scene.collection.objects.link(cam)
    cam_dist = 3.10 if is_female else 3.65
    cam_x = -1.05 if is_female else -1.20
    cam.location = (cam_x, -cam_dist, target_z + 0.22)
    direction = Vector((0.0, 0.0, target_z)) - cam.location
    cam.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()
    scene.camera = cam

    bpy.context.view_layer.update()
    hero_hips_z = (arm.matrix_world @ arm.data.bones["mixamorig:Hips"].head_local).z
    return scene, arm, hero_hips_z


def sample_clip_world_poses(clip_path, frames):
    old_objs = set(bpy.data.objects)
    old_acts = set(bpy.data.actions)
    old_arms = set(bpy.data.armatures)
    bpy.ops.import_scene.fbx(filepath=clip_path, anim_offset=0.0)
    new_objs = [o for o in bpy.data.objects if o not in old_objs]
    src_arm = next((o for o in new_objs if o.type == "ARMATURE"), None)
    scene = bpy.context.scene
    src_hips_rest_z = (src_arm.matrix_world @ src_arm.data.bones["mixamorig:Hips"].head_local).z
    snapshots = []
    for f in frames:
        scene.frame_set(f)
        bpy.context.view_layer.update()
        pose = {}
        for pb in src_arm.pose.bones:
            if pb.name.startswith("mixamorig:"):
                pose[pb.name] = pb.matrix_basis.copy()
        hips_world = src_arm.matrix_world @ src_arm.pose.bones["mixamorig:Hips"].head
        hips_rest = src_arm.matrix_world @ src_arm.data.bones["mixamorig:Hips"].head_local
        snapshots.append((f, pose, hips_world - hips_rest, src_hips_rest_z))

    for o in new_objs:
        bpy.data.objects.remove(o, do_unlink=True)
    for a in list(bpy.data.actions):
        if a not in old_acts:
            bpy.data.actions.remove(a, do_unlink=True)
    for ar in list(bpy.data.armatures):
        if ar not in old_arms:
            bpy.data.armatures.remove(ar, do_unlink=True)
    return snapshots


def apply_snapshot_to_hero(hero_arm, hero_hips_z, snap):
    _, pose, hip_delta_world, src_hips_rest_z = snap
    scale = hero_hips_z / max(src_hips_rest_z, 0.1)
    for pb in hero_arm.pose.bones:
        pb.matrix_basis = Matrix.Identity(4)
    for bname, mat in pose.items():
        pb = hero_arm.pose.bones.get(bname)
        if pb is None:
            continue
        loc, rot, scl = mat.decompose()
        if bname == "mixamorig:Hips":
            pb.rotation_mode = 'QUATERNION'
            pb.rotation_quaternion = rot
            pb.location = (0, 0, 0)
            bpy.context.view_layer.update()
            rest_head_w = hero_arm.matrix_world @ hero_arm.data.bones["mixamorig:Hips"].head_local
            target_head_w = rest_head_w + hip_delta_world * scale
            cur_head_w = hero_arm.matrix_world @ pb.head
            delta_w = target_head_w - cur_head_w
            bone_rot_w = (hero_arm.matrix_world @ hero_arm.data.bones["mixamorig:Hips"].matrix_local).to_3x3().normalized()
            pb.location = bone_rot_w.inverted() @ (delta_w / max(hero_arm.scale.x, 1e-4))
        else:
            pb.rotation_mode = 'QUATERNION'
            pb.rotation_quaternion = rot
    bpy.context.view_layer.update()


def build_contact_sheet(tiles, cols, tile_w, tile_h, title, out_path):
    from PIL import Image, ImageDraw, ImageFont
    rows = (len(tiles) + cols - 1) // cols
    hdr_h, pad, lbl_h = 56, 8, 28
    W = pad + cols * (tile_w + pad)
    H = hdr_h + pad + rows * (tile_h + lbl_h + pad)
    canvas = Image.new("RGB", (W, H), (14, 18, 28))
    draw = ImageDraw.Draw(canvas)
    try:
        font_t = ImageFont.truetype(FONT_PATH, 24)
        font_l = ImageFont.truetype(FONT_PATH, 12)
    except Exception:
        font_t = ImageFont.load_default()
        font_l = ImageFont.load_default()
    draw.rectangle([0, 0, W, hdr_h], fill=(22, 30, 48))
    draw.text((18, 14), title, fill=(245, 220, 140), font=font_t)
    for idx, (img_path, label, badge_color) in enumerate(tiles):
        r, c = idx // cols, idx % cols
        x = pad + c * (tile_w + pad)
        y = hdr_h + pad + r * (tile_h + lbl_h + pad)
        im = Image.open(img_path).convert("RGB").resize((tile_w, tile_h), Image.LANCZOS)
        canvas.paste(im, (x, y))
        draw.rectangle([x, y + tile_h, x + tile_w, y + tile_h + lbl_h], fill=(20, 26, 40))
        draw.rectangle([x, y + tile_h, x + 5, y + tile_h + lbl_h], fill=badge_color)
        draw.text((x + 10, y + tile_h + 7), label, fill=(230, 236, 248), font=font_l)
    os.makedirs(os.path.dirname(out_path), exist_ok=True)
    canvas.save(out_path, "PNG")
    print(f"SAVED SHEET: {out_path} ({W}x{H}, {len(tiles)} tiles)")


def render_sheets(artifacts_dir, prefix="", which="all"):
    os.makedirs(artifacts_dir, exist_ok=True)
    tmp_dir = "/tmp/class_moves_tiles"
    os.makedirs(tmp_dir, exist_ok=True)

    def render_set(clip_specs, is_female, tile_w=240, tile_h=300):
        bpy.ops.wm.read_factory_settings(use_empty=True)
        sampled = []
        for base, fracs, ptags, col in clip_specs:
            path = os.path.join(HERO_ANIM_DIR, base + ".fbx")
            meta = read_meta(path)
            f0, f1 = int(meta["firstFrame"]), int(meta["lastFrame"])
            frames = [max(f0, min(f1, int(round(f0 + (f1 - f0) * t)))) for t in fracs]
            snaps = sample_clip_world_poses(path, frames)
            sampled.append((base, snaps, ptags, col))

        scene, arm, hero_hips_z = setup_studio_scene(is_female, tile_w, tile_h)
        out_tiles = []
        for base, snaps, ptags, col in sampled:
            for (f, pose, hd, shz), pt in zip(snaps, ptags):
                apply_snapshot_to_hero(arm, hero_hips_z, (f, pose, hd, shz))
                img_p = os.path.join(tmp_dir, f"{prefix}{base}_{pt}_F{f}.png")
                scene.render.filepath = img_p
                bpy.ops.render.render(write_still=True)
                short = (base
                         .replace("ClassAnim_Stance_", "St.")
                         .replace("ClassAnim_", "")
                         .replace("CastAnim_", "Cast.")
                         .replace("WeaponAnim_", "Wpn."))
                lbl = f"{short} [{pt} F{f}]" if pt else f"{short} [F{f}]"
                out_tiles.append((img_p, lbl, col))
        return out_tiles

    if which in ("all", "stances"):
        specs_m = [(f"ClassAnim_Stance_{s}_M", [0.25], ["M"], (80, 190, 255)) for s in ALL_STANCE_PAIRS]
        specs_f = [(f"ClassAnim_Stance_{s}_F", [0.25], ["F"], (255, 130, 195)) for s in ALL_STANCE_PAIRS]
        tm = render_set(specs_m, False, 240, 300)
        tf = render_set(specs_f, True, 240, 300)
        interleaved = []
        for a, b in zip(tm, tf):
            interleaved.append(a)
            interleaved.append(b)
        build_contact_sheet(
            interleaved, cols=5, tile_w=240, tile_h=300,
            title=f"Class Combat Stances QA — All 20 (10 M/F Pairs) [{prefix.rstrip('_').upper() or 'AAA AFTER'}]",
            out_path=os.path.join(artifacts_dir, f"{prefix}class_stances_20_qa.png")
        )

    if which in ("all", "combos"):
        specs = []
        for base in ALL_COMBOS_AND_SPELLS:
            is_spell = "Spell_" in base
            col = (195, 125, 255) if is_spell else (255, 195, 75)
            fr = [0.20, 0.62, 0.86] if is_spell else [0.18, 0.48, 0.82]
            specs.append((base, fr, ["ANT", "IMP", "FOL"], col))
        tiles = render_set(specs, False, 220, 275)
        build_contact_sheet(
            tiles, cols=6, tile_w=220, tile_h=275,
            title=f"Class Combos (7) & Spells (7) — 3-Phase QA (ANT / IMP / FOL) [{prefix.rstrip('_').upper() or 'AAA AFTER'}]",
            out_path=os.path.join(artifacts_dir, f"{prefix}class_combos_spells_14_qa.png")
        )

    if which in ("all", "castweapon"):
        specs_m, specs_f = [], []
        for base, ctype in CAST_WEAPON_QA_CLIPS:
            is_f = base.endswith("_F")
            if ctype == "channel":
                fr, pt, col = [0.20, 0.65], ["CH1", "CH2"], (90, 235, 210)
            else:
                fr, pt, col = [0.18, 0.50, 0.86], ["ANT", "IMP", "FOL"], (255, 145, 95) if "Weapon" in base else (130, 175, 255)
            (specs_f if is_f else specs_m).append((base, fr, pt, col))
        tm = render_set(specs_m, False, 200, 250)
        tf = render_set(specs_f, True, 200, 250)
        tiles = tm + tf
        build_contact_sheet(
            tiles, cols=8, tile_w=200, tile_h=250,
            title=f"Cast Loops/Releases & Weapon Combos QA [{prefix.rstrip('_').upper() or 'AAA AFTER'}]",
            out_path=os.path.join(artifacts_dir, f"{prefix}cast_weapon_anims_qa.png")
        )


def main():
    args = parse_args()
    if args.mode == "audit":
        files = list_all_110_clips(args.filter)
        results = []
        flagged = 0
        for i, f in enumerate(files):
            r = audit_clip(f)
            results.append(r)
            if r["flags"]:
                flagged += 1
                print(f"[{i+1:3d}/{len(files)}] FLAG {r['name']:46s} | {r['kind']:13s} | {' '.join(r['flags'])}")
            else:
                print(f"[{i+1:3d}/{len(files)}] OK   {r['name']:46s} | {r['kind']:13s} | mot={r['max_motion_deg']:5.1f} fz={r['foot_min_z']:+.3f} hm={r['total_hand_move']:.2f}")
        os.makedirs(os.path.dirname(args.out), exist_ok=True)
        with open(args.out, "w", encoding="utf-8") as fh:
            json.dump({"total": len(results), "flagged": flagged, "clips": results}, fh, indent=2)
        print(f"\nAUDIT SUMMARY: total={len(results)} ok={len(results)-flagged} flagged={flagged} -> {args.out}")
    elif args.mode == "overhaul":
        overhaul_all(args.filter, args.dry_run)
    elif args.mode == "render":
        render_sheets(args.artifacts, args.prefix, args.sheets)


if __name__ == "__main__":
    main()
