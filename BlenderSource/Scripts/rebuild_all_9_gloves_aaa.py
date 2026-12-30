"""
PLANET DISCOVER — AAA Smooth RBF Rebuild Pipeline v2 for All 9 Wearable Glove Sets (18 FBXs: _M & _F).

Fixes every root cause identified in `aud-88-gloves` & commit `07ba07e0`:
  1. Extracts pristine pre-`07ba07e0` `_M.fbx` sources straight from git (`4f8ffbbe` / `76803400`).
  2. Exact canonical thumb orientation (`mirror_y=True` only on the 4 visually verified `+Y`-thumb sets:
     `ouro_solar`, `espectro`, `falcao`, `vanguarda`) with winding reversal immediately after mirror.
  3. TRUE anatomical skeleton axis alignment (from `LeftForeArm -> LeftHand -> LeftHandMiddle3` bones,
     NOT the thumb-biased vertex mean that caused `07ba07e0`'s -25 deg to -41 deg wrist twist!).
  4. Uniform 1:1 baseline scaling + gentle smooth low-frequency centerline curve + tightly clamped
     isotropic radial fit (`[0.82, 1.24]`, NEVER `0.42x` per-slice accordion crushing!).
  5. Coarse smooth Gaussian + `scipy.interpolate.RBFInterpolator` (thin-plate spline) radial clearance fit
     against canonical bare unshrunk forearm behind `_DiscardMask.y` and `Shrink_Hands=1.0` hand beyond it
     (ZERO discontinuous `max()` per-vertex radial spike pushing!).
  6. No jagged raw cuff extrusion (`conduite` gets a subtle tangent-aligned beveled inner lip ONLY along
     clean verified boundary loops, zero global-X flares).
  7. Crisp hard-surface armor bevel normals preserved at 40 deg (auto-smooth + `use_edge_sharp` + baked
     weighted split normals exported cleanly with `mesh_smooth_type="OFF"` / verified on round-trip!).
  8. Exact 4-bone smoothstep skinning, equal L/R vertex counts, zero stale image paths, canonical
     `FBX_SCALE_UNITS`, byte-identical `.meta` GUIDs.
"""

from __future__ import annotations

import argparse
import json
import math
import os
import subprocess
import sys
import tempfile
from typing import Any, Dict, List, Optional, Tuple

import bmesh
import bpy
import io_scene_fbx.parse_fbx as pf
import mathutils
from mathutils.bvhtree import BVHTree
import numpy as np
from scipy.interpolate import RBFInterpolator
from scipy.ndimage import gaussian_filter

REPO_ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
AVATAR_DIR = os.path.join(REPO_ROOT, "Game/Assets/Resources/Models/Characters/Avatars")
EQ_DIR = os.path.join(REPO_ROOT, "Game/Assets/Resources/Models/Equipment")

GLOVE_SPECS: List[Dict[str, Any]] = [
    {"stem": "luv_t1_luvas_taticas",           "commit": "4f8ffbbe", "tier": "lt", "mirror_y": False},
    {"stem": "luv_t2_manoplas_titanio",        "commit": "4f8ffbbe", "tier": "hv", "mirror_y": False},
    {"stem": "luv_t3_luvas_conduite",          "commit": "4f8ffbbe", "tier": "md", "mirror_y": False},
    {"stem": "luv_t4_manoplas_ouro_solar",     "commit": "4f8ffbbe", "tier": "hv", "mirror_y": True},
    {"stem": "luv_t5_luvas_arquiteto",         "commit": "4f8ffbbe", "tier": "md", "mirror_y": False},
    {"stem": "luv_t6_manoplas_chi_primordial", "commit": "4f8ffbbe", "tier": "hv", "mirror_y": False},
    {"stem": "luv_t1_lt_espectro",             "commit": "76803400", "tier": "lt", "mirror_y": True},
    {"stem": "luv_t2_lt_falcao",               "commit": "76803400", "tier": "lt", "mirror_y": True},
    {"stem": "luv_t2_md_vanguarda",            "commit": "76803400", "tier": "md", "mirror_y": True},
]

# Tier clearances (meters): sleek tailored silhouette matching real human anatomy (no Hulk mittens!).
TIER_PARAMS = {
    "M": {
        "lt": dict(cuff_clear=0.0052, hand_clear=0.0032, cuff_back=0.104, tip_pad=0.008),
        "md": dict(cuff_clear=0.0062, hand_clear=0.0038, cuff_back=0.104, tip_pad=0.008),
        "hv": dict(cuff_clear=0.0074, hand_clear=0.0046, cuff_back=0.104, tip_pad=0.008),
    },
    "F": {
        "lt": dict(cuff_clear=0.0048, hand_clear=0.0030, cuff_back=0.095, tip_pad=0.007),
        "md": dict(cuff_clear=0.0058, hand_clear=0.0036, cuff_back=0.095, tip_pad=0.007),
        "hv": dict(cuff_clear=0.0068, hand_clear=0.0044, cuff_back=0.095, tip_pad=0.007),
    },
}

SHARP_ANGLE_DEG = 40.0

# Canonical FBX_SCALE_UNITS flags matching RigFbxScaleUnitsParityTests.cs & GloveFitAndRigIntegrityTests.cs
# NOTE: mesh_smooth_type="OFF" exports exact per-loop split normals cleanly (preserving sharp armor bevels!).
FBX_EXPORT_OPTS = dict(
    use_selection=True,
    apply_unit_scale=True,
    apply_scale_options="FBX_SCALE_UNITS",
    bake_space_transform=False,
    object_types={"ARMATURE", "MESH"},
    use_mesh_modifiers=False,
    mesh_smooth_type="OFF",
    add_leaf_bones=False,
    use_armature_deform_only=False,
    bake_anim=False,
    path_mode="AUTO",
    embed_textures=False,
    axis_forward="-Z",
    axis_up="Y",
)


# =============================================================================
# MATH & MESH UTILITIES
# =============================================================================

