"""
M2-c Part 1 — Author 16 AAA Ranged & Bow Weapon Basic Attack Combo Clips (Blender 4.0.2).

Produces 16 Mixamo 65-bone Humanoid FBX clips + Unity .fbx.meta bound to Mixamo_TPose_Avatar:
  - WeaponAnim_Rifle_Burst_{M,F}       (30f, controlled 3-round tactical burst)
  - WeaponAnim_Rifle_Snipe_{M,F}       (42f, braced kneel-lean precision heavy shot)
  - WeaponAnim_Pistol_Snap_{M,F}       (26f, bladed side-stance fast quick-draw snap shot)
  - WeaponAnim_Pistol_Fan_{M,F}        (36f, sweeping 3-target fan-fire arc)
  - WeaponAnim_DualPistol_Cross_{M,F}  (30f, gun-kata crossed-arms staggered + twin blast)
  - WeaponAnim_DualPistol_Spin_{M,F}   (36f, 360-degree gun-kata perimeter spin volley)
  - WeaponAnim_Bow_RapidShot_{M,F}     (34f, fast athletic snap-draw & release)
  - WeaponAnim_Bow_PowerShot_{M,F}     (56f, deep braced full-draw heavy recoil release)

Also renders a Cycles CPU (use_denoising=False) QA contact sheet for visual verification.

Usage:
  blender -b -t 2 -P BlenderSource/Scripts/author_weapon_fire_combos_m2.py -- --all
  blender -b -t 2 -P BlenderSource/Scripts/author_weapon_fire_combos_m2.py -- --build
  blender -b -t 2 -P BlenderSource/Scripts/author_weapon_fire_combos_m2.py -- --render-qa
"""

import math
import os
import sys
import bpy
from mathutils import Matrix, Quaternion, Vector

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
if SCRIPT_DIR not in sys.path:
    sys.path.insert(0, SCRIPT_DIR)

import fix_avatar_neck_and_class_anims_aaa as F

REPO = os.path.abspath(os.path.join(SCRIPT_DIR, "..", ".."))
ANIM_DIR = os.path.join(REPO, "Game/Assets/Resources/Animations/Hero")
AVATAR_DIR = os.path.join(REPO, "Game/Assets/Resources/Models/Characters/Avatars")
QA_DIR = (
    "/home/antigravity/.gemini/jetski/brain/v1/default/jetski_remote_agents_3p_devbox/"
    "983b108c-e908-451b-a069-fa2ba65ec636/scratch/qa_renders/m2_weapon_combos"
)


def smoothstep(e0, e1, x):
    t = max(0.0, min(1.0, (x - e0) / max(1e-9, float(e1 - e0))))
    return t * t * (3.0 - 2.0 * t)


def smootherstep(e0, e1, x):
    t = max(0.0, min(1.0, (x - e0) / max(1e-9, float(e1 - e0))))
    return t * t * t * (t * (t * 6.0 - 15.0) + 10.0)


def lerp(a, b, t):
    return a + (b - a) * t


def vlerp(a, b, t):
    return (
        a[0] + (b[0] - a[0]) * t,
        a[1] + (b[1] - a[1]) * t,
        a[2] + (b[2] - a[2]) * t,
    )


def rot_z(vec3, deg):
    rad = math.radians(deg)
    c, s = math.cos(rad), math.sin(rad)
    return (vec3[0] * c - vec3[1] * s, vec3[0] * s + vec3[1] * c, vec3[2])


def recoil_pulse(t, t_shot, rise=0.032, decay=0.145):
    """Sharp kick-up at t_shot followed by damped elastic settle."""
    dt = t - t_shot
    if dt <= -rise:
        return 0.0
    if dt < 0.0:
        u = (dt + rise) / max(1e-6, rise)
        return u * u * (3.0 - 2.0 * u)
    if dt < decay:
        u = dt / max(1e-6, decay)
        # Fast recoil peak with slight natural settle bounce
        return (1.0 - u) * (1.0 - u) * math.cos(u * math.pi * 0.45)
    return 0.0


def sample_source_fbx_poses(fbx_name):
    """
    Imports a Mixamo source clip whose rest pose matches Mixamo_TPose_Avatar,
    samples every integer frame's local bone rotation_quaternion + Hips location,
    and returns (f_min, f_max, frames_dict).
    """
    src_path = os.path.join(ANIM_DIR, f"{fbx_name}.fbx")
    assert os.path.isfile(src_path), f"Missing source FBX: {src_path}"

    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=src_path)
    src_arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
    act = src_arm.animation_data.action if src_arm.animation_data else None
    assert act is not None, f"No action found in {src_path}"

    f_min = int(round(act.frame_range[0]))
    f_max = int(round(act.frame_range[1]))
    frames = {}
    scene = bpy.context.scene
    for fi in range(f_min, f_max + 1):
        scene.frame_set(fi)
        bpy.context.view_layer.update()
        rots = {}
        hips_loc = Vector((0.0, 0.0, 0.0))
        for pb in src_arm.pose.bones:
            rots[pb.name] = pb.matrix_basis.to_quaternion().normalized()
            if pb.name == "mixamorig:Hips":
                hips_loc = pb.location.copy()
        frames[fi] = (rots, hips_loc)

    print(f"SAMPLED SOURCE {fbx_name}: frames {f_min}..{f_max} ({len(frames)} frames)")
    return f_min, f_max, frames


