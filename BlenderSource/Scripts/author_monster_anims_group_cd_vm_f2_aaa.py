#!/usr/bin/env python3
"""
AAA Monster Animation Overhaul — Group C/D (Vael-Mora Bosses/Soldiers + Fase 2 Monsters)
Run ONLY via:
  env -u PYTHONPATH -u PYTHONHOME /usr/bin/blender --background --python BlenderSource/Scripts/author_monster_anims_group_cd_vm_f2_aaa.py -- [--target all|vm|f2|<name>] [--verify-only]

Guarantees:
- Preserves 100% of sculpted meshes, UVs, vertex weights, LODs (_LOD0/_LOD1/_LOD2), materials, and bone names.
- NEVER modifies .fbx.meta files (GUIDs untouched).
- Preserves ALL shape keys (Basis, Squash, Stretch, Inflate) on ALL 3 LODs of boss_rei_glob.fbx.
- Preserves exact clip names, takeNames, and frame ranges matching .fbx.meta & VaelMoraBossModel.cs.
- Cleans Fase 2 action names to exact short names ("idle", "walk", "attack", "skill", "skill2", "hit", "death")
  with zero double Armature|Armature| prefixes and ZERO Root.z float on the 5 grounded Fase 2 monsters.
- Saves full verification audit JSON to /tmp/anim_audit_cd.json.
"""

import os
import sys
import re
import json
import math
import shutil
import bpy
from mathutils import Vector, Quaternion, Matrix

REPO_ROOT = "/home/antigravity/maykecorrea/PlanetExplorer"
BACKUP_DIR = "/tmp/cd_orig_backups"
AUDIT_OUT = "/tmp/anim_audit_cd.json"

VM_DIR = os.path.join(REPO_ROOT, "Game/Assets/Resources/Models/VaelMora/Bosses")
F2_DIR = os.path.join(REPO_ROOT, "Game/Assets/Resources/Models/Fase2")

VM_FILES = [
    "boss_serpente_cosmica",
    "soldado_lanceiro",
    "soldado_mago",
    "boss_rei_glob",
    "boss_arvore_ancestral",
]

F2_FILES = [
    "monster_f2_colosso_dourado",
    "monster_f2_general_carapaca",
    "monster_f2_guerreiro_arvore",
    "monster_f2_mago_arvore",
    "monster_f2_robo_sentinela",
    "monster_f2_soldado_serpente",
]

TWO_PI = 2.0 * math.pi


# ---------------------------------------------------------------------------
# Helpers: math, backups, meta parsing, character-space bone rotation
# ---------------------------------------------------------------------------

def smoothstep(t):
    t = max(0.0, min(1.0, t))
    return t * t * (3.0 - 2.0 * t)


def clamp01(t):
    return max(0.0, min(1.0, t))


def bell(u, peak=0.5, width=0.5):
    """Smooth bump centered at peak with support [peak-width, peak+width], 0 at boundaries."""
    x = (u - peak) / max(1e-5, width)
    if abs(x) >= 1.0:
        return 0.0
    return 0.5 * (1.0 + math.cos(math.pi * x))


def zero_env(u, edge=0.14):
    """Smooth envelope that is 0 at u=0 and u=1, 1 in the interior."""
    if u <= 0.0 or u >= 1.0:
        return 0.0
    if u < edge:
        return smoothstep(u / edge)
    if u > 1.0 - edge:
        return smoothstep((1.0 - u) / edge)
    return 1.0


def ensure_backup(full_path):
    os.makedirs(BACKUP_DIR, exist_ok=True)
    bpath = os.path.join(BACKUP_DIR, os.path.basename(full_path))
    if not os.path.exists(bpath):
        shutil.copy2(full_path, bpath)
    return bpath


def parse_meta_clips(fbx_path):
    meta_path = fbx_path + ".meta"
    if not os.path.exists(meta_path):
        return []
    txt = open(meta_path, "r", encoding="utf-8").read()
    pattern = (
        r"-\s*serializedVersion:\s*\d+\s*\n"
        r"\s*name:\s*(.+?)\n"
        r"\s*takeName:\s*(.+?)\n.*?"
        r"firstFrame:\s*([\d.-]+)\n"
        r"\s*lastFrame:\s*([\d.-]+).*?"
        r"loopTime:\s*(\d+)"
    )
    clips = []
    for name, take, f0, f1, lt in re.findall(pattern, txt, re.S):
        clips.append({
            "name": name.strip(),
            "take": take.strip(),
            "f0": int(round(float(f0))),
            "f1": int(round(float(f1))),
            "loop": int(lt),
        })
    return clips


def verify_raw_fbx_takes(fbx_path, expected_takes):
    if not expected_takes:
        return []
    with open(fbx_path, "rb") as f:
        blob = f.read()
    return [t for t in expected_takes if t.encode("utf-8") not in blob]


def q_arm_to_basis(pb, axis_xyz, deg):
    """Build pose-bone basis quaternion delta for a rotation around armature space axis (X=pitch, Y=roll, Z=yaw).
    In Blender Z-up, -Y forward:
      +X rotates (0,0,+1)->(0,-1,0) [bow/nod forward] and (0,0,-1)->(0,+1,0) [leg/arm swing back].
      +Y rotates (0,0,-1)->(-1,0,0) [rightward / right arm out]; -Y lifts left arm out (+X).
      +Z rotates (0,-1,0)->(+1,0,0) [yaw left].
    """
    if abs(deg) < 1e-6:
        return Quaternion((1.0, 0.0, 0.0, 0.0))
    q_arm = Quaternion(Vector(axis_xyz).normalized(), math.radians(deg))
    R = pb.bone.matrix_local.to_3x3()
    m = R.inverted() @ q_arm.to_matrix() @ R
    return m.to_quaternion().normalized()


def compose_char_rot(pb, rots):
    """rots is iterable of ((ax, ay, az), deg). Returns combined basis quaternion delta."""
    q_arm = Quaternion((1.0, 0.0, 0.0, 0.0))
    for axis, deg in rots:
        if abs(deg) > 1e-6:
            q_arm = Quaternion(Vector(axis).normalized(), math.radians(deg)) @ q_arm
    R = pb.bone.matrix_local.to_3x3()
    m = R.inverted() @ q_arm.to_matrix() @ R
    return m.to_quaternion().normalized()


def vec_arm_to_basis(pb, v_arm):
    """Convert armature-space offset vector to pose-bone local location offset."""
    if v_arm.length < 1e-8:
        return Vector((0.0, 0.0, 0.0))
    R = pb.bone.matrix_local.to_3x3()
    return R.inverted() @ v_arm


def set_pb_pose(pb, q_basis, loc=None):
    pb.rotation_mode = 'QUATERNION'
    pb.rotation_quaternion = q_basis.normalized()
    if loc is not None:
        pb.location = loc


def key_all_bones(arm, frame):
    for pb in arm.pose.bones:
        pb.rotation_mode = 'QUATERNION'
        pb.keyframe_insert(data_path="rotation_quaternion", frame=frame, group=pb.name)
        pb.keyframe_insert(data_path="location", frame=frame, group=pb.name)


def ensure_linear_fcurves(act):
    """Leave dense baked frames clean with LINEAR interp so no Bezier overshoot can break seams or floor contact."""
    for fc in act.fcurves:
        for kp in fc.keyframe_points:
            kp.interpolation = 'LINEAR'


def enforce_quat_continuity(act, bone_names):
    """Ensure quaternion sign continuity across frames (no 360-deg flips)."""
    by_bone = {}
    for fc in act.fcurves:
        if fc.data_path.endswith('rotation_quaternion'):
            m = re.search(r'pose\.bones\["([^"]+)"\]', fc.data_path)
            if m and m.group(1) in bone_names:
                by_bone.setdefault(m.group(1), {})[fc.array_index] = fc
    for bname, comps in by_bone.items():
        if len(comps) != 4:
            continue
        n = len(comps[0].keyframe_points)
        if n < 2:
            continue
        prev = Quaternion((
            comps[0].keyframe_points[0].co[1],
            comps[1].keyframe_points[0].co[1],
            comps[2].keyframe_points[0].co[1],
            comps[3].keyframe_points[0].co[1],
        ))
        for i in range(1, n):
            cur = Quaternion((
                comps[0].keyframe_points[i].co[1],
                comps[1].keyframe_points[i].co[1],
                comps[2].keyframe_points[i].co[1],
                comps[3].keyframe_points[i].co[1],
            ))
            if prev.dot(cur) < 0.0:
                cur = -cur
                for idx in range(4):
                    comps[idx].keyframe_points[i].co[1] = cur[idx]
            prev = cur


def sample_action_frames(arm, act, f0, f1):
    """Sample all pose bones' basis quaternions and locations on integer frames [f0..f1]."""
    arm.animation_data.action = act
    data = {}
    for f in range(f0, f1 + 1):
        bpy.context.scene.frame_set(f)
        fd = {}
        for pb in arm.pose.bones:
            q = pb.rotation_quaternion.copy() if pb.rotation_mode == 'QUATERNION' else pb.matrix_basis.to_quaternion()
            fd[pb.name] = (q.normalized(), pb.location.copy())
        data[f] = fd
    return data


def write_action_from_samples(arm, act, f0, f1, samples):
    """Replace all fcurves in act with exact dense integer keys from samples[f][bone]=(q,loc) or (q,loc,scale)."""
    for fc in list(act.fcurves):
        act.fcurves.remove(fc)
    arm.animation_data.action = act
    # Ensure quat continuity before keying
    prev_q = {}
    for f in range(f0, f1 + 1):
        fd = samples[f]
        for pb in arm.pose.bones:
            entry = fd[pb.name]
            q, loc = entry[0], entry[1]
            sc = entry[2] if len(entry) > 2 else Vector((1.0, 1.0, 1.0))
            q = q.normalized()
            if pb.name in prev_q and prev_q[pb.name].dot(q) < 0.0:
                q = -q
            prev_q[pb.name] = q.copy()
            pb.rotation_mode = 'QUATERNION'
            pb.rotation_quaternion = q
            pb.location = loc
            pb.scale = sc
            pb.keyframe_insert(data_path="rotation_quaternion", frame=f, group=pb.name)
            pb.keyframe_insert(data_path="location", frame=f, group=pb.name)
            pb.keyframe_insert(data_path="scale", frame=f, group=pb.name)
    ensure_linear_fcurves(act)


def arm_scale_to_bone_local(pb, wx, wy, wz):
    """Map desired world/armature X,Y,Z scale multipliers onto bone-local axes."""
    R = pb.bone.matrix_local.to_3x3()
    ws = Vector((wx, wy, wz))
    out = [1.0, 1.0, 1.0]
    for i in range(3):
        a = Vector((abs(R[0][i]), abs(R[1][i]), abs(R[2][i]))).normalized()
        out[i] = (ws.x ** (a.x ** 2)) * (ws.y ** (a.y ** 2)) * (ws.z ** (a.z ** 2))
    return Vector(out)


def eval_world_bbox_fast(meshes):
    """Exact evaluated world-space bbox across all vertices of meshes."""
    import numpy as np
    dg = bpy.context.evaluated_depsgraph_get()
    mins = np.array([1e9, 1e9, 1e9], dtype=np.float64)
    maxs = np.array([-1e9, -1e9, -1e9], dtype=np.float64)
    for m in meshes:
        ev = m.evaluated_get(dg)
        me = ev.to_mesh()
        n = len(me.vertices)
        if n > 0:
            buf = np.empty(n * 3, dtype=np.float64)
            me.vertices.foreach_get("co", buf)
            mw = np.array(ev.matrix_world, dtype=np.float64)
            wpts = buf.reshape((n, 3)) @ mw[:3, :3].T + mw[:3, 3]
            mins = np.minimum(mins, wpts.min(axis=0))
            maxs = np.maximum(maxs, wpts.max(axis=0))
        ev.to_mesh_clear()
    return mins, maxs


def ground_samples_per_frame(arm, act, f0, f1, samples, root_bone_name, meshes, target_minz=0.0):
    """Shift root_bone world Z at every frame so evaluated deformed mesh minZ rests cleanly on target_minz."""
    write_action_from_samples(arm, act, f0, f1, samples)
    pb_root = arm.pose.bones[root_bone_name]
    R_inv = arm.matrix_world.to_3x3().inverted()
    cur = samples
    for _pass in range(2):
        nxt = {}
        changed = False
        for f in range(f0, f1 + 1):
            bpy.context.scene.frame_set(f)
            mins, _ = eval_world_bbox_fast(meshes)
            dz = target_minz - float(mins[2])
            if abs(dz) > 0.001:
                changed = True
                v_arm = R_inv @ Vector((0.0, 0.0, dz))
                entry = cur[f][root_bone_name]
                q, loc = entry[0], entry[1]
                sc = entry[2].copy() if len(entry) > 2 else Vector((1.0, 1.0, 1.0))
                fd = {}
                for k, v in cur[f].items():
                    vsc = v[2].copy() if len(v) > 2 else Vector((1.0, 1.0, 1.0))
                    fd[k] = (v[0].copy(), v[1].copy(), vsc)
                fd[root_bone_name] = (q.copy(), loc + vec_arm_to_basis(pb_root, v_arm), sc)
                nxt[f] = fd
            else:
                nxt[f] = cur[f]
        write_action_from_samples(arm, act, f0, f1, nxt)
        cur = nxt
        if not changed:
            break



def make_fresh_action(arm, name):
    old = bpy.data.actions.get(name)
    if old:
        bpy.data.actions.remove(old, do_unlink=True)
    act = bpy.data.actions.new(name=name)
    act.use_fake_user = True
    if not arm.animation_data:
        arm.animation_data_create()
    arm.animation_data.action = act
    return act


