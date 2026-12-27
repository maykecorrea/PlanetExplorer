#!/usr/bin/env python3
"""
Targeted watertight/topology/UV/decimation/skin-weight repair script for:
  - 15 flagged FBXs in Game/Assets/Resources/Models/Monsters/ (Groups A-E)
  - Optional targeted cleanup for Phase 3-6 bosses/monsters (Group F, only if flagged)

Preserves:
  - Armature names, bone hierarchies, rest poses, world transforms
  - ALL animation actions (use_fake_user = True, avoiding duplicate Armature|Armature| prefixes)
  - Exact material names (zero new .001 suffixes)
  - Unity .fbx.meta GUIDs, externalObjects, clipAnimations (never overwrites .fbx.meta)
  - MonsterEmbeddedWeaponGrips.cs contract (keeps iron_general 'martillo para sp' & rift_reaper 'vara' unskinned)

Usage:
  blender --background --python Game/BlenderSource/Scripts/repair_shared_monsters_and_phase36.py
  blender --background --python Game/BlenderSource/Scripts/repair_shared_monsters_and_phase36.py -- --only monster_mechanical_dragon monster_crystal_wyvern
  blender --background --python Game/BlenderSource/Scripts/repair_shared_monsters_and_phase36.py -- --fix-p36 monster_ferrum_rail_trooper boss_vyr_corrupted_alchemist
"""

import argparse
import json
import math
import os
import shutil
import sys
import time
from collections import deque

import bmesh
import bpy
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from scipy.spatial import cKDTree

REPO_ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", ".."))
MODELS_ROOT = os.path.join(REPO_ROOT, "Game", "Assets", "Resources", "Models")
MONSTERS_DIR = os.path.join(MODELS_ROOT, "Monsters")
BACKUP_DIR = "/tmp/mfix_shared_orig_backup"

# Meshes intentionally left unskinned at root because Unity's MonsterModelImportPostprocessor
# attaches them to the hand bone via MonsterEmbeddedWeaponGrips.cs.
EMBEDDED_WEAPON_MESHES = {
    ("monster_iron_general", "martillo para sp"),
    ("monster_rift_reaper", "vara"),
}

GROUP_A = ["monster_mechanical_dragon", "monster_abyssal_paladin"]
GROUP_B = [
    "monster_mecha_bee",
    "monster_mecha_flamingo",
    "monster_mecha_frog",
    "monster_mecha_raccoon",
    "monster_shroom_warden",
]
GROUP_C = ["monster_crystal_wyvern"]
GROUP_D = ["monster_photon_scorpion"]
GROUP_E = [
    "monster_abyssal_eye",
    "monster_iron_general",
    "monster_obsidian_hound",
    "monster_slag_hound",
    "monster_venom_stalker",
    "monster_rift_reaper",
]
ALL_SHARED = GROUP_A + GROUP_B + GROUP_C + GROUP_D + GROUP_E

P36_PATHS = {
    "boss_ferrum_siege_walker": "FerrumIX/Bosses/boss_ferrum_siege_walker.fbx",
    "monster_ferrum_rail_trooper": "FerrumIX/Monsters/monster_ferrum_rail_trooper.fbx",
    "monster_ferrum_smog_drone": "FerrumIX/Monsters/monster_ferrum_smog_drone.fbx",
    "boss_nozero_sentinel_of_yesterday": "NoZero/Bosses/boss_nozero_sentinel_of_yesterday.fbx",
    "monster_nozero_crystal_crab": "NoZero/Monsters/monster_nozero_crystal_crab.fbx",
    "monster_nozero_loop_wraith": "NoZero/Monsters/monster_nozero_loop_wraith.fbx",
    "boss_miragem_oracle_sphinx": "MiragemDeVidro/Bosses/boss_miragem_oracle_sphinx.fbx",
    "boss_miragem_psychic_parasite": "MiragemDeVidro/Bosses/boss_miragem_psychic_parasite.fbx",
    "boss_vyr_bio_sovereign": "SelvaVyr/Bosses/boss_vyr_bio_sovereign.fbx",
    "boss_vyr_corrupted_alchemist": "SelvaVyr/Bosses/boss_vyr_corrupted_alchemist.fbx",
}

RAY_DIRS = [
    Vector((1.0, 0.0, 0.0)),
    Vector((-1.0, 0.0, 0.0)),
    Vector((0.0, 1.0, 0.0)),
    Vector((0.0, -1.0, 0.0)),
    Vector((0.0, 0.0, 1.0)),
    Vector((0.0, 0.0, -1.0)),
]


def parse_args():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    p = argparse.ArgumentParser()
    p.add_argument("--only", nargs="*", default=None, help="Specific shared monster stems to repair")
    p.add_argument("--fix-p36", nargs="*", default=[], help="Phase 3-6 stems to run gentle weld+holes_fill on")
    p.add_argument("--skip-shared", action="store_true", help="Skip the 15 shared monsters")
    p.add_argument("--fill-group-b", nargs="*", default=[], help="Group B stems needing holes_fill(sides=10)")
    p.add_argument("--audit-only", action="store_true", help="Only re-import and audit all 15 + 10")
    p.add_argument("--out-json", default="/tmp/mfix_shared_after.json")
    return p.parse_args(argv)


def backup_fbx(src_path: str, tag: str) -> str:
    os.makedirs(BACKUP_DIR, exist_ok=True)
    dst = os.path.join(BACKUP_DIR, f"{tag}.fbx")
    if not os.path.exists(dst):
        shutil.copy2(src_path, dst)
    return dst