def apply_sampled_pose_lerp(arm, f_min, f_max, frames, f_float):
    """Applies slerp-interpolated source pose onto Mixamo T-Pose armature and returns baseline min toe Z."""
    f_clamped = max(float(f_min), min(float(f_max), float(f_float)))
    f0 = int(math.floor(f_clamped))
    f1 = min(f_max, f0 + 1)
    frac = f_clamped - f0

    rots0, loc0 = frames[f0]
    rots1, loc1 = frames[f1]

    for pb in arm.pose.bones:
        pb.rotation_mode = "QUATERNION"
        pb.scale = Vector((1.0, 1.0, 1.0))
        q0 = rots0.get(pb.name)
        q1 = rots1.get(pb.name)
        if q0 is not None and q1 is not None:
            if q0.dot(q1) < 0.0:
                q1 = -q1
            pb.rotation_quaternion = q0.slerp(q1, frac).normalized()
        else:
            pb.rotation_quaternion = Quaternion((1.0, 0.0, 0.0, 0.0))
        if pb.name == "mixamorig:Hips":
            pb.location = loc0.lerp(loc1, frac)
        else:
            pb.location = Vector((0.0, 0.0, 0.0))

    bpy.context.view_layer.update()
    min_z = 999.0
    for bn in ("mixamorig:LeftToeBase", "mixamorig:RightToeBase", "mixamorig:LeftToe_End", "mixamorig:RightToe_End"):
        pb = arm.pose.bones.get(bn)
        if pb is not None:
            z = (arm.matrix_world @ pb.head).z
            if z < min_z:
                min_z = z
    return min_z if min_z < 100.0 else 0.010


def shift_hips_world(arm, dx, dy, dz):
    hips = arm.pose.bones.get("mixamorig:Hips")
    if hips is None:
        return
    local_delta = arm.matrix_world.to_3x3().inverted() @ Vector((dx, dy, dz))
    hips.location = hips.location + local_delta
    bpy.context.view_layer.update()


def reground_to_z(arm, target_toe_z):
    bpy.context.view_layer.update()
    min_z = 999.0
    for bn in ("mixamorig:LeftToeBase", "mixamorig:RightToeBase", "mixamorig:LeftToe_End", "mixamorig:RightToe_End"):
        pb = arm.pose.bones.get(bn)
        if pb is not None:
            z = (arm.matrix_world @ pb.head).z
            if z < min_z:
                min_z = z
    if min_z > 100.0:
        return
    dz = target_toe_z - min_z
    shift_hips_world(arm, 0.0, 0.0, dz)


def apply_crouch_bend(arm, crouch_deg, narrow_stance_deg=0.0):
    """
    Bends both legs cleanly into an athletic combat crouch (UpLeg -c, Leg +2c, Foot -c around +X).
    Optionally narrows/widens hip stance slightly around +Y.
    """
    if abs(crouch_deg) > 1e-4:
        for side in ("Left", "Right"):
            F.add_world_rot(arm, f"mixamorig:{side}UpLeg", (1, 0, 0), -crouch_deg)
            F.add_world_rot(arm, f"mixamorig:{side}Leg", (1, 0, 0), 2.0 * crouch_deg)
            F.add_world_rot(arm, f"mixamorig:{side}Foot", (1, 0, 0), -crouch_deg)
    if abs(narrow_stance_deg) > 1e-4:
        F.add_world_rot(arm, "mixamorig:LeftUpLeg", (0, 1, 0), -narrow_stance_deg)
        F.add_world_rot(arm, "mixamorig:RightUpLeg", (0, 1, 0), narrow_stance_deg)


def apply_female_silhouette_polish(arm, env, hip_roll_deg=3.5, torso_roll_deg=-2.8, head_tilt_deg=4.0, narrow_deg=3.2):
    """Applies subtle, elegant female contrapposto & narrow athletic base."""
    if env <= 1e-4:
        return
    F.add_world_rot(arm, "mixamorig:Hips", (0, 1, 0), hip_roll_deg * env)
    F.add_world_rot(arm, "mixamorig:Spine1", (0, 1, 0), torso_roll_deg * 0.5 * env)
    F.add_world_rot(arm, "mixamorig:Spine2", (0, 1, 0), torso_roll_deg * 0.5 * env)
    F.add_world_rot(arm, "mixamorig:Head", (0, 1, 0), head_tilt_deg * env)
    apply_crouch_bend(arm, 0.0, narrow_stance_deg=narrow_deg * env)


# ======================================================================================
# 1. RIFLE COMBO VARIANTS (SOURCE: Rifle_Fire)
# ======================================================================================

