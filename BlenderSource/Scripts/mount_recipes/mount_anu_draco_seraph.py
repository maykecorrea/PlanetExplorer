import json
import math
import os
import sys
import tempfile
import bpy
from mathutils import Matrix, Quaternion, Vector
from mathutils.kdtree import KDTree

_SCRIPTS_DIR = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
if _SCRIPTS_DIR not in sys.path:
    sys.path.insert(0, _SCRIPTS_DIR)
_REPO_ROOT = os.path.dirname(os.path.dirname(_SCRIPTS_DIR))
import mount_anat_common as C

MOUNT_ID = "mount_anu_draco_seraph"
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
QA_PNG = os.environ.get(
    "MOUNT_QA_PNG",
    os.path.join(
        os.environ.get("MOUNT_QA_DIR", os.path.join(tempfile.gettempdir(), "mounts_qa")),
        f"{MOUNT_ID}_qa.png",
    ),
)

# Real 36-bone anatomical joint orb/pivot centers measured on clean static source FBX.
# Coordinate convention (matches existing FBX / Unity axis_forward='-Z', axis_up='Y'):
#   Forward = -Y, Backward = +Y, Left = +X, Right = -X, Up = +Z, X_MID = 0.000
J = {
    # Axial spine, neck, head (7 bones including Root)
    "root_h":      Vector((0.000,  0.000, 0.000)),
    "root_t":      Vector((0.000,  0.000, 1.000)),
    "spine_rear":  Vector((0.000,  0.004, 1.078)),
    "spine_mid":   Vector((0.000, -0.441, 1.113)),
    "chest":       Vector((0.000, -0.822, 1.167)),
    "neck_1":      Vector((0.000, -1.248, 1.460)),
    "neck_2":      Vector((0.000, -1.440, 1.709)),
    "head":        Vector((0.000, -1.556, 1.998)),  # atlas
    "head_tip":    Vector((0.000, -2.063, 1.911)),  # snout

    # 5-segment tail (floating Ring 1 at Y~1.067 on Tail_3; Ring 2 at Y~1.378 on Tail_4)
    "tail_1":      Vector((0.000,  0.311, 0.848)),
    "tail_2":      Vector((0.000,  0.592, 0.539)),
    "tail_3":      Vector((0.000,  0.894, 0.349)),
    "tail_4":      Vector((0.000,  1.254, 0.251)),
    "tail_5":      Vector((0.000,  1.633, 0.258)),
    "tail_tip":    Vector((0.000,  1.976, 0.373)),

    # Front leg (FL +X; FR mirrors X -> -X): shoulder -> elbow -> wrist -> fetlock -> toe claws
    "fl_1":        Vector((0.455, -1.235, 1.130)),
    "fl_2":        Vector((0.440, -1.060, 0.682)),
    "fl_3":        Vector((0.410, -1.262, 0.195)),
    "fl_4":        Vector((0.402, -1.386, 0.107)),
    "fl_tip":      Vector((0.479, -1.625, 0.035)),

    # Hind leg (BL +X; BR mirrors X -> -X): hip -> stifle -> hock -> fetlock -> toe claws
    "bl_1":        Vector((0.311, -0.180, 1.040)),
    "bl_2":        Vector((0.340, -0.357, 0.650)),
    "bl_3":        Vector((0.330, -0.066, 0.366)),
    "bl_4":        Vector((0.373, -0.170, 0.139)),
    "bl_tip":      Vector((0.446, -0.341, 0.035)),

    # Wing gold mechanical spar (WL +X; WR mirrors X -> -X): scapula -> elbow -> wrist -> hinge2 -> leading tip
    "w_1":         Vector((0.395, -0.648, 1.395)),
    "w_2":         Vector((0.631, -0.752, 1.914)),
    "w_3":         Vector((0.912, -0.932, 2.382)),
    "w_4":         Vector((1.347, -0.361, 2.171)),
    "w_tip":       Vector((1.636,  0.020, 1.693)),
}


def mir(v):
    return Vector((-v.x, v.y, v.z))


def build_bone_specs():
    return [
        # Axial (12 bones)
        ("Root",       None,         J["root_h"],     J["root_t"]),
        ("Spine_Rear", "Root",       J["spine_rear"], J["spine_mid"]),
        ("Spine_Mid",  "Spine_Rear", J["spine_mid"],  J["chest"]),
        ("Chest",      "Spine_Mid",  J["chest"],      J["neck_1"]),
        ("Neck_1",     "Chest",      J["neck_1"],     J["neck_2"]),
        ("Neck_2",     "Neck_1",     J["neck_2"],     J["head"]),
        ("Head",       "Neck_2",     J["head"],       J["head_tip"]),

        ("Tail_1",     "Spine_Rear", J["tail_1"],     J["tail_2"]),
        ("Tail_2",     "Tail_1",     J["tail_2"],     J["tail_3"]),
        ("Tail_3",     "Tail_2",     J["tail_3"],     J["tail_4"]),
        ("Tail_4",     "Tail_3",     J["tail_4"],     J["tail_5"]),
        ("Tail_5",     "Tail_4",     J["tail_5"],     J["tail_tip"]),

        # 4x4-segment Digitigrade Legs (16 bones)
        ("Leg_FL_1",   "Chest",      J["fl_1"],       J["fl_2"]),
        ("Leg_FL_2",   "Leg_FL_1",   J["fl_2"],       J["fl_3"]),
        ("Leg_FL_3",   "Leg_FL_2",   J["fl_3"],       J["fl_4"]),
        ("Leg_FL_4",   "Leg_FL_3",   J["fl_4"],       J["fl_tip"]),

        ("Leg_FR_1",   "Chest",      mir(J["fl_1"]),  mir(J["fl_2"])),
        ("Leg_FR_2",   "Leg_FR_1",   mir(J["fl_2"]),  mir(J["fl_3"])),
        ("Leg_FR_3",   "Leg_FR_2",   mir(J["fl_3"]),  mir(J["fl_4"])),
        ("Leg_FR_4",   "Leg_FR_3",   mir(J["fl_4"]),  mir(J["fl_tip"])),

        ("Leg_BL_1",   "Spine_Rear", J["bl_1"],       J["bl_2"]),
        ("Leg_BL_2",   "Leg_BL_1",   J["bl_2"],       J["bl_3"]),
        ("Leg_BL_3",   "Leg_BL_2",   J["bl_3"],       J["bl_4"]),
        ("Leg_BL_4",   "Leg_BL_3",   J["bl_4"],       J["bl_tip"]),

        ("Leg_BR_1",   "Spine_Rear", mir(J["bl_1"]),  mir(J["bl_2"])),
        ("Leg_BR_2",   "Leg_BR_1",   mir(J["bl_2"]),  mir(J["bl_3"])),
        ("Leg_BR_3",   "Leg_BR_2",   mir(J["bl_3"]),  mir(J["bl_4"])),
        ("Leg_BR_4",   "Leg_BR_3",   mir(J["bl_4"]),  mir(J["bl_tip"])),

        # 2x4-segment Articulated Wings (8 bones)
        ("Wing_L_1",   "Chest",      J["w_1"],        J["w_2"]),
        ("Wing_L_2",   "Wing_L_1",   J["w_2"],        J["w_3"]),
        ("Wing_L_3",   "Wing_L_2",   J["w_3"],        J["w_4"]),
        ("Wing_L_4",   "Wing_L_3",   J["w_4"],        J["w_tip"]),

        ("Wing_R_1",   "Chest",      mir(J["w_1"]),   mir(J["w_2"])),
        ("Wing_R_2",   "Wing_R_1",   mir(J["w_2"]),   mir(J["w_3"])),
        ("Wing_R_3",   "Wing_R_2",   mir(J["w_3"]),   mir(J["w_4"])),
        ("Wing_R_4",   "Wing_R_3",   mir(J["w_4"]),   mir(J["w_tip"])),
    ]


def wendland_c2(r):
    """Compact-support Wendland C2 radial kernel for r >= 0."""
    if r >= 1.0:
        return 0.0
    q = 1.0 - r
    return (q * q * q * q) * (4.0 * r + 1.0)


def capsule_weights(p, segs, power=3.4, eps=0.055):
    """Smooth inverse-distance capsule weights across (bone_name, head, tail, radius_bias)."""
    raw = {}
    for bn, a, b, bias in segs:
        d, _ = C.point_to_segment_dist(p, a, b)
        de = max(eps, d * bias)
        raw[bn] = 1.0 / (de ** power)
    s = sum(raw.values())
    if s <= 1e-12:
        return {segs[0][0]: 1.0}
    return {k: v / s for k, v in raw.items()}


