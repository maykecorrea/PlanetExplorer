import os, sys, math, json
import tempfile
_SCRIPTS_DIR = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
if _SCRIPTS_DIR not in sys.path:
    sys.path.insert(0, _SCRIPTS_DIR)
_REPO_ROOT = os.path.dirname(os.path.dirname(_SCRIPTS_DIR))
import bpy
from mathutils import Vector, Quaternion, Matrix
from PIL import Image, ImageDraw
import mount_anat_common as mac

MOUNT_ID = "mount_cosmic_macaw"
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

# ---------------------------------------------------------------------------
# 1. Measured Anatomical Skeleton (Blender Z-up, -Y forward, +X left)
# ---------------------------------------------------------------------------
# Measured from Z/Y/X slicing of clean static mount_cosmic_macaw.fbx:
#   Bounds: X[-1.947, +1.950], Y[-1.663, +1.660], Z[0.001, 2.309]
#   Body/Saddle: Y in [-0.75, +0.15], Z ~ 0.85..1.25 (rider stirrups ~ Y=-0.50, Z=0.72)
#   Neck/Head: collar at Y=-0.88; skull/beak junction Y=-1.04; beak tip Y=-1.66
#   Wings (L/R symmetric, rest dihedral ~+30° above horizontal):
#     Shoulder (±0.28, -0.58, 1.14)
#     Carpal Wrist apex (±0.78, -0.76, 1.56)  [leading edge peaks at |X|=0.78..0.85, Y=-0.98]
#     Mid-Primary (±1.32, -0.70, 1.78)
#     Primary Tip (±1.88, -0.62, 2.02)
#   Talons (zygodactyl tucked under belly, clean gap around X=0.0):
#     L center X=+0.105 (X[+0.039,+0.182]), R center X=-0.100 (X[-0.175,-0.030])
#     Thigh/hip pocket -> ankle/tarsus -> claw/toes
#   Tail (long sloped macaw fan down to Z=0.001 at Y=+1.66):
#     Tail_1 (0, +0.20, 0.78) -> Tail_2 (0, +0.68, 0.49) -> Tail_3 (0, +1.18, 0.22) -> (0, +1.64, 0.02)

BONE_SPECS = [
    ("Root",       None,       ( 0.000,  0.000, 0.000), ( 0.000,  0.000, 1.050)),
    ("Body",       "Root",     ( 0.000,  0.100, 0.900), ( 0.000, -0.520, 1.180)),
    ("Neck",       "Body",     ( 0.000, -0.580, 1.200), ( 0.000, -1.030, 1.160)),
    ("Head",       "Neck",     ( 0.000, -1.030, 1.160), ( 0.000, -1.580, 1.040)),

    ("Tail_1",     "Body",     ( 0.000,  0.200, 0.780), ( 0.000,  0.680, 0.490)),
    ("Tail_2",     "Tail_1",   ( 0.000,  0.680, 0.490), ( 0.000,  1.180, 0.220)),
    ("Tail_3",     "Tail_2",   ( 0.000,  1.180, 0.220), ( 0.000,  1.640, 0.020)),

    ("Wing_L_1",   "Body",     ( 0.280, -0.580, 1.140), ( 0.780, -0.760, 1.560)),
    ("Wing_L_2",   "Wing_L_1", ( 0.780, -0.760, 1.560), ( 1.320, -0.700, 1.780)),
    ("Wing_L_3",   "Wing_L_2", ( 1.320, -0.700, 1.780), ( 1.880, -0.620, 2.020)),

    ("Wing_R_1",   "Body",     (-0.280, -0.580, 1.140), (-0.780, -0.760, 1.560)),
    ("Wing_R_2",   "Wing_R_1", (-0.780, -0.760, 1.560), (-1.320, -0.700, 1.780)),
    ("Wing_R_3",   "Wing_R_2", (-1.320, -0.700, 1.780), (-1.880, -0.620, 2.020)),

    ("Talon_L_1",  "Body",     ( 0.105, -0.180, 0.770), ( 0.105, -0.230, 0.650)),
    ("Talon_L_2",  "Talon_L_1",( 0.105, -0.230, 0.650), ( 0.105, -0.160, 0.560)),
    ("Talon_L_3",  "Talon_L_2",( 0.105, -0.160, 0.560), ( 0.105, -0.030, 0.500)),

    ("Talon_R_1",  "Body",     (-0.100, -0.180, 0.770), (-0.100, -0.230, 0.650)),
    ("Talon_R_2",  "Talon_R_1",(-0.100, -0.230, 0.650), (-0.100, -0.160, 0.560)),
    ("Talon_R_3",  "Talon_R_2",(-0.100, -0.160, 0.560), (-0.100, -0.030, 0.500)),
]

