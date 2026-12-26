#!/usr/bin/env python3
"""
Planet Discover — Group A2 AAA Monster Animation Authoring Script
Authors:
  - All 11 Idle_Authored_<id>.fbx (skeleton-only, 30 fps, exact loop, grounded feet, 6-20 moving bones >3 deg)
    including Idle_Authored_monster_besta_crosta.fbx (without touching Models/KharDun/monster_besta_crosta.fbx!)
  - All 10 Pack-2 model FBXs (Attack, Skill, Hit, Death upgraded; Idle f0 and Walk curves preserved verbatim;
    mesh names, vertex counts, and embedded weapons martillo para sp / vara preserved verbatim!)

Run ALWAYS as:
  env -u PYTHONPATH -u PYTHONHOME /usr/bin/blender --background --python BlenderSource/Scripts/author_monster_anims_group_a2_aaa.py
"""

from __future__ import annotations

import json
import math
import os
import re
import sys
from pathlib import Path
from typing import Any, Callable, Dict, List, Optional, Tuple

import bpy
from mathutils import Euler, Matrix, Quaternion, Vector

REPO = Path("/home/antigravity/maykecorrea/PlanetExplorer")
MODELS_DIR = REPO / "Game/Assets/Resources/Models/Monsters"
KHARDUN_DIR = REPO / "Game/Assets/Resources/Models/KharDun"
ANIMS_DIR = REPO / "Game/Assets/Resources/Animations/Monsters"
BASELINE_INSPECT_PATH = Path("/tmp/a2_inspect.json")
ORIG_GUIDS_PATH = Path("/tmp/a2_orig_guids.json")
OUT_REPORT_PATH = Path("/tmp/anim_audit_a2.json")

PACK2_IDS = [
    "monster_anu_titan",
    "monster_iron_general",
    "monster_obsidian_hound",
    "monster_photon_scorpion",
    "monster_rift_reaper",
    "monster_shadow_inquisitor",
    "monster_shroom_warden",
    "monster_slag_hound",
    "monster_venom_stalker",
    "monster_void_beetle",
]
ALL_IDLE_IDS = PACK2_IDS + ["monster_besta_crosta"]

EMBEDDED_WEAPONS = {
    "monster_iron_general": "martillo para sp",
    "monster_rift_reaper": "vara",
}


# ---------------------------------------------------------------------------
# Math & Easing Helpers
# ---------------------------------------------------------------------------

def clamp01(t: float) -> float:
    return 0.0 if t < 0.0 else (1.0 if t > 1.0 else t)


def smoothstep(t: float) -> float:
    t = clamp01(t)
    return t * t * (3.0 - 2.0 * t)


def ease_out_cubic(t: float) -> float:
    t = clamp01(t)
    u = 1.0 - t
    return 1.0 - u * u * u


def ease_in_cubic(t: float) -> float:
    t = clamp01(t)
    return t * t * t


def ease_out_back(t: float, s: float = 1.4) -> float:
    t = clamp01(t) - 1.0
    return 1.0 + t * t * ((s + 1.0) * t + s)


def piecewise_key(u: float, keys: List[Tuple[float, float]]) -> float:
    """Smoothstep interpolation across (u, value) keyframes."""
    if u <= keys[0][0]:
        return keys[0][1]
    if u >= keys[-1][0]:
        return keys[-1][1]
    for i in range(len(keys) - 1):
        u0, v0 = keys[i]
        u1, v1 = keys[i + 1]
        if u0 <= u <= u1:
            dt = u1 - u0
            a = smoothstep((u - u0) / dt) if dt > 1e-9 else 1.0
            return v0 + (v1 - v0) * a
    return keys[-1][1]


def deg_euler_to_mat3(rx: float, ry: float, rz: float) -> Matrix:
    """World-space delta rotation matrix from degrees (pitch X, roll Y, yaw Z)."""
    return Euler((math.radians(rx), math.radians(ry), math.radians(rz)), "XYZ").to_matrix()


def add_vec3(dst: Dict[str, List[float]], bone: str, rx: float = 0.0, ry: float = 0.0, rz: float = 0.0) -> None:
    if bone not in dst:
        dst[bone] = [rx, ry, rz]
    else:
        dst[bone][0] += rx
        dst[bone][1] += ry
        dst[bone][2] += rz


def scale_rot_map(rot_map: Dict[str, List[float]], factor: float) -> Dict[str, List[float]]:
    return {k: [v[0] * factor, v[1] * factor, v[2] * factor] for k, v in rot_map.items()}


def hsin(u: float, k: int = 1, amp: float = 1.0) -> float:
    """Zero at u=0 and u=1, C-inf periodic loop harmonic."""
    return amp * math.sin(2.0 * math.pi * k * u)


def hcos0(u: float, k: int = 1, amp: float = 1.0) -> float:
    """0.5*(1 - cos(2*pi*k*u)): zero and zero-slope at u=0 and u=1, peaks at 1.0."""
    return amp * 0.5 * (1.0 - math.cos(2.0 * math.pi * k * u))


def hwave(u: float, k: int = 1, phase: float = 0.0) -> float:
    """Zero at u=0 and u=1 phase-shifted periodic wave (sin(2*pi*k*u + phase) - sin(phase))."""
    return math.sin(2.0 * math.pi * k * u + phase) - math.sin(phase)


# ---------------------------------------------------------------------------
# Armature Base Pose & World-Space Delta Application
# ---------------------------------------------------------------------------

def topo_bones(arm: bpy.types.Object) -> List[str]:
    ordered: List[str] = []
    visited = set()

    def visit(b: bpy.types.Bone) -> None:
        if b.name in visited:
            return
        if b.parent is not None:
            visit(b.parent)
        visited.add(b.name)
        ordered.append(b.name)

    for b in arm.data.bones:
        visit(b)
    return ordered


def capture_base_pose(arm: bpy.types.Object, meshes: List[bpy.types.Object]) -> Dict[str, Any]:
    """Captures exact current pose (must be Idle frame 0!) and mesh bounding stats."""
    bpy.context.view_layer.update()
    mw = arm.matrix_world.copy()
    mw3 = mw.to_3x3().normalized()
    order = topo_bones(arm)
    roots = [b.name for b in arm.data.bones if b.parent is None]
    bones_base = {}
    for bn in order:
        pb = arm.pose.bones[bn]
        pb.rotation_mode = "QUATERNION"
        q = pb.rotation_quaternion.copy()
        l = pb.location.copy()
        s = pb.scale.copy()
        mat_w = mw @ pb.matrix
        bones_base[bn] = {
            "loc": l,
            "quat": q,
            "scale": s,
            "head_w": mat_w.translation.copy(),
            "rot_w": mat_w.to_3x3().normalized(),
            "mat_local": pb.bone.matrix_local.copy(),
            "parent": pb.parent.name if pb.parent else None,
        }
    dg = bpy.context.evaluated_depsgraph_get()
    pts, min_z, max_z = eval_world_verts(meshes, dg)
    base_h = max(1e-5, max_z - min_z)
    xs = [p.x for p in pts]
    ys = [p.y for p in pts]
    center_w = Vector(((min(xs) + max(xs)) * 0.5, (min(ys) + max(ys)) * 0.5, min_z + base_h * 0.35))
    return {
        "order": order,
        "roots": roots,
        "bones": bones_base,
        "mw": mw,
        "mw3": mw3,
        "mw_inv": mw.inverted(),
        "mw3_inv": mw3.inverted(),
        "base_verts": pts,
        "base_min_z": min_z,
        "base_max_z": max_z,
        "base_h": base_h,
        "center_w": center_w,
        "root_scale_avg": (abs(mw.to_scale().x) + abs(mw.to_scale().y) + abs(mw.to_scale().z)) / 3.0,
        "arm_loc": arm.location.copy(),
        "arm_rot": arm.rotation_euler.copy(),
        "arm_rot_mode": arm.rotation_mode,
        "arm_scale": arm.scale.copy(),
    }


def eval_world_verts(meshes: List[bpy.types.Object], depsgraph: bpy.types.Depsgraph) -> Tuple[List[Vector], float, float]:
    pts: List[Vector] = []
    min_z = 1e9
    max_z = -1e9
    for o in meshes:
        eo = o.evaluated_get(depsgraph)
        me = eo.to_mesh()
        mw = eo.matrix_world
        for v in me.vertices:
            p = mw @ v.co
            pts.append(p)
            if p.z < min_z:
                min_z = p.z
            if p.z > max_z:
                max_z = p.z
        eo.to_mesh_clear()
    return pts, min_z, max_z


def eval_min_z_only(meshes: List[bpy.types.Object], depsgraph: bpy.types.Depsgraph, step: int = 3) -> float:
    min_z = 1e9
    for o in meshes:
        eo = o.evaluated_get(depsgraph)
        me = eo.to_mesh()
        mw = eo.matrix_world
        verts = me.vertices
        for i in range(0, len(verts), step):
            z = (mw @ verts[i].co).z
            if z < min_z:
                min_z = z
        eo.to_mesh_clear()
    return min_z


def apply_pose(
    arm: bpy.types.Object,
    base: Dict[str, Any],
    bone_rot_deg: Dict[str, List[float]],
    body_rot_deg: Tuple[float, float, float] = (0.0, 0.0, 0.0),
    body_loc_w: Tuple[float, float, float] = (0.0, 0.0, 0.0),
    body_pivot_w: Optional[Vector] = None,
    bone_loc_w: Optional[Dict[str, Tuple[float, float, float]]] = None,
) -> None:
    """
    Applies additive world-space rotations & optional rigid-body transform around body_pivot_w
    to ALL sibling root bones (keeping multi-root Esqueleto rigs 100% cohesive!).
    """
    if body_pivot_w is None:
        body_pivot_w = base["center_w"]

    brx, bry, brz = body_rot_deg
    has_body_rot = abs(brx) > 1e-6 or abs(bry) > 1e-6 or abs(brz) > 1e-6
    R_body_w = deg_euler_to_mat3(brx, bry, brz) if has_body_rot else Matrix.Identity(3)
    T_body_w = Vector(body_loc_w)

    mw3 = base["mw3"]
    mw3_inv = base["mw3_inv"]
    mw_inv = base["mw_inv"]
    scale_inv = 1.0 / max(1e-6, base["root_scale_avg"])

    # Compute world-space rotation matrix for each bone strictly in base orientation
    # Local joint delta q_delta is right-multiplied onto base_quat so parent motion cascades cleanly!
    for bn in base["order"]:
        pb = arm.pose.bones[bn]
        pb.rotation_mode = "QUATERNION"
        bb = base["bones"][bn]
        base_q: Quaternion = bb["quat"]
        base_l: Vector = bb["loc"]
        base_s: Vector = bb["scale"]
        base_rot_w: Matrix = bb["rot_w"]

        rx, ry, rz = bone_rot_deg.get(bn, (0.0, 0.0, 0.0))
        has_rot = abs(rx) > 1e-6 or abs(ry) > 1e-6 or abs(rz) > 1e-6
        R_joint_w = deg_euler_to_mat3(rx, ry, rz) if has_rot else Matrix.Identity(3)

        if bb["parent"] is None:
            # Root bone: combine cohesive body rotation (around body_pivot_w) + optional per-bone joint rot
            if has_body_rot or T_body_w.length_squared > 1e-12:
                # New head position in world space after rotating around pivot + translating
                rel_w = bb["head_w"] - body_pivot_w
                new_head_w = body_pivot_w + (R_body_w @ rel_w) + T_body_w
                extra_l_w = new_head_w - bb["head_w"]
                if bone_loc_w and bn in bone_loc_w:
                    extra_l_w = extra_l_w + Vector(bone_loc_w[bn])
                # Convert world translation delta to root bone's local rest axis
                ml_inv = bb["mat_local"].to_3x3().inverted()
                delta_l_arm = mw3_inv @ extra_l_w * scale_inv
                pb.location = base_l + (ml_inv @ delta_l_arm)
                R_tot_w = R_body_w @ R_joint_w
            else:
                if bone_loc_w and bn in bone_loc_w:
                    extra_l_w = Vector(bone_loc_w[bn])
                    ml_inv = bb["mat_local"].to_3x3().inverted()
                    pb.location = base_l + (ml_inv @ (mw3_inv @ extra_l_w * scale_inv))
                else:
                    pb.location = base_l.copy()
                R_tot_w = R_joint_w

            if has_body_rot or has_rot:
                R_loc = base_rot_w.inverted() @ R_tot_w @ base_rot_w
                q_delta = R_loc.to_quaternion()
                pb.rotation_quaternion = (base_q @ q_delta).normalized()
            else:
                pb.rotation_quaternion = base_q.copy()
        else:
            if bone_loc_w and bn in bone_loc_w:
                # Parent world rotation may differ from rest; approximate using rest local frame
                extra_l_w = Vector(bone_loc_w[bn])
                ml_inv = bb["mat_local"].to_3x3().inverted()
                pb.location = base_l + (ml_inv @ (mw3_inv @ extra_l_w * scale_inv))
            else:
                pb.location = base_l.copy()
            if has_rot:
                R_loc = base_rot_w.inverted() @ R_joint_w @ base_rot_w
                q_delta = R_loc.to_quaternion()
                pb.rotation_quaternion = (base_q @ q_delta).normalized()
            else:
                pb.rotation_quaternion = base_q.copy()

        pb.scale = base_s.copy()


