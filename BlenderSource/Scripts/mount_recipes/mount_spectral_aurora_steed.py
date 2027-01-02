import os
import sys
import math
import tempfile
_SCRIPTS_DIR = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
if _SCRIPTS_DIR not in sys.path:
    sys.path.insert(0, _SCRIPTS_DIR)
_REPO_ROOT = os.path.dirname(os.path.dirname(_SCRIPTS_DIR))

import bpy
from mathutils import Vector, Quaternion
from mathutils.kdtree import KDTree
import mount_anat_common as C

MOUNT_ID = "mount_spectral_aurora_steed"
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

# Measured symmetry midline from spine/neck/head vertices (median=-0.0454, mean=-0.0461)
X_MID = -0.045
ORB_CENTER = Vector((X_MID, -0.45, 1.40))


def mirror_x(x):
    return 2.0 * X_MID - x


def build_bone_specs():
    # Measured from clean FBX cross-sections, YZ density heatmaps, and orthographic grid zooms.
    # Blender coords: -Y forward, +Y rear, +X left, -X right, +Z up.
    fl_sh = (0.25, -0.56, 1.66)   # Shoulder
    fl_el = (0.26, -0.72, 1.44)   # Elbow / upper forearm junction
    fl_kn = (0.21, -0.92, 1.24)   # Knee / carpus (distinct sculpted forward bend)
    fl_hf = (0.24, -0.70, 1.02)   # Fetlock / hoof tip entering aurora ribbon

    fr_sh = (mirror_x(fl_sh[0]), fl_sh[1], fl_sh[2])
    fr_el = (mirror_x(fl_el[0]), fl_el[1], fl_el[2])
    fr_kn = (mirror_x(fl_kn[0]), fl_kn[1], fl_kn[2])
    fr_hf = (mirror_x(fl_hf[0]), fl_hf[1], fl_hf[2])

    return [
        ("Root",     None,       (X_MID,  0.00, 0.00), (X_MID,  0.00, 1.66)),
        ("Spine",    "Root",     (X_MID,  0.36, 1.66), (X_MID, -0.22, 1.68)),
        ("Chest",    "Spine",    (X_MID, -0.22, 1.68), (X_MID, -0.78, 1.78)),
        ("Neck_1",   "Chest",    (X_MID, -0.76, 1.80), (X_MID, -0.96, 2.08)),
        ("Neck_2",   "Neck_1",   (X_MID, -0.96, 2.08), (X_MID, -1.16, 2.34)),
        ("Head",     "Neck_2",   (X_MID, -1.16, 2.34), (X_MID, -1.60, 2.24)),

        ("Leg_FL_1", "Chest",    fl_sh, fl_el),
        ("Leg_FL_2", "Leg_FL_1", fl_el, fl_kn),
        ("Leg_FL_3", "Leg_FL_2", fl_kn, fl_hf),

        ("Leg_FR_1", "Chest",    fr_sh, fr_el),
        ("Leg_FR_2", "Leg_FR_1", fr_el, fr_kn),
        ("Leg_FR_3", "Leg_FR_2", fr_kn, fr_hf),

        ("Tail_1",   "Spine",    (X_MID,  0.36, 1.42), (X_MID,  0.68, 1.12)),
        ("Tail_2",   "Tail_1",   (X_MID,  0.68, 1.12), (X_MID,  1.02, 0.82)),
        ("Tail_3",   "Tail_2",   (X_MID,  1.02, 0.82), (X_MID,  1.34, 0.52)),
        ("Tail_4",   "Tail_3",   (X_MID,  1.34, 0.52), (X_MID,  1.62, 0.16)),
    ]


def blend_chain_weights(p, chain_pts, chain_names, sharpness=3.8, eps=0.045):
    scores = {}
    for bn, (a, b) in zip(chain_names, chain_pts):
        d, _ = C.point_to_segment_dist(p, a, b)
        scores[bn] = 1.0 / ((d + eps) ** sharpness)
    total = sum(scores.values())
    return {bn: w / total for bn, w in scores.items()}