def normalize_vm_actions(arm, expected_clips):
    """Remove empty Key* dummy actions, strip armature prefixes, restore exact clip names matching .fbx.meta."""
    to_remove = []
    kept = []
    for act in list(bpy.data.actions):
        if act.name.startswith("Key"):
            to_remove.append(act)
            continue
        clean = act.name.split("|")[-1].strip()
        if clean.endswith(".001"):
            clean = clean[:-4]
        if expected_clips and clean not in expected_clips:
            matches = [ec for ec in expected_clips if ec.startswith(clean) and len(clean) >= 6]
            if len(matches) == 1:
                clean = matches[0]
        kept.append((act, clean))
    for act in to_remove:
        bpy.data.actions.remove(act, do_unlink=True)
    for i, (act, _) in enumerate(kept):
        act.name = f"__tmp_act_{i}"
    for act, clean in kept:
        act.name = clean
        act.use_fake_user = True
    if arm.animation_data and bpy.data.actions.get("Idle"):
        arm.animation_data.action = bpy.data.actions["Idle"]


def export_fbx(out_path, arm, frame_set=1, use_nla=False):
    # Ensure armature is clean & at frame 1 before export
    bpy.context.scene.render.fps = 30
    bpy.context.scene.frame_set(frame_set)
    if use_nla:
        if not arm.animation_data:
            arm.animation_data_create()
        arm.animation_data.action = None
        # Clear any stale NLA tracks
        for tr in list(arm.animation_data.nla_tracks):
            arm.animation_data.nla_tracks.remove(tr)
        for act in sorted(bpy.data.actions, key=lambda a: a.name):
            if act.name.startswith("Key"):
                continue
            tr = arm.animation_data.nla_tracks.new()
            tr.name = act.name
            tr.mute = False
            f0 = int(round(act.frame_range[0]))
            strip = tr.strips.new(act.name, f0, act)
            strip.name = act.name
            strip.frame_start = act.frame_range[0]
            strip.frame_end = act.frame_range[1]
            strip.use_animated_influence = False
            strip.use_animated_time = False
    # Remove any orphaned non-action data only cautiously — DO NOT touch shape keys!
    bpy.ops.export_scene.fbx(
        filepath=out_path,
        use_selection=False,
        global_scale=1.0,
        apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_NONE",
        axis_forward="-Z",
        axis_up="Y",
        object_types={"ARMATURE", "MESH"},
        use_mesh_modifiers=False,
        mesh_smooth_type="FACE",
        use_tspace=True,
        add_leaf_bones=False,
        primary_bone_axis="Y",
        secondary_bone_axis="X",
        bake_anim=True,
        bake_anim_use_all_bones=True,
        bake_anim_use_nla_strips=use_nla,
        bake_anim_use_all_actions=(not use_nla),
        bake_anim_force_startend_keying=True,
        bake_anim_step=1.0,
        bake_anim_simplify_factor=0.0,
    )


def apply_delta_dict(arm, base_frame_dict, delta_rots, delta_locs=None, scales=None):
    """Apply armature-space rotation deltas on top of base pose dict (preserving exact base at delta=0)."""
    out = {}
    for pb in arm.pose.bones:
        entry = base_frame_dict[pb.name]
        bq, bl = entry[0], entry[1]
        bs = entry[2] if len(entry) > 2 else Vector((1.0, 1.0, 1.0))
        rots = delta_rots.get(pb.name)
        if rots:
            dq = compose_char_rot(pb, rots)
            nq = (bq @ dq).normalized()
        else:
            nq = bq.copy()
        loc = bl.copy()
        if delta_locs and pb.name in delta_locs:
            loc = loc + vec_arm_to_basis(pb, Vector(delta_locs[pb.name]))
        if scales is not None:
            sc = Vector(scales[pb.name]) if pb.name in scales else bs.copy()
            out[pb.name] = (nq, loc, sc)
        else:
            out[pb.name] = (nq, loc)
    return out


# ---------------------------------------------------------------------------
# 1. boss_serpente_cosmica.fbx
# ---------------------------------------------------------------------------

def author_boss_serpente_cosmica():
    fbx_path = os.path.join(VM_DIR, "boss_serpente_cosmica.fbx")
    src = ensure_backup(fbx_path)
    meta_clips = parse_meta_clips(fbx_path)
    expected_clips = [c["name"] for c in meta_clips]
    expected_takes = [c["take"] for c in meta_clips]

    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=src)
    bpy.context.scene.render.fps = 30
    arm = next(o for o in bpy.data.objects if o.type == 'ARMATURE')
    normalize_vm_actions(arm, expected_clips)

    # Fix Idle (90f, [1..91]): exact 0.00 deg cyclic triple-head weave, breathing body, sweeping tail, grounded base!
    idle_act = bpy.data.actions["Idle"]
    f0, f1 = int(round(idle_act.frame_range[0])), int(round(idle_act.frame_range[1]))
    idle_orig = sample_action_frames(arm, idle_act, f0, f1)
    base_pose = idle_orig[f0]
    span = float(f1 - f0)
    idle_new = {}
    for f in range(f0, f1 + 1):
        u = (f - f0) / span
        w1 = math.sin(TWO_PI * u)
        w2 = math.sin(TWO_PI * 2.0 * u)
        c1 = 0.5 * (1.0 - math.cos(TWO_PI * u))
        # Phase-shifted harmonics that ALL vanish at u=0 and u=1 (using sin(2pi*u + phi) - sin(phi))
        def ps(phi, mult=1.0):
            return math.sin(TWO_PI * mult * u + phi) - math.sin(phi)

        d = {
            # Base coil & root strictly grounded
            "tail1":   [((0, 0, 1), 6.5 * w1), ((1, 0, 0), 3.0 * c1)],
            "tail2":   [((0, 0, 1), 11.0 * ps(-0.7)), ((1, 0, 0), 4.5 * ps(-0.4))],
            "body0":   [((1, 0, 0), -2.4 * c1), ((0, 1, 0), 2.2 * w1)],
            "body1":   [((1, 0, 0), 3.2 * c1), ((0, 0, 1), 3.0 * ps(-0.3))],
            "body2":   [((1, 0, 0), -3.8 * c1), ((0, 0, 1), -3.5 * ps(-0.5)), ((0, 1, 0), 2.6 * w1)],
            # Right neck (neck0) — weaving outward & bobbing
            "neck0_0": [((0, 0, 1), 5.5 * ps(0.0)), ((1, 0, 0), 4.2 * ps(0.5))],
            "neck0_1": [((0, 0, 1), 6.5 * ps(-0.6)), ((1, 0, 0), 5.0 * ps(-0.1))],
            "neck0_2": [((0, 0, 1), 7.0 * ps(-1.2)), ((1, 0, 0), -4.5 * ps(-0.7))],
            "head0":   [((0, 0, 1), -5.5 * ps(-1.0)), ((1, 0, 0), 5.2 * ps(0.2)), ((0, 1, 0), 4.0 * w1)],
            "jaw0":    [((1, 0, 0), 9.5 * (0.5 * (1.0 - math.cos(TWO_PI * u))) * (0.65 + 0.35 * math.sin(TWO_PI * 2.0 * u)))],
            # Center neck (neck1) — majestic slow figure-8 sway
            "neck1_0": [((0, 0, 1), 4.8 * ps(1.1)), ((1, 0, 0), -3.8 * ps(0.2))],
            "neck1_1": [((0, 0, 1), -5.5 * ps(0.5)), ((1, 0, 0), 4.8 * ps(-0.4))],
            "neck1_2": [((0, 0, 1), 6.2 * ps(-0.2)), ((1, 0, 0), -4.2 * ps(-0.9))],
            "head1":   [((0, 0, 1), -4.8 * ps(0.0)), ((1, 0, 0), 5.6 * ps(0.6)), ((0, 1, 0), 3.6 * w2)],
            "jaw1":    [((1, 0, 0), 11.0 * (0.5 * (1.0 - math.cos(TWO_PI * 2.0 * u))))],
            # Left neck (neck2) — counter-phase weave
            "neck2_0": [((0, 0, 1), -5.8 * ps(0.4)), ((1, 0, 0), 4.0 * ps(-0.6))],
            "neck2_1": [((0, 0, 1), 6.8 * ps(-0.3)), ((1, 0, 0), -4.6 * ps(-1.1))],
            "neck2_2": [((0, 0, 1), -6.5 * ps(-0.9)), ((1, 0, 0), 4.8 * ps(0.3))],
            "head2":   [((0, 0, 1), 5.8 * ps(-0.7)), ((1, 0, 0), -5.0 * ps(-0.2)), ((0, 1, 0), -4.2 * w1)],
            "jaw2":    [((1, 0, 0), 10.0 * (0.5 * (1.0 - math.cos(TWO_PI * u))) * (0.6 + 0.4 * w2))],
        }
        idle_new[f] = apply_delta_dict(arm, base_pose, d)
    # Exact closure
    idle_new[f1] = {k: (v[0].copy(), v[1].copy()) for k, v in idle_new[f0].items()}
    write_action_from_samples(arm, idle_act, f0, f1, idle_new)

    # Fix return-to-rest end snaps while preserving peak impact frames verbatim!
    blend_specs = {
        "Bote": 10,
        "Cerco": 10,
        "Gotejo": 10,
        "Hit": 8,
        "Martelo": 10,
        "Sopro": 10,
    }
    for cname, blend_f in blend_specs.items():
        act = bpy.data.actions[cname]
        cf0, cf1 = int(round(act.frame_range[0])), int(round(act.frame_range[1]))
        orig = sample_action_frames(arm, act, cf0, cf1)
        start_blend = cf1 - blend_f
        target = orig[cf0]
        fixed = {}
        for f in range(cf0, cf1 + 1):
            if f <= start_blend:
                fixed[f] = orig[f]
            else:
                t = smoothstep((f - start_blend) / float(blend_f))
                fd = {}
                for bname in orig[f]:
                    qa, la = orig[f][bname]
                    qb, lb = target[bname]
                    if qa.dot(qb) < 0.0:
                        qb = -qb
                    fd[bname] = (qa.slerp(qb, t).normalized(), la.lerp(lb, t))
                fixed[f] = fd
        fixed[cf1] = {k: (v[0].copy(), v[1].copy()) for k, v in orig[cf0].items()}
        write_action_from_samples(arm, act, cf0, cf1, fixed)

    export_fbx(fbx_path, arm, frame_set=1)
    missing = verify_raw_fbx_takes(fbx_path, expected_takes)
    print(f"[DONE] boss_serpente_cosmica.fbx missing_raw_takes={missing}", flush=True)


# ---------------------------------------------------------------------------
# 2. soldado_lanceiro.fbx & soldado_mago.fbx
# ---------------------------------------------------------------------------

