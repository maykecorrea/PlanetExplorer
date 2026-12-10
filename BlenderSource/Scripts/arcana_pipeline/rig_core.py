"""
PlanetExplorer — Features F1 & F2 Core Rigging Engine (`rig_core.py`).

Implements:
  - F1: Multi-source mesh loader (`glb`, `zip_glb`, `blend`) with `08 cibermonge`
        and forbidden-source (`RiggedClasses/Class_17_TecelaNeon`) guardrails,
        unbiased trunk-core centering, pre-weld, smart head/tabard/halo decimation,
        surgical op stages, and signed A-pose/T-pose/joint-guided arm fitting after
        straightening Mixamo's Arm->ForeArm->Hand chain to collinear -4.0 deg.
  - F2: Tight arm-capsule isolation computed BEFORE cloth masks (eliminating elbow
        wing-fins and hanging-fingertip wrist spikes while capturing real fingertips),
        pure-NumPy dense `(N, B)` feathered skinning (`compute_feathered_alpha` with
        `feather_m >= 0.035`), C1 continuous Z-spline cloak weights, F3 special weight
        hooks (`wrist_veil_gradient`, `lock_back_scabbard`), and barrier-respecting
        weight-cliff smoothing.
  - Canonical `-4.0°` T-Pose bake preserving `Armature.location == (0, 0, 0)`,
    Unity Humanoid FBX export (`FBX_SCALE_UNITS`), and CRLF/LF-safe `.fbx.meta` reset.
"""

from __future__ import annotations

import heapq
import json
import math
import os
import re
import tempfile
import zipfile
from typing import Any, Dict, List, Optional, Sequence, Tuple

import bmesh
import bpy
import mathutils
import numpy as np

from . import (
    DEFORM_BONES,
    MIXAMO_TPOSE_FBX,
    assert_not_excluded,
    assert_source_allowed,
    resolve_repo_path,
)
from .mesh_ops import (
    apply_surgical_ops,
    compute_feathered_alpha,
    lock_back_scabbard,
    smoothstep,
    wrist_veil_gradient,
)


# ---------------------------------------------------------------------------
# Basic Coordinate & Rigid Bone Helpers
# ---------------------------------------------------------------------------


def get_world_coords_np(obj: bpy.types.Object) -> np.ndarray:
    me = obj.data
    n = len(me.vertices)
    if n == 0:
        return np.zeros((0, 3), dtype=np.float64)
    co = np.empty(n * 3, dtype=np.float64)
    me.vertices.foreach_get("co", co)
    co = co.reshape((n, 3))
    mw = np.array(obj.matrix_world, dtype=np.float64)
    return co @ mw[:3, :3].T + mw[:3, 3]


def rotate_subtree_snapshot_rigid(
    eb: bpy.types.ArmatureEditBones,
    root_name: str,
    pivot: mathutils.Vector,
    rot_mat: mathutils.Matrix,
) -> None:
    """Rigidly rotate an EditBone and its entire descendant subtree preserving bone lengths and rolls."""
    root = eb.get(root_name)
    if not root:
        return
    bones = []
    stack = [root]
    while stack:
        b = stack.pop()
        bones.append(b)
        for ch in b.children:
            stack.append(ch)
    snap = [(b, b.head.copy(), b.tail.copy(), b.z_axis.copy(), b.use_connect) for b in bones]
    for b, _, _, _, _ in snap[1:]:
        b.use_connect = False
    for b, oh, ot, oz, _ in snap:
        b.head = pivot + rot_mat @ (oh - pivot)
        b.tail = pivot + rot_mat @ (ot - pivot)
        b.align_roll(rot_mat @ oz)
    for b, _, _, _, uc in snap[1:]:
        b.use_connect = uc


def compute_leg_center_y_for_z(arm: bpy.types.Object, z_arr: np.ndarray) -> np.ndarray:
    """Interpolate mean leg bone Y coordinate at each height Z."""
    l_up_h = arm.matrix_world @ arm.data.bones["mixamorig:LeftUpLeg"].head_local
    l_up_t = arm.matrix_world @ arm.data.bones["mixamorig:LeftUpLeg"].tail_local
    l_lo_t = arm.matrix_world @ arm.data.bones["mixamorig:LeftLeg"].tail_local
    z_pts = np.array([l_lo_t.z, l_up_t.z, l_up_h.z], dtype=np.float64)
    y_pts = np.array([l_lo_t.y, l_up_t.y, l_up_h.y], dtype=np.float64)
    return np.interp(z_arr, z_pts, y_pts)


def _compute_unbiased_trunk_center(co: np.ndarray, zmin: float, eff_h: float, scale: float) -> Tuple[float, float]:
    """Center X/Y strictly on trunk core using density-invariant symmetric 5th/95th percentile midpoints."""
    torso = (co[:, 2] >= zmin + eff_h * 0.36) & (co[:, 2] <= zmin + eff_h * 0.68)
    if np.sum(torso) < 50:
        cx = float((co[:, 0].min() + co[:, 0].max()) * 0.5)
        cy = float((co[:, 1].min() + co[:, 1].max()) * 0.5)
        return cx, cy

    cx0 = float(np.median(co[torso, 0]))
    x_half_raw = 0.22 / max(scale, 1e-5)
    core = torso & (np.abs(co[:, 0] - cx0) < x_half_raw)
    if np.sum(core) < 30:
        core = torso
    core_x = co[core, 0]
    cx = 0.5 * (float(np.percentile(core_x, 5.0)) + float(np.percentile(core_x, 95.0)))

    # One refinement pass around symmetric cx to keep the X core window unbiased
    core_ref = torso & (np.abs(co[:, 0] - cx) < x_half_raw)
    if np.sum(core_ref) >= 30:
        core = core_ref
        core_x = co[core, 0]
        cx = 0.5 * (float(np.percentile(core_x, 5.0)) + float(np.percentile(core_x, 95.0)))

    core_low = core & (co[:, 2] <= zmin + eff_h * 0.56)
    core_y = co[core_low, 1] if np.sum(core_low) >= 30 else co[core, 1]
    # 2nd/98th percentiles are density-invariant even when front armor has >10x more triangles than the smooth back
    cy = 0.5 * (float(np.percentile(core_y, 2.0)) + float(np.percentile(core_y, 98.0)))
    return cx, cy


def _ground_mesh_zmin_exact(mesh: bpy.types.Object) -> float:
    """Shift mesh local vertices so world zmin == 0.0 exactly (requires mesh.matrix_world == Identity)."""
    n = len(mesh.data.vertices)
    if n == 0:
        return 0.0
    co = np.empty(n * 3, dtype=np.float32)
    mesh.data.vertices.foreach_get("co", co)
    co = co.reshape((n, 3))
    zmin = float(co[:, 2].min())
    if abs(zmin) > 1e-6:
        co[:, 2] -= zmin
        mesh.data.vertices.foreach_set("co", co.ravel())
        mesh.data.update()
    return zmin


# ---------------------------------------------------------------------------
# F1: Multi-Source Loader (`glb`, `zip_glb`, `blend`)
# ---------------------------------------------------------------------------


def _infer_source_type(src_path: str, declared: Optional[str]) -> str:
    if declared:
        st = str(declared).strip().lower()
        if st not in ("glb", "zip_glb", "blend"):
            raise ValueError(f"Unsupported source_type '{declared}'. Expected 'glb', 'zip_glb', or 'blend'.")
        return st
    low = src_path.lower()
    if low.endswith(".blend"):
        return "blend"
    if low.endswith(".zip") or zipfile.is_zipfile(src_path):
        return "zip_glb"
    return "glb"


def _apply_smart_decimate(
    obj: bpy.types.Object,
    target_tris: int,
    protect_head: bool = True,
    protect_tabard: bool = True,
) -> None:
    poly_count = len(obj.data.polygons)
    if poly_count <= target_tris:
        return

    co_w = get_world_coords_np(obj)
    vg_dec = obj.vertex_groups.new(name="_DecimateWeight")
    # High weights collapse faster; low weights preserve geometric detail
    head_mask = (co_w[:, 2] > 1.48) & (np.abs(co_w[:, 0]) < 0.18) & (co_w[:, 1] < 0.12)
    halo_mask = (co_w[:, 2] > 1.38) & (np.abs(co_w[:, 0]) < 0.44) & (~head_mask)
    tab_mask = (np.abs(co_w[:, 0]) < 0.16) & (co_w[:, 2] > 0.14) & (co_w[:, 2] < 1.00) & (co_w[:, 1] < -0.04)

    p_head = head_mask if protect_head else np.zeros(len(co_w), dtype=bool)
    p_tab = tab_mask if protect_tabard else np.zeros(len(co_w), dtype=bool)

    body_idx = np.where((~p_head) & (~p_tab) & (~halo_mask))[0]
    if len(body_idx) > 0:
        vg_dec.add(body_idx.tolist(), 1.0, "REPLACE")
    h_ring = np.where(halo_mask & (~p_head))[0]
    if len(h_ring) > 0:
        vg_dec.add(h_ring.tolist(), 0.85, "REPLACE")
    if protect_tabard:
        t_idx = np.where(p_tab & (~p_head))[0]
        if len(t_idx) > 0:
            vg_dec.add(t_idx.tolist(), 0.85, "REPLACE")
    if protect_head:
        h_idx = np.where(p_head)[0]
        if len(h_idx) > 0:
            vg_dec.add(h_idx.tolist(), 0.80, "REPLACE")

    ratio = max(0.012, min(1.0, float(target_tris) / float(poly_count)))
    print(f"  [DECIMATE SMART] {poly_count} -> target ~{target_tris} (ratio={ratio:.4f})")
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    mod = obj.modifiers.new(name="DecimateSmart", type="DECIMATE")
    mod.decimate_type = "COLLAPSE"
    mod.ratio = ratio
    mod.use_collapse_triangulate = True
    mod.vertex_group = "_DecimateWeight"
    mod.vertex_group_factor = 0.15
    bpy.ops.object.modifier_apply(modifier=mod.name)

    vg_rm = obj.vertex_groups.get("_DecimateWeight")
    if vg_rm:
        obj.vertex_groups.remove(vg_rm)
    print(f"  [DECIMATE OK] {len(obj.data.polygons)} polys, {len(obj.data.vertices)} verts")


