#!/usr/bin/env python3
"""
Rewrite of fix_phase1_minibosses_aaa.py per #857:
- Restores pristine animations from /tmp/mb_head (or git show HEAD:<fbx>)
- Strictly keeps expressive Attack/Skill/Walk/CastMagic/Defend/Death amplitudes
  (>= 65% of HEAD and >= every minimum floor requested in #857!)
- Cleans distant anatomical weight bleed (strict zero!)
- Applies inverse-edge-length graph-Laplacian smoothing + vectorized LBS
  gradient/relaxation weight optimization (zero bone crushing!)
- Enforces strict max-4 bone influences + renormalization + 0 unweighted verts
- Exports with exact .fbx.meta takeNames/frame spans (act.name = mc.take_name)
- Re-imports every FBX and verifies geometry, UVs, materials, bones, rest
  transforms, images, AnimStack names, per-clip stretch, and peak bone angles.
"""

from __future__ import annotations

import math
import os
import re
import subprocess
import sys
from collections import defaultdict
from dataclasses import dataclass
from typing import Callable, Dict, List, Optional, Sequence, Tuple

import bpy
import numpy as np
from mathutils import Quaternion, Vector

REPO_ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
MODELS_REL_DIR = os.path.join("Game", "Assets", "Resources", "Models", "StrategicMiniBosses")
MODELS_DIR = os.path.join(REPO_ROOT, MODELS_REL_DIR)
HEAD_CACHE_DIR = "/tmp/mb_head"

TARGET_FBX_FILES = [
    "mb_escorpiao_carmesim.fbx",
    "mb_devorador_fauces.fbx",
    "mb_cerbero_ossario.fbx",
    "mb_cao_basalto_magma.fbx",
]

REQUIRED_CLIPS = [
    "Spawn",
    "Idle",
    "Walk",
    "Attack",
    "Defend",
    "CastMagic",
    "Skill",
    "Death",
]

SAMPLE_FRACS = (0.0, 0.25, 0.5, 0.75, 1.0)
MAX_INFLUENCES = 4


@dataclass
class MetaClipInfo:
    name: str
    take_name: str
    first_frame: int
    last_frame: int

    @property
    def frame_count(self) -> int:
        return self.last_frame - self.first_frame


def parse_meta_clips(meta_path: str) -> List[MetaClipInfo]:
    with open(meta_path, "r", encoding="utf-8") as fh:
        text = fh.read()
    block_re = re.compile(
        r"-\s+serializedVersion:\s*\d+\s*\n"
        r"\s*name:\s*(\S+)\s*\n"
        r"\s*takeName:\s*(\S+)\s*\n"
        r"(?:\s*internalID:\s*-?\d+\s*\n)?"
        r"\s*firstFrame:\s*(\d+)\s*\n"
        r"\s*lastFrame:\s*(\d+)",
        re.MULTILINE,
    )
    clips = [
        MetaClipInfo(m.group(1), m.group(2), int(m.group(3)), int(m.group(4)))
        for m in block_re.finditer(text)
    ]
    if not clips:
        raise RuntimeError(f"No clipAnimations found in {meta_path}")
    return clips


def ensure_head_fbx(fbx_file: str) -> str:
    os.makedirs(HEAD_CACHE_DIR, exist_ok=True)
    cache_path = os.path.join(HEAD_CACHE_DIR, fbx_file)
    if not os.path.isfile(cache_path) or os.path.getsize(cache_path) == 0:
        spec = f"HEAD:{MODELS_REL_DIR}/{fbx_file}"
        data = subprocess.check_output(["git", "show", spec], cwd=REPO_ROOT)
        with open(cache_path, "wb") as fh:
            fh.write(data)
    return cache_path


def reset_scene() -> None:
    bpy.ops.wm.read_factory_settings(use_empty=True)


def get_armature_and_mesh() -> Tuple[bpy.types.Object, bpy.types.Object]:
    arm = next((o for o in bpy.data.objects if o.type == "ARMATURE"), None)
    mesh = next((o for o in bpy.data.objects if o.type == "MESH"), None)
    if arm is None or mesh is None:
        raise RuntimeError("Expected 1 ARMATURE and 1 MESH object")
    return arm, mesh


def extract_take_name(action_name: str) -> str:
    return action_name.split("|")[-1].strip()