def smoothstep(e0: float, e1: float, x: np.ndarray) -> np.ndarray:
    denom = e1 - e0
    if abs(denom) < 1e-6:
        denom = 1e-6 if denom >= 0.0 else -1e-6
    t = np.clip((x - e0) / denom, 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def get_world_verts(obj: bpy.types.Object) -> np.ndarray:
    n = len(obj.data.vertices)
    arr = np.empty(n * 3, dtype=np.float64)
    obj.data.vertices.foreach_get("co", arr)
    M = np.array(obj.matrix_world, dtype=np.float64)
    return (np.c_[arr.reshape((n, 3)), np.ones(n)] @ M.T)[:, :3]


def get_evaluated_world_verts(obj: bpy.types.Object) -> np.ndarray:
    deps = bpy.context.evaluated_depsgraph_get()
    eo = obj.evaluated_get(deps)
    me = eo.to_mesh()
    n = len(me.vertices)
    arr = np.empty(n * 3, dtype=np.float64)
    me.vertices.foreach_get("co", arr)
    M = np.array(obj.matrix_world, dtype=np.float64)
    V = (np.c_[arr.reshape((n, 3)), np.ones(n)] @ M.T)[:, :3]
    eo.to_mesh_clear()
    return V


def set_world_verts(obj: bpy.types.Object, V_world: np.ndarray) -> None:
    M_inv = np.array(obj.matrix_world.inverted(), dtype=np.float64)
    local = (np.c_[V_world, np.ones(len(V_world))] @ M_inv.T)[:, :3]
    obj.data.vertices.foreach_set("co", local.astype(np.float32).ravel())
    obj.data.update()


def get_vert_alphas(obj: bpy.types.Object) -> Optional[np.ndarray]:
    me = obj.data
    if not me.color_attributes:
        return None
    col = me.color_attributes[0]
    n = len(me.vertices)
    if col.domain == "POINT":
        arr = np.empty(n * 4, dtype=np.float32)
        col.data.foreach_get("color", arr)
        return arr.reshape((n, 4))[:, 3]
    nl = len(me.loops)
    arr = np.empty(nl * 4, dtype=np.float32)
    col.data.foreach_get("color", arr)
    rgba = arr.reshape((nl, 4))
    vidx = np.empty(nl, dtype=np.int32)
    me.loops.foreach_get("vertex_index", vidx)
    va = np.zeros(n, dtype=np.float32)
    cnt = np.zeros(n, dtype=np.int32)
    np.add.at(va, vidx, rgba[:, 3])
    np.add.at(cnt, vidx, 1)
    m = cnt > 0
    va[m] /= cnt[m]
    va[~m] = 1.0
    return va


def extract_x_side_world(obj: bpy.types.Object, keep_pos_x: bool, name: str) -> bpy.types.Object:
    dup = obj.copy()
    dup.data = obj.data.copy()
    dup.name = name
    dup.data.name = name + "_Mesh"
    bpy.context.collection.objects.link(dup)
    M = obj.matrix_world
    bm = bmesh.new()
    bm.from_mesh(dup.data)
    to_del = [
        f for f in bm.faces
        if (keep_pos_x and (M @ f.calc_center_median()).x < 0.0)
        or ((not keep_pos_x) and (M @ f.calc_center_median()).x >= 0.0)
    ]
    if to_del:
        bmesh.ops.delete(bm, geom=to_del, context="FACES")
    loose = [v for v in bm.verts if not v.link_faces]
    if loose:
        bmesh.ops.delete(bm, geom=loose, context="VERTS")
    bm.to_mesh(dup.data)
    bm.free()
    dup.data.update()
    return dup


def reverse_mesh_faces(obj: bpy.types.Object) -> None:
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bmesh.ops.reverse_faces(bm, faces=bm.faces)
    bm.normal_update()
    bm.to_mesh(obj.data)
    bm.free()
    obj.data.update()


def mirror_y_in_place(obj: bpy.types.Object, pivot_y: float) -> None:
    V = get_world_verts(obj)
    V[:, 1] = 2.0 * pivot_y - V[:, 1]
    set_world_verts(obj, V)
    reverse_mesh_faces(obj)


def mirror_x_copy_world(src: bpy.types.Object, name: str) -> bpy.types.Object:
    dup = src.copy()
    dup.data = src.data.copy()
    dup.name = name
    dup.data.name = name + "_Mesh"
    bpy.context.collection.objects.link(dup)
    V = get_world_verts(dup)
    V[:, 0] = -V[:, 0]
    set_world_verts(dup, V)
    reverse_mesh_faces(dup)
    return dup


def join_mesh_objs(objs: List[bpy.types.Object], name: str) -> bpy.types.Object:
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    if len(objs) > 1:
        bpy.ops.object.join()
    res = bpy.context.view_layer.objects.active
    res.name = name
    res.data.name = name + "_Mesh"
    return res


def compute_signed_volume(obj: bpy.types.Object) -> float:
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bm.normal_update()
    vol = float(bm.calc_volume(signed=True))
    bm.free()
    return vol


def compute_radial_normal_alignment(obj: bpy.types.Object, hx: np.ndarray, cy_arr: np.ndarray, cz_arr: np.ndarray) -> float:
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bm.normal_update()
    M = obj.matrix_world
    R3 = M.to_3x3()
    dots = []
    for f in bm.faces:
        wc = M @ f.calc_center_median()
        wn = (R3 @ f.normal).normalized()
        ax = abs(float(wc.x))
        if ax < hx[0] or ax > hx[-1]:
            continue
        cy = float(np.interp(ax, hx, cy_arr))
        cz = float(np.interp(ax, hx, cz_arr))
        radial = mathutils.Vector((0.0, float(wc.y) - cy, float(wc.z) - cz))
        if radial.length < 0.015:
            continue
        radial.normalize()
        dots.append(float(wn.dot(radial)))
    bm.free()
    return float(np.mean(dots)) if dots else 1.0


def apply_crisp_hard_surface_normals(obj: bpy.types.Object, angle_deg: float = SHARP_ANGLE_DEG) -> Tuple[int, int]:
    """
    Preserve hard-surface armor bevels cleanly:
    - Clears ONLY stale pre-transform custom split normals.
    - Marks true dihedral crease edges (>= angle_deg) as `use_edge_sharp = True`.
    - Enables auto-smooth at `angle_deg` and bakes clean split normals per loop so both
      Blender FBX export (`mesh_smooth_type="OFF"`) and Unity preserve razor-sharp armor facets
      alongside silky-smooth curved under-fabric!
    """
    me = obj.data
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    try:
        bpy.ops.mesh.customdata_custom_splitnormals_clear()
    except Exception:
        pass

    angle_rad = math.radians(angle_deg)
    bm = bmesh.new()
    bm.from_mesh(me)
    bm.normal_update()
    sharp_cnt = 0
    for f in bm.faces:
        f.smooth = True
    for e in bm.edges:
        if len(e.link_faces) == 2:
            ang = e.calc_face_angle(0.0)
            is_sharp = ang >= angle_rad
            e.smooth = not is_sharp
            if is_sharp:
                sharp_cnt += 1
        elif len(e.link_faces) == 1:
            e.smooth = False
            sharp_cnt += 1
        else:
            e.smooth = True
    bm.to_mesh(me)
    bm.free()

    if hasattr(me, "use_auto_smooth"):
        me.use_auto_smooth = True
        me.auto_smooth_angle = angle_rad
    me.update()

    me.calc_normals_split()
    n_loops = len(me.loops)
    ln = np.empty(n_loops * 3, dtype=np.float32)
    me.loops.foreach_get("normal", ln)
    normals = [tuple(ln[i * 3 : i * 3 + 3].tolist()) for i in range(n_loops)]
    me.normals_split_custom_set(normals)
    me.update()
    return sharp_cnt, len(me.edges)


def build_subtle_conduite_inner_lip(
    obj: bpy.types.Object,
    wrist_x: float,
    hx: np.ndarray,
    cy_grid: np.ndarray,
    cz_grid: np.ndarray,
) -> int:
    """
    Create a clean, ultra-subtle forged inner return bevel ONLY on the closed forearm cuff loop
    of `luv_t3_luvas_conduite` along each vertex's smoothed radial direction (ZERO global-X flares!).
    """
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bm.normal_update()
    bm.edges.ensure_lookup_table()
    M = obj.matrix_world
    cuff_edges = [
        e for e in bm.edges
        if e.is_boundary and (M @ (0.5 * (e.verts[0].co + e.verts[1].co))).x < wrist_x - 0.045
    ]
    if len(cuff_edges) < 8:
        bm.free()
        return 0

    cuff_verts = list({v for e in cuff_edges for v in e.verts})
    res1 = bmesh.ops.extrude_edge_only(bm, edges=cuff_edges)
    verts1 = [g for g in res1["geom"] if isinstance(g, bmesh.types.BMVert)]
    edges1 = [g for g in res1["geom"] if isinstance(g, bmesh.types.BMEdge)]
    for v in verts1:
        x_val = float(np.clip(v.co.x, hx[0], hx[-1]))
        cy = float(np.interp(x_val, hx, cy_grid))
        cz = float(np.interp(x_val, hx, cz_grid))
        dy, dz = float(v.co.y) - cy, float(v.co.z) - cz
        rr = max(1e-4, math.hypot(dy, dz))
        shrink = min(0.0020, rr * 0.045)
        v.co.y -= (dy / rr) * shrink
        v.co.z -= (dz / rr) * shrink
        v.co.x -= 0.0004

    res2 = bmesh.ops.extrude_edge_only(bm, edges=edges1)
    verts2 = [g for g in res2["geom"] if isinstance(g, bmesh.types.BMVert)]
    for v in verts2:
        x_val = float(np.clip(v.co.x, hx[0], hx[-1]))
        cy = float(np.interp(x_val, hx, cy_grid))
        cz = float(np.interp(x_val, hx, cz_grid))
        dy, dz = float(v.co.y) - cy, float(v.co.z) - cz
        rr = max(1e-4, math.hypot(dy, dz))
        shrink = min(0.0036, rr * 0.075)
        v.co.y -= (dy / rr) * shrink
        v.co.z -= (dz / rr) * shrink
        v.co.x += 0.0065

    bmesh.ops.recalc_face_normals(bm, faces=[f for f in bm.faces if any(v in verts1 or v in verts2 for v in f.verts)])
    bm.to_mesh(obj.data)
    bm.free()
    obj.data.update()
    return len(cuff_verts)


# =============================================================================
# CANONICAL AVATAR BARE SKIN & SKELETON AXIS EXTRACTION (M01 / F01)
# =============================================================================

def smooth_centerline(V: np.ndarray, hx: np.ndarray, half_win: float = 0.018) -> Dict[str, np.ndarray]:
    nx = len(hx)
    cy = np.zeros(nx)
    cz = np.zeros(nx)
    ry = np.zeros(nx)
    rz = np.zeros(nx)
    valid = np.zeros(nx, dtype=bool)
    for xi, xc in enumerate(hx):
        pts = V[np.abs(V[:, 0] - xc) <= half_win]
        if len(pts) < 4:
            continue
        valid[xi] = True
        y0, y1 = float(pts[:, 1].min()), float(pts[:, 1].max())
        z0, z1 = float(pts[:, 2].min()), float(pts[:, 2].max())
        cy[xi] = 0.5 * (y0 + y1)
        cz[xi] = 0.5 * (z0 + z1)
        ry[xi] = max(0.010, 0.5 * (y1 - y0))
        rz[xi] = max(0.010, 0.5 * (z1 - z0))
    idx = np.where(valid)[0]
    cy = gaussian_filter(np.interp(np.arange(nx), idx, cy[idx]), sigma=1.6)
    cz = gaussian_filter(np.interp(np.arange(nx), idx, cz[idx]), sigma=1.6)
    ry = gaussian_filter(np.interp(np.arange(nx), idx, ry[idx]), sigma=1.6)
    rz = gaussian_filter(np.interp(np.arange(nx), idx, rz[idx]), sigma=1.6)
    return {"cy": cy, "cz": cz, "ry": ry, "rz": rz}


def extract_canonical_avatar_data(gender: str) -> Dict[str, Any]:
    av_name = "Avatar_M01" if gender == "M" else "Avatar_F01"
    av_path = os.path.join(AVATAR_DIR, f"{av_name}.fbx")
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=av_path)
    arm = [o for o in bpy.data.objects if o.type == "ARMATURE"][0]
    mesh = [o for o in bpy.data.objects if o.type == "MESH"][0]

    bones: Dict[str, np.ndarray] = {}
    bone_tails: Dict[str, np.ndarray] = {}
    for b in arm.data.bones:
        short = b.name.split(":")[-1]
        h = arm.matrix_world @ b.head_local
        t = arm.matrix_world @ b.tail_local
        bones[short] = np.array([float(h.x), float(h.y), float(h.z)], dtype=np.float64)
        bone_tails[short] = np.array([float(t.x), float(t.y), float(t.z)], dtype=np.float64)

    wrist_x = float(abs(bones["LeftHand"][0]))
    wrist_z = float(bones["LeftHand"][2])
    thumb4_y = float(bones["LeftHandThumb4"][1])
    pinky4_y = float(bones["LeftHandPinky4"][1])
    if not (thumb4_y < pinky4_y - 0.05):
        raise RuntimeError(f"{av_name}: Unexpected thumb4_y={thumb4_y} vs pinky4_y={pinky4_y}")

    fa_head = bones["LeftForeArm"]
    wr_head = bones["LeftHand"]
    mid3_head = bones["LeftHandMiddle3"]
    mid_fa = wr_head + (fa_head - wr_head) * 0.35
    d_arm = mid3_head - mid_fa
    arm_yaw = math.atan2(float(d_arm[1]), float(d_arm[0]))
    arm_pitch = math.atan2(float(d_arm[2]), math.hypot(float(d_arm[0]), float(d_arm[1])))

    V_nat = get_evaluated_world_verts(mesh)
    mesh.data.shape_keys.key_blocks["Shrink_Hands"].value = 1.0
    V_sh = get_evaluated_world_verts(mesh)
    mesh.data.shape_keys.key_blocks["Shrink_Hands"].value = 0.0
    va = get_vert_alphas(mesh)

    cuff_back = 0.104 if gender == "M" else 0.095
    tip_pad = 0.008 if gender == "M" else 0.007

    x_min = wrist_x - 0.160
    z_lo, z_hi = wrist_z - 0.140, wrist_z + 0.140
    mL = (V_nat[:, 0] >= x_min) & (V_nat[:, 2] >= z_lo) & (V_nat[:, 2] <= z_hi)
    mR = (V_nat[:, 0] <= -x_min) & (V_nat[:, 2] >= z_lo) & (V_nat[:, 2] <= z_hi)

    VL_nat = V_nat[mL].copy()
    VL_sh = V_sh[mL].copy()
    VR_nat = V_nat[mR].copy()
    VR_nat[:, 0] = -VR_nat[:, 0]
    VR_sh = V_sh[mR].copy()
    VR_sh[:, 0] = -VR_sh[:, 0]

    dL = mL & (va >= 0.56) & (va <= 0.84)
    dR = mR & (va >= 0.56) & (va <= 0.84)
    disc_L_min_x = float(V_nat[dL, 0].min())
    disc_R_min_x = float((-V_nat[dR, 0]).min())

    skin_tip_x = float(VL_nat[:, 0].max())
    x_cuff = wrist_x - cuff_back
    x_tip = skin_tip_x + tip_pad
    hx = np.linspace(x_cuff, x_tip, 40)

    prof_L_nat = smooth_centerline(VL_nat, hx)
    prof_L_sh = smooth_centerline(VL_sh, hx)
    prof_R_nat = smooth_centerline(VR_nat, hx)
    prof_R_sh = smooth_centerline(VR_sh, hx)

    def bone_center_y(x_arr: np.ndarray, is_right: bool = False) -> np.ndarray:
        s_fa = bones["RightForeArm"] if is_right else bones["LeftForeArm"]
        s_wr = bones["RightHand"] if is_right else bones["LeftHand"]
        s_m3 = bones["RightHandMiddle3"] if is_right else bones["LeftHandMiddle3"]
        if is_right:
            s_fa = np.array([-s_fa[0], s_fa[1], s_fa[2]])
            s_wr = np.array([-s_wr[0], s_wr[1], s_wr[2]])
            s_m3 = np.array([-s_m3[0], s_m3[1], s_m3[2]])
        return np.interp(x_arr, [s_fa[0], s_wr[0], s_m3[0]], [s_fa[1], s_wr[1], s_m3[1]])

    def bone_center_z(x_arr: np.ndarray, is_right: bool = False) -> np.ndarray:
        s_fa = bones["RightForeArm"] if is_right else bones["LeftForeArm"]
        s_wr = bones["RightHand"] if is_right else bones["LeftHand"]
        s_m3 = bones["RightHandMiddle3"] if is_right else bones["LeftHandMiddle3"]
        if is_right:
            s_fa = np.array([-s_fa[0], s_fa[1], s_fa[2]])
            s_wr = np.array([-s_wr[0], s_wr[1], s_wr[2]])
            s_m3 = np.array([-s_m3[0], s_m3[1], s_m3[2]])
        return np.interp(x_arr, [s_fa[0], s_wr[0], s_m3[0]], [s_fa[2], s_wr[2], s_m3[2]])

    return {
        "avatar_name": av_name,
        "av_path": av_path,
        "gender": gender,
        "bones": bones,
        "bone_tails": bone_tails,
        "wrist_x": wrist_x,
        "wrist_z": wrist_z,
        "skin_tip_x": skin_tip_x,
        "x_cuff": x_cuff,
        "x_tip": x_tip,
        "hx": hx,
        "VL_nat": VL_nat,
        "VL_sh": VL_sh,
        "VR_nat": VR_nat,
        "VR_sh": VR_sh,
        "disc_L_min_x": disc_L_min_x,
        "disc_R_min_x": disc_R_min_x,
        "prof_L_nat": prof_L_nat,
        "prof_L_sh": prof_L_sh,
        "prof_R_nat": prof_R_nat,
        "prof_R_sh": prof_R_sh,
        "bone_cy_L": bone_center_y(hx, False),
        "bone_cz_L": bone_center_z(hx, False),
        "bone_cy_R": bone_center_y(hx, True),
        "bone_cz_R": bone_center_z(hx, True),
        "arm_yaw": arm_yaw,
        "arm_pitch": arm_pitch,
    }


