"""
Shared Blender 4.0.2 helper suite for Fase 2 exclusive 4-hit weapon combo clips.
Wraps arcana_pipeline.idle_core on canonical Mixamo_TPose_Avatar.fbx, exports clean FBXs
with quaternion continuity, creates unique .fbx.meta files ONLY when absent (referencing
canonical Avatar GUID 1364ced1e826453b8a663e4dabbfa05e, loopTime: 0), and prints exact
30 FPS peak-hand-velocity timing metrics as TIMING_JSON:{...}.
"""
import json
import math
import os
import re
import sys
import uuid
import bpy
from mathutils import Vector, Quaternion

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
if SCRIPT_DIR not in sys.path:
    sys.path.insert(0, SCRIPT_DIR)

from arcana_pipeline.idle_core import (
    FPS, FRAME_TPOSE, W_F, W_B, W_L, W_R, W_U, W_D,
    ArmSpec, FingerSpec, PoseSpec, RigContext,
    rot_axis_deg, upright_spine_eulers,
)

REPO_ROOT = os.path.abspath(os.path.join(SCRIPT_DIR, "..", ".."))
OUT_DIR = os.path.join(REPO_ROOT, "Game/Assets/Resources/Animations/Hero")
TPOSE_FBX = os.path.join(OUT_DIR, "Mixamo_TPose_Avatar.fbx")
REF_META = os.path.join(OUT_DIR, "WeaponAnim_Dagger_Slash1_M.fbx.meta")
CANONICAL_AVATAR_GUID = "1364ced1e826453b8a663e4dabbfa05e"

GRIP_WEAPON = FingerSpec(curl_index=86, curl_mid=94, curl_ring=98, curl_pinky=102, thumb_curl=56, spread=0.0)
GRIP_TRIGGER = FingerSpec(curl_index=98, curl_mid=176, curl_ring=186, curl_pinky=194, thumb_curl=70, spread=0.0)
GRIP_OPEN_GUARD = FingerSpec(curl_index=24, curl_mid=30, curl_ring=36, curl_pinky=42, thumb_curl=18, spread=4.5)
GRIP_FAN_HOLD = FingerSpec(curl_index=48, curl_mid=64, curl_ring=78, curl_pinky=88, thumb_curl=40, spread=6.0)

_EXISTING_GUIDS = None


def _get_existing_guids():
    global _EXISTING_GUIDS
    if _EXISTING_GUIDS is not None:
        return _EXISTING_GUIDS
    g = set()
    assets_dir = os.path.join(REPO_ROOT, "Game/Assets")
    for root, _, fs in os.walk(assets_dir):
        for f in fs:
            if f.endswith(".meta"):
                try:
                    txt = open(os.path.join(root, f), encoding="utf-8", errors="ignore").read(160)
                    m = re.search(r"guid:\s*([0-9a-f]{32})", txt)
                    if m:
                        g.add(m.group(1))
                except Exception:
                    pass
    _EXISTING_GUIDS = g
    return g


def ensure_clip_meta(clip_name: str, last_frame: int, loop: bool = False):
    meta_path = os.path.join(OUT_DIR, clip_name + ".fbx.meta")
    if os.path.exists(meta_path):
        # NEVER overwrite existing .fbx.meta GUIDs!
        return False
    tpl = open(REF_META, encoding="utf-8").read()
    guids = _get_existing_guids()
    while True:
        new_guid = uuid.uuid4().hex
        if new_guid not in guids:
            guids.add(new_guid)
            break
    meta = re.sub(r"^guid:\s*[0-9a-f]{32}", f"guid: {new_guid}", tpl, count=1, flags=re.M)
    meta = re.sub(r"(lastFrame:\s*)\d+", rf"\g<1>{last_frame}", meta)
    loop_int = 1 if loop else 0
    meta = re.sub(r"(loopTime:\s*)\d+", rf"\g<1>{loop_int}", meta)
    meta = re.sub(r"(loop:\s*)\d+", rf"\g<1>{loop_int}", meta)
    assert CANONICAL_AVATAR_GUID in meta, "Canonical Avatar GUID missing in meta template!"
    with open(meta_path, "w", encoding="utf-8") as f:
        f.write(meta)
    return True


def clamp01(x: float) -> float:
    return max(0.0, min(1.0, float(x)))


def smoothstep(e0: float, e1: float, x: float) -> float:
    t = clamp01((x - e0) / max(1e-6, e1 - e0))
    return t * t * (3.0 - 2.0 * t)


def lerp(a: float, b: float, t: float) -> float:
    return a + (b - a) * t


