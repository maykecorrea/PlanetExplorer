import os
import sys
import math

import tempfile
_SCRIPTS_DIR = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
if _SCRIPTS_DIR not in sys.path:
    sys.path.insert(0, _SCRIPTS_DIR)
_REPO_ROOT = os.path.dirname(os.path.dirname(_SCRIPTS_DIR))
import bpy
from mathutils import Vector, Matrix, Quaternion
import mount_anat_common as C

MOUNT_ID = "mount_chrono_prism_steed"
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

# Measured mesh centerline X (slightly offset from 0 in the sculpted source)
CX = -0.028

# Measured anatomical joints from Z-band / Y-band slicing + visual ball-joint sockets
# Blender coords: -Y forward, +Z up, +X left (L), -X right (R)
JOINTS = {
    # Spine / Neck / Head / Tail
    "root_h": (CX, 0.000, 0.000),
    "root_t": (CX, 0.000, 1.980),
    "spine_rear_h": (CX, 0.760, 1.960),
    "spine_mid_h":  (CX, 0.300, 2.000),
    "chest_h":      (CX, -0.220, 1.980),
    "neck_1_h":     (CX, -0.720, 2.120),
    "neck_2_h":     (CX, -0.940, 2.460),
    "head_h":       (CX, -1.120, 2.760),
    "head_t":       (CX, -1.480, 2.500),

    "tail_1_h": (CX, 0.960, 2.140),
    "tail_2_h": (CX, 1.150, 1.960),
    "tail_3_h": (CX, 1.320, 1.680),
    "tail_3_t": (CX, 1.520, 1.440),

    # Front Left (+X): Shoulder -> Elbow -> Knee (ball joint) -> Fetlock -> Hoof
    "FL_0": (0.245, -0.530, 1.780),
    "FL_1": (0.270, -0.470, 1.480),
    "FL_2": (0.270, -0.545, 0.945),
    "FL_3": (0.290, -0.560, 0.330),
    "FL_4": (0.270, -0.635, 0.010),

    # Front Right (-X)
    "FR_0": (-0.300, -0.530, 1.780),
    "FR_1": (-0.320, -0.470, 1.480),
    "FR_2": (-0.330, -0.545, 0.945),
    "FR_3": (-0.350, -0.560, 0.330),
    "FR_4": (-0.350, -0.635, 0.010),

    # Back Left (+X): Hip -> Stifle (ball joint) -> Hock (ball joint) -> Fetlock -> Hoof
    "BL_0": (0.250, 0.700, 1.840),
    "BL_1": (0.240, 0.650, 1.430),
    "BL_2": (0.245, 1.015, 0.910),
    "BL_3": (0.255, 0.975, 0.330),
    "BL_4": (0.255, 0.885, 0.010),

    # Back Right (-X)
    "BR_0": (-0.300, 0.700, 1.840),
    "BR_1": (-0.290, 0.650, 1.430),
    "BR_2": (-0.300, 1.015, 0.910),
    "BR_3": (-0.310, 0.975, 0.330),
    "BR_4": (-0.335, 0.885, 0.010),
}


def build_bone_specs():
    J = JOINTS
    return [
        ("Root",       None,         J["root_h"],       J["root_t"]),
        ("Spine_Rear", "Root",       J["spine_rear_h"], J["spine_mid_h"]),
        ("Spine_Mid",  "Spine_Rear", J["spine_mid_h"],  J["chest_h"]),
        ("Chest",      "Spine_Mid",  J["chest_h"],      J["neck_1_h"]),
        ("Neck_1",     "Chest",      J["neck_1_h"],     J["neck_2_h"]),
        ("Neck_2",     "Neck_1",     J["neck_2_h"],     J["head_h"]),
        ("Head",       "Neck_2",     J["head_h"],       J["head_t"]),

        ("Tail_1", "Spine_Rear", J["tail_1_h"], J["tail_2_h"]),
        ("Tail_2", "Tail_1",     J["tail_2_h"], J["tail_3_h"]),
        ("Tail_3", "Tail_2",     J["tail_3_h"], J["tail_3_t"]),

        ("Leg_FL_1", "Chest",    J["FL_0"], J["FL_1"]),
        ("Leg_FL_2", "Leg_FL_1", J["FL_1"], J["FL_2"]),
        ("Leg_FL_3", "Leg_FL_2", J["FL_2"], J["FL_3"]),
        ("Leg_FL_4", "Leg_FL_3", J["FL_3"], J["FL_4"]),

        ("Leg_FR_1", "Chest",    J["FR_0"], J["FR_1"]),
        ("Leg_FR_2", "Leg_FR_1", J["FR_1"], J["FR_2"]),
        ("Leg_FR_3", "Leg_FR_2", J["FR_2"], J["FR_3"]),
        ("Leg_FR_4", "Leg_FR_3", J["FR_3"], J["FR_4"]),

        ("Leg_BL_1", "Spine_Rear", J["BL_0"], J["BL_1"]),
        ("Leg_BL_2", "Leg_BL_1",   J["BL_1"], J["BL_2"]),
        ("Leg_BL_3", "Leg_BL_2",   J["BL_2"], J["BL_3"]),
        ("Leg_BL_4", "Leg_BL_3",   J["BL_3"], J["BL_4"]),

        ("Leg_BR_1", "Spine_Rear", J["BR_0"], J["BR_1"]),
        ("Leg_BR_2", "Leg_BR_1",   J["BR_1"], J["BR_2"]),
        ("Leg_BR_3", "Leg_BR_2",   J["BR_2"], J["BR_3"]),
        ("Leg_BR_4", "Leg_BR_3",   J["BR_3"], J["BR_4"]),
    ]


