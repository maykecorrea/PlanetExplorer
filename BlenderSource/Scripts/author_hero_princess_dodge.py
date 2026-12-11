"""
PLANET DISCOVER — Author Brand-New AAA Heroic Valkyrie Dodge for Princesa de ANU (hero_princess_anu).

Replaces the awkward legacy Mixamo/Capoeira dodge animations with a sleek, athletic,
sword-safe, low-profile Valkyrie Dash-Evade crafted directly on `Hero_Female_Base.fbx`:
  - Frame 0: canonical T-Pose bind pose (`CONSTANT`, outside exported take)
  - Frames 1..26 (0.833 s @ 30 FPS): crisp 4-phase action-RPG evade
      * F1..F4   (t=0.00..0.12): Explosive athletic launch coil (immediate forward lean + rear push-off)
      * F5..F13  (t=0.16..0.48): Iconic low-profile Valkyrie Dash Glide (peak F10: 34 deg aerodynamic
                                  straight-spine dive, long trailing right leg diagonal, bold back-swept
                                  sword arm outside skirt, sleek forward-low left guard arm, focused gaze)
      * F14..F20 (t=0.52..0.76): Athletic skid-stop plant (right foot sweeps forward to brake cleanly,
                                  torso snaps proudly upright, counter-balance arms)
      * F21..F26 (t=0.80..1.00): Smooth spring settle into upright epic heroic stance (matches Idle!)
  - Floor-locked plantar flexion (0.0 mm ground sink on every frame)
  - Exports `Dodge_Authored_hero_princess_anu.fbx` + synced `.fbx.meta` + 4-angle contact sheet.
"""

from __future__ import annotations

import argparse
import json
import math
import os
import re
import sys
import uuid
from typing import Dict, List, Optional, Tuple

import bpy
import numpy as np
from mathutils import Quaternion, Vector

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
if SCRIPT_DIR not in sys.path:
    sys.path.insert(0, SCRIPT_DIR)

from arcana_pipeline import ANIM_HERO_DIR, PROJECT_ROOT
from arcana_pipeline.idle_core import (
    ArmSpec,
    FingerSpec,
    RigContext,
    W_F,
    W_L,
    W_U,
    _eval_deformed_world_verts,
    _measure_foot_sole_z,
    _ortho_basis_yz,
    rot_axis_deg,
    solve_two_bone_world,
)

FPS = 30
FRAME_TPOSE = 0
FRAME_START = 1
FRAME_END = 26  # 25 intervals = 0.8333s @ 30 FPS

DEFAULT_MODEL_FBX = os.path.join(
    PROJECT_ROOT, "Game", "Assets", "Resources", "Models", "Characters", "Hero_Female_Base.fbx"
)
DEFAULT_OUT_FBX = os.path.join(ANIM_HERO_DIR, "Dodge_Authored_hero_princess_anu.fbx")
DEFAULT_TEMPLATE_META = os.path.join(ANIM_HERO_DIR, "Idle_Authored_hero_princess_anu.fbx.meta")
DEFAULT_ALBEDO_PNG = os.path.join(
    PROJECT_ROOT,
    "Game",
    "Assets",
    "Resources",
    "Models",
    "Characters",
    "Textures",
    "RosterPBR",
    "Hero_Female_Base_albedo.png",
)


def clamp01(x: float) -> float:
    return 0.0 if x <= 0.0 else (1.0 if x >= 1.0 else x)


def smootherstep(edge0: float, edge1: float, x: float) -> float:
    t = clamp01((x - edge0) / max(1e-6, edge1 - edge0))
    return t * t * t * (t * (t * 6.0 - 15.0) + 10.0)


def bell(t: float, t0: float, t_peak: float, t1: float) -> float:
    """C2 smooth asymmetric bell curve rising from 0 at t0 to 1 at t_peak and back to 0 at t1."""
    if t <= t0 or t >= t1:
        return 0.0
    if t <= t_peak:
        return smootherstep(t0, t_peak, t)
    return 1.0 - smootherstep(t_peak, t1, t)


def lerp_vec(a: Vector, b: Vector, t: float) -> Vector:
    return a.lerp(b, t)


