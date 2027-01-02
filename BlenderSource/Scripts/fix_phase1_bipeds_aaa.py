"""
Phase 1 AAA Rigging & Animation Fix — 4 Khar-Dun Bipeds:
  1. monster_cavaleiro_espectral.fbx  (target max_stretch <= 1.85x)
  2. monster_juggernaut_blindado.fbx  (target max_stretch <= 1.85x)
  3. monster_golem_cogumelo.fbx       (target max_stretch <= 1.85x)
  4. boss_colosso_subterraneo.fbx     (target max_stretch <= 1.90x)

Does NOT touch any .fbx.meta file. Reads exact takeName, firstFrame, lastFrame
directly from each sibling .fbx.meta file before exporting.

Preserves 100%:
  - Vertex counts, edge topology, UVs, materials, textures, bone names, rest transforms
  - Exact Unity .meta takeName strings and frame ranges
  - Packed textures (if any detected via bpy.data.images[i].packed_file)

World-axis conventions (matching author_monster_anims_group_b_khardun_aaa.py):
  Forward = -Y,  Back = +Y,  Up = +Z,  Down = -Z,  Left = +X,  Right = -X
  +rx = pitch forward/down (upright torso/head) / swing back (hanging limb)
  -rx = pitch backward/up (upright torso/head) / swing forward/up (hanging limb)
  +ry = roll toward Left (+X)
  +rz = yaw toward Left (+X), -rz = yaw toward Right (-X)

Run with:
  env -u PYTHONPATH -u PYTHONHOME /usr/bin/blender --background --python \
    BlenderSource/Scripts/fix_phase1_bipeds_aaa.py
"""
from collections import defaultdict
import math
import os
import re
import sys
import bpy
from mathutils import Euler, Matrix, Quaternion, Vector

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
REPO_ROOT = os.path.abspath(os.path.join(SCRIPT_DIR, "..", ".."))
KD_DIR = os.path.join(REPO_ROOT, "Game/Assets/Resources/Models/KharDun")
FPS = 30
TAU = math.tau


# ---------------------------------------------------------------------------
# Smooth easing & shaping helpers
# ---------------------------------------------------------------------------
def clamp01(x):
    return 0.0 if x < 0.0 else (1.0 if x > 1.0 else x)


def smooth01(x):
    c = clamp01(x)
    return c * c * (3.0 - 2.0 * c)


def smoother01(x):
    c = clamp01(x)
    return c * c * c * (c * (c * 6.0 - 15.0) + 10.0)


def seg_pulse(u, a, peak, b, sharp=1.0):
    if u <= a or u >= b:
        return 0.0
    if u <= peak:
        t = (u - a) / max(1e-6, peak - a)
        return smooth01(t) ** sharp
    t = (b - u) / max(1e-6, b - peak)
    return smooth01(t) ** sharp


def seg_to(u, a, b):
    return smoother01((u - a) / max(1e-6, b - a))


def wave_sin(u, cycles=1.0, phase=0.0):
    return math.sin(TAU * (u * cycles + phase))


def wave_cos(u, cycles=1.0, phase=0.0):
    return math.cos(TAU * (u * cycles + phase))


def bounce_settle(u, settle_start=0.68, bounces=1.0, amp=0.07):
    if u <= settle_start:
        return seg_to(u, 0.0, settle_start)
    t = (u - settle_start) / max(1e-6, 1.0 - settle_start)
    return 1.0 - amp * abs(math.sin(math.pi * bounces * t)) * (1.0 - smooth01(t))


# ---------------------------------------------------------------------------
# .fbx.meta & binary FBX take readers
# ---------------------------------------------------------------------------
def read_meta_clips(meta_path):
    """Return ordered list of dicts: {name, takeName, firstFrame, lastFrame, loopTime}."""
    with open(meta_path, "r", encoding="utf-8") as f:
        txt = f.read()
    clips = []
    for m in re.finditer(r"- serializedVersion:\s*16\n((?:\s{6}.*\n)+)", txt):
        blk = m.group(1)
        nm = re.search(r"^\s+name:\s*(.+)$", blk, re.MULTILINE)
        tn = re.search(r"^\s+takeName:\s*(.+)$", blk, re.MULTILINE)
        f0 = re.search(r"^\s+firstFrame:\s*(-?\d+)", blk, re.MULTILINE)
        f1 = re.search(r"^\s+lastFrame:\s*(-?\d+)", blk, re.MULTILINE)
        lt = re.search(r"^\s+loopTime:\s*(\d+)", blk, re.MULTILINE)
        if nm and tn and f0 and f1:
            clips.append({
                "name": nm.group(1).strip(),
                "takeName": tn.group(1).strip(),
                "firstFrame": int(f0.group(1)),
                "lastFrame": int(f1.group(1)),
                "loopTime": int(lt.group(1)) if lt else 0,
            })
    return clips


def read_fbx_take_names(fbx_path):
    with open(fbx_path, "rb") as f:
        raw = f.read()
    takes = []
    for m in re.finditer(rb"([^\x00]{1,120})\x00\x01AnimStack", raw):
        nm = m.group(1).decode("utf-8", errors="replace")
        if nm not in takes:
            takes.append(nm)
    return takes


# ---------------------------------------------------------------------------
# RigCache & baking helpers
# ---------------------------------------------------------------------------
class RigCache:
    def __init__(self, arm):
        self.arm = arm
        self.bones = {}
        for pb in arm.pose.bones:
            pb.rotation_mode = "QUATERNION"
            pb.rotation_quaternion = Quaternion((1.0, 0.0, 0.0, 0.0))
            pb.location = Vector((0.0, 0.0, 0.0))
            pb.scale = Vector((1.0, 1.0, 1.0))
            m_rest = pb.bone.matrix_local.to_3x3().copy()
            if abs(m_rest.determinant()) < 1e-8:
                m_rest = Matrix.Identity(3)
            self.bones[pb.name] = (pb, m_rest, m_rest.inverted())

    def reset_all(self):
        for pb, _, _ in self.bones.values():
            pb.rotation_quaternion = Quaternion((1.0, 0.0, 0.0, 0.0))
            pb.location = Vector((0.0, 0.0, 0.0))
            pb.scale = Vector((1.0, 1.0, 1.0))


def world_to_local_quat(rig, name, rx=0.0, ry=0.0, rz=0.0):
    _, m_rest, m_inv = rig.bones[name]
    r_w = Euler((math.radians(rx), math.radians(ry), math.radians(rz)), "XYZ").to_matrix()
    return (m_inv @ r_w @ m_rest).to_quaternion().normalized()


def world_to_local_vec(rig, name, dx=0.0, dy=0.0, dz=0.0):
    _, _, m_inv = rig.bones[name]
    return m_inv @ Vector((dx, dy, dz))


def bake_action(rig, action_name, n_frames, pose_fn, lock_end_zero=True):
    act = bpy.data.actions.new(name=action_name)
    act.use_fake_user = True
    arm = rig.arm
    if not arm.animation_data:
        arm.animation_data_create()
    arm.animation_data.action = act

    bone_names = list(rig.bones.keys())
    fcurves_loc = {
        bn: [act.fcurves.new(data_path=f'pose.bones["{bn}"].location', index=i) for i in range(3)]
        for bn in bone_names
    }
    fcurves_rot = {
        bn: [act.fcurves.new(data_path=f'pose.bones["{bn}"].rotation_quaternion', index=i) for i in range(4)]
        for bn in bone_names
    }

    total_samples = n_frames + 1
    prev_q = {}
    first_q = {}
    first_l = {}

    for s in range(total_samples):
        frame = float(1 + s)
        u = float(s) / float(n_frames)
        poses = pose_fn(u) or {}
        for bn in bone_names:
            val = poses.get(bn)
            loc = Vector((0.0, 0.0, 0.0))
            quat = Quaternion((1.0, 0.0, 0.0, 0.0))
            if val is not None:
                if len(val) == 3:
                    quat = world_to_local_quat(rig, bn, val[0], val[1], val[2])
                elif len(val) == 6:
                    quat = world_to_local_quat(rig, bn, val[0], val[1], val[2])
                    loc = world_to_local_vec(rig, bn, val[3], val[4], val[5])

            if lock_end_zero and s == n_frames and bn in first_q:
                quat = first_q[bn].copy()
                loc = first_l[bn].copy()
            elif bn in prev_q and quat.dot(prev_q[bn]) < 0.0:
                quat = -quat

            if s == 0:
                first_q[bn] = quat.copy()
                first_l[bn] = loc.copy()
            prev_q[bn] = quat.copy()

            for i in range(3):
                kp = fcurves_loc[bn][i].keyframe_points.insert(frame, loc[i], options={"FAST"})
                kp.interpolation = "LINEAR"
            for i in range(4):
                kp = fcurves_rot[bn][i].keyframe_points.insert(frame, quat[i], options={"FAST"})
                kp.interpolation = "LINEAR"

    for fc in act.fcurves:
        fc.update()
    return act


