#!/usr/bin/env python3
"""Independent AAA QA verifier & Cycles renderer for ALL 48 rigs x ALL 84 weapons/shields.

Replicates the EXACT C# math parsed directly from:
  - Game/Assets/Scripts/Core/Items/WeaponMountMetricsCatalog.cs
  - Game/Assets/Scripts/Presentation/WeaponGripCalibration.cs
  - Game/Assets/Scripts/Presentation/WeaponHandOrientationRules.cs
  - Game/Assets/Scripts/Presentation/CharacterWeaponAttachmentController.cs

Usage:
  1. Numeric 84 x 48 real-mesh collision & gap sweep (Blender headless):
       blender --background --python Game/BlenderSource/Scripts/render_weapon_positioning_aaa_qa.py -- --sweep

  2. Render Blender Cycles panels for the 3 contact sheets:
       blender --background --python Game/BlenderSource/Scripts/render_weapon_positioning_aaa_qa.py -- --render hip
       blender --background --python Game/BlenderSource/Scripts/render_weapon_positioning_aaa_qa.py -- --render back
       blender --background --python Game/BlenderSource/Scripts/render_weapon_positioning_aaa_qa.py -- --render inhand
       blender --background --python Game/BlenderSource/Scripts/render_weapon_positioning_aaa_qa.py -- --render all

  3. Compose crisp contact sheets with system Python + Pillow:
       python3 Game/BlenderSource/Scripts/render_weapon_positioning_aaa_qa.py --compose all

Outputs:
  - <ARTIFACTS>/qa_weapons_hip_holster_aaa.png
  - <ARTIFACTS>/qa_weapons_back_holster_aaa.png
  - <ARTIFACTS>/qa_weapons_inhand_all_categories_aaa.png
  - <ARTIFACTS>/scratch/weapon_audit/qa_sweep_84x48.json
"""

from __future__ import annotations

import json
import math
import os
import re
import sys
from pathlib import Path
from typing import Dict, List, Optional, Tuple

REPO_ROOT = Path("/home/antigravity/maykecorrea/PlanetExplorer")
CATALOG_CS = REPO_ROOT / "Game/Assets/Scripts/Core/Items/WeaponMountMetricsCatalog.cs"
CHARS_DIR = REPO_ROOT / "Game/Assets/Resources/Models/Characters"
WEAPONS_DIR = REPO_ROOT / "Game/Assets/Resources/Models/Weapons"
WEAPON_TEX_DIR = REPO_ROOT / "Game/Assets/Resources/Textures/Weapons"
ARTIFACTS_DIR = Path(
    "/home/antigravity/.gemini/jetski/brain/v1/default/jetski_remote_agents_3p_devbox/"
    "983b108c-e908-451b-a069-fa2ba65ec636"
)
SCRATCH_DIR = ARTIFACTS_DIR / "scratch/weapon_audit"
PANELS_DIR = SCRATCH_DIR / "qa_panels"
SWEEP_JSON = SCRATCH_DIR / "qa_sweep_84x48.json"
RIGS_JSON = SCRATCH_DIR / "rigs_48_metrics.json"
WEAPONS_JSON = SCRATCH_DIR / "weapons_84_metrics.json"

DEG2RAD = math.pi / 180.0

# ---------------------------------------------------------------------------
# Pure-Python replicas of MountVec3 / MountQuat (identical to C#!)
# ---------------------------------------------------------------------------


class V3:
    __slots__ = ("x", "y", "z")

    def __init__(self, x: float = 0.0, y: float = 0.0, z: float = 0.0):
        self.x = float(x)
        self.y = float(y)
        self.z = float(z)

    def __add__(self, o: "V3") -> "V3":
        return V3(self.x + o.x, self.y + o.y, self.z + o.z)

    def __sub__(self, o: "V3") -> "V3":
        return V3(self.x - o.x, self.y - o.y, self.z - o.z)

    def __mul__(self, s: float) -> "V3":
        return V3(self.x * s, self.y * s, self.z * s)

    def scale_vec(self, o: "V3") -> "V3":
        return V3(self.x * o.x, self.y * o.y, self.z * o.z)

    def dot(self, o: "V3") -> float:
        return self.x * o.x + self.y * o.y + self.z * o.z

    def cross(self, o: "V3") -> "V3":
        return V3(
            self.y * o.z - self.z * o.y,
            self.z * o.x - self.x * o.z,
            self.x * o.y - self.y * o.x,
        )

    def mag(self) -> float:
        return math.sqrt(self.x * self.x + self.y * self.y + self.z * self.z)

    def normalized(self) -> "V3":
        m = self.mag()
        return V3(self.x / m, self.y / m, self.z / m) if m > 1e-6 else V3(0.0, 0.0, 0.0)

    def to_tuple(self) -> Tuple[float, float, float]:
        return (self.x, self.y, self.z)

    def __repr__(self) -> str:
        return f"({self.x:.4f}, {self.y:.4f}, {self.z:.4f})"


class Q:
    __slots__ = ("x", "y", "z", "w")

    def __init__(self, x: float = 0.0, y: float = 0.0, z: float = 0.0, w: float = 1.0):
        self.x = float(x)
        self.y = float(y)
        self.z = float(z)
        self.w = float(w)

    def rotate(self, v: V3) -> V3:
        qv = V3(self.x, self.y, self.z)
        t = qv.cross(v) * 2.0
        return v + t * self.w + qv.cross(t)

    def __mul__(self, b: "Q") -> "Q":
        return Q(
            self.w * b.x + self.x * b.w + self.y * b.z - self.z * b.y,
            self.w * b.y - self.x * b.z + self.y * b.w + self.z * b.x,
            self.w * b.z + self.x * b.y - self.y * b.x + self.z * b.w,
            self.w * b.w - self.x * b.x - self.y * b.y - self.z * b.z,
        )

    @staticmethod
    def from_basis(cx: V3, cy: V3, cz: V3) -> "Q":
        m00, m01, m02 = cx.x, cy.x, cz.x
        m10, m11, m12 = cx.y, cy.y, cz.y
        m20, m21, m22 = cx.z, cy.z, cz.z
        trace = m00 + m11 + m22
        if trace > 0.0:
            s = math.sqrt(trace + 1.0) * 2.0
            w = 0.25 * s
            x = (m21 - m12) / s
            y = (m02 - m20) / s
            z = (m10 - m01) / s
        elif m00 > m11 and m00 > m22:
            s = math.sqrt(1.0 + m00 - m11 - m22) * 2.0
            w = (m21 - m12) / s
            x = 0.25 * s
            y = (m01 + m10) / s
            z = (m02 + m20) / s
        elif m11 > m22:
            s = math.sqrt(1.0 + m11 - m00 - m22) * 2.0
            w = (m02 - m20) / s
            x = (m01 + m10) / s
            y = 0.25 * s
            z = (m12 + m21) / s
        else:
            s = math.sqrt(1.0 + m22 - m00 - m11) * 2.0
            w = (m10 - m01) / s
            x = (m02 + m20) / s
            y = (m12 + m21) / s
            z = 0.25 * s
        inv = 1.0 / math.sqrt(x * x + y * y + z * z + w * w)
        return Q(x * inv, y * inv, z * inv, w * inv)

    @staticmethod
    def from_euler_unity(x_deg: float, y_deg: float, z_deg: float) -> "Q":
        # UnityEngine.Quaternion.Euler order: qy * qx * qz
        hx = x_deg * DEG2RAD * 0.5
        hy = y_deg * DEG2RAD * 0.5
        hz = z_deg * DEG2RAD * 0.5
        qx = Q(math.sin(hx), 0.0, 0.0, math.cos(hx))
        qy = Q(0.0, math.sin(hy), 0.0, math.cos(hy))
        qz = Q(0.0, 0.0, math.sin(hz), math.cos(hz))
        return qy * qx * qz


# ---------------------------------------------------------------------------
# Parse EXACT tables & constants directly from WeaponMountMetricsCatalog.cs
# ---------------------------------------------------------------------------


def _parse_float(tok: str) -> float:
    return float(tok.strip().rstrip("fF"))


def _parse_bool(tok: str) -> bool:
    return tok.strip().lower() == "true"


def load_cs_catalog() -> dict:
    txt = CATALOG_CS.read_text(encoding="utf-8")

    consts: Dict[str, float] = {}
    for m in re.finditer(r"public\s+const\s+float\s+(\w+)\s*=\s*([-0-9.]+)f?;", txt):
        consts[m.group(1)] = float(m.group(2))

    rigs: Dict[str, dict] = {}
    rig_pat = re.compile(
        r'\{\s*"([^"]+)",\s*new\s+RigHolsterMetrics\(([^)]+)\)\s*\}',
    )
    rig_fields = [
        "rigId", "isFemale", "totalHeightM", "hipsWorldY",
        "hipHalfX", "hipLeftHalfX", "hipRightHalfX", "hipCenterX",
        "hipBeltY", "hipFwdZ", "hipBackZ", "thighHalfX",
        "spine2WorldY", "spineCenterX", "backDepthZ", "backDepthZp50", "shoulderHalfX",
        "leftHipSignX", "fwdSignZ", "backSignZ", "rightSignX",
        "rightPalmY", "rightPalmInnerZ", "leftPalmY", "leftPalmInnerZ",
        "leftForearmCenterX", "leftForearmAttachY", "leftForearmOuterNegZ",
    ]
    for m in rig_pat.finditer(txt):
        key = m.group(1)
        args = [a.strip() for a in m.group(2).split(",")]
        assert len(args) == len(rig_fields), f"Rig {key}: {len(args)} != {len(rig_fields)}"
        d = {}
        for fn, av in zip(rig_fields, args):
            if fn == "rigId":
                d[fn] = av.strip('"')
            elif fn == "isFemale":
                d[fn] = _parse_bool(av)
            else:
                d[fn] = _parse_float(av)
        rigs[key] = d

    weapons: Dict[str, dict] = {}
    wpn_pat = re.compile(
        r'\{\s*"([^"]+)",\s*new\s+WeaponMountMetrics\(([^)]+)\)\s*\}',
    )
    wpn_fields = [
        "key", "archetype", "thinAxis", "halfThickness", "halfThicknessOverall",
        "minX", "maxX", "minY", "maxY", "minZ", "maxZ",
        "centerX", "centerY", "centerZ",
        "gripX", "gripY", "gripZ", "measuredGripX", "measuredGripY", "measuredGripZ",
        "curveSignX", "sagittaX", "tipOffsetFromGripX", "edgeSignX",
        "isShield", "isFirearm", "isBow", "isInvertedFirearmX",
        "isGlove", "isFloatingRelic", "isDagger", "isPistol",
        "shieldScaleMale", "shieldScaleFemale", "shieldBackWallDepthMeters",
        "shieldForearmYOffsetMeters", "shieldFrontFaceSignZ",
    ]
    for m in wpn_pat.finditer(txt):
        key = m.group(1)
        args = [a.strip() for a in m.group(2).split(",")]
        assert len(args) == len(wpn_fields), f"Weapon {key}: {len(args)} != {len(wpn_fields)}"
        d = {}
        for fn, av in zip(wpn_fields, args):
            if fn == "key":
                d[fn] = av.strip('"')
            elif fn == "archetype":
                d[fn] = av.split(".")[-1]
            elif fn == "thinAxis":
                d[fn] = av.strip("'")
            elif fn in ("curveSignX", "edgeSignX", "shieldFrontFaceSignZ"):
                d[fn] = int(av)
            elif fn.startswith("is"):
                d[fn] = _parse_bool(av)
            else:
                d[fn] = _parse_float(av)
        d["totalLength"] = d["maxY"] - d["minY"]
        d["isBackArchetype"] = d["archetype"] in {
            "BackGreatswordHiltUp", "BackPolearmOrHeavy", "BackRifle", "BackBow", "BackShield"
        }
        d["canHolster"] = d["archetype"] != "NoHolsterFloatingOrGlove"
        weapons[key] = d

    assert len(rigs) == 48, f"Expected 48 rigs, got {len(rigs)}"
    assert len(weapons) == 84, f"Expected 84 weapons, got {len(weapons)}"
    return {"consts": consts, "rigs": rigs, "weapons": weapons}