def load_character_mesh(profile: Dict[str, Any]) -> Tuple[bpy.types.Object, Dict[str, Any]]:
    """
    Load clean normalized character mesh from `glb`, `zip_glb`, or `blend` source.
    Enforces `08 cibermonge` exclusion and `FORBIDDEN_SOURCE_PATHS` safety checks.
    """
    model_stem = str(profile["model_stem"])
    class_id = str(profile.get("class_id", model_stem))
    assert_not_excluded(model_stem)
    assert_not_excluded(class_id)

    raw_src = profile.get("source_path") or profile.get("glb")
    if not raw_src:
        raise ValueError(f"Profile '{model_stem}' is missing 'source_path'.")
    assert_source_allowed(str(raw_src))
    src_path = resolve_repo_path(str(raw_src))
    assert_source_allowed(src_path)
    if not os.path.exists(src_path):
        raise FileNotFoundError(f"Source asset not found: {src_path}")

    source_type = _infer_source_type(src_path, profile.get("source_type"))
    target_height = float(profile.get("target_height", 1.80))
    cm = profile.get("cloth_masks") or {}
    ops_list = profile.get("surgical_ops") or []
    telemetry: Dict[str, Any] = {
        "source_type": source_type,
        "source_path": src_path,
        "surgical_ops": [],
    }

    if source_type in ("glb", "zip_glb"):
        bpy.ops.wm.read_factory_settings(use_empty=True)
        print(f"  [LOAD {source_type.upper()}] {os.path.basename(src_path)}")
        if source_type == "zip_glb" or zipfile.is_zipfile(src_path):
            with tempfile.TemporaryDirectory() as tmp_dir:
                with zipfile.ZipFile(src_path, "r") as zf:
                    names = zf.namelist()
                    member = profile.get("zip_member")
                    if not member:
                        member = next(
                            (n for n in names if "pbr" in n.lower() and n.lower().endswith(".glb")),
                            None,
                        )
                    if not member:
                        member = next((n for n in names if n.lower().endswith(".glb")), None)
                    if not member:
                        raise RuntimeError(f"No .glb member found inside ZIP archive: {src_path} ({names})")
                    telemetry["zip_member"] = member
                    print(f"  [ZIP MEMBER] {member}")
                    extracted = zf.extract(member, tmp_dir)
                    bpy.ops.import_scene.gltf(filepath=extracted)
        else:
            bpy.ops.import_scene.gltf(filepath=src_path)

        meshes = [o for o in bpy.data.objects if o.type == "MESH"]
        if not meshes:
            raise RuntimeError(f"No mesh objects found in {src_path}")

        bpy.ops.object.select_all(action="DESELECT")
        for m in meshes:
            m.select_set(True)
        bpy.context.view_layer.objects.active = meshes[0]
        if len(meshes) > 1:
            bpy.ops.object.join()
        obj = bpy.context.active_object
        obj.name = f"{model_stem}_Mesh"

        for o in list(bpy.data.objects):
            if o != obj:
                bpy.data.objects.remove(o, do_unlink=True)

        bpy.ops.object.select_all(action="DESELECT")
        obj.select_set(True)
        bpy.context.view_layer.objects.active = obj
        bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

        # 3-statue turnaround split
        co = get_world_coords_np(obj)
        xmin, xmax = float(co[:, 0].min()), float(co[:, 0].max())
        zmin, zmax = float(co[:, 2].min()), float(co[:, 2].max())
        width = xmax - xmin
        height = zmax - zmin
        if width > height * 1.15 and not profile.get("disable_3_statue_split", False):
            print(f"  [SPLIT 3-STATUES] W={width:.3f} H={height:.3f} -> isolating frontal statue...")
            hist, edges = np.histogram(co[:, 0], bins=120)
            i_start = int(120 * 0.22)
            i_end = int(120 * 0.42)
            valley_idx = i_start + int(np.argmin(hist[i_start:i_end]))
            split_x = float(edges[valley_idx])
            bm = bmesh.new()
            bm.from_mesh(obj.data)
            del_verts = [v for v in bm.verts if v.co.x > split_x]
            bmesh.ops.delete(bm, geom=del_verts, context="VERTS")
            bm.to_mesh(obj.data)
            bm.free()
            obj.data.update()
            telemetry["split_3_statues_x"] = round(split_x, 4)

        # Normalize height, ground Z=0, unbiased trunk-core X/Y center
        co = get_world_coords_np(obj)
        zmin, zmax = float(co[:, 2].min()), float(co[:, 2].max())
        raw_h = max(1e-4, zmax - zmin)
        z_p992 = float(np.percentile(co[:, 2], 99.2))
        eff_h = max(0.2, z_p992 - zmin)
        scale = target_height / eff_h
        if raw_h * scale > 2.22:
            scale = 2.22 / raw_h

        cx, cy = _compute_unbiased_trunk_center(co, zmin, eff_h, scale)
        co_new = np.empty_like(co, dtype=np.float32)
        co_new[:, 0] = (co[:, 0] - cx) * scale
        co_new[:, 1] = (co[:, 1] - cy) * scale
        co_new[:, 2] = (co[:, 2] - zmin) * scale
        center_offset_xy = profile.get("center_offset_xy")
        if center_offset_xy is not None:
            co_new[:, 0] += float(center_offset_xy[0])
            co_new[:, 1] += float(center_offset_xy[1])
        obj.data.vertices.foreach_set("co", co_new.ravel())
        obj.data.update()

        # Pre-weld + remove loose vertices
        pre_weld = float(profile.get("pre_weld_dist", 0.0018))
        if pre_weld > 0.0:
            bm_pre = bmesh.new()
            bm_pre.from_mesh(obj.data)
            bmesh.ops.remove_doubles(bm_pre, verts=list(bm_pre.verts), dist=pre_weld)
            loose_v = [v for v in bm_pre.verts if not v.link_faces]
            if loose_v:
                bmesh.ops.delete(bm_pre, geom=loose_v, context="VERTS")
            bm_pre.to_mesh(obj.data)
            bm_pre.free()
            obj.data.update()
            print(f"  [PRE-WELD] {len(obj.data.polygons)} polys, {len(obj.data.vertices)} verts")

        # Stage pre_decimate surgical ops
        telemetry["surgical_ops"].extend(apply_surgical_ops(obj, ops_list, stage="pre_decimate"))

        # Smart decimate
        target_tris = profile.get("target_tris")
        if target_tris:
            _apply_smart_decimate(
                obj,
                target_tris=int(target_tris),
                protect_head=bool(cm.get("rigid_head", True)),
                protect_tabard=bool(cm.get("protect_front_tabard", False)),
            )

        # Stage post_decimate surgical ops
        telemetry["surgical_ops"].extend(apply_surgical_ops(obj, ops_list, stage="post_decimate"))

    else:
        # Branch B: Clean A-pose `_Rigged.blend`
        print(f"  [LOAD BLEND] {os.path.basename(src_path)}")
        bpy.ops.wm.open_mainfile(filepath=src_path)
        # Warn if old armature carried any non-identity pose bones
        for o in bpy.data.objects:
            if o.type == "ARMATURE" and o.pose:
                non_id = 0
                for pb in o.pose.bones:
                    if pb.location.length > 1e-4:
                        non_id += 1
                    elif pb.rotation_mode == "QUATERNION":
                        if abs(pb.rotation_quaternion.angle) > 1e-3:
                            non_id += 1
                    elif max(abs(a) for a in pb.rotation_euler) > 1e-3:
                        non_id += 1
                if non_id > 0:
                    print(f"  [WARN BLEND] Old armature '{o.name}' had {non_id} non-identity pose bones (ignored; reading rest mesh).")

        meshes = [o for o in bpy.data.objects if o.type == "MESH"]
        if not meshes:
            raise RuntimeError(f"No mesh objects found in {src_path}")
        obj = max(meshes, key=lambda o: len(o.data.vertices))

        # Remove armature modifiers & clear parent before deleting old objects
        for mod in [m for m in obj.modifiers if m.type == "ARMATURE"]:
            obj.modifiers.remove(mod)
        obj.parent = None

        # Apply non-identity world matrix cleanly onto vertices
        mw = obj.matrix_world.copy()
        if any(abs(mw[r][c] - (1.0 if r == c else 0.0)) > 1e-5 for r in range(4) for c in range(4)):
            co_w = get_world_coords_np(obj).astype(np.float32)
            obj.data.vertices.foreach_set("co", co_w.ravel())
            obj.matrix_world = mathutils.Matrix.Identity(4)
            obj.data.update()

        for o in list(bpy.data.objects):
            if o != obj:
                bpy.data.objects.remove(o, do_unlink=True)
        for vg in list(obj.vertex_groups):
            obj.vertex_groups.remove(vg)
        obj.name = f"{model_stem}_Mesh"

        # Ground Z=0, optional unbiased trunk-core recenter X/Y, optional rescale
        co = get_world_coords_np(obj)
        zmin = float(co[:, 2].min())
        z_p992 = float(np.percentile(co[:, 2], 99.2))
        eff_h = max(0.2, z_p992 - zmin)

        rescale_cfg = profile.get("rescale_height", None)
        should_rescale = bool(rescale_cfg) if rescale_cfg is not None else (eff_h < 1.74 or eff_h > 1.88)
        scale = (target_height / eff_h) if should_rescale else 1.0

        recenter_xy = bool(profile.get("recenter_xy", True))
        cx, cy = _compute_unbiased_trunk_center(co, zmin, eff_h, scale) if recenter_xy else (0.0, 0.0)
        telemetry["blend_recenter_xy_m"] = [round(cx, 5), round(cy, 5)]
        telemetry["blend_scale"] = round(scale, 6)

        co_new = np.empty_like(co, dtype=np.float32)
        co_new[:, 0] = (co[:, 0] - cx) * scale
        co_new[:, 1] = (co[:, 1] - cy) * scale
        co_new[:, 2] = (co[:, 2] - zmin) * scale
        center_offset_xy = profile.get("center_offset_xy")
        if center_offset_xy is not None:
            co_new[:, 0] += float(center_offset_xy[0])
            co_new[:, 1] += float(center_offset_xy[1])
        obj.data.vertices.foreach_set("co", co_new.ravel())
        obj.data.update()

        # Run surgical ops (both pre and post stages supported uniformly)
        telemetry["surgical_ops"].extend(apply_surgical_ops(obj, ops_list, stage="pre_decimate"))
        telemetry["surgical_ops"].extend(apply_surgical_ops(obj, ops_list, stage="post_decimate"))

        # Purge orphan armatures & actions to keep saved `_Rigged.blend` clean
        for a_data in list(bpy.data.armatures):
            if a_data.users == 0:
                bpy.data.armatures.remove(a_data)
        for act in list(bpy.data.actions):
            if act.users == 0:
                bpy.data.actions.remove(act)

    # Shared post-load finalization
    _ground_mesh_zmin_exact(obj)
    for p in obj.data.polygons:
        p.use_smooth = True
    if hasattr(obj.data, "use_auto_smooth"):
        obj.data.use_auto_smooth = True
        obj.data.auto_smooth_angle = math.radians(55.0)

    # Material naming compliance (`INTERACTABLE_VISUAL_GUARD.md`)
    mat_name = f"Mat_{model_stem}"
    if obj.data.materials:
        if obj.data.materials[0] is None:
            obj.data.materials[0] = bpy.data.materials.new(name=mat_name)
        else:
            obj.data.materials[0].name = mat_name
    else:
        obj.data.materials.append(bpy.data.materials.new(name=mat_name))

    if len(obj.data.uv_layers) < 1:
        raise RuntimeError(f"Mesh '{obj.name}' has NO UV layers after loading from {src_path}!")

    V_fin = get_world_coords_np(obj)
    telemetry["verts"] = int(len(obj.data.vertices))
    telemetry["tris"] = int(len(obj.data.polygons))
    telemetry["H_total_m"] = round(float(V_fin[:, 2].max() - V_fin[:, 2].min()), 4)
    telemetry["H_p992_m"] = round(float(np.percentile(V_fin[:, 2], 99.2)), 4)
    telemetry["zmin_m"] = round(float(V_fin[:, 2].min()), 6)
    return obj, telemetry


# ---------------------------------------------------------------------------
# F1: Armature Import, Collinear Straightening & Signed Arm-Angle Fitting
# ---------------------------------------------------------------------------


def detect_side_hand_target(
    V: np.ndarray,
    sign: float,
    sh_w: np.ndarray,
    profile: Dict[str, Any],
) -> Optional[np.ndarray]:
    """
    Detect actual sculpted hand centroid on side `sign` (+1 Left / -1 Right),
    respecting `arm_detect_y_max` to reject rear capes and back scabbards.
    """
    y_max = float(profile.get("arm_detect_y_max", 0.075))
    y_min = float(profile.get("arm_detect_y_min", -0.34))
    z_max = float(sh_w[2]) + float(profile.get("arm_detect_z_top_margin", 0.38))
    z_min = float(profile.get("arm_detect_z_min", 0.65))
    x_min = max(0.30, abs(float(sh_w[0])) + 0.12)

    sx = sign * V[:, 0]
    mask = (sx > x_min) & (sx < 0.92) & (V[:, 2] >= z_min) & (V[:, 2] <= z_max) & (V[:, 1] >= y_min) & (V[:, 1] <= y_max)
    pts = V[mask]
    if len(pts) < 20:
        # Mild Y relaxation only if character has unusually sweeping rear arms
        mask2 = (sx > x_min) & (sx < 0.92) & (V[:, 2] >= z_min) & (V[:, 2] <= z_max) & (V[:, 1] >= -0.36) & (V[:, 1] <= max(y_max + 0.08, 0.18))
        pts = V[mask2]
        if len(pts) < 15:
            return None

    xmax = float(np.percentile(sign * pts[:, 0], 98.5))
    tip_mask = (sign * pts[:, 0] >= max(x_min, xmax - 0.12)) & (sign * pts[:, 0] <= xmax + 0.02)
    hpts = pts[tip_mask]
    if len(hpts) < 8:
        hpts = pts
    return np.array(
        [
            float(np.median(hpts[:, 0])),
            float(np.median(hpts[:, 1])),
            float(np.percentile(hpts[:, 2], 45.0)),
        ],
        dtype=np.float64,
    )


def _mean_shift_point(V: np.ndarray, pt: Sequence[float], radius: float = 0.055, iters: int = 4) -> np.ndarray:
    p = np.asarray(pt, dtype=np.float64).copy()
    r2 = radius * radius
    for _ in range(iters):
        d2 = np.sum((V - p[None, :]) ** 2, axis=1)
        m = d2 <= r2
        if int(np.sum(m)) < 6:
            break
        p = np.median(V[m], axis=0)
    return p


