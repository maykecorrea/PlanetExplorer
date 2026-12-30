"""
AAA Animation Overhaul — Group B (13 Khar-Dun Monster / Boss FBXs).

Exclusively modifies:
  - Game/Assets/Resources/Models/KharDun/<id>.fbx (for the 13 Group B assets)
  - Game/Assets/Resources/Models/KharDun/monster_escaravelho_general.fbx.meta (surgical frame update only)

Preserves 100%:
  - All sculpted meshes, vertex counts, UVs, vertex weights, bone names, rest transforms
  - All material slots, textures (embedded or external), and .meta GUIDs
  - Exact clean action short names ("idle", "walk", "attack", "skill", "skill2", "hit", "death")
    exported without double-prefix or truncation.

Run with:
  env -u PYTHONPATH -u PYTHONHOME /usr/bin/blender --background --python \
    BlenderSource/Scripts/author_monster_anims_group_b_khardun_aaa.py
"""
import json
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


def lerp(a, b, t):
    return a + (b - a) * t


def seg_pulse(u, a, peak, b, sharp=1.0):
    """Smooth 0 -> 1 -> 0 bump on [a, b], peaking at `peak`."""
    if u <= a or u >= b:
        return 0.0
    if u <= peak:
        t = (u - a) / max(1e-6, peak - a)
        return smooth01(t) ** sharp
    t = (b - u) / max(1e-6, b - peak)
    return smooth01(t) ** sharp


def seg_hold(u, a, hold_a, hold_b, b):
    """Smooth ramp 0 -> 1 on [a, hold_a], hold 1 on [hold_a, hold_b], ramp 1 -> 0 on [hold_b, b]."""
    if u <= a or u >= b:
        return 0.0
    if u < hold_a:
        return smoother01((u - a) / max(1e-6, hold_a - a))
    if u <= hold_b:
        return 1.0
    return smoother01((b - u) / max(1e-6, b - hold_b))


def seg_to(u, a, b):
    """Smooth 0 -> 1 transition on [a, b], clamped outside."""
    return smoother01((u - a) / max(1e-6, b - a))


def wave_sin(u, cycles=1.0, phase=0.0):
    return math.sin(TAU * (u * cycles + phase))


def wave_cos(u, cycles=1.0, phase=0.0):
    return math.cos(TAU * (u * cycles + phase))


def flap_wave(u, cycles=1.0, lag_rad=0.0):
    """Organic wing stroke with brisk power downstroke and loftier recovery upstroke."""
    ph = TAU * (u * cycles) - lag_rad
    return math.sin(ph) + 0.16 * math.sin(2.0 * ph - 0.50)


def feather_wave(u, cycles=1.0, lag_rad=0.0):
    """Leading-edge pitch/feathering synchronized with stroke velocity."""
    return math.cos(TAU * (u * cycles) - lag_rad)


def tri_env(u):
    """Zero-at-endpoints envelope for one-shot damped oscillations (u in [0,1])."""
    return math.sin(math.pi * clamp01(u))


def bounce_settle(u, settle_start=0.68, bounces=1.0, amp=0.10):
    """After falling to 1.0 by `settle_start`, add tiny damped ground bounce ending at 1.0."""
    if u <= settle_start:
        return seg_to(u, 0.0, settle_start)
    t = (u - settle_start) / max(1e-6, 1.0 - settle_start)
    return 1.0 - amp * abs(math.sin(math.pi * bounces * t)) * (1.0 - smooth01(t))


# ---------------------------------------------------------------------------
# World-axis pose helper (immune to arbitrary bone roll / mirror axes!)
# ---------------------------------------------------------------------------
# Verified across all 13 Khar-Dun FBX rigs:
#   Forward = -Y,  Back = +Y,  Up = +Z,  Down = -Z,  Left = +X,  Right = -X
#   Right-hand Euler XYZ in world space:
#     +rx = pitch FORWARD/DOWN (for upright torso/head: bow forward; for hanging limb: swing BACK)
#     -rx = pitch BACKWARD/UP  (for upright torso/head: lean back/look up; for hanging limb: swing FORWARD/UP)
#     +ry = roll toward LEFT (+X)   (for Wing_L pointing +X: +ry flaps DOWN, -ry flaps UP;
#                                    for Wing_R pointing -X: +ry flaps UP, -ry flaps DOWN)
#     +rz = yaw face toward LEFT (+X),  -rz = yaw face toward RIGHT (-X)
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
            # Ensure invertible
            if abs(m_rest.determinant()) < 1e-8:
                m_rest = Matrix.Identity(3)
            self.bones[pb.name] = (pb, m_rest, m_rest.inverted())

    def has(self, name):
        return name in self.bones

    def reset_all(self):
        for pb, _, _ in self.bones.values():
            pb.rotation_quaternion = Quaternion((1.0, 0.0, 0.0, 0.0))
            pb.location = Vector((0.0, 0.0, 0.0))
            pb.scale = Vector((1.0, 1.0, 1.0))


def world_to_local_quat(rig, name, rx=0.0, ry=0.0, rz=0.0):
    _, m_rest, m_inv = rig.bones[name]
    r_w = Euler((math.radians(rx), math.radians(ry), math.radians(rz)), "XYZ").to_matrix()
    r_l = m_inv @ r_w @ m_rest
    return r_l.to_quaternion().normalized()


def world_to_local_vec(rig, name, dx=0.0, dy=0.0, dz=0.0):
    _, _, m_inv = rig.bones[name]
    return m_inv @ Vector((dx, dy, dz))


def quat_from_world_axis_angle(rig, name, axis, angle_deg):
    _, m_rest, m_inv = rig.bones[name]
    r_w = Matrix.Rotation(math.radians(angle_deg), 3, Vector(axis).normalized())
    r_l = m_inv @ r_w @ m_rest
    return r_l.to_quaternion().normalized()


def bake_action(rig, clip_name, n_frames, pose_fn, lock_end_zero=True, world_spin_bones=None):
    """
    Create and bake a clean Blender Action named `clip_name` on frames [1 .. n_frames + 1] @ 30fps.
    `pose_fn(u)` returns dict: bone_name -> (rx, ry, rz) or (rx, ry, rz, dx, dy, dz) or dict
      {"rot": (rx,ry,rz), "loc": (dx,dy,dz), "quat_w": Quaternion_in_world_space}.
    `world_spin_bones`: set of bone names that may do >=180 deg continuous rotation (do NOT force sign match to f0!).
    """
    world_spin_bones = world_spin_bones or set()
    act = bpy.data.actions.new(name=clip_name)
    act.use_fake_user = True
    arm = rig.arm
    if not arm.animation_data:
        arm.animation_data_create()
    arm.animation_data.action = act

    bone_names = list(rig.bones.keys())
    # Pre-create fcurves for location & rotation_quaternion on ALL bones for deterministic clean export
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
                if isinstance(val, dict):
                    if "quat_w" in val:
                        _, m_rest, m_inv = rig.bones[bn]
                        r_w = val["quat_w"].to_matrix()
                        quat = (m_inv @ r_w @ m_rest).to_quaternion().normalized()
                    elif "rot" in val:
                        rx, ry, rz = val["rot"]
                        quat = world_to_local_quat(rig, bn, rx, ry, rz)
                    if "loc" in val:
                        dx, dy, dz = val["loc"]
                        loc = world_to_local_vec(rig, bn, dx, dy, dz)
                elif len(val) == 3:
                    quat = world_to_local_quat(rig, bn, val[0], val[1], val[2])
                elif len(val) == 6:
                    quat = world_to_local_quat(rig, bn, val[0], val[1], val[2])
                    loc = world_to_local_vec(rig, bn, val[3], val[4], val[5])

            # Ensure exact seam closure at end of looping/returning clips
            if lock_end_zero and s == n_frames and bn in first_q:
                if bn not in world_spin_bones:
                    quat = first_q[bn].copy()
                else:
                    # Keep hemisphere continuous with previous frame while representing exact same orientation
                    if quat.dot(prev_q[bn]) < 0.0:
                        quat = -quat
                loc = first_l[bn].copy()
            elif bn in prev_q:
                if quat.dot(prev_q[bn]) < 0.0:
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
# 1. monster_olho_cosmico (3 bones: Root, CoreEye, OuterRing) — Floater
# ---------------------------------------------------------------------------
def build_olho_cosmico(rig):
    clips = []

    def idle(u):
        # Smooth continuous 360-deg gyroscopic OuterRing spin around face normal (world Y) + subtle precession
        spin_y = 360.0 * u
        q_spin = Quaternion((0.0, 1.0, 0.0), math.radians(spin_y))
        q_prec = Euler((math.radians(9.0 * wave_sin(u, 2.0)), 0.0, math.radians(7.0 * wave_cos(u, 1.0))), "XYZ").to_quaternion()
        q_ring = (q_prec @ q_spin).normalized()

        # Organic saccadic eye scan (discrete glance holds blended smoothly!)
        eye_yaw = 14.0 * wave_sin(u, 1.0) + 6.0 * wave_sin(u, 3.0, 0.12)
        eye_pitch = 9.0 * wave_sin(u, 2.0, 0.25) + 4.0 * wave_sin(u, 5.0, 0.08)
        eye_roll = 5.0 * wave_sin(u, 1.0, 0.5)

        # Gentle cosmic levitation figure-8
        dz = 0.10 * wave_sin(u, 2.0)
        dx = 0.04 * wave_sin(u, 1.0)
        dy = 0.03 * wave_cos(u, 2.0)
        return {
            "Root": (3.5 * wave_sin(u, 2.0), 4.0 * wave_sin(u, 1.0), 5.0 * wave_sin(u, 1.0, 0.25), dx, dy, dz),
            "CoreEye": (eye_pitch, eye_roll, eye_yaw),
            "OuterRing": {"quat_w": q_ring},
        }

    def walk(u):
        # Forward-pitched glide + faster OuterRing gyro (full 360 deg per 30f!)
        q_spin = Quaternion((0.0, 1.0, 0.0), math.radians(360.0 * u))
        q_prec = Euler((math.radians(12.0 + 6.0 * wave_sin(u, 2.0)), 0.0, math.radians(5.0 * wave_sin(u, 1.0))), "XYZ").to_quaternion()
        q_ring = (q_prec @ q_spin).normalized()
        return {
            "Root": (12.0 + 3.5 * wave_sin(u, 1.0), 6.0 * wave_sin(u, 1.0), 4.0 * wave_cos(u, 1.0), 0.03 * wave_sin(u, 1.0), -0.05 * wave_sin(u, 1.0), 0.08 * wave_sin(u, 2.0)),
            "CoreEye": (-6.0 + 4.0 * wave_sin(u, 2.0), 0.0, 6.0 * wave_sin(u, 1.0)),
            "OuterRing": {"quat_w": q_ring},
        }

    def attack(u):
        # Pullback focus -> energy surge forward -> smooth return
        pull = seg_pulse(u, 0.0, 0.28, 0.48)
        surge = seg_pulse(u, 0.34, 0.56, 0.88)
        settle = seg_pulse(u, 0.72, 0.86, 1.0)
        spin = 360.0 * smooth01(u)
        q_spin = Quaternion((0.0, 1.0, 0.0), math.radians(spin))
        q_tilt = Euler((math.radians(-18.0 * pull + 24.0 * surge), 0.0, 0.0), "XYZ").to_quaternion()
        return {
            "Root": (-16.0 * pull + 20.0 * surge - 4.0 * settle, 4.0 * surge * wave_sin(u, 6.0), 0.0,
                     0.0, 0.22 * pull - 0.36 * surge, 0.14 * pull - 0.06 * surge),
            "CoreEye": (-12.0 * pull + 14.0 * surge, 8.0 * wave_sin(u, 4.0) * tri_env(u), 0.0),
            "OuterRing": {"quat_w": (q_tilt @ q_spin).normalized()},
        }

    def skill(u):
        # SolarBeam: levitate & rapidly spin up OuterRing -> lock rigidly during beam -> recoil & settle
        rise = seg_hold(u, 0.0, 0.30, 0.72, 1.0)
        lock = seg_hold(u, 0.30, 0.36, 0.70, 0.78)
        recoil = seg_pulse(u, 0.36, 0.50, 0.74)
        tremor = wave_sin(u, 14.0) * lock
        # Fast spin-up (2 full turns before lock, rigid hold during beam, 1 unwind turn)
        if u < 0.32:
            spin = 720.0 * smoother01(u / 0.32)
        elif u <= 0.72:
            spin = 720.0 + 3.0 * tremor
        else:
            spin = 720.0 + 360.0 * smoother01((u - 0.72) / 0.28)
        q_spin = Quaternion((0.0, 1.0, 0.0), math.radians(spin))
        q_tilt = Euler((math.radians(-12.0 * rise + 18.0 * recoil), 0.0, math.radians(10.0 * wave_sin(u, 4.0) * (rise - lock))), "XYZ").to_quaternion()
        return {
            "Root": (-10.0 * rise + 14.0 * recoil, 3.0 * tremor, 4.0 * wave_sin(u, 2.0) * (1.0 - lock) * tri_env(u),
                     0.0, 0.14 * recoil, 0.36 * rise),
            "CoreEye": (10.0 * recoil + 4.0 * tremor, 0.0, 6.0 * wave_sin(u, 5.0) * (1.0 - lock) * tri_env(u)),
            "OuterRing": {"quat_w": (q_tilt @ q_spin).normalized()},
        }

    def hit(u):
        # Shudder + gyro wobble -> exact return
        env = seg_pulse(u, 0.0, 0.22, 1.0)
        wob = wave_sin(u, 3.5) * (1.0 - smooth01(u))
        return {
            "Root": (-22.0 * env + 8.0 * wob, 16.0 * wob, -14.0 * env, 0.06 * wob, 0.20 * env, 0.06 * env),
            "CoreEye": (18.0 * wob, -20.0 * env, 24.0 * wob),
            "OuterRing": (-26.0 * env + 14.0 * wob, 34.0 * env + 22.0 * wob, -18.0 * wob),
        }

    def death(u):
        # Power-down tilt, OuterRing stalls & collapses to ground with body!
        fall = bounce_settle(u, 0.72, 1.0, 0.08)
        twitch = math.sin(u * TAU * 4.0) * (1.0 - seg_to(u, 0.25, 0.65)) * seg_to(u, 0.0, 0.12)
        ring_spin = 180.0 * (1.0 - (1.0 - clamp01(u / 0.76)) ** 2)
        q_ring_spin = Quaternion((0.0, 1.0, 0.0), math.radians(ring_spin))
        q_ring_drop = Euler((math.radians(78.0 * fall + 12.0 * twitch), math.radians(28.0 * fall), math.radians(-18.0 * fall)), "XYZ").to_quaternion()
        return {
            "Root": (68.0 * fall + 10.0 * twitch, 24.0 * fall, 16.0 * fall,
                     0.0, 0.18 * fall, -0.68 * fall + 0.08 * twitch),
            "CoreEye": (-38.0 * fall + 14.0 * twitch, 22.0 * fall, -28.0 * fall),
            "OuterRing": {"quat_w": (q_ring_drop @ q_ring_spin).normalized(),
                          "loc": (0.0, 0.06 * fall, -0.14 * fall)},
        }

    clips.append(bake_action(rig, "idle", 96, idle, True, {"OuterRing"}))
    clips.append(bake_action(rig, "walk", 30, walk, True, {"OuterRing"}))
    clips.append(bake_action(rig, "attack", 30, attack, True, {"OuterRing"}))
    clips.append(bake_action(rig, "skill", 44, skill, True, {"OuterRing"}))
    clips.append(bake_action(rig, "hit", 18, hit, True))
    clips.append(bake_action(rig, "death", 48, death, False, {"OuterRing"}))
    return clips


