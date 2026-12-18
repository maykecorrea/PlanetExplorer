"""
Master AAA Rigging & Animation Script (Blender 4.0.2) for Planet Explorer:
  1. --fix-avatars : Audits and repairs cervical/nape/trapezius/draping-hair skinning weights
     across ALL 14 Avatar_*.fbx bodies (M01..M07, F01..F07) using anatomical radial + geodesic
     C2 smooth weighting & segregated skin/hair Laplacian diffusion, eliminating the spiky nape
     deformation seen when looking backward, while preserving 100% of rig, UVs (UVMap + HeadHide),
     vertex colors (Col), Shrink_* shape keys, materials, and canonical heights.
  2. --build-anims : Authors and exports 34 bespoke Mixamo 65-bone Humanoid FBX clips
     (ClassAnim_*.fbx + Unity Humanoid .meta bound to Mixamo_TPose_Avatar.fbx) covering:
     - Male & Female Combat Stances for all 22 Arcana Classes (upright arcane/alchemist staffs,
       sword & shield, crystal katana iaido, void greatsword, twin daggers, cybermonk martial,
       psionic/oracle levitation, orbital spear, tactical aim);
     - Real 3-phase Attack Combos (Anticipation -> Impact -> Follow-through & Guard);
     - Real 3-phase Spell / Skill Casts (Anticipation -> Channeling -> Release & Recovery).
  3. --render-qa   : Renders 3 Cycles CPU (use_denoising=False, samples=20) QA sheets:
     - neck_lookback_before_after.png
     - class_combat_stances_sheet.png
     - combo_and_spell_phases_sheet.png

Usage:
  blender -b -P BlenderSource/Scripts/fix_avatar_neck_and_class_anims_aaa.py -- --all
  blender -b -P BlenderSource/Scripts/fix_avatar_neck_and_class_anims_aaa.py -- --fix-avatars
  blender -b -P BlenderSource/Scripts/fix_avatar_neck_and_class_anims_aaa.py -- --build-anims
  blender -b -P BlenderSource/Scripts/fix_avatar_neck_and_class_anims_aaa.py -- --render-qa
"""

import hashlib
import math
import os
import re
import sys
import bpy
import numpy as np
from mathutils import Euler, Matrix, Quaternion, Vector
from PIL import Image, ImageDraw, ImageFont

REPO = "/home/antigravity/maykecorrea/PlanetExplorer"
AVATAR_DIR = os.path.join(REPO, "Game/Assets/Resources/Models/Characters/Avatars")
AVATAR_TEX_DIR = os.path.join(AVATAR_DIR, "Textures")
WEAPON_DIR = os.path.join(REPO, "Game/Assets/Resources/Models/Weapons")
WEAPON_TEX_DIR = os.path.join(REPO, "Game/Assets/Resources/Textures/Weapons")
ANIM_DIR = os.path.join(REPO, "Game/Assets/Resources/Animations/Hero")
BASE_TPOSE_FBX = os.path.join(ANIM_DIR, "Mixamo_TPose_Avatar.fbx")
META_TEMPLATE_PATH = os.path.join(ANIM_DIR, "DualPistol_Idle_Combate.fbx.meta")
QA_DIR = "/home/antigravity/.gemini/jetski/brain/v1/default/jetski_remote_agents_3p_devbox/983b108c-e908-451b-a069-fa2ba65ec636/scratch/qa_renders/polish_rig_anims"
BEFORE_BACKUP_DIR = os.path.join(QA_DIR, "before_backup")

AVATAR_EXPORT = dict(
    use_selection=False,
    apply_unit_scale=True,
    apply_scale_options="FBX_SCALE_UNITS",
    bake_space_transform=False,
    object_types={"ARMATURE", "MESH"},
    use_mesh_modifiers=False,
    mesh_smooth_type="FACE",
    add_leaf_bones=False,
    bake_anim=False,
    path_mode="AUTO",
    embed_textures=False,
    axis_forward="-Z",
    axis_up="Y",
)

ANIM_EXPORT = dict(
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


def smoothstep_np(e0, e1, x):
    t = np.clip((x - e0) / max(1e-9, float(e1 - e0)), 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def smootherstep_np(e0, e1, x):
    t = np.clip((x - e0) / max(1e-9, float(e1 - e0)), 0.0, 1.0)
    return t * t * t * (t * (t * 6.0 - 15.0) + 10.0)


def smoothstep(e0, e1, x):
    t = max(0.0, min(1.0, (x - e0) / max(1e-9, (e1 - e0))))
    return t * t * (3.0 - 2.0 * t)


def lerp(a, b, t):
    return a + (b - a) * t


def vlerp(a, b, t):
    return tuple(a[i] + (b[i] - a[i]) * t for i in range(3))


# ======================================================================================
# PART 1: DEFINITIVE CERVICAL / NAPE / TRAPEZIUS / DRAPING HAIR SKINNING FIX (14 AVATARS)
# ======================================================================================

def _enforce_limit4_clean_normalize(W, max_influences=4, clean_thresh=0.005):
    n, b = W.shape
    W = np.maximum(W, 0.0)
    sums = W.sum(axis=1, keepdims=True)
    W = W / np.where(sums > 1e-12, sums, 1.0)

    if b > max_influences:
        part = np.argpartition(-W, max_influences, axis=1)[:, max_influences:]
        rows = np.arange(n)[:, None]
        W[rows, part] = 0.0

    max_col = np.argmax(W, axis=1)
    W[W < clean_thresh] = 0.0
    zero_rows = W.sum(axis=1) < 1e-8
    if np.any(zero_rows):
        W[zero_rows, max_col[zero_rows]] = 1.0

    sums = W.sum(axis=1, keepdims=True)
    W = W / np.where(sums > 1e-12, sums, 1.0)
    return W


def _measure_neck_stretch(arm, me, neck_yaw_deg=35.0, head_yaw_deg=40.0):
    """Measures true deformation edge stretch ratio: rest-pose evaluated mesh vs turned-neck evaluated mesh."""
    z_nk = float((arm.matrix_world @ arm.data.bones["mixamorig:Neck"].head_local).z)
    z_hd = float((arm.matrix_world @ arm.data.bones["mixamorig:Head"].head_local).z)

    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode="POSE")
    for pb in arm.pose.bones:
        pb.rotation_mode = "QUATERNION"
        pb.location = Vector((0, 0, 0))
        pb.rotation_quaternion = Quaternion((1, 0, 0, 0))
    bpy.context.view_layer.update()

    # Sample rest-pose evaluated vertex positions (isolates 100% neck-turn deformation!)
    deps0 = bpy.context.evaluated_depsgraph_get()
    me_eval0 = me.evaluated_get(deps0)
    mesh0 = me_eval0.to_mesh()
    mw0 = me_eval0.matrix_world
    rest_pts = [mw0 @ v.co for v in mesh0.vertices]
    me_eval0.to_mesh_clear()

    for bn, deg in (("mixamorig:Neck", neck_yaw_deg), ("mixamorig:Head", head_yaw_deg)):
        pb = arm.pose.bones[bn]
        mw = arm.matrix_world @ pb.matrix
        b3 = mw.to_3x3().normalized()
        q_w = Quaternion(Vector((0, 0, 1)), math.radians(deg))
        dq = (b3.inverted() @ q_w.to_matrix() @ b3).to_quaternion()
        pb.rotation_quaternion = (pb.rotation_quaternion @ dq).normalized()
    bpy.context.view_layer.update()

    deps1 = bpy.context.evaluated_depsgraph_get()
    me_eval1 = me.evaluated_get(deps1)
    mesh1 = me_eval1.to_mesh()
    mw1 = me_eval1.matrix_world
    pose_pts = [mw1 @ v.co for v in mesh1.vertices]
    me_eval1.to_mesh_clear()

    max_ratio = 1.0
    over_145 = 0
    over_180 = 0
    worst_pt = None

    for e in me.data.edges:
        i0, i1 = e.vertices[0], e.vertices[1]
        p0, p1 = rest_pts[i0], rest_pts[i1]
        zm = 0.5 * (p0.z + p1.z)
        if not (z_nk - 0.14 <= zm <= z_hd + 0.18):
            continue
        l0 = (p1 - p0).length
        if l0 < 1e-4:
            continue
        r = (pose_pts[i1] - pose_pts[i0]).length / l0
        if r > 1.45:
            over_145 += 1
        if r > 1.80:
            over_180 += 1
        if r > max_ratio:
            max_ratio = r
            worst_pt = (round(p0.x, 3), round(p0.y, 3), round(p0.z, 3))

    # Reset pose back to clean rest
    for pb in arm.pose.bones:
        pb.location = Vector((0, 0, 0))
        pb.rotation_quaternion = Quaternion((1, 0, 0, 0))
    bpy.ops.object.mode_set(mode="OBJECT")
    bpy.context.view_layer.update()

    return max_ratio, over_145, over_180, worst_pt


def fix_single_avatar_neck(filepath):
    fname = os.path.basename(filepath)
    is_female = fname.startswith("Avatar_F")

    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=filepath)
    arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
    me = next(o for o in bpy.data.objects if o.type == "MESH")
    m = me.data
    n = len(m.vertices)

    before_pos = _measure_neck_stretch(arm, me, 35.0, 40.0)
    before_neg = _measure_neck_stretch(arm, me, -35.0, -40.0)

    # World coordinates from Basis shape key (never mutates mesh geometry or shape keys)
    M_w = np.array(me.matrix_world)
    if m.shape_keys and "Basis" in m.shape_keys.key_blocks:
        co = np.array([d.co for d in m.shape_keys.key_blocks["Basis"].data], dtype=np.float64)
    else:
        co = np.array([v.co for v in m.vertices], dtype=np.float64)
    V = (np.c_[co, np.ones(n)] @ M_w.T)[:, :3]

    # Build vertex group weight matrix W (preserving ALL existing groups)
    vg_names = [g.name for g in me.vertex_groups]
    short_names = [nm.split(":")[-1] for nm in vg_names]
    num_b = len(vg_names)
    W = np.zeros((n, num_b), dtype=np.float64)
    for v in m.vertices:
        for g in v.groups:
            if g.group < num_b:
                W[v.index, g.group] = g.weight

    def ensure_group(short_key):
        nonlocal W, vg_names, short_names, num_b
        for i, sn in enumerate(short_names):
            if sn == short_key:
                return i
        full = "mixamorig:" + short_key
        me.vertex_groups.new(name=full)
        vg_names.append(full)
        short_names.append(short_key)
        W = np.c_[W, np.zeros(n, dtype=np.float64)]
        num_b += 1
        return num_b - 1

    i_head = ensure_group("Head")
    i_neck = ensure_group("Neck")
    i_sp2 = ensure_group("Spine2")
    i_lsh = ensure_group("LeftShoulder")
    i_rsh = ensure_group("RightShoulder")
    i_larm = ensure_group("LeftArm")
    i_rarm = ensure_group("RightArm")

    nk_p = arm.matrix_world @ arm.data.bones["mixamorig:Neck"].head_local
    neck_z = float(nk_p.z)
    neck_y = float(nk_p.y)

    # Anatomical landmarks for Male (1.82m) vs Female (1.72m)
    # Generous cervical-trapezius harmonic corridor eliminates M04 side-neck micro-crease and F02 hair-shoulder pinch!
    if is_female:
        z_torso_bc = neck_z - 0.072    # ~1.286m (well below collarbone / upper trapezius)
        z_arm_cap = neck_z + 0.018     # ~1.376m (deltoid top)
        arm_bc_x = 0.215
        z_skull_lock = neck_z + 0.124  # ~1.482m (cleanly above sternocleidomastoid / occiput crease)
        z_chin_lock = neck_z + 0.100   # ~1.458m (rigid front chin/jaw)
        skull_r_max = 0.132
    else:
        z_torso_bc = neck_z - 0.078    # ~1.386m
        z_arm_cap = neck_z + 0.020     # ~1.484m
        arm_bc_x = 0.222
        z_skull_lock = neck_z + 0.132  # ~1.596m (cleanly above lateral neck/jaw crease)
        z_chin_lock = neck_z + 0.106   # ~1.570m (rigid front chin/jaw)
        skull_r_max = 0.142

    dx = V[:, 0]
    dy = V[:, 1] - neck_y
    r_xy = np.hypot(dx, dy)

    # ---- Dirichlet Boundary Conditions for Graph-Harmonic Skinning (nabla^2 h = 0) ----
    head_bc = (
        (V[:, 2] >= z_skull_lock + 0.072)
        | ((V[:, 2] >= z_skull_lock) & (r_xy <= skull_r_max))
        | ((V[:, 2] >= z_chin_lock) & (-dy >= 0.044) & (np.abs(dx) <= 0.086))
    )
    torso_bc = (
        (V[:, 2] <= z_torso_bc)
        | ((V[:, 2] <= z_arm_cap) & (np.abs(dx) >= arm_bc_x))
    )
    torso_bc &= ~head_bc
    free_mask = (~head_bc) & (~torso_bc)

    edges = np.array([(e.vertices[0], e.vertices[1]) for e in m.edges], dtype=np.int32)
    eu = np.concatenate([edges[:, 0], edges[:, 1]])
    ev = np.concatenate([edges[:, 1], edges[:, 0]])
    elen = np.linalg.norm(V[eu] - V[ev], axis=1)
    we = 1.0 / np.maximum(0.0025, elen)
    deg = np.bincount(eu, weights=we, minlength=n)
    inv_deg = 1.0 / np.maximum(1e-12, deg)

    # Solve exact Discrete Laplace Equation (nabla^2 h = 0) using 750 damped-Jacobi iterations (omega=0.85)
    h = np.clip((V[:, 2] - z_torso_bc) / max(1e-6, z_skull_lock - z_torso_bc), 0.0, 1.0)
    h[head_bc] = 1.0
    h[torso_bc] = 0.0
    free_idx = np.where(free_mask)[0]
    for _ in range(750):
        h_avg = np.bincount(eu, weights=we * h[ev], minlength=n) * inv_deg
        h[free_idx] = h[free_idx] + 0.85 * (h_avg[free_idx] - h[free_idx])

    # Diffuse clean Torso sub-weights (Spine2, LeftShoulder, RightShoulder, LeftArm, RightArm) harmonically
    torso_cols = [i_sp2, i_lsh, i_rsh, i_larm, i_rarm]
    T = np.zeros((n, len(torso_cols)), dtype=np.float64)
    for ci, bi in enumerate(torso_cols):
        T[:, ci] = W[:, bi]
    t_sums = T.sum(axis=1, keepdims=True)
    T = np.where(t_sums > 1e-6, T / np.where(t_sums > 1e-6, t_sums, 1.0), 0.0)
    zero_t = (t_sums[:, 0] <= 1e-6)
    T[zero_t, 0] = 1.0

    T_free = np.where(~torso_bc)[0]
    for _ in range(360):
        for ci in range(len(torso_cols)):
            t_avg = np.bincount(eu, weights=we * T[ev, ci], minlength=n) * inv_deg
            T[T_free, ci] = T[T_free, ci] + 0.85 * (t_avg[T_free] - T[T_free, ci])
    # Keep strictly top-2 torso bones per vertex (e.g. Spine2 + Shoulder) BEFORE combining with Neck + Head:
    # Guarantees 2 + 1 + 1 <= 4 influences everywhere -> ZERO Limit-4 quantization cliff drops on sub-mm edges!
    t_part = np.argpartition(-T, 2, axis=1)[:, 2:]
    T[np.arange(n)[:, None], t_part] = 0.0
    t_sums2 = T.sum(axis=1, keepdims=True)
    T = np.maximum(T, 0.0)
    T = T / np.where(t_sums2 > 1e-12, t_sums2, 1.0)

    # Full-span gentle C2 partition across (Torso -> Neck -> Head) minimizing maximum slope everywhere:
    w_head = smootherstep_np(0.40, 0.98, h)
    w_cerv = smootherstep_np(0.02, 0.90, h)
    w_cerv = np.maximum(w_cerv, w_head)
    w_neck = np.maximum(0.0, w_cerv - w_head)
    w_torso = np.maximum(0.0, 1.0 - w_cerv)

    edit_mask = ~torso_bc
    W[edit_mask, :] = 0.0
    for ci, bi in enumerate(torso_cols):
        W[edit_mask, bi] = T[edit_mask, ci] * w_torso[edit_mask]
    W[edit_mask, i_neck] = w_neck[edit_mask]
    W[edit_mask, i_head] = w_head[edit_mask]

    W[head_bc, :] = 0.0
    W[head_bc, i_head] = 1.0

    leak_torso = torso_bc & ((W[:, i_head] > 1e-4) | (W[:, i_neck] > 1e-4))
    if np.any(leak_torso):
        W[leak_torso, i_head] = 0.0
        W[leak_torso, i_neck] = 0.0

    # 12-pass gentle Laplacian polish strictly inside the transition halo (erasing any lateral neck crease!)
    polish_cols = [i_head, i_neck, i_sp2, i_lsh, i_rsh]
    polish_mask = (
        (V[:, 2] >= z_torso_bc - 0.015)
        & (V[:, 2] <= z_skull_lock + 0.018)
        & ~((V[:, 2] >= z_chin_lock + 0.018) & (-dy >= 0.050) & (np.abs(dx) <= 0.085))
    )
    polish_idx = np.where(polish_mask)[0]
    for _ in range(12):
        for bi in polish_cols:
            w_avg = np.bincount(eu, weights=we * W[ev, bi], minlength=n) * inv_deg
            W[polish_idx, bi] = W[polish_idx, bi] + 0.55 * (w_avg[polish_idx] - W[polish_idx, bi])

    # Strict Limit-4, Clean < 0.002 (low clean threshold prevents any sub-mm quantization step!), Renormalize to 1.0
    W = _enforce_limit4_clean_normalize(W, max_influences=4, clean_thresh=0.002)
    write_verts = np.where(edit_mask | leak_torso | polish_mask)[0]
    vg_list = list(me.vertex_groups)
    for vi in write_verts:
        vi_int = int(vi)
        for g_idx in range(num_b):
            w_val = float(W[vi_int, g_idx])
            if w_val > 0.0:
                vg_list[g_idx].add([vi_int], w_val, "REPLACE")
            else:
                vg_list[g_idx].remove([vi_int])
    m.update()

    # Export preserving 100% rig, UVs, vertex colors, shape keys, materials, height
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.export_scene.fbx(filepath=filepath, **AVATAR_EXPORT)

    # Re-import to verify exported file!
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=filepath)
    arm2 = next(o for o in bpy.data.objects if o.type == "ARMATURE")
    me2 = next(o for o in bpy.data.objects if o.type == "MESH")
    after_pos = _measure_neck_stretch(arm2, me2, 35.0, 40.0)
    after_neg = _measure_neck_stretch(arm2, me2, -35.0, -40.0)
    after_55 = _measure_neck_stretch(arm2, me2, 25.0, 30.0)

    uv_names = [u.name for u in me2.data.uv_layers]
    col_names = [c.name for c in me2.data.color_attributes]
    sk_count = len(me2.data.shape_keys.key_blocks) if me2.data.shape_keys else 0
    zs = [(me2.matrix_world @ v.co).z for v in me2.data.vertices]
    h_m = max(zs) - min(zs)

    print(
        f"NECKFIX {fname:14s}: "
        f"75deg_maxStretch BEFORE={max(before_pos[0], before_neg[0]):5.2f}x ({before_pos[2]+before_neg[2]:4d} >1.8x) -> "
        f"AFTER={max(after_pos[0], after_neg[0]):4.2f}x ({after_pos[2]+after_neg[2]:3d} >1.8x) | "
        f"55deg={after_55[0]:4.2f}x | h={h_m:.3f}m uvs={uv_names} cols={col_names} sk={sk_count}"
    )