def import_and_fit_armature(
    mesh: bpy.types.Object,
    profile: Dict[str, Any],
) -> Tuple[bpy.types.Object, Dict[str, Any]]:
    """
    Import canonical 78-bone Mixamo Armature, scale uniformly to target height,
    straighten Arm/ForeArm/Hand to collinear -4.0 deg FIRST, then fit to mesh
    via `apose` (full signed [-78, +35] deg + forward Y-sweep), `tpose`, or
    `joint_guided` rigid subtree rotations preserving exact bone lengths & rolls.
    """
    V = get_world_coords_np(mesh)
    eff_h = float(np.percentile(V[:, 2], 99.2))
    target_arm_h = float(profile.get("arm_height_override", max(1.75, min(1.83, eff_h))))

    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=MIXAMO_TPOSE_FBX)
    new_objs = [o for o in bpy.data.objects if o not in before]
    arm = next((o for o in new_objs if o.type == "ARMATURE"), None)
    if arm is None:
        raise RuntimeError(f"No ARMATURE object imported from {MIXAMO_TPOSE_FBX}")
    for o in new_objs:
        if o != arm:
            bpy.data.objects.remove(o, do_unlink=True)
    arm.name = "Armature"
    arm.location = (0.0, 0.0, 0.0)
    bpy.context.view_layer.update()

    head_top = arm.data.bones.get("mixamorig:HeadTop_End") or arm.data.bones.get("mixamorig:Head")
    arm_h = float((arm.matrix_world @ head_top.tail_local).z) if head_top else 2.088834
    if arm_h > 0.5:
        ratio = target_arm_h / arm_h
        arm.scale = (arm.scale[0] * ratio, arm.scale[1] * ratio, arm.scale[2] * ratio)
        bpy.context.view_layer.update()

    # Step A: Straighten Edit-Mode Arm -> ForeArm -> Hand to exact collinear -4.0 deg, yaw = 0.0 deg
    bpy.ops.object.select_all(action="DESELECT")
    arm.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode="EDIT")
    eb = arm.data.edit_bones
    mw3 = arm.matrix_world.to_3x3()
    mw3_inv = mw3.inverted()

    canon_arm_w: Dict[str, mathutils.Vector] = {}
    for s, sign in (("Left", 1.0), ("Right", -1.0)):
        canon_w = mathutils.Vector(
            (sign * math.cos(math.radians(4.0)), 0.0, -math.sin(math.radians(4.0)))
        ).normalized()
        canon_arm_w[s] = canon_w
        canon_l = (mw3_inv @ canon_w).normalized()
        for part in ("Arm", "ForeArm", "Hand"):
            b = eb.get(f"mixamorig:{s}{part}")
            if not b:
                continue
            cur_l = (b.tail - b.head).normalized()
            R = cur_l.rotation_difference(canon_l).to_matrix()
            rotate_subtree_snapshot_rigid(eb, b.name, b.head.copy(), R)

    # Step B: Fit Armature to actual mesh arm pose
    mode = str(profile.get("mode", "apose")).strip().lower()
    skip_bake = False
    fit_info: Dict[str, Any] = {
        "mode": mode,
        "arm_scale": round(float(arm.scale.y), 7),
        "canon_arm_w": canon_arm_w,
        "skip_bake": False,
    }

    if mode == "tpose":
        skip_bake = True
        print("  [FIT] Mode='tpose' -> keeping canonical collinear -4.0d T-Pose (skip_bake=True)")

    elif mode in ("joint_guided", "raised_forearms"):
        joints_cfg = profile.get("arm_joints") or {}
        mw_inv_4 = arm.matrix_world.inverted()
        joint_telemetry: Dict[str, Any] = {}
        for s, sign in (("Left", 1.0), ("Right", -1.0)):
            jcfg = joints_cfg.get(s) or joints_cfg.get(s.lower())
            if not jcfg:
                continue
            sh_b = eb.get(f"mixamorig:{s}Arm")
            fa_b = eb.get(f"mixamorig:{s}ForeArm")
            ha_b = eb.get(f"mixamorig:{s}Hand")
            if not (sh_b and fa_b and ha_b):
                continue

            refine = bool(profile.get("arm_joints_refine", True))
            el_w = _mean_shift_point(V, jcfg["elbow"]) if refine else np.asarray(jcfg["elbow"], dtype=np.float64)
            wr_w = _mean_shift_point(V, jcfg["wrist"]) if refine else np.asarray(jcfg["wrist"], dtype=np.float64)
            tp_w = _mean_shift_point(V, jcfg["tip"]) if (refine and "tip" in jcfg) else np.asarray(jcfg.get("tip", wr_w + (wr_w - el_w) * 0.45), dtype=np.float64)

            # Rotate Arm -> ForeArm -> Hand rigidly preserving bone lengths & aligned rolls
            for b, tgt_w in ((sh_b, el_w), (fa_b, wr_w), (ha_b, tp_w)):
                head_w = arm.matrix_world @ b.head
                dir_w = mathutils.Vector(tgt_w.tolist()) - head_w
                if dir_w.length < 1e-4:
                    continue
                tgt_l = (mw3_inv @ dir_w.normalized()).normalized()
                cur_l = (b.tail - b.head).normalized()
                R = cur_l.rotation_difference(tgt_l).to_matrix()
                rotate_subtree_snapshot_rigid(eb, b.name, b.head.copy(), R)

            joint_telemetry[s] = {
                "elbow_w": [round(float(x), 4) for x in el_w],
                "wrist_w": [round(float(x), 4) for x in wr_w],
                "tip_w": [round(float(x), 4) for x in tp_w],
            }
        fit_info["arm_joints_fitted"] = joint_telemetry
        print(f"  [FIT] Mode='{mode}' -> rigid joint-guided rotation applied: {list(joint_telemetry.keys())}")

    else:
        # Mode "apose": full signed elevation [-78, +35] deg + optional forward Y-sweep [-12, +18] deg
        cur_elev_deg = -4.0
        elev_by_side: Dict[str, float] = {}
        fwd_by_side: Dict[str, float] = {}
        detected_ht: Dict[str, Optional[List[float]]] = {}

        override_deg = profile.get("arm_angle_override_deg")
        fit_fwd = bool(profile.get("fit_arm_forward_sweep", True))

        for s, sign in (("Left", 1.0), ("Right", -1.0)):
            b = eb.get(f"mixamorig:{s}Arm")
            sh_w = np.array(arm.matrix_world @ b.head, dtype=np.float64)
            ht = detect_side_hand_target(V, sign, sh_w, profile)
            detected_ht[s] = [round(float(x), 4) for x in ht] if ht is not None else None
            if override_deg is not None:
                elev_by_side[s] = max(-78.0, min(35.0, float(override_deg) - cur_elev_deg))
                fwd_by_side[s] = float(profile.get("arm_fwd_override_deg", 0.0))
            elif ht is not None:
                dx = max(0.08, sign * (ht[0] - sh_w[0]))
                dz = ht[2] - sh_w[2]
                tgt_elev_deg = math.degrees(math.atan2(dz, dx))
                elev_by_side[s] = max(-78.0, min(35.0, tgt_elev_deg - cur_elev_deg))

                dy = ht[1] - sh_w[1]
                arm_horiz = math.hypot(dx, dz)
                tgt_fwd_deg = math.degrees(math.atan2(-dy, max(0.10, arm_horiz)))
                fwd_by_side[s] = max(-12.0, min(18.0, tgt_fwd_deg))
            else:
                elev_by_side[s] = -40.0
                fwd_by_side[s] = 0.0

        # Symmetrization (protect against asymmetric wing/prop skewing one side)
        pref_side = profile.get("arm_fit_side")
        if pref_side in ("Left", "Right"):
            chosen_elev = elev_by_side[pref_side]
            chosen_fwd = fwd_by_side[pref_side]
        elif abs(elev_by_side["Left"] - elev_by_side["Right"]) <= 12.0:
            chosen_elev = 0.5 * (elev_by_side["Left"] + elev_by_side["Right"])
            chosen_fwd = (
                0.5 * (fwd_by_side["Left"] + fwd_by_side["Right"])
                if abs(fwd_by_side["Left"] - fwd_by_side["Right"]) <= 10.0
                else 0.0
            )
        else:
            # Pick the side whose absolute elevation lies closer to typical A-pose center (-51.5 deg)
            def _score(d_el: float) -> float:
                abs_el = cur_elev_deg + d_el
                return abs(abs_el - (-51.5))

            pick = "Left" if _score(elev_by_side["Left"]) <= _score(elev_by_side["Right"]) else "Right"
            chosen_elev = elev_by_side[pick]
            chosen_fwd = fwd_by_side[pick]

        elev_final = {"Left": chosen_elev, "Right": chosen_elev}
        fwd_final = {"Left": chosen_fwd if fit_fwd else 0.0, "Right": chosen_fwd if fit_fwd else 0.0}

        if abs(chosen_elev) < 1.5 and abs(fwd_final["Left"]) < 1.5:
            skip_bake = True
        else:
            axis_y_local = (mw3_inv @ mathutils.Vector((0.0, 1.0, 0.0))).normalized()
            axis_z_local = (mw3_inv @ mathutils.Vector((0.0, 0.0, 1.0))).normalized()
            for s, sign in (("Left", 1.0), ("Right", -1.0)):
                b = eb.get(f"mixamorig:{s}Arm")
                if not b:
                    continue
                piv = b.head.copy()
                if abs(elev_final[s]) >= 0.5:
                    # Signed elevation about world +Y: positive delta_elev rotates UP -> angle = -sign * delta_elev
                    R_el = mathutils.Matrix.Rotation(math.radians(-sign * elev_final[s]), 3, axis_y_local)
                    rotate_subtree_snapshot_rigid(eb, b.name, piv, R_el)
                if abs(fwd_final[s]) >= 1.5:
                    # Positive delta_fwd sweeps toward -Y (front) -> angle about world +Z = -sign * delta_fwd
                    R_fw = mathutils.Matrix.Rotation(math.radians(-sign * fwd_final[s]), 3, axis_z_local)
                    rotate_subtree_snapshot_rigid(eb, b.name, piv, R_fw)

        fit_info.update(
            {
                "detected_hand_targets": detected_ht,
                "raw_delta_elev_deg": {k: round(v, 2) for k, v in elev_by_side.items()},
                "applied_delta_elev_deg": round(chosen_elev, 2),
                "applied_abs_elev_deg": round(cur_elev_deg + chosen_elev, 2),
                "applied_delta_fwd_deg": round(fwd_final["Left"], 2),
                "skip_bake": skip_bake,
            }
        )
        print(
            f"  [FIT] Signed A-Pose elev={cur_elev_deg + chosen_elev:+.1f}d "
            f"(delta={chosen_elev:+.1f}d, fwd={fwd_final['Left']:+.1f}d, skip_bake={skip_bake})"
        )

    bpy.ops.object.mode_set(mode="OBJECT")
    bpy.context.view_layer.update()
    fit_info["skip_bake"] = skip_bake
    return arm, fit_info


# ---------------------------------------------------------------------------
# F2: Tight Arm Isolation, Feathered Skinning & Cliff Smoother
# ---------------------------------------------------------------------------


def _seg_closest_points(V: np.ndarray, a: np.ndarray, b: np.ndarray) -> Tuple[np.ndarray, np.ndarray, np.ndarray]:
    ab = b - a
    ab2 = float(np.dot(ab, ab)) + 1e-10
    u = np.clip(np.sum((V - a[None, :]) * ab[None, :], axis=1) / ab2, 0.0, 1.0)
    P = a[None, :] + u[:, None] * ab[None, :]
    d = np.linalg.norm(V - P, axis=1)
    return d, P, u


def _enforce_weight_barriers(
    W: np.ndarray,
    bidx: Dict[str, int],
    barriers: Dict[str, np.ndarray],
) -> None:
    """Re-apply hard semantic zero-bleed constraints directly on dense matrix W."""
    arm_sh_cols = [
        bidx[bn]
        for bn in (
            "mixamorig:LeftShoulder",
            "mixamorig:LeftArm",
            "mixamorig:LeftForeArm",
            "mixamorig:LeftHand",
            "mixamorig:RightShoulder",
            "mixamorig:RightArm",
            "mixamorig:RightForeArm",
            "mixamorig:RightHand",
        )
        if bn in bidx
    ]
    arm_only_cols = [
        bidx[bn]
        for bn in (
            "mixamorig:LeftArm",
            "mixamorig:LeftForeArm",
            "mixamorig:LeftHand",
            "mixamorig:RightArm",
            "mixamorig:RightForeArm",
            "mixamorig:RightHand",
        )
        if bn in bidx
    ]
    l_leg_cols = [
        bidx[bn]
        for bn in ("mixamorig:LeftUpLeg", "mixamorig:LeftLeg", "mixamorig:LeftFoot", "mixamorig:LeftToeBase")
        if bn in bidx
    ]
    r_leg_cols = [
        bidx[bn]
        for bn in ("mixamorig:RightUpLeg", "mixamorig:RightLeg", "mixamorig:RightFoot", "mixamorig:RightToeBase")
        if bn in bidx
    ]
    all_leg_cols = l_leg_cols + r_leg_cols

    head_zone = barriers.get("head_zone")
    if head_zone is not None and np.any(head_zone) and arm_sh_cols:
        W[np.ix_(head_zone, arm_sh_cols)] = 0.0

    no_arm_zone = barriers.get("no_arm_zone")
    if no_arm_zone is not None and np.any(no_arm_zone) and arm_only_cols:
        W[np.ix_(no_arm_zone, arm_only_cols)] = 0.0

    no_arm_sh_zone = barriers.get("no_arm_sh_zone")
    if no_arm_sh_zone is not None and np.any(no_arm_sh_zone) and arm_sh_cols:
        W[np.ix_(no_arm_sh_zone, arm_sh_cols)] = 0.0

    no_leg_zone = barriers.get("no_leg_zone")
    if no_leg_zone is not None and np.any(no_leg_zone) and all_leg_cols:
        W[np.ix_(no_leg_zone, all_leg_cols)] = 0.0

    sole_no_leg_zone = barriers.get("sole_no_leg_zone")
    if sole_no_leg_zone is not None and np.any(sole_no_leg_zone):
        up_shin_cols = [
            bidx[bn]
            for bn in (
                "mixamorig:LeftUpLeg",
                "mixamorig:LeftLeg",
                "mixamorig:RightUpLeg",
                "mixamorig:RightLeg",
            )
            if bn in bidx
        ]
        if up_shin_cols:
            W[np.ix_(sole_no_leg_zone, up_shin_cols)] = 0.0
        if arm_sh_cols:
            W[np.ix_(sole_no_leg_zone, arm_sh_cols)] = 0.0

    arm_core_union = barriers.get("arm_core_union")
    if arm_core_union is not None and np.any(arm_core_union) and all_leg_cols:
        W[np.ix_(arm_core_union, all_leg_cols)] = 0.0

    l_leg_zone = barriers.get("left_leg_zone")
    if l_leg_zone is not None and np.any(l_leg_zone) and r_leg_cols:
        W[np.ix_(l_leg_zone, r_leg_cols)] = 0.0

    r_leg_zone = barriers.get("right_leg_zone")
    if r_leg_zone is not None and np.any(r_leg_zone) and l_leg_cols:
        W[np.ix_(r_leg_zone, l_leg_cols)] = 0.0

    distal_arm_zone = barriers.get("distal_arm_zone")
    if distal_arm_zone is not None and np.any(distal_arm_zone):
        torso_clav_cols = [
            bidx[bn]
            for bn in (
                "mixamorig:Hips",
                "mixamorig:Spine",
                "mixamorig:Spine1",
                "mixamorig:Spine2",
                "mixamorig:Neck",
                "mixamorig:Head",
                "mixamorig:LeftShoulder",
                "mixamorig:RightShoulder",
            )
            if bn in bidx
        ]
        if torso_clav_cols:
            W[np.ix_(distal_arm_zone, torso_clav_cols)] = 0.0


def _laplacian_smooth_W(
    W: np.ndarray,
    ev: np.ndarray,
    N: int,
    bidx: Dict[str, int],
    barriers: Dict[str, np.ndarray],
    active_mask: Optional[np.ndarray] = None,
    iters: int = 2,
    factor: float = 0.30,
) -> np.ndarray:
    """Vectorized barrier-respecting Laplacian smooth on dense `(N, B)` weight matrix."""
    u = ev[:, 0]
    v = ev[:, 1]
    deg = np.zeros(N, dtype=np.float64)
    np.add.at(deg, u, 1.0)
    np.add.at(deg, v, 1.0)
    safe_deg = np.maximum(deg, 1.0)[:, None]

    for _ in range(iters):
        W_nb = np.zeros_like(W)
        np.add.at(W_nb, u, W[v])
        np.add.at(W_nb, v, W[u])
        W_avg = W_nb / safe_deg

        if active_mask is None:
            upd = deg > 0
        else:
            upd = active_mask & (deg > 0)
        if not np.any(upd):
            break

        W_prev = W.copy()
        W[upd] = (1.0 - factor) * W[upd] + factor * W_avg[upd]
        _enforce_weight_barriers(W, bidx, barriers)
        s = np.sum(W, axis=1, keepdims=True)
        bad = (s[:, 0] < 1e-8)
        if np.any(bad):
            W[bad] = W_prev[bad]
            s = np.sum(W, axis=1, keepdims=True)
        W /= np.maximum(s, 1e-8)
    return W