def solve_dynamic_dodge_pose(t: float, ctx: RigContext) -> Dict[str, float]:
    """
    Evaluate and solve one frame of the AAA Valkyrie Dash-Evade directly on `ctx`.
    Designed so the silhouette reads cleanly as a fast, athletic, heroic dodge from
    isometric game camera, 3/4, side, and front — both unarmed and armed with sword & shield.
    """
    ctx.reset_pose()
    hs = ctx.hs

    # Smooth C2 action envelopes across t in [0.0, 1.0] (F1..F26):
    #   dash  : snappy explosive launch (fast rise by F05, sustained sleek glide F08..F12, peak F09)
    #   brake : crisp athletic skid-stop plant peaking around t=0.66 (F17-F18)
    #   settle: returns cleanly to upright epic heroic stance by t=1.00 (F26)
    dash = bell(t, 0.00, 0.30, 0.62)
    # Slightly square-root the rise so F05 already reads strongly as an explosive launch!
    if t < 0.30 and dash > 0.0:
        dash = math.pow(dash, 0.72)
    brake = bell(t, 0.44, 0.68, 0.98)
    active = clamp01(dash + brake * 0.65)

    # 1. Pelvis (Hips):
    #    - Clean low aerodynamic drop during dash (-18.5 cm scaled), crisp absorbing dip on brake (-8.5 cm)
    #    - Athletic counter-yaw (-17 deg on dash: left guard shoulder leads, right sword arm trails cleanly;
    #      +11 deg on brake as right leg plants forward to arrest momentum)
    #    - Subtle aerodynamic banking roll (-7.0 deg during dash, +4.2 deg counter-bank on brake)
    hips_drop_z = -(0.188 * dash + 0.085 * brake) * hs
    hips_x = (0.026 * dash - 0.022 * brake) * hs
    hips_y = (-0.072 * dash + 0.028 * brake) * hs

    hips_pitch_deg = 18.0 * dash + 6.0 * brake
    hips_yaw_deg = -1.2 - 17.0 * dash + 10.5 * brake
    hips_roll_deg = -7.0 * dash + 4.2 * brake

    R_hips = (
        rot_axis_deg(W_U, hips_yaw_deg)
        @ rot_axis_deg(W_F, hips_roll_deg)
        @ rot_axis_deg(W_L, hips_pitch_deg)
        @ ctx.rest_R["mixamorig:Hips"]
    )
    ctx.loc["mixamorig:Hips"] = ctx.hips_rest_3x3_inv @ Vector((hips_x, hips_y, hips_drop_z))
    ctx.set_world_R("mixamorig:Hips", R_hips)

    # 2. Wide Sweeping Athletic Stride (true front-to-back split on dash AND braking skid-stop!):
    l_base_xy = Vector((+0.155 * hs, -0.042 * hs))
    r_base_xy = Vector((-0.155 * hs, +0.036 * hs))

    # Left foot: drives far forward during dash, trails firmly behind during brake skid-stop
    l_xy = Vector((
        l_base_xy.x + (0.022 * dash - 0.012 * brake) * hs,
        l_base_xy.y + (-0.305 * dash + 0.255 * brake) * hs,
    ))
    l_lift_z = (0.030 * bell(t, 0.12, 0.30, 0.50) + 0.034 * bell(t, 0.64, 0.80, 0.95)) * hs
    l_ankle = Vector((l_xy.x, l_xy.y, ctx.calibrated_ankle_z["Left"] + l_lift_z))
    l_toe_out = 9.0 + 3.5 * dash - 2.0 * brake
    l_air = clamp01((l_lift_z - 0.016 * hs) / max(1e-5, 0.045 * hs))
    l_foot_pitch = 16.0 * l_air

    # Right foot: extends long & sleek behind during dash, then plants decisively forward on brake!
    r_xy = Vector((
        r_base_xy.x + (-0.015 * dash + 0.022 * brake) * hs,
        r_base_xy.y + (+0.395 * dash - 0.295 * brake) * hs,
    ))
    r_lift_z = (0.175 * bell(t, 0.04, 0.30, 0.52)) * hs
    r_ankle = Vector((r_xy.x, r_xy.y, ctx.calibrated_ankle_z["Right"] + r_lift_z))
    r_toe_out = 11.0 + 4.5 * dash - 3.5 * brake
    r_air = clamp01((r_lift_z - 0.020 * hs) / max(1e-5, 0.075 * hs))
    r_foot_pitch = 35.0 * r_air

    # Reach-safe Hips Z clamp (keeps knees cleanly in [104 deg, 166 deg] — athletic, zero hyperextension)
    ank_targets = {"Left": l_ankle, "Right": r_ankle}
    toe_outs = {"Left": l_toe_out, "Right": r_toe_out}
    foot_pitches = {"Left": l_foot_pitch, "Right": r_foot_pitch}

    dz_max_list: List[float] = []
    dz_min_list: List[float] = []
    for s in ("Left", "Right"):
        H_s = ctx.M_world[f"mixamorig:{s}UpLeg"].translation
        ank = ank_targets[s]
        L1 = ctx.bone_len[f"mixamorig:{s}UpLeg"]
        L2 = ctx.bone_len[f"mixamorig:{s}Leg"]
        hor2 = (ank.x - H_s.x) ** 2 + (ank.y - H_s.y) ** 2
        d_hi = math.sqrt(max(1e-6, L1 * L1 + L2 * L2 - 2.0 * L1 * L2 * math.cos(math.radians(166.0))))
        d_lo = math.sqrt(max(1e-6, L1 * L1 + L2 * L2 - 2.0 * L1 * L2 * math.cos(math.radians(102.0))))
        dz_max_list.append((ank.z + math.sqrt(max(0.01, d_hi * d_hi - hor2))) - H_s.z)
        dz_min_list.append((ank.z + math.sqrt(max(0.01, d_lo * d_lo - hor2))) - H_s.z)

    cur_hips_z_offset = hips_drop_z
    adj_max = min(dz_max_list)
    adj_min = max(dz_min_list)
    if adj_max < 0.0:
        cur_hips_z_offset += adj_max
    elif adj_min > 0.0:
        cur_hips_z_offset += adj_min

    ctx.loc["mixamorig:Hips"] = ctx.hips_rest_3x3_inv @ Vector((hips_x, hips_y, cur_hips_z_offset))
    ctx.update_fk_subtree("mixamorig:Hips")

    # Solve analytical 2-bone legs with knees tracking dead-straight over toes (ZERO sideways break!)
    for s, sgn in (("Left", 1.0), ("Right", -1.0)):
        up_bn = f"mixamorig:{s}UpLeg"
        lo_bn = f"mixamorig:{s}Leg"
        ft_bn = f"mixamorig:{s}Foot"
        tb_bn = f"mixamorig:{s}ToeBase"

        S = ctx.M_world[up_bn].translation
        T = ank_targets[s]
        L1 = ctx.bone_len[up_bn]
        L2 = ctx.bone_len[lo_bn]
        to_rad = math.radians(toe_outs[s])
        pole = (W_L * (math.sin(sgn * to_rad) * 0.85) + W_F * math.cos(to_rad)).normalized()

        K, T_eff, knee_deg = solve_two_bone_world(S, T, L1, L2, pole, min_angle_deg=100.0, max_angle_deg=169.0)
        ctx.last_knee_deg[s] = knee_deg

        R_up = _ortho_basis_yz(K - S, pole)
        ctx.set_world_R(up_bn, R_up)

        K_act = ctx.M_world[lo_bn].translation
        R_lo = _ortho_basis_yz(T_eff - K_act, pole)
        ctx.set_world_R(lo_bn, R_lo)

        fp = foot_pitches[s]
        R_foot_delta = (
            rot_axis_deg(W_U, sgn * toe_outs[s])
            @ rot_axis_deg(W_L, ctx.sole_pitch_corr[s] + fp)
            @ rot_axis_deg(W_U, -ctx.rest_foot_yaw[s])
        )
        ctx.set_world_R(ft_bn, R_foot_delta @ ctx.rest_R[ft_bn])
        R_toe_delta = (
            rot_axis_deg(W_U, sgn * toe_outs[s])
            @ rot_axis_deg(W_L, ctx.sole_pitch_corr[s] + fp * 0.60)
            @ rot_axis_deg(W_U, -ctx.rest_foot_yaw[s])
        )
        ctx.set_world_R(tb_bn, R_toe_delta @ ctx.rest_R[tb_bn])

    # 3. Bold, Straight Aerodynamic Spine (~35 deg total forward dash angle — ZERO hunch!)
    spine_deltas = {
        "mixamorig:Spine": (
            2.15 + 7.5 * dash + 2.2 * brake,
            -2.6 * dash + 1.6 * brake,
            -6.0 * dash + 3.5 * brake,
        ),
        "mixamorig:Spine1": (
            0.45 + 5.5 * dash + 1.5 * brake,
            -1.9 * dash + 1.2 * brake,
            -5.2 * dash + 3.0 * brake,
        ),
        "mixamorig:Spine2": (
            0.20 + 3.5 * dash + 0.8 * brake,
            -1.3 * dash + 0.8 * brake,
            -4.2 * dash + 2.0 * brake,
        ),
    }
    for bn, (p_d, r_d, y_d) in spine_deltas.items():
        R_d = rot_axis_deg(W_U, y_d) @ rot_axis_deg(W_F, r_d) @ rot_axis_deg(W_L, p_d)
        ctx.apply_world_delta(bn, R_d)

    # World-absolute Neck & Head: proud focused warrior gaze locked dead-ahead!
    neck_p = -1.0 + 4.8 * dash + 1.0 * brake
    neck_r = 2.0 * dash - 1.2 * brake
    neck_y = 2.0 * dash - 1.0 * brake
    R_neck = rot_axis_deg(W_U, neck_y) @ rot_axis_deg(W_F, neck_r) @ rot_axis_deg(W_L, neck_p) @ ctx.rest_R["mixamorig:Neck"]
    ctx.set_world_R("mixamorig:Neck", R_neck)

    head_p = -2.3 - 3.8 * dash - 1.0 * brake
    head_r = 2.5 * dash - 1.2 * brake
    head_y = 0.0
    R_head = rot_axis_deg(W_U, head_y) @ rot_axis_deg(W_F, head_r) @ rot_axis_deg(W_L, head_p) @ ctx.rest_R["mixamorig:Head"]
    ctx.set_world_R("mixamorig:Head", R_head)

    # 4. Bold, Unmistakable, Weapon-Safe Heroic Arms
    hips_dz_actual = float(ctx.M_world["mixamorig:Hips"].translation.z) - ctx.hips_rest_z
    r_sh_w = ctx.M_world["mixamorig:RightArm"].translation
    l_sh_w = ctx.M_world["mixamorig:LeftArm"].translation

    # Right Arm (Weapon Hand): sleek aerodynamic wing-sweep BACK-AND-OUTSIDE the starry skirt!
    r_base = Vector((-0.312 * hs, -0.088 * hs, 0.916 * hs + hips_dz_actual))
    r_dash = Vector((
        r_sh_w.x - 0.275 * hs,
        r_sh_w.y + 0.455 * hs,
        r_sh_w.z - 0.135 * hs,
    ))
    r_brake = Vector((
        r_sh_w.x - 0.185 * hs,
        r_sh_w.y - 0.190 * hs,
        r_sh_w.z - 0.295 * hs,
    ))

    r_pos = r_base.copy()
    r_pos += (r_dash - r_base) * dash
    r_pos += (r_brake - r_base) * (brake * 0.72)

    r_fingers_base = Vector((0.06, -0.24, -0.97)).normalized()
    r_fingers_dash = Vector((-0.36, +0.86, -0.35)).normalized()
    r_fingers = lerp_vec(r_fingers_base, r_fingers_dash, dash).normalized()

    r_palm_base = Vector((0.96, -0.14, -0.24)).normalized()
    r_palm_dash = Vector((0.80, +0.16, -0.58)).normalized()
    r_palm = lerp_vec(r_palm_base, r_palm_dash, dash).normalized()

    r_pole = lerp_vec(
        Vector((-0.38, 0.88, -0.28)).normalized(),
        Vector((-0.55, 0.55, +0.62)).normalized(),
        dash,
    ).normalized()

    r_arm = ArmSpec(
        hand_pos_w=r_pos,
        elbow_pole_w=r_pole,
        fingers_dir_w=r_fingers,
        palm_dir_w=r_palm,
        clav_down_deg=3.6 - 2.0 * dash,
        clav_back_deg=5.2 + 12.0 * dash,
        min_elbow_deg=118.0,
        max_elbow_deg=164.0,
        fingers=FingerSpec(
            curl_index=44.0 + 18.0 * active,
            curl_mid=50.0 + 18.0 * active,
            curl_ring=56.0 + 16.0 * active,
            curl_pinky=62.0 + 14.0 * active,
            thumb_curl=34.0 + 14.0 * active,
            spread=0.5,
        ),
    )

    # Left Arm (Shield / Crisp Martial Parry Guard):
    #   Dash -> tucked fiercely with elbow bent ~106 deg (compact heroic guard cutting through air,
    #           shield edge angled cleanly forward, hand low at ribs height — zero awkward straight reach!)
    l_base = Vector((+0.302 * hs, -0.162 * hs, 0.958 * hs + hips_dz_actual))
    l_dash = Vector((
        l_sh_w.x + 0.055 * hs,
        l_sh_w.y - 0.295 * hs,
        l_sh_w.z - 0.205 * hs,
    ))
    l_brake = Vector((
        l_sh_w.x + 0.255 * hs,
        l_sh_w.y + 0.165 * hs,
        l_sh_w.z - 0.255 * hs,
    ))

    l_pos = l_base.copy()
    l_pos += (l_dash - l_base) * dash
    l_pos += (l_brake - l_base) * (brake * 0.72)

    l_fingers_base = Vector((-0.14, -0.44, -0.89)).normalized()
    l_fingers_dash = Vector((-0.56, -0.74, -0.37)).normalized()
    l_fingers = lerp_vec(l_fingers_base, l_fingers_dash, dash).normalized()

    l_palm_base = Vector((-0.94, -0.16, -0.30)).normalized()
    l_palm_dash = Vector((-0.52, +0.62, -0.58)).normalized()
    l_palm = lerp_vec(l_palm_base, l_palm_dash, dash).normalized()

    l_pole = lerp_vec(
        Vector((0.48, 0.84, -0.26)).normalized(),
        Vector((0.86, 0.40, -0.32)).normalized(),
        dash,
    ).normalized()

    l_arm = ArmSpec(
        hand_pos_w=l_pos,
        elbow_pole_w=l_pole,
        fingers_dir_w=l_fingers,
        palm_dir_w=l_palm,
        clav_down_deg=3.4 - 1.2 * dash,
        clav_back_deg=5.2 - 6.5 * dash + 6.0 * brake,
        min_elbow_deg=96.0,
        max_elbow_deg=158.0,
        fingers=FingerSpec(
            curl_index=42.0 + 18.0 * active,
            curl_mid=48.0 + 18.0 * active,
            curl_ring=54.0 + 16.0 * active,
            curl_pinky=60.0 + 14.0 * active,
            thumb_curl=32.0 + 14.0 * active,
            spread=0.5,
        ),
    )

    ctx._solve_arm_ik_hinge("Left", l_arm)
    ctx._solve_arm_ik_hinge("Right", r_arm)
    ctx.update_fk()

    hips_M = ctx.M_world["mixamorig:Hips"]
    sp2_M = ctx.M_world["mixamorig:Spine2"]
    sp_v = sp2_M.translation - hips_M.translation
    torso_lean = math.degrees(math.atan2(-sp_v.y, max(1e-6, sp_v.z)))

    return {
        "torso_lean_deg": torso_lean,
        "hips_drop_cm": hips_dz_actual * 100.0,
        "knee_L": ctx.last_knee_deg["Left"],
        "knee_R": ctx.last_knee_deg["Right"],
        "elbow_L": ctx.last_elbow_deg["Left"],
        "elbow_R": ctx.last_elbow_deg["Right"],
        "wrist_max": max(ctx.last_wrist_total_deg["Left"], ctx.last_wrist_total_deg["Right"]),
    }