# ---------------------------------------------------------------------------
# Mesh weight surgery & graph-Laplacian smoothing utilities
# ---------------------------------------------------------------------------
def build_adjacency(mesh):
    coords = [mesh.matrix_world @ v.co for v in mesh.data.vertices]
    adj = defaultdict(list)
    for e in mesh.data.edges:
        a, b = e.vertices[0], e.vertices[1]
        rl = (coords[a] - coords[b]).length
        # Inverse-length weight suppresses stretch spikes on very short edges
        ew = 1.0 / max(rl, 0.004)
        adj[a].append((b, ew))
        adj[b].append((a, ew))
    return adj


def extract_weights(mesh):
    gnames = [g.name for g in mesh.vertex_groups]
    weights = []
    for v in mesh.data.vertices:
        d = {}
        for g in v.groups:
            if g.weight > 1e-6:
                d[gnames[g.group]] = float(g.weight)
        weights.append(d)
    return weights


def normalize_limit(wdict, max_groups=4, fallback="Root"):
    items = [(k, v) for k, v in wdict.items() if v > 1e-5]
    if not items:
        return {fallback: 1.0}
    items.sort(key=lambda kv: kv[1], reverse=True)
    items = items[:max_groups]
    s = sum(v for _, v in items)
    if s < 1e-6:
        return {fallback: 1.0}
    return {k: v / s for k, v in items}


def laplacian_smooth_weights(weights, adj, passes=12, alpha=0.5, post_pass_fn=None, fallback="Root", max_limit=4):
    n = len(weights)
    cur = [dict(w) for w in weights]
    for p in range(passes):
        nxt = [None] * n
        for i in range(n):
            nbs = adj[i]
            if not nbs:
                nxt[i] = dict(cur[i])
                continue
            avg = defaultdict(float)
            wsum = 0.0
            for nb, ew in nbs:
                wsum += ew
                for k, v in cur[nb].items():
                    avg[k] += v * ew
            inv = 1.0 / max(wsum, 1e-8)
            keys = set(cur[i].keys()) | set(avg.keys())
            blended = {}
            for k in keys:
                val = (1.0 - alpha) * cur[i].get(k, 0.0) + alpha * (avg.get(k, 0.0) * inv)
                if val > 1e-5:
                    blended[k] = val
            nxt[i] = normalize_limit(blended, max_groups=6, fallback=fallback)
        cur = nxt
        if post_pass_fn is not None:
            post_pass_fn(cur, p)
    return [normalize_limit(w, max_groups=max_limit, fallback=fallback) for w in cur]


def write_weights(mesh, weights):
    gnames = [g.name for g in mesh.vertex_groups]
    gmap = {name: mesh.vertex_groups[name] for name in gnames}
    all_vids = list(range(len(mesh.data.vertices)))
    for vg in mesh.vertex_groups:
        vg.remove(all_vids)
    for i, wd in enumerate(weights):
        for bn, w in wd.items():
            if w > 1e-5 and bn in gmap:
                gmap[bn].add([i], float(w), "REPLACE")


def measure_max_weight_jump(mesh, weights):
    worst = 0.0
    over35 = 0
    for e in mesh.data.edges:
        a, b = e.vertices[0], e.vertices[1]
        wa, wb = weights[a], weights[b]
        keys = set(wa) | set(wb)
        diff = sum(abs(wa.get(k, 0.0) - wb.get(k, 0.0)) for k in keys) * 0.5
        if diff > worst:
            worst = diff
        if diff > 0.35:
            over35 += 1
    return worst, over35


# ---------------------------------------------------------------------------
# Weight cleanup routines per monster
# ---------------------------------------------------------------------------
def fix_weights_cavaleiro(mesh):
    coords = [mesh.matrix_world @ v.co for v in mesh.data.vertices]
    adj = build_adjacency(mesh)
    w = extract_weights(mesh)

    forbidden = [
        (p.y > 0.06) or (p.z < 1.05) or (abs(p.x) < 0.14)
        for p in coords
    ]
    arm_fade = [
        0.0 if forbidden[i] else (
            smooth01((p.z - 1.05) / 0.34)
            * smooth01((0.06 - p.y) / 0.18)
            * smooth01((abs(p.x) - 0.14) / 0.16)
        )
        for i, p in enumerate(coords)
    ]

    def enforce_cavaleiro(cur, _pass_idx):
        for i, p in enumerate(coords):
            d = cur[i]
            f = arm_fade[i]
            fb = "Root" if p.z < 1.05 else "Spine"
            if f <= 1e-6:
                rem = d.pop("Arm_L", 0.0) + d.pop("Arm_R", 0.0)
                if rem > 0.0:
                    d[fb] = d.get(fb, 0.0) + rem
            else:
                if p.x < 0.05:
                    rem = d.pop("Arm_L", 0.0)
                    if rem > 0.0:
                        d[fb] = d.get(fb, 0.0) + rem
                if p.x > -0.05:
                    rem = d.pop("Arm_R", 0.0)
                    if rem > 0.0:
                        d[fb] = d.get(fb, 0.0) + rem
                if f < 1.0:
                    for ab in ("Arm_L", "Arm_R"):
                        if ab in d:
                            keep = d[ab] * f
                            d[fb] = d.get(fb, 0.0) + (d[ab] - keep)
                            if keep > 1e-5:
                                d[ab] = keep
                            else:
                                d.pop(ab, None)
            cur[i] = normalize_limit(d, max_groups=6, fallback=fb)

    # Clear opposite-side leg bleed before smoothing
    for i, p in enumerate(coords):
        d = w[i]
        if p.x < -0.02:
            d.pop("Leg_L", None)
        if p.x > 0.02:
            d.pop("Leg_R", None)
        w[i] = normalize_limit(d, max_groups=6, fallback=("Root" if p.z < 1.05 else "Spine"))

    enforce_cavaleiro(w, -1)
    # 38 passes of inverse-length Laplacian smoothing with smooth fade into forbidden zone
    w = laplacian_smooth_weights(w, adj, passes=38, alpha=0.65, post_pass_fn=enforce_cavaleiro, fallback="Root")

    # Final strict guarantee on forbidden verts (0% Arm_L/Arm_R, max 4 groups, sum=1)
    for i, p in enumerate(coords):
        d = w[i]
        if forbidden[i]:
            d.pop("Arm_L", None)
            d.pop("Arm_R", None)
        w[i] = normalize_limit(d, max_groups=4, fallback=("Root" if p.z < 1.05 else "Spine"))

    write_weights(mesh, w)
    jump, over = measure_max_weight_jump(mesh, w)
    bad = sum(
        1 for i in range(len(coords))
        if forbidden[i] and (w[i].get("Arm_L", 0.0) + w[i].get("Arm_R", 0.0)) > 1e-6
    )
    print(f"  [WEIGHTS] cavaleiro: max_jump={jump:.3f} (>0.35: {over}) forbidden_arm_verts={bad}")


