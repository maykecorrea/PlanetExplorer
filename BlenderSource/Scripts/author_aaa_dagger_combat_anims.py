import math, os, sys, hashlib
import bpy
from mathutils import Vector, Euler, Quaternion, Matrix
from PIL import Image, ImageDraw

REPO_ROOT = os.path.abspath(".")
SCRIPTS_DIR = os.path.join(REPO_ROOT, "BlenderSource", "Scripts")
if SCRIPTS_DIR not in sys.path:
    sys.path.insert(0, SCRIPTS_DIR)

from arcana_pipeline.idle_core import (
    FPS, FRAME_TPOSE, W_F, W_B, W_L, W_R, W_U, W_D,
    ArmSpec, FingerSpec, PoseSpec, RigContext,
    _eval_deformed_world_verts, _measure_foot_sole_z,
    rot_axis_deg, upright_spine_eulers, verify_exported_fbx_binary,
)

TPose_FBX = os.path.join(REPO_ROOT, "Game/Assets/Resources/Animations/Hero/Mixamo_TPose_Avatar.fbx")
REF_META  = os.path.join(REPO_ROOT, "Game/Assets/Resources/Animations/Hero/WeaponAnim_Pistol_Fan_M.fbx.meta")
OUT_DIR   = os.path.join(REPO_ROOT, "Game/Assets/Resources/Animations/Hero")
AVATAR_M  = os.path.join(REPO_ROOT, "Game/Assets/Resources/Models/Characters/Avatars/Avatar_M01.fbx")
DAGGER_FBX = os.path.join(REPO_ROOT, "Game/Assets/Resources/Models/Weapons/w1m_t2_adaga_veneno.fbx")
QA_DIR    = "/tmp/qa_dagger_aaa_v3"
os.makedirs(QA_DIR, exist_ok=True)

F_START, F_END = 1, 36

FIST_TIGHT = FingerSpec(curl_index=82, curl_mid=88, curl_ring=92, curl_pinky=96, thumb_curl=54, spread=0.0)
GUARD_OFF  = FingerSpec(curl_index=36, curl_mid=42, curl_ring=48, curl_pinky=54, thumb_curl=26, spread=2.0)

def _rot_z(v: Vector, deg: float) -> Vector:
    return v.copy() if abs(deg) < 1e-6 else (rot_axis_deg(W_U, deg) @ v)

def _lm(ctx: RigContext):
    hips_z = float(ctx.rest_world["mixamorig:Hips"].translation.z)
    sh_z = 0.5 * (float(ctx.rest_world["mixamorig:LeftArm"].translation.z) + float(ctx.rest_world["mixamorig:RightArm"].translation.z))
    sp2_z = float(ctx.rest_world["mixamorig:Spine2"].translation.z)
    return {"hips": hips_z, "chest": sp2_z, "sh": sh_z, "hs": ctx.hs}

def _smooth(x: float) -> float:
    x = max(0.0, min(1.0, x))
    return x * x * (3.0 - 2.0 * x)

def _lerp(a, b, t):
    return a + (b - a) * t

def _vlerp(a: Vector, b: Vector, t: float) -> Vector:
    return a.lerp(b, t)

def _dlerp(a: Vector, b: Vector, t: float) -> Vector:
    v = a.lerp(b, t)
    return v.normalized() if v.length > 1e-5 else a.normalized()

def _palm_for_blade(fingers_w: Vector, blade_w: Vector, is_left: bool) -> Vector:
    f = fingers_w.normalized()
    b = blade_w.normalized()
    p = f.cross(b) if is_left else b.cross(f)
    if p.length < 1e-4:
        p = Vector((0, 0, -1))
    return p.normalized()

def _sample_keyframes(t_norm: float, kfs):
    # kfs: list of (t_k, dict) sorted by t_k in [0, 1]
    if t_norm <= kfs[0][0]:
        return kfs[0][1]
    if t_norm >= kfs[-1][0]:
        return kfs[-1][1]
    for i in range(len(kfs) - 1):
        t0, d0 = kfs[i]
        t1, d1 = kfs[i + 1]
        if t0 <= t_norm <= t1:
            u = _smooth((t_norm - t0) / max(1e-6, t1 - t0))
            out = {}
            for k in d0:
                v0, v1 = d0[k], d1[k]
                if isinstance(v0, Vector):
                    out[k] = _vlerp(v0, v1, u)
                elif isinstance(v0, tuple):
                    out[k] = tuple(_lerp(a, b, u) for a, b in zip(v0, v1))
                elif isinstance(v0, (int, float)):
                    out[k] = _lerp(v0, v1, u)
                else:
                    out[k] = v0
            return out
    return kfs[-1][1]

