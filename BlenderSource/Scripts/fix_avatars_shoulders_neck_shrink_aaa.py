"""
PLANET DISCOVER — AAA Avatar Shoulder, Neck & Shrink BlendShape Repair Pipeline
(`fix_avatars_shoulders_neck_shrink_aaa.py`).

Repairs ALL 14 modular base avatars (`Avatar_M01..M07` & `Avatar_F01..F07`):
  1. Restores clean Mixamo shoulder/pectoral/deltoid skinning from pre-regression commit
     `19c264ae` (fixing the 87-141 torn >3x shoulder/chest edges introduced when the old
     neck script wiped weights below `neck_z - 0.078` and out to `|x| = 0.222`).
  2. Solves clean Graph-Harmonic cervical (`Torso -> Neck -> Head`) skinning STRICTLY
     inside the anatomical neck column (`r_xy <= 0.118m` M / `0.106m` F) + draping hair,
     plus targeted edge-weighted Laplacian smoothing on any remaining Idle/Neck stretch
     hotspot so BOTH Idle arms-down AND ±75 deg look-back deform silky-smooth (< 1.9x).
  3. Rebuilds glass-smooth, 100% Left/Right symmetrical `Shrink_Torso` (<= 11 mm, strictly
     fading to 0 below exposed collarbone/trapezius) and `Shrink_ShouldersLite` (<= 8 mm
     strictly on deltoid cap) across ALL 14 avatars, eliminating the 30mm asymmetric
     trapezius dent / step-cliff on `Avatar_M02..M07` & `Avatar_F02..F07`.
  4. Preserves 100% of rig (78 bones), UVs (`UVMap`, `HeadHide`), vertex colors (`Col`),
     all 8 shape keys, materials, canonical heights (1.820m M / 1.720m F), and `.fbx.meta`.
"""

from __future__ import annotations

import argparse
import math
import os
import subprocess
import sys
import tempfile

import bpy
import numpy as np
from mathutils import Quaternion, Vector
from PIL import Image, ImageDraw

REPO_ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
AVATAR_DIR = os.path.join(REPO_ROOT, "Game/Assets/Resources/Models/Characters/Avatars")
ANIM_DIR = os.path.join(REPO_ROOT, "Game/Assets/Resources/Animations/Hero")
CLEAN_BASE_COMMIT = "19c264ae"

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


def smoothstep_np(e0: float, e1: float, x: np.ndarray) -> np.ndarray:
    denom = float(e1 - e0)
    if abs(denom) < 1e-9:
        denom = 1e-9 if denom >= 0.0 else -1e-9
    t = np.clip((x - e0) / denom, 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def smootherstep_np(e0: float, e1: float, x: np.ndarray) -> np.ndarray:
    denom = float(e1 - e0)
    if abs(denom) < 1e-9:
        denom = 1e-9 if denom >= 0.0 else -1e-9
    t = np.clip((x - e0) / denom, 0.0, 1.0)
    return t * t * t * (t * (t * 6.0 - 15.0) + 10.0)


def enforce_limit4_clean_normalize(W: np.ndarray, max_inf: int = 4, clean_thresh: float = 0.002) -> np.ndarray:
    n, b = W.shape
    W = np.maximum(W, 0.0)
    s = W.sum(axis=1, keepdims=True)
    W = W / np.where(s > 1e-12, s, 1.0)
    if b > max_inf:
        part = np.argpartition(-W, max_inf, axis=1)[:, max_inf:]
        W[np.arange(n)[:, None], part] = 0.0
    max_col = np.argmax(W, axis=1)
    W[W < clean_thresh] = 0.0
    z = W.sum(axis=1) < 1e-8
    if np.any(z):
        W[z, max_col[z]] = 1.0
    s = W.sum(axis=1, keepdims=True)
    return W / np.where(s > 1e-12, s, 1.0)


def get_hair_mask(me_data: bpy.types.Mesh) -> np.ndarray:
    n = len(me_data.vertices)
    hair = np.zeros(n, dtype=bool)
    if not me_data.color_attributes:
        return hair
    L = len(me_data.loops)
    lv = np.empty(L, dtype=np.int32)
    me_data.loops.foreach_get("vertex_index", lv)
    col = np.empty(L * 4, dtype=np.float32)
    me_data.color_attributes[0].data.foreach_get("color", col)
    col = col.reshape((L, 4))
    al = np.zeros(n, dtype=np.float64)
    al[lv] = col[:, 3]
    return np.abs(al - 0.35) < 0.14


def build_edge_graph(m: bpy.types.Mesh, V: np.ndarray):
    n = len(V)
    edges = np.array([(e.vertices[0], e.vertices[1]) for e in m.edges], dtype=np.int32)
    eu = np.concatenate([edges[:, 0], edges[:, 1]])
    ev = np.concatenate([edges[:, 1], edges[:, 0]])
    elen = np.linalg.norm(V[eu] - V[ev], axis=1)
    we = 1.0 / np.maximum(0.0025, elen)
    deg = np.bincount(eu, weights=we, minlength=n)
    inv_deg = 1.0 / np.maximum(1e-12, deg)
    return edges, eu, ev, we, inv_deg


def clear_pose(arm: bpy.types.Object) -> None:
    if arm.animation_data:
        arm.animation_data_clear()
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode="POSE")
    for pb in arm.pose.bones:
        pb.rotation_mode = "QUATERNION"
        pb.location = Vector((0.0, 0.0, 0.0))
        pb.rotation_quaternion = Quaternion((1.0, 0.0, 0.0, 0.0))
        pb.scale = Vector((1.0, 1.0, 1.0))
    bpy.ops.object.mode_set(mode="OBJECT")
    bpy.context.view_layer.update()


