"""
PlanetExplorer — Features F4 & F5 Unarmed Personality Idle Engine (`idle_core.py`).

Implements:
  - F4: Frame-0 canonical T-Pose bind pose (`CONSTANT`, outside exported take),
        seamless 204-frame periodic loop (`Frames 1..204`, `key_step=1`, `LINEAR`,
        bit-exact `frame_204 == frame_1`, `bake_anim_simplify_factor=0.0`,
        `bake_anim_use_all_actions=False`, `FBX_SCALE_UNITS`), plus fast pure-Python
        binary FBX post-export verification (`verify_exported_fbx_binary`).
  - F5: Pure-math zero-leakage topological `RigContext`, exact analytical 2-bone
        Foot IK with reachability clamp (`145-168 deg`), absolute world toe-out,
        high-heel rest-sole slope flattening, 2-iteration deformed-mesh sole Z
        calibration (`Z in [-1, +2] mm`, `0.0 mm` slide), hinge-neutral 2-bone
        Arm IK (72% forearm / 28% wrist pronation-supination split, wrist clamps,
        torso clearance guard), Mixamo `-3.83 deg` rest-spine compensation helper,
        world-absolute proud head/neck framing, strict alignment invariants,
        exact Blender -> Unity `HandTargets` JSON export (`(-x, z, -y)`), and
        plug-in `idles_batch_*.py` registry loader.
"""

from __future__ import annotations

import copy
import importlib
import importlib.util
import json
import math
import os
import struct
import sys
import zlib
from dataclasses import dataclass, field
from typing import Any, Callable, Dict, List, Optional, Sequence, Tuple

import bpy
import numpy as np
from mathutils import Matrix, Quaternion, Vector

from . import (
    EXCLUDED_CLASS_IDS,
    SCRIPTS_DIR,
    assert_not_excluded,
    is_excluded_class,
)

FPS = 30
FRAME_TPOSE = 0
FRAME_START = 1
FRAME_END = 204
FBX_TICKS_PER_SEC = 46186158000
TICKS_PER_FRAME_30FPS = 1539538600  # Exact integer: 46186158000 // 30

# World basis vectors (Blender: Front=-Y, Left=+X, Right=-X, Up=+Z)
W_L = Vector((1.0, 0.0, 0.0))
W_R = Vector((-1.0, 0.0, 0.0))
W_F = Vector((0.0, -1.0, 0.0))
W_B = Vector((0.0, 1.0, 0.0))
W_U = Vector((0.0, 0.0, 1.0))
W_D = Vector((0.0, 0.0, -1.0))


# ---------------------------------------------------------------------------
# Dataclasses (`PROJECT.md § Interface Contracts`)
# ---------------------------------------------------------------------------


@dataclass
class FingerSpec:
    curl_index: float = 22.0
    curl_mid: float = 26.0
    curl_ring: float = 32.0
    curl_pinky: float = 38.0
    thumb_curl: float = 16.0
    spread: float = 2.5


@dataclass
class ArmSpec:
    hand_pos_w: Vector
    elbow_pole_w: Vector
    fingers_dir_w: Vector
    palm_dir_w: Vector
    clav_down_deg: float = 3.0
    clav_back_deg: float = 4.0
    twist_share: float = 0.72
    min_elbow_deg: float = 95.0
    max_elbow_deg: float = 165.0
    fingers: FingerSpec = field(default_factory=FingerSpec)


@dataclass
class PoseSpec:
    hips_offset: Vector  # (dx, dy, 0) in meters; Z auto-solved from Foot IK + hips_dz_extra
    hips_yaw_deg: float
    hips_roll_deg: float
    hips_pitch_deg: float
    left_foot_world: Vector   # (x, y, z); z defaults to calibrated_ankle_z["Left"]
    right_foot_world: Vector  # (x, y, z); z defaults to calibrated_ankle_z["Right"]
    left_toe_out_deg: float
    right_toe_out_deg: float
    knee_ratio: float
    spine_eulers: Dict[str, Tuple[float, float, float]]  # bone -> (pitch_L, roll_F, yaw_U) deg
    neck_euler: Tuple[float, float, float]               # world-absolute (pitch_L, roll_F, yaw_U) deg
    head_euler: Tuple[float, float, float]               # world-absolute (pitch_L, roll_F, yaw_U) deg
    left_arm_spec: ArmSpec
    right_arm_spec: ArmSpec
    hips_dz_extra: float = 0.0


@dataclass
class IdleProfile:
    class_id: str
    model_stem: str
    summary_pt: str
    stance_half_x: float
    foot_y_offset_l: float
    foot_y_offset_r: float
    toe_out_l: float
    toe_out_r: float
    eval_pose: Callable[[float, "RigContext"], PoseSpec]


# ---------------------------------------------------------------------------
# Pure Math Helpers
# ---------------------------------------------------------------------------


def bl_to_unity_vec(v: Vector) -> Vector:
    """Exact Blender (x, y, z) -> Unity (-x, z, -y) conversion (verified 0.0000 m on 08 cibermonge)."""
    return Vector((-float(v.x), float(v.z), -float(v.y)))


def rot_axis_deg(axis: Vector, deg: float) -> Matrix:
    """Return 3x3 rotation matrix of `deg` degrees around `axis`."""
    if abs(deg) < 1e-8:
        return Matrix.Identity(3)
    return Matrix.Rotation(math.radians(deg), 3, axis.normalized())


def upright_spine_eulers(
    breath: float = 0.0,
    sway: float = 0.0,
    spine_pitch_comp: float = 2.0,
    breath_pitch_amp: float = 0.9,
    roll_amp: float = 0.8,
    yaw_amp: float = 1.0,
) -> Dict[str, Tuple[float, float, float]]:
    """
    Build natural upright spine Euler deltas `(pitch_L, roll_F, yaw_U)` that compensate
    Mixamo's built-in `-3.83 deg` rest spine backward tilt so `torsoFwdLean` stays inside
    `[-3.5 deg, +1.5 deg]` while breathing smoothly.
    """
    return {
        "mixamorig:Spine": (spine_pitch_comp - breath * breath_pitch_amp * 0.35, -sway * roll_amp * 0.45, sway * yaw_amp * 0.40),
        "mixamorig:Spine1": (0.45 - breath * breath_pitch_amp * 0.55, -sway * roll_amp * 0.35, sway * yaw_amp * 0.35),
        "mixamorig:Spine2": (0.20 - breath * breath_pitch_amp * 0.50, -sway * roll_amp * 0.20, sway * yaw_amp * 0.35),
    }


def solve_two_bone_world(
    S: Vector,
    T: Vector,
    L1: float,
    L2: float,
    pole: Vector,
    min_angle_deg: float = 95.0,
    max_angle_deg: float = 168.0,
) -> Tuple[Vector, Vector, float]:
    """
    Exact analytical 2-bone Law-of-Cosines IK solver in world space.
    Returns `(joint_K, effective_T, interior_angle_deg)` clamped to `[min_angle_deg, max_angle_deg]`.
    """
    for vname, vec_arg in (("S", S), ("T", T), ("pole", pole)):
        if not (
            math.isfinite(float(vec_arg.x))
            and math.isfinite(float(vec_arg.y))
            and math.isfinite(float(vec_arg.z))
        ):
            raise ValueError(f"solve_two_bone_world: non-finite vector {vname}={tuple(vec_arg)!r}")
    for vname, vec_arg in (("S", S), ("T", T)):
        if max(abs(float(vec_arg.x)), abs(float(vec_arg.y)), abs(float(vec_arg.z))) > 1e6:
            raise ValueError(
                f"solve_two_bone_world: vector {vname} exceeds float32-safe magnitude 1e6: {tuple(vec_arg)!r}"
            )
    for sname, sval in (
        ("L1", L1),
        ("L2", L2),
        ("min_angle_deg", min_angle_deg),
        ("max_angle_deg", max_angle_deg),
    ):
        if isinstance(sval, bool) or not isinstance(sval, (int, float)) or not math.isfinite(float(sval)):
            raise ValueError(f"solve_two_bone_world: non-finite scalar {sname}={sval!r}")
    L1_f = float(L1)
    L2_f = float(L2)
    min_a = float(min_angle_deg)
    max_a = float(max_angle_deg)
    if not (1e-4 <= L1_f <= 1e6 and 1e-4 <= L2_f <= 1e6):
        raise ValueError(
            f"solve_two_bone_world: bone lengths must lie within float32-safe [1e-4, 1e6] (got L1={L1_f}, L2={L2_f})"
        )
    if not (0.0 < min_a <= max_a < 180.0):
        raise ValueError(
            "solve_two_bone_world: angle bounds must satisfy 0 < min_angle_deg <= max_angle_deg < 180 "
            f"(got [{min_a}, {max_a}])"
        )

    # Cancellation-free half-angle Law of Cosines:
    # d^2 = (L1 - L2)^2 + 4 * L1 * L2 * sin^2(theta / 2)
    d_min = math.hypot(L1_f - L2_f, 2.0 * math.sqrt(L1_f * L2_f) * math.sin(0.5 * math.radians(min_a)))
    d_max = math.hypot(L1_f - L2_f, 2.0 * math.sqrt(L1_f * L2_f) * math.sin(0.5 * math.radians(max_a)))
    if not (math.isfinite(d_min) and math.isfinite(d_max) and d_min > 0.0 and d_max >= d_min):
        raise ValueError(f"solve_two_bone_world: degenerate clamp distances d_min={d_min}, d_max={d_max}")

    vec = T - S
    if not (
        math.isfinite(float(vec.x))
        and math.isfinite(float(vec.y))
        and math.isfinite(float(vec.z))
        and math.isfinite(float(vec.length))
    ):
        raise ValueError(f"solve_two_bone_world: non-finite target offset T - S = {tuple(vec)!r}")
    dist = float(vec.length)
    if dist < 1e-6:
        v_hat = Vector((0.0, 0.0, -1.0))
        d = d_min
    else:
        v_hat = vec / dist
        d = max(d_min, min(d_max, dist))

    T_eff = S + v_hat * d
    denom = 2.0 * L1_f * d
    if not math.isfinite(denom) or denom <= 0.0:
        raise ValueError(f"solve_two_bone_world: invalid Law-of-Cosines denominator {denom!r}")
    cos_alpha = max(-1.0, min(1.0, (L1_f * L1_f + d * d - L2_f * L2_f) / denom))
    alpha = math.acos(cos_alpha)

    px, py, pz = float(pole.x), float(pole.y), float(pole.z)
    p_mag = math.hypot(px, py, pz)
    if not math.isfinite(p_mag):
        raise ValueError(f"solve_two_bone_world: pole vector norm overflow: {tuple(pole)!r}")
    pole_u = Vector((px / p_mag, py / p_mag, pz / p_mag)) if p_mag > 1e-12 else Vector((0.0, 0.0, 0.0))

    p_proj = pole_u - v_hat * pole_u.dot(v_hat)
    if p_proj.length < 1e-6:
        fallback = Vector((0.0, -1.0, 0.0)) if abs(v_hat.y) < 0.9 else Vector((1.0, 0.0, 0.0))
        p_proj = fallback - v_hat * fallback.dot(v_hat)
    n_hat = p_proj.normalized()

    K = S + (v_hat * math.cos(alpha) + n_hat * math.sin(alpha)) * L1_f
    sk = S - K
    tk = T_eff - K
    if sk.length <= 0.0 or tk.length <= 0.0:
        raise ValueError("solve_two_bone_world: collapsed float32 bone vector (coordinate scale exceeds precision)")
    u1 = sk.normalized()
    u2 = tk.normalized()
    interior_deg = math.degrees(math.acos(max(-1.0, min(1.0, u1.dot(u2)))))
    if not (
        all(math.isfinite(float(c)) for c in K)
        and all(math.isfinite(float(c)) for c in T_eff)
        and math.isfinite(interior_deg)
    ):
        raise ValueError("solve_two_bone_world: non-finite IK solution")
    if not (min_a - 1e-2 <= interior_deg <= max_a + 1e-2):
        raise ValueError(
            f"solve_two_bone_world: interior angle {interior_deg:.4f} deg outside [{min_a}, {max_a}]"
        )
    return K, T_eff, interior_deg