def smooth_weight_cliffs(
    W: np.ndarray,
    ev: np.ndarray,
    elen: np.ndarray,
    N: int,
    bidx: Dict[str, int],
    barriers: Dict[str, np.ndarray],
    cliff_thresh: float = 0.25,
    max_grad: float = 6.5,
    iters: int = 40,
    factor: float = 0.50,
    freeze_mask: Optional[np.ndarray] = None,
) -> Tuple[np.ndarray, float, int]:
    """
    Distance-aware weight-cliff smoother. Smooths ANY edge whose weight L1 jump
    exceeds `cliff_thresh` OR whose spatial weight gradient `delta_e / edge_len`
    exceeds `max_grad` (m^-1), using inverse-edge-length neighbor weighting and
    1-ring dilation so short decimated edges (~0.5-3 mm) diffuse smoothly over
    multiple rings without >2.5x posed stretch spikes, while strictly respecting
    semantic barriers (head, arms, cloaks, legs).
    """
    if len(ev) == 0:
        return W, 0.0, 0
    u = ev[:, 0]
    v = ev[:, 1]
    safe_len = np.maximum(elen, 0.0004)
    # Strong inverse-distance edge weights pull short edges into rapid agreement
    w_edge = 1.0 / np.maximum(elen, 0.0005)
    w_sum_v = np.zeros(N, dtype=np.float64)
    np.add.at(w_sum_v, u, w_edge)
    np.add.at(w_sum_v, v, w_edge)
    safe_w_sum = np.maximum(w_sum_v, 1e-8)[:, None]

    edge_jump_cap = np.minimum(cliff_thresh, max_grad * safe_len)
    we_col = w_edge[:, None]

    for _ in range(iters):
        delta_e = 0.5 * np.sum(np.abs(W[u] - W[v]), axis=1)
        cliff_edges = delta_e > edge_jump_cap
        if not np.any(cliff_edges):
            break

        active = np.zeros(N, dtype=bool)
        active[u[cliff_edges]] = True
        active[v[cliff_edges]] = True
        # 1-ring dilation lets steep local transitions relax into neighboring rings smoothly
        adj_e = active[u] | active[v]
        active[u[adj_e]] = True
        active[v[adj_e]] = True
        if freeze_mask is not None:
            active &= ~freeze_mask
        active &= (w_sum_v > 0.0)
        if not np.any(active):
            break

        W_nb = np.zeros_like(W)
        np.add.at(W_nb, u, W[v] * we_col)
        np.add.at(W_nb, v, W[u] * we_col)
        W_avg = W_nb / safe_w_sum

        W_prev = W.copy()
        W[active] = (1.0 - factor) * W[active] + factor * W_avg[active]
        _enforce_weight_barriers(W, bidx, barriers)
        s = np.sum(W, axis=1, keepdims=True)
        bad = s[:, 0] < 1e-8
        if np.any(bad):
            W[bad] = W_prev[bad]
            s = np.sum(W, axis=1, keepdims=True)
        W /= np.maximum(s, 1e-8)

    delta_final = 0.5 * np.sum(np.abs(W[u] - W[v]), axis=1)
    return W, float(delta_final.max()), int(np.sum(delta_final > 0.50))


