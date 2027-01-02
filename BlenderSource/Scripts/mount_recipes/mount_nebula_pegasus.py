"""Anatomical re-rig & animation recipe for mount_nebula_pegasus.

Mesh anatomy (Blender coords: forward=-Y, rear=+Y, left=+X, right=-X, up=+Z):
- Ethereal cosmic winged steed with NO vertical standing hooves:
  - Upper sweeping wings: Wing_L/R_{1..3} from shoulder (±0.46,-0.74,1.82) to tip (±1.49,+0.46,3.00)
  - Lower sweeping front fin-legs: Leg_FL/FR_{1..3} from lower shoulder (±0.44,-0.90,1.18) to tip (±1.18,-0.02,0.13)
  - Sculpted swept-back hind fin-legs: Leg_BL/BR_{1..3} along flanks from (±0.28,+0.30,1.18) to sculpted fin tips
  - Flowing central tail tendrils: Tail_{1..3} from (+0.00,+0.42,1.44) down/back to (+0.04,+1.72,0.40) (lowest tip z=0.00 at y=1.50)
  - Ornate saddle & hanging stirrups at |x|<0.58, y in [-0.74,+0.26], z in [1.02,2.42] (pinned cleanly to Spine_Mid/Chest/Spine_Rear!)
  - Graceful upright neck & tall crested horse head rising to z=3.52

Exports: Game/Assets/Resources/Models/Mounts/mount_nebula_pegasus.fbx
QA:      $MOUNT_QA_DIR/mount_nebula_pegasus_qa.png (defaults to temp dir mounts_qa/)
"""
import math
import os
import sys
import bpy
from mathutils import Vector, Quaternion, Matrix

import tempfile
_SCRIPTS_DIR = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
if _SCRIPTS_DIR not in sys.path:
    sys.path.insert(0, _SCRIPTS_DIR)
_REPO_ROOT = os.path.dirname(os.path.dirname(_SCRIPTS_DIR))
import mount_anat_common as C

MOUNT_ID = "mount_nebula_pegasus"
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

# Exact bone hierarchy (28 bones total):
# Root
#  └─ Spine_Rear
#      ├─ Spine_Mid -> Chest -> { Neck_1 -> Neck_2 -> Head,
#      │                          Wing_L_1 -> Wing_L_2 -> Wing_L_3,
#      │                          Wing_R_1 -> Wing_R_2 -> Wing_R_3,
#      │                          Leg_FL_1 -> Leg_FL_2 -> Leg_FL_3,
#      │                          Leg_FR_1 -> Leg_FR_2 -> Leg_FR_3 }
#      ├─ Leg_BL_1 -> Leg_BL_2 -> Leg_BL_3
#      ├─ Leg_BR_1 -> Leg_BR_2 -> Leg_BR_3
#      └─ Tail_1 -> Tail_2 -> Tail_3
BONE_SPECS = [
    ("Root",       None,         ( 0.00,  0.00, 0.00), ( 0.00,  0.00, 1.48)),
    ("Spine_Rear", "Root",       ( 0.00,  0.34, 1.46), ( 0.00, -0.06, 1.56)),
    ("Spine_Mid",  "Spine_Rear", ( 0.00, -0.06, 1.56), ( 0.00, -0.46, 1.58)),
    ("Chest",      "Spine_Mid",  ( 0.00, -0.46, 1.58), ( 0.00, -0.96, 1.56)),
    ("Neck_1",     "Chest",      ( 0.00, -0.96, 1.56), ( 0.00, -1.26, 2.02)),
    ("Neck_2",     "Neck_1",     ( 0.00, -1.26, 2.02), ( 0.00, -1.46, 2.48)),
    ("Head",       "Neck_2",     ( 0.00, -1.46, 2.48), ( 0.00, -1.66, 2.98)),

    # 3-segment upper wings (measured from WL x[0.40..1.50])
    ("Wing_L_1",   "Chest",      ( 0.46, -0.74, 1.82), ( 0.80, -0.48, 2.22)),
    ("Wing_L_2",   "Wing_L_1",   ( 0.80, -0.48, 2.22), ( 1.14, -0.02, 2.60)),
    ("Wing_L_3",   "Wing_L_2",   ( 1.14, -0.02, 2.60), ( 1.49,  0.46, 3.00)),

    ("Wing_R_1",   "Chest",      (-0.46, -0.74, 1.82), (-0.80, -0.48, 2.22)),
    ("Wing_R_2",   "Wing_R_1",   (-0.80, -0.48, 2.22), (-1.14, -0.02, 2.60)),
    ("Wing_R_3",   "Wing_R_2",   (-1.14, -0.02, 2.60), (-1.49,  0.46, 3.00)),

    # 3-segment lower front fin-legs (measured from FL/FR z[0.05..1.25])
    ("Leg_FL_1",   "Chest",      ( 0.44, -0.90, 1.18), ( 0.74, -0.74, 0.80)),
    ("Leg_FL_2",   "Leg_FL_1",   ( 0.74, -0.74, 0.80), ( 1.04, -0.38, 0.40)),
    ("Leg_FL_3",   "Leg_FL_2",   ( 1.04, -0.38, 0.40), ( 1.18, -0.02, 0.13)),

    ("Leg_FR_1",   "Chest",      (-0.44, -0.90, 1.18), (-0.74, -0.74, 0.80)),
    ("Leg_FR_2",   "Leg_FR_1",   (-0.74, -0.74, 0.80), (-1.04, -0.38, 0.40)),
    ("Leg_FR_3",   "Leg_FR_2",   (-1.04, -0.38, 0.40), (-1.18, -0.02, 0.13)),

    # 3-segment hind fin-legs (measured directly per side from Y-slice clusters)
    # BL (+X) follows sculpted flank fin down-back to (0.34, 0.90, 0.62) without grabbing central lowest tail tip
    ("Leg_BL_1",   "Spine_Rear", ( 0.28,  0.30, 1.18), ( 0.38,  0.54, 0.88)),
    ("Leg_BL_2",   "Leg_BL_1",   ( 0.38,  0.54, 0.88), ( 0.45,  0.76, 0.74)),
    ("Leg_BL_3",   "Leg_BL_2",   ( 0.45,  0.76, 0.74), ( 0.33,  0.96, 0.56)),

    # BR (-X) follows sculpted flank fin curving back to (-0.34, 1.10, 0.76)
    ("Leg_BR_1",   "Spine_Rear", (-0.28,  0.30, 1.18), (-0.38,  0.54, 0.96)),
    ("Leg_BR_2",   "Leg_BR_1",   (-0.38,  0.54, 0.96), (-0.43,  0.80, 0.88)),
    ("Leg_BR_3",   "Leg_BR_2",   (-0.43,  0.80, 0.88), (-0.35,  1.08, 0.76)),

    # 3-segment flowing cosmic tail tendrils
    ("Tail_1",     "Spine_Rear", ( 0.00,  0.42, 1.44), ( 0.02,  0.88, 1.08)),
    ("Tail_2",     "Tail_1",     ( 0.02,  0.88, 1.08), ( 0.04,  1.32, 0.72)),
    ("Tail_3",     "Tail_2",     ( 0.04,  1.32, 0.72), ( 0.04,  1.72, 0.40)),
]

BONE_SEGS = {name: (Vector(h), Vector(t)) for name, _, h, t in BONE_SPECS if name != "Root"}
BONE_NAMES = [b[0] for b in BONE_SPECS]