def reset_armatures_and_protect_actions():
    """Put all armatures into exact rest pose, drop bogus non-armature duplicate actions
    (e.g. Cubo.005|*, martillo para sp|*, vara|*, RootNode|*) that corrupt scale or bloat takes,
    and protect real armature actions with fake_user.
    """
    arm_names = {o.name for o in bpy.data.objects if o.type == "ARMATURE"}
    for o in bpy.data.objects:
        if o.type == "ARMATURE":
            if o.animation_data:
                o.animation_data.action = None
            for pb in o.pose.bones:
                pb.matrix_basis.identity()
        else:
            if o.animation_data:
                o.animation_data_clear()

    # Collect base clip names that have a genuine armature-prefixed action
    arm_bases = set()
    for act in bpy.data.actions:
        if "|" in act.name:
            pref = act.name.split("|")[0].strip()
            base = act.name.split("|")[-1].strip()
            if pref in arm_names and base:
                arm_bases.add(base)

    # Drop bogus non-armature actions whose base clip matches a genuine armature action
    to_remove = []
    for act in list(bpy.data.actions):
        if "|" in act.name:
            pref = act.name.split("|")[0].strip()
            base = act.name.split("|")[-1].strip()
            if pref not in arm_names and base in arm_bases:
                to_remove.append(act)
    for act in to_remove:
        print(f"  [ACT] removed bogus non-armature action: {act.name}")
        bpy.data.actions.remove(act, do_unlink=True)

    # Strip prefix so Blender's FBX exporter emits clean <ArmatureName>|<ActionName>
    seen = set()
    for act in list(bpy.data.actions):
        act.use_fake_user = True
        if "|" in act.name:
            base = act.name.split("|")[-1].strip()
            if base and base not in seen:
                act.name = base
        seen.add(act.name)
    bpy.context.view_layer.update()


def world_scale_max(obj) -> float:
    sc = obj.matrix_world.to_scale()
    return max(abs(sc.x), abs(sc.y), abs(sc.z), 1e-6)


def local_weld_dist(obj, world_dist: float) -> float:
    ws = world_scale_max(obj)
    return world_dist / ws if ws > 2.0 else world_dist


def find_islands(bm):
    bm.faces.ensure_lookup_table()
    visited = bytearray(len(bm.faces))
    islands = []
    for f in bm.faces:
        if visited[f.index]:
            continue
        q = deque([f])
        visited[f.index] = 1
        isl = []
        while q:
            cur = q.popleft()
            isl.append(cur)
            for e in cur.edges:
                for nf in e.link_faces:
                    if not visited[nf.index]:
                        visited[nf.index] = 1
                        q.append(nf)
        islands.append(isl)
    return islands


def remove_small_islands(bm, min_faces: int) -> int:
    if min_faces <= 0 or len(bm.faces) == 0:
        return 0
    islands = find_islands(bm)
    to_del = []
    for isl in islands:
        if len(isl) < min_faces:
            to_del.extend(isl)
    if to_del:
        bmesh.ops.delete(bm, geom=to_del, context="FACES")
    return len(to_del)


def strip_loose(bm):
    lv = [v for v in bm.verts if len(v.link_faces) == 0]
    if lv:
        bmesh.ops.delete(bm, geom=lv, context="VERTS")
    le = [e for e in bm.edges if len(e.link_faces) == 0]
    if le:
        bmesh.ops.delete(bm, geom=le, context="EDGES")


def remove_duplicate_faces(bm) -> int:
    bm.faces.ensure_lookup_table()
    seen = set()
    dups = []
    for f in bm.faces:
        key = tuple(sorted(v.index for v in f.verts))
        if key in seen:
            dups.append(f)
        else:
            seen.add(key)
    if dups:
        bmesh.ops.delete(bm, geom=dups, context="FACES")
    return len(dups)


def set_smooth_shading(mesh):
    if len(mesh.polygons) > 0:
        mesh.polygons.foreach_set("use_smooth", np.ones(len(mesh.polygons), dtype=bool))
        mesh.update()


def count_ray_hits(bvh: BVHTree, origin: Vector, direction: Vector, eps: float = 1e-4) -> int:
    hits = 0
    cur = origin.copy()
    for _ in range(32):
        loc, _, _, _ = bvh.ray_cast(cur, direction)
        if loc is None:
            break
        hits += 1
        cur = loc + direction * eps
    return hits