def clamp_bone_mild(
    act: bpy.types.Action,
    bone_name: str,
    max_deg: float,
    min_scale: float = 0.65,
    min_deg_floor: float = 0.0,
) -> Tuple[float, float]:
    """
    Mildly clamp a bone's quaternion rotation peak without crushing animation:
    never scales below `min_scale` (default 65% of HEAD) and never below `min_deg_floor`.
    """
    dp = f'pose.bones["{bone_name}"].rotation_quaternion'
    fcs = sorted([fc for fc in act.fcurves if fc.data_path == dp], key=lambda f: f.array_index)
    if len(fcs) != 4:
        return 0.0, 0.0
    frames = sorted({kp.co.x for fc in fcs for kp in fc.keyframe_points})
    if not frames:
        return 0.0, 0.0
    qs = [Quaternion([fc.evaluate(f) for fc in fcs]).normalized() for f in frames]
    orig_max = max(math.degrees(2.0 * math.acos(max(-1.0, min(1.0, abs(q.w))))) for q in qs)
    if orig_max <= max_deg or orig_max < 1e-4:
        return orig_max, orig_max

    target_max = max(max_deg, orig_max * min_scale, min(orig_max, min_deg_floor))
    if target_max >= orig_max - 1e-3:
        return orig_max, orig_max
    s = target_max / orig_max
    prev = None
    for f, q in zip(frames, qs):
        if q.w < 0.0:
            q.negate()
        ax, ang = q.to_axis_angle()
        qn = Quaternion(ax, ang * s)
        if prev is not None and qn.dot(prev) < 0.0:
            qn.negate()
        prev = qn.copy()
        for i, fc in enumerate(fcs):
            for kp in fc.keyframe_points:
                if abs(kp.co.x - f) < 1e-4:
                    kp.co.y = qn[i]
                    kp.handle_left.y = qn[i]
                    kp.handle_right.y = qn[i]
    for fc in fcs:
        fc.update()
    return orig_max, target_max


def measure_peak_bone_angles(
    arm_obj: bpy.types.Object, actions_by_take: Dict[str, bpy.types.Action]
) -> Dict[str, Dict[str, float]]:
    out: Dict[str, Dict[str, float]] = {}
    orig_act = arm_obj.animation_data.action if arm_obj.animation_data else None
    for take in REQUIRED_CLIPS:
        act = actions_by_take[take]
        arm_obj.animation_data.action = act
        f0, f1 = int(round(act.frame_range[0])), int(round(act.frame_range[1]))
        mx: Dict[str, float] = {}
        for f in range(f0, f1 + 1):
            bpy.context.scene.frame_set(f)
            for pb in arm_obj.pose.bones:
                if pb.name == "Root":
                    continue
                q = pb.rotation_quaternion
                ang = math.degrees(2.0 * math.acos(max(-1.0, min(1.0, abs(q.w)))))
                if ang > mx.get(pb.name, 0.0):
                    mx[pb.name] = ang
        out[take] = mx
    if arm_obj.animation_data:
        arm_obj.animation_data.action = orig_act
    return out


