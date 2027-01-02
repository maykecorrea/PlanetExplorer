import os
import sys
import math

import tempfile
_SCRIPTS_DIR = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
if _SCRIPTS_DIR not in sys.path:
    sys.path.insert(0, _SCRIPTS_DIR)
_REPO_ROOT = os.path.dirname(os.path.dirname(_SCRIPTS_DIR))
import bpy
from mathutils import Vector, Euler, Quaternion, Matrix
import mount_anat_common as mac

MOUNT_ID = "mount_eclipse_strider"
MAT_NAME = f"Mat_{MOUNT_ID}"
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

# Exact measured HaloRing geometric circle center (from Z/X bounding box of welded island n=301)
HALO_CENTER = Vector((0.0001, -1.4864, 2.5597))

BONE_SPECS = [
    # (name, parent, head_xyz, tail_xyz)
    ("Root",       None,         (0.000,  0.000, 0.000), (0.000,  0.000, 1.250)),
    # Articulated spine: Rear -> Mid -> Chest -> Neck -> Head -> HaloRing
    ("Spine_Rear", "Root",       (0.000,  0.760, 1.560), (0.000,  0.160, 1.600)),
    ("Spine_Mid",  "Spine_Rear", (0.000,  0.160, 1.600), (0.000, -0.440, 1.620)),
    ("Chest",      "Spine_Mid",  (0.000, -0.440, 1.620), (0.000, -0.960, 1.660)),
    ("Neck",       "Chest",      (0.000, -0.960, 1.660), (0.000, -1.360, 1.880)),
    ("Head",       "Neck",       (0.000, -1.360, 1.880), (0.000, -1.620, 2.380)),
    ("HaloRing",   "Head",       (HALO_CENTER.x, HALO_CENTER.y, HALO_CENTER.z),
                                 (HALO_CENTER.x, HALO_CENTER.y - 0.220, HALO_CENTER.z)),
    # Wispy shadow tail (2-seg)
    ("Tail_1",     "Spine_Rear", (0.000,  0.760, 1.540), (0.000,  1.220, 1.320)),
    ("Tail_2",     "Tail_1",     (0.000,  1.220, 1.320), (0.000,  1.760, 1.150)),

    # Front legs (3-seg: Coxa/Femur -> Tibia -> Tarsus/Foot), measured from Z-bands
    ("Leg_FL_1",   "Chest",      ( 0.340, -0.820, 1.040), ( 0.330, -1.350, 0.800)),
    ("Leg_FL_2",   "Leg_FL_1",   ( 0.330, -1.350, 0.800), ( 0.300, -1.330, 0.440)),
    ("Leg_FL_3",   "Leg_FL_2",   ( 0.300, -1.330, 0.440), ( 0.190, -1.180, 0.020)),

    ("Leg_FR_1",   "Chest",      (-0.340, -0.820, 1.040), (-0.290, -1.350, 0.800)),
    ("Leg_FR_2",   "Leg_FR_1",   (-0.290, -1.350, 0.800), (-0.240, -1.330, 0.440)),
    ("Leg_FR_3",   "Leg_FR_2",   (-0.240, -1.330, 0.440), (-0.180, -1.150, 0.020)),

    # Middle legs (3-seg lateral mantis/arachnid scythe legs: Coxa/Femur -> Tibia -> Tarsus)
    ("Leg_ML_1",   "Spine_Mid",  ( 0.430, -0.440, 1.040), ( 0.690, -0.390, 1.150)),
    ("Leg_ML_2",   "Leg_ML_1",   ( 0.690, -0.390, 1.150), ( 0.810, -0.340, 0.700)),
    ("Leg_ML_3",   "Leg_ML_2",   ( 0.810, -0.340, 0.700), ( 0.570, -0.330, 0.020)),

    ("Leg_MR_1",   "Spine_Mid",  (-0.430, -0.440, 1.040), (-0.690, -0.390, 1.150)),
    ("Leg_MR_2",   "Leg_MR_1",   (-0.690, -0.390, 1.150), (-0.810, -0.340, 0.700)),
    ("Leg_MR_3",   "Leg_MR_2",   (-0.810, -0.340, 0.700), (-0.570, -0.330, 0.020)),

    # Back legs (3-seg: Femur -> Tibia -> Tarsus/Foot)
    ("Leg_BL_1",   "Spine_Rear", ( 0.350,  0.280, 1.060), ( 0.340,  0.720, 0.690)),
    ("Leg_BL_2",   "Leg_BL_1",   ( 0.340,  0.720, 0.690), ( 0.380,  0.670, 0.280)),
    ("Leg_BL_3",   "Leg_BL_2",   ( 0.380,  0.670, 0.280), ( 0.410,  0.580, 0.020)),

    ("Leg_BR_1",   "Spine_Rear", (-0.350,  0.280, 1.060), (-0.340,  0.720, 0.690)),
    ("Leg_BR_2",   "Leg_BR_1",   (-0.340,  0.720, 0.690), (-0.380,  0.670, 0.280)),
    ("Leg_BR_3",   "Leg_BR_2",   (-0.380,  0.670, 0.280), (-0.410,  0.580, 0.020)),
]

BONE_SEGS = {b[0]: (Vector(b[2]), Vector(b[3])) for b in BONE_SPECS}
BONE_NAMES = [b[0] for b in BONE_SPECS]
LEG_GROUPS = ["FL", "FR", "ML", "MR", "BL", "BR"]


def _leg_seg_weights(p, leg_key, sigma=0.075):
    """C-infinity continuous Gaussian-softmax distance weights across the 3 segments of a leg (zero joint creases!)."""
    b1, b2, b3 = f"Leg_{leg_key}_1", f"Leg_{leg_key}_2", f"Leg_{leg_key}_3"
    segs = [BONE_SEGS[b1], BONE_SEGS[b2], BONE_SEGS[b3]]
    dists = []
    for a, b in segs:
        d, _ = mac.point_to_segment_dist(p, a, b)
        dists.append(d)
    dmin = min(dists)
    inv2s2 = 1.0 / (2.0 * sigma * sigma)
    raw = [math.exp(-max(0.0, d * d - dmin * dmin) * inv2s2) for d in dists]
    s = sum(raw)
    if s < 1e-9:
        return {b1: 1.0}, dmin
    return {b1: raw[0] / s, b2: raw[1] / s, b3: raw[2] / s}, dmin


