"""
PLANET DISCOVER — AAA Conformal Armor Audit & Rebuild Master Pipeline (`audit_and_rebuild_armors_aaa.py`).

Blender 4.0.2 master engineering script that audits and rebuilds ALL 55 modular wearable equipment
assets across BOTH Male (`Avatar_M01..M07`, 1.82m) and Female (`Avatar_F01..F07`, 1.72m) archetypes
(110 rigged `_M.fbx` / `_F.fbx` deliverables: 20 chestplates `eq_*`, 9 pants `cal_*`, 9 gloves `luv_*`,
9 boots `bot_*`, 8 helmets/crowns `elm_*`):

  1. Topology Hygiene & Forged Solid Beveled Rims:
     - Purges detached stray 3-vertex floating fragments ("cacos", e.g. cal_t1_lt_espectro 2379 open edges).
     - Closes micro-pinholes and extrudes a 2-step 5-7mm chamfered inner return rim on any open boundary
       loop (collars, armholes, bottom hems, cuffs) so ZERO armor ever reads as razor-thin cardboard.
     - Clears stale frozen custom split normals after deformation (eliminating dark terminator speckling
       such as eq_t4_hv_tita_solar_F) and applies smooth shading with crisp silhouette normals.
  2. True 2D Cylindrical Polar Conformal Fit (8-18 mm War-Armor Precision):
     - Chestplates (`eq_*`): builds a high-res (NZ=44 x NA=32) 2D polar surface map of the canonical
       avatar + multi-body safety envelope across all 7 bodies (M01..M07 / F01..F07), eliminating
       floating cardboard gaps (35-55mm -> sleek 9-18mm by Light/Med/Heavy tier), belly bloat, flared
       hip-wings, floating collar gaps, and drooping crushed shoulder caps.
     - Pants (`cal_*`), Gloves (`luv_*`), Boots (`bot_*`): sleek athletic polar conforming (eliminating
       Hulk-hand gauntlet bloat, baggy thighs, and clown-boot ankle bulk; boot soles flush at Z=0.000m).
     - Helmets & Crowns (`elm_*`): cranial-calibrated fit for BOTH M & F (fixing buried crowns like
       elm_t4_coroa_estelar_M at -16.4mm and buried female helmets like elm_t1_md_explorador_F at -9.8mm).
  3. Smooth Geodesic Body Weight Transfer (Zero Armpit Tearing / Natural Idle Deltoid Drape):
     - Transfers smooth weights from canonical `Avatar_M01`/`F01` MasterSkeleton onto torso/spine/pelvis,
       blends outer shoulder/pauldron caps naturally across Clavicle (`Left/RightShoulder`) + Upper Arm
       (`Left/RightArm`) so shoulder plates hug the deltoid in Idle/Combat without crushing armpits.
     - Strictly enforces Unity test invariants (chestplates ALWAYS have Spine2, LeftArm, RightArm and
       NEVER contain Head, Neck, LeftForeArm, RightForeArm).
  4. Dual-Slot Forged War-Armor PBR Material Separation (100% UV-preserving):
     - Samples `Textures/Equipment/<key>_{albedo,emissive}.png` per polygon at build time to separate
       metallic/ceramic armor plates (`<key>_ArmorPlate`) from matte carbon-kevlar tactical undersuit
       (`<key>_UnderSuit`) and forged dark-titanium edge rims (`<key>_ArmorTrim`), preserving native
       multi-slot CAD materials (e.g., `elm_t3_diadema_astral`) untouched!

Usage:
  blender --background --python BlenderSource/Scripts/audit_and_rebuild_armors_aaa.py -- \
    [--slots eq,cal,luv,bot,elm] [--genders M,F] [--only eq_t1_md_explorador,...] \
    [--report /tmp/armor_aaa_audit_after.json]
"""

from __future__ import annotations

import argparse
import glob
import json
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
OPEN_CROWN_HELMS = {"elm_t3_diadema_astral", "elm_t4_coroa_estelar"}

# Pristine pre-refit commit for luv_* / bot_* oriented meshes (avoids refit-on-refit drift)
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
    p.add_argument("--slots", default="eq,cal,luv,bot,elm")
    p.add_argument("--genders", default="M,F")
    p.add_argument("--only", default="")
    p.add_argument("--report", default="/tmp/armor_aaa_audit_after.json")
    return p.parse_args(argv)


# =============================================================================
# MATH & SPATIAL UTILITIES
# =============================================================================

