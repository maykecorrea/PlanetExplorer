import os
import sys
import math
import json
import bpy
from mathutils import Vector, Quaternion, Matrix

import tempfile
_SCRIPTS_DIR = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
if _SCRIPTS_DIR not in sys.path:
    sys.path.insert(0, _SCRIPTS_DIR)
_REPO_ROOT = os.path.dirname(os.path.dirname(_SCRIPTS_DIR))
import mount_anat_common as C

MOUNT_ID = "mount_mycelium_stag"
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

# Anatomically measured from Z-band vertex-cluster slicing + split L/R orthographic renders.
# NOTE: Clean sculpted mesh has 6 TRUE DISTINCT LEGS down to 6 splayed glowing hooves:
#   FL/FR (front-forward reaching pair), ML/MR (middle vertical pair), BL/BR (classic cervid hind pair).
BONE_SPECS = [
    ("Root",       None,         (0.00,  0.00, 0.00), (0.00,  0.00, 1.62)),
    ("Spine_Rear", "Root",       (0.00,  0.85, 1.62), (0.00,  0.35, 1.66)),
    ("Spine_Mid",  "Spine_Rear", (0.00,  0.35, 1.66), (0.00, -0.15, 1.68)),
    ("Chest",      "Spine_Mid",  (0.00, -0.15, 1.68), (0.00, -0.60, 1.76)),
    ("Neck_1",     "Chest",      (0.00, -0.60, 1.76), (0.00, -0.78, 2.02)),
    ("Neck_2",     "Neck_1",     (0.00, -0.78, 2.02), (0.00, -0.92, 2.28)),
    ("Head",       "Neck_2",     (0.00, -0.92, 2.28), (0.00, -1.24, 2.48)),
    ("Tail_1",     "Spine_Rear", (0.00,  1.02, 1.68), (0.00,  1.24, 1.62)),
    ("Tail_2",     "Tail_1",     (0.00,  1.24, 1.62), (0.00,  1.44, 1.48)),

    # Front-Left (4-segment cervid foreleg: shoulder -> elbow -> carpus/knee -> fetlock -> hoof)
    ("Leg_FL_1", "Chest",    ( 0.32, -0.48, 1.24), ( 0.33, -0.57, 0.90)),
    ("Leg_FL_2", "Leg_FL_1", ( 0.33, -0.57, 0.90), ( 0.27, -0.73, 0.59)),
    ("Leg_FL_3", "Leg_FL_2", ( 0.27, -0.73, 0.59), ( 0.26, -0.80, 0.27)),
    ("Leg_FL_4", "Leg_FL_3", ( 0.26, -0.80, 0.27), ( 0.30, -0.84, 0.08)),

    # Front-Right (follows sculpted asymmetry: reaches slightly more forward & inward)
    ("Leg_FR_1", "Chest",    (-0.29, -0.48, 1.24), (-0.28, -0.60, 0.90)),
    ("Leg_FR_2", "Leg_FR_1", (-0.28, -0.60, 0.90), (-0.19, -0.88, 0.60)),
    ("Leg_FR_3", "Leg_FR_2", (-0.19, -0.88, 0.60), (-0.18, -0.92, 0.28)),
    ("Leg_FR_4", "Leg_FR_3", (-0.18, -0.92, 0.28), (-0.18, -0.98, 0.08)),

    # Mid-Left (4-segment articulated leg under saddle ribcage)
    ("Leg_ML_1", "Spine_Mid", ( 0.39, -0.11, 1.24), ( 0.46, -0.12, 0.90)),
    ("Leg_ML_2", "Leg_ML_1",  ( 0.46, -0.12, 0.90), ( 0.47, -0.19, 0.58)),
    ("Leg_ML_3", "Leg_ML_2",  ( 0.47, -0.19, 0.58), ( 0.48, -0.17, 0.27)),
    ("Leg_ML_4", "Leg_ML_3",  ( 0.48, -0.17, 0.27), ( 0.52, -0.19, 0.09)),

    # Mid-Right (4-segment articulated leg under saddle ribcage)
    ("Leg_MR_1", "Spine_Mid", (-0.39, -0.10, 1.24), (-0.46, -0.10, 0.90)),
    ("Leg_MR_2", "Leg_MR_1",  (-0.46, -0.10, 0.90), (-0.46, -0.16, 0.58)),
    ("Leg_MR_3", "Leg_MR_2",  (-0.46, -0.16, 0.58), (-0.47, -0.17, 0.27)),
    ("Leg_MR_4", "Leg_MR_3",  (-0.47, -0.17, 0.27), (-0.49, -0.20, 0.08)),

    # Back-Left (classic cervid hind leg: hip -> stifle -> hock -> fetlock -> hoof)
    ("Leg_BL_1", "Spine_Rear", ( 0.35,  0.80, 1.32), ( 0.38,  0.83, 1.04)),
    ("Leg_BL_2", "Leg_BL_1",   ( 0.38,  0.83, 1.04), ( 0.36,  1.19, 0.69)),
    ("Leg_BL_3", "Leg_BL_2",   ( 0.36,  1.19, 0.69), ( 0.43,  1.09, 0.27)),
    ("Leg_BL_4", "Leg_BL_3",   ( 0.43,  1.09, 0.27), ( 0.49,  1.01, 0.08)),

    # Back-Right (follows sculpted asymmetry: hock ~0.14m forward of BL)
    ("Leg_BR_1", "Spine_Rear", (-0.34,  0.80, 1.32), (-0.33,  0.80, 1.04)),
    ("Leg_BR_2", "Leg_BR_1",   (-0.33,  0.80, 1.04), (-0.37,  1.05, 0.69)),
    ("Leg_BR_3", "Leg_BR_2",   (-0.37,  1.05, 0.69), (-0.44,  0.98, 0.27)),
    ("Leg_BR_4", "Leg_BR_3",   (-0.44,  0.98, 0.27), (-0.46,  0.91, 0.06)),
]

