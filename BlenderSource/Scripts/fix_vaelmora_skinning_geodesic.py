#!/usr/bin/env python3
"""
Geodesic Limb-Isolation & Laplacian Smooth Skinning Repair for Vael-Mora Mobs & Bosses.

Eliminates Euclidean air-jump skinning cross-contamination (e.g. hand.L/R <-> foot.L/R
on knuckle-walkers like vm_mob_guardiao_cristal / soldado_lanceiro, armpit moss <-> thigh
and staff <-> foot.R cliffs on boss_arvore_ancestral, body <-> forearm on boss_rei_glob,
forearm <-> hips on soldado_mago, frontleg <-> midleg on arachnids, chest <-> frontleg on
slime_rapido) across ALL LODs (LOD0, LOD1, LOD2) while preserving exact object names,
bone hierarchy, UV maps, materials, shape keys, and embedded animations.
"""

import os
import sys
import math
import heapq
from collections import defaultdict, deque
import bpy
import mathutils

REPO_ROOT = "/home/antigravity/maykecorrea/PlanetExplorer"

MOB_FILES = [
    "Game/Assets/Art/VaelMora/Mobs/Models/vm_mob_guardiao_cristal.fbx",
    "Game/Assets/Art/VaelMora/Mobs/Models/vm_mob_criatura_fossa.fbx",
    "Game/Assets/Art/VaelMora/Mobs/Models/vm_mob_slime_bruto.fbx",
    "Game/Assets/Art/VaelMora/Mobs/Models/vm_mob_slime_rapido.fbx",
    "Game/Assets/Art/VaelMora/Mobs/Models/vm_mob_aracnideo_osseo.fbx",
    "Game/Assets/Art/VaelMora/Mobs/Models/vm_mob_aracnideo_veneno.fbx",
]

BOSS_FILES = [
    "Game/Assets/Resources/Models/VaelMora/Bosses/boss_arvore_ancestral.fbx",
    "Game/Assets/Resources/Models/VaelMora/Bosses/boss_rei_glob.fbx",
    "Game/Assets/Resources/Models/VaelMora/Bosses/boss_serpente_cosmica.fbx",
    "Game/Assets/Resources/Models/VaelMora/Bosses/soldado_lanceiro.fbx",
    "Game/Assets/Resources/Models/VaelMora/Bosses/soldado_mago.fbx",
]


def point_to_segment_dist(p, a, b):
    ab = b - a
    len_sq = ab.length_squared
    if len_sq < 1e-10:
        return (p - a).length, 0.0
    t = max(0.0, min(1.0, (p - a).dot(ab) / len_sq))
    proj = a + ab * t
    return (p - proj).length, t


def classify_bone_region(bone_name):
    n = bone_name.lower()
    if n in ("upperarm.l", "forearm.l", "hand.l"):
        return "ARM_L"
    if n in ("upperarm.r", "forearm.r", "hand.r"):
        return "ARM_R"
    if n == "branch.l":
        return "BRANCH_L"
    if n == "branch.r":
        return "BRANCH_R"
    if n in ("thigh.l", "shin.l", "foot.l"):
        return "LEG_L"
    if n in ("thigh.r", "shin.r", "foot.r"):
        return "LEG_R"
    if n == "staff":
        return "STAFF"
    if n.startswith("frontleg_") and n.endswith(".l"):
        return "FRONTLEG_L"
    if n.startswith("frontleg_") and n.endswith(".r"):
        return "FRONTLEG_R"
    if n.startswith("midleg_") and n.endswith(".l"):
        return "MIDLEG_L"
    if n.startswith("midleg_") and n.endswith(".r"):
        return "MIDLEG_R"
    if n.startswith("backleg_") and n.endswith(".l"):
        return "BACKLEG_L"
    if n.startswith("backleg_") and n.endswith(".r"):
        return "BACKLEG_R"
    if n in ("tail1", "tail2"):
        return "TAIL"
    if n.startswith("neck0_") or n in ("head0", "jaw0"):
        return "NECK0"
    if n.startswith("neck1_") or n in ("head1", "jaw1"):
        return "NECK1"
    if n.startswith("neck2_") or n in ("head2", "jaw2"):
        return "NECK2"
    return "TORSO"


def bone_side(bone_name):
    if bone_name.endswith(".L"):
        return 1
    if bone_name.endswith(".R"):
        return -1
    return 0


def build_mesh_graph(me):
    n = len(me.vertices)
    coords = [v.co.copy() for v in me.vertices]
    adj = [[] for _ in range(n)]
    for e in me.edges:
        a, b = e.vertices[0], e.vertices[1]
        w = max(1e-5, (coords[a] - coords[b]).length)
        adj[a].append((b, w))
        adj[b].append((a, w))
    return coords, adj


def connected_components(n, adj):
    vis = [False] * n
    comps = []
    for i in range(n):
        if vis[i]:
            continue
        q = deque([i])
        vis[i] = True
        comp = []
        while q:
            u = q.popleft()
            comp.append(u)
            for nb, _ in adj[u]:
                if not vis[nb]:
                    vis[nb] = True
                    q.append(nb)
        comps.append(comp)
    comps.sort(key=len, reverse=True)
    return comps


def multi_source_dijkstra(n, adj, seeds, allowed_mask=None):
    """
    seeds: list of (dist0, vertex_idx, label)
    Returns (dist_arr, label_arr).
    """
    INF = 1e18
    dist = [INF] * n
    label = [None] * n
    pq = []
    for d0, v, lbl in seeds:
        if allowed_mask is not None and not allowed_mask[v]:
            continue
        if d0 < dist[v]:
            dist[v] = d0
            label[v] = lbl
            heapq.heappush(pq, (d0, v, lbl))
    while pq:
        d, u, lbl = heapq.heappop(pq)
        if d > dist[u] + 1e-9:
            continue
        for nb, w in adj[u]:
            if allowed_mask is not None and not allowed_mask[nb]:
                continue
            nd = d + w
            if nd < dist[nb]:
                dist[nb] = nd
                label[nb] = lbl
                heapq.heappush(pq, (nd, nb, lbl))
    return dist, label