def bake_action(
    arm: bpy.types.Object,
    base: Dict[str, Any],
    meshes: Optional[List[bpy.types.Object]],
    action_name: str,
    frame_end: int,
    eval_fn: Callable[[float], Tuple[Dict[str, List[float]], Tuple[float, float, float], Tuple[float, float, float], Optional[Vector], Optional[Dict[str, Tuple[float, float, float]]]]],
    ground_clamp_mode: str = "none",
    lock_exact_loop: bool = False,
    preserve_obj_xform: bool = False,
) -> bpy.types.Action:
    """
    Creates an Action keyed on every integer frame [1 .. frame_end].
    ground_clamp_mode:
      - "none": no root Z clamp
      - "floor_min": never let mesh min_z drop below base_min_z (raises roots if sinking)
      - "floor_pin": shift roots vertically so mesh min_z == base_min_z on frames flagged (used for Death floor settle!)
    """
    act = bpy.data.actions.new(name=action_name)
    act.use_fake_user = True
    arm.animation_data.action = act

    if preserve_obj_xform:
        arm.location = base["arm_loc"].copy()
        arm.rotation_mode = base["arm_rot_mode"]
        arm.rotation_euler = base["arm_rot"].copy()
        arm.scale = base["arm_scale"].copy()

    # Keep quaternion continuity across frames
    prev_q: Dict[str, Quaternion] = {}
    root_bones = base["roots"]
    base_min_z = base["base_min_z"]
    base_h = base["base_h"]

    # Record per-frame data first so exact loop closure can lock frame_end to frame_1 verbatim
    f0_pose: Dict[str, Tuple[Vector, Quaternion, Vector]] = {}

    for frame in range(1, frame_end + 1):
        u = (frame - 1) / float(max(1, frame_end - 1))
        if preserve_obj_xform:
            arm.location = base["arm_loc"].copy()
            arm.rotation_euler = base["arm_rot"].copy()
            arm.scale = base["arm_scale"].copy()
        if lock_exact_loop and frame == frame_end:
            for bn in base["order"]:
                pb = arm.pose.bones[bn]
                l0, q0, s0 = f0_pose[bn]
                pb.location = l0.copy()
                pb.rotation_quaternion = q0.copy()
                pb.scale = s0.copy()
        else:
            bone_rot, body_rot, body_loc, pivot_w, bone_loc_w = eval_fn(u)
            apply_pose(arm, base, bone_rot, body_rot, body_loc, pivot_w, bone_loc_w)

            if meshes and ground_clamp_mode in ("floor_min", "floor_pin"):
                bpy.context.view_layer.update()
                dg = bpy.context.evaluated_depsgraph_get()
                cur_min_z = eval_min_z_only(meshes, dg, step=4)
                dz = base_min_z - cur_min_z
                apply_shift = False
                if ground_clamp_mode == "floor_min" and dz > 0.0:
                    apply_shift = True
                elif ground_clamp_mode == "floor_pin":
                    # Blend gently into full pin as death progresses (keeps recoil lift, pins corpse flush!)
                    pin_w = smoothstep((u - 0.30) / 0.28)
                    if dz > 0.0:
                        # Always prevent going underground
                        apply_shift = True
                    elif pin_w > 0.01:
                        dz = dz * pin_w
                        apply_shift = True
                if apply_shift and abs(dz) > 1e-5:
                    bl = (body_loc[0], body_loc[1], body_loc[2] + dz)
                    apply_pose(arm, base, bone_rot, body_rot, bl, pivot_w, bone_loc_w)

            # Guarantee quaternion sign continuity with previous frame
            for bn in base["order"]:
                pb = arm.pose.bones[bn]
                q = pb.rotation_quaternion.copy()
                if bn in prev_q and prev_q[bn].dot(q) < 0.0:
                    q.negate()
                    pb.rotation_quaternion = q
                prev_q[bn] = q.copy()

            if frame == 1:
                for bn in base["order"]:
                    pb = arm.pose.bones[bn]
                    f0_pose[bn] = (pb.location.copy(), pb.rotation_quaternion.copy(), pb.scale.copy())

        if preserve_obj_xform:
            arm.keyframe_insert(data_path="location", frame=frame)
            arm.keyframe_insert(data_path="rotation_euler", frame=frame)
            arm.keyframe_insert(data_path="scale", frame=frame)

        # Keyframe all pose bones cleanly
        for bn in base["order"]:
            pb = arm.pose.bones[bn]
            pb.keyframe_insert(data_path="rotation_quaternion", frame=frame)
            if bn in root_bones or (bn in base["order"]):
                pb.keyframe_insert(data_path="location", frame=frame)
            if preserve_obj_xform:
                pb.keyframe_insert(data_path="scale", frame=frame)

    # Set linear interpolation so baked 1-frame samples match frame-by-frame evaluation accurately
    for fc in act.fcurves:
        for kp in fc.keyframe_points:
            kp.interpolation = "LINEAR"
    act.update_tag()
    return act


def measure_action_on_meshes(
    arm: bpy.types.Object,
    act: bpy.types.Action,
    base_verts: List[Vector],
    base_min_z: float,
    base_h: float,
    meshes: List[bpy.types.Object],
    samples: int = 24,
) -> Dict[str, Any]:
    """Simulates MonsterAuthoredIdleTests.cs across 24 samples + counts moving bones (>3 deg)."""
    arm.animation_data.action = act
    f0, f1 = int(round(act.frame_range[0])), int(round(act.frame_range[1]))
    bpy.context.scene.frame_set(f0)
    dg = bpy.context.evaluated_depsgraph_get()
    v0, _, _ = eval_world_verts(meshes, dg)
    q0 = {pb.name: (pb.rotation_quaternion.copy() if pb.rotation_mode == "QUATERNION" else pb.rotation_euler.to_quaternion()) for pb in arm.pose.bones}
    l0 = {pb.name: pb.location.copy() for pb in arm.pose.bones}
    max_rot = {pb.name: 0.0 for pb in arm.pose.bones}

    step_v = 7
    dev = sum((v0[k] - base_verts[k]).length for k in range(0, len(base_verts), step_v)) / max(1, len(range(0, len(base_verts), step_v)))
    lo = 1e9
    hi = -1e9
    hmin = 1e9
    hmax = 0.0
    amp = 0.0
    loop = 0.0

    for i in range(samples + 1):
        fr = f0 + (f1 - f0) * i / samples
        bpy.context.scene.frame_set(int(fr), subframe=fr - int(fr))
        dg = bpy.context.evaluated_depsgraph_get()
        vi, mn, mx = eval_world_verts(meshes, dg)
        h = mx - mn
        lo = min(lo, mn - base_min_z)
        hi = max(hi, mn - base_min_z)
        hmin = min(hmin, h)
        hmax = max(hmax, h)
        for k in range(0, len(vi), step_v):
            d = (vi[k] - v0[k]).length
            if d > amp:
                amp = d
        for pb in arm.pose.bones:
            q = pb.rotation_quaternion if pb.rotation_mode == "QUATERNION" else pb.rotation_euler.to_quaternion()
            ang = math.degrees(q0[pb.name].rotation_difference(q).angle)
            if ang > max_rot[pb.name]:
                max_rot[pb.name] = ang
        if i == samples:
            for k in range(0, len(vi), step_v):
                loop = max(loop, (vi[k] - v0[k]).length)

    bpy.context.scene.frame_set(f1)
    lr = max((math.degrees(q0[pb.name].rotation_difference(pb.rotation_quaternion if pb.rotation_mode == "QUATERNION" else pb.rotation_euler.to_quaternion()).angle) for pb in arm.pose.bones), default=0.0)
    ll = max(((pb.location - l0[pb.name]).length for pb in arm.pose.bones), default=0.0)
    mb3 = sorted([(round(a, 1), b) for b, a in max_rot.items() if a > 3.0], reverse=True)
    return {
        "len": f1 - f0,
        "f0": f0,
        "f1": f1,
        "baseH": round(base_h, 4),
        "dev_pct": round(dev / base_h * 100.0, 4),
        "lo_pct": round(lo / base_h * 100.0, 4),
        "hi_pct": round(hi / base_h * 100.0, 4),
        "hmax_pct": round((hmax / base_h - 1.0) * 100.0, 4),
        "hmin_pct": round((hmin / base_h - 1.0) * 100.0, 4),
        "loop_pct": round(loop / base_h * 100.0, 5),
        "amp_pct": round(amp / base_h * 100.0, 4),
        "lr_deg": round(lr, 4),
        "ll": round(ll, 5),
        "mb_3": len(mb3),
        "top_rot": mb3[:12],
        "pass_idle": (
            (dev / base_h) < 0.03
            and abs(hmax / base_h - 1.0) < 0.05
            and max(abs(lo), abs(hi)) < 0.01 * base_h
            and (loop / base_h) < 0.002
            and 0.002 < (amp / base_h) < 0.10
            and len(mb3) >= 6
        ),
    }


# ---------------------------------------------------------------------------
# Species-Specific Choreography Specs (Idle, Attack, Skill, Hit, Death)
# ---------------------------------------------------------------------------
# Convention (Blender world space, verified for all 11 monsters!):
#   Creature faces -Y  (+Z up, +X = creature LEFT)
#   pitch_X > 0  -> bow / look DOWN / slam FORWARD
#   pitch_X < 0  -> arch / look UP / rear BACK
#   roll_Y  > 0  -> lean LEFT (+X)
#   yaw_Z   > 0  -> turn LEFT (nose swings toward +X)

SPECS: Dict[str, Dict[str, Any]] = {
    "monster_anu_titan": {
        "kind": "biped_titan",
        "idle_frames": 241,  # 8.0s @ 30fps
        "attack_frames": 31,
        "skill_frames": 39,
        "hit_frames": 19,
        "death_frames": 47,
        "pelvis": ["Bone"],
        "chest": ["Bone.001"],
        "neck": ["Bone.024", "Bone.025"],
        "head": ["Bone.026", "Bone.027"],
        "arm_L": ["Bone.002", "Bone.003", "Bone.004"],
        "fingers_L": ["Bone.005", "Bone.006", "Bone.007"],
        "arm_R": ["Bone.028", "Bone.029", "Bone.030", "Bone.031"],
        "fingers_R": ["Bone.032", "Bone.033", "Bone.034"],
        "tail": ["Bone.014", "Bone.015"],
        "leg_L": ["Bone.018", "Bone.019", "Bone.020"],
        "leg_R": ["Bone.043", "Bone.044", "Bone.045"],
        "hip_L": ["Bone.016", "Bone.017"],
        "hip_R": ["Bone.041", "Bone.042"],
        "death_style": "titan_forward_kneel",
    },
    "monster_iron_general": {
        "kind": "biped_hammer",
        "idle_frames": 229,  # 7.6s @ 30fps
        "attack_frames": 31,
        "skill_frames": 39,
        "hit_frames": 19,
        "death_frames": 47,
        "pelvis": ["Bone"],
        "chest": ["Bone.002", "Bone.003"],
        "belly": ["Bone.001"],
        "head": ["Bone.004"],
        "arm_L": ["Bone.012", "Bone.013", "Bone.014", "Bone.015", "Bone.016"],
        "fingers_L": ["Bone.017", "Bone.018", "Bone.019", "Bone.021"],
        "arm_R": ["Bone.033", "Bone.034", "Bone.035", "Bone.036", "Bone.037"],
        "fingers_R": ["Bone.038", "Bone.039", "Bone.040", "Bone.042"],
        "tail": ["Bone.023", "Bone.024", "Bone.025"],
        "leg_L": ["Bone.006", "Bone.007", "Bone.008"],
        "leg_R": ["Bone.027", "Bone.028", "Bone.029"],
        "hip_L": ["Bone.005"],
        "hip_R": ["Bone.026"],
        "death_style": "titan_side_collapse",
    },
    "monster_obsidian_hound": {
        "kind": "biped_hound",
        "idle_frames": 169,  # 5.6s @ 30fps
        "attack_frames": 27,
        "skill_frames": 37,
        "hit_frames": 17,
        "death_frames": 43,
        "pelvis": ["Bone"],
        "chest": ["Bone.001"],
        "neck": ["Bone.002", "Bone.003"],
        "head": ["Bone.004", "Bone.005"],
        "jaw": ["Bone.006", "Bone.007"],
        "arm_L": ["Bone.013", "Bone.014", "Bone.015"],
        "fingers_L": ["Bone.016", "Bone.018", "Bone.021"],
        "arm_R": ["Bone.024", "Bone.025", "Bone.026"],
        "fingers_R": ["Bone.027", "Bone.029", "Bone.032"],
        "leg_L": ["Bone.009", "Bone.010", "Bone.011"],
        "leg_R": ["Bone.035", "Bone.036", "Bone.037"],
        "hip_L": [],
        "hip_R": [],
        "death_style": "brute_side_fall",
    },
    "monster_photon_scorpion": {
        "kind": "scorpion",
        "idle_frames": 181,  # 6.0s @ 30fps
        "attack_frames": 27,
        "skill_frames": 37,
        "hit_frames": 17,
        "death_frames": 41,
        "pelvis": ["Root"],
        "chest": ["Thorax"],
        "head": ["Head"],
        "arm_L": ["Pincer1.L", "Pincer2.L"],
        "arm_R": ["Pincer1.R", "Pincer2.R"],
        "tail": ["Tail1", "Tail2", "Tail3", "Tail4", "Stinger"],
        "legs": ["LegsFront.L", "LegsBack.L", "LegsFront.R", "LegsBack.R"],
        "death_style": "scorpion_curl",
    },
    "monster_rift_reaper": {
        "kind": "biped_reaper",
        "idle_frames": 217,  # 7.2s @ 30fps
        "attack_frames": 29,
        "skill_frames": 39,
        "hit_frames": 19,
        "death_frames": 45,
        "pelvis": ["Bone"],
        "chest": ["Bone.001"],
        "neck": ["Bone.013", "Bone.014"],
        "head": ["Bone.015", "Bone.016"],
        "jaw": ["Bone.017", "Bone.018"],
        "horns": ["Bone.019", "Bone.020", "Bone.062", "Bone.063"],
        "arm_L": ["Bone.002", "Bone.003"],
        "fingers_L": ["Bone.004", "Bone.005", "Bone.006"],
        "arm_R": ["Bone.038", "Bone.039", "Bone.040"],
        "fingers_R": ["Bone.041", "Bone.042", "Bone.043"],
        "tail": ["Bone.023", "Bone.024", "Bone.025", "Bone.026", "Bone.027", "Bone.028", "Bone.029"],
        "leg_L": ["Bone.031", "Bone.032", "Bone.033"],
        "leg_R": ["Bone.053", "Bone.054", "Bone.055"],
        "hip_L": ["Bone.030"],
        "hip_R": ["Bone.052"],
        "death_style": "reaper_back_drop",
    },
    "monster_shadow_inquisitor": {
        "kind": "arachnid",
        "idle_frames": 205,  # 6.8s @ 30fps
        "attack_frames": 29,
        "skill_frames": 37,
        "hit_frames": 17,
        "death_frames": 43,
        "pelvis": ["Bone"],
        "neck": ["Bone.001"],
        "head": ["Bone.002"],
        "mandibles_L": ["Bone.003", "Bone.004"],
        "mandibles_R": ["Bone.051", "Bone.052"],
        "arm_L": ["Bone.005", "Bone.006", "Bone.007"],
        "arm_R": ["Bone.048", "Bone.049", "Bone.050"],
        "tail": ["Bone.008", "Bone.009", "Bone.010", "Bone.011"],
        "legs_all": ["Bone.013", "Bone.014", "Bone.015", "Bone.040", "Bone.041", "Bone.042", "Bone.022", "Bone.023", "Bone.024", "Bone.031", "Bone.032", "Bone.033"],
        "death_style": "arachnid_curl",
    },
    "monster_shroom_warden": {
        "kind": "shroom",
        "idle_frames": 217,  # 7.2s @ 30fps
        "attack_frames": 29,
        "skill_frames": 37,
        "hit_frames": 17,
        "death_frames": 41,
        "pelvis": ["Pelvis"],
        "spine": ["Spine"],
        "chest": ["Chest"],
        "head": ["CapHead"],
        "arm_L": ["UpperArm.L", "Forearm.L"],
        "arm_R": ["UpperArm.R", "Forearm.R"],
        "coat": ["Coat.L", "Coat.R"],
        "leg_L": ["Thigh.L", "Shin.L"],
        "leg_R": ["Thigh.R", "Shin.R"],
        "death_style": "shroom_topple",
    },
    "monster_slag_hound": {
        "kind": "quad_hound",
        "idle_frames": 157,  # 5.2s @ 30fps
        "attack_frames": 27,
        "skill_frames": 35,
        "hit_frames": 17,
        "death_frames": 41,
        "head_root": ["Bone"],
        "head": ["Bone.001"],
        "jaw": ["Bone.002"],
        "spine": ["Bone.003", "Bone.004"],
        "tail": ["Bone.005", "Bone.006", "Bone.007"],
        "leg_L": ["Bone.010", "Bone.011", "Bone.012", "Bone.013"],
        "leg_R": ["Bone.016", "Bone.017", "Bone.018", "Bone.019"],
        "death_style": "quad_side_fall",
    },
    "monster_venom_stalker": {
        "kind": "stalker",
        "idle_frames": 169,  # 5.6s @ 30fps
        "attack_frames": 27,
        "skill_frames": 37,
        "hit_frames": 17,
        "death_frames": 43,
        "pelvis": ["Bone"],
        "chest": ["Bone.001"],
        "neck": ["Bone.002"],
        "head": ["Bone.003"],
        "crest": ["Bone.020", "Bone.021"],
        "mandibles": ["Bone.022", "Bone.028"],
        "arm_L": ["Bone.015", "Bone.016", "Bone.017"],
        "blades_L": ["Bone.018", "Bone.019"],
        "arm_R": ["Bone.023", "Bone.024", "Bone.025"],
        "blades_R": ["Bone.026", "Bone.027"],
        "tail": ["Bone.009", "Bone.010", "Bone.011", "Bone.012", "Bone.033"],
        "leg_L": ["Bone.006", "Bone.007", "Bone.008"],
        "leg_R": ["Bone.029", "Bone.030", "Bone.031"],
        "death_style": "stalker_crumple",
    },
    "monster_void_beetle": {
        "kind": "void_beetle",
        "idle_frames": 181,  # 6.0s @ 30fps
        "attack_frames": 29,
        "skill_frames": 37,
        "hit_frames": 17,
        "death_frames": 45,
        "abdomen": ["Bone", "Bone.001", "Bone.002", "Bone.003"],
        "thorax": ["Bone.004", "Bone.005", "Bone.006", "Bone.007"],
        "neck": ["Bone.008", "Bone.009", "Bone.010", "Bone.011", "Bone.012"],
        "head": ["Bone.013", "Bone.014"],
        "arm_top_L": ["Bone.015", "Bone.016", "Bone.017"],
        "arm_top_R": ["Bone.038", "Bone.039", "Bone.040"],
        "arm_mid_L": ["Bone.019", "Bone.020"],
        "arm_mid_R": ["Bone.042", "Bone.043"],
        "arm_low_L": ["Bone.022", "Bone.023", "Bone.024"],
        "arm_low_R": ["Bone.045", "Bone.046", "Bone.047"],
        "legs_all": ["Bone.030", "Bone.031", "Bone.053", "Bone.054", "Bone.026", "Bone.027", "Bone.049", "Bone.050", "Bone.034", "Bone.035", "Bone.057", "Bone.058"],
        "death_style": "beetle_roll",
    },
    "monster_besta_crosta": {
        "kind": "besta_crosta",
        "idle_frames": 181,  # 6.0s @ 30fps
        "pelvis": ["Pelvis"],
        "spine": ["Spine1"],
        "chest": ["Chest"],
        "neck": ["Neck"],
        "head": ["Head"],
        "jaw": ["Jaw"],
        "tail": ["Tail1", "Tail2", "Tail3", "Tail4", "Tail5"],
    },
}