def author_soldado(name):
    fbx_path = os.path.join(VM_DIR, f"{name}.fbx")
    src = ensure_backup(fbx_path)
    meta_clips = parse_meta_clips(fbx_path)
    expected_clips = [c["name"] for c in meta_clips]
    expected_takes = [c["take"] for c in meta_clips]
    is_mage = (name == "soldado_mago")

    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=src)
    bpy.context.scene.render.fps = 30
    arm = next(o for o in bpy.data.objects if o.type == 'ARMATURE')
    normalize_vm_actions(arm, expected_clips)

    # --- Idle (60f, [1..61]) ---
    idle_act = bpy.data.actions["Idle"]
    f0, f1 = int(round(idle_act.frame_range[0])), int(round(idle_act.frame_range[1]))
    idle_orig = sample_action_frames(arm, idle_act, f0, f1)
    bp = idle_orig[f0]
    span = float(f1 - f0)
    idle_new = {}
    for f in range(f0, f1 + 1):
        u = (f - f0) / span
        br = math.sin(TWO_PI * u)
        br_lag = math.sin(TWO_PI * u - 0.6) - math.sin(-0.6)
        scan = math.sin(TWO_PI * u)
        c1 = 0.5 * (1.0 - math.cos(TWO_PI * u))
        if not is_mage:
            d = {
                "hips":       [((0, 0, 1), 3.6 * br), ((0, 1, 0), 2.8 * br)],
                "spine":      [((1, 0, 0), -4.2 * c1), ((0, 0, 1), -4.0 * br)],
                "neck":       [((1, 0, 0), 3.8 * c1), ((0, 0, 1), 4.5 * scan)],
                "head":       [((0, 0, 1), 7.5 * scan), ((1, 0, 0), -4.0 * br_lag), ((0, 1, 0), 3.2 * br)],
                "antler.L":   [((0, 1, 0), -4.0 * br_lag), ((1, 0, 0), 3.2 * c1)],
                "antler.R":   [((0, 1, 0), 4.0 * br_lag), ((1, 0, 0), 3.2 * c1)],
                "upperarm.L": [((0, 1, 0), -5.0 * c1), ((1, 0, 0), 4.5 * br)],
                "forearm.L":  [((1, 0, 0), -6.5 * br_lag)],
                "hand.L":     [((1, 0, 0), 5.0 * br)],
                "upperarm.R": [((0, 1, 0), 5.2 * c1), ((1, 0, 0), -5.0 * br)],
                "forearm.R":  [((1, 0, 0), -7.5 * c1), ((0, 0, 1), 4.0 * br_lag)],
                "hand.R":     [((1, 0, 0), 5.5 * br_lag)],
                # Subtle weight-shift breathing with balanced knee counter-flex (soles planted!)
                "thigh.L":    [((1, 0, 0), -3.2 * c1)],
                "shin.L":     [((1, 0, 0), 3.2 * c1)],
                "thigh.R":    [((1, 0, 0), -3.2 * c1)],
                "shin.R":     [((1, 0, 0), 3.2 * c1)],
            }
            dlocs = {"hips": (0.0, 0.0, -0.008 * c1)}
        else:
            d = {
                "hips":       [((0, 0, 1), 3.4 * br), ((0, 1, 0), 2.5 * br)],
                "spine":      [((1, 0, 0), -3.6 * c1), ((0, 0, 1), -3.4 * br)],
                "chest":      [((1, 0, 0), -4.2 * c1), ((0, 0, 1), -4.2 * br_lag)],
                "neck":       [((1, 0, 0), 3.4 * c1), ((0, 0, 1), 3.8 * scan)],
                "head":       [((0, 0, 1), 8.2 * scan), ((1, 0, 0), -3.8 * br_lag), ((0, 1, 0), 3.5 * br)],
                "upperarm.R": [((0, 1, 0), 4.6 * c1), ((1, 0, 0), -4.8 * br)],
                "forearm.R":  [((1, 0, 0), -6.5 * c1), ((0, 0, 1), 3.5 * br)],
                "hand.R":     [((1, 0, 0), 4.5 * br_lag)],
                "staff":      [((1, 0, 0), 4.2 * br_lag), ((0, 1, 0), -3.8 * br)],
                "upperarm.L": [((0, 1, 0), -6.5 * c1), ((1, 0, 0), 5.5 * br_lag)],
                "forearm.L":  [((1, 0, 0), -9.0 * c1), ((0, 0, 1), -5.0 * br)],
                "hand.L":     [((1, 0, 0), 7.5 * br), ((0, 1, 0), -5.0 * c1)],
                "thigh.L":    [((1, 0, 0), -3.0 * c1)],
                "shin.L":     [((1, 0, 0), 3.0 * c1)],
                "thigh.R":    [((1, 0, 0), -3.0 * c1)],
                "shin.R":     [((1, 0, 0), 3.0 * c1)],
            }
            dlocs = {"hips": (0.0, 0.0, -0.007 * c1)}
        idle_new[f] = apply_delta_dict(arm, bp, d, dlocs)
    idle_new[f1] = {k: (v[0].copy(), v[1].copy()) for k, v in idle_new[f0].items()}
    write_action_from_samples(arm, idle_act, f0, f1, idle_new)

    # --- Attack enrichment (keep exact ImpactSeconds=16f timing, enrich secondary bones!) ---
    atk_act = bpy.data.actions["Attack"]
    af0, af1 = int(round(atk_act.frame_range[0])), int(round(atk_act.frame_range[1]))
    atk_orig = sample_action_frames(arm, atk_act, af0, af1)
    aspan = float(af1 - af0)
    atk_new = {}
    for f in range(af0, af1 + 1):
        u = (f - af0) / aspan
        prep = bell(u, peak=0.22, width=0.22)
        strike = bell(u, peak=16.0 / aspan, width=0.20)
        env = zero_env(u, 0.12)
        if not is_mage:
            d = {
                "hips":       [((0, 0, 1), (-12.0 * prep + 16.0 * strike) * env)],
                "spine":      [((1, 0, 0), (-10.0 * prep + 14.0 * strike) * env), ((0, 0, 1), (-10.0 * prep + 14.0 * strike) * env)],
                "neck":       [((1, 0, 0), (-8.0 * prep + 10.0 * strike) * env)],
                "head":       [((1, 0, 0), (-6.0 * prep + 12.0 * strike) * env), ((0, 0, 1), (8.0 * prep - 10.0 * strike) * env)],
                "antler.L":   [((1, 0, 0), (-10.0 * prep + 14.0 * strike) * env)],
                "antler.R":   [((1, 0, 0), (-10.0 * prep + 14.0 * strike) * env)],
                "upperarm.L": [((0, 1, 0), -10.0 * prep * env), ((1, 0, 0), (14.0 * prep - 18.0 * strike) * env)],
                "forearm.L":  [((1, 0, 0), (-16.0 * prep - 10.0 * strike) * env)],
                "hand.L":     [((1, 0, 0), (10.0 * prep - 12.0 * strike) * env)],
                "upperarm.R": [((0, 1, 0), 8.0 * prep * env)],
                "forearm.R":  [((1, 0, 0), (-12.0 * prep + 14.0 * strike) * env)],
                "hand.R":     [((1, 0, 0), (-10.0 * prep + 16.0 * strike) * env)],
            }
        else:
            d = {
                "hips":       [((0, 0, 1), (-10.0 * prep + 12.0 * strike) * env)],
                "spine":      [((1, 0, 0), (-12.0 * prep + 16.0 * strike) * env)],
                "chest":      [((1, 0, 0), (-10.0 * prep + 14.0 * strike) * env), ((0, 0, 1), (-14.0 * prep + 18.0 * strike) * env)],
                "neck":       [((1, 0, 0), (-8.0 * prep + 10.0 * strike) * env)],
                "head":       [((1, 0, 0), (-10.0 * prep + 14.0 * strike) * env)],
                "upperarm.R": [((0, 1, 0), 14.0 * prep * env), ((1, 0, 0), (-16.0 * prep + 20.0 * strike) * env)],
                "forearm.R":  [((1, 0, 0), (-14.0 * prep + 12.0 * strike) * env)],
                "hand.R":     [((1, 0, 0), (-10.0 * prep + 16.0 * strike) * env)],
                "staff":      [((1, 0, 0), (-18.0 * prep + 28.0 * strike) * env)],
                "upperarm.L": [((0, 1, 0), -18.0 * prep * env), ((1, 0, 0), (-22.0 * prep + 12.0 * strike) * env)],
                "forearm.L":  [((1, 0, 0), (-18.0 * prep + 10.0 * strike) * env)],
                "hand.L":     [((1, 0, 0), (-12.0 * prep + 18.0 * strike) * env)],
            }
        atk_new[f] = apply_delta_dict(arm, atk_orig[f], d)
    atk_new[af1] = {k: (v[0].copy(), v[1].copy()) for k, v in atk_orig[af0].items()}
    write_action_from_samples(arm, atk_act, af0, af1, atk_new)

    # --- Hit enrichment (16f, crisp multi-bone stagger, exact 0.00 deg return) ---
    hit_act = bpy.data.actions["Hit"]
    hf0, hf1 = int(round(hit_act.frame_range[0])), int(round(hit_act.frame_range[1]))
    hit_orig = sample_action_frames(arm, hit_act, hf0, hf1)
    hspan = float(hf1 - hf0)
    hit_new = {}
    for f in range(hf0, hf1 + 1):
        u = (f - hf0) / hspan
        k = bell(u, peak=0.30, width=0.30) + 0.55 * bell(u, peak=0.68, width=0.32)
        env = zero_env(u, 0.14)
        w = k * env
        d = {
            "hips":       [((1, 0, 0), -6.5 * w), ((0, 1, 0), 5.0 * w)],
            "spine":      [((1, 0, 0), -12.0 * w), ((0, 0, 1), -6.0 * w)],
            "neck":       [((1, 0, 0), -10.0 * w)],
            "head":       [((1, 0, 0), -18.0 * w), ((0, 1, 0), -9.0 * w)],
            "upperarm.L": [((0, 1, 0), -16.0 * w), ((1, 0, 0), -14.0 * w)],
            "forearm.L":  [((1, 0, 0), -18.0 * w)],
            "hand.L":     [((1, 0, 0), 12.0 * w)],
            "upperarm.R": [((0, 1, 0), 16.0 * w), ((1, 0, 0), -12.0 * w)],
            "forearm.R":  [((1, 0, 0), -16.0 * w)],
            "hand.R":     [((1, 0, 0), 10.0 * w)],
        }
        if not is_mage:
            d["antler.L"] = [((1, 0, 0), -10.0 * w)]
            d["antler.R"] = [((1, 0, 0), -10.0 * w)]
        else:
            d["chest"] = [((1, 0, 0), -10.0 * w)]
            d["staff"] = [((1, 0, 0), 14.0 * w)]
        hit_new[f] = apply_delta_dict(arm, hit_orig[f], d)
    hit_new[hf1] = {k: (v[0].copy(), v[1].copy()) for k, v in hit_orig[hf0].items()}
    write_action_from_samples(arm, hit_act, hf0, hf1, hit_new)

    # --- Walk enrichment (30f, secondary arms/hands/head/spine, exact 0.00 deg seam) ---
    walk_act = bpy.data.actions["Walk"]
    wf0, wf1 = int(round(walk_act.frame_range[0])), int(round(walk_act.frame_range[1]))
    walk_orig = sample_action_frames(arm, walk_act, wf0, wf1)
    wspan = float(wf1 - wf0)
    walk_new = {}
    for f in range(wf0, wf1 + 1):
        u = (f - wf0) / wspan
        s = math.sin(TWO_PI * u)
        c = math.sin(TWO_PI * 2.0 * u)
        d = {
            "hips":       [((0, 0, 1), 6.0 * s), ((0, 1, 0), 3.8 * s)],
            "spine":      [((0, 0, 1), -6.5 * s), ((1, 0, 0), 3.2 * c)],
            "neck":       [((0, 0, 1), 3.5 * s), ((1, 0, 0), -3.0 * c)],
            "head":       [((0, 0, 1), 4.8 * s), ((1, 0, 0), 4.0 * c)],
            "forearm.L":  [((1, 0, 0), -10.0 * max(0.0, s) - 4.0 * s)],
            "hand.L":     [((1, 0, 0), 8.0 * s)],
            "forearm.R":  [((1, 0, 0), -10.0 * max(0.0, -s) + 4.0 * s)],
            "hand.R":     [((1, 0, 0), -8.0 * s)],
            "foot.L":     [((1, 0, 0), 9.0 * s)],
            "foot.R":     [((1, 0, 0), -9.0 * s)],
        }
        if not is_mage:
            d["antler.L"] = [((0, 1, 0), -4.5 * s), ((1, 0, 0), 3.5 * c)]
            d["antler.R"] = [((0, 1, 0), 4.5 * s), ((1, 0, 0), 3.5 * c)]
        else:
            d["chest"] = [((0, 0, 1), -5.0 * s), ((1, 0, 0), 3.0 * c)]
            d["upperarm.R"] = [((1, 0, 0), 5.0 * s)]
            d["staff"] = [((1, 0, 0), 9.5 * s), ((0, 1, 0), 4.5 * c)]
        walk_new[f] = apply_delta_dict(arm, walk_orig[f], d)
    walk_new[wf1] = {k: (v[0].copy(), v[1].copy()) for k, v in walk_orig[wf0].items()}
    write_action_from_samples(arm, walk_act, wf0, wf1, walk_new)

    # --- Death (45f, [1..46]): grounded flat collapse resting squarely on floor (minZ=0.00m, H<=1.25m) ---
    death_act = bpy.data.actions["Death"]
    df0, df1 = int(round(death_act.frame_range[0])), int(round(death_act.frame_range[1]))
    d_orig = sample_action_frames(arm, death_act, df0, df1)
    dbp = d_orig[df0]
    dspan = float(df1 - df0)
    death_new = {}
    end_sc = arm_scale_to_bone_local(
        arm.pose.bones["root"],
        1.06,
        0.74 if is_mage else 0.50,
        1.03 if is_mage else 1.04,
    )
    for f in range(df0, df1 + 1):
        u = (f - df0) / dspan
        k1 = smoothstep(u / 0.28)
        k2 = smoothstep((u - 0.18) / 0.48)
        k3 = smoothstep((u - 0.62) / 0.30)
        bounce = bell(u, peak=0.72, width=0.14)
        sq = max(0.0, k2 - 0.08 * bounce)
        sc_r = Vector((
            1.0 + (end_sc.x - 1.0) * sq,
            1.0 + (end_sc.y - 1.0) * sq,
            1.0 + (end_sc.z - 1.0) * sq,
        ))
        if not is_mage:
            d = {
                "root":       [((1, 0, 0), 86.0 * k2 - 6.0 * bounce), ((0, 1, 0), 8.0 * k2)],
                "hips":       [((1, 0, 0), -12.0 * k1 + 6.0 * k2), ((0, 0, 1), 10.0 * k2)],
                "spine":      [((1, 0, 0), -10.0 * k1 + 18.0 * k2 - 4.0 * bounce)],
                "neck":       [((1, 0, 0), -8.0 * k1 + 14.0 * k2)],
                "head":       [((1, 0, 0), -14.0 * k1 + 16.0 * k3 + 5.0 * bounce), ((0, 0, 1), -26.0 * k2), ((0, 1, 0), 16.0 * k2)],
                "antler.L":   [((1, 0, 0), 8.0 * k2), ((0, 1, 0), -6.0 * k3)],
                "antler.R":   [((1, 0, 0), 10.0 * k2), ((0, 1, 0), 6.0 * k3)],
                "upperarm.L": [((0, 1, 0), -42.0 * k1 - 22.0 * k2 + 8.0 * bounce), ((1, 0, 0), -22.0 * k1 + 12.0 * k2)],
                "forearm.L":  [((1, 0, 0), -22.0 * k1 + 12.0 * k3)],
                "hand.L":     [((1, 0, 0), 14.0 * k2)],
                "upperarm.R": [((0, 1, 0), 42.0 * k1 + 22.0 * k2 - 8.0 * bounce), ((1, 0, 0), -20.0 * k1 + 10.0 * k2)],
                "forearm.R":  [((1, 0, 0), -20.0 * k1 + 10.0 * k3)],
                "hand.R":     [((1, 0, 0), 14.0 * k2)],
                "thigh.L":    [((1, 0, 0), -40.0 * k1 + 46.0 * k2)],
                "shin.L":     [((1, 0, 0), 72.0 * k1 - 64.0 * k2)],
                "foot.L":     [((1, 0, 0), -16.0 * k1 + 22.0 * k2)],
                "thigh.R":    [((1, 0, 0), -36.0 * k1 + 42.0 * k2)],
                "shin.R":     [((1, 0, 0), 66.0 * k1 - 58.0 * k2)],
                "foot.R":     [((1, 0, 0), -16.0 * k1 + 22.0 * k2)],
            }
        else:
            d = {
                "root":       [((1, 0, 0), 86.0 * k2 - 6.0 * bounce), ((0, 1, 0), -6.0 * k2)],
                "hips":       [((1, 0, 0), -10.0 * k1 + 8.0 * k2), ((0, 0, 1), -8.0 * k2)],
                "spine":      [((1, 0, 0), -8.0 * k1 + 12.0 * k2 - 4.0 * bounce)],
                "chest":      [((1, 0, 0), -6.0 * k1 + 8.0 * k2), ((0, 0, 1), 6.0 * k2)],
                "neck":       [((1, 0, 0), -6.0 * k1 + 8.0 * k2)],
                "head":       [((1, 0, 0), -14.0 * k1 + 18.0 * k3 + 5.0 * bounce), ((0, 0, 1), 24.0 * k2)],
                "upperarm.R": [((0, 1, 0), 16.0 * k1 - 4.0 * k2 + 6.0 * bounce), ((1, 0, 0), -16.0 * k1 + 16.0 * k2)],
                "forearm.R":  [((1, 0, 0), -18.0 * k1 + 18.0 * k3)],
                "hand.R":     [((1, 0, 0), 10.0 * k2)],
                "staff":      [((1, 0, 0), -8.0 * k1 + 8.0 * k2)],
                "upperarm.L": [((0, 1, 0), -34.0 * k1 - 8.0 * k2 + 8.0 * bounce), ((1, 0, 0), -26.0 * k1 + 16.0 * k2)],
                "forearm.L":  [((1, 0, 0), -22.0 * k1 + 18.0 * k3)],
                "hand.L":     [((1, 0, 0), 12.0 * k2)],
                "thigh.L":    [((1, 0, 0), -38.0 * k1 + 42.0 * k2)],
                "shin.L":     [((1, 0, 0), 70.0 * k1 - 64.0 * k2)],
                "foot.L":     [((1, 0, 0), -18.0 * k1 + 26.0 * k2)],
                "thigh.R":    [((1, 0, 0), -32.0 * k1 + 36.0 * k2)],
                "shin.R":     [((1, 0, 0), 62.0 * k1 - 56.0 * k2)],
                "foot.R":     [((1, 0, 0), -16.0 * k1 + 22.0 * k2)],
            }
        death_new[f] = apply_delta_dict(arm, dbp, d, scales={"root": sc_r})
    lod0 = [o for o in bpy.data.objects if o.type == 'MESH' and "LOD0" in o.name] or [o for o in bpy.data.objects if o.type == 'MESH']
    ground_samples_per_frame(arm, death_act, df0, df1, death_new, "root", lod0, target_minz=0.0)

    export_fbx(fbx_path, arm, frame_set=1)
    missing = verify_raw_fbx_takes(fbx_path, expected_takes)
    print(f"[DONE] {name}.fbx missing_raw_takes={missing}", flush=True)