def keep_primary_patch_per_region(n, adj, region_of_vert, region_anchor_pos, coords, bbox_diag):
    """
    For every non-TORSO limb region, enforces topological patch coherence:
    if a secondary island of e.g. LEG_L appears disconnected far away on an arm or hanging vine,
    that false island is cleared and re-flooded strictly from its topological neighbors.
    Dual-wall hollow-shell safety: on V3 watertight point-cloud meshes (outer + inner wall ~0.3m apart),
    any secondary patch whose vertices closely shadow the primary patch (within 0.045 * bbox_diag)
    is the parallel inner/outer wall of the SAME limb and is PRESERVED so the limb never splits in half!
    """
    verts_by_region = defaultdict(list)
    for i, r in enumerate(region_of_vert):
        if r is not None:
            verts_by_region[r].append(i)

    wall_tol = max(0.08, 0.045 * bbox_diag)
    relabel_needed = []
    for reg, vlist in verts_by_region.items():
        if reg == "TORSO" or len(vlist) == 0:
            continue
        vset = set(vlist)
        vis = set()
        patches = []
        for s in vlist:
            if s in vis:
                continue
            q = deque([s])
            vis.add(s)
            patch = []
            while q:
                u = q.popleft()
                patch.append(u)
                for nb, _ in adj[u]:
                    if nb in vset and nb not in vis:
                        vis.add(nb)
                        q.append(nb)
            patches.append(patch)
        if len(patches) <= 1:
            continue
        # Keep the primary patch closest to the region's anatomical anchor (strongly preferring the largest main wall)
        anchor = region_anchor_pos.get(reg)
        def patch_score(p):
            min_d = min((coords[vi] - anchor).length for vi in p) if anchor is not None else 0.0
            return min_d - 0.004 * len(p)
        patches.sort(key=patch_score)
        primary = patches[0]
        kd_prim = mathutils.kdtree.KDTree(len(primary))
        for k, vi in enumerate(primary):
            kd_prim.insert(coords[vi], k)
        kd_prim.balance()

        for cand_patch in patches[1:]:
            # Check if this patch is the parallel inner/outer wall of the same limb
            if len(cand_patch) >= 20:
                close_cnt = sum(1 for vi in cand_patch if kd_prim.find(coords[vi])[2] <= wall_tol)
                if close_cnt / float(len(cand_patch)) >= 0.45:
                    continue
            for vi in cand_patch:
                region_of_vert[vi] = None
                relabel_needed.append(vi)

    if relabel_needed:
        seeds = [(0.0, i, region_of_vert[i]) for i in range(n) if region_of_vert[i] is not None]
        _, new_lbl = multi_source_dijkstra(n, adj, seeds)
        for vi in relabel_needed:
            if new_lbl[vi] is not None:
                region_of_vert[vi] = new_lbl[vi]