# ---------------------------------------------------------------------------
# 2. boss_colosso_subterraneo (11 bones: Hips, Spine, Chest, Neck, Head, UpperLeg/LowerLeg/Foot.L/R)
# ---------------------------------------------------------------------------
def build_colosso_subterraneo(rig):
    clips = []

    def idle(u):
        # Grounded heavy breathing colossus, hunched shoulders, vigilant head scan, ZERO Hips.z lift!
        br = wave_sin(u, 2.0)
        sway = wave_sin(u, 1.0)
        scan = wave_sin(u, 1.0, 0.18) + 0.35 * wave_sin(u, 2.0, 0.05)
        return {
            "Hips": (2.5 * br, 2.8 * sway, 3.0 * sway, 0.0, 0.0, 0.0),
            "Spine": (6.0 + 4.5 * br, -2.5 * sway, 3.5 * sway),
            "Chest": (7.0 + 5.5 * br, -2.0 * sway, -4.5 * sway + 4.0 * wave_sin(u, 1.0, 0.3)),
            "Neck": (-4.0 - 2.5 * br, 0.0, 8.0 * scan),
            "Head": (-5.0 - 3.0 * br, 3.5 * wave_sin(u, 1.0, 0.4), 14.0 * scan),
            "UpperLeg.L": (-4.0, -2.0 * sway, 2.0),
            "LowerLeg.L": (6.0, 0.0, 0.0),
            "Foot.L": (-2.0, 2.0 * sway, 0.0),
            "UpperLeg.R": (-4.0, -2.0 * sway, -2.0),
            "LowerLeg.R": (6.0, 0.0, 0.0),
            "Foot.R": (-2.0, 2.0 * sway, 0.0),
        }

    def walk(u):
        # Heavy stomping gait (36f)
        ph = wave_sin(u, 1.0)
        ph_l = math.sin(TAU * u)
        ph_r = -ph_l
        lift_l = max(0.0, ph_l)
        lift_r = max(0.0, ph_r)
        stomp = -0.045 * abs(math.cos(TAU * u))
        return {
            "Hips": (6.0 + 3.5 * abs(ph), 5.0 * ph, -6.5 * ph, 0.03 * ph, 0.0, stomp),
            "Spine": (5.0 + 2.5 * abs(ph), -4.5 * ph, 8.5 * ph),
            "Chest": (4.0, -3.0 * ph, 10.0 * ph),
            "Neck": (-4.0, 2.0 * ph, -5.0 * ph),
            "Head": (-4.0 + 2.0 * abs(ph), 0.0, -6.0 * ph),
            "UpperLeg.L": (-26.0 * ph_l - 8.0 * lift_l, 0.0, 0.0),
            "LowerLeg.L": (34.0 * lift_l + 6.0, 0.0, 0.0),
            "Foot.L": (12.0 * ph_l - 10.0 * lift_l, 0.0, 0.0),
            "UpperLeg.R": (-26.0 * ph_r - 8.0 * lift_r, 0.0, 0.0),
            "LowerLeg.R": (34.0 * lift_r + 6.0, 0.0, 0.0),
            "Foot.R": (12.0 * ph_r - 10.0 * lift_r, 0.0, 0.0),
        }

    def attack(u):
        # Windup rear-back -> crushing slam forward -> heavy recovery
        wind = seg_pulse(u, 0.0, 0.36, 0.56)
        slam = seg_pulse(u, 0.38, 0.56, 0.90)
        return {
            "Hips": (-12.0 * wind + 16.0 * slam, -5.0 * wind + 6.0 * slam, -18.0 * wind + 22.0 * slam,
                     0.0, 0.16 * wind - 0.24 * slam, -0.06 * slam),
            "Spine": (-16.0 * wind + 24.0 * slam, 0.0, -14.0 * wind + 18.0 * slam),
            "Chest": (-14.0 * wind + 26.0 * slam, -8.0 * wind + 10.0 * slam, -16.0 * wind + 20.0 * slam),
            "Neck": (-8.0 * wind + 14.0 * slam, 0.0, 8.0 * wind - 10.0 * slam),
            "Head": (-10.0 * wind + 18.0 * slam, 0.0, 12.0 * wind - 14.0 * slam),
            "UpperLeg.L": (-14.0 * wind - 22.0 * slam, 0.0, 0.0),
            "LowerLeg.L": (18.0 * wind + 26.0 * slam, 0.0, 0.0),
            "Foot.L": (-4.0 * wind - 4.0 * slam, 0.0, 0.0),
            "UpperLeg.R": (10.0 * wind + 12.0 * slam, 0.0, 0.0),
            "LowerLeg.R": (12.0 * wind + 14.0 * slam, 0.0, 0.0),
            "Foot.R": (-22.0 * wind - 26.0 * slam, 0.0, 0.0),
        }

    def skill(u):
        # Colossal seismic smash: deep crouch -> towering rear-up roar -> catastrophic ground slam -> tremor settle
        crouch = seg_pulse(u, 0.0, 0.18, 0.34)
        rear = seg_pulse(u, 0.22, 0.44, 0.60)
        slam = seg_pulse(u, 0.48, 0.64, 0.96)
        quake = wave_sin(u, 10.0) * seg_pulse(u, 0.60, 0.70, 0.88)
        return {
            "Hips": (18.0 * crouch - 22.0 * rear + 28.0 * slam, 3.0 * quake, 0.0,
                     0.0, 0.14 * rear - 0.22 * slam, -0.14 * crouch + 0.06 * rear - 0.18 * slam),
            "Spine": (18.0 * crouch - 22.0 * rear + 32.0 * slam, 0.0, 4.0 * quake),
            "Chest": (14.0 * crouch - 24.0 * rear + 34.0 * slam, 3.0 * quake, -4.0 * quake),
            "Neck": (-8.0 * rear + 18.0 * slam, 0.0, 0.0),
            "Head": (-18.0 * rear + 24.0 * slam, 4.0 * quake, 0.0),
            "UpperLeg.L": (-28.0 * crouch + 8.0 * rear - 34.0 * slam, 0.0, 0.0),
            "LowerLeg.L": (48.0 * crouch + 12.0 * rear + 48.0 * slam, 0.0, 0.0),
            "Foot.L": (-20.0 * crouch - 20.0 * rear - 14.0 * slam, 0.0, 0.0),
            "UpperLeg.R": (-28.0 * crouch + 8.0 * rear - 34.0 * slam, 0.0, 0.0),
            "LowerLeg.R": (48.0 * crouch + 12.0 * rear + 48.0 * slam, 0.0, 0.0),
            "Foot.R": (-20.0 * crouch - 20.0 * rear - 14.0 * slam, 0.0, 0.0),
        }

    def hit(u):
        # Heavy stagger backward -> exact recovery
        env = seg_pulse(u, 0.0, 0.26, 1.0)
        sh = wave_sin(u, 3.0) * (1.0 - smooth01(u))
        return {
            "Hips": (-12.0 * env, 7.0 * sh, -10.0 * env, 0.0, 0.14 * env, -0.04 * env),
            "Spine": (-16.0 * env, -5.0 * sh, -10.0 * env),
            "Chest": (-14.0 * env, 6.0 * sh, 8.0 * env),
            "Neck": (-12.0 * env, 0.0, 8.0 * sh),
            "Head": (-16.0 * env, 8.0 * sh, -10.0 * env),
            "UpperLeg.L": (10.0 * env, 0.0, 0.0),
            "LowerLeg.L": (14.0 * env, 0.0, 0.0),
            "Foot.L": (-16.0 * env, 0.0, 0.0),
            "UpperLeg.R": (-14.0 * env, 0.0, 0.0),
            "LowerLeg.R": (20.0 * env, 0.0, 0.0),
            "Foot.R": (-6.0 * env, 0.0, 0.0),
        }

    def death(u):
        # Crumbling knees-first collapse to ground (54f)!
        kneel = seg_to(u, 0.0, 0.42)
        slump = bounce_settle(clamp01((u - 0.30) / 0.70), 0.62, 1.0, 0.06)
        recoil = seg_pulse(u, 0.0, 0.14, 0.28)
        return {
            "Hips": (-10.0 * recoil + 18.0 * kneel + 48.0 * slump, 10.0 * slump, -8.0 * slump,
                     0.0, 0.12 * recoil - 0.22 * slump, -0.28 * kneel - 0.30 * slump),
            "Spine": (-12.0 * recoil + 18.0 * kneel + 24.0 * slump, 8.0 * slump, 6.0 * slump),
            "Chest": (-10.0 * recoil + 22.0 * kneel + 28.0 * slump, -6.0 * slump, -10.0 * slump),
            "Neck": (-14.0 * recoil + 22.0 * slump, 0.0, 12.0 * slump),
            "Head": (-18.0 * recoil + 30.0 * slump, 12.0 * slump, 16.0 * slump),
            "UpperLeg.L": (-48.0 * kneel - 10.0 * slump, -8.0 * kneel, 10.0 * kneel),
            "LowerLeg.L": (86.0 * kneel + 14.0 * slump, 0.0, 0.0),
            "Foot.L": (24.0 * kneel + 10.0 * slump, 0.0, 0.0),
            "UpperLeg.R": (-54.0 * kneel - 14.0 * slump, 8.0 * kneel, -10.0 * kneel),
            "LowerLeg.R": (92.0 * kneel + 12.0 * slump, 0.0, 0.0),
            "Foot.R": (26.0 * kneel + 10.0 * slump, 0.0, 0.0),
        }

    clips.append(bake_action(rig, "idle", 120, idle, True))
    clips.append(bake_action(rig, "walk", 36, walk, True))
    clips.append(bake_action(rig, "attack", 34, attack, True))
    clips.append(bake_action(rig, "skill", 48, skill, True))
    clips.append(bake_action(rig, "hit", 18, hit, True))
    clips.append(bake_action(rig, "death", 54, death, False))
    return clips