def compute_weights(obj, arm_obj, bone_specs):
    bone_names = [b[0] for b in bone_specs]
    segs = {
        b[0]: (Vector(b[2]), Vector(b[3]))
        for b in bone_specs if b[0] != "Root"
    }

    verts = obj.data.vertices
    n_verts = len(verts)
    weights = [{} for _ in range(n_verts)]

    islands = C.compute_welded_islands(obj, weld_dist=0.012)
    islands.sort(key=len, reverse=True)

    # Identify main body vs disconnected lower front legs (big islands spanning Z=0..0.99)
    # vs rigid floating crystal shards / armor plates.
    deform_vert_set = set()
    rigid_islands = []
    for idx, isl in enumerate(islands):
        pts = [verts[i].co for i in isl]
        zmin = min(p.z for p in pts)
        zmax = max(p.z for p in pts)
        # Main body OR the two disconnected front lower legs (isl[1], isl[2])
        if idx == 0 or (len(isl) >= 600 and zmin < 0.05 and zmax > 0.85):
            deform_vert_set.update(isl)
        else:
            rigid_islands.append(isl)

    def gauss(d, sigma):
        return math.exp(-(d * d) / max(1e-6, sigma * sigma))

    def leg_chain_weights(p, side, z_split_top, top_body_bone):
        """Crisp anatomical 4-segment leg weighting along segment chain with tight ball-joint creases."""
        chain = [f"Leg_{side}_{i}" for i in range(1, 5)]
        raw = {}
        j12 = segs[chain[1]][0]  # Elbow / Stifle
        j23 = segs[chain[2]][0]  # Knee / Hock
        j34 = segs[chain[3]][0]  # Fetlock
        p0 = segs[chain[0]][0]
        p4 = segs[chain[3]][1]

        # Wide-safe distance weights (never underflow to zero)
        dists = {}
        for bn in chain:
            a, b = segs[bn]
            d, _ = C.point_to_segment_dist(p, a, b)
            dists[bn] = d
            raw[bn] = math.exp(-(d * d) / (0.095 * 0.095))

        def gate(pt, pivot, prev_pt, next_pt, w=0.055):
            u = (pivot - prev_pt).normalized() + (next_pt - pivot).normalized()
            if u.length < 1e-5:
                u = Vector((0.0, 0.0, -1.0))
            else:
                u.normalize()
            s = (pt - pivot).dot(u)  # < 0 above joint, > 0 below joint
            return C.smoothstep(-w, w, s)

        # Slightly wider crease widths near connected armor joints so edges stay healthy (<2.5x)
        g12 = gate(p, j12, p0, j23, w=0.075)
        g23 = gate(p, j23, j12, j34, w=0.055)
        g34 = gate(p, j34, j23, p4, w=0.055)

        w1 = 1.0 - g12
        w2 = g12 * (1.0 - g23)
        w3 = g23 * (1.0 - g34)
        w4 = g34
        wd = {
            chain[0]: w1 * (0.45 + 0.55 * raw[chain[0]]),
            chain[1]: w2 * (0.45 + 0.55 * raw[chain[1]]),
            chain[2]: w3 * (0.45 + 0.55 * raw[chain[2]]),
            chain[3]: w4 * (0.45 + 0.55 * raw[chain[3]]),
        }
        tot = sum(wd.values())
        if tot < 1e-6:
            best = min(dists, key=dists.get)
            wd = {best: 1.0}
        else:
            wd = {k: v / tot for k, v in wd.items()}

        torso_blend = C.smoothstep(z_split_top - 0.18, z_split_top + 0.10, p.z)
        if torso_blend > 1e-4:
            out = {k: v * (1.0 - torso_blend) for k, v in wd.items()}
            out[top_body_bone] = out.get(top_body_bone, 0.0) + torso_blend
            return out
        return wd

    def safe_gauss_weights(p, bone_list, sigma_map, default_sigma=0.18):
        dists = {bn: C.point_to_segment_dist(p, *segs[bn])[0] for bn in bone_list}
        # Subtract min distance BEFORE exp() so scores NEVER underflow to 0 on tall ears/mane/chest!
        d_min = min(dists.values())
        scores = {}
        for bn in bone_list:
            sig = sigma_map.get(bn, default_sigma)
            dd = dists[bn] - d_min
            scores[bn] = math.exp(-(dd * dd) / max(1e-6, sig * sig))
        return scores

    def core_torso_weights(p):
        scores = safe_gauss_weights(
            p,
            ("Spine_Rear", "Spine_Mid", "Chest"),
            {"Spine_Rear": 0.28, "Spine_Mid": 0.28, "Chest": 0.28},
        )
        # Keep the saddle cleanly riding Spine_Mid
        if -0.32 < p.y < 0.36 and p.z > 2.02:
            saddle_lock = 1.0 - abs(p.y - 0.02) / 0.36
            scores["Spine_Mid"] *= (1.0 + 1.5 * max(0.0, saddle_lock))
        tot = sum(scores.values())
        return {k: v / tot for k, v in scores.items()} if tot > 1e-6 else {"Spine_Mid": 1.0}

    def blend_wdict(wa, wb, t_b):
        """Returns (1 - t_b) * wa + t_b * wb."""
        if t_b <= 1e-5:
            return wa
        if t_b >= 1.0 - 1e-5:
            return wb
        out = {}
        for k, v in wa.items():
            out[k] = out.get(k, 0.0) + v * (1.0 - t_b)
        for k, v in wb.items():
            out[k] = out.get(k, 0.0) + v * t_b
        return out

    # Weight deformable verts (main body + disconnected lower front legs)
    for vi in deform_vert_set:
        p = verts[vi].co
        dx = p.x - CX

        # Always compute smooth torso baseline first so every region blends continuously!
        w_torso = core_torso_weights(p)

        # 1. Tail zone (behind croup y > 0.88, stays well above hind stifle z=1.35!)
        if p.y > 0.88 and abs(dx) < 0.16 and (p.z > 1.70 or p.y > 1.16):
            tw = safe_gauss_weights(p, ("Tail_1", "Tail_2", "Tail_3"), {"Tail_1": 0.14, "Tail_2": 0.14, "Tail_3": 0.14})
            tot = sum(tw.values())
            tw = {k: v / tot for k, v in tw.items()}
            t_tail = C.smoothstep(0.88, 1.04, p.y) * (1.0 - C.smoothstep(0.09, 0.16, abs(dx)))
            if p.y <= 1.16:
                t_tail *= C.smoothstep(1.70, 1.84, p.z)
            if t_tail > 1e-4:
                weights[vi] = blend_wdict(w_torso, tw, t_tail)
                continue

        # 2. Neck & Head zone (forward of chest y < -0.52, continuous blend from y=-0.52..-0.78)
        # Note: includes high ears (z=3.19) and mane crest (z=2.88) via shift-invariant exp!
        if p.y < -0.52 and p.z > 1.78:
            nh_bones = ("Chest", "Neck_1", "Neck_2", "Head")
            nh = safe_gauss_weights(p, nh_bones, {"Chest": 0.18, "Neck_1": 0.16, "Neck_2": 0.15, "Head": 0.19})
            # Ears / crown / poll / muzzle smoothly belong to Head (continuous smoothstep, no cliff!)
            ear_fac = C.smoothstep(-0.90, -1.04, p.y) * C.smoothstep(2.74, 2.94, p.z)
            if p.y < -1.04 and p.z > 2.40:
                head_lock = C.smoothstep(-1.02, -1.20, p.y)
                nh["Chest"] *= (1.0 - head_lock)
                nh["Neck_1"] *= (1.0 - head_lock)
                nh["Neck_2"] *= (1.0 - 0.85 * head_lock)
                nh["Head"] *= (1.0 + 3.5 * head_lock)
            if p.y > -0.90:
                nh["Head"] *= C.smoothstep(-0.74, -0.90, p.y)
            tot = sum(nh.values())
            nh = {k: v / tot for k, v in nh.items()} if tot > 1e-6 else {"Neck_1": 1.0}
            nh = blend_wdict(nh, {"Head": 1.0}, ear_fac)
            t_nh = C.smoothstep(-0.54, -0.74, p.y) * C.smoothstep(1.78, 1.98, p.z)
            if p.y < -0.76 and p.z > 1.98:
                t_nh = 1.0
            weights[vi] = blend_wdict(w_torso, nh, t_nh)
            continue

        # 3. Front legs (smooth mask in X, Y, Z! Disconnected lower legs z < 1.02 are 100% leg)
        if p.y < 0.05 and p.z < 1.82:
            side = "FL" if dx >= 0.0 else "FR"
            wl = leg_chain_weights(p, side, z_split_top=1.70, top_body_bone="Chest")
            if p.z < 1.25:
                t_leg = 1.0
            else:
                # Smooth fade in Z (1.42..1.74), Y (must be forward of belly: y < -0.26!), and X (away from midline!)
                fz = 1.0 - C.smoothstep(1.42, 1.74, p.z)
                fy = 1.0 - C.smoothstep(-0.36, -0.18, p.y)
                fx = C.smoothstep(0.05, 0.16, abs(dx))
                t_leg = fz * fy * fx
            weights[vi] = blend_wdict(w_torso, wl, t_leg)
            continue

        # 4. Hind legs (smooth mask in X, Y, Z!)
        if p.y >= 0.15 and p.z < 1.88:
            side = "BL" if dx >= 0.0 else "BR"
            wl = leg_chain_weights(p, side, z_split_top=1.76, top_body_bone="Spine_Rear")
            if p.z < 1.25:
                t_leg = 1.0
            else:
                fz = 1.0 - C.smoothstep(1.48, 1.80, p.z)
                fy = C.smoothstep(0.32, 0.50, p.y)
                fx = C.smoothstep(0.04, 0.15, abs(dx))
                t_leg = fz * fy * fx
            weights[vi] = blend_wdict(w_torso, wl, t_leg)
            continue

        # 5. Core torso
        weights[vi] = w_torso

    # Weight rigid floating crystal shards & armor plates (1.0 to nearest logical bone!)
    for isl in rigid_islands:
        pts = [verts[i].co for i in isl]
        c = sum(pts, Vector((0.0, 0.0, 0.0))) / float(len(pts))
        dx = c.x - CX
        zmin = min(p.z for p in pts)
        zmax = max(p.z for p in pts)
        ymin = min(p.y for p in pts)
        ymax = max(p.y for p in pts)

        # Named armor plates for crisp mechanical fidelity:
        if len(isl) >= 300 and ymin > 0.40 and zmax > 1.80:
            # Big floating hindquarter thigh armor plates
            target = "Leg_BL_1" if dx >= 0.0 else "Leg_BR_1"
        elif len(isl) >= 250 and ymax < -0.30 and zmax > 2.00:
            # Big floating shoulder armor plates
            target = "Chest"
        elif -0.20 < c.y < 0.15 and zmin > 1.50 and zmax < 2.25:
            # Floating stirrup / saddle flank shard
            target = "Spine_Mid"
        elif c.y > 1.25:
            # Floating tail tip crystal plate(s)
            target = "Tail_3"
        elif c.y > 0.96 and zmin > 1.65:
            # Floating tail root/mid shard
            d1, _ = C.point_to_segment_dist(c, *segs["Tail_1"])
            d2, _ = C.point_to_segment_dist(c, *segs["Tail_2"])
            target = "Tail_1" if d1 <= d2 else "Tail_2"
        else:
            # Generic floating shard -> closest bone respecting strict L/R separation!
            candidates = []
            for bn, (a, b) in segs.items():
                if abs(dx) > 0.08:
                    if dx > 0.0 and ("FR" in bn or "BR" in bn):
                        continue
                    if dx < 0.0 and ("FL" in bn or "BL" in bn):
                        continue
                else:
                    if bn.startswith("Leg_"):
                        continue
                # Avoid whipping rear floating shards near y~-0.20 onto the lower cannon
                if -0.32 < c.y < 0.25 and c.z < 1.35 and bn.endswith(("_3", "_4")):
                    continue
                d, _ = C.point_to_segment_dist(c, a, b)
                candidates.append((d, bn))
            if not candidates:
                target = "Spine_Mid"
            else:
                target = min(candidates, key=lambda kv: kv[0])[1]

        for vi in isl:
            weights[vi] = {target: 1.0}

    C.normalize_and_apply_weights(obj, arm_obj, bone_names, weights, fallback_bone="Spine_Mid")