# ---------------------------------------------------------------------------
# Exact C# transform formulas (from WeaponMountMetricsCatalog & Controller)
# ---------------------------------------------------------------------------


def resolve_drawn_scale(w: dict, is_female: bool, c: dict) -> float:
    if w["isShield"]:
        return w["shieldScaleFemale"] if is_female else w["shieldScaleMale"]
    if w["isBow"]:
        return c["BowScaleFemale"] if is_female else c["BowScaleMale"]
    if w["isPistol"]:
        return c["PistolScaleFemale"] if is_female else c["PistolScaleMale"]
    if w["isDagger"]:
        return c["DaggerScaleFemale"] if is_female else c["DaggerScaleMale"]
    return c["StandardWeaponScaleFemale"] if is_female else c["StandardWeaponScaleMale"]


def resolve_hip_sweep_deg(arch: str, c: dict) -> float:
    return {
        "HipCurvedBlade": c["HipCurvedBladeSweepBelowHorizDeg"],
        "HipDagger": c["HipDaggerSweepBelowHorizDeg"],
        "HipAxeOrMace": c["HipAxeOrMaceSweepBelowHorizDeg"],
        "HipFanOrWand": c["HipFanOrWandSweepBelowHorizDeg"],
        "HipPistol": c["HipPistolSweepBelowHorizDeg"],
    }.get(arch, c["HipSwordSweepBelowHorizDeg"])


def resolve_effective_hip_surface_x(rig: dict, side_sign: float) -> float:
    hip_side = rig["hipLeftHalfX"] if side_sign < 0.0 else rig["hipRightHalfX"]
    return max(hip_side, min(rig["thighHalfX"], hip_side + 0.055))


def compute_hip_holster(rig: dict, w: dict, is_left: bool, c: dict, hip_armor: float = 0.0, mirror_drawn_scale_x: bool = True) -> dict:
    left_hip_sign = 1.0 if rig["leftHipSignX"] >= 0.0 else -1.0
    fwd_sign = 1.0 if rig["fwdSignZ"] >= 0.0 else -1.0
    side_sign = -left_hip_sign if is_left else left_hip_sign

    arch = w["archetype"]
    is_pistol = arch == "HipPistol"
    thin_is_x = w["thinAxis"] == "X"

    drawn_scale = resolve_drawn_scale(w, rig["isFemale"], c)
    holster_scale = drawn_scale * c["BackHolsterScaleFactor"]
    half_thick = w["halfThickness"] * holster_scale

    sweep_deg = resolve_hip_sweep_deg(arch, c)
    theta = sweep_deg * DEG2RAD
    s = math.sin(theta)
    co = math.cos(theta)

    dir_y = V3(0.0, -s, -co * fwd_sign).normalized()
    if thin_is_x:
        dir_x = V3(side_sign, 0.0, 0.0)
        dir_z = dir_x.cross(dir_y).normalized()
        rot = Q.from_basis(dir_x, dir_y, dir_z)
    else:
        dir_x = V3(0.0, -co, s * fwd_sign).normalized() if is_pistol else V3(0.0, co, -s * fwd_sign).normalized()
        dir_z = dir_x.cross(dir_y).normalized()
        rot = Q.from_basis(dir_x, dir_y, dir_z)

    hip_surface_x = resolve_effective_hip_surface_x(rig, side_sign) + hip_armor
    target_x = side_sign * (hip_surface_x + half_thick + c["HipFlushClearanceMeters"])
    target_y = rig["hipBeltY"] + c["HipBeltLiftMeters"]
    target_z = c["HipForwardOffsetMeters"] * fwd_sign

    is_wide_crescent = (arch == "HipCurvedBlade") and ((w["maxX"] - w["gripX"]) > 0.35) and (w["totalLength"] < 0.95)
    if is_wide_crescent:
        target_y -= 0.24

    if not is_pistol and not is_wide_crescent:
        tip_dist = max(0.0, w["maxY"] - w["gripY"]) * holster_scale
        pred_tip_y = rig["hipsWorldY"] + target_y - tip_dist * s
        if pred_tip_y < c["MinHipTipWorldYMeters"]:
            lift = min(c["MaxHipTipLiftMeters"], c["MinHipTipWorldYMeters"] - pred_tip_y)
            target_y += lift

    mirror_x = mirror_drawn_scale_x and is_left and is_pistol
    grip = V3(-w["gripX"] if mirror_x else w["gripX"], w["gripY"], w["gripZ"])
    local_pos = V3(target_x, target_y, target_z) - rot.rotate(grip * holster_scale)

    sx = -holster_scale if mirror_x else holster_scale
    return {
        "bone": "Hips",
        "pos": local_pos,
        "rot": rot,
        "scale": V3(sx, holster_scale, holster_scale),
        "holsterScale": holster_scale,
        "archetype": arch,
        "hipSurfaceX": hip_surface_x,
        "sideSign": side_sign,
    }


def compute_back_holster(rig: dict, w: dict, is_left: bool, c: dict, back_armor: float = 0.0) -> dict:
    back_sign = -1.0 if rig["backSignZ"] <= 0.0 else 1.0
    right_sign = 1.0 if rig["rightSignX"] >= 0.0 else -1.0
    back_surface_z = max(0.015, rig["backDepthZ"]) + back_armor

    arch = w["archetype"]
    drawn_scale = resolve_drawn_scale(w, rig["isFemale"], c)
    holster_scale = drawn_scale * c["BackHolsterScaleFactor"]

    if arch == "BackShield":
        kite_pos_z = w["shieldFrontFaceSignZ"] > 0
        back_wall = w["shieldBackWallDepthMeters"] * holster_scale
        out_z = (back_surface_z + back_wall + c["BackFlushClearanceMeters"]) * back_sign
        s_pos = V3(rig["spineCenterX"], 0.045, out_z)
        s_rot = Q.from_euler_unity(c["BackShieldTiltDeg"] * -back_sign, 180.0 if kite_pos_z else 0.0, 0.0)
        return {
            "bone": "Spine2",
            "pos": s_pos,
            "rot": s_rot,
            "scale": V3(holster_scale, holster_scale, holster_scale),
            "holsterScale": holster_scale,
            "archetype": arch,
            "backSurfaceZ": back_surface_z,
        }

    thin_is_x = w["thinAxis"] == "X"
    half_thick = w["halfThickness"] * holster_scale
    out_back_z = (back_surface_z + half_thick + c["BackFlushClearanceMeters"]) * back_sign

    if arch == "BackGreatswordHiltUp":
        roll_rad = c["BackDiagonalAngleDeg"] * DEG2RAD
        pitch_rad = c["BackPitchAwayDeg"] * DEG2RAD
        sx = 1.0 if is_left else -1.0
        dir_y = V3(sx * math.sin(roll_rad) * right_sign, -math.cos(roll_rad), math.sin(pitch_rad) * back_sign).normalized()
        dir_z = V3(0.0, 0.0, back_sign)
        dir_x = dir_y.cross(dir_z).normalized()
        dir_z = dir_x.cross(dir_y).normalized()
        rot = Q.from_basis(dir_x, dir_y, dir_z)

        lat_x = rig["spineCenterX"] + (-c["BackGreatswordLateralX"] if is_left else c["BackGreatswordLateralX"]) * right_sign
        grip_y = c["BackGreatswordGripYOffset"]
        tip_drop = max(0.0, w["maxY"] - w["gripY"]) * holster_scale * math.cos(roll_rad)
        pred_tip_y = rig["spine2WorldY"] + grip_y - tip_drop
        if pred_tip_y < 0.25:
            grip_y += min(0.14, 0.25 - pred_tip_y)

        grip = V3(w["gripX"], w["gripY"], w["gripZ"])
        rot_grip = rot.rotate(grip * holster_scale)
        pos = V3(lat_x - rot_grip.x, grip_y - rot_grip.y, out_back_z - rot_grip.z)
        return {
            "bone": "Spine2",
            "pos": pos,
            "rot": rot,
            "scale": V3(holster_scale, holster_scale, holster_scale),
            "holsterScale": holster_scale,
            "archetype": arch,
            "backSurfaceZ": back_surface_z,
        }

    is_bow = arch == "BackBow"
    is_rifle = arch == "BackRifle"
    d_roll = (c["BackBowDiagonalAngleDeg"] if is_bow else c["BackDiagonalAngleDeg"]) * DEG2RAD
    d_pitch = c["BackPitchAwayDeg"] * DEG2RAD
    sign_x = -1.0 if is_left else 1.0
    p_dir_y = V3(sign_x * math.sin(d_roll) * right_sign, math.cos(d_roll), math.sin(d_pitch) * back_sign).normalized()
    if thin_is_x:
        p_dir_x = V3(0.0, 0.0, back_sign)
        p_dir_z = p_dir_x.cross(p_dir_y).normalized()
        p_dir_x = p_dir_y.cross(p_dir_z).normalized()
        p_rot = Q.from_basis(p_dir_x, p_dir_y, p_dir_z)
    else:
        p_dir_z = V3(0.0, 0.0, back_sign)
        p_dir_x = p_dir_y.cross(p_dir_z).normalized()
        p_dir_z = p_dir_x.cross(p_dir_y).normalized()
        p_rot = Q.from_basis(p_dir_x, p_dir_y, p_dir_z)

    world_len = w["totalLength"] * holster_scale
    anchor_lat = rig["spineCenterX"] + (-0.020 if is_left else 0.020) * right_sign
    anchor_y = -0.060 if world_len > 1.85 else -0.010
    if thin_is_x and arch == "BackPolearmOrHeavy":
        anchor_y -= 0.090 if world_len > 1.05 else 0.050
    x_wt = 1.0 if (is_bow or is_rifle) else 0.35

    center = V3(w["centerX"], w["centerY"], w["centerZ"])
    w_center = V3(center.x * x_wt, center.y, center.z) * holster_scale
    rot_center = p_rot.rotate(w_center)
    z_ref = (
        p_rot.rotate(V3(w["gripX"] * holster_scale, center.y * holster_scale, center.z * holster_scale)).z
        if thin_is_x
        else rot_center.z
    )
    final_pos = V3(anchor_lat - rot_center.x, anchor_y - rot_center.y, out_back_z - z_ref)
    return {
        "bone": "Spine2",
        "pos": final_pos,
        "rot": p_rot,
        "scale": V3(holster_scale, holster_scale, holster_scale),
        "holsterScale": holster_scale,
        "archetype": arch,
        "backSurfaceZ": back_surface_z,
    }


