#!/usr/bin/env python3
"""
AAA Full 6/7-Clip Animation Suite Authoring & Meta Patcher for Group E (Phase 3-6 Monsters & Bosses).

Targets ALL 10 Phase 3-6 FBXs in PlanetExplorer:
  1. FerrumIX/Bosses/boss_ferrum_siege_walker.fbx          (colossus, grounded, 7 clips incl. Skill2)
  2. FerrumIX/Monsters/monster_ferrum_rail_trooper.fbx     (biped,    grounded, 6 clips)
  3. FerrumIX/Monsters/monster_ferrum_smog_drone.fbx       (floating, float,    6 clips)
  4. NoZero/Bosses/boss_nozero_sentinel_of_yesterday.fbx   (colossus, grounded, 7 clips incl. Skill2)
  5. NoZero/Monsters/monster_nozero_crystal_crab.fbx       (creature, grounded, 6 clips)
  6. NoZero/Monsters/monster_nozero_loop_wraith.fbx        (floating, float,    6 clips)
  7. MiragemDeVidro/Bosses/boss_miragem_oracle_sphinx.fbx  (colossus, grounded, 7 clips incl. Skill2)
  8. MiragemDeVidro/Bosses/boss_miragem_psychic_parasite.fbx (floating, float,  7 clips incl. Skill2)
  9. SelvaVyr/Bosses/boss_vyr_bio_sovereign.fbx            (colossus, grounded, 7 clips incl. Skill2)
 10. SelvaVyr/Bosses/boss_vyr_corrupted_alchemist.fbx      (biped,    grounded, 7 clips incl. Skill2)

Preserves 100% of sculpted meshes, UVs, PBR materials, vertex weights, armature bone names,
and .fbx.meta GUIDs / externalObjects / materials.

Run with:
  env -u PYTHONPATH -u PYTHONHOME /usr/bin/blender --background --python \
      BlenderSource/Scripts/author_monster_anims_group_e_f3to6_aaa.py
"""
from __future__ import annotations

import json
import math
import re
import sys
from pathlib import Path
from typing import Callable, Dict, List, Optional, Tuple

import bpy
from mathutils import Euler, Matrix, Vector

REPO_ROOT = Path("/home/antigravity/maykecorrea/PlanetExplorer")
MODELS_ROOT = REPO_ROOT / "Game/Assets/Resources/Models"
AUDIT_OUT = Path("/tmp/anim_audit_e.json")

FPS = 30

# Exact clip frame counts (0..N inclusive => N frames @ 30fps)
CLIP_FRAMES: Dict[str, int] = {
    "Idle": 120,    # 4.0s loop
    "Walk": 36,     # 1.2s loop
    "Attack": 32,   # 1.07s return
    "Skill": 48,    # 1.6s return
    "Skill2": 54,   # 1.8s return (bosses only)
    "Hit": 18,      # 0.6s return
    "Death": 54,    # 1.8s hold collapse on floor
}
LOOP_CLIPS = {"Idle", "Walk"}

# Actor registry: (relative path from MODELS_ROOT, archetype, is_floating, is_boss)
ACTORS: List[Tuple[str, str, bool, bool]] = [
    ("FerrumIX/Bosses/boss_ferrum_siege_walker.fbx", "colossus", False, True),
    ("FerrumIX/Monsters/monster_ferrum_rail_trooper.fbx", "biped", False, False),
    ("FerrumIX/Monsters/monster_ferrum_smog_drone.fbx", "floating", True, False),
    ("NoZero/Bosses/boss_nozero_sentinel_of_yesterday.fbx", "colossus", False, True),
    ("NoZero/Monsters/monster_nozero_crystal_crab.fbx", "creature", False, False),
    ("NoZero/Monsters/monster_nozero_loop_wraith.fbx", "floating", True, False),
    ("MiragemDeVidro/Bosses/boss_miragem_oracle_sphinx.fbx", "colossus", False, True),
    ("MiragemDeVidro/Bosses/boss_miragem_psychic_parasite.fbx", "floating", True, True),
    ("SelvaVyr/Bosses/boss_vyr_bio_sovereign.fbx", "colossus", False, True),
    ("SelvaVyr/Bosses/boss_vyr_corrupted_alchemist.fbx", "biped", False, True),
]

# ---------------------------------------------------------------------------
# Smooth Analytic Curve Helpers (C1/C2 continuous, exact endpoints)
# ---------------------------------------------------------------------------
TAU = math.tau


def clamp01(x: float) -> float:
    return 0.0 if x <= 0.0 else (1.0 if x >= 1.0 else x)


def smooth(t: float) -> float:
    t = clamp01(t)
    return t * t * (3.0 - 2.0 * t)


def smoother(t: float) -> float:
    t = clamp01(t)
    return t * t * t * (t * (t * 6.0 - 15.0) + 10.0)


def lerp(a: float, b: float, t: float) -> float:
    return a + (b - a) * t


def seg(t: float, a: float, b: float) -> float:
    if b <= a:
        return 1.0 if t >= b else 0.0
    return smoother((t - a) / (b - a))


def env(t: float, a: float, b: float, c: float, d: float) -> float:
    """Smooth trapezoid envelope: 0 outside (a, d), 1 inside [b, c]."""
    if t <= a or t >= d:
        return 0.0
    if t < b:
        return seg(t, a, b)
    if t <= c:
        return 1.0
    return 1.0 - seg(t, c, d)


def pulse(t: float, a: float, peak: float, b: float) -> float:
    """Smooth bell curve: 0 at a and b, 1 at peak."""
    if t <= a or t >= b:
        return 0.0
    if t <= peak:
        return seg(t, a, peak)
    return 1.0 - seg(t, peak, b)


def snap_pulse(t: float, a: float, peak: float, b: float, sharpness: float = 1.6) -> float:
    """Fast attack snap rising to peak, smooth slower recovery."""
    if t <= a or t >= b:
        return 0.0
    if t <= peak:
        u = clamp01((t - a) / max(1e-6, peak - a))
        return 1.0 - (1.0 - u) ** sharpness
    return 1.0 - seg(t, peak, b)


def damped_recoil(t: float, peak_t: float = 0.16, freq: float = 2.5, decay: float = 4.2) -> float:
    """Crisp impact stagger with damped oscillation returning strictly to 0 at t=0 and t=1."""
    if t <= 0.0 or t >= 1.0:
        return 0.0
    fade_out = 1.0 - seg(t, 0.72, 1.0)
    if t < peak_t:
        return seg(t, 0.0, peak_t)
    u = (t - peak_t) / max(1e-6, 1.0 - peak_t)
    return math.exp(-decay * u) * math.cos(TAU * freq * u) * fade_out


def d2r(deg: float) -> float:
    return math.radians(deg)


def zero_pose(bone_names: List[str]) -> Dict[str, Tuple[Vector, Vector]]:
    return {bn: (Vector((0.0, 0.0, 0.0)), Vector((0.0, 0.0, 0.0))) for bn in bone_names}


def add_rot(pose: Dict[str, Tuple[Vector, Vector]], bn: str, rx_deg: float = 0.0, ry_deg: float = 0.0, rz_deg: float = 0.0) -> None:
    if bn in pose:
        loc, rot = pose[bn]
        pose[bn] = (loc, rot + Vector((d2r(rx_deg), d2r(ry_deg), d2r(rz_deg))))


def add_loc(pose: Dict[str, Tuple[Vector, Vector]], bn: str, dx: float = 0.0, dy: float = 0.0, dz: float = 0.0) -> None:
    if bn in pose:
        loc, rot = pose[bn]
        pose[bn] = (loc + Vector((dx, dy, dz)), rot)


# ---------------------------------------------------------------------------
# Armature-space -> Pose-bone local conversion
# Blender facing: -Y forward, +X right, +Z up.
# +rx: pitch forward (up->fwd), leg/arm back; -rx: lean back, leg/arm forward; +rx on Shin bends knee back.
# +ry: roll right (up->right), RAISES left arm/wing; -ry: roll left, RAISES right arm/wing.
# +rz: yaw right (fwd->right); -rz: yaw left.
# ---------------------------------------------------------------------------
def build_rest_matrices(arm_obj: bpy.types.Object) -> Dict[str, Matrix]:
    return {b.name: b.matrix_local.to_3x3().copy() for b in arm_obj.data.bones}


def apply_pose_world(
    arm_obj: bpy.types.Object,
    rest_mats: Dict[str, Matrix],
    pose: Dict[str, Tuple[Vector, Vector]],
    frame: int,
    insert_keys: bool = True,
) -> None:
    for bn, (loc_w, rot_w) in pose.items():
        pb = arm_obj.pose.bones[bn]
        B = rest_mats[bn]
        Bt = B.transposed()
        pb.rotation_mode = "XYZ"
        # Location in bone rest local frame
        loc_l = Bt @ loc_w
        pb.location = loc_l
        # Rotation delta in bone rest local frame: B^T * R_w * B
        R_w = Euler((rot_w.x, rot_w.y, rot_w.z), "XYZ").to_matrix()
        pb.rotation_euler = (Bt @ R_w @ B).to_euler("XYZ")
        if insert_keys:
            pb.keyframe_insert(data_path="location", frame=frame)
            pb.keyframe_insert(data_path="rotation_euler", frame=frame)


def compute_deformed_min_z(mesh_objs: List[bpy.types.Object]) -> float:
    deps = bpy.context.evaluated_depsgraph_get()
    min_z = 1e9
    for obj in mesh_objs:
        ev = obj.evaluated_get(deps)
        mesh = ev.to_mesh()
        mw = ev.matrix_world
        for v in mesh.vertices:
            wz = (mw @ v.co).z
            if wz < min_z:
                min_z = wz
        ev.to_mesh_clear()
    return min_z


