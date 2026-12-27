#!/usr/bin/env python3
"""
Watertight AAA 3D surface reconstruction, UV/PBR re-bake, skin weight transfer,
animation-preserving FBX re-export, and native Unity 6.7 URP/Lit material wiring
for the 10 legacy shredded Khar-Dun monsters (9e9e60d8 decimation bug).

Run via:
  blender --background --python Game/BlenderSource/Scripts/repair_shredded_khardun_monsters_aaa.py -- --only monster_garca_mecanica
  blender --background --python Game/BlenderSource/Scripts/repair_shredded_khardun_monsters_aaa.py
"""

import argparse
import hashlib
import json
import math
import os
import re
import shutil
import sys
import time

import bmesh
import bpy
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from PIL import Image
from scipy.ndimage import distance_transform_edt
from scipy.spatial import cKDTree

REPO_ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", ".."))
ASSETS_DIR = os.path.join(REPO_ROOT, "Game", "Assets")
MODELS_DIR = os.path.join(ASSETS_DIR, "Resources", "Models", "KharDun")
TEXTURES_DIR = os.path.join(ASSETS_DIR, "Resources", "Textures", "KharDun")
MATERIALS_DIR = os.path.join(ASSETS_DIR, "Resources", "Materials", "KharDun")
BACKUP_DIR = "/tmp/khardun_monster_orig_backup"

URP_LIT_SHADER_GUID = "933532a4fcc9baf4fa0491de14d08ed7"
URP_ASSET_VERSION_GUID = "d0353a89b1f911e48b9e16bdc9f2e058"
RE_GUID = re.compile(r"^guid:\s*([0-9a-f]{32})\s*$", re.MULTILINE)

ALL_SHREDDED_MONSTERS = [
    "monster_garca_mecanica",
    "monster_cavaleiro_espectral",
    "monster_dragao_tres_cabecas",
    "monster_dragaozinho_cristal",
    "monster_escorpiao_cristal",
    "monster_golem_cogumelo",
    "monster_juggernaut_blindado",
    "monster_planta_carnivora",
    "monster_sapo_automato",
    "monster_vespa_mecanica",
]

# Per-monster tuning overrides (v4: sharper voxels & tighter radii with dense interior triangle sampling)
MONSTER_CFG = {
    "monster_garca_mecanica": dict(target_tris=22000, min_voxel=0.0028, voxel_mul=1.25, rad_mul=2.30, rad_min=1.70, rad_max=4.00, snap_w=0.60, adaptivity=0.025, threshold=0.23),
    "monster_dragao_tres_cabecas": dict(target_tris=26000, min_voxel=0.0040, voxel_mul=1.20, rad_mul=2.20, rad_min=1.65, rad_max=3.80, snap_w=0.65, adaptivity=0.03, threshold=0.23),
    "monster_dragaozinho_cristal": dict(target_tris=24000, min_voxel=0.0026, voxel_mul=1.12, rad_mul=2.15, rad_min=1.65, rad_max=3.60, snap_w=0.72, adaptivity=0.02, threshold=0.22),
    "monster_juggernaut_blindado": dict(target_tris=24000, min_voxel=0.0032, voxel_mul=1.08, rad_mul=2.05, rad_min=1.50, rad_max=3.40, snap_w=0.72, adaptivity=0.02, threshold=0.25),
    "monster_vespa_mecanica": dict(target_tris=22000, min_voxel=0.0026, voxel_mul=1.12, rad_mul=2.15, rad_min=1.60, rad_max=3.60, snap_w=0.70, adaptivity=0.02, threshold=0.23),
    "monster_planta_carnivora": dict(target_tris=22000, min_voxel=0.0028, voxel_mul=1.20, rad_mul=2.20, rad_min=1.65, rad_max=3.80, snap_w=0.65, adaptivity=0.025, threshold=0.23),
}
DEFAULT_CFG = dict(target_tris=22000, min_voxel=0.0028, voxel_mul=1.18, rad_mul=2.15, rad_min=1.60, rad_max=3.80, snap_w=0.68, adaptivity=0.025, threshold=0.24)


def parse_args():
    argv = sys.argv
    if "--" in argv:
        argv = argv[argv.index("--") + 1:]
    else:
        argv = []
    p = argparse.ArgumentParser()
    p.add_argument("--only", nargs="*", default=None, help="Specific monster stems to repair")
    return p.parse_args(argv)


def backup_original(name: str):
    os.makedirs(BACKUP_DIR, exist_ok=True)
    fbx_src = os.path.join(MODELS_DIR, f"{name}.fbx")
    fbx_bak = os.path.join(BACKUP_DIR, f"{name}.fbx")
    if not os.path.exists(fbx_bak):
        shutil.copy2(fbx_src, fbx_bak)
    for suf in ("_albedo.png", "_normal.png", "_metallic_smoothness.png"):
        ts = os.path.join(TEXTURES_DIR, f"{name}{suf}")
        tb = os.path.join(BACKUP_DIR, f"{name}{suf}")
        if os.path.exists(ts) and not os.path.exists(tb):
            shutil.copy2(ts, tb)
    return fbx_bak


def compute_tri_tangent_frame(p0, p1, p2, uv0, uv1, uv2):
    e1 = p1 - p0
    e2 = p2 - p0
    du1 = uv1[0] - uv0[0]
    dv1 = uv1[1] - uv0[1]
    du2 = uv2[0] - uv0[0]
    dv2 = uv2[1] - uv0[1]
    n = np.cross(e1, e2)
    nl = np.linalg.norm(n)
    if nl > 1e-10:
        n = n / nl
    else:
        n = np.array([0.0, 0.0, 1.0], dtype=np.float32)

    det = du1 * dv2 - du2 * dv1
    if abs(det) > 1e-10:
        inv = 1.0 / det
        t = (e1 * dv2 - e2 * dv1) * inv
        b = (e2 * du1 - e1 * du2) * inv
        # Gram-Schmidt orthogonalize T against N
        t = t - n * np.dot(n, t)
        tl = np.linalg.norm(t)
        if tl > 1e-8:
            t = t / tl
        else:
            ref = np.array([1.0, 0.0, 0.0], dtype=np.float32) if abs(n[0]) < 0.9 else np.array([0.0, 1.0, 0.0], dtype=np.float32)
            t = np.cross(ref, n)
            t /= max(np.linalg.norm(t), 1e-8)
        b_ortho = np.cross(n, t)
        if np.dot(b_ortho, b) < 0.0:
            b_ortho = -b_ortho
        b = b_ortho
    else:
        ref = np.array([1.0, 0.0, 0.0], dtype=np.float32) if abs(n[0]) < 0.9 else np.array([0.0, 1.0, 0.0], dtype=np.float32)
        t = np.cross(ref, n)
        t /= max(np.linalg.norm(t), 1e-8)
        b = np.cross(n, t)
    return t.astype(np.float32), b.astype(np.float32), n.astype(np.float32)