def build_rifle_variants(src_rifle):
    f_min, f_max, frames = src_rifle

    for is_female in (False, True):
        sfx = "F" if is_female else "M"
        amp = 0.82 if is_female else 1.0

        # --- Rifle_Burst (30f): aggressive forward lean + 3 crisp rhythmic burst kicks ---
        def rifle_burst_fn(arm, f, t, _f=is_female, _a=amp):
            src_f = lerp(f_min, f_max, t)
            base_z = apply_sampled_pose_lerp(arm, f_min, f_max, frames, src_f)

            env = smoothstep(0.0, 0.14, t) * (1.0 - smoothstep(0.82, 1.0, t))
            k = (
                recoil_pulse(t, 0.22, 0.032, 0.13)
                + recoil_pulse(t, 0.40, 0.032, 0.13) * 1.08
                + recoil_pulse(t, 0.58, 0.035, 0.17) * 1.18
            ) * _a

            # Athletic forward lean into the rifle stock + crouch brace (Rifle_Fire already leans forward)
            crouch = (7.5 if _f else 9.5) * env
            apply_crouch_bend(arm, crouch, narrow_stance_deg=(3.0 * env if _f else 0.0))
            F.add_world_rot(arm, "mixamorig:Hips", (0, 0, 1), (-4.0 if _f else -6.0) * env)
            if _f:
                F.add_world_rot(arm, "mixamorig:Hips", (0, 1, 0), 3.6 * env)
                F.add_world_rot(arm, "mixamorig:Spine1", (0, 1, 0), -2.4 * env)

            lean = (2.6 if not _f else 2.2) * env
            F.add_world_rot(arm, "mixamorig:Spine", (1, 0, 0), lean * 0.45)
            F.add_world_rot(arm, "mixamorig:Spine1", (1, 0, 0), lean * 0.55 - 1.8 * k)
            F.add_world_rot(arm, "mixamorig:Spine2", (1, 0, 0), -4.5 * k)
            F.add_world_rot(arm, "mixamorig:Spine2", (0, 0, 1), (4.0 if _f else 5.5) * env - 2.0 * k)

            # Keep head lifted cleanly down the barrel sightline (negative X = chin up)
            F.add_world_rot(arm, "mixamorig:Neck", (1, 0, 0), -3.5 * env + 1.2 * k)
            F.add_world_rot(arm, "mixamorig:Head", (1, 0, 0), -5.0 * env + 1.8 * k)
            if _f:
                F.add_world_rot(arm, "mixamorig:Head", (0, 1, 0), -3.5 * env)

            # Crisp horizontal muzzle climb & shoulder recoil pulse
            F.add_world_rot(arm, "mixamorig:RightShoulder", (0, 0, 1), -3.2 * k)
            F.add_world_rot(arm, "mixamorig:RightArm", (1, 0, 0), -2.6 * k)
            F.add_world_rot(arm, "mixamorig:RightHand", (1, 0, 0), -5.5 * k)
            F.add_world_rot(arm, "mixamorig:LeftArm", (1, 0, 0), -2.2 * k)
            F.add_world_rot(arm, "mixamorig:LeftHand", (1, 0, 0), -3.8 * k)

            # Backward hip recoil impulse along +Y
            shift_hips_world(arm, 0.0, 0.015 * k - 0.018 * env, 0.0)
            reground_to_z(arm, base_z)

        F.export_class_anim_clip(f"WeaponAnim_Rifle_Burst_{sfx}", 30, False, rifle_burst_fn)

        # --- Rifle_Snipe (42f): deep braced sniper kneel-crouch + cheek weld + heavy magnum recoil ---
        def rifle_snipe_fn(arm, f, t, _f=is_female, _a=amp):
            src_f = lerp(f_min, f_max, smoothstep(0.0, 1.0, t))
            base_z = apply_sampled_pose_lerp(arm, f_min, f_max, frames, src_f)

            brace = smootherstep(0.0, 0.28, t) * (1.0 - smootherstep(0.76, 1.0, t))
            k = recoil_pulse(t, 0.54, 0.030, 0.22) * _a

            crouch = (13.5 if _f else 16.5) * brace
            apply_crouch_bend(arm, crouch, narrow_stance_deg=(3.4 * brace if _f else -2.2 * brace))
            if _f:
                F.add_world_rot(arm, "mixamorig:Hips", (0, 1, 0), 4.0 * brace)
                F.add_world_rot(arm, "mixamorig:Spine1", (0, 1, 0), -3.0 * brace)

            F.add_world_rot(arm, "mixamorig:Hips", (0, 0, 1), -10.0 * brace)
            F.add_world_rot(arm, "mixamorig:Spine", (1, 0, 0), 2.4 * brace)
            F.add_world_rot(arm, "mixamorig:Spine1", (1, 0, 0), 2.2 * brace - 3.2 * k)
            F.add_world_rot(arm, "mixamorig:Spine2", (1, 0, 0), -8.5 * k)
            F.add_world_rot(arm, "mixamorig:Spine2", (0, 0, 1), 9.5 * brace - 4.5 * k)

            # Cheek-weld head tilt toward right stock with level forward sightline
            F.add_world_rot(arm, "mixamorig:Neck", (1, 0, 0), -4.5 * brace + 2.2 * k)
            F.add_world_rot(arm, "mixamorig:Head", (1, 0, 0), -6.5 * brace + 3.2 * k)
            F.add_world_rot(arm, "mixamorig:Head", (0, 1, 0), (-7.5 if _f else -6.5) * brace)

            # Controlled heavy sniper kick keeping barrel near horizontal sightline
            F.add_world_rot(arm, "mixamorig:RightShoulder", (0, 0, 1), -5.5 * k)
            F.add_world_rot(arm, "mixamorig:RightArm", (1, 0, 0), -4.2 * k)
            F.add_world_rot(arm, "mixamorig:RightHand", (1, 0, 0), -7.5 * k)
            F.add_world_rot(arm, "mixamorig:LeftArm", (1, 0, 0), -3.6 * k)
            F.add_world_rot(arm, "mixamorig:LeftHand", (1, 0, 0), -6.0 * k)

            shift_hips_world(arm, 0.0, 0.040 * k - 0.022 * brace, 0.0)
            reground_to_z(arm, base_z)

        F.export_class_anim_clip(f"WeaponAnim_Rifle_Snipe_{sfx}", 42, False, rifle_snipe_fn)


# ======================================================================================
# 2. PISTOL (1H) COMBO VARIANTS (SOURCE: Pistol_Fire frames 5..31 — avoiding shoulder-back 39..59)
# ======================================================================================