def build_surgical_skinning(
    mesh: bpy.types.Object,
    arm: bpy.types.Object,
    profile: Dict[str, Any],
) -> Dict[str, Any]:
    """
    Feature F2 pure-NumPy feathered geodesic skinning with tight arm-capsule isolation:
      1. Computes tight `arm_core_mask` BEFORE cloth masks (with extended hand ray for
         hanging fingertips + medial hip corridor guard `Z < hips_z + 0.14` + rear Y margin).
      2. Classifies head/neck, wings, dorsal fixtures, collar petals, back scabbards,
         front tabard (with knee-pad exclusion), and back cloak (subtracting `arm_core_union`).
      3. Runs arm-isolated geodesic Dijkstra (`max_geo=0.28`, hard cloth barrier).
      4. Applies smoothstep feathered surgical blends (`feather_m >= 0.035`), C1 continuous
         Z-spline back cloak weights, and F3 hooks (`wrist_veil_gradient`, `lock_back_scabbard`).
      5. Runs barrier-respecting `smooth_weight_cliffs` and writes normalized top-4 weights.
    """
    V = get_world_coords_np(mesh)
    N = V.shape[0]
    me = mesh.data
    cm = profile.get("cloth_masks") or {}

    for vg in list(mesh.vertex_groups):
        mesh.vertex_groups.remove(vg)

    ne = len(me.edges)
    ev = np.empty(ne * 2, dtype=np.int64)
    me.edges.foreach_get("vertices", ev)
    ev = ev.reshape((ne, 2))
    elen = np.linalg.norm(V[ev[:, 0]] - V[ev[:, 1]], axis=1)
    adj: List[List[Tuple[int, float]]] = [[] for _ in range(N)]
    for (a_i, b_i), l in zip(ev.tolist(), elen.tolist()):
        adj[a_i].append((b_i, l))
        adj[b_i].append((a_i, l))

    hips_z = float((arm.matrix_world @ arm.data.bones["mixamorig:Hips"].head_local).z)
    neck_z = float((arm.matrix_world @ arm.data.bones["mixamorig:Neck"].head_local).z)
    shoulder_z = float((arm.matrix_world @ arm.data.bones["mixamorig:LeftArm"].head_local).z)
    knee_z = float((arm.matrix_world @ arm.data.bones["mixamorig:LeftLeg"].head_local).z)

    bone_segs = []
    bidx: Dict[str, int] = {}
    for bname in DEFORM_BONES:
        b = arm.data.bones.get(bname)
        if not b:
            continue
        h = np.array(arm.matrix_world @ b.head_local, dtype=np.float64)
        t = np.array(arm.matrix_world @ b.tail_local, dtype=np.float64)
        side = 0
        if "Left" in bname or "Right" in bname:
            side = 1 if (h[0] + t[0]) * 0.5 >= 0.0 else -1
        is_leg = any(k in bname for k in ("UpLeg", "Leg", "Foot", "ToeBase"))
        is_arm = any(k in bname for k in ("Arm", "Hand"))
        is_hand = "Hand" in bname
        is_upper_arm = bname in ("mixamorig:LeftArm", "mixamorig:RightArm")
        is_head = bname == "mixamorig:Head"
        ua_sigma = float(profile.get("upper_arm_sigma", 0.075))
        sigma = ua_sigma if is_upper_arm else (0.070 if is_arm else (0.076 if is_leg else (0.10 if is_head else 0.092)))
        vg = mesh.vertex_groups.new(name=bname)
        bidx[bname] = len(bone_segs)
        bone_segs.append((bname, h, t, side, is_leg, is_arm, is_hand, is_head, sigma, vg))

    B = len(bone_segs)
    W = np.zeros((N, B), dtype=np.float64)

    # ------------------------------------------------------------------
    # Step 1: Tight Arm Polyline & Core Arm Capsule (BEFORE Cloth Masks!)
    # ------------------------------------------------------------------
    r_arm = float(profile.get("arm_capsule_radius", cm.get("arm_capsule_radius", 0.115)))
    r_fa = float(profile.get("forearm_capsule_radius", cm.get("forearm_capsule_radius", 0.105)))
    r_hnd = float(profile.get("hand_capsule_radius", cm.get("hand_capsule_radius", 0.130)))
    back_y_margin = float(profile.get("arm_back_y_margin", cm.get("arm_back_y_margin", 0.085)))

    y_back_hard_cut = 9.0
    if cm.get("back_cloak_y_min") is not None:
        y_back_hard_cut = min(y_back_hard_cut, float(cm["back_cloak_y_min"]))
    scab_cfg = cm.get("lock_back_scabbard")
    if scab_cfg is None:
        scab_cfg = cm.get("back_scabbard_lock")

    in_arm_core: Dict[str, np.ndarray] = {}
    in_arm_envelope: Dict[str, np.ndarray] = {}
    in_distal_arm: Dict[str, np.ndarray] = {}
    in_medial_hip_by_side: Dict[str, np.ndarray] = {}
    hand_ext_tips: Dict[str, np.ndarray] = {}
    d_hand_ext_by_side: Dict[str, np.ndarray] = {}

    for s, sign in (("Left", 1.0), ("Right", -1.0)):
        sh = np.array(arm.matrix_world @ arm.data.bones[f"mixamorig:{s}Arm"].head_local, dtype=np.float64)
        el = np.array(arm.matrix_world @ arm.data.bones[f"mixamorig:{s}ForeArm"].head_local, dtype=np.float64)
        wr = np.array(arm.matrix_world @ arm.data.bones[f"mixamorig:{s}Hand"].head_local, dtype=np.float64)
        ht = np.array(arm.matrix_world @ arm.data.bones[f"mixamorig:{s}Hand"].tail_local, dtype=np.float64)

        hand_vec = ht - wr
        hand_len = float(np.linalg.norm(hand_vec))
        hand_dir = hand_vec / max(hand_len, 1e-8)
        hand_ext_tip = wr + hand_dir * max(hand_len + 0.095, 0.190)
        hand_ext_tips[s] = hand_ext_tip

        d0, P0, u0 = _seg_closest_points(V, sh, el)
        d1, P1, u1 = _seg_closest_points(V, el, wr)
        d2, P2, u2 = _seg_closest_points(V, wr, hand_ext_tip)
        d_hand_ext_by_side[s] = d2

        d_stack = np.stack([d0, d1, d2], axis=1)
        k_star = np.argmin(d_stack, axis=1)
        d_perp = d_stack[np.arange(N), k_star]
        P_close = np.where(
            (k_star == 0)[:, None],
            P0,
            np.where((k_star == 1)[:, None], P1, P2),
        )
        r_cap_v = np.where(k_star == 0, r_arm, np.where(k_star == 1, r_fa, r_hnd))
        # Continuous arm-chain parameter: 0=shoulder, 1=elbow, 2=wrist, 3=fingertips
        u_chain = np.where(k_star == 0, u0, np.where(k_star == 1, 1.0 + u1, 2.0 + u2))

        not_behind_arm = V[:, 1] <= (P_close[:, 1] + back_y_margin)
        if y_back_hard_cut < 5.0:
            # Outside the immediate shoulder cap, block vertices clearly behind back cloak/scabbard plane
            outside_sh = sign * V[:, 0] > abs(float(sh[0])) + 0.06
            not_behind_arm &= (~outside_sh) | (V[:, 1] < y_back_hard_cut)

        sh_abs_x = abs(float(sh[0]))
        torso_arm_x_cut = max(0.24, sh_abs_x + 0.06)
        in_medial_hip = (sign * V[:, 0] < torso_arm_x_cut) & (V[:, 2] < hips_z + 0.14)
        in_medial_hip_by_side[s] = in_medial_hip

        hand_z_floor = min(float(hand_ext_tip[2]) - 0.075, hips_z - 0.075)
        arm_z_top_margin = float(profile.get("arm_z_top_margin", cm.get("arm_z_top_margin", 0.10)))
        arm_z_ceil = max(
            shoulder_z + arm_z_top_margin,
            float(el[2]) + r_fa + 0.02,
            float(wr[2]) + r_hnd + 0.02,
            float(hand_ext_tip[2]) + r_hnd + 0.02,
        )
        side_x_min = sh_abs_x - 0.015

        # Optional diagonal pauldron ceiling above descending A-pose upper arm centerline
        pauldron_s = np.zeros(N, dtype=bool)
        if cm.get("protect_pauldrons", False):
            px_min = float(cm.get("pauldron_x_min", 0.170))
            p_clr = float(cm.get("pauldron_arm_clearance", 0.065))
            p_z_floor = shoulder_z - float(cm.get("pauldron_z_floor_below_sh", 0.14))
            t_sh_el = np.clip((sign * V[:, 0] - sh_abs_x) / max(0.05, sign * (el[0] - sh[0])), 0.0, 1.35)
            z_arm_line = sh[2] + t_sh_el * (el[2] - sh[2])
            pauldron_s = (
                (sign * V[:, 0] > px_min)
                & (V[:, 2] > np.maximum(z_arm_line + p_clr, p_z_floor))
                & (V[:, 2] <= shoulder_z + 0.45)
            )
        if s == "Left":
            pauldron_L_pre = pauldron_s
        else:
            pauldron_R_pre = pauldron_s

        core_s = (
            (d_perp <= r_cap_v)
            & (sign * V[:, 0] > side_x_min)
            & not_behind_arm
            & (~in_medial_hip)
            & (~pauldron_s)
            & (V[:, 2] >= hand_z_floor)
            & (V[:, 2] <= arm_z_ceil)
        )
        env_s = (
            (d_perp <= (r_cap_v + 0.030))
            & (sign * V[:, 0] > sh_abs_x - 0.030)
            & (V[:, 1] <= (P_close[:, 1] + back_y_margin + 0.025))
            & (~in_medial_hip)
            & (~pauldron_s)
            & (V[:, 2] >= hand_z_floor - 0.025)
            & (V[:, 2] <= arm_z_ceil + 0.025)
        )
        if y_back_hard_cut < 5.0:
            outside_sh = sign * V[:, 0] > sh_abs_x + 0.06
            env_s &= (~outside_sh) | (V[:, 1] < y_back_hard_cut)

        in_arm_core[s] = core_s
        in_arm_envelope[s] = env_s
        # Past elbow (u_chain >= 0.90): strictly arm/forearm/hand only (ZERO Spine/Shoulder!)
        # Restrict distal_arm_zone to core_s (not outer env_s halo) so fused rear-elbow cloth bridges can feather!
        in_distal_arm[s] = core_s & (u_chain >= 0.90)
        if s == "Left":
            u_chain_arm = np.where(env_s, u_chain, 0.0)
        else:
            u_chain_arm = np.maximum(u_chain_arm, np.where(env_s, u_chain, 0.0))

    arm_core_union = in_arm_core["Left"] | in_arm_core["Right"]
    arm_envelope_union = in_arm_envelope["Left"] | in_arm_envelope["Right"]
    distal_arm_union = in_distal_arm["Left"] | in_distal_arm["Right"]
    # Smooth C1 attenuation of torso/clavicle weights along the upper arm (0.15 -> 0.75)
    arm_torso_attenuate = np.where(
        arm_envelope_union,
        1.0 - smoothstep(0.15, 0.75, u_chain_arm),
        1.0,
    )

    # ------------------------------------------------------------------
    # Step 2: Pre-Classified Surgical Masks (Zero Overlap with Arm Core!)
    # ------------------------------------------------------------------
    feather_m = max(0.035, float(cm.get("feather_m", 0.045)))
    leg_cy = compute_leg_center_y_for_z(arm, V[:, 2])

    # 2.1 Rigid Head & Smooth Neck
    head_rigid_mask = np.zeros(N, dtype=bool)
    neck_blend_mask = np.zeros(N, dtype=bool)
    if cm.get("rigid_head", True):
        hx = float(cm.get("head_x_max", 0.165))
        hy_max = float(cm.get("head_y_max", 0.20))
        hz_max = float(cm.get("head_z_max", 9.9))
        in_head_col = (np.abs(V[:, 0]) < hx) & (V[:, 1] > -0.22) & (V[:, 1] < hy_max) & (V[:, 2] <= hz_max)
        head_rigid_mask = in_head_col & (V[:, 2] >= neck_z + 0.045)
        neck_blend_mask = in_head_col & (V[:, 2] >= neck_z - 0.035) & (V[:, 2] < neck_z + 0.045)

    # 2.2 Left Wing (`00 sucateiro`)
    left_wing_mask = np.zeros(N, dtype=bool)
    if cm.get("left_wing", False):
        left_wing_mask = (V[:, 0] > 0.155) & (V[:, 2] > shoulder_z + 0.02) & (~head_rigid_mask)

    # 2.2b Symmetric Winged / Spiked Pauldrons (computed above descending A-pose arm centerline!)
    pauldron_L_mask = pauldron_L_pre & (~head_rigid_mask)
    pauldron_R_mask = pauldron_R_pre & (~head_rigid_mask)
    pauldron_mask = pauldron_L_mask | pauldron_R_mask

    # 2.3 Back Fixture (`02 luminar` halo/wings, `05 emissario` cyan fan)
    back_fixture_mask = np.zeros(N, dtype=bool)
    if cm.get("protect_back_fixture", False):
        bf_y = float(cm.get("back_fixture_y_min", 0.04))
        bf_z = float(cm.get("back_fixture_z_min", shoulder_z - 0.04))
        wx = float(cm.get("back_fixture_wing_x_min", 0.16))
        wz = float(cm.get("back_fixture_wing_z_min", shoulder_z + 0.04))
        hz_cap = float(cm.get("head_z_max", 1.78))
        rear_fixture = (V[:, 1] > bf_y) & (V[:, 2] > bf_z) & (~head_rigid_mask)
        side_wings = (np.abs(V[:, 0]) > wx) & (V[:, 2] > wz) & (V[:, 1] > -0.05) & (~head_rigid_mask)
        above_head_halo = V[:, 2] > hz_cap
        back_fixture_mask = (rear_fixture | side_wings | above_head_halo) & (~head_rigid_mask) & (~arm_core_union)

    # 2.4 Collar Petals (`01 bio_alquimista`) — strictly excludes `arm_core_union`!
    collar_petals_mask = np.zeros(N, dtype=bool)
    if cm.get("protect_collar_petals", False):
        collar_petals_mask = (
            (V[:, 2] >= shoulder_z - 0.01)
            & (V[:, 2] <= neck_z + 0.075)
            & (np.abs(V[:, 0]) > 0.075)
            & (np.abs(V[:, 0]) < 0.23)
            & (~head_rigid_mask)
            & (~arm_core_union)
        )

    # 2.5 Back Scabbard (`18 espectro_fase`) — strictly excludes arm_envelope_union so arms never split!
    back_scabbard_mask = np.zeros(N, dtype=bool)
    if scab_cfg:
        sc_p = scab_cfg if isinstance(scab_cfg, dict) else {}
        sc_y = float(sc_p.get("y_min", 0.075))
        sc_z0 = float(sc_p.get("z_min", 0.74))
        sc_z1 = float(sc_p.get("z_max", 1.26))
        sc_x = float(sc_p.get("x_max", 0.50))
        l_sh_b = arm.data.bones.get("mixamorig:LeftArm")
        sc_sh_x = abs(float((arm.matrix_world @ l_sh_b.head_local).x)) if l_sh_b else 0.18
        sc_out_y = float(sc_p.get("outboard_y_min", max(sc_y + 0.035, 0.11)))
        back_scabbard_mask = (
            (V[:, 1] > sc_y)
            & (V[:, 2] >= sc_z0)
            & (V[:, 2] <= sc_z1)
            & (np.abs(V[:, 0]) <= sc_x)
            & ((np.abs(V[:, 0]) <= sc_sh_x + 0.02) | (V[:, 1] > sc_out_y))
            & (~arm_envelope_union)
        )

    # 2.6 Front Tabard (with ankle floor >= 0.22 and knee-pad exclusion!)
    front_tabard_mask = np.zeros(N, dtype=bool)
    tz_min = max(0.22, float(cm.get("front_tabard_z_min", 0.24)))
    if cm.get("protect_front_tabard", False):
        tx = float(cm.get("front_tabard_x", 0.145))
        ty_off = float(cm.get("front_tabard_y_offset", -0.032))
        protruding_front = (np.abs(V[:, 0]) < tx) & (V[:, 1] < leg_cy + ty_off)
        center_gap_front = (np.abs(V[:, 0]) < 0.065) & (V[:, 1] < leg_cy + 0.015)
        front_tabard_mask = (
            (V[:, 2] > tz_min)
            & (V[:, 2] < hips_z + 0.025)
            & (protruding_front | center_gap_front)
            & (~arm_core_union)
        )
        if cm.get("front_tabard_exclude_knees", True):
            in_knee_band = (V[:, 2] >= knee_z - 0.08) & (V[:, 2] <= knee_z + 0.08)
            not_kneepad = (np.abs(V[:, 0]) < min(tx, 0.082)) | (V[:, 1] < leg_cy + ty_off - 0.020)
            front_tabard_mask &= (~in_knee_band) | not_kneepad

    # 2.7 Back Cloak (strictly subtracts `arm_core_union` -> eliminates 01/05 elbow wing-fins!)
    back_cloak_mask = np.zeros(N, dtype=bool)
    if cm.get("protect_back_cloak", False):
        bx_max = float(cm.get("back_cloak_x_max", 0.34))
        by_off = float(cm.get("back_cloak_y_offset", 0.045))
        by_min_abs = float(cm.get("back_cloak_y_min", -9.0))
        bz_min = float(cm.get("back_cloak_z_min", 0.14))
        bz_top_off = float(cm.get("back_cloak_z_top_offset", -0.02))
        y_thresh = np.maximum(leg_cy + by_off, by_min_abs)
        protruding_back = (np.abs(V[:, 0]) < bx_max) & (V[:, 1] > y_thresh)
        center_gap_back = (np.abs(V[:, 0]) < 0.068) & (V[:, 1] > np.maximum(leg_cy + max(0.018, by_off - 0.025), by_min_abs))
        side_skirt_x_min = cm.get("back_cloak_side_skirt_x_min")
        if side_skirt_x_min is not None:
            side_skirt = (
                (np.abs(V[:, 0]) >= float(side_skirt_x_min))
                & (np.abs(V[:, 0]) < bx_max)
                & (V[:, 2] < hips_z + 0.04)
                & (V[:, 1] > float(cm.get("back_cloak_side_skirt_y_min", -0.10)))
            )
        else:
            side_skirt = np.zeros(N, dtype=bool)
        back_cloak_mask = (
            (V[:, 2] > bz_min)
            & (V[:, 2] < shoulder_z + bz_top_off)
            & (protruding_back | center_gap_back | side_skirt)
            & (~back_fixture_mask)
            & (~back_scabbard_mask)
            & (~head_rigid_mask)
            & (~arm_core_union)
        )

    rigid_upper_block = head_rigid_mask | left_wing_mask | pauldron_mask | back_fixture_mask | collar_petals_mask
    cloth_arm_barrier = front_tabard_mask | back_cloak_mask | back_scabbard_mask | rigid_upper_block

    zones_telemetry = {
        "arm_core_L": int(in_arm_core["Left"].sum()),
        "arm_core_R": int(in_arm_core["Right"].sum()),
        "head_rigid": int(head_rigid_mask.sum()),
        "neck_blend": int(neck_blend_mask.sum()),
        "left_wing": int(left_wing_mask.sum()),
        "pauldrons": int(pauldron_mask.sum()),
        "back_fixture": int(back_fixture_mask.sum()),
        "collar_petals": int(collar_petals_mask.sum()),
        "back_scabbard": int(back_scabbard_mask.sum()),
        "front_tabard": int(front_tabard_mask.sum()),
        "back_cloak": int(back_cloak_mask.sum()),
    }
    print(f"  [ZONES] {zones_telemetry}")

    # ------------------------------------------------------------------
    # Step 3: Tight Arm-Isolated Geodesic Base Weights
    # ------------------------------------------------------------------
    def geodesic_dist_from_seg(
        h: np.ndarray,
        t: np.ndarray,
        side: int,
        is_arm: bool,
        is_hand: bool,
        is_leg: bool,
    ) -> Tuple[np.ndarray, np.ndarray]:
        side_name = "Left" if side > 0 else "Right"
        seg_t = hand_ext_tips[side_name] if (is_hand and side != 0) else t
        ab = seg_t - h
        ab2 = float(np.dot(ab, ab)) + 1e-8
        u = np.clip(np.sum((V - h[None, :]) * ab[None, :], axis=1) / ab2, 0.0, 1.0)
        d_euc = np.linalg.norm(V - (h[None, :] + u[:, None] * ab[None, :]), axis=1)

        valid = np.ones(N, dtype=bool)
        if is_arm and side != 0:
            valid &= in_arm_core[side_name] & (~cloth_arm_barrier)
        elif is_leg and side != 0:
            valid &= (
                (side * V[:, 0] > 0.020)
                & (V[:, 2] < hips_z + 0.04)
                & (d_euc <= 0.26)
                & (~front_tabard_mask)
                & (~back_cloak_mask)
                & (~back_scabbard_mask)
                & (~arm_envelope_union)
            )

        seeds = np.zeros(N, dtype=bool)
        bins = np.minimum((u * 8).astype(int), 7)
        for k in range(8):
            mk = valid & (bins == k)
            if not mk.any():
                continue
            dmin = float(d_euc[mk].min())
            if is_arm and dmin > max(r_arm, r_hnd) + 0.03:
                continue
            tol = 0.034 if is_hand else 0.024
            seeds |= mk & (d_euc < dmin + tol)

        if is_hand and int(seeds.sum()) < 40:
            cand = np.where(valid & (d_euc <= r_hnd + 0.02))[0]
            if len(cand) > 0:
                order = cand[np.argsort(d_euc[cand])[: min(80, len(cand))]]
                seeds[order] = True

        dist = np.full(N, np.inf, dtype=np.float64)
        heap: List[Tuple[float, int]] = []
        for vi in np.where(seeds)[0].tolist():
            d0 = float(d_euc[vi])
            dist[vi] = d0
            heap.append((d0, vi))
        heapq.heapify(heap)

        max_geo = 0.28 if is_arm else 0.70
        env_mask = in_arm_envelope[side_name] if (is_arm and side != 0) else None
        while heap:
            dv, vi = heapq.heappop(heap)
            if dv > dist[vi] or dv > max_geo:
                continue
            for wj, l in adj[vi]:
                if is_leg and (front_tabard_mask[wj] or back_cloak_mask[wj] or back_scabbard_mask[wj] or arm_envelope_union[wj]):
                    continue
                if is_arm and (cloth_arm_barrier[wj] or (env_mask is not None and not env_mask[wj])):
                    continue
                nd = dv + l
                if nd < dist[wj] and nd <= max_geo:
                    dist[wj] = nd
                    heapq.heappush(heap, (nd, wj))

        if is_arm and side != 0:
            cap_euc = (r_hnd + 0.025) if is_hand else (r_arm + 0.025)
            dist[d_euc > cap_euc] = np.inf
            dist[cloth_arm_barrier] = np.inf
            dist[in_medial_hip_by_side[side_name]] = np.inf
            dist[~in_arm_envelope[side_name]] = np.inf
        elif is_leg and side != 0:
            dist[d_euc > 0.28] = np.inf
            dist[side * V[:, 0] < -0.005] = np.inf
            dist[V[:, 2] > hips_z + 0.06] = np.inf
            dist[front_tabard_mask | back_cloak_mask | back_scabbard_mask | arm_envelope_union] = np.inf
        return dist, d_euc

    for bi, (bname, h, t, side, is_leg, is_arm, is_hand, is_head, sigma, vg) in enumerate(bone_segs):
        g, d_euc = geodesic_dist_from_seg(h, t, side, is_arm, is_hand, is_leg)
        if not is_arm and not is_leg:
            eff_d = np.minimum(g, d_euc * 1.12)
            if is_head:
                above_neck = V[:, 2] > (neck_z + 0.03)
                eff_d = np.where(above_neck & (np.abs(V[:, 0]) < 0.22), eff_d * 0.45, eff_d)
            W[:, bi] = np.exp(-((eff_d / sigma) ** 2))
            if is_head:
                hx_cap = float(cm.get("head_x_max", 0.18))
                W[:, bi] *= (1.0 - smoothstep(hx_cap - 0.02, hx_cap + 0.04, np.abs(V[:, 0])))
                W[:, bi] *= smoothstep(neck_z - 0.06, neck_z + 0.02, V[:, 2])
            elif bname == "mixamorig:Neck":
                W[:, bi] *= (1.0 - smoothstep(0.14, 0.22, np.abs(V[:, 0])))
                W[:, bi] *= smoothstep(shoulder_z - 0.06, neck_z - 0.01, V[:, 2])
            elif "Shoulder" in bname:
                W[head_rigid_mask | neck_blend_mask, bi] = 0.0
                sh_side = 1.0 if "Left" in bname else -1.0
                sh_tail_x = abs(float(t[0]))
                outboard_d = sh_side * V[:, 0] - sh_tail_x
                # Smoothly hand off clavicle -> Arm right over the deltoid (0.01..0.09 m outboard)
                W[:, bi] *= (1.0 - smoothstep(0.01, 0.09, outboard_d))
                W[:, bi] *= (1.0 - smoothstep(0.08, 0.16, d_euc))
            elif bname in ("mixamorig:Spine", "mixamorig:Spine1", "mixamorig:Spine2"):
                # Torso bones fade cleanly past the shoulder socket on non-cloth arm vertices
                l_sh_x = abs(float((arm.matrix_world @ arm.data.bones["mixamorig:LeftArm"].head_local).x))
                out_torso = np.abs(V[:, 0]) - l_sh_x
                torso_arm_fade = 1.0 - smoothstep(0.01, 0.10, out_torso)
                W[:, bi] *= np.where(cloth_arm_barrier | (~arm_envelope_union), 1.0, torso_arm_fade)
            # Smoothly attenuate torso/clavicle/head weights along upper arm -> 0.0 before elbow!
            W[:, bi] *= np.where(cloth_arm_barrier, 1.0, arm_torso_attenuate)
            W[distal_arm_union & (~cloth_arm_barrier), bi] = 0.0
        else:
            W[:, bi] = np.where(np.isfinite(g), np.exp(-((g / sigma) ** 2)), 0.0)

    # Safe >= 60 hand-vert fallback strictly inside tight hand capsule
    for bi, (bname, h, t, side, is_leg, is_arm, is_hand, is_head, sigma, vg) in enumerate(bone_segs):
        if not is_hand or side == 0:
            continue
        side_name = "Left" if side > 0 else "Right"
        if int(np.sum(W[:, bi] > 0.15)) < 60:
            d_h = d_hand_ext_by_side[side_name]
            cand = np.where(in_arm_core[side_name] & (d_h <= r_hnd + 0.02) & (~cloth_arm_barrier))[0]
            if len(cand) > 0:
                nearest = cand[np.argsort(d_h[cand])[: min(120, len(cand))]]
                W[nearest, bi] = np.maximum(W[nearest, bi], 0.90)

    # Safe zero-weight fallback (hanging fingertips inside arm_envelope go to Hand/Arm, NEVER UpLeg!)
    w_sum = np.sum(W, axis=1)
    zero_vs = np.where(w_sum < 1e-8)[0]
    if len(zero_vs) > 0:
        non_arm_bis = [k for k in range(B) if not bone_segs[k][5]]
        arm_bis_by_side = {
            "Left": [k for k in range(B) if bone_segs[k][5] and bone_segs[k][3] > 0],
            "Right": [k for k in range(B) if bone_segs[k][5] and bone_segs[k][3] < 0],
        }
        for vi in zero_vs.tolist():
            v = V[vi]
            if in_arm_envelope["Left"][vi] and not cloth_arm_barrier[vi]:
                pool = arm_bis_by_side["Left"]
            elif in_arm_envelope["Right"][vi] and not cloth_arm_barrier[vi]:
                pool = arm_bis_by_side["Right"]
            else:
                pool = non_arm_bis
            best_bi = min(
                pool,
                key=lambda k: float(
                    np.sum((v - 0.5 * (bone_segs[k][1] + (hand_ext_tips["Left" if bone_segs[k][3] > 0 else "Right"] if bone_segs[k][6] else bone_segs[k][2]))) ** 2)
                ),
            )
            W[vi, best_bi] = 1.0

    W /= np.maximum(np.sum(W, axis=1, keepdims=True), 1e-8)

    # Semantic barrier maps for Laplacian smoothing & cliff smoothing
    left_leg_zone = (V[:, 0] > 0.03) & (V[:, 2] < hips_z - 0.04) & (~front_tabard_mask) & (~back_cloak_mask) & (~arm_envelope_union)
    right_leg_zone = (V[:, 0] < -0.03) & (V[:, 2] < hips_z - 0.04) & (~front_tabard_mask) & (~back_cloak_mask) & (~arm_envelope_union)
    barriers = {
        "head_zone": head_rigid_mask | neck_blend_mask,
        "no_arm_zone": back_cloak_mask | back_scabbard_mask | front_tabard_mask | back_fixture_mask | collar_petals_mask | left_wing_mask,
        "no_leg_zone": back_scabbard_mask | head_rigid_mask | neck_blend_mask | back_fixture_mask,
        "arm_core_union": arm_envelope_union,
        "distal_arm_zone": distal_arm_union & (~cloth_arm_barrier),
        "left_leg_zone": left_leg_zone,
        "right_leg_zone": right_leg_zone,
    }
    _enforce_weight_barriers(W, bidx, barriers)
    W /= np.maximum(np.sum(W, axis=1, keepdims=True), 1e-8)

    # Gentle body-only base Laplacian smooth on W (2 passes, factor=0.30, respecting all barriers!)
    W = _laplacian_smooth_W(
        W,
        ev,
        N,
        bidx,
        barriers,
        active_mask=(~head_rigid_mask),
        iters=2,
        factor=0.30,
    )

    # ------------------------------------------------------------------
    # Step 4: Smoothstep Feathered Surgical Blends (Zero Binary Cliffs!)
    # ------------------------------------------------------------------
    arm_sh_cols = [
        bidx[bn]
        for bn in (
            "mixamorig:LeftShoulder",
            "mixamorig:LeftArm",
            "mixamorig:LeftForeArm",
            "mixamorig:LeftHand",
            "mixamorig:RightShoulder",
            "mixamorig:RightArm",
            "mixamorig:RightForeArm",
            "mixamorig:RightHand",
        )
        if bn in bidx
    ]
    arm_only_cols = [
        bidx[bn]
        for bn in (
            "mixamorig:LeftArm",
            "mixamorig:LeftForeArm",
            "mixamorig:LeftHand",
            "mixamorig:RightArm",
            "mixamorig:RightForeArm",
            "mixamorig:RightHand",
        )
        if bn in bidx
    ]
    all_leg_cols = [
        bidx[bn]
        for bn in (
            "mixamorig:LeftUpLeg",
            "mixamorig:LeftLeg",
            "mixamorig:LeftFoot",
            "mixamorig:LeftToeBase",
            "mixamorig:RightUpLeg",
            "mixamorig:RightLeg",
            "mixamorig:RightFoot",
            "mixamorig:RightToeBase",
        )
        if bn in bidx
    ]

    def _blend_uniform_target(
        core_mask: np.ndarray,
        target_weights: Dict[str, float],
        f_m: float,
        block_out: Optional[np.ndarray] = None,
        zero_cols: Optional[Sequence[int]] = None,
        zero_alpha_thresh: float = 0.01,
    ) -> np.ndarray:
        if not np.any(core_mask):
            return np.zeros(N, dtype=np.float64)
        alpha = compute_feathered_alpha(core_mask, adj, feather_m=f_m, block_outside_mask=block_out)
        tgt = np.zeros(B, dtype=np.float64)
        for bn, val in target_weights.items():
            if bn in bidx:
                tgt[bidx[bn]] = float(val)
        tgt /= max(float(np.sum(tgt)), 1e-8)

        act = alpha > 1e-4
        a_col = alpha[act, None]
        W[act] = (1.0 - a_col) * W[act] + a_col * tgt[None, :]
        if zero_cols:
            z_act = alpha >= zero_alpha_thresh
            W[np.ix_(z_act, list(zero_cols))] = 0.0
        s = np.sum(W[act], axis=1, keepdims=True)
        W[act] = np.where(s > 1e-8, W[act] / np.maximum(s, 1e-8), tgt[None, :])
        return alpha

    # 4.1 Rigid Head + Smoothstep Neck (zero shoulder/arm bleed!)
    alpha_head = np.zeros(N, dtype=np.float64)
    if np.any(head_rigid_mask):
        alpha_head = _blend_uniform_target(
            head_rigid_mask,
            {"mixamorig:Head": 1.0},
            f_m=max(0.035, min(0.045, feather_m)),
            block_out=arm_core_union,
            zero_cols=arm_sh_cols,
        )
    if np.any(neck_blend_mask):
        alpha_nk = compute_feathered_alpha(neck_blend_mask, adj, feather_m=0.035, block_outside_mask=arm_core_union)
        sp2_c, nk_c, hd_c = bidx["mixamorig:Spine2"], bidx["mixamorig:Neck"], bidx["mixamorig:Head"]
        for vi in np.where(alpha_nk > 1e-4)[0].tolist():
            a = float(alpha_nk[vi])
            u_nk = float(smoothstep(neck_z - 0.040, neck_z + 0.045, V[vi, 2]))
            w_hd = float(smoothstep(0.35, 1.0, u_nk))
            w_sp2 = max(0.0, 1.0 - float(smoothstep(0.0, 0.65, u_nk))) * 0.70
            w_nk = max(0.0, 1.0 - w_hd - w_sp2)
            tgt = np.zeros(B, dtype=np.float64)
            tgt[sp2_c] = w_sp2
            tgt[nk_c] = w_nk
            tgt[hd_c] = w_hd
            tgt /= max(float(np.sum(tgt)), 1e-8)
            row = (1.0 - a) * W[vi] + a * tgt
            if a > 0.01 and arm_sh_cols:
                row[arm_sh_cols] = 0.0
            rsum = float(np.sum(row))
            W[vi] = (row / rsum) if rsum > 1e-8 else tgt

    # 4.2 Back Fixture (halo/wings/cyan fan -> 100% Spine2 feathered)
    if np.any(back_fixture_mask):
        _blend_uniform_target(
            back_fixture_mask,
            {"mixamorig:Spine2": 1.0},
            f_m=feather_m,
            block_out=head_rigid_mask | arm_core_union,
            zero_cols=arm_only_cols,
        )

    # 4.3 Left Wing (`00 sucateiro` -> 0.78 Spine2 + 0.22 LeftShoulder feathered)
    if np.any(left_wing_mask):
        _blend_uniform_target(
            left_wing_mask,
            {"mixamorig:Spine2": 0.78, "mixamorig:LeftShoulder": 0.22},
            f_m=max(0.050, feather_m),
            block_out=head_rigid_mask,
            zero_cols=arm_only_cols,
        )

    # 4.3b Symmetric Winged / Spiked Pauldrons -> 0.70 Spine2 + 0.30 side Shoulder (wide C1 feather over pauldron!)
    alpha_pld = np.zeros(N, dtype=np.float64)
    pld_f = max(0.08, float(cm.get("pauldron_feather_m", 0.11)))
    if np.any(pauldron_L_mask):
        a_l = _blend_uniform_target(
            pauldron_L_mask,
            {"mixamorig:Spine2": 0.70, "mixamorig:LeftShoulder": 0.30},
            f_m=pld_f,
            block_out=head_rigid_mask,
            zero_cols=arm_only_cols,
            zero_alpha_thresh=0.95,
        )
        alpha_pld = np.maximum(alpha_pld, a_l)
    if np.any(pauldron_R_mask):
        a_r = _blend_uniform_target(
            pauldron_R_mask,
            {"mixamorig:Spine2": 0.70, "mixamorig:RightShoulder": 0.30},
            f_m=pld_f,
            block_out=head_rigid_mask,
            zero_cols=arm_only_cols,
            zero_alpha_thresh=0.95,
        )
        alpha_pld = np.maximum(alpha_pld, a_r)

    # 4.4 Collar Petals (`01 bio_alquimista` -> 0.82 Spine2 + 0.18 Neck feathered, zero arm/shoulder bleed in core)
    alpha_collar = np.zeros(N, dtype=np.float64)
    if np.any(collar_petals_mask):
        alpha_collar = _blend_uniform_target(
            collar_petals_mask,
            {"mixamorig:Spine2": 0.82, "mixamorig:Neck": 0.18},
            f_m=feather_m,
            block_out=head_rigid_mask | arm_core_union,
            zero_cols=arm_sh_cols,
            zero_alpha_thresh=0.80,
        )

    # 4.5 Front Tabard (smooth symmetric Hips + gentle balanced thighs, feathered!)
    alpha_ft = np.zeros(N, dtype=np.float64)
    if np.any(front_tabard_mask):
        alpha_ft = compute_feathered_alpha(front_tabard_mask, adj, feather_m=feather_m, block_outside_mask=arm_core_union)
        hip_c = bidx["mixamorig:Hips"]
        lul_c = bidx["mixamorig:LeftUpLeg"]
        rul_c = bidx["mixamorig:RightUpLeg"]
        for vi in np.where(alpha_ft > 1e-4)[0].tolist():
            a = float(alpha_ft[vi])
            down = float(smoothstep(hips_z + 0.02, tz_min, V[vi, 2]))
            leg_share = 0.22 * (down ** 1.3)
            tgt = np.zeros(B, dtype=np.float64)
            tgt[hip_c] = 1.0 - leg_share
            tgt[lul_c] = 0.5 * leg_share
            tgt[rul_c] = 0.5 * leg_share
            row = (1.0 - a) * W[vi] + a * tgt
            if a >= 0.90 and arm_only_cols:
                row[arm_only_cols] = 0.0
            rsum = float(np.sum(row))
            W[vi] = (row / rsum) if rsum > 1e-8 else tgt

    # 4.6 Back Cloak — C1 Continuous Z-Spline (ZERO step discontinuities, ZERO hard boundary cliffs!)
    alpha_bc = np.zeros(N, dtype=np.float64)
    if np.any(back_cloak_mask):
        alpha_bc = compute_feathered_alpha(back_cloak_mask, adj, feather_m=max(0.055, feather_m), block_outside_mask=arm_core_union)
        hip_c = bidx["mixamorig:Hips"]
        sp0_c = bidx["mixamorig:Spine"]
        sp1_c = bidx["mixamorig:Spine1"]
        sp2_c = bidx["mixamorig:Spine2"]
        for vi in np.where(alpha_bc > 1e-4)[0].tolist():
            a = float(alpha_bc[vi])
            z = float(V[vi, 2])
            w_sp2 = float(smoothstep(hips_z + 0.14, hips_z + 0.34, z))
            w_sp1 = float(smoothstep(hips_z + 0.02, hips_z + 0.18, z)) * (1.0 - 0.65 * w_sp2)
            w_sp0 = float(smoothstep(hips_z - 0.12, hips_z + 0.06, z)) * (
                1.0 - float(smoothstep(hips_z + 0.12, hips_z + 0.26, z))
            )
            w_hip = max(0.0, 1.0 - float(smoothstep(hips_z - 0.06, hips_z + 0.14, z)))
            s_tot = w_hip + w_sp0 + w_sp1 + w_sp2
            if s_tot <= 1e-8:
                w_hip, s_tot = 1.0, 1.0
            tgt = np.zeros(B, dtype=np.float64)
            tgt[hip_c] = w_hip / s_tot
            tgt[sp0_c] = w_sp0 / s_tot
            tgt[sp1_c] = w_sp1 / s_tot
            tgt[sp2_c] = w_sp2 / s_tot
            row = (1.0 - a) * W[vi] + a * tgt
            # Zero arm/leg weights ONLY in deep cloak interior (alpha >= 0.95) so fused cape-arm seams feather smoothly!
            if a >= 0.95 and arm_only_cols:
                row[arm_only_cols] = 0.0
            if a >= 0.98 and all_leg_cols:
                row[all_leg_cols] = 0.0
            rsum = float(np.sum(row))
            W[vi] = (row / rsum) if rsum > 1e-8 else tgt

    # 4.6b Foot-Sole 0% UpLeg/Leg Lock (smooth Z-ramp up to ankle_z - 0.015 m, prevents sole slide!)
    z_min_mesh = float(V[:, 2].min()) if N > 0 else 0.0
    z_rel = V[:, 2] - z_min_mesh
    up_shin_cols = [
        bidx[bn]
        for bn in (
            "mixamorig:LeftUpLeg",
            "mixamorig:LeftLeg",
            "mixamorig:RightUpLeg",
            "mixamorig:RightLeg",
        )
        if bn in bidx
    ]
    torso_head_cols = [
        bidx[bn]
        for bn in (
            "mixamorig:Hips",
            "mixamorig:Spine",
            "mixamorig:Spine1",
            "mixamorig:Spine2",
            "mixamorig:Neck",
            "mixamorig:Head",
        )
        if bn in bidx
    ]
    sole_core_z = 0.042
    sole_no_leg_mask = (
        (z_rel <= sole_core_z)
        & (~arm_envelope_union)
        & (~front_tabard_mask)
        & (~back_cloak_mask)
    )
    for s, side_cond in (("Left", V[:, 0] >= 0.0), ("Right", V[:, 0] < 0.0)):
        ank_b = arm.data.bones.get(f"mixamorig:{s}Foot")
        ank_z_rel = (float((arm.matrix_world @ ank_b.head_local).z) - z_min_mesh) if ank_b else 0.11
        z_ramp_top = max(0.068, ank_z_rel - 0.015)
        foot_band = (
            side_cond
            & (z_rel <= z_ramp_top)
            & (~arm_envelope_union)
            & (~front_tabard_mask)
            & (~back_cloak_mask)
        )
        if not np.any(foot_band):
            continue
        f_col = bidx.get(f"mixamorig:{s}Foot")
        band_idx = np.where(foot_band)[0]
        keep_leg = smoothstep(sole_core_z, z_ramp_top, z_rel[band_idx])
        for k_i, vi in enumerate(band_idx.tolist()):
            kl = float(keep_leg[k_i])
            row = W[vi].copy()
            if up_shin_cols:
                row[up_shin_cols] *= kl
            if z_rel[vi] <= sole_core_z:
                if up_shin_cols:
                    row[up_shin_cols] = 0.0
                if arm_sh_cols:
                    row[arm_sh_cols] = 0.0
                if torso_head_cols:
                    row[torso_head_cols] = 0.0
            rsum = float(np.sum(row))
            if rsum > 1e-6:
                W[vi] = row / rsum
            elif f_col is not None:
                W[vi, :] = 0.0
                W[vi, f_col] = 1.0

    # Update barriers for cliff smoother: protect deep interiors (alpha >= 0.95), NEVER conflicting feather rims!
    torso_core_no_arm = (np.abs(V[:, 0]) < 0.165) & (V[:, 2] < shoulder_z - 0.12) & (~arm_core_union)
    barriers["no_arm_zone"] = (
        (alpha_bc >= 0.95)
        | (alpha_ft >= 0.95)
        | (alpha_pld >= 0.95)
        | torso_core_no_arm
        | back_fixture_mask
        | left_wing_mask
    )
    barriers["no_arm_sh_zone"] = np.zeros(N, dtype=bool)
    barriers["no_leg_zone"] = (
        (alpha_bc >= 0.95)
        | head_rigid_mask
        | neck_blend_mask
        | back_fixture_mask
    )
    barriers["sole_no_leg_zone"] = sole_no_leg_mask
    barriers["distal_arm_zone"] = distal_arm_union & (~cloth_arm_barrier) & (alpha_bc < 0.05)
    barriers["head_zone"] = head_rigid_mask | neck_blend_mask

    # 4.7 F3 Special Weight Hooks (`wrist_veil_gradient`, `lock_back_scabbard`) — update barriers BEFORE Step 5!
    hook_telemetry: List[Dict[str, Any]] = []
    veil_mask_total = np.zeros(N, dtype=bool)
    veil_alpha_total = np.zeros(N, dtype=np.float64)
    alpha_scab = np.zeros(N, dtype=np.float64)
    if cm.get("wrist_veil_gradient"):
        res_v = wrist_veil_gradient(V, adj, arm, W, bidx, cm["wrist_veil_gradient"])
        veil_mask_total = np.asarray(res_v.pop("_veil_mask", np.zeros(N, dtype=bool)), dtype=bool)
        veil_alpha_total = np.asarray(res_v.pop("_veil_alpha", np.zeros(N, dtype=np.float64)), dtype=np.float64)
        # Wide unblocked proximity halo ensures distal_arm_zone never creates a cliff at the veil-to-arm seam
        veil_prox = compute_feathered_alpha(veil_mask_total, adj, feather_m=0.12)
        veil_protect = veil_mask_total | (veil_alpha_total >= 0.02)
        barriers["no_leg_zone"] = barriers["no_leg_zone"] | veil_mask_total
        barriers["no_arm_zone"] = barriers["no_arm_zone"] & (~veil_protect)
        barriers["no_arm_sh_zone"] = barriers["no_arm_sh_zone"] & (~veil_protect)
        barriers["distal_arm_zone"] = barriers["distal_arm_zone"] & (veil_prox <= 0.01)
        hook_telemetry.append(res_v)
        print(f"  [WEIGHT HOOK] wrist_veil_gradient -> {res_v}")
    if scab_cfg:
        sc_params = dict(scab_cfg) if isinstance(scab_cfg, dict) else {}
        sc_params["_arm_core_union"] = arm_core_union
        sc_params["_arm_exclude_mask"] = arm_envelope_union
        res_s = lock_back_scabbard(V, adj, arm, W, bidx, sc_params)
        scab_mask_act = np.asarray(res_s.pop("_scab_mask", np.zeros(N, dtype=bool)), dtype=bool)
        alpha_scab = np.asarray(res_s.pop("_alpha_scab", np.zeros(N, dtype=np.float64)), dtype=np.float64)
        # Unblocked proximity halo keeps a clean >=8 cm feathered buffer between distal_arm_zone and scab_deep
        scab_prox = compute_feathered_alpha(scab_mask_act, adj, feather_m=0.16)
        scab_deep = alpha_scab >= 0.85
        barriers["no_arm_sh_zone"] = barriers["no_arm_sh_zone"] | scab_deep
        barriers["no_arm_zone"] = barriers["no_arm_zone"] | scab_deep
        barriers["no_leg_zone"] = barriers["no_leg_zone"] | scab_deep
        barriers["distal_arm_zone"] = barriers["distal_arm_zone"] & (scab_prox <= 0.01)
        hook_telemetry.append(res_s)
        print(f"  [WEIGHT HOOK] lock_back_scabbard -> {res_s}")

    # ------------------------------------------------------------------
    # Step 5: Distance-Aware Barrier-Respecting Weight-Cliff Smoother
    # ------------------------------------------------------------------
    W, max_edge_jump, edges_gt_05 = smooth_weight_cliffs(
        W,
        ev,
        elen,
        N,
        bidx,
        barriers,
        cliff_thresh=float(cm.get("cliff_thresh", 0.14)),
        max_grad=float(cm.get("cliff_max_grad", 4.0)),
        iters=int(cm.get("cliff_smooth_iters", 64)),
        factor=0.50,
        freeze_mask=(alpha_head >= 0.98),
    )

    # Final hard enforcement on head rigid zone, scabbard/cloak, and boot soles
    _enforce_weight_barriers(W, bidx, barriers)
    if np.any(head_rigid_mask):
        # Ensure pure Head inside deep interior of head_rigid_mask without creating neck cliff
        W[np.ix_(head_rigid_mask, arm_sh_cols)] = 0.0
    W /= np.maximum(np.sum(W, axis=1, keepdims=True), 1e-8)

    # Truncate to top-4 bones (> 0.002) and normalize exact sum == 1.0
    k_top = min(4, B)
    top_idx = np.argpartition(-W, k_top - 1, axis=1)[:, :k_top]
    rows = np.arange(N)[:, None]
    top_w = W[rows, top_idx]
    top_w = np.where(top_w > 0.002, top_w, 0.0)
    tw_sum = np.sum(top_w, axis=1, keepdims=True)
    # Safeguard: if all 4 weights were <= 0.002, keep single argmax
    zero_r = tw_sum[:, 0] <= 1e-8
    if np.any(zero_r):
        best_b = np.argmax(W[zero_r], axis=1)
        top_idx[zero_r, 0] = best_b
        top_w[zero_r, :] = 0.0
        top_w[zero_r, 0] = 1.0
        tw_sum = np.sum(top_w, axis=1, keepdims=True)
    top_w /= np.maximum(tw_sum, 1e-8)

    # Reconstruct final truncated W for exact telemetry reporting
    W_fin = np.zeros_like(W)
    W_fin[rows, top_idx] = top_w

    # Batch-write vertex groups cleanly
    for bi in range(B):
        vg = bone_segs[bi][9]
        vs = np.where(W_fin[:, bi] > 0.002)[0]
        for vi in vs.tolist():
            vg.add([vi], float(W_fin[vi, bi]), "REPLACE")

    # Built-in Post-Skinning Telemetry & Assertions
    lh_c = bidx["mixamorig:LeftHand"]
    rh_c = bidx["mixamorig:RightHand"]
    wLH = int(np.sum(W_fin[:, lh_c] > 0.05))
    wRH = int(np.sum(W_fin[:, rh_c] > 0.05))

    lh_vs = np.where(W_fin[:, lh_c] > 0.05)[0]
    rh_vs = np.where(W_fin[:, rh_c] > 0.05)[0]
    max_hand_dist_L = float(d_hand_ext_by_side["Left"][lh_vs].max()) if len(lh_vs) > 0 else 0.0
    max_hand_dist_R = float(d_hand_ext_by_side["Right"][rh_vs].max()) if len(rh_vs) > 0 else 0.0

    head_arm_bleed = (
        int(np.sum(np.sum(W_fin[np.ix_(head_rigid_mask, arm_sh_cols)], axis=1) > 0.01))
        if np.any(head_rigid_mask)
        else 0
    )
    cloak_check_mask = back_cloak_mask & (~veil_mask_total) & (veil_alpha_total < 0.05)
    cloak_arm_bleed = (
        int(np.sum(np.sum(W_fin[np.ix_(cloak_check_mask, arm_only_cols)], axis=1) > 0.01))
        if np.any(cloak_check_mask)
        else 0
    )
    sole_check_mask = (z_rel <= 0.035) & sole_no_leg_mask
    sole_leg_bleed_verts = (
        int(np.sum(np.sum(W_fin[np.ix_(sole_check_mask, up_shin_cols)], axis=1) > 0.01))
        if (np.any(sole_check_mask) and up_shin_cols)
        else 0
    )
    delta_fin = 0.5 * np.sum(np.abs(W_fin[ev[:, 0]] - W_fin[ev[:, 1]]), axis=1) if len(ev) > 0 else np.zeros(1)
    max_jump_fin = float(delta_fin.max())
    edges_gt_05_fin = int(np.sum(delta_fin > 0.50))

    skin_telemetry = {
        "zones": zones_telemetry,
        "weight_hooks": hook_telemetry,
        "wLH": wLH,
        "wRH": wRH,
        "max_hand_vert_dist_m": {"L": round(max_hand_dist_L, 4), "R": round(max_hand_dist_R, 4)},
        "head_arm_bleed": head_arm_bleed,
        "cloak_arm_bleed": cloak_arm_bleed,
        "sole_leg_bleed_verts": sole_leg_bleed_verts,
        "max_edge_weight_jump": round(max_jump_fin, 4),
        "edges_gt_05": edges_gt_05_fin,
    }
    print(
        f"  [SKINNING] wLH={wLH} wRH={wRH} handDist=(L:{max_hand_dist_L:.3f}m, R:{max_hand_dist_R:.3f}m) "
        f"headArmBleed={head_arm_bleed} cloakArmBleed={cloak_arm_bleed} soleLegBleed={sole_leg_bleed_verts} "
        f"maxEdgeJump={max_jump_fin:.3f} edges>0.5={edges_gt_05_fin}"
    )

    if wLH < 40 or wRH < 40:
        raise RuntimeError(f"Hand vertex count too low: wLH={wLH}, wRH={wRH} (minimum 40 required)")
    if head_arm_bleed != 0:
        raise RuntimeError(f"Head-arm bleed assertion failed: head_arm_bleed={head_arm_bleed}")
    if not cm.get("wrist_veil_gradient"):
        if max_hand_dist_L > 0.25 or max_hand_dist_R > 0.25:
            raise RuntimeError(
                f"Far hand vertex captured outside tight capsule: L={max_hand_dist_L:.3f}m, R={max_hand_dist_R:.3f}m"
            )
        if max_hand_dist_L > 0.16 or max_hand_dist_R > 0.16:
            print(f"  [WARN HAND DIST] L={max_hand_dist_L:.3f}m R={max_hand_dist_R:.3f}m > 0.16m")

    return skin_telemetry