# ---------------------------------------------------------------------------
# Idle Evaluators (ALL keep feet solidly grounded + exact f(0)=f(1)=0 loops!)
# ---------------------------------------------------------------------------

def make_idle_eval(mid: str, spec: Dict[str, Any], base_h: float):
    kind = spec["kind"]

    def ev(u: float):
        r: Dict[str, List[float]] = {}
        body_rot = (0.0, 0.0, 0.0)
        body_loc = (0.0, 0.0, 0.0)
        b = hsin(u, 1)  # primary breath
        b2 = hsin(u, 2)  # secondary harmonic
        sw = hsin(u, 1)
        scan = 0.72 * hsin(u, 1) + 0.32 * hsin(u, 2)
        chest_sw = hcos0(u, 1)  # 0 -> 1 -> 0 smooth swell

        if kind in ("biped_titan", "biped_hammer"):
            if kind == "biped_hammer":
                # Keep proximal clavicles gentle so long hammer arms don't whip past 7.5%H;
                # drive torso, belly, head, forearms, hands, fingers, and tail solidly >3.5 deg!
                for bn in spec["chest"]:
                    add_vec3(r, bn, rx=-3.6 * chest_sw + 1.2 * b2, ry=1.8 * sw, rz=2.8 * b)
                for bn in spec.get("belly", []):
                    add_vec3(r, bn, rx=4.2 * chest_sw, ry=-1.6 * sw)
                for bn in spec["head"]:
                    add_vec3(r, bn, rx=3.8 * b2 + 2.2 * chest_sw, ry=3.0 * hsin(u, 1), rz=5.2 * scan)
                # Proximal arms subtle (1.5-2 deg), distal forearms/hands/fingers expressive (4-6 deg)!
                for idx, bn in enumerate(spec["arm_L"]):
                    if idx < 2:
                        add_vec3(r, bn, rx=1.4 * b, ry=-1.2 * chest_sw)
                    else:
                        add_vec3(r, bn, rx=(4.2 if idx % 2 == 0 else -3.8) * b, ry=-3.2 * chest_sw)
                for idx, bn in enumerate(spec["arm_R"]):
                    if idx < 2:
                        add_vec3(r, bn, rx=-1.4 * b, ry=1.2 * chest_sw)
                    else:
                        add_vec3(r, bn, rx=(-4.2 if idx % 2 == 0 else 3.8) * b, ry=3.2 * chest_sw)
                for bn in spec.get("fingers_L", []) + spec.get("fingers_R", []):
                    add_vec3(r, bn, rx=5.5 * chest_sw)
                for idx, bn in enumerate(spec.get("tail", [])):
                    sgn = 1.0 if idx % 2 == 0 else -0.85
                    add_vec3(r, bn, rx=2.6 * hsin(u, 2), rz=sgn * 4.8 * hsin(u, 1))
            else:
                # Heavy imposing titan breathing, calm predatory head scan, arm sway, tail wave
                for bn in spec["chest"]:
                    add_vec3(r, bn, rx=-3.2 * chest_sw + 1.0 * b2, ry=1.8 * sw, rz=2.2 * b)
                for idx, bn in enumerate(spec.get("neck", [])):
                    sgn = 1.0 if idx % 2 == 0 else -1.0
                    add_vec3(r, bn, rx=sgn * 3.6 * chest_sw, rz=3.4 * hwave(u, 1, 0.35 * (idx + 1)))
                for idx, bn in enumerate(spec["head"]):
                    add_vec3(r, bn, rx=2.6 * b2 + 1.8 * chest_sw, ry=2.6 * hwave(u, 1, 0.6), rz=4.5 * scan)
                for idx, bn in enumerate(spec["arm_L"]):
                    sgn = 1.0 if idx % 2 == 0 else -0.85
                    add_vec3(r, bn, rx=sgn * 3.8 * hwave(u, 1, 0.25 * idx), ry=-sgn * 3.6 * chest_sw)
                for idx, bn in enumerate(spec["arm_R"]):
                    sgn = 1.0 if idx % 2 == 0 else -0.85
                    add_vec3(r, bn, rx=-sgn * 3.8 * hwave(u, 1, 0.25 * idx + 0.3), ry=sgn * 3.6 * chest_sw)
                for bn in spec.get("fingers_L", []) + spec.get("fingers_R", []):
                    add_vec3(r, bn, rx=4.8 * chest_sw)
                for idx, bn in enumerate(spec.get("tail", [])):
                    sgn = 1.0 if idx % 2 == 0 else -0.8
                    add_vec3(r, bn, rx=2.4 * hwave(u, 1, 0.4 * idx), rz=sgn * 5.2 * hwave(u, 1, 0.5 * idx))

        elif kind == "biped_hound":
            # Keep upper arms subtle so long claws don't spike tip amp, boost chest/neck/head/jaw/forearms/claws!
            for bn in spec["chest"]:
                add_vec3(r, bn, rx=3.8 * chest_sw, ry=2.0 * sw, rz=3.4 * b)
            for idx, bn in enumerate(spec["neck"]):
                sgn = 1.0 if idx % 2 == 0 else -0.9
                add_vec3(r, bn, rx=-sgn * 4.0 * chest_sw, rz=4.2 * hsin(u, 1))
            for bn in spec["head"]:
                add_vec3(r, bn, rx=3.6 * b2, ry=2.8 * hsin(u, 1), rz=4.5 * scan)
            for bn in spec["jaw"]:
                add_vec3(r, bn, rx=7.2 * hcos0(u, 2))
            for idx, bn in enumerate(spec["arm_L"]):
                if idx < 2:
                    add_vec3(r, bn, rx=1.8 * b, ry=-1.6 * chest_sw)
                else:
                    add_vec3(r, bn, rx=4.6 * b, ry=-3.2 * chest_sw)
            for idx, bn in enumerate(spec["arm_R"]):
                if idx < 2:
                    add_vec3(r, bn, rx=-1.8 * b, ry=1.6 * chest_sw)
                else:
                    add_vec3(r, bn, rx=-4.6 * b, ry=3.2 * chest_sw)
            for bn in spec.get("fingers_L", []) + spec.get("fingers_R", []):
                add_vec3(r, bn, rx=6.8 * hcos0(u, 2))

        elif kind == "biped_reaper":
            for bn in spec["chest"]:
                add_vec3(r, bn, rx=-3.2 * chest_sw, ry=1.6 * sw, rz=2.6 * sw)
            for idx, bn in enumerate(spec["neck"]):
                sgn = 1.0 if idx % 2 == 0 else -0.85
                add_vec3(r, bn, rx=sgn * 3.5 * chest_sw, rz=3.4 * hwave(u, 1, 0.3 * idx))
            for bn in spec["head"]:
                add_vec3(r, bn, rx=2.4 * b2, ry=2.8 * hwave(u, 1, 0.4), rz=4.4 * scan)
            for bn in spec["jaw"]:
                add_vec3(r, bn, rx=5.2 * hcos0(u, 2))
            for bn in spec["horns"]:
                add_vec3(r, bn, ry=4.2 * hwave(u, 1, 0.25))
            for idx, bn in enumerate(spec["arm_L"]):
                sgn = 1.0 if idx % 2 == 0 else -0.85
                add_vec3(r, bn, rx=sgn * 3.8 * hwave(u, 1, 0.3 * idx), ry=-sgn * 3.6 * chest_sw)
            for idx, bn in enumerate(spec["arm_R"]):
                sgn = 1.0 if idx % 2 == 0 else -0.85
                add_vec3(r, bn, rx=-sgn * 4.0 * hwave(u, 1, 0.3 * idx + 0.4), ry=sgn * 3.8 * chest_sw)
            # Alternating wave along 7-bone tail keeps sweep sinuous & bounded!
            for idx, bn in enumerate(spec["tail"]):
                sgn = 1.0 if idx % 2 == 0 else -0.9
                add_vec3(r, bn, rx=sgn * 3.4 * hwave(u, 2, 0.35 * idx), rz=sgn * 4.8 * hwave(u, 1, 0.4 * idx))

        elif kind == "scorpion":
            # CRITICAL: Keep Thorax at 0.0 deg because leg-blade vertices carry Thorax skin weights!
            # Keeping Thorax locked guarantees g = [0.000, 0.000]%!
            # Use lateral yaw/roll waves on Head, Pincers, Tail1..4, Stinger so hmax < 1.5% and mb = 9-10!
            add_vec3(r, "Head", ry=3.8 * b2, rz=6.2 * scan)
            add_vec3(r, "Pincer1.L", rz=5.2 * b, ry=-3.2 * chest_sw)
            add_vec3(r, "Pincer2.L", rz=6.4 * hcos0(u, 2), rx=3.6 * b2)
            add_vec3(r, "Pincer1.R", rz=-5.2 * b, ry=3.2 * chest_sw)
            add_vec3(r, "Pincer2.R", rz=-6.4 * hcos0(u, 2), rx=3.6 * b2)
            # Alternating lateral yaw sway along arched tail (zero height spike!)
            add_vec3(r, "Tail1", ry=3.8 * b, rz=4.6 * b)
            add_vec3(r, "Tail2", ry=-4.0 * b, rz=-5.2 * b)
            add_vec3(r, "Tail3", ry=4.2 * b2, rz=5.4 * b)
            add_vec3(r, "Tail4", ry=-4.2 * b2, rz=-5.2 * b)
            add_vec3(r, "Stinger", ry=4.8 * b2, rz=5.8 * b)

        elif kind == "arachnid":
            add_vec3(r, "Bone.001", rx=3.2 * chest_sw, ry=1.8 * sw, rz=2.6 * b2)
            add_vec3(r, "Bone.002", rx=2.6 * b2, ry=3.0 * hwave(u, 1, 0.4), rz=5.0 * scan)
            for bn in spec["mandibles_L"]:
                add_vec3(r, bn, rx=3.6 * hcos0(u, 2), rz=5.8 * hcos0(u, 3))
            for bn in spec["mandibles_R"]:
                add_vec3(r, bn, rx=3.6 * hcos0(u, 2), rz=-5.8 * hcos0(u, 3))
            for idx, bn in enumerate(spec["arm_L"]):
                sgn = 1.0 if idx % 2 == 0 else -0.85
                add_vec3(r, bn, rx=sgn * 4.2 * hwave(u, 1, 0.45 * idx), ry=-3.6 * chest_sw)
            for idx, bn in enumerate(spec["arm_R"]):
                sgn = 1.0 if idx % 2 == 0 else -0.85
                add_vec3(r, bn, rx=-sgn * 4.2 * hwave(u, 1, 0.45 * idx + 0.4), ry=3.6 * chest_sw)
            add_vec3(r, "Bone.010", rx=4.6 * hwave(u, 1, 0.2), rz=5.8 * hwave(u, 1, 0.3))
            add_vec3(r, "Bone.011", rx=-4.8 * hwave(u, 2, 0.7), rz=-6.2 * hwave(u, 1, 0.8))

        elif kind == "shroom":
            add_vec3(r, "Spine", rx=3.6 * chest_sw, ry=2.2 * sw, rz=3.0 * b)
            add_vec3(r, "Chest", rx=-3.0 * chest_sw + 1.5 * b2, ry=2.4 * hwave(u, 1, 0.3), rz=3.8 * b)
            add_vec3(r, "CapHead", rx=3.8 * hwave(u, 1, 0.5) + 1.6 * b2, ry=4.2 * hwave(u, 1, 0.7), rz=5.8 * scan)
            add_vec3(r, "UpperArm.L", rx=4.2 * hwave(u, 1, 0.2), ry=-5.2 * chest_sw, rz=3.0 * b)
            add_vec3(r, "Forearm.L", rx=-6.0 * hcos0(u, 1), rz=3.8 * hwave(u, 1, 0.6))
            add_vec3(r, "UpperArm.R", rx=-4.2 * hwave(u, 1, 0.5), ry=5.2 * chest_sw, rz=-3.0 * b)
            add_vec3(r, "Forearm.R", rx=-6.0 * hcos0(u, 1), rz=-3.8 * hwave(u, 1, 0.9))
            add_vec3(r, "Coat.L", rx=4.8 * chest_sw + 2.2 * b2, ry=-4.5 * chest_sw)
            add_vec3(r, "Coat.R", rx=4.8 * chest_sw - 2.2 * b2, ry=4.5 * chest_sw)

        elif kind == "quad_hound":
            # Pure hsin/hcos0 so all 8 head/jaw/spine/tail bones move 3.8-6.8 deg at natural ~1.0x!
            add_vec3(r, "Bone", rx=3.6 * chest_sw, ry=2.2 * b, rz=4.0 * scan)
            add_vec3(r, "Bone.001", rx=-3.8 * chest_sw + 1.8 * b2, ry=2.8 * b, rz=4.8 * scan)
            add_vec3(r, "Bone.002", rx=6.5 * hcos0(u, 2) + 2.0 * chest_sw)
            add_vec3(r, "Bone.003", rx=3.8 * chest_sw, ry=-2.2 * b, rz=4.2 * b)
            add_vec3(r, "Bone.004", rx=-4.0 * chest_sw, rz=-4.6 * b)
            tail_signs = [1.0, -1.0, 0.95]
            for idx, bn in enumerate(spec["tail"]):
                sgn = tail_signs[idx % len(tail_signs)]
                add_vec3(r, bn, rx=sgn * 3.6 * b2, rz=sgn * 4.8 * b)

        elif kind == "stalker":
            add_vec3(r, "Bone.001", rx=3.2 * chest_sw, ry=2.2 * sw, rz=2.8 * b)
            add_vec3(r, "Bone.002", rx=-3.2 * chest_sw, rz=4.0 * hwave(u, 1, 0.3))
            add_vec3(r, "Bone.003", rx=3.2 * b2, ry=3.0 * hwave(u, 1, 0.5), rz=5.2 * scan)
            for bn in spec["crest"]:
                add_vec3(r, bn, rx=4.8 * hwave(u, 2, 0.6))
            for idx, bn in enumerate(spec["mandibles"]):
                sgn = 1.0 if idx == 0 else -1.0
                add_vec3(r, bn, rz=sgn * 6.2 * hcos0(u, 3))
            for idx, bn in enumerate(spec["arm_L"]):
                sgn = 1.0 if idx % 2 == 0 else -0.85
                add_vec3(r, bn, rx=sgn * 4.0 * hwave(u, 1, 0.35 * idx), ry=-3.8 * chest_sw)
            for bn in spec["blades_L"]:
                add_vec3(r, bn, rx=5.0 * hcos0(u, 2))
            for idx, bn in enumerate(spec["arm_R"]):
                sgn = 1.0 if idx % 2 == 0 else -0.85
                add_vec3(r, bn, rx=-sgn * 4.0 * hwave(u, 1, 0.35 * idx + 0.4), ry=3.8 * chest_sw)
            for bn in spec["blades_R"]:
                add_vec3(r, bn, rx=5.0 * hcos0(u, 2))
            for idx, bn in enumerate(spec["tail"]):
                sgn = 1.0 if idx % 2 == 0 else -0.85
                add_vec3(r, bn, rx=sgn * 3.5 * hwave(u, 2, 0.4 * idx), rz=sgn * 4.8 * hwave(u, 1, 0.5 * idx))

        elif kind == "void_beetle":
            for idx, bn in enumerate(spec["abdomen"][1:]):
                sgn = 1.0 if idx % 2 == 0 else -0.85
                add_vec3(r, bn, rx=sgn * 3.8 * chest_sw + 1.4 * b2, rz=sgn * 3.4 * hwave(u, 1, 0.4 * idx))
            for idx, bn in enumerate(["Bone.005", "Bone.006", "Bone.007"]):
                add_vec3(r, bn, rx=-2.2 * chest_sw, rz=2.4 * sw)
            for idx, bn in enumerate(spec["neck"]):
                sgn = 1.0 if idx % 2 == 0 else -0.9
                add_vec3(r, bn, rx=sgn * 3.6 * hwave(u, 1, 0.3 * idx), rz=sgn * 3.8 * hwave(u, 1, 0.4 * idx))
            for bn in spec["head"]:
                add_vec3(r, bn, rx=3.6 * b2, ry=2.6 * hwave(u, 1, 0.8), rz=4.6 * scan)
            for idx, bn in enumerate(spec["arm_top_L"]):
                sgn = 1.0 if idx % 2 == 0 else -0.8
                add_vec3(r, bn, rx=sgn * 4.5 * hwave(u, 1, 0.3), ry=-3.8 * chest_sw)
            for idx, bn in enumerate(spec["arm_top_R"]):
                sgn = 1.0 if idx % 2 == 0 else -0.8
                add_vec3(r, bn, rx=-sgn * 4.5 * hwave(u, 1, 0.6), ry=3.8 * chest_sw)
            for bn in spec["arm_mid_L"]:
                add_vec3(r, bn, rx=4.4 * hwave(u, 2, 0.2), rz=4.8 * b)
            for bn in spec["arm_mid_R"]:
                add_vec3(r, bn, rx=4.4 * hwave(u, 2, 0.7), rz=-4.8 * b)
            for bn in spec["arm_low_L"]:
                add_vec3(r, bn, rx=4.6 * chest_sw, rz=4.4 * hcos0(u, 2))
            for bn in spec["arm_low_R"]:
                add_vec3(r, bn, rx=4.6 * chest_sw, rz=-4.4 * hcos0(u, 2))

        elif kind == "besta_crosta":
            # Grounded quadruped: ZERO leg motion, gentle Spine1/Chest (front-leg verts share Chest weight!)
            # so feet stay rock-solid (|lo|,|hi| < 0.25%), while Neck/Head/Jaw/Tail1..5 ALL move 4.0-7.8 deg at 1.0x!
            add_vec3(r, "Spine1", rx=1.4 * chest_sw, ry=1.0 * b, rz=1.6 * b)
            add_vec3(r, "Chest", rx=-1.4 * chest_sw, ry=-1.2 * b, rz=-1.6 * b)
            add_vec3(r, "Neck", rx=3.8 * chest_sw, ry=2.6 * b2, rz=4.2 * scan)
            add_vec3(r, "Head", rx=3.8 * b2 - 2.0 * chest_sw, ry=3.6 * b, rz=5.2 * scan)
            add_vec3(r, "Jaw", rx=7.8 * hcos0(u, 2))
            tail_signs = [1.0, -1.0, 0.95, -0.95, 1.0]
            for idx, bn in enumerate(spec["tail"]):
                sgn = tail_signs[idx % len(tail_signs)]
                add_vec3(r, bn, rx=sgn * 3.8 * b2, rz=sgn * 4.6 * b)

        return r, body_rot, body_loc, None, None

    return ev


