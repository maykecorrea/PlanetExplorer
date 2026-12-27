#!/usr/bin/env python3
"""
Watertight AAA reconstruction for the 6 legacy shredded Fase2/ monsters (VDB v5 with
hollow inner-shell stripping, 1024 PBR re-bake, cKDTree skin weight transfer, native
Unity URP/Lit materials + externalObjects wiring, zero .001 suffixes) and surgical
confetti/hole cleanup for the 5 VaelMora/Bosses/ multi-LOD FBXs (preserving LOD0/1/2
names, UVs, material slots, shape keys on boss_rei_glob, bones, and all actions).

Run via:
  blender --background --python Game/BlenderSource/Scripts/repair_fase2_and_vaelmora_bosses_watertight.py
  blender --background --python Game/BlenderSource/Scripts/repair_fase2_and_vaelmora_bosses_watertight.py -- --only monster_f2_colosso_dourado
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
from PIL import Image, ImageDraw, ImageFont
from scipy.ndimage import distance_transform_edt
from scipy.spatial import cKDTree

REPO_ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", ".."))
ASSETS_DIR = os.path.join(REPO_ROOT, "Game", "Assets")

FASE2_MODELS_DIR = os.path.join(ASSETS_DIR, "Resources", "Models", "Fase2")
FASE2_TEXTURES_DIR = os.path.join(ASSETS_DIR, "Resources", "Textures", "Fase2")
FASE2_MATERIALS_DIR = os.path.join(ASSETS_DIR, "Resources", "Materials", "Fase2")
FASE2_BACKUP_DIR = "/tmp/fase2_orig_backup"

VAELMORA_MODELS_DIR = os.path.join(ASSETS_DIR, "Resources", "Models", "VaelMora", "Bosses")
VAELMORA_TEXTURES_DIR = os.path.join(ASSETS_DIR, "Resources", "Textures", "VaelMora", "Bosses")
VAELMORA_BACKUP_DIR = "/tmp/vaelmora_bosses_orig_backup"

QA_CONTACT_SHEET = "/tmp/qa_mfix_fase2.png"
QA_TILES_DIR = "/tmp/qa_mfix_fase2_tiles"
RESULTS_JSON = "/tmp/mfix_fase2_results.json"

URP_LIT_SHADER_GUID = "933532a4fcc9baf4fa0491de14d08ed7"
URP_ASSET_VERSION_GUID = "d0353a89b1f911e48b9e16bdc9f2e058"
RE_GUID = re.compile(r"^guid:\s*([0-9a-f]{32})\s*$", re.MULTILINE)

FASE2_MONSTERS = [
    "monster_f2_colosso_dourado",
    "monster_f2_general_carapaca",
    "monster_f2_guerreiro_arvore",
    "monster_f2_mago_arvore",
    "monster_f2_robo_sentinela",
    "monster_f2_soldado_serpente",
]

VAELMORA_BOSSES = [
    "boss_arvore_ancestral",
    "boss_rei_glob",
    "boss_serpente_cosmica",
    "soldado_lanceiro",
    "soldado_mago",
]

FASE2_CFG = {
    "monster_f2_colosso_dourado": dict(target_tris=22000, min_voxel=0.0032, voxel_mul=1.32, rad_mul=2.25, rad_min=1.65, rad_max=3.80, snap_w=0.68, adaptivity=0.025, threshold=0.23),
    "monster_f2_general_carapaca": dict(target_tris=22000, min_voxel=0.0032, voxel_mul=1.32, rad_mul=2.25, rad_min=1.65, rad_max=3.80, snap_w=0.68, adaptivity=0.025, threshold=0.23),
    "monster_f2_guerreiro_arvore": dict(target_tris=22000, min_voxel=0.0032, voxel_mul=1.35, rad_mul=2.30, rad_min=1.70, rad_max=3.90, snap_w=0.65, adaptivity=0.025, threshold=0.23),
    "monster_f2_mago_arvore": dict(target_tris=22000, min_voxel=0.0032, voxel_mul=1.35, rad_mul=2.30, rad_min=1.70, rad_max=3.90, snap_w=0.65, adaptivity=0.025, threshold=0.23),
    "monster_f2_robo_sentinela": dict(target_tris=22000, min_voxel=0.0032, voxel_mul=1.32, rad_mul=2.25, rad_min=1.65, rad_max=3.80, snap_w=0.70, adaptivity=0.020, threshold=0.23),
    "monster_f2_soldado_serpente": dict(target_tris=22000, min_voxel=0.0032, voxel_mul=1.35, rad_mul=2.35, rad_min=1.70, rad_max=4.00, snap_w=0.65, adaptivity=0.025, threshold=0.23),
}
DEFAULT_CFG = dict(target_tris=22000, min_voxel=0.0032, voxel_mul=1.34, rad_mul=2.25, rad_min=1.65, rad_max=3.90, snap_w=0.68, adaptivity=0.025, threshold=0.23)

RAY_DIRS = [
    Vector((1.0, 0.031, 0.017)).normalized(),
    Vector((-1.0, 0.023, -0.029)).normalized(),
    Vector((0.019, 1.0, -0.037)).normalized(),
    Vector((-0.027, -1.0, 0.013)).normalized(),
    Vector((0.033, -0.015, 1.0)).normalized(),
    Vector((-0.021, 0.027, -1.0)).normalized(),
]


def parse_args():
    argv = sys.argv
    argv = argv[argv.index("--") + 1:] if "--" in argv else []
    p = argparse.ArgumentParser()
    p.add_argument("--only", nargs="*", default=None, help="Specific asset stems")
    p.add_argument("--group", choices=["all", "fase2", "vaelmora"], default="all")
    p.add_argument("--skip-render", action="store_true")
    p.add_argument("--render-only", action="store_true")
    p.add_argument("--verify-only", action="store_true")
    return p.parse_args(argv)


def collect_all_guids() -> set:
    used = set()
    for root, _, files in os.walk(ASSETS_DIR):
        for fn in files:
            if not fn.endswith(".meta"):
                continue
            try:
                txt = open(os.path.join(root, fn), errors="replace").read(512)
                m = RE_GUID.search(txt)
                if m:
                    used.add(m.group(1))
            except OSError:
                pass
    return used


def alloc_unique_guid(rel_path: str, used_guids: set) -> str:
    salt = 0
    while True:
        key = rel_path if salt == 0 else f"{rel_path}#{salt}"
        g = hashlib.md5(key.encode("utf-8")).hexdigest()
        if g not in used_guids:
            used_guids.add(g)
            return g
        salt += 1


def ensure_folder_with_meta(folder_path: str, used_guids: set):
    os.makedirs(folder_path, exist_ok=True)
    meta_path = folder_path.rstrip("/\\") + ".meta"
    if not os.path.exists(meta_path):
        rel = os.path.relpath(folder_path, REPO_ROOT).replace("\\", "/")
        f_guid = alloc_unique_guid(rel, used_guids)
        with open(meta_path, "w", encoding="utf-8", newline="\n") as f:
            f.write(
                "fileFormatVersion: 2\n"
                f"guid: {f_guid}\n"
                "folderAsset: yes\n"
                "DefaultImporter:\n"
                "  externalObjects: {}\n"
                "  userData: \n"
                "  assetBundleName: \n"
                "  assetBundleVariant: \n"
            )
        print(f"  [META] created folder meta {meta_path} ({f_guid})")


def backup_fase2(name: str) -> str:
    os.makedirs(FASE2_BACKUP_DIR, exist_ok=True)
    fbx_src = os.path.join(FASE2_MODELS_DIR, f"{name}.fbx")
    fbx_bak = os.path.join(FASE2_BACKUP_DIR, f"{name}.fbx")
    if not os.path.exists(fbx_bak):
        shutil.copy2(fbx_src, fbx_bak)
    for suf in ("_albedo.png", "_normal.png", "_metallic_smoothness.png"):
        ts = os.path.join(FASE2_TEXTURES_DIR, f"{name}{suf}")
        tb = os.path.join(FASE2_BACKUP_DIR, f"{name}{suf}")
        if os.path.exists(ts) and not os.path.exists(tb):
            shutil.copy2(ts, tb)
    return fbx_bak


def backup_vaelmora(name: str) -> str:
    os.makedirs(VAELMORA_BACKUP_DIR, exist_ok=True)
    fbx_src = os.path.join(VAELMORA_MODELS_DIR, f"{name}.fbx")
    fbx_bak = os.path.join(VAELMORA_BACKUP_DIR, f"{name}.fbx")
    if not os.path.exists(fbx_bak):
        shutil.copy2(fbx_src, fbx_bak)
    return fbx_bak


def get_face_islands(bm):
    bm.faces.ensure_lookup_table()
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
    return islands


def signed_volume_of_faces(faces) -> float:
    vol = 0.0
    for f in faces:
        vs = f.verts
        if len(vs) < 3:
            continue
        p0 = vs[0].co
        for i in range(1, len(vs) - 1):
            p1 = vs[i].co
            p2 = vs[i + 1].co
            vol += p0.dot(p1.cross(p2))
    return vol / 6.0


def count_ray_crossings(bvh: BVHTree, origin: Vector, direction: Vector, max_dist: float = 1000.0, max_hits: int = 64) -> int:
    hits = 0
    eps = 1e-4
    cur = origin + direction * eps
    for _ in range(max_hits):
        loc, _, _, _ = bvh.ray_cast(cur, direction, max_dist)
        if loc is None:
            break
        hits += 1
        cur = loc + direction * eps
    return hits


def strip_inner_vdb_shells_and_confetti(bm, min_speck_faces: int = 40):
    """Strip hollow inner VDB shells (odd-raycast test vs largest island BVH) and micro-specks."""
    islands = get_face_islands(bm)
    if not islands:
        return 0, 0

    outer = islands[0]
    outer_vert_map = {}
    outer_verts = []
    outer_polys = []
    for f in outer:
        poly = []
        for v in f.verts:
            idx = outer_vert_map.get(v.index)
            if idx is None:
                idx = len(outer_verts)
                outer_vert_map[v.index] = idx
                outer_verts.append(v.co.copy())
            poly.append(idx)
        outer_polys.append(poly)
    outer_bvh = BVHTree.FromPolygons(outer_verts, outer_polys)

    # Diagonal scale for ray epsilon
    xs = [p.x for p in outer_verts]
    ys = [p.y for p in outer_verts]
    zs = [p.z for p in outer_verts]
    diag = math.sqrt((max(xs) - min(xs)) ** 2 + (max(ys) - min(ys)) ** 2 + (max(zs) - min(zs)) ** 2)
    max_d = max(10.0, diag * 4.0)

    to_del = []
    speck_faces = 0
    inner_shell_faces = 0
    inner_shell_count = 0

    for isl in islands[1:]:
        if len(isl) < min_speck_faces:
            to_del.extend(isl)
            speck_faces += len(isl)
            continue
        # Collect unique vertices of this island and sample up to 24 evenly spaced
        iv_dict = {}
        for f in isl:
            for v in f.verts:
                iv_dict[v.index] = v.co
        pts = list(iv_dict.values())
        step = max(1, len(pts) // 24)
        sample_pts = pts[::step][:24]

        odd_votes = 0
        total_rays = 0
        for p in sample_pts:
            pt_odd = 0
            for d in RAY_DIRS:
                cnt = count_ray_crossings(outer_bvh, p, d, max_dist=max_d)
                total_rays += 1
                if cnt % 2 == 1:
                    pt_odd += 1
            odd_votes += pt_odd
        odd_ratio = odd_votes / max(1, total_rays)
        if odd_ratio > 0.5:
            to_del.extend(isl)
            inner_shell_faces += len(isl)
            inner_shell_count += 1
            print(f"  [SHELL] stripped hollow inner shell: faces={len(isl)} odd_ray_ratio={odd_ratio:.2f}")
        else:
            print(f"  [SHELL] kept outer accessory island: faces={len(isl)} odd_ray_ratio={odd_ratio:.2f}")

    if to_del:
        bmesh.ops.delete(bm, geom=to_del, context="FACES")
    loose_v = [v for v in bm.verts if len(v.link_faces) == 0]
    if loose_v:
        bmesh.ops.delete(bm, geom=loose_v, context="VERTS")
    loose_e = [e for e in bm.edges if len(e.link_faces) == 0]
    if loose_e:
        bmesh.ops.delete(bm, geom=loose_e, context="EDGES")

    # Recalc normals and explicitly enforce positive signed volume on every closed island
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    for isl in get_face_islands(bm):
        has_bnd = any(e.is_boundary for f in isl for e in f.edges)
        sv = signed_volume_of_faces(isl)
        if not has_bnd and sv < 0.0:
            bmesh.ops.reverse_faces(bm, faces=isl)
            print(f"  [NORM] flipped closed island ({len(isl)} faces) from signed_vol={sv:.5f} to >0")
    bm.normal_update()
    print(f"  [CLEAN] stripped inner_shells={inner_shell_count} ({inner_shell_faces} faces), specks={speck_faces} faces")
    return inner_shell_faces, speck_faces


def measure_ray_inward_pct(me, max_samples: int = 400) -> float:
    bm = bmesh.new()
    bm.from_mesh(me)
    bm.faces.ensure_lookup_table()
    if len(bm.faces) == 0:
        bm.free()
        return 0.0
    bvh = BVHTree.FromBMesh(bm)
    step = max(1, len(bm.faces) // max_samples)
    faces = list(bm.faces)[::step]
    inward = 0
    tested = 0
    for f in faces:
        n = f.normal
        if n.length < 1e-6:
            continue
        tested += 1
        c = f.calc_center_median()
        if count_ray_crossings(bvh, c, n.normalized(), max_dist=500.0, max_hits=32) % 2 == 1:
            inward += 1
    bm.free()
    return 100.0 * inward / max(1, tested)


def compute_tri_tangent_frame(p0, p1, p2, uv0, uv1, uv2):
    e1 = p1 - p0
    e2 = p2 - p0
    du1 = uv1[0] - uv0[0]
    dv1 = uv1[1] - uv0[1]
    du2 = uv2[0] - uv0[0]
    dv2 = uv2[1] - uv0[1]
    n = np.cross(e1, e2)
    nl = np.linalg.norm(n)
    n = n / nl if nl > 1e-10 else np.array([0.0, 0.0, 1.0], dtype=np.float32)

    det = du1 * dv2 - du2 * dv1
    if abs(det) > 1e-10:
        inv = 1.0 / det
        t = (e1 * dv2 - e2 * dv1) * inv
        b = (e2 * du1 - e1 * du2) * inv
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

    group_names = [vg.name for vg in mesh_obj.vertex_groups]
    weights = [[] for _ in range(n_verts)]
    for vi, v in enumerate(me.vertices):
        if v.groups:
            weights[vi] = [(g.group, float(g.weight)) for g in v.groups if g.weight > 1e-5]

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

    return P, group_names, weights, orig_bvh, tri_verts, tri_uvs, tri_T, tri_B, tri_N


def build_vdb_reconstructed_mesh(P: np.ndarray, tree_P: cKDTree, tri_verts: np.ndarray, orig_bvh: BVHTree, cfg: dict):
    dists, _ = tree_P.query(P, k=9, workers=-1)
    base_sp = float(np.median(dists[:, 8].astype(np.float32)))

    # Sample interiors of intact triangles densely so flat faces stay solid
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
        b_arr = np.asarray(bary, dtype=np.float32)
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

    pc_me = bpy.data.meshes.new("TempPC")
    pc_me.vertices.add(len(P_vdb))
    pc_me.vertices.foreach_set("co", P_vdb.ravel())
    attr = pc_me.attributes.new(name="vdb_rad", type="FLOAT", domain="POINT")
    attr.data.foreach_set("value", rad)
    pc_me.update()

    pc_obj = bpy.data.objects.new("TempPCObj", pc_me)
    bpy.context.scene.collection.objects.link(pc_obj)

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
    bpy.data.node_groups.remove(ng)

    sm1 = recon_obj.modifiers.new("Smooth1", "SMOOTH")
    sm1.factor = 0.35
    sm1.iterations = 3
    bpy.ops.object.modifier_apply(modifier=sm1.name)

    # Smart hybrid snap back onto original triangle surface / point cloud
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
    print(f"  [SNAP] BVH hits={bvh_hits}/{len(Q)} ({100.0 * bvh_hits / max(1, len(Q)):.1f}%)")

    delta = (P_target - Q) * cfg["snap_w"]
    dlen = np.linalg.norm(delta, axis=1, keepdims=True)
    max_d = base_sp * 1.45
    delta = np.where(dlen > max_d, delta * (max_d / np.maximum(dlen, 1e-8)), delta)
    Q_new = (Q + delta).astype(np.float32)
    recon_me.vertices.foreach_set("co", Q_new.ravel())
    recon_me.update()

    sm2 = recon_obj.modifiers.new("Smooth2", "SMOOTH")
    sm2.factor = 0.18
    sm2.iterations = 1
    bpy.ops.object.modifier_apply(modifier=sm2.name)

    # VDB v5: strip hollow inner VDB shells AND micro-specks (< 40 faces) BEFORE decimation
    bm = bmesh.new()
    bm.from_mesh(recon_me)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
    strip_inner_vdb_shells_and_confetti(bm, min_speck_faces=40)
    bm.to_mesh(recon_me)
    bm.free()
    recon_me.update()

    # Decimate cleanly to target triangle budget (all spent on visible outer shell!)
    recon_me.calc_loop_triangles()
    cur_tris = len(recon_me.loop_triangles)
    target_tris = cfg["target_tris"]
    if cur_tris > target_tris:
        dec = recon_obj.modifiers.new("Decimate", "DECIMATE")
        dec.decimate_type = "COLLAPSE"
        dec.ratio = max(0.005, min(1.0, target_tris / float(cur_tris)))
        dec.use_collapse_triangulate = True
        bpy.ops.object.modifier_apply(modifier=dec.name)

    # Post-decimate polish: weld, dissolve degenerate, triangulate, strip specks (< 15 faces), enforce outward normals
    bm = bmesh.new()
    bm.from_mesh(recon_me)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=2e-5)
    bmesh.ops.dissolve_degenerate(bm, dist=1e-4, edges=bm.edges)
    bmesh.ops.triangulate(bm, faces=bm.faces)
    to_del = []
    for isl in get_face_islands(bm):
        if len(isl) < 40:
            to_del.extend(isl)
    if to_del:
        bmesh.ops.delete(bm, geom=to_del, context="FACES")
    loose_v = [v for v in bm.verts if len(v.link_faces) == 0]
    if loose_v:
        bmesh.ops.delete(bm, geom=loose_v, context="VERTS")
    loose_e = [e for e in bm.edges if len(e.link_faces) == 0]
    if loose_e:
        bmesh.ops.delete(bm, geom=loose_e, context="EDGES")
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    for isl in get_face_islands(bm):
        has_bnd = any(e.is_boundary for f in isl for e in f.edges)
        sv = signed_volume_of_faces(isl)
        if not has_bnd and sv < 0.0:
            bmesh.ops.reverse_faces(bm, faces=isl)
    bnd_e = sum(1 for e in bm.edges if e.is_boundary)
    tot_e = len(bm.edges)
    tot_v = len(bm.verts)
    tot_f = len(bm.faces)
    outer_sv = signed_volume_of_faces(get_face_islands(bm)[0]) if tot_f > 0 else 0.0
    bm.to_mesh(recon_me)
    bm.free()

    recon_me.polygons.foreach_set("use_smooth", np.ones(len(recon_me.polygons), dtype=bool))
    recon_me.update()
    rin = measure_ray_inward_pct(recon_me, max_samples=300)
    print(
        f"  [RECON] final: verts={tot_v} tris={tot_f} bnd_e={bnd_e}/{tot_e} "
        f"({100.0 * bnd_e / max(1, tot_e):.2f}%) signed_vol={outer_sv:.4f} ray_in={rin:.1f}%"
    )
    return recon_obj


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


def dilate_buffer(img: np.ndarray, mask: np.ndarray) -> np.ndarray:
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
    print(f"  [BAKE] rasterized {n_cov}/{res * res} ({100.0 * n_cov / (res * res):.1f}%) texels")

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

    matched_uv = (
        bw0[:, None] * tri_uvs[hit_fidx, 0, :]
        + bw1[:, None] * tri_uvs[hit_fidx, 1, :]
        + bw2[:, None] * tri_uvs[hit_fidx, 2, :]
    )

    alb_orig = np.asarray(Image.open(os.path.join(FASE2_BACKUP_DIR, f"{name}_albedo.png")).convert("RGB"), dtype=np.float32)
    nrm_orig = np.asarray(Image.open(os.path.join(FASE2_BACKUP_DIR, f"{name}_normal.png")).convert("RGB"), dtype=np.float32)
    ms_orig = np.asarray(Image.open(os.path.join(FASE2_BACKUP_DIR, f"{name}_metallic_smoothness.png")).convert("RGBA"), dtype=np.float32)

    alb_new = np.zeros((res, res, 3), dtype=np.float32)
    alb_new[covered] = bilinear_sample(alb_orig, matched_uv)
    alb_new = dilate_buffer(alb_new, covered)
    Image.fromarray(np.clip(alb_new, 0, 255).astype(np.uint8), mode="RGB").save(
        os.path.join(FASE2_TEXTURES_DIR, f"{name}_albedo.png"), format="PNG"
    )

    ms_new = np.zeros((res, res, 4), dtype=np.float32)
    ms_new[covered] = bilinear_sample(ms_orig, matched_uv)
    ms_new = dilate_buffer(ms_new, covered)
    Image.fromarray(np.clip(ms_new, 0, 255).astype(np.uint8), mode="RGBA").save(
        os.path.join(FASE2_TEXTURES_DIR, f"{name}_metallic_smoothness.png"), format="PNG"
    )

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
    n_obj /= np.maximum(np.linalg.norm(n_obj, axis=1, keepdims=True), 1e-6)
    n_obj = n_obj * 0.65 + Nn * 0.35
    n_obj /= np.maximum(np.linalg.norm(n_obj, axis=1, keepdims=True), 1e-6)

    nx = np.sum(n_obj * Tn, axis=1)
    ny = np.sum(n_obj * Bn, axis=1)
    nz = np.maximum(np.sum(n_obj * Nn, axis=1), 0.45)
    nt_new = np.stack([nx, ny, nz], axis=1)
    nt_new /= np.maximum(np.linalg.norm(nt_new, axis=1, keepdims=True), 1e-6)

    nrm_new = np.zeros((res, res, 3), dtype=np.float32)
    nrm_new[:, :, 0] = 128.0
    nrm_new[:, :, 1] = 128.0
    nrm_new[:, :, 2] = 255.0
    nrm_new[covered] = (nt_new * 0.5 + 0.5) * 255.0
    nrm_new = dilate_buffer(nrm_new, covered)
    Image.fromarray(np.clip(nrm_new, 0, 255).astype(np.uint8), mode="RGB").save(
        os.path.join(FASE2_TEXTURES_DIR, f"{name}_normal.png"), format="PNG"
    )
    print(f"  [BAKE] saved 3x {res}x{res} PBR PNGs in {time.time() - t0:.1f}s")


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


def create_urp_mat_and_remap_fase2(name: str, used_guids: set):
    ensure_folder_with_meta(FASE2_MATERIALS_DIR, used_guids)

    alb_meta = os.path.join(FASE2_TEXTURES_DIR, f"{name}_albedo.png.meta")
    nrm_meta = os.path.join(FASE2_TEXTURES_DIR, f"{name}_normal.png.meta")
    ms_meta = os.path.join(FASE2_TEXTURES_DIR, f"{name}_metallic_smoothness.png.meta")
    alb_g = RE_GUID.search(open(alb_meta).read()).group(1)
    nrm_g = RE_GUID.search(open(nrm_meta).read()).group(1)
    ms_g = RE_GUID.search(open(ms_meta).read()).group(1)

    mat_name = f"Mat_{name}"
    mat_path = os.path.join(FASE2_MATERIALS_DIR, f"{mat_name}.mat")
    mat_meta = mat_path + ".meta"

    if os.path.exists(mat_meta):
        mat_guid = RE_GUID.search(open(mat_meta).read()).group(1)
    else:
        rel = os.path.relpath(mat_path, REPO_ROOT).replace("\\", "/")
        mat_guid = alloc_unique_guid(rel, used_guids)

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

    fbx_meta = os.path.join(FASE2_MODELS_DIR, f"{name}.fbx.meta")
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


def repair_fase2_one(name: str, used_guids: set):
    t_start = time.time()
    print(f"\n==================== FASE2: {name} ====================")
    cfg = FASE2_CFG.get(name, DEFAULT_CFG)
    fbx_bak = backup_fase2(name)
    fbx_out = os.path.join(FASE2_MODELS_DIR, f"{name}.fbx")

    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=fbx_bak)

    arm = next((o for o in bpy.data.objects if o.type == "ARMATURE"), None)
    orig_mesh_obj = next((o for o in bpy.data.objects if o.type == "MESH"), None)
    if arm is None or orig_mesh_obj is None:
        raise RuntimeError(f"Missing Armature or Mesh in {name}")

    orig_mesh_name = orig_mesh_obj.name
    orig_mesh_data_name = orig_mesh_obj.data.name
    orig_actions_count = len(bpy.data.actions)
    orig_bones_count = len(arm.data.bones)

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

    orig_P_arr, group_names, orig_weights, orig_bvh, tri_verts, tri_uvs, tri_T, tri_B, tri_N = extract_original_data(orig_mesh_obj)
    orig_size = orig_P_arr.max(axis=0) - orig_P_arr.min(axis=0)
    tree_P = cKDTree(orig_P_arr)

    recon_obj = build_vdb_reconstructed_mesh(orig_P_arr, tree_P, tri_verts, orig_bvh, cfg)
    smart_uv_unwrap(recon_obj)
    rebake_pbr_textures(name, recon_obj, orig_bvh, tri_verts, tri_uvs, tri_T, tri_B, tri_N, res=1024)
    transfer_skin_weights(recon_obj, tree_P, group_names, orig_weights)

    recon_obj.parent = arm
    recon_obj.matrix_parent_inverse = orig_mesh_obj.matrix_parent_inverse.copy()
    recon_obj.matrix_world = orig_mesh_obj.matrix_world.copy()

    # Clear old materials from mesh AND bpy.data.materials BEFORE creating Mat_<stem> (ZERO .001!)
    orig_mesh_obj.data.materials.clear()
    recon_obj.data.materials.clear()
    for old_mat in list(bpy.data.materials):
        bpy.data.materials.remove(old_mat, do_unlink=True)

    mat_name = f"Mat_{name}"
    mat = bpy.data.materials.new(name=mat_name)
    assert mat.name == mat_name, f"Material name collision: got {mat.name}, expected {mat_name}"
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    alb_tex = nt.nodes.new("ShaderNodeTexImage")
    alb_tex.image = bpy.data.images.load(os.path.join(FASE2_TEXTURES_DIR, f"{name}_albedo.png"), check_existing=True)
    alb_tex.image.colorspace_settings.name = "sRGB"
    nt.links.new(alb_tex.outputs["Color"], bsdf.inputs["Base Color"])
    nrm_tex = nt.nodes.new("ShaderNodeTexImage")
    nrm_tex.image = bpy.data.images.load(os.path.join(FASE2_TEXTURES_DIR, f"{name}_normal.png"), check_existing=True)
    nrm_tex.image.colorspace_settings.name = "Non-Color"
    nm_node = nt.nodes.new("ShaderNodeNormalMap")
    nt.links.new(nrm_tex.outputs["Color"], nm_node.inputs["Color"])
    nt.links.new(nm_node.outputs["Normal"], bsdf.inputs["Normal"])
    recon_obj.data.materials.append(mat)

    amod = recon_obj.modifiers.new(arm.name, "ARMATURE")
    amod.object = arm

    old_data = orig_mesh_obj.data
    bpy.data.objects.remove(orig_mesh_obj, do_unlink=True)
    if old_data.users == 0:
        bpy.data.meshes.remove(old_data)
    recon_obj.name = orig_mesh_name
    recon_obj.data.name = orig_mesh_data_name

    if not arm.animation_data:
        arm.animation_data_create()
    arm.animation_data.action = None
    for trk in list(arm.animation_data.nla_tracks):
        arm.animation_data.nla_tracks.remove(trk)
    for act in sorted(bpy.data.actions, key=lambda a: a.name):
        trk = arm.animation_data.nla_tracks.new()
        trk.name = act.name
        strip = trk.strips.new(act.name, int(round(act.frame_range[0])), act)
        strip.name = act.name
        trk.mute = False

    bpy.ops.export_scene.fbx(
        filepath=fbx_out,
        use_selection=False,
        object_types={"ARMATURE", "MESH"},
        apply_scale_options="FBX_SCALE_NONE",
        bake_space_transform=False,
        add_leaf_bones=False,
        use_armature_deform_only=False,
        bake_anim=True,
        bake_anim_use_all_actions=False,
        bake_anim_use_nla_strips=True,
        bake_anim_force_startend_keying=True,
        bake_anim_simplify_factor=0.0,
        mesh_smooth_type="FACE",
        path_mode="AUTO",
    )

    create_urp_mat_and_remap_fase2(name, used_guids)
    fbx_kb = os.path.getsize(fbx_out) / 1024.0
    print(f"  [EXPORT] {name}.fbx size={fbx_kb:.1f} KB (bones={orig_bones_count}, acts={orig_actions_count}, elapsed={time.time() - t_start:.1f}s)")
    if fbx_kb > 4500:
        print(f"  [WARN] {name}.fbx exceeds 4.5 MB ({fbx_kb:.1f} KB)!")


def ensure_weighted_verts(mesh_obj):
    me = mesh_obj.data
    n_verts = len(me.vertices)
    if n_verts == 0 or len(mesh_obj.vertex_groups) == 0:
        return 0
    unweighted_idx = [
        vi for vi, v in enumerate(me.vertices)
        if len(v.groups) == 0 or sum(g.weight for g in v.groups) < 1e-3
    ]
    if not unweighted_idx:
        return 0
    weighted_idx = [
        vi for vi, v in enumerate(me.vertices)
        if len(v.groups) > 0 and sum(g.weight for g in v.groups) >= 1e-3
    ]
    if not weighted_idx:
        return len(unweighted_idx)
    P = np.empty(n_verts * 3, dtype=np.float32)
    me.vertices.foreach_get("co", P)
    P = P.reshape((-1, 3))
    w_pts = P[weighted_idx]
    tree = cKDTree(w_pts)
    dists, idxs = tree.query(P[unweighted_idx], k=min(4, len(weighted_idx)), workers=-1)
    if dists.ndim == 1:
        dists = dists[:, None]
        idxs = idxs[:, None]
    for i, vi in enumerate(unweighted_idx):
        accum = {}
        inv_w = 1.0 / np.maximum(dists[i], 1e-5)
        for j in range(idxs.shape[1]):
            src_vi = weighted_idx[int(idxs[i, j])]
            w_scale = float(inv_w[j])
            for g in me.vertices[src_vi].groups:
                if g.weight > 1e-5:
                    accum[g.group] = accum.get(g.group, 0.0) + float(g.weight) * w_scale
        top4 = sorted(accum.items(), key=lambda kv: kv[1], reverse=True)[:4]
        s = sum(w for _, w in top4)
        for g_idx, w in top4:
            mesh_obj.vertex_groups[g_idx].add([vi], w / s, "REPLACE")
    return len(unweighted_idx)


def clean_vaelmora_mesh_bmesh(bm):
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=2e-4)
    islands = get_face_islands(bm)
    to_del = []
    del_islands = 0
    for isl in islands[1:]:
        if len(isl) < 8:
            to_del.extend(isl)
            del_islands += 1
    if to_del:
        bmesh.ops.delete(bm, geom=to_del, context="FACES")
    bm.edges.ensure_lookup_table()
    bnd_edges = [e for e in bm.edges if e.is_boundary]
    filled = 0
    if bnd_edges:
        res = bmesh.ops.holes_fill(bm, edges=bnd_edges, sides=8)
        filled = len(res.get("faces", []))
    loose_v = [v for v in bm.verts if len(v.link_faces) == 0]
    if loose_v:
        bmesh.ops.delete(bm, geom=loose_v, context="VERTS")
    loose_e = [e for e in bm.edges if len(e.link_faces) == 0]
    if loose_e:
        bmesh.ops.delete(bm, geom=loose_e, context="EDGES")
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return del_islands, len(to_del), filled


def repair_vaelmora_one(name: str):
    t_start = time.time()
    print(f"\n==================== VAELMORA: {name} ====================")
    fbx_bak = backup_vaelmora(name)
    fbx_out = os.path.join(VAELMORA_MODELS_DIR, f"{name}.fbx")

    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=fbx_bak)

    arm = next((o for o in bpy.data.objects if o.type == "ARMATURE"), None)
    meshes = sorted([o for o in bpy.data.objects if o.type == "MESH"], key=lambda o: o.name)
    if arm is None or not meshes:
        raise RuntimeError(f"Missing Armature or Meshes in {name}")

    orig_actions_count = len(bpy.data.actions)
    orig_bones_count = len(arm.data.bones)

    # Clear active actions & reset rest pose
    if arm.animation_data:
        arm.animation_data.action = None
    for pb in arm.pose.bones:
        pb.matrix_basis.identity()

    # Strip duplicated <rig>| prefix from armature actions so Blender exports <rig>|<clip>
    # matching VaelMora/Bosses/*.fbx.meta takeName! Leave Key* shape-key actions intact!
    rig_prefix = f"{arm.name}|"
    for act in bpy.data.actions:
        if act.name.startswith("Key"):
            act.use_fake_user = True
            continue
        an = act.name
        while an.startswith(rig_prefix):
            an = an[len(rig_prefix):]
        if "|" in an and an.startswith(arm.name):
            an = an.split("|")[-1].strip()
        if an and an != act.name and an not in bpy.data.actions:
            act.name = an
        act.use_fake_user = True

    for m in meshes:
        me = m.data
        sk = me.shape_keys
        if sk and sk.animation_data:
            sk.animation_data.action = None
        if m.animation_data:
            m.animation_data.action = None

    bpy.context.view_layer.update()

    for m in meshes:
        me = m.data
        has_sk = me.shape_keys is not None and len(me.shape_keys.key_blocks) > 0
        if has_sk:
            # Edit-mode bmesh preserves ALL shape keys (Basis, Squash, Stretch, Inflate) cleanly!
            bpy.ops.object.select_all(action="DESELECT")
            m.select_set(True)
            bpy.context.view_layer.objects.active = m
            m.active_shape_key_index = 0
            bpy.ops.object.mode_set(mode="EDIT")
            bm = bmesh.from_edit_mesh(me)
            di, df, hf = clean_vaelmora_mesh_bmesh(bm)
            bmesh.update_edit_mesh(me)
            bpy.ops.object.mode_set(mode="OBJECT")
        else:
            bm = bmesh.new()
            bm.from_mesh(me)
            di, df, hf = clean_vaelmora_mesh_bmesh(bm)
            bm.to_mesh(me)
            bm.free()

        me.polygons.foreach_set("use_smooth", np.ones(len(me.polygons), dtype=bool))
        me.update()
        reweighted = ensure_weighted_verts(m)
        sk_names = [kb.name for kb in me.shape_keys.key_blocks] if me.shape_keys else []
        print(
            f"  [CLEAN] {m.name}: del_islands={di} ({df} faces), holes_filled={hf}, "
            f"reweighted={reweighted}, shape_keys={sk_names}"
        )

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
    fbx_kb = os.path.getsize(fbx_out) / 1024.0
    print(f"  [EXPORT] {name}.fbx size={fbx_kb:.1f} KB (bones={orig_bones_count}, acts={orig_actions_count}, elapsed={time.time() - t_start:.1f}s)")


def parse_meta_external_mats(fbx_meta_path: str):
    if not os.path.exists(fbx_meta_path):
        return []
    txt = open(fbx_meta_path, "r", encoding="utf-8", errors="replace").read()
    m = re.search(r"  externalObjects:\n((?:  - .*\n|    .*\n)*)", txt)
    if not m:
        return []
    return re.findall(r"      name: (.+)\n", m.group(1))


def parse_meta_takenames(fbx_meta_path: str):
    if not os.path.exists(fbx_meta_path):
        return []
    txt = open(fbx_meta_path, "r", encoding="utf-8", errors="replace").read()
    return re.findall(r"takeName:\s*(.+)", txt)


def verify_one_fbx(group: str, name: str):
    if group == "fase2":
        fbx_path = os.path.join(FASE2_MODELS_DIR, f"{name}.fbx")
    else:
        fbx_path = os.path.join(VAELMORA_MODELS_DIR, f"{name}.fbx")
    fbx_meta = fbx_path + ".meta"
    meta_mats = parse_meta_external_mats(fbx_meta)
    meta_takes = parse_meta_takenames(fbx_meta)

    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=fbx_path)

    arms = [o for o in bpy.data.objects if o.type == "ARMATURE"]
    meshes = sorted([o for o in bpy.data.objects if o.type == "MESH"], key=lambda o: o.name)
    bones = sum(len(a.data.bones) for a in arms)
    acts = len(bpy.data.actions)
    size_kb = os.path.getsize(fbx_path) / 1024.0

    # Check meta takes matched (comparing trailing clip name)
    fbx_clips = set()
    for act in bpy.data.actions:
        if not act.name.startswith("Key"):
            fbx_clips.add(act.name.split("|")[-1].strip())
    missing_takes = [t for t in meta_takes if t.split("|")[-1].strip() not in fbx_clips]

    mesh_reports = []
    for m in meshes:
        me = m.data
        bm = bmesh.new()
        bm.from_mesh(me)
        bm.edges.ensure_lookup_table()
        bm.faces.ensure_lookup_table()
        nv, nf, ne = len(bm.verts), len(bm.faces), len(bm.edges)
        be = sum(1 for e in bm.edges if e.is_boundary)
        islands = get_face_islands(bm)
        s1 = sum(1 for isl in islands if len(isl) == 1)
        lt8 = sum(1 for isl in islands if len(isl) < 8)
        lv = sum(1 for v in bm.verts if len(v.link_faces) == 0)
        bm.free()
        unw = sum(1 for v in me.vertices if len(v.groups) == 0 or sum(g.weight for g in v.groups) < 1e-3)
        rin = measure_ray_inward_pct(me, max_samples=300)
        fbx_mats = [mat.name if mat else None for mat in me.materials]
        sk_cnt = len(me.shape_keys.key_blocks) if me.shape_keys else 0
        rec = dict(
            mesh=m.name,
            verts=nv,
            faces=nf,
            bnd_pct=round(100.0 * be / max(1, ne), 2),
            islands=len(islands),
            single_f=s1,
            lt8=lt8,
            loose_v=lv,
            ray_inward_pct=round(rin, 2),
            unweighted=unw,
            uvs=len(me.uv_layers),
            shape_keys=sk_cnt,
            fbx_mats=fbx_mats,
        )
        mesh_reports.append(rec)
        print(
            f"[VERIFY] {group}/{name} :: {m.name} | v={nv} f={nf} bnd={rec['bnd_pct']}% "
            f"isl={len(islands)} s1={s1} lt8={lt8} lv={lv} rin={rec['ray_inward_pct']}% "
            f"unw={unw} sk={sk_cnt} bones={bones} acts={acts} "
            f"fbx_mats={fbx_mats} meta_mats={meta_mats} size_kb={size_kb:.0f}"
        )
    if missing_takes:
        print(f"  [WARN] missing meta takes on {name}: {missing_takes}")
    return dict(
        group=group,
        name=name,
        size_kb=round(size_kb, 1),
        bones=bones,
        actions=acts,
        meta_mats=meta_mats,
        missing_takes=missing_takes,
        meshes=mesh_reports,
    )


def build_unity_culled_material(mat_name: str, albedo_path: str):
    mat = bpy.data.materials.new(name=mat_name)
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()

    out = nt.nodes.new("ShaderNodeOutputMaterial")
    mix = nt.nodes.new("ShaderNodeMixShader")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.inputs["Roughness"].default_value = 0.55
    bsdf.inputs["Metallic"].default_value = 0.15
    transp = nt.nodes.new("ShaderNodeBsdfTransparent")
    geom = nt.nodes.new("ShaderNodeNewGeometry")

    if albedo_path and os.path.exists(albedo_path):
        tex = nt.nodes.new("ShaderNodeTexImage")
        img = bpy.data.images.load(albedo_path, check_existing=True)
        img.colorspace_settings.name = "sRGB"
        tex.image = img
        nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    else:
        bsdf.inputs["Base Color"].default_value = (0.7, 0.72, 0.75, 1.0)

    # Exact Unity backface culling: Front=Principled, Back=Transparent
    nt.links.new(geom.outputs["Backfacing"], mix.inputs["Fac"])
    nt.links.new(bsdf.outputs["BSDF"], mix.inputs[1])
    nt.links.new(transp.outputs["BSDF"], mix.inputs[2])
    nt.links.new(mix.outputs["Shader"], out.inputs["Surface"])
    return mat


def render_tile(group: str, name: str, out_png: str, res: int = 448):
    if group == "fase2":
        fbx_path = os.path.join(FASE2_MODELS_DIR, f"{name}.fbx")
        alb_path = os.path.join(FASE2_TEXTURES_DIR, f"{name}_albedo.png")
    else:
        fbx_path = os.path.join(VAELMORA_MODELS_DIR, f"{name}.fbx")
        alb_path = os.path.join(VAELMORA_TEXTURES_DIR, f"{name}_albedo.png")

    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=fbx_path)

    # Reset arms to rest pose
    for a in [o for o in bpy.data.objects if o.type == "ARMATURE"]:
        if a.animation_data:
            a.animation_data.action = None
        for pb in a.pose.bones:
            pb.matrix_basis.identity()

    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    # Keep only LOD0 for VaelMora/Bosses
    if group == "vaelmora":
        lod0 = [o for o in meshes if "LOD0" in o.name]
        for o in meshes:
            if o not in lod0:
                o.hide_render = True
                o.hide_viewport = True
        render_meshes = lod0 if lod0 else meshes
    else:
        render_meshes = meshes

    bpy.context.view_layer.update()

    # Apply Unity backface-culled real-albedo material
    qa_mat = build_unity_culled_material(f"QA_{name}", alb_path)
    min_co = Vector((1e9, 1e9, 1e9))
    max_co = Vector((-1e9, -1e9, -1e9))
    for o in render_meshes:
        o.data.materials.clear()
        o.data.materials.append(qa_mat)
        for corner in o.bound_box:
            wc = o.matrix_world @ Vector(corner)
            min_co.x = min(min_co.x, wc.x)
            min_co.y = min(min_co.y, wc.y)
            min_co.z = min(min_co.z, wc.z)
            max_co.x = max(max_co.x, wc.x)
            max_co.y = max(max_co.y, wc.y)
            max_co.z = max(max_co.z, wc.z)

    center = (min_co + max_co) * 0.5
    size = max_co - min_co
    radius = max(0.2, size.length * 0.5)

    # Set up Cycles CPU with denoising OFF
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.use_denoising = False
    scene.cycles.samples = 24
    scene.cycles.max_bounces = 4
    scene.cycles.transparent_max_bounces = 8
    scene.render.resolution_x = res
    scene.render.resolution_y = res
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = "PNG"
    scene.render.filepath = out_png
    scene.view_settings.view_transform = "Filmic"
    scene.view_settings.look = "Medium High Contrast"

    # Dark subtle slate world background so any culled hole stands out brightly? Use cool mid-dark blue-grey
    world = bpy.data.worlds.new("QAWorld")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs["Color"].default_value = (0.09, 0.11, 0.15, 1.0)
        bg.inputs["Strength"].default_value = 1.1

    # 3-point studio lighting
    cam_data = bpy.data.cameras.new("QACam")
    cam_data.lens = 50.0
    cam_obj = bpy.data.objects.new("QACam", cam_data)
    scene.collection.objects.link(cam_obj)
    dist = radius * 2.55
    cam_dir = Vector((0.55, -1.0, 0.36)).normalized()
    cam_obj.location = center + cam_dir * dist
    cam_obj.rotation_euler = (center - cam_obj.location).to_track_quat("-Z", "Y").to_euler()
    cam_data.clip_start = max(0.01, radius * 0.01)
    cam_data.clip_end = max(100.0, radius * 20.0)
    scene.camera = cam_obj

    def add_area(label, offset, energy, color, sz):
        ld = bpy.data.lights.new(label, type="AREA")
        ld.energy = energy * (radius ** 2)
        ld.color = color
        ld.size = sz * radius
        lo = bpy.data.objects.new(label, ld)
        scene.collection.objects.link(lo)
        lo.location = center + offset * radius
        lo.rotation_euler = (center - lo.location).to_track_quat("-Z", "Y").to_euler()

    add_area("Key", Vector((1.8, -2.1, 2.2)), 140.0, (1.0, 0.97, 0.92), 1.8)
    add_area("Fill", Vector((-2.3, -1.2, 0.9)), 60.0, (0.76, 0.86, 1.0), 2.4)
    add_area("Rim", Vector((-0.6, 2.4, 1.6)), 95.0, (0.85, 0.93, 1.0), 1.8)

    bpy.ops.render.render(write_still=True)


def render_contact_sheet(all_items, verify_map):
    os.makedirs(QA_TILES_DIR, exist_ok=True)
    tile_sz = 448
    cols, rows = 4, 3
    sheet = Image.new("RGB", (cols * tile_sz, rows * tile_sz), (20, 24, 32))
    draw = ImageDraw.Draw(sheet)
    try:
        font = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 16)
        font_sm = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf", 13)
    except Exception:
        font = ImageFont.load_default()
        font_sm = font

    for idx, (group, name) in enumerate(all_items[: cols * rows]):
        tile_png = os.path.join(QA_TILES_DIR, f"{group}_{name}.png")
        print(f"  [QA] rendering {idx + 1}/{len(all_items)}: {group}/{name} -> {tile_png}")
        render_tile(group, name, tile_png, res=tile_sz)
        im = Image.open(tile_png).convert("RGB")
        r, c = divmod(idx, cols)
        x0, y0 = c * tile_sz, r * tile_sz
        sheet.paste(im, (x0, y0))

        # Overlay concise label + metrics
        draw.rectangle([x0, y0, x0 + tile_sz, y0 + 46], fill=(10, 14, 20))
        draw.text((x0 + 8, y0 + 5), f"{name}", fill=(235, 245, 255), font=font)
        vr = verify_map.get(f"{group}/{name}")
        if vr and vr["meshes"]:
            m0 = vr["meshes"][0]
            sub = (
                f"{group.upper()} | v={m0['verts']} f={m0['faces']} "
                f"bnd={m0['bnd_pct']}% s1={m0['single_f']} rin={m0['ray_inward_pct']}% "
                f"unw={m0['unweighted']} act={vr['actions']}"
            )
            draw.text((x0 + 8, y0 + 26), sub, fill=(140, 225, 175), font=font_sm)

    # Legend in 12th cell
    r, c = 2, 3
    x0, y0 = c * tile_sz, r * tile_sz
    draw.rectangle([x0 + 10, y0 + 10, x0 + tile_sz - 10, y0 + tile_sz - 10], fill=(16, 20, 28), outline=(70, 90, 120), width=2)
    lines = [
        "QA: mfix-fase2 (11 models)",
        "Cycles (use_denoising=False)",
        "Unity Backface Culling:",
        "  Backfacing -> Transparent",
        "",
        "Top 6: Fase2/ (VDB v5 + 1K PBR)",
        "Bottom 5: VaelMora/Bosses/ LOD0",
        "  (remove_doubles + <8f strip",
        "   + holes_fill(8) + shape keys)",
    ]
    yy = y0 + 100
    for li, ln in enumerate(lines):
        draw.text((x0 + 36, yy), ln, fill=(215, 230, 245) if li < 2 else (165, 185, 205), font=font if li == 0 else font_sm)
        yy += 28

    sheet.save(QA_CONTACT_SHEET, format="PNG")
    print(f"  [QA] saved contact sheet -> {QA_CONTACT_SHEET}")


def main():
    args = parse_args()
    all_items = []
    if args.group in ("all", "fase2"):
        for s in FASE2_MONSTERS:
            if not args.only or s in args.only:
                all_items.append(("fase2", s))
    if args.group in ("all", "vaelmora"):
        for s in VAELMORA_BOSSES:
            if not args.only or s in args.only:
                all_items.append(("vaelmora", s))

    used_guids = collect_all_guids()
    print(f"[INIT] collected {len(used_guids)} existing GUIDs from Game/Assets/**/*.meta")

    if not args.render_only and not args.verify_only:
        for group, name in all_items:
            if group == "fase2":
                repair_fase2_one(name, used_guids)
            else:
                repair_vaelmora_one(name)

    results = []
    verify_map = {}
    if not args.render_only:
        print("\n==================== FRESH RE-IMPORT VERIFICATION ====================")
        for group, name in all_items:
            vr = verify_one_fbx(group, name)
            results.append(vr)
            verify_map[f"{group}/{name}"] = vr
        with open(RESULTS_JSON, "w", encoding="utf-8") as f:
            json.dump(results, f, indent=2)
        print(f"[VERIFY] wrote {RESULTS_JSON}")
    elif os.path.exists(RESULTS_JSON):
        for vr in json.load(open(RESULTS_JSON, "r", encoding="utf-8")):
            verify_map[f"{vr['group']}/{vr['name']}"] = vr

    if not args.skip_render and not args.verify_only:
        print("\n==================== CYCLES BACKFACE-CULLED QA RENDER ====================")
        render_contact_sheet(all_items, verify_map)

    print("\n=== ALL DONE ===")


if __name__ == "__main__":
    main()
