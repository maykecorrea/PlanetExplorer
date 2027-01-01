#!/usr/bin/env python3
"""
Rig, skin, animate (Idle/Run/Fly Legacy loops), export, patch .fbx.meta,
re-import verify, and render a visual QA contact sheet for the first 7 mounts:

  1. mount_anu_solaris_skiff   (Winged HoverVehicle / SolarisClockwork)
  2. mount_anu_draco_seraph    (Winged BioCyber / FrostSeraphDragon)
  3. mount_nebula_pegasus      (Winged BioCyber / CosmicManta)
  4. mount_cosmic_macaw        (Winged BioCyber / CosmicMacaw)
  5. mount_capy_serafim        (Winged BioCyber / CapySerafim)
  6. mount_anu_zephyr_speeder  (Wingless HoverVehicle / AntiGravSpeeder)
  7. mount_void_prism_drill    (Wingless HoverVehicle / VoidPrismDrill)

Usage (headless Blender 4.0.2, stripping pyenv shims so Blender uses system numpy):
  env -u PYENV_VERSION -u PYENV_ROOT \
    PATH="$(echo "$PATH" | tr ':' '\\n' | grep -v pyenv | paste -sd:)" \
    /usr/bin/blender --background --python BlenderSource/Scripts/rig_animate_mounts_part1.py
"""

from __future__ import annotations

import argparse
import hashlib
import math
import os
import re
import struct
import sys
from collections import deque
from pathlib import Path
from typing import Callable, Dict, List, Optional, Sequence, Tuple

import bmesh
import bpy
from mathutils import Euler, Matrix, Quaternion, Vector

REPO_ROOT = Path(__file__).resolve().parents[2]
MODELS_DIR = REPO_ROOT / "Game" / "Assets" / "Resources" / "Models" / "Mounts"
TEX_DIR = REPO_ROOT / "Game" / "Assets" / "Resources" / "Textures" / "Mounts"
QA_DIR = Path(
    os.environ.get(
        "MOUNT_RIG_QA_DIR",
        "/home/antigravity/.gemini/jetski/brain/v1/default/jetski_remote_agents_3p_devbox/983b108c-e908-451b-a069-fa2ba65ec636",
    )
)
QA_SHEET_PATH = Path(os.environ.get("MOUNT_RIG_QA_SHEET", str(QA_DIR / "mounts_rig_part1_qa.png")))
SCRATCH_DIR = Path("/tmp/mounts_rig_part1_qa")

FPS = 30
CLIP_SPECS: List[Tuple[str, int, int]] = [
    ("Idle", 1, 61),  # 2.00 s loop
    ("Run", 1, 31),   # 1.00 s loop
    ("Fly", 1, 41),   # 1.33 s loop
]

MOUNTS: List[str] = [
    "mount_anu_solaris_skiff",
    "mount_anu_draco_seraph",
    "mount_nebula_pegasus",
    "mount_cosmic_macaw",
    "mount_capy_serafim",
    "mount_anu_zephyr_speeder",
    "mount_void_prism_drill",
]


# ---------------------------------------------------------------------------
# Math & Spatial Helpers
# ---------------------------------------------------------------------------

def clamp(x: float, lo: float = 0.0, hi: float = 1.0) -> float:
    return lo if x < lo else (hi if x > hi else x)


def smoothstep(e0: float, e1: float, x: float) -> float:
    if abs(e1 - e0) < 1e-8:
        return 1.0 if x >= e1 else 0.0
    t = clamp((x - e0) / (e1 - e0), 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def seg_t_dist(p: Vector, a: Vector, b: Vector) -> Tuple[float, float]:
    ab = b - a
    len_sq = ab.length_squared
    if len_sq < 1e-10:
        return 0.0, (p - a).length
    t = clamp((p - a).dot(ab) / len_sq, 0.0, 1.0)
    proj = a + ab * t
    return t, (p - proj).length


def normalize_top4(raw: Dict[str, float]) -> List[Tuple[str, float]]:
    items = [(k, max(0.0, float(v))) for k, v in raw.items() if v > 1e-5]
    if not items:
        return []
    items.sort(key=lambda kv: kv[1], reverse=True)
    items = items[:4]
    s = sum(v for _, v in items)
    if s <= 1e-8:
        return []
    return [(k, v / s) for k, v in items if v / s >= 0.001]


def renormalize(items: List[Tuple[str, float]]) -> List[Tuple[str, float]]:
    s = sum(v for _, v in items)
    if s <= 1e-8:
        return items
    return [(k, v / s) for k, v in items]


def rot_xyz_deg(rx: float = 0.0, ry: float = 0.0, rz: float = 0.0) -> Matrix:
    """Right-handed Armature-space rotation matrix (Blender Z-up, nose -Y, left +X).
    +rx pitches nose (-Y) DOWN (dive) and swings legs (-Z) BACK (+Y).
    -rx pitches nose (-Y) UP (climb) and swings legs (-Z) FORWARD (-Y).
    -ry flaps Left (+X) wing UP; +ry flaps Right (-X) wing UP.
    +rz yaws nose (-Y) toward +X (Left).
    """
    return Euler((math.radians(rx), math.radians(ry), math.radians(rz)), "XYZ").to_matrix()


def wing_arm_rot(side: float, up_deg: float, sweep_back_deg: float = 0.0, pitch_le_up_deg: float = 0.0) -> Matrix:
    """side = +1.0 for Left (+X), -1.0 for Right (-X)."""
    # Roll around Y: -side * up_deg lifts outer wing (+X/-X) upward (+Z).
    ry = -side * up_deg
    # Yaw around Z: +side * sweep_back_deg sweeps outer wingtip (+X/-X) backward (+Y).
    rz = side * sweep_back_deg
    # Pitch around X: -pitch_le_up_deg lifts leading edge (-Y) upward (+Z).
    rx = -pitch_le_up_deg
    return rot_xyz_deg(rx, ry, rz)


# ---------------------------------------------------------------------------
# Mesh Cleanup & Island Detection
# ---------------------------------------------------------------------------

def strip_loose_vertices(obj: bpy.types.Object) -> Tuple[int, int, int]:
    """Remove all vertices not referenced by any polygon while preserving faces, UVs, and smoothing."""
    me = obj.data
    total_before = len(me.vertices)
    bm = bmesh.new()
    bm.from_mesh(me)
    loose = [v for v in bm.verts if not v.link_faces]
    loose_count = len(loose)
    if loose_count > 0:
        bmesh.ops.delete(bm, geom=loose, context="VERTS")
    bm.to_mesh(me)
    bm.free()
    me.update()
    total_after = len(me.vertices)
    return total_before, total_after, loose_count


def count_tris(me: bpy.types.Mesh) -> int:
    return sum(max(0, len(p.vertices) - 2) for p in me.polygons)


def detect_welded_island_mask(me: bpy.types.Mesh, pred_fn) -> set:
    """Identify vertex indices belonging to separate geometrically welded islands matching pred_fn.
    Uses dual KDTree distance (matched vs other islands) and verifies zero cross-edges.
    """
    from mathutils.kdtree import KDTree

    bm = bmesh.new()
    bm.from_mesh(me)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.01)
    bm.verts.ensure_lookup_table()
    seen = set()
    matched_pts: List[Vector] = []
    other_pts: List[Vector] = []
    for v in bm.verts:
        if v.index in seen:
            continue
        q = deque([v])
        seen.add(v.index)
        comp = []
        while q:
            u = q.popleft()
            comp.append(u)
            for e in u.link_edges:
                w = e.other_vert(u)
                if w.index not in seen:
                    seen.add(w.index)
                    q.append(w)
        if not comp:
            continue
        xs = [c.co.x for c in comp]
        ys = [c.co.y for c in comp]
        zs = [c.co.z for c in comp]
        is_match = pred_fn(len(comp), min(xs), max(xs), min(ys), max(ys), min(zs), max(zs))
        target = matched_pts if is_match else other_pts
        for c in comp:
            target.append(c.co.copy())
    bm.free()

    if not matched_pts:
        return set()
    if not other_pts:
        return {v.index for v in me.vertices}

    kd_m = KDTree(len(matched_pts))
    for i, pt in enumerate(matched_pts):
        kd_m.insert(pt, i)
    kd_m.balance()

    kd_o = KDTree(len(other_pts))
    for i, pt in enumerate(other_pts):
        kd_o.insert(pt, i)
    kd_o.balance()

    bm_orig = bmesh.new()
    bm_orig.from_mesh(me)
    bm_orig.verts.ensure_lookup_table()
    seen_orig = set()
    result = set()
    for v in bm_orig.verts:
        if v.index in seen_orig:
            continue
        q = deque([v])
        seen_orig.add(v.index)
        comp = []
        votes_m = 0
        while q:
            u = q.popleft()
            comp.append(u.index)
            _, _, dm = kd_m.find(u.co)
            _, _, do = kd_o.find(u.co)
            if dm < do:
                votes_m += 1
            for e in u.link_edges:
                w = e.other_vert(u)
                if w.index not in seen_orig:
                    seen_orig.add(w.index)
                    q.append(w)
        if votes_m * 2 > len(comp):
            result.update(comp)
    bm_orig.free()

    # Guarantee zero original edges cross the boundary (prevent any seam tear)
    cross_edges = sum(1 for e in me.edges if (e.vertices[0] in result) != (e.vertices[1] in result))
    assert cross_edges == 0, f"detect_welded_island_mask left {cross_edges} cross-boundary edges!"
    return result


def get_bbox(me: bpy.types.Mesh) -> Tuple[Vector, Vector]:
    xs = [v.co.x for v in me.vertices]
    ys = [v.co.y for v in me.vertices]
    zs = [v.co.z for v in me.vertices]
    return Vector((min(xs), min(ys), min(zs))), Vector((max(xs), max(ys), max(zs)))


def create_clean_pbr_material(mid: str, for_render: bool = False) -> bpy.types.Material:
    mat_name = f"Mat_{mid}"
    mat = bpy.data.materials.new(mat_name)
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = nt.nodes.get("Principled BSDF")
    if bsdf is None:
        return mat
    if for_render:
        al = TEX_DIR / f"{mid}_albedo.png"
        em = TEX_DIR / f"{mid}_emissive.png"
        if al.exists():
            t = nt.nodes.new("ShaderNodeTexImage")
            t.image = bpy.data.images.load(str(al), check_existing=True)
            nt.links.new(t.outputs["Color"], bsdf.inputs["Base Color"])
        if em.exists():
            t = nt.nodes.new("ShaderNodeTexImage")
            t.image = bpy.data.images.load(str(em), check_existing=True)
            nt.links.new(t.outputs["Color"], bsdf.inputs["Emission Color"])
            bsdf.inputs["Emission Strength"].default_value = 1.25
        bsdf.inputs["Roughness"].default_value = 0.50
    return mat


# ---------------------------------------------------------------------------
# Armature Builder & Skinning Applicator
# ---------------------------------------------------------------------------

def build_armature(
    name: str,
    bone_defs: List[Tuple[str, Tuple[float, float, float], Tuple[float, float, float], Optional[str]]],
) -> bpy.types.Object:
    arm_data = bpy.data.armatures.new(name + "_Data")
    arm_obj = bpy.data.objects.new(name, arm_data)
    bpy.context.scene.collection.objects.link(arm_obj)
    bpy.ops.object.select_all(action="DESELECT")
    arm_obj.select_set(True)
    bpy.context.view_layer.objects.active = arm_obj
    bpy.ops.object.mode_set(mode="EDIT")
    created = {}
    for bname, head, tail, parent_name in bone_defs:
        eb = arm_data.edit_bones.new(bname)
        eb.head = Vector(head)
        hv, tv = Vector(head), Vector(tail)
        if (tv - hv).length < 0.05:
            tv = hv + Vector((0.0, 0.0, 0.15))
        eb.tail = tv
        eb.roll = 0.0
        eb.use_connect = False
        eb.use_deform = True
        if parent_name is not None:
            eb.parent = created[parent_name]
        created[bname] = eb
    bpy.ops.object.mode_set(mode="OBJECT")
    return arm_obj