def build_pistol_variants(src_pistol):
    f_min, f_max, frames = src_pistol

    for is_female in (False, True):
        sfx = "F" if is_female else "M"
        amp = 0.84 if is_female else 1.0

        # --- Pistol_Snap (26f): crisp bladed side-stance fast draw, punchy snap shot & fast re-holster ---
        def pistol_snap_fn(arm, f, t, _f=is_female, _a=amp):
            if t < 0.28:
                src_f = lerp(5.0, 23.0, smootherstep(0.0, 0.28, t))
            elif t < 0.64:
                src_f = lerp(23.0, 30.0, (t - 0.28) / 0.36)
            else:
                src_f = lerp(30.0, 6.0, smootherstep(0.64, 1.0, t))
            base_z = apply_sampled_pose_lerp(arm, f_min, f_max, frames, src_f)

            blade = smoothstep(0.0, 0.22, t) * (1.0 - smoothstep(0.76, 1.0, t))
            k = recoil_pulse(t, 0.48, 0.032, 0.19) * _a

            apply_crouch_bend(arm, (7.0 if _f else 9.0) * blade, narrow_stance_deg=(3.6 * blade if _f else 0.0))
            if _f:
                F.add_world_rot(arm, "mixamorig:Hips", (0, 1, 0), -4.2 * blade)
                F.add_world_rot(arm, "mixamorig:Spine1", (0, 1, 0), 3.0 * blade)

            # Bladed duelist profile: hips yaw +18 deg (left side back, right shoulder presenting target)
            yaw_h = (20.0 if _f else 18.0) * blade
            F.add_world_rot(arm, "mixamorig:Hips", (0, 0, 1), yaw_h)
            F.add_world_rot(arm, "mixamorig:Spine1", (1, 0, 0), 4.0 * blade - 3.0 * k)
            F.add_world_rot(arm, "mixamorig:Spine2", (0, 0, 1), 6.0 * blade - 4.0 * k)
            F.add_world_rot(arm, "mixamorig:Spine2", (1, 0, 0), -5.0 * k)

            # Head tracks target straight forward (-Y)
            F.add_world_rot(arm, "mixamorig:Neck", (0, 0, 1), -yaw_h * 0.42)
            F.add_world_rot(arm, "mixamorig:Head", (0, 0, 1), -yaw_h * 0.58)
            if _f:
                F.add_world_rot(arm, "mixamorig:Head", (0, 1, 0), 4.5 * blade)

            # Counter-rotate RightArm so pistol barrel stays laser-locked dead-ahead (-Y) + crisp wrist snap recoil
            F.add_world_rot(arm, "mixamorig:RightArm", (0, 0, 1), -(yaw_h + 5.0 * blade))
            F.add_world_rot(arm, "mixamorig:RightArm", (1, 0, 0), -4.5 * k)
            F.add_world_rot(arm, "mixamorig:RightForeArm", (1, 0, 0), -7.0 * k)
            F.add_world_rot(arm, "mixamorig:RightHand", (1, 0, 0), -16.5 * k)

            # Off-hand swept gracefully back for duelist counterbalance
            F.add_world_rot(arm, "mixamorig:LeftArm", (0, 0, 1), 16.0 * blade)
            F.add_world_rot(arm, "mixamorig:LeftArm", (1, 0, 0), 8.0 * blade)

            shift_hips_world(arm, 0.0, 0.018 * k - 0.020 * blade, 0.0)
            reground_to_z(arm, base_z)

        F.export_class_anim_clip(f"WeaponAnim_Pistol_Snap_{sfx}", 26, False, pistol_snap_fn)

        # --- Pistol_Fan (36f): cinematic 3-shot sweeping arc Left -> Center -> Right ---
        def pistol_fan_fn(arm, f, t, _f=is_female, _a=amp):
            if t < 0.22:
                src_f = lerp(5.0, 24.0, smootherstep(0.0, 0.22, t))
            elif t < 0.80:
                src_f = lerp(24.0, 27.0, (t - 0.22) / 0.58)
            else:
                src_f = lerp(27.0, 9.0, smootherstep(0.80, 1.0, t))
            base_z = apply_sampled_pose_lerp(arm, f_min, f_max, frames, src_f)

            active = smoothstep(0.0, 0.16, t) * (1.0 - smoothstep(0.82, 1.0, t))
            # Sweeping torso yaw across 3 target stops (+26 deg -> 0 -> -26 deg)
            if t < 0.24:
                sweep = lerp(0.0, 26.0, smootherstep(0.0, 0.24, t))
            elif t < 0.36:
                sweep = 26.0
            elif t < 0.50:
                sweep = lerp(26.0, 0.0, smootherstep(0.36, 0.50, t))
            elif t < 0.58:
                sweep = 0.0
            elif t < 0.70:
                sweep = lerp(0.0, -26.0, smootherstep(0.58, 0.70, t))
            elif t < 0.78:
                sweep = -26.0
            else:
                sweep = lerp(-26.0, 0.0, smootherstep(0.78, 1.0, t))

            k = (
                recoil_pulse(t, 0.33, 0.028, 0.13)
                + recoil_pulse(t, 0.53, 0.028, 0.13) * 1.05
                + recoil_pulse(t, 0.73, 0.030, 0.16) * 1.15
            ) * _a

            apply_crouch_bend(arm, (8.5 if _f else 10.5) * active, narrow_stance_deg=(3.2 * active if _f else 0.0))
            if _f:
                F.add_world_rot(arm, "mixamorig:Hips", (0, 1, 0), 3.6 * active)
                F.add_world_rot(arm, "mixamorig:Spine1", (0, 1, 0), -2.8 * active)

            F.add_world_rot(arm, "mixamorig:Hips", (0, 0, 1), sweep * 0.30)
            F.add_world_rot(arm, "mixamorig:Spine", (0, 0, 1), sweep * 0.22)
            F.add_world_rot(arm, "mixamorig:Spine1", (0, 0, 1), sweep * 0.24)
            F.add_world_rot(arm, "mixamorig:Spine2", (0, 0, 1), sweep * 0.24)
            F.add_world_rot(arm, "mixamorig:Spine2", (1, 0, 0), -4.5 * k + 3.5 * active)

            # Eyes lead the sweep slightly (clamped safely within physiological limits)
            F.add_world_rot(arm, "mixamorig:Neck", (0, 0, 1), sweep * 0.10)
            F.add_world_rot(arm, "mixamorig:Head", (0, 0, 1), sweep * 0.14)
            if _f:
                F.add_world_rot(arm, "mixamorig:Head", (0, 1, 0), -3.5 * active)

            F.add_world_rot(arm, "mixamorig:RightArm", (1, 0, 0), -4.0 * k)
            F.add_world_rot(arm, "mixamorig:RightForeArm", (1, 0, 0), -5.5 * k)
            F.add_world_rot(arm, "mixamorig:RightHand", (1, 0, 0), -13.0 * k)

            shift_hips_world(arm, 0.0, 0.015 * k, 0.0)
            reground_to_z(arm, base_z)

        F.export_class_anim_clip(f"WeaponAnim_Pistol_Fan_{sfx}", 36, False, pistol_fan_fn)