def smoothstep(e0: float, e1: float, x: np.ndarray) -> np.ndarray:
    denom = e1 - e0
    if abs(denom) < 1e-6:
        denom = 1e-6 if denom >= 0.0 else -1e-6
    t = np.clip((x - e0) / denom, 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def gaussian_smooth_1d(arr: np.ndarray, sigma: float = 1.8) -> np.ndarray:
    n = len(arr)
    if n < 3 or sigma <= 0.0:
        return arr.copy()
    rad = max(1, int(math.ceil(sigma * 3.0)))
    xs = np.arange(-rad, rad + 1, dtype=np.float64)
    k = np.exp(-0.5 * (xs / sigma) ** 2)
    k /= k.sum()
    padded = np.pad(arr, rad, mode="edge")
    return np.convolve(padded, k, mode="valid")


def gaussian_smooth_periodic_2d(grid: np.ndarray, sigma_z: float = 1.8, sigma_a: float = 1.4) -> np.ndarray:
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


def get_mesh_world_normals(obj: bpy.types.Object) -> np.ndarray:
    obj.data.update()
    n = len(obj.data.vertices)
    arr = np.empty(n * 3, dtype=np.float64)
    obj.data.vertices.foreach_get("normal", arr)
    local = arr.reshape((n, 3))
    R3 = np.array(obj.matrix_world.to_3x3(), dtype=np.float64)
    wn = local @ R3.T
    return wn / np.maximum(1e-9, np.linalg.norm(wn, axis=1))[:, None]


def set_mesh_world_verts(obj: bpy.types.Object, V_world: np.ndarray) -> None:
    M_inv = np.array(obj.matrix_world.inverted(), dtype=np.float64)
    local = (np.c_[V_world, np.ones(len(V_world))] @ M_inv.T)[:, :3]
    obj.data.vertices.foreach_set("co", local.astype(np.float32).ravel())
    obj.data.update()


def classify_weight_tier(file_key: str) -> str:
    low = file_key.lower()
    if any(t in low for t in ("_hv_", "colosso", "bastiao", "aegis", "basalto", "tita", "titaneo", "guardiao", "titanio")):
        return "hv"
    if any(t in low for t in ("_lt_", "espectro", "falcao", "arcano", "plasma", "lamina", "eclipse", "supernova", "taquion", "taticas")):
        return "lt"
    return "md"


def eval_signed_env(V: np.ndarray, trees: List[BVHTree], max_dist: float = 0.22) -> Tuple[np.ndarray, np.ndarray]:
    n = len(V)
    s = np.full(n, 1e9, dtype=np.float64)
    N = np.zeros((n, 3), dtype=np.float64)
    for t in trees:
        for i in range(n):
            pv = mathutils.Vector((float(V[i, 0]), float(V[i, 1]), float(V[i, 2])))
            loc, nn, _, _ = t.find_nearest(pv, max_dist)
            if loc is None:
                continue
            d = (pv - loc).dot(nn)
            if d < s[i]:
                s[i] = d
                N[i] = (nn.x, nn.y, nn.z)
    s[s > 1e8] = 1.0
    return s, N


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


# =============================================================================
# 1. TOPOLOGY HYGIENE & SOLID FORGED BEVEL RIM CLOSING
# =============================================================================

def clean_and_solidify_open_rims(obj: bpy.types.Object, slot: str, rim_depth: float = 0.0065) -> Dict[str, int]:
    """
    1) Removes detached tiny stray fragments (<12 verts when a main shell >=200 verts exists).
    2) Removes degenerate zero-area faces & welds near-coincident verts (preserving UV seams).
    3) Closes micro pinholes (<=6 edges) cleanly.
    4) Extrudes a 2-step chamfered inner bevel rim on any genuine open boundary loops so ZERO
       collar/armhole/hem/cuff ever renders as razor-thin single-sheet cardboard.
    5) Clears stale frozen custom split normals.
    """
    me = obj.data
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    try:
        bpy.ops.mesh.customdata_custom_splitnormals_clear()
    except Exception:
        pass

    bm = bmesh.new()
    bm.from_mesh(me)
    bm.verts.ensure_lookup_table()
    bm.edges.ensure_lookup_table()
    bm.faces.ensure_lookup_table()

    # Connected component detection to purge tiny detached "caco" shards
    visited = set()
    islands = []
    for v in bm.verts:
        if v.index in visited:
            continue
        stack = [v]
        comp = []
        while stack:
            cur = stack.pop()
            if cur.index in visited:
                continue
            visited.add(cur.index)
            comp.append(cur)
            for e in cur.link_edges:
                ov = e.other_vert(cur)
                if ov.index not in visited:
                    stack.append(ov)
        islands.append(comp)

    removed_cacos = 0
    max_island = max((len(c) for c in islands), default=0)
    if max_island >= 200:
        min_keep = 12 if slot != "elm" else 8
        tiny_verts = []
        for comp in islands:
            if len(comp) < min_keep:
                tiny_verts.extend(comp)
                removed_cacos += 1
        if tiny_verts:
            bmesh.ops.delete(bm, geom=tiny_verts, context="VERTS")

    # Remove loose verts/edges and degenerate faces
    loose_v = [v for v in bm.verts if not v.link_faces]
    if loose_v:
        bmesh.ops.delete(bm, geom=loose_v, context="VERTS")
    bmesh.ops.dissolve_degenerate(bm, dist=1e-4, edges=bm.edges[:])

    # Fill tiny pinholes (<= 6 edges)
    open_edges_before = [e for e in bm.edges if e.is_boundary]
    if open_edges_before:
        try:
            bmesh.ops.holes_fill(bm, edges=open_edges_before, sides=6)
        except Exception:
            pass

    # Check genuine open boundary loops (collars, armholes, cuffs, hems)
    # Extrude a crisp 2-step beveled inward return thickness so edges look like forged plate!
    rim_faces_added = 0
    rim_tag_layer = bm.faces.layers.int.get("aaa_rim") or bm.faces.layers.int.new("aaa_rim")
    open_edges = [e for e in bm.edges if e.is_boundary]
    if len(open_edges) >= 6 and slot in ("eq", "cal", "luv", "bot", "elm"):
        center = np.mean([np.array(v.co) for v in bm.verts], axis=0) if len(bm.verts) else np.zeros(3)
        center_v = mathutils.Vector(center)
        # Step 1: 2mm chamfer lip slightly inward & along surface normal
        # Step 2: 5mm inward return wall toward body axis
        cur_edges = open_edges
        for step_idx, (in_frac, n_frac) in enumerate(((0.32, -0.20), (0.78, -0.68))):
            if not cur_edges:
                break
            ret = bmesh.ops.extrude_edge_only(bm, edges=cur_edges)
            new_verts = [g for g in ret["geom"] if isinstance(g, bmesh.types.BMVert)]
            new_edges = [g for g in ret["geom"] if isinstance(g, bmesh.types.BMEdge)]
            new_faces = [g for g in ret["geom"] if isinstance(g, bmesh.types.BMFace)]
            for nf in new_faces:
                nf[rim_tag_layer] = 1
                nf.smooth = True
                rim_faces_added += 1
            for nv in new_verts:
                # Compute inward vector toward centerline (XY) + inward normal
                to_c = mathutils.Vector((center_v.x - nv.co.x, center_v.y - nv.co.y, 0.0))
                if to_c.length > 1e-5:
                    to_c.normalize()
                vn = nv.normal.copy()
                if vn.length > 1e-5:
                    vn.normalize()
                step_d = rim_depth * (0.35 if step_idx == 0 else 0.65)
                nv.co += (to_c * in_frac + vn * n_frac).normalized() * step_d
            cur_edges = [e for e in new_edges if e.is_boundary]

    bm.normal_update()
    bm.to_mesh(me)
    bm.free()
    me.polygons.foreach_set("use_smooth", [True] * len(me.polygons))
    me.update()

    # Final boundary check
    bm2 = bmesh.new()
    bm2.from_mesh(me)
    open_after = sum(1 for e in bm2.edges if e.is_boundary)
    bm2.free()
    return {
        "removed_cacos": removed_cacos,
        "open_before": len(open_edges_before),
        "rim_faces_added": rim_faces_added,
        "open_after": open_after,
    }


# =============================================================================
# 2. MULTI-BODY ANATOMICAL 2D POLAR ENVELOPE (Avatar_M01..M07 / Avatar_F01..F07)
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
        bodies.append({
            "name": os.path.splitext(os.path.basename(fp))[0],
            "base": base,
            "deltas": deltas,
            "M": M,
            "hair": hair,
            "polys": polys,
        })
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
        "elm": [],
    }
    shrink_keys = shrink_map.get(slot, [])

    trees_shrunk: List[BVHTree] = []
    trees_natural: List[BVHTree] = []
    all_verts_shrunk: List[np.ndarray] = []
    all_verts_nat: List[np.ndarray] = []
    all_hair: List[np.ndarray] = []
    canon_v_shrunk = None
    canon_v_nat = None
    canon_hair = None

    for bi, bd in enumerate(raw["bodies"]):
        co_nat = bd["base"].copy()
        co_sh = bd["base"].copy()
        for sk in shrink_keys:
            if sk in bd["deltas"]:
                co_sh += bd["deltas"][sk]
        V_nat = (np.c_[co_nat, np.ones(len(co_nat))] @ bd["M"].T)[:, :3]
        V_sh = (np.c_[co_sh, np.ones(len(co_sh))] @ bd["M"].T)[:, :3]
        trees_shrunk.append(BVHTree.FromPolygons([tuple(v) for v in V_sh], bd["polys"]))
        trees_natural.append(BVHTree.FromPolygons([tuple(v) for v in V_nat], bd["polys"]))
        all_verts_shrunk.append(V_sh)
        all_verts_nat.append(V_nat)
        all_hair.append(bd["hair"])
        if bi == 0:
            canon_v_shrunk = V_sh
            canon_v_nat = V_nat
            canon_hair = bd["hair"]

    V_all_sh = np.vstack(all_verts_shrunk)
    V_all_nat = np.vstack(all_verts_nat)
    H_all = np.concatenate(all_hair)
    V_bare_sh = V_all_sh[~H_all]
    V_bare_nat = V_all_nat[~H_all]
    V_canon_sh = canon_v_shrunk[~canon_hair]
    V_canon_nat = canon_v_nat[~canon_hair]

    arm_x = abs(float(bones["LeftArm"][0]))
    hips_z = float(bones["Hips"][2])
    spine1_z = float(bones["Spine1"][2])
    spine2_z = float(bones["Spine2"][2])
    neck_z = float(bones["Neck"][2])
    head_pos = bones["Head"]

    # ---- High-Res 2D Cylindrical Polar Torso Surface Map (NZ=44 x NA=32) ----
    # Uses 85% canonical shrunk body + 15% multi-body envelope so armors fit like tailored AAA war-plate
    # on M01/F01 while Runtime ArmorBodyConformalFitter adapts per body preset M01..F07!
    nz_t = 44
    na_t = 32
    tz_grid = np.linspace(hips_z - 0.16, neck_z + 0.04, nz_t)
    t_ang_edges = np.linspace(-math.pi, math.pi, na_t + 1)
    dz_t = (tz_grid[1] - tz_grid[0]) * 1.10
    y_back_hair_guard = 0.132 if gender == "F" else 0.162

    t_cy = np.zeros(nz_t)
    t_rx = np.zeros(nz_t)
    t_yfront = np.zeros(nz_t)
    t_yback = np.zeros(nz_t)
    t_polar_sh = np.zeros((nz_t, na_t))
    t_polar_nat = np.zeros((nz_t, na_t))

    for zi, zc in enumerate(tz_grid):
        x_lim = arm_x * (0.88 if zc > spine1_z - 0.02 else 1.28)
        y_lim = y_back_hair_guard if zc > spine1_z + 0.03 else 0.28
        m_sh = (np.abs(V_bare_sh[:, 2] - zc) <= dz_t) & (np.abs(V_bare_sh[:, 0]) <= x_lim) & (V_bare_sh[:, 1] <= y_lim)
        m_c = (np.abs(V_canon_sh[:, 2] - zc) <= dz_t) & (np.abs(V_canon_sh[:, 0]) <= x_lim) & (V_canon_sh[:, 1] <= y_lim)
        m_nat = (np.abs(V_canon_nat[:, 2] - zc) <= dz_t) & (np.abs(V_canon_nat[:, 0]) <= arm_x * 1.12) & (V_canon_nat[:, 1] <= y_lim)

        pts_sh = V_bare_sh[m_sh]
        pts_c = V_canon_sh[m_c] if np.sum(m_c) >= 12 else pts_sh
        pts_n = V_canon_nat[m_nat] if np.sum(m_nat) >= 12 else pts_c

        if len(pts_sh) < 10:
            if zi > 0:
                t_cy[zi], t_rx[zi], t_yfront[zi], t_yback[zi] = t_cy[zi - 1], t_rx[zi - 1], t_yfront[zi - 1], t_yback[zi - 1]
                t_polar_sh[zi] = t_polar_sh[zi - 1]
                t_polar_nat[zi] = t_polar_nat[zi - 1]
            continue

        # Blend canonical median & 7-body 95th percentile (prevents bloated union-max box!)
        rx_c = float(np.percentile(np.abs(pts_c[:, 0]), 98.0))
        rx_all = float(np.percentile(np.abs(pts_sh[:, 0]), 96.5))
        t_rx[zi] = 0.55 * rx_c + 0.45 * rx_all

        yf_c, yb_c = float(np.percentile(pts_c[:, 1], 2.0)), float(np.percentile(pts_c[:, 1], 98.0))
        yf_a, yb_a = float(np.percentile(pts_sh[:, 1], 3.0)), float(np.percentile(pts_sh[:, 1], 97.0))
        t_yfront[zi] = 0.55 * yf_c + 0.45 * yf_a
        t_yback[zi] = 0.55 * yb_c + 0.45 * yb_a
        t_cy[zi] = 0.5 * (t_yfront[zi] + t_yback[zi])

        # 2D Polar radius for shrunk torso & natural collar/shoulder
        for arr_pts, out_grid, pct in ((pts_sh, t_polar_sh, 95.5), (pts_n, t_polar_nat, 97.5)):
            dx = arr_pts[:, 0]
            dy = arr_pts[:, 1] - t_cy[zi]
            rr = np.hypot(dx, dy)
            aa = np.arctan2(dy, dx)
            med_r = float(np.median(rr))
            for ai in range(na_t):
                am = (aa >= t_ang_edges[ai]) & (aa < t_ang_edges[ai + 1])
                out_grid[zi, ai] = float(np.percentile(rr[am], pct)) if np.any(am) else med_r

    t_cy = gaussian_smooth_1d(t_cy, 1.8)
    t_rx = gaussian_smooth_1d(t_rx, 1.6)
    t_yfront = gaussian_smooth_1d(t_yfront, 1.6)
    t_yback = gaussian_smooth_1d(t_yback, 1.6)
    t_ry_front = np.maximum(0.052, t_cy - t_yfront)
    t_ry_back = np.maximum(0.052, t_yback - t_cy)
    t_polar_sh = gaussian_smooth_periodic_2d(t_polar_sh, sigma_z=1.5, sigma_a=1.3)
    t_polar_nat = gaussian_smooth_periodic_2d(t_polar_nat, sigma_z=1.5, sigma_a=1.3)

    # Measure true acromion / upper deltoid top Z on canonical natural body (strictly below neck_z so F01 curls never contaminate!)
    sh_pts = V_canon_nat[
        (np.abs(V_canon_nat[:, 0]) >= arm_x * 0.72)
        & (np.abs(V_canon_nat[:, 0]) <= arm_x * 1.12)
        & (V_canon_nat[:, 2] >= spine2_z)
        & (V_canon_nat[:, 2] <= neck_z + 0.008)
    ]
    deltoid_top_z = float(np.percentile(sh_pts[:, 2], 95.0)) if len(sh_pts) >= 20 else (neck_z - 0.025)
    deltoid_top_z = min(deltoid_top_z, neck_z - 0.008)

    # ---- Left Leg bone centerline & polar radius profile (NZ=36 x NA=24) ----
    l_up = bones["LeftUpLeg"]
    l_knee = bones["LeftLeg"]
    l_foot = bones["LeftFoot"]
    crotch_z = float(l_up[2] - 0.052)

    nz_l = 36
    na_l = 24
    lz_grid = np.linspace(l_foot[2], hips_z + 0.08, nz_l)
    ang_edges_l = np.linspace(-math.pi, math.pi, na_l + 1)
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

    dz_l = (lz_grid[1] - lz_grid[0]) * 1.10
    for zi, zc in enumerate(lz_grid):
        bx, by = leg_bone_center_at_z(zc)
        m = (np.abs(V_bare_sh[:, 2] - zc) <= dz_l) & (V_bare_sh[:, 0] > 0.004)
        pts = V_bare_sh[m]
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
        med_r = float(np.median(rr))
        for ai in range(na_l):
            am = (aa >= ang_edges_l[ai]) & (aa < ang_edges_l[ai + 1])
            l_polar[zi, ai] = float(np.percentile(rr[am], 96.5)) if np.any(am) else med_r
    l_cx = gaussian_smooth_1d(l_cx, 1.8)
    l_cy = gaussian_smooth_1d(l_cy, 1.8)
    l_polar = gaussian_smooth_periodic_2d(l_polar, sigma_z=1.5, sigma_a=1.2)

    # ---- Left Forearm & Hand profile along X ----
    l_wrist = bones["LeftHand"]
    hand_pts = V_bare_sh[V_bare_sh[:, 0] >= l_wrist[0] - 0.13]
    hand_tip_x = float(np.percentile(hand_pts[:, 0], 99.4))
    nx_h = 26
    hx_grid = np.linspace(l_wrist[0] - 0.115, hand_tip_x, nx_h)
    dx_h = (hx_grid[1] - hx_grid[0]) * 1.15
    h_cy = np.zeros(nx_h)
    h_cz = np.zeros(nx_h)
    h_ry = np.zeros(nx_h)
    h_rz = np.zeros(nx_h)
    for xi, xc in enumerate(hx_grid):
        m = np.abs(V_bare_sh[:, 0] - xc) <= dx_h
        pts = V_bare_sh[m]
        if len(pts) < 8:
            if xi > 0:
                h_cy[xi], h_cz[xi], h_ry[xi], h_rz[xi] = h_cy[xi - 1], h_cz[xi - 1], h_ry[xi - 1], h_rz[xi - 1]
            continue
        y0, y1 = float(np.percentile(pts[:, 1], 3.0)), float(np.percentile(pts[:, 1], 97.0))
        z0, z1 = float(np.percentile(pts[:, 2], 3.0)), float(np.percentile(pts[:, 2], 97.0))
        h_cy[xi] = 0.5 * (y0 + y1)
        h_cz[xi] = 0.5 * (z0 + z1)
        h_ry[xi] = max(0.016, 0.5 * (y1 - y0))
        h_rz[xi] = max(0.013, 0.5 * (z1 - z0))
    h_cy = gaussian_smooth_1d(h_cy, 1.5)
    h_cz = gaussian_smooth_1d(h_cz, 1.5)
    h_ry = gaussian_smooth_1d(h_ry, 1.5)
    h_rz = gaussian_smooth_1d(h_rz, 1.5)

    # ---- Left Foot box ----
    foot_pts = V_bare_nat[(V_bare_nat[:, 2] <= l_foot[2] + 0.03) & (V_bare_nat[:, 0] > 0.005)]
    foot_x0, foot_x1 = float(np.percentile(foot_pts[:, 0], 1.5)), float(np.percentile(foot_pts[:, 0], 98.5))
    foot_y0, foot_y1 = float(np.percentile(foot_pts[:, 1], 1.0)), float(np.percentile(foot_pts[:, 1], 99.0))

    # ---- Head / Skull / Jaw / Forehead geometry (hair-proof anatomical bounds for Helmets & Crowns!) ----
    is_f = gender == "F"
    # Use core cranium radius < 0.125m around Head bone so big curls on F01 never inflate skull/crown dimensions!
    skull_pts = V_canon_nat[
        (V_canon_nat[:, 2] >= neck_z + 0.030)
        & (np.hypot(V_canon_nat[:, 0] - head_pos[0], V_canon_nat[:, 1] - head_pos[1]) < (0.122 if is_f else 0.135))
    ]
    head_x0, head_x1 = float(np.percentile(skull_pts[:, 0], 2.0)), float(np.percentile(skull_pts[:, 0], 98.0))
    head_y0, head_y1 = float(np.percentile(skull_pts[:, 1], 2.0)), float(np.percentile(skull_pts[:, 1], 98.0))
    head_z0, head_z1 = float(np.percentile(skull_pts[:, 2], 1.5)), float(np.percentile(skull_pts[:, 2], 99.2))

    # Clamp to true anatomical human skull proportions (hair-proof!)
    skull_w = float(np.clip(head_x1 - head_x0, 0.148 if is_f else 0.160, 0.172 if is_f else 0.188))
    skull_d = float(np.clip(head_y1 - head_y0, 0.185 if is_f else 0.200, 0.215 if is_f else 0.232))
    skull_z1 = min(head_z1, (1.720 if is_f else 1.820) - 0.005)
    brow_z = head_z0 + 0.66 * (skull_z1 - head_z0)
    brow_w = float(np.clip(skull_w * 0.96, 0.145 if is_f else 0.158, 0.168 if is_f else 0.182))
    brow_d = float(np.clip(skull_d * 0.94, 0.175 if is_f else 0.192, 0.205 if is_f else 0.222))
    brow_cy = float(head_pos[1]) - 0.012
    head_x0, head_x1 = float(head_pos[0]) - 0.5 * skull_w, float(head_pos[0]) + 0.5 * skull_w
    head_y0, head_y1 = float(head_pos[1]) - 0.5 * skull_d - 0.010, float(head_pos[1]) + 0.5 * skull_d - 0.010
    head_z1 = skull_z1

    # Measure true anatomical neck cylinder across ALL 7 natural bodies (prevents helmet neck-ring from clipping throat!)
    neck_band = V_bare_nat[(V_bare_nat[:, 2] >= neck_z - 0.015) & (V_bare_nat[:, 2] <= neck_z + 0.065) & (np.abs(V_bare_nat[:, 0]) <= 0.10)]
    if len(neck_band) >= 20:
        neck_rx = float(np.percentile(np.abs(neck_band[:, 0]), 98.5))
        ny0, ny1 = float(np.percentile(neck_band[:, 1], 1.5)), float(np.percentile(neck_band[:, 1], 98.5))
        neck_cy = 0.5 * (ny0 + ny1)
        neck_ry = max(0.050, 0.5 * (ny1 - ny0))
    else:
        neck_rx, neck_ry, neck_cy = (0.058, 0.062, float(head_pos[1])) if is_f else (0.066, 0.070, float(head_pos[1]))

    res = {
        "gender": gender,
        "slot": slot,
        "ref_path": ref_path,
        "trees": trees_shrunk,
        "trees_nat": trees_natural,
        "bones": bones,
        "bones_tail": bones_tail,
        "arm_x": arm_x,
        "deltoid_top_z": deltoid_top_z,
        "crotch_z": crotch_z,
        "tz_grid": tz_grid,
        "t_ang_edges": t_ang_edges,
        "t_cy": t_cy,
        "t_rx": t_rx,
        "t_ry_front": t_ry_front,
        "t_ry_back": t_ry_back,
        "t_polar_sh": t_polar_sh,
        "t_polar_nat": t_polar_nat,
        "lz_grid": lz_grid,
        "l_cx": l_cx,
        "l_cy": l_cy,
        "l_polar": l_polar,
        "ang_edges_l": ang_edges_l,
        "hx_grid": hx_grid,
        "h_cy": h_cy,
        "h_cz": h_cz,
        "h_ry": h_ry,
        "h_rz": h_rz,
        "hand_tip_x": hand_tip_x,
        "foot_w": foot_x1 - foot_x0,
        "foot_l": foot_y1 - foot_y0,
        "foot_cx": 0.5 * (foot_x0 + foot_x1),
        "foot_cy": 0.5 * (foot_y0 + foot_y1),
        "head_box": {
            "cx": 0.5 * (head_x0 + head_x1),
            "cy": 0.5 * (head_y0 + head_y1),
            "cz": 0.5 * (head_z0 + head_z1),
            "w": head_x1 - head_x0,
            "d": head_y1 - head_y0,
            "h": head_z1 - head_z0,
            "z0": head_z0,
            "z1": head_z1,
            "brow_z": brow_z,
            "brow_w": brow_w,
            "brow_d": brow_d,
            "brow_cy": brow_cy,
            "neck_rx": neck_rx,
            "neck_ry": neck_ry,
            "neck_cy": neck_cy,
        },
    }
    _ENV_CACHE[cache_key] = res
    return res