def extract_original_data(mesh_obj):
    me = mesh_obj.data
    me.calc_loop_triangles()
    n_verts = len(me.vertices)

    P = np.empty(n_verts * 3, dtype=np.float32)
    me.vertices.foreach_get("co", P)
    P = P.reshape((-1, 3))

    N_orig = np.empty(n_verts * 3, dtype=np.float32)
    me.vertices.foreach_get("normal", N_orig)
    N_orig = N_orig.reshape((-1, 3))

    group_names = [vg.name for vg in mesh_obj.vertex_groups]
    weights = [None] * n_verts
    for vi, v in enumerate(me.vertices):
        if v.groups:
            weights[vi] = [(g.group, float(g.weight)) for g in v.groups if g.weight > 1e-5]
        else:
            weights[vi] = []

    uv_layer = me.uv_layers.active
    uv_data = uv_layer.data if uv_layer else None

    valid_tris = []
    tri_verts_list = []
    tri_uvs_list = []
    tri_T_list = []
    tri_B_list = []
    tri_N_list = []

    for lt in me.loop_triangles:
        v0, v1, v2 = int(lt.vertices[0]), int(lt.vertices[1]), int(lt.vertices[2])
        p0, p1, p2 = P[v0], P[v1], P[v2]
        if float(np.linalg.norm(np.cross(p1 - p0, p2 - p0))) <= 1e-10:
            continue
        if uv_data:
            l0, l1, l2 = lt.loops[0], lt.loops[1], lt.loops[2]
            uv0 = np.array(uv_data[l0].uv, dtype=np.float32)
            uv1 = np.array(uv_data[l1].uv, dtype=np.float32)
            uv2 = np.array(uv_data[l2].uv, dtype=np.float32)
        else:
            uv0 = uv1 = uv2 = np.zeros(2, dtype=np.float32)
        t_v, b_v, n_v = compute_tri_tangent_frame(p0, p1, p2, uv0, uv1, uv2)
        valid_tris.append((v0, v1, v2))
        tri_verts_list.append((p0, p1, p2))
        tri_uvs_list.append((uv0, uv1, uv2))
        tri_T_list.append(t_v)
        tri_B_list.append(b_v)
        tri_N_list.append(n_v)

    tri_verts = np.asarray(tri_verts_list, dtype=np.float32)
    tri_uvs = np.asarray(tri_uvs_list, dtype=np.float32)
    tri_T = np.asarray(tri_T_list, dtype=np.float32)
    tri_B = np.asarray(tri_B_list, dtype=np.float32)
    tri_N = np.asarray(tri_N_list, dtype=np.float32)
    orig_bvh = BVHTree.FromPolygons(P.tolist(), valid_tris)

    return P, N_orig, group_names, weights, orig_bvh, tri_verts, tri_uvs, tri_T, tri_B, tri_N


def _ray_crossings(bvh: BVHTree, origin: Vector, direction: Vector, max_dist: float = 1e4, max_hits: int = 64) -> int:
    count = 0
    cur = origin.copy()
    eps = 1e-5
    for _ in range(max_hits):
        hit, _, _, _ = bvh.ray_cast(cur, direction, max_dist)
        if hit is None:
            break
        count += 1
        cur = hit + direction * eps
    return count


