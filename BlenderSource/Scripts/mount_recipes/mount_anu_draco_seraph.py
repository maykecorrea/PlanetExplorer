import math
import os
import sys
import json
import statistics
import bpy
from mathutils import Vector, Quaternion, Matrix

import tempfile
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

# Joint landmarks measured directly via Z/Y/X-band vertex-cluster slicing on clean source.
# Coordinate convention (matches existing FBX / Unity axis_forward='-Z', axis_up='Y'):
#   Forward = -Y, Backward = +Y, Left = +X, Right = -X, Up = +Z
J = {
    "root_h":       Vector((0.0,   0.00, 0.00)),
    "root_t":       Vector((0.0,   0.00, 1.00)),
    "spine_rear":   Vector((0.0,   0.06, 0.98)),
    "spine_mid":    Vector((0.0,  -0.34, 1.08)),
    "chest":        Vector((0.0,  -0.74, 1.16)),
    "neck_1":       Vector((0.0,  -1.16, 1.32)),
    "neck_2":       Vector((0.0,  -1.36, 1.66)),
    "head":         Vector((0.0,  -1.48, 1.98)),
    "head_tip":     Vector((0.0,  -2.06, 1.98)),

    "tail_1":       Vector((0.0,   0.06, 0.98)),
    "tail_2":       Vector((0.0,   0.66, 0.48)),
    "tail_3":       Vector((0.0,   1.38, 0.25)),
    "tail_tip":     Vector((0.0,   2.08, 0.48)),

    # Left side (+X); Right side mirrors X -> -X
    "w1_l":         Vector((0.34, -0.60, 1.38)),  # wing shoulder
    "w2_l":         Vector((0.62, -0.50, 1.82)),  # wing elbow
    "w3_l":         Vector((0.94, -0.84, 2.48)),  # wing wrist peak
    "wtip_l":       Vector((1.76,  0.16, 1.56)),  # outer primary wingtip

    # Front leg (FL): shoulder -> elbow -> wrist -> claw tip
    "fl_hip":       Vector((0.38, -1.15, 0.95)),
    "fl_elbow":     Vector((0.44, -1.02, 0.56)),
    "fl_wrist":     Vector((0.42, -1.32, 0.18)),
    "fl_tip":       Vector((0.42, -1.56, 0.03)),

    # Hind leg (BL, digitigrade): hip -> knee -> hock -> claw tip
    "bl_hip":       Vector((0.34, -0.22, 0.94)),
    "bl_knee":      Vector((0.38, -0.45, 0.64)),
    "bl_hock":      Vector((0.36, -0.06, 0.38)),
    "bl_tip":       Vector((0.40, -0.32, 0.04)),
}


def mir(v):
    return Vector((-v.x, v.y, v.z))


def build_bone_specs():
    return [
        ("Root",       None,         J["root_h"],      J["root_t"]),
        ("Spine_Rear", "Root",       J["spine_rear"],  J["spine_mid"]),
        ("Spine_Mid",  "Spine_Rear", J["spine_mid"],   J["chest"]),
        ("Chest",      "Spine_Mid",  J["chest"],       J["neck_1"]),
        ("Neck_1",     "Chest",      J["neck_1"],      J["neck_2"]),
        ("Neck_2",     "Neck_1",     J["neck_2"],      J["head"]),
        ("Head",       "Neck_2",     J["head"],        J["head_tip"]),

        ("Tail_1",     "Spine_Rear", J["tail_1"],      J["tail_2"]),
        ("Tail_2",     "Tail_1",     J["tail_2"],      J["tail_3"]),
        ("Tail_3",     "Tail_2",     J["tail_3"],      J["tail_tip"]),

        ("Wing_L_1",   "Chest",      J["w1_l"],        J["w2_l"]),
        ("Wing_L_2",   "Wing_L_1",   J["w2_l"],        J["w3_l"]),
        ("Wing_L_3",   "Wing_L_2",   J["w3_l"],        J["wtip_l"]),

        ("Wing_R_1",   "Chest",      mir(J["w1_l"]),   mir(J["w2_l"])),
        ("Wing_R_2",   "Wing_R_1",   mir(J["w2_l"]),   mir(J["w3_l"])),
        ("Wing_R_3",   "Wing_R_2",   mir(J["w3_l"]),   mir(J["wtip_l"])),

        ("Leg_FL_1",   "Chest",      J["fl_hip"],      J["fl_elbow"]),
        ("Leg_FL_2",   "Leg_FL_1",   J["fl_elbow"],    J["fl_wrist"]),
        ("Leg_FL_3",   "Leg_FL_2",   J["fl_wrist"],    J["fl_tip"]),

        ("Leg_FR_1",   "Chest",      mir(J["fl_hip"]),   mir(J["fl_elbow"])),
        ("Leg_FR_2",   "Leg_FR_1",   mir(J["fl_elbow"]), mir(J["fl_wrist"])),
        ("Leg_FR_3",   "Leg_FR_2",   mir(J["fl_wrist"]), mir(J["fl_tip"])),

        ("Leg_BL_1",   "Spine_Rear", J["bl_hip"],      J["bl_knee"]),
        ("Leg_BL_2",   "Leg_BL_1",   J["bl_knee"],     J["bl_hock"]),
        ("Leg_BL_3",   "Leg_BL_2",   J["bl_hock"],     J["bl_tip"]),

        ("Leg_BR_1",   "Spine_Rear", mir(J["bl_hip"]),   mir(J["bl_knee"])),
        ("Leg_BR_2",   "Leg_BR_1",   mir(J["bl_knee"]),  mir(J["bl_hock"])),
        ("Leg_BR_3",   "Leg_BR_2",   mir(J["bl_hock"]),  mir(J["bl_tip"])),
    ]