def add_weighted(dst, src, factor):
    if factor <= 1e-6:
        return
    for bn, w in src.items():
        dst[bn] = dst.get(bn, 0.0) + w * factor


def smooth_transition_zone(verts, main_list, kd_main, weights, passes=12, radius=0.14, alpha=0.65):
    """Smooth weights across UV seams strictly in the fused chest-keel/foreleg/ribbon transition zone.

    Uses a Wendland C2 compact-support kernel so neighbor contributions decay smoothly to zero at
    ``radius``, avoiding the step discontinuities created by unweighted hard-cutoff ball averaging
    across short seam edges in unevenly sampled regions.
    """
    # Pre-identify vertices eligible for smoothing (protects head/neck, saddle, stirrups, far tail tips)
    zone_verts = []
    for vi in main_list:
        p = verts[vi].co
        if -1.08 <= p.y <= -0.22 and 0.56 <= p.z <= 1.72:
            # Skip upper saddle/stirrups far back
            if p.y > -0.44 and p.z > 1.12:
                continue
            zone_verts.append(vi)

    nbr_cache = {}
    for vi in zone_verts:
        hits = kd_main.find_range(verts[vi].co, radius)
        nbrs = []
        wsum = 0.0
        for _, j, d in hits:
            if j == vi or d <= 1e-5:
                continue
            u = d / radius
            if u >= 1.0:
                continue
            k = ((1.0 - u) ** 3) * (3.0 * u + 1.0)
            nbrs.append((j, k))
            wsum += k
        if wsum > 1e-9:
            inv_w = 1.0 / wsum
            nbr_cache[vi] = [(j, k * inv_w) for j, k in nbrs]

    for _ in range(passes):
        updates = {}
        for vi, nbrs in nbr_cache.items():
            acc = {}
            cur = weights[vi]
            for bn, w in cur.items():
                acc[bn] = w * (1.0 - alpha)
            for j, kw in nbrs:
                f = alpha * kw
                for bn, w in weights[j].items():
                    acc[bn] = acc.get(bn, 0.0) + w * f
            items = sorted(acc.items(), key=lambda kv: kv[1], reverse=True)[:4]
            s = sum(w for _, w in items)
            if s > 1e-6:
                updates[vi] = {bn: w / s for bn, w in items}
        for vi, new_w in updates.items():
            weights[vi] = new_w