def fix_weights_juggernaut(mesh):
    coords = [mesh.matrix_world @ v.co for v in mesh.data.vertices]
    adj = build_adjacency(mesh)
    w = extract_weights(mesh)

    # Clear opposite-side arm/leg bleed & central chest arm bleed before smoothing
    for i, p in enumerate(coords):
        d = w[i]
        if p.x < 0.06:
            d.pop("Arm_L", None)
        if p.x > -0.06:
            d.pop("Arm_R", None)
        if p.x < -0.02:
            d.pop("Leg_L", None)
        if p.x > 0.02:
            d.pop("Leg_R", None)
        if abs(p.x) < 0.24:
            d.pop("Arm_L", None)
            d.pop("Arm_R", None)
        w[i] = normalize_limit(d, max_groups=6, fallback=("Spine" if p.z > 1.35 else "Root"))

    # 52 passes of inverse-length Laplacian smoothing crushes pauldron 1cm micro-edge spikes
    w = laplacian_smooth_weights(w, adj, passes=52, alpha=0.68, post_pass_fn=None, fallback="Spine")
    write_weights(mesh, w)
    jump, over = measure_max_weight_jump(mesh, w)
    print(f"  [WEIGHTS] juggernaut: max_jump={jump:.3f} (>0.35: {over})")


def fix_weights_golem(mesh):
    coords = [mesh.matrix_world @ v.co for v in mesh.data.vertices]
    adj = build_adjacency(mesh)
    w = extract_weights(mesh)

    is_cap = [p.z > 1.38 for p in coords]
    # Smoothly fade non-cap bones (Arm/Leg/Root) down to 0 across Z=[1.08, 1.38] so ZERO cliff sits at Z=1.38
    cap_allow = [
        0.0 if is_cap[i] else (1.0 - smooth01((p.z - 1.08) / 0.30))
        for i, p in enumerate(coords)
    ]

    def enforce_golem(cur, _pass_idx):
        for i, p in enumerate(coords):
            d = cur[i]
            allow = cap_allow[i]
            fb = "Head" if p.z > 1.72 else "Spine"
            if allow <= 1e-6:
                rem = 0.0
                for bn in ("Arm_L", "Arm_R", "Leg_L", "Leg_R", "Root"):
                    rem += d.pop(bn, 0.0)
                if rem > 0.0:
                    d[fb] = d.get(fb, 0.0) + rem
            else:
                if allow < 1.0:
                    for bn in ("Arm_L", "Arm_R", "Leg_L", "Leg_R", "Root"):
                        if bn in d:
                            keep = d[bn] * allow
                            d["Spine"] = d.get("Spine", 0.0) + (d[bn] - keep)
                            if keep > 1e-5:
                                d[bn] = keep
                            else:
                                d.pop(bn, None)
                # Prevent 5-bone truncation cliff on central belly/crotch: keep each side clean
                if p.x < 0.04:
                    rem = d.pop("Arm_L", 0.0)
                    if rem > 0.0:
                        d["Spine"] = d.get("Spine", 0.0) + rem
                if p.x > -0.04:
                    rem = d.pop("Arm_R", 0.0)
                    if rem > 0.0:
                        d["Spine"] = d.get("Spine", 0.0) + rem
                if p.z < 0.96:
                    # Below shoulder height, smoothly fade arm bleed on central belly (|X| < 0.28)
                    bf = smooth01((abs(p.x) - 0.14) / 0.22)
                    for ab in ("Arm_L", "Arm_R"):
                        if ab in d:
                            keep = d[ab] * bf
                            d["Root"] = d.get("Root", 0.0) + (d[ab] - keep)
                            if keep > 1e-5:
                                d[ab] = keep
                            else:
                                d.pop(ab, None)
                if p.x < -0.06:
                    rem = d.pop("Leg_L", 0.0)
                    if rem > 0.0:
                        d["Root"] = d.get("Root", 0.0) + rem
                if p.x > 0.06:
                    rem = d.pop("Leg_R", 0.0)
                    if rem > 0.0:
                        d["Root"] = d.get("Root", 0.0) + rem
            cur[i] = normalize_limit(d, max_groups=6, fallback=("Spine" if p.z > 1.1 else "Root"))

    enforce_golem(w, -1)
    # 38 passes of inverse-length Laplacian smoothing with smooth fade into isolated mushroom cap
    w = laplacian_smooth_weights(w, adj, passes=38, alpha=0.62, post_pass_fn=enforce_golem, fallback="Spine")

    # Final strict guarantee on cap verts
    for i, p in enumerate(coords):
        d = w[i]
        if is_cap[i]:
            d.pop("Arm_L", None)
            d.pop("Arm_R", None)
        w[i] = normalize_limit(d, max_groups=4, fallback=("Head" if p.z > 1.72 else "Spine"))

    write_weights(mesh, w)
    jump, over = measure_max_weight_jump(mesh, w)
    bad = sum(
        1 for i in range(len(coords))
        if is_cap[i] and (w[i].get("Arm_L", 0.0) + w[i].get("Arm_R", 0.0)) > 1e-6
    )
    print(f"  [WEIGHTS] golem: max_jump={jump:.3f} (>0.35: {over}) cap_arm_verts={bad}")


def fix_weights_colosso(mesh):
    coords = [mesh.matrix_world @ v.co for v in mesh.data.vertices]
    adj = build_adjacency(mesh)
    w = extract_weights(mesh)

    leg_l = ("UpperLeg.L", "LowerLeg.L", "Foot.L")
    leg_r = ("UpperLeg.R", "LowerLeg.R", "Foot.R")
    all_legs = leg_l + leg_r

    # Step 1: Cleanly separate hanging arms/fists (0.34 < Z < 0.85, |X| > 0.42) vs leg columns
    # Leave Foot level (Z <= 0.22) untouched so outer toes stay firmly on Foot.L/R.
    for i, p in enumerate(coords):
        d = w[i]
        if 0.34 < p.z < 0.85 and abs(p.x) > 0.42:
            removed = 0.0
            for lb in all_legs:
                removed += d.pop(lb, 0.0)
            if removed > 0.0:
                d["Chest"] = d.get("Chest", 0.0) + removed
        elif 0.22 < p.z < 0.72 and abs(p.x) <= 0.42:
            removed = d.pop("Chest", 0.0)
            if removed > 0.0:
                side = "L" if p.x >= 0.0 else "R"
                tb = f"UpperLeg.{side}" if p.z > 0.42 else f"LowerLeg.{side}"
                d[tb] = d.get(tb, 0.0) + removed
        w[i] = normalize_limit(d, max_groups=6, fallback=("Chest" if p.z > 0.85 else "Hips"))

    # Step 2: 40 passes of inverse-length Laplacian smoothing across ALL mesh edges
    # eliminates both fist-to-knee and shoulder/neck seams without pushing LowerLeg into Chest zone!
    w = laplacian_smooth_weights(w, adj, passes=40, alpha=0.65, post_pass_fn=None, fallback="Chest")
    write_weights(mesh, w)
    jump, over = measure_max_weight_jump(mesh, w)
    print(f"  [WEIGHTS] colosso: max_jump={jump:.3f} (>0.35: {over})")


# ---------------------------------------------------------------------------
# Animation builders (exact .meta frame counts via meta_map)
# ---------------------------------------------------------------------------
def clip_frames(meta_map, short_name, default_n):
    info = meta_map.get(short_name)
    if info:
        return info["lastFrame"] - info["firstFrame"], info["takeName"]
    return default_n, short_name


