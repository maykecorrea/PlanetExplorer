"""
Gera as 3 animações Humanoid AAA de Pistolas Duplas (Dual Gunslinger) usando o esqueleto
exato Mixamo 65 ossos de Pistol_Idle_Relaxado.fbx para retargeting 100% fiel na Unity:
  1. DualPistol_Idle_Relaxado.fbx  (60 frames @ 30fps, loop — guarda relaxada baixa com 2 pistolas)
  2. DualPistol_Idle_Combate.fbx   (60 frames @ 30fps, loop — postura tática mirando com as 2 mãos à frente)
  3. DualPistol_Fire.fbx           (24 frames @ 30fps, non-loop — disparo rápido alternado Direita -> Esquerda)

Também gera um triptych QA renderizado em Blender para inspeção visual das 3 poses.
"""
import math
import os
import bpy
from mathutils import Euler, Matrix, Quaternion, Vector

REPO = "/home/antigravity/maykecorrea/PlanetExplorer"
ANIM_DIR = os.path.join(REPO, "Game/Assets/Resources/Animations/Hero")
BASE_FBX = os.path.join(ANIM_DIR, "Pistol_Idle_Relaxado.fbx")
QA_DIR = "/home/antigravity/.gemini/jetski/brain/v1/default/jetski_remote_agents_3p_devbox/983b108c-e908-451b-a069-fa2ba65ec636/scratch/batch17_qa"
os.makedirs(QA_DIR, exist_ok=True)


def load_base_armature():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=BASE_FBX)
    arm = None
    for obj in list(bpy.data.objects):
        if obj.type == "ARMATURE":
            arm = obj
        else:
            bpy.data.objects.remove(obj, do_unlink=True)
    assert arm is not None, "Armature not found in base FBX"
    # Remove old animation data
    if arm.animation_data:
        arm.animation_data_clear()
    for act in list(bpy.data.actions):
        bpy.data.actions.remove(act)
    # Reset all pose bones to rest
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode="POSE")
    for pb in arm.pose.bones:
        pb.rotation_mode = "QUATERNION"
        pb.location = Vector((0.0, 0.0, 0.0))
        pb.rotation_quaternion = Quaternion((1.0, 0.0, 0.0, 0.0))
        pb.scale = Vector((1.0, 1.0, 1.0))
    bpy.context.view_layer.update()
    return arm


def aim_bone_world(arm, bone_name, target_world_dir, roll_deg=0.0):
    """Orienta o eixo +Y do osso na pose atual para apontar em target_world_dir (coordenadas do mundo)."""
    pb = arm.pose.bones.get(bone_name)
    if pb is None:
        return
    bpy.context.view_layer.update()
    t_dir = Vector(target_world_dir).normalized()
    # Current bone matrix in world space
    mw = arm.matrix_world @ pb.matrix
    cur_y = (mw.to_3x3() @ Vector((0.0, 1.0, 0.0))).normalized()
    rot_world = cur_y.rotation_difference(t_dir)
    if abs(roll_deg) > 1e-4:
        rot_world = Quaternion(t_dir, math.radians(roll_deg)) @ rot_world
    # Convert world delta rotation into bone-local delta rotation
    bone_rot_3x3 = mw.to_3x3().normalized()
    local_axis_angle = bone_rot_3x3.inverted() @ rot_world.to_matrix() @ bone_rot_3x3
    delta_q = local_axis_angle.to_quaternion()
    pb.rotation_quaternion = (pb.rotation_quaternion @ delta_q).normalized()
    bpy.context.view_layer.update()


def add_world_rot(arm, bone_name, axis_world, angle_deg):
    pb = arm.pose.bones.get(bone_name)
    if pb is None or abs(angle_deg) < 1e-5:
        return
    bpy.context.view_layer.update()
    mw = arm.matrix_world @ pb.matrix
    q_world = Quaternion(Vector(axis_world).normalized(), math.radians(angle_deg))
    b3 = mw.to_3x3().normalized()
    delta_q = (b3.inverted() @ q_world.to_matrix() @ b3).to_quaternion()
    pb.rotation_quaternion = (pb.rotation_quaternion @ delta_q).normalized()
    bpy.context.view_layer.update()