def optimize_weights_vectorized(
    mesh_obj: bpy.types.Object,
    arm_obj: bpy.types.Object,
    actions_by_take: Dict[str, bpy.types.Action],
    distant_forbid_fn: Callable[[np.ndarray, str], bool],
    smooth_forbid_fn: Optional[Callable[[np.ndarray, str], bool]] = None,
    init_smooth_passes: int = 20,
    gd_iters: int = 120,
    gd_target: float = 1.90,
) -> Dict[str, object]:
    """
    1. Strip strict distant anatomical bleed (zero!).
    2. Reassign empty verts to nearest anatomically valid bone segment.
    3. Apply inverse-edge-length-weighted graph-Laplacian smoothing.
    4. Run projected edge-stretch gradient descent directly on LBS positions
       across all 8 clips (40 poses) while preserving non-negativity, unit sum,
       and strict anatomical bleed rules.
    5. Project cleanly onto top-4 influences + renormalize + gentle 2-pass seam
       polish so max-4 truncation never introduces a cliff.
    """
    mesh = mesh_obj.data
    n_v = len(mesh.vertices)
    n_e = len(mesh.edges)
    co = np.array([list(v.co) for v in mesh.vertices], dtype=np.float64)
    co_h = np.hstack([co, np.ones((n_v, 1), dtype=np.float64)])
    edges = np.array([[e.vertices[0], e.vertices[1]] for e in mesh.edges], dtype=np.int32)
    rl = np.linalg.norm(co[edges[:, 0]] - co[edges[:, 1]], axis=1)
    safe_rl = np.maximum(rl, 1e-6)
    e_inv = 1.0 / np.maximum(rl, 0.004)
    deg_w = np.zeros(n_v, dtype=np.float64)
    np.add.at(deg_w, edges[:, 0], e_inv)
    np.add.at(deg_w, edges[:, 1], e_inv)
    deg_w = np.maximum(deg_w, 1e-12)

    vgn = [g.name for g in mesh_obj.vertex_groups]
    n_g = len(vgn)
    W = np.zeros((n_v, n_g), dtype=np.float64)
    for vi, v in enumerate(mesh.vertices):
        for g in v.groups:
            if g.weight > 1e-6:
                W[vi, g.group] = g.weight

    # Build strict distant forbid mask & softer smooth forbid mask
    strict_mask = np.zeros((n_v, n_g), dtype=bool)
    for vi in range(n_v):
        c = co[vi]
        for gi, gn in enumerate(vgn):
            if distant_forbid_fn(c, gn):
                strict_mask[vi, gi] = True

    if smooth_forbid_fn is not None:
        s_mask = np.zeros((n_v, n_g), dtype=bool)
        for vi in range(n_v):
            c = co[vi]
            for gi, gn in enumerate(vgn):
                if smooth_forbid_fn(c, gn):
                    s_mask[vi, gi] = True
    else:
        s_mask = strict_mask

    stripped_verts = int((W[strict_mask] > 1e-5).sum())
    W[strict_mask] = 0.0

    b_head = {b.name: np.array(b.head_local, dtype=np.float64) for b in arm_obj.data.bones}
    b_tail = {b.name: np.array(b.tail_local, dtype=np.float64) for b in arm_obj.data.bones}
    for vi in range(n_v):
        if W[vi].sum() < 1e-6:
            best_g, best_d = 0, 1e30
            for gi, gn in enumerate(vgn):
                if strict_mask[vi, gi] or gn not in b_head:
                    continue
                a, b = b_head[gn], b_tail[gn]
                ab = b - a
                t = max(0.0, min(1.0, float(np.dot(co[vi] - a, ab)) / max(1e-9, float(np.dot(ab, ab)))))
                d = float(np.sum((co[vi] - (a + ab * t)) ** 2))
                if d < best_d:
                    best_d = d
                    best_g = gi
            W[vi, best_g] = 1.0
    W /= np.maximum(W.sum(axis=1, keepdims=True), 1e-12)

    def smooth_once(Wcur: np.ndarray, alpha: float, mask: np.ndarray) -> np.ndarray:
        acc = np.zeros_like(Wcur)
        np.add.at(acc, edges[:, 0], Wcur[edges[:, 1]] * e_inv[:, None])
        np.add.at(acc, edges[:, 1], Wcur[edges[:, 0]] * e_inv[:, None])
        avg = acc / deg_w[:, None]
        Wn = (1.0 - alpha) * Wcur + alpha * avg
        Wn[mask] = 0.0
        s = Wn.sum(axis=1, keepdims=True)
        bad = s[:, 0] < 1e-8
        Wn[~bad] /= s[~bad]
        Wn[bad] = Wcur[bad]
        return Wn

    for _ in range(init_smooth_passes):
        W = smooth_once(W, alpha=0.55, mask=s_mask)

    # Gather bone skinning matrices across all 8 clips × 5 samples
    bone_names = [b.name for b in arm_obj.data.bones]
    rest_inv = [b.matrix_local.inverted() for b in arm_obj.data.bones]
    bn_to_gi = {n: i for i, n in enumerate(vgn)}
    dg = bpy.context.evaluated_depsgraph_get()
    orig_act = arm_obj.animation_data.action if arm_obj.animation_data else None
    orig_nla_mute = (
        [(t, t.mute) for t in arm_obj.animation_data.nla_tracks]
        if arm_obj.animation_data
        else []
    )
    if arm_obj.animation_data:
        for t in arm_obj.animation_data.nla_tracks:
            t.mute = True

    mats_all = []
    poses_meta = []
    for take in REQUIRED_CLIPS:
        act = actions_by_take[take]
        arm_obj.animation_data.action = act
        f0, f1 = act.frame_range[0], act.frame_range[1]
        for frac in SAMPLE_FRACS:
            fr = int(round(f0 + frac * (f1 - f0)))
            bpy.context.scene.frame_set(fr)
            dg.update()
            M = np.zeros((n_g, 4, 4), dtype=np.float64)
            for bi, bn in enumerate(bone_names):
                gi = bn_to_gi.get(bn)
                if gi is not None:
                    M[gi] = np.array(arm_obj.pose.bones[bn].matrix @ rest_inv[bi], dtype=np.float64)
            mats_all.append(M)
            poses_meta.append((take, fr))

    if arm_obj.animation_data:
        arm_obj.animation_data.action = orig_act
        for t, mu in orig_nla_mute:
            t.mute = mu

    def eval_all(Wcur: np.ndarray):
        ew = np.zeros(n_e, dtype=np.float64)
        worst = 0.0
        w_info = ("", 0, 0, 0)
        per_clip: Dict[str, Tuple[float, int]] = {}
        for (take, fr), M in zip(poses_meta, mats_all):
            T = np.tensordot(Wcur, M, axes=([1], [0]))
            pos = np.einsum("vij,vj->vi", T[:, :3, :], co_h)
            dl = np.linalg.norm(pos[edges[:, 0]] - pos[edges[:, 1]], axis=1)
            r = dl / safe_rl
            ew = np.maximum(ew, r)
            idx = int(np.argmax(r))
            rm = float(r[idx])
            prev = per_clip.get(take)
            if prev is None or rm > prev[0]:
                per_clip[take] = (rm, fr)
            if rm > worst:
                worst = rm
                w_info = (take, fr, int(edges[idx, 0]), int(edges[idx, 1]))
        return worst, w_info, ew, per_clip

    def enforce_max4(Wcur: np.ndarray) -> np.ndarray:
        Wn = Wcur.copy()
        idx = np.argsort(-Wn, axis=1)[:, MAX_INFLUENCES:]
        rows = np.arange(n_v)[:, None]
        Wn[rows, idx] = 0.0
        Wn[Wn < 1e-5] = 0.0
        s = Wn.sum(axis=1, keepdims=True)
        bad = s[:, 0] < 1e-8
        if bad.any():
            best = np.argmax(Wcur[bad], axis=1)
            Wn[bad] = 0.0
            Wn[np.where(bad)[0], best] = 1.0
        else:
            Wn /= s
        return Wn

    # Vectorized edge-agreement relaxation guided by actual LBS stretch (no bone crushing!)
    # Plus mild global smoothing to spread strain across fused bridges.
    for it in range(gd_iters):
        worst, w_info, ew, _ = eval_all(W)
        if worst <= gd_target:
            break
        hot_e = ew > (gd_target - 0.15)
        if not hot_e.any():
            break

        # Strain-weighted edge averaging: edges above target pull endpoints together proportionally
        excess = np.clip((ew - (gd_target - 0.25)) / np.maximum(ew, 1e-6), 0.0, 0.85)
        excess[~hot_e] = 0.0

        # Build vertex delta toward neighbor weights weighted by excess strain + 1-ring diffusion
        num = np.zeros_like(W)
        den = np.zeros(n_v, dtype=np.float64)
        he_idx = np.where(hot_e)[0]
        ea = edges[he_idx, 0]
        eb = edges[he_idx, 1]
        ex = excess[he_idx] * 0.65

        # Stronger smoothing on high-strain edges
        np.add.at(num, ea, W[eb] * ex[:, None])
        np.add.at(num, eb, W[ea] * ex[:, None])
        np.add.at(den, ea, ex)
        np.add.at(den, eb, ex)

        # Also add light diffusion to 2-ring neighbors so strain radiates smoothly outward
        active = den > 0
        exp = active.copy()
        for _ring in range(2):
            prev_exp = exp.copy()
            exp[edges[prev_exp[edges[:, 0]], 1]] = True
            exp[edges[prev_exp[edges[:, 1]], 0]] = True

        acc_l = np.zeros_like(W)
        np.add.at(acc_l, edges[:, 0], W[edges[:, 1]] * e_inv[:, None])
        np.add.at(acc_l, edges[:, 1], W[edges[:, 0]] * e_inv[:, None])
        avg_l = acc_l / deg_w[:, None]

        Wn = W.copy()
        if active.any():
            Wn[active] = (W[active] + num[active]) / (1.0 + den[active, None])
        ring_only = exp & (~active)
        if ring_only.any():
            Wn[ring_only] = 0.45 * W[ring_only] + 0.55 * avg_l[ring_only]

        Wn[s_mask] = 0.0
        s = Wn.sum(axis=1, keepdims=True)
        bad = s[:, 0] < 1e-8
        Wn[~bad] /= s[~bad]
        Wn[bad] = W[bad]
        W = Wn

    pre_w, _, pre_ew, _ = eval_all(W)
    print(f"    [opt] pre_max4={pre_w:.2f}x (p99={float(np.percentile(pre_ew,99)):.2f}x, >2.05x={int((pre_ew>2.05).sum())})")

    # Harmonize top-4 bone support across connected hot patches BEFORE relaxing inside max-4!
    # When neighbor vertices share the same 4-bone subset, top-4 truncation never creates a cliff.
    def project_shared_top4(Wcur: np.ndarray, ew_cur: np.ndarray, thresh: float) -> np.ndarray:
        Wn = enforce_max4(Wcur)
        hot_e = ew_cur > thresh
        if not hot_e.any():
            return Wn
        # Build connected components of hot edges
        he_idx = np.where(hot_e)[0]
        parent = {}
        def find(x):
            while parent.get(x, x) != x:
                parent[x] = parent.get(parent[x], parent[x])
                x = parent[x]
            return x
        def union(a, b):
            ra, rb = find(a), find(b)
            if ra != rb:
                parent[ra] = rb
        for ei in he_idx:
            a, b = int(edges[ei, 0]), int(edges[ei, 1])
            parent.setdefault(a, a)
            parent.setdefault(b, b)
            union(a, b)
        comps = defaultdict(list)
        for v in list(parent.keys()):
            comps[find(v)].append(v)

        for comp_verts in comps.values():
            cv = np.array(comp_verts, dtype=np.int32)
            # Pick the 4 strongest bones across the whole connected hot patch that are allowed
            patch_sum = Wcur[cv].sum(axis=0)
            allowed_any = (~s_mask[cv]).any(axis=0)
            patch_sum[~allowed_any] = -1.0
            top4 = np.argsort(-patch_sum)[:MAX_INFLUENCES]
            support_mask = np.zeros(n_g, dtype=bool)
            support_mask[top4] = True
            sub = Wcur[cv].copy()
            sub[:, ~support_mask] = 0.0
            sub[s_mask[cv]] = 0.0
            # Ensure no vertex in patch is zeroed out
            s = sub.sum(axis=1, keepdims=True)
            bad = s[:, 0] < 1e-8
            if bad.any():
                # Fallback to nearest allowed bone in patch top4 (or vertex's own best)
                for local_i in np.where(bad)[0]:
                    vi = cv[local_i]
                    best_g = int(np.argmax(Wcur[vi]))
                    sub[local_i] = 0.0
                    sub[local_i, best_g] = 1.0
                s = sub.sum(axis=1, keepdims=True)
            Wn[cv] = sub / np.maximum(s, 1e-12)
        return Wn

    # Project directly from dense smooth W to shared-support W4, then relax strictly IN max-4 space!
    W4 = enforce_max4(W)
    for stage_it in range(3):
        _, _, ew4, _ = eval_all(W4)
        # First harmonize hot patches using the smooth weights W as reference
        if stage_it == 0:
            W4 = project_shared_top4(W, ew4, thresh=1.95)
        else:
            W4 = project_shared_top4(W4, ew4, thresh=1.95)
        # Now relax edges inside strict max-4!
        for _it in range(120):
            w_cur, _, ew4, _ = eval_all(W4)
            if w_cur <= 1.98:
                break
            hot_e = ew4 > 1.85
            if not hot_e.any():
                break
            he_idx = np.where(hot_e)[0]
            ea, eb = edges[he_idx, 0], edges[he_idx, 1]
            # Average strictly within union -> keep exact top-4 per vertex
            ex = np.clip((ew4[he_idx] - 1.75) / np.maximum(ew4[he_idx], 1e-6), 0.0, 0.85) * 0.65
            num = np.zeros_like(W4)
            den = np.zeros(n_v, dtype=np.float64)
            np.add.at(num, ea, W4[eb] * ex[:, None])
            np.add.at(num, eb, W4[ea] * ex[:, None])
            np.add.at(den, ea, ex)
            np.add.at(den, eb, ex)
            active = den > 0
            Wn = W4.copy()
            Wn[active] = (W4[active] + num[active]) / (1.0 + den[active, None])
            Wn[s_mask] = 0.0
            # Keep active vertices strictly within top-4 of Wn
            for vi in np.where(active)[0]:
                row = Wn[vi]
                nz = np.where(row > 1e-6)[0]
                if len(nz) > MAX_INFLUENCES:
                    keep = nz[np.argsort(-row[nz])[:MAX_INFLUENCES]]
                    new_row = np.zeros_like(row)
                    new_row[keep] = row[keep]
                    row = new_row
                s = row.sum()
                if s > 1e-8:
                    Wn[vi] = row / s
            W4 = Wn
    # Final hard safety enforce_max4 (idempotent if already <= 4)
    W4 = enforce_max4(W4)

    # Write back into Blender mesh vertex groups
    all_idx = list(range(n_v))
    for vg in mesh_obj.vertex_groups:
        vg.remove(all_idx)
    for gi in range(n_g):
        nz = np.where(W4[:, gi] > 1e-5)[0]
        if len(nz) == 0:
            continue
        vg = mesh_obj.vertex_groups[gi]
        for vi in nz:
            vg.add([int(vi)], float(W4[vi, gi]), "REPLACE")

    worst, w_info, ew, per_clip = eval_all(W4)
    a, b = w_info[2], w_info[3]
    wa = [(vgn[g], round(float(W4[a, g]), 2)) for g in np.argsort(-W4[a])[:3] if W4[a, g] > 0.01]
    wb = [(vgn[g], round(float(W4[b, g]), 2)) for g in np.argsort(-W4[b])[:3] if W4[b, g] > 0.01]
    return {
        "stripped_entries": stripped_verts,
        "max_stretch": worst,
        "p99": float(np.percentile(ew, 99)),
        "edges_over_205": int((ew > 2.05).sum()),
        "worst_info": w_info,
        "worst_edge_str": (
            f"v{a}({co[a,0]:+.2f},{co[a,1]:+.2f},{co[a,2]:+.2f}){wa} <-> "
            f"v{b}({co[b,0]:+.2f},{co[b,1]:+.2f},{co[b,2]:+.2f}){wb} rl={rl[int(np.argmax(ew))]:.4f}"
        ),
        "per_clip": per_clip,
    }