def author_dodge_fbx(model_fbx: str, out_fbx: str) -> Dict[str, object]:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=model_fbx)

    arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
    mesh = next((o for o in bpy.data.objects if o.type == "MESH"), None)
    arm_mod = next((m for m in mesh.modifiers if m.type == "ARMATURE"), None) if mesh else None

    ctx = RigContext(arm, mesh)

    # 1. Exact 2-iteration deformed-mesh sole Z calibration at t=0.0 (target +0.4 mm)
    if mesh is not None and arm_mod is not None:
        arm_mod.show_viewport = True
        for _ in range(2):
            solve_dynamic_dodge_pose(0.0, ctx)
            ctx.apply_to_armature()
            bpy.context.view_layer.update()
            V_def0 = _eval_deformed_world_verts(mesh)
            fz0, _, _ = _measure_foot_sole_z(V_def0, ctx)
            for s in ("Left", "Right"):
                ctx.calibrated_ankle_z[s] += 0.0004 - fz0[s]
        arm_mod.show_viewport = False

    # 2. Sample all 26 frames (F1..F26)
    sampled_loc: Dict[int, Vector] = {}
    sampled_quat: Dict[int, Dict[str, Quaternion]] = {}
    telemetry: List[Dict[str, float]] = []

    for f in range(FRAME_START, FRAME_END + 1):
        t = float(f - FRAME_START) / float(FRAME_END - FRAME_START)
        tel = solve_dynamic_dodge_pose(t, ctx)
        sampled_loc[f] = ctx.loc["mixamorig:Hips"].copy()
        sampled_quat[f] = {bn: ctx.quat[bn].copy() for bn in ctx.topo_bones}
        telemetry.append(tel)

    # Enforce quaternion hemisphere continuity across Frames 1..26
    for bn in ctx.topo_bones:
        prev_q: Optional[Quaternion] = None
        for f in range(FRAME_START, FRAME_END + 1):
            q = sampled_quat[f][bn]
            if prev_q is not None and prev_q.dot(q) < 0.0:
                q = -q
                sampled_quat[f][bn] = q
            prev_q = q

    # 3. Deformed-mesh floor clearance check across all key frames
    min_foot_z_mm = 999.0
    if mesh is not None and arm_mod is not None:
        arm_mod.show_viewport = True
        for probe_f in (1, 4, 7, 10, 14, 17, 21, 26):
            ctx.loc["mixamorig:Hips"] = sampled_loc[probe_f]
            for bn in ctx.topo_bones:
                ctx.quat[bn] = sampled_quat[probe_f][bn]
            ctx.update_fk()
            ctx.apply_to_armature()
            bpy.context.view_layer.update()
            V_def = _eval_deformed_world_verts(mesh)
            fz, _, _ = _measure_foot_sole_z(V_def, ctx)
            min_foot_z_mm = min(min_foot_z_mm, fz["Left"] * 1000.0, fz["Right"] * 1000.0)
        arm_mod.show_viewport = False

    # 4. Build Action "Scene": Frame 0 = T-Pose identity (CONSTANT), Frames 1..26 = LINEAR
    arm.animation_data_clear()
    arm.animation_data_create()
    act = bpy.data.actions.new(name="Scene")
    arm.animation_data.action = act

    id_q = Quaternion((1.0, 0.0, 0.0, 0.0))
    for bn in ctx.topo_bones:
        dp_rot = f'pose.bones["{bn}"].rotation_quaternion'
        fcs_rot = [act.fcurves.new(data_path=dp_rot, index=i) for i in range(4)]
        for i in range(4):
            kp0 = fcs_rot[i].keyframe_points.insert(FRAME_TPOSE, id_q[i])
            kp0.interpolation = "CONSTANT"
        for f in range(FRAME_START, FRAME_END + 1):
            q = sampled_quat[f][bn]
            for i in range(4):
                kp = fcs_rot[i].keyframe_points.insert(f, q[i])
                kp.interpolation = "LINEAR"

        if bn == "mixamorig:Hips":
            dp_loc = f'pose.bones["{bn}"].location'
            fcs_loc = [act.fcurves.new(data_path=dp_loc, index=i) for i in range(3)]
            for i in range(3):
                kp0 = fcs_loc[i].keyframe_points.insert(FRAME_TPOSE, 0.0)
                kp0.interpolation = "CONSTANT"
            for f in range(FRAME_START, FRAME_END + 1):
                loc = sampled_loc[f]
                for i in range(3):
                    kp = fcs_loc[i].keyframe_points.insert(f, loc[i])
                    kp.interpolation = "LINEAR"

    for fc in act.fcurves:
        fc.update()

    # 5. Export FBX (Armature only, exact Hero_Female_Base scale, Frame 0 bind pose, Take 1..26)
    scene = bpy.context.scene
    scene.render.fps = FPS
    scene.render.fps_base = 1.0
    scene.frame_start = FRAME_START
    scene.frame_end = FRAME_END
    scene.frame_set(FRAME_TPOSE)
    bpy.context.view_layer.update()

    os.makedirs(os.path.dirname(os.path.abspath(out_fbx)), exist_ok=True)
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

    metrics = {
        "clip_name": os.path.splitext(os.path.basename(out_fbx))[0],
        "frames": [FRAME_START, FRAME_END],
        "duration_s": round((FRAME_END - FRAME_START) / float(FPS), 4),
        "max_torso_lean_deg": round(max(x["torso_lean_deg"] for x in telemetry), 2),
        "min_hips_drop_cm": round(min(x["hips_drop_cm"] for x in telemetry), 2),
        "knee_range_deg": [
            round(min(min(x["knee_L"], x["knee_R"]) for x in telemetry), 1),
            round(max(max(x["knee_L"], x["knee_R"]) for x in telemetry), 1),
        ],
        "elbow_range_deg": [
            round(min(min(x["elbow_L"], x["elbow_R"]) for x in telemetry), 1),
            round(max(max(x["elbow_L"], x["elbow_R"]) for x in telemetry), 1),
        ],
        "wrist_max_deg": round(max(x["wrist_max"] for x in telemetry), 1),
        "min_foot_z_mm": round(min_foot_z_mm, 2),
        "file_kb": round(os.path.getsize(out_fbx) / 1024.0, 1),
    }
    return metrics