# ---------------------------------------------------------------------------
# 3. monster_planta_carnivora (5 bones: Root, Stem, Head, Tendril_L, Tendril_R)
# ---------------------------------------------------------------------------
def build_planta_carnivora(rig):
    clips = []

    def idle(u):
        # Grounded sinuous stem sway + predatory head track + curling tendrils (ZERO Root.z lift!)
        s1 = wave_sin(u, 1.0)
        s2 = wave_sin(u, 2.0, 0.15)
        return {
            "Root": (2.5 * s2, 3.0 * s1, 4.0 * s1, 0.0, 0.0, 0.0),
            "Stem": (6.0 * s2, 10.0 * s1, 10.0 * wave_sin(u, 1.0, 0.25)),
            "Head": (-8.0 * s2 + 5.0 * wave_sin(u, 3.0), -6.0 * s1, 16.0 * wave_sin(u, 1.0, 0.1)),
            "Tendril_L": (14.0 * wave_sin(u, 2.0), -18.0 * wave_sin(u, 1.0, 0.2), 18.0 * wave_cos(u, 1.0)),
            "Tendril_R": (14.0 * wave_sin(u, 2.0, 0.5), 18.0 * wave_sin(u, 1.0, 0.2), -18.0 * wave_cos(u, 1.0)),
        }

    def walk(u):
        # Creeping sinuous root-crawl using ALL 5/5 bones (fix old mb=1 walk!)
        s = wave_sin(u, 1.0)
        c = wave_cos(u, 1.0)
        return {
            "Root": (8.0 + 4.0 * wave_sin(u, 2.0), 8.0 * s, 10.0 * s, 0.04 * s, 0.0, 0.0),
            "Stem": (12.0 + 6.0 * wave_cos(u, 2.0), -14.0 * s, -12.0 * s),
            "Head": (-10.0 + 6.0 * wave_sin(u, 2.0), 8.0 * s, 14.0 * c),
            "Tendril_L": (-28.0 * s - 10.0 * c, -18.0 * c, 28.0 * s),
            "Tendril_R": (28.0 * s - 10.0 * c, -18.0 * c, 28.0 * s),
        }

    def attack(u):
        # Coil back -> vicious snapping whip lunge -> rebound
        coil = seg_pulse(u, 0.0, 0.34, 0.54)
        snap = seg_pulse(u, 0.36, 0.54, 0.88)
        return {
            "Root": (-10.0 * coil + 14.0 * snap, 0.0, 0.0, 0.0, 0.14 * coil - 0.20 * snap, 0.0),
            "Stem": (-30.0 * coil + 44.0 * snap, 8.0 * wave_sin(u, 2.0) * tri_env(u), 0.0),
            "Head": (-22.0 * coil + 34.0 * snap, -10.0 * snap, 14.0 * wave_sin(u, 3.0) * snap),
            "Tendril_L": (30.0 * coil - 40.0 * snap, -28.0 * coil + 24.0 * snap, 26.0 * snap),
            "Tendril_R": (30.0 * coil - 40.0 * snap, 28.0 * coil - 24.0 * snap, -26.0 * snap),
        }

    def skill(u):
        # AcidLunge: compress & tremble charging acid -> explosive multi-whip spray -> settle
        charge = seg_pulse(u, 0.0, 0.38, 0.56)
        lunge = seg_pulse(u, 0.40, 0.58, 0.94)
        whip = wave_sin(u, 5.0) * lunge
        return {
            "Root": (-14.0 * charge + 18.0 * lunge, 6.0 * whip, 8.0 * whip, 0.0, 0.18 * charge - 0.26 * lunge, 0.0),
            "Stem": (-38.0 * charge + 50.0 * lunge, 14.0 * whip, 16.0 * whip),
            "Head": (-24.0 * charge + 28.0 * lunge, -12.0 * whip, 22.0 * wave_sin(u, 3.0) * lunge),
            "Tendril_L": (38.0 * charge - 46.0 * lunge, -36.0 * charge + 32.0 * lunge, 32.0 * whip),
            "Tendril_R": (38.0 * charge - 46.0 * lunge, 36.0 * charge - 32.0 * lunge, -32.0 * whip),
        }

    def hit(u):
        env = seg_pulse(u, 0.0, 0.24, 1.0)
        sh = wave_sin(u, 3.5) * (1.0 - smooth01(u))
        return {
            "Root": (-14.0 * env, 12.0 * sh, -10.0 * env, 0.0, 0.08 * env, 0.0),
            "Stem": (-28.0 * env + 10.0 * sh, -18.0 * sh, 12.0 * sh),
            "Head": (-24.0 * env, 20.0 * sh, -18.0 * sh),
            "Tendril_L": (-24.0 * env, -22.0 * env, 20.0 * sh),
            "Tendril_R": (-24.0 * env, 22.0 * env, -20.0 * sh),
        }

    def death(u):
        # Wilt gracefully to soil in heavy S-curve, tendrils collapse limp flat!
        recoil = seg_pulse(u, 0.0, 0.16, 0.30)
        wilt = bounce_settle(clamp01((u - 0.12) / 0.88), 0.72, 1.0, 0.06)
        return {
            "Root": (-10.0 * recoil + 36.0 * wilt, 26.0 * wilt, 12.0 * wilt, 0.0, 0.0, -0.10 * wilt),
            "Stem": (-22.0 * recoil + 48.0 * wilt, 28.0 * wilt, -16.0 * wilt),
            "Head": (-18.0 * recoil + 42.0 * wilt, -18.0 * wilt, 24.0 * wilt),
            "Tendril_L": (34.0 * wilt, 26.0 * wilt, 32.0 * wilt),
            "Tendril_R": (38.0 * wilt, -28.0 * wilt, -36.0 * wilt),
        }

    clips.append(bake_action(rig, "idle", 96, idle, True))
    clips.append(bake_action(rig, "walk", 32, walk, True))
    clips.append(bake_action(rig, "attack", 30, attack, True))
    clips.append(bake_action(rig, "skill", 44, skill, True))
    clips.append(bake_action(rig, "hit", 18, hit, True))
    clips.append(bake_action(rig, "death", 50, death, False))
    return clips


# ---------------------------------------------------------------------------
# Shared bipedal builder (cavaleiro_espectral, golem_cogumelo, juggernaut_blindado)
# All 3 have exact bones: Root, Spine, Head, Arm_L, Arm_R, Leg_L, Leg_R
# ---------------------------------------------------------------------------
def build_biped(rig, style="knight"):
    clips = []
    if style == "knight":
        idle_f, walk_f, atk_f, skl_f, dth_f = 96, 32, 32, 44, 50
        br_amp, arm_sway, stride, arm_swing = 3.5, 9.0, 26.0, 24.0
        heavy_lean = 4.0
    elif style == "golem":
        idle_f, walk_f, atk_f, skl_f, dth_f = 120, 36, 34, 48, 54
        br_amp, arm_sway, stride, arm_swing = 5.0, 11.0, 24.0, 26.0
        heavy_lean = 7.0
    else:  # juggernaut
        idle_f, walk_f, atk_f, skl_f, dth_f = 120, 36, 36, 48, 56
        br_amp, arm_sway, stride, arm_swing = 4.5, 8.5, 22.0, 22.0
        heavy_lean = 6.0

    def idle(u):
        br = wave_sin(u, 2.0)
        sw = wave_sin(u, 1.0)
        # ZERO Root.z lift! ALL 7 bones breathe / sway / scan (no frozen arms!)
        return {
            "Root": (2.0 * br, 2.6 * sw, 3.0 * sw, 0.0, 0.0, 0.0),
            "Spine": (heavy_lean + br_amp * br, -2.5 * sw, 4.5 * sw),
            "Head": (-heavy_lean * 0.6 - 2.8 * br, 3.0 * wave_sin(u, 1.0, 0.3), 12.0 * wave_sin(u, 1.0, 0.15)),
            "Arm_L": (-6.0 + arm_sway * wave_sin(u, 2.0, 0.12), -6.0 - 4.5 * br, -5.0 * sw),
            "Arm_R": (-10.0 - arm_sway * wave_sin(u, 2.0, 0.12), 6.0 + 4.5 * br, -5.0 * sw),
            "Leg_L": (-2.5 * br, -2.0 * sw, 2.0),
            "Leg_R": (-2.5 * br, -2.0 * sw, -2.0),
        }

    def walk(u):
        p = wave_sin(u, 1.0)
        c = wave_cos(u, 1.0)
        dip = -0.04 * abs(c) if style != "knight" else -0.025 * abs(c)
        return {
            "Root": (heavy_lean + 3.0 * abs(p), 4.5 * p, -6.5 * p, 0.03 * p, 0.0, dip),
            "Spine": (5.0 + 2.5 * abs(p), -4.0 * p, 11.0 * p),
            "Head": (-4.0, 2.5 * p, -6.0 * p),
            "Arm_L": (arm_swing * p, -6.0, 0.0),
            "Arm_R": (-arm_swing * p, 6.0, 0.0),
            "Leg_L": (-stride * p, 0.0, 0.0),
            "Leg_R": (stride * p, 0.0, 0.0),
        }

    def attack(u):
        wind = seg_pulse(u, 0.0, 0.36, 0.56)
        strike = seg_pulse(u, 0.38, 0.56, 0.90)
        if style == "knight":
            # Diagonal spectral sword cleave with Arm_R, counterbalance Arm_L
            return {
                "Root": (-10.0 * wind + 14.0 * strike, -6.0 * wind + 8.0 * strike, -22.0 * wind + 28.0 * strike,
                         0.0, 0.16 * wind - 0.24 * strike, -0.04 * strike),
                "Spine": (-12.0 * wind + 20.0 * strike, -8.0 * wind + 10.0 * strike, -20.0 * wind + 28.0 * strike),
                "Head": (-8.0 * wind + 12.0 * strike, 0.0, 14.0 * wind - 16.0 * strike),
                "Arm_R": (-88.0 * wind + 52.0 * strike, 26.0 * wind - 22.0 * strike, -28.0 * wind + 36.0 * strike),
                "Arm_L": (28.0 * wind - 22.0 * strike, -18.0 * wind + 14.0 * strike, 0.0),
                "Leg_L": (-14.0 * wind - 18.0 * strike, 0.0, 0.0),
                "Leg_R": (14.0 * wind + 16.0 * strike, 0.0, 0.0),
            }
        else:
            # Heavy crushing fist / hammer slam
            return {
                "Root": (-12.0 * wind + 18.0 * strike, -4.0 * wind + 6.0 * strike, -16.0 * wind + 20.0 * strike,
                         0.0, 0.18 * wind - 0.28 * strike, -0.08 * strike),
                "Spine": (-16.0 * wind + 28.0 * strike, 0.0, -14.0 * wind + 20.0 * strike),
                "Head": (-10.0 * wind + 16.0 * strike, 0.0, 10.0 * wind - 12.0 * strike),
                "Arm_R": (-98.0 * wind + 64.0 * strike, 18.0 * wind - 12.0 * strike, 0.0),
                "Arm_L": (-34.0 * wind + 26.0 * strike, -22.0 * wind + 16.0 * strike, 0.0),
                "Leg_L": (-16.0 * wind - 20.0 * strike, 0.0, 0.0),
                "Leg_R": (12.0 * wind + 14.0 * strike, 0.0, 0.0),
            }

    def skill(u):
        if style == "knight":
            # VoidCleave: deep torsion coil -> dash horizontal/diagonal slash -> flourish settle
            coil = seg_pulse(u, 0.0, 0.38, 0.56)
            slash = seg_pulse(u, 0.42, 0.60, 0.94)
            return {
                "Root": (-10.0 * coil + 16.0 * slash, -12.0 * coil + 14.0 * slash, -36.0 * coil + 44.0 * slash,
                         -0.10 * coil + 0.12 * slash, 0.20 * coil - 0.34 * slash, 0.06 * coil - 0.08 * slash),
                "Spine": (-14.0 * coil + 22.0 * slash, -10.0 * coil + 12.0 * slash, -28.0 * coil + 38.0 * slash),
                "Head": (-6.0 * coil + 12.0 * slash, 0.0, 20.0 * coil - 26.0 * slash),
                "Arm_R": (-104.0 * coil + 58.0 * slash, 38.0 * coil - 34.0 * slash, -36.0 * coil + 52.0 * slash),
                "Arm_L": (-52.0 * coil + 38.0 * slash, -28.0 * coil + 22.0 * slash, 22.0 * coil - 20.0 * slash),
                "Leg_L": (-22.0 * coil - 24.0 * slash, 0.0, 0.0),
                "Leg_R": (18.0 * coil + 20.0 * slash, 0.0, 0.0),
            }
        else:
            # Colossal double-hand seismic slam!
            crouch = seg_pulse(u, 0.0, 0.18, 0.34)
            raise_up = seg_pulse(u, 0.24, 0.46, 0.62)
            slam = seg_pulse(u, 0.48, 0.64, 0.95)
            quake = wave_sin(u, 9.0) * seg_pulse(u, 0.60, 0.68, 0.88)
            return {
                "Root": (14.0 * crouch - 16.0 * raise_up + 26.0 * slam, 3.0 * quake, 0.0,
                         0.0, 0.10 * raise_up - 0.26 * slam, -0.14 * crouch + 0.08 * raise_up - 0.20 * slam),
                "Spine": (18.0 * crouch - 20.0 * raise_up + 34.0 * slam, 0.0, 4.0 * quake),
                "Head": (-12.0 * raise_up + 22.0 * slam, 4.0 * quake, 0.0),
                "Arm_L": (16.0 * crouch - 118.0 * raise_up + 68.0 * slam, -18.0 * raise_up + 12.0 * slam, 0.0),
                "Arm_R": (16.0 * crouch - 118.0 * raise_up + 68.0 * slam, 18.0 * raise_up - 12.0 * slam, 0.0),
                "Leg_L": (-20.0 * crouch - 22.0 * slam, 0.0, 0.0),
                "Leg_R": (-20.0 * crouch - 22.0 * slam, 0.0, 0.0),
            }

    def hit(u):
        env = seg_pulse(u, 0.0, 0.24, 1.0)
        sh = wave_sin(u, 3.0) * (1.0 - smooth01(u))
        return {
            "Root": (-12.0 * env, 8.0 * sh, -10.0 * env, 0.0, 0.12 * env, -0.04 * env),
            "Spine": (-18.0 * env, -6.0 * sh, -10.0 * env),
            "Head": (-20.0 * env, 10.0 * sh, 14.0 * sh),
            "Arm_L": (-24.0 * env, -20.0 * env, 0.0),
            "Arm_R": (-20.0 * env, 22.0 * env, 0.0),
            "Leg_L": (10.0 * env, 0.0, 0.0),
            "Leg_R": (-14.0 * env, 0.0, 0.0),
        }

    def death(u):
        # Dramatic weighted knees-buckle -> arms crash -> torso collapse to ground!
        recoil = seg_pulse(u, 0.0, 0.16, 0.30)
        drop = seg_to(u, 0.10, 0.48)
        fall = bounce_settle(clamp01((u - 0.26) / 0.74), 0.66, 1.0, 0.07)
        root_drop = -0.34 * drop - (0.34 if style != "knight" else 0.30) * fall
        return {
            "Root": (-12.0 * recoil + 18.0 * drop + 52.0 * fall, 14.0 * fall, -12.0 * fall,
                     0.0, 0.12 * recoil - 0.20 * fall, root_drop),
            "Spine": (-14.0 * recoil + 16.0 * drop + 22.0 * fall, 10.0 * fall, 14.0 * fall),
            "Head": (-20.0 * recoil + 30.0 * fall, 18.0 * fall, -20.0 * fall),
            "Arm_L": (-28.0 * recoil + 48.0 * fall, -42.0 * fall, -24.0 * fall),
            "Arm_R": (-34.0 * recoil + 62.0 * fall, 46.0 * fall, 20.0 * fall),
            "Leg_L": (-46.0 * drop - 18.0 * fall, -12.0 * drop, 14.0 * fall),
            "Leg_R": (-32.0 * drop + 18.0 * fall, 14.0 * drop, -12.0 * fall),
        }

    clips.append(bake_action(rig, "idle", idle_f, idle, True))
    clips.append(bake_action(rig, "walk", walk_f, walk, True))
    clips.append(bake_action(rig, "attack", atk_f, attack, True))
    clips.append(bake_action(rig, "skill", skl_f, skill, True))
    clips.append(bake_action(rig, "hit", 18, hit, True))
    clips.append(bake_action(rig, "death", dth_f, death, False))
    return clips