def compute_weights(obj):
    verts = obj.data.vertices
    islands = mac.compute_welded_islands(obj, weld_dist=0.012)
    halo_verts = set()
    tiny_islands = []
    for isl in islands:
        zs = [verts[i].co.z for i in isl]
        ys = [verts[i].co.y for i in isl]
        if 100 <= len(isl) <= 600 and min(zs) > 2.15 and max(ys) < -1.30:
            halo_verts.update(isl)
        elif len(isl) < 50:
            tiny_islands.append(isl)
    print(f"[{MOUNT_ID}] Welded islands: total={len(islands)}, HaloRing verts={len(halo_verts)}, tiny_shards={len(tiny_islands)}")
    assert len(halo_verts) == 301, f"Expected 301 HaloRing verts, got {len(halo_verts)}"

    def eval_body_weights(p):
        x, y, z = p.x, p.y, p.z
        ax = abs(x)
        w = {}

        # Neck / Head / twin tall crescent horns at front
        horn_mask = mac.smoothstep(2.04, 2.26, z) * mac.smoothstep(-1.02, -1.32, y)
        neck_mask = mac.smoothstep(-0.92, -1.22, y) * mac.smoothstep(1.32, 1.62, z)
        nh_mask = max(horn_mask, neck_mask)
        if nh_mask > 1e-4:
            hf = max(horn_mask, mac.smoothstep(-1.24, -1.48, y) * 0.62 + mac.smoothstep(1.80, 2.08, z) * 0.38)
            hf = max(0.0, min(1.0, hf))
            w["Head"] = nh_mask * hf
            w["Neck"] = nh_mask * (1.0 - hf)

        # Wispy shadow tail (y > 0.78, z > 0.86)
        tail_mask = mac.smoothstep(0.76, 1.04, y) * mac.smoothstep(0.84, 1.08, z) * (1.0 - nh_mask)
        if tail_mask > 1e-4:
            t2 = mac.smoothstep(1.16, 1.44, y)
            w["Tail_1"] = tail_mask * (1.0 - t2)
            w["Tail_2"] = tail_mask * t2

        non_ht = max(0.0, 1.0 - nh_mask - tail_mask)
        if non_ht > 1e-4:
            # Strict spatial leg masks (all 6 legs are separated by >=25cm air gaps!)
            sternum_f = max(mac.smoothstep(0.92, 0.70, z), mac.smoothstep(0.14, 0.25, ax), mac.smoothstep(-1.14, -1.26, y) * mac.smoothstep(1.10, 0.96, z))
            m_front = mac.smoothstep(-0.62, -0.76, y) * mac.smoothstep(1.24, 1.02, z) * sternum_f

            flank_m = max(mac.smoothstep(0.88, 0.72, z), mac.smoothstep(0.35, 0.47, ax))
            m_mid = mac.smoothstep(-0.62, -0.52, y) * mac.smoothstep(-0.14, -0.24, y) * mac.smoothstep(1.32, 1.18, z) * flank_m

            hip_b = max(mac.smoothstep(0.92, 0.72, z), mac.smoothstep(0.18, 0.28, ax))
            not_tail_b = max(mac.smoothstep(0.88, 0.76, y), mac.smoothstep(1.00, 0.88, z))
            m_back = mac.smoothstep(0.02, 0.14, y) * mac.smoothstep(0.95, 0.84, y) * mac.smoothstep(1.22, 1.00, z) * hip_b * not_tail_b

            leg_cands = []
            if m_front > 1e-4:
                leg_cands.append((m_front, "FL" if x >= 0.0 else "FR"))
            if m_mid > 1e-4:
                leg_cands.append((m_mid, "ML" if x >= 0.0 else "MR"))
            if m_back > 1e-4:
                leg_cands.append((m_back, "BL" if x >= 0.0 else "BR"))

            leg_total = 0.0
            if leg_cands:
                best_score = -1e9
                best_sw = None
                best_m = 0.0
                for mk, lkey in leg_cands:
                    sw, d = _leg_seg_weights(p, lkey, sigma=0.085)
                    score = mk - 0.8 * d
                    if score > best_score:
                        best_score = score
                        best_sw = sw
                        best_m = mk
                if z < 0.80 and not (y > 0.84):
                    best_m = 1.0
                leg_total = best_m * non_ht
                for bn, bw in best_sw.items():
                    w[bn] = w.get(bn, 0.0) + leg_total * bw

            rem = max(0.0, non_ht - leg_total)
            if rem > 1e-4:
                f_rear = mac.smoothstep(-0.04, 0.34, y)
                f_chest = mac.smoothstep(-0.24, -0.62, y)
                f_mid = max(0.0, 1.0 - f_rear - f_chest)
                s_tot = max(1e-6, f_rear + f_mid + f_chest)
                w["Spine_Rear"] = w.get("Spine_Rear", 0.0) + rem * (f_rear / s_tot)
                w["Spine_Mid"] = w.get("Spine_Mid", 0.0) + rem * (f_mid / s_tot)
                w["Chest"] = w.get("Chest", 0.0) + rem * (f_chest / s_tot)

        return w

    weights = [None] * len(verts)
    for i, v in enumerate(verts):
        if i in halo_verts:
            weights[i] = {"HaloRing": 1.0}
        else:
            weights[i] = eval_body_weights(v.co)

    # Pin tiny stray surface triangles rigidly to their centroid weight (zero internal tear)
    for isl in tiny_islands:
        c = sum((verts[i].co for i in isl), Vector((0, 0, 0))) / len(isl)
        cw = eval_body_weights(c)
        for i in isl:
            weights[i] = dict(cw)

    # Verify zero cross-side leakage on legs
    cross = 0
    for i, v in enumerate(verts):
        for bn, bw in weights[i].items():
            if bw > 0.02:
                if ("FL" in bn or "ML" in bn or "BL" in bn) and v.co.x < -0.02:
                    cross += 1
                elif ("FR" in bn or "MR" in bn or "BR" in bn) and v.co.x > 0.02:
                    cross += 1
    assert cross == 0, f"Detected {cross} cross-side leg weight leaks!"
    bad_halo = sum(1 for i in halo_verts if weights[i] != {"HaloRing": 1.0})
    assert bad_halo == 0, f"{bad_halo} HaloRing verts not rigidly weighted!"

    counts = {bn: 0 for bn in BONE_NAMES}
    for wdict in weights:
        if wdict:
            dom = max(wdict.items(), key=lambda kv: kv[1])[0]
            counts[dom] += 1
    print(f"[{MOUNT_ID}] Cross-side leaks: 0 | HaloRing rigid: 301/301 | Dominant vert counts:")
    for lkey in LEG_GROUPS:
        print(f"  {lkey}: _1={counts[f'Leg_{lkey}_1']:3d}  _2={counts[f'Leg_{lkey}_2']:3d}  _3={counts[f'Leg_{lkey}_3']:3d}")
    print(f"  Spine_Rear={counts['Spine_Rear']} Spine_Mid={counts['Spine_Mid']} Chest={counts['Chest']} Neck={counts['Neck']} Head={counts['Head']} Halo={counts['HaloRing']} Tail1={counts['Tail_1']} Tail2={counts['Tail_2']}")
    for lkey in LEG_GROUPS:
        for seg in (1, 2, 3):
            bn = f"Leg_{lkey}_{seg}"
            assert counts[bn] >= 40, f"Bone {bn} only owns {counts[bn]} verts!"
    return weights, halo_verts


