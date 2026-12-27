"""
Fase 2 Heavy & Polearm Exclusive 4-Hit Clips (Blender 4.0.2 + Mixamo_TPose_Avatar.fbx):
  - WeaponAnim_Scythe_ReapPull3_{M,F}          (36f — wide hooking horizontal reap pull)
  - WeaponAnim_Scythe_Guillotine4_{M,F}        (40f — colossal overhead crescent cleave)
  - WeaponAnim_Trident_Skewer4_{M,F}           (36f — braced forward two-handed spear drive)
  - WeaponAnim_Anchor_DragSweep3_{M,F}         (40f — low earth-scraping momentum arc)
  - WeaponAnim_Anchor_Slam4_{M,F}              (44f — high overhead colossal anchor drop slam)
  - WeaponAnim_TowerShield_BashCharge4_{M,F}   (38f — braced fortress shoulder ram)
"""
import os
import sys
from mathutils import Vector

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
if SCRIPT_DIR not in sys.path:
    sys.path.insert(0, SCRIPT_DIR)

from weapon_4hit_common import (
    GRIP_WEAPON,
    landmarks, sample_keyframes, mirror_dict_for_female, export_clip_with_timing,
)


def scythe_reap3_kfs(ctx):
    lm = landmarks(ctx)
    ch = lm["chest"]
    return [
        (0.00, {"hx": -0.02, "hy": 0.04, "hyaw": -38, "hdz": -0.08,
                "r_foot": Vector((-0.24, 0.24, 0.0)), "l_foot": Vector((0.24, -0.22, 0.0)),
                "spine": (12, -3, 22), "r_hand": Vector((-0.34, -0.18, ch - 0.06)), "l_hand": Vector((-0.02, -0.44, ch - 0.02)),
                "r_dir": Vector((-0.35, -0.92, 0.12)), "l_dir": Vector((-0.28, -0.94, 0.14)),
                "r_elbow": Vector((-0.82, 0.42, -0.38)), "l_elbow": Vector((0.68, 0.36, -0.64))}),
        (0.32, {"hx": -0.08, "hy": -0.08, "hyaw": -58, "hroll": -4, "hdz": -0.12,
                "r_foot": Vector((-0.28, 0.20, 0.0)), "l_foot": Vector((0.24, -0.30, 0.0)),
                "spine": (14, -5, 36), "r_hand": Vector((-0.44, -0.36, ch + 0.08)), "l_hand": Vector((-0.14, -0.58, ch + 0.10)),
                "r_dir": Vector((-0.55, -0.82, 0.06)), "l_dir": Vector((-0.45, -0.88, 0.08)),
                "r_elbow": Vector((-0.86, 0.36, -0.34)), "l_elbow": Vector((0.64, 0.30, -0.70))}),
        (0.58, {"hx": 0.08, "hy": 0.12, "hyaw": 46, "hroll": 5, "hdz": -0.10,
                "r_foot": Vector((-0.24, 0.30, 0.0)), "l_foot": Vector((0.26, -0.22, 0.0)),
                "spine": (8, 4, -28), "r_hand": Vector((0.24, -0.26, ch - 0.08)), "l_hand": Vector((0.36, -0.08, ch - 0.04)),
                "r_dir": Vector((0.55, -0.82, -0.12)), "l_dir": Vector((0.50, -0.86, -0.06)),
                "r_elbow": Vector((-0.78, 0.44, -0.42)), "l_elbow": Vector((0.84, 0.40, -0.34))}),
        (1.00, {"hx": -0.02, "hy": 0.04, "hyaw": -38, "hdz": -0.08,
                "r_foot": Vector((-0.24, 0.24, 0.0)), "l_foot": Vector((0.24, -0.22, 0.0)),
                "spine": (12, -3, 22), "r_hand": Vector((-0.34, -0.18, ch - 0.06)), "l_hand": Vector((-0.02, -0.44, ch - 0.02)),
                "r_dir": Vector((-0.35, -0.92, 0.12)), "l_dir": Vector((-0.28, -0.94, 0.14)),
                "r_elbow": Vector((-0.82, 0.42, -0.38)), "l_elbow": Vector((0.68, 0.36, -0.64))}),
    ]