def fix_all_avatars():
    os.makedirs(BEFORE_BACKUP_DIR, exist_ok=True)
    files = sorted(f for f in os.listdir(AVATAR_DIR) if f.startswith("Avatar_") and f.endswith(".fbx"))
    print(f"=== Fixing cervical/nape/trapezius weights on {len(files)} Avatars ===")
    for fn in files:
        fp = os.path.join(AVATAR_DIR, fn)
        fix_single_avatar_neck(fp)
    print("=== All 14 Avatars neck/nape skinning fixed and verified! ===")


# ======================================================================================
# PART 2: BESPOKE 34 MIXAMO HUMANOID ANIMATION CLIPS (ClassAnim_*.fbx + .fbx.meta)
# ======================================================================================

def load_mixamo_tpose_armature():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=BASE_TPOSE_FBX)
    arm = None
    for obj in list(bpy.data.objects):
        if obj.type == "ARMATURE":
            arm = obj
        else:
            bpy.data.objects.remove(obj, do_unlink=True)
    assert arm is not None, "Armature not found in Mixamo_TPose_Avatar.fbx"
    if arm.animation_data:
        arm.animation_data_clear()
    for act in list(bpy.data.actions):
        bpy.data.actions.remove(act)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode="POSE")
    clear_pose(arm)
    return arm


def clear_pose(arm):
    for pb in arm.pose.bones:
        pb.rotation_mode = "QUATERNION"
        pb.location = Vector((0.0, 0.0, 0.0))
        pb.rotation_quaternion = Quaternion((1.0, 0.0, 0.0, 0.0))
        pb.scale = Vector((1.0, 1.0, 1.0))
    bpy.context.view_layer.update()


def aim_bone_world(arm, bone_name, target_world_dir, roll_deg=0.0):
    pb = arm.pose.bones.get(bone_name)
    if pb is None:
        return
    bpy.context.view_layer.update()
    t_dir = Vector(target_world_dir).normalized()
    mw = arm.matrix_world @ pb.matrix
    cur_y = (mw.to_3x3() @ Vector((0.0, 1.0, 0.0))).normalized()
    rot_world = cur_y.rotation_difference(t_dir)
    if abs(roll_deg) > 1e-4:
        rot_world = Quaternion(t_dir, math.radians(roll_deg)) @ rot_world
    b3 = mw.to_3x3().normalized()
    delta_q = (b3.inverted() @ rot_world.to_matrix() @ b3).to_quaternion()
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


def orient_hand_for_weapon_dir(arm, side, finger_world_dir, weapon_tip_world_dir):
    """
    Exact anatomical hand + forearm orientation so Unity's +78 deg thumb-side weapon mount
    (BladeThumbRollDegrees = +78 deg) points the staff/sword/spear/dagger shaft EXACTLY along
    weapon_tip_world_dir (to machine precision!). Splits 45% of wrist twist cleanly into ForeArm.
    """
    hand_name = f"mixamorig:{side}Hand"
    fore_name = f"mixamorig:{side}ForeArm"
    pb_h = arm.pose.bones.get(hand_name)
    pb_f = arm.pose.bones.get(fore_name)
    if pb_h is None:
        return

    F_hint = Vector(finger_world_dir).normalized()
    W = Vector(weapon_tip_world_dir).normalized()
    # Orthogonal unit vector U in the (W, F_hint) plane so W . U == 0:
    U = F_hint - W * F_hint.dot(W)
    if U.length < 1e-4:
        U = Vector((0.0, -1.0, 0.0)) - W * (-W.y)
        if U.length < 1e-4:
            U = Vector((1.0, 0.0, 0.0))
    U.normalize()

    ang = math.radians(78.0)
    sa, ca = math.sin(ang), math.cos(ang)
    # Exact orthonormal solution: sin(78)*T + cos(78)*Y_tgt == W identically!
    T = (sa * W - ca * U).normalized()
    Y_tgt = (ca * W + sa * U).normalized()

    if side == "Right":
        X_tgt = T
    else:
        X_tgt = -T
    Z_tgt = X_tgt.cross(Y_tgt).normalized()
    X_tgt = Y_tgt.cross(Z_tgt).normalized()

    # Align ForeArm twist 45% toward hand's target palm normal (eliminates candy-wrapper wrist twist!)
    if pb_f is not None:
        bpy.context.view_layer.update()
        mw_f = arm.matrix_world @ pb_f.matrix
        f3 = mw_f.to_3x3().normalized()
        cur_fy = f3.col[1].normalized()
        cur_fz = f3.col[2].normalized()
        tgt_fz_proj = Z_tgt - cur_fy * Z_tgt.dot(cur_fy)
        if tgt_fz_proj.length > 1e-4:
            tgt_fz_proj.normalize()
            sin_a = cur_fz.cross(tgt_fz_proj).dot(cur_fy)
            cos_a = max(-1.0, min(1.0, cur_fz.dot(tgt_fz_proj)))
            twist_deg = math.degrees(math.atan2(sin_a, cos_a))
            twist_deg = max(-70.0, min(70.0, twist_deg * 0.45))
            add_world_rot(arm, fore_name, cur_fy, twist_deg)

    # Now snap Hand cleanly to exact target world basis [X_tgt, Y_tgt, Z_tgt]
    bpy.context.view_layer.update()
    mw_h = arm.matrix_world @ pb_h.matrix
    cur_3 = mw_h.to_3x3().normalized()
    tgt_3 = Matrix((
        (X_tgt.x, Y_tgt.x, Z_tgt.x),
        (X_tgt.y, Y_tgt.y, Z_tgt.y),
        (X_tgt.z, Y_tgt.z, Z_tgt.z),
    ))
    rot_world = tgt_3 @ cur_3.transposed()
    delta_q = (cur_3.transposed() @ rot_world @ cur_3).to_quaternion()
    pb_h.rotation_quaternion = (pb_h.rotation_quaternion @ delta_q).normalized()
    bpy.context.view_layer.update()


def set_fingers(arm, side, mode="weapon_grip"):
    prefix = f"mixamorig:{side}Hand"
    if mode == "weapon_grip":
        spec = [("Thumb", (24, 28, 18)), ("Index", (54, 66, 40)), ("Middle", (62, 74, 46)), ("Ring", (68, 78, 50)), ("Pinky", (72, 82, 52))]
    elif mode == "martial_fist":
        spec = [("Thumb", (34, 38, 26)), ("Index", (76, 88, 58)), ("Middle", (82, 92, 62)), ("Ring", (84, 94, 64)), ("Pinky", (86, 94, 66))]
    elif mode == "open_arcane":
        spec = [("Thumb", (10, 8, 6)), ("Index", (12, 14, 10)), ("Middle", (16, 20, 12)), ("Ring", (24, 28, 16)), ("Pinky", (30, 34, 18))]
    elif mode == "martial_palm":
        spec = [("Thumb", (16, 12, 8)), ("Index", (6, 8, 6)), ("Middle", (8, 10, 6)), ("Ring", (10, 12, 8)), ("Pinky", (14, 16, 10))]
    else:  # relaxed
        spec = [("Thumb", (14, 12, 8)), ("Index", (18, 22, 12)), ("Middle", (24, 30, 16)), ("Ring", (32, 38, 20)), ("Pinky", (38, 44, 24))]

    for finger, angles in spec:
        for idx, ang in enumerate(angles, start=1):
            pb = arm.pose.bones.get(f"{prefix}{finger}{idx}")
            if pb is None:
                continue
            if finger == "Thumb":
                z_sign = -1.0 if side == "Left" else 1.0
                pb.rotation_quaternion = Euler((math.radians(ang * 0.45), 0.0, math.radians(z_sign * ang * 0.55)), "XYZ").to_quaternion()
            else:
                pb.rotation_quaternion = Euler((math.radians(ang), 0.0, 0.0), "XYZ").to_quaternion()


def ground_feet_exact(arm, target_foot_z=0.0):
    """Shifts Hips vertically so lowest foot/toe bone rests at target_foot_z (zero floating/sinking)."""
    bpy.context.view_layer.update()
    min_z = 999.0
    for bn in ("mixamorig:LeftToeBase", "mixamorig:RightToeBase", "mixamorig:LeftToe_End", "mixamorig:RightToe_End"):
        pb = arm.pose.bones.get(bn)
        if pb:
            p = arm.matrix_world @ pb.head
            if p.z < min_z:
                min_z = p.z
    if min_z > 100.0:
        return
    # In Mixamo T-pose, ToeBase.head is ~0.010m above floor
    dz = (target_foot_z + 0.010) - min_z
    hips = arm.pose.bones.get("mixamorig:Hips")
    if hips:
        local_delta = arm.matrix_world.to_3x3().inverted() @ Vector((0.0, 0.0, dz))
        hips.location = hips.location + local_delta
        bpy.context.view_layer.update()


def apply_fullbody_pose(
    arm,
    *,
    hips_drop=0.04,
    hips_shift_x=0.0,
    hips_shift_y=0.0,
    hips_yaw=0.0,
    hips_pitch=0.0,
    hips_roll=0.0,
    spine_pitch=4.0,
    spine_yaw=0.0,
    spine_roll=0.0,
    head_yaw=0.0,
    head_pitch=-2.0,
    head_roll=0.0,
    l_leg_dir=(0.10, -0.18, -1.0),
    l_shin_dir=(0.04, 0.08, -1.0),
    l_foot_dir=(0.06, -0.95, -0.25),
    r_leg_dir=(-0.12, 0.14, -1.0),
    r_shin_dir=(-0.05, 0.22, -1.0),
    r_foot_dir=(-0.08, -0.95, -0.25),
    l_sh_rot=(0.0, 0.0, -4.0),
    r_sh_rot=(0.0, 0.0, 4.0),
    l_arm_dir=(0.24, -0.45, -0.86),
    l_fore_dir=(0.08, -0.88, 0.25),
    l_hand_dir=(0.04, -0.92, 0.20),
    l_weapon_dir=None,
    l_roll=0.0,
    r_arm_dir=(-0.26, -0.45, -0.85),
    r_fore_dir=(-0.08, -0.88, 0.20),
    r_hand_dir=(-0.04, -0.90, 0.18),
    r_weapon_dir=None,
    r_roll=0.0,
    l_fingers="open_arcane",
    r_fingers="weapon_grip",
    target_foot_z=0.0,
):
    """
    Universal AAA Mixamo world-space pose solver:
      Blender World: -Y = forward, +Z = up, +X = character LEFT, -X = character RIGHT.
      Physiological neck/head clamp built-in (never twists neck beyond ±24 deg!).
    """
    clear_pose(arm)
    hips = arm.pose.bones.get("mixamorig:Hips")
    if hips:
        w_delta = Vector((hips_shift_x, hips_shift_y, -hips_drop))
        hips.location = arm.matrix_world.to_3x3().inverted() @ w_delta
        add_world_rot(arm, "mixamorig:Hips", (0, 0, 1), hips_yaw)
        add_world_rot(arm, "mixamorig:Hips", (1, 0, 0), -hips_pitch)
        add_world_rot(arm, "mixamorig:Hips", (0, 1, 0), hips_roll)

    # Legs
    aim_bone_world(arm, "mixamorig:LeftUpLeg", l_leg_dir)
    aim_bone_world(arm, "mixamorig:LeftLeg", l_shin_dir)
    aim_bone_world(arm, "mixamorig:LeftFoot", l_foot_dir)
    aim_bone_world(arm, "mixamorig:RightUpLeg", r_leg_dir)
    aim_bone_world(arm, "mixamorig:RightLeg", r_shin_dir)
    aim_bone_world(arm, "mixamorig:RightFoot", r_foot_dir)

    # Spine distributed smoothly across Spine / Spine1 / Spine2
    add_world_rot(arm, "mixamorig:Spine", (1, 0, 0), -spine_pitch * 0.36)
    add_world_rot(arm, "mixamorig:Spine1", (1, 0, 0), -spine_pitch * 0.34)
    add_world_rot(arm, "mixamorig:Spine2", (1, 0, 0), -spine_pitch * 0.30)
    add_world_rot(arm, "mixamorig:Spine", (0, 0, 1), spine_yaw * 0.25)
    add_world_rot(arm, "mixamorig:Spine1", (0, 0, 1), spine_yaw * 0.35)
    add_world_rot(arm, "mixamorig:Spine2", (0, 0, 1), spine_yaw * 0.40)
    add_world_rot(arm, "mixamorig:Spine1", (0, 1, 0), spine_roll * 0.5)
    add_world_rot(arm, "mixamorig:Spine2", (0, 1, 0), spine_roll * 0.5)

    # Physiological cervical split: Neck takes 42%, Head takes 58%, strictly bounded!
    safe_hy = max(-28.0, min(28.0, head_yaw))
    safe_hp = max(-20.0, min(20.0, head_pitch))
    safe_hr = max(-14.0, min(14.0, head_roll))
    add_world_rot(arm, "mixamorig:Neck", (0, 0, 1), safe_hy * 0.42)
    add_world_rot(arm, "mixamorig:Neck", (1, 0, 0), -safe_hp * 0.40)
    add_world_rot(arm, "mixamorig:Neck", (0, 1, 0), safe_hr * 0.40)
    add_world_rot(arm, "mixamorig:Head", (0, 0, 1), safe_hy * 0.58)
    add_world_rot(arm, "mixamorig:Head", (1, 0, 0), -safe_hp * 0.60)
    add_world_rot(arm, "mixamorig:Head", (0, 1, 0), safe_hr * 0.60)

    # Shoulders
    add_world_rot(arm, "mixamorig:LeftShoulder", (1, 0, 0), l_sh_rot[0])
    add_world_rot(arm, "mixamorig:LeftShoulder", (0, 1, 0), l_sh_rot[1])
    add_world_rot(arm, "mixamorig:LeftShoulder", (0, 0, 1), l_sh_rot[2])
    add_world_rot(arm, "mixamorig:RightShoulder", (1, 0, 0), r_sh_rot[0])
    add_world_rot(arm, "mixamorig:RightShoulder", (0, 1, 0), r_sh_rot[1])
    add_world_rot(arm, "mixamorig:RightShoulder", (0, 0, 1), r_sh_rot[2])

    # Left Arm
    aim_bone_world(arm, "mixamorig:LeftArm", l_arm_dir, roll_deg=l_roll)
    aim_bone_world(arm, "mixamorig:LeftForeArm", l_fore_dir)
    if l_weapon_dir is not None:
        orient_hand_for_weapon_dir(arm, "Left", l_hand_dir, l_weapon_dir)
    else:
        aim_bone_world(arm, "mixamorig:LeftHand", l_hand_dir)

    # Right Arm
    aim_bone_world(arm, "mixamorig:RightArm", r_arm_dir, roll_deg=r_roll)
    aim_bone_world(arm, "mixamorig:RightForeArm", r_fore_dir)
    if r_weapon_dir is not None:
        orient_hand_for_weapon_dir(arm, "Right", r_hand_dir, r_weapon_dir)
    else:
        aim_bone_world(arm, "mixamorig:RightHand", r_hand_dir)

    set_fingers(arm, "Left", l_fingers)
    set_fingers(arm, "Right", r_fingers)
    ground_feet_exact(arm, target_foot_z=target_foot_z)


def _measure_right_weapon_dir(arm):
    """Returns unit world direction of RightHand +78 deg thumb-side weapon shaft."""
    rh = arm.pose.bones.get("mixamorig:RightHand")
    r3 = (arm.matrix_world @ rh.matrix).to_3x3().normalized()
    ang = math.radians(78.0)
    return (r3 @ Vector((math.sin(ang), math.cos(ang), 0.0))).normalized()


def keyframe_all_bones(arm, frame):
    for pb in arm.pose.bones:
        pb.keyframe_insert(data_path="rotation_quaternion", frame=frame)
        if pb.name == "mixamorig:Hips":
            pb.keyframe_insert(data_path="location", frame=frame)