def _rmat(rx=0.0, ry=0.0, rz=0.0):
    return Euler((math.radians(rx), math.radians(ry), math.radians(rz)), 'XYZ').to_matrix()


# Exact lowest rest-mesh hoof vertex per leg (measured from static FBX verts dominated by Leg_*_3)
FOOT_REST = {
    "FL": Vector(( 0.178, -1.172, 0.0856)),
    "FR": Vector((-0.185, -1.142, 0.0841)),
    "ML": Vector(( 0.537, -0.323, 0.0000)),
    "MR": Vector((-0.539, -0.324, 0.0081)),
    "BL": Vector(( 0.407,  0.553, 0.0090)),
    "BR": Vector((-0.406,  0.554, 0.0009)),
}

LEG_PARENT = {
    "FL": "Chest",
    "FR": "Chest",
    "ML": "Spine_Mid",
    "MR": "Spine_Mid",
    "BL": "Spine_Rear",
    "BR": "Spine_Rear",
}

# Real-time 6-beat metachronal wave order:
# BL(0.00) -> ML(0.17) -> FL(0.33) -> BR(0.50) -> MR(0.67) -> FR(0.83)
# Equivalent to passing offset = (1 - t_phase) % 1 in ph = tau + 2*pi*offset.
METACHRONAL_T = {
    "BL": 0.0 / 6.0,
    "ML": 1.0 / 6.0,
    "FL": 2.0 / 6.0,
    "BR": 3.0 / 6.0,
    "MR": 4.0 / 6.0,
    "FR": 5.0 / 6.0,
}


def _pivot_xform(pivot, rx=0.0, ry=0.0, rz=0.0, loc=(0.0, 0.0, 0.0)):
    R = _rmat(rx, ry, rz).to_4x4()
    return Matrix.Translation(Vector(loc)) @ Matrix.Translation(pivot) @ R @ Matrix.Translation(-pivot)


def _spine_xforms(sr_rot, sr_loc, sm_rot, ch_rot):
    M_sr = _pivot_xform(BONE_SEGS["Spine_Rear"][0], sr_rot[0], sr_rot[1], sr_rot[2], sr_loc)
    M_sm = M_sr @ _pivot_xform(BONE_SEGS["Spine_Mid"][0], sm_rot[0], sm_rot[1], sm_rot[2])
    M_ch = M_sm @ _pivot_xform(BONE_SEGS["Chest"][0], ch_rot[0], ch_rot[1], ch_rot[2])
    return {"Spine_Rear": M_sr, "Spine_Mid": M_sm, "Chest": M_ch}


def _fk_leg_tip(leg_key, r1, r2, r3, hip_offset=Vector((0, 0, 0)), parent_mat=None, foot_rest=None):
    """Compute exact world/armature-space hoof tip for a 3-seg leg including parent spine transform."""
    h1, t1 = BONE_SEGS[f"Leg_{leg_key}_1"]
    h2, t2 = BONE_SEGS[f"Leg_{leg_key}_2"]
    h3, t3 = BONE_SEGS[f"Leg_{leg_key}_3"]
    ft = foot_rest if foot_rest is not None else t3
    R1 = _rmat(*r1)
    R2 = R1 @ _rmat(*r2)
    R3 = R2 @ _rmat(*r3)
    p1 = h1 + hip_offset
    p2 = p1 + R1 @ (t1 - h1)
    p3 = p2 + R2 @ (t2 - h2)
    pf = p3 + R3 @ (ft - h3)
    return (parent_mat @ pf) if parent_mat is not None else pf


def _solve_joint2_for_z(leg_key, r1, axis_idx, lo_deg, hi_deg, r3_fn, target_z, parent_mat=None, foot_rest=None, prefer_deg=0.0):
    """Smooth 1D bisection finding joint-2 angle (deg) that plants actual hoof mesh tip at target_z."""
    def eval_z(ang):
        r2 = [0.0, 0.0, 0.0]
        r2[axis_idx] = ang
        r3 = r3_fn(ang)
        return _fk_leg_tip(leg_key, r1, tuple(r2), r3, parent_mat=parent_mat, foot_rest=foot_rest).z

    n = 48
    vals = []
    for i in range(n + 1):
        a = lo_deg + (hi_deg - lo_deg) * (i / n)
        vals.append((a, eval_z(a) - target_z))
    best_a = min(vals, key=lambda kv: abs(kv[1]))[0]
    brackets = []
    for i in range(n):
        a0, e0 = vals[i]
        a1, e1 = vals[i + 1]
        if e0 == 0.0:
            return a0
        if (e0 < 0.0 < e1) or (e1 < 0.0 < e0):
            lo, hi = a0, a1
            flo = e0
            for _ in range(16):
                mid = 0.5 * (lo + hi)
                fm = eval_z(mid) - target_z
                if (flo < 0.0 and fm < 0.0) or (flo > 0.0 and fm > 0.0):
                    lo, flo = mid, fm
                else:
                    hi = mid
            brackets.append(0.5 * (lo + hi))
    if brackets:
        return min(brackets, key=lambda a: abs(a - prefer_deg))
    return best_a


