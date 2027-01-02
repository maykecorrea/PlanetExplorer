import math
import os
import sys
import json
import bpy
from mathutils import Vector, Euler, Quaternion, Matrix
from mathutils.kdtree import KDTree

import tempfile
_SCRIPTS_DIR = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
if _SCRIPTS_DIR not in sys.path:
    sys.path.insert(0, _SCRIPTS_DIR)
_REPO_ROOT = os.path.dirname(os.path.dirname(_SCRIPTS_DIR))
import mount_anat_common as C

MOUNT_ID = "mount_astral_siren_leviathan"
SRC_FBX = os.environ.get(
    "MOUNT_SRC_FBX",
    os.path.join(
        os.environ.get("MOUNT_CLEAN_SRC_DIR", os.path.join(tempfile.gettempdir(), "mounts_clean_src")),
        f"{MOUNT_ID}.fbx",
    ),
)
OUT_FBX = os.environ.get(
    "MOUNT_OUT_FBX",
    os.path.join(_REPO_ROOT, "Game", "Assets", "Resources", "Models", "Mounts", f"{MOUNT_ID}.fbx"),
)
OUT_QA = os.environ.get(
    "MOUNT_QA_PNG",
    os.path.join(
        os.environ.get("MOUNT_QA_DIR", os.path.join(tempfile.gettempdir(), "mounts_qa")),
        f"{MOUNT_ID}_qa.png",
    ),
)
MAT_NAME = f"Mat_{MOUNT_ID}"

# ---------------------------------------------------------------------------
# Refined 17-bone anatomical rig (Blender Z-up, facing -Y, Left=+X, Right=-X)
# Exact required hierarchy:
#   Root -> Body -> {
#     LowerCoil_1 -> LowerCoil_2,
#     Tail_1 -> Tail_2 -> Tail_3 -> Tail_4,
#     Torso -> {
#       Arm_L_1 -> Arm_L_2,
#       Arm_R_1 -> Arm_R_2,
#       Head -> Hair_1 -> Hair_2 -> Hair_3
#     }
#   }
# Note: LowerCoil_1 is parented to Body per hierarchy spec, and starts at
# Tail_4's exact tail position. During baking, LowerCoil_1's basis transform
# is FK-synced every frame to Tail_4's animated tip + its own wave lag so
# there is zero seam gap along the continuous serpent S-coil.
# ---------------------------------------------------------------------------
BONE_SPECS = [
    ("Root",        None,          ( 0.00,  0.00, 0.00), ( 0.00,  0.00, 1.85)),
    ("Body",        "Root",        (-0.06, -0.58, 1.85), (-0.06,  0.18, 1.86)),
    ("Tail_1",      "Body",        (-0.06,  0.18, 1.86), (-0.02,  0.86, 1.84)),
    ("Tail_2",      "Tail_1",      (-0.02,  0.86, 1.84), (-0.02,  0.94, 1.18)),
    ("Tail_3",      "Tail_2",      (-0.02,  0.94, 1.18), ( 0.04,  0.18, 1.07)),
    ("Tail_4",      "Tail_3",      ( 0.04,  0.18, 1.07), (-0.04, -0.66, 1.16)),
    ("LowerCoil_1", "Body",        (-0.04, -0.66, 1.16), (-0.02, -0.96, 0.72)),
    ("LowerCoil_2", "LowerCoil_1", (-0.02, -0.96, 0.72), ( 0.20, -0.82, 0.16)),
    ("Torso",       "Body",        (-0.06, -0.84, 1.94), (-0.05, -0.88, 2.66)),
    ("Arm_L_1",     "Torso",       ( 0.18, -0.89, 2.48), ( 0.44, -0.84, 2.11)),
    ("Arm_L_2",     "Arm_L_1",     ( 0.44, -0.84, 2.11), ( 0.88, -1.04, 1.77)),
    ("Arm_R_1",     "Torso",       (-0.34, -0.89, 2.49), (-0.61, -0.86, 2.10)),
    ("Arm_R_2",     "Arm_R_1",     (-0.61, -0.86, 2.10), (-1.06, -1.04, 1.77)),
    ("Head",        "Torso",       (-0.05, -0.90, 2.66), (-0.05, -0.96, 3.22)),
    ("Hair_1",      "Head",        ( 0.02, -0.68, 3.06), ( 0.32, -0.40, 3.12)),
    ("Hair_2",      "Hair_1",      ( 0.32, -0.40, 3.12), ( 0.62, -0.18, 3.12)),
    ("Hair_3",      "Hair_2",      ( 0.62, -0.18, 3.12), ( 0.96,  0.16, 3.16)),
]

BONE_BY_NAME = {b[0]: (Vector(b[2]), Vector(b[3])) for b in BONE_SPECS}

# Ordered continuous S-curve chain from Body through LowerCoil_2
SPINE_CHAIN = ["Body", "Tail_1", "Tail_2", "Tail_3", "Tail_4", "LowerCoil_1", "LowerCoil_2"]
HAIR_CHAIN = ["Hair_1", "Hair_2", "Hair_3"]

# Graceful +45 deg uncoil baked into the rest mesh/armature (Dist C keeps Tail_2 gentle
# so the galaxy swirl stays crisp and peak animated stretch vs original sculpt stays ~2.39x).
UNCOIL_TOTAL_DEG = 45.0
UNCOIL_DIST = {
    "Tail_1": 0.05,
    "Tail_2": 0.12,
    "Tail_3": 0.25,
    "Tail_4": 0.24,
    "LowerCoil_1": 0.18,
    "LowerCoil_2": 0.16,
}

# Constant per-clip Z lifts (keeps dz_ptp unchanged) so mesh_minZ stays >= 0.000m across all frames.
CLIP_BASE_Z_LIFT = {
    "Idle": 0.098,
    "Run": 0.158,
    "Fly": 0.198,
}


def _seg_dist_param(p, a, b):
    ab = b - a
    denom = ab.length_squared
    if denom < 1e-10:
        return (p - a).length, 0.0
    t = max(0.0, min(1.0, (p - a).dot(ab) / denom))
    proj = a + ab * t
    return (p - proj).length, t


def _add_weight(wdict, bname, w):
    if w > 1e-6:
        wdict[bname] = wdict.get(bname, 0.0) + w