def strip_inner_vdb_shells_and_confetti(bm: bmesh.types.BMesh, min_speck_faces: int = 40):
    """
    Removes:
      1) Hollow inner VDB shells / cavities (>= min_speck_faces) whose sampled vertices
         lie strictly inside the largest connected island (majority odd ray crossings).
      2) Tiny confetti specks (< min_speck_faces faces).
    Legitimate detached outer accessories (e.g. monster_vespa_mecanica's halo ring)
    have even crossings relative to the outer shell and are automatically kept.
    """
    bm.faces.ensure_lookup_table()
    bm.edges.ensure_lookup_table()
    bm.verts.ensure_lookup_table()
    if len(bm.faces) == 0:
        return 0, 0, 0

    seen = set()
    islands = []
    for f in bm.faces:
        if f.index in seen:
            continue
        stack = [f]
        isl = []
        while stack:
            cur = stack.pop()
            if cur.index in seen:
                continue
            seen.add(cur.index)
            isl.append(cur)
            for e in cur.edges:
                for nf in e.link_faces:
                    if nf.index not in seen:
                        stack.append(nf)
        islands.append(isl)

    islands.sort(key=len, reverse=True)

    # Precompute AABBs and lazily build BVHs so we catch inner VDB shells nested inside
    # ANY larger island (e.g. eyeball inner cavity inside detached ring on monster_olho_cosmico).
    kept_aabbs = []
    kept_bvhs = []

    def _aabb(isl):
        xs = [v.co.x for f in isl for v in f.verts]
        ys = [v.co.y for f in isl for v in f.verts]
        zs = [v.co.z for f in isl for v in f.verts]
        return (min(xs), min(ys), min(zs), max(xs), max(ys), max(zs))

    def _contains(outer, inner, pad=1e-4):
        return (
            outer[0] - pad <= inner[0] and inner[3] <= outer[3] + pad
            and outer[1] - pad <= inner[1] and inner[4] <= outer[4] + pad
            and outer[2] - pad <= inner[2] and inner[5] <= outer[5] + pad
        )

    def _build_bvh(isl):
        v_map = {}
        verts_l = []
        polys_l = []
        for f in isl:
            poly = []
            for v in f.verts:
                idx = v_map.get(v.index)
                if idx is None:
                    idx = len(verts_l)
                    v_map[v.index] = idx
                    verts_l.append(v.co.copy())
                poly.append(idx)
            polys_l.append(poly)
        return BVHTree.FromPolygons(verts_l, polys_l) if polys_l else None

    kept_aabbs.append(_aabb(islands[0]))
    kept_bvhs.append(_build_bvh(islands[0]))

    dirs = (Vector((1.0, 0.0, 0.0)), Vector((0.0, 1.0, 0.0)), Vector((0.0, 0.0, 1.0)))
    to_del = []
    n_inner_shells = 0
    n_inner_faces = 0
    n_speck_faces = 0

    for isl in islands[1:]:
        if len(isl) < min_speck_faces:
            to_del.extend(isl)
            n_speck_faces += len(isl)
            continue
        bb = _aabb(isl)
        is_inside = False
        vset = list({v for f in isl for v in f.verts})
        step = max(1, len(vset) // 16)
        samples = vset[::step][:16]
        for ki, obb in enumerate(kept_aabbs):
            if not _contains(obb, bb):
                continue
            bvh_k = kept_bvhs[ki]
            if bvh_k is None:
                continue
            inside_votes = 0
            for v in samples:
                odd = sum(1 for d in dirs if (_ray_crossings(bvh_k, v.co, d) % 2) == 1)
                if odd >= 2:
                    inside_votes += 1
            if inside_votes > len(samples) * 0.5:
                is_inside = True
                break
        if is_inside:
            to_del.extend(isl)
            n_inner_shells += 1
            n_inner_faces += len(isl)
        else:
            kept_aabbs.append(bb)
            kept_bvhs.append(_build_bvh(isl))

    if to_del:
        bmesh.ops.delete(bm, geom=to_del, context="FACES")
    loose_v = [v for v in bm.verts if len(v.link_faces) == 0]
    if loose_v:
        bmesh.ops.delete(bm, geom=loose_v, context="VERTS")
    loose_e = [e for e in bm.edges if len(e.link_faces) == 0]
    if loose_e:
        bmesh.ops.delete(bm, geom=loose_e, context="EDGES")
    return n_inner_shells, n_inner_faces, n_speck_faces


def ensure_outer_shell_outward_normals(bm: bmesh.types.BMesh):
    """Recalculates consistent normals and flips any closed island with negative signed volume."""
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.faces.ensure_lookup_table()
    seen = set()
    flipped_faces = 0
    for f in bm.faces:
        if f.index in seen:
            continue
        stack = [f]
        isl = []
        while stack:
            cur = stack.pop()
            if cur.index in seen:
                continue
            seen.add(cur.index)
            isl.append(cur)
            for e in cur.edges:
                for nf in e.link_faces:
                    if nf.index not in seen:
                        stack.append(nf)
        if len(isl) < 4:
            continue
        sv = 0.0
        for face in isl:
            v0 = face.verts[0].co
            for k in range(1, len(face.verts) - 1):
                sv += v0.dot(face.verts[k].co.cross(face.verts[k + 1].co)) / 6.0
        if sv < 0.0:
            bmesh.ops.reverse_faces(bm, faces=isl)
            flipped_faces += len(isl)
    return flipped_faces


def _cleanup_after_vdb(recon_me, min_speck_faces: int = 40):
    bm = bmesh.new()
    bm.from_mesh(recon_me)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
    n_in_s, n_in_f, n_sp_f = strip_inner_vdb_shells_and_confetti(bm, min_speck_faces=min_speck_faces)
    flipped = ensure_outer_shell_outward_normals(bm)
    bm.to_mesh(recon_me)
    bm.free()
    recon_me.update()
    print(f"  [CLEAN-PRE] inner_shells={n_in_s}({n_in_f}f) specks={n_sp_f}f flipped={flipped}f")
    return n_in_s, n_in_f, n_sp_f


def build_vdb_reconstructed_mesh(P: np.ndarray, tree_P: cKDTree, tri_verts: np.ndarray, orig_bvh: BVHTree, cfg: dict):
    # Base spacing from original point cloud
    dists, _ = tree_P.query(P, k=9, workers=-1)
    base_sp = float(np.median(dists[:, 8].astype(np.float32)))

    # Densely sample interiors of all intact triangles so wide faces never turn into VDB cavities
    h = max(base_sp * 0.80, 1e-4)
    p0 = tri_verts[:, 0, :]
    p1 = tri_verts[:, 1, :]
    p2 = tri_verts[:, 2, :]
    max_edge = np.maximum(
        np.maximum(np.linalg.norm(p1 - p0, axis=1), np.linalg.norm(p2 - p1, axis=1)),
        np.linalg.norm(p0 - p2, axis=1),
    )
    steps_arr = np.clip(np.ceil(max_edge / h).astype(np.int32), 1, 14)

    sample_chunks = []
    for s in range(2, 15):
        mask = steps_arr == s
        if not np.any(mask):
            continue
        bary = []
        inv_s = 1.0 / float(s)
        for i in range(s + 1):
            for j in range(s - i + 1):
                if (i == 0 and j == 0) or (i == s and j == 0) or (i == 0 and j == s):
                    continue
                u = i * inv_s
                v = j * inv_s
                w = 1.0 - u - v
                bary.append((u, v, w))
        if not bary:
            continue
        b_arr = np.asarray(bary, dtype=np.float32)  # (M, 3)
        sub_p0 = p0[mask][:, None, :]
        sub_p1 = p1[mask][:, None, :]
        sub_p2 = p2[mask][:, None, :]
        pts = (
            sub_p0 * b_arr[None, :, 0:1]
            + sub_p1 * b_arr[None, :, 1:2]
            + sub_p2 * b_arr[None, :, 2:3]
        ).reshape((-1, 3))
        sample_chunks.append(pts)

    n_tri_samples = sum(len(c) for c in sample_chunks)
    P_vdb = np.vstack([P] + sample_chunks).astype(np.float32) if sample_chunks else P.astype(np.float32)
    print(f"  [VDB] orig_pts={len(P)} tri_samples={n_tri_samples} total_pts={len(P_vdb)}")

    tree_vdb = cKDTree(P_vdb)
    d_vdb, _ = tree_vdb.query(P_vdb, k=9, workers=-1)
    d8_vdb = d_vdb[:, 8].astype(np.float32)

    voxel_size = max(cfg["min_voxel"], base_sp * cfg["voxel_mul"])
    rad = np.clip(
        d8_vdb * cfg["rad_mul"],
        base_sp * cfg["rad_min"],
        base_sp * cfg["rad_max"],
    ).astype(np.float32)

    print(f"  [VDB] base_sp={base_sp:.5f} voxel={voxel_size:.5f} rad=[{rad.min():.5f}, {rad.max():.5f}]")

    # Point-cloud mesh with vdb_rad float attribute
    pc_me = bpy.data.meshes.new("TempPC")
    pc_me.vertices.add(len(P_vdb))
    pc_me.vertices.foreach_set("co", P_vdb.ravel())
    attr = pc_me.attributes.new(name="vdb_rad", type="FLOAT", domain="POINT")
    attr.data.foreach_set("value", rad)
    pc_me.update()

    pc_obj = bpy.data.objects.new("TempPCObj", pc_me)
    bpy.context.scene.collection.objects.link(pc_obj)

    # Geometry Nodes: Mesh -> Points (radius=vdb_rad) -> Volume -> Mesh
    ng = bpy.data.node_groups.new("VDBReconNG", "GeometryNodeTree")
    ng.interface.new_socket(name="Geometry", in_out="INPUT", socket_type="NodeSocketGeometry")
    ng.interface.new_socket(name="Geometry", in_out="OUTPUT", socket_type="NodeSocketGeometry")

    n_in = ng.nodes.new("NodeGroupInput")
    n_out = ng.nodes.new("NodeGroupOutput")
    n_attr = ng.nodes.new("GeometryNodeInputNamedAttribute")
    n_attr.data_type = "FLOAT"
    n_attr.inputs["Name"].default_value = "vdb_rad"

    n_m2p = ng.nodes.new("GeometryNodeMeshToPoints")
    n_p2v = ng.nodes.new("GeometryNodePointsToVolume")
    n_p2v.resolution_mode = "VOXEL_SIZE"
    n_p2v.inputs["Voxel Size"].default_value = voxel_size
    n_p2v.inputs["Density"].default_value = 1.0

    n_v2m = ng.nodes.new("GeometryNodeVolumeToMesh")
    n_v2m.resolution_mode = "GRID"
    n_v2m.inputs["Threshold"].default_value = cfg["threshold"]
    n_v2m.inputs["Adaptivity"].default_value = cfg["adaptivity"]

    ng.links.new(n_in.outputs["Geometry"], n_m2p.inputs["Mesh"])
    ng.links.new(n_attr.outputs["Attribute"], n_m2p.inputs["Radius"])
    ng.links.new(n_m2p.outputs["Points"], n_p2v.inputs["Points"])
    ng.links.new(n_attr.outputs["Attribute"], n_p2v.inputs["Radius"])
    ng.links.new(n_p2v.outputs["Volume"], n_v2m.inputs["Volume"])
    ng.links.new(n_v2m.outputs["Mesh"], n_out.inputs["Geometry"])

    gn_mod = pc_obj.modifiers.new("VDBRecon", "NODES")
    gn_mod.node_group = ng

    bpy.ops.object.select_all(action="DESELECT")
    pc_obj.select_set(True)
    bpy.context.view_layer.objects.active = pc_obj
    bpy.ops.object.convert(target="MESH")

    recon_obj = bpy.context.view_layer.objects.active
    recon_me = recon_obj.data
    print(f"  [VDB] raw mesh: verts={len(recon_me.vertices)} polys={len(recon_me.polygons)}")

    # Clean up node group
    bpy.data.node_groups.remove(ng)

    # Gentler smooth to preserve thin wings and crisp armor edges
    sm1 = recon_obj.modifiers.new("Smooth1", "SMOOTH")
    sm1.factor = 0.35
    sm1.iterations = 3
    bpy.ops.object.modifier_apply(modifier=sm1.name)

    # Smart hybrid snap: exact BVH triangle surface where close, IDW on P_vdb otherwise
    Q = np.empty(len(recon_me.vertices) * 3, dtype=np.float32)
    recon_me.vertices.foreach_get("co", Q)
    Q = Q.reshape((-1, 3))

    qd, qi = tree_vdb.query(Q, k=6, workers=-1)
    inv_w = 1.0 / np.maximum(qd, 1e-5)
    inv_w /= inv_w.sum(axis=1, keepdims=True)
    P_target = (P_vdb[qi] * inv_w[:, :, None]).sum(axis=1)

    bvh_snap_thresh = base_sp * 2.2
    bvh_hits = 0
    for vi in range(len(Q)):
        q = Q[vi]
        loc, _, _, dist = orig_bvh.find_nearest(Vector((float(q[0]), float(q[1]), float(q[2]))))
        if loc is not None and dist <= bvh_snap_thresh:
            P_target[vi, 0] = loc.x
            P_target[vi, 1] = loc.y
            P_target[vi, 2] = loc.z
            bvh_hits += 1
    print(f"  [SNAP] BVH hits={bvh_hits}/{len(Q)} ({100.0*bvh_hits/max(1,len(Q)):.1f}%)")

    delta = (P_target - Q) * cfg["snap_w"]
    dlen = np.linalg.norm(delta, axis=1, keepdims=True)
    max_d = base_sp * 1.45
    delta = np.where(dlen > max_d, delta * (max_d / np.maximum(dlen, 1e-8)), delta)
    Q_new = (Q + delta).astype(np.float32)
    recon_me.vertices.foreach_set("co", Q_new.ravel())
    recon_me.update()

    # 1 gentle polish smooth pass
    sm2 = recon_obj.modifiers.new("Smooth2", "SMOOTH")
    sm2.factor = 0.18
    sm2.iterations = 1
    bpy.ops.object.modifier_apply(modifier=sm2.name)

    # Clean weld, strip hollow inner VDB shells & confetti (< 40 faces), ensure outward normals
    _cleanup_after_vdb(recon_me, min_speck_faces=40)

    # Decimate cleanly to target triangle budget (accounting for quad faces)
    recon_me.calc_loop_triangles()
    cur_tris = len(recon_me.loop_triangles)
    target_tris = cfg["target_tris"]
    if cur_tris > target_tris:
        dec = recon_obj.modifiers.new("Decimate", "DECIMATE")
        dec.decimate_type = "COLLAPSE"
        dec.ratio = max(0.02, min(1.0, target_tris / float(cur_tris)))
        dec.use_collapse_triangulate = True
        bpy.ops.object.modifier_apply(modifier=dec.name)

    # Final dissolve degenerate, triangulate, strip specks/inner shells, recalc outward normals, smooth shading
    bm = bmesh.new()
    bm.from_mesh(recon_me)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=2e-5)
    bmesh.ops.dissolve_degenerate(bm, dist=1e-4, edges=bm.edges)
    bmesh.ops.triangulate(bm, faces=bm.faces)
    n_in_s, n_in_f, n_sp_f = strip_inner_vdb_shells_and_confetti(bm, min_speck_faces=40)
    flipped = ensure_outer_shell_outward_normals(bm)
    if n_in_s or n_sp_f or flipped:
        print(f"  [CLEAN-POST] inner_shells={n_in_s}({n_in_f}f) specks={n_sp_f}f flipped={flipped}f")
    bnd_e = sum(1 for e in bm.edges if e.is_boundary)
    tot_e = len(bm.edges)
    tot_v = len(bm.verts)
    tot_f = len(bm.faces)
    bm.to_mesh(recon_me)
    bm.free()

    # Smooth shading
    recon_me.polygons.foreach_set("use_smooth", np.ones(len(recon_me.polygons), dtype=bool))
    recon_me.update()
    print(f"  [RECON] final: verts={tot_v} tris={tot_f} bnd_e={bnd_e}/{tot_e} ({100.0*bnd_e/max(1,tot_e):.2f}%)")
    return recon_obj, dict(verts=tot_v, tris=tot_f, bnd_e=bnd_e, tot_e=tot_e)