# ---------------------------------------------------------------------------
# Canonical -4.0 deg T-Pose Bake & Unity Model Meta Reset
# ---------------------------------------------------------------------------


def bake_to_canonical_tpose(
    mesh: bpy.types.Object,
    arm: bpy.types.Object,
    canon_arm_w: Dict[str, mathutils.Vector],
    skip_bake: bool = False,
) -> Dict[str, Any]:
    """
    Bake the fitted mesh + armature into straight collinear -4.0 deg T-Pose while
    strictly keeping `Armature.location == (0.0, 0.0, 0.0)` for F6 meta sync parity.
    """
    relaxed_crease_verts = 0
    max_crease_relax_mm = 0.0
    if not skip_bake:
        # Record pre-bake A-pose edge lengths to detect folded/collapsed shoulder creases after A->T lift
        V_pre = get_world_coords_np(mesh)
        me_pre = mesh.data
        ne_pre = len(me_pre.edges)
        ev_pre = np.empty(ne_pre * 2, dtype=np.int64)
        me_pre.edges.foreach_get("vertices", ev_pre)
        ev_pre = ev_pre.reshape((ne_pre, 2))
        L_pre = np.linalg.norm(V_pre[ev_pre[:, 0]] - V_pre[ev_pre[:, 1]], axis=1) if ne_pre > 0 else np.zeros(0)

        bpy.ops.object.select_all(action="DESELECT")
        arm.select_set(True)
        bpy.context.view_layer.objects.active = arm
        bpy.ops.object.mode_set(mode="POSE")

        mw3_inv = arm.matrix_world.to_3x3().inverted()
        for s in ("Left", "Right"):
            straight_local = (mw3_inv @ canon_arm_w[s]).normalized()
            for part in ("Arm", "ForeArm", "Hand"):
                pb = arm.pose.bones.get(f"mixamorig:{s}{part}")
                if not pb:
                    continue
                bpy.context.view_layer.update()
                head = pb.head.copy()
                cur_dir = (pb.tail - pb.head).normalized()
                R = cur_dir.rotation_difference(straight_local).to_matrix().to_4x4()
                pb.matrix = mathutils.Matrix.Translation(head) @ R @ mathutils.Matrix.Translation(-head) @ pb.matrix
                bpy.context.view_layer.update()

        bpy.ops.object.mode_set(mode="OBJECT")

        bpy.ops.object.select_all(action="DESELECT")
        mesh.select_set(True)
        bpy.context.view_layer.objects.active = mesh
        mod = next((m for m in mesh.modifiers if m.type == "ARMATURE"), None)
        if mod:
            bpy.ops.object.modifier_apply(modifier=mod.name)

        # Gentle localized crease-unfold ONLY on edges collapsed < 0.80x during A->T lift (capped <= 0.010 m/vert!)
        if ne_pre > 0 and len(mesh.data.vertices) == len(V_pre):
            co_t = np.empty(len(mesh.data.vertices) * 3, dtype=np.float64)
            mesh.data.vertices.foreach_get("co", co_t)
            co_t = co_t.reshape((-1, 3))
            co_orig = co_t.copy()
            u_e, v_e = ev_pre[:, 0], ev_pre[:, 1]
            valid_pre = L_pre > 0.0005
            max_disp_m = 0.010
            for _ in range(32):
                L_cur = np.linalg.norm(co_t[u_e] - co_t[v_e], axis=1)
                collapsed = valid_pre & (L_cur < 0.80 * L_pre)
                if not np.any(collapsed):
                    break
                c_idx = np.where(collapsed)[0]
                uu, vv = u_e[c_idx], v_e[c_idx]
                diff = co_t[vv] - co_t[uu]
                dist = np.linalg.norm(diff, axis=1, keepdims=True)
                pre_dir = V_pre[vv] - V_pre[uu]
                pre_dir /= np.maximum(np.linalg.norm(pre_dir, axis=1, keepdims=True), 1e-8)
                dir_u = np.where(dist > 1e-5, diff / np.maximum(dist, 1e-8), pre_dir)
                target_len = 0.82 * L_pre[c_idx][:, None]
                push = 0.45 * np.maximum(0.0, target_len - dist) * dir_u
                disp = np.zeros_like(co_t)
                cnt = np.zeros(len(co_t), dtype=np.float64)
                np.add.at(disp, uu, -push)
                np.add.at(cnt, uu, 1.0)
                np.add.at(disp, vv, +push)
                np.add.at(cnt, vv, 1.0)
                upd = cnt > 0.0
                co_t[upd] += disp[upd] / cnt[upd, None]
                # Enforce hard <= 10.0 mm per-vertex displacement cap
                tot_d = co_t - co_orig
                tot_n = np.linalg.norm(tot_d, axis=1, keepdims=True)
                over = tot_n[:, 0] > max_disp_m
                if np.any(over):
                    co_t[over] = co_orig[over] + tot_d[over] * (max_disp_m / np.maximum(tot_n[over], 1e-8))

            final_disp = np.linalg.norm(co_t - co_orig, axis=1)
            relaxed_crease_verts = int(np.sum(final_disp > 1e-6))
            max_crease_relax_mm = float(final_disp.max()) * 1000.0 if len(final_disp) > 0 else 0.0
            if relaxed_crease_verts > 0:
                mesh.data.vertices.foreach_set("co", co_t.astype(np.float32).ravel())
                mesh.data.update()
                print(
                    f"  [T-POSE CREASE RELAX] Unfolded {relaxed_crease_verts} shoulder-crease vertices "
                    f"(max_disp={max_crease_relax_mm:.2f} mm <= 10.0 mm)"
                )

        bpy.ops.object.select_all(action="DESELECT")
        arm.select_set(True)
        bpy.context.view_layer.objects.active = arm
        bpy.ops.object.mode_set(mode="POSE")
        bpy.ops.pose.armature_apply(selected=False)
        bpy.ops.object.mode_set(mode="OBJECT")

        nm = mesh.modifiers.new(name="Armature", type="ARMATURE")
        nm.object = arm
        bpy.context.view_layer.update()

    # Keep Armature.location == (0, 0, 0)! Nudge only mesh vertices if sub-5mm Z drift occurred.
    arm.location = (0.0, 0.0, 0.0)
    V_post = get_world_coords_np(mesh)
    zmin_post = float(V_post[:, 2].min())
    if abs(zmin_post) > 0.0002:
        if abs(zmin_post) <= 0.005:
            _ground_mesh_zmin_exact(mesh)
        else:
            print(f"  [WARN POST-BAKE ZMIN] zmin_post={zmin_post:+.4f}m (clamped mesh only, Armature.location kept 0)")
            _ground_mesh_zmin_exact(mesh)
    bpy.context.view_layer.update()

    def _b_ang(n: str) -> float:
        b = arm.data.bones.get(n)
        d = ((arm.matrix_world @ b.tail_local) - (arm.matrix_world @ b.head_local)).normalized()
        return math.degrees(math.atan2(d.z, abs(d.x)))

    la = _b_ang("mixamorig:LeftArm")
    lfa = _b_ang("mixamorig:LeftForeArm")
    ra = _b_ang("mixamorig:RightArm")
    rfa = _b_ang("mixamorig:RightForeArm")

    V_chk = get_world_coords_np(mesh)
    hanging_arm_verts = int(np.sum((np.abs(V_chk[:, 0]) > 0.34) & (V_chk[:, 2] < 1.12)))
    bake_info = {
        "skipped": skip_bake,
        "LA_deg": round(la, 2),
        "LFA_deg": round(lfa, 2),
        "RA_deg": round(ra, 2),
        "RFA_deg": round(rfa, 2),
        "armature_location": [round(float(c), 6) for c in arm.location],
        "zmin_post_m": round(float(V_chk[:, 2].min()), 6),
        "hanging_arm_verts_gt34cm_lt112cm": hanging_arm_verts,
        "relaxed_crease_verts": relaxed_crease_verts,
        "max_crease_relax_mm": round(max_crease_relax_mm, 3),
    }
    print(
        f"  [BAKED T-POSE] LA={la:+.1f}d LFA={lfa:+.1f}d RA={ra:+.1f}d RFA={rfa:+.1f}d "
        f"| armLoc={tuple(round(c, 4) for c in arm.location)} | hangingOutlierVerts={hanging_arm_verts}"
    )
    if abs(la - ra) > 2.0 or abs(lfa - rfa) > 2.0:
        raise RuntimeError(f"Asymmetric baked T-Pose angles: LA={la:.2f} RA={ra:.2f} LFA={lfa:.2f} RFA={rfa:.2f}")
    return bake_info