def capsule_weights(p, segs, power=3.2, eps=0.055):
    """Smooth inverse-distance capsule weights across a list of (bone_name, head, tail, radius_bias)."""
    raw = {}
    for bn, a, b, bias in segs:
        d, _ = C.point_to_segment_dist(p, a, b)
        de = max(eps, d * bias)
        raw[bn] = 1.0 / (de ** power)
    s = sum(raw.values())
    if s <= 1e-12:
        return {segs[0][0]: 1.0}
    return {k: v / s for k, v in raw.items()}


def eval_point_weights(p, seg_map):
    """
    Smooth anatomical skinning with:
      1) Strict left/right separation for legs and wings (zero cross-centerline leg pulls).
      2) Smooth centerline torso/neck/head/tail capsules (NO hard x=0 seam on torso!).
      3) Soft wing-root and leg-socket blends into Chest / Spine_Rear.
    """
    ax = abs(p.x)
    is_left = (p.x >= 0.0)
    suf = "L" if is_left else "R"

    # 1. Core axial chain weights (smoothly symmetric across x=0)
    core_segs = [
        ("Spine_Rear", seg_map["Spine_Rear"][0], seg_map["Spine_Rear"][1], 1.0),
        ("Spine_Mid",  seg_map["Spine_Mid"][0],  seg_map["Spine_Mid"][1],  1.0),
        ("Chest",      seg_map["Chest"][0],      seg_map["Chest"][1],      0.95),
        ("Neck_1",     seg_map["Neck_1"][0],     seg_map["Neck_1"][1],     0.98),
        ("Neck_2",     seg_map["Neck_2"][0],     seg_map["Neck_2"][1],     0.95),
        ("Head",       seg_map["Head"][0],       seg_map["Head"][1],       0.90),
        ("Tail_1",     seg_map["Tail_1"][0],     seg_map["Tail_1"][1],     1.0),
        ("Tail_2",     seg_map["Tail_2"][0],     seg_map["Tail_2"][1],     1.0),
        ("Tail_3",     seg_map["Tail_3"][0],     seg_map["Tail_3"][1],     0.95),
    ]
    # Restrict tail bones strictly behind pelvis and neck/head strictly forward of chest
    w_core = {}
    for bn, a, b, bias in core_segs:
        d, _ = C.point_to_segment_dist(p, a, b)
        # Gate tail away from hind legs and neck/head away from shoulders
        if bn.startswith("Tail_"):
            gate = C.smoothstep(-0.08, 0.22, p.y)
        elif bn == "Head":
            gate = C.smoothstep(1.62, 1.88, p.z) * C.smoothstep(-1.02, -1.32, p.y)
        elif bn == "Neck_2":
            gate = C.smoothstep(1.42, 1.62, p.z) * C.smoothstep(-0.92, -1.16, p.y)
        elif bn == "Neck_1":
            gate = C.smoothstep(1.16, 1.34, p.z) * C.smoothstep(-0.85, -1.08, p.y)
        else:
            gate = 1.0
        if gate <= 1e-4:
            continue
        w_core[bn] = gate / (max(0.065, d * bias) ** 3.6)
    s_core = sum(w_core.values())
    if s_core <= 1e-12:
        w_core = {"Chest": 1.0}
    else:
        w_core = {k: v / s_core for k, v in w_core.items()}

    # 2. Pure tail region (y > 0.22 and z < 1.25 and |x| < 0.50) never gets leg/wing weight
    tail_guard = C.smoothstep(0.14, 0.34, p.y) * (1.0 - C.smoothstep(0.42, 0.65, ax))
    if tail_guard >= 0.999 and p.z < 1.20:
        return w_core

    # 3. Wing membership mask (strictly separated from head/neck crest and from legs!)
    w1, w2, w3 = f"Wing_{suf}_1", f"Wing_{suf}_2", f"Wing_{suf}_3"
    wing_segs = [
        (w1, seg_map[w1][0], seg_map[w1][1], 1.0),
        (w2, seg_map[w2][0], seg_map[w2][1], 0.98),
        (w3, seg_map[w3][0], seg_map[w3][1], 0.90),
    ]
    # Note: wing spans |x| ~ 0.34..1.84, y ~ -1.01..+0.47, z ~ 0.88..2.62.
    # Head/neck crest is |x| < 0.36 and y < -1.05.
    # Front legs are |x| < 0.62 and z < 1.08 and y < -0.65.
    # Hind legs are |x| < 0.58 and z < 1.04 and y < +0.15.
    wing_x_inner = C.smoothstep(0.32, 0.52, ax)
    wing_z_outer = C.smoothstep(0.55, 0.68, p.z)
    wing_z_inner = C.smoothstep(1.14, 1.32, p.z)
    wing_z = wing_z_inner * (1.0 - C.smoothstep(0.58, 0.66, ax)) + wing_z_outer * C.smoothstep(0.58, 0.66, ax)
    # Exclude neck/chest front armor and head crest (y < -1.02 when |x| < 0.62)
    wing_y = (
        C.smoothstep(-0.98, -0.78, p.y) * (1.0 - C.smoothstep(0.55, 0.66, ax))
        + C.smoothstep(-1.12, -0.96, p.y) * C.smoothstep(0.55, 0.66, ax)
    )
    # Outer feathers (|x| > 0.60 and z > 0.50) are 100% wing (zero legs/tail exist there!)
    outer_wing = C.smoothstep(0.58, 0.66, ax) * C.smoothstep(0.48, 0.60, p.z)
    wing_mask = max(outer_wing, wing_x_inner * wing_z * wing_y)

    # Blend wing segment weights smoothly along X-span so hanging secondary feathers stay unified with Wing_1/Wing_2
    # and primary feathers transition cleanly from Wing_2 -> Wing_3 without vertical splits.
    if wing_mask > 1e-4:
        # Distance to wing spar + soft spanwise bias (keeps lower hanging feathers attached to same span segment)
        dw = {}
        for bn, a, b, bias in wing_segs:
            d, _ = C.point_to_segment_dist(p, a, b)
            dw[bn] = d * bias
        # Span coordinate proxy along wing arm
        u_mid = C.smoothstep(0.56, 0.74, ax)
        u_out = C.smoothstep(0.88, 1.18, ax)
        w1_span = 1.0 - u_mid
        w2_span = u_mid * (1.0 - u_out)
        w3_span = u_out
        # Combine span profile with capsule closeness (prevents feather tip snapping to inner bone)
        w_wing = {
            w1: max(0.0, w1_span) / (max(0.08, dw[w1]) ** 1.4),
            w2: max(0.0, w2_span) / (max(0.08, dw[w2]) ** 1.4),
            w3: max(0.0, w3_span) / (max(0.08, dw[w3]) ** 1.4),
        }
        sw = sum(w_wing.values())
        if sw > 1e-12:
            w_wing = {k: v / sw for k, v in w_wing.items()}
        else:
            w_wing = {w1: 1.0}
        if wing_mask >= 0.999:
            return w_wing
    else:
        w_wing = {}

    # 4. Strict Left/Right Leg membership (ONLY vertex's own side!)
    # Smooth fade-out near x=0 so legs never cross midline AND torso never gets a hard seam.
    leg_side_fade = C.smoothstep(0.06, 0.22, ax)
    # Exclude tail (y > 0.16) and upper wing/back (z > 1.12)
    leg_z_fade = 1.0 - C.smoothstep(0.96, 1.16, p.z)
    leg_y_tail = 1.0 - C.smoothstep(0.08, 0.24, p.y)
    # Exclude chest center keel below z=0.68? Wait front legs sit at y=-1.58..-0.80, |x|=0.16..0.64.
    # Hind legs sit at y=-0.50..+0.08, |x|=0.20..0.58.
    # Notice clean valley between front leg and hind leg at y ~ -0.68..-0.52!
    front_segs = [
        (f"Leg_F{suf}_1", seg_map[f"Leg_F{suf}_1"][0], seg_map[f"Leg_F{suf}_1"][1], 1.0),
        (f"Leg_F{suf}_2", seg_map[f"Leg_F{suf}_2"][0], seg_map[f"Leg_F{suf}_2"][1], 1.0),
        (f"Leg_F{suf}_3", seg_map[f"Leg_F{suf}_3"][0], seg_map[f"Leg_F{suf}_3"][1], 0.92),
    ]
    hind_segs = [
        (f"Leg_B{suf}_1", seg_map[f"Leg_B{suf}_1"][0], seg_map[f"Leg_B{suf}_1"][1], 1.0),
        (f"Leg_B{suf}_2", seg_map[f"Leg_B{suf}_2"][0], seg_map[f"Leg_B{suf}_2"][1], 1.0),
        (f"Leg_B{suf}_3", seg_map[f"Leg_B{suf}_3"][0], seg_map[f"Leg_B{suf}_3"][1], 0.92),
    ]
    d_front = min(C.point_to_segment_dist(p, a, b)[0] for _, a, b, _ in front_segs)
    d_hind = min(C.point_to_segment_dist(p, a, b)[0] for _, a, b, _ in hind_segs)

    # Strict anatomical Y split with smooth shoulder/pelvis handoff (zero tearing in valley)
    is_front_y = 1.0 - C.smoothstep(-0.76, -0.50, p.y)
    is_hind_y = C.smoothstep(-0.72, -0.48, p.y) * leg_y_tail

    # Below z=0.62, legs are completely free limbs -> 100% leg weight!
    free_limb = (1.0 - C.smoothstep(0.56, 0.80, p.z)) * C.smoothstep(0.10, 0.24, ax)
    # Near shoulder/hip sockets (z=0.62..1.12), blend smoothly with torso using C1 capsule distances
    # (NO hard distance cutoff cliff!)
    d_torso = min(
        C.point_to_segment_dist(p, seg_map["Spine_Rear"][0], seg_map["Spine_Rear"][1])[0],
        C.point_to_segment_dist(p, seg_map["Spine_Mid"][0],  seg_map["Spine_Mid"][1])[0],
        C.point_to_segment_dist(p, seg_map["Chest"][0],      seg_map["Chest"][1])[0],
    )
    d_leg_min = min(d_front, d_hind)
    d_gate = 1.0 - C.smoothstep(0.22, 0.44, d_leg_min)
    lat_boost = C.smoothstep(0.18, 0.38, ax)
    socket_blend = C.smoothstep(-0.14, 0.18, d_torso - d_leg_min) * lat_boost * d_gate

    # Note: strictly zero leg weight on tail or far-out wing!
    leg_mask = max(free_limb, socket_blend) * leg_side_fade * leg_z_fade * leg_y_tail * (1.0 - wing_mask)
    # Keep front paw / hind paw completely pure on legs (below z=0.45, y < 0.15, |x| > 0.12)
    if p.z < 0.45 and p.y < 0.12 and ax > 0.12:
        leg_mask = 1.0

    # Front vs hind leg mixing (below z=0.58 there is a wide air gap, so clean choice!)
    if p.y < -0.62:
        w_f_ratio = 1.0
    elif p.y > -0.52:
        w_f_ratio = 0.0
    else:
        w_f_ratio = is_front_y / max(1e-6, is_front_y + is_hind_y)

    w_leg = {}
    if leg_mask > 1e-4:
        wf = capsule_weights(p, front_segs, power=4.2, eps=0.050) if w_f_ratio > 1e-4 else {}
        wh = capsule_weights(p, hind_segs,  power=4.2, eps=0.050) if (1.0 - w_f_ratio) > 1e-4 else {}
        for k, v in wf.items():
            w_leg[k] = w_leg.get(k, 0.0) + v * w_f_ratio
        for k, v in wh.items():
            w_leg[k] = w_leg.get(k, 0.0) + v * (1.0 - w_f_ratio)

    # Combine core + wing + leg smoothly (guaranteed sum = 1.0)
    out = {}
    core_share = max(0.0, 1.0 - wing_mask - leg_mask)
    for k, v in w_core.items():
        out[k] = out.get(k, 0.0) + v * core_share
    for k, v in w_wing.items():
        out[k] = out.get(k, 0.0) + v * wing_mask
    for k, v in w_leg.items():
        out[k] = out.get(k, 0.0) + v * leg_mask

    if not out:
        return {"Chest": 1.0}
    return out