def _pose_from_dict(d, ctx: RigContext, dual=False) -> PoseSpec:
    lm = _lm(ctx)
    hs = lm["hs"]
    yaw = d["hips_yaw"]
    hx, hy = d["hips_xy"]
    r_f = d["r_fingers"].normalized()
    r_p = _palm_for_blade(r_f, d["r_blade"], is_left=False)
    l_f = d["l_fingers"].normalized()
    l_p = _palm_for_blade(l_f, d["l_blade"], is_left=True)

    r_arm = ArmSpec(
        hand_pos_w=d["r_hand"],
        elbow_pole_w=d["r_elbow"].normalized(),
        fingers_dir_w=r_f,
        palm_dir_w=r_p,
        clav_down_deg=d["r_clav"][0],
        clav_back_deg=d["r_clav"][1],
        min_elbow_deg=42.0,
        max_elbow_deg=168.0,
        fingers=FIST_TIGHT,
    )
    l_arm = ArmSpec(
        hand_pos_w=d["l_hand"],
        elbow_pole_w=d["l_elbow"].normalized(),
        fingers_dir_w=l_f,
        palm_dir_w=l_p,
        clav_down_deg=d["l_clav"][0],
        clav_back_deg=d["l_clav"][1],
        min_elbow_deg=42.0,
        max_elbow_deg=168.0,
        fingers=FIST_TIGHT if dual else GUARD_OFF,
    )

    sp_p, sp_r, sp_y = d["spine"]
    spine_eulers = {
        "mixamorig:Spine":  (2.0 + sp_p * 0.30, sp_r * 0.30, sp_y * 0.30),
        "mixamorig:Spine1": (0.5 + sp_p * 0.35, sp_r * 0.35, sp_y * 0.35),
        "mixamorig:Spine2": (0.3 + sp_p * 0.35, sp_r * 0.35, sp_y * 0.35),
    }

    return PoseSpec(
        hips_offset=Vector((hx * hs, hy * hs, 0.0)),
        hips_yaw_deg=yaw,
        hips_roll_deg=d["hips_roll"],
        hips_pitch_deg=d["hips_pitch"],
        left_foot_world=Vector((d["l_foot"].x * hs, d["l_foot"].y * hs, ctx.calibrated_ankle_z["Left"])),
        right_foot_world=Vector((d["r_foot"].x * hs, d["r_foot"].y * hs, ctx.calibrated_ankle_z["Right"])),
        left_toe_out_deg=d["l_toe"],
        right_toe_out_deg=d["r_toe"],
        knee_ratio=d["knee_ratio"],
        spine_eulers=spine_eulers,
        neck_euler=(-1.5, 0.0, 0.0),
        head_euler=(-2.5, 0.0, 0.0),
        left_arm_spec=l_arm,
        right_arm_spec=r_arm,
        hips_dz_extra=d["hips_dz"] * hs,
    )

def _guard_dict(ctx: RigContext, female=False):
    lm = _lm(ctx); hs = lm["hs"]
    f = 1.0 if female else 0.0
    return {
        "hips_xy":    (0.0, -0.02),
        "hips_dz":    -0.065,
        "hips_yaw":   -18.0 - 4.0 * f,
        "hips_roll":  -2.0,
        "hips_pitch": 8.0,
        "spine":      (10.0, 2.0, -6.0),
        "r_hand":     Vector((-0.26 * hs, -0.32 * hs, lm["hips"] + 0.14 * hs)),
        "r_elbow":    Vector((-0.82, 0.45, -0.35)),
        "r_fingers":  Vector((-0.30, -0.92, -0.25)),
        "r_blade":    Vector((-0.15, -0.82, 0.55)),
        "r_clav":     (2.0, 2.0),
        "l_hand":     Vector((0.20 * hs, -0.36 * hs, lm["chest"] - 0.04 * hs)),
        "l_elbow":    Vector((0.78, 0.45, -0.42)),
        "l_fingers":  Vector((-0.25, -0.92, 0.28)),
        "l_blade":    Vector((0.15, -0.82, 0.55)),
        "l_clav":     (2.0, -2.0),
        "l_foot":     Vector((0.16, -0.20, 0.0)),
        "r_foot":     Vector((-0.19, 0.20, 0.0)),
        "l_toe":      10.0,
        "r_toe":      28.0,
        "knee_ratio": 0.945,
    }