def apply_skin_weights(
    mesh_obj: bpy.types.Object,
    arm_obj: bpy.types.Object,
    bone_names: List[str],
    weight_fn: Callable[[int, Vector], Dict[str, float]],
    fallback_bone: str,
) -> Dict[str, float]:
    mesh_obj.vertex_groups.clear()
    vgroups = {bn: mesh_obj.vertex_groups.new(name=bn) for bn in bone_names}
    per_bone_vert_count = {bn: 0 for bn in bone_names}
    max_inf = 0
    unweighted = 0
    min_sum, max_sum = 999.0, 0.0

    for v in mesh_obj.data.vertices:
        raw = weight_fn(v.index, v.co)
        top4 = normalize_top4(raw)
        if not top4:
            top4 = [(fallback_bone, 1.0)]
            unweighted += 1
        top4 = renormalize(top4)
        s = sum(w for _, w in top4)
        min_sum = min(min_sum, s)
        max_sum = max(max_sum, s)
        max_inf = max(max_inf, len(top4))
        for bn, w in top4:
            vgroups[bn].add([v.index], w, "REPLACE")
            if w > 0.15:
                per_bone_vert_count[bn] = per_bone_vert_count.get(bn, 0) + 1

    # Remove old armature modifiers if any, parent mesh to armature
    for md in list(mesh_obj.modifiers):
        if md.type == "ARMATURE":
            mesh_obj.modifiers.remove(md)
    mesh_obj.parent = arm_obj
    mesh_obj.matrix_parent_inverse = arm_obj.matrix_world.inverted()
    mod = mesh_obj.modifiers.new(name="Armature", type="ARMATURE")
    mod.object = arm_obj
    mod.use_vertex_groups = True

    return {
        "max_inf": max_inf,
        "fallback_used": unweighted,
        "min_sum": min_sum,
        "max_sum": max_sum,
        "bone_verts": per_bone_vert_count,
    }


def bake_action(
    arm_obj: bpy.types.Object,
    action_name: str,
    f0: int,
    f1: int,
    pose_fn: Callable[[float], Dict[str, Tuple[Optional[Matrix], Optional[Vector]]]],
) -> bpy.types.Action:
    """Bake seamless looping action on frames f0..f1 with LINEAR keys & exact f0 == f1 equality.
    pose_fn(t) receives t in [0.0, 1.0] and returns {bone_name: (R_arm_3x3_or_None, T_arm_vec_or_None)}.
    """
    act = bpy.data.actions.new(name=action_name)
    act.use_fake_user = True
    if not arm_obj.animation_data:
        arm_obj.animation_data_create()
    arm_obj.animation_data.use_nla = False
    arm_obj.animation_data.action = act

    bones = arm_obj.data.bones
    pbones = arm_obj.pose.bones
    rest_rot_inv = {b.name: b.matrix_local.to_3x3().inverted() for b in bones}
    rest_rot = {b.name: b.matrix_local.to_3x3() for b in bones}
    for pb in pbones:
        pb.rotation_mode = "QUATERNION"
        pb.location = Vector((0.0, 0.0, 0.0))
        pb.rotation_quaternion = Quaternion((1.0, 0.0, 0.0, 0.0))
        pb.scale = Vector((1.0, 1.0, 1.0))

    bnames = [b.name for b in bones]
    frames = list(range(f0, f1 + 1))
    n = len(frames)
    loc_buf = {bn: [0.0] * (n * 3) for bn in bnames}
    rot_buf = {bn: [0.0] * (n * 4) for bn in bnames}
    sca_buf = {bn: [1.0] * (n * 3) for bn in bnames}
    prev_q: Dict[str, Optional[Quaternion]] = {bn: None for bn in bnames}

    denom = float(max(1, f1 - f0))
    for i, f in enumerate(frames):
        t = (f - f0) / denom
        # Enforce exact bit-identical start & end sample for seamless loop
        if i == n - 1:
            t = 0.0
        spec = pose_fn(t)
        i3, i4 = i * 3, i * 4
        for bn in bnames:
            r_arm, t_arm = spec.get(bn, (None, None))
            if r_arm is not None:
                local_m = rest_rot_inv[bn] @ r_arm @ rest_rot[bn]
                q = local_m.to_quaternion().normalized()
            else:
                q = Quaternion((1.0, 0.0, 0.0, 0.0))
            if prev_q[bn] is not None and prev_q[bn].dot(q) < 0.0:
                q = -q
            prev_q[bn] = q.copy()
            rot_buf[bn][i4:i4 + 4] = [q.w, q.x, q.y, q.z]

            if t_arm is not None:
                loc_l = rest_rot_inv[bn] @ t_arm
                loc_buf[bn][i3:i3 + 3] = [loc_l.x, loc_l.y, loc_l.z]
            else:
                loc_buf[bn][i3:i3 + 3] = [0.0, 0.0, 0.0]
            sca_buf[bn][i3:i3 + 3] = [1.0, 1.0, 1.0]

    # Write F-Curves directly with foreach_set (ultra fast & deterministic)
    for bn in bnames:
        dp_base = f'pose.bones["{bn}"]'
        for path_suffix, count, buf in (
            ("location", 3, loc_buf[bn]),
            ("rotation_quaternion", 4, rot_buf[bn]),
            ("scale", 3, sca_buf[bn]),
        ):
            dp = f"{dp_base}.{path_suffix}"
            for ch in range(count):
                fc = act.fcurves.new(data_path=dp, index=ch, action_group=bn)
                fc.keyframe_points.add(n)
                co_flat = [0.0] * (n * 2)
                for i, f in enumerate(frames):
                    co_flat[i * 2] = float(f)
                    co_flat[i * 2 + 1] = buf[i * count + ch]
                fc.keyframe_points.foreach_set("co", co_flat)
                for kp in fc.keyframe_points:
                    kp.interpolation = "LINEAR"
                fc.update()

    return act


# ---------------------------------------------------------------------------
# Per-Mount Definitions (Bones, Smooth Regional Weights, Idle/Run/Fly Poses)
# ---------------------------------------------------------------------------

def make_solaris_skiff_rig(me: bpy.types.Mesh):
    bones = [
        ("Root",      (0.0,  0.00, 0.00), (0.0,  0.00, 0.55), None),
        ("Body",      (0.0,  0.00, 0.68), (0.0, -0.78, 0.70), "Root"),
        ("HoverCore", (0.0, -1.15, 0.70), (0.0, -1.86, 0.72), "Body"),
        ("Wing_L_1",  ( 0.42, 0.15, 0.68), ( 0.76, 0.45, 0.72), "Body"),
        ("Wing_L_2",  ( 0.76, 0.45, 0.72), ( 1.06, 0.90, 0.82), "Wing_L_1"),
        ("Wing_R_1",  (-0.42, 0.15, 0.68), (-0.76, 0.45, 0.72), "Body"),
        ("Wing_R_2",  (-0.76, 0.45, 0.72), (-1.06, 0.90, 0.82), "Wing_R_1"),
        ("Rudder",    (0.0,  1.05, 0.94), (0.0,  1.84, 1.32), "Body"),
        ("Thruster",  (0.0,  1.08, 0.66), (0.0,  1.84, 0.66), "Body"),
    ]

    def weights(_vi: int, p: Vector) -> Dict[str, float]:
        x, y, z = p.x, p.y, p.z
        ax = abs(x)
        w: Dict[str, float] = {}
        # Wing sails occupy |x| > 0.36, y in [-0.20, 1.25], z in [0.35, 1.15]
        wing_mask = smoothstep(0.36, 0.56, ax) * smoothstep(-0.22, 0.12, y) * smoothstep(1.30, 1.02, y)
        if wing_mask > 1e-4:
            side = "L" if x >= 0.0 else "R"
            outer = smoothstep(0.62, 0.88, ax)
            w[f"Wing_{side}_1"] = wing_mask * (1.0 - outer)
            w[f"Wing_{side}_2"] = wing_mask * outer

        bow_mask = smoothstep(-1.05, -1.32, y) * (1.0 - wing_mask)
        if bow_mask > 1e-4:
            w["HoverCore"] = bow_mask

        rear_mask = smoothstep(0.96, 1.28, y) * (1.0 - wing_mask)
        if rear_mask > 1e-4:
            rudder_split = smoothstep(0.84, 1.08, z)
            w["Rudder"] = rear_mask * rudder_split
            w["Thruster"] = rear_mask * (1.0 - rudder_split)

        assigned = sum(w.values())
        w["Body"] = max(0.0, 1.0 - assigned)
        return w

    def pose_idle(_t: float):
        # Sleek anti-grav hover poise: runtime HoverVehicleMotionRules owns gentle bob/bank.
        # Body, HoverCore, sails, rudder, and thruster remain dead-level at rest.
        return {}

    def pose_run(_t: float):
        # Subtle static aero-tuck (max deflection ~3.18 deg <= 3.5 deg, zero oscillation).
        return {
            "Wing_L_1": (wing_arm_rot(+1.0, -1.5, 2.8), None),
            "Wing_R_1": (wing_arm_rot(-1.0, -1.5, 2.8), None),
        }

    def pose_fly(t: float):
        tau = 2.0 * math.pi * t
        # Calm glider dihedral with barely perceptible airflow breathing (max deflection ~3.33 deg <= 3.5 deg).
        return {
            "Wing_L_1": (wing_arm_rot(+1.0, 1.8 + 1.0 * math.sin(tau), 1.8), None),
            "Wing_L_2": (wing_arm_rot(+1.0, 0.7 * math.sin(tau - 0.5)), None),
            "Wing_R_1": (wing_arm_rot(-1.0, 1.8 + 1.0 * math.sin(tau), 1.8), None),
            "Wing_R_2": (wing_arm_rot(-1.0, 0.7 * math.sin(tau - 0.5)), None),
            "Rudder": (rot_xyz_deg(0.0, 0.0, 0.6 * math.sin(tau - 0.5)), None),
            "Thruster": (rot_xyz_deg(-1.5, 0.0, 0.0), None),
        }

    return bones, weights, "Body", {"Idle": pose_idle, "Run": pose_run, "Fly": pose_fly}