BONE_MAP = {name: (parent, Vector(h), Vector(t)) for name, parent, h, t in BONE_SPECS}
BONE_NAMES = [b[0] for b in BONE_SPECS]

# ---------------------------------------------------------------------------
# 2. Anatomical Skinning Weights
# ---------------------------------------------------------------------------
def eval_vertex_weights(co):
    x, y, z = co.x, co.y, co.z
    ax = abs(x)
    w = {}

    # --- Wing weight (strict L/R, chord-aware spanwise blending so trailing feathers don't tear) ---
    side = "L" if x >= 0.0 else "R"
    # Exclude tail (y > 0.08) and beak/head (y < -1.10)
    wing_y_mask = mac.smoothstep(0.08, -0.18, y) * mac.smoothstep(-1.12, -0.96, y)
    # Near shoulder (ax in 0.24..0.42), protect lower stirrups (y <= -0.34, z < 0.96) on Body,
    # while letting inner trailing secondaries behind the stirrups (y > -0.34, z >= 0.78) belong cleanly to Wing_1.
    stirrup_blend = mac.smoothstep(-0.26, -0.42, y)  # 0 behind stirrups, 1 in stirrup zone
    z_lo = 0.75 * (1.0 - stirrup_blend) + 0.92 * stirrup_blend
    z_hi = 0.90 * (1.0 - stirrup_blend) + 1.12 * stirrup_blend
    wing_z_mask = mac.smoothstep(z_lo, z_hi, z)
    wing_x_lo = 0.24 * (1.0 - mac.smoothstep(1.22, 1.38, z)) + 0.19 * mac.smoothstep(1.22, 1.38, z)
    wing_x_mask = mac.smoothstep(wing_x_lo, 0.43, ax)
    # Outside torso/stirrups (ax >= 0.46, y <= 0.04, z >= 0.80) is 100% wing
    pure_wing = mac.smoothstep(0.38, 0.46, ax) * mac.smoothstep(0.06, -0.06, y) * mac.smoothstep(0.75, 0.88, z)
    w_wing = max(wing_x_mask * wing_y_mask * wing_z_mask, pure_wing)

    if w_wing > 1e-4:
        # Slight feather-fan offset: trailing feathers pivot subtly inboard with parent bone
        ax_eff = ax + 0.035 * (y + 0.68)
        # Split cleanly at carpal wrist (0.78) and outer primaries (1.32)
        t12 = mac.smoothstep(0.62, 0.94, ax_eff)
        t23 = mac.smoothstep(1.14, 1.50, ax_eff)
        w1 = 1.0 - t12
        w2 = t12 * (1.0 - t23)
        w3 = t23
        if w1 > 1e-4: w[f"Wing_{side}_1"] = w.get(f"Wing_{side}_1", 0.0) + w_wing * w1
        if w2 > 1e-4: w[f"Wing_{side}_2"] = w.get(f"Wing_{side}_2", 0.0) + w_wing * w2
        if w3 > 1e-4: w[f"Wing_{side}_3"] = w.get(f"Wing_{side}_3", 0.0) + w_wing * w3

    # --- Remainder goes to axial/talon anatomy ---
    rem = max(0.0, 1.0 - w_wing)
    if rem > 1e-4:
        # Strict talon mask: excludes centerline belly seam (|x| < 0.028) and upper tail root (y > 0.005),
        # while capturing the entire low hanging rear claw toe (z < 0.60, y <= 0.025) on Talon_3.
        tal_z = mac.smoothstep(0.75, 0.66, z)
        low_claw = mac.smoothstep(0.65, 0.58, z)
        y_r0 = -0.002 * (1.0 - low_claw) + 0.055 * low_claw
        y_r1 = -0.048 * (1.0 - low_claw) + 0.020 * low_claw
        tal_y = mac.smoothstep(-0.36, -0.31, y) * mac.smoothstep(y_r0, y_r1, y)
        tal_x = mac.smoothstep(0.018, 0.044, ax) * mac.smoothstep(0.24, 0.18, ax)
        w_tal = rem * tal_z * tal_y * tal_x

        if w_tal > 1e-4:
            ts = "L" if x >= 0.0 else "R"
            p = Vector((x, y, z))
            # Cohesive segment capsule distances keep curled anterior & rear toes solid
            scores = {}
            for seg in (1, 2, 3):
                bn = f"Talon_{ts}_{seg}"
                _, h, t = BONE_MAP[bn]
                d, _ = mac.point_to_segment_dist(p, h, t)
                scores[bn] = 1.0 / ((d + 0.050) ** 3.0)
            if z > 0.66:
                scores[f"Talon_{ts}_1"] *= 1.0 + 3.0 * mac.smoothstep(0.66, 0.73, z)
            ss = sum(scores.values())
            for bn, sc in scores.items():
                w[bn] = w.get(bn, 0.0) + w_tal * (sc / ss)
            rem -= w_tal

    if rem > 1e-4:
        # Tail fan (starts cleanly behind rump/saddle at y > 0.08, below z=1.02)
        w_tail = rem * mac.smoothstep(0.08, 0.28, y) * mac.smoothstep(1.06, 0.88, z)
        if w_tail > 1e-4:
            y_eff = y - 0.05 * ax
            t12 = mac.smoothstep(0.52, 0.84, y_eff)
            t23 = mac.smoothstep(1.02, 1.34, y_eff)
            w1 = 1.0 - t12
            w2 = t12 * (1.0 - t23)
            w3 = t23
            if w1 > 1e-4: w["Tail_1"] = w.get("Tail_1", 0.0) + w_tail * w1
            if w2 > 1e-4: w["Tail_2"] = w.get("Tail_2", 0.0) + w_tail * w2
            if w3 > 1e-4: w["Tail_3"] = w.get("Tail_3", 0.0) + w_tail * w3
            rem -= w_tail

    if rem > 1e-4:
        # Body -> Neck -> Head along -Y forward axis
        # Saddle/stirrups live at Y in [-0.72, -0.25]; lock solidly to Body!
        t_neck = mac.smoothstep(-0.66, -0.88, y)
        t_head = mac.smoothstep(-0.96, -1.14, y)
        wb = 1.0 - t_neck
        wn = t_neck * (1.0 - t_head)
        wh = t_head
        if wb > 1e-4: w["Body"] = w.get("Body", 0.0) + rem * wb
        if wn > 1e-4: w["Neck"] = w.get("Neck", 0.0) + rem * wn
        if wh > 1e-4: w["Head"] = w.get("Head", 0.0) + rem * wh

    return w