def _chain_blend_weights(p, chain_nodes, sigma=0.22):
    """Smooth Gaussian distance blending restricted to a winning segment and its neighbors."""
    # Precompute cumulative arc-length along chain
    pts = [chain_nodes[0][1]] + [n[2] for n in chain_nodes]
    cum = [0.0]
    for i in range(len(pts) - 1):
        cum.append(cum[-1] + (pts[i + 1] - pts[i]).length)
    total_len = cum[-1]

    best_idx = 0
    best_d = 1e9
    best_s = 0.0
    for i, (bname, h, t) in enumerate(chain_nodes):
        d, u = _seg_dist_param(p, h, t)
        if d < best_d:
            best_d = d
            best_idx = i
            best_s = cum[i] + u * (cum[i + 1] - cum[i])

    # Blend smoothly across segment joints using Gaussian centered on each bone's arc interval
    wdict = {}
    for i, (bname, h, t) in enumerate(chain_nodes):
        s0, s1 = cum[i], cum[i + 1]
        if s0 <= best_s <= s1:
            ds = 0.0
        elif best_s < s0:
            ds = s0 - best_s
        else:
            ds = best_s - s1
        # Only blend adjacent bones (keeps curves clean and max 3-4 weights)
        if abs(i - best_idx) <= 1:
            w = math.exp(-(ds * ds) / (2.0 * sigma * sigma))
            if w > 1e-4:
                wdict[bname] = w
    if not wdict:
        wdict[chain_nodes[best_idx][0]] = 1.0
    return wdict


import collections


def _build_welded_graph(obj, weld_dist=0.012):
    """Build spatially welded vertex classes and adjacency graph for topological gating."""
    verts = obj.data.vertices
    n = len(verts)
    parent = list(range(n))

    def find(a):
        while parent[a] != a:
            parent[a] = parent[parent[a]]
            a = parent[a]
        return a

    def union(a, b):
        ra, rb = find(a), find(b)
        if ra != rb:
            parent[rb] = ra

    # Weld ONLY spatially coincident vertices (UV seams); keep mesh edges in adj for BFS gating.
    kd = KDTree(n)
    for i, v in enumerate(verts):
        kd.insert(v.co, i)
    kd.balance()
    for i, v in enumerate(verts):
        for _, j, _ in kd.find_range(v.co, weld_dist):
            if j > i:
                union(i, j)

    rep = [find(i) for i in range(n)]
    adj = collections.defaultdict(set)
    for e in obj.data.edges:
        a, b = rep[e.vertices[0]], rep[e.vertices[1]]
        if a != b:
            adj[a].add(b)
            adj[b].add(a)
    return rep, adj


def _bfs_blocked_y(rep, adj, verts, seed_vi, block_y=0.45):
    seed = rep[seed_vi]
    seen = {seed}
    q = collections.deque([seed])
    while q:
        u = q.popleft()
        for w in adj[u]:
            if w in seen or verts[w].co.y > block_y:
                continue
            seen.add(w)
            q.append(w)
    return seen


def _eval_main_vertex_weights(p, region):
    """Anatomically and topologically gated continuous weights (zero UV-seam cracks)."""
    w = {}

    # 1) LOWER COIL & FLUKE (topologically proven via welded BFS from fluke tip, y <= 0.45)
    if region == "LOWER":
        lower_nodes = [(bn, *BONE_BY_NAME[bn]) for bn in ["Tail_3", "Tail_4", "LowerCoil_1", "LowerCoil_2"]]
        return _chain_blend_weights(p, lower_nodes, sigma=0.28)

    # 2) REAR BEND (Y > 0.44: upper trunk smoothly turns down into lower coil!)
    if region == "REAR":
        rear_nodes = [(bn, *BONE_BY_NAME[bn]) for bn in ["Body", "Tail_1", "Tail_2", "Tail_3", "Tail_4"]]
        cw = _chain_blend_weights(p, rear_nodes, sigma=0.28)
        # Keep the rear dorsal edge closest to saddle firmly anchored to Body/Tail_1
        if p.z > 1.98 and p.y < 0.60:
            sb = C.smoothstep(0.60, 0.44, p.y) * 0.70
            out = {bn: val * (1.0 - sb) for bn, val in cw.items()}
            _add_weight(out, "Body", sb)
            return out
        return cw

    # 3) HAIR & HEAD (Z >= 2.60)
    if p.z >= 2.60:
        neck_head = C.smoothstep(2.58, 2.78, p.z)
        hair_gate = C.smoothstep(-0.77, -0.58, p.y)
        # Right-side sweeping locks (x < -0.12, behind face): gentle Head <-> Hair_1 sway only
        if p.x < -0.12 and p.y < -0.28:
            right_sway = hair_gate * C.smoothstep(-0.76, -0.34, p.y) * 0.62
            _add_weight(w, "Head", neck_head * (1.0 - right_sway))
            _add_weight(w, "Hair_1", neck_head * right_sway)
            _add_weight(w, "Torso", 1.0 - neck_head)
            return w

        if hair_gate > 0.01:
            h_nodes = [
                ("Head",   Vector((-0.05, -0.82, 3.04)), Vector((0.02, -0.68, 3.06))),
                ("Hair_1", *BONE_BY_NAME["Hair_1"]),
                ("Hair_2", *BONE_BY_NAME["Hair_2"]),
                ("Hair_3", *BONE_BY_NAME["Hair_3"]),
            ]
            hw = _chain_blend_weights(p, h_nodes, sigma=0.22)
            out = {}
            for bn, val in hw.items():
                if bn == "Head":
                    out["Head"] = out.get("Head", 0.0) + val * neck_head
                else:
                    eff = val * hair_gate * neck_head
                    out[bn] = out.get(bn, 0.0) + eff
                    out["Head"] = out.get("Head", 0.0) + val * (1.0 - hair_gate) * neck_head
            _add_weight(out, "Torso", (1.0 - neck_head))
            return out

        _add_weight(w, "Head", neck_head)
        _add_weight(w, "Torso", 1.0 - neck_head)
        return w

    # 4) SADDLE & UPPER TRUNK (Y >= -0.58, guaranteed UPPER region — includes stirrups!)
    if p.y >= -0.58:
        t_rear = C.smoothstep(0.18, 0.46, p.y)
        t_torso = C.smoothstep(-0.46, -0.78, p.y) * C.smoothstep(1.74, 2.08, p.z)
        _add_weight(w, "Tail_1", t_rear * (1.0 - t_torso))
        _add_weight(w, "Body", (1.0 - t_rear) * (1.0 - t_torso))
        _add_weight(w, "Torso", t_torso)
        return w

    # 5) FRONT UPPER BODY: Torso, Waist->Body, Hip Fins (all UPPER!), Neck->Head, and Arms!
    # Smooth shoulder-to-arm blending with zero hard boolean steps
    arm_z_gate = C.smoothstep(1.56, 1.72, p.z)
    arm_y_gate = C.smoothstep(-0.56, -0.74, p.y)
    if arm_z_gate > 0.01 and arm_y_gate > 0.01:
        # Left arm (Siren's left, +X)
        if p.x > 0.14:
            d1, u1 = _seg_dist_param(p, *BONE_BY_NAME["Arm_L_1"])
            d2, u2 = _seg_dist_param(p, *BONE_BY_NAME["Arm_L_2"])
            d_arm = min(d1, d2)
            if d_arm < 0.34:
                sh_fade = C.smoothstep(0.14, 0.34, p.x)
                # Smooth forearm/fin blend across elbow
                if d2 < d1:
                    elbow_t = C.smoothstep(0.0, 0.35, u2)
                    w_l2 = 0.5 + 0.5 * elbow_t
                else:
                    elbow_t = C.smoothstep(0.62, 1.0, u1)
                    w_l2 = 0.5 * elbow_t
                w_l1 = 1.0 - w_l2
                # Smoothly keep lower medial hip-fin on Torso/Body instead of hard boolean cut
                hip_guard = 1.0 - (1.0 - C.smoothstep(0.32, 0.54, p.x)) * C.smoothstep(2.12, 1.88, p.z)
                arm_fade = sh_fade * arm_z_gate * arm_y_gate * hip_guard * C.smoothstep(0.34, 0.16, d_arm)
                if arm_fade > 0.005:
                    w_torso_base = C.smoothstep(1.70, 2.02, p.z)
                    _add_weight(w, "Arm_L_1", arm_fade * w_l1)
                    _add_weight(w, "Arm_L_2", arm_fade * w_l2)
                    _add_weight(w, "Torso", (1.0 - arm_fade) * w_torso_base)
                    _add_weight(w, "Body", (1.0 - arm_fade) * (1.0 - w_torso_base))
                    return w

        # Right arm (Siren's right, -X)
        if p.x < -0.28:
            d1, u1 = _seg_dist_param(p, *BONE_BY_NAME["Arm_R_1"])
            d2, u2 = _seg_dist_param(p, *BONE_BY_NAME["Arm_R_2"])
            d_arm = min(d1, d2)
            if d_arm < 0.34:
                sh_fade = C.smoothstep(-0.28, -0.48, p.x)
                if d2 < d1:
                    elbow_t = C.smoothstep(0.0, 0.35, u2)
                    w_r2 = 0.5 + 0.5 * elbow_t
                else:
                    elbow_t = C.smoothstep(0.62, 1.0, u1)
                    w_r2 = 0.5 * elbow_t
                w_r1 = 1.0 - w_r2
                hip_guard = 1.0 - (1.0 - C.smoothstep(-0.46, -0.68, p.x)) * C.smoothstep(2.12, 1.88, p.z)
                arm_fade = sh_fade * arm_z_gate * arm_y_gate * hip_guard * C.smoothstep(0.34, 0.16, d_arm)
                if arm_fade > 0.005:
                    w_torso_base = C.smoothstep(1.70, 2.02, p.z)
                    _add_weight(w, "Arm_R_1", arm_fade * w_r1)
                    _add_weight(w, "Arm_R_2", arm_fade * w_r2)
                    _add_weight(w, "Torso", (1.0 - arm_fade) * w_torso_base)
                    _add_weight(w, "Body", (1.0 - arm_fade) * (1.0 - w_torso_base))
                    return w

    # Torso / waist / hip fins -> smooth transition into Body below waist belt (z=1.94)
    w_torso = C.smoothstep(1.70, 2.04, p.z)
    w_head = C.smoothstep(2.55, 2.66, p.z)
    _add_weight(w, "Head", w_head * w_torso)
    _add_weight(w, "Torso", (1.0 - w_head) * w_torso)
    _add_weight(w, "Body", 1.0 - w_torso)
    return w