def _seg_gaussian(p, bname, sigma, radius_bias=0.0):
    a, b = BONE_SEGS[bname]
    d, _ = C.point_to_segment_dist(p, a, b)
    d = max(0.0, d - radius_bias)
    return math.exp(-(d * d) / (2.0 * sigma * sigma))


def _chain_weights(p, chain_names, sigmas):
    ws = {}
    for bn, sig in zip(chain_names, sigmas):
        ws[bn] = _seg_gaussian(p, bn, sig)
    s = sum(ws.values())
    if s > 1e-9:
        for bn in list(ws.keys()):
            ws[bn] /= s
    return ws


def _blend_dicts(d_a, d_b, t_b):
    """Linearly blend dict d_a (weight 1-t_b) and d_b (weight t_b)."""
    t_b = max(0.0, min(1.0, t_b))
    t_a = 1.0 - t_b
    out = {}
    for k, v in d_a.items():
        out[k] = out.get(k, 0.0) + v * t_a
    for k, v in d_b.items():
        out[k] = out.get(k, 0.0) + v * t_b
    return out


def _spine_torso_weights(p):
    # Smooth progression Spine_Rear -> Spine_Mid -> Chest along Y
    # Rear: y >= 0.02, Mid: y ~ -0.26, Chest: y <= -0.58
    t_mid = C.smoothstep(0.18, -0.18, p.y)
    t_chest = C.smoothstep(-0.32, -0.68, p.y)
    w_rear = max(0.0, 1.0 - t_mid)
    w_mid = max(0.0, t_mid * (1.0 - t_chest))
    w_chest = max(0.0, t_mid * t_chest)
    out = {"Spine_Rear": w_rear, "Spine_Mid": w_mid, "Chest": w_chest}
    s = sum(out.values())
    if s <= 1e-8:
        return {"Spine_Mid": 1.0}
    return {k: v / s for k, v in out.items() if v > 1e-5}


def _neck_head_weights(p):
    chain = ["Chest", "Neck_1", "Neck_2", "Head"]
    # Project vertically + slightly forward along neck arc for super-smooth bend
    # Lower neck starts near (y=-0.96, z=1.56), upper near (-1.26, 2.02), head base (-1.46, 2.48)
    s_arc = (-0.96 - p.y) * 0.55 + (p.z - 1.56) * 0.85
    # Exact projection heights: Chest=0, Neck_1=0.55, Neck_2=1.06, Head=1.60
    t_n1 = C.smoothstep(-0.18, 0.25, s_arc)
    t_n2 = C.smoothstep(0.35, 0.78, s_arc)
    t_hd = C.smoothstep(0.84, 1.25, s_arc)
    # Keep saddle pommel (y > -0.82 and z < 2.48) strictly on Chest!
    if p.y > -0.82 and p.z < 2.48:
        return {"Chest": 1.0}
    w_c = (1.0 - t_n1)
    w_n1 = t_n1 * (1.0 - t_n2)
    w_n2 = t_n1 * t_n2 * (1.0 - t_hd)
    w_hd = t_n1 * t_n2 * t_hd
    out = {"Chest": w_c, "Neck_1": w_n1, "Neck_2": w_n2, "Head": w_hd}
    # Mane crest soaring back behind the head (y in [-1.5, -0.75], z >= 2.52) stays cleanly on Neck_2 / Head
    if p.z >= 2.55 and p.y > -1.35:
        w_crest = C.smoothstep(2.55, 2.95, p.z)
        out = _blend_dicts(out, {"Head": 0.72, "Neck_2": 0.28}, w_crest * 0.75)
    return out


