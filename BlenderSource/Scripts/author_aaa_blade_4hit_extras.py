"""
Fase 2 Blade Exclusive 4-Hit Clips (Blender 4.0.2 + Mixamo_TPose_Avatar.fbx):
  - WeaponAnim_Dagger_CrossFinisher4_{M,F}     (34f — leaping X-cross dual slash)
  - WeaponAnim_HiddenBlade_Flick1_{M,F}        (28f — razor wrist-blade snap opener)
  - WeaponAnim_HiddenBlade_Sidestep2_{M,F}     (30f — evasive lateral cut)
  - WeaponAnim_HiddenBlade_Assassinate4_{M,F}  (36f — deep twin-wrist lunge execute)
  - WeaponAnim_Rapier_FlurryStab3_{M,F}        (32f — rapid triple fencing remise)
  - WeaponAnim_Rapier_LungeRiposte4_{M,F}      (36f — full Olympic lunge finale)
"""
import os
import sys
from mathutils import Vector

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
if SCRIPT_DIR not in sys.path:
    sys.path.insert(0, SCRIPT_DIR)

from weapon_4hit_common import (
    GRIP_WEAPON, GRIP_OPEN_GUARD,
    landmarks, sample_keyframes, mirror_dict_for_female, export_clip_with_timing,
)


def dagger_cross_kfs(ctx):
    lm = landmarks(ctx)
    ch = lm["chest"]
    return [
        (0.00, {"hx": 0.0, "hy": 0.04, "hyaw": -22, "hdz": -0.06,
                "r_foot": Vector((-0.18, 0.22, 0.0)), "l_foot": Vector((0.20, -0.20, 0.0)),
                "spine": (10, 0, 14), "r_hand": Vector((-0.26, -0.14, ch - 0.14)), "l_hand": Vector((0.26, -0.16, ch - 0.12)),
                "r_dir": Vector((0.08, -0.96, 0.18)), "l_dir": Vector((-0.08, -0.96, 0.18)),
                "r_elbow": Vector((-0.82, 0.45, -0.35)), "l_elbow": Vector((0.82, 0.45, -0.35))}),
        (0.28, {"hx": 0.0, "hy": 0.08, "hyaw": 0, "hdz": -0.12,
                "r_foot": Vector((-0.22, 0.18, 0.0)), "l_foot": Vector((0.22, -0.24, 0.0)),
                "spine": (16, 0, 0), "r_hand": Vector((-0.46, -0.02, ch + 0.18)), "l_hand": Vector((0.46, -0.02, ch + 0.18)),
                "r_dir": Vector((-0.45, -0.60, 0.65)), "l_dir": Vector((0.45, -0.60, 0.65)),
                "r_elbow": Vector((-0.86, 0.42, 0.22)), "l_elbow": Vector((0.86, 0.42, 0.22))}),
        (0.52, {"hx": 0.0, "hy": -0.18, "hyaw": 0, "hdz": -0.10,
                "r_foot": Vector((-0.20, 0.28, 0.0)), "l_foot": Vector((0.22, -0.34, 0.0)),
                "spine": (24, 0, 0), "r_hand": Vector((0.18, -0.54, ch - 0.14)), "l_hand": Vector((-0.18, -0.54, ch - 0.14)),
                "r_dir": Vector((0.55, -0.78, -0.28)), "l_dir": Vector((-0.55, -0.78, -0.28)),
                "r_elbow": Vector((-0.78, 0.35, -0.50)), "l_elbow": Vector((0.78, 0.35, -0.50))}),
        (0.76, {"hx": 0.0, "hy": -0.08, "hyaw": -16, "hdz": -0.08,
                "r_foot": Vector((-0.19, 0.24, 0.0)), "l_foot": Vector((0.20, -0.26, 0.0)),
                "spine": (14, 0, 8), "r_hand": Vector((-0.34, -0.30, ch - 0.12)), "l_hand": Vector((0.34, -0.28, ch - 0.10)),
                "r_dir": Vector((-0.25, -0.92, -0.18)), "l_dir": Vector((0.25, -0.92, -0.18)),
                "r_elbow": Vector((-0.84, 0.42, -0.34)), "l_elbow": Vector((0.84, 0.42, -0.34))}),
        (1.00, {"hx": 0.0, "hy": 0.04, "hyaw": -22, "hdz": -0.06,
                "r_foot": Vector((-0.18, 0.22, 0.0)), "l_foot": Vector((0.20, -0.20, 0.0)),
                "spine": (10, 0, 14), "r_hand": Vector((-0.26, -0.14, ch - 0.14)), "l_hand": Vector((0.26, -0.16, ch - 0.12)),
                "r_dir": Vector((0.08, -0.96, 0.18)), "l_dir": Vector((-0.08, -0.96, 0.18)),
                "r_elbow": Vector((-0.82, 0.45, -0.35)), "l_elbow": Vector((0.82, 0.45, -0.35))}),
    ]