def make_draco_seraph_rig(me: bpy.types.Mesh):
    bones = [
        ("Root",     (0.0,  0.00, 0.00), (0.0,  0.00, 0.90), None),
        ("Spine",    (0.0, -0.10, 1.08), (0.0, -0.58, 1.22), "Root"),
        ("Chest",    (0.0, -0.58, 1.22), (0.0, -0.92, 1.48), "Spine"),
        ("Neck",     (0.0, -0.88, 1.48), (0.0, -1.26, 1.94), "Chest"),
        ("Head",     (0.0, -1.26, 1.94), (0.0, -1.98, 2.08), "Neck"),
        ("Tail_1",   (0.0,  0.30, 0.98), (0.0,  1.12, 0.58), "Spine"),
        ("Tail_2",   (0.0,  1.12, 0.58), (0.0,  2.05, 0.12), "Tail_1"),
        ("Wing_L_1", ( 0.38, -0.40, 1.38), ( 1.06, -0.02, 1.96), "Chest"),
        ("Wing_L_2", ( 1.06, -0.02, 1.96), ( 1.82,  0.46, 1.56), "Wing_L_1"),
        ("Wing_R_1", (-0.38, -0.40, 1.38), (-1.06, -0.02, 1.96), "Chest"),
        ("Wing_R_2", (-1.06, -0.02, 1.96), (-1.82,  0.46, 1.56), "Wing_R_1"),
        ("Leg_FL",   ( 0.34, -0.72, 0.92), ( 0.36, -0.88, 0.04), "Chest"),
        ("Leg_FR",   (-0.34, -0.72, 0.92), (-0.36, -0.88, 0.04), "Chest"),
        ("Leg_BL",   ( 0.34, -0.22, 0.96), ( 0.36, -0.22, 0.04), "Spine"),
        ("Leg_BR",   (-0.34, -0.22, 0.96), (-0.36, -0.22, 0.04), "Spine"),
    ]

    def weights(_vi: int, p: Vector) -> Dict[str, float]:
        x, y, z = p.x, p.y, p.z
        ax = abs(x)
        w: Dict[str, float] = {}
        # Broad wings sit above z=0.92 near the torso, and ALL outer wing tips (|x|>0.72, y>-1.05) belong to wings;
        # front claws on the ground stay strictly inside |x|<=0.65 and y<-0.80.
        wing_z = max(smoothstep(0.92, 1.18, z), smoothstep(0.70, 0.86, ax) * smoothstep(-1.05, -0.82, y))
        wing_y = max(
            smoothstep(-0.92, -0.58, y) * smoothstep(1.38, 1.00, y),
            smoothstep(0.54, 0.68, ax) * smoothstep(-1.12, -0.88, y),
        )
        wing_mask = smoothstep(0.32, 0.52, ax) * wing_z * wing_y
        if wing_mask > 1e-4:
            side = "L" if x >= 0.0 else "R"
            outer = smoothstep(0.84, 1.18, ax)
            w[f"Wing_{side}_1"] = wing_mask * (1.0 - outer)
            w[f"Wing_{side}_2"] = wing_mask * outer

        non_wing = 1.0 - wing_mask
        if non_wing > 1e-4:
            # Tail chain behind pelvis y > 0.25 and below wing height
            tail_mask = smoothstep(0.26, 0.62, y) * smoothstep(1.35, 0.95, z) * non_wing
            if tail_mask > 1e-4:
                t2 = smoothstep(0.96, 1.38, y)
                w["Tail_1"] = tail_mask * (1.0 - t2)
                w["Tail_2"] = tail_mask * t2

            # Neck & Head in front y < -0.78 and z > 1.20 (central axis only)
            neck_mask = smoothstep(-0.76, -1.04, y) * smoothstep(1.18, 1.52, z) * smoothstep(0.60, 0.42, ax) * non_wing
            if neck_mask > 1e-4:
                head_f = smoothstep(-1.12, -1.42, y) * smoothstep(1.68, 1.92, z)
                w["Neck"] = neck_mask * (1.0 - head_f)
                w["Head"] = neck_mask * head_f

            # Four legs below belly z < 0.98 (center upper sternum stays on Chest; full front claws stay 100% on Leg_FL/FR)
            inner_gate = smoothstep(0.04, 0.10, ax) if z < 0.55 else smoothstep(0.08, 0.22, ax)
            front_gate = 1.0 if z < 0.60 else smoothstep(-1.95, -1.65, y)
            leg_mask = (
                smoothstep(0.98, 0.72, z)
                * smoothstep(0.28, 0.12, y)
                * front_gate
                * inner_gate
                * non_wing
            )
            if leg_mask > 1e-4:
                fb = smoothstep(-0.78, -0.56, y)  # 0=front, 1=back
                lr = 1.0 if x >= 0.0 else 0.0     # clean side split (centerline stays on Chest)
                w["Leg_FL"] = leg_mask * (1.0 - fb) * lr
                w["Leg_FR"] = leg_mask * (1.0 - fb) * (1.0 - lr)
                w["Leg_BL"] = leg_mask * fb * lr
                w["Leg_BR"] = leg_mask * fb * (1.0 - lr)

            rem = max(0.0, 1.0 - sum(w.values()))
            if rem > 1e-4:
                chest_f = smoothstep(-0.18, -0.62, y)
                w["Chest"] = w.get("Chest", 0.0) + rem * chest_f
                w["Spine"] = w.get("Spine", 0.0) + rem * (1.0 - chest_f)
        return w

    def pose_idle(t: float):
        tau = 2.0 * math.pi * t
        br = math.sin(tau)
        return {
            "Spine": (rot_xyz_deg(1.2 * br, 0.0, 0.0), Vector((0.0, 0.0, 0.025 * br))),
            "Chest": (rot_xyz_deg(-2.4 * br, 0.0, 0.0), None),
            "Neck": (rot_xyz_deg(2.0 * math.sin(tau - 0.3), 0.0, 4.0 * math.sin(tau)), None),
            "Head": (rot_xyz_deg(-3.5 * math.sin(tau - 0.6), 0.0, 5.5 * math.sin(tau - 0.2)), None),
            "Tail_1": (rot_xyz_deg(2.0 * br, 0.0, 7.0 * math.sin(tau)), None),
            "Tail_2": (rot_xyz_deg(3.0 * math.sin(tau - 0.6), 0.0, 12.0 * math.sin(tau - 0.7)), None),
            "Wing_L_1": (wing_arm_rot(+1.0, 6.5 * br, 3.0 * math.cos(tau)), None),
            "Wing_L_2": (wing_arm_rot(+1.0, 9.5 * math.sin(tau - 0.5), 2.5 * math.sin(tau - 0.4)), None),
            "Wing_R_1": (wing_arm_rot(-1.0, 6.5 * br, 3.0 * math.cos(tau)), None),
            "Wing_R_2": (wing_arm_rot(-1.0, 9.5 * math.sin(tau - 0.5), 2.5 * math.sin(tau - 0.4)), None),
        }

    def pose_run(t: float):
        tau = 2.0 * math.pi * t
        s = math.sin(tau)
        c = math.cos(tau)
        # Diagonal trot/gallop hybrid with energetic body bob
        return {
            "Spine": (rot_xyz_deg(4.0 + 4.5 * s, 0.0, 2.5 * c), Vector((0.0, 0.0, 0.08 * abs(s) - 0.02))),
            "Chest": (rot_xyz_deg(3.0 - 4.0 * s, 0.0, -3.0 * c), None),
            "Neck": (rot_xyz_deg(5.5 + 3.5 * c, 0.0, 0.0), None),
            "Head": (rot_xyz_deg(-7.5 - 3.0 * c, 0.0, 0.0), None),
            "Tail_1": (rot_xyz_deg(-5.0 + 5.0 * s, 0.0, 8.0 * c), None),
            "Tail_2": (rot_xyz_deg(-4.0 + 8.0 * math.sin(tau - 0.65), 0.0, 14.0 * math.cos(tau - 0.65)), None),
            "Wing_L_1": (wing_arm_rot(+1.0, -10.0 + 8.0 * s, 14.0), None),
            "Wing_L_2": (wing_arm_rot(+1.0, -6.0 + 10.0 * math.sin(tau - 0.5), 8.0), None),
            "Wing_R_1": (wing_arm_rot(-1.0, -10.0 + 8.0 * s, 14.0), None),
            "Wing_R_2": (wing_arm_rot(-1.0, -6.0 + 10.0 * math.sin(tau - 0.5), 8.0), None),
            "Leg_FL": (rot_xyz_deg(28.0 * s, 0.0, 0.0), None),
            "Leg_BR": (rot_xyz_deg(26.0 * s, 0.0, 0.0), None),
            "Leg_FR": (rot_xyz_deg(-28.0 * s, 0.0, 0.0), None),
            "Leg_BL": (rot_xyz_deg(-26.0 * s, 0.0, 0.0), None),
        }

    def pose_fly(t: float):
        tau = 2.0 * math.pi * t
        flap1 = 30.0 * math.sin(tau) + 4.0
        flap2 = 30.0 * math.sin(tau - 0.75) + 2.0
        lift = 0.14 * math.sin(tau - 1.3)
        return {
            "Spine": (rot_xyz_deg(-4.0 + 4.5 * math.sin(tau + 0.3), 2.5 * math.sin(tau), 0.0), Vector((0.0, 0.0, lift))),
            "Chest": (rot_xyz_deg(2.0 - 3.5 * math.sin(tau + 0.3), 0.0, 0.0), None),
            "Neck": (rot_xyz_deg(8.0 + 3.0 * math.sin(tau - 0.3), 0.0, 0.0), None),
            "Head": (rot_xyz_deg(-9.0 - 2.5 * math.sin(tau - 0.6), 0.0, 0.0), None),
            "Tail_1": (rot_xyz_deg(-10.0 + 5.5 * math.sin(tau - 0.4), 0.0, 6.0 * math.sin(tau)), None),
            "Tail_2": (rot_xyz_deg(-8.0 + 8.5 * math.sin(tau - 1.0), 0.0, 10.0 * math.sin(tau - 0.7)), None),
            "Wing_L_1": (wing_arm_rot(+1.0, flap1, 7.0 * math.cos(tau), 8.0 * math.cos(tau)), None),
            "Wing_L_2": (wing_arm_rot(+1.0, flap2, 5.0 * math.sin(tau - 0.7), 6.0 * math.cos(tau - 0.7)), None),
            "Wing_R_1": (wing_arm_rot(-1.0, flap1, 7.0 * math.cos(tau), 8.0 * math.cos(tau)), None),
            "Wing_R_2": (wing_arm_rot(-1.0, flap2, 5.0 * math.sin(tau - 0.7), 6.0 * math.cos(tau - 0.7)), None),
            # Tuck all 4 claws cleanly backward in flight
            "Leg_FL": (rot_xyz_deg(36.0 + 4.0 * math.sin(tau), 0.0, 0.0), None),
            "Leg_FR": (rot_xyz_deg(36.0 + 4.0 * math.sin(tau), 0.0, 0.0), None),
            "Leg_BL": (rot_xyz_deg(34.0 + 3.5 * math.sin(tau - 0.3), 0.0, 0.0), None),
            "Leg_BR": (rot_xyz_deg(34.0 + 3.5 * math.sin(tau - 0.3), 0.0, 0.0), None),
        }

    return bones, weights, "Spine", {"Idle": pose_idle, "Run": pose_run, "Fly": pose_fly}


