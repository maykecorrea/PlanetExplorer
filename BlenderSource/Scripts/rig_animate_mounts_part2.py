#!/usr/bin/env python3
"""
Rig, skin, animate (Idle/Run/Fly Legacy loops), export, patch .fbx.meta,
re-import verify, and render a visual QA contact sheet for the 7 wingless
BioCyber mounts (part 2):

  1. mount_anu_khor_lupine        (CyberLupine quadruped cyber-wolf)
  2. mount_chrono_prism_steed     (ChronoSteed faceted crystal steed, 45 islands)
  3. mount_mycelium_stag          (SporeGuardian antlered fungal stag)
  4. mount_solar_comet_steed      (SolarComet fiery comet prow + plasma tail)
  5. mount_eclipse_strider        (EclipseStrider 6-legged strider + floating halo)
  6. mount_spectral_aurora_steed  (SpectralAuroraSteed ethereal ribbon steed)
  7. mount_astral_siren_leviathan (AstralHippocampus siren + coiled serpent tail)

Usage (headless Blender 4.0.2, stripping pyenv shims so Blender uses system numpy):
  env -u PYENV_VERSION -u PYENV_ROOT \
    PATH="$(echo "$PATH" | tr ':' '\\n' | grep -v pyenv | paste -sd:)" \
    /usr/bin/blender --background --python BlenderSource/Scripts/rig_animate_mounts_part2.py

NOTE (updated multi-joint anatomical rigs):
  For the current anatomical multi-joint re-rigs of all 7 mounts above (plus the
  4 winged BioCyber creature mounts from rig_animate_mounts_part1.py), use:
    python3 BlenderSource/Scripts/re_rig_mounts_anatomical_aaa.py [--only <id>] [--qa-dir <dir>]
  which runs the per-mount recipes in BlenderSource/Scripts/mount_recipes/ against
  clean static source FBXs from commit ff32d489a without modifying .fbx.meta files.
"""

from __future__ import annotations

import hashlib
import math
import os
import re
import shutil
import struct
from collections import deque
from pathlib import Path
from typing import Callable, Dict, List, Optional, Tuple

import bmesh
import bpy
from mathutils import Euler, Matrix, Quaternion, Vector
from mathutils.kdtree import KDTree

REPO_ROOT = Path(__file__).resolve().parents[2]
MODELS_DIR = REPO_ROOT / "Game" / "Assets" / "Resources" / "Models" / "Mounts"
TEX_DIR = REPO_ROOT / "Game" / "Assets" / "Resources" / "Textures" / "Mounts"
QA_DIR = Path(
    os.environ.get(
        "MOUNT_RIG_QA_DIR",
        "/home/antigravity/.gemini/jetski/brain/v1/default/jetski_remote_agents_3p_devbox/983b108c-e908-451b-a069-fa2ba65ec636",
    )
)
QA_SHEET_PATH = QA_DIR / "mounts_rig_part2_qa.png"
SCRATCH_DIR = Path("/tmp/mounts_rig_part2_qa")
ORIG_CACHE_DIR = Path("/tmp/mounts_part2_orig")

FPS = 30
CLIP_SPECS: List[Tuple[str, int, int]] = [
    ("Idle", 1, 61),  # 2.00 s loop
    ("Run", 1, 31),   # 1.00 s loop
    ("Fly", 1, 41),   # 1.33 s loop
]

