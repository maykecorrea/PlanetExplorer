"""
Fase 2 Exotic (Whip / WarFans / Chakram) + Staff Apex 4-Hit Clips (Blender 4.0.2 + Mixamo_TPose_Avatar.fbx):
  Ends ALL Capoeira clone recycling on Whip, WarFans, and Chakram, plus adds Staff Apex 4 finisher!
  - Whip:    Snap1, Sweep2, Coil3, CrossLash4       (M/F = 8 clips)
  - WarFans: Flutter1, TwinFan2, Cyclone3, PetalCut4(M/F = 8 clips)
  - Chakram: Toss1, ArcSpin2, TwinRing3, OrbitCut4  (M/F = 8 clips)
  - Staff:   Apex4                                  (M/F = 2 clips)
"""
import os
import sys
from mathutils import Vector

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
if SCRIPT_DIR not in sys.path:
    sys.path.insert(0, SCRIPT_DIR)

from weapon_4hit_common import (
    GRIP_WEAPON, GRIP_FAN_HOLD, GRIP_OPEN_GUARD,
    landmarks, sample_keyframes, mirror_dict_for_female, export_clip_with_timing,
)


def _whip_snap1(ctx):
    ch = landmarks(ctx)["chest"]
    return [
        (0.00, {"hx": 0.0, "hy": 0.02, "hyaw": -24, "hdz": -0.05,
                "r_foot": Vector((-0.18, 0.22, 0.0)), "l_foot": Vector((0.20, -0.20, 0.0)),
                "spine": (6, 0, 14), "r_hand": Vector((-0.38, 0.04, ch + 0.14)), "l_hand": Vector((0.28, -0.14, ch - 0.06)),
                "r_dir": Vector((-0.42, -0.78, 0.44)), "l_dir": Vector((-0.18, -0.92, 0.28)),
                "r_elbow": Vector((-0.86, 0.40, 0.18)), "l_elbow": Vector((0.82, 0.36, -0.44))}),
        (0.38, {"hx": -0.04, "hy": -0.10, "hyaw": 28, "hdz": -0.07,
                "r_foot": Vector((-0.20, 0.24, 0.0)), "l_foot": Vector((0.20, -0.26, 0.0)),
                "spine": (12, -4, -22), "r_hand": Vector((0.18, -0.58, ch + 0.02)), "l_hand": Vector((0.36, 0.08, ch - 0.08)),
                "r_dir": Vector((0.38, -0.92, -0.06)), "l_dir": Vector((0.36, -0.82, -0.32)),
                "r_elbow": Vector((-0.72, 0.30, -0.62)), "l_elbow": Vector((0.88, 0.42, -0.24))}),
        (1.00, {"hx": 0.0, "hy": 0.02, "hyaw": -24, "hdz": -0.05,
                "r_foot": Vector((-0.18, 0.22, 0.0)), "l_foot": Vector((0.20, -0.20, 0.0)),
                "spine": (6, 0, 14), "r_hand": Vector((-0.38, 0.04, ch + 0.14)), "l_hand": Vector((0.28, -0.14, ch - 0.06)),
                "r_dir": Vector((-0.42, -0.78, 0.44)), "l_dir": Vector((-0.18, -0.92, 0.28)),
                "r_elbow": Vector((-0.86, 0.40, 0.18)), "l_elbow": Vector((0.82, 0.36, -0.44))}),
    ]