# ======================================================================================
# 3. BOW COMBO VARIANTS (SOURCE: Bow_Shoot frames 52..146)
# ======================================================================================

def build_bow_variants(src_bow):
    f_min, f_max, frames = src_bow

    for is_female in (False, True):
        sfx = "F" if is_female else "M"
        amp = 0.84 if is_female else 1.0

        # --- Bow_RapidShot (34f): athletic fast draw -> snap release -> quick recovery ---
        def bow_rapid_fn(arm, f, t, _f=is_female, _a=amp):
            if t < 0.35:
                src_f = lerp(52.0, 86.0, smootherstep(0.0, 0.35, t))
            elif t < 0.45:
                src_f = lerp(86.0, 118.0, (t - 0.35) / 0.10)
            else:
                src_f = lerp(118.0, 142.0, smootherstep(0.45, 1.0, t))
            base_z = apply_sampled_pose_lerp(arm, f_min, f_max, frames, src_f)

            env = smoothstep(0.0, 0.16, t) * (1.0 - smoothstep(0.84, 1.0, t))
            k = recoil_pulse(t, 0.47, 0.030, 0.18) * _a

            apply_crouch_bend(arm, (7.0 if _f else 9.0) * env, narrow_stance_deg=(3.0 * env if _f else 0.0))
            if _f:
                F.add_world_rot(arm, "mixamorig:Hips", (0, 1, 0), 3.4 * env)
                F.add_world_rot(arm, "mixamorig:Spine1", (0, 1, 0), -2.4 * env)

            # Aggressive forward archer lean
            lean = (4.8 if not _f else 3.8) * env
            F.add_world_rot(arm, "mixamorig:Spine", (1, 0, 0), lean * 0.45)
            F.add_world_rot(arm, "mixamorig:Spine1", (1, 0, 0), lean * 0.55)
            F.add_world_rot(arm, "mixamorig:Spine2", (1, 0, 0), -4.5 * k)
            F.add_world_rot(arm, "mixamorig:Neck", (1, 0, 0), -lean * 0.40)
            F.add_world_rot(arm, "mixamorig:Head", (1, 0, 0), -lean * 0.45)
            if _f:
                F.add_world_rot(arm, "mixamorig:Head", (0, 1, 0), 3.8 * env)

            # Snappy bowstring release follow-through (RightArm kicks back, LeftArm stabilizes forward)
            F.add_world_rot(arm, "mixamorig:RightShoulder", (0, 0, 1), -5.0 * k)
            F.add_world_rot(arm, "mixamorig:RightArm", (0, 0, 1), -8.0 * k)
            F.add_world_rot(arm, "mixamorig:LeftArm", (1, 0, 0), -3.5 * k)

            shift_hips_world(arm, 0.0, 0.014 * k - 0.022 * env, 0.0)
            reground_to_z(arm, base_z)

        F.export_class_anim_clip(f"WeaponAnim_Bow_RapidShot_{sfx}", 34, False, bow_rapid_fn)

        # --- Bow_PowerShot (56f): deep braced draw, taut full-draw tension hold, thunderous release ---
        def bow_power_fn(arm, f, t, _f=is_female, _a=amp):
            if t < 0.34:
                src_f = lerp(52.0, 88.0, smootherstep(0.0, 0.34, t))
            elif t < 0.61:
                # Taut full-draw charge hold (subtle quiver at 0.48..0.60)
                src_f = lerp(88.0, 118.0, (t - 0.34) / 0.27)
            else:
                src_f = lerp(118.0, 146.0, smootherstep(0.61, 1.0, t))
            base_z = apply_sampled_pose_lerp(arm, f_min, f_max, frames, src_f)

            draw_hold = smootherstep(0.08, 0.36, t) * (1.0 - smootherstep(0.76, 1.0, t))
            quiver = math.sin(t * 75.0) * smoothstep(0.36, 0.52, t) * (1.0 - smoothstep(0.58, 0.64, t))
            k = recoil_pulse(t, 0.63, 0.026, 0.24) * _a

            apply_crouch_bend(arm, (9.5 if _f else 12.0) * draw_hold, narrow_stance_deg=(3.0 * draw_hold if _f else -2.0 * draw_hold))
            if _f:
                F.add_world_rot(arm, "mixamorig:Hips", (0, 1, 0), 4.0 * draw_hold)
                F.add_world_rot(arm, "mixamorig:Spine1", (0, 1, 0), -3.0 * draw_hold)

            # Heroic lean-back into heavy bowstring tension, then powerful recoil shock
            back_lean = (-6.2 if not _f else -5.2) * draw_hold
            F.add_world_rot(arm, "mixamorig:Spine", (1, 0, 0), back_lean * 0.45)
            F.add_world_rot(arm, "mixamorig:Spine1", (1, 0, 0), back_lean * 0.55 - 3.5 * k)
            F.add_world_rot(arm, "mixamorig:Spine2", (1, 0, 0), -10.5 * k + 0.6 * quiver)
            F.add_world_rot(arm, "mixamorig:Spine2", (0, 0, 1), -7.5 * draw_hold - 6.0 * k)

            F.add_world_rot(arm, "mixamorig:Neck", (1, 0, 0), -back_lean * 0.40 + 2.5 * k)
            F.add_world_rot(arm, "mixamorig:Head", (1, 0, 0), -back_lean * 0.45 + 3.5 * k)
            if _f:
                F.add_world_rot(arm, "mixamorig:Head", (0, 1, 0), 4.2 * draw_hold)

            # Heavy bow release kick
            F.add_world_rot(arm, "mixamorig:RightShoulder", (0, 0, 1), -8.5 * k)
            F.add_world_rot(arm, "mixamorig:RightArm", (0, 0, 1), -12.0 * k + 0.7 * quiver)
            F.add_world_rot(arm, "mixamorig:LeftArm", (1, 0, 0), -7.5 * k + 0.5 * quiver)
            F.add_world_rot(arm, "mixamorig:LeftHand", (1, 0, 0), -6.0 * k)

            shift_hips_world(arm, 0.0, 0.034 * k + 0.022 * draw_hold, 0.0)
            reground_to_z(arm, base_z)

        F.export_class_anim_clip(f"WeaponAnim_Bow_PowerShot_{sfx}", 56, False, bow_power_fn)


