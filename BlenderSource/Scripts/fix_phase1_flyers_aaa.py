"""
Phase 1 AAA Rig Weight & Animation Overhaul — 3 Khar-Dun Flyers:
  1. monster_dragaozinho_cristal.fbx
  2. monster_garca_mecanica.fbx
  3. monster_vespa_mecanica.fbx

Exclusively modifies:
  - Game/Assets/Resources/Models/KharDun/monster_dragaozinho_cristal.fbx
  - Game/Assets/Resources/Models/KharDun/monster_garca_mecanica.fbx
  - Game/Assets/Resources/Models/KharDun/monster_vespa_mecanica.fbx

Does NOT modify any .fbx.meta file, vertex counts, UVs, materials, bone names,
or rest transforms.

Run with:
  env -u PYTHONPATH -u PYTHONHOME /usr/bin/blender --background --python \
    BlenderSource/Scripts/fix_phase1_flyers_aaa.py
"""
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
# Smooth easing & shaping helpers (aligned with author_monster_anims_group_b_khardun_aaa.py)
# ---------------------------------------------------------------------------
def clamp01(x):
    return 0.0 if x < 0.0 else (1.0 if x > 1.0 else x)


def smooth01(x):
    c = clamp01(x)
    return c * c * (3.0 - 2.0 * c)


def smoother01(x):
    c = clamp01(x)
    return c * c * c * (c * (c * 6.0 - 15.0) + 10.0)


def lerp(a, b, t):
    return a + (b - a) * t


def seg_pulse(u, a, peak, b, sharp=1.0):
    if u <= a or u >= b:
        return 0.0
    if u <= peak:
        t = (u - a) / max(1e-6, peak - a)
        return smooth01(t) ** sharp
    t = (b - u) / max(1e-6, b - peak)
    return smooth01(t) ** sharp


def seg_hold(u, a, hold_a, hold_b, b):
    if u <= a or u >= b:
        return 0.0
    if u < hold_a:
        return smoother01((u - a) / max(1e-6, hold_a - a))
    if u <= hold_b:
        return 1.0
    return smoother01((b - u) / max(1e-6, b - hold_b))


def seg_to(u, a, b):
    return smoother01((u - a) / max(1e-6, b - a))


def wave_sin(u, cycles=1.0, phase=0.0):
    return math.sin(TAU * (u * cycles + phase))


def wave_cos(u, cycles=1.0, phase=0.0):
    return math.cos(TAU * (u * cycles + phase))


def flap_wave(u, cycles=1.0, lag_rad=0.0):
    ph = TAU * (u * cycles) - lag_rad
    return math.sin(ph) + 0.14 * math.sin(2.0 * ph - 0.45)


def feather_wave(u, cycles=1.0, lag_rad=0.0):
    return math.cos(TAU * (u * cycles) - lag_rad)


def tri_env(u):
    return math.sin(math.pi * clamp01(u))


def bounce_settle(u, settle_start=0.70, bounces=1.0, amp=0.08):
    if u <= settle_start:
        return seg_to(u, 0.0, settle_start)
    t = (u - settle_start) / max(1e-6, 1.0 - settle_start)
    return 1.0 - amp * abs(math.sin(math.pi * bounces * t)) * (1.0 - smooth01(t))


# ---------------------------------------------------------------------------
# .fbx.meta parser (read-only)
# ---------------------------------------------------------------------------
def parse_meta_clips(meta_path):
    with open(meta_path, "r", encoding="utf-8") as f:
        txt = f.read()
    clips = []
    for m in re.finditer(r"- serializedVersion:\s*16\n((?:\s{6}.*\n)+)", txt):
        blk = m.group(1)
        nm = re.search(r"name:\s*(\S+)", blk)
        tn = re.search(r"takeName:\s*([^\n]+)", blk)
        f0 = re.search(r"firstFrame:\s*(\d+)", blk)
        f1 = re.search(r"lastFrame:\s*(\d+)", blk)
        lt = re.search(r"loopTime:\s*(\d+)", blk)
        if nm and tn and f0 and f1:
            clips.append({
                "name": nm.group(1).strip(),
                "takeName": tn.group(1).strip(),
                "firstFrame": int(f0.group(1)),
                "lastFrame": int(f1.group(1)),
                "loopTime": int(lt.group(1)) if lt else 0,
            })
    assert clips, f"No clips parsed from {meta_path}"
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
# World-axis RigCache (Forward=-Y, Back=+Y, Up=+Z, Down=-Z, Left=+X, Right=-X)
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


def bake_action(rig, clip_name, first_frame, last_frame, pose_fn, lock_end_zero=True):
    """
    Bake action on Blender frames [1 .. (last_frame - first_frame + 1)] @ 30fps.
    This guarantees exact frame count matching Unity .fbx.meta (lastFrame - firstFrame).
    """
    n_frames = last_frame - first_frame
    assert n_frames > 0, f"{clip_name}: invalid frame range {first_frame}..{last_frame}"

    act = bpy.data.actions.new(name=clip_name)
    act.use_fake_user = True
    arm = rig.arm
    if not arm.animation_data:
        arm.animation_data_create()
    arm.animation_data.action = act

    bone_names = list(rig.bones.keys())
    fcurves_loc = {}
    fcurves_rot = {}
    for bn in bone_names:
        fcurves_loc[bn] = [act.fcurves.new(data_path=f'pose.bones["{bn}"].location', index=i) for i in range(3)]
        fcurves_rot[bn] = [act.fcurves.new(data_path=f'pose.bones["{bn}"].rotation_quaternion', index=i) for i in range(4)]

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


def _wings_sym_3seg(sh_rx, sh_ry, sh_rz, md_rx, md_ry, md_rz, tp_rx, tp_ry, tp_rz):
    return {
        "Wing_L_Shoulder": (sh_rx, sh_ry, sh_rz),
        "Wing_R_Shoulder": (sh_rx, -sh_ry, -sh_rz),
        "Wing_L_Mid":      (md_rx, md_ry, md_rz),
        "Wing_R_Mid":      (md_rx, -md_ry, -md_rz),
        "Wing_L_Tip":      (tp_rx, tp_ry, tp_rz),
        "Wing_R_Tip":      (tp_rx, -tp_ry, -tp_rz),
    }


# ---------------------------------------------------------------------------
# Weight cleanup, Laplacian smoothing, max-4 limiting & normalization
# ---------------------------------------------------------------------------
def build_mesh_graph(mesh_obj):
    me = mesh_obj.data
    mw = mesh_obj.matrix_world
    n = len(me.vertices)
    cos = [mw @ v.co for v in me.vertices]
    adj = [[] for _ in range(n)]
    for e in me.edges:
        a, b = e.vertices[0], e.vertices[1]
        rl = (cos[b] - cos[a]).length
        adj[a].append((b, rl))
        adj[b].append((a, rl))
    # Connected components
    seen = [False] * n
    comps = []
    for i in range(n):
        if not seen[i]:
            st = [i]
            seen[i] = True
            c = []
            while st:
                u = st.pop()
                c.append(u)
                for nb, _ in adj[u]:
                    if not seen[nb]:
                        seen[nb] = True
                        st.append(nb)
            comps.append(c)
    comps.sort(key=len, reverse=True)
    return cos, adj, comps


def read_weights(mesh_obj):
    me = mesh_obj.data
    vgn = [vg.name for vg in mesh_obj.vertex_groups]
    ws = []
    for v in me.vertices:
        d = {}
        for g in v.groups:
            if g.weight > 1e-6:
                d[vgn[g.group]] = g.weight
        ws.append(d)
    return vgn, ws


def normalize_dict(d, max_groups=4, min_w=1e-4, fallback="Root"):
    if not d:
        return {fallback: 1.0}
    items = [(k, max(0.0, v)) for k, v in d.items() if v > min_w]
    if not items:
        best_k = max(d.items(), key=lambda x: x[1])[0]
        return {best_k: 1.0}
    items.sort(key=lambda x: -x[1])
    if len(items) > max_groups:
        items = items[:max_groups]
    s = sum(v for _, v in items)
    if s <= 1e-8:
        return {fallback: 1.0}
    return {k: v / s for k, v in items}


def write_weights(mesh_obj, ws, bone_names, fallback="Root"):
    # Ensure vertex groups exist for all used bones without renaming/removing existing ones
    vg_map = {vg.name: vg for vg in mesh_obj.vertex_groups}
    for bn in bone_names:
        if bn not in vg_map:
            vg_map[bn] = mesh_obj.vertex_groups.new(name=bn)

    # Clear all groups cleanly and rewrite normalized max-4 weights
    for vg in mesh_obj.vertex_groups:
        vg.remove(range(len(mesh_obj.data.vertices)))

    for vi, raw_d in enumerate(ws):
        nd = normalize_dict(raw_d, max_groups=4, min_w=1e-4, fallback=fallback)
        for bn, w in nd.items():
            vg_map[bn].add([vi], float(w), "REPLACE")


