"""
Fix Phase 1 Khar'Dun beast FBX skinning, extreme joint bends, and crab death flip.

Exclusive targets:
  - Game/Assets/Resources/Models/KharDun/monster_devorador_crosta.fbx
  - Game/Assets/Resources/Models/KharDun/monster_besouro_cristal.fbx
  - Game/Assets/Resources/Models/KharDun/monster_besta_crosta.fbx
  - Game/Assets/Resources/Models/KharDun/monster_dragao_tres_cabecas.fbx
  - Game/Assets/Resources/Models/KharDun/monster_escorpiao_cristal.fbx
  - Game/Assets/Resources/Models/KharDun/monster_planta_carnivora.fbx
  - Game/Assets/Resources/Models/KharDun/monster_sapo_automato.fbx

Never modifies .fbx.meta, vertex counts, UVs, materials, bone names, or rest transforms.
Preserves exact binary FBX AnimStack take names and frame ranges matching sibling .fbx.meta.

Key technique:
  1. Model-specific anatomical weight cleanup using smoothstep ramps (zero hard spatial cliffs).
  2. Full-weight Laplacian smoothing (no premature max-4 truncation discontinuity inside loop).
  3. Anatomical animation fixes (crab death flat collapse + L4/R4 +-28 deg clamp; gentle dragon/plant bends).
  4. Vectorized NumPy LBS stretch-guided adaptive relaxation across ALL clips & dense frames,
     which resolves max-4 rank-swap discontinuities and sliver-edge tears monotonically until
     every edge across every clip is safely below the target ratio.
  5. Re-import verification in Blender using real evaluated depsgraph + binary AnimStack check.

Run with:
  env -u PYTHONPATH -u PYTHONHOME /usr/bin/blender --background --python BlenderSource/Scripts/fix_phase1_beasts_aaa.py
"""

from __future__ import annotations

import math
import os
import re
import shutil
import sys
from collections import defaultdict
from pathlib import Path
from typing import Callable, Dict, List, Optional, Sequence, Set, Tuple

import bpy
import numpy as np
from mathutils import Euler, Quaternion, Vector

REPO_ROOT = Path(__file__).resolve().parents[2]
MODELS_DIR = REPO_ROOT / "Game" / "Assets" / "Resources" / "Models" / "KharDun"
BACKUP_DIR = Path(os.environ["BEAST_BACKUP_DIR"]) if os.environ.get("BEAST_BACKUP_DIR") else None

TARGET_TARGETS: Dict[str, float] = {
    "monster_devorador_crosta.fbx": 1.95,
    "monster_besouro_cristal.fbx": 1.90,
    "monster_besta_crosta.fbx": 1.90,
    "monster_dragao_tres_cabecas.fbx": 1.95,
    "monster_escorpiao_cristal.fbx": 1.85,
    "monster_planta_carnivora.fbx": 1.90,
    "monster_sapo_automato.fbx": 1.80,
}


# ---------------------------------------------------------------------------
# Metadata & Binary FBX Helpers
# ---------------------------------------------------------------------------
def clear_scene() -> None:
    bpy.ops.wm.read_factory_settings(use_empty=True)


def read_fbx_anim_stacks(fbx_path: Path) -> List[str]:
    raw = fbx_path.read_bytes()
    matches = re.findall(rb"([\x20-\x7e]{1,160})\x00\x01AnimStack", raw)
    out: List[str] = []
    seen: Set[str] = set()
    for m in matches:
        s = m.decode("ascii", errors="ignore").strip()
        if s and s not in seen:
            seen.add(s)
            out.append(s)
    return out


def read_meta_clips(meta_path: Path) -> List[Dict[str, object]]:
    txt = meta_path.read_text(encoding="utf-8")
    m = re.search(r"clipAnimations:(.*?)isReadable:", txt, re.S)
    if not m:
        return []
    clips: List[Dict[str, object]] = []
    for c in re.split(r"\n    - serializedVersion:", m.group(1))[1:]:
        cname = re.search(r"\n      name: (.*)", c)
        tname = re.search(r"\n      takeName: (.*)", c)
        ff = re.search(r"\n      firstFrame: (.*)", c)
        lf = re.search(r"\n      lastFrame: (.*)", c)
        if tname:
            clips.append({
                "name": cname.group(1).strip() if cname else tname.group(1).strip(),
                "takeName": tname.group(1).strip(),
                "firstFrame": float(ff.group(1).strip()) if ff else 0.0,
                "lastFrame": float(lf.group(1).strip()) if lf else 0.0,
            })
    return clips


def map_actions_to_takes(
    actions: Sequence[bpy.types.Action],
    fbx_stacks: Sequence[str],
    meta_clips: Sequence[Dict[str, object]],
    arm_name: str,
) -> List[Tuple[bpy.types.Action, str, int, int]]:
    expected_takes = [str(c["takeName"]) for c in meta_clips] if meta_clips else list(fbx_stacks)
    meta_by_take = {str(c["takeName"]): c for c in meta_clips}

    def strip_prefixes(s: str) -> str:
        cur = s
        for _ in range(3):
            if cur.startswith(arm_name + "|"):
                cur = cur[len(arm_name) + 1:]
            elif cur.startswith("Armature|"):
                cur = cur[len("Armature|"):]
            elif "|" in cur:
                cur = cur.split("|", 1)[1]
            else:
                break
        return cur

    used: Set[str] = set()
    result: List[Tuple[bpy.types.Action, str, int, int]] = []
    for act in sorted(actions, key=lambda a: a.name):
        chosen: Optional[str] = None
        if act.name.startswith(arm_name + "|"):
            cand = act.name[len(arm_name) + 1:]
            if cand in expected_takes and cand not in used:
                chosen = cand
        if chosen is None and act.name in expected_takes and act.name not in used:
            chosen = act.name
        if chosen is None:
            short = strip_prefixes(act.name)
            for t in expected_takes:
                if t not in used and strip_prefixes(t) == short:
                    chosen = t
                    break
        if chosen is None:
            short_l = strip_prefixes(act.name).lower()
            for t in expected_takes:
                if t not in used and strip_prefixes(t).lower() == short_l:
                    chosen = t
                    break
        if chosen is None:
            raise RuntimeError(f"Could not match action {act.name!r} to {expected_takes}")
        used.add(chosen)
        f0, f1 = int(round(act.frame_range[0])), int(round(act.frame_range[1]))
        mc = meta_by_take.get(chosen)
        span = int(round(float(mc["lastFrame"]) - float(mc["firstFrame"]))) if mc else (f1 - f0)
        result.append((act, chosen, f0, f0 + span))

    if len(result) != len(expected_takes):
        raise RuntimeError(f"Take count mismatch: {len(result)} vs {len(expected_takes)}")
    return result


# ---------------------------------------------------------------------------
# Diagnostics & Integrity Helpers
# ---------------------------------------------------------------------------
def get_primary_armature_and_meshes() -> Tuple[bpy.types.Object, List[bpy.types.Object]]:
    arms = [o for o in bpy.data.objects if o.type == "ARMATURE"]
    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    if len(arms) != 1:
        raise RuntimeError(f"Expected 1 armature, found {len(arms)}: {[a.name for a in arms]}")
    if not meshes:
        raise RuntimeError("No mesh objects found")
    return arms[0], meshes


def check_weight_hygiene(mesh_obj: bpy.types.Object, arm_obj: bpy.types.Object) -> Tuple[int, int, int]:
    bone_names = {b.name for b in arm_obj.data.bones}
    idx_to_name = {vg.index: vg.name for vg in mesh_obj.vertex_groups}
    unweighted = 0
    max_g = 0
    non_norm = 0
    for v in mesh_obj.data.vertices:
        gs = [g.weight for g in v.groups if idx_to_name.get(g.group) in bone_names and g.weight > 1e-6]
        if not gs:
            unweighted += 1
        if len(gs) > max_g:
            max_g = len(gs)
        if gs and abs(sum(gs) - 1.0) > 2e-3:
            non_norm += 1
    return unweighted, max_g, non_norm