def _smooth_weights_on_welded_graph(obj, weights, main_isl, rep, adj, iters=3, alpha=0.45):
    """Smooth weights along welded edges so UV seams stay synchronized and zero hard creases exist."""
    verts = obj.data.vertices
    # Build per-rep average initial weight on main island (prevents UV-seam divergence)
    rep_w = {}
    rep_cnt = {}
    for vi in main_isl:
        r = rep[vi]
        d = rep_w.setdefault(r, {})
        for bn, val in weights[vi].items():
            d[bn] = d.get(bn, 0.0) + val
        rep_cnt[r] = rep_cnt.get(r, 0) + 1
    for r, d in rep_w.items():
        inv = 1.0 / rep_cnt[r]
        for bn in d:
            d[bn] *= inv

    for _ in range(iters):
        nxt = {}
        for r, cur in rep_w.items():
            p = verts[r].co
            # Keep saddle seat core crisp on Body
            if -0.45 <= p.y <= 0.14 and 1.98 <= p.z <= 2.55 and -0.45 <= p.x <= 0.25:
                nxt[r] = cur
                continue
            nbrs = [u for u in adj.get(r, ()) if u in rep_w]
            if not nbrs:
                nxt[r] = cur
                continue
            avg = {}
            inv = 1.0 / len(nbrs)
            for u in nbrs:
                for bn, val in rep_w[u].items():
                    avg[bn] = avg.get(bn, 0.0) + val * inv
            merged = {}
            keys = set(cur.keys()) | set(avg.keys())
            for bn in keys:
                val = (1.0 - alpha) * cur.get(bn, 0.0) + alpha * avg.get(bn, 0.0)
                if val > 1e-4:
                    merged[bn] = val
            s = sum(merged.values())
            nxt[r] = {bn: val / s for bn, val in merged.items()} if s > 0 else cur
        rep_w = nxt

    for vi in main_isl:
        weights[vi] = dict(rep_w[rep[vi]])


def assign_weights_with_islands(obj, arm_obj):
    verts = obj.data.vertices
    n = len(verts)
    islands = C.compute_welded_islands(obj, weld_dist=0.012)
    islands.sort(key=len, reverse=True)

    main_isl = islands[0]
    weights = [None] * n

    # Build welded topological graph to separate upper hip fins vs lower serpent coil with 0 cross edges!
    rep, adj = _build_welded_graph(obj, weld_dist=0.012)
    v_fluke = min(main_isl, key=lambda i: verts[i].co.z)
    v_head = max(main_isl, key=lambda i: verts[i].co.z)
    fluke_set = _bfs_blocked_y(rep, adj, verts, v_fluke, block_y=0.45)
    head_set = _bfs_blocked_y(rep, adj, verts, v_head, block_y=0.45)
    assert len(fluke_set & head_set) == 0, "Topological overlap between head and fluke!"

    unclassified = 0
    for vi in main_isl:
        p = verts[vi].co
        r = rep[vi]
        if p.y > 0.44:
            region = "REAR"
        elif r in fluke_set:
            region = "LOWER"
        elif r in head_set:
            region = "UPPER"
        else:
            unclassified += 1
            region = "LOWER" if p.z < 1.38 else "UPPER"
        weights[vi] = _eval_main_vertex_weights(p, region)

    print(f"TOPO SPLIT: fluke_reps={len(fluke_set)} head_reps={len(head_set)} unclassified_main_verts={unclassified}")

    # Smooth along welded graph edges (eliminates any crease at arm/hip-fin/rear/hair transitions!)
    _smooth_weights_on_welded_graph(obj, weights, main_isl, rep, adj, iters=8, alpha=0.50)

    # Build KDTree on main island to anchor floating hair/ornament islands rigidly
    kd = KDTree(len(main_isl))
    for vi in main_isl:
        kd.insert(verts[vi].co, vi)
    kd.balance()

    island_report = []
    for idx, isl in enumerate(islands[1:], 1):
        c = sum((verts[vi].co for vi in isl), Vector()) / len(isl)
        if c.y < -0.90 and c.z > 3.10:
            pinned_w = {"Head": 1.0}
            reason = "Head (front orb)"
        else:
            _, anchor_vi, dist = kd.find(c)
            raw = dict(weights[anchor_vi])
            s = sum(raw.values())
            pinned_w = {k: v / s for k, v in raw.items()} if s > 0 else {"Hair_2": 1.0}
            reason = f"anchor d={dist:.3f} { {k: round(v, 2) for k, v in pinned_w.items()} }"
        for vi in isl:
            weights[vi] = dict(pinned_w)
        island_report.append((idx, len(isl), tuple(round(v, 3) for v in c), reason))

    bone_names = [b[0] for b in BONE_SPECS]
    C.normalize_and_apply_weights(obj, arm_obj, bone_names, weights, fallback_bone="Body")
    return island_report