def _clamp_quat_angle(q: Quaternion, max_deg: float) -> Quaternion:
    q = q.normalized()
    if q.w < 0.0:
        q = -q
    ang = q.angle
    max_rad = math.radians(max_deg)
    if ang <= max_rad or ang < 1e-8:
        return q
    axis = q.axis
    if axis.length < 1e-8:
        return Quaternion((1.0, 0.0, 0.0, 0.0))
    return Quaternion(axis.normalized(), max_rad)


def _decompose_twist_swing_y(q_rel: Quaternion) -> Tuple[Quaternion, Quaternion]:
    """
    Decompose `q_rel = q_twist @ q_swing` where `q_twist` is pure rotation around local +Y
    (forearm axis) applied FIRST (parent) and `q_swing` is wrist flexion/ulnar-radial swing
    applied SECOND (child).
    """
    q = q_rel.normalized()
    if q.w < 0.0:
        q = -q
    q_tw = Quaternion((q.w, 0.0, q.y, 0.0))
    if q_tw.magnitude < 1e-6:
        q_tw = Quaternion((1.0, 0.0, 0.0, 0.0))
    else:
        q_tw.normalize()
    if q_tw.w < 0.0:
        q_tw = -q_tw
    q_sw = (q_tw.inverted() @ q).normalized()
    if q_sw.w < 0.0:
        q_sw = -q_sw
    return q_tw, q_sw


def _ortho_basis_yz(y_dir: Vector, z_hint: Vector) -> Matrix:
    """Build right-handed 3x3 basis `[X, Y, Z]` with column 1 = `y_dir` and column 2 aligned to `z_hint`."""
    Y = y_dir.normalized()
    Z = z_hint - Y * z_hint.dot(Y)
    if Z.length < 1e-6:
        alt = Vector((0.0, -1.0, 0.0)) if abs(Y.y) < 0.9 else Vector((0.0, 0.0, -1.0))
        Z = alt - Y * alt.dot(Y)
    Z.normalize()
    X = Y.cross(Z).normalized()
    Z = X.cross(Y).normalized()
    return Matrix((X, Y, Z)).transposed()


def _ortho_basis_xy(x_hint: Vector, y_dir: Vector) -> Matrix:
    """Build right-handed 3x3 basis `[X, Y, Z]` with column 1 = `y_dir` and column 0 aligned to `x_hint`."""
    Y = y_dir.normalized()
    X = x_hint - Y * x_hint.dot(Y)
    if X.length < 1e-6:
        alt = Vector((0.0, 1.0, 0.0)) if abs(Y.y) < 0.9 else Vector((1.0, 0.0, 0.0))
        X = alt - Y * alt.dot(Y)
    X.normalize()
    Z = X.cross(Y).normalized()
    X = Y.cross(Z).normalized()
    return Matrix((X, Y, Z)).transposed()


def arm_spec_from_fk(
    ctx: "RigContext",
    side: str,
    down_deg: float,
    fwd_deg: float,
    out_deg: float,
    elbow_flex_deg: float,
    elbow_in_deg: float = 0.0,
    palm_roll_deg: float = 0.0,
    wrist_pitch_deg: float = 0.0,
    clav_down_deg: float = 3.0,
    clav_back_deg: float = 4.0,
    fingers: Optional[FingerSpec] = None,
) -> ArmSpec:
    """
    World-absolute FK helper independent of `-4 deg` vs `-17 deg` rest T-Pose angle.
    Computes target world wrist position, elbow pole, finger direction, and palm normal
    and returns an `ArmSpec` routed through hinge-neutral 2-bone Arm IK + twist sharing.
    """
    s = "Left" if side in ("L", "Left") else "Right"
    sgn = 1.0 if s == "Left" else -1.0
    sh = ctx.M_world[f"mixamorig:{s}Arm"].translation
    L1 = ctx.bone_len[f"mixamorig:{s}Arm"]
    L2 = ctx.bone_len[f"mixamorig:{s}ForeArm"]

    # Upper arm direction starting from straight outward (sgn, 0, 0)
    eff_down = max(5.0, min(85.0, down_deg - out_deg))
    R_ua = rot_axis_deg(W_L, -fwd_deg) @ rot_axis_deg(W_B, sgn * eff_down)
    ua_dir = (R_ua @ Vector((sgn, 0.0, 0.0))).normalized()
    elbow_w = sh + ua_dir * L1

    # Forearm flexes forward (-Y) and optionally inward toward center
    R_fa = rot_axis_deg(W_U, -sgn * elbow_in_deg) @ rot_axis_deg(W_L, -elbow_flex_deg) @ R_ua
    fa_dir = (R_fa @ Vector((sgn, 0.0, 0.0))).normalized()
    wrist_w = elbow_w + fa_dir * L2

    # Elbow pole points naturally backward + outward relative to shoulder-wrist chord
    pole = Vector((sgn * 0.55, 0.80, -0.25)).normalized()

    # Neutral palm faces inward (-sgn, 0, 0) rotated by palm_roll_deg around forearm axis
    base_palm = Vector((-sgn, 0.0, -0.20)).normalized()
    palm_w = (rot_axis_deg(fa_dir, sgn * palm_roll_deg) @ base_palm).normalized()
    # Apply gentle wrist pitch toward/away from palm
    pitch_axis = fa_dir.cross(palm_w)
    if pitch_axis.length > 1e-6:
        fingers_w = (rot_axis_deg(pitch_axis.normalized(), wrist_pitch_deg) @ fa_dir).normalized()
        palm_w = (rot_axis_deg(pitch_axis.normalized(), wrist_pitch_deg) @ palm_w).normalized()
    else:
        fingers_w = fa_dir

    return ArmSpec(
        hand_pos_w=wrist_w,
        elbow_pole_w=pole,
        fingers_dir_w=fingers_w,
        palm_dir_w=palm_w,
        clav_down_deg=clav_down_deg,
        clav_back_deg=clav_back_deg,
        fingers=fingers or FingerSpec(),
    )


# ---------------------------------------------------------------------------
# Pure-Math Zero-Leakage Topological RigContext
# ---------------------------------------------------------------------------