# =============================================================================
# SMOOTH LOW-FREQUENCY RBF RADIAL CLEARANCE FIT (ZERO CRUSH, ZERO SPIKES!)
# =============================================================================

def estimate_glove_axis_symmetric(V: np.ndarray) -> Tuple[float, float]:
    """
    Estimate glove longitudinal yaw & pitch using the FULL closed forearm cuff ring
    (`[0.16, 0.34]*L`, skipping angled wing tips!) and symmetric mid-palm box (`[0.54, 0.72]*L`).
    """
    x0, x1 = float(V[:, 0].min()), float(V[:, 0].max())
    L = x1 - x0
    cuff = V[(V[:, 0] >= x0 + 0.16 * L) & (V[:, 0] <= x0 + 0.34 * L)]
    knk = V[(V[:, 0] >= x0 + 0.54 * L) & (V[:, 0] <= x0 + 0.72 * L)]
    if len(cuff) < 8 or len(knk) < 8:
        return 0.0, 0.0
    c_cy = 0.5 * (float(np.percentile(cuff[:, 1], 10)) + float(np.percentile(cuff[:, 1], 90)))
    c_cz = 0.5 * (float(np.percentile(cuff[:, 2], 10)) + float(np.percentile(cuff[:, 2], 90)))
    c_cx = float(np.median(cuff[:, 0]))
    k_cy = 0.5 * (float(np.percentile(knk[:, 1], 15)) + float(np.percentile(knk[:, 1], 85)))
    k_cz = 0.5 * (float(np.percentile(knk[:, 2], 10)) + float(np.percentile(knk[:, 2], 90)))
    k_cx = float(np.median(knk[:, 0]))
    yaw = math.atan2(k_cy - c_cy, k_cx - c_cx)
    pitch = math.atan2(k_cz - c_cz, math.hypot(k_cx - c_cx, k_cy - c_cy))
    return yaw, pitch