# ---------------------------------------------------------------------------
# Species Choreography Builders
# Return (loc_w, rot_w) per bone at normalized t in [0, 1]
# ---------------------------------------------------------------------------
def pose_siege_walker(clip: str, t: float, h: float, bn_list: List[str]) -> Dict[str, Tuple[Vector, Vector]]:
    p = zero_pose(bn_list)
    ph = TAU * t
    s1, c1 = math.sin(ph), math.cos(ph)
    s2, c2 = math.sin(2.0 * ph), math.cos(2.0 * ph)

    if clip == "Idle":
        # Grounded heavy hydraulic reactor idle (ZERO Root.z lift!)
        breath = 0.5 - 0.5 * c2  # 2 heavy hydraulic cycles per 4s
        sway = s1
        scan = math.sin(ph - 0.35) * 0.7 + math.sin(2.0 * ph) * 0.3
        add_loc(p, "Pelvis", dx=0.012 * h * sway, dz=-0.012 * h * breath)
        add_rot(p, "Pelvis", rx_deg=1.8 * breath, ry_deg=2.2 * sway, rz_deg=3.0 * s1)
        add_rot(p, "Spine", rx_deg=4.2 * breath + 1.5, ry_deg=-1.8 * sway, rz_deg=4.0 * math.sin(ph - 0.3))
        add_rot(p, "UpperTorso", rx_deg=5.0 * breath, ry_deg=1.6 * sway, rz_deg=5.2 * math.sin(ph - 0.5))
        add_rot(p, "Head", rx_deg=3.5 * math.sin(2.0 * ph - 0.4), rz_deg=16.0 * scan)
        add_rot(p, "WingArm_L", rx_deg=-6.0 * breath - 2.0, ry_deg=7.5 * breath + 2.0 * sway, rz_deg=-4.5 * s1)
        add_rot(p, "WingArmTip_L", rx_deg=-9.5 * math.sin(2.0 * ph - 0.6), ry_deg=8.0 * breath)
        add_rot(p, "WingArm_R", rx_deg=-6.0 * breath - 2.0, ry_deg=-7.5 * breath + 2.0 * sway, rz_deg=4.5 * s1)
        add_rot(p, "WingArmTip_R", rx_deg=-9.5 * math.sin(2.0 * ph - 0.5), ry_deg=-8.0 * breath)
        # Subtle weight brace keeping feet planted
        add_rot(p, "Leg_L", rx_deg=2.2 * breath, ry_deg=-1.5 * sway)
        add_rot(p, "Leg_R", rx_deg=2.2 * breath, ry_deg=-1.5 * sway)

    elif clip == "Walk":
        # Heavy industrial mech stomp
        stomp = abs(s1)
        impact = max(0.0, math.cos(2.0 * ph - 0.5))
        add_loc(p, "Root", dz=0.014 * h * (1.0 - c2))
        add_loc(p, "Pelvis", dx=0.025 * h * s1, dz=-0.028 * h * impact)
        add_rot(p, "Pelvis", rx_deg=5.0 + 4.0 * impact, ry_deg=-5.5 * s1, rz_deg=-7.0 * s1)
        add_rot(p, "Spine", rx_deg=4.5 + 3.5 * impact, ry_deg=3.5 * s1, rz_deg=6.0 * s1)
        add_rot(p, "UpperTorso", rx_deg=3.0 + 3.0 * impact, ry_deg=2.5 * s1, rz_deg=7.5 * s1)
        add_rot(p, "Head", rx_deg=-5.0 - 2.5 * impact, rz_deg=-5.0 * s1)
        add_rot(p, "Leg_L", rx_deg=-26.0 * s1 - 4.0 * max(0.0, c1))
        add_rot(p, "Leg_R", rx_deg=26.0 * s1 - 4.0 * max(0.0, -c1))
        add_rot(p, "WingArm_L", rx_deg=18.0 * s1 - 6.0, ry_deg=6.0 + 5.0 * stomp)
        add_rot(p, "WingArmTip_L", rx_deg=10.0 * math.sin(ph - 0.5), ry_deg=7.0 * stomp)
        add_rot(p, "WingArm_R", rx_deg=-18.0 * s1 - 6.0, ry_deg=-6.0 - 5.0 * stomp)
        add_rot(p, "WingArmTip_R", rx_deg=-10.0 * math.sin(ph - 0.5), ry_deg=-7.0 * stomp)

    elif clip == "Attack":
        # Heavy brace -> dual-cannon punch blast -> hydraulic recoil
        wind = pulse(t, 0.0, 0.30, 0.48)
        blast = snap_pulse(t, 0.34, 0.44, 0.85, sharpness=2.2)
        rec = pulse(t, 0.42, 0.52, 0.92)
        add_loc(p, "Pelvis", dy=0.045 * h * rec - 0.02 * h * wind, dz=-0.04 * h * env(t, 0.1, 0.35, 0.55, 0.95))
        add_rot(p, "Pelvis", rx_deg=6.0 * wind + 8.0 * blast)
        add_rot(p, "Spine", rx_deg=-10.0 * wind + 14.0 * blast - 6.0 * rec)
        add_rot(p, "UpperTorso", rx_deg=-12.0 * wind + 10.0 * blast - 8.0 * rec)
        add_rot(p, "Head", rx_deg=8.0 * wind - 10.0 * blast + 6.0 * rec)
        add_rot(p, "WingArm_L", rx_deg=-22.0 * wind - 38.0 * blast + 18.0 * rec, ry_deg=18.0 * wind + 8.0 * blast)
        add_rot(p, "WingArmTip_L", rx_deg=-18.0 * blast + 26.0 * rec, ry_deg=14.0 * wind)
        add_rot(p, "WingArm_R", rx_deg=-22.0 * wind - 38.0 * blast + 18.0 * rec, ry_deg=-18.0 * wind - 8.0 * blast)
        add_rot(p, "WingArmTip_R", rx_deg=-18.0 * blast + 26.0 * rec, ry_deg=-14.0 * wind)
        add_rot(p, "Leg_L", rx_deg=-10.0 * env(t, 0.05, 0.32, 0.60, 0.98))
        add_rot(p, "Leg_R", rx_deg=10.0 * env(t, 0.05, 0.32, 0.60, 0.98))

    elif clip == "Skill":
        # Rail Barrage: locked stance + 3 alternating cannon blasts
        brace = env(t, 0.0, 0.20, 0.80, 1.0)
        b1 = snap_pulse(t, 0.24, 0.30, 0.44, 2.4)
        b2 = snap_pulse(t, 0.40, 0.46, 0.60, 2.4)
        b3 = snap_pulse(t, 0.56, 0.63, 0.84, 2.2)
        add_loc(p, "Pelvis", dz=-0.065 * h * brace, dy=0.03 * h * (b1 + b2 + b3 * 1.4))
        add_rot(p, "Pelvis", rx_deg=10.0 * brace, rz_deg=7.0 * (b1 - b2))
        add_rot(p, "Spine", rx_deg=12.0 * brace - 8.0 * b3, rz_deg=12.0 * (b1 - b2))
        add_rot(p, "UpperTorso", rx_deg=8.0 * brace - 10.0 * b3, rz_deg=14.0 * (b1 - b2))
        add_rot(p, "Head", rx_deg=-10.0 * brace, rz_deg=-10.0 * (b1 - b2))
        add_rot(p, "WingArm_L", rx_deg=-35.0 * brace + 24.0 * b1 + 28.0 * b3, ry_deg=12.0 * brace + 10.0 * b1)
        add_rot(p, "WingArmTip_L", rx_deg=28.0 * b1 + 32.0 * b3, ry_deg=10.0 * brace)
        add_rot(p, "WingArm_R", rx_deg=-35.0 * brace + 24.0 * b2 + 28.0 * b3, ry_deg=-12.0 * brace - 10.0 * b2)
        add_rot(p, "WingArmTip_R", rx_deg=28.0 * b2 + 32.0 * b3, ry_deg=-10.0 * brace)
        add_rot(p, "Leg_L", rx_deg=-14.0 * brace)
        add_rot(p, "Leg_R", rx_deg=14.0 * brace)

    elif clip == "Skill2":
        # Siege Shockwave: hydraulic crouch -> skyward spread -> crushing plasma slam
        crouch = pulse(t, 0.0, 0.22, 0.40)
        rise = pulse(t, 0.22, 0.42, 0.58)
        slam = env(t, 0.50, 0.60, 0.78, 1.0)
        shake = math.sin(10.0 * math.pi * t) * pulse(t, 0.56, 0.66, 0.84)
        add_loc(p, "Pelvis", dz=-0.11 * h * crouch + 0.025 * h * rise - 0.12 * h * slam)
        add_rot(p, "Pelvis", rx_deg=14.0 * crouch - 10.0 * rise + 20.0 * slam)
        add_rot(p, "Spine", rx_deg=18.0 * crouch - 22.0 * rise + 26.0 * slam + 4.0 * shake, ry_deg=5.0 * shake)
        add_rot(p, "UpperTorso", rx_deg=12.0 * crouch - 18.0 * rise + 18.0 * slam, rz_deg=18.0 * math.sin(TAU * clamp01((t - 0.18) / 0.52)) * env(t, 0.18, 0.28, 0.60, 0.76))
        add_rot(p, "Head", rx_deg=-16.0 * rise + 22.0 * slam, rz_deg=10.0 * shake)
        add_rot(p, "WingArm_L", rx_deg=14.0 * crouch - 30.0 * rise + 28.0 * slam, ry_deg=14.0 * crouch + 52.0 * rise - 10.0 * slam + 10.0 * shake)
        add_rot(p, "WingArmTip_L", ry_deg=36.0 * rise - 20.0 * slam, rx_deg=26.0 * slam)
        add_rot(p, "WingArm_R", rx_deg=14.0 * crouch - 30.0 * rise + 28.0 * slam, ry_deg=-14.0 * crouch - 52.0 * rise + 10.0 * slam - 10.0 * shake)
        add_rot(p, "WingArmTip_R", ry_deg=-36.0 * rise + 20.0 * slam, rx_deg=26.0 * slam)
        add_rot(p, "Leg_L", rx_deg=-18.0 * crouch - 16.0 * slam)
        add_rot(p, "Leg_R", rx_deg=16.0 * crouch + 12.0 * slam)

    elif clip == "Hit":
        r = damped_recoil(t, peak_t=0.18, freq=2.2, decay=3.8)
        add_loc(p, "Pelvis", dy=0.045 * h * max(0.0, r), dz=-0.025 * h * abs(r))
        add_rot(p, "Pelvis", rx_deg=-9.0 * r, ry_deg=6.0 * r)
        add_rot(p, "Spine", rx_deg=-15.0 * r, rz_deg=-12.0 * r)
        add_rot(p, "UpperTorso", rx_deg=-12.0 * r, rz_deg=-14.0 * r)
        add_rot(p, "Head", rx_deg=-18.0 * r, rz_deg=16.0 * r)
        add_rot(p, "WingArm_L", ry_deg=22.0 * r, rx_deg=14.0 * r)
        add_rot(p, "WingArmTip_L", ry_deg=18.0 * r)
        add_rot(p, "WingArm_R", ry_deg=-26.0 * r, rx_deg=18.0 * r)
        add_rot(p, "WingArmTip_R", ry_deg=-20.0 * r)

    elif clip == "Death":
        spasm = pulse(t, 0.0, 0.14, 0.30)
        kneel = seg(t, 0.16, 0.56)
        topple = seg(t, 0.42, 0.88)
        jitter = math.sin(14.0 * math.pi * t) * pulse(t, 0.05, 0.16, 0.32)
        add_loc(p, "Root", dz=-0.22 * h * kneel - 0.16 * h * topple)
        add_rot(p, "Root", rx_deg=48.0 * topple, ry_deg=16.0 * topple)
        add_rot(p, "Pelvis", rx_deg=-14.0 * spasm + 18.0 * kneel + 8.0 * jitter)
        add_rot(p, "Spine", rx_deg=-18.0 * spasm + 22.0 * kneel + 14.0 * topple + 6.0 * jitter, ry_deg=10.0 * topple)
        add_rot(p, "UpperTorso", rx_deg=18.0 * kneel + 12.0 * topple, rz_deg=-14.0 * topple)
        add_rot(p, "Head", rx_deg=-22.0 * spasm + 34.0 * kneel + 14.0 * topple, rz_deg=24.0 * topple)
        add_rot(p, "WingArm_L", rx_deg=26.0 * kneel + 22.0 * topple, ry_deg=28.0 * spasm - 34.0 * topple)
        add_rot(p, "WingArmTip_L", rx_deg=24.0 * topple, ry_deg=-22.0 * topple)
        add_rot(p, "WingArm_R", rx_deg=18.0 * kneel + 30.0 * topple, ry_deg=-24.0 * spasm + 28.0 * topple)
        add_rot(p, "WingArmTip_R", rx_deg=28.0 * topple, ry_deg=20.0 * topple)
        add_rot(p, "Leg_L", rx_deg=-42.0 * kneel - 12.0 * topple, ry_deg=-14.0 * topple)
        add_rot(p, "Leg_R", rx_deg=32.0 * kneel + 16.0 * topple, ry_deg=16.0 * topple)
    return p


def pose_sentinel_of_yesterday(clip: str, t: float, h: float, bn_list: List[str]) -> Dict[str, Tuple[Vector, Vector]]:
    p = zero_pose(bn_list)
    ph = TAU * t
    s1, c1 = math.sin(ph), math.cos(ph)
    s2, c2 = math.sin(2.0 * ph), math.cos(2.0 * ph)

    if clip == "Idle":
        # Stately clockwork pendulum poise (ZERO Root.z lift!)
        tick = 0.5 - 0.5 * c2
        pend = s1
        add_loc(p, "Pelvis", dx=0.01 * h * pend, dz=-0.010 * h * tick)
        add_rot(p, "Pelvis", ry_deg=2.2 * pend, rz_deg=4.0 * s1)
        add_rot(p, "Spine", rx_deg=3.5 * tick, ry_deg=-2.6 * pend, rz_deg=5.0 * math.sin(ph - 0.35))
        add_rot(p, "UpperTorso", rx_deg=4.5 * tick, ry_deg=2.0 * pend, rz_deg=6.0 * math.sin(ph - 0.55))
        add_rot(p, "Head", rx_deg=4.5 * s2, ry_deg=4.0 * math.sin(ph - 0.7), rz_deg=18.0 * math.sin(ph - 0.25))
        add_rot(p, "WingArm_L", rx_deg=6.0 * pend, ry_deg=10.0 * tick + 5.0 * s1, rz_deg=4.0 * c1)
        add_rot(p, "WingArmTip_L", rx_deg=10.0 * math.sin(ph - 0.6), ry_deg=12.0 * math.sin(2.0 * ph - 0.5))
        add_rot(p, "WingArm_R", rx_deg=-6.0 * pend, ry_deg=-10.0 * tick + 5.0 * s1, rz_deg=-4.0 * c1)
        add_rot(p, "WingArmTip_R", rx_deg=-10.0 * math.sin(ph - 0.6), ry_deg=-12.0 * math.sin(2.0 * ph - 0.5))
        add_rot(p, "Leg_L", rx_deg=1.8 * tick)
        add_rot(p, "Leg_R", rx_deg=-1.8 * tick)

    elif clip == "Walk":
        add_loc(p, "Root", dz=0.012 * h * (1.0 - c2))
        add_loc(p, "Pelvis", dx=0.022 * h * s1, dz=-0.022 * h * (0.5 - 0.5 * c2))
        add_rot(p, "Pelvis", rx_deg=3.5, ry_deg=-5.0 * s1, rz_deg=-8.5 * s1)
        add_rot(p, "Spine", rx_deg=4.0, ry_deg=4.0 * s1, rz_deg=8.0 * s1)
        add_rot(p, "UpperTorso", rx_deg=3.5, ry_deg=2.5 * s1, rz_deg=9.0 * s1)
        add_rot(p, "Head", rx_deg=-4.0, rz_deg=-7.0 * s1)
        add_rot(p, "Leg_L", rx_deg=-28.0 * s1)
        add_rot(p, "Leg_R", rx_deg=28.0 * s1)
        add_rot(p, "WingArm_L", rx_deg=22.0 * s1, ry_deg=12.0 + 7.0 * c1)
        add_rot(p, "WingArmTip_L", rx_deg=12.0 * math.sin(ph - 0.5), ry_deg=10.0 * c1)
        add_rot(p, "WingArm_R", rx_deg=-22.0 * s1, ry_deg=-12.0 - 7.0 * c1)
        add_rot(p, "WingArmTip_R", rx_deg=-12.0 * math.sin(ph - 0.5), ry_deg=-10.0 * c1)

    elif clip == "Attack":
        # Towering diagonal clock-blade cleave
        wind = pulse(t, 0.0, 0.34, 0.52)
        cleave = snap_pulse(t, 0.38, 0.52, 0.88, 2.3)
        add_loc(p, "Pelvis", dz=-0.04 * h * cleave)
        add_rot(p, "Pelvis", rz_deg=14.0 * wind - 18.0 * cleave, rx_deg=8.0 * cleave)
        add_rot(p, "Spine", rz_deg=18.0 * wind - 24.0 * cleave, rx_deg=-10.0 * wind + 18.0 * cleave)
        add_rot(p, "UpperTorso", rz_deg=20.0 * wind - 26.0 * cleave, rx_deg=-8.0 * wind + 14.0 * cleave)
        add_rot(p, "Head", rz_deg=-14.0 * wind + 12.0 * cleave, rx_deg=8.0 * wind - 10.0 * cleave)
        add_rot(p, "WingArm_R", rx_deg=-38.0 * wind + 26.0 * cleave, ry_deg=-48.0 * wind + 22.0 * cleave, rz_deg=26.0 * wind - 38.0 * cleave)
        add_rot(p, "WingArmTip_R", ry_deg=-28.0 * wind + 18.0 * cleave, rx_deg=-24.0 * cleave)
        add_rot(p, "WingArm_L", ry_deg=18.0 * wind + 26.0 * cleave, rx_deg=16.0 * cleave)
        add_rot(p, "WingArmTip_L", ry_deg=16.0 * cleave)
        add_rot(p, "Leg_L", rx_deg=-14.0 * cleave)
        add_rot(p, "Leg_R", rx_deg=12.0 * wind + 12.0 * cleave)

    elif clip == "Skill":
        # Chrono Pulse: compress inward -> dramatic radiant release
        coil = pulse(t, 0.0, 0.36, 0.54)
        burst = snap_pulse(t, 0.42, 0.58, 0.96, 2.2)
        add_loc(p, "Pelvis", dz=-0.075 * h * coil + 0.02 * h * burst)
        add_rot(p, "Spine", rx_deg=22.0 * coil - 18.0 * burst)
        add_rot(p, "UpperTorso", rx_deg=18.0 * coil - 20.0 * burst)
        add_rot(p, "Head", rx_deg=20.0 * coil - 26.0 * burst)
        add_rot(p, "WingArm_L", rx_deg=-40.0 * coil + 12.0 * burst, ry_deg=-16.0 * coil + 54.0 * burst, rz_deg=28.0 * coil - 24.0 * burst)
        add_rot(p, "WingArmTip_L", rz_deg=32.0 * coil - 18.0 * burst, ry_deg=28.0 * burst)
        add_rot(p, "WingArm_R", rx_deg=-40.0 * coil + 12.0 * burst, ry_deg=16.0 * coil - 54.0 * burst, rz_deg=-28.0 * coil + 24.0 * burst)
        add_rot(p, "WingArmTip_R", rz_deg=-32.0 * coil + 18.0 * burst, ry_deg=-28.0 * burst)
        add_rot(p, "Leg_L", rx_deg=-14.0 * coil)
        add_rot(p, "Leg_R", rx_deg=14.0 * coil)

    elif clip == "Skill2":
        # Shattered Hourglass: opposing temporal arc charge -> colossal double-slam
        crouch = pulse(t, 0.0, 0.24, 0.42)
        soar = pulse(t, 0.24, 0.46, 0.64)
        slam = env(t, 0.54, 0.65, 0.80, 1.0)
        spin = math.sin(TAU * clamp01((t - 0.14) / 0.48)) * env(t, 0.14, 0.26, 0.58, 0.72)
        add_loc(p, "Pelvis", dz=-0.10 * h * crouch + 0.03 * h * soar - 0.11 * h * slam)
        add_rot(p, "Pelvis", rz_deg=22.0 * spin, rx_deg=10.0 * crouch + 16.0 * slam)
        add_rot(p, "Spine", rz_deg=-18.0 * spin, rx_deg=16.0 * crouch - 24.0 * soar + 28.0 * slam)
        add_rot(p, "UpperTorso", rx_deg=-20.0 * soar + 20.0 * slam, rz_deg=24.0 * spin)
        add_rot(p, "Head", rx_deg=-22.0 * soar + 26.0 * slam)
        add_rot(p, "WingArm_L", ry_deg=58.0 * soar - 8.0 * slam, rx_deg=-34.0 * soar + 32.0 * slam, rz_deg=-20.0 * spin)
        add_rot(p, "WingArmTip_L", ry_deg=34.0 * soar - 20.0 * slam, rx_deg=28.0 * slam)
        add_rot(p, "WingArm_R", ry_deg=-58.0 * soar + 8.0 * slam, rx_deg=-34.0 * soar + 32.0 * slam, rz_deg=20.0 * spin)
        add_rot(p, "WingArmTip_R", ry_deg=-34.0 * soar + 20.0 * slam, rx_deg=28.0 * slam)
        add_rot(p, "Leg_L", rx_deg=-18.0 * crouch - 14.0 * slam)
        add_rot(p, "Leg_R", rx_deg=16.0 * crouch + 14.0 * slam)

    elif clip == "Hit":
        r = damped_recoil(t, 0.17, 2.3, 3.8)
        add_loc(p, "Pelvis", dy=0.04 * h * max(0.0, r))
        add_rot(p, "Pelvis", rx_deg=-8.0 * r, ry_deg=-5.0 * r)
        add_rot(p, "Spine", rx_deg=-14.0 * r, rz_deg=14.0 * r)
        add_rot(p, "UpperTorso", rx_deg=-12.0 * r, rz_deg=15.0 * r)
        add_rot(p, "Head", rx_deg=-18.0 * r, rz_deg=-18.0 * r)
        add_rot(p, "WingArm_L", ry_deg=28.0 * r, rx_deg=14.0 * r)
        add_rot(p, "WingArmTip_L", ry_deg=20.0 * r)
        add_rot(p, "WingArm_R", ry_deg=-24.0 * r, rx_deg=14.0 * r)
        add_rot(p, "WingArmTip_R", ry_deg=-20.0 * r)

    elif clip == "Death":
        twitch = math.sin(10.0 * math.pi * t) * pulse(t, 0.0, 0.12, 0.28)
        arch = pulse(t, 0.05, 0.26, 0.52)
        fall = seg(t, 0.30, 0.86)
        add_loc(p, "Root", dz=-0.30 * h * fall)
        add_rot(p, "Root", rx_deg=56.0 * fall, ry_deg=-22.0 * fall)
        add_rot(p, "Spine", rx_deg=-22.0 * arch + 20.0 * fall + 5.0 * twitch)
        add_rot(p, "UpperTorso", rx_deg=-14.0 * arch + 16.0 * fall, rz_deg=18.0 * fall)
        add_rot(p, "Head", rx_deg=-24.0 * arch + 30.0 * fall, rz_deg=-22.0 * fall)
        add_rot(p, "WingArm_L", ry_deg=34.0 * arch - 24.0 * fall, rx_deg=26.0 * fall + 8.0 * twitch)
        add_rot(p, "WingArmTip_L", ry_deg=-26.0 * fall, rx_deg=20.0 * fall)
        add_rot(p, "WingArm_R", ry_deg=-34.0 * arch + 20.0 * fall, rx_deg=24.0 * fall - 8.0 * twitch)
        add_rot(p, "WingArmTip_R", ry_deg=26.0 * fall, rx_deg=20.0 * fall)
        add_rot(p, "Leg_L", rx_deg=-32.0 * fall, ry_deg=-16.0 * fall)
        add_rot(p, "Leg_R", rx_deg=22.0 * fall, ry_deg=18.0 * fall)
    return p