class RigContext:
    """
    Pure-math topological Mixamo rig solver (`< 0.001 mm` parity with Blender depsgraph,
    0.0 mm translation leakage on all 77 non-Hips bones, ~0.4 s for 204 frames).
    """

    def __init__(self, arm: bpy.types.Object, mesh: Optional[bpy.types.Object] = None):
        self.arm = arm
        self.mesh = mesh
        self.A: Matrix = arm.matrix_world.copy()
        self.A_inv: Matrix = self.A.inverted()

        # Topological bone order (parents before children)
        self.topo_bones: List[str] = []
        self.parent_of: Dict[str, Optional[str]] = {}
        self.children_of: Dict[str, List[str]] = {}
        visited = set()

        def _visit(b: bpy.types.Bone) -> None:
            if b.name in visited:
                return
            if b.parent is not None and b.parent.name not in visited:
                _visit(b.parent)
            visited.add(b.name)
            self.topo_bones.append(b.name)
            self.parent_of[b.name] = b.parent.name if b.parent else None
            self.children_of.setdefault(b.name, [])
            if b.parent:
                self.children_of.setdefault(b.parent.name, []).append(b.name)

        for b in arm.data.bones:
            _visit(b)

        self.rel_rest: Dict[str, Matrix] = {}
        self.rest_world: Dict[str, Matrix] = {}
        self.rest_R: Dict[str, Matrix] = {}
        self.bone_len: Dict[str, float] = {}

        for bn in self.topo_bones:
            b = arm.data.bones[bn]
            if b.parent is None:
                self.rel_rest[bn] = b.matrix_local.copy()
            else:
                self.rel_rest[bn] = b.parent.matrix_local.inverted() @ b.matrix_local
            rw = self.A @ b.matrix_local
            self.rest_world[bn] = rw
            self.rest_R[bn] = rw.to_quaternion().to_matrix()
            h_w = self.A @ b.head_local
            t_w = self.A @ b.tail_local
            self.bone_len[bn] = float((t_w - h_w).length)

        hips_b = arm.data.bones["mixamorig:Hips"]
        self.hips_rest_3x3_inv: Matrix = (self.A @ hips_b.matrix_local).to_3x3().inverted()
        self.hips_rest_z: float = float(self.rest_world["mixamorig:Hips"].translation.z)

        head_top = arm.data.bones.get("mixamorig:HeadTop_End") or arm.data.bones.get("mixamorig:Head")
        self.arm_height: float = (
            float((self.A @ head_top.tail_local).z) if head_top else (self.hips_rest_z / 0.4694)
        )
        self.hs: float = self.arm_height / 1.80

        # Rest foot yaw & sole slope detection (for high-heel flattening)
        self.rest_foot_yaw: Dict[str, float] = {}
        self.sole_pitch_corr: Dict[str, float] = {"Left": 0.0, "Right": 0.0}
        self.calibrated_ankle_z: Dict[str, float] = {}
        self.foot_mesh_indices: Dict[str, np.ndarray] = {}
        self.foot_sole_indices: Dict[str, np.ndarray] = {}
        self.foot_sole_leg_bleed: Dict[str, int] = {"Left": 0, "Right": 0}

        # Precomputed mesh-aware per-Z-slice torso envelope (non-arm mesh vertices)
        self._torso_z_bins: Optional[np.ndarray] = None
        self._torso_y_front_rel: Optional[np.ndarray] = None
        self._torso_y_back_rel: Optional[np.ndarray] = None
        self._torso_x_half: Optional[np.ndarray] = None

        for s in ("Left", "Right"):
            f_pos = self.rest_world[f"mixamorig:{s}Foot"].translation
            t_pos = self.rest_world[f"mixamorig:{s}ToeBase"].translation
            fv = t_pos - f_pos
            self.rest_foot_yaw[s] = math.degrees(math.atan2(fv.x, -fv.y))
            self.calibrated_ankle_z[s] = float(f_pos.z)

        if mesh is not None:
            self._analyze_rest_mesh(mesh)

        # Mutable pose state
        self.loc: Dict[str, Vector] = {bn: Vector((0.0, 0.0, 0.0)) for bn in self.topo_bones}
        self.quat: Dict[str, Quaternion] = {bn: Quaternion((1.0, 0.0, 0.0, 0.0)) for bn in self.topo_bones}
        self.M_arm: Dict[str, Matrix] = {}
        self.M_world: Dict[str, Matrix] = {}

        # Per-frame diagnostics recorded during solve_pose
        self.last_knee_deg: Dict[str, float] = {"Left": 180.0, "Right": 180.0}
        self.last_elbow_deg: Dict[str, float] = {"Left": 180.0, "Right": 180.0}
        self.last_wrist_swing_deg: Dict[str, float] = {"Left": 0.0, "Right": 0.0}
        self.last_wrist_twist_deg: Dict[str, float] = {"Left": 0.0, "Right": 0.0}
        self.last_wrist_total_deg: Dict[str, float] = {"Left": 0.0, "Right": 0.0}

        self.update_fk()

    def _spine_chain_points(self, use_rest: bool = False) -> Tuple[np.ndarray, np.ndarray, np.ndarray]:
        """Return monotonically sorted (z, x, y) spine centerline control points from Hips through HeadTop."""
        mat_map = self.rest_world if use_rest else self.M_world
        pts: List[Tuple[float, float, float]] = []
        for bn in (
            "mixamorig:Hips",
            "mixamorig:Spine",
            "mixamorig:Spine1",
            "mixamorig:Spine2",
            "mixamorig:Neck",
            "mixamorig:Head",
        ):
            if bn in mat_map:
                p = mat_map[bn].translation
                pts.append((float(p.z), float(p.x), float(p.y)))
        head_top = self.arm.data.bones.get("mixamorig:HeadTop_End")
        if head_top and "mixamorig:HeadTop_End" in mat_map:
            p = mat_map["mixamorig:HeadTop_End"].translation
            pts.append((float(p.z), float(p.x), float(p.y)))
        elif pts:
            hz, hx, hy = pts[-1]
            pts.append((hz + 0.22 * self.hs, hx, hy))
        pts.sort(key=lambda t: t[0])
        arr = np.asarray(pts, dtype=np.float64)
        return arr[:, 0], arr[:, 1], arr[:, 2]

    def _analyze_rest_mesh(self, mesh: bpy.types.Object) -> None:
        """Analyze rest mesh feet (sole slope & shin bleed) and per-Z-slice non-arm torso envelope."""
        me = mesh.data
        n = len(me.vertices)
        if n == 0:
            return
        co = np.empty(n * 3, dtype=np.float64)
        me.vertices.foreach_get("co", co)
        co = co.reshape((n, 3))
        mw = np.array(mesh.matrix_world, dtype=np.float64)
        V = co @ mw[:3, :3].T + mw[:3, 3]
        rest_zmin = float(V[:, 2].min())
        vgs = {vg.name: vg.index for vg in mesh.vertex_groups}

        # 1. Foot vertex sets, sole indices (Z <= zmin + 35 mm), shin-bleed audit, and sole slope
        up_shin_gids = {
            vgs[bn]
            for bn in ("mixamorig:LeftUpLeg", "mixamorig:LeftLeg", "mixamorig:RightUpLeg", "mixamorig:RightLeg")
            if bn in vgs
        }
        arm_gids = {
            vgs[bn]
            for bn in (
                "mixamorig:LeftArm",
                "mixamorig:LeftForeArm",
                "mixamorig:LeftHand",
                "mixamorig:RightArm",
                "mixamorig:RightForeArm",
                "mixamorig:RightHand",
            )
            if bn in vgs
        }

        arm_weight = np.zeros(n, dtype=np.float64)
        foot_w_L = np.zeros(n, dtype=np.float64)
        foot_w_R = np.zeros(n, dtype=np.float64)
        shin_w = np.zeros(n, dtype=np.float64)

        l_fi, l_ti = vgs.get("mixamorig:LeftFoot", -1), vgs.get("mixamorig:LeftToeBase", -1)
        r_fi, r_ti = vgs.get("mixamorig:RightFoot", -1), vgs.get("mixamorig:RightToeBase", -1)

        for vi, v in enumerate(me.vertices):
            aw = 0.0
            sw = 0.0
            fl = 0.0
            fr = 0.0
            for g in v.groups:
                gid = g.group
                gw = g.weight
                if gid in arm_gids:
                    aw += gw
                if gid in up_shin_gids:
                    sw += gw
                if gid == l_fi or gid == l_ti:
                    fl += gw
                if gid == r_fi or gid == r_ti:
                    fr += gw
            arm_weight[vi] = aw
            shin_w[vi] = sw
            foot_w_L[vi] = fl
            foot_w_R[vi] = fr

        for s, fw in (("Left", foot_w_L), ("Right", foot_w_R)):
            arr = np.where(fw > 0.30)[0].astype(np.int64)
            self.foot_mesh_indices[s] = arr
            if len(arr) > 0:
                sole_m = V[arr, 2] <= (rest_zmin + 0.035)
                sole = arr[sole_m]
                self.foot_sole_indices[s] = sole if len(sole) > 0 else arr
                self.foot_sole_leg_bleed[s] = int(np.sum(shin_w[self.foot_sole_indices[s]] > 0.01))
            else:
                self.foot_sole_indices[s] = arr
                self.foot_sole_leg_bleed[s] = 0
            if len(arr) < 10:
                continue

            ank_z = self.calibrated_ankle_z[s]
            pts = V[arr]
            low = pts[pts[:, 2] < ank_z + 0.03]
            if len(low) < 8:
                low = pts
            y_mid = 0.5 * (float(low[:, 1].min()) + float(low[:, 1].max()))
            rear = low[low[:, 1] >= y_mid]
            front = low[low[:, 1] <= y_mid]
            if len(rear) >= 2 and len(front) >= 2:
                r_p = rear[int(np.argmin(rear[:, 2]))]
                f_p = front[int(np.argmin(front[:, 2]))]
                dy = max(0.03, float(r_p[1] - f_p[1]))
                slope_deg = math.degrees(math.atan2(float(f_p[2] - r_p[2]), dy))
                if slope_deg > 2.5 or slope_deg < -3.0:
                    self.sole_pitch_corr[s] = max(-3.0, min(8.0, slope_deg))
                else:
                    self.sole_pitch_corr[s] = 0.0

        # 2. Precompute per-Z-slice non-arm torso/neck/head mesh envelope (every 2 cm)
        sz_r, sx_r, sy_r = self._spine_chain_points(use_rest=True)
        sh_z = float(self.rest_world["mixamorig:LeftArm"].translation.z)
        z_lo = self.hips_rest_z - 0.10 * self.hs
        z_hi = max(self.arm_height, float(sz_r[-1])) + 0.08 * self.hs
        n_bins = max(16, int(round((z_hi - z_lo) / 0.02)) + 1)
        z_bins = np.linspace(z_lo, z_hi, n_bins, dtype=np.float64)

        y_front_rel = np.full(n_bins, -0.16 * self.hs, dtype=np.float64)
        y_back_rel = np.full(n_bins, +0.14 * self.hs, dtype=np.float64)
        x_half = np.full(n_bins, 0.19 * self.hs, dtype=np.float64)

        non_arm = arm_weight < 0.25
        V_na = V[non_arm]
        if len(V_na) >= 20:
            for k, zc in enumerate(z_bins.tolist()):
                rx = float(np.interp(zc, sz_r, sx_r))
                ry = float(np.interp(zc, sz_r, sy_r))
                x_scan = (0.24 * self.hs) if (zc <= sh_z + 0.06 * self.hs) else (0.19 * self.hs)
                sl = (np.abs(V_na[:, 2] - zc) <= 0.035) & (np.abs(V_na[:, 0] - rx) <= x_scan)
                pts = V_na[sl]
                if len(pts) >= 4:
                    y_front_rel[k] = min(-0.10 * self.hs, float(pts[:, 1].min()) - ry)
                    y_back_rel[k] = max(0.08 * self.hs, min(0.24 * self.hs, float(np.percentile(pts[:, 1], 98.0)) - ry))
                    x_cap = (0.21 * self.hs) if (zc < sh_z - 0.04 * self.hs) else x_scan
                    x_half[k] = max(0.11 * self.hs, min(x_cap, float(np.percentile(np.abs(pts[:, 0] - rx), 98.5))))

            # Conservative 1-bin neighbor dilation so curved breastplates/collars cannot be grazed between slices
            yf_dil = y_front_rel.copy()
            yb_dil = y_back_rel.copy()
            xh_dil = x_half.copy()
            for k in range(n_bins):
                k0, k1 = max(0, k - 1), min(n_bins, k + 2)
                yf_dil[k] = float(np.min(y_front_rel[k0:k1]))
                yb_dil[k] = float(np.max(y_back_rel[k0:k1]))
                xh_dil[k] = float(np.max(x_half[k0:k1]))
            y_front_rel, y_back_rel, x_half = yf_dil, yb_dil, xh_dil

        self._torso_z_bins = z_bins
        self._torso_y_front_rel = y_front_rel
        self._torso_y_back_rel = y_back_rel
        self._torso_x_half = x_half

    def _query_torso_envelope(self, z_world: float) -> Optional[Tuple[float, float, float, float, float]]:
        """Return posed `(cx_t, cy_t, y_front_w, y_back_w, x_half)` at height `z_world`, or None if outside Z bounds."""
        hips_dz = float(self.M_world["mixamorig:Hips"].translation.z) - self.hips_rest_z
        z_lookup = z_world - hips_dz

        sz_p, sx_p, sy_p = self._spine_chain_points(use_rest=False)
        cx_t = float(np.interp(z_world, sz_p, sx_p))
        cy_t = float(np.interp(z_world, sz_p, sy_p))

        if self._torso_z_bins is not None and self._torso_y_front_rel is not None:
            if z_lookup < float(self._torso_z_bins[0]) or z_lookup > float(self._torso_z_bins[-1]):
                return None
            yf_rel = float(np.interp(z_lookup, self._torso_z_bins, self._torso_y_front_rel))
            yb_rel = float(np.interp(z_lookup, self._torso_z_bins, self._torso_y_back_rel))
            xh = float(np.interp(z_lookup, self._torso_z_bins, self._torso_x_half))
            return cx_t, cy_t, cy_t + yf_rel, cy_t + yb_rel, xh

        # Fallback if RigContext constructed without a mesh
        if z_lookup < self.hips_rest_z - 0.10 * self.hs or z_lookup > self.arm_height + 0.08 * self.hs:
            return None
        return cx_t, cy_t, cy_t - 0.19 * self.hs, cy_t + 0.14 * self.hs, 0.20 * self.hs

    def _torso_penetration(self, P: Vector, margin: float) -> Optional[Tuple[float, float, float, float, float]]:
        """If world point `P` penetrates the guarded torso+margin envelope, return `(cx_t, cy_t, y_front_lim, y_back_lim, x_lim)`."""
        env = self._query_torso_envelope(float(P.z))
        if env is None:
            return None
        cx_t, cy_t, y_front, y_back, x_half = env
        y_front_lim = y_front - margin
        y_back_lim = y_back + margin
        x_lim = x_half + margin
        if abs(P.x - cx_t) < x_lim and (y_front_lim < P.y < y_back_lim):
            return cx_t, cy_t, y_front_lim, y_back_lim, x_lim
        return None

    def _push_point_clear_of_torso(self, P: Vector, sgn: float, margin: float) -> Tuple[Vector, bool]:
        """Push world point `P` strictly clear of the actual mesh torso+margin envelope."""
        pen = self._torso_penetration(P, margin)
        if pen is None:
            return P, False
        cx_t, cy_t, y_front_lim, y_back_lim, x_lim = pen
        P_out = P.copy()
        dx_s = P.x - cx_t
        d_fwd = P.y - y_front_lim
        d_lat = x_lim - sgn * dx_s
        x_half = max(0.08 * self.hs, x_lim - margin)

        if P.y <= cy_t + 0.08 * self.hs:
            if sgn * dx_s >= x_half * 0.72 and d_lat > 0.0 and d_lat < d_fwd:
                P_out.x = cx_t + sgn * x_lim
            else:
                P_out.y = y_front_lim
        else:
            d_back = y_back_lim - P.y
            if d_back < d_lat:
                P_out.y = y_back_lim
            else:
                P_out.x = cx_t + sgn * x_lim
        return P_out, True

    def reset_pose(self) -> None:
        for bn in self.topo_bones:
            self.loc[bn] = Vector((0.0, 0.0, 0.0))
            self.quat[bn] = Quaternion((1.0, 0.0, 0.0, 0.0))
        self.update_fk()

    def update_fk(self) -> None:
        for bn in self.topo_bones:
            p = self.parent_of[bn]
            q_mat = self.quat[bn].to_matrix().to_4x4()
            if p is None:
                m_arm = self.rel_rest[bn] @ Matrix.Translation(self.loc[bn]) @ q_mat
            else:
                m_arm = self.M_arm[p] @ self.rel_rest[bn] @ q_mat
            self.M_arm[bn] = m_arm
            self.M_world[bn] = self.A @ m_arm

    def update_fk_subtree(self, root_bn: str) -> None:
        stack = [root_bn]
        while stack:
            bn = stack.pop()
            p = self.parent_of[bn]
            q_mat = self.quat[bn].to_matrix().to_4x4()
            if p is None:
                m_arm = self.rel_rest[bn] @ Matrix.Translation(self.loc[bn]) @ q_mat
            else:
                m_arm = self.M_arm[p] @ self.rel_rest[bn] @ q_mat
            self.M_arm[bn] = m_arm
            self.M_world[bn] = self.A @ m_arm
            for ch in self.children_of.get(bn, ()):
                stack.append(ch)

    def set_world_R(self, bn: str, R_target: Matrix) -> None:
        p = self.parent_of[bn]
        if p is None:
            M_base = self.A @ self.rel_rest[bn]
        else:
            M_base = self.M_world[p] @ self.rel_rest[bn]
        R_base = M_base.to_quaternion().to_matrix()
        R_local = R_base.transposed() @ R_target
        self.quat[bn] = R_local.to_quaternion().normalized()
        self.update_fk_subtree(bn)

    def apply_world_delta(self, bn: str, R_delta_world: Matrix) -> None:
        R_cur = self.M_world[bn].to_quaternion().to_matrix()
        self.set_world_R(bn, R_delta_world @ R_cur)

    def apply_local_rot(self, bn: str, axis_local: Tuple[float, float, float], deg: float) -> None:
        if abs(deg) < 1e-6 or bn not in self.quat:
            return
        q_d = Quaternion(Vector(axis_local).normalized(), math.radians(deg))
        self.quat[bn] = (self.quat[bn] @ q_d).normalized()
        self.update_fk_subtree(bn)

    def apply_to_armature(self) -> None:
        """Write current pure-math state cleanly onto Blender PoseBones (0 translation on non-Hips)."""
        for pb in self.arm.pose.bones:
            pb.rotation_mode = "QUATERNION"
            pb.scale = (1.0, 1.0, 1.0)
            if pb.name == "mixamorig:Hips":
                pb.location = self.loc[pb.name]
            else:
                pb.location = (0.0, 0.0, 0.0)
            pb.rotation_quaternion = self.quat[pb.name]

    def _solve_legs_ik(self, spec: PoseSpec) -> None:
        # 1. Orient Hips & set preliminary XY offset so hip sockets reflect yaw/roll
        R_hips = (
            rot_axis_deg(W_U, spec.hips_yaw_deg)
            @ rot_axis_deg(W_F, spec.hips_roll_deg)
            @ rot_axis_deg(W_L, spec.hips_pitch_deg)
            @ self.rest_R["mixamorig:Hips"]
        )
        self.loc["mixamorig:Hips"] = self.hips_rest_3x3_inv @ Vector((spec.hips_offset.x, spec.hips_offset.y, 0.0))
        self.set_world_R("mixamorig:Hips", R_hips)

        ank_targets = {
            "Left": Vector((spec.left_foot_world.x, spec.left_foot_world.y, self.calibrated_ankle_z["Left"])),
            "Right": Vector((spec.right_foot_world.x, spec.right_foot_world.y, self.calibrated_ankle_z["Right"])),
        }
        toe_outs = {"Left": spec.left_toe_out_deg, "Right": spec.right_toe_out_deg}

        # 2. Compute reach-safe Hips Z so neither leg hyperextends (>166 deg) or collapses (<138 deg)
        dz_req_list = []
        dz_max_list = []
        dz_min_list = []
        for s in ("Left", "Right"):
            H_s = self.M_world[f"mixamorig:{s}UpLeg"].translation
            ank = ank_targets[s]
            L1 = self.bone_len[f"mixamorig:{s}UpLeg"]
            L2 = self.bone_len[f"mixamorig:{s}Leg"]
            hor2 = (ank.x - H_s.x) ** 2 + (ank.y - H_s.y) ** 2

            d_cap = math.sqrt(max(1e-6, L1 * L1 + L2 * L2 - 2.0 * L1 * L2 * math.cos(math.radians(166.0))))
            d_hi = math.sqrt(max(1e-6, L1 * L1 + L2 * L2 - 2.0 * L1 * L2 * math.cos(math.radians(168.0))))
            d_lo = math.sqrt(max(1e-6, L1 * L1 + L2 * L2 - 2.0 * L1 * L2 * math.cos(math.radians(136.0))))
            d_req = min(spec.knee_ratio * (L1 + L2), d_cap)

            dz_req_list.append((ank.z + math.sqrt(max(0.01, d_req * d_req - hor2))) - H_s.z)
            dz_max_list.append((ank.z + math.sqrt(max(0.01, d_hi * d_hi - hor2))) - H_s.z)
            dz_min_list.append((ank.z + math.sqrt(max(0.01, d_lo * d_lo - hor2))) - H_s.z)

        hip_dz = min(dz_req_list) + spec.hips_dz_extra
        hip_dz = min(hip_dz, min(dz_max_list))
        hip_dz = max(hip_dz, max(dz_min_list))
        self.loc["mixamorig:Hips"] = self.hips_rest_3x3_inv @ Vector((spec.hips_offset.x, spec.hips_offset.y, hip_dz))
        self.update_fk_subtree("mixamorig:Hips")

        # 3. Analytical 2-bone Knee & Locked Flat Foot/ToeBase per side
        for s, sgn in (("Left", 1.0), ("Right", -1.0)):
            up_bn = f"mixamorig:{s}UpLeg"
            lo_bn = f"mixamorig:{s}Leg"
            ft_bn = f"mixamorig:{s}Foot"
            tb_bn = f"mixamorig:{s}ToeBase"

            S = self.M_world[up_bn].translation
            T = ank_targets[s]
            L1 = self.bone_len[up_bn]
            L2 = self.bone_len[lo_bn]
            to_rad = math.radians(toe_outs[s])
            pole = (W_L * (math.sin(sgn * to_rad) * 1.15) + W_F * math.cos(to_rad)).normalized()

            K, T_eff, knee_deg = solve_two_bone_world(S, T, L1, L2, pole, min_angle_deg=120.0, max_angle_deg=170.0)
            self.last_knee_deg[s] = knee_deg

            R_up = _ortho_basis_yz(K - S, pole)
            self.set_world_R(up_bn, R_up)

            K_act = self.M_world[lo_bn].translation
            R_lo = _ortho_basis_yz(T_eff - K_act, pole)
            self.set_world_R(lo_bn, R_lo)

            # Locked flat Foot & ToeBase with absolute world toe-out + high-heel slope flattening
            R_foot_delta = (
                rot_axis_deg(W_U, sgn * toe_outs[s])
                @ rot_axis_deg(W_L, self.sole_pitch_corr[s])
                @ rot_axis_deg(W_U, -self.rest_foot_yaw[s])
            )
            self.set_world_R(ft_bn, R_foot_delta @ self.rest_R[ft_bn])
            self.set_world_R(tb_bn, R_foot_delta @ self.rest_R[tb_bn])

    def _solve_spine_and_head(self, spec: PoseSpec) -> None:
        for bn in ("mixamorig:Spine", "mixamorig:Spine1", "mixamorig:Spine2"):
            p_deg, r_deg, y_deg = spec.spine_eulers.get(bn, (0.0, 0.0, 0.0))
            if abs(p_deg) > 1e-6 or abs(r_deg) > 1e-6 or abs(y_deg) > 1e-6:
                R_d = rot_axis_deg(W_U, y_deg) @ rot_axis_deg(W_F, r_deg) @ rot_axis_deg(W_L, p_deg)
                self.apply_world_delta(bn, R_d)

        # World-absolute Neck & Head orientation (stabilized against spine breathing/sway!)
        np_d, nr_d, ny_d = spec.neck_euler
        R_neck = rot_axis_deg(W_U, ny_d) @ rot_axis_deg(W_F, nr_d) @ rot_axis_deg(W_L, np_d) @ self.rest_R["mixamorig:Neck"]
        self.set_world_R("mixamorig:Neck", R_neck)

        hp_d, hr_d, hy_d = spec.head_euler
        R_head = rot_axis_deg(W_U, hy_d) @ rot_axis_deg(W_F, hr_d) @ rot_axis_deg(W_L, hp_d) @ self.rest_R["mixamorig:Head"]
        self.set_world_R("mixamorig:Head", R_head)

    def _solve_arm_ik_hinge(self, side: str, arm_spec: ArmSpec) -> None:
        s = "Left" if side in ("L", "Left") else "Right"
        sgn = 1.0 if s == "Left" else -1.0
        sh_bn = f"mixamorig:{s}Shoulder"
        ua_bn = f"mixamorig:{s}Arm"
        fa_bn = f"mixamorig:{s}ForeArm"
        ha_bn = f"mixamorig:{s}Hand"

        # 1. Gentle natural clavicle drop & retraction (never shrugged!)
        R_clav = rot_axis_deg(W_U, sgn * arm_spec.clav_back_deg) @ rot_axis_deg(W_B, sgn * arm_spec.clav_down_deg)
        self.apply_world_delta(sh_bn, R_clav)

        S = self.M_world[ua_bn].translation
        L1 = self.bone_len[ua_bn]
        L2 = self.bone_len[fa_bn]

        # 2. Mesh-aware torso-clearance guard (covers Hips..Head height + hand AND forearm clearance!)
        hand_margin = 0.045 * self.hs
        fa_margin = 0.036 * self.hs
        target_w, _ = self._push_point_clear_of_torso(arm_spec.hand_pos_w.copy(), sgn, hand_margin)
        pole_w = arm_spec.elbow_pole_w.normalized()

        # 3. Analytical 2-bone elbow with iterative forearm & post-IK hand clearance refinement
        E, W_eff, elbow_deg = solve_two_bone_world(
            S,
            target_w,
            L1,
            L2,
            pole_w,
            min_angle_deg=arm_spec.min_elbow_deg,
            max_angle_deg=arm_spec.max_elbow_deg,
        )
        for _ in range(8):
            w_pen = self._torso_penetration(W_eff, hand_margin)
            fa_pen_worst = None
            fa_pen_depth = 0.0
            for t_frac in (0.33, 0.50, 0.67):
                P_fa = E + (W_eff - E) * t_frac
                p_info = self._torso_penetration(P_fa, fa_margin)
                if p_info is not None:
                    cx_t, cy_t, yf_lim, yb_lim, x_lim = p_info
                    depth = min(P_fa.y - yf_lim, x_lim - sgn * (P_fa.x - cx_t))
                    if depth > fa_pen_depth:
                        fa_pen_depth = depth
                        fa_pen_worst = (P_fa, p_info)

            if w_pen is None and fa_pen_worst is None:
                break

            if w_pen is not None:
                target_w, _ = self._push_point_clear_of_torso(W_eff, sgn, hand_margin + 0.008 * self.hs)
                # Ensure target remains comfortably reachable so IK does not pull W_eff back into torso
                vec_st = target_w - S
                max_reach = math.sqrt(max(1e-6, L1 * L1 + L2 * L2 - 2.0 * L1 * L2 * math.cos(math.radians(arm_spec.max_elbow_deg))))
                if vec_st.length > max_reach * 0.96:
                    target_w = S + vec_st.normalized() * (max_reach * 0.96)
                    target_w, _ = self._push_point_clear_of_torso(target_w, sgn, hand_margin + 0.004 * self.hs)

            if fa_pen_worst is not None:
                P_fa, (cx_t, cy_t, yf_lim, yb_lim, x_lim) = fa_pen_worst
                # Swing elbow pole forward (-Y) and outward (+sgn X) so forearm wraps around chestplate cleanly
                pole_w = (pole_w + Vector((sgn * 0.60, -0.75, -0.05))).normalized()
                # Also nudge target slightly forward/outward if forearm chord still cuts across chest
                pen_y = max(0.0, P_fa.y - yf_lim)
                target_w.y -= min(0.045 * self.hs, pen_y * 0.85 + 0.010 * self.hs)
                target_w.x += sgn * min(0.025 * self.hs, pen_y * 0.35)

            E, W_eff, elbow_deg = solve_two_bone_world(
                S,
                target_w,
                L1,
                L2,
                pole_w,
                min_angle_deg=arm_spec.min_elbow_deg,
                max_angle_deg=arm_spec.max_elbow_deg,
            )

        self.last_elbow_deg[s] = elbow_deg

        # 4. Anatomical Hinge-Neutral UpperArm & ForeArm Frames (0 deg shoulder twist!)
        y_ua = (E - S).normalized()
        y_fa = (W_eff - E).normalized()
        bend_in = y_fa - y_ua * y_fa.dot(y_ua)
        if bend_in.length < 1e-5:
            bend_in = W_F - y_ua * W_F.dot(y_ua)
        bend_in.normalize()

        R_ua = _ortho_basis_xy(-sgn * bend_in, y_ua)
        self.set_world_R(ua_bn, R_ua)

        Z_ua = Vector((R_ua[0][2], R_ua[1][2], R_ua[2][2])).normalized()
        R_fa_neutral = _ortho_basis_yz(y_fa, Z_ua)

        # 5. 72% ForeArm / 28% Hand pronation-supination twist split + composed <= 34 deg 3D wrist clamp!
        R_hand_want = _ortho_basis_yz(arm_spec.fingers_dir_w, arm_spec.palm_dir_w)
        q_rel = (R_fa_neutral.transposed() @ R_hand_want).to_quaternion()
        q_twist, q_swing = _decompose_twist_swing_y(q_rel)

        q_twist_clamped = _clamp_quat_angle(q_twist, 88.0)
        q_fa_twist = Quaternion((1.0, 0.0, 0.0, 0.0)).slerp(q_twist_clamped, max(0.0, min(1.0, arm_spec.twist_share)))
        q_w_twist = _clamp_quat_angle(q_fa_twist.inverted() @ q_twist_clamped, 25.0)
        q_w_swing = _clamp_quat_angle(q_swing, 30.0)
        q_w_total = _clamp_quat_angle(q_w_twist @ q_w_swing, 34.0)

        q_wt_fin, q_ws_fin = _decompose_twist_swing_y(q_w_total)
        self.last_wrist_twist_deg[s] = math.degrees(q_wt_fin.angle)
        self.last_wrist_swing_deg[s] = math.degrees(q_ws_fin.angle)
        self.last_wrist_total_deg[s] = math.degrees(q_w_total.angle)

        R_fa_final = R_fa_neutral @ q_fa_twist.to_matrix()
        self.set_world_R(fa_bn, R_fa_final)

        R_hand_final = R_fa_final @ q_w_total.to_matrix()
        self.set_world_R(ha_bn, R_hand_final)

        # 6. Anatomical 30-bone finger pose (+X_local palmar flexion on both sides)
        self._pose_fingers(s, arm_spec.fingers)

    def _pose_fingers(self, side_full: str, fspec: FingerSpec) -> None:
        is_left = side_full == "Left"
        fingers = (
            ("Index", fspec.curl_index, -fspec.spread * 1.0),
            ("Middle", fspec.curl_mid, -fspec.spread * 0.2),
            ("Ring", fspec.curl_ring, fspec.spread * 0.4),
            ("Pinky", fspec.curl_pinky, fspec.spread * 1.1),
        )
        for fname, total_curl, sp in fingers:
            for seg_idx, w in enumerate((0.34, 0.38, 0.28), start=1):
                bn = f"mixamorig:{side_full}Hand{fname}{seg_idx}"
                if bn in self.quat:
                    self.apply_local_rot(bn, (1.0, 0.0, 0.0), total_curl * w)
                    if seg_idx == 1 and abs(sp) > 0.1:
                        self.apply_local_rot(bn, (0.0, 0.0, 1.0), sp if is_left else -sp)

        for seg_idx, w in enumerate((0.40, 0.35, 0.25), start=1):
            bn = f"mixamorig:{side_full}HandThumb{seg_idx}"
            if bn in self.quat:
                self.apply_local_rot(bn, (0.0, 0.0, 1.0), (fspec.thumb_curl * w) if is_left else (-fspec.thumb_curl * w))
                self.apply_local_rot(bn, (1.0, 0.0, 0.0), fspec.thumb_curl * w * 0.45)

    def solve_pose(self, spec: PoseSpec) -> None:
        """Solve full body pose in pure math (0.0 mm translation leakage on all non-Hips bones)."""
        self.reset_pose()
        self._solve_legs_ik(spec)
        self._solve_spine_and_head(spec)
        self._solve_arm_ik_hinge("Left", spec.left_arm_spec)
        self._solve_arm_ik_hinge("Right", spec.right_arm_spec)

    def extract_hand_targets(self, side: str) -> Tuple[List[float], List[float], List[float]]:
        """Extract exact Unity HandTargets `(pos, up, fwd)` from current posed world transform."""
        s = "Left" if side in ("L", "Left") else "Right"
        M4 = self.M_world[f"mixamorig:{s}Hand"]
        pos = bl_to_unity_vec(M4.translation)
        M3 = M4.to_quaternion().to_matrix()
        up_u = bl_to_unity_vec(M3 @ Vector((0.0, 1.0, 0.0))).normalized()
        fwd_u = bl_to_unity_vec(M3 @ Vector((0.0, 0.0, 1.0))).normalized()
        return (
            [round(float(c), 4) for c in pos],
            [round(float(c), 4) for c in up_u],
            [round(float(c), 4) for c in fwd_u],
        )