def _whip_sweep2(ctx):
    ch = landmarks(ctx)["chest"]
    return [
        (0.00, {"hx": 0.04, "hy": 0.0, "hyaw": 24, "hdz": -0.06,
                "r_foot": Vector((-0.18, 0.22, 0.0)), "l_foot": Vector((0.20, -0.20, 0.0)),
                "spine": (8, 2, -16), "r_hand": Vector((0.16, -0.24, ch - 0.12)), "l_hand": Vector((0.30, -0.06, ch - 0.04)),
                "r_dir": Vector((0.35, -0.92, -0.08)), "l_dir": Vector((0.20, -0.90, 0.22)),
                "r_elbow": Vector((-0.78, 0.42, -0.44)), "l_elbow": Vector((0.84, 0.40, -0.34))}),
        (0.42, {"hx": -0.06, "hy": -0.08, "hyaw": -48, "hroll": -5, "hdz": -0.09,
                "r_foot": Vector((-0.22, 0.22, 0.0)), "l_foot": Vector((0.20, -0.26, 0.0)),
                "spine": (10, -5, 34), "r_hand": Vector((-0.56, -0.26, ch - 0.02)), "l_hand": Vector((0.24, -0.24, ch + 0.04)),
                "r_dir": Vector((-0.78, -0.62, 0.04)), "l_dir": Vector((-0.24, -0.92, 0.18)),
                "r_elbow": Vector((-0.88, 0.34, -0.30)), "l_elbow": Vector((0.80, 0.40, -0.44))}),
        (1.00, {"hx": 0.04, "hy": 0.0, "hyaw": 24, "hdz": -0.06,
                "r_foot": Vector((-0.18, 0.22, 0.0)), "l_foot": Vector((0.20, -0.20, 0.0)),
                "spine": (8, 2, -16), "r_hand": Vector((0.16, -0.24, ch - 0.12)), "l_hand": Vector((0.30, -0.06, ch - 0.04)),
                "r_dir": Vector((0.35, -0.92, -0.08)), "l_dir": Vector((0.20, -0.90, 0.22)),
                "r_elbow": Vector((-0.78, 0.42, -0.44)), "l_elbow": Vector((0.84, 0.40, -0.34))}),
    ]


def _whip_coil3(ctx):
    ch = landmarks(ctx)["chest"]
    return [
        (0.00, {"hx": 0.0, "hy": 0.04, "hyaw": -30, "hdz": -0.06,
                "r_foot": Vector((-0.20, 0.22, 0.0)), "l_foot": Vector((0.20, -0.22, 0.0)),
                "spine": (6, 0, 18), "r_hand": Vector((-0.34, -0.10, ch + 0.10)), "l_hand": Vector((0.22, -0.22, ch + 0.04)),
                "r_dir": Vector((-0.22, -0.84, 0.48)), "l_dir": Vector((-0.18, -0.94, 0.20)),
                "r_elbow": Vector((-0.84, 0.36, 0.18)), "l_elbow": Vector((0.82, 0.38, -0.42))}),
        (0.32, {"hx": 0.04, "hy": 0.02, "hyaw": 12, "hdz": -0.04,
                "r_foot": Vector((-0.20, 0.20, 0.0)), "l_foot": Vector((0.20, -0.20, 0.0)),
                "spine": (-4, 3, -8), "r_hand": Vector((-0.10, -0.16, ch + 0.46)), "l_hand": Vector((0.28, -0.10, ch - 0.06)),
                "r_dir": Vector((0.22, -0.60, 0.76)), "l_dir": Vector((0.12, -0.92, -0.18)),
                "r_elbow": Vector((-0.78, 0.34, 0.52)), "l_elbow": Vector((0.84, 0.40, -0.36))}),
        (0.58, {"hx": -0.02, "hy": -0.14, "hyaw": -16, "hdz": -0.10,
                "r_foot": Vector((-0.20, 0.28, 0.0)), "l_foot": Vector((0.22, -0.30, 0.0)),
                "spine": (18, -2, 12), "r_hand": Vector((-0.16, -0.58, ch - 0.14)), "l_hand": Vector((0.28, -0.08, ch - 0.12)),
                "r_dir": Vector((-0.08, -0.94, -0.30)), "l_dir": Vector((0.18, -0.90, -0.26)),
                "r_elbow": Vector((-0.74, 0.32, -0.58)), "l_elbow": Vector((0.84, 0.42, -0.34))}),
        (1.00, {"hx": 0.0, "hy": 0.04, "hyaw": -30, "hdz": -0.06,
                "r_foot": Vector((-0.20, 0.22, 0.0)), "l_foot": Vector((0.20, -0.22, 0.0)),
                "spine": (6, 0, 18), "r_hand": Vector((-0.34, -0.10, ch + 0.10)), "l_hand": Vector((0.22, -0.22, ch + 0.04)),
                "r_dir": Vector((-0.22, -0.84, 0.48)), "l_dir": Vector((-0.18, -0.94, 0.20)),
                "r_elbow": Vector((-0.84, 0.36, 0.18)), "l_elbow": Vector((0.82, 0.38, -0.42))}),
    ]