def build_weights(obj):
    verts = obj.data.vertices
    weights = [eval_vertex_weights(v.co) for v in verts]
    # Pin small detached islands (len <= 50) rigidly 1.0 to dominant bone at centroid
    islands = mac.compute_welded_islands(obj, weld_dist=0.012)
    pinned = 0
    for isl in islands:
        if len(isl) <= 50:
            ctr = sum((verts[i].co for i in isl), Vector((0, 0, 0))) / len(isl)
            cw = eval_vertex_weights(ctr)
            dom = max(cw.items(), key=lambda kv: kv[1])[0] if cw else "Body"
            for i in isl:
                weights[i] = {dom: 1.0}
            pinned += 1
    print(f"Islands total={len(islands)}, rigidly pinned small islands={pinned}")
    return weights


# ---------------------------------------------------------------------------
# 3. World-Axis Local Pose Helper (bug-proof independent of bone roll!)
# ---------------------------------------------------------------------------
def build_pose_helpers(arm_obj):
    rest_inv = {}
    for b in arm_obj.data.bones:
        rest_inv[b.name] = b.matrix_local.to_3x3().normalized().inverted()

    def wrot(bname, rx_deg=0.0, ry_deg=0.0, rz_deg=0.0):
        """Compose world-axis rotations (X pitch, Y roll/flap, Z yaw/sweep) in bone local space."""
        ri = rest_inv[bname]
        q = Quaternion((1.0, 0.0, 0.0, 0.0))
        if abs(rz_deg) > 1e-6:
            q = q @ Quaternion((ri @ Vector((0.0, 0.0, 1.0))).normalized(), math.radians(rz_deg))
        if abs(ry_deg) > 1e-6:
            q = q @ Quaternion((ri @ Vector((0.0, 1.0, 0.0))).normalized(), math.radians(ry_deg))
        if abs(rx_deg) > 1e-6:
            q = q @ Quaternion((ri @ Vector((1.0, 0.0, 0.0))).normalized(), math.radians(rx_deg))
        return q.normalized()

    def wloc(bname, dx=0.0, dy=0.0, dz=0.0):
        """Convert desired world-space translation offset (dx,dy,dz) into pose bone local location."""
        return rest_inv[bname] @ Vector((dx, dy, dz))

    return wrot, wloc


# ---------------------------------------------------------------------------
# 4. Smooth Dignified Avian Animations (30fps, exact loop closure)
# ---------------------------------------------------------------------------
# Axis convention (right-hand rule, world coords: -Y fwd, +Y tail, +X Left, +Z up):
#   +X pitch: -Y (head/nose) DOWN, +Y (tail) UP, -Z (talons) TUCK BACK (+Y)!
#   -X pitch: -Y (head/nose) UP,   +Y (tail) DOWN, -Z (talons) REACH FWD (-Y)!
#   Wing_L (+X side): +Y = FLAP DOWN (-Z), -Y = FLAP UP (+Z), +Z = SWEEP BACK, +X = LE DOWN (pronate)
#   Wing_R (-X side): -Y = FLAP DOWN (-Z), +Y = FLAP UP (+Z), -Z = SWEEP BACK, +X = LE DOWN (pronate)
# Note: Rest wing dihedral is ~+30° UP above horizontal!
#   So flap_deg = +30° puts Wing_1 horizontal; +54° sweeps down -24°; -6° lifts to +36°!