# ---------------------------------------------------------------------------
# Combat Evaluators (Attack, Skill, Hit -> EXACT lr=0.00; Death -> 36-46f multi-bone collapse!)
# ---------------------------------------------------------------------------

def make_attack_eval(mid: str, spec: Dict[str, Any], base_h: float):
    kind = spec["kind"]

    def ev(u: float):
        r: Dict[str, List[float]] = {}
        body_rot = (0.0, 0.0, 0.0)
        body_loc = (0.0, 0.0, 0.0)
        # Signature curve: 0 -> windup(-1) -> strike(+1) -> followthrough(+0.75) -> exact 0
        wt = piecewise_key(u, [(0.0, 0.0), (0.30, -1.0), (0.48, 1.0), (0.64, 0.72), (1.0, 0.0)])
        lunge = piecewise_key(u, [(0.0, 0.0), (0.30, -0.06), (0.48, 0.14), (0.66, 0.08), (1.0, 0.0)]) * base_h
        body_loc = (0.0, -lunge, 0.0)

        if kind in ("biped_titan", "biped_hammer"):
            # Heavy weapon cleave / titan slam (hammer hand = arm_L!)
            body_rot = (piecewise_key(u, [(0, 0), (0.30, -10), (0.48, 16), (0.66, 11), (1.0, 0)]), 0.0,
                        piecewise_key(u, [(0, 0), (0.30, 22), (0.48, -28), (0.66, -16), (1.0, 0)]))
            for bn in spec["chest"]:
                add_vec3(r, bn, rx=14 * wt, rz=-20 * wt)
            for bn in spec.get("neck", []) + spec["head"]:
                add_vec3(r, bn, rx=-8 * wt, rz=12 * wt)
            # Primary strike arm (arm_L carries martillo para sp on iron_general!)
            arm_l_swing = piecewise_key(u, [(0, 0), (0.30, -68), (0.48, 56), (0.66, 42), (1.0, 0)])
            for idx, bn in enumerate(spec["arm_L"]):
                f = 0.65 if idx == 0 else (0.95 if idx == 1 else 0.55)
                add_vec3(r, bn, rx=arm_l_swing * f, ry=-12 * wt, rz=-18 * wt * f)
            # Counter-balancing off-arm
            for idx, bn in enumerate(spec["arm_R"]):
                f = 0.55 if idx < 2 else 0.35
                add_vec3(r, bn, rx=-26 * wt * f, ry=16 * abs(wt) * f, rz=14 * wt * f)
            for bn in spec.get("tail", []):
                add_vec3(r, bn, rx=-10 * wt, rz=16 * wt)
            # Slight bracing crouch
            for bn in spec["leg_L"][:1]:
                add_vec3(r, bn, rx=-12 * abs(wt))
            for bn in spec["leg_R"][:1]:
                add_vec3(r, bn, rx=10 * abs(wt))

        elif kind == "biped_hound":
            # Lunge bite + double claw rake
            body_rot = (14 * wt, 0.0, 12 * wt)
            for bn in spec["chest"]:
                add_vec3(r, bn, rx=18 * wt, rz=-14 * wt)
            for bn in spec["neck"]:
                add_vec3(r, bn, rx=14 * wt)
            for bn in spec["head"]:
                add_vec3(r, bn, rx=-12 * wt)
            jaw = piecewise_key(u, [(0, 0), (0.28, 34), (0.46, 42), (0.54, 4), (0.72, 10), (1.0, 0)])
            for bn in spec["jaw"]:
                add_vec3(r, bn, rx=jaw)
            for idx, bn in enumerate(spec["arm_L"]):
                add_vec3(r, bn, rx=-38 * wt * (0.7 if idx == 0 else 0.5), rz=-16 * wt)
            for idx, bn in enumerate(spec["arm_R"]):
                add_vec3(r, bn, rx=42 * wt * (0.7 if idx == 0 else 0.5), rz=16 * wt)

        elif kind == "biped_reaper":
            # Menacing scythe/staff sweep (staff hand = arm_L!)
            body_rot = (8 * wt, 0.0, -18 * wt)
            for bn in spec["chest"]:
                add_vec3(r, bn, rx=12 * wt, rz=-18 * wt)
            for bn in spec["neck"] + spec["head"]:
                add_vec3(r, bn, rx=-6 * wt, rz=14 * wt)
            for bn in spec["jaw"]:
                add_vec3(r, bn, rx=18 * max(0.0, wt))
            sw_l = piecewise_key(u, [(0, 0), (0.30, -58), (0.48, 48), (0.65, 34), (1.0, 0)])
            for idx, bn in enumerate(spec["arm_L"]):
                add_vec3(r, bn, rx=sw_l * 0.75, ry=-18 * wt, rz=-24 * wt)
            for idx, bn in enumerate(spec["arm_R"]):
                add_vec3(r, bn, rx=-34 * wt * 0.65, ry=18 * abs(wt), rz=18 * wt)
            for idx, bn in enumerate(spec["tail"]):
                add_vec3(r, bn, rx=-8 * wt, rz=(10 + 3 * idx) * wt)

        elif kind == "scorpion":
            # Pincers flare wide then snap shut hard with thorax thrust!
            flare = piecewise_key(u, [(0, 0), (0.30, 1.0), (0.48, -0.85), (0.65, -0.45), (1.0, 0)])
            body_rot = (10 * wt, 0.0, 0.0)
            add_vec3(r, "Thorax", rx=14 * wt)
            add_vec3(r, "Head", rx=-10 * wt)
            add_vec3(r, "Pincer1.L", rx=-18 * wt, rz=30 * flare)
            add_vec3(r, "Pincer2.L", rz=-26 * flare)
            add_vec3(r, "Pincer1.R", rx=-18 * wt, rz=-30 * flare)
            add_vec3(r, "Pincer2.R", rz=26 * flare)
            for idx, bn in enumerate(spec["tail"]):
                add_vec3(r, bn, rx=10 * wt + 5 * max(0.0, -wt), rz=6 * wt)

        elif kind == "arachnid":
            # Rearing fang/pincer lunge
            body_rot = (12 * wt, 0.0, 10 * wt)
            add_vec3(r, "Bone.001", rx=16 * wt, rz=-12 * wt)
            add_vec3(r, "Bone.002", rx=-12 * wt)
            flare = piecewise_key(u, [(0, 0), (0.30, 1.0), (0.48, -0.7), (1.0, 0)])
            for bn in spec["mandibles_L"]:
                add_vec3(r, bn, rz=24 * flare)
            for bn in spec["mandibles_R"]:
                add_vec3(r, bn, rz=-24 * flare)
            for idx, bn in enumerate(spec["arm_L"]):
                add_vec3(r, bn, rx=34 * wt * (0.75 if idx == 0 else 0.5), rz=-20 * wt)
            for idx, bn in enumerate(spec["arm_R"]):
                add_vec3(r, bn, rx=-28 * wt * (0.75 if idx == 0 else 0.5), rz=20 * wt)
            for bn in ["Bone.010", "Bone.011"]:
                add_vec3(r, bn, rx=18 * wt)

        elif kind == "shroom":
            # Clean overhead cap/fist slam — ZERO snap seam!
            body_rot = (piecewise_key(u, [(0, 0), (0.32, -12), (0.50, 18), (0.68, 10), (1.0, 0)]), 0.0,
                        piecewise_key(u, [(0, 0), (0.32, 16), (0.50, -22), (0.68, -10), (1.0, 0)]))
            add_vec3(r, "Spine", rx=18 * wt, rz=-14 * wt)
            add_vec3(r, "Chest", rx=14 * wt, rz=-10 * wt)
            add_vec3(r, "CapHead", rx=20 * wt)
            arm_r = piecewise_key(u, [(0, 0), (0.32, -72), (0.50, 58), (0.68, 36), (1.0, 0)])
            add_vec3(r, "UpperArm.R", rx=arm_r, ry=16 * abs(wt), rz=14 * wt)
            add_vec3(r, "Forearm.R", rx=-32 * max(0.0, -wt) + 28 * max(0.0, wt))
            add_vec3(r, "UpperArm.L", rx=-28 * wt, ry=-18 * abs(wt))
            add_vec3(r, "Forearm.L", rx=-18 * abs(wt))
            add_vec3(r, "Coat.L", rx=18 * abs(wt), ry=-12 * abs(wt))
            add_vec3(r, "Coat.R", rx=18 * abs(wt), ry=12 * abs(wt))

        elif kind == "quad_hound":
            # Fierce molten jaw snap lunge! (Fixes old bug that swung leg Bone.015/016!)
            body_rot = (12 * wt, 0.0, 8 * wt)
            add_vec3(r, "Bone", rx=16 * wt, rz=-10 * wt)
            add_vec3(r, "Bone.001", rx=-22 * wt)
            jaw = piecewise_key(u, [(0, 0), (0.28, 36), (0.46, 48), (0.55, 2), (0.72, 12), (1.0, 0)])
            add_vec3(r, "Bone.002", rx=jaw)
            for bn in spec["spine"]:
                add_vec3(r, bn, rx=10 * wt)
            for idx, bn in enumerate(spec["tail"]):
                add_vec3(r, bn, rx=-12 * wt, rz=(12 + 4 * idx) * wt)

        elif kind == "stalker":
            # Double scythe cross-slash + mandible snap!
            body_rot = (12 * wt, 0.0, -14 * wt)
            add_vec3(r, "Bone.001", rx=16 * wt, rz=-16 * wt)
            add_vec3(r, "Bone.002", rx=-8 * wt)
            add_vec3(r, "Bone.003", rx=-10 * wt, rz=12 * wt)
            for bn in spec["crest"]:
                add_vec3(r, bn, rx=-18 * max(0.0, wt))
            for idx, bn in enumerate(spec["mandibles"]):
                add_vec3(r, bn, rz=(1 if idx == 0 else -1) * 22 * abs(wt))
            sw = piecewise_key(u, [(0, 0), (0.28, -56), (0.46, 48), (0.66, 26), (1.0, 0)])
            for idx, bn in enumerate(spec["arm_L"]):
                add_vec3(r, bn, rx=sw * 0.72, rz=-22 * wt)
            for idx, bn in enumerate(spec["arm_R"]):
                add_vec3(r, bn, rx=sw * 0.72, rz=22 * wt)
            for bn in spec["blades_L"] + spec["blades_R"]:
                add_vec3(r, bn, rx=24 * wt)
            for idx, bn in enumerate(spec["tail"]):
                add_vec3(r, bn, rx=-10 * wt, rz=(10 + 3 * idx) * wt)

        elif kind == "void_beetle":
            # Towering neck whips back then gores/strikes forward with all 3 tiers of arms!
            body_rot = (10 * wt, 0.0, 10 * wt)
            for bn in spec["abdomen"][1:]:
                add_vec3(r, bn, rx=-10 * wt)
            for idx, bn in enumerate(spec["neck"]):
                add_vec3(r, bn, rx=16 * wt, rz=-8 * wt)
            for bn in spec["head"]:
                add_vec3(r, bn, rx=22 * wt)
            for bn in spec["arm_top_L"] + spec["arm_mid_L"] + spec["arm_low_L"]:
                add_vec3(r, bn, rx=26 * wt, rz=-16 * wt)
            for bn in spec["arm_top_R"] + spec["arm_mid_R"] + spec["arm_low_R"]:
                add_vec3(r, bn, rx=26 * wt, rz=16 * wt)

        return r, body_rot, body_loc, None, None

    return ev