def scythe_guillotine4_kfs(ctx):
    lm = landmarks(ctx)
    ch = lm["chest"]
    return [
        (0.00, {"hx": 0.0, "hy": 0.04, "hyaw": -22, "hdz": -0.08,
                "r_foot": Vector((-0.24, 0.24, 0.0)), "l_foot": Vector((0.24, -0.22, 0.0)),
                "spine": (8, 0, 12), "r_hand": Vector((-0.28, -0.14, ch - 0.06)), "l_hand": Vector((0.06, -0.36, ch - 0.04)),
                "r_dir": Vector((0.05, -0.94, 0.26)), "l_dir": Vector((-0.10, -0.94, 0.22)),
                "r_elbow": Vector((-0.80, 0.44, -0.38)), "l_elbow": Vector((0.76, 0.40, -0.50))}),
        (0.32, {"hx": 0.0, "hy": 0.12, "hyaw": -14, "hpitch": -8, "hdz": -0.02,
                "r_foot": Vector((-0.22, 0.22, 0.0)), "l_foot": Vector((0.22, -0.22, 0.0)),
                "spine": (-14, 0, 8), "r_hand": Vector((-0.18, 0.04, ch + 0.44)), "l_hand": Vector((0.12, -0.08, ch + 0.42)),
                "r_dir": Vector((0.04, 0.28, 0.96)), "l_dir": Vector((-0.08, 0.24, 0.96)),
                "r_elbow": Vector((-0.78, 0.30, 0.54)), "l_elbow": Vector((0.78, 0.30, 0.54))}),
        (0.56, {"hx": 0.0, "hy": -0.18, "hyaw": 18, "hpitch": 10, "hdz": -0.18,
                "r_foot": Vector((-0.24, 0.34, 0.0)), "l_foot": Vector((0.24, -0.36, 0.0)),
                "spine": (26, 0, -12), "r_hand": Vector((-0.08, -0.56, ch - 0.32)), "l_hand": Vector((0.16, -0.44, ch - 0.26)),
                "r_dir": Vector((0.0, -0.78, -0.62)), "l_dir": Vector((-0.12, -0.82, -0.56)),
                "r_elbow": Vector((-0.78, 0.32, -0.52)), "l_elbow": Vector((0.76, 0.34, -0.55))}),
        (1.00, {"hx": 0.0, "hy": 0.04, "hyaw": -22, "hdz": -0.08,
                "r_foot": Vector((-0.24, 0.24, 0.0)), "l_foot": Vector((0.24, -0.22, 0.0)),
                "spine": (8, 0, 12), "r_hand": Vector((-0.28, -0.14, ch - 0.06)), "l_hand": Vector((0.06, -0.36, ch - 0.04)),
                "r_dir": Vector((0.05, -0.94, 0.26)), "l_dir": Vector((-0.10, -0.94, 0.22)),
                "r_elbow": Vector((-0.80, 0.44, -0.38)), "l_elbow": Vector((0.76, 0.40, -0.50))}),
    ]