def make_idle_eval(wrot, wloc):
    def eval_fn(t):
        p = 2.0 * math.pi * t
        s1 = math.sin(p)
        c1 = math.cos(p)
        s2 = math.sin(2.0 * p)
        # Gentle poised soaring/hover breathing: head & tail dz <= 0.032m!
        dz = 0.014 * s1
        body_rx = 0.8 * math.sin(p - 0.35)
        body_ry = 0.8 * s1
        body_rz = 0.6 * c1

        # Wings: majestic calm hover glide (slow gentle rise/fall around ~+16° above horizontal)
        flap1 = 13.0 + 7.5 * math.sin(p - 0.25)
        flap2 = 4.0 + 5.5 * math.sin(p - 0.75)   # soft wrist wave
        flap3 = -2.0 + 6.5 * math.sin(p - 1.25)  # airy primary tip ripple
        feath1 = 2.5 * math.cos(p - 0.25)
        swp2 = 2.5 * math.sin(p - 0.75)

        # Neck & Head: alert royal macaw look-around (counter-stabilized pitch)
        neck_rx = -1.2 * math.sin(p - 0.4) - 0.8 * body_rx
        neck_rz = 2.2 * s1
        head_rx = -1.5 * math.sin(p - 0.65)
        head_rz = 3.8 * math.sin(p - 0.25)
        head_ry = 1.4 * s2

        # Tail: lifted +4.5° so tip clears ground comfortably, gentle balancing fan wave
        tail1_rx = 4.5 + 2.5 * math.sin(p - 0.50)
        tail2_rx = 2.5 + 3.2 * math.sin(p - 1.05)
        tail3_rx = 1.5 + 3.8 * math.sin(p - 1.60)
        tail_rz  = 1.2 * s1

        # Talons: gently tucked poised aerial curl (child angles add -> keep sum ~13°, zero belly clip!)
        tal1 = 4.0 + 1.8 * math.sin(p - 0.3)
        tal2 = 5.0 + 2.2 * math.sin(p - 0.6)
        tal3 = 4.0 + 2.0 * math.sin(p - 0.9)

        return {
            "Body":      (wloc("Body", 0.0, 0.0, dz), wrot("Body", body_rx, body_ry, body_rz)),
            "Neck":      (None, wrot("Neck", neck_rx, 0.0, neck_rz)),
            "Head":      (None, wrot("Head", head_rx, head_ry, head_rz)),
            "Tail_1":    (None, wrot("Tail_1", tail1_rx, 0.0, tail_rz * 0.5)),
            "Tail_2":    (None, wrot("Tail_2", tail2_rx, 0.0, tail_rz * 0.8)),
            "Tail_3":    (None, wrot("Tail_3", tail3_rx, 0.0, tail_rz * 1.1)),

            "Wing_L_1":  (None, wrot("Wing_L_1", feath1,  flap1,  2.0)),
            "Wing_L_2":  (None, wrot("Wing_L_2", feath1 * 0.4,  flap2,  swp2)),
            "Wing_L_3":  (None, wrot("Wing_L_3", 0.0,     flap3,  1.5 * math.sin(p - 1.2))),
            "Wing_R_1":  (None, wrot("Wing_R_1", feath1, -flap1, -2.0)),
            "Wing_R_2":  (None, wrot("Wing_R_2", feath1 * 0.4, -flap2, -swp2)),
            "Wing_R_3":  (None, wrot("Wing_R_3", 0.0,    -flap3, -1.5 * math.sin(p - 1.2))),

            "Talon_L_1": (None, wrot("Talon_L_1", tal1,  1.0, -1.0)),
            "Talon_L_2": (None, wrot("Talon_L_2", tal2,  0.0,  0.0)),
            "Talon_L_3": (None, wrot("Talon_L_3", tal3,  0.0,  0.0)),
            "Talon_R_1": (None, wrot("Talon_R_1", tal1, -1.0,  1.0)),
            "Talon_R_2": (None, wrot("Talon_R_2", tal2,  0.0,  0.0)),
            "Talon_R_3": (None, wrot("Talon_R_3", tal3,  0.0,  0.0)),
        }
    return eval_fn


