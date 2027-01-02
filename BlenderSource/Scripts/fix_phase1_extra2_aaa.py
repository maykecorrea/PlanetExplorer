"""Fix skinning weight defects on Phase 1 extra FBXs while preserving all animations.

Targets (exclusively):
1. Game/Assets/Resources/Models/KharDun/boss_colosso_caranguejo_cosmico.fbx
   - Eliminate hard 4th-bone-group flip cliffs & seam tears (walk was 4.6227x)
     via targeted stretch-guided Laplacian + edge-consensus weight relaxation
     with strict max-4 bone groups/vertex and normalization.
   - Preserves 100% of original animation keyframes/amplitude.
   - Target: max_stretch <= 1.95x across ALL edges and ALL 6 clips.
2. Game/Assets/Resources/Models/KharDun/monster_escaravelho_general.fbx
   - Enforce strict max-4 bone groups per vertex (was maxG=6, 963 verts > 4)
     and normalize all vertex weights (sum == 1.0), plus targeted relaxation
     only if any seam edge rises above target.
   - Preserves 100% of original animation keyframes/amplitude.
   - Target: maxG <= 4, unweighted == 0, max_stretch <= 1.85x across ALL 5 clips.

Run:
  env -u PYTHONPATH -u PYTHONHOME /usr/bin/blender --background --python BlenderSource/Scripts/fix_phase1_extra2_aaa.py
"""

from __future__ import annotations

import os
import re
import subprocess
import sys
import tempfile
from pathlib import Path
from typing import Dict, List, Sequence, Tuple

import bpy
import numpy as np


REPO_ROOT = Path(__file__).resolve().parents[2]

TARGETS = [
    {
        "rel_path": "Game/Assets/Resources/Models/KharDun/boss_colosso_caranguejo_cosmico.fbx",
        "target_stretch": 1.95,
        "relax_goal": 1.80,
        "trigger_stretch": 1.68,
        "max_iters": 80,
    },
    {
        "rel_path": "Game/Assets/Resources/Models/KharDun/monster_escaravelho_general.fbx",
        "target_stretch": 1.85,
        "relax_goal": 1.68,
        "trigger_stretch": 1.60,
        "max_iters": 40,
    },
]

SAMPLE_PCTS_5 = (0.0, 0.25, 0.5, 0.75, 1.0)
SAMPLE_PCTS_DENSE = tuple(i / 10.0 for i in range(11))


# ---------------------------------------------------------------------------
# Metadata & Binary FBX Parsing
# ---------------------------------------------------------------------------
def parse_meta_clips(meta_path: Path) -> List[Dict[str, object]]:
    text = meta_path.read_text(encoding="utf-8")
    clips: List[Dict[str, object]] = []
    cur: Dict[str, object] = {}
    in_clips = False
    for raw in text.splitlines():
        if re.match(r"^\s*clipAnimations:\s*$", raw):
            in_clips = True
            continue
        if in_clips and re.match(r"^\s{0,4}[a-zA-Z_][a-zA-Z0-9_]*:\s*", raw) and not raw.strip().startswith("-"):
            if cur and "takeName" in cur:
                clips.append(cur)
                cur = {}
            in_clips = False
            continue
        if not in_clips:
            continue
        if re.match(r"^\s*-\s+serializedVersion:", raw):
            if cur and "takeName" in cur:
                clips.append(cur)
            cur = {}
            continue
        for key in ("name", "takeName", "firstFrame", "lastFrame"):
            m = re.match(r"^\s+" + key + r":\s*(.*)\s*$", raw)
            if m:
                val = m.group(1).strip()
                if key in ("firstFrame", "lastFrame"):
                    cur[key] = int(round(float(val)))
                else:
                    cur[key] = val
    if cur and "takeName" in cur:
        clips.append(cur)
    return clips


def read_binary_fbx_anim_stacks(fbx_path: Path) -> List[str]:
    data = fbx_path.read_bytes()
    names = set()
    for m in re.finditer(rb"([A-Za-z0-9_| .\-]{1,128})\x00\x01AnimStack", data):
        names.add(m.group(1).decode("utf-8", "replace"))
    return sorted(names)


def extract_take_name(action_name: str) -> str:
    if "|" in action_name:
        return action_name.split("|", 1)[1]
    return action_name