def compute_weights(obj, arm_obj, bone_specs):
    seg_map = {bn: (Vector(h), Vector(t)) for bn, _, h, t in bone_specs}
    bone_names = [bn for bn, _, _, _ in bone_specs]
    verts = obj.data.vertices
    n = len(verts)

    # 1. Detect welded islands (weld_dist=0.012 bridges UV seams cleanly, isolates floating spectral wisps)
    islands = C.compute_welded_islands(obj, weld_dist=0.012)
    islands.sort(key=len, reverse=True)
    main_island = set(islands[0])
    detached_islands = islands[1:]

    main_list = islands[0]
    kd_main = KDTree(len(main_list))
    for vi in main_list:
        kd_main.insert(verts[vi].co, vi)
    kd_main.balance()

    fl_chain_names = ["Leg_FL_1", "Leg_FL_2", "Leg_FL_3"]
    fl_chain_segs = [seg_map[bn] for bn in fl_chain_names]
    fr_chain_names = ["Leg_FR_1", "Leg_FR_2", "Leg_FR_3"]
    fr_chain_segs = [seg_map[bn] for bn in fr_chain_names]

    neck_names = ["Chest", "Neck_1", "Neck_2", "Head"]
    neck_segs = [seg_map[bn] for bn in neck_names]

    tail_names = ["Spine", "Tail_1", "Tail_2", "Tail_3", "Tail_4"]

    weights = [None] * n

    # 2. Compute smooth anatomical weights for main island
    for vi in main_list:
        p = verts[vi].co
        dx = p.x - X_MID
        abs_dx = abs(dx)

        # ---- Tail / Aurora Ribbon longitudinal progression (compact-support C1 spline) ----
        # Blend lower-curtain vs upper-tail parameterizations smoothly in Z (zero z=1.05 seam!).
        z_hi = C.smoothstep(0.88, 1.24, p.z)
        u_lo = (p.y - 0.12) / 1.48
        u_hi = (p.y - 0.24) / 1.24
        u = max(0.0, min(1.0, u_lo * (1.0 - z_hi) + u_hi * z_hi))
        seg_u = u * 4.0  # 4 intervals spanning Spine(0) -> Tail_1(1) -> Tail_2(2) -> Tail_3(3) -> Tail_4(4)
        idx = min(3, int(seg_u))
        frac = seg_u - idx
        s = frac * frac * (3.0 - 2.0 * frac)
        tail_w = {tail_names[idx]: 1.0 - s, tail_names[idx + 1]: s}

        # ---- Spine <-> Chest smooth torso blend (saddle stays rock-steady on Spine!) ----
        chest_f = C.smoothstep(-0.18, -0.46, p.y)
        torso_w = {"Spine": 1.0 - chest_f, "Chest": chest_f}

        rb_lo = C.smoothstep(-0.08, 0.28, p.y)
        rb_hi = C.smoothstep(0.14, 0.42, p.y)
        rear_blend = rb_lo * (1.0 - z_hi) + rb_hi * z_hi
        base_w = {}
        add_weighted(base_w, torso_w, 1.0 - rear_blend)
        add_weighted(base_w, tail_w, rear_blend)

        # ---- Neck_1 -> Neck_2 -> Head blend ----
        neck_y_mask = C.smoothstep(-0.56, -0.78, p.y)
        neck_z_mask = C.smoothstep(1.68, 1.88, p.z)
        neck_front_mask = C.smoothstep(-0.98, -1.16, p.y) * C.smoothstep(1.52, 1.72, p.z)
        neck_mask = max(neck_y_mask * neck_z_mask, neck_front_mask)
        if neck_mask > 1e-4:
            nw = blend_chain_weights(p, neck_segs, neck_names, sharpness=4.5, eps=0.05)
            out_w = {}
            add_weighted(out_w, base_w, 1.0 - neck_mask)
            add_weighted(out_w, nw, neck_mask)
            base_w = out_w

        # ---- Foreleg 3-segment capsule weights ----
        # Broad, continuous transitions protect the fused bottom keel, glowing orb, and trailing
        # teal side-ribbons from steep weight cliffs while keeping stirrups steady on Spine/Chest.
        z_stirrup = C.smoothstep(1.00, 1.24, p.z)
        ly_lo = C.smoothstep(-0.34, -0.66, p.y)             # 0.32m smooth flow into side ribbons
        ly_hi = C.smoothstep(-0.44, -0.62, p.y)             # keep stirrups (y>-0.45, z>1.15) rigid!
        leg_y_mask = ly_lo * (1.0 - z_stirrup) + ly_hi * z_stirrup
        leg_z_lo_mask = C.smoothstep(0.68, 1.06, p.z)       # 0.38m smooth flow down into ribbon
        leg_z_hi_mask = C.smoothstep(1.78, 1.54, p.z)       # smooth shoulder roll into Chest
        leg_mid_mask = C.smoothstep(0.01, 0.21, abs_dx)     # 0.20m gentle midline ramp (zero keel cliff!)
        orb_dist = (p - ORB_CENTER).length
        orb_mask = C.smoothstep(0.20, 0.33, orb_dist)       # smooth orb protection

        leg_mask = leg_y_mask * leg_z_lo_mask * leg_z_hi_mask * leg_mid_mask * orb_mask

        if leg_mask > 1e-4:
            if dx >= 0.0:
                c_segs, c_names = fl_chain_segs, fl_chain_names
            else:
                c_segs, c_names = fr_chain_segs, fr_chain_names
            min_d = min(C.point_to_segment_dist(p, a, b)[0] for a, b in c_segs)
            dist_mask = C.smoothstep(0.32, 0.12, min_d)
            eff_mask = leg_mask * dist_mask
            if eff_mask > 1e-4:
                lw = blend_chain_weights(p, c_segs, c_names, sharpness=3.4, eps=0.045)
                out_w = {}
                add_weighted(out_w, base_w, 1.0 - eff_mask)
                add_weighted(out_w, lw, eff_mask)
                base_w = out_w

        weights[vi] = base_w

    # 3. Smooth Wendland C2 spatial Laplacian strictly in the fused chest-keel/hoof/ribbon zone
    smooth_transition_zone(verts, main_list, kd_main, weights, passes=12, radius=0.14, alpha=0.65)

    # 4. Rigidly pin every detached floating spectral wisp to the dominant bone of its nearest main-island neighbor
    wisp_assignments = []
    for isl in detached_islands:
        pts = [verts[vi].co for vi in isl]
        c = Vector((sum(p.x for p in pts), sum(p.y for p in pts), sum(p.z for p in pts))) / len(pts)
        _, nearest_vi, ndist = kd_main.find(c)
        nw = weights[nearest_vi]
        dom_bone = max(nw.items(), key=lambda kv: kv[1])[0]
        if dom_bone == "Root":
            dom_bone = "Tail_3"
        for vi in isl:
            weights[vi] = {dom_bone: 1.0}
        wisp_assignments.append((len(isl), (round(c.x, 2), round(c.y, 2), round(c.z, 2)), dom_bone, round(ndist, 3)))

    print(f"ISLANDS: main={len(main_island)}, detached_wisps={len(detached_islands)}")
    for info in wisp_assignments:
        print(f"  wisp n={info[0]:3d} C={info[1]} -> RIGID {info[2]} (nn_dist={info[3]}m)")

    C.normalize_and_apply_weights(obj, arm_obj, bone_names, weights, fallback_bone="Spine")
    return weights, bone_names