def _whip_cross4(ctx):
    ch = landmarks(ctx)["chest"]
    return [
        (0.00, {"hx": 0.0, "hy": 0.06, "hyaw": -18, "hdz": -0.08,
                "r_foot": Vector((-0.20, 0.24, 0.0)), "l_foot": Vector((0.20, -0.24, 0.0)),
                "spine": (10, 0, 10), "r_hand": Vector((-0.44, 0.04, ch + 0.20)), "l_hand": Vector((0.44, 0.04, ch + 0.20)),
                "r_dir": Vector((-0.45, -0.70, 0.54)), "l_dir": Vector((0.45, -0.70, 0.54)),
                "r_elbow": Vector((-0.88, 0.38, 0.22)), "l_elbow": Vector((0.88, 0.38, 0.22))}),
        (0.46, {"hx": 0.0, "hy": -0.18, "hyaw": 0, "hdz": -0.14,
                "r_foot": Vector((-0.22, 0.30, 0.0)), "l_foot": Vector((0.22, -0.34, 0.0)),
                "spine": (24, 0, 0), "r_hand": Vector((0.20, -0.58, ch - 0.12)), "l_hand": Vector((-0.20, -0.58, ch - 0.12)),
                "r_dir": Vector((0.52, -0.82, -0.22)), "l_dir": Vector((-0.52, -0.82, -0.22)),
                "r_elbow": Vector((-0.76, 0.32, -0.56)), "l_elbow": Vector((0.76, 0.32, -0.56))}),
        (1.00, {"hx": 0.0, "hy": 0.06, "hyaw": -18, "hdz": -0.08,
                "r_foot": Vector((-0.20, 0.24, 0.0)), "l_foot": Vector((0.20, -0.24, 0.0)),
                "spine": (10, 0, 10), "r_hand": Vector((-0.44, 0.04, ch + 0.20)), "l_hand": Vector((0.44, 0.04, ch + 0.20)),
                "r_dir": Vector((-0.45, -0.70, 0.54)), "l_dir": Vector((0.45, -0.70, 0.54)),
                "r_elbow": Vector((-0.88, 0.38, 0.22)), "l_elbow": Vector((0.88, 0.38, 0.22))}),
    ]


def _fan_flutter1(ctx):
    ch = landmarks(ctx)["chest"]
    return [
        (0.00, {"hx": 0.0, "hy": 0.02, "hyaw": -26, "hdz": -0.04,
                "r_foot": Vector((-0.16, 0.20, 0.0)), "l_foot": Vector((0.18, -0.18, 0.0)),
                "spine": (4, 2, 16), "r_hand": Vector((-0.30, -0.16, ch + 0.02)), "l_hand": Vector((0.22, -0.24, ch - 0.06)),
                "r_dir": Vector((-0.24, -0.94, 0.20)), "l_dir": Vector((-0.22, -0.94, 0.14)),
                "r_elbow": Vector((-0.82, 0.42, -0.38)), "l_elbow": Vector((0.80, 0.40, -0.42))}),
        (0.40, {"hx": -0.04, "hy": -0.08, "hyaw": 24, "hroll": -3, "hdz": -0.06,
                "r_foot": Vector((-0.18, 0.22, 0.0)), "l_foot": Vector((0.18, -0.24, 0.0)),
                "spine": (8, -3, -18), "r_hand": Vector((0.16, -0.50, ch + 0.08)), "l_hand": Vector((0.36, -0.06, ch - 0.04)),
                "r_dir": Vector((0.46, -0.88, 0.08)), "l_dir": Vector((0.42, -0.88, 0.10)),
                "r_elbow": Vector((-0.76, 0.34, -0.54)), "l_elbow": Vector((0.86, 0.40, -0.28))}),
        (1.00, {"hx": 0.0, "hy": 0.02, "hyaw": -26, "hdz": -0.04,
                "r_foot": Vector((-0.16, 0.20, 0.0)), "l_foot": Vector((0.18, -0.18, 0.0)),
                "spine": (4, 2, 16), "r_hand": Vector((-0.30, -0.16, ch + 0.02)), "l_hand": Vector((0.22, -0.24, ch - 0.06)),
                "r_dir": Vector((-0.24, -0.94, 0.20)), "l_dir": Vector((-0.22, -0.94, 0.14)),
                "r_elbow": Vector((-0.82, 0.42, -0.38)), "l_elbow": Vector((0.80, 0.40, -0.42))}),
    ]