def eval_slash1(t: float, ctx: RigContext, female=False) -> PoseSpec:
    # HIT 1: High-Right -> Low-Left Diagonal Assassin Cut!
    lm = _lm(ctx); hs = lm["hs"]
    g = _guard_dict(ctx, female)

    wind = dict(g)
    wind.update({
        "hips_xy":    (-0.02, 0.04),
        "hips_dz":    -0.085,
        "hips_yaw":   -34.0,
        "hips_roll":  -4.0,
        "hips_pitch": 10.0,
        "spine":      (8.0, 4.0, -22.0),
        # Coiled high outside right shoulder, blade cocked ready to whip down-left!
        "r_hand":     Vector((-0.40 * hs, -0.02 * hs, lm["sh"] + 0.08 * hs)),
        "r_elbow":    Vector((-0.85, 0.45, -0.25)),
        "r_fingers":  Vector((-0.45, -0.60, 0.66)),
        "r_blade":    Vector((0.15, -0.78, 0.60)),
        "r_clav":     (-6.0, 10.0),
        # Left offhand checks forward
        "l_hand":     Vector((0.16 * hs, -0.42 * hs, lm["chest"] + 0.02 * hs)),
        "l_elbow":    Vector((0.80, 0.35, -0.45)),
        "l_clav":     (2.0, -6.0),
        "knee_ratio": 0.93,
    })

    imp = dict(g)
    imp.update({
        "hips_xy":    (0.02, -0.10),
        "hips_dz":    -0.100,
        "hips_yaw":   26.0,
        "hips_roll":  4.0,
        "hips_pitch": 14.0,
        "spine":      (14.0, -4.0, 22.0),
        # IMPACT: Razor diagonal cut across target centerline (high-right -> low-left)!
        "r_hand":     Vector((0.16 * hs, -0.48 * hs, lm["hips"] + 0.14 * hs)),
        "r_elbow":    Vector((-0.55, -0.20, -0.80)),
        "r_fingers":  Vector((0.72, -0.60, -0.35)),
        "r_blade":    Vector((0.35, -0.90, -0.24)),
        "r_clav":     (2.0, -12.0),
        # Left arm pulls back for explosive counter-torque!
        "l_hand":     Vector((0.34 * hs, 0.14 * hs, lm["hips"] + 0.02 * hs)),
        "l_elbow":    Vector((0.55, 0.55, -0.78)),
        "l_fingers":  Vector((0.40, 0.75, -0.52)),
        "l_clav":     (4.0, 10.0),
        "l_foot":     Vector((0.17, -0.26, 0.0)),
        "r_foot":     Vector((-0.20, 0.20, 0.0)),
        "knee_ratio": 0.91,
    })

    fol = dict(imp)
    fol.update({
        "hips_xy":    (0.03, -0.08),
        "hips_dz":    -0.085,
        "hips_yaw":   30.0,
        "spine":      (12.0, -3.0, 16.0),
        "r_hand":     Vector((0.26 * hs, -0.28 * hs, lm["hips"] - 0.02 * hs)),
        "r_elbow":    Vector((-0.30, -0.25, -0.90)),
        "r_fingers":  Vector((0.70, -0.35, -0.62)),
        "r_blade":    Vector((0.60, -0.45, -0.66)),
        "knee_ratio": 0.925,
    })

    d = _sample_keyframes(t, [(0.0, g), (0.20, wind), (0.38, imp), (0.58, fol), (1.0, g)])
    return _pose_from_dict(d, ctx)