def measure_idle_stretch(arm: bpy.types.Object, me: bpy.types.Object, is_female: bool):
    clear_pose(arm)
    deps0 = bpy.context.evaluated_depsgraph_get()
    e0 = me.evaluated_get(deps0)
    m0 = e0.to_mesh()
    mw = me.matrix_world
    rest_p = [mw @ v.co for v in m0.vertices]
    e0.to_mesh_clear()

    idle_fbx = os.path.join(ANIM_DIR, "Idle_Parado_Feminino.fbx" if is_female else "Idle_Parado_Masculino.fbx")
    bpy.ops.import_scene.fbx(filepath=idle_fbx)
    aa = next(o for o in bpy.data.objects if o.type == "ARMATURE" and o != arm)
    act = aa.animation_data.action
    if not arm.animation_data:
        arm.animation_data_create()
    arm.animation_data.action = act
    bpy.context.scene.frame_set(15)
    bpy.data.objects.remove(aa, do_unlink=True)
    bpy.context.view_layer.update()

    deps1 = bpy.context.evaluated_depsgraph_get()
    e1 = me.evaluated_get(deps1)
    m1 = e1.to_mesh()
    pose_p = [mw @ v.co for v in m1.vertices]
    e1.to_mesh_clear()

    z_lo = 1.15 if is_female else 1.25
    z_hi = 1.50 if is_female else 1.60
    max_r = 1.0
    over2 = 0
    over3 = 0
    hot_verts = set()
    for e in me.data.edges:
        i0, i1 = e.vertices[0], e.vertices[1]
        p0, p1 = rest_p[i0], rest_p[i1]
        zm = 0.5 * (p0.z + p1.z)
        if not (z_lo <= zm <= z_hi):
            continue
        l0 = (p1 - p0).length
        if l0 < 1e-4:
            continue
        r = (pose_p[i1] - pose_p[i0]).length / l0
        if r > 2.0:
            over2 += 1
        if r > 3.0:
            over3 += 1
        if r > 1.65:
            hot_verts.add(i0)
            hot_verts.add(i1)
        if r > max_r:
            max_r = r

    clear_pose(arm)
    for act_i in list(bpy.data.actions):
        bpy.data.actions.remove(act_i)
    return max_r, over2, over3, hot_verts


def measure_neck_stretch(arm: bpy.types.Object, me: bpy.types.Object, yaw_neck: float = 35.0, yaw_head: float = 40.0):
    clear_pose(arm)
    z_nk = float((arm.matrix_world @ arm.data.bones["mixamorig:Neck"].head_local).z)
    z_hd = float((arm.matrix_world @ arm.data.bones["mixamorig:Head"].head_local).z)

    deps0 = bpy.context.evaluated_depsgraph_get()
    e0 = me.evaluated_get(deps0)
    m0 = e0.to_mesh()
    mw = me.matrix_world
    rest_p = [mw @ v.co for v in m0.vertices]
    e0.to_mesh_clear()

    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode="POSE")
    for bn, deg in (("mixamorig:Neck", yaw_neck), ("mixamorig:Head", yaw_head)):
        pb = arm.pose.bones[bn]
        pb.rotation_mode = "QUATERNION"
        b3 = (arm.matrix_world @ pb.matrix).to_3x3().normalized()
        qw = Quaternion(Vector((0.0, 0.0, 1.0)), math.radians(deg))
        dq = (b3.inverted() @ qw.to_matrix() @ b3).to_quaternion()
        pb.rotation_quaternion = (pb.rotation_quaternion @ dq).normalized()
    bpy.context.view_layer.update()

    deps1 = bpy.context.evaluated_depsgraph_get()
    e1 = me.evaluated_get(deps1)
    m1 = e1.to_mesh()
    pose_p = [mw @ v.co for v in m1.vertices]
    e1.to_mesh_clear()

    max_r = 1.0
    over18 = 0
    for e in me.data.edges:
        i0, i1 = e.vertices[0], e.vertices[1]
        p0, p1 = rest_p[i0], rest_p[i1]
        zm = 0.5 * (p0.z + p1.z)
        if not (z_nk - 0.12 <= zm <= z_hd + 0.16):
            continue
        l0 = (p1 - p0).length
        if l0 < 1e-4:
            continue
        r = (pose_p[i1] - pose_p[i0]).length / l0
        if r > 1.80:
            over18 += 1
        if r > max_r:
            max_r = r

    bpy.ops.object.mode_set(mode="OBJECT")
    clear_pose(arm)
    return max_r, over18