def make_nebula_pegasus_rig(me: bpy.types.Mesh):
    bones = [
        ("Root",     (0.0,  0.00, 0.00), (0.0,  0.00, 1.05), None),
        ("Spine",    (0.0,  0.10, 1.38), (0.0, -0.45, 1.48), "Root"),
        ("Chest",    (0.0, -0.45, 1.48), (0.0, -0.82, 1.65), "Spine"),
        ("Neck",     (0.0, -0.70, 1.62), (0.0, -1.08, 2.38), "Chest"),
        ("Head",     (0.0, -1.08, 2.38), (0.0, -1.78, 2.95), "Neck"),
        ("Tail_1",   (0.0,  0.72, 1.42), (0.0,  1.28, 0.85), "Spine"),
        ("Tail_2",   (0.0,  1.28, 0.85), (0.0,  1.82, 0.14), "Tail_1"),
        ("Wing_L_1", ( 0.34, -0.15, 1.65), ( 0.94,  0.22, 2.38), "Chest"),
        ("Wing_L_2", ( 0.94,  0.22, 2.38), ( 1.48,  0.62, 3.28), "Wing_L_1"),
        ("Wing_R_1", (-0.34, -0.15, 1.65), (-0.94,  0.22, 2.38), "Chest"),
        ("Wing_R_2", (-0.94,  0.22, 2.38), (-1.48,  0.62, 3.28), "Wing_R_1"),
        ("Leg_FL",   ( 0.28, -0.68, 1.12), ( 0.32, -0.96, 0.05), "Chest"),
        ("Leg_FR",   (-0.28, -0.68, 1.12), (-0.32, -0.96, 0.05), "Chest"),
        ("Leg_BL",   ( 0.32,  0.56, 1.18), ( 0.34,  0.72, 0.05), "Spine"),
        ("Leg_BR",   (-0.32,  0.56, 1.18), (-0.34,  0.72, 0.05), "Spine"),
    ]

    def weights(_vi: int, p: Vector) -> Dict[str, float]:
        x, y, z = p.x, p.y, p.z
        ax = abs(x)
        w: Dict[str, float] = {}
        # Tall crystalline wings flare outward |x|>0.34 and upward z>1.28; outer edges ignore torso y-limits
        wing_y = max(smoothstep(-0.82, -0.44, y) * smoothstep(1.42, 0.98, y), smoothstep(0.60, 0.80, ax))
        wing_mask = smoothstep(0.32, 0.52, ax) * smoothstep(1.26, 1.54, z) * wing_y
        if wing_mask > 1e-4:
            side = "L" if x >= 0.0 else "R"
            outer = smoothstep(0.68, 1.04, ax) * 0.55 + smoothstep(2.15, 2.68, z) * 0.45
            w[f"Wing_{side}_1"] = wing_mask * (1.0 - outer)
            w[f"Wing_{side}_2"] = wing_mask * outer

        non_wing = 1.0 - wing_mask
        if non_wing > 1e-4:
            tail_mask = smoothstep(0.68, 0.98, y) * smoothstep(1.92, 1.48, z) * non_wing
            if tail_mask > 1e-4:
                t2 = smoothstep(1.12, 1.48, y) + smoothstep(0.88, 0.48, z)
                t2 = clamp(t2 * 0.5)
                w["Tail_1"] = tail_mask * (1.0 - t2)
                w["Tail_2"] = tail_mask * t2

            neck_mask = smoothstep(-0.62, -0.92, y) * smoothstep(1.52, 1.92, z) * smoothstep(0.55, 0.35, ax) * non_wing
            if neck_mask > 1e-4:
                head_f = smoothstep(2.18, 2.62, z)
                w["Neck"] = neck_mask * (1.0 - head_f)
                w["Head"] = neck_mask * head_f

            leg_mask = smoothstep(1.24, 0.94, z) * smoothstep(1.16, 0.86, y) * non_wing
            if leg_mask > 1e-4:
                # Wide outer fore-fins sit at |x| in [1.0, 1.25]; inner hind legs sit at |x| < 0.60, y > 0.20
                fb = smoothstep(0.90, 0.66, ax) * smoothstep(0.05, 0.24, y)
                lr = smoothstep(-0.08, 0.08, x)
                w["Leg_FL"] = leg_mask * (1.0 - fb) * lr
                w["Leg_FR"] = leg_mask * (1.0 - fb) * (1.0 - lr)
                w["Leg_BL"] = leg_mask * fb * lr
                w["Leg_BR"] = leg_mask * fb * (1.0 - lr)

            rem = max(0.0, 1.0 - sum(w.values()))
            if rem > 1e-4:
                chest_f = smoothstep(0.10, -0.45, y)
                w["Chest"] = w.get("Chest", 0.0) + rem * chest_f
                w["Spine"] = w.get("Spine", 0.0) + rem * (1.0 - chest_f)
        return w

    def pose_idle(t: float):
        tau = 2.0 * math.pi * t
        br = math.sin(tau)
        return {
            "Spine": (rot_xyz_deg(1.0 * br, 0.0, 0.0), Vector((0.0, 0.0, 0.03 * br))),
            "Chest": (rot_xyz_deg(-2.0 * br, 0.0, 0.0), None),
            "Neck": (rot_xyz_deg(2.5 * math.sin(tau - 0.3), 0.0, 3.0 * math.sin(tau)), None),
            "Head": (rot_xyz_deg(-4.0 * math.sin(tau - 0.6), 0.0, 4.5 * math.sin(tau - 0.2)), None),
            "Tail_1": (rot_xyz_deg(2.5 * br, 0.0, 7.0 * math.sin(tau)), None),
            "Tail_2": (rot_xyz_deg(4.0 * math.sin(tau - 0.6), 0.0, 13.0 * math.sin(tau - 0.7)), None),
            "Wing_L_1": (wing_arm_rot(+1.0, 6.0 * br, 2.5 * math.cos(tau)), None),
            "Wing_L_2": (wing_arm_rot(+1.0, 8.5 * math.sin(tau - 0.55), 0.0), None),
            "Wing_R_1": (wing_arm_rot(-1.0, 6.0 * br, 2.5 * math.cos(tau)), None),
            "Wing_R_2": (wing_arm_rot(-1.0, 8.5 * math.sin(tau - 0.55), 0.0), None),
        }

    def pose_run(t: float):
        tau = 2.0 * math.pi * t
        # Majestic equine gallop: front pair slightly offset, hind pair counter-phase
        return {
            "Spine": (rot_xyz_deg(5.0 + 6.5 * math.sin(tau), 0.0, 0.0), Vector((0.0, 0.0, 0.10 * math.cos(tau)))),
            "Chest": (rot_xyz_deg(-5.5 * math.sin(tau + 0.3), 0.0, 0.0), None),
            "Neck": (rot_xyz_deg(6.5 + 6.0 * math.cos(tau), 0.0, 0.0), None),
            "Head": (rot_xyz_deg(-5.5 - 5.0 * math.cos(tau - 0.3), 0.0, 0.0), None),
            "Tail_1": (rot_xyz_deg(-12.0 + 8.0 * math.sin(tau - 0.4), 0.0, 6.0 * math.cos(tau)), None),
            "Tail_2": (rot_xyz_deg(-10.0 + 12.0 * math.sin(tau - 0.9), 0.0, 10.0 * math.cos(tau - 0.6)), None),
            "Wing_L_1": (wing_arm_rot(+1.0, -8.0 + 9.0 * math.sin(tau), 12.0), None),
            "Wing_L_2": (wing_arm_rot(+1.0, -4.0 + 11.0 * math.sin(tau - 0.55), 6.0), None),
            "Wing_R_1": (wing_arm_rot(-1.0, -8.0 + 9.0 * math.sin(tau), 12.0), None),
            "Wing_R_2": (wing_arm_rot(-1.0, -4.0 + 11.0 * math.sin(tau - 0.55), 6.0), None),
            "Leg_FL": (rot_xyz_deg(-32.0 * math.sin(tau + 0.15), 0.0, 0.0), None),
            "Leg_FR": (rot_xyz_deg(-30.0 * math.sin(tau - 0.25), 0.0, 0.0), None),
            "Leg_BL": (rot_xyz_deg(32.0 * math.sin(tau + 0.25), 0.0, 0.0), None),
            "Leg_BR": (rot_xyz_deg(30.0 * math.sin(tau - 0.15), 0.0, 0.0), None),
        }

    def pose_fly(t: float):
        tau = 2.0 * math.pi * t
        # Wings already stand steeply upright, so sweep outward-down then back up!
        flap1 = 26.0 * math.sin(tau) - 6.0
        flap2 = 28.0 * math.sin(tau - 0.72) - 4.0
        lift = 0.15 * math.sin(tau - 1.25)
        return {
            "Spine": (rot_xyz_deg(-3.5 + 4.0 * math.sin(tau + 0.3), 2.0 * math.sin(tau), 0.0), Vector((0.0, 0.0, lift))),
            "Chest": (rot_xyz_deg(2.0 - 3.0 * math.sin(tau + 0.3), 0.0, 0.0), None),
            "Neck": (rot_xyz_deg(9.0 + 3.5 * math.sin(tau - 0.2), 0.0, 0.0), None),
            "Head": (rot_xyz_deg(-8.5 - 3.0 * math.sin(tau - 0.5), 0.0, 0.0), None),
            "Tail_1": (rot_xyz_deg(-16.0 + 6.0 * math.sin(tau - 0.4), 0.0, 6.0 * math.sin(tau)), None),
            "Tail_2": (rot_xyz_deg(-12.0 + 10.0 * math.sin(tau - 0.9), 0.0, 12.0 * math.sin(tau - 0.7)), None),
            "Wing_L_1": (wing_arm_rot(+1.0, flap1, 6.0 * math.cos(tau), 6.0 * math.cos(tau)), None),
            "Wing_L_2": (wing_arm_rot(+1.0, flap2, 4.0 * math.sin(tau - 0.7), 5.0 * math.cos(tau - 0.7)), None),
            "Wing_R_1": (wing_arm_rot(-1.0, flap1, 6.0 * math.cos(tau), 6.0 * math.cos(tau)), None),
            "Wing_R_2": (wing_arm_rot(-1.0, flap2, 4.0 * math.sin(tau - 0.7), 5.0 * math.cos(tau - 0.7)), None),
            # Front knees tuck forward/under or sleek sweep back; sweep all 4 gracefully back
            "Leg_FL": (rot_xyz_deg(34.0 + 4.0 * math.sin(tau), 0.0, 0.0), None),
            "Leg_FR": (rot_xyz_deg(34.0 + 4.0 * math.sin(tau - 0.2), 0.0, 0.0), None),
            "Leg_BL": (rot_xyz_deg(36.0 + 4.0 * math.sin(tau - 0.4), 0.0, 0.0), None),
            "Leg_BR": (rot_xyz_deg(36.0 + 4.0 * math.sin(tau - 0.6), 0.0, 0.0), None),
        }

    return bones, weights, "Spine", {"Idle": pose_idle, "Run": pose_run, "Fly": pose_fly}


def make_cosmic_macaw_rig(me: bpy.types.Mesh):
    bones = [
        ("Root",     (0.0,  0.00, 0.00), (0.0,  0.00, 0.92), None),
        ("Body",     (0.0,  0.05, 1.12), (0.0, -0.58, 1.24), "Root"),
        ("Neck",     (0.0, -0.58, 1.24), (0.0, -1.04, 1.18), "Body"),
        ("Head",     (0.0, -1.04, 1.18), (0.0, -1.64, 0.92), "Neck"),
        ("Tail_1",   (0.0,  0.40, 0.96), (0.0,  1.05, 0.56), "Body"),
        ("Tail_2",   (0.0,  1.05, 0.56), (0.0,  1.65, 0.12), "Tail_1"),
        ("Wing_L_1", ( 0.34, -0.25, 1.28), ( 1.08, -0.08, 1.66), "Body"),
        ("Wing_L_2", ( 1.08, -0.08, 1.66), ( 1.93,  0.22, 2.24), "Wing_L_1"),
        ("Wing_R_1", (-0.34, -0.25, 1.28), (-1.08, -0.08, 1.66), "Body"),
        ("Wing_R_2", (-1.08, -0.08, 1.66), (-1.93,  0.22, 2.24), "Wing_R_1"),
        ("Talon_L",  ( 0.18, -0.06, 0.88), ( 0.20,  0.08, 0.45), "Body"),
        ("Talon_R",  (-0.18, -0.06, 0.88), (-0.20,  0.08, 0.45), "Body"),
    ]

    def weights(_vi: int, p: Vector) -> Dict[str, float]:
        x, y, z = p.x, p.y, p.z
        ax = abs(x)
        w: Dict[str, float] = {}
        # Broad wings span |x|>0.28, y < 0.72, z > 0.82 (keeps lower tail fan 100% isolated!)
        wing_mask = smoothstep(0.28, 0.46, ax) * smoothstep(0.76, 0.44, y) * smoothstep(0.80, 1.02, z)
        if wing_mask > 1e-4:
            side = "L" if x >= 0.0 else "R"
            outer = smoothstep(0.84, 1.22, ax)
            w[f"Wing_{side}_1"] = wing_mask * (1.0 - outer)
            w[f"Wing_{side}_2"] = wing_mask * outer

        non_wing = 1.0 - wing_mask
        if non_wing > 1e-4:
            tail_mask = smoothstep(0.36, 0.68, y) * non_wing
            if tail_mask > 1e-4:
                t2 = smoothstep(0.92, 1.28, y)
                w["Tail_1"] = tail_mask * (1.0 - t2)
                w["Tail_2"] = tail_mask * t2

            neck_mask = smoothstep(-0.52, -0.82, y) * smoothstep(0.46, 0.30, ax) * non_wing
            if neck_mask > 1e-4:
                head_f = smoothstep(-0.92, -1.20, y)
                w["Neck"] = neck_mask * (1.0 - head_f)
                w["Head"] = neck_mask * head_f

            talon_mask = smoothstep(0.88, 0.68, z) * smoothstep(-0.34, -0.10, y) * smoothstep(0.46, 0.22, y) * smoothstep(0.36, 0.20, ax) * non_wing
            if talon_mask > 1e-4:
                lr = smoothstep(-0.06, 0.06, x)
                w["Talon_L"] = talon_mask * lr
                w["Talon_R"] = talon_mask * (1.0 - lr)

            rem = max(0.0, 1.0 - sum(w.values()))
            if rem > 1e-4:
                w["Body"] = w.get("Body", 0.0) + rem
        return w

    def pose_idle(t: float):
        tau = 2.0 * math.pi * t
        br = math.sin(tau)
        return {
            "Body": (rot_xyz_deg(-2.0 * br, 1.5 * math.sin(tau + 0.5), 0.0), Vector((0.0, 0.0, 0.06 * br))),
            "Neck": (rot_xyz_deg(2.0 * math.sin(tau - 0.3), 0.0, 5.0 * math.sin(tau)), None),
            "Head": (rot_xyz_deg(-3.5 * math.sin(tau - 0.6), 3.0 * math.sin(tau), 7.5 * math.sin(tau - 0.2)), None),
            "Tail_1": (rot_xyz_deg(4.5 * br, 0.0, 5.0 * math.sin(tau)), None),
            "Tail_2": (rot_xyz_deg(6.5 * math.sin(tau - 0.55), 0.0, 8.0 * math.sin(tau - 0.65)), None),
            "Wing_L_1": (wing_arm_rot(+1.0, 8.0 * br, 3.0 * math.cos(tau)), None),
            "Wing_L_2": (wing_arm_rot(+1.0, 11.0 * math.sin(tau - 0.55), 0.0), None),
            "Wing_R_1": (wing_arm_rot(-1.0, 8.0 * br, 3.0 * math.cos(tau)), None),
            "Wing_R_2": (wing_arm_rot(-1.0, 11.0 * math.sin(tau - 0.55), 0.0), None),
            "Talon_L": (rot_xyz_deg(5.0 * br, 0.0, 0.0), None),
            "Talon_R": (rot_xyz_deg(-5.0 * br, 0.0, 0.0), None),
        }

    def pose_run(t: float):
        tau = 2.0 * math.pi * t
        s = math.sin(tau)
        return {
            "Body": (rot_xyz_deg(7.5 + 3.5 * s, 3.0 * math.cos(tau), 0.0), Vector((0.0, 0.0, 0.10 * math.sin(tau - 1.1)))),
            "Neck": (rot_xyz_deg(-5.0, 0.0, 0.0), None),
            "Head": (rot_xyz_deg(-3.0 - 2.5 * s, 0.0, 0.0), None),
            "Tail_1": (rot_xyz_deg(-6.0 + 7.0 * math.sin(tau - 0.4), 0.0, 4.0 * math.cos(tau)), None),
            "Tail_2": (rot_xyz_deg(-4.0 + 10.0 * math.sin(tau - 0.9), 0.0, 6.0 * math.cos(tau - 0.6)), None),
            "Wing_L_1": (wing_arm_rot(+1.0, 22.0 * s - 2.0, 8.0, 5.0 * math.cos(tau)), None),
            "Wing_L_2": (wing_arm_rot(+1.0, 24.0 * math.sin(tau - 0.65), 4.0), None),
            "Wing_R_1": (wing_arm_rot(-1.0, 22.0 * s - 2.0, 8.0, 5.0 * math.cos(tau)), None),
            "Wing_R_2": (wing_arm_rot(-1.0, 24.0 * math.sin(tau - 0.65), 4.0), None),
            "Talon_L": (rot_xyz_deg(24.0 + 5.0 * s, 0.0, 0.0), None),
            "Talon_R": (rot_xyz_deg(24.0 - 5.0 * s, 0.0, 0.0), None),
        }

    def pose_fly(t: float):
        tau = 2.0 * math.pi * t
        flap1 = 34.0 * math.sin(tau) - 4.0
        flap2 = 34.0 * math.sin(tau - 0.72)
        lift = 0.16 * math.sin(tau - 1.35)
        return {
            "Body": (rot_xyz_deg(-3.0 + 4.5 * math.sin(tau + 0.3), 2.5 * math.sin(tau), 0.0), Vector((0.0, 0.0, lift))),
            "Neck": (rot_xyz_deg(4.0 + 2.5 * math.sin(tau - 0.2), 0.0, 0.0), None),
            "Head": (rot_xyz_deg(-4.0 - 2.5 * math.sin(tau - 0.5), 0.0, 0.0), None),
            "Tail_1": (rot_xyz_deg(-8.0 + 6.5 * math.sin(tau - 0.4), 0.0, 5.0 * math.sin(tau)), None),
            "Tail_2": (rot_xyz_deg(-6.0 + 10.5 * math.sin(tau - 0.95), 0.0, 9.0 * math.sin(tau - 0.7)), None),
            "Wing_L_1": (wing_arm_rot(+1.0, flap1, 8.0 * math.cos(tau), 9.0 * math.cos(tau)), None),
            "Wing_L_2": (wing_arm_rot(+1.0, flap2, 5.0 * math.sin(tau - 0.7), 7.0 * math.cos(tau - 0.7)), None),
            "Wing_R_1": (wing_arm_rot(-1.0, flap1, 8.0 * math.cos(tau), 9.0 * math.cos(tau)), None),
            "Wing_R_2": (wing_arm_rot(-1.0, flap2, 5.0 * math.sin(tau - 0.7), 7.0 * math.cos(tau - 0.7)), None),
            "Talon_L": (rot_xyz_deg(36.0 + 4.0 * math.sin(tau), 0.0, 0.0), None),
            "Talon_R": (rot_xyz_deg(36.0 + 4.0 * math.sin(tau), 0.0, 0.0), None),
        }

    return bones, weights, "Body", {"Idle": pose_idle, "Run": pose_run, "Fly": pose_fly}