def make_run_eval(wrot, wloc):
    def eval_fn(t):
        # 1.0s brisk dignified cruise flight (30fps, f1..31)
        # t=0..0.5 DOWNSTROKE (wrist open/extended!); t=0.5..1.0 UPSTROKE (wrist folds!)
        p = 2.0 * math.pi * t
        s = math.sin(p)
        c = math.cos(p)
        # Smooth C^inf wrist fold: 0.00 at mid-downstroke (t=0.25), 1.00 at mid-upstroke (t=0.75)
        up_fold = (0.5 * (1.0 - math.sin(p - 0.08))) ** 1.35
        dn_vel = s

        # Calm rider bounce: BOTH Body head AND Body tail dz <= 0.050m (strictly <= 0.055m!)
        dz = -0.019 * math.cos(p - 0.35)
        body_rx = 0.85 * math.sin(p - 0.30) + 0.8
        body_ry = 0.9 * s

        # Wing_1: smooth arc from -2° (+32° high) to +42° (-12° below horizontal)
        flap1 = 20.0 - 22.0 * c
        # Wing_2 (carpal wrist!): straight/open (-7°) on downstroke; gull-wing fold (+22°) on upstroke!
        flap2 = -7.0 + 29.0 * up_fold + 2.5 * math.sin(p - 1.2)
        # Wing_3 (outer primary tips!): lags downstroke with gentle aero tip curl
        flap3 = 2.0 - 15.0 * math.sin(p - 0.55)
        feath1 = 6.0 * dn_vel
        swp1 = 3.5 * math.sin(p - 0.20)
        swp2 = 5.5 * up_fold

        # Counter-stabilized avian head/neck (rock steady forward sightline!)
        neck_rx = -0.75 * body_rx + 1.0 * math.sin(p - 0.70)
        head_rx = -0.35 * body_rx - 0.9 * math.sin(p - 0.90)

        # Tail: elevated +8° streaming horizontally behind macaw + smooth traveling ripple
        tail1_rx = 8.0 + 3.0 * math.sin(p - 0.60)
        tail2_rx = 4.0 + 4.0 * math.sin(p - 1.25)
        tail3_rx = 2.0 + 4.8 * math.sin(p - 1.90)

        # Talons: neatly bent & tucked across ALL 3 joints (cumulative ~25°, ZERO belly clip!)
        tal1 = 8.0 + 2.0 * math.sin(p - 0.45)
        tal2 = 10.0 + 2.5 * math.sin(p - 0.85)
        tal3 = 7.0 + 2.2 * math.sin(p - 1.20)

        return {
            "Body":      (wloc("Body", 0.0, 0.0, dz), wrot("Body", body_rx, body_ry, 0.0)),
            "Neck":      (None, wrot("Neck", neck_rx, 0.0, 0.0)),
            "Head":      (None, wrot("Head", head_rx, 0.0, 0.0)),
            "Tail_1":    (None, wrot("Tail_1", tail1_rx, 0.0, 0.0)),
            "Tail_2":    (None, wrot("Tail_2", tail2_rx, 0.0, 0.0)),
            "Tail_3":    (None, wrot("Tail_3", tail3_rx, 0.0, 0.0)),

            "Wing_L_1":  (None, wrot("Wing_L_1", feath1,  flap1,  swp1)),
            "Wing_L_2":  (None, wrot("Wing_L_2", feath1 * 0.4,  flap2,  swp2)),
            "Wing_L_3":  (None, wrot("Wing_L_3", 0.0,     flap3,  4.0 * up_fold)),
            "Wing_R_1":  (None, wrot("Wing_R_1", feath1, -flap1, -swp1)),
            "Wing_R_2":  (None, wrot("Wing_R_2", feath1 * 0.4, -flap2, -swp2)),
            "Wing_R_3":  (None, wrot("Wing_R_3", 0.0,    -flap3, -4.0 * up_fold)),

            "Talon_L_1": (None, wrot("Talon_L_1", tal1,  1.2, -1.2)),
            "Talon_L_2": (None, wrot("Talon_L_2", tal2,  0.0,  0.0)),
            "Talon_L_3": (None, wrot("Talon_L_3", tal3,  0.0,  0.0)),
            "Talon_R_1": (None, wrot("Talon_R_1", tal1, -1.2,  1.2)),
            "Talon_R_2": (None, wrot("Talon_R_2", tal2,  0.0,  0.0)),
            "Talon_R_3": (None, wrot("Talon_R_3", tal3,  0.0,  0.0)),
        }
    return eval_fn