def snapshot_model_integrity(arm_obj: bpy.types.Object, mesh_objs: Sequence[bpy.types.Object]) -> Dict[str, object]:
    return {
        "bones": [(b.name, tuple(b.head_local), tuple(b.tail_local)) for b in arm_obj.data.bones],
        "materials": sorted(m.name for m in bpy.data.materials),
        "meshes": {
            m.name: {
                "verts": len(m.data.vertices),
                "edges": len(m.data.edges),
                "polys": len(m.data.polygons),
                "uvs": [u.name for u in m.data.uv_layers],
            }
            for m in mesh_objs
        },
        "has_packed": any(getattr(img, "packed_file", None) is not None for img in bpy.data.images),
        "fps": bpy.context.scene.render.fps,
    }


def measure_action_stretch(
    mesh_obj: bpy.types.Object,
    arm_obj: bpy.types.Object,
    action: bpy.types.Action,
    sample_5pt: bool = True,
    dense_steps: int = 16,
) -> Tuple[float, Tuple[int, int, int, float, float]]:
    old_pose = arm_obj.data.pose_position
    arm_obj.data.pose_position = "REST"
    bpy.context.view_layer.update()
    deps = bpy.context.evaluated_depsgraph_get()
    eo = mesh_obj.evaluated_get(deps)
    rm = eo.to_mesh()
    edges = [(e.vertices[0], e.vertices[1]) for e in rm.edges]
    rv = [v.co.copy() for v in rm.vertices]
    rlens = [(rv[a] - rv[b]).length for a, b in edges]
    eo.to_mesh_clear()

    arm_obj.data.pose_position = "POSE"
    arm_obj.animation_data_create()
    arm_obj.animation_data.action = action
    for pb in arm_obj.pose.bones:
        pb.location = (0.0, 0.0, 0.0)
        pb.rotation_quaternion = (1.0, 0.0, 0.0, 0.0)
        pb.rotation_euler = (0.0, 0.0, 0.0)
        pb.scale = (1.0, 1.0, 1.0)

    f0, f1 = int(round(action.frame_range[0])), int(round(action.frame_range[1]))
    frames: Set[int] = set()
    if sample_5pt:
        for t in (0.0, 0.25, 0.5, 0.75, 1.0):
            frames.add(int(round(f0 + (f1 - f0) * t)))
    if dense_steps > 0:
        for i in range(dense_steps + 1):
            frames.add(int(round(f0 + (f1 - f0) * (i / dense_steps))))
        frames.add(f0)
        frames.add(f1)

    max_ratio = 0.0
    worst = (f0, -1, -1, 0.0, 0.0)
    for f in sorted(frames):
        bpy.context.scene.frame_set(f)
        bpy.context.view_layer.update()
        deps = bpy.context.evaluated_depsgraph_get()
        eo = mesh_obj.evaluated_get(deps)
        cm = eo.to_mesh()
        cv = cm.vertices
        for (a, b), rlen in zip(edges, rlens):
            if rlen < 1e-5:
                continue
            clen = (cv[a].co - cv[b].co).length
            ratio = clen / rlen
            if ratio > max_ratio:
                max_ratio = ratio
                worst = (f, a, b, rlen, clen)
        eo.to_mesh_clear()

    arm_obj.data.pose_position = old_pose
    return max_ratio, worst


def eval_mesh_world_z_bounds(
    mesh_obj: bpy.types.Object,
    arm_obj: bpy.types.Object,
    action: bpy.types.Action,
    frame: int,
) -> Tuple[float, float]:
    arm_obj.data.pose_position = "POSE"
    arm_obj.animation_data_create()
    arm_obj.animation_data.action = action
    bpy.context.scene.frame_set(frame)
    bpy.context.view_layer.update()
    deps = bpy.context.evaluated_depsgraph_get()
    eo = mesh_obj.evaluated_get(deps)
    em = eo.to_mesh()
    mw = mesh_obj.matrix_world
    zs = [(mw @ v.co).z for v in em.vertices]
    eo.to_mesh_clear()
    return min(zs), max(zs)


# ---------------------------------------------------------------------------
# NumPy Weight Matrix Operations + LBS Stretch-Guided Adaptive Relaxation
# ---------------------------------------------------------------------------
def smoothstep(edge0: float, edge1: float, x: float) -> float:
    if edge0 > edge1:
        return 1.0 - smoothstep(edge1, edge0, x)
    t = max(0.0, min(1.0, (x - edge0) / max(1e-6, edge1 - edge0)))
    return t * t * (3.0 - 2.0 * t)


def weights_to_matrix(mesh_obj: bpy.types.Object, bone_names: Sequence[str]) -> np.ndarray:
    n_v = len(mesh_obj.data.vertices)
    n_b = len(bone_names)
    b_idx = {bn: i for i, bn in enumerate(bone_names)}
    vg_to_b = {vg.index: b_idx[vg.name] for vg in mesh_obj.vertex_groups if vg.name in b_idx}
    W = np.zeros((n_v, n_b), dtype=np.float64)
    for vi, v in enumerate(mesh_obj.data.vertices):
        for g in v.groups:
            bi = vg_to_b.get(g.group)
            if bi is not None and g.weight > 1e-6:
                W[vi, bi] = g.weight
    # Guarantee no zero rows
    row_sums = W.sum(axis=1)
    if np.any(row_sums < 1e-8):
        W[row_sums < 1e-8, 0] = 1.0
    else:
        W /= row_sums[:, None]
    return W


def matrix_to_weights(mesh_obj: bpy.types.Object, bone_names: Sequence[str], W: np.ndarray) -> None:
    vg_map = {vg.name: vg for vg in mesh_obj.vertex_groups}
    for bn in bone_names:
        if bn not in vg_map:
            vg_map[bn] = mesh_obj.vertex_groups.new(name=bn)
    all_vidx = list(range(len(mesh_obj.data.vertices)))
    for bn in bone_names:
        vg_map[bn].remove(all_vidx)
    n_v, n_b = W.shape
    for bi, bn in enumerate(bone_names):
        vg = vg_map[bn]
        nz = np.nonzero(W[:, bi] > 1e-6)[0]
        for vi in nz:
            vg.add([int(vi)], float(W[vi, bi]), "REPLACE")


def limit_and_normalize_matrix(W: np.ndarray, max_influences: int = 4, fallback_idx: int = 0) -> np.ndarray:
    W = np.maximum(W, 0.0)
    n_v, n_b = W.shape
    if n_b > max_influences:
        # Keep strictly top max_influences per vertex
        part = np.argpartition(W, -max_influences, axis=1)[:, :-max_influences]
        rows = np.arange(n_v)[:, None]
        W[rows, part] = 0.0
    W[W < 1e-5] = 0.0
    s = W.sum(axis=1)
    bad = s < 1e-8
    if np.any(bad):
        W[bad, fallback_idx] = 1.0
        s[bad] = 1.0
    W /= s[:, None]
    return W


def build_edge_arrays(mesh_obj: bpy.types.Object) -> Tuple[np.ndarray, np.ndarray, np.ndarray, np.ndarray]:
    me = mesh_obj.data
    coords = np.array([list(v.co) for v in me.vertices], dtype=np.float64)
    ea = np.array([e.vertices[0] for e in me.edges], dtype=np.int32)
    eb = np.array([e.vertices[1] for e in me.edges], dtype=np.int32)
    rlens = np.linalg.norm(coords[ea] - coords[eb], axis=1)
    return coords, ea, eb, rlens


def laplacian_smooth_matrix(
    W: np.ndarray,
    ea: np.ndarray,
    eb: np.ndarray,
    passes: int = 12,
    alpha: float = 0.55,
) -> np.ndarray:
    """Full-weight Jacobi Laplacian smoothing (no premature max-4 cutoff inside loop)."""
    n_v = W.shape[0]
    deg = np.zeros(n_v, dtype=np.float64)
    np.add.at(deg, ea, 1.0)
    np.add.at(deg, eb, 1.0)
    safe_deg = np.where(deg > 0, deg, 1.0)[:, None]
    cur = W.copy()
    for _ in range(passes):
        acc = np.zeros_like(cur)
        np.add.at(acc, ea, cur[eb])
        np.add.at(acc, eb, cur[ea])
        acc /= safe_deg
        has_nb = (deg > 0)[:, None]
        cur = np.where(has_nb, (1.0 - alpha) * cur + alpha * acc, cur)
    s = cur.sum(axis=1)
    cur /= np.where(s > 1e-8, s, 1.0)[:, None]
    return cur