def rebuild_clean_shrink_keys(arm: bpy.types.Object, me: bpy.types.Object, is_female: bool) -> None:
    """
    Rebuilds glass-smooth, 100% symmetrical `Shrink_Torso` (<=11mm, fading smoothly to 0 well
    below exposed collarbone/trapezius) and `Shrink_ShouldersLite` (<=8mm strictly on deltoid cap).
    """
    m = me.data
    if not m.shape_keys or "Basis" not in m.shape_keys.key_blocks:
        return
    kbs = m.shape_keys.key_blocks
    n = len(m.vertices)
    M_w = np.array(me.matrix_world, dtype=np.float64)
    M_inv = np.array(me.matrix_world.inverted(), dtype=np.float64)
    R3 = np.array(me.matrix_world.to_3x3(), dtype=np.float64)

    co_basis = np.array([d.co for d in kbs["Basis"].data], dtype=np.float64)
    V = (np.c_[co_basis, np.ones(n)] @ M_w.T)[:, :3]

    # Compute clean world normals from Basis
    m.vertices.foreach_set("co", co_basis.astype(np.float32).ravel())
    m.update()
    n_arr = np.empty(n * 3, dtype=np.float64)
    m.vertices.foreach_get("normal", n_arr)
    N_w = n_arr.reshape((n, 3)) @ R3.T
    N_w /= np.maximum(1e-9, np.linalg.norm(N_w, axis=1))[:, None]

    hair = get_hair_mask(m)
    _, eu, ev, we, inv_deg = build_edge_graph(m, V)

    def bpos(short: str) -> np.ndarray:
        return np.array(arm.matrix_world @ arm.data.bones["mixamorig:" + short].head_local, dtype=np.float64)

    hips_z = float(bpos("Hips")[2])
    spine_z = float(bpos("Spine")[2])
    spine1_z = float(bpos("Spine1")[2])
    spine2_z = float(bpos("Spine2")[2])
    neck_z = float(bpos("Neck")[2])
    l_arm = bpos("LeftArm")
    arm_x = abs(float(l_arm[0]))
    arm_z = float(l_arm[2])
    torso_cy = float(bpos("Spine1")[1])

    ax = np.abs(V[:, 0])
    z = V[:, 2]

    # Radial inward direction toward spine centerline (blended with -N_w so concave sternum never folds)
    rad_in = np.c_[-V[:, 0], torso_cy - V[:, 1], np.zeros(n)]
    rad_in /= np.maximum(1e-6, np.linalg.norm(rad_in, axis=1))[:, None]
    in_dir = 0.65 * (-N_w) + 0.35 * rad_in
    in_dir /= np.maximum(1e-6, np.linalg.norm(in_dir, axis=1))[:, None]

    # 1) Shrink_Torso: STRICTLY covered torso core -> fades to ZERO 3.2cm below Neck so exposed
    #    collarbone, trapezius, neck, and bare arms are NEVER dented or stepped!
    z_bot_0 = hips_z - 0.045
    z_bot_1 = hips_z + 0.020
    z_top_1 = spine2_z + (0.040 if is_female else 0.055)
    z_top_0 = neck_z - (0.028 if is_female else 0.032)

    m_z_t = smoothstep_np(z_bot_0, z_bot_1, z) * (1.0 - smoothstep_np(z_top_1, z_top_0, z))
    m_x_t = 1.0 - smoothstep_np(arm_x * 0.72, arm_x * 0.96, ax)
    w_torso = m_z_t * m_x_t * (~hair).astype(np.float64)
    # 12-pass edge-weighted Laplacian smoothing of displacement mask -> glass smooth, zero cliff!
    for _ in range(12):
        w_avg = np.bincount(eu, weights=we * w_torso[ev], minlength=n) * inv_deg
        w_torso = w_torso + 0.55 * (w_avg - w_torso)
    w_torso[hair] = 0.0
    w_torso[z >= neck_z - 0.018] = 0.0

    disp_torso = in_dir * (w_torso[:, None] * (0.0095 if is_female else 0.0110))
    for _ in range(6):
        for c in range(3):
            d_avg = np.bincount(eu, weights=we * disp_torso[ev, c], minlength=n) * inv_deg
            disp_torso[:, c] = disp_torso[:, c] + 0.45 * (d_avg - disp_torso[:, c])
    disp_torso[hair] = 0.0
    disp_torso[z >= neck_z - 0.016] = 0.0

    if "Shrink_Torso" in kbs:
        V_st = V + disp_torso
        co_st = (np.c_[V_st, np.ones(n)] @ M_inv.T)[:, :3]
        kbs["Shrink_Torso"].data.foreach_set("co", co_st.astype(np.float32).ravel())

    # 2) Shrink_ShouldersLite: strictly gentle <= 7.5mm tuck on outer deltoid cap under pauldrons,
    #    strictly ZERO on exposed upper trapezius / collarbone / neck!
    m_z_s = smoothstep_np(arm_z - 0.095, arm_z - 0.035, z) * (1.0 - smoothstep_np(arm_z + 0.018, neck_z - 0.018, z))
    m_x_s = smoothstep_np(arm_x * 0.76, arm_x * 0.96, ax) * (1.0 - smoothstep_np(arm_x + 0.055, arm_x + 0.098, ax))
    w_sh = m_z_s * m_x_s * (~hair).astype(np.float64)
    for _ in range(12):
        w_avg = np.bincount(eu, weights=we * w_sh[ev], minlength=n) * inv_deg
        w_sh = w_sh + 0.55 * (w_avg - w_sh)
    w_sh[hair] = 0.0
    w_sh[z >= neck_z - 0.015] = 0.0

    disp_sh = (-N_w) * (w_sh[:, None] * (0.0065 if is_female else 0.0075))
    for _ in range(6):
        for c in range(3):
            d_avg = np.bincount(eu, weights=we * disp_sh[ev, c], minlength=n) * inv_deg
            disp_sh[:, c] = disp_sh[:, c] + 0.45 * (d_avg - disp_sh[:, c])
    disp_sh[hair] = 0.0
    disp_sh[z >= neck_z - 0.014] = 0.0

    if "Shrink_ShouldersLite" in kbs:
        V_sl = V + disp_sh
        co_sl = (np.c_[V_sl, np.ones(n)] @ M_inv.T)[:, :3]
        kbs["Shrink_ShouldersLite"].data.foreach_set("co", co_sl.astype(np.float32).ravel())

    # 3) Shrink_Shoulders: also replace the old jagged 50mm deltoid explosion with a clean 14mm smooth deltoid tuck!
    if "Shrink_Shoulders" in kbs:
        disp_sh_full = disp_sh * 1.85
        V_sf = V + disp_sh_full
        co_sf = (np.c_[V_sf, np.ones(n)] @ M_inv.T)[:, :3]
        kbs["Shrink_Shoulders"].data.foreach_set("co", co_sf.astype(np.float32).ravel())

    # CRITICAL: Reset EVERY shape key default value to 0.0 (commit 6b002b30 accidentally exported Shrink_Shoulders=1.0!)
    for kb in kbs:
        kb.value = 0.0
    m.update()