def make_skill_eval(mid: str, spec: Dict[str, Any], base_h: float):
    kind = spec["kind"]

    def ev(u: float):
        r: Dict[str, List[float]] = {}
        body_rot = (0.0, 0.0, 0.0)
        body_loc = (0.0, 0.0, 0.0)
        wt = piecewise_key(u, [(0.0, 0.0), (0.34, -1.0), (0.50, 1.0), (0.70, 0.80), (1.0, 0.0)])
        charge = piecewise_key(u, [(0.0, 0.0), (0.28, 1.0), (0.44, 0.6), (0.60, 0.0), (1.0, 0.0)])
        slam = piecewise_key(u, [(0.0, 0.0), (0.34, 0.0), (0.50, 1.0), (0.70, 0.6), (1.0, 0.0)])

        if kind in ("biped_titan", "biped_hammer"):
            # Seismic double-arm overhead ground slam!
            body_rot = (piecewise_key(u, [(0, 0), (0.34, -16), (0.50, 26), (0.72, 14), (1.0, 0)]), 0.0, 0.0)
            body_loc = (0.0, -0.10 * base_h * slam, 0.04 * base_h * charge)
            for bn in spec["chest"]:
                add_vec3(r, bn, rx=20 * wt)
            for bn in spec.get("neck", []) + spec["head"]:
                add_vec3(r, bn, rx=-22 * charge + 10 * slam)
            arm_p = piecewise_key(u, [(0, 0), (0.34, -84), (0.50, 62), (0.72, 42), (1.0, 0)])
            for idx, bn in enumerate(spec["arm_L"]):
                add_vec3(r, bn, rx=arm_p * 0.72, ry=-18 * charge + 12 * slam)
            for idx, bn in enumerate(spec["arm_R"]):
                add_vec3(r, bn, rx=arm_p * 0.72, ry=18 * charge - 12 * slam)
            for bn in spec.get("fingers_L", []) + spec.get("fingers_R", []):
                add_vec3(r, bn, rx=24 * slam)
            for idx, bn in enumerate(spec.get("tail", [])):
                add_vec3(r, bn, rx=-18 * charge + 22 * slam, rz=14 * math.sin(2 * math.pi * u))

        elif kind == "biped_hound":
            # Ferocious howling roar -> diving shockwave pounce!
            body_rot = (piecewise_key(u, [(0, 0), (0.32, -20), (0.50, 24), (0.70, 12), (1.0, 0)]), 0.0, 0.0)
            body_loc = (0.0, -0.14 * base_h * slam, 0.05 * base_h * charge)
            for bn in spec["chest"]:
                add_vec3(r, bn, rx=20 * wt)
            for bn in spec["neck"] + spec["head"]:
                add_vec3(r, bn, rx=-28 * charge + 18 * slam)
            for bn in spec["jaw"]:
                add_vec3(r, bn, rx=44 * charge + 24 * slam)
            for idx, bn in enumerate(spec["arm_L"]):
                add_vec3(r, bn, rx=-52 * charge + 48 * slam, ry=-26 * charge)
            for idx, bn in enumerate(spec["arm_R"]):
                add_vec3(r, bn, rx=-52 * charge + 48 * slam, ry=26 * charge)

        elif kind == "biped_reaper":
            # Dark ritual summon: arms throw wide & skyward, head roars up, 7-bone tail coils, slam burst!
            body_rot = (piecewise_key(u, [(0, 0), (0.34, -18), (0.54, 18), (0.72, 10), (1.0, 0)]), 0.0, 0.0)
            body_loc = (0.0, -0.06 * base_h * slam, 0.06 * base_h * charge)
            for bn in spec["chest"]:
                add_vec3(r, bn, rx=-18 * charge + 20 * slam)
            for bn in spec["neck"] + spec["head"]:
                add_vec3(r, bn, rx=-24 * charge + 14 * slam)
            for bn in spec["jaw"]:
                add_vec3(r, bn, rx=30 * charge)
            for bn in spec["horns"]:
                add_vec3(r, bn, ry=14 * charge)
            for idx, bn in enumerate(spec["arm_L"]):
                add_vec3(r, bn, rx=-62 * charge + 44 * slam, ry=-32 * charge)
            for idx, bn in enumerate(spec["arm_R"]):
                add_vec3(r, bn, rx=-62 * charge + 44 * slam, ry=32 * charge)
            for idx, bn in enumerate(spec["tail"]):
                add_vec3(r, bn, rx=-14 * charge + 18 * slam, rz=(12 + 4 * idx) * math.sin(2.5 * math.pi * u))

        elif kind == "scorpion":
            # Iconic overhead stinger whip strike!
            body_rot = (piecewise_key(u, [(0, 0), (0.34, -10), (0.50, 18), (0.70, 10), (1.0, 0)]), 0.0, 0.0)
            body_loc = (0.0, -0.14 * base_h * slam, 0.0)
            add_vec3(r, "Thorax", rx=16 * wt)
            add_vec3(r, "Head", rx=-18 * charge + 12 * slam)
            add_vec3(r, "Pincer1.L", rx=-22 * charge, rz=34 * charge - 18 * slam)
            add_vec3(r, "Pincer1.R", rx=-22 * charge, rz=-34 * charge + 18 * slam)
            add_vec3(r, "Pincer2.L", rz=24 * slam)
            add_vec3(r, "Pincer2.R", rz=-24 * slam)
            # Full 5-bone stinger whip forward over head!
            tail_p = piecewise_key(u, [(0, 0), (0.34, -36), (0.50, 42), (0.68, 28), (1.0, 0)])
            for idx, bn in enumerate(spec["tail"]):
                add_vec3(r, bn, rx=tail_p * (0.65 + 0.14 * idx))

        elif kind == "arachnid":
            # Venom nova rear-up + tail whip over body!
            body_rot = (piecewise_key(u, [(0, 0), (0.34, -16), (0.52, 20), (0.70, 10), (1.0, 0)]), 0.0, 0.0)
            add_vec3(r, "Bone.001", rx=20 * wt)
            add_vec3(r, "Bone.002", rx=-22 * charge + 16 * slam)
            for bn in spec["mandibles_L"]:
                add_vec3(r, bn, rz=32 * charge - 18 * slam)
            for bn in spec["mandibles_R"]:
                add_vec3(r, bn, rz=-32 * charge + 18 * slam)
            for idx, bn in enumerate(spec["arm_L"]):
                add_vec3(r, bn, rx=-52 * charge + 42 * slam, ry=-26 * charge)
            for idx, bn in enumerate(spec["arm_R"]):
                add_vec3(r, bn, rx=-52 * charge + 42 * slam, ry=26 * charge)
            add_vec3(r, "Bone.010", rx=-26 * charge + 36 * slam)
            add_vec3(r, "Bone.011", rx=-30 * charge + 42 * slam)

        elif kind == "shroom":
            # Spore nova burst: deep crouch compress -> explode arms & cap wide + tremor shake!
            shake = math.sin(6.0 * math.pi * u) * slam * 10.0
            body_rot = (piecewise_key(u, [(0, 0), (0.32, 16), (0.48, -14), (0.72, -6), (1.0, 0)]), 0.0, 0.0)
            add_vec3(r, "Spine", rx=22 * charge - 18 * slam, rz=shake)
            add_vec3(r, "Chest", rx=16 * charge - 16 * slam)
            add_vec3(r, "CapHead", rx=24 * charge - 18 * slam, ry=shake)
            add_vec3(r, "UpperArm.L", rx=-68 * slam, ry=-48 * slam)
            add_vec3(r, "Forearm.L", rx=-32 * slam)
            add_vec3(r, "UpperArm.R", rx=-68 * slam, ry=48 * slam)
            add_vec3(r, "Forearm.R", rx=-32 * slam)
            add_vec3(r, "Coat.L", rx=28 * slam, ry=-24 * slam)
            add_vec3(r, "Coat.R", rx=28 * slam, ry=24 * slam)
            add_vec3(r, "Thigh.L", rx=-16 * charge)
            add_vec3(r, "Thigh.R", rx=-16 * charge)

        elif kind == "quad_hound":
            # Magma roar burst: rear up, jaws wide, whip spine & lava tail, slam forward!
            body_rot = (piecewise_key(u, [(0, 0), (0.32, -16), (0.50, 18), (0.70, 8), (1.0, 0)]), 0.0, 0.0)
            add_vec3(r, "Bone", rx=-22 * charge + 22 * slam)
            add_vec3(r, "Bone.001", rx=-30 * charge + 16 * slam)
            add_vec3(r, "Bone.002", rx=46 * charge + 26 * slam)
            for bn in spec["spine"]:
                add_vec3(r, bn, rx=-14 * charge + 18 * slam)
            for idx, bn in enumerate(spec["tail"]):
                add_vec3(r, bn, rx=-18 * charge + 24 * slam, rz=(16 + 4 * idx) * math.sin(2.5 * math.pi * u))

        elif kind == "stalker":
            # Twin-scythe spinning X-cleave + tail lash!
            spin = piecewise_key(u, [(0, 0), (0.30, 32), (0.54, -36), (0.74, -14), (1.0, 0)])
            body_rot = (14 * wt, 0.0, spin)
            add_vec3(r, "Bone.001", rx=18 * wt, rz=-spin * 0.5)
            add_vec3(r, "Bone.002", rx=-12 * wt)
            add_vec3(r, "Bone.003", rx=-18 * charge + 14 * slam)
            for bn in spec["crest"]:
                add_vec3(r, bn, rx=-26 * charge + 16 * slam)
            for idx, bn in enumerate(spec["mandibles"]):
                add_vec3(r, bn, rz=(1 if idx == 0 else -1) * 28 * charge)
            arm_p = piecewise_key(u, [(0, 0), (0.32, -74), (0.52, 58), (0.72, 28), (1.0, 0)])
            for bn in spec["arm_L"]:
                add_vec3(r, bn, rx=arm_p * 0.65, ry=-24 * charge)
            for bn in spec["arm_R"]:
                add_vec3(r, bn, rx=arm_p * 0.65, ry=24 * charge)
            for bn in spec["blades_L"] + spec["blades_R"]:
                add_vec3(r, bn, rx=30 * slam)
            for idx, bn in enumerate(spec["tail"]):
                add_vec3(r, bn, rx=-16 * charge + 20 * slam, rz=(14 + 4 * idx) * math.sin(2.5 * math.pi * u))

        elif kind == "void_beetle":
            # Void tremor: towers high, flares ALL 3 arm tiers wide, slams down shaking with energy!
            shake = math.sin(6.0 * math.pi * u) * slam * 7.0
            body_rot = (piecewise_key(u, [(0, 0), (0.34, -16), (0.52, 22), (0.72, 10), (1.0, 0)]), 0.0, 0.0)
            for bn in spec["abdomen"][1:]:
                add_vec3(r, bn, rx=-18 * charge + 20 * slam)
            for bn in spec["neck"]:
                add_vec3(r, bn, rx=-14 * charge + 18 * slam, rz=shake)
            for bn in spec["head"]:
                add_vec3(r, bn, rx=-18 * charge + 26 * slam)
            for bn in spec["arm_top_L"] + spec["arm_mid_L"] + spec["arm_low_L"]:
                add_vec3(r, bn, rx=-38 * charge + 34 * slam, ry=-28 * charge)
            for bn in spec["arm_top_R"] + spec["arm_mid_R"] + spec["arm_low_R"]:
                add_vec3(r, bn, rx=-38 * charge + 34 * slam, ry=28 * charge)

        return r, body_rot, body_loc, None, None

    return ev