def make_capy_serafim_rig(me: bpy.types.Mesh):
    bones = [
        ("Root",     (0.0,  0.00, 0.00), (0.0,  0.00, 0.95), None),
        ("Spine",    (0.0,  0.22, 1.15), (0.0, -0.35, 1.24), "Root"),
        ("Chest",    (0.0, -0.35, 1.24), (0.0, -0.78, 1.38), "Spine"),
        ("Head",     (0.0, -0.76, 1.46), (0.0, -1.56, 1.45), "Chest"),
        ("Rump",     (0.0,  0.88, 1.20), (0.0,  1.54, 1.20), "Spine"),
        ("Wing_L_1", ( 0.34,  0.28, 1.72), ( 0.68,  0.68, 2.28), "Spine"),
        ("Wing_L_2", ( 0.68,  0.68, 2.28), ( 0.98,  1.12, 2.94), "Wing_L_1"),
        ("Wing_R_1", (-0.34,  0.28, 1.72), (-0.68,  0.68, 2.28), "Spine"),
        ("Wing_R_2", (-0.68,  0.68, 2.28), (-0.98,  1.12, 2.94), "Wing_R_1"),
        ("Leg_FL",   ( 0.30, -0.60, 0.72), ( 0.30, -0.60, 0.03), "Chest"),
        ("Leg_FR",   (-0.30, -0.60, 0.72), (-0.30, -0.60, 0.03), "Chest"),
        ("Leg_BL",   ( 0.32,  0.84, 0.74), ( 0.32,  0.90, 0.03), "Spine"),
        ("Leg_BR",   (-0.32,  0.84, 0.74), (-0.32,  0.90, 0.03), "Spine"),
    ]

    def weights(_vi: int, p: Vector) -> Dict[str, float]:
        x, y, z = p.x, p.y, p.z
        ax = abs(x)
        w: Dict[str, float] = {}
        # Seraph wings rise cleanly above z=1.62 and behind y=-0.05
        wing_mask = smoothstep(1.62, 1.88, z) * smoothstep(-0.08, 0.25, y) * smoothstep(0.14, 0.34, ax)
        if wing_mask > 1e-4:
            side = "L" if x >= 0.0 else "R"
            outer = smoothstep(2.14, 2.52, z) * 0.65 + smoothstep(0.54, 0.80, ax) * 0.35
            w[f"Wing_{side}_1"] = wing_mask * (1.0 - outer)
            w[f"Wing_{side}_2"] = wing_mask * outer

        non_wing = 1.0 - wing_mask
        if non_wing > 1e-4:
            head_mask = smoothstep(-0.62, -0.92, y) * smoothstep(0.68, 0.96, z) * non_wing
            if head_mask > 1e-4:
                w["Head"] = head_mask

            rump_mask = smoothstep(0.92, 1.24, y) * smoothstep(0.62, 0.90, z) * non_wing
            if rump_mask > 1e-4:
                w["Rump"] = rump_mask

            leg_mask = smoothstep(0.76, 0.50, z) * smoothstep(-1.12, -0.78, y) * non_wing
            if leg_mask > 1e-4:
                fb = smoothstep(-0.10, 0.32, y)
                lr = smoothstep(-0.08, 0.08, x)
                w["Leg_FL"] = leg_mask * (1.0 - fb) * lr
                w["Leg_FR"] = leg_mask * (1.0 - fb) * (1.0 - lr)
                w["Leg_BL"] = leg_mask * fb * lr
                w["Leg_BR"] = leg_mask * fb * (1.0 - lr)

            rem = max(0.0, 1.0 - sum(w.values()))
            if rem > 1e-4:
                chest_f = smoothstep(0.10, -0.42, y)
                w["Chest"] = w.get("Chest", 0.0) + rem * chest_f
                w["Spine"] = w.get("Spine", 0.0) + rem * (1.0 - chest_f)
        return w

    def pose_idle(t: float):
        tau = 2.0 * math.pi * t
        br = math.sin(tau)
        return {
            "Spine": (rot_xyz_deg(1.0 * br, 0.0, 0.0), Vector((0.0, 0.0, 0.025 * br))),
            "Chest": (rot_xyz_deg(-1.8 * br, 0.0, 0.0), None),
            "Head": (rot_xyz_deg(3.0 * math.sin(tau - 0.3), 1.5 * math.sin(tau), 4.5 * math.sin(tau)), None),
            "Rump": (rot_xyz_deg(2.0 * math.sin(tau - 0.5), 0.0, 3.0 * math.sin(tau)), None),
            "Wing_L_1": (wing_arm_rot(+1.0, 7.0 * br, 3.0 * math.cos(tau)), None),
            "Wing_L_2": (wing_arm_rot(+1.0, 10.0 * math.sin(tau - 0.5), 0.0), None),
            "Wing_R_1": (wing_arm_rot(-1.0, 7.0 * br, 3.0 * math.cos(tau)), None),
            "Wing_R_2": (wing_arm_rot(-1.0, 10.0 * math.sin(tau - 0.5), 0.0), None),
        }

    def pose_run(t: float):
        tau = 2.0 * math.pi * t
        s = math.sin(tau)
        return {
            "Spine": (rot_xyz_deg(2.0 + 4.5 * math.sin(2.0 * tau), 2.5 * s, 0.0), Vector((0.0, 0.0, 0.065 * abs(s) - 0.01))),
            "Chest": (rot_xyz_deg(-3.5 * math.sin(2.0 * tau - 0.3), 0.0, 0.0), None),
            "Head": (rot_xyz_deg(4.0 + 4.0 * math.cos(2.0 * tau), 0.0, 3.0 * s), None),
            "Rump": (rot_xyz_deg(-3.0 * math.sin(2.0 * tau), 0.0, 4.0 * math.cos(tau)), None),
            "Wing_L_1": (wing_arm_rot(+1.0, -6.0 + 10.0 * math.sin(2.0 * tau), 8.0), None),
            "Wing_L_2": (wing_arm_rot(+1.0, 10.0 * math.sin(2.0 * tau - 0.5), 4.0), None),
            "Wing_R_1": (wing_arm_rot(-1.0, -6.0 + 10.0 * math.sin(2.0 * tau), 8.0), None),
            "Wing_R_2": (wing_arm_rot(-1.0, 10.0 * math.sin(2.0 * tau - 0.5), 4.0), None),
            # Cute bouncy capybara trot
            "Leg_FL": (rot_xyz_deg(28.0 * s, 0.0, 0.0), None),
            "Leg_BR": (rot_xyz_deg(26.0 * s, 0.0, 0.0), None),
            "Leg_FR": (rot_xyz_deg(-28.0 * s, 0.0, 0.0), None),
            "Leg_BL": (rot_xyz_deg(-26.0 * s, 0.0, 0.0), None),
        }

    def pose_fly(t: float):
        tau = 2.0 * math.pi * t
        # High seraph wings beat twice per flight loop? One big majestic sweep with crisp lag looks super angelic!
        flap1 = 28.0 * math.sin(tau) - 8.0
        flap2 = 28.0 * math.sin(tau - 0.68) - 4.0
        lift = 0.12 * math.sin(tau - 1.2)
        return {
            "Spine": (rot_xyz_deg(-3.5 + 3.0 * math.sin(tau + 0.3), 2.0 * math.sin(tau), 0.0), Vector((0.0, 0.0, lift))),
            "Chest": (rot_xyz_deg(-2.0 * math.sin(tau + 0.3), 0.0, 0.0), None),
            "Head": (rot_xyz_deg(5.0 + 3.0 * math.sin(tau - 0.2), 0.0, 0.0), None),
            "Rump": (rot_xyz_deg(-3.0 + 3.0 * math.sin(tau - 0.4), 0.0, 0.0), None),
            "Wing_L_1": (wing_arm_rot(+1.0, flap1, 6.0 * math.cos(tau), 5.0 * math.cos(tau)), None),
            "Wing_L_2": (wing_arm_rot(+1.0, flap2, 4.0 * math.sin(tau - 0.6), 4.0 * math.cos(tau - 0.6)), None),
            "Wing_R_1": (wing_arm_rot(-1.0, flap1, 6.0 * math.cos(tau), 5.0 * math.cos(tau)), None),
            "Wing_R_2": (wing_arm_rot(-1.0, flap2, 4.0 * math.sin(tau - 0.6), 4.0 * math.cos(tau - 0.6)), None),
            # Cute tucked paws
            "Leg_FL": (rot_xyz_deg(36.0 + 3.0 * math.sin(tau), 0.0, 0.0), None),
            "Leg_FR": (rot_xyz_deg(36.0 + 3.0 * math.sin(tau), 0.0, 0.0), None),
            "Leg_BL": (rot_xyz_deg(38.0 + 3.0 * math.sin(tau - 0.3), 0.0, 0.0), None),
            "Leg_BR": (rot_xyz_deg(38.0 + 3.0 * math.sin(tau - 0.3), 0.0, 0.0), None),
        }

    return bones, weights, "Spine", {"Idle": pose_idle, "Run": pose_run, "Fly": pose_fly}