def smart_uv_unwrap(obj):
    me = obj.data
    while me.uv_layers:
        me.uv_layers.remove(me.uv_layers[0])
    me.uv_layers.new(name="UVMap")
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(
        angle_limit=math.radians(85),
        island_margin=0.0005,
        margin_method="SCALED",
        area_weight=0.0,
        correct_aspect=True,
        scale_to_bounds=True,
    )
    bpy.ops.object.mode_set(mode="OBJECT")


def bilinear_sample(arr: np.ndarray, uv: np.ndarray) -> np.ndarray:
    """arr: (H, W, C) float32, uv: (M, 2) in [0,1] (v=0 bottom, v=1 top)."""
    H, W = arr.shape[0], arr.shape[1]
    u = np.mod(uv[:, 0], 1.0)
    v = np.clip(uv[:, 1], 0.0, 1.0)
    fx = u * (W - 1)
    fy = (1.0 - v) * (H - 1)
    x0 = np.floor(fx).astype(np.int32)
    y0 = np.floor(fy).astype(np.int32)
    x1 = np.minimum(x0 + 1, W - 1)
    y1 = np.minimum(y0 + 1, H - 1)
    dx = (fx - x0)[:, None]
    dy = (fy - y0)[:, None]
    c00 = arr[y0, x0]
    c10 = arr[y0, x1]
    c01 = arr[y1, x0]
    c11 = arr[y1, x1]
    return (c00 * (1 - dx) + c10 * dx) * (1 - dy) + (c01 * (1 - dx) + c11 * dx) * dy


def dilate_buffer(img: np.ndarray, mask: np.ndarray, iters: int = 8) -> np.ndarray:
    if mask.all() or not np.any(mask):
        return img.copy()
    _, indices = distance_transform_edt(~mask, return_indices=True)
    return img[indices[0], indices[1]].copy()


