"""
PlanetExplorer — Feature F3 Surgical Mesh Repair & Special-Weight Hooks.

Provides reusable, UV-preserving, material-preserving bmesh surgical operators
and feathered skinning weight hooks used by `rig_core.py` and batch profiles:
  - `smoothstep`, `compute_feathered_alpha`
  - `cap_boundary_loops_with_uv`
  - `excise_region`
  - `excise_katana_scabbard`
  - `remove_dangling_needles`
  - `weld_fill_decimate`
  - `wrist_veil_gradient`
  - `lock_back_scabbard`
  - `apply_surgical_ops`
"""

from __future__ import annotations

import heapq
import math
from collections import deque
from typing import Any, Dict, Iterable, List, Optional, Sequence, Set, Tuple

import bmesh
import bpy
import mathutils
import numpy as np


# ---------------------------------------------------------------------------
# Shared Smoothstep & Geodesic Feathering Math Primitives
# ---------------------------------------------------------------------------


def smoothstep(edge0: float, edge1: float, x: np.ndarray | float) -> np.ndarray | float:
    """C1-continuous cubic smoothstep mapping [edge0, edge1] -> [0, 1]."""
    denom = edge1 - edge0
    if abs(denom) < 1e-8:
        if isinstance(x, np.ndarray):
            return (x >= edge1).astype(np.float64)
        return 1.0 if x >= edge1 else 0.0
    t = np.clip((x - edge0) / denom, 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def compute_feathered_alpha(
    core_mask: np.ndarray,
    adj: Sequence[Sequence[Tuple[int, float]]],
    feather_m: float = 0.045,
    block_outside_mask: Optional[np.ndarray] = None,
) -> np.ndarray:
    """
    Signed geodesic distance smoothstep alpha in [0, 1].

    - Disconnected islands wholly inside `core_mask` receive alpha = 1.0 everywhere.
    - Across any boundary edge (u in core, v not in core), alpha smoothly ramps
      from 0.0 at -0.5 * feather_m outside to 1.0 at +0.5 * feather_m inside.
    - Outward feathering never enters `block_outside_mask` (prevents bleeding
      across hard semantic barriers such as arms or rigid heads).
    """
    N = len(core_mask)
    core = np.asarray(core_mask, dtype=bool)
    if not np.any(core):
        return np.zeros(N, dtype=np.float64)

    feather_m = max(1e-4, float(feather_m))
    half_f = 0.5 * feather_m
    blocked = (
        np.asarray(block_outside_mask, dtype=bool)
        if block_outside_mask is not None
        else np.zeros(N, dtype=bool)
    )

    b_in: Set[int] = set()
    b_out: Set[int] = set()
    for vi in np.where(core)[0].tolist():
        for wj, _ in adj[vi]:
            if not core[wj]:
                b_in.add(vi)
                if not blocked[wj]:
                    b_out.add(wj)

    if not b_in and not b_out:
        return core.astype(np.float64)

    # Inward geodesic distance from boundary edges inside `core`
    d_in = np.full(N, np.inf, dtype=np.float64)
    heap: List[Tuple[float, int]] = []
    for vi in b_in:
        # Start boundary-adjacent interior vertices at half their shortest crossing edge
        min_cross = min(
            (l for wj, l in adj[vi] if not core[wj]),
            default=0.0,
        )
        d0 = min(0.5 * min_cross, 0.15 * half_f)
        if d0 < d_in[vi]:
            d_in[vi] = d0
            heap.append((d0, vi))
    heapq.heapify(heap)
    while heap:
        dv, vi = heapq.heappop(heap)
        if dv > d_in[vi] or dv > half_f:
            continue
        for wj, l in adj[vi]:
            if not core[wj]:
                continue
            nd = dv + l
            if nd < d_in[wj] and nd <= half_f:
                d_in[wj] = nd
                heapq.heappush(heap, (nd, wj))

    # Outward geodesic distance from boundary edges outside `core` (respecting `blocked`)
    d_out = np.full(N, np.inf, dtype=np.float64)
    heap = []
    for vi in b_out:
        min_cross = min(
            (l for wj, l in adj[vi] if core[wj]),
            default=0.0,
        )
        d0 = min(0.5 * min_cross, 0.15 * half_f)
        if d0 < d_out[vi]:
            d_out[vi] = d0
            heap.append((d0, vi))
    heapq.heapify(heap)
    while heap:
        dv, vi = heapq.heappop(heap)
        if dv > d_out[vi] or dv > half_f:
            continue
        for wj, l in adj[vi]:
            if core[wj] or blocked[wj]:
                continue
            nd = dv + l
            if nd < d_out[wj] and nd <= half_f:
                d_out[wj] = nd
                heapq.heappush(heap, (nd, wj))

    sd = np.where(core, d_in, -d_out)
    # Clamp infinities cleanly before smoothstep
    sd_clamped = np.where(np.isposinf(sd), half_f, np.where(np.isneginf(sd), -half_f, sd))
    alpha = smoothstep(-half_f, half_f, sd_clamped)
    # Guarantee blocked outside vertices remain strictly 0.0
    alpha[(~core) & blocked] = 0.0
    return alpha


# ---------------------------------------------------------------------------
# Mesh Geometry Helpers
# ---------------------------------------------------------------------------


def _eval_shape_predicate(pts: np.ndarray, shape: Dict[str, Any]) -> np.ndarray:
    """Evaluate a box, cylinder, or sphere predicate on (M, 3) points."""
    stype = str(shape.get("type", "box")).lower()
    M = len(pts)
    if M == 0:
        return np.zeros(0, dtype=bool)

    mask = np.ones(M, dtype=bool)
    if stype == "box":
        if "x" in shape and shape["x"] is not None:
            mask &= (pts[:, 0] >= float(shape["x"][0])) & (pts[:, 0] <= float(shape["x"][1]))
        if "y" in shape and shape["y"] is not None:
            mask &= (pts[:, 1] >= float(shape["y"][0])) & (pts[:, 1] <= float(shape["y"][1]))
        if "z" in shape and shape["z"] is not None:
            mask &= (pts[:, 2] >= float(shape["z"][0])) & (pts[:, 2] <= float(shape["z"][1]))
    elif stype == "sphere":
        c = np.asarray(shape["center"], dtype=np.float64)
        r = float(shape["radius"])
        mask &= np.sum((pts - c[None, :]) ** 2, axis=1) <= (r * r)
    elif stype == "cylinder":
        p0 = np.asarray(shape["p0"], dtype=np.float64)
        p1 = np.asarray(shape["p1"], dtype=np.float64)
        r = float(shape["radius"])
        ab = p1 - p0
        ab2 = float(np.dot(ab, ab)) + 1e-12
        t_raw = np.sum((pts - p0[None, :]) * ab[None, :], axis=1) / ab2
        t_min = float(shape.get("t_min", 0.0))
        t_max = float(shape.get("t_max", 1.0))
        t_clamped = np.clip(t_raw, t_min, t_max)
        closest = p0[None, :] + t_clamped[:, None] * ab[None, :]
        dist2 = np.sum((pts - closest) ** 2, axis=1)
        mask &= (t_raw >= t_min) & (t_raw <= t_max) & (dist2 <= r * r)
    else:
        raise ValueError(f"Unsupported excision shape type: {stype!r}")

    # Optional half-space filters on any shape type
    if "x_lt" in shape and shape["x_lt"] is not None:
        mask &= pts[:, 0] < float(shape["x_lt"])
    if "x_gt" in shape and shape["x_gt"] is not None:
        mask &= pts[:, 0] > float(shape["x_gt"])
    if "y_lt" in shape and shape["y_lt"] is not None:
        mask &= pts[:, 1] < float(shape["y_lt"])
    if "y_gt" in shape and shape["y_gt"] is not None:
        mask &= pts[:, 1] > float(shape["y_gt"])
    if "z_lt" in shape and shape["z_lt"] is not None:
        mask &= pts[:, 2] < float(shape["z_lt"])
    if "z_gt" in shape and shape["z_gt"] is not None:
        mask &= pts[:, 2] > float(shape["z_gt"])
    return mask


def _cleanup_wire_and_loose(bm: bmesh.types.BMesh) -> Tuple[int, int]:
    wire_edges = [e for e in bm.edges if len(e.link_faces) == 0]
    if wire_edges:
        bmesh.ops.delete(bm, geom=wire_edges, context="EDGES")
    loose_verts = [v for v in bm.verts if len(v.link_faces) == 0]
    if loose_verts:
        bmesh.ops.delete(bm, geom=loose_verts, context="VERTS")
    return len(wire_edges), len(loose_verts)


def _count_zero_uv_loops(bm: bmesh.types.BMesh, uv_layer: Any) -> int:
    if uv_layer is None:
        return 0
    zero = 0
    for f in bm.faces:
        for loop in f.loops:
            uv = loop[uv_layer].uv
            if abs(uv.x) < 1e-6 and abs(uv.y) < 1e-6:
                zero += 1
    return zero


def _trace_boundary_loops(bd_edges: Sequence[bmesh.types.BMEdge]) -> List[List[bmesh.types.BMVert]]:
    """
    Trace closed boundary loops from a set of boundary BMEdges.
    Handles pinch vertices (degree > 2) cleanly by extracting valid sub-cycles
    and NEVER commits edges to `used_edges` unless a closed cycle is found.
    """
    edge_set = {e for e in bd_edges if e.is_valid and e.is_boundary}
    if not edge_set:
        return []

    v_edges: Dict[bmesh.types.BMVert, List[bmesh.types.BMEdge]] = {}
    for e in edge_set:
        for v in e.verts:
            v_edges.setdefault(v, []).append(e)

    used_edges: Set[bmesh.types.BMEdge] = set()
    loops: List[List[bmesh.types.BMVert]] = []

    for start_e in list(edge_set):
        if start_e in used_edges:
            continue
        v_start = start_e.verts[0]
        v_cur = start_e.verts[1]
        loop_verts: List[bmesh.types.BMVert] = [v_start]
        trace_edges: List[bmesh.types.BMEdge] = [start_e]
        trace_edge_set: Set[bmesh.types.BMEdge] = {start_e}
        vert_pos: Dict[bmesh.types.BMVert, int] = {v_start: 0}

        found_cycle: Optional[Tuple[List[bmesh.types.BMVert], List[bmesh.types.BMEdge]]] = None
        max_steps = len(edge_set) + 2
        for _ in range(max_steps):
            if v_cur in vert_pos:
                idx = vert_pos[v_cur]
                if len(loop_verts) - idx >= 3:
                    found_cycle = (loop_verts[idx:], trace_edges[idx:])
                break

            vert_pos[v_cur] = len(loop_verts)
            loop_verts.append(v_cur)

            cands = [e for e in v_edges.get(v_cur, ()) if e not in used_edges and e not in trace_edge_set]
            if not cands:
                break

            # Prefer an edge that immediately closes a valid cycle (len >= 3)
            next_e = None
            best_close_len = 10**9
            for e in cands:
                vn = e.other_vert(v_cur)
                if vn in vert_pos:
                    cyc_len = len(loop_verts) - vert_pos[vn]
                    if cyc_len >= 3 and cyc_len < best_close_len:
                        best_close_len = cyc_len
                        next_e = e

            if next_e is None:
                # Prefer edges leading to unvisited verts; break ties by smallest exterior turn
                prev_dir = (v_cur.co - loop_verts[-2].co).normalized()
                best_score = -2.0
                for e in cands:
                    vn = e.other_vert(v_cur)
                    if vn in vert_pos:
                        continue
                    d = (vn.co - v_cur.co).normalized()
                    score = float(prev_dir.dot(d))
                    if score > best_score:
                        best_score = score
                        next_e = e
            if next_e is None:
                break

            trace_edges.append(next_e)
            trace_edge_set.add(next_e)
            v_cur = next_e.other_vert(v_cur)

        if found_cycle is not None:
            cyc_verts, cyc_edges = found_cycle
            loops.append(cyc_verts)
            used_edges.update(cyc_edges)

    return loops


def _orient_edge_for_cap(e: bmesh.types.BMEdge) -> Tuple[bmesh.types.BMVert, bmesh.types.BMVert]:
    """Return (v0, v1) oriented OPPOSITE to the single adjacent face's loop so the new cap face matches normals."""
    v0, v1 = e.verts[0], e.verts[1]
    if len(e.link_faces) == 1:
        f = e.link_faces[0]
        if f.is_valid:
            for loop in f.loops:
                if loop.edge == e:
                    # Existing face traverses loop.vert -> loop.link_loop_next.vert; reverse for cap!
                    return loop.link_loop_next.vert, loop.vert
    return v0, v1


def _bfs_boundary_bridge(
    v_src: bmesh.types.BMVert,
    targets: Set[bmesh.types.BMVert],
    forbidden_edges: Set[bmesh.types.BMEdge],
    max_hops: int = 8,
    max_len: float = 0.08,
) -> Optional[Tuple[bmesh.types.BMVert, List[bmesh.types.BMEdge]]]:
    """Shortest path along pre-existing boundary edges between open cut-chain endpoints."""
    heap: List[Tuple[float, int, int, bmesh.types.BMVert]] = [(0.0, 0, id(v_src), v_src)]
    best_dist: Dict[bmesh.types.BMVert, float] = {v_src: 0.0}
    parent: Dict[bmesh.types.BMVert, Tuple[bmesh.types.BMVert, bmesh.types.BMEdge]] = {}
    while heap:
        dist, hops, _, cur = heapq.heappop(heap)
        if dist > best_dist.get(cur, 1e9) + 1e-9:
            continue
        if cur != v_src and cur in targets:
            path: List[bmesh.types.BMEdge] = []
            node = cur
            while node in parent:
                prev_v, pe = parent[node]
                path.append(pe)
                node = prev_v
            path.reverse()
            return cur, path
        if hops >= max_hops:
            continue
        for e in cur.link_edges:
            if not e.is_valid or not e.is_boundary or e in forbidden_edges:
                continue
            nb = e.other_vert(cur)
            nd = dist + float(e.calc_length())
            if nd <= max_len and nd < best_dist.get(nb, 1e9):
                best_dist[nb] = nd
                parent[nb] = (cur, e)
                heapq.heappush(heap, (nd, hops + 1, id(nb), nb))
    return None


# ---------------------------------------------------------------------------
# Hook 1: UV-Preserving Boundary Loop Capper
# ---------------------------------------------------------------------------


def cap_boundary_loops_with_uv(
    bm: bmesh.types.BMesh,
    new_bd_edges: Iterable[bmesh.types.BMEdge],
    uv_layer: Any = None,
    max_sides: int = 0,
    prune_ears: bool = True,
) -> Dict[str, Any]:
    """
    Cap boundary edge loops cleanly with guaranteed UV interpolation & normals:
      1. Optionally prunes 1-tri boundary ears whose boundary edges lie strictly in the cut set.
      2. Runs `bmesh.ops.holes_fill(bm, edges=..., sides=max_sides)`.
      3. Runs a pinch-safe closed-loop tracer + centroid triangle fan for remaining closed loops.
      4. For open boundary chains touching pre-existing UV/mesh seams (common on decimated GLBs),
         closes short seam bridges via adjacent boundary edges and/or caps each connected open
         chain with a UV-interpolated centroid triangle fan so `remaining_new_bd == 0`.
      5. Interpolates valid UVs on every loop of every newly created cap face from the
         mean UV of adjacent non-cap loops (zero `(0, 0)` UV pins!).
      6. Triangulates newly created faces and recalculates consistent outward normals.
    """
    uv_layer = uv_layer if uv_layer is not None else bm.loops.layers.uv.active
    bd_set: Set[bmesh.types.BMEdge] = {e for e in new_bd_edges if e.is_valid and e.is_boundary}
    input_bd_count = len(bd_set)
    if not bd_set:
        return {
            "input_bd_edges": 0,
            "ears_pruned": 0,
            "holes_filled_faces": 0,
            "fallback_fan_faces": 0,
            "cap_centroid_verts": [],
            "remaining_new_bd": 0,
            "zero_uv_loops": _count_zero_uv_loops(bm, uv_layer),
        }

    # 1. Prune 1-tri boundary ears strictly formed by cut-set edges (do not chew into pre-existing seams)
    ears_pruned = 0
    if prune_ears:
        for _ in range(3):
            ear_faces = set()
            for e in list(bd_set):
                if not e.is_valid or not e.is_boundary:
                    continue
                for f in e.link_faces:
                    if len(f.verts) == 3:
                        f_bds = [fe for fe in f.edges if fe.is_boundary]
                        if len(f_bds) >= 2 and all(fe in bd_set for fe in f_bds):
                            ear_faces.add(f)
            if not ear_faces:
                break
            touching_edges = set()
            for f in ear_faces:
                for fe in f.edges:
                    touching_edges.add(fe)
            bmesh.ops.delete(bm, geom=list(ear_faces), context="FACES")
            ears_pruned += len(ear_faces)
            _cleanup_wire_and_loose(bm)
            for fe in touching_edges:
                if fe.is_valid and fe.is_boundary:
                    bd_set.add(fe)
            bd_set = {e for e in bd_set if e.is_valid and e.is_boundary}

    created_faces: Set[bmesh.types.BMFace] = set()
    cap_centroids: List[bmesh.types.BMVert] = []

    def _add_fan_tri(v0: bmesh.types.BMVert, v1: bmesh.types.BMVert, vc: bmesh.types.BMVert) -> bool:
        if v0 == v1 or v0 == vc or v1 == vc:
            return False
        try:
            f_new = bm.faces.new((v0, v1, vc))
            created_faces.add(f_new)
            return True
        except ValueError:
            try:
                f_new = bm.faces.new((v1, v0, vc))
                created_faces.add(f_new)
                return True
            except ValueError:
                return False

    # 2. Primary Blender holes_fill
    valid_bd = [e for e in bd_set if e.is_valid and e.is_boundary]
    holes_filled_count = 0
    if valid_bd:
        res = bmesh.ops.holes_fill(bm, edges=valid_bd, sides=int(max_sides))
        filled = [f for f in res.get("faces", []) if f.is_valid]
        created_faces.update(filled)
        holes_filled_count = len(filled)

    # 3A. Fallback pinch-safe closed-loop tracer + centroid triangle fan
    rem_bd = [e for e in bd_set if e.is_valid and e.is_boundary]
    fallback_faces_count = 0
    if rem_bd:
        loops = _trace_boundary_loops(rem_bd)
        for loop_verts in loops:
            if max_sides > 0 and len(loop_verts) > max_sides:
                continue
            center = mathutils.Vector((0.0, 0.0, 0.0))
            for v in loop_verts:
                center += v.co
            center /= float(len(loop_verts))
            vc = bm.verts.new(center)
            cap_centroids.append(vc)
            L = len(loop_verts)
            for i in range(L):
                if _add_fan_tri(loop_verts[i], loop_verts[(i + 1) % L], vc):
                    fallback_faces_count += 1

    # 3B. Pull in short adjacent pre-existing boundary seam bridges to close cut rings
    rem_bd = [e for e in bd_set if e.is_valid and e.is_boundary]
    if rem_bd:
        rem_set = set(rem_bd)
        v_deg: Dict[bmesh.types.BMVert, int] = {}
        for e in rem_set:
            for v in e.verts:
                v_deg[v] = v_deg.get(v, 0) + 1
        d1_verts = {v for v, d in v_deg.items() if d == 1}
        if len(d1_verts) >= 2:
            bridge_edges: Set[bmesh.types.BMEdge] = set()
            matched_d1: Set[bmesh.types.BMVert] = set()
            for vs in list(d1_verts):
                if vs in matched_d1:
                    continue
                targets = d1_verts - matched_d1 - {vs}
                if not targets:
                    break
                br = _bfs_boundary_bridge(vs, targets, rem_set, max_hops=8, max_len=0.06)
                if br is not None:
                    vt, path = br
                    matched_d1.add(vs)
                    matched_d1.add(vt)
                    bridge_edges.update(path)
            if bridge_edges:
                aug_edges = [e for e in (rem_set | bridge_edges) if e.is_valid and e.is_boundary]
                res2 = bmesh.ops.holes_fill(bm, edges=aug_edges, sides=int(max_sides))
                filled2 = [f for f in res2.get("faces", []) if f.is_valid]
                created_faces.update(filled2)
                holes_filled_count += len(filled2)

                still_aug = [e for e in aug_edges if e.is_valid and e.is_boundary]
                if still_aug:
                    for loop_verts in _trace_boundary_loops(still_aug):
                        if max_sides > 0 and len(loop_verts) > max_sides:
                            continue
                        center = mathutils.Vector((0.0, 0.0, 0.0))
                        for v in loop_verts:
                            center += v.co
                        center /= float(len(loop_verts))
                        vc = bm.verts.new(center)
                        cap_centroids.append(vc)
                        L = len(loop_verts)
                        for i in range(L):
                            if _add_fan_tri(loop_verts[i], loop_verts[(i + 1) % L], vc):
                                fallback_faces_count += 1

    # 3C. Open-chain connected-component centroid triangle fan for any remaining cut edges
    rem_bd = [e for e in bd_set if e.is_valid and e.is_boundary]
    if rem_bd and max_sides == 0:
        rem_set = set(rem_bd)
        v_to_re: Dict[bmesh.types.BMVert, List[bmesh.types.BMEdge]] = {}
        for e in rem_set:
            for v in e.verts:
                v_to_re.setdefault(v, []).append(e)

        visited_e: Set[bmesh.types.BMEdge] = set()
        for seed_e in list(rem_set):
            if seed_e in visited_e or not seed_e.is_valid or not seed_e.is_boundary:
                continue
            comp_edges: List[bmesh.types.BMEdge] = []
            comp_verts_set: Set[bmesh.types.BMVert] = set()
            q = deque([seed_e])
            visited_e.add(seed_e)
            while q:
                ce = q.popleft()
                comp_edges.append(ce)
                for cv in ce.verts:
                    comp_verts_set.add(cv)
                    for ne in v_to_re.get(cv, ()):
                        if ne not in visited_e and ne.is_valid and ne.is_boundary:
                            visited_e.add(ne)
                            q.append(ne)

            if len(comp_edges) >= 2 and len(comp_verts_set) >= 3:
                center = mathutils.Vector((0.0, 0.0, 0.0))
                for v in comp_verts_set:
                    center += v.co
                center /= float(len(comp_verts_set))
                vc = bm.verts.new(center)
                cap_centroids.append(vc)

                c_deg: Dict[bmesh.types.BMVert, int] = {}
                for ce in comp_edges:
                    if not ce.is_valid or not ce.is_boundary:
                        continue
                    v0, v1 = _orient_edge_for_cap(ce)
                    if _add_fan_tri(v0, v1, vc):
                        fallback_faces_count += 1
                    c_deg[v0] = c_deg.get(v0, 0) + 1
                    c_deg[v1] = c_deg.get(v1, 0) + 1

                # Bridge close open-chain endpoints (< 5 cm seam gap) to seal radial spokes
                end_vs = [v for v, d in c_deg.items() if d == 1]
                used_end: Set[bmesh.types.BMVert] = set()
                for i_a, va in enumerate(end_vs):
                    if va in used_end:
                        continue
                    best_vb = None
                    best_d = 0.05
                    for vb in end_vs[i_a + 1 :]:
                        if vb in used_end:
                            continue
                        dist_ab = float((va.co - vb.co).length)
                        if dist_ab < best_d:
                            # Avoid making an existing interior edge non-manifold
                            ex_e = bm.edges.get((va, vb))
                            if ex_e is None or ex_e.is_boundary:
                                best_d = dist_ab
                                best_vb = vb
                    if best_vb is not None:
                        if _add_fan_tri(va, best_vb, vc):
                            fallback_faces_count += 1
                            used_end.add(va)
                            used_end.add(best_vb)
            elif len(comp_edges) == 1:
                ce = comp_edges[0]
                if ce.is_valid and ce.is_boundary:
                    v0, v1 = _orient_edge_for_cap(ce)
                    # Try capping against an adjacent boundary neighbor within 5 cm
                    cand_v2 = None
                    best_d = 0.05
                    for anchor in (v0, v1):
                        for ne in anchor.link_edges:
                            if ne == ce or not ne.is_valid or not ne.is_boundary:
                                continue
                            vn = ne.other_vert(anchor)
                            if vn == v0 or vn == v1:
                                continue
                            d_len = float(ne.calc_length())
                            if d_len < best_d:
                                best_d = d_len
                                cand_v2 = vn
                    if cand_v2 is not None:
                        if _add_fan_tri(v0, v1, cand_v2):
                            fallback_faces_count += 1
                    else:
                        # Last resort: small inward bevel cap vertex so no cut edge stays open
                        mid = 0.5 * (v0.co + v1.co)
                        if len(ce.link_faces) == 1 and ce.link_faces[0].is_valid:
                            fc = ce.link_faces[0].calc_center_median()
                            nrm = ce.link_faces[0].normal
                            edge_len = max(0.002, float(ce.calc_length()))
                            inward = (mid - fc)
                            if inward.length > 1e-6:
                                inward.normalize()
                            else:
                                inward = nrm
                            vc = bm.verts.new(mid + inward * min(0.004, 0.25 * edge_len))
                        else:
                            vc = bm.verts.new(mid)
                        cap_centroids.append(vc)
                        if _add_fan_tri(v0, v1, vc):
                            fallback_faces_count += 1

    # 4. Material index, smooth shading & UV interpolation on all newly created cap faces
    if created_faces:
        # Compute non-cap UV average per vertex
        non_cap_uv: Dict[bmesh.types.BMVert, mathutils.Vector] = {}
        cap_verts: Set[bmesh.types.BMVert] = set()
        for f in created_faces:
            if f.is_valid:
                for v in f.verts:
                    cap_verts.add(v)

        if uv_layer is not None:
            for v in cap_verts:
                uv_sum = mathutils.Vector((0.0, 0.0))
                cnt = 0
                for f in v.link_faces:
                    if f in created_faces or not f.is_valid:
                        continue
                    for loop in f.loops:
                        if loop.vert == v:
                            uv = loop[uv_layer].uv
                            if abs(uv.x) > 1e-6 or abs(uv.y) > 1e-6:
                                uv_sum += uv
                                cnt += 1
                if cnt > 0:
                    non_cap_uv[v] = uv_sum / float(cnt)

            # Centroid vertices (or vertices touching only cap faces) inherit mean of neighbor UVs
            for v in cap_verts:
                if v in non_cap_uv:
                    continue
                uv_sum = mathutils.Vector((0.0, 0.0))
                cnt = 0
                for e in v.link_edges:
                    vn = e.other_vert(v)
                    if vn in non_cap_uv:
                        uv_sum += non_cap_uv[vn]
                        cnt += 1
                non_cap_uv[v] = (uv_sum / float(cnt)) if cnt > 0 else mathutils.Vector((0.5, 0.5))

        for f in list(created_faces):
            if not f.is_valid:
                continue
            f.smooth = True
            # Inherit material index from an adjacent non-cap face
            mat_idx = 0
            found_mat = False
            for e in f.edges:
                for nf in e.link_faces:
                    if nf not in created_faces and nf.is_valid:
                        mat_idx = nf.material_index
                        found_mat = True
                        break
                if found_mat:
                    break
            f.material_index = mat_idx
            if uv_layer is not None:
                for loop in f.loops:
                    loop[uv_layer].uv = non_cap_uv.get(loop.vert, mathutils.Vector((0.5, 0.5))).copy()

        # 5. Triangulate cap n-gons & recalc outward normals
        ngons = [f for f in created_faces if f.is_valid and len(f.verts) > 3]
        if ngons:
            tri_res = bmesh.ops.triangulate(bm, faces=ngons)
            for tf in tri_res.get("faces", []):
                if tf.is_valid:
                    tf.smooth = True
                    created_faces.add(tf)
                    if uv_layer is not None:
                        for loop in tf.loops:
                            uv = loop[uv_layer].uv
                            if abs(uv.x) < 1e-6 and abs(uv.y) < 1e-6:
                                loop[uv_layer].uv = non_cap_uv.get(
                                    loop.vert, mathutils.Vector((0.5, 0.5))
                                ).copy()

        bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))

    rem_after = sum(1 for e in bd_set if e.is_valid and e.is_boundary)
    return {
        "input_bd_edges": input_bd_count,
        "ears_pruned": ears_pruned,
        "holes_filled_faces": holes_filled_count,
        "fallback_fan_faces": fallback_faces_count,
        "cap_centroid_verts": [v for v in cap_centroids if v.is_valid],
        "remaining_new_bd": rem_after,
        "zero_uv_loops": _count_zero_uv_loops(bm, uv_layer),
    }