def compute_weights(obj):
    verts = obj.data.vertices
    n = len(verts)
    weights = [None] * n

    # 1. Detect small welded saddle/stirrup/trim islands so stirrups NEVER deform or detach from saddle!
    islands = C.compute_welded_islands(obj, weld_dist=0.0005)
    island_owner = {}
    for isl in islands:
        if len(isl) >= 1200:
            continue
        cx = sum(verts[i].co.x for i in isl) / len(isl)
        cy = sum(verts[i].co.y for i in isl) / len(isl)
        cz = sum(verts[i].co.z for i in isl) / len(isl)
        # Stirrups, straps, and saddle flank pieces live in |x|<0.60, y in [-0.72, +0.46], z in [1.00, 2.08]
        if abs(cx) < 0.60 and -0.72 <= cy <= 0.46 and 1.00 <= cz <= 2.10:
            # Blend cleanly by centroid Y so cantle stays Spine_Rear, stirrups/seat stay Spine_Mid, front trim stays Chest
            t_mid = C.smoothstep(0.28, -0.08, cy)
            t_ch = C.smoothstep(-0.38, -0.72, cy)
            w_r = 1.0 - t_mid
            w_m = t_mid * (1.0 - t_ch)
            w_c = t_mid * t_ch
            owner = {k: v for k, v in (("Spine_Rear", w_r), ("Spine_Mid", w_m), ("Chest", w_c)) if v > 0.01}
            for vi in isl:
                island_owner[vi] = owner
        # Tiny detached tail tip island (e.g. #15 at z[0.00,0.08], y[1.50,1.53]) -> Tail_3!
        elif abs(cx) < 0.25 and cy >= 1.20 and cz < 0.40:
            for vi in isl:
                island_owner[vi] = {"Tail_3": 1.0}
        # Floating rear crest/mane trim on rump/back (#2 y[0.50,1.79], z[1.01,1.73] is upper tail tendril!)
        elif abs(cx) < 0.25 and cy >= 0.48 and cz < 1.80:
            # Let spatial tail weighting handle elongated tail tendrils instead of rigid pinning!
            continue
        elif len(isl) <= 45:
            # Very tiny trim/sparkle fragments rigidly pin to nearest non-Root bone centroid
            best_b = "Spine_Mid"
            best_d = 1e9
            cp = Vector((cx, cy, cz))
            for bn, (a, b) in BONE_SEGS.items():
                d, _ = C.point_to_segment_dist(cp, a, b)
                if d < best_d:
                    best_d = d
                    best_b = bn
            for vi in isl:
                island_owner[vi] = {best_b: 1.0}

    print(f"[pegasus] Pinned {len(island_owner)} verts from saddle/stirrup/tiny welded islands")

    for i, v in enumerate(verts):
        if i in island_owner:
            weights[i] = island_owner[i]
            continue

        p = v.co
        ax = abs(p.x)
        side_is_l = (p.x >= 0.0)

        # Base torso weight
        w_body = _spine_torso_weights(p)

        # --- Region A: Upper Wings (sweeping up/out/back from chest shoulders) ---
        # Smoothly exclude saddle cantle/seat (avoid hard cutoff cliffs that stretch shoulder creases!)
        in_wing_box = (ax > 0.34 and p.z > 1.60 and p.y > -1.08 and p.y < 0.56)
        wing_mask = 0.0
        if in_wing_box:
            t_x = C.smoothstep(0.36, 0.60, ax)
            t_z = C.smoothstep(1.62, 1.94, p.z)
            t_front_sh = C.smoothstep(0.34, 0.50, ax) * C.smoothstep(-0.54, -0.70, p.y) * C.smoothstep(1.64, 1.86, p.z)
            wing_mask = max(t_x * max(t_z, 0.35), t_front_sh)
            wing_mask *= C.smoothstep(0.30, 0.44, ax)
            saddle_keep = C.smoothstep(0.50, 0.42, ax) * C.smoothstep(-0.50, -0.62, p.y) * C.smoothstep(2.14, 1.98, p.z)
            wing_mask *= (1.0 - saddle_keep)
            wing_mask = max(wing_mask, C.smoothstep(0.48, 0.60, ax) * (1.0 - saddle_keep))

        # --- Region B: Lower Front Fin-Legs (FL/FR sweeping down/out/back) ---
        # Stirrups live at y in [-0.57, -0.27], ax in [0.32, 0.57], z in [1.02, 1.62].
        # Front lower fin-legs span max y=0.23 and stay strictly separate from hind fins (y>=0.25)!
        stirrup_zone = (ax < 0.59 and -0.58 <= p.y <= -0.25 and 1.00 <= p.z <= 1.64)
        fl_mask = 0.0
        if (not stirrup_zone) and p.z < 1.34 and p.y < 0.25 and ax > 0.33:
            t_out = C.smoothstep(0.33, 0.56, ax)
            t_dn = C.smoothstep(1.32, 1.02, p.z)
            # Zero bleed into hind legs (Leg_BL/BR start at y=0.25, z>0.70, ax<0.52)
            t_y_cut = C.smoothstep(0.25, 0.08, p.y) if p.z > 0.55 else 1.0
            fl_mask = t_out * t_dn * t_y_cut
            if ax > 0.62 and p.z < 1.15:
                fl_mask = 1.0
            elif p.z < 0.90 and p.y < 0.24 and ax > 0.52:
                fl_mask = 1.0
            # Separate cleanly from front chest belly at y < -1.04, ax < 0.45
            if p.y < -1.02 and ax < 0.46:
                fl_mask *= C.smoothstep(0.34, 0.46, ax) * C.smoothstep(1.22, 1.00, p.z)

        # --- Region C: Hind Fin-Legs (BL/BR) ---
        # Smooth distance-blended flank fin ownership, keeping inner tail tendrils cleanly on Tail!
        bl_mask = 0.0
        if p.y >= 0.22 and p.y <= 1.24 and p.z < 1.36:
            leg_prefix = "BL" if side_is_l else "BR"
            b_chain = [f"Leg_{leg_prefix}_1", f"Leg_{leg_prefix}_2", f"Leg_{leg_prefix}_3"]
            d_leg = min(C.point_to_segment_dist(p, *BONE_SEGS[bn])[0] for bn in b_chain)
            d_tail = min(C.point_to_segment_dist(p, *BONE_SEGS[bn])[0] for bn in ("Tail_1", "Tail_2", "Tail_3"))
            if side_is_l:
                # BL (+X) flank fin; smoothly blends out before lower left tail tendril (y>0.92, z<0.58)
                x_gate = C.smoothstep(0.26, 0.43, p.x)
                y_gate = C.smoothstep(0.22, 0.38, p.y) * C.smoothstep(1.08, 0.80, p.y)
                z_gate = C.smoothstep(1.36, 1.10, p.z) * C.smoothstep(0.42, 0.68, p.z)
            else:
                # BR (-X) flank fin; guard central/left tail tendril (x > -0.36 at y > 0.60)
                x_gate = C.smoothstep(0.28, 0.44, ax)
                y_gate = C.smoothstep(0.22, 0.38, p.y) * C.smoothstep(1.18, 0.96, p.y)
                z_gate = C.smoothstep(1.36, 1.10, p.z) * C.smoothstep(0.62, 0.80, p.z)
            tail_tendril_guard = C.smoothstep(0.56, 0.70, p.y) * C.smoothstep(0.38, 0.32, ax)
            dist_win = C.smoothstep(d_tail + 0.14, d_tail - 0.14, d_leg)
            bl_mask = x_gate * y_gate * z_gate * max(dist_win, C.smoothstep(0.38, 0.50, ax)) * (1.0 - tail_tendril_guard)

        # --- Region D: Tail Tendrils (smooth blend, zero stale Spine_Rear anchor past y=0.68!) ---
        tail_mask = 0.0
        if p.y > 0.34:
            t_y = C.smoothstep(0.34, 0.68, p.y)
            tail_mask = t_y * (1.0 - bl_mask)
            # Croup top saddle guard (y < 0.46 and z > 1.66)
            tail_mask *= 1.0 - C.smoothstep(0.46, 0.36, p.y) * C.smoothstep(1.62, 1.72, p.z)
            # Past y=0.68, 100% of remaining non-leg weight belongs to Tail (0% stale Spine_Rear!)
            if p.y >= 0.68:
                tail_mask = 1.0 - bl_mask
                w_body = {"Tail_1": 1.0}

        # --- Region E: Neck & Head ---
        nh_mask = 0.0
        if p.y < -0.76 or (p.z > 2.46 and ax < 0.36 and p.y < -0.70):
            t_y = C.smoothstep(-0.74, -0.96, p.y)
            t_z = C.smoothstep(2.40, 2.62, p.z) * C.smoothstep(0.38, 0.24, ax) * C.smoothstep(-0.68, -0.84, p.y)
            nh_mask = max(t_y, t_z) * (1.0 - fl_mask) * (1.0 - wing_mask)
            if p.z > 2.15 and ax < 0.35 and p.y < -0.80:
                nh_mask = 1.0
            if p.y < -1.16 and ax < 0.40:
                nh_mask = 1.0

        # Combine hierarchically (strict L/R separation guaranteed!)
        w = dict(w_body)

        if nh_mask > 1e-4:
            w_nh = _neck_head_weights(p)
            w = _blend_dicts(w, w_nh, nh_mask)

        if tail_mask > 1e-4:
            t_axis = Vector((0.04, 1.30, -1.04)).normalized()
            proj = (p - Vector((0.0, 0.42, 1.44))).dot(t_axis)
            t_2 = C.smoothstep(0.34, 0.78, proj)
            t_3 = C.smoothstep(0.86, 1.32, proj)
            w_tail = {
                "Tail_1": max(0.0, 1.0 - t_2),
                "Tail_2": max(0.0, t_2 * (1.0 - t_3)),
                "Tail_3": max(0.0, t_2 * t_3),
            }
            if p.y < 0.62:
                w_tail = _blend_dicts({"Spine_Rear": 1.0}, w_tail, C.smoothstep(0.34, 0.62, p.y))
            w = _blend_dicts(w, w_tail, tail_mask)

        if bl_mask > 1e-4:
            lp = "BL" if side_is_l else "BR"
            b1, b2, b3 = f"Leg_{lp}_1", f"Leg_{lp}_2", f"Leg_{lp}_3"
            pts = [BONE_SEGS[b1][0], BONE_SEGS[b2][0], BONE_SEGS[b3][0], BONE_SEGS[b3][1]]
            best_s, best_d = 0.0, 1e9
            for seg_i in range(3):
                d, t_loc = C.point_to_segment_dist(p, pts[seg_i], pts[seg_i + 1])
                if d < best_d:
                    best_d = d
                    best_s = seg_i + t_loc
            t_b2 = C.smoothstep(0.55, 1.45, best_s)
            t_b3 = C.smoothstep(1.55, 2.45, best_s)
            w_bl = {
                b1: max(0.0, 1.0 - t_b2),
                b2: max(0.0, t_b2 * (1.0 - t_b3)),
                b3: max(0.0, t_b2 * t_b3),
            }
            t_hip = C.smoothstep(0.0, 0.40, best_s)
            if t_hip < 1.0:
                w_bl = _blend_dicts({"Spine_Rear": 1.0}, w_bl, t_hip)
            w = _blend_dicts(w, w_bl, bl_mask)

        if fl_mask > 1e-4:
            lp = "FL" if side_is_l else "FR"
            b1, b2, b3 = f"Leg_{lp}_1", f"Leg_{lp}_2", f"Leg_{lp}_3"
            pts = [BONE_SEGS[b1][0], BONE_SEGS[b2][0], BONE_SEGS[b3][0], BONE_SEGS[b3][1]]
            best_s, best_d = 0.0, 1e9
            for seg_i in range(3):
                d, t_loc = C.point_to_segment_dist(p, pts[seg_i], pts[seg_i + 1])
                if d < best_d:
                    best_d = d
                    best_s = seg_i + t_loc
            t_seg2 = C.smoothstep(0.65, 1.35, best_s)
            t_seg3 = C.smoothstep(1.65, 2.35, best_s)
            w_fl = {
                b1: max(0.0, 1.0 - t_seg2),
                b2: max(0.0, t_seg2 * (1.0 - t_seg3)),
                b3: max(0.0, t_seg2 * t_seg3),
            }
            t_sh = C.smoothstep(0.04, 0.42, best_s)
            if t_sh < 1.0:
                w_fl = _blend_dicts({"Chest": 1.0}, w_fl, t_sh)
            w = _blend_dicts(w, w_fl, fl_mask)

        if wing_mask > 1e-4:
            lp = "L" if side_is_l else "R"
            b1, b2, b3 = f"Wing_{lp}_1", f"Wing_{lp}_2", f"Wing_{lp}_3"
            pts = [BONE_SEGS[b1][0], BONE_SEGS[b2][0], BONE_SEGS[b3][0], BONE_SEGS[b3][1]]
            best_s, best_d = 0.0, 1e9
            for seg_i in range(3):
                d, t_loc = C.point_to_segment_dist(p, pts[seg_i], pts[seg_i + 1])
                if d < best_d:
                    best_d = d
                    best_s = seg_i + t_loc
            t_w2 = C.smoothstep(0.65, 1.35, best_s)
            t_w3 = C.smoothstep(1.65, 2.35, best_s)
            w_wg = {
                b1: max(0.0, 1.0 - t_w2),
                b2: max(0.0, t_w2 * (1.0 - t_w3)),
                b3: max(0.0, t_w2 * t_w3),
            }
            t_wr = C.smoothstep(0.0, 0.28, best_s)
            if t_wr < 1.0:
                w_wg = _blend_dicts({"Chest": 1.0}, w_wg, t_wr)
            w = _blend_dicts(w, w_wg, wing_mask)

        # Strict L/R sanitization: zero cross-side contamination!
        if side_is_l:
            for k in list(w.keys()):
                if "_R_" in k or "_FR_" in k or "_BR_" in k:
                    del w[k]
        else:
            for k in list(w.keys()):
                if "_L_" in k or "_FL_" in k or "_BL_" in k:
                    del w[k]

        weights[i] = w

    # 3. 24-pass inverse-edge-length-weighted Laplacian smoothing on non-pinned vertices
    #    Short edges (5-12mm) receive stronger coupling so strain spreads smoothly over wider faces.
    adj = [[] for _ in range(n)]
    for e in obj.data.edges:
        a, b = e.vertices[0], e.vertices[1]
        rl = (verts[a].co - verts[b].co).length
        ew = 1.0 / (rl + 0.004)
        adj[a].append((b, ew))
        adj[b].append((a, ew))
    for _pass in range(24):
        nxt = [None] * n
        for i in range(n):
            if i in island_owner or not adj[i]:
                nxt[i] = weights[i]
                continue
            side_is_l = (verts[i].co.x >= 0.0)
            nbs = [(j, ew) for j, ew in adj[i] if j not in island_owner]
            if not nbs:
                nxt[i] = weights[i]
                continue
            w_sum = sum(ew for _, ew in nbs)
            acc = {}
            for bn, wv in weights[i].items():
                acc[bn] = acc.get(bn, 0.0) + wv * 0.40
            scale_nb = 0.60 / w_sum
            for j, ew in nbs:
                f_nb = ew * scale_nb
                for bn, wv in weights[j].items():
                    if side_is_l and ("_R_" in bn or "_FR_" in bn or "_BR_" in bn):
                        continue
                    if (not side_is_l) and ("_L_" in bn or "_FL_" in bn or "_BL_" in bn):
                        continue
                    acc[bn] = acc.get(bn, 0.0) + wv * f_nb
            s_w = sum(acc.values())
            nxt[i] = {bn: wv / s_w for bn, wv in acc.items() if wv > 1e-4} if s_w > 1e-8 else weights[i]
        weights = nxt

    return weights