# ======================================================================================
# 4. DUAL PISTOL PROCEDURAL GUN-KATA COMBO VARIANTS (Mixamo T-Pose via apply_fullbody_pose)
# ======================================================================================

def build_dualpistol_variants():
    for is_female in (False, True):
        sfx = "F" if is_female else "M"
        w = 0.84 if is_female else 1.0
        amp = 0.85 if is_female else 1.0

        # Base dual combat guard directions (matches build_dual_pistol_animations_aaa.py reference)
        guard_l_arm = (0.14 * w, -0.78, -0.60)
        guard_l_fore = (0.02, -0.98, 0.16)
        guard_l_hand = (0.00, -0.995, 0.06)
        guard_r_arm = (-0.14 * w, -0.78, -0.60)
        guard_r_fore = (-0.02, -0.98, 0.16)
        guard_r_hand = (0.00, -0.995, 0.06)

        # Crossed gun-kata X-stance extended cleanly forward of the chest (zero torso/chin clipping!)
        cross_r_arm = (0.20, -0.84, -0.50)
        cross_r_fore = (0.36, -0.90, 0.14)
        cross_r_hand = (0.34, -0.93, 0.06)
        cross_l_arm = (-0.20, -0.84, -0.50)
        cross_l_fore = (-0.36, -0.90, 0.02)
        cross_l_hand = (-0.34, -0.93, 0.00)

        # --- DualPistol_Cross (30f): X-cross draw -> Right shot -> Left shot -> Double twin blast -> guard ---
        def dual_cross_fn(arm, f, t, _f=is_female, _w=w, _a=amp):
            c_env = smootherstep(0.0, 0.26, t) * (1.0 - smootherstep(0.80, 1.0, t))
            k_r = (recoil_pulse(t, 0.42, 0.032, 0.14) + recoil_pulse(t, 0.72, 0.032, 0.18) * 1.15) * _a
            k_l = (recoil_pulse(t, 0.58, 0.032, 0.14) + recoil_pulse(t, 0.72, 0.032, 0.18) * 1.15) * _a
            k_both = 0.5 * (k_r + k_l)

            r_arm = vlerp(guard_r_arm, cross_r_arm, c_env)
            r_fore = vlerp(guard_r_fore, cross_r_fore, c_env)
            r_hand = vlerp(guard_r_hand, cross_r_hand, c_env)
            l_arm = vlerp(guard_l_arm, cross_l_arm, c_env)
            l_fore = vlerp(guard_l_fore, cross_l_fore, c_env)
            l_hand = vlerp(guard_l_hand, cross_l_hand, c_env)

            # Apply vertical muzzle kick to forearms & hands during each shot
            r_fore = (r_fore[0], r_fore[1], r_fore[2] + 0.26 * k_r)
            r_hand = (r_hand[0], r_hand[1], r_hand[2] + 0.44 * k_r)
            l_fore = (l_fore[0], l_fore[1], l_fore[2] + 0.26 * k_l)
            l_hand = (l_hand[0], l_hand[1], l_hand[2] + 0.44 * k_l)

            F.apply_fullbody_pose(
                arm,
                hips_drop=(0.082 if _f else 0.110) + 0.038 * c_env,
                hips_shift_y=0.028 * k_both - 0.020 * c_env,
                hips_yaw=(4.0 if _f else 6.0) + 7.5 * (k_l - k_r),
                hips_roll=(-3.8 if _f else 0.0) * c_env,
                spine_pitch=(6.5 if _f else 8.5) - 6.5 * k_both,
                spine_yaw=-(4.0 if _f else 5.0) + 9.0 * (k_r - k_l),
                spine_roll=(3.0 if _f else 0.0) * c_env,
                head_yaw=0.0,
                head_pitch=-3.5 + 3.0 * k_both,
                head_roll=(-4.5 if _f else 0.0) * c_env,
                l_leg_dir=(0.16 * _w, -0.34, -0.92),
                l_shin_dir=(0.07 * _w, 0.20, -0.97),
                l_foot_dir=(0.08, -0.96, -0.22),
                r_leg_dir=(-0.18 * _w, 0.28, -0.94),
                r_shin_dir=(-0.08 * _w, 0.34, -0.93),
                r_foot_dir=(-0.14, -0.94, -0.22),
                l_arm_dir=l_arm,
                l_fore_dir=l_fore,
                l_hand_dir=l_hand,
                l_roll=18.0 - 24.0 * c_env,
                r_arm_dir=r_arm,
                r_fore_dir=r_fore,
                r_hand_dir=r_hand,
                r_roll=-18.0 + 24.0 * c_env,
                l_fingers="weapon_grip",
                r_fingers="weapon_grip",
            )

        F.export_class_anim_clip(f"WeaponAnim_DualPistol_Cross_{sfx}", 30, False, dual_cross_fn)

        # --- DualPistol_Spin (36f): wind-up -> 360-deg gun-kata spin with flared arms & 4 shots -> settle ---
        def dual_spin_fn(arm, f, t, _f=is_female, _w=w, _a=amp):
            if t < 0.15:
                # Crisp anticipation counter-twist (+25 deg left before spinning right -360 deg)
                yaw = lerp(0.0, 25.0, smootherstep(0.0, 0.15, t))
                flare = smoothstep(0.05, 0.15, t) * 0.45
            elif t < 0.78:
                u = smootherstep(0.15, 0.78, t)
                yaw = 25.0 - 385.0 * u  # sweeps full 360 deg back to 0 (-360)
                flare = 0.45 + 0.55 * math.sin(u * math.pi)
            else:
                # Settle smoothly from -360 deg (0 deg) into guard
                u = smootherstep(0.78, 1.0, t)
                yaw = -360.0 + lerp(-10.0, 0.0, u) * (1.0 - u)
                flare = lerp(0.45, 0.0, u)

            # 4 alternating perimeter shots during the spin
            k_r = (recoil_pulse(t, 0.28, 0.028, 0.11) + recoil_pulse(t, 0.56, 0.028, 0.11)) * _a
            k_l = (recoil_pulse(t, 0.42, 0.028, 0.11) + recoil_pulse(t, 0.68, 0.028, 0.12)) * _a
            k_both = 0.5 * (k_r + k_l)

            # Flared wide gun-kata arm silhouette in character-local space (before rot_z by yaw!)
            flared_l_arm = (0.86, -0.22, -0.18 + 0.18 * k_l)
            flared_l_fore = (0.94, -0.14, 0.14 + 0.28 * k_l)
            flared_l_hand = (0.96, -0.10, 0.12 + 0.36 * k_l)
            flared_r_arm = (-0.86, -0.22, -0.18 + 0.18 * k_r)
            flared_r_fore = (-0.94, -0.14, 0.14 + 0.28 * k_r)
            flared_r_hand = (-0.96, -0.10, 0.12 + 0.36 * k_r)

            l_arm_loc = vlerp(guard_l_arm, flared_l_arm, flare)
            l_fore_loc = vlerp(guard_l_fore, flared_l_fore, flare)
            l_hand_loc = vlerp(guard_l_hand, flared_l_hand, flare)
            r_arm_loc = vlerp(guard_r_arm, flared_r_arm, flare)
            r_fore_loc = vlerp(guard_r_fore, flared_r_fore, flare)
            r_hand_loc = vlerp(guard_r_hand, flared_r_hand, flare)

            # Dynamic athletic pivot legs in character-local space (tighter during peak spin)
            spin_tight = 1.0 - 0.42 * flare
            l_leg_loc = (0.15 * _w * spin_tight, -0.34 * spin_tight, -0.93)
            l_shin_loc = (0.06 * _w * spin_tight, 0.22 * spin_tight, -0.97)
            l_foot_loc = (0.08, -0.95, -0.22)
            r_leg_loc = (-0.16 * _w * spin_tight, 0.26 * spin_tight, -0.94)
            r_shin_loc = (-0.07 * _w * spin_tight, 0.32 * spin_tight, -0.94)
            r_foot_loc = (-0.12, -0.94, -0.22)

            # Rotate EVERY world direction vector by yaw around +Z so the entire body spins cleanly 360 deg!
            F.apply_fullbody_pose(
                arm,
                hips_drop=(0.078 if _f else 0.102) + 0.045 * flare,
                hips_yaw=yaw,
                hips_roll=(-3.5 if _f else -1.5) * flare,
                spine_pitch=(7.5 if _f else 9.5) + 4.5 * flare - 4.0 * k_both,
                spine_yaw=-10.0 * flare,
                head_yaw=-14.0 * flare,
                head_pitch=-4.0,
                head_roll=(-3.5 if _f else 0.0) * flare,
                l_leg_dir=rot_z(l_leg_loc, yaw),
                l_shin_dir=rot_z(l_shin_loc, yaw),
                l_foot_dir=rot_z(l_foot_loc, yaw),
                r_leg_dir=rot_z(r_leg_loc, yaw),
                r_shin_dir=rot_z(r_shin_loc, yaw),
                r_foot_dir=rot_z(r_foot_loc, yaw),
                l_arm_dir=rot_z(l_arm_loc, yaw),
                l_fore_dir=rot_z(l_fore_loc, yaw),
                l_hand_dir=rot_z(l_hand_loc, yaw),
                l_roll=14.0 * (1.0 - flare),
                r_arm_dir=rot_z(r_arm_loc, yaw),
                r_fore_dir=rot_z(r_fore_loc, yaw),
                r_hand_dir=rot_z(r_hand_loc, yaw),
                r_roll=-14.0 * (1.0 - flare),
                l_fingers="weapon_grip",
                r_fingers="weapon_grip",
            )

        F.export_class_anim_clip(f"WeaponAnim_DualPistol_Spin_{sfx}", 36, False, dual_spin_fn)