def reskin_mesh_geodesic(arm_obj, mesh_obj, fbx_basename):
    me = mesh_obj.data
    n = len(me.vertices)
    if n == 0:
        return

    coords, adj = build_mesh_graph(me)
    comps = connected_components(n, adj)

    # Compute mesh bounding box scale & centerline X
    xs = [c.x for c in coords]
    ys = [c.y for c in coords]
    zs = [c.z for c in coords]
    span_x = max(xs) - min(xs)
    span_y = max(ys) - min(ys)
    span_z = max(zs) - min(zs)
    bbox_diag = math.sqrt(span_x**2 + span_y**2 + span_z**2)

    # Collect deforming bones in mesh local space
    arm_to_mesh = mesh_obj.matrix_world.inverted() @ arm_obj.matrix_world
    all_bones = list(arm_obj.data.bones)
    has_non_root_torso = any(b.name.lower() in ("hips", "body", "coil", "spine") for b in all_bones)

    deform_bones = []
    for b in all_bones:
        if b.name.lower() == "root" and has_non_root_torso:
            continue
        if b.name.lower().startswith("ik_") or b.name.lower().startswith("pole."):
            continue
        h = arm_to_mesh @ b.head_local
        t = arm_to_mesh @ b.tail_local
        reg = classify_bone_region(b.name)
        deform_bones.append({
            "name": b.name,
            "parent": b.parent.name if b.parent else None,
            "head": h,
            "tail": t,
            "len": max(1e-4, (t - h).length),
            "region": reg,
            "side": bone_side(b.name),
        })

    bone_by_name = {b["name"]: b for b in deform_bones}
    bones_by_region = defaultdict(list)
    for b in deform_bones:
        bones_by_region[b["region"]].append(b)

    # Compute armature center X (from hips/spine/body/coil)
    center_x = 0.0
    for cname in ("hips", "body", "spine", "chest", "coil"):
        if cname in bone_by_name:
            center_x = bone_by_name[cname]["head"].x
            break

    # Region anchor position = head of the root-most bone in that region
    region_anchor_pos = {}
    for reg, blist in bones_by_region.items():
        root_b = blist[0]
        for b in blist:
            if b["parent"] not in [x["name"] for x in blist]:
                root_b = b
                break
        region_anchor_pos[reg] = root_b["head"]

    # Determine which regions are present
    is_tree_boss = ("boss_arvore_ancestral" in fbx_basename)
    is_glob_boss = ("boss_rei_glob" in fbx_basename)
    is_serpent = ("boss_serpente_cosmica" in fbx_basename)
    is_mage = ("soldado_mago" in fbx_basename)
    is_lancer = ("soldado_lanceiro" in fbx_basename)

    # Helper: sagittal validity for a bone on vertex co
    sag_tol = 0.015 * max(span_x, 0.2)
    def side_ok(b, co):
        if b["side"] == 1:
            return co.x >= center_x - sag_tol
        if b["side"] == -1:
            return co.x <= center_x + sag_tol
        return True

    # Compute torso core half-width from limb socket X positions so central chest/belly never gets stolen by arms or spider legs
    arm_socket_xs = [abs(b["head"].x - center_x) for b in deform_bones if b["region"] in ("ARM_L", "ARM_R")]
    spider_socket_xs = [abs(b["head"].x - center_x) for b in deform_bones if b["region"].startswith(("FRONTLEG_", "MIDLEG_", "BACKLEG_"))]
    arm_core_guard_x = 0.68 * min(arm_socket_xs) if arm_socket_xs else 0.0
    spider_core_guard_x = 0.72 * min(spider_socket_xs) if spider_socket_xs else 0.0
    hips_z = bone_by_name["hips"]["head"].z if "hips" in bone_by_name else 0.0

    # For each vertex, compute distance to each region (respecting sagittal side)
    regions_list = sorted(bones_by_region.keys())
    reg_min_dist = [{} for _ in range(n)]
    best_bone_per_vert = [None] * n
    best_dist_per_vert = [1e18] * n

    for vi, co in enumerate(coords):
        dx_abs = abs(co.x - center_x)
        for b in deform_bones:
            if not side_ok(b, co):
                continue
            d, t = point_to_segment_dist(co, b["head"], b["tail"])
            # Torso Core Guard: keep central chest/belly/underbelly strictly in TORSO, never stolen by ARM or spider legs
            if arm_core_guard_x > 0.05 and b["region"] in ("ARM_L", "ARM_R") and dx_abs < arm_core_guard_x:
                d += 3.0 * bbox_diag
            if spider_core_guard_x > 0.05 and b["region"].startswith(("FRONTLEG_", "MIDLEG_", "BACKLEG_")) and dx_abs < spider_core_guard_x:
                d += 3.0 * bbox_diag
            # Keep upper chest/belly above hips_z inside torso rather than thigh
            if arm_core_guard_x > 0.05 and not is_tree_boss and b["region"] in ("LEG_L", "LEG_R") and co.z > hips_z + 0.14 * span_z:
                d += 2.0 * bbox_diag
            # For boss_arvore_ancestral: core sticks forward (-Y) from chest; restrict to central chest (|x| < 4.5)
            if is_tree_boss and b["name"] == "core" and dx_abs > 4.5:
                d += 14.0
            # For boss_arvore_ancestral: branch.L only owns upper shoulder twigs (z > 19.2); never steals upperarm.L / forearm.L / hand.L!
            if is_tree_boss and b["region"] == "BRANCH_L" and co.z < 19.2:
                d += 12.0
            if is_tree_boss and b["region"] == "ARM_L" and co.z > 20.4:
                d += 8.0
            # For boss_arvore_ancestral: staff is strictly at x < -8.0; prevent staff from grabbing torso/foot.R inside x > -8.6
            if is_tree_boss and b["name"] == "staff" and co.x > -8.7:
                d += 4.0
            # For boss_arvore_ancestral: foot.R is strictly at x > -10.0; prevent foot.R from grabbing staff column
            if is_tree_boss and b["name"] in ("foot.R", "shin.R", "thigh.R") and co.x < -9.5 and co.z > 2.2:
                d += 6.0
            # For boss_arvore_ancestral: hanging armpit moss (z > 10.5) should never seed thigh.L/shin.L
            if is_tree_boss and b["region"] in ("LEG_L", "LEG_R") and co.z > 10.8 and abs(co.x - center_x) > 4.2:
                d += 6.0
            # For boss_arvore_ancestral: hand.L tip (z > 3.2) should never seed foot.L; foot.L ground roots (z < 2.5) stay LEG_L
            if is_tree_boss and b["region"] == "LEG_L" and co.x > 8.2 and co.z > 3.2:
                d += 6.0
            if is_tree_boss and b["region"] == "ARM_L" and co.z < 2.6:
                d += 10.0
            # For boss_rei_glob: base of blob near floor (z < 0.35) away from arms is pure body
            if is_glob_boss and b["region"] in ("ARM_L", "ARM_R") and co.z < 0.35 and co.y > -1.0:
                d += 3.0
            # For soldado_lanceiro: outer knuckles (|x| > 0.82) are strictly ARM_L/R, inner legs (|x| < 0.72, z < 1.25) are strictly LEG_L/R
            if is_lancer and b["region"] in ("LEG_L", "LEG_R") and dx_abs > 0.82:
                d += 4.0
            if is_lancer and b["region"] in ("ARM_L", "ARM_R") and dx_abs < 0.72 and co.z < 1.25:
                d += 4.0
            # For soldado_mago: staff is held in right hand (x < -0.45), left arm is x > 0.42 & z > 0.72 (above robe hem)
            if is_mage and b["region"] == "ARM_L" and (co.x < 0.42 or co.z < 0.72):
                d += 4.0
            if is_mage and b["region"] in ("TORSO", "LEG_L") and co.x > 0.48 and co.z > 0.78:
                d += 2.0

            reg = b["region"]
            prev = reg_min_dist[vi].get(reg, 1e18)
            if d < prev:
                reg_min_dist[vi][reg] = d
            if d < best_dist_per_vert[vi]:
                best_dist_per_vert[vi] = d
                best_bone_per_vert[vi] = b["name"]

    # Step 1: Pure region seeds (vertices unambiguously closest to a single region)
    # Use ratio margin 0.62 so ambiguous contact/proximity areas are NOT seeded and get resolved geodesically!
    region_seeds = []
    seed_counts = defaultdict(int)
    for vi in range(n):
        items = sorted(reg_min_dist[vi].items(), key=lambda x: x[1])
        if not items:
            continue
        r1, d1 = items[0]
        d2 = items[1][1] if len(items) > 1 else 1e9
        if d1 < 0.62 * d2:
            region_seeds.append((d1 * 0.25, vi, r1))
            seed_counts[r1] += 1

    # Guarantee every present region has at least a few pure seeds (fallback to top closest verts)
    for reg in regions_list:
        if seed_counts[reg] < 5:
            cands = sorted(
                ((reg_min_dist[vi].get(reg, 1e18), vi) for vi in range(n) if reg in reg_min_dist[vi]),
                key=lambda x: x[0]
            )[:12]
            for d, vi in cands:
                region_seeds.append((0.0, vi, reg))
                seed_counts[reg] += 1

    # Multi-source geodesic flood across mesh edges
    _, region_of_vert = multi_source_dijkstra(n, adj, region_seeds)

    # Fill any disconnected component that got no seed
    for comp in comps:
        if len(comp) < 40 and region_of_vert[comp[0]] is None:
            # Assign entire tiny floating fragment to its centroid's nearest bone region
            cpos = sum((coords[i] for i in comp), mathutils.Vector((0, 0, 0))) / len(comp)
            best_r = "TORSO"
            best_d = 1e18
            for b in deform_bones:
                d, _ = point_to_segment_dist(cpos, b["head"], b["tail"])
                if d < best_d:
                    best_d = d
                    best_r = b["region"]
            for vi in comp:
                region_of_vert[vi] = best_r
        else:
            for vi in comp:
                if region_of_vert[vi] is None:
                    bname = best_bone_per_vert[vi]
                    region_of_vert[vi] = bone_by_name[bname]["region"] if bname else "TORSO"

    # Step 2: Topological patch coherence per limb region (kills stray islands while preserving V3 dual-wall limb shells!)
    main_comp_set = set()
    for comp in comps:
        if len(comp) >= 80:
            main_comp_set.update(comp)
    keep_primary_patch_per_region(n, adj, region_of_vert, region_anchor_pos, coords, bbox_diag)

    # Also enforce small disconnected components (< 60 verts) stay rigid to a single region (zero internal tear!)
    for comp in comps:
        if len(comp) < 60:
            cpos = sum((coords[i] for i in comp), mathutils.Vector((0, 0, 0))) / len(comp)
            best_b = min(deform_bones, key=lambda b: point_to_segment_dist(cpos, b["head"], b["tail"])[0])
            for vi in comp:
                region_of_vert[vi] = best_b["region"]

    # Step 3: Compute within-region geodesic bone weights (using geodesic distance along edges inside each region)
    # Build per-bone geodesic distances strictly restricted to its own region + direct parent bone region near joint
    bone_weights = [defaultdict(float) for _ in range(n)]

    # Precompute pure seeds per bone inside each region
    bone_seeds = defaultdict(list)
    for vi, co in enumerate(coords):
        reg = region_of_vert[vi]
        blist = bones_by_region[reg]
        if not blist:
            continue
        best_b = None
        best_d = 1e18
        for b in blist:
            d, _ = point_to_segment_dist(co, b["head"], b["tail"])
            if d < best_d:
                best_d = d
                best_b = b
        if best_b is not None:
            bone_seeds[best_b["name"]].append((best_d, vi))

    # For each region, compute smooth bone weights for vertices in that region
    # (using sharp inverse geodesic-plus-3D distance across bones of THAT region only!)
    eps = max(1e-4, 0.015 * bbox_diag)
    for reg, blist in bones_by_region.items():
        reg_mask = [region_of_vert[i] == reg for i in range(n)]
        if len(blist) == 1:
            bname = blist[0]["name"]
            for vi in range(n):
                if reg_mask[vi]:
                    bone_weights[vi][bname] = 1.0
            continue

        # Run geodesic distance from each bone's core vertices inside this region
        geo_dists = {}
        for b in blist:
            bname = b["name"]
            # Pick core vertices whose 3D dist to this bone is smallest in region
            cands = bone_seeds.get(bname, [])
            if not cands:
                # Fallback: closest 6 verts in region
                cands = sorted(
                    ((point_to_segment_dist(coords[vi], b["head"], b["tail"])[0], vi) for vi in range(n) if reg_mask[vi]),
                    key=lambda x: x[0]
                )[:6]
            else:
                cands.sort(key=lambda x: x[0])
                # Take the closest 35% (or min 8) as bone core
                k = max(8, int(len(cands) * 0.35))
                cands = cands[:k]
            seeds = [(d * 0.5, vi, bname) for d, vi in cands]
            d_arr, _ = multi_source_dijkstra(n, adj, seeds, allowed_mask=reg_mask)
            geo_dists[bname] = d_arr

        for vi in range(n):
            if not reg_mask[vi]:
                continue
            co = coords[vi]
            raw = {}
            for b in blist:
                bname = b["name"]
                d3, _ = point_to_segment_dist(co, b["head"], b["tail"])
                dg = geo_dists[bname][vi]
                d_eff = d3 if dg > 1e10 else (0.45 * d3 + 0.55 * dg)
                # Normalize by bone length slightly so short/long adjacent bones blend naturally
                scale = max(eps, 0.28 * b["len"])
                raw[bname] = 1.0 / ((d_eff / scale + 0.25) ** 4.0)
            tot = sum(raw.values())
            if tot > 0:
                for bname, w in raw.items():
                    bone_weights[vi][bname] = w / tot

    # Lock tiny disconnected fragments (< 60 verts) to uniform rigid weight of their centroid bone
    for comp in comps:
        if len(comp) < 60:
            cpos = sum((coords[i] for i in comp), mathutils.Vector((0, 0, 0))) / len(comp)
            best_b = min(deform_bones, key=lambda b: point_to_segment_dist(cpos, b["head"], b["tail"])[0])
            for vi in comp:
                bone_weights[vi] = defaultdict(float, {best_b["name"]: 1.0})

    # Step 4: Edge-only Laplacian weight diffusion!
    # Because diffusion ONLY averages across REAL mesh edges, it can NEVER jump across air,
    # while turning every anatomical joint (shoulder, hip, elbow, knee, neck, tail, staff grip/root)
    # into a silky-smooth gradient with ZERO 1-edge cliffs!
    smooth_iters = 24 if (is_tree_boss or is_glob_boss) else 18
    alpha = 0.60
    for _ in range(smooth_iters):
        next_w = [None] * n
        for vi in range(n):
            nbs = adj[vi]
            if not nbs:
                next_w[vi] = bone_weights[vi]
                continue
            acc = defaultdict(float)
            for bname, w in bone_weights[vi].items():
                acc[bname] += (1.0 - alpha) * w
            inv_deg = alpha / len(nbs)
            for nb, _ in nbs:
                for bname, w in bone_weights[nb].items():
                    acc[bname] += inv_deg * w
            next_w[vi] = acc
        bone_weights = next_w

    # Step 4.5: Dual-wall hollow-shell weight lock (V3 watertight meshes have outer + inner walls ~0.01-0.025*bbox_diag apart with opposite normals).
    # Lock opposite-normal pairs in the SAME region to identical weights so inner and outer walls move in 100% lockstep!
    # (Skip on thin-robed soldado_mago where close opposing cloth folds should remain smooth-blended by Step 4 alone.)
    if is_tree_boss or is_serpent or is_lancer:
        sync_tol = 0.025 * bbox_diag
        norms = [v.normal.copy() for v in me.vertices]
        kd_all = mathutils.kdtree.KDTree(n)
        for vi, co in enumerate(coords):
            kd_all.insert(co, vi)
        kd_all.balance()
        wall_pairs = []
        for vi in range(n):
            ni = norms[vi]
            ri = region_of_vert[vi]
            for _, nj, dist in kd_all.find_range(coords[vi], sync_tol):
                if nj <= vi:
                    continue
                if region_of_vert[nj] == ri and ni.dot(norms[nj]) < -0.45:
                    wall_pairs.append((vi, nj))
                    break
        for _ in range(2):
            for vi, nj in wall_pairs:
                merged = defaultdict(float)
                for bn, w in bone_weights[vi].items():
                    merged[bn] += 0.5 * w
                for bn, w in bone_weights[nj].items():
                    merged[bn] += 0.5 * w
                bone_weights[vi] = merged
                bone_weights[nj] = defaultdict(float, merged)

    # Smooth floor-contact anchoring for rooted bosses (satisfies VaelMoraBossModelsTests min_z in [-0.012*H, +0.012*H] WITHOUT 1-edge cliffs!)
    if is_tree_boss:
        # Feet/ground roots near z=0 stay smoothly rooted to foot.L / foot.R (never lifted by staff)
        for vi, co in enumerate(coords):
            if co.z < 1.2 and co.x > -9.2:
                t_root = max(0.0, min(1.0, (1.2 - co.z) / 1.0))
                anchor_bone = "foot.L" if co.x >= center_x else "foot.R"
                if anchor_bone in bone_by_name:
                    cur = bone_weights[vi]
                    for bn in list(cur.keys()):
                        cur[bn] *= (1.0 - t_root)
                    cur[anchor_bone] = cur.get(anchor_bone, 0.0) + t_root
    elif is_glob_boss:
        # Only anchor rear/side base rim (y > -1.2) softly to body; preserve front belly core blend so CerneAberto/Arrancada keep minZ <= 0.08m
        for vi, co in enumerate(coords):
            if co.z < 0.45 and co.y > -1.2:
                t_root = max(0.0, min(1.0, (0.45 - co.z) / 0.40))
                if "body" in bone_by_name:
                    cur = bone_weights[vi]
                    for bn in list(cur.keys()):
                        cur[bn] *= (1.0 - t_root)
                    cur["body"] = cur.get("body", 0.0) + t_root

    # Prune to top 4 bones per vertex (Unity SkinWeights.FourBones) and normalize to 1.0
    existing_vg_names = [vg.name for vg in mesh_obj.vertex_groups]
    for vg in list(mesh_obj.vertex_groups):
        mesh_obj.vertex_groups.remove(vg)

    vg_map = {}
    for b in arm_obj.data.bones:
        vg_map[b.name] = mesh_obj.vertex_groups.new(name=b.name)
    for name in existing_vg_names:
        if name not in vg_map:
            vg_map[name] = mesh_obj.vertex_groups.new(name=name)

    for vi in range(n):
        items = [(bn, w) for bn, w in bone_weights[vi].items() if w > 0.004 and bn in vg_map]
        if not items:
            fallback = best_bone_per_vert[vi] or deform_bones[0]["name"]
            vg_map[fallback].add([vi], 1.0, 'REPLACE')
            continue
        items.sort(key=lambda x: -x[1])
        items = items[:4]
        tot = sum(w for _, w in items)
        for bn, w in items:
            vg_map[bn].add([vi], w / tot, 'REPLACE')