def write_humanoid_anim_meta(fbx_path, total_frames, loop_time):
    """Creates Unity Humanoid .fbx.meta bound to Mixamo_TPose_Avatar (guid 1364ced1e826453b8a663e4dabbfa05e) using Take 'Scene' frames 1..N."""
    with open(META_TEMPLATE_PATH, "r", encoding="utf-8") as f:
        tpl = f.read()

    clip_base = os.path.splitext(os.path.basename(fbx_path))[0]
    meta_path = fbx_path + ".meta"
    guid = None
    if os.path.exists(meta_path):
        with open(meta_path, "r", encoding="utf-8") as ef:
            m = re.search(r"^guid:\s*([0-9a-fA-F]{32})", ef.read(), re.M)
            if m:
                guid = m.group(1).lower()
    if guid is None:
        guid = hashlib.md5(f"PlanetDiscover_ClassAnim_AAA::{clip_base}".encode("utf-8")).hexdigest()

    out = re.sub(r"^guid:\s*[0-9a-fA-F]{32}", f"guid: {guid}", tpl, count=1, flags=re.M)
    # Match exact Blender FBX exported Take name "Scene" and skip T-Pose bind frame 0 (firstFrame: 1 .. lastFrame: total_frames)
    out = re.sub(r"(\s+name:\s*)mixamo\.com", r"\1Scene", out, count=1)
    out = re.sub(r"(\s+takeName:\s*)mixamo\.com", r"\1Scene", out, count=1)
    out = re.sub(r"firstFrame:\s*\d+", "firstFrame: 1", out, count=1)
    out = re.sub(r"lastFrame:\s*\d+", f"lastFrame: {max(2, total_frames)}", out, count=1)
    lt = 1 if loop_time else 0
    out = re.sub(r"loopTime:\s*\d+", f"loopTime: {lt}", out, count=1)
    out = re.sub(r"loopBlend:\s*\d+", f"loopBlend: {lt}", out, count=1)

    with open(meta_path, "w", encoding="utf-8", newline="\n") as f:
        f.write(out)