def transfer_smooth(
    W: np.ndarray,
    src_idx: int,
    dst_indices: Sequence[int],
    amount: float,
) -> None:
    """Transfer `amount` fraction (0..1) of src bone weight uniformly to dst bones on a single vertex row."""
    if amount <= 1e-6:
        return
    if not dst_indices:
        return
    take = W[src_idx] * amount
    W[src_idx] -= take
    share = take / len(dst_indices)
    for di in dst_indices:
        W[di] += share


def apply_smooth_lr_ramp(
    coords: np.ndarray,
    W: np.ndarray,
    bone_idx: Dict[str, int],
    lr_pairs: Sequence[Tuple[str, str]],
    pos_x_is_left: bool,
    inner_x: float,
    outer_x: float,
    fallback_left: Optional[str] = None,
    fallback_right: Optional[str] = None,
) -> None:
    """Smoothly ramp wrong-side bone weight down to 0 between |x|=inner_x and |x|=outer_x."""
    for vi in range(len(coords)):
        x = float(coords[vi, 0])
        ax = abs(x)
        if ax <= inner_x:
            continue
        amt = smoothstep(inner_x, outer_x, ax)
        is_left = (x > 0.0) if pos_x_is_left else (x < 0.0)
        row = W[vi]
        for bl, br in lr_pairs:
            il, ir = bone_idx[bl], bone_idx[br]
            if is_left and row[ir] > 1e-6:
                dst = [bone_idx[fallback_left]] if fallback_left else [il]
                transfer_smooth(row, ir, dst, amt)
            elif (not is_left) and row[il] > 1e-6:
                dst = [bone_idx[fallback_right]] if fallback_right else [ir]
                transfer_smooth(row, il, dst, amt)
    s = W.sum(axis=1)
    W /= np.where(s > 1e-8, s, 1.0)[:, None]


def collect_lbs_skin_matrices(
    mesh_obj: bpy.types.Object,
    arm_obj: bpy.types.Object,
    bone_names: Sequence[str],
    actions: Sequence[bpy.types.Action],
    dense_steps: int = 16,
) -> Tuple[List[np.ndarray], np.ndarray]:
    """
    Collect exact Blender LBS skinning matrices M[f, b] (4x4) in mesh local space
    for every sampled frame across all actions.
    """
    mesh_to_arm = arm_obj.matrix_world.inverted() @ mesh_obj.matrix_world
    arm_to_mesh = mesh_to_arm.inverted()
    inv_rest = [arm_obj.data.bones[bn].matrix_local.inverted() for bn in bone_names]
    coords_h = np.ones((len(mesh_obj.data.vertices), 4), dtype=np.float64)
    for i, v in enumerate(mesh_obj.data.vertices):
        coords_h[i, :3] = v.co

    # Reset pose
    arm_obj.data.pose_position = "POSE"
    arm_obj.animation_data_create()
    mats_list: List[np.ndarray] = []

    for act in actions:
        arm_obj.animation_data.action = act
        for pb in arm_obj.pose.bones:
            pb.location = (0.0, 0.0, 0.0)
            pb.rotation_quaternion = (1.0, 0.0, 0.0, 0.0)
            pb.rotation_euler = (0.0, 0.0, 0.0)
            pb.scale = (1.0, 1.0, 1.0)
        f0, f1 = int(round(act.frame_range[0])), int(round(act.frame_range[1]))
        frames: Set[int] = set()
        for i in range(dense_steps + 1):
            frames.add(int(round(f0 + (f1 - f0) * (i / dense_steps))))
        for t in (0.0, 0.25, 0.5, 0.75, 1.0):
            frames.add(int(round(f0 + (f1 - f0) * t)))
        frames.add(f0)
        frames.add(f1)
        for f in sorted(frames):
            bpy.context.scene.frame_set(f)
            bpy.context.view_layer.update()
            fm = np.empty((len(bone_names), 4, 4), dtype=np.float64)
            for bi, bn in enumerate(bone_names):
                m = arm_to_mesh @ arm_obj.pose.bones[bn].matrix @ inv_rest[bi] @ mesh_to_arm
                fm[bi] = np.array(m, dtype=np.float64)
            mats_list.append(fm)

    # Precompute deformed positions for every bone at every frame: shape (n_f, n_b, n_v, 3) -> too big?
    # Better: compute per-frame deformed vertices directly from (n_b, 4, 4) in loop (very fast with BLAS).
    return mats_list, coords_h


def max_edge_stretch_lbs(
    W: np.ndarray,
    mats_list: Sequence[np.ndarray],
    coords_h: np.ndarray,
    ea: np.ndarray,
    eb: np.ndarray,
    rlens: np.ndarray,
) -> np.ndarray:
    """Return max stretch ratio per edge across ALL collected animation frames."""
    n_v, n_b = W.shape
    n_e = len(ea)
    valid = rlens >= 1e-5
    inv_r = np.where(valid, 1.0 / np.maximum(rlens, 1e-5), 0.0)
    worst = np.zeros(n_e, dtype=np.float64)
    # Precompute bone-transformed vertex coords lazily per frame: (n_b, n_v, 3)
    for fm in mats_list:
        # Linear blend of 3x4 affine matrices per vertex: Mv[v] = sum_b W[v, b] * fm[b, :3, :]
        # fm[:3, :] flattened -> (n_b, 12)
        M_flat = fm[:, :3, :].reshape(n_b, 12)
        Mv = W @ M_flat  # (n_v, 12) -> super fast BLAS gemm!
        Mv = Mv.reshape(n_v, 3, 4)
        pos = np.einsum("vij,vj->vi", Mv, coords_h)
        d = np.linalg.norm(pos[ea] - pos[eb], axis=1) * inv_r
        np.maximum(worst, d, out=worst)
    return worst