def make_fly_eval(wrot, wloc):
    def eval_fn(t):
        # 1.33s majestic deep soaring wingbeat (30fps, f1..41)
        p = 2.0 * math.pi * t
        s = math.sin(p)
        c = math.cos(p)
        # Smooth C^inf wrist fold: 0.00 at mid-downstroke (t=0.25), 1.00 at mid-upstroke (t=0.75)
        up_fold = (0.5 * (1.0 - math.sin(p - 0.08))) ** 1.35
        dn_vel = s

        # Dignified lift pulse: BOTH Body head AND Body tail dz <= 0.070m (strictly <= 0.075m!)
        dz = -0.026 * math.cos(p - 0.35)
        body_rx = 1.0 * math.sin(p - 0.30) + 1.2
        body_ry = 1.1 * s

        # Wing_1: majestic full stroke from -6° (+36° high upstroke) to +52° (-22° deep downstroke)
        flap1 = 23.0 - 29.0 * c
        # Wing_2 (carpal wrist!): broad open extension (-10°) on downstroke; iconic gull-wing M-fold (+30°) on upstroke!
        flap2 = -10.0 + 40.0 * up_fold + 3.0 * math.sin(p - 1.20)
        # Wing_3 (primary tips!): graceful whip flexing back/up on downstroke load, trailing down on upstroke
        flap3 = 3.0 - 18.0 * math.sin(p - 0.60)
        feath1 = 7.5 * dn_vel
        swp1 = 5.0 * math.sin(p - 0.20)
        swp2 = 8.0 * up_fold

        # Regal stabilized head & neck
        neck_rx = -0.80 * body_rx + 1.2 * math.sin(p - 0.70)
        head_rx = -0.35 * body_rx - 1.0 * math.sin(p - 0.90)

        # Elevated streaming macaw tail with dignified wave
        tail1_rx = 11.0 + 3.8 * math.sin(p - 0.60)
        tail2_rx = 5.0 + 4.8 * math.sin(p - 1.25)
        tail3_rx = 2.5 + 5.8 * math.sin(p - 1.90)

        # Sleek streamlined avian talon tuck across ALL 3 joints (cumulative ~32°, ZERO belly clip!)
        tal1 = 10.0 + 2.2 * math.sin(p - 0.45)
        tal2 = 13.0 + 2.8 * math.sin(p - 0.85)
        tal3 = 9.0 + 2.5 * math.sin(p - 1.20)

        return {
            "Body":      (wloc("Body", 0.0, 0.0, dz), wrot("Body", body_rx, body_ry, 0.0)),
            "Neck":      (None, wrot("Neck", neck_rx, 0.0, 0.0)),
            "Head":      (None, wrot("Head", head_rx, 0.0, 0.0)),
            "Tail_1":    (None, wrot("Tail_1", tail1_rx, 0.0, 0.0)),
            "Tail_2":    (None, wrot("Tail_2", tail2_rx, 0.0, 0.0)),
            "Tail_3":    (None, wrot("Tail_3", tail3_rx, 0.0, 0.0)),

            "Wing_L_1":  (None, wrot("Wing_L_1", feath1,  flap1,  swp1)),
            "Wing_L_2":  (None, wrot("Wing_L_2", feath1 * 0.45,  flap2,  swp2)),
            "Wing_L_3":  (None, wrot("Wing_L_3", 0.0,     flap3,  5.5 * up_fold)),
            "Wing_R_1":  (None, wrot("Wing_R_1", feath1, -flap1, -swp1)),
            "Wing_R_2":  (None, wrot("Wing_R_2", feath1 * 0.45, -flap2, -swp2)),
            "Wing_R_3":  (None, wrot("Wing_R_3", 0.0,    -flap3, -5.5 * up_fold)),

            "Talon_L_1": (None, wrot("Talon_L_1", tal1,  1.5, -1.5)),
            "Talon_L_2": (None, wrot("Talon_L_2", tal2,  0.0,  0.0)),
            "Talon_L_3": (None, wrot("Talon_L_3", tal3,  0.0,  0.0)),
            "Talon_R_1": (None, wrot("Talon_R_1", tal1, -1.5,  1.5)),
            "Talon_R_2": (None, wrot("Talon_R_2", tal2,  0.0,  0.0)),
            "Talon_R_3": (None, wrot("Talon_R_3", tal3,  0.0,  0.0)),
        }
    return eval_fn