def pose_oracle_sphinx(clip: str, t: float, h: float, bn_list: List[str]) -> Dict[str, Tuple[Vector, Vector]]:
    p = zero_pose(bn_list)
    ph = TAU * t
    s1, c1 = math.sin(ph), math.cos(ph)
    s2, c2 = math.sin(2.0 * ph), math.cos(2.0 * ph)

    if clip == "Idle":
        # Regal porcelain-and-gold winged sphinx idle (ZERO Root.z lift!)
        breath = 0.5 - 0.5 * c2
        wing_wave = math.sin(ph)
        add_loc(p, "Pelvis", dx=0.01 * h * s1, dz=-0.011 * h * breath)
        add_rot(p, "Pelvis", rx_deg=1.5 * breath, ry_deg=1.8 * s1)
        add_rot(p, "Spine", rx_deg=-3.0 * breath + 2.0, ry_deg=-1.5 * s1, rz_deg=3.5 * s1)
        add_rot(p, "UpperTorso", rx_deg=-4.5 * breath, rz_deg=4.5 * math.sin(ph - 0.35))
        add_rot(p, "Head", rx_deg=4.0 * math.sin(2.0 * ph - 0.3), ry_deg=3.5 * s1, rz_deg=16.0 * math.sin(ph - 0.5))
        add_rot(p, "WingArm_L", rx_deg=-4.0 * breath, ry_deg=14.0 * breath + 6.0 * wing_wave, rz_deg=3.5 * s1)
        add_rot(p, "WingArmTip_L", ry_deg=16.0 * math.sin(2.0 * ph - 0.7) + 6.0 * wing_wave, rx_deg=-6.0 * breath)
        add_rot(p, "WingArm_R", rx_deg=-4.0 * breath, ry_deg=-14.0 * breath - 6.0 * wing_wave, rz_deg=-3.5 * s1)
        add_rot(p, "WingArmTip_R", ry_deg=-16.0 * math.sin(2.0 * ph - 0.7) - 6.0 * wing_wave, rx_deg=-6.0 * breath)
        add_rot(p, "Leg_L", rx_deg=1.6 * breath)
        add_rot(p, "Leg_R", rx_deg=1.6 * breath)

    elif clip == "Walk":
        add_loc(p, "Root", dz=0.015 * h * (1.0 - c2))
        add_loc(p, "Pelvis", dx=0.02 * h * s1, dz=-0.024 * h * (0.5 - 0.5 * c2))
        add_rot(p, "Pelvis", rx_deg=4.0, ry_deg=-4.5 * s1, rz_deg=-6.5 * s1)
        add_rot(p, "Spine", rx_deg=3.5, ry_deg=3.5 * s1, rz_deg=6.0 * s1)
        add_rot(p, "UpperTorso", rx_deg=3.0, ry_deg=2.5 * s1, rz_deg=7.0 * s1)
        add_rot(p, "Head", rx_deg=-5.0, rz_deg=-6.0 * s1)
        add_rot(p, "Leg_L", rx_deg=-26.0 * s1)
        add_rot(p, "Leg_R", rx_deg=26.0 * s1)
        add_rot(p, "WingArm_L", ry_deg=16.0 + 12.0 * c1, rx_deg=14.0 * s1)
        add_rot(p, "WingArmTip_L", ry_deg=14.0 * math.sin(ph - 0.6))
        add_rot(p, "WingArm_R", ry_deg=-16.0 - 12.0 * c1, rx_deg=-14.0 * s1)
        add_rot(p, "WingArmTip_R", ry_deg=-14.0 * math.sin(ph - 0.6))

    elif clip == "Attack":
        wind = pulse(t, 0.0, 0.30, 0.48)
        strike = snap_pulse(t, 0.34, 0.48, 0.86, 2.3)
        add_loc(p, "Pelvis", dy=-0.05 * h * strike, dz=-0.04 * h * strike)
        add_rot(p, "Pelvis", rx_deg=-6.0 * wind + 10.0 * strike, rz_deg=12.0 * wind - 14.0 * strike)
        add_rot(p, "Spine", rx_deg=-12.0 * wind + 20.0 * strike, rz_deg=14.0 * wind - 20.0 * strike)
        add_rot(p, "UpperTorso", rx_deg=-10.0 * wind + 16.0 * strike, rz_deg=16.0 * wind - 20.0 * strike)
        add_rot(p, "Head", rx_deg=-10.0 * wind + 22.0 * strike)
        add_rot(p, "WingArm_R", ry_deg=-42.0 * wind + 16.0 * strike, rx_deg=-28.0 * wind - 30.0 * strike)
        add_rot(p, "WingArmTip_R", ry_deg=-30.0 * wind + 18.0 * strike)
        add_rot(p, "WingArm_L", ry_deg=26.0 * wind + 20.0 * strike, rx_deg=16.0 * strike)
        add_rot(p, "WingArmTip_L", ry_deg=22.0 * wind)
        add_rot(p, "Leg_L", rx_deg=-12.0 * strike)
        add_rot(p, "Leg_R", rx_deg=12.0 * strike)

    elif clip == "Skill":
        # Oracle Beam: spread glass wings sky-high, lock & project beam
        open_w = env(t, 0.0, 0.24, 0.78, 1.0)
        beam = env(t, 0.28, 0.38, 0.72, 0.90)
        vib = math.sin(16.0 * math.pi * t) * beam
        add_loc(p, "Pelvis", dz=-0.045 * h * open_w)
        add_rot(p, "Spine", rx_deg=-16.0 * open_w + 10.0 * beam + 2.5 * vib)
        add_rot(p, "UpperTorso", rx_deg=-14.0 * open_w + 12.0 * beam)
        add_rot(p, "Head", rx_deg=-18.0 * open_w + 22.0 * beam + 3.0 * vib)
        add_rot(p, "WingArm_L", ry_deg=48.0 * open_w + 4.0 * vib, rx_deg=-18.0 * open_w)
        add_rot(p, "WingArmTip_L", ry_deg=32.0 * open_w, rx_deg=-14.0 * beam)
        add_rot(p, "WingArm_R", ry_deg=-48.0 * open_w - 4.0 * vib, rx_deg=-18.0 * open_w)
        add_rot(p, "WingArmTip_R", ry_deg=-32.0 * open_w, rx_deg=-14.0 * beam)
        add_rot(p, "Leg_L", rx_deg=-12.0 * open_w)
        add_rot(p, "Leg_R", rx_deg=12.0 * open_w)

    elif clip == "Skill2":
        # Mirage Cataclysm: cocoon fold -> colossal wingspan eruption -> double wing slam
        fold = pulse(t, 0.0, 0.24, 0.42)
        erupt = pulse(t, 0.24, 0.46, 0.66)
        slam = env(t, 0.54, 0.65, 0.80, 1.0)
        add_loc(p, "Pelvis", dz=-0.10 * h * fold + 0.025 * h * erupt - 0.11 * h * slam)
        add_rot(p, "Spine", rx_deg=24.0 * fold - 28.0 * erupt + 26.0 * slam)
        add_rot(p, "UpperTorso", rx_deg=18.0 * fold - 20.0 * erupt + 18.0 * slam)
        add_rot(p, "Head", rx_deg=22.0 * fold - 32.0 * erupt + 22.0 * slam)
        add_rot(p, "WingArm_L", ry_deg=-22.0 * fold + 64.0 * erupt - 12.0 * slam, rx_deg=-38.0 * fold + 30.0 * slam)
        add_rot(p, "WingArmTip_L", ry_deg=-24.0 * fold + 42.0 * erupt - 18.0 * slam)
        add_rot(p, "WingArm_R", ry_deg=22.0 * fold - 64.0 * erupt + 12.0 * slam, rx_deg=-38.0 * fold + 30.0 * slam)
        add_rot(p, "WingArmTip_R", ry_deg=24.0 * fold - 42.0 * erupt + 18.0 * slam)
        add_rot(p, "Leg_L", rx_deg=-18.0 * fold - 14.0 * slam)
        add_rot(p, "Leg_R", rx_deg=16.0 * fold + 14.0 * slam)

    elif clip == "Hit":
        r = damped_recoil(t, 0.16, 2.3, 3.8)
        add_loc(p, "Pelvis", dy=0.04 * h * max(0.0, r))
        add_rot(p, "Spine", rx_deg=-13.0 * r, rz_deg=-12.0 * r)
        add_rot(p, "UpperTorso", rx_deg=-10.0 * r, rz_deg=-12.0 * r)
        add_rot(p, "Head", rx_deg=-16.0 * r, rz_deg=20.0 * r)
        add_rot(p, "WingArm_L", ry_deg=28.0 * r, rx_deg=12.0 * r)
        add_rot(p, "WingArmTip_L", ry_deg=22.0 * r)
        add_rot(p, "WingArm_R", ry_deg=-28.0 * r, rx_deg=12.0 * r)
        add_rot(p, "WingArmTip_R", ry_deg=-22.0 * r)

    elif clip == "Death":
        # Grounded belly collapse with wings folding down around the flanks (height ~2.18m, <= 2.3m).
        # Avoid pitching Root forward (+rx) which lifts the rear wings/tail and triggers huge upward floor fix.
        shudder = math.sin(14.0 * math.pi * t) * pulse(t, 0.0, 0.13, 0.28)
        fall = seg(t, 0.18, 0.86)
        add_rot(p, "Root", rz_deg=-4.0 * fall)
        add_loc(p, "Pelvis", dz=-0.156 * h * fall)
        add_rot(p, "Pelvis", ry_deg=1.5 * shudder)
        add_loc(p, "Spine", dz=-0.055 * h * fall)
        add_rot(p, "Spine", rx_deg=2.5 * shudder, rz_deg=4.0 * fall)
        add_loc(p, "UpperTorso", dz=-0.081 * h * fall)
        add_rot(p, "UpperTorso", rz_deg=4.0 * fall)
        add_loc(p, "Head", dx=0.006 * h * fall, dy=-0.052 * h * fall, dz=-0.174 * h * fall)
        add_rot(p, "Head", rx_deg=30.0 * fall + 4.0 * shudder, ry_deg=22.0 * fall, rz_deg=-22.0 * fall)
        add_loc(p, "WingArm_L", dz=-0.069 * h * fall)
        add_rot(p, "WingArm_L", rx_deg=-38.0 * fall, ry_deg=-82.0 * fall - 10.0 * shudder, rz_deg=-10.0 * fall)
        add_rot(p, "WingArmTip_L", rx_deg=-20.0 * fall, ry_deg=-24.0 * fall - 8.0 * shudder, rz_deg=-6.0 * fall)
        add_loc(p, "WingArm_R", dz=-0.069 * h * fall)
        add_rot(p, "WingArm_R", rx_deg=-36.0 * fall, ry_deg=78.0 * fall + 10.0 * shudder, rz_deg=10.0 * fall)
        add_rot(p, "WingArmTip_R", rx_deg=-18.0 * fall, ry_deg=22.0 * fall + 8.0 * shudder, rz_deg=6.0 * fall)
        add_loc(p, "Leg_L", dz=0.139 * h * fall)
        add_rot(p, "Leg_L", ry_deg=56.0 * fall, rz_deg=4.0 * fall)
        add_loc(p, "Leg_R", dz=0.139 * h * fall)
        add_rot(p, "Leg_R", ry_deg=-56.0 * fall, rz_deg=-4.0 * fall)
    return p