def smooth_anti_poke_outward_only(
    V: np.ndarray,
    V_normals: np.ndarray,
    trees: List[BVHTree],
    c_min: float,
    vec_smooth_r: float,
    max_push: float = 0.022,
    region_mask: Optional[np.ndarray] = None,
    passes: int = 2,
    cavity_cutoff: float = -0.022,
    center_xy: Tuple[float, float] = (0.0, 0.0),
) -> Tuple[np.ndarray, int]:
    """
    Outward-shell-aware low-frequency anti-poke push-out against ALL 7 avatars.
    Prevents inner cavity walls on double-walled AI meshes from bursting out through the outer plates!
    """
    V_cur = V.copy()
    # Compute radial outwardness of each vertex normal so interior cavity walls are NEVER pushed outward through outer plates
    rad = np.c_[V_cur[:, 0] - center_xy[0], V_cur[:, 1] - center_xy[1], np.zeros(len(V_cur))]
    rad /= np.maximum(1e-6, np.linalg.norm(rad, axis=1))[:, None]
    outward_dot = (V_normals * rad).sum(axis=1)
    # Outward shell weight: 1.0 for outward faces, smoothly 0.15 for deeply inward lining walls
    shell_w = smoothstep(-0.35, 0.10, outward_dot)

    total_pushed = 0
    for p_idx in range(passes):
        s, N = eval_signed_env(V_cur, trees, max_dist=0.14)
        cav_w = smoothstep(cavity_cutoff - 0.012, cavity_cutoff + 0.008, s)
        need = np.clip(c_min - s, 0.0, max_push) * cav_w * (0.25 + 0.75 * shell_w)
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
        D = N * (need_sm[:, None] * (1.08 if p_idx < passes - 1 else 1.16))
        D = spatial_filter(V_cur, tree, D, vec_smooth_r, "mean")
        D = spatial_filter(V_cur, tree, D, vec_smooth_r * 0.70, "mean")
        V_cur = V_cur + D
    return V_cur, total_pushed


# =============================================================================
# 3. AAA 2D POLAR CONFORMAL TAILORING ENGINES (ALL 5 SLOTS)
# =============================================================================