def compute_all_weights(obj, arm_obj, bone_specs):
    seg_map = {bn: (Vector(h), Vector(t)) for bn, _, h, t in bone_specs}
    verts = obj.data.vertices
    weights = [None] * len(verts)

    # Identify welded islands to pin floating rings/ornaments/claw tips rigidly (zero shear!)
    islands = C.compute_welded_islands(obj, weld_dist=0.012)
    islands.sort(key=len, reverse=True)
    main_count = 0
    pinned_count = 0
    for isl in islands:
        if len(isl) < 400:
            # Small detached island (rune ring on tail, claw cap, tiny feather shard):
            # evaluate at island centroid so the entire rigid piece moves identically!
            c = Vector((0.0, 0.0, 0.0))
            for vi in isl:
                c += verts[vi].co
            c /= float(len(isl))
            cw = eval_point_weights(c, seg_map)
            # For the tail rune ring (y > 0.85), lock it cleanly to the single nearest tail bone
            if c.y > 0.85 and abs(c.x) < 0.35 and len(isl) >= 60:
                best_b = max((kv for kv in cw.items() if kv[0].startswith("Tail_")), key=lambda kv: kv[1], default=("Tail_2", 1.0))[0]
                cw = {best_b: 1.0}
            for vi in isl:
                weights[vi] = cw
            pinned_count += len(isl)
        else:
            for vi in isl:
                weights[vi] = eval_point_weights(verts[vi].co, seg_map)
            main_count += len(isl)

    print(f"[weights] main_verts={main_count}, pinned_island_verts={pinned_count}, islands={len(islands)}")
    return weights