# ---------------------------------------------------------------------------
# 4. monster_sapo_automato (7 bones: Root, Spine, Head, FrontLeg_L/R, HindLeg_L/R)
# ---------------------------------------------------------------------------
def build_sapo_automato(rig):
    clips = []

    def idle(u):
        # Grounded automaton throat/belly breathing + subtle head scans + slight frontleg twitch (ZERO Root.z lift!)
        br = wave_sin(u, 3.0)
        sw = wave_sin(u, 1.0)
        return {
            "Root": (2.0 * br, 2.5 * sw, 3.0 * sw, 0.0, 0.0, 0.0),
            "Spine": (5.5 * br, -2.5 * sw, 3.0 * sw),
            "Head": (-6.0 * br + 3.0 * wave_sin(u, 2.0, 0.25), 3.0 * sw, 10.0 * wave_sin(u, 1.0, 0.15)),
            "FrontLeg_L": (-4.5 * br, -5.0 * br, 0.0),
            "FrontLeg_R": (-4.5 * br, 5.0 * br, 0.0),
            "HindLeg_L": (4.0 * br, -4.0 * sw, 0.0),
            "HindLeg_R": (4.0 * br, -4.0 * sw, 0.0),
        }

    def walk(u):
        # True frog hop cycle (30f): crouch -> spring leap -> airborne tuck -> landing absorb!
        crouch = seg_pulse(u, 0.0, 0.16, 0.30) + seg_pulse(u, 0.72, 0.86, 1.0) * 0.7
        air = seg_pulse(u, 0.22, 0.50, 0.78)
        pitch = 16.0 * crouch - 24.0 * seg_pulse(u, 0.22, 0.40, 0.62) + 18.0 * seg_pulse(u, 0.56, 0.72, 0.86)
        return {
            "Root": (pitch, 0.0, 0.0, 0.0, -0.06 * air, -0.08 * crouch + 0.34 * air),
            "Spine": (10.0 * crouch - 16.0 * air, 0.0, 0.0),
            "Head": (-8.0 * crouch - 12.0 * air, 0.0, 0.0),
            "FrontLeg_L": (-18.0 * crouch - 34.0 * air, -12.0 * air, 0.0),
            "FrontLeg_R": (-18.0 * crouch - 34.0 * air, 12.0 * air, 0.0),
            "HindLeg_L": (-26.0 * crouch + 48.0 * air, -10.0 * air, 0.0),
            "HindLeg_R": (-26.0 * crouch + 48.0 * air, 10.0 * air, 0.0),
        }

    def attack(u):
        crouch = seg_pulse(u, 0.0, 0.30, 0.48)
        lunge = seg_pulse(u, 0.32, 0.54, 0.88)
        return {
            "Root": (14.0 * crouch - 12.0 * lunge, 0.0, 0.0, 0.0, 0.12 * crouch - 0.30 * lunge, -0.08 * crouch + 0.18 * lunge),
            "Spine": (12.0 * crouch - 16.0 * lunge, 0.0, 0.0),
            "Head": (-14.0 * crouch + 24.0 * lunge, 0.0, 0.0),
            "FrontLeg_L": (16.0 * crouch - 46.0 * lunge, -14.0 * lunge, 0.0),
            "FrontLeg_R": (16.0 * crouch - 46.0 * lunge, 14.0 * lunge, 0.0),
            "HindLeg_L": (-28.0 * crouch + 42.0 * lunge, 0.0, 0.0),
            "HindLeg_R": (-28.0 * crouch + 42.0 * lunge, 0.0, 0.0),
        }

    def skill(u):
        # HopShockwave: deep crouch -> high leap -> thunderous belly/frontleg shockwave slam!
        crouch = seg_pulse(u, 0.0, 0.22, 0.36)
        leap = seg_pulse(u, 0.26, 0.48, 0.68)
        slam = seg_pulse(u, 0.58, 0.72, 0.96)
        return {
            "Root": (18.0 * crouch - 24.0 * leap + 20.0 * slam, 0.0, 0.0,
                     0.0, 0.12 * crouch - 0.22 * leap - 0.10 * slam, -0.14 * crouch + 0.58 * leap - 0.12 * slam),
            "Spine": (16.0 * crouch - 22.0 * leap + 22.0 * slam, 0.0, 0.0),
            "Head": (-14.0 * crouch - 16.0 * leap + 20.0 * slam, 0.0, 0.0),
            "FrontLeg_L": (-14.0 * crouch - 44.0 * leap + 24.0 * slam, -18.0 * leap, 0.0),
            "FrontLeg_R": (-14.0 * crouch - 44.0 * leap + 24.0 * slam, 18.0 * leap, 0.0),
            "HindLeg_L": (-34.0 * crouch + 56.0 * leap - 28.0 * slam, -14.0 * slam, 0.0),
            "HindLeg_R": (-34.0 * crouch + 56.0 * leap - 28.0 * slam, 14.0 * slam, 0.0),
        }

    def hit(u):
        env = seg_pulse(u, 0.0, 0.24, 1.0)
        sh = wave_sin(u, 3.5) * (1.0 - smooth01(u))
        return {
            "Root": (-18.0 * env, 12.0 * sh, -10.0 * env, 0.0, 0.10 * env, 0.06 * env),
            "Spine": (-16.0 * env, -8.0 * sh, 8.0 * sh),
            "Head": (-22.0 * env, 10.0 * sh, -12.0 * sh),
            "FrontLeg_L": (-26.0 * env, -16.0 * env, 0.0),
            "FrontLeg_R": (-26.0 * env, 16.0 * env, 0.0),
            "HindLeg_L": (16.0 * env, -10.0 * env, 0.0),
            "HindLeg_R": (16.0 * env, 10.0 * env, 0.0),
        }

    def death(u):
        # Mechanical glitch shudder -> legs splay flat outward -> belly slam collapse
        glitch = wave_sin(u, 6.0) * seg_pulse(u, 0.0, 0.18, 0.42)
        fall = bounce_settle(clamp01((u - 0.18) / 0.82), 0.68, 1.0, 0.08)
        return {
            "Root": (18.0 * fall + 10.0 * glitch, 22.0 * fall + 10.0 * glitch, 14.0 * fall,
                     0.0, 0.08 * fall, -0.18 * fall),
            "Spine": (24.0 * fall, -12.0 * fall, -10.0 * fall),
            "Head": (32.0 * fall + 14.0 * glitch, 14.0 * fall, -16.0 * fall),
            "FrontLeg_L": (34.0 * fall, -42.0 * fall, 18.0 * fall),
            "FrontLeg_R": (34.0 * fall, 42.0 * fall, -18.0 * fall),
            "HindLeg_L": (28.0 * fall, -48.0 * fall, -20.0 * fall),
            "HindLeg_R": (28.0 * fall, 48.0 * fall, 20.0 * fall),
        }

    clips.append(bake_action(rig, "idle", 96, idle, True))
    clips.append(bake_action(rig, "walk", 30, walk, True))
    clips.append(bake_action(rig, "attack", 30, attack, True))
    clips.append(bake_action(rig, "skill", 46, skill, True))
    clips.append(bake_action(rig, "hit", 18, hit, True))
    clips.append(bake_action(rig, "death", 48, death, False))
    return clips


# ---------------------------------------------------------------------------
# 5. monster_escorpiao_cristal (8 bones: Root, Claw_L/R, Tail1, Tail2, Stinger, Legs_L/R)
# ---------------------------------------------------------------------------
def build_escorpiao_cristal(rig):
    clips = []

    def idle(u):
        # Grounded menacing idle: alternating snapping claws + sinuous swaying prism stinger (ZERO Root.z lift!)
        s1 = wave_sin(u, 1.0)
        s2 = wave_sin(u, 2.0)
        snap_l = seg_pulse(u, 0.14, 0.24, 0.36)
        snap_r = seg_pulse(u, 0.62, 0.72, 0.84)
        return {
            "Root": (2.5 * s2, 2.5 * s1, 4.0 * s1, 0.0, 0.0, 0.0),
            "Claw_L": (-10.0 * snap_l + 6.0 * s2, -8.0 * s1, 14.0 * snap_l - 8.0 * s1),
            "Claw_R": (-10.0 * snap_r + 6.0 * s2, 8.0 * s1, -14.0 * snap_r + 8.0 * s1),
            "Tail1": (8.0 * s2, 6.0 * s1, 12.0 * s1),
            "Tail2": (12.0 * wave_sin(u, 2.0, 0.2), -5.0 * s1, 10.0 * wave_sin(u, 1.0, 0.18)),
            "Stinger": (16.0 * wave_sin(u, 2.0, 0.35), 4.0 * s1, 8.0 * wave_sin(u, 1.0, 0.3)),
            "Legs_L": (3.0 * s2, -3.5 * s1, 0.0),
            "Legs_R": (3.0 * s2, -3.5 * s1, 0.0),
        }

    def walk(u):
        # Crisp alternating scuttle using ALL 8/8 bones!
        s = wave_sin(u, 2.0)
        c = wave_cos(u, 2.0)
        s1 = wave_sin(u, 1.0)
        return {
            "Root": (4.0 + 3.0 * abs(s), 4.5 * s1, 6.0 * s1, 0.025 * s1, 0.0, -0.02 * abs(c)),
            "Legs_L": (16.0 * s, -8.0 * max(0.0, c), 12.0 * s),
            "Legs_R": (-16.0 * s, 8.0 * max(0.0, -c), 12.0 * s),
            "Claw_L": (-8.0 * s1, -4.0, -10.0 * s1),
            "Claw_R": (8.0 * s1, 4.0, -10.0 * s1),
            "Tail1": (10.0 * abs(s), 5.0 * s1, 12.0 * s1),
            "Tail2": (12.0 * wave_sin(u, 2.0, 0.2), 0.0, -10.0 * s1),
            "Stinger": (14.0 * wave_sin(u, 2.0, 0.35), 0.0, 8.0 * s1),
        }

    def attack(u):
        # Snap claws forward + quick stinger jab!
        wind = seg_pulse(u, 0.0, 0.34, 0.54)
        jab = seg_pulse(u, 0.36, 0.54, 0.88)
        return {
            "Root": (-10.0 * wind + 14.0 * jab, 0.0, -10.0 * wind + 14.0 * jab, 0.0, 0.14 * wind - 0.24 * jab, 0.0),
            "Claw_L": (-16.0 * wind + 26.0 * jab, -12.0 * wind, -24.0 * wind + 28.0 * jab),
            "Claw_R": (-24.0 * wind + 32.0 * jab, 14.0 * wind, 28.0 * wind - 34.0 * jab),
            "Tail1": (-28.0 * wind + 44.0 * jab, 0.0, -10.0 * wind + 12.0 * jab),
            "Tail2": (-22.0 * wind + 40.0 * jab, 0.0, 0.0),
            "Stinger": (-18.0 * wind + 36.0 * jab, 0.0, 0.0),
            "Legs_L": (8.0 * wind - 12.0 * jab, 0.0, 0.0),
            "Legs_R": (8.0 * wind - 12.0 * jab, 0.0, 0.0),
        }

    def skill(u):
        # TailWhip: rear up coiling tail over back -> explosive overhead prismatic sting whip -> settle
        coil = seg_pulse(u, 0.0, 0.38, 0.56)
        whip = seg_pulse(u, 0.42, 0.58, 0.94)
        return {
            "Root": (-24.0 * coil + 24.0 * whip, 6.0 * wave_sin(u, 3.0) * whip, 0.0,
                     0.0, 0.16 * coil - 0.28 * whip, 0.10 * coil - 0.04 * whip),
            "Claw_L": (-26.0 * coil + 28.0 * whip, -20.0 * coil, -24.0 * coil + 30.0 * whip),
            "Claw_R": (-26.0 * coil + 28.0 * whip, 20.0 * coil, 24.0 * coil - 30.0 * whip),
            "Tail1": (-40.0 * coil + 62.0 * whip, 0.0, 14.0 * wave_sin(u, 2.0) * whip),
            "Tail2": (-34.0 * coil + 54.0 * whip, 0.0, 0.0),
            "Stinger": (-26.0 * coil + 48.0 * whip, 0.0, 0.0),
            "Legs_L": (14.0 * coil - 16.0 * whip, -12.0 * coil, 0.0),
            "Legs_R": (14.0 * coil - 16.0 * whip, 12.0 * coil, 0.0),
        }

    def hit(u):
        env = seg_pulse(u, 0.0, 0.24, 1.0)
        sh = wave_sin(u, 3.5) * (1.0 - smooth01(u))
        return {
            "Root": (-16.0 * env, 12.0 * sh, -10.0 * env, 0.0, 0.10 * env, 0.0),
            "Claw_L": (-18.0 * env, -14.0 * env, -14.0 * sh),
            "Claw_R": (-18.0 * env, 14.0 * env, 14.0 * sh),
            "Tail1": (-24.0 * env, 12.0 * sh, 16.0 * sh),
            "Tail2": (-20.0 * env, -10.0 * sh, -12.0 * sh),
            "Stinger": (-16.0 * env, 10.0 * sh, 0.0),
            "Legs_L": (10.0 * env, -8.0 * env, 0.0),
            "Legs_R": (10.0 * env, 8.0 * env, 0.0),
        }

    def death(u):
        # Dramatic arthropod death: spasm upward -> legs curl tightly under body -> tail uncoils & flops limp!
        spasm = seg_pulse(u, 0.0, 0.16, 0.34)
        fall = bounce_settle(clamp01((u - 0.14) / 0.86), 0.70, 1.0, 0.07)
        return {
            "Root": (-18.0 * spasm + 22.0 * fall, 32.0 * fall, 14.0 * fall, 0.0, 0.06 * spasm, -0.14 * fall),
            "Claw_L": (-24.0 * spasm + 30.0 * fall, 24.0 * fall, -32.0 * fall),
            "Claw_R": (-24.0 * spasm + 30.0 * fall, -24.0 * fall, 32.0 * fall),
            "Legs_L": (-18.0 * spasm + 38.0 * fall, 54.0 * fall, 0.0),
            "Legs_R": (-18.0 * spasm + 38.0 * fall, -54.0 * fall, 0.0),
            "Tail1": (-22.0 * spasm + 42.0 * fall, 28.0 * fall, 20.0 * fall),
            "Tail2": (-16.0 * spasm + 36.0 * fall, 24.0 * fall, 22.0 * fall),
            "Stinger": (-12.0 * spasm + 28.0 * fall, 18.0 * fall, 18.0 * fall),
        }

    clips.append(bake_action(rig, "idle", 96, idle, True))
    clips.append(bake_action(rig, "walk", 30, walk, True))
    clips.append(bake_action(rig, "attack", 32, attack, True))
    clips.append(bake_action(rig, "skill", 44, skill, True))
    clips.append(bake_action(rig, "hit", 18, hit, True))
    clips.append(bake_action(rig, "death", 50, death, False))
    return clips