def trident_skewer4_kfs(ctx):
    lm = landmarks(ctx)
    ch = lm["chest"]
    return [
        (0.00, {"hx": 0.0, "hy": 0.04, "hyaw": -44, "hdz": -0.08,
                "r_foot": Vector((-0.22, 0.28, 0.0)), "l_foot": Vector((0.22, -0.26, 0.0)),
                "spine": (8, 0, 26), "r_hand": Vector((-0.26, 0.02, ch - 0.12)), "l_hand": Vector((0.08, -0.38, ch - 0.06)),
                "r_dir": Vector((0.0, -0.99, 0.04)), "l_dir": Vector((-0.08, -0.99, 0.04)),
                "r_elbow": Vector((-0.78, 0.50, -0.36)), "l_elbow": Vector((0.74, 0.36, -0.56))}),
        (0.24, {"hx": 0.0, "hy": 0.14, "hyaw": -54, "hdz": -0.12,
                "r_foot": Vector((-0.24, 0.30, 0.0)), "l_foot": Vector((0.22, -0.26, 0.0)),
                "spine": (10, -2, 32), "r_hand": Vector((-0.28, 0.16, ch - 0.10)), "l_hand": Vector((0.02, -0.24, ch - 0.04)),
                "r_dir": Vector((0.0, -1.0, 0.02)), "l_dir": Vector((-0.06, -1.0, 0.02)),
                "r_elbow": Vector((-0.80, 0.54, -0.26)), "l_elbow": Vector((0.76, 0.38, -0.52))}),
        (0.46, {"hx": 0.0, "hy": -0.20, "hyaw": -38, "hdz": -0.14,
                "r_foot": Vector((-0.22, 0.36, 0.0)), "l_foot": Vector((0.22, -0.40, 0.0)),
                "spine": (18, 0, 20), "r_hand": Vector((-0.14, -0.34, ch - 0.04)), "l_hand": Vector((0.08, -0.64, ch + 0.02)),
                "r_dir": Vector((0.0, -1.0, 0.04)), "l_dir": Vector((-0.04, -1.0, 0.04)),
                "r_elbow": Vector((-0.74, 0.36, -0.56)), "l_elbow": Vector((0.68, 0.24, -0.70))}),
        (1.00, {"hx": 0.0, "hy": 0.04, "hyaw": -44, "hdz": -0.08,
                "r_foot": Vector((-0.22, 0.28, 0.0)), "l_foot": Vector((0.22, -0.26, 0.0)),
                "spine": (8, 0, 26), "r_hand": Vector((-0.26, 0.02, ch - 0.12)), "l_hand": Vector((0.08, -0.38, ch - 0.06)),
                "r_dir": Vector((0.0, -0.99, 0.04)), "l_dir": Vector((-0.08, -0.99, 0.04)),
                "r_elbow": Vector((-0.78, 0.50, -0.36)), "l_elbow": Vector((0.74, 0.36, -0.56))}),
    ]


def anchor_drag3_kfs(ctx):
    lm = landmarks(ctx)
    ch = lm["chest"]
    return [
        (0.00, {"hx": -0.04, "hy": 0.06, "hyaw": -42, "hdz": -0.10,
                "r_foot": Vector((-0.26, 0.26, 0.0)), "l_foot": Vector((0.24, -0.24, 0.0)),
                "spine": (14, -4, 24), "r_hand": Vector((-0.36, 0.02, ch - 0.28)), "l_hand": Vector((-0.06, -0.28, ch - 0.20)),
                "r_dir": Vector((-0.32, -0.82, -0.46)), "l_dir": Vector((-0.25, -0.86, -0.42)),
                "r_elbow": Vector((-0.82, 0.44, -0.34)), "l_elbow": Vector((0.74, 0.38, -0.56))}),
        (0.38, {"hx": -0.06, "hy": -0.06, "hyaw": -58, "hroll": -6, "hdz": -0.18,
                "r_foot": Vector((-0.28, 0.24, 0.0)), "l_foot": Vector((0.26, -0.32, 0.0)),
                "spine": (20, -6, 38), "r_hand": Vector((-0.44, -0.28, ch - 0.30)), "l_hand": Vector((-0.14, -0.48, ch - 0.22)),
                "r_dir": Vector((-0.46, -0.82, -0.34)), "l_dir": Vector((-0.40, -0.86, -0.30)),
                "r_elbow": Vector((-0.84, 0.38, -0.36)), "l_elbow": Vector((0.68, 0.32, -0.66))}),
        (0.68, {"hx": 0.08, "hy": -0.04, "hyaw": 52, "hroll": 6, "hdz": -0.12,
                "r_foot": Vector((-0.24, 0.32, 0.0)), "l_foot": Vector((0.28, -0.26, 0.0)),
                "spine": (12, 6, -34), "r_hand": Vector((0.22, -0.38, ch - 0.02)), "l_hand": Vector((0.38, -0.12, ch + 0.04)),
                "r_dir": Vector((0.55, -0.80, 0.20)), "l_dir": Vector((0.50, -0.82, 0.24)),
                "r_elbow": Vector((-0.80, 0.40, -0.44)), "l_elbow": Vector((0.86, 0.42, -0.26))}),
        (1.00, {"hx": -0.04, "hy": 0.06, "hyaw": -42, "hdz": -0.10,
                "r_foot": Vector((-0.26, 0.26, 0.0)), "l_foot": Vector((0.24, -0.24, 0.0)),
                "spine": (14, -4, 24), "r_hand": Vector((-0.36, 0.02, ch - 0.28)), "l_hand": Vector((-0.06, -0.28, ch - 0.20)),
                "r_dir": Vector((-0.32, -0.82, -0.46)), "l_dir": Vector((-0.25, -0.86, -0.42)),
                "r_elbow": Vector((-0.82, 0.44, -0.34)), "l_elbow": Vector((0.74, 0.38, -0.56))}),
    ]