def relax_weights_stretch_guided(
    W: np.ndarray,
    mats_list: Sequence[np.ndarray],
    coords_h: np.ndarray,
    ea: np.ndarray,
    eb: np.ndarray,
    rlens: np.ndarray,
    soft_target: float = 1.68,
    max_iters: int = 120,
    max_influences: int = 4,
    fallback_idx: int = 0,
    enforce_fn: Optional[Callable[[np.ndarray], np.ndarray]] = None,
    label: str = "",
) -> np.ndarray:
    """
    Iteratively eliminate ALL edges exceeding `soft_target` stretch across ALL clips
    by blending weights across high-stretch edges and diffusing gently to their 1-ring.
    Preserves crisp skinning everywhere else and guarantees max-4 influences + normalized sums!
    """
    cur = limit_and_normalize_matrix(W.copy(), max_influences=max_influences, fallback_idx=fallback_idx)
    if enforce_fn is not None:
        cur = enforce_fn(cur)
        cur = limit_and_normalize_matrix(cur, max_influences=max_influences, fallback_idx=fallback_idx)

    n_v = cur.shape[0]
    best_W = cur.copy()
    best_max = float("inf")

    for it in range(max_iters):
        worst = max_edge_stretch_lbs(cur, mats_list, coords_h, ea, eb, rlens)
        cur_max = float(worst.max())
        over_idx = np.nonzero(worst > soft_target)[0]
        if cur_max < best_max:
            best_max = cur_max
            best_W = cur.copy()
        if len(over_idx) == 0:
            print(f"  [stretch-relax {label}] CONVERGED iter={it}: max={cur_max:.3f}x (0 edges > {soft_target:.2f}x)")
            return cur
        if it == 0 or (it + 1) % 20 == 0:
            print(f"  [stretch-relax {label}] iter={it:3d}: max={cur_max:.3f}x | edges>{soft_target:.2f}x: {len(over_idx)}")

        # Edge-strength adaptive blending: stronger pull on worse-stretching edges
        # Also include a soft pull on mild-warning edges (> 0.85 * soft_target) touched by over-stretched verts
        pull_e = np.clip((worst - soft_target * 0.88) / (soft_target * 0.65), 0.0, 1.0)
        # Boost truly bad edges strongly
        bad_mask = worst > soft_target
        pull_e[bad_mask] = np.maximum(pull_e[bad_mask], 0.55)
        # Very extreme edges pull almost completely to shared average
        very_bad = worst > soft_target * 1.35
        pull_e[very_bad] = np.maximum(pull_e[very_bad], 0.82)

        # Accumulate weighted neighbor averages ONLY for vertices touching an active edge
        w_acc = np.zeros_like(cur)
        wt_sum = np.zeros(n_v, dtype=np.float64)
        active = np.nonzero(pull_e > 0.0)[0]
        if len(active) == 0:
            break
        pa = ea[active]
        pb = eb[active]
        pe = pull_e[active]
        np.add.at(w_acc, pa, cur[pb] * pe[:, None])
        np.add.at(wt_sum, pa, pe)
        np.add.at(w_acc, pb, cur[pa] * pe[:, None])
        np.add.at(wt_sum, pb, pe)

        touched = wt_sum > 1e-8
        avg = w_acc[touched] / wt_sum[touched, None]
        # Blend factor scaled gently up to 0.72 so adjacent edges converge smoothly
        blend = np.clip(wt_sum[touched] / (wt_sum[touched] + 0.5), 0.25, 0.72)[:, None]
        new_cur = cur.copy()
        new_cur[touched] = (1.0 - blend) * cur[touched] + blend * avg

        # Gentle 1-pass global regularization on over-stretched 1-ring only (keeps crispness elsewhere)
        if enforce_fn is not None:
            new_cur = enforce_fn(new_cur)

        # Crucial: enforce max-4 keeping consistent bones across pairs!
        # Whenever two vertices on a bad edge exceed 4 combined bones, restrict both toward top-4 of their avg
        if new_cur.shape[1] > max_influences:
            for e_i in over_idx:
                va_i, vb_i = int(ea[e_i]), int(eb[e_i])
                if worst[e_i] > soft_target:
                    pair_avg = 0.5 * (new_cur[va_i] + new_cur[vb_i])
                    top4 = np.argpartition(pair_avg, -max_influences)[-max_influences:]
                    mask = np.zeros(new_cur.shape[1], dtype=bool)
                    mask[top4] = True
                    # Zero out conflicting 5th+ bone ONLY if both have nonzero sum in top4
                    if new_cur[va_i, mask].sum() > 0.15 and new_cur[vb_i, mask].sum() > 0.15:
                        new_cur[va_i, ~mask] = 0.0
                        new_cur[vb_i, ~mask] = 0.0

        cur = limit_and_normalize_matrix(new_cur, max_influences=max_influences, fallback_idx=fallback_idx)

    print(f"  [stretch-relax {label}] finished {max_iters} iters: best_max={best_max:.3f}x")
    return best_W


# ---------------------------------------------------------------------------
# Animation Editing Helpers (Clean Baked Quaternion Curves)
# ---------------------------------------------------------------------------
def bake_bone_transform_fn(
    arm_obj: bpy.types.Object,
    action: bpy.types.Action,
    bone_names: Sequence[str],
    transform_fn,
) -> None:
    f0, f1 = int(round(action.frame_range[0])), int(round(action.frame_range[1]))
    arm_obj.animation_data_create()
    arm_obj.animation_data.action = action
    frames = list(range(f0, f1 + 1))
    bset = [bn for bn in bone_names if bn in arm_obj.pose.bones]
    if not bset:
        return

    samples_loc: Dict[str, List[Vector]] = {bn: [] for bn in bset}
    samples_quat: Dict[str, List[Quaternion]] = {bn: [] for bn in bset}
    prev_q: Dict[str, Optional[Quaternion]] = {bn: None for bn in bset}

    for f in frames:
        bpy.context.scene.frame_set(f)
        bpy.context.view_layer.update()
        t = (f - f0) / max(1, f1 - f0)
        for bn in bset:
            pb = arm_obj.pose.bones[bn]
            loc = pb.location.copy()
            if pb.rotation_mode == "QUATERNION":
                q = pb.rotation_quaternion.normalized()
            else:
                q = pb.rotation_euler.to_quaternion().normalized()
            nloc, nq = transform_fn(bn, f, t, loc, q)
            nq = nq.normalized()
            if prev_q[bn] is not None and prev_q[bn].dot(nq) < 0.0:
                nq = Quaternion((-nq.w, -nq.x, -nq.y, -nq.z))
            prev_q[bn] = nq.copy()
            samples_loc[bn].append(nloc.copy())
            samples_quat[bn].append(nq.copy())

    for bn in bset:
        pb = arm_obj.pose.bones[bn]
        pb.rotation_mode = "QUATERNION"
        prefix_loc = f'pose.bones["{bn}"].location'
        prefix_rot_q = f'pose.bones["{bn}"].rotation_quaternion'
        prefix_rot_e = f'pose.bones["{bn}"].rotation_euler'
        for fc in [fc for fc in action.fcurves if fc.data_path in (prefix_loc, prefix_rot_q, prefix_rot_e)]:
            action.fcurves.remove(fc)

        for idx in range(3):
            fc = action.fcurves.new(data_path=prefix_loc, index=idx, action_group=bn)
            fc.keyframe_points.add(len(frames))
            for i, f in enumerate(frames):
                kp = fc.keyframe_points[i]
                kp.co = (float(f), float(samples_loc[bn][i][idx]))
                kp.interpolation = "LINEAR"
            fc.update()

        for idx in range(4):
            fc = action.fcurves.new(data_path=prefix_rot_q, index=idx, action_group=bn)
            fc.keyframe_points.add(len(frames))
            for i, f in enumerate(frames):
                kp = fc.keyframe_points[i]
                kp.co = (float(f), float(samples_quat[bn][i][idx]))
                kp.interpolation = "LINEAR"
            fc.update()


def clamp_quat_euler(
    q: Quaternion,
    limits_deg: Tuple[Tuple[float, float], Tuple[float, float], Tuple[float, float]],
) -> Quaternion:
    eu = q.to_euler("XYZ")
    x = max(math.radians(limits_deg[0][0]), min(math.radians(limits_deg[0][1]), eu.x))
    y = max(math.radians(limits_deg[1][0]), min(math.radians(limits_deg[1][1]), eu.y))
    z = max(math.radians(limits_deg[2][0]), min(math.radians(limits_deg[2][1]), eu.z))
    return Euler((x, y, z), "XYZ").to_quaternion()


def soften_quat(q: Quaternion, factor: float) -> Quaternion:
    ident = Quaternion((1.0, 0.0, 0.0, 0.0))
    if ident.dot(q) < 0.0:
        q = Quaternion((-q.w, -q.x, -q.y, -q.z))
    return ident.slerp(q, factor).normalized()


