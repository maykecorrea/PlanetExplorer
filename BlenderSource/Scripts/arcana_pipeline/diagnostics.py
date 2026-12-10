"""
PlanetExplorer — Feature F6 Headless Blender Quantitative Diagnostics & Cycles Contact-Sheet Renderer.

Usable BOTH as a headless Blender CLI and as an importable module:
  - Always imports animation FBXs with `anim_offset=0.0` (exact 1:1 alignment with Unity `.meta`)
    and synchronizes pose-bone `rotation_mode` (`QUATERNION` vs `XYZ`) with imported fcurves.
  - Computes comprehensive rest-mesh topology/skinning bleed metrics + full 204-frame
    deformed-mesh alignment, grounding, foot-slide, edge-stretch (`rest_len > 1e-5` AND
    `degenerate_edges_lt_0_5mm` transparency), T-Pose pop, loop closure, and natural motion JSON.
  - Renders Cycles CPU (`-t 2`, `400x560`, 12 samples, `max_bounces=2`) 6-view Rest T-Pose &
    Idle contact sheets with PBR `_albedo`/`_emissive`/`_normal` textures, visible `Z=0` ground
    disc, projected `X=0`/`Y=0`/`Z=0` overlays (`world_to_camera_view`), and 5-frame motion strips.

CLI Usage:
  /usr/bin/blender --background -t 2 --python BlenderSource/Scripts/arcana_pipeline/diagnostics.py -- \
    --model-fbx /tmp/canary_a/Class_01_BioAlquimista.fbx \
    --idle-fbx /tmp/canary_a/Idle_Authored_bio_alquimista.fbx \
    --class-id bio_alquimista \
    --metrics-out /tmp/canary_a/metrics.json \
    --render-rest-out /tmp/canary_a/rest_6view.png \
    --render-out /tmp/canary_a/idle_6view.png \
    --strip-out /tmp/canary_a/strip.png
"""

from __future__ import annotations

import argparse
import json
import math
import os
import sys
import tempfile
from collections import deque
from typing import Any, Dict, List, Optional, Sequence, Tuple

import bmesh
import bpy
import numpy as np
from bpy_extras.object_utils import world_to_camera_view
from mathutils import Vector

SCRIPT_DIR = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
if SCRIPT_DIR not in sys.path:
    sys.path.insert(0, SCRIPT_DIR)

from arcana_pipeline import UNITY_CLASSES_TEX_DIR, resolve_class_entry


LOOP_CHECK_BONES: Tuple[str, ...] = (
    "mixamorig:Hips",
    "mixamorig:Spine",
    "mixamorig:Spine1",
    "mixamorig:Spine2",
    "mixamorig:Neck",
    "mixamorig:Head",
    "mixamorig:LeftShoulder",
    "mixamorig:LeftArm",
    "mixamorig:LeftForeArm",
    "mixamorig:LeftHand",
    "mixamorig:RightShoulder",
    "mixamorig:RightArm",
    "mixamorig:RightForeArm",
    "mixamorig:RightHand",
    "mixamorig:LeftUpLeg",
    "mixamorig:LeftLeg",
    "mixamorig:LeftFoot",
    "mixamorig:LeftToeBase",
    "mixamorig:RightUpLeg",
    "mixamorig:RightLeg",
    "mixamorig:RightFoot",
    "mixamorig:RightToeBase",
)


def _bl_to_unity(v: Vector) -> Vector:
    return Vector((-float(v.x), float(v.z), -float(v.y)))


def _eval_mesh_world_np(mesh: bpy.types.Object) -> np.ndarray:
    deps = bpy.context.evaluated_depsgraph_get()
    ev = mesh.evaluated_get(deps)
    me = ev.to_mesh()
    try:
        n = len(me.vertices)
        co = np.empty(n * 3, dtype=np.float32)
        me.vertices.foreach_get("co", co)
        co64 = co.astype(np.float64).reshape((n, 3))
        mw = np.array(mesh.matrix_world, dtype=np.float64)
        return co64 @ mw[:3, :3].T + mw[:3, 3]
    finally:
        ev.to_mesh_clear()


def _reset_armature_pose(arm: bpy.types.Object) -> None:
    for pb in arm.pose.bones:
        pb.location = (0.0, 0.0, 0.0)
        pb.rotation_quaternion = (1.0, 0.0, 0.0, 0.0)
        pb.rotation_euler = (0.0, 0.0, 0.0)
        pb.scale = (1.0, 1.0, 1.0)


def _extract_hand_unity(arm: bpy.types.Object, side: str) -> Tuple[List[float], List[float], List[float]]:
    pb = arm.pose.bones[f"mixamorig:{side}Hand"]
    M4 = arm.matrix_world @ pb.matrix
    pos = _bl_to_unity(M4.translation)
    M3 = M4.to_quaternion().to_matrix()
    up_u = _bl_to_unity(M3 @ Vector((0.0, 1.0, 0.0))).normalized()
    fwd_u = _bl_to_unity(M3 @ Vector((0.0, 0.0, 1.0))).normalized()
    return (
        [round(float(c), 4) for c in pos],
        [round(float(c), 4) for c in up_u],
        [round(float(c), 4) for c in fwd_u],
    )


# ---------------------------------------------------------------------------
# 1. Loader (`anim_offset=0.0` Mandatory!)
# ---------------------------------------------------------------------------


def load_character_and_idle(
    model_fbx: str,
    idle_fbx: Optional[str] = None,
) -> Tuple[bpy.types.Object, bpy.types.Object, Optional[bpy.types.Action]]:
    """
    Load character model FBX and optional idle FBX into a fresh empty Blender scene.
    ALWAYS passes `anim_offset=0.0` on idle import and synchronizes `pb.rotation_mode`
    (`QUATERNION` vs `XYZ`) with imported Action fcurves.
    """
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=model_fbx)
    arm = next((o for o in bpy.data.objects if o.type == "ARMATURE"), None)
    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    if arm is None or not meshes:
        raise RuntimeError(f"Failed to import ARMATURE + MESH from {model_fbx}")
    mesh = max(meshes, key=lambda o: len(o.data.vertices))
    for o in list(bpy.data.objects):
        if o != arm and o != mesh:
            bpy.data.objects.remove(o, do_unlink=True)
    arm.animation_data_clear()
    _reset_armature_pose(arm)
    bpy.context.view_layer.update()

    act: Optional[bpy.types.Action] = None
    if idle_fbx:
        if not os.path.exists(idle_fbx):
            raise FileNotFoundError(f"Idle FBX not found: {idle_fbx}")
        before_objs = set(bpy.data.objects)
        before_acts = set(bpy.data.actions)
        bpy.ops.import_scene.fbx(filepath=idle_fbx, anim_offset=0.0)
        new_objs = [o for o in bpy.data.objects if o not in before_objs]
        new_acts = [a for a in bpy.data.actions if a not in before_acts]
        src_arm = next((o for o in new_objs if o.type == "ARMATURE"), None)
        if src_arm and src_arm.animation_data and src_arm.animation_data.action:
            act = src_arm.animation_data.action
        elif new_acts:
            act = new_acts[0]
        for o in new_objs:
            bpy.data.objects.remove(o, do_unlink=True)

        if act is not None:
            uses_euler = any("rotation_euler" in fc.data_path for fc in act.fcurves)
            uses_quat = any("rotation_quaternion" in fc.data_path for fc in act.fcurves)
            rot_mode = "XYZ" if (uses_euler and not uses_quat) else "QUATERNION"
            for pb in arm.pose.bones:
                pb.rotation_mode = rot_mode
            arm.animation_data_create()
            arm.animation_data.action = act
            bpy.context.view_layer.update()

    return mesh, arm, act


# ---------------------------------------------------------------------------
# 2. Rest Mesh Topology, Symmetry & Skinning Bleed Metrics
# ---------------------------------------------------------------------------