# ---------------------------------------------------------------------------
# 3. boss_rei_glob.fbx (preserve ALL shape keys Basis/Squash/Stretch/Inflate!)
# ---------------------------------------------------------------------------

def author_boss_rei_glob():
    fbx_path = os.path.join(VM_DIR, "boss_rei_glob.fbx")
    src = ensure_backup(fbx_path)
    meta_clips = parse_meta_clips(fbx_path)
    expected_clips = [c["name"] for c in meta_clips]
    expected_takes = [c["take"] for c in meta_clips]

    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=src)
    bpy.context.scene.render.fps = 30
    arm = next(o for o in bpy.data.objects if o.type == 'ARMATURE')
    normalize_vm_actions(arm, expected_clips)

    # Confirm shape keys exist on all 3 LODs before editing
    for m in [o for o in bpy.data.objects if o.type == 'MESH']:
        sks = [k.name for k in m.data.shape_keys.key_blocks] if m.data.shape_keys else []
        print(f"  [Glob pre-check] {m.name} shape_keys={sks}", flush=True)

    # --- Idle (60f): upgrade 6 -> 13+ bones, lr=0.00 deg ---
    idle_act = bpy.data.actions["Idle"]
    f0, f1 = int(round(idle_act.frame_range[0])), int(round(idle_act.frame_range[1]))
    bp = sample_action_frames(arm, idle_act, f0, f1)[f0]
    span = float(f1 - f0)
    idle_new = {}
    for f in range(f0, f1 + 1):
        u = (f - f0) / span
        br = math.sin(TWO_PI * u)
        br2 = math.sin(TWO_PI * 2.0 * u)
        c1 = 0.5 * (1.0 - math.cos(TWO_PI * u))
        lag = math.sin(TWO_PI * u - 0.7) - math.sin(-0.7)
        d = {
            "body":       [((1, 0, 0), -5.0 * c1), ((0, 1, 0), 4.0 * br)],
            "chest":      [((1, 0, 0), -6.5 * br), ((0, 0, 1), 5.5 * br)],
            "head":       [((1, 0, 0), 7.0 * lag), ((0, 0, 1), -8.5 * br), ((0, 1, 0), 5.5 * br2)],
            "jaw":        [((1, 0, 0), 14.0 * c1)],
            "crystal.L":  [((0, 1, 0), -7.5 * lag), ((1, 0, 0), 5.5 * br2)],
            "crystal.R":  [((0, 1, 0), 7.5 * lag), ((1, 0, 0), -5.5 * br2)],
            "upperarm.L": [((0, 1, 0), -9.0 * c1), ((1, 0, 0), 8.5 * br)],
            "forearm.L":  [((1, 0, 0), -11.0 * lag), ((0, 1, 0), -5.0 * br)],
            "hand.L":     [((1, 0, 0), 12.0 * br2)],
            "upperarm.R": [((0, 1, 0), 9.0 * c1), ((1, 0, 0), -8.5 * br)],
            "forearm.R":  [((1, 0, 0), -11.0 * lag), ((0, 1, 0), 5.0 * br)],
            "hand.R":     [((1, 0, 0), -12.0 * br2)],
            "core":       [((1, 0, 0), 8.0 * c1), ((0, 0, 1), 6.0 * br2)],
        }
        dlocs = {"core": (0.0, -0.06 * c1, 0.0), "body": (0.0, 0.0, 0.04 * c1)}
        idle_new[f] = apply_delta_dict(arm, bp, d, dlocs)
    idle_new[f1] = {k: (v[0].copy(), v[1].copy()) for k, v in idle_new[f0].items()}
    write_action_from_samples(arm, idle_act, f0, f1, idle_new)

    # --- Swim (40f): upgrade 5 -> 13+ bones, lr=0.00 deg ---
    swim_act = bpy.data.actions["Swim"]
    sf0, sf1 = int(round(swim_act.frame_range[0])), int(round(swim_act.frame_range[1]))
    sbp = sample_action_frames(arm, swim_act, sf0, sf1)[sf0]
    sspan = float(sf1 - sf0)
    swim_new = {}
    for f in range(sf0, sf1 + 1):
        u = (f - sf0) / sspan
        s = math.sin(TWO_PI * u)
        c1 = 0.5 * (1.0 - math.cos(TWO_PI * u))
        lag = math.sin(TWO_PI * u - 0.8) - math.sin(-0.8)
        d = {
            "body":       [((1, 0, 0), 10.0 * s), ((0, 0, 1), 7.5 * lag)],
            "chest":      [((1, 0, 0), 12.0 * lag), ((0, 0, 1), -8.5 * s)],
            "head":       [((1, 0, 0), -10.0 * lag), ((0, 1, 0), 6.5 * s)],
            "jaw":        [((1, 0, 0), 18.0 * c1)],
            "crystal.L":  [((1, 0, 0), -12.0 * lag), ((0, 1, 0), -8.0 * s)],
            "crystal.R":  [((1, 0, 0), -12.0 * lag), ((0, 1, 0), 8.0 * s)],
            "upperarm.L": [((1, 0, 0), 28.0 * s), ((0, 1, 0), -18.0 * c1)],
            "forearm.L":  [((1, 0, 0), -22.0 * lag), ((0, 1, 0), -10.0 * s)],
            "hand.L":     [((1, 0, 0), 20.0 * s)],
            "upperarm.R": [((1, 0, 0), 28.0 * s), ((0, 1, 0), 18.0 * c1)],
            "forearm.R":  [((1, 0, 0), -22.0 * lag), ((0, 1, 0), 10.0 * s)],
            "hand.R":     [((1, 0, 0), 20.0 * s)],
            "core":       [((1, 0, 0), 9.0 * s)],
        }
        dlocs = {"body": (0.0, 0.0, 0.14 * c1)}
        swim_new[f] = apply_delta_dict(arm, sbp, d, dlocs)
    swim_new[sf1] = {k: (v[0].copy(), v[1].copy()) for k, v in swim_new[sf0].items()}
    write_action_from_samples(arm, swim_act, sf0, sf1, swim_new)

    # --- Vortice (90f): CRITICAL mb=2 -> full 13-bone swirling cyclone! ---
    vort_act = bpy.data.actions["Vortice"]
    vf0, vf1 = int(round(vort_act.frame_range[0])), int(round(vort_act.frame_range[1]))
    vbp = sample_action_frames(arm, vort_act, vf0, vf1)[vf0]
    vspan = float(vf1 - vf0)
    vort_new = {}
    for f in range(vf0, vf1 + 1):
        u = (f - vf0) / vspan
        env = zero_env(u, 0.18)
        spin_phase = TWO_PI * 2.5 * u
        sw = math.sin(spin_phase)
        cw = math.cos(spin_phase)
        d = {
            "body":       [((0, 0, 1), 28.0 * sw * env), ((1, 0, 0), 14.0 * env + 8.0 * cw * env), ((0, 1, 0), 12.0 * cw * env)],
            "chest":      [((0, 0, 1), 36.0 * sw * env), ((1, 0, 0), -18.0 * env + 10.0 * cw * env), ((0, 1, 0), -14.0 * cw * env)],
            "head":       [((0, 0, 1), -24.0 * sw * env), ((1, 0, 0), -18.0 * env), ((0, 1, 0), 12.0 * sw * env)],
            "jaw":        [((1, 0, 0), 34.0 * env)],
            "crystal.L":  [((0, 1, 0), -22.0 * env - 12.0 * sw * env), ((1, 0, 0), 14.0 * cw * env)],
            "crystal.R":  [((0, 1, 0), 22.0 * env + 12.0 * sw * env), ((1, 0, 0), -14.0 * cw * env)],
            "upperarm.L": [((0, 1, 0), -62.0 * env), ((1, 0, 0), 34.0 * sw * env), ((0, 0, 1), 28.0 * cw * env)],
            "forearm.L":  [((1, 0, 0), -28.0 * env + 18.0 * cw * env), ((0, 1, 0), -18.0 * sw * env)],
            "hand.L":     [((1, 0, 0), 24.0 * sw * env)],
            "upperarm.R": [((0, 1, 0), 62.0 * env), ((1, 0, 0), -34.0 * sw * env), ((0, 0, 1), 28.0 * cw * env)],
            "forearm.R":  [((1, 0, 0), -28.0 * env - 18.0 * cw * env), ((0, 1, 0), 18.0 * sw * env)],
            "hand.R":     [((1, 0, 0), -24.0 * sw * env)],
            "core":       [((0, 0, 1), 26.0 * sw * env), ((1, 0, 0), 12.0 * cw * env)],
        }
        dlocs = {"body": (0.14 * sw * env, 0.14 * cw * env, 0.22 * env)}
        vort_new[f] = apply_delta_dict(arm, vbp, d, dlocs)
    vort_new[vf1] = {k: (v[0].copy(), v[1].copy()) for k, v in vort_new[vf0].items()}
    write_action_from_samples(arm, vort_act, vf0, vf1, vort_new)

    # --- CerneAberto (60f): CRITICAL mb=1 -> dramatic 13-bone splayed-core vulnerable shudder! ---
    core_act = bpy.data.actions["CerneAberto"]
    cf0, cf1 = int(round(core_act.frame_range[0])), int(round(core_act.frame_range[1]))
    cbp = sample_action_frames(arm, core_act, cf0, cf1)[cf0]
    cspan = float(cf1 - cf0)
    core_new = {}
    for f in range(cf0, cf1 + 1):
        u = (f - cf0) / cspan
        pulse = 0.5 * (1.0 - math.cos(TWO_PI * 2.0 * u))
        shud = math.sin(TWO_PI * 8.0 * u)
        sw = math.sin(TWO_PI * u)
        d = {
            "body":       [((1, 0, 0), -14.0 * (0.5 + 0.5 * pulse) + 4.5 * shud), ((0, 1, 0), 4.0 * sw)],
            "chest":      [((1, 0, 0), -22.0 - 6.0 * pulse + 4.0 * shud), ((0, 0, 1), 5.0 * sw)],
            "head":       [((1, 0, 0), -24.0 + 7.0 * shud), ((0, 1, 0), 7.5 * sw)],
            "jaw":        [((1, 0, 0), 32.0 + 9.0 * pulse + 5.0 * shud)],
            "crystal.L":  [((0, 1, 0), -18.0 - 8.0 * shud), ((1, 0, 0), 10.0 * pulse)],
            "crystal.R":  [((0, 1, 0), 18.0 + 8.0 * shud), ((1, 0, 0), 10.0 * pulse)],
            "upperarm.L": [((0, 1, 0), -58.0 - 10.0 * pulse + 5.0 * shud), ((1, 0, 0), 18.0 + 6.0 * sw)],
            "forearm.L":  [((1, 0, 0), -22.0 + 8.0 * shud), ((0, 1, 0), -14.0 * pulse)],
            "hand.L":     [((1, 0, 0), 16.0 * shud + 10.0 * pulse)],
            "upperarm.R": [((0, 1, 0), 58.0 + 10.0 * pulse - 5.0 * shud), ((1, 0, 0), 18.0 - 6.0 * sw)],
            "forearm.R":  [((1, 0, 0), -22.0 - 8.0 * shud), ((0, 1, 0), 14.0 * pulse)],
            "hand.R":     [((1, 0, 0), -16.0 * shud + 10.0 * pulse)],
            "core":       [((1, 0, 0), 16.0 + 12.0 * pulse + 8.0 * shud), ((0, 0, 1), 10.0 * shud)],
        }
        # NOTE: Blend edges smoothly so CerneAberto is ALSO a seamless 0.00 deg loop (WrapMode.Loop)!
        edge = zero_env(u, 0.12)
        d_loop = {k: [(ax, deg * edge) for ax, deg in v] for k, v in d.items()}
        dlocs = {"core": (0.0, -0.28 * edge * (0.7 + 0.3 * pulse), 0.04 * shud * edge)}
        core_new[f] = apply_delta_dict(arm, cbp, d_loop, dlocs)
    core_new[cf1] = {k: (v[0].copy(), v[1].copy()) for k, v in core_new[cf0].items()}
    write_action_from_samples(arm, core_act, cf0, cf1, core_new)

    # --- Hit (20f): upgrade 3 -> 13-bone crisp jelly wobble, lr=0.00 deg ---
    hit_act = bpy.data.actions["Hit"]
    hf0, hf1 = int(round(hit_act.frame_range[0])), int(round(hit_act.frame_range[1]))
    hbp = sample_action_frames(arm, hit_act, hf0, hf1)[hf0]
    hspan = float(hf1 - hf0)
    hit_new = {}
    for f in range(hf0, hf1 + 1):
        u = (f - hf0) / hspan
        env = zero_env(u, 0.12)
        # Crisp jelly damped oscillation
        wob = math.exp(-3.0 * u) * math.sin(TWO_PI * 2.5 * u) * env
        snap = bell(u, peak=0.22, width=0.22)
        d = {
            "body":       [((1, 0, 0), -18.0 * snap + 10.0 * wob), ((0, 1, 0), 8.0 * wob)],
            "chest":      [((1, 0, 0), -22.0 * snap + 14.0 * wob), ((0, 0, 1), -10.0 * wob)],
            "head":       [((1, 0, 0), -26.0 * snap + 16.0 * wob), ((0, 1, 0), -12.0 * snap)],
            "jaw":        [((1, 0, 0), 28.0 * snap + 12.0 * wob)],
            "crystal.L":  [((0, 1, 0), -18.0 * snap - 12.0 * wob)],
            "crystal.R":  [((0, 1, 0), 18.0 * snap + 12.0 * wob)],
            "upperarm.L": [((0, 1, 0), -28.0 * snap + 14.0 * wob), ((1, 0, 0), -20.0 * snap)],
            "forearm.L":  [((1, 0, 0), -24.0 * snap + 12.0 * wob)],
            "hand.L":     [((1, 0, 0), 18.0 * wob)],
            "upperarm.R": [((0, 1, 0), 28.0 * snap - 14.0 * wob), ((1, 0, 0), -20.0 * snap)],
            "forearm.R":  [((1, 0, 0), -24.0 * snap - 12.0 * wob)],
            "hand.R":     [((1, 0, 0), -18.0 * wob)],
            "core":       [((1, 0, 0), 16.0 * wob)],
        }
        dlocs = {"body": (0.0, 0.14 * snap, -0.08 * wob)}
        hit_new[f] = apply_delta_dict(arm, hbp, d, dlocs)
    hit_new[hf1] = {k: (v[0].copy(), v[1].copy()) for k, v in hit_orig_pose(hbp).items()}
    write_action_from_samples(arm, hit_act, hf0, hf1, hit_new)

    # --- Death (90f): melt/collapse downward onto floor (H<=4.0m, minZ=0.00m, keep 4 shape keys!) ---
    death_act = bpy.data.actions["Death"]
    df0, df1 = int(round(death_act.frame_range[0])), int(round(death_act.frame_range[1]))
    dbp = sample_action_frames(arm, death_act, df0, df1)[df0]
    dspan = float(df1 - df0)
    end_body_sc = arm_scale_to_bone_local(arm.pose.bones["body"], 1.24, 1.24, 0.42)
    death_new = {}
    for f in range(df0, df1 + 1):
        u = (f - df0) / dspan
        k1 = smoothstep(u / 0.24)
        k2 = smoothstep((u - 0.18) / 0.56)
        k3 = smoothstep((u - 0.65) / 0.28)
        bounce = bell(u, peak=0.72, width=0.16)
        wob = math.exp(-3.5 * max(0.0, u - 0.55)) * math.sin(TWO_PI * 3.0 * max(0.0, u - 0.55)) * k2
        sq = k2 - 0.08 * bounce + 0.04 * wob
        sc_body = Vector((
            1.0 + (end_body_sc.x - 1.0) * sq,
            1.0 + (end_body_sc.y - 1.0) * sq,
            max(0.32, 1.0 + (end_body_sc.z - 1.0) * sq),
        ))
        d = {
            "body":       [((1, 0, 0), -10.0 * k1 + 18.0 * k2 + 4.0 * wob), ((0, 1, 0), 8.0 * k2)],
            "chest":      [((1, 0, 0), -12.0 * k1 + 26.0 * k2 - 5.0 * bounce), ((0, 0, 1), -12.0 * k2)],
            "head":       [((1, 0, 0), -16.0 * k1 + 28.0 * k2 + 6.0 * bounce), ((0, 1, 0), 14.0 * k2)],
            "jaw":        [((1, 0, 0), 34.0 * k1 + 16.0 * k2)],
            "crystal.L":  [((0, 1, 0), -42.0 * k2), ((1, 0, 0), 18.0 * k2)],
            "crystal.R":  [((0, 1, 0), 42.0 * k2), ((1, 0, 0), 18.0 * k2)],
            "upperarm.L": [((0, 1, 0), -58.0 * k1 - 24.0 * k2 + 10.0 * bounce), ((1, 0, 0), 22.0 * k2)],
            "forearm.L":  [((1, 0, 0), -28.0 * k1 + 24.0 * k3)],
            "hand.L":     [((1, 0, 0), 20.0 * k2)],
            "upperarm.R": [((0, 1, 0), 58.0 * k1 + 24.0 * k2 - 10.0 * bounce), ((1, 0, 0), 22.0 * k2)],
            "forearm.R":  [((1, 0, 0), -28.0 * k1 + 24.0 * k3)],
            "hand.R":     [((1, 0, 0), 20.0 * k2)],
            "core":       [((1, 0, 0), 18.0 * k2 + 8.0 * wob)],
        }
        dlocs = {
            "chest": (0.0, -0.35 * k2, -0.65 * k2),
            "head":  (0.0, -0.30 * k2, -0.45 * k2),
            "core":  (0.0, -0.45 * k2, -0.20 * k2),
        }
        death_new[f] = apply_delta_dict(arm, dbp, d, dlocs, scales={"body": sc_body})
    lod0 = [o for o in bpy.data.objects if o.type == 'MESH' and "LOD0" in o.name] or [o for o in bpy.data.objects if o.type == 'MESH']
    ground_samples_per_frame(arm, death_act, df0, df1, death_new, "root", lod0, target_minz=0.0)

    export_fbx(fbx_path, arm, frame_set=1)
    missing = verify_raw_fbx_takes(fbx_path, expected_takes)
    print(f"[DONE] boss_rei_glob.fbx missing_raw_takes={missing}", flush=True)