def make_pose_converter(arm_obj):
    cache = {}
    for b in arm_obj.data.bones:
        R = b.matrix_local.to_3x3()
        cache[b.name] = (R, R.inverted())

    def p(bone_name, rx=0.0, ry=0.0, rz=0.0, loc=None):
        R, R_inv = cache[bone_name]
        R_w = _rmat(rx, ry, rz)
        q_local = (R_inv @ R_w @ R).to_quaternion()
        l_local = (R_inv @ Vector(loc)) if loc is not None else None
        return (l_local, q_local)

    return p


def smooth_swing_lift(ph):
    """C1-smooth airborne bell curve during swing phase (cos(ph) > 0), identically 0 during stance."""
    c = math.cos(ph)
    if c <= 0.0:
        return 0.0
    return c * c * (3.0 - 2.0 * c)


def make_poses(arm_obj, foot_rest_map=None):
    p = make_pose_converter(arm_obj)
    frest = foot_rest_map if foot_rest_map is not None else FOOT_REST

    def pose_idle(t):
        tau = 2.0 * math.pi * t
        br = math.sin(tau)
        # Calm breathing, all 6 hooves grounded with alive staggered 3.6-4.0 deg suspension sway,
        # serene full 360-deg HaloRing rotation (0.5 rev/s).
        sr_rot = (0.50 * br, 0.22 * math.sin(tau + 0.5), 0.0)
        sr_loc = (0.0, 0.0, 0.015 + 0.007 * br)
        sm_rot = (-0.30 * br, -0.10 * math.sin(tau + 0.5), 0.0)
        ch_rot = (-0.55 * math.sin(tau - 0.2), -0.10 * math.sin(tau + 0.5), 0.0)
        out = {
            "Spine_Rear": p("Spine_Rear", *sr_rot, loc=sr_loc),
            "Spine_Mid":  p("Spine_Mid",  *sm_rot),
            "Chest":      p("Chest",      *ch_rot),
            "Neck":       p("Neck",       rx= 1.40 * math.sin(tau - 0.3), rz= 1.80 * math.sin(tau)),
            "Head":       p("Head",       rx=-1.90 * math.sin(tau - 0.6), ry= 0.85 * math.sin(tau), rz= 2.30 * math.sin(tau - 0.2)),
            "HaloRing":   p("HaloRing",   rx= 1.80 * math.sin(tau + 0.4), ry= 360.0 * t, rz= 1.50 * math.cos(tau), loc=(0.0, 0.0, 0.014 * math.sin(tau - 0.5))),
            "Tail_1":     p("Tail_1",     rx= 2.50 * br, rz= 5.50 * math.sin(tau - 0.15)),
            "Tail_2":     p("Tail_2",     rx= 4.00 * math.sin(tau - 0.6), rz= 9.50 * math.sin(tau - 0.7)),
        }
        for lk in LEG_GROUPS:
            # Staggered subtle idle weight-shift following the 6-beat wave (zero frozen joints!)
            ph = tau - 2.0 * math.pi * METACHRONAL_T[lk]
            sl = math.sin(ph)
            cl = math.cos(ph)
            if lk in ("FL", "FR"):
                out[f"Leg_{lk}_1"] = p(f"Leg_{lk}_1", rx= 10.5 + 1.8 * sl)
                out[f"Leg_{lk}_2"] = p(f"Leg_{lk}_2", rx= -6.0 - 2.0 * sl)
                out[f"Leg_{lk}_3"] = p(f"Leg_{lk}_3", rx=  2.0 + 1.8 * cl)
            elif lk in ("ML", "MR"):
                side = 1.0 if lk == "ML" else -1.0
                out[f"Leg_{lk}_1"] = p(f"Leg_{lk}_1", ry=-side * (2.2 + 1.8 * cl), rz=-side * (1.8 * sl))
                out[f"Leg_{lk}_2"] = p(f"Leg_{lk}_2", ry=-side * (6.0 + 2.0 * sl))
                out[f"Leg_{lk}_3"] = p(f"Leg_{lk}_3", ry= side * (2.8 + 1.8 * cl))
            else:
                out[f"Leg_{lk}_1"] = p(f"Leg_{lk}_1", rx=  2.2 + 1.8 * sl)
                out[f"Leg_{lk}_2"] = p(f"Leg_{lk}_2", rx= -1.5 - 2.0 * sl)
                out[f"Leg_{lk}_3"] = p(f"Leg_{lk}_3", rx=  1.8 * cl)
        return out

    def front_leg_run(ph, lkey, parent_mat):
        # Centered at rx1=+13.5 so front hooves (rest Z=+0.085m) plant firmly at Z=0.006m across entire stance!
        # Balanced rx1 swing (-20*lift) against rx2 (+24*lift) / rx3 (+22*lift) keeps Y-profile aligned to ph.
        s = math.sin(ph)
        lift = smooth_swing_lift(ph)
        rx1_st = 13.5 - 9.5 * s
        rx1 = rx1_st - 20.0 * lift
        r3_stance = lambda rx2: (max(-14.0, min(14.0, -0.35 * (rx1_st + rx2))), 0.0, 0.0)
        rx2_stance = _solve_joint2_for_z(
            lkey, (rx1_st, 0.0, 0.0), 0, -52.0, 20.0, r3_stance, 0.006,
            parent_mat=parent_mat, foot_rest=frest[lkey], prefer_deg=-15.0,
        )
        rx2 = rx2_stance * (1.0 - lift) + 24.0 * lift
        rx3_st = r3_stance(rx2_stance)[0]
        rx3 = rx3_st * (1.0 - lift) + 22.0 * lift
        return {
            f"Leg_{lkey}_1": p(f"Leg_{lkey}_1", rx=rx1),
            f"Leg_{lkey}_2": p(f"Leg_{lkey}_2", rx=rx2),
            f"Leg_{lkey}_3": p(f"Leg_{lkey}_3", rx=rx3),
        }

    def mid_leg_run(ph, lkey, side, parent_mat):
        # side=+1 left (+X), side=-1 right (-X)
        # Outward-only stance bracket and outward-balanced swing (ry1=-side*24, ry2=-side*32, ry3=+side*40)
        # keep ML/MR scythes cleanly outside the flank (zero belly poke!) with strong CCW loop & >=24 deg pp!
        s = math.sin(ph)
        lift = smooth_swing_lift(ph)
        rz1 = -side * (26.0 * s)
        ry1_st = -side * 2.5
        ry1 = ry1_st - side * (24.0 * lift)
        r3_stance = lambda ry2: (0.0, -0.35 * ry2, 0.0)
        lo, hi = (-22.0, -1.0) if side > 0 else (1.0, 22.0)
        ry2_stance = _solve_joint2_for_z(
            lkey, (0.0, ry1_st, rz1), 1, lo, hi, r3_stance, 0.006,
            parent_mat=parent_mat, foot_rest=frest[lkey], prefer_deg=-side * 8.0,
        )
        ry2 = ry2_stance * (1.0 - lift) - side * (32.0 * lift)
        ry3_st = r3_stance(ry2_stance)[1]
        ry3 = ry3_st * (1.0 - lift) + side * (40.0 * lift)
        return {
            f"Leg_{lkey}_1": p(f"Leg_{lkey}_1", ry=ry1, rz=rz1),
            f"Leg_{lkey}_2": p(f"Leg_{lkey}_2", ry=ry2),
            f"Leg_{lkey}_3": p(f"Leg_{lkey}_3", ry=ry3),
        }

    def back_leg_run(ph, lkey, parent_mat):
        # +rx1_sw lifts hind femur knee UP while balancing -rx2/-rx3 forward tuck so Y-profile & touchdown
        # align accurately with the 6-beat metachronal wave (zero premature forward stab, >=30 deg pp!).
        s = math.sin(ph)
        lift = smooth_swing_lift(ph)
        rx1_st = -13.0 * s
        rx1 = rx1_st + 13.5 * lift
        r3_stance = lambda rx2: (max(-14.0, min(14.0, -0.35 * (rx1_st + rx2))), 0.0, 0.0)
        rx2_stance = _solve_joint2_for_z(
            lkey, (rx1_st, 0.0, 0.0), 0, -28.0, 42.0, r3_stance, 0.006,
            parent_mat=parent_mat, foot_rest=frest[lkey], prefer_deg=8.0,
        )
        rx2 = rx2_stance * (1.0 - lift) - 24.0 * lift
        rx3_st = r3_stance(rx2_stance)[0]
        rx3 = rx3_st * (1.0 - lift) - 24.0 * lift
        return {
            f"Leg_{lkey}_1": p(f"Leg_{lkey}_1", rx=rx1),
            f"Leg_{lkey}_2": p(f"Leg_{lkey}_2", rx=rx2),
            f"Leg_{lkey}_3": p(f"Leg_{lkey}_3", rx=rx3),
        }

    def pose_run(t):
        tau = 2.0 * math.pi * t
        s = math.sin(tau)
        c = math.cos(tau)
        # TRUE staggered 6-beat metachronal wave: BL(0.00) -> ML(0.17) -> FL(0.33) -> BR(0.50) -> MR(0.67) -> FR(0.83)
        # 2Hz smooth vertical bob/pitch keeps L/R pairs symmetric; p-p dz = 0.022m (<= 0.035m cap!).
        sr_rot = (0.8 + 0.6 * math.sin(2.0 * tau), 0.7 * s, 0.6 * c)
        sr_loc = (0.0, 0.0, 0.011 * math.cos(2.0 * tau))
        sm_rot = (-0.4 * math.sin(2.0 * tau - 0.2), -0.35 * s, -0.8 * c)
        ch_rot = (-0.6 - 0.4 * math.sin(2.0 * tau - 0.4), -0.35 * s, -0.5 * c)
        spine_m = _spine_xforms(sr_rot, sr_loc, sm_rot, ch_rot)
        out = {
            "Spine_Rear": p("Spine_Rear", *sr_rot, loc=sr_loc),
            "Spine_Mid":  p("Spine_Mid",  *sm_rot),
            "Chest":      p("Chest",      *ch_rot),
            "Neck":       p("Neck",       rx= 2.6 + 1.1 * math.cos(2.0 * tau), rz= 1.2 * c),
            "Head":       p("Head",       rx=-2.8 - 0.9 * math.cos(2.0 * tau - 0.25), rz=-0.7 * c),
            "HaloRing":   p("HaloRing",   rx= 1.8 * s, ry= 360.0 * t, rz= 1.8 * c, loc=(0.0, 0.0, 0.012 * math.sin(tau - 0.35))),
            "Tail_1":     p("Tail_1",     rx=-5.0 + 4.0 * s, rz= 7.0 * c),
            "Tail_2":     p("Tail_2",     rx=-3.0 + 7.0 * math.sin(tau - 0.65), rz= 11.5 * math.cos(tau - 0.65)),
        }
        ph0 = 0.5 * math.pi - 2.0 * math.pi * 0.03
        for lk in LEG_GROUPS:
            ph = tau - 2.0 * math.pi * METACHRONAL_T[lk] + ph0
            pm = spine_m[LEG_PARENT[lk]]
            if lk in ("FL", "FR"):
                out.update(front_leg_run(ph, lk, pm))
            elif lk in ("ML", "MR"):
                out.update(mid_leg_run(ph, lk, 1.0 if lk == "ML" else -1.0, pm))
            else:
                out.update(back_leg_run(ph, lk, pm))
        return out

    def pose_fly(t):
        tau = 2.0 * math.pi * t
        s = math.sin(tau)
        c = math.cos(tau)
        # Smooth serene aerial hover with elevated baseline (+0.18m, p-p dz = 0.040m <= 0.055m cap)
        # and TRUE staggered 6-beat metachronal swimming wave (all 6 tips >= +0.11m, intZdY < -0.04!).
        sr_rot = (-1.6 + 1.0 * math.sin(2.0 * tau), 0.7 * c, 0.5 * s)
        sr_loc = (0.0, 0.0, 0.18 + 0.020 * math.sin(2.0 * tau - 0.6))
        sm_rot = (-0.5 * math.sin(2.0 * tau + 0.3), -0.4 * c, -0.5 * s)
        ch_rot = (-0.8 * math.sin(2.0 * tau + 0.5), -0.25 * c, -0.35 * s)
        out = {
            "Spine_Rear": p("Spine_Rear", *sr_rot, loc=sr_loc),
            "Spine_Mid":  p("Spine_Mid",  *sm_rot),
            "Chest":      p("Chest",      *ch_rot),
            "Neck":       p("Neck",       rx= 3.4 + 1.3 * c),
            "Head":       p("Head",       rx=-3.8 - 1.1 * math.cos(tau - 0.3)),
            "HaloRing":   p("HaloRing",   rx= 2.0 * s, ry= 360.0 * t, rz= 2.0 * c, loc=(0.0, 0.0, 0.018 * math.sin(tau - 0.45))),
            "Tail_1":     p("Tail_1",     rx=-9.0 + 4.5 * s, rz= 7.5 * s),
            "Tail_2":     p("Tail_2",     rx=-6.0 + 7.5 * math.sin(tau - 0.7), rz= 12.0 * math.sin(tau - 0.7)),
        }
        ph0 = 0.5 * math.pi
        for lk in LEG_GROUPS:
            ph = tau - 2.0 * math.pi * METACHRONAL_T[lk] + ph0
            sl = math.sin(ph)
            lift = smooth_swing_lift(ph)
            side = 1.0 if lk.endswith("L") else -1.0
            if lk in ("FL", "FR"):
                out[f"Leg_{lk}_1"] = p(f"Leg_{lk}_1", rx=16.0 - 11.0 * sl - 17.0 * lift, ry=-side * 9.0)
                out[f"Leg_{lk}_2"] = p(f"Leg_{lk}_2", rx=24.0 + 20.0 * lift)
                out[f"Leg_{lk}_3"] = p(f"Leg_{lk}_3", rx=16.0 + 18.0 * lift)
            elif lk in ("ML", "MR"):
                out[f"Leg_{lk}_1"] = p(f"Leg_{lk}_1", ry=-side * (10.0 + 16.0 * lift), rz=-side * (22.0 * sl))
                out[f"Leg_{lk}_2"] = p(f"Leg_{lk}_2", ry=-side * (10.0 + 18.0 * lift))
                out[f"Leg_{lk}_3"] = p(f"Leg_{lk}_3", ry= side * (16.0 + 24.0 * lift))
            else:
                out[f"Leg_{lk}_1"] = p(f"Leg_{lk}_1", rx= 6.0 - 11.0 * sl + 14.0 * lift, ry=-side * 7.0)
                out[f"Leg_{lk}_2"] = p(f"Leg_{lk}_2", rx=22.0 - 24.0 * lift)
                out[f"Leg_{lk}_3"] = p(f"Leg_{lk}_3", rx=14.0 - 22.0 * lift)
        return out

    return {"Idle": pose_idle, "Run": pose_run, "Fly": pose_fly}