# ── Exact world-axis to pose-bone local quaternion/location helpers ─────────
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


# ── Procedural animation evaluators (30fps, PURE smooth harmonics, NO abs(sin)!) ──
WX = (1.0, 0.0, 0.0)  # pitch: +X swings -Z (legs) toward +Y (back), +Y (tail) toward +Z (up), -Y (head) toward -Z (down)
WY = (0.0, 1.0, 0.0)  # roll/flap: +Y swings +X (Wing_L) toward -Z (downstroke)
WZ = (0.0, 0.0, 1.0)  # yaw


def smooth_stride_curve(phase):
    """
    Smooth asymmetric stride swing in [-1, +1] (zero cusps, C-infinity):
    slightly faster swing forward, strong steady drive backward.
    """
    return math.sin(phase) + 0.16 * math.sin(2.0 * phase - 0.5)


def leg_run_angles(t, phase_offset, is_front):
    """
    3-segment articulated dragon gallop angles (world-X pitch in deg) for (upper, lower, foot).
    All 3 joints flex smoothly across the stride with zero abs(sin) cusps.
    """
    ph = 2.0 * math.pi * ((t + phase_offset) % 1.0)
    sw = math.sin(ph)
    cw = math.cos(ph)
    # lift > 0 during swing forward phase (cw > 0 -> rising smoothly from stance into air)
    # Using smooth raised cosine: 0.5 * (1 + sin(ph + lag)) — C-infinity, zero cusp!
    lift = 0.5 * (1.0 + math.sin(ph - 0.25))

    if is_front:
        # Foreleg: upper reaches forward/up on lift and sweeps back on drive
        u = -16.0 * sw + 12.0 * lift - 4.0
        # Elbow flexes forward/up (-X on forward-angled forearm) on lift without straightening into ground
        l = -14.0 * lift + 10.0 * sw - 3.0 * cw
        # Keep wrist/paw level so neither front claws nor rear heel pad stab below z=0
        f = -0.95 * (u + l)
    else:
        # Digitigrade hind leg: powerful forward hip drive and hock propulsion
        u = -21.0 * sw - 3.0 * math.cos(2.0 * ph)
        # Knee/shin coils smoothly (+X) on recovery lift, drives straight (-X) on push-off
        l = 18.0 * lift + 12.0 * sw - 4.0 * cw + 2.0
        # Hock/foot keeps claws flat on stance and snaps back cleanly on lift
        f = -0.55 * (u + l) + 18.0 * lift - 6.0
    return u, l, f