def hit_orig_pose(bp):
    return {k: (v[0].copy(), v[1].copy()) for k, v in bp.items()}


# ---------------------------------------------------------------------------
# 4. boss_arvore_ancestral.fbx
# ---------------------------------------------------------------------------

def author_boss_arvore_ancestral():
    fbx_path = os.path.join(VM_DIR, "boss_arvore_ancestral.fbx")
    src = ensure_backup(fbx_path)
    meta_clips = parse_meta_clips(fbx_path)
    expected_clips = [c["name"] for c in meta_clips]
    expected_takes = [c["take"] for c in meta_clips]

    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=src)
    bpy.context.scene.render.fps = 30
    arm = next(o for o in bpy.data.objects if o.type == 'ARMATURE')
    normalize_vm_actions(arm, expected_clips)

    # --- CerneAberto (60f): CRITICAL mb=1 -> dramatic 17-bone split-bark exposed-core shudder! ---
    core_act = bpy.data.actions["CerneAberto"]
    cf0, cf1 = int(round(core_act.frame_range[0])), int(round(core_act.frame_range[1]))
    cbp = sample_action_frames(arm, core_act, cf0, cf1)[cf0]
    cspan = float(cf1 - cf0)
    core_new = {}
    for f in range(cf0, cf1 + 1):
        u = (f - cf0) / cspan
        edge = zero_env(u, 0.14)
        pulse = 0.5 * (1.0 - math.cos(TWO_PI * 2.0 * u))
        shud = math.sin(TWO_PI * 7.0 * u)
        sw = math.sin(TWO_PI * u)
        d = {
            "hips":       [((1, 0, 0), -6.0 * pulse * edge)],
            "spine":      [((1, 0, 0), (-12.0 - 5.0 * pulse + 3.5 * shud) * edge), ((0, 0, 1), 3.5 * sw * edge)],
            "chest":      [((1, 0, 0), (-18.0 - 6.0 * pulse + 4.5 * shud) * edge), ((0, 0, 1), -4.0 * sw * edge)],
            "neck":       [((1, 0, 0), (-14.0 + 4.5 * shud) * edge)],
            "head":       [((1, 0, 0), (-18.0 + 6.5 * shud) * edge), ((0, 1, 0), 5.5 * sw * edge)],
            "crown.L":    [((0, 1, 0), (-14.0 - 7.0 * shud) * edge), ((1, 0, 0), -8.0 * pulse * edge)],
            "crown.R":    [((0, 1, 0), (14.0 + 7.0 * shud) * edge), ((1, 0, 0), -8.0 * pulse * edge)],
            "crown.C":    [((1, 0, 0), (-16.0 + 8.0 * shud) * edge), ((0, 1, 0), 5.0 * sw * edge)],
            "branch.L":   [((0, 1, 0), (-16.0 - 7.5 * shud) * edge), ((1, 0, 0), 9.0 * pulse * edge)],
            "core":       [((1, 0, 0), (16.0 + 10.0 * pulse + 7.5 * shud) * edge), ((0, 0, 1), 9.0 * shud * edge)],
            "upperarm.L": [((0, 1, 0), (-34.0 - 8.0 * pulse + 4.0 * shud) * edge), ((1, 0, 0), 16.0 * edge)],
            "forearm.L":  [((1, 0, 0), (-18.0 + 6.5 * shud) * edge), ((0, 1, 0), -10.0 * pulse * edge)],
            "hand.L":     [((1, 0, 0), (14.0 * shud + 8.0 * pulse) * edge)],
            "upperarm.R": [((0, 1, 0), (26.0 + 6.0 * pulse - 3.5 * shud) * edge), ((1, 0, 0), 10.0 * edge)],
            "forearm.R":  [((1, 0, 0), (-12.0 - 5.0 * shud) * edge)],
            "hand.R":     [((1, 0, 0), (10.0 * shud) * edge)],
            "staff":      [((0, 1, 0), 3.2 * shud * edge), ((1, 0, 0), 2.8 * pulse * edge)],
        }
        dlocs = {"core": (0.0, -0.55 * edge * (0.6 + 0.4 * pulse), 0.0)}
        core_new[f] = apply_delta_dict(arm, cbp, d, dlocs)
    core_new[cf1] = {k: (v[0].copy(), v[1].copy()) for k, v in core_new[cf0].items()}
    write_action_from_samples(arm, core_act, cf0, cf1, core_new)

    # --- Idle (120f): enrich canopy/branch/arms/staff sway to 15+ moving bones, lr=0.00 deg ---
    idle_act = bpy.data.actions["Idle"]
    if0, if1 = int(round(idle_act.frame_range[0])), int(round(idle_act.frame_range[1]))
    idle_orig = sample_action_frames(arm, idle_act, if0, if1)
    ispan = float(if1 - if0)
    idle_new = {}
    for f in range(if0, if1 + 1):
        u = (f - if0) / ispan
        s = math.sin(TWO_PI * u)
        s2 = math.sin(TWO_PI * 2.0 * u)
        lag = math.sin(TWO_PI * u - 0.75) - math.sin(-0.75)
        c1 = 0.5 * (1.0 - math.cos(TWO_PI * u))
        d = {
            "hips":       [((1, 0, 0), -2.2 * c1)],
            "spine":      [((1, 0, 0), -3.2 * c1), ((0, 0, 1), 2.6 * s)],
            "chest":      [((1, 0, 0), -3.8 * c1), ((0, 0, 1), -3.2 * lag)],
            "neck":       [((1, 0, 0), 3.6 * lag), ((0, 0, 1), 4.0 * s)],
            "head":       [((0, 0, 1), 5.5 * s), ((1, 0, 0), 3.5 * lag), ((0, 1, 0), 3.2 * s2)],
            "crown.L":    [((0, 1, 0), -6.5 * lag), ((1, 0, 0), 4.5 * s)],
            "crown.R":    [((0, 1, 0), 6.5 * lag), ((1, 0, 0), -4.5 * s)],
            "crown.C":    [((1, 0, 0), 5.8 * s2), ((0, 1, 0), 4.8 * lag)],
            "branch.L":   [((0, 1, 0), -7.2 * lag), ((1, 0, 0), 5.0 * s)],
            "core":       [((1, 0, 0), 5.5 * c1)],
            "upperarm.L": [((0, 1, 0), -4.5 * c1), ((1, 0, 0), 4.5 * s)],
            "forearm.L":  [((1, 0, 0), -6.0 * lag)],
            "hand.L":     [((1, 0, 0), 5.5 * s2)],
            "upperarm.R": [((0, 1, 0), 3.8 * c1), ((1, 0, 0), -3.5 * s)],
            "forearm.R":  [((1, 0, 0), -4.5 * lag)],
            "hand.R":     [((1, 0, 0), 4.0 * s)],
            "staff":      [((0, 1, 0), 2.5 * s), ((1, 0, 0), 2.2 * c1)],
        }
        idle_new[f] = apply_delta_dict(arm, idle_orig[f], d)
    idle_new[if1] = {k: (v[0].copy(), v[1].copy()) for k, v in idle_orig[if0].items()}
    write_action_from_samples(arm, idle_act, if0, if1, idle_new)

    # --- Death (150f): colossal forward kneeling crash flat onto floor (H<=18.0m, minZ=0.00m) ---
    death_act = bpy.data.actions["Death"]
    df0, df1 = int(round(death_act.frame_range[0])), int(round(death_act.frame_range[1]))
    dbp = sample_action_frames(arm, death_act, df0, df1)[df0]
    dspan = float(df1 - df0)
    death_new = {}
    for f in range(df0, df1 + 1):
        u = (f - df0) / dspan
        k1 = smoothstep(u / 0.26)
        k2 = smoothstep((u - 0.18) / 0.56)
        k3 = smoothstep((u - 0.68) / 0.26)
        bounce = bell(u, peak=0.78, width=0.14)
        shud = math.sin(TWO_PI * 7.0 * u) * k1 * (1.0 - k2)
        d = {
            "root":       [((1, 0, 0), 82.0 * k2 - 6.0 * bounce)],
            "hips":       [((1, 0, 0), -4.0 * k1 + 10.0 * k2)],
            "thigh.L":    [((1, 0, 0), -20.0 * k2 + 4.0 * bounce)],
            "shin.L":     [((1, 0, 0), 30.0 * k2 - 5.0 * bounce)],
            "thigh.R":    [((1, 0, 0), -20.0 * k2 + 4.0 * bounce)],
            "shin.R":     [((1, 0, 0), 30.0 * k2 - 5.0 * bounce)],
            "spine":      [((1, 0, 0), -8.0 * k1 + 14.0 * k2 + 2.5 * shud)],
            "chest":      [((1, 0, 0), -10.0 * k1 + 16.0 * k2 + 3.0 * shud)],
            "neck":       [((1, 0, 0), -6.0 * k1 + 12.0 * k2)],
            "head":       [((1, 0, 0), -10.0 * k1 + 18.0 * k3 + 4.0 * bounce)],
            "crown.L":    [((1, 0, 0), 12.0 * k2), ((0, 1, 0), -10.0 * k2)],
            "crown.R":    [((1, 0, 0), 12.0 * k2), ((0, 1, 0), 10.0 * k2)],
            "crown.C":    [((1, 0, 0), 16.0 * k2)],
            "branch.L":   [((1, 0, 0), 12.0 * k2), ((0, 1, 0), 16.0 * k2)],
            "core":       [((1, 0, 0), 12.0 * k2)],
            "upperarm.R": [((1, 0, 0), -14.0 * k1 + 38.0 * k2 - 5.0 * bounce), ((0, 1, 0), -44.0 * k2)],
            "forearm.R":  [((1, 0, 0), -12.0 * k1 + 30.0 * k2)],
            "hand.R":     [((1, 0, 0), 14.0 * k3)],
            "upperarm.L": [((1, 0, 0), -12.0 * k1 + 28.0 * k2 - 4.0 * bounce), ((0, 1, 0), 24.0 * k2)],
            "forearm.L":  [((1, 0, 0), -10.0 * k1 + 22.0 * k2)],
            "hand.L":     [((1, 0, 0), 12.0 * k3)],
            "staff":      [((1, 0, 0), 8.0 * k2 - 3.0 * bounce), ((0, 1, 0), 10.0 * k2)],
        }
        death_new[f] = apply_delta_dict(arm, dbp, d)
    lod0 = [o for o in bpy.data.objects if o.type == 'MESH' and "LOD0" in o.name] or [o for o in bpy.data.objects if o.type == 'MESH']
    ground_samples_per_frame(arm, death_act, df0, df1, death_new, "root", lod0, target_minz=0.0)

    export_fbx(fbx_path, arm, frame_set=1)
    missing = verify_raw_fbx_takes(fbx_path, expected_takes)
    print(f"[DONE] boss_arvore_ancestral.fbx missing_raw_takes={missing}", flush=True)


