import os
import sys
import math
import json

import tempfile
_SCRIPTS_DIR = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
if _SCRIPTS_DIR not in sys.path:
    sys.path.insert(0, _SCRIPTS_DIR)
_REPO_ROOT = os.path.dirname(os.path.dirname(_SCRIPTS_DIR))
import bpy
from mathutils import Vector, Euler, Quaternion
from mathutils.kdtree import KDTree

import mount_anat_common as C

MOUNT_ID = "mount_anu_khor_lupine"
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

# Exact sculpted coordinates measured via Z-band vertex-cluster slicing +
# glowing mechanical cyan pivot cross-check on mount_anu_khor_lupine.fbx.
# Blender space: +X = Left, -Y = Forward (nose), +Z = Up.
BONE_SPECS = [
    ("Root",       None,         (0.000,  0.000, 0.000), (0.000,  0.000, 0.500)),
    # Multi-segment spine -> neck -> head
    ("Spine_Rear", "Root",       (0.000,  0.680, 1.240), (0.000,  0.240, 1.270)),
    ("Spine_Mid",  "Spine_Rear", (0.000,  0.240, 1.270), (0.000, -0.220, 1.270)),
    ("Chest",      "Spine_Mid",  (0.000, -0.220, 1.270), (0.000, -0.680, 1.330)),
    ("Neck_1",     "Chest",      (0.000, -0.680, 1.330), (0.000, -0.940, 1.540)),
    ("Neck_2",     "Neck_1",     (0.000, -0.940, 1.540), (0.000, -1.140, 1.720)),
    ("Head",       "Neck_2",     (0.000, -1.140, 1.720), (0.000, -1.560, 1.540)),
    # 3-segment tail
    ("Tail_1",     "Spine_Rear", (0.000,  0.960, 1.320), (0.000,  1.180, 0.990)),
    ("Tail_2",     "Tail_1",     (0.000,  1.180, 0.990), (0.000,  1.360, 0.720)),
    ("Tail_3",     "Tail_2",     (0.000,  1.360, 0.720), (0.000,  1.580, 0.580)),
    # 4-segment Front Left leg (+X): shoulder -> elbow -> carpus -> fetlock -> paw
    ("Leg_FL_1",   "Chest",      ( 0.305, -0.620, 1.240), ( 0.305, -0.445, 0.800)),
    ("Leg_FL_2",   "Leg_FL_1",   ( 0.305, -0.445, 0.800), ( 0.285, -0.490, 0.270)),
    ("Leg_FL_3",   "Leg_FL_2",   ( 0.285, -0.490, 0.270), ( 0.290, -0.610, 0.120)),
    ("Leg_FL_4",   "Leg_FL_3",   ( 0.290, -0.610, 0.120), ( 0.300, -0.785, 0.035)),
    # 4-segment Front Right leg (-X): mirrored
    ("Leg_FR_1",   "Chest",      (-0.305, -0.620, 1.240), (-0.305, -0.445, 0.800)),
    ("Leg_FR_2",   "Leg_FR_1",   (-0.305, -0.445, 0.800), (-0.285, -0.490, 0.270)),
    ("Leg_FR_3",   "Leg_FR_2",   (-0.285, -0.490, 0.270), (-0.290, -0.610, 0.120)),
    ("Leg_FR_4",   "Leg_FR_3",   (-0.290, -0.610, 0.120), (-0.300, -0.785, 0.035)),
    # 4-segment Back Left leg (+X): hip -> stifle (fwd knee) -> hock (rear heel) -> fetlock -> paw
    ("Leg_BL_1",   "Spine_Rear", ( 0.290,  0.720, 1.240), ( 0.285,  0.690, 0.780)),
    ("Leg_BL_2",   "Leg_BL_1",   ( 0.285,  0.690, 0.780), ( 0.252,  1.025, 0.430)),
    ("Leg_BL_3",   "Leg_BL_2",   ( 0.252,  1.025, 0.430), ( 0.268,  0.925, 0.130)),
    ("Leg_BL_4",   "Leg_BL_3",   ( 0.268,  0.925, 0.130), ( 0.295,  0.705, 0.035)),
    # 4-segment Back Right leg (-X): mirrored
    ("Leg_BR_1",   "Spine_Rear", (-0.290,  0.720, 1.240), (-0.285,  0.690, 0.780)),
    ("Leg_BR_2",   "Leg_BR_1",   (-0.285,  0.690, 0.780), (-0.252,  1.025, 0.430)),
    ("Leg_BR_3",   "Leg_BR_2",   (-0.252,  1.025, 0.430), (-0.268,  0.925, 0.130)),
    ("Leg_BR_4",   "Leg_BR_3",   (-0.268,  0.925, 0.130), (-0.295,  0.705, 0.035)),
]

BONE_MAP = {n: (p, Vector(h), Vector(t)) for n, p, h, t in BONE_SPECS}
BONE_NAMES = [n for n, _, _, _ in BONE_SPECS]

LEG_CHAINS = {
    "FL": ["Leg_FL_1", "Leg_FL_2", "Leg_FL_3", "Leg_FL_4"],
    "FR": ["Leg_FR_1", "Leg_FR_2", "Leg_FR_3", "Leg_FR_4"],
    "BL": ["Leg_BL_1", "Leg_BL_2", "Leg_BL_3", "Leg_BL_4"],
    "BR": ["Leg_BR_1", "Leg_BR_2", "Leg_BR_3", "Leg_BR_4"],
}