def vlerp(a: Vector, b: Vector, t: float) -> Vector:
    return a.lerp(b, t)


def dlerp(a: Vector, b: Vector, t: float) -> Vector:
    v = a.lerp(b, t)
    return v.normalized() if v.length > 1e-6 else a.normalized()


def rot_z(v: Vector, deg: float) -> Vector:
    return v.copy() if abs(deg) < 1e-6 else (rot_axis_deg(W_U, deg) @ v)


def landmarks(ctx: RigContext):
    def pos(bn):
        return ctx.rest_world[bn].translation.copy()
    return {
        "hips": float(pos("mixamorig:Hips").z),
        "chest": float(pos("mixamorig:Spine2").z),
        "sh_z": 0.5 * (float(pos("mixamorig:LeftArm").z) + float(pos("mixamorig:RightArm").z)),
        "sh_w": 0.5 * float(abs(pos("mixamorig:LeftArm").x - pos("mixamorig:RightArm").x)),
        "hs": float(ctx.hs),
        "ank_l": float(ctx.calibrated_ankle_z["Left"]),
        "ank_r": float(ctx.calibrated_ankle_z["Right"]),
    }


def make_palm(fingers_w: Vector, up_or_blade_w: Vector, is_left: bool) -> Vector:
    f = fingers_w.normalized()
    u = up_or_blade_w.normalized()
    p = f.cross(u) if is_left else u.cross(f)
    if p.length < 1e-4:
        p = Vector((0.0, 0.0, -1.0)) if is_left else Vector((0.0, 0.0, 1.0))
    return p.normalized()


def sample_keyframes(t_norm: float, kfs):
    """Piecewise smoothstep interpolation across list of (t_k, dict) keyframes."""
    if t_norm <= kfs[0][0]:
        return dict(kfs[0][1])
    if t_norm >= kfs[-1][0]:
        return dict(kfs[-1][1])
    for i in range(len(kfs) - 1):
        t0, d0 = kfs[i]
        t1, d1 = kfs[i + 1]
        if t0 <= t_norm <= t1:
            u = smoothstep(t0, t1, t_norm)
            out = {}
            for k in (set(d0.keys()) | set(d1.keys())):
                if k not in d0:
                    v1 = d1[k]
                    v0 = 0.0 if isinstance(v1, (int, float)) else v1
                elif k not in d1:
                    v0 = d0[k]
                    v1 = 0.0 if isinstance(v0, (int, float)) else v0
                else:
                    v0, v1 = d0[k], d1[k]
                if isinstance(v0, Vector):
                    out[k] = vlerp(v0, v1, u)
                elif isinstance(v0, tuple):
                    out[k] = tuple(lerp(a, b, u) for a, b in zip(v0, v1))
                elif isinstance(v0, (int, float)):
                    out[k] = lerp(v0, v1, u)
                else:
                    out[k] = v0
            return out
    return dict(kfs[-1][1])