def reset_stale_human_description_in_meta(fbx_path: str) -> bool:
    """
    Reset stale `human:` / `skeleton:` entries in `Class_XX_*.fbx.meta` to `[]`
    while strictly preserving `guid`, `externalObjects` (`Mat_Class_*`), and line endings.
    """
    meta_path = fbx_path + ".meta"
    assert_not_excluded(out_meta=meta_path)
    if not os.path.exists(meta_path):
        return False

    with open(meta_path, "r", encoding="utf-8", newline="") as rf:
        text = rf.read()
    eol = "\r\n" if "\r\n" in text else "\n"

    m_guid_before = re.search(r"^guid:\s*([0-9a-fA-F]{32})", text, re.MULTILINE)
    m_ext_before = re.search(r"(  externalObjects:[\s\S]*?)(?=\r?\n  materials:)", text)

    text2 = re.sub(
        r"(  humanDescription:\r?\n    serializedVersion: \d+\r?\n    human:)\r?\n(?:    - [\s\S]*?)(?=\r?\n    skeleton:)",
        r"\1 []",
        text,
        count=1,
    )
    text3 = re.sub(
        r"(    skeleton:)\r?\n(?:    - [\s\S]*?)(?=\r?\n    armTwist:)",
        r"\1 []",
        text2,
        count=1,
    )
    if text3 == text:
        return False

    # Verify GUID and externalObjects preserved byte-for-byte
    m_guid_after = re.search(r"^guid:\s*([0-9a-fA-F]{32})", text3, re.MULTILINE)
    m_ext_after = re.search(r"(  externalObjects:[\s\S]*?)(?=\r?\n  materials:)", text3)
    if (m_guid_before and (not m_guid_after or m_guid_before.group(1) != m_guid_after.group(1))):
        raise RuntimeError(f"GUID mismatch while resetting {meta_path}")
    if (m_ext_before and (not m_ext_after or m_ext_before.group(1) != m_ext_after.group(1))):
        raise RuntimeError(f"externalObjects mismatch while resetting {meta_path}")

    tmp_fd, tmp_path = tempfile.mkstemp(dir=os.path.dirname(os.path.abspath(meta_path)), suffix=".meta.tmp")
    try:
        with os.fdopen(tmp_fd, "w", encoding="utf-8", newline="") as wf:
            wf.write(text3.replace("\r\n", "\n").replace("\n", eol))
        os.replace(tmp_path, meta_path)
    finally:
        if os.path.exists(tmp_path):
            os.remove(tmp_path)
    return True