# ---------------------------------------------------------------------------
# 6. monster_dragao_tres_cabecas (11 bones: Root, Chest, Neck_C/L/R, Head_C/L/R, Tail, Leg_L/R)
# ---------------------------------------------------------------------------
def build_dragao_tres_cabecas(rig):
    clips = []

    def idle(u):
        # Grounded General Hydra: 3 ASYNCHRONOUS breathing necks & heads + swaying tail + weight shift (ZERO Root.z lift!)
        br = wave_sin(u, 2.0)
        sw = wave_sin(u, 1.0)
        return {
            "Root": (2.0 * br, 2.5 * sw, 3.0 * sw, 0.0, 0.0, 0.0),
            "Chest": (4.5 * br, -2.5 * sw, 4.0 * sw),
            "Neck_C": (7.0 * wave_sin(u, 2.0, 0.0), 4.0 * wave_sin(u, 1.0, 0.1), 12.0 * wave_sin(u, 1.0, 0.0)),
            "Head_C": (-9.0 * wave_sin(u, 2.0, 0.12), -3.5 * wave_sin(u, 1.0, 0.25), 14.0 * wave_sin(u, 1.0, 0.15)),
            "Neck_L": (8.0 * wave_sin(u, 2.0, 0.33), -7.0 * wave_sin(u, 1.0, 0.35), 14.0 * wave_sin(u, 1.0, 0.30)),
            "Head_L": (-10.0 * wave_sin(u, 2.0, 0.45), 6.0 * wave_sin(u, 2.0, 0.2), 18.0 * wave_sin(u, 1.0, 0.42)),
            "Neck_R": (8.0 * wave_sin(u, 2.0, 0.67), 7.0 * wave_sin(u, 1.0, 0.65), -14.0 * wave_sin(u, 1.0, 0.60)),
            "Head_R": (-10.0 * wave_sin(u, 2.0, 0.78), -6.0 * wave_sin(u, 2.0, 0.55), -18.0 * wave_sin(u, 1.0, 0.72)),
            "Tail": (5.0 * br, 4.0 * sw, 18.0 * wave_sin(u, 1.0, 0.22)),
            "Leg_L": (-2.0 * br, -2.0 * sw, 0.0),
            "Leg_R": (-2.0 * br, -2.0 * sw, 0.0),
        }

    def walk(u):
        # Fix old mb=3 walk -> ALL 11/11 bones active in lumbering colossal hydra march!
        p = wave_sin(u, 1.0)
        c = wave_cos(u, 1.0)
        return {
            "Root": (5.0 + 3.0 * abs(p), 5.0 * p, -7.0 * p, 0.04 * p, 0.0, -0.05 * abs(c)),
            "Chest": (6.0 + 2.5 * abs(p), -4.5 * p, 9.0 * p),
            "Leg_L": (-24.0 * p, 0.0, 0.0),
            "Leg_R": (24.0 * p, 0.0, 0.0),
            "Neck_C": (6.0 * abs(c), -4.0 * p, -8.0 * p),
            "Head_C": (-6.0 * abs(c), 0.0, -6.0 * p),
            "Neck_L": (8.0 * wave_sin(u, 1.0, 0.25), -5.0 * p, 10.0 * c),
            "Head_L": (-8.0 * wave_sin(u, 1.0, 0.35), 0.0, 8.0 * c),
            "Neck_R": (-8.0 * wave_sin(u, 1.0, 0.25), 5.0 * p, 10.0 * c),
            "Head_R": (8.0 * wave_sin(u, 1.0, 0.35), 0.0, 8.0 * c),
            "Tail": (6.0 * abs(p), 4.0 * p, 22.0 * p),
        }

    def attack(u):
        # Staggered triple-head lunge bite!
        wind = seg_pulse(u, 0.0, 0.32, 0.52)
        bite_c = seg_pulse(u, 0.34, 0.52, 0.86)
        bite_l = seg_pulse(u, 0.28, 0.46, 0.78)
        bite_r = seg_pulse(u, 0.40, 0.58, 0.90)
        return {
            "Root": (-10.0 * wind + 14.0 * bite_c, 0.0, -10.0 * bite_l + 10.0 * bite_r, 0.0, 0.18 * wind - 0.30 * bite_c, 0.0),
            "Chest": (-14.0 * wind + 20.0 * bite_c, 0.0, 0.0),
            "Neck_C": (-28.0 * wind + 46.0 * bite_c, 0.0, 0.0),
            "Head_C": (-18.0 * wind + 30.0 * bite_c, 0.0, 0.0),
            "Neck_L": (-24.0 * wind + 42.0 * bite_l, 0.0, 14.0 * bite_l),
            "Head_L": (-16.0 * wind + 26.0 * bite_l, 0.0, -10.0 * bite_l),
            "Neck_R": (-24.0 * wind + 42.0 * bite_r, 0.0, -14.0 * bite_r),
            "Head_R": (-16.0 * wind + 26.0 * bite_r, 0.0, 10.0 * bite_r),
            "Tail": (12.0 * wind - 18.0 * bite_c, 0.0, 20.0 * wave_sin(u, 1.0) * tri_env(u)),
            "Leg_L": (-12.0 * wind - 12.0 * bite_c, 0.0, 0.0),
            "Leg_R": (10.0 * wind + 10.0 * bite_c, 0.0, 0.0),
        }

    def skill(u):
        # TripleBreath: rear all 3 necks high -> sweeping triple flame breath arc -> settle
        rear = seg_pulse(u, 0.0, 0.34, 0.52)
        breath = seg_hold(u, 0.36, 0.44, 0.78, 0.96)
        sweep = wave_sin(u, 1.5, 0.0) * breath
        return {
            "Root": (-16.0 * rear + 14.0 * breath, 0.0, 18.0 * sweep, 0.0, 0.20 * rear - 0.16 * breath, -0.06 * breath),
            "Chest": (-22.0 * rear + 20.0 * breath, 0.0, 16.0 * sweep),
            "Neck_C": (-32.0 * rear + 32.0 * breath, 0.0, 18.0 * sweep),
            "Head_C": (-20.0 * rear + 24.0 * breath, 0.0, 16.0 * sweep),
            "Neck_L": (-28.0 * rear + 28.0 * breath, -12.0 * breath, 26.0 * breath + 14.0 * sweep),
            "Head_L": (-18.0 * rear + 22.0 * breath, 0.0, 14.0 * sweep),
            "Neck_R": (-28.0 * rear + 28.0 * breath, 12.0 * breath, -26.0 * breath + 14.0 * sweep),
            "Head_R": (-18.0 * rear + 22.0 * breath, 0.0, 14.0 * sweep),
            "Tail": (14.0 * rear - 12.0 * breath, 0.0, -24.0 * sweep),
            "Leg_L": (-14.0 * breath, 0.0, 0.0),
            "Leg_R": (-14.0 * breath, 0.0, 0.0),
        }

    def skill2(u):
        # ColossalSlam: deep crouch -> towering triple-roar rear -> crushing seismic impact!
        crouch = seg_pulse(u, 0.0, 0.18, 0.34)
        rear = seg_pulse(u, 0.24, 0.46, 0.62)
        slam = seg_pulse(u, 0.50, 0.66, 0.96)
        quake = wave_sin(u, 10.0) * seg_pulse(u, 0.62, 0.72, 0.88)
        return {
            "Root": (14.0 * crouch - 24.0 * rear + 30.0 * slam, 4.0 * quake, 0.0,
                     0.0, 0.18 * rear - 0.32 * slam, -0.20 * crouch + 0.12 * rear - 0.24 * slam),
            "Chest": (14.0 * crouch - 26.0 * rear + 32.0 * slam, 0.0, 5.0 * quake),
            "Neck_C": (-34.0 * rear + 48.0 * slam, 0.0, 0.0),
            "Head_C": (-22.0 * rear + 30.0 * slam, 5.0 * quake, 0.0),
            "Neck_L": (-30.0 * rear + 44.0 * slam, -18.0 * rear + 18.0 * slam, 18.0 * rear),
            "Head_L": (-20.0 * rear + 28.0 * slam, 0.0, 0.0),
            "Neck_R": (-30.0 * rear + 44.0 * slam, 18.0 * rear - 18.0 * slam, -18.0 * rear),
            "Head_R": (-20.0 * rear + 28.0 * slam, 0.0, 0.0),
            "Tail": (16.0 * rear - 28.0 * slam, 0.0, 22.0 * quake),
            "Leg_L": (-24.0 * crouch - 26.0 * slam, 0.0, 0.0),
            "Leg_R": (-24.0 * crouch - 26.0 * slam, 0.0, 0.0),
        }

    def hit(u):
        env = seg_pulse(u, 0.0, 0.24, 1.0)
        sh = wave_sin(u, 3.0) * (1.0 - smooth01(u))
        return {
            "Root": (-12.0 * env, 8.0 * sh, -8.0 * env, 0.0, 0.16 * env, -0.05 * env),
            "Chest": (-14.0 * env, -6.0 * sh, -8.0 * sh),
            "Neck_C": (-20.0 * env, 10.0 * sh, 12.0 * sh),
            "Head_C": (-18.0 * env, 12.0 * sh, -10.0 * sh),
            "Neck_L": (-18.0 * env, -14.0 * env, 18.0 * sh),
            "Head_L": (-16.0 * env, 0.0, 14.0 * sh),
            "Neck_R": (-18.0 * env, 14.0 * env, -18.0 * sh),
            "Head_R": (-16.0 * env, 0.0, -14.0 * sh),
            "Tail": (12.0 * env, 0.0, -18.0 * sh),
            "Leg_L": (10.0 * env, 0.0, 0.0),
            "Leg_R": (-12.0 * env, 0.0, 0.0),
        }

    def death(u):
        # Sequential hydra collapse: roar recoil -> legs buckle -> R neck drops, L neck drops, C neck crashes last!
        roar = seg_pulse(u, 0.0, 0.14, 0.28)
        body = bounce_settle(clamp01((u - 0.12) / 0.62), 0.72, 1.0, 0.06)
        drop_r = bounce_settle(clamp01((u - 0.22) / 0.56), 0.70, 1.0, 0.08)
        drop_l = bounce_settle(clamp01((u - 0.34) / 0.56), 0.70, 1.0, 0.08)
        drop_c = bounce_settle(clamp01((u - 0.44) / 0.56), 0.72, 1.0, 0.09)
        return {
            "Root": (-12.0 * roar + 28.0 * body, 16.0 * body, -10.0 * body, 0.0, 0.14 * roar - 0.16 * body, -0.58 * body),
            "Chest": (-14.0 * roar + 26.0 * body, 10.0 * body, 10.0 * body),
            "Neck_R": (-24.0 * roar + 58.0 * drop_r, 24.0 * drop_r, -28.0 * drop_r),
            "Head_R": (-14.0 * roar + 36.0 * drop_r, 16.0 * drop_r, -20.0 * drop_r),
            "Neck_L": (-24.0 * roar + 56.0 * drop_l, -24.0 * drop_l, 28.0 * drop_l),
            "Head_L": (-14.0 * roar + 36.0 * drop_l, -16.0 * drop_l, 20.0 * drop_l),
            "Neck_C": (-28.0 * roar + 64.0 * drop_c, 10.0 * drop_c, 14.0 * drop_c),
            "Head_C": (-18.0 * roar + 40.0 * drop_c, 12.0 * drop_c, 16.0 * drop_c),
            "Tail": (10.0 * roar - 24.0 * body, 12.0 * body, -26.0 * body),
            "Leg_L": (-48.0 * body, -20.0 * body, 18.0 * body),
            "Leg_R": (-40.0 * body, 20.0 * body, -18.0 * body),
        }

    clips.append(bake_action(rig, "idle", 120, idle, True))
    clips.append(bake_action(rig, "walk", 36, walk, True))
    clips.append(bake_action(rig, "attack", 34, attack, True))
    clips.append(bake_action(rig, "skill", 48, skill, True))
    clips.append(bake_action(rig, "skill2", 48, skill2, True))
    clips.append(bake_action(rig, "hit", 18, hit, True))
    clips.append(bake_action(rig, "death", 56, death, False))
    return clips


# ---------------------------------------------------------------------------
# 7. monster_dragaozinho_cristal (12 bones w/ Wing_{L,R}_{Shoulder,Mid,Tip}) — Flyer!
# ---------------------------------------------------------------------------
def _wings_sym_3seg(sh_rx, sh_ry, sh_rz, md_rx, md_ry, md_rz, tp_rx, tp_ry, tp_rz):
    return {
        "Wing_L_Shoulder": (sh_rx, sh_ry, sh_rz),
        "Wing_R_Shoulder": (sh_rx, -sh_ry, -sh_rz),
        "Wing_L_Mid":      (md_rx, md_ry, md_rz),
        "Wing_R_Mid":      (md_rx, -md_ry, -md_rz),
        "Wing_L_Tip":      (tp_rx, tp_ry, tp_rz),
        "Wing_R_Tip":      (tp_rx, -tp_ry, -tp_rz),
    }