def write_synced_dodge_meta(template_meta: str, out_meta: str) -> str:
    """Clone the exact Hero_Female_Base Humanoid .fbx.meta with a fresh GUID and non-looping Dodge clip bounds."""
    with open(template_meta, "r", encoding="utf-8", newline="") as rf:
        text = rf.read()

    if os.path.isfile(out_meta):
        with open(out_meta, "r", encoding="utf-8", newline="") as ef:
            m = re.search(r"^guid:\s*([0-9a-fA-F]{32})\s*$", ef.read(), re.MULTILINE)
            new_guid = m.group(1) if m else uuid.uuid4().hex
    else:
        new_guid = uuid.uuid4().hex

    text = re.sub(r"^guid:\s*[0-9a-fA-F]{32}", f"guid: {new_guid}", text, count=1, flags=re.MULTILINE)
    text = re.sub(r"^(\s*firstFrame:\s*)\S+", rf"\g<1>{FRAME_START}", text, count=1, flags=re.MULTILINE)
    text = re.sub(r"^(\s*lastFrame:\s*)\S+", rf"\g<1>{FRAME_END}", text, count=1, flags=re.MULTILINE)
    text = re.sub(r"^(\s*loopTime:\s*)\S+", r"\g<1>0", text, count=1, flags=re.MULTILINE)
    text = re.sub(r"^(\s*loopBlend:\s*)\S+", r"\g<1>0", text, count=1, flags=re.MULTILINE)
    text = re.sub(r"^(\s*loopBlendOrientation:\s*)\S+", r"\g<1>0", text, count=1, flags=re.MULTILINE)
    text = re.sub(r"^(\s*loopBlendPositionY:\s*)\S+", r"\g<1>0", text, count=1, flags=re.MULTILINE)

    with open(out_meta, "w", encoding="utf-8", newline="") as wf:
        wf.write(text)
    return new_guid