def smooth_weights_laplacian(ws, adj, passes=12, alpha=0.55, fallback="Root", inv_len_blend=0.45):
    """
    Edge-length-aware graph-Laplacian smoothing across mesh edges.
    Blending inverse edge length ensures short edges (primary source of high stretch ratios)
    converge rapidly while preserving broad anatomical zones.
    """
    cur = [normalize_dict(d, max_groups=8, min_w=1e-5, fallback=fallback) for d in ws]
    n = len(cur)
    for _ in range(passes):
        nxt = [None] * n
        for i in range(n):
            nbs = adj[i]
            if not nbs:
                nxt[i] = cur[i]
                continue
            acc = {}
            wsum = 0.0
            for j, rl in nbs:
                # Combined uniform + inverse-length weight (clamped to avoid inf on zero-len edges)
                iw = 1.0 / max(rl, 0.008)
                ef = (1.0 - inv_len_blend) + inv_len_blend * min(iw / 40.0, 4.0)
                wsum += ef
                for k, v in cur[j].items():
                    acc[k] = acc.get(k, 0.0) + v * ef
            inv_w = 1.0 / max(wsum, 1e-8)
            blended = {}
            keys = set(cur[i].keys()) | set(acc.keys())
            for k in keys:
                blended[k] = (1.0 - alpha) * cur[i].get(k, 0.0) + alpha * acc.get(k, 0.0) * inv_w
            nxt[i] = normalize_dict(blended, max_groups=8, min_w=1e-5, fallback=fallback)
        cur = nxt
    return [normalize_dict(d, max_groups=4, min_w=1e-4, fallback=fallback) for d in cur]


def smoothstep(edge0, edge1, x):
    if edge1 == edge0:
        return 1.0 if x >= edge1 else 0.0
    t = clamp01((x - edge0) / (edge1 - edge0))
    return t * t * (3.0 - 2.0 * t)


def point_to_segment_dist(p, a, b):
    ab = b - a
    l2 = ab.length_squared
    if l2 < 1e-10:
        return (p - a).length, 0.0
    t = clamp01((p - a).dot(ab) / l2)
    proj = a + ab * t
    return (p - proj).length, t


def gaussian_falloff(dist, sigma):
    return math.exp(-0.5 * (dist / max(sigma, 1e-4)) ** 2)


def measure_weight_stats(mesh_obj):
    me = mesh_obj.data
    vgn = [vg.name for vg in mesh_obj.vertex_groups]
    unweighted = 0
    over4 = 0
    for v in me.vertices:
        gs = [g for g in v.groups if g.weight > 1e-6]
        if not gs:
            unweighted += 1
        if len(gs) > 4:
            over4 += 1
    disc_edges = 0
    max_l1 = 0.0
    for e in me.edges:
        a, b = e.vertices[0], e.vertices[1]
        wa = {vgn[g.group]: g.weight for g in me.vertices[a].groups}
        wb = {vgn[g.group]: g.weight for g in me.vertices[b].groups}
        l1 = sum(abs(wa.get(k, 0.0) - wb.get(k, 0.0)) for k in set(wa) | set(wb))
        if l1 > max_l1:
            max_l1 = l1
        if l1 > 0.6:
            disc_edges += 1
    return unweighted, over4, disc_edges, max_l1


def measure_all_clips_stretch(arm, meshes):
    """
    Re-evaluate deformed edge lengths vs rest edge lengths across all actions,
    sampling 0%, 25%, 50%, 75%, 100%.
    """
    orig_pose = arm.data.pose_position
    arm.data.pose_position = "REST"
    bpy.context.view_layer.update()
    deps = bpy.context.evaluated_depsgraph_get()
    rest_data = []
    for m in meshes:
        ev = m.evaluated_get(deps)
        me = ev.to_mesh()
        verts = [m.matrix_world @ v.co for v in me.vertices]
        edges = []
        for e in me.edges:
            a, b = e.vertices[0], e.vertices[1]
            rl = (verts[b] - verts[a]).length
            if rl > 1e-5:
                edges.append((a, b, rl))
        ev.to_mesh_clear()
        rest_data.append((m, edges))

    arm.data.pose_position = "POSE"
    results = {}
    fracs = [0.0, 0.25, 0.5, 0.75, 1.0]
    for act in sorted(bpy.data.actions, key=lambda a: a.name):
        arm.animation_data.action = act
        f0, f1 = act.frame_range
        max_s = 1.0
        max_info = None
        for fr in fracs:
            frame = f0 + (f1 - f0) * fr
            bpy.context.scene.frame_set(int(round(frame)))
            bpy.context.view_layer.update()
            deps = bpy.context.evaluated_depsgraph_get()
            for m, edges in rest_data:
                ev = m.evaluated_get(deps)
                me = ev.to_mesh()
                verts = [m.matrix_world @ v.co for v in me.vertices]
                for a, b, rl in edges:
                    dl = (verts[b] - verts[a]).length
                    r = dl / rl
                    if r > max_s:
                        max_s = r
                        max_info = (fr, frame, m.name, a, b, rl, dl)
                ev.to_mesh_clear()
        results[act.name] = (max_s, max_info)
    arm.data.pose_position = orig_pose
    return results


# ---------------------------------------------------------------------------
# 1. monster_dragaozinho_cristal — Smooth weights + graceful crystal dragon clips
# ---------------------------------------------------------------------------
def clean_weights_dragaozinho(arm, mesh_obj):
    cos, adj, _ = build_mesh_graph(mesh_obj)
    bone_segs = {
        b.name: (arm.matrix_world @ b.head_local, arm.matrix_world @ b.tail_local)
        for b in arm.data.bones
    }
    bone_names = list(bone_segs.keys())

    # Pure clean anatomical bone-chain weights (zero legacy Head<->Wing L1=2.0 contamination!).
    # Strict spatial gating ensures distant/opposing bones (e.g. Head vs Wing_Tip, Wing_L vs Wing_R)
    # never share an edge or compete for the 4th skin-weight slot.
    cleaned = []
    for p in cos:
        ax = abs(p.x)
        dw = {}
        for bn, (ha, hb) in bone_segs.items():
            d, _ = point_to_segment_dist(p, ha, hb)
            if bn == "Root":
                sigma = 0.38
                val = gaussian_falloff(d, sigma)
                val *= 1.0 - smoothstep(0.32, 0.74, ax)
            elif bn == "Neck":
                sigma = 0.24
                val = gaussian_falloff(d, sigma)
                val *= 1.0 - smoothstep(0.12, 0.28, ax)
                val *= 1.0 - smoothstep(-0.08, 0.14, p.y)
            elif bn == "Head":
                sigma = 0.24
                val = gaussian_falloff(d, sigma)
                val *= 1.0 - smoothstep(0.10, 0.26, ax)
                val *= 1.0 - smoothstep(-0.22, -0.02, p.y)
            elif bn == "Tail":
                sigma = 0.26
                val = gaussian_falloff(d, sigma)
                val *= 1.0 - smoothstep(0.22, 0.42, ax)
                val *= smoothstep(0.00, 0.20, p.y)
            elif bn == "Leg_L":
                sigma = 0.22
                val = gaussian_falloff(d, sigma)
                val *= smoothstep(0.01, 0.14, p.x)
                val *= 1.0 - smoothstep(0.56, 0.80, p.z)
                val *= 1.0 - smoothstep(0.24, 0.44, ax)
            elif bn == "Leg_R":
                sigma = 0.22
                val = gaussian_falloff(d, sigma)
                val *= smoothstep(0.01, 0.14, -p.x)
                val *= 1.0 - smoothstep(0.56, 0.80, p.z)
                val *= 1.0 - smoothstep(0.24, 0.44, ax)
            elif bn == "Wing_L_Shoulder":
                val = gaussian_falloff(d, 0.32)
                val *= smoothstep(0.08, 0.34, p.x)
                val *= 1.0 - smoothstep(0.56, 0.82, p.x)
                val *= smoothstep(0.52, 0.82, p.z)
                val *= smoothstep(-0.62, -0.26, p.y)
            elif bn == "Wing_L_Mid":
                val = gaussian_falloff(d, 0.34)
                val *= smoothstep(0.36, 0.66, p.x)
                val *= 1.0 - smoothstep(0.82, 1.04, p.x)
                val *= smoothstep(0.70, 0.98, p.z)
            elif bn == "Wing_L_Tip":
                val = gaussian_falloff(d, 0.34)
                val *= smoothstep(0.62, 0.86, p.x)
            elif bn == "Wing_R_Shoulder":
                val = gaussian_falloff(d, 0.32)
                val *= smoothstep(0.08, 0.34, -p.x)
                val *= 1.0 - smoothstep(0.56, 0.82, -p.x)
                val *= smoothstep(0.52, 0.82, p.z)
                val *= smoothstep(-0.62, -0.26, p.y)
            elif bn == "Wing_R_Mid":
                val = gaussian_falloff(d, 0.34)
                val *= smoothstep(0.36, 0.66, -p.x)
                val *= 1.0 - smoothstep(0.82, 1.04, -p.x)
                val *= smoothstep(0.70, 0.98, p.z)
            elif bn == "Wing_R_Tip":
                val = gaussian_falloff(d, 0.34)
                val *= smoothstep(0.62, 0.86, -p.x)
            else:
                val = 0.0
            if val > 1e-4:
                dw[bn] = val
        # Broad smooth Root anchor across chest/wing-base so short seam edges never exceed 1.8x
        if ax < 0.56 and p.y > -0.62 and p.y < 0.44:
            dw["Root"] = dw.get("Root", 0.0) + 0.35 * (1.0 - smoothstep(0.28, 0.56, ax))
        cleaned.append(normalize_dict(dw, max_groups=4, min_w=1e-4, fallback="Root"))

    # Broad edge-length-aware graph-Laplacian smoothing (16 + 14 passes)
    smoothed = smooth_weights_laplacian(cleaned, adj, passes=16, alpha=0.58, fallback="Root", inv_len_blend=0.45)
    smoothed = smooth_weights_laplacian(smoothed, adj, passes=14, alpha=0.52, fallback="Root", inv_len_blend=0.60)
    # Apply gentle wide post-diffusion damping so Head/Neck never touch Wing_Mid
    for i, p in enumerate(cos):
        ax = abs(p.x)
        d = dict(smoothed[i])
        hn_fade = 1.0 - smoothstep(0.14, 0.28, ax)
        for k in ("Head", "Neck"):
            if k in d:
                keep = d[k] * hn_fade
                d["Root"] = d.get("Root", 0.0) + (d[k] - keep)
                if keep > 1e-4:
                    d[k] = keep
                else:
                    d.pop(k)
        wm_fade = smoothstep(0.34, 0.60, ax)
        for k in ("Wing_L_Mid", "Wing_R_Mid"):
            if k in d:
                keep = d[k] * wm_fade
                d["Root"] = d.get("Root", 0.0) + (d[k] - keep)
                if keep > 1e-4:
                    d[k] = keep
                else:
                    d.pop(k)
        smoothed[i] = normalize_dict(d, max_groups=4, min_w=1e-4, fallback="Root")
    smoothed = smooth_weights_laplacian(smoothed, adj, passes=10, alpha=0.52, fallback="Root", inv_len_blend=0.65)
    # Hard safety zeroing of tiny residual (<0.02) cross-zone bleed into Root
    for i, p in enumerate(cos):
        ax = abs(p.x)
        d = dict(smoothed[i])
        if ax > 0.30:
            for k in ("Head", "Neck"):
                if k in d:
                    d["Root"] = d.get("Root", 0.0) + d.pop(k)
        if ax < 0.34:
            for k in ("Wing_L_Mid", "Wing_R_Mid"):
                if k in d:
                    d["Root"] = d.get("Root", 0.0) + d.pop(k)
        smoothed[i] = normalize_dict(d, max_groups=4, min_w=1e-4, fallback="Root")
    # Also do a tiny local relaxation exclusively over any high-gradient edges
    for _ in range(4):
        smoothed = smooth_weights_laplacian(smoothed, adj, passes=1, alpha=0.45, fallback="Root", inv_len_blend=0.70)
    write_weights(mesh_obj, smoothed, bone_names, fallback="Root")


