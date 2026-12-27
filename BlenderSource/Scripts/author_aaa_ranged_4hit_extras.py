"""
Fase 2 Ranged Exclusive 4-Hit Clips (Blender 4.0.2 + Mixamo_TPose_Avatar.fbx):
  1. WeaponAnim_Rifle_HipShot_F    (30f, 1.00s — agile hip-fire opener for Female Rifle Hit 1)
  2. WeaponAnim_Pistol_Draw1_F     (28f, 0.93s — quick-draw snap shot for Female Pistol Hit 1)
  3. WeaponAnim_Bow_JumpShot4_M    (38f, 1.27s — athletic hop-draw airborne finisher for Male Bow Hit 4)
  4. WeaponAnim_Bow_JumpShot4_F    (38f, 1.27s — agile spinning leap finisher for Female Bow Hit 4)
"""
import os
import sys
from mathutils import Vector

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
if SCRIPT_DIR not in sys.path:
    sys.path.insert(0, SCRIPT_DIR)

from weapon_4hit_common import (
    GRIP_TRIGGER, GRIP_WEAPON, GRIP_OPEN_GUARD,
    landmarks, sample_keyframes, mirror_dict_for_female, export_clip_with_timing,
)


def rifle_hipshot_kfs(ctx):
    lm = landmarks(ctx)
    ch = lm["chest"]
    return [
        (0.00, {"hx": 0.02, "hy": 0.02, "hyaw": -26, "hroll": 0, "hpitch": 2, "hdz": -0.04,
                "r_foot": Vector((-0.18, 0.22, 0.0)), "l_foot": Vector((0.20, -0.20, 0.0)),
                "spine": (6, 2, 16), "neck_y": -10, "head_y": -14,
                "r_hand": Vector((-0.24, -0.06, ch - 0.16)), "l_hand": Vector((0.04, -0.38, ch - 0.12)),
                "r_dir": Vector((0.04, -0.99, 0.02)), "l_dir": Vector((-0.12, -0.96, 0.12)),
                "r_up": Vector((0, 0, 1)), "l_up": Vector((0, 0, 1)),
                "r_elbow": Vector((-0.78, 0.45, -0.42)), "l_elbow": Vector((0.45, 0.35, -0.82))}),
        (0.24, {"hx": 0.05, "hy": -0.06, "hyaw": -34, "hroll": -3, "hpitch": 5, "hdz": -0.08,
                "r_foot": Vector((-0.20, 0.20, 0.0)), "l_foot": Vector((0.22, -0.26, 0.0)),
                "spine": (10, -2, 22), "neck_y": -14, "head_y": -20,
                "r_hand": Vector((-0.20, -0.18, ch - 0.10)), "l_hand": Vector((0.02, -0.48, ch - 0.06)),
                "r_dir": Vector((0.0, -1.0, 0.03)), "l_dir": Vector((-0.10, -0.97, 0.14)),
                "r_up": Vector((0, 0, 1)), "l_up": Vector((0, 0, 1)),
                "r_elbow": Vector((-0.82, 0.38, -0.42)), "l_elbow": Vector((0.42, 0.32, -0.84))}),
        (0.36, {"hx": 0.04, "hy": 0.06, "hyaw": -22, "hroll": 4, "hpitch": -3, "hdz": -0.04,
                "r_foot": Vector((-0.20, 0.22, 0.0)), "l_foot": Vector((0.22, -0.24, 0.0)),
                "spine": (-4, 2, 12), "neck_y": -8, "head_y": -10,
                "r_hand": Vector((-0.23, -0.04, ch - 0.05)), "l_hand": Vector((0.04, -0.36, ch + 0.02)),
                "r_dir": Vector((0.0, -0.95, 0.30)), "l_dir": Vector((-0.08, -0.92, 0.38)),
                "r_up": Vector((0, 0, 1)), "l_up": Vector((0, 0, 1)),
                "r_elbow": Vector((-0.80, 0.48, -0.36)), "l_elbow": Vector((0.45, 0.38, -0.80))}),
        (0.68, {"hx": 0.02, "hy": 0.01, "hyaw": -28, "hroll": 0, "hpitch": 2, "hdz": -0.05,
                "r_foot": Vector((-0.19, 0.22, 0.0)), "l_foot": Vector((0.21, -0.22, 0.0)),
                "spine": (5, 0, 18), "neck_y": -10, "head_y": -14,
                "r_hand": Vector((-0.22, -0.10, ch - 0.12)), "l_hand": Vector((0.03, -0.42, ch - 0.08)),
                "r_dir": Vector((0.02, -0.99, 0.04)), "l_dir": Vector((-0.10, -0.96, 0.14)),
                "r_up": Vector((0, 0, 1)), "l_up": Vector((0, 0, 1)),
                "r_elbow": Vector((-0.80, 0.42, -0.42)), "l_elbow": Vector((0.44, 0.34, -0.82))}),
        (1.00, {"hx": 0.02, "hy": 0.02, "hyaw": -26, "hroll": 0, "hpitch": 2, "hdz": -0.04,
                "r_foot": Vector((-0.18, 0.22, 0.0)), "l_foot": Vector((0.20, -0.20, 0.0)),
                "spine": (6, 2, 16), "neck_y": -10, "head_y": -14,
                "r_hand": Vector((-0.24, -0.06, ch - 0.16)), "l_hand": Vector((0.04, -0.38, ch - 0.12)),
                "r_dir": Vector((0.04, -0.99, 0.02)), "l_dir": Vector((-0.12, -0.96, 0.12)),
                "r_up": Vector((0, 0, 1)), "l_up": Vector((0, 0, 1)),
                "r_elbow": Vector((-0.78, 0.45, -0.42)), "l_elbow": Vector((0.45, 0.35, -0.82))}),
    ]