# ---------------------------------------------------------------------------
# Per-Monster Surgical Fixers
# ---------------------------------------------------------------------------
def fix_devorador_crosta(arm: bpy.types.Object, meshes: List[bpy.types.Object], actions: List[bpy.types.Action]) -> None:
    mesh = meshes[0]
    bone_names = [b.name for b in arm.data.bones]
    b_idx = {bn: i for i, bn in enumerate(bone_names)}
    coords, ea, eb, rlens = build_edge_arrays(mesh)
    W = weights_to_matrix(mesh, bone_names)

    # 1. Animation fixes FIRST so stretch-guided relaxation sees the real final animations!
    thigh_limit = ((-28.0, 28.0), (-28.0, 28.0), (-28.0, 28.0))
    for act in actions:
        is_death = "death" in act.name.lower()
        target_bones = ["L4_thigh", "R4_thigh", "L4_shin", "R4_shin", "L4_foot", "R4_foot", "CL_finger", "CR_finger"]
        if is_death:
            target_bones = [
                f"{side}{k}_{seg}"
                for side in ("L", "R")
                for k in range(1, 5)
                for seg in ("thigh", "shin", "foot")
            ] + [
                f"C{side}_{seg}"
                for side in ("L", "R")
                for seg in ("arm", "fore", "hand", "finger")
            ]

        def xform(bn: str, f: int, t: float, loc: Vector, q: Quaternion, _is_death: bool = is_death):
            if bn in ("L4_thigh", "R4_thigh"):
                return loc, clamp_quat_euler(q, thigh_limit)
            if bn in ("L4_foot", "R4_foot"):
                return loc, clamp_quat_euler(q, ((-28.0, 28.0), (-22.0, 22.0), (-28.0, 28.0)))
            if bn in ("CL_finger", "CR_finger"):
                return loc, clamp_quat_euler(q, ((-35.0, 20.0), (-15.0, 15.0), (-15.0, 15.0)))
            if _is_death:
                if "thigh" in bn:
                    return loc, clamp_quat_euler(q, ((-26.0, 26.0), (-16.0, 16.0), (-22.0, 22.0)))
                if "shin" in bn:
                    return loc, clamp_quat_euler(q, ((-28.0, 22.0), (-14.0, 14.0), (-14.0, 14.0)))
                if "foot" in bn:
                    return loc, clamp_quat_euler(q, ((-28.0, 22.0), (-14.0, 14.0), (-16.0, 16.0)))
                return loc, clamp_quat_euler(q, ((-26.0, 26.0), (-16.0, 16.0), (-18.0, 18.0)))
            return loc, q

        bake_bone_transform_fn(arm, act, target_bones, xform)

    # Fix crab DEATH so it collapses FLAT instead of tipping 90° vertically / flipping 180° upside down!
    death_act = next(a for a in actions if "death" in a.name.lower())
    f0, f1 = int(round(death_act.frame_range[0])), int(round(death_act.frame_range[1]))

    def build_death_body(drop_y: float):
        def body_xform(bn: str, f: int, t: float, loc: Vector, q: Quaternion):
            drop = smoothstep(0.18, 0.68, t)
            recoil = math.sin(min(1.0, t / 0.25) * math.pi) * (1.0 - drop)
            y = -0.080 * (1.0 - drop) + drop_y * drop - 0.025 * recoil
            x = 0.03 * recoil
            z = -0.02 * recoil
            pitch_deg = 5.0 * recoil + 4.5 * drop
            roll_deg = -4.0 * recoil + 5.0 * drop
            if 0.60 < t < 0.88:
                wob = math.sin((t - 0.60) / 0.28 * math.pi) * math.exp(-(t - 0.60) * 5.0)
                roll_deg += 1.8 * wob
                y += 0.012 * wob
            nq = Euler((math.radians(pitch_deg), 0.0, math.radians(roll_deg)), "XYZ").to_quaternion()
            return Vector((x, y, z)), nq
        return body_xform

    trial_drop = -0.18
    bake_bone_transform_fn(arm, death_act, ["body"], build_death_body(trial_drop))
    min_z, _ = eval_mesh_world_z_bounds(mesh, arm, death_act, f1)
    final_drop = max(-0.42, min(0.18, trial_drop - min_z))
    bake_bone_transform_fn(arm, death_act, ["body"], build_death_body(final_drop))
    mz0, mz1 = eval_mesh_world_z_bounds(mesh, arm, death_act, f1)
    print(f"  [crab death calibrated] drop_y={final_drop:.3f} final_world_Z=[{mz0:.3f}, {mz1:.3f}]")

    # 2. Smooth L/R ramp + 12 full-weight Laplacian passes (smooths CL_finger/hand, CR_finger/hand, thigh/body seams)
    lr_pairs = [(f"L{k}_{s}", f"R{k}_{s}") for k in range(1, 5) for s in ("thigh", "shin", "foot")]
    lr_pairs += [(f"CL_{s}", f"CR_{s}") for s in ("arm", "fore", "hand", "finger")]
    apply_smooth_lr_ramp(coords, W, b_idx, lr_pairs, pos_x_is_left=False, inner_x=0.05, outer_x=0.14, fallback_left="body", fallback_right="body")
    W = laplacian_smooth_matrix(W, ea, eb, passes=12, alpha=0.58)

    # 3. Stretch-guided adaptive relaxation across ALL 5 clips (dense frames)
    mats_list, coords_h = collect_lbs_skin_matrices(mesh, arm, bone_names, actions, dense_steps=20)
    W = relax_weights_stretch_guided(
        W, mats_list, coords_h, ea, eb, rlens,
        soft_target=1.72, max_iters=140, max_influences=4, fallback_idx=b_idx["body"], label="crab",
    )
    matrix_to_weights(mesh, bone_names, W)


def fix_besouro_cristal(arm: bpy.types.Object, meshes: List[bpy.types.Object], actions: List[bpy.types.Action]) -> None:
    mesh = meshes[0]
    bone_names = [b.name for b in arm.data.bones]
    b_idx = {bn: i for i, bn in enumerate(bone_names)}
    coords, ea, eb, rlens = build_edge_arrays(mesh)
    W = weights_to_matrix(mesh, bone_names)

    # Beetle L* is negative X, R* is positive X.
    lr_pairs = [("Antenna_L", "Antenna_R")]
    for leg in ("FL", "ML", "BL"):
        lr = leg.replace("L", "R")
        for seg in ("Coxa", "Femur", "Tibia", "Tarsus"):
            lr_pairs.append((f"Leg_{leg}_{seg}", f"Leg_{lr}_{seg}"))
    apply_smooth_lr_ramp(coords, W, b_idx, lr_pairs, pos_x_is_left=False, inner_x=0.05, outer_x=0.14, fallback_left="Body", fallback_right="Body")
    W = laplacian_smooth_matrix(W, ea, eb, passes=14, alpha=0.60)

    mats_list, coords_h = collect_lbs_skin_matrices(mesh, arm, bone_names, actions, dense_steps=20)
    W = relax_weights_stretch_guided(
        W, mats_list, coords_h, ea, eb, rlens,
        soft_target=1.68, max_iters=120, max_influences=4, fallback_idx=b_idx["Body"], label="beetle",
    )
    matrix_to_weights(mesh, bone_names, W)


def fix_besta_crosta(arm: bpy.types.Object, meshes: List[bpy.types.Object], actions: List[bpy.types.Action]) -> None:
    mesh = meshes[0]
    bone_names = [b.name for b in arm.data.bones]
    b_idx = {bn: i for i, bn in enumerate(bone_names)}
    coords, ea, eb, rlens = build_edge_arrays(mesh)
    W = weights_to_matrix(mesh, bone_names)

    # Besta crosta L* is POSITIVE X, R* is NEGATIVE X.
    lr_pairs = [(f"Leg_FL_{s}", f"Leg_FR_{s}") for s in ("Upper", "Lower", "Foot")]
    lr_pairs += [(f"Leg_BL_{s}", f"Leg_BR_{s}") for s in ("Upper", "Lower", "Foot")]

    def enforce_midline(mat: np.ndarray) -> np.ndarray:
        out = mat.copy()
        fl_idx = [b_idx[f"Leg_FL_{s}"] for s in ("Upper", "Lower", "Foot")]
        fr_idx = [b_idx[f"Leg_FR_{s}"] for s in ("Upper", "Lower", "Foot")]
        bl_idx = [b_idx[f"Leg_BL_{s}"] for s in ("Upper", "Lower", "Foot")]
        br_idx = [b_idx[f"Leg_BR_{s}"] for s in ("Upper", "Lower", "Foot")]
        c_i, p_i = b_idx["Chest"], b_idx["Pelvis"]
        for vi in range(len(coords)):
            x = float(coords[vi, 0])
            if x > 0.04:
                for ir in fr_idx:
                    if out[vi, ir] > 0.0:
                        out[vi, c_i] += out[vi, ir]
                        out[vi, ir] = 0.0
                for ir in br_idx:
                    if out[vi, ir] > 0.0:
                        out[vi, p_i] += out[vi, ir]
                        out[vi, ir] = 0.0
            elif x < -0.04:
                for il in fl_idx:
                    if out[vi, il] > 0.0:
                        out[vi, c_i] += out[vi, il]
                        out[vi, il] = 0.0
                for il in bl_idx:
                    if out[vi, il] > 0.0:
                        out[vi, p_i] += out[vi, il]
                        out[vi, il] = 0.0
        return out

    # Clean cross-bleed strictly past |x| > 0.04 with smooth ramp in [0.015, 0.04], then 12 Laplacian passes
    apply_smooth_lr_ramp(coords, W, b_idx, lr_pairs, pos_x_is_left=True, inner_x=0.015, outer_x=0.04, fallback_left="Chest", fallback_right="Chest")
    W = laplacian_smooth_matrix(W, ea, eb, passes=12, alpha=0.58)
    W = enforce_midline(W)

    mats_list, coords_h = collect_lbs_skin_matrices(mesh, arm, bone_names, actions, dense_steps=20)
    W = relax_weights_stretch_guided(
        W, mats_list, coords_h, ea, eb, rlens,
        soft_target=1.68, max_iters=140, max_influences=4, fallback_idx=b_idx["Chest"],
        enforce_fn=enforce_midline, label="besta",
    )
    matrix_to_weights(mesh, bone_names, W)