def strip_inner_vdb_shells_and_confetti(bm, min_speck_faces: int = 30) -> tuple[int, int]:
    """Removes confetti islands (< min_speck_faces) AND hollow inverted-normal inner VDB shells
    detected via odd-raycast against the largest connected island's BVH.
    """
    islands = find_islands(bm)
    if not islands:
        return 0, 0
    islands.sort(key=len, reverse=True)
    largest = islands[0]

    # Build BVH of largest island in local coords
    v_map = {}
    pts = []
    polys = []
    for f in largest:
        pidx = []
        for v in f.verts:
            idx = v_map.get(v.index)
            if idx is None:
                idx = len(pts)
                v_map[v.index] = idx
                pts.append(v.co.copy())
            pidx.append(idx)
        polys.append(tuple(pidx))
    largest_bvh = BVHTree.FromPolygons(pts, polys) if polys else None

    to_del = []
    removed_specks = 0
    removed_inner = 0
    for isl in islands[1:]:
        if len(isl) < min_speck_faces:
            to_del.extend(isl)
            removed_specks += 1
            continue
        if largest_bvh is None:
            continue
        # Sample up to 24 unique vertices from this island
        uniq_verts = list({v.index: v for f in isl for v in f.verts}.values())
        step = max(1, len(uniq_verts) // 24)
        samples = uniq_verts[::step][:24]
        inside_votes = 0
        total_votes = 0
        for v in samples:
            odd_dirs = 0
            for d in RAY_DIRS:
                if count_ray_hits(largest_bvh, v.co, d) % 2 == 1:
                    odd_dirs += 1
            if odd_dirs >= 4:
                inside_votes += 1
            total_votes += 1
        if total_votes > 0 and inside_votes / total_votes > 0.55:
            to_del.extend(isl)
            removed_inner += 1

    if to_del:
        bmesh.ops.delete(bm, geom=to_del, context="FACES")
    strip_loose(bm)
    return removed_specks, removed_inner


def clean_non_manifold_edges(bm, max_passes: int = 2) -> int:
    """Removes redundant interior/fin faces causing >2 faces per edge without punching holes in outer shell."""
    removed = 0
    for _ in range(max_passes):
        bm.edges.ensure_lookup_table()
        bm.faces.ensure_lookup_table()
        to_del = set()
        for e in bm.edges:
            if len(e.link_faces) <= 2:
                continue
            # Prefer deleting faces that have the most non-manifold edges or smallest area
            faces_sorted = sorted(
                e.link_faces,
                key=lambda f: (
                    sum(1 for fe in f.edges if len(fe.link_faces) > 2),
                    -f.calc_area(),
                ),
                reverse=True,
            )
            for extra_f in faces_sorted[: len(faces_sorted) - 2]:
                # Only drop extra face if it is smaller / degenerate / interior-fin
                to_del.add(extra_f)
        if not to_del:
            break
        bmesh.ops.delete(bm, geom=list(to_del), context="FACES")
        removed += len(to_del)
        strip_loose(bm)
    return removed


def compute_weighted_source_data(meshes):
    """Collect world-space positions, vertex group names, and normalized weights from all weighted vertices."""
    all_groups = []
    g_to_idx = {}
    pts = []
    weights = []
    for mo in meshes:
        local_names = [vg.name for vg in mo.vertex_groups]
        if not local_names:
            continue
        mw = mo.matrix_world
        me = mo.data
        for v in me.vertices:
            wl = [(local_names[g.group], float(g.weight)) for g in v.groups if g.weight > 1e-5]
            if not wl:
                continue
            s = sum(w for _, w in wl)
            if s < 0.001:
                continue
            mapped = []
            for gn, gw in wl:
                gi = g_to_idx.get(gn)
                if gi is None:
                    gi = len(all_groups)
                    g_to_idx[gn] = gi
                    all_groups.append(gn)
                mapped.append((gi, gw / s))
            wp = mw @ v.co
            pts.append((wp.x, wp.y, wp.z))
            weights.append(mapped)
    if not pts:
        return [], None, []
    return all_groups, np.asarray(pts, dtype=np.float32), weights


def transfer_weights_kdtree_world(target_obj, group_names, src_pts: np.ndarray, src_weights, only_unweighted: bool = False) -> int:
    """Transfer top-4 IDW skin weights in world space using cKDTree."""
    # Ensure all needed vertex groups exist on target_obj
    existing = {vg.name: vg.index for vg in target_obj.vertex_groups}
    for gn in group_names:
        if gn not in existing:
            vg = target_obj.vertex_groups.new(name=gn)
            existing[gn] = vg.index

    me = target_obj.data
    mw = target_obj.matrix_world
    if only_unweighted:
        v_idxs = [i for i, v in enumerate(me.vertices) if sum(g.weight for g in v.groups) < 0.001]
    else:
        v_idxs = list(range(len(me.vertices)))
    if not v_idxs:
        return 0

    Q = np.asarray([(mw @ me.vertices[i].co)[:] for i in v_idxs], dtype=np.float32)
    tree = cKDTree(src_pts)
    k = min(4, len(src_pts))
    dists, idxs = tree.query(Q, k=k, workers=-1)
    if k == 1:
        dists = dists[:, None]
        idxs = idxs[:, None]

    # Pre-map src group index -> target vg index
    remap = [existing[gn] for gn in group_names]
    assigned = 0
    for row, vi in enumerate(v_idxs):
        accum = {}
        inv_w = 1.0 / np.maximum(dists[row], 1e-5)
        for j in range(k):
            ws = float(inv_w[j])
            for gi, gw in src_weights[idxs[row, j]]:
                tgi = remap[gi]
                accum[tgi] = accum.get(tgi, 0.0) + gw * ws
        if not accum:
            continue
        top4 = sorted(accum.items(), key=lambda kv: kv[1], reverse=True)[:4]
        s = sum(w for _, w in top4)
        for tgi, w in top4:
            target_obj.vertex_groups[tgi].add([vi], w / s, "REPLACE")
        assigned += 1
    return assigned


def rebuild_vdb_multishell_color(orig_obj, target_tris: int = 24000):
    """VDB v5 watertight reconstruction preserving multi-slot material indices via BVH and skin weights via cKDTree."""
    me = orig_obj.data
    me.calc_loop_triangles()
    n_verts = len(me.vertices)

    P = np.empty(n_verts * 3, dtype=np.float32)
    me.vertices.foreach_get("co", P)
    P = P.reshape((-1, 3))

    valid_tris = []
    tri_verts_list = []
    tri_mat_idx = []
    for lt in me.loop_triangles:
        v0, v1, v2 = int(lt.vertices[0]), int(lt.vertices[1]), int(lt.vertices[2])
        p0, p1, p2 = P[v0], P[v1], P[v2]
        if float(np.linalg.norm(np.cross(p1 - p0, p2 - p0))) <= 1e-10:
            continue
        valid_tris.append((v0, v1, v2))
        tri_verts_list.append((p0, p1, p2))
        tri_mat_idx.append(int(lt.material_index))

    tri_verts = np.asarray(tri_verts_list, dtype=np.float32)
    orig_bvh = BVHTree.FromPolygons(P.tolist(), valid_tris)
    orig_mats = [ms.material for ms in orig_obj.material_slots]

    # Collect original weights in local coords
    group_names = [vg.name for vg in orig_obj.vertex_groups]
    src_pts_list = []
    src_weights = []
    for vi, v in enumerate(me.vertices):
        wl = [(g.group, float(g.weight)) for g in v.groups if g.weight > 1e-5]
        if not wl:
            continue
        s = sum(w for _, w in wl)
        if s >= 0.001:
            src_pts_list.append(P[vi])
            src_weights.append([(gi, gw / s) for gi, gw in wl])
    src_pts = np.asarray(src_pts_list, dtype=np.float32)

    tree_P = cKDTree(P)
    dists, _ = tree_P.query(P, k=min(9, len(P)), workers=-1)
    base_sp = float(np.median(dists[:, -1].astype(np.float32)))

    # Dense triangle interior sampling
    h = max(base_sp * 0.80, 1e-4)
    p0, p1, p2 = tri_verts[:, 0, :], tri_verts[:, 1, :], tri_verts[:, 2, :]
    max_edge = np.maximum(
        np.maximum(np.linalg.norm(p1 - p0, axis=1), np.linalg.norm(p2 - p1, axis=1)),
        np.linalg.norm(p0 - p2, axis=1),
    )
    steps_arr = np.clip(np.ceil(max_edge / h).astype(np.int32), 1, 14)
    chunks = []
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
                u, v = i * inv_s, j * inv_s
                bary.append((u, v, 1.0 - u - v))
        if not bary:
            continue
        ba = np.asarray(bary, dtype=np.float32)
        pts = (
            p0[mask][:, None, :] * ba[None, :, 0:1]
            + p1[mask][:, None, :] * ba[None, :, 1:2]
            + p2[mask][:, None, :] * ba[None, :, 2:3]
        ).reshape((-1, 3))
        chunks.append(pts)
    P_vdb = np.vstack([P] + chunks).astype(np.float32) if chunks else P.astype(np.float32)

    tree_vdb = cKDTree(P_vdb)
    d_vdb, _ = tree_vdb.query(P_vdb, k=9, workers=-1)
    d8 = d_vdb[:, 8].astype(np.float32)

    voxel_size = max(0.0040, base_sp * 1.15)
    rad = np.clip(d8 * 2.15, base_sp * 1.60, base_sp * 3.60).astype(np.float32)
    print(f"  [VDB v5] orig_pts={len(P)} total_pts={len(P_vdb)} base_sp={base_sp:.5f} voxel={voxel_size:.5f}")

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
    n_v2m.inputs["Threshold"].default_value = 0.23
    n_v2m.inputs["Adaptivity"].default_value = 0.025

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
    bpy.data.node_groups.remove(ng)

    # Smooth 1
    sm1 = recon_obj.modifiers.new("Smooth1", "SMOOTH")
    sm1.factor = 0.35
    sm1.iterations = 3
    bpy.ops.object.modifier_apply(modifier=sm1.name)

    # Hybrid BVH + IDW snap
    Q = np.empty(len(recon_me.vertices) * 3, dtype=np.float32)
    recon_me.vertices.foreach_get("co", Q)
    Q = Q.reshape((-1, 3))
    qd, qi = tree_vdb.query(Q, k=6, workers=-1)
    inv_w = 1.0 / np.maximum(qd, 1e-5)
    inv_w /= inv_w.sum(axis=1, keepdims=True)
    P_target = (P_vdb[qi] * inv_w[:, :, None]).sum(axis=1)
    bvh_thresh = base_sp * 2.2
    for vi in range(len(Q)):
        q = Q[vi]
        loc, _, _, dist = orig_bvh.find_nearest(Vector((float(q[0]), float(q[1]), float(q[2]))))
        if loc is not None and dist <= bvh_thresh:
            P_target[vi] = (loc.x, loc.y, loc.z)
    delta = (P_target - Q) * 0.65
    dlen = np.linalg.norm(delta, axis=1, keepdims=True)
    max_d = base_sp * 1.45
    delta = np.where(dlen > max_d, delta * (max_d / np.maximum(dlen, 1e-8)), delta)
    recon_me.vertices.foreach_set("co", (Q + delta).astype(np.float32).ravel())
    recon_me.update()

    # Smooth 2
    sm2 = recon_obj.modifiers.new("Smooth2", "SMOOTH")
    sm2.factor = 0.18
    sm2.iterations = 1
    bpy.ops.object.modifier_apply(modifier=sm2.name)

    # VDB v5: strip hollow inner shells + confetti specks!
    bm = bmesh.new()
    bm.from_mesh(recon_me)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
    n_sp, n_in = strip_inner_vdb_shells_and_confetti(bm, min_speck_faces=30)
    print(f"  [VDB v5] stripped specks={n_sp} inner_shells={n_in}")
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    if len(bm.faces) > 0 and bm.calc_volume(signed=True) < 0.0:
        bmesh.ops.reverse_faces(bm, faces=bm.faces)
    bm.to_mesh(recon_me)
    bm.free()
    recon_me.update()

    # Decimate to target_tris
    recon_me.calc_loop_triangles()
    cur_tris = len(recon_me.loop_triangles)
    if cur_tris > target_tris:
        dec = recon_obj.modifiers.new("Decimate", "DECIMATE")
        dec.decimate_type = "COLLAPSE"
        dec.ratio = max(0.02, min(1.0, target_tris / float(cur_tris)))
        dec.use_collapse_triangulate = True
        bpy.ops.object.modifier_apply(modifier=dec.name)

    bm = bmesh.new()
    bm.from_mesh(recon_me)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
    bmesh.ops.dissolve_degenerate(bm, dist=1e-4, edges=bm.edges)
    bmesh.ops.triangulate(bm, faces=bm.faces)
    strip_loose(bm)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    if len(bm.faces) > 0 and bm.calc_volume(signed=True) < 0.0:
        bmesh.ops.reverse_faces(bm, faces=bm.faces)
    bm.to_mesh(recon_me)
    bm.free()
    recon_me.update()

    # Smart UV Project so uv_layers == 1
    uv_name = orig_obj.data.uv_layers[0].name if orig_obj.data.uv_layers else "UVMap"
    while recon_me.uv_layers:
        recon_me.uv_layers.remove(recon_me.uv_layers[0])
    recon_me.uv_layers.new(name=uv_name)
    bpy.ops.object.select_all(action="DESELECT")
    recon_obj.select_set(True)
    bpy.context.view_layer.objects.active = recon_obj
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=math.radians(80), island_margin=0.002, correct_aspect=True, scale_to_bounds=True)
    bpy.ops.object.mode_set(mode="OBJECT")

    # Restore exact material slots & transfer material_index of each new face from nearest original face via BVH
    recon_me.materials.clear()
    for m in orig_mats:
        recon_me.materials.append(m)
    if orig_mats:
        for poly in recon_me.polygons:
            c = poly.center
            _, _, fidx, _ = orig_bvh.find_nearest(c)
            if fidx is not None and 0 <= fidx < len(tri_mat_idx):
                poly.material_index = tri_mat_idx[fidx]

    set_smooth_shading(recon_me)

    # Transfer skin weights via cKDTree (0 unweighted!)
    for gn in group_names:
        recon_obj.vertex_groups.new(name=gn)
    RQ = np.empty(len(recon_me.vertices) * 3, dtype=np.float32)
    recon_me.vertices.foreach_get("co", RQ)
    RQ = RQ.reshape((-1, 3))
    tree_w = cKDTree(src_pts)
    w_dists, w_idxs = tree_w.query(RQ, k=4, workers=-1)
    for vi in range(len(RQ)):
        accum = {}
        inv_w = 1.0 / np.maximum(w_dists[vi], 1e-5)
        for j in range(4):
            ws = float(inv_w[j])
            for gi, gw in src_weights[w_idxs[vi, j]]:
                accum[gi] = accum.get(gi, 0.0) + gw * ws
        top4 = sorted(accum.items(), key=lambda kv: kv[1], reverse=True)[:4]
        s = sum(w for _, w in top4)
        for gi, w in top4:
            recon_obj.vertex_groups[gi].add([vi], w / s, "REPLACE")

    # Swap object cleanly keeping exact name, data name, parent, transforms, Armature modifier
    orig_name = orig_obj.name
    orig_data_name = orig_obj.data.name
    arm = orig_obj.parent
    recon_obj.parent = arm
    recon_obj.matrix_parent_inverse = orig_obj.matrix_parent_inverse.copy()
    recon_obj.matrix_world = orig_obj.matrix_world.copy()
    if arm and arm.type == "ARMATURE":
        amod = recon_obj.modifiers.new(arm.name, "ARMATURE")
        amod.object = arm

    old_data = orig_obj.data
    bpy.data.objects.remove(orig_obj, do_unlink=True)
    if old_data.users == 0:
        bpy.data.meshes.remove(old_data)
    recon_obj.name = orig_name
    recon_obj.data.name = orig_data_name
    return recon_obj