def pose_from_dict(d, ctx: RigContext, r_grip=GRIP_WEAPON, l_grip=GRIP_OPEN_GUARD) -> PoseSpec:
    lm = landmarks(ctx)
    rf = d["r_dir"].normalized()
    lf = d["l_dir"].normalized()
    rp = make_palm(rf, d.get("r_up", W_U), is_left=False)
    lp = make_palm(lf, d.get("l_up", W_U), is_left=True)

    sp_p, sp_r, sp_y = d.get("spine", (4.0, 0.0, 0.0))
    spine = {
        "mixamorig:Spine":  (sp_p * 0.34, sp_r * 0.30, sp_y * 0.32),
        "mixamorig:Spine1": (sp_p * 0.34, sp_r * 0.35, sp_y * 0.34),
        "mixamorig:Spine2": (sp_p * 0.32, sp_r * 0.35, sp_y * 0.34),
    }

    r_foot = d.get("r_foot", Vector((-0.18, 0.16, 0.0)))
    l_foot = d.get("l_foot", Vector((0.18, -0.14, 0.0)))
    rf_z = lm["ank_r"] + float(r_foot.z)
    lf_z = lm["ank_l"] + float(l_foot.z)

    return PoseSpec(
        hips_offset=Vector((float(d.get("hx", 0.0)), float(d.get("hy", 0.0)), 0.0)),
        hips_yaw_deg=float(d.get("hyaw", 0.0)),
        hips_roll_deg=float(d.get("hroll", 0.0)),
        hips_pitch_deg=float(d.get("hpitch", 0.0)),
        left_foot_world=Vector((float(l_foot.x), float(l_foot.y), lf_z)),
        right_foot_world=Vector((float(r_foot.x), float(r_foot.y), rf_z)),
        left_toe_out_deg=float(d.get("l_toe", 10.0)),
        right_toe_out_deg=float(d.get("r_toe", 18.0)),
        knee_ratio=float(d.get("knee_ratio", 0.86)),
        spine_eulers=spine,
        neck_euler=(float(d.get("neck_p", 2.0)), 0.0, float(d.get("neck_y", 0.0))),
        head_euler=(float(d.get("head_p", 1.0)), 0.0, float(d.get("head_y", 0.0))),
        left_arm_spec=ArmSpec(
            hand_pos_w=d["l_hand"],
            elbow_pole_w=d.get("l_elbow", Vector((0.8, 0.4, -0.4))).normalized(),
            fingers_dir_w=lf,
            palm_dir_w=lp,
            clav_down_deg=float(d.get("l_clav", (2.0, 2.0))[0]),
            clav_back_deg=float(d.get("l_clav", (2.0, 2.0))[1]),
            twist_share=0.72,
            min_elbow_deg=38.0,
            max_elbow_deg=168.0,
            fingers=l_grip,
        ),
        right_arm_spec=ArmSpec(
            hand_pos_w=d["r_hand"],
            elbow_pole_w=d.get("r_elbow", Vector((-0.8, 0.4, -0.4))).normalized(),
            fingers_dir_w=rf,
            palm_dir_w=rp,
            clav_down_deg=float(d.get("r_clav", (2.0, 2.0))[0]),
            clav_back_deg=float(d.get("r_clav", (2.0, 2.0))[1]),
            twist_share=0.72,
            min_elbow_deg=38.0,
            max_elbow_deg=168.0,
            fingers=r_grip,
        ),
        hips_dz_extra=float(d.get("hdz", 0.0)),
    )


def mirror_dict_for_female(d, style_yaw_boost=1.08, height_boost=0.02):
    """Creates a refined, agile female variant (lighter hips, higher guard elbow, crisper rotation)."""
    m = dict(d)
    if "hyaw" in m:
        m["hyaw"] = float(m["hyaw"]) * style_yaw_boost
    if "hdz" in m:
        m["hdz"] = float(m["hdz"]) + height_boost * 0.5
    if "r_hand" in m:
        rh = m["r_hand"]
        m["r_hand"] = Vector((rh.x * 0.96, rh.y - 0.02, rh.z + height_boost))
    if "l_hand" in m:
        lh = m["l_hand"]
        m["l_hand"] = Vector((lh.x * 0.96, lh.y - 0.01, lh.z + height_boost))
    if "r_elbow" in m:
        re_v = m["r_elbow"]
        m["r_elbow"] = Vector((re_v.x, re_v.y, re_v.z + 0.14)).normalized()
    if "l_elbow" in m:
        le_v = m["l_elbow"]
        m["l_elbow"] = Vector((le_v.x, le_v.y, le_v.z + 0.12)).normalized()
    if "spine" in m:
        sp = m["spine"]
        m["spine"] = (sp[0] * 0.92, sp[1] * 1.15, sp[2] * 1.10)
    return m


def load_tpose_ctx():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=TPOSE_FBX)
    arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
    arm.animation_data_clear()
    for pb in arm.pose.bones:
        pb.rotation_mode = "QUATERNION"
        pb.location = (0, 0, 0)
        pb.rotation_quaternion = (1, 0, 0, 0)
        pb.scale = (1, 1, 1)
    bpy.context.view_layer.update()
    return arm, RigContext(arm, None)