def pose_bio_sovereign(clip: str, t: float, h: float, bn_list: List[str]) -> Dict[str, Tuple[Vector, Vector]]:
    p = zero_pose(bn_list)
    ph = TAU * t
    s1, c1 = math.sin(ph), math.cos(ph)
    s2, c2 = math.sin(2.0 * ph), math.cos(2.0 * ph)

    if clip == "Idle":
        # Living bioluminescent botanical sovereign breathing (ZERO Root.z lift!)
        b = 0.5 - 0.5 * c2
        sway = s1
        add_loc(p, "Pelvis", dx=0.014 * h * sway, dz=-0.012 * h * b)
        add_rot(p, "Pelvis", ry_deg=2.6 * sway, rx_deg=2.2 * b)
        add_rot(p, "Spine", rx_deg=-4.2 * b + 1.8, ry_deg=-2.2 * sway, rz_deg=4.5 * math.sin(ph - 0.3))
        add_rot(p, "UpperTorso", rx_deg=-5.0 * b, ry_deg=2.4 * sway, rz_deg=5.5 * math.sin(ph - 0.55))
        add_rot(p, "Head", rx_deg=6.0 * math.sin(2.0 * ph - 0.4), rz_deg=17.0 * math.sin(ph - 0.4))
        add_rot(p, "WingArm_L", rx_deg=-6.0 * b, ry_deg=14.0 * b + 7.0 * math.sin(ph - 0.25))
        add_rot(p, "WingArmTip_L", ry_deg=18.0 * math.sin(ph - 0.8), rx_deg=-8.0 * b)
        add_rot(p, "WingArm_R", rx_deg=-6.0 * b, ry_deg=-14.0 * b - 7.0 * math.sin(ph - 0.15))
        add_rot(p, "WingArmTip_R", ry_deg=-18.0 * math.sin(ph - 0.7), rx_deg=-8.0 * b)
        add_rot(p, "Leg_L", rx_deg=2.0 * b)
        add_rot(p, "Leg_R", rx_deg=2.0 * b)

    elif clip == "Walk":
        add_loc(p, "Root", dz=0.014 * h * (1.0 - c2))
        add_loc(p, "Pelvis", dx=0.025 * h * s1, dz=-0.024 * h * (0.5 - 0.5 * c2))
        add_rot(p, "Pelvis", rx_deg=4.5, ry_deg=-5.5 * s1, rz_deg=-7.5 * s1)
        add_rot(p, "Spine", rx_deg=4.5, ry_deg=4.0 * s1, rz_deg=7.5 * s1)
        add_rot(p, "UpperTorso", rx_deg=4.0, ry_deg=3.0 * s1, rz_deg=8.0 * s1)
        add_rot(p, "Head", rx_deg=-5.0, rz_deg=-6.5 * s1)
        add_rot(p, "Leg_L", rx_deg=-28.0 * s1)
        add_rot(p, "Leg_R", rx_deg=28.0 * s1)
        add_rot(p, "WingArm_L", ry_deg=14.0 + 10.0 * c1, rx_deg=18.0 * s1)
        add_rot(p, "WingArmTip_L", ry_deg=15.0 * math.sin(ph - 0.7), rx_deg=10.0 * s1)
        add_rot(p, "WingArm_R", ry_deg=-14.0 - 10.0 * c1, rx_deg=-18.0 * s1)
        add_rot(p, "WingArmTip_R", ry_deg=-15.0 * math.sin(ph - 0.7), rx_deg=-10.0 * s1)

    elif clip == "Attack":
        rear = pulse(t, 0.0, 0.30, 0.50)
        slam = snap_pulse(t, 0.36, 0.50, 0.88, 2.3)
        add_loc(p, "Pelvis", dy=-0.045 * h * slam, dz=-0.055 * h * slam)
        add_rot(p, "Spine", rx_deg=-18.0 * rear + 26.0 * slam)
        add_rot(p, "UpperTorso", rx_deg=-16.0 * rear + 22.0 * slam)
        add_rot(p, "Head", rx_deg=-14.0 * rear + 24.0 * slam)
        add_rot(p, "WingArm_L", ry_deg=36.0 * rear - 12.0 * slam, rx_deg=-26.0 * rear - 32.0 * slam)
        add_rot(p, "WingArmTip_L", ry_deg=24.0 * rear - 18.0 * slam)
        add_rot(p, "WingArm_R", ry_deg=-36.0 * rear + 12.0 * slam, rx_deg=-26.0 * rear - 32.0 * slam)
        add_rot(p, "WingArmTip_R", ry_deg=-24.0 * rear + 18.0 * slam)
        add_rot(p, "Leg_L", rx_deg=-14.0 * slam)
        add_rot(p, "Leg_R", rx_deg=12.0 * slam)

    elif clip == "Skill":
        # Bio-Slam: deep gather -> soaring arch -> devastating ground slam
        gather = pulse(t, 0.0, 0.24, 0.42)
        arch = pulse(t, 0.22, 0.44, 0.62)
        slam = env(t, 0.50, 0.60, 0.80, 1.0)
        trem = math.sin(14.0 * math.pi * t) * pulse(t, 0.56, 0.66, 0.82)
        add_loc(p, "Pelvis", dz=-0.095 * h * gather + 0.025 * h * arch - 0.12 * h * slam)
        add_rot(p, "Spine", rx_deg=22.0 * gather - 24.0 * arch + 30.0 * slam + 3.5 * trem)
        add_rot(p, "UpperTorso", rx_deg=16.0 * gather - 20.0 * arch + 22.0 * slam)
        add_rot(p, "Head", rx_deg=18.0 * gather - 28.0 * arch + 26.0 * slam)
        add_rot(p, "WingArm_L", ry_deg=-12.0 * gather + 54.0 * arch - 14.0 * slam, rx_deg=18.0 * gather - 30.0 * arch + 32.0 * slam)
        add_rot(p, "WingArmTip_L", ry_deg=34.0 * arch - 20.0 * slam, rx_deg=26.0 * slam)
        add_rot(p, "WingArm_R", ry_deg=12.0 * gather - 54.0 * arch + 14.0 * slam, rx_deg=18.0 * gather - 30.0 * arch + 32.0 * slam)
        add_rot(p, "WingArmTip_R", ry_deg=-34.0 * arch + 20.0 * slam, rx_deg=26.0 * slam)
        add_rot(p, "Leg_L", rx_deg=-18.0 * gather - 14.0 * slam)
        add_rot(p, "Leg_R", rx_deg=16.0 * gather + 14.0 * slam)

    elif clip == "Skill2":
        # Bloom of Vyr: helical charge -> radiant canopy roar -> sweeping double pulse
        coil = pulse(t, 0.0, 0.28, 0.48)
        bloom = env(t, 0.32, 0.48, 0.78, 1.0)
        sw = math.sin(6.0 * math.pi * t) * bloom
        add_loc(p, "Pelvis", dz=-0.10 * h * coil + 0.02 * h * bloom)
        add_rot(p, "Pelvis", rz_deg=20.0 * math.sin(TAU * clamp01(t / 0.50)) * coil)
        add_rot(p, "Spine", rx_deg=20.0 * coil - 24.0 * bloom + 8.0 * sw, ry_deg=6.0 * sw)
        add_rot(p, "UpperTorso", rx_deg=16.0 * coil - 20.0 * bloom, rz_deg=-18.0 * coil + 12.0 * sw)
        add_rot(p, "Head", rx_deg=-32.0 * bloom, rz_deg=14.0 * sw)
        add_rot(p, "WingArm_L", ry_deg=-18.0 * coil + 60.0 * bloom + 12.0 * sw, rx_deg=-30.0 * bloom)
        add_rot(p, "WingArmTip_L", ry_deg=38.0 * bloom + 18.0 * sw)
        add_rot(p, "WingArm_R", ry_deg=18.0 * coil - 60.0 * bloom - 12.0 * sw, rx_deg=-30.0 * bloom)
        add_rot(p, "WingArmTip_R", ry_deg=-38.0 * bloom - 18.0 * sw)
        add_rot(p, "Leg_L", rx_deg=-16.0 * coil)
        add_rot(p, "Leg_R", rx_deg=16.0 * coil)

    elif clip == "Hit":
        r = damped_recoil(t, 0.17, 2.2, 3.8)
        add_loc(p, "Pelvis", dy=0.04 * h * max(0.0, r))
        add_rot(p, "Spine", rx_deg=-14.0 * r, ry_deg=8.0 * r)
        add_rot(p, "UpperTorso", rx_deg=-12.0 * r, rz_deg=14.0 * r)
        add_rot(p, "Head", rx_deg=-16.0 * r, rz_deg=-18.0 * r)
        add_rot(p, "WingArm_L", ry_deg=26.0 * r, rx_deg=16.0 * r)
        add_rot(p, "WingArmTip_L", ry_deg=22.0 * r)
        add_rot(p, "WingArm_R", ry_deg=-26.0 * r, rx_deg=16.0 * r)
        add_rot(p, "WingArmTip_R", ry_deg=-22.0 * r)

    elif clip == "Death":
        trem = math.sin(10.0 * math.pi * t) * pulse(t, 0.0, 0.15, 0.34)
        wilt = seg(t, 0.14, 0.86)
        add_loc(p, "Root", dz=-0.30 * h * wilt)
        add_rot(p, "Root", rx_deg=44.0 * wilt, ry_deg=-18.0 * wilt)
        add_rot(p, "Spine", rx_deg=22.0 * wilt + 6.0 * trem)
        add_rot(p, "UpperTorso", rx_deg=18.0 * wilt, ry_deg=10.0 * wilt)
        add_rot(p, "Head", rx_deg=36.0 * wilt, rz_deg=22.0 * wilt)
        add_rot(p, "WingArm_L", ry_deg=-26.0 * wilt, rx_deg=24.0 * wilt + 10.0 * trem)
        add_rot(p, "WingArmTip_L", ry_deg=-28.0 * wilt, rx_deg=22.0 * wilt)
        add_rot(p, "WingArm_R", ry_deg=26.0 * wilt, rx_deg=24.0 * wilt - 10.0 * trem)
        add_rot(p, "WingArmTip_R", ry_deg=28.0 * wilt, rx_deg=22.0 * wilt)
        add_rot(p, "Leg_L", rx_deg=-38.0 * wilt)
        add_rot(p, "Leg_R", rx_deg=26.0 * wilt)
    return p


def pose_rail_trooper(clip: str, t: float, h: float, bn_list: List[str]) -> Dict[str, Tuple[Vector, Vector]]:
    p = zero_pose(bn_list)
    ph = TAU * t
    s1, c1 = math.sin(ph), math.cos(ph)
    s2, c2 = math.sin(2.0 * ph), math.cos(2.0 * ph)

    if clip == "Idle":
        # Grounded tactical rifle guard breathing (ZERO Root.z lift!)
        b = 0.5 - 0.5 * c2
        add_loc(p, "Hips", dx=0.014 * h * s1, dz=-0.008 * h * b)
        add_rot(p, "Hips", ry_deg=2.2 * s1, rz_deg=-4.0 + 3.0 * s1)
        add_rot(p, "Spine", rx_deg=4.0 + 3.2 * b, rz_deg=4.5 * math.sin(ph - 0.25))
        add_rot(p, "Chest", rx_deg=3.0 + 3.5 * b, rz_deg=5.0 * math.sin(ph - 0.45))
        add_rot(p, "Head", rx_deg=-3.0 + 3.0 * s2, rz_deg=15.0 * math.sin(ph - 0.35))
        add_rot(p, "Arm_L", rx_deg=-24.0 - 4.0 * b, ry_deg=8.0 + 3.0 * s1)
        add_rot(p, "Forearm_L", rx_deg=-32.0 - 5.0 * b, rz_deg=-10.0)
        add_rot(p, "Arm_R", rx_deg=-18.0 - 4.5 * b, ry_deg=-8.0 - 3.0 * s1)
        add_rot(p, "Forearm_R", rx_deg=-28.0 - 5.0 * b, rz_deg=8.0)
        add_rot(p, "Leg_L", rx_deg=-6.0 + 2.0 * b)
        add_rot(p, "Shin_L", rx_deg=8.0 - 2.0 * b)
        add_rot(p, "Leg_R", rx_deg=6.0 + 2.0 * b)
        add_rot(p, "Shin_R", rx_deg=6.0 - 2.0 * b)

    elif clip == "Walk":
        # Disciplined tactical combat march
        add_loc(p, "Root", dz=0.020 * h * (0.5 - 0.5 * c2))
        add_loc(p, "Hips", dx=0.022 * h * s1, dz=-0.015 * h * (0.5 + 0.5 * c2))
        add_rot(p, "Hips", rx_deg=6.0, ry_deg=-4.5 * s1, rz_deg=-8.5 * s1)
        add_rot(p, "Spine", rx_deg=5.0, rz_deg=7.5 * s1)
        add_rot(p, "Chest", rx_deg=4.0, rz_deg=8.5 * s1)
        add_rot(p, "Head", rx_deg=-8.0, rz_deg=-6.0 * s1)
        add_rot(p, "Leg_L", rx_deg=-34.0 * s1 - 5.0)
        add_rot(p, "Shin_L", rx_deg=max(0.0, 46.0 * math.sin(ph + 0.85)) + 5.0)
        add_rot(p, "Leg_R", rx_deg=34.0 * s1 - 5.0)
        add_rot(p, "Shin_R", rx_deg=max(0.0, -46.0 * math.sin(ph + 0.85)) + 5.0)
        add_rot(p, "Arm_L", rx_deg=-18.0 + 22.0 * s1, ry_deg=6.0)
        add_rot(p, "Forearm_L", rx_deg=-32.0 + 12.0 * s1)
        add_rot(p, "Arm_R", rx_deg=-18.0 - 22.0 * s1, ry_deg=-6.0)
        add_rot(p, "Forearm_R", rx_deg=-32.0 - 12.0 * s1)

    elif clip == "Attack":
        # Snap aim -> ballistic rifle shot recoil -> guard return
        aim = env(t, 0.0, 0.24, 0.72, 1.0)
        shot = snap_pulse(t, 0.34, 0.42, 0.76, 2.6)
        add_loc(p, "Hips", dy=0.04 * h * shot, dz=-0.03 * h * aim)
        add_rot(p, "Hips", rz_deg=-10.0 * aim, rx_deg=8.0 * aim)
        add_rot(p, "Spine", rx_deg=8.0 * aim - 12.0 * shot, rz_deg=8.0 * aim)
        add_rot(p, "Chest", rx_deg=6.0 * aim - 14.0 * shot, rz_deg=10.0 * aim)
        add_rot(p, "Head", rx_deg=-8.0 * aim + 10.0 * shot, rz_deg=-8.0 * aim)
        add_rot(p, "Arm_R", rx_deg=-48.0 * aim + 22.0 * shot, ry_deg=-10.0 * aim)
        add_rot(p, "Forearm_R", rx_deg=-26.0 * aim + 18.0 * shot)
        add_rot(p, "Arm_L", rx_deg=-42.0 * aim + 16.0 * shot, ry_deg=16.0 * aim)
        add_rot(p, "Forearm_L", rx_deg=-32.0 * aim + 12.0 * shot)
        add_rot(p, "Leg_L", rx_deg=-18.0 * aim)
        add_rot(p, "Shin_L", rx_deg=20.0 * aim)
        add_rot(p, "Leg_R", rx_deg=14.0 * aim)
        add_rot(p, "Shin_R", rx_deg=12.0 * aim)

    elif clip == "Skill":
        # Suppressing Rail Burst: drop low & sweep 3 staggered shots across arc
        stance = env(t, 0.0, 0.18, 0.82, 1.0)
        b1 = snap_pulse(t, 0.22, 0.28, 0.40, 2.5)
        b2 = snap_pulse(t, 0.38, 0.44, 0.56, 2.5)
        b3 = snap_pulse(t, 0.54, 0.60, 0.78, 2.5)
        sweep = math.sin(TAU * clamp01((t - 0.18) / 0.56)) * stance
        shots = b1 + b2 + b3
        add_loc(p, "Hips", dz=-0.08 * h * stance, dy=0.025 * h * shots)
        add_rot(p, "Hips", rx_deg=10.0 * stance, rz_deg=12.0 * sweep)
        add_rot(p, "Spine", rx_deg=12.0 * stance - 9.0 * shots, rz_deg=16.0 * sweep)
        add_rot(p, "Chest", rx_deg=8.0 * stance - 12.0 * shots, rz_deg=18.0 * sweep)
        add_rot(p, "Head", rx_deg=-12.0 * stance + 8.0 * shots, rz_deg=-14.0 * sweep)
        add_rot(p, "Arm_R", rx_deg=-52.0 * stance + 22.0 * shots, ry_deg=-10.0 * stance)
        add_rot(p, "Forearm_R", rx_deg=-24.0 * stance + 18.0 * shots)
        add_rot(p, "Arm_L", rx_deg=-46.0 * stance + 16.0 * shots, ry_deg=18.0 * stance)
        add_rot(p, "Forearm_L", rx_deg=-30.0 * stance + 14.0 * shots)
        add_rot(p, "Leg_L", rx_deg=-26.0 * stance)
        add_rot(p, "Shin_L", rx_deg=34.0 * stance)
        add_rot(p, "Leg_R", rx_deg=18.0 * stance)
        add_rot(p, "Shin_R", rx_deg=22.0 * stance)

    elif clip == "Hit":
        r = damped_recoil(t, 0.16, 2.4, 3.8)
        add_loc(p, "Hips", dy=0.05 * h * max(0.0, r))
        add_rot(p, "Hips", rx_deg=-8.0 * r, ry_deg=6.0 * r)
        add_rot(p, "Spine", rx_deg=-18.0 * r, rz_deg=14.0 * r)
        add_rot(p, "Chest", rx_deg=-14.0 * r, rz_deg=14.0 * r)
        add_rot(p, "Head", rx_deg=-22.0 * r, rz_deg=-16.0 * r)
        add_rot(p, "Arm_L", ry_deg=26.0 * r, rx_deg=14.0 * r)
        add_rot(p, "Forearm_L", rx_deg=-18.0 * r)
        add_rot(p, "Arm_R", ry_deg=-26.0 * r, rx_deg=16.0 * r)
        add_rot(p, "Forearm_R", rx_deg=-22.0 * r)

    elif clip == "Death":
        snap = pulse(t, 0.0, 0.16, 0.36)
        drop = seg(t, 0.18, 0.84)
        add_loc(p, "Root", dz=-0.38 * h * drop)
        add_rot(p, "Root", rx_deg=-68.0 * drop, ry_deg=18.0 * drop)
        add_rot(p, "Spine", rx_deg=-24.0 * snap + 16.0 * drop)
        add_rot(p, "Chest", rx_deg=-18.0 * snap + 14.0 * drop, rz_deg=-16.0 * drop)
        add_rot(p, "Head", rx_deg=-28.0 * snap + 22.0 * drop, rz_deg=26.0 * drop)
        add_rot(p, "Arm_L", ry_deg=44.0 * drop, rx_deg=-20.0 * drop)
        add_rot(p, "Forearm_L", rx_deg=-26.0 * drop)
        add_rot(p, "Arm_R", ry_deg=-38.0 * drop, rx_deg=-30.0 * drop)
        add_rot(p, "Forearm_R", rx_deg=-34.0 * drop)
        add_rot(p, "Leg_L", rx_deg=-32.0 * drop)
        add_rot(p, "Shin_L", rx_deg=46.0 * drop)
        add_rot(p, "Leg_R", rx_deg=-18.0 * drop)
        add_rot(p, "Shin_R", rx_deg=30.0 * drop)
    return p