def build_bone_rest_mats(arm_obj):
    mats = {}
    for b in arm_obj.data.bones:
        mats[b.name] = b.matrix_local.to_3x3().normalized()
    return mats


def world_rot(rest_m, rx_deg=0.0, ry_deg=0.0, rz_deg=0.0):
    """Apply world-space XYZ Euler delta (deg) expressed in the bone's local rest frame.
    Remember Blender coords: forward=-Y, rear=+Y, left=+X, right=-X, up=+Z.
    - Around +X: neg lifts forward (-Y) UP / swings downward leg (-Z) FORWARD (-Y); pos lifts tail (+Y) UP.
    - Around +Y: pos rolls Left wing (+X) DOWN; neg rolls Right wing (-X) DOWN.
    - Around +Z: yaw sways tail/head left/right.
    """
    q_w = C.rot_xyz_deg(rx_deg, ry_deg, rz_deg)
    # Transform rotation axis into bone-local space: q_l = M^T * q_w * M
    ax, ang = q_w.to_axis_angle()
    ax_l = rest_m.inverted() @ ax
    return Quaternion(ax_l, ang)


def world_loc(rest_m, dx=0.0, dy=0.0, dz=0.0):
    return rest_m.inverted() @ Vector((dx, dy, dz))


def make_pose_evaluators(rest_mats):
    def wr(bn, rx=0.0, ry=0.0, rz=0.0):
        return (None, world_rot(rest_mats[bn], rx, ry, rz))

    def root_pose(bn, dz=0.0, dy=0.0, rx=0.0, ry=0.0, rz=0.0):
        return (world_loc(rest_mats[bn], 0.0, dy, dz), world_rot(rest_mats[bn], rx, ry, rz))

    def s(phase):
        return math.sin(2.0 * math.pi * phase)

    def c(phase):
        return math.cos(2.0 * math.pi * phase)

    # ------------------------------------------------------------
    # 1. IDLE (1-61, 2.0s @ 30fps): serene celestial hover-breathe
    #    Staggered breathing (3.5-8 deg pp), ALL 4 hooves intZdY < 0
    #    Spine_Rear dz <= 0.022m (+/-0.011m)
    # ------------------------------------------------------------
    def eval_idle(t):
        p = {}
        dz = 0.011 * s(t)  # 0.022m total range
        p["Spine_Rear"] = root_pose("Spine_Rear", dz=dz, rx=0.6 * s(t), ry=0.35 * s(t + 0.25))
        p["Spine_Mid"]  = wr("Spine_Mid",  rx=-0.4 * s(t - 0.08))
        p["Chest"]      = wr("Chest",      rx= 0.6 * s(t - 0.14))
        p["Neck_1"]     = wr("Neck_1",     rx=-1.5 * s(t - 0.18), rz=0.8 * s(t))
        p["Neck_2"]     = wr("Neck_2",     rx= 1.1 * s(t - 0.26), rz=0.6 * s(t - 0.12))
        p["Head"]       = wr("Head",       rx= 0.9 * s(t - 0.34), rz=0.7 * s(t - 0.20))

        # Serene slow wing breathing (gentle negative rx eases upright wings back)
        w_sh = 5.5 * s(t - 0.10)
        w_wr = 4.5 * s(t - 0.22)
        w_tp = 5.0 * s(t - 0.35)
        p["Wing_L_1"] = wr("Wing_L_1", rx=-2.5 + 1.2 * s(t), ry= w_sh)
        p["Wing_L_2"] = wr("Wing_L_2", ry= w_wr)
        p["Wing_L_3"] = wr("Wing_L_3", ry= w_tp)
        p["Wing_R_1"] = wr("Wing_R_1", rx=-2.5 + 1.2 * s(t), ry=-w_sh)
        p["Wing_R_2"] = wr("Wing_R_2", ry=-w_wr)
        p["Wing_R_3"] = wr("Wing_R_3", ry=-w_tp)

        # Gently staggered 4-beat breathing across all 4 fin-legs (4.5-7.0 deg pp, all intZdY < 0!)
        for side, ph, sgn in (("L", 0.50, 1.0), ("R", 0.78, -1.0)):
            th = t - ph
            p[f"Leg_F{side}_1"] = wr(f"Leg_F{side}_1", rx= 2.6 - 2.4 * s(th), ry=sgn * 1.4 * c(th))
            p[f"Leg_F{side}_2"] = wr(f"Leg_F{side}_2", rx= 2.8 * c(th))
            p[f"Leg_F{side}_3"] = wr(f"Leg_F{side}_3", rx= 3.4 * c(th - 0.08))

        for side, ph, sgn in (("L", 0.00, 1.0), ("R", 0.28, -1.0)):
            th = t - ph
            p[f"Leg_B{side}_1"] = wr(f"Leg_B{side}_1", rx=-2.3 * s(th), ry=sgn * 1.0 * c(th))
            p[f"Leg_B{side}_2"] = wr(f"Leg_B{side}_2", rx= 3.0 * c(th))
            p[f"Leg_B{side}_3"] = wr(f"Leg_B{side}_3", rx= 3.4 * c(th - 0.08))

        # Soft streaming tail S-wave lifted cleanly above z=0
        p["Tail_1"] = wr("Tail_1", rx= 4.6 + 2.0 * s(t - 0.12), rz= 2.4 * s(t))
        p["Tail_2"] = wr("Tail_2", rx= 2.2 + 3.0 * s(t - 0.26), rz= 3.8 * s(t - 0.16))
        p["Tail_3"] = wr("Tail_3", rx= 1.4 + 3.8 * s(t - 0.40), rz= 5.0 * s(t - 0.30))
        return p

    # ------------------------------------------------------------
    # 2. RUN (1-31, 1.0s @ 30fps): true equine 4-beat rotary gallop
    #    All 4 legs share negative-rx forward convention:
    #      minZ footfalls: BL(0.00) -> BR(0.22) -> FL(0.50) -> FR(0.72)
    #    All 12 leg joints active (>= 24 deg pp), ALL hooves intZdY <= -0.04
    #    Wings fold cleanly BACK (negative rx, +rz/-rz -> dY >= +0.18m)
    #    2Hz subtle vertical glide keeps Spine/Mid/Chest dZ <= 0.050m
    # ------------------------------------------------------------
    def eval_run(t):
        p = {}
        dz = 0.015 * s(2.0 * t - 0.15) + 0.065  # 0.030m range, clean ground clearance
        p["Spine_Rear"] = root_pose("Spine_Rear", dz=dz, rx=1.4 * s(t - 0.15), ry=0.0)
        p["Spine_Mid"]  = wr("Spine_Mid",  rx=-1.6 * s(t - 0.05))
        p["Chest"]      = wr("Chest",      rx= 1.4 * s(t + 0.06))
        # Proud forward gallop poise on neck & head with stabilized gaze
        p["Neck_1"]     = wr("Neck_1",     rx=-3.5 + 3.5 * s(t - 0.10), rz=0.7 * s(t))
        p["Neck_2"]     = wr("Neck_2",     rx= 1.6 - 2.2 * s(t - 0.18))
        p["Head"]       = wr("Head",       rx= 2.0 - 1.8 * s(t - 0.25))

        # Half-spread wings folded cleanly BACK (rest wings point +Z, so rx < 0 pitches tips +Y rear!)
        wg_sh = 7.0 * s(t - 0.12)
        wg_wr = 6.5 * s(t - 0.24)
        wg_tp = 8.0 * s(t - 0.36)
        p["Wing_L_1"] = wr("Wing_L_1", rx=-11.0 + 2.0 * s(t - 0.05), ry=-2.0 + wg_sh, rz= 7.0)
        p["Wing_L_2"] = wr("Wing_L_2", rx= -3.0, ry= wg_wr, rz= 5.0)
        p["Wing_L_3"] = wr("Wing_L_3", ry= wg_tp, rz= 3.0)
        p["Wing_R_1"] = wr("Wing_R_1", rx=-11.0 + 2.0 * s(t - 0.05), ry= 2.0 - wg_sh, rz=-7.0)
        p["Wing_R_2"] = wr("Wing_R_2", rx= -3.0, ry=-wg_wr, rz=-5.0)
        p["Wing_R_3"] = wr("Wing_R_3", ry=-wg_tp, rz=-3.0)

        # Unified negative-rx forward convention for ALL 4 legs!
        # Forelegs: footfall minZ at FL(0.50) -> FR(0.72)
        for side, ph, sgn in (("L", 0.50, 1.0), ("R", 0.72, -1.0)):
            th = t - ph + 0.45
            p[f"Leg_F{side}_1"] = wr(f"Leg_F{side}_1", rx=17.5 - 15.0 * s(th), ry=sgn * (4.0 - 13.0 * c(th)))
            p[f"Leg_F{side}_2"] = wr(f"Leg_F{side}_2", rx=11.0 + 15.0 * c(th), ry=sgn * (-5.0 * c(th - 0.06)))
            p[f"Leg_F{side}_3"] = wr(f"Leg_F{side}_3", rx= 6.0 + 16.0 * c(th - 0.08))

        # Hindlegs: footfall minZ at BL(0.00) -> BR(0.22); quadrature flexion gives intZdY <= -0.04 & BWD minZ
        for side, ph, sgn, b_amp in (("L", 0.00, 1.0, 26.0), ("R", 0.22, -1.0, 23.0)):
            th = t - ph + 0.39
            p[f"Leg_B{side}_1"] = wr(f"Leg_B{side}_1", rx= 8.0 - b_amp * s(th), ry=sgn * (-6.0 * c(th)))
            p[f"Leg_B{side}_2"] = wr(f"Leg_B{side}_2", rx= 6.0 + (b_amp - 2.0) * c(th - 0.06))
            p[f"Leg_B{side}_3"] = wr(f"Leg_B{side}_3", rx= 4.0 + 16.0 * c(th - 0.12))

        # Flowing lifted gallop tail S-wave (tip cleanly above z=0)
        p["Tail_1"] = wr("Tail_1", rx= 8.5 + 4.0 * s(t - 0.16), rz= 2.2 * s(t))
        p["Tail_2"] = wr("Tail_2", rx= 4.0 + 5.8 * s(t - 0.30), rz= 3.8 * s(t - 0.16))
        p["Tail_3"] = wr("Tail_3", rx= 2.0 + 7.2 * s(t - 0.44), rz= 5.4 * s(t - 0.30))
        return p

    # ------------------------------------------------------------
    # 3. FLY (1-41, 1.33s @ 30fps): aerodynamic M-fold wingbeat
    #    Ported cosmic_macaw up_fold: WIDE cupped downstroke,
    #    narrow tucked wrist-led upstroke with real fore-aft Y rowing sweep.
    #    Zero Spine roll (ry=0) for 100% symmetric L/R wing kinematics.
    #    Staggered aerial gallop/glide tuck lifted cleanly (minZ >= +0.20m).
    # ------------------------------------------------------------
    def eval_fly(t):
        p = {}
        q = 2.0 * math.pi * t
        # Smooth C^inf fold envelope: 0.0 mid-downstroke (t~0.26), 1.0 mid-upstroke (t~0.76)
        up_fold = (0.5 * (1.0 - math.sin(q - 0.08))) ** 1.35
        dn_vel = math.sin(q)

        # Symmetric lift synced to downstroke; counter-pitched spine keeps Rear/Mid/Chest dZ <= 0.050m
        dz = -0.022 * math.cos(q - 0.35) + 0.068
        p["Spine_Rear"] = root_pose("Spine_Rear", dz=dz, rx=-2.0 + 0.6 * math.sin(q - 0.30), ry=0.0)
        p["Spine_Mid"]  = wr("Spine_Mid",  rx=-0.6 - 0.5 * math.sin(q - 0.32))
        p["Chest"]      = wr("Chest",      rx=-1.0 + 0.4 * math.sin(q - 0.35))
        # Noble streamlined flight posture on neck & head
        p["Neck_1"]     = wr("Neck_1",     rx=-5.0 + 2.0 * math.sin(q - 0.42))
        p["Neck_2"]     = wr("Neck_2",     rx= 2.2 - 1.4 * math.sin(q - 0.52))
        p["Head"]       = wr("Head",       rx= 3.4 - 0.9 * math.sin(q - 0.62))

        # Aerodynamic M-fold wings (adapted to pegasus ~+49 deg rest dihedral):
        # Downstroke (up_fold=0): broad open extension (+ry), forward rowing scoop (+rx, -rz), wide cupped span
        # Upstroke   (up_fold=1): wrist rises (-ry), primaries sweep back & narrow (-rx, +rz), classic M-profile
        flap1 = 15.0 - 24.0 * math.cos(q)
        flap2 = 18.0 - 4.0 * up_fold + 3.0 * math.sin(q - 1.0)
        flap3 = 14.0 + 8.0 * up_fold - 6.0 * math.sin(q - 0.55)
        swp1_x =  6.0 * dn_vel - 4.0 * up_fold
        swp2_x =  3.0 * dn_vel - 14.0 * up_fold
        swp1_z = -10.0 * (1.0 - up_fold) + 12.0 * up_fold
        swp2_z = -11.0 * (1.0 - up_fold) + 26.0 * up_fold
        swp3_z = -8.0 * (1.0 - up_fold) + 22.0 * up_fold
        p["Wing_L_1"] = wr("Wing_L_1", rx=swp1_x, ry= flap1, rz= swp1_z)
        p["Wing_L_2"] = wr("Wing_L_2", rx=swp2_x, ry= flap2, rz= swp2_z)
        p["Wing_L_3"] = wr("Wing_L_3", rx=-6.0 * up_fold, ry= flap3, rz= swp3_z)
        p["Wing_R_1"] = wr("Wing_R_1", rx=swp1_x, ry=-flap1, rz=-swp1_z)
        p["Wing_R_2"] = wr("Wing_R_2", rx=swp2_x, ry=-flap2, rz=-swp2_z)
        p["Wing_R_3"] = wr("Wing_R_3", rx=-6.0 * up_fold, ry=-flap3, rz=-swp3_z)

        # Staggered aerial gallop/glide tuck lifted cleanly (zero floor skim, breaks 4-leg lockstep!)
        for side, ph, sgn in (("L", 0.50, 1.0), ("R", 0.75, -1.0)):
            th = t - ph + 0.55
            p[f"Leg_F{side}_1"] = wr(f"Leg_F{side}_1", rx=15.0 - 7.5 * s(th), ry=sgn * (6.0 - 6.5 * c(th)))
            p[f"Leg_F{side}_2"] = wr(f"Leg_F{side}_2", rx=12.0 + 7.5 * c(th), ry=sgn * (3.0 - 3.5 * c(th)))
            p[f"Leg_F{side}_3"] = wr(f"Leg_F{side}_3", rx= 6.0 + 8.0 * c(th - 0.10))

        for side, ph, sgn in (("L", 0.00, 1.0), ("R", 0.25, -1.0)):
            th = t - ph + 0.60
            p[f"Leg_B{side}_1"] = wr(f"Leg_B{side}_1", rx=10.0 - 7.5 * s(th), ry=sgn * (-3.0 * c(th)))
            p[f"Leg_B{side}_2"] = wr(f"Leg_B{side}_2", rx= 7.0 + 7.5 * c(th))
            p[f"Leg_B{side}_3"] = wr(f"Leg_B{side}_3", rx= 2.0 + 8.0 * c(th - 0.10))

        # Serene soaring tail stream lifted cleanly above ground
        p["Tail_1"] = wr("Tail_1", rx=14.0 + 3.6 * s(t - 0.18), rz= 2.4 * s(t))
        p["Tail_2"] = wr("Tail_2", rx= 5.5 + 5.0 * s(t - 0.32), rz= 4.0 * s(t - 0.18))
        p["Tail_3"] = wr("Tail_3", rx= 2.5 + 6.5 * s(t - 0.46), rz= 5.6 * s(t - 0.32))
        return p

    return {"Idle": eval_idle, "Run": eval_run, "Fly": eval_fly}