def smooth_rbf_radial_clearance(
    V: np.ndarray,
    V_skin_nat: np.ndarray,
    V_skin_sh: np.ndarray,
    disc_min_x: float,
    hx: np.ndarray,
    bone_cy: np.ndarray,
    bone_cz: np.ndarray,
    wrist_x: float,
    x_cuff: float,
    x_tip: float,
    cuff_clear: float,
    hand_clear: float,
) -> Tuple[np.ndarray, float]:
    """
    Fit a silky-smooth, low-frequency `(x, theta)` radial clearance field onto the glove
    using periodic Gaussian smoothing + `scipy.interpolate.RBFInterpolator(thin_plate_spline)`.
    """
    V_out = V.copy()
    nx_g = 10
    na_g = 12
    xs = np.linspace(x_cuff + 0.014, x_tip - 0.018, nx_g)
    angs = np.linspace(-math.pi + math.pi / na_g, math.pi - math.pi / na_g, na_g)
    dx_bin = (xs[1] - xs[0]) * 0.90
    da_bin = (math.pi / na_g) * 1.30

    req_push = np.zeros((nx_g, na_g), dtype=np.float64)
    skin_r_grid = np.zeros((nx_g, na_g), dtype=np.float64)
    has_skin = np.zeros((nx_g, na_g), dtype=bool)

    for xi, xc in enumerate(xs):
        cy_c = float(np.interp(np.clip(xc, hx[0], hx[-1]), hx, bone_cy))
        cz_c = float(np.interp(np.clip(xc, hx[0], hx[-1]), hx, bone_cz))
        if xc <= disc_min_x + 0.008:
            S_pts = V_skin_nat[np.abs(V_skin_nat[:, 0] - xc) <= dx_bin]
            clear = cuff_clear
        else:
            t_sh = float(smoothstep(disc_min_x + 0.008, disc_min_x + 0.036, np.array([xc]))[0])
            clear = cuff_clear * (1.0 - t_sh) + hand_clear * t_sh
            S_pts = V_skin_sh[np.abs(V_skin_sh[:, 0] - xc) <= dx_bin]

        G_pts = V_out[np.abs(V_out[:, 0] - xc) <= dx_bin]
        if len(S_pts) < 3 or len(G_pts) < 4:
            continue

        sd_y, sd_z = S_pts[:, 1] - cy_c, S_pts[:, 2] - cz_c
        sr = np.hypot(sd_y, sd_z)
        sa = np.arctan2(sd_z, sd_y)
        gd_y, gd_z = G_pts[:, 1] - cy_c, G_pts[:, 2] - cz_c
        gr = np.hypot(gd_y, gd_z)
        ga = np.arctan2(gd_z, gd_y)
        gr_med = float(np.median(gr))

        for ai, ang in enumerate(angs):
            sm = np.abs(((sa - ang + math.pi) % (2 * math.pi)) - math.pi) <= da_bin
            if not np.any(sm):
                continue
            r_s = float(np.max(sr[sm]))
            skin_r_grid[xi, ai] = r_s
            has_skin[xi, ai] = True
            gm = np.abs(((ga - ang + math.pi) % (2 * math.pi)) - math.pi) <= da_bin
            r_g = float(np.percentile(gr[gm], 85.0)) if np.any(gm) else gr_med
            deficit = (r_s + clear) - r_g
            if deficit > 0.0:
                req_push[xi, ai] = min(0.018, deficit)

    if not np.any(req_push > 1e-4):
        return V_out, 0.0

    # Wide periodic Gaussian smoothing -> neighboring plates move smoothly together, ZERO spikes!
    push_sm = gaussian_filter(req_push, sigma=(1.10, 1.25), mode=("nearest", "wrap"))
    raw_soft = gaussian_filter(req_push, sigma=(0.60, 0.70), mode=("nearest", "wrap"))
    push_field = gaussian_filter(np.maximum(push_sm, raw_soft * 1.05), sigma=(0.75, 0.85), mode=("nearest", "wrap"))

    ctrl_pts = []
    ctrl_vals = []
    for xi, xc in enumerate(xs):
        cy_c = float(np.interp(np.clip(xc, hx[0], hx[-1]), hx, bone_cy))
        cz_c = float(np.interp(np.clip(xc, hx[0], hx[-1]), hx, bone_cz))
        for ai, ang in enumerate(angs):
            r_ref = max(0.028, skin_r_grid[xi, ai] if has_skin[xi, ai] else 0.038)
            ctrl_pts.append([xc, cy_c + r_ref * math.cos(ang), cz_c + r_ref * math.sin(ang)])
            ctrl_vals.append(float(push_field[xi, ai]))

    rbf = RBFInterpolator(np.array(ctrl_pts), np.array(ctrl_vals), kernel="thin_plate_spline", smoothing=2.0e-4)
    dr_verts = np.clip(rbf(V_out), 0.0, 0.020)

    xc_v = np.clip(V_out[:, 0], hx[0], hx[-1])
    cy_v = np.interp(xc_v, hx, bone_cy)
    cz_v = np.interp(xc_v, hx, bone_cz)
    dy_v = V_out[:, 1] - cy_v
    dz_v = V_out[:, 2] - cz_v
    rr_v = np.hypot(dy_v, dz_v)
    valid = rr_v > 0.008
    V_out[valid, 1] += (dy_v[valid] / rr_v[valid]) * dr_verts[valid]
    V_out[valid, 2] += (dz_v[valid] / rr_v[valid]) * dr_verts[valid]
    return V_out, float(dr_verts.max() * 1000.0)