def _fan_twin2(ctx):
    ch = landmarks(ctx)["chest"]
    return [
        (0.00, {"hx": 0.0, "hy": 0.02, "hyaw": 24, "hdz": -0.05,
                "r_foot": Vector((-0.18, 0.20, 0.0)), "l_foot": Vector((0.18, -0.20, 0.0)),
                "spine": (6, -2, -14), "r_hand": Vector((-0.22, -0.24, ch - 0.06)), "l_hand": Vector((0.34, -0.10, ch + 0.04)),
                "r_dir": Vector((0.18, -0.94, 0.14)), "l_dir": Vector((0.30, -0.92, 0.20)),
                "r_elbow": Vector((-0.82, 0.40, -0.40)), "l_elbow": Vector((0.84, 0.40, -0.34))}),
        (0.42, {"hx": 0.05, "hy": -0.10, "hyaw": -28, "hroll": 4, "hdz": -0.07,
                "r_foot": Vector((-0.18, 0.22, 0.0)), "l_foot": Vector((0.20, -0.26, 0.0)),
                "spine": (10, 4, 22), "r_hand": Vector((-0.42, -0.18, ch + 0.02)), "l_hand": Vector((-0.14, -0.52, ch + 0.08)),
                "r_dir": Vector((-0.48, -0.84, 0.22)), "l_dir": Vector((-0.44, -0.88, 0.10)),
                "r_elbow": Vector((-0.86, 0.40, -0.28)), "l_elbow": Vector((0.72, 0.34, -0.60))}),
        (1.00, {"hx": 0.0, "hy": 0.02, "hyaw": 24, "hdz": -0.05,
                "r_foot": Vector((-0.18, 0.20, 0.0)), "l_foot": Vector((0.18, -0.20, 0.0)),
                "spine": (6, -2, -14), "r_hand": Vector((-0.22, -0.24, ch - 0.06)), "l_hand": Vector((0.34, -0.10, ch + 0.04)),
                "r_dir": Vector((0.18, -0.94, 0.14)), "l_dir": Vector((0.30, -0.92, 0.20)),
                "r_elbow": Vector((-0.82, 0.40, -0.40)), "l_elbow": Vector((0.84, 0.40, -0.34))}),
    ]


def _fan_cyclone3(ctx):
    ch = landmarks(ctx)["chest"]
    return [
        (0.00, {"hx": 0.0, "hy": 0.0, "hyaw": -32, "hdz": -0.06,
                "r_foot": Vector((-0.18, 0.22, 0.0)), "l_foot": Vector((0.18, -0.22, 0.0)),
                "spine": (8, 0, 22), "r_hand": Vector((-0.34, -0.24, ch - 0.04)), "l_hand": Vector((0.28, -0.20, ch - 0.08)),
                "r_dir": Vector((-0.55, -0.82, 0.08)), "l_dir": Vector((0.48, -0.86, 0.08)),
                "r_elbow": Vector((-0.86, 0.38, -0.32)), "l_elbow": Vector((0.86, 0.38, -0.32))}),
        (0.35, {"hx": 0.0, "hy": -0.08, "hyaw": 34, "hdz": -0.10,
                "r_foot": Vector((-0.18, 0.24, 0.0)), "l_foot": Vector((0.18, -0.26, 0.0)),
                "spine": (12, -4, -26), "r_hand": Vector((0.18, -0.50, ch - 0.02)), "l_hand": Vector((0.36, -0.16, ch - 0.06)),
                "r_dir": Vector((0.42, -0.90, 0.08)), "l_dir": Vector((0.54, -0.82, 0.08)),
                "r_elbow": Vector((-0.78, 0.36, -0.50)), "l_elbow": Vector((0.88, 0.38, -0.26))}),
        (0.68, {"hx": 0.0, "hy": -0.06, "hyaw": -38, "hdz": -0.08,
                "r_foot": Vector((-0.18, 0.22, 0.0)), "l_foot": Vector((0.18, -0.24, 0.0)),
                "spine": (10, 4, 28), "r_hand": Vector((-0.38, -0.18, ch - 0.06)), "l_hand": Vector((-0.16, -0.50, ch - 0.02)),
                "r_dir": Vector((-0.56, -0.82, 0.08)), "l_dir": Vector((-0.44, -0.88, 0.08)),
                "r_elbow": Vector((-0.88, 0.36, -0.28)), "l_elbow": Vector((0.76, 0.36, -0.52))}),
        (1.00, {"hx": 0.0, "hy": 0.0, "hyaw": -32, "hdz": -0.06,
                "r_foot": Vector((-0.18, 0.22, 0.0)), "l_foot": Vector((0.18, -0.22, 0.0)),
                "spine": (8, 0, 22), "r_hand": Vector((-0.34, -0.24, ch - 0.04)), "l_hand": Vector((0.28, -0.20, ch - 0.08)),
                "r_dir": Vector((-0.55, -0.82, 0.08)), "l_dir": Vector((0.48, -0.86, 0.08)),
                "r_elbow": Vector((-0.86, 0.38, -0.32)), "l_elbow": Vector((0.86, 0.38, -0.32))}),
    ]