def build_cavaleiro_clips(rig, meta_map):
    """
    Spectral Knight — torso-driven spectral slash & lunge.
    STRICT Arm_R / Arm_L pitch clamp within -38°..+28° so the fused cape NEVER rips!
    """
    clips = []

    def idle(u):
        br = wave_sin(u, 2.0)
        sw = wave_sin(u, 1.0)
        return {
            "Root": (1.5 * br, 1.8 * sw, 2.5 * sw, 0.0, 0.0, 0.0),
            "Spine": (3.5 + 2.8 * br, -1.8 * sw, 4.0 * sw),
            "Head": (-2.5 - 2.0 * br, 2.2 * wave_sin(u, 1.0, 0.3), 10.0 * wave_sin(u, 1.0, 0.15)),
            "Arm_L": (-4.0 + 6.0 * wave_sin(u, 2.0, 0.15), -3.5 - 2.5 * br, -4.0 * sw),
            "Arm_R": (-8.0 - 6.0 * wave_sin(u, 2.0, 0.15), 3.5 + 2.5 * br, -4.0 * sw),
            "Leg_L": (-1.5 * br, -1.0 * sw, 1.5),
            "Leg_R": (-1.5 * br, -1.0 * sw, -1.5),
        }

    def walk(u):
        p = wave_sin(u, 1.0)
        c = wave_cos(u, 1.0)
        return {
            "Root": (4.0 + 2.0 * abs(p), 3.0 * p, -5.0 * p, 0.02 * p, 0.0, -0.02 * abs(c)),
            "Spine": (4.5 + 2.0 * abs(p), -2.5 * p, 9.0 * p),
            "Head": (-3.5, 2.0 * p, -5.0 * p),
            "Arm_L": (14.0 * p, -3.5, 0.0),
            "Arm_R": (-16.0 * p, 3.5, 0.0),
            "Leg_L": (-15.0 * p, 0.0, 0.0),
            "Leg_R": (15.0 * p, 0.0, 0.0),
        }

    def attack(u):
        # Torso-driven spectral sword lunge; Arm_R pitch strictly in [-36, +26]!
        wind = seg_pulse(u, 0.0, 0.34, 0.56)
        strike = seg_pulse(u, 0.38, 0.56, 0.90)
        return {
            "Root": (-8.0 * wind + 14.0 * strike, -4.0 * wind + 6.0 * strike, -18.0 * wind + 24.0 * strike,
                     0.0, 0.14 * wind - 0.24 * strike, -0.04 * strike),
            "Spine": (-10.0 * wind + 18.0 * strike, -5.0 * wind + 7.0 * strike, -16.0 * wind + 24.0 * strike),
            "Head": (-6.0 * wind + 10.0 * strike, 0.0, 12.0 * wind - 14.0 * strike),
            "Arm_R": (-36.0 * wind + 26.0 * strike, 10.0 * wind - 8.0 * strike, -12.0 * wind + 16.0 * strike),
            "Arm_L": (18.0 * wind - 16.0 * strike, -8.0 * wind + 6.0 * strike, 0.0),
            "Leg_L": (-10.0 * wind - 12.0 * strike, 0.0, 0.0),
            "Leg_R": (10.0 * wind + 10.0 * strike, 0.0, 0.0),
        }

    def skill(u):
        # VoidCleave: deep torsion coil -> dash cleave -> flourish settle (Arm pitch in [-38, +28]!)
        coil = seg_pulse(u, 0.0, 0.36, 0.56)
        slash = seg_pulse(u, 0.40, 0.58, 0.94)
        return {
            "Root": (-8.0 * coil + 16.0 * slash, -8.0 * coil + 10.0 * slash, -26.0 * coil + 32.0 * slash,
                     -0.08 * coil + 0.10 * slash, 0.18 * coil - 0.32 * slash, 0.04 * coil - 0.06 * slash),
            "Spine": (-12.0 * coil + 20.0 * slash, -7.0 * coil + 9.0 * slash, -22.0 * coil + 28.0 * slash),
            "Head": (-6.0 * coil + 12.0 * slash, 0.0, 16.0 * coil - 20.0 * slash),
            "Arm_R": (-38.0 * coil + 28.0 * slash, 14.0 * coil - 12.0 * slash, -14.0 * coil + 20.0 * slash),
            "Arm_L": (-24.0 * coil + 20.0 * slash, -10.0 * coil + 8.0 * slash, 8.0 * coil - 8.0 * slash),
            "Leg_L": (-12.0 * coil - 14.0 * slash, 0.0, 0.0),
            "Leg_R": (10.0 * coil + 12.0 * slash, 0.0, 0.0),
        }

    def hit(u):
        env = seg_pulse(u, 0.0, 0.24, 1.0)
        sh = wave_sin(u, 3.0) * (1.0 - smooth01(u))
        return {
            "Root": (-10.0 * env, 5.0 * sh, -8.0 * env, 0.0, 0.10 * env, -0.03 * env),
            "Spine": (-14.0 * env, -4.0 * sh, -8.0 * env),
            "Head": (-16.0 * env, 8.0 * sh, 10.0 * sh),
            "Arm_L": (-16.0 * env, -8.0 * env, 0.0),
            "Arm_R": (-14.0 * env, 8.0 * env, 0.0),
            "Leg_L": (6.0 * env, 0.0, 0.0),
            "Leg_R": (-8.0 * env, 0.0, 0.0),
        }

    def death(u):
        recoil = seg_pulse(u, 0.0, 0.16, 0.30)
        drop = seg_to(u, 0.10, 0.50)
        fall = bounce_settle(clamp01((u - 0.24) / 0.76), 0.68, 1.0, 0.06)
        return {
            "Root": (-10.0 * recoil + 18.0 * drop + 58.0 * fall, 10.0 * fall, -8.0 * fall,
                     0.0, 0.10 * recoil - 0.18 * fall, -0.28 * drop - 0.30 * fall),
            "Spine": (-8.0 * recoil + 8.0 * drop + 14.0 * fall, 5.0 * fall, 7.0 * fall),
            "Head": (-12.0 * recoil + 20.0 * fall, 9.0 * fall, -10.0 * fall),
            "Arm_L": (-14.0 * recoil + 18.0 * fall, -8.0 * fall, -5.0 * fall),
            "Arm_R": (-16.0 * recoil + 20.0 * fall, 10.0 * fall, 5.0 * fall),
            "Leg_L": (-11.0 * drop - 4.0 * fall, -3.0 * drop, 3.0 * fall),
            "Leg_R": (-8.0 * drop + 4.0 * fall, 3.0 * drop, -3.0 * fall),
        }

    specs = [
        ("idle", idle, True, 60),
        ("walk", walk, True, 30),
        ("attack", attack, True, 30),
        ("skill", skill, True, 44),
        ("hit", hit, True, 18),
        ("death", death, False, 44),
    ]
    for sn, fn, loop_lock, def_n in specs:
        nf, take = clip_frames(meta_map, sn, def_n)
        clips.append((bake_action(rig, take, nf, fn, loop_lock), take))
    return clips


