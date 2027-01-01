import math
import os
import sys
import json

import tempfile
_SCRIPTS_DIR = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
if _SCRIPTS_DIR not in sys.path:
    sys.path.insert(0, _SCRIPTS_DIR)
_REPO_ROOT = os.path.dirname(os.path.dirname(_SCRIPTS_DIR))
import bpy
from mathutils import Vector, Quaternion
import mount_anat_common as C

MOUNT_ID = "mount_capy_serafim"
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


def build_bone_specs():
    """
    Measured from Z-band / Y-band / X-band slicing + ortho armor medallion inspection
    of the clean static mount_capy_serafim.fbx (-Y forward, +X left, +Z up).
    Note: Hind legs BL (+X) and BR (-X) are sculpted staggered in rest pose (~0.14-0.22m Y offset),
    so each hind leg's 3-seg chain follows its OWN sculpted centerline accurately.
    """
    return [
        # Core axial chain (Spine sits centered under saddle seat)
        ("Root",     None,       (0.0,   0.00,  0.00), (0.0,   0.00,  1.18)),
        ("Spine",    "Root",     (0.0,   0.36,  1.22), (0.0,  -0.24,  1.28)),
        ("Chest",    "Spine",    (0.0,  -0.24,  1.28), (0.0,  -0.72,  1.44)),
        ("Neck",     "Chest",    (0.0,  -0.72,  1.44), (0.0,  -0.94,  1.72)),
        ("Head",     "Neck",     (0.0,  -0.94,  1.72), (0.0,  -1.55,  1.88)),
        ("Rump",     "Spine",    (0.0,   0.36,  1.22), (0.0,   1.42,  1.18)),

        # 2-segment wings (mounted behind saddle, bending at shoulder jewel & feather fan)
        ("Wing_L_1", "Spine",    ( 0.44,  0.38, 1.88), ( 0.66,  0.78, 2.34)),
        ("Wing_L_2", "Wing_L_1", ( 0.66,  0.78, 2.34), ( 0.95,  1.28, 2.94)),
        ("Wing_R_1", "Spine",    (-0.44,  0.38, 1.88), (-0.66,  0.78, 2.34)),
        ("Wing_R_2", "Wing_R_1", (-0.66,  0.78, 2.34), (-0.95,  1.28, 2.94)),

        # 3-segment Front Left leg: Shoulder (gold disc) -> Elbow (ruby) -> Wrist -> Toe tip
        ("Leg_FL_1", "Chest",    ( 0.42, -0.46, 1.12), ( 0.37, -0.32, 0.70)),
        ("Leg_FL_2", "Leg_FL_1", ( 0.37, -0.32, 0.70), ( 0.36, -0.41, 0.19)),
        ("Leg_FL_3", "Leg_FL_2", ( 0.36, -0.41, 0.19), ( 0.40, -0.74, 0.04)),

        # 3-segment Front Right leg
        ("Leg_FR_1", "Chest",    (-0.42, -0.46, 1.12), (-0.37, -0.32, 0.70)),
        ("Leg_FR_2", "Leg_FR_1", (-0.37, -0.32, 0.70), (-0.36, -0.41, 0.19)),
        ("Leg_FR_3", "Leg_FR_2", (-0.36, -0.41, 0.19), (-0.40, -0.74, 0.04)),

        # 3-segment Back Left leg (+X, sculpted slightly rearward): Hip -> Knee (ruby) -> Hock -> Toe tip
        ("Leg_BL_1", "Rump",     ( 0.42,  0.86, 1.06), ( 0.39,  1.00, 0.70)),
        ("Leg_BL_2", "Leg_BL_1", ( 0.39,  1.00, 0.70), ( 0.33,  1.34, 0.44)),
        ("Leg_BL_3", "Leg_BL_2", ( 0.33,  1.34, 0.44), ( 0.42,  0.94, 0.04)),

        # 3-segment Back Right leg (-X, sculpted slightly forward)
        ("Leg_BR_1", "Rump",     (-0.42,  0.84, 1.06), (-0.39,  0.92, 0.70)),
        ("Leg_BR_2", "Leg_BR_1", (-0.39,  0.92, 0.70), (-0.33,  1.20, 0.42)),
        ("Leg_BR_3", "Leg_BR_2", (-0.33,  1.20, 0.42), (-0.42,  0.74, 0.04)),
    ]


def gauss(d, sigma):
    t = d / sigma
    return math.exp(-(t * t))