def build_dragaozinho_cristal(rig, meta_map):
    clips = []

    def idle(u):
        f0 = flap_wave(u, 2.0, 0.00)
        f1 = flap_wave(u, 2.0, 0.35)
        f2 = flap_wave(u, 2.0, 0.70)
        fe0 = feather_wave(u, 2.0, 0.00)
        fe1 = feather_wave(u, 2.0, 0.35)
        fe2 = feather_wave(u, 2.0, 0.70)
        dz = 0.14 + 0.09 * wave_sin(u, 2.0, -0.14)
        dx = 0.04 * wave_sin(u, 1.0)
        dy = 0.03 * wave_cos(u, 2.0)
        p = {
            "Root": (3.0 * wave_sin(u, 2.0, -0.2), 3.5 * wave_sin(u, 1.0), 4.0 * wave_sin(u, 1.0, 0.2), dx, dy, dz),
            "Neck": (-4.5 * wave_sin(u, 2.0, 0.1), 0.0, 8.0 * wave_sin(u, 1.0, 0.15)),
            "Head": (5.5 * wave_sin(u, 2.0, 0.2), -3.5 * wave_sin(u, 1.0, 0.3), 10.0 * wave_sin(u, 1.0, 0.25)),
            "Tail": (7.5 * wave_sin(u, 2.0, -0.35), 0.0, 10.0 * wave_sin(u, 1.0, 0.35)),
            "Leg_L": (12.0 + 4.5 * wave_sin(u, 2.0, -0.25), -3.0, 0.0),
            "Leg_R": (12.0 + 4.5 * wave_sin(u, 2.0, -0.25), 3.0, 0.0),
        }
        p.update(_wings_sym_3seg(
            4.0 * fe0, 5.0 + 19.0 * f0, -4.0 * f0,
            5.0 * fe1, 2.0 + 14.0 * f1, -3.5 * f1,
            6.0 * fe2, -1.0 + 17.0 * f2, -4.0 * f2,
        ))
        return p

    def walk(u):
        # Graceful level forward glide (no extreme nose-dive!)
        f0 = flap_wave(u, 1.0, 0.00)
        f1 = flap_wave(u, 1.0, 0.36)
        f2 = flap_wave(u, 1.0, 0.72)
        fe0 = feather_wave(u, 1.0, 0.00)
        fe1 = feather_wave(u, 1.0, 0.36)
        fe2 = feather_wave(u, 1.0, 0.72)
        p = {
            "Root": (7.0 + 3.5 * wave_sin(u, 1.0, -0.2), 4.0 * wave_sin(u, 1.0), 3.0 * wave_cos(u, 1.0),
                     0.0, -0.04 * wave_cos(u, 1.0), 0.14 + 0.08 * wave_sin(u, 1.0, -0.2)),
            "Neck": (-5.0 + 3.0 * f0, 0.0, 0.0),
            "Head": (-3.0 - 2.5 * f0, 0.0, 0.0),
            "Tail": (9.0 * wave_sin(u, 1.0, -0.35), 0.0, 8.0 * wave_sin(u, 1.0)),
            "Leg_L": (22.0 + 4.0 * f0, -4.0, 0.0),
            "Leg_R": (22.0 + 4.0 * f0, 4.0, 0.0),
        }
        p.update(_wings_sym_3seg(
            6.0 * fe0, 6.0 + 24.0 * f0, -5.0 * f0,
            6.5 * fe1, 3.0 + 16.0 * f1, -4.0 * f1,
            7.0 * fe2, 0.0 + 18.0 * f2, -4.5 * f2,
        ))
        return p

    def attack(u):
        # Smooth anticipation rise -> crisp darting crystal bite lunge -> balanced flap recovery
        lag1, lag2 = 0.06, 0.12
        w0 = seg_pulse(u, 0.00, 0.32, 0.54)
        d0 = seg_pulse(u, 0.34, 0.54, 0.88)
        w1 = seg_pulse(u, 0.00 + lag1 * 0.5, 0.32 + lag1, 0.54 + lag1)
        d1 = seg_pulse(u, 0.34 + lag1 * 0.7, 0.54 + lag1, 0.88 + lag1 * 0.5)
        w2 = seg_pulse(u, 0.00 + lag2 * 0.5, 0.32 + lag2, 0.54 + lag2)
        d2 = seg_pulse(u, 0.34 + lag2 * 0.7, 0.54 + lag2, 0.90 + lag2 * 0.5)
        p = {
            "Root": (-12.0 * w0 + 16.0 * d0, 0.0, 0.0, 0.0, 0.14 * w0 - 0.28 * d0, 0.18 * w0 - 0.08 * d0),
            "Neck": (-12.0 * w0 + 18.0 * d0, 0.0, 0.0),
            "Head": (-9.0 * w0 + 14.0 * d0, 0.0, 0.0),
            "Tail": (12.0 * w0 - 15.0 * d0, 0.0, 0.0),
            "Leg_L": (14.0 * w0 - 12.0 * d0, 0.0, 0.0),
            "Leg_R": (14.0 * w0 - 12.0 * d0, 0.0, 0.0),
        }
        p.update(_wings_sym_3seg(
            -4.0 * w0 + 6.0 * d0, -24.0 * w0 + 22.0 * d0, -6.0 * w0 + 4.0 * d0,
            -5.0 * w1 + 6.0 * d1, -15.0 * w1 + 16.0 * d1, -4.0 * w1 + 4.0 * d1,
            -6.0 * w2 + 7.0 * d2, -16.0 * w2 + 18.0 * d2, -5.0 * w2 + 5.0 * d2,
        ))
        return p

    def skill(u):
        # Crystal Breath Barrage: graceful rise -> steady pulsing hover-breath -> smooth settle
        rise = seg_pulse(u, 0.0, 0.34, 0.54)
        breath = seg_hold(u, 0.36, 0.45, 0.78, 0.96)
        pulse = wave_sin(u, 5.0) * breath
        p0 = flap_wave(u, 3.0, 0.00) * breath
        p1 = flap_wave(u, 3.0, 0.36) * breath
        p2 = flap_wave(u, 3.0, 0.72) * breath
        r1 = seg_pulse(u, 0.03, 0.38, 0.58)
        r2 = seg_pulse(u, 0.06, 0.42, 0.62)
        p = {
            "Root": (-14.0 * rise + 14.0 * breath, 4.0 * pulse, 5.0 * pulse,
                     0.0, 0.14 * rise - 0.24 * breath, 0.30 * rise + 0.14 * breath),
            "Neck": (-14.0 * rise + 16.0 * breath, 0.0, 9.0 * pulse),
            "Head": (-10.0 * rise + 14.0 * breath, 0.0, 7.0 * pulse),
            "Tail": (12.0 * rise - 12.0 * breath, 0.0, -12.0 * pulse),
            "Leg_L": (18.0 * rise + 12.0 * breath, 0.0, 0.0),
            "Leg_R": (18.0 * rise + 12.0 * breath, 0.0, 0.0),
        }
        p.update(_wings_sym_3seg(
            -6.0 * rise + 5.0 * p0, -24.0 * rise + 14.0 * breath + 15.0 * p0, -7.0 * rise,
            -5.0 * r1 + 6.0 * p1,   -15.0 * r1 + 10.0 * breath + 12.0 * p1,   -4.0 * r1,
            -5.0 * r2 + 6.0 * p2,   -16.0 * r2 + 12.0 * breath + 14.0 * p2,   -5.0 * r2,
        ))
        return p

    def hit(u):
        env = seg_pulse(u, 0.0, 0.24, 1.0)
        sh0 = math.sin(TAU * u * 3.0) * (1.0 - smooth01(u))
        sh1 = math.sin(TAU * u * 3.0 - 0.36) * (1.0 - smooth01(u)) * env
        sh2 = math.sin(TAU * u * 3.0 - 0.72) * (1.0 - smooth01(u)) * env
        p = {
            "Root": (-14.0 * env, 10.0 * sh0 * env, -9.0 * env, 0.0, 0.12 * env, 0.08 - 0.05 * env),
            "Neck": (-10.0 * env, 6.0 * sh0 * env, 8.0 * sh0 * env),
            "Head": (-11.0 * env, 7.0 * sh0 * env, -9.0 * sh0 * env),
            "Tail": (12.0 * env, 0.0, 12.0 * sh0 * env),
            "Leg_L": (9.0 * env, 0.0, 0.0),
            "Leg_R": (9.0 * env, 0.0, 0.0),
        }
        p.update(_wings_sym_3seg(
            -4.0 * env, -16.0 * env + 13.0 * sh0 * env, 0.0,
            -4.0 * env, -12.0 * env + 12.0 * sh1,       0.0,
            -4.0 * env, -14.0 * env + 14.0 * sh2,       0.0,
        ))
        return p

    def death(u):
        # Dramatic tumble to ground with clean wing fold/drape (zero armpit tear!)
        stagger = seg_pulse(u, 0.0, 0.18, 0.36)
        drop0 = bounce_settle(clamp01((u - 0.14) / 0.86), 0.72, 1.0, 0.07)
        drop1 = bounce_settle(clamp01((u - 0.20) / 0.80), 0.72, 1.0, 0.08)
        drop2 = bounce_settle(clamp01((u - 0.26) / 0.74), 0.74, 1.0, 0.08)
        p = {
            "Root": (-14.0 * stagger + 54.0 * drop0, 34.0 * drop0 + 12.0 * stagger, 22.0 * drop0,
                     0.0, 0.10 * stagger, 0.08 * stagger - 0.36 * drop0),
            "Neck": (-12.0 * stagger + 18.0 * drop0, 8.0 * drop0, -12.0 * drop0),
            "Head": (-10.0 * stagger + 20.0 * drop0, 10.0 * drop0, -10.0 * drop0),
            "Tail": (14.0 * drop0, 10.0 * drop0, -18.0 * drop0),
            "Leg_L": (24.0 * drop0, -12.0 * drop0, 0.0),
            "Leg_R": (24.0 * drop0, 12.0 * drop0, 0.0),
        }
        p.update(_wings_sym_3seg(
            -4.0 * drop0, -10.0 * stagger + 19.0 * drop0, 7.0 * drop0,
            -3.0 * drop1,  -7.0 * stagger + 12.0 * drop1, 5.0 * drop1,
            -3.0 * drop2,  -8.0 * stagger + 13.0 * drop2, 6.0 * drop2,
        ))
        return p

    fns = {"idle": idle, "walk": walk, "attack": attack, "skill": skill, "hit": hit, "death": death}
    for cn in ["idle", "walk", "attack", "skill", "hit", "death"]:
        mc = meta_map[cn]
        clips.append(bake_action(rig, mc["takeName"], mc["firstFrame"], mc["lastFrame"], fns[cn], lock_end_zero=(cn != "death")))
    return clips