# ---------------------------------------------------------------------------
# World-space rotation/translation -> bone-local basis helpers
# ---------------------------------------------------------------------------
def _world_euler_to_local_quat(bone, rx_deg=0.0, ry_deg=0.0, rz_deg=0.0):
    R_bone = bone.matrix_local.to_3x3()
    R_w = Euler((math.radians(rx_deg), math.radians(ry_deg), math.radians(rz_deg)), "XYZ").to_matrix()
    R_loc = R_bone.inverted() @ R_w @ R_bone
    return R_loc.to_quaternion().normalized()


def _world_loc_to_local_loc(bone, dxyz):
    R_bone = bone.matrix_local.to_3x3()
    return R_bone.inverted() @ Vector(dxyz)


def _basis_from_loc_rot(loc, quat):
    m = quat.to_matrix().to_4x4()
    m.translation = Vector(loc) if loc is not None else Vector((0.0, 0.0, 0.0))
    return m


def _compute_fk_synced_lowercoil_basis(bones, pose_map, lc1_world_deg):
    """Compute exact LowerCoil_1 basis so its head tracks Tail_4's animated tip with 0.000m seam gap."""
    def rest_rel(bname):
        b = bones[bname]
        if b.parent is None:
            return b.matrix_local.copy()
        return b.parent.matrix_local.inverted() @ b.matrix_local

    # Accumulate pose matrices from Body -> Tail_1 -> Tail_2 -> Tail_3 -> Tail_4
    M_body_rest = bones["Body"].matrix_local
    b_loc, b_q = pose_map["Body"]
    M_body_pose = M_body_rest @ _basis_from_loc_rot(b_loc, b_q)

    M_cur = M_body_pose
    for bn in ["Tail_1", "Tail_2", "Tail_3", "Tail_4"]:
        loc, q = pose_map[bn]
        M_cur = M_cur @ rest_rel(bn) @ _basis_from_loc_rot(loc, q)

    M_tail4_pose = M_cur
    t4_len = bones["Tail_4"].length
    M_tail4_rest = bones["Tail_4"].matrix_local

    # Exact displacement/rotation delta carried by Tail_4's tip
    tip_rest_to_pose = (M_tail4_pose @ Matrix.Translation((0.0, t4_len, 0.0))) @ (
        M_tail4_rest @ Matrix.Translation((0.0, t4_len, 0.0))
    ).inverted()

    # Apply LowerCoil_1's own smooth world-space wave rotation around its carried head
    M_lc1_rest = bones["LowerCoil_1"].matrix_local
    lc1_self_q = _world_euler_to_local_quat(bones["LowerCoil_1"], *lc1_world_deg)
    M_lc1_desired = tip_rest_to_pose @ M_lc1_rest @ lc1_self_q.to_matrix().to_4x4()

    # Express relative to Body's animated pose frame
    M_lc1_basis = (M_body_pose @ rest_rel("LowerCoil_1")).inverted() @ M_lc1_desired
    loc, quat, _ = M_lc1_basis.decompose()
    return loc, quat.normalized()