def export_clip_with_timing(
    clip_name: str,
    total_frames: int,
    eval_fn,
    limb: str = "RightHand",
    r_grip=GRIP_WEAPON,
    l_grip=GRIP_OPEN_GUARD,
    is_loop: bool = False,
):
    arm, ctx = load_tpose_ctx()
    scene = bpy.context.scene
    scene.render.fps = FPS
    first_f = 1
    last_f = total_frames

    sampled_quat = {}
    sampled_loc = {}
    hand_pos = []
    hip_pos = []
    bone_name = "mixamorig:LeftHand" if limb == "LeftHand" else "mixamorig:RightHand"

    for f in range(first_f, last_f + 1):
        t = (f - first_f) / float(max(1, total_frames - 1))
        if is_loop and f == last_f:
            t = 0.0
        d = eval_fn(t, ctx)
        spec = pose_from_dict(d, ctx, r_grip=r_grip, l_grip=l_grip)
        ctx.solve_pose(spec)
        ctx.apply_to_armature()
        bpy.context.view_layer.update()
        sampled_quat[f] = {bn: ctx.quat[bn].copy() for bn in ctx.topo_bones}
        sampled_loc[f] = ctx.loc["mixamorig:Hips"].copy()
        pb = arm.pose.bones.get(bone_name)
        hand_pos.append((arm.matrix_world @ pb.head).copy() if pb else Vector())
        hb = arm.pose.bones.get("mixamorig:Hips")
        hip_pos.append((arm.matrix_world @ hb.head).copy() if hb else Vector())

    # Quaternion hemisphere continuity
    for bn in ctx.topo_bones:
        prev_q = None
        for f in range(first_f, last_f + 1):
            q = sampled_quat[f][bn]
            if prev_q is not None and prev_q.dot(q) < 0.0:
                q = -q
                sampled_quat[f][bn] = q
            prev_q = q

    arm.animation_data_clear()
    arm.animation_data_create()
    act = bpy.data.actions.new(name="Scene")
    arm.animation_data.action = act
    id_q = Quaternion((1, 0, 0, 0))
    for bn in ctx.topo_bones:
        fcs_r = [act.fcurves.new(data_path=f'pose.bones["{bn}"].rotation_quaternion', index=i) for i in range(4)]
        for i in range(4):
            kp0 = fcs_r[i].keyframe_points.insert(FRAME_TPOSE, id_q[i])
            kp0.interpolation = "CONSTANT"
        for f in range(first_f, last_f + 1):
            q = sampled_quat[f][bn]
            for i in range(4):
                kp = fcs_r[i].keyframe_points.insert(f, q[i])
                kp.interpolation = "LINEAR"
        if bn == "mixamorig:Hips":
            fcs_l = [act.fcurves.new(data_path=f'pose.bones["{bn}"].location', index=i) for i in range(3)]
            for i in range(3):
                kp0 = fcs_l[i].keyframe_points.insert(FRAME_TPOSE, 0.0)
                kp0.interpolation = "CONSTANT"
            for f in range(first_f, last_f + 1):
                loc = sampled_loc[f]
                for i in range(3):
                    kp = fcs_l[i].keyframe_points.insert(f, loc[i])
                    kp.interpolation = "LINEAR"
    for fc in act.fcurves:
        fc.update()

    scene.frame_start = first_f
    scene.frame_end = last_f
    scene.frame_set(FRAME_TPOSE)
    bpy.context.view_layer.update()

    out_fbx = os.path.join(OUT_DIR, clip_name + ".fbx")
    bpy.ops.object.select_all(action="DESELECT")
    arm.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.export_scene.fbx(
        filepath=out_fbx,
        use_selection=True,
        apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_UNITS",
        bake_space_transform=False,
        object_types={"ARMATURE"},
        add_leaf_bones=False,
        bake_anim=True,
        bake_anim_use_all_bones=True,
        bake_anim_use_nla_strips=False,
        bake_anim_use_all_actions=False,
        bake_anim_force_startend_keying=True,
        bake_anim_step=1.0,
        bake_anim_simplify_factor=0.0,
        axis_forward="-Z",
        axis_up="Y",
    )

    created_meta = ensure_clip_meta(clip_name, last_f, loop=is_loop)

    # Measure real 30 FPS peak-hand-velocity timing
    speeds = [0.0]
    for i in range(1, len(hand_pos)):
        speeds.append((hand_pos[i] - hand_pos[i - 1]).length * FPS)
    n_idx = max(1, len(speeds) - 1)
    peak_i = max(range(1, len(speeds)), key=lambda i: speeds[i])
    impact_n = max(0.12, min(0.88, peak_i / float(n_idx)))
    windup_n = max(0.05, min(impact_n - 0.06, impact_n * 0.58))
    recovery_n = max(impact_n + 0.08, min(0.95, impact_n + 0.24))
    stride = sum((hip_pos[i] - hip_pos[i - 1]).length for i in range(1, len(hip_pos)))
    length_s = total_frames / float(FPS)

    info = {
        "clip": clip_name,
        "frames": total_frames,
        "len": round(length_s, 3),
        "stride": round(stride, 3),
        "leftContact": 0.0,
        "windupEnd": round(windup_n, 3),
        "impact": round(impact_n, 3),
        "recovery": round(recovery_n, 3),
        "limb": limb,
        "fbx_kb": round(os.path.getsize(out_fbx) / 1024.0, 1),
        "new_meta": created_meta,
    }
    print("TIMING_JSON:" + json.dumps(info))
    return info