def pose_corrupted_alchemist(clip: str, t: float, h: float, bn_list: List[str]) -> Dict[str, Tuple[Vector, Vector]]:
    p = zero_pose(bn_list)
    ph = TAU * t
    s1, c1 = math.sin(ph), math.cos(ph)
    s2, c2 = math.sin(2.0 * ph), math.cos(2.0 * ph)

    if clip == "Idle":
        # Sinister mad alchemist idle (ZERO Root.z lift!)
        b = 0.5 - 0.5 * c2
        add_loc(p, "Hips", dx=0.018 * h * s1, dz=-0.010 * h * b)
        add_rot(p, "Hips", ry_deg=3.0 * s1, rz_deg=5.0 * s1)
        add_rot(p, "Spine", rx_deg=11.0 + 4.0 * b, ry_deg=-2.5 * s1, rz_deg=6.0 * math.sin(ph - 0.3))
        add_rot(p, "Chest", rx_deg=6.0 + 4.5 * b, rz_deg=7.5 * math.sin(ph - 0.55))
        add_rot(p, "Head", rx_deg=-12.0 + 5.0 * s2, ry_deg=8.0 * math.sin(ph - 0.4), rz_deg=18.0 * math.sin(ph - 0.25))
        add_rot(p, "Arm_L", rx_deg=-16.0 - 5.0 * b, ry_deg=10.0 + 5.0 * s1)
        add_rot(p, "Forearm_L", rx_deg=-28.0 - 6.0 * math.sin(ph - 0.5))
        add_rot(p, "Arm_R", rx_deg=-30.0 - 8.0 * s2, ry_deg=-12.0 - 4.0 * s1)
        add_rot(p, "Forearm_R", rx_deg=-42.0 - 9.0 * math.sin(2.0 * ph - 0.4))
        add_rot(p, "Leg_L", rx_deg=-5.0 + 2.0 * b)
        add_rot(p, "Shin_L", rx_deg=8.0 - 2.0 * b)
        add_rot(p, "Leg_R", rx_deg=5.0 + 2.0 * b)
        add_rot(p, "Shin_R", rx_deg=7.0 - 2.0 * b)

    elif clip == "Walk":
        # Looming crooked boss stride
        limp = 0.5 + 0.5 * math.sin(ph + 0.4)
        add_loc(p, "Root", dz=0.018 * h * (0.5 - 0.5 * c2))
        add_loc(p, "Hips", dx=0.028 * h * s1, dz=-0.022 * h * limp)
        add_rot(p, "Hips", rx_deg=9.0, ry_deg=-6.5 * s1, rz_deg=-10.0 * s1)
        add_rot(p, "Spine", rx_deg=10.0, ry_deg=5.0 * s1, rz_deg=9.0 * s1)
        add_rot(p, "Chest", rx_deg=6.0, rz_deg=10.0 * s1)
        add_rot(p, "Head", rx_deg=-14.0, rz_deg=-8.0 * s1)
        add_rot(p, "Leg_L", rx_deg=-32.0 * s1 - 4.0)
        add_rot(p, "Shin_L", rx_deg=max(0.0, 44.0 * math.sin(ph + 0.85)) + 6.0)
        add_rot(p, "Leg_R", rx_deg=32.0 * s1 - 6.0)
        add_rot(p, "Shin_R", rx_deg=max(0.0, -44.0 * math.sin(ph + 0.85)) + 8.0)
        add_rot(p, "Arm_L", rx_deg=26.0 * s1 - 8.0, ry_deg=10.0)
        add_rot(p, "Forearm_L", rx_deg=-24.0 + 14.0 * s1)
        add_rot(p, "Arm_R", rx_deg=-24.0 * s1 - 14.0, ry_deg=-10.0)
        add_rot(p, "Forearm_R", rx_deg=-38.0 - 14.0 * s1)

    elif clip == "Attack":
        # Overhead wicked claw/flask swipe
        wind = pulse(t, 0.0, 0.30, 0.50)
        swipe = snap_pulse(t, 0.36, 0.50, 0.88, 2.3)
        add_loc(p, "Hips", dz=-0.04 * h * swipe)
        add_rot(p, "Hips", rz_deg=16.0 * wind - 22.0 * swipe)
        add_rot(p, "Spine", rx_deg=-10.0 * wind + 22.0 * swipe, rz_deg=18.0 * wind - 24.0 * swipe)
        add_rot(p, "Chest", rx_deg=-12.0 * wind + 18.0 * swipe, rz_deg=22.0 * wind - 26.0 * swipe)
        add_rot(p, "Head", rx_deg=8.0 * wind - 12.0 * swipe, rz_deg=-14.0 * wind + 16.0 * swipe)
        add_rot(p, "Arm_R", rx_deg=-48.0 * wind - 16.0 * swipe, ry_deg=-48.0 * wind + 18.0 * swipe, rz_deg=24.0 * wind - 44.0 * swipe)
        add_rot(p, "Forearm_R", rx_deg=-42.0 * wind + 10.0 * swipe)
        add_rot(p, "Arm_L", ry_deg=22.0 * wind + 18.0 * swipe, rx_deg=16.0 * swipe)
        add_rot(p, "Forearm_L", rx_deg=-26.0 * swipe)
        add_rot(p, "Leg_L", rx_deg=-18.0 * swipe)
        add_rot(p, "Shin_L", rx_deg=22.0 * swipe)
        add_rot(p, "Leg_R", rx_deg=14.0 * swipe)

    elif clip == "Skill":
        # Toxic Flask Throw: wind-up arch -> explosive overhand hurl -> maniacal follow-through
        prep = pulse(t, 0.0, 0.30, 0.48)
        hurl = snap_pulse(t, 0.36, 0.50, 0.88, 2.4)
        laugh = math.sin(14.0 * math.pi * t) * pulse(t, 0.62, 0.74, 0.90)
        add_loc(p, "Hips", dy=0.03 * h * prep - 0.05 * h * hurl, dz=-0.05 * h * hurl)
        add_rot(p, "Hips", rz_deg=22.0 * prep - 28.0 * hurl)
        add_rot(p, "Spine", rx_deg=-16.0 * prep + 26.0 * hurl + 4.0 * laugh, rz_deg=20.0 * prep - 24.0 * hurl)
        add_rot(p, "Chest", rx_deg=-14.0 * prep + 20.0 * hurl, rz_deg=24.0 * prep - 26.0 * hurl)
        add_rot(p, "Head", rx_deg=-18.0 * prep + 10.0 * hurl + 6.0 * laugh)
        add_rot(p, "Arm_R", rx_deg=-62.0 * prep - 26.0 * hurl, ry_deg=-42.0 * prep + 16.0 * hurl)
        add_rot(p, "Forearm_R", rx_deg=-52.0 * prep + 12.0 * hurl)
        add_rot(p, "Arm_L", rx_deg=-38.0 * prep + 20.0 * hurl, ry_deg=-14.0 * prep + 28.0 * hurl)
        add_rot(p, "Forearm_L", rx_deg=-46.0 * prep + 12.0 * hurl)
        add_rot(p, "Leg_L", rx_deg=-24.0 * hurl)
        add_rot(p, "Shin_L", rx_deg=26.0 * hurl)
        add_rot(p, "Leg_R", rx_deg=22.0 * hurl)

    elif clip == "Skill2":
        # Alchemical Plague Surge: raise both flasks -> slam -> roaring plague sweep
        raise_f = pulse(t, 0.0, 0.30, 0.48)
        slam = pulse(t, 0.36, 0.50, 0.68)
        roar = env(t, 0.56, 0.68, 0.84, 1.0)
        shake = math.sin(14.0 * math.pi * t) * roar
        add_loc(p, "Hips", dz=-0.09 * h * slam - 0.04 * h * roar)
        add_rot(p, "Spine", rx_deg=-20.0 * raise_f + 32.0 * slam - 18.0 * roar + 4.0 * shake)
        add_rot(p, "Chest", rx_deg=-16.0 * raise_f + 22.0 * slam - 14.0 * roar)
        add_rot(p, "Head", rx_deg=-26.0 * raise_f + 24.0 * slam - 24.0 * roar)
        add_rot(p, "Arm_L", rx_deg=-70.0 * raise_f + 16.0 * slam, ry_deg=34.0 * raise_f + 46.0 * roar)
        add_rot(p, "Forearm_L", rx_deg=-30.0 * raise_f + 12.0 * slam)
        add_rot(p, "Arm_R", rx_deg=-70.0 * raise_f + 16.0 * slam, ry_deg=-34.0 * raise_f - 46.0 * roar)
        add_rot(p, "Forearm_R", rx_deg=-30.0 * raise_f + 12.0 * slam)
        add_rot(p, "Leg_L", rx_deg=-20.0 * slam)
        add_rot(p, "Shin_L", rx_deg=26.0 * slam)
        add_rot(p, "Leg_R", rx_deg=18.0 * slam)
        add_rot(p, "Shin_R", rx_deg=18.0 * slam)

    elif clip == "Hit":
        r = damped_recoil(t, 0.16, 2.4, 3.8)
        add_loc(p, "Hips", dy=0.045 * h * max(0.0, r))
        add_rot(p, "Spine", rx_deg=-16.0 * r, rz_deg=-18.0 * r)
        add_rot(p, "Chest", rx_deg=-14.0 * r, rz_deg=-16.0 * r)
        add_rot(p, "Head", rx_deg=-20.0 * r, rz_deg=24.0 * r)
        add_rot(p, "Arm_L", rx_deg=-26.0 * r, ry_deg=20.0 * r)
        add_rot(p, "Forearm_L", rx_deg=-32.0 * r)
        add_rot(p, "Arm_R", ry_deg=-30.0 * r, rx_deg=14.0 * r)
        add_rot(p, "Forearm_R", rx_deg=-24.0 * r)

    elif clip == "Death":
        clutch = pulse(t, 0.0, 0.22, 0.44)
        kneel = seg(t, 0.18, 0.56)
        fall = seg(t, 0.42, 0.86)
        add_loc(p, "Root", dz=-0.34 * h * kneel - 0.12 * h * fall)
        add_rot(p, "Root", rx_deg=60.0 * fall, ry_deg=-22.0 * fall)
        add_rot(p, "Spine", rx_deg=20.0 * clutch + 16.0 * fall)
        add_rot(p, "Chest", rx_deg=18.0 * clutch + 12.0 * fall, rz_deg=16.0 * fall)
        add_rot(p, "Head", rx_deg=-18.0 * clutch + 28.0 * fall, rz_deg=-26.0 * fall)
        add_rot(p, "Arm_L", rx_deg=-38.0 * clutch + 20.0 * fall, ry_deg=34.0 * fall)
        add_rot(p, "Forearm_L", rx_deg=-48.0 * clutch + 12.0 * fall)
        add_rot(p, "Arm_R", rx_deg=-42.0 * clutch + 24.0 * fall, ry_deg=-36.0 * fall)
        add_rot(p, "Forearm_R", rx_deg=-48.0 * clutch + 16.0 * fall)
        add_rot(p, "Leg_L", rx_deg=-48.0 * kneel)
        add_rot(p, "Shin_L", rx_deg=76.0 * kneel)
        add_rot(p, "Leg_R", rx_deg=14.0 * kneel)
        add_rot(p, "Shin_R", rx_deg=54.0 * kneel)
    return p


def pose_crystal_crab(clip: str, t: float, h: float, bn_list: List[str]) -> Dict[str, Tuple[Vector, Vector]]:
    p = zero_pose(bn_list)
    ph = TAU * t
    s1, c1 = math.sin(ph), math.cos(ph)
    s2, c2 = math.sin(2.0 * ph), math.cos(2.0 * ph)

    if clip == "Idle":
        # Grounded crab crouch breathing + alternating pincer snaps (ZERO Root.z lift!)
        b = 0.5 - 0.5 * c2
        snap_l = snap_pulse(t, 0.14, 0.20, 0.34, 2.2)
        snap_r = snap_pulse(t, 0.58, 0.64, 0.78, 2.2)
        add_loc(p, "Core", dx=0.014 * h * s1, dz=-0.014 * h * b)
        add_rot(p, "Core", rx_deg=3.0 * b, ry_deg=2.8 * s1)
        add_rot(p, "UpperCore", rx_deg=-4.5 * b, rz_deg=5.0 * s1)
        add_rot(p, "Head", rx_deg=5.0 * s2, rz_deg=14.0 * math.sin(ph - 0.35))
        add_rot(p, "Appendage_FL", rx_deg=-10.0 * b - 18.0 * snap_l, ry_deg=8.0 * b + 12.0 * snap_l, rz_deg=-10.0 * snap_l)
        add_rot(p, "Appendage_FR", rx_deg=-10.0 * b - 18.0 * snap_r, ry_deg=-8.0 * b - 12.0 * snap_r, rz_deg=10.0 * snap_r)
        add_rot(p, "Appendage_BL", rx_deg=4.0 * b, ry_deg=6.0 * b)
        add_rot(p, "Appendage_BR", rx_deg=4.0 * b, ry_deg=-6.0 * b)
        add_rot(p, "TailOrThruster", rx_deg=7.5 * math.sin(2.0 * ph - 0.6))

    elif clip == "Walk":
        # Alternating quadruped crab scuttle (FL+BR vs FR+BL)
        g_a = s1
        g_b = -s1
        add_loc(p, "Root", dz=0.018 * h * (1.0 - c2))
        add_loc(p, "Core", dx=0.028 * h * s1, dz=-0.02 * h * (0.5 - 0.5 * c2))
        add_rot(p, "Core", ry_deg=7.0 * s1, rz_deg=-7.0 * s1, rx_deg=4.0 * c2)
        add_rot(p, "UpperCore", rz_deg=8.0 * s1, rx_deg=-3.0 * c2)
        add_rot(p, "Head", rz_deg=-7.0 * s1, rx_deg=5.0 * s2)
        add_rot(p, "Appendage_FL", rx_deg=-24.0 * g_a, ry_deg=14.0 * max(0.0, c1))
        add_rot(p, "Appendage_BR", rx_deg=-22.0 * g_a, ry_deg=-14.0 * max(0.0, c1))
        add_rot(p, "Appendage_FR", rx_deg=-24.0 * g_b, ry_deg=-14.0 * max(0.0, -c1))
        add_rot(p, "Appendage_BL", rx_deg=-22.0 * g_b, ry_deg=14.0 * max(0.0, -c1))
        add_rot(p, "TailOrThruster", rx_deg=10.0 * s2, rz_deg=12.0 * s1)

    elif clip == "Attack":
        # Rear back -> vicious pincer lunge snap
        rear = pulse(t, 0.0, 0.30, 0.50)
        lunge = snap_pulse(t, 0.34, 0.48, 0.86, 2.4)
        add_loc(p, "Core", dy=0.05 * h * rear - 0.07 * h * lunge, dz=0.03 * h * rear - 0.03 * h * lunge)
        add_rot(p, "Core", rx_deg=-14.0 * rear + 18.0 * lunge)
        add_rot(p, "UpperCore", rx_deg=-10.0 * rear + 14.0 * lunge)
        add_rot(p, "Head", rx_deg=10.0 * rear - 12.0 * lunge)
        add_rot(p, "Appendage_FL", rx_deg=-34.0 * rear - 22.0 * lunge, ry_deg=26.0 * rear, rz_deg=24.0 * lunge)
        add_rot(p, "Appendage_FR", rx_deg=-34.0 * rear - 22.0 * lunge, ry_deg=-26.0 * rear, rz_deg=-24.0 * lunge)
        add_rot(p, "Appendage_BL", rx_deg=16.0 * lunge)
        add_rot(p, "Appendage_BR", rx_deg=16.0 * lunge)
        add_rot(p, "TailOrThruster", rx_deg=-16.0 * rear + 20.0 * lunge)

    elif clip == "Skill":
        # Prism Shell Slam: rear high -> tuck -> crushing slam shudder
        rear = pulse(t, 0.0, 0.28, 0.48)
        slam = env(t, 0.44, 0.54, 0.78, 1.0)
        jit = math.sin(18.0 * math.pi * t) * pulse(t, 0.50, 0.62, 0.80)
        add_loc(p, "Core", dz=0.09 * h * rear - 0.07 * h * slam)
        add_rot(p, "Core", rx_deg=-20.0 * rear + 14.0 * slam, ry_deg=5.0 * jit)
        add_rot(p, "UpperCore", rx_deg=-16.0 * rear + 14.0 * slam)
        add_rot(p, "Head", rx_deg=18.0 * slam)
        add_rot(p, "Appendage_FL", ry_deg=44.0 * rear - 12.0 * slam, rx_deg=-28.0 * rear + 20.0 * slam)
        add_rot(p, "Appendage_FR", ry_deg=-44.0 * rear + 12.0 * slam, rx_deg=-28.0 * rear + 20.0 * slam)
        add_rot(p, "Appendage_BL", ry_deg=32.0 * rear - 14.0 * slam, rx_deg=20.0 * rear + 18.0 * slam)
        add_rot(p, "Appendage_BR", ry_deg=-32.0 * rear + 14.0 * slam, rx_deg=20.0 * rear + 18.0 * slam)
        add_rot(p, "TailOrThruster", rx_deg=-22.0 * rear + 24.0 * slam)

    elif clip == "Hit":
        r = damped_recoil(t, 0.16, 2.5, 4.0)
        add_loc(p, "Core", dy=0.05 * h * max(0.0, r))
        add_rot(p, "Core", rx_deg=-16.0 * r, ry_deg=10.0 * r)
        add_rot(p, "UpperCore", rx_deg=-12.0 * r)
        add_rot(p, "Head", rx_deg=18.0 * r)
        add_rot(p, "Appendage_FL", ry_deg=28.0 * r, rx_deg=14.0 * r)
        add_rot(p, "Appendage_FR", ry_deg=-28.0 * r, rx_deg=14.0 * r)
        add_rot(p, "Appendage_BL", ry_deg=22.0 * r)
        add_rot(p, "Appendage_BR", ry_deg=-22.0 * r)
        add_rot(p, "TailOrThruster", rx_deg=-16.0 * r)

    elif clip == "Death":
        hop = pulse(t, 0.0, 0.18, 0.36)
        flip = seg(t, 0.18, 0.78)
        tw = math.sin(14.0 * math.pi * t) * pulse(t, 0.62, 0.72, 0.88)
        add_loc(p, "Root", dz=0.07 * h * hop - 0.14 * h * flip)
        add_rot(p, "Root", ry_deg=142.0 * flip, rx_deg=14.0 * flip)
        add_rot(p, "Core", rx_deg=-16.0 * hop + 10.0 * flip)
        add_rot(p, "UpperCore", rx_deg=12.0 * flip)
        add_rot(p, "Head", rx_deg=18.0 * flip)
        add_rot(p, "Appendage_FL", ry_deg=-38.0 * flip + 12.0 * tw, rx_deg=22.0 * flip)
        add_rot(p, "Appendage_FR", ry_deg=38.0 * flip - 12.0 * tw, rx_deg=22.0 * flip)
        add_rot(p, "Appendage_BL", ry_deg=-32.0 * flip, rx_deg=-18.0 * flip)
        add_rot(p, "Appendage_BR", ry_deg=32.0 * flip, rx_deg=-18.0 * flip)
        add_rot(p, "TailOrThruster", rx_deg=-24.0 * flip)
    return p