# Separated cleanly so Tail_2/Tail_3 can NEVER leak onto thighs/belly!
BODY_CHAIN = ["Spine_Rear", "Spine_Mid", "Chest", "Neck_1", "Neck_2", "Head"]
BODY_CREASES = [0.150, 0.150, 0.130, 0.110, 0.090]

TAIL_CHAIN = ["Tail_1", "Tail_2", "Tail_3"]
TAIL_CREASES = [0.080, 0.070]

# Crease half-widths tuned for crisp mechanical bending + max edge stretch <= 2.6x
LEG_CREASES_FRONT = [0.128, 0.072, 0.052]  # elbow, carpus, fetlock
LEG_CREASES_BACK  = [0.145, 0.088, 0.056]  # stifle, hock, fetlock


def build_aligned_armature(arm_name, bone_specs):
    arm_data = bpy.data.armatures.new(arm_name)
    arm_obj = bpy.data.objects.new(arm_name, arm_data)
    bpy.context.collection.objects.link(arm_obj)
    bpy.ops.object.select_all(action="DESELECT")
    arm_obj.select_set(True)
    bpy.context.view_layer.objects.active = arm_obj
    bpy.ops.object.mode_set(mode="EDIT")
    ebones = arm_data.edit_bones
    created = {}
    for bname, pname, head, tail in bone_specs:
        eb = ebones.new(bname)
        h = Vector(head)
        t = Vector(tail)
        eb.head = h
        eb.tail = t
        y_dir = (t - h).normalized()
        x_ref = Vector((1.0, 0.0, 0.0))
        if abs(y_dir.dot(x_ref)) > 0.9:
            eb.align_roll(Vector((0.0, 0.0, 1.0)))
        else:
            eb.align_roll(x_ref.cross(y_dir).normalized())
        eb.use_connect = False
        eb.use_deform = True
        if pname and pname in created:
            eb.parent = created[pname]
        created[bname] = eb
    bpy.ops.object.mode_set(mode="OBJECT")
    return arm_obj


def chain_weights(p, chain_names, creases):
    """Monotone bisector-plane smoothstep weighting along one connected bone chain."""
    n = len(chain_names)
    segs = [(BONE_MAP[bn][1], BONE_MAP[bn][2]) for bn in chain_names]
    joints = []
    for i in range(n - 1):
        ha, ta = segs[i]
        hb, tb = segs[i + 1]
        J = 0.5 * (ta + hb)
        da = (ta - ha).normalized()
        db = (tb - hb).normalized()
        normal = (da + db).normalized()
        joints.append((J, normal, creases[i]))

    w = [0.0] * n
    w[0] = 1.0
    for i, (J, normal, cw) in enumerate(joints):
        s = (p - J).dot(normal)
        alpha = C.smoothstep(-cw, cw, s)
        w[i + 1] = w[i] * alpha
        w[i] = w[i] * (1.0 - alpha)

    return {chain_names[i]: w[i] for i in range(n) if w[i] > 1e-4}