def build_dragaozinho_cristal(rig):
    clips = []

    def idle(u):
        f0 = flap_wave(u, 2.0, 0.00)
        f1 = flap_wave(u, 2.0, 0.38)
        f2 = flap_wave(u, 2.0, 0.76)
        fe0 = feather_wave(u, 2.0, 0.00)
        fe1 = feather_wave(u, 2.0, 0.38)
        fe2 = feather_wave(u, 2.0, 0.76)
        dz = 0.14 + 0.10 * wave_sin(u, 2.0, -0.14)
        dx = 0.05 * wave_sin(u, 1.0)
        dy = 0.04 * wave_cos(u, 2.0)
        p = {
            "Root": (4.0 * wave_sin(u, 2.0, -0.2), 5.0 * wave_sin(u, 1.0), 6.0 * wave_sin(u, 1.0, 0.2), dx, dy, dz),
            "Neck": (-6.0 * wave_sin(u, 2.0, 0.1), 0.0, 12.0 * wave_sin(u, 1.0, 0.15)),
            "Head": (8.0 * wave_sin(u, 2.0, 0.2), -5.0 * wave_sin(u, 1.0, 0.3), 16.0 * wave_sin(u, 1.0, 0.25)),
            "Tail": (10.0 * wave_sin(u, 2.0, -0.35), 0.0, 14.0 * wave_sin(u, 1.0, 0.35)),
            "Leg_L": (16.0 + 6.0 * wave_sin(u, 2.0, -0.25), -5.0, 0.0),
            "Leg_R": (16.0 + 6.0 * wave_sin(u, 2.0, -0.25), 5.0, 0.0),
        }
        p.update(_wings_sym_3seg(
            6.0 * fe0,  6.0 + 26.0 * f0, -6.0 * f0,
            7.0 * fe1,  2.0 + 19.0 * f1, -5.0 * f1,
            8.0 * fe2, -2.0 + 23.0 * f2, -6.0 * f2,
        ))
        return p

    def walk(u):
        f0 = flap_wave(u, 1.0, 0.00)
        f1 = flap_wave(u, 1.0, 0.40)
        f2 = flap_wave(u, 1.0, 0.80)
        fe0 = feather_wave(u, 1.0, 0.00)
        fe1 = feather_wave(u, 1.0, 0.40)
        fe2 = feather_wave(u, 1.0, 0.80)
        p = {
            "Root": (14.0 + 5.0 * wave_sin(u, 1.0, -0.2), 6.0 * wave_sin(u, 1.0), 4.0 * wave_cos(u, 1.0),
                     0.0, -0.04 * wave_cos(u, 1.0), 0.14 + 0.10 * wave_sin(u, 1.0, -0.2)),
            "Neck": (-10.0 + 4.0 * f0, 0.0, 0.0),
            "Head": (-6.0 - 4.0 * f0, 0.0, 0.0),
            "Tail": (12.0 * wave_sin(u, 1.0, -0.35), 0.0, 12.0 * wave_sin(u, 1.0)),
            "Leg_L": (34.0 + 5.0 * f0, -6.0, 0.0),
            "Leg_R": (34.0 + 5.0 * f0, 6.0, 0.0),
        }
        p.update(_wings_sym_3seg(
            9.0 * fe0, 10.0 + 34.0 * f0, -8.0 * f0,
            10.0 * fe1, 4.0 + 22.0 * f1, -6.0 * f1,
            11.0 * fe2, 0.0 + 26.0 * f2, -7.0 * f2,
        ))
        return p

    def attack(u):
        lag1, lag2 = 0.06, 0.12
        w0 = seg_pulse(u, 0.00, 0.32, 0.54)
        d0 = seg_pulse(u, 0.34, 0.54, 0.86)
        w1 = seg_pulse(u, 0.00 + lag1 * 0.5, 0.32 + lag1, 0.54 + lag1)
        d1 = seg_pulse(u, 0.34 + lag1 * 0.7, 0.54 + lag1, 0.86 + lag1 * 0.5)
        w2 = seg_pulse(u, 0.00 + lag2 * 0.5, 0.32 + lag2, 0.54 + lag2)
        d2 = seg_pulse(u, 0.34 + lag2 * 0.7, 0.54 + lag2, 0.90 + lag2 * 0.5)
        p = {
            "Root": (-18.0 * w0 + 24.0 * d0, 0.0, 0.0, 0.0, 0.16 * w0 - 0.30 * d0, 0.22 * w0 - 0.10 * d0),
            "Neck": (-20.0 * w0 + 30.0 * d0, 0.0, 0.0),
            "Head": (-14.0 * w0 + 24.0 * d0, 0.0, 0.0),
            "Tail": (16.0 * w0 - 22.0 * d0, 0.0, 0.0),
            "Leg_L": (20.0 * w0 - 18.0 * d0, 0.0, 0.0),
            "Leg_R": (20.0 * w0 - 18.0 * d0, 0.0, 0.0),
        }
        p.update(_wings_sym_3seg(
            -6.0 * w0 + 10.0 * d0, -34.0 * w0 + 32.0 * d0, -10.0 * w0 + 6.0 * d0,
            -8.0 * w1 + 10.0 * d1, -20.0 * w1 + 24.0 * d1,  -6.0 * w1 + 6.0 * d1,
            -10.0 * w2 + 12.0 * d2, -22.0 * w2 + 28.0 * d2, -8.0 * w2 + 8.0 * d2,
        ))
        return p

    def skill(u):
        rise = seg_pulse(u, 0.0, 0.34, 0.54)
        breath = seg_hold(u, 0.38, 0.46, 0.78, 0.96)
        pulse = wave_sin(u, 5.0) * breath
        p0 = flap_wave(u, 4.0, 0.00) * breath
        p1 = flap_wave(u, 4.0, 0.38) * breath
        p2 = flap_wave(u, 4.0, 0.76) * breath
        r1 = seg_pulse(u, 0.03, 0.38, 0.58)
        r2 = seg_pulse(u, 0.06, 0.42, 0.62)
        p = {
            "Root": (-22.0 * rise + 22.0 * breath, 6.0 * pulse, 8.0 * pulse,
                     0.0, 0.16 * rise - 0.26 * breath, 0.36 * rise + 0.14 * breath),
            "Neck": (-26.0 * rise + 30.0 * breath, 0.0, 14.0 * pulse),
            "Head": (-18.0 * rise + 24.0 * breath, 0.0, 10.0 * pulse),
            "Tail": (18.0 * rise - 16.0 * breath, 0.0, -18.0 * pulse),
            "Leg_L": (28.0 * rise + 18.0 * breath, 0.0, 0.0),
            "Leg_R": (28.0 * rise + 18.0 * breath, 0.0, 0.0),
        }
        p.update(_wings_sym_3seg(
            -10.0 * rise + 8.0 * p0, -38.0 * rise + 20.0 * breath + 22.0 * p0, -12.0 * rise,
            -8.0 * r1 + 9.0 * p1,  -22.0 * r1 + 14.0 * breath + 18.0 * p1,  -6.0 * r1,
            -8.0 * r2 + 10.0 * p2, -24.0 * r2 + 16.0 * breath + 22.0 * p2,  -8.0 * r2,
        ))
        return p

    def hit(u):
        env = seg_pulse(u, 0.0, 0.24, 1.0)
        sh0 = math.sin(TAU * u * 3.0) * (1.0 - smooth01(u))
        sh1 = math.sin(TAU * u * 3.0 - 0.38) * (1.0 - smooth01(u)) * env
        sh2 = math.sin(TAU * u * 3.0 - 0.76) * (1.0 - smooth01(u)) * env
        p = {
            "Root": (-20.0 * env, 14.0 * sh0 * env, -12.0 * env, 0.0, 0.14 * env, 0.10 - 0.06 * env),
            "Neck": (-16.0 * env, 10.0 * sh0 * env, 12.0 * sh0 * env),
            "Head": (-18.0 * env, 12.0 * sh0 * env, -14.0 * sh0 * env),
            "Tail": (16.0 * env, 0.0, 18.0 * sh0 * env),
            "Leg_L": (12.0 * env, 0.0, 0.0),
            "Leg_R": (12.0 * env, 0.0, 0.0),
        }
        p.update(_wings_sym_3seg(
            -6.0 * env, -22.0 * env + 18.0 * sh0 * env, 0.0,
            -6.0 * env, -16.0 * env + 18.0 * sh1,       0.0,
            -6.0 * env, -18.0 * env + 22.0 * sh2,       0.0,
        ))
        return p

    def death(u):
        stagger = seg_pulse(u, 0.0, 0.18, 0.36)
        drop0 = bounce_settle(clamp01((u - 0.14) / 0.86), 0.72, 1.0, 0.08)
        drop1 = bounce_settle(clamp01((u - 0.20) / 0.80), 0.72, 1.0, 0.09)
        drop2 = bounce_settle(clamp01((u - 0.26) / 0.74), 0.74, 1.0, 0.10)
        p = {
            "Root": (-20.0 * stagger + 58.0 * drop0, 36.0 * drop0 + 18.0 * stagger, 28.0 * drop0,
                     0.0, 0.12 * stagger, 0.10 * stagger - 0.36 * drop0),
            "Neck": (-18.0 * stagger + 34.0 * drop0, 16.0 * drop0, -22.0 * drop0),
            "Head": (-16.0 * stagger + 38.0 * drop0, 20.0 * drop0, -18.0 * drop0),
            "Tail": (20.0 * drop0, 16.0 * drop0, -28.0 * drop0),
            "Leg_L": (34.0 * drop0, -18.0 * drop0, 0.0),
            "Leg_R": (34.0 * drop0, 18.0 * drop0, 0.0),
        }
        p.update(_wings_sym_3seg(
            -12.0 * drop0, -18.0 * stagger + 44.0 * drop0, 18.0 * drop0,
            -10.0 * drop1, -12.0 * stagger + 28.0 * drop1, 14.0 * drop1,
             -8.0 * drop2, -14.0 * stagger + 30.0 * drop2, 16.0 * drop2,
        ))
        return p

    clips.append(bake_action(rig, "idle", 96, idle, True))
    clips.append(bake_action(rig, "walk", 30, walk, True))
    clips.append(bake_action(rig, "attack", 30, attack, True))
    clips.append(bake_action(rig, "skill", 44, skill, True))
    clips.append(bake_action(rig, "hit", 18, hit, True))
    clips.append(bake_action(rig, "death", 48, death, False))
    return clips