# ---------------------------------------------------------------------------
# Integrity Snapshot
# ---------------------------------------------------------------------------
def collect_scene_snapshot(fbx_path: Path) -> Dict[str, object]:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=str(fbx_path))
    arms = [o for o in bpy.data.objects if o.type == "ARMATURE"]
    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    assert len(arms) == 1, f"Expected 1 armature in {fbx_path}, got {len(arms)}"
    assert len(meshes) == 1, f"Expected 1 mesh in {fbx_path}, got {len(meshes)}"
    arm = arms[0]
    mesh = meshes[0]
    me = mesh.data

    bones = []
    for b in arm.data.bones:
        h = arm.matrix_world @ b.head_local
        t = arm.matrix_world @ b.tail_local
        bones.append({
            "name": b.name,
            "parent": b.parent.name if b.parent else None,
            "head": (float(h.x), float(h.y), float(h.z)),
            "tail": (float(t.x), float(t.y), float(t.z)),
        })

    packed_count = sum(1 for img in bpy.data.images if getattr(img, "packed_file", None) is not None)
    mats = [m.name if m else "" for m in me.materials]

    return {
        "arm_name": arm.name,
        "arm_scale": tuple(float(c) for c in arm.scale),
        "arm_rot": tuple(float(c) for c in arm.rotation_euler),
        "arm_loc": tuple(float(c) for c in arm.location),
        "mesh_name": mesh.name,
        "verts": len(me.vertices),
        "edges": len(me.edges),
        "polys": len(me.polygons),
        "uv_layers": len(me.uv_layers),
        "materials": mats,
        "image_count": len(bpy.data.images),
        "image_names": sorted(img.name for img in bpy.data.images),
        "packed_count": packed_count,
        "bones": bones,
        "fps": int(bpy.context.scene.render.fps),
    }


def assert_snapshot_equal(before: Dict[str, object], after: Dict[str, object], label: str) -> None:
    for key in ("verts", "edges", "polys", "uv_layers", "materials", "image_count", "packed_count"):
        assert before[key] == after[key], f"{label}: mismatch on {key}: {before[key]} != {after[key]}"
    for key in ("arm_scale", "arm_rot", "arm_loc"):
        bv = np.array(before[key], dtype=np.float64)
        av = np.array(after[key], dtype=np.float64)
        assert np.allclose(bv, av, atol=1e-4), f"{label}: mismatch on {key}: {bv} != {av}"
    bb = before["bones"]
    ab = after["bones"]
    assert len(bb) == len(ab), f"{label}: bone count mismatch {len(bb)} != {len(ab)}"
    b_map = {b["name"]: b for b in bb}
    a_map = {b["name"]: b for b in ab}
    assert set(b_map.keys()) == set(a_map.keys()), f"{label}: bone names mismatch"
    for name in b_map:
        assert b_map[name]["parent"] == a_map[name]["parent"], f"{label}: parent mismatch on {name}"
        assert np.allclose(b_map[name]["head"], a_map[name]["head"], atol=1e-3), (
            f"{label}: rest head mismatch on {name}: {b_map[name]['head']} vs {a_map[name]['head']}"
        )
        assert np.allclose(b_map[name]["tail"], a_map[name]["tail"], atol=1e-3), (
            f"{label}: rest tail mismatch on {name}: {b_map[name]['tail']} vs {a_map[name]['tail']}"
        )


# ---------------------------------------------------------------------------
# Weight Extraction, Max-4 Enforcement, & Vectorized LBS Evaluation
# ---------------------------------------------------------------------------
def extract_weight_matrix(mesh: bpy.types.Object, bone_names: Sequence[str]) -> np.ndarray:
    me = mesh.data
    n_v = len(me.vertices)
    n_b = len(bone_names)
    bone_to_idx = {n: i for i, n in enumerate(bone_names)}
    vg_to_bidx = {}
    for vg in mesh.vertex_groups:
        if vg.name in bone_to_idx:
            vg_to_bidx[vg.index] = bone_to_idx[vg.name]

    W = np.zeros((n_v, n_b), dtype=np.float64)
    for v in me.vertices:
        vi = v.index
        for g in v.groups:
            bi = vg_to_bidx.get(g.group)
            if bi is not None and g.weight > 0.0:
                W[vi, bi] = g.weight
    return W


def enforce_max4_and_normalize(W: np.ndarray, min_weight: float = 1e-6) -> np.ndarray:
    """Keep strictly at most 4 largest weights per vertex and normalize rows to 1.0."""
    out = np.where(W > min_weight, W, 0.0)
    n_v, n_b = out.shape
    if n_b > 4:
        # Zero everything outside top-4 per row
        idx = np.argpartition(out, n_b - 4, axis=1)[:, : n_b - 4]
        rows = np.arange(n_v)[:, None]
        out[rows, idx] = 0.0
    # Re-zero numerical dust and normalize
    out = np.where(out > min_weight, out, 0.0)
    sums = out.sum(axis=1, keepdims=True)
    zero_mask = (sums[:, 0] <= 1e-12)
    if np.any(zero_mask):
        # Fallback to largest original weight for any vertex that somehow emptied
        fallback_b = np.argmax(W[zero_mask], axis=1)
        out[zero_mask, :] = 0.0
        out[np.where(zero_mask)[0], fallback_b] = 1.0
        sums = out.sum(axis=1, keepdims=True)
    out /= sums
    # Guard against tiny weights dropped by exporter: if >4 still impossible, assert
    return out