def rebake_pbr_textures(name: str, recon_obj, orig_bvh: BVHTree, tri_verts, tri_uvs, tri_T, tri_B, tri_N, res: int = 1024):
    t0 = time.time()
    me = recon_obj.data
    me.calc_loop_triangles()

    n_v = len(me.vertices)
    P_new = np.empty(n_v * 3, dtype=np.float32)
    me.vertices.foreach_get("co", P_new)
    P_new = P_new.reshape((-1, 3))

    uv_data = me.uv_layers.active.data

    pos_buf = np.zeros((res, res, 3), dtype=np.float32)
    T_buf = np.zeros((res, res, 3), dtype=np.float32)
    B_buf = np.zeros((res, res, 3), dtype=np.float32)
    N_buf = np.zeros((res, res, 3), dtype=np.float32)
    covered = np.zeros((res, res), dtype=bool)

    for lt in me.loop_triangles:
        v0, v1, v2 = lt.vertices[0], lt.vertices[1], lt.vertices[2]
        p0, p1, p2 = P_new[v0], P_new[v1], P_new[v2]
        l0, l1, l2 = lt.loops[0], lt.loops[1], lt.loops[2]
        uv0 = np.array(uv_data[l0].uv, dtype=np.float32)
        uv1 = np.array(uv_data[l1].uv, dtype=np.float32)
        uv2 = np.array(uv_data[l2].uv, dtype=np.float32)

        x0, y0 = uv0[0] * (res - 1), (1.0 - uv0[1]) * (res - 1)
        x1, y1 = uv1[0] * (res - 1), (1.0 - uv1[1]) * (res - 1)
        x2, y2 = uv2[0] * (res - 1), (1.0 - uv2[1]) * (res - 1)

        min_x = max(0, int(math.floor(min(x0, x1, x2))))
        max_x = min(res - 1, int(math.ceil(max(x0, x1, x2))))
        min_y = max(0, int(math.floor(min(y0, y1, y2))))
        max_y = min(res - 1, int(math.ceil(max(y0, y1, y2))))
        if min_x > max_x or min_y > max_y:
            continue

        denom = (y1 - y2) * (x0 - x2) + (x2 - x1) * (y0 - y2)
        if abs(denom) < 1e-8:
            continue
        inv_d = 1.0 / denom

        xs = np.arange(min_x, max_x + 1, dtype=np.float32)
        ys = np.arange(min_y, max_y + 1, dtype=np.float32)
        gx, gy = np.meshgrid(xs, ys)
        w0 = ((y1 - y2) * (gx - x2) + (x2 - x1) * (gy - y2)) * inv_d
        w1 = ((y2 - y0) * (gx - x2) + (x0 - x2) * (gy - y2)) * inv_d
        w2 = 1.0 - w0 - w1
        inside = (w0 >= -1e-3) & (w1 >= -1e-3) & (w2 >= -1e-3)
        t_v, b_v, n_v = compute_tri_tangent_frame(p0, p1, p2, uv0, uv1, uv2)
        if not np.any(inside):
            ci_c = max(0, min(res - 1, int(round((x0 + x1 + x2) / 3.0))))
            ri_c = max(0, min(res - 1, int(round((y0 + y1 + y2) / 3.0))))
            pos_buf[ri_c, ci_c] = (p0 + p1 + p2) * (1.0 / 3.0)
            T_buf[ri_c, ci_c] = t_v
            B_buf[ri_c, ci_c] = b_v
            N_buf[ri_c, ci_c] = n_v
            covered[ri_c, ci_c] = True
            continue

        ri = gy[inside].astype(np.int32)
        ci = gx[inside].astype(np.int32)
        bw0 = w0[inside][:, None]
        bw1 = w1[inside][:, None]
        bw2 = w2[inside][:, None]
        pos_buf[ri, ci] = bw0 * p0 + bw1 * p1 + bw2 * p2
        T_buf[ri, ci] = t_v
        B_buf[ri, ci] = b_v
        N_buf[ri, ci] = n_v
        covered[ri, ci] = True

    n_cov = int(covered.sum())
    print(f"  [BAKE] rasterized {n_cov}/{res*res} ({100.0*n_cov/(res*res):.1f}%) texels")

    # Exact analytical closest point on original triangles via BVHTree
    cov_pos = pos_buf[covered]
    hit_locs = np.empty((n_cov, 3), dtype=np.float32)
    hit_fidx = np.empty(n_cov, dtype=np.int32)
    find_nearest = orig_bvh.find_nearest
    for i in range(n_cov):
        p = cov_pos[i]
        loc, _, fidx, _ = find_nearest(Vector((float(p[0]), float(p[1]), float(p[2]))))
        hit_locs[i, 0] = loc.x
        hit_locs[i, 1] = loc.y
        hit_locs[i, 2] = loc.z
        hit_fidx[i] = fidx

    # Vectorized exact barycentric coordinates on hit triangles
    hp0 = tri_verts[hit_fidx, 0, :]
    hp1 = tri_verts[hit_fidx, 1, :]
    hp2 = tri_verts[hit_fidx, 2, :]
    v0 = hp1 - hp0
    v1 = hp2 - hp0
    v2 = hit_locs - hp0
    d00 = np.sum(v0 * v0, axis=1)
    d01 = np.sum(v0 * v1, axis=1)
    d11 = np.sum(v1 * v1, axis=1)
    d20 = np.sum(v2 * v0, axis=1)
    d21 = np.sum(v2 * v1, axis=1)
    denom_b = d00 * d11 - d01 * d01
    inv_denom_b = np.where(np.abs(denom_b) > 1e-12, 1.0 / np.where(np.abs(denom_b) > 1e-12, denom_b, 1.0), 0.0)
    bw1 = np.maximum(0.0, (d11 * d20 - d01 * d21) * inv_denom_b)
    bw2 = np.maximum(0.0, (d00 * d21 - d01 * d20) * inv_denom_b)
    bw0 = np.maximum(0.0, 1.0 - bw1 - bw2)
    bsum = np.maximum(bw0 + bw1 + bw2, 1e-8)
    bw0 /= bsum
    bw1 /= bsum
    bw2 /= bsum

    huv0 = tri_uvs[hit_fidx, 0, :]
    huv1 = tri_uvs[hit_fidx, 1, :]
    huv2 = tri_uvs[hit_fidx, 2, :]
    matched_uv = bw0[:, None] * huv0 + bw1[:, None] * huv1 + bw2[:, None] * huv2

    # Load pristine original textures from backup
    alb_orig = np.asarray(Image.open(os.path.join(BACKUP_DIR, f"{name}_albedo.png")).convert("RGB"), dtype=np.float32)
    nrm_orig = np.asarray(Image.open(os.path.join(BACKUP_DIR, f"{name}_normal.png")).convert("RGB"), dtype=np.float32)
    ms_orig = np.asarray(Image.open(os.path.join(BACKUP_DIR, f"{name}_metallic_smoothness.png")).convert("RGBA"), dtype=np.float32)

    # Sample albedo
    alb_new = np.zeros((res, res, 3), dtype=np.float32)
    alb_new[covered] = bilinear_sample(alb_orig, matched_uv)
    alb_new = dilate_buffer(alb_new, covered, iters=8)
    Image.fromarray(np.clip(alb_new, 0, 255).astype(np.uint8), mode="RGB").save(
        os.path.join(TEXTURES_DIR, f"{name}_albedo.png"), format="PNG"
    )

    # Sample metallic_smoothness
    ms_new = np.zeros((res, res, 4), dtype=np.float32)
    ms_new[covered] = bilinear_sample(ms_orig, matched_uv)
    ms_new = dilate_buffer(ms_new, covered, iters=8)
    Image.fromarray(np.clip(ms_new, 0, 255).astype(np.uint8), mode="RGBA").save(
        os.path.join(TEXTURES_DIR, f"{name}_metallic_smoothness.png"), format="PNG"
    )

    # Transform tangent-space normal from old TBN -> object space -> new TBN
    # Note: legacy FBXs have ~38% inverted-winding triangles; flip ONLY s_N (dP/du and dP/dv stay valid).
    Tn = T_buf[covered]
    Bn = B_buf[covered]
    Nn = N_buf[covered]

    sN_src = tri_N[hit_fidx]
    flip_mask = (np.sum(sN_src * Nn, axis=1) < 0.0)[:, None]
    sN_aligned = np.where(flip_mask, -sN_src, sN_src)

    n_ts_old = (bilinear_sample(nrm_orig, matched_uv) / 255.0) * 2.0 - 1.0
    n_obj = (
        tri_T[hit_fidx] * (n_ts_old[:, 0:1] * 0.65)
        + tri_B[hit_fidx] * (n_ts_old[:, 1:2] * 0.65)
        + sN_aligned * np.maximum(n_ts_old[:, 2:3], 0.25)
    )
    n_obj_len = np.maximum(np.linalg.norm(n_obj, axis=1, keepdims=True), 1e-6)
    n_obj /= n_obj_len

    # Blend gently with outward geometric normal to prevent grazing-angle dark seams
    n_obj = n_obj * 0.65 + Nn * 0.35
    n_obj /= np.maximum(np.linalg.norm(n_obj, axis=1, keepdims=True), 1e-6)

    nx = np.sum(n_obj * Tn, axis=1)
    ny = np.sum(n_obj * Bn, axis=1)
    nz = np.maximum(np.sum(n_obj * Nn, axis=1), 0.45)  # strictly outward-facing
    nt_new = np.stack([nx, ny, nz], axis=1)
    nt_new /= np.maximum(np.linalg.norm(nt_new, axis=1, keepdims=True), 1e-6)

    nrm_new = np.zeros((res, res, 3), dtype=np.float32)
    nrm_new[:, :, 0] = 128.0
    nrm_new[:, :, 1] = 128.0
    nrm_new[:, :, 2] = 255.0
    nrm_new[covered] = (nt_new * 0.5 + 0.5) * 255.0
    nrm_new = dilate_buffer(nrm_new, covered, iters=8)
    Image.fromarray(np.clip(nrm_new, 0, 255).astype(np.uint8), mode="RGB").save(
        os.path.join(TEXTURES_DIR, f"{name}_normal.png"), format="PNG"
    )
    print(f"  [BAKE] saved 3x 1024x1024 PBR PNGs in {time.time() - t0:.1f}s")