def make_pose_helpers(arm_obj):
    rest_q = {}
    rest_r_inv = {}
    for b in arm_obj.data.bones:
        r3 = b.matrix_local.to_3x3()
        rest_q[b.name] = r3.to_quaternion().normalized()
        rest_r_inv[b.name] = r3.inverted()

    WX = Vector((1.0, 0.0, 0.0))
    WY = Vector((0.0, 1.0, 0.0))
    WZ = Vector((0.0, 0.0, 1.0))

    def q_world(bname, rx_deg=0.0, ry_deg=0.0, rz_deg=0.0):
        qw = (
            Quaternion(WZ, math.radians(rz_deg))
            @ Quaternion(WY, math.radians(ry_deg))
            @ Quaternion(WX, math.radians(rx_deg))
        )
        rq = rest_q[bname]
        return (rq.inverted() @ qw @ rq).normalized()

    def loc_world(bname, dx=0.0, dy=0.0, dz=0.0):
        return rest_r_inv[bname] @ Vector((dx, dy, dz))

    return q_world, loc_world


def build_animations(arm_obj):
    q_w, loc_w = make_pose_helpers(arm_obj)

    # World-axis rotation signs (Blender: -Y forward, +X left, +Z up):
    #   Spine/Chest/Neck/Head (forward -Y): -rx pitches UP, +rx pitches DOWN.
    #   Legs (downward -Z): -rx swings FORWARD (-Y), +rx swings/tucks BACK (+Y).
    #   Tail (rearward +Y): +rx pitches UP (+Z), -rx pitches DOWN (-Z).
    #   Yaw (+rz): forward (-Y) -> +X (left); rear (+Y) -> -X (right).

    def eval_idle(t):
        ph = 2.0 * math.pi * t
        pose = {}
        # Serene calm float: 2Hz vertical pulse (one per foreleg beat) + steady pitch so FL/FR stay symmetric; total dz = 0.020m (<= 0.025m)
        dz = 0.010 * math.sin(2.0 * ph)
        pose["Spine"] = (loc_w("Spine", dz=dz), q_w("Spine", rx_deg=0.0, ry_deg=0.6 * math.sin(ph)))
        pose["Chest"] = (None, q_w("Chest", rx_deg=0.0, rz_deg=0.5 * math.sin(ph - 0.5)))
        pose["Neck_1"] = (None, q_w("Neck_1", rx_deg=-1.8 * math.sin(ph - 0.9), rz_deg=2.0 * math.sin(ph)))
        pose["Neck_2"] = (None, q_w("Neck_2", rx_deg=1.6 * math.sin(ph - 1.2), rz_deg=2.2 * math.sin(ph - 0.4)))
        pose["Head"] = (None, q_w("Head", rx_deg=2.4 * math.sin(ph - 1.5), rz_deg=3.0 * math.sin(ph - 0.8), ry_deg=1.2 * math.sin(ph)))

        # Gentle antiphase hover-tread across ALL 3 joints of FL and FR
        for prefix, phase_off, sgn in [("Leg_FL", 0.0, 1.0), ("Leg_FR", math.pi, -1.0)]:
            p = ph + phase_off
            pose[f"{prefix}_1"] = (None, q_w(f"{prefix}_1", rx_deg=-6.5 * math.sin(p), ry_deg=1.2 * sgn * math.cos(p)))
            pose[f"{prefix}_2"] = (None, q_w(f"{prefix}_2", rx_deg=8.0 * math.sin(p + 1.40)))
            pose[f"{prefix}_3"] = (None, q_w(f"{prefix}_3", rx_deg=7.5 * math.sin(p + 2.20)))

        # Hypnotic fluid aurora ribbon wave along Tail_1..4 (gentle lift keeps tip off Z=0 plane)
        tail_yaw_amp = [3.5, 5.5, 8.0, 10.5]
        tail_pit_amp = [2.2, 3.8, 5.5, 7.2]
        tail_pit_bias = [4.0, 3.0, 1.8, 0.8]
        for i in range(4):
            bn = f"Tail_{i+1}"
            pose[bn] = (
                None,
                q_w(
                    bn,
                    rx_deg=tail_pit_bias[i] + tail_pit_amp[i] * math.sin(ph - 0.70 * i),
                    rz_deg=tail_yaw_amp[i] * math.sin(ph - 0.65 * i + 0.4),
                    ry_deg=1.5 * math.sin(ph - 0.80 * i),
                ),
            )
        return pose

    def eval_run(t):
        ph = 2.0 * math.pi * t
        pose = {}
        # Serene calm hover-gallop float: 2Hz vertical bob & pitch pulse (one per foreleg beat) so FL/FR stay symmetric; total dz = 0.030m (<= 0.04m)
        dz = 0.015 * math.sin(2.0 * ph)
        pose["Spine"] = (
            loc_w("Spine", dz=dz),
            q_w("Spine", rx_deg=-1.0 - 0.4 * math.sin(2.0 * ph), ry_deg=1.3 * math.sin(ph), rz_deg=0.7 * math.cos(ph)),
        )
        pose["Chest"] = (
            None,
            q_w("Chest", rx_deg=-1.4, rz_deg=-1.0 * math.cos(ph), ry_deg=-0.8 * math.sin(ph)),
        )
        pose["Neck_1"] = (None, q_w("Neck_1", rx_deg=-3.8 + 1.4 * math.sin(ph - 0.5), rz_deg=1.2 * math.sin(ph)))
        pose["Neck_2"] = (None, q_w("Neck_2", rx_deg=2.0 + 1.6 * math.sin(ph - 0.9), rz_deg=1.0 * math.sin(ph - 0.4)))
        pose["Head"] = (None, q_w("Head", rx_deg=2.6 + 2.0 * math.sin(ph - 1.3), rz_deg=1.4 * math.sin(ph - 0.7)))

        # TRUE antiphase equine reach / tuck across ALL 3 joints (no max(0,...) locks!).
        # Traveling flexion phase: shoulder -> knee tuck/extend -> fetlock curl.
        for prefix, phase_off, sgn in [("Leg_FL", 0.0, 1.0), ("Leg_FR", math.pi, -1.0)]:
            p = ph + phase_off
            rx1 = -16.0 * math.sin(p)
            rx2 = 16.0 * math.sin(p + 1.50)
            rx3 = 16.5 * math.sin(p + 2.30)
            pose[f"{prefix}_1"] = (None, q_w(f"{prefix}_1", rx_deg=rx1, ry_deg=2.0 * sgn * math.sin(p)))
            pose[f"{prefix}_2"] = (None, q_w(f"{prefix}_2", rx_deg=rx2))
            pose[f"{prefix}_3"] = (None, q_w(f"{prefix}_3", rx_deg=rx3))

        # Flowing aurora ribbon wave trailing the gallop (slightly elevated off Z=0)
        tail_yaw_amp = [6.0, 9.5, 13.5, 17.5]
        tail_pit_amp = [4.0, 6.8, 9.8, 13.0]
        tail_pit_bias = [6.0, 4.4, 2.8, 1.4]
        for i in range(4):
            bn = f"Tail_{i+1}"
            pose[bn] = (
                None,
                q_w(
                    bn,
                    rx_deg=tail_pit_bias[i] + tail_pit_amp[i] * math.sin(ph - 0.72 * i),
                    rz_deg=tail_yaw_amp[i] * math.sin(ph - 0.68 * i + 0.3),
                    ry_deg=2.5 * math.sin(ph - 0.75 * i),
                ),
            )
        return pose

    def eval_fly(t):
        ph = 2.0 * math.pi * t
        pose = {}
        # Serene soaring float: 2Hz vertical pulse (one per foreleg beat) so FL/FR stay symmetric; total dz = 0.044m (<= 0.045m)
        dz = 0.022 * math.sin(2.0 * ph)
        pose["Spine"] = (
            loc_w("Spine", dz=dz),
            q_w("Spine", rx_deg=-2.2, ry_deg=1.8 * math.sin(ph), rz_deg=0.8 * math.cos(ph)),
        )
        pose["Chest"] = (
            None,
            q_w("Chest", rx_deg=-1.8, rz_deg=-1.0 * math.cos(ph)),
        )
        pose["Neck_1"] = (None, q_w("Neck_1", rx_deg=-5.5 + 1.5 * math.sin(ph - 0.5), rz_deg=1.2 * math.sin(ph)))
        pose["Neck_2"] = (None, q_w("Neck_2", rx_deg=2.6 + 1.6 * math.sin(ph - 0.9), rz_deg=1.0 * math.sin(ph - 0.35)))
        pose["Head"] = (None, q_w("Head", rx_deg=3.2 + 2.0 * math.sin(ph - 1.3), rz_deg=1.4 * math.sin(ph - 0.65)))

        # TRUE antiphase aerial reach/tuck glide (graceful swept-back tuck bias)
        for prefix, phase_off, sgn in [("Leg_FL", 0.0, 1.0), ("Leg_FR", math.pi, -1.0)]:
            p = ph + phase_off
            rx1 = 2.5 - 14.5 * math.sin(p)
            rx2 = 4.0 + 15.0 * math.sin(p + 1.50)
            rx3 = 5.0 + 16.0 * math.sin(p + 2.30)
            pose[f"{prefix}_1"] = (None, q_w(f"{prefix}_1", rx_deg=rx1, ry_deg=2.0 * sgn * math.sin(p)))
            pose[f"{prefix}_2"] = (None, q_w(f"{prefix}_2", rx_deg=rx2))
            pose[f"{prefix}_3"] = (None, q_w(f"{prefix}_3", rx_deg=rx3))

        # Lush streaming aerial aurora wave along Tail_1..4 (elevated clear of Z=0)
        tail_yaw_amp = [6.5, 10.5, 15.0, 19.5]
        tail_pit_amp = [5.0, 8.2, 11.8, 15.5]
        tail_pit_bias = [7.5, 5.4, 3.4, 1.6]
        for i in range(4):
            bn = f"Tail_{i+1}"
            pose[bn] = (
                None,
                q_w(
                    bn,
                    rx_deg=tail_pit_bias[i] + tail_pit_amp[i] * math.sin(ph - 0.78 * i),
                    rz_deg=tail_yaw_amp[i] * math.sin(ph - 0.68 * i + 0.2),
                    ry_deg=3.0 * math.sin(ph - 0.80 * i),
                ),
            )
        return pose

    eval_map = {"Idle": eval_idle, "Run": eval_run, "Fly": eval_fly}
    for aname, f0, f1 in C.CLIP_SPECS:
        C.bake_action(arm_obj, aname, f0, f1, eval_map[aname])