# ---------------------------------------------------------------------------
# Hook 2: Generalized Surgical Region Excision
# ---------------------------------------------------------------------------


def _remove_small_islands_bm(
    bm: bmesh.types.BMesh,
    max_island_verts: int,
    protect_boxes: Optional[Sequence[Dict[str, Any]]] = None,
) -> Tuple[int, int]:
    """Delete disconnected mesh islands with < max_island_verts (outside protect_boxes)."""
    if max_island_verts <= 0 or len(bm.verts) == 0:
        return 0, 0
    bm.verts.ensure_lookup_table()
    visited: Set[int] = set()
    islands: List[List[bmesh.types.BMVert]] = []
    for v in bm.verts:
        if v.index in visited:
            continue
        comp: List[bmesh.types.BMVert] = []
        q = deque([v])
        visited.add(v.index)
        while q:
            cur = q.popleft()
            comp.append(cur)
            for e in cur.link_edges:
                nb = e.other_vert(cur)
                if nb.index not in visited:
                    visited.add(nb.index)
                    q.append(nb)
        islands.append(comp)

    if len(islands) <= 1:
        return 0, 0

    largest_len = max(len(c) for c in islands)
    del_verts: List[bmesh.types.BMVert] = []
    removed_islands = 0
    for comp in islands:
        if len(comp) == largest_len or len(comp) >= max_island_verts:
            continue
        if protect_boxes:
            centroid = np.mean([[v.co.x, v.co.y, v.co.z] for v in comp], axis=0, keepdims=True)
            if any(bool(_eval_shape_predicate(centroid, box)[0]) for box in protect_boxes):
                continue
        del_verts.extend(comp)
        removed_islands += 1

    if del_verts:
        bmesh.ops.delete(bm, geom=del_verts, context="VERTS")
        _cleanup_wire_and_loose(bm)
    return removed_islands, len(del_verts)