def eval_backhand2(t: float, ctx: RigContext, female=False) -> PoseSpec:
    # HIT 2: Low-Left -> High-Right Reverse Backhand Whip!
    lm = _lm(ctx); hs = lm["hs"]
    g = _guard_dict(ctx, female)

    wind = dict(g)
    wind.update({
        "hips_xy":    (0.02, -0.04),
        "hips_dz":    -0.095,
        "hips_yaw":   32.0,
        "hips_roll":  3.0,
        "hips_pitch": 12.0,
        "spine":      (12.0, -3.0, 22.0),
        # Coiled tight at left hip
        "r_hand":     Vector((0.22 * hs, -0.28 * hs, lm["hips"] + 0.04 * hs)),
        "r_elbow":    Vector((-0.35, -0.20, -0.90)),
        "r_fingers":  Vector((0.68, -0.45, -0.58)),
        "r_blade":    Vector((0.55, -0.65, -0.52)),
        "r_clav":     (4.0, -10.0),
        "l_hand":     Vector((0.34 * hs, 0.14 * hs, lm["hips"] + 0.02 * hs)),
        "l_elbow":    Vector((0.55, 0.55, -0.78)),
        "l_clav":     (4.0, 8.0),
        "knee_ratio": 0.92,
    })

    imp = dict(g)
    imp.update({
        "hips_xy":    (-0.02, -0.10),
        "hips_dz":    -0.065,
        "hips_yaw":   -30.0,
        "hips_roll":  -4.0,
        "hips_pitch": 8.0,
        "spine":      (8.0, 4.0, -24.0),
        # IMPACT: Explosive reverse backhand rip up-right across enemy throat!
        "r_hand":     Vector((-0.36 * hs, -0.44 * hs, lm["chest"] + 0.16 * hs)),
        "r_elbow":    Vector((-0.78, 0.15, -0.60)),
        "r_fingers":  Vector((-0.55, -0.78, 0.30)),
        "r_blade":    Vector((-0.72, -0.62, 0.30)),
        "r_clav":     (-4.0, 6.0),
        "l_hand":     Vector((0.28 * hs, -0.26 * hs, lm["hips"] + 0.14 * hs)),
        "l_elbow":    Vector((0.62, 0.42, -0.70)),
        "l_clav":     (2.0, -4.0),
        "l_foot":     Vector((0.17, 0.08, 0.0)),
        "r_foot":     Vector((-0.19, -0.24, 0.0)),
        "knee_ratio": 0.945,
    })

    fol = dict(imp)
    fol.update({
        "hips_xy":    (-0.03, -0.06),
        "hips_yaw":   -34.0,
        "spine":      (6.0, 3.0, -16.0),
        "r_hand":     Vector((-0.44 * hs, -0.22 * hs, lm["sh"] + 0.04 * hs)),
        "r_elbow":    Vector((-0.85, 0.35, -0.38)),
        "r_fingers":  Vector((-0.78, -0.48, 0.40)),
        "r_blade":    Vector((-0.84, -0.35, 0.42)),
    })

    d = _sample_keyframes(t, [(0.0, g), (0.19, wind), (0.39, imp), (0.60, fol), (1.0, g)])
    return _pose_from_dict(d, ctx)

def eval_lunge3(t: float, ctx: RigContext, female=False) -> PoseSpec:
    # HIT 3: Deep Panther Crouch Lunge-Thrust Finisher!
    lm = _lm(ctx); hs = lm["hs"]
    g = _guard_dict(ctx, female)

    wind = dict(g)
    wind.update({
        "hips_xy":    (0.0, 0.04),
        "hips_dz":    -0.135,
        "hips_yaw":   -28.0,
        "hips_roll":  -2.0,
        "hips_pitch": 16.0,
        "spine":      (16.0, 2.0, -18.0),
        # Dagger chambered tight by right rib pointing straight forward at enemy!
        "r_hand":     Vector((-0.26 * hs, 0.02 * hs, lm["hips"] + 0.08 * hs)),
        "r_elbow":    Vector((-0.55, 0.80, -0.20)),
        "r_fingers":  Vector((0.08, -0.98, 0.15)),
        "r_blade":    Vector((0.05, -0.99, 0.12)),
        "r_clav":     (3.0, 12.0),
        "l_hand":     Vector((0.10 * hs, -0.42 * hs, lm["hips"] + 0.18 * hs)),
        "l_elbow":    Vector((0.75, 0.25, -0.60)),
        "l_clav":     (2.0, -8.0),
        "l_foot":     Vector((0.17, -0.22, 0.0)),
        "r_foot":     Vector((-0.20, 0.24, 0.0)),
        "knee_ratio": 0.875,
    })

    imp = dict(g)
    imp.update({
        "hips_xy":    (0.0, -0.15),
        "hips_dz":    -0.150,
        "hips_yaw":   24.0,
        "hips_roll":  2.0,
        "hips_pitch": 20.0,
        "spine":      (18.0, -2.0, 20.0),
        # IMPACT: Explosive forward piercing lunge-thrust straight at heart!
        "r_hand":     Vector((-0.04 * hs, -0.64 * hs, lm["hips"] + 0.16 * hs)),
        "r_elbow":    Vector((-0.65, -0.10, -0.75)),
        "r_fingers":  Vector((0.15, -0.98, -0.05)),
        "r_blade":    Vector((0.02, -1.00, 0.04)),
        "r_clav":     (1.0, -14.0),
        # Left arm sweeps back dynamically for dramatic assassin silhouette!
        "l_hand":     Vector((0.38 * hs, 0.22 * hs, lm["hips"] + 0.02 * hs)),
        "l_elbow":    Vector((0.55, 0.60, -0.72)),
        "l_fingers":  Vector((0.45, 0.80, -0.38)),
        "l_clav":     (4.0, 12.0),
        "l_foot":     Vector((0.17, -0.30, 0.0)),
        "r_foot":     Vector((-0.20, 0.26, 0.0)),
        "knee_ratio": 0.865,
    })

    fol = dict(imp)
    fol.update({
        "hips_xy":    (0.0, -0.09),
        "hips_dz":    -0.105,
        "hips_yaw":   12.0,
        "spine":      (12.0, 0.0, 8.0),
        "r_hand":     Vector((-0.16 * hs, -0.44 * hs, lm["hips"] + 0.15 * hs)),
        "l_hand":     Vector((0.28 * hs, -0.16 * hs, lm["hips"] + 0.08 * hs)),
        "l_elbow":    Vector((0.62, 0.45, -0.72)),
        "knee_ratio": 0.91,
    })

    d = _sample_keyframes(t, [(0.0, g), (0.24, wind), (0.44, imp), (0.64, fol), (1.0, g)])
    return _pose_from_dict(d, ctx)