# ---------------------------------------------------------------------------
# 8. monster_garca_mecanica (12 bones w/ Wing_{L,R}_{Shoulder,Mid,Tip}) — Grounded + soaring flaps!
# Preserves exact .fbx.meta lengths: idle=96, walk=30, attack=32, skill=44, hit=18, death=50
# ---------------------------------------------------------------------------
def build_garca_mecanica(rig):
    clips = []

    def idle(u):
        br = wave_sin(u, 2.0)
        sw = wave_sin(u, 1.0)
        f0 = 0.5 + 0.5 * flap_wave(u, 2.0, 0.00)
        f1 = flap_wave(u, 2.0, 0.38)
        f2 = flap_wave(u, 2.0, 0.76)
        p = {
            "Root": (2.0 * br, 2.2 * sw, 2.8 * sw, 0.0, 0.0, 0.0),
            "Spine": (4.0 * br, -2.5 * sw, 3.0 * sw),
            "Neck": (-6.0 * br + 5.0 * f0, 4.0 * sw, 14.0 * wave_sin(u, 1.0, 0.16)),
            "Head": (8.0 * br - 6.0 * f0, -4.0 * wave_sin(u, 1.0, 0.3), 18.0 * wave_sin(u, 1.0, 0.25)),
            "Leg_L": (-2.0 * br, -2.0 * sw, 0.0),
            "Leg_R": (-2.0 * br, -2.0 * sw, 0.0),
        }
        p.update(_wings_sym_3seg(
            -4.0 + 22.0 * f0, -2.0 - 3.0 * f0, -2.0 - 20.0 * f0,
            -11.0 * f1,        4.0 * f1,        10.0 * f1,
             12.0 * f2,       -5.0 * f2,       -12.0 * f2,
        ))
        return p

    def walk(u):
        ph = wave_sin(u, 1.0)
        c = wave_cos(u, 1.0)
        f0 = 0.5 + 0.5 * flap_wave(u, 1.0, 0.00)
        f1 = flap_wave(u, 1.0, 0.40)
        f2 = flap_wave(u, 1.0, 0.80)
        p = {
            "Root": (5.0 + 3.0 * abs(ph), 4.0 * ph, -5.0 * ph, 0.02 * ph, 0.0, -0.025 * abs(c)),
            "Spine": (6.0 + 3.0 * abs(c), -3.0 * ph, 7.0 * ph),
            "Neck": (10.0 * wave_sin(u, 2.0, -0.15), 0.0, -6.0 * ph),
            "Head": (-10.0 * wave_sin(u, 2.0, -0.15), 0.0, -4.0 * ph),
            "Leg_L": (-28.0 * ph, 0.0, 0.0),
            "Leg_R": (28.0 * ph, 0.0, 0.0),
        }
        p.update(_wings_sym_3seg(
            -4.0 + 24.0 * f0, -2.0 - 4.0 * f0, -2.0 - 22.0 * f0,
            -12.0 * f1,        4.0 * f1,        11.0 * f1,
             13.0 * f2,       -5.0 * f2,       -13.0 * f2,
        ))
        return p

    def attack(u):
        w0 = seg_pulse(u, 0.00, 0.34, 0.54)
        j0 = seg_pulse(u, 0.36, 0.54, 0.88)
        w1 = seg_pulse(u, 0.03, 0.38, 0.58)
        j1 = seg_pulse(u, 0.39, 0.58, 0.90)
        w2 = seg_pulse(u, 0.06, 0.42, 0.62)
        j2 = seg_pulse(u, 0.42, 0.62, 0.94)
        p = {
            "Root": (-10.0 * w0 + 14.0 * j0, 0.0, 0.0, 0.0, 0.14 * w0 - 0.24 * j0, 0.0),
            "Spine": (-12.0 * w0 + 18.0 * j0, 0.0, 0.0),
            "Neck": (-30.0 * w0 + 50.0 * j0, 0.0, 0.0),
            "Head": (-18.0 * w0 + 34.0 * j0, 0.0, 0.0),
            "Leg_L": (-14.0 * w0 - 14.0 * j0, 0.0, 0.0),
            "Leg_R": (12.0 * w0 + 12.0 * j0, 0.0, 0.0),
        }
        p.update(_wings_sym_3seg(
            20.0 * w0 - 10.0 * j0, -4.0 * w0, -24.0 * w0 + 2.0 * j0,
            -12.0 * w1 + 14.0 * j1, 4.0 * w1,  12.0 * w1 - 12.0 * j1,
             14.0 * w2 - 14.0 * j2,-5.0 * w2, -14.0 * w2 + 12.0 * j2,
        ))
        return p

    def skill(u):
        r0 = seg_pulse(u, 0.00, 0.34, 0.56)
        d0 = seg_pulse(u, 0.40, 0.62, 0.94)
        r1 = seg_pulse(u, 0.03, 0.38, 0.60)
        d1 = seg_pulse(u, 0.43, 0.66, 0.95)
        r2 = seg_pulse(u, 0.06, 0.42, 0.64)
        d2 = seg_pulse(u, 0.46, 0.70, 0.97)
        p = {
            "Root": (-22.0 * r0 + 34.0 * d0, 8.0 * wave_sin(u, 2.0) * d0, 0.0,
                     0.0, 0.18 * r0 - 0.34 * d0, 0.48 * r0 - 0.04 * d0),
            "Spine": (-16.0 * r0 + 22.0 * d0, 0.0, 0.0),
            "Neck": (-22.0 * r0 + 34.0 * d0, 0.0, 0.0),
            "Head": (-14.0 * r0 + 24.0 * d0, 0.0, 0.0),
            "Leg_L": (34.0 * r0 + 28.0 * d0, 0.0, 0.0),
            "Leg_R": (34.0 * r0 + 28.0 * d0, 0.0, 0.0),
        }
        p.update(_wings_sym_3seg(
            22.0 * r0 - 8.0 * d0,  -5.0 * r0 + 4.0 * d0, -26.0 * r0 - 6.0 * d0,
            -12.0 * r1 + 14.0 * d1, 5.0 * r1,             12.0 * r1 - 12.0 * d1,
             15.0 * r2 - 14.0 * d2,-6.0 * r2,            -15.0 * r2 + 12.0 * d2,
        ))
        return p

    def hit(u):
        env = seg_pulse(u, 0.0, 0.24, 1.0)
        sh0 = math.sin(TAU * u * 3.0) * (1.0 - smooth01(u))
        sh1 = math.sin(TAU * u * 3.0 - 0.38) * (1.0 - smooth01(u)) * env
        sh2 = math.sin(TAU * u * 3.0 - 0.76) * (1.0 - smooth01(u)) * env
        p = {
            "Root": (-14.0 * env, 10.0 * sh0 * env, -10.0 * env, 0.0, 0.12 * env, 0.0),
            "Spine": (-14.0 * env, -6.0 * sh0 * env, 8.0 * sh0 * env),
            "Neck": (-22.0 * env, 10.0 * sh0 * env, 14.0 * sh0 * env),
            "Head": (-20.0 * env, 14.0 * sh0 * env, -16.0 * sh0 * env),
            "Leg_L": (10.0 * env, 0.0, 0.0),
            "Leg_R": (-12.0 * env, 0.0, 0.0),
        }
        p.update(_wings_sym_3seg(
            18.0 * env + 14.0 * sh0 * env, 0.0, -20.0 * env - 12.0 * sh0 * env,
            -10.0 * env - 18.0 * sh1,      0.0,  10.0 * env + 16.0 * sh1,
             12.0 * env + 18.0 * sh2,      0.0, -12.0 * env - 16.0 * sh2,
        ))
        return p

    def death(u):
        seize = wave_sin(u, 5.0) * seg_pulse(u, 0.0, 0.16, 0.34)
        f0 = bounce_settle(clamp01((u - 0.16) / 0.84), 0.70, 1.0, 0.08)
        f1 = bounce_settle(clamp01((u - 0.22) / 0.78), 0.70, 1.0, 0.09)
        f2 = bounce_settle(clamp01((u - 0.28) / 0.72), 0.72, 1.0, 0.10)
        fl0 = seg_pulse(u, 0.10, 0.32, 0.56)
        fl1 = seg_pulse(u, 0.14, 0.36, 0.60)
        fl2 = seg_pulse(u, 0.18, 0.40, 0.64)
        p = {
            "Root": (26.0 * f0 + 10.0 * seize, 34.0 * f0 + 10.0 * seize, 18.0 * f0,
                     0.0, 0.06 * seize, -0.44 * f0),
            "Spine": (24.0 * f0, 14.0 * f0, -12.0 * f0),
            "Neck": (46.0 * f0 + 14.0 * seize, 16.0 * f0, 24.0 * f0),
            "Head": (32.0 * f0, -16.0 * f0, 20.0 * f0),
            "Leg_L": (-48.0 * f0, -16.0 * f0, 0.0),
            "Leg_R": (-38.0 * f0, 16.0 * f0, 0.0),
        }
        p.update(_wings_sym_3seg(
            22.0 * fl0 - 8.0 * f0,  -5.0 * f0, -24.0 * fl0 - 16.0 * f0,
            -14.0 * fl1 + 10.0 * f1, 4.0 * f1,  14.0 * fl1 - 12.0 * f1,
             16.0 * fl2 - 12.0 * f2,-5.0 * f2, -16.0 * fl2 - 14.0 * f2,
        ))
        return p

    clips.append(bake_action(rig, "idle", 96, idle, True))
    clips.append(bake_action(rig, "walk", 30, walk, True))
    clips.append(bake_action(rig, "attack", 32, attack, True))
    clips.append(bake_action(rig, "skill", 44, skill, True))
    clips.append(bake_action(rig, "hit", 18, hit, True))
    clips.append(bake_action(rig, "death", 50, death, False))
    return clips


# ---------------------------------------------------------------------------
# 9. monster_vespa_mecanica (9 bones w/ Wing_{L,R}_{Shoulder,Mid,Tip}) — Flyer!
# ---------------------------------------------------------------------------
def build_vespa_mecanica(rig):
    clips = []

    def idle(u):
        f0 = flap_wave(u, 6.0, 0.00)
        f1 = flap_wave(u, 6.0, 0.40)
        f2 = flap_wave(u, 6.0, 0.80)
        fe0 = feather_wave(u, 6.0, 0.00)
        fe1 = feather_wave(u, 6.0, 0.40)
        fe2 = feather_wave(u, 6.0, 0.80)
        dz = 0.14 + 0.09 * wave_sin(u, 2.0)
        dx = 0.06 * wave_sin(u, 1.0)
        dy = 0.04 * wave_cos(u, 2.0)
        p = {
            "Root": (5.0 * wave_sin(u, 2.0, -0.15), 5.5 * wave_sin(u, 1.0), 6.5 * wave_sin(u, 1.0, 0.25), dx, dy, dz),
            "Head": (5.0 * wave_sin(u, 2.0, 0.15), -4.0 * wave_sin(u, 1.0, 0.3), 12.0 * wave_sin(u, 1.0, 0.2)),
            "Abdomen": (9.0 * wave_sin(u, 2.0, -0.25), 0.0, 6.0 * wave_sin(u, 1.0, 0.35)),
        }
        p.update(_wings_sym_3seg(
            7.0 * fe0, 30.0 * f0, -7.0 * f0,
            6.0 * fe1, 15.0 * f1, -4.0 * f1,
            7.0 * fe2, 17.0 * f2, -5.0 * f2,
        ))
        return p

    def walk(u):
        f0 = flap_wave(u, 3.0, 0.00)
        f1 = flap_wave(u, 3.0, 0.42)
        f2 = flap_wave(u, 3.0, 0.84)
        fe0 = feather_wave(u, 3.0, 0.00)
        fe1 = feather_wave(u, 3.0, 0.42)
        fe2 = feather_wave(u, 3.0, 0.84)
        p = {
            "Root": (18.0 + 4.0 * wave_sin(u, 2.0), 6.0 * wave_sin(u, 1.0), 4.0 * wave_cos(u, 1.0),
                     0.03 * wave_sin(u, 1.0), 0.0, 0.14 + 0.07 * wave_sin(u, 2.0)),
            "Head": (-10.0 + 4.0 * wave_sin(u, 2.0), 0.0, 0.0),
            "Abdomen": (14.0 + 6.0 * wave_sin(u, 2.0, -0.2), 0.0, 0.0),
        }
        p.update(_wings_sym_3seg(
            8.0 * fe0, 34.0 * f0, -8.0 * f0,
            7.0 * fe1, 16.0 * f1, -4.0 * f1,
            8.0 * fe2, 18.0 * f2, -5.0 * f2,
        ))
        return p

    def attack(u):
        wind = seg_pulse(u, 0.0, 0.34, 0.52)
        dart = seg_pulse(u, 0.36, 0.54, 0.88)
        f0 = flap_wave(u, 3.0, 0.00)
        f1 = flap_wave(u, 3.0, 0.42)
        f2 = flap_wave(u, 3.0, 0.84)
        fe0 = feather_wave(u, 3.0, 0.00)
        fe1 = feather_wave(u, 3.0, 0.42)
        fe2 = feather_wave(u, 3.0, 0.84)
        p = {
            "Root": (-16.0 * wind + 24.0 * dart, 0.0, 0.0, 0.0, 0.18 * wind - 0.32 * dart, 0.18 * wind - 0.06 * dart),
            "Head": (-10.0 * wind + 16.0 * dart, 0.0, 0.0),
            "Abdomen": (-26.0 * wind + 44.0 * dart, 0.0, 0.0),
        }
        p.update(_wings_sym_3seg(
            7.0 * fe0, 28.0 * f0 - 18.0 * wind, -6.0 * f0,
            6.0 * fe1, 15.0 * f1 - 8.0 * wind,  -4.0 * f1,
            7.0 * fe2, 18.0 * f2 - 10.0 * wind, -5.0 * f2,
        ))
        return p

    def skill(u):
        rise = seg_hold(u, 0.0, 0.28, 0.78, 1.0)
        p1 = seg_pulse(u, 0.28, 0.36, 0.46)
        p2 = seg_pulse(u, 0.44, 0.52, 0.62)
        p3 = seg_pulse(u, 0.60, 0.68, 0.80)
        burst = p1 + p2 + p3
        f0 = flap_wave(u, 4.0, 0.00)
        f1 = flap_wave(u, 4.0, 0.42)
        f2 = flap_wave(u, 4.0, 0.84)
        fe0 = feather_wave(u, 4.0, 0.00)
        fe1 = feather_wave(u, 4.0, 0.42)
        fe2 = feather_wave(u, 4.0, 0.84)
        p = {
            "Root": (-18.0 * rise + 22.0 * burst, 6.0 * wave_sin(u, 3.0) * rise, 0.0,
                     0.0, 0.16 * burst, 0.36 * rise),
            "Head": (-12.0 * rise + 14.0 * burst, 0.0, 0.0),
            "Abdomen": (-18.0 * rise + 38.0 * burst, 0.0, 0.0),
        }
        p.update(_wings_sym_3seg(
            8.0 * fe0, 32.0 * f0 - 14.0 * burst, -7.0 * f0,
            7.0 * fe1, 16.0 * f1 - 8.0 * burst,  -4.0 * f1,
            8.0 * fe2, 19.0 * f2 - 10.0 * burst, -5.0 * f2,
        ))
        return p

    def hit(u):
        env = seg_pulse(u, 0.0, 0.24, 1.0)
        sh0 = math.sin(TAU * u * 3.0) * (1.0 - smooth01(u))
        sh1 = math.sin(TAU * u * 3.0 - 0.40) * (1.0 - smooth01(u)) * env
        sh2 = math.sin(TAU * u * 3.0 - 0.80) * (1.0 - smooth01(u)) * env
        p = {
            "Root": (-22.0 * env, 16.0 * sh0 * env, -14.0 * env, 0.04 * sh0 * env, 0.14 * env, 0.08 - 0.06 * env),
            "Head": (-16.0 * env, 12.0 * sh0 * env, 16.0 * sh0 * env),
            "Abdomen": (22.0 * env, -12.0 * sh0 * env, -14.0 * sh0 * env),
        }
        p.update(_wings_sym_3seg(
            -6.0 * env, -26.0 * env + 24.0 * sh0 * env, 0.0,
            -5.0 * env, -16.0 * env + 20.0 * sh1,       0.0,
            -5.0 * env, -18.0 * env + 22.0 * sh2,       0.0,
        ))
        return p

    def death(u):
        sp_env = (1.0 - seg_to(u, 0.35, 0.72)) * seg_to(u, 0.0, 0.10)
        sp0 = math.sin(TAU * u * 6.0) * sp_env
        sp1 = math.sin(TAU * u * 6.0 - 0.42) * sp_env
        sp2 = math.sin(TAU * u * 6.0 - 0.84) * sp_env
        d0 = bounce_settle(clamp01((u - 0.14) / 0.86), 0.72, 1.0, 0.08)
        d1 = bounce_settle(clamp01((u - 0.20) / 0.80), 0.72, 1.0, 0.09)
        d2 = bounce_settle(clamp01((u - 0.26) / 0.74), 0.74, 1.0, 0.10)
        p = {
            "Root": (48.0 * d0 + 12.0 * sp0, 52.0 * d0, 24.0 * d0,
                     0.0, 0.08 * d0, -0.34 * d0),
            "Head": (24.0 * d0, 14.0 * d0, -18.0 * d0),
            "Abdomen": (42.0 * d0 + 10.0 * sp0, 16.0 * d0, 18.0 * d0),
        }
        p.update(_wings_sym_3seg(
            18.0 * d0, 44.0 * d0 + 20.0 * sp0, 20.0 * d0,
            12.0 * d1, 24.0 * d1 + 16.0 * sp1, 12.0 * d1,
            10.0 * d2, 26.0 * d2 + 18.0 * sp2, 14.0 * d2,
        ))
        return p

    clips.append(bake_action(rig, "idle", 96, idle, True))
    clips.append(bake_action(rig, "walk", 30, walk, True))
    clips.append(bake_action(rig, "attack", 30, attack, True))
    clips.append(bake_action(rig, "skill", 44, skill, True))
    clips.append(bake_action(rig, "hit", 18, hit, True))
    clips.append(bake_action(rig, "death", 48, death, False))
    return clips