def make_pose_helpers(arm_obj):
    rest_mats = {}
    rest_invs = {}
    for b in arm_obj.data.bones:
        m = b.matrix_local.to_3x3()
        rest_mats[b.name] = m
        rest_invs[b.name] = m.inverted()

    def rot_arm(bname, rx_deg=0.0, ry_deg=0.0, rz_deg=0.0):
        """Armature-space rotation: +rx tilts downward bone backward (+Y),
        +rx tilts forward bone (-Y) downward (-Z), +rx lifts backward bone (+Y) upward (+Z)."""
        R = (
            Matrix.Rotation(math.radians(rz_deg), 3, 'Z')
            @ Matrix.Rotation(math.radians(ry_deg), 3, 'Y')
            @ Matrix.Rotation(math.radians(rx_deg), 3, 'X')
        )
        return (rest_invs[bname] @ R @ rest_mats[bname]).to_quaternion()

    def loc_arm(bname, dx=0.0, dy=0.0, dz=0.0):
        return rest_invs[bname] @ Vector((dx, dy, dz))

    return rot_arm, loc_arm


def smooth_bump(phase, center, half_width):
    """C1-smooth raised-cosine bump in [0, 1] centered at `center` mod 1.0.
    Never clamps piecewise at 0 with a cusp like max(0, sin(x))."""
    d = ((phase - center + 0.5) % 1.0) - 0.5
    if abs(d) >= half_width:
        return 0.0
    return 0.5 * (1.0 + math.cos(math.pi * d / half_width))


