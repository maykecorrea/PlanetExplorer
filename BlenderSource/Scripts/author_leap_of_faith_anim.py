"""
Authoring script for PlanetExplorer Assassin's Creed Leap of Faith animation FBXs (Blender 4.0.2).

Uses canonical Mixamo_TPose_Avatar.fbx + arcana_pipeline.idle_core IK rig so every bone stays
100% valid for Unity Humanoid CopyFromOtherAvatar retargeting (65 bones, zero candy-wrapper twist,
zero gimbal lock via pure quaternion world-axis pitch composition).

Beats (73 frames @ 30fps = 2.433s, frame-0 T-pose excluded or firstFrame: 1):
  - u = 0.00..0.16 (f 1..12) : Poised edge crouch -> explosive push-off extension
  - u = 0.16..0.55 (f13..40) : Iconic Assassin's Creed Eagle-Arch swan dive (chest proud, head up, arms wide)
  - u = 0.55..0.72 (f41..52) : Tight forward tuck somersault flip (+108° -> +295°)
  - u = 0.72..0.88 (f53..64) : Diagonal shoulder parkour sand roll -> superhero tripod landing crouch
  - u = 0.88..1.00 (f65..73) : Smooth heroic rise to upright relaxed stand

Exports:
  - Game/Assets/Resources/Animations/Hero/LeapOfFaith_Dive_M.fbx (+ unique GUID .fbx.meta)
  - Game/Assets/Resources/Animations/Hero/LeapOfFaith_Dive_F.fbx (+ unique GUID .fbx.meta)
  - Multi-angle QA contact sheet (Avatar_M02 + Avatar_F04 side, 3/4, front eagle-arch views)
"""
import hashlib
import math
import os
import sys
import bpy
from mathutils import Vector, Quaternion, Matrix

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
if SCRIPT_DIR not in sys.path:
    sys.path.insert(0, SCRIPT_DIR)

from arcana_pipeline.idle_core import (
    FPS, FRAME_TPOSE, W_F, W_B, W_L, W_R, W_U, W_D,
    ArmSpec, FingerSpec, PoseSpec, RigContext,
    rot_axis_deg,
)

REPO_ROOT = os.path.abspath(os.path.join(SCRIPT_DIR, "..", ".."))
OUT_DIR = os.path.join(REPO_ROOT, "Game/Assets/Resources/Animations/Hero")
TPOSE_FBX = os.path.join(OUT_DIR, "Mixamo_TPose_Avatar.fbx")
META_TEMPLATE = os.path.join(OUT_DIR, "WeaponAnim_DualPistol_Cross_M.fbx.meta")
AVATAR_M = os.path.join(REPO_ROOT, "Game/Assets/Resources/Models/Characters/Avatars/Avatar_M02.fbx")
AVATAR_F = os.path.join(REPO_ROOT, "Game/Assets/Resources/Models/Characters/Avatars/Avatar_F04.fbx")
QA_DIR = "/home/antigravity/.gemini/jetski/brain/v1/default/jetski_remote_agents_3p_devbox/983b108c-e908-451b-a069-fa2ba65ec636/scratch/leap_of_faith_qa"
os.makedirs(QA_DIR, exist_ok=True)

TOTAL_FRAMES = 73  # 73 frames (f=1..73) = 2.433s @ 30fps

FINGERS_WIDE = FingerSpec(curl_index=4, curl_mid=5, curl_ring=8, curl_pinky=12, thumb_curl=6, spread=12.0)
FINGERS_RELAXED = FingerSpec(curl_index=24, curl_mid=30, curl_ring=36, curl_pinky=42, thumb_curl=20, spread=2.5)
FINGERS_TUCK = FingerSpec(curl_index=95, curl_mid=115, curl_ring=125, curl_pinky=130, thumb_curl=55, spread=0.0)


def clamp01(x: float) -> float:
    return max(0.0, min(1.0, float(x)))


def lerp(a: float, b: float, t: float) -> float:
    return a + (b - a) * t


def vlerp(a: Vector, b: Vector, t: float) -> Vector:
    return a.lerp(b, t)


def smoothstep(e0: float, e1: float, x: float) -> float:
    t = clamp01((x - e0) / max(1e-6, e1 - e0))
    return t * t * (3.0 - 2.0 * t)


def smootherstep(e0: float, e1: float, x: float) -> float:
    t = clamp01((x - e0) / max(1e-6, e1 - e0))
    return t * t * t * (t * (t * 6.0 - 15.0) + 10.0)


def lerp_fingers(a: FingerSpec, b: FingerSpec, t: float) -> FingerSpec:
    return FingerSpec(
        curl_index=lerp(a.curl_index, b.curl_index, t),
        curl_mid=lerp(a.curl_mid, b.curl_mid, t),
        curl_ring=lerp(a.curl_ring, b.curl_ring, t),
        curl_pinky=lerp(a.curl_pinky, b.curl_pinky, t),
        thumb_curl=lerp(a.thumb_curl, b.thumb_curl, t),
        spread=lerp(a.spread, b.spread, t),
    )


def lerp_tuple3(a, b, t):
    return (lerp(a[0], b[0], t), lerp(a[1], b[1], t), lerp(a[2], b[2], t))