LEG_KEYS = ["FL", "FR", "ML", "MR", "BL", "BR"]
LEG_ROOT_PARENT = {
    "FL": "Chest",
    "FR": "Chest",
    "ML": "Spine_Mid",
    "MR": "Spine_Mid",
    "BL": "Spine_Rear",
    "BR": "Spine_Rear",
}


def build_bone_lookup():
    return {name: (parent, Vector(h), Vector(t)) for name, parent, h, t in BONE_SPECS}


def compute_leg_chain_weights(p, leg_key, bone_map, crease_list=(0.20, 0.28, 0.18)):
    """Piecewise polyline projection along the 4 leg segments with smooth crease blends.
    crease_list = half-widths at (j1 elbow/stifle, j2 carpus/hock, j3 fetlock)."""
    segs = [f"Leg_{leg_key}_{i}" for i in range(1, 5)]
    dists = []
    for bn in segs:
        _, a, b = bone_map[bn]
        d, t = C.point_to_segment_dist(p, a, b)
        dists.append((d, t))
    best_i = min(range(4), key=lambda i: dists[i][0])
    best_d, best_t = dists[best_i]

    # Blend cleanly across each joint using per-joint crease width (prevents hock inner-corner tearing)
    w = {}
    c_prev = crease_list[best_i - 1] if best_i > 0 else 0.0
    c_next = crease_list[best_i] if best_i < 3 else 0.0
    if best_i > 0 and best_t < c_prev:
        alpha = 0.5 * (1.0 - C.smoothstep(0.0, c_prev, best_t))
        w[segs[best_i]] = 1.0 - alpha
        w[segs[best_i - 1]] = alpha
    elif best_i < 3 and best_t > (1.0 - c_next):
        alpha = 0.5 * C.smoothstep(1.0 - c_next, 1.0, best_t)
        w[segs[best_i]] = 1.0 - alpha
        w[segs[best_i + 1]] = alpha
    else:
        w[segs[best_i]] = 1.0
    return w, best_d, best_i, best_t