def compute_before_hip_holster(rig: dict, w: dict, is_left: bool, c: dict) -> dict:
    """Exact pre-overhaul (HEAD) hip holster transform for BEFORE vs AFTER panel."""
    is_fem = rig["isFemale"]
    is_pistol = w["isPistol"]
    left_hip_sign = 1.0 if rig["leftHipSignX"] >= 0.0 else -1.0
    fwd_sign = 1.0 if rig["fwdSignZ"] >= 0.0 else -1.0
    side_sign = -left_hip_sign if is_left else left_hip_sign

    drawn_scale = resolve_drawn_scale(w, is_fem, c)
    hs = drawn_scale * 0.96
    hip_out_x = (0.175 if is_pistol else 0.180) if is_fem else (0.200 if is_pistol else 0.205)
    hip_y = -0.010 if is_pistol else -0.020
    hip_z = (0.020 if is_pistol else 0.025) * fwd_sign
    pos = V3(hip_out_x * side_sign, hip_y, hip_z)
    if is_pistol:
        rot = Q.from_euler_unity(-162.0 * fwd_sign, 0.0, -8.0 * side_sign)
    else:
        rot = Q.from_euler_unity(-142.0 * fwd_sign, 16.0 * -side_sign, -12.0 * side_sign)
    sx = -hs if (is_left and is_pistol) else hs
    return {
        "bone": "Hips",
        "pos": pos,
        "rot": rot,
        "scale": V3(sx, hs, hs),
        "holsterScale": hs,
        "archetype": w["archetype"],
    }


def is_long_gun_key(key: str) -> bool:
    low = key.lower()
    return ("rifle" in low) or ("canhao" in low) or ("engenheiro" in low)


def compute_inhand_transform(rig: dict, w: dict, is_left: bool, c: dict) -> dict:
    """Exact replica of CharacterWeaponAttachmentController.InstantiateOnHandBoneCore."""
    is_fem = rig["isFemale"]
    key = w["key"]
    is_shield = w["isShield"]
    is_bow = w["isBow"]
    is_glove = w["isGlove"]
    is_pistol = w["isPistol"]
    is_twin_orbs = "gemeos" in key.lower()
    is_floating_orb = is_twin_orbs or ("orbe_safira" in key.lower())
    is_floating_grimoire = "grimorio" in key.lower()

    if is_shield:
        scale = w["shieldScaleFemale"] if is_fem else w["shieldScaleMale"]
        back_wall = w["shieldBackWallDepthMeters"]
        fy_off = w["shieldForearmYOffsetMeters"]
        clearance = 0.015
        out_z = -(rig["leftForearmOuterNegZ"] + back_wall * scale + clearance)
        pos = V3(rig["leftForearmCenterX"], rig["leftForearmAttachY"] + fy_off, out_z)
        euler = (0.0, 180.0, 112.0) if w["shieldFrontFaceSignZ"] > 0 else (0.0, -4.0, -112.0)
        rot = Q.from_euler_unity(7.0, 0.0, 0.0) * Q.from_euler_unity(*euler)
        return {"bone": "LeftForeArm", "pos": pos, "rot": rot, "scale": V3(scale, scale, scale)}

    if is_bow:
        scale = c["BowScaleFemale"] if is_fem else c["BowScaleMale"]
        pos = V3(0.010, rig["leftPalmY"], rig["leftPalmInnerZ"])
        rot = Q.from_euler_unity(0.0, 0.0, -82.0)
        grip = V3(w["gripX"], w["gripY"], w["gripZ"])
        pos = pos - rot.rotate(grip * scale)
        return {"bone": "LeftHand", "pos": pos, "rot": rot, "scale": V3(scale, scale, scale)}

    if is_floating_orb or is_floating_grimoire:
        scale = 0.86 if is_fem else 0.94
        pos = V3(0.035 if is_left else -0.035, 0.215 if is_twin_orbs else 0.155, 0.075)
        yaw = (-24.0 if is_left else 24.0) if is_floating_grimoire else 0.0
        rot = Q.from_euler_unity(14.0, yaw, -16.0 if is_left else 16.0)
        grip = V3(w["gripX"], w["gripY"], w["gripZ"])
        pos = pos - rot.rotate(grip * scale)
        return {"bone": "LeftHand" if is_left else "RightHand", "pos": pos, "rot": rot, "scale": V3(scale, scale, scale)}

    if is_glove:
        scale = 0.80 if is_fem else 0.90
        sx = -scale if is_left else scale
        pos = V3(0.0, 0.05, 0.0)
        rot = Q.from_euler_unity(0.0, 180.0 if is_left else 0.0, 0.0) * Q.from_euler_unity(0.0, 0.0, 180.0)
        return {"bone": "LeftHand" if is_left else "RightHand", "pos": pos, "rot": rot, "scale": V3(sx, scale, scale)}

    if is_pistol:
        scale = c["PistolScaleFemale"] if is_fem else c["PistolScaleMale"]
        sx = -scale if is_left else scale
        px = 0.078 if is_fem else 0.095
        py = 0.098 if is_fem else 0.118
        pz = 0.020 if is_fem else 0.022
        if "pistola_caracol_acido" in key.lower():
            px -= 0.024
            py += 0.065
        pos = V3(px if is_left else -px, py, pz)
        rot = Q.from_euler_unity(0.0, 180.0, 0.0)
        if w["isInvertedFirearmX"]:
            rot = rot * Q.from_euler_unity(0.0, 180.0, 0.0)
        return {"bone": "LeftHand" if is_left else "RightHand", "pos": pos, "rot": rot, "scale": V3(sx, scale, scale)}

    # Standard weapon / dagger / long gun
    scale = (
        (c["DaggerScaleFemale"] if is_fem else c["DaggerScaleMale"])
        if w["isDagger"]
        else (c["StandardWeaponScaleFemale"] if is_fem else c["StandardWeaponScaleMale"])
    )
    palm_y = rig["leftPalmY"] if is_left else rig["rightPalmY"]
    palm_z = rig["leftPalmInnerZ"] if is_left else rig["rightPalmInnerZ"]
    pos = V3(0.006 if is_left else -0.006, palm_y, palm_z)
    if is_long_gun_key(key):
        rot = Q.from_euler_unity(0.0, 180.0, 0.0)
        if w["isInvertedFirearmX"]:
            rot = rot * Q.from_euler_unity(0.0, 180.0, 0.0)
    else:
        rot = Q.from_euler_unity(0.0, 0.0, -78.0 if is_left else 78.0)
    grip = V3(w["gripX"], w["gripY"], w["gripZ"])
    pos = pos - rot.rotate(grip * scale)
    return {"bone": "LeftHand" if is_left else "RightHand", "pos": pos, "rot": rot, "scale": V3(scale, scale, scale)}


# ---------------------------------------------------------------------------
# Blender helpers (imported lazily when running inside Blender)
# ---------------------------------------------------------------------------


def clear_scene():
    import bpy

    bpy.ops.wm.read_factory_settings(use_empty=True)


def get_bone_frame_bl(arm_obj, bone_names: List[str]):
    """Returns (bone_name, origin_bl, X_bl, Y_bl, Z_bl) orthonormal frame in Blender world space."""
    for name in bone_names:
        b = arm_obj.data.bones.get(name)
        if b is not None:
            mw = arm_obj.matrix_world @ b.matrix_local
            origin = mw.to_translation()
            x_ax = mw.col[0].to_3d().normalized()
            y_ax = mw.col[1].to_3d().normalized()
            z_ax = mw.col[2].to_3d().normalized()
            return name, origin, x_ax, y_ax, z_ax
    return None


BONE_CANDIDATES = {
    "Hips": ["mixamorig:Hips", "Hips", "Pelvis", "Bip01 Pelvis"],
    "Spine2": ["mixamorig:Spine2", "Spine2", "UpperChest", "mixamorig:Spine1", "Spine1", "Chest"],
    "RightHand": ["mixamorig:RightHand", "RightHand", "Hand_R", "Bip01 R Hand"],
    "LeftHand": ["mixamorig:LeftHand", "LeftHand", "Hand_L", "Bip01 L Hand"],
    "LeftForeArm": ["mixamorig:LeftForeArm", "LeftForeArm", "ForeArm_L", "Bip01 L Forearm"],
}


def unity_bone_to_bl_world(origin, x_ax, y_ax, z_ax, u: V3):
    return origin + x_ax * (-u.x) + y_ax * u.y + z_ax * u.z


def bl_world_to_unity_world(v) -> V3:
    return V3(-v.x, v.z, -v.y)


def load_weapon_mesh_unity_data(fbx_path: Path):
    """Imports weapon FBX into a temp collection, extracts Unity-local verts & faces, deletes objects."""
    import bpy

    existing = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=str(fbx_path), use_image_search=False)
    bpy.context.view_layer.update()
    new_objs = [o for o in bpy.data.objects if o not in existing]
    verts_u: List[Tuple[float, float, float]] = []
    faces: List[Tuple[int, ...]] = []
    for o in new_objs:
        if o.type != "MESH":
            continue
        mw = o.matrix_world
        me = o.data
        base = len(verts_u)
        for v in me.vertices:
            bw = mw @ v.co
            verts_u.append((-bw.x, bw.z, -bw.y))
        for p in me.polygons:
            faces.append(tuple(base + idx for idx in p.vertices))
    for o in new_objs:
        bpy.data.objects.remove(o, do_unlink=True)
    return verts_u, faces