def compute_weights(obj, arm_obj, bone_specs):
    seg_map = {name: (Vector(h), Vector(t)) for name, _, h, t in bone_specs}
    deform_bones = [name for name, _, _, _ in bone_specs if name != "Root"]
    core_bones = ["Spine", "Chest", "Neck", "Head", "Rump"]
    leg_groups = {
        "FL": ["Leg_FL_1", "Leg_FL_2", "Leg_FL_3"],
        "FR": ["Leg_FR_1", "Leg_FR_2", "Leg_FR_3"],
        "BL": ["Leg_BL_1", "Leg_BL_2", "Leg_BL_3"],
        "BR": ["Leg_BR_1", "Leg_BR_2", "Leg_BR_3"],
    }
    wing_groups = {
        "L": ["Wing_L_1", "Wing_L_2"],
        "R": ["Wing_R_1", "Wing_R_2"],
    }

    islands = sorted(C.compute_welded_islands(obj, weld_dist=0.012), key=len, reverse=True)
    main_island = set(islands[0])
    verts = obj.data.vertices
    weights = [None] * len(verts)

    # Small floating islands: rigid single-bone assignment
    for isl in islands[1:]:
        pts = [verts[i].co for i in isl]
        c = sum(pts, Vector((0.0, 0.0, 0.0))) / float(len(pts))
        if abs(c.y - 0.05) < 0.25 and c.z > 1.95:
            # Saddle handlebar / side-mirror knobs right behind ears
            best_b = "Spine"
        else:
            best_b = "Spine"
            best_d = 1e9
            for bn in deform_bones:
                # Strict L/R separation for limbs & wings
                if ("_L" in bn or "FL" in bn or "BL" in bn) and c.x < -0.02:
                    continue
                if ("_R" in bn or "FR" in bn or "BR" in bn) and c.x > 0.02:
                    continue
                # Prevent front saddle parts from grabbing wings
                if bn.startswith("Wing_") and c.y < 0.28:
                    continue
                # Keep shoulder pauldron medallion nicely tied to upper front leg
                a, b = seg_map[bn]
                d, _ = C.point_to_segment_dist(c, a, b)
                if d < best_d:
                    best_d = d
                    best_b = bn
        wdict = {best_b: 1.0}
        for i in isl:
            weights[i] = wdict

    # Main connected mesh island: smooth anatomical zones + sharp capsule blending
    for i in main_island:
        p = verts[i].co
        ax = abs(p.x)

        # 1) Core weights (Spine / Chest / Neck / Head / Rump)
        core_w = {}
        d_spine, _ = C.point_to_segment_dist(p, *seg_map["Spine"])
        d_chest, _ = C.point_to_segment_dist(p, *seg_map["Chest"])
        d_neck, _  = C.point_to_segment_dist(p, *seg_map["Neck"])
        d_head, _  = C.point_to_segment_dist(p, *seg_map["Head"])
        d_rump, _  = C.point_to_segment_dist(p, *seg_map["Rump"])

        core_w["Spine"] = gauss(d_spine, 0.28)
        core_w["Chest"] = gauss(d_chest, 0.26)
        core_w["Neck"]  = gauss(d_neck,  0.20)
        core_w["Head"]  = gauss(d_head,  0.26)
        core_w["Rump"]  = gauss(d_rump,  0.30)

        # Keep head/ears/snout cohesive on Head (continuous smoothstep, no cliff!)
        head_boost = C.smoothstep(-0.56, -0.96, p.y) * C.smoothstep(1.42, 1.66, p.z)
        if head_boost > 1e-5:
            for kb in ("Spine", "Chest", "Rump"):
                core_w[kb] *= (1.0 - head_boost)
            core_w["Neck"] *= (1.0 - 0.80 * head_boost)
            core_w["Head"] += 3.5 * head_boost

        # Keep saddle seat firmly on Spine so rider doesn't drift (continuous smoothstep!)
        sad_boost = (
            C.smoothstep(-0.38, -0.08, p.y)
            * C.smoothstep(0.52, 0.24, p.y)
            * C.smoothstep(1.18, 1.40, p.z)
            * C.smoothstep(0.50, 0.30, ax)
        )
        if sad_boost > 1e-5:
            core_w["Spine"] += 2.5 * sad_boost

        # Guarantee non-zero core fallback
        s_core = sum(core_w.values())
        if s_core < 1e-8:
            core_w = {"Spine": 1.0}
            s_core = 1.0
        for kb in list(core_w.keys()):
            core_w[kb] /= s_core

        # 2) Wing mask & weights (strict L/R, detached gap above z=2.00)
        wing_mask = 0.0
        wing_w = {}
        if p.y >= 0.24 and p.z >= 1.54 and ax >= 0.34:
            side = "L" if p.x >= 0.0 else "R"
            wb1, wb2 = wing_groups[side]
            dw1, tw1 = C.point_to_segment_dist(p, *seg_map[wb1])
            dw2, tw2 = C.point_to_segment_dist(p, *seg_map[wb2])

            if p.z >= 2.02 and p.y >= 0.34:
                wing_mask = 1.0
            elif ax >= 0.56 and p.z >= 1.78 and p.y >= 0.40:
                wing_mask = 1.0
            else:
                wing_mask = (
                    C.smoothstep(0.36, 0.48, ax)
                    * C.smoothstep(0.24, 0.44, p.y)
                    * C.smoothstep(1.52, 1.80, p.z)
                )

            # Blend smoothly between Wing_1 and Wing_2 along wing axis
            # Project onto overall wing direction (base -> tip)
            base_pt = seg_map[wb1][0]
            mid_pt  = seg_map[wb1][1]
            tip_pt  = seg_map[wb2][1]
            axis = tip_pt - base_pt
            t_all = (p - base_pt).dot(axis) / axis.length_squared
            t_mid = (mid_pt - base_pt).dot(axis) / axis.length_squared
            w2 = C.smoothstep(t_mid - 0.14, t_mid + 0.14, t_all)
            # Also blend by distance near mid feather skirt
            g1 = gauss(dw1, 0.26)
            g2 = gauss(dw2, 0.26)
            dg = g2 / max(g1 + g2, 1e-8)
            w2_mix = 0.65 * w2 + 0.35 * dg
            wing_w[wb1] = 1.0 - w2_mix
            wing_w[wb2] = w2_mix

        # 3) Leg mask & weights (strict quadrant isolation, 100% CONTINUOUS masks — NO hard z cliff!)
        leg_mask = 0.0
        leg_w = {}
        quad = None
        if p.x > 0.04 and p.y < 0.14 and p.z < 1.32:
            quad = "FL"
        elif p.x < -0.04 and p.y < 0.14 and p.z < 1.32:
            quad = "FR"
        elif p.x > 0.04 and p.y > 0.36 and p.z < 1.28:
            quad = "BL"
        elif p.x < -0.04 and p.y > 0.36 and p.z < 1.28:
            quad = "BR"

        if quad is not None:
            lb1, lb2, lb3 = leg_groups[quad]
            dl1, _ = C.point_to_segment_dist(p, *seg_map[lb1])
            dl2, _ = C.point_to_segment_dist(p, *seg_map[lb2])
            dl3, _ = C.point_to_segment_dist(p, *seg_map[lb3])
            dmin = min(dl1, dl2, dl3)

            # Continuous height mask (1.0 everywhere below z=0.52, fades gently into belly/shoulder)
            low_leg = C.smoothstep(0.70, 0.48, p.z)
            if quad.startswith("F"):
                # Front legs: exclude breastplate (y < -0.92) & rear mid-belly (y > -0.02) ONLY on upper shoulder!
                ymask = C.smoothstep(-0.96, -0.76, p.y) * C.smoothstep(0.14, -0.26, p.y)
                zmask = C.smoothstep(1.30, 1.00, p.z)
                xmask = C.smoothstep(0.10, 0.30, ax)
                prox  = C.smoothstep(0.48, 0.22, dmin)
                # Everything below belly line (z < 0.50) on front half is 100% leg — NEVER fade at toes y=-0.79!
                leg_mask = max(low_leg * C.smoothstep(0.16, -0.10, p.y),
                               ymask * zmask * xmask * prox)
            else:
                # Hind legs: rear hock (y > 1.05, z < 0.72) is pure leg even at |x|=0.18!
                ymask = C.smoothstep(0.36, 0.60, p.y)
                zmask = C.smoothstep(1.26, 0.96, p.z)
                xmask = C.smoothstep(0.10, 0.30, ax)
                prox  = C.smoothstep(0.48, 0.22, dmin)
                hock_protrude = C.smoothstep(0.90, 1.12, p.y) * C.smoothstep(0.78, 0.56, p.z)
                leg_mask = max(low_leg * ymask, hock_protrude, ymask * zmask * xmask * prox)

            # Segment selection within the leg: smooth armor-hinge blending (prevents sharp tearing)
            sigma_seg = 0.12
            wl1 = gauss(dl1, sigma_seg)
            wl2 = gauss(dl2, sigma_seg)
            wl3 = gauss(dl3, sigma_seg)

            # Smooth height transition guards so toes never grab thigh and belly crease stays on _1!
            if quad.startswith("F"):
                # Keep upper armpit/belly transition on Leg_F*_1 (avoid direct Leg_F*_2 <-> Spine shear!)
                if p.z > 0.44:
                    elbow_fade = C.smoothstep(0.74, 0.44, p.z)
                    wl2 *= max(elbow_fade, C.smoothstep(0.28, 0.46, ax) * C.smoothstep(0.84, 0.66, p.z))
                    wl3 *= C.smoothstep(0.48, 0.30, p.z)
                if p.z < 0.14:
                    wl1 *= 0.0
                    wl2 *= C.smoothstep(0.10, 0.20, p.z)
                if p.y < -0.52 and p.z < 0.24:
                    wl3 += 0.7 * C.smoothstep(-0.48, -0.60, p.y) * C.smoothstep(0.24, 0.14, p.z)
            else:
                # Knee at z=0.70, Hock at z=0.42..0.44
                if p.z > 0.48:
                    knee_fade = C.smoothstep(0.78, 0.48, p.z)
                    wl2 *= max(knee_fade, C.smoothstep(0.28, 0.44, ax) * C.smoothstep(0.86, 0.68, p.z))
                    wl3 *= C.smoothstep(0.54, 0.38, p.z)
                if p.z < 0.32:
                    wl1 *= 0.0
                    wl2 *= C.smoothstep(0.26, 0.40, p.z)

            sl = wl1 + wl2 + wl3
            if sl < 1e-8:
                best_l = min([(dl1, lb1), (dl2, lb2), (dl3, lb3)], key=lambda kv: kv[0])[1]
                leg_w = {best_l: 1.0}
            else:
                leg_w = {lb1: wl1 / sl, lb2: wl2 / sl, lb3: wl3 / sl}

        # Combine core + wing + leg
        out = {}
        rem_after_wing = 1.0 - wing_mask
        eff_leg = leg_mask * rem_after_wing
        eff_core = max(0.0, 1.0 - wing_mask - eff_leg)
        if wing_mask > 1e-5:
            for k, v in wing_w.items():
                out[k] = out.get(k, 0.0) + v * wing_mask
        if eff_leg > 1e-5:
            for k, v in leg_w.items():
                out[k] = out.get(k, 0.0) + v * eff_leg
        if eff_core > 1e-5:
            for k, v in core_w.items():
                out[k] = out.get(k, 0.0) + v * eff_core
        weights[i] = out

    # Topology-aware Laplacian smoothing on main_island (eliminates localized armpit/hock/wing seam spikes)
    adj = {i: [] for i in main_island}
    for e in obj.data.edges:
        a, b = e.vertices[0], e.vertices[1]
        if a in adj and b in adj:
            adj[a].append(b)
            adj[b].append(a)
    for _ in range(7):
        new_w = {}
        for i in main_island:
            nbrs = adj[i]
            if not nbrs:
                new_w[i] = weights[i]
                continue
            p = verts[i].co
            # Keep crisp pure paws & upper detached wing feathers sharp
            if p.z < 0.16 or p.z > 2.22:
                new_w[i] = weights[i]
                continue
            alpha = 0.50
            acc = {k: v * (1.0 - alpha) for k, v in weights[i].items()}
            inv_n = alpha / float(len(nbrs))
            side_sgn = 1.0 if p.x >= 0.0 else -1.0
            for j in nbrs:
                for k, v in weights[j].items():
                    # Enforce strict L/R separation during smoothing
                    if ("FL" in k or "BL" in k or "_L" in k) and side_sgn < 0.0:
                        continue
                    if ("FR" in k or "BR" in k or "_R" in k) and side_sgn > 0.0:
                        continue
                    acc[k] = acc.get(k, 0.0) + v * inv_n
            s = sum(acc.values())
            if s > 1e-8:
                for k in acc:
                    acc[k] /= s
                new_w[i] = acc
            else:
                new_w[i] = weights[i]
        for i, wd in new_w.items():
            weights[i] = wd

    C.normalize_and_apply_weights(obj, arm_obj, [b[0] for b in bone_specs], weights, "Spine")