def compute_rest_metrics(mesh: bpy.types.Object, arm: bpy.types.Object) -> Dict[str, Any]:
    """Compute rest-pose topology, dimensions, T-pose arm symmetry, and semantic skinning bleed metrics."""
    me = mesh.data
    n = len(me.vertices)
    co = np.empty(n * 3, dtype=np.float64)
    me.vertices.foreach_get("co", co)
    co = co.reshape((n, 3))
    mw = np.array(mesh.matrix_world, dtype=np.float64)
    V = co @ mw[:3, :3].T + mw[:3, 3]

    bm = bmesh.new()
    bm.from_mesh(me)
    bm.verts.ensure_lookup_table()
    nm_edges = sum(1 for e in bm.edges if not e.is_manifold)
    bd_edges = sum(1 for e in bm.edges if e.is_boundary)

    # Iterative BFS for connected mesh islands (avoids Python recursion limit)
    visited = [False] * len(bm.verts)
    islands = 0
    for v in bm.verts:
        if visited[v.index]:
            continue
        islands += 1
        q = deque([v])
        visited[v.index] = True
        while q:
            cur = q.popleft()
            for e in cur.link_edges:
                nb = e.other_vert(cur)
                if not visited[nb.index]:
                    visited[nb.index] = True
                    q.append(nb)
    bm.free()

    # Vertex weight analysis
    vg_names = [vg.name for vg in mesh.vertex_groups]
    unweighted = 0
    gt4 = 0
    w_lh = np.zeros(n, dtype=np.float64)
    w_rh = np.zeros(n, dtype=np.float64)
    w_arm_sh = np.zeros(n, dtype=np.float64)
    w_l_leg = np.zeros(n, dtype=np.float64)
    w_r_leg = np.zeros(n, dtype=np.float64)

    lh_g = {i for i, nm in enumerate(vg_names) if "LeftHand" in nm}
    rh_g = {i for i, nm in enumerate(vg_names) if "RightHand" in nm}
    arm_sh_g = {i for i, nm in enumerate(vg_names) if any(k in nm for k in ("Shoulder", "Arm", "ForeArm", "Hand"))}
    l_leg_g = {i for i, nm in enumerate(vg_names) if any(k in nm for k in ("LeftUpLeg", "LeftLeg", "LeftFoot", "LeftToeBase"))}
    r_leg_g = {i for i, nm in enumerate(vg_names) if any(k in nm for k in ("RightUpLeg", "RightLeg", "RightFoot", "RightToeBase"))}

    for vi, v in enumerate(me.vertices):
        w_tot = 0.0
        nz = 0
        for g in v.groups:
            w = float(g.weight)
            if w > 1e-4:
                w_tot += w
                nz += 1
                gi = g.group
                if gi in lh_g:
                    w_lh[vi] += w
                if gi in rh_g:
                    w_rh[vi] += w
                if gi in arm_sh_g:
                    w_arm_sh[vi] += w
                if gi in l_leg_g:
                    w_l_leg[vi] += w
                if gi in r_leg_g:
                    w_r_leg[vi] += w
        if w_tot < 1e-4:
            unweighted += 1
        if nz > 4:
            gt4 += 1

    zmin = float(V[:, 2].min()) if n > 0 else 0.0
    zmax = float(V[:, 2].max()) if n > 0 else 0.0
    H_total = zmax - zmin
    H_p992 = float(np.percentile(V[:, 2], 99.2)) - zmin if n > 0 else 0.0
    torso_m = (V[:, 2] >= zmin + 0.35 * H_p992) & (V[:, 2] <= zmin + 0.72 * H_p992)
    torso_med = [
        round(float(np.median(V[torso_m, 0])), 4) if np.any(torso_m) else 0.0,
        round(float(np.median(V[torso_m, 1])), 4) if np.any(torso_m) else 0.0,
    ]

    def _bone_elev(bn: str) -> float:
        b = arm.data.bones.get(bn)
        if not b:
            return 0.0
        d = ((arm.matrix_world @ b.tail_local) - (arm.matrix_world @ b.head_local)).normalized()
        return math.degrees(math.atan2(d.z, abs(d.x)))

    la = _bone_elev("mixamorig:LeftArm")
    ra = _bone_elev("mixamorig:RightArm")
    lfa = _bone_elev("mixamorig:LeftForeArm")
    rfa = _bone_elev("mixamorig:RightForeArm")

    lh_wr = np.array(arm.matrix_world @ arm.data.bones["mixamorig:LeftHand"].head_local, dtype=np.float64)
    rh_wr = np.array(arm.matrix_world @ arm.data.bones["mixamorig:RightHand"].head_local, dtype=np.float64)
    d_lh = np.linalg.norm(V - lh_wr[None, :], axis=1)
    d_rh = np.linalg.norm(V - rh_wr[None, :], axis=1)

    lh_sel15 = w_lh > 0.15
    rh_sel15 = w_rh > 0.15
    far_L = int(np.sum(lh_sel15 & (d_lh > 0.22)))
    far_R = int(np.sum(rh_sel15 & (d_rh > 0.22)))
    max_d_L = float(d_lh[lh_sel15].max()) if np.any(lh_sel15) else 0.0
    max_d_R = float(d_rh[rh_sel15].max()) if np.any(rh_sel15) else 0.0

    drop_L = int(np.sum((w_lh > 0.05) & (V[:, 2] < float(lh_wr[2]) - 0.16)))
    drop_R = int(np.sum((w_rh > 0.05) & (V[:, 2] < float(rh_wr[2]) - 0.16)))

    head_bone_z = float((arm.matrix_world @ arm.data.bones["mixamorig:Head"].head_local).z)
    hips_bone_z = float((arm.matrix_world @ arm.data.bones["mixamorig:Hips"].head_local).z)

    head_zone = (V[:, 2] > head_bone_z + 0.02) & (np.abs(V[:, 0]) < 0.20) & (V[:, 1] < 0.14)
    head_tot = int(np.sum(head_zone))
    head_bleed = int(np.sum(head_zone & (w_arm_sh > 0.05)))

    back_zone = (V[:, 1] > 0.06) & (V[:, 2] >= 0.10) & (V[:, 2] <= hips_bone_z + 0.15)
    back_tot = int(np.sum(back_zone))
    back_single = int(np.sum(back_zone & ((w_l_leg + w_r_leg) > 0.10)))
    back_dual = int(np.sum(back_zone & (w_l_leg > 0.10) & (w_r_leg > 0.10)))

    front_zone = (V[:, 1] < -0.05) & (np.abs(V[:, 0]) < 0.15) & (V[:, 2] >= 0.10) & (V[:, 2] <= hips_bone_z)
    front_tot = int(np.sum(front_zone))
    front_dual = int(np.sum(front_zone & (w_l_leg > 0.10) & (w_r_leg > 0.10)))

    return {
        "verts": int(n),
        "tris": int(len(me.polygons)),
        "islands": int(islands),
        "non_manifold_edges": int(nm_edges),
        "boundary_edges": int(bd_edges),
        "unweighted_verts": int(unweighted),
        "gt4_bone_verts": int(gt4),
        "H_total_m": round(H_total, 4),
        "H_p992_m": round(H_p992, 4),
        "zmin_m": round(zmin, 4),
        "torso_med_xy_m": torso_med,
        "arm_elev_deg": {
            "L_arm": round(la, 2),
            "R_arm": round(ra, 2),
            "L_forearm": round(lfa, 2),
            "R_forearm": round(rfa, 2),
        },
        "arm_sym_deg": {
            "abs_LA_RA": round(abs(la - ra), 2),
            "abs_LFA_RFA": round(abs(lfa - rfa), 2),
        },
        "hand_verts": {
            "L": int(np.sum(w_lh > 0.10)),
            "R": int(np.sum(w_rh > 0.10)),
        },
        "far_hand_verts_22cm": {"L": far_L, "R": far_R},
        "hand_max_dist_m": {"L": round(max_d_L, 4), "R": round(max_d_R, 4)},
        "wrist_drop_spike_verts": {"L": drop_L, "R": drop_R},
        "head_arm_bleed": {
            "count": head_bleed,
            "total": head_tot,
            "pct": round(100.0 * head_bleed / max(1, head_tot), 2),
        },
        "back_cloak_leg_bleed": {
            "single_count": back_single,
            "dual_count": back_dual,
            "total": back_tot,
            "single_pct": round(100.0 * back_single / max(1, back_tot), 2),
            "dual_pct": round(100.0 * back_dual / max(1, back_tot), 2),
        },
        "front_tabard_dual_leg_bleed": {
            "dual_count": front_dual,
            "total": front_tot,
            "dual_pct": round(100.0 * front_dual / max(1, front_tot), 2),
        },
    }


# ---------------------------------------------------------------------------
# 3. Full 204-Frame Animation, Grounding, Deformation & Natural Motion Metrics
# ---------------------------------------------------------------------------


def _interior_angle_deg(a: Vector, b: Vector, c: Vector) -> float:
    u = (a - b)
    v = (c - b)
    if u.length < 1e-6 or v.length < 1e-6:
        return 180.0
    return math.degrees(math.acos(max(-1.0, min(1.0, u.normalized().dot(v.normalized())))))


def _max_chord_mm(pts: Sequence[Sequence[float]]) -> float:
    P = np.asarray(pts, dtype=np.float64)
    if len(P) < 2:
        return 0.0
    d = np.linalg.norm(P[:, None, :] - P[None, :, :], axis=2)
    return float(d.max()) * 1000.0