def diagnose_motion(arm_obj):
    print("\n=== MOTION DIAGNOSTICS ===")
    scene = bpy.context.scene
    for aname, f0, f1 in C.CLIP_SPECS:
        arm_obj.animation_data.action = bpy.data.actions[aname]
        root_zs, spine_zs = [], []
        fl_y, fr_y = [], []
        fl_z, fr_z = [], []
        tail_zs = [[] for _ in range(4)]
        for f in range(f0, f1 + 1):
            scene.frame_set(f)
            bpy.context.view_layer.update()
            root_zs.append((arm_obj.matrix_world @ arm_obj.pose.bones["Root"].head).z)
            spine_zs.append((arm_obj.matrix_world @ arm_obj.pose.bones["Spine"].head).z)
            fl_p = arm_obj.matrix_world @ arm_obj.pose.bones["Leg_FL_3"].tail
            fr_p = arm_obj.matrix_world @ arm_obj.pose.bones["Leg_FR_3"].tail
            fl_y.append(fl_p.y); fr_y.append(fr_p.y)
            fl_z.append(fl_p.z); fr_z.append(fr_p.z)
            for i in range(4):
                tail_zs[i].append((arm_obj.matrix_world @ arm_obj.pose.bones[f"Tail_{i+1}"].tail).z)
        mf = sum(fl_y) / len(fl_y)
        mr = sum(fr_y) / len(fr_y)
        num = sum((a - mf) * (b - mr) for a, b in zip(fl_y, fr_y))
        den = math.sqrt(sum((a - mf) ** 2 for a in fl_y) * sum((b - mr) ** 2 for b in fr_y))
        corr = num / den if den > 1e-9 else 0.0
        print(
            f"  {aname:4s}: Root_dZ={max(root_zs)-min(root_zs):.4f}m | "
            f"Spine_dZ={max(spine_zs)-min(spine_zs):.4f}m | "
            f"FL_dY={max(fl_y)-min(fl_y):.3f}m dZ={max(fl_z)-min(fl_z):.3f}m | "
            f"FR_dY={max(fr_y)-min(fr_y):.3f}m dZ={max(fr_z)-min(fr_z):.3f}m | "
            f"antiphase_r={corr:+.3f} | "
            f"Tail_dZ={[round(max(zs)-min(zs), 3) for zs in tail_zs]}"
        )