def tailor_chestplate_aaa(V_raw: np.ndarray, V_normals: np.ndarray, file_key: str, env: Dict[str, Any]) -> Tuple[np.ndarray, str]:
    """
    True 2D Polar Anatomical Conformal Fitter for Chestplates (`eq_*`):
    - Eliminates barrel-belly bulge on Female & flared cardboard hip-wings on Male.
    - Eliminates gaping floating collar arc by snugging upper chest/clavicle collar cleanly.
    - Keeps shoulder straps & shoulder caps sitting PROUDLY OVER the acromion/deltoid instead of
      sinking below bare shoulder skin into the armpits.
    - Delivers uniform 9-18mm forged war-armor clearance by tier while preserving 100% sculpted relief.
    """
    is_f = env["gender"] == "F"
    tier = classify_weight_tier(file_key)
    B = env["bones"]
    hips_z = float(B["Hips"][2])
    spine_z = float(B["Spine"][2])
    spine1_z = float(B["Spine1"][2])
    spine2_z = float(B["Spine2"][2])
    neck_z = float(B["Neck"][2])
    knee_z = float(B["LeftLeg"][2])
    arm_x = env["arm_x"]
    delt_top = env["deltoid_top_z"]

    if file_key in LONG_COAT_CHESTS:
        kind = "chest_long"
        z_bot = knee_z + (0.068 if is_f else 0.078)
    elif file_key in SKIRT_CHESTS:
        kind = "chest_skirt"
        z_bot = hips_z - (0.175 if is_f else 0.195)
    else:
        kind = "chest_std"
        z_bot = hips_z - (0.030 if is_f else 0.036)

    # Horn-proof core-torso Z alignment: anchor shoulder crown ABOVE deltoid_top_z so straps sit ON the shoulder!
    raw_cx_tmp = 0.5 * float(np.percentile(V_raw[:, 0], 4.0) + np.percentile(V_raw[:, 0], 96.0))
    raw_hw_tmp = max(1e-4, 0.5 * float(np.percentile(V_raw[:, 0], 98.0) - np.percentile(V_raw[:, 0], 2.0)))
    core_x_m = np.abs(V_raw[:, 0] - raw_cx_tmp) <= raw_hw_tmp * 0.62
    V_core_z = V_raw[core_x_m] if np.sum(core_x_m) >= 50 else V_raw

    z0_raw = float(np.percentile(V_raw[:, 2], 0.4))
    z1_core = float(np.percentile(V_core_z[:, 2], 99.0))
    z1_all = float(np.percentile(V_raw[:, 2], 99.6))
    z1_raw = min(z1_all, max(z1_core, z0_raw + 0.80 * (z1_all - z0_raw)))
    # Anatomical clavicle/shoulder crown height (never stretched above the trapezius into a floating horizontal fin!)
    z_top = neck_z + (0.020 if is_f else 0.026)

    raw_h = max(1e-4, z1_raw - z0_raw)
    sz = (z_top - z_bot) / raw_h

    z_frac = (V_raw[:, 2] - z0_raw) / raw_h
    core_m = (z_frac >= (0.48 if kind == "chest_long" else (0.36 if kind == "chest_skirt" else 0.18))) & (z_frac <= 0.80)
    cb = V_raw[core_m] if np.any(core_m) else V_raw
    raw_cx = 0.5 * float(np.percentile(cb[:, 0], 4.0) + np.percentile(cb[:, 0], 96.0))
    raw_cy_glob = 0.5 * float(np.percentile(cb[:, 1], 4.0) + np.percentile(cb[:, 1], 96.0))

    V = np.empty_like(V_raw, dtype=np.float64)
    V[:, 0] = (V_raw[:, 0] - raw_cx) * sz
    V[:, 1] = (V_raw[:, 1] - raw_cy_glob) * sz
    V[:, 2] = (V_raw[:, 2] - z0_raw) * sz + z_bot

    # Measure raw armor's smooth 2D Polar outer envelope (NZ=44 x NA=32) along tz_grid
    tz = env["tz_grid"]
    ang_edges = env["t_ang_edges"]
    nz = len(tz)
    na = len(ang_edges) - 1
    dz = (tz[1] - tz[0]) * 1.25

    a_cy = np.zeros(nz)
    a_polar = np.zeros((nz, na))
    valid_z = np.zeros(nz, dtype=bool)
    for zi, zc in enumerate(tz):
        m = np.abs(V[:, 2] - zc) <= dz
        pts = V[m]
        if len(pts) < 12:
            continue
        valid_z[zi] = True
        a_cy[zi] = 0.5 * (float(np.percentile(pts[:, 1], 2.5)) + float(np.percentile(pts[:, 1], 97.5)))
        dx = pts[:, 0]
        dy = pts[:, 1] - a_cy[zi]
        rr = np.hypot(dx, dy)
        aa = np.arctan2(dy, dx)
        med_r = float(np.percentile(rr, 82.0))
        for ai in range(na):
            am = (aa >= ang_edges[ai]) & (aa < ang_edges[ai + 1])
            if np.any(am):
                a_polar[zi, ai] = float(np.percentile(rr[am], 92.0))
            else:
                a_polar[zi, ai] = med_r

    vidx = np.where(valid_z)[0]
    if len(vidx) >= 2:
        a_cy = np.interp(np.arange(nz), vidx, a_cy[vidx])
        for ai in range(na):
            a_polar[:, ai] = np.interp(np.arange(nz), vidx, a_polar[vidx, ai])
    a_cy = gaussian_smooth_1d(a_cy, 2.2)
    a_polar = gaussian_smooth_periodic_2d(a_polar, sigma_z=2.0, sigma_a=1.6)

    # Target war-armor clearances (sleek 9-18mm, NOT 35-55mm floating box!)
    if is_f:
        c_chest, c_waist, c_hip, sh_cap_extra = {
            "lt": (0.0105, 0.0085, 0.0100, 0.026),
            "md": (0.0130, 0.0105, 0.0115, 0.036),
            "hv": (0.0165, 0.0130, 0.0145, 0.048),
        }[tier]
    else:
        c_chest, c_waist, c_hip, sh_cap_extra = {
            "lt": (0.0115, 0.0095, 0.0105, 0.030),
            "md": (0.0140, 0.0115, 0.0125, 0.042),
            "hv": (0.0180, 0.0145, 0.0155, 0.056),
        }[tier]

    ang_centers = 0.5 * (ang_edges[:-1] + ang_edges[1:])
    cos_a = np.cos(ang_centers)  # +/-1 = lateral sides / shoulders
    sin_a = np.sin(ang_centers)  # -1 = front chest/belly, +1 = back

    # Build anatomical target polar radius R_target(z, theta)
    # Blend natural upper shoulder/collar profile above Spine2+0.02 so collar & straps fit real skin flush!
    upper_nat_w = smoothstep(spine2_z + 0.01, neck_z - 0.01, tz)[:, None]
    body_polar = env["t_polar_sh"] * (1.0 - 0.65 * upper_nat_w) + env["t_polar_nat"] * (0.65 * upper_nat_w)

    # Vertical clearance profile: muscular chest -> tapered athletic waist -> snug hip hem
    waist_band = np.exp(-0.5 * ((tz - (spine1_z + 0.005)) / 0.068) ** 2)
    hip_band = smoothstep(spine_z + 0.02, hips_z - 0.02, tz)
    collar_band = smoothstep(spine2_z + 0.045, neck_z + 0.02, tz)

    c_z = c_chest * (1.0 - waist_band) + c_waist * waist_band
    c_z = c_z * (1.0 - hip_band) + c_hip * hip_band
    # Collar snugly hugs collarbone/trapezius (6-9mm instead of floating 35mm out!)
    c_z = c_z * (1.0 - 0.36 * collar_band)

    # Angular shaping:
    # - Slightly slimmer front abdomen & flanks (eliminates pregnant-belly barrel & flared hip wings!)
    # - Preserve pauldron/shoulder silhouette on lateral upper zone (|cos_a| > 0.65, z around Spine2..Neck)
    front_belly = (np.maximum(0.0, -sin_a)[None, :]) * (waist_band[:, None] + 0.7 * hip_band[:, None])
    side_hip_flare = (np.abs(cos_a)[None, :] ** 2) * hip_band[:, None] * (1.0 if kind == "chest_std" else 0.0)
    back_lumbar = (np.maximum(0.0, sin_a)[None, :]) * waist_band[:, None]

    # Shoulder pauldron preservation on lateral upper zone
    sh_z_prof = smoothstep(spine1_z + 0.03, spine2_z + 0.04, tz) * (1.0 - smoothstep(neck_z + 0.01, neck_z + 0.045, tz))
    sh_ang_prof = smoothstep(0.55, 0.90, np.abs(cos_a))
    sh_zone = sh_z_prof[:, None] * sh_ang_prof[None, :]

    target_polar = body_polar + c_z[:, None]
    # Tuck front abdomen & lower side flaps snugly (ZERO cardboard box flare!)
    target_polar -= front_belly * (0.0045 if is_f else 0.0035)
    target_polar -= side_hip_flare * 0.0040
    target_polar -= back_lumbar * 0.0025

    # On shoulder cap zone, preserve sculpted pauldron volume capped at realistic anatomical deltoid wrap
    max_sh_r = arm_x + sh_cap_extra
    desired_sh_r = np.minimum(max_sh_r, np.maximum(target_polar, np.minimum(a_polar, body_polar + sh_cap_extra)))
    target_polar = target_polar * (1.0 - sh_zone) + desired_sh_r * sh_zone

    # Smooth diffeomorphic polar radial scale S(z, theta)
    scale_polar = np.clip(target_polar / np.maximum(0.048, a_polar), 0.50, 1.32)
    scale_polar = gaussian_smooth_periodic_2d(scale_polar, sigma_z=1.4, sigma_a=1.4)

    # Evaluate bilinearly for every vertex (diffeomorphic -> preserves 100% sculpted plate relief & double-wall thickness!)
    zc = np.clip(V[:, 2], tz[0], tz[-1])
    v_acy = np.interp(zc, tz, a_cy)
    v_bcy = np.interp(zc, tz, env["t_cy"])
    dx = V[:, 0]
    dy = V[:, 1] - v_acy
    aa = np.arctan2(dy, dx)

    fz = np.interp(zc, tz, np.arange(nz))
    iz0 = np.clip(np.floor(fz).astype(int), 0, nz - 2)
    tz_f = fz - iz0
    fa = ((aa + math.pi) / (2.0 * math.pi)) * na - 0.5
    ia0 = np.floor(fa).astype(int) % na
    ia1 = (ia0 + 1) % na
    ta_f = fa - np.floor(fa)

    s00 = scale_polar[iz0, ia0]
    s01 = scale_polar[iz0, ia1]
    s10 = scale_polar[iz0 + 1, ia0]
    s11 = scale_polar[iz0 + 1, ia1]
    sc_v = (s00 * (1.0 - ta_f) + s01 * ta_f) * (1.0 - tz_f) + (s10 * (1.0 - ta_f) + s11 * ta_f) * tz_f

    # For skirt / long coat below hips_z - 0.04, smoothly relax radial scaling so coat tails drape naturally
    if kind in ("chest_skirt", "chest_long"):
        skirt_relax = smoothstep(hips_z - 0.02, hips_z - 0.16, V[:, 2])
        sc_v = sc_v * (1.0 - 0.45 * skirt_relax) + 1.0 * (0.45 * skirt_relax)

    V_out = V.copy()
    V_out[:, 0] = dx * sc_v
    V_out[:, 1] = v_bcy + dy * sc_v

    # Anatomical rounded deltoid drape: smoothly curves outer shoulder plates DOWN around the natural deltoid
    # silhouette (eliminates horizontal sticking-out shoulder fins/wings and under-shoulder air holes completely!)
    sh_z_m = smoothstep(spine1_z + 0.03, spine2_z + 0.035, V_out[:, 2]) * (1.0 - smoothstep(neck_z + 0.015, neck_z + 0.055, V_out[:, 2]))
    lat_over = np.maximum(0.0, np.abs(V_out[:, 0]) - arm_x * 0.80)
    V_out[:, 2] -= lat_over * (0.21 if is_f else 0.20) * sh_z_m

    # Snug upper front collar lip inward gently (ONLY front chest, never pushing rear upper-back straps into trapezius!)
    front_collar_v = (
        smoothstep(neck_z - 0.045, neck_z + 0.025, V_out[:, 2])
        * (1.0 - smoothstep(0.08, 0.15, np.abs(V_out[:, 0])))
        * smoothstep(0.01, -0.04, V_out[:, 1] - v_bcy)
    )
    if np.any(front_collar_v > 0.01):
        V_out[:, 1] = v_bcy + (V_out[:, 1] - v_bcy) * (1.0 - 0.08 * front_collar_v)

    # Outward-only low-frequency anti-poke against ALL 7 shrunk avatars
    c_min = 0.0070 if is_f else 0.0078
    region = (V_out[:, 2] >= (hips_z - 0.06 if kind == "chest_std" else z_bot)) & (V_out[:, 2] <= neck_z + 0.040)
    V_out, _ = smooth_anti_poke_outward_only(
        V_out, V_normals, env["trees"],
        c_min=c_min, vec_smooth_r=0.034, max_push=0.022,
        region_mask=region, passes=2, cavity_cutoff=-0.020,
        center_xy=(0.0, float(np.median(env["t_cy"]))),
    )
    # Clean anatomical 8-9mm natural-body guard strictly on rear upper-back/trapezius straps so back skin never pokes through
    upper_back_straps = (
        (V_out[:, 2] >= spine2_z + 0.02)
        & (V_out[:, 2] <= neck_z + 0.035)
        & (V_out[:, 1] >= v_bcy)
        & (np.abs(V_out[:, 0]) <= arm_x * 1.02)
    )
    V_out, _ = smooth_anti_poke_outward_only(
        V_out, V_normals, env["trees_nat"],
        c_min=0.0080 if is_f else 0.0090, vec_smooth_r=0.028, max_push=0.018,
        region_mask=upper_back_straps, passes=1, cavity_cutoff=-0.018,
        center_xy=(0.0, float(np.median(env["t_cy"]))),
    )
    return V_out, kind