MOUNTS: List[str] = [
    "mount_anu_khor_lupine",
    "mount_chrono_prism_steed",
    "mount_mycelium_stag",
    "mount_solar_comet_steed",
    "mount_eclipse_strider",
    "mount_spectral_aurora_steed",
    "mount_astral_siren_leviathan",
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
    -ry rolls Left (+X) UP (+Z); +ry rolls Right (-X) UP (+Z).
    +rz yaws nose (-Y) toward +X (Left) and tail (+Y) toward -X (Right).
    """
    return Euler((math.radians(rx), math.radians(ry), math.radians(rz)), "XYZ").to_matrix()


# ---------------------------------------------------------------------------
# Mesh Cleanup & Welded Island Detection
# ---------------------------------------------------------------------------

def strip_loose_vertices(obj: bpy.types.Object) -> Tuple[int, int, int]:
    """Remove all vertices not referenced by any polygon while preserving faces, UVs, and normals."""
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


def get_bbox(me: bpy.types.Mesh) -> Tuple[Vector, Vector]:
    xs = [v.co.x for v in me.vertices]
    ys = [v.co.y for v in me.vertices]
    zs = [v.co.z for v in me.vertices]
    return Vector((min(xs), min(ys), min(zs))), Vector((max(xs), max(ys), max(zs)))


def build_island_assignments(
    me: bpy.types.Mesh,
    min_main_verts: int = 4000,
    weld_dist: float = 0.01,
) -> Dict[int, Vector]:
    """Find disconnected welded islands smaller than min_main_verts and map every
    original vertex belonging to those islands to its island centroid.
    Guarantees zero original edges cross any island boundary (zero shard tearing!).
    """
    bm = bmesh.new()
    bm.from_mesh(me)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=weld_dist)
    bm.verts.ensure_lookup_table()

    seen = set()
    islands: List[Tuple[int, Vector, List[Vector]]] = []
    for v in bm.verts:
        if v.index in seen:
            continue
        q = deque([v])
        seen.add(v.index)
        pts: List[Vector] = []
        while q:
            u = q.popleft()
            pts.append(u.co.copy())
            for e in u.link_edges:
                w = e.other_vert(u)
                if w.index not in seen:
                    seen.add(w.index)
                    q.append(w)
        if not pts:
            continue
        c = sum(pts, Vector((0.0, 0.0, 0.0))) / float(len(pts))
        islands.append((len(pts), c, pts))
    bm.free()

    if len(islands) <= 1:
        return {}

    # Build one KDTree holding all welded vertices tagged with their island index
    total_pts = sum(len(pts) for _, _, pts in islands)
    kd = KDTree(total_pts)
    idx_cursor = 0
    for isl_id, (_, _, pts) in enumerate(islands):
        for p in pts:
            kd.insert(p, isl_id)
            idx_cursor += 1
    kd.balance()

    bm_orig = bmesh.new()
    bm_orig.from_mesh(me)
    bm_orig.verts.ensure_lookup_table()
    seen_orig = set()
    vert_to_centroid: Dict[int, Vector] = {}
    vert_to_isl: Dict[int, int] = {}

    for v in bm_orig.verts:
        if v.index in seen_orig:
            continue
        q = deque([v])
        seen_orig.add(v.index)
        comp_indices: List[int] = []
        votes: Dict[int, int] = {}
        while q:
            u = q.popleft()
            comp_indices.append(u.index)
            _, isl_id, _ = kd.find(u.co)
            votes[isl_id] = votes.get(isl_id, 0) + 1
            for e in u.link_edges:
                w = e.other_vert(u)
                if w.index not in seen_orig:
                    seen_orig.add(w.index)
                    q.append(w)
        best_isl = max(votes.items(), key=lambda kv: kv[1])[0]
        isl_count, isl_centroid, _ = islands[best_isl]
        for vi in comp_indices:
            vert_to_isl[vi] = best_isl
        if isl_count < min_main_verts:
            for vi in comp_indices:
                vert_to_centroid[vi] = isl_centroid
    bm_orig.free()

    cross_edges = sum(
        1 for e in me.edges if vert_to_isl.get(e.vertices[0]) != vert_to_isl.get(e.vertices[1])
    )
    assert cross_edges == 0, f"Island split left {cross_edges} cross-boundary edges!"
    return vert_to_centroid


def detect_welded_island_mask(me: bpy.types.Mesh, pred_fn) -> set:
    """Identify vertex indices belonging to separate geometrically welded islands matching pred_fn."""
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

    cross_edges = sum(1 for e in me.edges if (e.vertices[0] in result) != (e.vertices[1] in result))
    assert cross_edges == 0, f"detect_welded_island_mask left {cross_edges} cross-boundary edges!"
    return result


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
) -> Dict[str, object]:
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
    """Bake seamless looping action on frames f0..f1 with LINEAR keys & exact f0 == f1 equality."""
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

def make_anu_khor_lupine_rig(me: bpy.types.Mesh):
    """Standing cyber-wolf: 0.92 x 3.20 x 2.07m, nose -Y, 4 articulated 2-seg legs."""
    bones = [
        ("Root",     ( 0.00,  0.00, 0.00), ( 0.00,  0.00, 0.90), None),
        ("Spine",    ( 0.00,  0.24, 1.18), ( 0.00, -0.28, 1.24), "Root"),
        ("Chest",    ( 0.00, -0.28, 1.24), ( 0.00, -0.78, 1.32), "Spine"),
        ("Neck",     ( 0.00, -0.76, 1.36), ( 0.00, -1.06, 1.58), "Chest"),
        ("Head",     ( 0.00, -1.06, 1.58), ( 0.00, -1.58, 1.60), "Neck"),
        ("Tail_1",   ( 0.00,  0.90, 1.18), ( 0.00,  1.26, 0.88), "Spine"),
        ("Tail_2",   ( 0.00,  1.26, 0.88), ( 0.00,  1.58, 0.62), "Tail_1"),
        ("Leg_FL_1", ( 0.28, -0.60, 1.02), ( 0.30, -0.56, 0.50), "Chest"),
        ("Leg_FL_2", ( 0.30, -0.56, 0.50), ( 0.31, -0.66, 0.04), "Leg_FL_1"),
        ("Leg_FR_1", (-0.28, -0.60, 1.02), (-0.30, -0.56, 0.50), "Chest"),
        ("Leg_FR_2", (-0.30, -0.56, 0.50), (-0.31, -0.66, 0.04), "Leg_FR_1"),
        ("Leg_BL_1", ( 0.28,  0.72, 1.04), ( 0.28,  0.96, 0.52), "Spine"),
        ("Leg_BL_2", ( 0.28,  0.96, 0.52), ( 0.28,  0.88, 0.03), "Leg_BL_1"),
        ("Leg_BR_1", (-0.28,  0.72, 1.04), (-0.28,  0.96, 0.52), "Spine"),
        ("Leg_BR_2", (-0.28,  0.96, 0.52), (-0.28,  0.88, 0.03), "Leg_BR_1"),
    ]

    def weights(_vi: int, p: Vector) -> Dict[str, float]:
        x, y, z = p.x, p.y, p.z
        w: Dict[str, float] = {}

        # Neck & Head in front y < -0.74, z > 1.18
        neck_mask = smoothstep(-0.68, -0.94, y) * smoothstep(1.12, 1.42, z)
        if neck_mask > 1e-4:
            head_f = smoothstep(-0.98, -1.24, y)
            w["Neck"] = neck_mask * (1.0 - head_f)
            w["Head"] = neck_mask * head_f

        # Tail behind rump y > 0.90; beyond y=1.16 zero leg verts exist so tail_tip covers all Z!
        tail_mask = smoothstep(0.90, 1.16, y) * smoothstep(0.48, 0.68, z) * smoothstep(1.40, 1.10, z)
        tail_tip = smoothstep(1.16, 1.28, y)
        tail_mask = max(tail_mask, tail_tip)
        if tail_mask > 1e-4:
            t2 = smoothstep(1.16, 1.40, y)
            w["Tail_1"] = tail_mask * (1.0 - t2)
            w["Tail_2"] = tail_mask * t2

        non_ht = max(0.0, 1.0 - neck_mask - tail_mask)
        if non_ht > 1e-4:
            # Four legs below belly z < 1.06; extend rear Y cutoff past hind hocks (y=1.13)
            leg_mask = smoothstep(1.06, 0.76, z) * smoothstep(1.36, 1.16, y) * non_ht
            if leg_mask > 1e-4:
                fb = smoothstep(-0.12, 0.36, y)
                lr = smoothstep(-0.07, 0.07, x)
                lower = smoothstep(0.62, 0.38, z)
                for lbl, m in (
                    ("FL", (1.0 - fb) * lr),
                    ("FR", (1.0 - fb) * (1.0 - lr)),
                    ("BL", fb * lr),
                    ("BR", fb * (1.0 - lr)),
                ):
                    lm = leg_mask * m
                    if lm > 1e-4:
                        w[f"Leg_{lbl}_1"] = lm * (1.0 - lower)
                        w[f"Leg_{lbl}_2"] = lm * lower

            rem = max(0.0, 1.0 - sum(w.values()))
            if rem > 1e-4:
                chest_f = smoothstep(0.05, -0.45, y)
                w["Chest"] = w.get("Chest", 0.0) + rem * chest_f
                w["Spine"] = w.get("Spine", 0.0) + rem * (1.0 - chest_f)
        return w

    def pose_idle(t: float):
        tau = 2.0 * math.pi * t
        br = math.sin(tau)
        return {
            "Spine": (rot_xyz_deg(0.9 * br, 0.6 * math.sin(tau + 0.5), 0.0), Vector((0.0, 0.0, 0.016 * br))),
            "Chest": (rot_xyz_deg(-2.0 * br, 0.0, 0.0), None),
            "Neck": (rot_xyz_deg(1.8 * math.sin(tau - 0.3), 0.0, 4.5 * math.sin(tau)), None),
            "Head": (rot_xyz_deg(-3.0 * math.sin(tau - 0.6), 2.0 * math.sin(tau), 6.5 * math.sin(tau - 0.25)), None),
            "Tail_1": (rot_xyz_deg(3.0 * br, 0.0, 10.0 * math.sin(tau)), None),
            "Tail_2": (rot_xyz_deg(4.5 * math.sin(tau - 0.55), 0.0, 16.0 * math.sin(tau - 0.65)), None),
        }

    def pose_run(t: float):
        tau = 2.0 * math.pi * t
        # Energetic rotary wolf gallop
        fl = math.sin(tau)
        fr = math.sin(tau + 0.45)
        bl = math.sin(tau + math.pi + 0.15)
        br = math.sin(tau + math.pi - 0.30)
        return {
            "Spine": (rot_xyz_deg(3.5 + 7.5 * math.sin(tau - 0.2), 1.8 * math.cos(tau), 0.0), Vector((0.0, 0.0, 0.08 * math.cos(tau) + 0.03))),
            "Chest": (rot_xyz_deg(-6.5 * math.sin(tau + 0.15), 0.0, 0.0), None),
            "Neck": (rot_xyz_deg(7.5 + 4.5 * math.cos(tau), 0.0, 0.0), None),
            "Head": (rot_xyz_deg(-8.0 - 4.0 * math.cos(tau - 0.25), 0.0, 0.0), None),
            "Tail_1": (rot_xyz_deg(-14.0 + 7.0 * math.sin(tau - 0.4), 0.0, 7.0 * math.cos(tau)), None),
            "Tail_2": (rot_xyz_deg(-10.0 + 11.0 * math.sin(tau - 0.9), 0.0, 11.0 * math.cos(tau - 0.6)), None),
            "Leg_FL_1": (rot_xyz_deg(28.0 * fl, 0.0, 0.0), None),
            "Leg_FL_2": (rot_xyz_deg(max(0.0, fl) * 24.0 + 6.0, 0.0, 0.0), None),
            "Leg_FR_1": (rot_xyz_deg(28.0 * fr, 0.0, 0.0), None),
            "Leg_FR_2": (rot_xyz_deg(max(0.0, fr) * 24.0 + 6.0, 0.0, 0.0), None),
            "Leg_BL_1": (rot_xyz_deg(28.0 * bl, 0.0, 0.0), None),
            "Leg_BL_2": (rot_xyz_deg(-max(0.0, -bl) * 20.0 - 4.0, 0.0, 0.0), None),
            "Leg_BR_1": (rot_xyz_deg(28.0 * br, 0.0, 0.0), None),
            "Leg_BR_2": (rot_xyz_deg(-max(0.0, -br) * 20.0 - 4.0, 0.0, 0.0), None),
        }

    def pose_fly(t: float):
        tau = 2.0 * math.pi * t
        s = math.sin(tau)
        # Buoyant celestial wolf sky-stride (extended leaping paws + flowing tail!)
        return {
            "Spine": (rot_xyz_deg(-4.0 + 4.0 * s, 2.2 * math.cos(tau), 0.0), Vector((0.0, 0.0, 0.12 * math.sin(tau - 1.1)))),
            "Chest": (rot_xyz_deg(-3.5 * math.sin(tau + 0.3), 0.0, 0.0), None),
            "Neck": (rot_xyz_deg(5.5 + 3.0 * math.cos(tau), 0.0, 0.0), None),
            "Head": (rot_xyz_deg(-8.5 - 2.5 * math.cos(tau - 0.3), 0.0, 0.0), None),
            "Tail_1": (rot_xyz_deg(-18.0 + 6.0 * math.sin(tau - 0.4), 0.0, 10.0 * math.sin(tau)), None),
            "Tail_2": (rot_xyz_deg(-12.0 + 10.0 * math.sin(tau - 0.9), 0.0, 16.0 * math.sin(tau - 0.7)), None),
            "Leg_FL_1": (rot_xyz_deg(-18.0 + 16.0 * math.sin(tau), 0.0, 0.0), None),
            "Leg_FL_2": (rot_xyz_deg(18.0 + 10.0 * math.sin(tau - 0.4), 0.0, 0.0), None),
            "Leg_FR_1": (rot_xyz_deg(-18.0 + 16.0 * math.sin(tau + 0.5), 0.0, 0.0), None),
            "Leg_FR_2": (rot_xyz_deg(18.0 + 10.0 * math.sin(tau + 0.1), 0.0, 0.0), None),
            "Leg_BL_1": (rot_xyz_deg(24.0 + 14.0 * math.sin(tau + math.pi), 0.0, 0.0), None),
            "Leg_BL_2": (rot_xyz_deg(16.0 + 8.0 * math.sin(tau + math.pi - 0.4), 0.0, 0.0), None),
            "Leg_BR_1": (rot_xyz_deg(24.0 + 14.0 * math.sin(tau + math.pi + 0.5), 0.0, 0.0), None),
            "Leg_BR_2": (rot_xyz_deg(16.0 + 8.0 * math.sin(tau + math.pi + 0.1), 0.0, 0.0), None),
        }

    return bones, weights, "Spine", {"Idle": pose_idle, "Run": pose_run, "Fly": pose_fly}


def make_chrono_prism_steed_rig(me: bpy.types.Mesh):
    """Faceted crystal steed: 1.08 x 3.07 x 3.19m, nose -Y, 45 floating shards!
    Every detached crystal island rides uniformly on its centroid's bone (zero shard shear!).
    """
    island_centroids = build_island_assignments(me, min_main_verts=5000, weld_dist=0.01)
    print(f"  [chrono_prism_steed] Pinned {len(island_centroids)} floating shard verts to rigid island centroids", flush=True)

    bones = [
        ("Root",     ( 0.00,  0.00, 0.00), ( 0.00,  0.00, 1.25), None),
        ("Spine",    ( 0.00,  0.30, 1.85), ( 0.00, -0.25, 1.88), "Root"),
        ("Chest",    ( 0.00, -0.25, 1.88), ( 0.00, -0.70, 2.02), "Spine"),
        ("Neck",     ( 0.00, -0.72, 2.08), ( 0.00, -1.04, 2.58), "Chest"),
        ("Head",     ( 0.00, -1.04, 2.58), ( 0.00, -1.52, 2.75), "Neck"),
        ("Tail_1",   ( 0.00,  0.86, 1.88), ( 0.00,  1.18, 1.70), "Spine"),
        ("Tail_2",   ( 0.00,  1.18, 1.70), ( 0.00,  1.50, 1.50), "Tail_1"),
        ("Leg_FL_1", ( 0.28, -0.58, 1.50), ( 0.29, -0.56, 0.80), "Chest"),
        ("Leg_FL_2", ( 0.29, -0.56, 0.80), ( 0.30, -0.58, 0.04), "Leg_FL_1"),
        ("Leg_FR_1", (-0.32, -0.58, 1.50), (-0.34, -0.56, 0.80), "Chest"),
        ("Leg_FR_2", (-0.34, -0.56, 0.80), (-0.35, -0.58, 0.04), "Leg_FR_1"),
        ("Leg_BL_1", ( 0.25,  0.82, 1.56), ( 0.25,  0.96, 0.82), "Spine"),
        ("Leg_BL_2", ( 0.25,  0.96, 0.82), ( 0.25,  0.98, 0.04), "Leg_BL_1"),
        ("Leg_BR_1", (-0.30,  0.82, 1.56), (-0.30,  0.96, 0.82), "Spine"),
        ("Leg_BR_2", (-0.30,  0.96, 0.82), (-0.30,  0.98, 0.04), "Leg_BR_1"),
    ]

    def region_weights(p: Vector) -> Dict[str, float]:
        x, y, z = p.x, p.y, p.z
        w: Dict[str, float] = {}

        neck_mask = smoothstep(-0.62, -0.92, y) * smoothstep(1.92, 2.24, z)
        if neck_mask > 1e-4:
            head_f = smoothstep(2.48, 2.74, z) * 0.55 + smoothstep(-0.98, -1.24, y) * 0.45
            head_f = clamp(head_f)
            w["Neck"] = neck_mask * (1.0 - head_f)
            w["Head"] = neck_mask * head_f

        tail_mask = smoothstep(0.92, 1.16, y) * smoothstep(1.15, 1.45, z)
        if tail_mask > 1e-4:
            t2 = smoothstep(1.18, 1.40, y)
            w["Tail_1"] = tail_mask * (1.0 - t2)
            w["Tail_2"] = tail_mask * t2

        non_ht = max(0.0, 1.0 - neck_mask - tail_mask)
        if non_ht > 1e-4:
            leg_mask = smoothstep(1.62, 1.24, z) * non_ht
            if leg_mask > 1e-4:
                fb = smoothstep(-0.08, 0.42, y)
                lr = smoothstep(-0.09, 0.05, x)  # slight -0.02 centerline offset
                lower = smoothstep(0.96, 0.68, z)
                for lbl, m in (
                    ("FL", (1.0 - fb) * lr),
                    ("FR", (1.0 - fb) * (1.0 - lr)),
                    ("BL", fb * lr),
                    ("BR", fb * (1.0 - lr)),
                ):
                    lm = leg_mask * m
                    if lm > 1e-4:
                        w[f"Leg_{lbl}_1"] = lm * (1.0 - lower)
                        w[f"Leg_{lbl}_2"] = lm * lower

            rem = max(0.0, 1.0 - sum(w.values()))
            if rem > 1e-4:
                chest_f = smoothstep(0.08, -0.45, y)
                w["Chest"] = w.get("Chest", 0.0) + rem * chest_f
                w["Spine"] = w.get("Spine", 0.0) + rem * (1.0 - chest_f)
        return w

    def weights(vi: int, p: Vector) -> Dict[str, float]:
        if vi in island_centroids:
            # Rigidly bind each floating crystal shard to its dominant centroid bone
            rw = region_weights(island_centroids[vi])
            if rw:
                best = max(rw.items(), key=lambda kv: kv[1])[0]
                return {best: 1.0}
        return region_weights(p)

    def pose_idle(t: float):
        tau = 2.0 * math.pi * t
        br = math.sin(tau)
        return {
            "Spine": (rot_xyz_deg(0.9 * br, 0.6 * math.sin(tau + 0.5), 0.0), Vector((0.0, 0.0, 0.02 * br))),
            "Chest": (rot_xyz_deg(-1.8 * br, 0.0, 0.0), None),
            "Neck": (rot_xyz_deg(2.0 * math.sin(tau - 0.3), 0.0, 3.5 * math.sin(tau)), None),
            "Head": (rot_xyz_deg(-3.2 * math.sin(tau - 0.6), 1.5 * math.sin(tau), 5.0 * math.sin(tau - 0.25)), None),
            "Tail_1": (rot_xyz_deg(3.0 * br, 0.0, 8.0 * math.sin(tau)), None),
            "Tail_2": (rot_xyz_deg(4.0 * math.sin(tau - 0.55), 0.0, 13.0 * math.sin(tau - 0.65)), None),
        }

    def pose_run(t: float):
        tau = 2.0 * math.pi * t
        fl = math.sin(tau)
        fr = math.sin(tau + 0.40)
        bl = math.sin(tau + math.pi + 0.20)
        br = math.sin(tau + math.pi - 0.20)
        return {
            "Spine": (rot_xyz_deg(3.0 + 6.0 * math.sin(tau - 0.2), 1.5 * math.cos(tau), 0.0), Vector((0.0, 0.0, 0.09 * math.cos(tau) + 0.02))),
            "Chest": (rot_xyz_deg(-5.2 * math.sin(tau + 0.15), 0.0, 0.0), None),
            "Neck": (rot_xyz_deg(5.5 + 4.5 * math.cos(tau), 0.0, 0.0), None),
            "Head": (rot_xyz_deg(-6.0 - 4.0 * math.cos(tau - 0.25), 0.0, 0.0), None),
            "Tail_1": (rot_xyz_deg(-10.0 + 6.0 * math.sin(tau - 0.4), 0.0, 7.0 * math.cos(tau)), None),
            "Tail_2": (rot_xyz_deg(-8.0 + 9.0 * math.sin(tau - 0.9), 0.0, 12.0 * math.cos(tau - 0.6)), None),
            "Leg_FL_1": (rot_xyz_deg(24.0 * fl, 0.0, 0.0), None),
            "Leg_FL_2": (rot_xyz_deg(max(0.0, fl) * 20.0 + 5.0, 0.0, 0.0), None),
            "Leg_FR_1": (rot_xyz_deg(24.0 * fr, 0.0, 0.0), None),
            "Leg_FR_2": (rot_xyz_deg(max(0.0, fr) * 20.0 + 5.0, 0.0, 0.0), None),
            "Leg_BL_1": (rot_xyz_deg(24.0 * bl, 0.0, 0.0), None),
            "Leg_BL_2": (rot_xyz_deg(-max(0.0, -bl) * 18.0 - 4.0, 0.0, 0.0), None),
            "Leg_BR_1": (rot_xyz_deg(24.0 * br, 0.0, 0.0), None),
            "Leg_BR_2": (rot_xyz_deg(-max(0.0, -br) * 18.0 - 4.0, 0.0, 0.0), None),
        }

    def pose_fly(t: float):
        tau = 2.0 * math.pi * t
        s = math.sin(tau)
        return {
            "Spine": (rot_xyz_deg(-3.5 + 3.5 * s, 2.0 * math.cos(tau), 0.0), Vector((0.0, 0.0, 0.14 * math.sin(tau - 1.1)))),
            "Chest": (rot_xyz_deg(-2.8 * math.sin(tau + 0.3), 0.0, 0.0), None),
            "Neck": (rot_xyz_deg(5.5 + 2.8 * math.cos(tau), 0.0, 0.0), None),
            "Head": (rot_xyz_deg(-7.5 - 2.5 * math.cos(tau - 0.3), 0.0, 0.0), None),
            "Tail_1": (rot_xyz_deg(-14.0 + 5.5 * math.sin(tau - 0.4), 0.0, 9.0 * math.sin(tau)), None),
            "Tail_2": (rot_xyz_deg(-10.0 + 8.5 * math.sin(tau - 0.9), 0.0, 14.0 * math.sin(tau - 0.7)), None),
            "Leg_FL_1": (rot_xyz_deg(-18.0 + 14.0 * math.sin(tau), 0.0, 0.0), None),
            "Leg_FL_2": (rot_xyz_deg(18.0 + 8.0 * math.sin(tau - 0.4), 0.0, 0.0), None),
            "Leg_FR_1": (rot_xyz_deg(-18.0 + 14.0 * math.sin(tau + 0.5), 0.0, 0.0), None),
            "Leg_FR_2": (rot_xyz_deg(18.0 + 8.0 * math.sin(tau + 0.1), 0.0, 0.0), None),
            "Leg_BL_1": (rot_xyz_deg(24.0 + 12.0 * math.sin(tau + math.pi), 0.0, 0.0), None),
            "Leg_BL_2": (rot_xyz_deg(15.0 + 8.0 * math.sin(tau + math.pi - 0.4), 0.0, 0.0), None),
            "Leg_BR_1": (rot_xyz_deg(24.0 + 12.0 * math.sin(tau + math.pi + 0.5), 0.0, 0.0), None),
            "Leg_BR_2": (rot_xyz_deg(15.0 + 8.0 * math.sin(tau + math.pi + 0.1), 0.0, 0.0), None),
        }

    return bones, weights, "Spine", {"Idle": pose_idle, "Run": pose_run, "Fly": pose_fly}


def make_mycelium_stag_rig(me: bpy.types.Mesh):
    """Fungal stag with wide glowing mushroom-crown head: 1.59 x 2.91 x 3.10m, nose -Y."""
    bones = [
        ("Root",     ( 0.00,  0.00, 0.00), ( 0.00,  0.00, 1.15), None),
        ("Spine",    ( 0.00,  0.34, 1.56), ( 0.00, -0.22, 1.58), "Root"),
        ("Chest",    ( 0.00, -0.22, 1.58), ( 0.00, -0.68, 1.66), "Spine"),
        ("Neck",     ( 0.00, -0.66, 1.72), ( 0.00, -0.82, 2.08), "Chest"),
        ("Head",     ( 0.00, -0.82, 2.08), ( 0.00, -1.24, 2.55), "Neck"),
        ("Tail_1",   ( 0.00,  1.06, 1.58), ( 0.00,  1.42, 1.48), "Spine"),
        ("Leg_FL_1", ( 0.34, -0.58, 1.24), ( 0.36, -0.78, 0.66), "Chest"),
        ("Leg_FL_2", ( 0.36, -0.78, 0.66), ( 0.44, -0.18, 0.05), "Leg_FL_1"),
        ("Leg_FR_1", (-0.34, -0.58, 1.24), (-0.36, -0.78, 0.66), "Chest"),
        ("Leg_FR_2", (-0.36, -0.78, 0.66), (-0.44, -0.18, 0.05), "Leg_FR_1"),
        ("Leg_BL_1", ( 0.36,  0.86, 1.28), ( 0.42,  1.08, 0.64), "Spine"),
        ("Leg_BL_2", ( 0.42,  1.08, 0.64), ( 0.42,  0.98, 0.04), "Leg_BL_1"),
        ("Leg_BR_1", (-0.36,  0.86, 1.28), (-0.42,  1.08, 0.64), "Spine"),
        ("Leg_BR_2", (-0.42,  1.08, 0.64), (-0.42,  0.98, 0.04), "Leg_BR_1"),
    ]

    def weights(_vi: int, p: Vector) -> Dict[str, float]:
        x, y, z = p.x, p.y, p.z
        w: Dict[str, float] = {}

        # Entire glowing mushroom crown/antlers above z=2.14, y < -0.20 rides cleanly on Head!
        crown_mask = smoothstep(2.02, 2.24, z) * smoothstep(-0.08, -0.34, y)
        neck_mask = smoothstep(1.66, 1.96, z) * smoothstep(-0.36, -0.68, y)
        nh_mask = max(crown_mask, neck_mask)
        if nh_mask > 1e-4:
            head_f = max(crown_mask, smoothstep(1.94, 2.18, z))
            w["Head"] = nh_mask * head_f
            w["Neck"] = nh_mask * (1.0 - head_f)

        # Stubby armored fungal tail at rear y > 1.05, z in [1.10, 2.02]
        tail_mask = smoothstep(1.06, 1.28, y) * smoothstep(1.00, 1.32, z) * (1.0 - nh_mask)
        if tail_mask > 1e-4:
            w["Tail_1"] = tail_mask

        non_ht = max(0.0, 1.0 - nh_mask - tail_mask)
        if non_ht > 1e-4:
            # Wide air gap at y in [+0.05, +0.62] isolates front & back legs; sternum_ok keeps upper belly on Spine!
            sternum_ok = max(smoothstep(0.95, 0.72, z), smoothstep(0.10, 0.24, abs(x)))
            leg_mask = smoothstep(1.36, 1.00, z) * sternum_ok * non_ht
            if leg_mask > 1e-4:
                fb = smoothstep(0.10, 0.56, y)
                # Front gap spans R<= -0.01 to L>= +0.10 across all Y<-0.24; split strictly inside!
                lr_front = smoothstep(0.00, 0.08, x)
                lr_back = smoothstep(-0.08, 0.08, x)
                lr = lr_front * (1.0 - fb) + lr_back * fb
                lower = smoothstep(0.76, 0.48, z)
                for lbl, m in (
                    ("FL", (1.0 - fb) * lr),
                    ("FR", (1.0 - fb) * (1.0 - lr)),
                    ("BL", fb * lr),
                    ("BR", fb * (1.0 - lr)),
                ):
                    lm = leg_mask * m
                    if lm > 1e-4:
                        w[f"Leg_{lbl}_1"] = lm * (1.0 - lower)
                        w[f"Leg_{lbl}_2"] = lm * lower

            rem = max(0.0, 1.0 - sum(w.values()))
            if rem > 1e-4:
                chest_f = smoothstep(0.18, -0.38, y)
                w["Chest"] = w.get("Chest", 0.0) + rem * chest_f
                w["Spine"] = w.get("Spine", 0.0) + rem * (1.0 - chest_f)
        return w

    def pose_idle(t: float):
        tau = 2.0 * math.pi * t
        br = math.sin(tau)
        return {
            "Spine": (rot_xyz_deg(0.8 * br, 0.5 * math.sin(tau + 0.5), 0.0), Vector((0.0, 0.0, 0.018 * br))),
            "Chest": (rot_xyz_deg(-1.6 * br, 0.0, 0.0), None),
            "Neck": (rot_xyz_deg(1.8 * math.sin(tau - 0.35), 0.0, 3.5 * math.sin(tau)), None),
            "Head": (rot_xyz_deg(-2.6 * math.sin(tau - 0.65), 2.5 * math.sin(tau), 4.5 * math.sin(tau - 0.25)), None),
            "Tail_1": (rot_xyz_deg(4.0 * br, 0.0, 7.0 * math.sin(tau)), None),
        }

    def pose_run(t: float):
        tau = 2.0 * math.pi * t
        # Heavy majestic stag bound / diagonal gallop
        s = math.sin(tau)
        return {
            "Spine": (rot_xyz_deg(2.5 + 5.5 * s, 1.8 * math.cos(tau), 0.0), Vector((0.0, 0.0, 0.08 * math.cos(tau) + 0.02))),
            "Chest": (rot_xyz_deg(-4.5 * math.sin(tau + 0.2), 0.0, 0.0), None),
            "Neck": (rot_xyz_deg(4.0 + 3.5 * math.cos(tau), 0.0, 0.0), None),
            "Head": (rot_xyz_deg(-5.0 - 3.0 * math.cos(tau - 0.25), 0.0, 0.0), None),
            "Tail_1": (rot_xyz_deg(-8.0 + 8.0 * s, 0.0, 8.0 * math.cos(tau)), None),
            "Leg_FL_1": (rot_xyz_deg(22.0 * s, 0.0, 0.0), None),
            "Leg_FL_2": (rot_xyz_deg(max(0.0, s) * 18.0 + 4.0, 0.0, 0.0), None),
            "Leg_BR_1": (rot_xyz_deg(22.0 * s, 0.0, 0.0), None),
            "Leg_BR_2": (rot_xyz_deg(-max(0.0, -s) * 16.0 - 4.0, 0.0, 0.0), None),
            "Leg_FR_1": (rot_xyz_deg(-22.0 * s, 0.0, 0.0), None),
            "Leg_FR_2": (rot_xyz_deg(max(0.0, -s) * 18.0 + 4.0, 0.0, 0.0), None),
            "Leg_BL_1": (rot_xyz_deg(-22.0 * s, 0.0, 0.0), None),
            "Leg_BL_2": (rot_xyz_deg(-max(0.0, s) * 16.0 - 4.0, 0.0, 0.0), None),
        }

    def pose_fly(t: float):
        tau = 2.0 * math.pi * t
        s = math.sin(tau)
        return {
            "Spine": (rot_xyz_deg(-3.5 + 3.5 * s, 2.0 * math.cos(tau), 0.0), Vector((0.0, 0.0, 0.13 * math.sin(tau - 1.1)))),
            "Chest": (rot_xyz_deg(-2.5 * math.sin(tau + 0.3), 0.0, 0.0), None),
            "Neck": (rot_xyz_deg(4.5 + 2.5 * math.cos(tau), 0.0, 0.0), None),
            "Head": (rot_xyz_deg(-6.0 - 2.0 * math.cos(tau - 0.3), 0.0, 0.0), None),
            "Tail_1": (rot_xyz_deg(-10.0 + 7.0 * s, 0.0, 10.0 * math.cos(tau)), None),
            "Leg_FL_1": (rot_xyz_deg(-14.0 + 12.0 * math.sin(tau), 0.0, 0.0), None),
            "Leg_FL_2": (rot_xyz_deg(18.0 + 8.0 * math.sin(tau - 0.4), 0.0, 0.0), None),
            "Leg_FR_1": (rot_xyz_deg(-14.0 + 12.0 * math.sin(tau + 0.5), 0.0, 0.0), None),
            "Leg_FR_2": (rot_xyz_deg(18.0 + 8.0 * math.sin(tau + 0.1), 0.0, 0.0), None),
            "Leg_BL_1": (rot_xyz_deg(22.0 + 12.0 * math.sin(tau + math.pi), 0.0, 0.0), None),
            "Leg_BL_2": (rot_xyz_deg(14.0 + 8.0 * math.sin(tau + math.pi - 0.4), 0.0, 0.0), None),
            "Leg_BR_1": (rot_xyz_deg(22.0 + 12.0 * math.sin(tau + math.pi + 0.5), 0.0, 0.0), None),
            "Leg_BR_2": (rot_xyz_deg(14.0 + 8.0 * math.sin(tau + math.pi + 0.1), 0.0, 0.0), None),
        }

    return bones, weights, "Spine", {"Idle": pose_idle, "Run": pose_run, "Fly": pose_fly}


def make_solar_comet_steed_rig(me: bpy.types.Mesh):
    """Fiery comet prow + billowing diagonal plasma tail (NO legs!): 1.60 x 3.60 x 1.68m, nose -Y."""
    bones = [
        ("Root",    ( 0.00,  0.00, 0.00), ( 0.00,  0.00, 0.85), None),
        ("Body",    (-0.10,  0.02, 1.08), (-0.18, -0.78, 1.06), "Root"),
        ("Head",    (-0.22, -0.96, 1.00), (-0.28, -1.76, 0.72), "Body"),
        ("Flame_L", ( 0.10, -0.60, 0.96), ( 0.34, -0.10, 1.00), "Body"),
        ("Flame_R", (-0.50, -0.68, 0.96), (-0.78, -0.25, 1.00), "Body"),
        ("Tail_1",  ( 0.04,  0.26, 1.08), ( 0.24,  0.76, 1.12), "Body"),
        ("Tail_2",  ( 0.24,  0.76, 1.12), ( 0.44,  1.22, 1.08), "Tail_1"),
        ("Tail_3",  ( 0.44,  1.22, 1.08), ( 0.68,  1.76, 1.16), "Tail_2"),
    ]

    def weights(_vi: int, p: Vector) -> Dict[str, float]:
        x, y, _z = p.x, p.y, p.z
        w: Dict[str, float] = {}

        head_mask = smoothstep(-0.88, -1.24, y)
        if head_mask > 1e-4:
            w["Head"] = head_mask

        tail_mask = smoothstep(0.10, 0.42, y)
        if tail_mask > 1e-4:
            t2 = smoothstep(0.58, 0.92, y)
            t3 = smoothstep(1.06, 1.38, y)
            w["Tail_1"] = tail_mask * (1.0 - t2)
            w["Tail_2"] = tail_mask * t2 * (1.0 - t3)
            w["Tail_3"] = tail_mask * t3

        non_ht = max(0.0, 1.0 - head_mask - tail_mask)
        if non_ht > 1e-4:
            # Side flame crests relative to prow centerline x = -0.18
            dx = x + 0.18
            fl_mask = smoothstep(0.28, 0.48, dx) * non_ht
            fr_mask = smoothstep(-0.28, -0.48, dx) * non_ht
            if fl_mask > 1e-4:
                w["Flame_L"] = fl_mask
            if fr_mask > 1e-4:
                w["Flame_R"] = fr_mask
            rem = max(0.0, 1.0 - sum(w.values()))
            w["Body"] = w.get("Body", 0.0) + rem
        return w

    def pose_idle(t: float):
        tau = 2.0 * math.pi * t
        bob = 0.065 * math.sin(tau)
        return {
            "Body": (rot_xyz_deg(1.8 * math.sin(tau - 0.35), 2.5 * math.sin(tau + 0.6), 0.0), Vector((0.0, 0.0, bob))),
            "Head": (rot_xyz_deg(-2.5 * math.sin(tau - 0.5), 0.0, 2.5 * math.sin(tau)), None),
            "Flame_L": (rot_xyz_deg(0.0, -4.0 * math.sin(tau + 0.3), 5.0 * math.sin(tau - 0.2)), None),
            "Flame_R": (rot_xyz_deg(0.0, +4.0 * math.sin(tau + 0.3), -5.0 * math.sin(tau - 0.2)), None),
            "Tail_1": (rot_xyz_deg(3.0 * math.sin(tau - 0.4), 0.0, 8.0 * math.sin(tau)), None),
            "Tail_2": (rot_xyz_deg(4.5 * math.sin(tau - 0.9), 0.0, 12.0 * math.sin(tau - 0.65)), None),
            "Tail_3": (rot_xyz_deg(6.0 * math.sin(tau - 1.4), 0.0, 16.0 * math.sin(tau - 1.25)), None),
        }

    def pose_run(t: float):
        tau = 2.0 * math.pi * t
        bob = 0.075 * math.sin(2.0 * tau)
        return {
            "Body": (rot_xyz_deg(6.0 + 2.8 * math.sin(2.0 * tau), 4.5 * math.sin(tau), 0.0), Vector((0.0, 0.0, bob))),
            "Head": (rot_xyz_deg(-4.5 + 2.5 * math.sin(2.0 * tau - 0.3), 0.0, 3.0 * math.sin(tau)), None),
            "Flame_L": (rot_xyz_deg(4.0, -6.0 * math.sin(2.0 * tau), 10.0 + 4.0 * math.sin(2.0 * tau)), None),
            "Flame_R": (rot_xyz_deg(4.0, +6.0 * math.sin(2.0 * tau), -10.0 - 4.0 * math.sin(2.0 * tau)), None),
            "Tail_1": (rot_xyz_deg(-5.0 + 5.5 * math.sin(tau - 0.35), 0.0, 11.0 * math.sin(tau)), None),
            "Tail_2": (rot_xyz_deg(-4.0 + 8.0 * math.sin(tau - 0.95), 0.0, 16.0 * math.sin(tau - 0.65)), None),
            "Tail_3": (rot_xyz_deg(10.0 * math.sin(tau - 1.5), 0.0, 20.0 * math.sin(tau - 1.25)), None),
        }

    def pose_fly(t: float):
        tau = 2.0 * math.pi * t
        bob = 0.14 * math.sin(tau - 0.9)
        return {
            "Body": (rot_xyz_deg(-4.5 + 3.5 * math.sin(tau + 0.3), 6.5 * math.sin(tau + 0.5), 0.0), Vector((0.0, 0.0, bob))),
            "Head": (rot_xyz_deg(-5.5 - 3.0 * math.sin(tau - 0.2), 0.0, 3.5 * math.sin(tau)), None),
            "Flame_L": (rot_xyz_deg(-5.0, -9.0 * math.sin(tau), 12.0 + 5.0 * math.cos(tau)), None),
            "Flame_R": (rot_xyz_deg(-5.0, +9.0 * math.sin(tau), -12.0 - 5.0 * math.cos(tau)), None),
            "Tail_1": (rot_xyz_deg(-8.0 + 7.5 * math.sin(tau - 0.4), 0.0, 13.0 * math.sin(tau)), None),
            "Tail_2": (rot_xyz_deg(10.5 * math.sin(tau - 1.0), 0.0, 18.0 * math.sin(tau - 0.7)), None),
            "Tail_3": (rot_xyz_deg(13.0 * math.sin(tau - 1.55), 0.0, 22.0 * math.sin(tau - 1.35)), None),
        }

    return bones, weights, "Body", {"Idle": pose_idle, "Run": pose_run, "Fly": pose_fly}


def make_eclipse_strider_rig(me: bpy.types.Mesh):
    """Towering dark 6-legged eldritch strider + floating halo ring: 1.85 x 3.60 x 3.40m, nose -Y."""
    halo_verts = detect_welded_island_mask(
        me,
        lambda n, _x0, _x1, y0, y1, z0, z1: 80 <= n <= 500 and z0 > 2.20 and y1 < -1.30,
    )
    print(f"  [eclipse_strider] Detected floating HaloRing island verts: {len(halo_verts)}", flush=True)

    bones = [
        ("Root",     ( 0.00,  0.00, 0.00), ( 0.00,  0.00, 1.25), None),
        ("Spine",    ( 0.00,  0.25, 1.62), ( 0.00, -0.35, 1.64), "Root"),
        ("Chest",    ( 0.00, -0.35, 1.64), ( 0.00, -0.92, 1.68), "Spine"),
        ("Neck",     ( 0.00, -0.96, 1.68), ( 0.00, -1.36, 1.88), "Chest"),
        ("Head",     ( 0.00, -1.36, 1.88), ( 0.00, -1.68, 2.75), "Neck"),
        ("HaloRing", ( 0.00, -1.48, 2.56), ( 0.00, -1.48, 2.90), "Head"),
        ("Tail_1",   ( 0.00,  0.80, 1.48), ( 0.00,  1.28, 1.32), "Spine"),
        ("Tail_2",   ( 0.00,  1.28, 1.32), ( 0.00,  1.78, 1.22), "Tail_1"),
        ("Leg_FL",   ( 0.28, -1.24, 1.28), ( 0.30, -1.32, 0.06), "Chest"),
        ("Leg_FR",   (-0.28, -1.24, 1.28), (-0.30, -1.32, 0.06), "Chest"),
        ("Leg_ML",   ( 0.56, -0.44, 1.26), ( 0.72, -0.44, 0.03), "Chest"),
        ("Leg_MR",   (-0.56, -0.44, 1.26), (-0.72, -0.44, 0.03), "Chest"),
        ("Leg_BL",   ( 0.32,  0.56, 1.28), ( 0.35,  0.72, 0.03), "Spine"),
        ("Leg_BR",   (-0.32,  0.56, 1.28), (-0.35,  0.72, 0.03), "Spine"),
    ]

    def weights(vi: int, p: Vector) -> Dict[str, float]:
        if vi in halo_verts:
            return {"HaloRing": 1.0}
        x, y, z = p.x, p.y, p.z
        w: Dict[str, float] = {}

        # Tall twin crescent horns & head at front y < -1.10, z > 1.45 (all z > 2.15 goes purely to Head)
        horn_mask = smoothstep(2.04, 2.26, z) * smoothstep(-1.02, -1.32, y)
        neck_mask = smoothstep(-0.92, -1.22, y) * smoothstep(1.32, 1.62, z)
        nh_mask = max(horn_mask, neck_mask)
        if nh_mask > 1e-4:
            head_f = max(horn_mask, smoothstep(-1.26, -1.48, y) * 0.6 + smoothstep(1.82, 2.10, z) * 0.4)
            head_f = clamp(head_f)
            w["Head"] = nh_mask * head_f
            w["Neck"] = nh_mask * (1.0 - head_f)

        # Wispy shadow tail behind y > 0.80
        tail_mask = smoothstep(0.76, 1.06, y) * smoothstep(0.84, 1.08, z) * (1.0 - nh_mask)
        if tail_mask > 1e-4:
            t2 = smoothstep(1.18, 1.48, y)
            w["Tail_1"] = tail_mask * (1.0 - t2)
            w["Tail_2"] = tail_mask * t2

        non_ht = max(0.0, 1.0 - nh_mask - tail_mask)
        if non_ht > 1e-4:
            # 6 slender strider legs: exclude centerline sternum ONLY high on chest (z>0.62), never at hooves!
            ax = abs(x)
            sternum_ok = max(smoothstep(0.88, 0.62, z), smoothstep(0.08, 0.22, ax))
            leg_mask = smoothstep(1.30, 0.96, z) * smoothstep(1.06, 0.82, y) * sternum_ok * non_ht
            if leg_mask > 1e-4:
                lr = smoothstep(-0.06, 0.06, x)
                w_mid = smoothstep(0.36, 0.48, ax) * smoothstep(-0.85, -0.58, y) * smoothstep(0.22, -0.02, y)
                inner_rem = 1.0 - w_mid
                w_front = smoothstep(-0.35, -0.85, y) * inner_rem
                w_back = smoothstep(-0.35, 0.15, y) * inner_rem
                w["Leg_FL"] = leg_mask * w_front * lr
                w["Leg_FR"] = leg_mask * w_front * (1.0 - lr)
                w["Leg_ML"] = leg_mask * w_mid * lr
                w["Leg_MR"] = leg_mask * w_mid * (1.0 - lr)
                w["Leg_BL"] = leg_mask * w_back * lr
                w["Leg_BR"] = leg_mask * w_back * (1.0 - lr)

            rem = max(0.0, 1.0 - sum(w.values()))
            if rem > 1e-4:
                chest_f = smoothstep(0.15, -0.45, y)
                w["Chest"] = w.get("Chest", 0.0) + rem * chest_f
                w["Spine"] = w.get("Spine", 0.0) + rem * (1.0 - chest_f)
        return w

    def pose_idle(t: float):
        tau = 2.0 * math.pi * t
        br = math.sin(tau)
        return {
            "Spine": (rot_xyz_deg(0.9 * br, 0.6 * math.sin(tau + 0.5), 0.0), Vector((0.0, 0.0, 0.018 * br))),
            "Chest": (rot_xyz_deg(-1.8 * br, 0.0, 0.0), None),
            "Neck": (rot_xyz_deg(2.0 * math.sin(tau - 0.3), 0.0, 3.0 * math.sin(tau)), None),
            "Head": (rot_xyz_deg(-2.8 * math.sin(tau - 0.6), 1.5 * math.sin(tau), 4.0 * math.sin(tau - 0.2)), None),
            "HaloRing": (rot_xyz_deg(3.0 * math.sin(tau + 0.4), 5.0 * math.cos(tau), 6.0 * math.sin(tau)), Vector((0.0, 0.0, 0.035 * math.sin(tau - 0.5)))),
            "Tail_1": (rot_xyz_deg(3.5 * br, 0.0, 9.0 * math.sin(tau)), None),
            "Tail_2": (rot_xyz_deg(5.5 * math.sin(tau - 0.6), 0.0, 15.0 * math.sin(tau - 0.7)), None),
        }

    def pose_run(t: float):
        tau = 2.0 * math.pi * t
        s = math.sin(tau)
        # Alternating tripod gait (FL + MR + BL vs FR + ML + BR)!
        return {
            "Spine": (rot_xyz_deg(3.0 + 4.0 * math.sin(2.0 * tau), 2.5 * s, 0.0), Vector((0.0, 0.0, 0.07 * abs(s) - 0.01))),
            "Chest": (rot_xyz_deg(-3.5 * math.sin(2.0 * tau - 0.2), 0.0, -2.0 * math.cos(tau)), None),
            "Neck": (rot_xyz_deg(5.0 + 3.0 * math.cos(2.0 * tau), 0.0, 0.0), None),
            "Head": (rot_xyz_deg(-5.5 - 2.5 * math.cos(2.0 * tau - 0.2), 0.0, 0.0), None),
            "HaloRing": (rot_xyz_deg(-5.0 + 4.0 * math.sin(2.0 * tau), 8.0 * math.sin(tau), 10.0 * math.cos(tau)), Vector((0.0, 0.0, 0.045 * math.sin(2.0 * tau)))),
            "Tail_1": (rot_xyz_deg(-8.0 + 6.0 * s, 0.0, 10.0 * math.cos(tau)), None),
            "Tail_2": (rot_xyz_deg(-6.0 + 10.0 * math.sin(tau - 0.65), 0.0, 16.0 * math.cos(tau - 0.65)), None),
            "Leg_FL": (rot_xyz_deg(26.0 * s, 0.0, 0.0), None),
            "Leg_MR": (rot_xyz_deg(24.0 * s, 0.0, 0.0), None),
            "Leg_BL": (rot_xyz_deg(26.0 * s, 0.0, 0.0), None),
            "Leg_FR": (rot_xyz_deg(-26.0 * s, 0.0, 0.0), None),
            "Leg_ML": (rot_xyz_deg(-24.0 * s, 0.0, 0.0), None),
            "Leg_BR": (rot_xyz_deg(-26.0 * s, 0.0, 0.0), None),
        }

    def pose_fly(t: float):
        tau = 2.0 * math.pi * t
        s = math.sin(tau)
        return {
            "Spine": (rot_xyz_deg(-3.5 + 3.5 * s, 2.5 * math.cos(tau), 0.0), Vector((0.0, 0.0, 0.14 * math.sin(tau - 1.1)))),
            "Chest": (rot_xyz_deg(-2.5 * math.sin(tau + 0.3), 0.0, 0.0), None),
            "Neck": (rot_xyz_deg(6.0 + 2.5 * math.cos(tau), 0.0, 0.0), None),
            "Head": (rot_xyz_deg(-6.5 - 2.0 * math.cos(tau - 0.3), 0.0, 0.0), None),
            "HaloRing": (rot_xyz_deg(-4.0 + 5.0 * s, 12.0 * math.sin(tau), 14.0 * math.cos(tau)), Vector((0.0, 0.0, 0.065 * math.sin(tau - 0.5)))),
            "Tail_1": (rot_xyz_deg(-12.0 + 6.5 * s, 0.0, 11.0 * math.sin(tau)), None),
            "Tail_2": (rot_xyz_deg(-9.0 + 10.5 * math.sin(tau - 0.7), 0.0, 17.0 * math.sin(tau - 0.7)), None),
            "Leg_FL": (rot_xyz_deg(32.0 + 4.0 * s, 0.0, 0.0), None),
            "Leg_FR": (rot_xyz_deg(32.0 + 4.0 * math.sin(tau + 0.3), 0.0, 0.0), None),
            "Leg_ML": (rot_xyz_deg(34.0 + 4.0 * math.sin(tau + 0.5), 0.0, 0.0), None),
            "Leg_MR": (rot_xyz_deg(34.0 + 4.0 * math.sin(tau + 0.8), 0.0, 0.0), None),
            "Leg_BL": (rot_xyz_deg(36.0 + 4.0 * math.sin(tau + 1.0), 0.0, 0.0), None),
            "Leg_BR": (rot_xyz_deg(36.0 + 4.0 * math.sin(tau + 1.3), 0.0, 0.0), None),
        }

    return bones, weights, "Spine", {"Idle": pose_idle, "Run": pose_run, "Fly": pose_fly}


def make_spectral_aurora_steed_rig(me: bpy.types.Mesh):
    """Ethereal spectral ribbon-steed: 1.47 x 3.30 x 2.96m, nose -Y, wispy forelegs + 3-seg aurora tail."""
    island_centroids = build_island_assignments(me, min_main_verts=5000, weld_dist=0.01)
    print(f"  [spectral_aurora_steed] Pinned {len(island_centroids)} floating wisp verts to rigid island centroids", flush=True)

    bones = [
        ("Root",   ( 0.00,  0.00, 0.00), ( 0.00,  0.00, 1.15), None),
        ("Spine",  ( 0.00,  0.25, 1.58), (-0.04, -0.30, 1.58), "Root"),
        ("Chest",  (-0.04, -0.30, 1.58), (-0.05, -0.78, 1.72), "Spine"),
        ("Neck",   (-0.05, -0.78, 1.78), (-0.05, -1.08, 2.28), "Chest"),
        ("Head",   (-0.05, -1.08, 2.28), (-0.04, -1.62, 2.40), "Neck"),
        ("Leg_FL", ( 0.36, -0.45, 1.25), ( 0.44, -0.22, 0.52), "Chest"),
        ("Leg_FR", (-0.42, -0.45, 1.25), (-0.50, -0.22, 0.52), "Chest"),
        ("Tail_1", ( 0.02,  0.28, 1.38), ( 0.04,  0.76, 1.02), "Spine"),
        ("Tail_2", ( 0.04,  0.76, 1.02), ( 0.08,  1.22, 0.58), "Tail_1"),
        ("Tail_3", ( 0.08,  1.22, 0.58), ( 0.14,  1.62, 0.24), "Tail_2"),
    ]

    def region_weights(p: Vector) -> Dict[str, float]:
        x, y, z = p.x, p.y, p.z
        w: Dict[str, float] = {}

        neck_mask = smoothstep(-0.62, -0.94, y) * smoothstep(1.52, 1.88, z)
        if neck_mask > 1e-4:
            head_f = clamp(smoothstep(2.12, 2.42, z) * 0.6 + smoothstep(-1.02, -1.32, y) * 0.4)
            w["Neck"] = neck_mask * (1.0 - head_f)
            w["Head"] = neck_mask * head_f

        # Continuous aurora ribbon: smoothly transition front forelegs (-0.30) -> Tail_1 (+0.55) -> Tail_2 -> Tail_3!
        non_neck = max(0.0, 1.0 - neck_mask)
        if non_neck > 1e-4:
            # Upper torso/ribcage above z=1.12 blends gently into Tail_1 behind y=0.35
            upper_tail = smoothstep(0.28, 0.68, y)
            # Lower continuous ribbon (z < 1.15) begins fading toward Tail_1 after front knee bend
            lower_band = smoothstep(1.22, 0.88, z)
            ribbon_tail = smoothstep(-0.22, 0.56, y)
            tail_w = non_neck * (upper_tail * (1.0 - lower_band) + ribbon_tail * lower_band)
            if tail_w > 1e-4:
                t2 = smoothstep(0.60, 1.02, y)
                t3 = smoothstep(1.06, 1.44, y)
                w["Tail_1"] = tail_w * (1.0 - t2)
                w["Tail_2"] = tail_w * t2 * (1.0 - t3)
                w["Tail_3"] = tail_w * t3

            leg_w = non_neck * lower_band * (1.0 - ribbon_tail)
            if leg_w > 1e-4:
                lr = smoothstep(-0.10, 0.04, x)
                w["Leg_FL"] = leg_w * lr
                w["Leg_FR"] = leg_w * (1.0 - lr)

            rem = max(0.0, 1.0 - sum(w.values()))
            if rem > 1e-4:
                chest_f = smoothstep(0.12, -0.45, y)
                w["Chest"] = w.get("Chest", 0.0) + rem * chest_f
                w["Spine"] = w.get("Spine", 0.0) + rem * (1.0 - chest_f)
        return w

    def weights(vi: int, p: Vector) -> Dict[str, float]:
        if vi in island_centroids:
            rw = region_weights(island_centroids[vi])
            if rw:
                best = max(rw.items(), key=lambda kv: kv[1])[0]
                return {best: 1.0}
        return region_weights(p)

    def pose_idle(t: float):
        tau = 2.0 * math.pi * t
        br = math.sin(tau)
        return {
            "Spine": (rot_xyz_deg(1.4 * br, 1.5 * math.sin(tau + 0.5), 0.0), Vector((0.0, 0.0, 0.055 * br))),
            "Chest": (rot_xyz_deg(-2.2 * br, 0.0, 0.0), None),
            "Neck": (rot_xyz_deg(2.5 * math.sin(tau - 0.3), 0.0, 4.0 * math.sin(tau)), None),
            "Head": (rot_xyz_deg(-4.0 * math.sin(tau - 0.6), 2.0 * math.sin(tau), 5.5 * math.sin(tau - 0.2)), None),
            "Leg_FL": (rot_xyz_deg(4.5 * math.sin(tau - 0.2), 0.0, 0.0), None),
            "Leg_FR": (rot_xyz_deg(-3.5 * math.sin(tau - 0.2), 0.0, 0.0), None),
            "Tail_1": (rot_xyz_deg(4.0 * math.sin(tau - 0.3), 0.0, 8.0 * math.sin(tau)), None),
            "Tail_2": (rot_xyz_deg(6.0 * math.sin(tau - 0.85), 0.0, 12.0 * math.sin(tau - 0.6)), None),
            "Tail_3": (rot_xyz_deg(8.0 * math.sin(tau - 1.35), 0.0, 17.0 * math.sin(tau - 1.15)), None),
        }

    def pose_run(t: float):
        tau = 2.0 * math.pi * t
        s = math.sin(tau)
        return {
            "Spine": (rot_xyz_deg(4.5 + 5.5 * math.sin(tau - 0.2), 3.0 * math.cos(tau), 0.0), Vector((0.0, 0.0, 0.11 * math.cos(tau)))),
            "Chest": (rot_xyz_deg(-4.5 * math.sin(tau + 0.2), 0.0, 0.0), None),
            "Neck": (rot_xyz_deg(6.0 + 4.0 * math.cos(tau), 0.0, 0.0), None),
            "Head": (rot_xyz_deg(-6.5 - 3.5 * math.cos(tau - 0.3), 0.0, 0.0), None),
            "Leg_FL": (rot_xyz_deg(-14.0 * math.sin(tau + 0.15), 0.0, 0.0), None),
            "Leg_FR": (rot_xyz_deg(-14.0 * math.sin(tau - 0.20), 0.0, 0.0), None),
            "Tail_1": (rot_xyz_deg(-8.0 + 7.5 * s, 0.0, 9.0 * math.cos(tau)), None),
            "Tail_2": (rot_xyz_deg(-5.0 + 10.5 * math.sin(tau - 0.65), 0.0, 14.0 * math.cos(tau - 0.65)), None),
            "Tail_3": (rot_xyz_deg(12.0 * math.sin(tau - 1.25), 0.0, 18.0 * math.cos(tau - 1.2)), None),
        }

    def pose_fly(t: float):
        tau = 2.0 * math.pi * t
        s = math.sin(tau)
        return {
            "Spine": (rot_xyz_deg(-4.0 + 4.0 * s, 4.0 * math.cos(tau), 0.0), Vector((0.0, 0.0, 0.15 * math.sin(tau - 1.0)))),
            "Chest": (rot_xyz_deg(-3.0 * math.sin(tau + 0.3), 0.0, 0.0), None),
            "Neck": (rot_xyz_deg(7.5 + 3.0 * math.cos(tau), 0.0, 0.0), None),
            "Head": (rot_xyz_deg(-8.5 - 2.5 * math.cos(tau - 0.3), 0.0, 0.0), None),
            "Leg_FL": (rot_xyz_deg(-18.0 + 10.0 * math.sin(tau), 0.0, 0.0), None),
            "Leg_FR": (rot_xyz_deg(-18.0 + 10.0 * math.sin(tau + 0.4), 0.0, 0.0), None),
            "Tail_1": (rot_xyz_deg(-14.0 + 8.0 * math.sin(tau - 0.4), 0.0, 12.0 * math.sin(tau)), None),
            "Tail_2": (rot_xyz_deg(-8.0 + 11.5 * math.sin(tau - 0.95), 0.0, 17.0 * math.sin(tau - 0.65)), None),
            "Tail_3": (rot_xyz_deg(14.5 * math.sin(tau - 1.5), 0.0, 22.0 * math.sin(tau - 1.25)), None),
        }

    return bones, weights, "Spine", {"Idle": pose_idle, "Run": pose_run, "Fly": pose_fly}


def make_astral_siren_leviathan_rig(me: bpy.types.Mesh):
    """Celestial siren + billowing hair + coiled 3-segment sea-serpent tail: 2.30 x 2.58 x 3.70m, nose -Y."""
    hair_ornament_verts = detect_welded_island_mask(
        me,
        lambda n, _x0, _x1, _y0, _y1, z0, _z1: 80 <= n <= 400 and z0 > 3.0,
    )
    print(f"  [astral_siren_leviathan] Pinned floating hair ornament island verts: {len(hair_ornament_verts)}", flush=True)

    bones = [
        ("Root",      ( 0.00,  0.00, 0.00), ( 0.00,  0.00, 1.50), None),
        ("Body",      ( 0.00, -0.25, 1.85), ( 0.00, -0.68, 2.02), "Root"),
        ("Torso",     ( 0.00, -0.82, 2.02), ( 0.00, -0.86, 2.75), "Body"),
        ("Head",      ( 0.00, -0.88, 2.78), ( 0.00, -0.96, 3.60), "Torso"),
        ("Hair_1",    ( 0.14, -0.68, 3.12), ( 0.44, -0.32, 3.12), "Head"),
        ("Hair_2",    ( 0.44, -0.32, 3.12), ( 0.76,  0.14, 3.00), "Hair_1"),
        ("Arm_L",     ( 0.34, -0.92, 2.50), ( 0.98, -0.96, 1.75), "Torso"),
        ("Arm_R",     (-0.34, -0.92, 2.50), (-0.98, -0.96, 1.75), "Torso"),
        ("LowerCoil", ( 0.00, -0.82, 1.38), ( 0.00, -0.82, 0.25), "Body"),
        ("Tail_1",    ( 0.00,  0.16, 1.86), ( 0.00,  0.62, 1.78), "Body"),
        ("Tail_2",    ( 0.00,  0.62, 1.78), ( 0.00,  0.98, 1.72), "Tail_1"),
        ("Tail_3",    ( 0.00,  0.98, 1.72), ( 0.00,  1.28, 1.72), "Tail_2"),
    ]

    def weights(vi: int, p: Vector) -> Dict[str, float]:
        if vi in hair_ornament_verts:
            return {"Hair_1": 1.0}
        x, y, z = p.x, p.y, p.z
        w: Dict[str, float] = {}

        # 1) Upper hair billowing backward (+Y) above z > 2.45
        hair_mask = smoothstep(2.40, 2.68, z) * smoothstep(-0.74, -0.44, y)
        if hair_mask > 1e-4:
            h2 = smoothstep(-0.36, -0.08, y)
            w["Hair_1"] = hair_mask * (1.0 - h2)
            w["Hair_2"] = hair_mask * h2

        # 2) Siren head (above z > 2.74, front y < -0.58)
        head_mask = smoothstep(2.68, 2.94, z) * smoothstep(-0.46, -0.78, y) * (1.0 - hair_mask)
        if head_mask > 1e-4:
            w["Head"] = head_mask

        # 3) Outstretched arms/pectoral fins strictly above lower belly coil (z > 1.52)
        arm_band = smoothstep(1.52, 1.84, z) * smoothstep(2.74, 2.40, z) * smoothstep(-0.34, -0.72, y)
        arm_l = smoothstep(0.36, 0.56, x) * arm_band * (1.0 - hair_mask - head_mask)
        arm_r = smoothstep(-0.36, -0.56, x) * arm_band * (1.0 - hair_mask - head_mask)
        if arm_l > 1e-4:
            w["Arm_L"] = arm_l
        if arm_r > 1e-4:
            w["Arm_R"] = arm_r

        # 4) Siren torso (front chest/shoulders z in [2.00, 2.86], y < -0.55)
        used = hair_mask + head_mask + arm_l + arm_r
        rem_top = max(0.0, 1.0 - used)
        torso_mask = smoothstep(1.94, 2.24, z) * smoothstep(-0.48, -0.78, y) * rem_top
        if torso_mask > 1e-4:
            w["Torso"] = torso_mask

        # 5) Entire lower hanging sea-serpent belly coil & outer curve (z < 1.58, y < -0.10)
        rem_mid = max(0.0, 1.0 - (used + torso_mask))
        coil_mask = smoothstep(1.60, 1.24, z) * smoothstep(-0.08, -0.42, y) * rem_mid
        if coil_mask > 1e-4:
            w["LowerCoil"] = coil_mask

        # 6) Sweeping 3-segment sea-serpent tail behind saddle (y > 0.08)
        rem_tail = max(0.0, 1.0 - (used + torso_mask + coil_mask))
        tail_mask = smoothstep(0.08, 0.40, y) * rem_tail
        if tail_mask > 1e-4:
            t2 = smoothstep(0.48, 0.78, y)
            t3 = smoothstep(0.84, 1.12, y)
            w["Tail_1"] = tail_mask * (1.0 - t2)
            w["Tail_2"] = tail_mask * t2 * (1.0 - t3)
            w["Tail_3"] = tail_mask * t3

        rem = max(0.0, 1.0 - sum(w.values()))
        w["Body"] = w.get("Body", 0.0) + rem
        return w

    def pose_idle(t: float):
        tau = 2.0 * math.pi * t
        br = math.sin(tau)
        return {
            "Body": (rot_xyz_deg(1.4 * br, 1.8 * math.sin(tau + 0.6), 0.0), Vector((0.0, 0.0, 0.07 * br))),
            "Torso": (rot_xyz_deg(-2.4 * br, 0.0, 2.5 * math.sin(tau)), None),
            "Head": (rot_xyz_deg(-3.0 * math.sin(tau - 0.35), 2.0 * math.sin(tau), 4.5 * math.sin(tau - 0.2)), None),
            "Hair_1": (rot_xyz_deg(3.0 * br, 0.0, 8.0 * math.sin(tau - 0.3)), None),
            "Hair_2": (rot_xyz_deg(5.0 * math.sin(tau - 0.6), 0.0, 14.0 * math.sin(tau - 0.9)), None),
            "Arm_L": (rot_xyz_deg(4.0 * br, -6.5 * math.sin(tau + 0.2), 4.0 * math.cos(tau)), None),
            "Arm_R": (rot_xyz_deg(4.0 * br, +6.5 * math.sin(tau + 0.2), -4.0 * math.cos(tau)), None),
            "LowerCoil": (rot_xyz_deg(3.0 * math.sin(tau - 0.4), 0.0, 7.0 * math.sin(tau - 0.5)), None),
            "Tail_1": (rot_xyz_deg(3.5 * br, 0.0, 9.0 * math.sin(tau)), None),
            "Tail_2": (rot_xyz_deg(5.0 * math.sin(tau - 0.6), 0.0, 14.0 * math.sin(tau - 0.65)), None),
            "Tail_3": (rot_xyz_deg(6.5 * math.sin(tau - 1.15), 0.0, 19.0 * math.sin(tau - 1.25)), None),
        }

    def pose_run(t: float):
        tau = 2.0 * math.pi * t
        s = math.sin(tau)
        return {
            "Body": (rot_xyz_deg(5.0 + 3.0 * math.sin(tau), 3.5 * math.cos(tau), 0.0), Vector((0.0, 0.0, 0.09 * math.sin(tau - 0.8)))),
            "Torso": (rot_xyz_deg(3.0 - 2.5 * s, 0.0, 3.0 * math.cos(tau)), None),
            "Head": (rot_xyz_deg(-6.0 - 2.5 * math.cos(tau), 0.0, 0.0), None),
            "Hair_1": (rot_xyz_deg(-5.0 + 4.0 * s, 0.0, 11.0 * math.sin(tau - 0.3)), None),
            "Hair_2": (rot_xyz_deg(-3.0 + 6.5 * math.sin(tau - 0.7), 0.0, 18.0 * math.sin(tau - 0.9)), None),
            "Arm_L": (rot_xyz_deg(12.0 + 6.0 * s, -8.0 * math.cos(tau), 10.0), None),
            "Arm_R": (rot_xyz_deg(12.0 + 6.0 * s, +8.0 * math.cos(tau), -10.0), None),
            "LowerCoil": (rot_xyz_deg(6.0 + 4.0 * math.sin(tau - 0.4), 0.0, 9.0 * math.cos(tau - 0.4)), None),
            # Brisk sinuous swimming lunge down the 3-segment sea-serpent tail
            "Tail_1": (rot_xyz_deg(4.5 * s, 0.0, 13.0 * math.sin(tau)), None),
            "Tail_2": (rot_xyz_deg(6.5 * math.sin(tau - 0.65), 0.0, 18.0 * math.sin(tau - 0.65)), None),
            "Tail_3": (rot_xyz_deg(8.0 * math.sin(tau - 1.25), 0.0, 23.0 * math.sin(tau - 1.25)), None),
        }

    def pose_fly(t: float):
        tau = 2.0 * math.pi * t
        s = math.sin(tau)
        return {
            "Body": (rot_xyz_deg(-4.0 + 4.0 * s, 5.0 * math.sin(tau + 0.5), 0.0), Vector((0.0, 0.0, 0.14 * math.sin(tau - 1.0)))),
            "Torso": (rot_xyz_deg(3.0 * math.sin(tau + 0.2), 0.0, 2.5 * math.sin(tau)), None),
            "Head": (rot_xyz_deg(-7.5 - 3.0 * math.sin(tau - 0.3), 0.0, 0.0), None),
            "Hair_1": (rot_xyz_deg(-6.0 + 5.0 * s, 0.0, 12.0 * math.sin(tau - 0.35)), None),
            "Hair_2": (rot_xyz_deg(-4.0 + 8.0 * math.sin(tau - 0.8), 0.0, 20.0 * math.sin(tau - 1.0)), None),
            "Arm_L": (rot_xyz_deg(7.0, -8.0 * math.sin(tau + 0.2) - 3.0, 8.0 + 3.0 * math.cos(tau)), None),
            "Arm_R": (rot_xyz_deg(7.0, +8.0 * math.sin(tau + 0.2) + 3.0, -8.0 - 3.0 * math.cos(tau)), None),
            "LowerCoil": (rot_xyz_deg(5.0 * math.sin(tau - 0.45), 0.0, 10.0 * math.sin(tau - 0.4)), None),
            # Majestic celestial serpent S-wave swimming glide!
            "Tail_1": (rot_xyz_deg(-6.0 + 6.5 * s, 0.0, 14.0 * math.sin(tau)), None),
            "Tail_2": (rot_xyz_deg(9.0 * math.sin(tau - 0.7), 0.0, 20.0 * math.sin(tau - 0.7)), None),
            "Tail_3": (rot_xyz_deg(11.5 * math.sin(tau - 1.35), 0.0, 25.0 * math.sin(tau - 1.35)), None),
        }

    return bones, weights, "Body", {"Idle": pose_idle, "Run": pose_run, "Fly": pose_fly}


RIG_BUILDERS = {
    "mount_anu_khor_lupine": make_anu_khor_lupine_rig,
    "mount_chrono_prism_steed": make_chrono_prism_steed_rig,
    "mount_mycelium_stag": make_mycelium_stag_rig,
    "mount_solar_comet_steed": make_solar_comet_steed_rig,
    "mount_eclipse_strider": make_eclipse_strider_rig,
    "mount_spectral_aurora_steed": make_spectral_aurora_steed_rig,
    "mount_astral_siren_leviathan": make_astral_siren_leviathan_rig,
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
    text = meta_path.read_text(encoding="utf-8").replace("\r\n", "\n")

    guid_m = re.search(r"^guid:\s*([0-9a-f]{32})\s*$", text, re.MULTILINE)
    assert guid_m, f"Missing lowercase guid in {meta_path}"
    orig_guid = guid_m.group(1)

    ext_m = re.search(r"(  externalObjects:\n(?:  .*\n)*?)(?=  materials:\n)", text)
    assert ext_m, f"Missing externalObjects block in {meta_path}"
    orig_ext = ext_m.group(1)
    assert f"Mat_{mid}" in orig_ext, f"Missing Mat_{mid} remap in {meta_path}"

    clips_yaml = "    clipAnimations:\n"
    for cname, f0, f1 in CLIP_SPECS:
        clips_yaml += build_clip_yaml(orig_guid, cname, take_map[cname], f0, f1)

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
        d = (verts[edge.vertices[1]].co - verts[edge.vertices[0]].co).length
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

    mw = mobj.matrix_world
    wpts = [mw @ v.co for v in me.vertices]
    bmin = Vector((min(p.x for p in wpts), min(p.y for p in wpts), min(p.z for p in wpts)))
    bmax = Vector((max(p.x for p in wpts), max(p.y for p in wpts), max(p.z for p in wpts)))
    orig_dim = orig_bmax - orig_bmin
    new_dim = bmax - bmin
    dim_err = max(abs(new_dim[k] - orig_dim[k]) / max(orig_dim[k], 1e-4) for k in range(3))
    corner_err = max(max(abs(bmin[k] - orig_bmin[k]), abs(bmax[k] - orig_bmax[k])) for k in range(3))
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

    actions_by_short: Dict[str, bpy.types.Action] = {}
    take_map: Dict[str, str] = {}
    for act in bpy.data.actions:
        short = act.name.split("|")[-1]
        actions_by_short[short] = act
        take_map[short] = f"{arm.name}|{short}"

    assert set(actions_by_short.keys()) == {"Idle", "Run", "Fly"}, (
        f"{mid}: expected exact Idle/Run/Fly actions, got {list(actions_by_short.keys())}"
    )

    rest_lengths = [(me.vertices[e.vertices[0]].co - me.vertices[e.vertices[1]].co).length for e in me.edges]
    max_stretch = 1.0
    stretch_info = {}
    for cname, _f0, _f1 in CLIP_SPECS:
        act = actions_by_short[cname]
        arm.animation_data.action = act
        af0, af1 = int(round(act.frame_range[0])), int(round(act.frame_range[1]))
        peak_frames = [af0, af0 + (af1 - af0) // 4, af0 + (af1 - af0) // 2, af0 + (3 * (af1 - af0)) // 4, af1]
        c_max = 1.0
        for pf in peak_frames:
            bpy.context.scene.frame_set(pf)
            c_max = max(c_max, measure_max_edge_stretch(mobj, rest_lengths))
        stretch_info[cname] = round(c_max, 2)
        max_stretch = max(max_stretch, c_max)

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

    v_34 = Vector((span * 0.98, -span * 1.18, span * 0.50))
    v_side = Vector((span * 1.50, -span * 0.36, span * 0.24))
    v_front34 = Vector((span * 0.85, -span * 1.24, span * 0.44))

    # 1) Rest pose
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

    # 3) Run stride peak (t=0.25, side view)
    act_r = actions_by_short["Run"]
    arm.animation_data.action = act_r
    fr0, fr1 = int(round(act_r.frame_range[0])), int(round(act_r.frame_range[1]))
    bpy.context.scene.frame_set(fr0 + (fr1 - fr0) // 4)
    shoot(SCRATCH_DIR / f"{mid}_run.png", v_side)

    # 4) Fly peak A (t=0.25)
    act_f = actions_by_short["Fly"]
    arm.animation_data.action = act_f
    ff0, ff1 = int(round(act_f.frame_range[0])), int(round(act_f.frame_range[1]))
    bpy.context.scene.frame_set(ff0 + (ff1 - ff0) // 4)
    shoot(SCRATCH_DIR / f"{mid}_fly_a.png", v_front34)

    # 5) Fly peak B (t=0.75)
    bpy.context.scene.frame_set(ff0 + (3 * (ff1 - ff0)) // 4)
    shoot(SCRATCH_DIR / f"{mid}_fly_b.png", v_side)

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
        "bytes_before": orig_size,
        "bytes_after": fbx_path.stat().st_size,
    }
    return take_map, report


def compose_qa_sheet(reports: List[dict]) -> None:
    from PIL import Image, ImageDraw

    tw, th = 400, 300
    hdr_h = 34
    cols = 5
    sheet = Image.new("RGB", (tw * cols, (th + hdr_h) * len(reports)), (12, 15, 22))
    draw = ImageDraw.Draw(sheet)
    labels = ["Rest (3/4)", "Idle (t=0.25)", "Run (side t=0.25)", "Fly A (3/4 t=0.25)", "Fly B (side t=0.75)"]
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
                sheet.paste(Image.open(p).convert("RGB"), (c * tw, y0 + hdr_h))
            draw.rectangle([c * tw + 6, y0 + hdr_h + 6, c * tw + 144, y0 + hdr_h + 24], fill=(10, 12, 18))
            draw.text((c * tw + 11, y0 + hdr_h + 9), lbl, fill=(255, 232, 125))

    QA_DIR.mkdir(parents=True, exist_ok=True)
    sheet.save(QA_SHEET_PATH, optimize=True)
    print(f"[QA SHEET] {QA_SHEET_PATH} ({QA_SHEET_PATH.stat().st_size // 1024} KB)", flush=True)


# ---------------------------------------------------------------------------
# Main Pipeline
# ---------------------------------------------------------------------------

def ensure_orig_source(mid: str, repo_fbx: Path) -> Path:
    ORIG_CACHE_DIR.mkdir(parents=True, exist_ok=True)
    cached = ORIG_CACHE_DIR / f"{mid}.fbx"
    if not cached.exists():
        shutil.copy2(repo_fbx, cached)
    return cached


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

    # Apply imported transform so Blender Z-up, nose -Y, left +X is pure (0,0,0)
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

    orig_tris = count_tris(obj.data)
    v_before, v_after, loose_stripped = strip_loose_vertices(obj)
    tris_after = count_tris(obj.data)
    assert tris_after == orig_tris, f"{mid}: tri count changed {orig_tris} -> {tris_after}!"

    orig_bmin, orig_bmax = get_bbox(obj.data)
    for poly in obj.data.polygons:
        poly.use_smooth = True

    # Ensure single clean material slot named Mat_<id> (zero embedded textures!)
    clean_mat = create_clean_pbr_material(mid, for_render=False)
    clean_mat.name = f"Mat_{mid}"
    obj.data.materials.clear()
    obj.data.materials.append(clean_mat)

    # Build mount-specific armature, smooth regional weights, and 3 looping actions
    bone_defs, weight_fn, fallback_bone, pose_fns = RIG_BUILDERS[mid](obj.data)
    bone_names = [b[0] for b in bone_defs]
    arm_obj = build_armature("Armature", bone_defs)
    skin_stats = apply_skin_weights(obj, arm_obj, bone_names, weight_fn, fallback_bone)

    # Report any zero-vertex deform bone (excluding Root)
    zero_bones = [bn for bn, cnt in skin_stats["bone_verts"].items() if bn != "Root" and cnt == 0]
    if zero_bones:
        print(f"  [WARN] {mid}: bones with 0 verts (w>0.15): {zero_bones}", flush=True)

    actions = []
    for cname, f0, f1 in CLIP_SPECS:
        actions.append(bake_action(arm_obj, cname, f0, f1, pose_fns[cname]))

    arm_obj.animation_data.action = actions[0]
    bpy.context.scene.frame_start = 1
    bpy.context.scene.frame_end = 61
    bpy.context.scene.frame_set(1)

    # Export FBX (preserve exact original FBX axes/bounds, no leaf bones, all 3 actions)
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

    take_map, rep = verify_and_render_qa(mid, fbx_path, orig_bmin, orig_bmax, orig_tris, orig_size)
    rep["loose_stripped"] = loose_stripped
    rep["verts_before"] = v_before
    rep["verts_after"] = v_after
    rep["skin_stats"] = skin_stats
    rep["zero_bones"] = zero_bones

    patch_fbx_meta(meta_path, mid, take_map)

    print(
        f"[OK] {mid} | loose_stripped={loose_stripped} ({v_before}->{v_after}) | "
        f"bones={rep['bones']} | tris={rep['tris']} | dim_err={rep['dim_err_pct']:.3f}% | "
        f"stretch={rep['stretch']} | max_inf={skin_stats['max_inf']} | "
        f"fb_used={skin_stats['fallback_used']} | "
        f"size={orig_size // 1024}KB->{rep['bytes_after'] // 1024}KB | "
        f"takes={list(take_map.values())}",
        flush=True,
    )
    return rep


def main():
    SCRATCH_DIR.mkdir(parents=True, exist_ok=True)
    reports = [process_mount(mid) for mid in MOUNTS]
    compose_qa_sheet(reports)

    print("=== SUMMARY ===", flush=True)
    for rep in reports:
        assert rep["loose_after"] == 0, f"{rep['mid']}: loose verts remain!"
        assert rep["tris"] == rep["orig_tris"], f"{rep['mid']}: tris mismatch!"
        assert rep["dim_err_pct"] < 1.0, f"{rep['mid']}: dim error >= 1% ({rep['dim_err_pct']}%)!"
        assert rep["mats"] == [f"Mat_{rep['mid']}"], f"{rep['mid']}: mat mismatch {rep['mats']}!"
        assert rep["uvs"], f"{rep['mid']}: missing UV layer!"
        print(
            f"  {rep['mid']:28s} bones={rep['bones']:2d} tris={rep['tris']} "
            f"loose_stripped={rep['loose_stripped']:6d} verts={rep['verts_after']:5d} "
            f"max_stretch={rep['max_stretch']:.2f} actions={rep['actions']} "
            f"bytes={rep['bytes_before']//1024}KB->{rep['bytes_after']//1024}KB "
            f"zero_bones={rep['zero_bones']}",
            flush=True,
        )


if __name__ == "__main__":
    main()
