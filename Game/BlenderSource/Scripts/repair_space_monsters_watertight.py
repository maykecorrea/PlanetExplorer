#!/usr/bin/env python3
"""Repair 9 SpaceMonsters FBXs from intact raw sources with weld-first decimation.

Exclusively repairs:
  - sm_phantom_jellyfish   (from Phantom_Reaper_Jellyfish.glb)
  - sm_thalassodraco       (from Thalassodraco_Pennatus.glb)
  - sm_celestial_bird      (from Celestial_Giant_Bird.glb)
  - sm_void_hierophant     (from Void_Hierophant.glb)
  - sm_alien_fish          (from Alien_Fish_Animated.glb)
  - sm_whale_veil          (from Whale_of_the_Veil_Animated.glb)
  - sm_space_cephalopod    (from Space_Cephalopod.glb)
  - sm_leviathan_evo       (from Creature_Evolution_2_Leviathan.glb)
  - sm_sakura_dragon       (in-place weld + 1-tri speck cleanup; preserves petals, 72 bones, 6 actions)

Does NOT touch sm_cosmic_dragon, sm_draco_obsidianus, or any .fbx.meta file.

Usage:
  blender --background --python Game/BlenderSource/Scripts/repair_space_monsters_watertight.py
  blender --background --python Game/BlenderSource/Scripts/repair_space_monsters_watertight.py -- --only sm_thalassodraco,sm_celestial_bird
  blender --background --python Game/BlenderSource/Scripts/repair_space_monsters_watertight.py -- --qa-only
"""

from __future__ import annotations

import itertools
import json
import math
import os
import re
import shutil
import sys
from collections import deque

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector
from PIL import Image, ImageDraw, ImageFont
from scipy.spatial import cKDTree

REPO_ROOT = "/home/antigravity/maykecorrea/PlanetExplorer"
MODELS_DIR = os.path.join(REPO_ROOT, "Game/Assets/Resources/Models/SpaceMonsters")
TEX_DIR = os.path.join(REPO_ROOT, "Game/Assets/Resources/Textures/SpaceMonsters")
RAW_DIR = (
    "/home/antigravity/.gemini/jetski/brain/v1/default/jetski_remote_agents_3p_devbox/"
    "983b108c-e908-451b-a069-fa2ba65ec636/scratch/space_monsters_raw"
)
BACKUP_DIR = "/tmp/sm_orig_backup"
QA_CELLS_DIR = "/tmp/qa_mfix_space_cells"
QA_SHEET_PATH = "/tmp/qa_mfix_space.png"
REPORT_PATH = "/tmp/mfix_space_report.json"

# Exact order for 3x3 contact sheet
MONSTER_SPECS = [
    {
        "id": "sm_phantom_jellyfish",
        "mode": "glb",
        "glb": "Phantom_Reaper_Jellyfish.glb",
        "target_tris": 19000,
        "weld_dist": 1e-4,
        "min_island_faces": 8,
        "mat_rename": {"*": "Material_0"},
        "tex_prefix": "tex_sm_phantom_jellyfish",
    },
    {
        "id": "sm_thalassodraco",
        "mode": "glb",
        "glb": "Thalassodraco_Pennatus.glb",
        "target_tris": 17000,
        "weld_dist": 1e-4,
        "min_island_faces": 8,
        "mat_rename": {"*": "mat_sm_thalassodraco"},
        "tex_prefix": "tex_sm_thalassodraco",
    },
    {
        "id": "sm_celestial_bird",
        "mode": "glb",
        "glb": "Celestial_Giant_Bird.glb",
        "target_tris": 20000,
        "weld_dist": 0.0025,
        "min_island_faces": 0,  # preserve feather cards & long flowing tail ribbons!
        "fill_pinholes_sides": 6,  # close tiny Tripo micro-cracks without changing silhouette
        "mat_rename": {"*": "Mat_sm_celestial_bird"},
        "tex_prefix": "tex_sm_celestial_bird",
    },
    {
        "id": "sm_void_hierophant",
        "mode": "glb",
        "glb": "Void_Hierophant.glb",
        "target_tris": 17000,
        "weld_dist": 1e-4,
        "min_island_faces": 8,
        "mat_rename": {"*": "mat_sm_void_hierophant"},
        "tex_prefix": "tex_sm_void_hierophant",
    },
    {
        "id": "sm_alien_fish",
        "mode": "glb",
        "glb": "Alien_Fish_Animated.glb",
        "target_tris": 16000,
        "weld_dist": 1e-4,
        "min_island_faces": 8,
        "mat_rename": {"*": "Material.002"},
        "tex_prefix": "tex_sm_alien_fish",
    },
    {
        "id": "sm_whale_veil",
        "mode": "glb",
        "glb": "Whale_of_the_Veil_Animated.glb",
        "target_tris": 20000,
        "weld_dist": 1e-4,
        "min_island_faces": 2,  # preserve delicate seaweed & coral curls!
        "mat_rename": {},  # preserve M_Bones, M_Deco, M_Ether, M_SeaWeed, M_Skin
        "tex_prefix": "tex_sm_whale_veil",
        "preserve_glb_mat_textures": True,
        "keep_raw_materials": True,
    },
    {
        "id": "sm_space_cephalopod",
        "mode": "glb",
        "glb": "Space_Cephalopod.glb",
        "target_tris": 16000,
        "weld_dist": 1e-4,
        "min_island_faces": 8,
        "mat_rename": {"*": "mat_sm_space_cephalopod"},
        "tex_prefix": "tex_sm_space_cephalopod",
    },
    {
        "id": "sm_leviathan_evo",
        "mode": "glb",
        "glb": "Creature_Evolution_2_Leviathan.glb",
        "target_tris": 16000,
        "weld_dist": 1e-4,
        "min_island_faces": 8,
        "mat_rename": {},  # preserve Default_Material1, Material
        "tex_prefix": "tex_sm_leviathan_evo",
        "preserve_glb_mat_textures": False,
        "no_tex_mats": ["Material"],  # jaw/inner mouth uses solid dark teal Principled BSDF
    },
    {
        "id": "sm_sakura_dragon",
        "mode": "inplace",
        "glb": None,
        "target_tris": None,
        "weld_dist": 1e-4,
        "min_island_faces": 2,  # remove ONLY 1-tri specks; preserve petals!
        "mat_rename": {
            "M_Body.001": "M_Body",
            "M_Details.001": "M_Details",
            "M_Head.001": "M_Head",
            "M_Wings.001": "M_Wings",
        },
        "tex_prefix": "tex_sm_sakura_dragon",
        "preserve_glb_mat_textures": True,
    },
]

CLIP_ORDER = ("Spawn", "Idle", "Move", "Attack", "Skill", "Death")