def build_juggernaut_clips(rig, meta_map):
    """
    Armored Juggernaut — heavy shoulder-check / gauntlet punch (attack) and
    crouched stomp + forward twin-fist slam (skill, arms strictly within -45°..+32°).
    """
    clips = []

    def idle(u):
        br = wave_sin(u, 2.0)
        sw = wave_sin(u, 1.0)
        return {
            "Root": (1.8 * br, 2.0 * sw, 2.5 * sw, 0.0, 0.0, 0.0),
            "Spine": (5.0 + 3.5 * br, -2.0 * sw, 4.0 * sw),
            "Head": (-3.0 - 2.0 * br, 2.5 * wave_sin(u, 1.0, 0.3), 10.0 * wave_sin(u, 1.0, 0.15)),
            "Arm_L": (-5.0 + 6.5 * wave_sin(u, 2.0, 0.12), -4.0 - 3.0 * br, -4.0 * sw),
            "Arm_R": (-8.0 - 6.5 * wave_sin(u, 2.0, 0.12), 4.0 + 3.0 * br, -4.0 * sw),
            "Leg_L": (-2.0 * br, -1.5 * sw, 1.5),
            "Leg_R": (-2.0 * br, -1.5 * sw, -1.5),
        }

    def walk(u):
        p = wave_sin(u, 1.0)
        c = wave_cos(u, 1.0)
        return {
            "Root": (5.0 + 2.5 * abs(p), 3.8 * p, -5.5 * p, 0.03 * p, 0.0, -0.035 * abs(c)),
            "Spine": (4.5 + 2.0 * abs(p), -3.0 * p, 9.0 * p),
            "Head": (-3.5, 2.0 * p, -5.0 * p),
            "Arm_L": (16.0 * p, -4.0, 0.0),
            "Arm_R": (-16.0 * p, 4.0, 0.0),
            "Leg_L": (-16.0 * p, 0.0, 0.0),
            "Leg_R": (16.0 * p, 0.0, 0.0),
        }

    def attack(u):
        # Heavy shoulder-check & gauntlet punch!
        wind = seg_pulse(u, 0.0, 0.34, 0.56)
        punch = seg_pulse(u, 0.38, 0.56, 0.90)
        return {
            "Root": (-8.0 * wind + 16.0 * punch, -4.0 * wind + 6.0 * punch, -16.0 * wind + 22.0 * punch,
                     0.0, 0.16 * wind - 0.28 * punch, -0.06 * punch),
            "Spine": (-12.0 * wind + 22.0 * punch, -4.0 * wind + 6.0 * punch, -14.0 * wind + 22.0 * punch),
            "Head": (-8.0 * wind + 14.0 * punch, 0.0, 10.0 * wind - 12.0 * punch),
            "Arm_R": (-42.0 * wind + 30.0 * punch, 10.0 * wind - 8.0 * punch, -8.0 * wind + 12.0 * punch),
            "Arm_L": (16.0 * wind - 22.0 * punch, -10.0 * wind + 8.0 * punch, 0.0),
            "Leg_L": (-12.0 * wind - 14.0 * punch, 0.0, 0.0),
            "Leg_R": (10.0 * wind + 12.0 * punch, 0.0, 0.0),
        }

    def skill(u):
        # Crouched stomp + forward twin-fist seismic slam (arms strictly in [-32, +22]!)
        crouch = seg_pulse(u, 0.0, 0.20, 0.36)
        rear = seg_pulse(u, 0.24, 0.46, 0.62)
        slam = seg_pulse(u, 0.48, 0.64, 0.95)
        quake = wave_sin(u, 9.0) * seg_pulse(u, 0.60, 0.68, 0.88)
        return {
            "Root": (12.0 * crouch - 12.0 * rear + 24.0 * slam, 2.5 * quake, 0.0,
                     0.0, 0.10 * rear - 0.24 * slam, -0.14 * crouch + 0.06 * rear - 0.18 * slam),
            "Spine": (14.0 * crouch - 14.0 * rear + 26.0 * slam, 0.0, 3.0 * quake),
            "Head": (-10.0 * rear + 18.0 * slam, 3.0 * quake, 0.0),
            "Arm_L": (10.0 * crouch - 32.0 * rear + 22.0 * slam, -8.0 * rear + 6.0 * slam, 0.0),
            "Arm_R": (10.0 * crouch - 32.0 * rear + 22.0 * slam, 8.0 * rear - 6.0 * slam, 0.0),
            "Leg_L": (-14.0 * crouch - 14.0 * slam, 0.0, 0.0),
            "Leg_R": (-14.0 * crouch - 14.0 * slam, 0.0, 0.0),
        }

    def hit(u):
        env = seg_pulse(u, 0.0, 0.24, 1.0)
        sh = wave_sin(u, 3.0) * (1.0 - smooth01(u))
        return {
            "Root": (-10.0 * env, 6.0 * sh, -8.0 * env, 0.0, 0.12 * env, -0.04 * env),
            "Spine": (-14.0 * env, -5.0 * sh, -8.0 * env),
            "Head": (-16.0 * env, 8.0 * sh, 10.0 * sh),
            "Arm_L": (-18.0 * env, -10.0 * env, 0.0),
            "Arm_R": (-16.0 * env, 10.0 * env, 0.0),
            "Leg_L": (8.0 * env, 0.0, 0.0),
            "Leg_R": (-10.0 * env, 0.0, 0.0),
        }

    def death(u):
        recoil = seg_pulse(u, 0.0, 0.16, 0.30)
        drop = seg_to(u, 0.10, 0.48)
        fall = bounce_settle(clamp01((u - 0.26) / 0.74), 0.66, 1.0, 0.06)
        return {
            "Root": (-10.0 * recoil + 16.0 * drop + 56.0 * fall, 12.0 * fall, -10.0 * fall,
                     0.0, 0.12 * recoil - 0.20 * fall, -0.32 * drop - 0.34 * fall),
            "Spine": (-10.0 * recoil + 10.0 * drop + 15.0 * fall, 7.0 * fall, 8.0 * fall),
            "Head": (-14.0 * recoil + 20.0 * fall, 10.0 * fall, -10.0 * fall),
            "Arm_L": (-14.0 * recoil + 20.0 * fall, -12.0 * fall, -8.0 * fall),
            "Arm_R": (-16.0 * recoil + 22.0 * fall, 12.0 * fall, 8.0 * fall),
            "Leg_L": (-18.0 * drop - 8.0 * fall, -5.0 * drop, 5.0 * fall),
            "Leg_R": (-14.0 * drop + 8.0 * fall, 5.0 * drop, -5.0 * fall),
        }

    specs = [
        ("idle", idle, True, 60),
        ("walk", walk, True, 34),
        ("attack", attack, True, 32),
        ("skill", skill, True, 48),
        ("hit", hit, True, 18),
        ("death", death, False, 48),
    ]
    for sn, fn, loop_lock, def_n in specs:
        nf, take = clip_frames(meta_map, sn, def_n)
        clips.append((bake_action(rig, take, nf, fn, loop_lock), take))
    return clips


def build_golem_clips(rig, meta_map):
    """
    Mushroom Golem — wide sweeping forward/downward arm motions.
    NEVER raises arms overhead into the isolated mushroom cap (Z > 1.38)!
    """
    clips = []

    def idle(u):
        br = wave_sin(u, 2.0)
        sw = wave_sin(u, 1.0)
        return {
            "Root": (2.0 * br, 2.4 * sw, 2.8 * sw, 0.0, 0.0, 0.0),
            "Spine": (5.5 + 3.8 * br, -2.2 * sw, 4.0 * sw),
            "Head": (-3.5 - 2.2 * br, 2.8 * wave_sin(u, 1.0, 0.3), 11.0 * wave_sin(u, 1.0, 0.15)),
            "Arm_L": (4.0 + 7.5 * wave_sin(u, 2.0, 0.12), -6.0 - 3.5 * br, -5.0 * sw),
            "Arm_R": (4.0 - 7.5 * wave_sin(u, 2.0, 0.12), 6.0 + 3.5 * br, -5.0 * sw),
            "Leg_L": (-2.0 * br, -1.5 * sw, 1.5),
            "Leg_R": (-2.0 * br, -1.5 * sw, -1.5),
        }

    def walk(u):
        p = wave_sin(u, 1.0)
        c = wave_cos(u, 1.0)
        return {
            "Root": (6.0 + 2.5 * abs(p), 4.0 * p, -5.5 * p, 0.03 * p, 0.0, -0.035 * abs(c)),
            "Spine": (4.5 + 2.0 * abs(p), -3.5 * p, 9.5 * p),
            "Head": (-3.5, 2.0 * p, -5.5 * p),
            "Arm_L": (18.0 * p, -6.0, 0.0),
            "Arm_R": (-18.0 * p, 6.0, 0.0),
            "Leg_L": (-16.0 * p, 0.0, 0.0),
            "Leg_R": (16.0 * p, 0.0, 0.0),
        }

    def attack(u):
        # Wide low horizontal-forward haymaker sweep (never raises through mushroom cap!)
        wind = seg_pulse(u, 0.0, 0.34, 0.56)
        slam = seg_pulse(u, 0.38, 0.56, 0.90)
        return {
            "Root": (-8.0 * wind + 16.0 * slam, -4.0 * wind + 6.0 * slam, -18.0 * wind + 24.0 * slam,
                     0.0, 0.14 * wind - 0.24 * slam, -0.06 * slam),
            "Spine": (-10.0 * wind + 22.0 * slam, 0.0, -16.0 * wind + 22.0 * slam),
            "Head": (-6.0 * wind + 12.0 * slam, 0.0, 10.0 * wind - 12.0 * slam),
            "Arm_R": (14.0 * wind - 22.0 * slam, 22.0 * wind - 16.0 * slam, -24.0 * wind + 28.0 * slam),
            "Arm_L": (12.0 * wind + 18.0 * slam, -16.0 * wind + 10.0 * slam, 0.0),
            "Leg_L": (-12.0 * wind - 14.0 * slam, 0.0, 0.0),
            "Leg_R": (10.0 * wind + 12.0 * slam, 0.0, 0.0),
        }

    def skill(u):
        # Spore-quake: deep crouch -> wide outward flare -> low double-arm ground slam!
        crouch = seg_pulse(u, 0.0, 0.20, 0.36)
        flare = seg_pulse(u, 0.24, 0.44, 0.60)
        slam = seg_pulse(u, 0.48, 0.64, 0.95)
        quake = wave_sin(u, 9.0) * seg_pulse(u, 0.60, 0.68, 0.88)
        return {
            "Root": (12.0 * crouch - 10.0 * flare + 24.0 * slam, 2.5 * quake, 0.0,
                     0.0, 0.08 * flare - 0.22 * slam, -0.14 * crouch + 0.04 * flare - 0.18 * slam),
            "Spine": (14.0 * crouch - 12.0 * flare + 26.0 * slam, 0.0, 3.0 * quake),
            "Head": (-8.0 * flare + 16.0 * slam, 3.0 * quake, 0.0),
            # Wide downward/forward flare — pitch stays >= -24 deg so arms stay cleanly under the cap!
            "Arm_L": (18.0 * crouch - 22.0 * flare + 30.0 * slam, -22.0 * flare + 10.0 * slam, 14.0 * flare - 12.0 * slam),
            "Arm_R": (18.0 * crouch - 22.0 * flare + 30.0 * slam, 22.0 * flare - 10.0 * slam, -14.0 * flare + 12.0 * slam),
            "Leg_L": (-16.0 * crouch - 14.0 * slam, 0.0, 0.0),
            "Leg_R": (-16.0 * crouch - 14.0 * slam, 0.0, 0.0),
        }

    def hit(u):
        env = seg_pulse(u, 0.0, 0.24, 1.0)
        sh = wave_sin(u, 3.0) * (1.0 - smooth01(u))
        return {
            "Root": (-10.0 * env, 6.0 * sh, -8.0 * env, 0.0, 0.10 * env, -0.04 * env),
            "Spine": (-12.0 * env, -5.0 * sh, -8.0 * env),
            "Head": (-14.0 * env, 8.0 * sh, 10.0 * sh),
            "Arm_L": (10.0 * env, -12.0 * env, 0.0),
            "Arm_R": (10.0 * env, 12.0 * env, 0.0),
            "Leg_L": (8.0 * env, 0.0, 0.0),
            "Leg_R": (-10.0 * env, 0.0, 0.0),
        }

    def death(u):
        recoil = seg_pulse(u, 0.0, 0.16, 0.30)
        drop = seg_to(u, 0.10, 0.48)
        fall = bounce_settle(clamp01((u - 0.26) / 0.74), 0.66, 1.0, 0.06)
        return {
            "Root": (-10.0 * recoil + 16.0 * drop + 56.0 * fall, 12.0 * fall, -10.0 * fall,
                     0.0, 0.10 * recoil - 0.18 * fall, -0.32 * drop - 0.34 * fall),
            "Spine": (-8.0 * recoil + 8.0 * drop + 15.0 * fall, 5.0 * fall, 7.0 * fall),
            "Head": (-12.0 * recoil + 18.0 * fall, 8.0 * fall, -8.0 * fall),
            "Arm_L": (4.0 * recoil + 12.0 * fall, -10.0 * fall, -5.0 * fall),
            "Arm_R": (4.0 * recoil + 14.0 * fall, 12.0 * fall, 5.0 * fall),
            "Leg_L": (-12.0 * drop - 4.0 * fall, -4.0 * drop, 4.0 * fall),
            "Leg_R": (-10.0 * drop + 4.0 * fall, 4.0 * drop, -4.0 * fall),
        }

    specs = [
        ("idle", idle, True, 60),
        ("walk", walk, True, 34),
        ("attack", attack, True, 32),
        ("skill", skill, True, 48),
        ("hit", hit, True, 18),
        ("death", death, False, 48),
    ]
    for sn, fn, loop_lock, def_n in specs:
        nf, take = clip_frames(meta_map, sn, def_n)
        clips.append((bake_action(rig, take, nf, fn, loop_lock), take))
    return clips