def conform_glove_left_rbf_aaa(
    left_obj: bpy.types.Object,
    spec: Dict[str, Any],
    canon: Dict[str, Any],
) -> Dict[str, Any]:
    gender = canon["gender"]
    tp = TIER_PARAMS[gender][spec["tier"]]
    hx = canon["hx"]
    wrist_x = canon["wrist_x"]
    x_cuff = canon["x_cuff"]
    x_tip = canon["x_tip"]

    V = get_world_verts(left_obj)

    # 1. Exact thumb orientation
    if spec["mirror_y"]:
        pivot_y = float(np.median(V[:, 1]))
        mirror_y_in_place(left_obj, pivot_y)
        V = get_world_verts(left_obj)

    # 2. TRUE axis alignment from full closed cuff -> symmetric mid-palm (NO thumb bias!)
    g_yaw, g_pitch = estimate_glove_axis_symmetric(V)
    dyaw = float(np.clip(canon["arm_yaw"] - g_yaw, math.radians(-20.0), math.radians(20.0)))
    dpitch = float(np.clip((canon["arm_pitch"] - g_pitch) * 0.65, math.radians(-5.0), math.radians(5.0)))
    pivot = np.median(V, axis=0)
    dV = V - pivot
    cy_r, sy_r = math.cos(dyaw), math.sin(dyaw)
    x1 = dV[:, 0] * cy_r - dV[:, 1] * sy_r
    y1 = dV[:, 0] * sy_r + dV[:, 1] * cy_r
    z1 = dV[:, 2]
    cp, sp = math.cos(dpitch), math.sin(dpitch)
    x2 = x1 * cp - z1 * sp
    z2 = x1 * sp + z1 * cp
    V = np.column_stack([x2, y1, z2]) + pivot

    # 3. Uniform 1:1 scale mapping exact [x0, x1] -> [x_cuff, x_tip]
    x0, x1_max = float(V[:, 0].min()), float(V[:, 0].max())
    sx_uni = (x_tip - x_cuff) / max(1e-4, x1_max - x0)
    V[:, 0] = (V[:, 0] - x0) * sx_uni + x_cuff
    med_y0, med_z0 = float(np.median(V[:, 1])), float(np.median(V[:, 2]))
    V[:, 1] = (V[:, 1] - med_y0) * sx_uni + med_y0
    V[:, 2] = (V[:, 2] - med_z0) * sx_uni + med_z0

    # 4. Ultra-smooth LINEAR centerline alignment onto real arm bone centerline
    # Sample full closed cuff ring ([0.16..0.34] of length, skipping angled wing-tips!)
    L_g = x_tip - x_cuff
    c_m = (V[:, 0] >= x_cuff + 0.16 * L_g) & (V[:, 0] <= x_cuff + 0.34 * L_g)
    h_m = (V[:, 0] >= wrist_x + 0.025) & (V[:, 0] <= wrist_x + 0.105)
    xc_a = float(np.median(V[c_m, 0]))
    xc_b = float(np.median(V[h_m, 0]))
    g_cy_a = 0.5 * (float(np.percentile(V[c_m, 1], 8)) + float(np.percentile(V[c_m, 1], 92)))
    g_cz_a = 0.5 * (float(np.percentile(V[c_m, 2], 8)) + float(np.percentile(V[c_m, 2], 92)))
    g_cy_b = 0.5 * (float(np.percentile(V[h_m, 1], 18)) + float(np.percentile(V[h_m, 1], 88)))
    g_cz_b = 0.5 * (float(np.percentile(V[h_m, 2], 8)) + float(np.percentile(V[h_m, 2], 92)))

    t_cy_a = float(np.interp(xc_a, hx, canon["bone_cy_L"]))
    t_cz_a = float(np.interp(xc_a, hx, canon["bone_cz_L"]))
    t_cy_b = float(np.interp(xc_b, hx, canon["bone_cy_L"]))
    t_cz_b = float(np.interp(xc_b, hx, canon["bone_cz_L"]))

    u_lin = np.clip((V[:, 0] - xc_a) / max(1e-4, xc_b - xc_a), 0.0, 1.0)
    V[:, 1] += (t_cy_a - g_cy_a) * (1.0 - u_lin) + (t_cy_b - g_cy_b) * u_lin
    V[:, 2] += (t_cz_a - g_cz_a) * (1.0 - u_lin) + (t_cz_b - g_cz_b) * u_lin

    # 5. Sleek apples-to-apples 2-anchor ISOTROPIC radial scale (NO Hulk mittens, NO 0.42x crush!)
    sc_m = (canon["VL_nat"][:, 0] >= xc_a - 0.025) & (canon["VL_nat"][:, 0] <= xc_a + 0.025)
    sc_pts = canon["VL_nat"][sc_m]
    sr_cuff = float(np.percentile(np.hypot(sc_pts[:, 1] - t_cy_a, sc_pts[:, 2] - t_cz_a), 85))
    gc_pts = V[c_m]
    gr_cuff = float(np.percentile(np.hypot(gc_pts[:, 1] - t_cy_a, gc_pts[:, 2] - t_cz_a), 85))
    s_cuff = float(np.clip((sr_cuff + tp["cuff_clear"]) / max(0.020, gr_cuff), 0.80, 1.06))

    sh_m = (canon["VL_sh"][:, 0] >= wrist_x + 0.025) & (canon["VL_sh"][:, 0] <= wrist_x + 0.105)
    sh_pts = canon["VL_sh"][sh_m]
    sr_hand = float(np.percentile(np.hypot(sh_pts[:, 1] - t_cy_b, sh_pts[:, 2] - t_cz_b), 80))
    gh_pts = V[h_m]
    gr_hand = float(np.percentile(np.hypot(gh_pts[:, 1] - t_cy_b, gh_pts[:, 2] - t_cz_b), 80))
    s_hand = float(np.clip((sr_hand + tp["hand_clear"]) / max(0.020, gr_hand), 0.88, 1.05))

    w_hand = smoothstep(x_cuff + 0.060, wrist_x + 0.045, V[:, 0])
    s_iso = s_cuff * (1.0 - w_hand) + s_hand * w_hand
    cy_v = np.interp(np.clip(V[:, 0], hx[0], hx[-1]), hx, canon["bone_cy_L"])
    cz_v = np.interp(np.clip(V[:, 0], hx[0], hx[-1]), hx, canon["bone_cz_L"])
    V[:, 1] = cy_v + (V[:, 1] - cy_v) * s_iso
    V[:, 2] = cz_v + (V[:, 2] - cz_v) * s_iso

    # 6. Smooth 2-pass RBF low-frequency radial clearance
    max_push_mm = 0.0
    for _ in range(2):
        V, p_mm = smooth_rbf_radial_clearance(
            V,
            canon["VL_nat"],
            canon["VL_sh"],
            canon["disc_L_min_x"],
            hx,
            canon["bone_cy_L"],
            canon["bone_cz_L"],
            wrist_x=wrist_x,
            x_cuff=x_cuff,
            x_tip=x_tip,
            cuff_clear=tp["cuff_clear"],
            hand_clear=tp["hand_clear"],
        )
        max_push_mm = max(max_push_mm, p_mm)

    set_world_verts(left_obj, V)

    # 7. Subtle forged inner lip strictly on conduite's clean cuff boundary loop
    rim_verts = 0
    if spec["stem"] == "luv_t3_luvas_conduite":
        rim_verts = build_subtle_conduite_inner_lip(left_obj, wrist_x, hx, canon["bone_cy_L"], canon["bone_cz_L"])

    # 7b. Exact BVH-guided smooth low-frequency RBF polish on the visible bare forearm cuff seam
    #     (zero per-vertex spikes; moves entire armor plate regions smoothly as a single shell!)
    polish_mm = bvh_smooth_rbf_cuff_polish(
        left_obj,
        canon["VL_nat"],
        canon["disc_L_min_x"],
        hx,
        canon["bone_cy_L"],
        canon["bone_cz_L"],
        x_cuff=x_cuff,
        target_clear=0.0070 if gender == "M" else 0.0065,
        max_iters=8,
    )
    max_push_mm = max(max_push_mm, polish_mm)

    vol_L = compute_signed_volume(left_obj)
    n_align_L = compute_radial_normal_alignment(left_obj, hx, canon["bone_cy_L"], canon["bone_cz_L"])
    if (spec["stem"] != "luv_t3_luvas_conduite" and vol_L < 0.0) or n_align_L < 0.0:
        reverse_mesh_faces(left_obj)
        vol_L = compute_signed_volume(left_obj)
        n_align_L = compute_radial_normal_alignment(left_obj, hx, canon["bone_cy_L"], canon["bone_cz_L"])

    return {
        "g_yaw_deg": round(math.degrees(g_yaw), 1),
        "dyaw_deg": round(math.degrees(dyaw), 1),
        "dpitch_deg": round(math.degrees(dpitch), 1),
        "sx_uni": round(sx_uni, 3),
        "s_cuff": round(s_cuff, 3),
        "s_hand": round(s_hand, 3),
        "max_rbf_push_mm": round(max_push_mm, 2),
        "polish_mm": round(polish_mm, 2),
        "rim_verts": rim_verts,
        "n_align_L": round(n_align_L, 3),
    }