def make_arm_targets(hand_l, hand_r, elbow_l, elbow_r, fdir_l, fdir_r, pdir_l, pdir_r,
                     clav_down, clav_back, fingers, min_el=35.0, max_el=172.0):
    return (
        ArmSpec(
            hand_pos_w=hand_l, elbow_pole_w=elbow_l,
            fingers_dir_w=fdir_l.normalized(), palm_dir_w=pdir_l.normalized(),
            clav_down_deg=clav_down, clav_back_deg=clav_back,
            twist_share=0.72, min_elbow_deg=min_el, max_elbow_deg=max_el,
            fingers=fingers,
        ),
        ArmSpec(
            hand_pos_w=hand_r, elbow_pole_w=elbow_r,
            fingers_dir_w=fdir_r.normalized(), palm_dir_w=pdir_r.normalized(),
            clav_down_deg=clav_down, clav_back_deg=clav_back,
            twist_share=0.72, min_elbow_deg=min_el, max_elbow_deg=max_el,
            fingers=fingers,
        ),
    )


def eval_leap_pose_and_body_angles(u: float, ctx: RigContext, is_female: bool):
    """
    Returns (PoseSpec, body_pitch_deg, body_roll_deg, body_yaw_deg, hips_world_z_override, ankle_plant_override).
    `PoseSpec` is evaluated cleanly upright using idle_core IK, THEN we rotate Hips around world
    W_L / W_F / W_U axes using quaternions so the full 360° dive + tuck flip has ZERO gimbal lock!
    """
    t = clamp01(u)
    sx = 0.145 if is_female else 0.165
    rest_hz = ctx.hips_rest_z
    az_l = ctx.calibrated_ankle_z["Left"]
    az_r = ctx.calibrated_ankle_z["Right"]

    # --- Weight blending across the 5 iconic Assassin's Creed beats ---
    w_crouch = 1.0 - smoothstep(0.05, 0.12, t)                         # poised launch crouch
    w_push   = smoothstep(0.05, 0.10, t) * (1.0 - smoothstep(0.12, 0.21, t))
    w_eagle  = smoothstep(0.12, 0.23, t) * (1.0 - smoothstep(0.51, 0.59, t))
    w_tuck   = smoothstep(0.51, 0.59, t) * (1.0 - smoothstep(0.71, 0.80, t))
    w_land   = smoothstep(0.71, 0.80, t) * (1.0 - smoothstep(0.87, 0.96, t))
    w_stand  = smoothstep(0.87, 0.98, t)

    # Subtle wind flutter while soaring as an eagle
    wind = math.sin(t * 28.0) * w_eagle

    # === 1. Whole-body quaternion rotation (around W_L = pitch FORWARD nose-down!) ===
    if t <= 0.08:
        body_pitch = lerp(16.0, 26.0, smoothstep(0.0, 0.08, t))
    elif t <= 0.18:
        body_pitch = lerp(26.0, 96.0, smoothstep(0.08, 0.18, t))
    elif t <= 0.52:
        # Iconic Assassin's Creed arched dive angle (96° -> 122° sleek head-first swan dive)
        body_pitch = lerp(96.0, 122.0, smootherstep(0.18, 0.52, t))
    elif t <= 0.72:
        # Tight tuck somersault flip (122° -> 352° nearly complete right as feet strike sand!)
        body_pitch = lerp(122.0, 352.0, smoothstep(0.52, 0.72, t))
    elif t <= 0.79:
        # Lands cleanly into forward-leaning superhero 3-point crouch (352° -> 386°!)
        body_pitch = lerp(352.0, 386.0, smootherstep(0.72, 0.79, t))
    elif t <= 0.87:
        # Holds heroic fierce forward lean briefly absorbing impact (386° -> 382°)
        body_pitch = lerp(386.0, 382.0, smootherstep(0.79, 0.87, t))
    else:
        # Smooth athletic rise straight up to neutral 360° ≡ 0° stand!
        body_pitch = lerp(382.0, 360.0, smootherstep(0.87, 1.00, t))

    # Subtle parkour diagonal roll + yaw ONLY during mid-roll landing (human asymmetry!)
    roll_env = smoothstep(0.58, 0.71, t) * (1.0 - smoothstep(0.74, 0.86, t))
    body_roll = 14.0 * roll_env
    body_yaw = -14.0 * roll_env

    # Normalize weights for clean pose interpolation
    # Use sequential blend chain so every frame stays anatomically balanced (never shrinks limbs!)
    # Feet (in upright body frame)
    f_crouch_l = Vector(( sx + 0.02, -0.14, az_l))
    f_crouch_r = Vector((-sx - 0.02,  0.14, az_r))

    f_push_l   = Vector(( sx * 0.85,  0.06, az_l + 0.02))
    f_push_r   = Vector((-sx * 0.85,  0.08, az_r + 0.02))

    # Eagle dive legs: gracefully trailing straight behind, slight soft knee bend
    f_eagle_l  = Vector(( sx * 0.62,  0.18, az_l + 0.14))
    f_eagle_r  = Vector((-sx * 0.62,  0.22, az_r + 0.12))

    # Tuck flip legs: pulled tight forward toward torso!
    f_tuck_l   = Vector(( sx * 0.90, -0.16, az_l + 0.44))
    f_tuck_r   = Vector((-sx * 0.90, -0.14, az_r + 0.44))

    # Superhero tripod landing crouch (left forward braced, right knee trailing low!)
    f_land_l   = Vector(( sx + 0.05, -0.22, az_l))
    f_land_r   = Vector((-sx - 0.04,  0.26, az_r))

    f_stand_l  = Vector(( sx * 0.95, -0.02, az_l))
    f_stand_r  = Vector((-sx * 0.95,  0.04, az_r))

    # Hand targets (in upright body frame: +X = Left, -X = Right, -Y = Forward, +Y = Back, +Z = Up)
    hl_crouch = Vector(( 0.36,  0.10, 0.82)); hr_crouch = Vector((-0.36,  0.10, 0.82))
    el_crouch = Vector(( 0.56,  0.34, 1.05)); er_crouch = Vector((-0.56,  0.34, 1.05))

    hl_push   = Vector(( 0.58,  0.06, 1.28)); hr_push   = Vector((-0.58,  0.06, 1.28))
    el_push   = Vector(( 0.48,  0.28, 1.18)); er_push   = Vector((-0.48,  0.28, 1.18))

    # ICONIC ASSASSIN'S CREED EAGLE WINGS: arms flung WIDE and swept slightly back & up!
    wing_y = 0.24 + 0.03 * wind
    wing_z = 1.44 + 0.04 * wind
    hl_eagle  = Vector(( 0.72, wing_y, wing_z)); hr_eagle  = Vector((-0.72, wing_y, wing_z))
    el_eagle  = Vector(( 0.46,  0.32, 1.38));    er_eagle  = Vector((-0.46,  0.32, 1.38))

    # Tight tuck: elbows hug outside ribs, hands wrap cleanly over outer shins
    hl_tuck   = Vector(( 0.22, -0.34, 0.88)); hr_tuck   = Vector((-0.22, -0.34, 0.88))
    el_tuck   = Vector(( 0.36, -0.18, 1.00)); er_tuck   = Vector((-0.36, -0.18, 1.00))

    # Superhero/Assassin 3-point landing crouch (upright torso gets +26° forward pitch!):
    # Right fist plants low/forward right onto sand; left arm sweeps back-out cleanly for balance!
    hl_land   = Vector(( 0.48,  0.30, 0.78)); hr_land   = Vector((-0.18, -0.44, 0.16))
    el_land   = Vector(( 0.54,  0.38, 1.00)); er_land   = Vector((-0.34, -0.14, 0.56))

    # Clean relaxed standing finish
    hl_stand  = Vector(( 0.28, -0.04, 0.88)); hr_stand  = Vector((-0.28, -0.04, 0.88))
    el_stand  = Vector(( 0.36,  0.14, 1.12)); er_stand  = Vector((-0.36,  0.14, 1.12))

    # Sequential smooth blending by phase u
    if t < 0.09:
        a = smootherstep(0.0, 0.09, t)
        foot_l, foot_r = vlerp(f_crouch_l, f_push_l, a), vlerp(f_crouch_r, f_push_r, a)
        hl, hr = vlerp(hl_crouch, hl_push, a), vlerp(hr_crouch, hr_push, a)
        el, er = vlerp(el_crouch, el_push, a), vlerp(er_crouch, er_push, a)
        fdir_l, fdir_r = vlerp(Vector((0.2, 0.9, -0.4)), Vector((0.8, 0.3, 0.4)), a), vlerp(Vector((-0.2, 0.9, -0.4)), Vector((-0.8, 0.3, 0.4)), a)
        pdir_l, pdir_r = Vector((-0.4, -0.2, -0.8)), Vector((0.4, -0.2, -0.8))
        hips_dz = lerp(-0.24, 0.02, a)
        sp_p = lerp(10.0, -5.0, a)
        nk_p = lerp(-16.0, -16.0, a)
        hd_p = lerp(-18.0, -16.0, a)
        clav_back = lerp(6.0, 12.0, a)
        clav_down = lerp(4.0, -2.0, a)
        fingers = lerp_fingers(FINGERS_RELAXED, FINGERS_WIDE, a)
        hips_roll = 0.0; hips_yaw = 0.0
    elif t < 0.22:
        a = smootherstep(0.09, 0.22, t)
        foot_l, foot_r = vlerp(f_push_l, f_eagle_l, a), vlerp(f_push_r, f_eagle_r, a)
        hl, hr = vlerp(hl_push, hl_eagle, a), vlerp(hr_push, hr_eagle, a)
        el, er = vlerp(el_push, el_eagle, a), vlerp(er_push, er_eagle, a)
        fdir_l = vlerp(Vector((0.8, 0.3, 0.4)), Vector((0.88, 0.40, 0.18)), a)
        fdir_r = vlerp(Vector((-0.8, 0.3, 0.4)), Vector((-0.88, 0.40, 0.18)), a)
        pdir_l, pdir_r = Vector((0.0, -1.0, -0.2)), Vector((0.0, -1.0, -0.2))
        hips_dz = lerp(0.02, 0.00, a)
        sp_p = lerp(-5.0, -10.5, a)
        nk_p = lerp(-16.0, -20.0, a)
        hd_p = lerp(-16.0, -28.0, a)
        clav_back = lerp(12.0, 18.0, a)
        clav_down = lerp(-2.0, -5.0, a)
        fingers = FINGERS_WIDE
        hips_roll = 0.0; hips_yaw = 0.0
    elif t < 0.52:
        # Hold soaring eagle swan-dive arch with living wind shimmer
        a = smootherstep(0.22, 0.52, t)
        foot_l, foot_r = f_eagle_l, f_eagle_r
        hl, hr = hl_eagle, hr_eagle
        el, er = el_eagle, er_eagle
        fdir_l = Vector((0.88, 0.40 + 0.05 * wind, 0.18 + 0.06 * wind))
        fdir_r = Vector((-0.88, 0.40 - 0.05 * wind, 0.18 + 0.06 * wind))
        pdir_l, pdir_r = Vector((0.0, -1.0, -0.25)), Vector((0.0, -1.0, -0.25))
        hips_dz = 0.0
        sp_p = lerp(-10.5, -13.0, a) + 1.2 * wind
        nk_p = -20.0
        hd_p = lerp(-28.0, -34.0, a)
        clav_back = 18.0
        clav_down = -5.0
        fingers = FINGERS_WIDE
        hips_roll = 1.8 * wind; hips_yaw = 1.2 * wind
    elif t < 0.64:
        # Snap smoothly from soaring eagle into tight tuck somersault!
        a = smootherstep(0.52, 0.64, t)
        foot_l, foot_r = vlerp(f_eagle_l, f_tuck_l, a), vlerp(f_eagle_r, f_tuck_r, a)
        hl, hr = vlerp(hl_eagle, hl_tuck, a), vlerp(hr_eagle, hr_tuck, a)
        el, er = vlerp(el_eagle, el_tuck, a), vlerp(er_eagle, er_tuck, a)
        fdir_l = vlerp(Vector((0.85, 0.45, 0.22)), Vector((-0.5, -0.5, -0.7)), a)
        fdir_r = vlerp(Vector((-0.85, 0.45, 0.22)), Vector((0.5, -0.5, -0.7)), a)
        pdir_l, pdir_r = Vector((-0.8, 0.2, -0.4)), Vector((0.8, 0.2, -0.4))
        hips_dz = lerp(0.0, -0.10, a)
        sp_p = lerp(-8.0, 14.0, a)
        nk_p = lerp(-18.0, 22.0, a)
        hd_p = lerp(-32.0, 26.0, a)
        clav_back = lerp(16.0, -10.0, a)
        clav_down = lerp(-4.0, 8.0, a)
        fingers = lerp_fingers(FINGERS_WIDE, FINGERS_TUCK, a)
        hips_roll = 0.0; hips_yaw = 0.0
    elif t < 0.78:
        # Uncoil from tuck flip right into superhero tripod landing crouch!
        a = smootherstep(0.64, 0.78, t)
        foot_l, foot_r = vlerp(f_tuck_l, f_land_l, a), vlerp(f_tuck_r, f_land_r, a)
        hl, hr = vlerp(hl_tuck, hl_land, a), vlerp(hr_tuck, hr_land, a)
        el, er = vlerp(el_tuck, el_land, a), vlerp(er_tuck, er_land, a)
        fdir_l = vlerp(Vector((-0.5, -0.5, -0.7)), Vector((0.35, 0.85, -0.35)), a)
        fdir_r = vlerp(Vector((0.5, -0.5, -0.7)), Vector((0.1, -0.95, -0.25)), a)
        pdir_l, pdir_r = Vector((-0.4, 0.0, -0.9)), Vector((0.0, 0.0, -1.0))
        hips_dz = lerp(-0.10, -0.34, a)
        sp_p = lerp(14.0, 10.0, a)
        nk_p = lerp(22.0, -12.0, a)
        hd_p = lerp(26.0, -24.0, a)
        clav_back = lerp(-10.0, 2.0, a)
        clav_down = lerp(8.0, 6.0, a)
        fingers = lerp_fingers(FINGERS_TUCK, FINGERS_RELAXED, a)
        hips_roll = lerp(0.0, -5.0, a); hips_yaw = lerp(0.0, -10.0, a)
    elif t < 0.87:
        # Brief heroic beat crouched on sand absorbing impact (weight & badass presence!)
        a = smootherstep(0.78, 0.87, t)
        foot_l, foot_r = f_land_l, f_land_r
        hl, hr = hl_land, hr_land
        el, er = el_land, er_land
        fdir_l, fdir_r = Vector((0.35, 0.85, -0.35)), Vector((0.1, -0.95, -0.25))
        pdir_l, pdir_r = Vector((-0.4, 0.0, -0.9)), Vector((0.0, 0.0, -1.0))
        hips_dz = lerp(-0.34, -0.30, a)
        sp_p = lerp(10.0, 8.0, a)
        nk_p = -12.0
        hd_p = lerp(-24.0, -14.0, a)
        clav_back = 2.0
        clav_down = 6.0
        fingers = FINGERS_RELAXED
        hips_roll = lerp(-5.0, -3.0, a); hips_yaw = lerp(-10.0, -6.0, a)
    else:
        # Smooth athletic rise to calm heroic stand (ready to blend cleanly into IdleOrStop)
        a = smootherstep(0.87, 1.00, t)
        foot_l, foot_r = vlerp(f_land_l, f_stand_l, a), vlerp(f_land_r, f_stand_r, a)
        hl, hr = vlerp(hl_land, hl_stand, a), vlerp(hr_land, hr_stand, a)
        el, er = vlerp(el_land, el_stand, a), vlerp(er_land, er_stand, a)
        fdir_l = vlerp(Vector((0.35, 0.85, -0.35)), Vector((0.12, -0.15, -0.98)), a)
        fdir_r = vlerp(Vector((0.1, -0.95, -0.25)), Vector((-0.12, -0.15, -0.98)), a)
        pdir_l, pdir_r = Vector((-1.0, 0.0, -0.1)), Vector((1.0, 0.0, -0.1))
        hips_dz = lerp(-0.30, 0.0, a)
        sp_p = lerp(8.0, 1.2, a)
        nk_p = lerp(-12.0, 0.0, a)
        hd_p = lerp(-14.0, 0.0, a)
        clav_back = lerp(2.0, 3.0, a)
        clav_down = lerp(6.0, 3.0, a)
        fingers = FINGERS_RELAXED
        hips_roll = lerp(-3.0, 0.0, a); hips_yaw = lerp(-6.0, 0.0, a)

    # Shift arms vertically WITH torso drop so shoulders never overstretch in crouch!
    arm_drop = Vector((0.0, 0.0, hips_dz * 0.92))
    # Keep right hand pinned to floor level during heroic landing beat
    hr_final = hr.copy()
    if 0.72 <= t <= 0.88:
        land_pin = smoothstep(0.72, 0.78, t) * (1.0 - smoothstep(0.84, 0.89, t))
        hr_final.z = lerp(hr.z + arm_drop.z, max(0.08, hr.z), land_pin)
    else:
        hr_final = hr + arm_drop

    hl_final = hl + arm_drop
    el_final = el + arm_drop
    er_final = er + arm_drop

    arm_l, arm_r = make_arm_targets(
        hl_final, hr_final, el_final, er_final,
        fdir_l, fdir_r, pdir_l, pdir_r,
        clav_down, clav_back, fingers,
    )

    spine_eulers = {
        "mixamorig:Spine":  (sp_p * 0.35, -hips_roll * 0.3, hips_yaw * 0.25),
        "mixamorig:Spine1": (sp_p * 0.35, -hips_roll * 0.2, hips_yaw * 0.25),
        "mixamorig:Spine2": (sp_p * 0.30,  0.0,             hips_yaw * 0.25),
    }

    spec = PoseSpec(
        hips_offset=Vector((0.0, 0.0, 0.0)),
        hips_yaw_deg=hips_yaw,
        hips_roll_deg=hips_roll,
        hips_pitch_deg=0.0,  # Applied cleanly via quaternion composition below!
        left_foot_world=foot_l,
        right_foot_world=foot_r,
        left_toe_out_deg=8.0,
        right_toe_out_deg=10.0,
        knee_ratio=0.52,
        spine_eulers=spine_eulers,
        neck_euler=(nk_p, 0.0, -hips_yaw * 0.25),
        head_euler=(hd_p, 0.0, -hips_yaw * 0.25),
        left_arm_spec=arm_l,
        right_arm_spec=arm_r,
        hips_dz_extra=hips_dz,
    )

    # Smooth ground anchor vs airborne centering
    air_blend = smoothstep(0.09, 0.17, t) * (1.0 - smoothstep(0.70, 0.78, t))
    hips_z_air = rest_hz + 0.04
    return spec, body_pitch, body_roll, body_yaw, air_blend, hips_z_air