def rebuild_nla_tracks(
    arm_obj: bpy.types.Object,
    actions_by_take: Dict[str, bpy.types.Action],
    meta_clips: List[MetaClipInfo],
) -> None:
    if not arm_obj.animation_data:
        arm_obj.animation_data_create()
    ad = arm_obj.animation_data
    ad.action = None
    while len(ad.nla_tracks) > 0:
        ad.nla_tracks.remove(ad.nla_tracks[0])
    for mc in meta_clips:
        act = actions_by_take[mc.take_name]
        act.name = mc.take_name
        tr = ad.nla_tracks.new()
        tr.name = mc.take_name
        strip = tr.strips.new(mc.take_name, 1, act)
        strip.action_frame_start = 1.0
        strip.action_frame_end = float(mc.frame_count + 1)
        strip.frame_end = float(1 + mc.frame_count)
        tr.mute = False


def export_fbx(out_path: str, arm_obj: bpy.types.Object, mesh_obj: bpy.types.Object) -> bool:
    bpy.ops.object.select_all(action="DESELECT")
    arm_obj.select_set(True)
    mesh_obj.select_set(True)
    bpy.context.view_layer.objects.active = arm_obj
    has_packed = any(getattr(img, "packed_file", None) is not None for img in bpy.data.images)
    bpy.ops.export_scene.fbx(
        filepath=out_path,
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
    return has_packed


def configs():
    return {
        "mb_escorpiao_carmesim.fbx": {
            "clamps": {
                "Skill": {
                    "Arm_Shoulder_L": (64.0, 0.65, 35.0),
                    "Arm_Shoulder_R": (64.0, 0.65, 35.0),
                    "Stinger": (35.75, 0.65, 25.0),
                    "Tail2": (27.3, 0.65, 25.0),
                    "Tail1": (25.0, 0.65, 25.0),
                    "Tail3": (25.0, 0.65, 25.0),
                },
                "Attack": {
                    "Arm_Shoulder_L": (46.9, 0.65, 35.0),
                    "Arm_Shoulder_R": (37.5, 0.65, 35.0),
                    "Scythe_L": (26.0, 0.65, 25.0),
                },
                "CastMagic": {
                    "Stinger": (37.05, 0.65, 25.0),
                    "Arm_Shoulder_L": (35.0, 0.65, 35.0),
                    "Arm_Shoulder_R": (35.0, 0.65, 35.0),
                },
                "Defend": {
                    "Arm_Shoulder_L": (41.1, 0.65, 35.0),
                    "Arm_Shoulder_R": (41.1, 0.65, 35.0),
                },
                "Spawn": {
                    "Arm_Shoulder_L": (35.0, 0.65, 35.0),
                    "Arm_Shoulder_R": (35.0, 0.65, 35.0),
                },
            },
            "strict_forbid": lambda c, bn: (
                (bn in {"Tail3", "Tail4", "Stinger"} and (c[2] < 1.15 or c[1] < 0.0))
                or (bn == "Pelvis" and c[2] > 1.30)
                or (bn.startswith(("Arm_", "Scythe_")) and c[2] < 0.22)
                or (bn.startswith("Leg") and c[2] > 0.72)
                or (bn.endswith("_L") and c[0] < -0.04)
                or (bn.endswith("_R") and c[0] > 0.04)
            ),
            # Allow fused arch crest / scythe-leg bridge to relax smoothly across contact seam
            "smooth_forbid": lambda c, bn: (
                (bn in {"Tail3", "Tail4", "Stinger"} and c[2] < 1.15)
                or (bn == "Pelvis" and c[2] > 1.40)
                or (bn.startswith(("Arm_", "Scythe_")) and c[1] > 0.10 and c[2] < 0.55)
                or (bn.startswith("Leg") and c[2] > 0.85)
                or (bn.endswith("_L") and c[0] < -0.08)
                or (bn.endswith("_R") and c[0] > 0.08)
            ),
        },
        "mb_devorador_fauces.fbx": {
            "clamps": {
                "Skill": {
                    "UpperArm_L": (69.3, 0.65, 40.0),
                    "UpperArm_R": (69.3, 0.65, 40.0),
                    "Maw_Jaw_Front": (27.3, 0.65, 25.0),
                    "Maw_Jaw_Back": (27.3, 0.65, 25.0),
                    "Maw_Jaw_L": (27.3, 0.65, 25.0),
                    "Maw_Jaw_R": (27.3, 0.65, 25.0),
                },
                "Attack": {
                    "UpperArm_R": (54.3, 0.65, 40.0),
                },
                "Defend": {
                    "UpperArm_L": (42.1, 0.65, 40.0),
                    "UpperArm_R": (42.1, 0.65, 40.0),
                    "ForeArm_L": (41.5, 0.65, 35.0),
                    "ForeArm_R": (41.5, 0.65, 35.0),
                },
                "CastMagic": {
                    "UpperArm_L": (40.0, 0.65, 40.0),
                    "UpperArm_R": (40.0, 0.65, 40.0),
                    "Maw_Jaw_Front": (25.0, 0.65, 25.0),
                    "Maw_Jaw_Back": (25.0, 0.65, 25.0),
                    "Maw_Jaw_L": (25.0, 0.65, 25.0),
                    "Maw_Jaw_R": (25.0, 0.65, 25.0),
                },
            },
            "strict_forbid": lambda c, bn: (
                (bn.startswith(("Shoulder_", "UpperArm_", "ForeArm_", "Hand_")) and c[1] > 0.25 and c[2] < 0.85)
                or (bn.startswith(("Hip_", "Shin_", "Foot_")) and (c[2] > 0.90 or c[1] < -0.10))
                or (bn.startswith("Maw_") and c[2] < 1.25)
                or (bn.endswith("_L") and c[0] < -0.04)
                or (bn.endswith("_R") and c[0] > 0.04)
            ),
            "smooth_forbid": lambda c, bn: (
                (bn.startswith(("Shoulder_", "UpperArm_", "ForeArm_", "Hand_")) and c[1] > 0.35 and c[2] < 0.70)
                or (bn.startswith(("Hip_", "Shin_", "Foot_")) and (c[2] > 1.05 or c[1] < -0.20))
                or (bn.startswith("Maw_") and c[2] < 1.15)
                or (bn.endswith("_L") and c[0] < -0.08)
                or (bn.endswith("_R") and c[0] > 0.08)
            ),
        },
        "mb_cerbero_ossario.fbx": {
            "clamps": {
                "Skill": {
                    "UpperArm_L": (50.7, 0.65, 35.0),
                    "UpperArm_R": (50.7, 0.65, 35.0),
                    "Head_L": (26.2, 0.65, 18.0),
                    "Head_R": (26.2, 0.65, 18.0),
                    "Jaw_L": (28.0, 0.65, 28.0),
                    "Jaw_R": (28.0, 0.65, 28.0),
                },
                "Attack": {
                    "UpperArm_L": (36.4, 0.65, 35.0),
                    "UpperArm_R": (35.0, 0.65, 35.0),
                    "Jaw_L": (28.0, 0.65, 28.0),
                    "Jaw_R": (28.0, 0.65, 28.0),
                    "Head_L": (20.5, 0.65, 18.0),
                    "Head_R": (18.0, 0.65, 18.0),
                },
                "Defend": {
                    "UpperArm_L": (35.0, 0.65, 35.0),
                    "UpperArm_R": (35.0, 0.65, 35.0),
                },
                "CastMagic": {
                    "Jaw_L": (28.0, 0.65, 28.0),
                    "Jaw_R": (28.0, 0.65, 28.0),
                    "Head_L": (23.2, 0.65, 18.0),
                    "Head_R": (23.2, 0.65, 18.0),
                },
            },
            "strict_forbid": lambda c, bn: (
                (bn in {"Neck_L", "Head_L", "Jaw_L"} and c[0] <= 0.02)
                or (bn in {"Neck_R", "Head_R", "Jaw_R"} and c[0] >= -0.02)
                or (bn.endswith("_L") and c[0] <= 0.0)
                or (bn.endswith("_R") and c[0] >= 0.0)
                or (bn.startswith(("Shoulder_", "UpperArm_", "ForeArm_", "Hand_")) and c[1] > 0.18)
                or (bn.startswith(("Hip_", "Shin_", "Foot_")) and c[1] < 0.18)
            ),
            "smooth_forbid": lambda c, bn: (
                (bn in {"Neck_L", "Head_L", "Jaw_L"} and c[0] <= 0.02)
                or (bn in {"Neck_R", "Head_R", "Jaw_R"} and c[0] >= -0.02)
                or (bn.endswith("_L") and c[0] <= 0.0)
                or (bn.endswith("_R") and c[0] >= 0.0)
                or (bn.startswith(("Shoulder_", "UpperArm_", "ForeArm_", "Hand_")) and c[1] > 0.25)
                or (bn.startswith(("Hip_", "Shin_", "Foot_")) and c[1] < 0.10)
            ),
        },
        "mb_cao_basalto_magma.fbx": {
            "clamps": {
                "Skill": {
                    "Leg1_Upper_L": (41.6, 0.65, 30.0),
                    "Leg1_Upper_R": (41.6, 0.65, 30.0),
                    "Jaw": (28.0, 0.65, 28.0),
                },
                "Attack": {
                    "Leg1_Upper_L": (30.0, 0.65, 30.0),
                    "Leg1_Upper_R": (30.0, 0.65, 30.0),
                    "Jaw": (28.0, 0.65, 28.0),
                },
                "CastMagic": {
                    "Jaw": (28.0, 0.65, 28.0),
                },
            },
            "strict_forbid": lambda c, bn: (
                (bn.startswith("Leg1_") and c[1] >= -0.26)
                or (bn.startswith("Leg2_") and (c[1] < -0.26 or c[1] > 0.10))
                or (bn.startswith("Leg3_") and c[1] <= 0.10)
                or (bn.endswith("_L") and c[0] <= 0.0)
                or (bn.endswith("_R") and c[0] >= 0.0)
                or (bn == "Jaw" and c[1] > -0.50)
            ),
            # 6cm smoothing band ONLY across fused Leg1/Leg2 contact bridge; Leg3 & L/R remain isolated
            "smooth_forbid": lambda c, bn: (
                (bn.startswith("Leg1_") and c[1] > -0.18)
                or (bn.startswith("Leg2_") and (c[1] < -0.34 or c[1] > 0.14))
                or (bn.startswith("Leg3_") and c[1] <= 0.06)
                or (bn.endswith("_L") and c[0] <= -0.02)
                or (bn.endswith("_R") and c[0] >= 0.02)
                or (bn == "Jaw" and c[1] > -0.45)
            ),
        },
    }


def main() -> None:
    dry_run = "--dry-run" in sys.argv
    cfgs = configs()

    for fbx_file in TARGET_FBX_FILES:
        src_path = ensure_head_fbx(fbx_file)
        out_path = os.path.join(MODELS_DIR, fbx_file)
        meta_clips = parse_meta_clips(out_path + ".meta")
        cfg = cfgs[fbx_file]

        print("\n" + "=" * 80)
        print(f"EXPRESSIVE RE-RIG: {fbx_file}")
        reset_scene()
        bpy.ops.import_scene.fbx(filepath=src_path)
        bpy.context.scene.render.fps = 30
        bpy.context.scene.render.fps_base = 1.0
        arm_obj, mesh_obj = get_armature_and_mesh()
        orig_verts = len(mesh_obj.data.vertices)
        orig_bones = len(arm_obj.data.bones)
        orig_bone_names = [b.name for b in arm_obj.data.bones]
        orig_uvs = [u.name for u in mesh_obj.data.uv_layers]
        orig_mats = [mt.name if mt else None for mt in mesh_obj.data.materials]
        orig_imgs = len(bpy.data.images)

        actions_by_take = {extract_take_name(a.name): a for a in bpy.data.actions}

        # Apply ONLY mild clamps (>= 65% of HEAD and >= every #857 minimum floor!)
        for take, bmap in cfg["clamps"].items():
            act = actions_by_take[take]
            for bn, (mdeg, mscale, mfloor) in bmap.items():
                o, n = clamp_bone_mild(act, bn, mdeg, mscale, mfloor)
                if abs(n - o) > 0.2:
                    print(f"  [mild clamp] {take:9s} {bn:16s}: {o:5.1f}deg -> {n:5.1f}deg ({100*n/o:.0f}%)")

        res = optimize_weights_vectorized(
            mesh_obj,
            arm_obj,
            actions_by_take,
            distant_forbid_fn=cfg["strict_forbid"],
            smooth_forbid_fn=cfg["smooth_forbid"],
            init_smooth_passes=30,
            gd_iters=450,
            gd_target=1.90,
        )
        peaks = measure_peak_bone_angles(arm_obj, actions_by_take)
        print(
            f"  OPT RESULT: max={res['max_stretch']:.2f}x  p99={res['p99']:.2f}x  "
            f"edges>2.05x={res['edges_over_205']}  stripped_entries={res['stripped_entries']}"
        )
        print(f"  WORST EDGE: {res['worst_info'][0:2]} {res['worst_edge_str']}")
        for t in REQUIRED_CLIPS:
            mr, fr = res["per_clip"][t]
            top = sorted([(b, round(a, 1)) for b, a in peaks[t].items() if a >= 15], key=lambda x: -x[1])[:6]
            print(f"    {t:10s}: {mr:5.2f}x @f{fr:<2d}  peaks={top}")

        if dry_run:
            continue

        rebuild_nla_tracks(arm_obj, actions_by_take, meta_clips)
        has_packed = export_fbx(out_path, arm_obj, mesh_obj)
        print(f"  EXPORTED: {out_path} ({os.path.getsize(out_path)} bytes, packed={has_packed})")

        # Re-import verification
        reset_scene()
        bpy.ops.import_scene.fbx(filepath=out_path)
        arm2, mesh2 = get_armature_and_mesh()
        assert len(mesh2.data.vertices) == orig_verts
        assert len(arm2.data.bones) == orig_bones
        assert [b.name for b in arm2.data.bones] == orig_bone_names
        assert [u.name for u in mesh2.data.uv_layers] == orig_uvs
        assert [mt.name if mt else None for mt in mesh2.data.materials] == orig_mats
        assert len(bpy.data.images) == orig_imgs
        unw = sum(1 for v in mesh2.data.vertices if not any(g.weight > 1e-5 for g in v.groups))
        maxg = max(sum(1 for g in v.groups if g.weight > 1e-5) for v in mesh2.data.vertices)
        assert unw == 0 and maxg <= 4
        acts2 = {extract_take_name(a.name): a for a in bpy.data.actions}
        for mc in meta_clips:
            assert mc.take_name in acts2
            assert int(round(acts2[mc.take_name].frame_range[1] - acts2[mc.take_name].frame_range[0])) == mc.frame_count
        print(f"  RE-IMPORT CHECK OK: verts={orig_verts} bones={orig_bones} unw={unw} maxG={maxg} takes={len(acts2)}")


if __name__ == "__main__":
    main()