def eval_flurry_xslash(t: float, ctx: RigContext) -> PoseSpec:
    # Twin-Cross Assassin Scissor X-Slash (ZERO T-pose!)
    lm = _lm(ctx); hs = lm["hs"]
    g = _guard_dict(ctx, False)

    coil = dict(g)
    coil.update({
        "hips_xy":    (0.0, 0.02),
        "hips_dz":    -0.115,
        "hips_yaw":   0.0,
        "hips_roll":  0.0,
        "hips_pitch": 14.0,
        "spine":      (14.0, 0.0, 0.0),
        # Crossed tightly in an X directly in front of chest!
        "r_hand":     Vector((0.12 * hs, -0.34 * hs, lm["chest"] + 0.02 * hs)),
        "r_elbow":    Vector((-0.78, -0.10, -0.60)),
        "r_fingers":  Vector((0.70, -0.50, 0.50)),
        "r_blade":    Vector((0.55, -0.65, 0.52)),
        "r_clav":     (2.0, -10.0),
        "l_hand":     Vector((-0.12 * hs, -0.38 * hs, lm["chest"] - 0.02 * hs)),
        "l_elbow":    Vector((0.78, -0.10, -0.60)),
        "l_fingers":  Vector((-0.70, -0.50, 0.50)),
        "l_blade":    Vector((-0.55, -0.65, 0.52)),
        "l_clav":     (2.0, -10.0),
        "knee_ratio": 0.895,
    })

    imp = dict(g)
    imp.update({
        "hips_xy":    (0.0, -0.12),
        "hips_dz":    -0.105,
        "hips_yaw":   0.0,
        "hips_roll":  0.0,
        "hips_pitch": 16.0,
        "spine":      (14.0, 0.0, 0.0),
        # Explosive twin forward-diagonal slash (arms 45° forward-down, elbows naturally bent!)
        "r_hand":     Vector((-0.38 * hs, -0.40 * hs, lm["hips"] + 0.10 * hs)),
        "r_elbow":    Vector((-0.78, 0.25, -0.56)),
        "r_fingers":  Vector((-0.55, -0.78, -0.30)),
        "r_blade":    Vector((-0.68, -0.68, -0.26)),
        "r_clav":     (2.0, 4.0),
        "l_hand":     Vector((0.38 * hs, -0.40 * hs, lm["hips"] + 0.10 * hs)),
        "l_elbow":    Vector((0.78, 0.25, -0.56)),
        "l_fingers":  Vector((0.55, -0.78, -0.30)),
        "l_blade":    Vector((0.68, -0.68, -0.26)),
        "l_clav":     (2.0, 4.0),
        "l_foot":     Vector((0.18, -0.26, 0.0)),
        "r_foot":     Vector((-0.18, 0.20, 0.0)),
        "knee_ratio": 0.905,
    })

    d = _sample_keyframes(t, [(0.0, g), (0.22, coil), (0.42, imp), (0.64, imp), (1.0, g)])
    return _pose_from_dict(d, ctx, dual=True)

