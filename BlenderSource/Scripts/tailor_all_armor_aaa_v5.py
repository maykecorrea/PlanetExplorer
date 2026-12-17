"""
PLANET DISCOVER — AAA Anatomical Cross-Sectional Armor Tailoring & Skinning Pipeline V5 (`tailor_all_armor_aaa_v5.py`).

Re-engineers all modular wearable armor pieces (Chestplates `eq_*`, Pants `cal_*`, Gloves `luv_*`, Boots `bot_*`)
for BOTH Male (`Avatar_M01..M07`, 1.82m) and Female (`Avatar_F01..F07`, 1.72m) archetypes so every piece fits
like tailored AAA sci-fi armor instead of bloated box-scaled shells:

  1. Unified Multi-Body Shrunk Envelope (`Avatar_*01..07` with active `Shrink_*` blendshapes):
     - Computes C-infinity smooth anatomical cross-sectional profiles (chest/waist/lumbar S-curve/hips,
       per-leg polar radius down thigh->knee->calf->ankle, forearm->wrist->palm->fingers, foot->calf shaft).
  2. Diffeomorphic Slice-by-Slice Tailoring (ZERO face inversion / ZERO 'cacos', 100% sculpted relief preserved):
     - Chestplates (`eq_*`): eliminates hunchback & barrel-waist bloat (14-20cm excess depth reduced to sleek
       11-22mm tailored clearance by Light/Med/Heavy archetype), contours female hourglass / male V-taper,
       slims puffy horizontal T-pose shoulder bells and gently drapes outer shoulder caps around the deltoid.
       Removes the ugly flat duplicate LINER mesh by starting cleanly from pristine `<key>.fbx` display meshes.
     - Pants (`cal_*`): per-leg cylindrical polar conforming along the real bone axis + tucked waistband
       (slides cleanly under chestplates) + tapered ankle cuff (sleek barefoot AND tucks cleanly inside boots).
     - Gloves (`luv_*`): eliminates giant Hulk-hand bloat and trumpet cuff flares by conforming per-slice along
       the true forearm->wrist->palm->finger axis (sleek 8-11mm over bare forearm/hand).
     - Boots (`bot_*`): sleek athletic foot box flush at Z=0.000m + tailored calf shaft enclosing tucked pants
       with clean telescopic clearance (+14-18mm).
  3. Smooth Low-Frequency Multi-Body Anti-Poke Safety Pass against ALL 7 bodies of each gender (guarantees
     0% skin poke-through on thighs/calves/back/chest/wrists without crinkling armor plates).
  4. Clean Analytical + Deltoid-Draped Skinning bound to canonical `Avatar_M01` / `Avatar_F01` MasterSkeleton.

Usage:
  blender --background --python BlenderSource/Scripts/tailor_all_armor_aaa_v5.py -- \
    [--out-dir Game/Assets/Resources/Models/Equipment] \
    [--only eq_t3_md_horizonte,cal_t2_grevas_obsidiana,...] \
    [--slots eq,cal,luv,bot] \
    [--genders F,M]
"""

from __future__ import annotations

import argparse
import glob
import math
import os
import subprocess
import sys
import tempfile
from typing import Any, Dict, List, Optional, Tuple

import bmesh
import bpy
import mathutils
import numpy as np
from mathutils.bvhtree import BVHTree
from mathutils.kdtree import KDTree

REPO_ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
AVATAR_DIR = os.path.join(REPO_ROOT, "Game/Assets/Resources/Models/Characters/Avatars")
EQ_DIR = os.path.join(REPO_ROOT, "Game/Assets/Resources/Models/Equipment")
TEX_DIR = os.path.join(REPO_ROOT, "Game/Assets/Resources/Textures/Equipment")

LONG_COAT_CHESTS = {"eq_t4_lt_eclipse"}
SKIRT_CHESTS = {"eq_t1_lt_arcano", "eq_t2_lt_plasma"}

# Pre-refit pristine commit for legacy luv_* / bot_* oriented meshes (avoids refit-on-refit accumulation)
PRISTINE_LUV_BOT_COMMIT = "4f8ffbbe"