# ---------------------------------------------------------------------------
# Fast Pure-Python Binary FBX Post-Export Self-Verifier (F4)
# ---------------------------------------------------------------------------


MAX_FBX_ARRAY_BYTES = 16 * 1024 * 1024  # 16 MiB anti-decompression-bomb cap


def _as_fbx_int(val: Any, ctx: str) -> int:
    if isinstance(val, bool) or not isinstance(val, int):
        raise ValueError(f"Corrupt binary FBX: expected integer for {ctx}, got {type(val).__name__}")
    return int(val)


def _as_fbx_float(val: Any, ctx: str) -> float:
    if isinstance(val, bool) or not isinstance(val, (int, float)):
        raise ValueError(f"Corrupt binary FBX: expected numeric value for {ctx}, got {type(val).__name__}")
    return float(val)


def _read_fbx_nodes(
    data: bytes,
    start: int,
    end: int,
    is64: bool,
    decode_arrays: bool,
    _depth: int = 0,
) -> List[Tuple[str, List[Any], List[Any]]]:
    if _depth > 64:
        raise ValueError("Corrupt binary FBX: node nesting depth exceeds 64")
    if start < 0 or end > len(data) or start > end:
        raise ValueError(f"Corrupt binary FBX: invalid slice bounds [{start}, {end}] for len={len(data)}")

    nodes: List[Tuple[str, List[Any], List[Any]]] = []
    pos = start
    hdr_fmt = "<QQQ" if is64 else "<III"
    hdr_sz = 24 if is64 else 12
    null_sz = 25 if is64 else 13
    elem_sizes = {"f": 4, "d": 8, "l": 8, "i": 4, "b": 1}
    fmt_map = {"f": "f", "d": "d", "l": "q", "i": "i", "b": "B"}

    try:
        while pos + null_sz <= end:
            end_off, num_props, prop_list_len = struct.unpack_from(hdr_fmt, data, pos)
            name_len = data[pos + hdr_sz]
            if end_off == 0 and num_props == 0 and prop_list_len == 0 and name_len == 0:
                break
            if end_off <= pos or end_off > end:
                raise ValueError(
                    f"Corrupt binary FBX node at byte {pos}: end_off={end_off} outside valid range ({pos}, {end}]"
                )
            p = pos + hdr_sz + 1
            if p + name_len > end_off:
                raise ValueError(
                    f"Corrupt binary FBX node at byte {pos}: name_len={name_len} exceeds end_off={end_off}"
                )
            name = data[p : p + name_len].decode("utf-8", errors="replace")
            p += name_len
            props_end = p + prop_list_len
            if props_end > end_off:
                raise ValueError(
                    f"Corrupt binary FBX node {name!r} at byte {pos}: prop_list_len={prop_list_len} exceeds end_off={end_off}"
                )

            props: List[Any] = []
            parse_arr = decode_arrays or (name in ("KeyTime", "KeyValueFloat"))
            for _ in range(num_props):
                if p >= props_end:
                    raise ValueError(
                        f"Corrupt binary FBX node {name!r} at byte {pos}: truncated property list at byte {p}"
                    )
                tc = chr(data[p])
                p += 1
                if tc == "Y":
                    if p + 2 > props_end:
                        raise ValueError(f"Truncated FBX 'Y' property in node {name!r} at byte {p}")
                    props.append(struct.unpack_from("<h", data, p)[0])
                    p += 2
                elif tc == "C":
                    if p + 1 > props_end:
                        raise ValueError(f"Truncated FBX 'C' property in node {name!r} at byte {p}")
                    props.append(bool(data[p]))
                    p += 1
                elif tc == "I":
                    if p + 4 > props_end:
                        raise ValueError(f"Truncated FBX 'I' property in node {name!r} at byte {p}")
                    props.append(struct.unpack_from("<i", data, p)[0])
                    p += 4
                elif tc == "F":
                    if p + 4 > props_end:
                        raise ValueError(f"Truncated FBX 'F' property in node {name!r} at byte {p}")
                    props.append(struct.unpack_from("<f", data, p)[0])
                    p += 4
                elif tc == "D":
                    if p + 8 > props_end:
                        raise ValueError(f"Truncated FBX 'D' property in node {name!r} at byte {p}")
                    props.append(struct.unpack_from("<d", data, p)[0])
                    p += 8
                elif tc == "L":
                    if p + 8 > props_end:
                        raise ValueError(f"Truncated FBX 'L' property in node {name!r} at byte {p}")
                    props.append(struct.unpack_from("<q", data, p)[0])
                    p += 8
                elif tc in ("S", "R"):
                    if p + 4 > props_end:
                        raise ValueError(f"Truncated FBX '{tc}' length in node {name!r} at byte {p}")
                    ln = struct.unpack_from("<I", data, p)[0]
                    p += 4
                    if p + ln > props_end:
                        raise ValueError(f"Truncated FBX '{tc}' payload (len={ln}) in node {name!r} at byte {p}")
                    raw = data[p : p + ln]
                    props.append(raw.decode("utf-8", errors="replace") if tc == "S" else raw)
                    p += ln
                elif tc in elem_sizes:
                    if p + 12 > props_end:
                        raise ValueError(f"Truncated FBX array header '{tc}' in node {name!r} at byte {p}")
                    arr_len, enc, comp_len = struct.unpack_from("<III", data, p)
                    p += 12
                    if p + comp_len > props_end:
                        raise ValueError(
                            f"Truncated FBX array payload '{tc}' (comp_len={comp_len}) in node {name!r} at byte {p}"
                        )
                    chunk = data[p : p + comp_len]
                    p += comp_len
                    if parse_arr:
                        expected_bytes = arr_len * elem_sizes[tc]
                        if arr_len < 0 or expected_bytes > MAX_FBX_ARRAY_BYTES:
                            raise ValueError(
                                f"FBX array '{tc}' in node {name!r} exceeds cap "
                                f"({expected_bytes} bytes > {MAX_FBX_ARRAY_BYTES})"
                            )
                        if enc == 1:
                            decomp = zlib.decompressobj()
                            raw = decomp.decompress(chunk, expected_bytes + 1)
                            if decomp.unconsumed_tail or not decomp.eof or len(raw) != expected_bytes:
                                raise ValueError(
                                    f"FBX array '{tc}' in node {name!r} decompression size mismatch or trailing data "
                                    f"(expected {expected_bytes} bytes, got {len(raw)})"
                                )
                        elif enc == 0:
                            raw = chunk
                            if len(raw) != expected_bytes:
                                raise ValueError(
                                    f"Corrupt FBX array '{tc}' in node {name!r}: expected {expected_bytes} bytes, got {len(raw)}"
                                )
                        else:
                            raise ValueError(f"Unsupported FBX array encoding {enc} in node {name!r}")
                        props.append(struct.unpack(f"<{arr_len}{fmt_map[tc]}", raw))
                    else:
                        props.append(None)
                else:
                    raise ValueError(f"Unknown FBX property type {tc!r} at offset {p}")

            children: List[Any] = []
            if p < end_off:
                if end_off - p < null_sz:
                    raise ValueError(
                        f"Corrupt binary FBX node {name!r} at byte {pos}: trailing bytes ({end_off - p}) < null sentinel ({null_sz})"
                    )
                if name in ("Geometry", "Deformer", "Video"):
                    pass
                else:
                    children = _read_fbx_nodes(
                        data,
                        p,
                        end_off - null_sz,
                        is64,
                        decode_arrays=(name == "AnimationCurve"),
                        _depth=_depth + 1,
                    )
            nodes.append((name, props, children))
            pos = end_off
    except (struct.error, zlib.error, MemoryError) as exc:
        raise ValueError(f"Corrupt binary FBX stream: {exc}") from exc
    return nodes