def compute_lupine_weights(obj):
    verts = obj.data.vertices
    n = len(verts)

    islands = C.compute_welded_islands(obj, weld_dist=0.012)
    islands.sort(key=len, reverse=True)
    main_indices = islands[0]
    kd_main = KDTree(len(main_indices))
    for k, vi in enumerate(main_indices):
        kd_main.insert(verts[vi].co, k)
    kd_main.balance()

    leg_set = set(bn for c in LEG_CHAINS.values() for bn in c)
    weights = [None] * n

    for vi in main_indices:
        p = verts[vi].co

        # 1. Body chain (Spine_Rear -> Spine_Mid -> Chest -> Neck_1 -> Neck_2 -> Head)
        w_body = chain_weights(p, BODY_CHAIN, BODY_CREASES)

        # 2. Tail envelope (continuous, strictly rear-dorsal so tail NEVER leaks onto thighs or hocks!)
        tail_x = 1.0 - C.smoothstep(0.105, 0.155, abs(p.x))
        tail_y = C.smoothstep(0.90, 1.05, p.y)
        # Continuous sloping lower tail boundary matching sculpted underside:
        # y=0.95 -> z=1.10, y=1.10 -> z=0.82, y=1.22 -> z=0.68, y=1.40+ -> z=0.50
        tail_z_floor = max(0.48, min(1.14, 1.12 - (p.y - 0.94) * 1.65))
        tail_z = C.smoothstep(tail_z_floor - 0.06, tail_z_floor + 0.06, p.z)
        tail_blend = tail_x * tail_y * tail_z
        if p.y > 1.17 and p.z > 0.48:
            tail_blend = max(tail_blend, C.smoothstep(1.15, 1.21, p.y) * C.smoothstep(0.46, 0.54, p.z))

        if tail_blend > 0.001:
            w_tail = chain_weights(p, TAIL_CHAIN, TAIL_CREASES)
            w_torso = {}
            for k, v in w_body.items():
                w_torso[k] = w_torso.get(k, 0.0) + v * (1.0 - tail_blend)
            for k, v in w_tail.items():
                w_torso[k] = w_torso.get(k, 0.0) + v * tail_blend
        else:
            w_torso = w_body

        # 3. Strict L/R & Front/Back leg selection (ZERO cross-side leakage!)
        side_tag = "L" if p.x >= 0.0 else "R"
        is_front = (p.y < 0.05)
        leg_key = f"F{side_tag}" if is_front else f"B{side_tag}"
        creases = LEG_CREASES_FRONT if is_front else LEG_CREASES_BACK
        w_leg_full = chain_weights(p, LEG_CHAINS[leg_key], creases)

        # 4. Continuous leg-vs-torso blend:
        # Free-hanging legs below armpit (z<0.74 front) / groin (z<0.72 back) are 100% pure leg
        # so Chest/Spine_Rear NEVER hold the inner edge of the forearm/shin!
        ax = abs(p.x)
        if is_front:
            low_leg = max(
                1.0 - C.smoothstep(0.62, 0.70, p.z),
                (1.0 - C.smoothstep(0.76, 0.90, p.z)) * C.smoothstep(0.11, 0.175, ax),
            )
            lat_col = C.smoothstep(0.155, 0.295, ax)
            z_col = 1.0 - C.smoothstep(1.18, 1.54, p.z)
            y_col = C.smoothstep(-0.94, -0.74, p.y) * (1.0 - C.smoothstep(-0.30, -0.14, p.y))
            leg_blend = max(low_leg, lat_col * z_col * y_col * (1.0 - 0.50 * C.smoothstep(1.26, 1.52, p.z)))
            mask_y = C.smoothstep(-0.98, -0.84, p.y) * (1.0 - C.smoothstep(-0.22, -0.06, p.y))
            leg_blend *= mask_y * (1.0 - tail_blend)
            # Only Leg_F_1 mixes with Chest in the shoulder collar (above z=0.78)
            upper_lock = C.smoothstep(0.78, 0.92, p.z)
        else:
            low_leg = max(
                1.0 - C.smoothstep(0.62, 0.70, p.z),
                (1.0 - C.smoothstep(0.76, 0.92, p.z)) * C.smoothstep(0.11, 0.175, ax),
            )
            lat_col = C.smoothstep(0.135, 0.285, ax)
            z_col = 1.0 - C.smoothstep(1.18, 1.50, p.z)
            y_col = C.smoothstep(0.40, 0.58, p.y) * (1.0 - C.smoothstep(0.92, 1.08, p.y))
            leg_blend = max(low_leg, lat_col * z_col * y_col * (1.0 - 0.50 * C.smoothstep(1.28, 1.50, p.z)))
            mask_y = C.smoothstep(0.36, 0.50, p.y) * (1.0 - C.smoothstep(1.12, 1.20, p.y))
            leg_blend *= mask_y * (1.0 - tail_blend)
            # Only Leg_B_1 mixes with Spine_Rear in the hip/groin collar (above z=0.78)
            upper_lock = C.smoothstep(0.78, 0.94, p.z)

        if upper_lock > 0.001:
            b1 = f"Leg_{leg_key}_1"
            w_leg = {}
            for k, v in w_leg_full.items():
                w_leg[k] = w_leg.get(k, 0.0) + v * (1.0 - upper_lock)
            w_leg[b1] = w_leg.get(b1, 0.0) + upper_lock
        else:
            w_leg = w_leg_full

        if leg_blend >= 0.999:
            weights[vi] = w_leg
        elif leg_blend <= 0.001:
            weights[vi] = w_torso
        else:
            comb = {}
            for k, v in w_torso.items():
                comb[k] = comb.get(k, 0.0) + v * (1.0 - leg_blend)
            for k, v in w_leg.items():
                comb[k] = comb.get(k, 0.0) + v * leg_blend
            weights[vi] = comb

    # Build mesh adjacency for gentle weight smoothing on mixed transition regions
    adj = [[] for _ in range(n)]
    for e in obj.data.edges:
        a, b = e.vertices[0], e.vertices[1]
        adj[a].append(b)
        adj[b].append(a)

    # 2-pass inverse-distance-weighted (IDW) edge smoothing on the main island:
    # unweighted averaging lets long armor triangles pull short-edge vertices apart
    # (creating artificial weight cliffs at shoulder/axilla/hip seams and sliver edges).
    # Weighting neighbors by 1 / max(dist, 0.5mm) keeps co-located vertices locked while
    # smoothly blending transitions and leaving rigid lower-limb armor intact.
    cur = weights
    for _pass in range(2):
        nxt = list(cur)
        for vi in main_indices:
            w_self = cur[vi]
            if len(w_self) <= 1 and verts[vi].co.z < 0.60:
                continue
            p = verts[vi].co
            valid_nbs = [
                nb
                for nb in adj[vi]
                if cur[nb] is not None
                and not ((p.x >= 0.0) != (verts[nb].co.x >= 0.0) and abs(p.x) > 0.08)
            ]
            if not valid_nbs:
                continue
            nb_weights = []
            wsum = 0.0
            for nb in valid_nbs:
                d = (verts[nb].co - p).length
                wt = 1.0 / max(d, 0.0005)
                nb_weights.append((nb, wt))
                wsum += wt
            if wsum <= 0.0:
                continue
            acc = {k: v * 0.55 for k, v in w_self.items()}
            scale = 0.45 / wsum
            for nb, wt in nb_weights:
                fac = wt * scale
                for k, v in cur[nb].items():
                    acc[k] = acc.get(k, 0.0) + v * fac
            nxt[vi] = acc
        cur = nxt

    # Pin each tiny stray micro-island ENTIRELY to the single main vertex closest to its centroid
    # so micro-triangles move rigidly with their neighboring plate and NEVER rip apart!
    for isl in islands[1:]:
        cen = sum((verts[i].co for i in isl), Vector((0.0, 0.0, 0.0))) / len(isl)
        _, nk, _ = kd_main.find(cen)
        src_w = dict(cur[main_indices[nk]])
        for i in isl:
            cur[i] = dict(src_w)

    return cur