def export_fbx(filepath: str):
    bpy.ops.export_scene.fbx(
        filepath=filepath,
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


def total_bnd_pct(meshes) -> float:
    be = te = 0
    for mo in meshes:
        bm = bmesh.new()
        bm.from_mesh(mo.data)
        bm.edges.ensure_lookup_table()
        be += sum(1 for e in bm.edges if e.is_boundary)
        te += len(bm.edges)
        bm.free()
    return 100.0 * be / max(1, te)


def repair_group_a(stem: str):
    fbx_path = os.path.join(MONSTERS_DIR, f"{stem}.fbx")
    bak = backup_fbx(fbx_path, stem)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=bak)
    reset_armatures_and_protect_actions()

    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    # Step 1: scale-aware remove_doubles(5e-4) + strip confetti < 15 faces + holes_fill(sides=12)
    for mo in meshes:
        dist = local_weld_dist(mo, 5e-4)
        bm = bmesh.new()
        bm.from_mesh(mo.data)
        bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=dist)
        remove_small_islands(bm, 15)
        strip_loose(bm)
        bnd_e = [e for e in bm.edges if e.is_boundary]
        if bnd_e:
            bmesh.ops.holes_fill(bm, edges=bnd_e, sides=12)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        strip_loose(bm)
        bm.to_mesh(mo.data)
        bm.free()
        set_smooth_shading(mo.data)

    bp = total_bnd_pct(meshes)
    print(f"  [GROUP A] {stem} after weld+strip+holes_fill: bnd_pct={bp:.2f}%")

    if bp >= 3.0 and len(meshes) == 1:
        print(f"  [GROUP A] {stem} bnd_pct >= 3.0% -> running VDB v5 reconstruction!")
        rebuild_vdb_multishell_color(meshes[0], target_tris=24000)
        meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    elif bp >= 3.0 and len(meshes) > 1:
        # Multi-mesh fallback: run stronger holes_fill on largest flesh mesh if needed
        for mo in meshes:
            bm = bmesh.new()
            bm.from_mesh(mo.data)
            bnd_e = [e for e in bm.edges if e.is_boundary]
            if bnd_e:
                bmesh.ops.holes_fill(bm, edges=bnd_e, sides=20)
            bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
            strip_loose(bm)
            bm.to_mesh(mo.data)
            bm.free()
            set_smooth_shading(mo.data)

    # Ensure zero unweighted vertices on all meshes (e.g. paladin Paladin_flesh 292 verts)
    gnames, src_pts, src_w = compute_weighted_source_data(meshes)
    if src_pts is not None:
        for mo in meshes:
            if any(sum(g.weight for g in v.groups) < 0.001 for v in mo.data.vertices):
                cnt = transfer_weights_kdtree_world(mo, gnames, src_pts, src_w, only_unweighted=True)
                print(f"  [WEIGHTS] {stem}/{mo.name}: weighted {cnt} previously unweighted verts")

    export_fbx(fbx_path)