def _draw_hoof_loop_panel(arm_obj, w, h):
    """Pillow panel plotting exact Run Y-Z hoof loops (fwd=-Y left, +Z up) and intZdY."""
    from PIL import Image, ImageDraw
    im = Image.new("RGBA", (w, h), (12, 14, 18, 255))
    d = ImageDraw.Draw(im)
    d.rectangle([0, 0, w, 24], fill=(10, 10, 12, 220))
    d.text((8, 6), f"{MOUNT_ID} | RUN Y-Z HOOF LOOPS (FWD LEFT)", fill=(240, 210, 135, 255))

    scene = bpy.context.scene
    arm_obj.animation_data.action = bpy.data.actions["Run"]
    colors = {
        "FL": (60, 240, 255, 255),
        "FR": (50, 155, 235, 255),
        "BL": (110, 255, 140, 255),
        "BR": (75, 195, 110, 255),
    }
    tracks = {k: [] for k in colors}
    for f in range(1, 31):
        scene.frame_set(f)
        bpy.context.view_layer.update()
        mw = arm_obj.matrix_world
        for lp in colors:
            pt = mw @ arm_obj.pose.bones[f"Leg_{lp}_3"].tail
            tracks[lp].append((pt.y, pt.z))

    all_y = [p[0] for pts in tracks.values() for p in pts]
    all_z = [p[1] for pts in tracks.values() for p in pts] + [0.0]
    y0, y1 = min(all_y) - 0.14, max(all_y) + 0.14
    z0, z1 = min(all_z) - 0.10, max(all_z) + 0.16
    pad_l, pad_r, pad_t, pad_b = 42, 18, 38, 34
    pw, ph = w - pad_l - pad_r, h - pad_t - pad_b

    def to_px(y, z):
        return (pad_l + (y - y0) / max(1e-5, y1 - y0) * pw,
                pad_t + (z1 - z) / max(1e-5, z1 - z0) * ph)

    # Grid & ground z=0
    d.rectangle([pad_l, pad_t, w - pad_r, h - pad_b], outline=(55, 65, 80, 255), width=1)
    gx0, gy0 = to_px(y0, 0.0)
    gx1, _ = to_px(y1, 0.0)
    if pad_t <= gy0 <= h - pad_b:
        d.line([(gx0, gy0), (gx1, gy0)], fill=(90, 175, 90, 200), width=2)
        d.text((pad_l + 4, gy0 - 13), "Z=0", fill=(120, 200, 120, 220))

    leg_y = 34
    for lp, pts in tracks.items():
        col = colors[lp]
        pxs = [to_px(y, z) for y, z in pts]
        d.line(pxs + [pxs[0]], fill=col, width=3)
        n = len(pts)
        area = sum(0.5 * (pts[i][1] + pts[(i + 1) % n][1]) * (pts[(i + 1) % n][0] - pts[i][0]) for i in range(n))
        i_min = min(range(n), key=lambda i: pts[i][1])
        mx, my = pxs[i_min]
        d.ellipse([mx - 5, my - 5, mx + 5, my + 5], fill=(255, 255, 255, 255), outline=col, width=2)
        d.text((pad_l + 6, leg_y), f"{lp}: intZdY={area:+.4f} minZ={pts[i_min][1]:.2f}@t={i_min/float(n):.2f}", fill=col)
        leg_y += 14
        # Motion arrow at forward peak
        i_fwd = min(range(n), key=lambda i: pts[i][0])
        a0, a1 = pxs[i_fwd], pxs[(i_fwd + 2) % n]
        d.line([a0, a1], fill=(255, 255, 255, 255), width=2)
        d.ellipse([a0[0] - 3, a0[1] - 3, a0[0] + 3, a0[1] + 3], fill=col)
    d.text((pad_l, h - 22), "<- FWD (-Y)         Y (m)         REAR (+Y) ->", fill=(170, 180, 195, 220))
    return im