def hb_flick1_kfs(ctx):
    lm = landmarks(ctx)
    ch = lm["chest"]
    return [
        (0.00, {"hx": 0.0, "hy": 0.02, "hyaw": -28, "hdz": -0.06,
                "r_foot": Vector((-0.18, 0.20, 0.0)), "l_foot": Vector((0.20, -0.22, 0.0)),
                "spine": (10, 0, 16), "r_hand": Vector((-0.22, 0.04, ch - 0.14)), "l_hand": Vector((0.22, -0.24, ch - 0.08)),
                "r_dir": Vector((0.12, -0.92, -0.32)), "l_dir": Vector((-0.22, -0.94, 0.12)),
                "r_elbow": Vector((-0.78, 0.55, -0.28)), "l_elbow": Vector((0.82, 0.35, -0.45))}),
        (0.32, {"hx": -0.04, "hy": -0.10, "hyaw": 24, "hdz": -0.08,
                "r_foot": Vector((-0.20, 0.18, 0.0)), "l_foot": Vector((0.22, -0.30, 0.0)),
                "spine": (14, -4, -18), "r_hand": Vector((0.14, -0.56, ch + 0.04)), "l_hand": Vector((0.30, -0.06, ch - 0.14)),
                "r_dir": Vector((0.32, -0.94, 0.06)), "l_dir": Vector((0.18, -0.88, -0.34)),
                "r_elbow": Vector((-0.74, 0.32, -0.58)), "l_elbow": Vector((0.86, 0.44, -0.26))}),
        (0.62, {"hx": -0.02, "hy": -0.02, "hyaw": 6, "hdz": -0.07,
                "r_foot": Vector((-0.19, 0.20, 0.0)), "l_foot": Vector((0.21, -0.24, 0.0)),
                "spine": (12, 0, -4), "r_hand": Vector((-0.18, -0.34, ch - 0.06)), "l_hand": Vector((0.24, -0.16, ch - 0.10)),
                "r_dir": Vector((0.10, -0.98, 0.08)), "l_dir": Vector((-0.14, -0.92, 0.10)),
                "r_elbow": Vector((-0.80, 0.42, -0.42)), "l_elbow": Vector((0.82, 0.40, -0.40))}),
        (1.00, {"hx": 0.0, "hy": 0.02, "hyaw": -28, "hdz": -0.06,
                "r_foot": Vector((-0.18, 0.20, 0.0)), "l_foot": Vector((0.20, -0.22, 0.0)),
                "spine": (10, 0, 16), "r_hand": Vector((-0.22, 0.04, ch - 0.14)), "l_hand": Vector((0.22, -0.24, ch - 0.08)),
                "r_dir": Vector((0.12, -0.92, -0.32)), "l_dir": Vector((-0.22, -0.94, 0.12)),
                "r_elbow": Vector((-0.78, 0.55, -0.28)), "l_elbow": Vector((0.82, 0.35, -0.45))}),
    ]