def compute_weight_stats(mesh: bpy.types.Object) -> Dict[str, int]:
    me = mesh.data
    unweighted = 0
    max_g = 0
    gt4 = 0
    bad_sum = 0
    for v in me.vertices:
        gs = [g.weight for g in v.groups if g.weight > 1e-6]
        c = len(gs)
        if c == 0:
            unweighted += 1
        if c > max_g:
            max_g = c
        if c > 4:
            gt4 += 1
        if abs(sum(g.weight for g in v.groups) - 1.0) > 1e-3:
            bad_sum += 1
    return {"unweighted": unweighted, "maxG": max_g, "gt4": gt4, "bad_sum": bad_sum}


def build_edge_adjacency(n_v: int, edges: np.ndarray, rest_len: np.ndarray):
    """Precompute adjacency arrays for fast vectorized inverse-edge-length Laplacian."""
    u = edges[:, 0]
    v = edges[:, 1]
    w = 1.0 / np.maximum(rest_len, 1e-4)
    # Build CSR-like edge list (both directions)
    src = np.concatenate([u, v])
    dst = np.concatenate([v, u])
    ew = np.concatenate([w, w])
    w_sum = np.zeros(n_v, dtype=np.float64)
    np.add.at(w_sum, src, ew)
    w_sum = np.maximum(w_sum, 1e-12)
    # Adjacency sets for fast ring dilation
    adj_sets: List[List[int]] = [[] for _ in range(n_v)]
    for a, b in edges:
        ai, bi = int(a), int(b)
        adj_sets[ai].append(bi)
        adj_sets[bi].append(ai)
    return src, dst, ew, w_sum, adj_sets


def laplacian_neighbor_avg(W: np.ndarray, src: np.ndarray, dst: np.ndarray, ew: np.ndarray, w_sum: np.ndarray) -> np.ndarray:
    acc = np.zeros_like(W)
    np.add.at(acc, src, W[dst] * ew[:, None])
    return acc / w_sum[:, None]


def collect_sample_skin_matrices(
    arm: bpy.types.Object,
    mesh: bpy.types.Object,
    bone_names: Sequence[str],
    actions_by_take: Dict[str, bpy.types.Action],
    pcts: Sequence[float],
) -> List[Tuple[str, int, np.ndarray]]:
    """Collect (take_name, frame, skin_matrices[n_b, 3, 4]) in mesh local space."""
    scene = bpy.context.scene
    arm.animation_data_create()
    # Keep track of active pose bones & rest inverse
    rest_inv = [arm.data.bones[n].matrix_local.inverted() for n in bone_names]
    mesh_inv = mesh.matrix_world.inverted()
    samples: List[Tuple[str, int, np.ndarray]] = []
    n_b = len(bone_names)

    for take_name in sorted(actions_by_take.keys()):
        act = actions_by_take[take_name]
        arm.animation_data.action = act
        f0, f1 = act.frame_range
        seen = set()
        for p in pcts:
            f = int(round(f0 + p * (f1 - f0)))
            if f in seen:
                continue
            seen.add(f)
            scene.frame_set(f)
            bpy.context.view_layer.update()
            base = mesh_inv @ arm.matrix_world
            mats = np.empty((n_b, 3, 4), dtype=np.float64)
            for bi, bname in enumerate(bone_names):
                m = base @ arm.pose.bones[bname].matrix @ rest_inv[bi]
                mats[bi, 0, :] = (m[0][0], m[0][1], m[0][2], m[0][3])
                mats[bi, 1, :] = (m[1][0], m[1][1], m[1][2], m[1][3])
                mats[bi, 2, :] = (m[2][0], m[2][1], m[2][2], m[2][3])
            samples.append((take_name, f, mats))
    return samples


def eval_lbs_edge_stretch(
    W: np.ndarray,
    rest_h: np.ndarray,
    edges: np.ndarray,
    rest_len: np.ndarray,
    valid_mask: np.ndarray,
    samples: Sequence[Tuple[str, int, np.ndarray]],
) -> Tuple[np.ndarray, Dict[str, float]]:
    """Compute per-edge max stretch across all samples and per-clip peak stretch."""
    n_v, n_b = W.shape
    u = edges[:, 0]
    v = edges[:, 1]
    edge_max = np.zeros(len(edges), dtype=np.float64)
    clip_max: Dict[str, float] = {}
    inv_rest = np.zeros_like(rest_len)
    inv_rest[valid_mask] = 1.0 / rest_len[valid_mask]

    # Pre-find active vertices per bone for speed
    active_b = [np.where(W[:, b] > 1e-8)[0] for b in range(n_b)]

    for take_name, _f, mats in samples:
        co = np.zeros((n_v, 3), dtype=np.float64)
        for b in range(n_b):
            vi = active_b[b]
            if vi.size == 0:
                continue
            transformed = rest_h[vi] @ mats[b].T  # (k, 3)
            co[vi] += transformed * W[vi, b:b + 1]
        diff = co[u] - co[v]
        d_len = np.sqrt(np.einsum("ij,ij->i", diff, diff))
        ratio = d_len * inv_rest
        np.maximum(edge_max, ratio, out=edge_max)
        r_max = float(ratio.max())
        if take_name not in clip_max or r_max > clip_max[take_name]:
            clip_max[take_name] = r_max
    return edge_max, clip_max