def make_world_rot_helper(arm_obj):
    rest_rot = {}
    for b in arm_obj.data.bones:
        rest_rot[b.name] = b.matrix_local.to_3x3().copy()

    def wrot(bname, rx_deg=0.0, ry_deg=0.0, rz_deg=0.0):
        """
        Rotation in bone's parent-aligned world rest orientation (+X left, +Y back, +Z up).
        - rx_deg > 0 around +X: downward leg swings BACK (+Y); forward spine/head pitches DOWN (-Z).
        - ry_deg > 0 around +Y: +X left wing sweeps DOWN/OUT (-Z); -X right wing sweeps UP/IN (+Z).
        - rz_deg > 0 around +Z: yaw left (counter-clockwise viewed from top).
        """
        B = rest_rot[bname]
        R_w = C.rot_xyz_deg(rx_deg, ry_deg, rz_deg).to_matrix()
        return (B.inverted() @ R_w @ B).to_quaternion()

    def wloc(bname, dx=0.0, dy=0.0, dz=0.0):
        B = rest_rot[bname]
        return B.inverted() @ Vector((dx, dy, dz))

    return wrot, wloc


def smooth_swing(phase_rad):
    """C2-smooth swing envelope in [0, 1], peak 1 at phase=3*pi/2, flat 0 at phase=pi/2. Zero cusps!"""
    s = 0.5 - 0.5 * math.sin(phase_rad)
    return s * s * (3.0 - 2.0 * s)