def wing_spar_weights(p, wing_segs):
    """
    Smooth bone-projected arc-length skinning along the 4-segment wing spar.
    Projects p onto Wing_1..4, computes a C-infinity softmin-blended normalized spar coordinate s,
    and blends neighboring segments with Wendland C2 kernels + subtle capsule proximity so hanging
    secondary/primary feathers fan smoothly with zero X-band cuts and zero vertical seams.
    """
    seg_lens = [(b - a).length for _, a, b, _ in wing_segs]
    total_len = max(1e-6, sum(seg_lens))
    cum = [0.0]
    for sl in seg_lens:
        cum.append(cum[-1] + sl / total_len)

    # Softmin over squared distances to each spar segment produces smooth arc-length s_eff
    dists = []
    s_locals = []
    for i, (bn, a, b, bias) in enumerate(wing_segs):
        d, t_seg = C.point_to_segment_dist(p, a, b)
        dists.append(d * bias)
        s_locals.append(cum[i] + t_seg * (cum[i + 1] - cum[i]))

    # Smooth distance weighting keeps hanging feathers anchored to their true spar section
    d_min = min(dists)
    sigma = 0.24
    sw_num = 0.0
    sw_den = 0.0
    for d, sl in zip(dists, s_locals):
        rel = (d - d_min) / sigma
        wt = math.exp(-0.5 * rel * rel)
        sw_num += wt * sl
        sw_den += wt
    s_eff = sw_num / max(1e-9, sw_den)

    # Evaluate overlapping compact Wendland C2 basis centered on each wing segment midpoint
    raw = {}
    for i, (bn, _, _, _) in enumerate(wing_segs):
        s_mid = 0.5 * (cum[i] + cum[i + 1])
        half_w = 0.5 * (cum[i + 1] - cum[i])
        # Support radius ~1.65x segment length ensures generous C2 overlap across elbow/wrist/hinge2
        support = max(0.28, half_w * 3.30)
        k_arc = wendland_c2(abs(s_eff - s_mid) / support)
        # Subtle closeness reinforcement avoids distant feather tips losing distal bias
        k_cap = 1.0 / (max(0.11, dists[i]) ** 1.15)
        raw[bn] = (k_arc * 0.85 + 0.02) * k_cap

    s_sum = sum(raw.values())
    if s_sum <= 1e-12:
        return {wing_segs[0][0]: 1.0}
    return {k: v / s_sum for k, v in raw.items()}


def eval_point_weights(p, seg_map):
    """
    Fully C1-continuous anatomical skinning with zero hard cutoff cliffs:
      - Strict L/R separation for wings and legs (zero cross-midline pull).
      - Zero wing bleed onto FL shoulder/elbow cyan feather fin or BL hip.
      - Bone-projected Wendland C2 arc-length blending along Wing_1..4.
      - Smooth capsule blends across Spine/Neck/Head, Tail_1..5, and 4x4 digitigrade legs.
    """
    ax = abs(p.x)
    suf = "L" if p.x >= 0.0 else "R"

    # 1. Core axial chain (smoothly symmetric across x=0)
    core_segs = [
        ("Spine_Rear", seg_map["Spine_Rear"][0], seg_map["Spine_Rear"][1], 1.00),
        ("Spine_Mid",  seg_map["Spine_Mid"][0],  seg_map["Spine_Mid"][1],  1.00),
        ("Chest",      seg_map["Chest"][0],      seg_map["Chest"][1],      0.94),
        ("Neck_1",     seg_map["Neck_1"][0],     seg_map["Neck_1"][1],     0.98),
        ("Neck_2",     seg_map["Neck_2"][0],     seg_map["Neck_2"][1],     0.95),
        ("Head",       seg_map["Head"][0],       seg_map["Head"][1],       0.88),
        ("Tail_1",     seg_map["Tail_1"][0],     seg_map["Tail_1"][1],     0.98),
        ("Tail_2",     seg_map["Tail_2"][0],     seg_map["Tail_2"][1],     0.98),
        ("Tail_3",     seg_map["Tail_3"][0],     seg_map["Tail_3"][1],     0.94),
        ("Tail_4",     seg_map["Tail_4"][0],     seg_map["Tail_4"][1],     0.94),
        ("Tail_5",     seg_map["Tail_5"][0],     seg_map["Tail_5"][1],     0.92),
    ]
    w_core = {}
    for bn, a, b, bias in core_segs:
        d, _ = C.point_to_segment_dist(p, a, b)
        if bn.startswith("Tail_"):
            # Smooth handoff starting behind hip (Tail_1 head is at y=0.311)
            if bn == "Tail_1":
                gate = C.smoothstep(0.06, 0.28, p.y)
            elif bn == "Tail_2":
                gate = C.smoothstep(0.32, 0.56, p.y)
            elif bn == "Tail_3":
                gate = C.smoothstep(0.64, 0.86, p.y)
            elif bn == "Tail_4":
                gate = C.smoothstep(0.98, 1.22, p.y)
            else:
                gate = C.smoothstep(1.36, 1.58, p.y)
        elif bn == "Head":
            gate = C.smoothstep(1.70, 1.92, p.z) * C.smoothstep(-1.26, -1.52, p.y)
        elif bn == "Neck_2":
            gate = C.smoothstep(1.48, 1.66, p.z) * C.smoothstep(-1.12, -1.36, p.y)
        elif bn == "Neck_1":
            gate = C.smoothstep(1.18, 1.38, p.z) * C.smoothstep(-0.92, -1.16, p.y)
        elif bn == "Spine_Rear":
            # Gently yield to Tail_1..5 behind pelvis AND stay clear of front armpit (eliminates top-4 cliff!)
            gate = (1.0 - 0.85 * C.smoothstep(0.20, 0.55, p.y)) * C.smoothstep(-0.78, -0.45, p.y)
        else:
            gate = 1.0
        if gate <= 1e-4:
            continue
        p_exp = 3.5 if not bn.startswith("Tail_") else 3.8
        w_core[bn] = gate / (max(0.062, d * bias) ** p_exp)
    s_core = sum(w_core.values())
    if s_core <= 1e-12:
        w_core = {"Chest": 1.0}
    else:
        w_core = {k: v / s_core for k, v in w_core.items()}

    # Pure tail guard (continuous C1 scalar, NO hard z-cutoff cliff!)
    tail_guard = C.smoothstep(0.10, 0.34, p.y) * (1.0 - C.smoothstep(0.36, 0.62, ax))

    # 2. Wing membership mask (strictly clear of FL elbow fin |x|<=0.59, z<=1.15 and BL hip |x|<=0.44, z<=1.20)
    wing_segs = [
        (f"Wing_{suf}_1", seg_map[f"Wing_{suf}_1"][0], seg_map[f"Wing_{suf}_1"][1], 1.00),
        (f"Wing_{suf}_2", seg_map[f"Wing_{suf}_2"][0], seg_map[f"Wing_{suf}_2"][1], 0.98),
        (f"Wing_{suf}_3", seg_map[f"Wing_{suf}_3"][0], seg_map[f"Wing_{suf}_3"][1], 0.95),
        (f"Wing_{suf}_4", seg_map[f"Wing_{suf}_4"][0], seg_map[f"Wing_{suf}_4"][1], 0.92),
    ]
    out_x = C.smoothstep(0.62, 0.72, ax)
    wing_x_inner = C.smoothstep(0.36, 0.54, ax)
    wing_z_inner = C.smoothstep(1.22, 1.42, p.z)
    # Past |x|=0.65 NO leg/tail geometry exists; keep outer wingtips down to z=0.68 purely 100% wing!
    wing_z_outer = C.smoothstep(0.45, 0.60, p.z)
    wing_z = wing_z_inner * (1.0 - out_x) + wing_z_outer * out_x
    wing_y = C.smoothstep(-0.98, -0.78, p.y) * (1.0 - out_x) + C.smoothstep(-1.14, -0.96, p.y) * out_x
    outer_wing = out_x * wing_z_outer
    wing_mask = max(outer_wing, wing_x_inner * wing_z * wing_y)
    # Keep lower/mid tail completely clear of wing pull (smoothly fades out above z=1.12..1.38)
    wing_mask *= (1.0 - tail_guard * (1.0 - C.smoothstep(1.12, 1.38, p.z)))
    # Exclude head/neck crest near midline (y < -1.05, |x| < 0.36)
    head_guard = C.smoothstep(1.48, 1.72, p.z) * C.smoothstep(-0.98, -1.24, p.y) * (1.0 - C.smoothstep(0.30, 0.46, ax))
    wing_mask *= (1.0 - head_guard)

    w_wing = wing_spar_weights(p, wing_segs) if wing_mask > 1e-4 else {}

    # 3. Strict L/R 4x4 Leg membership (NO hard leg_mask=1.0 jump, NO hard w_f_ratio jump!)
    # Torso keel/belly bottom sits at z >= 0.597; below z=0.52 even innermost front claws (|x|>=0.121)
    # are pure limb geometry and must receive 100% leg weight (0% Chest/Spine pull during Fly tuck!).
    low_claw = 1.0 - C.smoothstep(0.44, 0.56, p.z)
    leg_side_fade = C.smoothstep(0.02, 0.08, ax) * low_claw + C.smoothstep(0.06, 0.20, ax) * (1.0 - low_claw)
    leg_z_fade = 1.0 - C.smoothstep(1.06, 1.24, p.z)
    leg_y_tail = 1.0 - C.smoothstep(0.04, 0.24, p.y)

    front_segs = [
        (f"Leg_F{suf}_1", seg_map[f"Leg_F{suf}_1"][0], seg_map[f"Leg_F{suf}_1"][1], 1.00),
        (f"Leg_F{suf}_2", seg_map[f"Leg_F{suf}_2"][0], seg_map[f"Leg_F{suf}_2"][1], 0.98),
        (f"Leg_F{suf}_3", seg_map[f"Leg_F{suf}_3"][0], seg_map[f"Leg_F{suf}_3"][1], 0.90),
        (f"Leg_F{suf}_4", seg_map[f"Leg_F{suf}_4"][0], seg_map[f"Leg_F{suf}_4"][1], 0.86),
    ]
    hind_segs = [
        (f"Leg_B{suf}_1", seg_map[f"Leg_B{suf}_1"][0], seg_map[f"Leg_B{suf}_1"][1], 1.00),
        (f"Leg_B{suf}_2", seg_map[f"Leg_B{suf}_2"][0], seg_map[f"Leg_B{suf}_2"][1], 0.98),
        (f"Leg_B{suf}_3", seg_map[f"Leg_B{suf}_3"][0], seg_map[f"Leg_B{suf}_3"][1], 0.90),
        (f"Leg_B{suf}_4", seg_map[f"Leg_B{suf}_4"][0], seg_map[f"Leg_B{suf}_4"][1], 0.86),
    ]

    d_front = min(C.point_to_segment_dist(p, a, b)[0] for _, a, b, _ in front_segs)
    d_hind = min(C.point_to_segment_dist(p, a, b)[0] for _, a, b, _ in hind_segs)
    d_torso = min(
        C.point_to_segment_dist(p, seg_map["Spine_Rear"][0], seg_map["Spine_Rear"][1])[0],
        C.point_to_segment_dist(p, seg_map["Spine_Mid"][0], seg_map["Spine_Mid"][1])[0],
        C.point_to_segment_dist(p, seg_map["Chest"][0], seg_map["Chest"][1])[0],
    )
    d_leg_min = min(d_front, d_hind)

    # Free lower limbs smoothly hit 1.0 below z=0.56 (belly/keel bottom is z=0.597!);
    # wide C1 shoulder/hip blend (0.56..0.86) removes high-tension crease stretch during Fly tuck.
    free_limb = (1.0 - C.smoothstep(0.56, 0.86, p.z)) * (
        C.smoothstep(0.02, 0.08, ax) * low_claw + C.smoothstep(0.08, 0.22, ax) * (1.0 - low_claw)
    )
    d_gate = 1.0 - C.smoothstep(0.24, 0.48, d_leg_min)
    lat_boost = C.smoothstep(0.18, 0.38, ax)
    socket_blend = C.smoothstep(-0.14, 0.16, d_torso - d_leg_min) * lat_boost * d_gate

    leg_mask = (
        max(free_limb, socket_blend)
        * leg_side_fade
        * leg_z_fade
        * leg_y_tail
        * (1.0 - tail_guard)
        * (1.0 - wing_mask)
    )

    # Smooth C1 front/hind split across the empty valley around y=-0.65 (no hard step!)
    w_f_ratio = 1.0 - C.smoothstep(-0.84, -0.48, p.y)

    w_leg = {}
    if leg_mask > 1e-4:
        # Tighter exponent on distal ankle/fetlock/toe zone for crisp claw articulation
        distal_t = 1.0 - C.smoothstep(0.14, 0.42, p.z)
        p_exp = 3.3 + 0.8 * distal_t
        eps = 0.058 - 0.015 * distal_t
        # Restrict socket/ribcage blends strictly to upper Leg_*_1, and distal Leg_*_3/4 strictly below z=0.54
        # so top-4 vertex-group truncation NEVER creates cliffs between torso and lower limb segments!
        mid_allow = min(1.0, (1.0 - C.smoothstep(0.46, 0.62, p.z)) + C.smoothstep(0.68, 0.94, leg_mask))
        dist_allow = 1.0 - C.smoothstep(0.42, 0.54, p.z)
        def _gated_leg_capsule(segs):
            raw = {}
            for idx_s, (bn, a, b, bias) in enumerate(segs):
                d, _ = C.point_to_segment_dist(p, a, b)
                de = max(eps, d * bias)
                if idx_s == 0:
                    g = 1.0
                elif idx_s == 1:
                    g = mid_allow
                else:
                    g = dist_allow
                if g > 1e-4:
                    raw[bn] = g / (de ** p_exp)
            s = sum(raw.values())
            return {k: v / s for k, v in raw.items()} if s > 1e-12 else {segs[0][0]: 1.0}
        wf = _gated_leg_capsule(front_segs) if w_f_ratio > 1e-4 else {}
        wh = _gated_leg_capsule(hind_segs) if (1.0 - w_f_ratio) > 1e-4 else {}
        for k, v in wf.items():
            w_leg[k] = w_leg.get(k, 0.0) + v * w_f_ratio
        for k, v in wh.items():
            w_leg[k] = w_leg.get(k, 0.0) + v * (1.0 - w_f_ratio)

    # Guarantee wing_mask + leg_mask <= 1.0 smoothly (since leg_mask has factor (1 - wing_mask))
    core_share = max(0.0, 1.0 - wing_mask - leg_mask)
    out = {}
    for k, v in w_core.items():
        out[k] = out.get(k, 0.0) + v * core_share
    for k, v in w_wing.items():
        out[k] = out.get(k, 0.0) + v * wing_mask
    for k, v in w_leg.items():
        out[k] = out.get(k, 0.0) + v * leg_mask

    total = sum(out.values())
    if total <= 1e-12:
        return {"Chest": 1.0}
    return {k: v / total for k, v in out.items()}