def main():
    obj = C.load_clean_mesh(SRC_FBX, MAT_NAME)
    bone_specs = build_bone_specs()
    arm_obj = C.build_armature("Armature", bone_specs)
    compute_weights(obj, arm_obj, bone_specs)
    build_animations(arm_obj)
    diagnose_motion(arm_obj)

    val = C.validate_exported_rig(obj, arm_obj)
    print(f"\nVALIDATION: {val}")

    # Strip any orphan image datablocks inherited from clean source FBX
    for im in list(bpy.data.images):
        bpy.data.images.remove(im)

    C.export_mount_fbx(obj, arm_obj, OUT_FBX)
    print(f"EXPORTED: {OUT_FBX} ({os.path.getsize(OUT_FBX)} bytes)")

    frames_info = [
        ("Idle f1 (rest + bones)",       "Idle", 1,  True),
        ("Run f8 (FL reach / FR tuck)",  "Run",  8,  True),
        ("Run f23 (FR reach / FL tuck)", "Run",  23, True),
        ("Fly f11 (aerial antiphase)",   "Fly",  11, True),
    ]
    C.render_pose_strip_qa(obj, arm_obj, MOUNT_ID, OUT_QA, frames_info)
    print(f"QA PNG: {OUT_QA}")


if __name__ == "__main__":
    main()