# ---------------------------------------------------------------------------
# 2. monster_garca_mecanica — Clean folded-wing blend + graceful beak-dive skill
# ---------------------------------------------------------------------------
def clean_weights_garca(arm, mesh_obj):
    cos, adj, _ = build_mesh_graph(mesh_obj)
    bone_segs = {
        b.name: (arm.matrix_world @ b.head_local, arm.matrix_world @ b.tail_local)
        for b in arm.data.bones
    }
    bone_names = list(bone_segs.keys())

    # The mechanical heron has folded wings sculpted right against its body (X in [-0.31, +0.32]).
    # Strict midline gating ensures Wing_L and Wing_R NEVER coexist or tear the central back/tail!
    cleaned = []
    for p in cos:
        dw = {}
        for bn, (ha, hb) in bone_segs.items():
            d, _ = point_to_segment_dist(p, ha, hb)
            if bn == "Root":
                val = gaussian_falloff(d, 0.24)
                val *= 1.0 - smoothstep(1.12, 1.38, p.z)
                val *= 1.0 - smoothstep(0.45, 0.72, p.y)
            elif bn == "Spine":
                val = gaussian_falloff(d, 0.34)
            elif bn == "Neck":
                val = gaussian_falloff(d, 0.22)
                val *= smoothstep(1.18, 1.42, p.z)
                val *= 1.0 - smoothstep(0.06, 0.24, p.y)
            elif bn == "Head":
                val = gaussian_falloff(d, 0.24)
                val *= smoothstep(1.48, 1.72, p.z)
            elif bn == "Leg_L":
                val = gaussian_falloff(d, 0.16)
                val *= smoothstep(0.005, 0.055, p.x)
                val *= 1.0 - smoothstep(0.84, 1.02, p.z)
                val *= 1.0 - smoothstep(0.24, 0.42, abs(p.y))
            elif bn == "Leg_R":
                val = gaussian_falloff(d, 0.16)
                val *= smoothstep(0.005, 0.055, -p.x)
                val *= 1.0 - smoothstep(0.84, 1.02, p.z)
                val *= 1.0 - smoothstep(0.24, 0.42, abs(p.y))
            elif bn == "Wing_L_Shoulder":
                val = gaussian_falloff(d, 0.24) * 0.44
                val *= smoothstep(0.03, 0.18, p.x)
                val *= smoothstep(0.88, 1.08, p.z)
                val *= smoothstep(-0.04, 0.16, p.y)
                val *= 1.0 - smoothstep(0.36, 0.58, p.y)
            elif bn == "Wing_L_Mid":
                val = gaussian_falloff(d, 0.24) * 0.42
                val *= smoothstep(0.04, 0.19, p.x)
                val *= smoothstep(0.74, 0.94, p.z)
                val *= smoothstep(0.18, 0.38, p.y)
                val *= 1.0 - smoothstep(0.58, 0.80, p.y)
            elif bn == "Wing_L_Tip":
                val = gaussian_falloff(d, 0.24) * 0.38
                val *= smoothstep(0.04, 0.19, p.x)
                val *= smoothstep(0.56, 0.78, p.z)
                val *= smoothstep(0.42, 0.62, p.y)
            elif bn == "Wing_R_Shoulder":
                val = gaussian_falloff(d, 0.24) * 0.44
                val *= smoothstep(0.03, 0.18, -p.x)
                val *= smoothstep(0.88, 1.08, p.z)
                val *= smoothstep(-0.04, 0.16, p.y)
                val *= 1.0 - smoothstep(0.36, 0.58, p.y)
            elif bn == "Wing_R_Mid":
                val = gaussian_falloff(d, 0.24) * 0.42
                val *= smoothstep(0.04, 0.19, -p.x)
                val *= smoothstep(0.74, 0.94, p.z)
                val *= smoothstep(0.18, 0.38, p.y)
                val *= 1.0 - smoothstep(0.58, 0.80, p.y)
            elif bn == "Wing_R_Tip":
                val = gaussian_falloff(d, 0.24) * 0.38
                val *= smoothstep(0.04, 0.19, -p.x)
                val *= smoothstep(0.56, 0.78, p.z)
                val *= smoothstep(0.42, 0.62, p.y)
            else:
                val = 0.0
            if val > 1e-4:
                dw[bn] = val
        # Smooth Spine anchor across the torso/folded-wing shell (prevents body tearing)
        if p.z > 0.55 and p.z < 1.38 and p.y > -0.35:
            dw["Spine"] = dw.get("Spine", 0.0) + 0.65
        cleaned.append(normalize_dict(dw, max_groups=4, min_w=1e-4, fallback="Spine"))

    # 18-pass graph-Laplacian smoothing + wide midline fade
    smoothed = smooth_weights_laplacian(cleaned, adj, passes=18, alpha=0.58, fallback="Spine", inv_len_blend=0.45)
    # Apply wide smooth midline fade before final polish so opposite wings never touch across X=0
    for i, p in enumerate(cos):
        d = dict(smoothed[i])
        wl = smoothstep(0.025, 0.18, p.x)
        wr = smoothstep(0.025, 0.18, -p.x)
        for k in ("Wing_L_Shoulder", "Wing_L_Mid", "Wing_L_Tip"):
            if k in d:
                keep = d[k] * wl
                d["Spine"] = d.get("Spine", 0.0) + (d[k] - keep)
                if keep > 1e-4:
                    d[k] = keep
                else:
                    d.pop(k)
        for k in ("Wing_R_Shoulder", "Wing_R_Mid", "Wing_R_Tip"):
            if k in d:
                keep = d[k] * wr
                d["Spine"] = d.get("Spine", 0.0) + (d[k] - keep)
                if keep > 1e-4:
                    d[k] = keep
                else:
                    d.pop(k)
        smoothed[i] = normalize_dict(d, max_groups=4, min_w=1e-4, fallback="Spine")
    smoothed = smooth_weights_laplacian(smoothed, adj, passes=12, alpha=0.50, fallback="Spine", inv_len_blend=0.65)
    # Final hard safety: strictly zero any tiny diffused opposite-wing residual near X=0 into Spine
    for i, p in enumerate(cos):
        d = dict(smoothed[i])
        if p.x <= 0.025:
            for k in ("Wing_L_Shoulder", "Wing_L_Mid", "Wing_L_Tip"):
                if k in d:
                    d["Spine"] = d.get("Spine", 0.0) + d.pop(k)
        if p.x >= -0.025:
            for k in ("Wing_R_Shoulder", "Wing_R_Mid", "Wing_R_Tip"):
                if k in d:
                    d["Spine"] = d.get("Spine", 0.0) + d.pop(k)
        smoothed[i] = normalize_dict(d, max_groups=4, min_w=1e-4, fallback="Spine")
    write_weights(mesh_obj, smoothed, bone_names, fallback="Spine")