def _fan_petal4(ctx):
    ch = landmarks(ctx)["chest"]
    return [
        (0.00, {"hx": 0.0, "hy": 0.04, "hyaw": 0, "hdz": -0.08,
                "r_foot": Vector((-0.18, 0.22, 0.0)), "l_foot": Vector((0.18, -0.22, 0.0)),
                "spine": (-4, 0, 0), "r_hand": Vector((-0.34, -0.08, ch + 0.28)), "l_hand": Vector((0.34, -0.08, ch + 0.28)),
                "r_dir": Vector((-0.48, -0.58, 0.65)), "l_dir": Vector((0.48, -0.58, 0.65)),
                "r_elbow": Vector((-0.88, 0.34, 0.28)), "l_elbow": Vector((0.88, 0.34, 0.28))}),
        (0.45, {"hx": 0.0, "hy": -0.18, "hyaw": 0, "hdz": -0.12,
                "r_foot": Vector((-0.20, 0.30, 0.0)), "l_foot": Vector((0.20, -0.34, 0.0)),
                "spine": (22, 0, 0), "r_hand": Vector((-0.12, -0.58, ch - 0.02)), "l_hand": Vector((0.12, -0.58, ch - 0.02)),
                "r_dir": Vector((0.18, -0.96, -0.14)), "l_dir": Vector((-0.18, -0.96, -0.14)),
                "r_elbow": Vector((-0.78, 0.32, -0.54)), "l_elbow": Vector((0.78, 0.32, -0.54))}),
        (1.00, {"hx": 0.0, "hy": 0.04, "hyaw": 0, "hdz": -0.08,
                "r_foot": Vector((-0.18, 0.22, 0.0)), "l_foot": Vector((0.18, -0.22, 0.0)),
                "spine": (-4, 0, 0), "r_hand": Vector((-0.34, -0.08, ch + 0.28)), "l_hand": Vector((0.34, -0.08, ch + 0.28)),
                "r_dir": Vector((-0.48, -0.58, 0.65)), "l_dir": Vector((0.48, -0.58, 0.65)),
                "r_elbow": Vector((-0.88, 0.34, 0.28)), "l_elbow": Vector((0.88, 0.34, 0.28))}),
    ]


def _chakram_toss1(ctx):
    ch = landmarks(ctx)["chest"]
    return [
        (0.00, {"hx": 0.0, "hy": 0.04, "hyaw": -38, "hdz": -0.06,
                "r_foot": Vector((-0.20, 0.24, 0.0)), "l_foot": Vector((0.20, -0.22, 0.0)),
                "spine": (6, 0, 24), "r_hand": Vector((-0.42, 0.14, ch + 0.06)), "l_hand": Vector((0.24, -0.24, ch)),
                "r_dir": Vector((-0.55, -0.78, 0.22)), "l_dir": Vector((-0.18, -0.94, 0.14)),
                "r_elbow": Vector((-0.86, 0.42, -0.22)), "l_elbow": Vector((0.82, 0.38, -0.42))}),
        (0.42, {"hx": -0.04, "hy": -0.10, "hyaw": 34, "hdz": -0.08,
                "r_foot": Vector((-0.20, 0.24, 0.0)), "l_foot": Vector((0.22, -0.28, 0.0)),
                "spine": (12, -3, -24), "r_hand": Vector((0.12, -0.60, ch + 0.04)), "l_hand": Vector((0.36, 0.08, ch - 0.08)),
                "r_dir": Vector((0.18, -0.98, 0.04)), "l_dir": Vector((0.32, -0.84, -0.30)),
                "r_elbow": Vector((-0.68, 0.28, -0.66)), "l_elbow": Vector((0.86, 0.42, -0.28))}),
        (1.00, {"hx": 0.0, "hy": 0.04, "hyaw": -38, "hdz": -0.06,
                "r_foot": Vector((-0.20, 0.24, 0.0)), "l_foot": Vector((0.20, -0.22, 0.0)),
                "spine": (6, 0, 24), "r_hand": Vector((-0.42, 0.14, ch + 0.06)), "l_hand": Vector((0.24, -0.24, ch)),
                "r_dir": Vector((-0.55, -0.78, 0.22)), "l_dir": Vector((-0.18, -0.94, 0.14)),
                "r_elbow": Vector((-0.86, 0.42, -0.22)), "l_elbow": Vector((0.82, 0.38, -0.42))}),
    ]


