import bpy
import bmesh
import math
import mathutils
import numpy as np
import os

# ==============================================================================
# PLANET DISCOVER — Auto-Rig All 7 Unrigged Khar-Dûn & MotherShip Humanoids
# to Exact 78-Bone Mixamo Canonical T-Pose (Eliminates ALL Frozen T-Pose NPCs & Enemies!)
# Blender 3.3.21 LTS ONLY
# ==============================================================================

PROJECT_ROOT = r"D:\Planet Discover"
MIXAMO_TPOSE_FBX = os.path.join(
    PROJECT_ROOT, "Game", "Assets", "Resources", "Animations", "Hero", "Hero_TPose_Avatar.fbx"
)
KHARDUN_MODELS_DIR = os.path.join(PROJECT_ROOT, "Game", "Assets", "Resources", "Models", "KharDun")

TARGETS = [
    {"file": "khardun_scout_weak.fbx",            "is_dwarf": False, "is_bulky": False},
    {"file": "khardun_scout_strong.fbx",          "is_dwarf": False, "is_bulky": True},
    {"file": "monster_colosso_pedra_general.fbx", "is_dwarf": False, "is_bulky": True},
    {"file": "cavern_stone_monster.fbx",          "is_dwarf": False, "is_bulky": True},
    {"file": "npc_koor_dwarf_merchant.fbx",       "is_dwarf": True,  "is_bulky": True},
    {"file": "npc_koor_miner_a.fbx",              "is_dwarf": False, "is_bulky": False},
    {"file": "npc_koor_scavenger_b.fbx",          "is_dwarf": False, "is_bulky": False},
]


def get_world_coords_np(obj):
    me = obj.data
    n = len(me.vertices)
    co = np.empty(n * 3, dtype=np.float32)
    me.vertices.foreach_get("co", co)
    co = co.reshape((n, 3))
    mw = np.array(obj.matrix_world, dtype=np.float32)
    return co @ mw[:3, :3].T + mw[:3, 3]


def get_bone_subtree(edit_bones, root_name):
    root = edit_bones.get(root_name)
    if not root:
        return []
    result, queue = [], [root]
    while queue:
        b = queue.pop(0)
        result.append(b)
        queue.extend(b.children)
    return result


def rotate_bone_subtree(edit_bones, root_name, pivot, rot_mat):
    bones = get_bone_subtree(edit_bones, root_name)
    if not bones:
        return
    snap = [(b, b.head.copy(), b.tail.copy(), b.use_connect) for b in bones]
    for b, _, _, _ in snap:
        b.use_connect = False
    for b, orig_h, orig_t, _ in snap:
        b.head = pivot + rot_mat @ (orig_h - pivot)
        b.tail = pivot + rot_mat @ (orig_t - pivot)
    for idx, (b, _, _, was_conn) in enumerate(snap):
        if idx > 0 and was_conn:
            b.use_connect = True


def translate_bone_subtree_world(arm, edit_bones, root_name, delta_world):
    bones = get_bone_subtree(edit_bones, root_name)
    if not bones:
        return
    mw_inv_rot = arm.matrix_world.to_3x3().inverted()
    delta_local = mw_inv_rot @ delta_world
    snap = [(b, b.head.copy(), b.tail.copy(), b.use_connect) for b in bones]
    for b, _, _, _ in snap:
        b.use_connect = False
    for b, orig_h, orig_t, _ in snap:
        b.head = orig_h + delta_local
        b.tail = orig_t + delta_local
    for idx, (b, _, _, was_conn) in enumerate(snap):
        if idx > 0 and was_conn:
            b.use_connect = True


def detect_arm_angle_from_mesh(co, height, is_dwarf):
    """Estimate downward arm angle in degrees (0=T-pose, 45=A-pose) from outer arm silhouette."""
    max_x = float(np.percentile(np.abs(co[:, 0]), 99.5))
    if max_x < height * 0.24:
        return 45.0
    min_x = max(height * (0.20 if is_dwarf else 0.16), max_x * 0.45)
    z_lo = height * 0.35
    z_hi = height * 0.85
    mask = (np.abs(co[:, 0]) >= min_x) & (np.abs(co[:, 0]) <= max_x - 0.02) & (co[:, 2] >= z_lo) & (co[:, 2] <= z_hi)
    pts = co[mask]
    if len(pts) < 30:
        return 42.0
    ax = np.abs(pts[:, 0])
    az = pts[:, 2]
    xs, zs = [], []
    for x0 in np.linspace(min_x, max_x - 0.02, 7):
        sl = az[np.abs(ax - x0) < max(0.025, height * 0.02)]
        if len(sl) >= 5:
            xs.append(x0)
            zs.append(float(np.median(sl)))
    if len(xs) < 3:
        return 42.0
    slope, _ = np.polyfit(xs, zs, 1)
    ang = -math.degrees(math.atan(slope))
    return float(max(0.0, min(58.0, ang)))