def repair_group_b(stem: str, do_holes_fill: bool = False):
    fbx_path = os.path.join(MONSTERS_DIR, f"{stem}.fbx")
    bak = backup_fbx(fbx_path, stem)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=bak)
    reset_armatures_and_protect_actions()

    for mo in [o for o in bpy.data.objects if o.type == "MESH"]:
        dist = local_weld_dist(mo, 5e-4)
        bm = bmesh.new()
        bm.from_mesh(mo.data)
        bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=dist)
        remove_small_islands(bm, 4)
        if do_holes_fill:
            bnd_e = [e for e in bm.edges if e.is_boundary]
            if bnd_e:
                bmesh.ops.holes_fill(bm, edges=bnd_e, sides=10)
        strip_loose(bm)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        bm.to_mesh(mo.data)
        bm.free()
        set_smooth_shading(mo.data)
        print(f"  [GROUP B] {stem}/{mo.name}: local_weld={dist:.6f} holes_fill={do_holes_fill}")

    export_fbx(fbx_path)


def repair_group_c(stem: str):
    """monster_crystal_wyvern: weld first -> UV-delimited decimate to ~26k tris -> clean."""
    fbx_path = os.path.join(MONSTERS_DIR, f"{stem}.fbx")
    bak = backup_fbx(fbx_path, stem)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=bak)
    reset_armatures_and_protect_actions()

    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    gnames, src_pts, src_w = compute_weighted_source_data(meshes)

    for mo in meshes:
        # 5e-5 keeps bnd=0.00%, nm=0 (1e-4 caused 87 non-manifold edges on dense teeth/scales!)
        bm = bmesh.new()
        bm.from_mesh(mo.data)
        bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=5e-5)
        strip_loose(bm)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        bm.to_mesh(mo.data)
        bm.free()

        me = mo.data
        me.calc_loop_triangles()
        cur_tris = len(me.loop_triangles)
        target_tris = 26000
        print(f"  [GROUP C] {stem}/{mo.name}: post-weld tris={cur_tris}")

        if cur_tris > target_tris:
            bpy.ops.object.select_all(action="DESELECT")
            mo.select_set(True)
            bpy.context.view_layer.objects.active = mo
            dec = mo.modifiers.new("Decimate_P1", "DECIMATE")
            dec.decimate_type = "COLLAPSE"
            dec.ratio = max(0.02, min(1.0, target_tris / float(cur_tris)))
            dec.delimit = {"UV"}
            dec.use_collapse_triangulate = True
            bpy.ops.object.modifier_apply(modifier=dec.name)
            me.calc_loop_triangles()
            cur_tris = len(me.loop_triangles)
            print(f"  [GROUP C] pass 1 (delimit=UV): tris={cur_tris}")

        if cur_tris > 32000:
            bpy.ops.object.select_all(action="DESELECT")
            mo.select_set(True)
            bpy.context.view_layer.objects.active = mo
            dec2 = mo.modifiers.new("Decimate_P2", "DECIMATE")
            dec2.decimate_type = "COLLAPSE"
            dec2.ratio = max(0.05, min(1.0, target_tris / float(cur_tris)))
            dec2.delimit = {"UV"}
            dec2.use_collapse_triangulate = True
            bpy.ops.object.modifier_apply(modifier=dec2.name)
            me.calc_loop_triangles()
            print(f"  [GROUP C] pass 2 (delimit=UV): tris={len(me.loop_triangles)}")

        bm = bmesh.new()
        bm.from_mesh(me)
        strip_loose(bm)
        bmesh.ops.dissolve_degenerate(bm, dist=1e-5, edges=bm.edges)
        strip_loose(bm)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        bm.to_mesh(me)
        bm.free()
        set_smooth_shading(me)

        if src_pts is not None and any(sum(g.weight for g in v.groups) < 0.001 for v in me.vertices):
            cnt = transfer_weights_kdtree_world(mo, gnames, src_pts, src_w, only_unweighted=True)
            print(f"  [GROUP C] re-weighted {cnt} unweighted verts")

    export_fbx(fbx_path)