def compute_animation_metrics(
    mesh: bpy.types.Object,
    arm: bpy.types.Object,
    action: bpy.types.Action,
    deform_frames: Sequence[int] = (1, 51, 102, 153, 204),
    pose_frame: Optional[int] = None,
) -> Dict[str, Any]:
    """
    Evaluate all animation frames (with full deformed mesh sweep for exact foot Z,
    heel/toe Z, and sole slide across all 204 frames) plus multi-frame edge-stretch sweep.
    """
    scene = bpy.context.scene
    f_start = int(round(action.frame_range[0]))
    f_end = int(round(action.frame_range[1]))
    f_count = max(1, f_end - f_start + 1)
    mid_f = int(pose_frame) if pose_frame is not None else int(round(0.5 * (f_start + f_end)))
    mid_f = max(f_start, min(f_end, mid_f))

    # Capture rig-agnostic rest forward local axes before evaluating frames
    rest_R_hips = (arm.matrix_world @ arm.data.bones["mixamorig:Hips"].matrix_local).to_quaternion().to_matrix()
    rest_R_head = (arm.matrix_world @ arm.data.bones["mixamorig:Head"].matrix_local).to_quaternion().to_matrix()
    hips_fwd_local = rest_R_hips.transposed() @ Vector((0.0, -1.0, 0.0))
    head_fwd_local = rest_R_head.transposed() @ Vector((0.0, -1.0, 0.0))
    rest_arm_dir = {}
    for bn in ("mixamorig:LeftArm", "mixamorig:RightArm"):
        b = arm.data.bones[bn]
        rest_arm_dir[bn] = ((arm.matrix_world @ b.tail_local) - (arm.matrix_world @ b.head_local)).normalized()

    # Precompute rest mesh coords, edge connectivity, and foot vertex sets
    me = mesh.data
    n_v = len(me.vertices)
    co_r = np.empty(n_v * 3, dtype=np.float64)
    me.vertices.foreach_get("co", co_r)
    co_r = co_r.reshape((n_v, 3))
    mw = np.array(mesh.matrix_world, dtype=np.float64)
    V_rest = co_r @ mw[:3, :3].T + mw[:3, 3]
    rest_zmin = float(V_rest[:, 2].min()) if n_v > 0 else 0.0

    ne = len(me.edges)
    ev = np.empty(ne * 2, dtype=np.int64)
    me.edges.foreach_get("vertices", ev)
    ev = ev.reshape((ne, 2))
    rest_edge_lens = np.linalg.norm(V_rest[ev[:, 0]] - V_rest[ev[:, 1]], axis=1)
    valid_e_1e5 = rest_edge_lens > 1e-5
    valid_e_05mm = rest_edge_lens > 0.0005
    degen_lt_05mm = int(np.sum(~valid_e_05mm))

    vg_names = [vg.name for vg in mesh.vertex_groups]
    vgs = {nm: i for i, nm in enumerate(vg_names)}
    foot_verts: Dict[str, np.ndarray] = {}
    foot_sole_idx: Dict[str, np.ndarray] = {}
    for s in ("Left", "Right"):
        fi = vgs.get(f"mixamorig:{s}Foot", -1)
        ti = vgs.get(f"mixamorig:{s}ToeBase", -1)
        f_idx = []
        for vi, v in enumerate(me.vertices):
            w = 0.0
            for g in v.groups:
                if g.group == fi or g.group == ti:
                    w += g.weight
            if w > 0.35:
                f_idx.append(vi)
        arr = np.array(f_idx, dtype=np.int64)
        foot_verts[s] = arr
        if len(arr) > 0:
            sole_m = V_rest[arr, 2] <= (rest_zmin + 0.035)
            sole = arr[sole_m]
            foot_sole_idx[s] = sole if len(sole) > 0 else arr
        else:
            foot_sole_idx[s] = arr

    def _vertex_weights_dict(vi: int) -> Dict[str, float]:
        out: Dict[str, float] = {}
        for g in me.vertices[int(vi)].groups:
            if g.weight > 1e-4 and g.group < len(vg_names):
                out[vg_names[g.group]] = round(float(g.weight), 4)
        return out

    # Prepare sampled deformation frame set (clamped to [f_start, f_end])
    deform_set = sorted({max(f_start, min(f_end, int(fr))) for fr in deform_frames})

    # Per-frame accumulators
    hips_yaws: List[float] = []
    hips_xs_cm: List[float] = []
    sh_tilts: List[float] = []
    torso_leans: List[float] = []
    head_pitches: List[float] = []
    head_yaws: List[float] = []
    sp2_pitches: List[float] = []
    knee_L: List[float] = []
    knee_R: List[float] = []
    elbow_L: List[float] = []
    elbow_R: List[float] = []
    wrist_bend_L: List[float] = []
    wrist_bend_R: List[float] = []

    hips_pts3: List[Tuple[float, float, float]] = []
    rh_pts3: List[Tuple[float, float, float]] = []
    lh_pts3: List[Tuple[float, float, float]] = []

    foot_z_L: List[float] = []
    foot_z_R: List[float] = []
    heel_z_L: List[float] = []
    heel_z_R: List[float] = []
    toe_z_L: List[float] = []
    toe_z_R: List[float] = []
    bone_xy_L: List[Tuple[float, float]] = []
    bone_xy_R: List[Tuple[float, float]] = []
    sole_xy_L: List[Tuple[float, float]] = []
    sole_xy_R: List[Tuple[float, float]] = []

    # Key-frame snapshots for T-Pose pop & loop closure
    snap_f1: Dict[str, Tuple[Vector, Any]] = {}
    snap_f2: Dict[str, Tuple[Vector, Any]] = {}
    snap_fend: Dict[str, Tuple[Vector, Any]] = {}
    frame1_arm_rest_angle_deg = 0.0
    frame1_targets: Optional[Dict[str, Any]] = None
    mid_targets: Optional[Dict[str, Any]] = None

    per_frame_deform: List[Dict[str, Any]] = []
    worst_edges_global: List[Dict[str, Any]] = []
    worst_stretch_1e5 = 1.0
    worst_stretch_05mm = 1.0
    worst_frame = deform_set[0]
    worst_gt16 = worst_gt22 = worst_gt25 = worst_gt40 = worst_lt04 = 0

    for f in range(f_start, f_end + 1):
        scene.frame_set(f)
        bpy.context.view_layer.update()

        def _w_head(bn: str) -> Vector:
            return arm.matrix_world @ arm.pose.bones[bn].head

        def _w_tail(bn: str) -> Vector:
            return arm.matrix_world @ arm.pose.bones[bn].tail

        def _w_quat(bn: str):
            return (arm.matrix_world @ arm.pose.bones[bn].matrix).to_quaternion()

        hips_p = _w_head("mixamorig:Hips")
        sp2_p = _w_head("mixamorig:Spine2")
        sp2_t = _w_tail("mixamorig:Spine2")
        l_sh = _w_head("mixamorig:LeftArm")
        r_sh = _w_head("mixamorig:RightArm")
        l_el = _w_head("mixamorig:LeftForeArm")
        r_el = _w_head("mixamorig:RightForeArm")
        l_ha = _w_head("mixamorig:LeftHand")
        r_ha = _w_head("mixamorig:RightHand")
        l_ht = _w_tail("mixamorig:LeftHand")
        r_ht = _w_tail("mixamorig:RightHand")
        l_up = _w_head("mixamorig:LeftUpLeg")
        r_up = _w_head("mixamorig:RightUpLeg")
        l_kn = _w_head("mixamorig:LeftLeg")
        r_kn = _w_head("mixamorig:RightLeg")
        l_ft = _w_head("mixamorig:LeftFoot")
        r_ft = _w_head("mixamorig:RightFoot")
        l_tb = _w_head("mixamorig:LeftToeBase")
        r_tb = _w_head("mixamorig:RightToeBase")

        h_fwd = (_w_quat("mixamorig:Hips").to_matrix() @ hips_fwd_local).normalized()
        hips_yaws.append(math.degrees(math.atan2(h_fwd.x, -h_fwd.y)))
        hips_xs_cm.append(float(hips_p.x) * 100.0)
        sh_tilts.append(math.degrees(math.atan2(l_sh.z - r_sh.z, max(1e-4, l_sh.x - r_sh.x))))

        sp_v = sp2_p - hips_p
        torso_leans.append(math.degrees(math.atan2(-sp_v.y, max(1e-6, sp_v.z))))
        sp2_dir = (sp2_t - sp2_p).normalized()
        sp2_pitches.append(math.degrees(math.atan2(-sp2_dir.y, max(1e-6, sp2_dir.z))))

        hd_fwd = (_w_quat("mixamorig:Head").to_matrix() @ head_fwd_local).normalized()
        head_pitches.append(math.degrees(math.atan2(-hd_fwd.z, max(1e-6, math.hypot(hd_fwd.x, hd_fwd.y)))))
        head_yaws.append(math.degrees(math.atan2(hd_fwd.x, -hd_fwd.y)))

        knee_L.append(_interior_angle_deg(l_up, l_kn, l_ft))
        knee_R.append(_interior_angle_deg(r_up, r_kn, r_ft))
        elbow_L.append(_interior_angle_deg(l_sh, l_el, l_ha))
        elbow_R.append(_interior_angle_deg(r_sh, r_el, r_ha))

        l_fa_d = (l_ha - l_el).normalized()
        l_ha_d = (l_ht - l_ha).normalized()
        r_fa_d = (r_ha - r_el).normalized()
        r_ha_d = (r_ht - r_ha).normalized()
        wrist_bend_L.append(math.degrees(math.acos(max(-1.0, min(1.0, l_fa_d.dot(l_ha_d))))))
        wrist_bend_R.append(math.degrees(math.acos(max(-1.0, min(1.0, r_fa_d.dot(r_ha_d))))))

        hips_pts3.append((float(hips_p.x), float(hips_p.y), float(hips_p.z)))
        rh_pts3.append((float(r_ha.x), float(r_ha.y), float(r_ha.z)))
        lh_pts3.append((float(l_ha.x), float(l_ha.y), float(l_ha.z)))
        bone_xy_L.append((float(l_ft.x), float(l_ft.y)))
        bone_xy_R.append((float(r_ft.x), float(r_ft.y)))

        def _local_quat(bn: str):
            pb = arm.pose.bones[bn]
            if pb.rotation_mode == "QUATERNION":
                return pb.rotation_quaternion.normalized()
            return pb.rotation_euler.to_quaternion().normalized()

        # Snapshots for T-pose pop, all-bone loop closure, and HandTargets
        if f == f_start:
            for pb in arm.pose.bones:
                bn = pb.name
                snap_f1[bn] = (_w_head(bn), _w_quat(bn), _local_quat(bn))
            arm_rest_angs = []
            for bn in ("mixamorig:LeftArm", "mixamorig:RightArm"):
                cur_d = (_w_tail(bn) - _w_head(bn)).normalized()
                arm_rest_angs.append(math.degrees(math.acos(max(-1.0, min(1.0, cur_d.dot(rest_arm_dir[bn]))))))
            frame1_arm_rest_angle_deg = max(arm_rest_angs)
            rp, ru, rfwd = _extract_hand_unity(arm, "Right")
            lp, lu, lfwd = _extract_hand_unity(arm, "Left")
            frame1_targets = {
                "frame": f,
                "r_hand_pos": rp, "l_hand_pos": lp,
                "r_hand_up": ru, "l_hand_up": lu,
                "r_hand_fwd": rfwd, "l_hand_fwd": lfwd,
            }
        if f == min(f_end, f_start + 1):
            for bn in ("mixamorig:LeftArm", "mixamorig:RightArm", "mixamorig:LeftHand", "mixamorig:RightHand"):
                if bn in arm.pose.bones:
                    snap_f2[bn] = (_w_head(bn), _w_quat(bn))
        if f == f_end:
            for pb in arm.pose.bones:
                bn = pb.name
                snap_fend[bn] = (_w_head(bn), _w_quat(bn), _local_quat(bn))
        if f == mid_f:
            rp, ru, rfwd = _extract_hand_unity(arm, "Right")
            lp, lu, lfwd = _extract_hand_unity(arm, "Left")
            mid_targets = {
                "frame": f,
                "r_hand_pos": rp, "l_hand_pos": lp,
                "r_hand_up": ru, "l_hand_up": lu,
                "r_hand_fwd": rfwd, "l_hand_fwd": lfwd,
            }

        # Evaluate deformed mesh cleanly (zero RAM leak via ev.to_mesh_clear())
        V_def = _eval_mesh_world_np(mesh)

        for s, f_arr, s_arr, f_list, h_list, t_list, s_xy_list, ank_p, toe_p in (
            ("Left", foot_verts["Left"], foot_sole_idx["Left"], foot_z_L, heel_z_L, toe_z_L, sole_xy_L, l_ft, l_tb),
            ("Right", foot_verts["Right"], foot_sole_idx["Right"], foot_z_R, heel_z_R, toe_z_R, sole_xy_R, r_ft, r_tb),
        ):
            if len(f_arr) > 0:
                pts = V_def[f_arr]
                f_list.append(float(pts[:, 2].min()) * 1000.0)
                # Split heel/toe at the foot mesh's own Y-bbox midpoint (matching idle_core.py)
                mid_y = 0.5 * (float(pts[:, 1].min()) + float(pts[:, 1].max()))
                rear = pts[pts[:, 1] >= mid_y]
                front = pts[pts[:, 1] <= mid_y]
                h_list.append(float(rear[:, 2].min()) * 1000.0 if len(rear) > 0 else f_list[-1])
                t_list.append(float(front[:, 2].min()) * 1000.0 if len(front) > 0 else f_list[-1])
                s_xy = V_def[s_arr, :2].mean(axis=0)
                s_xy_list.append((float(s_xy[0]), float(s_xy[1])))
            else:
                f_list.append(0.0)
                h_list.append(0.0)
                t_list.append(0.0)
                s_xy_list.append((float(ank_p.x), float(ank_p.y)))

        # Edge-stretch deformation sweep on sampled frames
        if f in deform_set and ne > 0:
            def_lens = np.linalg.norm(V_def[ev[:, 0]] - V_def[ev[:, 1]], axis=1)
            ratios_1e5 = np.where(valid_e_1e5, def_lens / np.maximum(rest_edge_lens, 1e-12), 1.0)
            ratios_05mm = np.where(valid_e_05mm, def_lens / np.maximum(rest_edge_lens, 1e-12), 1.0)

            max_r_1e5 = float(ratios_1e5[valid_e_1e5].max()) if np.any(valid_e_1e5) else 1.0
            max_r_05mm = float(ratios_05mm[valid_e_05mm].max()) if np.any(valid_e_05mm) else 1.0
            gt16 = int(np.sum(valid_e_1e5 & (ratios_1e5 > 1.6)))
            gt22 = int(np.sum(valid_e_1e5 & (ratios_1e5 > 2.2)))
            gt25 = int(np.sum(valid_e_1e5 & (ratios_1e5 > 2.5)))
            gt40 = int(np.sum(valid_e_1e5 & (ratios_1e5 > 4.0)))
            lt04 = int(np.sum(valid_e_1e5 & (ratios_1e5 < 0.4)))

            per_frame_deform.append(
                {
                    "frame": f,
                    "max_edge_stretch": round(max_r_1e5, 3),
                    "max_edge_stretch_gt_0_5mm": round(max_r_05mm, 3),
                    "edges_gt_1_6x": gt16,
                    "edges_gt_2_2x": gt22,
                    "edges_gt_2_5x": gt25,
                    "edges_gt_4_0x": gt40,
                    "edges_lt_0_4x": lt04,
                }
            )
            if max_r_1e5 >= worst_stretch_1e5:
                worst_stretch_1e5 = max_r_1e5
                worst_frame = f
            worst_stretch_05mm = max(worst_stretch_05mm, max_r_05mm)
            worst_gt16 = max(worst_gt16, gt16)
            worst_gt22 = max(worst_gt22, gt22)
            worst_gt25 = max(worst_gt25, gt25)
            worst_gt40 = max(worst_gt40, gt40)
            worst_lt04 = max(worst_lt04, lt04)

            # Collect top 5 worst edges from this frame
            v_indices = np.where(valid_e_1e5)[0]
            if len(v_indices) > 0:
                k_pick = min(5, len(v_indices))
                top_local = v_indices[np.argpartition(-ratios_1e5[v_indices], k_pick - 1)[:k_pick]]
                for ei in top_local.tolist():
                    v0, v1 = int(ev[ei, 0]), int(ev[ei, 1])
                    worst_edges_global.append(
                        {
                            "frame": f,
                            "ratio": round(float(ratios_1e5[ei]), 3),
                            "rest_len_mm": round(float(rest_edge_lens[ei]) * 1000.0, 3),
                            "def_len_mm": round(float(def_lens[ei]) * 1000.0, 3),
                            "v0_idx": v0,
                            "v1_idx": v1,
                            "v0_rest_xyz": [round(float(x), 4) for x in V_rest[v0]],
                            "v1_rest_xyz": [round(float(x), 4) for x in V_rest[v1]],
                            "v0_def_xyz": [round(float(x), 4) for x in V_def[v0]],
                            "v1_def_xyz": [round(float(x), 4) for x in V_def[v1]],
                            "v0_weights": _vertex_weights_dict(v0),
                            "v1_weights": _vertex_weights_dict(v1),
                        }
                    )

    worst_edges_global.sort(key=lambda d: d["ratio"], reverse=True)
    top5_worst = worst_edges_global[:5]

    # T-Pose pop & loop closure checks
    arm_jump_1_2 = 0.0
    hand_jump_1_2_mm = 0.0
    for bn in ("mixamorig:LeftArm", "mixamorig:RightArm"):
        if bn in snap_f1 and bn in snap_f2:
            arm_jump_1_2 = max(arm_jump_1_2, math.degrees(snap_f1[bn][1].rotation_difference(snap_f2[bn][1]).angle))
    for bn in ("mixamorig:LeftHand", "mixamorig:RightHand"):
        if bn in snap_f1 and bn in snap_f2:
            hand_jump_1_2_mm = max(hand_jump_1_2_mm, (snap_f1[bn][0] - snap_f2[bn][0]).length * 1000.0)

    tpose_pop = (frame1_arm_rest_angle_deg < 2.0 and arm_jump_1_2 > 15.0) or (
        arm_jump_1_2 > 25.0 and hand_jump_1_2_mm > 80.0
    )

    loop_pos_mm = 0.0
    loop_rot_deg = 0.0
    loop_min_signed_qdot = 1.0
    loop_bones_checked = 0
    for bn, (p1, wq1, lq1) in snap_f1.items():
        if bn in snap_fend:
            pend, wq_end, lq_end = snap_fend[bn]
            loop_bones_checked += 1
            loop_pos_mm = max(loop_pos_mm, (p1 - pend).length * 1000.0)
            loop_rot_deg = max(loop_rot_deg, math.degrees(wq1.rotation_difference(wq_end).angle))
            loop_min_signed_qdot = min(loop_min_signed_qdot, float(lq1.dot(lq_end)), float(wq1.dot(wq_end)))

    rot_mode_str = arm.pose.bones[0].rotation_mode if len(arm.pose.bones) > 0 else "QUATERNION"

    # Grounding & slide summaries
    slide_bone_L = _max_chord_mm(bone_xy_L)
    slide_bone_R = _max_chord_mm(bone_xy_R)
    slide_sole_L = _max_chord_mm(sole_xy_L)
    slide_sole_R = _max_chord_mm(sole_xy_R)

    hips_yaw_mean = float(np.mean(hips_yaws))
    hips_x_mean = float(np.mean(hips_xs_cm))
    sh_tilt_max = float(np.max(np.abs(sh_tilts)))
    torso_mean = float(np.mean(torso_leans))
    torso_min = float(np.min(torso_leans))
    torso_max = float(np.max(torso_leans))
    head_pitch_mean = float(np.mean(head_pitches))
    head_pitch_max = float(np.max(head_pitches))

    # Natural motion p2p amplitudes
    hips_p2p = _max_chord_mm(hips_pts3)
    sp2_p2p = float(np.max(sp2_pitches) - np.min(sp2_pitches))
    head_yaw_p2p = float(np.max(head_yaws) - np.min(head_yaws))
    rh_p2p = _max_chord_mm(rh_pts3)
    lh_p2p = _max_chord_mm(lh_pts3)

    fz_L_mean, fz_R_mean = float(np.mean(foot_z_L)), float(np.mean(foot_z_R))
    hz_L_mean, hz_R_mean = float(np.mean(heel_z_L)), float(np.mean(heel_z_R))
    tz_L_mean, tz_R_mean = float(np.mean(toe_z_L)), float(np.mean(toe_z_R))
    checks = {
        "no_tpose_pop": not tpose_pop,
        "loop_closed": (loop_pos_mm <= 0.5) and (loop_rot_deg <= 0.5) and (loop_min_signed_qdot > 0.999),
        "front_hips_yaw": abs(hips_yaw_mean) <= 2.5,
        "front_hips_x": abs(hips_x_mean) <= 1.5,
        "shoulder_level": sh_tilt_max <= 3.5,
        "upright_torso": (-3.5 <= torso_mean <= 1.5),
        "no_chin_down": head_pitch_mean <= 0.0,
        "foot_grounded": (-1.0 <= fz_L_mean <= 2.0) and (-1.0 <= fz_R_mean <= 2.0),
        "sole_flat": (
            (-1.5 <= hz_L_mean <= 5.0)
            and (-1.5 <= hz_R_mean <= 5.0)
            and (-1.5 <= tz_L_mean <= 5.0)
            and (-1.5 <= tz_R_mean <= 5.0)
        ),
        "foot_no_slide": max(slide_bone_L, slide_bone_R, slide_sole_L, slide_sole_R) <= 0.5,
        "edge_stretch_clean": (worst_stretch_05mm < 2.5) and (worst_gt40 == 0),
        "natural_motion_present": (
            (sp2_p2p >= 0.5) or (max(rh_p2p, lh_p2p) >= 8.0) or (head_yaw_p2p >= 2.0)
        ) and (not tpose_pop),
    }

    return {
        "animation_clip": {
            "action_name": action.name,
            "rotation_mode": rot_mode_str,
            "frame_start": f_start,
            "frame_end": f_end,
            "frame_count": f_count,
            "tpose_pop": bool(tpose_pop),
            "frame1_arm_rest_angle_deg": round(frame1_arm_rest_angle_deg, 2),
            "frame1_to_2_arm_jump_deg": round(arm_jump_1_2, 2),
            "frame1_to_2_hand_jump_mm": round(hand_jump_1_2_mm, 2),
            "loop_closure_pos_mm": round(loop_pos_mm, 3),
            "loop_closure_rot_deg": round(loop_rot_deg, 3),
            "loop_closure_min_signed_qdot": round(loop_min_signed_qdot, 6),
            "loop_closure_bones_checked": loop_bones_checked,
        },
        "alignment_204f": {
            "hips_yaw_mean_deg": round(hips_yaw_mean, 2),
            "hips_yaw_max_abs_deg": round(float(np.max(np.abs(hips_yaws))), 2),
            "hips_x_mean_cm": round(hips_x_mean, 2),
            "hips_x_max_abs_cm": round(float(np.max(np.abs(hips_xs_cm))), 2),
            "shoulder_tilt_max_deg": round(sh_tilt_max, 2),
            "torso_fwd_lean_mean_deg": round(torso_mean, 2),
            "torso_fwd_lean_min_deg": round(torso_min, 2),
            "torso_fwd_lean_max_deg": round(torso_max, 2),
            "head_pitch_mean_deg": round(head_pitch_mean, 2),
            "head_pitch_max_deg": round(head_pitch_max, 2),
            "knee_angles_deg": {
                "L_min": round(float(np.min(knee_L)), 1),
                "L_max": round(float(np.max(knee_L)), 1),
                "R_min": round(float(np.min(knee_R)), 1),
                "R_max": round(float(np.max(knee_R)), 1),
            },
            "elbow_angles_deg": {
                "L_min": round(float(np.min(elbow_L)), 1),
                "L_max": round(float(np.max(elbow_L)), 1),
                "R_min": round(float(np.min(elbow_R)), 1),
                "R_max": round(float(np.max(elbow_R)), 1),
            },
            "wrist_bend_max_deg": {
                "L": round(float(np.max(wrist_bend_L)), 1),
                "R": round(float(np.max(wrist_bend_R)), 1),
            },
        },
        "grounding_204f": {
            "foot_z_mm": {
                "L_min": round(float(np.min(foot_z_L)), 2),
                "L_max": round(float(np.max(foot_z_L)), 2),
                "L_mean": round(fz_L_mean, 2),
                "R_min": round(float(np.min(foot_z_R)), 2),
                "R_max": round(float(np.max(foot_z_R)), 2),
                "R_mean": round(fz_R_mean, 2),
            },
            "heel_z_mm": {
                "L_min": round(float(np.min(heel_z_L)), 2),
                "L_max": round(float(np.max(heel_z_L)), 2),
                "L_mean": round(float(np.mean(heel_z_L)), 2),
                "R_min": round(float(np.min(heel_z_R)), 2),
                "R_max": round(float(np.max(heel_z_R)), 2),
                "R_mean": round(float(np.mean(heel_z_R)), 2),
            },
            "toe_z_mm": {
                "L_min": round(float(np.min(toe_z_L)), 2),
                "L_max": round(float(np.max(toe_z_L)), 2),
                "L_mean": round(float(np.mean(toe_z_L)), 2),
                "R_min": round(float(np.min(toe_z_R)), 2),
                "R_max": round(float(np.max(toe_z_R)), 2),
                "R_mean": round(float(np.mean(toe_z_R)), 2),
            },
            "foot_slide_bone_mm": {"L": round(slide_bone_L, 3), "R": round(slide_bone_R, 3)},
            "foot_slide_mesh_sole_mm": {"L": round(slide_sole_L, 3), "R": round(slide_sole_R, 3)},
        },
        "deformation_sweep": {
            "sampled_frames": deform_set,
            "max_edge_stretch": round(worst_stretch_1e5, 3),
            "max_edge_stretch_gt_0_5mm": round(worst_stretch_05mm, 3),
            "degenerate_edges_lt_0_5mm": degen_lt_05mm,
            "worst_frame": worst_frame,
            "edges_gt_1_6x": worst_gt16,
            "edges_gt_2_2x": worst_gt22,
            "edges_gt_2_5x": worst_gt25,
            "edges_gt_4_0x": worst_gt40,
            "edges_lt_0_4x": worst_lt04,
            "per_frame": per_frame_deform,
            "top5_worst_edges": top5_worst,
        },
        "natural_motion_204f": {
            "hips_p2p_mm": round(hips_p2p, 2),
            "spine2_pitch_p2p_deg": round(sp2_p2p, 2),
            "head_yaw_p2p_deg": round(head_yaw_p2p, 2),
            "r_hand_p2p_mm": round(rh_p2p, 2),
            "l_hand_p2p_mm": round(lh_p2p, 2),
        },
        "unity_hand_targets_frame1": frame1_targets,
        "unity_hand_targets_mid": mid_targets,
        "gates": {
            "all_pass": all(checks.values()),
            "checks": checks,
        },
    }