# ---------------------------------------------------------------------------
# 10. monster_escaravelho_general (16 bones: Root, Body, Head, Abdomen, 6x2 legs)
# Explicit .meta clipAnimations: idle(96), walk(30), attack(32), hit(18), death(50)
# Note: in this rig Leg_*L is at -X and Leg_*R is at +X (opposite X side of others!),
#       so we handle L/R lift signs explicitly by inspecting side sign!
# ---------------------------------------------------------------------------
def build_escaravelho_general(rig):
    clips = []
    # Side sign for raising legs outward-up: at -X side (L), -ry lifts UP (-X -> +Z); at +X side (R), +ry lifts UP (+X -> +Z)!
    # Wait! Verify with right-hand rule around +Y:
    #   +ry curls +Z -> +X, so +X -> -Z (DOWN), and -X -> +Z (UP)!
    #   So for Leg_*L (at -X): +ry lifts UP, -ry presses DOWN!
    #   For Leg_*R (at +X): -ry lifts UP, +ry presses DOWN!
    leg_names_l = [("Leg_FL_Up", "Leg_FL_Lo"), ("Leg_ML_Up", "Leg_ML_Lo"), ("Leg_BL_Up", "Leg_BL_Lo")]
    leg_names_r = [("Leg_FR_Up", "Leg_FR_Lo"), ("Leg_MR_Up", "Leg_MR_Lo"), ("Leg_BR_Up", "Leg_BR_Lo")]

    def idle(u):
        # Grounded armored beetle general: breathing abdomen, vigilant head scan, subtle weight shift across all 6 legs (ZERO Root.z lift!)
        br = wave_sin(u, 2.0)
        sw = wave_sin(u, 1.0)
        p = {
            "Root": (0.0, 0.0, 0.0, 0.0, 0.0, 0.0),
            "Body": (3.2 * br, 2.8 * sw, 3.5 * sw),
            "Head": (-6.0 * br + 3.0 * wave_sin(u, 3.0), -2.5 * sw, 14.0 * wave_sin(u, 1.0, 0.16)),
            "Abdomen": (7.5 * wave_sin(u, 2.0, -0.18), 0.0, 6.0 * wave_sin(u, 1.0, 0.3)),
        }
        # Subtle counter-flex on legs so carapace feels alive & heavy on the stone floor
        for up, lo in leg_names_l:
            p[up] = (0.0, -2.5 * br, 0.0)
            p[lo] = (0.0, 3.5 * br, 0.0)
        for up, lo in leg_names_r:
            p[up] = (0.0, 2.5 * br, 0.0)
            p[lo] = (0.0, -3.5 * br, 0.0)
        return p

    def walk(u):
        # Authentic insect tripod gait: Group A = (FL, MR, BL), Group B = (FR, ML, BR)!
        s = wave_sin(u, 1.0)
        c = wave_cos(u, 1.0)
        lift_a = max(0.0, c)
        lift_b = max(0.0, -c)
        p = {
            "Root": (0.0, 0.0, 0.0, 0.03 * s, 0.0, -0.02 * abs(s)),
            "Body": (3.5 + 2.5 * abs(s), 4.0 * c, 6.5 * s),
            "Head": (-4.0, -2.5 * c, -8.0 * s),
            "Abdomen": (5.0 * abs(c), -2.5 * c, -9.0 * s),
        }
        # Group A swings forward (-Y) while lifted (c > 0, s goes -1 -> +1):
        #   -X side (FL, BL): +rz swings forward (-Y);  +X side (MR): -rz swings forward (-Y)
        p["Leg_FL_Up"] = (0.0, 18.0 * lift_a, 18.0 * s)
        p["Leg_FL_Lo"] = (0.0, -14.0 * lift_a, 0.0)
        p["Leg_MR_Up"] = (0.0, -18.0 * lift_a, -18.0 * s)
        p["Leg_MR_Lo"] = (0.0, 14.0 * lift_a, 0.0)
        p["Leg_BL_Up"] = (0.0, 18.0 * lift_a, 18.0 * s)
        p["Leg_BL_Lo"] = (0.0, -14.0 * lift_a, 0.0)
        # Group B swings forward (-Y) while lifted (c < 0, s goes +1 -> -1)
        p["Leg_FR_Up"] = (0.0, -18.0 * lift_b, 18.0 * s)
        p["Leg_FR_Lo"] = (0.0, 14.0 * lift_b, 0.0)
        p["Leg_ML_Up"] = (0.0, 18.0 * lift_b, -18.0 * s)
        p["Leg_ML_Lo"] = (0.0, -14.0 * lift_b, 0.0)
        p["Leg_BR_Up"] = (0.0, -18.0 * lift_b, 18.0 * s)
        p["Leg_BR_Lo"] = (0.0, 14.0 * lift_b, 0.0)
        return p

    def attack(u):
        # Rear up raising front mandibles/legs -> brutal horned headbutt & front-leg slam!
        wind = seg_pulse(u, 0.0, 0.36, 0.56)
        slam = seg_pulse(u, 0.38, 0.56, 0.88)
        p = {
            "Root": (0.0, 0.0, 0.0, 0.0, 0.16 * wind - 0.28 * slam, 0.06 * wind - 0.04 * slam),
            "Body": (-22.0 * wind + 26.0 * slam, 0.0, 0.0),
            "Head": (-20.0 * wind + 34.0 * slam, 0.0, 0.0),
            "Abdomen": (14.0 * wind - 18.0 * slam, 0.0, 0.0),
            "Leg_FL_Up": (0.0, 40.0 * wind - 24.0 * slam, 24.0 * wind - 20.0 * slam),
            "Leg_FL_Lo": (0.0, -28.0 * wind + 22.0 * slam, 0.0),
            "Leg_FR_Up": (0.0, -40.0 * wind + 24.0 * slam, -24.0 * wind + 20.0 * slam),
            "Leg_FR_Lo": (0.0, 28.0 * wind - 22.0 * slam, 0.0),
            "Leg_ML_Up": (0.0, -8.0 * slam, 0.0),
            "Leg_MR_Up": (0.0, 8.0 * slam, 0.0),
            "Leg_BL_Up": (0.0, -10.0 * wind, 0.0),
            "Leg_BR_Up": (0.0, 10.0 * wind, 0.0),
        }
        return p

    def hit(u):
        env = seg_pulse(u, 0.0, 0.24, 1.0)
        sh = wave_sin(u, 3.5) * (1.0 - smooth01(u))
        p = {
            "Root": (0.0, 0.0, 0.0, 0.0, 0.12 * env, 0.0),
            "Body": (-14.0 * env, 10.0 * sh, -8.0 * env),
            "Head": (-22.0 * env, 10.0 * sh, 16.0 * sh),
            "Abdomen": (14.0 * env, -8.0 * sh, -10.0 * sh),
        }
        for up, lo in leg_names_l:
            p[up] = (0.0, 10.0 * env, 0.0)
            p[lo] = (0.0, -8.0 * env, 0.0)
        for up, lo in leg_names_r:
            p[up] = (0.0, -10.0 * env, 0.0)
            p[lo] = (0.0, 8.0 * env, 0.0)
        return p

    def death(u):
        # Rear spasm -> collapse & roll onto back/side with ALL 6 legs curling inward over carapace!
        spasm = seg_pulse(u, 0.0, 0.18, 0.34)
        roll = bounce_settle(clamp01((u - 0.16) / 0.84), 0.72, 1.0, 0.07)
        curl = smooth01(clamp01((u - 0.22) / 0.72))
        p = {
            "Root": (0.0, 0.0, 0.0, 0.0, 0.08 * spasm, -0.10 * roll),
            "Body": (-22.0 * spasm + 20.0 * roll, 148.0 * roll, 14.0 * roll),
            "Head": (-18.0 * spasm + 28.0 * curl, 0.0, 14.0 * curl),
            "Abdomen": (16.0 * spasm + 24.0 * curl, 0.0, -12.0 * curl),
        }
        # On inverted beetle, legs curl inward/down over chest (flip toward belly!)
        for up, lo in leg_names_l:
            p[up] = (0.0, -48.0 * curl, 0.0)
            p[lo] = (0.0, -56.0 * curl, 0.0)
        for up, lo in leg_names_r:
            p[up] = (0.0, 48.0 * curl, 0.0)
            p[lo] = (0.0, 56.0 * curl, 0.0)
        return p

    clips.append(bake_action(rig, "idle", 96, idle, True))
    clips.append(bake_action(rig, "walk", 30, walk, True))
    clips.append(bake_action(rig, "attack", 32, attack, True))
    clips.append(bake_action(rig, "hit", 18, hit, True))
    clips.append(bake_action(rig, "death", 50, death, False))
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
# Surgical .meta frame + takeName update for monster_escaravelho_general.fbx.meta
# ---------------------------------------------------------------------------
def update_escaravelho_meta(take_names=None):
    meta_path = os.path.join(KD_DIR, "monster_escaravelho_general.fbx.meta")
    with open(meta_path, "r", encoding="utf-8") as f:
        txt = f.read()
    new_ranges = {
        "idle": (0, 96, 1),
        "walk": (0, 30, 1),
        "attack": (0, 32, 0),
        "hit": (0, 18, 0),
        "death": (0, 50, 0),
    }
    take_map = {}
    for t in (take_names or []):
        short = t.split("|")[-1].strip()
        take_map[short] = t

    def patch_block(m):
        block = m.group(0)
        nm_m = re.search(r"name:\s*(\S+)", block)
        if not nm_m:
            return block
        nm = nm_m.group(1)
        if nm not in new_ranges:
            return block
        f0, f1, lt = new_ranges[nm]
        block = re.sub(r"firstFrame:\s*\d+", f"firstFrame: {f0}", block, count=1)
        block = re.sub(r"lastFrame:\s*\d+", f"lastFrame: {f1}", block, count=1)
        block = re.sub(r"loopTime:\s*\d+", f"loopTime: {lt}", block, count=1)
        if nm in take_map:
            block = re.sub(r"takeName:\s*[^\n]+", f"takeName: {take_map[nm]}", block, count=1)
        return block

    patched = re.sub(r"- serializedVersion:\s*16\n(?:\s{6}.*\n)+", patch_block, txt)
    with open(meta_path, "w", encoding="utf-8") as f:
        f.write(patched)
    print(f"[META] Surgically updated {os.path.basename(meta_path)} takes={take_map}")


# ---------------------------------------------------------------------------
# Driver
# ---------------------------------------------------------------------------
BUILDERS = [
    ("monster_olho_cosmico",        build_olho_cosmico, False),
    ("boss_colosso_subterraneo",    build_colosso_subterraneo, True),   # has 3 packed textures!
    ("monster_planta_carnivora",    build_planta_carnivora, False),
    ("monster_cavaleiro_espectral", lambda r: build_biped(r, "knight"), False),
    ("monster_golem_cogumelo",      lambda r: build_biped(r, "golem"), False),
    ("monster_juggernaut_blindado", lambda r: build_biped(r, "juggernaut"), False),
    ("monster_sapo_automato",       build_sapo_automato, False),
    ("monster_escorpiao_cristal",   build_escorpiao_cristal, False),
    ("monster_dragao_tres_cabecas", build_dragao_tres_cabecas, False),
    ("monster_dragaozinho_cristal", build_dragaozinho_cristal, False),
    ("monster_garca_mecanica",      build_garca_mecanica, False),
    ("monster_vespa_mecanica",      build_vespa_mecanica, False),
    ("monster_escaravelho_general", build_escaravelho_general, False),
]


def main():
    only = set(os.environ.get("ONLY_MONSTERS", "").split(",")) - {""}
    escaravelho_takes = None
    for name, builder, embed_tex in BUILDERS:
        if only and name not in only:
            continue
        fbx_path = os.path.join(KD_DIR, f"{name}.fbx")
        print(f"\n=== AUTHORING {name} ===")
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

        # Remove all old actions & NLA tracks (clears truncated names, double-prefixes, bowling-pin deaths!)
        for act in list(bpy.data.actions):
            bpy.data.actions.remove(act, do_unlink=True)
        if arm.animation_data:
            for tr in list(arm.animation_data.nla_tracks):
                arm.animation_data.nla_tracks.remove(tr)
            arm.animation_data.action = None

        rig = RigCache(arm)
        clips = builder(rig)
        max_end = max(int(a.frame_range[1]) for a in clips)
        bpy.context.scene.frame_end = max_end

        # Push each action onto its own unmuted NLA track so bake_anim_use_nla_strips=True writes
        # exact clean short FBX AnimStack names (zero "<arm>|" prefix doubling or 63-byte truncation!)
        arm.animation_data.action = None
        for act in clips:
            tr = arm.animation_data.nla_tracks.new()
            tr.name = act.name
            st = tr.strips.new(act.name, int(round(act.frame_range[0])), act)
            st.name = act.name
            st.action_frame_start = act.frame_range[0]
            st.action_frame_end = act.frame_range[1]
            tr.mute = False

        # Restore rest pose cleanly before export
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
        if embed_tex:
            export_kw["path_mode"] = "COPY"
            export_kw["embed_textures"] = True
        else:
            export_kw["path_mode"] = "AUTO"
            export_kw["embed_textures"] = False

        bpy.ops.export_scene.fbx(**export_kw)
        takes = read_fbx_take_names(fbx_path)
        if name == "monster_escaravelho_general":
            escaravelho_takes = takes
        print(f"[EXPORTED] {name}.fbx ({os.path.getsize(fbx_path)//1024} KB) | verts={pre_verts} bones={pre_bones} takes={takes}")

    if not only or "monster_escaravelho_general" in only:
        update_escaravelho_meta(escaravelho_takes)
    print("\n=== ALL GROUP B AUTHORING COMPLETE ===")


if __name__ == "__main__":
    main()