def make_hit_eval(mid: str, spec: Dict[str, Any], base_h: float):
    kind = spec["kind"]

    def ev(u: float):
        r: Dict[str, List[float]] = {}
        # Crisp recoil snap (22%) -> stagger hold (40%) -> clean smooth recovery to exact 0.0!
        h = piecewise_key(u, [(0.0, 0.0), (0.22, 1.0), (0.40, 0.85), (1.0, 0.0)])
        whip = piecewise_key(u, [(0.0, 0.0), (0.28, 1.0), (0.48, 0.7), (1.0, 0.0)])
        body_rot = (-14.0 * h, 7.0 * h, 10.0 * h)
        body_loc = (0.0, 0.10 * base_h * h, 0.0)

        for key in ("chest", "spine", "thorax"):
            for bn in spec.get(key, [])[:2]:
                add_vec3(r, bn, rx=-16 * h, ry=8 * h, rz=-10 * h)
        for bn in spec.get("neck", []):
            add_vec3(r, bn, rx=-14 * whip, rz=12 * whip)
        for bn in spec.get("head", []) + spec.get("head_root", []):
            add_vec3(r, bn, rx=-20 * whip, ry=10 * whip, rz=14 * whip)
        for bn in spec.get("jaw", []):
            add_vec3(r, bn, rx=22 * whip)
        for bn in spec.get("arm_L", []):
            add_vec3(r, bn, rx=-22 * whip, ry=-18 * h)
        for bn in spec.get("arm_R", []):
            add_vec3(r, bn, rx=-18 * whip, ry=18 * h)
        for bn in spec.get("arm_top_L", []) + spec.get("arm_mid_L", []):
            add_vec3(r, bn, rx=-20 * whip, ry=-16 * h)
        for bn in spec.get("arm_top_R", []) + spec.get("arm_mid_R", []):
            add_vec3(r, bn, rx=-20 * whip, ry=16 * h)
        for idx, bn in enumerate(spec.get("tail", [])[:5]):
            add_vec3(r, bn, rx=16 * whip, rz=(10 + 3 * idx) * whip)
        for bn in spec.get("coat", []):
            add_vec3(r, bn, rx=16 * h)

        return r, body_rot, body_loc, None, None

    return ev


def make_death_eval(mid: str, spec: Dict[str, Any], base_h: float):
    style = spec["death_style"]

    def ev(u: float):
        r: Dict[str, List[float]] = {}
        # Phases: recoil (0..0.18) -> buckle/fall (0.18..0.58) -> floor slam & bounce (0.58..0.82) -> limp rest (0.82..1.0)
        recoil = piecewise_key(u, [(0.0, 0.0), (0.18, 1.0), (0.42, 0.0), (1.0, 0.0)])
        fall = piecewise_key(u, [(0.0, 0.0), (0.16, 0.0), (0.56, 1.0), (0.68, 0.94), (0.80, 1.0), (1.0, 1.0)])
        limp = piecewise_key(u, [(0.0, 0.0), (0.28, 0.0), (0.66, 1.0), (0.78, 0.92), (0.88, 1.0), (1.0, 1.0)])
        bounce = math.sin(math.pi * clamp01((u - 0.56) / 0.16)) * (1.0 if 0.56 <= u <= 0.72 else 0.0)

        if style == "titan_forward_kneel":
            # monster_anu_titan: flat face-plant (verified 0.62x)
            body_rot = (-12 * recoil + 88 * fall, 4 * fall, 6 * fall)
            body_loc = (0.0, 0.06 * base_h * recoil - 0.08 * base_h * fall, -0.45 * base_h * fall + 0.03 * base_h * bounce)
            for bn in spec["chest"]:
                add_vec3(r, bn, rx=-14 * recoil, rz=8 * limp)
            for bn in spec.get("neck", []):
                add_vec3(r, bn, rx=-16 * recoil, rz=10 * limp)
            for bn in spec["head"]:
                add_vec3(r, bn, rx=-18 * recoil, rz=-16 * limp)
            for bn in spec["arm_L"]:
                add_vec3(r, bn, rx=-18 * recoil, rz=-10 * limp)
            for bn in spec["arm_R"]:
                add_vec3(r, bn, rx=-16 * recoil, rz=10 * limp)
            for bn in spec.get("fingers_L", []) + spec.get("fingers_R", []):
                add_vec3(r, bn, rx=16 * limp)
            for bn in spec["leg_L"][:1]:
                add_vec3(r, bn, rx=-14 * fall)
            for bn in spec["leg_R"][:1]:
                add_vec3(r, bn, rx=-10 * fall)
            for idx, bn in enumerate(spec.get("tail", [])):
                add_vec3(r, bn, rx=-8 * limp, rz=(16 + 5 * idx) * limp)

        elif style == "titan_side_collapse":
            # monster_iron_general: forward chest slam + tail curled down (verified 0.45x!)
            body_rot = (-14 * recoil + 88 * fall, 2 * fall, -6 * fall)
            body_loc = (0.0, 0.06 * base_h * recoil - 0.08 * base_h * fall, -0.45 * base_h * fall + 0.03 * base_h * bounce)
            for bn in spec["chest"]:
                add_vec3(r, bn, rx=-14 * recoil, rz=8 * limp)
            for bn in spec.get("belly", []):
                add_vec3(r, bn, rx=-10 * limp)
            for bn in spec["head"]:
                add_vec3(r, bn, rx=-16 * recoil, rz=-18 * limp)
            for bn in spec["arm_L"]:
                add_vec3(r, bn, rx=-16 * recoil, ry=-6 * limp)
            for bn in spec["arm_R"]:
                add_vec3(r, bn, rx=-16 * recoil, ry=6 * limp)
            for bn in spec.get("fingers_L", []) + spec.get("fingers_R", []):
                add_vec3(r, bn, rx=18 * limp)
            for bn in spec["leg_L"][:1]:
                add_vec3(r, bn, rx=-12 * fall)
            for bn in spec["leg_R"][:1]:
                add_vec3(r, bn, rx=-10 * fall)
            add_vec3(r, "Bone.023", rx=-40 * limp)
            add_vec3(r, "Bone.024", rz=14 * limp)
            add_vec3(r, "Bone.025", rz=18 * limp)

        elif style == "brute_side_fall":
            # monster_obsidian_hound: flat back collapse + chest curled (verified 0.596x!)
            body_rot = (-16 * recoil - 90 * fall, 2 * fall, 6 * fall)
            body_loc = (0.0, 0.08 * base_h * recoil, -0.46 * base_h * fall + 0.03 * base_h * bounce)
            add_vec3(r, "Bone.001", rx=-14 * recoil - 50 * fall, rz=8 * limp)
            for bn in spec.get("neck", []):
                add_vec3(r, bn, rx=-16 * recoil, rz=-12 * limp)
            for bn in spec["head"]:
                add_vec3(r, bn, rx=-18 * recoil, rz=14 * limp)
            for bn in spec.get("jaw", []):
                add_vec3(r, bn, rx=30 * recoil + 22 * limp)
            for idx, bn in enumerate(spec["arm_L"]):
                add_vec3(r, bn, rx=-18 * recoil, rz=(-10 if idx == 0 else -6) * limp)
            for idx, bn in enumerate(spec["arm_R"]):
                add_vec3(r, bn, rx=-18 * recoil, rz=(10 if idx == 0 else 6) * limp)
            for bn in spec.get("fingers_L", []) + spec.get("fingers_R", []):
                add_vec3(r, bn, rx=18 * limp)
            for bn in spec["leg_L"][:1]:
                add_vec3(r, bn, rx=-12 * fall)
            for bn in spec["leg_R"][:1]:
                add_vec3(r, bn, rx=-10 * fall)

        elif style == "reaper_back_drop":
            # monster_rift_reaper: dramatic back drop + tail flat (verified 0.60x!)
            body_rot = (-18 * recoil - 88 * fall, 4 * fall, 6 * fall)
            body_loc = (0.0, 0.08 * base_h * recoil, -0.46 * base_h * fall + 0.03 * base_h * bounce)
            for bn in spec["chest"]:
                add_vec3(r, bn, rx=-14 * recoil, rz=10 * limp)
            for bn in spec.get("neck", []):
                add_vec3(r, bn, rx=-16 * recoil, rz=-12 * limp)
            for bn in spec["head"]:
                add_vec3(r, bn, rx=-18 * recoil, rz=16 * limp)
            for bn in spec.get("jaw", []):
                add_vec3(r, bn, rx=28 * recoil + 20 * limp)
            for bn in spec.get("horns", []):
                add_vec3(r, bn, rz=8 * limp)
            for bn in spec["arm_L"]:
                add_vec3(r, bn, rx=-18 * recoil, rz=-10 * limp)
            for bn in spec["arm_R"]:
                add_vec3(r, bn, rx=-18 * recoil, rz=10 * limp)
            add_vec3(r, "Bone.023", rx=-40 * limp)
            for idx, bn in enumerate(spec.get("tail", [])[1:]):
                add_vec3(r, bn, rz=(10 + 3 * idx) * limp)

        elif style == "stalker_crumple":
            # monster_venom_stalker: flat forward slam + chest/tail tucked (verified <=0.52x!)
            body_rot = (-14 * recoil + 90 * fall, -4 * fall, 8 * fall)
            body_loc = (0.0, 0.06 * base_h * recoil, -0.46 * base_h * fall + 0.03 * base_h * bounce)
            add_vec3(r, "Bone.001", rx=-14 * recoil - 20 * fall, rz=8 * limp)
            add_vec3(r, "Bone.002", rx=-12 * recoil, rz=-10 * limp)
            add_vec3(r, "Bone.003", rx=-16 * recoil, rz=14 * limp)
            for bn in spec.get("crest", []):
                add_vec3(r, bn, rx=-12 * limp)
            for idx, bn in enumerate(spec.get("mandibles", [])):
                add_vec3(r, bn, rz=(1 if idx == 0 else -1) * 24 * limp)
            for bn in spec["arm_L"]:
                add_vec3(r, bn, rx=-18 * recoil, rz=-10 * limp)
            for bn in spec["arm_R"]:
                add_vec3(r, bn, rx=-18 * recoil, rz=10 * limp)
            for bn in spec.get("blades_L", []) + spec.get("blades_R", []):
                add_vec3(r, bn, rx=16 * limp)
            add_vec3(r, "Bone.009", rx=-30 * fall)
            for idx, bn in enumerate(spec.get("tail", [])[1:]):
                add_vec3(r, bn, rz=(10 + 3 * idx) * limp)

        elif style == "shroom_topple":
            # monster_shroom_warden: dramatic forward topple (verified ~0.50-0.60x!)
            body_rot = (-18 * recoil + 90 * fall, 4 * fall, -8 * fall)
            body_loc = (0.0, 0.06 * base_h * recoil, -0.46 * base_h * fall + 0.03 * base_h * bounce)
            add_vec3(r, "Pelvis", rx=8 * fall)
            add_vec3(r, "Spine", rx=-18 * recoil + 8 * limp, rz=8 * limp)
            add_vec3(r, "Chest", rx=-14 * recoil + 6 * limp, rz=-10 * limp)
            add_vec3(r, "CapHead", rx=-20 * recoil + 12 * limp, rz=14 * limp)
            add_vec3(r, "UpperArm.L", rx=-28 * recoil + 8 * limp, rz=-28 * limp)
            add_vec3(r, "Forearm.L", rx=20 * limp)
            add_vec3(r, "UpperArm.R", rx=-26 * recoil + 8 * limp, rz=28 * limp)
            add_vec3(r, "Forearm.R", rx=20 * limp)
            add_vec3(r, "Coat.L", rx=10 * limp, rz=-18 * limp)
            add_vec3(r, "Coat.R", rx=10 * limp, rz=18 * limp)
            add_vec3(r, "Thigh.L", rx=-14 * fall)
            add_vec3(r, "Shin.L", rx=18 * fall)
            add_vec3(r, "Thigh.R", rx=-12 * fall)
            add_vec3(r, "Shin.R", rx=16 * fall)

        elif style == "scorpion_curl":
            # monster_photon_scorpion: flat belly collapse + tail laid flat + legs splayed (verified <=0.61x!)
            body_rot = (-12 * recoil, 0.0, 0.0)
            body_loc = (0.0, 0.04 * base_h * recoil, -0.26 * base_h * fall + 0.02 * base_h * bounce)
            add_vec3(r, "Thorax", rx=-14 * recoil, rz=4 * limp)
            add_vec3(r, "Head", rz=10 * limp)
            add_vec3(r, "Pincer1.L", rx=-20 * recoil + 55 * limp)
            add_vec3(r, "Pincer2.L", rz=20 * limp)
            add_vec3(r, "Pincer1.R", rx=-20 * recoil + 55 * limp)
            add_vec3(r, "Pincer2.R", rz=-20 * limp)
            add_vec3(r, "Tail1", rx=-14 * recoil + 90 * limp)
            for idx, bn in enumerate(spec["tail"][1:]):
                add_vec3(r, bn, ry=(6 + 2 * idx) * limp)
            add_vec3(r, "LegsFront.L", ry=55 * limp)
            add_vec3(r, "LegsBack.L", ry=55 * limp)
            add_vec3(r, "LegsFront.R", ry=-55 * limp)
            add_vec3(r, "LegsBack.R", ry=-55 * limp)

        elif style == "arachnid_curl":
            # monster_shadow_inquisitor: flat belly collapse + femurs splayed + arms/tail curled (verified 0.539x!)
            body_rot = (-10 * recoil + 2 * fall, 1 * fall, -6 * fall)
            body_loc = (0.0, 0.04 * base_h * recoil, -0.32 * base_h * fall + 0.02 * base_h * bounce)
            add_vec3(r, "Bone.001", rx=-14 * recoil - 70 * fall, rz=8 * limp)
            add_vec3(r, "Bone.002", rz=14 * limp)
            for bn in spec["mandibles_L"]:
                add_vec3(r, bn, rz=26 * limp)
            for bn in spec["mandibles_R"]:
                add_vec3(r, bn, rz=-26 * limp)
            add_vec3(r, "Bone.005", rx=-40 * fall, rz=-16 * limp)
            add_vec3(r, "Bone.048", rx=-40 * fall, rz=16 * limp)
            for bn in ["Bone.006", "Bone.007", "Bone.049", "Bone.050"]:
                add_vec3(r, bn, rz=14 * limp)
            add_vec3(r, "Bone.010", rx=45 * fall)
            add_vec3(r, "Bone.011", rz=18 * limp)
            # Splay proximal femurs upward so belly drops flat to the ground!
            for bn in ("Bone.013", "Bone.022"):
                add_vec3(r, bn, ry=-55 * fall)
            for bn in ("Bone.031", "Bone.040"):
                add_vec3(r, bn, ry=55 * fall)
            for bn in ("Bone.014", "Bone.023", "Bone.032", "Bone.041"):
                add_vec3(r, bn, rz=10 * limp)

        elif style == "quad_side_fall":
            # monster_slag_hound: flat belly/chin drop + splayed legs (verified 0.632x!)
            body_rot = (-10 * recoil + 2 * fall, 1 * fall, -6 * fall)
            body_loc = (0.0, 0.06 * base_h * recoil, -0.34 * base_h * fall + 0.02 * base_h * bounce)
            add_vec3(r, "Bone", rx=-16 * recoil - 30 * fall, rz=12 * limp)
            add_vec3(r, "Bone.001", rx=40 * fall, rz=14 * limp)
            add_vec3(r, "Bone.002", rx=30 * recoil + 28 * limp)
            for bn in spec["spine"]:
                add_vec3(r, bn, rz=8 * limp)
            for idx, bn in enumerate(spec["tail"]):
                add_vec3(r, bn, rz=(16 + 5 * idx) * limp)
            for bn in ("Bone.010", "Bone.012"):
                add_vec3(r, bn, ry=-80 * fall)
            for bn in ("Bone.016", "Bone.018"):
                add_vec3(r, bn, ry=80 * fall)
            for bn in ("Bone.011", "Bone.013", "Bone.017", "Bone.019"):
                add_vec3(r, bn, rz=10 * limp)

        elif style == "beetle_roll":
            # monster_void_beetle: neck folded flat forward onto belly (verified 0.547x!)
            body_rot = (-10 * recoil + 2 * fall, 2 * fall, 6 * fall)
            body_loc = (0.0, 0.04 * base_h * recoil, -0.18 * base_h * fall + 0.02 * base_h * bounce)
            add_vec3(r, "Bone.007", rx=-32 * fall)
            add_vec3(r, "Bone.008", rx=-14 * recoil - 80 * fall, rz=8 * limp)
            for idx, bn in enumerate(spec["abdomen"][1:]):
                add_vec3(r, bn, rx=8 * limp, rz=8 * limp)
            for idx, bn in enumerate(spec["neck"][1:]):
                add_vec3(r, bn, rz=(6 + 2 * idx) * limp)
            for bn in spec["head"]:
                add_vec3(r, bn, rz=14 * limp)
            for bn in spec["arm_top_L"] + spec["arm_mid_L"] + spec["arm_low_L"]:
                add_vec3(r, bn, rz=-10 * limp)
            for bn in spec["arm_top_R"] + spec["arm_mid_R"] + spec["arm_low_R"]:
                add_vec3(r, bn, rz=10 * limp)
            for idx, bn in enumerate(spec["legs_all"]):
                sgn = -1.0 if idx % 4 < 2 else 1.0
                add_vec3(r, bn, ry=sgn * 14 * limp)

        return r, body_rot, body_loc, None, None

    return ev