def _chakram_arc2(ctx):
    ch = landmarks(ctx)["chest"]
    return [
        (0.00, {"hx": 0.0, "hy": 0.04, "hyaw": 34, "hdz": -0.06,
                "r_foot": Vector((-0.20, 0.22, 0.0)), "l_foot": Vector((0.20, -0.22, 0.0)),
                "spine": (6, 0, -22), "r_hand": Vector((-0.24, -0.24, ch)), "l_hand": Vector((0.42, 0.14, ch + 0.06)),
                "r_dir": Vector((0.18, -0.94, 0.14)), "l_dir": Vector((0.55, -0.78, 0.22)),
                "r_elbow": Vector((-0.82, 0.38, -0.42)), "l_elbow": Vector((0.86, 0.42, -0.22))}),
        (0.42, {"hx": 0.04, "hy": -0.10, "hyaw": -34, "hdz": -0.08,
                "r_foot": Vector((-0.22, 0.26, 0.0)), "l_foot": Vector((0.20, -0.26, 0.0)),
                "spine": (12, 3, 24), "r_hand": Vector((-0.36, 0.08, ch - 0.08)), "l_hand": Vector((-0.12, -0.60, ch + 0.04)),
                "r_dir": Vector((-0.32, -0.84, -0.30)), "l_dir": Vector((-0.18, -0.98, 0.04)),
                "r_elbow": Vector((-0.86, 0.42, -0.28)), "l_elbow": Vector((0.68, 0.28, -0.66))}),
        (1.00, {"hx": 0.0, "hy": 0.04, "hyaw": 34, "hdz": -0.06,
                "r_foot": Vector((-0.20, 0.22, 0.0)), "l_foot": Vector((0.20, -0.22, 0.0)),
                "spine": (6, 0, -22), "r_hand": Vector((-0.24, -0.24, ch)), "l_hand": Vector((0.42, 0.14, ch + 0.06)),
                "r_dir": Vector((0.18, -0.94, 0.14)), "l_dir": Vector((0.55, -0.78, 0.22)),
                "r_elbow": Vector((-0.82, 0.38, -0.42)), "l_elbow": Vector((0.86, 0.42, -0.22))}),
    ]


def _chakram_twin3(ctx):
    ch = landmarks(ctx)["chest"]
    return [
        (0.00, {"hx": 0.0, "hy": 0.06, "hyaw": 0, "hdz": -0.08,
                "r_foot": Vector((-0.20, 0.22, 0.0)), "l_foot": Vector((0.20, -0.22, 0.0)),
                "spine": (10, 0, 0), "r_hand": Vector((-0.48, 0.06, ch - 0.02)), "l_hand": Vector((0.48, 0.06, ch - 0.02)),
                "r_dir": Vector((-0.68, -0.70, 0.16)), "l_dir": Vector((0.68, -0.70, 0.16)),
                "r_elbow": Vector((-0.88, 0.36, -0.28)), "l_elbow": Vector((0.88, 0.36, -0.28))}),
        (0.44, {"hx": 0.0, "hy": -0.14, "hyaw": 0, "hdz": -0.10,
                "r_foot": Vector((-0.20, 0.28, 0.0)), "l_foot": Vector((0.20, -0.32, 0.0)),
                "spine": (20, 0, 0), "r_hand": Vector((-0.14, -0.60, ch + 0.08)), "l_hand": Vector((0.14, -0.60, ch + 0.08)),
                "r_dir": Vector((0.06, -0.99, 0.04)), "l_dir": Vector((-0.06, -0.99, 0.04)),
                "r_elbow": Vector((-0.72, 0.28, -0.64)), "l_elbow": Vector((0.72, 0.28, -0.64))}),
        (1.00, {"hx": 0.0, "hy": 0.06, "hyaw": 0, "hdz": -0.08,
                "r_foot": Vector((-0.20, 0.22, 0.0)), "l_foot": Vector((0.20, -0.22, 0.0)),
                "spine": (10, 0, 0), "r_hand": Vector((-0.48, 0.06, ch - 0.02)), "l_hand": Vector((0.48, 0.06, ch - 0.02)),
                "r_dir": Vector((-0.68, -0.70, 0.16)), "l_dir": Vector((0.68, -0.70, 0.16)),
                "r_elbow": Vector((-0.88, 0.36, -0.28)), "l_elbow": Vector((0.88, 0.36, -0.28))}),
    ]