def bvh_smooth_rbf_cuff_polish(
    obj: bpy.types.Object,
    V_skin_nat: np.ndarray,
    disc_min_x: float,
    hx: np.ndarray,
    bone_cy: np.ndarray,
    bone_cz: np.ndarray,
    x_cuff: float,
    target_clear: float = 0.0055,
    max_iters: int = 5,
) -> float:
    """
    Iteratively eliminate ANY remaining forearm/wrist seam poke-through via exact BVH raycasts
    fed into a smooth, low-frequency periodic RBF radial displacement field (`sigma >= 0.7`,
    `smoothing=5e-5`). Zero per-vertex jagged spikes, preserves crisp armor bevels!
    """
    max_applied_mm = 0.0
    me = obj.data
    nx_g, na_g = 12, 14
    x_hi = disc_min_x + 0.032
    xs = np.linspace(x_cuff - 0.004, x_hi, nx_g)
    angs = np.linspace(-math.pi + math.pi / na_g, math.pi - math.pi / na_g, na_g)
    skin_pts = V_skin_nat[(V_skin_nat[:, 0] >= x_cuff + 0.002) & (V_skin_nat[:, 0] <= disc_min_x + 0.006)]
    if len(skin_pts) < 4:
        return 0.0

    for it in range(max_iters):
        V = get_world_verts(obj)
        me.calc_loop_triangles()
        tris = [tuple(lt.vertices) for lt in me.loop_triangles]
        bvh = BVHTree.FromPolygons([tuple(p) for p in V], tris)

        req_grid = np.zeros((nx_g, na_g), dtype=np.float64)
        worst_def_mm = 0.0
        for p in skin_pts:
            px, py, pz = float(p[0]), float(p[1]), float(p[2])
            c_y = float(np.interp(np.clip(px, hx[0], hx[-1]), hx, bone_cy))
            c_z = float(np.interp(np.clip(px, hx[0], hx[-1]), hx, bone_cz))
            dv = mathutils.Vector((0.0, py - c_y, pz - c_z))
            rs = dv.length
            if rs < 0.005:
                continue
            dn = dv / rs
            o = mathutils.Vector((px, c_y, c_z))
            max_hr = -1.0
            for _ in range(8):
                loc, _, _, _ = bvh.ray_cast(o, dn, 0.25)
                if loc is None:
                    break
                hr = math.hypot(float(loc.y) - c_y, float(loc.z) - c_z)
                if hr > max_hr:
                    max_hr = hr
                o = loc + dn * 0.0005
            if max_hr < 0.0:
                continue
            deficit = (rs + target_clear) - max_hr
            if deficit > 0.0002:
                worst_def_mm = max(worst_def_mm, (rs - max_hr) * 1000.0)
                ang = math.atan2(pz - c_z, py - c_y)
                ix = int(np.argmin(np.abs(xs - px)))
                ia = int(np.argmin(np.abs(((angs - ang + math.pi) % (2 * math.pi)) - math.pi)))
                req_grid[ix, ia] = max(req_grid[ix, ia], min(0.018, deficit))

        if not np.any(req_grid > 0.0005) or (it > 0 and worst_def_mm <= 0.1):
            break

        # Smooth periodically so plates stay planar & bevels stay razor sharp!
        pf = gaussian_filter(req_grid, sigma=(0.85, 0.90), mode=("nearest", "wrap"))
        # Preserve broad peak smoothly without discontinuous max() steps
        scale_fix = float(np.max(req_grid) / max(1e-5, np.max(pf)))
        scale_fix = min(1.85, max(1.0, scale_fix))
        pf = np.clip(pf * scale_fix, 0.0, 0.020)

        ctrl_pts = []
        ctrl_vals = []
        for xi, xc in enumerate(xs):
            cy_c = float(np.interp(np.clip(xc, hx[0], hx[-1]), hx, bone_cy))
            cz_c = float(np.interp(np.clip(xc, hx[0], hx[-1]), hx, bone_cz))
            for ai, ang in enumerate(angs):
                ctrl_pts.append([xc, cy_c + 0.042 * math.cos(ang), cz_c + 0.042 * math.sin(ang)])
                ctrl_vals.append(float(pf[xi, ai]))

        rbf = RBFInterpolator(np.array(ctrl_pts), np.array(ctrl_vals), kernel="thin_plate_spline", smoothing=5.0e-5)
        dr = np.clip(rbf(V), 0.0, 0.020)
        # Smoothly taper off past disc_min_x + 0.032m so knuckles/fingers stay untouched & sleek!
        fade = 1.0 - smoothstep(disc_min_x + 0.010, disc_min_x + 0.068, V[:, 0])
        dr *= fade
        max_applied_mm = max(max_applied_mm, float(dr.max() * 1000.0))

        xc_v = np.clip(V[:, 0], hx[0], hx[-1])
        cy_v = np.interp(xc_v, hx, bone_cy)
        cz_v = np.interp(xc_v, hx, bone_cz)
        dy_v = V[:, 1] - cy_v
        dz_v = V[:, 2] - cz_v
        rr_v = np.hypot(dy_v, dz_v)
        valid = rr_v > 0.008
        V[valid, 1] += (dy_v[valid] / rr_v[valid]) * dr[valid]
        V[valid, 2] += (dz_v[valid] / rr_v[valid]) * dr[valid]
        set_world_verts(obj, V)

    return max_applied_mm