def make_zephyr_speeder_rig(me: bpy.types.Mesh):
    bones = [
        ("Root",       (0.0,  0.00, 0.00), (0.0,  0.00, 0.55), None),
        ("Body",       (0.0,  0.00, 0.65), (0.0, -0.68, 0.65), "Root"),
        ("NoseVane",   (0.0, -0.78, 0.62), (0.0, -1.54, 0.58), "Body"),
        ("Thruster_L", ( 0.36, -0.05, 0.58), ( 0.64,  0.30, 0.58), "Body"),
        ("Thruster_R", (-0.36, -0.05, 0.58), (-0.64,  0.30, 0.58), "Body"),
        ("Fin_L",      ( 0.22,  0.82, 0.78), ( 0.36,  1.52, 0.88), "Body"),
        ("Fin_R",      (-0.22,  0.82, 0.78), (-0.36,  1.52, 0.88), "Body"),
    ]

    def weights(_vi: int, p: Vector) -> Dict[str, float]:
        x, y, _z = p.x, p.y, p.z
        ax = abs(x)
        w: Dict[str, float] = {}
        # Tight smooth bands so sleek sci-fi chassis stays crisp & mechanical
        nose_mask = smoothstep(-0.78, -1.04, y)
        if nose_mask > 1e-4:
            w["NoseVane"] = nose_mask

        pod_mask = smoothstep(0.24, 0.58, ax) * smoothstep(-0.96, -0.52, y) * smoothstep(0.76, 0.30, y) * (1.0 - nose_mask)
        if pod_mask > 1e-4:
            side = "L" if x >= 0.0 else "R"
            w[f"Thruster_{side}"] = pod_mask

        fin_mask = smoothstep(0.76, 1.04, y) * (1.0 - pod_mask)
        if fin_mask > 1e-4:
            lr = smoothstep(-0.08, 0.08, x)
            w["Fin_L"] = fin_mask * lr
            w["Fin_R"] = fin_mask * (1.0 - lr)

        w["Body"] = max(0.0, 1.0 - sum(w.values()))
        return w

    def pose_idle(_t: float):
        # Sleek dead-level anti-grav hover poise: runtime HoverVehicleMotionRules owns gentle float/bank.
        return {}

    def pose_run(_t: float):
        # Subtle static +2.0 deg forward thrust vector; Body, NoseVane, Fin_L/R remain exact identity.
        return {
            "Thruster_L": (rot_xyz_deg(2.0, 0.0, 0.0), None),
            "Thruster_R": (rot_xyz_deg(2.0, 0.0, 0.0), None),
        }

    def pose_fly(t: float):
        tau = 2.0 * math.pi * t
        # Fixed sleek ~1.49 deg roll/yaw trim on fins (zero flapping) and calm -2.5 +/- 0.6 deg hover vector.
        return {
            "Thruster_L": (rot_xyz_deg(-2.5 + 0.6 * math.sin(tau), 0.0, 0.0), None),
            "Thruster_R": (rot_xyz_deg(-2.5 + 0.6 * math.sin(tau), 0.0, 0.0), None),
            "Fin_L": (wing_arm_rot(+1.0, 1.1, 1.0), None),
            "Fin_R": (wing_arm_rot(-1.0, 1.1, 1.0), None),
        }

    return bones, weights, "Body", {"Idle": pose_idle, "Run": pose_run, "Fly": pose_fly}


def make_void_prism_drill_rig(me: bpy.types.Mesh):
    # Separate floating golden halo ring (Island 1: Z > 1.70, Y in [0.30, 0.55])
    halo_verts = detect_welded_island_mask(
        me,
        lambda n, _x0, _x1, y0, y1, z0, _z1: n > 500 and z0 > 1.60 and y0 > 0.25 and y1 < 0.62,
    )
    print(f"  [void_prism_drill] Detected golden HaloRing island verts: {len(halo_verts)}", flush=True)

    bones = [
        ("Root",        (0.0,  0.00, 0.00), (0.0,  0.00, 0.85), None),
        ("Body",        (0.0,  0.05, 1.05), (0.0, -0.45, 1.06), "Root"),
        # Exact front drill cone axis centered at (0.0, y, 1.07)
        ("PrismDrill",  (0.0, -0.58, 1.07), (0.0, -1.68, 1.05), "Body"),
        ("HaloRing",    (0.0,  0.42, 2.30), (0.0,  0.42, 2.95), "Body"),
        ("Pod_L",       ( 0.62, -0.05, 0.92), ( 1.15,  0.05, 0.92), "Body"),
        ("Pod_R",       (-0.62, -0.05, 0.92), (-1.15,  0.05, 0.92), "Body"),
        ("ThrusterCore",(0.0,  0.72, 1.08), (0.0,  1.66, 1.12), "Body"),
    ]

    def weights(vi: int, p: Vector) -> Dict[str, float]:
        if vi in halo_verts:
            return {"HaloRing": 1.0}
        x, y, z = p.x, p.y, p.z
        ax = abs(x)
        w: Dict[str, float] = {}
        # Front prism drill cone: connected to welded lattice at y ~ -0.55,
        # so harmonic torsional pulse (not full 360) keeps lattice clean & unshredded!
        drill_mask = smoothstep(-0.56, -0.92, y) * smoothstep(0.84, 0.56, ax)
        if drill_mask > 1e-4:
            w["PrismDrill"] = drill_mask

        pod_mask = smoothstep(0.56, 0.78, ax) * smoothstep(-0.58, -0.25, y) * smoothstep(0.76, 0.44, y) * (1.0 - drill_mask)
        if pod_mask > 1e-4:
            side = "L" if x >= 0.0 else "R"
            w[f"Pod_{side}"] = pod_mask

        rear_mask = smoothstep(0.68, 1.04, y) * (1.0 - pod_mask) * (1.0 - drill_mask)
        if rear_mask > 1e-4:
            w["ThrusterCore"] = rear_mask

        w["Body"] = max(0.0, 1.0 - sum(w.values()))
        return w

    def pose_idle(t: float):
        tau = 2.0 * math.pi * t
        return {
            # Serene crystal hum (Body exact identity; ThrusterCore and Pod_L/R exact identity).
            "PrismDrill": (rot_xyz_deg(0.0, 2.0 * math.sin(tau), 0.0), Vector((0.0, -0.002 * math.sin(tau * 2.0), 0.0))),
            # Calm sacred levitation (<= 1.2 deg drift, +/-0.012m float).
            "HaloRing": (rot_xyz_deg(0.7 * math.sin(tau + 0.5), 0.8 * math.cos(tau), 0.6 * math.sin(tau)), Vector((0.0, 0.0, 0.012 * math.sin(tau - 0.4)))),
        }

    def pose_run(t: float):
        tau = 2.0 * math.pi * t
        return {
            "PrismDrill": (rot_xyz_deg(0.0, 3.0 * math.sin(tau), 0.0), Vector((0.0, -0.003 * math.sin(tau), 0.0))),
            "HaloRing": (rot_xyz_deg(0.8 * math.sin(tau + 0.3), 0.7 * math.cos(tau), 0.6 * math.sin(tau)), Vector((0.0, 0.0, 0.013 * math.sin(tau - 0.4)))),
        }

    def pose_fly(t: float):
        tau = 2.0 * math.pi * t
        return {
            "PrismDrill": (rot_xyz_deg(0.0, 3.5 * math.sin(tau), 0.0), Vector((0.0, -0.004 * math.sin(tau), 0.0))),
            "HaloRing": (rot_xyz_deg(0.85 * math.sin(tau), 0.85 * math.cos(tau), 0.7 * math.sin(tau + 0.4)), Vector((0.0, 0.0, 0.014 * math.sin(tau - 0.5)))),
            "Pod_L": (rot_xyz_deg(0.0, -0.8 * math.sin(tau), 0.0), Vector((0.0, 0.0, 0.008 * math.sin(tau)))),
            "Pod_R": (rot_xyz_deg(0.0, +0.8 * math.sin(tau), 0.0), Vector((0.0, 0.0, 0.008 * math.sin(tau)))),
        }

    return bones, weights, "Body", {"Idle": pose_idle, "Run": pose_run, "Fly": pose_fly}


RIG_BUILDERS = {
    "mount_anu_solaris_skiff": make_solaris_skiff_rig,
    "mount_anu_draco_seraph": make_draco_seraph_rig,
    "mount_nebula_pegasus": make_nebula_pegasus_rig,
    "mount_cosmic_macaw": make_cosmic_macaw_rig,
    "mount_capy_serafim": make_capy_serafim_rig,
    "mount_anu_zephyr_speeder": make_zephyr_speeder_rig,
    "mount_void_prism_drill": make_void_prism_drill_rig,
}


# ---------------------------------------------------------------------------
# .fbx.meta Surgical Updater (Legacy animationType: 1 + 3 Looping Clips)
# ---------------------------------------------------------------------------

def deterministic_internal_id(guid: str, clip_name: str) -> int:
    digest = hashlib.sha256(f"{guid}:{clip_name}".encode("utf-8")).digest()
    val = struct.unpack("<q", digest[:8])[0]
    return val if val != 0 else 1


def build_clip_yaml(guid: str, clip_name: str, take_name: str, first_frame: int, last_frame: int) -> str:
    iid = deterministic_internal_id(guid, clip_name)
    return (
        "    - serializedVersion: 16\n"
        f"      name: {clip_name}\n"
        f"      takeName: {take_name}\n"
        f"      internalID: {iid}\n"
        f"      firstFrame: {first_frame}\n"
        f"      lastFrame: {last_frame}\n"
        "      wrapMode: 2\n"
        "      orientationOffsetY: 0\n"
        "      level: 0\n"
        "      cycleOffset: 0\n"
        "      loop: 0\n"
        "      hasAdditiveReferencePose: 0\n"
        "      loopTime: 1\n"
        "      loopBlend: 0\n"
        "      loopBlendOrientation: 0\n"
        "      loopBlendPositionY: 0\n"
        "      loopBlendPositionXZ: 0\n"
        "      keepOriginalOrientation: 0\n"
        "      keepOriginalPositionY: 1\n"
        "      keepOriginalPositionXZ: 0\n"
        "      heightFromFeet: 0\n"
        "      mirror: 0\n"
        "      bodyMask: 01000000010000000100000001000000010000000100000001000000010000000100000001000000010000000100000001000000\n"
        "      curves: []\n"
        "      events: []\n"
        "      transformMask: []\n"
        "      maskType: 3\n"
        "      maskSource: {instanceID: 0}\n"
        "      additiveReferencePoseFrame: 0\n"
    )


def patch_fbx_meta(meta_path: Path, mid: str, take_map: Dict[str, str]) -> None:
    orig_text = meta_path.read_text(encoding="utf-8")
    # Preserve pure LF repo standard for these metas.
    text = orig_text.replace("\r\n", "\n")

    guid_m = re.search(r"^guid:\s*([0-9a-f]{32})\s*$", text, re.MULTILINE)
    assert guid_m, f"Missing lowercase guid in {meta_path}"
    orig_guid = guid_m.group(1)

    ext_m = re.search(r"(  externalObjects:\n(?:  .*\n)*?)(?=  materials:\n)", text)
    assert ext_m, f"Missing externalObjects block in {meta_path}"
    orig_ext = ext_m.group(1)
    assert f"Mat_{mid}" in orig_ext, f"Missing Mat_{mid} remap in {meta_path}"

    clips_yaml = "    clipAnimations:\n"
    for cname, f0, f1 in CLIP_SPECS:
        tname = take_map[cname]
        clips_yaml += build_clip_yaml(orig_guid, cname, tname, f0, f1)

    # Replace clipAnimations: [] or existing list cleanly
    clip_pat = re.compile(r"    clipAnimations:(?: \[\]\n|\n(?:    - .*\n|      .*\n)*)")
    assert clip_pat.search(text), f"clipAnimations field not found in {meta_path}"
    text = clip_pat.sub(clips_yaml, text, count=1)

    text, n1 = re.subn(r"(?m)^(  importAnimation:\s*)\d+\s*$", r"\g<1>1", text, count=1)
    text, n2 = re.subn(r"(?m)^(  animationType:\s*)\d+\s*$", r"\g<1>1", text, count=1)
    assert n1 == 1 and n2 == 1, f"Failed setting importAnimation/animationType in {meta_path}"

    # Verify invariants (mirror DriveMountsAndPendingFixesTests.cs:551-563)
    assert re.search(rf"^guid:\s*{orig_guid}\s*$", text, re.MULTILINE)
    assert re.search(r"(?m)^\s*bakeAxisConversion:\s*0\s*$", text)
    assert re.search(r"(?m)^\s*materialImportMode:\s*2\s*$", text)
    assert orig_ext in text
    assert re.search(r"(?m)^\s*importAnimation:\s*1\s*$", text)
    assert re.search(r"(?m)^\s*animationType:\s*1\s*$", text)
    assert "\r" not in text

    if text != orig_text:
        meta_path.write_text(text, encoding="utf-8", newline="\n")