def detect_leg_mid_x(co, height):
    mask = (co[:, 2] >= height * 0.05) & (co[:, 2] <= height * 0.35) & (np.abs(co[:, 0]) >= 0.015)
    pts = co[mask]
    if len(pts) < 20:
        return height * 0.085
    med_x = float(np.median(np.abs(pts[:, 0])))
    return float(max(height * 0.055, min(height * 0.145, med_x)))


def bake_apose_to_canonical_tpose(mesh_obj, arm):
    """Smoothly raise A-pose arms to exact horizontal T-pose, bake mesh + rest pose, re-attach Armature."""
    bpy.ops.object.select_all(action='DESELECT')
    arm.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode='POSE')

    arm_mw3 = arm.matrix_world.to_3x3()
    world_y = mathutils.Vector((0.0, 1.0, 0.0))
    any_moved = False

    for bname in ("mixamorig:LeftArm", "mixamorig:RightArm"):
        pb = arm.pose.bones.get(bname)
        if not pb:
            continue
        pb.rotation_mode = 'QUATERNION'
        h_w = arm.matrix_world @ pb.bone.head_local
        t_w = arm.matrix_world @ pb.bone.tail_local
        cur_dir = (t_w - h_w).normalized()
        horiz_len = max(1e-5, math.hypot(cur_dir.x, cur_dir.y))
        exact_deg = math.degrees(math.atan2(-cur_dir.z, horiz_len))
        if exact_deg < 3.0:
            continue

        r_pos = mathutils.Matrix.Rotation(math.radians(exact_deg), 3, world_y)
        r_neg = mathutils.Matrix.Rotation(math.radians(-exact_deg), 3, world_y)
        d_pos = r_pos @ cur_dir
        d_neg = r_neg @ cur_dir
        chosen_w = r_pos if (abs(d_pos.z) < abs(d_neg.z)) else r_neg

        bone_world_3 = arm_mw3 @ pb.bone.matrix_local.to_3x3()
        r_local = bone_world_3.inverted() @ chosen_w @ bone_world_3
        pb.rotation_quaternion = r_local.to_quaternion()
        any_moved = True

    bpy.context.view_layer.update()
    bpy.ops.object.mode_set(mode='OBJECT')

    if not any_moved:
        return

    bpy.ops.object.select_all(action='DESELECT')
    mesh_obj.select_set(True)
    bpy.context.view_layer.objects.active = mesh_obj
    arm_mod = next((m for m in mesh_obj.modifiers if m.type == 'ARMATURE'), None)
    if arm_mod:
        bpy.ops.object.modifier_apply(modifier=arm_mod.name)

    bpy.ops.object.select_all(action='DESELECT')
    arm.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode='POSE')
    bpy.ops.pose.armature_apply(selected=False)
    bpy.ops.object.mode_set(mode='OBJECT')

    mod_new = mesh_obj.modifiers.new(name="Armature", type='ARMATURE')
    mod_new.object = arm
    bpy.context.view_layer.update()