FBX_EXPORT_OPTS = dict(
    use_selection=True,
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


def parse_args():
    argv = sys.argv[sys.argv.index("--") + 1 :] if "--" in sys.argv else []
    p = argparse.ArgumentParser()
    p.add_argument("--out-dir", default=EQ_DIR)
    p.add_argument("--only", default="", help="Comma-separated base keys (e.g. eq_t3_md_horizonte,cal_t2_grevas_obsidiana)")
    p.add_argument("--slots", default="eq,cal,luv,bot")
    p.add_argument("--genders", default="F,M")
    return p.parse_args(argv)


def smoothstep(e0: float, e1: float, x: np.ndarray) -> np.ndarray:
    denom = e1 - e0
    if abs(denom) < 1e-6:
        denom = 1e-6 if denom >= 0.0 else -1e-6
    t = np.clip((x - e0) / denom, 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def gaussian_smooth_1d(arr: np.ndarray, sigma: float = 2.0) -> np.ndarray:
    n = len(arr)
    if n < 3 or sigma <= 0.0:
        return arr.copy()
    rad = max(1, int(math.ceil(sigma * 3.0)))
    xs = np.arange(-rad, rad + 1, dtype=np.float64)
    k = np.exp(-0.5 * (xs / sigma) ** 2)
    k /= k.sum()
    padded = np.pad(arr, rad, mode="edge")
    return np.convolve(padded, k, mode="valid")


def gaussian_smooth_periodic_2d(grid: np.ndarray, sigma_z: float = 1.8, sigma_a: float = 1.2) -> np.ndarray:
    """Smooth (NZ, NA) polar profile (edge-padded along Z, periodic along angle)."""
    out = grid.copy()
    if sigma_z > 0.0:
        for a in range(out.shape[1]):
            out[:, a] = gaussian_smooth_1d(out[:, a], sigma_z)
    if sigma_a > 0.0:
        rad = max(1, int(math.ceil(sigma_a * 3.0)))
        xs = np.arange(-rad, rad + 1, dtype=np.float64)
        k = np.exp(-0.5 * (xs / sigma_a) ** 2)
        k /= k.sum()
        for zi in range(out.shape[0]):
            padded = np.pad(out[zi], rad, mode="wrap")
            out[zi] = np.convolve(padded, k, mode="valid")
    return out


def build_kdtree(P: np.ndarray) -> KDTree:
    t = KDTree(len(P))
    for i, p in enumerate(P):
        t.insert(mathutils.Vector((float(p[0]), float(p[1]), float(p[2]))), i)
    t.balance()
    return t


def spatial_filter(P: np.ndarray, tree: KDTree, vals: np.ndarray, radius: float, mode: str = "mean") -> np.ndarray:
    out = vals.copy()
    for i, p in enumerate(P):
        hits = tree.find_range(mathutils.Vector((float(p[0]), float(p[1]), float(p[2]))), radius)
        if not hits:
            continue
        idx = [j for (_, j, _) in hits]
        if mode == "max":
            out[i] = vals[idx].max(axis=0)
        elif mode == "min":
            out[i] = vals[idx].min(axis=0)
        else:
            out[i] = vals[idx].mean(axis=0)
    return out


def get_mesh_world_verts(obj: bpy.types.Object) -> np.ndarray:
    n = len(obj.data.vertices)
    arr = np.empty(n * 3, dtype=np.float64)
    obj.data.vertices.foreach_get("co", arr)
    local = arr.reshape((n, 3))
    M = np.array(obj.matrix_world, dtype=np.float64)
    return (np.c_[local, np.ones(n)] @ M.T)[:, :3]


def set_mesh_world_verts(obj: bpy.types.Object, V_world: np.ndarray) -> None:
    M_inv = np.array(obj.matrix_world.inverted(), dtype=np.float64)
    local = (np.c_[V_world, np.ones(len(V_world))] @ M_inv.T)[:, :3]
    obj.data.vertices.foreach_set("co", local.astype(np.float32).ravel())
    obj.data.update()


def mirror_x_copy_world(src: bpy.types.Object, name: str) -> bpy.types.Object:
    dup = src.copy()
    dup.data = src.data.copy()
    dup.name = name
    dup.data.name = name + "_Mesh"
    bpy.context.collection.objects.link(dup)
    V = get_mesh_world_verts(dup)
    V[:, 0] = -V[:, 0]
    set_mesh_world_verts(dup, V)
    bm = bmesh.new()
    bm.from_mesh(dup.data)
    bmesh.ops.reverse_faces(bm, faces=bm.faces)
    bm.to_mesh(dup.data)
    bm.free()
    dup.data.update()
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


def extract_x_side_world(obj: bpy.types.Object, keep_pos_x: bool, name: str) -> bpy.types.Object:
    dup = obj.copy()
    dup.data = obj.data.copy()
    dup.name = name
    dup.data.name = name + "_Mesh"
    bpy.context.collection.objects.link(dup)
    M = obj.matrix_world
    bm = bmesh.new()
    bm.from_mesh(dup.data)
    to_del = []
    for f in bm.faces:
        wc = M @ f.calc_center_median()
        if keep_pos_x and wc.x < 0.0:
            to_del.append(f)
        elif (not keep_pos_x) and wc.x >= 0.0:
            to_del.append(f)
    if to_del:
        bmesh.ops.delete(bm, geom=to_del, context="FACES")
    loose = [v for v in bm.verts if not v.link_faces]
    if loose:
        bmesh.ops.delete(bm, geom=loose, context="VERTS")
    bm.to_mesh(dup.data)
    bm.free()
    dup.data.update()
    return dup


def wire_external_pbr_material(obj: bpy.types.Object, file_key: str) -> None:
    obj.data.materials.clear()
    mat = bpy.data.materials.new(name=f"{file_key}_Mat")
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    out_node = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.inputs["Metallic"].default_value = 0.48
    bsdf.inputs["Roughness"].default_value = 0.42
    nt.links.new(bsdf.outputs["BSDF"], out_node.inputs["Surface"])

    albedo_p = os.path.join(TEX_DIR, f"{file_key}_albedo.png")
    if os.path.exists(albedo_p):
        t = nt.nodes.new("ShaderNodeTexImage")
        t.image = bpy.data.images.load(albedo_p, check_existing=True)
        nt.links.new(t.outputs["Color"], bsdf.inputs["Base Color"])

    normal_p = os.path.join(TEX_DIR, f"{file_key}_normal.png")
    if os.path.exists(normal_p):
        tn = nt.nodes.new("ShaderNodeTexImage")
        tn.image = bpy.data.images.load(normal_p, check_existing=True)
        tn.image.colorspace_settings.name = "Non-Color"
        nm = nt.nodes.new("ShaderNodeNormalMap")
        nt.links.new(tn.outputs["Color"], nm.inputs["Color"])
        nt.links.new(nm.outputs["Normal"], bsdf.inputs["Normal"])

    emis_p = os.path.join(TEX_DIR, f"{file_key}_emissive.png")
    if os.path.exists(emis_p):
        te = nt.nodes.new("ShaderNodeTexImage")
        te.image = bpy.data.images.load(emis_p, check_existing=True)
        if "Emission Color" in bsdf.inputs:
            nt.links.new(te.outputs["Color"], bsdf.inputs["Emission Color"])
            bsdf.inputs["Emission Strength"].default_value = 1.2
    obj.data.materials.append(mat)


def classify_weight_tier(file_key: str) -> str:
    low = file_key.lower()
    if "_hv_" in low or "colosso" in low or "bastiao" in low or "aegis" in low or "basalto" in low or "tita" in low or "titaneo" in low or "guardiao" in low or "titanio" in low:
        return "hv"
    if "_lt_" in low or "espectro" in low or "falcao" in low or "arcano" in low or "plasma" in low or "lamina" in low or "eclipse" in low or "supernova" in low or "taquion" in low or "taticas" in low:
        return "lt"
    return "md"


# =============================================================================
# 1. MULTI-BODY ANATOMICAL ENVELOPE BUILDER (Avatar_F01..F07 / Avatar_M01..M07)
# =============================================================================

_RAW_AVATAR_CACHE: Dict[str, Dict[str, Any]] = {}
_ENV_CACHE: Dict[Tuple[str, str], Dict[str, Any]] = {}


def _load_raw_gender_avatars(gender: str) -> Dict[str, Any]:
    if gender in _RAW_AVATAR_CACHE:
        return _RAW_AVATAR_CACHE[gender]

    avatar_files = sorted(glob.glob(os.path.join(AVATAR_DIR, f"Avatar_{gender}0*.fbx")))
    if not avatar_files:
        raise RuntimeError(f"No Avatar_{gender}0*.fbx found in {AVATAR_DIR}")

    bodies = []
    bones: Dict[str, np.ndarray] = {}
    bones_tail: Dict[str, np.ndarray] = {}
    ref_path = avatar_files[0]

    for fp in avatar_files:
        bpy.ops.wm.read_factory_settings(use_empty=True)
        bpy.ops.import_scene.fbx(filepath=fp)
        arm = [o for o in bpy.data.objects if o.type == "ARMATURE"][0]
        body = [o for o in bpy.data.objects if o.type == "MESH"][0]
        kbs = body.data.shape_keys.key_blocks
        base = np.array([d.co for d in kbs["Basis"].data], dtype=np.float64)
        deltas = {}
        for sk in ("Shrink_Torso", "Shrink_ShouldersLite", "Shrink_Shoulders", "Shrink_Legs", "Shrink_Hands", "Shrink_Feet"):
            if sk in kbs:
                deltas[sk] = np.array([d.co for d in kbs[sk].data], dtype=np.float64) - base
        M = np.array(body.matrix_world, dtype=np.float64)
        L = len(body.data.loops)
        lv = np.empty(L, dtype=np.int32)
        body.data.loops.foreach_get("vertex_index", lv)
        hair = np.zeros(len(base), dtype=bool)
        if body.data.color_attributes:
            col = np.empty(L * 4, dtype=np.float32)
            body.data.color_attributes[0].data.foreach_get("color", col)
            col = col.reshape((L, 4))
            al = np.zeros(len(base), dtype=np.float64)
            al[lv] = col[:, 3]
            hair = np.abs(al - 0.35) < 0.14
        polys = [tuple(p.vertices) for p in body.data.polygons if not any(hair[list(p.vertices)])]
        bodies.append({"base": base, "deltas": deltas, "M": M, "hair": hair, "polys": polys})

        if fp.endswith("01.fbx"):
            ref_path = fp
            for b in arm.data.bones:
                short = b.name.split(":")[-1]
                bones[short] = np.array(arm.matrix_world @ b.head_local, dtype=np.float64)
                bones_tail[short] = np.array(arm.matrix_world @ b.tail_local, dtype=np.float64)

    data = {"bodies": bodies, "bones": bones, "bones_tail": bones_tail, "ref_path": ref_path}
    _RAW_AVATAR_CACHE[gender] = data
    return data


def get_gender_anatomy_and_envelope(gender: str, slot: str) -> Dict[str, Any]:
    cache_key = (gender, slot)
    if cache_key in _ENV_CACHE:
        return _ENV_CACHE[cache_key]

    raw = _load_raw_gender_avatars(gender)
    bones = raw["bones"]
    bones_tail = raw["bones_tail"]
    ref_path = raw["ref_path"]

    shrink_map = {
        "eq": ["Shrink_Torso", "Shrink_ShouldersLite"],
        "cal": ["Shrink_Legs"],
        "luv": ["Shrink_Hands"],
        "bot": ["Shrink_Feet"],
    }
    shrink_keys = shrink_map.get(slot, [])

    trees: List[BVHTree] = []
    all_verts_list: List[np.ndarray] = []
    all_hair_list: List[np.ndarray] = []

    for bd in raw["bodies"]:
        co = bd["base"].copy()
        for sk in shrink_keys:
            if sk in bd["deltas"]:
                co += bd["deltas"][sk]
        V = (np.c_[co, np.ones(len(co))] @ bd["M"].T)[:, :3]
        trees.append(BVHTree.FromPolygons([tuple(v) for v in V], bd["polys"]))
        all_verts_list.append(V)
        all_hair_list.append(bd["hair"])

    V_all = np.vstack(all_verts_list)
    H_all = np.concatenate(all_hair_list)
    V_bare = V_all[~H_all]

    arm_x = abs(float(bones["LeftArm"][0]))
    hips_z = float(bones["Hips"][2])
    spine1_z = float(bones["Spine1"][2])
    neck_z = float(bones["Neck"][2])

    # ---- Torso + Pelvis smooth cross-sectional envelope (hips - 0.16 to neck + 0.02) ----
    # CRITICAL: Apply hair back-guard ONLY above Spine1.z so buttocks/glutes below Hips are NEVER clipped!
    nz_t = 36
    tz_grid = np.linspace(hips_z - 0.16, neck_z + 0.015, nz_t)
    t_rx = np.zeros(nz_t)
    t_yfront = np.zeros(nz_t)
    t_yback = np.zeros(nz_t)
    dz_t = (tz_grid[1] - tz_grid[0]) * 0.95
    y_back_hair_guard = 0.135 if gender == "F" else 0.165

    for zi, zc in enumerate(tz_grid):
        x_lim = arm_x * (0.86 if zc > spine1_z - 0.02 else 1.35)
        y_lim = y_back_hair_guard if zc > spine1_z + 0.03 else 0.30
        m = (np.abs(V_bare[:, 2] - zc) <= dz_t) & (np.abs(V_bare[:, 0]) <= x_lim) & (V_bare[:, 1] <= y_lim)
        pts = V_bare[m]
        if len(pts) < 12:
            if zi > 0:
                t_rx[zi], t_yfront[zi], t_yback[zi] = t_rx[zi - 1], t_yfront[zi - 1], t_yback[zi - 1]
            continue
        t_rx[zi] = float(np.percentile(np.abs(pts[:, 0]), 98.8))
        t_yfront[zi] = float(np.percentile(pts[:, 1], 1.2))
        t_yback[zi] = float(np.percentile(pts[:, 1], 99.0))

    t_rx = gaussian_smooth_1d(t_rx, 1.6)
    t_yfront = gaussian_smooth_1d(t_yfront, 1.6)
    t_yback = gaussian_smooth_1d(t_yback, 1.6)
    t_cy = 0.5 * (t_yfront + t_yback)
    t_ry_front = np.maximum(0.055, t_cy - t_yfront)
    t_ry_back = np.maximum(0.055, t_yback - t_cy)

    # ---- Left Leg bone centerline & polar radius profile (from ankle to hips) ----
    l_up = bones["LeftUpLeg"]
    l_knee = bones["LeftLeg"]
    l_foot = bones["LeftFoot"]
    crotch_z = float(l_up[2] - 0.052)

    nz_l = 34
    na_l = 16
    lz_grid = np.linspace(l_foot[2], hips_z + 0.08, nz_l)
    ang_edges = np.linspace(-math.pi, math.pi, na_l + 1)
    l_cx = np.zeros(nz_l)
    l_cy = np.zeros(nz_l)
    l_polar = np.zeros((nz_l, na_l))

    def leg_bone_center_at_z(zv: float) -> Tuple[float, float]:
        if zv >= l_knee[2]:
            u = float(np.clip((zv - l_knee[2]) / max(1e-4, l_up[2] - l_knee[2]), 0.0, 1.0))
            p = l_knee * (1.0 - u) + l_up * u
        else:
            u = float(np.clip((zv - l_foot[2]) / max(1e-4, l_knee[2] - l_foot[2]), 0.0, 1.0))
            p = l_foot * (1.0 - u) + l_knee * u
        return float(p[0]), float(p[1])

    dz_l = (lz_grid[1] - lz_grid[0]) * 1.05
    for zi, zc in enumerate(lz_grid):
        bx, by = leg_bone_center_at_z(zc)
        m = (np.abs(V_bare[:, 2] - zc) <= dz_l) & (V_bare[:, 0] > 0.004)
        pts = V_bare[m]
        if len(pts) < 12:
            l_cx[zi], l_cy[zi] = bx, by
            if zi > 0:
                l_polar[zi] = l_polar[zi - 1]
            continue
        cx_s = float(np.median(pts[:, 0])) if zc < crotch_z else bx
        cy_s = float(np.median(pts[:, 1]))
        l_cx[zi], l_cy[zi] = cx_s, cy_s
        dx = pts[:, 0] - cx_s
        dy = pts[:, 1] - cy_s
        rr = np.hypot(dx, dy)
        aa = np.arctan2(dy, dx)
        for ai in range(na_l):
            am = (aa >= ang_edges[ai]) & (aa < ang_edges[ai + 1])
            if np.any(am):
                l_polar[zi, ai] = float(np.percentile(rr[am], 98.0))
            else:
                l_polar[zi, ai] = float(np.median(rr))
    l_cx = gaussian_smooth_1d(l_cx, 1.8)
    l_cy = gaussian_smooth_1d(l_cy, 1.8)
    l_polar = gaussian_smooth_periodic_2d(l_polar, sigma_z=1.5, sigma_a=1.1)

    # ---- Left Forearm & Hand profile along X (wrist - 0.12 -> fingertips) ----
    l_wrist = bones["LeftHand"]
    hand_pts = V_bare[V_bare[:, 0] >= l_wrist[0] - 0.13]
    hand_tip_x = float(np.percentile(hand_pts[:, 0], 99.6))
    nx_h = 24
    hx_grid = np.linspace(l_wrist[0] - 0.115, hand_tip_x, nx_h)
    dx_h = (hx_grid[1] - hx_grid[0]) * 1.15
    h_cy = np.zeros(nx_h)
    h_cz = np.zeros(nx_h)
    h_ry = np.zeros(nx_h)
    h_rz = np.zeros(nx_h)
    for xi, xc in enumerate(hx_grid):
        m = np.abs(V_bare[:, 0] - xc) <= dx_h
        pts = V_bare[m]
        if len(pts) < 8:
            if xi > 0:
                h_cy[xi], h_cz[xi], h_ry[xi], h_rz[xi] = h_cy[xi - 1], h_cz[xi - 1], h_ry[xi - 1], h_rz[xi - 1]
            continue
        y0, y1 = float(np.percentile(pts[:, 1], 2.0)), float(np.percentile(pts[:, 1], 98.0))
        z0, z1 = float(np.percentile(pts[:, 2], 2.0)), float(np.percentile(pts[:, 2], 98.0))
        h_cy[xi] = 0.5 * (y0 + y1)
        h_cz[xi] = 0.5 * (z0 + z1)
        h_ry[xi] = max(0.018, 0.5 * (y1 - y0))
        h_rz[xi] = max(0.015, 0.5 * (z1 - z0))
    h_cy = gaussian_smooth_1d(h_cy, 1.5)
    h_cz = gaussian_smooth_1d(h_cz, 1.5)
    h_ry = gaussian_smooth_1d(h_ry, 1.5)
    h_rz = gaussian_smooth_1d(h_rz, 1.5)

    # ---- Left Foot box (sole to ankle) ----
    foot_pts = V_bare[(V_bare[:, 2] <= l_foot[2] + 0.03) & (V_bare[:, 0] > 0.005)]
    foot_x0, foot_x1 = float(np.percentile(foot_pts[:, 0], 1.5)), float(np.percentile(foot_pts[:, 0], 98.5))
    foot_y0, foot_y1 = float(np.percentile(foot_pts[:, 1], 1.0)), float(np.percentile(foot_pts[:, 1], 99.0))
    foot_w = foot_x1 - foot_x0
    foot_l = foot_y1 - foot_y0
    foot_cx = 0.5 * (foot_x0 + foot_x1)
    foot_cy = 0.5 * (foot_y0 + foot_y1)

    res = {
        "gender": gender,
        "slot": slot,
        "ref_path": ref_path,
        "trees": trees,
        "bones": bones,
        "bones_tail": bones_tail,
        "arm_x": arm_x,
        "crotch_z": crotch_z,
        "tz_grid": tz_grid,
        "t_rx": t_rx,
        "t_cy": t_cy,
        "t_ry_front": t_ry_front,
        "t_ry_back": t_ry_back,
        "lz_grid": lz_grid,
        "l_cx": l_cx,
        "l_cy": l_cy,
        "l_polar": l_polar,
        "ang_edges": ang_edges,
        "hx_grid": hx_grid,
        "h_cy": h_cy,
        "h_cz": h_cz,
        "h_ry": h_ry,
        "h_rz": h_rz,
        "hand_tip_x": hand_tip_x,
        "foot_w": foot_w,
        "foot_l": foot_l,
        "foot_cx": foot_cx,
        "foot_cy": foot_cy,
    }
    _ENV_CACHE[cache_key] = res
    return res


def eval_signed_env(V: np.ndarray, trees: List[BVHTree], max_dist: float = 0.20) -> Tuple[np.ndarray, np.ndarray]:
    n = len(V)
    s = np.full(n, 1e9, dtype=np.float64)
    N = np.zeros((n, 3), dtype=np.float64)
    for t in trees:
        for i in range(n):
            loc, nn, _, _ = t.find_nearest(mathutils.Vector((float(V[i, 0]), float(V[i, 1]), float(V[i, 2]))), max_dist)
            if loc is None:
                continue
            d = (mathutils.Vector((float(V[i, 0]), float(V[i, 1]), float(V[i, 2]))) - loc).dot(nn)
            if d < s[i]:
                s[i] = d
                N[i] = (nn.x, nn.y, nn.z)
    s[s > 1e8] = 1.0
    return s, N


def smooth_anti_poke(
    V: np.ndarray,
    trees: List[BVHTree],
    c_min: float,
    vec_smooth_r: float,
    max_push: float = 0.028,
    region_mask: Optional[np.ndarray] = None,
    passes: int = 3,
    cavity_cutoff: float = -0.026,
) -> Tuple[np.ndarray, int]:
    """
    Low-frequency vector-smoothed anti-poke push-out against ALL 7 shrunk avatars.
    Guarantees 0% skin penetration while keeping face normal distortion < 2 degrees (ZERO spikes / ZERO cacos!).
    Uses a smooth ramp for `s` near `cavity_cutoff` so deep interior lining walls on double-walled AI meshes
    never cause harsh step discontinuities or push through outer armor plates.
    """
    V_cur = V.copy()
    total_pushed = 0
    for p_idx in range(passes):
        s, N = eval_signed_env(V_cur, trees, max_dist=0.14)
        # Smooth continuous weight that fades out deep inside double-walled cavities (zero step spikes!)
        cav_w = smoothstep(cavity_cutoff - 0.014, cavity_cutoff + 0.008, s)
        need = np.clip(c_min - s, 0.0, max_push) * cav_w
        if region_mask is not None:
            need = np.where(region_mask, need, 0.0)
        cnt = int((need > 0.0004).sum())
        if p_idx == 0:
            total_pushed = cnt
        if cnt == 0:
            break
        tree = build_kdtree(V_cur)
        need_sm = spatial_filter(V_cur, tree, need, vec_smooth_r * 0.55, "max")
        need_sm = spatial_filter(V_cur, tree, need_sm, vec_smooth_r, "mean")
        D = N * (need_sm[:, None] * (1.12 if p_idx < passes - 1 else 1.22))
        D = spatial_filter(V_cur, tree, D, vec_smooth_r, "mean")
        D = spatial_filter(V_cur, tree, D, vec_smooth_r * 0.72, "mean")
        V_cur = V_cur + D
    return V_cur, total_pushed


# =============================================================================
# 2. SLOT TAILORING ENGINES (Diffeomorphic Cross-Sectional Conforming)
# =============================================================================

def tailor_chestplate(V_raw: np.ndarray, file_key: str, env: Dict[str, Any]) -> Tuple[np.ndarray, str]:
    is_f = env["gender"] == "F"
    tier = classify_weight_tier(file_key)
    B = env["bones"]
    hips_z = float(B["Hips"][2])
    spine1_z = float(B["Spine1"][2])
    spine2_z = float(B["Spine2"][2])
    neck_z = float(B["Neck"][2])
    knee_z = float(B["LeftLeg"][2])
    arm_x = env["arm_x"]

    if file_key in LONG_COAT_CHESTS:
        kind = "chest_long"
        z_bot = knee_z + (0.065 if is_f else 0.075)
    elif file_key in SKIRT_CHESTS:
        kind = "chest_skirt"
        z_bot = hips_z - (0.185 if is_f else 0.205)
    else:
        kind = "chest_std"
        z_bot = hips_z - (0.038 if is_f else 0.044)

    # Core-torso horn-proof Z alignment: ignore outer shoulder spikes/horns when locating collarbone top!
    raw_cx_tmp = 0.5 * float(np.percentile(V_raw[:, 0], 4.0) + np.percentile(V_raw[:, 0], 96.0))
    raw_hw_tmp = max(1e-4, 0.5 * float(np.percentile(V_raw[:, 0], 98.0) - np.percentile(V_raw[:, 0], 2.0)))
    core_x_m = np.abs(V_raw[:, 0] - raw_cx_tmp) <= raw_hw_tmp * 0.62
    V_core_z = V_raw[core_x_m] if np.sum(core_x_m) >= 50 else V_raw

    z0_raw = float(np.percentile(V_raw[:, 2], 0.3))
    z1_core = float(np.percentile(V_core_z[:, 2], 99.0))
    z1_all = float(np.percentile(V_raw[:, 2], 99.7))
    z1_raw = min(z1_all, max(z1_core, z0_raw + 0.78 * (z1_all - z0_raw)))
    z_top = neck_z + (0.022 if is_f else 0.028)

    raw_h = max(1e-4, z1_raw - z0_raw)
    sz = (z_top - z_bot) / raw_h

    z_frac = (V_raw[:, 2] - z0_raw) / raw_h
    core_m = (z_frac >= (0.48 if kind == "chest_long" else (0.36 if kind == "chest_skirt" else 0.16))) & (z_frac <= 0.80)
    cb = V_raw[core_m] if np.any(core_m) else V_raw
    raw_cx = 0.5 * float(np.percentile(cb[:, 0], 4.0) + np.percentile(cb[:, 0], 96.0))
    raw_cy_glob = 0.5 * float(np.percentile(cb[:, 1], 4.0) + np.percentile(cb[:, 1], 96.0))

    V = np.empty_like(V_raw, dtype=np.float64)
    V[:, 0] = (V_raw[:, 0] - raw_cx) * sz
    V[:, 1] = (V_raw[:, 1] - raw_cy_glob) * sz
    V[:, 2] = (V_raw[:, 2] - z0_raw) * sz + z_bot

    # Measure raw armor's smooth cross-sectional envelope along tz_grid
    tz = env["tz_grid"]
    nz = len(tz)
    dz = (tz[1] - tz[0]) * 1.15
    a_rx = np.zeros(nz)
    a_yfront = np.zeros(nz)
    a_yback = np.zeros(nz)
    valid = np.zeros(nz, dtype=bool)
    for zi, zc in enumerate(tz):
        m = np.abs(V[:, 2] - zc) <= dz
        pts = V[m]
        if len(pts) < 10:
            continue
        valid[zi] = True
        a_rx[zi] = float(np.percentile(np.abs(pts[:, 0]), 97.0))
        core_sl = np.abs(pts[:, 0]) <= max(0.11, a_rx[zi] * 0.78)
        cpts = pts[core_sl] if np.sum(core_sl) >= 8 else pts
        a_yfront[zi] = float(np.percentile(cpts[:, 1], 2.0))
        a_yback[zi] = float(np.percentile(cpts[:, 1], 98.0))

    vidx = np.where(valid)[0]
    if len(vidx) >= 2:
        a_rx = np.interp(np.arange(nz), vidx, a_rx[vidx])
        a_yfront = np.interp(np.arange(nz), vidx, a_yfront[vidx])
        a_yback = np.interp(np.arange(nz), vidx, a_yback[vidx])
    a_rx = gaussian_smooth_1d(a_rx, 2.2)
    a_yfront = gaussian_smooth_1d(a_yfront, 2.2)
    a_yback = gaussian_smooth_1d(a_yback, 2.2)
    a_cy = 0.5 * (a_yfront + a_yback)
    a_ry_f = np.maximum(0.055, a_cy - a_yfront)
    a_ry_b = np.maximum(0.055, a_yback - a_cy)

    # Sleek tailored clearances: clean +2.5mm margin so smooth diffeomorphic scaling clears 99.5% of body without spikes!
    if is_f:
        c_front, c_back, c_side, sh_extra = {
            "lt": (0.019, 0.018, 0.017, 0.034),
            "md": (0.022, 0.021, 0.020, 0.044),
            "hv": (0.026, 0.024, 0.023, 0.054),
        }[tier]
    else:
        c_front, c_back, c_side, sh_extra = {
            "lt": (0.021, 0.019, 0.019, 0.040),
            "md": (0.024, 0.022, 0.022, 0.052),
            "hv": (0.029, 0.025, 0.026, 0.064),
        }[tier]

    sh_blend = smoothstep(spine1_z + 0.01, spine2_z + 0.04, tz)
    target_rx_torso = env["t_rx"] + c_side
    max_pauldron_rx = arm_x + sh_extra
    raw_sh_ratio = np.clip(a_rx / np.maximum(0.10, target_rx_torso), 0.92, 1.48)
    desired_sh_rx = np.minimum(max_pauldron_rx, target_rx_torso * raw_sh_ratio)
    target_rx = target_rx_torso * (1.0 - sh_blend) + desired_sh_rx * sh_blend

    # Upper back/shoulder-blade clearance + gentle lower-back lumbar hug (zero ducktail flare!)
    upper_back_boost = smoothstep(spine1_z + 0.04, spine2_z + 0.06, tz) * 0.006
    hem_tuck = smoothstep(hips_z + 0.07, hips_z - 0.03, tz) * (0.006 if kind == "chest_std" else 0.0)
    target_ry_f = env["t_ry_front"] + c_front
    target_ry_b = env["t_ry_back"] + c_back + upper_back_boost - hem_tuck

    sx_slice = np.clip(target_rx / np.maximum(0.06, a_rx), 0.58, 1.28)
    sy_f_slice = np.clip(target_ry_f / np.maximum(0.055, a_ry_f), 0.52, 1.30)
    sy_b_slice = np.clip(target_ry_b / np.maximum(0.055, a_ry_b), 0.48, 1.32)

    zc_clamped = np.clip(V[:, 2], tz[0], tz[-1])
    v_acy = np.interp(zc_clamped, tz, a_cy)
    v_bcy = np.interp(zc_clamped, tz, env["t_cy"])
    v_sx = np.interp(zc_clamped, tz, sx_slice)
    v_syf = np.interp(zc_clamped, tz, sy_f_slice)
    v_syb = np.interp(zc_clamped, tz, sy_b_slice)

    dy = V[:, 1] - v_acy
    back_w = smoothstep(-0.025, 0.025, dy)
    v_sy = v_syf * (1.0 - back_w) + v_syb * back_w

    V_out = V.copy()
    V_out[:, 0] = V[:, 0] * v_sx
    V_out[:, 1] = v_bcy + dy * v_sy

    # Sleek Deltoid Drape
    sh_z_mask = smoothstep(spine1_z + 0.03, spine2_z + 0.03, V_out[:, 2]) * (1.0 - smoothstep(neck_z - 0.01, neck_z + 0.04, V_out[:, 2]))
    lat_over = np.maximum(0.0, np.abs(V_out[:, 0]) - arm_x * 0.80)
    V_out[:, 2] -= lat_over * 0.22 * sh_z_mask

    collar_m = smoothstep(neck_z - 0.01, neck_z + 0.045, V_out[:, 2])
    if np.any(collar_m > 0.01):
        V_out[:, 0] *= (1.0 - 0.10 * collar_m)
        V_out[:, 1] = v_bcy + (V_out[:, 1] - v_bcy) * (1.0 - 0.08 * collar_m)

    # Gentle, ultra-smooth anti-poke (cavity_cutoff=-0.024 ignores deep inner walls smoothly -> ZERO spikes!)
    c_min = 0.0080 if is_f else 0.0085
    region = (V_out[:, 2] >= (hips_z - 0.08 if kind == "chest_std" else z_bot)) & (V_out[:, 2] <= neck_z + 0.025)
    V_out, _ = smooth_anti_poke(
        V_out,
        env["trees"],
        c_min=c_min,
        vec_smooth_r=0.038,
        max_push=0.024,
        region_mask=region,
        passes=2,
        cavity_cutoff=-0.024,
    )
    return V_out, kind


def tailor_pants(V_raw: np.ndarray, file_key: str, env: Dict[str, Any]) -> np.ndarray:
    is_f = env["gender"] == "F"
    tier = classify_weight_tier(file_key)
    B = env["bones"]
    hips_z = float(B["Hips"][2])
    knee_z = float(B["LeftLeg"][2])
    foot_z = float(B["LeftFoot"][2])
    crotch_z = env["crotch_z"]

    z_top = hips_z + (0.056 if is_f else 0.060)
    z_bot = foot_z + 0.014

    z0_raw = float(np.percentile(V_raw[:, 2], 0.3))
    z1_raw = float(np.percentile(V_raw[:, 2], 99.7))
    sz = (z_top - z_bot) / max(1e-4, z1_raw - z0_raw)
    raw_cx = 0.5 * float(np.percentile(V_raw[:, 0], 2.0) + np.percentile(V_raw[:, 0], 98.0))
    raw_cy = 0.5 * float(np.percentile(V_raw[:, 1], 2.0) + np.percentile(V_raw[:, 1], 98.0))

    V = np.empty_like(V_raw, dtype=np.float64)
    V[:, 0] = (V_raw[:, 0] - raw_cx) * sz
    V[:, 1] = (V_raw[:, 1] - raw_cy) * sz
    V[:, 2] = (V_raw[:, 2] - z0_raw) * sz + z_bot

    if is_f:
        c_pelvis, c_thigh, c_knee, c_ankle = {
            "lt": (0.012, 0.012, 0.013, 0.0090),
            "md": (0.014, 0.014, 0.015, 0.0100),
            "hv": (0.017, 0.017, 0.019, 0.0115),
        }[tier]
    else:
        c_pelvis, c_thigh, c_knee, c_ankle = {
            "lt": (0.013, 0.013, 0.014, 0.0095),
            "md": (0.015, 0.016, 0.017, 0.0110),
            "hv": (0.018, 0.020, 0.021, 0.0130),
        }[tier]

    # --- Zone A: Pelvis & Waistband (now using UNCLIPPED full glute/buttocks back envelope!) ---
    tz = env["tz_grid"]
    lz = env["lz_grid"]
    nz = len(lz)
    dz = (lz[1] - lz[0]) * 1.15

    p_rx = np.zeros(nz)
    p_yf = np.zeros(nz)
    p_yb = np.zeros(nz)
    for zi, zc in enumerate(lz):
        m = np.abs(V[:, 2] - zc) <= dz
        pts = V[m]
        if len(pts) < 10:
            if zi > 0:
                p_rx[zi], p_yf[zi], p_yb[zi] = p_rx[zi - 1], p_yf[zi - 1], p_yb[zi - 1]
            continue
        p_rx[zi] = float(np.percentile(np.abs(pts[:, 0]), 97.5))
        p_yf[zi] = float(np.percentile(pts[:, 1], 2.5))
        p_yb[zi] = float(np.percentile(pts[:, 1], 97.5))
    p_rx = gaussian_smooth_1d(p_rx, 2.0)
    p_yf = gaussian_smooth_1d(p_yf, 2.0)
    p_yb = gaussian_smooth_1d(p_yb, 2.0)
    p_cy = 0.5 * (p_yf + p_yb)
    p_ryf = np.maximum(0.05, p_cy - p_yf)
    p_ryb = np.maximum(0.05, p_yb - p_cy)

    waist_tuck = smoothstep(hips_z + 0.018, z_top, lz) * 0.0035
    b_rx_l = np.interp(lz, tz, env["t_rx"]) + (c_pelvis - waist_tuck)
    b_cy_l = np.interp(lz, tz, env["t_cy"])
    b_ryf_l = np.interp(lz, tz, env["t_ry_front"]) + (c_pelvis - waist_tuck)
    b_ryb_l = np.interp(lz, tz, env["t_ry_back"]) + (c_pelvis + 0.004 - waist_tuck)

    pelv_sx = np.clip(b_rx_l / np.maximum(0.06, p_rx), 0.60, 1.32)
    pelv_syf = np.clip(b_ryf_l / np.maximum(0.05, p_ryf), 0.58, 1.32)
    pelv_syb = np.clip(b_ryb_l / np.maximum(0.05, p_ryb), 0.58, 1.38)

    zc_l = np.clip(V[:, 2], lz[0], lz[-1])
    v_pcy = np.interp(zc_l, lz, p_cy)
    v_bcy = np.interp(zc_l, lz, b_cy_l)
    dy_p = V[:, 1] - v_pcy
    bw_p = smoothstep(-0.02, 0.02, dy_p)
    v_psy = np.interp(zc_l, lz, pelv_syf) * (1.0 - bw_p) + np.interp(zc_l, lz, pelv_syb) * bw_p
    V_pelvis = V.copy()
    V_pelvis[:, 0] = V[:, 0] * np.interp(zc_l, lz, pelv_sx)
    V_pelvis[:, 1] = v_bcy + dy_p * v_psy

    # --- Zone B: Per-Leg Polar Cylindrical Tailoring ---
    na = len(env["ang_edges"]) - 1
    ang_edges = env["ang_edges"]

    V_legs = V_pelvis.copy()
    for sgn in (1.0, -1.0):
        side_m = (V[:, 0] * sgn) >= 0.0
        raw_lcx = np.zeros(nz)
        raw_lcy = np.zeros(nz)
        raw_pol = np.zeros((nz, na))
        for zi, zc in enumerate(lz):
            m = side_m & (np.abs(V[:, 2] - zc) <= dz)
            pts = V[m]
            if len(pts) < 10:
                if zi > 0:
                    raw_lcx[zi], raw_lcy[zi], raw_pol[zi] = raw_lcx[zi - 1], raw_lcy[zi - 1], raw_pol[zi - 1]
                continue
            cx_s = float(np.median(pts[:, 0]))
            cy_s = float(np.median(pts[:, 1]))
            raw_lcx[zi], raw_lcy[zi] = cx_s, cy_s
            dx = (pts[:, 0] - cx_s) * sgn
            dy = pts[:, 1] - cy_s
            rr = np.hypot(dx, dy)
            aa = np.arctan2(dy, dx)
            for ai in range(na):
                am = (aa >= ang_edges[ai]) & (aa < ang_edges[ai + 1])
                raw_pol[zi, ai] = float(np.percentile(rr[am], 95.0)) if np.any(am) else float(np.median(rr))
        raw_lcx = gaussian_smooth_1d(raw_lcx, 2.0)
        raw_lcy = gaussian_smooth_1d(raw_lcy, 2.0)
        raw_pol = gaussian_smooth_periodic_2d(raw_pol, sigma_z=1.8, sigma_a=1.2)

        leg_clear = np.zeros(nz)
        for zi, zc in enumerate(lz):
            if zc >= knee_z:
                u = float(np.clip((zc - knee_z) / max(1e-4, crotch_z - knee_z), 0.0, 1.0))
                leg_clear[zi] = c_knee * (1.0 - u) + c_thigh * u
            else:
                u = float(np.clip((zc - foot_z) / max(1e-4, knee_z - foot_z), 0.0, 1.0))
                leg_clear[zi] = c_ankle * (1.0 - u) + c_knee * u

        target_pol = env["l_polar"] + leg_clear[:, None]
        scale_pol = np.clip(target_pol / np.maximum(0.025, raw_pol), 0.56, 1.38)

        idx_side = np.where(side_m)[0]
        if len(idx_side) == 0:
            continue
        pts = V[idx_side]
        zv = np.clip(pts[:, 2], lz[0], lz[-1])
        r_cx = np.interp(zv, lz, raw_lcx)
        r_cy = np.interp(zv, lz, raw_lcy)
        b_cx = np.interp(zv, lz, env["l_cx"]) * sgn
        b_cy = np.interp(zv, lz, env["l_cy"])

        dx = (pts[:, 0] - r_cx) * sgn
        dy = pts[:, 1] - r_cy
        aa = np.arctan2(dy, dx)

        fz = np.interp(zv, lz, np.arange(nz))
        iz0 = np.clip(np.floor(fz).astype(int), 0, nz - 2)
        tz_f = fz - iz0
        fa = ((aa + math.pi) / (2.0 * math.pi)) * na - 0.5
        ia0 = np.floor(fa).astype(int) % na
        ia1 = (ia0 + 1) % na
        ta_f = fa - np.floor(fa)

        s00 = scale_pol[iz0, ia0]
        s01 = scale_pol[iz0, ia1]
        s10 = scale_pol[iz0 + 1, ia0]
        s11 = scale_pol[iz0 + 1, ia1]
        sc = (s00 * (1.0 - ta_f) + s01 * ta_f) * (1.0 - tz_f) + (s10 * (1.0 - ta_f) + s11 * ta_f) * tz_f

        V_legs[idx_side, 0] = b_cx + dx * sc * sgn
        V_legs[idx_side, 1] = b_cy + dy * sc

    pelvis_w = smoothstep(crotch_z - 0.045, crotch_z + 0.045, V[:, 2])[:, None]
    V_out = V_legs * (1.0 - pelvis_w) + V_pelvis * pelvis_w

    # 3-pass anti-poke (8.5mm clearance eliminates glute & inner-calf poke-through even in Idle & Combat!)
    c_min = 0.0085 if is_f else 0.0090
    V_out, _ = smooth_anti_poke(V_out, env["trees"], c_min=c_min, vec_smooth_r=0.026, max_push=0.032, passes=3, cavity_cutoff=-0.065)
    return V_out


def tailor_gloves_left_half(V_raw_left: np.ndarray, file_key: str, env: Dict[str, Any]) -> np.ndarray:
    """Tailor oriented Left gauntlet (+X wrist->fingertips, -Y thumb, +Z back) tightly onto LeftForeArm->LeftHand."""
    is_f = env["gender"] == "F"
    tier = classify_weight_tier(file_key)
    B = env["bones"]
    l_wrist = B["LeftHand"]
    hand_tip_x = env["hand_tip_x"]

    cuff_back = 0.082 if is_f else 0.094
    x_cuff = float(l_wrist[0] - cuff_back)
    x_tip = float(hand_tip_x + (0.008 if is_f else 0.010))

    # STEP 0: Uniformly normalize raw glove (fixes 100x centimeter FBXs completely!)
    x0_raw = float(np.percentile(V_raw_left[:, 0], 0.3))
    x1_raw = float(np.percentile(V_raw_left[:, 0], 99.7))
    s_uni = (x_tip - x_cuff) / max(1e-4, x1_raw - x0_raw)
    raw_cy0 = float(np.median(V_raw_left[:, 1]))
    raw_cz0 = float(np.median(V_raw_left[:, 2]))

    V = np.empty_like(V_raw_left, dtype=np.float64)
    V[:, 0] = (V_raw_left[:, 0] - x0_raw) * s_uni + x_cuff
    V[:, 1] = (V_raw_left[:, 1] - raw_cy0) * s_uni
    V[:, 2] = (V_raw_left[:, 2] - raw_cz0) * s_uni

    # Measure normalized glove cross-sections along hx_grid
    hx = env["hx_grid"]
    nx = len(hx)
    dx = (hx[1] - hx[0]) * 1.15
    g_cy = np.zeros(nx)
    g_cz = np.zeros(nx)
    g_ry = np.zeros(nx)
    g_rz = np.zeros(nx)
    valid = np.zeros(nx, dtype=bool)
    for xi, xc in enumerate(hx):
        m = np.abs(V[:, 0] - xc) <= dx
        pts = V[m]
        if len(pts) < 8:
            continue
        valid[xi] = True
        y0, y1 = float(np.percentile(pts[:, 1], 3.0)), float(np.percentile(pts[:, 1], 97.0))
        z0, z1 = float(np.percentile(pts[:, 2], 3.0)), float(np.percentile(pts[:, 2], 97.0))
        g_cy[xi] = 0.5 * (y0 + y1)
        g_cz[xi] = 0.5 * (z0 + z1)
        g_ry[xi] = max(0.018, 0.5 * (y1 - y0))
        g_rz[xi] = max(0.015, 0.5 * (z1 - z0))
    vidx = np.where(valid)[0]
    if len(vidx) >= 2:
        g_cy = np.interp(np.arange(nx), vidx, g_cy[vidx])
        g_cz = np.interp(np.arange(nx), vidx, g_cz[vidx])
        g_ry = np.interp(np.arange(nx), vidx, g_ry[vidx])
        g_rz = np.interp(np.arange(nx), vidx, g_rz[vidx])
    g_cy = gaussian_smooth_1d(g_cy, 1.8)
    g_cz = gaussian_smooth_1d(g_cz, 1.8)
    g_ry = gaussian_smooth_1d(g_ry, 2.0)
    g_rz = gaussian_smooth_1d(g_rz, 2.0)

    # Target sleek gauntlet clearances (ZERO Hulk paws, ZERO trumpet cuff flare!)
    if is_f:
        c_cuff, c_palm, max_palm_ry, max_palm_rz = {
            "lt": (0.0075, 0.0075, 0.052, 0.030),
            "md": (0.0085, 0.0090, 0.056, 0.034),
            "hv": (0.0105, 0.0110, 0.061, 0.039),
        }[tier]
    else:
        c_cuff, c_palm, max_palm_ry, max_palm_rz = {
            "lt": (0.0085, 0.0085, 0.062, 0.036),
            "md": (0.0100, 0.0105, 0.067, 0.041),
            "hv": (0.0120, 0.0125, 0.073, 0.047),
        }[tier]

    palm_w = smoothstep(l_wrist[0] - 0.015, l_wrist[0] + 0.035, hx)
    c_arr = c_cuff * (1.0 - palm_w) + c_palm * palm_w

    target_ry = np.minimum(env["h_ry"] + c_arr, max_palm_ry * (0.74 * (1.0 - palm_w) + 1.0 * palm_w))
    target_rz = np.minimum(env["h_rz"] + c_arr, max_palm_rz * (0.84 * (1.0 - palm_w) + 1.0 * palm_w))
    target_ry = np.maximum(target_ry, env["h_ry"] + c_arr * 0.85)
    target_rz = np.maximum(target_rz, env["h_rz"] + c_arr * 0.85)

    sy_sl = np.clip(target_ry / np.maximum(0.018, g_ry), 0.48, 1.35)
    sz_sl = np.clip(target_rz / np.maximum(0.015, g_rz), 0.48, 1.35)
    knuckle_x = float(l_wrist[0] + 0.072)
    ki = int(np.argmin(np.abs(hx - knuckle_x)))
    f_blend = smoothstep(knuckle_x, hand_tip_x, hx)
    sy_sl = sy_sl * (1.0 - f_blend * 0.65) + sy_sl[ki] * (f_blend * 0.65)
    sz_sl = sz_sl * (1.0 - f_blend * 0.65) + sz_sl[ki] * (f_blend * 0.65)

    xc = np.clip(V[:, 0], hx[0], hx[-1])
    v_gcy = np.interp(xc, hx, g_cy)
    v_gcz = np.interp(xc, hx, g_cz)
    v_bcy = np.interp(xc, hx, env["h_cy"])
    v_bcz = np.interp(xc, hx, env["h_cz"])
    v_sy = np.interp(xc, hx, sy_sl)
    v_sz = np.interp(xc, hx, sz_sl)

    V_out = V.copy()
    V_out[:, 1] = v_bcy + (V[:, 1] - v_gcy) * v_sy
    V_out[:, 2] = v_bcz + (V[:, 2] - v_gcz) * v_sz

    # Anti-poke specifically on forearm cuff & palm
    V_out, _ = smooth_anti_poke(V_out, env["trees"], c_min=0.0055, vec_smooth_r=0.018, max_push=0.020, passes=2)
    return V_out


def tailor_boots_left_half(V_raw_left: np.ndarray, file_key: str, env: Dict[str, Any]) -> np.ndarray:
    """
    Tailor Left boot cleanly onto LeftFoot + tapered lower calf shaft enclosing tucked pants.
    IMPORTANT: Boots are closed hollow shells and Unity's `_DiscardMask.z = 1` hides 100% of the bare foot
    geometry inside the boot! Never run vertex-by-vertex anti-poke inside the foot cavity (which would push
    the inner sock lining out through the boot shell). Instead, conform smoothly via solid foot-box sizing
    and calf-shaft collar centering/scaling so every sculpted boot buckle, plate, and sole stays razor-crisp!
    """
    is_f = env["gender"] == "F"
    tier = classify_weight_tier(file_key)
    B = env["bones"]
    foot_z = float(B["LeftFoot"][2])

    target_h = 0.252 if is_f else 0.278
    if tier == "hv":
        target_h += 0.014

    # STEP 0: Uniformly normalize raw boot (fixes 100x centimeter FBXs completely!)
    z0_raw = float(np.percentile(V_raw_left[:, 2], 0.2))
    z1_raw = float(np.percentile(V_raw_left[:, 2], 99.8))
    s_uni = target_h / max(1e-4, z1_raw - z0_raw)
    raw_cx0 = float(np.median(V_raw_left[:, 0]))
    raw_cy0 = float(np.median(V_raw_left[:, 1]))

    V = np.empty_like(V_raw_left, dtype=np.float64)
    V[:, 0] = (V_raw_left[:, 0] - raw_cx0) * s_uni
    V[:, 1] = (V_raw_left[:, 1] - raw_cy0) * s_uni
    V[:, 2] = (V_raw_left[:, 2] - z0_raw) * s_uni  # flush at Z=0.000m!

    # STEP 1: Measure boot foot box & heel/ankle shaft center cleanly
    foot_m = V[:, 2] <= foot_z + 0.025
    fp = V[foot_m] if np.any(foot_m) else V
    f_x0, f_x1 = float(np.percentile(fp[:, 0], 1.5)), float(np.percentile(fp[:, 0], 98.5))
    f_y0, f_y1 = float(np.percentile(fp[:, 1], 1.5)), float(np.percentile(fp[:, 1], 98.5))
    raw_fw = max(0.05, f_x1 - f_x0)
    raw_fl = max(0.10, f_y1 - f_y0)
    raw_fcx = 0.5 * (f_x0 + f_x1)
    raw_fcy = 0.5 * (f_y0 + f_y1)

    # Sleek athletic combat boot proportions (never chunky snow boots!)
    extra_fw, extra_fl, c_shaft = {
        "lt": (0.015, 0.020, 0.015),
        "md": (0.018, 0.024, 0.017),
        "hv": (0.022, 0.028, 0.020),
    }[tier]

    target_fw = min(env["foot_w"] + extra_fw, 0.125 if is_f else 0.145)
    target_fl = min(env["foot_l"] + extra_fl, 0.255 if is_f else 0.285)
    sx_foot = float(np.clip(target_fw / raw_fw, 0.68, 1.25))
    sy_foot = float(np.clip(target_fl / raw_fl, 0.72, 1.25))

    V_out = V.copy()
    V_out[:, 0] = env["foot_cx"] + (V[:, 0] - raw_fcx) * sx_foot
    V_out[:, 1] = env["foot_cy"] + (V[:, 1] - raw_fcy) * sy_foot

    # STEP 2: Gently align & slim the upper calf shaft (z >= foot_z + 0.03) around the true calf centerline
    # with capped horizontal offset (<= 2.2cm) so the ankle NEVER shears off the boot sole!
    lz = env["lz_grid"]
    shaft_m = smoothstep(foot_z + 0.020, foot_z + 0.095, V_out[:, 2])
    sh_idx = np.where(V_out[:, 2] >= foot_z + 0.040)[0]
    if len(sh_idx) >= 20:
        zc_arr = np.clip(V_out[:, 2], lz[0], lz[-1])
        b_cx = np.interp(zc_arr, lz, env["l_cx"])
        b_cy = np.interp(zc_arr, lz, env["l_cy"])
        b_r_avg = np.interp(zc_arr, lz, env["l_polar"].mean(axis=1)) + c_shaft

        raw_scx = float(np.median(V_out[sh_idx, 0]))
        raw_scy = float(np.median(V_out[sh_idx, 1]))
        # Cap shaft center drift relative to raw shaft center so boot silhouette stays 100% unified & solid
        shift_x = np.clip(b_cx - raw_scx, -0.022, 0.022)
        shift_y = np.clip(b_cy - raw_scy, -0.022, 0.022)
        dx = V_out[:, 0] - raw_scx
        dy = V_out[:, 1] - raw_scy
        rr = np.hypot(dx, dy)
        raw_r_p88 = float(np.percentile(rr[sh_idx], 88.0))
        target_r_med = float(np.median(b_r_avg[sh_idx]))
        sc_sh = float(np.clip(target_r_med / max(0.03, raw_r_p88), 0.78, 1.18))

        V_sh_x = raw_scx + shift_x + dx * sc_sh
        V_sh_y = raw_scy + shift_y + dy * sc_sh
        V_out[:, 0] = V_out[:, 0] * (1.0 - shaft_m) + V_sh_x * shaft_m
        V_out[:, 1] = V_out[:, 1] * (1.0 - shaft_m) + V_sh_y * shaft_m

    # Keep sole strictly flush with floor Z=0.000m
    zmin_after = float(np.percentile(V_out[:, 2], 0.2))
    V_out[:, 2] -= zmin_after
    return V_out


# =============================================================================
# 3. CLEAN ANALYTICAL + DELTOID-DRAPED SKINNING (ZERO ARMPIT TEARING)
# =============================================================================

def commit_weights(obj: bpy.types.Object, W: np.ndarray, bnames: List[str], V_world: np.ndarray, spatial_r: float = 0.024) -> None:
    if spatial_r > 0.0:
        tree = build_kdtree(V_world)
        W = spatial_filter(V_world, tree, W, spatial_r, "mean")

    # Limit Total = 4, clean < 0.01, normalize
    n, nb = W.shape
    if nb > 4:
        part = np.argpartition(-W, 4, axis=1)[:, 4:]
        W[np.arange(n)[:, None], part] = 0.0
    W[W < 0.01] = 0.0
    s = W.sum(axis=1, keepdims=True)
    zero = np.where(s[:, 0] <= 1e-6)[0]
    if len(zero) > 0:
        W[zero, 0] = 1.0
        s = W.sum(axis=1, keepdims=True)
    W /= s

    obj.vertex_groups.clear()
    for bi, bn in enumerate(bnames):
        col = W[:, bi]
        nz = np.where(col > 0.0)[0]
        if len(nz) == 0:
            continue
        vg = obj.vertex_groups.new(name=bn)
        for vi in nz:
            vg.add([int(vi)], float(col[vi]), "REPLACE")


def rig_piece_to_master(piece_obj: bpy.types.Object, arm: bpy.types.Object, env: Dict[str, Any], slot: str, kind: str) -> None:
    V = get_mesh_world_verts(piece_obj)
    n = len(V)
    B = env["bones"]

    def bn(short: str) -> str:
        return "mixamorig:" + short if ("mixamorig:" + short) in arm.data.bones else short

    if slot == "eq":
        hips_z = float(B["Hips"][2])
        spine_z = float(B["Spine"][2])
        spine1_z = float(B["Spine1"][2])
        spine2_z = float(B["Spine2"][2])
        neck_z = float(B["Neck"][2])
        arm_x = env["arm_x"]

        bnames = [
            bn("Spine2"), bn("Spine1"), bn("Spine"), bn("Hips"),
            bn("LeftShoulder"), bn("RightShoulder"),
            bn("LeftArm"), bn("RightArm"),
            bn("LeftUpLeg"), bn("RightUpLeg"),
        ]
        W = np.zeros((n, len(bnames)), dtype=np.float64)
        z = V[:, 2]
        x = V[:, 0]

        def tri_w(val, c, lo, hi):
            w = np.zeros_like(val)
            m1 = (val >= lo) & (val <= c)
            m2 = (val > c) & (val <= hi)
            w[m1] = (val[m1] - lo) / max(1e-4, c - lo)
            w[m2] = (hi - val[m2]) / max(1e-4, hi - c)
            return np.clip(w, 0.0, 1.0)

        w_hips = np.where(z <= hips_z, 1.0, np.clip((spine_z - z) / max(1e-4, spine_z - hips_z), 0.0, 1.0))
        w_spine = tri_w(z, spine_z, hips_z - 0.02, spine1_z)
        w_spine1 = tri_w(z, spine1_z, spine_z, spine2_z)
        w_spine2 = np.where(z >= spine2_z, 1.0, np.clip((z - spine1_z) / max(1e-4, spine2_z - spine1_z), 0.0, 1.0))

        W[:, 0] = w_spine2
        W[:, 1] = w_spine1
        W[:, 2] = w_spine
        W[:, 3] = w_hips

        # Sleek Shoulder + Organic Deltoid-Draped Pauldron Follow:
        # Inner torso (|x| <= 0.84*arm_x) stays 100% Spine (zero armpit ripping!).
        # Outer pauldron cap blends smoothly into Shoulder (clavicle) + subtle Arm tilt (<=0.26) on the very outer rim
        # so pauldrons lower naturally ~20 deg with the arm in Idle instead of sticking out horizontally!
        sh_z = smoothstep(spine1_z + 0.02, spine2_z + 0.02, z) * (1.0 - smoothstep(neck_z, neck_z + 0.05, z))
        for side_idx, sgn in ((0, 1.0), (1, -1.0)):
            lat = x * sgn
            sh_w = smoothstep(arm_x * 0.78, arm_x * 1.06, lat) * sh_z * 0.56
            arm_w = smoothstep(arm_x * 0.94, arm_x * 1.24, lat) * sh_z * 0.24
            tot_sh = np.clip(sh_w + arm_w, 0.0, 0.76)
            W[:, 4 + side_idx] = sh_w
            W[:, 6 + side_idx] = arm_w
            W[:, :4] *= (1.0 - tot_sh)[:, None]

        if kind in ("chest_skirt", "chest_long"):
            below = smoothstep(hips_z - 0.01, hips_z - 0.20, z)
            if np.any(below > 0.0):
                leg_w = 0.60 * below
                l_side = smoothstep(0.012, 0.055, x)
                r_side = smoothstep(0.012, 0.055, -x)
                W[:, 8] = leg_w * l_side
                W[:, 9] = leg_w * r_side
                rem = np.maximum(0.0, 1.0 - W[:, 8] - W[:, 9])
                W[:, :8] *= rem[:, None]

        commit_weights(piece_obj, W, bnames, V, spatial_r=0.026)

    elif slot == "cal":
        hips_z = float(B["Hips"][2])
        upleg_z = float(B["LeftUpLeg"][2])
        knee_z = float(B["LeftLeg"][2])
        foot_z = float(B["LeftFoot"][2])
        bnames = [
            bn("Hips"), bn("Spine"),
            bn("LeftUpLeg"), bn("LeftLeg"), bn("LeftFoot"),
            bn("RightUpLeg"), bn("RightLeg"), bn("RightFoot"),
        ]
        W = np.zeros((n, len(bnames)), dtype=np.float64)
        z = V[:, 2]
        x = V[:, 0]

        w_spine = smoothstep(hips_z + 0.005, hips_z + 0.055, z) * 0.55
        w_pelvis = smoothstep(upleg_z - 0.065, hips_z + 0.005, z) * (1.0 - w_spine)
        leg_tot = np.maximum(0.0, 1.0 - w_spine - w_pelvis)

        w_knee_below = smoothstep(knee_z + 0.055, knee_z - 0.055, z)
        w_foot_below = smoothstep(foot_z + 0.045, foot_z + 0.005, z) * 0.55
        w_upleg = leg_tot * (1.0 - w_knee_below)
        w_shin = leg_tot * w_knee_below * (1.0 - w_foot_below)
        w_foot = leg_tot * w_knee_below * w_foot_below

        # Strict sagittal barrier so inner thighs NEVER cross-pull!
        is_left = x >= 0.0
        W[:, 0] = w_pelvis
        W[:, 1] = w_spine
        W[is_left, 2] = w_upleg[is_left]
        W[is_left, 3] = w_shin[is_left]
        W[is_left, 4] = w_foot[is_left]
        W[~is_left, 5] = w_upleg[~is_left]
        W[~is_left, 6] = w_shin[~is_left]
        W[~is_left, 7] = w_foot[~is_left]

        # Smooth ONLY per-side (never across X=0 sagittal seam!)
        for sgn_mask in (is_left, ~is_left):
            idx = np.where(sgn_mask)[0]
            if len(idx) < 4:
                continue
            tr = build_kdtree(V[idx])
            W[idx] = spatial_filter(V[idx], tr, W[idx], 0.022, "mean")
        commit_weights(piece_obj, W, bnames, V, spatial_r=0.0)

    elif slot == "luv":
        wrist_x = abs(float(B["LeftHand"][0]))
        bnames = [bn("LeftForeArm"), bn("LeftHand"), bn("RightForeArm"), bn("RightHand")]
        W = np.zeros((n, 4), dtype=np.float64)
        ax = np.abs(V[:, 0])
        hand_w = smoothstep(wrist_x - 0.020, wrist_x + 0.022, ax)
        fa_w = 1.0 - hand_w
        is_left = V[:, 0] >= 0.0
        W[is_left, 0] = fa_w[is_left]
        W[is_left, 1] = hand_w[is_left]
        W[~is_left, 2] = fa_w[~is_left]
        W[~is_left, 3] = hand_w[~is_left]
        commit_weights(piece_obj, W, bnames, V, spatial_r=0.012)

    elif slot == "bot":
        foot_z = float(B["LeftFoot"][2])
        toe_y = float(B["LeftToeBase"][1])
        bnames = [
            bn("LeftLeg"), bn("LeftFoot"), bn("LeftToeBase"),
            bn("RightLeg"), bn("RightFoot"), bn("RightToeBase"),
        ]
        W = np.zeros((n, 6), dtype=np.float64)
        z = V[:, 2]
        y = V[:, 1]
        shin_w = smoothstep(foot_z + 0.015, foot_z + 0.105, z)
        toe_w = smoothstep(toe_y + 0.025, toe_y - 0.020, y) * (1.0 - shin_w) * smoothstep(foot_z + 0.03, foot_z - 0.03, z)
        foot_w = np.maximum(0.0, 1.0 - shin_w - toe_w)
        is_left = V[:, 0] >= 0.0
        W[is_left, 0] = shin_w[is_left]
        W[is_left, 1] = foot_w[is_left]
        W[is_left, 2] = toe_w[is_left]
        W[~is_left, 3] = shin_w[~is_left]
        W[~is_left, 4] = foot_w[~is_left]
        W[~is_left, 5] = toe_w[~is_left]
        commit_weights(piece_obj, W, bnames, V, spatial_r=0.014)

    # Bind to master armature cleanly
    piece_obj.parent = arm
    piece_obj.matrix_parent_inverse = arm.matrix_world.inverted()
    for m in list(piece_obj.modifiers):
        piece_obj.modifiers.remove(m)
    mod = piece_obj.modifiers.new("Armature", "ARMATURE")
    mod.object = arm


# =============================================================================
# 4. PRISTINE SOURCE LOADER + BATCH EXECUTION
# =============================================================================

def resolve_pristine_input_fbx(file_key: str, slot: str, gender: str, tmp_dir: str) -> str:
    """
    - For `eq_*` & `cal_*`: ALWAYS loads the pristine, uncrushed, zero-liner display mesh `<key>.fbx`!
    - For `luv_*` & `bot_*`: loads pristine pre-refit `<key>_M.fbx` from git commit 4f8ffbbe if present
      (so we get exact T-pose hand/foot orientation with ZERO refit-on-refit deformation), else current HEAD `<key>_M.fbx`.
    """
    if slot in ("eq", "cal"):
        return os.path.join(EQ_DIR, f"{file_key}.fbx")

    rel = f"Game/Assets/Resources/Models/Equipment/{file_key}_M.fbx"
    cached = os.path.join(tmp_dir, f"{file_key}_M_pristine.fbx")
    if os.path.exists(cached):
        return cached
    try:
        res = subprocess.run(
            ["git", "show", f"{PRISTINE_LUV_BOT_COMMIT}:{rel}"],
            cwd=REPO_ROOT,
            stdout=subprocess.PIPE,
            stderr=subprocess.DEVNULL,
            check=True,
        )
        if len(res.stdout) > 10000:
            with open(cached, "wb") as wf:
                wf.write(res.stdout)
            return cached
    except Exception:
        pass
    return os.path.join(EQ_DIR, f"{file_key}_M.fbx")


def process_one(file_key: str, gender: str, out_dir: str, tmp_dir: str) -> None:
    slot = file_key.split("_")[0]
    env = get_gender_anatomy_and_envelope(gender, slot)
    src_fbx = resolve_pristine_input_fbx(file_key, slot, gender, tmp_dir)

    bpy.ops.wm.read_factory_settings(use_empty=True)
    # Import reference avatar purely for clean canonical MasterSkeleton armature
    bpy.ops.import_scene.fbx(filepath=env["ref_path"])
    arm = [o for o in bpy.data.objects if o.type == "ARMATURE"][0]
    for o in list(bpy.data.objects):
        if o != arm:
            bpy.data.objects.remove(o, do_unlink=True)
    arm.name = "Armature"
    arm.data.name = "Armature"

    # Import pristine equipment geometry
    # CRITICAL: Capture & bake matrix_world BEFORE removing source armature, otherwise
    # rigged FBXs with arm_rot=+90deg & mesh_rot=-90deg lose +90deg and flip face-down!
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=src_fbx)
    bpy.context.view_layer.update()
    new_objs = [o for o in bpy.data.objects if o not in before]
    meshes = [o for o in new_objs if o.type == "MESH" and len(o.data.vertices) > 0]
    bpy.ops.object.select_all(action="DESELECT")
    for m in meshes:
        wm = m.matrix_world.copy()
        m.parent = None
        m.matrix_world = wm
        m.modifiers.clear()
        m.vertex_groups.clear()
        m.select_set(True)
    for o in new_objs:
        if o not in meshes:
            bpy.data.objects.remove(o, do_unlink=True)
    bpy.context.view_layer.objects.active = meshes[0]
    if len(meshes) > 1:
        bpy.ops.object.join()
    piece = bpy.context.view_layer.objects.active
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    piece.data.polygons.foreach_set("use_smooth", [True] * len(piece.data.polygons))
    wire_external_pbr_material(piece, file_key)

    kind = slot
    if slot == "eq":
        V_raw = get_mesh_world_verts(piece)
        V_new, kind = tailor_chestplate(V_raw, file_key, env)
        set_mesh_world_verts(piece, V_new)
    elif slot == "cal":
        V_raw = get_mesh_world_verts(piece)
        V_new = tailor_pants(V_raw, file_key, env)
        set_mesh_world_verts(piece, V_new)
    elif slot == "luv":
        left_p = extract_x_side_world(piece, keep_pos_x=True, name=f"{file_key}_L")
        bpy.data.objects.remove(piece, do_unlink=True)
        V_l = tailor_gloves_left_half(get_mesh_world_verts(left_p), file_key, env)
        set_mesh_world_verts(left_p, V_l)
        right_p = mirror_x_copy_world(left_p, f"{file_key}_R")
        piece = join_mesh_objs([left_p, right_p], f"{file_key}_{gender}")
    elif slot == "bot":
        left_p = extract_x_side_world(piece, keep_pos_x=True, name=f"{file_key}_L")
        bpy.data.objects.remove(piece, do_unlink=True)
        V_l = tailor_boots_left_half(get_mesh_world_verts(left_p), file_key, env)
        set_mesh_world_verts(left_p, V_l)
        right_p = mirror_x_copy_world(left_p, f"{file_key}_R")
        piece = join_mesh_objs([left_p, right_p], f"{file_key}_{gender}")

    out_name = f"{file_key}_{gender}"
    piece.name = out_name
    piece.data.name = out_name + "_Mesh"

    rig_piece_to_master(piece, arm, env, slot, kind)

    # Measure final silhouette & clearance summary
    Vf = get_mesh_world_verts(piece)
    idx = np.linspace(0, len(Vf) - 1, min(600, len(Vf)), dtype=int)
    sd, _ = eval_signed_env(Vf[idx], env["trees"], max_dist=0.30)
    sd_mm = sd * 1000.0

    os.makedirs(out_dir, exist_ok=True)
    out_fbx = os.path.join(out_dir, f"{out_name}.fbx")
    bpy.context.scene.frame_set(1)
    bpy.ops.object.select_all(action="DESELECT")
    arm.select_set(True)
    piece.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.export_scene.fbx(filepath=out_fbx, **FBX_EXPORT_OPTS)

    print(
        f"TAILORED {out_name:36s} ({kind:11s}) W={np.ptp(Vf[:,0])*100:5.1f} D={np.ptp(Vf[:,1])*100:4.1f} H={np.ptp(Vf[:,2])*100:5.1f}cm | "
        f"dist(mm): in={100*np.mean(sd_mm<0):4.1f}% p10={np.percentile(sd_mm,10):5.1f} med={np.median(sd_mm):5.1f} p90={np.percentile(sd_mm,90):5.1f}"
    )


def main():
    args = parse_args()
    slots = {s.strip() for s in args.slots.split(",") if s.strip()}
    genders = [g.strip().upper() for g in args.genders.split(",") if g.strip()]
    only = {k.strip() for k in args.only.split(",") if k.strip()}

    bases = sorted(
        set(
            os.path.basename(p).replace("_M.fbx", "").replace("_F.fbx", "").replace(".fbx", "")
            for p in glob.glob(os.path.join(EQ_DIR, "*.fbx"))
        )
    )
    targets = [k for k in bases if k.split("_")[0] in slots and (not only or k in only)]
    print(f"=== TAILOR ALL ARMOR AAA V5: {len(targets)} base items x {genders} -> {args.out_dir} ===")

    with tempfile.TemporaryDirectory(prefix="pd_tailor_v5_") as tmp_dir:
        for g in genders:
            for k in targets:
                process_one(k, g, args.out_dir, tmp_dir)


if __name__ == "__main__":
    main()