def excise_region(
    mesh_obj: bpy.types.Object,
    shapes: Sequence[Dict[str, Any]],
    exclude: Optional[Sequence[Dict[str, Any]]] = None,
    cap_holes: bool = True,
    smooth_cap_iters: int = 1,
    remove_detached_lt: int = 0,
    protect_boxes: Optional[Sequence[Dict[str, Any]]] = None,
) -> Dict[str, Any]:
    """
    Delete all faces whose centroid matches any shape in `shapes` (excluding `exclude`),
    optionally prune detached floating fragments, and cap opened boundary loops with UVs.
    """
    bm = bmesh.new()
    bm.from_mesh(mesh_obj.data)
    bm.faces.ensure_lookup_table()
    bm.edges.ensure_lookup_table()
    bm.verts.ensure_lookup_table()
    uv_layer = bm.loops.layers.uv.active

    verts_before = len(bm.verts)
    faces_before = len(bm.faces)
    old_bd_edges = {e for e in bm.edges if e.is_boundary}

    centroids = np.array([tuple(f.calc_center_median()) for f in bm.faces], dtype=np.float64)
    if len(centroids) == 0:
        bm.free()
        return {"op": "excise_region", "faces_deleted": 0, "verts_before": 0, "verts_after": 0}

    sel = np.zeros(len(bm.faces), dtype=bool)
    for sh in shapes:
        sel |= _eval_shape_predicate(centroids, sh)
    if exclude:
        excl = np.zeros(len(bm.faces), dtype=bool)
        for ex in exclude:
            excl |= _eval_shape_predicate(centroids, ex)
        sel &= ~excl

    del_faces = [bm.faces[i] for i in np.where(sel)[0].tolist()]
    if del_faces:
        bmesh.ops.delete(bm, geom=del_faces, context="FACES")
        _cleanup_wire_and_loose(bm)

    detached_islands, detached_verts = (0, 0)
    if remove_detached_lt > 0:
        bm.verts.index_update()
        detached_islands, detached_verts = _remove_small_islands_bm(
            bm, max_island_verts=remove_detached_lt, protect_boxes=protect_boxes
        )

    new_bd_edges = [e for e in bm.edges if e.is_valid and e.is_boundary and e not in old_bd_edges]
    cap_info: Dict[str, Any] = {
        "input_bd_edges": len(new_bd_edges),
        "remaining_new_bd": len(new_bd_edges),
        "zero_uv_loops": _count_zero_uv_loops(bm, uv_layer),
    }
    if cap_holes and new_bd_edges:
        cap_info = cap_boundary_loops_with_uv(bm, new_bd_edges, uv_layer=uv_layer, max_sides=0)
        cap_centroids = cap_info.pop("cap_centroid_verts", [])
        if smooth_cap_iters > 0 and cap_centroids:
            for _ in range(int(smooth_cap_iters)):
                valid_c = [v for v in cap_centroids if v.is_valid]
                if valid_c:
                    bmesh.ops.smooth_vert(bm, verts=valid_c, factor=0.45, use_axis_x=True, use_axis_y=True, use_axis_z=True)
    else:
        cap_info.pop("cap_centroid_verts", None)

    bm.to_mesh(mesh_obj.data)
    bm.free()
    mesh_obj.data.update()

    return {
        "op": "excise_region",
        "faces_deleted": len(del_faces),
        "detached_islands_removed": detached_islands,
        "detached_verts_removed": detached_verts,
        "verts_before": verts_before,
        "faces_before": faces_before,
        "verts_after": len(mesh_obj.data.vertices),
        "faces_after": len(mesh_obj.data.polygons),
        "cap": cap_info,
    }