def transfer_skin_weights(recon_obj, tree_P: cKDTree, group_names, orig_weights):
    for gn in group_names:
        recon_obj.vertex_groups.new(name=gn)

    me = recon_obj.data
    Q = np.empty(len(me.vertices) * 3, dtype=np.float32)
    me.vertices.foreach_get("co", Q)
    Q = Q.reshape((-1, 3))

    dists, idxs = tree_P.query(Q, k=4, workers=-1)
    unweighted = 0
    for vi in range(len(Q)):
        accum = {}
        ds = dists[vi]
        nb = idxs[vi]
        inv_w = 1.0 / np.maximum(ds, 1e-5)
        for j in range(4):
            w_scale = float(inv_w[j])
            for g_idx, g_w in orig_weights[nb[j]]:
                accum[g_idx] = accum.get(g_idx, 0.0) + g_w * w_scale
        if not accum:
            unweighted += 1
            continue
        top4 = sorted(accum.items(), key=lambda kv: kv[1], reverse=True)[:4]
        s = sum(w for _, w in top4)
        for g_idx, w in top4:
            recon_obj.vertex_groups[g_idx].add([vi], w / s, "REPLACE")
    if unweighted > 0:
        raise RuntimeError(f"Skin weight transfer left {unweighted} unweighted vertices!")
    print(f"  [SKIN] transferred weights to {len(Q)} verts (0 unweighted, {len(group_names)} bones)")