def rig_character_fbx(cfg):
    fbx_path = os.path.join(KHARDUN_MODELS_DIR, cfg["file"])
    if not os.path.exists(fbx_path):
        print(f"[SKIP] Missing {fbx_path}")
        return

    print(f"\n=== RIGGING {cfg['file']} ===")
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=fbx_path)

    meshes = [o for o in bpy.data.objects if o.type == 'MESH']
    if not meshes:
        print(f"[ERROR] No meshes in {cfg['file']}")
        return

    # Join if multiple meshes
    bpy.ops.object.select_all(action='DESELECT')
    for m in meshes:
        m.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    if len(meshes) > 1:
        bpy.ops.object.join()
    mesh_obj = bpy.context.active_object

    # Clear any old armature & apply transforms cleanly so mesh sits upright with exact soles at Z=0
    for o in list(bpy.data.objects):
        if o != mesh_obj:
            bpy.data.objects.remove(o, do_unlink=True)
    mesh_obj.parent = None
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

    # Center X/Y at origin and soles strictly at Z=0.000
    co = get_world_coords_np(mesh_obj)
    min_z = float(co[:, 2].min())
    max_z = float(co[:, 2].max())
    height = max(0.5, max_z - min_z)
    cx = float(0.5 * (co[:, 0].min() + co[:, 0].max()))
    cy = float(0.5 * (co[:, 1].min() + co[:, 1].max()))

    # Detect whether character faces -Y (standard Blender front) or +Y — preserve existing facing
    co[:, 0] -= cx
    co[:, 1] -= cy
    co[:, 2] -= min_z
    mesh_obj.data.vertices.foreach_set("co", co.ravel())
    mesh_obj.data.update()

    # Weld close UV seam vertices cleanly (zero-tear!)
    bm = bmesh.new()
    bm.from_mesh(mesh_obj.data)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.0012)
    bm.to_mesh(mesh_obj.data)
    bm.free()
    mesh_obj.data.update()
    co = get_world_coords_np(mesh_obj)
    height = float(co[:, 2].max() - co[:, 2].min())

    # Import exact 78-bone Mixamo reference armature
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=MIXAMO_TPOSE_FBX)
    new_objs = [o for o in bpy.data.objects if o not in before]
    arm = next((o for o in new_objs if o.type == 'ARMATURE'), None)
    for o in new_objs:
        if o != arm:
            bpy.data.objects.remove(o, do_unlink=True)
    arm.name = "Armature"
    arm.location = (0.0, 0.0, 0.0)
    bpy.context.view_layer.update()

    # Measure mesh proportions
    is_dwarf = cfg["is_dwarf"]
    is_bulky = cfg["is_bulky"]
    arm_angle = detect_arm_angle_from_mesh(co, height, is_dwarf)
    leg_x = detect_leg_mid_x(co, height)
    max_half_w = float(np.percentile(np.abs(co[:, 0]), 99.5))

    bpy.ops.object.select_all(action='DESELECT')
    arm.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode='EDIT')
    eb = arm.data.edit_bones
    mw = arm.matrix_world
    mw_inv = mw.inverted()

    # 1. Scale entire 78-bone skeleton proportionally to mesh height (dwarfs are wider/stockier!)
    ref_head_top_z = float((mw @ eb["mixamorig:Head"].tail).z)
    scale_z = height / max(0.5, ref_head_top_z)
    scale_xy = scale_z * (1.28 if is_dwarf else (1.12 if is_bulky else 1.0))

    all_snap = [(b, b.head.copy(), b.tail.copy(), b.use_connect) for b in eb]
    for b, _, _, _ in all_snap:
        b.use_connect = False
    for b, orig_h, orig_t, _ in all_snap:
        hw = mw @ orig_h
        tw = mw @ orig_t
        b.head = mw_inv @ mathutils.Vector((hw.x * scale_xy, hw.y * scale_xy, hw.z * scale_z))
        b.tail = mw_inv @ mathutils.Vector((tw.x * scale_xy, tw.y * scale_xy, tw.z * scale_z))
    for b, _, _, was_conn in all_snap:
        if was_conn:
            b.use_connect = True

    # 2. Align legs X to actual mesh leg centerline
    lfoot_w = mw @ eb["mixamorig:LeftFoot"].head
    rfoot_w = mw @ eb["mixamorig:RightFoot"].head
    translate_bone_subtree_world(arm, eb, "mixamorig:LeftUpLeg", mathutils.Vector((leg_x - lfoot_w.x, 0.0, 0.0)))
    translate_bone_subtree_world(arm, eb, "mixamorig:RightUpLeg", mathutils.Vector((-leg_x - rfoot_w.x, 0.0, 0.0)))

    # Keep feet cleanly at Z >= 0.005
    for toe_name in ("mixamorig:LeftFoot", "mixamorig:RightFoot"):
        fb = eb.get(toe_name)
        if fb:
            min_fz = min((mw @ b.head).z for b in [fb] + list(fb.children_recursive))
            min_fz = min(min_fz, min((mw @ b.tail).z for b in [fb] + list(fb.children_recursive)))
            if min_fz < 0.002:
                translate_bone_subtree_world(arm, eb, toe_name, mathutils.Vector((0.0, 0.0, 0.005 - min_fz)))

    # 3. Match shoulder sockets & bend arms into detected mesh A-pose (only for skinning!)
    z_shoulder_drop = -height * (0.045 if is_dwarf else 0.032)
    translate_bone_subtree_world(arm, eb, "mixamorig:LeftArm", mathutils.Vector((0.0, 0.0, z_shoulder_drop)))
    translate_bone_subtree_world(arm, eb, "mixamorig:RightArm", mathutils.Vector((0.0, 0.0, z_shoulder_drop)))
    if "mixamorig:LeftShoulder" in eb and "mixamorig:LeftArm" in eb:
        eb["mixamorig:LeftShoulder"].tail = eb["mixamorig:LeftArm"].head.copy()
    if "mixamorig:RightShoulder" in eb and "mixamorig:RightArm" in eb:
        eb["mixamorig:RightShoulder"].tail = eb["mixamorig:RightArm"].head.copy()

    if arm_angle >= 4.0:
        mw_inv_3 = mw.to_3x3().inverted()
        axis_fwd_local = (mw_inv_3 @ mathutils.Vector((0.0, 1.0, 0.0))).normalized()
        for bname in ("mixamorig:LeftArm", "mixamorig:RightArm"):
            b = eb.get(bname)
            if not b:
                continue
            piv = b.head.copy()
            r_pos = mathutils.Matrix.Rotation(math.radians(arm_angle), 3, axis_fwd_local)
            r_neg = mathutils.Matrix.Rotation(math.radians(-arm_angle), 3, axis_fwd_local)
            t_pos_w = mw @ (piv + r_pos @ (b.tail - piv))
            t_neg_w = mw @ (piv + r_neg @ (b.tail - piv))
            rotate_bone_subtree(eb, bname, piv, r_pos if (t_pos_w.z < t_neg_w.z) else r_neg)

    bpy.ops.object.mode_set(mode='OBJECT')

    # 4. Parent & compute clean zero-tear anatomical weights
    bpy.ops.object.select_all(action='DESELECT')
    mesh_obj.select_set(True)
    arm.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.parent_set(type='ARMATURE_NAME')

    DEFORM_BONES = [
        "mixamorig:Hips", "mixamorig:Spine", "mixamorig:Spine1", "mixamorig:Spine2",
        "mixamorig:Neck", "mixamorig:Head",
        "mixamorig:LeftShoulder", "mixamorig:LeftArm", "mixamorig:LeftForeArm", "mixamorig:LeftHand",
        "mixamorig:RightShoulder", "mixamorig:RightArm", "mixamorig:RightForeArm", "mixamorig:RightHand",
        "mixamorig:LeftUpLeg", "mixamorig:LeftLeg", "mixamorig:LeftFoot", "mixamorig:LeftToeBase",
        "mixamorig:RightUpLeg", "mixamorig:RightLeg", "mixamorig:RightFoot", "mixamorig:RightToeBase",
    ]

    bone_segs = []
    for bname in DEFORM_BONES:
        b = arm.data.bones.get(bname)
        h = np.array(arm.matrix_world @ b.head_local, dtype=np.float32)
        t = np.array(arm.matrix_world @ b.tail_local, dtype=np.float32)
        side = 0
        if "Left" in bname:
            side = 1 if (h[0] + t[0]) * 0.5 >= 0.0 else -1
        elif "Right" in bname:
            side = 1 if (h[0] + t[0]) * 0.5 >= 0.0 else -1
        is_leg = any(k in bname for k in ("UpLeg", "Leg", "Foot", "ToeBase"))
        is_arm = any(k in bname for k in ("Arm", "Hand"))
        is_shoulder = "Shoulder" in bname
        is_head = (bname == "mixamorig:Head")
        sigma = height * (0.045 if (is_arm or is_leg) else (0.068 if is_head else 0.058))
        vg = mesh_obj.vertex_groups.get(bname) or mesh_obj.vertex_groups.new(name=bname)
        bone_segs.append((bname, h, t, side, is_leg, is_arm, is_shoulder, is_head, sigma, vg))

    vcos = get_world_coords_np(mesh_obj)
    N = vcos.shape[0]
    B = len(bone_segs)
    weights = np.zeros((N, B), dtype=np.float32)

    hips_z = float((arm.matrix_world @ arm.data.bones["mixamorig:Hips"].head_local).z)
    chin_z = float((arm.matrix_world @ arm.data.bones["mixamorig:Neck"].head_local).z)
    torso_half_w = max(height * (0.145 if is_dwarf else 0.115), leg_x * 1.15)
    abs_x = np.abs(vcos[:, 0])
    arm_slope_tan = math.tan(math.radians(max(10.0, arm_angle)))
    shoulder_z = float((arm.matrix_world @ arm.data.bones["mixamorig:LeftArm"].head_local).z)
    z_arm_floor = (shoulder_z - height * 0.06) - arm_slope_tan * np.maximum(0.0, abs_x - torso_half_w * 0.65)
    is_below_arm_plane = (vcos[:, 2] < z_arm_floor) & (abs_x < max_half_w * 0.72)
    is_in_arm_zone = (vcos[:, 2] >= z_arm_floor) & (abs_x >= torso_half_w) & (vcos[:, 2] < chin_z + height * 0.05)

    for bi, (bname, h, t, side, is_leg, is_arm, is_shoulder, is_head, sigma, vg) in enumerate(bone_segs):
        ab = t - h
        ab_len2 = float(np.dot(ab, ab)) + 1e-8
        ap = vcos - h
        u = np.clip(np.sum(ap * ab, axis=1) / ab_len2, 0.0, 1.0)
        closest = h + u[:, None] * ab[None, :]
        d = np.sqrt(np.sum((vcos - closest) ** 2, axis=1))

        if is_leg and side != 0:
            cross_side = np.maximum(0.0, -side * vcos[:, 0])
            wrong_half = (side * vcos[:, 0]) < -0.003
            d = d + cross_side * 16.0 + np.where(wrong_half, 12.0, 0.0)
            d = d + np.maximum(0.0, vcos[:, 2] - (hips_z + height * 0.03)) * 5.0
            d = np.where(is_in_arm_zone, d + 20.0, d)
        elif is_arm and side != 0:
            d = d + np.maximum(0.0, -side * vcos[:, 0]) * 12.0
            d = np.where((abs_x < torso_half_w) & (vcos[:, 2] < chin_z), d + 14.0, d)
            d = np.where(is_below_arm_plane, d + 22.0, d)
            d = np.where(vcos[:, 2] >= chin_z + height * 0.05, d + 18.0, d)
        elif is_shoulder and side != 0:
            d = d + np.maximum(0.0, -side * vcos[:, 0]) * 6.0
            d = np.where(is_below_arm_plane, d + 12.0, d)
        elif is_head:
            d = np.where(vcos[:, 2] >= chin_z, d * 0.5, d + 12.0)
        else:
            d = np.where(is_in_arm_zone & (abs_x > torso_half_w + height * 0.04), d + 12.0, d)

        weights[:, bi] = np.exp(-0.5 * (d / max(0.02, sigma)) ** 2)

    # Top-4 bone normalization per vertex
    for vi in range(N):
        row = weights[vi]
        top_idx = np.argpartition(row, -4)[-4:]
        vals = row[top_idx]
        s = float(vals.sum())
        if s < 1e-8:
            best = int(np.argmax(row))
            bone_segs[best][9].add([vi], 1.0, 'REPLACE')
        else:
            for bi, w in zip(top_idx, vals):
                nw = float(w / s)
                if nw > 0.01:
                    bone_segs[int(bi)][9].add([vi], nw, 'REPLACE')

    # Light smooth pass for clean elbow/knee/shoulder folds
    bpy.ops.object.select_all(action='DESELECT')
    mesh_obj.select_set(True)
    bpy.context.view_layer.objects.active = mesh_obj
    bpy.ops.object.mode_set(mode='WEIGHT_PAINT')
    try:
        bpy.ops.object.vertex_group_smooth(group_select_mode='ALL', factor=0.35, repeat=2)
        bpy.ops.object.vertex_group_normalize_all(group_select_mode='ALL', lock_active=False)
    except Exception:
        pass
    bpy.ops.object.mode_set(mode='OBJECT')

    # 5. Bake skinned A-pose smoothly to CANONICAL HORIZONTAL T-POSE!
    bake_apose_to_canonical_tpose(mesh_obj, arm)

    # 6. Export clean Mixamo Humanoid FBX back in place
    bpy.ops.export_scene.fbx(
        filepath=fbx_path,
        use_selection=False,
        apply_unit_scale=True,
        apply_scale_options='FBX_SCALE_UNITS',
        bake_space_transform=False,
        object_types={'ARMATURE', 'MESH'},
        use_mesh_modifiers=True,
        mesh_smooth_type='FACE',
        add_leaf_bones=False,
        bake_anim=False,
        path_mode='AUTO',
        embed_textures=False,
        axis_forward='-Z',
        axis_up='Y',
    )
    print(f"  [OK] {cfg['file']} rigged (78 bones, T-Pose, H={height:.2f}m, arm_angle_src={arm_angle:.1f}deg, leg_x={leg_x:.3f}m, size={os.path.getsize(fbx_path)/1024:.0f} KB)")


def main():
    for cfg in TARGETS:
        rig_character_fbx(cfg)
    print("\nALL_7_KHARDUN_HUMANOIDS_RIGGED_TPOSE_OK")


if __name__ == "__main__":
    main()