# ---------------------------------------------------------------------------
# Hook 3: Diagonal Katana + Scabbard Excision (Class 11 Ronin Cristal)
# ---------------------------------------------------------------------------


def excise_katana_scabbard(
    mesh_obj: bpy.types.Object,
    p0: Optional[Sequence[float]] = None,
    p1: Optional[Sequence[float]] = None,
    front_radius: float = 0.11,
    back_radius: float = 0.11,
    front_y_cut: float = -0.16,
    back_y_cut: float = 0.17,
    auto_fit: bool = True,
    cap_holes: bool = True,
    detached_island_max_verts: int = 400,
    extra_shapes: Optional[Sequence[Dict[str, Any]]] = None,
    exclude: Optional[Sequence[Dict[str, Any]]] = None,
) -> Dict[str, Any]:
    """
    Auto-fits the diagonal katana+scabbard axis protruding in front of and behind
    the waist (Class 11 Ronin Cristal), cleanly excises front hilt/blade and rear
    scabbard protrusions, prunes detached weapon fragments, and caps openings with UVs.
    """
    me = mesh_obj.data
    n = len(me.vertices)
    co = np.empty(n * 3, dtype=np.float64)
    me.vertices.foreach_get("co", co)
    V = co.reshape((n, 3))
    y_span_before = float(V[:, 1].max() - V[:, 1].min()) if n > 0 else 0.0

    p0_arr = np.asarray(p0, dtype=np.float64) if p0 is not None else None
    p1_arr = np.asarray(p1, dtype=np.float64) if p1 is not None else None

    if auto_fit and (p0_arr is None or p1_arr is None):
        if p0_arr is None:
            f_zband = (V[:, 2] >= 0.85) & (V[:, 2] <= 1.45)
            if np.any(f_zband):
                yf = V[f_zband, 1]
                y_min_f = float(yf.min())
                y_p015 = float(np.percentile(yf, 1.5))
                y_f_seed = min(-0.22, max(y_p015, y_min_f + 0.14))
                f_mask = f_zband & (V[:, 1] <= y_f_seed)
                if np.sum(f_mask) < 12:
                    f_mask = f_zband & (V[:, 1] <= min(-0.20, y_min_f + 0.18))
            else:
                f_mask = np.zeros(len(V), dtype=bool)
            if np.sum(f_mask) < 12:
                f_mask = (V[:, 1] < -0.20) & (V[:, 2] > 0.75) & (V[:, 2] < 1.50)
            p0_arr = (
                np.median(V[f_mask], axis=0)
                if np.sum(f_mask) >= 5
                else np.array([0.090, -0.306, 1.132], dtype=np.float64)
            )
        if p1_arr is None:
            # Detect rear scabbard strictly from the extreme posterior protrusion beyond torso/armor depth
            b_zband = (V[:, 2] >= 0.45) & (V[:, 2] <= 1.15)
            if np.any(b_zband):
                yb = V[b_zband, 1]
                y_max_b = float(yb.max())
                y_p988 = float(np.percentile(yb, 98.8))
                y_b_seed = max(0.30, min(y_p988, y_max_b - 0.12))
                b_mask = b_zband & (V[:, 1] >= y_b_seed)
                if np.sum(b_mask) < 12:
                    b_mask = b_zband & (V[:, 1] >= max(0.27, y_max_b - 0.16))
            else:
                b_mask = np.zeros(len(V), dtype=bool)
            p1_arr = (
                np.median(V[b_mask], axis=0)
                if np.sum(b_mask) >= 5
                else np.array([0.305, 0.404, 0.750], dtype=np.float64)
            )

    axis = p1_arr - p0_arr
    # Extend cylinder beyond both fitted cluster medians so pommel & scabbard tip are enclosed
    p0_ext = p0_arr - 0.55 * axis
    p1_ext = p1_arr + 0.55 * axis

    shapes: List[Dict[str, Any]] = [
        {
            "type": "cylinder",
            "p0": p0_ext.tolist(),
            "p1": p1_ext.tolist(),
            "radius": float(front_radius),
            "y_lt": float(front_y_cut),
        },
        {
            "type": "cylinder",
            "p0": p0_ext.tolist(),
            "p1": p1_ext.tolist(),
            "radius": float(back_radius),
            "y_gt": float(back_y_cut),
        },
    ]
    if extra_shapes:
        shapes.extend(extra_shapes)

    res = excise_region(
        mesh_obj,
        shapes=shapes,
        exclude=exclude,
        cap_holes=cap_holes,
        smooth_cap_iters=1,
        remove_detached_lt=int(detached_island_max_verts),
    )

    n_after = len(mesh_obj.data.vertices)
    co2 = np.empty(n_after * 3, dtype=np.float64)
    mesh_obj.data.vertices.foreach_get("co", co2)
    V2 = co2.reshape((n_after, 3))
    y_span_after = float(V2[:, 1].max() - V2[:, 1].min()) if n_after > 0 else 0.0

    res["op"] = "excise_katana_scabbard"
    res["fitted_p0"] = [round(float(x), 4) for x in p0_arr]
    res["fitted_p1"] = [round(float(x), 4) for x in p1_arr]
    res["y_span_before_m"] = round(y_span_before, 4)
    res["y_span_after_m"] = round(y_span_after, 4)
    return res