# ---------------------------------------------------------------------------
# 4. Cycles CPU Studio Setup, 6-View Contact Sheet & 5-Frame Motion Strip
# ---------------------------------------------------------------------------


def _bind_pbr_textures(mesh: bpy.types.Object, textures_dir: Optional[str], class_stem: Optional[str]) -> None:
    if not mesh.data.materials:
        mesh.data.materials.append(bpy.data.materials.new(name=f"Mat_{class_stem or 'Character'}"))
    mat = mesh.data.materials[0]
    if mat is None:
        mat = bpy.data.materials.new(name=f"Mat_{class_stem or 'Character'}")
        mesh.data.materials[0] = mat
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()

    out_n = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.inputs["Roughness"].default_value = 0.52
    if "Metallic" in bsdf.inputs:
        bsdf.inputs["Metallic"].default_value = 0.15
    nt.links.new(bsdf.outputs["BSDF"], out_n.inputs["Surface"])

    if not textures_dir or not class_stem:
        return

    alb_p = os.path.join(textures_dir, f"{class_stem}_albedo.png")
    if os.path.exists(alb_p):
        tex = nt.nodes.new("ShaderNodeTexImage")
        tex.image = bpy.data.images.load(alb_p, check_existing=True)
        nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])

    emi_p = os.path.join(textures_dir, f"{class_stem}_emissive.png")
    if os.path.exists(emi_p) and "Emission Color" in bsdf.inputs:
        tex_e = nt.nodes.new("ShaderNodeTexImage")
        tex_e.image = bpy.data.images.load(emi_p, check_existing=True)
        nt.links.new(tex_e.outputs["Color"], bsdf.inputs["Emission Color"])
        if "Emission Strength" in bsdf.inputs:
            bsdf.inputs["Emission Strength"].default_value = 1.6

    nrm_p = os.path.join(textures_dir, f"{class_stem}_normal.png")
    if os.path.exists(nrm_p):
        tex_n = nt.nodes.new("ShaderNodeTexImage")
        tex_n.image = bpy.data.images.load(nrm_p, check_existing=True)
        tex_n.image.colorspace_settings.name = "Non-Color"
        nmap = nt.nodes.new("ShaderNodeNormalMap")
        nmap.inputs["Strength"].default_value = 0.7
        nt.links.new(tex_n.outputs["Color"], nmap.inputs["Color"])
        nt.links.new(nmap.outputs["Normal"], bsdf.inputs["Normal"])