def fix_dragao_tres_cabecas(arm: bpy.types.Object, meshes: List[bpy.types.Object], actions: List[bpy.types.Action]) -> None:
    mesh = meshes[0]
    bone_names = [b.name for b in arm.data.bones]
    b_idx = {bn: i for i, bn in enumerate(bone_names)}
    coords, ea, eb, rlens = build_edge_arrays(mesh)
    W = weights_to_matrix(mesh, bone_names)

    # Soften extreme bends first (especially Death Leg_L/R +-82 deg, Defend, Spawn, CastMagic, Attack, Skill)
    anim_soften: Dict[str, Dict[str, float]] = {
        "death": {
            "Leg_L": 0.40, "Leg_R": 0.40,
            "Chest": 0.72, "Tail": 0.72,
            "Neck_C": 0.72, "Head_C": 0.72,
            "Neck_L": 0.68, "Head_L": 0.68,
            "Neck_R": 0.68, "Head_R": 0.68,
        },
        "defend": {
            "Neck_L": 0.66, "Head_L": 0.66,
            "Neck_R": 0.66, "Head_R": 0.66,
            "Neck_C": 0.78, "Head_C": 0.78,
            "Tail": 0.80,
        },
        "spawn": {
            "Neck_L": 0.70, "Head_L": 0.70,
            "Neck_R": 0.70, "Head_R": 0.70,
            "Neck_C": 0.78, "Head_C": 0.78,
            "Chest": 0.82,
        },
        "castmagic": {
            "Neck_L": 0.75, "Head_L": 0.75,
            "Neck_R": 0.75, "Head_R": 0.75,
            "Neck_C": 0.82, "Head_C": 0.82,
        },
        "attack": {
            "Neck_L": 0.78, "Head_L": 0.78,
            "Neck_R": 0.78, "Head_R": 0.78,
            "Neck_C": 0.84, "Head_C": 0.84,
        },
        "skill": {
            "Neck_L": 0.76, "Head_L": 0.76,
            "Neck_R": 0.76, "Head_R": 0.76,
            "Chest": 0.82,
        },
    }
    for act in actions:
        key = act.name.split("|")[-1].lower()
        factors = anim_soften.get(key)
        if not factors:
            continue
        bake_bone_transform_fn(
            arm, act, list(factors.keys()),
            lambda bn, f, t, loc, q, _fc=factors: (loc, soften_quat(q, _fc[bn])),
        )

    # Dragon L* is POSITIVE X, R* is NEGATIVE X. Smooth ramps ONLY (no hard cutoffs!)
    lr_pairs = [("Neck_L", "Neck_R"), ("Head_L", "Head_R"), ("Leg_L", "Leg_R")]
    apply_smooth_lr_ramp(coords, W, b_idx, lr_pairs, pos_x_is_left=True, inner_x=0.06, outer_x=0.35, fallback_left="Chest", fallback_right="Chest")
    for vi in range(len(coords)):
        y, z = float(coords[vi, 1]), float(coords[vi, 2])
        row = W[vi]
        if z > 1.5:
            amt = smoothstep(1.5, 2.2, z)
            transfer_smooth(row, b_idx["Leg_L"], [b_idx["Chest"]], amt)
            transfer_smooth(row, b_idx["Leg_R"], [b_idx["Chest"]], amt)
        if y > 0.0:
            amt = smoothstep(0.0, 0.55, y)
            for nb in ("Neck_C", "Head_C", "Neck_L", "Head_L", "Neck_R", "Head_R"):
                transfer_smooth(row, b_idx[nb], [b_idx["Chest"]], amt)
        if y < -0.1:
            amt = smoothstep(-0.1, -0.65, y)
            transfer_smooth(row, b_idx["Tail"], [b_idx["Root"], b_idx["Chest"]], amt)
    W = laplacian_smooth_matrix(W, ea, eb, passes=12, alpha=0.58)

    mats_list, coords_h = collect_lbs_skin_matrices(mesh, arm, bone_names, actions, dense_steps=20)
    W = relax_weights_stretch_guided(
        W, mats_list, coords_h, ea, eb, rlens,
        soft_target=1.72, max_iters=140, max_influences=4, fallback_idx=b_idx["Chest"], label="dragon",
    )
    matrix_to_weights(mesh, bone_names, W)


def fix_escorpiao_cristal(arm: bpy.types.Object, meshes: List[bpy.types.Object], actions: List[bpy.types.Action]) -> None:
    mesh = meshes[0]
    bone_names = [b.name for b in arm.data.bones]
    b_idx = {bn: i for i, bn in enumerate(bone_names)}
    coords, ea, eb, rlens = build_edge_arrays(mesh)
    W = weights_to_matrix(mesh, bone_names)

    # Scorpion L* is POSITIVE X, R* is NEGATIVE X. Smooth ramps ONLY (zero hard cutoffs!).
    apply_smooth_lr_ramp(
        coords, W, b_idx, [("Claw_L", "Claw_R"), ("Legs_L", "Legs_R")],
        pos_x_is_left=True, inner_x=0.05, outer_x=0.20, fallback_left="Root", fallback_right="Root",
    )
    for vi in range(len(coords)):
        y, z = float(coords[vi, 1]), float(coords[vi, 2])
        row = W[vi]
        # Smoothly remove Stinger/Tail2 bleed from low/mid back (Root area)
        amt_stinger = smoothstep(1.05, 0.55, z) * smoothstep(0.25, -0.05, y)
        if amt_stinger > 1e-4:
            transfer_smooth(row, b_idx["Stinger"], [b_idx["Root"]], amt_stinger)
            transfer_smooth(row, b_idx["Tail2"], [b_idx["Root"], b_idx["Tail1"]], amt_stinger)
    W = laplacian_smooth_matrix(W, ea, eb, passes=12, alpha=0.58)

    mats_list, coords_h = collect_lbs_skin_matrices(mesh, arm, bone_names, actions, dense_steps=20)
    W = relax_weights_stretch_guided(
        W, mats_list, coords_h, ea, eb, rlens,
        soft_target=1.65, max_iters=140, max_influences=4, fallback_idx=b_idx["Root"], label="scorpion",
    )
    matrix_to_weights(mesh, bone_names, W)


def fix_planta_carnivora(arm: bpy.types.Object, meshes: List[bpy.types.Object], actions: List[bpy.types.Action]) -> None:
    mesh = meshes[0]
    bone_names = [b.name for b in arm.data.bones]
    b_idx = {bn: i for i, bn in enumerate(bone_names)}
    coords, ea, eb, rlens = build_edge_arrays(mesh)
    W = weights_to_matrix(mesh, bone_names)

    # Soften death bend slightly (Stem was 42 deg, Head 30 deg, Tendrils +-30 deg)
    death_act = next(a for a in actions if "death" in a.name.lower())
    factors = {"Stem": 0.68, "Head": 0.74, "Tendril_L": 0.70, "Tendril_R": 0.70}
    bake_bone_transform_fn(
        arm, death_act, list(factors.keys()),
        lambda bn, f, t, loc, q: (loc, soften_quat(q, factors[bn])),
    )

    apply_smooth_lr_ramp(
        coords, W, b_idx, [("Tendril_L", "Tendril_R")],
        pos_x_is_left=True, inner_x=0.05, outer_x=0.22, fallback_left="Root", fallback_right="Root",
    )
    for vi in range(len(coords)):
        z = float(coords[vi, 2])
        row = W[vi]
        amt_head = smoothstep(0.85, 0.45, z)
        if amt_head > 1e-4:
            transfer_smooth(row, b_idx["Head"], [b_idx["Root"], b_idx["Stem"]], amt_head)
        amt_tend = smoothstep(0.70, 1.15, z)
        if amt_tend > 1e-4:
            transfer_smooth(row, b_idx["Tendril_L"], [b_idx["Stem"], b_idx["Head"]], amt_tend)
            transfer_smooth(row, b_idx["Tendril_R"], [b_idx["Stem"], b_idx["Head"]], amt_tend)
    W = laplacian_smooth_matrix(W, ea, eb, passes=12, alpha=0.58)

    mats_list, coords_h = collect_lbs_skin_matrices(mesh, arm, bone_names, actions, dense_steps=20)
    W = relax_weights_stretch_guided(
        W, mats_list, coords_h, ea, eb, rlens,
        soft_target=1.68, max_iters=140, max_influences=4, fallback_idx=b_idx["Root"], label="plant",
    )
    matrix_to_weights(mesh, bone_names, W)