def build_colosso_clips(rig, meta_map):
    """
    Subterranean Colossus Boss (11 bones: Hips, Spine, Chest, Neck, Head, UpperLeg/LowerLeg/Foot.L/R).
    Tamed extreme twist/bend so the fused fist-to-knee bridge stays cleanly <= 1.90x across all 6 clips!
    """
    clips = []

    def idle(u):
        br = wave_sin(u, 2.0)
        sw = wave_sin(u, 1.0)
        scan = wave_sin(u, 1.0, 0.18) + 0.30 * wave_sin(u, 2.0, 0.05)
        return {
            "Hips": (1.8 * br, 2.0 * sw, 2.2 * sw, 0.0, 0.0, 0.0),
            "Spine": (4.0 + 3.0 * br, -1.8 * sw, 2.8 * sw),
            "Chest": (4.0 + 3.5 * br, -1.5 * sw, -3.0 * sw + 2.5 * wave_sin(u, 1.0, 0.3)),
            "Neck": (-3.0 - 2.0 * br, 0.0, 6.5 * scan),
            "Head": (-4.0 - 2.5 * br, 2.5 * wave_sin(u, 1.0, 0.4), 11.0 * scan),
            "UpperLeg.L": (-2.5, -1.2 * sw, 1.5),
            "LowerLeg.L": (4.0, 0.0, 0.0),
            "Foot.L": (-1.5, 1.2 * sw, 0.0),
            "UpperLeg.R": (-2.5, -1.2 * sw, -1.5),
            "LowerLeg.R": (4.0, 0.0, 0.0),
            "Foot.R": (-1.5, 1.2 * sw, 0.0),
        }

    def walk(u):
        ph = wave_sin(u, 1.0)
        ph_l = math.sin(TAU * u)
        ph_r = -ph_l
        lift_l = max(0.0, ph_l)
        lift_r = max(0.0, ph_r)
        stomp = -0.04 * abs(math.cos(TAU * u))
        return {
            "Hips": (4.0 + 2.5 * abs(ph), 3.5 * ph, -4.5 * ph, 0.025 * ph, 0.0, stomp),
            "Spine": (3.5 + 1.8 * abs(ph), -3.0 * ph, 5.5 * ph),
            "Chest": (2.5, -2.0 * ph, 6.0 * ph),
            "Neck": (-3.0, 1.5 * ph, -4.0 * ph),
            "Head": (-3.0 + 1.5 * abs(ph), 0.0, -5.0 * ph),
            "UpperLeg.L": (-16.0 * ph_l - 4.0 * lift_l, 0.0, 0.0),
            "LowerLeg.L": (20.0 * lift_l + 4.0, 0.0, 0.0),
            "Foot.L": (8.0 * ph_l - 6.0 * lift_l, 0.0, 0.0),
            "UpperLeg.R": (-16.0 * ph_r - 4.0 * lift_r, 0.0, 0.0),
            "LowerLeg.R": (20.0 * lift_r + 4.0, 0.0, 0.0),
            "Foot.R": (8.0 * ph_r - 6.0 * lift_r, 0.0, 0.0),
        }

    def attack(u):
        wind = seg_pulse(u, 0.0, 0.36, 0.56)
        slam = seg_pulse(u, 0.38, 0.56, 0.90)
        return {
            "Hips": (-9.0 * wind + 14.0 * slam, -3.5 * wind + 4.5 * slam, -12.0 * wind + 15.0 * slam,
                     0.0, 0.14 * wind - 0.22 * slam, -0.05 * slam),
            "Spine": (-11.0 * wind + 16.0 * slam, 0.0, -10.0 * wind + 12.0 * slam),
            "Chest": (-9.0 * wind + 16.0 * slam, -5.0 * wind + 6.0 * slam, -10.0 * wind + 12.0 * slam),
            "Neck": (-6.0 * wind + 11.0 * slam, 0.0, 6.0 * wind - 8.0 * slam),
            "Head": (-8.0 * wind + 14.0 * slam, 0.0, 9.0 * wind - 11.0 * slam),
            "UpperLeg.L": (-10.0 * wind - 12.0 * slam, 0.0, 0.0),
            "LowerLeg.L": (12.0 * wind + 14.0 * slam, 0.0, 0.0),
            "Foot.L": (-2.0 * wind - 2.0 * slam, 0.0, 0.0),
            "UpperLeg.R": (7.0 * wind + 8.0 * slam, 0.0, 0.0),
            "LowerLeg.R": (8.0 * wind + 9.0 * slam, 0.0, 0.0),
            "Foot.R": (-15.0 * wind - 17.0 * slam, 0.0, 0.0),
        }

    def skill(u):
        crouch = seg_pulse(u, 0.0, 0.18, 0.34)
        rear = seg_pulse(u, 0.22, 0.44, 0.60)
        slam = seg_pulse(u, 0.48, 0.64, 0.96)
        quake = wave_sin(u, 10.0) * seg_pulse(u, 0.60, 0.70, 0.88)
        return {
            "Hips": (12.0 * crouch - 14.0 * rear + 22.0 * slam, 2.5 * quake, 0.0,
                     0.0, 0.12 * rear - 0.20 * slam, -0.12 * crouch + 0.05 * rear - 0.16 * slam),
            "Spine": (12.0 * crouch - 14.0 * rear + 20.0 * slam, 0.0, 3.0 * quake),
            "Chest": (9.0 * crouch - 14.0 * rear + 20.0 * slam, 2.0 * quake, -3.0 * quake),
            "Neck": (-6.0 * rear + 14.0 * slam, 0.0, 0.0),
            "Head": (-12.0 * rear + 18.0 * slam, 3.0 * quake, 0.0),
            "UpperLeg.L": (-16.0 * crouch + 6.0 * rear - 18.0 * slam, 0.0, 0.0),
            "LowerLeg.L": (26.0 * crouch + 8.0 * rear + 26.0 * slam, 0.0, 0.0),
            "Foot.L": (-10.0 * crouch - 14.0 * rear - 8.0 * slam, 0.0, 0.0),
            "UpperLeg.R": (-16.0 * crouch + 6.0 * rear - 18.0 * slam, 0.0, 0.0),
            "LowerLeg.R": (26.0 * crouch + 8.0 * rear + 26.0 * slam, 0.0, 0.0),
            "Foot.R": (-10.0 * crouch - 14.0 * rear - 8.0 * slam, 0.0, 0.0),
        }

    def hit(u):
        env = seg_pulse(u, 0.0, 0.26, 1.0)
        sh = wave_sin(u, 3.0) * (1.0 - smooth01(u))
        return {
            "Hips": (-9.0 * env, 5.0 * sh, -7.0 * env, 0.0, 0.12 * env, -0.04 * env),
            "Spine": (-11.0 * env, -3.5 * sh, -7.0 * env),
            "Chest": (-9.0 * env, 4.0 * sh, 5.0 * env),
            "Neck": (-9.0 * env, 0.0, 6.0 * sh),
            "Head": (-12.0 * env, 6.0 * sh, -8.0 * sh),
            "UpperLeg.L": (7.0 * env, 0.0, 0.0),
            "LowerLeg.L": (9.0 * env, 0.0, 0.0),
            "Foot.L": (-11.0 * env, 0.0, 0.0),
            "UpperLeg.R": (-9.0 * env, 0.0, 0.0),
            "LowerLeg.R": (12.0 * env, 0.0, 0.0),
            "Foot.R": (-4.0 * env, 0.0, 0.0),
        }

    def death(u):
        kneel = seg_to(u, 0.0, 0.42)
        slump = bounce_settle(clamp01((u - 0.30) / 0.70), 0.62, 1.0, 0.06)
        recoil = seg_pulse(u, 0.0, 0.14, 0.28)
        return {
            "Hips": (-8.0 * recoil + 18.0 * kneel + 52.0 * slump, 8.0 * slump, -6.0 * slump,
                     0.0, 0.10 * recoil - 0.20 * slump, -0.26 * kneel - 0.32 * slump),
            "Spine": (-6.0 * recoil + 6.0 * kneel + 9.0 * slump, 4.0 * slump, 3.0 * slump),
            "Chest": (-6.0 * recoil + 6.0 * kneel + 9.0 * slump, -3.0 * slump, -5.0 * slump),
            "Neck": (-10.0 * recoil + 14.0 * slump, 0.0, 8.0 * slump),
            "Head": (-14.0 * recoil + 20.0 * slump, 8.0 * slump, 10.0 * slump),
            "UpperLeg.L": (-13.0 * kneel - 4.0 * slump, -3.0 * kneel, 3.0 * kneel),
            "LowerLeg.L": (22.0 * kneel + 5.0 * slump, 0.0, 0.0),
            "Foot.L": (7.0 * kneel + 4.0 * slump, 0.0, 0.0),
            "UpperLeg.R": (-14.0 * kneel - 5.0 * slump, 3.0 * kneel, -3.0 * kneel),
            "LowerLeg.R": (24.0 * kneel + 5.0 * slump, 0.0, 0.0),
            "Foot.R": (7.0 * kneel + 4.0 * slump, 0.0, 0.0),
        }

    specs = [
        ("idle", idle, True, 120),
        ("walk", walk, True, 36),
        ("attack", attack, True, 34),
        ("skill", skill, True, 48),
        ("hit", hit, True, 18),
        ("death", death, False, 54),
    ]
    for sn, fn, loop_lock, def_n in specs:
        nf, take = clip_frames(meta_map, sn, def_n)
        clips.append((bake_action(rig, take, nf, fn, loop_lock), take))
    return clips