def build_garca_mecanica(rig, meta_map):
    clips = []

    def idle(u):
        # Poised mechanical heron: alert breathing, graceful head scan, subtle folded-wing flare (<=10 deg)
        br = wave_sin(u, 2.0)
        sw = wave_sin(u, 1.0)
        f0 = 0.5 + 0.5 * flap_wave(u, 2.0, 0.00)
        f1 = flap_wave(u, 2.0, 0.35)
        f2 = flap_wave(u, 2.0, 0.70)
        p = {
            "Root": (1.8 * br, 2.0 * sw, 2.5 * sw, 0.0, 0.0, 0.0),
            "Spine": (3.2 * br, -2.0 * sw, 2.8 * sw),
            "Neck": (-5.0 * br + 3.5 * f0, 3.0 * sw, 11.0 * wave_sin(u, 1.0, 0.16)),
            "Head": (6.0 * br - 4.0 * f0, -3.0 * wave_sin(u, 1.0, 0.3), 14.0 * wave_sin(u, 1.0, 0.25)),
            "Leg_L": (-1.5 * br, -1.5 * sw, 0.0),
            "Leg_R": (-1.5 * br, -1.5 * sw, 0.0),
        }
        p.update(_wings_sym_3seg(
            1.5 + 7.5 * f0, -1.5 * f0, -1.0 - 8.5 * f0,
            -4.5 * f1,       1.5 * f1,  4.0 * f1,
             5.0 * f2,      -2.0 * f2, -5.0 * f2,
        ))
        return p

    def walk(u):
        # Dignified wading heron stride with synchronized neck bob and gentle wing balance (<=12 deg flare)
        ph = wave_sin(u, 1.0)
        c = wave_cos(u, 1.0)
        f0 = 0.5 + 0.5 * flap_wave(u, 1.0, 0.00)
        f1 = flap_wave(u, 1.0, 0.38)
        f2 = flap_wave(u, 1.0, 0.76)
        p = {
            "Root": (3.5 + 2.2 * abs(ph), 3.2 * ph, -4.0 * ph, 0.02 * ph, 0.0, -0.022 * abs(c)),
            "Spine": (4.0 + 2.2 * abs(c), -2.5 * ph, 5.5 * ph),
            "Neck": (8.0 * wave_sin(u, 2.0, -0.15), 0.0, -5.0 * ph),
            "Head": (-8.0 * wave_sin(u, 2.0, -0.15), 0.0, -3.5 * ph),
            "Leg_L": (-24.0 * ph, 0.0, 0.0),
            "Leg_R": (24.0 * ph, 0.0, 0.0),
        }
        p.update(_wings_sym_3seg(
            1.5 + 8.5 * f0, -2.0 * f0, -1.5 - 10.0 * f0,
            -5.0 * f1,       2.0 * f1,  5.0 * f1,
             5.5 * f2,      -2.0 * f2, -5.5 * f2,
        ))
        return p

    def attack(u):
        # Coiled S-curve pull back -> razor-fast forward beak strike -> poised recoil (moderate ±16 deg wing flare)
        w0 = seg_pulse(u, 0.00, 0.34, 0.54)
        j0 = seg_pulse(u, 0.36, 0.54, 0.88)
        w1 = seg_pulse(u, 0.03, 0.38, 0.58)
        j1 = seg_pulse(u, 0.39, 0.58, 0.90)
        w2 = seg_pulse(u, 0.06, 0.42, 0.62)
        j2 = seg_pulse(u, 0.42, 0.62, 0.94)
        p = {
            "Root": (-8.0 * w0 + 11.0 * j0, 0.0, 0.0, 0.0, 0.14 * w0 - 0.24 * j0, 0.0),
            "Spine": (-8.0 * w0 + 12.0 * j0, 0.0, 0.0),
            "Neck": (-22.0 * w0 + 34.0 * j0, 0.0, 0.0),
            "Head": (-14.0 * w0 + 18.0 * j0, 0.0, 0.0),
            "Leg_L": (-12.0 * w0 - 10.0 * j0, 0.0, 0.0),
            "Leg_R": (10.0 * w0 + 10.0 * j0, 0.0, 0.0),
        }
        p.update(_wings_sym_3seg(
            12.0 * w0 - 5.0 * j0, -3.0 * w0, -15.0 * w0 + 2.0 * j0,
            -6.0 * w1 + 6.0 * j1,  2.0 * w1,   7.0 * w1 - 6.0 * j1,
             7.0 * w2 - 6.0 * j2, -2.5 * w2,  -7.0 * w2 + 6.0 * j2,
        ))
        return p

    def skill(u):
        # Crisp graceful forward beak-dive lunge (NOT folding into a crumpled ball!)
        # Phase 1: poised rear/hop takeoff with slight wing flare (±18 deg)
        # Phase 2: streamlined horizontal dart forward (-Y) with straight counter-pitched neck & piercing beak!
        # Phase 3: smooth landing & upright recovery
        prep = seg_pulse(u, 0.00, 0.26, 0.46)
        dive = seg_pulse(u, 0.30, 0.56, 0.88)
        settle = seg_pulse(u, 0.72, 0.86, 1.0)
        d1 = seg_pulse(u, 0.33, 0.59, 0.90)
        d2 = seg_pulse(u, 0.36, 0.62, 0.92)
        p = {
            # Lean forward gracefully (+22 deg max), lift slightly on leap, dart forward (-0.40m Y)
            "Root": (-10.0 * prep + 22.0 * dive - 4.0 * settle, 3.0 * wave_sin(u, 1.0) * dive, 0.0,
                     0.0, 0.16 * prep - 0.40 * dive, 0.36 * prep + 0.12 * dive),
            # Spine extends smoothly with body (+10 deg, NOT collapsing!)
            "Spine": (-8.0 * prep + 10.0 * dive, 0.0, 0.0),
            # Neck pitches forward cleanly to align straight horizontal toward target (+14 deg)
            "Neck": (-16.0 * prep + 14.0 * dive, 0.0, 0.0),
            # Head counter-pitches UP (-18 deg) relative to Neck so beak points dead-ahead like a spear!
            "Head": (8.0 * prep - 18.0 * dive, 0.0, 0.0),
            # Legs tuck slightly back during airborne lunge
            "Leg_L": (16.0 * prep + 24.0 * dive, 0.0, 0.0),
            "Leg_R": (16.0 * prep + 24.0 * dive, 0.0, 0.0),
        }
        # Moderate ±18 deg wing flare for dramatic aerodynamic heron silhouette with ZERO body tear
        p.update(_wings_sym_3seg(
            12.0 * prep + 6.0 * dive, -4.0 * prep - 3.0 * dive, -16.0 * prep - 18.0 * dive,
            -5.0 * prep + 5.0 * d1,    2.0 * prep,               6.0 * prep - 5.0 * d1,
             6.0 * prep - 5.0 * d2,   -2.0 * prep,              -6.0 * prep + 5.0 * d2,
        ))
        return p

    def hit(u):
        env = seg_pulse(u, 0.0, 0.24, 1.0)
        sh0 = math.sin(TAU * u * 3.0) * (1.0 - smooth01(u))
        sh1 = math.sin(TAU * u * 3.0 - 0.36) * (1.0 - smooth01(u)) * env
        sh2 = math.sin(TAU * u * 3.0 - 0.72) * (1.0 - smooth01(u)) * env
        p = {
            "Root": (-10.0 * env, 8.0 * sh0 * env, -8.0 * env, 0.0, 0.10 * env, 0.0),
            "Spine": (-10.0 * env, -4.5 * sh0 * env, 6.0 * sh0 * env),
            "Neck": (-16.0 * env, 7.0 * sh0 * env, 10.0 * sh0 * env),
            "Head": (-14.0 * env, 9.0 * sh0 * env, -12.0 * sh0 * env),
            "Leg_L": (8.0 * env, 0.0, 0.0),
            "Leg_R": (-10.0 * env, 0.0, 0.0),
        }
        p.update(_wings_sym_3seg(
            10.0 * env + 7.0 * sh0 * env, 0.0, -12.0 * env - 6.0 * sh0 * env,
            -5.0 * env - 8.0 * sh1,       0.0,   5.0 * env + 7.0 * sh1,
             6.0 * env + 8.0 * sh2,       0.0,  -6.0 * env - 7.0 * sh2,
        ))
        return p

    def death(u):
        # Mechanical power-down stagger -> graceful side collapse keeping body/folded wings intact
        seize = wave_sin(u, 4.0) * seg_pulse(u, 0.0, 0.16, 0.34)
        f0 = bounce_settle(clamp01((u - 0.16) / 0.84), 0.70, 1.0, 0.07)
        f1 = bounce_settle(clamp01((u - 0.22) / 0.78), 0.70, 1.0, 0.08)
        f2 = bounce_settle(clamp01((u - 0.28) / 0.72), 0.72, 1.0, 0.08)
        fl0 = seg_pulse(u, 0.10, 0.32, 0.56)
        fl1 = seg_pulse(u, 0.14, 0.36, 0.60)
        fl2 = seg_pulse(u, 0.18, 0.40, 0.64)
        p = {
            "Root": (24.0 * f0 + 8.0 * seize, 34.0 * f0 + 8.0 * seize, 16.0 * f0,
                     0.0, 0.06 * seize, -0.44 * f0),
            "Spine": (18.0 * f0, 10.0 * f0, -8.0 * f0),
            "Neck": (36.0 * f0 + 10.0 * seize, 12.0 * f0, 18.0 * f0),
            "Head": (24.0 * f0, -12.0 * f0, 14.0 * f0),
            "Leg_L": (-36.0 * f0, -12.0 * f0, 0.0),
            "Leg_R": (-28.0 * f0, 12.0 * f0, 0.0),
        }
        p.update(_wings_sym_3seg(
            12.0 * fl0 - 4.0 * f0, -3.5 * f0, -15.0 * fl0 - 10.0 * f0,
            -7.0 * fl1 + 5.0 * f1,  2.5 * f1,   7.0 * fl1 - 6.0 * f1,
             8.0 * fl2 - 6.0 * f2, -3.0 * f2,  -8.0 * fl2 - 7.0 * f2,
        ))
        return p

    fns = {"idle": idle, "walk": walk, "attack": attack, "skill": skill, "hit": hit, "death": death}
    for cn in ["idle", "walk", "attack", "skill", "hit", "death"]:
        mc = meta_map[cn]
        clips.append(bake_action(rig, mc["takeName"], mc["firstFrame"], mc["lastFrame"], fns[cn], lock_end_zero=(cn != "death")))
    return clips