def local_delta_euler_deg(arm_obj, bone_name, rx=0.0, ry=0.0, rz=0.0):
    q_arm = Euler((math.radians(rx), math.radians(ry), math.radians(rz)), "XYZ").to_quaternion()
    r_rest = arm_obj.data.bones[bone_name].matrix_local.to_3x3().normalized().to_quaternion()
    return r_rest.inverted() @ q_arm @ r_rest


def local_loc_armature(arm_obj, bone_name, dx=0.0, dy=0.0, dz=0.0):
    r_rest_inv = arm_obj.data.bones[bone_name].matrix_local.to_3x3().normalized().inverted()
    return r_rest_inv @ Vector((dx, dy, dz))


def bake_all_clips(arm_obj):
    TAU = 2.0 * math.pi

    def Q(bn, rx=0.0, ry=0.0, rz=0.0):
        return (None, local_delta_euler_deg(arm_obj, bn, rx, ry, rz))

    def QL(bn, dx=0.0, dy=0.0, dz=0.0, rx=0.0, ry=0.0, rz=0.0):
        return (
            local_loc_armature(arm_obj, bn, dx, dy, dz),
            local_delta_euler_deg(arm_obj, bn, rx, ry, rz),
        )

    # 1. IDLE (61 frames = 2.0s @ 30fps): breathing, subtle head turn, tail sway, balanced micro-flex
    # Balanced phase-shifted leg breathing removes the old FR cancellation bug so ALL 16 leg joints
    # animate smoothly in [3.4, 5.2] deg geodesic pp while paws stay grounded near Z=0.
    def eval_idle(t):
        a = TAU * t
        s = math.sin(a)
        c = math.cos(a)
        s2 = math.sin(2.0 * a)
        pose = {
            "Spine_Rear": QL("Spine_Rear", dz=0.015 + 0.009 * s, rx=0.7 * s, rz=0.7 * math.sin(a - 0.3)),
            "Spine_Mid":  Q("Spine_Mid",  rx=-1.1 * s, ry=0.5 * c, rz=0.8 * s),
            "Chest":      Q("Chest",      rx=1.3 * math.sin(a - 0.5), rz=0.9 * math.sin(a - 0.6)),
            "Neck_1":     Q("Neck_1",     rx=-1.6 * math.sin(a - 0.4), rz=3.8 * math.sin(a - 0.2)),
            "Neck_2":     Q("Neck_2",     rx=-1.2 * math.sin(a - 0.7), ry=1.5 * s, rz=4.6 * math.sin(a - 0.6)),
            "Head":       Q("Head",       rx=1.8 * s2, ry=2.4 * math.sin(a - 0.5), rz=5.2 * math.sin(a - 0.9)),
            "Tail_1":     Q("Tail_1",     rx=2.5 * s + 2.0,  rz=6.5 * math.sin(a - 0.3)),
            "Tail_2":     Q("Tail_2",     rx=4.0 * math.sin(a - 0.8), rz=10.5 * math.sin(a - 1.0)),
            "Tail_3":     Q("Tail_3",     rx=5.5 * math.sin(a - 1.6), rz=14.5 * math.sin(a - 1.7)),
        }
        for side, ph in [("FL", 0.00), ("FR", 0.50), ("BL", 0.25), ("BR", 0.75)]:
            ms = math.sin(a + ph * TAU)
            if side[0] == "F":
                pose[f"Leg_{side}_1"] = Q(f"Leg_{side}_1", rx=-2.0 * ms)  # 4.0° pp
                pose[f"Leg_{side}_2"] = Q(f"Leg_{side}_2", rx=2.5 * ms)   # 5.0° pp
                pose[f"Leg_{side}_3"] = Q(f"Leg_{side}_3", rx=-2.1 * ms)  # 4.2° pp
                pose[f"Leg_{side}_4"] = Q(f"Leg_{side}_4", rx=1.8 * ms)   # 3.6° pp
            else:
                pose[f"Leg_{side}_1"] = Q(f"Leg_{side}_1", rx=-1.9 * ms)  # 3.8° pp
                pose[f"Leg_{side}_2"] = Q(f"Leg_{side}_2", rx=2.6 * ms)   # 5.2° pp
                pose[f"Leg_{side}_3"] = Q(f"Leg_{side}_3", rx=-2.2 * ms)  # 4.4° pp
                pose[f"Leg_{side}_4"] = Q(f"Leg_{side}_4", rx=1.8 * ms)   # 3.6° pp
        return pose

    # 2. RUN (31 frames = 1.0s @ 30fps): TRUE STAGGERED ROTARY WOLF GALLOP (FL -> FR -> BR -> BL)
    # Smooth C^inf curves on all 4 segments per leg; 2Hz subtle vertical bounce keeps L/R heights
    # symmetric (dz_pp = 0.036m <= 0.060m!) so ALL 4 paws kiss Z=0 cleanly with wide FL<->BL clearance.
    # Foreleg swing uses true canine anatomy: elbow flexes forward (-rx) and carpus folds back (+rx)
    # during forward swing (dY/dt < 0), extending low/straight through stance (dY/dt > 0).
    def eval_run(t):
        a = TAU * t
        pose = {
            "Spine_Rear": QL(
                "Spine_Rear",
                dy=0.012 * math.cos(a),
                dz=0.118 + 0.018 * math.sin(2.0 * a - 0.40),
                rx=3.0 * math.sin(a),
                ry=0.9 * math.sin(a - 0.25),
                rz=1.3 * math.cos(a),
            ),
            "Spine_Mid": Q(
                "Spine_Mid",
                rx=-5.8 * math.sin(a - 0.35),
                ry=-0.8 * math.sin(a - 0.35),
                rz=1.5 * math.cos(a - 0.35),
            ),
            "Chest": Q(
                "Chest",
                rx=3.0 * math.sin(a - 0.70),
                ry=0.7 * math.sin(a - 0.70),
                rz=-1.3 * math.cos(a - 0.70),
            ),
            "Neck_1": Q("Neck_1", rx=4.2 - 3.0 * math.sin(a - 0.90), rz=-1.2 * math.cos(a - 0.85)),
            "Neck_2": Q("Neck_2", rx=-2.4 - 2.2 * math.sin(a - 1.15), rz=-0.8 * math.cos(a - 1.10)),
            "Head":   Q("Head",   rx=-1.8 + 2.0 * math.sin(a - 1.35), ry=-0.9 * math.sin(a - 0.6), rz=-1.2 * math.cos(a - 1.3)),
            "Tail_1": Q("Tail_1", rx=14.0 + 7.5 * math.sin(a - 0.60),  rz=4.0 * math.sin(a - 0.4)),
            "Tail_2": Q("Tail_2", rx=9.0  + 11.5 * math.sin(a - 1.40), rz=6.5 * math.sin(a - 1.1)),
            "Tail_3": Q("Tail_3", rx=5.0  + 15.0 * math.sin(a - 2.20), rz=9.5 * math.sin(a - 1.9)),
        }

        # Staggered rotary gallop footfall order: FL (0.00) -> FR (0.18) -> BR (0.50) -> BL (0.68)
        for side, ph in [("FL", 0.00), ("FR", 0.18)]:
            p = (t - ph) % 1.0
            # Shoulder: -30° forward reach (p=0.00) -> +20° rear drive (p=0.50)
            sh = -5.0 - 25.0 * math.cos(TAU * p)
            # Elbow: +19° loaded stance extension (p=0.25) -> -25° canine forward flexion (p=0.75)
            el = -3.0 + 22.0 * math.cos(TAU * (p - 0.25))
            # Carpus/wrist: -9° springy push-off (p=0.41) -> +37° palmar tuck in forward swing (p=0.91)
            ca = 14.0 - 23.0 * math.cos(TAU * (p - 0.41))
            # Paw: -10° toes-up lift (p=0.56) -> +18° grounded/curled pad
            pw = 4.0 - 14.0 * math.cos(TAU * (p - 0.56))
            pose[f"Leg_{side}_1"] = Q(f"Leg_{side}_1", rx=sh)
            pose[f"Leg_{side}_2"] = Q(f"Leg_{side}_2", rx=el)
            pose[f"Leg_{side}_3"] = Q(f"Leg_{side}_3", rx=ca)
            pose[f"Leg_{side}_4"] = Q(f"Leg_{side}_4", rx=pw)

        for side, ph in [("BR", 0.50), ("BL", 0.68)]:
            p = (t - ph) % 1.0
            # Hip: -28° forward gather under belly (p=0.00) -> +24° rear propulsion (p=0.50)
            hp = -2.0 - 26.0 * math.cos(TAU * p)
            # Stifle/knee: -3° extended drive (p=0.36) -> +35° flexed tuck (p=0.86)
            st = 16.0 - 19.0 * math.cos(TAU * (p - 0.36))
            # Hock/tarsus: +22° open push-off (p=0.30) -> -46° forward hock fold (p=0.80)
            hk = -12.0 + 34.0 * math.cos(TAU * (p - 0.30))
            # Paw: -10° dorsiflexed reach (p=0.06) -> +26° curled plantar push-off/tuck (p=0.56)
            pw = 8.0 - 18.0 * math.cos(TAU * (p - 0.06))
            pose[f"Leg_{side}_1"] = Q(f"Leg_{side}_1", rx=hp)
            pose[f"Leg_{side}_2"] = Q(f"Leg_{side}_2", rx=st)
            pose[f"Leg_{side}_3"] = Q(f"Leg_{side}_3", rx=hk)
            pose[f"Leg_{side}_4"] = Q(f"Leg_{side}_4", rx=pw)
        return pose

    # 3. FLY (41 frames = 1.33s @ 30fps): lifted mid-air staggered rotary bounding gallop (FL->FR->BR->BL)
    # Lifted baseline (dz=0.295m, dz_pp=0.044m <= 0.060m!) clears Z=0 cleanly (mesh minZ >= +0.10m).
    def eval_fly(t):
        a = TAU * t
        pose = {
            "Spine_Rear": QL(
                "Spine_Rear",
                dy=0.012 * math.cos(a),
                dz=0.295 + 0.022 * math.sin(2.0 * a - 0.30),
                rx=-1.5 + 3.2 * math.sin(a),
                ry=0.9 * math.sin(a - 0.25),
                rz=1.3 * math.cos(a),
            ),
            "Spine_Mid": Q(
                "Spine_Mid",
                rx=-5.6 * math.sin(a - 0.35),
                ry=-0.8 * math.sin(a - 0.35),
                rz=1.5 * math.cos(a - 0.35),
            ),
            "Chest": Q(
                "Chest",
                rx=-1.5 + 3.0 * math.sin(a - 0.70),
                ry=0.7 * math.sin(a - 0.70),
                rz=-1.3 * math.cos(a - 0.70),
            ),
            "Neck_1": Q("Neck_1", rx=2.5 - 3.2 * math.sin(a - 0.90), rz=1.6 * math.sin(a - 0.6)),
            "Neck_2": Q("Neck_2", rx=-2.0 - 2.4 * math.sin(a - 1.20), rz=1.8 * math.sin(a - 1.0)),
            "Head":   Q("Head",   rx=-1.5 + 2.2 * math.sin(a - 1.45), ry=1.4 * math.sin(a - 0.8), rz=1.5 * math.sin(a - 1.2)),
            "Tail_1": Q("Tail_1", rx=20.0 + 9.0 * math.sin(a - 0.55), rz=5.5 * math.sin(a - 0.4)),
            "Tail_2": Q("Tail_2", rx=10.0 + 13.0 * math.sin(a - 1.35), rz=8.5 * math.sin(a - 1.1)),
            "Tail_3": Q("Tail_3", rx=6.0  + 17.0 * math.sin(a - 2.15), rz=12.0 * math.sin(a - 1.9)),
        }

        # Staggered rotary aerial gallop: FL (0.00) -> FR (0.18) -> BR (0.50) -> BL (0.68)
        for side, ph in [("FL", 0.00), ("FR", 0.18)]:
            p = (t - ph) % 1.0
            sh = -2.0 - 26.0 * math.cos(TAU * p)
            el = -2.0 + 23.0 * math.cos(TAU * (p - 0.25))
            ca = 17.0 - 24.0 * math.cos(TAU * (p - 0.41))
            pw = 6.0 - 15.0 * math.cos(TAU * (p - 0.56))
            pose[f"Leg_{side}_1"] = Q(f"Leg_{side}_1", rx=sh)
            pose[f"Leg_{side}_2"] = Q(f"Leg_{side}_2", rx=el)
            pose[f"Leg_{side}_3"] = Q(f"Leg_{side}_3", rx=ca)
            pose[f"Leg_{side}_4"] = Q(f"Leg_{side}_4", rx=pw)

        for side, ph in [("BR", 0.50), ("BL", 0.68)]:
            p = (t - ph) % 1.0
            hp = 2.0 - 26.0 * math.cos(TAU * p)
            st = 14.0 - 19.0 * math.cos(TAU * (p - 0.36))
            hk = -8.0 + 34.0 * math.cos(TAU * (p - 0.30))
            pw = 10.0 - 17.0 * math.cos(TAU * (p - 0.06))
            pose[f"Leg_{side}_1"] = Q(f"Leg_{side}_1", rx=hp)
            pose[f"Leg_{side}_2"] = Q(f"Leg_{side}_2", rx=st)
            pose[f"Leg_{side}_3"] = Q(f"Leg_{side}_3", rx=hk)
            pose[f"Leg_{side}_4"] = Q(f"Leg_{side}_4", rx=pw)
        return pose

    C.bake_action(arm_obj, "Idle", 1, 61, eval_idle)
    C.bake_action(arm_obj, "Run",  1, 31, eval_run)
    C.bake_action(arm_obj, "Fly",  1, 41, eval_fly)