def build_animations(arm_obj):
    rot_arm, loc_arm = make_pose_helpers(arm_obj)
    TAU = 2.0 * math.pi

    def eval_idle(t):
        th = TAU * t
        pose = {}
        # Calm breathing (total dz <= 0.024m)
        dz = 0.011 * math.sin(th)
        pose["Spine_Rear"] = (loc_arm("Spine_Rear", 0.0, 0.0, dz), rot_arm("Spine_Rear", rx_deg=0.6 * math.sin(th - 0.3)))
        pose["Spine_Mid"] = (None, rot_arm("Spine_Mid", rx_deg=-0.9 * math.sin(th)))
        pose["Chest"] = (None, rot_arm("Chest", rx_deg=1.1 * math.sin(th + 0.2), ry_deg=0.6 * math.sin(th)))
        # Alive proud head glance & breathing nod
        pose["Neck_1"] = (None, rot_arm("Neck_1", rx_deg=-2.0 * math.sin(th - 0.3), rz_deg=2.2 * math.sin(th)))
        pose["Neck_2"] = (None, rot_arm("Neck_2", rx_deg=1.4 * math.sin(th - 0.6), rz_deg=2.8 * math.sin(th - 0.25)))
        pose["Head"] = (None, rot_arm("Head", rx_deg=1.2 * math.sin(th - 0.9), rz_deg=3.4 * math.sin(th - 0.5), ry_deg=1.2 * math.sin(th)))
        # Gentle crystal tail sway
        pose["Tail_1"] = (None, rot_arm("Tail_1", rx_deg=2.5 * math.sin(th), rz_deg=5.0 * math.sin(th)))
        pose["Tail_2"] = (None, rot_arm("Tail_2", rx_deg=3.2 * math.sin(th - 0.7), rz_deg=7.5 * math.sin(th - 0.65)))
        pose["Tail_3"] = (None, rot_arm("Tail_3", rx_deg=4.0 * math.sin(th - 1.4), rz_deg=9.5 * math.sin(th - 1.30)))
        # Subtle alive micro-relaxation across ALL 4 joints of each leg
        for idx, side in enumerate(("FL", "FR")):
            ph = th + idx * 0.5
            pose[f"Leg_{side}_1"] = (None, rot_arm(f"Leg_{side}_1", rx_deg=-1.0 + 0.7 * math.sin(ph)))
            pose[f"Leg_{side}_2"] = (None, rot_arm(f"Leg_{side}_2", rx_deg=1.0 - 0.5 * math.sin(ph)))
            pose[f"Leg_{side}_3"] = (None, rot_arm(f"Leg_{side}_3", rx_deg=2.0 + 1.0 * math.sin(ph + 0.4)))
            pose[f"Leg_{side}_4"] = (None, rot_arm(f"Leg_{side}_4", rx_deg=-1.5 - 0.8 * math.sin(ph + 0.2)))
        for idx, side in enumerate(("BL", "BR")):
            ph = th + 1.2 + idx * 0.5
            pose[f"Leg_{side}_1"] = (None, rot_arm(f"Leg_{side}_1", rx_deg=1.0 + 0.7 * math.sin(ph)))
            pose[f"Leg_{side}_2"] = (None, rot_arm(f"Leg_{side}_2", rx_deg=-1.5 + 0.6 * math.sin(ph)))
            pose[f"Leg_{side}_3"] = (None, rot_arm(f"Leg_{side}_3", rx_deg=-2.5 - 1.0 * math.sin(ph + 0.3)))
            pose[f"Leg_{side}_4"] = (None, rot_arm(f"Leg_{side}_4", rx_deg=1.0 + 0.7 * math.sin(ph + 0.2)))
        return pose

    def eval_equine_front_leg(phase, amp=1.0):
        """Smooth continuous equine foreleg gallop kinematics (ALL 4 joints articulated!).
        `phase` in [0, 1): 0.0 = forward reach peak, 0.25 = hoof strike/stance load,
        0.50 = push-off/retract, 0.75 = high swing lift tuck.
        +rx swings leg segment backward (+Y); -rx swings segment forward (-Y)."""
        s1 = math.sin(TAU * (phase - 0.25))      # -1 at 0.0 (forward), +1 at 0.5 (back)
        c1 = math.cos(TAU * (phase - 0.25))      # +1 at 0.25 (stance), -1 at 0.75 (swing)
        stance = 0.5 * (1.0 + c1)                # smooth [0..1] peaking at 0.25 (stance)
        swing_hi = smooth_bump(phase, 0.76, 0.30)

        # Shoulder->Elbow (humerus): smooth forward reach (-21) to push back (+17)
        rx1 = amp * (-2.0 + 19.0 * s1)
        # Elbow->Knee (forearm/radius): flexes forward smoothly as leg lifts into swing
        rx2 = amp * (-4.0 + 14.0 * math.sin(TAU * (phase - 0.16)) - 6.0 * swing_hi)
        # Knee/Carpus->Fetlock (cannon): TRUE equine backward knee fold (+4..+48 deg), smooth C1!
        rx3 = amp * (4.0 + 40.0 * swing_hi + 4.0 * (0.5 * (1.0 + math.sin(TAU * (phase - 0.62)))))
        # Fetlock/Pastern->Hoof: cushions forward under load (-11), curls backward smoothly in swing (+24)
        rx4 = amp * (-10.0 * stance + 24.0 * smooth_bump(phase, 0.74, 0.30) + 3.0 * s1)
        return rx1, rx2, rx3, rx4

    def eval_equine_hind_leg(phase, amp=1.0):
        """Smooth continuous equine hindleg gallop kinematics (ALL 4 joints articulated!).
        +rx swings segment backward (+Y); -rx swings segment forward (-Y)."""
        s1 = math.sin(TAU * (phase - 0.25))      # -1 at 0.0 (forward drive), +1 at 0.5 (full push back)
        c1 = math.cos(TAU * (phase - 0.25))      # +1 at 0.25 (mid-stance), -1 at 0.75 (gathering swing)
        stance = 0.5 * (1.0 + c1)
        gather = smooth_bump(phase, 0.78, 0.30)
        push = smooth_bump(phase, 0.44, 0.28)

        # Hip->Stifle (femur): sweeps forward under belly (-19) to rear extension (+23)
        rx1 = amp * (2.0 + 21.0 * s1)
        # Stifle->Hock (tibia/gaskin): smoothly opens on push, bends smoothly on gather
        rx2 = amp * (-2.0 + 13.0 * math.sin(TAU * (phase - 0.14)) - 8.0 * gather)
        # Hock/Tarsus->Fetlock (cannon): bends FORWARD (-28) during gather tuck, extends (+12) on push!
        rx3 = amp * (-2.0 - 26.0 * gather + 14.0 * push)
        # Fetlock/Pastern->Hoof: cushions forward (-11) on load, curls back (+22) in swing lift
        rx4 = amp * (-10.0 * stance + 22.0 * smooth_bump(phase, 0.72, 0.30) + 4.0 * push)
        return rx1, rx2, rx3, rx4

    def eval_run(t):
        th = TAU * t
        pose = {}
        # TRUE equine rotary gallop phase offsets: BR -> BL -> FL -> FR
        # (dynamic asymmetric 4-beat gallop with airborne suspension phase!)
        ph_BR = (t + 0.00) % 1.0
        ph_BL = (t + 0.14) % 1.0
        ph_FL = (t + 0.48) % 1.0
        ph_FR = (t + 0.62) % 1.0

        # Calm vertical suspension wave: dz = 0.048m total (<= 0.06m limit!)
        dz = 0.024 * math.sin(th - 0.35)
        # Fluid equine spine undulation (collection when legs gather, extension at reach)
        pose["Spine_Rear"] = (
            loc_arm("Spine_Rear", 0.0, 0.0, dz),
            rot_arm("Spine_Rear", rx_deg=3.4 * math.sin(th), rz_deg=1.6 * math.sin(th + 0.4)),
        )
        pose["Spine_Mid"] = (
            None,
            rot_arm("Spine_Mid", rx_deg=-4.2 * math.sin(th - 0.2), rz_deg=-1.8 * math.sin(th + 0.4)),
        )
        pose["Chest"] = (
            None,
            rot_arm("Chest", rx_deg=3.0 + 3.6 * math.sin(th - 0.5), rz_deg=1.2 * math.sin(th + 0.4)),
        )
        # Counter-balancing neck/head gaze stabilization during gallop
        pose["Neck_1"] = (None, rot_arm("Neck_1", rx_deg=6.5 - 6.0 * math.sin(th - 0.7), rz_deg=1.0 * math.sin(th)))
        pose["Neck_2"] = (None, rot_arm("Neck_2", rx_deg=-2.5 + 4.5 * math.sin(th - 1.05)))
        pose["Head"] = (None, rot_arm("Head", rx_deg=-3.5 + 3.8 * math.sin(th - 1.35)))
        # Streaming crystal tail S-wave
        pose["Tail_1"] = (None, rot_arm("Tail_1", rx_deg=16.0 + 7.5 * math.sin(th - 0.5), rz_deg=5.0 * math.sin(th)))
        pose["Tail_2"] = (None, rot_arm("Tail_2", rx_deg=8.0 + 10.0 * math.sin(th - 1.25), rz_deg=8.0 * math.sin(th - 0.75)))
        pose["Tail_3"] = (None, rot_arm("Tail_3", rx_deg=4.0 + 12.0 * math.sin(th - 2.00), rz_deg=10.0 * math.sin(th - 1.45)))

        for side, ph in (("FL", ph_FL), ("FR", ph_FR)):
            r1, r2, r3, r4 = eval_equine_front_leg(ph, amp=1.0)
            pose[f"Leg_{side}_1"] = (None, rot_arm(f"Leg_{side}_1", rx_deg=r1))
            pose[f"Leg_{side}_2"] = (None, rot_arm(f"Leg_{side}_2", rx_deg=r2))
            pose[f"Leg_{side}_3"] = (None, rot_arm(f"Leg_{side}_3", rx_deg=r3))
            pose[f"Leg_{side}_4"] = (None, rot_arm(f"Leg_{side}_4", rx_deg=r4))
        for side, ph in (("BL", ph_BL), ("BR", ph_BR)):
            r1, r2, r3, r4 = eval_equine_hind_leg(ph, amp=1.0)
            pose[f"Leg_{side}_1"] = (None, rot_arm(f"Leg_{side}_1", rx_deg=r1))
            pose[f"Leg_{side}_2"] = (None, rot_arm(f"Leg_{side}_2", rx_deg=r2))
            pose[f"Leg_{side}_3"] = (None, rot_arm(f"Leg_{side}_3", rx_deg=r3))
            pose[f"Leg_{side}_4"] = (None, rot_arm(f"Leg_{side}_4", rx_deg=r4))
        return pose

    def eval_fly(t):
        th = TAU * t
        pose = {}
        # Serene soaring sky-gallop: calm dz = 0.056m total (<= 0.07m limit!)
        dz = 0.028 * math.sin(th)
        pose["Spine_Rear"] = (
            loc_arm("Spine_Rear", 0.0, 0.0, dz),
            rot_arm("Spine_Rear", rx_deg=-2.0 + 2.8 * math.sin(th - 0.2), ry_deg=1.4 * math.sin(th)),
        )
        pose["Spine_Mid"] = (
            None,
            rot_arm("Spine_Mid", rx_deg=-3.2 * math.sin(th - 0.35)),
        )
        pose["Chest"] = (
            None,
            rot_arm("Chest", rx_deg=-1.5 + 3.0 * math.sin(th - 0.55)),
        )
        # Noble extended soaring neck & head
        pose["Neck_1"] = (None, rot_arm("Neck_1", rx_deg=9.0 - 4.0 * math.sin(th - 0.7)))
        pose["Neck_2"] = (None, rot_arm("Neck_2", rx_deg=-4.0 + 3.2 * math.sin(th - 1.1)))
        pose["Head"] = (None, rot_arm("Head", rx_deg=-4.0 + 2.6 * math.sin(th - 1.4)))
        # Sweeping aerial ribbon tail
        pose["Tail_1"] = (None, rot_arm("Tail_1", rx_deg=24.0 + 8.0 * math.sin(th - 0.4), rz_deg=7.0 * math.sin(th)))
        pose["Tail_2"] = (None, rot_arm("Tail_2", rx_deg=10.0 + 11.0 * math.sin(th - 1.1), rz_deg=10.0 * math.sin(th - 0.7)))
        pose["Tail_3"] = (None, rot_arm("Tail_3", rx_deg=6.0 + 13.0 * math.sin(th - 1.8), rz_deg=13.0 * math.sin(th - 1.4)))

        # Graceful mid-air rotary bounding gallop (slightly softer amplitude + elevated tuck)
        ph_BR = (t + 0.00) % 1.0
        ph_BL = (t + 0.16) % 1.0
        ph_FL = (t + 0.48) % 1.0
        ph_FR = (t + 0.64) % 1.0
        for side, ph in (("FL", ph_FL), ("FR", ph_FR)):
            r1, r2, r3, r4 = eval_equine_front_leg(ph, amp=0.82)
            # Slightly tucked graceful aerial bias
            pose[f"Leg_{side}_1"] = (None, rot_arm(f"Leg_{side}_1", rx_deg=r1 - 6.0))
            pose[f"Leg_{side}_2"] = (None, rot_arm(f"Leg_{side}_2", rx_deg=r2 - 6.0))
            pose[f"Leg_{side}_3"] = (None, rot_arm(f"Leg_{side}_3", rx_deg=r3 + 12.0))
            pose[f"Leg_{side}_4"] = (None, rot_arm(f"Leg_{side}_4", rx_deg=r4 + 8.0))
        for side, ph in (("BL", ph_BL), ("BR", ph_BR)):
            r1, r2, r3, r4 = eval_equine_hind_leg(ph, amp=0.80)
            # Slightly swept-back heroic sky-gallop trail
            pose[f"Leg_{side}_1"] = (None, rot_arm(f"Leg_{side}_1", rx_deg=r1 + 8.0))
            pose[f"Leg_{side}_2"] = (None, rot_arm(f"Leg_{side}_2", rx_deg=r2 + 4.0))
            pose[f"Leg_{side}_3"] = (None, rot_arm(f"Leg_{side}_3", rx_deg=r3 - 6.0))
            pose[f"Leg_{side}_4"] = (None, rot_arm(f"Leg_{side}_4", rx_deg=r4 + 8.0))
        return pose

    for clip_name, f0, f1, fn in [
        ("Idle", 1, 61, eval_idle),
        ("Run",  1, 31, eval_run),
        ("Fly",  1, 41, eval_fly),
    ]:
        C.bake_action(arm_obj, clip_name, f0, f1, fn)