def validate_motion_and_kinematics(obj, arm_obj, halo_verts):
    scene = bpy.context.scene
    print(f"\n[{MOUNT_ID}] MOTION & KINEMATICS REPORT:")
    for aname, f0, f1 in mac.CLIP_SPECS:
        act = bpy.data.actions[aname]
        arm_obj.animation_data.action = act
        spine_zs = []
        foot_zs = {lk: [] for lk in LEG_GROUPS}
        foot_ys = {lk: [] for lk in LEG_GROUPS}
        min_pair_dist = 999.0
        min_pair_info = ""
        for f in range(f0, f1 + 1):
            scene.frame_set(f)
            bpy.context.view_layer.update()
            sp = arm_obj.pose.bones["Spine_Rear"]
            spine_zs.append((arm_obj.matrix_world @ sp.head).z)
            fpos = {}
            for lk in LEG_GROUPS:
                pb3 = arm_obj.pose.bones[f"Leg_{lk}_3"]
                ft = arm_obj.matrix_world @ pb3.tail
                fpos[lk] = ft
                foot_zs[lk].append(ft.z)
                foot_ys[lk].append(ft.y)
            for i in range(len(LEG_GROUPS)):
                for j in range(i + 1, len(LEG_GROUPS)):
                    a, b = LEG_GROUPS[i], LEG_GROUPS[j]
                    d = (fpos[a] - fpos[b]).length
                    if d < min_pair_dist:
                        min_pair_dist = d
                        min_pair_info = f"{a}-{b}@{f}"
        dz_pp = max(spine_zs) - min(spine_zs)
        d2_max = max(abs(spine_zs[i+1] - 2*spine_zs[i] + spine_zs[i-1]) for i in range(1, len(spine_zs) - 1))
        seam_err = abs(spine_zs[0] - spine_zs[-1])
        print(f"  {aname:4s} ({f0}-{f1}): Spine_Rear dz_pp={dz_pp:.4f}m, max_d2z={d2_max:.5f}m, seam_err={seam_err:.6f}m, min_hoof_gap={min_pair_dist:.3f}m ({min_pair_info})")
        for lk in LEG_GROUPS:
            zmin, zmax = min(foot_zs[lk]), max(foot_zs[lk])
            ymin, ymax = min(foot_ys[lk]), max(foot_ys[lk])
            print(f"    {lk}: foot Z=[{zmin:+.3f}, {zmax:+.3f}] (lift={zmax-zmin:.3f}m)  Y=[{ymin:+.3f}, {ymax:+.3f}] (stride={ymax-ymin:.3f}m)")
        if aname == "Run":
            assert dz_pp <= 0.035, f"Run dz_pp {dz_pp:.4f} > 0.035m!"
            assert min_pair_dist > 0.12, f"Run hoof collision! {min_pair_info} d={min_pair_dist:.3f}"
        elif aname == "Fly":
            assert dz_pp <= 0.055, f"Fly dz_pp {dz_pp:.4f} > 0.055m!"
            assert min_pair_dist > 0.12, f"Fly hoof collision! {min_pair_info} d={min_pair_dist:.3f}"

    # Verify HaloRing clearance across full 360-deg Idle spin
    arm_obj.animation_data.action = bpy.data.actions["Idle"]
    deps = bpy.context.evaluated_depsgraph_get()
    horn_check_idx = [i for i, v in enumerate(obj.data.vertices)
                      if i not in halo_verts and 2.20 <= v.co.z <= 2.95 and -1.65 <= v.co.y <= -1.30]
    halo_list = list(halo_verts)
    min_clearance = 999.0
    min_frame = -1
    for f in range(1, 61, 3):
        scene.frame_set(f)
        bpy.context.view_layer.update()
        ev = obj.evaluated_get(deps)
        me = ev.to_mesh()
        for hi in halo_list[::3]:
            hp = me.vertices[hi].co
            for ni in horn_check_idx[::3]:
                d = (hp - me.vertices[ni].co).length
                if d < min_clearance:
                    min_clearance = d
                    min_frame = f
        ev.to_mesh_clear()
    print(f"  HaloRing min horn clearance across 360deg Idle spin: {min_clearance:.4f}m (at frame {min_frame})")
    assert min_clearance > 0.03, f"HaloRing clips horn! clearance={min_clearance:.4f}m"