def build_pose_evaluators(arm_obj):
    R = build_rest_basis_map(arm_obj)

    def eval_idle(t):
        ph = 2.0 * math.pi * t
        s1 = math.sin(ph)
        # Calm noble dragon breathing (peak-to-peak dz = 0.018m, <= 0.025m!)
        dz = 0.005 + 0.009 * s1
        pose = {
            "Spine_Rear": (wloc(R, "Spine_Rear", 0.0, 0.0, dz), wrot(R, "Spine_Rear", WX, 0.8 * s1)),
            "Spine_Mid":  (None, wrot(R, "Spine_Mid", WX, -0.6 * s1)),
            "Chest":      (None, wrot(R, "Chest", WX, -1.2 * s1)),
            "Neck_1":     (None, wrot_chain(R, "Neck_1", (WX, 2.0 * math.sin(ph - 0.35)), (WZ, 1.4 * s1))),
            "Neck_2":     (None, wrot_chain(R, "Neck_2", (WX, -1.8 * math.sin(ph - 0.65)), (WZ, 2.2 * math.sin(ph - 0.25)))),
            "Head":       (None, wrot_chain(R, "Head",   (WX, -1.4 * math.sin(ph - 0.90)), (WZ, 2.8 * math.sin(ph - 0.40)))),
            # Fluid slow resting tail S-wave carried slightly clear of ground
            "Tail_1":     (None, wrot_chain(R, "Tail_1", (WZ,  4.2 * math.sin(ph)),        (WX, 2.5 + 1.8 * math.sin(ph - 0.2)))),
            "Tail_2":     (None, wrot_chain(R, "Tail_2", (WZ,  6.5 * math.sin(ph - 0.85)), (WX, 1.8 + 2.6 * math.sin(ph - 1.0)))),
            "Tail_3":     (None, wrot_chain(R, "Tail_3", (WZ,  8.5 * math.sin(ph - 1.70)), (WX, 1.2 + 3.2 * math.sin(ph - 1.8)))),
            # Gentle noble wing breathing
            "Wing_L_1":   (None, wrot_chain(R, "Wing_L_1", (WY,  2.8 * s1), (WX, -1.0 * s1))),
            "Wing_L_2":   (None, wrot(R, "Wing_L_2", WY,  2.2 * math.sin(ph - 0.55))),
            "Wing_L_3":   (None, wrot(R, "Wing_L_3", WY,  3.0 * math.sin(ph - 1.10))),
            "Wing_R_1":   (None, wrot_chain(R, "Wing_R_1", (WY, -2.8 * s1), (WX, -1.0 * s1))),
            "Wing_R_2":   (None, wrot(R, "Wing_R_2", WY, -2.2 * math.sin(ph - 0.55))),
            "Wing_R_3":   (None, wrot(R, "Wing_R_3", WY, -3.0 * math.sin(ph - 1.10))),
        }
        # Slight counter-flex on legs so knees breathe softly while claws remain grounded at z=0
        leg_b = 1.2 * s1
        for suf in ("L", "R"):
            pose[f"Leg_F{suf}_1"] = (None, wrot(R, f"Leg_F{suf}_1", WX,  0.6 * leg_b))
            pose[f"Leg_F{suf}_2"] = (None, wrot(R, f"Leg_F{suf}_2", WX, -0.8 * leg_b))
            pose[f"Leg_F{suf}_3"] = (None, wrot(R, f"Leg_F{suf}_3", WX,  0.2 * leg_b))
            pose[f"Leg_B{suf}_1"] = (None, wrot(R, f"Leg_B{suf}_1", WX,  0.6 * leg_b))
            pose[f"Leg_B{suf}_2"] = (None, wrot(R, f"Leg_B{suf}_2", WX, -0.8 * leg_b))
            pose[f"Leg_B{suf}_3"] = (None, wrot(R, f"Leg_B{suf}_3", WX,  0.2 * leg_b))
        return pose

    def eval_run(t):
        ph = 2.0 * math.pi * t
        # Calm weighty quadruped gallop/prowl: peak-to-peak dz = 0.045m (±0.0226m, strictly <= 0.055m!)
        # Slight +0.022m stride lift keeps claw tips cleanly grazing ground at stance (no plunging).
        dz = 0.022 + 0.022 * math.sin(ph - 0.45) + 0.004 * math.sin(2.0 * ph)
        dy = -0.012 * math.cos(ph)
        # Body pitch flexes organically between hind propulsion and fore reach
        pelvis_pitch = 3.0 * math.sin(ph + 0.25)
        mid_pitch = -2.4 * math.sin(ph - 0.10)
        chest_pitch = -2.2 * math.sin(ph - 0.35)
        body_roll = 1.6 * math.sin(ph)

        # Rotary/half-bound gallop phases: FL leads FR slightly, BL/BR drive in counter-phase!
        fl_u, fl_l, fl_f = leg_run_angles(t, 0.00, True)
        fr_u, fr_l, fr_f = leg_run_angles(t, 0.16, True)
        bl_u, bl_l, bl_f = leg_run_angles(t, 0.50, False)
        br_u, br_l, br_f = leg_run_angles(t, 0.66, False)

        # Folded-back prowling wings subtly pumping with gallop stride
        w1_flap = 5.5 * math.sin(ph - 0.30)
        w2_flap = 4.0 * math.sin(ph - 0.85)
        w3_flap = 6.5 * math.sin(ph - 1.35)

        pose = {
            "Spine_Rear": (wloc(R, "Spine_Rear", 0.0, dy, dz), wrot_chain(R, "Spine_Rear", (WX, pelvis_pitch), (WY, body_roll))),
            "Spine_Mid":  (None, wrot(R, "Spine_Mid", WX, mid_pitch)),
            "Chest":      (None, wrot(R, "Chest", WX, chest_pitch)),
            # Neck & Head stabilize sightline with aggressive forward predatory lean
            "Neck_1":     (None, wrot_chain(R, "Neck_1", (WX, 5.5 + 2.8 * math.sin(ph - 0.70)), (WZ, 1.2 * math.sin(ph)))),
            "Neck_2":     (None, wrot_chain(R, "Neck_2", (WX, 2.5 - 2.2 * math.sin(ph - 1.00)), (WZ, -1.0 * math.sin(ph)))),
            "Head":       (None, wrot(R, "Head", WX, -5.0 - 1.8 * math.sin(ph - 1.25))),

            # Trailing whip S-wave carried clear of ground along Tail_1..3
            "Tail_1":     (None, wrot_chain(R, "Tail_1", (WX,  5.5 + 4.0 * math.sin(ph - 0.50)), (WZ, 5.0 * math.sin(ph - 0.3)))),
            "Tail_2":     (None, wrot_chain(R, "Tail_2", (WX,  4.0 + 5.5 * math.sin(ph - 1.35)), (WZ, 8.0 * math.sin(ph - 1.1)))),
            "Tail_3":     (None, wrot_chain(R, "Tail_3", (WX,  3.0 + 7.0 * math.sin(ph - 2.15)), (WZ, 10.5 * math.sin(ph - 1.9)))),

            "Wing_L_1":   (None, wrot_chain(R, "Wing_L_1", (WY,  w1_flap), (WX,  8.0 + 2.0 * math.sin(ph)))),
            "Wing_L_2":   (None, wrot(R, "Wing_L_2", WY,  w2_flap)),
            "Wing_L_3":   (None, wrot(R, "Wing_L_3", WY,  w3_flap)),
            "Wing_R_1":   (None, wrot_chain(R, "Wing_R_1", (WY, -w1_flap), (WX,  8.0 + 2.0 * math.sin(ph)))),
            "Wing_R_2":   (None, wrot(R, "Wing_R_2", WY, -w2_flap)),
            "Wing_R_3":   (None, wrot(R, "Wing_R_3", WY, -w3_flap)),

            "Leg_FL_1":   (None, wrot(R, "Leg_FL_1", WX, fl_u)),
            "Leg_FL_2":   (None, wrot(R, "Leg_FL_2", WX, fl_l)),
            "Leg_FL_3":   (None, wrot(R, "Leg_FL_3", WX, fl_f)),

            "Leg_FR_1":   (None, wrot(R, "Leg_FR_1", WX, fr_u)),
            "Leg_FR_2":   (None, wrot(R, "Leg_FR_2", WX, fr_l)),
            "Leg_FR_3":   (None, wrot(R, "Leg_FR_3", WX, fr_f)),

            "Leg_BL_1":   (None, wrot(R, "Leg_BL_1", WX, bl_u)),
            "Leg_BL_2":   (None, wrot(R, "Leg_BL_2", WX, bl_l)),
            "Leg_BL_3":   (None, wrot(R, "Leg_BL_3", WX, bl_f)),

            "Leg_BR_1":   (None, wrot(R, "Leg_BR_1", WX, br_u)),
            "Leg_BR_2":   (None, wrot(R, "Leg_BR_2", WX, br_l)),
            "Leg_BR_3":   (None, wrot(R, "Leg_BR_3", WX, br_f)),
        }
        return pose

    def eval_fly(t):
        ph = 2.0 * math.pi * t
        # Noble soaring wingbeat:
        #   Shoulder ±26° around +7° spread posture (-19° high regal V upstroke to +33° broad downstroke!).
        #   Quadrature elbow/wrist lag (-cos(ph)) cups/extends primaries wide on downstroke,
        #   and softly feathers down on upstroke — zero head pinch, zero vertical claw droop!
        #   Peak-to-peak dz = 0.060m (±0.030m, strictly <= 0.075m!)
        dz = 0.030 * math.sin(ph - 0.85)

        w1_deg =  7.0 + 26.0 * math.sin(ph)
        w1_row =  3.5 * math.cos(ph)
        w2_deg = -7.0 * math.cos(ph)
        w3_deg = -13.0 * math.cos(ph - 0.35)

        # Gentle wing-beat induced body pitch/undulation
        body_pitch = -2.2 + 1.8 * math.sin(ph - 0.45)

        # Subtle aerodynamic breathing sway on tucked articulated claws
        tuck_sway = 2.0 * math.sin(ph - 0.65)

        pose = {
            "Spine_Rear": (wloc(R, "Spine_Rear", 0.0, 0.0, dz), wrot(R, "Spine_Rear", WX, body_pitch)),
            "Spine_Mid":  (None, wrot(R, "Spine_Mid", WX, -1.2 * math.sin(ph - 0.70))),
            "Chest":      (None, wrot(R, "Chest", WX, 1.8 * math.sin(ph - 0.25))),

            # Regal soaring neck extended slightly forward/level
            "Neck_1":     (None, wrot(R, "Neck_1", WX, 9.0 - 1.8 * math.sin(ph - 0.50))),
            "Neck_2":     (None, wrot(R, "Neck_2", WX, 4.0 + 1.6 * math.sin(ph - 0.90))),
            "Head":       (None, wrot(R, "Head",   WX, -11.0 + 1.5 * math.sin(ph - 1.15))),

            # Graceful trailing tail wave leveled straight behind
            "Tail_1":     (None, wrot_chain(R, "Tail_1", (WX, 8.5 + 3.5 * math.sin(ph - 0.60)), (WZ, 3.0 * math.sin(ph)))),
            "Tail_2":     (None, wrot_chain(R, "Tail_2", (WX, 4.0 + 5.5 * math.sin(ph - 1.45)), (WZ, 4.5 * math.sin(ph - 0.9)))),
            "Tail_3":     (None, wrot_chain(R, "Tail_3", (WX, 1.5 + 7.5 * math.sin(ph - 2.30)), (WZ, 6.0 * math.sin(ph - 1.8)))),

            # Articulated 3-seg noble wingbeat (symmetric L/R mirror!)
            "Wing_L_1":   (None, wrot_chain(R, "Wing_L_1", (WY,  w1_deg), (WX, -w1_row))),
            "Wing_L_2":   (None, wrot_chain(R, "Wing_L_2", (WY,  w2_deg), (WX, -2.0 * math.cos(ph - 0.6)))),
            "Wing_L_3":   (None, wrot(R, "Wing_L_3", WY,  w3_deg)),

            "Wing_R_1":   (None, wrot_chain(R, "Wing_R_1", (WY, -w1_deg), (WX, -w1_row))),
            "Wing_R_2":   (None, wrot_chain(R, "Wing_R_2", (WY, -w2_deg), (WX, -2.0 * math.cos(ph - 0.6)))),
            "Wing_R_3":   (None, wrot(R, "Wing_R_3", WY, -w3_deg)),

            # Tucked articulated front claws (swept sleekly back under ribcage across all 3 joints!)
            "Leg_FL_1":   (None, wrot(R, "Leg_FL_1", WX,  42.0 + tuck_sway)),
            "Leg_FL_2":   (None, wrot(R, "Leg_FL_2", WX,  34.0 - 0.6 * tuck_sway)),
            "Leg_FL_3":   (None, wrot(R, "Leg_FL_3", WX,  18.0 + 1.0 * tuck_sway)),

            "Leg_FR_1":   (None, wrot(R, "Leg_FR_1", WX,  42.0 + tuck_sway)),
            "Leg_FR_2":   (None, wrot(R, "Leg_FR_2", WX,  34.0 - 0.6 * tuck_sway)),
            "Leg_FR_3":   (None, wrot(R, "Leg_FR_3", WX,  18.0 + 1.0 * tuck_sway)),

            # Tucked articulated hind claws (streamlined aft parallel to belly/tail!)
            "Leg_BL_1":   (None, wrot(R, "Leg_BL_1", WX,  32.0 + tuck_sway)),
            "Leg_BL_2":   (None, wrot(R, "Leg_BL_2", WX,  24.0 - 0.6 * tuck_sway)),
            "Leg_BL_3":   (None, wrot(R, "Leg_BL_3", WX,  18.0 + 1.0 * tuck_sway)),

            "Leg_BR_1":   (None, wrot(R, "Leg_BR_1", WX,  32.0 + tuck_sway)),
            "Leg_BR_2":   (None, wrot(R, "Leg_BR_2", WX,  24.0 - 0.6 * tuck_sway)),
            "Leg_BR_3":   (None, wrot(R, "Leg_BR_3", WX,  18.0 + 1.0 * tuck_sway)),
        }
        return pose

    return {"Idle": eval_idle, "Run": eval_run, "Fly": eval_fly}