def apply_airborne_leg_sculpt(ctx: RigContext, t: float):
    """
    Sets leg bone orientations directly relative to REST straight-leg pose (blended smoothly by phase!)
    so idle_core's floor-clamped IK never doubles up knee bends:
      - Crouch (0.00..0.06): athletic coiled knees ready to launch, feet flat on plank!
      - Push   (0.06..0.15): long straight explosive triple-extension, pointed toes!
      - Eagle  (0.15..0.52): sleek iconic Assassin's Creed streamlined legs (soft 22° knee, toes pointed!)
      - Tuck   (0.52..0.72): tight tucked knees-to-chest somersault!
      - Land   (0.72..0.87): forward-leaning superhero 3-point crouch (left foot flat forward, right knee low behind!)
      - Stand  (0.87..1.00): smooth return to neutral upright stand!
    """
    # (up_l, kn_l, ft_l, up_r, kn_r, ft_r, splay)
    # In rest-relative body frame around W_L:
    #   UpLeg: negative = thigh FORWARD/UP, positive = thigh BACK
    #   Leg:   positive = knee bends shin BACKWARD
    #   Foot:  positive = toes point DOWN (plantarflex)
    crouch = (-42.0, 56.0, -14.0, -28.0, 48.0, -12.0, 5.0)
    push   = (  8.0,  6.0,  34.0,  16.0,  8.0,  36.0, 3.0)
    eagle  = (  8.0, 22.0,  42.0,  12.0, 28.0,  44.0, 3.5)
    tuck   = (-108.0, 118.0, 34.0, -104.0, 116.0, 36.0, 5.0)
    # Because Hips pitches +24° forward in Land crouch, subtract 24° from thighs so shins stay vertical!
    land   = (-88.0, 82.0, -18.0, -24.0, 86.0,  22.0, 6.0)
    stand  = ( -4.0,  6.0,   0.0,   2.0,  4.0,   0.0, 3.0)

    def blend7(a, b, w):
        return tuple(lerp(a[i], b[i], w) for i in range(7))

    if t < 0.09:
        pose = blend7(crouch, push, smootherstep(0.0, 0.09, t))
    elif t < 0.22:
        pose = blend7(push, eagle, smootherstep(0.09, 0.22, t))
    elif t < 0.52:
        pose = eagle
    elif t < 0.64:
        pose = blend7(eagle, tuck, smootherstep(0.52, 0.64, t))
    elif t < 0.77:
        pose = blend7(tuck, land, smootherstep(0.64, 0.77, t))
    elif t < 0.87:
        pose = land
    else:
        pose = blend7(land, stand, smootherstep(0.87, 1.00, t))

    up_l_p, kn_l_p, ft_l_p, up_r_p, kn_r_p, ft_r_p, sp = pose
    hips_R = ctx.M_world["mixamorig:Hips"].to_quaternion().to_matrix()
    hips_rest_inv = ctx.rest_R["mixamorig:Hips"].inverted()
    delta_hips = hips_R @ hips_rest_inv

    for side, up_p, kn_p, ft_p, sgn in (
        ("Left", up_l_p, kn_l_p, ft_l_p, 1.0),
        ("Right", up_r_p, kn_r_p, ft_r_p, -1.0),
    ):
        bn_u = f"mixamorig:{side}UpLeg"
        bn_k = f"mixamorig:{side}Leg"
        bn_f = f"mixamorig:{side}Foot"
        R_u = delta_hips @ rot_axis_deg(W_F, sgn * sp) @ rot_axis_deg(W_L, up_p) @ ctx.rest_R[bn_u]
        R_k = delta_hips @ rot_axis_deg(W_F, sgn * sp) @ rot_axis_deg(W_L, up_p + kn_p) @ ctx.rest_R[bn_k]
        R_f = delta_hips @ rot_axis_deg(W_F, sgn * sp) @ rot_axis_deg(W_L, up_p + kn_p + ft_p) @ ctx.rest_R[bn_f]
        ctx.set_world_R(bn_u, R_u)
        ctx.set_world_R(bn_k, R_k)
        ctx.set_world_R(bn_f, R_f)