def measure_paw_trajectories_and_dz(obj, arm_obj):
    report = {}
    deps = bpy.context.evaluated_depsgraph_get()
    for aname, f0, f1 in C.CLIP_SPECS:
        arm_obj.animation_data.action = bpy.data.actions[aname]
        zs_spine = []
        min_mesh_z = 1e9
        paw_z = {s: [] for s in ["FL", "FR", "BL", "BR"]}
        paw_y = {s: [] for s in ["FL", "FR", "BL", "BR"]}
        for f in range(f0, f1 + 1):
            bpy.context.scene.frame_set(f)
            bpy.context.view_layer.update()
            zs_spine.append((arm_obj.matrix_world @ arm_obj.pose.bones["Spine_Rear"].head).z)
            for s in ["FL", "FR", "BL", "BR"]:
                pt = arm_obj.matrix_world @ arm_obj.pose.bones[f"Leg_{s}_4"].tail
                paw_z[s].append(pt.z)
                paw_y[s].append(pt.y)
            if (f - f0) % 3 == 0:
                ev = obj.evaluated_get(deps)
                me = ev.to_mesh()
                mz = min(v.co.z for v in me.vertices)
                if mz < min_mesh_z:
                    min_mesh_z = mz
                ev.to_mesh_clear()
        report[aname] = {
            "spine_dz_pp": round(max(zs_spine) - min(zs_spine), 4),
            "min_mesh_z": round(min_mesh_z, 3),
            "paw_z_range": {s: (round(min(paw_z[s]), 3), round(max(paw_z[s]), 3)) for s in ["FL", "FR", "BL", "BR"]},
            "paw_y_range": {s: (round(min(paw_y[s]), 3), round(max(paw_y[s]), 3)) for s in ["FL", "FR", "BL", "BR"]},
        }
    return report