def bake_uncoiled_rest_pose(obj, arm_obj, total_deg=UNCOIL_TOTAL_DEG, dist=UNCOIL_DIST):
    """Bake graceful FK-synced tail uncoil into rest mesh + armature, lifted to minZ = 0.000m."""
    bones = arm_obj.data.bones
    verts = obj.data.vertices
    edges = [(e.vertices[0], e.vertices[1]) for e in obj.data.edges]
    orig_rlen = [(verts[a].co - verts[b].co).length for a, b in edges]

    # Reset pose to identity first
    for pb in arm_obj.pose.bones:
        pb.rotation_mode = "QUATERNION"
        pb.location = (0.0, 0.0, 0.0)
        pb.rotation_quaternion = (1.0, 0.0, 0.0, 0.0)
        pb.scale = (1.0, 1.0, 1.0)

    pose = {
        bn: (None, _world_euler_to_local_quat(bones[bn], 0.0, 0.0, 0.0))
        for bn in [
            "Body", "Torso", "Head",
            "Arm_L_1", "Arm_L_2", "Arm_R_1", "Arm_R_2",
            "Hair_1", "Hair_2", "Hair_3",
            "Tail_1", "Tail_2", "Tail_3", "Tail_4",
        ]
    }
    for bn in ["Tail_1", "Tail_2", "Tail_3", "Tail_4"]:
        pose[bn] = (None, _world_euler_to_local_quat(bones[bn], total_deg * dist.get(bn, 0.0), 0.0, 0.0))
    lc1_loc, lc1_q = _compute_fk_synced_lowercoil_basis(
        bones, pose, (total_deg * dist.get("LowerCoil_1", 0.0), 0.0, 0.0)
    )
    pose["LowerCoil_1"] = (lc1_loc, lc1_q)
    pose["LowerCoil_2"] = (
        None,
        _world_euler_to_local_quat(bones["LowerCoil_2"], total_deg * dist.get("LowerCoil_2", 0.0), 0.0, 0.0),
    )

    for bn, (loc, q) in pose.items():
        pb = arm_obj.pose.bones[bn]
        pb.location = Vector(loc) if loc is not None else Vector((0.0, 0.0, 0.0))
        pb.rotation_quaternion = q
    bpy.context.view_layer.update()

    # Evaluate deformed mesh coordinates and measure uncoil stretch vs original sculpt
    deps = bpy.context.evaluated_depsgraph_get()
    ev = obj.evaluated_get(deps)
    me_eval = ev.to_mesh()
    new_cos = [v.co.copy() for v in me_eval.vertices]
    max_raw = 1.0
    max_5mm = 1.0
    min_5mm = 999.0
    for (a, b), rl in zip(edges, orig_rlen):
        if rl < 1e-6:
            continue
        ratio = (new_cos[a] - new_cos[b]).length / rl
        if ratio > max_raw:
            max_raw = ratio
        if rl >= 0.005:
            if ratio > max_5mm:
                max_5mm = ratio
            if ratio < min_5mm:
                min_5mm = ratio
    ev.to_mesh_clear()

    orig_min_z = min(c.z for c in new_cos)
    lift_z = -orig_min_z
    for i in range(len(new_cos)):
        new_cos[i].z += lift_z

    # Remove Armature modifier before baking rest pose so vertices are never double-deformed
    for mod in list(obj.modifiers):
        if mod.type == "ARMATURE":
            obj.modifiers.remove(mod)

    bpy.ops.object.select_all(action="DESELECT")
    arm_obj.select_set(True)
    bpy.context.view_layer.objects.active = arm_obj
    bpy.ops.object.mode_set(mode="POSE")
    bpy.ops.pose.armature_apply(selected=False)

    # Shift rest bones up by lift_z (keeping Root head anchored at world origin)
    bpy.ops.object.mode_set(mode="EDIT")
    for eb in arm_obj.data.edit_bones:
        if eb.name != "Root":
            eb.head.z += lift_z
        eb.tail.z += lift_z
    bpy.ops.object.mode_set(mode="OBJECT")

    # Write baked rest positions back to mesh (preserves UVs, weights, topology, smooth shading)
    for i, co in enumerate(new_cos):
        obj.data.vertices[i].co = co
    obj.data.update()

    # Re-attach clean Armature modifier pointing to updated rest armature
    amod = obj.modifiers.new(name="Armature", type="ARMATURE")
    amod.object = arm_obj
    for pb in arm_obj.pose.bones:
        pb.location = (0.0, 0.0, 0.0)
        pb.rotation_quaternion = (1.0, 0.0, 0.0, 0.0)
        pb.scale = (1.0, 1.0, 1.0)
    bpy.context.view_layer.update()

    gap_rest = (
        (arm_obj.matrix_world @ arm_obj.data.bones["Tail_4"].tail_local)
        - (arm_obj.matrix_world @ arm_obj.data.bones["LowerCoil_1"].head_local)
    ).length
    height = max(c.z for c in new_cos) - min(c.z for c in new_cos)
    return {
        "total_deg": total_deg,
        "lift_z": round(lift_z, 4),
        "rest_height": round(height, 3),
        "rest_min_z": round(min(c.z for c in new_cos), 6),
        "orig_vs_baked_stretch_raw": round(max_raw, 2),
        "orig_vs_baked_stretch_5mm": round(max_5mm, 2),
        "orig_vs_baked_compress_5mm": round(min_5mm, 2),
        "rest_tail4_lc1_gap_m": round(gap_rest, 6),
    }