def apply_body_quaternion_rotation(ctx: RigContext, body_pitch_deg: float, body_roll_deg: float, body_yaw_deg: float,
                                   air_blend: float, hips_z_air: float, hips_dz_grounded: float):
    """Rotate Hips around world axes AFTER limb posing — zero gimbal lock! Ground lowest ankle cleanly on Z=0."""
    r_pitch = rot_axis_deg(W_L, body_pitch_deg)
    r_roll = rot_axis_deg(W_F, body_roll_deg)
    r_yaw = rot_axis_deg(W_U, body_yaw_deg)
    r_world = r_yaw @ r_roll @ r_pitch

    cur_R = ctx.M_world["mixamorig:Hips"].to_quaternion().to_matrix()
    ctx.set_world_R("mixamorig:Hips", r_world @ cur_R)

    # Measure lowest ankle Z after rotation for grounded phases so feet/knees touch sand exactly!
    min_ank_z = min(
        float(ctx.M_world["mixamorig:LeftFoot"].translation.z),
        float(ctx.M_world["mixamorig:RightFoot"].translation.z),
    )
    desired_ank = ctx.calibrated_ankle_z["Left"]
    cur_z = float(ctx.M_world["mixamorig:Hips"].translation.z)
    grounded_hips_z = cur_z + (desired_ank - min_ank_z)
    # Keep hips above 0.42m even in deep crouch so torso never sinks into ground
    grounded_hips_z = max(0.42, grounded_hips_z)
    target_z = lerp(grounded_hips_z, hips_z_air, air_blend)
    dz = target_z - cur_z
    if abs(dz) > 1e-5:
        loc_w = (ctx.hips_rest_3x3_inv.inverted() @ ctx.loc["mixamorig:Hips"]) + Vector((0.0, 0.0, dz))
        ctx.loc["mixamorig:Hips"] = ctx.hips_rest_3x3_inv @ loc_w