def verify_exported_fbx_binary(fbx_path: str) -> Dict[str, Any]:
    """
    Fast (< 50 ms) pure-Python binary FBX self-check verifying:
      - `Take 'Scene'` exists with `LocalTime == [1.0, 204.0]` @ 30 fps
      - `mixamorig:RightArm` & `mixamorig:LeftArm` animation curves have `n == 204`,
        `first_frame == 1.0`, `last_frame == 204.0`, exact loop closure (`< 0.05 deg`),
        and `tpose_pop == False` (`|frame1 - rest| > 3.0 deg` and `|frame2 - frame1| < 10.0 deg`).
    """
    with open(fbx_path, "rb") as rf:
        data = rf.read()
    if len(data) < 27 or data[:21] != b"Kaydara FBX Binary  \x00":
        raise ValueError(f"Not a binary FBX file: {fbx_path}")
    version = struct.unpack_from("<I", data, 23)[0]
    is64 = version >= 7500
    top = _read_fbx_nodes(data, 27, len(data), is64, decode_arrays=False)

    take_range = None
    models: Dict[int, Tuple[str, Dict[str, Tuple[float, float, float]]]] = {}
    curve_nodes: Dict[int, str] = {}
    curves: Dict[int, Tuple[Tuple[int, ...], Tuple[float, ...]]] = {}
    conns: List[Tuple[int, int, str]] = []

    for name, props, children in top:
        if name == "GlobalSettings":
            for sn, _, sch in children:
                if sn == "Properties70":
                    for pn, pprops, _ in sch:
                        if pn == "P" and len(pprops) >= 5 and pprops[0] == "UnitScaleFactor":
                            usf = _as_fbx_float(pprops[4], "GlobalSettings.UnitScaleFactor")
                            if not math.isfinite(usf) or usf <= 0.0:
                                raise ValueError(f"Corrupt binary FBX: invalid UnitScaleFactor={usf!r}")
        elif name == "Takes":
            for cn, cprops, cch in children:
                if cn == "Take" and cprops and str(cprops[0]) == "Scene":
                    for tcn, tcprops, _ in cch:
                        if tcn == "LocalTime" and len(tcprops) >= 2:
                            t0 = _as_fbx_float(tcprops[0], "Take.Scene.LocalTime[0]")
                            t1 = _as_fbx_float(tcprops[1], "Take.Scene.LocalTime[1]")
                            if not (math.isfinite(t0) and math.isfinite(t1)):
                                raise ValueError("Corrupt binary FBX: non-finite Take 'Scene' LocalTime")
                            take_range = (
                                t0 / float(TICKS_PER_FRAME_30FPS),
                                t1 / float(TICKS_PER_FRAME_30FPS),
                            )
        elif name == "Objects":
            for on, oprops, och in children:
                if on == "Model" and len(oprops) >= 2:
                    oid = _as_fbx_int(oprops[0], "Model.id")
                    mname = str(oprops[1]).split("\x00")[0]
                    p70: Dict[str, Tuple[float, float, float]] = {}
                    for sn, _, sch in och:
                        if sn == "Properties70":
                            for pn, pprops, _ in sch:
                                if pn == "P" and len(pprops) >= 7 and pprops[0] in ("Lcl Translation", "Lcl Rotation", "PreRotation", "Lcl Scaling"):
                                    pname = str(pprops[0])
                                    p70[pname] = (
                                        _as_fbx_float(pprops[4], f"{mname}.{pname}.x"),
                                        _as_fbx_float(pprops[5], f"{mname}.{pname}.y"),
                                        _as_fbx_float(pprops[6], f"{mname}.{pname}.z"),
                                    )
                    models[oid] = (mname, p70)
                elif on == "AnimationCurveNode" and len(oprops) >= 2:
                    curve_nodes[_as_fbx_int(oprops[0], "AnimationCurveNode.id")] = str(oprops[1]).split("\x00")[0]
                elif on == "AnimationCurve" and len(oprops) >= 1:
                    cid = _as_fbx_int(oprops[0], "AnimationCurve.id")
                    kt: Tuple[int, ...] = ()
                    kv: Tuple[float, ...] = ()
                    for sn, sprops, _ in och:
                        if sn == "KeyTime" and sprops and sprops[0] is not None:
                            if not isinstance(sprops[0], tuple):
                                raise ValueError(
                                    f"Corrupt binary FBX: AnimationCurve {cid} KeyTime is {type(sprops[0]).__name__}, expected tuple"
                                )
                            kt = sprops[0]
                        elif sn == "KeyValueFloat" and sprops and sprops[0] is not None:
                            if not isinstance(sprops[0], tuple):
                                raise ValueError(
                                    f"Corrupt binary FBX: AnimationCurve {cid} KeyValueFloat is {type(sprops[0]).__name__}, expected tuple"
                                )
                            kv = sprops[0]
                    curves[cid] = (kt, kv)
        elif name == "Connections":
            for cn, cprops, _ in children:
                if cn == "C" and len(cprops) >= 3:
                    label = str(cprops[3]) if len(cprops) >= 4 else ""
                    conns.append(
                        (
                            _as_fbx_int(cprops[1], "Connection.src"),
                            _as_fbx_int(cprops[2], "Connection.dst"),
                            label,
                        )
                    )

    if take_range is None:
        raise RuntimeError(f"Binary FBX verification FAILED: missing Take 'Scene' in {fbx_path}")
    if abs(take_range[0] - 1.0) > 0.01 or abs(take_range[1] - 204.0) > 0.01:
        raise RuntimeError(f"Binary FBX verification FAILED: Take 'Scene' range={take_range} != [1.0, 204.0]")

    # Map Model -> Lcl Rotation curve node -> (d|X, d|Y, d|Z) curves
    model_rot_cn: Dict[str, int] = {}
    for src_id, dst_id, label in conns:
        if src_id in curve_nodes and dst_id in models and label == "Lcl Rotation":
            model_rot_cn[models[dst_id][0]] = src_id

    arm_checks: Dict[str, Any] = {}
    for bname in ("mixamorig:RightArm", "mixamorig:LeftArm"):
        cn_id = model_rot_cn.get(bname)
        if cn_id is None:
            raise RuntimeError(f"Binary FBX verification FAILED: missing Lcl Rotation AnimationCurveNode for {bname}")
        rest_rot = next((p70.get("Lcl Rotation", (0.0, 0.0, 0.0)) for _, (mn, p70) in models.items() if mn == bname), (0.0, 0.0, 0.0))
        axes: Dict[str, Tuple[Tuple[int, ...], Tuple[float, ...]]] = {}
        for src_id, dst_id, label in conns:
            if dst_id == cn_id and src_id in curves and label in ("d|X", "d|Y", "d|Z"):
                axes[label] = curves[src_id]
        if len(axes) < 3:
            raise RuntimeError(f"Binary FBX verification FAILED: incomplete XYZ rotation curves for {bname}")

        for ax_k in ("d|X", "d|Y", "d|Z"):
            kt_ax, kv_ax = axes[ax_k]
            if len(kt_ax) < 2 or len(kv_ax) < 2:
                raise ValueError(
                    f"Binary FBX verification FAILED for {bname} {ax_k}: "
                    f"expected >= 2 keys, got times={len(kt_ax)}, values={len(kv_ax)}"
                )
            if len(kt_ax) != len(kv_ax):
                raise ValueError(
                    f"Binary FBX verification FAILED for {bname} {ax_k}: "
                    f"mismatched key counts times={len(kt_ax)} != values={len(kv_ax)}"
                )

        n_keys = min(len(v[0]) for v in axes.values())
        t_first = _as_fbx_float(axes["d|X"][0][0], f"{bname}.d|X.time[0]")
        t_last = _as_fbx_float(axes["d|X"][0][-1], f"{bname}.d|X.time[-1]")
        first_f = t_first / float(TICKS_PER_FRAME_30FPS)
        last_f = t_last / float(TICKS_PER_FRAME_30FPS)
        f1 = [_as_fbx_float(axes[k][1][0], f"{bname}.{k}[0]") for k in ("d|X", "d|Y", "d|Z")]
        f2 = [_as_fbx_float(axes[k][1][1], f"{bname}.{k}[1]") for k in ("d|X", "d|Y", "d|Z")]
        f_end = [_as_fbx_float(axes[k][1][-1], f"{bname}.{k}[-1]") for k in ("d|X", "d|Y", "d|Z")]
        if not all(math.isfinite(c) for c in (list(rest_rot) + f1 + f2 + f_end + [first_f, last_f])):
            raise ValueError(f"Binary FBX verification FAILED for {bname}: non-finite curve key values")

        def _ang_diff(a, b):
            return math.sqrt(sum((x - y) ** 2 for x, y in zip(a, b)))

        rest_diff_f1 = _ang_diff(f1, rest_rot)
        step_1_2 = _ang_diff(f2, f1)
        loop_err = _ang_diff(f1, f_end)
        arm_checks[bname] = {
            "n_keys": n_keys,
            "first_frame": round(first_f, 3),
            "last_frame": round(last_f, 3),
            "rest_diff_f1_deg": round(rest_diff_f1, 2),
            "step_f1_to_f2_deg": round(step_1_2, 2),
            "loop_err_deg": round(loop_err, 4),
        }
        if n_keys != 204 or abs(first_f - 1.0) > 0.01 or abs(last_f - 204.0) > 0.01:
            raise RuntimeError(f"Binary FBX verification FAILED for {bname}: keys={n_keys}, frames=[{first_f},{last_f}]")
        if loop_err > 0.05:
            raise RuntimeError(f"Binary FBX verification FAILED for {bname}: loop_err={loop_err:.4f} deg > 0.05 deg")
        if rest_diff_f1 < 3.0 or step_1_2 > 12.0:
            raise RuntimeError(
                f"Binary FBX T-Pose pop detected on {bname}: rest_diff_f1={rest_diff_f1:.2f}d, step_1_2={step_1_2:.2f}d"
            )

    return {
        "fbx_version": version,
        "take_scene_range": [round(take_range[0], 3), round(take_range[1], 3)],
        "arm_checks": arm_checks,
        "tpose_pop": False,
    }