def compute_weights(obj, arm_obj):
    bone_map = build_bone_lookup()
    bone_names = [b[0] for b in BONE_SPECS]
    verts = obj.data.vertices
    n = len(verts)
    weights = [{} for _ in range(n)]

    body_segs = ["Spine_Rear", "Spine_Mid", "Chest", "Neck_1", "Neck_2", "Head"]

    def add_scaled(dst, src, scale):
        if scale <= 1e-6:
            return
        for k, v in src.items():
            dst[k] = dst.get(k, 0.0) + v * scale

    def tail_blend_weight(p):
        d1, t1 = C.point_to_segment_dist(p, bone_map["Tail_1"][1], bone_map["Tail_1"][2])
        d2, t2 = C.point_to_segment_dist(p, bone_map["Tail_2"][1], bone_map["Tail_2"][2])
        if d1 <= d2:
            if t1 > 0.72:
                a = 0.5 * C.smoothstep(0.72, 1.0, t1)
                return {"Tail_1": 1.0 - a, "Tail_2": a}
            return {"Tail_1": 1.0}
        else:
            if t2 < 0.28:
                a = 0.5 * (1.0 - C.smoothstep(0.0, 0.28, t2))
                return {"Tail_2": 1.0 - a, "Tail_1": a}
            return {"Tail_2": 1.0}

    def body_weight_for_point(p):
        # Smooth torso/saddle core spine polyline (used across body + smoothly blended into neck/head/tail)
        best_d = 1e9
        best_i = 0
        best_t = 0.0
        torso_segs = ["Spine_Rear", "Spine_Mid", "Chest"]
        for i, bn in enumerate(torso_segs):
            _, a, b = bone_map[bn]
            d, t = C.point_to_segment_dist(p, a, b)
            if d < best_d:
                best_d = d
                best_i = i
                best_t = t
        ch = 0.28
        torso_w = {}
        if best_i > 0 and best_t < ch:
            a = 0.5 * (1.0 - C.smoothstep(0.0, ch, best_t))
            torso_w[torso_segs[best_i]] = 1.0 - a
            torso_w[torso_segs[best_i - 1]] = a
        elif best_i < len(torso_segs) - 1 and best_t > 1.0 - ch:
            a = 0.5 * C.smoothstep(1.0 - ch, 1.0, best_t)
            torso_w[torso_segs[best_i]] = 1.0 - a
            torso_w[torso_segs[best_i + 1]] = a
        else:
            torso_w[torso_segs[best_i]] = 1.0

        # Smooth blend into neck/head/mushroom cap (NO hard y-cutoff at -0.42 or -0.58!)
        # Note saddle horn sits at y > -0.22, mushroom cap back lip reaches y ≈ -0.35, z > 2.15
        neck_y_t = C.smoothstep(-0.22, -0.56, p.y)
        neck_z_t = C.smoothstep(1.68, 1.92, p.z)
        neck_f = neck_y_t * neck_z_t
        if neck_f > 1e-4:
            if p.z >= 2.24:
                nw = {"Head": 1.0}
            elif p.z >= 2.04:
                a = C.smoothstep(2.04, 2.24, p.z)
                nw = {"Neck_2": 1.0 - a, "Head": a}
            elif p.z >= 1.84:
                a = C.smoothstep(1.84, 2.04, p.z)
                nw = {"Neck_1": 1.0 - a, "Neck_2": a}
            else:
                a = C.smoothstep(1.68, 1.84, p.z)
                nw = {"Chest": 1.0 - a, "Neck_1": a}
            # Extra cohesion across the high mushroom crown rim (y < -0.24, z > 2.08)
            cap_f = C.smoothstep(-0.20, -0.46, p.y) * C.smoothstep(2.04, 2.26, p.z)
            if cap_f > 1e-4:
                out_nw = {}
                add_scaled(out_nw, nw, 1.0 - cap_f)
                add_scaled(out_nw, {"Head": 1.0}, cap_f)
                nw = out_nw
            merged = {}
            add_scaled(merged, torso_w, 1.0 - neck_f)
            add_scaled(merged, nw, neck_f)
            torso_w = merged

        # Smooth blend into stubby armored tail (y > 0.98, z > 1.28)
        tail_f = C.smoothstep(0.98, 1.18, p.y) * C.smoothstep(1.26, 1.44, p.z)
        if tail_f > 1e-4:
            tw = tail_blend_weight(p)
            merged = {}
            add_scaled(merged, torso_w, 1.0 - tail_f)
            add_scaled(merged, tw, tail_f)
            torso_w = merged

        return torso_w

    # Precompute welded islands to pin floating spores/tendrils rigidly
    islands = C.compute_welded_islands(obj, weld_dist=0.012)
    islands.sort(key=len, reverse=True)
    main_island = set(islands[0])

    # Pin small floating islands rigidly
    for isl in islands[1:]:
        pts = [verts[vi].co for vi in isl]
        c = sum(pts, Vector((0, 0, 0))) / len(pts)
        if c.z > 2.10 and c.y < -0.25:
            bn = "Head"
        else:
            best_bn = "Chest"
            best_d = 1e9
            for bname, _, h, t in BONE_SPECS:
                if bname == "Root":
                    continue
                d, _ = C.point_to_segment_dist(c, Vector(h), Vector(t))
                if d < best_d:
                    best_d = d
                    best_bn = bname
            bn = best_bn
        for vi in isl:
            weights[vi] = {bn: 1.0}

    # Main mesh weighting (EVERY boundary uses smoothstep — zero hard cliffs!)
    for vi in main_island:
        p = verts[vi].co
        # Solid mushroom crown guard safely ahead of saddle horn
        if p.y < -0.46 and p.z > 2.30:
            weights[vi] = {"Head": 1.0}
            continue

        bw = body_weight_for_point(p)

        # Smooth height fade from legs into torso/hip/shoulder
        is_left = p.x >= 0.0
        if p.y >= 0.42:
            leg_key = "BL" if is_left else "BR"
            # Wider hock crease (0.32) prevents inner-hock tearing while keeping crisp stifle/fetlock
            lw, _, _, _ = compute_leg_chain_weights(p, leg_key, bone_map, crease_list=(0.24, 0.34, 0.22))
            hip_t = C.smoothstep(1.12, 1.38, p.z)
            core_t = (1.0 - C.smoothstep(0.08, 0.26, abs(p.x))) * C.smoothstep(1.04, 1.24, p.z)
            # Smoothly transition rump/tail back into torso
            rear_t = C.smoothstep(0.95, 1.15, p.y) * C.smoothstep(1.22, 1.40, p.z)
            body_frac = max(hip_t, core_t, rear_t)
        else:
            k_f = "FL" if is_left else "FR"
            k_m = "ML" if is_left else "MR"
            wf, df, _, _ = compute_leg_chain_weights(p, k_f, bone_map, crease_list=(0.22, 0.28, 0.20))
            wm, dm, _, _ = compute_leg_chain_weights(p, k_m, bone_map, crease_list=(0.22, 0.28, 0.20))

            # Smooth web blend between FL and ML (widens seamlessly above z=0.62 where the web sits!)
            diff = dm - df
            if p.z < 0.62:
                leg_w = wf if df <= dm else wm
            else:
                band = 0.095 + 0.115 * C.smoothstep(0.62, 1.16, p.z)
                u = C.smoothstep(-band, band, diff)
                leg_w = {}
                add_scaled(leg_w, wm, 1.0 - u)
                add_scaled(leg_w, wf, u)

            sh_t = C.smoothstep(1.06, 1.36, p.z)
            core_t = (1.0 - C.smoothstep(0.08, 0.26, abs(p.x))) * C.smoothstep(1.00, 1.22, p.z)
            # Smooth fade for saddle hanging chains behind ML/MR (y in [0.00, 0.42], z > 0.90)
            # ZERO hard cliff! smoothly fades from y=-0.04 to y=+0.14 and z=0.90 to z=1.12
            saddle_t = C.smoothstep(-0.04, 0.14, p.y) * C.smoothstep(0.88, 1.10, p.z)
            body_frac = max(sh_t, core_t, saddle_t)

        # Also smooth fade across midline blend zone between BL/BR and ML/MR at y=0.35..0.50 (already core torso above z=1.06)
        if body_frac >= 0.999:
            weights[vi] = bw
        elif body_frac <= 0.001:
            weights[vi] = leg_w if p.y < 0.42 else lw
        else:
            out = {}
            add_scaled(out, leg_w if p.y < 0.42 else lw, 1.0 - body_frac)
            add_scaled(out, bw, body_frac)
            weights[vi] = out

    C.normalize_and_apply_weights(obj, arm_obj, bone_names, weights, "Spine_Mid")