def _chakram_orbit4(ctx):
    ch = landmarks(ctx)["chest"]
    return [
        (0.00, {"hx": 0.0, "hy": 0.02, "hyaw": 0, "hdz": -0.08,
                "r_foot": Vector((-0.20, 0.22, 0.0)), "l_foot": Vector((0.20, -0.22, 0.0)),
                "spine": (6, 0, 0), "r_hand": Vector((-0.36, -0.20, ch - 0.02)), "l_hand": Vector((0.36, -0.20, ch - 0.02)),
                "r_dir": Vector((-0.62, -0.78, 0.06)), "l_dir": Vector((0.62, -0.78, 0.06)),
                "r_elbow": Vector((-0.84, 0.38, -0.34)), "l_elbow": Vector((0.84, 0.38, -0.34))}),
        (0.32, {"hx": -0.04, "hy": -0.06, "hyaw": -34, "hroll": -3, "hdz": 0.04,
                "r_foot": Vector((-0.18, 0.18, 0.08)), "l_foot": Vector((0.20, -0.24, 0.10)),
                "spine": (10, -4, 24), "r_hand": Vector((-0.40, -0.22, ch - 0.06)), "l_hand": Vector((-0.12, -0.50, ch - 0.02)),
                "r_dir": Vector((-0.60, -0.79, 0.08)), "l_dir": Vector((-0.34, -0.94, 0.06)),
                "r_elbow": Vector((-0.86, 0.36, -0.30)), "l_elbow": Vector((0.76, 0.36, -0.50))}),
        (0.64, {"hx": 0.04, "hy": -0.12, "hyaw": 34, "hroll": 3, "hdz": -0.10,
                "r_foot": Vector((-0.20, 0.26, 0.0)), "l_foot": Vector((0.20, -0.28, 0.0)),
                "spine": (14, 4, -24), "r_hand": Vector((0.14, -0.52, ch + 0.02)), "l_hand": Vector((0.38, -0.20, ch - 0.06)),
                "r_dir": Vector((0.32, -0.94, 0.04)), "l_dir": Vector((0.58, -0.80, 0.06)),
                "r_elbow": Vector((-0.76, 0.34, -0.52)), "l_elbow": Vector((0.86, 0.36, -0.30))}),
        (1.00, {"hx": 0.0, "hy": 0.02, "hyaw": 0, "hdz": -0.08,
                "r_foot": Vector((-0.20, 0.22, 0.0)), "l_foot": Vector((0.20, -0.22, 0.0)),
                "spine": (6, 0, 0), "r_hand": Vector((-0.36, -0.20, ch - 0.02)), "l_hand": Vector((0.36, -0.20, ch - 0.02)),
                "r_dir": Vector((-0.62, -0.78, 0.06)), "l_dir": Vector((0.62, -0.78, 0.06)),
                "r_elbow": Vector((-0.84, 0.38, -0.34)), "l_elbow": Vector((0.84, 0.38, -0.34))}),
    ]