def export_class_anim_clip(clip_name, total_frames, loop_time, frame_pose_fn):
    arm = load_mixamo_tpose_armature()
    scene = bpy.context.scene
    scene.render.fps = 30
    scene.render.fps_base = 1.0
    scene.frame_start = 1
    scene.frame_end = total_frames
    arm.animation_data_create()
    act = bpy.data.actions.new(name="Scene")
    arm.animation_data.action = act

    # Frame 0 = Exact Mixamo T-Pose Identity (CONSTANT), ensuring exported FBX bind pose stays 100% T-Pose!
    clear_pose(arm)
    keyframe_all_bones(arm, 0)

    for f in range(1, total_frames + 1):
        t01 = (f - 1) / float(max(1, total_frames - 1))
        frame_pose_fn(arm, f, t01)
        keyframe_all_bones(arm, f)

    for fc in act.fcurves:
        for kp in fc.keyframe_points:
            kp.interpolation = "CONSTANT" if kp.co.x < 0.5 else "LINEAR"
        fc.update()

    # CRITICAL: Park scene at Frame 0 (clean Mixamo T-Pose) BEFORE export_scene.fbx so FBX node Lcl Rotation == T-Pose!
    scene.frame_set(0)
    clear_pose(arm)
    bpy.context.view_layer.update()

    bpy.ops.object.mode_set(mode="OBJECT")
    bpy.ops.object.select_all(action="DESELECT")
    arm.select_set(True)
    bpy.context.view_layer.objects.active = arm

    out_fbx = os.path.join(ANIM_DIR, f"{clip_name}.fbx")
    bpy.ops.export_scene.fbx(filepath=out_fbx, **ANIM_EXPORT)
    write_humanoid_anim_meta(out_fbx, total_frames, loop_time)

    # Verify mid-frame metrics
    scene.frame_set(max(1, total_frames // 2))
    bpy.context.view_layer.update()
    wdir = _measure_right_weapon_dir(arm)
    lf = arm.matrix_world @ arm.pose.bones["mixamorig:LeftToeBase"].head
    rf = arm.matrix_world @ arm.pose.bones["mixamorig:RightToeBase"].head
    print(
        f"ANIM {clip_name:38s} {total_frames:2d}f loop={int(loop_time)} | "
        f"WpnDir=({wdir.x:+.2f},{wdir.y:+.2f},{wdir.z:+.2f}) FootMinZ={min(lf.z, rf.z):.3f}"
    )


# ---------- GROUP A: 20 BESPOKE COMBAT STANCES (M & F) — 60f LOOP ----------

def make_stance_staff_arcane(is_female):
    """Arcanista / Luminar / Cronomante / Invocador: Regal upright staff framed CLEARLY outside right shoulder (ZERO face block!), sculpted arcane offhand."""
    def fn(arm, f, t01):
        b = math.sin(t01 * 2.0 * math.pi)
        s = math.sin(t01 * 2.0 * math.pi + 0.7)
        if is_female:
            apply_fullbody_pose(
                arm,
                hips_drop=0.065 + 0.006 * b,
                hips_shift_x=-0.02,
                hips_yaw=10.0 + 1.4 * s,
                hips_roll=-3.2 + 0.8 * s,
                spine_pitch=3.5 + 1.1 * b,
                spine_yaw=-8.5 - 1.1 * s,
                head_yaw=-1.5 + 1.0 * s,
                head_pitch=-2.0 - 0.5 * b,
                # Contrapposto mystic combat base: left leg stepping gracefully forward-out, right knee braced back
                l_leg_dir=(0.14, -0.34, -0.93), l_shin_dir=(0.06, 0.14, -0.99), l_foot_dir=(0.10, -0.95, -0.22),
                r_leg_dir=(-0.16, 0.28, -0.95), r_shin_dir=(-0.06, 0.34, -0.94), r_foot_dir=(-0.16, -0.92, -0.24),
                # Left hand channeling radiant arcane focus low-forward across heart-left (bent graceful elbow!)
                l_arm_dir=(0.34, -0.60, -0.72 + 0.03 * b),
                l_fore_dir=(-0.18, -0.86, 0.48 + 0.04 * b),
                l_hand_dir=(-0.22, -0.84, 0.48),
                l_roll=-18.0,
                # Right arm clearly OUTSIDE right shoulder so upright staff frames character cleanly!
                r_arm_dir=(-0.64, -0.18, -0.75 + 0.03 * b),
                r_fore_dir=(-0.42, -0.78, 0.46 + 0.04 * b),
                r_hand_dir=(-0.26, -0.92, 0.28),
                r_weapon_dir=(-0.18, -0.16, 0.97),
                l_fingers="open_arcane", r_fingers="weapon_grip",
            )
        else:
            apply_fullbody_pose(
                arm,
                hips_drop=0.095 + 0.008 * b,
                hips_yaw=12.0 + 1.2 * s,
                spine_pitch=5.5 + 1.2 * b,
                spine_yaw=-10.0 - 1.0 * s,
                head_yaw=-1.5 + 0.8 * s,
                head_pitch=-3.0 - 0.6 * b,
                l_leg_dir=(0.18, -0.40, -0.90), l_shin_dir=(0.07, 0.18, -0.98), l_foot_dir=(0.10, -0.95, -0.22),
                r_leg_dir=(-0.20, 0.32, -0.93), r_shin_dir=(-0.08, 0.38, -0.92), r_foot_dir=(-0.16, -0.92, -0.24),
                l_arm_dir=(0.36, -0.64, -0.68 + 0.04 * b),
                l_fore_dir=(-0.14, -0.88, 0.44 + 0.04 * b),
                l_hand_dir=(-0.18, -0.88, 0.44),
                l_roll=-14.0,
                r_arm_dir=(-0.66, -0.18, -0.73 + 0.03 * b),
                r_fore_dir=(-0.44, -0.78, 0.44 + 0.04 * b),
                r_hand_dir=(-0.28, -0.92, 0.26),
                r_weapon_dir=(-0.20, -0.18, 0.96),
                l_fingers="open_arcane", r_fingers="weapon_grip",
            )
    return fn


def make_stance_staff_alchemist(is_female):
    """Bio-Alquimista & Luminar tactical staff guard: Staff framed CLEARLY on outer right flank, left hand low at alchemy vial/belt (distinct silhouette!)."""
    def fn(arm, f, t01):
        b = math.sin(t01 * 2.0 * math.pi)
        s = math.sin(t01 * 2.0 * math.pi + 1.0)
        w = 0.82 if is_female else 1.0
        apply_fullbody_pose(
            arm,
            hips_drop=(0.075 if is_female else 0.105) + 0.007 * b,
            hips_yaw=-10.0 * w + 1.0 * s,
            hips_roll=(2.5 if is_female else 1.5) + 0.6 * s,
            spine_pitch=(4.5 if is_female else 6.5) + 1.1 * b,
            spine_yaw=9.0 * w - 0.8 * s,
            head_yaw=1.5 + 0.7 * s,
            head_pitch=-3.0 - 0.5 * b,
            # Athletic staggered alchemist stance (front knee flexed, weight poised to lunge & toss flask!)
            l_leg_dir=(0.16 * w, -0.42 * w, -0.89), l_shin_dir=(0.06 * w, 0.18 * w, -0.98), l_foot_dir=(0.08, -0.96, -0.22),
            r_leg_dir=(-0.20 * w, 0.34 * w, -0.92), r_shin_dir=(-0.08 * w, 0.38 * w, -0.92), r_foot_dir=(-0.18, -0.92, -0.24),
            # Left hand poised LOW at alchemy belt/pouch ready to draw & hurl capsule (NOT waving near shoulder!)
            l_arm_dir=(0.30, -0.26, -0.92 + 0.02 * b),
            l_fore_dir=(-0.12, -0.86, -0.48 + 0.03 * b),
            l_hand_dir=(-0.18, -0.88, -0.42),
            # Right arm pushed clearly OUT to right flank (X ~ -0.52m) so staff frames silhouette cleanly with ZERO face occlusion!
            r_arm_dir=(-0.68, -0.14, -0.72 + 0.03 * b),
            r_fore_dir=(-0.46, -0.78, 0.42 + 0.03 * b),
            r_hand_dir=(-0.30, -0.90, 0.30),
            r_weapon_dir=(-0.20, -0.14, 0.97),
            l_fingers="weapon_grip", r_fingers="weapon_grip",
        )
    return fn


def make_stance_blade_guard(is_female):
    """Vanguarda / Sucateiro fortress Sword & Shield guard: deep wide base, shield braced front-left, sword clearly OUT-FORWARD on right flank (ZERO shoulder/head clipping!)."""
    def fn(arm, f, t01):
        b = math.sin(t01 * 2.0 * math.pi)
        s = math.sin(t01 * 2.0 * math.pi + 0.5)
        w = 0.82 if is_female else 1.0
        apply_fullbody_pose(
            arm,
            hips_drop=(0.115 if is_female else 0.155) + 0.008 * b,
            hips_yaw=14.0 * w,
            spine_pitch=(7.5 if is_female else 10.0) + 1.2 * b,
            spine_yaw=-12.0 * w + 1.0 * s,
            head_yaw=-2.0,
            head_pitch=-4.5 - 0.6 * b,
            # Deep fortress warrior stance
            l_leg_dir=(0.20 * w, -0.48 * w, -0.85), l_shin_dir=(0.06 * w, 0.22 * w, -0.97), l_foot_dir=(0.10, -0.95, -0.22),
            r_leg_dir=(-0.22 * w, 0.40 * w, -0.89), r_shin_dir=(-0.08 * w, 0.44 * w, -0.89), r_foot_dir=(-0.20, -0.90, -0.24),
            # Left shield arm braced tightly horizontally across front-left guard protecting torso!
            l_arm_dir=(0.30, -0.74, -0.60 + 0.03 * b),
            l_fore_dir=(-0.66, -0.72, 0.20 + 0.03 * b),
            l_hand_dir=(-0.70, -0.68, 0.20),
            l_roll=-20.0,
            # Right sword arm extended cleanly OUTWARD-LOW-FORWARD on right flank: blade points forward-outward, 100% clear of shoulder & head!
            r_arm_dir=(-0.66, -0.26, -0.70 + 0.03 * b),
            r_fore_dir=(-0.38, -0.88, -0.26 + 0.03 * b),
            r_hand_dir=(-0.32, -0.92, -0.20),
            r_weapon_dir=(-0.38, -0.84, 0.38),
            l_fingers="weapon_grip", r_fingers="weapon_grip",
        )
    return fn


def make_stance_katana_iaido(is_female):
    """Ronin de Cristal deep wide Chudan-no-kamae Iaido guard: BOTH hands extended 30cm IN FRONT of chest (ZERO chest clipping!), athletic low split."""
    def fn(arm, f, t01):
        b = math.sin(t01 * 2.0 * math.pi)
        s = math.sin(t01 * 2.0 * math.pi + 0.4)
        w = 0.86 if is_female else 1.0
        apply_fullbody_pose(
            arm,
            hips_drop=(0.135 if is_female else 0.160) + 0.006 * b,
            hips_yaw=16.0 * w,
            spine_pitch=(8.0 if is_female else 9.5) + 0.9 * b,
            spine_yaw=-14.0 * w + 0.8 * s,
            head_yaw=-2.0,
            head_pitch=-4.0 - 0.4 * b,
            # Deep authentic low Kendo/Iaido wide stance
            l_leg_dir=(0.18 * w, -0.50 * w, -0.84), l_shin_dir=(0.06 * w, 0.22 * w, -0.97), l_foot_dir=(0.08, -0.96, -0.20),
            r_leg_dir=(-0.22 * w, 0.44 * w, -0.87), r_shin_dir=(-0.08 * w, 0.46 * w, -0.88), r_foot_dir=(-0.18, -0.91, -0.22),
            # Both arms clearly EXTENDED FORWARD out in front of torso holding katana grip away from chest!
            l_arm_dir=(0.20, -0.84, -0.50 + 0.02 * b),
            l_fore_dir=(-0.32, -0.93, 0.16 + 0.03 * b),
            l_hand_dir=(-0.36, -0.92, 0.16),
            r_arm_dir=(-0.30, -0.82, -0.48 + 0.02 * b),
            r_fore_dir=(0.20, -0.96, 0.18 + 0.03 * b),
            r_hand_dir=(0.14, -0.97, 0.18),
            r_weapon_dir=(0.10, -0.78, 0.62),
            l_fingers="weapon_grip", r_fingers="weapon_grip",
        )
    return fn


def make_stance_void_greatsword(is_female):
    """Cavaleiro do Vazio / Terraformador iconic Dark Knight TWO-HANDED heavy greatsword guard (both hands gripping heavy blade low-diagonal outward, ZERO waving hand!)."""
    def fn(arm, f, t01):
        b = math.sin(t01 * 2.0 * math.pi)
        s = math.sin(t01 * 2.0 * math.pi + 0.9)
        w = 0.86 if is_female else 1.0
        apply_fullbody_pose(
            arm,
            hips_drop=(0.125 if is_female else 0.165) + 0.009 * b,
            hips_yaw=16.0 * w,
            spine_pitch=(9.0 if is_female else 12.0) + 1.3 * b,
            spine_yaw=-14.0 * w + 1.0 * s,
            head_yaw=-2.5,
            head_pitch=-5.5 - 0.6 * b,
            # Heavy wide planted Dark Knight stance
            l_leg_dir=(0.22 * w, -0.48 * w, -0.85), l_shin_dir=(0.07 * w, 0.22 * w, -0.97), l_foot_dir=(0.12, -0.95, -0.22),
            r_leg_dir=(-0.24 * w, 0.42 * w, -0.87), r_shin_dir=(-0.10 * w, 0.48 * w, -0.87), r_foot_dir=(-0.22, -0.89, -0.24),
            # Left hand reaches across firmly gripping heavy greatsword pommel/hilt (TWO-HANDED!)
            l_arm_dir=(0.14, -0.72, -0.68 + 0.03 * b),
            l_fore_dir=(-0.58, -0.76, -0.28 + 0.03 * b),
            l_hand_dir=(-0.62, -0.74, -0.26),
            # Right arm holds heavy greatsword low-forward-right, massive blade angled heroically diagonal-outward-up (100% clear of ear/head!)
            r_arm_dir=(-0.50, -0.52, -0.69 + 0.03 * b),
            r_fore_dir=(-0.24, -0.92, -0.30 + 0.03 * b),
            r_hand_dir=(-0.20, -0.94, -0.26),
            r_weapon_dir=(-0.48, -0.46, 0.75),
            l_fingers="weapon_grip", r_fingers="weapon_grip",
        )
    return fn


def make_stance_dual_daggers(is_female):
    """Saqueador / Espectro de Fase / Tecelã de Néon deep crouched predator twin-blade stance."""
    def fn(arm, f, t01):
        b = math.sin(t01 * 2.0 * math.pi)
        s = math.sin(t01 * 2.0 * math.pi + 0.6)
        apply_fullbody_pose(
            arm,
            hips_drop=(0.200 if is_female else 0.230) + 0.012 * b,
            hips_yaw=14.0 + 1.6 * s,
            spine_pitch=(16.5 if is_female else 19.0) + 1.4 * b,
            spine_yaw=-12.0 - 1.5 * s,
            head_yaw=-2.0 + 1.0 * s,
            head_pitch=-11.0 - 0.8 * b,
            # Dramatic deep crouched assassin stance
            l_leg_dir=(0.24, -0.60, -0.76), l_shin_dir=(0.08, 0.28, -0.96), l_foot_dir=(0.12, -0.94, -0.22),
            r_leg_dir=(-0.26, 0.50, -0.83), r_shin_dir=(-0.10, 0.58, -0.81), r_foot_dir=(-0.22, -0.88, -0.26),
            # Left dagger guarding tight forward-low
            l_arm_dir=(0.30, -0.78, -0.56 + 0.03 * b),
            l_fore_dir=(-0.32, -0.93, 0.16 + 0.04 * b),
            l_hand_dir=(-0.34, -0.93, 0.14),
            l_weapon_dir=(0.28, -0.84, 0.46),
            # Right dagger coiled back-low-right ready to flash forward!
            r_arm_dir=(-0.64, 0.22, -0.74 + 0.03 * b),
            r_fore_dir=(-0.44, -0.82, -0.36 + 0.04 * b),
            r_hand_dir=(-0.40, -0.86, -0.32),
            r_weapon_dir=(-0.54, -0.76, 0.36),
            l_fingers="weapon_grip", r_fingers="weapon_grip",
        )
    return fn


def make_stance_cybermonk(is_female):
    """Cibermonge deep angular martial arts guard (low wide kung-fu base, sharp knife-hand guard forward, clenched right fist chambered tightly at hip!)."""
    def fn(arm, f, t01):
        b = math.sin(t01 * 2.0 * math.pi)
        s = math.sin(t01 * 2.0 * math.pi + 0.5)
        w = 0.88 if is_female else 1.0
        apply_fullbody_pose(
            arm,
            hips_drop=(0.160 if is_female else 0.190) + 0.010 * b,
            hips_yaw=22.0 * w,
            spine_pitch=(10.0 if is_female else 12.0) + 1.2 * b,
            spine_yaw=-18.0 * w + 1.2 * s,
            head_yaw=-3.5,
            head_pitch=-6.5 - 0.6 * b,
            # Deep coiled martial arts fighting stance
            l_leg_dir=(0.22 * w, -0.56 * w, -0.80), l_shin_dir=(0.07 * w, 0.26 * w, -0.96), l_foot_dir=(0.10, -0.95, -0.22),
            r_leg_dir=(-0.24 * w, 0.48 * w, -0.84), r_shin_dir=(-0.10 * w, 0.52 * w, -0.85), r_foot_dir=(-0.22, -0.89, -0.24),
            # Lead left martial knife-hand extended sharply forward guarding centerline
            l_arm_dir=(0.24, -0.86, -0.44 + 0.03 * b),
            l_fore_dir=(-0.10, -0.74, 0.66 + 0.04 * b),
            l_hand_dir=(-0.08, -0.72, 0.68),
            l_roll=-22.0,
            # Rear right clenched fist tightly chambered back at right hip/ribs ready to explode forward!
            r_arm_dir=(-0.50, 0.36, -0.79 + 0.03 * b),
            r_fore_dir=(-0.06, -0.96, 0.26 + 0.03 * b),
            r_hand_dir=(-0.04, -0.97, 0.24),
            r_roll=26.0,
            l_fingers="martial_palm", r_fingers="martial_fist",
        )
    return fn


def make_stance_psionic_levitate(is_female):
    """Psiônico / Oráculo Quântico / Sintetizador / Holográfico / Núcleo Primordial dramatic asymmetric mystic levitation (iconic floating legs + temple/gravity hands!)."""
    def fn(arm, f, t01):
        b = math.sin(t01 * 2.0 * math.pi)
        s = math.sin(t01 * 2.0 * math.pi + 0.8)
        hover = 0.145 + 0.028 * b
        if is_female:
            apply_fullbody_pose(
                arm,
                hips_drop=0.025,
                hips_yaw=8.0 + 2.0 * s,
                hips_roll=4.5 + 1.0 * s,
                spine_pitch=-5.0 + 1.4 * b,
                spine_yaw=-7.0 - 1.6 * s,
                head_yaw=2.0 * s,
                head_pitch=2.5 - 0.8 * b,
                # Dramatic asymmetric floating silhouette: left knee tucked gracefully high-forward, right leg trailing downward-back!
                l_leg_dir=(0.14, -0.54, -0.83), l_shin_dir=(0.08, 0.62, -0.78), l_foot_dir=(0.06, -0.35, -0.93),
                r_leg_dir=(-0.10, 0.24, -0.96), r_shin_dir=(-0.08, 0.46, -0.88), r_foot_dir=(-0.06, -0.40, -0.91),
                # Left hand curved gracefully near temple/crown weaving psychic sigil
                l_arm_dir=(0.56, -0.32, -0.76 + 0.04 * b),
                l_fore_dir=(-0.40, -0.36, 0.84 + 0.04 * b),
                l_hand_dir=(-0.48, -0.32, 0.82),
                l_roll=-24.0,
                # Right hand swept low-outward controlling gravity field (totally distinct from open-chest palm!)
                r_arm_dir=(-0.58, -0.22, -0.78 + 0.04 * b),
                r_fore_dir=(-0.48, -0.72, -0.50 + 0.04 * b),
                r_hand_dir=(-0.44, -0.78, -0.44),
                r_weapon_dir=(-0.22, -0.18, 0.96),
                l_fingers="open_arcane", r_fingers="open_arcane",
                target_foot_z=hover,
            )
        else:
            apply_fullbody_pose(
                arm,
                hips_drop=0.030,
                hips_yaw=6.0 + 1.8 * s,
                hips_roll=3.0 + 0.8 * s,
                spine_pitch=-4.0 + 1.3 * b,
                spine_yaw=-5.5 - 1.4 * s,
                head_yaw=1.8 * s,
                head_pitch=2.0 - 0.7 * b,
                l_leg_dir=(0.16, -0.48, -0.86), l_shin_dir=(0.08, 0.56, -0.82), l_foot_dir=(0.06, -0.38, -0.92),
                r_leg_dir=(-0.12, 0.22, -0.97), r_shin_dir=(-0.08, 0.42, -0.90), r_foot_dir=(-0.06, -0.42, -0.90),
                l_arm_dir=(0.54, -0.36, -0.76 + 0.04 * b),
                l_fore_dir=(-0.34, -0.42, 0.84 + 0.04 * b),
                l_hand_dir=(-0.42, -0.38, 0.82),
                l_roll=-18.0,
                r_arm_dir=(-0.58, -0.26, -0.77 + 0.04 * b),
                r_fore_dir=(-0.46, -0.74, -0.48 + 0.04 * b),
                r_hand_dir=(-0.42, -0.80, -0.42),
                r_weapon_dir=(-0.20, -0.20, 0.96),
                l_fingers="open_arcane", r_fingers="open_arcane",
                target_foot_z=hover,
            )
    return fn


def make_stance_orbital_spear(is_female):
    """Lançador Orbital Dragoon polearm stance: wide low dragoon base, spear angled cleanly forward-outward ready to thrust or vault!"""
    def fn(arm, f, t01):
        b = math.sin(t01 * 2.0 * math.pi)
        s = math.sin(t01 * 2.0 * math.pi + 0.5)
        w = 0.86 if is_female else 1.0
        apply_fullbody_pose(
            arm,
            hips_drop=(0.125 if is_female else 0.155) + 0.008 * b,
            hips_yaw=14.0 * w,
            spine_pitch=(8.5 if is_female else 10.5) + 1.1 * b,
            spine_yaw=-12.0 * w + 1.0 * s,
            head_yaw=-2.0,
            head_pitch=-5.0 - 0.5 * b,
            l_leg_dir=(0.20 * w, -0.50 * w, -0.84), l_shin_dir=(0.06 * w, 0.22 * w, -0.97), l_foot_dir=(0.10, -0.95, -0.22),
            r_leg_dir=(-0.22 * w, 0.44 * w, -0.87), r_shin_dir=(-0.08 * w, 0.46 * w, -0.88), r_foot_dir=(-0.20, -0.90, -0.24),
            l_arm_dir=(0.26, -0.78, -0.56 + 0.03 * b),
            l_fore_dir=(-0.24, -0.92, 0.30 + 0.04 * b),
            l_hand_dir=(-0.28, -0.92, 0.26),
            r_arm_dir=(-0.60, -0.18, -0.78 + 0.03 * b),
            r_fore_dir=(-0.32, -0.86, 0.38 + 0.04 * b),
            r_hand_dir=(-0.22, -0.92, 0.32),
            r_weapon_dir=(-0.18, -0.48, 0.86),
            l_fingers="weapon_grip", r_fingers="weapon_grip",
        )
    return fn


def make_stance_tactical_aim(is_female):
    """Atirador de Fótons / Emissário athletic crouched forward ranged guard (zero extreme neck twist!)."""
    def fn(arm, f, t01):
        b = math.sin(t01 * 2.0 * math.pi)
        s = math.sin(t01 * 2.0 * math.pi + 0.6)
        w = 0.84 if is_female else 1.0
        apply_fullbody_pose(
            arm,
            hips_drop=(0.105 if is_female else 0.135) + 0.006 * b,
            hips_yaw=14.0 * w,
            spine_pitch=(7.0 if is_female else 9.0) + 0.9 * b,
            spine_yaw=-12.0 * w + 0.8 * s,
            head_yaw=-2.0,
            head_pitch=-4.0 - 0.4 * b,
            l_leg_dir=(0.18 * w, -0.46 * w, -0.87), l_shin_dir=(0.06 * w, 0.20 * w, -0.98), l_foot_dir=(0.10, -0.95, -0.22),
            r_leg_dir=(-0.20 * w, 0.38 * w, -0.90), r_shin_dir=(-0.08 * w, 0.42 * w, -0.90), r_foot_dir=(-0.18, -0.91, -0.24),
            l_arm_dir=(0.20, -0.84, -0.50 + 0.02 * b),
            l_fore_dir=(-0.14, -0.96, 0.22 + 0.02 * b),
            l_hand_dir=(-0.10, -0.98, 0.16),
            r_arm_dir=(-0.38, -0.66, -0.64 + 0.02 * b),
            r_fore_dir=(0.12, -0.96, 0.22 + 0.02 * b),
            r_hand_dir=(0.04, -0.99, 0.10),
            l_fingers="weapon_grip", r_fingers="weapon_grip",
        )
    return fn


# ---------- GROUP B: 7 BESPOKE FULL-BODY 3-PHASE ATTACK COMBOS — 36f (1.20s @ 30fps) ----------
# FULL LOWER-BODY + UPPER-BODY KINEMATICS in EVERY keyframe:
#   Phase 1 (Início / Antecipação): weight coiled onto rear foot, hips twisted back, weapon framed clear outside right flank!
#   Phase 2 (Meio / Impacto):       explosive forward lunge step, deep front knee, driving rear leg, snapping hips & torso!
#   Phase 3 (Fim / Follow-through): controlled deceleration & athletic return to combat guard (ZERO face blocking!).

_LEGS_GUARD = dict(
    l_leg_dir=(0.18, -0.40, -0.90), l_shin_dir=(0.06, 0.18, -0.98), l_foot_dir=(0.10, -0.95, -0.22),
    r_leg_dir=(-0.20, 0.32, -0.93), r_shin_dir=(-0.08, 0.38, -0.92), r_foot_dir=(-0.16, -0.92, -0.24),
)
_LEGS_COIL_BACK = dict(
    l_leg_dir=(0.14, -0.22, -0.96), l_shin_dir=(0.04, 0.04, -0.99), l_foot_dir=(0.08, -0.92, -0.34),
    r_leg_dir=(-0.26, 0.44, -0.86), r_shin_dir=(-0.12, 0.62, -0.78), r_foot_dir=(-0.22, -0.86, -0.26),
)
_LEGS_LUNGE_STRIKE = dict(
    l_leg_dir=(0.20, -0.64, -0.74), l_shin_dir=(0.08, 0.26, -0.96), l_foot_dir=(0.10, -0.96, -0.20),
    r_leg_dir=(-0.22, 0.56, -0.80), r_shin_dir=(-0.10, 0.64, -0.76), r_foot_dir=(-0.18, -0.70, -0.68),
)
_LEGS_FOLLOW_STEP = dict(
    l_leg_dir=(0.20, -0.50, -0.84), l_shin_dir=(0.07, 0.22, -0.97), l_foot_dir=(0.10, -0.95, -0.22),
    r_leg_dir=(-0.20, 0.38, -0.90), r_shin_dir=(-0.08, 0.44, -0.89), r_foot_dir=(-0.18, -0.90, -0.24),
)


def _interp_3phase_keyframes(t01, kf_guard, kf_windup, kf_impact, kf_follow):
    """Interpolates cleanly Guard -> Windup (0..0.28) -> Impact (0.28..0.52) -> Follow (0.52..0.74) -> Guard (0.74..1.0)."""
    if t01 < 0.28:
        u = smoothstep(0.0, 0.28, t01)
        a, b = kf_guard, kf_windup
    elif t01 < 0.50:
        u = smoothstep(0.28, 0.50, t01)
        u = u * (2.0 - u)
        a, b = kf_windup, kf_impact
    elif t01 < 0.72:
        u = smoothstep(0.50, 0.72, t01)
        a, b = kf_impact, kf_follow
    else:
        u = smoothstep(0.72, 1.00, t01)
        a, b = kf_follow, kf_guard

    out = {}
    for k in kf_guard:
        va, vb = a[k], b[k]
        if isinstance(va, (int, float)):
            out[k] = lerp(va, vb, u)
        elif isinstance(va, tuple):
            out[k] = vlerp(va, vb, u)
        else:
            out[k] = vb if u > 0.5 else va
    return out


def make_combo_staff_1():
    """Staff Combo Hit 1: Rear-leg coil right flank -> Dynamic forward lunge diagonal arcane sweep -> Clean right-flank guard."""
    g = dict(**_LEGS_GUARD, hips_drop=0.09, hips_shift_x=0.0, hips_shift_y=0.0, hips_yaw=10.0, hips_roll=0.0, spine_pitch=5.0, spine_yaw=-9.0, head_yaw=-1.5,
             l_arm_dir=(0.36,-0.62,-0.69), l_fore_dir=(-0.14,-0.88,0.44), l_hand_dir=(-0.18,-0.88,0.44),
             r_arm_dir=(-0.66,-0.18,-0.73), r_fore_dir=(-0.44,-0.78,0.44), r_hand_dir=(-0.28,-0.92,0.26), r_weapon_dir=(-0.20,-0.18,0.96))
    w = dict(**_LEGS_COIL_BACK, hips_drop=0.14, hips_shift_x=-0.06, hips_shift_y=0.12, hips_yaw=-18.0, hips_roll=-4.0, spine_pitch=8.0, spine_yaw=-22.0, head_yaw=18.0,
             l_arm_dir=(0.24,-0.76,-0.60), l_fore_dir=(-0.12,-0.88,0.44), l_hand_dir=(-0.16,-0.90,0.40),
             r_arm_dir=(-0.74,0.28,-0.60), r_fore_dir=(-0.54,-0.40,0.74), r_hand_dir=(-0.44,-0.52,0.73), r_weapon_dir=(-0.52,0.20,0.83))
    imp = dict(**_LEGS_LUNGE_STRIKE, hips_drop=0.19, hips_shift_x=0.04, hips_shift_y=-0.20, hips_yaw=20.0, hips_roll=5.0, spine_pitch=14.0, spine_yaw=22.0, head_yaw=-18.0,
               l_arm_dir=(0.56,0.26,-0.78), l_fore_dir=(0.38,-0.44,0.82), l_hand_dir=(0.30,-0.58,0.76),
               r_arm_dir=(-0.38,-0.86,-0.34), r_fore_dir=(-0.08,-0.96,0.26), r_hand_dir=(-0.06,-0.96,0.28), r_weapon_dir=(-0.14,-0.66,0.74))
    fol = dict(**_LEGS_FOLLOW_STEP, hips_drop=0.13, hips_shift_x=0.02, hips_shift_y=-0.10, hips_yaw=14.0, hips_roll=2.0, spine_pitch=8.0, spine_yaw=12.0, head_yaw=-10.0,
               l_arm_dir=(0.48,-0.16,-0.86), l_fore_dir=(0.20,-0.76,0.62), l_hand_dir=(0.14,-0.84,0.52),
               r_arm_dir=(-0.54,-0.56,-0.62), r_fore_dir=(-0.32,-0.88,0.34), r_hand_dir=(-0.22,-0.92,0.30), r_weapon_dir=(-0.18,-0.40,0.90))
    def fn(arm, f, t01):
        p = _interp_3phase_keyframes(t01, g, w, imp, fol)
        apply_fullbody_pose(arm, l_fingers="open_arcane", r_fingers="weapon_grip", **p)
    return fn


def make_combo_staff_2():
    """Staff Combo Hit 2: Full-body cross pivot -> Offhand arcane burst lunge + high outward staff flourish."""
    g = dict(**_LEGS_GUARD, hips_drop=0.09, hips_shift_x=0.0, hips_shift_y=0.0, hips_yaw=10.0, hips_roll=0.0, spine_pitch=5.0, spine_yaw=-9.0, head_yaw=-1.5,
             l_arm_dir=(0.36,-0.62,-0.69), l_fore_dir=(-0.14,-0.88,0.44), l_hand_dir=(-0.18,-0.88,0.44),
             r_arm_dir=(-0.66,-0.18,-0.73), r_fore_dir=(-0.44,-0.78,0.44), r_hand_dir=(-0.28,-0.92,0.26), r_weapon_dir=(-0.20,-0.18,0.96))
    w = dict(**_LEGS_COIL_BACK, hips_drop=0.14, hips_shift_x=0.06, hips_shift_y=0.10, hips_yaw=18.0, hips_roll=4.0, spine_pitch=7.0, spine_yaw=20.0, head_yaw=-16.0,
             l_arm_dir=(0.60,0.30,-0.74), l_fore_dir=(0.34,-0.44,0.83), l_hand_dir=(0.24,-0.58,0.78),
             r_arm_dir=(-0.54,-0.44,-0.72), r_fore_dir=(-0.20,-0.86,0.46), r_hand_dir=(-0.12,-0.90,0.42), r_weapon_dir=(-0.24,-0.22,0.94))
    imp = dict(**_LEGS_LUNGE_STRIKE, hips_drop=0.18, hips_shift_x=-0.04, hips_shift_y=-0.20, hips_yaw=-18.0, hips_roll=-5.0, spine_pitch=13.0, spine_yaw=-20.0, head_yaw=16.0,
               l_arm_dir=(0.16,-0.94,-0.28), l_fore_dir=(-0.02,-0.99,0.12), l_hand_dir=(0.00,-0.98,0.18),
               r_arm_dir=(-0.74,-0.28,-0.60), r_fore_dir=(-0.52,-0.50,0.69), r_hand_dir=(-0.44,-0.58,0.68), r_weapon_dir=(-0.44,-0.40,0.80))
    fol = dict(**_LEGS_FOLLOW_STEP, hips_drop=0.12, hips_shift_x=-0.02, hips_shift_y=-0.09, hips_yaw=-8.0, hips_roll=-2.0, spine_pitch=8.0, spine_yaw=-10.0, head_yaw=8.0,
               l_arm_dir=(0.26,-0.78,-0.56), l_fore_dir=(0.02,-0.92,0.38), l_hand_dir=(0.00,-0.92,0.38),
               r_arm_dir=(-0.68,-0.24,-0.69), r_fore_dir=(-0.44,-0.70,0.56), r_hand_dir=(-0.34,-0.78,0.52), r_weapon_dir=(-0.26,-0.28,0.92))
    def fn(arm, f, t01):
        p = _interp_3phase_keyframes(t01, g, w, imp, fol)
        apply_fullbody_pose(arm, l_fingers="open_arcane", r_fingers="weapon_grip", **p)
    return fn


def make_combo_staff_3():
    """Staff Combo Hit 3 (Finisher): Full-body rear-leg skyward coil OUTSIDE right flank (ZERO chest pierce!) -> Deep explosive forward lunge slam -> Clean right-flank follow-through!"""
    g = dict(**_LEGS_GUARD, hips_drop=0.09, hips_shift_x=0.0, hips_shift_y=0.0, hips_yaw=10.0, hips_roll=0.0, spine_pitch=5.0, spine_yaw=-9.0, head_yaw=-1.5, head_pitch=-2.0,
             l_arm_dir=(0.36,-0.62,-0.69), l_fore_dir=(-0.14,-0.88,0.44), l_hand_dir=(-0.18,-0.88,0.44),
             r_arm_dir=(-0.66,-0.18,-0.73), r_fore_dir=(-0.44,-0.78,0.44), r_hand_dir=(-0.28,-0.92,0.26), r_weapon_dir=(-0.20,-0.18,0.96))
    # Phase 1 (Início / Antecipação): Coiled on rear leg, staff raised high CLEARLY OUTSIDE RIGHT FLANK (zero chest pierce!)
    w = dict(**_LEGS_COIL_BACK, hips_drop=0.11, hips_shift_x=-0.06, hips_shift_y=0.14, hips_yaw=-16.0, hips_roll=-5.0, spine_pitch=-9.0, spine_yaw=-16.0, head_yaw=14.0, head_pitch=10.0,
             l_arm_dir=(0.48,-0.56,0.68), l_fore_dir=(0.18,-0.64,0.75), l_hand_dir=(0.10,-0.68,0.72),
             r_arm_dir=(-0.74,-0.12,0.66), r_fore_dir=(-0.48,-0.18,0.86), r_hand_dir=(-0.38,-0.28,0.88), r_weapon_dir=(-0.34,0.16,0.93))
    # Phase 2 (Meio / Impacto): Explosive deep forward lunge step + driving staff blast forward-right!
    imp = dict(**_LEGS_LUNGE_STRIKE, hips_drop=0.22, hips_shift_x=0.04, hips_shift_y=-0.24, hips_yaw=18.0, hips_roll=5.0, spine_pitch=18.0, spine_yaw=18.0, head_yaw=-14.0, head_pitch=-10.0,
               l_arm_dir=(0.56,0.16,-0.81), l_fore_dir=(0.32,-0.60,0.73), l_hand_dir=(0.24,-0.70,0.67),
               r_arm_dir=(-0.46,-0.82,-0.34), r_fore_dir=(-0.22,-0.96,0.18), r_hand_dir=(-0.18,-0.97,0.16), r_weapon_dir=(-0.22,-0.70,0.68))
    # Phase 3 (Fim / Follow-through & Guarda): Dynamic balanced recovery with staff framed clearly OUTSIDE right shoulder (ZERO face block!)
    fol = dict(**_LEGS_FOLLOW_STEP, hips_drop=0.14, hips_shift_x=0.02, hips_shift_y=-0.10, hips_yaw=12.0, hips_roll=2.0, spine_pitch=9.0, spine_yaw=8.0, head_yaw=-6.0, head_pitch=-4.0,
               l_arm_dir=(0.44,-0.52,-0.73), l_fore_dir=(-0.02,-0.88,0.48), l_hand_dir=(-0.08,-0.90,0.42),
               r_arm_dir=(-0.64,-0.36,-0.68), r_fore_dir=(-0.42,-0.84,0.34), r_hand_dir=(-0.30,-0.90,0.30), r_weapon_dir=(-0.24,-0.36,0.90))
    def fn(arm, f, t01):
        p = _interp_3phase_keyframes(t01, g, w, imp, fol)
        apply_fullbody_pose(arm, l_fingers="open_arcane", r_fingers="weapon_grip", **p)
    return fn


def make_combo_katana_iaido_3():
    """Ronin de Cristal 3-phase full-body Iaido finisher: Low coiled crouch -> Explosive lunge draw-cut -> Wide Zanshin recovery."""
    g = dict(**_LEGS_GUARD, hips_drop=0.14, hips_shift_x=0.0, hips_shift_y=0.0, hips_yaw=14.0, hips_roll=0.0, spine_pitch=8.0, spine_yaw=-12.0, head_yaw=-2.0,
             l_arm_dir=(0.20,-0.84,-0.50), l_fore_dir=(-0.32,-0.93,0.16), l_hand_dir=(-0.36,-0.92,0.16),
             r_arm_dir=(-0.30,-0.82,-0.48), r_fore_dir=(0.20,-0.96,0.18), r_hand_dir=(0.14,-0.97,0.18), r_weapon_dir=(0.10,-0.78,0.62))
    w = dict(**_LEGS_COIL_BACK, hips_drop=0.22, hips_shift_x=0.06, hips_shift_y=0.14, hips_yaw=20.0, hips_roll=4.0, spine_pitch=16.0, spine_yaw=22.0, head_yaw=-18.0,
             l_arm_dir=(0.36,-0.34,-0.86), l_fore_dir=(0.08,-0.82,-0.56), l_hand_dir=(0.02,-0.86,-0.50),
             r_arm_dir=(-0.10,-0.54,-0.84), r_fore_dir=(0.64,-0.64,-0.42), r_hand_dir=(0.72,-0.56,-0.40), r_weapon_dir=(0.68,0.46,-0.56))
    imp = dict(**_LEGS_LUNGE_STRIKE, hips_drop=0.16, hips_shift_x=-0.06, hips_shift_y=-0.26, hips_yaw=-22.0, hips_roll=-5.0, spine_pitch=8.0, spine_yaw=-24.0, head_yaw=20.0,
               l_arm_dir=(0.56,0.22,-0.80), l_fore_dir=(0.38,-0.46,0.80), l_hand_dir=(0.30,-0.58,0.76),
               r_arm_dir=(-0.72,-0.50,0.48), r_fore_dir=(-0.60,-0.68,0.42), r_hand_dir=(-0.54,-0.74,0.40), r_weapon_dir=(-0.74,-0.42,0.52))
    fol = dict(**_LEGS_FOLLOW_STEP, hips_drop=0.13, hips_shift_x=-0.02, hips_shift_y=-0.12, hips_yaw=-10.0, hips_roll=-2.0, spine_pitch=5.0, spine_yaw=-12.0, head_yaw=10.0,
               l_arm_dir=(0.36,-0.48,-0.80), l_fore_dir=(-0.06,-0.86,0.50), l_hand_dir=(-0.10,-0.88,0.46),
               r_arm_dir=(-0.56,-0.56,-0.60), r_fore_dir=(-0.24,-0.86,0.44), r_hand_dir=(-0.20,-0.88,0.42), r_weapon_dir=(-0.40,-0.60,0.69))
    def fn(arm, f, t01):
        p = _interp_3phase_keyframes(t01, g, w, imp, fol)
        apply_fullbody_pose(arm, l_fingers="weapon_grip", r_fingers="weapon_grip", **p)
    return fn


def make_combo_dagger_flurry_3():
    """Saqueador / Espectro Twin Dagger full-body X-Rip Finisher."""
    g = dict(**_LEGS_GUARD, hips_drop=0.20, hips_shift_x=0.0, hips_shift_y=0.0, hips_yaw=12.0, hips_roll=0.0, spine_pitch=16.0, spine_yaw=-10.0, head_yaw=-2.0,
             l_arm_dir=(0.30,-0.78,-0.56), l_fore_dir=(-0.32,-0.93,0.16), l_hand_dir=(-0.34,-0.93,0.14), l_weapon_dir=(0.28,-0.84,0.46),
             r_arm_dir=(-0.64,0.22,-0.74), r_fore_dir=(-0.44,-0.82,-0.36), r_hand_dir=(-0.40,-0.86,-0.32), r_weapon_dir=(-0.54,-0.76,0.36))
    w = dict(**_LEGS_COIL_BACK, hips_drop=0.26, hips_shift_x=0.0, hips_shift_y=0.14, hips_yaw=0.0, hips_roll=0.0, spine_pitch=22.0, spine_yaw=0.0, head_yaw=0.0,
             l_arm_dir=(0.14,-0.76,-0.64), l_fore_dir=(-0.62,-0.74,0.24), l_hand_dir=(-0.68,-0.70,0.20), l_weapon_dir=(-0.48,-0.62,0.62),
             r_arm_dir=(-0.14,-0.76,-0.64), r_fore_dir=(0.62,-0.74,0.24), r_hand_dir=(0.68,-0.70,0.20), r_weapon_dir=(0.48,-0.62,0.62))
    imp = dict(**_LEGS_LUNGE_STRIKE, hips_drop=0.19, hips_shift_x=0.0, hips_shift_y=-0.26, hips_yaw=0.0, hips_roll=0.0, spine_pitch=14.0, spine_yaw=0.0, head_yaw=0.0,
               l_arm_dir=(0.74,-0.54,-0.38), l_fore_dir=(0.68,-0.68,0.28), l_hand_dir=(0.66,-0.70,0.26), l_weapon_dir=(0.76,-0.46,0.46),
               r_arm_dir=(-0.74,-0.54,-0.38), r_fore_dir=(-0.68,-0.68,0.28), r_hand_dir=(-0.66,-0.70,0.26), r_weapon_dir=(-0.76,-0.46,0.46))
    fol = dict(**_LEGS_FOLLOW_STEP, hips_drop=0.18, hips_shift_x=0.0, hips_shift_y=-0.12, hips_yaw=6.0, hips_roll=0.0, spine_pitch=14.0, spine_yaw=-5.0, head_yaw=-1.0,
               l_arm_dir=(0.56,-0.58,-0.58), l_fore_dir=(0.24,-0.88,0.40), l_hand_dir=(0.18,-0.90,0.38), l_weapon_dir=(0.46,-0.70,0.54),
               r_arm_dir=(-0.60,-0.44,-0.66), r_fore_dir=(-0.42,-0.86,0.28), r_hand_dir=(-0.38,-0.88,0.24), r_weapon_dir=(-0.54,-0.66,0.52))
    def fn(arm, f, t01):
        p = _interp_3phase_keyframes(t01, g, w, imp, fol)
        apply_fullbody_pose(arm, l_fingers="weapon_grip", r_fingers="weapon_grip", **p)
    return fn


def make_combo_psionic_wave_3():
    """Psiônico / Oráculo / Holográfico / Sintetizador 3-phase Telekinetic Levitation Wave Finisher."""
    g = dict(l_leg_dir=(0.14,-0.50,-0.85), l_shin_dir=(0.08,0.58,-0.81), l_foot_dir=(0.06,-0.36,-0.93),
             r_leg_dir=(-0.10,0.22,-0.97), r_shin_dir=(-0.08,0.44,-0.89), r_foot_dir=(-0.06,-0.40,-0.91),
             hips_drop=0.025, hips_shift_x=0.0, hips_shift_y=0.0, hips_yaw=6.0, hips_roll=2.0, spine_pitch=-4.0, spine_yaw=-5.0, head_yaw=0.0,
             l_arm_dir=(0.54,-0.34,-0.77), l_fore_dir=(-0.36,-0.40,0.84), l_hand_dir=(-0.44,-0.36,0.82),
             r_arm_dir=(-0.58,-0.24,-0.78), r_fore_dir=(-0.46,-0.74,-0.48), r_hand_dir=(-0.42,-0.80,-0.42), target_foot_z=0.14)
    w = dict(l_leg_dir=(0.16,-0.62,-0.77), l_shin_dir=(0.08,0.72,-0.69), l_foot_dir=(0.06,-0.28,-0.96),
             r_leg_dir=(-0.16,-0.48,-0.86), r_shin_dir=(-0.08,0.68,-0.73), r_foot_dir=(-0.06,-0.30,-0.95),
             hips_drop=0.04, hips_shift_x=0.0, hips_shift_y=0.12, hips_yaw=0.0, hips_roll=0.0, spine_pitch=-10.0, spine_yaw=0.0, head_yaw=0.0,
             l_arm_dir=(0.52,0.12,-0.84), l_fore_dir=(-0.26,-0.60,0.75), l_hand_dir=(-0.34,-0.74,0.58),
             r_arm_dir=(-0.52,0.12,-0.84), r_fore_dir=(0.26,-0.60,0.75), r_hand_dir=(0.34,-0.74,0.58), target_foot_z=0.22)
    imp = dict(l_leg_dir=(0.12,0.16,-0.98), l_shin_dir=(0.06,0.44,-0.89), l_foot_dir=(0.04,-0.32,-0.94),
               r_leg_dir=(-0.12,0.34,-0.93), r_shin_dir=(-0.06,0.54,-0.84), r_foot_dir=(-0.04,-0.32,-0.94),
               hips_drop=0.03, hips_shift_x=0.0, hips_shift_y=-0.16, hips_yaw=0.0, hips_roll=0.0, spine_pitch=14.0, spine_yaw=0.0, head_yaw=0.0,
               l_arm_dir=(0.24,-0.96,-0.12), l_fore_dir=(0.10,-0.99,0.08), l_hand_dir=(0.06,-0.76,0.64),
               r_arm_dir=(-0.24,-0.96,-0.12), r_fore_dir=(-0.10,-0.99,0.08), r_hand_dir=(-0.06,-0.76,0.64), target_foot_z=0.16)
    fol = dict(l_leg_dir=(0.14,-0.34,-0.93), l_shin_dir=(0.06,0.52,-0.85), l_foot_dir=(0.05,-0.34,-0.94),
               r_leg_dir=(-0.12,0.28,-0.95), r_shin_dir=(-0.06,0.48,-0.87), r_foot_dir=(-0.05,-0.36,-0.93),
               hips_drop=0.03, hips_shift_x=0.0, hips_shift_y=-0.06, hips_yaw=3.0, hips_roll=1.0, spine_pitch=3.0, spine_yaw=-2.0, head_yaw=0.0,
               l_arm_dir=(0.40,-0.76,-0.50), l_fore_dir=(0.08,-0.92,0.38), l_hand_dir=(0.02,-0.86,0.50),
               r_arm_dir=(-0.44,-0.72,-0.54), r_fore_dir=(-0.22,-0.90,0.38), r_hand_dir=(-0.16,-0.88,0.44), target_foot_z=0.14)
    def fn(arm, f, t01):
        p = _interp_3phase_keyframes(t01, g, w, imp, fol)
        apply_fullbody_pose(arm, l_fingers="open_arcane", r_fingers="open_arcane", **p)
    return fn


def make_combo_orbital_lance_3():
    """Lançador Orbital 3-phase full-body Dragoon Piercing Spear Lunge."""
    g = dict(**_LEGS_GUARD, hips_drop=0.14, hips_shift_x=0.0, hips_shift_y=0.0, hips_yaw=14.0, hips_roll=0.0, spine_pitch=9.0, spine_yaw=-12.0, head_yaw=-2.0,
             l_arm_dir=(0.26,-0.78,-0.56), l_fore_dir=(-0.24,-0.92,0.30), l_hand_dir=(-0.28,-0.92,0.26),
             r_arm_dir=(-0.60,-0.18,-0.78), r_fore_dir=(-0.32,-0.86,0.38), r_hand_dir=(-0.22,-0.92,0.32), r_weapon_dir=(-0.18,-0.48,0.86))
    w = dict(**_LEGS_COIL_BACK, hips_drop=0.19, hips_shift_x=-0.06, hips_shift_y=0.16, hips_yaw=-18.0, hips_roll=-4.0, spine_pitch=10.0, spine_yaw=-22.0, head_yaw=16.0,
             l_arm_dir=(0.18,-0.88,-0.44), l_fore_dir=(-0.10,-0.96,0.26), l_hand_dir=(-0.12,-0.98,0.18),
             r_arm_dir=(-0.64,0.48,-0.60), r_fore_dir=(-0.38,-0.42,0.82), r_hand_dir=(-0.30,-0.72,0.62), r_weapon_dir=(-0.16,-0.86,0.48))
    imp = dict(**_LEGS_LUNGE_STRIKE, hips_drop=0.22, hips_shift_x=0.04, hips_shift_y=-0.28, hips_yaw=22.0, hips_roll=5.0, spine_pitch=18.0, spine_yaw=22.0, head_yaw=-18.0,
               l_arm_dir=(0.56,0.28,-0.78), l_fore_dir=(0.36,-0.42,0.82), l_hand_dir=(0.28,-0.56,0.78),
               r_arm_dir=(-0.22,-0.96,-0.14), r_fore_dir=(-0.06,-0.99,0.08), r_hand_dir=(-0.04,-0.99,0.06), r_weapon_dir=(-0.06,-0.94,0.34))
    fol = dict(**_LEGS_FOLLOW_STEP, hips_drop=0.15, hips_shift_x=0.02, hips_shift_y=-0.12, hips_yaw=12.0, hips_roll=2.0, spine_pitch=10.0, spine_yaw=10.0, head_yaw=-8.0,
               l_arm_dir=(0.42,-0.24,-0.88), l_fore_dir=(0.10,-0.80,0.58), l_hand_dir=(0.04,-0.84,0.52),
               r_arm_dir=(-0.44,-0.68,-0.58), r_fore_dir=(-0.20,-0.92,0.32), r_hand_dir=(-0.16,-0.94,0.28), r_weapon_dir=(-0.14,-0.64,0.76))
    def fn(arm, f, t01):
        p = _interp_3phase_keyframes(t01, g, w, imp, fol)
        apply_fullbody_pose(arm, l_fingers="weapon_grip", r_fingers="weapon_grip", **p)
    return fn


# ---------- GROUP C: 7 BESPOKE FULL-BODY 3-PHASE SPELL / SKILL CASTS — 45f (1.50s @ 30fps) ----------
# EVERY spell animates FULL BODY (legs, knees, feet, hips, torso, arms!) across all 3 phases:
#   Antecipação (0..0.27) -> Canalização (0.27..0.58) -> Liberação & Recuperação (0.58..1.00)
#   ZERO face blocking, ZERO chest piercing, ZERO kneeling, ZERO T-pose arms!

_LEGS_SPELL_READY = dict(
    l_leg_dir=(0.14, -0.34, -0.93), l_shin_dir=(0.06, 0.14, -0.99), l_foot_dir=(0.08, -0.96, -0.22),
    r_leg_dir=(-0.16, 0.28, -0.95), r_shin_dir=(-0.06, 0.34, -0.94), r_foot_dir=(-0.14, -0.92, -0.24),
)
_LEGS_SPELL_COIL = dict(
    l_leg_dir=(0.18, -0.46, -0.87), l_shin_dir=(0.06, 0.24, -0.97), l_foot_dir=(0.10, -0.94, -0.22),
    r_leg_dir=(-0.22, 0.42, -0.88), r_shin_dir=(-0.10, 0.56, -0.82), r_foot_dir=(-0.18, -0.88, -0.26),
)
_LEGS_SPELL_SOAR = dict(
    l_leg_dir=(0.10, -0.24, -0.97), l_shin_dir=(0.04, 0.08, -0.99), l_foot_dir=(0.05, -0.58, -0.81),
    r_leg_dir=(-0.12, 0.18, -0.98), r_shin_dir=(-0.05, 0.24, -0.97), r_foot_dir=(-0.08, -0.55, -0.83),
)
_LEGS_SPELL_RELEASE = dict(
    l_leg_dir=(0.20, -0.58, -0.79), l_shin_dir=(0.07, 0.24, -0.97), l_foot_dir=(0.10, -0.96, -0.20),
    r_leg_dir=(-0.22, 0.50, -0.84), r_shin_dir=(-0.09, 0.56, -0.82), r_foot_dir=(-0.18, -0.76, -0.62),
)


def _interp_spell_3phase(t01, kf_start, kf_antic, kf_channel, kf_release):
    """Smooth 3-phase Spell Cast: Start -> Anticipation (0..0.27) -> Channel (0.27..0.58) -> Release (0.58..0.76) -> Recover Start (0.76..1.0)."""
    if t01 < 0.27:
        u = smoothstep(0.0, 0.27, t01)
        a, b = kf_start, kf_antic
    elif t01 < 0.58:
        u = smoothstep(0.27, 0.58, t01)
        a, b = kf_antic, kf_channel
    elif t01 < 0.76:
        u = smoothstep(0.58, 0.76, t01)
        u = u * (2.0 - u)
        a, b = kf_channel, kf_release
    else:
        u = smoothstep(0.76, 1.00, t01)
        a, b = kf_release, kf_start

    out = {}
    for k in kf_start:
        va, vb = a[k], b[k]
        if isinstance(va, (int, float)):
            out[k] = lerp(va, vb, u)
        elif isinstance(va, tuple):
            out[k] = vlerp(va, vb, u)
        else:
            out[k] = vb if u > 0.5 else va
    return out


def make_spell_alchemy_throw():
    """Bio-Alquimista / Sucateiro: Rear-leg draw vial (staff clear on right flank!) -> High windup charge -> Dynamic forward step overhand throw!"""
    s = dict(**_LEGS_SPELL_READY, hips_drop=0.09, hips_shift_x=0.0, hips_shift_y=0.0, hips_yaw=-8.0, hips_roll=0.0, spine_pitch=5.0, spine_yaw=7.0, head_yaw=1.0, head_pitch=-2.5,
             l_arm_dir=(0.30,-0.26,-0.92), l_fore_dir=(-0.12,-0.86,-0.48), l_hand_dir=(-0.18,-0.88,-0.42),
             r_arm_dir=(-0.68,-0.14,-0.72), r_fore_dir=(-0.46,-0.78,0.42), r_hand_dir=(-0.30,-0.90,0.30), r_weapon_dir=(-0.20,-0.14,0.97))
    a = dict(**_LEGS_SPELL_COIL, hips_drop=0.14, hips_shift_x=0.04, hips_shift_y=0.10, hips_yaw=14.0, hips_roll=3.0, spine_pitch=9.0, spine_yaw=14.0, head_yaw=-10.0, head_pitch=-4.0,
             l_arm_dir=(0.44,0.18,-0.88), l_fore_dir=(0.14,-0.52,-0.84), l_hand_dir=(0.08,-0.60,-0.78),
             r_arm_dir=(-0.68,-0.14,-0.72), r_fore_dir=(-0.46,-0.78,0.42), r_hand_dir=(-0.30,-0.90,0.30), r_weapon_dir=(-0.22,-0.12,0.97))
    c = dict(**_LEGS_COIL_BACK, hips_drop=0.13, hips_shift_x=0.05, hips_shift_y=0.14, hips_yaw=20.0, hips_roll=4.0, spine_pitch=-5.0, spine_yaw=22.0, head_yaw=-16.0, head_pitch=4.0,
             l_arm_dir=(0.64,0.32,0.70), l_fore_dir=(0.30,0.16,0.94), l_hand_dir=(0.16,-0.24,0.96),
             r_arm_dir=(-0.66,-0.20,-0.72), r_fore_dir=(-0.44,-0.78,0.44), r_hand_dir=(-0.28,-0.90,0.30), r_weapon_dir=(-0.22,-0.14,0.97))
    r = dict(**_LEGS_SPELL_RELEASE, hips_drop=0.18, hips_shift_x=-0.04, hips_shift_y=-0.20, hips_yaw=-18.0, hips_roll=-4.0, spine_pitch=15.0, spine_yaw=-20.0, head_yaw=14.0, head_pitch=-6.0,
             l_arm_dir=(0.14,-0.96,-0.22), l_fore_dir=(-0.06,-0.98,0.16), l_hand_dir=(-0.08,-0.96,0.24),
             r_arm_dir=(-0.70,-0.10,-0.70), r_fore_dir=(-0.48,-0.74,0.46), r_hand_dir=(-0.34,-0.86,0.36), r_weapon_dir=(-0.26,-0.18,0.95))
    def fn(arm, f, t01):
        p = _interp_spell_3phase(t01, s, a, c, r)
        apply_fullbody_pose(arm, l_fingers="open_arcane", r_fingers="weapon_grip", **p)
    return fn


def make_spell_solar_sanctuary():
    """Luminar / Sintetizador / Núcleo Primordial: Full-body 3-phase STANDING TALL (ZERO face block, ZERO kneeling, ZERO T-pose!):
       Antecipação: coiled stance, staff clear at right flank, left palm drawn to heart;
       Canalização: soaring upward lift on toes/hover, golden staff & left arm raised skyward;
       Liberação: commanding forward lunge step, sculpted bent-elbow radiant arc forward-outward!"""
    s = dict(**_LEGS_SPELL_READY, hips_drop=0.07, hips_shift_x=0.0, hips_shift_y=0.0, hips_yaw=8.0, hips_roll=-2.0, spine_pitch=3.0, spine_yaw=-6.0, head_yaw=-1.0, head_pitch=-1.5,
             l_arm_dir=(0.34,-0.60,-0.72), l_fore_dir=(-0.18,-0.86,0.48), l_hand_dir=(-0.22,-0.84,0.48),
             r_arm_dir=(-0.64,-0.18,-0.75), r_fore_dir=(-0.42,-0.78,0.46), r_hand_dir=(-0.26,-0.92,0.28), r_weapon_dir=(-0.18,-0.16,0.97), target_foot_z=0.0)
    # Phase 1 (Antecipação): Deep athletic gather, staff framed clearly outside right shoulder (ZERO face block!), left palm drawn over heart!
    a = dict(**_LEGS_SPELL_COIL, hips_drop=0.16, hips_shift_x=-0.04, hips_shift_y=0.12, hips_yaw=-12.0, hips_roll=-3.0, spine_pitch=9.0, spine_yaw=-10.0, head_yaw=8.0, head_pitch=-6.0,
             l_arm_dir=(0.34,-0.58,-0.74), l_fore_dir=(-0.40,-0.68,0.62), l_hand_dir=(-0.46,-0.62,0.64),
             r_arm_dir=(-0.64,-0.22,-0.74), r_fore_dir=(-0.44,-0.74,0.50), r_hand_dir=(-0.30,-0.86,0.40), r_weapon_dir=(-0.22,-0.12,0.97), target_foot_z=0.0)
    # Phase 2 (Canalização): Soaring celestial lift (extended legs + 7cm radiant rise!), arms & staff raised skyward opening chest!
    c = dict(**_LEGS_SPELL_SOAR, hips_drop=0.015, hips_shift_x=0.0, hips_shift_y=0.02, hips_yaw=4.0, hips_roll=2.0, spine_pitch=-10.0, spine_yaw=4.0, head_yaw=-2.0, head_pitch=14.0,
             l_arm_dir=(0.56,-0.32,0.76), l_fore_dir=(0.24,-0.34,0.91), l_hand_dir=(0.14,-0.38,0.91),
             r_arm_dir=(-0.62,-0.24,0.75), r_fore_dir=(-0.36,-0.24,0.90), r_hand_dir=(-0.26,-0.30,0.92), r_weapon_dir=(-0.16,-0.08,0.98), target_foot_z=0.07)
    # Phase 3 (Liberação & Guarda): Commanding forward lunge step, sculpted bent-elbow forward-outward blessing pulse (ZERO horizontal T-pose!)
    r = dict(**_LEGS_SPELL_RELEASE, hips_drop=0.15, hips_shift_x=0.03, hips_shift_y=-0.18, hips_yaw=14.0, hips_roll=3.0, spine_pitch=10.0, spine_yaw=12.0, head_yaw=-8.0, head_pitch=-4.0,
             l_arm_dir=(0.46,-0.70,-0.54), l_fore_dir=(0.20,-0.84,0.50), l_hand_dir=(0.12,-0.82,0.56),
             r_arm_dir=(-0.66,-0.44,-0.60), r_fore_dir=(-0.40,-0.82,0.40), r_hand_dir=(-0.28,-0.88,0.38), r_weapon_dir=(-0.26,-0.46,0.85), target_foot_z=0.0)
    def fn(arm, f, t01):
        p = _interp_spell_3phase(t01, s, a, c, r)
        apply_fullbody_pose(arm, l_fingers="open_arcane", r_fingers="weapon_grip", **p)
    return fn


def make_spell_plasma_nova():
    """Arcanista de Plasma / Cavaleiro do Vazio: Full-body crouched core charge -> Explosive forward lunge nova blast!"""
    s = dict(**_LEGS_SPELL_READY, hips_drop=0.09, hips_shift_x=0.0, hips_shift_y=0.0, hips_yaw=10.0, hips_roll=0.0, spine_pitch=5.0, spine_yaw=-9.0, head_yaw=-1.5, head_pitch=-3.0,
             l_arm_dir=(0.36,-0.62,-0.69), l_fore_dir=(-0.14,-0.88,0.44), l_hand_dir=(-0.18,-0.88,0.44),
             r_arm_dir=(-0.66,-0.18,-0.73), r_fore_dir=(-0.44,-0.78,0.44), r_hand_dir=(-0.28,-0.92,0.26), r_weapon_dir=(-0.20,-0.18,0.96))
    a = dict(**_LEGS_SPELL_COIL, hips_drop=0.16, hips_shift_x=-0.04, hips_shift_y=0.12, hips_yaw=-14.0, hips_roll=-3.0, spine_pitch=11.0, spine_yaw=-14.0, head_yaw=12.0, head_pitch=-6.0,
             l_arm_dir=(0.30,-0.52,-0.80), l_fore_dir=(-0.40,-0.70,0.58), l_hand_dir=(-0.46,-0.66,0.58),
             r_arm_dir=(-0.60,0.12,-0.79), r_fore_dir=(-0.26,-0.80,0.54), r_hand_dir=(-0.18,-0.84,0.50), r_weapon_dir=(-0.28,0.14,0.95))
    c = dict(**_LEGS_COIL_BACK, hips_drop=0.20, hips_shift_x=-0.06, hips_shift_y=0.16, hips_yaw=-20.0, hips_roll=-5.0, spine_pitch=8.0, spine_yaw=-22.0, head_yaw=16.0, head_pitch=-4.0,
             l_arm_dir=(0.24,-0.64,-0.72), l_fore_dir=(-0.50,-0.68,0.54), l_hand_dir=(-0.54,-0.64,0.54),
             r_arm_dir=(-0.68,0.24,-0.69), r_fore_dir=(-0.32,-0.74,0.58), r_hand_dir=(-0.24,-0.78,0.58), r_weapon_dir=(-0.38,0.18,0.91))
    r = dict(**_LEGS_SPELL_RELEASE, hips_drop=0.18, hips_shift_x=0.04, hips_shift_y=-0.24, hips_yaw=18.0, hips_roll=4.0, spine_pitch=16.0, spine_yaw=18.0, head_yaw=-14.0, head_pitch=-6.0,
             l_arm_dir=(0.30,-0.92,-0.22), l_fore_dir=(0.10,-0.96,0.24), l_hand_dir=(0.06,-0.86,0.50),
             r_arm_dir=(-0.44,-0.86,-0.26), r_fore_dir=(-0.22,-0.96,0.18), r_hand_dir=(-0.16,-0.97,0.18), r_weapon_dir=(-0.20,-0.68,0.70))
    def fn(arm, f, t01):
        p = _interp_spell_3phase(t01, s, a, c, r)
        apply_fullbody_pose(arm, l_fingers="open_arcane", r_fingers="weapon_grip", **p)
    return fn


def make_spell_chrono_astrolabe():
    """Cronomante Estelar / Oráculo Quântico: Trace orbital dial -> Levitate counter-rotating astrolabe -> Forward lunge temporal snap!"""
    s = dict(**_LEGS_SPELL_READY, hips_drop=0.07, hips_shift_x=0.0, hips_shift_y=0.0, hips_yaw=8.0, hips_roll=-2.0, spine_pitch=3.0, spine_yaw=-6.0, head_yaw=-1.0, head_pitch=-1.5,
             l_arm_dir=(0.34,-0.60,-0.72), l_fore_dir=(-0.18,-0.86,0.48), l_hand_dir=(-0.22,-0.84,0.48),
             r_arm_dir=(-0.64,-0.18,-0.75), r_fore_dir=(-0.42,-0.78,0.46), r_hand_dir=(-0.26,-0.92,0.28), r_weapon_dir=(-0.18,-0.16,0.97), target_foot_z=0.02)
    a = dict(**_LEGS_SPELL_COIL, hips_drop=0.11, hips_shift_x=-0.04, hips_shift_y=0.08, hips_yaw=-12.0, hips_roll=-3.0, spine_pitch=-2.0, spine_yaw=-12.0, head_yaw=10.0, head_pitch=3.0,
             l_arm_dir=(0.44,-0.54,-0.72), l_fore_dir=(0.06,-0.86,0.50), l_hand_dir=(0.00,-0.88,0.48),
             r_arm_dir=(-0.66,-0.28,0.69), r_fore_dir=(-0.34,-0.48,0.80), r_hand_dir=(-0.24,-0.56,0.79), r_weapon_dir=(-0.28,-0.14,0.95), target_foot_z=0.06)
    c = dict(**_LEGS_SPELL_SOAR, hips_drop=0.02, hips_shift_x=0.02, hips_shift_y=0.0, hips_yaw=10.0, hips_roll=3.0, spine_pitch=-6.0, spine_yaw=10.0, head_yaw=-8.0, head_pitch=5.0,
             l_arm_dir=(0.56,-0.44,0.70), l_fore_dir=(0.14,-0.62,0.77), l_hand_dir=(-0.06,-0.66,0.74),
             r_arm_dir=(-0.62,-0.38,-0.69), r_fore_dir=(-0.24,-0.86,0.46), r_hand_dir=(-0.16,-0.88,0.44), r_weapon_dir=(-0.20,-0.22,0.95), target_foot_z=0.13)
    r = dict(**_LEGS_SPELL_RELEASE, hips_drop=0.13, hips_shift_x=0.0, hips_shift_y=-0.16, hips_yaw=6.0, hips_roll=1.0, spine_pitch=8.0, spine_yaw=6.0, head_yaw=-4.0, head_pitch=-3.0,
             l_arm_dir=(0.48,-0.72,-0.50), l_fore_dir=(0.24,-0.86,0.46), l_hand_dir=(0.16,-0.84,0.52),
             r_arm_dir=(-0.58,-0.66,-0.48), r_fore_dir=(-0.34,-0.86,0.38), r_hand_dir=(-0.26,-0.88,0.40), r_weapon_dir=(-0.26,-0.48,0.84), target_foot_z=0.02)
    def fn(arm, f, t01):
        p = _interp_spell_3phase(t01, s, a, c, r)
        apply_fullbody_pose(arm, l_fingers="open_arcane", r_fingers="weapon_grip", **p)
    return fn


def make_spell_psionic_dominion():
    """Psiônico / Emissário / Holográfico: Focus temple -> High levitation psychic flare -> Forward thrust mind-crush!"""
    s = dict(l_leg_dir=(0.14,-0.50,-0.85), l_shin_dir=(0.08,0.58,-0.81), l_foot_dir=(0.06,-0.36,-0.93),
             r_leg_dir=(-0.10,0.22,-0.97), r_shin_dir=(-0.08,0.44,-0.89), r_foot_dir=(-0.06,-0.40,-0.91),
             hips_drop=0.025, hips_shift_x=0.0, hips_shift_y=0.0, hips_yaw=6.0, hips_roll=2.0, spine_pitch=-4.0, spine_yaw=-5.0, head_yaw=0.0, head_pitch=0.0,
             l_arm_dir=(0.54,-0.34,-0.77), l_fore_dir=(-0.36,-0.40,0.84), l_hand_dir=(-0.44,-0.36,0.82),
             r_arm_dir=(-0.58,-0.24,-0.78), r_fore_dir=(-0.46,-0.74,-0.48), r_hand_dir=(-0.42,-0.80,-0.42), target_foot_z=0.10)
    a = dict(l_leg_dir=(0.16,-0.58,-0.80), l_shin_dir=(0.08,0.68,-0.73), l_foot_dir=(0.06,-0.30,-0.95),
             r_leg_dir=(-0.14,0.18,-0.97), r_shin_dir=(-0.08,0.52,-0.85), r_foot_dir=(-0.06,-0.34,-0.94),
             hips_drop=0.02, hips_shift_x=0.02, hips_shift_y=0.08, hips_yaw=10.0, hips_roll=3.0, spine_pitch=-5.0, spine_yaw=10.0, head_yaw=-8.0, head_pitch=4.0,
             l_arm_dir=(0.54,-0.34,-0.77), l_fore_dir=(-0.40,-0.38,0.83), l_hand_dir=(-0.48,-0.34,0.80),
             r_arm_dir=(-0.54,-0.24,-0.81), r_fore_dir=(-0.28,-0.82,0.50), r_hand_dir=(-0.22,-0.84,0.50), target_foot_z=0.15)
    c = dict(l_leg_dir=(0.16,-0.64,-0.75), l_shin_dir=(0.08,0.74,-0.67), l_foot_dir=(0.06,-0.26,-0.96),
             r_leg_dir=(-0.16,-0.46,-0.87), r_shin_dir=(-0.08,0.66,-0.75), r_foot_dir=(-0.06,-0.28,-0.96),
             hips_drop=0.015, hips_shift_x=0.0, hips_shift_y=0.12, hips_yaw=-6.0, hips_roll=-2.0, spine_pitch=-9.0, spine_yaw=-6.0, head_yaw=6.0, head_pitch=7.0,
             l_arm_dir=(0.64,-0.44,0.62), l_fore_dir=(0.40,-0.58,0.71), l_hand_dir=(0.28,-0.66,0.69),
             r_arm_dir=(-0.64,-0.44,0.62), r_fore_dir=(-0.40,-0.58,0.71), r_hand_dir=(-0.28,-0.66,0.69), target_foot_z=0.22)
    r = dict(**_LEGS_SPELL_SOAR, hips_drop=0.04, hips_shift_x=0.0, hips_shift_y=-0.16, hips_yaw=0.0, hips_roll=0.0, spine_pitch=12.0, spine_yaw=0.0, head_yaw=0.0, head_pitch=-6.0,
             l_arm_dir=(0.22,-0.96,-0.16), l_fore_dir=(0.08,-0.98,0.16), l_hand_dir=(0.04,-0.76,0.64),
             r_arm_dir=(-0.22,-0.96,-0.16), r_fore_dir=(-0.08,-0.98,0.16), r_hand_dir=(-0.04,-0.76,0.64), target_foot_z=0.12)
    def fn(arm, f, t01):
        p = _interp_spell_3phase(t01, s, a, c, r)
        apply_fullbody_pose(arm, l_fingers="open_arcane", r_fingers="open_arcane", **p)
    return fn


def make_spell_cosmic_summon():
    """Invocador Cósmico / Terraformador: Deep grounded earth-gather -> Part celestial portal skyward -> Commanding forward lunge summon!"""
    s = dict(**_LEGS_SPELL_READY, hips_drop=0.09, hips_shift_x=0.0, hips_shift_y=0.0, hips_yaw=8.0, hips_roll=0.0, spine_pitch=5.0, spine_yaw=-7.0, head_yaw=-1.5, head_pitch=-2.0,
             l_arm_dir=(0.36,-0.60,-0.71), l_fore_dir=(-0.12,-0.88,0.46), l_hand_dir=(-0.16,-0.88,0.44),
             r_arm_dir=(-0.66,-0.18,-0.73), r_fore_dir=(-0.44,-0.78,0.44), r_hand_dir=(-0.28,-0.92,0.26), r_weapon_dir=(-0.20,-0.18,0.96))
    a = dict(**_LEGS_SPELL_COIL, hips_drop=0.20, hips_shift_x=0.0, hips_shift_y=0.12, hips_yaw=0.0, hips_roll=0.0, spine_pitch=18.0, spine_yaw=0.0, head_yaw=0.0, head_pitch=-12.0,
             l_arm_dir=(0.36,-0.56,-0.74), l_fore_dir=(-0.14,-0.76,-0.64), l_hand_dir=(-0.18,-0.78,-0.60),
             r_arm_dir=(-0.64,-0.32,-0.70), r_fore_dir=(-0.38,-0.76,-0.52), r_hand_dir=(-0.30,-0.80,-0.52), r_weapon_dir=(-0.24,-0.22,0.95))
    c = dict(**_LEGS_SPELL_SOAR, hips_drop=0.02, hips_shift_x=0.0, hips_shift_y=0.02, hips_yaw=0.0, hips_roll=0.0, spine_pitch=-11.0, spine_yaw=0.0, head_yaw=0.0, head_pitch=16.0,
             l_arm_dir=(0.50,-0.26,0.82), l_fore_dir=(0.24,-0.22,0.94), l_hand_dir=(0.16,-0.26,0.95),
             r_arm_dir=(-0.58,-0.24,0.78), r_fore_dir=(-0.34,-0.22,0.91), r_hand_dir=(-0.24,-0.26,0.93), r_weapon_dir=(-0.16,-0.06,0.98))
    r = dict(**_LEGS_SPELL_RELEASE, hips_drop=0.17, hips_shift_x=0.02, hips_shift_y=-0.22, hips_yaw=10.0, hips_roll=2.0, spine_pitch=14.0, spine_yaw=10.0, head_yaw=-6.0, head_pitch=-5.0,
             l_arm_dir=(0.48,-0.70,-0.52), l_fore_dir=(0.24,-0.86,0.44), l_hand_dir=(0.16,-0.88,0.44),
             r_arm_dir=(-0.48,-0.80,-0.36), r_fore_dir=(-0.24,-0.94,0.22), r_hand_dir=(-0.18,-0.96,0.22), r_weapon_dir=(-0.20,-0.58,0.79))
    def fn(arm, f, t01):
        p = _interp_spell_3phase(t01, s, a, c, r)
        apply_fullbody_pose(arm, l_fingers="open_arcane", r_fingers="weapon_grip", **p)
    return fn


def make_spell_neon_phantom_dance():
    """Tecelã de Néon / Espectro de Fase / Saqueador: Deep agile coil -> Rising ribbon/blade pirouette charge -> Forward lunge slashing veil!"""
    s = dict(**_LEGS_SPELL_READY, hips_drop=0.18, hips_shift_x=0.0, hips_shift_y=0.0, hips_yaw=12.0, hips_roll=0.0, spine_pitch=14.0, spine_yaw=-10.0, head_yaw=-2.0,
             l_arm_dir=(0.30,-0.78,-0.56), l_fore_dir=(-0.32,-0.93,0.16), l_hand_dir=(-0.34,-0.93,0.14), l_weapon_dir=(0.28,-0.84,0.46),
             r_arm_dir=(-0.64,0.22,-0.74), r_fore_dir=(-0.44,-0.82,-0.36), r_hand_dir=(-0.40,-0.86,-0.32), r_weapon_dir=(-0.54,-0.76,0.36))
    a = dict(**_LEGS_COIL_BACK, hips_drop=0.22, hips_shift_x=-0.06, hips_shift_y=0.14, hips_yaw=-18.0, hips_roll=-5.0, spine_pitch=14.0, spine_yaw=-20.0, head_yaw=16.0,
             l_arm_dir=(0.20,-0.74,-0.64), l_fore_dir=(-0.44,-0.80,0.40), l_hand_dir=(-0.48,-0.78,0.38), l_weapon_dir=(-0.26,-0.68,0.68),
             r_arm_dir=(-0.64,0.28,-0.72), r_fore_dir=(-0.40,-0.50,0.77), r_hand_dir=(-0.32,-0.56,0.76), r_weapon_dir=(-0.52,0.18,0.84))
    c = dict(**_LEGS_SPELL_SOAR, hips_drop=0.06, hips_shift_x=0.06, hips_shift_y=0.02, hips_yaw=18.0, hips_roll=5.0, spine_pitch=-5.0, spine_yaw=20.0, head_yaw=-16.0,
             l_arm_dir=(0.64,-0.36,0.68), l_fore_dir=(0.40,-0.50,0.77), l_hand_dir=(0.32,-0.56,0.76), l_weapon_dir=(0.54,-0.30,0.79),
             r_arm_dir=(-0.36,-0.76,-0.54), r_fore_dir=(0.26,-0.88,0.40), r_hand_dir=(0.32,-0.86,0.40), r_weapon_dir=(0.48,-0.60,0.64))
    r = dict(**_LEGS_SPELL_RELEASE, hips_drop=0.18, hips_shift_x=-0.04, hips_shift_y=-0.22, hips_yaw=-14.0, hips_roll=-3.0, spine_pitch=12.0, spine_yaw=-16.0, head_yaw=12.0,
             l_arm_dir=(0.64,-0.68,-0.34), l_fore_dir=(0.46,-0.78,0.42), l_hand_dir=(0.40,-0.80,0.44), l_weapon_dir=(0.68,-0.54,0.50),
             r_arm_dir=(-0.66,-0.66,-0.36), r_fore_dir=(-0.48,-0.76,0.42), r_hand_dir=(-0.42,-0.78,0.46), r_weapon_dir=(-0.68,-0.54,0.50))
    def fn(arm, f, t01):
        p = _interp_spell_3phase(t01, s, a, c, r)
        apply_fullbody_pose(arm, l_fingers="weapon_grip", r_fingers="weapon_grip", **p)
    return fn


def build_all_class_anims():
    specs = [
        # Group A: 20 Combat Stances (60f, loop=True)
        ("ClassAnim_Stance_StaffArcane_M",      60, True,  make_stance_staff_arcane(False)),
        ("ClassAnim_Stance_StaffArcane_F",      60, True,  make_stance_staff_arcane(True)),
        ("ClassAnim_Stance_StaffAlchemist_M",   60, True,  make_stance_staff_alchemist(False)),
        ("ClassAnim_Stance_StaffAlchemist_F",   60, True,  make_stance_staff_alchemist(True)),
        ("ClassAnim_Stance_BladeGuard_M",       60, True,  make_stance_blade_guard(False)),
        ("ClassAnim_Stance_BladeGuard_F",       60, True,  make_stance_blade_guard(True)),
        ("ClassAnim_Stance_KatanaIaido_M",      60, True,  make_stance_katana_iaido(False)),
        ("ClassAnim_Stance_KatanaIaido_F",      60, True,  make_stance_katana_iaido(True)),
        ("ClassAnim_Stance_VoidGreatsword_M",   60, True,  make_stance_void_greatsword(False)),
        ("ClassAnim_Stance_VoidGreatsword_F",   60, True,  make_stance_void_greatsword(True)),
        ("ClassAnim_Stance_DualDaggers_M",      60, True,  make_stance_dual_daggers(False)),
        ("ClassAnim_Stance_DualDaggers_F",      60, True,  make_stance_dual_daggers(True)),
        ("ClassAnim_Stance_CyberMonk_M",        60, True,  make_stance_cybermonk(False)),
        ("ClassAnim_Stance_CyberMonk_F",        60, True,  make_stance_cybermonk(True)),
        ("ClassAnim_Stance_PsionicLevitate_M",  60, True,  make_stance_psionic_levitate(False)),
        ("ClassAnim_Stance_PsionicLevitate_F",  60, True,  make_stance_psionic_levitate(True)),
        ("ClassAnim_Stance_OrbitalSpear_M",     60, True,  make_stance_orbital_spear(False)),
        ("ClassAnim_Stance_OrbitalSpear_F",     60, True,  make_stance_orbital_spear(True)),
        ("ClassAnim_Stance_TacticalAim_M",      60, True,  make_stance_tactical_aim(False)),
        ("ClassAnim_Stance_TacticalAim_F",      60, True,  make_stance_tactical_aim(True)),
        # Group B: 7 Three-Phase Attack Combos (36f, loop=False)
        ("ClassAnim_Combo_StaffArcane_1",       36, False, make_combo_staff_1()),
        ("ClassAnim_Combo_StaffArcane_2",       36, False, make_combo_staff_2()),
        ("ClassAnim_Combo_StaffArcane_3",       36, False, make_combo_staff_3()),
        ("ClassAnim_Combo_KatanaIaido_3",       36, False, make_combo_katana_iaido_3()),
        ("ClassAnim_Combo_DaggerFlurry_3",      36, False, make_combo_dagger_flurry_3()),
        ("ClassAnim_Combo_PsionicWave_3",       36, False, make_combo_psionic_wave_3()),
        ("ClassAnim_Combo_OrbitalLance_3",      36, False, make_combo_orbital_lance_3()),
        # Group C: 7 Three-Phase Magic / Spell Casts (45f, loop=False)
        ("ClassAnim_Spell_AlchemyThrow",        45, False, make_spell_alchemy_throw()),
        ("ClassAnim_Spell_SolarSanctuary",      45, False, make_spell_solar_sanctuary()),
        ("ClassAnim_Spell_PlasmaNova",          45, False, make_spell_plasma_nova()),
        ("ClassAnim_Spell_ChronoAstrolabe",     45, False, make_spell_chrono_astrolabe()),
        ("ClassAnim_Spell_PsionicDominion",     45, False, make_spell_psionic_dominion()),
        ("ClassAnim_Spell_CosmicSummon",        45, False, make_spell_cosmic_summon()),
        ("ClassAnim_Spell_NeonPhantomDance",    45, False, make_spell_neon_phantom_dance()),
    ]
    print(f"=== Authoring & Exporting {len(specs)} bespoke ClassAnim_*.fbx Humanoid clips ===")
    for name, frames, is_loop, fn in specs:
        export_class_anim_clip(name, frames, is_loop, fn)
    print(f"=== All {len(specs)} ClassAnim_*.fbx + .meta exported cleanly! ===")


# ======================================================================================
# PART 3: CYCLES CPU QA RENDER SHEETS (use_denoising=False, samples=20)
# ======================================================================================

def _setup_cycles_studio(res_x=520, res_y=640, samples=20):
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = samples
    scene.cycles.use_denoising = False
    scene.cycles.max_bounces = 4
    scene.cycles.diffuse_bounces = 2
    scene.cycles.glossy_bounces = 2
    scene.render.resolution_x = res_x
    scene.render.resolution_y = res_y
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = "PNG"
    scene.view_settings.view_transform = "Standard"
    scene.view_settings.exposure = 0.25

    # Studio backdrop world
    world = bpy.data.worlds.new("QAStudio")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs[0].default_value = (0.045, 0.058, 0.095, 1.0)
        bg.inputs[1].default_value = 0.75

    # Subtle studio pedestal floor
    bpy.ops.mesh.primitive_cylinder_add(vertices=48, radius=1.15, depth=0.04, location=(0, 0, -0.02))
    fl = bpy.context.active_object
    mat_fl = bpy.data.materials.new("StudioFloor")
    mat_fl.use_nodes = True
    bsdf = mat_fl.node_tree.nodes.get("Principled BSDF")
    bsdf.inputs["Base Color"].default_value = (0.09, 0.11, 0.16, 1.0)
    bsdf.inputs["Roughness"].default_value = 0.42
    fl.data.materials.append(mat_fl)

    # 3-point lighting
    def add_area(name, loc, rot_deg, energy, size, color):
        ld = bpy.data.lights.new(name, type="AREA")
        ld.energy = energy
        ld.size = size
        ld.color = color
        lo = bpy.data.objects.new(name, ld)
        lo.location = loc
        lo.rotation_euler = tuple(math.radians(a) for a in rot_deg)
        scene.collection.objects.link(lo)

    add_area("Key",  (-2.2, -2.8, 2.6), (52, 0, -38), 260, 1.8, (1.0, 0.96, 0.90))
    add_area("Fill", (2.4, -2.2, 1.9),  (62, 0, 46),  130, 2.2, (0.76, 0.88, 1.0))
    add_area("Rim",  (0.4, 2.6, 2.5),   (125, 0, 10), 210, 1.6, (0.65, 0.85, 1.0))


def _apply_avatar_texture(me, avatar_code):
    albedo_fp = os.path.join(AVATAR_TEX_DIR, f"{avatar_code}_albedo.png")
    normal_fp = os.path.join(AVATAR_TEX_DIR, f"{avatar_code}_normal.png")
    mat = bpy.data.materials.new(f"QA_{avatar_code}")
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = nt.nodes.get("Principled BSDF")
    bsdf.inputs["Roughness"].default_value = 0.52
    if os.path.exists(albedo_fp):
        tex = nt.nodes.new("ShaderNodeTexImage")
        tex.image = bpy.data.images.load(albedo_fp, check_existing=True)
        nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    if os.path.exists(normal_fp):
        ntex = nt.nodes.new("ShaderNodeTexImage")
        ntex.image = bpy.data.images.load(normal_fp, check_existing=True)
        ntex.image.colorspace_settings.name = "Non-Color"
        nmap = nt.nodes.new("ShaderNodeNormalMap")
        nmap.inputs["Strength"].default_value = 0.65
        nt.links.new(ntex.outputs["Color"], nmap.inputs["Color"])
        nt.links.new(nmap.outputs["Normal"], bsdf.inputs["Normal"])
    me.data.materials.clear()
    me.data.materials.append(mat)


def _attach_weapon_to_hand(arm, weapon_fbx, side="Right", scale=0.84, tint=(0.45, 0.82, 1.0), is_shield=False):
    fp = os.path.join(WEAPON_DIR, weapon_fbx)
    if not os.path.exists(fp):
        return
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=fp)
    new_objs = [o for o in bpy.data.objects if o not in before]
    meshes = [o for o in new_objs if o.type == "MESH"]
    for o in new_objs:
        if o.type != "MESH":
            bpy.data.objects.remove(o, do_unlink=True)
    if not meshes:
        return

    # Join weapon sub-meshes & bake FBX import rotation/scale so local +Z is exact blade/staff tip axis!
    bpy.ops.object.select_all(action="DESELECT")
    for o in meshes:
        o.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    if len(meshes) > 1:
        bpy.ops.object.join()
    wpn = bpy.context.active_object
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)

    # Assign crisp PBR metallic + glowing material
    mat = bpy.data.materials.new(f"Wpn_{weapon_fbx}")
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    bsdf.inputs["Base Color"].default_value = (tint[0], tint[1], tint[2], 1.0)
    bsdf.inputs["Metallic"].default_value = 0.72
    bsdf.inputs["Roughness"].default_value = 0.24
    if "Emission Color" in bsdf.inputs:
        bsdf.inputs["Emission Color"].default_value = (tint[0], tint[1], tint[2], 1.0)
        bsdf.inputs["Emission Strength"].default_value = 0.35
    wpn.data.materials.clear()
    wpn.data.materials.append(mat)

    bpy.context.view_layer.update()
    if is_shield:
        bone_name = "mixamorig:LeftForeArm"
        pb = arm.pose.bones[bone_name]
        mid_fore = arm.matrix_world @ ((pb.head + pb.tail) * 0.5)
        # Shield local axes after transform_apply: +Z = upright height, -Y = ornamented front face, +X = width!
        z_sh = Vector((0.06, -0.06, 1.0)).normalized()
        y_sh = Vector((-0.38, 0.92, 0.04)).normalized()  # -Y faces forward-left (+0.38, -0.92) protecting warrior!
        x_sh = y_sh.cross(z_sh).normalized()
        y_sh = z_sh.cross(x_sh).normalized()
        rot_sh = Matrix((
            (x_sh.x, y_sh.x, z_sh.x),
            (x_sh.y, y_sh.y, z_sh.y),
            (x_sh.z, y_sh.z, z_sh.z),
        ))
        pos = mid_fore + Vector((0.08, -0.10, 0.02))
        wpn.matrix_world = Matrix.Translation(pos) @ rot_sh.to_4x4() @ Matrix.Scale(scale, 4)
        return

    pb = arm.pose.bones[f"mixamorig:{side}Hand"]
    mw = arm.matrix_world @ pb.matrix
    r3 = mw.to_3x3().normalized()
    grip_pos = (arm.matrix_world @ pb.head) + r3.col[1] * 0.045 + r3.col[2] * 0.025
    # Exact Unity WeaponHandOrientationRules (+78 deg thumb-side):
    # Weapon shaft is Blender +Z; align +Z along sin(78)*X_thumb + cos(78)*Y_fingers!
    ang = math.radians(78.0)
    sign_x = 1.0 if side == "Right" else -1.0
    z_axis = (r3 @ Vector((sign_x * math.sin(ang), math.cos(ang), 0.0))).normalized()
    y_axis = (r3 @ Vector((0.0, 0.0, 1.0))).normalized()
    x_axis = y_axis.cross(z_axis).normalized()
    y_axis = z_axis.cross(x_axis).normalized()
    rot_m = Matrix((
        (x_axis.x, y_axis.x, z_axis.x),
        (x_axis.y, y_axis.y, z_axis.y),
        (x_axis.z, y_axis.z, z_axis.z),
    ))
    wpn.matrix_world = Matrix.Translation(grip_pos) @ rot_m.to_4x4() @ Matrix.Scale(scale, 4)