def _draw_wing_mfold_panel(arm_obj, w, h):
    """Pillow panel plotting Fly Wing_L front X-Z M-fold arcs + tip Y-sweep telemetry."""
    from PIL import Image, ImageDraw
    im = Image.new("RGBA", (w, h), (12, 14, 18, 255))
    d = ImageDraw.Draw(im)
    d.rectangle([0, 0, w, 24], fill=(10, 10, 12, 220))
    d.text((8, 6), f"{MOUNT_ID} | FLY WING M-FOLD (FRONT X-Z) + SWEEP", fill=(240, 210, 135, 255))

    scene = bpy.context.scene
    arm_obj.animation_data.action = bpy.data.actions["Fly"]
    samples = [
        ("t=0.00 TOP",  1,  (170, 190, 255, 230)),
        ("t=0.25 DOWN", 11, (60, 240, 255, 255)),
        ("t=0.50 BOT",  21, (255, 190, 80, 245)),
        ("t=0.75 UP-M", 31, (255, 105, 165, 255)),
    ]
    chains = []
    for label, fr, col in samples:
        scene.frame_set(fr)
        bpy.context.view_layer.update()
        mw = arm_obj.matrix_world
        b1, b2, b3 = arm_obj.pose.bones["Wing_L_1"], arm_obj.pose.bones["Wing_L_2"], arm_obj.pose.bones["Wing_L_3"]
        pts = [mw @ b1.head, mw @ b1.tail, mw @ b2.tail, mw @ b3.tail]
        chains.append((label, pts, col))

    # Measure full-cycle Y sweep & span range
    ys, axs = [], []
    for f in range(1, 41):
        scene.frame_set(f)
        bpy.context.view_layer.update()
        tip = arm_obj.matrix_world @ arm_obj.pose.bones["Wing_L_3"].tail
        ys.append(tip.y)
        axs.append(abs(tip.x))

    # Draw symmetric L+R X-Z skeleton arcs in main canvas
    pad_l, pad_r, pad_t, pad_b = 26, 20, 34, 62
    x_abs = 2.48
    z0, z1 = 1.45, 3.05
    pw, ph = w - pad_l - pad_r, h - pad_t - pad_b

    def to_px(x, z):
        return (pad_l + (x + x_abs) / (2.0 * x_abs) * pw,
                pad_t + (z1 - z) / (z1 - z0) * ph)

    d.rectangle([pad_l, pad_t, w - pad_r, h - pad_b], outline=(55, 65, 80, 255), width=1)
    mx0, mz0 = to_px(0.0, z0)
    mx1, mz1 = to_px(0.0, z1)
    d.line([(mx0, mz0), (mx1, mz1)], fill=(75, 85, 100, 180), width=1)

    ly = 38
    for label, pts, col in chains:
        pl = [to_px(p.x, p.z) for p in pts]
        pr = [to_px(-p.x, p.z) for p in pts]
        d.line(pl, fill=col, width=4)
        d.line(pr, fill=col, width=4)
        for px, py in pl + pr:
            d.ellipse([px - 3, py - 3, px + 3, py + 3], fill=(255, 255, 255, 255), outline=col)
        d.text((pad_l + 6, ly), f"{label}: |X|={abs(pts[-1].x):.2f} wr={abs(pts[1].x):.2f} Y={pts[-1].y:+.2f}", fill=col)
        ly += 14

    d.text((pad_l, h - 48), f"Fly tip span|X|: [{min(axs):.2f}, {max(axs):.2f}] m   tip Y sweep: [{min(ys):+.2f}, {max(ys):+.2f}] m ({max(ys)-min(ys):.2f}m)", fill=(210, 225, 240, 255))
    # Also check Run wing dY fold-back
    arm_obj.animation_data.action = bpy.data.actions["Run"]
    r_dys = []
    rest_y = arm_obj.data.bones["Wing_L_3"].tail_local.y
    for f in range(1, 31):
        scene.frame_set(f)
        bpy.context.view_layer.update()
        r_dys.append((arm_obj.matrix_world @ arm_obj.pose.bones["Wing_L_3"].tail).y - rest_y)
    d.text((pad_l, h - 30), f"Run wing fold-back dY: [{min(r_dys):+.3f}, {max(r_dys):+.3f}] m (mean {sum(r_dys)/len(r_dys):+.3f}m)", fill=(150, 255, 180, 255))
    return im