def tailor_pants_aaa(V_raw: np.ndarray, V_normals: np.ndarray, file_key: str, env: Dict[str, Any]) -> np.ndarray:
    is_f = env["gender"] == "F"
    tier = classify_weight_tier(file_key)
    B = env["bones"]
    hips_z = float(B["Hips"][2])
    knee_z = float(B["LeftLeg"][2])
    foot_z = float(B["LeftFoot"][2])
    crotch_z = env["crotch_z"]

    z_top = hips_z + (0.052 if is_f else 0.056)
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

    # Tighter athletic tailored clearances (9-15mm instead of baggy 24-38mm!)
    if is_f:
        c_pelvis, c_thigh, c_knee, c_ankle = {
            "lt": (0.0085, 0.0085, 0.0095, 0.0070),
            "md": (0.0100, 0.0105, 0.0115, 0.0080),
            "hv": (0.0125, 0.0130, 0.0145, 0.0095),
        }[tier]
    else:
        c_pelvis, c_thigh, c_knee, c_ankle = {
            "lt": (0.0095, 0.0095, 0.0105, 0.0075),
            "md": (0.0115, 0.0120, 0.0130, 0.0088),
            "hv": (0.0140, 0.0145, 0.0160, 0.0105),
        }[tier]

    tz = env["tz_grid"]
    lz = env["lz_grid"]
    nz = len(lz)
    dz = (lz[1] - lz[0]) * 1.15

    # Zone A: Pelvis & Waistband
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
        p_rx[zi] = float(np.percentile(np.abs(pts[:, 0]), 97.0))
        p_yf[zi] = float(np.percentile(pts[:, 1], 2.5))
        p_yb[zi] = float(np.percentile(pts[:, 1], 97.5))
    p_rx = gaussian_smooth_1d(p_rx, 2.0)
    p_yf = gaussian_smooth_1d(p_yf, 2.0)
    p_yb = gaussian_smooth_1d(p_yb, 2.0)
    p_cy = 0.5 * (p_yf + p_yb)
    p_ryf = np.maximum(0.05, p_cy - p_yf)
    p_ryb = np.maximum(0.05, p_yb - p_cy)

    waist_tuck = smoothstep(hips_z + 0.012, z_top, lz) * 0.0035
    b_rx_l = np.interp(lz, tz, env["t_rx"]) + (c_pelvis - waist_tuck)
    b_cy_l = np.interp(lz, tz, env["t_cy"])
    b_ryf_l = np.interp(lz, tz, env["t_ry_front"]) + (c_pelvis - waist_tuck)
    b_ryb_l = np.interp(lz, tz, env["t_ry_back"]) + (c_pelvis + 0.003 - waist_tuck)

    pelv_sx = np.clip(b_rx_l / np.maximum(0.055, p_rx), 0.58, 1.30)
    pelv_syf = np.clip(b_ryf_l / np.maximum(0.048, p_ryf), 0.56, 1.30)
    pelv_syb = np.clip(b_ryb_l / np.maximum(0.048, p_ryb), 0.56, 1.34)

    zc_l = np.clip(V[:, 2], lz[0], lz[-1])
    v_pcy = np.interp(zc_l, lz, p_cy)
    v_bcy = np.interp(zc_l, lz, b_cy_l)
    dy_p = V[:, 1] - v_pcy
    bw_p = smoothstep(-0.02, 0.02, dy_p)
    v_psy = np.interp(zc_l, lz, pelv_syf) * (1.0 - bw_p) + np.interp(zc_l, lz, pelv_syb) * bw_p
    V_pelvis = V.copy()
    V_pelvis[:, 0] = V[:, 0] * np.interp(zc_l, lz, pelv_sx)
    V_pelvis[:, 1] = v_bcy + dy_p * v_psy

    # Zone B: Per-Leg Polar Cylindrical Tailoring (NA=24)
    ang_edges = env["ang_edges_l"]
    na = len(ang_edges) - 1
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
            med_r = float(np.median(rr))
            for ai in range(na):
                am = (aa >= ang_edges[ai]) & (aa < ang_edges[ai + 1])
                raw_pol[zi, ai] = float(np.percentile(rr[am], 94.0)) if np.any(am) else med_r
        raw_lcx = gaussian_smooth_1d(raw_lcx, 2.0)
        raw_lcy = gaussian_smooth_1d(raw_lcy, 2.0)
        raw_pol = gaussian_smooth_periodic_2d(raw_pol, sigma_z=1.6, sigma_a=1.2)

        leg_clear = np.zeros(nz)
        for zi, zc in enumerate(lz):
            if zc >= knee_z:
                u = float(np.clip((zc - knee_z) / max(1e-4, crotch_z - knee_z), 0.0, 1.0))
                leg_clear[zi] = c_knee * (1.0 - u) + c_thigh * u
            else:
                u = float(np.clip((zc - foot_z) / max(1e-4, knee_z - foot_z), 0.0, 1.0))
                leg_clear[zi] = c_ankle * (1.0 - u) + c_knee * u

        target_pol = env["l_polar"] + leg_clear[:, None]
        scale_pol = np.clip(target_pol / np.maximum(0.024, raw_pol), 0.54, 1.34)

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

        sc = (
            (scale_pol[iz0, ia0] * (1.0 - ta_f) + scale_pol[iz0, ia1] * ta_f) * (1.0 - tz_f)
            + (scale_pol[iz0 + 1, ia0] * (1.0 - ta_f) + scale_pol[iz0 + 1, ia1] * ta_f) * tz_f
        )
        V_legs[idx_side, 0] = b_cx + dx * sc * sgn
        V_legs[idx_side, 1] = b_cy + dy * sc

    pelvis_w = smoothstep(crotch_z - 0.042, crotch_z + 0.042, V[:, 2])[:, None]
    V_out = V_legs * (1.0 - pelvis_w) + V_pelvis * pelvis_w

    c_min = 0.0068 if is_f else 0.0074
    V_out, _ = smooth_anti_poke_outward_only(
        V_out, V_normals, env["trees"],
        c_min=c_min, vec_smooth_r=0.025, max_push=0.028, passes=2, cavity_cutoff=-0.050,
    )
    return V_out


def tailor_gloves_left_aaa(V_raw_left: np.ndarray, V_normals: np.ndarray, file_key: str, env: Dict[str, Any]) -> np.ndarray:
    """Sleek athletic gauntlet tailoring (ZERO Hulk hands, especially slim & refined on Female!)."""
    is_f = env["gender"] == "F"
    tier = classify_weight_tier(file_key)
    B = env["bones"]
    l_wrist = B["LeftHand"]
    hand_tip_x = env["hand_tip_x"]

    cuff_back = 0.076 if is_f else 0.088
    x_cuff = float(l_wrist[0] - cuff_back)
    x_tip = float(hand_tip_x + (0.005 if is_f else 0.007))

    x0_raw = float(np.percentile(V_raw_left[:, 0], 0.3))
    x1_raw = float(np.percentile(V_raw_left[:, 0], 99.7))
    s_uni = (x_tip - x_cuff) / max(1e-4, x1_raw - x0_raw)
    raw_cy0 = float(np.median(V_raw_left[:, 1]))
    raw_cz0 = float(np.median(V_raw_left[:, 2]))

    V = np.empty_like(V_raw_left, dtype=np.float64)
    V[:, 0] = (V_raw_left[:, 0] - x0_raw) * s_uni + x_cuff
    V[:, 1] = (V_raw_left[:, 1] - raw_cy0) * s_uni
    V[:, 2] = (V_raw_left[:, 2] - raw_cz0) * s_uni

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
        g_ry[xi] = max(0.016, 0.5 * (y1 - y0))
        g_rz[xi] = max(0.013, 0.5 * (z1 - z0))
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

    # Ultra-sleek gauntlet clearances (strict caps eliminate giant Hulk paws!)
    if is_f:
        c_cuff, c_palm, max_palm_ry, max_palm_rz = {
            "lt": (0.0055, 0.0058, 0.044, 0.025),
            "md": (0.0068, 0.0070, 0.047, 0.028),
            "hv": (0.0082, 0.0085, 0.051, 0.032),
        }[tier]
    else:
        c_cuff, c_palm, max_palm_ry, max_palm_rz = {
            "lt": (0.0065, 0.0068, 0.054, 0.031),
            "md": (0.0078, 0.0082, 0.058, 0.035),
            "hv": (0.0095, 0.0100, 0.063, 0.040),
        }[tier]

    palm_w = smoothstep(l_wrist[0] - 0.015, l_wrist[0] + 0.035, hx)
    c_arr = c_cuff * (1.0 - palm_w) + c_palm * palm_w

    target_ry = np.minimum(env["h_ry"] + c_arr, max_palm_ry * (0.72 * (1.0 - palm_w) + 1.0 * palm_w))
    target_rz = np.minimum(env["h_rz"] + c_arr, max_palm_rz * (0.80 * (1.0 - palm_w) + 1.0 * palm_w))
    target_ry = np.maximum(target_ry, env["h_ry"] + c_arr * 0.78)
    target_rz = np.maximum(target_rz, env["h_rz"] + c_arr * 0.78)

    sy_sl = np.clip(target_ry / np.maximum(0.016, g_ry), 0.44, 1.32)
    sz_sl = np.clip(target_rz / np.maximum(0.013, g_rz), 0.44, 1.32)
    knuckle_x = float(l_wrist[0] + 0.070)
    ki = int(np.argmin(np.abs(hx - knuckle_x)))
    f_blend = smoothstep(knuckle_x, hand_tip_x, hx)
    sy_sl = sy_sl * (1.0 - f_blend * 0.60) + sy_sl[ki] * (f_blend * 0.60)
    sz_sl = sz_sl * (1.0 - f_blend * 0.60) + sz_sl[ki] * (f_blend * 0.60)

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

    V_out, _ = smooth_anti_poke_outward_only(
        V_out, V_normals, env["trees"],
        c_min=0.0045, vec_smooth_r=0.016, max_push=0.016, passes=2,
    )
    return V_out