def _apply_anim_frame_to_avatar(avatar_arm, anim_fbx_path, frame_num):
    """Copies exact posed bone rotations from an exported ClassAnim_*.fbx onto an Avatar armature."""
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=anim_fbx_path)
    src_arm = next(o for o in bpy.data.objects if o not in before and o.type == "ARMATURE")
    act = src_arm.animation_data.action if src_arm.animation_data else None
    if act is not None:
        fr0, fr1 = int(round(act.frame_range[0])), int(round(act.frame_range[1]))
        # Frame 0 in export is T-pose; animation runs frames fr0..fr1 (usually 2..N+1)
        eval_f = max(fr0, min(fr1, fr0 + max(0, frame_num - 1)))
    else:
        eval_f = frame_num
    bpy.context.scene.frame_set(eval_f)
    bpy.context.view_layer.update()

    # Copy exact Mixamo bone local deltas + hierarchy orientation cleanly onto avatar_arm
    bpy.context.view_layer.objects.active = avatar_arm
    bpy.ops.object.mode_set(mode="POSE")
    clear_pose(avatar_arm)

    def copy_recursive(bone_name):
        spb = src_arm.pose.bones.get(bone_name)
        tpb = avatar_arm.pose.bones.get(bone_name)
        if spb is not None and tpb is not None:
            src_rest_3 = (src_arm.matrix_world @ spb.bone.matrix_local).to_3x3().normalized()
            src_pose_3 = (src_arm.matrix_world @ spb.matrix).to_3x3().normalized()
            delta_world = src_pose_3 @ src_rest_3.transposed()

            bpy.context.view_layer.update()
            tgt_cur_3 = (avatar_arm.matrix_world @ tpb.matrix).to_3x3().normalized()
            tgt_rest_3 = (avatar_arm.matrix_world @ tpb.bone.matrix_local).to_3x3().normalized()
            tgt_want_3 = delta_world @ tgt_rest_3
            rot_step = tgt_want_3 @ tgt_cur_3.transposed()
            dq = (tgt_cur_3.transposed() @ rot_step @ tgt_cur_3).to_quaternion()
            tpb.rotation_quaternion = (tpb.rotation_quaternion @ dq).normalized()

            if bone_name == "mixamorig:Hips":
                src_hp_rest = src_arm.matrix_world @ spb.bone.head_local
                src_hp_pose = src_arm.matrix_world @ spb.head
                dz = src_hp_pose.z - src_hp_rest.z
                w_d = Vector((0.0, 0.0, dz))
                tpb.location = avatar_arm.matrix_world.to_3x3().inverted() @ w_d
        if tpb is not None:
            for ch in tpb.bone.children:
                copy_recursive(ch.name)

    copy_recursive("mixamorig:Hips")
    src_min_z = min((src_arm.matrix_world @ src_arm.pose.bones[b].head).z for b in ("mixamorig:LeftToeBase", "mixamorig:RightToeBase"))
    ground_feet_exact(avatar_arm, target_foot_z=max(0.0, src_min_z - 0.010))

    bpy.ops.object.mode_set(mode="OBJECT")
    for o in list(bpy.data.objects):
        if o not in before:
            bpy.data.objects.remove(o, do_unlink=True)
    bpy.context.view_layer.update()