def pose_smog_drone(clip: str, t: float, h: float, bn_list: List[str]) -> Dict[str, Tuple[Vector, Vector]]:
    p = zero_pose(bn_list)
    ph = TAU * t
    s1, c1 = math.sin(ph), math.cos(ph)
    s2, c2 = math.sin(2.0 * ph), math.cos(2.0 * ph)

    if clip == "Idle":
        # Smooth figure-8 industrial drone levitation
        add_loc(p, "Root", dx=0.032 * h * s1, dy=0.018 * h * s2, dz=0.055 * h * (0.5 - 0.5 * c2))
        add_rot(p, "Core", rx_deg=4.5 * s2 + 2.0, ry_deg=6.5 * c1, rz_deg=6.0 * s1)
        add_rot(p, "UpperCore", rx_deg=-3.5 * s2, ry_deg=-4.5 * c1, rz_deg=5.0 * math.sin(ph - 0.4))
        add_rot(p, "Head", rx_deg=8.0 * math.sin(ph - 0.3), rz_deg=18.0 * math.sin(ph - 0.25))
        add_rot(p, "Appendage_FL", rx_deg=10.0 * math.sin(2.0 * ph - 0.3), ry_deg=10.0 * c1 + 6.0)
        add_rot(p, "Appendage_FR", rx_deg=10.0 * math.sin(2.0 * ph - 0.5), ry_deg=-10.0 * c1 - 6.0)
        add_rot(p, "Appendage_BL", rx_deg=-10.0 * math.sin(2.0 * ph - 0.4), ry_deg=8.0 * s2)
        add_rot(p, "Appendage_BR", rx_deg=-10.0 * math.sin(2.0 * ph - 0.6), ry_deg=-8.0 * s2)
        add_rot(p, "TailOrThruster", rx_deg=12.0 * math.sin(2.0 * ph - 0.7), rz_deg=8.0 * s1)

    elif clip == "Walk":
        # Forward-pitched hover glide
        add_loc(p, "Root", dx=0.025 * h * s1, dz=0.05 * h * (0.5 - 0.5 * c2))
        add_rot(p, "Core", rx_deg=18.0 + 4.5 * c2, ry_deg=8.5 * s1, rz_deg=5.0 * s1)
        add_rot(p, "UpperCore", rx_deg=-7.0, rz_deg=-4.0 * s1)
        add_rot(p, "Head", rx_deg=-12.0, rz_deg=6.0 * c1)
        add_rot(p, "Appendage_FL", rx_deg=24.0 + 8.0 * s2, ry_deg=8.0 * s1)
        add_rot(p, "Appendage_FR", rx_deg=24.0 - 8.0 * s2, ry_deg=-8.0 * s1)
        add_rot(p, "Appendage_BL", rx_deg=28.0 + 10.0 * c2)
        add_rot(p, "Appendage_BR", rx_deg=28.0 - 10.0 * c2)
        add_rot(p, "TailOrThruster", rx_deg=-18.0 + 10.0 * s2, rz_deg=10.0 * s1)

    elif clip == "Attack":
        charge = pulse(t, 0.0, 0.30, 0.48)
        shot = snap_pulse(t, 0.34, 0.46, 0.85, 2.5)
        add_loc(p, "Root", dy=0.04 * h * charge - 0.06 * h * shot, dz=0.04 * h * charge)
        add_rot(p, "Core", rx_deg=-16.0 * charge + 24.0 * shot)
        add_rot(p, "UpperCore", rx_deg=-10.0 * shot)
        add_rot(p, "Head", rx_deg=12.0 * charge - 18.0 * shot)
        add_rot(p, "Appendage_FL", rx_deg=-18.0 * charge + 32.0 * shot, ry_deg=16.0 * charge)
        add_rot(p, "Appendage_FR", rx_deg=-18.0 * charge + 32.0 * shot, ry_deg=-16.0 * charge)
        add_rot(p, "Appendage_BL", rx_deg=24.0 * shot)
        add_rot(p, "Appendage_BR", rx_deg=24.0 * shot)
        add_rot(p, "TailOrThruster", rx_deg=-22.0 * shot)

    elif clip == "Skill":
        # Acid Smog Burst: rise, flare vents wide, spin-wobble dispensing cloud
        burst = env(t, 0.0, 0.24, 0.78, 1.0)
        spin = math.sin(6.0 * math.pi * t) * env(t, 0.18, 0.30, 0.70, 0.86)
        add_loc(p, "Root", dz=0.14 * h * burst)
        add_rot(p, "Core", rx_deg=8.0 * spin, ry_deg=10.0 * math.cos(6.0 * math.pi * t) * burst, rz_deg=24.0 * spin)
        add_rot(p, "UpperCore", rz_deg=-18.0 * spin)
        add_rot(p, "Head", rx_deg=18.0 * burst)
        add_rot(p, "Appendage_FL", ry_deg=42.0 * burst, rx_deg=-18.0 * burst)
        add_rot(p, "Appendage_FR", ry_deg=-42.0 * burst, rx_deg=-18.0 * burst)
        add_rot(p, "Appendage_BL", ry_deg=38.0 * burst, rx_deg=18.0 * burst)
        add_rot(p, "Appendage_BR", ry_deg=-38.0 * burst, rx_deg=18.0 * burst)
        add_rot(p, "TailOrThruster", rx_deg=-26.0 * burst + 12.0 * spin)

    elif clip == "Hit":
        r = damped_recoil(t, 0.16, 2.5, 3.8)
        add_loc(p, "Root", dx=-0.04 * h * r, dy=0.05 * h * max(0.0, r))
        add_rot(p, "Core", rx_deg=-18.0 * r, ry_deg=22.0 * r)
        add_rot(p, "UpperCore", rz_deg=-18.0 * r)
        add_rot(p, "Head", rx_deg=-20.0 * r)
        add_rot(p, "Appendage_FL", ry_deg=30.0 * r)
        add_rot(p, "Appendage_FR", ry_deg=-30.0 * r)
        add_rot(p, "Appendage_BL", rx_deg=22.0 * r)
        add_rot(p, "Appendage_BR", rx_deg=22.0 * r)
        add_rot(p, "TailOrThruster", rx_deg=24.0 * r)

    elif clip == "Death":
        # Spiraling crash to ground
        crash = seg(t, 0.08, 0.86)
        spiral = math.sin(5.0 * math.pi * t) * (1.0 - seg(t, 0.72, 0.90))
        add_loc(p, "Root", dx=0.08 * h * spiral, dz=-0.18 * h * crash)
        add_rot(p, "Root", rz_deg=210.0 * crash, rx_deg=72.0 * crash, ry_deg=24.0 * spiral)
        add_rot(p, "Core", rx_deg=16.0 * crash)
        add_rot(p, "UpperCore", ry_deg=14.0 * spiral)
        add_rot(p, "Head", rx_deg=24.0 * crash)
        add_rot(p, "Appendage_FL", ry_deg=-32.0 * crash, rx_deg=24.0 * crash)
        add_rot(p, "Appendage_FR", ry_deg=32.0 * crash, rx_deg=24.0 * crash)
        add_rot(p, "Appendage_BL", ry_deg=-28.0 * crash)
        add_rot(p, "Appendage_BR", ry_deg=28.0 * crash)
        add_rot(p, "TailOrThruster", rx_deg=30.0 * crash)
    return p


def pose_loop_wraith(clip: str, t: float, h: float, bn_list: List[str]) -> Dict[str, Tuple[Vector, Vector]]:
    p = zero_pose(bn_list)
    ph = TAU * t
    s1, c1 = math.sin(ph), math.cos(ph)
    s2, c2 = math.sin(2.0 * ph), math.cos(2.0 * ph)

    if clip == "Idle":
        # Haunting spectral figure-8 levitation + undulating trailing tendrils
        add_loc(p, "Root", dx=0.03 * h * s1, dy=0.015 * h * s2, dz=0.065 * h * (0.5 - 0.5 * c1))
        add_rot(p, "Core", rx_deg=5.0 * s1 + 4.0, ry_deg=7.5 * c1, rz_deg=8.0 * s1)
        add_rot(p, "UpperCore", rx_deg=6.0 * math.sin(ph - 0.45), ry_deg=-6.0 * math.cos(ph - 0.4))
        add_rot(p, "Head", rx_deg=-6.0 + 7.0 * s2, ry_deg=10.0 * math.sin(ph - 0.5), rz_deg=16.0 * math.sin(ph - 0.35))
        add_rot(p, "Appendage_FL", rx_deg=14.0 * math.sin(ph - 0.6), ry_deg=12.0 * math.sin(2.0 * ph - 0.4))
        add_rot(p, "Appendage_FR", rx_deg=14.0 * math.sin(ph - 1.1), ry_deg=-12.0 * math.sin(2.0 * ph - 0.9))
        add_rot(p, "Appendage_BL", rx_deg=16.0 * math.sin(ph - 1.5), ry_deg=10.0 * math.sin(ph - 0.8))
        add_rot(p, "Appendage_BR", rx_deg=16.0 * math.sin(ph - 2.0), ry_deg=-10.0 * math.sin(ph - 1.3))
        add_rot(p, "TailOrThruster", rx_deg=16.0 * math.sin(ph - 1.2), rz_deg=14.0 * math.sin(2.0 * ph - 0.5))

    elif clip == "Walk":
        add_loc(p, "Root", dx=0.024 * h * s1, dz=0.055 * h * (0.5 - 0.5 * c2))
        add_rot(p, "Core", rx_deg=22.0 + 5.0 * s2, ry_deg=8.0 * s1, rz_deg=6.0 * s1)
        add_rot(p, "UpperCore", rx_deg=-8.0, ry_deg=-5.0 * s1)
        add_rot(p, "Head", rx_deg=-14.0, rz_deg=-6.0 * s1)
        add_rot(p, "Appendage_FL", rx_deg=32.0 + 12.0 * math.sin(ph - 0.4))
        add_rot(p, "Appendage_FR", rx_deg=32.0 + 12.0 * math.sin(ph - 1.0))
        add_rot(p, "Appendage_BL", rx_deg=36.0 + 14.0 * math.sin(ph - 1.6))
        add_rot(p, "Appendage_BR", rx_deg=36.0 + 14.0 * math.sin(ph - 2.2))
        add_rot(p, "TailOrThruster", rx_deg=-22.0 + 14.0 * s2, rz_deg=12.0 * s1)

    elif clip == "Attack":
        pull = pulse(t, 0.0, 0.30, 0.50)
        lash = snap_pulse(t, 0.34, 0.48, 0.88, 2.3)
        add_loc(p, "Root", dy=0.05 * h * pull - 0.08 * h * lash, dz=0.04 * h * pull)
        add_rot(p, "Core", rx_deg=-18.0 * pull + 28.0 * lash)
        add_rot(p, "UpperCore", rx_deg=-12.0 * pull + 18.0 * lash)
        add_rot(p, "Head", rx_deg=10.0 * pull - 18.0 * lash)
        add_rot(p, "Appendage_FL", ry_deg=-24.0 * pull + 38.0 * lash, rx_deg=-26.0 * lash)
        add_rot(p, "Appendage_FR", ry_deg=24.0 * pull - 38.0 * lash, rx_deg=-26.0 * lash)
        add_rot(p, "Appendage_BL", rx_deg=24.0 * lash)
        add_rot(p, "Appendage_BR", rx_deg=24.0 * lash)
        add_rot(p, "TailOrThruster", rx_deg=-26.0 * lash)

    elif clip == "Skill":
        # Quantum Loop Tear: twist open vortex -> implode pulse
        rift = env(t, 0.0, 0.28, 0.70, 1.0)
        twist = math.sin(TAU * clamp01((t - 0.12) / 0.68)) * rift
        add_loc(p, "Root", dz=0.14 * h * rift)
        add_rot(p, "Core", rx_deg=-20.0 * rift, rz_deg=34.0 * twist)
        add_rot(p, "UpperCore", rz_deg=-28.0 * twist, rx_deg=-14.0 * rift)
        add_rot(p, "Head", rx_deg=-24.0 * rift, rz_deg=22.0 * twist)
        add_rot(p, "Appendage_FL", ry_deg=48.0 * rift, rz_deg=24.0 * twist)
        add_rot(p, "Appendage_FR", ry_deg=-48.0 * rift, rz_deg=24.0 * twist)
        add_rot(p, "Appendage_BL", ry_deg=44.0 * rift, rz_deg=-20.0 * twist)
        add_rot(p, "Appendage_BR", ry_deg=-44.0 * rift, rz_deg=-20.0 * twist)
        add_rot(p, "TailOrThruster", rx_deg=-24.0 * rift, rz_deg=30.0 * twist)

    elif clip == "Hit":
        r = damped_recoil(t, 0.15, 2.8, 3.8)
        add_loc(p, "Root", dx=0.04 * h * r, dy=0.05 * h * max(0.0, r))
        add_rot(p, "Core", rx_deg=-18.0 * r, ry_deg=-20.0 * r)
        add_rot(p, "UpperCore", rz_deg=24.0 * r)
        add_rot(p, "Head", rx_deg=-22.0 * r, rz_deg=-20.0 * r)
        add_rot(p, "Appendage_FL", ry_deg=32.0 * r)
        add_rot(p, "Appendage_FR", ry_deg=-28.0 * r)
        add_rot(p, "Appendage_BL", ry_deg=24.0 * r)
        add_rot(p, "Appendage_BR", ry_deg=-24.0 * r)

    elif clip == "Death":
        implode = pulse(t, 0.0, 0.28, 0.56)
        drop = seg(t, 0.30, 0.88)
        add_loc(p, "Root", dz=0.08 * h * implode - 0.16 * h * drop)
        add_rot(p, "Root", rx_deg=78.0 * drop, rz_deg=38.0 * drop)
        add_rot(p, "Core", rx_deg=-18.0 * implode + 14.0 * drop)
        add_rot(p, "UpperCore", rx_deg=18.0 * drop)
        add_rot(p, "Head", rx_deg=26.0 * drop)
        add_rot(p, "Appendage_FL", ry_deg=-34.0 * implode + 26.0 * drop)
        add_rot(p, "Appendage_FR", ry_deg=34.0 * implode - 26.0 * drop)
        add_rot(p, "Appendage_BL", ry_deg=-28.0 * implode + 20.0 * drop)
        add_rot(p, "Appendage_BR", ry_deg=28.0 * implode - 20.0 * drop)
        add_rot(p, "TailOrThruster", rx_deg=28.0 * drop)
    return p