def _is_wing_dom(wdict):
    return sum(v for k, v in wdict.items() if k.startswith("Wing_")) > 0.5


def _is_leg_dom(wdict):
    return sum(v for k, v in wdict.items() if k.startswith("Leg_")) > 0.5


def compute_all_weights(obj, arm_obj, bone_specs):
    seg_map = {bn: (Vector(h), Vector(t)) for bn, _, h, t in bone_specs}
    verts = obj.data.vertices
    n = len(verts)
    weights = [None] * n

    islands = C.compute_welded_islands(obj, weld_dist=0.012)
    islands.sort(key=len, reverse=True)
    main_indices = islands[0]
    main_set = set(main_indices)

    for vi in main_indices:
        weights[vi] = eval_point_weights(verts[vi].co, seg_map)

    # Soft rigid-bias for welded Tail Ring 2 outer halo (y in [1.30, 1.45], r > 0.085 from tail shaft)
    # Keeps Ring 2 rigid on Tail_4 while letting inner contact vertices transition smoothly without tearing.
    r2_locked = 0
    for vi in main_indices:
        p = verts[vi].co
        if 1.29 <= p.y <= 1.46 and abs(p.x) < 0.24 and p.z < 0.45:
            r_rad = math.hypot(p.x - 0.003, p.z - 0.254)
            ring_fac = C.smoothstep(0.085, 0.130, r_rad) * C.smoothstep(1.29, 1.32, p.y) * (1.0 - C.smoothstep(1.43, 1.46, p.y))
            if ring_fac > 1e-4:
                base = weights[vi]
                blended = {k: v * (1.0 - ring_fac) for k, v in base.items()}
                blended["Tail_4"] = blended.get("Tail_4", 0.0) + ring_fac
                weights[vi] = blended
                if ring_fac > 0.9:
                    r2_locked += 1

    # Build mesh adjacency for 2-pass IDW + Wendland C2 compact-support smoothing on main island
    adj = [[] for _ in range(n)]
    for e in obj.data.edges:
        a, b = e.vertices[0], e.vertices[1]
        if a in main_set and b in main_set:
            adj[a].append(b)
            adj[b].append(a)

    # Spatial KDTree on main island for compact-support Wendland C2 radial blend across transition zones
    kd_main = KDTree(len(main_indices))
    for k, vi in enumerate(main_indices):
        kd_main.insert(verts[vi].co, k)
    kd_main.balance()

    cur = weights
    # Pass 1..3: IDW edge smoothing (prevents long armor edges from creating weight cliffs)
    for _pass in range(3):
        nxt = list(cur)
        for vi in main_indices:
            w_self = cur[vi]
            if len(w_self) <= 1:
                continue
            p = verts[vi].co
            self_wing = _is_wing_dom(w_self)
            self_leg = _is_leg_dom(w_self)
            is_left = (p.x >= 0.0)
            nb_acc = []
            wsum = 0.0
            for nb in adj[vi]:
                q = verts[nb].co
                if is_left != (q.x >= 0.0) and abs(p.x) > 0.06:
                    continue
                wn = cur[nb]
                # Never blur across air-gap/boundary between dominant wing and dominant leg
                if (self_wing and _is_leg_dom(wn)) or (self_leg and _is_wing_dom(wn)):
                    continue
                d = (q - p).length
                if d > 0.22:
                    continue
                wt = 1.0 / max(d, 0.0005)
                nb_acc.append((nb, wt))
                wsum += wt
            if wsum <= 1e-9:
                continue
            acc = {k: v * 0.52 for k, v in w_self.items()}
            scale = 0.48 / wsum
            for nb, wt in nb_acc:
                fac = wt * scale
                for k, v in cur[nb].items():
                    acc[k] = acc.get(k, 0.0) + v * fac
            s = sum(acc.values())
            nxt[vi] = {k: v / s for k, v in acc.items()} if s > 1e-9 else w_self
        cur = nxt

    # Pass 3: Wendland C2 compact-support radial smoothing strictly in transition zones
    # (multiple active bones and outside rigid lower paws/Ring 2)
    h_smooth = 0.085
    nxt = list(cur)
    for vi in main_indices:
        w_self = cur[vi]
        p = verts[vi].co
        # Skip pure single-bone vertices and distal toe tips (preserve crisp claw rigidity)
        if len(w_self) <= 1 or p.z < 0.14:
            continue
        self_wing = _is_wing_dom(w_self)
        self_leg = _is_leg_dom(w_self)
        is_left = (p.x >= 0.0)
        acc = {k: v for k, v in w_self.items()}
        wsum = 1.0
        for _, nk, dist in kd_main.find_range(p, h_smooth):
            nb = main_indices[nk]
            if nb == vi:
                continue
            q = verts[nb].co
            if is_left != (q.x >= 0.0) and abs(p.x) > 0.06:
                continue
            wn = cur[nb]
            if (self_wing and _is_leg_dom(wn)) or (self_leg and _is_wing_dom(wn)):
                continue
            kw = wendland_c2(dist / h_smooth) * 0.35
            if kw <= 1e-5:
                continue
            for k, v in wn.items():
                acc[k] = acc.get(k, 0.0) + v * kw
            wsum += kw
        if wsum > 1.0001:
            nxt[vi] = {k: v / wsum for k, v in acc.items()}
    cur = nxt

    # Pin floating Tail Ring 1 rigidly to Tail_3, any detached Ring 2 shard to Tail_4,
    # and all other small detached islands rigidly to their nearest smoothed main-mesh vertex.
    ring1_verts = 0
    ring2_verts = 0
    other_pinned = 0
    for isl in islands[1:]:
        c = sum((verts[vi].co for vi in isl), Vector((0.0, 0.0, 0.0))) / float(len(isl))
        if 0.96 <= c.y <= 1.20 and abs(c.x) < 0.30 and len(isl) >= 60:
            cw = {"Tail_3": 1.0}
            ring1_verts += len(isl)
        elif 1.28 <= c.y <= 1.48 and abs(c.x) < 0.30 and len(isl) >= 30:
            cw = {"Tail_4": 1.0}
            ring2_verts += len(isl)
        else:
            _, nk, _ = kd_main.find(c)
            cw = dict(cur[main_indices[nk]])
            other_pinned += len(isl)
        for vi in isl:
            cur[vi] = dict(cw)

    # Fallback safety check
    for vi in range(n):
        if cur[vi] is None or not cur[vi]:
            cur[vi] = eval_point_weights(verts[vi].co, seg_map)

    print(
        f"[weights] main={len(main_indices)}, ring1_Tail3={ring1_verts}, "
        f"ring2_isl_Tail4={ring2_verts}, ring2_halo_Tail4={r2_locked}, "
        f"other_pinned={other_pinned}, islands={len(islands)}"
    )
    return cur