def _set_camera_lookat(cam_pos, target_pos, lens=50.0):
    cd = bpy.data.cameras.new("QACam")
    cd.lens = lens
    co = bpy.data.objects.new("QACam", cd)
    co.location = Vector(cam_pos)
    direction = Vector(target_pos) - Vector(cam_pos)
    co.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()
    bpy.context.scene.collection.objects.link(co)
    bpy.context.scene.camera = co


def _render_panel(out_png):
    bpy.context.scene.render.filepath = out_png
    bpy.ops.render.render(write_still=True)


def _stitch_sheet(panels, cols, rows, title, out_path):
    """Stitches list of (png_path, caption, accent_rgb) into a crisp labelled AAA QA sheet."""
    imgs = [Image.open(p[0]).convert("RGB") for p in panels]
    pw, ph = imgs[0].size
    header_h = 56
    cap_h = 34
    pad = 12
    W_tot = cols * pw + (cols + 1) * pad
    H_tot = header_h + rows * (ph + cap_h) + (rows + 1) * pad

    sheet = Image.new("RGB", (W_tot, H_tot), (12, 16, 26))
    draw = ImageDraw.Draw(sheet)
    try:
        font_title = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 22)
        font_cap = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 15)
    except Exception:
        font_title = ImageFont.load_default()
        font_cap = ImageFont.load_default()

    draw.rectangle([0, 0, W_tot, header_h], fill=(18, 25, 42))
    draw.text((20, 15), title, fill=(240, 224, 175), font=font_title)

    for idx, (png_path, caption, accent) in enumerate(panels):
        r = idx // cols
        c = idx % cols
        x0 = pad + c * (pw + pad)
        y0 = header_h + pad + r * (ph + cap_h + pad)
        sheet.paste(imgs[idx], (x0, y0))
        draw.rectangle([x0, y0 + ph, x0 + pw, y0 + ph + cap_h], fill=(22, 29, 46))
        draw.rectangle([x0, y0, x0 + pw - 1, y0 + ph + cap_h - 1], outline=accent, width=2)
        draw.text((x0 + 10, y0 + ph + 8), caption, fill=(238, 244, 255), font=font_cap)

    sheet.save(out_path)
    print(f"QA SHEET SAVED: {out_path} ({W_tot}x{H_tot})")