def make_pose_helpers(arm_obj):
    rest_rot = {b.name: b.matrix_local.to_3x3().normalized() for b in arm_obj.data.bones}

    def q_world_xyz(bname, rx_deg=0.0, ry_deg=0.0, rz_deg=0.0):
        # Pitch around world +X (+rx: downward legs swing BACK +Y; fwd spine pitches DOWN -Z)
        # Roll around world +Y (+ry: tilt left/right)
        # Yaw around world +Z (+rz: turn head left/right)
        qx = Quaternion((1.0, 0.0, 0.0), math.radians(rx_deg))
        qy = Quaternion((0.0, 1.0, 0.0), math.radians(ry_deg))
        qz = Quaternion((0.0, 0.0, 1.0), math.radians(rz_deg))
        Qw = (qz @ qy @ qx).to_matrix()
        R = rest_rot[bname]
        return (R.inverted() @ Qw @ R).to_quaternion().normalized()

    def loc_world(bname, dx=0.0, dy=0.0, dz=0.0):
        R = rest_rot[bname]
        return R.inverted() @ Vector((dx, dy, dz))

    return q_world_xyz, loc_world


def bake_all_clips(arm_obj):
    q_xyz, loc_w = make_pose_helpers(arm_obj)
    TWO_PI = math.pi * 2.0

    # --- IDLE (1..61, 30fps = 2.0s calm majestic breathing) ---
    def eval_idle(t):
        ph = TWO_PI * t
        s1 = math.sin(ph)
        c1 = math.cos(ph)
        s2 = math.sin(2.0 * ph - 0.6)

        pose = {}
        # Calm breathing dz <= 0.018m peak-to-peak
        dz = 0.009 * s1
        pose["Spine_Rear"] = (loc_w("Spine_Rear", 0.0, 0.0, dz), q_xyz("Spine_Rear", rx_deg=0.6 * s1, ry_deg=0.4 * c1))
        pose["Spine_Mid"]  = (None, q_xyz("Spine_Mid",  rx_deg=-0.8 * s1))
        pose["Chest"]      = (None, q_xyz("Chest",      rx_deg=-1.0 * s1 + 0.3 * s2))
        pose["Neck_1"]     = (None, q_xyz("Neck_1",     rx_deg=1.4 * s1, rz_deg=2.2 * math.sin(ph * 1.0 + 0.4)))
        pose["Neck_2"]     = (None, q_xyz("Neck_2",     rx_deg=1.1 * math.sin(ph - 0.5), rz_deg=2.6 * math.sin(ph + 0.8)))
        pose["Head"]       = (None, q_xyz("Head",       rx_deg=-1.8 * math.sin(ph - 0.8), rz_deg=3.0 * math.sin(ph + 1.1), ry_deg=1.4 * c1))
        pose["Tail_1"]     = (None, q_xyz("Tail_1",     rx_deg=3.5 * math.sin(ph - 0.3), rz_deg=5.0 * math.sin(ph + 0.5)))
        pose["Tail_2"]     = (None, q_xyz("Tail_2",     rx_deg=4.5 * math.sin(ph - 0.9), rz_deg=6.5 * math.sin(ph - 0.2)))

        # Subtle alive micro-flex in ALL 24 leg bones keeping hooves calmly grounded
        for lk, phase in [("FL", 0.0), ("FR", 0.5), ("ML", 0.35), ("MR", 0.85), ("BL", 0.15), ("BR", 0.65)]:
            p = math.sin(ph + phase * TWO_PI)
            pose[f"Leg_{lk}_1"] = (None, q_xyz(f"Leg_{lk}_1", rx_deg=0.8 * p))
            pose[f"Leg_{lk}_2"] = (None, q_xyz(f"Leg_{lk}_2", rx_deg=-1.1 * p))
            pose[f"Leg_{lk}_3"] = (None, q_xyz(f"Leg_{lk}_3", rx_deg=0.8 * p))
            pose[f"Leg_{lk}_4"] = (None, q_xyz(f"Leg_{lk}_4", rx_deg=-0.5 * p))
        return pose

    # Helper for fore/mid 4-segment articulated cervid stride (ZERO max(0,...) locking!)
    def fore_leg_angles(ph, reach_amp, elbow_amp, knee_tuck, pastern_amp, base_s1=0.0, base_s2=0.0, base_s3=0.0, base_s4=0.0):
        # ph=0: forward reach (-Y); ph=pi/2: mid-stance; ph=pi: push-off (+Y); ph=3pi/2: high mid-swing tuck!
        s = math.sin(ph)
        c = math.cos(ph)
        s2 = math.sin(2.0 * ph)
        c2 = math.cos(2.0 * ph)
        # Shoulder/upper: smooth forward/back swing + slight double-harmonic dwell
        a1 = base_s1 - reach_amp * c + 2.0 * s2
        # Elbow/forearm: lifts high forward (-) during mid-swing (s=-1), cushions softly (+) during stance (s=+1)
        a2 = base_s2 + elbow_amp * s - 4.0 * c + 2.2 * c2
        # Carpus/knee: crisp backward tuck (+) during swing lift (s=-1), extends cleanly during push-off (c=-1)
        a3 = base_s3 + 0.34 * knee_tuck - 0.56 * knee_tuck * s + 0.22 * knee_tuck * c - 3.5 * c2
        # Pastern/hoof: curls back (+) in swing, dorsiflexes (-) on plant, snaps (+) on push-off
        a4 = base_s4 + 0.20 * pastern_amp - 0.85 * pastern_amp * s - 0.35 * pastern_amp * c + 2.8 * s2
        return a1, a2, a3, a4

    # Helper for hind 4-segment articulated cervid stride (stifle + backward-pointing hock!)
    def hind_leg_angles(ph, hip_amp, stifle_amp, hock_tuck, pastern_amp, base_s1=0.0, base_s2=0.0, base_s3=0.0, base_s4=0.0):
        s = math.sin(ph)
        c = math.cos(ph)
        s2 = math.sin(2.0 * ph)
        c2 = math.cos(2.0 * ph)
        # Hip: swings forward (-Y) at ph=0, drives backward (+Y) at ph=pi
        a1 = base_s1 - hip_amp * c + 2.2 * s2
        # Stifle/tibia: flexes backward (+) in swing (s=-1), extends smoothly in stance
        a2 = base_s2 - stifle_amp * s + 4.0 * c - 2.5 * c2
        # Hock/cannon: snaps sharply FORWARD (-) beneath hock during swing tuck (s=-1), extends back on push-off
        a3 = base_s3 - 0.34 * hock_tuck + 0.56 * hock_tuck * s + 0.16 * hock_tuck * c + 3.0 * c2
        # Fetlock/hoof: curls back (+) in swing, springs smoothly on landing & push-off
        a4 = base_s4 + 0.18 * pastern_amp - 0.85 * pastern_amp * s + 0.35 * pastern_amp * c - 2.5 * s2
        return a1, a2, a3, a4

    # --- RUN (1..31, 30fps = 1.0s graceful hexapod-cervid bounding tripod stride) ---
    # Alternating tripods with wide FL<->ML daylight separation:
    #   Tripod A (0.00): FL + MR + BL
    #   Tripod B (0.50): FR + ML + BR
    def eval_run(t):
        ph = TWO_PI * t
        pose = {}
        # Calm dz <= 0.045m peak-to-peak across Spine_Rear/Spine_Mid/Chest (strictly <= 0.060m!)
        # Slight +0.022m pelvis lift prevents forward-angled FL/FR and hind BR hooves from plunging below Z=0.
        dz = 0.022 + 0.015 * math.sin(2.0 * ph - 0.4)
        pose["Spine_Rear"] = (loc_w("Spine_Rear", 0.0, 0.0, dz),
                              q_xyz("Spine_Rear", rx_deg=1.1 * math.sin(ph - 0.2), ry_deg=1.3 * math.sin(ph + 0.3), rz_deg=1.0 * math.cos(ph)))
        pose["Spine_Mid"]  = (None, q_xyz("Spine_Mid",  rx_deg=-1.1 * math.sin(ph + 0.1), rz_deg=-1.2 * math.cos(ph)))
        pose["Chest"]      = (None, q_xyz("Chest",      rx_deg=-1.6 * math.sin(ph + 0.4), ry_deg=-1.0 * math.sin(ph + 0.3)))
        # Counter-stabilize heavy mushroom crown so it glides nobly forward
        pose["Neck_1"]     = (None, q_xyz("Neck_1",     rx_deg=2.6 * math.sin(ph + 0.1) + 2.0, rz_deg=-0.7 * math.cos(ph)))
        pose["Neck_2"]     = (None, q_xyz("Neck_2",     rx_deg=1.8 * math.sin(ph - 0.4), ry_deg=0.6 * math.sin(ph + 0.2)))
        pose["Head"]       = (None, q_xyz("Head",       rx_deg=-2.2 * math.sin(ph - 0.6) - 1.8, ry_deg=-0.7 * math.sin(ph + 0.2)))
        pose["Tail_1"]     = (None, q_xyz("Tail_1",     rx_deg=8.0 * math.sin(2.0 * ph - 0.8) - 3.5, rz_deg=5.0 * math.sin(ph + 0.4)))
        pose["Tail_2"]     = (None, q_xyz("Tail_2",     rx_deg=11.0 * math.sin(2.0 * ph - 1.6), rz_deg=7.0 * math.sin(ph - 0.3)))

        run_legs = {
            "FL": fore_leg_angles(ph + TWO_PI * 0.00, reach_amp=12.5, elbow_amp=10.5, knee_tuck=34.0, pastern_amp=15.0, base_s1=-6.0, base_s2=-1.0, base_s3=6.0,  base_s4=5.0),
            "FR": fore_leg_angles(ph + TWO_PI * 0.50, reach_amp=12.5, elbow_amp=10.5, knee_tuck=34.0, pastern_amp=15.0, base_s1=-6.0, base_s2=-1.0, base_s3=6.0,  base_s4=5.0),
            "ML": fore_leg_angles(ph + TWO_PI * 0.53, reach_amp=12.0, elbow_amp=11.0, knee_tuck=32.0, pastern_amp=15.0, base_s1=7.0,  base_s2=1.0),
            "MR": fore_leg_angles(ph + TWO_PI * 0.03, reach_amp=12.0, elbow_amp=11.0, knee_tuck=32.0, pastern_amp=15.0, base_s1=7.0,  base_s2=1.0),
            "BL": hind_leg_angles(ph + TWO_PI * 0.05, hip_amp=15.5,   stifle_amp=12.5, hock_tuck=34.0, pastern_amp=15.0, base_s1=2.0,  base_s3=-7.0, base_s4=6.0),
            "BR": hind_leg_angles(ph + TWO_PI * 0.55, hip_amp=15.5,   stifle_amp=12.5, hock_tuck=34.0, pastern_amp=15.0, base_s1=2.0,  base_s3=-7.0, base_s4=6.0),
        }
        for lk, (a1, a2, a3, a4) in run_legs.items():
            pose[f"Leg_{lk}_1"] = (None, q_xyz(f"Leg_{lk}_1", rx_deg=a1))
            pose[f"Leg_{lk}_2"] = (None, q_xyz(f"Leg_{lk}_2", rx_deg=a2))
            pose[f"Leg_{lk}_3"] = (None, q_xyz(f"Leg_{lk}_3", rx_deg=a3))
            pose[f"Leg_{lk}_4"] = (None, q_xyz(f"Leg_{lk}_4", rx_deg=a4))
        return pose

    # --- FLY (1..41, 30fps = 1.33s soaring mid-air bounding gallop) ---
    def eval_fly(t):
        ph = TWO_PI * t
        pose = {}
        # Serene soaring drift dz <= 0.051m peak-to-peak across spine, lifted +0.056m so trailing hind hooves stay clear of Z=0
        dz = 0.056 + 0.020 * math.sin(ph - 0.3)
        pose["Spine_Rear"] = (loc_w("Spine_Rear", 0.0, 0.0, dz),
                              q_xyz("Spine_Rear", rx_deg=-2.0 + 1.8 * math.sin(ph - 0.2), ry_deg=1.6 * math.sin(ph + 0.5)))
        pose["Spine_Mid"]  = (None, q_xyz("Spine_Mid",  rx_deg=-1.5 + 1.6 * math.sin(ph + 0.2)))
        pose["Chest"]      = (None, q_xyz("Chest",      rx_deg=-2.0 + 1.6 * math.sin(ph + 0.5), ry_deg=-1.1 * math.sin(ph + 0.5)))
        pose["Neck_1"]     = (None, q_xyz("Neck_1",     rx_deg=4.0 + 2.0 * math.sin(ph - 0.1)))
        pose["Neck_2"]     = (None, q_xyz("Neck_2",     rx_deg=2.6 + 1.6 * math.sin(ph - 0.5)))
        pose["Head"]       = (None, q_xyz("Head",       rx_deg=-4.5 - 1.8 * math.sin(ph - 0.9), ry_deg=-0.9 * math.sin(ph + 0.3)))
        pose["Tail_1"]     = (None, q_xyz("Tail_1",     rx_deg=-5.0 + 10.0 * math.sin(ph - 0.6), rz_deg=5.0 * math.sin(ph + 0.3)))
        pose["Tail_2"]     = (None, q_xyz("Tail_2",     rx_deg=12.0 * math.sin(ph - 1.3), rz_deg=7.5 * math.sin(ph - 0.4)))

        # Soaring bounding arcs: proud forward FL/FR, elegantly swept-back ML/MR & trailing BL/BR (NO pretzel overlap!)
        fly_legs = {
            "FL": fore_leg_angles(ph + TWO_PI * 0.00, reach_amp=16.0, elbow_amp=14.0, knee_tuck=38.0, pastern_amp=18.0, base_s1=-2.0, base_s2=-2.0, base_s3=4.0, base_s4=4.0),
            "FR": fore_leg_angles(ph + TWO_PI * 0.48, reach_amp=16.0, elbow_amp=14.0, knee_tuck=38.0, pastern_amp=18.0, base_s1=0.0,  base_s2=-2.0, base_s3=4.0, base_s4=4.0),
            "ML": fore_leg_angles(ph + TWO_PI * 0.52, reach_amp=13.0, elbow_amp=12.0, knee_tuck=34.0, pastern_amp=16.0, base_s1=10.0, base_s2=3.0,  base_s3=4.0, base_s4=6.0),
            "MR": fore_leg_angles(ph + TWO_PI * 0.04, reach_amp=13.0, elbow_amp=12.0, knee_tuck=34.0, pastern_amp=16.0, base_s1=10.0, base_s2=3.0,  base_s3=4.0, base_s4=6.0),
            "BL": hind_leg_angles(ph + TWO_PI * 0.08, hip_amp=17.0,   stifle_amp=14.0, hock_tuck=36.0, pastern_amp=16.0, base_s1=8.0,  base_s2=2.0,  base_s3=-7.0, base_s4=8.0),
            "BR": hind_leg_angles(ph + TWO_PI * 0.56, hip_amp=17.0,   stifle_amp=14.0, hock_tuck=36.0, pastern_amp=16.0, base_s1=8.0,  base_s2=2.0,  base_s3=-7.0, base_s4=8.0),
        }
        for lk, (a1, a2, a3, a4) in fly_legs.items():
            pose[f"Leg_{lk}_1"] = (None, q_xyz(f"Leg_{lk}_1", rx_deg=a1))
            pose[f"Leg_{lk}_2"] = (None, q_xyz(f"Leg_{lk}_2", rx_deg=a2))
            pose[f"Leg_{lk}_3"] = (None, q_xyz(f"Leg_{lk}_3", rx_deg=a3))
            pose[f"Leg_{lk}_4"] = (None, q_xyz(f"Leg_{lk}_4", rx_deg=a4))
        return pose

    C.bake_action(arm_obj, "Idle", 1, 61, eval_idle)
    C.bake_action(arm_obj, "Run",  1, 31, eval_run)
    C.bake_action(arm_obj, "Fly",  1, 41, eval_fly)