def hb_sidestep2_kfs(ctx):
    lm = landmarks(ctx)
    ch = lm["chest"]
    return [
        (0.00, {"hx": 0.0, "hy": 0.0, "hyaw": 20, "hdz": -0.07,
                "r_foot": Vector((-0.18, 0.18, 0.0)), "l_foot": Vector((0.20, -0.22, 0.0)),
                "spine": (10, 2, -12), "r_hand": Vector((-0.26, -0.18, ch - 0.10)), "l_hand": Vector((0.20, 0.02, ch - 0.14)),
                "r_dir": Vector((0.10, -0.96, 0.08)), "l_dir": Vector((-0.12, -0.94, -0.24)),
                "r_elbow": Vector((-0.82, 0.42, -0.38)), "l_elbow": Vector((0.78, 0.54, -0.30))}),
        (0.38, {"hx": 0.16, "hy": -0.08, "hyaw": -38, "hroll": 8, "hdz": -0.10,
                "r_foot": Vector((-0.12, 0.18, 0.0)), "l_foot": Vector((0.34, -0.24, 0.0)),
                "spine": (12, 6, 26), "r_hand": Vector((-0.18, -0.20, ch - 0.10)), "l_hand": Vector((-0.14, -0.54, ch + 0.02)),
                "r_dir": Vector((-0.14, -0.94, -0.16)), "l_dir": Vector((-0.42, -0.90, 0.04)),
                "r_elbow": Vector((-0.86, 0.42, -0.28)), "l_elbow": Vector((0.70, 0.30, -0.64))}),
        (0.68, {"hx": 0.08, "hy": -0.02, "hyaw": -16, "hroll": 2, "hdz": -0.08,
                "r_foot": Vector((-0.16, 0.18, 0.0)), "l_foot": Vector((0.26, -0.22, 0.0)),
                "spine": (10, 2, 10), "r_hand": Vector((-0.24, -0.20, ch - 0.08)), "l_hand": Vector((0.18, -0.34, ch - 0.06)),
                "r_dir": Vector((0.05, -0.98, 0.06)), "l_dir": Vector((-0.10, -0.98, 0.05)),
                "r_elbow": Vector((-0.82, 0.42, -0.38)), "l_elbow": Vector((0.80, 0.42, -0.42))}),
        (1.00, {"hx": 0.0, "hy": 0.0, "hyaw": 20, "hdz": -0.07,
                "r_foot": Vector((-0.18, 0.18, 0.0)), "l_foot": Vector((0.20, -0.22, 0.0)),
                "spine": (10, 2, -12), "r_hand": Vector((-0.26, -0.18, ch - 0.10)), "l_hand": Vector((0.20, 0.02, ch - 0.14)),
                "r_dir": Vector((0.10, -0.96, 0.08)), "l_dir": Vector((-0.12, -0.94, -0.24)),
                "r_elbow": Vector((-0.82, 0.42, -0.38)), "l_elbow": Vector((0.78, 0.54, -0.30))}),
    ]


def hb_assassinate4_kfs(ctx):
    lm = landmarks(ctx)
    ch = lm["chest"]
    return [
        (0.00, {"hx": 0.0, "hy": 0.08, "hyaw": -12, "hdz": -0.10,
                "r_foot": Vector((-0.20, 0.24, 0.0)), "l_foot": Vector((0.20, -0.20, 0.0)),
                "spine": (18, 0, 8), "r_hand": Vector((-0.28, 0.06, ch - 0.16)), "l_hand": Vector((0.28, 0.06, ch - 0.16)),
                "r_dir": Vector((0.10, -0.96, -0.18)), "l_dir": Vector((-0.10, -0.96, -0.18)),
                "r_elbow": Vector((-0.80, 0.56, -0.20)), "l_elbow": Vector((0.80, 0.56, -0.20))}),
        (0.42, {"hx": 0.0, "hy": -0.22, "hyaw": 0, "hdz": -0.14,
                "r_foot": Vector((-0.18, 0.32, 0.0)), "l_foot": Vector((0.18, -0.38, 0.0)),
                "spine": (26, 0, 0), "r_hand": Vector((-0.08, -0.58, ch - 0.04)), "l_hand": Vector((0.08, -0.58, ch - 0.04)),
                "r_dir": Vector((0.08, -0.99, 0.04)), "l_dir": Vector((-0.08, -0.99, 0.04)),
                "r_elbow": Vector((-0.72, 0.28, -0.62)), "l_elbow": Vector((0.72, 0.28, -0.62))}),
        (0.68, {"hx": 0.0, "hy": -0.12, "hyaw": 0, "hdz": -0.10,
                "r_foot": Vector((-0.19, 0.28, 0.0)), "l_foot": Vector((0.19, -0.30, 0.0)),
                "spine": (16, 0, 0), "r_hand": Vector((-0.34, -0.30, ch + 0.02)), "l_hand": Vector((0.34, -0.30, ch + 0.02)),
                "r_dir": Vector((-0.42, -0.88, 0.08)), "l_dir": Vector((0.42, -0.88, 0.08)),
                "r_elbow": Vector((-0.86, 0.38, -0.34)), "l_elbow": Vector((0.86, 0.38, -0.34))}),
        (1.00, {"hx": 0.0, "hy": 0.08, "hyaw": -12, "hdz": -0.10,
                "r_foot": Vector((-0.20, 0.24, 0.0)), "l_foot": Vector((0.20, -0.20, 0.0)),
                "spine": (18, 0, 8), "r_hand": Vector((-0.28, 0.06, ch - 0.16)), "l_hand": Vector((0.28, 0.06, ch - 0.16)),
                "r_dir": Vector((0.10, -0.96, -0.18)), "l_dir": Vector((-0.10, -0.96, -0.18)),
                "r_elbow": Vector((-0.80, 0.56, -0.20)), "l_elbow": Vector((0.80, 0.56, -0.20))}),
    ]