def tailor_boots_left_aaa(V_raw_left: np.ndarray, file_key: str, env: Dict[str, Any]) -> np.ndarray:
    """Sleek athletic combat boot tailoring (eliminates bulky taquion blocks & vanguarda clip; sole flush Z=0)."""
    is_f = env["gender"] == "F"
    tier = classify_weight_tier(file_key)
    B = env["bones"]
    foot_z = float(B["LeftFoot"][2])

    target_h = 0.246 if is_f else 0.272
    if tier == "hv":
        target_h += 0.012

    z0_raw = float(np.percentile(V_raw_left[:, 2], 0.2))
    z1_raw = float(np.percentile(V_raw_left[:, 2], 99.8))
    s_uni = target_h / max(1e-4, z1_raw - z0_raw)
    raw_cx0 = float(np.median(V_raw_left[:, 0]))
    raw_cy0 = float(np.median(V_raw_left[:, 1]))

    V = np.empty_like(V_raw_left, dtype=np.float64)
    V[:, 0] = (V_raw_left[:, 0] - raw_cx0) * s_uni
    V[:, 1] = (V_raw_left[:, 1] - raw_cy0) * s_uni
    V[:, 2] = (V_raw_left[:, 2] - z0_raw) * s_uni

    foot_m = V[:, 2] <= foot_z + 0.025
    fp = V[foot_m] if np.any(foot_m) else V
    f_x0, f_x1 = float(np.percentile(fp[:, 0], 1.5)), float(np.percentile(fp[:, 0], 98.5))
    f_y0, f_y1 = float(np.percentile(fp[:, 1], 1.5)), float(np.percentile(fp[:, 1], 98.5))
    raw_fw = max(0.05, f_x1 - f_x0)
    raw_fl = max(0.10, f_y1 - f_y0)
    raw_fcx = 0.5 * (f_x0 + f_x1)
    raw_fcy = 0.5 * (f_y0 + f_y1)

    extra_fw, extra_fl, c_shaft = {
        "lt": (0.012, 0.016, 0.011),
        "md": (0.015, 0.020, 0.013),
        "hv": (0.018, 0.024, 0.016),
    }[tier]

    target_fw = min(env["foot_w"] + extra_fw, 0.114 if is_f else 0.132)
    target_fl = min(env["foot_l"] + extra_fl, 0.246 if is_f else 0.275)
    sx_foot = float(np.clip(target_fw / raw_fw, 0.62, 1.24))
    sy_foot = float(np.clip(target_fl / raw_fl, 0.68, 1.24))

    V_out = V.copy()
    V_out[:, 0] = env["foot_cx"] + (V[:, 0] - raw_fcx) * sx_foot
    V_out[:, 1] = env["foot_cy"] + (V[:, 1] - raw_fcy) * sy_foot

    # Slim & align upper shin shaft cleanly around true calf centerline (no ankle shearing!)
    lz = env["lz_grid"]
    shaft_m = smoothstep(foot_z + 0.018, foot_z + 0.090, V_out[:, 2])
    sh_idx = np.where(V_out[:, 2] >= foot_z + 0.038)[0]
    if len(sh_idx) >= 20:
        zc_arr = np.clip(V_out[:, 2], lz[0], lz[-1])
        b_cx = np.interp(zc_arr, lz, env["l_cx"])
        b_cy = np.interp(zc_arr, lz, env["l_cy"])
        b_r_avg = np.interp(zc_arr, lz, env["l_polar"].mean(axis=1)) + c_shaft

        raw_scx = float(np.median(V_out[sh_idx, 0]))
        raw_scy = float(np.median(V_out[sh_idx, 1]))
        shift_x = np.clip(b_cx - raw_scx, -0.024, 0.024)
        shift_y = np.clip(b_cy - raw_scy, -0.024, 0.024)
        dx = V_out[:, 0] - raw_scx
        dy = V_out[:, 1] - raw_scy
        rr = np.hypot(dx, dy)
        raw_r_p88 = float(np.percentile(rr[sh_idx], 88.0))
        target_r_med = float(np.median(b_r_avg[sh_idx]))
        sc_sh = float(np.clip(target_r_med / max(0.03, raw_r_p88), 0.68, 1.18))

        V_sh_x = raw_scx + shift_x + dx * sc_sh
        V_sh_y = raw_scy + shift_y + dy * sc_sh
        V_out[:, 0] = V_out[:, 0] * (1.0 - shaft_m) + V_sh_x * shaft_m
        V_out[:, 1] = V_out[:, 1] * (1.0 - shaft_m) + V_sh_y * shaft_m

    zmin_after = float(np.percentile(V_out[:, 2], 0.2))
    V_out[:, 2] -= zmin_after
    return V_out


def tailor_helmet_aaa(V_raw: np.ndarray, file_key: str, env: Dict[str, Any]) -> np.ndarray:
    """
    Cranial-calibrated fitting for ALL 8 Helmets & Crowns (`elm_*`) across Male & Female:
    - Open crowns/diadems (`elm_t3_diadema_astral`, `elm_t4_coroa_estelar`): seated cleanly ON the
      forehead/brow & crown (+8-14mm outside skull, ZERO burying inside the head!).
    - Closed helmets/masks/hoods: encloses full cranium + jaw + upper neck cleanly (+10-16mm clearance)
      with lower neck collar descending below `_HeadClipY` (1.575 M / 1.455 F) so ZERO empty neck gap!
    """
    is_f = env["gender"] == "F"
    hb = env["head_box"]
    clip_z = 1.455 if is_f else 1.575
    neck_z = float(env["bones"]["Neck"][2])

    x0, x1 = float(np.percentile(V_raw[:, 0], 1.5)), float(np.percentile(V_raw[:, 0], 98.5))
    y0, y1 = float(np.percentile(V_raw[:, 1], 1.5)), float(np.percentile(V_raw[:, 1], 98.5))
    z0, z1 = float(np.percentile(V_raw[:, 2], 1.0)), float(np.percentile(V_raw[:, 2], 99.0))
    raw_w = max(0.05, x1 - x0)
    raw_d = max(0.05, y1 - y0)
    raw_h = max(0.04, z1 - z0)
    raw_cx = 0.5 * (x0 + x1)
    raw_cy = 0.5 * (y0 + y1)

    V_out = V_raw.copy()
    if file_key in OPEN_CROWN_HELMS:
        # Open crown/diadem: sits gracefully on the upper forehead / hairline (never dipping over the eyes!)
        target_w = hb["brow_w"] + (0.044 if is_f else 0.048)
        target_d = hb["brow_d"] + (0.038 if is_f else 0.042)
        sx = float(np.clip(target_w / raw_w, 0.78, 1.38))
        sy = float(np.clip(target_d / raw_d, 0.78, 1.38))
        s_uni = 0.5 * (sx + sy)
        V_out[:, 0] = hb["cx"] + (V_raw[:, 0] - raw_cx) * sx
        V_out[:, 1] = hb["brow_cy"] + (V_raw[:, 1] - raw_cy) * sy
        z_bot_target = hb["brow_z"] + (0.014 if is_f else 0.012)
        V_out[:, 2] = z_bot_target + (V_raw[:, 2] - z0) * s_uni
    else:
        # Closed helmet / mask / hood: encloses full cranium + chin + neck collar well below _HeadClipY (zero chin/neck gap!)
        extra_w = 0.048 if is_f else 0.054
        extra_d = 0.052 if is_f else 0.058
        target_w = max(hb["w"] + extra_w, 0.248 if is_f else 0.270)
        target_d = max(hb["d"] + extra_d, 0.288 if is_f else 0.314)
        target_z0 = min(clip_z - 0.072, neck_z - 0.014)
        target_z1 = hb["z1"] + (0.042 if is_f else 0.048)
        target_h = max(0.31, target_z1 - target_z0)

        sx = float(np.clip(target_w / raw_w, 0.76, 1.38))
        sy = float(np.clip(target_d / raw_d, 0.76, 1.38))
        sz = float(np.clip(target_h / raw_h, 0.78, 1.36))

        V_out[:, 0] = hb["cx"] + (V_raw[:, 0] - raw_cx) * sx
        V_out[:, 1] = hb["cy"] + (V_raw[:, 1] - raw_cy) * sy
        V_out[:, 2] = target_z0 + (V_raw[:, 2] - z0) * sz

        # CRITICAL THROAT-SEAL FIX: Ensure the lower neck collar ring (z <= neck_z + 0.085) stays cleanly OUTSIDE
        # the real neck cylinder of ALL 7 bodies (+11mm radial clearance, NEVER pinching into the throat skin!).
        neck_rx_min = hb["neck_rx"] + (0.011 if is_f else 0.012)
        neck_ry_min = hb["neck_ry"] + (0.011 if is_f else 0.012)
        neck_cy = hb["neck_cy"]
        collar_m = 1.0 - smoothstep(neck_z + 0.055, neck_z + 0.115, V_out[:, 2])
        if np.any(collar_m > 0.01):
            dx_n = V_out[:, 0] - hb["cx"]
            dy_n = V_out[:, 1] - neck_cy
            # Normalized elliptical radius relative to minimum safe neck-seal ellipse
            er = np.sqrt((dx_n / max(1e-4, neck_rx_min)) ** 2 + (dy_n / max(1e-4, neck_ry_min)) ** 2)
            # Only expand vertices that lie inside the safe neck clearance ellipse (0.15 < er < 1.0)
            expand_need = np.where((er > 0.15) & (er < 1.0), (1.0 / np.maximum(0.20, er)) - 1.0, 0.0)
            expand_f = 1.0 + np.clip(expand_need, 0.0, 0.65) * collar_m
            V_out[:, 0] = hb["cx"] + dx_n * expand_f
            V_out[:, 1] = neck_cy + dy_n * expand_f

    return V_out