def eval_blender_depsgraph_stretch(
    arm: bpy.types.Object,
    mesh: bpy.types.Object,
    actions_by_take: Dict[str, bpy.types.Action],
    pcts: Sequence[float],
) -> Tuple[float, Dict[str, Tuple[float, int, float, float]]]:
    """Ground-truth stretch audit using Blender's evaluated depsgraph across ALL edges."""
    me = mesh.data
    n_v = len(me.vertices)
    edges = np.array([e.vertices[:] for e in me.edges], dtype=np.int32)
    rest_co = np.empty(n_v * 3, dtype=np.float64)
    me.vertices.foreach_get("co", rest_co)
    rest_co = rest_co.reshape(n_v, 3)
    rest_len = np.linalg.norm(rest_co[edges[:, 0]] - rest_co[edges[:, 1]], axis=1)
    valid = rest_len > 1e-6
    inv_rest = np.zeros_like(rest_len)
    inv_rest[valid] = 1.0 / rest_len[valid]

    scene = bpy.context.scene
    arm.animation_data_create()
    clip_info: Dict[str, Tuple[float, int, float, float]] = {}
    overall_max = 0.0

    for take_name in sorted(actions_by_take.keys()):
        act = actions_by_take[take_name]
        arm.animation_data.action = act
        f0, f1 = act.frame_range
        c_max = 0.0
        c_frame = int(round(f0))
        c_rlen = 0.0
        c_dlen = 0.0
        for p in pcts:
            f = int(round(f0 + p * (f1 - f0)))
            scene.frame_set(f)
            dg = bpy.context.evaluated_depsgraph_get()
            eval_obj = mesh.evaluated_get(dg)
            me_eval = eval_obj.to_mesh()
            co = np.empty(n_v * 3, dtype=np.float64)
            me_eval.vertices.foreach_get("co", co)
            co = co.reshape(n_v, 3)
            eval_obj.to_mesh_clear()

            d_len = np.linalg.norm(co[edges[:, 0]] - co[edges[:, 1]], axis=1)
            ratio = d_len * inv_rest
            ei = int(np.argmax(ratio))
            r = float(ratio[ei])
            if r > c_max:
                c_max = r
                c_frame = f
                c_rlen = float(rest_len[ei])
                c_dlen = float(d_len[ei])
        clip_info[take_name] = (c_max, c_frame, c_rlen, c_dlen)
        overall_max = max(overall_max, c_max)
    return overall_max, clip_info


def dilate_vertices(seed_verts: np.ndarray, adj_sets: List[List[int]], rings: int) -> np.ndarray:
    mask = seed_verts.copy()
    frontier = set(int(v) for v in np.where(mask)[0])
    for _ in range(rings):
        nxt = set()
        for v in frontier:
            for nb in adj_sets[v]:
                if not mask[nb]:
                    mask[nb] = True
                    nxt.add(nb)
        if not nxt:
            break
        frontier = nxt
    return mask