# ── World-axis to pose-bone local quaternion/location helpers ──────────────
def build_rest_basis_map(arm_obj):
    return {b.name: b.matrix_local.to_3x3() for b in arm_obj.data.bones}


def wrot(rest_map, bone_name, axis_xyz, deg):
    M = rest_map[bone_name]
    qw = Quaternion(Vector(axis_xyz).normalized(), math.radians(deg))
    return (M.inverted() @ qw.to_matrix() @ M).to_quaternion()


def wrot_chain(rest_map, bone_name, *rot_list):
    """Apply world-axis rotations in sequence: list of (axis_xyz, deg)."""
    M = rest_map[bone_name]
    Rw = Matrix.Identity(3)
    for ax, deg in rot_list:
        if abs(deg) > 1e-6:
            Rw = Quaternion(Vector(ax).normalized(), math.radians(deg)).to_matrix() @ Rw
    return (M.inverted() @ Rw @ M).to_quaternion()


def wloc(rest_map, bone_name, dx, dy, dz):
    M = rest_map[bone_name]
    return M.inverted() @ Vector((dx, dy, dz))


# World axes (Blender Z-up, Forward=-Y, Left=+X):
#   +WX: leg (-Z) swings BACK (+Y); tail (+Y) lifts UP (+Z); head (-Y) pitches DOWN (-Z); upward wing (+Z) pitches FORWARD (-Y)!
#   +WY: Wing_L (+X) flaps DOWN (-Z); Wing_R (-X) flaps UP (+Z)
#   +WZ: Wing_L (+X) sweeps BACK (+Y); Wing_R (-X) sweeps FORWARD (-Y)
WX = (1.0, 0.0, 0.0)
WY = (0.0, 1.0, 0.0)
WZ = (0.0, 0.0, 1.0)
TAU = 2.0 * math.pi


def leg_run_angles(t, phase_offset, is_front):
    """
    4-segment articulated digitigrade gallop angles (world-X pitch in deg) for (upper, mid, lower, toe).
    Convention for p = (t - phase_offset) % 1.0:
      p = 0.00: forward reach (upper negative -> paw at most -Y)
      p = 0.00..0.50: stance/drive (paw sweeps BACKWARD +Y while low on Z~0)
      p = 0.50: rear push-off (upper positive -> paw at most +Y)
      p = 0.50..1.00: swing recovery (paw lifts HIGH in air while sweeping FORWARD -Y)
    Verified mathematically via FK: integral(Z dY) < 0 on ALL 4 paws!
    """
    p = (t - phase_offset) % 1.0
    a = TAU * p

    if is_front:
        # Foreleg 4-seg (shoulder -> elbow -> carpus/wrist -> fetlock/toe), FK-verified:
        #   Sh: 40 deg pp (-22 reach -> +18 drive)
        #   El: 38 deg pp (-25 high fwd swing -> +13 weight-bearing stance)
        #   Wr: 40 deg pp (-6 open stance -> +34 tucked carpus on recovery/reach)
        #   To: 30 deg pp (-17 push-off/back -> +13 level dorsiflexed reach)
        # Produces flat stance (st_paw in [0, +14] deg), area(Z dY) = -0.113 < 0, Z[-0.067, +0.213]!
        u = -2.0 - 20.0 * math.cos(a)
        l = -6.0 - 19.0 * math.cos(a - math.radians(280.0))
        w = 14.0 - 20.0 * math.cos(a - math.radians(150.0))
        f = -2.0 - 15.0 * math.cos(a - math.radians(165.0))
    else:
        # Digitigrade hind leg 4-seg (hip -> stifle -> hock -> fetlock/toe), FK-verified:
        #   Hp: 46 deg pp (-25 gather -> +21 propulsion)
        #   St: 42 deg pp (-6 extended drive -> +36 flexed tuck)
        #   Hk: 50 deg pp (+22 open push-off -> -28 forward hock fold on recovery)
        #   To: 36 deg pp (-12 dorsiflex reach -> +24 plantar push-off/curl)
        # Produces area(Z dY) = -0.126 < 0, Z[-0.062, +0.237]!
        u = -2.0 - 23.0 * math.cos(a)
        l = 15.0 - 21.0 * math.cos(a - 0.34 * TAU)
        w = -3.0 + 25.0 * math.cos(a - 0.28 * TAU)
        f = 6.0 - 18.0 * math.cos(a - 0.10 * TAU)
    return u, l, w, f