def rapier_flurry3_kfs(ctx):
    lm = landmarks(ctx)
    ch = lm["chest"]
    return [
        (0.00, {"hx": 0.02, "hy": 0.0, "hyaw": -24, "hdz": -0.05,
                "r_foot": Vector((-0.18, 0.20, 0.0)), "l_foot": Vector((0.18, -0.22, 0.0)),
                "spine": (5, 0, 16), "neck_y": -10, "head_y": -14,
                "r_hand": Vector((-0.18, -0.28, ch + 0.02)), "l_hand": Vector((0.30, -0.08, ch - 0.16)),
                "r_dir": Vector((0.0, -0.99, 0.06)), "l_dir": Vector((0.22, -0.18, -0.96)),
                "r_elbow": Vector((-0.68, 0.44, -0.58)), "l_elbow": Vector((0.30, 0.20, -0.93))}),
        (0.24, {"hx": 0.02, "hy": -0.06, "hyaw": -20, "hdz": -0.07,
                "r_foot": Vector((-0.18, 0.20, 0.0)), "l_foot": Vector((0.18, -0.24, 0.0)),
                "spine": (10, -3, 14), "neck_y": -8, "head_y": -14,
                "r_hand": Vector((-0.08, -0.58, ch + 0.06)), "l_hand": Vector((0.32, -0.02, ch - 0.20)),
                "r_dir": Vector((0.0, -1.0, 0.02)), "l_dir": Vector((0.24, -0.12, -0.96)),
                "r_elbow": Vector((-0.62, 0.30, -0.72)), "l_elbow": Vector((0.32, 0.22, -0.92))}),
        (0.42, {"hx": 0.02, "hy": 0.0, "hyaw": -26, "hdz": -0.05,
                "r_foot": Vector((-0.18, 0.20, 0.0)), "l_foot": Vector((0.18, -0.22, 0.0)),
                "spine": (6, 2, 18), "neck_y": -10, "head_y": -14,
                "r_hand": Vector((-0.24, -0.26, ch - 0.04)), "l_hand": Vector((0.30, -0.06, ch - 0.16)),
                "r_dir": Vector((0.06, -0.99, 0.08)), "l_dir": Vector((0.22, -0.16, -0.96)),
                "r_elbow": Vector((-0.72, 0.44, -0.52)), "l_elbow": Vector((0.30, 0.20, -0.93))}),
        (0.58, {"hx": 0.02, "hy": -0.08, "hyaw": -18, "hdz": -0.08,
                "r_foot": Vector((-0.18, 0.20, 0.0)), "l_foot": Vector((0.18, -0.26, 0.0)),
                "spine": (12, -4, 12), "neck_y": -8, "head_y": -12,
                "r_hand": Vector((-0.04, -0.62, ch + 0.12)), "l_hand": Vector((0.32, 0.00, ch - 0.20)),
                "r_dir": Vector((0.0, -1.0, 0.04)), "l_dir": Vector((0.24, -0.10, -0.96)),
                "r_elbow": Vector((-0.58, 0.26, -0.76)), "l_elbow": Vector((0.32, 0.22, -0.92))}),
        (1.00, {"hx": 0.02, "hy": 0.0, "hyaw": -24, "hdz": -0.05,
                "r_foot": Vector((-0.18, 0.20, 0.0)), "l_foot": Vector((0.18, -0.22, 0.0)),
                "spine": (5, 0, 16), "neck_y": -10, "head_y": -14,
                "r_hand": Vector((-0.18, -0.28, ch + 0.02)), "l_hand": Vector((0.30, -0.08, ch - 0.16)),
                "r_dir": Vector((0.0, -0.99, 0.06)), "l_dir": Vector((0.22, -0.18, -0.96)),
                "r_elbow": Vector((-0.68, 0.44, -0.58)), "l_elbow": Vector((0.30, 0.20, -0.93))}),
    ]