def load_char_fbx_data(fbx_path: Path):
    """Imports character FBX, returns bone frames + world vertices + BVHTree + faces."""
    import bpy
    from mathutils import Vector
    from mathutils.bvhtree import BVHTree

    clear_scene()
    bpy.ops.import_scene.fbx(filepath=str(fbx_path), use_image_search=False)
    bpy.context.view_layer.update()
    arm = next((o for o in bpy.data.objects if o.type == "ARMATURE"), None)
    if arm is None:
        return None
    bones = {}
    for bk, cands in BONE_CANDIDATES.items():
        fr = get_bone_frame_bl(arm, cands)
        if fr is not None:
            bones[bk] = fr
    all_verts_bl: List[Vector] = []
    all_faces_bl: List[Tuple[int, int, int]] = []
    depsgraph = bpy.context.evaluated_depsgraph_get()
    for o in bpy.data.objects:
        if o.type != "MESH":
            continue
        ev = o.evaluated_get(depsgraph)
        me = ev.to_mesh()
        me.calc_loop_triangles()
        mw = ev.matrix_world
        base = len(all_verts_bl)
        for v in me.vertices:
            all_verts_bl.append(mw @ v.co)
        for tri in me.loop_triangles:
            all_faces_bl.append((base + tri.vertices[0], base + tri.vertices[1], base + tri.vertices[2]))
        ev.to_mesh_clear()
    bvh = BVHTree.FromPolygons(all_verts_bl, all_faces_bl, epsilon=0.0)
    return {"bones": bones, "verts_bl": all_verts_bl, "faces_bl": all_faces_bl, "bvh": bvh}


def signed_point_to_mesh_dist(bvh, p) -> Tuple[float, bool]:
    """Returns (unsigned_dist_m, is_inside) using nearest surface normal dot test."""
    loc, normal, _idx, dist = bvh.find_nearest(p)
    if loc is None:
        return (999.0, False)
    diff = p - loc
    inside = diff.dot(normal) < 0.0
    return (dist, inside)


# ---------------------------------------------------------------------------
# Numeric 84 x 48 Sweep (exact C# math vs real 48 char meshes & 84 weapon FBXs)
# ---------------------------------------------------------------------------