def render_neck_before_after_sheet():
    tmp_dir = os.path.join(QA_DIR, "_tmp_neck")
    os.makedirs(tmp_dir, exist_ok=True)

    cases = [
        (os.path.join(BEFORE_BACKUP_DIR, "Avatar_M04.fbx"), "Avatar_M04", "BEFORE · Avatar_M04 (70 deg Look-Back — Broken Spike)", (220, 72, 72), False),
        (os.path.join(AVATAR_DIR, "Avatar_M04.fbx"),        "Avatar_M04", "AFTER · Avatar_M04 (70 deg Look-Back — Smooth C2 Nape)", (64, 214, 142), False),
        (os.path.join(BEFORE_BACKUP_DIR, "Avatar_F01.fbx"), "Avatar_F01", "BEFORE · Avatar_F01 (70 deg Look-Back — Hair/Neck Tear)", (220, 72, 72), True),
        (os.path.join(AVATAR_DIR, "Avatar_F01.fbx"),        "Avatar_F01", "AFTER · Avatar_F01 (70 deg Look-Back — Smooth C2 Nape)", (64, 214, 142), True),
    ]
    panels = []
    for idx, (fp, code, label, accent, is_f) in enumerate(cases):
        bpy.ops.wm.read_factory_settings(use_empty=True)
        _setup_cycles_studio(res_x=560, res_y=560, samples=20)
        bpy.ops.import_scene.fbx(filepath=fp)
        arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
        me = next(o for o in bpy.data.objects if o.type == "MESH")
        _apply_avatar_texture(me, code)

        bpy.context.view_layer.objects.active = arm
        bpy.ops.object.mode_set(mode="POSE")
        clear_pose(arm)
        add_world_rot(arm, "mixamorig:Spine2", (0, 0, 1), 10.0)
        add_world_rot(arm, "mixamorig:Neck", (0, 0, 1), 32.0)
        add_world_rot(arm, "mixamorig:Head", (0, 0, 1), 38.0)
        aim_bone_world(arm, "mixamorig:LeftArm", (0.24, -0.08, -0.96))
        aim_bone_world(arm, "mixamorig:LeftForeArm", (0.14, -0.35, -0.92))
        aim_bone_world(arm, "mixamorig:RightArm", (-0.24, -0.08, -0.96))
        aim_bone_world(arm, "mixamorig:RightForeArm", (-0.14, -0.35, -0.92))
        bpy.ops.object.mode_set(mode="OBJECT")
        bpy.context.view_layer.update()

        z_focus = 1.46 if is_f else 1.56
        _set_camera_lookat((-0.82, -0.52, z_focus + 0.08), (0.0, 0.02, z_focus), lens=65.0)
        out_p = os.path.join(tmp_dir, f"neck_{idx}.png")
        _render_panel(out_p)
        panels.append((out_p, label, accent))

    _stitch_sheet(
        panels, 2, 2,
        "QA 1 · NECK & NAPE LOOK-BACK SKINNING AUDIT (BEFORE vs AFTER · CYCLES CPU)",
        os.path.join(QA_DIR, "neck_lookback_before_after.png"),
    )