def anchor_slam4_kfs(ctx):
    lm = landmarks(ctx)
    ch = lm["chest"]
    return [
        (0.00, {"hx": 0.0, "hy": 0.06, "hyaw": -14, "hdz": -0.10,
                "r_foot": Vector((-0.24, 0.26, 0.0)), "l_foot": Vector((0.24, -0.24, 0.0)),
                "spine": (10, 0, 8), "r_hand": Vector((-0.24, -0.16, ch - 0.14)), "l_hand": Vector((0.18, -0.26, ch - 0.10)),
                "r_dir": Vector((0.04, -0.92, 0.28)), "l_dir": Vector((-0.14, -0.92, 0.26)),
                "r_elbow": Vector((-0.82, 0.42, -0.36)), "l_elbow": Vector((0.82, 0.42, -0.36))}),
        (0.36, {"hx": 0.0, "hy": 0.14, "hyaw": 0, "hpitch": -10, "hdz": 0.02,
                "r_foot": Vector((-0.24, 0.22, 0.0)), "l_foot": Vector((0.24, -0.22, 0.0)),
                "spine": (-16, 0, 0), "r_hand": Vector((-0.16, 0.10, ch + 0.46)), "l_hand": Vector((0.16, 0.06, ch + 0.46)),
                "r_dir": Vector((0.0, 0.36, 0.93)), "l_dir": Vector((0.0, 0.36, 0.93)),
                "r_elbow": Vector((-0.78, 0.28, 0.56)), "l_elbow": Vector((0.78, 0.28, 0.56))}),
        (0.60, {"hx": 0.0, "hy": -0.22, "hyaw": 0, "hpitch": 12, "hdz": -0.24,
                "r_foot": Vector((-0.26, 0.38, 0.0)), "l_foot": Vector((0.26, -0.38, 0.0)),
                "spine": (30, 0, 0), "r_hand": Vector((-0.10, -0.52, ch - 0.42)), "l_hand": Vector((0.10, -0.52, ch - 0.42)),
                "r_dir": Vector((0.0, -0.72, -0.69)), "l_dir": Vector((0.0, -0.72, -0.69)),
                "r_elbow": Vector((-0.76, 0.32, -0.56)), "l_elbow": Vector((0.76, 0.32, -0.56))}),
        (1.00, {"hx": 0.0, "hy": 0.06, "hyaw": -14, "hdz": -0.10,
                "r_foot": Vector((-0.24, 0.26, 0.0)), "l_foot": Vector((0.24, -0.24, 0.0)),
                "spine": (10, 0, 8), "r_hand": Vector((-0.24, -0.16, ch - 0.14)), "l_hand": Vector((0.18, -0.26, ch - 0.10)),
                "r_dir": Vector((0.04, -0.92, 0.28)), "l_dir": Vector((-0.14, -0.92, 0.26)),
                "r_elbow": Vector((-0.82, 0.42, -0.36)), "l_elbow": Vector((0.82, 0.42, -0.36))}),
    ]