def run_sweep():
    import bpy
    from mathutils import Vector

    SCRATCH_DIR.mkdir(parents=True, exist_ok=True)
    cat = load_cs_catalog()
    c = cat["consts"]
    rigs_cs = cat["rigs"]
    wpns_cs = cat["weapons"]
    rigs_meta = json.loads(RIGS_JSON.read_text(encoding="utf-8"))["rigs"]
    wpns_meta = json.loads(WEAPONS_JSON.read_text(encoding="utf-8"))["weapons"]

    print(f"[SWEEP] Loading {len(wpns_cs)} weapon FBXs into memory...")
    wpn_verts_u: Dict[str, List[Tuple[float, float, float]]] = {}
    clear_scene()
    for wk in sorted(wpns_cs.keys()):
        fbx = WEAPONS_DIR / wpns_meta[wk]["file"]
        vs, _fs = load_weapon_mesh_unity_data(fbx)
        # Subsample deterministically to <= 1200 verts (preserving extremes) for fast exact BVH queries
        step = max(1, len(vs) // 1000)
        sub = vs[::step]
        # Add axis-extreme vertices explicitly
        if vs:
            for ax in range(3):
                sub.append(min(vs, key=lambda p: p[ax]))
                sub.append(max(vs, key=lambda p: p[ax]))
        wpn_verts_u[wk] = sub
    print(f"[SWEEP] Loaded {len(wpn_verts_u)} weapon point clouds.")

    # Track worst-case metrics across ALL 48 x 84 pairs
    hip_pairs = 0
    back_pairs = 0
    hip_gaps: List[Tuple[float, str, str, str]] = []
    hip_pens: List[Tuple[float, str, str, str]] = []
    hip_low_tips: List[Tuple[float, str, str]] = []
    back_gaps: List[Tuple[float, str, str, str]] = []
    back_pens: List[Tuple[float, str, str, str]] = []
    left_pistol_mirror_errs: List[Tuple[float, str, str, float]] = []
    inhand_grip_errs: List[Tuple[float, str, str, float]] = []

    # Analytic catalog clearance check (matches C# ComputeSurfaceClearanceMeters)
    analytic_hip_clear = []
    analytic_back_clear = []

    # Real BVH check on ALL 48 rigs x 84 weapons
    for idx, rk in enumerate(sorted(rigs_cs.keys()), 1):
        rig = rigs_cs[rk]
        rmeta = rigs_meta[rk]
        fbx_path = REPO_ROOT / rmeta["sourceFbx"]
        data = load_char_fbx_data(fbx_path)
        if data is None:
            print(f"[WARN] Missing armature in {fbx_path}")
            continue
        bones = data["bones"]
        bvh = data["bvh"]

        for wk in sorted(wpns_cs.keys()):
            w = wpns_cs[wk]
            if not w["canHolster"]:
                # Check in-hand grip offset magnitude for gloves/relics
                continue

            pts_u = wpn_verts_u[wk]
            if not w["isBackArchetype"]:
                hip_pairs += 1
                pose = compute_hip_holster(rig, w, is_left=False, c=c)
                if "Hips" not in bones:
                    continue
                _bn, orig, xa, ya, za = bones["Hips"]
                pos, rot, sc = pose["pos"], pose["rot"], pose["scale"]

                # Analytic clearance
                gw = pos + rot.rotate(V3(w["gripX"], w["gripY"], w["gripZ"]) * pose["holsterScale"])
                ac = abs(gw.x) - w["halfThickness"] * pose["holsterScale"] - pose["hipSurfaceX"]
                analytic_hip_clear.append((ac, rk, wk))

                # Real mesh BVH distances near the weapon (compute grip-region air gap + full-blade penetration)
                min_dist = 999.0
                max_pen = 0.0
                min_world_y = 999.0
                grip_u = V3(w["gripX"], w["gripY"], w["gripZ"])
                min_grip_dist = 999.0
                for vx, vy, vz in pts_u:
                    wu = V3(vx * sc.x, vy * sc.y, vz * sc.z)
                    bu = pos + rot.rotate(wu)
                    pw = unity_bone_to_bl_world(orig, xa, ya, za, bu)
                    if pw.z < min_world_y:
                        min_world_y = pw.z
                    d, ins = signed_point_to_mesh_dist(bvh, pw)
                    if ins and d > max_pen:
                        max_pen = d
                    if d < min_dist:
                        min_dist = d
                    # Grip band (within 0.14m of grip Y)
                    if abs(vy - grip_u.y) < 0.14:
                        if d < min_grip_dist:
                            min_grip_dist = d

                hip_low_tips.append((min_world_y, rk, wk))
                hip_gaps.append((min_grip_dist, rk, wk, w["archetype"]))
                if max_pen > 0.0:
                    hip_pens.append((max_pen, rk, wk, w["archetype"]))

                # Also check left-hand mirrored pistol bug (snap.DrawnLocalScale.x < 0 -> holsterScale.x negated!)
                if w["isPistol"]:
                    pose_l = compute_hip_holster(rig, w, is_left=True, c=c, mirror_drawn_scale_x=True)
                    pose_l_nomir = compute_hip_holster(rig, w, is_left=True, c=c, mirror_drawn_scale_x=False)
                    # Actual position of weapon's grip vertex under mirrored scale vs intended target
                    g = V3(w["gripX"], w["gripY"], w["gripZ"])
                    actual_g = pose_l["pos"] + pose_l["rot"].rotate(g.scale_vec(pose_l["scale"]))
                    intended_g = pose_l_nomir["pos"] + pose_l_nomir["rot"].rotate(g.scale_vec(pose_l_nomir["scale"]))
                    err = (actual_g - intended_g).mag()
                    if err > 0.005:
                        left_pistol_mirror_errs.append((err, rk, wk, w["gripX"]))
            else:
                back_pairs += 1
                pose = compute_back_holster(rig, w, is_left=False, c=c)
                if "Spine2" not in bones:
                    continue
                _bn, orig, xa, ya, za = bones["Spine2"]
                pos, rot, sc = pose["pos"], pose["rot"], pose["scale"]

                # Analytic clearance
                if w["archetype"] == "BackShield":
                    ac = abs(pos.z) - w["shieldBackWallDepthMeters"] * pose["holsterScale"] - pose["backSurfaceZ"]
                elif w["archetype"] == "BackGreatswordHiltUp":
                    gw = pos + rot.rotate(V3(w["gripX"], w["gripY"], w["gripZ"]) * pose["holsterScale"])
                    ac = abs(gw.z) - w["halfThickness"] * pose["holsterScale"] - pose["backSurfaceZ"]
                else:
                    ref_l = (
                        V3(w["gripX"], w["centerY"], w["centerZ"]) * pose["holsterScale"]
                        if w["thinAxis"] == "X"
                        else V3(w["centerX"], w["centerY"], w["centerZ"]) * pose["holsterScale"]
                    )
                    rw = pos + rot.rotate(ref_l)
                    ac = abs(rw.z) - w["halfThickness"] * pose["holsterScale"] - pose["backSurfaceZ"]
                analytic_back_clear.append((ac, rk, wk))

                min_dist = 999.0
                max_pen = 0.0
                for vx, vy, vz in pts_u:
                    wu = V3(vx * sc.x, vy * sc.y, vz * sc.z)
                    bu = pos + rot.rotate(wu)
                    pw = unity_bone_to_bl_world(orig, xa, ya, za, bu)
                    d, ins = signed_point_to_mesh_dist(bvh, pw)
                    if ins and d > max_pen:
                        max_pen = d
                    if d < min_dist:
                        min_dist = d
                back_gaps.append((min_dist, rk, wk, w["archetype"]))
                if max_pen > 0.0:
                    back_pens.append((max_pen, rk, wk, w["archetype"]))

        if idx % 8 == 0 or idx == len(rigs_cs):
            print(f"[SWEEP] Progress: {idx}/{len(rigs_cs)} rigs processed")

    # Sort worst-case reports
    hip_gaps.sort(reverse=True)
    hip_pens.sort(reverse=True)
    hip_low_tips.sort()
    back_gaps.sort(reverse=True)
    back_pens.sort(reverse=True)
    left_pistol_mirror_errs.sort(reverse=True)
    analytic_hip_clear.sort()
    analytic_back_clear.sort()

    summary = {
        "totalRigs": len(rigs_cs),
        "totalWeapons": len(wpns_cs),
        "hipPairs": hip_pairs,
        "backPairs": back_pairs,
        "analyticHipClearanceMinMaxMm": [round(analytic_hip_clear[0][0] * 1000, 2), round(analytic_hip_clear[-1][0] * 1000, 2)],
        "analyticBackClearanceMinMaxMm": [round(analytic_back_clear[0][0] * 1000, 2), round(analytic_back_clear[-1][0] * 1000, 2)],
        "hipWorstAirGap": [
            {"mm": round(x[0] * 1000, 1), "rig": x[1], "weapon": x[2], "arch": x[3]} for x in hip_gaps[:15]
        ],
        "hipWorstPenetration": [
            {"mm": round(x[0] * 1000, 1), "rig": x[1], "weapon": x[2], "arch": x[3]} for x in hip_pens[:15]
        ],
        "hipLowestTipWorldY": [
            {"m": round(x[0], 3), "rig": x[1], "weapon": x[2]} for x in hip_low_tips[:10]
        ],
        "backWorstAirGap": [
            {"mm": round(x[0] * 1000, 1), "rig": x[1], "weapon": x[2], "arch": x[3]} for x in back_gaps[:15]
        ],
        "backWorstPenetration": [
            {"mm": round(x[0] * 1000, 1), "rig": x[1], "weapon": x[2], "arch": x[3]} for x in back_pens[:15]
        ],
        "leftPistolMirrorErrors": [
            {"mm": round(x[0] * 1000, 1), "rig": x[1], "weapon": x[2], "gripX": x[3]} for x in left_pistol_mirror_errs[:10]
        ],
        "hipPenetrationCountOver10mm": sum(1 for x in hip_pens if x[0] > 0.010),
        "hipPenetrationCountOver25mm": sum(1 for x in hip_pens if x[0] > 0.025),
        "backPenetrationCountOver10mm": sum(1 for x in back_pens if x[0] > 0.010),
        "backPenetrationCountOver25mm": sum(1 for x in back_pens if x[0] > 0.025),
        "hipGapCountOver30mm": sum(1 for x in hip_gaps if x[0] > 0.030),
        "backGapCountOver30mm": sum(1 for x in back_gaps if x[0] > 0.030),
    }

    SWEEP_JSON.write_text(json.dumps(summary, indent=2), encoding="utf-8")
    print("\n================ 84 x 48 SWEEP SUMMARY ================")
    print(f"Hip pairs: {hip_pairs} | Back pairs: {back_pairs}")
    print(f"Analytic hip clearance min/max (mm): {summary['analyticHipClearanceMinMaxMm']}")
    print(f"Analytic back clearance min/max (mm): {summary['analyticBackClearanceMinMaxMm']}")
    print(f"Hip pen >10mm: {summary['hipPenetrationCountOver10mm']} | >25mm: {summary['hipPenetrationCountOver25mm']}")
    print(f"Back pen >10mm: {summary['backPenetrationCountOver10mm']} | >25mm: {summary['backPenetrationCountOver25mm']}")
    print(f"Hip grip gap >30mm: {summary['hipGapCountOver30mm']} | Back min gap >30mm: {summary['backGapCountOver30mm']}")
    print("\nWorst 8 HIP penetrations:")
    for item in summary["hipWorstPenetration"][:8]:
        print(" ", item)
    print("\nWorst 8 HIP grip air gaps:")
    for item in summary["hipWorstAirGap"][:8]:
        print(" ", item)
    print("\nLowest 5 HIP tips (world Y meters):")
    for item in summary["hipLowestTipWorldY"][:5]:
        print(" ", item)
    print("\nWorst 8 BACK penetrations:")
    for item in summary["backWorstPenetration"][:8]:
        print(" ", item)
    print("\nWorst 8 BACK min air gaps:")
    for item in summary["backWorstAirGap"][:8]:
        print(" ", item)
    print("\nLeft-hand PISTOL mirror grip shift errors (>5mm):")
    for item in summary["leftPistolMirrorErrors"][:10]:
        print(" ", item)
    print(f"Saved: {SWEEP_JSON}")


# ---------------------------------------------------------------------------
# Cycles studio rendering helpers
# ---------------------------------------------------------------------------


def setup_studio_scene(res_x: int = 560, res_y: int = 560, samples: int = 24):
    import bpy

    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = samples
    scene.cycles.use_adaptive_sampling = True
    scene.cycles.adaptive_threshold = 0.04
    scene.cycles.use_denoising = False
    scene.cycles.max_bounces = 4
    scene.cycles.diffuse_bounces = 2
    scene.cycles.glossy_bounces = 2
    scene.cycles.transmission_bounces = 2
    scene.cycles.transparent_max_bounces = 2
    scene.render.resolution_x = res_x
    scene.render.resolution_y = res_y
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = "PNG"
    scene.view_settings.view_transform = "Standard"
    scene.view_settings.look = "None"
    scene.view_settings.exposure = 0.15

    # Dark crisp studio world
    world = bpy.data.worlds.new("QAWorld")
    scene.world = world
    world.use_nodes = True
    nt = world.node_tree
    bg = nt.nodes.get("Background")
    if bg:
        bg.inputs["Color"].default_value = (0.045, 0.058, 0.082, 1.0)
        bg.inputs["Strength"].default_value = 0.85

    # Subtle floor plane at Z=0
    bpy.ops.mesh.primitive_plane_add(size=12.0, location=(0.0, 0.0, 0.0))
    floor = bpy.context.active_object
    floor.name = "QA_Floor"
    fmat = bpy.data.materials.new("QA_FloorMat")
    fmat.use_nodes = True
    bsdf = fmat.node_tree.nodes.get("Principled BSDF")
    if bsdf:
        bsdf.inputs["Base Color"].default_value = (0.075, 0.090, 0.120, 1.0)
        bsdf.inputs["Roughness"].default_value = 0.72
        bsdf.inputs["Metallic"].default_value = 0.08
    floor.data.materials.append(fmat)

    def add_area(name, loc, target, energy, size, color):
        from mathutils import Vector

        ldata = bpy.data.lights.new(name=name, type="AREA")
        ldata.energy = energy
        ldata.size = size
        ldata.color = color
        lobj = bpy.data.objects.new(name=name, object_data=ldata)
        scene.collection.objects.link(lobj)
        lobj.location = loc
        direction = Vector(target) - Vector(loc)
        lobj.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()
        return lobj

    # 3-point studio lighting so dark blades & armor gaps pop unmistakably
    add_area("Key", (-2.6, -2.8, 2.7), (0.0, 0.0, 0.95), 240.0, 2.2, (1.0, 0.96, 0.90))
    add_area("Fill", (2.8, -1.8, 1.8), (0.0, 0.0, 0.95), 110.0, 2.6, (0.76, 0.86, 1.0))
    add_area("BackRim", (0.2, 2.9, 2.3), (0.0, 0.0, 1.05), 190.0, 2.4, (0.65, 0.88, 1.0))
    add_area("BackFill", (-2.2, 2.4, 1.2), (0.0, 0.0, 0.90), 95.0, 2.0, (1.0, 0.95, 0.88))


def load_image_cached(path: Path, colorspace: str = "sRGB"):
    import bpy

    sp = str(path)
    for img in bpy.data.images:
        if img.filepath == sp:
            return img
    img = bpy.data.images.load(sp, check_existing=True)
    img.colorspace_settings.name = colorspace
    return img


def make_weapon_material(weapon_key: str, fallback_color=(0.82, 0.45, 0.18, 1.0)):
    import bpy

    mat = bpy.data.materials.new(f"Mat_Wpn_{weapon_key}")
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = nt.nodes.get("Principled BSDF")
    albedo = None
    for cand in [
        f"{weapon_key}_albedo.png",
        f"{weapon_key}_albedo.jpg",
        f"{weapon_key}_texture_diffuse.png",
        f"{weapon_key}_texture_diffuse.jpg",
    ]:
        p = WEAPON_TEX_DIR / cand
        if p.exists():
            albedo = p
            break
    if albedo and bsdf:
        tex = nt.nodes.new("ShaderNodeTexImage")
        tex.image = load_image_cached(albedo, "sRGB")
        nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
        bsdf.inputs["Roughness"].default_value = 0.35
        bsdf.inputs["Metallic"].default_value = 0.45
    elif bsdf:
        bsdf.inputs["Base Color"].default_value = fallback_color
        bsdf.inputs["Roughness"].default_value = 0.35
        bsdf.inputs["Metallic"].default_value = 0.65

    emis = None
    for cand in [f"{weapon_key}_emissive.png", f"{weapon_key}_emissive.jpg"]:
        p = WEAPON_TEX_DIR / cand
        if p.exists():
            emis = p
            break
    if emis and bsdf and "Emission Color" in bsdf.inputs:
        etex = nt.nodes.new("ShaderNodeTexImage")
        etex.image = load_image_cached(emis, "sRGB")
        nt.links.new(etex.outputs["Color"], bsdf.inputs["Emission Color"])
        bsdf.inputs["Emission Strength"].default_value = 0.7
    return mat


def style_character_materials(objs, rig_key: str = ""):
    """Keeps loaded textures; replaces missing/broken FBX textures with clean matte PBR tones (zero Blender magenta)."""
    import bpy

    is_armored = rig_key in ("vanguarda", "valerius_korr", "cavaleiro_vazio")
    for o in objs:
        if o.type != "MESH":
            continue
        if not o.data.materials:
            m = bpy.data.materials.new("QA_CharFallback")
            m.use_nodes = True
            bsdf = m.node_tree.nodes.get("Principled BSDF")
            if bsdf:
                bsdf.inputs["Base Color"].default_value = (0.34, 0.39, 0.46, 1.0)
                bsdf.inputs["Roughness"].default_value = 0.62
            o.data.materials.append(m)
            continue
        for m in o.data.materials:
            if m is None or not m.use_nodes:
                continue
            nt = m.node_tree
            bsdf = next((n for n in nt.nodes if n.type == "BSDF_PRINCIPLED"), None)
            if bsdf is None:
                continue
            # Kill accidental blown-out white emission on imported FBX materials
            if "Emission Strength" in bsdf.inputs and bsdf.inputs["Emission Strength"].default_value > 0.2:
                if not bsdf.inputs["Emission Color"].is_linked:
                    bsdf.inputs["Emission Strength"].default_value = 0.0
            # Unlink any broken/missing image textures (which render solid magenta in Cycles!)
            for sock_name in ("Base Color", "Normal", "Roughness", "Metallic", "Emission Color", "Alpha"):
                sock = bsdf.inputs.get(sock_name)
                if sock and sock.is_linked:
                    links = list(sock.links)
                    for lnk in links:
                        fn = lnk.from_node
                        if fn.type == "TEX_IMAGE":
                            img = fn.image
                            missing = (img is None) or (not img.packed_file and (not img.filepath or not os.path.exists(bpy.path.abspath(img.filepath))))
                            if missing:
                                nt.links.remove(lnk)
                        elif fn.type == "NORMAL_MAP" and fn.inputs.get("Color") and fn.inputs["Color"].is_linked:
                            src = fn.inputs["Color"].links[0].from_node
                            if src.type == "TEX_IMAGE":
                                img = src.image
                                missing = (img is None) or (not img.packed_file and (not img.filepath or not os.path.exists(bpy.path.abspath(img.filepath))))
                                if missing:
                                    nt.links.remove(lnk)
            if not bsdf.inputs["Base Color"].is_linked:
                nm = (m.name + " " + o.name).lower()
                if "hair" in nm:
                    bsdf.inputs["Base Color"].default_value = (0.14, 0.12, 0.11, 1.0)
                    bsdf.inputs["Roughness"].default_value = 0.75
                elif "eye" in nm:
                    bsdf.inputs["Base Color"].default_value = (0.18, 0.22, 0.28, 1.0)
                    bsdf.inputs["Roughness"].default_value = 0.25
                elif is_armored or "armor" in nm or "metal" in nm:
                    bsdf.inputs["Base Color"].default_value = (0.28, 0.33, 0.40, 1.0)
                    bsdf.inputs["Metallic"].default_value = 0.35
                    bsdf.inputs["Roughness"].default_value = 0.48
                elif "face" in nm:
                    bsdf.inputs["Base Color"].default_value = (0.58, 0.43, 0.35, 1.0)
                    bsdf.inputs["Roughness"].default_value = 0.62
                else:
                    # Clean studio clay-bronze mannequin tone so gaps & shadows pop clearly
                    bsdf.inputs["Base Color"].default_value = (0.44, 0.39, 0.36, 1.0)
                    bsdf.inputs["Metallic"].default_value = 0.05
                    bsdf.inputs["Roughness"].default_value = 0.62


def place_weapon_object_on_bone(
    weapon_key: str,
    wpn_fbx: Path,
    bone_frame,
    pose: dict,
    accent_color=(0.95, 0.52, 0.18, 1.0),
    obj_name: str = "QA_Weapon",
):
    """Creates weapon mesh in Blender world space using exact Unity bone-local (pos, rot, scale)."""
    import bpy

    _bn, orig, xa, ya, za = bone_frame
    pos, rot, sc = pose["pos"], pose["rot"], pose["scale"]

    existing = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=str(wpn_fbx), use_image_search=False)
    bpy.context.view_layer.update()
    new_objs = [o for o in bpy.data.objects if o not in existing]
    flip_winding = (sc.x * sc.y * sc.z) > 0.0  # RH->LH flip reverses winding unless mirrored scale negates it back

    all_verts_bl = []
    all_faces = []
    uvs_per_loop = []
    has_uv = False
    for o in new_objs:
        if o.type != "MESH":
            continue
        mw = o.matrix_world
        me = o.data
        uv_layer = me.uv_layers.active.data if me.uv_layers.active else None
        base = len(all_verts_bl)
        for v in me.vertices:
            bw = mw @ v.co
            # Unity local vertex
            wu = V3(-bw.x * sc.x, bw.z * sc.y, -bw.y * sc.z)
            bu = pos + rot.rotate(wu)
            pw = unity_bone_to_bl_world(orig, xa, ya, za, bu)
            all_verts_bl.append((pw.x, pw.y, pw.z))
        for poly in me.polygons:
            idxs = [base + i for i in poly.vertices]
            lidxs = list(poly.loop_indices)
            if flip_winding:
                idxs.reverse()
                lidxs.reverse()
            all_faces.append(tuple(idxs))
            if uv_layer is not None:
                has_uv = True
                for li in lidxs:
                    uv = uv_layer[li].uv
                    uvs_per_loop.append((uv.x, uv.y))
    for o in new_objs:
        bpy.data.objects.remove(o, do_unlink=True)

    mesh = bpy.data.meshes.new(obj_name + "_Mesh")
    mesh.from_pydata(all_verts_bl, [], all_faces)
    if has_uv and len(uvs_per_loop) == len(mesh.loops):
        uvl = mesh.uv_layers.new(name="UVMap")
        for i, uv in enumerate(uvs_per_loop):
            uvl.data[i].uv = uv
    mesh.update()
    for p in mesh.polygons:
        p.use_smooth = True

    obj = bpy.data.objects.new(obj_name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    mat = make_weapon_material(weapon_key, fallback_color=accent_color)
    obj.data.materials.append(mat)
    return obj


def make_camera(loc, target, lens: float = 52.0):
    import bpy
    from mathutils import Vector

    cdata = bpy.data.cameras.new("QA_Cam")
    cdata.lens = lens
    cdata.clip_start = 0.02
    cdata.clip_end = 50.0
    cobj = bpy.data.objects.new("QA_Cam", cdata)
    bpy.context.scene.collection.objects.link(cobj)
    cobj.location = Vector(loc)
    direction = Vector(target) - Vector(loc)
    cobj.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()
    bpy.context.scene.camera = cobj
    return cobj


def render_to(out_path: Path):
    import bpy

    bpy.context.scene.render.filepath = str(out_path)
    bpy.ops.render.render(write_still=True)


def load_rig_for_render(rig_key: str, rigs_meta: dict, res_x=480, res_y=520, samples=22):
    import bpy

    clear_scene()
    setup_studio_scene(res_x=res_x, res_y=res_y, samples=samples)
    fbx_path = REPO_ROOT / rigs_meta[rig_key]["sourceFbx"]
    existing = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=str(fbx_path), use_image_search=True)
    bpy.context.view_layer.update()
    new_objs = [o for o in bpy.data.objects if o not in existing]
    style_character_materials(new_objs, rig_key)
    arm = next((o for o in new_objs if o.type == "ARMATURE"), None)
    bones = {}
    for bk, cands in BONE_CANDIDATES.items():
        fr = get_bone_frame_bl(arm, cands)
        if fr is not None:
            bones[bk] = fr
    return bones, new_objs