# ---------------------------------------------------------------------------
# Surgical .meta Updater (NEVER alters guid!)
# ---------------------------------------------------------------------------

def update_idle_meta(meta_path: Path, last_frame: int) -> str:
    txt = meta_path.read_text(encoding="utf-8")
    m_guid = re.search(r"guid:\s*(\S+)", txt)
    if not m_guid:
        raise RuntimeError(f"Missing guid in {meta_path}")
    guid = m_guid.group(1)

    def sub_once(pattern: str, repl: str, s: str) -> str:
        s2, n = re.subn(pattern, repl, s, count=1, flags=re.MULTILINE)
        if n != 1:
            raise RuntimeError(f"Failed surgical meta edit ({pattern}) in {meta_path}")
        return s2

    txt = sub_once(r"^(\s*firstFrame:\s*)\S+", r"\g<1>0", txt)
    txt = sub_once(r"^(\s*lastFrame:\s*)\S+", rf"\g<1>{last_frame - 1}", txt)
    txt = sub_once(r"^(\s*wrapMode:\s*)\S+", r"\g<1>2", txt)
    txt = sub_once(r"^(\s*loop:\s*)\S+", r"\g<1>1", txt)
    txt = sub_once(r"^(\s*loopTime:\s*)\S+", r"\g<1>1", txt)
    meta_path.write_text(txt, encoding="utf-8")
    return guid


# ---------------------------------------------------------------------------
# Export & Authoring Pipeline
# ---------------------------------------------------------------------------

def reset_scene() -> None:
    bpy.ops.wm.read_factory_settings(use_empty=True)


def get_model_path(mid: str) -> Path:
    if mid == "monster_besta_crosta":
        return KHARDUN_DIR / f"{mid}.fbx"
    return MODELS_DIR / f"{mid}.fbx"


def find_arm_action(arm_name: str, suffix: str) -> Optional[bpy.types.Action]:
    target = f"{arm_name}|{suffix}"
    for a in bpy.data.actions:
        if a.name == target:
            return a
    for a in bpy.data.actions:
        if a.name.startswith(arm_name + "|") and a.name.endswith("|" + suffix):
            return a
    return None


def clone_action(src: bpy.types.Action, new_name: str) -> bpy.types.Action:
    dst = src.copy()
    dst.name = new_name
    dst.use_fake_user = True
    return dst


def get_source_model_path(mid: str) -> Path:
    """Prefers pristine backup in /tmp/a2_bak/models/ or /tmp/a2_head_bak/ when authoring so reruns are 100% idempotent."""
    for bak_dir in (Path("/tmp/a2_bak/models"), Path("/tmp/a2_head_bak")):
        bak = bak_dir / f"{mid}.fbx"
        if mid in PACK2_IDS and bak.exists():
            return bak
    return get_model_path(mid)


def disconnect_loc_animated_bones(arm: bpy.types.Object, action: bpy.types.Action) -> List[str]:
    """Unlocks use_connect on bones that have non-zero location animation in Walk (e.g. shroom Pelvis bob)."""
    movers = set()
    for fc in action.fcurves:
        if fc.data_path.endswith(".location") and "pose.bones[" in fc.data_path:
            vals = [kp.co[1] for kp in fc.keyframe_points]
            if vals and (max(abs(v) for v in vals) > 1e-4):
                bn = fc.data_path.split('["', 1)[1].split('"]', 1)[0]
                if bn in arm.data.bones and arm.data.bones[bn].use_connect:
                    movers.add(bn)
    if not movers:
        return []
    bpy.ops.object.select_all(action="DESELECT")
    arm.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode="EDIT")
    for bn in movers:
        arm.data.edit_bones[bn].use_connect = False
    bpy.ops.object.mode_set(mode="OBJECT")
    return sorted(movers)


def reset_pose_to_rest(arm: bpy.types.Object) -> None:
    for pb in arm.pose.bones:
        pb.location = (0.0, 0.0, 0.0)
        pb.rotation_mode = "QUATERNION"
        pb.rotation_quaternion = (1.0, 0.0, 0.0, 0.0)
        pb.scale = (1.0, 1.0, 1.0)


def author_idle_for(mid: str, spec: Dict[str, Any]) -> Dict[str, Any]:
    """Builds, auto-calibrates, and exports skeleton-only Idle_Authored_<mid>.fbx + surgical .meta update."""
    reset_scene()
    model_path = get_source_model_path(mid)
    bpy.ops.import_scene.fbx(filepath=str(model_path))
    arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    arm_name = arm.name

    idle_orig = find_arm_action(arm_name, "Idle")
    if idle_orig is None:
        raise RuntimeError(f"{mid}: missing original Idle action!")
    arm.animation_data.action = idle_orig
    f0 = int(round(idle_orig.frame_range[0]))
    bpy.context.scene.frame_set(f0)
    base = capture_base_pose(arm, meshes)

    # Clear NLA tracks and set export fps = 30
    while arm.animation_data.nla_tracks:
        arm.animation_data.nla_tracks.remove(arm.animation_data.nla_tracks[0])

    idle_frames = spec["idle_frames"]
    bpy.context.scene.render.fps = 30
    bpy.context.scene.frame_start = 1
    bpy.context.scene.frame_end = idle_frames

    raw_ev = make_idle_eval(mid, spec, base["base_h"])

    # Auto-calibrate amplitude factor (track best candidate, never regress to an oscillating mb=0!)
    amp_scale = 1.0
    best_metrics = None
    best_act = None
    best_score = -1e9
    best_scale = 1.0
    for attempt in range(8):
        def scaled_ev(u: float, _s=amp_scale):
            r, br, bl, piv, locw = raw_ev(u)
            return scale_rot_map(r, _s), (br[0] * _s, br[1] * _s, br[2] * _s), (bl[0] * _s, bl[1] * _s, bl[2] * _s), piv, locw

        act = bake_action(arm, base, meshes, "Scene", idle_frames, scaled_ev, ground_clamp_mode="none", lock_exact_loop=True)
        met = measure_action_on_meshes(arm, act, base["base_verts"], base["base_min_z"], base["base_h"], meshes, samples=24)

        ok_amp = 2.6 <= met["amp_pct"] <= 8.0
        ok_h = abs(met["hmax_pct"]) <= 3.0
        ok_g = max(abs(met["lo_pct"]), abs(met["hi_pct"])) <= 0.6
        ok_mb = met["mb_3"] >= 6
        # Score prioritizes passing ALL hard guards first, then more moving bones and ideal ~5.5% amp
        score = (
            (1000.0 if met["pass_idle"] else 0.0)
            + (200.0 if ok_g else -500.0 * max(abs(met["lo_pct"]), abs(met["hi_pct"])))
            + (150.0 if ok_h else -100.0 * abs(met["hmax_pct"]))
            + (150.0 if ok_amp else -50.0 * max(0.0, met["amp_pct"] - 8.0, 2.6 - met["amp_pct"]))
            + 12.0 * min(met["mb_3"], 20)
            - 2.0 * abs(met["amp_pct"] - 5.5)
        )
        if score > best_score:
            if best_act is not None:
                bpy.data.actions.remove(best_act)
            best_act = act
            best_metrics = met
            best_score = score
            best_scale = amp_scale
        else:
            bpy.data.actions.remove(act)

        if ok_amp and ok_h and ok_g and ok_mb:
            break
        # Compute bounded upper-limit factor (safety ceiling) vs boost
        ceil_ratio = 999.0
        if met["amp_pct"] > 8.0:
            ceil_ratio = min(ceil_ratio, 6.8 / max(0.01, met["amp_pct"]))
        if abs(met["hmax_pct"]) > 3.0:
            ceil_ratio = min(ceil_ratio, 2.4 / max(0.01, abs(met["hmax_pct"])))
        if max(abs(met["lo_pct"]), abs(met["hi_pct"])) > 0.6:
            ceil_ratio = min(ceil_ratio, 0.45 / max(0.01, max(abs(met["lo_pct"]), abs(met["hi_pct"]))))
        if ceil_ratio < 1.0:
            ratio = ceil_ratio
        elif met["mb_3"] < 6:
            ratio = 1.18
        elif met["amp_pct"] < 2.6:
            ratio = min(1.5, 4.5 / max(0.01, met["amp_pct"]))
        else:
            break
        if abs(ratio - 1.0) < 0.02:
            break
        amp_scale *= ratio
    amp_scale = best_scale

    # Export skeleton-only FBX via REST pose + single NLA strip "Scene" (extrapolation="NOTHING"!)
    # This prevents Blender's FBX exporter from baking frame-1 pose into rest bone matrices (critical for besta_crosta!).
    out_fbx = ANIMS_DIR / f"Idle_Authored_{mid}.fbx"
    best_act.name = "Scene"
    arm.animation_data.action = None
    reset_pose_to_rest(arm)
    tr = arm.animation_data.nla_tracks.new()
    tr.name = "Scene"
    st = tr.strips.new(name="Scene", start=1, action=best_act)
    st.action_frame_start = 1.0
    st.action_frame_end = float(idle_frames)
    st.extrapolation = "NOTHING"
    tr.mute = False

    bpy.context.scene.frame_start = 1
    bpy.context.scene.frame_end = idle_frames
    bpy.context.scene.frame_set(0)

    bpy.ops.object.select_all(action="DESELECT")
    arm.select_set(True)
    bpy.context.view_layer.objects.active = arm

    bpy.ops.export_scene.fbx(
        filepath=str(out_fbx),
        use_selection=True,
        object_types={"ARMATURE"},
        add_leaf_bones=False,
        bake_anim=True,
        bake_anim_use_all_bones=True,
        bake_anim_use_nla_strips=True,
        bake_anim_use_all_actions=False,
        bake_anim_force_startend_keying=True,
        bake_anim_step=1.0,
        bake_anim_simplify_factor=0.0,
        apply_scale_options="FBX_SCALE_ALL",
        path_mode="AUTO",
    )

    meta_path = ANIMS_DIR / f"Idle_Authored_{mid}.fbx.meta"
    guid = update_idle_meta(meta_path, idle_frames)
    print(f"[IDLE] {mid:26s} f=1..{idle_frames} s={amp_scale:.2f} mb3={best_metrics['mb_3']:2d} amp={best_metrics['amp_pct']:.2f}% hmax={best_metrics['hmax_pct']:.2f}% g=[{best_metrics['lo_pct']:.3f},{best_metrics['hi_pct']:.3f}]% dev={best_metrics['dev_pct']:.3f}% loop={best_metrics['loop_pct']:.4f}% guid={guid[:8]}")
    return {"id": mid, "amp_scale": round(amp_scale, 3), "guid": guid, "train_metrics": best_metrics}


def author_model_combat_for(mid: str, spec: Dict[str, Any]) -> Dict[str, Any]:
    """Upgrades Attack, Skill, Hit, Death in Pack-2 model FBX while preserving Idle f0, Walk, meshes, and weapons."""
    reset_scene()
    src_path = get_source_model_path(mid)
    out_path = get_model_path(mid)
    bpy.ops.import_scene.fbx(filepath=str(src_path))
    arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    arm_name = arm.name
    native_fps = int(round(bpy.context.scene.render.fps)) or 24

    idle_orig = find_arm_action(arm_name, "Idle")
    walk_orig = find_arm_action(arm_name, "Walk")
    if idle_orig is None or walk_orig is None:
        raise RuntimeError(f"{mid}: missing Idle or Walk!")

    # Unlock connected bones that carry location curves in original Walk (e.g. shroom Pelvis bob)
    disconnected = disconnect_loc_animated_bones(arm, walk_orig)
    if disconnected:
        print(f"  [{mid}] unlocked use_connect on Walk loc movers: {disconnected}")

    # Clone Idle & Walk verbatim so we NEVER mutate their keyframes
    act_idle = clone_action(idle_orig, "Idle")
    act_walk = clone_action(walk_orig, "Walk")

    # Capture base pose at EXACT Idle frame 0 (rigged meshes only so static weapon props don't skew floor clamping!)
    rig_meshes = [m for m in meshes if m.parent is arm] or meshes
    arm.animation_data.action = idle_orig
    bpy.context.scene.frame_set(int(round(idle_orig.frame_range[0])))
    base = capture_base_pose(arm, rig_meshes)

    # Clear NLA tracks and constant dummy actions on static meshes
    while arm.animation_data.nla_tracks:
        arm.animation_data.nla_tracks.remove(arm.animation_data.nla_tracks[0])
    for m in meshes:
        if m.animation_data:
            m.animation_data_clear()

    # Author new Attack, Skill, Hit, Death (preserving exact Armature object location/rot/scale + bone scales!)
    bpy.context.scene.render.fps = native_fps
    act_attack = bake_action(arm, base, rig_meshes, "Attack", spec["attack_frames"], make_attack_eval(mid, spec, base["base_h"]), ground_clamp_mode="floor_min", lock_exact_loop=True, preserve_obj_xform=True)
    act_skill = bake_action(arm, base, rig_meshes, "Skill", spec["skill_frames"], make_skill_eval(mid, spec, base["base_h"]), ground_clamp_mode="floor_min", lock_exact_loop=True, preserve_obj_xform=True)
    act_hit = bake_action(arm, base, rig_meshes, "Hit", spec["hit_frames"], make_hit_eval(mid, spec, base["base_h"]), ground_clamp_mode="floor_min", lock_exact_loop=True, preserve_obj_xform=True)
    act_death = bake_action(arm, base, rig_meshes, "Death", spec["death_frames"], make_death_eval(mid, spec, base["base_h"]), ground_clamp_mode="floor_pin", lock_exact_loop=False, preserve_obj_xform=True)

    # Remove old imported actions so FBX stays clean
    keep_acts = {act_idle, act_walk, act_attack, act_skill, act_hit, act_death}
    for a in list(bpy.data.actions):
        if a not in keep_acts:
            bpy.data.actions.remove(a)

    # Push all 6 actions onto NLA tracks with exact clip names, pose reset to REST at frame 0!
    arm.animation_data.action = None
    reset_pose_to_rest(arm)
    arm.location = base["arm_loc"].copy()
    arm.rotation_mode = base["arm_rot_mode"]
    arm.rotation_euler = base["arm_rot"].copy()
    arm.scale = base["arm_scale"].copy()
    for clip_name, act in [
        ("Idle", act_idle),
        ("Walk", act_walk),
        ("Attack", act_attack),
        ("Skill", act_skill),
        ("Hit", act_hit),
        ("Death", act_death),
    ]:
        f0 = int(round(act.frame_range[0]))
        tr = arm.animation_data.nla_tracks.new()
        tr.name = clip_name
        strip = tr.strips.new(name=clip_name, start=f0, action=act)
        strip.action_frame_start = act.frame_range[0]
        strip.action_frame_end = act.frame_range[1]
        strip.extrapolation = "NOTHING"
        tr.mute = False

    bpy.context.scene.frame_set(0)

    # Select armature + ALL meshes (exact names, vertex counts, and static weapon transforms!)
    bpy.ops.object.select_all(action="DESELECT")
    arm.select_set(True)
    for m in meshes:
        m.select_set(True)
    bpy.context.view_layer.objects.active = arm

    bpy.ops.export_scene.fbx(
        filepath=str(out_path),
        use_selection=True,
        object_types={"ARMATURE", "MESH"},
        use_mesh_modifiers=False,
        add_leaf_bones=False,
        primary_bone_axis="Y",
        secondary_bone_axis="X",
        bake_anim=True,
        bake_anim_use_all_bones=True,
        bake_anim_use_nla_strips=True,
        bake_anim_use_all_actions=False,
        bake_anim_force_startend_keying=True,
        bake_anim_step=1.0,
        bake_anim_simplify_factor=0.0,
        apply_scale_options="FBX_SCALE_ALL",
        path_mode="AUTO",
    )
    print(f"[MODEL] {mid:26s} exported {out_path.stat().st_size // 1024}KB (6 clips, fps={native_fps})")
    return {"id": mid, "size_kb": round(out_path.stat().st_size / 1024.0, 1), "fps": native_fps}