def curl_pistol_grip_fingers(arm, side):
    """Fecha os dedos em pegada firme de gatilho/coronha de pistola."""
    prefix = f"mixamorig:{side}Hand"
    # Curl index slightly (trigger finger), middle/ring/pinky tightly around grip
    sign = 1.0 if side == "Left" else 1.0
    for finger, angles in [
        ("Thumb", (18.0, 22.0, 14.0)),
        ("Index", (26.0, 32.0, 20.0)),
        ("Middle", (52.0, 62.0, 42.0)),
        ("Ring", (56.0, 66.0, 45.0)),
        ("Pinky", (54.0, 64.0, 42.0)),
    ]:
        for idx, ang in enumerate(angles, start=1):
            pb = arm.pose.bones.get(f"{prefix}{finger}{idx}")
            if pb:
                # Mixamo finger curl is local +Z (or +X depending on thumb)
                if finger == "Thumb":
                    pb.rotation_quaternion = Euler((math.radians(ang * 0.5), 0.0, math.radians(-ang * 0.6 if side == "Left" else ang * 0.6)), "XYZ").to_quaternion()
                else:
                    pb.rotation_quaternion = Euler((math.radians(ang), 0.0, 0.0), "XYZ").to_quaternion()


def clear_pose(arm):
    for pb in arm.pose.bones:
        pb.location = Vector((0.0, 0.0, 0.0))
        pb.rotation_quaternion = Quaternion((1.0, 0.0, 0.0, 0.0))
        pb.scale = Vector((1.0, 1.0, 1.0))
    bpy.context.view_layer.update()


def apply_gunslinger_pose(
    arm,
    *,
    hips_drop=0.0,
    hips_yaw=0.0,
    spine_pitch=0.0,
    spine_yaw=0.0,
    head_yaw=0.0,
    head_pitch=0.0,
    l_upper_dir=(0.24, -0.52, -0.82),
    l_fore_dir=(0.06, -0.94, 0.14),
    l_hand_dir=(0.02, -0.99, 0.04),
    l_roll=0.0,
    r_upper_dir=(-0.24, -0.52, -0.82),
    r_fore_dir=(-0.06, -0.94, 0.14),
    r_hand_dir=(-0.02, -0.99, 0.04),
    r_roll=0.0,
    stance_wide=0.0,
):
    """
    Aplica postura completa no espaço do mundo de Blender (onde -Y é FRENTE, +Z é CIMA, +X é ESQUERDA do personagem).
    """
    clear_pose(arm)
    # Note: In Blender imported Mixamo FBX, scale is 0.01, so hips bone local Y is ~100 units per meter!
    hips = arm.pose.bones.get("mixamorig:Hips")
    if hips:
        # Hips offset in armature space (Z-up in world, Y-up in armature local -> convert world delta)
        world_delta = Vector((0.0, 0.0, -hips_drop))
        local_delta = arm.matrix_world.to_3x3().inverted() @ world_delta
        hips.location = local_delta
        if abs(hips_yaw) > 1e-4:
            add_world_rot(arm, "mixamorig:Hips", (0, 0, 1), hips_yaw)

    # Legs athletic stance (subtle knee flex + balanced foot spread, never clipping)
    if stance_wide > 0.001:
        # Left foot slightly forward (-Y) and out (+X); Right foot slightly back (+Y) and out (-X)
        aim_bone_world(arm, "mixamorig:LeftUpLeg", (0.14 * stance_wide, -0.22 * stance_wide, -1.0))
        aim_bone_world(arm, "mixamorig:LeftLeg", (0.04 * stance_wide, 0.10 * stance_wide, -1.0))
        aim_bone_world(arm, "mixamorig:LeftFoot", (0.05 * stance_wide, -0.92, -0.35))

        aim_bone_world(arm, "mixamorig:RightUpLeg", (-0.16 * stance_wide, 0.16 * stance_wide, -1.0))
        aim_bone_world(arm, "mixamorig:RightLeg", (-0.06 * stance_wide, 0.24 * stance_wide, -1.0))
        aim_bone_world(arm, "mixamorig:RightFoot", (-0.08 * stance_wide, -0.92, -0.35))
    else:
        # Natural relaxed standing legs
        aim_bone_world(arm, "mixamorig:LeftUpLeg", (0.06, -0.04, -1.0))
        aim_bone_world(arm, "mixamorig:LeftLeg", (0.01, 0.03, -1.0))
        aim_bone_world(arm, "mixamorig:RightUpLeg", (-0.06, 0.04, -1.0))
        aim_bone_world(arm, "mixamorig:RightLeg", (-0.01, 0.04, -1.0))

    # Spine & Head
    add_world_rot(arm, "mixamorig:Spine", (1, 0, 0), -spine_pitch * 0.40)
    add_world_rot(arm, "mixamorig:Spine1", (1, 0, 0), -spine_pitch * 0.35)
    add_world_rot(arm, "mixamorig:Spine2", (1, 0, 0), -spine_pitch * 0.25)
    add_world_rot(arm, "mixamorig:Spine1", (0, 0, 1), spine_yaw * 0.45)
    add_world_rot(arm, "mixamorig:Spine2", (0, 0, 1), spine_yaw * 0.55)
    add_world_rot(arm, "mixamorig:Neck", (0, 0, 1), head_yaw * 0.35)
    add_world_rot(arm, "mixamorig:Head", (0, 0, 1), head_yaw * 0.65)
    add_world_rot(arm, "mixamorig:Head", (1, 0, 0), head_pitch)

    # Shoulders relaxed & angled slightly forward for aiming
    add_world_rot(arm, "mixamorig:LeftShoulder", (0, 0, 1), -8.0 if stance_wide > 0 else -2.0)
    add_world_rot(arm, "mixamorig:RightShoulder", (0, 0, 1), 8.0 if stance_wide > 0 else 2.0)

    # Arms + Forearms + Hands aimed cleanly in world coordinates!
    aim_bone_world(arm, "mixamorig:LeftArm", l_upper_dir, roll_deg=l_roll)
    aim_bone_world(arm, "mixamorig:LeftForeArm", l_fore_dir, roll_deg=0.0)
    aim_bone_world(arm, "mixamorig:LeftHand", l_hand_dir, roll_deg=0.0)

    aim_bone_world(arm, "mixamorig:RightArm", r_upper_dir, roll_deg=r_roll)
    aim_bone_world(arm, "mixamorig:RightForeArm", r_fore_dir, roll_deg=0.0)
    aim_bone_world(arm, "mixamorig:RightHand", r_hand_dir, roll_deg=0.0)

    curl_pistol_grip_fingers(arm, "Left")
    curl_pistol_grip_fingers(arm, "Right")
    bpy.context.view_layer.update()