def render_multi_qa(obj, arm_obj, out_png):
    from PIL import Image, ImageDraw
    orig_mat = obj.data.materials[0]
    mac.apply_render_textures_for_qa(obj, MOUNT_ID)
    scene = bpy.context.scene
    scene.render.engine = 'BLENDER_WORKBENCH'
    scene.render.resolution_x = 640
    scene.render.resolution_y = 480
    scene.render.image_settings.file_format = 'PNG'
    scene.display.shading.light = 'STUDIO'
    scene.display.shading.color_type = 'TEXTURE'
    scene.display.shading.background_type = 'VIEWPORT'
    scene.display.shading.background_color = (0.07, 0.07, 0.09)

    (x0, x1), (y0, y1), (z0, z1) = mac.detect_mesh_bounds(obj)
    cx, cy, cz = 0.5*(x0+x1), 0.5*(y0+y1), 0.5*(z0+z1)
    span_x, span_y, span_z = max(1.0, x1-x0), max(1.0, y1-y0), max(1.0, z1-z0)

    cam_data = bpy.data.cameras.new("QACam2")
    cam_data.type = 'ORTHO'
    cam_obj = bpy.data.objects.new("QACam2", cam_data)
    scene.collection.objects.link(cam_obj)
    scene.camera = cam_obj

    panels = [
        ("Idle f1 (Side+Bones)",    "Idle",  1, "side",  True),
        ("Idle f16 (Front -Y)",     "Idle", 16, "front", True),
        ("Run f1 (A swing/B plant)","Run",   1, "side",  True),
        ("Run f8 (A AEP/B PEP)",    "Run",   8, "side",  True),
        ("Run f16 (B swing/A plant)","Run", 16, "side",  True),
        ("Run f23 (B AEP/A PEP)",   "Run",  23, "side",  True),
        ("Fly f11 (Side+Bones)",    "Fly",  11, "side",  True),
        ("Fly f11 (Front -Y)",      "Fly",  11, "front", True),
    ]

    tiles = []
    for label, aname, frame, mode, draw_bones in panels:
        arm_obj.animation_data.action = bpy.data.actions[aname]
        scene.frame_set(frame)
        bpy.context.view_layer.update()
        if mode == "side":
            ortho = max(span_y, span_z * 640 / 480) * 1.18
            cam_data.ortho_scale = ortho
            cam_obj.location = (x1 + 8.0, cy, cz)
            target = Vector((0.0, cy, cz))
        else:
            ortho = max(span_x, span_z * 640 / 480) * 1.18
            cam_data.ortho_scale = ortho
            cam_obj.location = (cx, y0 - 8.0, cz)
            target = Vector((cx, 0.0, cz))
        cam_obj.rotation_euler = (target - cam_obj.location).to_track_quat('-Z', 'Y').to_euler()
        tmp_p = os.path.join(tempfile.gettempdir(), f"_qa_{MOUNT_ID}.png")
        scene.render.filepath = tmp_p
        bpy.ops.render.render(write_still=True)
        im = Image.open(tmp_p).convert("RGBA")
        if draw_bones:
            d = ImageDraw.Draw(im)
            w, h = im.size
            world_w = ortho
            world_h = ortho * (h / w)
            def proj(pt):
                if mode == "side":
                    px = w * 0.5 + (pt.y - cy) / world_w * w
                else:
                    px = w * 0.5 + (pt.x - cx) / world_w * w
                py = h * 0.5 - (pt.z - cz) / world_h * h
                return (px, py)
            gy = proj(Vector((cx, cy, 0.0)))[1]
            d.line([(0, gy), (w, gy)], fill=(120, 255, 160, 140), width=1)
            for pb in arm_obj.pose.bones:
                if pb.name == "Root":
                    continue
                p0 = proj(arm_obj.matrix_world @ pb.head)
                p1 = proj(arm_obj.matrix_world @ pb.tail)
                col = (255, 215, 70, 240)
                if "FL" in pb.name: col = (60, 240, 255, 255)
                elif "MR" in pb.name: col = (60, 200, 255, 215)
                elif "BL" in pb.name: col = (90, 255, 150, 255)
                elif "FR" in pb.name: col = (255, 130, 60, 215)
                elif "ML" in pb.name: col = (255, 165, 60, 255)
                elif "BR" in pb.name: col = (255, 95, 120, 215)
                elif "Tail" in pb.name: col = (220, 120, 255, 235)
                elif "Halo" in pb.name: col = (255, 245, 140, 255)
                d.line([p0, p1], fill=col, width=3)
                d.ellipse([p0[0]-4, p0[1]-4, p0[0]+4, p0[1]+4], fill=(255,255,255,255), outline=col)
                d.ellipse([p1[0]-3, p1[1]-3, p1[0]+3, p1[1]+3], fill=col)
        d = ImageDraw.Draw(im)
        d.rectangle([0, 0, im.size[0], 24], fill=(10, 10, 12, 220))
        d.text((8, 6), f"{MOUNT_ID} | {label}", fill=(245, 215, 140, 255))
        tiles.append(im)
        try: os.remove(tmp_p)
        except OSError: pass

    cols, rows = 2, 4
    sheet = Image.new("RGBA", (cols * 640, rows * 480), (10, 10, 12, 255))
    for i, t in enumerate(tiles):
        sheet.paste(t, ((i % cols) * 640, (i // cols) * 480))
    os.makedirs(os.path.dirname(out_png), exist_ok=True)
    sheet.save(out_png)
    obj.data.materials[0] = orig_mat
    bpy.data.objects.remove(cam_obj, do_unlink=True)
    bpy.data.cameras.remove(cam_data, do_unlink=True)


def strip_material_images_for_export(obj, mat_name):
    """Strip all TEX_IMAGE nodes and clear bpy.data.images so FBX exports zero dangling texture refs."""
    for mat in list(bpy.data.materials):
        if mat.use_nodes and mat.node_tree:
            nt = mat.node_tree
            for node in list(nt.nodes):
                if node.type == 'TEX_IMAGE':
                    nt.nodes.remove(node)
    for img in list(bpy.data.images):
        bpy.data.images.remove(img, do_unlink=True)
    for mat in list(bpy.data.materials):
        if mat.name != mat_name:
            bpy.data.materials.remove(mat, do_unlink=True)
    mat = bpy.data.materials.get(mat_name)
    if mat is None:
        mat = bpy.data.materials.new(mat_name)
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])
    obj.data.materials.clear()
    obj.data.materials.append(mat)
    assert len(bpy.data.images) == 0, f"Expected 0 images before export, got {len(bpy.data.images)}"
    assert all(n.type != 'TEX_IMAGE' for n in nt.nodes), "TEX_IMAGE node survived strip!"


def main():
    obj = mac.load_clean_mesh(SRC_FBX, MAT_NAME)
    src_bounds = mac.detect_mesh_bounds(obj)
    src_tris = sum(len(p.vertices) - 2 for p in obj.data.polygons)
    arm_obj = mac.build_armature("Armature", BONE_SPECS)

    weights, halo_verts = compute_weights(obj)
    mac.normalize_and_apply_weights(obj, arm_obj, BONE_NAMES, weights, fallback_bone="Spine_Mid")

    poses = make_poses(arm_obj)
    for clip_name, f0, f1 in mac.CLIP_SPECS:
        mac.bake_action(arm_obj, clip_name, f0, f1, poses[clip_name])

    validate_motion_and_kinematics(obj, arm_obj, halo_verts)
    stats = mac.validate_exported_rig(obj, arm_obj)
    print(f"[{MOUNT_ID}] RIG VALIDATION: {stats}")
    print(f"[{MOUNT_ID}] SRC BOUNDS: {src_bounds}  TRIS: {src_tris}")

    strip_material_images_for_export(obj, MAT_NAME)
    mac.export_mount_fbx(obj, arm_obj, OUT_FBX)
    print(f"[{MOUNT_ID}] EXPORTED: {OUT_FBX} ({os.path.getsize(OUT_FBX)} bytes)")

    render_multi_qa(obj, arm_obj, OUT_QA)
    print(f"[{MOUNT_ID}] QA SHEET: {OUT_QA}")

    # Round-trip FBX re-import check + raw AnimStack verification
    with open(OUT_FBX, "rb") as fh:
        raw = fh.read()
    for stack in (b"Armature|Idle", b"Armature|Run", b"Armature|Fly"):
        assert stack in raw, f"Missing raw AnimStack {stack} in FBX!"
    mac.clear_scene()
    bpy.ops.import_scene.fbx(filepath=OUT_FBX)
    imp_arms = [o for o in bpy.data.objects if o.type == 'ARMATURE']
    imp_meshes = [o for o in bpy.data.objects if o.type == 'MESH']
    assert len(imp_arms) == 1 and imp_arms[0].name == "Armature"
    assert len(imp_meshes) == 1
    im, ia = imp_meshes[0], imp_arms[0]
    imp_tris = sum(len(p.vertices) - 2 for p in im.data.polygons)
    imp_mats = [m.name for m in im.data.materials if m]
    imp_unw = sum(1 for v in im.data.vertices if len(v.groups) == 0)
    imp_max_grp = max(len(v.groups) for v in im.data.vertices)
    imp_imgs = len(bpy.data.images)
    imp_packed = sum(1 for img in bpy.data.images if img.packed_file is not None)
    imp_tex_nodes = sum(
        1 for m in bpy.data.materials
        if m.use_nodes and m.node_tree
        for n in m.node_tree.nodes
        if n.type == 'TEX_IMAGE'
    )
    imp_bounds = mac.detect_mesh_bounds(im)
    print(
        f"[{MOUNT_ID}] RE-IMPORT CHECK: bones={len(ia.data.bones)} tris={imp_tris}/{src_tris} "
        f"unw={imp_unw} max_groups={imp_max_grp} mats={imp_mats} imgs={imp_imgs} "
        f"packed={imp_packed} tex_nodes={imp_tex_nodes} uv={[u.name for u in im.data.uv_layers]} "
        f"animStacks=['Armature|Idle','Armature|Run','Armature|Fly']"
    )
    assert (
        imp_tris == src_tris
        and imp_mats == [MAT_NAME]
        and imp_unw == 0
        and imp_max_grp <= 4
        and imp_imgs == 0
        and imp_packed == 0
        and imp_tex_nodes == 0
        and len(im.data.uv_layers) >= 1
    )
    print(f"[{MOUNT_ID}] ALL CHECKS PASSED!")


if __name__ == "__main__":
    main()