def rapier_lunge4_kfs(ctx):
    lm = landmarks(ctx)
    ch = lm["chest"]
    return [
        (0.00, {"hx": 0.02, "hy": 0.02, "hyaw": -22, "hdz": -0.06,
                "r_foot": Vector((-0.18, 0.20, 0.0)), "l_foot": Vector((0.18, -0.20, 0.0)),
                "spine": (4, 0, 14), "neck_y": -8, "head_y": -12,
                "r_hand": Vector((-0.18, -0.18, ch + 0.02)), "l_hand": Vector((0.30, -0.08, ch - 0.18)),
                "r_dir": Vector((0.02, -0.99, 0.04)), "l_dir": Vector((0.20, -0.20, -0.96)),
                "r_elbow": Vector((-0.72, 0.46, -0.50)), "l_elbow": Vector((0.30, 0.20, -0.93))}),
        (0.42, {"hx": 0.02, "hy": -0.10, "hyaw": -16, "hdz": -0.14,
                "r_foot": Vector((-0.18, 0.22, 0.0)), "l_foot": Vector((0.18, -0.28, 0.0)),
                "spine": (16, -2, 10), "neck_y": -8, "head_y": -12,
                "r_hand": Vector((-0.04, -0.60, ch + 0.02)), "l_hand": Vector((0.32, 0.00, ch - 0.22)),
                "r_dir": Vector((0.0, -1.0, 0.02)), "l_dir": Vector((0.22, -0.10, -0.97)),
                "r_elbow": Vector((-0.58, 0.24, -0.78)), "l_elbow": Vector((0.32, 0.24, -0.91))}),
        (0.68, {"hx": 0.02, "hy": -0.06, "hyaw": -20, "hdz": -0.10,
                "r_foot": Vector((-0.18, 0.20, 0.0)), "l_foot": Vector((0.18, -0.24, 0.0)),
                "spine": (10, -2, 12), "neck_y": -8, "head_y": -12,
                "r_hand": Vector((-0.10, -0.44, ch)), "l_hand": Vector((0.31, -0.04, ch - 0.20)),
                "r_dir": Vector((0.0, -0.99, 0.06)), "l_dir": Vector((0.21, -0.15, -0.96)),
                "r_elbow": Vector((-0.66, 0.36, -0.66)), "l_elbow": Vector((0.31, 0.22, -0.92))}),
        (1.00, {"hx": 0.02, "hy": 0.02, "hyaw": -22, "hdz": -0.06,
                "r_foot": Vector((-0.18, 0.20, 0.0)), "l_foot": Vector((0.18, -0.20, 0.0)),
                "spine": (4, 0, 14), "neck_y": -8, "head_y": -12,
                "r_hand": Vector((-0.18, -0.18, ch + 0.02)), "l_hand": Vector((0.30, -0.08, ch - 0.18)),
                "r_dir": Vector((0.02, -0.99, 0.04)), "l_dir": Vector((0.20, -0.20, -0.96)),
                "r_elbow": Vector((-0.72, 0.46, -0.50)), "l_elbow": Vector((0.30, 0.20, -0.93))}),
    ]


def main():
    pairs = [
        ("WeaponAnim_Dagger_CrossFinisher4", 34, dagger_cross_kfs, "RightHand", GRIP_WEAPON),
        ("WeaponAnim_HiddenBlade_Flick1", 28, hb_flick1_kfs, "RightHand", GRIP_OPEN_GUARD),
        ("WeaponAnim_HiddenBlade_Sidestep2", 30, hb_sidestep2_kfs, "LeftHand", GRIP_OPEN_GUARD),
        ("WeaponAnim_HiddenBlade_Assassinate4", 36, hb_assassinate4_kfs, "RightHand", GRIP_WEAPON),
        ("WeaponAnim_Rapier_FlurryStab3", 32, rapier_flurry3_kfs, "RightHand", GRIP_OPEN_GUARD),
        ("WeaponAnim_Rapier_LungeRiposte4", 36, rapier_lunge4_kfs, "RightHand", GRIP_OPEN_GUARD),
    ]
    for base, nf, kfn, limb, lg in pairs:
        export_clip_with_timing(
            base + "_M", nf, lambda t, ctx, f=kfn: sample_keyframes(t, f(ctx)),
            limb=limb, r_grip=GRIP_WEAPON, l_grip=lg,
        )
        export_clip_with_timing(
            base + "_F", nf, lambda t, ctx, f=kfn: mirror_dict_for_female(sample_keyframes(t, f(ctx)), 1.10, 0.02),
            limb=limb, r_grip=GRIP_WEAPON, l_grip=lg,
        )


if __name__ == "__main__":
    main()