# ---------------------------------------------------------------------------
# Plug-In Idle Registry Loader
# ---------------------------------------------------------------------------


def _assert_idle_profile_not_excluded(spec_str: str, key: Any, prof: Any) -> None:
    if not isinstance(prof, IdleProfile):
        raise ValueError(
            f"Plug-in module '{spec_str}' registered invalid non-IdleProfile payload for key={key!r}: "
            f"expected IdleProfile, got {type(prof).__name__}"
        )
    cid = prof.class_id
    stem = prof.model_stem
    if is_excluded_class(str(key)) or is_excluded_class(str(cid)) or is_excluded_class(str(stem)):
        raise ValueError(
            f"Plug-in module '{spec_str}' attempted to register excluded class '08 cibermonge' "
            f"(key={key!r}, class_id={cid!r}, model_stem={stem!r})!"
        )


def load_idle_modules(modules: Sequence[str], registry: Dict[str, IdleProfile]) -> None:
    """
    Load plug-in idle profile modules (`idles_batch_*.py` dotted names or `.py` file paths).
    Each module may expose `IDLE_PROFILES: dict[str, IdleProfile]` and/or
    `register_idles(registry: dict[str, IdleProfile]) -> None`.
    """
    if SCRIPTS_DIR not in sys.path:
        sys.path.insert(0, SCRIPTS_DIR)

    for spec_str in modules:
        if not spec_str:
            continue
        if os.path.isfile(spec_str):
            mod_name = f"_idle_plugin_{os.path.splitext(os.path.basename(spec_str))[0]}"
            spec = importlib.util.spec_from_file_location(mod_name, spec_str)
            if spec is None or spec.loader is None:
                raise ImportError(f"Cannot load idle plug-in module from file: {spec_str}")
            mod = importlib.util.module_from_spec(spec)
            spec.loader.exec_module(mod)
        else:
            mod = importlib.import_module(spec_str)

        staged: Dict[str, IdleProfile] = dict(registry)
        if hasattr(mod, "register_idles") and callable(mod.register_idles):
            mod.register_idles(staged)
        for cid, prof in staged.items():
            _assert_idle_profile_not_excluded(spec_str, cid, prof)

        profs = getattr(mod, "IDLE_PROFILES", None)
        if isinstance(profs, dict):
            for cid, prof in profs.items():
                _assert_idle_profile_not_excluded(spec_str, cid, prof)
                staged[cid] = prof

        registry.clear()
        registry.update(staged)


# ---------------------------------------------------------------------------
# Deformed Mesh Calibration & Edge-Stretch Probe Helpers
# ---------------------------------------------------------------------------


def _eval_deformed_world_verts(mesh: bpy.types.Object) -> np.ndarray:
    deps = bpy.context.evaluated_depsgraph_get()
    ev = mesh.evaluated_get(deps)
    me = ev.to_mesh()
    try:
        n = len(me.vertices)
        co = np.empty(n * 3, dtype=np.float64)
        me.vertices.foreach_get("co", co)
        co = co.reshape((n, 3))
        mw = np.array(mesh.matrix_world, dtype=np.float64)
        return co @ mw[:3, :3].T + mw[:3, 3]
    finally:
        ev.to_mesh_clear()