# ---------------------------------------------------------------------------
# 5. ALL 6 Models/Fase2/*.fbx — Clean short names, 30fps, zero Root.z float
#    on grounded idles, dramatic multi-bone deaths!
# ---------------------------------------------------------------------------

def build_clip(arm, name, n_frames, pose_fn, is_loop=False):
    """Build dense baked action over frames [1 .. n_frames+1] (length = n_frames frames @ 30fps)."""
    act = make_fresh_action(arm, name)
    f0, f1 = 1, n_frames + 1
    span = float(n_frames)
    samples = {}
    for f in range(f0, f1 + 1):
        u = (f - f0) / span
        rots, locs = pose_fn(u)
        fd = {}
        for pb in arm.pose.bones:
            r = rots.get(pb.name)
            q = compose_char_rot(pb, r) if r else Quaternion((1.0, 0.0, 0.0, 0.0))
            v_arm = Vector(locs[pb.name]) if (locs and pb.name in locs) else Vector((0.0, 0.0, 0.0))
            loc = vec_arm_to_basis(pb, v_arm)
            fd[pb.name] = (q, loc)
        samples[f] = fd
    if is_loop:
        samples[f1] = {k: (v[0].copy(), v[1].copy()) for k, v in samples[f0].items()}
    write_action_from_samples(arm, act, f0, f1, samples)
    return act