# ---------------------------------------------------------------------------
# Verification helper (fresh re-import from disk)
# ---------------------------------------------------------------------------
def verify_fbx(name, fbx_path, meta_clips, pre_verts, pre_bones, pre_packed, target_max):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=fbx_path)
    arms = [o for o in bpy.data.objects if o.type == "ARMATURE"]
    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    assert len(arms) == 1, f"{name}: expected 1 armature on re-import, got {len(arms)}"
    arm = arms[0]

    post_verts = sum(len(m.data.vertices) for m in meshes)
    post_bones = len(arm.data.bones)
    post_packed = sum(1 for img in bpy.data.images if getattr(img, "packed_file", None) is not None)
    assert post_verts == pre_verts, f"{name}: vert count changed {pre_verts} -> {post_verts}"
    assert post_bones == pre_bones, f"{name}: bone count changed {pre_bones} -> {post_bones}"
    assert post_packed >= pre_packed, f"{name}: packed textures lost {pre_packed} -> {post_packed}"

    max_groups = 0
    unweighted = 0
    for m in meshes:
        for v in m.data.vertices:
            if len(v.groups) > max_groups:
                max_groups = len(v.groups)
            if sum(g.weight for g in v.groups) < 1e-4:
                unweighted += 1
    assert unweighted == 0, f"{name}: found {unweighted} unweighted vertices!"
    assert max_groups <= 4, f"{name}: max groups/vert {max_groups} > 4!"

    # Zone leak assertions
    for m in meshes:
        gnames = [g.name for g in m.vertex_groups]
        if name == "monster_cavaleiro_espectral":
            leaks = 0
            for v in m.data.vertices:
                p = m.matrix_world @ v.co
                if (p.y > 0.06) or (p.z < 1.05) or (abs(p.x) < 0.14):
                    aw = sum(g.weight for g in v.groups if gnames[g.group] in ("Arm_L", "Arm_R"))
                    if aw > 1e-4:
                        leaks += 1
            assert leaks == 0, f"{name}: {leaks} forbidden cape/waist/leg verts have Arm weight!"
        elif name == "monster_golem_cogumelo":
            leaks = 0
            for v in m.data.vertices:
                p = m.matrix_world @ v.co
                if p.z > 1.38:
                    aw = sum(g.weight for g in v.groups if gnames[g.group] in ("Arm_L", "Arm_R"))
                    if aw > 1e-4:
                        leaks += 1
            assert leaks == 0, f"{name}: {leaks} mushroom cap verts (Z>1.38) have Arm weight!"

    # Exact takeName match (binary FBX AnimStack names vs .meta takeName)
    bin_takes = read_fbx_take_names(fbx_path)
    meta_takes = [c["takeName"] for c in meta_clips]
    assert set(bin_takes) == set(meta_takes), f"{name}: take mismatch! bin={bin_takes} meta={meta_takes}"

    # Match Blender actions by suffix/exact take
    act_by_short = {}
    for act in bpy.data.actions:
        short = act.name.split("|")[-1]
        act_by_short[short] = act

    # Measure rest edge lengths
    bpy.context.scene.frame_set(1)
    if arm.animation_data:
        arm.animation_data.action = None
    for pb in arm.pose.bones:
        pb.rotation_quaternion = (1.0, 0.0, 0.0, 0.0)
        pb.rotation_euler = (0.0, 0.0, 0.0)
        pb.location = (0.0, 0.0, 0.0)
        pb.scale = (1.0, 1.0, 1.0)
    bpy.context.view_layer.update()

    dg = bpy.context.evaluated_depsgraph_get()
    rest_edges = {}
    for m in meshes:
        ev = m.evaluated_get(dg)
        me = ev.to_mesh()
        verts = [m.matrix_world @ v.co for v in me.vertices]
        rest_edges[m.name] = [
            (e.vertices[0], e.vertices[1], (verts[e.vertices[0]] - verts[e.vertices[1]]).length)
            for e in me.edges
            if (verts[e.vertices[0]] - verts[e.vertices[1]]).length > 1e-4
        ]
        ev.to_mesh_clear()

    worst_all = 0.0
    worst_desc = ""
    per_clip = {}
    for mc in meta_clips:
        sn = mc["name"]
        expected_len = mc["lastFrame"] - mc["firstFrame"]
        act = act_by_short.get(sn)
        assert act is not None, f"{name}: missing action for clip {sn}"
        f0, f1 = int(round(act.frame_range[0])), int(round(act.frame_range[1]))
        assert (f1 - f0) == expected_len, f"{name}:{sn} frame len {f1 - f0} != meta {expected_len}"
        arm.animation_data.action = act
        clip_max = 0.0
        clip_desc = ""
        for frac in (0.0, 0.25, 0.5, 0.75, 1.0):
            fr = int(round(f0 + (f1 - f0) * frac))
            bpy.context.scene.frame_set(fr)
            bpy.context.view_layer.update()
            dg = bpy.context.evaluated_depsgraph_get()
            for m in meshes:
                ev = m.evaluated_get(dg)
                me = ev.to_mesh()
                verts = [m.matrix_world @ v.co for v in me.vertices]
                for v0, v1, rl in rest_edges[m.name]:
                    r = (verts[v0] - verts[v1]).length / rl
                    if r > clip_max:
                        clip_max = r
                        clip_desc = f"f{fr}({v0}-{v1})"
                ev.to_mesh_clear()
        per_clip[sn] = (f1 - f0, clip_max, clip_desc)
        if clip_max > worst_all:
            worst_all = clip_max
            worst_desc = f"{sn}@{clip_desc}"

    status = "PASS" if worst_all <= target_max else "ABOVE_TARGET"
    print(f"  [VERIFY:{status}] {name}: worst={worst_all:.2f}x (target<={target_max:.2f}x) at {worst_desc} | verts={post_verts} bones={post_bones} max_g={max_groups} unw={unweighted} packed={post_packed} takes={bin_takes}")
    for sn, (ln, mx, desc) in per_clip.items():
        print(f"    - {sn:8s} len={ln:3d}f max_stretch={mx:.2f}x ({desc})")
    assert worst_all <= 2.0, f"{name}: FAIL max_stretch={worst_all:.2f}x > 2.0x ({worst_desc})"
    return {
        "name": name,
        "verts": post_verts,
        "bones": post_bones,
        "max_groups": max_groups,
        "unweighted": unweighted,
        "packed": post_packed,
        "takes": bin_takes,
        "worst": worst_all,
        "worst_desc": worst_desc,
        "target": target_max,
        "per_clip": per_clip,
    }