def _setup_cycles_studio(scene: bpy.types.Scene, samples: int, res: Tuple[int, int]) -> Tuple[bpy.types.Object, bpy.types.Object, List[bpy.types.Object]]:
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = int(samples)
    scene.cycles.use_adaptive_sampling = True
    scene.cycles.adaptive_threshold = 0.05
    scene.cycles.use_denoising = False
    scene.cycles.max_bounces = 2
    scene.cycles.diffuse_bounces = 1
    scene.cycles.glossy_bounces = 1
    scene.cycles.transmission_bounces = 0
    scene.cycles.volume_bounces = 0
    scene.cycles.transparent_max_bounces = 2
    scene.render.threads_mode = "AUTO"
    scene.render.resolution_x = int(res[0])
    scene.render.resolution_y = int(res[1])
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = "PNG"
    scene.view_settings.view_transform = "Standard"

    # Dark navy studio world
    world = bpy.data.worlds.get("_DiagStudioWorld") or bpy.data.worlds.new("_DiagStudioWorld")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs["Color"].default_value = (0.08, 0.10, 0.14, 1.0)
        bg.inputs["Strength"].default_value = 0.85

    created: List[bpy.types.Object] = []

    # 3-point uniform studio sun lights
    for nm, loc, rot_deg, energy in (
        ("_DiagKeySun", (2.2, -3.2, 3.6), (50, 12, 24), 3.0),
        ("_DiagFillSun", (-2.6, -2.5, 2.3), (44, -18, -36), 1.6),
        ("_DiagRimSun", (0.0, 3.6, 2.9), (-48, 0, 180), 2.2),
    ):
        bpy.ops.object.light_add(
            type="SUN",
            location=loc,
            rotation=tuple(math.radians(a) for a in rot_deg),
        )
        lo = bpy.context.active_object
        lo.name = nm
        lo.data.energy = energy
        created.append(lo)

    # Visible Z=0 ground disc (top face at exact Z = 0.000 m)
    bpy.ops.mesh.primitive_cylinder_add(vertices=64, radius=0.72, depth=0.004, location=(0.0, 0.0, -0.002))
    disc = bpy.context.active_object
    disc.name = "_DiagGroundDisc"
    dmat = bpy.data.materials.new(name="_DiagGroundMat")
    dmat.use_nodes = True
    bsdf = dmat.node_tree.nodes.get("Principled BSDF")
    if bsdf:
        bsdf.inputs["Base Color"].default_value = (0.14, 0.17, 0.22, 1.0)
        bsdf.inputs["Roughness"].default_value = 0.82
    disc.data.materials.append(dmat)
    created.append(disc)

    # Tracked studio camera
    bpy.ops.object.empty_add(type="PLAIN_AXES", location=(0.0, 0.0, 0.92))
    target = bpy.context.active_object
    target.name = "_DiagCamTarget"
    created.append(target)

    bpy.ops.object.camera_add(location=(0.0, -3.15, 0.96))
    cam = bpy.context.active_object
    cam.name = "_DiagCam"
    cam.data.lens = 52.0
    scene.camera = cam
    tr = cam.constraints.new(type="TRACK_TO")
    tr.target = target
    tr.track_axis = "TRACK_NEGATIVE_Z"
    tr.up_axis = "UP_Y"
    created.append(cam)

    return cam, target, created