def pose_psychic_parasite(clip: str, t: float, h: float, bn_list: List[str]) -> Dict[str, Tuple[Vector, Vector]]:
    p = zero_pose(bn_list)
    ph = TAU * t
    s1, c1 = math.sin(ph), math.cos(ph)
    s2, c2 = math.sin(2.0 * ph), math.cos(2.0 * ph)

    if clip == "Idle":
        # Alien pulsing psionic levitation with async writhing tentacles
        add_loc(p, "Root", dx=0.028 * h * s1, dy=0.018 * h * s2, dz=0.055 * h * (0.5 - 0.5 * c1))
        add_rot(p, "Core", rx_deg=5.5 * s2 + 3.0, ry_deg=6.0 * c1, rz_deg=7.0 * s1)
        add_rot(p, "UpperCore", rx_deg=-6.0 * s2, ry_deg=-5.0 * c1, rz_deg=5.5 * math.sin(ph - 0.5))
        add_rot(p, "Head", rx_deg=7.0 * math.sin(2.0 * ph - 0.35), rz_deg=18.0 * math.sin(ph - 0.3))
        add_rot(p, "Appendage_FL", rx_deg=16.0 * math.sin(ph - 0.2), ry_deg=14.0 * math.sin(2.0 * ph - 0.4))
        add_rot(p, "Appendage_FR", rx_deg=16.0 * math.sin(ph - 1.4), ry_deg=-14.0 * math.sin(2.0 * ph - 1.2))
        add_rot(p, "Appendage_BL", rx_deg=15.0 * math.sin(ph - 2.3), ry_deg=12.0 * math.sin(ph - 1.1))
        add_rot(p, "Appendage_BR", rx_deg=15.0 * math.sin(ph - 3.1), ry_deg=-12.0 * math.sin(ph - 1.9))
        add_rot(p, "TailOrThruster", rx_deg=18.0 * math.sin(ph - 0.9), rz_deg=15.0 * math.sin(2.0 * ph - 0.6))

    elif clip == "Walk":
        add_loc(p, "Root", dx=0.022 * h * s1, dz=0.048 * h * (0.5 - 0.5 * c2))
        add_rot(p, "Core", rx_deg=20.0 + 4.5 * s2, ry_deg=7.5 * s1, rz_deg=5.5 * s1)
        add_rot(p, "UpperCore", rx_deg=-8.0, ry_deg=-4.5 * s1)
        add_rot(p, "Head", rx_deg=-14.0, rz_deg=7.0 * c1)
        add_rot(p, "Appendage_FL", rx_deg=28.0 + 14.0 * math.sin(ph - 0.3), ry_deg=10.0 * c1)
        add_rot(p, "Appendage_FR", rx_deg=28.0 + 14.0 * math.sin(ph - 1.5), ry_deg=-10.0 * c1)
        add_rot(p, "Appendage_BL", rx_deg=32.0 + 14.0 * math.sin(ph - 2.2))
        add_rot(p, "Appendage_BR", rx_deg=32.0 + 14.0 * math.sin(ph - 3.0))
        add_rot(p, "TailOrThruster", rx_deg=-20.0 + 16.0 * s2, rz_deg=14.0 * s1)

    elif clip == "Attack":
        # Tendril jaw flare -> violent clamp lash
        open_j = pulse(t, 0.0, 0.30, 0.48)
        clamp = snap_pulse(t, 0.34, 0.48, 0.86, 2.5)
        add_loc(p, "Root", dy=0.05 * h * open_j - 0.07 * h * clamp)
        add_rot(p, "Core", rx_deg=-16.0 * open_j + 24.0 * clamp)
        add_rot(p, "UpperCore", rx_deg=-12.0 * open_j + 16.0 * clamp)
        add_rot(p, "Head", rx_deg=-12.0 * open_j + 22.0 * clamp)
        add_rot(p, "Appendage_FL", ry_deg=36.0 * open_j - 24.0 * clamp, rx_deg=-28.0 * clamp)
        add_rot(p, "Appendage_FR", ry_deg=-36.0 * open_j + 24.0 * clamp, rx_deg=-28.0 * clamp)
        add_rot(p, "Appendage_BL", ry_deg=26.0 * open_j - 14.0 * clamp)
        add_rot(p, "Appendage_BR", ry_deg=-26.0 * open_j + 14.0 * clamp)
        add_rot(p, "TailOrThruster", rx_deg=-24.0 * clamp)

    elif clip == "Skill":
        # Psychic Nova: tighten inward -> violent psionic eruption
        coil = pulse(t, 0.0, 0.32, 0.50)
        nova = env(t, 0.38, 0.52, 0.80, 1.0)
        trem = math.sin(16.0 * math.pi * t) * nova
        add_loc(p, "Root", dz=0.11 * h * nova - 0.03 * h * coil)
        add_rot(p, "Core", rx_deg=14.0 * coil - 18.0 * nova + 4.0 * trem)
        add_rot(p, "UpperCore", rx_deg=12.0 * coil - 16.0 * nova)
        add_rot(p, "Head", rx_deg=16.0 * coil - 24.0 * nova, rz_deg=10.0 * trem)
        add_rot(p, "Appendage_FL", ry_deg=-28.0 * coil + 52.0 * nova, rx_deg=-20.0 * nova)
        add_rot(p, "Appendage_FR", ry_deg=28.0 * coil - 52.0 * nova, rx_deg=-20.0 * nova)
        add_rot(p, "Appendage_BL", ry_deg=-24.0 * coil + 46.0 * nova, rx_deg=18.0 * nova)
        add_rot(p, "Appendage_BR", ry_deg=24.0 * coil - 46.0 * nova, rx_deg=18.0 * nova)
        add_rot(p, "TailOrThruster", rx_deg=-28.0 * nova + 12.0 * trem)

    elif clip == "Skill2":
        # Mind Fracture Surge: ascending spiral writhe -> twin shockwave blasts
        rise = env(t, 0.0, 0.28, 0.78, 1.0)
        sw = math.sin(8.0 * math.pi * t) * rise
        p1 = snap_pulse(t, 0.36, 0.44, 0.58, 2.5)
        p2 = snap_pulse(t, 0.56, 0.65, 0.84, 2.5)
        add_loc(p, "Root", dz=0.15 * h * rise + 0.03 * h * (p1 + p2))
        add_rot(p, "Core", rx_deg=-20.0 * rise + 18.0 * (p1 + p2), rz_deg=28.0 * sw)
        add_rot(p, "UpperCore", rz_deg=-22.0 * sw, rx_deg=-14.0 * rise)
        add_rot(p, "Head", rx_deg=-26.0 * rise + 22.0 * p2, rz_deg=16.0 * sw)
        add_rot(p, "Appendage_FL", ry_deg=54.0 * (p1 + p2) * 0.7 + 16.0 * sw, rx_deg=-24.0 * p1)
        add_rot(p, "Appendage_FR", ry_deg=-54.0 * (p1 + p2) * 0.7 - 16.0 * sw, rx_deg=-24.0 * p2)
        add_rot(p, "Appendage_BL", ry_deg=44.0 * rise, rx_deg=20.0 * sw)
        add_rot(p, "Appendage_BR", ry_deg=-44.0 * rise, rx_deg=-20.0 * sw)
        add_rot(p, "TailOrThruster", rx_deg=-26.0 * rise, rz_deg=24.0 * sw)

    elif clip == "Hit":
        r = damped_recoil(t, 0.16, 2.6, 3.8)
        add_loc(p, "Root", dx=-0.04 * h * r, dy=0.045 * h * max(0.0, r))
        add_rot(p, "Core", rx_deg=-18.0 * r, ry_deg=18.0 * r)
        add_rot(p, "UpperCore", rz_deg=-20.0 * r)
        add_rot(p, "Head", rx_deg=-22.0 * r, rz_deg=20.0 * r)
        add_rot(p, "Appendage_FL", ry_deg=34.0 * r)
        add_rot(p, "Appendage_FR", ry_deg=-30.0 * r)
        add_rot(p, "Appendage_BL", ry_deg=26.0 * r)
        add_rot(p, "Appendage_BR", ry_deg=-26.0 * r)
        add_rot(p, "TailOrThruster", rx_deg=22.0 * r)

    elif clip == "Death":
        spasm = pulse(t, 0.0, 0.22, 0.44)
        drop = seg(t, 0.26, 0.86)
        jit = math.sin(14.0 * math.pi * t) * spasm
        add_loc(p, "Root", dz=0.05 * h * spasm - 0.16 * h * drop)
        add_rot(p, "Root", rx_deg=70.0 * drop, ry_deg=-16.0 * drop)
        add_rot(p, "Core", rx_deg=-24.0 * spasm + 14.0 * drop)
        add_rot(p, "UpperCore", rx_deg=16.0 * drop)
        add_rot(p, "Head", rx_deg=28.0 * drop, rz_deg=20.0 * drop)
        add_rot(p, "Appendage_FL", ry_deg=34.0 * jit - 34.0 * drop, rx_deg=24.0 * drop)
        add_rot(p, "Appendage_FR", ry_deg=-34.0 * jit + 34.0 * drop, rx_deg=24.0 * drop)
        add_rot(p, "Appendage_BL", ry_deg=-30.0 * drop)
        add_rot(p, "Appendage_BR", ry_deg=30.0 * drop)
        add_rot(p, "TailOrThruster", rx_deg=26.0 * drop)
    return p


POSE_FUNCS: Dict[str, Callable[[str, float, float, List[str]], Dict[str, Tuple[Vector, Vector]]]] = {
    "boss_ferrum_siege_walker": pose_siege_walker,
    "monster_ferrum_rail_trooper": pose_rail_trooper,
    "monster_ferrum_smog_drone": pose_smog_drone,
    "boss_nozero_sentinel_of_yesterday": pose_sentinel_of_yesterday,
    "monster_nozero_crystal_crab": pose_crystal_crab,
    "monster_nozero_loop_wraith": pose_loop_wraith,
    "boss_miragem_oracle_sphinx": pose_oracle_sphinx,
    "boss_miragem_psychic_parasite": pose_psychic_parasite,
    "boss_vyr_bio_sovereign": pose_bio_sovereign,
    "boss_vyr_corrupted_alchemist": pose_corrupted_alchemist,
}


# ---------------------------------------------------------------------------
# Death Floor-Alignment Calibration
# ---------------------------------------------------------------------------
def calibrate_death_floor_offset(
    arm_obj: bpy.types.Object,
    mesh_objs: List[bpy.types.Object],
    rest_mats: Dict[str, Matrix],
    pose_fn: Callable,
    height_m: float,
    bn_list: List[str],
    base_min_z: float,
) -> float:
    """Compute Root.z shift at t=1.0 so collapsed Death pose sits cleanly on floor (z == base_min_z)."""
    final_pose = pose_fn("Death", 1.0, height_m, bn_list)
    apply_pose_world(arm_obj, rest_mats, final_pose, frame=0, insert_keys=False)
    bpy.context.view_layer.update()
    cur_min_z = compute_deformed_min_z(mesh_objs)
    return base_min_z - cur_min_z


# ---------------------------------------------------------------------------
# Action Authoring & NLA Push
# ---------------------------------------------------------------------------
def author_clip(
    arm_obj: bpy.types.Object,
    rest_mats: Dict[str, Matrix],
    pose_fn: Callable,
    clip_name: str,
    frame_end: int,
    height_m: float,
    bn_list: List[str],
    death_dz_fix: float = 0.0,
) -> bpy.types.Action:
    act = bpy.data.actions.new(name=clip_name)
    act.use_fake_user = True
    arm_obj.animation_data.action = act

    for fr in range(0, frame_end + 1):
        t = fr / float(frame_end)
        pose = pose_fn(clip_name, t, height_m, bn_list)
        if clip_name == "Death" and abs(death_dz_fix) > 1e-4:
            # Blend floor correction smoothly over the collapse phase (t in [0.18, 0.86])
            w = seg(t, 0.18, 0.86)
            add_loc(pose, "Root", dz=death_dz_fix * w)
        apply_pose_world(arm_obj, rest_mats, pose, frame=fr, insert_keys=True)

    # Set linear interpolation across densely baked integer frames so there is zero cubic overshoot
    for fc in act.fcurves:
        for kp in fc.keyframe_points:
            kp.interpolation = "LINEAR"

    # Push onto its own NLA track cleanly (unmuted so bake_anim_use_nla_strips exports each track)
    track = arm_obj.animation_data.nla_tracks.new()
    track.name = clip_name
    strip = track.strips.new(clip_name, 0, act)
    strip.name = clip_name
    track.mute = False
    arm_obj.animation_data.action = None
    return act


# ---------------------------------------------------------------------------
# Binary FBX AnimStack Discovery
# ---------------------------------------------------------------------------
def read_fbx_take_names(fbx_path: Path) -> List[str]:
    raw = fbx_path.read_bytes()
    # In binary FBX 7400, AnimStack object names are stored as "<name>\x00\x01AnimStack"
    matches = re.findall(rb"([\x20-\x7e]{1,160})\x00\x01AnimStack", raw)
    # Strip any trailing/leading garbage & deduplicate preserving order
    seen = set()
    out: List[str] = []
    for m in matches:
        s = m.decode("ascii", errors="ignore").strip()
        if s and s not in seen:
            seen.add(s)
            out.append(s)
    return out


# ---------------------------------------------------------------------------
# Surgical Text-Preserving .fbx.meta Patcher
# NEVER uses yaml.safe_dump, NEVER alters guid / externalObjects / materials!
# ---------------------------------------------------------------------------
def build_clip_yaml_block(clips: List[Tuple[str, str, int, int, int]]) -> str:
    """
    clips: list of (clip_name, take_name, internal_id, last_frame, loop_time)
    """
    lines: List[str] = ["    clipAnimations:"]
    for cname, tname, iid, last_fr, loop_t in clips:
        lines.extend([
            "    - serializedVersion: 16",
            f"      name: {cname}",
            f"      takeName: {tname}",
            f"      internalID: {iid}",
            "      firstFrame: 0",
            f"      lastFrame: {last_fr}",
            "      wrapMode: 0",
            "      orientationOffsetY: 0",
            "      level: 0",
            "      cycleOffset: 0",
            "      loop: 0",
            "      hasAdditiveReferencePose: 0",
            f"      loopTime: {loop_t}",
            "      loopBlend: 0",
            "      loopBlendOrientation: 0",
            "      loopBlendPositionY: 0",
            "      loopBlendPositionXZ: 0",
            "      keepOriginalOrientation: 1",
            "      keepOriginalPositionY: 1",
            "      keepOriginalPositionXZ: 1",
            "      heightFromFeet: 0",
            "      mirror: 0",
            "      curves: []",
            "      events: []",
            "      transformMask: []",
            "      maskType: 3",
            "      maskSource: {instanceID: 0}",
            "      additiveReferencePoseFrame: 0",
        ])
    return "\n".join(lines) + "\n"