def make_pose_fn(arm_obj, mode):
    """Build smooth periodic 1-cycle pose evaluator for Idle / Run / Fly."""
    bones = arm_obj.data.bones

    if mode == "Idle":
        # 61 frames @ 30fps (2.0s) — serene astral hover breath
        z_lift = CLIP_BASE_Z_LIFT["Idle"]
        def eval_pose(t):
            w = 2.0 * math.pi * t
            # Peak-to-peak dz = 0.022m (<= 0.025m), |roll| = 0.7 deg (<= 2.0 deg)
            body_dxyz = (
                0.008 * math.sin(w + 0.5),
                0.006 * math.sin(w - 0.8),
                z_lift + 0.011 * math.sin(w),
            )
            body_deg = (0.8 * math.cos(w), 0.7 * math.sin(w), 1.0 * math.sin(w - 0.3))
            torso_deg = (-0.6 * math.cos(w - 0.4) + 1.0 * sin_s(w - 0.3), -0.5 * math.sin(w - 0.4), 1.5 * math.sin(w - 0.5))
            head_deg = (-0.9 * math.sin(w - 0.7), 0.9 * math.sin(w - 0.9), -1.6 * math.sin(w - 0.7))

            al1_deg = (2.0 * math.cos(w - 0.5), -2.8 - 2.6 * math.sin(w - 0.4),  1.6 * math.sin(w - 0.3))
            al2_deg = (2.6 * math.cos(w - 1.1), -2.0 - 3.6 * math.sin(w - 1.2),  1.2 * math.sin(w - 1.1))
            ar1_deg = (2.0 * math.cos(w - 0.5),  2.8 + 2.6 * math.sin(w - 0.4), -1.6 * math.sin(w - 0.3))
            ar2_deg = (2.6 * math.cos(w - 1.1),  2.0 + 3.6 * math.sin(w - 1.2), -1.2 * math.sin(w - 1.1))

            h1_deg = (1.6 * math.cos(w - 0.85), 1.2 * math.sin(w - 1.05), 3.2 * math.sin(w - 0.85))
            h2_deg = (2.6 * math.cos(w - 1.70), 1.8 * math.sin(w - 1.90), 5.4 * math.sin(w - 1.70))
            h3_deg = (3.6 * math.cos(w - 2.55), 2.4 * math.sin(w - 2.75), 8.2 * math.sin(w - 2.55))

            t1_deg = (1.0 * math.sin(w - 0.40), 0.0, 2.0 * math.sin(w - 0.55))
            t2_deg = (1.8 * math.sin(w - 1.05), 0.0, 3.8 * math.sin(w - 1.20))
            t3_deg = (2.2 * math.sin(w - 1.70), 0.0, 5.4 * math.sin(w - 1.85))
            t4_deg = (2.6 * math.sin(w - 2.35), 0.0, 6.2 * math.sin(w - 2.50))
            lc1_deg = (2.8 * math.sin(w - 3.00), 1.2 * math.sin(w - 2.90), 6.2 * math.sin(w - 3.15))
            lc2_deg = (4.2 * math.sin(w - 3.65), 2.0 * math.sin(w - 3.50), 8.6 * math.sin(w - 3.80))

            return _pack_pose(bones, body_dxyz, body_deg, torso_deg, head_deg,
                              al1_deg, al2_deg, ar1_deg, ar2_deg,
                              h1_deg, h2_deg, h3_deg,
                              t1_deg, t2_deg, t3_deg, t4_deg, lc1_deg, lc2_deg)
        return eval_pose

    if mode == "Run":
        # 31 frames @ 30fps (1.0s) — silky gliding serpent cruise
        z_lift = CLIP_BASE_Z_LIFT["Run"]
        def eval_pose(t):
            w = 2.0 * math.pi * t
            # Peak-to-peak dz = 0.031m (<= 0.036m), |roll| <= 1.25 deg (<= 2.0 deg)
            body_dxyz = (
                0.013 * math.sin(w - 0.2),
                0.010 * math.cos(w),
                z_lift + 0.0155 * math.sin(w),
            )
            # Slight sleek forward nose angle (+X tilts nose -Y slightly down, torso -Y forward)
            body_deg = (1.6 + 1.0 * math.cos(w - 0.3), 1.25 * math.sin(w - 0.1), 2.4 * math.sin(w))
            torso_deg = (4.8 + 1.2 * math.cos(w - 0.35), -0.8 * math.sin(w - 0.25), -2.0 * math.sin(w - 0.25))
            head_deg = (-4.2 - 0.9 * math.cos(w - 0.55), 0.7 * math.sin(w - 0.5), -1.8 * math.sin(w - 0.45))

            # Arms swept smoothly back/outward like hydro-fins (+X sweeps arm hanging -Z toward +Y backward!)
            al1_deg = ( 8.5 + 3.5 * math.sin(w - 0.30), -5.0 - 4.2 * math.sin(w - 0.35), -3.5 + 2.2 * math.cos(w - 0.30))
            al2_deg = ( 5.5 + 5.0 * math.sin(w - 1.15), -3.2 - 5.8 * math.sin(w - 1.15),  1.8 * math.cos(w - 1.10))
            ar1_deg = ( 8.5 + 3.5 * math.sin(w - 0.30),  5.0 + 4.2 * math.sin(w - 0.35),  3.5 - 2.2 * math.cos(w - 0.30))
            ar2_deg = ( 5.5 + 5.0 * math.sin(w - 1.15),  3.2 + 5.8 * math.sin(w - 1.15), -1.8 * math.cos(w - 1.10))

            h1_deg = ( 1.8 + 2.8 * math.cos(w - 0.65), 1.8 * math.sin(w - 0.70),  5.0 * math.sin(w - 0.65))
            h2_deg = ( 1.2 + 4.4 * math.cos(w - 1.45), 2.5 * math.sin(w - 1.50),  8.2 * math.sin(w - 1.45))
            h3_deg = (       6.2 * math.cos(w - 2.25), 3.4 * math.sin(w - 2.30), 12.0 * math.sin(w - 2.25))

            t1_deg = (1.6 * math.sin(w - 0.45), 0.0,  3.2 * math.sin(w - 0.55))
            t2_deg = (2.8 * math.sin(w - 1.15), 0.0,  6.0 * math.sin(w - 1.25))
            t3_deg = (3.8 * math.sin(w - 1.85), 0.0,  8.5 * math.sin(w - 1.95))
            t4_deg = (4.4 * math.sin(w - 2.55), 0.0,  9.8 * math.sin(w - 2.65))
            lc1_deg = (4.8 * math.sin(w - 3.25), 2.0 * math.sin(w - 3.10), 10.2 * math.sin(w - 3.35))
            lc2_deg = (7.2 * math.sin(w - 3.95), 3.0 * math.sin(w - 3.80), 13.8 * math.sin(w - 4.05))

            return _pack_pose(bones, body_dxyz, body_deg, torso_deg, head_deg,
                              al1_deg, al2_deg, ar1_deg, ar2_deg,
                              h1_deg, h2_deg, h3_deg,
                              t1_deg, t2_deg, t3_deg, t4_deg, lc1_deg, lc2_deg)
        return eval_pose

    if mode == "Fly":
        # 41 frames @ 30fps (1.33s) — majestic calm astral leviathan soar
        z_lift = CLIP_BASE_Z_LIFT["Fly"]
        def eval_pose(t):
            w = 2.0 * math.pi * t
            # Peak-to-peak dz = 0.044m (<= 0.052m), |roll| <= 1.65 deg (<= 2.0 deg)
            body_dxyz = (
                0.017 * math.sin(w - 0.25),
                0.012 * math.cos(w - 0.40),
                z_lift + 0.022 * math.sin(w),
            )
            body_deg = (2.8 + 1.4 * math.cos(w - 0.3), 1.65 * math.sin(w), 2.8 * math.sin(w - 0.2))
            torso_deg = (8.2 + 1.5 * math.cos(w - 0.35), -1.0 * math.sin(w - 0.25), -2.4 * math.sin(w - 0.25))
            head_deg = (-8.5 - 1.2 * math.cos(w - 0.55), 0.9 * math.sin(w - 0.55), -2.0 * math.sin(w - 0.45))

            # Swept astral pectoral wing-fin glide with silky manta ripple
            al1_deg = (14.5 + 4.0 * math.sin(w - 0.20), -6.5 - 5.2 * math.sin(w - 0.30), -4.5 + 2.6 * math.cos(w - 0.25))
            al2_deg = ( 9.0 + 5.8 * math.sin(w - 1.05), -4.0 - 7.0 * math.sin(w - 1.05),  2.4 * math.cos(w - 1.00))
            ar1_deg = (14.5 + 4.0 * math.sin(w - 0.20),  6.5 + 5.2 * math.sin(w - 0.30),  4.5 - 2.6 * math.cos(w - 0.25))
            ar2_deg = ( 9.0 + 5.8 * math.sin(w - 1.05),  4.0 + 7.0 * math.sin(w - 1.05), -2.4 * math.cos(w - 1.00))

            h1_deg = ( 2.4 + 3.8 * math.cos(w - 0.65), 2.4 * math.sin(w - 0.70),  6.5 * math.sin(w - 0.65))
            h2_deg = ( 1.8 + 5.6 * math.cos(w - 1.45), 3.4 * math.sin(w - 1.50), 10.6 * math.sin(w - 1.45))
            h3_deg = (       8.0 * math.cos(w - 2.25), 4.5 * math.sin(w - 2.30), 15.5 * math.sin(w - 2.25))

            t1_deg = (2.2 * math.sin(w - 0.45), 0.0,  3.8 * math.sin(w - 0.55))
            t2_deg = (3.8 * math.sin(w - 1.15), 0.0,  7.2 * math.sin(w - 1.25))
            t3_deg = (4.8 * math.sin(w - 1.85), 0.0,  9.8 * math.sin(w - 1.95))
            t4_deg = (5.4 * math.sin(w - 2.55), 0.0, 11.4 * math.sin(w - 2.65))
            lc1_deg = (6.0 * math.sin(w - 3.25), 2.5 * math.sin(w - 3.10), 12.0 * math.sin(w - 3.35))
            lc2_deg = (9.2 * math.sin(w - 3.95), 3.8 * math.sin(w - 3.80), 16.5 * math.sin(w - 4.05))

            return _pack_pose(bones, body_dxyz, body_deg, torso_deg, head_deg,
                              al1_deg, al2_deg, ar1_deg, ar2_deg,
                              h1_deg, h2_deg, h3_deg,
                              t1_deg, t2_deg, t3_deg, t4_deg, lc1_deg, lc2_deg)
        return eval_pose

    raise ValueError(mode)


def sin_s(x):
    return math.sin(x)