# ---------------------------------------------------------------------------
# Hook 4: Dangling Needles, Thin Protrusions & Sliver Cleanup (Class 00+)
# ---------------------------------------------------------------------------


def remove_dangling_needles(
    mesh_obj: bpy.types.Object,
    regions: Optional[Sequence[Dict[str, Any]]] = None,
    min_island_verts: int = 18,
    max_aspect: float = 14.0,
    min_spike_edge: float = 0.025,
    max_bridge_verts: int = 16,
    min_protrusion_len: float = 0.08,
    protect_boxes: Optional[Sequence[Dict[str, Any]]] = None,
    cap_holes: bool = True,
) -> Dict[str, Any]:
    """
    Two-stage cleanup for dangling ribbons/needles (e.g. Class 00 back ribbon),
    floating micro-islands, and high-aspect boundary needle slivers.
    """
    bm = bmesh.new()
    bm.from_mesh(mesh_obj.data)
    bm.verts.ensure_lookup_table()
    bm.edges.ensure_lookup_table()
    bm.faces.ensure_lookup_table()
    uv_layer = bm.loops.layers.uv.active

    verts_before = len(bm.verts)
    faces_before = len(bm.faces)
    old_bd_edges = {e for e in bm.edges if e.is_boundary}

    protrusions_removed = 0
    protrusion_faces_deleted = 0
    protrusion_details: List[Dict[str, Any]] = []

    # Stage A: Region-targeted dangling thin-bridge protrusions
    if regions:
        bm.verts.index_update()
        V_all = np.array([tuple(v.co) for v in bm.verts], dtype=np.float64)
        del_faces_set: Set[bmesh.types.BMFace] = set()

        def _collect_thin_protrusions(reg_shape_cur: Dict[str, Any], r_max_bridge: int, r_min_len: float, r_min_verts: int):
            in_reg_mask = _eval_shape_predicate(V_all, reg_shape_cur)
            in_reg_indices = set(np.where(in_reg_mask)[0].tolist())
            if not in_reg_indices:
                return [], False

            found = []
            had_wide_bridge = False
            visited: Set[int] = set()
            for vi in list(in_reg_indices):
                if vi in visited:
                    continue
                comp: List[bmesh.types.BMVert] = []
                q = deque([bm.verts[vi]])
                visited.add(vi)
                while q:
                    cur = q.popleft()
                    comp.append(cur)
                    for e in cur.link_edges:
                        nb = e.other_vert(cur)
                        if nb.index in in_reg_indices and nb.index not in visited:
                            visited.add(nb.index)
                            q.append(nb)

                if len(comp) < r_min_verts:
                    continue
                comp_set = set(comp)
                bridge_verts = {
                    v for v in comp if any(e.other_vert(v) not in comp_set for e in v.link_edges)
                }
                pts = np.array([tuple(v.co) for v in comp], dtype=np.float64)
                bbox_diag = float(np.linalg.norm(pts.max(axis=0) - pts.min(axis=0)))

                if len(bridge_verts) <= r_max_bridge and bbox_diag >= r_min_len:
                    interior_verts = comp_set - bridge_verts
                    comp_faces: Set[bmesh.types.BMFace] = set()
                    for v in comp:
                        for f in v.link_faces:
                            # Delete faces wholly inside comp, or touching any non-bridge interior vertex
                            if all(fv in comp_set for fv in f.verts) or any(
                                fv in interior_verts for fv in f.verts
                            ):
                                comp_faces.add(f)
                    if comp_faces:
                        found.append((comp_faces, {
                            "verts": len(comp),
                            "bridge_verts": len(bridge_verts),
                            "bbox_diag_m": round(bbox_diag, 4),
                            "faces": len(comp_faces),
                        }))
                elif len(bridge_verts) > r_max_bridge and bbox_diag >= r_min_len:
                    had_wide_bridge = True
            return found, had_wide_bridge

        for reg in regions:
            reg_shape = dict(reg)
            reg_shape.setdefault("type", "box")
            r_max_bridge = int(reg.get("max_bridge_verts", max_bridge_verts))
            r_min_len = float(reg.get("min_protrusion_len", min_protrusion_len))
            r_min_verts = int(reg.get("min_comp_verts", 4))

            found, had_wide_bridge = _collect_thin_protrusions(reg_shape, r_max_bridge, r_min_len, r_min_verts)
            # If the box grazed the torso back wall by a few cm, step posterior y_min slightly outward
            if not found and had_wide_bridge and str(reg_shape.get("type", "box")).lower() == "box":
                y_rng = reg_shape.get("y")
                if y_rng is not None and len(y_rng) == 2 and float(y_rng[0]) > 0.0:
                    y0_orig, y1_orig = float(y_rng[0]), float(y_rng[1])
                    for dy_step in (0.022, 0.042, 0.062):
                        y0_try = y0_orig + dy_step
                        if y0_try >= y1_orig - max(0.05, r_min_len * 0.5):
                            break
                        reg_try = dict(reg_shape)
                        reg_try["y"] = [y0_try, y1_orig]
                        found, _ = _collect_thin_protrusions(reg_try, r_max_bridge, r_min_len, r_min_verts)
                        if found:
                            break

            for comp_faces, det in found:
                del_faces_set.update(comp_faces)
                protrusions_removed += 1
                protrusion_details.append(det)

        if del_faces_set:
            protrusion_faces_deleted = len(del_faces_set)
            bmesh.ops.delete(bm, geom=list(del_faces_set), context="FACES")
            _cleanup_wire_and_loose(bm)

    # Cap Stage A openings before Stage B micro-island cleanup
    new_bd_edges = [e for e in bm.edges if e.is_valid and e.is_boundary and e not in old_bd_edges]
    cap_info: Dict[str, Any] = {
        "input_bd_edges": len(new_bd_edges),
        "remaining_new_bd": len(new_bd_edges),
        "zero_uv_loops": _count_zero_uv_loops(bm, uv_layer),
    }
    if cap_holes and new_bd_edges:
        cap_info = cap_boundary_loops_with_uv(bm, new_bd_edges, uv_layer=uv_layer, max_sides=0)
        cap_info.pop("cap_centroid_verts", None)

    # Stage B1: Remove tiny disconnected micro-islands
    bm.verts.index_update()
    micro_islands_removed, micro_island_verts = _remove_small_islands_bm(
        bm, max_island_verts=int(min_island_verts), protect_boxes=protect_boxes
    )

    # Stage B2: Remove extreme high-aspect boundary needle slivers
    sliver_faces: List[bmesh.types.BMFace] = []
    for f in bm.faces:
        if len(f.verts) != 3:
            continue
        if not any(e.is_boundary for e in f.edges):
            continue
        elens = [e.calc_length() for e in f.edges]
        l_max = max(elens)
        if l_max <= min_spike_edge:
            continue
        area = f.calc_area()
        alt = (2.0 * area) / max(l_max, 1e-8)
        aspect = l_max / max(alt, 1e-8)
        if aspect > max_aspect:
            if protect_boxes:
                c = np.array([tuple(f.calc_center_median())], dtype=np.float64)
                if any(bool(_eval_shape_predicate(c, box)[0]) for box in protect_boxes):
                    continue
            sliver_faces.append(f)

    if sliver_faces:
        bmesh.ops.delete(bm, geom=sliver_faces, context="FACES")
        _cleanup_wire_and_loose(bm)

    bm.to_mesh(mesh_obj.data)
    bm.free()
    mesh_obj.data.update()

    return {
        "op": "remove_dangling_needles",
        "verts_before": verts_before,
        "faces_before": faces_before,
        "verts_after": len(mesh_obj.data.vertices),
        "faces_after": len(mesh_obj.data.polygons),
        "protrusions_removed": protrusions_removed,
        "protrusion_faces_deleted": protrusion_faces_deleted,
        "protrusion_details": protrusion_details,
        "micro_islands_removed": micro_islands_removed,
        "micro_island_verts_removed": micro_island_verts,
        "sliver_faces_removed": len(sliver_faces),
        "cap": cap_info,
    }