def author_f2_monster(name):
    fbx_path = os.path.join(F2_DIR, f"{name}.fbx")
    src = ensure_backup(fbx_path)

    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=src)
    bpy.context.scene.render.fps = 30
    arm = next(o for o in bpy.data.objects if o.type == 'ARMATURE')

    # Clear ALL existing double/armature-prefixed actions
    for act in list(bpy.data.actions):
        bpy.data.actions.remove(act, do_unlink=True)
    if not arm.animation_data:
        arm.animation_data_create()

    if name == "monster_f2_robo_sentinela":
        # Bones: Root, Head, Arm_L, Arm_R, Thruster (ONLY hover monster!)
        def idle_fn(u):
            s = math.sin(TWO_PI * u)
            s2 = math.sin(TWO_PI * 2.0 * u)
            # Crisp scanner ticks that cleanly return to 0
            tick = math.sin(TWO_PI * u) * (0.6 + 0.4 * math.sin(TWO_PI * 3.0 * u))
            c1 = 0.5 * (1.0 - math.cos(TWO_PI * u))
            return {
                "Root":     [((1, 0, 0), 2.8 * s), ((0, 1, 0), 2.5 * s2)],
                "Head":     [((0, 0, 1), 16.0 * tick), ((1, 0, 0), 6.0 * s2)],
                "Arm_L":    [((1, 0, 0), -7.5 * s), ((0, 1, 0), -6.5 * c1)],
                "Arm_R":    [((1, 0, 0), 7.5 * s), ((0, 1, 0), 6.5 * c1)],
                "Thruster": [((1, 0, 0), 10.0 * s2), ((0, 1, 0), 6.5 * s)],
            }, {"Root": (0.0, 0.0, 0.068 * s + 0.015 * s2)}

        def walk_fn(u):
            s = math.sin(TWO_PI * u)
            c = math.cos(TWO_PI * u)
            return {
                "Root":     [((1, 0, 0), 16.0 + 3.0 * s), ((0, 1, 0), 6.0 * s)],
                "Head":     [((1, 0, 0), -12.0 + 3.0 * c), ((0, 0, 1), 8.0 * s)],
                "Arm_L":    [((1, 0, 0), 18.0 + 5.0 * s), ((0, 1, 0), -8.0)],
                "Arm_R":    [((1, 0, 0), 18.0 - 5.0 * s), ((0, 1, 0), 8.0)],
                "Thruster": [((1, 0, 0), 24.0 + 8.0 * s)],
            }, {"Root": (0.0, 0.0, 0.075 * s)}

        def attack_fn(u):
            prep = bell(u, 0.24, 0.24)
            fire = bell(u, 0.56, 0.16)
            recoil = bell(u, 0.72, 0.22)
            env = zero_env(u, 0.10)
            return {
                "Root":     [((1, 0, 0), (-10.0 * prep + 8.0 * fire - 12.0 * recoil) * env)],
                "Head":     [((1, 0, 0), (-8.0 * prep + 10.0 * fire - 8.0 * recoil) * env)],
                "Arm_L":    [((1, 0, 0), (-78.0 * fire - 35.0 * prep + 18.0 * recoil) * env), ((0, 1, 0), -10.0 * prep * env)],
                "Arm_R":    [((1, 0, 0), (-84.0 * fire - 40.0 * prep + 20.0 * recoil) * env), ((0, 1, 0), 10.0 * prep * env)],
                "Thruster": [((1, 0, 0), (22.0 * fire - 18.0 * prep) * env)],
            }, {"Root": (0.0, (0.10 * recoil - 0.05 * prep) * env, (0.09 * prep - 0.04 * fire) * env)}

        def skill_fn(u):
            # Varredura Rubi: rise, charge arms wide, sweep laser arc across front!
            env = zero_env(u, 0.10)
            charge = bell(u, 0.24, 0.24)
            sweep = math.sin(TWO_PI * clamp01((u - 0.30) / 0.52)) * zero_env(clamp01((u - 0.30) / 0.52), 0.15)
            return {
                "Root":     [((0, 0, 1), 36.0 * sweep * env), ((1, 0, 0), (8.0 * charge + 10.0 * abs(sweep)) * env)],
                "Head":     [((0, 0, 1), 22.0 * sweep * env), ((1, 0, 0), -10.0 * charge * env)],
                "Arm_L":    [((1, 0, 0), (-88.0 * abs(sweep) - 42.0 * charge) * env), ((0, 1, 0), (-36.0 * charge - 18.0 * sweep) * env)],
                "Arm_R":    [((1, 0, 0), (-88.0 * abs(sweep) - 42.0 * charge) * env), ((0, 1, 0), (36.0 * charge - 18.0 * sweep) * env)],
                "Thruster": [((1, 0, 0), 26.0 * (charge + abs(sweep)) * env)],
            }, {"Root": (0.0, 0.0, 0.22 * env)}

        def hit_fn(u):
            env = zero_env(u, 0.12)
            k = bell(u, 0.28, 0.28)
            w = math.exp(-3.0 * u) * math.sin(TWO_PI * 2.5 * u) * env
            return {
                "Root":     [((1, 0, 0), -18.0 * k + 8.0 * w), ((0, 1, 0), 14.0 * w)],
                "Head":     [((1, 0, 0), -22.0 * k + 10.0 * w), ((0, 0, 1), -16.0 * k)],
                "Arm_L":    [((0, 1, 0), -28.0 * k), ((1, 0, 0), -18.0 * w)],
                "Arm_R":    [((0, 1, 0), 28.0 * k), ((1, 0, 0), 18.0 * w)],
                "Thruster": [((1, 0, 0), -26.0 * k + 14.0 * w)],
            }, {"Root": (0.0, 0.12 * k, -0.05 * k)}

        def death_fn(u):
            # Power-down stutter -> spinning drop -> crash onto floor & bounce!
            k1 = smoothstep(u / 0.35)
            k2 = smoothstep((u - 0.30) / 0.42)
            bounce = bell(u, 0.76, 0.14)
            stut = math.sin(TWO_PI * 6.0 * u) * (1.0 - k2)
            return {
                "Root":     [((1, 0, 0), 76.0 * k2 - 10.0 * bounce + 8.0 * stut), ((0, 1, 0), 28.0 * k2 + 12.0 * stut), ((0, 0, 1), 42.0 * k1)],
                "Head":     [((1, 0, 0), -24.0 * k1 + 36.0 * k2), ((0, 0, 1), -28.0 * k2)],
                "Arm_L":    [((0, 1, 0), -58.0 * k1 - 20.0 * k2 + 16.0 * bounce), ((1, 0, 0), 34.0 * k2)],
                "Arm_R":    [((0, 1, 0), 48.0 * k1 + 22.0 * k2 - 14.0 * bounce), ((1, 0, 0), -28.0 * k2)],
                "Thruster": [((1, 0, 0), -46.0 * k1 + 24.0 * bounce)],
            }, {"Root": (0.0, 0.0, -0.78 * k2 + 0.09 * bounce)}

        build_clip(arm, "idle", 96, idle_fn, is_loop=True)
        build_clip(arm, "walk", 30, walk_fn, is_loop=True)
        build_clip(arm, "attack", 32, attack_fn, is_loop=True)
        build_clip(arm, "skill", 44, skill_fn, is_loop=True)
        build_clip(arm, "hit", 18, hit_fn, is_loop=True)
        build_clip(arm, "death", 50, death_fn, is_loop=False)

    elif name == "monster_f2_soldado_serpente":
        # Bones: Root, Chest, Head, Arm_L, Arm_R, Tail1, Tail2 (GROUNDED naga — ZERO Root.z in idle!)
        def idle_fn(u):
            s = math.sin(TWO_PI * u)
            lag = math.sin(TWO_PI * u - 0.8) - math.sin(-0.8)
            c1 = 0.5 * (1.0 - math.cos(TWO_PI * u))
            return {
                "Chest": [((1, 0, 0), -5.0 * c1), ((0, 0, 1), 8.5 * s), ((0, 1, 0), 4.0 * s)],
                "Head":  [((0, 0, 1), -12.0 * lag), ((1, 0, 0), 5.5 * c1), ((0, 1, 0), -4.5 * s)],
                "Arm_L": [((0, 1, 0), -8.5 * c1), ((1, 0, 0), 7.5 * s)],
                "Arm_R": [((0, 1, 0), 8.5 * c1), ((1, 0, 0), -7.5 * s)],
                "Tail1": [((0, 0, 1), 14.0 * s)],
                "Tail2": [((0, 0, 1), 22.0 * lag)],
            }, {}

        def walk_fn(u):
            s = math.sin(TWO_PI * u)
            lag = math.sin(TWO_PI * u - 0.9) - math.sin(-0.9)
            return {
                "Root":  [((0, 0, 1), 10.0 * s), ((0, 1, 0), 5.0 * s)],
                "Chest": [((0, 0, 1), -12.0 * s), ((1, 0, 0), 8.0)],
                "Head":  [((0, 0, 1), 10.0 * lag), ((1, 0, 0), -6.0)],
                "Arm_L": [((1, 0, 0), 16.0 * s), ((0, 1, 0), -8.0)],
                "Arm_R": [((1, 0, 0), -16.0 * s), ((0, 1, 0), 8.0)],
                "Tail1": [((0, 0, 1), -24.0 * s)],
                "Tail2": [((0, 0, 1), -32.0 * lag)],
            }, {}

        def attack_fn(u):
            prep = bell(u, 0.25, 0.25)
            strike = bell(u, 0.56, 0.16)
            env = zero_env(u, 0.10)
            return {
                "Chest": [((0, 0, 1), (-24.0 * prep + 28.0 * strike) * env), ((1, 0, 0), (-14.0 * prep + 24.0 * strike) * env)],
                "Head":  [((1, 0, 0), (-10.0 * prep + 18.0 * strike) * env), ((0, 0, 1), (14.0 * prep - 16.0 * strike) * env)],
                "Arm_L": [((1, 0, 0), (-42.0 * prep + 26.0 * strike) * env), ((0, 1, 0), -20.0 * prep * env)],
                "Arm_R": [((1, 0, 0), (-82.0 * prep + 48.0 * strike) * env), ((0, 1, 0), 22.0 * prep * env)],
                "Tail1": [((0, 0, 1), (18.0 * prep - 20.0 * strike) * env)],
                "Tail2": [((0, 0, 1), (26.0 * prep - 28.0 * strike) * env)],
            }, {"Root": (0.0, (-0.16 * strike + 0.08 * prep) * env, 0.0)}

        def skill_fn(u):
            # Lança da Naja Real: coil back high, hood flare, venomous lunge strike!
            prep = bell(u, 0.30, 0.28)
            strike = bell(u, 0.62, 0.16)
            env = zero_env(u, 0.10)
            return {
                "Chest": [((1, 0, 0), (-26.0 * prep + 34.0 * strike) * env), ((0, 0, 1), (-28.0 * prep + 32.0 * strike) * env)],
                "Head":  [((1, 0, 0), (-18.0 * prep + 24.0 * strike) * env)],
                "Arm_L": [((0, 1, 0), -46.0 * prep * env), ((1, 0, 0), (-54.0 * prep + 36.0 * strike) * env)],
                "Arm_R": [((0, 1, 0), 34.0 * prep * env), ((1, 0, 0), (-112.0 * prep + 52.0 * strike) * env)],
                "Tail1": [((0, 0, 1), (26.0 * prep - 30.0 * strike) * env)],
                "Tail2": [((0, 0, 1), (36.0 * prep - 40.0 * strike) * env)],
            }, {"Root": (0.0, (-0.28 * strike + 0.12 * prep) * env, 0.0)}

        def hit_fn(u):
            env = zero_env(u, 0.12)
            k = bell(u, 0.28, 0.28)
            w = math.exp(-3.0 * u) * math.sin(TWO_PI * 2.0 * u) * env
            return {
                "Chest": [((1, 0, 0), -20.0 * k), ((0, 0, 1), 16.0 * w)],
                "Head":  [((1, 0, 0), -26.0 * k), ((0, 1, 0), -14.0 * k)],
                "Arm_L": [((0, 1, 0), -30.0 * k), ((1, 0, 0), -20.0 * k)],
                "Arm_R": [((0, 1, 0), 30.0 * k), ((1, 0, 0), -20.0 * k)],
                "Tail1": [((0, 0, 1), -24.0 * k)],
                "Tail2": [((0, 0, 1), -32.0 * w)],
            }, {}

        def death_fn(u):
            k1 = smoothstep(u / 0.30)
            k2 = smoothstep((u - 0.20) / 0.48)
            k3 = smoothstep((u - 0.62) / 0.30)
            bounce = bell(u, 0.75, 0.14)
            return {
                "Root":  [((0, 1, 0), 86.0 * k2 - 6.0 * bounce), ((1, 0, 0), -10.0 * k1 + 22.0 * k2)],
                "Chest": [((1, 0, 0), -16.0 * k1 + 26.0 * k2 - 4.0 * bounce), ((0, 0, 1), -20.0 * k2), ((0, 1, 0), 8.0 * k2)],
                "Head":  [((1, 0, 0), -20.0 * k1 + 34.0 * k3), ((0, 0, 1), 24.0 * k2), ((0, 1, 0), 10.0 * k2)],
                "Arm_L": [((0, 1, 0), -36.0 * k1 + 16.0 * k2 + 8.0 * bounce), ((1, 0, 0), 16.0 * k2)],
                "Arm_R": [((0, 1, 0), 34.0 * k1 - 16.0 * k2 - 8.0 * bounce), ((1, 0, 0), 16.0 * k2)],
                "Tail1": [((0, 0, 1), 32.0 * k1 - 54.0 * k2), ((0, 1, 0), -60.0 * k2)],
                "Tail2": [((0, 0, 1), 42.0 * k1 - 58.0 * k2), ((0, 1, 0), -28.0 * k2)],
            }, {}

        build_clip(arm, "idle", 108, idle_fn, is_loop=True)
        build_clip(arm, "walk", 32, walk_fn, is_loop=True)
        build_clip(arm, "attack", 32, attack_fn, is_loop=True)
        build_clip(arm, "skill", 44, skill_fn, is_loop=True)
        build_clip(arm, "hit", 18, hit_fn, is_loop=True)
        d_act = build_clip(arm, "death", 52, death_fn, is_loop=False)
        df0, df1 = int(round(d_act.frame_range[0])), int(round(d_act.frame_range[1]))
        d_orig = sample_action_frames(arm, d_act, df0, df1)
        end_sc = arm_scale_to_bone_local(arm.pose.bones["Root"], 0.62, 1.08, 1.05)
        d_scaled = {}
        for f in range(df0, df1 + 1):
            u = (f - df0) / float(df1 - df0)
            k2 = smoothstep((u - 0.20) / 0.48)
            bounce = bell(u, 0.75, 0.14)
            sq = max(0.0, k2 - 0.08 * bounce)
            sc_r = Vector((1.0 + (end_sc.x - 1.0) * sq, 1.0 + (end_sc.y - 1.0) * sq, 1.0 + (end_sc.z - 1.0) * sq))
            fd = {k: (v[0].copy(), v[1].copy(), Vector((1.0, 1.0, 1.0))) for k, v in d_orig[f].items()}
            rq, rloc, _ = fd["Root"]
            fd["Root"] = (rq, rloc, sc_r)
            d_scaled[f] = fd
        serp_meshes = [o for o in bpy.data.objects if o.type == 'MESH']
        ground_samples_per_frame(arm, d_act, df0, df1, d_scaled, "Root", serp_meshes, target_minz=0.0)

    else:
        # Grounded bipeds: colosso_dourado, general_carapaca, guerreiro_arvore, mago_arvore
        # Bones: Root, Spine, Head, Arm_L, Arm_R, Leg_L, Leg_R
        is_mage = (name == "monster_f2_mago_arvore")
        is_gen = (name == "monster_f2_general_carapaca")
        is_col = (name == "monster_f2_colosso_dourado")

        idle_frames = 120 if (is_col or is_mage) else (114 if is_gen else 108)
        walk_frames = 36 if is_col else (34 if (is_gen or name == "monster_f2_guerreiro_arvore") else 32)
        death_frames = 56 if (is_col or is_gen) else 50

        def idle_fn(u):
            s = math.sin(TWO_PI * u)
            lag = math.sin(TWO_PI * u - 0.65) - math.sin(-0.65)
            c1 = 0.5 * (1.0 - math.cos(TWO_PI * u))
            amp = 6.5 if is_mage else (5.5 if is_col else 6.0)
            return {
                "Spine": [((1, 0, 0), -amp * c1), ((0, 0, 1), 4.5 * s), ((0, 1, 0), 3.0 * s)],
                "Head":  [((0, 0, 1), 10.5 * lag), ((1, 0, 0), 5.0 * c1), ((0, 1, 0), 3.8 * s)],
                "Arm_L": [((0, 1, 0), (-7.5 if is_mage else -6.5) * c1), ((1, 0, 0), (8.0 if is_mage else 6.0) * s)],
                "Arm_R": [((0, 1, 0), (7.5 if is_mage else 6.5) * c1), ((1, 0, 0), (-8.0 if is_mage else -6.0) * s)],
            }, {}

        def walk_fn(u):
            s = math.sin(TWO_PI * u)
            c = abs(math.cos(TWO_PI * u))
            sw = 20.0 if is_mage else (26.0 if is_col else 24.0)
            arm_sw = 18.0 if is_mage else 28.0
            bob = 0.035 if is_mage else 0.055
            return {
                "Root":  [((0, 0, 1), 6.0 * s), ((0, 1, 0), (3.0 if is_mage else 5.5) * s)],
                "Spine": [((0, 0, 1), -8.0 * s), ((1, 0, 0), 4.5 if is_mage else 7.5)],
                "Head":  [((0, 0, 1), 5.0 * s), ((1, 0, 0), -3.5)],
                "Arm_L": [((1, 0, 0), arm_sw * s), ((0, 1, 0), -6.0)],
                "Arm_R": [((1, 0, 0), -arm_sw * s), ((0, 1, 0), 6.0)],
                "Leg_L": [((1, 0, 0), -sw * s)],
                "Leg_R": [((1, 0, 0), sw * s)],
            }, {"Root": (0.0, 0.0, -bob * c)}

        def attack_fn(u):
            prep = bell(u, 0.25, 0.25)
            strike = bell(u, 0.56, 0.16)
            env = zero_env(u, 0.10)
            if is_mage:
                return {
                    "Spine": [((1, 0, 0), (-14.0 * prep + 18.0 * strike) * env), ((0, 0, 1), (-16.0 * prep + 20.0 * strike) * env)],
                    "Head":  [((1, 0, 0), (-10.0 * prep + 12.0 * strike) * env)],
                    "Arm_L": [((1, 0, 0), (-58.0 * prep - 20.0 * strike) * env), ((0, 1, 0), -20.0 * prep * env)],
                    "Arm_R": [((1, 0, 0), (-98.0 * prep + 30.0 * strike) * env), ((0, 1, 0), 18.0 * prep * env)],
                    "Leg_L": [((1, 0, 0), -10.0 * strike * env)],
                    "Leg_R": [((1, 0, 0), 10.0 * strike * env)],
                }, {"Root": (0.0, -0.06 * strike * env, 0.0)}
            else:
                return {
                    "Spine": [((1, 0, 0), (-16.0 * prep + 30.0 * strike) * env), ((0, 0, 1), (-18.0 * prep + 22.0 * strike) * env)],
                    "Head":  [((1, 0, 0), (-12.0 * prep + 16.0 * strike) * env)],
                    "Arm_L": [((1, 0, 0), (-92.0 * prep + 38.0 * strike) * env), ((0, 1, 0), -16.0 * prep * env)],
                    "Arm_R": [((1, 0, 0), (-118.0 * prep + 46.0 * strike) * env), ((0, 1, 0), 22.0 * prep * env)],
                    "Leg_L": [((1, 0, 0), -14.0 * strike * env)],
                    "Leg_R": [((1, 0, 0), 14.0 * strike * env)],
                }, {"Root": (0.0, -0.14 * strike * env, -0.07 * strike * env)}

        def skill_fn(u):
            prep = bell(u, 0.30, 0.28)
            slam = bell(u, 0.62, 0.16)
            env = zero_env(u, 0.10)
            if is_mage:
                # Órbita da Floresta: open arms wide, elevate arcane chant, release burst!
                return {
                    "Spine": [((1, 0, 0), (-22.0 * prep + 20.0 * slam) * env), ((0, 0, 1), 16.0 * math.sin(TWO_PI * u) * env)],
                    "Head":  [((1, 0, 0), (-26.0 * prep + 18.0 * slam) * env)],
                    "Arm_L": [((0, 1, 0), -68.0 * prep * env), ((1, 0, 0), (-64.0 * prep - 28.0 * slam) * env)],
                    "Arm_R": [((0, 1, 0), 68.0 * prep * env), ((1, 0, 0), (-64.0 * prep - 28.0 * slam) * env)],
                    "Leg_L": [((1, 0, 0), -8.0 * prep * env)],
                    "Leg_R": [((1, 0, 0), 8.0 * prep * env)],
                }, {"Root": (0.0, 0.0, 0.08 * prep * env)}
            else:
                # Heavy double-arm seismic smash (Erupção de Âmbar / Terremoto de Safira / Avanço das Raízes)
                return {
                    "Spine": [((1, 0, 0), (-24.0 * prep + 38.0 * slam) * env)],
                    "Head":  [((1, 0, 0), (-18.0 * prep + 22.0 * slam) * env)],
                    "Arm_L": [((1, 0, 0), (-132.0 * prep + 44.0 * slam) * env), ((0, 1, 0), -26.0 * prep * env)],
                    "Arm_R": [((1, 0, 0), (-132.0 * prep + 44.0 * slam) * env), ((0, 1, 0), 26.0 * prep * env)],
                    "Leg_L": [((1, 0, 0), (14.0 * slam - 10.0 * prep) * env)],
                    "Leg_R": [((1, 0, 0), (14.0 * slam - 10.0 * prep) * env)],
                }, {"Root": (0.0, -0.16 * slam * env, (-0.18 * slam + 0.06 * prep) * env)}

        def skill2_fn(u):
            # Couraça Cristalina (general_carapaca only): brace crossed arms -> explosive shield pulse!
            brace = bell(u, 0.34, 0.28)
            pulse = bell(u, 0.70, 0.20)
            env = zero_env(u, 0.10)
            return {
                "Spine": [((1, 0, 0), (16.0 * brace - 22.0 * pulse) * env)],
                "Head":  [((1, 0, 0), (14.0 * brace - 20.0 * pulse) * env)],
                "Arm_L": [((1, 0, 0), (-64.0 * brace - 18.0 * pulse) * env), ((0, 1, 0), (24.0 * brace - 56.0 * pulse) * env)],
                "Arm_R": [((1, 0, 0), (-64.0 * brace - 18.0 * pulse) * env), ((0, 1, 0), (-24.0 * brace + 56.0 * pulse) * env)],
                "Leg_L": [((1, 0, 0), -18.0 * brace * env)],
                "Leg_R": [((1, 0, 0), 18.0 * brace * env)],
            }, {"Root": (0.0, 0.0, -0.12 * brace * env)}

        def hit_fn(u):
            env = zero_env(u, 0.12)
            k = bell(u, 0.28, 0.28)
            w = math.exp(-3.0 * u) * math.sin(TWO_PI * 2.0 * u) * env
            return {
                "Spine": [((1, 0, 0), -18.0 * k + 8.0 * w), ((0, 0, 1), -12.0 * k)],
                "Head":  [((1, 0, 0), -26.0 * k + 10.0 * w), ((0, 1, 0), -12.0 * k)],
                "Arm_L": [((0, 1, 0), -26.0 * k), ((1, 0, 0), -20.0 * k)],
                "Arm_R": [((0, 1, 0), 26.0 * k), ((1, 0, 0), -16.0 * k)],
                "Leg_L": [((1, 0, 0), 10.0 * k)],
                "Leg_R": [((1, 0, 0), -10.0 * k)],
            }, {"Root": (0.0, 0.09 * k, 0.0)}

        def death_fn(u):
            k1 = smoothstep(u / 0.30)
            k2 = smoothstep((u - 0.22) / 0.48)
            bounce = bell(u, 0.76, 0.14)
            side = 1.0 if is_col else (-1.0 if is_gen else 0.7)
            return {
                "Root":  [((1, 0, 0), 76.0 * k2 - 7.0 * bounce), ((0, 1, 0), 16.0 * side * k2)],
                "Spine": [((1, 0, 0), -20.0 * k1 + 36.0 * k2 - 5.0 * bounce), ((0, 0, 1), -18.0 * side * k2)],
                "Head":  [((1, 0, 0), -26.0 * k1 + 40.0 * k2 + 8.0 * bounce), ((0, 0, 1), 26.0 * side * k2)],
                "Arm_L": [((0, 1, 0), -48.0 * k1 - 24.0 * k2 + 12.0 * bounce), ((1, 0, 0), -26.0 * k1 + 52.0 * k2)],
                "Arm_R": [((0, 1, 0), 42.0 * k1 + 26.0 * k2 - 12.0 * bounce), ((1, 0, 0), -18.0 * k1 + 44.0 * k2)],
                "Leg_L": [((1, 0, 0), -48.0 * k1 + 14.0 * k2)],
                "Leg_R": [((1, 0, 0), -34.0 * k1 + 18.0 * k2)],
            }, {"Root": (0.0, 0.0, -0.58 * k1 - 0.16 * k2 + 0.06 * bounce)}

        build_clip(arm, "idle", idle_frames, idle_fn, is_loop=True)
        build_clip(arm, "walk", walk_frames, walk_fn, is_loop=True)
        build_clip(arm, "attack", 32, attack_fn, is_loop=True)
        build_clip(arm, "skill", 44, skill_fn, is_loop=True)
        if is_gen:
            build_clip(arm, "skill2", 48, skill2_fn, is_loop=True)
        build_clip(arm, "hit", 18, hit_fn, is_loop=True)
        build_clip(arm, "death", death_frames, death_fn, is_loop=False)

    export_fbx(fbx_path, arm, frame_set=1, use_nla=True)
    print(f"[DONE] {name}.fbx", flush=True)