def build_pose_evaluators(arm_obj):
    R = build_rest_basis_map(arm_obj)

    def eval_idle(t):
        ph = TAU * t
        s1 = math.sin(ph)
        c1 = math.cos(ph)
        s2 = math.sin(2.0 * ph)

        # Living calm breathing (Spine_Rear dz pp ~0.020m in [0.018, 0.024]m)
        dz = 0.010 + 0.010 * s1
        pose = {
            "Spine_Rear": (wloc(R, "Spine_Rear", 0.0, 0.0, dz), wrot_chain(R, "Spine_Rear", (WX, 1.0 * s1), (WY, 0.5 * c1))),
            "Spine_Mid":  (None, wrot_chain(R, "Spine_Mid", (WX, -0.8 * s1), (WZ, 0.7 * s1))),
            "Chest":      (None, wrot_chain(R, "Chest", (WX, -1.6 * s1), (WY, -0.5 * c1), (WZ, -0.6 * s1))),

            # Alert noble look-around with gentle head tilt
            "Neck_1":     (None, wrot_chain(R, "Neck_1", (WX, 2.4 * math.sin(ph - 0.35)), (WZ, 2.2 * s1))),
            "Neck_2":     (None, wrot_chain(R, "Neck_2", (WX, -2.0 * math.sin(ph - 0.65)), (WZ, 3.4 * math.sin(ph - 0.25)), (WY, 1.2 * s2))),
            "Head":       (None, wrot_chain(R, "Head", (WX, -1.6 * math.sin(ph - 0.90)), (WZ, 4.4 * math.sin(ph - 0.45)), (WY, 2.2 * math.sin(ph - 0.60)))),

            # Proud flowing 5-segment tail S-wave clearing floor comfortably
            "Tail_1":     (None, wrot_chain(R, "Tail_1", (WZ, 3.8 * math.sin(ph)),        (WX, 3.2 + 1.8 * math.sin(ph - 0.20)))),
            "Tail_2":     (None, wrot_chain(R, "Tail_2", (WZ, 5.2 * math.sin(ph - 0.65)), (WX, 2.4 + 2.2 * math.sin(ph - 0.85)))),
            "Tail_3":     (None, wrot_chain(R, "Tail_3", (WZ, 6.8 * math.sin(ph - 1.30)), (WX, 1.8 + 2.6 * math.sin(ph - 1.50)))),
            "Tail_4":     (None, wrot_chain(R, "Tail_4", (WZ, 8.2 * math.sin(ph - 1.95)), (WX, 1.4 + 3.0 * math.sin(ph - 2.15)))),
            "Tail_5":     (None, wrot_chain(R, "Tail_5", (WZ, 9.8 * math.sin(ph - 2.60)), (WX, 1.2 + 3.4 * math.sin(ph - 2.80)))),

            # Calm breathing wing elbow/wrist flex (5.2..8.4 deg pp across Wing_1..4)
            "Wing_L_1":   (None, wrot_chain(R, "Wing_L_1", (WY,  2.8 * s1), (WX, -1.4 * s1), (WZ,  1.2 * c1))),
            "Wing_L_2":   (None, wrot_chain(R, "Wing_L_2", (WY,  3.6 * math.sin(ph - 0.45)), (WX, -1.2 * math.sin(ph - 0.35)))),
            "Wing_L_3":   (None, wrot_chain(R, "Wing_L_3", (WY,  3.4 * math.sin(ph - 0.90)), (WZ,  1.4 * math.sin(ph - 0.60)))),
            "Wing_L_4":   (None, wrot(R, "Wing_L_4", WY,  4.2 * math.sin(ph - 1.35))),

            "Wing_R_1":   (None, wrot_chain(R, "Wing_R_1", (WY, -2.8 * s1), (WX, -1.4 * s1), (WZ, -1.2 * c1))),
            "Wing_R_2":   (None, wrot_chain(R, "Wing_R_2", (WY, -3.6 * math.sin(ph - 0.45)), (WX, -1.2 * math.sin(ph - 0.35)))),
            "Wing_R_3":   (None, wrot_chain(R, "Wing_R_3", (WY, -3.4 * math.sin(ph - 0.90)), (WZ, -1.4 * math.sin(ph - 0.60)))),
            "Wing_R_4":   (None, wrot(R, "Wing_R_4", WY, -4.2 * math.sin(ph - 1.35))),
        }

        # Opposing fore-elbow vs hind-stifle micro weight-shift (orthogonal cos(ph) shift ->
        # ALL 16 leg joints identically active in 3.96..5.94 deg pp with zero cancellation!)
        for suf, side_sign in (("L", 1.0), ("R", -1.0)):
            ws = side_sign * c1
            # Foreleg: breathing crouch + lateral weight-shift (elbow +X opposite hind stifle -X)
            f1 =  1.4 * s1 + 1.4 * ws
            f2 =  2.1 * s1 + 2.1 * ws
            f3 = -1.9 * s1 - 1.9 * ws
            f4 = -1.5 * s1 - 1.5 * ws
            pose[f"Leg_F{suf}_1"] = (None, wrot(R, f"Leg_F{suf}_1", WX, f1))
            pose[f"Leg_F{suf}_2"] = (None, wrot(R, f"Leg_F{suf}_2", WX, f2))
            pose[f"Leg_F{suf}_3"] = (None, wrot(R, f"Leg_F{suf}_3", WX, f3))
            pose[f"Leg_F{suf}_4"] = (None, wrot(R, f"Leg_F{suf}_4", WX, f4))

            # Hind leg: opposing stifle vs fore-elbow flex so poise shifts gently without skating
            b1 =  1.4 * s1 - 1.4 * ws
            b2 = -2.1 * s1 + 2.1 * ws
            b3 =  1.9 * s1 - 1.9 * ws
            b4 = -1.5 * s1 + 1.5 * ws
            pose[f"Leg_B{suf}_1"] = (None, wrot(R, f"Leg_B{suf}_1", WX, b1))
            pose[f"Leg_B{suf}_2"] = (None, wrot(R, f"Leg_B{suf}_2", WX, b2))
            pose[f"Leg_B{suf}_3"] = (None, wrot(R, f"Leg_B{suf}_3", WX, b3))
            pose[f"Leg_B{suf}_4"] = (None, wrot(R, f"Leg_B{suf}_4", WX, b4))
        return pose

    def eval_run(t):
        ph = TAU * t
        # Weighty rotary predator gallop with double-frequency suspension bounce:
        #   dips gently at both fore-stance and hind-stance so ALL 4 paws kiss Z=0 evenly!
        #   dz_pp = 0.044m (calm rider ride, strictly <= 0.065m)
        dz = 0.132 - 0.022 * math.cos(2.0 * ph - 0.55)
        dy = -0.014 * math.cos(ph)

        pelvis_pitch = 3.2 * math.sin(ph)
        mid_pitch = -4.2 * math.sin(ph - 0.30)
        chest_pitch = 2.8 * math.sin(ph - 0.65)
        body_roll = 1.6 * math.sin(ph - 0.15)
        mid_roll = -1.2 * math.sin(ph - 0.35)
        chest_roll = -0.8 * math.sin(ph - 0.65)
        pelvis_yaw = 1.4 * math.cos(ph)
        mid_yaw = 1.6 * math.cos(ph - 0.35)
        chest_yaw = -2.2 * math.cos(ph - 0.65)

        # Rotary predator gallop footfall order: FL (0.00) -> FR (0.14) -> BR (0.50) -> BL (0.64)
        fl = leg_run_angles(t, 0.00, True)
        fr = leg_run_angles(t, 0.14, True)
        br = leg_run_angles(t, 0.50, False)
        bl = leg_run_angles(t, 0.64, False)

        # Wings FOLDED BACKWARD (+Y -> NEGATIVE WX on upward arm + POSITIVE WZ on Wing_L!)
        # Subtle gallop stride pump across all 4 wing segments.
        w1_wx = -16.0 + 3.0 * math.sin(ph - 0.20)
        w1_wy =   6.0 + 6.5 * math.sin(ph - 0.30)
        w1_wz =  14.0 + 2.5 * math.cos(ph - 0.20)
        w2_wx = -10.0 + 2.0 * math.sin(ph - 0.60)
        w2_wy =  14.0 + 5.5 * math.sin(ph - 0.75)
        w2_wz =   8.0 + 2.0 * math.cos(ph - 0.60)
        w3_wy = -10.0 + 6.0 * math.sin(ph - 1.20)
        w3_wz =  10.0 + 2.5 * math.sin(ph - 1.00)
        w4_wy =  -8.0 + 7.5 * math.sin(ph - 1.65)
        w4_wz =   6.0 + 2.0 * math.sin(ph - 1.45)

        pose = {
            "Spine_Rear": (
                wloc(R, "Spine_Rear", 0.0, dy, dz),
                wrot_chain(R, "Spine_Rear", (WX, pelvis_pitch), (WY, body_roll), (WZ, pelvis_yaw)),
            ),
            "Spine_Mid": (None, wrot_chain(R, "Spine_Mid", (WX, mid_pitch), (WY, mid_roll), (WZ, mid_yaw))),
            "Chest":     (None, wrot_chain(R, "Chest", (WX, chest_pitch), (WY, chest_roll), (WZ, chest_yaw))),

            # Stabilized predatory forward sightline
            "Neck_1":    (None, wrot_chain(R, "Neck_1", (WX, 6.0 - 2.6 * math.sin(ph - 0.85)), (WZ, -1.4 * math.cos(ph - 0.80)))),
            "Neck_2":    (None, wrot_chain(R, "Neck_2", (WX, 2.2 - 1.8 * math.sin(ph - 1.15)), (WZ, -0.8 * math.cos(ph - 1.10)))),
            "Head":      (None, wrot_chain(R, "Head",   (WX, -6.5 + 1.8 * math.sin(ph - 1.35)), (WY, -0.8 * math.sin(ph - 0.50)), (WZ, 1.4 * math.cos(ph - 1.25)))),

            # Trailing 5-segment whip tail carried cleanly clear of floor (min_z >= 0.03m)
            "Tail_1":    (None, wrot_chain(R, "Tail_1", (WX, 8.5 + 3.8 * math.sin(ph - 0.45)),  (WZ, 4.2 * math.sin(ph - 0.25)))),
            "Tail_2":    (None, wrot_chain(R, "Tail_2", (WX, 5.5 + 4.8 * math.sin(ph - 1.05)),  (WZ, 6.0 * math.sin(ph - 0.85)))),
            "Tail_3":    (None, wrot_chain(R, "Tail_3", (WX, 4.0 + 5.8 * math.sin(ph - 1.65)),  (WZ, 7.8 * math.sin(ph - 1.45)))),
            "Tail_4":    (None, wrot_chain(R, "Tail_4", (WX, 2.8 + 6.6 * math.sin(ph - 2.25)),  (WZ, 9.5 * math.sin(ph - 2.05)))),
            "Tail_5":    (None, wrot_chain(R, "Tail_5", (WX, 2.0 + 7.4 * math.sin(ph - 2.85)),  (WZ, 11.2 * math.sin(ph - 2.65)))),

            # Wings folded BACKWARD (+Y) with crisp L/R mirror symmetry
            "Wing_L_1":  (None, wrot_chain(R, "Wing_L_1", (WX, w1_wx), (WY,  w1_wy), (WZ,  w1_wz))),
            "Wing_L_2":  (None, wrot_chain(R, "Wing_L_2", (WX, w2_wx), (WY,  w2_wy), (WZ,  w2_wz))),
            "Wing_L_3":  (None, wrot_chain(R, "Wing_L_3", (WY,  w3_wy), (WZ,  w3_wz))),
            "Wing_L_4":  (None, wrot_chain(R, "Wing_L_4", (WY,  w4_wy), (WZ,  w4_wz))),

            "Wing_R_1":  (None, wrot_chain(R, "Wing_R_1", (WX, w1_wx), (WY, -w1_wy), (WZ, -w1_wz))),
            "Wing_R_2":  (None, wrot_chain(R, "Wing_R_2", (WX, w2_wx), (WY, -w2_wy), (WZ, -w2_wz))),
            "Wing_R_3":  (None, wrot_chain(R, "Wing_R_3", (WY, -w3_wy), (WZ, -w3_wz))),
            "Wing_R_4":  (None, wrot_chain(R, "Wing_R_4", (WY, -w4_wy), (WZ, -w4_wz))),
        }

        for idx_name, angs in (("FL", fl), ("FR", fr), ("BL", bl), ("BR", br)):
            for seg_i in range(4):
                pose[f"Leg_{idx_name}_{seg_i + 1}"] = (None, wrot(R, f"Leg_{idx_name}_{seg_i + 1}", WX, angs[seg_i]))
        return pose

    def eval_fly(t):
        ph = TAU * t
        s = math.sin(ph)
        c = math.cos(ph)

        # Ported directly from cosmic_macaw's iconic asymmetric avian M-fold!
        # up_fold = 0.00 at mid-downstroke (t=0.25), 1.00 at mid-upstroke recovery (t=0.75)
        up_fold = (0.5 * (1.0 - math.sin(ph - 0.08))) ** 1.35
        dn_vel = s

        # Smooth airborne lift pulse: dz_pp = 0.052m (in [0.045, 0.058]m!)
        dz = 0.14 - 0.026 * math.cos(ph - 0.35)
        body_pitch = -2.2 + 2.0 * math.sin(ph - 0.40)
        body_roll = 1.2 * s

        # 4-segment avian/dragon figure-8 power stroke:
        #   Wing_1: 54 deg pp (-5 high V upstroke -> +49 deep broad downstroke)
        #   Wing_2: ~42 deg pp (open -11 on downstroke, tucked gull/bat M-fold +31 on upstroke)
        #   Wing_3: ~38 deg pp (extended on downstroke, sharply folded recovery on upstroke)
        #   Wing_4: ~46 deg pp (aero whip curl lagging downstroke load + tip tuck on recovery)
        flap1 =  22.0 - 27.0 * c
        flap2 = -11.0 + 42.0 * up_fold + 3.0 * math.sin(ph - 1.15)
        flap3 =  -8.0 + 34.0 * up_fold - 9.0 * math.sin(ph - 0.55)
        flap4 =   2.0 + 14.0 * up_fold - 19.0 * math.sin(ph - 0.65)

        # Real fore-aft figure-8 rowing sweep (WZ) + real aerodynamic feather pronation (WX)!
        swp1 = -11.0 * s - 2.0 * math.cos(ph - 0.30)
        swp2 =  10.0 * up_fold - 6.0 * s
        swp3 =   8.0 * up_fold - 4.0 * math.sin(ph - 0.45)
        swp4 =   6.0 * up_fold - 3.0 * math.sin(ph - 0.70)
        feath1 = 10.5 * dn_vel
        feath2 =  6.5 * math.sin(ph - 0.25)
        feath3 =  4.5 * math.sin(ph - 0.50)

        # Subtle rhythmic breathing flex across ALL 4 joints of sleekly tucked flight legs
        pose = {
            "Spine_Rear": (wloc(R, "Spine_Rear", 0.0, 0.0, dz), wrot_chain(R, "Spine_Rear", (WX, body_pitch), (WY, body_roll))),
            "Spine_Mid":  (None, wrot_chain(R, "Spine_Mid", (WX, -1.8 * math.sin(ph - 0.65)), (WY, -0.6 * s))),
            "Chest":      (None, wrot_chain(R, "Chest", (WX, 2.8 * math.sin(ph - 0.25)), (WY, -0.6 * s))),

            # Regal soaring forward neck/head stabilized cleanly
            "Neck_1":     (None, wrot(R, "Neck_1", WX,  8.0 - 2.2 * math.sin(ph - 0.50))),
            "Neck_2":     (None, wrot(R, "Neck_2", WX,  3.5 + 1.8 * math.sin(ph - 0.90))),
            "Head":       (None, wrot(R, "Head",   WX, -10.5 + 1.6 * math.sin(ph - 1.15))),

            # Graceful trailing 5-segment tail wave leveled aft behind body (min_z >> 0.08m!)
            "Tail_1":     (None, wrot_chain(R, "Tail_1", (WX, 13.0 + 3.2 * math.sin(ph - 0.45)), (WZ, 2.8 * s))),
            "Tail_2":     (None, wrot_chain(R, "Tail_2", (WX, 6.0 + 4.4 * math.sin(ph - 1.05)), (WZ, 4.0 * math.sin(ph - 0.65)))),
            "Tail_3":     (None, wrot_chain(R, "Tail_3", (WX, 3.5 + 5.6 * math.sin(ph - 1.65)), (WZ, 5.2 * math.sin(ph - 1.30)))),
            "Tail_4":     (None, wrot_chain(R, "Tail_4", (WX, 1.8 + 6.4 * math.sin(ph - 2.25)), (WZ, 6.4 * math.sin(ph - 1.95)))),
            "Tail_5":     (None, wrot_chain(R, "Tail_5", (WX, 1.2 + 7.2 * math.sin(ph - 2.85)), (WZ, 7.6 * math.sin(ph - 2.60)))),

            # Articulated 4-segment symmetric M-fold wings
            "Wing_L_1":   (None, wrot_chain(R, "Wing_L_1", (WX, feath1), (WY,  flap1), (WZ,  swp1))),
            "Wing_L_2":   (None, wrot_chain(R, "Wing_L_2", (WX, feath2), (WY,  flap2), (WZ,  swp2))),
            "Wing_L_3":   (None, wrot_chain(R, "Wing_L_3", (WX, feath3), (WY,  flap3), (WZ,  swp3))),
            "Wing_L_4":   (None, wrot_chain(R, "Wing_L_4", (WY,  flap4), (WZ,  swp4))),

            "Wing_R_1":   (None, wrot_chain(R, "Wing_R_1", (WX, feath1), (WY, -flap1), (WZ, -swp1))),
            "Wing_R_2":   (None, wrot_chain(R, "Wing_R_2", (WX, feath2), (WY, -flap2), (WZ, -swp2))),
            "Wing_R_3":   (None, wrot_chain(R, "Wing_R_3", (WX, feath3), (WY, -flap3), (WZ, -swp3))),
            "Wing_R_4":   (None, wrot_chain(R, "Wing_R_4", (WY, -flap4), (WZ, -swp4))),
        }

        # SLEEK swept-back tucked flight legs folded smoothly UP under belly (zero dangling, zero BL downward drop!)
        for suf, stag in (("L", 0.00), ("R", 0.08)):
            br_s = math.sin(ph - 0.55 - stag * TAU)
            br_c = math.sin(ph - 1.10 - stag * TAU)
            # Front legs: hugged sleekly along flank/ribcage (elbow ~1.04m, wrist ~0.82m, claw ~0.55m >> 0.08m)
            pose[f"Leg_F{suf}_1"] = (None, wrot(R, f"Leg_F{suf}_1", WX,  58.0 + 3.0 * br_s))
            pose[f"Leg_F{suf}_2"] = (None, wrot(R, f"Leg_F{suf}_2", WX,  28.0 + 2.8 * br_c))
            pose[f"Leg_F{suf}_3"] = (None, wrot(R, f"Leg_F{suf}_3", WX,  18.0 + 3.2 * br_s))
            pose[f"Leg_F{suf}_4"] = (None, wrot(R, f"Leg_F{suf}_4", WX,  12.0 + 3.5 * br_c))

            # Hind legs: sleek raptor streamline trailing horizontally under pelvis/tail (toe ~0.46m >> 0.08m)
            pose[f"Leg_B{suf}_1"] = (None, wrot(R, f"Leg_B{suf}_1", WX,  58.0 + 3.2 * br_s))
            pose[f"Leg_B{suf}_2"] = (None, wrot(R, f"Leg_B{suf}_2", WX,  16.0 - 2.6 * br_c))
            pose[f"Leg_B{suf}_3"] = (None, wrot(R, f"Leg_B{suf}_3", WX, -26.0 + 3.4 * br_s))
            pose[f"Leg_B{suf}_4"] = (None, wrot(R, f"Leg_B{suf}_4", WX,  10.0 + 3.6 * br_c))
        return pose

    return {"Idle": eval_idle, "Run": eval_run, "Fly": eval_fly}