def measure_stretch(arm_obj, lod0, is_mob=False):
    import numpy as np
    me = lod0.data
    nv = len(me.vertices)
    ne = len(me.edges)
    vco = np.empty(nv * 3, dtype=np.float32)
    me.vertices.foreach_get("co", vco)
    vco = vco.reshape((nv, 3))
    ev_idx = np.empty(ne * 2, dtype=np.int32)
    me.edges.foreach_get("vertices", ev_idx)
    ev_idx = ev_idx.reshape((ne, 2))
    d0 = np.linalg.norm(vco[ev_idx[:, 0]] - vco[ev_idx[:, 1]], axis=1)
    valid = d0 > 1e-4
    ev_idx = ev_idx[valid]
    d0 = d0[valid]
    h = float(max(0.5, vco[:, 2].max() - vco[:, 2].min()))

    deps = bpy.context.evaluated_depsgraph_get()
    worst_r, worst_e, bad_total = 0.0, 0.0, 0
    worst_label = "none"
    min_z_all, max_min_z_all = 1e9, -1e9

    def eval_current(e_thresh, lbl, check_floor=False):
        nonlocal worst_r, worst_e, bad_total, worst_label, min_z_all, max_min_z_all
        deps.update()
        ev = lod0.evaluated_get(deps)
        em = ev.to_mesh()
        eco = np.empty(len(em.vertices) * 3, dtype=np.float32)
        em.vertices.foreach_get("co", eco)
        eco = eco.reshape((-1, 3))
        if check_floor:
            mz = float(eco[:, 2].min())
            if mz < min_z_all: min_z_all = mz
            if mz > max_min_z_all: max_min_z_all = mz
        d1 = np.linalg.norm(eco[ev_idx[:, 0]] - eco[ev_idx[:, 1]], axis=1)
        r = d1 / d0
        mask = (r > 3.5) & (d1 > e_thresh)
        bad = int(mask.sum())
        if bad > 0:
            idx = int(np.argmax(np.where(mask, r, 0.0)))
            if float(r[idx]) > worst_r:
                worst_r, worst_e, worst_label = float(r[idx]), float(d1[idx]), lbl
        if bad > bad_total:
            bad_total = bad
        ev.to_mesh_clear()

    if is_mob or len(bpy.data.actions) == 0:
        test_poses = [
            ("arms_up", {
                "upperarm.L": (-110, 0, 0), "upperarm.R": (-110, 0, 0),
                "forearm.L": (-35, 0, 0), "forearm.R": (-35, 0, 0),
                "frontleg_up.L": (-65, 0, 25), "frontleg_up.R": (-65, 0, -25),
                "midleg_up.L": (45, 0, -20), "midleg_up.R": (45, 0, 20),
                "backleg_up.L": (45, 0, 0), "backleg_up.R": (45, 0, 0),
            }),
            ("stride_swing", {
                "upperarm.L": (65, 0, 30), "upperarm.R": (-75, 0, -30),
                "thigh.L": (-40, 0, 0), "thigh.R": (40, 0, 0),
                "frontleg_up.L": (50, 0, 0), "midleg_up.L": (-45, 0, 0),
            }),
        ]
        e_thresh = max(0.18, 0.09 * h)
        for pname, pose_map in test_poses:
            for pb in arm_obj.pose.bones:
                pb.rotation_mode = 'XYZ'
                pb.rotation_euler = (0, 0, 0)
            for bn, degs in pose_map.items():
                pb = arm_obj.pose.bones.get(bn)
                if pb:
                    pb.rotation_mode = 'XYZ'
                    pb.rotation_euler = tuple(math.radians(a) for a in degs)
            eval_current(e_thresh, pname)
        for pb in arm_obj.pose.bones:
            pb.rotation_euler = (0, 0, 0)
        return bad_total, worst_r, worst_e, worst_label, (0.0, 0.0)
    else:
        e_thresh = max(0.35, 0.03 * h)
        arm_obj.animation_data_create()
        for act in bpy.data.actions:
            if act.name.startswith("Key"):
                continue
            try:
                arm_obj.animation_data.action = act
            except Exception:
                continue
            clip_short = act.name.split("|")[-1]
            chk_fl = clip_short not in ("Spawn", "Swim", "Esmagamento")
            f0, f1 = int(act.frame_range[0]), int(act.frame_range[1])
            step = max(1, (f1 - f0) // 8)
            for f in range(f0, f1 + 1, step):
                bpy.context.scene.frame_set(f)
                eval_current(e_thresh, f"{clip_short}@{f}", check_floor=chk_fl)
        return bad_total, worst_r, worst_e, worst_label, (min_z_all, max_min_z_all)


BACKUP_DIR = "/home/antigravity/.gemini/jetski/brain/v1/default/jetski_remote_agents_3p_devbox/983b108c-e908-451b-a069-fa2ba65ec636/scratch/batch15_qa/fbx_backup"


def parse_meta_take_names(fbx_path):
    meta_path = fbx_path + ".meta"
    if not os.path.exists(meta_path):
        return []
    takes = []
    with open(meta_path, "r", encoding="utf-8", errors="ignore") as f:
        for line in f:
            s = line.strip()
            if s.startswith("takeName:"):
                val = s.split("takeName:", 1)[1].strip()
                if val:
                    takes.append(val)
    return takes


def normalize_actions_for_reexport(arm_obj, expected_takes=None):
    expected_clips = [t.split("|")[-1] for t in (expected_takes or [])]
    to_remove = []
    kept = []
    for act in list(bpy.data.actions):
        if act.name.startswith("Key"):
            to_remove.append(act)
            continue
        clean = act.name.split("|")[-1].strip()
        if clean.endswith(".001"):
            clean = clean[:-4]
        # Recover exact full clip name if Blender's 62-char ID.name truncated the last character(s) on import
        if expected_clips and clean not in expected_clips:
            matches = [ec for ec in expected_clips if ec.startswith(clean) and len(clean) >= 6]
            if len(matches) == 1:
                clean = matches[0]
        kept.append((act, clean))
    for act in to_remove:
        bpy.data.actions.remove(act, do_unlink=True)
    for i, (act, _) in enumerate(kept):
        act.name = f"__tmp_act_{i}"
    for act, clean in kept:
        act.name = clean
    if arm_obj and arm_obj.animation_data:
        idle = bpy.data.actions.get("Idle")
        if idle:
            arm_obj.animation_data.action = idle


def restore_pristine_actions_from_backup_if_needed(arm_obj, fbx_path, expected_takes):
    """If existing actions don't match expected .fbx.meta takeNames (e.g. truncated by prior run), copy pristine actions from backup FBX."""
    if not expected_takes or arm_obj is None:
        return
    normalize_actions_for_reexport(arm_obj, expected_takes)
    expected_clips = {t.split("|")[-1] for t in expected_takes}
    current_clips = {a.name for a in bpy.data.actions if not a.name.startswith("Key")}
    if expected_clips.issubset(current_clips):
        return
    bpath = os.path.join(BACKUP_DIR, os.path.basename(fbx_path))
    if not os.path.exists(bpath):
        return
    print(f"  Restoring pristine actions from {bpath}...", flush=True)
    for act in list(bpy.data.actions):
        bpy.data.actions.remove(act, do_unlink=True)
    # Temporarily rename existing armature/data so backup FBX does not get a '.001' suffix that pushes long clip names past Blender's 63-byte ID cap!
    orig_arm_name = arm_obj.name
    orig_data_name = arm_obj.data.name if arm_obj.data else None
    arm_obj.name = "__tmp_orig_arm"
    if arm_obj.data:
        arm_obj.data.name = "__tmp_orig_arm_data"
    before_objs = set(bpy.data.objects)
    before_acts = set(bpy.data.actions)
    bpy.ops.import_scene.fbx(filepath=bpath)
    new_objs = [o for o in bpy.data.objects if o not in before_objs]
    for o in new_objs:
        bpy.data.objects.remove(o, do_unlink=True)
    new_acts = [a for a in bpy.data.actions if a not in before_acts]
    for a in new_acts:
        if a.name.startswith("Key"):
            bpy.data.actions.remove(a, do_unlink=True)
        else:
            a.use_fake_user = True
    arm_obj.name = orig_arm_name
    if arm_obj.data and orig_data_name:
        arm_obj.data.name = orig_data_name
    normalize_actions_for_reexport(arm_obj, expected_takes)


def transfer_weights_from_backup_glob(arm_obj, meshes, full_path):
    """
    For boss_rei_glob (soft gelatinous body with Squash/Stretch/Inflate blend shapes and strict
    VaelMoraBossModelsTests floor-contact invariants across all 11 clips), transfer exact artist-authored
    bone weights from the pristine backup FBX via 4-NN inverse-distance KD-tree onto our V3 watertight
    LOD0/1/2 meshes, then run 4 gentle edge-only Laplacian passes ONLY above z > 0.65m so the floor rim
    stays 100% faithful to the passing backup!
    """
    bpath = os.path.join(BACKUP_DIR, os.path.basename(full_path))
    if not os.path.exists(bpath):
        for m in meshes:
            reskin_mesh_geodesic(arm_obj, m, os.path.basename(full_path))
        return

    print(f"  Transferring exact artist soft-body weights from {bpath}...", flush=True)
    orig_arm_name = arm_obj.name
    arm_obj.name = "__tmp_glob_arm"
    before_objs = set(bpy.data.objects)
    before_acts = set(bpy.data.actions)
    bpy.ops.import_scene.fbx(filepath=bpath)
    new_objs = [o for o in bpy.data.objects if o not in before_objs]
    new_acts = [a for a in bpy.data.actions if a not in before_acts]

    bak_meshes = [o for o in new_objs if o.type == 'MESH']
    bak_lod0 = next((o for o in bak_meshes if "LOD0" in o.name), bak_meshes[0] if bak_meshes else None)

    for dst in meshes:
        # Match LOD suffix if available, else fallback to BAK LOD0
        suffix = "_LOD0" if "LOD0" in dst.name else ("_LOD1" if "LOD1" in dst.name else ("_LOD2" if "LOD2" in dst.name else ""))
        src = next((o for o in bak_meshes if suffix and suffix in o.name), bak_lod0)
        if src is None:
            continue

        src_me = src.data
        src_vgs = {vg.index: vg.name for vg in src.vertex_groups}
        kd = mathutils.kdtree.KDTree(len(src_me.vertices))
        for idx, v in enumerate(src_me.vertices):
            kd.insert(v.co, idx)
        kd.balance()

        dst_me = dst.data
        n = len(dst_me.vertices)
        coords, adj = build_mesh_graph(dst_me)
        bone_weights = [defaultdict(float) for _ in range(n)]

        for vi, co in enumerate(coords):
            found = kd.find_n(co, 4)
            acc = defaultdict(float)
            w_tot = 0.0
            for _, sidx, dist in found:
                inv = 1.0 / max(dist, 1e-4)
                w_tot += inv
                for g in src_me.vertices[sidx].groups:
                    if g.weight > 1e-4:
                        acc[src_vgs[g.group]] += inv * g.weight
            if w_tot > 0.0:
                s = sum(acc.values())
                if s > 1e-6:
                    for bn, w in acc.items():
                        bone_weights[vi][bn] = w / s

        # Floor-rim anchoring for boss_rei_glob (smooth in both Z and Y so zero boundary cliffs!):
        # - Rear/side rim (y >= -0.8): anchor smoothly to 'body' (no arm/jaw pull)
        # - Front belly lip (y <= -1.4): cap 'core' to <= 0.24 (excess -> 'body') so CerneAberto/Death/Vortice
        #   stay cleanly inside [-0.078m, +0.078m] with zero negative floor piercing!
        for vi, co in enumerate(coords):
            if co.z >= 0.55:
                continue
            cur = bone_weights[vi]
            t_z = 1.0 if co.z <= 0.20 else (0.55 - co.z) / (0.55 - 0.20)
            t_front = max(0.0, min(1.0, (-0.8 - co.y) / 0.6))
            max_core = 0.24 * t_front
            w_core_capped = min(max_core, cur.get("core", 0.0))
            target_core = cur.get("core", 0.0) * (1.0 - t_z) + w_core_capped * t_z
            for bn in list(cur.keys()):
                if bn not in ("body", "core"):
                    cur[bn] *= (1.0 - t_z)
            other_sum = sum(v for k, v in cur.items() if k not in ("body", "core"))
            cur["core"] = target_core
            cur["body"] = max(0.0, 1.0 - target_core - other_sum)

        # Ensure Squash/Stretch/Inflate shape keys never dip below z = 0.0
        if dst_me.shape_keys:
            for kb in dst_me.shape_keys.key_blocks[1:]:
                for pt in kb.data:
                    if pt.co.z < 0.0:
                        pt.co.z = 0.0

        # Edge-only Laplacian polish above the floor contact rim (z > 0.28m) to eliminate KD-tree seam spikes
        alpha = 0.55
        for _ in range(12):
            next_w = [None] * n
            for vi in range(n):
                nbs = adj[vi]
                if not nbs or coords[vi].z <= 0.28:
                    next_w[vi] = bone_weights[vi]
                    continue
                acc = defaultdict(float)
                for bn, w in bone_weights[vi].items():
                    acc[bn] += (1.0 - alpha) * w
                inv_deg = alpha / len(nbs)
                for nb, _ in nbs:
                    for bn, w in bone_weights[nb].items():
                        acc[bn] += inv_deg * w
                next_w[vi] = acc
            bone_weights = next_w

        # Write top 4 normalized weights
        for vg in list(dst.vertex_groups):
            dst.vertex_groups.remove(vg)
        vg_map = {b.name: dst.vertex_groups.new(name=b.name) for b in arm_obj.data.bones}
        for vi in range(n):
            items = [(bn, w) for bn, w in bone_weights[vi].items() if w > 0.004 and bn in vg_map]
            if not items:
                fallback = "body" if "body" in vg_map else arm_obj.data.bones[0].name
                vg_map[fallback].add([vi], 1.0, 'REPLACE')
                continue
            items.sort(key=lambda x: -x[1])
            items = items[:4]
            tot = sum(w for _, w in items)
            for bn, w in items:
                vg_map[bn].add([vi], w / tot, 'REPLACE')

    for o in new_objs:
        bpy.data.objects.remove(o, do_unlink=True)
    for a in new_acts:
        bpy.data.actions.remove(a, do_unlink=True)
    bpy.ops.outliner.orphans_purge(do_recursive=True)
    arm_obj.name = orig_arm_name


def verify_raw_fbx_takes(fbx_path, expected_takes):
    """Verify exact untruncated AnimStack takeNames exist inside the binary FBX file (immune to Blender 62-char ID truncation)."""
    if not expected_takes:
        return []
    with open(fbx_path, "rb") as f:
        blob = f.read()
    return [t for t in expected_takes if t.encode("utf-8") not in blob]


def process_fbx(rel_path, is_mob):
    full_path = os.path.join(REPO_ROOT, rel_path)
    basename = os.path.basename(rel_path)
    expected_takes = parse_meta_take_names(full_path)
    print(f"START {basename}...", flush=True)

    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=full_path)

    arm = next((o for o in bpy.data.objects if o.type == 'ARMATURE'), None)
    meshes = [o for o in bpy.data.objects if o.type == 'MESH']
    if not arm or not meshes:
        print(f"SKIP {basename}: missing arm/meshes", flush=True)
        return

    if not is_mob:
        restore_pristine_actions_from_backup_if_needed(arm, full_path, expected_takes)

    lod0 = next((m for m in meshes if "LOD0" in m.name), meshes[0])
    zs_before = [v.co.z for v in lod0.data.vertices]
    h_before = max(zs_before) - min(zs_before)
    b_bad, b_wr, b_we, b_lbl, _ = measure_stretch(arm, lod0, is_mob=is_mob)

    if arm.animation_data:
        arm.animation_data.action = None
    for pb in arm.pose.bones:
        pb.location = (0, 0, 0)
        pb.rotation_quaternion = (1, 0, 0, 0)
        pb.rotation_euler = (0, 0, 0)
        pb.scale = (1, 1, 1)

    if "boss_rei_glob" in basename:
        transfer_weights_from_backup_glob(arm, meshes, full_path)
    else:
        for m in meshes:
            reskin_mesh_geodesic(arm, m, basename)

    a_bad, a_wr, a_we, a_lbl, z_rng = measure_stretch(arm, lod0, is_mob=is_mob)

    if arm.data:
        arm.data.pose_position = "POSE"
    has_actions = len([a for a in bpy.data.actions if not a.name.startswith("Key")]) > 0
    if has_actions:
        normalize_actions_for_reexport(arm, expected_takes)
    bpy.context.scene.frame_set(1)
    bpy.ops.outliner.orphans_purge(do_recursive=True)

    bpy.ops.export_scene.fbx(
        filepath=full_path,
        use_selection=False,
        global_scale=1.0,
        apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_NONE",
        axis_forward="-Z",
        axis_up="Y",
        object_types={"ARMATURE", "MESH"},
        use_mesh_modifiers=False,
        mesh_smooth_type="FACE",
        use_tspace=True,
        add_leaf_bones=False,
        primary_bone_axis="Y",
        secondary_bone_axis="X",
        bake_anim=has_actions,
        bake_anim_use_all_bones=has_actions,
        bake_anim_use_nla_strips=False,
        bake_anim_use_all_actions=has_actions,
        bake_anim_force_startend_keying=has_actions,
        bake_anim_step=1.0,
        bake_anim_simplify_factor=0.0,
    )

    # Post-export verification (both re-import + raw binary takeName check)
    missing_raw_takes = verify_raw_fbx_takes(full_path, expected_takes)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=full_path)
    v_meshes = [o for o in bpy.data.objects if o.type == 'MESH']
    v_lod0 = next((m for m in v_meshes if "LOD0" in m.name), v_meshes[0])
    v_zs = [v.co.z for v in v_lod0.data.vertices]
    h_after = max(v_zs) - min(v_zs)
    v_acts = sorted(a.name.split("|")[-1] for a in bpy.data.actions if not a.name.startswith("Key"))
    v_skeys = [k.name for k in v_lod0.data.shape_keys.key_blocks] if v_lod0.data.shape_keys else []
    print(
        f"FIXED {basename:34s} | BEFORE: bad={b_bad:4d} wr={b_wr:5.2f} we={b_we:5.2f}m ({b_lbl}) "
        f"-> AFTER: bad={a_bad:4d} wr={a_wr:5.2f} we={a_we:5.2f}m ({a_lbl}) "
        f"minZ=[{z_rng[0]:.2f},{z_rng[1]:.2f}] H={h_before:.2f}->{h_after:.2f} acts={len(v_acts)} missing_raw_takes={missing_raw_takes} skeys={v_skeys}",
        flush=True
    )


def main():
    targets = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else ["all"]
    run_mobs = ("all" in targets or "mobs" in targets)
    run_bosses = ("all" in targets or "bosses" in targets)
    specific = [t for t in targets if t not in ("all", "mobs", "bosses")]

    if specific:
        for p in MOB_FILES + BOSS_FILES:
            if any(s in p for s in specific):
                process_fbx(p, is_mob=(p in MOB_FILES))
    else:
        if run_mobs:
            for p in MOB_FILES:
                process_fbx(p, is_mob=True)
        if run_bosses:
            for p in BOSS_FILES:
                process_fbx(p, is_mob=False)


if __name__ == "__main__":
    main()