# ---------------------------------------------------------------------------
# Full standalone re-import verification -> /tmp/anim_audit_cd.json
# ---------------------------------------------------------------------------

def verify_all():
    report = {}
    all_ok = True

    for group_name, folder, names, is_vm in [
        ("VaelMora", VM_DIR, VM_FILES, True),
        ("Fase2", F2_DIR, F2_FILES, False),
    ]:
        for name in names:
            fbx_path = os.path.join(folder, f"{name}.fbx")
            meta_clips = parse_meta_clips(fbx_path)
            expected_takes = [c["take"] for c in meta_clips]
            missing_takes = verify_raw_fbx_takes(fbx_path, expected_takes) if is_vm else []

            bpy.ops.wm.read_factory_settings(use_empty=True)
            bpy.ops.import_scene.fbx(filepath=fbx_path)
            arm = next(o for o in bpy.data.objects if o.type == 'ARMATURE')
            meshes = [o for o in bpy.data.objects if o.type == 'MESH']
            skeys = {}
            for m in meshes:
                if m.data.shape_keys:
                    skeys[m.name] = [k.name for k in m.data.shape_keys.key_blocks]

            actions_info = []
            for act in sorted(bpy.data.actions, key=lambda a: a.name):
                if act.name.startswith("Key"):
                    continue
                f0, f1 = int(round(act.frame_range[0])), int(round(act.frame_range[1]))
                arm.animation_data.action = act
                bone_qs = {pb.name: [] for pb in arm.pose.bones}
                bone_ls = {pb.name: [] for pb in arm.pose.bones}
                for f in range(f0, f1 + 1):
                    bpy.context.scene.frame_set(f)
                    for pb in arm.pose.bones:
                        q = pb.matrix_basis.to_quaternion().normalized()
                        bone_qs[pb.name].append(q)
                        bone_ls[pb.name].append(pb.location.copy())

                moving = []
                max_seam_deg = 0.0
                max_seam_loc = 0.0
                root_z_range = 0.0
                for bname in bone_qs:
                    qs = bone_qs[bname]
                    ls = bone_ls[bname]
                    q0 = qs[0]
                    l0 = ls[0]
                    max_rot = max(math.degrees(q0.rotation_difference(q).angle) for q in qs)
                    max_loc = max((l - l0).length for l in ls)
                    if max_rot > 1.0 or max_loc > 0.01:
                        moving.append(bname)
                    sr = math.degrees(qs[0].rotation_difference(qs[-1]).angle)
                    sl = (ls[0] - ls[-1]).length
                    if sr > max_seam_deg:
                        max_seam_deg = sr
                    if sl > max_seam_loc:
                        max_seam_loc = sl
                    if bname.lower() == "root":
                        zs = []
                        pb_r = arm.pose.bones[bname]
                        for lv in ls:
                            w_off = pb_r.bone.matrix_local.to_3x3() @ lv
                            zs.append(w_off.z)
                        root_z_range = max(zs) - min(zs)

                short = act.name.split("|")[-1]
                actions_info.append({
                    "raw_name": act.name,
                    "short": short,
                    "f0": f0,
                    "f1": f1,
                    "len_f": f1 - f0,
                    "moving_bones": len(moving),
                    "moving_list": moving,
                    "seam_rot_deg": round(max_seam_deg, 3),
                    "seam_loc": round(max_seam_loc, 4),
                    "root_z_range": round(root_z_range, 5),
                    "double_prefix": act.name.count("|") > 1,
                })

            entry = {
                "group": group_name,
                "fps": bpy.context.scene.render.fps,
                "arm_name": arm.name,
                "bone_count": len(arm.data.bones),
                "meshes": {m.name: len(m.data.vertices) for m in meshes},
                "shape_keys": skeys,
                "missing_raw_takes": missing_takes,
                "meta_clip_count": len(meta_clips),
                "actions": actions_info,
            }
            report[name] = entry

            issues = []
            if missing_takes:
                issues.append(f"MISSING_TAKES={missing_takes}")
            if name == "boss_rei_glob":
                for mn, ks in skeys.items():
                    if len([k for k in ks if k != "Basis"]) < 3:
                        issues.append(f"SHAPE_KEYS_LOW({mn}:{ks})")
                if not skeys:
                    issues.append("NO_SHAPE_KEYS")
            if not is_vm:
                expected_f2 = {"idle", "walk", "attack", "skill", "hit", "death"}
                if name == "monster_f2_general_carapaca":
                    expected_f2.add("skill2")
                got_f2 = {a["short"] for a in actions_info}
                if got_f2 != expected_f2:
                    issues.append(f"CLIP_NAMES({sorted(got_f2)}!={sorted(expected_f2)})")
                if any(a["double_prefix"] for a in actions_info):
                    issues.append("DOUBLE_PREFIX")
                if name != "monster_f2_robo_sentinela":
                    idle_a = next((a for a in actions_info if a["short"] == "idle"), None)
                    if idle_a and idle_a["root_z_range"] > 1e-4:
                        issues.append(f"IDLE_ROOT_Z={idle_a['root_z_range']}")
                for a in actions_info:
                    if a["short"] != "death" and a["seam_rot_deg"] > 0.1:
                        issues.append(f"SEAM({a['short']}={a['seam_rot_deg']})")
            else:
                meta_map = {c["name"]: c for c in meta_clips}
                for a in actions_info:
                    mc = meta_map.get(a["short"])
                    if not mc:
                        issues.append(f"UNEXPECTED_CLIP({a['short']})")
                    elif a["len_f"] != (mc["f1"] - mc["f0"]):
                        issues.append(f"LEN_MISMATCH({a['short']}:{a['len_f']}!={mc['f1']-mc['f0']})")
                    if a["short"] in ("Idle", "Walk", "Swim", "Bote", "Cerco", "Gotejo", "Hit", "Martelo", "Sopro", "Attack", "Vortice", "CerneAberto"):
                        if a["seam_rot_deg"] > 0.1:
                            issues.append(f"SEAM({a['short']}={a['seam_rot_deg']})")

            if issues:
                all_ok = False
            status = "PASS" if not issues else f"WARN: {issues}"
            print(f"\n=== VERIFY {name} ({entry['bone_count']} bones, fps={entry['fps']}, sk={list(skeys.values())[:1]}) -> {status} ===")
            for a in actions_info:
                print(f"  {a['short']:15s} len={a['len_f']:3d}f mb={a['moving_bones']:2d} sr={a['seam_rot_deg']:5.2f} sl={a['seam_loc']:.4f} rz={a['root_z_range']:.4f} raw={a['raw_name']}")

    with open(AUDIT_OUT, "w") as fp:
        json.dump({"all_ok": all_ok, "models": report}, fp, indent=2)
    print(f"\nSAVED {AUDIT_OUT} (all_ok={all_ok})", flush=True)


def main():
    argv = sys.argv
    args = argv[argv.index("--") + 1:] if "--" in argv else []
    target = "all"
    verify_only = "--verify-only" in args
    if "--target" in args:
        target = args[args.index("--target") + 1]

    if not verify_only:
        if target in ("all", "vm", "boss_serpente_cosmica"):
            author_boss_serpente_cosmica()
        if target in ("all", "vm", "soldado_lanceiro"):
            author_soldado("soldado_lanceiro")
        if target in ("all", "vm", "soldado_mago"):
            author_soldado("soldado_mago")
        if target in ("all", "vm", "boss_rei_glob"):
            author_boss_rei_glob()
        if target in ("all", "vm", "boss_arvore_ancestral"):
            author_boss_arvore_ancestral()
        for f2 in F2_FILES:
            if target in ("all", "f2", f2):
                author_f2_monster(f2)

    verify_all()


if __name__ == "__main__":
    main()