def create_urp_mat_and_remap(name: str, used_guids: set):
    alb_meta = os.path.join(TEXTURES_DIR, f"{name}_albedo.png.meta")
    nrm_meta = os.path.join(TEXTURES_DIR, f"{name}_normal.png.meta")
    ms_meta = os.path.join(TEXTURES_DIR, f"{name}_metallic_smoothness.png.meta")
    alb_g = RE_GUID.search(open(alb_meta).read()).group(1)
    nrm_g = RE_GUID.search(open(nrm_meta).read()).group(1)
    ms_g = RE_GUID.search(open(ms_meta).read()).group(1)

    mat_name = f"Mat_{name}"
    mat_path = os.path.join(MATERIALS_DIR, f"{mat_name}.mat")
    mat_meta = mat_path + ".meta"

    if os.path.exists(mat_meta):
        mat_guid = RE_GUID.search(open(mat_meta).read()).group(1)
    else:
        rel = os.path.relpath(mat_path, REPO_ROOT).replace("\\", "/")
        salt = 0
        while True:
            key = rel if salt == 0 else f"{rel}#{salt}"
            mat_guid = hashlib.md5(key.encode("utf-8")).hexdigest()
            if mat_guid not in used_guids:
                used_guids.add(mat_guid)
                break
            salt += 1

    mat_yaml = (
        "%YAML 1.1\n"
        "%TAG !u! tag:unity3d.com,2011:\n"
        "--- !u!114 &-844278884998357839\n"
        "MonoBehaviour:\n"
        "  m_ObjectHideFlags: 11\n"
        "  m_CorrespondingSourceObject: {fileID: 0}\n"
        "  m_PrefabInstance: {fileID: 0}\n"
        "  m_PrefabAsset: {fileID: 0}\n"
        "  m_GameObject: {fileID: 0}\n"
        "  m_Enabled: 1\n"
        "  m_EditorHideFlags: 0\n"
        f"  m_Script: {{fileID: 11500000, guid: {URP_ASSET_VERSION_GUID}, type: 3}}\n"
        "  m_Name: \n"
        "  m_EditorClassIdentifier: Unity.RenderPipelines.Universal.Editor::UnityEditor.Rendering.Universal.AssetVersion\n"
        "  version: 10\n"
        "--- !u!21 &2100000\n"
        "Material:\n"
        "  serializedVersion: 8\n"
        "  m_ObjectHideFlags: 0\n"
        "  m_CorrespondingSourceObject: {fileID: 0}\n"
        "  m_PrefabInstance: {fileID: 0}\n"
        "  m_PrefabAsset: {fileID: 0}\n"
        f"  m_Name: {mat_name}\n"
        f"  m_Shader: {{fileID: 4800000, guid: {URP_LIT_SHADER_GUID}, type: 3}}\n"
        "  m_Parent: {fileID: 0}\n"
        "  m_ModifiedSerializedProperties: 0\n"
        "  m_ValidKeywords:\n"
        "  - _METALLICSPECGLOSSMAP\n"
        "  - _NORMALMAP\n"
        "  m_InvalidKeywords: []\n"
        "  m_LightmapFlags: 4\n"
        "  m_EnableInstancingVariants: 1\n"
        "  m_DoubleSidedGI: 0\n"
        "  m_CustomRenderQueue: -1\n"
        "  stringTagMap:\n"
        "    RenderType: Opaque\n"
        "  disabledShaderPasses:\n"
        "  - MOTIONVECTORS\n"
        "  m_LockedProperties: \n"
        "  m_SavedProperties:\n"
        "    serializedVersion: 3\n"
        "    m_TexEnvs:\n"
        "    - _BaseMap:\n"
        f"        m_Texture: {{fileID: 2800000, guid: {alb_g}, type: 3}}\n"
        "        m_Scale: {x: 1, y: 1}\n"
        "        m_Offset: {x: 0, y: 0}\n"
        "    - _BumpMap:\n"
        f"        m_Texture: {{fileID: 2800000, guid: {nrm_g}, type: 3}}\n"
        "        m_Scale: {x: 1, y: 1}\n"
        "        m_Offset: {x: 0, y: 0}\n"
        "    - _DetailAlbedoMap:\n"
        "        m_Texture: {fileID: 0}\n"
        "        m_Scale: {x: 1, y: 1}\n"
        "        m_Offset: {x: 0, y: 0}\n"
        "    - _DetailMask:\n"
        "        m_Texture: {fileID: 0}\n"
        "        m_Scale: {x: 1, y: 1}\n"
        "        m_Offset: {x: 0, y: 0}\n"
        "    - _DetailNormalMap:\n"
        "        m_Texture: {fileID: 0}\n"
        "        m_Scale: {x: 1, y: 1}\n"
        "        m_Offset: {x: 0, y: 0}\n"
        "    - _EmissionMap:\n"
        "        m_Texture: {fileID: 0}\n"
        "        m_Scale: {x: 1, y: 1}\n"
        "        m_Offset: {x: 0, y: 0}\n"
        "    - _MainTex:\n"
        f"        m_Texture: {{fileID: 2800000, guid: {alb_g}, type: 3}}\n"
        "        m_Scale: {x: 1, y: 1}\n"
        "        m_Offset: {x: 0, y: 0}\n"
        "    - _MetallicGlossMap:\n"
        f"        m_Texture: {{fileID: 2800000, guid: {ms_g}, type: 3}}\n"
        "        m_Scale: {x: 1, y: 1}\n"
        "        m_Offset: {x: 0, y: 0}\n"
        "    - _OcclusionMap:\n"
        "        m_Texture: {fileID: 0}\n"
        "        m_Scale: {x: 1, y: 1}\n"
        "        m_Offset: {x: 0, y: 0}\n"
        "    - _ParallaxMap:\n"
        "        m_Texture: {fileID: 0}\n"
        "        m_Scale: {x: 1, y: 1}\n"
        "        m_Offset: {x: 0, y: 0}\n"
        "    - _SpecGlossMap:\n"
        "        m_Texture: {fileID: 0}\n"
        "        m_Scale: {x: 1, y: 1}\n"
        "        m_Offset: {x: 0, y: 0}\n"
        "    - unity_Lightmaps:\n"
        "        m_Texture: {fileID: 0}\n"
        "        m_Scale: {x: 1, y: 1}\n"
        "        m_Offset: {x: 0, y: 0}\n"
        "    - unity_LightmapsInd:\n"
        "        m_Texture: {fileID: 0}\n"
        "        m_Scale: {x: 1, y: 1}\n"
        "        m_Offset: {x: 0, y: 0}\n"
        "    - unity_ShadowMasks:\n"
        "        m_Texture: {fileID: 0}\n"
        "        m_Scale: {x: 1, y: 1}\n"
        "        m_Offset: {x: 0, y: 0}\n"
        "    m_Ints: []\n"
        "    m_Floats:\n"
        "    - _AddPrecomputedVelocity: 0\n"
        "    - _AlphaClip: 0\n"
        "    - _AlphaToMask: 0\n"
        "    - _Blend: 0\n"
        "    - _BlendModePreserveSpecular: 1\n"
        "    - _BumpScale: 1\n"
        "    - _ClearCoatMask: 0\n"
        "    - _ClearCoatSmoothness: 0\n"
        "    - _Cull: 2\n"
        "    - _Cutoff: 0.5\n"
        "    - _DetailAlbedoMapScale: 1\n"
        "    - _DetailNormalMapScale: 1\n"
        "    - _DstBlend: 0\n"
        "    - _DstBlendAlpha: 0\n"
        "    - _EnvironmentReflections: 1\n"
        "    - _GlossMapScale: 0\n"
        "    - _Glossiness: 0\n"
        "    - _GlossyReflections: 0\n"
        "    - _Metallic: 1\n"
        "    - _OcclusionStrength: 1\n"
        "    - _Parallax: 0.005\n"
        "    - _QueueOffset: 0\n"
        "    - _ReceiveShadows: 1\n"
        "    - _Smoothness: 0.88\n"
        "    - _SmoothnessTextureChannel: 0\n"
        "    - _SpecularHighlights: 1\n"
        "    - _SrcBlend: 1\n"
        "    - _SrcBlendAlpha: 1\n"
        "    - _Surface: 0\n"
        "    - _WorkflowMode: 1\n"
        "    - _XRMotionVectorsPass: 1\n"
        "    - _ZWrite: 1\n"
        "    m_Colors:\n"
        "    - _BaseColor: {r: 1, g: 1, b: 1, a: 1}\n"
        "    - _Color: {r: 1, g: 1, b: 1, a: 1}\n"
        "    - _EmissionColor: {r: 0, g: 0, b: 0, a: 1}\n"
        "    - _SpecColor: {r: 0.19999996, g: 0.19999996, b: 0.19999996, a: 1}\n"
        "  m_BuildTextureStacks: []\n"
        "  m_AllowLocking: 1\n"
    )
    with open(mat_path, "w", encoding="utf-8", newline="\n") as f:
        f.write(mat_yaml)
    if not os.path.exists(mat_meta):
        with open(mat_meta, "w", encoding="utf-8", newline="\n") as f:
            f.write(
                "fileFormatVersion: 2\n"
                f"guid: {mat_guid}\n"
                "NativeFormatImporter:\n"
                "  externalObjects: {}\n"
                "  mainObjectFileID: 2100000\n"
                "  userData: \n"
                "  assetBundleName: \n"
                "  assetBundleVariant: \n"
            )

    # Update externalObjects in .fbx.meta (preserve guid and everything else)
    fbx_meta = os.path.join(MODELS_DIR, f"{name}.fbx.meta")
    lines = open(fbx_meta, "r", encoding="utf-8").readlines()
    out = []
    i = 0
    replaced = False
    while i < len(lines):
        ln = lines[i]
        if not replaced and re.match(r"^  externalObjects:\s*(\{\})?\s*$", ln):
            replaced = True
            out.append("  externalObjects:\n")
            out.append("  - first:\n")
            out.append("      type: UnityEngine:Material\n")
            out.append("      assembly: UnityEngine.CoreModule\n")
            out.append(f"      name: {mat_name}\n")
            out.append(f"    second: {{fileID: 2100000, guid: {mat_guid}, type: 2}}\n")
            i += 1
            while i < len(lines) and (lines[i].startswith("  - ") or lines[i].startswith("    ")):
                i += 1
            continue
        out.append(ln)
        i += 1
    if not replaced:
        raise RuntimeError(f"Could not find externalObjects in {fbx_meta}")
    with open(fbx_meta, "w", encoding="utf-8", newline="\n") as f:
        f.writelines(out)
    print(f"  [MAT] wrote {mat_name}.mat ({mat_guid}) and updated {name}.fbx.meta")