# =============================================================================
# 4. SMOOTH GEODESIC WEIGHT TRANSFER (ZERO ARMPIT TEARING, NATURAL DELTOID DRAPE)
# =============================================================================

def commit_weights(obj: bpy.types.Object, W: np.ndarray, bnames: List[str], V_world: np.ndarray, spatial_r: float = 0.026, required_bones: Tuple[str, ...] = ()) -> None:
    if spatial_r > 0.0:
        tree = build_kdtree(V_world)
        W = spatial_filter(V_world, tree, W, spatial_r, "mean")

    # Lock micro-islands (<5.5cm) to uniform rigid weight so buckles/core gems never skew!
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bm.verts.ensure_lookup_table()
    n = len(V_world)
    comp = -np.ones(n, dtype=int)
    cid = 0
    for v0 in bm.verts:
        if comp[v0.index] >= 0:
            continue
        st = [v0]
        comp[v0.index] = cid
        while st:
            v = st.pop()
            for e in v.link_edges:
                ov = e.other_vert(v)
                if comp[ov.index] < 0:
                    comp[ov.index] = cid
                    st.append(ov)
        cid += 1
    bm.free()
    for c in range(cid):
        idx = np.where(comp == c)[0]
        if 0 < len(idx) < 400 and float(np.linalg.norm(np.ptp(V_world[idx], axis=0))) < 0.075:
            W[idx] = W[idx].mean(axis=0)

    # Limit Total = 4, clean < 0.01, normalize
    nb = W.shape[1]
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
        short = bn.split(":")[-1]
        if len(nz) == 0 and short not in required_bones:
            continue
        vg = obj.vertex_groups.new(name=bn)
        if len(nz) == 0 and short in required_bones:
            # Ensure required bone exists cleanly (tiny 0.01 weight on furthest lateral vertex if sleeveless vest)
            sgn = 1.0 if short.startswith("Left") else (-1.0 if short.startswith("Right") else 0.0)
            vi = int(np.argmax(V_world[:, 0] * sgn)) if sgn != 0.0 else 0
            vg.add([vi], 0.01, "REPLACE")
        else:
            for vi in nz:
                vg.add([int(vi)], float(col[vi]), "REPLACE")


def rig_piece_geodesic_aaa(piece_obj: bpy.types.Object, arm: bpy.types.Object, env: Dict[str, Any], slot: str, kind: str) -> None:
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
        arm_z = float(B["LeftArm"][2])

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

        # AAA Cohesive Clavicle-Dominant Pauldron Rigging (Zero Shoulder Tearing / Zero Armpit Collapse in Idle!):
        # High Arm weight inboard of the shoulder joint causes the shoulder cap to rotate 65 deg into the armpit
        # while the collar strap stays horizontal (ripping open an air gap). Keeping Clavicle (Left/RightShoulder 0.56)
        # dominant and gently blending Left/RightArm (0.24) strictly outboard of arm_x*0.94 keeps the ENTIRE shoulder
        # yoke + pauldron plate + sleeve welded together as one cohesive forged assembly wrapping the deltoid cleanly!
        sh_z = smoothstep(spine1_z + 0.025, spine2_z + 0.025, z) * (1.0 - smoothstep(neck_z + 0.02, neck_z + 0.07, z))
        for side_idx, sgn in ((0, 1.0), (1, -1.0)):
            lat = x * sgn
            sh_w = smoothstep(arm_x * 0.78, arm_x * 1.06, lat) * sh_z * 0.56
            arm_w = smoothstep(arm_x * 0.94, arm_x * 1.24, lat) * sh_z * 0.24
            tot_sh = np.clip(sh_w + arm_w, 0.0, 0.80)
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

        # 2-pass geodesic spatial weight smoothing for zero creasing in Idle & Combat
        tree = build_kdtree(V)
        W = spatial_filter(V, tree, W, 0.028, "mean")
        W = spatial_filter(V, tree, W, 0.020, "mean")
        commit_weights(piece_obj, W, bnames, V, spatial_r=0.0, required_bones=("Spine2", "LeftArm", "RightArm"))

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

        is_left = x >= 0.0
        W[:, 0] = w_pelvis
        W[:, 1] = w_spine
        W[is_left, 2] = w_upleg[is_left]
        W[is_left, 3] = w_shin[is_left]
        W[is_left, 4] = w_foot[is_left]
        W[~is_left, 5] = w_upleg[~is_left]
        W[~is_left, 6] = w_shin[~is_left]
        W[~is_left, 7] = w_foot[~is_left]

        for sgn_mask in (is_left, ~is_left):
            idx = np.where(sgn_mask)[0]
            if len(idx) < 4:
                continue
            tr = build_kdtree(V[idx])
            W[idx] = spatial_filter(V[idx], tr, W[idx], 0.024, "mean")
        commit_weights(piece_obj, W, bnames, V, spatial_r=0.0)

    elif slot == "luv":
        wrist_x = abs(float(B["LeftHand"][0]))
        bnames = [bn("LeftForeArm"), bn("LeftHand"), bn("RightForeArm"), bn("RightHand")]
        W = np.zeros((n, 4), dtype=np.float64)
        ax = np.abs(V[:, 0])
        hand_w = smoothstep(wrist_x - 0.022, wrist_x + 0.022, ax)
        fa_w = 1.0 - hand_w
        is_left = V[:, 0] >= 0.0
        W[is_left, 0] = fa_w[is_left]
        W[is_left, 1] = hand_w[is_left]
        W[~is_left, 2] = fa_w[~is_left]
        W[~is_left, 3] = hand_w[~is_left]
        commit_weights(piece_obj, W, bnames, V, spatial_r=0.014)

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

    elif slot == "elm":
        bnames = [bn("Head")]
        W = np.ones((n, 1), dtype=np.float64)
        commit_weights(piece_obj, W, bnames, V, spatial_r=0.0)

    piece_obj.parent = arm
    piece_obj.matrix_parent_inverse = arm.matrix_world.inverted()
    for m in list(piece_obj.modifiers):
        piece_obj.modifiers.remove(m)
    mod = piece_obj.modifiers.new("Armature", "ARMATURE")
    mod.object = arm


# =============================================================================
# 5. DUAL-SLOT FORGED WAR-ARMOR PBR MATERIAL ASSIGNMENT (100% UV-PRESERVING)
# =============================================================================

_TEX_PIXEL_CACHE: Dict[str, Tuple[np.ndarray, int, int]] = {}


def _load_tex_rgb_np(path: str) -> Optional[Tuple[np.ndarray, int, int]]:
    if not os.path.exists(path):
        return None
    if path in _TEX_PIXEL_CACHE:
        return _TEX_PIXEL_CACHE[path]
    from PIL import Image
    im = Image.open(path).convert("RGB")
    w, h = im.size
    arr = np.asarray(im, dtype=np.float32) / 255.0
    _TEX_PIXEL_CACHE[path] = (arr, w, h)
    return arr, w, h


def assign_forged_dual_materials(obj: bpy.types.Object, file_key: str) -> Dict[str, int]:
    """
    Splits polygons cleanly into:
      Slot 0: `<key>_ArmorPlate` (forged metallic/ceramic alloy plates)
      Slot 1: `<key>_UnderSuit`  (matte dark carbon-kevlar tactical fabric / abdomen / inner lining)
      Slot 2: `<key>_ArmorTrim`  (newly extruded forged gunmetal beveled rim edges, if any)
    Applies 2-pass neighbor majority smoothing so ZERO isolated triangle speckles appear at material seams!
    Preserves native multi-slot CAD materials (e.g., `elm_t3_diadema_astral`) when no external albedo exists!
    """
    albedo_p = os.path.join(TEX_DIR, f"{file_key}_albedo.png")
    if not os.path.exists(albedo_p):
        return {"plate": len(obj.data.polygons), "undersuit": 0, "trim": 0}

    tier = classify_weight_tier(file_key)
    plate_met, plate_rough = {
        "hv": (0.80, 0.33),
        "md": (0.70, 0.35),
        "lt": (0.50, 0.40),
    }[tier]

    def make_mat(mat_name: str, metallic: float, roughness: float, use_textures: bool = True, base_tint=(0.24, 0.27, 0.33, 1.0)) -> bpy.types.Material:
        mat = bpy.data.materials.new(name=mat_name)
        mat.use_nodes = True
        nt = mat.node_tree
        nt.nodes.clear()
        out_n = nt.nodes.new("ShaderNodeOutputMaterial")
        bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
        bsdf.inputs["Metallic"].default_value = metallic
        bsdf.inputs["Roughness"].default_value = roughness
        nt.links.new(bsdf.outputs["BSDF"], out_n.inputs["Surface"])
        if use_textures:
            t = nt.nodes.new("ShaderNodeTexImage")
            t.image = bpy.data.images.load(albedo_p, check_existing=True)
            nt.links.new(t.outputs["Color"], bsdf.inputs["Base Color"])
            normal_p = os.path.join(TEX_DIR, f"{file_key}_normal.png")
            if os.path.exists(normal_p):
                tn = nt.nodes.new("ShaderNodeTexImage")
                tn.image = bpy.data.images.load(normal_p, check_existing=True)
                tn.image.colorspace_settings.name = "Non-Color"
                nm = nt.nodes.new("ShaderNodeNormalMap")
                nm.inputs["Strength"].default_value = 1.15 if metallic > 0.4 else 0.85
                nt.links.new(tn.outputs["Color"], nm.inputs["Color"])
                nt.links.new(nm.outputs["Normal"], bsdf.inputs["Normal"])
            emis_p = os.path.join(TEX_DIR, f"{file_key}_emissive.png")
            if os.path.exists(emis_p):
                te = nt.nodes.new("ShaderNodeTexImage")
                te.image = bpy.data.images.load(emis_p, check_existing=True)
                if "Emission Color" in bsdf.inputs:
                    nt.links.new(te.outputs["Color"], bsdf.inputs["Emission Color"])
                    bsdf.inputs["Emission Strength"].default_value = 1.45
        else:
            bsdf.inputs["Base Color"].default_value = base_tint
        return mat

    mat_plate = make_mat(f"{file_key}_ArmorPlate", plate_met, plate_rough, use_textures=True)
    mat_suit = make_mat(f"{file_key}_UnderSuit", 0.14, 0.64, use_textures=True)
    mat_trim = make_mat(f"{file_key}_ArmorTrim", 0.76, 0.38, use_textures=False, base_tint=(0.14, 0.16, 0.21, 1.0))

    me = obj.data
    me.materials.clear()
    me.materials.append(mat_plate)
    me.materials.append(mat_suit)
    me.materials.append(mat_trim)

    tex_data = _load_tex_rgb_np(albedo_p)
    emis_data = _load_tex_rgb_np(os.path.join(TEX_DIR, f"{file_key}_emissive.png"))

    bm = bmesh.new()
    bm.from_mesh(me)
    bm.faces.ensure_lookup_table()
    uv_layer = bm.loops.layers.uv.active
    rim_layer = bm.faces.layers.int.get("aaa_rim")

    for f in bm.faces:
        if rim_layer is not None and f[rim_layer] == 1:
            f.material_index = 2
            continue
        if tex_data is not None and uv_layer is not None:
            arr, w, h = tex_data
            uvs = [l[uv_layer].uv for l in f.loops]
            u_m = float(np.mean([uv.x for uv in uvs])) % 1.0
            v_m = float(np.mean([uv.y for uv in uvs])) % 1.0
            px = min(w - 1, max(0, int(u_m * (w - 1))))
            py = min(h - 1, max(0, int((1.0 - v_m) * (h - 1))))
            r, g, b = float(arr[py, px, 0]), float(arr[py, px, 1]), float(arr[py, px, 2])
            lum = 0.2126 * r + 0.7152 * g + 0.0722 * b
            sat = (max(r, g, b) - min(r, g, b)) / max(1e-5, max(r, g, b))
            em_lum = 0.0
            if emis_data is not None:
                earr, ew, eh = emis_data
                epx = min(ew - 1, max(0, int(u_m * (ew - 1))))
                epy = min(eh - 1, max(0, int((1.0 - v_m) * (eh - 1))))
                em_lum = float(earr[epy, epx].max())
            # Dark neutral low-luminance non-emissive faces -> Matte Carbon-Kevlar UnderSuit!
            f.material_index = 1 if (lum < 0.22 and sat < 0.30 and em_lum < 0.24) else 0
        else:
            f.material_index = 0

    # 2-pass neighbor majority smoothing: eliminates scattered 1-3 triangle speckles inside UnderSuit/ArmorPlate!
    for _ in range(2):
        new_idx = []
        for f in bm.faces:
            cur = f.material_index
            if cur == 2:
                new_idx.append(2)
                continue
            nbrs = [nf.material_index for e in f.edges for nf in e.link_faces if nf != f and nf.material_index != 2]
            if len(nbrs) >= 2:
                opp = 1 - cur
                if sum(1 for x in nbrs if x == opp) > len(nbrs) / 2.0:
                    new_idx.append(opp)
                else:
                    new_idx.append(cur)
            else:
                new_idx.append(cur)
        for f, mi in zip(bm.faces, new_idx):
            f.material_index = mi

    cnt_plate = sum(1 for f in bm.faces if f.material_index == 0)
    cnt_suit = sum(1 for f in bm.faces if f.material_index == 1)
    cnt_trim = sum(1 for f in bm.faces if f.material_index == 2)

    bm.to_mesh(me)
    bm.free()
    if cnt_trim == 0:
        me.materials.pop(index=2)
    if cnt_suit == 0:
        me.materials.pop(index=1)
    me.update()
    return {"plate": cnt_plate, "undersuit": cnt_suit, "trim": cnt_trim}