def patch_meta_file(
    meta_path: Path,
    expected_clips: List[str],
    take_map: Dict[str, str],
) -> Dict[str, object]:
    text = meta_path.read_text(encoding="utf-8")
    orig_guid_m = re.search(r"^guid:\s*([0-9a-f]{32})\s*$", text, re.MULTILINE)
    orig_ext_m = re.search(r"^  externalObjects:.*$", text, re.MULTILINE)
    if not orig_guid_m:
        raise RuntimeError(f"Missing guid in {meta_path}")
    orig_guid = orig_guid_m.group(1)

    clips_spec: List[Tuple[str, str, int, int, int]] = []
    for idx, cname in enumerate(expected_clips, start=1):
        tname = take_map[cname]
        last_fr = CLIP_FRAMES[cname]
        loop_t = 1 if cname in LOOP_CLIPS else 0
        clips_spec.append((cname, tname, 100000 + idx, last_fr, loop_t))

    block = build_clip_yaml_block(clips_spec)

    # Replace existing clipAnimations block (handles empty `[]` OR populated multi-line block)
    new_text, n_clip = re.subn(
        r"^    clipAnimations:(?: \[\]\n|\n(?:    - .*\n|      .*\n)*)",
        block,
        text,
        count=1,
        flags=re.MULTILINE,
    )
    if n_clip != 1:
        raise RuntimeError(f"Failed to patch clipAnimations in {meta_path} (n={n_clip})")

    new_text, n_imp = re.subn(r"^  importAnimation:\s*\d+\s*$", "  importAnimation: 1", new_text, count=1, flags=re.MULTILINE)
    if n_imp != 1:
        raise RuntimeError(f"Failed to patch importAnimation in {meta_path} (n={n_imp})")

    new_text, n_type = re.subn(r"^  animationType:\s*\d+\s*$", "  animationType: 2", new_text, count=1, flags=re.MULTILINE)
    if n_type != 1:
        raise RuntimeError(f"Failed to patch animationType in {meta_path} (n={n_type})")

    # Keep avatarSetup intact or ensure valid Generic avatarSetup: 1 (Create From This Model)
    # Verify guid & externalObjects untouched
    after_guid_m = re.search(r"^guid:\s*([0-9a-f]{32})\s*$", new_text, re.MULTILINE)
    if not after_guid_m or after_guid_m.group(1) != orig_guid:
        raise RuntimeError(f"GUID mismatch after patch in {meta_path}")
    if orig_ext_m:
        after_ext_m = re.search(r"^  externalObjects:.*$", new_text, re.MULTILINE)
        if not after_ext_m or after_ext_m.group(0) != orig_ext_m.group(0):
            raise RuntimeError(f"externalObjects changed in {meta_path}")

    meta_path.write_text(new_text, encoding="utf-8")
    return {
        "guid": orig_guid,
        "guid_preserved": True,
        "animationType": 2,
        "importAnimation": 1,
        "clip_count": len(clips_spec),
        "take_map": take_map,
    }


# ---------------------------------------------------------------------------
# Re-Import Verification Audit
# ---------------------------------------------------------------------------
def verify_exported_fbx(
    fbx_path: Path,
    orig_verts: int,
    orig_bones: List[str],
    orig_mats: List[str],
    expected_clips: List[str],
    is_floating: bool,
) -> Dict[str, object]:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=str(fbx_path))

    arms = [o for o in bpy.context.scene.objects if o.type == "ARMATURE"]
    meshes = [o for o in bpy.context.scene.objects if o.type == "MESH"]
    arm = arms[0]
    verts = sum(len(m.data.vertices) for m in meshes)
    bones = [b.name for b in arm.data.bones]
    mats = sorted(set(ms.material.name for m in meshes for ms in m.material_slots if ms.material))
    has_uv = all(bool(m.data.uv_layers) for m in meshes)
    has_vg = all(bool(m.vertex_groups) for m in meshes)
    rest_mats = build_rest_matrices(arm)

    # Map re-imported actions cleanly to short clip names
    action_map: Dict[str, bpy.types.Action] = {}
    raw_action_names: List[str] = []
    double_prefix = False
    for ac in sorted(bpy.data.actions, key=lambda a: a.name):
        raw_action_names.append(ac.name)
        if "Armature|Armature|" in ac.name:
            double_prefix = True
        short = ac.name.split("|")[-1]
        if short in expected_clips and short not in action_map:
            action_map[short] = ac

    # Inspect raw binary FBX AnimStack names too
    raw_takes = read_fbx_take_names(fbx_path)
    take_map: Dict[str, str] = {}
    for tk in raw_takes:
        short = tk.split("|")[-1]
        if short in expected_clips and short not in take_map:
            take_map[short] = tk

    clip_metrics: Dict[str, Dict[str, object]] = {}
    all_ok = True
    for cname in expected_clips:
        ac = action_map.get(cname)
        if ac is None:
            clip_metrics[cname] = {"present": False}
            all_ok = False
            continue
        arm.animation_data.action = ac
        f0 = int(round(ac.frame_range[0]))
        f1 = int(round(ac.frame_range[1]))
        exp_f = CLIP_FRAMES[cname]

        # Sample poses at 0, mid points, and end
        def sample_world_mats(fr: int) -> Tuple[Dict[str, Matrix], Vector]:
            bpy.context.scene.frame_set(fr)
            bpy.context.view_layer.update()
            rm = {}
            for pb in arm.pose.bones:
                rm[pb.name] = pb.matrix_basis.to_3x3().copy()
            root_pb = arm.pose.bones.get("Root")
            root_w_loc = (rest_mats["Root"] @ root_pb.location) if root_pb else Vector((0, 0, 0))
            return rm, root_w_loc

        m_start, r_start = sample_world_mats(f0)
        m_end, r_end = sample_world_mats(f1)

        # Seam angle across all bones
        max_seam_deg = 0.0
        for bn in bones:
            dq = m_start[bn].to_quaternion().rotation_difference(m_end[bn].to_quaternion())
            ang = math.degrees(dq.angle)
            if ang > max_seam_deg:
                max_seam_deg = ang
        seam_loc = (r_end - r_start).length

        # Sample 12 intermediate frames for active bones (> 3 deg) and Root.z range
        active_bones = set()
        root_z_vals = []
        max_rot_deg = 0.0
        sample_frames = sorted(set(int(round(f0 + (f1 - f0) * k / 12.0)) for k in range(13)))
        bone_rots: Dict[str, List[Matrix]] = {bn: [] for bn in bones}
        for fr in sample_frames:
            mm, rr = sample_world_mats(fr)
            root_z_vals.append(rr.z)
            for bn in bones:
                bone_rots[bn].append(mm[bn])
        for bn in bones:
            q0 = bone_rots[bn][0].to_quaternion()
            bmax = 0.0
            for mm in bone_rots[bn][1:]:
                ang = math.degrees(q0.rotation_difference(mm.to_quaternion()).angle)
                if ang > bmax:
                    bmax = ang
            if bmax > 3.0:
                active_bones.add(bn)
            if bmax > max_rot_deg:
                max_rot_deg = bmax

        root_z_min = min(root_z_vals)
        root_z_max = max(root_z_vals)
        root_z_span = root_z_max - root_z_min

        # Death floor check
        death_min_z = None
        if cname == "Death":
            bpy.context.scene.frame_set(f1)
            bpy.context.view_layer.update()
            death_min_z = round(compute_deformed_min_z(meshes), 4)

        ok_len = (f1 - f0) == exp_f
        ok_seam = True if cname == "Death" else (max_seam_deg < 0.05 and seam_loc < 0.002)
        ok_bones = len(active_bones) >= 7
        ok_ground = True
        if cname == "Idle" and not is_floating:
            ok_ground = root_z_span < 0.001

        if not (ok_len and ok_seam and ok_bones and ok_ground):
            all_ok = False

        clip_metrics[cname] = {
            "present": True,
            "action_name": ac.name,
            "take_name": take_map.get(cname, ""),
            "frames": [f0, f1],
            "len_frames": f1 - f0,
            "expected_frames": exp_f,
            "seam_deg": round(max_seam_deg, 4),
            "seam_loc": round(seam_loc, 5),
            "active_bones": len(active_bones),
            "active_bone_names": sorted(active_bones),
            "max_rot_deg": round(max_rot_deg, 2),
            "root_z_span": round(root_z_span, 5),
            "death_min_z": death_min_z,
            "ok": ok_len and ok_seam and ok_bones and ok_ground,
        }

    ok_integrity = (
        verts == orig_verts
        and bones == orig_bones
        and mats == orig_mats
        and has_uv
        and has_vg
        and not double_prefix
        and len(action_map) == len(expected_clips)
        and len(take_map) == len(expected_clips)
    )
    if not ok_integrity:
        all_ok = False

    return {
        "verts": verts,
        "verts_preserved": verts == orig_verts,
        "bones_preserved": bones == orig_bones,
        "mats_preserved": mats == orig_mats,
        "has_uv": has_uv,
        "has_vg": has_vg,
        "double_prefix": double_prefix,
        "raw_action_names": raw_action_names,
        "raw_takes": raw_takes,
        "take_map": take_map,
        "clip_count": len(action_map),
        "expected_clip_count": len(expected_clips),
        "clips": clip_metrics,
        "pass": all_ok,
    }


def process_actor(rel: str, archetype: str, is_floating: bool, is_boss: bool, skip_meta: bool = False) -> Dict[str, object]:
    fbx_path = MODELS_ROOT / rel
    meta_path = Path(str(fbx_path) + ".meta")
    stem = fbx_path.stem
    expected_clips = ["Idle", "Walk", "Attack", "Skill", "Skill2", "Hit", "Death"] if is_boss else ["Idle", "Walk", "Attack", "Skill", "Hit", "Death"]
    pose_fn = POSE_FUNCS[stem]

    print(f"\n=== AUTHORING {stem} ({archetype}, {'float' if is_floating else 'grounded'}, {len(expected_clips)} clips) ===")
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=str(fbx_path))

    arms = [o for o in bpy.context.scene.objects if o.type == "ARMATURE"]
    meshes = [o for o in bpy.context.scene.objects if o.type == "MESH"]
    if len(arms) != 1 or not meshes:
        raise RuntimeError(f"Unexpected scene contents in {rel}: arms={len(arms)} meshes={len(meshes)}")

    arm = arms[0]
    orig_verts = sum(len(m.data.vertices) for m in meshes)
    orig_bones = [b.name for b in arm.data.bones]
    orig_mats = sorted(set(ms.material.name for m in meshes for ms in m.material_slots if ms.material))

    # Measure rest bounding height & floor
    pts = [m.matrix_world @ Vector(c) for m in meshes for c in m.bound_box]
    base_min_z = min(v.z for v in pts)
    height_m = max(0.3, max(v.z for v in pts) - base_min_z)

    # Clear old truncated actions & NLA tracks
    if arm.animation_data:
        for tr in list(arm.animation_data.nla_tracks):
            arm.animation_data.nla_tracks.remove(tr)
        arm.animation_data.action = None
    else:
        arm.animation_data_create()
    for ac in list(bpy.data.actions):
        bpy.data.actions.remove(ac)

    # Reset pose
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode="POSE")
    for pb in arm.pose.bones:
        pb.location = (0.0, 0.0, 0.0)
        pb.rotation_mode = "XYZ"
        pb.rotation_euler = (0.0, 0.0, 0.0)
        pb.scale = (1.0, 1.0, 1.0)

    scene = bpy.context.scene
    scene.render.fps = FPS
    scene.render.fps_base = 1.0
    scene.frame_start = 0
    scene.frame_end = 120

    rest_mats = build_rest_matrices(arm)

    # Calibrate Death floor offset so final collapsed corpse rests cleanly on the ground
    death_dz_fix = calibrate_death_floor_offset(arm, meshes, rest_mats, pose_fn, height_m, orig_bones, base_min_z)
    print(f"  height={height_m:.3f}m base_min_z={base_min_z:.4f} death_dz_fix={death_dz_fix:.4f}")

    # Author ALL 6/7 actions
    for cname in expected_clips:
        author_clip(
            arm, rest_mats, pose_fn, cname, CLIP_FRAMES[cname], height_m, orig_bones,
            death_dz_fix=death_dz_fix if cname == "Death" else 0.0,
        )

    bpy.ops.object.mode_set(mode="OBJECT")

    # Export in-place using bake_anim_use_nla_strips=True so each NLA track writes a clean short AnimStack name
    bpy.ops.export_scene.fbx(
        filepath=str(fbx_path),
        use_selection=False,
        object_types={"ARMATURE", "MESH"},
        use_mesh_modifiers=False,
        mesh_smooth_type="FACE",
        add_leaf_bones=False,
        primary_bone_axis="Y",
        secondary_bone_axis="X",
        bake_anim=True,
        bake_anim_use_all_bones=True,
        bake_anim_use_nla_strips=True,
        bake_anim_use_all_actions=False,
        bake_anim_force_startend_keying=True,
        bake_anim_step=1.0,
        bake_anim_simplify_factor=0.0,
        path_mode="AUTO",
    )

    # Verify by re-importing from disk
    ver = verify_exported_fbx(fbx_path, orig_verts, orig_bones, orig_mats, expected_clips, is_floating)

    # Surgically patch .fbx.meta using exact discovered FBX take names (unless --skip-meta)
    if skip_meta:
        meta_info = {"skipped": True, "take_map": ver["take_map"]}
    elif len(ver["take_map"]) == len(expected_clips):
        meta_info = patch_meta_file(meta_path, expected_clips, ver["take_map"])
    else:
        meta_info = {"error": "take_map incomplete", "take_map": ver["take_map"]}

    status = "PASS" if (ver["pass"] and "error" not in meta_info) else "FAIL"
    print(f"  [{status}] clips={ver['clip_count']}/{ver['expected_clip_count']} double_prefix={ver['double_prefix']} takes={ver['raw_takes']}")
    for cname in expected_clips:
        cm = ver["clips"].get(cname, {})
        print(
            f"    {cname:7s}: frames={cm.get('frames')} seam={cm.get('seam_deg')}° "
            f"bones={cm.get('active_bones')}/{len(orig_bones)} maxRot={cm.get('max_rot_deg')}° "
            f"rootZSpan={cm.get('root_z_span')} deathMinZ={cm.get('death_min_z')} ok={cm.get('ok')}"
        )

    return {
        "rel": rel,
        "stem": stem,
        "archetype": archetype,
        "is_floating": is_floating,
        "is_boss": is_boss,
        "height_m": round(height_m, 3),
        "base_min_z": round(base_min_z, 4),
        "death_dz_fix": round(death_dz_fix, 4),
        "verification": ver,
        "meta": meta_info,
        "pass": status == "PASS",
    }


def main() -> None:
    only_filter = None
    skip_meta = "--skip-meta" in sys.argv
    if "--only" in sys.argv:
        idx = sys.argv.index("--only")
        if idx + 1 < len(sys.argv):
            only_filter = set(sys.argv[idx + 1].split(","))

    results = []
    for rel, arch, is_fl, is_b in ACTORS:
        stem = Path(rel).stem
        if only_filter and stem not in only_filter:
            continue
        results.append(process_actor(rel, arch, is_fl, is_b, skip_meta=skip_meta))

    all_pass = all(r["pass"] for r in results)
    report = {
        "total": len(results),
        "passed": sum(1 for r in results if r["pass"]),
        "all_pass": all_pass,
        "actors": results,
    }
    audit_path = Path("/tmp/anim_audit_e_only.json") if only_filter else AUDIT_OUT
    audit_path.write_text(json.dumps(report, indent=2), encoding="utf-8")
    print(f"\n=== GROUP E AUDIT SUMMARY: {report['passed']}/{report['total']} PASSED -> {audit_path} ===")
    if not all_pass:
        sys.exit(2)


if __name__ == "__main__":
    main()