# ---------------------------------------------------------------------------
# Targeted Adaptive Weight Relaxation
# ---------------------------------------------------------------------------
def relax_weights_preserving_anims(
    W_raw: np.ndarray,
    edges: np.ndarray,
    rest_co: np.ndarray,
    samples: Sequence[Tuple[str, int, np.ndarray]],
    relax_goal: float,
    trigger_stretch: float,
    max_iters: int,
) -> Tuple[np.ndarray, float, Dict[str, float]]:
    n_v, _n_b = W_raw.shape
    rest_h = np.concatenate([rest_co, np.ones((n_v, 1), dtype=np.float64)], axis=1)
    rest_len = np.linalg.norm(rest_co[edges[:, 0]] - rest_co[edges[:, 1]], axis=1)
    valid = rest_len > 1e-6
    src, dst, ew, w_sum, adj_sets = build_edge_adjacency(n_v, edges, rest_len)

    # Start with strictly valid max-4 normalized weights
    W = enforce_max4_and_normalize(W_raw)
    W_best = W.copy()
    edge_max, clip_max = eval_lbs_edge_stretch(W, rest_h, edges, rest_len, valid, samples)
    best_peak = float(edge_max.max())
    best_clips = dict(clip_max)

    print(f"    LBS iter 00: peak={best_peak:.4f}x | edges>{trigger_stretch:.2f}={int(np.sum(edge_max > trigger_stretch))} | edges>{relax_goal:.2f}={int(np.sum(edge_max > relax_goal))}")
    if best_peak <= relax_goal:
        return W_best, best_peak, best_clips

    # Keep a continuous (unpruned) smoothed buffer only for hot regions so we never oscillate
    W_smooth = W_raw.copy()
    # Normalize raw buffer rows so blending is scale-consistent
    raw_sums = W_smooth.sum(axis=1, keepdims=True)
    W_smooth = np.where(raw_sums > 1e-12, W_smooth / np.maximum(raw_sums, 1e-12), W)

    # Track per-vertex persistence of hotness so stubborn seam cliffs get wider relaxation
    hot_count = np.zeros(n_v, dtype=np.int32)

    for it in range(1, max_iters + 1):
        hot_e_idx = np.where(edge_max > trigger_stretch)[0]
        if hot_e_idx.size == 0 or float(edge_max.max()) <= relax_goal:
            break

        very_hot_e_idx = np.where(edge_max > relax_goal)[0]

        # Seed vertices around stretched edges
        seed_hot = np.zeros(n_v, dtype=bool)
        seed_hot[edges[hot_e_idx, 0]] = True
        seed_hot[edges[hot_e_idx, 1]] = True
        hot_count[seed_hot] += 1

        seed_very = np.zeros(n_v, dtype=bool)
        if very_hot_e_idx.size > 0:
            seed_very[edges[very_hot_e_idx, 0]] = True
            seed_very[edges[very_hot_e_idx, 1]] = True

        # Grow relaxation radius gently around stubborn hot vertices
        region1 = dilate_vertices(seed_hot, adj_sets, rings=2)
        region2 = dilate_vertices(seed_very, adj_sets, rings=3)
        stubborn = hot_count >= 5
        if np.any(stubborn):
            region2 |= dilate_vertices(stubborn, adj_sets, rings=4)

        # 1) Smooth the current projected max-4 weights via inverse-edge-length Laplacian
        #    within the hot region (uninvolved areas stay 100% untouched!)
        W_nbr = laplacian_neighbor_avg(W, src, dst, ew, w_sum)
        W_next = W.copy()

        alpha_r1 = 0.35
        alpha_r2 = 0.55
        W_next[region1] = (1.0 - alpha_r1) * W[region1] + alpha_r1 * W_nbr[region1]
        W_next[region2] = (1.0 - alpha_r2) * W[region2] + alpha_r2 * W_nbr[region2]

        # Also diffuse W_smooth for hot edges to prevent top-4 flip-flops
        Ws_nbr = laplacian_neighbor_avg(W_smooth, src, dst, ew, w_sum)
        W_smooth[region1] = 0.5 * W_smooth[region1] + 0.5 * Ws_nbr[region1]
        W_smooth[region2] = 0.3 * W_smooth[region2] + 0.7 * Ws_nbr[region2]

        # 2) Explicit edge-consensus pull on edges STILL above trigger_stretch:
        #    both endpoints share the exact same top-4 consensus vector, eliminating
        #    4th-bone-group flip cliffs directly!
        W_cons = W_next.copy()
        for ei in hot_e_idx:
            u, v = int(edges[ei, 0]), int(edges[ei, 1])
            s = float(edge_max[ei])
            # Stronger consensus blend for higher stretch
            pull = min(0.85, max(0.35, (s - trigger_stretch) * 1.15))
            pair = 0.5 * (W_smooth[u] + W_smooth[v])
            pair_4 = enforce_max4_and_normalize(pair[None, :])[0]
            W_cons[u] = (1.0 - pull) * W_cons[u] + pull * pair_4
            W_cons[v] = (1.0 - pull) * W_cons[v] + pull * pair_4
            # Keep W_smooth aligned with consensus on stubborn edges
            if s > relax_goal:
                W_smooth[u] = 0.4 * W_smooth[u] + 0.6 * pair_4
                W_smooth[v] = 0.4 * W_smooth[v] + 0.6 * pair_4

        # 3) Enforce strict top-4 & normalize
        W = enforce_max4_and_normalize(W_cons)
        edge_max, clip_max = eval_lbs_edge_stretch(W, rest_h, edges, rest_len, valid, samples)
        cur_peak = float(edge_max.max())

        if cur_peak < best_peak:
            best_peak = cur_peak
            W_best = W.copy()
            best_clips = dict(clip_max)

        if it == 1 or it % 5 == 0 or cur_peak <= relax_goal:
            print(
                f"    LBS iter {it:02d}: cur={cur_peak:.4f}x best={best_peak:.4f}x | "
                f"edges>{trigger_stretch:.2f}={int(np.sum(edge_max > trigger_stretch))} | "
                f"edges>{relax_goal:.2f}={int(np.sum(edge_max > relax_goal))}"
            )
        if cur_peak <= relax_goal:
            break

    return W_best, best_peak, best_clips