def parse_args():
    argv = sys.argv
    if "--" in argv:
        argv = argv[argv.index("--") + 1 :]
    else:
        argv = []
    only = None
    qa_only = False
    skip_qa = False
    i = 0
    while i < len(argv):
        if argv[i] == "--only" and i + 1 < len(argv):
            only = {s.strip() for s in argv[i + 1].split(",") if s.strip()}
            i += 2
        elif argv[i] == "--qa-only":
            qa_only = True
            i += 1
        elif argv[i] == "--skip-qa":
            skip_qa = True
            i += 1
        else:
            i += 1
    return only, qa_only, skip_qa


def reset_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def strip_armature_pose(arm):
    if arm.animation_data:
        arm.animation_data.action = None
        for tr in list(arm.animation_data.nla_tracks):
            arm.animation_data.nla_tracks.remove(tr)
    for pb in arm.pose.bones:
        pb.matrix_basis.identity()
    bpy.context.view_layer.update()


def read_meta_info(mid: str) -> dict:
    meta_path = os.path.join(MODELS_DIR, f"{mid}.fbx.meta")
    txt = open(meta_path, "r", encoding="utf-8").read()
    guid_m = re.search(r"^guid:\s*(\S+)", txt, re.M)
    guid = guid_m.group(1) if guid_m else ""
    ext_mats = re.findall(r"name:\s*(\S+)\s*\n\s*second:", txt)
    clips = re.findall(
        r"name:\s*(\S+)\s*\n\s*takeName:\s*([^\n]+)",
        txt,
    )
    return {
        "guid": guid,
        "meta_mats": sorted(set(ext_mats)),
        "clip_takes": [(n.strip(), t.strip()) for n, t in clips],
    }


def read_fbx_anim_stacks(fbx_path: str) -> list[str]:
    data = open(fbx_path, "rb").read()
    stacks = sorted(set(m.decode("latin1") for m in re.findall(rb"([^\x00]{1,60})\x00\x01AnimStack", data)))
    return stacks


def ensure_backup(mid: str) -> str:
    os.makedirs(BACKUP_DIR, exist_ok=True)
    dst = os.path.join(BACKUP_DIR, f"{mid}.fbx")
    src = os.path.join(MODELS_DIR, f"{mid}.fbx")
    if not os.path.exists(dst):
        shutil.copy2(src, dst)
    return dst


def world_verts_array(mesh_objs) -> np.ndarray:
    pts = []
    for o in mesh_objs:
        mw = o.matrix_world
        for v in o.data.vertices:
            w = mw @ v.co
            pts.append((w.x, w.y, w.z))
    return np.array(pts, dtype=np.float64)


def bbox_from_pts(pts: np.ndarray):
    mn = pts.min(axis=0)
    mx = pts.max(axis=0)
    return mn, mx, mx - mn, 0.5 * (mn + mx)


def topo_metrics(mesh_objs, arm=None) -> dict:
    tot_v = tot_f = tot_e = tot_b = tot_nonman = tot_isl = tot_s1 = 0
    unweighted = 0
    dup_faces = 0
    for o in mesh_objs:
        bm = bmesh.new()
        bm.from_mesh(o.data)
        bm.edges.ensure_lookup_table()
        bm.faces.ensure_lookup_table()
        tot_v += len(bm.verts)
        tot_f += len(bm.faces)
        tot_e += len(bm.edges)
        tot_b += sum(1 for e in bm.edges if e.is_boundary)
        tot_nonman += sum(1 for e in bm.edges if len(e.link_faces) > 2)

        # Duplicate faces by sorted vertex position key
        fkey_set = set()
        for f in bm.faces:
            key = tuple(sorted((round(v.co.x, 4), round(v.co.y, 4), round(v.co.z, 4)) for v in f.verts))
            if key in fkey_set:
                dup_faces += 1
            else:
                fkey_set.add(key)

        seen = set()
        for f in bm.faces:
            if f.index in seen:
                continue
            q = deque([f])
            seen.add(f.index)
            cnt = 0
            while q:
                cur = q.popleft()
                cnt += 1
                for e in cur.edges:
                    for lf in e.link_faces:
                        if lf.index not in seen:
                            seen.add(lf.index)
                            q.append(lf)
            tot_isl += 1
            if cnt == 1:
                tot_s1 += 1
        bm.free()

        if arm is not None:
            valid_g = {i for i, g in enumerate(o.vertex_groups) if g.name in arm.data.bones}
            for v in o.data.vertices:
                w = sum(g.weight for g in v.groups if g.group in valid_g)
                if w < 1e-4:
                    unweighted += 1

    bnd_pct = (100.0 * tot_b / tot_e) if tot_e else 0.0
    dup_pct = (100.0 * dup_faces / tot_f) if tot_f else 0.0
    return {
        "verts": tot_v,
        "faces": tot_f,
        "edges": tot_e,
        "bnd_edges": tot_b,
        "bnd_pct": round(bnd_pct, 2),
        "nonman_edges": tot_nonman,
        "islands": tot_isl,
        "single_f": tot_s1,
        "dup_pct": round(dup_pct, 2),
        "unweighted": unweighted,
    }


def extract_original_skin_and_bbox(mesh_objs, arm):
    group_names = []
    g_to_idx = {}
    pts = []
    weights = []
    for o in mesh_objs:
        local_map = {}
        for g in o.vertex_groups:
            if g.name not in arm.data.bones:
                continue
            if g.name not in g_to_idx:
                g_to_idx[g.name] = len(group_names)
                group_names.append(g.name)
            local_map[g.index] = g_to_idx[g.name]
        mw = o.matrix_world
        for v in o.data.vertices:
            w = mw @ v.co
            pts.append((w.x, w.y, w.z))
            w_dict = {}
            for vg in v.groups:
                if vg.group in local_map and vg.weight > 1e-5:
                    gi = local_map[vg.group]
                    w_dict[gi] = w_dict.get(gi, 0.0) + vg.weight
            weights.append(w_dict)
    orig_P = np.array(pts, dtype=np.float64)
    mn, mx, dim, ctr = bbox_from_pts(orig_P)
    orig_mats = sorted({m.name for o in mesh_objs for m in o.data.materials if m})
    return orig_P, group_names, weights, mn, mx, dim, ctr, orig_mats