def solve_leap_frame(ctx: RigContext, t: float, is_female: bool):
    spec, pitch, roll, yaw, air_blend, hips_z_air = eval_leap_pose_and_body_angles(t, ctx, is_female)
    ctx.solve_pose(spec)
    apply_airborne_leg_sculpt(ctx, t)
    apply_body_quaternion_rotation(ctx, pitch, roll, yaw, air_blend, hips_z_air, spec.hips_dz_extra)
    ctx.apply_to_armature()


def write_meta_for_clip(clip_name: str):
    if not os.path.exists(META_TEMPLATE):
        print("WARN: Meta template missing:", META_TEMPLATE)
        return
    txt = open(META_TEMPLATE, "r", encoding="utf-8").read()
    lines = txt.splitlines()
    new_guid = hashlib.md5(("pd_leap_of_faith_v1_" + clip_name).encode("utf-8")).hexdigest()
    out_lines = []
    for ln in lines:
        if ln.startswith("guid: "):
            out_lines.append(f"guid: {new_guid}")
        elif ln.strip().startswith("lastFrame: "):
            out_lines.append(f"      lastFrame: {TOTAL_FRAMES}")
        else:
            out_lines.append(ln)
    meta_path = os.path.join(OUT_DIR, clip_name + ".fbx.meta")
    with open(meta_path, "w", encoding="utf-8") as f:
        f.write("\n".join(out_lines) + "\n")
    print(f"WROTE META {clip_name}.fbx.meta (guid={new_guid}, frames=1..{TOTAL_FRAMES})")