# =============================================================================
# 6. PRISTINE SOURCE RESOLVER & MASTER BATCH DRIVER
# =============================================================================

def resolve_pristine_input_fbx(file_key: str, slot: str, gender: str, tmp_dir: str) -> str:
    """
    - `eq_*`, `cal_*`: ALWAYS starts from pristine uncrushed display mesh `<key>.fbx`!
    - `luv_*`, `bot_*`: starts from pristine pre-refit `<key>_M.fbx` at git commit `4f8ffbbe` if available
      (exact T-pose hand/foot orientation, zero refit-on-refit drift), else `<key>_M.fbx`.
    - `elm_*`: starts from current `<key>_M.fbx` (already properly oriented upright on Mixamo head axis!).
    """
    if slot in ("eq", "cal"):
        return os.path.join(EQ_DIR, f"{file_key}.fbx")
    if slot == "elm":
        return os.path.join(EQ_DIR, f"{file_key}_M.fbx")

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


def process_one(file_key: str, gender: str, out_dir: str, tmp_dir: str) -> Dict[str, Any]:
    slot = file_key.split("_")[0]
    env = get_gender_anatomy_and_envelope(gender, slot)
    src_fbx = resolve_pristine_input_fbx(file_key, slot, gender, tmp_dir)

    bpy.ops.wm.read_factory_settings(use_empty=True)
    # Import reference avatar purely for canonical MasterSkeleton
    bpy.ops.import_scene.fbx(filepath=env["ref_path"])
    arm = [o for o in bpy.data.objects if o.type == "ARMATURE"][0]
    for o in list(bpy.data.objects):
        if o != arm:
            bpy.data.objects.remove(o, do_unlink=True)
    arm.name = "Armature"
    arm.data.name = "Armature"

    # Import pristine equipment mesh & bake world transform cleanly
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

    # Stage 1: Topology hygiene + beveled solid rims + clear stale custom normals
    topo_stats = clean_and_solidify_open_rims(piece, slot, rim_depth=0.0065 if slot == "eq" else 0.0050)

    # Stage 2: Conformal Fit per slot
    kind = slot
    if slot == "eq":
        V_raw = get_mesh_world_verts(piece)
        N_raw = get_mesh_world_normals(piece)
        V_new, kind = tailor_chestplate_aaa(V_raw, N_raw, file_key, env)
        set_mesh_world_verts(piece, V_new)
    elif slot == "cal":
        V_raw = get_mesh_world_verts(piece)
        N_raw = get_mesh_world_normals(piece)
        V_new = tailor_pants_aaa(V_raw, N_raw, file_key, env)
        set_mesh_world_verts(piece, V_new)
    elif slot == "luv":
        left_p = extract_x_side_world(piece, keep_pos_x=True, name=f"{file_key}_L")
        bpy.data.objects.remove(piece, do_unlink=True)
        V_l = tailor_gloves_left_aaa(get_mesh_world_verts(left_p), get_mesh_world_normals(left_p), file_key, env)
        set_mesh_world_verts(left_p, V_l)
        right_p = mirror_x_copy_world(left_p, f"{file_key}_R")
        piece = join_mesh_objs([left_p, right_p], f"{file_key}_{gender}")
    elif slot == "bot":
        left_p = extract_x_side_world(piece, keep_pos_x=True, name=f"{file_key}_L")
        bpy.data.objects.remove(piece, do_unlink=True)
        V_l = tailor_boots_left_aaa(get_mesh_world_verts(left_p), file_key, env)
        set_mesh_world_verts(left_p, V_l)
        right_p = mirror_x_copy_world(left_p, f"{file_key}_R")
        piece = join_mesh_objs([left_p, right_p], f"{file_key}_{gender}")
    elif slot == "elm":
        V_raw = get_mesh_world_verts(piece)
        V_new = tailor_helmet_aaa(V_raw, file_key, env)
        set_mesh_world_verts(piece, V_new)

    # CRITICAL SHADING FIX: Clear ALL bogus sharp edges (AI meshes had ~5,500 random use_edge_sharp=True!)
    # and clear stale custom split normals so metallic war-armor reflections glide silky-smooth (ZERO facets!)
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

    # Stage 3: Dual-slot forged war-armor PBR materials
    mat_stats = assign_forged_dual_materials(piece, file_key)

    out_name = f"{file_key}_{gender}"
    piece.name = out_name
    piece.data.name = out_name + "_Mesh"

    # Stage 4: Smooth Geodesic Weight Transfer
    rig_piece_geodesic_aaa(piece, arm, env, slot, kind)

    # Stage 5: Audit metrics against canonical shrunk & natural body
    Vf = get_mesh_world_verts(piece)
    idx = np.linspace(0, len(Vf) - 1, min(800, len(Vf)), dtype=int)
    sd_sh, _ = eval_signed_env(Vf[idx], [env["trees"][0]], max_dist=0.30)
    sd_nat, _ = eval_signed_env(Vf[idx], [env["trees_nat"][0]], max_dist=0.30)
    sd_sh_mm = sd_sh * 1000.0
    sd_nat_mm = sd_nat * 1000.0

    os.makedirs(out_dir, exist_ok=True)
    out_fbx = os.path.join(out_dir, f"{out_name}.fbx")
    bpy.context.scene.frame_set(1)
    bpy.ops.object.select_all(action="DESELECT")
    arm.select_set(True)
    piece.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.export_scene.fbx(filepath=out_fbx, **FBX_EXPORT_OPTS)

    rec = {
        "key": out_name,
        "slot": slot,
        "kind": kind,
        "gender": gender,
        "verts": len(piece.data.vertices),
        "faces": len(piece.data.polygons),
        "vg_count": len(piece.vertex_groups),
        "materials": [m.name for m in piece.data.materials if m],
        "topo": topo_stats,
        "mat_split": mat_stats,
        "bbox_cm": [round(float(np.ptp(Vf[:, 0]) * 100), 1), round(float(np.ptp(Vf[:, 1]) * 100), 1), round(float(np.ptp(Vf[:, 2]) * 100), 1)],
        "shr_in_pct": round(float(np.mean(sd_sh_mm < 0.0) * 100), 1),
        "shr_p10_mm": round(float(np.percentile(sd_sh_mm, 10)), 1),
        "shr_med_mm": round(float(np.median(sd_sh_mm)), 1),
        "shr_p90_mm": round(float(np.percentile(sd_sh_mm, 90)), 1),
        "nat_in_pct": round(float(np.mean(sd_nat_mm < 0.0) * 100), 1),
        "nat_med_mm": round(float(np.median(sd_nat_mm)), 1),
        "nat_p90_mm": round(float(np.percentile(sd_nat_mm, 90)), 1),
    }
    print(
        f"AAA_REBUILT {out_name:36s} ({kind:11s}) V={rec['verts']:5d} openE={topo_stats['open_before']}->{topo_stats['open_after']} "
        f"mats={mat_stats['plate']}/{mat_stats['undersuit']}/{mat_stats['trim']} "
        f"bbox={rec['bbox_cm']} shr(in={rec['shr_in_pct']:4.1f}% p10={rec['shr_p10_mm']:5.1f} med={rec['shr_med_mm']:5.1f} p90={rec['shr_p90_mm']:5.1f}) "
        f"nat(in={rec['nat_in_pct']:4.1f}% med={rec['nat_med_mm']:5.1f})"
    )
    return rec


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
    print(f"=== AUDIT & REBUILD ARMORS AAA: {len(targets)} base items x {genders} -> {args.out_dir} ===")

    results = {}
    with tempfile.TemporaryDirectory(prefix="pd_armor_aaa_") as tmp_dir:
        for g in genders:
            for k in targets:
                rec = process_one(k, g, args.out_dir, tmp_dir)
                results[rec["key"]] = rec

    if args.report:
        with open(args.report, "w") as f:
            json.dump(results, f, indent=2)
        print("WROTE_REPORT", args.report, "count=", len(results))


if __name__ == "__main__":
    main()