# ---------------------------------------------------------------------------
# 3. monster_vespa_mecanica — Fix thorax discontinuity + sharp hovering wasp clips
# ---------------------------------------------------------------------------
def clean_weights_vespa(arm, mesh_obj):
    cos, adj, comps = build_mesh_graph(mesh_obj)
    bone_segs = {
        b.name: (arm.matrix_world @ b.head_local, arm.matrix_world @ b.tail_local)
        for b in arm.data.bones
    }
    bone_names = list(bone_segs.keys())

    # Identify connected components: largest component = wasp body + wings;
    # smaller dorsal crest/ring components stay cleanly rigid on Root.
    main_comp = set(comps[0])

    cleaned = [None] * len(cos)
    for i, p in enumerate(cos):
        if i not in main_comp:
            cleaned[i] = {"Root": 1.0}
            continue

        ax = abs(p.x)
        dw = {}
        for bn, (ha, hb) in bone_segs.items():
            d, _ = point_to_segment_dist(p, ha, hb)
            if bn == "Root":
                val = gaussian_falloff(d, 0.25)
                val *= 1.0 - smoothstep(0.24, 0.38, ax)
            elif bn == "Head":
                val = gaussian_falloff(d, 0.23)
                val *= 1.0 - smoothstep(-0.18, 0.04, p.y)
                val *= 1.0 - smoothstep(0.18, 0.30, ax)
            elif bn == "Abdomen":
                val = gaussian_falloff(d, 0.26)
                val *= smoothstep(-0.02, 0.20, p.y)
                val *= 1.0 - smoothstep(0.18, 0.32, ax)
            elif bn == "Wing_L_Shoulder":
                val = gaussian_falloff(d, 0.22)
                val *= smoothstep(0.14, 0.26, p.x)
                val *= 1.0 - smoothstep(0.46, 0.62, p.x)
                val *= smoothstep(0.76, 0.94, p.z)
            elif bn == "Wing_L_Mid":
                val = gaussian_falloff(d, 0.24)
                val *= smoothstep(0.36, 0.48, p.x)
                val *= 1.0 - smoothstep(0.68, 0.84, p.x)
                val *= smoothstep(0.86, 1.02, p.z)
            elif bn == "Wing_L_Tip":
                val = gaussian_falloff(d, 0.26)
                val *= smoothstep(0.56, 0.70, p.x)
                val *= smoothstep(0.98, 1.14, p.z)
            elif bn == "Wing_R_Shoulder":
                val = gaussian_falloff(d, 0.22)
                val *= smoothstep(0.14, 0.26, -p.x)
                val *= 1.0 - smoothstep(0.46, 0.62, -p.x)
                val *= smoothstep(0.76, 0.94, p.z)
            elif bn == "Wing_R_Mid":
                val = gaussian_falloff(d, 0.24)
                val *= smoothstep(0.36, 0.48, -p.x)
                val *= 1.0 - smoothstep(0.68, 0.84, -p.x)
                val *= smoothstep(0.86, 1.02, p.z)
            elif bn == "Wing_R_Tip":
                val = gaussian_falloff(d, 0.26)
                val *= smoothstep(0.56, 0.70, -p.x)
                val *= smoothstep(0.98, 1.14, p.z)
            else:
                val = 0.0
            if val > 1e-4:
                dw[bn] = val
        # Smooth central thorax core anchor on Root
        thorax_mask = (1.0 - smoothstep(0.16, 0.30, ax)) * (1.0 - smoothstep(0.16, 0.34, abs(p.y)))
        if thorax_mask > 0.0:
            dw["Root"] = dw.get("Root", 0.0) + 0.35 * thorax_mask
        cleaned[i] = normalize_dict(dw, max_groups=4, min_w=1e-4, fallback="Root")

    # 14+6 passes of graph-Laplacian smoothing eliminates thorax & wing-seam discontinuities
    smoothed = smooth_weights_laplacian(cleaned, adj, passes=14, alpha=0.58, fallback="Root", inv_len_blend=0.45)
    smoothed = smooth_weights_laplacian(smoothed, adj, passes=6, alpha=0.48, fallback="Root", inv_len_blend=0.65)
    for i in range(len(cos)):
        if i not in main_comp:
            smoothed[i] = {"Root": 1.0}
    write_weights(mesh_obj, smoothed, bone_names, fallback="Root")