def _staff_apex4(ctx):
    ch = landmarks(ctx)["chest"]
    return [
        (0.00, {"hx": 0.0, "hy": 0.04, "hyaw": -18, "hdz": -0.06,
                "r_foot": Vector((-0.20, 0.24, 0.0)), "l_foot": Vector((0.20, -0.22, 0.0)),
                "spine": (6, 0, 12), "r_hand": Vector((-0.28, -0.22, ch + 0.06)), "l_hand": Vector((0.24, -0.26, ch - 0.02)),
                "r_dir": Vector((0.0, -0.94, 0.32)), "l_dir": Vector((-0.20, -0.96, 0.14)),
                "r_elbow": Vector((-0.80, 0.42, -0.40)), "l_elbow": Vector((0.82, 0.38, -0.42))}),
        (0.32, {"hx": 0.0, "hy": 0.06, "hyaw": 0, "hpitch": -8, "hdz": 0.0,
                "r_foot": Vector((-0.20, 0.20, 0.0)), "l_foot": Vector((0.20, -0.20, 0.0)),
                "spine": (-14, 0, 0), "r_hand": Vector((-0.20, -0.14, ch + 0.46)), "l_hand": Vector((0.20, -0.14, ch + 0.44)),
                "r_dir": Vector((0.0, -0.26, 0.96)), "l_dir": Vector((0.0, -0.34, 0.94)),
                "r_elbow": Vector((-0.78, 0.30, 0.54)), "l_elbow": Vector((0.78, 0.30, 0.54))}),
        (0.56, {"hx": 0.0, "hy": -0.16, "hyaw": 0, "hpitch": 8, "hdz": -0.14,
                "r_foot": Vector((-0.22, 0.30, 0.0)), "l_foot": Vector((0.22, -0.32, 0.0)),
                "spine": (22, 0, 0), "r_hand": Vector((-0.16, -0.58, ch + 0.02)), "l_hand": Vector((0.18, -0.52, ch + 0.04)),
                "r_dir": Vector((0.0, -0.98, -0.12)), "l_dir": Vector((-0.12, -0.98, -0.10)),
                "r_elbow": Vector((-0.76, 0.30, -0.56)), "l_elbow": Vector((0.76, 0.30, -0.56))}),
        (1.00, {"hx": 0.0, "hy": 0.04, "hyaw": -18, "hdz": -0.06,
                "r_foot": Vector((-0.20, 0.24, 0.0)), "l_foot": Vector((0.20, -0.22, 0.0)),
                "spine": (6, 0, 12), "r_hand": Vector((-0.28, -0.22, ch + 0.06)), "l_hand": Vector((0.24, -0.26, ch - 0.02)),
                "r_dir": Vector((0.0, -0.94, 0.32)), "l_dir": Vector((-0.20, -0.96, 0.14)),
                "r_elbow": Vector((-0.80, 0.42, -0.40)), "l_elbow": Vector((0.82, 0.38, -0.42))}),
    ]


def main():
    specs = [
        # Whip (ends Capoeira reuse)
        ("WeaponAnim_Whip_Snap1", 30, _whip_snap1, "RightHand", GRIP_WEAPON, GRIP_OPEN_GUARD),
        ("WeaponAnim_Whip_Sweep2", 32, _whip_sweep2, "RightHand", GRIP_WEAPON, GRIP_OPEN_GUARD),
        ("WeaponAnim_Whip_Coil3", 34, _whip_coil3, "RightHand", GRIP_WEAPON, GRIP_OPEN_GUARD),
        ("WeaponAnim_Whip_CrossLash4", 36, _whip_cross4, "RightHand", GRIP_WEAPON, GRIP_WEAPON),
        # WarFans (ends Capoeira reuse)
        ("WeaponAnim_WarFans_Flutter1", 28, _fan_flutter1, "RightHand", GRIP_FAN_HOLD, GRIP_FAN_HOLD),
        ("WeaponAnim_WarFans_TwinFan2", 30, _fan_twin2, "LeftHand", GRIP_FAN_HOLD, GRIP_FAN_HOLD),
        ("WeaponAnim_WarFans_Cyclone3", 36, _fan_cyclone3, "RightHand", GRIP_FAN_HOLD, GRIP_FAN_HOLD),
        ("WeaponAnim_WarFans_PetalCut4", 34, _fan_petal4, "RightHand", GRIP_FAN_HOLD, GRIP_FAN_HOLD),
        # Chakram (ends Capoeira reuse)
        ("WeaponAnim_Chakram_Toss1", 30, _chakram_toss1, "RightHand", GRIP_WEAPON, GRIP_WEAPON),
        ("WeaponAnim_Chakram_ArcSpin2", 30, _chakram_arc2, "LeftHand", GRIP_WEAPON, GRIP_WEAPON),
        ("WeaponAnim_Chakram_TwinRing3", 32, _chakram_twin3, "RightHand", GRIP_WEAPON, GRIP_WEAPON),
        ("WeaponAnim_Chakram_OrbitCut4", 38, _chakram_orbit4, "RightHand", GRIP_WEAPON, GRIP_WEAPON),
        # Staff Apex 4
        ("WeaponAnim_Staff_Apex4", 38, _staff_apex4, "RightHand", GRIP_WEAPON, GRIP_OPEN_GUARD),
    ]
    for base, nf, kfn, limb, rg, lg in specs:
        export_clip_with_timing(
            base + "_M", nf, lambda t, ctx, f=kfn: sample_keyframes(t, f(ctx)),
            limb=limb, r_grip=rg, l_grip=lg,
        )
        export_clip_with_timing(
            base + "_F", nf, lambda t, ctx, f=kfn: mirror_dict_for_female(sample_keyframes(t, f(ctx)), 1.12, 0.02),
            limb=limb, r_grip=rg, l_grip=lg,
        )


if __name__ == "__main__":
    main()