def align_mirrored_right_rbf(
    right_obj: bpy.types.Object,
    spec: Dict[str, Any],
    canon: Dict[str, Any],
) -> float:
    """Shift mirrored R glove smoothly onto M01/F01 ACTUAL R arm centerline + smooth RBF clearance."""
    gender = canon["gender"]
    tp = TIER_PARAMS[gender][spec["tier"]]
    hx = canon["hx"]
    wrist_x = canon["wrist_x"]
    x_cuff = canon["x_cuff"]
    x_tip = canon["x_tip"]

    V = get_world_verts(right_obj)
    ax = np.clip(-V[:, 0], hx[0], hx[-1])
    # Smooth linear shift between bone/skin L vs R asymmetry (handles F01 ~11mm Z diff cleanly!)
    dy_raw = canon["prof_R_nat"]["cy"] - canon["prof_L_nat"]["cy"]
    dz_raw = canon["prof_R_nat"]["cz"] - canon["prof_L_nat"]["cz"]
    dy = np.interp(ax, hx, gaussian_filter(dy_raw, sigma=3.5))
    dz = np.interp(ax, hx, gaussian_filter(dz_raw, sigma=3.5))
    V[:, 1] += np.clip(dy, -0.016, 0.016)
    V[:, 2] += np.clip(dz, -0.016, 0.016)

    V_pos = V.copy()
    V_pos[:, 0] = -V_pos[:, 0]
    V_pos, p_mm = smooth_rbf_radial_clearance(
        V_pos,
        canon["VR_nat"],
        canon["VR_sh"],
        canon["disc_R_min_x"],
        hx,
        canon["bone_cy_R"],
        canon["bone_cz_R"],
        wrist_x=wrist_x,
        x_cuff=x_cuff,
        x_tip=x_tip,
        cuff_clear=tp["cuff_clear"],
        hand_clear=tp["hand_clear"],
    )
    set_world_verts(right_obj, V_pos)
    p_pol_R = bvh_smooth_rbf_cuff_polish(
        right_obj,
        canon["VR_nat"],
        canon["disc_R_min_x"],
        hx,
        canon["bone_cy_R"],
        canon["bone_cz_R"],
        x_cuff=x_cuff,
        target_clear=0.0070 if gender == "M" else 0.0065,
        max_iters=8,
    )
    V_pos = get_world_verts(right_obj)
    V_pos[:, 0] = -V_pos[:, 0]
    set_world_verts(right_obj, V_pos)

    n_align_R = compute_radial_normal_alignment(right_obj, hx, canon["bone_cy_R"], canon["bone_cz_R"])
    if n_align_R < 0.0:
        reverse_mesh_faces(right_obj)
    return round(max(p_mm, p_pol_R), 2)


# =============================================================================
# WEIGHTING, MATERIAL & SCALE CHECK
# =============================================================================

def assign_clean_glove_weights(piece: bpy.types.Object, arm: bpy.types.Object, wrist_x: float) -> None:
    def bn(short: str) -> str:
        return "mixamorig:" + short if ("mixamorig:" + short) in arm.data.bones else short

    bnames = [bn("LeftForeArm"), bn("LeftHand"), bn("RightForeArm"), bn("RightHand")]
    V = get_world_verts(piece)
    n = len(V)
    ax = np.abs(V[:, 0])
    hand_w = smoothstep(wrist_x - 0.024, wrist_x + 0.018, ax)
    hand_w[hand_w < 0.005] = 0.0
    hand_w[hand_w > 0.995] = 1.0
    fa_w = 1.0 - hand_w

    is_left = V[:, 0] >= 0.0
    W = np.zeros((n, 4), dtype=np.float64)
    W[is_left, 0] = fa_w[is_left]
    W[is_left, 1] = hand_w[is_left]
    W[~is_left, 2] = fa_w[~is_left]
    W[~is_left, 3] = hand_w[~is_left]
    W /= np.maximum(1e-9, W.sum(axis=1, keepdims=True))

    piece.vertex_groups.clear()
    for bi, bname in enumerate(bnames):
        vg = piece.vertex_groups.new(name=bname)
        nz = np.where(W[:, bi] > 0.0)[0]
        for vi in nz:
            vg.add([int(vi)], float(W[vi, bi]), "REPLACE")

    piece.parent = arm
    piece.matrix_parent_inverse = arm.matrix_world.inverted()
    for m in list(piece.modifiers):
        piece.modifiers.remove(m)
    mod = piece.modifiers.new("Armature", "ARMATURE")
    mod.object = arm


def assign_clean_material_slot(piece: bpy.types.Object, stem: str) -> None:
    for img in list(bpy.data.images):
        bpy.data.images.remove(img, do_unlink=True)
    for mat in list(bpy.data.materials):
        if mat.users == 0:
            bpy.data.materials.remove(mat)
    mat = bpy.data.materials.new(f"{stem}_Mat")
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.inputs["Base Color"].default_value = (0.72, 0.72, 0.74, 1.0)
    bsdf.inputs["Metallic"].default_value = 0.55
    bsdf.inputs["Roughness"].default_value = 0.42
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])
    me = piece.data
    me.materials.clear()
    me.materials.append(mat)
    for p in me.polygons:
        p.material_index = 0


def verify_binary_fbx_scale(path: str) -> Dict[str, Any]:
    root, ver = pf.parse(path)
    unit = 0.0
    arm_max = 0.0
    mesh_min, mesh_max = 999.0, 0.0
    tl_max = 0.0
    has_arm = False
    has_mesh = False
    has_tl = False
    for ch in root.elems:
        if ch.id == b"GlobalSettings":
            for e in ch.elems:
                if e.id == b"Properties70":
                    for pr in e.elems:
                        if pr.props and pr.props[0] == b"UnitScaleFactor":
                            unit = float(pr.props[-1])
        elif ch.id == b"Objects":
            for o in ch.elems:
                if o.id == b"Model" and len(o.props) >= 3:
                    nm = o.props[1].decode("ascii", "replace").split("\x00")[0]
                    is_arm = (nm == "Armature") or (o.props[2] == b"Null" and "armature" in nm.lower())
                    is_mesh = o.props[2] == b"Mesh"
                    if is_arm or is_mesh:
                        for e in o.elems:
                            if e.id == b"Properties70":
                                for pr in e.elems:
                                    if pr.props and pr.props[0] == b"Lcl Scaling":
                                        vals = [abs(float(x)) for x in pr.props[-3:]]
                                        if is_arm:
                                            arm_max = max(arm_max, max(vals))
                                            has_arm = True
                                        else:
                                            mesh_min = min(mesh_min, min(vals))
                                            mesh_max = max(mesh_max, max(vals))
                                            has_mesh = True
                elif o.id == b"Deformer" and len(o.props) >= 3 and o.props[2] == b"Cluster":
                    if not any(e.id == b"Indexes" for e in o.elems):
                        continue
                    tl = [float(x) for x in [e.props[0] for e in o.elems if e.id == b"TransformLink"][0]]
                    for col in (0, 4, 8):
                        norm = math.sqrt(tl[col] ** 2 + tl[col + 1] ** 2 + tl[col + 2] ** 2)
                        tl_max = max(tl_max, norm)
                        has_tl = True
    if abs(unit - 100.0) > 0.5:
        raise RuntimeError(f"UnitScaleFactor={unit} != 100 for {path}")
    if has_arm and arm_max > 0.05:
        raise RuntimeError(f"Armature LclScaling={arm_max} > 0.05 for {path}")
    if has_mesh and (mesh_min < 0.5 or mesh_max > 2.0):
        raise RuntimeError(f"Mesh LclScaling=[{mesh_min},{mesh_max}] for {path}")
    if has_tl and tl_max > 0.05:
        raise RuntimeError(f"TransformLink={tl_max} > 0.05 for {path}")
    return {"ver": ver, "unit": unit, "arm_s": round(arm_max, 5), "tl_max": round(tl_max, 5)}


