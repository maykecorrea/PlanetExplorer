"""
PLANET DISCOVER — AAA Rebuild Pipeline for All 9 Wearable Glove Sets (18 FBXs: _M & _F).

Rebuilds ONLY `Game/Assets/Resources/Models/Equipment/luv_*_{M,F}.fbx` from pristine git sources
(`4f8ffbbe` for the 6 legacy sets, `76803400` for the 3 newer T1/T2 sets), leaving base display
`luv_*.fbx`, `Weapons/wpn_t4_luva_lendaria.fbx`, all Avatar FBXs, and ALL `.fbx.meta` GUIDs
100% untouched.

Root causes fixed (see audit #2061, #2065, #2066, #2073, #2074):
  1. Zero refit-on-refit drift: extracts pristine `_M.fbx` sources straight from git (`4f8ffbbe` / `76803400`).
  2. Strips broken doubly/triply nested embedded image paths (clean `{stem}_Mat` Principled BSDF slot;
     runtime `EquipmentPbrMaterialBinder.cs` binds `Textures/Equipment/{stem}_{albedo,emissive,normal}.png`).
  3. Exact canonical thumb orientation verified against `Avatar_M01`/`F01` `mixamorig:LeftHandThumb4` (-Y):
     mirrors local Y (and reverses face winding!) ONLY on the 4 `+Y`-thumb sets
     (`luv_t4_manoplas_ouro_solar`, `luv_t1_lt_espectro`, `luv_t2_lt_falcao`, `luv_t2_md_vanguarda`).
  4. Canonical bare-skin target anatomy (`Avatar_M01.fbx` for `_M`, `Avatar_F01.fbx` for `_F`),
     NOT the misaligned 7-body union envelope!
  5. Rigid XY yaw (+ gentle damped XZ pitch) alignment BEFORE slice wrapping so rotated sculpts
     (notably `luv_t3_luvas_conduite` at +18° vs M01's -20° arm) align cleanly without shearing!
  6. True snug elliptical per-slice wrapping (NO `np.maximum` cap-override bug! NO bucket funnels!
     NO +4.4cm fingertip overhang! NO `center_xy=(0,0)` anti-poke bug!).
     - Cuff wraps tightly onto unshrunk bare forearm behind `Shrink_Hands` / `_DiscardMask.y` seam.
     - Palm & fingers follow real bare-hand aspect ratio and `Shrink_Hands=1.0` coverage snugly.
     - `luv_t3_luvas_conduite` open cuff receives a clean 2-step forged beveled inner return rim
       (only along the forearm opening, without corrupting non-cuff topology).
  7. Clean analytical 4-bone smoothstep skinning (ZERO bleed into cuff or fingertips!):
     - `|x| <= wrist_x - 0.024m`: 100% ForeArm, 0% Hand
     - `wrist_x - 0.024m < |x| < wrist_x + 0.018m`: smoothstep `t*t*(3-2*t)`
     - `|x| >= wrist_x + 0.018m`: 100% Hand, 0% ForeArm
     - `spatial_r=0.0`, maxInf<=2, exact sum 1.000, zero unweighted, zero L/R cross-bleed.
  8. Mirror L -> R cleanly with `reverse_faces`, then re-center onto ACTUAL R bare skin centerline
     (handling F01's ~11mm L/R Z asymmetry!) + radial cuff anti-poke against R `Shrink_Hands=1.0` skin.
  9. Exact canonical `FBX_SCALE_UNITS` export matching `RigFbxScaleUnitsParityTests.cs:243-292`.
 10. Built-in loud automated verification: binary FBX scale check, Blender re-import geometry/weight/
     orientation/cuff-clearance verification on ALL 18 FBXs, plus full 14-avatar relative metrics dump.

Usage:
  blender --background --python-exit-code 1 --python BlenderSource/Scripts/rebuild_all_9_gloves_aaa.py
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
import numpy as np
from mathutils.kdtree import KDTree

REPO_ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
AVATAR_DIR = os.path.join(REPO_ROOT, "Game/Assets/Resources/Models/Characters/Avatars")
EQ_DIR = os.path.join(REPO_ROOT, "Game/Assets/Resources/Models/Equipment")

DEFAULT_SCRATCH_DIR = (
    "/home/antigravity/.gemini/jetski/brain/v1/default/"
    "jetski_remote_agents_3p_devbox/983b108c-e908-451b-a069-fa2ba65ec636/scratch"
)

# Visually verified via dorsal (+Z) AND palm (-Z) Cycles renders (src_9_gloves_orient.png & src_palm_check.png)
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

# Canonical export flags from Game/BlenderSource/Scripts/normalize_rig_fbx_scale_units_aaa.py:38-50
FBX_EXPORT_OPTS = dict(
    use_selection=True,
    apply_unit_scale=True,
    apply_scale_options="FBX_SCALE_UNITS",
    bake_space_transform=False,
    object_types={"ARMATURE", "MESH"},
    use_mesh_modifiers=False,
    mesh_smooth_type="FACE",
    add_leaf_bones=False,
    use_armature_deform_only=False,
    bake_anim=False,
    path_mode="AUTO",
    embed_textures=False,
    axis_forward="-Z",
    axis_up="Y",
)

# Per-tier AAA sculptural clearances (meters) — snug, sleek, zero bucket funnels, zero clown paddles
TIER_PARAMS = {
    "M": {
        "lt": dict(collar_c=0.0100, mid_c=0.0125, wrist_c=0.0105, palm_c=0.0055, min_poke=0.0083,
                   max_palm_ry=0.060, max_palm_rz=0.038, max_finger_ry=0.058, max_finger_rz=0.031,
                   s_min=0.55, s_max=1.22),
        "md": dict(collar_c=0.0115, mid_c=0.0140, wrist_c=0.0120, palm_c=0.0068, min_poke=0.0091,
                   max_palm_ry=0.063, max_palm_rz=0.041, max_finger_ry=0.061, max_finger_rz=0.033,
                   s_min=0.57, s_max=1.24),
        "hv": dict(collar_c=0.0130, mid_c=0.0160, wrist_c=0.0135, palm_c=0.0082, min_poke=0.0099,
                   max_palm_ry=0.0615, max_palm_rz=0.042, max_finger_ry=0.060, max_finger_rz=0.035,
                   s_min=0.55, s_max=1.26),
    },
    "F": {
        "lt": dict(collar_c=0.0095, mid_c=0.0115, wrist_c=0.0097, palm_c=0.0048, min_poke=0.0079,
                   max_palm_ry=0.049, max_palm_rz=0.031, max_finger_ry=0.047, max_finger_rz=0.025,
                   s_min=0.52, s_max=1.20),
        "md": dict(collar_c=0.0110, mid_c=0.0130, wrist_c=0.0110, palm_c=0.0060, min_poke=0.0087,
                   max_palm_ry=0.051, max_palm_rz=0.032, max_finger_ry=0.049, max_finger_rz=0.026,
                   s_min=0.54, s_max=1.22),
        "hv": dict(collar_c=0.0125, mid_c=0.0147, wrist_c=0.0123, palm_c=0.0072, min_poke=0.0095,
                   max_palm_ry=0.052, max_palm_rz=0.035, max_finger_ry=0.050, max_finger_rz=0.029,
                   s_min=0.54, s_max=1.24),
    },
}


# =============================================================================
# MATH & MESH HELPERS
# =============================================================================

def smoothstep(e0: float, e1: float, x: np.ndarray) -> np.ndarray:
    denom = e1 - e0
    if abs(denom) < 1e-6:
        denom = 1e-6 if denom >= 0.0 else -1e-6
    t = np.clip((x - e0) / denom, 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def gaussian_smooth_1d(arr: np.ndarray, sigma: float = 1.6) -> np.ndarray:
    n = len(arr)
    if n < 3 or sigma <= 0.0:
        return arr.copy()
    rad = max(1, int(math.ceil(sigma * 3.0)))
    xs = np.arange(-rad, rad + 1, dtype=np.float64)
    k = np.exp(-0.5 * (xs / sigma) ** 2)
    k /= k.sum()
    return np.convolve(np.pad(arr, rad, mode="edge"), k, mode="valid")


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
    if col.domain == "CORNER":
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
    return None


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
    """Mirror across Y = pivot_y and flip face winding so outward normals stay strictly outward."""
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


def compute_radial_normal_alignment(obj: bpy.types.Object, cx_arr: np.ndarray, cy_arr: np.ndarray, cz_arr: np.ndarray) -> float:
    """Sanity check that face normals point outward around the local arm centerline."""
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
        if ax < cx_arr[0] or ax > cx_arr[-1]:
            continue
        cy = float(np.interp(ax, cx_arr, cy_arr))
        cz = float(np.interp(ax, cx_arr, cz_arr))
        radial = mathutils.Vector((0.0, float(wc.y) - cy, float(wc.z) - cz))
        if radial.length < 0.015:
            continue
        radial.normalize()
        dots.append(float(wn.dot(radial)))
    bm.free()
    return float(np.mean(dots)) if dots else 1.0


def build_clean_conduite_cuff_rim(obj: bpy.types.Object, wrist_x: float, cx_grid: np.ndarray, cy_grid: np.ndarray, cz_grid: np.ndarray) -> int:
    """
    Create a crisp 2-step forged inner return lip strictly on the open forearm cuff boundary edges
    (no global-XY extrusion, zero corruption of non-cuff geometry).
    """
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bm.edges.ensure_lookup_table()
    cuff_edges = [
        e for e in bm.edges
        if e.is_boundary and (0.5 * (e.verts[0].co.x + e.verts[1].co.x)) < wrist_x - 0.025
    ]
    if not cuff_edges:
        bm.free()
        return 0

    cuff_verts_orig = {v for e in cuff_edges for v in e.verts}
    # Step 1: subtle rounded lip edge slightly backward (-X) and inward (0.955 radial)
    res1 = bmesh.ops.extrude_edge_only(bm, edges=cuff_edges)
    geom1 = res1["geom"]
    verts1 = [g for g in geom1 if isinstance(g, bmesh.types.BMVert)]
    edges1 = [g for g in geom1 if isinstance(g, bmesh.types.BMEdge)]
    for v in verts1:
        x_val = float(v.co.x)
        cy = float(np.interp(np.clip(x_val, cx_grid[0], cx_grid[-1]), cx_grid, cy_grid))
        cz = float(np.interp(np.clip(x_val, cx_grid[0], cx_grid[-1]), cx_grid, cz_grid))
        v.co.x -= 0.0018
        v.co.y = cy + (v.co.y - cy) * 0.945
        v.co.z = cz + (v.co.z - cz) * 0.945

    # Step 2: inner cuff lining returning forward (+X) inside the forearm
    res2 = bmesh.ops.extrude_edge_only(bm, edges=edges1)
    verts2 = [g for g in res2["geom"] if isinstance(g, bmesh.types.BMVert)]
    for v in verts2:
        x_val = float(v.co.x)
        cy = float(np.interp(np.clip(x_val, cx_grid[0], cx_grid[-1]), cx_grid, cy_grid))
        cz = float(np.interp(np.clip(x_val, cx_grid[0], cx_grid[-1]), cx_grid, cz_grid))
        v.co.x += 0.0150
        v.co.y = cy + (v.co.y - cy) * 0.895
        v.co.z = cz + (v.co.z - cz) * 0.895

    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(obj.data)
    bm.free()
    obj.data.update()
    return len(cuff_verts_orig)


def build_kdtree(P: np.ndarray) -> KDTree:
    t = KDTree(len(P))
    for i, p in enumerate(P):
        t.insert(mathutils.Vector((float(p[0]), float(p[1]), float(p[2]))), i)
    t.balance()
    return t


# =============================================================================
# CANONICAL AVATAR BARE SKIN EXTRACTION (M01 / F01)
# =============================================================================

def sample_skin_profile(
    V: np.ndarray,
    hx: np.ndarray,
    half_win: float,
    min_verts: int = 5,
    use_pct: Tuple[float, float] = (0.0, 100.0),
) -> Dict[str, np.ndarray]:
    """Build smooth slice centerline & elliptical radii along +X for a single arm side."""
    nx = len(hx)
    cy = np.zeros(nx)
    cz = np.zeros(nx)
    ry = np.zeros(nx)
    rz = np.zeros(nx)
    valid = np.zeros(nx, dtype=bool)
    p_lo, p_hi = use_pct
    for xi, xc in enumerate(hx):
        pts = V[np.abs(V[:, 0] - xc) <= half_win]
        if len(pts) < min_verts:
            continue
        valid[xi] = True
        y0, y1 = float(np.percentile(pts[:, 1], p_lo)), float(np.percentile(pts[:, 1], p_hi))
        z0, z1 = float(np.percentile(pts[:, 2], p_lo)), float(np.percentile(pts[:, 2], p_hi))
        cy[xi] = 0.5 * (y0 + y1)
        cz[xi] = 0.5 * (z0 + z1)
        ry[xi] = max(0.012, 0.5 * (y1 - y0))
        rz[xi] = max(0.010, 0.5 * (z1 - z0))

    vidx = np.where(valid)[0]
    if len(vidx) < 2:
        raise RuntimeError(f"Insufficient valid skin slices ({len(vidx)}/{nx})!")
    cy = np.interp(np.arange(nx), vidx, cy[vidx])
    cz = np.interp(np.arange(nx), vidx, cz[vidx])
    ry = np.interp(np.arange(nx), vidx, ry[vidx])
    rz = np.interp(np.arange(nx), vidx, rz[vidx])
    return {
        "cy": gaussian_smooth_1d(cy, 0.8),
        "cz": gaussian_smooth_1d(cz, 0.8),
        "ry": gaussian_smooth_1d(ry, 1.0),
        "rz": gaussian_smooth_1d(rz, 1.0),
    }


def extract_canonical_avatar_data(gender: str) -> Dict[str, Any]:
    av_name = "Avatar_M01" if gender == "M" else "Avatar_F01"
    av_path = os.path.join(AVATAR_DIR, f"{av_name}.fbx")
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=av_path)
    arm = [o for o in bpy.data.objects if o.type == "ARMATURE"][0]
    mesh = [o for o in bpy.data.objects if o.type == "MESH"][0]

    bones = {}
    for b in arm.data.bones:
        short = b.name.split(":")[-1]
        h = arm.matrix_world @ b.head_local
        t = arm.matrix_world @ b.tail_local
        bones[short] = {
            "head": np.array([float(h.x), float(h.y), float(h.z)], dtype=np.float64),
            "tail": np.array([float(t.x), float(t.y), float(t.z)], dtype=np.float64),
        }

    wrist_x = float(abs(bones["LeftHand"]["head"][0]))
    wrist_z = float(bones["LeftHand"]["head"][2])
    thumb4_y = float(bones["LeftHandThumb4"]["head"][1])
    pinky4_y = float(bones["LeftHandPinky4"]["head"][1])
    mid4_tail_x = float(bones["LeftHandMiddle4"]["tail"][0])
    # Verify thumb direction on canonical skeleton (-Y = forward in Blender)
    if not (thumb4_y < pinky4_y - 0.05):
        raise RuntimeError(f"{av_name}: Unexpected thumb4_y={thumb4_y} vs pinky4_y={pinky4_y}")

    V_nat = get_evaluated_world_verts(mesh)
    mesh.data.shape_keys.key_blocks["Shrink_Hands"].value = 1.0
    V_sh = get_evaluated_world_verts(mesh)
    mesh.data.shape_keys.key_blocks["Shrink_Hands"].value = 0.0
    va = get_vert_alphas(mesh)

    # Extract actual arm + wrist + palm + finger skin (both L and R mapped to +X)
    x_min = wrist_x - 0.140
    z_lo, z_hi = wrist_z - 0.130, wrist_z + 0.130
    mL = (V_nat[:, 0] >= x_min) & (V_nat[:, 2] >= z_lo) & (V_nat[:, 2] <= z_hi)
    mR = (V_nat[:, 0] <= -x_min) & (V_nat[:, 2] >= z_lo) & (V_nat[:, 2] <= z_hi)

    VL_nat = V_nat[mL].copy()
    VL_sh = V_sh[mL].copy()
    VR_nat = V_nat[mR].copy()
    VR_nat[:, 0] = -VR_nat[:, 0]
    VR_sh = V_sh[mR].copy()
    VR_sh[:, 0] = -VR_sh[:, 0]

    # Exact _DiscardMask.y region (`abs(alpha - 0.70) < 0.14`)
    if va is not None:
        dL = mL & (va >= 0.56) & (va <= 0.84)
        dR = mR & (va >= 0.56) & (va <= 0.84)
        disc_L_x = (float(V_nat[dL, 0].min()), float(V_nat[dL, 0].max()))
        disc_R_x = (float((-V_nat[dR, 0]).min()), float((-V_nat[dR, 0]).max()))
        disc_L_count = int(dL.sum())
    else:
        raise RuntimeError(f"{av_name}: Missing vertex alpha color attribute!")

    skin_tip_x = float(VL_nat[:, 0].max())
    cuff_back = 0.086 if gender == "M" else 0.078
    tip_pad = 0.008 if gender == "M" else 0.007
    x_cuff = wrist_x - cuff_back
    x_tip = skin_tip_x + tip_pad

    # High-resolution longitudinal grid (nx=48)
    hx = np.linspace(x_cuff, x_tip, 48)
    half_win = 0.015 if gender == "M" else 0.020
    min_v = 5 if gender == "M" else 3

    prof_L_nat = sample_skin_profile(VL_nat, hx, half_win=half_win, min_verts=min_v)
    prof_L_sh = sample_skin_profile(VL_sh, hx, half_win=half_win, min_verts=min_v)
    prof_R_nat = sample_skin_profile(VR_nat, hx, half_win=half_win, min_verts=min_v)
    prof_R_sh = sample_skin_profile(VR_sh, hx, half_win=half_win, min_verts=min_v)

    # Smooth yaw & pitch of real arm (cuff -> knuckle band) for rigid pre-alignment
    cuff_m = (VL_nat[:, 0] >= x_cuff - 0.010) & (VL_nat[:, 0] <= x_cuff + 0.030)
    knk_m = (VL_nat[:, 0] >= wrist_x + 0.060) & (VL_nat[:, 0] <= wrist_x + 0.115)
    c_pt = VL_nat[cuff_m].mean(axis=0)
    k_pt = VL_nat[knk_m].mean(axis=0)
    arm_yaw = math.atan2(float(k_pt[1] - c_pt[1]), float(k_pt[0] - c_pt[0]))
    arm_pitch = math.atan2(float(k_pt[2] - c_pt[2]), math.hypot(float(k_pt[0] - c_pt[0]), float(k_pt[1] - c_pt[1])))

    # Measure bare wrist/hand centers for exact post-export verification
    wr_m_L = (VL_nat[:, 0] >= wrist_x - 0.018) & (VL_nat[:, 0] <= wrist_x + 0.018)
    cf_m_L = (VL_nat[:, 0] >= x_cuff - 0.005) & (VL_nat[:, 0] <= x_cuff + 0.028)
    hd_m_L = (VL_nat[:, 0] >= wrist_x + 0.020) & (VL_nat[:, 0] <= skin_tip_x)

    return {
        "avatar_name": av_name,
        "av_path": av_path,
        "gender": gender,
        "bones": bones,
        "wrist_x": wrist_x,
        "wrist_z": wrist_z,
        "mid4_tail_x": mid4_tail_x,
        "thumb4_y": thumb4_y,
        "pinky4_y": pinky4_y,
        "skin_tip_x": skin_tip_x,
        "x_cuff": x_cuff,
        "x_tip": x_tip,
        "hx": hx,
        "VL_nat": VL_nat,
        "VL_sh": VL_sh,
        "VR_nat": VR_nat,
        "VR_sh": VR_sh,
        "prof_L_nat": prof_L_nat,
        "prof_L_sh": prof_L_sh,
        "prof_R_nat": prof_R_nat,
        "prof_R_sh": prof_R_sh,
        "arm_yaw": arm_yaw,
        "arm_pitch": arm_pitch,
        "disc_L_x": disc_L_x,
        "disc_R_x": disc_R_x,
        "disc_L_count": disc_L_count,
        "cuff_cy_L": float(0.5 * (VL_nat[cf_m_L, 1].min() + VL_nat[cf_m_L, 1].max())),
        "cuff_cz_L": float(0.5 * (VL_nat[cf_m_L, 2].min() + VL_nat[cf_m_L, 2].max())),
        "wrist_cy_L": float(0.5 * (VL_nat[wr_m_L, 1].min() + VL_nat[wr_m_L, 1].max())),
        "wrist_cz_L": float(0.5 * (VL_nat[wr_m_L, 2].min() + VL_nat[wr_m_L, 2].max())),
        "hand_cy_L": float(np.median(VL_nat[hd_m_L, 1])),
        "hand_cz_L": float(np.median(VL_nat[hd_m_L, 2])),
    }


# =============================================================================
# ANTI-POKE (STRICTLY RADIAL FROM REAL SKIN CENTERLINE — NEVER (0,0)!)
# =============================================================================

def radial_cuff_anti_poke(
    V: np.ndarray,
    V_skin_sh: np.ndarray,
    hx: np.ndarray,
    skin_cy: np.ndarray,
    skin_cz: np.ndarray,
    wrist_x: float,
    x_cuff: float,
    min_poke: float,
    passes: int = 3,
) -> Tuple[np.ndarray, int]:
    """
    Guarantee 0% bare forearm/wrist skin (`Shrink_Hands=1.0`) pokes outside the glove cuff
    (`x <= wrist_x + 0.032m`, tapering smoothly to `wrist_x + 0.042m`) by pushing strictly
    radially outward from `(skin_cy(x), skin_cz(x))` in the YZ plane — smooth spatial damping
    prevents spikes or jagged facets!
    """
    V_out = V.copy()
    skin_band = V_skin_sh[(V_skin_sh[:, 0] >= x_cuff - 0.012) & (V_skin_sh[:, 0] <= wrist_x + 0.046)]
    if len(skin_band) < 6:
        return V_out, 0

    # Build angular-X radial envelope of the bare shrunk forearm/wrist around real centerline
    nx_e = 24
    na_e = 24
    xe = np.linspace(x_cuff - 0.010, wrist_x + 0.042, nx_e)
    r_env = np.zeros((nx_e, na_e), dtype=np.float64)
    ang_edges = np.linspace(-math.pi, math.pi, na_e + 1)

    for xi, xc in enumerate(xe):
        pts = skin_band[np.abs(skin_band[:, 0] - xc) <= 0.018]
        if len(pts) < 4:
            if xi > 0:
                r_env[xi] = r_env[xi - 1]
            continue
        cy_s = float(np.interp(np.clip(xc, hx[0], hx[-1]), hx, skin_cy))
        cz_s = float(np.interp(np.clip(xc, hx[0], hx[-1]), hx, skin_cz))
        dy = pts[:, 1] - cy_s
        dz = pts[:, 2] - cz_s
        rr = np.hypot(dy, dz)
        aa = np.arctan2(dz, dy)
        r_med = float(np.median(rr))
        for ai in range(na_e):
            am = np.abs(((aa - (ang_edges[ai] + ang_edges[ai + 1]) * 0.5 + math.pi) % (2 * math.pi)) - math.pi) <= (math.pi / na_e) * 1.45
            r_env[xi, ai] = float(np.max(rr[am])) if np.any(am) else r_med
    # Periodic smoothing around angle and light smoothing along X, preserving raw corner peaks
    r_env_raw = r_env.copy()
    rad_a = 1
    for xi in range(nx_e):
        pad = np.pad(r_env[xi], rad_a, mode="wrap")
        r_env[xi] = np.convolve(pad, [0.25, 0.5, 0.25], mode="valid")
    for ai in range(na_e):
        r_env[:, ai] = gaussian_smooth_1d(r_env[:, ai], 0.9)
    r_env = np.maximum(r_env_raw, r_env)

    cuff_idx = np.where(V_out[:, 0] <= wrist_x + 0.042)[0]
    if len(cuff_idx) == 0:
        return V_out, 0

    g_tree = build_kdtree(V_out[cuff_idx])
    total_pushed = 0
    for _ in range(passes):
        push_r = np.zeros(len(cuff_idx), dtype=np.float64)
        for k, vi in enumerate(cuff_idx):
            vx, vy, vz = V_out[vi]
            if vx > wrist_x + 0.040:
                continue
            xc = float(np.clip(vx, hx[0], hx[-1]))
            cy_s = float(np.interp(xc, hx, skin_cy))
            cz_s = float(np.interp(xc, hx, skin_cz))
            dy, dz = vy - cy_s, vz - cz_s
            rr = math.hypot(dy, dz)
            if rr < 0.008:
                continue
            aa = math.atan2(dz, dy)
            fx = float(np.interp(vx, xe, np.arange(nx_e)))
            ix0 = int(np.clip(math.floor(fx), 0, nx_e - 2))
            tx = float(np.clip(fx - ix0, 0.0, 1.0))
            fa = ((aa + math.pi) / (2.0 * math.pi)) * na_e - 0.5
            ia0 = int(math.floor(fa)) % na_e
            ia1 = (ia0 + 1) % na_e
            ta = fa - math.floor(fa)
            r_skin = (
                (r_env[ix0, ia0] * (1.0 - ta) + r_env[ix0, ia1] * ta) * (1.0 - tx)
                + (r_env[ix0 + 1, ia0] * (1.0 - ta) + r_env[ix0 + 1, ia1] * ta) * tx
            )
            deficit = (r_skin + min_poke) - rr
            if deficit > 0.0:
                # Hold full margin through wrist+0.028m, taper smoothly past +0.032m to +0.042m
                fade = float(1.0 - smoothstep(wrist_x + 0.028, wrist_x + 0.042, np.array([vx]))[0])
                push_r[k] = min(0.026, deficit * fade)

        if np.any(push_r > 1e-4):
            total_pushed = max(total_pushed, int((push_r > 1e-4).sum()))
            # Smooth push field across neighboring cuff verts (prevents spiky steps)
            sm_push = push_r.copy()
            for k, vi in enumerate(cuff_idx):
                hits = g_tree.find_range(mathutils.Vector((float(V_out[vi, 0]), float(V_out[vi, 1]), float(V_out[vi, 2]))), 0.016)
                if hits:
                    sm_push[k] = max(push_r[k], float(np.mean([push_r[j] for (_, j, _) in hits])))
            for k, vi in enumerate(cuff_idx):
                if sm_push[k] <= 1e-5:
                    continue
                vx, vy, vz = V_out[vi]
                xc = float(np.clip(vx, hx[0], hx[-1]))
                cy_s = float(np.interp(xc, hx, skin_cy))
                cz_s = float(np.interp(xc, hx, skin_cz))
                dy, dz = vy - cy_s, vz - cz_s
                rr = math.hypot(dy, dz)
                if rr < 0.008:
                    continue
                V_out[vi, 1] += (dy / rr) * sm_push[k]
                V_out[vi, 2] += (dz / rr) * sm_push[k]

    return V_out, total_pushed


# =============================================================================
# SNUG AAA LEFT GLOVE CONFORMING
# =============================================================================

def conform_glove_left_aaa(
    left_obj: bpy.types.Object,
    spec: Dict[str, Any],
    canon: Dict[str, Any],
) -> Dict[str, Any]:
    gender = canon["gender"]
    tier = spec["tier"]
    tp = TIER_PARAMS[gender][tier]
    hx = canon["hx"]
    nx = len(hx)
    wrist_x = canon["wrist_x"]
    x_cuff = canon["x_cuff"]
    x_tip = canon["x_tip"]

    V = get_world_verts(left_obj)

    # 1. Exact thumb orientation: mirror Y ONLY if visually verified +Y thumb
    if spec["mirror_y"]:
        pivot_y = float(np.median(V[:, 1]))
        mirror_y_in_place(left_obj, pivot_y)
        V = get_world_verts(left_obj)

    # Measure thumb protrusion after orientation (log sanity check!)
    x0_r, x1_r = float(V[:, 0].min()), float(V[:, 0].max())
    L_r = x1_r - x0_r
    mp = V[(V[:, 0] > x0_r + 0.30 * L_r) & (V[:, 0] < x0_r + 0.72 * L_r)]
    tips = V[V[:, 0] > x0_r + 0.72 * L_r]
    cy_tips = float(np.median(tips[:, 1])) if len(tips) else float(np.median(V[:, 1]))
    ext_pos = float(mp[:, 1].max() - cy_tips)
    ext_neg = float(cy_tips - mp[:, 1].min())

    # 2. Rigid XY yaw (+ subtle damped XZ pitch) alignment to M01/F01 real bare arm!
    g_cuff_m = (V[:, 0] >= x0_r + 0.04 * L_r) & (V[:, 0] <= x0_r + 0.22 * L_r)
    g_knk_m = (V[:, 0] >= x0_r + 0.56 * L_r) & (V[:, 0] <= x0_r + 0.74 * L_r)
    gc = V[g_cuff_m].mean(axis=0)
    gk = V[g_knk_m].mean(axis=0)
    g_yaw = math.atan2(float(gk[1] - gc[1]), float(gk[0] - gc[0]))
    g_pitch = math.atan2(float(gk[2] - gc[2]), math.hypot(float(gk[0] - gc[0]), float(gk[1] - gc[1])))

    # Full yaw correction rotates glove rigidly so plates/straps/claws follow the real arm axis!
    # For `conduite` (+18 deg) -> M01 (-18 deg), that's ~-36 deg clean rigid rotation!
    dyaw = float(np.clip(canon["arm_yaw"] - g_yaw, math.radians(-48.0), math.radians(48.0)))
    dpitch = float(np.clip((canon["arm_pitch"] - g_pitch) * 0.55, math.radians(-6.0), math.radians(6.0)))
    pivot = np.median(V, axis=0)
    dV = V - pivot
    cz_y, sz_y = math.cos(dyaw), math.sin(dyaw)
    x1 = dV[:, 0] * cz_y - dV[:, 1] * sz_y
    y1 = dV[:, 0] * sz_y + dV[:, 1] * cz_y
    z1 = dV[:, 2]
    cp, sp = math.cos(dpitch), math.sin(dpitch)
    x2 = x1 * cp - z1 * sp
    z2 = x1 * sp + z1 * cp
    V = np.column_stack([x2, y1, z2]) + pivot

    # 3. Map X cleanly from exact glove [x0, x1] -> [x_cuff, x_tip] (keeps sharp claws exact at +8mm/+7mm!)
    x0 = float(V[:, 0].min())
    x1 = float(V[:, 0].max())
    sx_uni = (x_tip - x_cuff) / max(1e-4, x1 - x0)
    V[:, 0] = (V[:, 0] - x0) * sx_uni + x_cuff
    # Apply matching uniform baseline scale in Y/Z around glove median so aspect ratio starts 1:1 natural!
    med_y0, med_z0 = float(np.median(V[:, 1])), float(np.median(V[:, 2]))
    V[:, 1] = (V[:, 1] - med_y0) * sx_uni + med_y0
    V[:, 2] = (V[:, 2] - med_z0) * sx_uni + med_z0

    # 4. Measure rotated glove slice profile along `hx`
    dx_sl = (hx[1] - hx[0]) * 1.45
    g_cy = np.zeros(nx)
    g_cz = np.zeros(nx)
    g_ry = np.zeros(nx)
    g_rz = np.zeros(nx)
    valid = np.zeros(nx, dtype=bool)
    for xi, xc in enumerate(hx):
        pts = V[np.abs(V[:, 0] - xc) <= dx_sl]
        if len(pts) < 6:
            continue
        valid[xi] = True
        # Tighter percentile at cuff so open collar hugs forearm; 3..97 in palm preserves feathers/armor
        if xc <= x_cuff + 0.030:
            p0, p1 = 1.0, 99.0
        else:
            p0, p1 = 3.0, 97.0
        y0, y1 = float(np.percentile(pts[:, 1], p0)), float(np.percentile(pts[:, 1], p1))
        z0, z1 = float(np.percentile(pts[:, 2], p0)), float(np.percentile(pts[:, 2], p1))
        g_cy[xi] = 0.5 * (y0 + y1)
        g_cz[xi] = 0.5 * (z0 + z1)
        g_ry[xi] = max(0.014, 0.5 * (y1 - y0))
        g_rz[xi] = max(0.012, 0.5 * (z1 - z0))

    vidx = np.where(valid)[0]
    g_cy = gaussian_smooth_1d(np.interp(np.arange(nx), vidx, g_cy[vidx]), 1.6)
    g_cz = gaussian_smooth_1d(np.interp(np.arange(nx), vidx, g_cz[vidx]), 1.6)
    g_ry = gaussian_smooth_1d(np.interp(np.arange(nx), vidx, g_ry[vidx]), 1.8)
    g_rz = gaussian_smooth_1d(np.interp(np.arange(nx), vidx, g_rz[vidx]), 1.8)

    # 5. Build target snug elliptical envelope around M01/F01 ACTUAL bare skin (NO np.maximum override!)
    s_nat = canon["prof_L_nat"]
    s_sh = canon["prof_L_sh"]
    # Transition smoothly from unshrunk forearm (at cuff) into Shrink_Hands=1.0 coverage inside palm/fingers
    # so the cuff grips bare unshrunk forearm skin snugly while palm/fingers stay sleek & never balloon!
    sh_blend = smoothstep(wrist_x - 0.025, wrist_x + 0.045, hx) * 0.72
    skin_ry = s_nat["ry"] * (1.0 - sh_blend) + s_sh["ry"] * sh_blend
    skin_rz = s_nat["rz"] * (1.0 - sh_blend) + s_sh["rz"] * sh_blend
    # Keep centerline strictly on real bare skin centerline (0.0mm drift!)
    target_cy = s_nat["cy"]
    target_cz = s_nat["cz"]

    # Clearance curve: tight collar lip -> slightly sculpted mid-forearm -> tapered wrist -> sleek palm/fingers
    c_arr = np.empty(nx, dtype=np.float64)
    w_mid = smoothstep(x_cuff + 0.010, x_cuff + 0.042, hx) * (1.0 - smoothstep(x_cuff + 0.050, wrist_x + 0.005, hx))
    w_wrist = smoothstep(x_cuff + 0.032, wrist_x - 0.005, hx) * (1.0 - smoothstep(wrist_x + 0.006, wrist_x + 0.040, hx))
    w_palm = smoothstep(wrist_x + 0.012, wrist_x + 0.050, hx)
    # Smooth piecewise clearance interpolation
    u_forearm = smoothstep(x_cuff + 0.008, x_cuff + 0.038, hx)
    c_arr = tp["collar_c"] * (1.0 - u_forearm) + tp["mid_c"] * u_forearm
    c_arr = c_arr * (1.0 - w_wrist) + tp["wrist_c"] * w_wrist
    c_arr = c_arr * (1.0 - w_palm) + tp["palm_c"] * w_palm

    target_ry = skin_ry + c_arr
    target_rz = skin_rz + c_arr

    # Strict smooth caps ONLY in palm & fingers (never overrides with np.maximum!)
    knuckle_end_x = wrist_x + (0.145 if gender == "M" else 0.130)
    f_zone = smoothstep(wrist_x + 0.115, knuckle_end_x + 0.025, hx)
    p_zone = smoothstep(wrist_x + 0.010, wrist_x + 0.040, hx)
    cap_ry = tp["max_palm_ry"] * (1.0 - f_zone) + tp["max_finger_ry"] * f_zone
    cap_rz = tp["max_palm_rz"] * (1.0 - f_zone) + tp["max_finger_rz"] * f_zone
    # Apply cap strictly in palm/finger zone (`x >= wrist_x + 0.010`) so thick bare forearm cuff never clips!
    target_ry = target_ry * (1.0 - p_zone) + np.minimum(target_ry, cap_ry) * p_zone
    target_rz = target_rz * (1.0 - p_zone) + np.minimum(target_rz, cap_rz) * p_zone

    # Compute per-slice scale ratios smoothly (cuff strictly hugs bare forearm without min/max clamp flaring!)
    sy_sl = np.clip(target_ry / np.maximum(0.014, g_ry), tp["s_min"], tp["s_max"])
    sz_sl = np.clip(target_rz / np.maximum(0.012, g_rz), tp["s_min"], tp["s_max"])
    # For the cuff lip (first 2.5cm), allow tighter shrinking if needed so bucket cuffs pull right in!
    cuff_tight = 1.0 - smoothstep(x_cuff + 0.015, x_cuff + 0.045, hx)
    sy_cuff = np.clip(target_ry / np.maximum(0.014, g_ry), 0.42, 1.24)
    sz_cuff = np.clip(target_rz / np.maximum(0.012, g_rz), 0.42, 1.24)
    sy_sl = gaussian_smooth_1d(sy_sl * (1.0 - cuff_tight) + sy_cuff * cuff_tight, 1.4)
    sz_sl = gaussian_smooth_1d(sz_sl * (1.0 - cuff_tight) + sz_cuff * cuff_tight, 1.4)

    xc = np.clip(V[:, 0], hx[0], hx[-1])
    v_gcy = np.interp(xc, hx, g_cy)
    v_gcz = np.interp(xc, hx, g_cz)
    v_tcy = np.interp(xc, hx, target_cy)
    v_tcz = np.interp(xc, hx, target_cz)
    v_sy = np.interp(xc, hx, sy_sl)
    v_sz = np.interp(xc, hx, sz_sl)

    V_out = V.copy()
    V_out[:, 1] = v_tcy + (V[:, 1] - v_gcy) * v_sy
    V_out[:, 2] = v_tcz + (V[:, 2] - v_gcz) * v_sz

    # 6. Centerline-aware radial anti-poke ONLY on forearm/cuff-to-wrist against real Shrink_Hands=1.0 skin
    V_out, pushed_L = radial_cuff_anti_poke(
        V_out, canon["VL_sh"], hx, target_cy, target_cz,
        wrist_x=wrist_x, x_cuff=x_cuff, min_poke=tp["min_poke"], passes=3,
    )
    set_world_verts(left_obj, V_out)

    # 7. Clean forged beveled cuff rim ONLY on `luv_t3_luvas_conduite` open forearm loop
    rim_verts = 0
    if spec["stem"] == "luv_t3_luvas_conduite":
        rim_verts = build_clean_conduite_cuff_rim(left_obj, wrist_x, hx, target_cy, target_cz)

    vol_L = compute_signed_volume(left_obj)
    n_align_L = compute_radial_normal_alignment(left_obj, hx, target_cy, target_cz)
    if (spec["stem"] != "luv_t3_luvas_conduite" and vol_L < 0.0) or n_align_L < 0.0:
        reverse_mesh_faces(left_obj)
        vol_L = compute_signed_volume(left_obj)
        n_align_L = compute_radial_normal_alignment(left_obj, hx, target_cy, target_cz)
    if n_align_L < 0.08 or (spec["stem"] != "luv_t3_luvas_conduite" and vol_L <= 0.0):
        raise RuntimeError(f"{spec['stem']}_{gender} L: Weak/inverted outward normals (vol={vol_L:.6f}, rad={n_align_L:.3f})!")

    return {
        "dyaw_deg": round(math.degrees(dyaw), 1),
        "dpitch_deg": round(math.degrees(dpitch), 1),
        "ext_pos": round(ext_pos, 4),
        "ext_neg": round(ext_neg, 4),
        "pushed_L": pushed_L,
        "rim_verts": rim_verts,
        "n_align_L": round(n_align_L, 3),
    }


def align_mirrored_right_to_real_skin(
    right_obj: bpy.types.Object,
    spec: Dict[str, Any],
    canon: Dict[str, Any],
) -> int:
    """Shift mirrored R glove gently onto M01/F01 ACTUAL R bare skin centerline + radial cuff anti-poke."""
    gender = canon["gender"]
    tp = TIER_PARAMS[gender][spec["tier"]]
    hx = canon["hx"]
    wrist_x = canon["wrist_x"]
    x_cuff = canon["x_cuff"]

    V = get_world_verts(right_obj)
    ax = np.clip(-V[:, 0], hx[0], hx[-1])
    dy = np.interp(ax, hx, canon["prof_R_nat"]["cy"] - canon["prof_L_nat"]["cy"])
    dz = np.interp(ax, hx, canon["prof_R_nat"]["cz"] - canon["prof_L_nat"]["cz"])
    # Clamp smoothly to avoid any kink on F01's ~11mm Z asymmetry
    V[:, 1] += np.clip(dy, -0.018, 0.018)
    V[:, 2] += np.clip(dz, -0.018, 0.018)

    # Anti-poke in +X mirrored space so we reuse the exact radial routine
    V_pos = V.copy()
    V_pos[:, 0] = -V_pos[:, 0]
    V_pos, pushed_R = radial_cuff_anti_poke(
        V_pos, canon["VR_sh"], hx, canon["prof_R_nat"]["cy"], canon["prof_R_nat"]["cz"],
        wrist_x=wrist_x, x_cuff=x_cuff, min_poke=tp["min_poke"], passes=3,
    )
    V_pos[:, 0] = -V_pos[:, 0]
    set_world_verts(right_obj, V_pos)

    n_align_R = compute_radial_normal_alignment(right_obj, hx, canon["prof_R_nat"]["cy"], canon["prof_R_nat"]["cz"])
    if n_align_R < 0.0:
        reverse_mesh_faces(right_obj)
    return pushed_R


# =============================================================================
# CLEAN ANALYTICAL 4-BONE WEIGHTING & CLEAN MATERIAL SLOT
# =============================================================================

def assign_clean_glove_weights(piece: bpy.types.Object, arm: bpy.types.Object, wrist_x: float) -> None:
    def bn(short: str) -> str:
        return "mixamorig:" + short if ("mixamorig:" + short) in arm.data.bones else short

    bnames = [bn("LeftForeArm"), bn("LeftHand"), bn("RightForeArm"), bn("RightHand")]
    V = get_world_verts(piece)
    n = len(V)
    ax = np.abs(V[:, 0])
    # Exact spec: <= wrist_x - 0.024 -> 100% ForeArm; >= wrist_x + 0.018 -> 100% Hand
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
    """Purge broken triple-nested embedded image nodes & create a single clean Principled BSDF slot."""
    for img in list(bpy.data.images):
        bpy.data.images.remove(img, do_unlink=True)
    for mat in list(bpy.data.materials):
        if mat.users == 0:
            bpy.data.materials.remove(mat)

    mat_name = f"{stem}_Mat"
    mat = bpy.data.materials.new(mat_name)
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


# =============================================================================
# BINARY FBX SCALE PARITY CHECK (EXACT MATCH TO RigFbxScaleUnitsParityTests.cs)
# =============================================================================

def verify_binary_fbx_scale(path: str) -> Dict[str, Any]:
    root, ver = pf.parse(path)
    unit = 0.0
    has_unit = False
    arm_max = 0.0
    has_arm = False
    mesh_min, mesh_max = 999.0, 0.0
    has_mesh = False
    tl_max = 0.0
    has_tl = False

    for ch in root.elems:
        if ch.id == b"GlobalSettings":
            for e in ch.elems:
                if e.id == b"Properties70":
                    for pr in e.elems:
                        if pr.props and pr.props[0] == b"UnitScaleFactor":
                            unit = float(pr.props[-1])
                            has_unit = True
        elif ch.id == b"Objects":
            for o in ch.elems:
                if o.id == b"Model" and len(o.props) >= 3:
                    nm = o.props[1].decode("ascii", "replace").split("\x00")[0]
                    is_arm = (nm == "Armature") or (o.props[2] == b"Null" and "armature" in nm.lower())
                    is_mesh = (o.props[2] == b"Mesh")
                    if is_arm or is_mesh:
                        for e in o.elems:
                            if e.id == b"Properties70":
                                for pr in e.elems:
                                    if pr.props and pr.props[0] == b"Lcl Scaling":
                                        vals = [abs(float(x)) for x in pr.props[-3:]]
                                        if is_arm:
                                            arm_max = max(arm_max, max(vals))
                                            has_arm = True
                                        elif is_mesh:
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

    errors = []
    if (not has_unit) or abs(unit - 100.0) > 0.5:
        errors.append(f"UnitScaleFactor={unit:.2f} (expected 100±0.5)")
    if has_arm and arm_max > 0.05:
        errors.append(f"Armature LclScaling={arm_max:.5f} (expected <=0.05)")
    if has_mesh and (mesh_min < 0.5 or mesh_max > 2.0):
        errors.append(f"Mesh LclScaling=[{mesh_min:.3f},{mesh_max:.3f}] (expected [0.5,2.0])")
    if has_tl and tl_max > 0.05:
        errors.append(f"TransformLink={tl_max:.5f} (expected <=0.05)")
    if errors:
        raise RuntimeError(f"FBX SCALE CHECK FAILED for {os.path.basename(path)}: " + "; ".join(errors))
    return {"ver": ver, "unit": unit, "arm_s": round(arm_max, 5), "mesh_s": [round(mesh_min, 3), round(mesh_max, 3)], "tl_max": round(tl_max, 5)}


# =============================================================================
# RE-IMPORT QUANTITATIVE VERIFICATION (FAIL LOUDLY IF ANY CHECK FAILS!)
# =============================================================================

def verify_reimported_glove_fbx(fbx_path: str, spec: Dict[str, Any], canon: Dict[str, Any]) -> Dict[str, Any]:
    gender = canon["gender"]
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=fbx_path)
    arm = [o for o in bpy.data.objects if o.type == "ARMATURE"][0]
    mesh = [o for o in bpy.data.objects if o.type == "MESH"][0]

    V = get_world_verts(mesh)
    VL = V[V[:, 0] >= 0.0]
    VR = V[V[:, 0] < 0.0]
    wx = canon["wrist_x"]
    x_cuff = canon["x_cuff"]
    skin_tip = canon["skin_tip_x"]

    # Alignment checks vs M01/F01 bare skin center
    cf_m = (VL[:, 0] >= x_cuff - 0.005) & (VL[:, 0] <= x_cuff + 0.028)
    hd_m = (VL[:, 0] >= wx + 0.020) & (VL[:, 0] <= skin_tip + 0.015)
    cuff_cx = float(VL[cf_m, 0].mean())
    cuff_cy = float(0.5 * (VL[cf_m, 1].min() + VL[cf_m, 1].max()))
    skin_cuff_cy_at_x = float(np.interp(np.clip(cuff_cx, canon["hx"][0], canon["hx"][-1]), canon["hx"], canon["prof_L_nat"]["cy"]))
    hand_cy = float(np.median(VL[hd_m, 1]))
    cuff_dy_mm = (cuff_cy - skin_cuff_cy_at_x) * 1000.0
    hand_dy_mm = (hand_cy - canon["hand_cy_L"]) * 1000.0
    tip_over_skin_mm = (float(VL[:, 0].max()) - skin_tip) * 1000.0
    tip_over_bone_mm = (float(VL[:, 0].max()) - canon["mid4_tail_x"]) * 1000.0

    # Local cross-section width & height across palm & fingers (x >= wrist_x + 0.015)
    palm_w_cm = 0.0
    palm_h_cm = 0.0
    for xc in np.linspace(wx + 0.015, float(VL[:, 0].max()) - 0.015, 16):
        pts = VL[np.abs(VL[:, 0] - xc) <= 0.010]
        if len(pts) < 6:
            continue
        palm_w_cm = max(palm_w_cm, float(np.percentile(pts[:, 1], 97.0) - np.percentile(pts[:, 1], 3.0)) * 100.0)
        palm_h_cm = max(palm_h_cm, float(np.percentile(pts[:, 2], 97.0) - np.percentile(pts[:, 2], 3.0)) * 100.0)

    # Also measure cuff slice width & height and bare forearm skin coverage
    cuff_w_cm = float(np.ptp(VL[cf_m, 1]) * 100.0)
    cuff_h_cm = float(np.ptp(VL[cf_m, 2]) * 100.0)

    # Global single-glove bbox
    gl_w_cm = float(np.ptp(VL[:, 1]) * 100.0)
    gl_h_cm = float(np.ptp(VL[:, 2]) * 100.0)
    gl_l_cm = float(np.ptp(VL[:, 0]) * 100.0)

    # Skinning checks
    vg_names = [vg.name for vg in mesh.vertex_groups]
    vg_map = {vg.index: vg.name for vg in mesh.vertex_groups}
    unweighted = 0
    max_inf = 0
    inf_sum = 0
    min_tot, max_tot = 999.0, 0.0
    faB_in_fingers = 0
    haC_in_cuff = 0
    cross_bleed = 0
    for v in mesh.data.vertices:
        n_g = len(v.groups)
        if n_g == 0:
            unweighted += 1
            continue
        max_inf = max(max_inf, n_g)
        inf_sum += n_g
        tot = sum(g.weight for g in v.groups)
        min_tot = min(min_tot, tot)
        max_tot = max(max_tot, tot)
        is_l = (mesh.matrix_world @ v.co).x >= 0.0
        ax = abs(float((mesh.matrix_world @ v.co).x))
        for g in v.groups:
            nm = vg_map[g.group]
            if (is_l and "Right" in nm) or ((not is_l) and "Left" in nm):
                cross_bleed += 1
            if "ForeArm" in nm and ax >= wx + 0.020 and g.weight > 0.001:
                faB_in_fingers += 1
            if "Hand" in nm and ax <= wx - 0.026 and g.weight > 0.001:
                haC_in_cuff += 1

    # Check bare image nodes stripped (0 embedded broken paths)
    img_paths = [i.filepath for i in bpy.data.images if i.filepath]

    # Check L/R split symmetry & topology counts
    bm = bmesh.new()
    bm.from_mesh(mesh.data)
    bnd = sum(1 for e in bm.edges if e.is_boundary)
    nm_e = sum(1 for e in bm.edges if not e.is_manifold)
    bm.free()

    # Check radial normal outward sign on L
    n_out_L = compute_radial_normal_alignment(mesh, canon["hx"], canon["prof_L_nat"]["cy"], canon["prof_L_nat"]["cz"])

    # Mandatory assertions
    w_lim = 14.2 if gender == "M" else 11.8
    h_lim = 9.2 if gender == "M" else 7.6
    errs = []
    if abs(hand_dy_mm) > 10.0:
        errs.append(f"|hand_dY|={hand_dy_mm:.1f}mm > 10mm")
    if abs(cuff_dy_mm) > 8.0:
        errs.append(f"|cuff_dY|={cuff_dy_mm:.1f}mm > 8mm")
    if not (3.0 <= tip_over_skin_mm <= 14.0):
        errs.append(f"tip_over_skin={tip_over_skin_mm:.1f}mm not in [3,14]")
    if palm_w_cm > w_lim:
        errs.append(f"palm_w={palm_w_cm:.2f}cm > {w_lim}cm")
    if palm_h_cm > h_lim:
        errs.append(f"palm_h={palm_h_cm:.2f}cm > {h_lim}cm")
    if faB_in_fingers != 0:
        errs.append(f"faB_in_fingers={faB_in_fingers}")
    if haC_in_cuff != 0:
        errs.append(f"haC_in_cuff={haC_in_cuff}")
    if unweighted != 0:
        errs.append(f"unweighted={unweighted}")
    if cross_bleed != 0:
        errs.append(f"cross_bleed={cross_bleed}")
    if max_inf > 2:
        errs.append(f"max_inf={max_inf} > 2")
    if abs(min_tot - 1.0) > 0.005 or abs(max_tot - 1.0) > 0.005:
        errs.append(f"tot_weight=[{min_tot:.4f},{max_tot:.4f}]")
    if len(img_paths) != 0:
        errs.append(f"stale_image_paths={img_paths}")
    if n_out_L < 0.08:
        errs.append(f"n_out_L={n_out_L:.3f}")

    if errs:
        raise RuntimeError(f"VERIFY FAILED {os.path.basename(fbx_path)}: " + "; ".join(errs))

    return {
        "verts": len(V),
        "L_verts": len(VL),
        "R_verts": len(VR),
        "cuff_dy_mm": round(cuff_dy_mm, 2),
        "hand_dy_mm": round(hand_dy_mm, 2),
        "tip_skin_mm": round(tip_over_skin_mm, 2),
        "tip_bone_mm": round(tip_over_bone_mm, 2),
        "palm_w_cm": round(palm_w_cm, 2),
        "palm_h_cm": round(palm_h_cm, 2),
        "cuff_w_cm": round(cuff_w_cm, 2),
        "cuff_h_cm": round(cuff_h_cm, 2),
        "global_LWH_cm": [round(gl_l_cm, 2), round(gl_w_cm, 2), round(gl_h_cm, 2)],
        "vg_count": len(vg_names),
        "avg_inf": round(inf_sum / max(1, len(V)), 2),
        "max_inf": max_inf,
        "faB_in_fingers": faB_in_fingers,
        "haC_in_cuff": haC_in_cuff,
        "unweighted": unweighted,
        "cross_bleed": cross_bleed,
        "tot_w": [round(min_tot, 4), round(max_tot, 4)],
        "bnd": bnd,
        "nm": nm_e,
        "n_out_L": round(n_out_L, 3),
        "mats": [m.name for m in mesh.data.materials if m],
        "stale_imgs": len(img_paths),
        "bytes": os.path.getsize(fbx_path),
    }


# =============================================================================
# 14-AVATAR METRICS DUMP (FOR RUNTIME C# CONFORMAL ALIGNMENT!)
# =============================================================================

def measure_all_14_avatars(out_json_path: str) -> Dict[str, Any]:
    results: Dict[str, Any] = {}
    for g in ("M", "F"):
        gender_data: Dict[str, Any] = {}
        for i in range(1, 8):
            av_id = f"{g}0{i}"
            av_name = f"Avatar_{av_id}"
            bpy.ops.wm.read_factory_settings(use_empty=True)
            bpy.ops.import_scene.fbx(filepath=os.path.join(AVATAR_DIR, f"{av_name}.fbx"))
            arm = [o for o in bpy.data.objects if o.type == "ARMATURE"][0]
            mesh = [o for o in bpy.data.objects if o.type == "MESH"][0]
            V = get_evaluated_world_verts(mesh)
            arm_s = float(arm.scale.x)
            wx = float(abs((arm.matrix_world @ arm.data.bones["mixamorig:LeftHand"].head_local).x))
            wz = float((arm.matrix_world @ arm.data.bones["mixamorig:LeftHand"].head_local).z)
            cuff_back = 0.086 if g == "M" else 0.078

            side_stats = {}
            for side, sgn in (("L", 1.0), ("R", -1.0)):
                def band(dx0: float, dx1: float) -> Dict[str, float]:
                    m = (V[:, 0] * sgn >= wx + dx0) & (V[:, 0] * sgn <= wx + dx1) & (V[:, 2] >= wz - 0.14) & (V[:, 2] <= wz + 0.14)
                    pts = V[m]
                    if len(pts) < 3:
                        return {"n": int(len(pts)), "cx": 0.0, "cy": 0.0, "cz": 0.0, "ry": 0.0, "rz": 0.0, "r_med": 0.0}
                    cy = float(0.5 * (pts[:, 1].min() + pts[:, 1].max()))
                    cz = float(0.5 * (pts[:, 2].min() + pts[:, 2].max()))
                    ry = float(0.5 * (pts[:, 1].max() - pts[:, 1].min()))
                    rz = float(0.5 * (pts[:, 2].max() - pts[:, 2].min()))
                    r_med = float(np.median(np.hypot(pts[:, 1] - cy, pts[:, 2] - cz)))
                    return {
                        "n": int(len(pts)),
                        "cx": round(float(pts[:, 0].mean() * sgn), 5),
                        "cy": round(cy, 5),
                        "cz": round(cz, 5),
                        "ry": round(ry, 5),
                        "rz": round(rz, 5),
                        "r_med": round(r_med, 5),
                    }
                m_hand = (V[:, 0] * sgn >= wx) & (V[:, 2] >= wz - 0.14) & (V[:, 2] <= wz + 0.14)
                tip_x = float((V[m_hand, 0] * sgn).max()) if np.any(m_hand) else 0.0
                side_stats[side] = {
                    "cuff": band(-cuff_back - 0.008, -cuff_back + 0.028),
                    "forearm_mid": band(-0.060, -0.028),
                    "wrist": band(-0.020, +0.020),
                    "palm": band(+0.055, +0.130),
                    "tip_x": round(tip_x, 5),
                }

            gender_data[av_id] = {
                "avatar_name": av_name,
                "arm_scale": round(arm_s, 6),
                "wrist_bone_x": round(wx, 5),
                "wrist_bone_z": round(wz, 5),
                "L": side_stats["L"],
                "R": side_stats["R"],
            }

        ref = gender_data[f"{g}01"]
        for av_id, rec in gender_data.items():
            for side in ("L", "R"):
                r_s = ref[side]
                t_s = rec[side]
                rec[f"delta_vs_{g}01_{side}"] = {
                    "wrist_dX": round(t_s["wrist"]["cx"] - r_s["wrist"]["cx"], 5),
                    "wrist_dY": round(t_s["wrist"]["cy"] - r_s["wrist"]["cy"], 5),
                    "wrist_dZ": round(t_s["wrist"]["cz"] - r_s["wrist"]["cz"], 5),
                    "forearm_dX": round(t_s["cuff"]["cx"] - r_s["cuff"]["cx"], 5),
                    "forearm_dY": round(t_s["cuff"]["cy"] - r_s["cuff"]["cy"], 5),
                    "forearm_dZ": round(t_s["cuff"]["cz"] - r_s["cuff"]["cz"], 5),
                    "forearm_r_ratio": round(t_s["cuff"]["r_med"] / max(1e-4, r_s["cuff"]["r_med"]), 4),
                    "wrist_r_ratio": round(t_s["wrist"]["r_med"] / max(1e-4, r_s["wrist"]["r_med"]), 4),
                    "palm_w_ratio": round(t_s["palm"]["ry"] / max(1e-4, r_s["palm"]["ry"]), 4),
                    "arm_scale_ratio": round(rec["arm_scale"] / max(1e-4, ref["arm_scale"]), 4),
                    "tip_dX": round(t_s["tip_x"] - r_s["tip_x"], 5),
                }
            results[av_id] = rec

    os.makedirs(os.path.dirname(out_json_path), exist_ok=True)
    with open(out_json_path, "w") as wf:
        json.dump(results, wf, indent=2)
    print(f"WROTE_AVATAR_METRICS {out_json_path} ({len(results)} avatars)")
    return results


# =============================================================================
# MAIN PIPELINE
# =============================================================================

def extract_pristine_source(spec: Dict[str, Any], tmp_dir: str) -> str:
    stem, commit = spec["stem"], spec["commit"]
    out = os.path.join(tmp_dir, f"{stem}_M_{commit}.fbx")
    if not os.path.exists(out):
        rel = f"Game/Assets/Resources/Models/Equipment/{stem}_M.fbx"
        data = subprocess.check_output(["git", "show", f"{commit}:{rel}"], cwd=REPO_ROOT)
        if len(data) < 10000:
            raise RuntimeError(f"git show {commit}:{rel} returned unexpectedly small buffer ({len(data)}B)")
        with open(out, "wb") as wf:
            wf.write(data)
    return out


def rebuild_one(spec: Dict[str, Any], gender: str, canon: Dict[str, Any], src_fbx: str) -> Dict[str, Any]:
    stem = spec["stem"]
    out_name = f"{stem}_{gender}"
    out_fbx = os.path.join(EQ_DIR, f"{out_name}.fbx")
    meta_path = out_fbx + ".meta"
    meta_bytes_before = open(meta_path, "rb").read() if os.path.exists(meta_path) else None

    bpy.ops.wm.read_factory_settings(use_empty=True)
    # 1. Import canonical Avatar armature only
    bpy.ops.import_scene.fbx(filepath=canon["av_path"])
    arm = [o for o in bpy.data.objects if o.type == "ARMATURE"][0]
    for o in list(bpy.data.objects):
        if o != arm:
            bpy.data.objects.remove(o, do_unlink=True)
    arm.name = "Armature"
    arm.data.name = "Armature"

    # 2. Import pristine source glove mesh & bake world transform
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

    # 3. Extract left (+X) glove, orient, yaw-align, snug-conform, mirror L->R onto real R skin
    left_p = extract_x_side_world(piece_src, keep_pos_x=True, name=f"{stem}_L")
    bpy.data.objects.remove(piece_src, do_unlink=True)

    conform_info = conform_glove_left_aaa(left_p, spec, canon)
    right_p = mirror_x_copy_world(left_p, f"{stem}_R")
    pushed_R = align_mirrored_right_to_real_skin(right_p, spec, canon)
    piece = join_mesh_objs([left_p, right_p], out_name)

    # 4. Clear stale custom split normals / bogus sharp edges -> silky-smooth shading
    bpy.context.view_layer.objects.active = piece
    bpy.ops.object.select_all(action="DESELECT")
    piece.select_set(True)
    try:
        bpy.ops.mesh.customdata_custom_splitnormals_clear()
    except Exception:
        pass
    me = piece.data
    me.edges.foreach_set("use_edge_sharp", [False] * len(me.edges))
    me.polygons.foreach_set("use_smooth", [True] * len(me.polygons))
    if hasattr(me, "use_auto_smooth"):
        me.use_auto_smooth = False
    me.update()

    # 5. Clean single material slot (zero stale triple-nested embedded image paths!)
    assign_clean_material_slot(piece, stem)

    # 6. Clean analytical 4-bone smoothstep weights
    assign_clean_glove_weights(piece, arm, canon["wrist_x"])

    # 7. Export with exact canonical FBX_SCALE_UNITS
    bpy.context.scene.frame_set(1)
    bpy.ops.object.select_all(action="DESELECT")
    arm.select_set(True)
    piece.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.export_scene.fbx(filepath=out_fbx, **FBX_EXPORT_OPTS)

    # Safety: confirm .fbx.meta is byte-identical
    if meta_bytes_before is not None and open(meta_path, "rb").read() != meta_bytes_before:
        raise RuntimeError(f"META FILE CHANGED UNEXPECTEDLY: {meta_path}")

    # 8. Mandatory binary FBX scale check + full Blender re-import verification
    scale_info = verify_binary_fbx_scale(out_fbx)
    ver_info = verify_reimported_glove_fbx(out_fbx, spec, canon)

    rec = {
        "key": out_name,
        "commit": spec["commit"],
        "tier": spec["tier"],
        "mirror_y": spec["mirror_y"],
        "conform": conform_info,
        "pushed_R": pushed_R,
        "scale": scale_info,
        "verify": ver_info,
    }
    print(
        f"REBUILT_OK {out_name:34s} [{spec['tier']}|mirY={int(spec['mirror_y'])}|yaw={conform_info['dyaw_deg']:+5.1f}°] "
        f"cuff_dY={ver_info['cuff_dy_mm']:+5.1f}mm hand_dY={ver_info['hand_dy_mm']:+5.1f}mm "
        f"tip_skin={ver_info['tip_skin_mm']:+5.1f}mm palm={ver_info['palm_w_cm']:4.1f}x{ver_info['palm_h_cm']:3.1f}cm "
        f"cuff={ver_info['cuff_w_cm']:4.1f}x{ver_info['cuff_h_cm']:4.1f}cm "
        f"inf={ver_info['avg_inf']:.2f}(max={ver_info['max_inf']}) faB={ver_info['faB_in_fingers']} haC={ver_info['haC_in_cuff']} "
        f"bnd={ver_info['bnd']} nm={ver_info['nm']} push={conform_info['pushed_L']}/{pushed_R} "
        f"u={scale_info['unit']:.0f} arm={scale_info['arm_s']:.5f} tl={scale_info['tl_max']:.5f}"
    )
    return rec


def main() -> None:
    argv = sys.argv[sys.argv.index("--") + 1 :] if "--" in sys.argv else []
    p = argparse.ArgumentParser()
    p.add_argument("--scratch-dir", default=DEFAULT_SCRATCH_DIR)
    p.add_argument("--skip-avatar-metrics", action="store_true")
    args = p.parse_args(argv)

    os.makedirs(args.scratch_dir, exist_ok=True)
    report: Dict[str, Any] = {"canons": {}, "gloves": {}}

    with tempfile.TemporaryDirectory(prefix="pd_glv_src_") as tmp_dir:
        src_map = {s["stem"]: extract_pristine_source(s, tmp_dir) for s in GLOVE_SPECS}

        for gender in ("M", "F"):
            canon = extract_canonical_avatar_data(gender)
            print(
                f"=== CANON {canon['avatar_name']} wrist_x={canon['wrist_x']:.4f} skin_tip_x={canon['skin_tip_x']:.4f} "
                f"x_cuff={canon['x_cuff']:.4f} x_tip={canon['x_tip']:.4f} yaw={math.degrees(canon['arm_yaw']):+.1f}° "
                f"disc_L_x={[round(v,4) for v in canon['disc_L_x']]} (n={canon['disc_L_count']}) ==="
            )
            report["canons"][gender] = {
                "avatar_name": canon["avatar_name"],
                "wrist_x": round(canon["wrist_x"], 5),
                "mid4_tail_x": round(canon["mid4_tail_x"], 5),
                "skin_tip_x": round(canon["skin_tip_x"], 5),
                "x_cuff": round(canon["x_cuff"], 5),
                "x_tip": round(canon["x_tip"], 5),
                "arm_yaw_deg": round(math.degrees(canon["arm_yaw"]), 2),
                "disc_L_x": [round(v, 5) for v in canon["disc_L_x"]],
                "disc_L_count": canon["disc_L_count"],
                "cuff_cy_L": round(canon["cuff_cy_L"], 5),
                "hand_cy_L": round(canon["hand_cy_L"], 5),
            }
            for spec in GLOVE_SPECS:
                rec = rebuild_one(spec, gender, canon, src_map[spec["stem"]])
                report["gloves"][rec["key"]] = rec

    report_path = os.path.join(args.scratch_dir, "gloves_rebuild_after_report.json")
    with open(report_path, "w") as wf:
        json.dump(report, wf, indent=2)
    print(f"WROTE_REPORT {report_path} (18/18 PASSED!)")

    if not args.skip_avatar_metrics:
        metrics_path = os.path.join(args.scratch_dir, "per_avatar_glove_metrics.json")
        measure_all_14_avatars(metrics_path)


if __name__ == "__main__":
    main()