def pistol_draw1_kfs(ctx):
    lm = landmarks(ctx)
    ch = lm["chest"]
    return [
        (0.00, {"hx": 0.0, "hy": 0.0, "hyaw": -16, "hroll": 0, "hpitch": 1, "hdz": -0.03,
                "r_foot": Vector((-0.17, 0.18, 0.0)), "l_foot": Vector((0.18, -0.16, 0.0)),
                "spine": (4, 0, 10), "neck_y": -6, "head_y": -8,
                "r_hand": Vector((-0.24, 0.04, ch - 0.28)), "l_hand": Vector((0.20, -0.18, ch - 0.06)),
                "r_dir": Vector((0.05, -0.78, -0.62)), "l_dir": Vector((-0.20, -0.90, 0.30)),
                "r_up": Vector((0, 0, 1)), "l_up": Vector((0, 0, 1)),
                "r_elbow": Vector((-0.75, 0.55, -0.35)), "l_elbow": Vector((0.80, 0.35, -0.48))}),
        (0.28, {"hx": 0.04, "hy": -0.05, "hyaw": -24, "hroll": -2, "hpitch": 3, "hdz": -0.05,
                "r_foot": Vector((-0.19, 0.20, 0.0)), "l_foot": Vector((0.20, -0.22, 0.0)),
                "spine": (7, -2, 18), "neck_y": -10, "head_y": -14,
                "r_hand": Vector((-0.10, -0.48, ch + 0.04)), "l_hand": Vector((0.24, -0.14, ch - 0.14)),
                "r_dir": Vector((0.0, -1.0, 0.02)), "l_dir": Vector((0.10, -0.92, -0.32)),
                "r_up": Vector((0.12, 0.0, 0.99)), "l_up": Vector((0, 0, 1)),
                "r_elbow": Vector((-0.68, 0.36, -0.64)), "l_elbow": Vector((0.84, 0.45, -0.30))}),
        (0.42, {"hx": 0.03, "hy": 0.03, "hyaw": -14, "hroll": 2, "hpitch": -2, "hdz": -0.03,
                "r_foot": Vector((-0.19, 0.20, 0.0)), "l_foot": Vector((0.20, -0.20, 0.0)),
                "spine": (-2, 2, 10), "neck_y": -6, "head_y": -8,
                "r_hand": Vector((-0.12, -0.38, ch + 0.12)), "l_hand": Vector((0.26, -0.10, ch - 0.12)),
                "r_dir": Vector((0.0, -0.84, 0.54)), "l_dir": Vector((0.15, -0.88, -0.38)),
                "r_up": Vector((0.15, 0.0, 0.99)), "l_up": Vector((0, 0, 1)),
                "r_elbow": Vector((-0.72, 0.42, -0.55)), "l_elbow": Vector((0.85, 0.44, -0.28))}),
        (1.00, {"hx": 0.0, "hy": 0.0, "hyaw": -16, "hroll": 0, "hpitch": 1, "hdz": -0.03,
                "r_foot": Vector((-0.17, 0.18, 0.0)), "l_foot": Vector((0.18, -0.16, 0.0)),
                "spine": (4, 0, 10), "neck_y": -6, "head_y": -8,
                "r_hand": Vector((-0.24, 0.04, ch - 0.28)), "l_hand": Vector((0.20, -0.18, ch - 0.06)),
                "r_dir": Vector((0.05, -0.78, -0.62)), "l_dir": Vector((-0.20, -0.90, 0.30)),
                "r_up": Vector((0, 0, 1)), "l_up": Vector((0, 0, 1)),
                "r_elbow": Vector((-0.75, 0.55, -0.35)), "l_elbow": Vector((0.80, 0.35, -0.48))}),
    ]