def export_leap_clip(clip_name: str, is_female: bool):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=TPOSE_FBX)
    arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
    scene = bpy.context.scene
    scene.render.fps = FPS
    scene.render.fps_base = 1.0

    for pb in arm.pose.bones:
        pb.rotation_mode = "QUATERNION"
        pb.location = (0, 0, 0)
        pb.rotation_quaternion = (1, 0, 0, 0)
        pb.scale = (1, 1, 1)
    bpy.context.view_layer.update()
    ctx = RigContext(arm, None)
    sampled_quat = {}
    sampled_loc = {}

    for f in range(1, TOTAL_FRAMES + 1):
        t = (f - 1) / float(TOTAL_FRAMES - 1)
        solve_leap_frame(ctx, t, is_female)
        bpy.context.view_layer.update()
        sampled_quat[f] = {bn: arm.pose.bones[bn].rotation_quaternion.copy() for bn in ctx.topo_bones}
        sampled_loc[f] = arm.pose.bones["mixamorig:Hips"].location.copy()

    # Enforce strict quaternion hemisphere continuity so Unity never flips 360° backwards!
    for bn in ctx.topo_bones:
        prev_q = None
        for f in range(1, TOTAL_FRAMES + 1):
            q = sampled_quat[f][bn]
            if prev_q is not None and prev_q.dot(q) < 0.0:
                q = -q
                sampled_quat[f][bn] = q
            prev_q = q

    arm.animation_data_clear()
    arm.animation_data_create()
    act = bpy.data.actions.new(name="Scene")
    arm.animation_data.action = act
    id_q = Quaternion((1, 0, 0, 0))
    for bn in ctx.topo_bones:
        fcs_r = [act.fcurves.new(data_path=f'pose.bones["{bn}"].rotation_quaternion', index=i) for i in range(4)]
        for i in range(4):
            kp0 = fcs_r[i].keyframe_points.insert(FRAME_TPOSE, id_q[i])
            kp0.interpolation = "CONSTANT"
        for f in range(1, TOTAL_FRAMES + 1):
            q = sampled_quat[f][bn]
            for i in range(4):
                kp = fcs_r[i].keyframe_points.insert(f, q[i])
                kp.interpolation = "LINEAR"
        if bn == "mixamorig:Hips":
            fcs_l = [act.fcurves.new(data_path=f'pose.bones["{bn}"].location', index=i) for i in range(3)]
            for i in range(3):
                kp0 = fcs_l[i].keyframe_points.insert(FRAME_TPOSE, 0.0)
                kp0.interpolation = "CONSTANT"
            for f in range(1, TOTAL_FRAMES + 1):
                loc = sampled_loc[f]
                for i in range(3):
                    kp = fcs_l[i].keyframe_points.insert(f, loc[i])
                    kp.interpolation = "LINEAR"
    for fc in act.fcurves:
        fc.update()

    scene.frame_start = 1
    scene.frame_end = TOTAL_FRAMES
    scene.frame_set(FRAME_TPOSE)
    bpy.context.view_layer.update()

    out_fbx = os.path.join(OUT_DIR, clip_name + ".fbx")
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
    print(f"EXPORTED {clip_name}.fbx ({TOTAL_FRAMES}f, {os.path.getsize(out_fbx)//1024} KB)")
    write_meta_for_clip(clip_name)