# ---------------------------------------------------------------------------
# 5. Extended Diagnostics + Multi-View QA Sheet
# ---------------------------------------------------------------------------
def diagnose_motion_and_stretch(obj, arm_obj):
    deps = bpy.context.evaluated_depsgraph_get()
    edge_pairs = [(e.vertices[0], e.vertices[1]) for e in obj.data.edges]
    rest_len = [(obj.data.vertices[a].co - obj.data.vertices[b].co).length for a, b in edge_pairs]
    report = {}
    for aname, f0, f1 in mac.CLIP_SPECS:
        arm_obj.animation_data.action = bpy.data.actions[aname]
        root_zs, body_hzs, body_tzs, min_zs = [], [], [], []
        worst_edges = []
        max_st = 1.0
        max_st_info = ""
        for f in range(f0, f1 + 1):
            bpy.context.scene.frame_set(f)
            bpy.context.view_layer.update()
            mw = arm_obj.matrix_world
            pb_root = arm_obj.pose.bones["Root"]
            pb_body = arm_obj.pose.bones["Body"]
            root_zs.append((mw @ pb_root.head).z)
            body_hzs.append((mw @ pb_body.head).z)
            body_tzs.append((mw @ pb_body.tail).z)
            if f in (f0, f0 + (f1-f0)//4, f0 + (f1-f0)//2, f0 + 3*(f1-f0)//4, f1):
                ev = obj.evaluated_get(deps)
                me = ev.to_mesh()
                min_zs.append(min(v.co.z for v in me.vertices))
                for (a, b), rl in zip(edge_pairs, rest_len):
                    if rl < 0.015:
                        continue
                    dl = (me.vertices[a].co - me.vertices[b].co).length
                    ratio = dl / rl
                    if ratio > max_st:
                        max_st = ratio
                        ca = obj.data.vertices[a].co
                        cb = obj.data.vertices[b].co
                        max_st_info = f"{aname} f{f} e{a}-{b} {rl:.3f}->{dl:.3f} at ({0.5*(ca.x+cb.x):+.2f},{0.5*(ca.y+cb.y):+.2f},{0.5*(ca.z+cb.z):.2f})"
                    if ratio > 2.2:
                        ca = obj.data.vertices[a].co
                        worst_edges.append((ratio, f, a, b, round(ca.x,2), round(ca.y,2), round(ca.z,2), round(rl,3), round(dl,3)))
                ev.to_mesh_clear()
        worst_edges.sort(reverse=True)
        # Check exact loop closure: frame f0 vs f1
        arm_obj.animation_data.action = bpy.data.actions[aname]
        bpy.context.scene.frame_set(f0)
        bpy.context.view_layer.update()
        pose0 = {pb.name: (arm_obj.matrix_world @ pb.tail).copy() for pb in arm_obj.pose.bones}
        bpy.context.scene.frame_set(f1)
        bpy.context.view_layer.update()
        loop_err = max(((arm_obj.matrix_world @ pb.tail) - pose0[pb.name]).length for pb in arm_obj.pose.bones)
        report[aname] = {
            "root_dz": round(max(root_zs) - min(root_zs), 5),
            "body_head_dz": round(max(body_hzs) - min(body_hzs), 4),
            "body_tail_dz": round(max(body_tzs) - min(body_tzs), 4),
            "mesh_min_z": round(min(min_zs), 4),
            "loop_err_m": round(loop_err, 5),
            "max_stretch": round(max_st, 2),
            "max_stretch_info": max_st_info,
            "top_stretch": worst_edges[:5],
        }
    return report


def render_macaw_qa_sheet(obj, arm_obj, out_png):
    orig_mat = obj.data.materials[0]
    mac.apply_render_textures_for_qa(obj, MOUNT_ID)
    scene = bpy.context.scene
    scene.render.engine = 'BLENDER_WORKBENCH'
    scene.render.resolution_x = 560
    scene.render.resolution_y = 420
    scene.render.image_settings.file_format = 'PNG'
    scene.display.shading.light = 'STUDIO'
    scene.display.shading.color_type = 'TEXTURE'
    scene.display.shading.background_type = 'VIEWPORT'
    scene.display.shading.background_color = (0.045, 0.045, 0.055)

    views = [
        ("Idle f1 (SIDE)",               "Idle",  1,  "SIDE",  4.2, (0.0,  0.0, 1.15)),
        ("Run f8 (MID-DOWN SIDE)",       "Run",   8,  "SIDE",  4.2, (0.0,  0.0, 1.12)),
        ("Run f8 (MID-DOWN FRONT)",      "Run",   8,  "FRONT", 4.5, (0.0,  0.0, 1.18)),
        ("Run f23 (UPSTROKE FRONT)",     "Run",  23,  "FRONT", 4.5, (0.0,  0.0, 1.18)),
        ("Fly f11 (BROAD DOWN FRONT)",   "Fly",  11,  "FRONT", 4.6, (0.0,  0.0, 1.20)),
        ("Fly f21 (DEEP DOWN FRONT)",    "Fly",  21,  "FRONT", 4.6, (0.0,  0.0, 1.10)),
        ("Fly f31 (WRIST FOLD FRONT)",   "Fly",  31,  "FRONT", 4.6, (0.0,  0.0, 1.25)),
        ("Fly f16 (TALON TUCK ZOOM)",    "Fly",  16,  "SIDE",  0.90,(0.0, -0.14, 0.65)),
    ]

    tiles = []
    for label, aname, frame, mode, ortho, tgt in views:
        cd = bpy.data.cameras.new("QACam")
        cd.type = 'ORTHO'
        cd.ortho_scale = ortho
        co = bpy.data.objects.new("QACam", cd)
        scene.collection.objects.link(co)
        tx, ty, tz = tgt
        if mode == "SIDE":
            co.location = Vector((8.0, ty, tz))
        else:
            co.location = Vector((tx, -8.0, tz))
        co.rotation_euler = (Vector(tgt) - co.location).to_track_quat('-Z', 'Y').to_euler()
        scene.camera = co

        arm_obj.animation_data.action = bpy.data.actions[aname]
        scene.frame_set(frame)
        bpy.context.view_layer.update()
        tmp = os.path.join(tempfile.gettempdir(), f"_qa_macaw_{aname}_{frame}_{mode}.png")
        scene.render.filepath = tmp
        bpy.ops.render.render(write_still=True)
        im = Image.open(tmp).convert("RGBA")
        d = ImageDraw.Draw(im)
        w, h = im.size
        ww = ortho
        wh = ortho * (h / w)
        def proj(pt):
            if mode == "SIDE":
                return (w * 0.5 + (pt.y - ty) / ww * w, h * 0.5 - (pt.z - tz) / wh * h)
            else:
                return (w * 0.5 - (pt.x - tx) / ww * w, h * 0.5 - (pt.z - tz) / wh * h)
        for pb in arm_obj.pose.bones:
            if pb.name == "Root":
                continue
            p0 = proj(arm_obj.matrix_world @ pb.head)
            p1 = proj(arm_obj.matrix_world @ pb.tail)
            col = (255, 210, 70, 240)
            if "Wing_L" in pb.name: col = (70, 235, 255, 240)
            elif "Wing_R" in pb.name: col = (255, 130, 80, 220)
            elif "Talon_L" in pb.name: col = (110, 255, 140, 245)
            elif "Talon_R" in pb.name: col = (60, 175, 95, 200)
            elif "Tail" in pb.name: col = (230, 130, 255, 235)
            d.line([p0, p1], fill=col, width=3)
            d.ellipse([p0[0]-4, p0[1]-4, p0[0]+4, p0[1]+4], fill=(255,255,255,255), outline=col)
            d.ellipse([p1[0]-3, p1[1]-3, p1[0]+3, p1[1]+3], fill=col)
        d.rectangle([0, 0, w, 24], fill=(10, 10, 12, 215))
        d.text((8, 6), f"{MOUNT_ID} | {label}", fill=(240, 207, 134, 255))
        tiles.append(im)
        bpy.data.objects.remove(co, do_unlink=True)
        bpy.data.cameras.remove(cd, do_unlink=True)
        try: os.remove(tmp)
        except OSError: pass

    cols, rows = 2, 4
    sheet = Image.new("RGBA", (cols * 560, rows * 420), (8, 8, 10, 255))
    for i, tile in enumerate(tiles):
        sheet.paste(tile, ((i % cols) * 560, (i // cols) * 420))
    os.makedirs(os.path.dirname(out_png), exist_ok=True)
    sheet.save(out_png)
    obj.data.materials[0] = orig_mat


def main():
    obj = mac.load_clean_mesh(SRC_FBX, MAT_NAME)
    arm_obj = mac.build_armature("Armature", BONE_SPECS)
    weights = build_weights(obj)
    mac.normalize_and_apply_weights(obj, arm_obj, BONE_NAMES, weights, "Body")

    wrot, wloc = build_pose_helpers(arm_obj)
    mac.bake_action(arm_obj, "Idle", 1, 61, make_idle_eval(wrot, wloc))
    mac.bake_action(arm_obj, "Run",  1, 31, make_run_eval(wrot, wloc))
    mac.bake_action(arm_obj, "Fly",  1, 41, make_fly_eval(wrot, wloc))

    val = mac.validate_exported_rig(obj, arm_obj)
    print("VALIDATE:", json.dumps(val))
    diag = diagnose_motion_and_stretch(obj, arm_obj)
    print("DIAGNOSTICS:", json.dumps(diag, indent=2))

    for im in list(bpy.data.images):
        bpy.data.images.remove(im, do_unlink=True)
    mac.export_mount_fbx(obj, arm_obj, OUT_FBX)
    fsize = os.path.getsize(OUT_FBX)
    print(f"EXPORTED: {OUT_FBX} ({fsize/1024/1024:.2f} MB)")

    render_macaw_qa_sheet(obj, arm_obj, OUT_QA)
    print(f"QA_PNG: {OUT_QA}")

if __name__ == "__main__":
    main()