def bake_all_clips(arm_obj):
    wrot, wloc = make_world_rot_helper(arm_obj)
    TWO_PI = 2.0 * math.pi

    # 1) IDLE (1..61, 2.0s @ 30fps): serene breathing, subtle head look, calm wing flutter, planted paws
    def eval_idle(t):
        th = TWO_PI * t
        s1 = math.sin(th)
        c1 = math.cos(th)
        dz = 0.008 * s1  # 0.016m total calm breathing heave
        pose = {
            "Spine":    (wloc("Spine", 0.0, 0.0, dz), wrot("Spine", 0.6 * s1, 0.3 * math.sin(th - 0.6), 0.0)),
            "Chest":    (None, wrot("Chest", -0.8 * math.sin(th - 0.35), 0.0, 0.5 * s1)),
            "Neck":     (None, wrot("Neck", -1.2 * math.sin(th - 0.5), 0.0, 1.4 * c1)),
            "Head":     (None, wrot("Head",  1.5 * math.sin(th - 0.8), 0.6 * s1, 2.4 * math.sin(th + 0.4))),
            "Rump":     (None, wrot("Rump", -0.7 * math.sin(th - 0.3), 0.0, -0.4 * s1)),
            "Wing_L_1": (None, wrot("Wing_L_1", 0.6 * s1,  3.6 * math.sin(th - 0.2), -1.2 * s1)),
            "Wing_L_2": (None, wrot("Wing_L_2", 0.8 * c1,  5.2 * math.sin(th - 0.8), -1.0 * c1)),
            "Wing_R_1": (None, wrot("Wing_R_1", 0.6 * s1, -3.6 * math.sin(th - 0.2),  1.2 * s1)),
            "Wing_R_2": (None, wrot("Wing_R_2", 0.8 * c1, -5.2 * math.sin(th - 0.8),  1.0 * c1)),
        }
        return pose

    # 2) RUN (1..31, 1.0s @ 30fps): smooth cheerful diagonal trot (FL+BR vs FR+BL)
    #    ZERO abs(sin) cusps! Pure smooth harmonics; Spine worldZ Δ = 0.036m (<= 0.045m).
    def eval_run(t):
        th = TWO_PI * t
        # Gentle 2x footfall heave peaking right at mid-swing passing (t=0.25, 0.75 -> sin(2θ-π/2)=+1)
        dz = 0.028 + 0.018 * (-math.cos(2.0 * th))  # range [0.010, 0.046], Δ = 0.036m!
        pose = {
            "Spine": (
                wloc("Spine", 0.0, 0.0, dz),
                wrot("Spine", 2.0 * math.sin(2.0 * th + 0.3), 1.5 * math.sin(th), 0.8 * math.cos(th)),
            ),
            "Chest": (None, wrot("Chest", -1.4 * math.sin(2.0 * th + 0.1), -0.8 * math.sin(th), -1.6 * math.cos(th))),
            "Rump":  (None, wrot("Rump",   1.6 * math.sin(2.0 * th - 0.3),  0.8 * math.sin(th),  1.6 * math.cos(th))),
            "Neck":  (None, wrot("Neck",  -2.6 * math.sin(2.0 * th - 0.1),  0.0,  1.2 * math.cos(th))),
            "Head":  (None, wrot("Head",  -2.4 * math.sin(2.0 * th - 0.5),  0.5 * math.sin(th),  0.8 * math.sin(th))),

            # Cheerful buoyant wing flutter synchronized to the trot stride
            "Wing_L_1": (None, wrot("Wing_L_1", 1.5 * math.sin(2.0 * th),  6.0 + 7.0 * math.sin(2.0 * th - 0.4), -2.0 * math.cos(2.0 * th))),
            "Wing_L_2": (None, wrot("Wing_L_2", 1.5 * math.cos(2.0 * th),  3.5 + 8.5 * math.sin(2.0 * th - 1.0), -1.5 * math.sin(2.0 * th))),
            "Wing_R_1": (None, wrot("Wing_R_1", 1.5 * math.sin(2.0 * th), -6.0 - 7.0 * math.sin(2.0 * th - 0.4),  2.0 * math.cos(2.0 * th))),
            "Wing_R_2": (None, wrot("Wing_R_2", 1.5 * math.cos(2.0 * th), -3.5 - 8.5 * math.sin(2.0 * th - 1.0),  1.5 * math.sin(2.0 * th))),
        }

        # Diagonal trot phases: (FL + BR) = 0.0, (FR + BL) = 0.5
        for side, phi in (("FL", 0.0), ("FR", 0.5)):
            p = TWO_PI * (t + phi)
            bend = smooth_swing(p)
            # Natural dorsiflexion during swing (-18° wrist) keeps long flat toes cleanly above z=0!
            sh_rx = -22.0 * math.cos(p) - 14.0 * bend
            el_rx = 46.0 * bend + 3.0 * (0.5 + 0.5 * math.cos(p))
            wr_rx = -18.0 * bend + 6.0 * (0.5 - 0.5 * math.cos(p))
            pose[f"Leg_{side}_1"] = (None, wrot(f"Leg_{side}_1", sh_rx, 0.0, 0.0))
            pose[f"Leg_{side}_2"] = (None, wrot(f"Leg_{side}_2", el_rx, 0.0, 0.0))
            pose[f"Leg_{side}_3"] = (None, wrot(f"Leg_{side}_3", wr_rx, 0.0, 0.0))

        for side, phi in (("BL", 0.5), ("BR", 0.0)):
            p = TWO_PI * (t + phi)
            bend = smooth_swing(p)
            hip_rx  = -22.0 * math.cos(p) - 5.0 * bend
            knee_rx = 34.0 * bend - 5.0 * (0.5 - 0.5 * math.cos(p))
            hock_rx = -32.0 * bend + 14.0 * (0.5 - 0.5 * math.cos(p)) - 4.0 * (0.5 + 0.5 * math.cos(p))
            pose[f"Leg_{side}_1"] = (None, wrot(f"Leg_{side}_1", hip_rx,  0.0, 0.0))
            pose[f"Leg_{side}_2"] = (None, wrot(f"Leg_{side}_2", knee_rx, 0.0, 0.0))
            pose[f"Leg_{side}_3"] = (None, wrot(f"Leg_{side}_3", hock_rx, 0.0, 0.0))

        return pose

    # 3) FLY (1..41, 1.333s @ 30fps): graceful seraphim winged glide with tucked bent legs
    #    Spine worldZ Δ = 0.056m (<= 0.065m). Smooth majestic wingbeat with wrist lag.
    def eval_fly(t):
        th = TWO_PI * t
        dz = 0.028 * math.sin(th - 0.55)  # Δ = 0.056m <= 0.065m
        flap1 = 12.0 + 22.0 * math.sin(th)            # [-10°, +34°] noble soaring dihedral
        flap2 =  8.0 + 20.0 * math.sin(th - 0.80)     # smooth wrist/feather phase lag
        sweep1 = -6.5 * math.cos(th)
        pitch2 = -5.0 * math.cos(th - 0.80)

        pose = {
            "Spine": (
                wloc("Spine", 0.0, 0.0, dz),
                wrot("Spine", -3.2 + 1.8 * math.sin(th), 1.3 * math.sin(th), 0.0),
            ),
            "Chest": (None, wrot("Chest", 1.2 * math.sin(th - 0.3), -0.5 * math.sin(th), 0.0)),
            "Neck":  (None, wrot("Neck",  2.2 + 1.4 * math.sin(th - 0.5), 0.0, 0.0)),
            "Head":  (None, wrot("Head",  1.6 - 1.0 * math.sin(th - 0.4), 0.4 * math.cos(th), 0.0)),
            "Rump":  (None, wrot("Rump",  1.8 + 1.2 * math.sin(th - 0.7), 0.0, 0.0)),

            "Wing_L_1": (None, wrot("Wing_L_1", -3.0 * math.sin(th),  flap1,  sweep1)),
            "Wing_L_2": (None, wrot("Wing_L_2",  pitch2,              flap2, -4.0 * math.cos(th - 0.80))),
            "Wing_R_1": (None, wrot("Wing_R_1", -3.0 * math.sin(th), -flap1, -sweep1)),
            "Wing_R_2": (None, wrot("Wing_R_2",  pitch2,             -flap2,  4.0 * math.cos(th - 0.80))),
        }

        # Tucked bent legs with gentle aerodynamic breathing sway across ALL 3 joints
        for side, sgn in (("FL", 0.0), ("FR", 0.2)):
            sw = math.sin(th - 0.4 - sgn)
            sw2 = math.sin(th - 0.8 - sgn)
            pose[f"Leg_{side}_1"] = (None, wrot(f"Leg_{side}_1", 24.0 + 3.0 * sw,  0.0, 0.0))
            pose[f"Leg_{side}_2"] = (None, wrot(f"Leg_{side}_2", 42.0 + 3.0 * sw2, 0.0, 0.0))
            pose[f"Leg_{side}_3"] = (None, wrot(f"Leg_{side}_3", 20.0 + 2.5 * sw2, 0.0, 0.0))

        for side, sgn in (("BL", 0.0), ("BR", 0.2)):
            sw = math.sin(th - 0.6 - sgn)
            sw2 = math.sin(th - 1.0 - sgn)
            pose[f"Leg_{side}_1"] = (None, wrot(f"Leg_{side}_1",  20.0 + 3.0 * sw,  0.0, 0.0))
            pose[f"Leg_{side}_2"] = (None, wrot(f"Leg_{side}_2",  26.0 + 2.5 * sw2, 0.0, 0.0))
            pose[f"Leg_{side}_3"] = (None, wrot(f"Leg_{side}_3", -16.0 + 2.5 * sw2, 0.0, 0.0))

        return pose

    C.bake_action(arm_obj, "Idle", 1, 61, eval_idle)
    C.bake_action(arm_obj, "Run",  1, 31, eval_run)
    C.bake_action(arm_obj, "Fly",  1, 41, eval_fly)