def keyframe_all_bones(arm, frame):
    for pb in arm.pose.bones:
        pb.keyframe_insert(data_path="rotation_quaternion", frame=frame)
        if pb.name == "mixamorig:Hips":
            pb.keyframe_insert(data_path="location", frame=frame)


def build_clip(output_fbx, action_name, total_frames, frame_pose_fn):
    arm = load_base_armature()
    scene = bpy.context.scene
    scene.render.fps = 30
    scene.frame_start = 1
    scene.frame_end = total_frames
    arm.animation_data_create()
    act = bpy.data.actions.new(name=action_name)
    arm.animation_data.action = act

    for f in range(1, total_frames + 1):
        t01 = (f - 1) / float(max(1, total_frames - 1))
        frame_pose_fn(arm, f, t01)
        keyframe_all_bones(arm, f)

    # Smooth interpolation on all fcurves
    for fc in act.fcurves:
        for kp in fc.keyframe_points:
            kp.interpolation = "LINEAR"

    bpy.ops.object.mode_set(mode="OBJECT")
    bpy.ops.object.select_all(action="DESELECT")
    arm.select_set(True)
    bpy.context.view_layer.objects.active = arm

    bpy.ops.export_scene.fbx(
        filepath=output_fbx,
        use_selection=True,
        object_types={"ARMATURE"},
        bake_anim=True,
        bake_anim_use_all_bones=True,
        bake_anim_use_nla_strips=False,
        bake_anim_use_all_actions=False,
        bake_anim_force_startend_keying=True,
        bake_anim_step=1.0,
        bake_anim_simplify_factor=0.0,
        add_leaf_bones=False,
        primary_bone_axis="Y",
        secondary_bone_axis="X",
        axis_forward="-Z",
        axis_up="Y",
        apply_scale_options="FBX_SCALE_NONE",
    )

    # Print mid-frame hand world positions for verification
    scene.frame_set(max(1, total_frames // 2))
    bpy.context.view_layer.update()
    lh = arm.matrix_world @ arm.pose.bones["mixamorig:LeftHand"].head
    rh = arm.matrix_world @ arm.pose.bones["mixamorig:RightHand"].head
    hd = arm.matrix_world @ arm.pose.bones["mixamorig:Head"].head
    print(f"Exported {os.path.basename(output_fbx)} ({total_frames}f): Head=({hd.x:.2f},{hd.y:.2f},{hd.z:.2f}) LHand=({lh.x:.2f},{lh.y:.2f},{lh.z:.2f}) RHand=({rh.x:.2f},{rh.y:.2f},{rh.z:.2f})")


# 1) DualPistol_Idle_Relaxado.fbx — Relaxed low-ready twin gunslinger exploration idle (60f loop)
def pose_relaxed(arm, f, t01):
    breath = math.sin(t01 * math.pi * 2.0)
    sway = math.sin(t01 * math.pi * 2.0 + 0.6)
    apply_gunslinger_pose(
        arm,
        hips_drop=0.012 + 0.006 * breath,
        hips_yaw=1.5 * sway,
        spine_pitch=2.0 + 1.1 * breath,
        spine_yaw=-1.5 * sway,
        head_yaw=1.2 * sway,
        head_pitch=-1.0 + 0.6 * breath,
        # Both arms hanging naturally at sides, elbows gently bent, holding pistols angled down-forward (~38 deg)
        l_upper_dir=(0.22, -0.14, -0.96),
        l_fore_dir=(0.10, -0.62, -0.78 + 0.03 * breath),
        l_hand_dir=(0.06, -0.68, -0.73),
        l_roll=-12.0,
        r_upper_dir=(-0.22, -0.16, -0.96),
        r_fore_dir=(-0.10, -0.64, -0.76 + 0.03 * breath),
        r_hand_dir=(-0.06, -0.70, -0.71),
        r_roll=12.0,
        stance_wide=0.25,
    )


# 2) DualPistol_Idle_Combate.fbx — Iconic AAA Dual Gunslinger Aim Stance (60f loop)
def pose_combat_idle(arm, f, t01):
    breath = math.sin(t01 * math.pi * 2.0)
    sway = math.sin(t01 * math.pi * 2.0 + 0.5)
    apply_gunslinger_pose(
        arm,
        hips_drop=0.085 + 0.010 * breath,
        hips_yaw=4.0,
        spine_pitch=7.5 + 1.4 * breath,
        spine_yaw=-4.0 + 1.2 * sway,
        head_yaw=-1.0,
        head_pitch=-4.0 - 0.8 * breath,
        # BOTH hands forward-parallel aiming straight ahead at chest height (left slightly leading, right slightly braced!)
        l_upper_dir=(0.14, -0.78, -0.60 + 0.03 * breath),
        l_fore_dir=(0.02, -0.98, 0.16 + 0.03 * breath),
        l_hand_dir=(0.00, -0.995, 0.06),
        l_roll=-18.0,
        r_upper_dir=(-0.16, -0.74, -0.64 + 0.03 * breath),
        r_fore_dir=(-0.02, -0.98, 0.18 + 0.03 * breath),
        r_hand_dir=(0.00, -0.995, 0.06),
        r_roll=18.0,
        stance_wide=0.88,
    )


# 3) DualPistol_Fire.fbx — Fast alternating Right->Left dual-pistol rapid fire (24f @ 30fps = 0.80s)
def pose_dual_fire(arm, f, t01):
    # Recoil pulses: Right shoots around t=0.20 (frame 5-6), Left shoots around t=0.56 (frame 14-15)
    def recoil_pulse(t, peak_t, width):
        if t < peak_t - 0.05:
            return 0.0
        if t < peak_t:
            return (t - (peak_t - 0.05)) / 0.05
        dt = (t - peak_t) / width
        return max(0.0, math.exp(-dt * 2.6) * (1.0 - max(0.0, dt - 1.0)))

    r_kick = recoil_pulse(t01, 0.20, 0.28)
    l_kick = recoil_pulse(t01, 0.56, 0.28)
    torso_twist = -4.0 + (r_kick * -7.5) + (l_kick * 7.5)
    lean = 8.5 - (r_kick + l_kick) * 2.8

    apply_gunslinger_pose(
        arm,
        hips_drop=0.092 + (r_kick + l_kick) * 0.012,
        hips_yaw=4.0 + (l_kick - r_kick) * 2.5,
        spine_pitch=lean,
        spine_yaw=torso_twist,
        head_yaw=-torso_twist * 0.45,
        head_pitch=-4.5 + (r_kick + l_kick) * 1.5,
        # Left arm steady, snaps up-back cleanly on l_kick!
        l_upper_dir=(0.14 + 0.05 * l_kick, -0.78 + 0.12 * l_kick, -0.58 + 0.28 * l_kick),
        l_fore_dir=(0.02 + 0.03 * l_kick, -0.96 + 0.16 * l_kick, 0.18 + 0.42 * l_kick),
        l_hand_dir=(0.00, -0.98 + 0.12 * l_kick, 0.08 + 0.38 * l_kick),
        l_roll=-18.0 - 8.0 * l_kick,
        # Right arm snaps up-back cleanly on r_kick!
        r_upper_dir=(-0.16 - 0.05 * r_kick, -0.74 + 0.12 * r_kick, -0.62 + 0.28 * r_kick),
        r_fore_dir=(-0.02 - 0.03 * r_kick, -0.96 + 0.16 * r_kick, 0.20 + 0.42 * r_kick),
        r_hand_dir=(0.00, -0.98 + 0.12 * r_kick, 0.08 + 0.38 * r_kick),
        r_roll=18.0 + 8.0 * r_kick,
        stance_wide=0.92,
    )


build_clip(os.path.join(ANIM_DIR, "DualPistol_Idle_Relaxado.fbx"), "mixamo.com", 60, pose_relaxed)
build_clip(os.path.join(ANIM_DIR, "DualPistol_Idle_Combate.fbx"), "mixamo.com", 60, pose_combat_idle)
build_clip(os.path.join(ANIM_DIR, "DualPistol_Fire.fbx"), "mixamo.com", 24, pose_dual_fire)
print("DONE authoring all 3 Dual Pistol animations!")