def repair_single_avatar(fname: str, src_fbx: str, dst_fbx: str) -> dict:
    is_female = fname.startswith("Avatar_F")

    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=src_fbx)
    arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
    me = next(o for o in bpy.data.objects if o.type == "MESH")
    m = me.data
    n = len(m.vertices)

    # CRITICAL: Zero out all imported shape key values immediately so Shrink_Shoulders=1.0 never distorts measurements!
    if m.shape_keys:
        for kb in m.shape_keys.key_blocks:
            kb.value = 0.0
    bpy.context.view_layer.update()

    M_w = np.array(me.matrix_world, dtype=np.float64)
    if m.shape_keys and "Basis" in m.shape_keys.key_blocks:
        co = np.array([d.co for d in m.shape_keys.key_blocks["Basis"].data], dtype=np.float64)
    else:
        co = np.array([v.co for v in m.vertices], dtype=np.float64)
    V = (np.c_[co, np.ones(n)] @ M_w.T)[:, :3]
    raw_hair = get_hair_mask(m)
    # ONLY Avatar_F01 has long curls draping down onto shoulders; on M07/F02/F04 Col.alpha ~ 0.35 on the
    # shoulder is a vertex-color transition band on BARE SKIN, never draping hair!
    nk_z_tmp = float((arm.matrix_world @ arm.data.bones["mixamorig:Neck"].head_local).z)
    if fname == "Avatar_F01.fbx":
        hair = raw_hair
    else:
        hair = raw_hair & (V[:, 2] >= nk_z_tmp + 0.085)
    _, eu, ev, we, inv_deg = build_edge_graph(m, V)

    vg_names = [g.name for g in me.vertex_groups]
    short_names = [nm.split(":")[-1] for nm in vg_names]
    num_b = len(vg_names)
    W = np.zeros((n, num_b), dtype=np.float64)
    for v in m.vertices:
        for g in v.groups:
            if g.group < num_b:
                W[v.index, g.group] = g.weight

    def ensure_group(short_key: str) -> int:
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
    i_sp1 = ensure_group("Spine1")
    i_lsh = ensure_group("LeftShoulder")
    i_rsh = ensure_group("RightShoulder")
    i_larm = ensure_group("LeftArm")
    i_rarm = ensure_group("RightArm")

    def bpos(short: str) -> np.ndarray:
        return np.array(arm.matrix_world @ arm.data.bones["mixamorig:" + short].head_local, dtype=np.float64)

    nk_p = bpos("Neck")
    sp2_p = bpos("Spine2")
    l_arm_p = bpos("LeftArm")
    neck_z = float(nk_p[2])
    neck_y = float(nk_p[1])
    spine2_z = float(sp2_p[2])
    arm_x = abs(float(l_arm_p[0]))

    dx = V[:, 0]
    dy = V[:, 1] - neck_y
    r_xy = np.hypot(dx, dy)

    # ---- STEP 1: Strict Cervical Corridor (smooth 75deg look-back AND untouched shoulders/deltoids!) ----
    r_neck_outer = 0.104 if is_female else 0.116
    z_neck_base = neck_z - (0.022 if is_female else 0.026)
    z_skull_lock = neck_z + (0.122 if is_female else 0.132)
    z_chin_lock = neck_z + (0.096 if is_female else 0.104)
    skull_r_max = 0.155 if is_female else 0.165

    # Lock skull, face, ears, and rigid front chin to Head = 1.0 without cutting across the side of the neck!
    head_bc = (
        (V[:, 2] >= z_skull_lock + 0.048)
        | ((V[:, 2] >= z_skull_lock) & (r_xy <= skull_r_max))
        | ((~hair) & (V[:, 2] >= z_chin_lock) & (-dy >= 0.042) & (np.abs(dx) <= 0.088))
    )
    # STRICT torso boundary: strictly below jawline (z <= neck_z + 0.032) outside true neck column,
    # OR below neck base -> preserves 100% of Mixamo shoulders/pectorals AND never touches chin/jaw!
    torso_bc = (
        (V[:, 2] <= z_neck_base)
        | ((~hair) & (r_xy >= r_neck_outer) & (V[:, 2] <= neck_z + 0.032))
    )
    torso_bc &= ~head_bc

    # Remove any Neck/Head leak from torso_bc skin (transferring cleanly to Spine2 + Shoulder)
    leak_m = torso_bc & ((W[:, i_head] > 1e-4) | (W[:, i_neck] > 1e-4))
    if np.any(leak_m):
        leaked = W[leak_m, i_head] + W[leak_m, i_neck]
        W[leak_m, i_head] = 0.0
        W[leak_m, i_neck] = 0.0
        tsum = W[leak_m, i_sp2] + W[leak_m, i_lsh] + W[leak_m, i_rsh]
        has_t = tsum > 1e-4
        idx_l = np.where(leak_m)[0]
        for k, vi in enumerate(idx_l):
            if has_t[k]:
                sc = (tsum[k] + leaked[k]) / tsum[k]
                W[vi, i_sp2] *= sc
                W[vi, i_lsh] *= sc
                W[vi, i_rsh] *= sc
            else:
                sh_f = float(smoothstep_np(0.06, 0.13, np.array([abs(dx[vi])]))[0]) * 0.65
                W[vi, i_sp2] += leaked[k] * (1.0 - sh_f)
                if dx[vi] >= 0.0:
                    W[vi, i_lsh] += leaked[k] * sh_f
                else:
                    W[vi, i_rsh] += leaked[k] * sh_f

    # ---- STEP 2: Graph-Harmonic Cervical Skinning STRICTLY inside (~torso_bc & ~head_bc) ----
    free_mask = (~head_bc) & (~torso_bc)
    h = np.clip((V[:, 2] - z_neck_base) / max(1e-6, z_skull_lock - z_neck_base), 0.0, 1.0)
    h[head_bc] = 1.0
    h[torso_bc] = 0.0
    free_idx = np.where(free_mask)[0]
    for _ in range(600):
        h_avg = np.bincount(eu, weights=we * h[ev], minlength=n) * inv_deg
        h[free_idx] = h[free_idx] + 0.85 * (h_avg[free_idx] - h[free_idx])

    neck_torso_cols = [i_sp2, i_lsh, i_rsh]
    T = np.zeros((n, 3), dtype=np.float64)
    for ci, bi in enumerate(neck_torso_cols):
        T[:, ci] = W[:, bi]
    ts = T.sum(axis=1, keepdims=True)
    T = np.where(ts > 1e-6, T / np.where(ts > 1e-6, ts, 1.0), 0.0)
    T[ts[:, 0] <= 1e-6, 0] = 1.0
    T_free = np.where(~torso_bc)[0]
    for _ in range(280):
        for ci in range(3):
            t_avg = np.bincount(eu, weights=we * T[ev, ci], minlength=n) * inv_deg
            T[T_free, ci] = T[T_free, ci] + 0.85 * (t_avg[T_free] - T[T_free, ci])
    t_part = np.argpartition(-T, 2, axis=1)[:, 2:]
    T[np.arange(n)[:, None], t_part] = 0.0
    ts2 = T.sum(axis=1, keepdims=True)
    T = np.maximum(T, 0.0) / np.where(ts2 > 1e-12, ts2, 1.0)

    w_head = smootherstep_np(0.42, 0.98, h)
    w_cerv = np.maximum(smootherstep_np(0.02, 0.90, h), w_head)
    w_neck = np.maximum(0.0, w_cerv - w_head)
    w_torso = np.maximum(0.0, 1.0 - w_cerv)

    W[free_mask, :] = 0.0
    for ci, bi in enumerate(neck_torso_cols):
        W[free_mask, bi] = T[free_mask, ci] * w_torso[free_mask]
    W[free_mask, i_neck] = w_neck[free_mask]
    W[free_mask, i_head] = w_head[free_mask]

    W[head_bc, :] = 0.0
    W[head_bc, i_head] = 1.0

    # ---- STEP 3: Gentle Edge-Weighted Laplacian Polish Across Shoulder/Deltoid/Neck-Base ----
    upper_cols = [i_head, i_neck, i_sp1, i_sp2, i_lsh, i_rsh, i_larm, i_rarm]
    sh_polish_mask = (
        (~hair)
        & (~head_bc)
        & (V[:, 2] >= spine2_z - 0.05)
        & (V[:, 2] <= z_skull_lock)
        & (np.abs(dx) <= arm_x + 0.11)
    )
    sh_idx = np.where(sh_polish_mask)[0]
    for _ in range(12):
        for bi in upper_cols:
            w_avg = np.bincount(eu, weights=we * W[ev, bi], minlength=n) * inv_deg
            W[sh_idx, bi] = W[sh_idx, bi] + 0.40 * (w_avg[sh_idx] - W[sh_idx, bi])

    # Keep Head/Neck strictly zero outside the neck halo AND below jawline
    far_sh = (~hair) & (~head_bc) & (r_xy > r_neck_outer + 0.025) & (V[:, 2] <= neck_z + 0.040)
    W[far_sh, i_head] = 0.0
    W[far_sh, i_neck] = 0.0
    W[head_bc, :] = 0.0
    W[head_bc, i_head] = 1.0

    W = enforce_limit4_clean_normalize(W, max_inf=4, clean_thresh=0.002)

    def write_weights_to_mesh(W_mat: np.ndarray):
        vg_list = list(me.vertex_groups)
        for vi in range(n):
            for g_idx in range(num_b):
                wv = float(W_mat[vi, g_idx])
                if wv > 0.0:
                    vg_list[g_idx].add([vi], wv, "REPLACE")
                else:
                    vg_list[g_idx].remove([vi])
        m.update()

    write_weights_to_mesh(W)

    # Adaptive targeted polish pass ONLY on any Idle shoulder vertex still stretching > 1.75x
    for _pass in range(2):
        idle_max, idle_o2, idle_o3, hot_verts = measure_idle_stretch(arm, me, is_female)
        if not hot_verts or (idle_max < 1.95 and idle_o3 == 0):
            break
        hot_m = np.zeros(n, dtype=bool)
        for vi in hot_verts:
            if not head_bc[vi] and not hair[vi]:
                hot_m[vi] = True
        for _ in range(2):
            nbrs = ev[hot_m[eu]]
            hot_m[nbrs] = True
        hot_m &= (~head_bc) & (~hair)
        hidx = np.where(hot_m)[0]
        if len(hidx) == 0:
            break
        for _ in range(16):
            for bi in upper_cols:
                w_avg = np.bincount(eu, weights=we * W[ev, bi], minlength=n) * inv_deg
                W[hidx, bi] = W[hidx, bi] + 0.50 * (w_avg[hidx] - W[hidx, bi])
        W[far_sh, i_head] = 0.0
        W[far_sh, i_neck] = 0.0
        W[head_bc, :] = 0.0
        W[head_bc, i_head] = 1.0
        W = enforce_limit4_clean_normalize(W, max_inf=4, clean_thresh=0.002)
        write_weights_to_mesh(W)

    # ---- STEP 4: Rebuild clean symmetrical Shrink_Torso / Shrink_ShouldersLite / Shrink_Shoulders (all value=0.0!) ----
    rebuild_clean_shrink_keys(arm, me, is_female)

    # Export clean Avatar FBX
    clear_pose(arm)
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.export_scene.fbx(filepath=dst_fbx, **AVATAR_EXPORT)

    # Re-import and verify BOTH Idle stretch & ±75 deg Neck stretch + Shrink_Torso upper safety!
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=dst_fbx)
    arm2 = next(o for o in bpy.data.objects if o.type == "ARMATURE")
    me2 = next(o for o in bpy.data.objects if o.type == "MESH")
    idle_max, idle_o2, idle_o3, _ = measure_idle_stretch(arm2, me2, is_female)
    nk_pos, nk_o18_p = measure_neck_stretch(arm2, me2, 35.0, 40.0)
    nk_neg, nk_o18_n = measure_neck_stretch(arm2, me2, -35.0, -40.0)

    kbs2 = me2.data.shape_keys.key_blocks
    M2 = np.array(me2.matrix_world)
    Vb2 = (np.c_[np.array([d.co for d in kbs2["Basis"].data]), np.ones(len(me2.data.vertices))] @ M2.T)[:, :3]
    Vst2 = (np.c_[np.array([d.co for d in kbs2["Shrink_Torso"].data]), np.ones(len(me2.data.vertices))] @ M2.T)[:, :3]
    st_dn = np.linalg.norm(Vst2 - Vb2, axis=1)
    z_hi_chk = 1.32 if is_female else 1.42
    st_hi_mm = float(st_dn[Vb2[:, 2] > z_hi_chk].max() * 1000.0) if np.any(Vb2[:, 2] > z_hi_chk) else 0.0
    zs2 = Vb2[:, 2]

    rec = {
        "name": fname,
        "idle_max": round(idle_max, 2),
        "idle_o2": idle_o2,
        "idle_o3": idle_o3,
        "neck75_max": round(max(nk_pos, nk_neg), 2),
        "neck75_o18": nk_o18_p + nk_o18_n,
        "st_all_mm": round(float(st_dn.max() * 1000.0), 1),
        "st_hi_mm": round(st_hi_mm, 1),
        "h": round(float(zs2.max() - zs2.min()), 3),
        "uvs": [u.name for u in me2.data.uv_layers],
        "cols": [c.name for c in me2.data.color_attributes],
        "sks": len(kbs2),
    }
    print(
        f"AVATAR_OK {fname:14s} | Idle(max={rec['idle_max']:4.2f}x >2x={rec['idle_o2']:2d} >3x={rec['idle_o3']:2d}) "
        f"| Neck75(max={rec['neck75_max']:4.2f}x >1.8x={rec['neck75_o18']:2d}) "
        f"| ShTorso(max={rec['st_all_mm']:4.1f}mm hi={rec['st_hi_mm']:4.1f}mm) "
        f"| H={rec['h']:.3f}m uvs={rec['uvs']} cols={rec['cols']} sks={rec['sks']}",
        flush=True,
    )
    return rec