def _project_line_px(
    scene: bpy.types.Scene,
    cam: bpy.types.Object,
    p0: Tuple[float, float, float],
    p1: Tuple[float, float, float],
    w: int,
    h: int,
) -> Optional[Tuple[Tuple[float, float], Tuple[float, float]]]:
    c0 = world_to_camera_view(scene, cam, Vector(p0))
    c1 = world_to_camera_view(scene, cam, Vector(p1))
    if c0.z <= 0.0 or c1.z <= 0.0:
        return None
    return ((c0.x * w, (1.0 - c0.y) * h), (c1.x * w, (1.0 - c1.y) * h))


def _project_pt_px(
    scene: bpy.types.Scene,
    cam: bpy.types.Object,
    pt: Tuple[float, float, float],
    w: int,
    h: int,
) -> Optional[Tuple[float, float]]:
    c = world_to_camera_view(scene, cam, Vector(pt))
    if c.z <= 0.0:
        return None
    return (c.x * w, (1.0 - c.y) * h)


def render_six_view_sheet(
    mesh: bpy.types.Object,
    arm: bpy.types.Object,
    out_png: str,
    textures_dir: Optional[str] = None,
    class_stem: Optional[str] = None,
    mode: str = "idle",
    frame: int = 102,
    samples: int = 12,
    res: Tuple[int, int] = (400, 560),
    metrics_summary: Optional[str] = None,
) -> str:
    """Render 3x2 Cycles CPU contact sheet (Front, Side-R, Back, Side-L, Head, Hands/Cloth) with HUD & plumb lines."""
    from PIL import Image, ImageDraw

    scene = bpy.context.scene
    _bind_pbr_textures(mesh, textures_dir, class_stem)

    saved_action = arm.animation_data.action if arm.animation_data else None
    try:
        if mode == "rest":
            if arm.animation_data:
                arm.animation_data.action = None
            _reset_armature_pose(arm)
            bpy.context.view_layer.update()
        else:
            if saved_action is not None:
                f0, f1 = int(round(saved_action.frame_range[0])), int(round(saved_action.frame_range[1]))
                scene.frame_set(max(f0, min(f1, int(frame))))
                bpy.context.view_layer.update()

        cam, target, created = _setup_cycles_studio(scene, samples=samples, res=res)
        try:
            head_p = arm.matrix_world @ arm.pose.bones["mixamorig:Head"].head
            head_t = arm.matrix_world @ arm.pose.bones["mixamorig:Head"].tail
            lh_p = arm.matrix_world @ arm.pose.bones["mixamorig:LeftHand"].head
            rh_p = arm.matrix_world @ arm.pose.bones["mixamorig:RightHand"].head
            head_z = max(1.48, min(1.85, 0.5 * (float(head_p.z) + float(head_t.z)) + 0.05))
            mid_hand_z = 1.05 if mode == "rest" else max(0.72, min(1.15, 0.5 * (float(lh_p.z) + float(rh_p.z))))

            hands_cam = (0.0, -2.05, 1.05) if mode == "rest" else (0.0, -1.55, mid_hand_z)
            hands_tgt = (0.0, 0.0, 1.02) if mode == "rest" else (0.0, 0.0, mid_hand_z)
            hands_lens = 48.0 if mode == "rest" else 62.0

            views = [
                ("FRONT 0°", (0.0, -3.15, 0.96), (0.0, 0.0, 0.92), 52.0, "front"),
                ("SIDE-R +90°", (-3.15, 0.0, 0.96), (0.0, 0.0, 0.92), 52.0, "side"),
                ("BACK 180°", (0.0, +3.15, 0.96), (0.0, 0.0, 0.92), 52.0, "front"),
                ("SIDE-L -90°", (+3.15, 0.0, 0.96), (0.0, 0.0, 0.92), 52.0, "side"),
                ("HEAD & UPPER CLOSE-UP", (0.0, -1.35, head_z), (0.0, 0.0, head_z - 0.02), 66.0, "head"),
                ("HANDS & CLOTH CLOSE-UP", hands_cam, hands_tgt, hands_lens, "hands"),
            ]

            w, h = int(res[0]), int(res[1])
            panels: List[Image.Image] = []
            with tempfile.TemporaryDirectory() as td:
                for idx, (label, cpos, tpos, lens, ov_kind) in enumerate(views):
                    cam.location = cpos
                    target.location = tpos
                    cam.data.lens = lens
                    bpy.context.view_layer.update()

                    p_png = os.path.join(td, f"panel_{idx}.png")
                    scene.render.filepath = p_png
                    bpy.ops.render.render(write_still=True)

                    im = Image.open(p_png).convert("RGB")
                    draw = ImageDraw.Draw(im)

                    # Draw projected X=0 / Y=0 / Z=0 alignment overlays
                    if ov_kind == "front":
                        pl = _project_line_px(scene, cam, (0.0, 0.0, 0.0), (0.0, 0.0, 2.0), w, h)
                        fl = _project_line_px(scene, cam, (-0.65, 0.0, 0.0), (0.65, 0.0, 0.0), w, h)
                        if pl:
                            draw.line([pl[0], pl[1]], fill=(60, 210, 235), width=1)
                        if fl:
                            draw.line([fl[0], fl[1]], fill=(245, 190, 65), width=1)
                    elif ov_kind == "side":
                        pl = _project_line_px(scene, cam, (0.0, 0.0, 0.0), (0.0, 0.0, 2.0), w, h)
                        fl = _project_line_px(scene, cam, (0.0, -0.65, 0.0), (0.0, 0.65, 0.0), w, h)
                        if pl:
                            draw.line([pl[0], pl[1]], fill=(60, 210, 235), width=1)
                        if fl:
                            draw.line([fl[0], fl[1]], fill=(245, 190, 65), width=1)
                    elif ov_kind == "head":
                        pl = _project_line_px(scene, cam, (0.0, 0.0, head_z - 0.35), (0.0, 0.0, head_z + 0.35), w, h)
                        if pl:
                            draw.line([pl[0], pl[1]], fill=(60, 210, 235), width=1)
                        for b_pt, col in ((head_p, (255, 220, 90)), (arm.matrix_world @ arm.pose.bones["mixamorig:Neck"].head, (100, 230, 160))):
                            pp = _project_pt_px(scene, cam, tuple(b_pt), w, h)
                            if pp:
                                draw.ellipse([pp[0] - 3, pp[1] - 3, pp[0] + 3, pp[1] + 3], outline=col, width=1)
                    elif ov_kind == "hands":
                        pl = _project_line_px(scene, cam, (0.0, 0.0, max(0.0, mid_hand_z - 0.55)), (0.0, 0.0, mid_hand_z + 0.55), w, h)
                        if pl:
                            draw.line([pl[0], pl[1]], fill=(60, 210, 235), width=1)
                        for b_pt, col in ((lh_p, (110, 230, 140)), (rh_p, (250, 140, 110))):
                            pp = _project_pt_px(scene, cam, tuple(b_pt), w, h)
                            if pp:
                                draw.ellipse([pp[0] - 4, pp[1] - 4, pp[0] + 4, pp[1] + 4], outline=col, width=1)

                    draw.rectangle([0, 0, w, 24], fill=(10, 14, 24))
                    draw.text((8, 6), label, fill=(245, 225, 140))
                    panels.append(im)

            hdr_h = 32
            ftr_h = 32 if metrics_summary else 0
            sheet = Image.new("RGB", (w * 3, hdr_h + h * 2 + ftr_h), color=(8, 11, 18))
            sdraw = ImageDraw.Draw(sheet)
            title = f"{class_stem or mesh.name}  |  MODE: {'REST T-POSE' if mode == 'rest' else f'IDLE FRAME {frame}'}"
            sdraw.text((12, 9), title, fill=(140, 230, 255))
            for i, im in enumerate(panels):
                col = i % 3
                row = i // 3
                sheet.paste(im, (col * w, hdr_h + row * h))
            if metrics_summary:
                sdraw.rectangle([0, hdr_h + h * 2, w * 3, hdr_h + h * 2 + ftr_h], fill=(12, 16, 26))
                sdraw.text((12, hdr_h + h * 2 + 9), metrics_summary[:180], fill=(215, 225, 240))

            os.makedirs(os.path.dirname(os.path.abspath(out_png)), exist_ok=True)
            sheet.save(out_png)
            print(f"  [RENDER 6-VIEW OK] {out_png}")
        finally:
            for o in created:
                if o.name in bpy.data.objects:
                    bpy.data.objects.remove(o, do_unlink=True)
    finally:
        if saved_action is not None:
            if not arm.animation_data:
                arm.animation_data_create()
            arm.animation_data.action = saved_action
            bpy.context.view_layer.update()

    return out_png