def build_vespa_mecanica(rig, meta_map):
    clips = []

    def idle(u):
        f0 = flap_wave(u, 6.0, 0.00)
        f1 = flap_wave(u, 6.0, 0.36)
        f2 = flap_wave(u, 6.0, 0.72)
        fe0 = feather_wave(u, 6.0, 0.00)
        fe1 = feather_wave(u, 6.0, 0.36)
        fe2 = feather_wave(u, 6.0, 0.72)
        dz = 0.14 + 0.08 * wave_sin(u, 2.0)
        dx = 0.05 * wave_sin(u, 1.0)
        dy = 0.03 * wave_cos(u, 2.0)
        p = {
            "Root": (4.0 * wave_sin(u, 2.0, -0.15), 4.5 * wave_sin(u, 1.0), 5.5 * wave_sin(u, 1.0, 0.25), dx, dy, dz),
            "Head": (4.0 * wave_sin(u, 2.0, 0.15), -3.0 * wave_sin(u, 1.0, 0.3), 10.0 * wave_sin(u, 1.0, 0.2)),
            "Abdomen": (7.5 * wave_sin(u, 2.0, -0.25), 0.0, 5.0 * wave_sin(u, 1.0, 0.35)),
        }
        p.update(_wings_sym_3seg(
            5.5 * fe0, 24.0 * f0, -5.5 * f0,
            4.5 * fe1, 13.0 * f1, -3.5 * f1,
            5.5 * fe2, 15.0 * f2, -4.0 * f2,
        ))
        return p

    def walk(u):
        # Nimble tilted forward hover-flight
        f0 = flap_wave(u, 3.0, 0.00)
        f1 = flap_wave(u, 3.0, 0.38)
        f2 = flap_wave(u, 3.0, 0.76)
        fe0 = feather_wave(u, 3.0, 0.00)
        fe1 = feather_wave(u, 3.0, 0.38)
        fe2 = feather_wave(u, 3.0, 0.76)
        p = {
            "Root": (13.0 + 3.5 * wave_sin(u, 2.0), 5.0 * wave_sin(u, 1.0), 3.5 * wave_cos(u, 1.0),
                     0.03 * wave_sin(u, 1.0), 0.0, 0.14 + 0.07 * wave_sin(u, 2.0)),
            "Head": (-8.0 + 3.0 * wave_sin(u, 2.0), 0.0, 0.0),
            "Abdomen": (11.0 + 5.0 * wave_sin(u, 2.0, -0.2), 0.0, 0.0),
        }
        p.update(_wings_sym_3seg(
            6.5 * fe0, 28.0 * f0, -6.5 * f0,
            5.5 * fe1, 14.0 * f1, -3.5 * f1,
            6.5 * fe2, 16.0 * f2, -4.0 * f2,
        ))
        return p

    def attack(u):
        # Crisp stinger-thrust dart: coil back raising abdomen -> snappy forward stinger thrust -> return
        wind = seg_pulse(u, 0.0, 0.34, 0.52)
        dart = seg_pulse(u, 0.36, 0.54, 0.88)
        f0 = flap_wave(u, 3.0, 0.00)
        f1 = flap_wave(u, 3.0, 0.38)
        f2 = flap_wave(u, 3.0, 0.76)
        fe0 = feather_wave(u, 3.0, 0.00)
        fe1 = feather_wave(u, 3.0, 0.38)
        fe2 = feather_wave(u, 3.0, 0.76)
        p = {
            "Root": (-14.0 * wind + 20.0 * dart, 0.0, 0.0, 0.0, 0.18 * wind - 0.34 * dart, 0.16 * wind - 0.06 * dart),
            "Head": (-8.0 * wind + 12.0 * dart, 0.0, 0.0),
            "Abdomen": (-20.0 * wind + 32.0 * dart, 0.0, 0.0),
        }
        p.update(_wings_sym_3seg(
            5.5 * fe0, 22.0 * f0 - 14.0 * wind, -5.0 * f0,
            4.5 * fe1, 12.0 * f1 - 6.0 * wind,  -3.5 * f1,
            5.5 * fe2, 15.0 * f2 - 8.0 * wind,  -4.0 * f2,
        ))
        return p

    def skill(u):
        # Stinger Barrage: elevate hovering, fire 3 crisp rhythmic abdominal stinger bursts
        rise = seg_hold(u, 0.0, 0.28, 0.78, 1.0)
        p1 = seg_pulse(u, 0.28, 0.36, 0.46)
        p2 = seg_pulse(u, 0.44, 0.52, 0.62)
        p3 = seg_pulse(u, 0.60, 0.68, 0.80)
        burst = p1 + p2 + p3
        f0 = flap_wave(u, 4.0, 0.00)
        f1 = flap_wave(u, 4.0, 0.38)
        f2 = flap_wave(u, 4.0, 0.76)
        fe0 = feather_wave(u, 4.0, 0.00)
        fe1 = feather_wave(u, 4.0, 0.38)
        fe2 = feather_wave(u, 4.0, 0.76)
        p = {
            "Root": (-14.0 * rise + 18.0 * burst, 4.5 * wave_sin(u, 3.0) * rise, 0.0,
                     0.0, 0.16 * burst, 0.34 * rise),
            "Head": (-9.0 * rise + 11.0 * burst, 0.0, 0.0),
            "Abdomen": (-14.0 * rise + 28.0 * burst, 0.0, 0.0),
        }
        p.update(_wings_sym_3seg(
            6.5 * fe0, 26.0 * f0 - 11.0 * burst, -5.5 * f0,
            5.5 * fe1, 14.0 * f1 - 6.0 * burst,  -3.5 * f1,
            6.5 * fe2, 16.0 * f2 - 8.0 * burst,  -4.0 * f2,
        ))
        return p

    def hit(u):
        env = seg_pulse(u, 0.0, 0.24, 1.0)
        sh0 = math.sin(TAU * u * 3.0) * (1.0 - smooth01(u))
        sh1 = math.sin(TAU * u * 3.0 - 0.38) * (1.0 - smooth01(u)) * env
        sh2 = math.sin(TAU * u * 3.0 - 0.76) * (1.0 - smooth01(u)) * env
        p = {
            "Root": (-18.0 * env, 13.0 * sh0 * env, -11.0 * env, 0.04 * sh0 * env, 0.12 * env, 0.08 - 0.05 * env),
            "Head": (-12.0 * env, 9.0 * sh0 * env, 12.0 * sh0 * env),
            "Abdomen": (18.0 * env, -9.0 * sh0 * env, -10.0 * sh0 * env),
        }
        p.update(_wings_sym_3seg(
            -4.5 * env, -20.0 * env + 18.0 * sh0 * env, 0.0,
            -4.0 * env, -13.0 * env + 15.0 * sh1,       0.0,
            -4.0 * env, -15.0 * env + 17.0 * sh2,       0.0,
        ))
        return p

    def death(u):
        sp_env = (1.0 - seg_to(u, 0.35, 0.72)) * seg_to(u, 0.0, 0.10)
        sp0 = math.sin(TAU * u * 5.0) * sp_env
        sp1 = math.sin(TAU * u * 5.0 - 0.40) * sp_env
        sp2 = math.sin(TAU * u * 5.0 - 0.80) * sp_env
        d0 = bounce_settle(clamp01((u - 0.14) / 0.86), 0.72, 1.0, 0.07)
        d1 = bounce_settle(clamp01((u - 0.20) / 0.80), 0.72, 1.0, 0.08)
        d2 = bounce_settle(clamp01((u - 0.26) / 0.74), 0.74, 1.0, 0.08)
        p = {
            "Root": (46.0 * d0 + 10.0 * sp0, 48.0 * d0, 22.0 * d0,
                     0.0, 0.08 * d0, -0.34 * d0),
            "Head": (18.0 * d0, 10.0 * d0, -14.0 * d0),
            "Abdomen": (28.0 * d0 + 8.0 * sp0, 12.0 * d0, 14.0 * d0),
        }
        p.update(_wings_sym_3seg(
            12.0 * d0, 32.0 * d0 + 14.0 * sp0, 14.0 * d0,
             8.0 * d1, 18.0 * d1 + 12.0 * sp1,  8.0 * d1,
             7.0 * d2, 20.0 * d2 + 13.0 * sp2,  9.0 * d2,
        ))
        return p

    fns = {"idle": idle, "walk": walk, "attack": attack, "skill": skill, "hit": hit, "death": death}
    for cn in ["idle", "walk", "attack", "skill", "hit", "death"]:
        mc = meta_map[cn]
        clips.append(bake_action(rig, mc["takeName"], mc["firstFrame"], mc["lastFrame"], fns[cn], lock_end_zero=(cn != "death")))
    return clips