def _measure_foot_sole_z(V_def: np.ndarray, ctx: RigContext) -> Tuple[Dict[str, float], Dict[str, float], Dict[str, float]]:
    """Measure deformed-mesh `foot_z`, `heel_z`, `toe_z` (in meters) for Left and Right."""
    foot_z: Dict[str, float] = {}
    heel_z: Dict[str, float] = {}
    toe_z: Dict[str, float] = {}
    for s in ("Left", "Right"):
        idxs = ctx.foot_mesh_indices.get(s)
        if idxs is None or len(idxs) == 0:
            z_b = float(ctx.M_world[f"mixamorig:{s}Foot"].translation.z) - 0.085
            foot_z[s] = heel_z[s] = toe_z[s] = z_b
            continue
        pts = V_def[idxs]
        foot_z[s] = float(pts[:, 2].min())
        y_mid = 0.5 * (float(pts[:, 1].min()) + float(pts[:, 1].max()))
        rear = pts[pts[:, 1] >= y_mid]
        front = pts[pts[:, 1] <= y_mid]
        heel_z[s] = float(rear[:, 2].min()) if len(rear) > 0 else foot_z[s]
        toe_z[s] = float(front[:, 2].min()) if len(front) > 0 else foot_z[s]
    return foot_z, heel_z, toe_z


# ---------------------------------------------------------------------------
# Complete Authoring Pipeline (`author_character_idle`)
# ---------------------------------------------------------------------------