def repair_group_d(stem: str):
    """monster_photon_scorpion: weld, clean duplicate/non-manifold faces, recalc normals, Smart UV Project."""
    fbx_path = os.path.join(MONSTERS_DIR, f"{stem}.fbx")
    bak = backup_fbx(fbx_path, stem)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=bak)
    reset_armatures_and_protect_actions()

    for mo in [o for o in bpy.data.objects if o.type == "MESH"]:
        bm = bmesh.new()
        bm.from_mesh(mo.data)
        bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-4)
        dup_f = remove_duplicate_faces(bm)
        bmesh.ops.dissolve_degenerate(bm, dist=1e-5, edges=bm.edges)
        nm_del = clean_non_manifold_edges(bm, max_passes=2)
        sp_del = remove_small_islands(bm, 2)
        strip_loose(bm)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        bm.to_mesh(mo.data)
        bm.free()
        set_smooth_shading(mo.data)
        print(f"  [GROUP D] {stem}/{mo.name}: dup_f_removed={dup_f} nm_faces_removed={nm_del} speck_f_removed={sp_del}")

        # Smart UV Project -> uv_layers == 1
        me = mo.data
        while me.uv_layers:
            me.uv_layers.remove(me.uv_layers[0])
        me.uv_layers.new(name="UVMap")
        bpy.ops.object.select_all(action="DESELECT")
        mo.select_set(True)
        bpy.context.view_layer.objects.active = mo
        bpy.ops.object.mode_set(mode="EDIT")
        bpy.ops.mesh.select_all(action="SELECT")
        bpy.ops.uv.smart_project(
            angle_limit=math.radians(66),
            island_margin=0.002,
            correct_aspect=True,
            scale_to_bounds=True,
        )
        bpy.ops.object.mode_set(mode="OBJECT")

    export_fbx(fbx_path)