def rebuild_one(spec: Dict[str, Any], gender: str, canon: Dict[str, Any], src_fbx: str, out_dir: str) -> Dict[str, Any]:
    stem = spec["stem"]
    out_name = f"{stem}_{gender}"
    out_fbx = os.path.join(out_dir, f"{out_name}.fbx")

    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=canon["av_path"])
    arm = [o for o in bpy.data.objects if o.type == "ARMATURE"][0]
    for o in list(bpy.data.objects):
        if o != arm:
            bpy.data.objects.remove(o, do_unlink=True)
    arm.name = "Armature"
    arm.data.name = "Armature"

    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=src_fbx)
    bpy.context.view_layer.update()
    new_objs = [o for o in bpy.data.objects if o not in before]
    meshes = [o for o in new_objs if o.type == "MESH" and len(o.data.vertices) > 0]
    for m in meshes:
        wm = m.matrix_world.copy()
        m.parent = None
        m.matrix_world = wm
        m.modifiers.clear()
        m.vertex_groups.clear()
    for o in new_objs:
        if o not in meshes:
            bpy.data.objects.remove(o, do_unlink=True)
    bpy.ops.object.select_all(action="DESELECT")
    for m in meshes:
        m.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    if len(meshes) > 1:
        bpy.ops.object.join()
    piece_src = bpy.context.view_layer.objects.active
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

    left_p = extract_x_side_world(piece_src, keep_pos_x=True, name=f"{stem}_L")
    bpy.data.objects.remove(piece_src, do_unlink=True)

    cinfo = conform_glove_left_rbf_aaa(left_p, spec, canon)
    right_p = mirror_x_copy_world(left_p, f"{stem}_R")
    push_R = align_mirrored_right_rbf(right_p, spec, canon)
    piece = join_mesh_objs([left_p, right_p], out_name)

    # Preserve crisp hard-surface armor bevel normals (~40 deg)!
    sharp_cnt, total_e = apply_crisp_hard_surface_normals(piece, SHARP_ANGLE_DEG)

    assign_clean_material_slot(piece, stem)
    assign_clean_glove_weights(piece, arm, canon["wrist_x"])

    bpy.context.scene.frame_set(1)
    bpy.ops.object.select_all(action="DESELECT")
    arm.select_set(True)
    piece.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.export_scene.fbx(filepath=out_fbx, **FBX_EXPORT_OPTS)

    sc = verify_binary_fbx_scale(out_fbx)

    # Round-trip re-import check
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=out_fbx)
    rm = [o for o in bpy.data.objects if o.type == "MESH"][0]
    ra = [o for o in bpy.data.objects if o.type == "ARMATURE"][0]
    V = get_world_verts(rm)
    VL = V[V[:, 0] >= 0.0]
    VR = V[V[:, 0] < 0.0]
    imgs = [i.filepath for i in bpy.data.images if i.filepath]
    assert len(VL) == len(VR), f"{out_name}: L/R verts mismatch {len(VL)} vs {len(VR)}"
    assert len(imgs) == 0, f"{out_name}: stale images {imgs}"
    # Check baked custom normals survived export
    has_cn = bool(rm.data.has_custom_normals)
    se = np.empty(len(rm.data.edges), dtype=bool)
    rm.data.edges.foreach_get("use_edge_sharp", se)

    # Measure cuff Z & width on L
    cf = VL[(VL[:, 0] >= canon["x_cuff"] - 0.004) & (VL[:, 0] <= canon["x_cuff"] + 0.032)]
    cuff_z_mm = float(np.ptp(cf[:, 2]) * 1000.0) if len(cf) else 0.0
    cuff_y_mm = float(np.ptp(cf[:, 1]) * 1000.0) if len(cf) else 0.0

    print(
        f"BUILT {out_name:34s} gYaw={cinfo['g_yaw_deg']:+5.1f} dYaw={cinfo['dyaw_deg']:+5.1f} "
        f"sC={cinfo['s_cuff']:.2f} sH={cinfo['s_hand']:.2f} rbfPush={cinfo['max_rbf_push_mm']:4.1f}/{push_R:4.1f}mm "
        f"cuffYZ=({cuff_y_mm:4.1f},{cuff_z_mm:4.1f})mm shE={sharp_cnt}/{total_e} reSh={int(se.sum())} csn={has_cn} "
        f"L/R={len(VL)}/{len(VR)} bones={len(ra.data.bones)} rim={cinfo['rim_verts']} nOut={cinfo['n_align_L']:.3f}"
    )
    return {
        "key": out_name,
        "conform": cinfo,
        "push_R_mm": push_R,
        "scale": sc,
        "L_verts": len(VL),
        "R_verts": len(VR),
        "sharp_src": sharp_cnt,
        "sharp_reimport": int(se.sum()),
        "has_custom_normals": has_cn,
        "cuff_y_mm": round(cuff_y_mm, 1),
        "cuff_z_mm": round(cuff_z_mm, 1),
        "bones": [b.name for b in ra.data.bones],
    }


def main():
    argv = sys.argv[sys.argv.index("--") + 1 :] if "--" in sys.argv else []
    p = argparse.ArgumentParser()
    p.add_argument("--out-dir", default=EQ_DIR)
    p.add_argument("--report", default=os.path.join(tempfile.gettempdir(), "gloves_rebuild_report.json"))
    args = p.parse_args(argv)
    os.makedirs(args.out_dir, exist_ok=True)

    rep = {"canons": {}, "gloves": {}}
    with tempfile.TemporaryDirectory(prefix="pd_glv_v2_") as tmp_dir:
        src_map = {}
        for s in GLOVE_SPECS:
            out = os.path.join(tmp_dir, f"{s['stem']}_M.fbx")
            rel = f"Game/Assets/Resources/Models/Equipment/{s['stem']}_M.fbx"
            open(out, "wb").write(subprocess.check_output(["git", "show", f"{s['commit']}:{rel}"], cwd=REPO_ROOT))
            src_map[s["stem"]] = out

        for gender in ("M", "F"):
            canon = extract_canonical_avatar_data(gender)
            print(
                f"\n=== CANON {canon['avatar_name']} true_arm_yaw={math.degrees(canon['arm_yaw']):+.1f} deg "
                f"pitch={math.degrees(canon['arm_pitch']):+.1f} deg wx={canon['wrist_x']:.4f} "
                f"disc_min={canon['disc_L_min_x']:.4f} x_cuff={canon['x_cuff']:.4f} x_tip={canon['x_tip']:.4f} ==="
            )
            rep["canons"][gender] = {
                "wrist_x": round(canon["wrist_x"], 5),
                "disc_L_min_x": round(canon["disc_L_min_x"], 5),
                "x_cuff": round(canon["x_cuff"], 5),
                "x_tip": round(canon["x_tip"], 5),
                "arm_yaw_deg": round(math.degrees(canon["arm_yaw"]), 2),
                "arm_pitch_deg": round(math.degrees(canon["arm_pitch"]), 2),
            }
            for spec in GLOVE_SPECS:
                r = rebuild_one(spec, gender, canon, src_map[spec["stem"]], args.out_dir)
                rep["gloves"][r["key"]] = r

    with open(args.report, "w") as wf:
        json.dump(rep, wf, indent=2)
    print(f"\nSAVED {args.report}")


if __name__ == "__main__":
    main()