# Character views in Blender world space (+X=LEFT, -X=RIGHT, -Y=FWD, +Y=BACK, +Z=UP)
VIEWS = {
    "front": ((-0.05, -2.55, 1.02), (0.0, 0.0, 0.96), 52.0),
    "back": ((0.0, 2.55, 1.06), (0.0, 0.0, 0.98), 48.0),
    "back_hip": ((0.18, 1.98, 0.88), (0.02, 0.0, 0.78), 54.0),
    "side_l": ((2.25, 0.12, 0.92), (0.0, 0.0, 0.84), 48.0),
    "side_r": ((-2.25, 0.12, 0.92), (0.0, 0.0, 0.84), 48.0),
    "side_back": ((2.25, 0.58, 1.08), (0.0, 0.08, 1.04), 44.0),
    "three_q_back": ((1.70, 1.80, 1.06), (0.04, 0.0, 0.86), 50.0),
    "three_q_front": ((-1.65, -1.85, 1.02), (0.0, 0.0, 0.92), 52.0),
    "hand_r_close": ((-1.05, -0.82, 1.48), (-0.68, 0.0, 1.38), 64.0),
    "hand_l_close": ((1.05, -0.82, 1.48), (0.68, 0.0, 1.38), 64.0),
    "hand_l_forearm": ((1.22, -0.68, 1.45), (0.48, 0.04, 1.36), 54.0),
}


def render_hip_sheet():
    PANELS_DIR.mkdir(parents=True, exist_ok=True)
    cat = load_cs_catalog()
    c, rigs_cs, wpns_cs = cat["consts"], cat["rigs"], cat["weapons"]
    rigs_meta = json.loads(RIGS_JSON.read_text(encoding="utf-8"))["rigs"]
    wpns_meta = json.loads(WEAPONS_JSON.read_text(encoding="utf-8"))["weapons"]

    def do_panel(fname, rig_key, weapons_spec, view_key, mode="after", cam_override=None):
        bones, _ = load_rig_for_render(rig_key, rigs_meta, res_x=420, res_y=460, samples=22)
        for i, (wk, is_left) in enumerate(weapons_spec):
            w = wpns_cs[wk]
            rig = rigs_cs[rig_key]
            if mode == "before":
                pose = compute_before_hip_holster(rig, w, is_left=is_left, c=c)
            else:
                pose = compute_hip_holster(rig, w, is_left=is_left, c=c)
            fbx = WEAPONS_DIR / wpns_meta[wk]["file"]
            place_weapon_object_on_bone(wk, fbx, bones["Hips"], pose, obj_name=f"Wpn_{i}")
        loc, tgt, lens = cam_override if cam_override else VIEWS[view_key]
        make_camera(loc, tgt, lens)
        out = PANELS_DIR / fname
        render_to(out)
        print(f"[HIP] Rendered {out.name}")

    # Row 1: BEFORE vs AFTER — bare Avatar_M01 (Solon) with single & dual wpn_ultra_meialua_runica + w1m_t2_espada_dente_marinho
    do_panel("hip_01_before_meialua_3q.png", "avatar_m01", [("wpn_ultra_meialua_runica", False), ("wpn_ultra_meialua_runica", True)], "three_q_back", mode="before")
    do_panel("hip_02_after_meialua_back.png", "avatar_m01", [("wpn_ultra_meialua_runica", False), ("wpn_ultra_meialua_runica", True)], "back_hip")
    do_panel("hip_03_after_meialua_side.png", "avatar_m01", [("wpn_ultra_meialua_runica", False)], "side_l")
    do_panel("hip_04_before_dentemar_back.png", "avatar_m01", [("w1m_t2_espada_dente_marinho", False), ("w1m_t2_espada_dente_marinho", True)], "back_hip", mode="before")
    do_panel("hip_05_after_dentemar_back.png", "avatar_m01", [("w1m_t2_espada_dente_marinho", False), ("w1m_t2_espada_dente_marinho", True)], "back_hip")
    do_panel("hip_06_after_dentemar_side.png", "avatar_m01", [("w1m_t2_espada_dente_marinho", False)], "side_l")

    # Row 2: Kael butterfly, katana, dagger, hatchet, mace, eclipse fans
    do_panel("hip_07_kael_butterfly.png", "hero_male", [("wpn_kael_asa_borboleta", False)], "three_q_back")
    do_panel("hip_08_katana_prisma.png", "avatar_m01", [("w1m_t3_katana_prisma", False)], "side_l")
    do_panel("hip_09_adaga_obsidiana.png", "avatar_m01", [("w1m_t1_adaga_obsidiana", False)], "three_q_back")
    do_panel("hip_10_machadinha_mercurio.png", "avatar_m01", [("w1m_t1_machadinha_mercurio", False)], "side_l")
    do_panel("hip_11_maca_sino_vazio.png", "avatar_m01", [("w1m_t3_maca_sino_vazio", False)], "three_q_back")
    do_panel("hip_12_leques_eclipse.png", "avatar_f01", [("wpn_ultra_leques_eclipse", False), ("wpn_ultra_leques_eclipse", True)], "back_hip")

    # Row 3: Pistols (single & dual L+R!), Avatar_F01, Class_04_Vanguarda heavy armored
    do_panel("hip_13_pistola_pulso_side.png", "avatar_m01", [("w1r_t1_pistola_pulso", False)], "side_l")
    do_panel("hip_14_pistolas_quanticas_dual_back.png", "avatar_m01", [("w1r_t3_pistolas_quanticas", False), ("w1r_t3_pistolas_quanticas", True)], "back_hip")
    do_panel("hip_15_pistolas_quanticas_side_l.png", "avatar_m01", [("w1r_t3_pistolas_quanticas", True)], "side_r")
    do_panel("hip_16_f01_meialua_3q.png", "avatar_f01", [("wpn_ultra_meialua_runica", False)], "three_q_back")
    do_panel("hip_17_vanguarda_katana_back.png", "vanguarda", [("w1m_t3_katana_prisma", False)], "back_hip")
    do_panel("hip_18_vanguarda_meialua_side.png", "vanguarda", [("wpn_ultra_meialua_runica", False)], "side_l")