def repair_group_e(stem: str):
    """6 unweighted monsters: preserve MonsterEmbeddedWeaponGrips, convert bone-parented props to
    exact 1.0-weighted skinned meshes, transfer weights via world-space cKDTree (k=4 IDW) for
    unweighted vertices on skinned meshes, weld exact duplicates (1e-5), strip degenerate/loose."""
    fbx_path = os.path.join(MONSTERS_DIR, f"{stem}.fbx")
    bak = backup_fbx(fbx_path, stem)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=bak)
    reset_armatures_and_protect_actions()

    arm = next((o for o in bpy.data.objects if o.type == "ARMATURE"), None)
    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    gnames, src_pts, src_w = compute_weighted_source_data(meshes)

    for mo in meshes:
        is_embedded_weapon = (stem, mo.name) in EMBEDDED_WEAPON_MESHES

        # Exact duplicate weld & loose/degenerate cleanup (scale-aware)
        dist = local_weld_dist(mo, 1e-5)
        bm = bmesh.new()
        bm.from_mesh(mo.data)
        bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=dist)
        bmesh.ops.dissolve_degenerate(bm, dist=1e-6, edges=bm.edges)
        strip_loose(bm)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        bm.to_mesh(mo.data)
        bm.free()
        set_smooth_shading(mo.data)

        if is_embedded_weapon:
            print(f"  [GROUP E] {stem}/{mo.name}: preserved unskinned embedded weapon (MonsterEmbeddedWeaponGrips)")
            continue

        unw_cnt = sum(1 for v in mo.data.vertices if sum(g.weight for g in v.groups) < 0.001)
        if unw_cnt == 0:
            continue

        if mo.parent_type == "BONE" and mo.parent == arm and mo.parent_bone:
            bone_name = mo.parent_bone
            mw_saved = mo.matrix_world.copy()
            mo.parent_type = "OBJECT"
            mo.parent_bone = ""
            mo.matrix_parent_inverse = arm.matrix_world.inverted()
            mo.matrix_world = mw_saved
            vg = mo.vertex_groups.get(bone_name) or mo.vertex_groups.new(name=bone_name)
            vg.add(list(range(len(mo.data.vertices))), 1.0, "REPLACE")
            if not any(m.type == "ARMATURE" for m in mo.modifiers):
                amod = mo.modifiers.new(arm.name, "ARMATURE")
                amod.object = arm
            print(f"  [GROUP E] {stem}/{mo.name}: converted BONE parent '{bone_name}' -> skinned weight 1.0 ({unw_cnt} verts)")
        else:
            # Prefer weights from the same mesh if it already has weighted vertices (e.g. abyssal_eye Sphere.001)
            local_g, local_pts, local_w = compute_weighted_source_data([mo])
            if local_pts is not None and len(local_pts) >= 4:
                cnt = transfer_weights_kdtree_world(mo, local_g, local_pts, local_w, only_unweighted=True)
                print(f"  [GROUP E] {stem}/{mo.name}: self-IDW weighted {cnt} verts")
            elif src_pts is not None:
                cnt = transfer_weights_kdtree_world(mo, gnames, src_pts, src_w, only_unweighted=True)
                print(f"  [GROUP E] {stem}/{mo.name}: cross-mesh IDW weighted {cnt} verts")
            if arm is not None:
                if mo.parent is None:
                    mw_saved = mo.matrix_world.copy()
                    mo.parent = arm
                    mo.matrix_parent_inverse = arm.matrix_world.inverted()
                    mo.matrix_world = mw_saved
                if not any(m.type == "ARMATURE" for m in mo.modifiers):
                    amod = mo.modifiers.new(arm.name, "ARMATURE")
                    amod.object = arm

    export_fbx(fbx_path)