def measure_spine_dz(arm_obj):
    out = {}
    for aname, f0, f1 in C.CLIP_SPECS:
        arm_obj.animation_data.action = bpy.data.actions[aname]
        zs = []
        for f in range(f0, f1 + 1):
            bpy.context.scene.frame_set(f)
            bpy.context.view_layer.update()
            pb = arm_obj.pose.bones["Spine_Rear"]
            zs.append((arm_obj.matrix_world @ pb.head).z)
        out[aname] = round(max(zs) - min(zs), 4)
    return out


def render_qa_sheet(obj, arm_obj, out_png):
    """Render bone overlay + multi-frame Run/Fly stride strip (using host python/PIL if Blender lacks it)."""
    frames = [
        ("Rest + Bones", "Idle", 1, True),
        ("Run f1 (Strike)", "Run", 1, True),
        ("Run f9 (Tuck/Reach)", "Run", 9, True),
        ("Run f16 (Opposite)", "Run", 16, True),
        ("Run f24 (Gather)", "Run", 24, True),
        ("Fly f10 (Sky-Gallop)", "Fly", 10, True),
    ]
    try:
        C.render_pose_strip_qa(obj, arm_obj, MOUNT_ID, out_png, frames)
        return
    except ImportError:
        pass

    # Fallback: dump tiles + bone segments JSON, stitch with host python3 + PIL
    import json
    import subprocess
    orig_mat = obj.data.materials[0]
    C.apply_render_textures_for_qa(obj, MOUNT_ID)
    scene = bpy.context.scene
    scene.render.engine = 'BLENDER_WORKBENCH'
    scene.render.resolution_x = 560
    scene.render.resolution_y = 420
    scene.render.image_settings.file_format = 'PNG'
    scene.display.shading.light = 'STUDIO'
    scene.display.shading.color_type = 'TEXTURE'
    scene.display.shading.background_type = 'VIEWPORT'
    scene.display.shading.background_color = (0.04, 0.04, 0.045)

    (x0, x1), (y0, y1), (z0, z1) = C.detect_mesh_bounds(obj)
    cy = 0.5 * (y0 + y1)
    cz = 0.5 * (z0 + z1)
    ortho = max(max(1.0, y1 - y0), max(1.0, z1 - z0) * (560.0 / 420.0)) * 1.24
    cam_data = bpy.data.cameras.new("QACam")
    cam_data.type = 'ORTHO'
    cam_data.ortho_scale = ortho
    cam_obj = bpy.data.objects.new("QACam", cam_data)
    scene.collection.objects.link(cam_obj)
    cam_obj.location = (x1 + 8.0, cy, cz)
    cam_obj.rotation_euler = (Vector((0.0, cy, cz)) - cam_obj.location).to_track_quat('-Z', 'Y').to_euler()
    scene.camera = cam_obj

    meta = {"ortho": ortho, "cy": cy, "cz": cz, "tiles": []}
    for i, (label, action_name, frame, draw_bones) in enumerate(frames):
        arm_obj.animation_data.action = bpy.data.actions[action_name]
        scene.frame_set(frame)
        bpy.context.view_layer.update()
        tmp_p = os.path.join(tempfile.gettempdir(), f"_qa_tile_{MOUNT_ID}_{i}.png")
        scene.render.filepath = tmp_p
        bpy.ops.render.render(write_still=True)
        bones_2d = []
        if draw_bones:
            for pb in arm_obj.pose.bones:
                if pb.name == "Root":
                    continue
                h = arm_obj.matrix_world @ pb.head
                t = arm_obj.matrix_world @ pb.tail
                bones_2d.append({"name": pb.name, "h": [h.y, h.z], "t": [t.y, t.z]})
        meta["tiles"].append({"path": tmp_p, "label": label, "bones": bones_2d})

    meta_p = os.path.join(tempfile.gettempdir(), f"_qa_meta_{MOUNT_ID}.json")
    with open(meta_p, "w") as fp:
        json.dump(meta, fp)

    stitch_code = f"""
import json, os
from PIL import Image, ImageDraw
meta = json.load(open({meta_p!r}))
w, h = 560, 420
ortho, cy, cz = meta["ortho"], meta["cy"], meta["cz"]
world_w = ortho
world_h = ortho * (h / w)
def proj(pt):
    return (w * 0.5 + (pt[0] - cy) / world_w * w, h * 0.5 - (pt[1] - cz) / world_h * h)
tiles = []
for ti in meta["tiles"]:
    im = Image.open(ti["path"]).convert("RGBA")
    d = ImageDraw.Draw(im)
    for b in ti["bones"]:
        nm = b["name"]
        col = (255, 210, 70, 235)
        if "FL" in nm: col = (60, 235, 255, 240)
        elif "FR" in nm: col = (40, 140, 220, 175)
        elif "BL" in nm: col = (110, 255, 140, 240)
        elif "BR" in nm: col = (60, 165, 90, 175)
        elif "Tail" in nm: col = (230, 130, 255, 220)
        p0, p1 = proj(b["h"]), proj(b["t"])
        d.line([p0, p1], fill=col, width=3)
        d.ellipse([p0[0]-4, p0[1]-4, p0[0]+4, p0[1]+4], fill=(255,255,255,255), outline=col)
        d.ellipse([p1[0]-3, p1[1]-3, p1[0]+3, p1[1]+3], fill=col)
    d.rectangle([0, 0, w, 22], fill=(10, 10, 10, 215))
    d.text((8, 5), "{MOUNT_ID} | " + ti["label"], fill=(240, 207, 134, 255))
    tiles.append(im)
    os.remove(ti["path"])
cols = 2
rows = (len(tiles) + 1) // 2
sheet = Image.new("RGBA", (cols * w, rows * h), (8, 8, 8, 255))
for i, im in enumerate(tiles):
    sheet.paste(im, ((i % cols) * w, (i // cols) * h))
os.makedirs(os.path.dirname({out_png!r}), exist_ok=True)
sheet.save({out_png!r})
os.remove({meta_p!r})
"""
    subprocess.check_call(["python3", "-c", stitch_code])
    obj.data.materials[0] = orig_mat
    bpy.data.objects.remove(cam_obj, do_unlink=True)
    bpy.data.cameras.remove(cam_data, do_unlink=True)