# ---------------------------------------------------------------------------
# Full Independent Verification (re-imports every exported FBX in clean scene!)
# ---------------------------------------------------------------------------

def snapshot_walk_and_idle0(mid: str) -> Optional[Dict[str, Any]]:
    bak = None
    for d in (Path("/tmp/a2_bak/models"), Path("/tmp/a2_head_bak")):
        cand = d / f"{mid}.fbx"
        if cand.exists():
            bak = cand
            break
    if bak is None:
        return None
    reset_scene()
    bpy.ops.import_scene.fbx(filepath=str(bak))
    arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
    walk = find_arm_action(arm.name, "Walk")
    idle = find_arm_action(arm.name, "Idle")
    arm.animation_data.action = walk
    wf0, wf1 = int(round(walk.frame_range[0])), int(round(walk.frame_range[1]))
    walk_frames = {}
    for f in range(wf0, wf1 + 1):
        bpy.context.scene.frame_set(f)
        walk_frames[f - wf0] = {
            pb.name: (pb.rotation_quaternion.copy(), pb.location.copy())
            for pb in arm.pose.bones
        }
    arm.animation_data.action = idle
    bpy.context.scene.frame_set(int(round(idle.frame_range[0])))
    idle0 = {
        pb.name: (pb.rotation_quaternion.copy(), pb.location.copy())
        for pb in arm.pose.bones
    }
    return {"walk_len": wf1 - wf0, "walk": walk_frames, "idle0": idle0}


def verify_all(target_ids: List[str]) -> Dict[str, Any]:
    baseline = json.loads(BASELINE_INSPECT_PATH.read_text()) if BASELINE_INSPECT_PATH.exists() else {}
    orig_guids = json.loads(ORIG_GUIDS_PATH.read_text()) if ORIG_GUIDS_PATH.exists() else {}

    report: Dict[str, Any] = {"models": {}, "idles": {}, "all_passed": True}

    for mid in target_ids:
        orig_curves = snapshot_walk_and_idle0(mid) if mid in PACK2_IDS else None

        # 1. Verify model FBX (only Pack-2 models were edited)
        model_path = get_model_path(mid)
        base_info = baseline.get(mid, {})
        reset_scene()
        bpy.ops.import_scene.fbx(filepath=str(model_path))
        arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
        meshes = [o for o in bpy.data.objects if o.type == "MESH"]

        # Vertex count & weapon check
        vert_map = {m.name: len(m.data.vertices) for m in meshes}
        base_vert_map = {m["name"]: m["verts"] for m in base_info.get("meshes", [])}
        verts_ok = (vert_map == base_vert_map)
        weapon_ok = True
        if mid in EMBEDDED_WEAPONS:
            wname = EMBEDDED_WEAPONS[mid]
            wo = next((m for m in meshes if m.name == wname), None)
            bm = next((m for m in base_info.get("meshes", []) if m["name"] == wname), None)
            if wo is None or bm is None or len(wo.data.vertices) != bm["verts"] or wo.parent is not None:
                weapon_ok = False
            else:
                loc_diff = max(abs(wo.location[i] - bm["loc"][i]) for i in range(3))
                if loc_diff > 1e-3:
                    weapon_ok = False

        # Meta GUID check
        model_meta_key = str(model_path.relative_to(REPO)) + ".meta"
        meta_guid_ok = True
        if model_meta_key in orig_guids:
            cur_g = re.search(r"guid:\s*(\S+)", (REPO / model_meta_key).read_text()).group(1)
            meta_guid_ok = (cur_g == orig_guids[model_meta_key])

        # Capture Idle f0 base vertices
        idle_act = find_arm_action(arm.name, "Idle")
        arm.animation_data.action = idle_act
        bpy.context.scene.frame_set(int(round(idle_act.frame_range[0])))
        dg = bpy.context.evaluated_depsgraph_get()
        v_base, bmin, bmax = eval_world_verts(meshes, dg)
        base_h = max(1e-5, bmax - bmin)

        clips_rep = {}
        walk_max_rot = 0.0
        walk_max_loc = 0.0
        idle0_max_rot = 0.0
        if mid in PACK2_IDS:
            # Exact Walk & Idle f0 diff vs original backup
            if orig_curves is not None:
                wact = find_arm_action(arm.name, "Walk")
                if wact is not None:
                    arm.animation_data.action = wact
                    wf0 = int(round(wact.frame_range[0]))
                    for idx in range(orig_curves["walk_len"] + 1):
                        bpy.context.scene.frame_set(wf0 + idx)
                        for pb in arm.pose.bones:
                            oq, ol = orig_curves["walk"][idx][pb.name]
                            walk_max_rot = max(walk_max_rot, math.degrees(oq.rotation_difference(pb.rotation_quaternion).angle))
                            walk_max_loc = max(walk_max_loc, (ol - pb.location).length)
                arm.animation_data.action = idle_act
                bpy.context.scene.frame_set(int(round(idle_act.frame_range[0])))
                for pb in arm.pose.bones:
                    oq, _ = orig_curves["idle0"][pb.name]
                    idle0_max_rot = max(idle0_max_rot, math.degrees(oq.rotation_difference(pb.rotation_quaternion).angle))

            for cname in ("Idle", "Walk", "Attack", "Skill", "Hit", "Death"):
                cact = find_arm_action(arm.name, cname)
                if cact is None:
                    clips_rep[cname] = {"missing": True}
                    report["all_passed"] = False
                    continue
                cm = measure_action_on_meshes(arm, cact, v_base, bmin, base_h, meshes, samples=24)
                clips_rep[cname] = {
                    "name": cact.name, "len": cm["len"], "f0": cm["f0"], "f1": cm["f1"],
                    "mb_3": cm["mb_3"], "lr_deg": cm["lr_deg"], "ll": cm["ll"],
                    "lo_pct": cm["lo_pct"], "hi_pct": cm["hi_pct"], "hmin_pct": cm["hmin_pct"],
                    "top_rot": cm["top_rot"][:6],
                }
            walk_orig_len = next((v["len"] for k, v in base_info.get("actions", {}).items() if k.endswith("|Walk")), None)
            walk_ok = (walk_orig_len is None or clips_rep["Walk"]["len"] == walk_orig_len) and walk_max_rot < 0.05 and walk_max_loc < 1e-3
            idle0_ok = idle0_max_rot < 0.05
            atk_ok = clips_rep["Attack"]["lr_deg"] < 0.05 and clips_rep["Attack"]["mb_3"] >= 6
            skl_ok = clips_rep["Skill"]["lr_deg"] < 0.05 and clips_rep["Skill"]["mb_3"] >= 6
            hit_ok = clips_rep["Hit"]["lr_deg"] < 0.05 and clips_rep["Hit"]["mb_3"] >= 6 and 16 <= clips_rep["Hit"]["len"] <= 18
            dth_ok = clips_rep["Death"]["mb_3"] >= 10 and 36 <= clips_rep["Death"]["len"] <= 48
            model_ok = verts_ok and weapon_ok and meta_guid_ok and walk_ok and idle0_ok and atk_ok and skl_ok and hit_ok and dth_ok
            if not model_ok:
                report["all_passed"] = False
            report["models"][mid] = {
                "ok": model_ok, "verts_ok": verts_ok, "weapon_ok": weapon_ok,
                "meta_guid_ok": meta_guid_ok, "walk_ok": walk_ok, "idle0_ok": idle0_ok,
                "walk_max_rot_deg": round(walk_max_rot, 4),
                "walk_max_loc": round(walk_max_loc, 5),
                "idle0_max_rot_deg": round(idle0_max_rot, 4),
                "atk_ok": atk_ok, "skl_ok": skl_ok, "hit_ok": hit_ok, "dth_ok": dth_ok,
                "clips": clips_rep,
            }

        # 2. Verify Idle_Authored_<mid>.fbx against LIVE model FBX
        idle_path = ANIMS_DIR / f"Idle_Authored_{mid}.fbx"
        idle_meta_path = ANIMS_DIR / f"Idle_Authored_{mid}.fbx.meta"
        idle_meta_txt = idle_meta_path.read_text()
        idle_guid_ok = True
        idle_meta_key = str(idle_meta_path.relative_to(REPO))
        if idle_meta_key in orig_guids:
            cur_ig = re.search(r"guid:\s*(\S+)", idle_meta_txt).group(1)
            idle_guid_ok = (cur_ig == orig_guids[idle_meta_key])
        loop_time_val = re.search(r"loopTime:\s*(\S+)", idle_meta_txt).group(1)
        wrap_val = re.search(r"wrapMode:\s*(\S+)", idle_meta_txt).group(1)
        mf0 = int(re.search(r"firstFrame:\s*(\S+)", idle_meta_txt).group(1))
        mf1 = int(re.search(r"lastFrame:\s*(\S+)", idle_meta_txt).group(1))

        existing_acts = set(bpy.data.actions)
        existing_arms = set(o for o in bpy.data.objects if o.type == "ARMATURE")
        existing_meshes = set(o for o in bpy.data.objects if o.type == "MESH")
        bpy.ops.import_scene.fbx(filepath=str(idle_path))
        new_arms = [o for o in bpy.data.objects if o.type == "ARMATURE" and o not in existing_arms]
        new_meshes = [o for o in bpy.data.objects if o.type == "MESH" and o not in existing_meshes]
        new_acts = [a for a in bpy.data.actions if a not in existing_acts]
        ia_arm = new_arms[0]
        ia_act = next(a for a in new_acts if len(a.fcurves) > 20)
        bones_match = set(b.name for b in ia_arm.data.bones) == set(b.name for b in arm.data.bones)
        skel_only = (len(new_meshes) == 0)

        # Apply ia_act onto LIVE model armature & simulate MonsterAuthoredIdleTests.cs
        im = measure_action_on_meshes(arm, ia_act, v_base, bmin, base_h, meshes, samples=24)
        frames_ok = (mf0 == 0 and mf1 == im["len"])
        idle_ok = im["pass_idle"] and skel_only and bones_match and idle_guid_ok and loop_time_val == "1" and wrap_val == "2" and frames_ok
        if not idle_ok:
            report["all_passed"] = False

        report["idles"][mid] = {
            "ok": idle_ok, "skel_only": skel_only, "bones_match": bones_match,
            "guid_ok": idle_guid_ok, "loopTime": loop_time_val, "wrapMode": wrap_val,
            "meta_frames": [mf0, mf1], "frames_ok": frames_ok,
            "act_name": ia_act.name, "metrics": im,
        }
        status = "PASS" if (idle_ok and (mid not in PACK2_IDS or report["models"][mid]["ok"])) else "FAIL"
        mstr = ""
        if mid in PACK2_IDS:
            mc = report["models"][mid]["clips"]
            mstr = f" | W({walk_max_rot:.3f}d/{walk_max_loc:.4f}) I0({idle0_max_rot:.3f}d) A(mb={mc['Attack']['mb_3']},lr={mc['Attack']['lr_deg']:.2f}) S(mb={mc['Skill']['mb_3']},lr={mc['Skill']['lr_deg']:.2f}) H(l={mc['Hit']['len']},mb={mc['Hit']['mb_3']},lr={mc['Hit']['lr_deg']:.2f}) D(l={mc['Death']['len']},mb={mc['Death']['mb_3']})"
        print(f"[{status}] {mid:26s} IA(mb={im['mb_3']:2d},amp={im['amp_pct']:.2f}%,h={im['hmax_pct']:.2f}%,g=[{im['lo_pct']:.3f},{im['hi_pct']:.3f}]%,dev={im['dev_pct']:.3f}%,lp={im['loop_pct']:.4f}%){mstr}")

    OUT_REPORT_PATH.write_text(json.dumps(report, indent=2))
    print(f"SAVED {OUT_REPORT_PATH} | ALL_PASSED={report['all_passed']}")
    return report


def main() -> None:
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    verify_only = "--verify-only" in argv
    idles_only = "--idles-only" in argv
    models_only = "--models-only" in argv
    only_ids = None
    if "--only" in argv:
        idx = argv.index("--only")
        only_ids = [x.strip() for x in argv[idx + 1].split(",") if x.strip()]

    target_ids = only_ids if only_ids else ALL_IDLE_IDS
    if not verify_only:
        for mid in target_ids:
            if mid not in SPECS:
                raise RuntimeError(f"Unknown monster id: {mid}")
            spec = SPECS[mid]
            if not models_only:
                author_idle_for(mid, spec)
            if (not idles_only) and mid in PACK2_IDS:
                author_model_combat_for(mid, spec)

    report = verify_all(target_ids)
    if not report["all_passed"]:
        print("WARNING: Some checks did not pass! See /tmp/anim_audit_a2.json")
        sys.exit(2)


if __name__ == "__main__":
    main()