# ---------------------------------------------------------------------------
# Driver & full re-import verification
# ---------------------------------------------------------------------------
FLYERS = [
    ("monster_dragaozinho_cristal", clean_weights_dragaozinho, build_dragaozinho_cristal),
    ("monster_garca_mecanica",      clean_weights_garca,       build_garca_mecanica),
    ("monster_vespa_mecanica",      clean_weights_vespa,       build_vespa_mecanica),
]


def main():
    summary = []
    for name, weight_fn, anim_fn in FLYERS:
        fbx_path = os.path.join(KD_DIR, f"{name}.fbx")
        meta_path = fbx_path + ".meta"
        meta_clips = parse_meta_clips(meta_path)
        meta_map = {c["name"]: c for c in meta_clips}
        expected_takes = [c["takeName"] for c in meta_clips]

        print(f"\n{'=' * 78}\nFIXING {name}\n{'=' * 78}")
        bpy.ops.wm.read_factory_settings(use_empty=True)
        bpy.ops.import_scene.fbx(filepath=fbx_path)
        bpy.context.scene.render.fps = FPS
        bpy.context.scene.frame_start = 1

        arms = [o for o in bpy.data.objects if o.type == "ARMATURE"]
        meshes = [o for o in bpy.data.objects if o.type == "MESH"]
        assert len(arms) == 1, f"{name}: expected 1 armature, got {len(arms)}"
        assert len(meshes) >= 1, f"{name}: expected >=1 mesh"
        arm = arms[0]

        pre_verts = sum(len(m.data.vertices) for m in meshes)
        pre_bones = len(arm.data.bones)
        pre_bone_names = [b.name for b in arm.data.bones]
        has_packed = any(getattr(img, "packed_file", None) is not None for img in bpy.data.images)
        pre_packed_count = sum(1 for img in bpy.data.images if getattr(img, "packed_file", None) is not None)

        # Measure BEFORE metrics
        pre_stretch = measure_all_clips_stretch(arm, meshes)
        pre_max_s = max(v[0] for v in pre_stretch.values())
        pre_disc = sum(measure_weight_stats(m)[2] for m in meshes)
        print(f"[BEFORE] verts={pre_verts} bones={pre_bones} packed={pre_packed_count} disc(>0.6)={pre_disc} max_stretch={pre_max_s:.2f}x")
        for an, (ms, _) in pre_stretch.items():
            print(f"  before {an:42s}: {ms:.2f}x")

        # Clean & smooth vertex weights
        for m in meshes:
            weight_fn(arm, m)

        # Clear old actions & NLA tracks
        for act in list(bpy.data.actions):
            bpy.data.actions.remove(act, do_unlink=True)
        if arm.animation_data:
            for tr in list(arm.animation_data.nla_tracks):
                arm.animation_data.nla_tracks.remove(tr)
            arm.animation_data.action = None

        # Author & bake new actions matching exact .fbx.meta frame counts & takeNames
        rig = RigCache(arm)
        clips = anim_fn(rig, meta_map)
        max_end = max(int(round(a.frame_range[1])) for a in clips)
        bpy.context.scene.frame_end = max_end

        arm.animation_data.action = None
        for act in clips:
            tr = arm.animation_data.nla_tracks.new()
            tr.name = act.name
            st = tr.strips.new(act.name, int(round(act.frame_range[0])), act)
            st.name = act.name
            st.action_frame_start = act.frame_range[0]
            st.action_frame_end = act.frame_range[1]
            tr.mute = False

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
            path_mode="COPY" if has_packed else "AUTO",
            embed_textures=bool(has_packed),
        )
        bpy.ops.export_scene.fbx(**export_kw)
        bin_takes = read_fbx_take_names(fbx_path)
        print(f"[EXPORTED] {name}.fbx ({os.path.getsize(fbx_path)//1024} KB) has_packed={has_packed} bin_takes={bin_takes}")

        # ------------------------------------------------------------------
        # Mandatory fresh RE-IMPORT verification
        # ------------------------------------------------------------------
        bpy.ops.wm.read_factory_settings(use_empty=True)
        bpy.ops.import_scene.fbx(filepath=fbx_path)
        r_arms = [o for o in bpy.data.objects if o.type == "ARMATURE"]
        r_meshes = [o for o in bpy.data.objects if o.type == "MESH"]
        assert len(r_arms) == 1, f"{name}: re-import expected 1 armature"
        r_arm = r_arms[0]
        post_verts = sum(len(m.data.vertices) for m in r_meshes)
        post_bones = len(r_arm.data.bones)
        post_bone_names = [b.name for b in r_arm.data.bones]
        assert post_verts == pre_verts, f"{name}: vertex count changed {pre_verts} -> {post_verts}"
        assert post_bones == pre_bones, f"{name}: bone count changed {pre_bones} -> {post_bones}"
        assert set(post_bone_names) == set(pre_bone_names), f"{name}: bone names changed!"

        post_unw = 0
        post_over4 = 0
        post_disc = 0
        post_max_l1 = 0.0
        for m in r_meshes:
            u, o4, dc, ml1 = measure_weight_stats(m)
            post_unw += u
            post_over4 += o4
            post_disc += dc
            post_max_l1 = max(post_max_l1, ml1)
        assert post_unw == 0, f"{name}: unweighted verts={post_unw}"
        assert post_over4 == 0, f"{name}: over-4 bone groups verts={post_over4}"

        # Check take names match .fbx.meta exactly
        re_short_takes = {a.name.split("|")[-1].strip(): a for a in bpy.data.actions}
        for c in meta_clips:
            tn = c["takeName"]
            assert tn in re_short_takes, f"{name}: missing takeName '{tn}' in re-imported actions {list(re_short_takes.keys())}"
            act = re_short_takes[tn]
            exp_len = c["lastFrame"] - c["firstFrame"]
            got_len = int(round(act.frame_range[1] - act.frame_range[0]))
            assert got_len == exp_len, f"{name}/{tn}: frame len mismatch got={got_len} exp={exp_len}"
            assert tn in bin_takes, f"{name}: missing takeName '{tn}' in FBX binary AnimStacks {bin_takes}"

        post_stretch = measure_all_clips_stretch(r_arm, r_meshes)
        post_max_s = max(v[0] for v in post_stretch.values())
        print(f"[AFTER]  verts={post_verts} bones={post_bones} unw={post_unw} over4={post_over4} disc(>0.6)={post_disc} maxL1={post_max_l1:.2f} max_stretch={post_max_s:.2f}x")
        per_clip = {}
        for an, (ms, info) in post_stretch.items():
            short = an.split("|")[-1].strip()
            per_clip[short] = ms
            detail = ""
            if info:
                fr, frame, mn, a, b, rl, dl = info
                detail = f" @ {int(fr*100)}% e=({a},{b}) {rl:.4f}->{dl:.4f}"
            print(f"  after  {an:42s}: {ms:.2f}x{detail}")

        summary.append({
            "name": name,
            "verts": post_verts,
            "bones": post_bones,
            "pre_max": pre_max_s,
            "post_max": post_max_s,
            "pre_disc": pre_disc,
            "post_disc": post_disc,
            "max_l1": post_max_l1,
            "unw": post_unw,
            "over4": post_over4,
            "per_clip": per_clip,
            "takes": list(re_short_takes.keys()),
        })

    print("\n" + "=" * 78)
    print("SUMMARY TABLE")
    print("=" * 78)
    all_pass = True
    for s in summary:
        status = "PASS" if s["post_max"] <= 2.0 else "FAIL"
        if s["post_max"] > 2.0:
            all_pass = False
        print(f"{s['name']:30s} | verts={s['verts']:5d} bones={s['bones']:2d} | stretch {s['pre_max']:5.2f}x -> {s['post_max']:4.2f}x | disc {s['pre_disc']:4d}->{s['post_disc']:3d} | unw={s['unw']} over4={s['over4']} | {status}")
        print(f"  clips: " + ", ".join(f"{k}={v:.2f}x" for k, v in sorted(s["per_clip"].items())))

    assert all_pass, "One or more flyers exceeded 2.0x max_stretch!"
    print("\nALL 3 PHASE 1 FLYERS PASSED ALL ASSERTIONS (max_stretch <= 2.0x).")


if __name__ == "__main__":
    main()