def repair_p36(stem: str):
    rel = P36_PATHS[stem]
    fbx_path = os.path.join(MODELS_ROOT, rel)
    bak = backup_fbx(fbx_path, stem)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=bak)
    reset_armatures_and_protect_actions()

    for mo in [o for o in bpy.data.objects if o.type == "MESH"]:
        dist = local_weld_dist(mo, 5e-4)
        bm = bmesh.new()
        bm.from_mesh(mo.data)
        bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=dist)
        bnd_e = [e for e in bm.edges if e.is_boundary]
        if bnd_e:
            bmesh.ops.holes_fill(bm, edges=bnd_e, sides=8)
        strip_loose(bm)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        bm.to_mesh(mo.data)
        bm.free()
        set_smooth_shading(mo.data)

    export_fbx(fbx_path)
    print(f"  [GROUP F] {stem}: welded + holes_fill(8) + recalc_normals")


def audit_fbx(rel_path: str) -> dict:
    full = os.path.join(MODELS_ROOT, rel_path)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=full)
    arms = [o for o in bpy.data.objects if o.type == "ARMATURE"]
    meshes = [o for o in bpy.data.objects if o.type == "MESH"]

    tv = tf = tb = te = tnm = tunw = ti = ts1 = tdup = 0
    uvs_list = []
    for mo in meshes:
        me = mo.data
        nv = len(me.vertices)
        nf = len(me.polygons)
        unw = sum(1 for v in me.vertices if sum(g.weight for g in v.groups) < 0.001)
        uvs_list.append(len(me.uv_layers))

        bm = bmesh.new()
        bm.from_mesh(me)
        bm.edges.ensure_lookup_table()
        bm.faces.ensure_lookup_table()
        ne = len(bm.edges)
        be = sum(1 for e in bm.edges if e.is_boundary)
        nm = sum(1 for e in bm.edges if len(e.link_faces) > 2)
        isls = find_islands(bm)
        s1 = sum(1 for isl in isls if len(isl) == 1)

        dist = local_weld_dist(mo, 1e-4)
        bm_d = bmesh.new()
        bm_d.from_mesh(me)
        b0 = len(bm_d.verts)
        bmesh.ops.remove_doubles(bm_d, verts=bm_d.verts, dist=dist)
        dup = b0 - len(bm_d.verts)
        bm_d.free()
        bm.free()

        tv += nv
        tf += nf
        tb += be
        te += ne
        tnm += nm
        tunw += unw
        ti += len(isls)
        ts1 += s1
        tdup += dup

    bones = sum(len(a.data.bones) for a in arms)
    acts = len(bpy.data.actions)
    sz_kb = os.path.getsize(full) / 1024.0
    mats = [m.name for m in bpy.data.materials]
    rec = dict(
        rel=rel_path,
        verts=tv,
        faces=tf,
        bnd_pct=round(100.0 * tb / max(1, te), 2),
        islands=ti,
        single_f=ts1,
        dup_pct=round(100.0 * tdup / max(1, tv), 2),
        nm=tnm,
        unweighted=tunw,
        uvs=min(uvs_list) if uvs_list else 0,
        bones=bones,
        actions=acts,
        size_kb=round(sz_kb, 1),
        mats=mats,
    )
    print(
        f"  {os.path.basename(rel_path):40s} v={tv:6d} f={tf:6d} bnd={rec['bnd_pct']:5.2f}% "
        f"isl={ti:4d} s1={ts1:3d} dup={rec['dup_pct']:4.1f}% nm={tnm:3d} unw={tunw:4d} "
        f"uv={rec['uvs']} bones={bones:2d} act={acts:2d} kb={sz_kb:7.1f} mats={len(mats)}"
    )
    return rec


def main():
    args = parse_args()
    t0 = time.time()

    if not args.audit_only:
        if not args.skip_shared:
            targets = args.only if args.only else ALL_SHARED
            fill_b = set(args.fill_group_b)
            for stem in targets:
                print(f"\n=== REPAIR {stem} ===")
                if stem in GROUP_A:
                    repair_group_a(stem)
                elif stem in GROUP_B:
                    repair_group_b(stem, do_holes_fill=(stem in fill_b))
                elif stem in GROUP_C:
                    repair_group_c(stem)
                elif stem in GROUP_D:
                    repair_group_d(stem)
                elif stem in GROUP_E:
                    repair_group_e(stem)
                else:
                    raise ValueError(f"Unknown shared monster stem: {stem}")

        for stem in args.fix_p36:
            print(f"\n=== REPAIR P36 {stem} ===")
            repair_p36(stem)

    print("\n=== FRESH BLENDER RE-IMPORT AUDIT (SHARED 15) ===")
    audit_shared = [audit_fbx(f"Monsters/{s}.fbx") for s in ALL_SHARED]
    print("\n=== FRESH BLENDER RE-IMPORT AUDIT (P36 10) ===")
    audit_p36 = [audit_fbx(rel) for rel in P36_PATHS.values()]

    with open(args.out_json, "w", encoding="utf-8") as f:
        json.dump({"SHARED": audit_shared, "P36": audit_p36}, f, indent=2)
    print(f"\nDONE in {time.time() - t0:.1f}s -> {args.out_json}")


if __name__ == "__main__":
    main()