def apply_weight_matrix(mesh: bpy.types.Object, bone_names: Sequence[str], W: np.ndarray) -> None:
    """Write strictly <=4 normalized bone weights per vertex back into Blender mesh."""
    me = mesh.data
    n_v, n_b = W.shape
    vg_by_name = {vg.name: vg for vg in mesh.vertex_groups}
    for bname in bone_names:
        if bname not in vg_by_name:
            vg_by_name[bname] = mesh.vertex_groups.new(name=bname)
    # Remove all existing memberships cleanly so zero stale/5th groups survive
    all_v_indices = list(range(n_v))
    for vg in mesh.vertex_groups:
        vg.remove(all_v_indices)

    for vi in range(n_v):
        row = W[vi]
        nz = np.where(row > 1e-6)[0]
        assert 1 <= nz.size <= 4, f"Vertex {vi} has invalid group count {nz.size}"
        # Renormalize strictly after filtering >1e-6 so exact sum == 1.0
        ws = row[nz].astype(np.float64)
        ws /= ws.sum()
        for bi, w in zip(nz, ws):
            vg_by_name[bone_names[int(bi)]].add([vi], float(w), "REPLACE")


# ---------------------------------------------------------------------------
# FBX Export Preserving Exact AnimStack Take Names & Frame Ranges
# ---------------------------------------------------------------------------
def export_preserving_takes(
    fbx_path: Path,
    arm: bpy.types.Object,
    mesh: bpy.types.Object,
    actions_by_take: Dict[str, bpy.types.Action],
    meta_clips: Sequence[Dict[str, object]],
    fps: int,
    has_packed: bool,
) -> None:
    scene = bpy.context.scene
    scene.render.fps = fps
    scene.render.fps_base = 1.0
    scene.frame_start = 0
    scene.frame_end = max(int(c["lastFrame"]) - int(c["firstFrame"]) for c in meta_clips)

    arm.animation_data_create()
    arm.animation_data.action = None
    while arm.animation_data.nla_tracks:
        arm.animation_data.nla_tracks.remove(arm.animation_data.nla_tracks[0])

    for mc in meta_clips:
        take_name = str(mc["takeName"])
        meta_dur = int(mc["lastFrame"]) - int(mc["firstFrame"])
        assert take_name in actions_by_take, f"Missing action for meta takeName '{take_name}'"
        act = actions_by_take[take_name]
        orig_f0, orig_f1 = act.frame_range
        act.name = take_name
        act.use_fake_user = True

        track = arm.animation_data.nla_tracks.new()
        track.name = take_name
        strip = track.strips.new(take_name, 0, act)
        strip.name = take_name
        strip.action_frame_start = float(orig_f0)
        strip.action_frame_end = float(orig_f1)
        strip.frame_start = 0.0
        strip.frame_end = float(meta_dur)
        track.mute = False

    # Reset pose to rest before export
    arm.data.pose_position = "POSE"
    for pb in arm.pose.bones:
        pb.location = (0.0, 0.0, 0.0)
        pb.rotation_quaternion = (1.0, 0.0, 0.0, 0.0)
        pb.rotation_euler = (0.0, 0.0, 0.0)
        pb.scale = (1.0, 1.0, 1.0)
    bpy.context.view_layer.update()

    bpy.ops.object.mode_set(mode="OBJECT")
    bpy.ops.object.select_all(action="DESELECT")
    arm.select_set(True)
    mesh.select_set(True)
    bpy.context.view_layer.objects.active = arm

    path_mode = "COPY" if has_packed else "AUTO"
    embed_textures = bool(has_packed)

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
        path_mode=path_mode,
        embed_textures=embed_textures,
    )