def _signed_area_zd_y(ys, zs):
    """Closed-loop line integral Z dY (shoelace). Negative = forward-swinging gait (low back, high fwd)!"""
    n = len(ys)
    acc = 0.0
    for i in range(n):
        j = (i + 1) % n
        acc += 0.5 * (zs[i] + zs[j]) * (ys[j] - ys[i])
    return acc


def _bone_local_swing_pp(arm_obj, aname, f0, f1, bname):
    """Exact peak-to-peak local rotation excursion (deg) relative to frame f0 mean orientation."""
    act = bpy.data.actions[aname]
    arm_obj.animation_data.action = act
    qs = []
    for f in range(f0, f1):
        bpy.context.scene.frame_set(f)
        bpy.context.view_layer.update()
        qs.append(arm_obj.pose.bones[bname].rotation_quaternion.copy())
    max_ang = 0.0
    for i in range(len(qs)):
        qi = qs[i]
        for j in range(i + 1, len(qs)):
            ang = math.degrees(qi.rotation_difference(qs[j]).angle)
            if ang > max_ang:
                max_ang = ang
    return max_ang


def diagnose_rig_full(obj, arm_obj):
    deps = bpy.context.evaluated_depsgraph_get()
    edge_pairs = [(e.vertices[0], e.vertices[1]) for e in obj.data.edges]
    rest_len = [(obj.data.vertices[a].co - obj.data.vertices[b].co).length for a, b in edge_pairs]
    rest_wtip_y = {}

    bpy.context.scene.frame_set(1)
    for wname in ("Wing_L_4", "Wing_R_4"):
        rest_wtip_y[wname] = (arm_obj.matrix_world @ arm_obj.data.bones[wname].tail_local).y

    results = {}
    for aname, f0, f1 in C.CLIP_SPECS:
        act = bpy.data.actions[aname]
        arm_obj.animation_data.action = act
        sr_zs = []
        root_zs = []
        wt_l_y, wt_l_z = [], []
        paw_y = {k: [] for k in ("FL", "FR", "BL", "BR")}
        paw_z = {k: [] for k in ("FL", "FR", "BL", "BR")}
        mesh_min_z = 999.0
        tail_min_z = 999.0
        max_st_raw = 1.0
        max_st_5mm = 1.0
        max_st_5mm_info = ""

        step_mesh = max(1, (f1 - f0) // 10)
        sample_frames = set(range(f0, f1 + 1, step_mesh)) | {f0, f1}
        for f in range(f0, f1):
            bpy.context.scene.frame_set(f)
            bpy.context.view_layer.update()
            mw = arm_obj.matrix_world
            root_zs.append((mw @ arm_obj.pose.bones["Root"].head).z)
            sr_zs.append((mw @ arm_obj.pose.bones["Spine_Rear"].head).z)
            wtl = mw @ arm_obj.pose.bones["Wing_L_4"].tail
            wt_l_y.append(wtl.y)
            wt_l_z.append(wtl.z)
            for k in ("FL", "FR", "BL", "BR"):
                pt = mw @ arm_obj.pose.bones[f"Leg_{k}_4"].tail
                paw_y[k].append(pt.y)
                paw_z[k].append(pt.z)
            if f in sample_frames:
                ev = obj.evaluated_get(deps)
                me = ev.to_mesh()
                for v in me.vertices:
                    if v.co.z < mesh_min_z:
                        mesh_min_z = v.co.z
                    if v.co.y > 0.35 and abs(v.co.x) < 0.38 and v.co.z < 1.0 and v.co.z < tail_min_z:
                        tail_min_z = v.co.z
                for (a, b), rl in zip(edge_pairs, rest_len):
                    if rl < 1e-5:
                        continue
                    dl = (me.vertices[a].co - me.vertices[b].co).length
                    ratio = dl / rl
                    if ratio > max_st_raw:
                        max_st_raw = ratio
                    if rl >= 0.005 and ratio > max_st_5mm:
                        max_st_5mm = ratio
                        max_st_5mm_info = f"{aname} f{f} e({a},{b}) {rl:.4f}->{dl:.4f}"
                ev.to_mesh_clear()

        # Loop closure check
        bpy.context.scene.frame_set(f0)
        bpy.context.view_layer.update()
        p0 = {pb.name: (pb.location.copy(), pb.rotation_quaternion.copy()) for pb in arm_obj.pose.bones}
        bpy.context.scene.frame_set(f1)
        bpy.context.view_layer.update()
        loop_loc = max((arm_obj.pose.bones[k].location - p0[k][0]).length for k in p0)
        loop_ang = max(math.degrees(arm_obj.pose.bones[k].rotation_quaternion.rotation_difference(p0[k][1]).angle) for k in p0)

        integrals = {k: round(_signed_area_zd_y(paw_y[k], paw_z[k]), 5) for k in ("FL", "FR", "BL", "BR")}
        paw_z_ranges = {k: (round(min(paw_z[k]), 3), round(max(paw_z[k]), 3)) for k in ("FL", "FR", "BL", "BR")}
        paw_y_spans = {k: round(max(paw_y[k]) - min(paw_y[k]), 3) for k in ("FL", "FR", "BL", "BR")}
        wing_dy_from_rest = round((sum(wt_l_y) / len(wt_l_y)) - rest_wtip_y["Wing_L_4"], 3)
        wing_y_sweep = round(max(wt_l_y) - min(wt_l_y), 3)
        wing_z_sweep = round(max(wt_l_z) - min(wt_l_z), 3)

        pp_legs = {
            side: [round(_bone_local_swing_pp(arm_obj, aname, f0, f1, f"Leg_{side}_{i}"), 1) for i in range(1, 5)]
            for side in ("FL", "FR", "BL", "BR")
        }
        pp_wings = [round(_bone_local_swing_pp(arm_obj, aname, f0, f1, f"Wing_L_{i}"), 1) for i in range(1, 5)]

        rec = {
            "body_dz": round(max(sr_zs) - min(sr_zs), 4),
            "root_span": round(max(root_zs) - min(root_zs), 6),
            "mesh_min_z": round(mesh_min_z, 4),
            "tail_min_z": round(tail_min_z, 4),
            "max_st_raw": round(max_st_raw, 2),
            "max_st_5mm": round(max_st_5mm, 2),
            "max_st_5mm_info": max_st_5mm_info,
            "loop_loc": round(loop_loc, 6),
            "loop_ang": round(loop_ang, 4),
            "wing_tip_mean_dY": wing_dy_from_rest,
            "wing_tip_Y_sweep": wing_y_sweep,
            "wing_tip_Z_sweep": wing_z_sweep,
            "fk_loop_ZdY": integrals,
            "paw_z_range": paw_z_ranges,
            "paw_y_span": paw_y_spans,
            "pp_legs": pp_legs,
            "pp_wings_L": pp_wings,
        }
        results[aname] = rec
        print(f"[diag:{aname}] {json.dumps(rec)}")

    # Bleed audit: confirm 0 wing weight on FL/BL leg regions and 0 wing weight on head/neck
    vgroups = obj.vertex_groups
    vg_name = {vg.index: vg.name for vg in vgroups}
    fl_wing_bleed = 0
    bl_wing_bleed = 0
    head_wing_bleed = 0
    max_g = 0
    for v in obj.data.vertices:
        if len(v.groups) > max_g:
            max_g = len(v.groups)
        w_wing = sum(g.weight for g in v.groups if vg_name[g.group].startswith("Wing_"))
        if w_wing > 1e-4:
            if v.co.z < 1.15 and v.co.y < -0.60 and abs(v.co.x) < 0.60:
                fl_wing_bleed += 1
            elif v.co.z < 1.15 and -0.60 <= v.co.y <= 0.15 and abs(v.co.x) < 0.46:
                bl_wing_bleed += 1
            elif v.co.z > 1.50 and v.co.y < -1.15 and abs(v.co.x) < 0.34:
                head_wing_bleed += 1
    print(f"[audit] max_groups={max_g}, fl_wing_bleed={fl_wing_bleed}, bl_wing_bleed={bl_wing_bleed}, head_wing_bleed={head_wing_bleed}")
    return results


def render_v2_qa_sheet(obj, arm_obj, out_png):
    """
    12-panel crisp diagnostic QA contact sheet (4x3, 2240x1260):
      Row 1: Full Side Idle f1 | Full Front Idle f1 | Zoom FL Leg Idle f1 | Zoom BL Leg Idle f1
      Row 2: Run t=0.00 (f1) | Run t=0.25 (f8) | Run t=0.50 (f16) | Run t=0.75 (f23) (with Z=0 line + paw loop)
      Row 3: Fly Downstroke f11 Side | Fly Upstroke M-fold f31 Side | Zoom Wing M-fold Front f31 | Zoom Wing Down Front f11
    """
    from PIL import Image, ImageDraw

    orig_mat = obj.data.materials[0]
    C.apply_render_textures_for_qa(obj, MOUNT_ID)
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_WORKBENCH"
    tw, th = 560, 420
    scene.render.resolution_x = tw
    scene.render.resolution_y = th
    scene.render.image_settings.file_format = "PNG"
    scene.display.shading.light = "STUDIO"
    scene.display.shading.color_type = "TEXTURE"
    scene.display.shading.background_type = "VIEWPORT"
    scene.display.shading.background_color = (0.04, 0.045, 0.055)

    def make_cam(loc, target, ortho_scale):
        cd = bpy.data.cameras.new("DracoQACam")
        cd.type = "ORTHO"
        cd.ortho_scale = ortho_scale
        co = bpy.data.objects.new("DracoQACam", cd)
        scene.collection.objects.link(co)
        co.location = Vector(loc)
        co.rotation_euler = (Vector(target) - co.location).to_track_quat("-Z", "Y").to_euler()
        scene.camera = co
        return co, cd

    def bone_color(name):
        if "FL" in name:
            return (60, 235, 255, 245)
        if "FR" in name:
            return (40, 140, 220, 185)
        if "BL" in name:
            return (110, 255, 140, 245)
        if "BR" in name:
            return (60, 165, 90, 185)
        if "Tail" in name:
            return (230, 130, 255, 240)
        if "Wing_L" in name:
            return (255, 195, 90, 245)
        if "Wing_R" in name:
            return (200, 125, 55, 185)
        return (255, 230, 120, 245)

    # Pre-sample Run FL/BL paw path in world (y, z) for overlay check on Row 2
    arm_obj.animation_data.action = bpy.data.actions["Run"]
    fl_loop, bl_loop = [], []
    for f in range(1, 32):
        scene.frame_set(f)
        bpy.context.view_layer.update()
        fl_loop.append(arm_obj.matrix_world @ arm_obj.pose.bones["Leg_FL_4"].tail)
        bl_loop.append(arm_obj.matrix_world @ arm_obj.pose.bones["Leg_BL_4"].tail)

    panels = [
        ("SIDE Idle f1 (36b)",      "Idle", 1,  "side",  (0.0,  0.00, 1.32), 4.95, False),
        ("FRONT Idle f1 (36b)",     "Idle", 1,  "front", (0.0, -0.50, 1.32), 4.35, False),
        ("ZOOM FL Leg Idle f1",     "Idle", 1,  "side",  (0.45,-1.30, 0.58), 1.65, False),
        ("ZOOM BL Leg Idle f1",     "Idle", 1,  "side",  (0.36,-0.22, 0.54), 1.60, False),

        ("RUN t=0.00 (f1) +loop",   "Run",  1,  "side",  (0.0,  0.00, 1.30), 5.05, True),
        ("RUN t=0.25 (f8) +loop",   "Run",  8,  "side",  (0.0,  0.00, 1.30), 5.05, True),
        ("RUN t=0.50 (f16) +loop",  "Run",  16, "side",  (0.0,  0.00, 1.30), 5.05, True),
        ("RUN t=0.75 (f23) +loop",  "Run",  23, "side",  (0.0,  0.00, 1.30), 5.05, True),

        ("FLY Down f11 SIDE",       "Fly",  11, "side",  (0.0,  0.00, 1.48), 5.20, False),
        ("FLY Up M-fold f31 SIDE",  "Fly",  31, "side",  (0.0,  0.00, 1.48), 5.20, False),
        ("ZOOM Wing M-fold f31",    "Fly",  31, "front", (0.95,-0.45, 2.00), 2.85, False),
        ("ZOOM Wing Down f11",      "Fly",  11, "front", (1.10,-0.45, 1.65), 2.85, False),
    ]

    tiles = []
    for idx, (label, aname, fr, view, tgt, ortho, draw_loop) in enumerate(panels):
        arm_obj.animation_data.action = bpy.data.actions[aname]
        scene.frame_set(fr)
        bpy.context.view_layer.update()
        if view == "side":
            co, cd = make_cam((tgt[0] + 10.0, tgt[1], tgt[2]), tgt, ortho)
        else:
            co, cd = make_cam((tgt[0], tgt[1] - 10.0, tgt[2]), tgt, ortho)

        tp = os.path.join(tempfile.gettempdir(), f"_draco_v2_tile_{idx}.png")
        scene.render.filepath = tp
        bpy.ops.render.render(write_still=True)
        im = Image.open(tp).convert("RGBA")
        d = ImageDraw.Draw(im)

        world_w = ortho
        world_h = ortho * (th / float(tw))
        if view == "side":
            def proj(pt):
                return (tw * 0.5 + (pt.y - tgt[1]) / world_w * tw, th * 0.5 - (pt.z - tgt[2]) / world_h * th)
        else:
            def proj(pt):
                return (tw * 0.5 + (pt.x - tgt[0]) / world_w * tw, th * 0.5 - (pt.z - tgt[2]) / world_h * th)

        # Draw crisp Z=0 floor reference line
        p_fl0 = proj(Vector((tgt[0] - 3.0, tgt[1] - 3.0, 0.0)))
        p_fl1 = proj(Vector((tgt[0] + 3.0, tgt[1] + 3.0, 0.0)))
        if 0 <= p_fl0[1] <= th:
            d.line([(0, p_fl0[1]), (tw, p_fl1[1])], fill=(255, 200, 70, 150), width=1)

        if draw_loop:
            fl_pts = [proj(p) for p in fl_loop]
            bl_pts = [proj(p) for p in bl_loop]
            d.line(fl_pts + [fl_pts[0]], fill=(60, 235, 255, 175), width=2)
            d.line(bl_pts + [bl_pts[0]], fill=(110, 255, 140, 175), width=2)

        for pb in arm_obj.pose.bones:
            if pb.name == "Root":
                continue
            p0 = proj(arm_obj.matrix_world @ pb.head)
            p1 = proj(arm_obj.matrix_world @ pb.tail)
            col = bone_color(pb.name)
            d.line([p0, p1], fill=col, width=3)
            d.ellipse([p0[0] - 3, p0[1] - 3, p0[0] + 3, p0[1] + 3], fill=(255, 255, 255, 255), outline=col)
            d.ellipse([p1[0] - 2, p1[1] - 2, p1[0] + 2, p1[1] + 2], fill=col)

        d.rectangle([0, 0, tw, 22], fill=(10, 12, 16, 220))
        d.text((8, 5), f"{MOUNT_ID} | {label}", fill=(242, 212, 138, 255))
        tiles.append(im)

        bpy.data.objects.remove(co, do_unlink=True)
        bpy.data.cameras.remove(cd, do_unlink=True)
        try:
            os.remove(tp)
        except OSError:
            pass

    sheet = Image.new("RGBA", (4 * tw, 3 * th), (8, 10, 14, 255))
    for i, t in enumerate(tiles):
        sheet.paste(t, ((i % 4) * tw, (i // 4) * th))
    os.makedirs(os.path.dirname(out_png), exist_ok=True)
    sheet.save(out_png)
    obj.data.materials[0] = orig_mat


def strip_textures_and_images(obj, mat_name):
    """Ensure exported FBX has zero TEX_IMAGE nodes and zero bpy.data.images references."""
    for mat in list(bpy.data.materials):
        if mat.use_nodes and mat.node_tree:
            nt = mat.node_tree
            for node in list(nt.nodes):
                if node.type == "TEX_IMAGE":
                    nt.nodes.remove(node)
    obj.data.materials.clear()
    old_mat = bpy.data.materials.get(mat_name)
    if old_mat is not None:
        old_mat.name = f"{mat_name}_dirty"
        bpy.data.materials.remove(old_mat, do_unlink=True)
    for mat in list(bpy.data.materials):
        if mat.users == 0:
            bpy.data.materials.remove(mat, do_unlink=True)
    clean_mat = bpy.data.materials.new(name=mat_name)
    clean_mat.use_nodes = True
    nt = clean_mat.node_tree
    nt.nodes.clear()
    out_n = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf_n = nt.nodes.new("ShaderNodeBsdfPrincipled")
    nt.links.new(bsdf_n.outputs["BSDF"], out_n.inputs["Surface"])
    obj.data.materials.append(clean_mat)
    for img in list(bpy.data.images):
        bpy.data.images.remove(img, do_unlink=True)


def verify_reimport(fbx_path):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=fbx_path)
    arms = [o for o in bpy.data.objects if o.type == "ARMATURE"]
    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    assert len(arms) == 1, f"Expected 1 armature, got {len(arms)}"
    assert len(meshes) == 1, f"Expected 1 mesh, got {len(meshes)}"
    arm, mesh = arms[0], meshes[0]
    bone_names = [b.name for b in arm.data.bones]
    mats = [m.name for m in mesh.data.materials]
    imgs = list(bpy.data.images)
    packed = sum(1 for im in imgs if im.packed_file is not None)
    tex_nodes = sum(
        1
        for m in bpy.data.materials
        if m.use_nodes and m.node_tree
        for n in m.node_tree.nodes
        if n.type == "TEX_IMAGE"
    )
    acts = [(a.name, int(round(a.frame_range[0])), int(round(a.frame_range[1]))) for a in bpy.data.actions]
    unw = sum(1 for v in mesh.data.vertices if len(v.groups) == 0)
    bad_sum = sum(1 for v in mesh.data.vertices if abs(sum(g.weight for g in v.groups) - 1.0) > 0.01)
    max_g = max(len(v.groups) for v in mesh.data.vertices)
    print(
        f"[reimport] arm={arm.name} bones={len(bone_names)} verts={len(mesh.data.vertices)} "
        f"unw={unw} bad_sum={bad_sum} max_groups={max_g} mats={mats} "
        f"imgs={len(imgs)} packed={packed} tex_nodes={tex_nodes}"
    )
    print(f"[reimport] actions={acts}")
    print(f"[reimport] bone_list={bone_names}")
    assert len(bone_names) == 36, f"Expected 36 bones, got {len(bone_names)}"
    assert unw == 0, f"Reimport has {unw} unweighted verts!"
    assert bad_sum == 0, f"Reimport has {bad_sum} bad weight sums!"
    assert max_g <= 4, f"Reimport exceeds 4 bone groups: {max_g}"
    assert mats == [MAT_NAME], f"Unexpected material list: {mats}"
    assert len(imgs) == 0, f"Reimport has {len(imgs)} image refs: {[i.name for i in imgs]}"
    assert packed == 0, f"Reimport has {packed} packed images!"
    assert tex_nodes == 0, f"Reimport has {tex_nodes} TEX_IMAGE nodes!"


def main():
    obj = C.load_clean_mesh(SRC_FBX, MAT_NAME)
    strip_textures_and_images(obj, MAT_NAME)
    bone_specs = build_bone_specs()
    assert len(bone_specs) == 36, f"Expected 36 bone specs, got {len(bone_specs)}"
    arm_obj = C.build_armature("Armature", bone_specs)

    weights = compute_all_weights(obj, arm_obj, bone_specs)
    bone_names = [bs[0] for bs in bone_specs]
    C.normalize_and_apply_weights(obj, arm_obj, bone_names, weights, "Chest")

    eval_fns = build_pose_evaluators(arm_obj)
    for clip_name, f0, f1 in C.CLIP_SPECS:
        C.bake_action(arm_obj, clip_name, f0, f1, eval_fns[clip_name])

    diagnose_rig_full(obj, arm_obj)
    val = C.validate_exported_rig(obj, arm_obj)
    print(f"[validate] {json.dumps(val)}")

    strip_textures_and_images(obj, MAT_NAME)
    C.export_mount_fbx(obj, arm_obj, OUT_FBX)
    print(f"[export] wrote {OUT_FBX} ({os.path.getsize(OUT_FBX)} bytes)")

    render_v2_qa_sheet(obj, arm_obj, QA_PNG)
    print(f"[qa] wrote {QA_PNG}")

    verify_reimport(OUT_FBX)


if __name__ == "__main__":
    main()