def render_extended_qa(obj, arm_obj, out_png):
    """Renders 8-panel QA sheet: side profiles + Front Fly check with colored bone overlays."""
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
    cy = 0.5 * (y0 + y1)
    cz = 0.5 * (z0 + z1)
    ortho = max(y1 - y0, (z1 - z0) * (560.0 / 420.0)) * 1.24

    cam_data = bpy.data.cameras.new("QACam2")
    cam_data.type = "ORTHO"
    cam_data.ortho_scale = ortho
    cam_obj = bpy.data.objects.new("QACam2", cam_data)
    scene.collection.objects.link(cam_obj)
    scene.camera = cam_obj

    panels = [
        ("Idle f1 (rest + bones)",  "Idle", 1,  "side", True),
        ("Run f1 (FL reach/BL pk)", "Run",  1,  "side", True),
        ("Run f8 (mid-stance/sw)",  "Run",  8,  "side", True),
        ("Run f16 (FR reach/BR)",   "Run",  16, "side", True),
        ("Run f24 (FL swing tuck)", "Run",  24, "side", True),
        ("Fly f11 (downstroke)",    "Fly",  11, "side", True),
        ("Fly f31 (upstroke)",      "Fly",  31, "side", True),
        ("Fly f11 FRONT (wings)",   "Fly",  11, "front", True),
    ]

    tiles = []
    for label, aname, frame, view, draw_bones in panels:
        arm_obj.animation_data.action = bpy.data.actions[aname]
        scene.frame_set(frame)
        bpy.context.view_layer.update()

        if view == "side":
            cam_obj.location = (x1 + 8.0, cy, cz)
            cam_obj.rotation_euler = (Vector((0.0, cy, cz)) - cam_obj.location).to_track_quat("-Z", "Y").to_euler()
        else:
            cam_obj.location = (cx, y0 - 8.0, cz)
            cam_obj.rotation_euler = (Vector((cx, 0.0, cz)) - cam_obj.location).to_track_quat("-Z", "Y").to_euler()

        tmp_p = os.path.join(tempfile.gettempdir(), f"_qa_capy_{aname}_{frame}_{view}.png")
        scene.render.filepath = tmp_p
        bpy.ops.render.render(write_still=True)
        im = Image.open(tmp_p).convert("RGBA")
        w, h = im.size
        world_w = ortho
        world_h = ortho * (h / w)
        d = ImageDraw.Draw(im)

        # Ground line z=0 on side/front views
        gz_py = h * 0.5 - (0.0 - cz) / world_h * h
        d.line([(0, gz_py), (w, gz_py)], fill=(180, 140, 80, 140), width=1)

        if draw_bones:
            def proj(pt):
                if view == "side":
                    px = w * 0.5 + (pt.y - cy) / world_w * w
                else:
                    # camera at -Y looking +Y, +Z up => right = (+Y)x(+Z) = (+X, 0, 0)
                    px = w * 0.5 + (pt.x - cx) / world_w * w
                py = h * 0.5 - (pt.z - cz) / world_h * h
                return (px, py)

            for pb in arm_obj.pose.bones:
                if pb.name == "Root":
                    continue
                p0 = proj(arm_obj.matrix_world @ pb.head)
                p1 = proj(arm_obj.matrix_world @ pb.tail)
                col = (255, 210, 70, 235)
                if "FL" in pb.name:   col = (60, 235, 255, 240)
                elif "FR" in pb.name: col = (40, 140, 220, 190)
                elif "BL" in pb.name: col = (110, 255, 140, 240)
                elif "BR" in pb.name: col = (60, 165, 90, 190)
                elif "Wing" in pb.name: col = (255, 150, 220, 230)
                d.line([p0, p1], fill=col, width=3)
                d.ellipse([p0[0]-4, p0[1]-4, p0[0]+4, p0[1]+4], fill=(255, 255, 255, 255), outline=col)
                d.ellipse([p1[0]-3, p1[1]-3, p1[0]+3, p1[1]+3], fill=col)

        d.rectangle([0, 0, w, 22], fill=(10, 10, 12, 220))
        d.text((8, 5), f"{MOUNT_ID} | {label}", fill=(240, 207, 134, 255))
        tiles.append(im)
        os.remove(tmp_p)

    cols = 2
    rows = (len(tiles) + 1) // 2
    sheet = Image.new("RGBA", (cols * 560, rows * 420), (8, 8, 10, 255))
    for i, t in enumerate(tiles):
        sheet.paste(t, ((i % cols) * 560, (i // cols) * 420))
    os.makedirs(os.path.dirname(out_png), exist_ok=True)
    sheet.save(out_png)
    obj.data.materials[0] = orig_mat
    bpy.data.objects.remove(cam_obj, do_unlink=True)
    bpy.data.cameras.remove(cam_data, do_unlink=True)


def motion_metrics(obj, arm_obj):
    deps = bpy.context.evaluated_depsgraph_get()
    stats = {}
    for aname, f0, f1 in C.CLIP_SPECS:
        arm_obj.animation_data.action = bpy.data.actions[aname]
        zs = []
        min_vz = 1e9
        max_vz_frame = None
        min_vz_frame = None
        bone_deg_ranges = {}
        first_rot = {}
        for f in range(f0, f1 + 1):
            bpy.context.scene.frame_set(f)
            bpy.context.view_layer.update()
            sp = arm_obj.pose.bones["Spine"]
            zs.append((arm_obj.matrix_world @ sp.head).z)
            # Sample mesh min Z every 2 frames for speed
            if f % 2 == 1 or f == f1:
                ev = obj.evaluated_get(deps)
                me = ev.to_mesh()
                mz = min(v.co.z for v in me.vertices)
                ev.to_mesh_clear()
                if mz < min_vz:
                    min_vz = mz
                    min_vz_frame = f
            for pb in arm_obj.pose.bones:
                if pb.name == "Root":
                    continue
                q = pb.rotation_quaternion.normalized()
                ang = math.degrees(2.0 * math.acos(max(-1.0, min(1.0, abs(q.w)))))
                bone_deg_ranges.setdefault(pb.name, []).append(ang)
        # Check second-difference smoothness on Spine Z (catch cusps!)
        dzs = [zs[k+1] - zs[k] for k in range(len(zs)-1)]
        d2zs = [abs(dzs[k+1] - dzs[k]) for k in range(len(dzs)-1)]
        stats[aname] = {
            "spine_dz": round(max(zs) - min(zs), 4),
            "spine_z_range": [round(min(zs), 4), round(max(zs), 4)],
            "spine_max_d2z": round(max(d2zs), 5),
            "mesh_min_z": round(min_vz, 4),
            "mesh_min_z_frame": min_vz_frame,
            "leg_wing_deg_span": {
                bn: round(max(vs) - min(vs), 1)
                for bn, vs in bone_deg_ranges.items()
                if bn.startswith("Leg_") or bn.startswith("Wing_") or bn in ("Spine", "Chest", "Neck", "Head", "Rump")
            },
        }
    return stats


def main():
    obj = C.load_clean_mesh(SRC_FBX, MAT_NAME)
    obj.name = MOUNT_ID
    bone_specs = build_bone_specs()
    arm_obj = C.build_armature("Armature", bone_specs)
    compute_weights(obj, arm_obj, bone_specs)
    bake_all_clips(arm_obj)

    val = C.validate_exported_rig(obj, arm_obj)
    metrics = motion_metrics(obj, arm_obj)
    # Strip any orphan images before export (matches clean repo FBX invariant: IMAGES=0, PACKED=0)
    for img in list(bpy.data.images):
        bpy.data.images.remove(img, do_unlink=True)
    C.export_mount_fbx(obj, arm_obj, OUT_FBX)
    render_extended_qa(obj, arm_obj, OUT_QA)

    print("VALIDATION:", json.dumps(val, indent=2))
    print("METRICS:", json.dumps(metrics, indent=2))
    print("EXPORTED:", OUT_FBX, "SIZE:", os.path.getsize(OUT_FBX))
    print("QA_PNG:", OUT_QA, "SIZE:", os.path.getsize(OUT_QA))


if __name__ == "__main__":
    main()