# ---------------------------------------------------------------------------
# Hook 5: Non-Manifold Weld + Fin Clean + Pinhole Fill + Safe Decimate
# ---------------------------------------------------------------------------


def weld_fill_decimate(
    mesh_obj: bpy.types.Object,
    weld_dist: float = 0.0028,
    clean_fins: bool = True,
    fin_iters: int = 4,
    fill_holes_sides: int = 16,
    target_tris: Optional[int] = None,
    preserve_head_mask: bool = True,
    head_z_min: float = 1.46,
) -> Dict[str, Any]:
    """
    Repairs heavily non-manifold / pinhole-ridden meshes (e.g. Class 18 Espectro
    Fase 21,377 non-manifold edges -> <100, 8,524 boundary edges -> 0, 62K -> ~38K
    tris with 0 zero-UV loops):
      1. Weld doubles within `weld_dist`.
      2. Dissolve degenerate edges (< 1e-5 m).
      3. Iteratively remove dangling non-manifold fin/interior baffle faces.
      4. Fill boundary pinholes up to `fill_holes_sides` with adjacent-loop UV interpolation.
      5. Triangulate & recalculate consistent smooth normals.
      6. Optionally decimate (`COLLAPSE`) with head density protection if `target_tris` is set.
    """
    bm = bmesh.new()
    bm.from_mesh(mesh_obj.data)
    uv_layer = bm.loops.layers.uv.active

    before_stats = {
        "verts": len(bm.verts),
        "tris": len(bm.faces),
        "non_manifold_edges": sum(1 for e in bm.edges if not e.is_manifold),
        "boundary_edges": sum(1 for e in bm.edges if e.is_boundary),
    }

    if weld_dist > 0.0:
        bmesh.ops.remove_doubles(bm, verts=list(bm.verts), dist=float(weld_dist))
    bmesh.ops.dissolve_degenerate(bm, dist=1e-5, edges=list(bm.edges))
    _cleanup_wire_and_loose(bm)

    fins_removed = 0
    if clean_fins:
        for _ in range(int(fin_iters)):
            fin_faces = []
            for f in bm.faces:
                ecs = [len(e.link_faces) for e in f.edges]
                if ecs and max(ecs) > 2 and (min(ecs) == 1 or min(ecs) > 2):
                    fin_faces.append(f)
            if not fin_faces:
                break
            bmesh.ops.delete(bm, geom=fin_faces, context="FACES")
            fins_removed += len(fin_faces)
            _cleanup_wire_and_loose(bm)

    cap_info: Dict[str, Any] = {"holes_filled_faces": 0, "fallback_fan_faces": 0, "remaining_new_bd": 0}
    if fill_holes_sides is not None and int(fill_holes_sides) >= 0:
        bd_edges = [e for e in bm.edges if e.is_boundary]
        if bd_edges:
            cap_info = cap_boundary_loops_with_uv(
                bm,
                bd_edges,
                uv_layer=uv_layer,
                max_sides=int(fill_holes_sides),
                prune_ears=False,
            )
            cap_info.pop("cap_centroid_verts", None)

    ngons = [f for f in bm.faces if len(f.verts) > 3]
    if ngons:
        bmesh.ops.triangulate(bm, faces=ngons)
    bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
    for f in bm.faces:
        f.smooth = True

    bm.to_mesh(mesh_obj.data)
    bm.free()
    mesh_obj.data.update()

    decimated = False
    if target_tris is not None and len(mesh_obj.data.polygons) > int(target_tris):
        poly_count = len(mesh_obj.data.polygons)
        ratio = max(0.05, min(1.0, float(target_tris) / float(poly_count)))
        vg_name = None
        if preserve_head_mask:
            vg_name = "_WeldDecimateWeight"
            old_vg = mesh_obj.vertex_groups.get(vg_name)
            if old_vg:
                mesh_obj.vertex_groups.remove(old_vg)
            vg = mesh_obj.vertex_groups.new(name=vg_name)
            n = len(mesh_obj.data.vertices)
            co = np.empty(n * 3, dtype=np.float64)
            mesh_obj.data.vertices.foreach_get("co", co)
            co = co.reshape((n, 3))
            head_m = (co[:, 2] >= float(head_z_min)) & (np.abs(co[:, 0]) < 0.20) & (co[:, 1] < 0.16)
            body_idx = np.where(~head_m)[0].tolist()
            head_idx = np.where(head_m)[0].tolist()
            if body_idx:
                vg.add(body_idx, 1.0, "REPLACE")
            if head_idx:
                vg.add(head_idx, 0.55, "REPLACE")

        bpy.ops.object.select_all(action="DESELECT")
        mesh_obj.select_set(True)
        bpy.context.view_layer.objects.active = mesh_obj
        mod = mesh_obj.modifiers.new(name="WeldFillDecimate", type="DECIMATE")
        mod.decimate_type = "COLLAPSE"
        mod.ratio = ratio
        mod.use_collapse_triangulate = True
        if vg_name:
            mod.vertex_group = vg_name
            mod.vertex_group_factor = 0.25
        bpy.ops.object.modifier_apply(modifier=mod.name)
        if vg_name:
            vg_rm = mesh_obj.vertex_groups.get(vg_name)
            if vg_rm:
                mesh_obj.vertex_groups.remove(vg_rm)
        decimated = True

    # Measure final topology & zero-UV loops
    bm_chk = bmesh.new()
    bm_chk.from_mesh(mesh_obj.data)
    uv_chk = bm_chk.loops.layers.uv.active
    after_stats = {
        "verts": len(bm_chk.verts),
        "tris": len(bm_chk.faces),
        "non_manifold_edges": sum(1 for e in bm_chk.edges if not e.is_manifold),
        "boundary_edges": sum(1 for e in bm_chk.edges if e.is_boundary),
        "zero_uv_loops": _count_zero_uv_loops(bm_chk, uv_chk),
        "total_loops": sum(len(f.loops) for f in bm_chk.faces),
    }
    bm_chk.free()

    return {
        "op": "weld_fill_decimate",
        "before": before_stats,
        "after": after_stats,
        "fins_removed": fins_removed,
        "decimated": decimated,
        "cap": cap_info,
    }