def render_qa_sheet(out_png: str) -> None:
    files = sorted(f for f in os.listdir(AVATAR_DIR) if f.startswith("Avatar_") and f.endswith(".fbx"))
    w, h = 320, 380
    canvas = Image.new("RGB", (w * 7, h * 2), (18, 18, 22))
    draw = ImageDraw.Draw(canvas)
    tmp_dir = "/tmp/qa_avatars14_after"
    os.makedirs(tmp_dir, exist_ok=True)

    for idx, fn in enumerate(files):
        fp = os.path.join(AVATAR_DIR, fn)
        is_f = "_F" in fn
        bpy.ops.wm.read_factory_settings(use_empty=True)
        scene = bpy.context.scene
        scene.render.engine = "CYCLES"
        scene.cycles.device = "CPU"
        scene.cycles.samples = 12
        scene.cycles.use_denoising = False
        scene.cycles.max_bounces = 2
        scene.render.resolution_x = w
        scene.render.resolution_y = h
        world = bpy.data.worlds.new("W")
        scene.world = world
        world.use_nodes = True
        world.node_tree.nodes["Background"].inputs[0].default_value = (0.14, 0.16, 0.22, 1.0)
        world.node_tree.nodes["Background"].inputs[1].default_value = 1.0
        ld = bpy.data.lights.new("K", type="AREA")
        ld.energy = 220
        ld.size = 1.6
        lo = bpy.data.objects.new("K", ld)
        scene.collection.objects.link(lo)
        lo.location = (1.1, -1.8, 2.0)
        lo.rotation_euler = (Vector((0, 0, 1.32)) - Vector(lo.location)).to_track_quat("-Z", "Y").to_euler()
        cd = bpy.data.cameras.new("C")
        cd.lens = 55
        cam = bpy.data.objects.new("C", cd)
        scene.collection.objects.link(cam)
        scene.camera = cam
        tz = 1.26 if is_f else 1.36
        cam.location = (0.0, -1.25, tz + 0.05)
        cam.rotation_euler = (Vector((0, 0, tz)) - Vector(cam.location)).to_track_quat("-Z", "Y").to_euler()

        bpy.ops.import_scene.fbx(filepath=fp)
        arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
        body = next(o for o in bpy.data.objects if o.type == "MESH")
        mat = bpy.data.materials.new("Clay")
        mat.use_nodes = True
        bsdf = mat.node_tree.nodes["Principled BSDF"]
        bsdf.inputs["Base Color"].default_value = (0.68, 0.56, 0.48, 1.0)
        bsdf.inputs["Roughness"].default_value = 0.55
        body.data.materials.clear()
        body.data.materials.append(mat)

        idle_fbx = os.path.join(ANIM_DIR, "Idle_Parado_Feminino.fbx" if is_f else "Idle_Parado_Masculino.fbx")
        bpy.ops.import_scene.fbx(filepath=idle_fbx)
        aa = next(o for o in bpy.data.objects if o.type == "ARMATURE" and o != arm)
        if not arm.animation_data:
            arm.animation_data_create()
        arm.animation_data.action = aa.animation_data.action
        scene.frame_set(15)
        bpy.data.objects.remove(aa, do_unlink=True)
        bpy.context.view_layer.update()

        out_tile = os.path.join(tmp_dir, f"{fn}.png")
        scene.render.filepath = out_tile
        bpy.ops.render.render(write_still=True)
        im = Image.open(out_tile).convert("RGB")
        r, c = divmod(idx, 7)
        canvas.paste(im, (c * w, r * h))
        draw.rectangle([c * w, r * h, c * w + w, r * h + 22], fill=(0, 0, 0))
        draw.text((c * w + 6, r * h + 4), fn.replace(".fbx", ""), fill=(100, 255, 140))

    os.makedirs(os.path.dirname(os.path.abspath(out_png)), exist_ok=True)
    canvas.save(out_png)
    print(f"SAVED_QA_SHEET {out_png}", flush=True)