def fix_sapo_automato(arm: bpy.types.Object, meshes: List[bpy.types.Object], actions: List[bpy.types.Action]) -> None:
    mesh = meshes[0]
    bone_names = [b.name for b in arm.data.bones]
    b_idx = {bn: i for i, bn in enumerate(bone_names)}
    coords, ea, eb, rlens = build_edge_arrays(mesh)
    W = weights_to_matrix(mesh, bone_names)

    # Toad L* is POSITIVE X, R* is NEGATIVE X; Front is NEGATIVE Y, Hind is POSITIVE Y.
    apply_smooth_lr_ramp(
        coords, W, b_idx, [("FrontLeg_L", "FrontLeg_R"), ("HindLeg_L", "HindLeg_R")],
        pos_x_is_left=True, inner_x=0.06, outer_x=0.25, fallback_left="Spine", fallback_right="Spine",
    )
    for vi in range(len(coords)):
        y = float(coords[vi, 1])
        row = W[vi]
        amt_front = smoothstep(-0.08, 0.25, y)
        if amt_front > 1e-4:
            transfer_smooth(row, b_idx["Head"], [b_idx["Spine"]], amt_front)
            transfer_smooth(row, b_idx["FrontLeg_L"], [b_idx["Spine"]], amt_front)
            transfer_smooth(row, b_idx["FrontLeg_R"], [b_idx["Spine"]], amt_front)
        amt_hind = smoothstep(0.08, -0.25, y)
        if amt_hind > 1e-4:
            transfer_smooth(row, b_idx["HindLeg_L"], [b_idx["Root"], b_idx["Spine"]], amt_hind)
            transfer_smooth(row, b_idx["HindLeg_R"], [b_idx["Root"], b_idx["Spine"]], amt_hind)
    W = laplacian_smooth_matrix(W, ea, eb, passes=12, alpha=0.58)

    mats_list, coords_h = collect_lbs_skin_matrices(mesh, arm, bone_names, actions, dense_steps=20)
    W = relax_weights_stretch_guided(
        W, mats_list, coords_h, ea, eb, rlens,
        soft_target=1.60, max_iters=140, max_influences=4, fallback_idx=b_idx["Spine"], label="toad",
    )
    matrix_to_weights(mesh, bone_names, W)


FIXERS = {
    "monster_devorador_crosta.fbx": fix_devorador_crosta,
    "monster_besouro_cristal.fbx": fix_besouro_cristal,
    "monster_besta_crosta.fbx": fix_besta_crosta,
    "monster_dragao_tres_cabecas.fbx": fix_dragao_tres_cabecas,
    "monster_escorpiao_cristal.fbx": fix_escorpiao_cristal,
    "monster_planta_carnivora.fbx": fix_planta_carnivora,
    "monster_sapo_automato.fbx": fix_sapo_automato,
}


# ---------------------------------------------------------------------------
# Export With Exact Preserved AnimStack Take Names
# ---------------------------------------------------------------------------
def export_preserving_takes(
    fbx_path: Path,
    arm: bpy.types.Object,
    meshes: Sequence[bpy.types.Object],
    take_entries: Sequence[Tuple[bpy.types.Action, str, int, int]],
    fps: int,
    has_packed: bool,
) -> None:
    scene = bpy.context.scene
    scene.render.fps = fps
    scene.render.fps_base = 1.0
    scene.frame_start = 0
    scene.frame_end = max(end - start for _, _, start, end in take_entries)

    arm.animation_data_create()
    arm.animation_data.action = None
    while arm.animation_data.nla_tracks:
        arm.animation_data.nla_tracks.remove(arm.animation_data.nla_tracks[0])

    for act, take_name, orig_f0, orig_f1 in take_entries:
        act.use_fake_user = True
        track = arm.animation_data.nla_tracks.new()
        track.name = take_name
        strip = track.strips.new(take_name, 0, act)
        strip.name = take_name
        strip.action_frame_start = float(orig_f0)
        strip.action_frame_end = float(orig_f1)
        strip.frame_start = 0.0
        strip.frame_end = float(orig_f1 - orig_f0)
        track.mute = False

    arm.data.pose_position = "POSE"
    for pb in arm.pose.bones:
        pb.location = (0.0, 0.0, 0.0)
        pb.rotation_quaternion = (1.0, 0.0, 0.0, 0.0)
        pb.rotation_euler = (0.0, 0.0, 0.0)
        pb.scale = (1.0, 1.0, 1.0)

    bpy.ops.object.mode_set(mode="OBJECT")
    bpy.ops.object.select_all(action="DESELECT")
    arm.select_set(True)
    for m in meshes:
        m.select_set(True)
    bpy.context.view_layer.objects.active = arm

    bpy.ops.export_scene.fbx(
        filepath=str(fbx_path),
        use_selection=True,
        apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_UNITS",
        bake_space_transform=False,
        object_types={"ARMATURE", "MESH"},
        use_mesh_modifiers=False,
        add_leaf_bones=False,
        bake_anim=True,
        bake_anim_use_all_bones=True,
        bake_anim_use_nla_strips=True,
        bake_anim_use_all_actions=False,
        bake_anim_force_startend_keying=True,
        bake_anim_step=1.0,
        bake_anim_simplify_factor=0.0,
        axis_forward="-Z",
        axis_up="Y",
        path_mode="COPY" if has_packed else "AUTO",
        embed_textures=has_packed,
    )