# ---------------------------------------------------------------------------
# Re-import Verification + Edge-Stretch Guard + QA Rendering
# ---------------------------------------------------------------------------

def setup_qa_scene(res_x: int = 400, res_y: int = 300, samples: int = 10):
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = samples
    scene.cycles.use_denoising = False
    scene.render.resolution_x = res_x
    scene.render.resolution_y = res_y
    scene.render.image_settings.file_format = "PNG"
    scene.view_settings.view_transform = "Standard"
    world = bpy.data.worlds.new("QAW")
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs["Color"].default_value = (0.09, 0.11, 0.15, 1.0)
        bg.inputs["Strength"].default_value = 1.0
    scene.world = world
    for nm, rot, en in [("Key", (45, 0, 35), 2.7), ("Fill", (58, 0, -140), 1.5), ("Rim", (110, 0, 180), 1.4)]:
        ld = bpy.data.lights.new(nm, type="SUN")
        ld.energy = en
        lo = bpy.data.objects.new(nm, ld)
        lo.rotation_euler = tuple(math.radians(a) for a in rot)
        scene.collection.objects.link(lo)


def measure_max_edge_stretch(mesh_obj: bpy.types.Object, rest_lengths: List[float]) -> float:
    depsgraph = bpy.context.evaluated_depsgraph_get()
    eval_obj = mesh_obj.evaluated_get(depsgraph)
    eval_me = eval_obj.to_mesh()
    verts = eval_me.vertices
    max_ratio = 1.0
    for idx, edge in enumerate(eval_me.edges):
        rlen = rest_lengths[idx]
        if rlen < 0.008:
            continue
        p0 = verts[edge.vertices[0]].co
        p1 = verts[edge.vertices[1]].co
        d = (p1 - p0).length
        ratio = d / rlen
        if ratio > max_ratio:
            max_ratio = ratio
    eval_obj.to_mesh_clear()
    return max_ratio