def render_motion_strip(
    mesh: bpy.types.Object,
    arm: bpy.types.Object,
    out_png: str,
    frames: Sequence[int] = (1, 51, 102, 153, 204),
    textures_dir: Optional[str] = None,
    class_stem: Optional[str] = None,
    samples: int = 8,
    res: Tuple[int, int] = (300, 440),
) -> str:
    """Render horizontal multi-frame FRONT motion strip showing smooth natural motion & zero Frame-1 T-Pose pop."""
    from PIL import Image, ImageDraw

    scene = bpy.context.scene
    _bind_pbr_textures(mesh, textures_dir, class_stem)
    cam, target, created = _setup_cycles_studio(scene, samples=samples, res=res)
    w, h = int(res[0]), int(res[1])

    try:
        cam.location = (0.0, -3.15, 0.96)
        target.location = (0.0, 0.0, 0.92)
        cam.data.lens = 52.0

        panels: List[Image.Image] = []
        with tempfile.TemporaryDirectory() as td:
            for idx, fr in enumerate(frames):
                scene.frame_set(int(fr))
                bpy.context.view_layer.update()
                p_png = os.path.join(td, f"strip_{idx}.png")
                scene.render.filepath = p_png
                bpy.ops.render.render(write_still=True)

                im = Image.open(p_png).convert("RGB")
                draw = ImageDraw.Draw(im)
                pl = _project_line_px(scene, cam, (0.0, 0.0, 0.0), (0.0, 0.0, 2.0), w, h)
                fl = _project_line_px(scene, cam, (-0.65, 0.0, 0.0), (0.65, 0.0, 0.0), w, h)
                if pl:
                    draw.line([pl[0], pl[1]], fill=(60, 210, 235), width=1)
                if fl:
                    draw.line([fl[0], fl[1]], fill=(245, 190, 65), width=1)
                t_sec = max(0.0, (int(fr) - 1) / 30.0)
                draw.rectangle([0, 0, w, 24], fill=(10, 14, 24))
                draw.text((8, 6), f"F{int(fr)}  ({t_sec:.2f}s)", fill=(245, 225, 140))
                panels.append(im)

        hdr_h = 28
        strip = Image.new("RGB", (w * len(panels), hdr_h + h), color=(8, 11, 18))
        sdraw = ImageDraw.Draw(strip)
        sdraw.text((10, 7), f"{class_stem or mesh.name}  |  FRONT MOTION STRIP ({','.join(str(x) for x in frames)})", fill=(140, 230, 255))
        for i, im in enumerate(panels):
            strip.paste(im, (i * w, hdr_h))

        os.makedirs(os.path.dirname(os.path.abspath(out_png)), exist_ok=True)
        strip.save(out_png)
        print(f"  [RENDER STRIP OK] {out_png}")
    finally:
        for o in created:
            if o.name in bpy.data.objects:
                bpy.data.objects.remove(o, do_unlink=True)

    return out_png