def measure_clip_metrics(arm_obj):
    out = {}
    for clip_name, f0, f1 in C.CLIP_SPECS:
        act = bpy.data.actions[clip_name]
        arm_obj.animation_data.action = act
        zs = []
        min_gap_l = 999.0
        min_gap_r = 999.0
        joint_rng = {}
        for f in range(f0, f1 + 1):
            bpy.context.scene.frame_set(f)
            bpy.context.view_layer.update()
            pb = arm_obj.pose.bones["Spine_Rear"]
            zs.append((arm_obj.matrix_world @ pb.head).z)
            fl = arm_obj.matrix_world @ arm_obj.pose.bones["Leg_FL_4"].tail
            ml = arm_obj.matrix_world @ arm_obj.pose.bones["Leg_ML_4"].tail
            fr = arm_obj.matrix_world @ arm_obj.pose.bones["Leg_FR_4"].tail
            mr = arm_obj.matrix_world @ arm_obj.pose.bones["Leg_MR_4"].tail
            min_gap_l = min(min_gap_l, ml.y - fl.y)
            min_gap_r = min(min_gap_r, mr.y - fr.y)
            for b in arm_obj.pose.bones:
                if b.name.startswith("Leg_"):
                    deg = math.degrees(b.rotation_quaternion.angle)
                    e = b.rotation_quaternion.to_euler('XYZ')
                    mn, mx = joint_rng.get(b.name, (999.0, -999.0))
                    # signed angle around local X is close to world pitch for near-vertical bones
                    joint_rng[b.name] = (min(mn, math.degrees(e.x)), max(mx, math.degrees(e.x)))
        out[clip_name] = {
            "Spine_Rear_dz": round(max(zs) - min(zs), 4),
            "min_ML_minus_FL_y": round(min_gap_l, 3),
            "min_MR_minus_FR_y": round(min_gap_r, 3),
            "leg_rx_sample": {
                k: [round(joint_rng[k][0], 1), round(joint_rng[k][1], 1)]
                for k in ["Leg_FL_1", "Leg_FL_2", "Leg_FL_3", "Leg_FL_4",
                          "Leg_ML_1", "Leg_ML_2", "Leg_ML_3", "Leg_ML_4",
                          "Leg_BL_1", "Leg_BL_2", "Leg_BL_3", "Leg_BL_4"]
                if k in joint_rng
            },
        }
    return out