def bow_jumpshot4_kfs(ctx):
    lm = landmarks(ctx)
    ch = lm["chest"]
    return [
        (0.00, {"hx": 0.0, "hy": 0.06, "hyaw": 48, "hroll": 0, "hpitch": 4, "hdz": -0.06,
                "r_foot": Vector((-0.18, 0.24, 0.0)), "l_foot": Vector((0.18, -0.20, 0.0)),
                "spine": (8, 0, -24), "neck_y": -18, "head_y": -26,
                "l_hand": Vector((0.12, -0.44, ch + 0.02)), "r_hand": Vector((-0.16, -0.10, ch + 0.06)),
                "l_dir": Vector((0.0, -0.99, 0.06)), "r_dir": Vector((0.08, -0.96, 0.08)),
                "r_up": Vector((0, 0, 1)), "l_up": Vector((0, 0, 1)),
                "l_elbow": Vector((0.75, 0.42, -0.50)), "r_elbow": Vector((-0.82, 0.48, 0.28))}),
        (0.26, {"hx": 0.0, "hy": -0.04, "hyaw": 56, "hroll": -4, "hpitch": 6, "hdz": 0.16,
                "r_foot": Vector((-0.16, 0.12, 0.18)), "l_foot": Vector((0.14, -0.24, 0.28)),
                "spine": (10, -3, -28), "neck_y": -22, "head_y": -30,
                "l_hand": Vector((0.06, -0.54, ch + 0.24)), "r_hand": Vector((-0.18, 0.08, ch + 0.26)),
                "l_dir": Vector((0.0, -0.99, -0.06)), "r_dir": Vector((0.06, -0.98, 0.06)),
                "r_up": Vector((0, 0, 1)), "l_up": Vector((0, 0, 1)),
                "l_elbow": Vector((0.72, 0.40, -0.56)), "r_elbow": Vector((-0.88, 0.36, 0.32))}),
        (0.46, {"hx": 0.0, "hy": -0.02, "hyaw": 62, "hroll": -6, "hpitch": 4, "hdz": 0.26,
                "r_foot": Vector((-0.14, 0.16, 0.30)), "l_foot": Vector((0.16, -0.22, 0.34)),
                "spine": (8, -4, -32), "neck_y": -24, "head_y": -34,
                "l_hand": Vector((0.04, -0.56, ch + 0.34)), "r_hand": Vector((-0.20, 0.14, ch + 0.38)),
                "l_dir": Vector((0.0, -0.99, -0.08)), "r_dir": Vector((0.06, -0.99, 0.04)),
                "r_up": Vector((0, 0, 1)), "l_up": Vector((0, 0, 1)),
                "l_elbow": Vector((0.70, 0.42, -0.58)), "r_elbow": Vector((-0.88, 0.38, 0.28))}),
        (0.60, {"hx": 0.0, "hy": 0.06, "hyaw": 44, "hroll": 4, "hpitch": -4, "hdz": 0.18,
                "r_foot": Vector((-0.18, 0.22, 0.16)), "l_foot": Vector((0.18, -0.18, 0.20)),
                "spine": (-4, 3, -18), "neck_y": -14, "head_y": -22,
                "l_hand": Vector((0.08, -0.52, ch + 0.24)), "r_hand": Vector((-0.34, 0.18, ch + 0.30)),
                "l_dir": Vector((0.0, -0.98, 0.12)), "r_dir": Vector((-0.24, -0.90, 0.26)),
                "r_up": Vector((0, 0, 1)), "l_up": Vector((0, 0, 1)),
                "l_elbow": Vector((0.74, 0.40, -0.54)), "r_elbow": Vector((-0.90, 0.35, 0.24))}),
        (0.84, {"hx": 0.0, "hy": 0.04, "hyaw": 40, "hroll": 0, "hpitch": 8, "hdz": -0.09,
                "r_foot": Vector((-0.20, 0.24, 0.0)), "l_foot": Vector((0.20, -0.22, 0.0)),
                "spine": (12, 0, -18), "neck_y": -14, "head_y": -22,
                "l_hand": Vector((0.14, -0.44, ch - 0.04)), "r_hand": Vector((-0.20, -0.04, ch - 0.02)),
                "l_dir": Vector((0.0, -0.98, 0.05)), "r_dir": Vector((0.05, -0.94, 0.08)),
                "r_up": Vector((0, 0, 1)), "l_up": Vector((0, 0, 1)),
                "l_elbow": Vector((0.75, 0.45, -0.48)), "r_elbow": Vector((-0.82, 0.50, 0.22))}),
        (1.00, {"hx": 0.0, "hy": 0.06, "hyaw": 48, "hroll": 0, "hpitch": 4, "hdz": -0.06,
                "r_foot": Vector((-0.18, 0.24, 0.0)), "l_foot": Vector((0.18, -0.20, 0.0)),
                "spine": (8, 0, -24), "neck_y": -18, "head_y": -26,
                "l_hand": Vector((0.12, -0.44, ch + 0.02)), "r_hand": Vector((-0.16, -0.10, ch + 0.06)),
                "l_dir": Vector((0.0, -0.99, 0.06)), "r_dir": Vector((0.08, -0.96, 0.08)),
                "r_up": Vector((0, 0, 1)), "l_up": Vector((0, 0, 1)),
                "l_elbow": Vector((0.75, 0.42, -0.50)), "r_elbow": Vector((-0.82, 0.48, 0.28))}),
    ]