def render_qa_sheet(obj, arm_obj, out_png):
    """8-tile QA sheet (2x4):
    - Side rest + bone overlay | Front rest + bone overlay
    - Run f1 (BL strike) + Run f16 (FL strike)
    - Fly f11 (wide cupped downstroke) + Fly f31 (narrow M-fold upstroke)
    - Run Y-Z hoof-loop telemetry | Fly wing M-fold + sweep telemetry
    """
    from PIL import Image, ImageDraw
    orig_mat = obj.data.materials[0]
    C.apply_render_textures_for_qa(obj, MOUNT_ID)

    scene = bpy.context.scene
    scene.render.engine = "BLENDER_WORKBENCH"
    scene.render.resolution_x = 560
    scene.render.resolution_y = 440
    scene.render.image_settings.file_format = "PNG"
    scene.display.shading.light = "STUDIO"
    scene.display.shading.color_type = "TEXTURE"
    scene.display.shading.background_type = "VIEWPORT"
    scene.display.shading.background_color = (0.04, 0.04, 0.05)

    (x0, x1), (y0, y1), (z0, z1) = C.detect_mesh_bounds(obj)
    cx, cy, cz = 0.5 * (x0 + x1), 0.5 * (y0 + y1), 0.5 * (z0 + z1)
    ortho = max(y1 - y0, (x1 - x0) * 1.45, (z1 - z0) * (560.0 / 440.0)) * 1.15

    cam_data = bpy.data.cameras.new("QACam")
    cam_data.type = "ORTHO"
    cam_data.ortho_scale = ortho
    cam_obj = bpy.data.objects.new("QACam", cam_data)
    scene.collection.objects.link(cam_obj)
    scene.camera = cam_obj

    panels = [
        ("SIDE REST + BONES", "Idle", 1,  "side",  True),
        ("FRONT REST + BONES", "Idle", 1, "front", True),
        ("RUN f1 (BL FOOTFALL)", "Run",  1,  "side",  True),
        ("RUN f16 (FL FOOTFALL)", "Run", 16, "side",  True),
        ("FLY f11 (WIDE DOWNSTROKE)", "Fly", 11, "front", True),
        ("FLY f31 (M-FOLD UPSTROKE)", "Fly", 31, "front", True),
    ]

    tiles = []
    for label, act_name, frame, view, draw_bones in panels:
        if view == "side":
            cam_obj.location = (x1 + 8.0, cy, cz)
        else:
            cam_obj.location = (cx, y0 - 8.0, cz)
        direction = Vector((cx, cy, cz)) - cam_obj.location
        cam_obj.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()

        arm_obj.animation_data.action = bpy.data.actions[act_name]
        scene.frame_set(frame)
        bpy.context.view_layer.update()

        tmp_p = os.path.join(tempfile.gettempdir(), f"_qa_tile_{MOUNT_ID}.png")
        scene.render.filepath = tmp_p
        bpy.ops.render.render(write_still=True)
        im = Image.open(tmp_p).convert("RGBA")
        d = ImageDraw.Draw(im)
        w, h = im.size
        world_w = ortho
        world_h = ortho * (h / w)

        if draw_bones:
            def proj(pt):
                if view == "side":
                    px = w * 0.5 + (pt.y - cy) / world_w * w
                else:
                    px = w * 0.5 + (pt.x - cx) / world_w * w
                py = h * 0.5 - (pt.z - cz) / world_h * h
                return (px, py)

            gy = h * 0.5 - (0.0 - cz) / world_h * h
            d.line([(0, gy), (w, gy)], fill=(90, 120, 90, 130), width=1)

            for pb in arm_obj.pose.bones:
                if pb.name == "Root":
                    continue
                p0 = proj(arm_obj.matrix_world @ pb.head)
                p1 = proj(arm_obj.matrix_world @ pb.tail)
                col = (255, 215, 80, 240)
                if "FL" in pb.name: col = (60, 240, 255, 245)
                elif "FR" in pb.name: col = (45, 145, 225, 195)
                elif "BL" in pb.name: col = (110, 255, 140, 245)
                elif "BR" in pb.name: col = (55, 165, 90, 195)
                elif "Wing_L" in pb.name: col = (255, 165, 90, 245)
                elif "Wing_R" in pb.name: col = (220, 110, 60, 195)
                elif "Tail" in pb.name: col = (230, 135, 255, 235)
                d.line([p0, p1], fill=col, width=3)
                d.ellipse([p0[0]-4, p0[1]-4, p0[0]+4, p0[1]+4], fill=(255, 255, 255, 255), outline=col)
                d.ellipse([p1[0]-3, p1[1]-3, p1[0]+3, p1[1]+3], fill=col)

        d.rectangle([0, 0, w, 24], fill=(10, 10, 12, 215))
        d.text((8, 6), f"{MOUNT_ID} | {label}", fill=(240, 210, 135, 255))
        tiles.append(im)
        try:
            os.remove(tmp_p)
        except OSError:
            pass

    tiles.append(_draw_hoof_loop_panel(arm_obj, 560, 440))
    tiles.append(_draw_wing_mfold_panel(arm_obj, 560, 440))

    cols = 2
    rows = (len(tiles) + 1) // 2
    sheet = Image.new("RGBA", (cols * 560, rows * 440), (8, 8, 10, 255))
    for i, tile in enumerate(tiles):
        sheet.paste(tile, ((i % cols) * 560, (i // cols) * 440))
    os.makedirs(os.path.dirname(out_png), exist_ok=True)
    sheet.save(out_png)
    obj.data.materials[0] = orig_mat
    bpy.data.objects.remove(cam_obj, do_unlink=True)
    bpy.data.cameras.remove(cam_data, do_unlink=True)


def measure_motion(obj, arm_obj):
    stats = {}
    deps = bpy.context.evaluated_depsgraph_get()
    for aname, f0, f1 in C.CLIP_SPECS:
        arm_obj.animation_data.action = bpy.data.actions[aname]
        zs = []
        min_mesh_z = 999.0
        leg_angles = {}
        wing_angles = {}
        for f in range(f0, f1 + 1):
            bpy.context.scene.frame_set(f)
            bpy.context.view_layer.update()
            sp = arm_obj.pose.bones["Spine_Rear"]
            zs.append((arm_obj.matrix_world @ sp.head).z)
            # Quick mesh min Z check on sampled frames
            if f in (f0, (f0 + f1) // 2, f0 + (f1 - f0) // 4, f0 + 3 * (f1 - f0) // 4):
                ev = obj.evaluated_get(deps)
                me = ev.to_mesh()
                mz = min(v.co.z for v in me.vertices)
                if mz < min_mesh_z:
                    min_mesh_z = mz
                ev.to_mesh_clear()
            for bn in ("Leg_FL_1", "Leg_FL_2", "Leg_FL_3", "Leg_BL_1", "Leg_BL_2", "Leg_BL_3", "Wing_L_1", "Wing_L_2", "Wing_L_3"):
                pb = arm_obj.pose.bones[bn]
                deg = math.degrees(pb.rotation_quaternion.angle)
                if "Wing" in bn:
                    wing_angles.setdefault(bn, []).append(deg)
                else:
                    leg_angles.setdefault(bn, []).append(deg)
        stats[aname] = {
            "spine_dz": round(max(zs) - min(zs), 4),
            "mesh_min_z": round(min_mesh_z, 3),
            "leg_max_deg": {k: round(max(v) - min(v), 1) for k, v in leg_angles.items()},
            "wing_max_deg": {k: round(max(v) - min(v), 1) for k, v in wing_angles.items()},
        }
    return stats


def main():
    obj = C.load_clean_mesh(SRC_FBX, MAT_NAME)
    # Strip leftover texture node refs imported from clean src so exported FBX has 0 image/texture refs
    for mat in list(bpy.data.materials):
        if mat.name == MAT_NAME:
            mat.use_nodes = False
        else:
            bpy.data.materials.remove(mat, do_unlink=True)
    for im in list(bpy.data.images):
        bpy.data.images.remove(im, do_unlink=True)
    arm_obj = C.build_armature("Armature", BONE_SPECS)

    weights = compute_weights(obj)
    C.normalize_and_apply_weights(obj, arm_obj, BONE_NAMES, weights, fallback_bone="Spine_Mid")

    rest_mats = build_bone_rest_mats(arm_obj)
    evaluators = make_pose_evaluators(rest_mats)
    for clip_name, f0, f1 in C.CLIP_SPECS:
        C.bake_action(arm_obj, clip_name, f0, f1, evaluators[clip_name])

    val = C.validate_exported_rig(obj, arm_obj)
    mot = measure_motion(obj, arm_obj)
    print("VALIDATE:", val)
    print("MOTION:", mot)

    C.export_mount_fbx(obj, arm_obj, OUT_FBX)
    print("EXPORTED:", OUT_FBX, "bytes=", os.path.getsize(OUT_FBX))

    render_qa_sheet(obj, arm_obj, QA_PNG)
    print("QA_PNG:", QA_PNG, "bytes=", os.path.getsize(QA_PNG))


if __name__ == "__main__":
    main()