def verify_and_render_qa(
    mid: str,
    fbx_path: Path,
    orig_bmin: Vector,
    orig_bmax: Vector,
    orig_tris: int,
    orig_size: int,
) -> Tuple[Dict[str, str], dict]:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    setup_qa_scene(res_x=400, res_y=300, samples=10)
    bpy.ops.import_scene.fbx(filepath=str(fbx_path))

    arms = [o for o in bpy.data.objects if o.type == "ARMATURE"]
    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    assert len(arms) == 1, f"{mid}: expected 1 armature, got {len(arms)}"
    assert len(meshes) == 1, f"{mid}: expected 1 mesh, got {len(meshes)}"
    arm = arms[0]
    mobj = meshes[0]
    me = mobj.data

    # Compute world rest bbox
    mw = mobj.matrix_world
    wpts = [mw @ v.co for v in me.vertices]
    bmin = Vector((min(p.x for p in wpts), min(p.y for p in wpts), min(p.z for p in wpts)))
    bmax = Vector((max(p.x for p in wpts), max(p.y for p in wpts), max(p.z for p in wpts)))
    orig_dim = orig_bmax - orig_bmin
    new_dim = bmax - bmin
    dim_err = max(abs(new_dim[k] - orig_dim[k]) / max(orig_dim[k], 1e-4) for k in range(3))
    corner_err = max(
        max(abs(bmin[k] - orig_bmin[k]), abs(bmax[k] - orig_bmax[k])) for k in range(3)
    )
    assert corner_err < 0.05, (
        f"{mid}: re-imported bbox corner mismatch {corner_err:.4f}m "
        f"(orig {orig_bmin}..{orig_bmax} vs new {bmin}..{bmax})"
    )

    tris = count_tris(me)
    used_verts = set()
    for poly in me.polygons:
        for vi in poly.vertices:
            used_verts.add(vi)
    loose_after = len(me.vertices) - len(used_verts)
    mats = [m.name if m else "" for m in me.materials]
    uvs = [uv.name for uv in me.uv_layers]

    # Map imported actions (Blender prefixes armature name on import)
    actions_by_short: Dict[str, bpy.types.Action] = {}
    take_map: Dict[str, str] = {}
    for act in bpy.data.actions:
        short = act.name.split("|")[-1]
        actions_by_short[short] = act
        # Inside FBX, Blender 4.0 exports takeName as "<arm_name>|<action_name>"
        take_map[short] = f"{arm.name}|{short}"

    assert set(actions_by_short.keys()) == {"Idle", "Run", "Fly"}, (
        f"{mid}: expected exact Idle/Run/Fly actions, got {list(actions_by_short.keys())}"
    )

    # Check rest edge lengths, peak-pose edge stretch, and per-bone motion spans across all 3 actions
    rest_lengths = [(me.vertices[e.vertices[0]].co - me.vertices[e.vertices[1]].co).length for e in me.edges]
    max_stretch = 1.0
    stretch_info = {}
    bone_motion: Dict[str, Dict[str, dict]] = {}
    bnames = [b.name for b in arm.data.bones]
    for cname, _f0, _f1 in CLIP_SPECS:
        act = actions_by_short[cname]
        arm.animation_data.action = act
        af0, af1 = int(round(act.frame_range[0])), int(round(act.frame_range[1]))
        peak_frames = [af0, af0 + (af1 - af0) // 4, af0 + (af1 - af0) // 2, af0 + (3 * (af1 - af0)) // 4, af1]
        c_max = 1.0
        for pf in peak_frames:
            bpy.context.scene.frame_set(pf)
            r = measure_max_edge_stretch(mobj, rest_lengths)
            c_max = max(c_max, r)
        stretch_info[cname] = round(c_max, 2)
        max_stretch = max(max_stretch, c_max)

        locs_by_bone: Dict[str, List[Vector]] = {bn: [] for bn in bnames}
        quats_by_bone: Dict[str, List[Quaternion]] = {bn: [] for bn in bnames}
        for f in range(af0, af1 + 1):
            bpy.context.scene.frame_set(f)
            for bn in bnames:
                pb = arm.pose.bones[bn]
                locs_by_bone[bn].append(pb.location.copy())
                quats_by_bone[bn].append(pb.rotation_quaternion.normalized())
        clip_motion: Dict[str, dict] = {}
        for bn in bnames:
            ls = locs_by_bone[bn]
            qs = quats_by_bone[bn]
            lmin = Vector((min(v.x for v in ls), min(v.y for v in ls), min(v.z for v in ls)))
            lmax = Vector((max(v.x for v in ls), max(v.y for v in ls), max(v.z for v in ls)))
            loc_span = (lmax - lmin).length
            max_loc_off = max(v.length for v in ls)
            max_rot_deg = max(math.degrees((q if q.w >= 0.0 else -q).angle) for q in qs)
            # Pairwise angle span relative to frame 0
            q0 = qs[0]
            rot_span_deg = max(math.degrees(q0.rotation_difference(q).angle) for q in qs)
            loop_loc_err = (ls[-1] - ls[0]).length
            loop_rot_deg = math.degrees(qs[-1].rotation_difference(qs[0]).angle)
            clip_motion[bn] = {
                "loc_span": round(loc_span, 5),
                "max_loc": round(max_loc_off, 5),
                "rot_span": round(rot_span_deg, 3),
                "max_rot": round(max_rot_deg, 3),
                "loop_loc": round(loop_loc_err, 5),
                "loop_rot": round(loop_rot_deg, 4),
            }
        bone_motion[cname] = clip_motion

    # Bind textures for crisp QA rendering
    mat = create_clean_pbr_material(mid, for_render=True)
    mobj.data.materials.clear()
    mobj.data.materials.append(mat)

    center = 0.5 * (bmin + bmax)
    span = max(new_dim.x, new_dim.y, new_dim.z)
    cam_d = bpy.data.cameras.new("QACam")
    cam_d.lens = 42
    cam = bpy.data.objects.new("QACam", cam_d)
    bpy.context.scene.collection.objects.link(cam)
    bpy.context.scene.camera = cam

    def shoot(path: Path, loc_offset: Vector):
        cam.location = center + loc_offset
        cam.rotation_euler = (center - cam.location).to_track_quat("-Z", "Y").to_euler()
        bpy.context.scene.render.filepath = str(path)
        bpy.ops.render.render(write_still=True)

    v_34 = Vector((span * 0.98, -span * 1.18, span * 0.52))
    v_side = Vector((span * 1.48, -span * 0.42, span * 0.28))
    v_front34 = Vector((span * 0.72, -span * 1.32, span * 0.48))

    # 1) Rest pose (action cleared)
    arm.animation_data.action = None
    for pb in arm.pose.bones:
        pb.location = Vector((0.0, 0.0, 0.0))
        pb.rotation_quaternion = Quaternion((1.0, 0.0, 0.0, 0.0))
        pb.scale = Vector((1.0, 1.0, 1.0))
    bpy.context.scene.frame_set(1)
    shoot(SCRATCH_DIR / f"{mid}_rest.png", v_34)

    # 2) Idle peak (t=0.25)
    act_i = actions_by_short["Idle"]
    arm.animation_data.action = act_i
    fi0, fi1 = int(round(act_i.frame_range[0])), int(round(act_i.frame_range[1]))
    bpy.context.scene.frame_set(fi0 + (fi1 - fi0) // 4)
    shoot(SCRATCH_DIR / f"{mid}_idle.png", v_34)

    # 3) Run stride peak (t=0.25) — side-3/4 to inspect legs & lean clearly!
    act_r = actions_by_short["Run"]
    arm.animation_data.action = act_r
    fr0, fr1 = int(round(act_r.frame_range[0])), int(round(act_r.frame_range[1]))
    bpy.context.scene.frame_set(fr0 + (fr1 - fr0) // 4)
    shoot(SCRATCH_DIR / f"{mid}_run.png", v_side)

    # 4) Fly peak A (t=0.25 — wing upstroke / twist +)
    act_f = actions_by_short["Fly"]
    arm.animation_data.action = act_f
    ff0, ff1 = int(round(act_f.frame_range[0])), int(round(act_f.frame_range[1]))
    bpy.context.scene.frame_set(ff0 + (ff1 - ff0) // 4)
    shoot(SCRATCH_DIR / f"{mid}_fly_a.png", v_front34)

    # 5) Fly peak B (t=0.75 — wing downstroke / twist -)
    bpy.context.scene.frame_set(ff0 + (3 * (ff1 - ff0)) // 4)
    shoot(SCRATCH_DIR / f"{mid}_fly_b.png", v_front34)

    report = {
        "mid": mid,
        "bones": len(arm.data.bones),
        "tris": tris,
        "orig_tris": orig_tris,
        "verts": len(me.vertices),
        "loose_after": loose_after,
        "mats": mats,
        "uvs": uvs,
        "dim_err_pct": round(dim_err * 100.0, 3),
        "bmin": [round(x, 3) for x in bmin],
        "bmax": [round(x, 3) for x in bmax],
        "actions": {k: (int(round(a.frame_range[0])), int(round(a.frame_range[1]))) for k, a in actions_by_short.items()},
        "take_map": take_map,
        "stretch": stretch_info,
        "max_stretch": round(max_stretch, 2),
        "bone_motion": bone_motion,
        "bytes_before": orig_size,
        "bytes_after": fbx_path.stat().st_size,
    }
    return take_map, report


def compose_qa_sheet(reports: List[dict], qa_sheet_path: Path = QA_SHEET_PATH) -> None:
    from PIL import Image, ImageDraw

    tw, th = 400, 300
    hdr_h = 34
    cols = 5
    sheet = Image.new("RGB", (tw * cols, (th + hdr_h) * len(reports)), (12, 15, 22))
    draw = ImageDraw.Draw(sheet)
    labels = ["Rest (3/4)", "Idle (t=0.25)", "Run (side t=0.25)", "Fly A (t=0.25)", "Fly B (t=0.75)"]
    keys = ["rest", "idle", "run", "fly_a", "fly_b"]

    for r, rep in enumerate(reports):
        mid = rep["mid"]
        y0 = r * (th + hdr_h)
        kb_b = rep["bytes_before"] // 1024
        kb_a = rep["bytes_after"] // 1024
        title = (
            f"{mid} | bones={rep['bones']} | tris={rep['tris']} | verts={rep['verts']} (loose=0) | "
            f"dim_err={rep['dim_err_pct']:.2f}% | stretch={rep['stretch']} | {kb_b}KB->{kb_a}KB"
        )
        draw.rectangle([0, y0, tw * cols, y0 + hdr_h], fill=(22, 27, 40))
        draw.text((10, y0 + 10), title, fill=(230, 240, 255))
        for c, (k, lbl) in enumerate(zip(keys, labels)):
            p = SCRATCH_DIR / f"{mid}_{k}.png"
            if p.exists():
                im = Image.open(p).convert("RGB")
                sheet.paste(im, (c * tw, y0 + hdr_h))
            draw.rectangle([c * tw + 6, y0 + hdr_h + 6, c * tw + 132, y0 + hdr_h + 24], fill=(10, 12, 18))
            draw.text((c * tw + 11, y0 + hdr_h + 9), lbl, fill=(255, 232, 125))

    qa_sheet_path.parent.mkdir(parents=True, exist_ok=True)
    sheet.save(qa_sheet_path, optimize=True)
    print(f"[QA SHEET] {qa_sheet_path} ({qa_sheet_path.stat().st_size // 1024} KB)", flush=True)


# ---------------------------------------------------------------------------
# Main Pipeline
# ---------------------------------------------------------------------------

ORIG_CACHE_DIR = Path("/tmp/mounts_part1_orig")


def ensure_orig_source(mid: str, repo_fbx: Path) -> Path:
    import shutil
    ORIG_CACHE_DIR.mkdir(parents=True, exist_ok=True)
    cached = ORIG_CACHE_DIR / f"{mid}.fbx"
    if not cached.exists():
        shutil.copy2(repo_fbx, cached)
    return cached


def _world_bbox(obj: bpy.types.Object) -> Tuple[Vector, Vector]:
    mw = obj.matrix_world
    wpts = [mw @ v.co for v in obj.data.vertices]
    return (
        Vector((min(p.x for p in wpts), min(p.y for p in wpts), min(p.z for p in wpts))),
        Vector((max(p.x for p in wpts), max(p.y for p in wpts), max(p.z for p in wpts))),
    )


def strip_existing_armature(mid: str, obj: bpy.types.Object) -> Tuple[int, Vector, Vector]:
    """Reset any imported armature to identity rest pose, unparent mesh keeping transform,
    delete Armature modifiers/vertex groups/objects/actions, and return pre-strip tris & world bbox."""
    old_arms = [o for o in bpy.data.objects if o.type == "ARMATURE"]
    for a in old_arms:
        if a.animation_data:
            a.animation_data.action = None
            for tr in list(a.animation_data.nla_tracks):
                a.animation_data.nla_tracks.remove(tr)
            a.animation_data_clear()
        for pb in a.pose.bones:
            pb.location = Vector((0.0, 0.0, 0.0))
            pb.rotation_quaternion = Quaternion((1.0, 0.0, 0.0, 0.0))
            pb.rotation_euler = Euler((0.0, 0.0, 0.0), "XYZ")
            pb.scale = Vector((1.0, 1.0, 1.0))

    bpy.context.scene.frame_set(1)
    bpy.context.view_layer.update()

    pre_tris = count_tris(obj.data)
    pre_bmin, pre_bmax = _world_bbox(obj)

    # Remove Armature modifiers and vertex groups cleanly
    for md in list(obj.modifiers):
        if md.type == "ARMATURE":
            obj.modifiers.remove(md)
    if obj.vertex_groups:
        obj.vertex_groups.clear()

    # Unparent mesh preserving exact world transform
    if obj.parent is not None:
        mw = obj.matrix_world.copy()
        obj.parent = None
        obj.matrix_parent_inverse = Matrix.Identity(4)
        obj.matrix_world = mw

    # Delete old armature objects and datablocks + purge imported actions so only new clips export
    for a in old_arms:
        bpy.data.objects.remove(a, do_unlink=True)
    for act in list(bpy.data.actions):
        bpy.data.actions.remove(act, do_unlink=True)
    for ad in list(bpy.data.armatures):
        if ad.users == 0:
            bpy.data.armatures.remove(ad, do_unlink=True)

    bpy.context.view_layer.update()
    if old_arms:
        print(f"  [{mid}] Stripped {len(old_arms)} existing armature(s) and purged old actions", flush=True)
    return pre_tris, pre_bmin, pre_bmax


def process_mount(mid: str) -> dict:
    fbx_path = MODELS_DIR / f"{mid}.fbx"
    meta_path = MODELS_DIR / f"{mid}.fbx.meta"
    assert fbx_path.exists(), f"Missing {fbx_path}"
    assert meta_path.exists(), f"Missing {meta_path}"
    src_fbx = ensure_orig_source(mid, fbx_path)
    orig_size = src_fbx.stat().st_size

    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.scene.render.fps = FPS
    bpy.context.scene.render.fps_base = 1.0
    bpy.ops.import_scene.fbx(filepath=str(src_fbx))

    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    assert len(meshes) == 1, f"{mid}: expected 1 mesh, got {len(meshes)}"
    obj = meshes[0]
    obj.name = mid
    obj.data.name = f"{mid}_Mesh"

    # Strip any pre-existing armature/actions before applying transforms so rest pose is preserved verbatim
    pre_tris, pre_bmin, pre_bmax = strip_existing_armature(mid, obj)

    # Apply imported transform so Blender Z-up, nose -Y, left +X is pure (0,0,0)
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

    post_bmin, post_bmax = _world_bbox(obj)
    apply_err = max(
        max(abs(post_bmin[k] - pre_bmin[k]), abs(post_bmax[k] - pre_bmax[k])) for k in range(3)
    )
    assert apply_err < 0.02, (
        f"{mid}: transform_apply bbox drift {apply_err:.4f}m "
        f"(pre {pre_bmin}..{pre_bmax} vs post {post_bmin}..{post_bmax})"
    )

    orig_tris = count_tris(obj.data)
    assert orig_tris == pre_tris, f"{mid}: tri count changed during strip/apply {pre_tris} -> {orig_tris}!"
    v_before, v_after, loose_stripped = strip_loose_vertices(obj)
    tris_after = count_tris(obj.data)
    assert tris_after == orig_tris, f"{mid}: tri count changed {orig_tris} -> {tris_after}!"

    orig_bmin, orig_bmax = get_bbox(obj.data)
    for poly in obj.data.polygons:
        poly.use_smooth = True

    # Ensure single clean material slot named Mat_<id> (zero embedded textures!)
    mat_name = f"Mat_{mid}"
    clean_mat = create_clean_pbr_material(mid, for_render=False)
    clean_mat.name = mat_name
    obj.data.materials.clear()
    obj.data.materials.append(clean_mat)

    # Build mount-specific armature, skin weights, and 3 looping actions
    bone_defs, weight_fn, fallback_bone, pose_fns = RIG_BUILDERS[mid](obj.data)
    bone_names = [b[0] for b in bone_defs]
    arm_obj = build_armature("Armature", bone_defs)
    skin_stats = apply_skin_weights(obj, arm_obj, bone_names, weight_fn, fallback_bone)

    actions = []
    for cname, f0, f1 in CLIP_SPECS:
        act = bake_action(arm_obj, cname, f0, f1, pose_fns[cname])
        actions.append(act)

    # Reset scene to Idle frame 1 rest-compatible state before export
    arm_obj.animation_data.action = actions[0]
    bpy.context.scene.frame_start = 1
    bpy.context.scene.frame_end = 61
    bpy.context.scene.frame_set(1)

    # Export FBX (armature + skinned mesh + 3 baked actions, axis matching Unity Y-up, +Z forward)
    bpy.ops.object.select_all(action="DESELECT")
    arm_obj.select_set(True)
    obj.select_set(True)
    bpy.context.view_layer.objects.active = arm_obj

    bpy.ops.export_scene.fbx(
        filepath=str(fbx_path),
        use_selection=True,
        object_types={"ARMATURE", "MESH"},
        global_scale=1.0,
        apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_UNITS",
        bake_space_transform=False,
        add_leaf_bones=False,
        use_mesh_modifiers=True,
        mesh_smooth_type="FACE",
        use_tspace=True,
        bake_anim=True,
        bake_anim_use_all_bones=True,
        bake_anim_use_nla_strips=False,
        bake_anim_use_all_actions=True,
        bake_anim_force_startend_keying=True,
        bake_anim_step=1.0,
        bake_anim_simplify_factor=0.0,
        axis_forward="-Z",
        axis_up="Y",
        path_mode="RELATIVE",
        embed_textures=False,
    )

    # Re-import verify & render QA frames
    take_map, rep = verify_and_render_qa(mid, fbx_path, orig_bmin, orig_bmax, orig_tris, orig_size)
    rep["loose_stripped"] = loose_stripped
    rep["verts_before"] = v_before
    rep["verts_after"] = v_after
    rep["skin_stats"] = skin_stats
    rep["apply_err_m"] = round(apply_err, 5)

    # Surgically update .fbx.meta preserving guid + externalObjects + bakeAxisConversion: 0
    patch_fbx_meta(meta_path, mid, take_map)

    print(
        f"[OK] {mid} | loose_stripped={loose_stripped} ({v_before}->{v_after}) | "
        f"bones={rep['bones']} | tris={rep['tris']} | apply_err={rep['apply_err_m']:.5f}m | "
        f"dim_err={rep['dim_err_pct']:.3f}% | stretch={rep['stretch']} | max_inf={skin_stats['max_inf']} | "
        f"size={orig_size // 1024}KB->{rep['bytes_after'] // 1024}KB | "
        f"takes={list(take_map.values())}",
        flush=True,
    )
    return rep


def parse_args() -> argparse.Namespace:
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    parser = argparse.ArgumentParser(description="Rig, animate, export, and QA mount FBXs (part 1).")
    parser.add_argument(
        "--only",
        type=str,
        default="",
        help="Comma-separated subset of mount IDs to process (e.g. mount_anu_solaris_skiff,mount_anu_zephyr_speeder).",
    )
    parser.add_argument(
        "--qa-sheet",
        type=str,
        default="",
        help="Optional output path override for the QA contact sheet PNG.",
    )
    return parser.parse_args(argv)


def main():
    args = parse_args()
    if args.only.strip():
        selected = [x.strip() for x in args.only.split(",") if x.strip()]
        unknown = [x for x in selected if x not in MOUNTS]
        assert not unknown, f"Unknown mount ID(s) in --only: {unknown} (valid: {MOUNTS})"
    else:
        selected = list(MOUNTS)

    qa_sheet_path = Path(args.qa_sheet) if args.qa_sheet.strip() else QA_SHEET_PATH
    SCRATCH_DIR.mkdir(parents=True, exist_ok=True)
    reports = []
    for mid in selected:
        reports.append(process_mount(mid))
    compose_qa_sheet(reports, qa_sheet_path)

    # Also validate exact metrics summary including per-bone motion spans
    print("=== SUMMARY ===", flush=True)
    for rep in reports:
        assert rep["loose_after"] == 0, f"{rep['mid']}: loose verts remain!"
        assert rep["tris"] == rep["orig_tris"], f"{rep['mid']}: tris mismatch!"
        assert rep["dim_err_pct"] < 1.0, f"{rep['mid']}: dim error >= 1% ({rep['dim_err_pct']}%)!"
        assert rep["mats"] == [f"Mat_{rep['mid']}"], f"{rep['mid']}: mat mismatch {rep['mats']}!"
        print(
            f"  {rep['mid']:26s} bones={rep['bones']:2d} tris={rep['tris']} "
            f"loose_stripped={rep['loose_stripped']:6d} "
            f"verts={rep['verts_after']:5d} dim_err={rep['dim_err_pct']:.3f}% "
            f"max_stretch={rep['max_stretch']:.2f} "
            f"actions={rep['actions']} "
            f"bytes={rep['bytes_before']//1024}KB->{rep['bytes_after']//1024}KB",
            flush=True,
        )
        for cname in ("Idle", "Run", "Fly"):
            cm = rep["bone_motion"][cname]
            moved = [
                f"{bn}(loc={m['loc_span']:.4f}m/max={m['max_loc']:.4f}m, rot={m['max_rot']:.2f}d/span={m['rot_span']:.2f}d, loop={m['loop_loc']:.4f}m/{m['loop_rot']:.3f}d)"
                for bn, m in cm.items()
                if m["loc_span"] > 1e-4 or m["max_loc"] > 1e-4 or m["max_rot"] > 1e-3 or m["rot_span"] > 1e-3
            ]
            body_m = cm.get("Body")
            body_str = (
                f"Body[loc={body_m['loc_span']:.4f}m, max_rot={body_m['max_rot']:.2f}d]"
                if body_m
                else ""
            )
            print(f"    {cname:4s}: {body_str} active={moved if moved else ['NONE (exact identity)']}", flush=True)


if __name__ == "__main__":
    main()