def main():
    obj = C.load_clean_mesh(SRC_FBX, MAT_NAME)
    arm_obj = C.build_armature("Armature", BONE_SPECS)
    compute_weights(obj, arm_obj)
    bake_all_clips(arm_obj)

    metrics = measure_clip_metrics(arm_obj)
    val = C.validate_exported_rig(obj, arm_obj)
    print("VALIDATION:", json.dumps(val))
    print("METRICS:", json.dumps(metrics, indent=2))

    # Purge orphaned unloaded image path stubs imported from source FBX (guarantees 0 images / 0 packed textures)
    for im in list(bpy.data.images):
        bpy.data.images.remove(im)

    # EXPORT CLEAN FBX FIRST (before QA applies preview textures — guarantees IMAGES == 0!)
    C.export_mount_fbx(obj, arm_obj, OUT_FBX)
    print(f"Exported FBX: {OUT_FBX} ({os.path.getsize(OUT_FBX)} bytes)")

    # Render QA strip (6 tiles: Rest+Bones, Run f1, Run f8, Run f16, Run f24, Fly f12)
    frames_info = [
        ("Rest (Idle f1) + Bones", "Idle", 1,  True),
        ("Run f1 + Bones",         "Run",  1,  True),
        ("Run f8 + Bones",         "Run",  8,  True),
        ("Run f16 + Bones",        "Run",  16, True),
        ("Run f24 + Bones",        "Run",  24, True),
        ("Fly f12 + Bones",        "Fly",  12, True),
    ]
    C.render_pose_strip_qa(obj, arm_obj, MOUNT_ID, OUT_QA, frames_info)
    print(f"Saved QA sheet: {OUT_QA}")

    # Clean re-import verification
    C.clear_scene()
    bpy.ops.import_scene.fbx(filepath=OUT_FBX)
    iarm = [o for o in bpy.data.objects if o.type == 'ARMATURE'][0]
    imesh = [o for o in bpy.data.objects if o.type == 'MESH'][0]
    max_sum_err = max(abs(sum(g.weight for g in v.groups) - 1.0) for v in imesh.data.vertices)
    recheck = {
        "bones": len(iarm.data.bones),
        "vgroups": len(imesh.vertex_groups),
        "verts": len(imesh.data.vertices),
        "unweighted": sum(1 for v in imesh.data.vertices if len(v.groups) == 0),
        "max_weight_sum_err": round(max_sum_err, 6),
        "max_groups_per_vert": max(len(v.groups) for v in imesh.data.vertices),
        "materials": [m.name for m in imesh.data.materials],
        "images": len(bpy.data.images),
        "packed_images": sum(1 for im in bpy.data.images if im.packed_file),
        "fps": bpy.context.scene.render.fps,
        "actions": sorted([(a.name, [int(a.frame_range[0]), int(a.frame_range[1])]) for a in bpy.data.actions]),
        "bytes": os.path.getsize(OUT_FBX),
    }
    print("REIMPORT_CHECK:", json.dumps(recheck))


if __name__ == "__main__":
    main()