def render_detailed_qa_sheet(obj, arm_obj, out_png):
    from PIL import Image, ImageDraw
    orig_mat = obj.data.materials[0]
    C.apply_render_textures_for_qa(obj, MOUNT_ID)

    scene = bpy.context.scene
    scene.render.engine = "BLENDER_WORKBENCH"
    tw, th = 600, 420
    scene.render.resolution_x = tw
    scene.render.resolution_y = th
    scene.render.image_settings.file_format = "PNG"
    scene.display.shading.light = "STUDIO"
    scene.display.shading.color_type = "TEXTURE"
    scene.display.shading.background_type = "WORLD"
    world = bpy.data.worlds.new("QAWorld")
    scene.world = world
    world.color = (0.09, 0.10, 0.13)

    (x0, x1), (y0, y1), (z0, z1) = C.detect_mesh_bounds(obj)
    cy = 0.5 * (y0 + y1)
    cz = 0.5 * (z0 + z1) + 0.08
    ortho = max((y1 - y0), (z1 - z0) * (tw / th)) * 1.24

    cam_data = bpy.data.cameras.new("QACam")
    cam_data.type = "ORTHO"
    cam_data.ortho_scale = ortho
    cam_obj = bpy.data.objects.new("QACam", cam_data)
    scene.collection.objects.link(cam_obj)
    cam_obj.location = (x1 + 8.0, cy, cz)
    cam_obj.rotation_euler = (Vector((0.0, cy, cz)) - cam_obj.location).to_track_quat("-Z", "Y").to_euler()
    scene.camera = cam_obj

    frames_info = [
        ("Idle f1 (rest + rig)",    "Idle", 1,  True),
        ("Idle f31 (breath/turn)",  "Idle", 31, True),
        ("Run f1 (t=0.00 FL str)",  "Run",  1,  True),
        ("Run f6 (t=0.17 FR/load)", "Run",  6,  True),
        ("Run f11 (t=0.33 bound)",  "Run",  11, True),
        ("Run f16 (t=0.50 BR str)", "Run",  16, True),
        ("Run f21 (t=0.67 FL tck)", "Run",  21, True),
        ("Run f26 (t=0.83 gather)", "Run",  26, True),
        ("Fly f11 (mid-air ext)",   "Fly",  11, True),
        ("Fly f26 (mid-air tuck)",  "Fly",  26, True),
    ]

    tiles = []
    for label, action_name, frame, draw_bones in frames_info:
        arm_obj.animation_data.action = bpy.data.actions[action_name]
        scene.frame_set(frame)
        bpy.context.view_layer.update()
        tmp_p = os.path.join(tempfile.gettempdir(), f"_qa_tile_{MOUNT_ID}.png")
        scene.render.filepath = tmp_p
        bpy.ops.render.render(write_still=True)
        im = Image.open(tmp_p).convert("RGBA")
        d = ImageDraw.Draw(im)
        world_w = ortho
        world_h = ortho * (th / tw)
        def proj(pt):
            px = tw * 0.5 + (pt.y - cy) / world_w * tw
            py = th * 0.5 - (pt.z - cz) / world_h * th
            return (px, py)
        g0 = proj(Vector((0.0, cy - world_w * 0.5, 0.0)))
        g1 = proj(Vector((0.0, cy + world_w * 0.5, 0.0)))
        d.line([g0, g1], fill=(155, 175, 200, 145), width=1)
        if draw_bones:
            order = sorted(
                arm_obj.pose.bones,
                key=lambda pb: (0 if "R_" in pb.name else (2 if "L_" in pb.name else 1))
            )
            for pb in order:
                if pb.name == "Root":
                    continue
                p0 = proj(arm_obj.matrix_world @ pb.head)
                p1 = proj(arm_obj.matrix_world @ pb.tail)
                col = (255, 215, 80, 235)
                if "FL" in pb.name:   col = (60, 240, 255, 255)
                elif "FR" in pb.name: col = (40, 130, 210, 175)
                elif "BL" in pb.name: col = (105, 255, 145, 255)
                elif "BR" in pb.name: col = (55, 160, 85, 175)
                elif "Tail" in pb.name: col = (230, 135, 255, 235)
                d.line([p0, p1], fill=col, width=3)
                d.ellipse([p0[0]-4, p0[1]-4, p0[0]+4, p0[1]+4], fill=(255, 255, 255, 255), outline=col)
                d.ellipse([p1[0]-3, p1[1]-3, p1[0]+3, p1[1]+3], fill=col)
        d.rectangle([0, 0, tw, 24], fill=(12, 14, 20, 220))
        d.text((8, 6), f"{MOUNT_ID} | {label}", fill=(245, 215, 140, 255))
        tiles.append(im)
        try:
            os.remove(tmp_p)
        except OSError:
            pass

    cols, rows = 2, 5
    sheet = Image.new("RGBA", (cols * tw, rows * th + 28), (12, 14, 20, 255))
    for i, t in enumerate(tiles):
        sheet.paste(t, ((i % cols) * tw, (i // cols) * th))
    dl = ImageDraw.Draw(sheet)
    dl.text(
        (14, rows * th + 7),
        "COLORS: Cyan=FL(near)  Blue=FR(far)  BrightGreen=BL(near)  DarkGreen=BR(far)  Gold=Spine/Neck/Head  Magenta=Tail  |  Nose=-Y (left)  Gray line=Z=0",
        fill=(210, 220, 235, 255),
    )
    os.makedirs(os.path.dirname(out_png), exist_ok=True)
    sheet.save(out_png)

    obj.data.materials[0] = orig_mat
    scene.world = None
    bpy.data.worlds.remove(world)
    bpy.data.objects.remove(cam_obj, do_unlink=True)
    bpy.data.cameras.remove(cam_data, do_unlink=True)


def main():
    obj = C.load_clean_mesh(SRC_FBX, MAT_NAME)
    arm_obj = build_aligned_armature("Armature", BONE_SPECS)

    weights = compute_lupine_weights(obj)
    C.normalize_and_apply_weights(obj, arm_obj, BONE_NAMES, weights, fallback_bone="Spine_Mid")

    bake_all_clips(arm_obj)

    val = C.validate_exported_rig(obj, arm_obj)
    kin = measure_paw_trajectories_and_dz(obj, arm_obj)
    max_groups = max(len(v.groups) for v in obj.data.vertices)
    print("\n=== VALIDATION ===")
    print("Rig stats:", json.dumps(val))
    print("Max bone influences per vert:", max_groups)
    print("Kinematics:", json.dumps(kin, indent=2))
    print("Bones:", len(BONE_NAMES), BONE_NAMES)

    # Confirm 0 tail leakage onto lower/mid legs
    tail_leak = 0
    for v in obj.data.vertices:
        if v.co.y < 0.85 and v.co.z < 1.05:
            for g in v.groups:
                if obj.vertex_groups[g.group].name.startswith("Tail_"):
                    tail_leak += 1
                    break
    print(f"Tail leakage onto legs/thighs (y<0.85, z<1.05): {tail_leak}")

    # Print worst edges > 2.5x if any
    edge_pairs = [(e.vertices[0], e.vertices[1]) for e in obj.data.edges]
    rest_len = [(obj.data.vertices[a].co - obj.data.vertices[b].co).length for a, b in edge_pairs]
    deps = bpy.context.evaluated_depsgraph_get()
    top = []
    for aname, f0, f1 in C.CLIP_SPECS:
        arm_obj.animation_data.action = bpy.data.actions[aname]
        step = max(1, (f1 - f0) // 6)
        for f in range(f0, f1 + 1, step):
            bpy.context.scene.frame_set(f)
            bpy.context.view_layer.update()
            ev = obj.evaluated_get(deps)
            me = ev.to_mesh()
            for (a, b), rl in zip(edge_pairs, rest_len):
                if rl < 0.015:
                    continue
                dl = (me.vertices[a].co - me.vertices[b].co).length
                ratio = dl / rl
                if ratio > 2.4:
                    top.append((ratio, aname, f, a, b, rl, dl, tuple(round(c, 3) for c in obj.data.vertices[a].co)))
            ev.to_mesh_clear()
    top.sort(reverse=True)
    print(f"Edges > 2.4x: {len(top)}")
    for item in top[:10]:
        print(" ", f"{item[0]:.2f}x", item[1], f"f{item[2]}", f"{item[3]}-{item[4]}", f"{item[5]:.3f}->{item[6]:.3f}", item[7])

    print("\n=== JOINT COORDS ===")
    for bn, pn, h, t in BONE_SPECS:
        print(f"  {bn:11s} parent={str(pn):10s} head={h} tail={t} len={(Vector(t)-Vector(h)).length:.3f}")

    # Strip orphan source image stubs so exported FBX has 0 image refs and 0 packed textures
    for im in list(bpy.data.images):
        bpy.data.images.remove(im, do_unlink=True)
    obj.data.materials[0].use_nodes = False
    C.export_mount_fbx(obj, arm_obj, OUT_FBX)
    print(f"\nEXPORTED {OUT_FBX} ({os.path.getsize(OUT_FBX)} bytes)")

    render_detailed_qa_sheet(obj, arm_obj, OUT_QA)
    print(f"SAVED QA {OUT_QA} ({os.path.getsize(OUT_QA)} bytes)")


if __name__ == "__main__":
    main()