def build_all_weapon_fire_combos():
    src_rifle = sample_source_fbx_poses("Rifle_Fire")
    src_pistol = sample_source_fbx_poses("Pistol_Fire")
    src_bow = sample_source_fbx_poses("Bow_Shoot")

    build_rifle_variants(src_rifle)
    build_pistol_variants(src_pistol)
    build_bow_variants(src_bow)
    build_dualpistol_variants()
    print("=== All 16 M2-c WeaponAnim_* ranged/bow combo FBXs & .meta exported! ===")


# ======================================================================================
# CYCLES CPU QA CONTACT SHEET (use_denoising=False) — ALL 16 M/F CLIPS AT APEX FRAMES
# ======================================================================================

def render_qa_sheet():
    os.makedirs(QA_DIR, exist_ok=True)
    tmp_dir = os.path.join(QA_DIR, "_tmp_weapon_combos")
    os.makedirs(tmp_dir, exist_ok=True)

    # 16 panels: top 2 rows = Male (8 clips), bottom 2 rows = Female (8 clips)
    specs = [
        ("Avatar_M01", "WeaponAnim_Rifle_Burst_M",       12, "w2r_t3_rifle_pulso_pesado.fbx", None, (0.35, 0.85, 1.00), "Rifle Burst (M · f12)",       (80, 196, 255)),
        ("Avatar_M01", "WeaponAnim_Rifle_Snipe_M",       23, "w2r_t3_rifle_pulso_pesado.fbx", None, (0.35, 0.85, 1.00), "Rifle Snipe (M · f23)",       (80, 196, 255)),
        ("Avatar_M04", "WeaponAnim_Pistol_Snap_M",       13, "w1r_t1_pistola_pulso.fbx",      None, (1.00, 0.78, 0.32), "Pistol Snap (M · f13)",       (250, 190, 72)),
        ("Avatar_M04", "WeaponAnim_Pistol_Fan_M",        19, "w1r_t1_pistola_pulso.fbx",      None, (1.00, 0.78, 0.32), "Pistol Fan (M · f19)",        (250, 190, 72)),
        ("Avatar_M02", "WeaponAnim_DualPistol_Cross_M",  14, "w1r_t1_pistola_pulso.fbx",      "w1r_t1_pistola_pulso.fbx", (0.88, 0.44, 1.00), "DualPistol Cross (M · f14)", (200, 120, 255)),
        ("Avatar_M02", "WeaponAnim_DualPistol_Spin_M",   16, "w1r_t1_pistola_pulso.fbx",      "w1r_t1_pistola_pulso.fbx", (0.88, 0.44, 1.00), "DualPistol Spin (M · f16)",  (200, 120, 255)),
        ("Avatar_M05", "WeaponAnim_Bow_RapidShot_M",     16, None, "w2r_t5_arco_nebula_eterna.fbx", (0.36, 0.96, 0.78), "Bow RapidShot (M · f16)",     (72, 226, 168)),
        ("Avatar_M05", "WeaponAnim_Bow_PowerShot_M",     35, None, "w2r_t5_arco_nebula_eterna.fbx", (0.36, 0.96, 0.78), "Bow PowerShot (M · f35)",     (72, 226, 168)),

        ("Avatar_F02", "WeaponAnim_Rifle_Burst_F",       12, "w2r_t3_rifle_pulso_pesado.fbx", None, (0.35, 0.85, 1.00), "Rifle Burst (F · f12)",       (80, 196, 255)),
        ("Avatar_F02", "WeaponAnim_Rifle_Snipe_F",       23, "w2r_t3_rifle_pulso_pesado.fbx", None, (0.35, 0.85, 1.00), "Rifle Snipe (F · f23)",       (80, 196, 255)),
        ("Avatar_F03", "WeaponAnim_Pistol_Snap_F",       13, "w1r_t1_pistola_pulso.fbx",      None, (1.00, 0.78, 0.32), "Pistol Snap (F · f13)",       (250, 190, 72)),
        ("Avatar_F03", "WeaponAnim_Pistol_Fan_F",        19, "w1r_t1_pistola_pulso.fbx",      None, (1.00, 0.78, 0.32), "Pistol Fan (F · f19)",        (250, 190, 72)),
        ("Avatar_F04", "WeaponAnim_DualPistol_Cross_F",  14, "w1r_t1_pistola_pulso.fbx",      "w1r_t1_pistola_pulso.fbx", (0.88, 0.44, 1.00), "DualPistol Cross (F · f14)", (200, 120, 255)),
        ("Avatar_F04", "WeaponAnim_DualPistol_Spin_F",   16, "w1r_t1_pistola_pulso.fbx",      "w1r_t1_pistola_pulso.fbx", (0.88, 0.44, 1.00), "DualPistol Spin (F · f16)",  (200, 120, 255)),
        ("Avatar_F01", "WeaponAnim_Bow_RapidShot_F",     16, None, "w2r_t5_arco_nebula_eterna.fbx", (0.36, 0.96, 0.78), "Bow RapidShot (F · f16)",     (72, 226, 168)),
        ("Avatar_F01", "WeaponAnim_Bow_PowerShot_F",     35, None, "w2r_t5_arco_nebula_eterna.fbx", (0.36, 0.96, 0.78), "Bow PowerShot (F · f35)",     (72, 226, 168)),
    ]

    panels = []
    for idx, (av, clip, frame_n, r_wpn, l_wpn, tint, label, accent) in enumerate(specs):
        bpy.ops.wm.read_factory_settings(use_empty=True)
        F._setup_cycles_studio(res_x=360, res_y=460, samples=16)
        bpy.ops.import_scene.fbx(filepath=os.path.join(AVATAR_DIR, f"{av}.fbx"))
        arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
        me = next(o for o in bpy.data.objects if o.type == "MESH")
        F._apply_avatar_texture(me, av)
        F._apply_anim_frame_to_avatar(arm, os.path.join(ANIM_DIR, f"{clip}.fbx"), frame_n)
        if r_wpn:
            F._attach_weapon_to_hand(arm, r_wpn, side="Right", scale=0.72, tint=tint, is_shield=False)
        if l_wpn:
            F._attach_weapon_to_hand(arm, l_wpn, side="Left", scale=0.72, tint=tint, is_shield=False)

        F._set_camera_lookat((1.12, -2.70, 1.38), (0.0, 0.0, 0.94), lens=42.0)
        out_p = os.path.join(tmp_dir, f"wc_{idx:02d}.png")
        F._render_panel(out_p)
        panels.append((out_p, label, accent))

    out_sheet = os.path.join(QA_DIR, "m2_weapon_fire_combos_sheet.png")
    F._stitch_sheet(
        panels, 4, 4,
        "M2-c QA · 16 RANGED & BOW WEAPON COMBO CLIPS (MALE & FEMALE · CYCLES CPU)",
        out_sheet,
    )


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else ["--all"]
    run_all = "--all" in argv
    if run_all or "--build" in argv:
        build_all_weapon_fire_combos()
    if run_all or "--render-qa" in argv:
        render_qa_sheet()


if __name__ == "__main__":
    main()