def main():
    obj = C.load_clean_mesh(SRC_FBX, MAT_NAME)
    # Remove any image refs imported from clean source so exported FBX has 0 packed/embedded refs
    for img in list(bpy.data.images):
        bpy.data.images.remove(img)

    bone_specs = build_bone_specs()
    arm_obj = C.build_armature("Armature", bone_specs)
    compute_weights(obj, arm_obj, bone_specs)
    build_animations(arm_obj)

    stats = C.validate_exported_rig(obj, arm_obj)
    dz = measure_spine_dz(arm_obj)
    print(f"VALIDATION: {stats}")
    print(f"SPINE_REAR DZ (m): {dz}")
    print(f"IMAGES BEFORE EXPORT: {len(bpy.data.images)}")
    print(f"MATERIALS: {[m.name for m in obj.data.materials]}")
    print(f"ACTIONS: {sorted(a.name for a in bpy.data.actions)}")

    # Ensure no packed images exist
    for img in bpy.data.images:
        assert img.packed_file is None, f"Packed image found: {img.name}"
    assert [m.name for m in obj.data.materials] == [MAT_NAME], "Bad material list!"

    C.export_mount_fbx(obj, arm_obj, OUT_FBX)
    fsize = os.path.getsize(OUT_FBX)
    print(f"EXPORTED: {OUT_FBX} ({fsize / (1024*1024):.2f} MB)")

    render_qa_sheet(obj, arm_obj, OUT_QA)
    print(f"QA_PNG: {OUT_QA}")


if __name__ == "__main__":
    main()