def _pack_pose(bones, body_dxyz, body_deg, torso_deg, head_deg,
               al1_deg, al2_deg, ar1_deg, ar2_deg,
               h1_deg, h2_deg, h3_deg,
               t1_deg, t2_deg, t3_deg, t4_deg, lc1_deg, lc2_deg):
    pose = {
        "Body":    (_world_loc_to_local_loc(bones["Body"], body_dxyz), _world_euler_to_local_quat(bones["Body"], *body_deg)),
        "Torso":   (None, _world_euler_to_local_quat(bones["Torso"], *torso_deg)),
        "Head":    (None, _world_euler_to_local_quat(bones["Head"], *head_deg)),
        "Arm_L_1": (None, _world_euler_to_local_quat(bones["Arm_L_1"], *al1_deg)),
        "Arm_L_2": (None, _world_euler_to_local_quat(bones["Arm_L_2"], *al2_deg)),
        "Arm_R_1": (None, _world_euler_to_local_quat(bones["Arm_R_1"], *ar1_deg)),
        "Arm_R_2": (None, _world_euler_to_local_quat(bones["Arm_R_2"], *ar2_deg)),
        "Hair_1":  (None, _world_euler_to_local_quat(bones["Hair_1"], *h1_deg)),
        "Hair_2":  (None, _world_euler_to_local_quat(bones["Hair_2"], *h2_deg)),
        "Hair_3":  (None, _world_euler_to_local_quat(bones["Hair_3"], *h3_deg)),
        "Tail_1":  (None, _world_euler_to_local_quat(bones["Tail_1"], *t1_deg)),
        "Tail_2":  (None, _world_euler_to_local_quat(bones["Tail_2"], *t2_deg)),
        "Tail_3":  (None, _world_euler_to_local_quat(bones["Tail_3"], *t3_deg)),
        "Tail_4":  (None, _world_euler_to_local_quat(bones["Tail_4"], *t4_deg)),
    }
    lc1_loc, lc1_q = _compute_fk_synced_lowercoil_basis(bones, pose, lc1_deg)
    pose["LowerCoil_1"] = (lc1_loc, lc1_q)
    pose["LowerCoil_2"] = (None, _world_euler_to_local_quat(bones["LowerCoil_2"], *lc2_deg))
    return pose


def validate_motion_and_seams(obj, arm_obj):
    scene = bpy.context.scene
    report = {}
    bones = arm_obj.data.bones
    body_rest_R = bones["Body"].matrix_local.to_3x3()

    deps = bpy.context.evaluated_depsgraph_get()
    for aname, f0, f1 in C.CLIP_SPECS:
        act = bpy.data.actions[aname]
        arm_obj.animation_data.action = act
        zs = []
        rolls = []
        seam_gaps = []
        min_mesh_z = 999.0
        for f in range(f0, f1 + 1):
            scene.frame_set(f)
            bpy.context.view_layer.update()
            pb_body = arm_obj.pose.bones["Body"]
            w_head = arm_obj.matrix_world @ pb_body.head
            rest_head = arm_obj.matrix_world @ bones["Body"].head_local
            zs.append(w_head.z - rest_head.z)
            # Extract world rotation delta of Body
            R_delta = (pb_body.matrix.to_3x3() @ body_rest_R.inverted())
            eul = R_delta.to_euler("XYZ")
            rolls.append(math.degrees(eul.y))

            pb_t4 = arm_obj.pose.bones["Tail_4"]
            pb_lc1 = arm_obj.pose.bones["LowerCoil_1"]
            gap = ((arm_obj.matrix_world @ pb_t4.tail) - (arm_obj.matrix_world @ pb_lc1.head)).length
            seam_gaps.append(gap)

            ev = obj.evaluated_get(deps)
            me = ev.to_mesh()
            frame_min_z = min(v.co.z for v in me.vertices)
            ev.to_mesh_clear()
            if frame_min_z < min_mesh_z:
                min_mesh_z = frame_min_z

        dz_ptp = max(zs) - min(zs)
        dz_amp = max(abs(min(zs)), abs(max(zs)))
        max_roll = max(abs(r) for r in rolls)
        max_gap = max(seam_gaps)
        report[aname] = {
            "dz_min": round(min(zs), 4),
            "dz_max": round(max(zs), 4),
            "dz_ptp": round(dz_ptp, 4),
            "dz_amp": round(dz_amp, 4),
            "max_roll_deg": round(max_roll, 2),
            "max_tail4_lc1_gap_m": round(max_gap, 6),
            "mesh_min_z": round(min_mesh_z, 4),
        }

    # Verify floating islands have 100% rigid uniform weights
    islands = C.compute_welded_islands(obj, weld_dist=0.012)
    islands.sort(key=len, reverse=True)
    for idx, isl in enumerate(islands[1:], 1):
        sigs = set()
        for vi in isl:
            sig = tuple(sorted((g.group, round(g.weight, 4)) for g in obj.data.vertices[vi].groups))
            sigs.add(sig)
        assert len(sigs) == 1, f"Island {idx} is NOT rigidly weighted! {len(sigs)} distinct weight sets"

    # Check hierarchy matches exact spec
    expected_parents = {b[0]: b[1] for b in BONE_SPECS}
    actual_parents = {b.name: (b.parent.name if b.parent else None) for b in arm_obj.data.bones}
    assert actual_parents == expected_parents, f"Hierarchy mismatch: {actual_parents}"

    # Check limits
    assert report["Idle"]["dz_ptp"] <= 0.025 and report["Idle"]["max_roll_deg"] <= 2.0
    assert report["Run"]["dz_ptp"] <= 0.036 and report["Run"]["max_roll_deg"] <= 2.0
    assert report["Fly"]["dz_ptp"] <= 0.052 and report["Fly"]["max_roll_deg"] <= 2.0
    for k, v in report.items():
        assert v["max_tail4_lc1_gap_m"] < 0.001, f"Seam gap too large in {k}: {v['max_tail4_lc1_gap_m']}"
        assert v["mesh_min_z"] >= -0.020, f"Floor clip too deep in {k}: {v['mesh_min_z']}"
    return report