# ---------------------------------------------------------------------------
# Full End-to-End Repair Runner
# ---------------------------------------------------------------------------


def repair_character(
    profile: Dict[str, Any],
    out_fbx: Optional[str] = None,
    out_blend: Optional[str] = None,
    render_out: Optional[str] = None,
    metrics_out: Optional[str] = None,
    skip_blend: bool = False,
    no_meta_reset: bool = False,
) -> Dict[str, Any]:
    """Run complete F1 + F2 + F3 character repair pipeline and export Unity Humanoid FBX."""
    model_stem = str(profile["model_stem"])
    class_id = str(profile.get("class_id", model_stem))

    final_fbx = resolve_repo_path(out_fbx or profile["out_fbx"])
    final_blend = None if skip_blend else resolve_repo_path(out_blend or profile.get("out_blend") or "")

    assert_not_excluded(model_stem, out_fbx=final_fbx, out_blend=final_blend, metrics_out=metrics_out, render_out=render_out)
    assert_not_excluded(class_id, out_fbx=final_fbx, out_blend=final_blend, metrics_out=metrics_out, render_out=render_out)

    print(f"\n========== REPAIRING {model_stem} ({class_id}) ==========")
    mesh, load_info = load_character_mesh(profile)
    arm, fit_info = import_and_fit_armature(mesh, profile)

    # Parent mesh to armature (creates ARMATURE modifier cleanly)
    bpy.ops.object.select_all(action="DESELECT")
    mesh.select_set(True)
    arm.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.parent_set(type="ARMATURE_NAME")

    skin_info = build_surgical_skinning(mesh, arm, profile)
    bake_info = bake_to_canonical_tpose(
        mesh,
        arm,
        canon_arm_w=fit_info["canon_arm_w"],
        skip_bake=bool(fit_info["skip_bake"]),
    )

    if final_blend:
        bpy.context.preferences.filepaths.save_version = 0
        os.makedirs(os.path.dirname(os.path.abspath(final_blend)), exist_ok=True)
        bpy.ops.wm.save_as_mainfile(filepath=final_blend)
        print(f"  [SAVED BLEND] {final_blend} ({os.path.getsize(final_blend) / 1024 / 1024:.2f} MB)")

    os.makedirs(os.path.dirname(os.path.abspath(final_fbx)), exist_ok=True)
    bpy.ops.export_scene.fbx(
        filepath=final_fbx,
        use_selection=False,
        apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_UNITS",
        bake_space_transform=False,
        object_types={"ARMATURE", "MESH"},
        use_mesh_modifiers=True,
        mesh_smooth_type="FACE",
        add_leaf_bones=False,
        bake_anim=False,
        path_mode="AUTO",
        embed_textures=False,
        axis_forward="-Z",
        axis_up="Y",
    )
    meta_reset = False
    if not no_meta_reset:
        meta_reset = reset_stale_human_description_in_meta(final_fbx)
    print(
        f"  [EXPORTED FBX] {final_fbx} ({os.path.getsize(final_fbx) / 1024 / 1024:.2f} MB, meta_reset={meta_reset})"
    )

    # Drop non-JSON Vector objects from fit_info before returning/writing metrics
    fit_info_clean = {k: v for k, v in fit_info.items() if k != "canon_arm_w"}
    report = {
        "model_stem": model_stem,
        "class_id": class_id,
        "out_fbx": final_fbx,
        "out_blend": final_blend,
        "meta_reset": meta_reset,
        "load": load_info,
        "fit": fit_info_clean,
        "skinning": skin_info,
        "bake": bake_info,
    }

    if metrics_out:
        os.makedirs(os.path.dirname(os.path.abspath(metrics_out)), exist_ok=True)
        with open(metrics_out, "w", encoding="utf-8") as wf:
            json.dump(report, wf, indent=2, ensure_ascii=False)
        print(f"  [METRICS] {metrics_out}")

    if render_out:
        from .diagnostics import render_six_view_sheet

        tex_dir = os.path.dirname(resolve_repo_path(profile.get("albedo", ""))) if profile.get("albedo") else None
        render_six_view_sheet(
            mesh,
            arm,
            out_png=render_out,
            textures_dir=tex_dir,
            class_stem=model_stem,
            mode="rest",
            samples=12,
            res=(400, 560),
        )

    return report


__all__ = [
    "smoothstep",
    "compute_feathered_alpha",
    "get_world_coords_np",
    "rotate_subtree_snapshot_rigid",
    "compute_leg_center_y_for_z",
    "load_character_mesh",
    "detect_side_hand_target",
    "import_and_fit_armature",
    "smooth_weight_cliffs",
    "build_surgical_skinning",
    "bake_to_canonical_tpose",
    "reset_stale_human_description_in_meta",
    "repair_character",
]