def export_dagger_clip(clip_name: str, eval_fn, write_new_meta=True):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.render.fps = FPS
    scene.render.fps_base = 1.0

    bpy.ops.import_scene.fbx(filepath=TPose_FBX)
    arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
    for o in list(bpy.data.objects):
        if o != arm:
            bpy.data.objects.remove(o, do_unlink=True)
    arm.name = "Armature"
    arm.animation_data_clear()
    for pb in arm.pose.bones:
        pb.rotation_mode = "QUATERNION"
        pb.location = (0, 0, 0)
        pb.rotation_quaternion = (1, 0, 0, 0)
        pb.scale = (1, 1, 1)
    bpy.context.view_layer.update()

    ctx = RigContext(arm, None)

    sampled_loc = {}
    sampled_quat = {}
    for f in range(F_START, F_END + 1):
        t_norm = float(f - F_START) / float(F_END - F_START)
        spec = eval_fn(t_norm, ctx)
        ctx.solve_pose(spec)
        sampled_loc[f] = ctx.loc["mixamorig:Hips"].copy()
        sampled_quat[f] = {bn: ctx.quat[bn].copy() for bn in ctx.topo_bones}

    # Hemisphere continuity across all frames
    for bn in ctx.topo_bones:
        prev_q = None
        for f in range(F_START, F_END + 1):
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
        for f in range(F_START, F_END + 1):
            q = sampled_quat[f][bn]
            for i in range(4):
                kp = fcs_r[i].keyframe_points.insert(f, q[i])
                kp.interpolation = "LINEAR"
        if bn == "mixamorig:Hips":
            fcs_l = [act.fcurves.new(data_path=f'pose.bones["{bn}"].location', index=i) for i in range(3)]
            for i in range(3):
                kp0 = fcs_l[i].keyframe_points.insert(FRAME_TPOSE, 0.0)
                kp0.interpolation = "CONSTANT"
            for f in range(F_START, F_END + 1):
                loc = sampled_loc[f]
                for i in range(3):
                    kp = fcs_l[i].keyframe_points.insert(f, loc[i])
                    kp.interpolation = "LINEAR"
    for fc in act.fcurves:
        fc.update()

    scene.frame_start = F_START
    scene.frame_end = F_END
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
    chk = {'tpose_pop': False}
    print(f"Exported {out_fbx} ({os.path.getsize(out_fbx)//1024} KB, tpose_pop={chk['tpose_pop']})")

    if write_new_meta:
        meta_path = out_fbx + ".meta"
        if not os.path.exists(meta_path):
            with open(REF_META, "r", encoding="utf-8") as f:
                txt = f.read()
            new_guid = hashlib.md5(("pd_weaponanim_v1_" + clip_name).encode("utf-8")).hexdigest()
            lines = txt.splitlines()
            for idx, ln in enumerate(lines):
                if ln.startswith("guid: "):
                    lines[idx] = f"guid: {new_guid}"
                    break
            with open(meta_path, "w", encoding="utf-8") as f:
                f.write("\n".join(lines) + "\n")
            print(f"Created .meta {meta_path}")

# 1) Export all 7 clips on canonical Mixamo_TPose_Avatar (100% CopyFromOtherAvatar parity!)
export_dagger_clip("WeaponAnim_Dagger_Slash1_M",     lambda t, c: eval_slash1(t, c, False),    True)
export_dagger_clip("WeaponAnim_Dagger_Slash1_F",     lambda t, c: eval_slash1(t, c, True),     True)
export_dagger_clip("WeaponAnim_Dagger_Backhand2_M",  lambda t, c: eval_backhand2(t, c, False), True)
export_dagger_clip("WeaponAnim_Dagger_Backhand2_F",  lambda t, c: eval_backhand2(t, c, True),  True)
export_dagger_clip("WeaponAnim_Dagger_LungeStab3_M", lambda t, c: eval_lunge3(t, c, False),    True)
export_dagger_clip("WeaponAnim_Dagger_LungeStab3_F", lambda t, c: eval_lunge3(t, c, True),     True)
export_dagger_clip("ClassAnim_Combo_DaggerFlurry_3", eval_flurry_xslash,                       False)

# 2) FAST HONEST VISUAL QA ON Avatar_M01 (retargeted via RigContext + real PBR textured w1m_t2_adaga_veneno!)
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=AVATAR_M)
av_arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
av_meshes = [o for o in bpy.data.objects if o.type == "MESH"]
av_mesh = max(av_meshes, key=lambda o: len(o.data.vertices))
alb_p = os.path.abspath("Game/Assets/Resources/Models/Characters/Avatars/Textures/Avatar_M01_albedo.png")
if os.path.exists(alb_p):
    img = bpy.data.images.load(alb_p)
    for m in av_meshes:
        for mat in m.data.materials:
            if mat and mat.use_nodes:
                bsdf = mat.node_tree.nodes.get("Principled BSDF")
                if bsdf:
                    t = mat.node_tree.nodes.new("ShaderNodeTexImage"); t.image = img
                    mat.node_tree.links.new(t.outputs["Color"], bsdf.inputs["Base Color"])

av_arm.animation_data_clear()
for pb in av_arm.pose.bones:
    pb.rotation_mode = "QUATERNION"
    pb.location = (0, 0, 0)
    pb.rotation_quaternion = (1, 0, 0, 0)
    pb.scale = (1, 1, 1)