def setup_qa_scene(avatar_path, albedo_path):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=avatar_path)
    av_arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
    sc = bpy.context.scene
    sc.render.engine = "BLENDER_WORKBENCH"
    sc.display.shading.light = "STUDIO"
    sc.display.shading.color_type = "TEXTURE"
    sc.render.resolution_x = 300
    sc.render.resolution_y = 300
    sc.render.resolution_percentage = 100
    sc.view_settings.view_transform = "Standard"
    sc.world = bpy.data.worlds.new("QAWorld")
    sc.world.color = (0.09, 0.13, 0.21)

    if os.path.exists(albedo_path):
        img = bpy.data.images.load(albedo_path)
        for obj in bpy.data.objects:
            if obj.type != "MESH":
                continue
            mat = bpy.data.materials.new("QA_Mat")
            mat.use_nodes = True
            bsdf = mat.node_tree.nodes.get("Principled BSDF")
            tex = mat.node_tree.nodes.new("ShaderNodeTexImage")
            tex.image = img
            mat.node_tree.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
            obj.data.materials.clear()
            obj.data.materials.append(mat)

    # Subtle ground reference grid line
    bpy.ops.mesh.primitive_plane_add(size=2.8, location=(0, 0, -0.005))
    floor = bpy.context.active_object
    fmat = bpy.data.materials.new("FloorMat")
    fmat.diffuse_color = (0.28, 0.21, 0.14, 1.0)
    floor.data.materials.append(fmat)

    cam_data = bpy.data.cameras.new("QACam")
    cam_data.lens = 38.0
    cam = bpy.data.objects.new("QACam", cam_data)
    sc.collection.objects.link(cam)
    sc.camera = cam
    av_mesh = next((o for o in bpy.data.objects if o.type == "MESH" and o.name != "Plane"), None)
    return av_arm, RigContext(av_arm, av_mesh), sc, cam