def render_front_back_qa(obj, arm_obj, out_png):
    """Extra front & 3/4 check so we verify Arms, Hair, Fluke, and Floating Orbs visually."""
    from PIL import Image, ImageDraw
    orig_mat = obj.data.materials[0]
    C.apply_render_textures_for_qa(obj, MOUNT_ID)
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_WORKBENCH"
    scene.render.resolution_x = 560
    scene.render.resolution_y = 480
    scene.render.image_settings.file_format = "PNG"
    scene.display.shading.light = "STUDIO"
    scene.display.shading.color_type = "TEXTURE"
    scene.display.shading.background_type = "VIEWPORT"
    scene.display.shading.background_color = (0.04, 0.04, 0.05)

    (x0, x1), (y0, y1), (z0, z1) = C.detect_mesh_bounds(obj)
    cx, cy, cz = 0.5 * (x0 + x1), 0.5 * (y0 + y1), 0.5 * (z0 + z1)
    ortho = max(x1 - x0, (z1 - z0) * (560.0 / 480.0)) * 1.18
    cam_data = bpy.data.cameras.new("FrontQACam")
    cam_data.type = "ORTHO"
    cam_data.ortho_scale = ortho
    cam_obj = bpy.data.objects.new("FrontQACam", cam_data)
    scene.collection.objects.link(cam_obj)
    scene.camera = cam_obj

    shots = [
        ("Idle f1 Front+Bones", "Idle", 1, Vector((cx, y0 - 8.0, cz)), True),
        ("Idle f16 Front", "Idle", 16, Vector((cx, y0 - 8.0, cz)), False),
        ("Run f8 Front", "Run", 8, Vector((cx, y0 - 8.0, cz)), False),
        ("Fly f11 Front", "Fly", 11, Vector((cx, y0 - 8.0, cz)), False),
        ("Fly f31 Front", "Fly", 31, Vector((cx, y0 - 8.0, cz)), False),
        ("Fly f11 Back", "Fly", 11, Vector((cx, y1 + 8.0, cz)), False),
    ]
    tiles = []
    target = Vector((cx, cy, cz))
    for label, aname, frame, loc, draw_bones in shots:
        arm_obj.animation_data.action = bpy.data.actions[aname]
        scene.frame_set(frame)
        bpy.context.view_layer.update()
        cam_obj.location = loc
        q = (target - loc).normalized().to_track_quat("-Z", "Y")
        cam_obj.rotation_euler = q.to_euler()
        tmp = os.path.join(tempfile.gettempdir(), f"_siren_fb_{aname}_{frame}.png")
        scene.render.filepath = tmp
        bpy.ops.render.render(write_still=True)
        im = Image.open(tmp).convert("RGBA")
        if draw_bones:
            d = ImageDraw.Draw(im)
            w, h = im.size
            right_v = q @ Vector((1, 0, 0))
            up_v = q @ Vector((0, 1, 0))
            wh = ortho * (h / w)
            def proj(pt):
                rel = pt - target
                return (w * 0.5 + rel.dot(right_v) / ortho * w, h * 0.5 - rel.dot(up_v) / wh * h)
            for pb in arm_obj.pose.bones:
                if pb.name == "Root":
                    continue
                p0 = proj(arm_obj.matrix_world @ pb.head)
                p1 = proj(arm_obj.matrix_world @ pb.tail)
                col = (255, 210, 70, 235)
                if "Arm_L" in pb.name: col = (60, 235, 255, 240)
                elif "Arm_R" in pb.name: col = (110, 255, 140, 240)
                elif "Tail" in pb.name: col = (230, 130, 255, 230)
                elif "LowerCoil" in pb.name: col = (255, 120, 170, 230)
                elif "Hair" in pb.name: col = (150, 210, 255, 230)
                d.line([p0, p1], fill=col, width=3)
                d.ellipse([p0[0]-4, p0[1]-4, p0[0]+4, p0[1]+4], fill=(255, 255, 255, 255), outline=col)
        d = ImageDraw.Draw(im)
        d.rectangle([0, 0, im.size[0], 22], fill=(10, 10, 10, 210))
        d.text((8, 5), f"{MOUNT_ID} | {label}", fill=(240, 207, 134, 255))
        tiles.append(im)
        os.remove(tmp)

    cols = 3
    rows = 2
    sheet = Image.new("RGBA", (cols * 560, rows * 480), (8, 8, 8, 255))
    for i, t in enumerate(tiles):
        sheet.paste(t, ((i % cols) * 560, (i // cols) * 480))
    sheet.save(out_png)
    obj.data.materials[0] = orig_mat
    bpy.data.objects.remove(cam_obj, do_unlink=True)
    bpy.data.cameras.remove(cam_data, do_unlink=True)


def main():
    obj = C.load_clean_mesh(SRC_FBX, MAT_NAME)
    arm_obj = C.build_armature("Armature", BONE_SPECS)

    island_report = assign_weights_with_islands(obj, arm_obj)
    uncoil_report = bake_uncoiled_rest_pose(obj, arm_obj)

    for aname, f0, f1 in C.CLIP_SPECS:
        C.bake_action(arm_obj, aname, f0, f1, make_pose_fn(arm_obj, aname))

    motion_report = validate_motion_and_seams(obj, arm_obj)
    val_report = C.validate_exported_rig(obj, arm_obj)

    print("=== UNCOIL REST BAKE REPORT ===")
    print(json.dumps(uncoil_report, indent=2))
    print("=== ISLAND PIN REPORT ===")
    for item in island_report:
        print(" ", item)
    print("=== MOTION & SEAM REPORT ===")
    print(json.dumps(motion_report, indent=2))
    print("=== RIG VALIDATION REPORT ===")
    print(json.dumps(val_report, indent=2))

    # Export clean FBX BEFORE QA rendering (QA helper attaches preview texture nodes to material)
    for img in list(bpy.data.images):
        bpy.data.images.remove(img, do_unlink=True)
    bpy.context.scene.frame_set(1)
    C.export_mount_fbx(obj, arm_obj, OUT_FBX)
    print(f"EXPORTED: {OUT_FBX} ({os.path.getsize(OUT_FBX)} bytes)")

    # Render side profile QA strip (required output)
    frames_info = [
        ("Idle f1 + Bones", "Idle", 1, True),
        ("Idle f16", "Idle", 16, False),
        ("Run f8", "Run", 8, False),
        ("Run f23", "Run", 23, False),
        ("Fly f11", "Fly", 11, False),
        ("Fly f31", "Fly", 31, False),
    ]
    C.render_pose_strip_qa(obj, arm_obj, MOUNT_ID, OUT_QA, frames_info)
    render_front_back_qa(obj, arm_obj, os.path.join(os.path.dirname(OUT_QA), f"{MOUNT_ID}_front_qa.png"))
    print(f"QA SHEET: {OUT_QA}")

    # Round-trip re-import sanity check!
    C.clear_scene()
    bpy.ops.import_scene.fbx(filepath=OUT_FBX)
    re_arms = [o for o in bpy.data.objects if o.type == "ARMATURE"]
    re_meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    assert len(re_arms) == 1 and len(re_meshes) == 1
    re_bones = len(re_arms[0].data.bones)
    re_actions = sorted([(a.name, int(a.frame_range[0]), int(a.frame_range[1])) for a in bpy.data.actions])
    re_mats = [m.name for m in re_meshes[0].data.materials if m]
    re_imgs = len(bpy.data.images)
    re_packed = sum(1 for i in bpy.data.images if i.packed_file)
    print("ROUNDTRIP:", {"bones": re_bones, "verts": len(re_meshes[0].data.vertices), "mats": re_mats, "images": re_imgs, "packed": re_packed, "actions": re_actions})


if __name__ == "__main__":
    main()