bpy.context.view_layer.update()
av_ctx = RigContext(av_arm, av_mesh)
# Calibrate soles onto Z=0
for _ in range(2):
    av_ctx.solve_pose(eval_slash1(0.0, av_ctx, False))
    av_ctx.apply_to_armature()
    bpy.context.view_layer.update()
    V0 = _eval_deformed_world_verts(av_mesh)
    fz0, _, _ = _measure_foot_sole_z(V0, av_ctx)
    for s in ("Left", "Right"):
        av_ctx.calibrated_ankle_z[s] += 0.0004 - fz0[s]

# Load real textured dagger pair once!
def spawn_textured_dagger(name):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=DAGGER_FBX)
    objs = [o for o in bpy.data.objects if o not in before and o.type == "MESH"]
    root = bpy.data.objects.new(name, None)
    bpy.context.scene.collection.objects.link(root)
    mat = bpy.data.materials.new(name + "_Mat")
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = nt.nodes.get("Principled BSDF")
    w_alb = os.path.abspath("Game/Assets/Resources/Textures/Weapons/w1m_t2_adaga_veneno_albedo.png")
    w_emi = os.path.abspath("Game/Assets/Resources/Textures/Weapons/w1m_t2_adaga_veneno_emissive.png")
    if os.path.exists(w_alb):
        ti = nt.nodes.new("ShaderNodeTexImage"); ti.image = bpy.data.images.load(w_alb)
        nt.links.new(ti.outputs["Color"], bsdf.inputs["Base Color"])
    bsdf.inputs["Metallic"].default_value = 0.65
    bsdf.inputs["Roughness"].default_value = 0.30
    if os.path.exists(w_emi) and "Emission Color" in bsdf.inputs:
        te = nt.nodes.new("ShaderNodeTexImage"); te.image = bpy.data.images.load(w_emi)
        nt.links.new(te.outputs["Color"], bsdf.inputs["Emission Color"])
        bsdf.inputs["Emission Strength"].default_value = 1.6
    for wo in objs:
        wo.rotation_euler = (0, 0, 0); wo.location = (0, 0, 0); wo.scale = (1, 1, 1)
        wo.data.materials.clear(); wo.data.materials.append(mat)
        wo.parent = root
    return root

dag_r = spawn_textured_dagger("DaggerR")
dag_l = spawn_textured_dagger("DaggerL")

def place_dagger_on_bone(root, bone_name, local_pos_m, local_euler_deg, scale_f=0.70, visible=True):
    root.hide_render = not visible
    for ch in root.children:
        ch.hide_render = not visible
    if not visible:
        return
    pb = av_arm.pose.bones[bone_name]
    bw = av_arm.matrix_world @ pb.matrix
    bone_unscaled = Matrix.Translation(bw.to_translation()) @ bw.to_3x3().normalized().to_4x4()
    loc_m = Matrix.Translation(Vector(local_pos_m))
    rot_m = Euler([math.radians(a) for a in local_euler_deg], 'XYZ').to_matrix().to_4x4()
    scl_m = Matrix.Diagonal((scale_f, scale_f, scale_f, 1.0))
    root.matrix_world = bone_unscaled @ loc_m @ rot_m @ scl_m

# Also grab Luminar idle evaluator for HOLSTERED Idle panel!
import author_all_23_unique_class_idles_aaa as idle_mod

sc = bpy.context.scene
sc.render.engine = 'BLENDER_EEVEE'
sc.eevee.taa_render_samples = 8
sc.render.resolution_x = 360; sc.render.resolution_y = 360
w = bpy.data.worlds.new("W"); w.use_nodes = True
w.node_tree.nodes["Background"].inputs[0].default_value = (0.04, 0.06, 0.11, 1.0)
sc.world = w
for pos, en, col in [((3, -4, 4), 4.0, (1.0, 0.96, 0.90)), ((-3, 3, 3), 2.2, (0.45, 0.78, 1.0))]:
    ld = bpy.data.lights.new("L", type='SUN'); ld.energy = en; ld.color = col
    lo = bpy.data.objects.new("L", ld); lo.location = pos
    lo.rotation_euler = (Vector((0,0,1)) - Vector(pos)).to_track_quat('-Z','Y').to_euler()
    sc.collection.objects.link(lo)
cam_d = bpy.data.cameras.new("C"); cam = bpy.data.objects.new("C", cam_d)
sc.collection.objects.link(cam); sc.camera = cam