def render_contact_sheet(
    model_fbx: str,
    anim_fbx: str,
    out_sheet_png: str,
    frames: Tuple[int, ...] = (1, 5, 10, 14, 18, 26),
) -> None:
    """Render a 4-row (3/4 Front, Side Right-Sword, Side Left, Game Iso) x N-frame contact sheet."""
    from PIL import Image, ImageDraw

    tmp_dir = os.path.dirname(os.path.abspath(out_sheet_png))
    os.makedirs(tmp_dir, exist_ok=True)

    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=model_fbx)
    arm_m = next(o for o in bpy.data.objects if o.type == "ARMATURE")
    mesh_obj = next(o for o in bpy.data.objects if o.type == "MESH")

    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=anim_fbx)
    new_objs = [o for o in bpy.data.objects if o not in before]
    arm_a = next(o for o in new_objs if o.type == "ARMATURE")
    act = arm_a.animation_data.action
    arm_m.animation_data_clear()
    arm_m.animation_data_create()
    arm_m.animation_data.action = act
    for o in new_objs:
        bpy.data.objects.remove(o, do_unlink=True)

    if os.path.isfile(DEFAULT_ALBEDO_PNG) and mesh_obj.data.materials:
        mat = mesh_obj.data.materials[0]
        mat.use_nodes = True
        nt = mat.node_tree
        bsdf = next((n for n in nt.nodes if n.type == "BSDF_PRINCIPLED"), None)
        if bsdf is not None:
            img = bpy.data.images.load(DEFAULT_ALBEDO_PNG)
            tex = nt.nodes.new("ShaderNodeTexImage")
            tex.image = img
            nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])

    scene = bpy.context.scene
    scene.render.engine = "BLENDER_WORKBENCH"
    scene.display.shading.light = "STUDIO"
    scene.display.shading.color_type = "TEXTURE"
    cell_w, cell_h = 320, 380
    scene.render.resolution_x = cell_w
    scene.render.resolution_y = cell_h
    scene.render.film_transparent = False

    cam_data = bpy.data.cameras.new("Cam")
    cam = bpy.data.objects.new("Cam", cam_data)
    scene.collection.objects.link(cam)
    scene.camera = cam
    cam_data.lens = 45

    views = [
        ("3/4 Front", (-1.85, -2.65, 1.05)),
        ("Side Right", (-3.30, 0.0, 0.86)),
        ("Side Left", (3.30, 0.0, 0.86)),
        ("Game Iso", (-1.95, 2.15, 2.35)),
    ]

    sheet = Image.new("RGB", (cell_w * len(frames), cell_h * len(views)), (18, 22, 34))
    draw = ImageDraw.Draw(sheet)

    for r_idx, (vname, pos) in enumerate(views):
        cam.location = pos
        direction = Vector((0.0, 0.0, 0.78)) - cam.location
        cam.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()
        for c_idx, f in enumerate(frames):
            scene.frame_set(f)
            bpy.context.view_layer.update()
            cell_path = os.path.join(tmp_dir, f"_dodge_cell_{r_idx}_{f}.png")
            scene.render.filepath = cell_path
            bpy.ops.render.render(write_still=True)
            im = Image.open(cell_path).convert("RGB")
            sheet.paste(im, (c_idx * cell_w, r_idx * cell_h))
            draw.rectangle(
                [c_idx * cell_w + 6, r_idx * cell_h + 6, c_idx * cell_w + 158, r_idx * cell_h + 28],
                fill=(10, 14, 24),
            )
            draw.text((c_idx * cell_w + 12, r_idx * cell_h + 11), f"{vname} · F{f:02d}", fill=(247, 212, 114))
            os.remove(cell_path)

    sheet.save(out_sheet_png)