# ---------------------------------------------------------------------------
# Hook 6: Geodesic Wrist-to-Waist Veil Gradient (Class 17 Tecela Neon)
# ---------------------------------------------------------------------------


def _multi_source_dijkstra_masked(
    seeds: Sequence[int],
    mask: np.ndarray,
    adj: Sequence[Sequence[Tuple[int, float]]],
    max_dist: float = 2.0,
) -> np.ndarray:
    N = len(mask)
    dist = np.full(N, np.inf, dtype=np.float64)
    heap: List[Tuple[float, int]] = []
    for vi in seeds:
        dist[vi] = 0.0
        heap.append((0.0, int(vi)))
    heapq.heapify(heap)
    while heap:
        dv, vi = heapq.heappop(heap)
        if dv > dist[vi] or dv > max_dist:
            continue
        for wj, l in adj[vi]:
            if not mask[wj]:
                continue
            nd = dv + l
            if nd < dist[wj] and nd <= max_dist:
                dist[wj] = nd
                heapq.heappush(heap, (nd, wj))
    return dist


def wrist_veil_gradient(
    V: np.ndarray,
    adj: Sequence[Sequence[Tuple[int, float]]],
    arm: bpy.types.Object,
    W: np.ndarray,
    bidx: Dict[str, int],
    params: Dict[str, Any],
) -> Dict[str, Any]:
    """
    Applies a smooth harmonic dual-source geodesic gradient across bridged waist-to-wrist
    silk veils (Class 17 Tecela Neon), seamlessly interpolating from Hips/Spine at
    the waist to ForeArm/Hand at the wrist cuff (with safe masked division and iterative
    Laplacian scalar smoothing across UV/mesh seams) and zeroing leg bleed inside the veil.
    """
    N, B = W.shape
    if isinstance(params, bool):
        params = {}

    arm_clearance = float(params.get("arm_clearance", 0.045))
    waist_x_min = float(params.get("waist_x_min", 0.17))
    cuff_x_max = float(params.get("cuff_x_max", 0.62))
    z_min = float(params.get("z_min", 0.42))
    y_min = float(params.get("y_min", -0.22))
    y_max = float(params.get("y_max", 0.24))
    feather_m = max(0.035, float(params.get("feather_m", 0.045)))
    power = float(params.get("power", 1.0))
    cuff_seed_radius = float(params.get("cuff_seed_radius", 0.125))
    scalar_smooth_iters = int(params.get("scalar_smooth_iters", 40))

    hips = np.array(arm.matrix_world @ arm.data.bones["mixamorig:Hips"].head_local, dtype=np.float64)
    leg_cols = [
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
    hip_col = bidx.get("mixamorig:Hips")
    sp0_col = bidx.get("mixamorig:Spine")

    telemetry: Dict[str, Any] = {"op": "wrist_veil_gradient"}
    combined_veil_mask = np.zeros(N, dtype=bool)
    combined_veil_alpha = np.zeros(N, dtype=np.float64)

    for s, sign in (("Left", 1.0), ("Right", -1.0)):
        sh = np.array(arm.matrix_world @ arm.data.bones[f"mixamorig:{s}Arm"].head_local, dtype=np.float64)
        el = np.array(arm.matrix_world @ arm.data.bones[f"mixamorig:{s}ForeArm"].head_local, dtype=np.float64)
        wr = np.array(arm.matrix_world @ arm.data.bones[f"mixamorig:{s}Hand"].head_local, dtype=np.float64)
        sx = sign * V[:, 0]
        sh_sx = sign * sh[0]
        wr_sx = sign * wr[0]

        t_sw = np.clip((sx - sh_sx) / max(0.05, wr_sx - sh_sx), 0.0, 1.0)
        z_line = sh[2] + t_sw * (wr[2] - sh[2])

        veil_mask = (
            (sx >= waist_x_min)
            & (sx <= max(cuff_x_max, wr_sx + 0.14))
            & (V[:, 2] >= z_min)
            & (V[:, 2] < z_line - arm_clearance)
            & (V[:, 1] >= y_min)
            & (V[:, 1] <= y_max)
        )
        v_count = int(np.sum(veil_mask))
        if v_count < 10:
            telemetry[f"{s}_verts"] = v_count
            telemetry[f"{s}_seam_fallback"] = 0
            continue

        combined_veil_mask |= veil_mask

        # Expand traversal mask by 2 rings so waist & upper-cuff anchors connect reliably across seams
        trav_mask = veil_mask.copy()
        for _ in range(2):
            cur_idx = np.where(trav_mask)[0].tolist()
            for vi in cur_idx:
                for wj, _ in adj[vi]:
                    trav_mask[wj] = True

        # Waist + lower-hem anchor seeds (t = 0) and wrist/distal-forearm cuff seeds (t = 1)
        waist_seeds = np.where(
            veil_mask & ((sx <= waist_x_min + 0.055) | (V[:, 2] <= z_min + 0.14))
        )[0].tolist()
        d_wr = np.linalg.norm(V - wr[None, :], axis=1)
        # Distance to distal forearm->wrist segment so cuff boundary matches upper arm seamlessly
        fa_ab = wr - el
        fa_ab2 = float(np.dot(fa_ab, fa_ab)) + 1e-10
        fa_u = np.clip(np.sum((V - el[None, :]) * fa_ab[None, :], axis=1) / fa_ab2, 0.35, 1.0)
        d_fa_distal = np.linalg.norm(V - (el[None, :] + fa_u[:, None] * fa_ab[None, :]), axis=1)
        cuff_seeds = np.where(
            veil_mask & ((d_wr <= cuff_seed_radius) | ((d_fa_distal <= 0.095) & (V[:, 2] >= wr[2] - 0.08)))
        )[0].tolist()
        if len(cuff_seeds) < 8:
            veil_idx = np.where(veil_mask)[0]
            cuff_seeds = veil_idx[np.argsort(d_wr[veil_idx])[: min(24, len(veil_idx))]].tolist()
        if len(waist_seeds) < 8:
            veil_idx = np.where(veil_mask)[0]
            waist_seeds = veil_idx[np.argsort(sx[veil_idx])[: min(24, len(veil_idx))]].tolist()

        d_waist = _multi_source_dijkstra_masked(waist_seeds, trav_mask, adj, max_dist=1.8)
        d_cuff = _multi_source_dijkstra_masked(cuff_seeds, trav_mask, adj, max_dist=1.8)

        # Safe masked division (zero inf/inf RuntimeWarning) + 2D (X, Z) parametric fallback
        s_x = np.clip((sx - waist_x_min) / max(0.08, wr_sx - waist_x_min), 0.0, 1.0)
        z_low_att = smoothstep(z_min + 0.04, max(z_min + 0.24, float(wr[2]) - 0.10), V[:, 2])
        y_back_att = 1.0 - smoothstep(y_max - 0.06, y_max, V[:, 1])
        s_param = np.clip(s_x * z_low_att * y_back_att, 0.0, 1.0)

        both_fin = np.isfinite(d_waist) & np.isfinite(d_cuff)
        seam_fallback_cnt = int(np.sum(veil_mask & (~both_fin)))
        s_val = s_param.copy()
        safe_num = np.where(both_fin, d_waist, 0.0)
        safe_den = np.where(both_fin, np.maximum(d_waist + d_cuff, 1e-6), 1.0)
        np.divide(safe_num, safe_den, out=s_val, where=both_fin)

        # Blend geodesic coordinate with Z/Y-attenuated spatial coordinate so lower skirt/hem smoothly hits 0
        s_geo_att = s_val * z_low_att * y_back_att
        s_blend = np.where(both_fin, 0.60 * s_geo_att + 0.40 * s_param, s_param)
        t_val = np.power(np.clip(s_blend, 0.0, 1.0), power)

        # Iterative harmonic Laplacian scalar smoothing across veil edges (minimizes mid-veil & boundary stretch!)
        waist_pin = np.zeros(N, dtype=bool)
        cuff_pin = np.zeros(N, dtype=bool)
        if waist_seeds:
            waist_pin[waist_seeds] = True
        if cuff_seeds:
            cuff_pin[cuff_seeds] = True
        # Zero out lower-hem / rear-edge pins so no forearm lever-arm pull occurs at knee height
        low_hem_pin = veil_mask & ((V[:, 2] <= z_min + 0.08) | (V[:, 1] >= y_max - 0.02))
        waist_pin |= low_hem_pin
        cuff_pin &= ~waist_pin
        t_val[waist_pin] = 0.0
        t_val[cuff_pin] = np.maximum(t_val[cuff_pin], 0.90)
        smooth_vs = np.where(veil_mask & (~waist_pin) & (~cuff_pin))[0].tolist()
        for _ in range(max(0, scalar_smooth_iters)):
            t_next = t_val.copy()
            for vi in smooth_vs:
                w_acc = 0.0
                v_acc = 0.0
                for wj, el_len in adj[vi]:
                    if not trav_mask[wj]:
                        continue
                    inv_l = 1.0 / max(el_len, 0.002)
                    w_acc += inv_l
                    v_acc += inv_l * t_val[wj]
                if w_acc > 1e-8:
                    t_next[vi] = 0.25 * t_val[vi] + 0.75 * (v_acc / w_acc)
            t_val = t_next

        alpha = compute_feathered_alpha(veil_mask, adj, feather_m=feather_m)
        combined_veil_alpha = np.maximum(combined_veil_alpha, alpha)
        fa_col = bidx.get(f"mixamorig:{s}ForeArm")
        ha_col = bidx.get(f"mixamorig:{s}Hand")

        active = np.where(alpha > 1e-4)[0]
        for vi in active.tolist():
            a = float(alpha[vi])
            tv = float(t_val[vi])
            z_frac = float(smoothstep(hips[2] - 0.05, hips[2] + 0.22, V[vi, 2]))
            hand_share = float(smoothstep(0.45, 0.95, tv)) * 0.45

            tgt = np.zeros(B, dtype=np.float64)
            if hip_col is not None:
                tgt[hip_col] += (1.0 - tv) * (1.0 - 0.45 * z_frac)
            if sp0_col is not None:
                tgt[sp0_col] += (1.0 - tv) * (0.45 * z_frac)
            if fa_col is not None:
                tgt[fa_col] += tv * (1.0 - hand_share)
            if ha_col is not None:
                tgt[ha_col] += tv * hand_share

            tsum = float(np.sum(tgt))
            if tsum <= 1e-8:
                continue
            tgt /= tsum

            row = (1.0 - a) * W[vi] + a * tgt
            if (veil_mask[vi] or a >= 0.50) and leg_cols:
                row[leg_cols] = 0.0
            rsum = float(np.sum(row))
            if rsum > 1e-8:
                W[vi] = row / rsum

        telemetry[f"{s}_verts"] = v_count
        telemetry[f"{s}_seam_fallback"] = seam_fallback_cnt

    telemetry["_veil_mask"] = combined_veil_mask
    telemetry["_veil_alpha"] = combined_veil_alpha
    return telemetry


# ---------------------------------------------------------------------------
# Hook 7: Lower-Back Crossed Scabbard Isolation (Class 18 Espectro Fase)
# ---------------------------------------------------------------------------


def lock_back_scabbard(
    V: np.ndarray,
    adj: Sequence[Sequence[Tuple[int, float]]],
    arm: bpy.types.Object,
    W: np.ndarray,
    bidx: Dict[str, int],
    params: Dict[str, Any],
) -> Dict[str, Any]:
    """
    Isolates crossed lower-back scabbards (Class 18 Espectro Fase) 100% to
    Hips/Spine/Spine1 with strictly 0.0% arm, hand, shoulder, or leg bleed in the
    scabbard core, and a smooth feathered blend across the body attachment zone
    (NEVER slicing through sculpted arms!).
    """
    N, B = W.shape
    if isinstance(params, bool):
        params = {}

    y_min = float(params.get("y_min", 0.075))
    z_min = float(params.get("z_min", 0.74))
    z_max = float(params.get("z_max", 1.26))
    x_max = float(params.get("x_max", 0.50))
    feather_m = max(0.035, float(params.get("feather_m", 0.045)))

    arm_exclude = params.get("_arm_exclude_mask")
    if arm_exclude is None:
        arm_exclude = params.get("_arm_core_union")
    if arm_exclude is None:
        arm_exclude = np.zeros(N, dtype=bool)
    else:
        arm_exclude = np.asarray(arm_exclude, dtype=bool)

    scab_mask = (
        (V[:, 1] > y_min)
        & (V[:, 2] >= z_min)
        & (V[:, 2] <= z_max)
        & (np.abs(V[:, 0]) <= x_max)
        & (~arm_exclude)
    )
    # Outboard of the torso (|X| > shoulder_x + 0.02), require vertices to sit genuinely behind the arm sleeves
    l_sh = arm.data.bones.get("mixamorig:LeftArm")
    sh_abs_x = abs(float((arm.matrix_world @ l_sh.head_local).x)) if l_sh else 0.18
    outboard_y_min = float(params.get("outboard_y_min", max(y_min + 0.035, 0.11)))
    scab_mask &= (np.abs(V[:, 0]) <= sh_abs_x + 0.02) | (V[:, 1] > outboard_y_min)
    core_cnt = int(np.sum(scab_mask))
    if core_cnt == 0:
        return {
            "op": "lock_back_scabbard",
            "core_verts": 0,
            "feather_verts": 0,
            "_scab_mask": scab_mask,
            "_alpha_scab": np.zeros(N, dtype=np.float64),
        }

    alpha = compute_feathered_alpha(
        scab_mask,
        adj,
        feather_m=feather_m,
        block_outside_mask=arm_exclude,
    )

    hips_z = float((arm.matrix_world @ arm.data.bones["mixamorig:Hips"].head_local).z)
    hip_col = bidx.get("mixamorig:Hips")
    sp0_col = bidx.get("mixamorig:Spine")
    sp1_col = bidx.get("mixamorig:Spine1")

    forbidden_cols = [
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

    active = np.where(alpha > 0.01)[0]
    for vi in active.tolist():
        a = float(alpha[vi])
        z = float(V[vi, 2])
        w_sp1 = float(smoothstep(hips_z + 0.10, hips_z + 0.30, z))
        w_sp0 = float(smoothstep(hips_z - 0.06, hips_z + 0.14, z)) * (1.0 - 0.60 * w_sp1)
        w_hip = max(0.0, 1.0 - float(smoothstep(hips_z - 0.02, hips_z + 0.20, z)))
        s_tot = w_hip + w_sp0 + w_sp1
        if s_tot <= 1e-8:
            w_sp0 = 1.0
            s_tot = 1.0

        tgt = np.zeros(B, dtype=np.float64)
        if hip_col is not None:
            tgt[hip_col] = w_hip / s_tot
        if sp0_col is not None:
            tgt[sp0_col] = w_sp0 / s_tot
        if sp1_col is not None:
            tgt[sp1_col] = w_sp1 / s_tot

        row = (1.0 - a) * W[vi] + a * tgt
        # Strictly zero arm/shoulder/leg weights ONLY in scabbard core (alpha >= 0.90)
        # so body/shoulder attachment edges feather smoothly without a 1.0 weight cliff!
        if a >= 0.85 and forbidden_cols:
            row[forbidden_cols] = 0.0
        rsum = float(np.sum(row))
        if rsum > 1e-8:
            W[vi] = row / rsum
        else:
            W[vi] = tgt

    return {
        "op": "lock_back_scabbard",
        "core_verts": core_cnt,
        "feather_verts": int(len(active)),
        "_scab_mask": scab_mask,
        "_alpha_scab": alpha,
    }


# ---------------------------------------------------------------------------
# Dispatcher for Profile `surgical_ops`
# ---------------------------------------------------------------------------


_OP_DISPATCH = {
    "excise_region": excise_region,
    "excise_katana_scabbard": excise_katana_scabbard,
    "remove_dangling_needles": remove_dangling_needles,
    "remove_back_needles": remove_dangling_needles,
    "weld_fill_decimate": weld_fill_decimate,
}


def apply_surgical_ops(
    mesh_obj: bpy.types.Object,
    ops_list: Optional[Sequence[Any]],
    stage: str = "post_decimate",
) -> List[Dict[str, Any]]:
    """Run all surgical mesh ops in `ops_list` matching `stage`."""
    if not ops_list:
        return []
    results: List[Dict[str, Any]] = []
    for entry in ops_list:
        if isinstance(entry, str):
            op_name = entry
            op_stage = "post_decimate"
            kwargs: Dict[str, Any] = {}
        elif isinstance(entry, dict):
            op_name = str(entry.get("op") or entry.get("name") or "")
            op_stage = str(entry.get("stage", "post_decimate"))
            kwargs = {k: v for k, v in entry.items() if k not in ("op", "name", "stage")}
        else:
            raise TypeError(f"Unsupported surgical op spec: {entry!r}")

        if op_stage != stage and op_stage != "any":
            continue
        fn = _OP_DISPATCH.get(op_name)
        if fn is None:
            raise ValueError(f"Unknown surgical op '{op_name}'. Available: {sorted(_OP_DISPATCH)}")
        print(f"  [SURGICAL OP:{stage}] {op_name}({kwargs})")
        res = fn(mesh_obj, **kwargs)
        results.append(res)
    return results


__all__ = [
    "smoothstep",
    "compute_feathered_alpha",
    "cap_boundary_loops_with_uv",
    "excise_region",
    "excise_katana_scabbard",
    "remove_dangling_needles",
    "weld_fill_decimate",
    "wrist_veil_gradient",
    "lock_back_scabbard",
    "apply_surgical_ops",
]