# ---------------------------------------------------------------------------
# 5. Unified Runner & Headless CLI
# ---------------------------------------------------------------------------


def run_diagnostics(
    model_fbx: str,
    idle_fbx: Optional[str] = None,
    class_id: Optional[str] = None,
    textures_dir: Optional[str] = UNITY_CLASSES_TEX_DIR,
    metrics_out: Optional[str] = None,
    render_out: Optional[str] = None,
    render_rest_out: Optional[str] = None,
    strip_out: Optional[str] = None,
    deform_frames: Sequence[int] = (1, 51, 102, 153, 204),
    pose_frame: int = 102,
    samples: int = 12,
    res: Tuple[int, int] = (400, 560),
) -> Dict[str, Any]:
    model_stem = os.path.splitext(os.path.basename(model_fbx))[0]
    if not class_id:
        entry = resolve_class_entry(model_stem)
        class_id = entry[1] if entry else model_stem.lower()

    mesh, arm, act = load_character_and_idle(model_fbx, idle_fbx)
    rest_m = compute_rest_metrics(mesh, arm)

    report: Dict[str, Any] = {
        "schema_version": "1.0",
        "meta": {
            "class_id": class_id,
            "model_stem": model_stem,
            "model_fbx": os.path.abspath(model_fbx),
            "idle_fbx": os.path.abspath(idle_fbx) if idle_fbx else None,
            "blender_version": bpy.app.version_string.split()[0],
            "armature_scale": [round(float(c), 6) for c in arm.scale],
            "bone_count": int(len(arm.data.bones)),
            "conventions": {
                "world_front": "-Y",
                "world_left": "+X",
                "world_up": "+Z",
                "hips_yaw_deg": "+ left / - right from -Y",
                "torso_fwd_lean_deg": "+ forward slouch / - backward arch (Spine2.head - Hips.head)",
                "head_pitch_deg": "+ chin down / - chin proud",
                "unity_from_blender": "(-x, z, -y)",
            },
        },
        "rest_mesh": rest_m,
    }

    summary_line = (
        f"verts={rest_m['verts']} tris={rest_m['tris']} nm={rest_m['non_manifold_edges']} "
        f"handFar={rest_m['far_hand_verts_22cm']} dropSpike={rest_m['wrist_drop_spike_verts']} "
        f"headBleed={rest_m['head_arm_bleed']['count']}"
    )

    if act is not None:
        anim_m = compute_animation_metrics(mesh, arm, act, deform_frames=deform_frames, pose_frame=pose_frame)
        report.update(anim_m)
        ac = anim_m["animation_clip"]
        al = anim_m["alignment_204f"]
        gr = anim_m["grounding_204f"]
        df = anim_m["deformation_sweep"]
        summary_line = (
            f"pop={ac['tpose_pop']} loop={ac['loop_closure_pos_mm']}mm "
            f"yaw={al['hips_yaw_mean_deg']}d x={al['hips_x_mean_cm']}cm "
            f"lean={al['torso_fwd_lean_mean_deg']}d headP={al['head_pitch_mean_deg']}d "
            f"fZ=[{gr['foot_z_mm']['L_mean']},{gr['foot_z_mm']['R_mean']}]mm "
            f"slide=[{gr['foot_slide_mesh_sole_mm']['L']},{gr['foot_slide_mesh_sole_mm']['R']}]mm "
            f"stretch={df['max_edge_stretch_gt_0_5mm']}x(all:{df['max_edge_stretch']}x)"
        )

    if metrics_out:
        os.makedirs(os.path.dirname(os.path.abspath(metrics_out)), exist_ok=True)
        with open(metrics_out, "w", encoding="utf-8") as wf:
            json.dump(report, wf, indent=2, ensure_ascii=False)
        print(f"  [METRICS JSON OK] {metrics_out}")

    if render_rest_out:
        render_six_view_sheet(
            mesh,
            arm,
            out_png=render_rest_out,
            textures_dir=textures_dir,
            class_stem=model_stem,
            mode="rest",
            samples=samples,
            res=res,
            metrics_summary=summary_line,
        )

    if render_out and act is not None:
        render_six_view_sheet(
            mesh,
            arm,
            out_png=render_out,
            textures_dir=textures_dir,
            class_stem=model_stem,
            mode="idle",
            frame=pose_frame,
            samples=samples,
            res=res,
            metrics_summary=summary_line,
        )

    if strip_out and act is not None:
        render_motion_strip(
            mesh,
            arm,
            out_png=strip_out,
            frames=deform_frames,
            textures_dir=textures_dir,
            class_stem=model_stem,
            samples=max(6, min(samples, 8)),
            res=(300, 440),
        )

    return report


def _parse_res(s: str) -> Tuple[int, int]:
    parts = s.lower().split("x")
    if len(parts) != 2:
        raise ValueError(f"Invalid --res '{s}', expected WxH (e.g. 400x560)")
    return (int(parts[0]), int(parts[1]))


def main(argv: Optional[List[str]] = None) -> int:
    if argv is None:
        argv = sys.argv[sys.argv.index("--") + 1 :] if "--" in sys.argv else []

    parser = argparse.ArgumentParser(description="PlanetExplorer Headless Blender Character Diagnostics & Cycles Renderer")
    parser.add_argument("--model-fbx", required=True, type=str, help="Path to Class_XX_*.fbx")
    parser.add_argument("--idle-fbx", default=None, type=str, help="Path to Idle_Authored_<id>.fbx")
    parser.add_argument("--class-id", default=None, type=str, help="Optional class_id label")
    parser.add_argument("--textures-dir", default=UNITY_CLASSES_TEX_DIR, type=str, help="Textures directory for albedo/emissive/normal")
    parser.add_argument("--metrics-out", default=None, type=str, help="Output path for quantitative JSON metrics")
    parser.add_argument("--render-out", default=None, type=str, help="Output path for 6-view Idle pose PNG contact sheet")
    parser.add_argument("--render-rest-out", default=None, type=str, help="Output path for 6-view Rest T-Pose PNG contact sheet")
    parser.add_argument("--strip-out", default=None, type=str, help="Output path for 5-frame Front motion strip PNG")
    parser.add_argument("--deform-frames", default="1,51,102,153,204", type=str, help="Comma-separated frames for deform sweep & strip")
    parser.add_argument("--pose-frame", default=102, type=int, help="Frame to render for 6-view Idle contact sheet")
    parser.add_argument("--samples", default=12, type=int, help="Cycles CPU samples for 6-view renders")
    parser.add_argument("--res", default="400x560", type=str, help="Per-panel resolution WxH (default: 400x560)")
    args = parser.parse_args(argv)

    deform_frames = [int(x.strip()) for x in args.deform_frames.split(",") if x.strip()]
    res = _parse_res(args.res)

    run_diagnostics(
        model_fbx=args.model_fbx,
        idle_fbx=args.idle_fbx,
        class_id=args.class_id,
        textures_dir=args.textures_dir,
        metrics_out=args.metrics_out,
        render_out=args.render_out,
        render_rest_out=args.render_rest_out,
        strip_out=args.strip_out,
        deform_frames=deform_frames,
        pose_frame=args.pose_frame,
        samples=args.samples,
        res=res,
    )
    return 0


__all__ = [
    "load_character_and_idle",
    "compute_rest_metrics",
    "compute_animation_metrics",
    "render_six_view_sheet",
    "render_motion_strip",
    "run_diagnostics",
]


if __name__ == "__main__":
    raise SystemExit(main())