def render_front_qa(obj, arm_obj, out_png):
    """Extra front (-Y) orthographic verification sheet to inspect wing symmetry and leg separation."""
    from PIL import Image, ImageDraw
    orig_mat = obj.data.materials[0]
    C.apply_render_textures_for_qa(obj, MOUNT_ID)
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_WORKBENCH"
    scene.render.resolution_x = 560
    scene.render.resolution_y = 420
    scene.render.image_settings.file_format = "PNG"
    scene.display.shading.light = "STUDIO"
    scene.display.shading.color_type = "TEXTURE"
    scene.display.shading.background_type = "VIEWPORT"
    scene.display.shading.background_color = (0.04, 0.04, 0.05)

    (x0, x1), (y0, y1), (z0, z1) = C.detect_mesh_bounds(obj)
    cx = 0.5 * (x0 + x1)
    cz = 0.5 * (z0 + z1)
    ortho = max(x1 - x0, (z1 - z0) * (560.0 / 420.0)) * 1.25

    cd = bpy.data.cameras.new("FrontQA")
    cd.type = "ORTHO"
    cd.ortho_scale = ortho
    co = bpy.data.objects.new("FrontQA", cd)
    scene.collection.objects.link(co)
    co.location = Vector((cx, y0 - 8.0, cz))
    co.rotation_euler = (Vector((cx, 0.0, cz)) - co.location).to_track_quat("-Z", "Y").to_euler()
    scene.camera = co

    frames = [
        ("FRONT Idle f1",       "Idle", 1,  True),
        ("FRONT Run f8",        "Run",  8,  True),
        ("FRONT Fly f11 DOWN",  "Fly",  11, True),
        ("FRONT Fly f31 UP",    "Fly",  31, True),
    ]
    tiles = []
    for label, aname, fr, draw_bones in frames:
        arm_obj.animation_data.action = bpy.data.actions[aname]
        scene.frame_set(fr)
        bpy.context.view_layer.update()
        tp = os.path.join(tempfile.gettempdir(), f"_draco_fqa_{fr}.png")
        scene.render.filepath = tp
        bpy.ops.render.render(write_still=True)
        im = Image.open(tp).convert("RGBA")
        d = ImageDraw.Draw(im)
        if draw_bones:
            w, h = im.size
            ww = ortho
            wh = ortho * (h / w)
            # Looking +Y with +Z up => +X is RIGHT
            def proj(pt):
                px = w * 0.5 + (pt.x - cx) / ww * w
                py = h * 0.5 - (pt.z - cz) / wh * h
                return (px, py)
            for pb in arm_obj.pose.bones:
                if pb.name == "Root":
                    continue
                p0 = proj(arm_obj.matrix_world @ pb.head)
                p1 = proj(arm_obj.matrix_world @ pb.tail)
                col = (255, 210, 70, 235)
                if "FL" in pb.name: col = (60, 235, 255, 240)
                elif "FR" in pb.name: col = (40, 140, 220, 210)
                elif "BL" in pb.name: col = (110, 255, 140, 240)
                elif "BR" in pb.name: col = (60, 165, 90, 210)
                elif "Tail" in pb.name: col = (230, 130, 255, 220)
                elif "Wing" in pb.name: col = (255, 190, 120, 235)
                d.line([p0, p1], fill=col, width=3)
                d.ellipse([p0[0]-4, p0[1]-4, p0[0]+4, p0[1]+4], fill=(255, 255, 255, 255), outline=col)
        d.rectangle([0, 0, im.size[0], 22], fill=(10, 10, 10, 210))
        d.text((8, 5), f"{MOUNT_ID} | {label}", fill=(240, 207, 134, 255))
        tiles.append(im)
        try: os.remove(tp)
        except OSError: pass

    sheet = Image.new("RGBA", (1120, 840), (8, 8, 8, 255))
    for i, t in enumerate(tiles):
        sheet.paste(t, ((i % 2) * 560, (i // 2) * 420))
    sheet.save(out_png)
    obj.data.materials[0] = orig_mat
    bpy.data.objects.remove(co, do_unlink=True)
    bpy.data.cameras.remove(cd, do_unlink=True)


def print_clip_metrics(arm_obj, eval_fns):
    """Measure exact Spine_Rear dz excursion, foot ground clearance, and wing shoulder swing."""
    deps = bpy.context.evaluated_depsgraph_get()
    for aname, f0, f1 in C.CLIP_SPECS:
        act = bpy.data.actions[aname]
        arm_obj.animation_data.action = act
        zs = []
        w1_zs = []
        fl_tip_zs = []
        bl_tip_zs = []
        for f in range(f0, f1 + 1):
            bpy.context.scene.frame_set(f)
            bpy.context.view_layer.update()
            sr = arm_obj.matrix_world @ arm_obj.pose.bones["Spine_Rear"].head
            zs.append(sr.z)
            wt = arm_obj.matrix_world @ arm_obj.pose.bones["Wing_L_3"].tail
            w1_zs.append(wt.z)
            fl = arm_obj.matrix_world @ arm_obj.pose.bones["Leg_FL_3"].tail
            bl = arm_obj.matrix_world @ arm_obj.pose.bones["Leg_BL_3"].tail
            fl_tip_zs.append(fl.z)
            bl_tip_zs.append(bl.z)
        dz_p2p = max(zs) - min(zs)
        dz_half = 0.5 * dz_p2p
        # Loop closure check
        bpy.context.scene.frame_set(f0)
        bpy.context.view_layer.update()
        p_start = {pb.name: (pb.location.copy(), pb.rotation_quaternion.copy()) for pb in arm_obj.pose.bones}
        bpy.context.scene.frame_set(f1)
        bpy.context.view_layer.update()
        max_loop_loc = max((arm_obj.pose.bones[n].location - p_start[n][0]).length for n in p_start)
        max_loop_ang = max(math.degrees(arm_obj.pose.bones[n].rotation_quaternion.rotation_difference(p_start[n][1]).angle) for n in p_start)
        print(
            f"[metrics] {aname:4s} f{f0}-{f1}: Spine_Rear dz_p2p={dz_p2p:.4f}m (±{dz_half:.4f}m), "
            f"WingTip Z[{min(w1_zs):.2f},{max(w1_zs):.2f}], "
            f"FL_tip Z[{min(fl_tip_zs):.2f},{max(fl_tip_zs):.2f}], "
            f"BL_tip Z[{min(bl_tip_zs):.2f},{max(bl_tip_zs):.2f}], "
            f"loop_err=({max_loop_loc:.5f}m, {max_loop_ang:.3f}deg)"
        )


def strip_textures_and_images(obj, mat_name):
    """Ensure the exported FBX has zero TEX_IMAGE nodes and zero bpy.data.images references."""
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
    print(
        f"[reimport] arm={arm.name} bones={len(bone_names)} verts={len(mesh.data.vertices)} "
        f"unw={unw} mats={mats} imgs={len(imgs)} packed={packed} tex_nodes={tex_nodes}"
    )
    print(f"[reimport] actions={acts}")
    print(f"[reimport] bone_list={bone_names}")
    assert unw == 0, f"Reimport has {unw} unweighted verts!"
    assert mats == [MAT_NAME], f"Unexpected material list: {mats}"
    assert len(imgs) == 0, f"Reimport has {len(imgs)} image refs: {[i.name for i in imgs]}"
    assert packed == 0, f"Reimport has {packed} packed images!"
    assert tex_nodes == 0, f"Reimport has {tex_nodes} TEX_IMAGE nodes!"


def main():
    obj = C.load_clean_mesh(SRC_FBX, MAT_NAME)
    strip_textures_and_images(obj, MAT_NAME)
    bone_specs = build_bone_specs()
    arm_obj = C.build_armature("Armature", bone_specs)

    weights = compute_all_weights(obj, arm_obj, bone_specs)
    bone_names = [bs[0] for bs in bone_specs]
    C.normalize_and_apply_weights(obj, arm_obj, bone_names, weights, "Chest")

    eval_fns = build_pose_evaluators(arm_obj)
    for clip_name, f0, f1 in C.CLIP_SPECS:
        C.bake_action(arm_obj, clip_name, f0, f1, eval_fns[clip_name])

    print_clip_metrics(arm_obj, eval_fns)
    val = C.validate_exported_rig(obj, arm_obj)
    print(f"[validate] {json.dumps(val)}")

    strip_textures_and_images(obj, MAT_NAME)
    C.export_mount_fbx(obj, arm_obj, OUT_FBX)
    print(f"[export] wrote {OUT_FBX} ({os.path.getsize(OUT_FBX)} bytes)")

    frames_info = [
        ("Idle f1 (rest+bones)",     "Idle", 1,  True),
        ("Run f8 (prowl stride A)",  "Run",  8,  True),
        ("Run f23 (prowl stride B)", "Run",  23, True),
        ("Fly f11 (downstroke)",     "Fly",  11, True),
        ("Fly f31 (upstroke)",       "Fly",  31, True),
        ("Run f15 (clean mesh)",     "Run",  15, False),
    ]
    C.render_pose_strip_qa(obj, arm_obj, MOUNT_ID, QA_PNG, frames_info)
    print(f"[qa] wrote {QA_PNG}")

    render_front_qa(obj, arm_obj, os.path.join(os.path.dirname(QA_PNG), f"{MOUNT_ID}_front_qa.png"))
    print(f"[qa] wrote {os.path.join(os.path.dirname(QA_PNG), MOUNT_ID + '_front_qa.png')}")

    verify_reimport(OUT_FBX)


if __name__ == "__main__":
    main()