def compute_best_alignment(raw_P: np.ndarray, orig_P: np.ndarray):
    """Find rigid rotation R (3x3 det=+1), uniform scale s, and translation t
    such that (raw_P @ R.T) * s + t aligns tightly to orig_P."""
    omin, omax, odim, octr = bbox_from_pts(orig_P)
    rmin, rmax, rdim, rctr = bbox_from_pts(raw_P)

    orig_norm = (orig_P - octr) / max(float(odim.max()), 1e-6)
    raw_norm = (raw_P - rctr) / max(float(rdim.max()), 1e-6)

    o_sub = orig_norm[:: max(1, len(orig_norm) // 4500)]
    r_sub = raw_norm[:: max(1, len(raw_norm) // 3500)]
    tree_o = cKDTree(o_sub)
    tree_r_init = cKDTree(r_sub)

    def sym_err(pts_r):
        d1 = tree_o.query(pts_r)[0].mean()
        d2 = cKDTree(pts_r).query(o_sub)[0].mean()
        return 0.5 * (d1 + d2)

    # 1. Test all 24 proper cube rotations (identity first)
    best = (1e9, np.eye(3), "identity")
    for perm in itertools.permutations(range(3)):
        for signs in itertools.product((-1, 1), repeat=3):
            M = np.zeros((3, 3), dtype=np.float64)
            for i in range(3):
                M[i, perm[i]] = signs[i]
            if round(np.linalg.det(M)) != 1:
                continue
            d = tree_o.query(r_sub @ M.T)[0].mean()
            if d < best[0]:
                label = f"cube(perm={perm},signs={signs})"
                best = (d, M, label)

    R_best = best[1]
    err_best = best[0]
    label_best = best[2]

    # 2. If residual error > 0.02, sweep single-axis rotations around X/Y/Z every 5 deg
    if err_best > 0.02:
        for ax in ("Z", "Y", "X"):
            for deg in range(0, 360, 5):
                R = np.array(Matrix.Rotation(math.radians(deg), 3, ax), dtype=np.float64)
                d = tree_o.query(r_sub @ R.T)[0].mean()
                if d < err_best:
                    err_best = d
                    R_best = R
                    label_best = f"rot_{ax}_{deg}deg"

        # 3. Also test PCA-based initial guesses (all 4 proper sign flips)
        def pca_axes(pts):
            c = np.cov(pts.T)
            _, v = np.linalg.eigh(c)
            # sort descending eigenvalue
            return v[:, ::-1]

        Vo = pca_axes(o_sub)
        Vr = pca_axes(r_sub)
        for sx, sy in itertools.product((-1, 1), repeat=2):
            S = np.diag([sx, sy, 1.0])
            Vo_s = Vo @ S
            R = Vo_s @ Vr.T
            if np.linalg.det(R) < 0:
                Vo_s[:, 2] *= -1.0
                R = Vo_s @ Vr.T
            d = tree_o.query(r_sub @ R.T)[0].mean()
            if d < err_best:
                err_best = d
                R_best = R
                label_best = f"pca({sx},{sy})"

    # 4. Run ICP (Kabsch rigid rotation + translation) when non-trivial or to polish
    if err_best > 0.015:
        R_cur = R_best.copy()
        t_cur = np.zeros(3, dtype=np.float64)
        for _ in range(18):
            pts = r_sub @ R_cur.T + t_cur
            dists, idxs = tree_o.query(pts)
            # trim outliers above 85th percentile for robustness
            thr = np.percentile(dists, 85)
            mask = dists <= thr
            P = r_sub[mask]
            Q = o_sub[idxs[mask]]
            p_mean = P.mean(axis=0)
            q_mean = Q.mean(axis=0)
            H = (P - p_mean).T @ (Q - q_mean)
            U, _, Vt = np.linalg.svd(H)
            R_new = Vt.T @ U.T
            if np.linalg.det(R_new) < 0:
                Vt[-1, :] *= -1.0
                R_new = Vt.T @ U.T
            t_new = q_mean - R_new @ p_mean
            R_cur = R_new
            t_cur = t_new
        err_icp = tree_o.query(r_sub @ R_cur.T + t_cur)[0].mean()
        if err_icp < err_best:
            R_best = R_cur
            err_best = err_icp
            label_best += "+icp"

    # Compute exact uniform scale & translation in world coordinates from rotated raw bbox
    rot_raw = (raw_P - rctr) @ R_best.T
    _, _, rot_dim, rot_ctr = bbox_from_pts(rot_raw)
    s = float(odim.max()) / max(float(rot_dim.max()), 1e-6)
    # Check ratio match — compute bbox center translation after scaling
    scaled = (rot_raw - rot_ctr) * s + octr
    final_err = sym_err((scaled - octr) / max(float(odim.max()), 1e-6))

    # Build 4x4 matrix mapping raw world coord -> aligned world coord
    M_align = np.eye(4, dtype=np.float64)
    # p_out = ((p - rctr) @ R_best.T - rot_ctr) * s + octr
    M_align[:3, :3] = s * R_best
    M_align[:3, 3] = octr - s * (R_best @ rctr + rot_ctr)
    return M_align, label_best, float(s), float(final_err)


def cleanup_bmesh(obj, weld_dist: float, min_island_faces: int, do_weld: bool = True, fill_pinholes_sides: int = 0):
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bm.verts.ensure_lookup_table()
    bm.edges.ensure_lookup_table()
    bm.faces.ensure_lookup_table()

    before_v = len(bm.verts)
    before_f = len(bm.faces)

    if do_weld and weld_dist > 0.0:
        bmesh.ops.remove_doubles(bm, verts=bm.verts[:], dist=weld_dist)

    # Optionally seal tiny micro-pinholes (e.g. Tripo crack loops <= 6 edges) preserving silhouette & UVs
    filled_holes = 0
    if fill_pinholes_sides > 0:
        bm.edges.ensure_lookup_table()
        bnd_edges = [e for e in bm.edges if e.is_boundary]
        if bnd_edges:
            before_fill = len(bm.faces)
            bmesh.ops.holes_fill(bm, edges=bnd_edges, sides=fill_pinholes_sides)
            filled_holes = len(bm.faces) - before_fill

    # Remove zero-area degenerate faces
    degen_faces = [f for f in bm.faces if f.calc_area() < 1e-10]
    if degen_faces:
        bmesh.ops.delete(bm, geom=degen_faces, context="FACES")

    # Remove loose edges and loose verts
    loose_edges = [e for e in bm.edges if not e.link_faces]
    if loose_edges:
        bmesh.ops.delete(bm, geom=loose_edges, context="EDGES")
    loose_verts = [v for v in bm.verts if not v.link_edges]
    if loose_verts:
        bmesh.ops.delete(bm, geom=loose_verts, context="VERTS")

    # Remove confetti islands
    removed_islands = 0
    removed_faces = 0
    if min_island_faces > 1:
        bm.faces.ensure_lookup_table()
        seen = set()
        to_del = []
        for f in bm.faces:
            if f.index in seen:
                continue
            comp = []
            q = deque([f])
            seen.add(f.index)
            while q:
                cur = q.popleft()
                comp.append(cur)
                for e in cur.edges:
                    for lf in e.link_faces:
                        if lf.index not in seen:
                            seen.add(lf.index)
                            q.append(lf)
            if len(comp) < min_island_faces:
                to_del.extend(comp)
                removed_islands += 1
                removed_faces += len(comp)
        if to_del:
            bmesh.ops.delete(bm, geom=to_del, context="FACES")
            loose_edges = [e for e in bm.edges if not e.link_faces]
            if loose_edges:
                bmesh.ops.delete(bm, geom=loose_edges, context="EDGES")
            loose_verts = [v for v in bm.verts if not v.link_edges]
            if loose_verts:
                bmesh.ops.delete(bm, geom=loose_verts, context="VERTS")

    bm.normal_update()
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    bm.to_mesh(obj.data)
    bm.free()
    obj.data.update()
    for p in obj.data.polygons:
        p.use_smooth = True
    return {
        "before_v": before_v,
        "before_f": before_f,
        "after_v": len(obj.data.vertices),
        "after_f": len(obj.data.polygons),
        "filled_holes": filled_holes,
        "removed_islands": removed_islands,
        "removed_faces": removed_faces,
    }


def decimate_welded(obj, target_tris: int):
    me = obj.data
    me.calc_loop_triangles()
    cur = len(me.loop_triangles)
    if cur <= target_tris:
        return cur, "none"

    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj

    # Pass 1: preserve UV seams (and material boundaries for multi-mat meshes)
    ratio1 = max(0.02, min(1.0, float(target_tris) / float(cur)))
    mod = obj.modifiers.new(name="Decimate_UV", type="DECIMATE")
    mod.decimate_type = "COLLAPSE"
    mod.ratio = ratio1
    mod.use_collapse_triangulate = True
    delim = {"UV"}
    if len(obj.data.materials) > 1:
        delim.add("MATERIAL")
    mod.delimit = delim
    bpy.ops.object.modifier_apply(modifier=mod.name)

    obj.data.calc_loop_triangles()
    after1 = len(obj.data.loop_triangles)
    mode = f"uv_delimit({cur}->{after1})"

    # Pass 2 ONLY if still > 1.25 * target
    if after1 > int(1.25 * target_tris):
        ratio2 = max(0.02, min(1.0, float(target_tris) / float(after1)))
        mod2 = obj.modifiers.new(name="Decimate_Pass2", type="DECIMATE")
        mod2.decimate_type = "COLLAPSE"
        mod2.ratio = ratio2
        mod2.use_collapse_triangulate = True
        bpy.ops.object.modifier_apply(modifier=mod2.name)
        obj.data.calc_loop_triangles()
        after2 = len(obj.data.loop_triangles)
        mode += f"+pass2({after1}->{after2})"
        return after2, mode

    return after1, mode


def transfer_skin_weights(obj, orig_P: np.ndarray, group_names: list[str], orig_weights: list[dict]):
    tree = cKDTree(orig_P)
    # Remove any old vertex groups on the GLB mesh
    obj.vertex_groups.clear()
    vgs = [obj.vertex_groups.new(name=gn) for gn in group_names]

    mw = obj.matrix_world
    pts = np.array([(mw @ v.co)[:] for v in obj.data.vertices], dtype=np.float64)
    dists, idxs = tree.query(pts, k=4)
    if dists.ndim == 1:
        dists = dists[:, None]
        idxs = idxs[:, None]

    unweighted = 0
    for vi in range(len(pts)):
        ds = dists[vi]
        ii = idxs[vi]
        acc = {}
        if ds[0] < 1e-7:
            acc = dict(orig_weights[ii[0]])
        else:
            invs = 1.0 / ((ds + 1e-6) ** 2)
            for k_i in range(len(ii)):
                wt = float(invs[k_i])
                for gi, gw in orig_weights[ii[k_i]].items():
                    acc[gi] = acc.get(gi, 0.0) + gw * wt
        if not acc:
            # Fallback to single nearest non-empty neighbor
            nn_d, nn_i = tree.query(pts[vi], k=min(16, len(orig_P)))
            for j in (nn_i if hasattr(nn_i, "__iter__") else [nn_i]):
                if orig_weights[j]:
                    acc = dict(orig_weights[j])
                    break
        if not acc:
            unweighted += 1
            continue
        top4 = sorted(acc.items(), key=lambda kv: kv[1], reverse=True)[:4]
        total = sum(w for _, w in top4)
        if total <= 1e-8:
            unweighted += 1
            continue
        for gi, w in top4:
            vgs[gi].add([vi], float(w / total), "REPLACE")
    return unweighted


def load_image_cached(path: str, colorspace: str = "sRGB"):
    norm = os.path.abspath(path)
    for img in bpy.data.images:
        if img.filepath and os.path.abspath(bpy.path.abspath(img.filepath)) == norm:
            return img
    img = bpy.data.images.load(norm)
    try:
        img.colorspace_settings.name = colorspace
    except Exception:
        pass
    return img


def find_linked_tex_image(mat):
    if not mat or not mat.use_nodes or not mat.node_tree:
        return None
    for node in mat.node_tree.nodes:
        if node.type == "BSDF_PRINCIPLED":
            bc = node.inputs.get("Base Color")
            if bc and bc.is_linked:
                src = bc.links[0].from_node
                if src.type == "TEX_IMAGE" and src.image is not None:
                    return src.image
                # follow one hop ONLY for Mix/HueSat/Gamma color nodes (never pick Normal/ORM)
                if src.type in ("MIX", "MIX_RGB", "HUE_SAT", "GAMMA", "BRIGHTCONTRAST"):
                    for inp in src.inputs:
                        if inp.is_linked and inp.links[0].from_node.type == "TEX_IMAGE" and inp.links[0].from_node.image:
                            return inp.links[0].from_node.image
    return None


def rebuild_clean_materials(obj, spec: dict):
    """Rename material slots cleanly (zero .001 suffix!) and attach real textures."""
    tex_prefix = spec["tex_prefix"]
    preserve_glb = spec.get("preserve_glb_mat_textures", False)
    keep_raw = spec.get("keep_raw_materials", False)
    no_tex_mats = set(spec.get("no_tex_mats", []))
    rename_map = spec.get("mat_rename", {})

    if keep_raw:
        # Preserve original GLB Principled BSDF materials verbatim (e.g. whale_veil 5-slot shader setup),
        # only boosting M_Ether transparency/roughness and stripping any numeric .001 suffix.
        for slot in obj.material_slots:
            m = slot.material
            if m is None:
                continue
            clean = re.sub(r"\.\d{3}$", "", m.name)
            if clean != m.name and clean not in bpy.data.materials:
                m.name = clean
            if m.name == "M_Ether" and m.use_nodes and m.node_tree:
                bsdf = next((n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED"), None)
                if bsdf:
                    if "Roughness" in bsdf.inputs:
                        bsdf.inputs["Roughness"].default_value = 0.14
                    if "Alpha" in bsdf.inputs and not bsdf.inputs["Alpha"].is_linked:
                        bsdf.inputs["Alpha"].default_value = 0.55
                    if "Emission Strength" in bsdf.inputs:
                        bsdf.inputs["Emission Strength"].default_value = 1.8
        for m in list(bpy.data.materials):
            if m.users == 0:
                bpy.data.materials.remove(m)
        if len(obj.data.uv_layers) > 0:
            obj.data.uv_layers.active_index = 0
            obj.data.uv_layers[0].active_render = True
        return [m.name for m in obj.data.materials if m]

    # Snapshot slot info (keeping GLB's own linked Base Color image if preserve_glb=True)
    slot_infos = []
    for slot in obj.material_slots:
        m = slot.material
        if m is None:
            slot_infos.append((None, None, None))
            continue
        old_name = m.name
        if "*" in rename_map:
            target_name = rename_map["*"]
        elif old_name in rename_map:
            target_name = rename_map[old_name]
        else:
            target_name = re.sub(r"\.\d{3}$", "", old_name)
        glb_img = find_linked_tex_image(m) if preserve_glb else None
        slot_infos.append((old_name, target_name, glb_img))

    # Build fresh materials cleanly (avoiding .001 collisions!)
    created = {}
    new_slot_mats = []
    for old_name, target_name, glb_img in slot_infos:
        if target_name is None:
            new_slot_mats.append(None)
            continue
        if target_name in created:
            new_slot_mats.append(created[target_name])
            continue
        existing = bpy.data.materials.get(target_name)
        if existing is not None and existing not in created.values():
            existing.name = f"__old__{target_name}"
        mat = bpy.data.materials.new(name=target_name)
        mat.use_nodes = True
        nt = mat.node_tree
        nt.nodes.clear()
        out = nt.nodes.new("ShaderNodeOutputMaterial")
        bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
        nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])

        if target_name in no_tex_mats:
            # e.g. sm_leviathan_evo jaw/inner mouth slot
            bsdf.inputs["Base Color"].default_value = (0.06, 0.14, 0.19, 1.0)
            if "Roughness" in bsdf.inputs:
                bsdf.inputs["Roughness"].default_value = 0.38
            if "Metallic" in bsdf.inputs:
                bsdf.inputs["Metallic"].default_value = 0.12
            created[target_name] = mat
            new_slot_mats.append(mat)
            continue

        # Resolve albedo/normal/emissive from Resources/Textures/SpaceMonsters/
        albedo_path = os.path.join(TEX_DIR, f"{tex_prefix}_albedo.png")
        normal_path = os.path.join(TEX_DIR, f"{tex_prefix}_normal.png")
        emissive_path = os.path.join(TEX_DIR, f"{tex_prefix}_emissive.png")

        # Sakura dragon per-slot textures
        if spec["id"] == "sm_sakura_dragon":
            key = target_name.lower().replace("m_", "")
            cand_a = os.path.join(TEX_DIR, f"tex_sm_sakura_dragon_{key}_albedo.png")
            cand_n = os.path.join(TEX_DIR, f"tex_sm_sakura_dragon_{key}_normal.png")
            cand_e = os.path.join(TEX_DIR, f"tex_sm_sakura_dragon_{key}_emissive.png")
            if os.path.exists(cand_a):
                albedo_path = cand_a
                normal_path = cand_n
                emissive_path = cand_e

        used_img = None
        if preserve_glb and glb_img is not None and spec["id"] != "sm_sakura_dragon":
            used_img = glb_img
        elif os.path.exists(albedo_path):
            used_img = load_image_cached(albedo_path, "sRGB")
        elif glb_img is not None:
            used_img = glb_img

        if used_img is not None:
            tn = nt.nodes.new("ShaderNodeTexImage")
            tn.image = used_img
            nt.links.new(tn.outputs["Color"], bsdf.inputs["Base Color"])

        if (not preserve_glb or spec["id"] == "sm_sakura_dragon") and os.path.exists(normal_path):
            nn = nt.nodes.new("ShaderNodeTexImage")
            nn.image = load_image_cached(normal_path, "Non-Color")
            nm = nt.nodes.new("ShaderNodeNormalMap")
            nt.links.new(nn.outputs["Color"], nm.inputs["Color"])
            nt.links.new(nm.outputs["Normal"], bsdf.inputs["Normal"])

        if (not preserve_glb or spec["id"] == "sm_sakura_dragon") and os.path.exists(emissive_path):
            en = nt.nodes.new("ShaderNodeTexImage")
            en.image = load_image_cached(emissive_path, "sRGB")
            nt.links.new(en.outputs["Color"], bsdf.inputs["Emission Color"])
            if "Emission Strength" in bsdf.inputs:
                bsdf.inputs["Emission Strength"].default_value = 0.8

        if "Roughness" in bsdf.inputs:
            bsdf.inputs["Roughness"].default_value = 0.50
        if "Metallic" in bsdf.inputs:
            bsdf.inputs["Metallic"].default_value = 0.12

        created[target_name] = mat
        new_slot_mats.append(mat)

    for i, mat in enumerate(new_slot_mats):
        obj.material_slots[i].material = mat

    for m in list(bpy.data.materials):
        if m.users == 0:
            bpy.data.materials.remove(m)

    if len(obj.data.uv_layers) > 0:
        obj.data.uv_layers.active_index = 0
        obj.data.uv_layers[0].active_render = True

    return [m.name for m in obj.data.materials if m]


def export_fbx_clean(arm, mesh_obj, fbx_path: str):
    # Ensure action names are bare clip names matching original FBXs (Spawn, Idle, Move, Attack, Skill, Death)
    bare_actions = []
    for act in sorted(list(bpy.data.actions), key=lambda a: a.name):
        if "|" in act.name:
            bare = act.name.split("|")[-1]
            if bare in bpy.data.actions and bpy.data.actions[bare] != act:
                bpy.data.actions[bare].name = f"__dup__{bare}"
            act.name = bare
        act.use_fake_user = True
        bare_actions.append(act)

    # Verify rest pose before export & push each action onto its own NLA strip
    # so Blender writes bare AnimStack names (matching original FBXs & .fbx.meta takeNames!)
    strip_armature_pose(arm)
    if not arm.animation_data:
        arm.animation_data_create()
    for act in bare_actions:
        tr = arm.animation_data.nla_tracks.new()
        tr.name = act.name
        f0 = int(round(act.frame_range[0]))
        st = tr.strips.new(act.name, max(0, f0), act)
        st.name = act.name
        st.frame_end = max(st.frame_start + 1, act.frame_range[1])

    bpy.ops.object.select_all(action="DESELECT")
    arm.select_set(True)
    mesh_obj.select_set(True)
    bpy.context.view_layer.objects.active = arm

    bpy.ops.export_scene.fbx(
        filepath=fbx_path,
        use_selection=True,
        object_types={"ARMATURE", "MESH"},
        axis_forward="-Z",
        axis_up="Y",
        apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_ALL",
        bake_space_transform=False,
        add_leaf_bones=False,
        use_armature_deform_only=False,
        mesh_smooth_type="FACE",
        bake_anim=True,
        bake_anim_use_nla_strips=True,
        bake_anim_use_all_actions=False,
        bake_anim_force_startend_keying=True,
        bake_anim_step=1.0,
        bake_anim_simplify_factor=0.0,
        path_mode="COPY",
        embed_textures=True,
    )


def repair_one_monster(spec: dict) -> dict:
    mid = spec["id"]
    print(f"\n================ {mid} ================")
    backup_fbx = ensure_backup(mid)
    out_fbx = os.path.join(MODELS_DIR, f"{mid}.fbx")
    meta_info = read_meta_info(mid)

    reset_scene()
    bpy.ops.import_scene.fbx(filepath=backup_fbx, use_anim=True)

    arms = [o for o in bpy.data.objects if o.type == "ARMATURE"]
    if not arms:
        raise RuntimeError(f"{mid}: no armature found in FBX")
    arm = arms[0]
    arm_name = arm.name
    bone_count = len(arm.data.bones)

    # Save ALL 6 actions with fake_user and strip active action/NLA for rest pose
    orig_actions = sorted(bpy.data.actions, key=lambda a: a.name)
    for act in orig_actions:
        act.use_fake_user = True
    strip_armature_pose(arm)

    orig_meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    orig_P, group_names, orig_weights, omin, omax, odim, octr, orig_mats = extract_original_skin_and_bbox(
        orig_meshes, arm
    )
    orig_topo = topo_metrics(orig_meshes, arm)
    print(
        f"  BEFORE: arm={arm_name} ({bone_count}b) acts={len(orig_actions)} "
        f"v={orig_topo['verts']} f={orig_topo['faces']} bnd={orig_topo['bnd_pct']}% "
        f"isl={orig_topo['islands']} s1={orig_topo['single_f']} mats={orig_mats}"
    )

    if spec["mode"] == "inplace":
        # Sakura dragon: keep existing rigged mesh, join if >1, weld + 1-tri speck cleanup only!
        if len(orig_meshes) > 1:
            bpy.ops.object.select_all(action="DESELECT")
            for o in orig_meshes:
                o.select_set(True)
            bpy.context.view_layer.objects.active = orig_meshes[0]
            bpy.ops.object.join()
            repaired_obj = bpy.context.view_layer.objects.active
        else:
            repaired_obj = orig_meshes[0]

        repaired_obj.name = f"{mid}_Mesh"
        clean_stats = cleanup_bmesh(
            repaired_obj,
            weld_dist=spec["weld_dist"],
            min_island_faces=spec["min_island_faces"],
            do_weld=True,
        )
        # Re-normalize/check weights (preserve original weights; verify zero unweighted)
        align_info = {"label": "inplace", "scale": 1.0, "chamfer_err": 0.0}
        dec_mode = "none (inplace)"
        fbx_mats = rebuild_clean_materials(repaired_obj, spec)
    else:
        # Remove old shredded meshes (keep armature + actions!)
        for o in orig_meshes:
            me = o.data
            bpy.data.objects.remove(o, do_unlink=True)
            if me and me.users == 0:
                bpy.data.meshes.remove(me)
        # Purge orphan materials so GLB materials get clean names
        for m in list(bpy.data.materials):
            if m.users == 0:
                bpy.data.materials.remove(m)

        # Snapshot existing objects/actions/armatures BEFORE glTF import
        prev_objs = set(bpy.data.objects)
        prev_acts = set(bpy.data.actions)
        prev_arms = set(bpy.data.armatures)

        glb_path = os.path.join(RAW_DIR, spec["glb"])
        if not os.path.exists(glb_path):
            raise FileNotFoundError(f"Missing raw GLB: {glb_path}")
        bpy.ops.import_scene.gltf(filepath=glb_path)

        new_objs = [o for o in bpy.data.objects if o not in prev_objs]
        new_acts = [a for a in bpy.data.actions if a not in prev_acts]
        new_arms = [a for a in bpy.data.armatures if a not in prev_arms]

        # Collect valid raw meshes (skip icosphere helpers)
        raw_meshes = [
            o for o in new_objs if o.type == "MESH" and "icosphere" not in o.name.lower()
        ]
        if not raw_meshes:
            raise RuntimeError(f"{mid}: no meshes imported from {spec['glb']}")

        # Unparent raw meshes keeping world transform
        for o in raw_meshes:
            mw = o.matrix_world.copy()
            o.parent = None
            o.matrix_world = mw
            # Clear raw vertex groups/armature modifiers
            o.vertex_groups.clear()
            for mod in list(o.modifiers):
                o.modifiers.remove(mod)
            # Normalize primary UV name to 'UVMap' so join preserves UV0 uniformly!
            if len(o.data.uv_layers) > 0:
                o.data.uv_layers[0].name = "UVMap"
                o.data.uv_layers.active_index = 0

        # Delete ALL raw GLB non-kept objects (icospheres, empties, raw armatures) & raw actions
        kept_set = set(raw_meshes)
        for o in new_objs:
            if o not in kept_set:
                bpy.data.objects.remove(o, do_unlink=True)
        for a in new_acts:
            bpy.data.actions.remove(a)
        for ar in new_arms:
            if ar.users == 0:
                bpy.data.armatures.remove(ar)

        # Join sub-meshes cleanly into ONE mesh object
        bpy.ops.object.select_all(action="DESELECT")
        for o in raw_meshes:
            o.select_set(True)
        bpy.context.view_layer.objects.active = raw_meshes[0]
        if len(raw_meshes) > 1:
            bpy.ops.object.join()
        repaired_obj = bpy.context.view_layer.objects.active
        repaired_obj.name = f"{mid}_Mesh"
        bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

        # Align raw mesh EXACTLY to original FBX mesh (orientation + uniform scale + center)
        raw_P = world_verts_array([repaired_obj])
        M_align, align_label, align_scale, chamfer_err = compute_best_alignment(raw_P, orig_P)
        M_bl = Matrix([list(row) for row in M_align])
        for v in repaired_obj.data.vertices:
            v.co = M_bl @ v.co
        repaired_obj.data.update()
        align_info = {"label": align_label, "scale": round(align_scale, 5), "chamfer_err": round(chamfer_err, 5)}
        print(f"  ALIGN: {align_label} scale={align_scale:.4f} chamfer_err={chamfer_err:.4f}")

        # Weld FIRST + optional micro-pinhole seal + remove loose/degenerate + recalc normals
        weld_stats = cleanup_bmesh(
            repaired_obj,
            weld_dist=spec["weld_dist"],
            min_island_faces=0,  # remove confetti islands AFTER decimate
            do_weld=True,
            fill_pinholes_sides=spec.get("fill_pinholes_sides", 0),
        )
        print(
            f"  WELD: v {weld_stats['before_v']}->{weld_stats['after_v']} "
            f"f {weld_stats['before_f']}->{weld_stats['after_f']} "
            f"filled_holes={weld_stats.get('filled_holes', 0)}"
        )

        # Decimate preserving UV seams (2nd pass ONLY if > 1.25 * target)
        after_tris, dec_mode = decimate_welded(repaired_obj, spec["target_tris"])
        print(f"  DECIMATE: {dec_mode}")

        # Post-decimate cleanup: loose verts/edges, confetti islands (< 8 faces), recalc normals, smooth shade
        clean_stats = cleanup_bmesh(
            repaired_obj,
            weld_dist=0.0,
            min_island_faces=spec["min_island_faces"],
            do_weld=False,
        )
        print(
            f"  POST-CLEAN: f {clean_stats['before_f']}->{clean_stats['after_f']} "
            f"removed_isl={clean_stats['removed_islands']} ({clean_stats['removed_faces']}f)"
        )

        # Transfer skin weights via cKDTree k=4 IDW (top-4 normalized -> 0 unweighted)
        unw = transfer_skin_weights(repaired_obj, orig_P, group_names, orig_weights)
        if unw > 0:
            print(f"  WARN unweighted={unw}")

        # Clean materials (zero .001 suffix)
        fbx_mats = rebuild_clean_materials(repaired_obj, spec)

        # Parent to original Armature with Armature modifier
        repaired_obj.parent = arm
        repaired_obj.matrix_parent_inverse = arm.matrix_world.inverted() @ repaired_obj.matrix_world
        arm_mod = repaired_obj.modifiers.new(name="Armature", type="ARMATURE")
        arm_mod.object = arm

    # Ensure clean scene actions count matches 6
    if len(bpy.data.actions) != len(orig_actions):
        print(f"  WARN action count changed: {len(orig_actions)} -> {len(bpy.data.actions)}")

    # Export FBX
    export_fbx_clean(arm, repaired_obj, out_fbx)

    # Re-import exported FBX to verify ACTUAL disk contents!
    reset_scene()
    bpy.ops.import_scene.fbx(filepath=out_fbx, use_anim=True)
    v_arms = [o for o in bpy.data.objects if o.type == "ARMATURE"]
    v_meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    v_arm = v_arms[0]
    strip_armature_pose(v_arm)
    v_topo = topo_metrics(v_meshes, v_arm)
    v_P = world_verts_array(v_meshes)
    vmin, vmax, vdim, vctr = bbox_from_pts(v_P)
    dim_err = np.abs(vdim - odim) / np.maximum(odim, 1e-6)
    bbox_err_pct = round(100.0 * float(dim_err.max()), 2)
    v_mats = sorted({m.name for o in v_meshes for m in o.data.materials if m})
    v_acts = sorted(a.name for a in bpy.data.actions)
    anim_stacks = read_fbx_anim_stacks(out_fbx)
    meta_after = read_meta_info(mid)

    dot001 = [m for m in v_mats if re.search(r"\.\d{3}$", m)]
    res = {
        "id": mid,
        "fbx_size_mb": round(os.path.getsize(out_fbx) / (1024 * 1024), 2),
        "before": orig_topo,
        "after": v_topo,
        "align": align_info,
        "decimate": dec_mode,
        "post_clean": clean_stats,
        "bones": len(v_arm.data.bones),
        "actions_count": len(v_acts),
        "actions": v_acts,
        "anim_stacks": anim_stacks,
        "bbox_orig": [round(float(x), 3) for x in odim],
        "bbox_after": [round(float(x), 3) for x in vdim],
        "bbox_err_pct": bbox_err_pct,
        "fbx_mats": v_mats,
        "meta_mats": meta_after["meta_mats"],
        "meta_guid_intact": (meta_info["guid"] == meta_after["guid"]),
        "dot001_mats": dot001,
    }
    print(
        f"  VERIFY: v={v_topo['verts']} f={v_topo['faces']} bnd={v_topo['bnd_pct']}% "
        f"isl={v_topo['islands']} s1={v_topo['single_f']} dup={v_topo['dup_pct']}% "
        f"unw={v_topo['unweighted']} bones={res['bones']} acts={res['actions_count']} "
        f"stacks={anim_stacks} bbox_err={bbox_err_pct}% mats={v_mats}"
    )
    return res


def setup_cycles_backface_cull_scene():
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = 24
    scene.cycles.use_denoising = False
    scene.cycles.max_bounces = 4
    scene.cycles.diffuse_bounces = 2
    scene.cycles.glossy_bounces = 2
    scene.cycles.transparent_max_bounces = 8
    scene.render.resolution_x = 640
    scene.render.resolution_y = 640
    scene.render.resolution_percentage = 100
    scene.view_settings.view_transform = "Standard"
    scene.view_settings.exposure = 0.0

    world = bpy.data.worlds.new("QA_World")
    scene.world = world
    world.use_nodes = True
    nt = world.node_tree
    bg = nt.nodes.get("Background")
    if bg:
        bg.inputs["Color"].default_value = (0.09, 0.11, 0.16, 1.0)
        bg.inputs["Strength"].default_value = 0.9

    # Three-point studio lighting
    def add_area(name, loc, target, energy, size, color):
        ld = bpy.data.lights.new(name=name, type="AREA")
        ld.energy = energy
        ld.size = size
        ld.color = color
        lo = bpy.data.objects.new(name=name, object_data=ld)
        scene.collection.objects.link(lo)
        lo.location = loc
        direction = Vector(target) - Vector(loc)
        lo.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()
        return lo

    add_area("Key", (6.0, -6.5, 6.0), (0, 0, 0), 420.0, 5.0, (1.0, 0.97, 0.92))
    add_area("Fill", (-6.5, -4.0, 2.5), (0, 0, 0), 210.0, 6.0, (0.72, 0.85, 1.0))
    add_area("Rim", (0.0, 7.0, 4.5), (0, 0, 0), 280.0, 5.0, (0.95, 0.82, 1.0))


def apply_backface_cull_shader(mat, albedo_path: str | None = None, emissive_path: str | None = None, is_ether: bool = False, solid_color=None):
    """Unity backface culling: ShaderNodeNewGeometry.Backfacing -> MixShader(Principled, Transparent)."""
    if mat is None:
        return
    # Grab existing Base Color image before rebuilding
    existing_img = find_linked_tex_image(mat)
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()

    out = nt.nodes.new("ShaderNodeOutputMaterial")
    mix = nt.nodes.new("ShaderNodeMixShader")
    geom = nt.nodes.new("ShaderNodeNewGeometry")
    transp = nt.nodes.new("ShaderNodeBsdfTransparent")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")

    bsdf.inputs["Roughness"].default_value = 0.22 if is_ether else 0.50
    bsdf.inputs["Metallic"].default_value = 0.08

    if solid_color is not None:
        bsdf.inputs["Base Color"].default_value = solid_color
    else:
        img = None
        if albedo_path and os.path.exists(albedo_path):
            img = load_image_cached(albedo_path, "sRGB")
        elif existing_img is not None:
            img = existing_img

        if img is not None:
            tex = nt.nodes.new("ShaderNodeTexImage")
            tex.image = img
            nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
        elif is_ether:
            bsdf.inputs["Base Color"].default_value = (0.35, 0.72, 0.95, 1.0)
        else:
            bsdf.inputs["Base Color"].default_value = (0.75, 0.78, 0.85, 1.0)

    if emissive_path and os.path.exists(emissive_path):
        etex = nt.nodes.new("ShaderNodeTexImage")
        etex.image = load_image_cached(emissive_path, "sRGB")
        nt.links.new(etex.outputs["Color"], bsdf.inputs["Emission Color"])
        if "Emission Strength" in bsdf.inputs:
            bsdf.inputs["Emission Strength"].default_value = 1.6

    if is_ether:
        # Show translucent ghost veil so internal skeleton, coral reef, and seaweed are clearly visible!
        mix_ether = nt.nodes.new("ShaderNodeMixShader")
        mix_ether.inputs["Fac"].default_value = 0.68
        nt.links.new(bsdf.outputs["BSDF"], mix_ether.inputs[1])
        nt.links.new(transp.outputs["BSDF"], mix_ether.inputs[2])
        nt.links.new(geom.outputs["Backfacing"], mix.inputs["Fac"])
        nt.links.new(mix_ether.outputs["Shader"], mix.inputs[1])
        nt.links.new(transp.outputs["BSDF"], mix.inputs[2])
    else:
        nt.links.new(geom.outputs["Backfacing"], mix.inputs["Fac"])
        nt.links.new(bsdf.outputs["BSDF"], mix.inputs[1])
        nt.links.new(transp.outputs["BSDF"], mix.inputs[2])
    nt.links.new(mix.outputs["Shader"], out.inputs["Surface"])


def render_qa_cell(spec: dict, res_entry: dict | None) -> str:
    mid = spec["id"]
    os.makedirs(QA_CELLS_DIR, exist_ok=True)
    out_png = os.path.join(QA_CELLS_DIR, f"{mid}.png")
    fbx_path = os.path.join(MODELS_DIR, f"{mid}.fbx")

    reset_scene()
    bpy.ops.import_scene.fbx(filepath=fbx_path, use_anim=True)
    arms = [o for o in bpy.data.objects if o.type == "ARMATURE"]
    if arms:
        strip_armature_pose(arms[0])
    meshes = [o for o in bpy.data.objects if o.type == "MESH"]

    # Apply Unity backface culling + real albedo textures
    preserve_glb = spec.get("preserve_glb_mat_textures", False)
    no_tex_mats = set(spec.get("no_tex_mats", []))
    seen_mats = set()
    for o in meshes:
        for slot in o.material_slots:
            m = slot.material
            if m is None or m.name in seen_mats:
                continue
            seen_mats.add(m.name)
            alb = None
            emi = None
            solid_col = None
            is_ether = (m.name == "M_Ether")
            if m.name in no_tex_mats:
                solid_col = (0.06, 0.14, 0.19, 1.0)
            elif mid == "sm_sakura_dragon":
                key = re.sub(r"\.\d{3}$", "", m.name).lower().replace("m_", "")
                cand = os.path.join(TEX_DIR, f"tex_sm_sakura_dragon_{key}_albedo.png")
                if os.path.exists(cand):
                    alb = cand
            elif not preserve_glb:
                cand = os.path.join(TEX_DIR, f"{spec['tex_prefix']}_albedo.png")
                if os.path.exists(cand):
                    alb = cand
                cand_e = os.path.join(TEX_DIR, f"{spec['tex_prefix']}_emissive.png")
                if mid == "sm_leviathan_evo" and os.path.exists(cand_e):
                    emi = cand_e
            apply_backface_cull_shader(m, alb, emi, is_ether=is_ether, solid_color=solid_col)

    pts = world_verts_array(meshes)
    mn, mx, dim, ctr = bbox_from_pts(pts)
    radius = float(np.linalg.norm(dim)) * 0.5

    setup_cycles_backface_cull_scene()
    cam_data = bpy.data.cameras.new("QA_Cam")
    cam_data.lens = 42.0
    cam_obj = bpy.data.objects.new("QA_Cam", cam_data)
    bpy.context.scene.collection.objects.link(cam_obj)
    bpy.context.scene.camera = cam_obj

    # 3/4 hero angle
    dist = max(3.5, radius * 2.55)
    view_dir = Vector((0.72, -0.82, 0.42)).normalized()
    target = Vector((float(ctr[0]), float(ctr[1]), float(ctr[2])))
    cam_obj.location = target + view_dir * dist
    cam_obj.rotation_euler = (target - cam_obj.location).to_track_quat("-Z", "Y").to_euler()

    bpy.context.scene.render.filepath = out_png
    bpy.ops.render.render(write_still=True)
    return out_png


def build_contact_sheet(cell_paths: list[str], report_map: dict):
    cw, ch = 640, 640
    cols, rows = 3, 3
    sheet = Image.new("RGB", (cw * cols, ch * rows), (18, 22, 32))
    draw = ImageDraw.Draw(sheet)
    try:
        font = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 20)
        font_sm = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf", 16)
    except Exception:
        font = ImageFont.load_default()
        font_sm = font

    for idx, (spec, png_path) in enumerate(zip(MONSTER_SPECS, cell_paths)):
        r, c = divmod(idx, cols)
        x0, y0 = c * cw, r * ch
        if png_path and os.path.exists(png_path):
            im = Image.open(png_path).convert("RGB").resize((cw, ch))
            sheet.paste(im, (x0, y0))
        entry = report_map.get(spec["id"])
        draw.rectangle([x0, y0, x0 + cw, y0 + 56], fill=(10, 14, 22))
        draw.text((x0 + 10, y0 + 6), spec["id"], fill=(240, 245, 255), font=font)
        if entry:
            a = entry["after"]
            b = entry["before"]
            line2 = (
                f"f={a['faces']} bnd {b['bnd_pct']}%->{a['bnd_pct']}% "
                f"isl={a['islands']} s1={a['single_f']} unw={a['unweighted']} "
                f"err={entry['bbox_err_pct']}%"
            )
            col = (110, 240, 150) if a["bnd_pct"] <= 1.0 else (255, 215, 110)
            draw.text((x0 + 10, y0 + 31), line2, fill=col, font=font_sm)

    sheet.save(QA_SHEET_PATH)
    print(f"\nQA CONTACT SHEET SAVED: {QA_SHEET_PATH}")


def main():
    only, qa_only, skip_qa = parse_args()
    specs = [s for s in MONSTER_SPECS if only is None or s["id"] in only]

    # Load previous report if doing partial --only run
    report_map = {}
    if os.path.exists(REPORT_PATH):
        try:
            for item in json.load(open(REPORT_PATH)):
                report_map[item["id"]] = item
        except Exception:
            pass

    if not qa_only:
        for spec in specs:
            res = repair_one_monster(spec)
            report_map[spec["id"]] = res

        ordered_report = [report_map[s["id"]] for s in MONSTER_SPECS if s["id"] in report_map]
        with open(REPORT_PATH, "w", encoding="utf-8") as fh:
            json.dump(ordered_report, fh, indent=2)
        print(f"\nREPORT SAVED: {REPORT_PATH}")

    if not skip_qa:
        cell_paths = []
        for spec in MONSTER_SPECS:
            out_png = os.path.join(QA_CELLS_DIR, f"{spec['id']}.png")
            if qa_only or only is None or spec["id"] in only or not os.path.exists(out_png):
                out_png = render_qa_cell(spec, report_map.get(spec["id"]))
            cell_paths.append(out_png)
        build_contact_sheet(cell_paths, report_map)


if __name__ == "__main__":
    main()