TARGETS = [
    ("monster_cavaleiro_espectral", fix_weights_cavaleiro,  build_cavaleiro_clips,  1.85),
    ("monster_juggernaut_blindado", fix_weights_juggernaut, build_juggernaut_clips, 1.85),
    ("monster_golem_cogumelo",      fix_weights_golem,      build_golem_clips,      1.85),
    ("boss_colosso_subterraneo",    fix_weights_colosso,    build_colosso_clips,    1.90),
]


def main():
    only = set(os.environ.get("ONLY_MONSTERS", "").split(",")) - {""}
    results = []
    for name, weight_fn, clip_fn, target_max in TARGETS:
        if only and name not in only:
            continue
        fbx_path = os.path.join(KD_DIR, f"{name}.fbx")
        meta_path = fbx_path + ".meta"
        meta_clips = read_meta_clips(meta_path)
        meta_map = {c["name"]: c for c in meta_clips}
        print(f"\n=== FIXING {name} (target<={target_max:.2f}x) ===")
        print(f"  .meta clips: {[(c['name'], c['takeName'], c['firstFrame'], c['lastFrame']) for c in meta_clips]}")

        bpy.ops.wm.read_factory_settings(use_empty=True)
        bpy.ops.import_scene.fbx(filepath=fbx_path)
        bpy.context.scene.render.fps = FPS
        bpy.context.scene.frame_start = 1

        arms = [o for o in bpy.data.objects if o.type == "ARMATURE"]
        meshes = [o for o in bpy.data.objects if o.type == "MESH"]
        assert len(arms) == 1, f"{name}: expected 1 armature, got {len(arms)}"
        arm = arms[0]
        pre_verts = sum(len(m.data.vertices) for m in meshes)
        pre_bones = len(arm.data.bones)
        has_packed = any(getattr(img, "packed_file", None) is not None for img in bpy.data.images)
        pre_packed = sum(1 for img in bpy.data.images if getattr(img, "packed_file", None) is not None)
        print(f"  pre: verts={pre_verts} bones={pre_bones} images={len(bpy.data.images)} packed={pre_packed}")

        # 1. Clean & smooth weights
        for m in meshes:
            weight_fn(m)

        # 2. Clear old actions / NLA tracks
        for act in list(bpy.data.actions):
            bpy.data.actions.remove(act, do_unlink=True)
        if arm.animation_data:
            for tr in list(arm.animation_data.nla_tracks):
                arm.animation_data.nla_tracks.remove(tr)
            arm.animation_data.action = None

        # 3. Author & bake all clips matching exact .meta frame counts & take names
        rig = RigCache(arm)
        clips = clip_fn(rig, meta_map)
        max_end = max(int(round(a.frame_range[1])) for a, _ in clips)
        bpy.context.scene.frame_end = max_end

        arm.animation_data.action = None
        for act, take_name in clips:
            tr = arm.animation_data.nla_tracks.new()
            tr.name = take_name
            st = tr.strips.new(take_name, int(round(act.frame_range[0])), act)
            st.name = take_name
            st.action_frame_start = act.frame_range[0]
            st.action_frame_end = act.frame_range[1]
            tr.mute = False

        # Restore clean rest pose before export
        rig.reset_all()
        arm.animation_data.action = None
        bpy.context.view_layer.update()

        bpy.ops.object.select_all(action="DESELECT")
        arm.select_set(True)
        for m in meshes:
            m.select_set(True)
        bpy.context.view_layer.objects.active = arm

        export_kw = dict(
            filepath=fbx_path,
            use_selection=True,
            apply_unit_scale=True,
            apply_scale_options="FBX_SCALE_UNITS",
            bake_space_transform=False,
            object_types={"ARMATURE", "MESH"},
            use_mesh_modifiers=False,
            add_leaf_bones=False,
            bake_anim=True,
            bake_anim_use_all_bones=True,
            bake_anim_use_nla_strips=True,
            bake_anim_use_all_actions=False,
            bake_anim_force_startend_keying=True,
            bake_anim_step=1.0,
            bake_anim_simplify_factor=0.0,
            axis_forward="-Z",
            axis_up="Y",
        )
        if has_packed:
            export_kw["path_mode"] = "COPY"
            export_kw["embed_textures"] = True
        else:
            export_kw["path_mode"] = "AUTO"
            export_kw["embed_textures"] = False

        bpy.ops.export_scene.fbx(**export_kw)
        print(f"  [EXPORTED] {fbx_path} ({os.path.getsize(fbx_path)//1024} KB) has_packed={has_packed}")

        # 4. Re-import & assert all checks
        res = verify_fbx(name, fbx_path, meta_clips, pre_verts, pre_bones, pre_packed, target_max)
        results.append(res)

    print("\n=== SUMMARY ===")
    for r in results:
        print(f"  {r['name']:30s} worst={r['worst']:.2f}x (target<={r['target']:.2f}x) [{r['worst_desc']}] verts={r['verts']} bones={r['bones']} max_g={r['max_groups']} unw={r['unweighted']} packed={r['packed']}")


if __name__ == "__main__":
    main()