def main():
    export_clip_with_timing(
        "WeaponAnim_Rifle_HipShot_F", 30,
        lambda t, ctx: mirror_dict_for_female(sample_keyframes(t, rifle_hipshot_kfs(ctx)), 1.08, 0.02),
        limb="RightHand", r_grip=GRIP_TRIGGER, l_grip=GRIP_WEAPON,
    )
    export_clip_with_timing(
        "WeaponAnim_Pistol_Draw1_F", 28,
        lambda t, ctx: mirror_dict_for_female(sample_keyframes(t, pistol_draw1_kfs(ctx)), 1.10, 0.02),
        limb="RightHand", r_grip=GRIP_TRIGGER, l_grip=GRIP_OPEN_GUARD,
    )
    export_clip_with_timing(
        "WeaponAnim_Bow_JumpShot4_M", 38,
        lambda t, ctx: sample_keyframes(t, bow_jumpshot4_kfs(ctx)),
        limb="RightHand", r_grip=GRIP_TRIGGER, l_grip=GRIP_WEAPON,
    )
    export_clip_with_timing(
        "WeaponAnim_Bow_JumpShot4_F", 38,
        lambda t, ctx: mirror_dict_for_female(sample_keyframes(t, bow_jumpshot4_kfs(ctx)), 1.12, 0.03),
        limb="RightHand", r_grip=GRIP_TRIGGER, l_grip=GRIP_WEAPON,
    )


if __name__ == "__main__":
    main()