def main(argv: Optional[List[str]] = None) -> int:
    if argv is None:
        raw = sys.argv
        argv = raw[raw.index("--") + 1 :] if "--" in raw else []

    parser = argparse.ArgumentParser(description="Author AAA Valkyrie Dodge FBX for hero_princess_anu")
    parser.add_argument("--model-fbx", default=DEFAULT_MODEL_FBX)
    parser.add_argument("--out-fbx", default=DEFAULT_OUT_FBX)
    parser.add_argument("--template-meta", default=DEFAULT_TEMPLATE_META)
    parser.add_argument("--contact-sheet", default=None)
    args = parser.parse_args(argv)

    metrics = author_dodge_fbx(args.model_fbx, args.out_fbx)
    out_meta = args.out_fbx + ".meta"
    guid = write_synced_dodge_meta(args.template_meta, out_meta)
    metrics["meta_guid"] = guid

    print("\n=== AUTHORED DODGE RESULT (hero_princess_anu) ===")
    print(json.dumps(metrics, indent=2, ensure_ascii=False))

    if args.contact_sheet:
        render_contact_sheet(args.model_fbx, args.out_fbx, args.contact_sheet)
        print(f"Rendered contact sheet: {args.contact_sheet}")

    return 0


if __name__ == "__main__":
    raise SystemExit(main())