# ---------------------------------------------------------------------------
# Main Pipeline per Target
# ---------------------------------------------------------------------------
def process_target(cfg: Dict[str, object], tmp_dir: Path) -> Dict[str, object]:
    rel_path = str(cfg["rel_path"])
    fbx_path = REPO_ROOT / rel_path
    meta_path = Path(str(fbx_path) + ".meta")
    target_stretch = float(cfg["target_stretch"])
    relax_goal = float(cfg["relax_goal"])
    trigger_stretch = float(cfg["trigger_stretch"])
    max_iters = int(cfg["max_iters"])

    print(f"\n==================================================================")
    print(f"PROCESSING: {rel_path}")
    print(f"==================================================================")

    meta_clips = parse_meta_clips(meta_path)
    meta_takes = sorted(str(c["takeName"]) for c in meta_clips)
    assert meta_clips, f"No clipAnimations found in {meta_path}"

    # Extract HEAD reference FBX to temp dir for exact regression diff
    head_fbx = tmp_dir / f"head_{fbx_path.name}"
    raw_bytes = subprocess.check_output(["git", "show", f"HEAD:{rel_path}"], cwd=str(REPO_ROOT))
    head_fbx.write_bytes(raw_bytes)
    head_snap = collect_scene_snapshot(head_fbx)
    head_stacks = read_binary_fbx_anim_stacks(head_fbx)
    print(f"  HEAD snap: verts={head_snap['verts']} edges={head_snap['edges']} polys={head_snap['polys']} uvs={head_snap['uv_layers']} mats={head_snap['materials']} imgs={head_snap['image_count']}(pk={head_snap['packed_count']}) bones={len(head_snap['bones'])} fps={head_snap['fps']}")
    print(f"  Meta takes ({len(meta_takes)}): {meta_takes} | HEAD binary stacks: {head_stacks}")

    # Load working FBX
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=str(fbx_path))
    has_packed = any(getattr(img, "packed_file", None) is not None for img in bpy.data.images)
    arm = [o for o in bpy.data.objects if o.type == "ARMATURE"][0]
    mesh = [o for o in bpy.data.objects if o.type == "MESH"][0]
    me = mesh.data
    bone_names = [b.name for b in arm.data.bones]
    actions_by_take = {extract_take_name(a.name): a for a in bpy.data.actions}
    fps = int(bpy.context.scene.render.fps)

    for t in meta_takes:
        assert t in actions_by_take, f"{rel_path}: missing action for take '{t}' (got {sorted(actions_by_take.keys())})"

    wstats_before = compute_weight_stats(mesh)
    before_max_5pt, before_clips_5pt = eval_blender_depsgraph_stretch(arm, mesh, actions_by_take, SAMPLE_PCTS_5)
    print(f"  BEFORE weights: {wstats_before}")
    print(f"  BEFORE stretch (5-pt): max={before_max_5pt:.4f}x | " + ", ".join(f"{k}={v[0]:.4f}x" for k, v in before_clips_5pt.items()))

    # Extract mesh geometry & weights for vectorized relaxation
    n_v = len(me.vertices)
    rest_co = np.empty(n_v * 3, dtype=np.float64)
    me.vertices.foreach_get("co", rest_co)
    rest_co = rest_co.reshape(n_v, 3)
    edges = np.array([e.vertices[:] for e in me.edges], dtype=np.int32)
    W_raw = extract_weight_matrix(mesh, bone_names)

    # Sample dense frames (union of 0/25/50/75/100 and 0/10/.../100) for LBS optimization
    opt_pcts = sorted(set(SAMPLE_PCTS_5) | set(SAMPLE_PCTS_DENSE))
    samples = collect_sample_skin_matrices(arm, mesh, bone_names, actions_by_take, opt_pcts)
    print(f"  Collected {len(samples)} pose samples across {len(actions_by_take)} clips for vectorized LBS relaxation")

    # Reset scene action before writing weights
    W_opt, opt_peak, opt_clips = relax_weights_preserving_anims(
        W_raw=W_raw,
        edges=edges,
        rest_co=rest_co,
        samples=samples,
        relax_goal=relax_goal,
        trigger_stretch=trigger_stretch,
        max_iters=max_iters,
    )
    print(f"  LBS OPT DONE: peak={opt_peak:.4f}x | " + ", ".join(f"{k}={v:.4f}x" for k, v in sorted(opt_clips.items())))

    apply_weight_matrix(mesh, bone_names, W_opt)
    wstats_mid = compute_weight_stats(mesh)
    assert wstats_mid["unweighted"] == 0, f"{rel_path}: unweighted={wstats_mid['unweighted']}"
    assert wstats_mid["maxG"] <= 4, f"{rel_path}: maxG={wstats_mid['maxG']}"
    assert wstats_mid["bad_sum"] == 0, f"{rel_path}: bad_sum={wstats_mid['bad_sum']}"

    # Export preserving exact take names, frame counts, and packed texture setting
    export_preserving_takes(
        fbx_path=fbx_path,
        arm=arm,
        mesh=mesh,
        actions_by_take=actions_by_take,
        meta_clips=meta_clips,
        fps=fps,
        has_packed=has_packed,
    )
    print(f"  EXPORTED: {fbx_path} (has_packed={has_packed}, path_mode={'COPY' if has_packed else 'AUTO'}, embed_textures={has_packed})")

    # ------------------------------------------------------------------
    # Full Independent Re-import & Binary Verification
    # ------------------------------------------------------------------
    after_snap = collect_scene_snapshot(fbx_path)
    assert_snapshot_equal(head_snap, after_snap, rel_path)

    bin_stacks = read_binary_fbx_anim_stacks(fbx_path)
    assert bin_stacks == meta_takes, f"{rel_path}: binary AnimStack mismatch: {bin_stacks} vs meta {meta_takes}"

    # Already imported inside collect_scene_snapshot -> reuse active scene!
    arm_re = [o for o in bpy.data.objects if o.type == "ARMATURE"][0]
    mesh_re = [o for o in bpy.data.objects if o.type == "MESH"][0]
    actions_re = {extract_take_name(a.name): a for a in bpy.data.actions}
    assert sorted(actions_re.keys()) == meta_takes, f"{rel_path}: re-import action mismatch: {sorted(actions_re.keys())} vs {meta_takes}"

    # Verify exact frame durations match .fbx.meta
    for mc in meta_clips:
        tn = str(mc["takeName"])
        meta_dur = int(mc["lastFrame"]) - int(mc["firstFrame"])
        f0, f1 = actions_re[tn].frame_range
        re_dur = int(round(f1 - f0))
        assert re_dur == meta_dur, f"{rel_path}: take '{tn}' duration mismatch: {re_dur} vs meta {meta_dur} (range {f0}..{f1})"

    wstats_after = compute_weight_stats(mesh_re)
    assert wstats_after["unweighted"] == 0, f"{rel_path}: re-import unweighted={wstats_after['unweighted']}"
    assert wstats_after["maxG"] <= 4, f"{rel_path}: re-import maxG={wstats_after['maxG']}"
    assert wstats_after["gt4"] == 0, f"{rel_path}: re-import gt4={wstats_after['gt4']}"
    assert wstats_after["bad_sum"] == 0, f"{rel_path}: re-import bad_sum={wstats_after['bad_sum']}"

    after_max_5pt, after_clips_5pt = eval_blender_depsgraph_stretch(arm_re, mesh_re, actions_re, SAMPLE_PCTS_5)
    after_max_dense, after_clips_dense = eval_blender_depsgraph_stretch(arm_re, mesh_re, actions_re, SAMPLE_PCTS_DENSE)

    print(f"  AFTER weights: {wstats_after}")
    print(f"  AFTER binary AnimStacks: {bin_stacks}")
    print(f"  AFTER stretch (5-pt):  max={after_max_5pt:.4f}x | " + ", ".join(f"{k}={v[0]:.4f}x" for k, v in after_clips_5pt.items()))
    print(f"  AFTER stretch (11-pt): max={after_max_dense:.4f}x | " + ", ".join(f"{k}={v[0]:.4f}x" for k, v in after_clips_dense.items()))

    assert after_max_5pt <= target_stretch, (
        f"{rel_path}: 5-pt max_stretch {after_max_5pt:.4f}x exceeds target {target_stretch:.2f}x"
    )
    assert after_max_dense <= target_stretch, (
        f"{rel_path}: 11-pt max_stretch {after_max_dense:.4f}x exceeds target {target_stretch:.2f}x"
    )

    return {
        "name": fbx_path.name,
        "verts": after_snap["verts"],
        "bones": len(after_snap["bones"]),
        "uvs": after_snap["uv_layers"],
        "mats": len(after_snap["materials"]),
        "imgs": after_snap["image_count"],
        "packed": after_snap["packed_count"],
        "before_w": wstats_before,
        "after_w": wstats_after,
        "before_max": before_max_5pt,
        "before_clips": {k: v[0] for k, v in before_clips_5pt.items()},
        "after_max_5pt": after_max_5pt,
        "after_clips_5pt": {k: v[0] for k, v in after_clips_5pt.items()},
        "after_max_dense": after_max_dense,
        "after_clips_dense": {k: v[0] for k, v in after_clips_dense.items()},
        "takes": bin_stacks,
        "target": target_stretch,
    }


def main() -> None:
    results = []
    with tempfile.TemporaryDirectory(prefix="p1_extra2_") as td:
        tmp_dir = Path(td)
        for cfg in TARGETS:
            results.append(process_target(cfg, tmp_dir))

    print("\n==================================================================")
    print("ALL PHASE 1 EXTRA-2 TARGETS PASSED INDEPENDENT RE-IMPORT CHECKS")
    print("==================================================================")
    for r in results:
        print(
            f"- {r['name']}: verts={r['verts']} bones={r['bones']} uvs={r['uvs']} "
            f"mats={r['mats']} imgs={r['imgs']}(pk={r['packed']}) | "
            f"maxG {r['before_w']['maxG']}->{r['after_w']['maxG']} (gt4 {r['before_w']['gt4']}->{r['after_w']['gt4']}, unw={r['after_w']['unweighted']}, bad_sum={r['after_w']['bad_sum']}) | "
            f"stretch {r['before_max']:.4f}x -> {r['after_max_5pt']:.4f}x (5-pt) / {r['after_max_dense']:.4f}x (11-pt) <= {r['target']:.2f}x | "
            f"takes={r['takes']}"
        )


if __name__ == "__main__":
    main()