def render_qa_sheet():
    from PIL import Image, ImageDraw
    av_arm, ctx, sc, cam = setup_qa_scene(
        AVATAR_M,
        os.path.join(REPO_ROOT, "Game/Assets/Resources/Models/Characters/Avatars/Textures/Avatar_M02_albedo.png"),
    )
    av_arm_f, ctx_f, sc_f, cam_f = None, None, None, None

    # Row 1: Side view (full dive arc across 8 beats!)
    ts_main = [0.00, 0.10, 0.22, 0.36, 0.50, 0.62, 0.78, 1.00]
    labels  = ["Crouch f01", "Push f08", "EagleIn f17", "EaglePeak f27", "Dive f37", "Tuck f46", "Land f58", "Stand f73"]

    tw, th = 300, 326
    sheet = Image.new("RGB", (8 * tw, 2 * th), (10, 14, 22))
    draw = ImageDraw.Draw(sheet)

    # Row 0: Avatar_M02 side-view silhouette + flip sequence
    cam.location = Vector((-3.25, -0.05, 1.05))
    cam.rotation_euler = (Vector((0.0, 0.0, 0.85)) - cam.location).to_track_quat("-Z", "Y").to_euler()
    for c, (t, lbl) in enumerate(zip(ts_main, labels)):
        solve_leap_frame(ctx, t, False)
        bpy.context.view_layer.update()
        p = os.path.join(QA_DIR, f"m_side_{c}.png")
        sc.render.filepath = p
        bpy.ops.render.render(write_still=True)
        sheet.paste(Image.open(p).convert("RGB"), (c * tw, 0))
        draw.rectangle([c * tw, 300, (c + 1) * tw, th], fill=(12, 16, 26))
        draw.text((c * tw + 8, 305), f"M SIDE: {lbl}", fill=(255, 224, 128))

    # Row 1 first 4 cols: M02 3/4, Front, Top, Land while M scene is active!
    row2_m = [
        ("M 3/4 Eagle f27",   0.36, Vector((-2.35, -2.15, 1.35)), Vector((0.0, 0.0, 0.92))),
        ("M Front Eagle f30", 0.40, Vector(( 0.00, -3.15, 0.60)), Vector((0.0, 0.0, 0.96))),
        ("M Top Eagle f34",   0.45, Vector(( 0.00,  0.30, 3.25)), Vector((0.0, 0.0, 0.95))),
        ("M 3/4 Land f58",    0.78, Vector((-2.20, -2.05, 0.95)), Vector((0.0, 0.0, 0.55))),
    ]
    for c, (lbl, t, cp, tgt) in enumerate(row2_m):
        cam.location = cp
        cam.rotation_euler = (tgt - cp).to_track_quat("-Z", "Y").to_euler()
        solve_leap_frame(ctx, t, False)
        bpy.context.view_layer.update()
        p = os.path.join(QA_DIR, f"row2_{c}.png")
        sc.render.filepath = p
        bpy.ops.render.render(write_still=True)
        sheet.paste(Image.open(p).convert("RGB"), (c * tw, th))
        draw.rectangle([c * tw, th + 300, (c + 1) * tw, 2 * th], fill=(12, 16, 26))
        draw.text((c * tw + 8, th + 305), lbl, fill=(130, 235, 255))

    # Now load F04 scene and render cols 4..7!
    av_arm_f, ctx_f, sc_f, cam_f = setup_qa_scene(
        AVATAR_F,
        os.path.join(REPO_ROOT, "Game/Assets/Resources/Models/Characters/Avatars/Textures/Avatar_F04_albedo.png"),
    )
    row2_f = [
        ("F Eagle 3/4 f27",   0.36, Vector((-2.35, -2.15, 1.35)), Vector((0.0, 0.0, 0.92))),
        ("F Eagle Side f36",  0.48, Vector((-3.20, -0.05, 1.05)), Vector((0.0, 0.0, 0.88))),
        ("F Tuck Flip f46",   0.62, Vector((-2.95, -0.40, 1.00)), Vector((0.0, 0.0, 0.85))),
        ("F Land Crouch f58", 0.78, Vector((-2.15, -2.05, 0.92)), Vector((0.0, 0.0, 0.52))),
    ]
    for k, (lbl, t, cp, tgt) in enumerate(row2_f):
        c = 4 + k
        cam_f.location = cp
        cam_f.rotation_euler = (tgt - cp).to_track_quat("-Z", "Y").to_euler()
        solve_leap_frame(ctx_f, t, True)
        bpy.context.view_layer.update()
        p = os.path.join(QA_DIR, f"row2_{c}.png")
        sc_f.render.filepath = p
        bpy.ops.render.render(write_still=True)
        sheet.paste(Image.open(p).convert("RGB"), (c * tw, th))
        draw.rectangle([c * tw, th + 300, (c + 1) * tw, 2 * th], fill=(12, 16, 26))
        draw.text((c * tw + 8, th + 305), lbl, fill=(130, 235, 255))

    out_sheet = os.path.join(QA_DIR, "leap_of_faith_qa_sheet.png")
    sheet.save(out_sheet)
    print("SAVED QA SHEET:", out_sheet)


def main():
    mode = sys.argv[-1] if "--" in sys.argv else "--all"
    if mode in ("--all", "--build"):
        export_leap_clip("LeapOfFaith_Dive_M", is_female=False)
        export_leap_clip("LeapOfFaith_Dive_F", is_female=True)
    if mode in ("--all", "--render-qa"):
        render_qa_sheet()


if __name__ == "__main__":
    main()