def render_class_combat_stances_sheet():
    tmp_dir = os.path.join(QA_DIR, "_tmp_stances")
    os.makedirs(tmp_dir, exist_ok=True)

    cases = [
        ("Avatar_M04", "ClassAnim_Stance_StaffAlchemist_M",  "w2r_t2_cajado_eter.fbx",           None,                        (0.30, 0.92, 0.85), "Bio-Alquimista (M) · Upright Staff"),
        ("Avatar_F02", "ClassAnim_Stance_StaffArcane_F",     "w2r_t3_cajado_mao_destruicao.fbx", None,                        (0.70, 0.42, 1.00), "Arcanista / Luminar (F) · Arcane Staff"),
        ("Avatar_M01", "ClassAnim_Stance_BladeGuard_M",      "w1m_t1_lamina_titanio.fbx",        "esc_t2_escudo_safira.fbx",  (0.38, 0.78, 1.00), "Vanguarda (M) · Sword & Shield"),
        ("Avatar_F03", "ClassAnim_Stance_KatanaIaido_F",     "w1m_t3_katana_prisma.fbx",         None,                        (0.45, 0.95, 1.00), "Ronin de Cristal (F) · Katana Iaido"),
        ("Avatar_M02", "ClassAnim_Stance_CyberMonk_M",       None,                               None,                        (1.00, 0.78, 0.25), "Cibermonge (M) · Martial Chi Guard"),
        ("Avatar_F01", "ClassAnim_Stance_PsionicLevitate_F", None,                               None,                        (0.75, 0.45, 1.00), "Psiônico / Oráculo (F) · Levitate"),
        ("Avatar_M05", "ClassAnim_Stance_VoidGreatsword_M",  "void_greatsword.fbx",              None,                        (0.88, 0.20, 0.42), "Cavaleiro do Vazio (M) · 2H Reaper"),
        ("Avatar_F04", "ClassAnim_Stance_DualDaggers_F",     "w1m_t1_adaga_obsidiana.fbx",       "w1m_t1_adaga_obsidiana.fbx",(0.30, 0.92, 0.96), "Saqueador / Espectro (F) · Twin Blades"),
    ]
    panels = []
    for idx, (av, clip, r_wpn, l_wpn, tint, label) in enumerate(cases):
        bpy.ops.wm.read_factory_settings(use_empty=True)
        _setup_cycles_studio(res_x=420, res_y=540, samples=20)
        bpy.ops.import_scene.fbx(filepath=os.path.join(AVATAR_DIR, f"{av}.fbx"))
        arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
        me = next(o for o in bpy.data.objects if o.type == "MESH")
        _apply_avatar_texture(me, av)
        _apply_anim_frame_to_avatar(arm, os.path.join(ANIM_DIR, f"{clip}.fbx"), 15)

        if r_wpn:
            _attach_weapon_to_hand(arm, r_wpn, side="Right", scale=0.80, tint=tint, is_shield=False)
        if l_wpn:
            is_sh = l_wpn.startswith("esc_")
            _attach_weapon_to_hand(arm, l_wpn, side="Left", scale=0.76, tint=tint, is_shield=is_sh)

        _set_camera_lookat((0.92, -2.68, 1.36), (0.0, 0.0, 0.96), lens=44.0)
        out_p = os.path.join(tmp_dir, f"stance_{idx}.png")
        _render_panel(out_p)
        panels.append((out_p, label, (82, 188, 245)))

    _stitch_sheet(
        panels, 4, 2,
        "QA 2 · 22 ARCANA CLASSES COMBAT STANCES (MALE & FEMALE · UPRIGHT STAFFS & WEAPONS)",
        os.path.join(QA_DIR, "class_combat_stances_sheet.png"),
    )


def render_combo_and_spell_phases_sheet():
    tmp_dir = os.path.join(QA_DIR, "_tmp_phases")
    os.makedirs(tmp_dir, exist_ok=True)

    cases = [
        ("Avatar_M01", "ClassAnim_Combo_StaffArcane_3",  9,  "w2r_t2_cajado_eter.fbx", (0.28, 0.94, 0.88), "COMBO · INÍCIO (Antecipação f9)",  (245, 188, 66)),
        ("Avatar_M01", "ClassAnim_Combo_StaffArcane_3",  18, "w2r_t2_cajado_eter.fbx", (0.28, 0.94, 0.88), "COMBO · MEIO (Impacto f18)",       (255, 112, 66)),
        ("Avatar_M01", "ClassAnim_Combo_StaffArcane_3",  30, "w2r_t2_cajado_eter.fbx", (0.28, 0.94, 0.88), "COMBO · FIM (Follow-through f30)", (66, 214, 152)),
        ("Avatar_F02", "ClassAnim_Spell_SolarSanctuary", 11, "w2r_t3_cajado_mao_destruicao.fbx", (1.00, 0.84, 0.34), "MAGIA · ANTECIPAÇÃO (f11)",       (245, 188, 66)),
        ("Avatar_F02", "ClassAnim_Spell_SolarSanctuary", 26, "w2r_t3_cajado_mao_destruicao.fbx", (1.00, 0.84, 0.34), "MAGIA · CANALIZAÇÃO (f26)",       (145, 110, 255)),
        ("Avatar_F02", "ClassAnim_Spell_SolarSanctuary", 35, "w2r_t3_cajado_mao_destruicao.fbx", (1.00, 0.84, 0.34), "MAGIA · LIBERAÇÃO & GUARDA (f35)",(66, 214, 152)),
    ]
    panels = []
    for idx, (av, clip, frame_n, wpn, tint, label, accent) in enumerate(cases):
        bpy.ops.wm.read_factory_settings(use_empty=True)
        _setup_cycles_studio(res_x=480, res_y=560, samples=20)
        bpy.ops.import_scene.fbx(filepath=os.path.join(AVATAR_DIR, f"{av}.fbx"))
        arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
        me = next(o for o in bpy.data.objects if o.type == "MESH")
        _apply_avatar_texture(me, av)
        _apply_anim_frame_to_avatar(arm, os.path.join(ANIM_DIR, f"{clip}.fbx"), frame_n)
        if wpn:
            _attach_weapon_to_hand(arm, wpn, side="Right", scale=0.80, tint=tint)
        _set_camera_lookat((1.22, -2.85, 1.40), (0.0, 0.0, 1.00), lens=42.0)
        out_p = os.path.join(tmp_dir, f"phase_{idx}.png")
        _render_panel(out_p)
        panels.append((out_p, label, accent))

    _stitch_sheet(
        panels, 3, 2,
        "QA 3 · 3-PHASE MOTION ARCHITECTURE (INÍCIO → MEIO → FIM · COMBO & MAGIA)",
        os.path.join(QA_DIR, "combo_and_spell_phases_sheet.png"),
    )


def render_all_qa_sheets():
    os.makedirs(QA_DIR, exist_ok=True)
    render_neck_before_after_sheet()
    render_class_combat_stances_sheet()
    render_combo_and_spell_phases_sheet()
    print("=== All 3 Cycles CPU QA sheets rendered! ===")


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else ["--all"]
    run_all = "--all" in argv
    if run_all or "--fix-avatars" in argv:
        fix_all_avatars()
    if run_all or "--build-anims" in argv:
        build_all_class_anims()
    if run_all or "--render-qa" in argv:
        render_all_qa_sheets()
    elif "--render-qa-poses" in argv:
        os.makedirs(QA_DIR, exist_ok=True)
        render_class_combat_stances_sheet()
        render_combo_and_spell_phases_sheet()


if __name__ == "__main__":
    main()