# ---------------------------------------------------------------------------
# Main Driver & Independent Re-Import Verification
# ---------------------------------------------------------------------------
def process_one(fname: str) -> Dict[str, object]:
    fbx_path = MODELS_DIR / fname
    meta_path = MODELS_DIR / (fname + ".meta")
    target_limit = TARGET_TARGETS[fname]

    src_path = fbx_path
    if BACKUP_DIR is not None:
        BACKUP_DIR.mkdir(parents=True, exist_ok=True)
        bkp = BACKUP_DIR / fname
        if not bkp.exists():
            shutil.copy2(fbx_path, bkp)
        src_path = bkp

    orig_stacks = read_fbx_anim_stacks(src_path)
    meta_clips = read_meta_clips(meta_path)
    expected_takes = [str(c["takeName"]) for c in meta_clips] if meta_clips else list(orig_stacks)

    print("\n" + "=" * 86)
    print(f"PROCESSING: {fname} (target <= {target_limit:.2f}x)")
    print("=" * 86)

    clear_scene()
    bpy.ops.import_scene.fbx(filepath=str(src_path))
    arm, meshes = get_primary_armature_and_meshes()
    integrity_before = snapshot_model_integrity(arm, meshes)
    take_entries = map_actions_to_takes(list(bpy.data.actions), orig_stacks, meta_clips, arm.name)
    has_packed = bool(integrity_before["has_packed"])
    fps = int(integrity_before["fps"])

    before_clips: Dict[str, float] = {}
    for act, tname, _, _ in take_entries:
        mx, _ = measure_action_stretch(meshes[0], arm, act, sample_5pt=True, dense_steps=16)
        before_clips[tname] = mx
    before_max = max(before_clips.values())
    print(f"  BEFORE: max={before_max:.2f}x | has_packed={has_packed} | fps={fps} | clips=" +
          ", ".join(f"{k.split('|')[-1]}={v:.2f}x" for k, v in sorted(before_clips.items())))

    FIXERS[fname](arm, meshes, [act for act, _, _, _ in take_entries])

    export_preserving_takes(fbx_path, arm, meshes, take_entries, fps=fps, has_packed=has_packed)

    # Independent re-import verification from disk
    new_stacks = read_fbx_anim_stacks(fbx_path)
    clear_scene()
    bpy.ops.import_scene.fbx(filepath=str(fbx_path))
    v_arm, v_meshes = get_primary_armature_and_meshes()
    integrity_after = snapshot_model_integrity(v_arm, v_meshes)
    v_take_entries = map_actions_to_takes(list(bpy.data.actions), new_stacks, meta_clips, v_arm.name)

    bones_before = integrity_before["bones"]
    bones_after = integrity_after["bones"]
    assert len(bones_after) == len(bones_before), f"{fname}: bone count mismatch!"
    for (n0, h0, t0), (n1, h1, t1) in zip(bones_before, bones_after):
        assert n0 == n1, f"{fname}: bone name mismatch {n0} vs {n1}!"
        assert (Vector(h0) - Vector(h1)).length < 1e-4, f"{fname}: bone {n0} head drift!"
        assert (Vector(t0) - Vector(t1)).length < 1e-4, f"{fname}: bone {n0} tail drift!"
    assert integrity_after["materials"] == integrity_before["materials"], f"{fname}: material mismatch!"
    assert integrity_after["meshes"] == integrity_before["meshes"], f"{fname}: mesh topology/UV mismatch!"
    assert sorted(new_stacks) == sorted(expected_takes), f"{fname}: AnimStack mismatch! got={new_stacks} exp={expected_takes}"

    # Verify exact frame counts match original/meta
    for act, tname, orig_f0, orig_f1 in take_entries:
        v_match = next(x for x in v_take_entries if x[1] == tname)
        orig_span = orig_f1 - orig_f0
        new_span = v_match[3] - v_match[2]
        assert new_span == orig_span, f"{fname} [{tname}]: frame span {new_span} != {orig_span}"

    # Verify weight hygiene
    unw, max_g, non_norm = check_weight_hygiene(v_meshes[0], v_arm)
    assert unw == 0, f"{fname}: {unw} unweighted verts!"
    assert max_g <= 4, f"{fname}: max_groups={max_g} > 4!"
    assert non_norm == 0, f"{fname}: {non_norm} non-normalized verts!"

    # Extra check: besta_crosta strict L/R midline isolation past |x| > 0.04
    extra_msg = ""
    if fname == "monster_besta_crosta.fbx":
        vgs = v_meshes[0].vertex_groups
        idx_name = {vg.index: vg.name for vg in vgs}
        cross = 0
        for v in v_meshes[0].data.vertices:
            if v.co.x > 0.04:
                if any(idx_name.get(g.group, "").startswith(("Leg_FR_", "Leg_BR_")) and g.weight > 1e-4 for g in v.groups):
                    cross += 1
            elif v.co.x < -0.04:
                if any(idx_name.get(g.group, "").startswith(("Leg_FL_", "Leg_BL_")) and g.weight > 1e-4 for g in v.groups):
                    cross += 1
        assert cross == 0, f"besta_crosta still has {cross} L/R cross-bleed verts past |x|>0.04!"
        extra_msg += f" | cross_bleed={cross}"

    # Measure stretch via real Blender evaluated depsgraph
    after_5pt: Dict[str, float] = {}
    after_dense: Dict[str, float] = {}
    worst_info: Dict[str, Tuple[int, int, int, float, float]] = {}
    for act, tname, _, _ in v_take_entries:
        mx5, _ = measure_action_stretch(v_meshes[0], v_arm, act, sample_5pt=True, dense_steps=0)
        mxd, w = measure_action_stretch(v_meshes[0], v_arm, act, sample_5pt=True, dense_steps=16)
        after_5pt[tname] = mx5
        after_dense[tname] = mxd
        worst_info[tname] = w

    after_max_5pt = max(after_5pt.values())
    after_max_dense = max(after_dense.values())

    if fname == "monster_devorador_crosta.fbx":
        d_act = next(a for a in bpy.data.actions if "death" in a.name.lower())
        v_arm.animation_data_create()
        v_arm.animation_data.action = d_act
        f0, f1 = int(round(d_act.frame_range[0])), int(round(d_act.frame_range[1]))
        min_up_z = 1.0
        for f in range(f0, f1 + 1, 2):
            bpy.context.scene.frame_set(f)
            bpy.context.view_layer.update()
            mw = v_arm.matrix_world @ v_arm.pose.bones["body"].matrix
            up_z = (mw.to_3x3() @ Vector((0.0, 1.0, 0.0))).normalized().z
            min_up_z = min(min_up_z, up_z)
        mz0, mz1 = eval_mesh_world_z_bounds(v_meshes[0], v_arm, d_act, f1)
        extra_msg += f" | death_min_up_z={min_up_z:.3f} final_Z=[{mz0:.3f},{mz1:.3f}]"
        assert min_up_z > 0.75, f"Crab death still tips too much! min_up_z={min_up_z:.3f}"

        max_l4 = 0.0
        max_r4 = 0.0
        for act, _, _, _ in v_take_entries:
            v_arm.animation_data.action = act
            af0, af1 = int(round(act.frame_range[0])), int(round(act.frame_range[1]))
            for f in range(af0, af1 + 1, max(1, (af1 - af0) // 10)):
                bpy.context.scene.frame_set(f)
                bpy.context.view_layer.update()
                e_l4 = v_arm.pose.bones["L4_thigh"].rotation_quaternion.to_euler("XYZ")
                e_r4 = v_arm.pose.bones["R4_thigh"].rotation_quaternion.to_euler("XYZ")
                max_l4 = max(max_l4, *(abs(math.degrees(c)) for c in e_l4))
                max_r4 = max(max_r4, *(abs(math.degrees(c)) for c in e_r4))
        extra_msg += f" max_L4={max_l4:.1f}° max_R4={max_r4:.1f}°"
        assert max_l4 <= 29.0 and max_r4 <= 29.0, f"Crab L4/R4 exceeded +-28°: L4={max_l4:.1f}° R4={max_r4:.1f}°"

    passed = after_max_5pt <= target_limit and after_max_dense <= 2.0
    print(f"  AFTER : 5pt_max={after_max_5pt:.2f}x dense_max={after_max_dense:.2f}x | unw={unw} max_g={max_g} non_norm={non_norm}{extra_msg}")
    for _, tname, _, _ in sorted(v_take_entries, key=lambda x: x[1]):
        wf, wa, wb, rl, cl = worst_info[tname]
        short = tname.split("|")[-1]
        print(f"    {short:10s}: {before_clips[tname]:5.2f}x -> 5pt={after_5pt[tname]:4.2f}x dense={after_dense[tname]:4.2f}x (@f={wf} e=({wa},{wb}) rl={rl:.4f}->{cl:.4f})")
    print(f"  TAKES : {new_stacks}")

    return {
        "file": fname,
        "before_max": before_max,
        "after_5pt": after_max_5pt,
        "after_dense": after_max_dense,
        "target": target_limit,
        "pass": passed,
        "takes": new_stacks,
        "extra": extra_msg,
    }


def main() -> None:
    only = [a for a in sys.argv[sys.argv.index("--") + 1:]] if "--" in sys.argv else []
    files = only if only else list(TARGET_TARGETS.keys())
    results = [process_one(fn) for fn in files]

    print("\n" + "=" * 86)
    print("SUMMARY")
    print("=" * 86)
    all_ok = True
    for r in results:
        tag = "PASS" if r["pass"] else "FAIL"
        if not r["pass"]:
            all_ok = False
        print(f"  [{tag}] {r['file']:32s} {r['before_max']:5.2f}x -> 5pt={r['after_5pt']:4.2f}x dense={r['after_dense']:4.2f}x (target<={r['target']:.2f}x){r['extra']}")
    if not all_ok:
        sys.exit(2)


if __name__ == "__main__":
    main()