def render_back_sheet():
    PANELS_DIR.mkdir(parents=True, exist_ok=True)
    cat = load_cs_catalog()
    c, rigs_cs, wpns_cs = cat["consts"], cat["rigs"], cat["weapons"]
    rigs_meta = json.loads(RIGS_JSON.read_text(encoding="utf-8"))["rigs"]
    wpns_meta = json.loads(WEAPONS_JSON.read_text(encoding="utf-8"))["weapons"]

    def do_panel(fname, rig_key, wk, view_key, cam_override=None):
        bones, _ = load_rig_for_render(rig_key, rigs_meta, res_x=420, res_y=460, samples=22)
        pose = compute_back_holster(rigs_cs[rig_key], wpns_cs[wk], is_left=False, c=c)
        fbx = WEAPONS_DIR / wpns_meta[wk]["file"]
        place_weapon_object_on_bone(wk, fbx, bones["Spine2"], pose, obj_name="Wpn_Back")
        loc, tgt, lens = cam_override if cam_override else VIEWS[view_key]
        make_camera(loc, tgt, lens)
        out = PANELS_DIR / fname
        render_to(out)
        print(f"[BACK] Rendered {out.name}")

    # Row 1: Greatswords HILT UP (Back + Side)
    do_panel("back_01_void_gs_back.png", "avatar_m01", "void_greatsword", "back")
    do_panel("back_02_void_gs_side.png", "avatar_m01", "void_greatsword", "side_back")
    do_panel("back_03_espada2m_back.png", "hero_male", "wpn_t4_espada_2m", "back")
    do_panel("back_04_espada_lira_back.png", "avatar_f01", "wpn_ultra_espada_lira", "back")
    do_panel("back_05_brasa_vulcanica_side.png", "vanguarda", "w2m_t3_espada_brasa_vulcanica", "side_back")
    do_panel("back_06_mercenario_back.png", "avatar_m01", "wpn_leg_mercenario", "back")

    # Row 2: 2H Axes/Hammers, Staves, Scythes/Spears (including ThinAxis=X foice_ampulheta & marreta_gravidade!)
    do_panel("back_07_marreta_grav_back.png", "avatar_m01", "w2m_t2_marreta_gravidade", "back")
    do_panel("back_08_marreta_grav_side.png", "avatar_m01", "w2m_t2_marreta_gravidade", "side_back")
    do_panel("back_09_foice_ampulheta_back.png", "avatar_f01", "wpn_ultra_foice_ampulheta", "back")
    do_panel("back_10_foice_ampulheta_side.png", "avatar_f01", "wpn_ultra_foice_ampulheta", "side_back")
    do_panel("back_11_cajado_lendario_back.png", "avatar_m01", "wpn_t4_cajado_lendario", "back")
    do_panel("back_12_lanca_paladina_back.png", "avatar_f01", "wpn_leg_paladina_solar", "back")

    # Row 3: Bows, Rifles, Shields (including boss_escudo_fornalha_kargos & esc_2m_t5_monolito_runico!)
    do_panel("back_13_arco_nebula_back.png", "avatar_f01", "w2r_t5_arco_nebula_eterna", "back")
    do_panel("back_14_rifle_lendario_back.png", "avatar_m01", "wpn_t4_rifle_lendario", "back")
    do_panel("back_15_boss_kargos_back.png", "avatar_m01", "boss_escudo_fornalha_kargos", "back")
    do_panel("back_16_boss_kargos_side.png", "avatar_m01", "boss_escudo_fornalha_kargos", "side_back")
    do_panel("back_17_monolito_back.png", "vanguarda", "esc_2m_t5_monolito_runico", "back")
    do_panel("back_18_monolito_side.png", "vanguarda", "esc_2m_t5_monolito_runico", "side_back")


def render_inhand_sheet():
    PANELS_DIR.mkdir(parents=True, exist_ok=True)
    cat = load_cs_catalog()
    c, rigs_cs, wpns_cs = cat["consts"], cat["rigs"], cat["weapons"]
    rigs_meta = json.loads(RIGS_JSON.read_text(encoding="utf-8"))["rigs"]
    wpns_meta = json.loads(WEAPONS_JSON.read_text(encoding="utf-8"))["weapons"]

    def hand_cam(bone_frame, is_left=False, dist=0.72, elev=0.14):
        from mathutils import Vector

        _bn, orig, xa, ya, za = bone_frame
        center = orig + Vector((0.0, -0.04, 0.0))
        cam_off = Vector((0.36 if is_left else -0.36, -dist, elev))
        return (center + cam_off, center, 52.0)

    def do_panel(fname, rig_key, weapons_spec, view_key="three_q_front", close_hand=None, lens_ov=None):
        bones, _ = load_rig_for_render(rig_key, rigs_meta, res_x=420, res_y=460, samples=22)
        for i, (wk, is_left) in enumerate(weapons_spec):
            w = wpns_cs[wk]
            pose = compute_inhand_transform(rigs_cs[rig_key], w, is_left=is_left, c=c)
            bkey = pose["bone"]
            fbx = WEAPONS_DIR / wpns_meta[wk]["file"]
            place_weapon_object_on_bone(wk, fbx, bones[bkey], pose, obj_name=f"Wpn_{i}")
        if close_hand is not None:
            bkey, is_l, dist = close_hand
            loc, tgt, lens = hand_cam(bones[bkey], is_left=is_l, dist=dist)
            if lens_ov:
                lens = lens_ov
        else:
            loc, tgt, lens = VIEWS[view_key]
        make_camera(loc, tgt, lens)
        out = PANELS_DIR / fname
        render_to(out)
        print(f"[INHAND] Rendered {out.name}")

    # Row 1: Curved blades, sword, dual pistols L+R close-ups
    do_panel("hand_01_meialua_r_close.png", "avatar_m01", [("wpn_ultra_meialua_runica", False)], close_hand=("RightHand", False, 0.78))
    do_panel("hand_02_meialua_dual_3q.png", "avatar_m01", [("wpn_ultra_meialua_runica", False), ("wpn_ultra_meialua_runica", True)], "front")
    do_panel("hand_03_pistola_pulso_r_close.png", "avatar_m01", [("w1r_t1_pistola_pulso", False)], close_hand=("RightHand", False, 0.62))
    do_panel("hand_04_pistola_caracol_r_close.png", "avatar_m01", [("w1r_t1_pistola_caracol_acido", False)], close_hand=("RightHand", False, 0.62))
    do_panel("hand_05_pistolas_quanticas_l_close.png", "avatar_f01", [("w1r_t3_pistolas_quanticas", True)], close_hand=("LeftHand", True, 0.62))
    do_panel("hand_06_engenheiro_r_close.png", "avatar_m01", [("wpn_leg_engenheiro", False)], close_hand=("RightHand", False, 0.90))

    # Row 2: Rifles, bows, staves, fans, dagger
    do_panel("hand_07_rifle_lendario_r_close.png", "avatar_m01", [("wpn_t4_rifle_lendario", False)], close_hand=("RightHand", False, 0.92))
    do_panel("hand_08_arco_nebula_l_close.png", "avatar_f01", [("w2r_t5_arco_nebula_eterna", True)], close_hand=("LeftHand", True, 1.05))
    do_panel("hand_09_cajado_eter_r_3q.png", "avatar_m01", [("w2r_t2_cajado_eter", False)], "three_q_front")
    do_panel("hand_10_leques_eclipse_f01.png", "avatar_f01", [("wpn_ultra_leques_eclipse", False), ("wpn_ultra_leques_eclipse", True)], "front")
    do_panel("hand_11_adaga_obsidiana_r_close.png", "avatar_m01", [("w1m_t1_adaga_obsidiana", False)], close_hand=("RightHand", False, 0.68))
    do_panel("hand_12_katana_prisma_f01_close.png", "avatar_f01", [("w1m_t3_katana_prisma", False)], close_hand=("RightHand", False, 0.85))

    # Row 3: Shields (boss kargos, monolith, eq_t4_escudo_lendario), grimoire, orb, gauntlet
    do_panel("hand_13_boss_kargos_shield_l.png", "avatar_m01", [("boss_escudo_fornalha_kargos", True)], close_hand=("LeftForeArm", True, 1.15))
    do_panel("hand_14_monolito_shield_l.png", "vanguarda", [("esc_2m_t5_monolito_runico", True)], close_hand=("LeftForeArm", True, 1.25))
    do_panel("hand_15_kite_t4_shield_l.png", "avatar_f01", [("eq_t4_escudo_lendario", True)], close_hand=("LeftForeArm", True, 1.05))
    do_panel("hand_16_grimorio_r_close.png", "avatar_f01", [("w1r_t4_grimorio_singular", False)], close_hand=("RightHand", False, 0.72))
    do_panel("hand_17_orbe_safira_l_close.png", "avatar_m01", [("w1r_t2_orbe_safira", True)], close_hand=("LeftHand", True, 0.72))
    do_panel("hand_18_luva_lendaria_dual.png", "avatar_m01", [("wpn_t4_luva_lendaria", False), ("wpn_t4_luva_lendaria", True)], close_hand=("RightHand", False, 0.70))


# ---------------------------------------------------------------------------
# PIL contact sheet composer (run with system python3)
# ---------------------------------------------------------------------------