def towershield_bash4_kfs(ctx):
    lm = landmarks(ctx)
    ch = lm["chest"]
    return [
        (0.00, {"hx": 0.0, "hy": 0.04, "hyaw": 18, "hdz": -0.10,
                "r_foot": Vector((-0.24, 0.26, 0.0)), "l_foot": Vector((0.24, -0.24, 0.0)),
                "spine": (14, 0, -10), "r_hand": Vector((-0.22, -0.30, ch - 0.04)), "l_hand": Vector((0.22, -0.32, ch - 0.02)),
                "r_dir": Vector((0.24, -0.96, 0.08)), "l_dir": Vector((-0.24, -0.96, 0.08)),
                "r_elbow": Vector((-0.86, 0.36, -0.34)), "l_elbow": Vector((0.86, 0.36, -0.34))}),
        (0.28, {"hx": 0.0, "hy": 0.12, "hyaw": 34, "hdz": -0.14,
                "r_foot": Vector((-0.26, 0.28, 0.0)), "l_foot": Vector((0.26, -0.22, 0.0)),
                "spine": (16, 4, -22), "r_hand": Vector((-0.18, -0.20, ch - 0.08)), "l_hand": Vector((0.28, -0.18, ch - 0.06)),
                "r_dir": Vector((0.28, -0.94, 0.10)), "l_dir": Vector((-0.18, -0.96, 0.10)),
                "r_elbow": Vector((-0.88, 0.38, -0.28)), "l_elbow": Vector((0.88, 0.38, -0.28))}),
        (0.52, {"hx": 0.0, "hy": -0.20, "hyaw": -14, "hpitch": 8, "hdz": -0.16,
                "r_foot": Vector((-0.24, 0.36, 0.0)), "l_foot": Vector((0.24, -0.38, 0.0)),
                "spine": (24, -4, 12), "r_hand": Vector((-0.10, -0.56, ch + 0.02)), "l_hand": Vector((0.14, -0.58, ch + 0.04)),
                "r_dir": Vector((0.18, -0.98, 0.04)), "l_dir": Vector((-0.18, -0.98, 0.04)),
                "r_elbow": Vector((-0.78, 0.30, -0.54)), "l_elbow": Vector((0.78, 0.30, -0.54))}),
        (1.00, {"hx": 0.0, "hy": 0.04, "hyaw": 18, "hdz": -0.10,
                "r_foot": Vector((-0.24, 0.26, 0.0)), "l_foot": Vector((0.24, -0.24, 0.0)),
                "spine": (14, 0, -10), "r_hand": Vector((-0.22, -0.30, ch - 0.04)), "l_hand": Vector((0.22, -0.32, ch - 0.02)),
                "r_dir": Vector((0.24, -0.96, 0.08)), "l_dir": Vector((-0.24, -0.96, 0.08)),
                "r_elbow": Vector((-0.86, 0.36, -0.34)), "l_elbow": Vector((0.86, 0.36, -0.34))}),
    ]


def main():
    pairs = [
        ("WeaponAnim_Scythe_ReapPull3", 36, scythe_reap3_kfs, "RightHand"),
        ("WeaponAnim_Scythe_Guillotine4", 40, scythe_guillotine4_kfs, "RightHand"),
        ("WeaponAnim_Trident_Skewer4", 36, trident_skewer4_kfs, "LeftHand"),
        ("WeaponAnim_Anchor_DragSweep3", 40, anchor_drag3_kfs, "RightHand"),
        ("WeaponAnim_Anchor_Slam4", 44, anchor_slam4_kfs, "RightHand"),
        ("WeaponAnim_TowerShield_BashCharge4", 38, towershield_bash4_kfs, "LeftHand"),
    ]
    for base, nf, kfn, limb in pairs:
        export_clip_with_timing(
            base + "_M", nf, lambda t, ctx, f=kfn: sample_keyframes(t, f(ctx)),
            limb=limb, r_grip=GRIP_WEAPON, l_grip=GRIP_WEAPON,
        )
        export_clip_with_timing(
            base + "_F", nf, lambda t, ctx, f=kfn: mirror_dict_for_female(sample_keyframes(t, f(ctx)), 1.06, 0.02),
            limb=limb, r_grip=GRIP_WEAPON, l_grip=GRIP_WEAPON,
        )


if __name__ == "__main__":
    main()