def repair_one_monster(name: str, used_guids: set):
    t_start = time.time()
    print(f"\n==================== {name} ====================")
    cfg = MONSTER_CFG.get(name, DEFAULT_CFG)
    fbx_bak = backup_original(name)
    fbx_out = os.path.join(MODELS_DIR, f"{name}.fbx")

    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=fbx_bak)

    arm = next((o for o in bpy.data.objects if o.type == "ARMATURE"), None)
    orig_mesh_obj = next((o for o in bpy.data.objects if o.type == "MESH"), None)
    if arm is None or orig_mesh_obj is None:
        raise RuntimeError(f"Missing Armature or Mesh in {name}")

    orig_mesh_name = orig_mesh_obj.name
    orig_mesh_data_name = orig_mesh_obj.data.name
    orig_actions_count = len(bpy.data.actions)

    # Clear active action & reset pose bones to exact rest pose; strip Armature| prefix & protect all actions
    if arm.animation_data:
        arm.animation_data.action = None
    for pb in arm.pose.bones:
        pb.matrix_basis.identity()
    for act in bpy.data.actions:
        if "|" in act.name:
            clean_name = act.name.split("|")[-1].strip()
            if clean_name:
                act.name = clean_name
        act.use_fake_user = True
    bpy.context.view_layer.update()

    # Record world bbox of original mesh
    orig_P_arr, N_orig, group_names, orig_weights, orig_bvh, tri_verts, tri_uvs, tri_T, tri_B, tri_N = extract_original_data(orig_mesh_obj)
    orig_mn = orig_P_arr.min(axis=0)
    orig_mx = orig_P_arr.max(axis=0)
    orig_size = orig_mx - orig_mn
    tree_P = cKDTree(orig_P_arr)

    recon_obj, topo = build_vdb_reconstructed_mesh(orig_P_arr, tree_P, tri_verts, orig_bvh, cfg)
    smart_uv_unwrap(recon_obj)
    rebake_pbr_textures(name, recon_obj, orig_bvh, tri_verts, tri_uvs, tri_T, tri_B, tri_N, res=1024)
    transfer_skin_weights(recon_obj, tree_P, group_names, orig_weights)

    # Match exact transform & parenting to original mesh
    recon_obj.parent = arm
    recon_obj.matrix_parent_inverse = orig_mesh_obj.matrix_parent_inverse.copy()
    recon_obj.matrix_world = orig_mesh_obj.matrix_world.copy()

    # Create clean single material linked to the real re-baked PNGs (ZERO .001 suffix!)
    mat_name = f"Mat_{name}"
    orig_mesh_obj.data.materials.clear()
    recon_obj.data.materials.clear()
    for m_old in list(bpy.data.materials):
        if m_old.name == mat_name or m_old.name.startswith(mat_name + "."):
            bpy.data.materials.remove(m_old, do_unlink=True)
    mat = bpy.data.materials.new(name=mat_name)
    assert mat.name == mat_name, f"Material name collision: got {mat.name}, expected {mat_name}"
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    alb_tex = nt.nodes.new("ShaderNodeTexImage")
    alb_tex.image = bpy.data.images.load(os.path.join(TEXTURES_DIR, f"{name}_albedo.png"), check_existing=True)
    alb_tex.image.colorspace_settings.name = "sRGB"
    nt.links.new(alb_tex.outputs["Color"], bsdf.inputs["Base Color"])
    nrm_tex = nt.nodes.new("ShaderNodeTexImage")
    nrm_tex.image = bpy.data.images.load(os.path.join(TEXTURES_DIR, f"{name}_normal.png"), check_existing=True)
    nrm_tex.image.colorspace_settings.name = "Non-Color"
    nm_node = nt.nodes.new("ShaderNodeNormalMap")
    nt.links.new(nrm_tex.outputs["Color"], nm_node.inputs["Color"])
    nt.links.new(nm_node.outputs["Normal"], bsdf.inputs["Normal"])
    recon_obj.data.materials.clear()
    recon_obj.data.materials.append(mat)

    # Add Armature modifier
    amod = recon_obj.modifiers.new(arm.name, "ARMATURE")
    amod.object = arm

    # Replace old shredded mesh object
    old_data = orig_mesh_obj.data
    bpy.data.objects.remove(orig_mesh_obj, do_unlink=True)
    if old_data.users == 0:
        bpy.data.meshes.remove(old_data)
    recon_obj.name = orig_mesh_name
    recon_obj.data.name = orig_mesh_data_name

    # Export FBX with ALL actions preserved and Armature in rest pose
    bpy.ops.export_scene.fbx(
        filepath=fbx_out,
        use_selection=False,
        object_types={"ARMATURE", "MESH"},
        apply_scale_options="FBX_SCALE_NONE",
        bake_space_transform=False,
        add_leaf_bones=False,
        use_armature_deform_only=False,
        bake_anim=True,
        bake_anim_use_all_actions=True,
        bake_anim_use_nla_strips=False,
        bake_anim_force_startend_keying=True,
        bake_anim_simplify_factor=0.0,
        mesh_smooth_type="FACE",
        path_mode="AUTO",
    )

    create_urp_mat_and_remap(name, used_guids)

    # Self-audit by re-importing exported FBX in a fresh scene
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=fbx_out)
    chk_m = next(o for o in bpy.data.objects if o.type == "MESH")
    bm = bmesh.new()
    bm.from_mesh(chk_m.data)
    lv = sum(1 for v in bm.verts if len(v.link_faces) == 0)
    be = sum(1 for e in bm.edges if e.is_boundary)
    te = len(bm.edges)
    nv = len(bm.verts)
    nf = len(bm.faces)
    bm.free()
    unw = sum(1 for v in chk_m.data.vertices if len(v.groups) == 0)
    new_P = np.empty(nv * 3, dtype=np.float32)
    chk_m.data.vertices.foreach_get("co", new_P)
    new_P = new_P.reshape((-1, 3))
    new_size = new_P.max(axis=0) - new_P.min(axis=0)
    max_bbox_err = float(np.max(np.abs(new_size - orig_size) / np.maximum(orig_size, 1e-4)))
    fbx_mb = os.path.getsize(fbx_out) / (1024 * 1024)
    n_acts = len(bpy.data.actions)

    print(
        f"  [AUDIT] size={fbx_mb:.2f}MB | v={nv} f={nf} | loose_v={lv} | "
        f"bnd_e={be}/{te} ({100.0*be/max(1,te):.2f}%) | unweighted={unw} | "
        f"bbox_err={100.0*max_bbox_err:.2f}% | actions={n_acts}/{orig_actions_count} | "
        f"elapsed={time.time() - t_start:.1f}s"
    )
    return dict(
        name=name,
        fbx_mb=round(fbx_mb, 2),
        verts=nv,
        tris=nf,
        loose_v=lv,
        bnd_e=be,
        tot_e=te,
        unweighted=unw,
        bbox_err_pct=round(100.0 * max_bbox_err, 2),
        actions=n_acts,
        orig_actions=orig_actions_count,
    )


def main():
    args = parse_args()
    targets = args.only if args.only else ALL_SHREDDED_MONSTERS

    used_guids = set()
    for root, _, files in os.walk(ASSETS_DIR):
        for fn in files:
            if not fn.endswith(".meta"):
                continue
            txt = open(os.path.join(root, fn), errors="replace").read(512)
            m = RE_GUID.search(txt)
            if m:
                used_guids.add(m.group(1))

    results = []
    for name in targets:
        results.append(repair_one_monster(name, used_guids))

    out_json = "/tmp/khardun_repair_results.json"
    with open(out_json, "w") as f:
        json.dump(results, f, indent=2)
    print(f"\n=== DONE ({len(results)} monsters) -> {out_json} ===")


if __name__ == "__main__":
    main()