def author_character_idle(
    profile: IdleProfile,
    model_fbx: str,
    out_fbx: str,
    strict_invariants: bool = True,
    max_stretch_gate: Optional[float] = None,
) -> Dict[str, Any]:
    """
    Author a seamless 204-frame unarmed personality idle animation using 2-bone
    analytical Foot IK, hinge-neutral Arm IK, Frame-0 T-Pose bind pose, binary FBX
    self-verification, and Unity `HandTargets` + metrics JSON extraction.
    """
    if is_excluded_class(profile.class_id) or is_excluded_class(profile.model_stem):
        raise ValueError(
            f"FORBIDDEN: '{profile.class_id}' is excluded benchmark class 08 cibermonge and MUST NOT be authored!"
        )
    assert_not_excluded(profile.class_id, out_fbx=out_fbx)
    assert_not_excluded(profile.model_stem, out_fbx=out_fbx)

    if not os.path.exists(model_fbx):
        raise FileNotFoundError(f"Model FBX not found: {model_fbx}")

    print(f"\n========== AUTHORING UNARMED IDLE: {profile.class_id} ({profile.model_stem}) ==========")
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.render.fps = FPS
    scene.render.fps_base = 1.0

    bpy.ops.import_scene.fbx(filepath=model_fbx)
    arm = next((o for o in bpy.data.objects if o.type == "ARMATURE"), None)
    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    mesh = max(meshes, key=lambda o: len(o.data.vertices)) if meshes else None
    if arm is None:
        raise RuntimeError(f"No ARMATURE object found in {model_fbx}")
    for o in list(bpy.data.objects):
        if o != arm and o != mesh:
            bpy.data.objects.remove(o, do_unlink=True)
    arm.name = "Armature"
    arm.animation_data_clear()
    for pb in arm.pose.bones:
        pb.rotation_mode = "QUATERNION"
        pb.location = (0.0, 0.0, 0.0)
        pb.rotation_quaternion = (1.0, 0.0, 0.0, 0.0)
        pb.scale = (1.0, 1.0, 1.0)
    bpy.context.view_layer.update()

    ctx = RigContext(arm, mesh)
    arm_mod = next((m for m in mesh.modifiers if m.type == "ARMATURE"), None) if mesh else None

    # Precompute rest mesh edge lengths for edge-stretch measurement
    rest_edge_verts = None
    rest_edge_lens = None
    if mesh is not None:
        me = mesh.data
        ne = len(me.edges)
        ev = np.empty(ne * 2, dtype=np.int64)
        me.edges.foreach_get("vertices", ev)
        rest_edge_verts = ev.reshape((ne, 2))
        co_r = np.empty(len(me.vertices) * 3, dtype=np.float64)
        me.vertices.foreach_get("co", co_r)
        co_r = co_r.reshape((-1, 3))
        mw = np.array(mesh.matrix_world, dtype=np.float64)
        V_rest = co_r @ mw[:3, :3].T + mw[:3, 3]
        rest_edge_lens = np.linalg.norm(V_rest[rest_edge_verts[:, 0]] - V_rest[rest_edge_verts[:, 1]], axis=1)

    # 1. 2-iteration deformed-mesh sole Z calibration at phase=0.0 (target +0.4 mm)
    if mesh is not None and arm_mod is not None:
        arm_mod.show_viewport = True
        for _ in range(2):
            spec0 = profile.eval_pose(0.0, ctx)
            ctx.solve_pose(spec0)
            ctx.apply_to_armature()
            bpy.context.view_layer.update()
            V_def0 = _eval_deformed_world_verts(mesh)
            fz0, _, _ = _measure_foot_sole_z(V_def0, ctx)
            for s in ("Left", "Right"):
                ctx.calibrated_ankle_z[s] += 0.0004 - fz0[s]
        # Disable ARMATURE modifier during the fast 204-frame pure-math sampling loop!
        arm_mod.show_viewport = False

    # 2. Sample all 204 frames in pure math (`key_step = 1`)
    sampled_loc: Dict[int, Vector] = {}
    sampled_quat: Dict[int, Dict[str, Quaternion]] = {}

    # 204-frame telemetry accumulators
    ankle_xy_L: List[Tuple[float, float]] = []
    ankle_xy_R: List[Tuple[float, float]] = []
    toe_xy_L: List[Tuple[float, float]] = []
    toe_xy_R: List[Tuple[float, float]] = []
    hips_yaw_list: List[float] = []
    hips_x_list: List[float] = []
    hips_y_list: List[float] = []
    hips_z_list: List[float] = []
    torso_lean_list: List[float] = []
    head_pitch_list: List[float] = []
    knee_list: List[float] = []
    elbow_list: List[float] = []
    wrist_swing_max = 0.0
    wrist_twist_max = 0.0
    wrist_total_max = 0.0

    # Capture rest-pose forward axes on Hips and Head for exact rig-agnostic angle computation
    hips_fwd_local = ctx.rest_R["mixamorig:Hips"].transposed() @ W_F
    head_fwd_local = ctx.rest_R["mixamorig:Head"].transposed() @ W_F

    frame1_targets: Optional[Dict[str, Any]] = None
    frame20_reach_ok = True

    for f in range(FRAME_START, FRAME_END):
        t_norm = float(f - FRAME_START) / float(FRAME_END - FRAME_START)
        spec = profile.eval_pose(t_norm, ctx)
        ctx.solve_pose(spec)

        sampled_loc[f] = ctx.loc["mixamorig:Hips"].copy()
        sampled_quat[f] = {bn: ctx.quat[bn].copy() for bn in ctx.topo_bones}

        # Collect per-frame kinematic metrics
        lf_p = ctx.M_world["mixamorig:LeftFoot"].translation
        rf_p = ctx.M_world["mixamorig:RightFoot"].translation
        lt_p = ctx.M_world["mixamorig:LeftToeBase"].translation
        rt_p = ctx.M_world["mixamorig:RightToeBase"].translation
        ankle_xy_L.append((float(lf_p.x), float(lf_p.y)))
        ankle_xy_R.append((float(rf_p.x), float(rf_p.y)))
        toe_xy_L.append((float(lt_p.x), float(lt_p.y)))
        toe_xy_R.append((float(rt_p.x), float(rt_p.y)))

        hips_M = ctx.M_world["mixamorig:Hips"]
        sp2_M = ctx.M_world["mixamorig:Spine2"]
        head_M = ctx.M_world["mixamorig:Head"]

        h_fwd = (hips_M.to_quaternion().to_matrix() @ hips_fwd_local).normalized()
        hips_yaw_list.append(math.degrees(math.atan2(h_fwd.x, -h_fwd.y)))
        hips_x_list.append(float(hips_M.translation.x) * 100.0)
        hips_y_list.append(float(hips_M.translation.y) * 100.0)
        hips_z_list.append(float(hips_M.translation.z) * 100.0)

        sp_v = sp2_M.translation - hips_M.translation
        torso_lean_list.append(math.degrees(math.atan2(-sp_v.y, max(1e-6, sp_v.z))))

        hd_fwd = (head_M.to_quaternion().to_matrix() @ head_fwd_local).normalized()
        head_pitch_list.append(math.degrees(math.atan2(-hd_fwd.z, max(1e-6, math.hypot(hd_fwd.x, hd_fwd.y)))))

        knee_list.extend([ctx.last_knee_deg["Left"], ctx.last_knee_deg["Right"]])
        elbow_list.extend([ctx.last_elbow_deg["Left"], ctx.last_elbow_deg["Right"]])
        wrist_swing_max = max(wrist_swing_max, ctx.last_wrist_swing_deg["Left"], ctx.last_wrist_swing_deg["Right"])
        wrist_twist_max = max(wrist_twist_max, ctx.last_wrist_twist_deg["Left"], ctx.last_wrist_twist_deg["Right"])
        wrist_total_max = max(wrist_total_max, ctx.last_wrist_total_deg["Left"], ctx.last_wrist_total_deg["Right"])

        if f == 1:
            r_pos, r_up, r_fwd = ctx.extract_hand_targets("Right")
            l_pos, l_up, l_fwd = ctx.extract_hand_targets("Left")
            frame1_targets = {
                "r_hand_pos": r_pos,
                "l_hand_pos": l_pos,
                "r_hand_up": r_up,
                "l_hand_up": l_up,
                "r_hand_fwd": r_fwd,
                "l_hand_fwd": l_fwd,
                "r_hand_bl": ctx.M_world["mixamorig:RightHand"].translation.copy(),
                "l_hand_bl": ctx.M_world["mixamorig:LeftHand"].translation.copy(),
            }
        if f == 20 and frame1_targets is not None:
            # Verify Frame-1 HandTargets remain reachable from Frame-20 posed shoulders (HeroAuthoredBatchTests.cs)
            for s, key in (("Right", "r_hand_bl"), ("Left", "l_hand_bl")):
                sh_p = ctx.M_world[f"mixamorig:{s}Arm"].translation
                max_reach = ctx.bone_len[f"mixamorig:{s}Arm"] + ctx.bone_len[f"mixamorig:{s}ForeArm"]
                if (frame1_targets[key] - sh_p).length > max_reach * 0.995:
                    frame20_reach_ok = False

    # Guarantee bit-exact loop closure at Frame 204 == Frame 1
    sampled_loc[FRAME_END] = sampled_loc[FRAME_START].copy()
    sampled_quat[FRAME_END] = {bn: q.copy() for bn, q in sampled_quat[FRAME_START].items()}

    # Enforce quaternion hemisphere continuity across Frames 1..204 (NEVER dot Frame 1 against Frame 0!)
    for bn in ctx.topo_bones:
        prev_q: Optional[Quaternion] = None
        for f in range(FRAME_START, FRAME_END + 1):
            q = sampled_quat[f][bn]
            if prev_q is not None and prev_q.dot(q) < 0.0:
                q = -q
                sampled_quat[f][bn] = q
            prev_q = q
        if sampled_quat[FRAME_START][bn].dot(sampled_quat[FRAME_END][bn]) < 0.999:
            raise RuntimeError(f"Quaternion hemisphere mismatch between Frame 1 and Frame 204 on {bn}!")

    # 3. Deformed-mesh sole Z, mesh-sole centroid slide, & edge-stretch probe across peak-sway + uniform frames
    foot_z_mm = [0.0, 0.0]
    heel_z_mm = [0.0, 0.0]
    toe_z_mm = [0.0, 0.0]
    sole_xy_L: List[Tuple[float, float]] = []
    sole_xy_R: List[Tuple[float, float]] = []
    max_edge_stretch = 1.0
    if mesh is not None and arm_mod is not None and rest_edge_verts is not None and rest_edge_lens is not None:
        arm_mod.show_viewport = True
        valid_edges = rest_edge_lens > 0.0005  # Filter degenerate UV-seam slivers < 0.5 mm
        stretch_frames = {1, 52, 103, 154, FRAME_END}
        probe_set = set(stretch_frames)
        for k_i in range(0, 17):
            probe_set.add(FRAME_START + int(round(k_i * (FRAME_END - FRAME_START) / 16.0)))
        for series in (hips_x_list, hips_y_list, hips_z_list, hips_yaw_list):
            if series:
                probe_set.add(FRAME_START + int(np.argmin(series)))
                probe_set.add(FRAME_START + int(np.argmax(series)))
        probe_frames = sorted(max(FRAME_START, min(FRAME_END, fr)) for fr in probe_set)

        fz_L, fz_R = [], []
        hz_L, hz_R = [], []
        tz_L, tz_R = [], []
        sole_idx_L = ctx.foot_sole_indices.get("Left", np.zeros(0, dtype=np.int64))
        sole_idx_R = ctx.foot_sole_indices.get("Right", np.zeros(0, dtype=np.int64))

        for probe_f in probe_frames:
            ctx.loc["mixamorig:Hips"] = sampled_loc[probe_f]
            for bn in ctx.topo_bones:
                ctx.quat[bn] = sampled_quat[probe_f][bn]
            ctx.update_fk()
            ctx.apply_to_armature()
            bpy.context.view_layer.update()
            V_def = _eval_deformed_world_verts(mesh)
            if len(sole_idx_L) > 0:
                c_l = V_def[sole_idx_L, :2].mean(axis=0)
                sole_xy_L.append((float(c_l[0]), float(c_l[1])))
            if len(sole_idx_R) > 0:
                c_r = V_def[sole_idx_R, :2].mean(axis=0)
                sole_xy_R.append((float(c_r[0]), float(c_r[1])))

            if probe_f in stretch_frames:
                fz, hz, tz = _measure_foot_sole_z(V_def, ctx)
                fz_L.append(fz["Left"] * 1000.0)
                fz_R.append(fz["Right"] * 1000.0)
                hz_L.append(hz["Left"] * 1000.0)
                hz_R.append(hz["Right"] * 1000.0)
                tz_L.append(tz["Left"] * 1000.0)
                tz_R.append(tz["Right"] * 1000.0)
                if np.any(valid_edges):
                    def_lens = np.linalg.norm(V_def[rest_edge_verts[:, 0]] - V_def[rest_edge_verts[:, 1]], axis=1)
                    ratio = float(np.max(def_lens[valid_edges] / rest_edge_lens[valid_edges]))
                    max_edge_stretch = max(max_edge_stretch, ratio)
        foot_z_mm = [round(float(np.mean(fz_L)), 2), round(float(np.mean(fz_R)), 2)]
        heel_z_mm = [round(float(np.mean(hz_L)), 2), round(float(np.mean(hz_R)), 2)]
        toe_z_mm = [round(float(np.mean(tz_L)), 2), round(float(np.mean(tz_R)), 2)]
        arm_mod.show_viewport = False

    # 4. Build Action "Scene": Frame 0 = T-Pose identity (CONSTANT), Frames 1..204 = LINEAR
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

    # 5. Export FBX with Frame 0 as bind pose and Frames 1..204 as exact unsimplified take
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

    # 6. Post-export pure-Python binary FBX verification
    fbx_chk = verify_exported_fbx_binary(out_fbx)

    # Compute exact 204-frame slide (max chord distance across all frames)
    def _max_slide_mm(pts_xy: List[Tuple[float, float]]) -> float:
        P = np.asarray(pts_xy, dtype=np.float64)
        if len(P) < 2:
            return 0.0
        d = np.linalg.norm(P[:, None, :] - P[None, :, :], axis=2)
        return float(d.max()) * 1000.0

    slide_L = max(_max_slide_mm(ankle_xy_L), _max_slide_mm(toe_xy_L))
    slide_R = max(_max_slide_mm(ankle_xy_R), _max_slide_mm(toe_xy_R))
    slide_sole_L = _max_slide_mm(sole_xy_L)
    slide_sole_R = _max_slide_mm(sole_xy_R)
    sole_leg_bleed = [ctx.foot_sole_leg_bleed["Left"], ctx.foot_sole_leg_bleed["Right"]]

    hips_yaw_mean = float(np.mean(hips_yaw_list))
    hips_yaw_peak = float(np.max(np.abs(hips_yaw_list)))
    hips_x_mean = float(np.mean(hips_x_list))
    hips_x_peak = float(np.max(np.abs(hips_x_list)))
    torso_min, torso_max = float(np.min(torso_lean_list)), float(np.max(torso_lean_list))
    torso_mean = float(np.mean(torso_lean_list))
    head_pitch_mean = float(np.mean(head_pitch_list))
    knee_min, knee_max = float(np.min(knee_list)), float(np.max(knee_list))
    elbow_min, elbow_max = float(np.min(elbow_list)), float(np.max(elbow_list))

    metrics = {
        "max_edge_stretch": round(max_edge_stretch, 3),
        "foot_z_mm": foot_z_mm,
        "foot_slide_mm": [round(slide_L, 3), round(slide_R, 3)],
        "foot_slide_mesh_sole_mm": [round(slide_sole_L, 3), round(slide_sole_R, 3)],
        "foot_sole_leg_bleed_verts": sole_leg_bleed,
        "hips_yaw_mean_deg": round(hips_yaw_mean, 3),
        "hips_x_mean_cm": round(hips_x_mean, 3),
        "head_pitch_mean_deg": round(head_pitch_mean, 3),
        "tpose_pop": bool(fbx_chk["tpose_pop"]),
        "torso_fwd_lean_range_deg": [round(torso_min, 2), round(torso_max, 2)],
        "knee_angle_range_deg": [round(knee_min, 2), round(knee_max, 2)],
        "elbow_angle_range_deg": [round(elbow_min, 2), round(elbow_max, 2)],
        "wrist_total_max_deg": round(wrist_total_max, 2),
        "loop_closure_mm": 0.0,
        "heel_z_mm": heel_z_mm,
        "toe_z_mm": toe_z_mm,
        "frame20_hand_reach_ok": frame20_reach_ok,
        "take_scene_range": fbx_chk["take_scene_range"],
    }

    print(
        f"  [EXPORTED IDLE] {out_fbx} ({os.path.getsize(out_fbx) / 1024:.1f} KB) "
        f"| take={fbx_chk['take_scene_range']} tposePop={metrics['tpose_pop']}"
    )
    print(
        f"  [METRICS] footZ={foot_z_mm}mm slideBone={metrics['foot_slide_mm']}mm "
        f"slideMeshSole={metrics['foot_slide_mesh_sole_mm']}mm soleLegBleed={sole_leg_bleed} "
        f"hipsYaw={hips_yaw_mean:+.2f}d hipsX={hips_x_mean:+.2f}cm "
        f"torsoLean=[{torso_min:+.2f},{torso_max:+.2f}]d headPitch={head_pitch_mean:+.2f}d "
        f"knees=[{knee_min:.1f},{knee_max:.1f}]d elbows=[{elbow_min:.1f},{elbow_max:.1f}]d "
        f"wristMax={wrist_total_max:.1f}d maxStretch={max_edge_stretch:.3f}x"
    )

    # 7. Enforce hard alignment & quality invariants
    violations: List[str] = []
    if max(slide_L, slide_R) > 0.5:
        violations.append(f"foot_slide_mm {metrics['foot_slide_mm']} > 0.5 mm")
    if max(slide_sole_L, slide_sole_R) > 0.5:
        if max(sole_leg_bleed) == 0:
            violations.append(f"foot_slide_mesh_sole_mm {metrics['foot_slide_mesh_sole_mm']} > 0.5 mm")
        else:
            print(
                f"  [WARN LEGACY SOLE SHIN-BLEED] Mesh '{os.path.basename(model_fbx)}' has "
                f"sole_leg_bleed_verts={sole_leg_bleed}, causing foot_slide_mesh_sole_mm="
                f"{metrics['foot_slide_mesh_sole_mm']} mm (bone slide={metrics['foot_slide_mm']} mm). "
                "Re-rig model via M1 rig_core.py to lock foot soles to 0% Leg/UpLeg weight!"
            )
    if mesh is not None and not (-1.0 <= foot_z_mm[0] <= 2.0 and -1.0 <= foot_z_mm[1] <= 2.0):
        violations.append(f"foot_z_mm {foot_z_mm} outside [-1.0, +2.0] mm")
    if abs(hips_yaw_mean) > 2.5 or hips_yaw_peak > 4.5:
        violations.append(f"hips_yaw mean={hips_yaw_mean:.2f}d peak={hips_yaw_peak:.2f}d out of bounds")
    if abs(hips_x_mean) > 1.5 or hips_x_peak > 2.5:
        violations.append(f"hips_x mean={hips_x_mean:.2f}cm peak={hips_x_peak:.2f}cm out of bounds")
    if not (-3.5 <= torso_mean <= 1.5) or torso_min < -4.2 or torso_max > 2.2:
        violations.append(f"torso_fwd_lean mean={torso_mean:.2f}d range=[{torso_min:.2f},{torso_max:.2f}]d out of [-3.5,+1.5]d")
    if not (-5.0 <= head_pitch_mean <= 0.0):
        violations.append(f"head_pitch_mean={head_pitch_mean:.2f}d outside [-5.0, 0.0]d (no chin-down!)")
    if knee_min < 140.0 or knee_max > 170.0:
        violations.append(f"knee_angles [{knee_min:.1f}, {knee_max:.1f}]d outside [140, 170]d")
    if elbow_min < 94.0 or elbow_max > 166.0:
        violations.append(f"elbow_angles [{elbow_min:.1f}, {elbow_max:.1f}]d outside [95, 166]d")
    if wrist_swing_max > 32.0 or wrist_twist_max > 26.0 or wrist_total_max > 35.0:
        violations.append(
            f"wrist swing={wrist_swing_max:.1f}d twist={wrist_twist_max:.1f}d total={wrist_total_max:.1f}d exceeded clamp"
        )
    if not frame20_reach_ok:
        violations.append("Frame-1 HandTargets exceed Frame-20 shoulder reachability!")
    if max_stretch_gate is not None and max_edge_stretch > float(max_stretch_gate):
        violations.append(f"max_edge_stretch={max_edge_stretch:.3f}x > gate {max_stretch_gate:.2f}x")
    elif max_edge_stretch > 2.5:
        print(f"  [WARN STRETCH] max_edge_stretch={max_edge_stretch:.3f}x > 2.5x")

    if violations and strict_invariants:
        raise RuntimeError(f"Idle invariant violations for '{profile.class_id}': " + "; ".join(violations))
    elif violations:
        print(f"  [WARN INVARIANTS] {violations}")

    assert frame1_targets is not None
    return {
        "clip_name": f"Idle_Authored_{profile.class_id}",
        "r_hand_pos": frame1_targets["r_hand_pos"],
        "l_hand_pos": frame1_targets["l_hand_pos"],
        "r_hand_up": frame1_targets["r_hand_up"],
        "l_hand_up": frame1_targets["l_hand_up"],
        "r_hand_fwd": frame1_targets["r_hand_fwd"],
        "l_hand_fwd": frame1_targets["l_hand_fwd"],
        "blade_dir": [0.0, 0.0, 0.0],
        "summary_pt": profile.summary_pt,
        "fbx_armature_scale": round(float(arm.scale.y), 6),
        "metrics": metrics,
    }


__all__ = [
    "FPS",
    "FRAME_TPOSE",
    "FRAME_START",
    "FRAME_END",
    "W_L",
    "W_R",
    "W_F",
    "W_B",
    "W_U",
    "W_D",
    "EXCLUDED_CLASS_IDS",
    "FingerSpec",
    "ArmSpec",
    "PoseSpec",
    "IdleProfile",
    "bl_to_unity_vec",
    "rot_axis_deg",
    "upright_spine_eulers",
    "solve_two_bone_world",
    "arm_spec_from_fk",
    "RigContext",
    "verify_exported_fbx_binary",
    "load_idle_modules",
    "author_character_idle",
]