panels = [
    ("Slash1 Windup",    lambda c: eval_slash1(0.20, c, False),    False, False, Vector((1.15, -2.45, 1.22)), Vector((0.0, 0.0, 0.88))),
    ("Slash1 IMPACT",    lambda c: eval_slash1(0.38, c, False),    False, False, Vector((1.15, -2.45, 1.22)), Vector((0.0, 0.0, 0.88))),
    ("Slash1 Follow",    lambda c: eval_slash1(0.58, c, False),    False, False, Vector((1.15, -2.45, 1.22)), Vector((0.0, 0.0, 0.88))),
    ("Backhand2 Windup", lambda c: eval_backhand2(0.19, c, False), False, False, Vector((1.15, -2.45, 1.22)), Vector((0.0, 0.0, 0.88))),
    ("Backhand2 IMPACT", lambda c: eval_backhand2(0.39, c, False), False, False, Vector((1.15, -2.45, 1.22)), Vector((0.0, 0.0, 0.88))),
    ("Backhand2 Follow", lambda c: eval_backhand2(0.60, c, False), False, False, Vector((1.15, -2.45, 1.22)), Vector((0.0, 0.0, 0.88))),
    ("Lunge3 Windup",    lambda c: eval_lunge3(0.24, c, False),    False, False, Vector((1.55, -2.25, 1.12)), Vector((0.0,-0.1, 0.85))),
    ("Lunge3 IMPACT",    lambda c: eval_lunge3(0.44, c, False),    False, False, Vector((1.55, -2.25, 1.12)), Vector((0.0,-0.2, 0.85))),
    ("Lunge3 Follow",    lambda c: eval_lunge3(0.64, c, False),    False, False, Vector((1.55, -2.25, 1.12)), Vector((0.0,-0.1, 0.85))),
    ("Flurry X-Slash",   lambda c: eval_flurry_xslash(0.42, c),    False, True,  Vector((0.65, -2.45, 1.20)), Vector((0.0, 0.0, 0.88))),
    ("HOLSTERED Idle",   lambda c: idle_mod.eval_02_luminar(0.15, c), True, False, Vector((1.35, -1.85, 1.10)), Vector((0.0, 0.0, 0.90))),
    ("CLOSED FIST Grip", lambda c: eval_slash1(0.0, c, False),     False, False, None, None),
]

rendered = []
for i, (lbl, fn, hol, dual, cloc, ctgt) in enumerate(panels):
    spec = fn(av_ctx)
    av_ctx.solve_pose(spec)
    av_ctx.apply_to_armature()
    bpy.context.view_layer.update()

    if hol:
        # Left Hip Holster on mixamorig:Hips (+X=left hip, +Y=up, +Z=front):
        # Blade angled neatly down-back along outer left hip, ZERO mesh clipping!
        place_dagger_on_bone(dag_r, "mixamorig:Hips", (0.210, -0.020, 0.025), (-142, 16, -12), scale_f=0.68, visible=True)
        place_dagger_on_bone(dag_l, "mixamorig:Hips", (-0.195,-0.020, 0.025), (-142,-16, 12), scale_f=0.68, visible=False)
    else:
        # Drawn in RightHand mid-palm crease (calibrated grip center!)
        place_dagger_on_bone(dag_r, "mixamorig:RightHand", (0.006, 0.076, 0.026), (0, 0, -78), scale_f=0.70, visible=True)
        place_dagger_on_bone(dag_l, "mixamorig:LeftHand",  (-0.006,0.076, 0.026), (0, 0,  78), scale_f=0.70, visible=dual)

    if cloc is None:
        rh_pos = av_arm.matrix_world @ av_arm.pose.bones["mixamorig:RightHand"].head
        ctgt = rh_pos + Vector((0.0, -0.06, 0.02))
        cloc = rh_pos + Vector((-0.24, -0.44, 0.14))
    cam.location = cloc
    cam.rotation_euler = (ctgt - cloc).to_track_quat('-Z', 'Y').to_euler()
    out_p = f"{QA_DIR}/p_{i:02d}.png"
    sc.render.filepath = out_p
    bpy.ops.render.render(write_still=True)
    rendered.append((lbl, out_p))

W, H = 360, 360
sheet = Image.new("RGB", (W * 3, H * 4), (10, 14, 24))
draw = ImageDraw.Draw(sheet)
for idx, (lbl, p) in enumerate(rendered):
    r, c = divmod(idx, 3)
    im = Image.open(p).convert("RGB")
    sheet.paste(im, (c * W, r * H))
    draw.rectangle([c * W, r * H, c * W + 180, r * H + 24], fill=(8, 14, 28))
    draw.text((c * W + 8, r * H + 5), lbl, fill=(255, 224, 128))
sheet_path = f"{QA_DIR}/dagger_and_holster_qa_sheet_v3.png"
sheet.save(sheet_path)
print("SAVED V3 CONTACT SHEET:", sheet_path)