def compose_sheet(title: str, subtitle: str, cells: List[Tuple[str, str, str]], out_path: Path, cols: int = 6):
    from PIL import Image, ImageDraw, ImageFont

    font_path = "/usr/share/fonts/opentype/tlwg/Loma-Bold.otf"
    try:
        f_title = ImageFont.truetype(font_path, 28)
        f_sub = ImageFont.truetype(font_path, 16)
        f_cap = ImageFont.truetype(font_path, 14)
        f_tag = ImageFont.truetype(font_path, 12)
    except Exception:
        f_title = f_sub = f_cap = f_tag = ImageFont.load_default()

    cw, ch = 420, 460
    cap_h = 46
    pad = 10
    header_h = 84
    rows = (len(cells) + cols - 1) // cols
    W = pad + cols * (cw + pad)
    H = header_h + pad + rows * (ch + cap_h + pad)

    canvas = Image.new("RGB", (W, H), (14, 18, 26))
    draw = ImageDraw.Draw(canvas)
    draw.rectangle([0, 0, W, header_h], fill=(22, 30, 44))
    draw.rectangle([0, header_h - 3, W, header_h], fill=(56, 189, 248))
    draw.text((18, 14), title, fill=(242, 246, 255), font=f_title)
    draw.text((18, 52), subtitle, fill=(165, 195, 225), font=f_sub)

    for i, (fname, label, tag) in enumerate(cells):
        r, col = divmod(i, cols)
        x = pad + col * (cw + pad)
        y = header_h + pad + r * (ch + cap_h + pad)
        p = PANELS_DIR / fname
        if p.exists():
            im = Image.open(p).convert("RGB").resize((cw, ch), Image.Resampling.LANCZOS)
            canvas.paste(im, (x, y))
        else:
            draw.rectangle([x, y, x + cw, y + ch], fill=(40, 20, 24))
            draw.text((x + 12, y + ch // 2), f"MISSING: {fname}", fill=(255, 120, 120), font=f_cap)

        # Tag color
        t_low = tag.upper()
        if "BEFORE" in t_low:
            bcol = (180, 72, 58)
        elif "AFTER" in t_low:
            bcol = (40, 150, 102)
        else:
            bcol = (56, 118, 178)

        draw.rectangle([x, y + ch, x + cw, y + ch + cap_h], fill=(22, 28, 38))
        draw.rectangle([x, y + ch, x + cw, y + ch + 2], fill=bcol)
        draw.text((x + 8, y + ch + 6), label, fill=(238, 242, 248), font=f_cap)
        draw.text((x + 8, y + ch + 25), tag, fill=(185, 208, 232), font=f_tag)
        draw.rectangle([x, y, x + cw - 1, y + ch + cap_h - 1], outline=(52, 66, 88), width=1)

    out_path.parent.mkdir(parents=True, exist_ok=True)
    canvas.save(out_path)
    print(f"[COMPOSE] Saved {out_path} ({W}x{H})")


def compose_all():
    sweep_info = ""
    if SWEEP_JSON.exists():
        sw = json.loads(SWEEP_JSON.read_text(encoding="utf-8"))
        sweep_info = (
            f" | Sweep 84x48: hip={sw['hipPairs']} back={sw['backPairs']} "
            f"| analyticHip={sw['analyticHipClearanceMinMaxMm']}mm analyticBack={sw['analyticBackClearanceMinMaxMm']}mm"
        )

    hip_cells = [
        ("hip_01_before_meialua_3q.png", "Meia-Lua Dual (M01) 3/4", "BEFORE legacy Euler(-142,-16s,-12s)"),
        ("hip_02_after_meialua_back.png", "Meia-Lua Dual (M01) Back", "AFTER HipCurvedBlade 50°"),
        ("hip_03_after_meialua_side.png", "Meia-Lua Single (M01) Side-L", "AFTER flat-to-hip 10mm"),
        ("hip_04_before_dentemar_back.png", "Dente Marinho Dual (M01)", "BEFORE legacy flare"),
        ("hip_05_after_dentemar_back.png", "Dente Marinho Dual (M01)", "AFTER HipCurvedBlade 50°"),
        ("hip_06_after_dentemar_side.png", "Dente Marinho (M01) Side-L", "AFTER curve sweep back"),
        ("hip_07_kael_butterfly.png", "Kael Butterfly (Hero_Male)", "HipSword 52°"),
        ("hip_08_katana_prisma.png", "Katana Prisma (M01) Side-L", "HipCurvedBlade 50°"),
        ("hip_09_adaga_obsidiana.png", "Adaga Obsidiana (M01) 3/4", "HipDagger 54°"),
        ("hip_10_machadinha_mercurio.png", "Machadinha Merc. (M01) Side", "HipAxeOrMace 55°"),
        ("hip_11_maca_sino_vazio.png", "Maca Sino Vazio (M01) 3/4", "HipAxeOrMace 55°"),
        ("hip_12_leques_eclipse.png", "Leques Eclipse Dual (F01)", "HipFanOrWand 52°"),
        ("hip_13_pistola_pulso_side.png", "Pistola Pulso (M01) Side-L", "HipPistol 76°"),
        ("hip_14_pistolas_quanticas_dual_back.png", "Pistolas Quanticas Dual", "HipPistol L+R Back"),
        ("hip_15_pistolas_quanticas_side_l.png", "Pistola Quantica L (M01)", "Left-Hand Mirror Check Side-R"),
        ("hip_16_f01_meialua_3q.png", "Meia-Lua (Avatar_F01) 3/4", "Female bare hip 10mm"),
        ("hip_17_vanguarda_katana_back.png", "Katana (Class_04 Vanguarda)", "Heavy armored hip"),
        ("hip_18_vanguarda_meialua_side.png", "Meia-Lua (Vanguarda) Side", "Heavy armored tassets"),
    ]
    compose_sheet(
        "QA — HIP HOLSTER (Hips): BEFORE vs AFTER",
        f"Exact C# WeaponMountMetricsCatalog + CharacterWeaponAttachmentController in Blender Cycles{sweep_info}",
        hip_cells,
        ARTIFACTS_DIR / "qa_weapons_hip_holster_aaa.png",
    )

    back_cells = [
        ("back_01_void_gs_back.png", "Void Greatsword (M01) Back", "BackGreatswordHiltUp HILT UP"),
        ("back_02_void_gs_side.png", "Void Greatsword (M01) Side", "Back 12mm clearance"),
        ("back_03_espada2m_back.png", "Espada 2M (Hero_Male Kael)", "BackGreatswordHiltUp HILT UP"),
        ("back_04_espada_lira_back.png", "Espada Lira (Avatar_F01)", "BackGreatswordHiltUp HILT UP"),
        ("back_05_brasa_vulcanica_side.png", "Brasa Vulcanica (Vanguarda)", "Heavy armor back HILT UP"),
        ("back_06_mercenario_back.png", "Mercenario 2H (M01) Back", "BackGreatswordHiltUp HILT UP"),
        ("back_07_marreta_grav_back.png", "Marreta Gravidade (M01)", "ThinAxis=X flat rotate"),
        ("back_08_marreta_grav_side.png", "Marreta Gravidade Side", "Check ThinAxis=X Z-depth"),
        ("back_09_foice_ampulheta_back.png", "Foice Ampulheta (F01) Back", "ThinAxis=X flat rotate"),
        ("back_10_foice_ampulheta_side.png", "Foice Ampulheta (F01) Side", "Check ThinAxis=X Z-depth"),
        ("back_11_cajado_lendario_back.png", "Cajado Lendario (M01)", "BackPolearmOrHeavy 32°"),
        ("back_12_lanca_paladina_back.png", "Lanca Paladina (F01)", "BackPolearmOrHeavy 32°"),
        ("back_13_arco_nebula_back.png", "Arco Nebula (F01)", "BackBow 26°"),
        ("back_14_rifle_lendario_back.png", "Rifle Lendario (M01)", "BackRifle 32°"),
        ("back_15_boss_kargos_back.png", "Boss Kargos Shield (M01)", "BackShield 0.052m front=-Z"),
        ("back_16_boss_kargos_side.png", "Boss Kargos Shield Side", "Check back flush gap"),
        ("back_17_monolito_back.png", "Monolito Runico (Vanguarda)", "BackShield 0.128m 2H"),
        ("back_18_monolito_side.png", "Monolito Runico Side", "Check heavy pack gap"),
    ]
    compose_sheet(
        "QA — BACK HOLSTER (Spine2): Greatswords HILT UP, Polearms, Bows, Rifles, Shields",
        f"Exact C# WeaponMountMetricsCatalog.ComputeBackHolsterTransform in Blender Cycles{sweep_info}",
        back_cells,
        ARTIFACTS_DIR / "qa_weapons_back_holster_aaa.png",
    )

    inhand_cells = [
        ("hand_01_meialua_r_close.png", "Meia-Lua R (M01) Close", "Curved blade + 3D grip"),
        ("hand_02_meialua_dual_3q.png", "Meia-Lua Dual (M01) Front", "L+R hand pose"),
        ("hand_03_pistola_pulso_r_close.png", "Pistola Pulso R (M01)", "Reference firearm +180Y"),
        ("hand_04_pistola_caracol_r_close.png", "Pistola Caracol R (M01)", "Check hardcoded px/py/pz!"),
        ("hand_05_pistolas_quanticas_l_close.png", "Pistola Quantica L (F01)", "Mirrored L firearm check"),
        ("hand_06_engenheiro_r_close.png", "Engenheiro Gun R (M01)", "Inverted X 180Y fix check"),
        ("hand_07_rifle_lendario_r_close.png", "Rifle Lendario R (M01)", "Grip X=+0.034 override"),
        ("hand_08_arco_nebula_l_close.png", "Arco Nebula L (F01)", "Bow riser -82Z + 3D grip"),
        ("hand_09_cajado_eter_r_3q.png", "Cajado Eter R (M01) 3/4", "Staff palm center"),
        ("hand_10_leques_eclipse_f01.png", "Leques Eclipse Dual (F01)", "Bottom rivet 3D grip"),
        ("hand_11_adaga_obsidiana_r_close.png", "Adaga Obsidiana R (M01)", "Dagger 0.70 scale"),
        ("hand_12_katana_prisma_f01_close.png", "Katana Prisma R (F01)", "Female palm center"),
        ("hand_13_boss_kargos_shield_l.png", "Boss Kargos Shield (M01)", "LeftForeArm 0.052m"),
        ("hand_14_monolito_shield_l.png", "Monolito Shield (Vanguarda)", "LeftForeArm 0.128m"),
        ("hand_15_kite_t4_shield_l.png", "Kite T4 Shield (F01)", "front=+Z Ry180 Rz+112"),
        ("hand_16_grimorio_r_close.png", "Grimorio Singular R (F01)", "Floating relic above palm"),
        ("hand_17_orbe_safira_l_close.png", "Orbe Safira L (M01)", "Floating orb above palm"),
        ("hand_18_luva_lendaria_dual.png", "Luva Lendaria Dual (M01)", "Gauntlet Z=180 wrap"),
    ]
    compose_sheet(
        "QA — IN-HAND & FOREARM MOUNTS: All Weapon Families",
        "Exact C# InstantiateOnHandBoneCore + WeaponGripCalibration + WeaponHandOrientationRules in Blender Cycles",
        inhand_cells,
        ARTIFACTS_DIR / "qa_weapons_inhand_all_categories_aaa.png",
    )


def main():
    argv = sys.argv
    if "--" in argv:
        argv = argv[argv.index("--") + 1 :]
    else:
        argv = argv[1:]

    if "--sweep" in argv:
        run_sweep()
    elif "--render" in argv:
        target = argv[argv.index("--render") + 1] if len(argv) > argv.index("--render") + 1 else "all"
        if target in ("hip", "all"):
            render_hip_sheet()
        if target in ("back", "all"):
            render_back_sheet()
        if target in ("inhand", "all"):
            render_inhand_sheet()
    elif "--compose" in argv:
        compose_all()
    else:
        print("Specify --sweep, --render hip|back|inhand|all, or --compose all")


if __name__ == "__main__":
    main()