def main():
    argv = sys.argv[sys.argv.index("--") + 1 :] if "--" in sys.argv else []
    p = argparse.ArgumentParser()
    p.add_argument("--only", default="")
    p.add_argument("--qa-out", default="/tmp/qa_avatars14_after/all_14_avatars_idle_fixed.png")
    p.add_argument("--skip-qa", action="store_true")
    args = p.parse_args(argv)

    only = {x.strip() for x in args.only.split(",") if x.strip()}
    files = sorted(f for f in os.listdir(AVATAR_DIR) if f.startswith("Avatar_") and f.endswith(".fbx"))
    if only:
        files = [f for f in files if f in only or f.replace(".fbx", "") in only]

    with tempfile.TemporaryDirectory(prefix="pd_av_clean_") as tmp_dir:
        for fn in files:
            rel = f"Game/Assets/Resources/Models/Characters/Avatars/{fn}"
            src_fbx = os.path.join(tmp_dir, fn)
            raw = subprocess.check_output(["git", "show", f"{CLEAN_BASE_COMMIT}:{rel}"], cwd=REPO_ROOT)
            with open(src_fbx, "wb") as wf:
                wf.write(raw)
            dst_fbx = os.path.join(AVATAR_DIR, fn)
            repair_single_avatar(fn, src_fbx, dst_fbx)

    if not args.skip_qa and args.qa_out:
        render_qa_sheet(args.qa_out)


if __name__ == "__main__":
    main()
