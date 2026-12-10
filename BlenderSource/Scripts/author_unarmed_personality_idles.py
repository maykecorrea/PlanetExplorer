"""
PLANET DISCOVER — Unarmed Personality Idle Authoring CLI (Features F4 & F5).

Backed by `arcana_pipeline.idle_core` (pure-math topological solver, exact 2-bone
analytical Foot IK with 0.0 mm foot slide, hinge-neutral 2-bone Arm IK, Frame-0
canonical T-Pose + seamless Frames 1..204 periodic loop, binary FBX self-check,
and Blender -> Unity HandTargets JSON export).

Supports:
  - Built-in Canary A (`bio_alquimista`), Canary B (`cavaleiro_vazio`), plus
    upgraded `luminar` and `emissario` reference evaluators
  - Plug-in batch modules (`--idle-module arcana_pipeline.idles_batch_a1 ...`
    plus automatic discovery of `arcana_pipeline/idles_batch_*.py`)
  - `/tmp` single-character staging overrides (`--model-fbx`, `--out-fbx`, `--hand-targets-out`)
  - Hard refusal guard for excluded reference class `08 cibermonge`

Usage:
  blender -t 2 --background --python BlenderSource/Scripts/author_unarmed_personality_idles.py -- \
    --only bio_alquimista \
    --model-fbx /tmp/canary_a/Class_01_BioAlquimista.fbx \
    --out-fbx /tmp/canary_a/Idle_Authored_bio_alquimista.fbx \
    --hand-targets-out /tmp/canary_a/hand_targets.json
"""

from __future__ import annotations

import argparse
import json
import math
import os
import sys
import tempfile
from typing import Any, Dict, List

from mathutils import Vector

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
if SCRIPT_DIR not in sys.path:
    sys.path.insert(0, SCRIPT_DIR)

from arcana_pipeline import (
    ANIM_HERO_DIR,
    UNITY_CLASSES_DIR,
    assert_not_excluded,
    discover_idle_batch_modules,
    is_excluded_class,
)
from arcana_pipeline.idle_core import (
    ArmSpec,
    FingerSpec,
    IdleProfile,
    PoseSpec,
    RigContext,
    author_character_idle,
    load_idle_modules,
    upright_spine_eulers,
)


# ---------------------------------------------------------------------------
# Built-In Reference & Canary Evaluators
# ---------------------------------------------------------------------------


def eval_bio_alquimista(t_norm: float, ctx: RigContext) -> PoseSpec:
    """
    Canary A — Bio-Alquimista (Arcano I):
    Botanical spore-sensing unarmed idle — centered balanced stance, deep organic
    breathing, proud curious gaze, right hand gracefully raised at solar-plexus
    height with open upward-inward palm sensing luminescent spores, left arm
    poised clear of hip petals.
    """
    ph = t_norm * math.pi * 2.0
    b = math.sin(ph)
    b2 = math.sin(ph * 2.0)
    b2_lag = math.sin(ph * 2.0 - 0.55)
    sway = math.sin(ph + 0.30)
    look = math.sin(ph + 1.05) * 0.72 + math.sin(ph * 2.0 + 0.35) * 0.28
    hs = ctx.hs

    half_x = 0.165 * hs
    l_foot = Vector((+half_x, -0.015 * hs, ctx.calibrated_ankle_z["Left"]))
    r_foot = Vector((-half_x, +0.015 * hs, ctx.calibrated_ankle_z["Right"]))

    # Right hand: open upward-inward botanical spore-sensing gesture
    r_pos = Vector(((-0.235 + sway * 0.008) * hs, (-0.215 - b2_lag * 0.012) * hs, (1.015 + b2_lag * 0.016) * hs))
    r_arm = ArmSpec(
        hand_pos_w=r_pos,
        elbow_pole_w=Vector((-0.70, 0.62, -0.35)).normalized(),
        fingers_dir_w=Vector((0.36, -0.84, 0.38 + b2_lag * 0.06)).normalized(),
        palm_dir_w=Vector((0.40, -0.14, 0.90)).normalized(),
        clav_down_deg=3.0 - b2 * 0.8,
        clav_back_deg=4.0,
        fingers=FingerSpec(
            curl_index=18.0 + b2_lag * 5.0,
            curl_mid=23.0 + b2_lag * 6.0,
            curl_ring=29.0 + b2_lag * 5.5,
            curl_pinky=35.0 + b2_lag * 5.0,
            thumb_curl=14.0,
            spread=4.5,
        ),
    )

    # Left arm: poised clear of hip petals, elbow naturally soft (~145 deg, well inside reach)
    l_pos = Vector(((+0.262 + sway * 0.006) * hs, (-0.110 - b2_lag * 0.008) * hs, (0.905 + b2 * 0.012) * hs))
    l_arm = ArmSpec(
        hand_pos_w=l_pos,
        elbow_pole_w=Vector((0.68, 0.68, -0.25)).normalized(),
        fingers_dir_w=Vector((-0.08, -0.28, -0.95)).normalized(),
        palm_dir_w=Vector((-0.92, -0.22, -0.32)).normalized(),
        clav_down_deg=3.5 - b2 * 0.6,
        clav_back_deg=4.0,
        fingers=FingerSpec(
            curl_index=20.0 + b2 * 3.5,
            curl_mid=25.0 + b2 * 3.5,
            curl_ring=30.0 + b2 * 3.5,
            curl_pinky=35.0 + b2 * 3.5,
            thumb_curl=15.0,
            spread=3.5,
        ),
    )

    return PoseSpec(
        hips_offset=Vector((sway * 0.009 * hs, b2 * 0.003 * hs, 0.0)),
        hips_yaw_deg=sway * 1.6,
        hips_roll_deg=sway * 1.1,
        hips_pitch_deg=0.0,
        left_foot_world=l_foot,
        right_foot_world=r_foot,
        left_toe_out_deg=9.0,
        right_toe_out_deg=9.0,
        knee_ratio=0.972,
        spine_eulers=upright_spine_eulers(breath=b2, sway=sway, spine_pitch_comp=2.1, breath_pitch_amp=1.0, roll_amp=0.8, yaw_amp=1.1),
        neck_euler=(-1.0 + b2 * 0.4, sway * 0.5, look * 2.8),
        head_euler=(-2.2 + math.sin(ph * 2.0 + 0.6) * 0.9, 0.8 + math.sin(ph + 0.4) * 1.5, look * 6.2),
        left_arm_spec=l_arm,
        right_arm_spec=r_arm,
        hips_dz_extra=b * 0.003 * hs,
    )


def eval_cavaleiro_vazio(t_norm: float, ctx: RigContext) -> PoseSpec:
    """
    Canary B — Cavaleiro do Vazio (Arcano XIII):
    Heavy abyssal-sovereign unarmed idle — wide commanding stance, slow monolithic
    chest breathing, upright proud level gaze (eliminating old chin-down slouch),
    armored arms held clear of spiked pauldrons and cape, subtle right-gauntlet
    dark-matter clench/release.
    """
    ph = t_norm * math.pi * 2.0
    b = math.sin(ph)
    b2 = math.sin(ph * 2.0)
    b2_lag = math.sin(ph * 2.0 - 0.45)
    sway = math.sin(ph - 0.25)
    look = math.sin(ph + 0.70) * 0.75 + math.sin(ph * 2.0 + 1.2) * 0.25
    clench = 0.5 + 0.5 * math.sin(ph + 0.90)
    hs = ctx.hs

    half_x = 0.210 * hs
    l_foot = Vector((+half_x, -0.012 * hs, ctx.calibrated_ankle_z["Left"]))
    r_foot = Vector((-half_x, +0.012 * hs, ctx.calibrated_ankle_z["Right"]))

    # Armored right arm: clear of faulds/cape, dark-matter gauntlet tension cycle
    r_pos = Vector(((-0.295 + sway * 0.005) * hs, (-0.135 - b2_lag * 0.010) * hs, (0.905 + b2 * 0.014) * hs))
    r_arm = ArmSpec(
        hand_pos_w=r_pos,
        elbow_pole_w=Vector((-0.78, 0.56, -0.28)).normalized(),
        fingers_dir_w=Vector((0.10, -0.34, -0.93)).normalized(),
        palm_dir_w=Vector((0.90, -0.20, -0.38)).normalized(),
        clav_down_deg=7.5 - b2 * 0.9,
        clav_back_deg=4.5,
        fingers=FingerSpec(
            curl_index=30.0 + clench * 14.0,
            curl_mid=34.0 + clench * 14.0,
            curl_ring=38.0 + clench * 13.0,
            curl_pinky=42.0 + clench * 12.0,
            thumb_curl=22.0 + clench * 8.0,
            spread=2.0,
        ),
    )

    # Armored left arm: counterbalanced heavy guard clear of spiked pauldron & cape
    l_pos = Vector(((+0.295 + sway * 0.005) * hs, (-0.115 - b2_lag * 0.008) * hs, (0.900 + b2 * 0.012) * hs))
    l_arm = ArmSpec(
        hand_pos_w=l_pos,
        elbow_pole_w=Vector((0.78, 0.58, -0.26)).normalized(),
        fingers_dir_w=Vector((-0.08, -0.26, -0.96)).normalized(),
        palm_dir_w=Vector((-0.92, -0.18, -0.35)).normalized(),
        clav_down_deg=7.5 - b2 * 0.8,
        clav_back_deg=4.5,
        fingers=FingerSpec(
            curl_index=26.0 + b2 * 4.0,
            curl_mid=30.0 + b2 * 4.0,
            curl_ring=35.0 + b2 * 4.0,
            curl_pinky=40.0 + b2 * 4.0,
            thumb_curl=18.0,
            spread=2.2,
        ),
    )

    return PoseSpec(
        hips_offset=Vector((sway * 0.007 * hs, b2 * 0.003 * hs, 0.0)),
        hips_yaw_deg=sway * 1.1,
        hips_roll_deg=sway * 0.7,
        hips_pitch_deg=0.0,
        left_foot_world=l_foot,
        right_foot_world=r_foot,
        left_toe_out_deg=12.0,
        right_toe_out_deg=12.0,
        knee_ratio=0.968,
        spine_eulers=upright_spine_eulers(breath=b2, sway=sway, spine_pitch_comp=2.2, breath_pitch_amp=1.1, roll_amp=0.6, yaw_amp=0.8),
        neck_euler=(-0.9 + b2 * 0.35, 0.0, look * 2.2),
        head_euler=(-1.8 + math.sin(ph * 2.0 + 0.4) * 0.6, math.sin(ph + 0.7) * 0.9, look * 4.8),
        left_arm_spec=l_arm,
        right_arm_spec=r_arm,
        hips_dz_extra=b * 0.0025 * hs,
    )


def eval_luminar(t_norm: float, ctx: RigContext) -> PoseSpec:
    """
    Built-in upgraded Luminar (Arcano II — Sacerdotisa Celestial):
    Serene sanctuary unarmed idle with grounded balanced feet, upright spine,
    proud gaze framed by dual golden halos, and open welcoming palms clear of robes.
    """
    ph = t_norm * math.pi * 2.0
    b = math.sin(ph)
    b2 = math.sin(ph * 2.0)
    b2_lag = math.sin(ph * 2.0 - 0.50)
    sway = math.sin(ph + 0.20)
    look = math.sin(ph + 0.80) * 0.78 + math.sin(ph * 2.0 + 1.5) * 0.22
    hs = ctx.hs

    half_x = 0.165 * hs
    l_foot = Vector((+half_x, -0.010 * hs, ctx.calibrated_ankle_z["Left"]))
    r_foot = Vector((-half_x, +0.010 * hs, ctx.calibrated_ankle_z["Right"]))

    r_arm = ArmSpec(
        hand_pos_w=Vector(((-0.275 + sway * 0.006) * hs, (-0.160 - b2_lag * 0.014) * hs, (0.935 + b2_lag * 0.018) * hs)),
        elbow_pole_w=Vector((-0.72, 0.62, -0.32)).normalized(),
        fingers_dir_w=Vector((-0.18, -0.82, -0.54 + b2_lag * 0.06)).normalized(),
        palm_dir_w=Vector((0.35, -0.45, 0.82)).normalized(),
        clav_down_deg=3.0 - b2 * 0.8,
        clav_back_deg=4.2,
        fingers=FingerSpec(curl_index=14.0 + b2_lag * 4.0, curl_mid=18.0 + b2_lag * 4.5, curl_ring=24.0 + b2_lag * 4.0, curl_pinky=28.0 + b2_lag * 4.0, thumb_curl=12.0, spread=5.0),
    )
    l_arm = ArmSpec(
        hand_pos_w=Vector(((+0.275 + sway * 0.006) * hs, (-0.155 - b2_lag * 0.012) * hs, (0.930 + b2_lag * 0.016) * hs)),
        elbow_pole_w=Vector((0.72, 0.62, -0.32)).normalized(),
        fingers_dir_w=Vector((0.18, -0.82, -0.54 + b2_lag * 0.06)).normalized(),
        palm_dir_w=Vector((-0.35, -0.45, 0.82)).normalized(),
        clav_down_deg=3.0 - b2 * 0.8,
        clav_back_deg=4.2,
        fingers=FingerSpec(curl_index=15.0 + b2_lag * 4.0, curl_mid=19.0 + b2_lag * 4.5, curl_ring=25.0 + b2_lag * 4.0, curl_pinky=29.0 + b2_lag * 4.0, thumb_curl=12.0, spread=4.8),
    )

    return PoseSpec(
        hips_offset=Vector((sway * 0.008 * hs, b2 * 0.003 * hs, 0.0)),
        hips_yaw_deg=sway * 1.4,
        hips_roll_deg=sway * 0.9,
        hips_pitch_deg=0.0,
        left_foot_world=l_foot,
        right_foot_world=r_foot,
        left_toe_out_deg=9.0,
        right_toe_out_deg=9.0,
        knee_ratio=0.975,
        spine_eulers=upright_spine_eulers(breath=b2, sway=sway, spine_pitch_comp=2.1, breath_pitch_amp=1.0, roll_amp=0.7, yaw_amp=0.9),
        neck_euler=(-1.1 + b2 * 0.35, 0.0, look * 2.5),
        head_euler=(-2.4 + math.sin(ph * 2.0 + 0.5) * 0.7, math.sin(ph + 1.2) * 1.2, look * 5.5),
        left_arm_spec=l_arm,
        right_arm_spec=r_arm,
        hips_dz_extra=b * 0.003 * hs,
    )


def eval_emissario(t_norm: float, ctx: RigContext) -> PoseSpec:
    """
    Built-in upgraded Emissário (Arcano V — Diplomata Vocal):
    Centered aristocratic orator unarmed idle — zero crooked hip yaw, upright chest,
    analytical gaze, expressive right-hand rhetorical gesture, poised left arm.
    """
    ph = t_norm * math.pi * 2.0
    b = math.sin(ph)
    b2 = math.sin(ph * 2.0)
    b2_lag = math.sin(ph * 2.0 - 0.50)
    sway = math.sin(ph - 0.30)
    look = math.sin(ph + 0.50) * 0.70 + math.sin(ph * 2.0 + 1.1) * 0.30
    gest = math.sin(ph + 0.60) * 0.60 + math.sin(ph * 2.0 - 0.40) * 0.40
    hs = ctx.hs

    half_x = 0.185 * hs
    l_foot = Vector((+half_x, -0.015 * hs, ctx.calibrated_ankle_z["Left"]))
    r_foot = Vector((-half_x, +0.015 * hs, ctx.calibrated_ankle_z["Right"]))

    r_arm = ArmSpec(
        hand_pos_w=Vector(((-0.245 + sway * 0.008) * hs, (-0.235 - gest * 0.016) * hs, (1.035 + gest * 0.018) * hs)),
        elbow_pole_w=Vector((-0.72, 0.60, -0.34)).normalized(),
        fingers_dir_w=Vector((0.30, -0.88, 0.32 + gest * 0.07)).normalized(),
        palm_dir_w=Vector((0.48, -0.18, 0.86)).normalized(),
        clav_down_deg=2.8 - b2 * 0.7,
        clav_back_deg=4.5,
        fingers=FingerSpec(curl_index=16.0 + gest * 6.0, curl_mid=22.0 + gest * 6.5, curl_ring=30.0 + gest * 5.5, curl_pinky=36.0 + gest * 5.0, thumb_curl=14.0, spread=4.2),
    )
    l_arm = ArmSpec(
        hand_pos_w=Vector(((+0.285 + sway * 0.006) * hs, (-0.105 - b2_lag * 0.008) * hs, (0.890 + b2 * 0.012) * hs)),
        elbow_pole_w=Vector((0.72, 0.64, -0.26)).normalized(),
        fingers_dir_w=Vector((-0.10, -0.32, -0.94)).normalized(),
        palm_dir_w=Vector((-0.92, -0.22, -0.32)).normalized(),
        clav_down_deg=3.2 - b2 * 0.6,
        clav_back_deg=4.5,
        fingers=FingerSpec(curl_index=24.0 + b2 * 3.5, curl_mid=28.0 + b2 * 3.5, curl_ring=34.0 + b2 * 3.5, curl_pinky=40.0 + b2 * 3.5, thumb_curl=18.0, spread=2.5),
    )

    return PoseSpec(
        hips_offset=Vector((sway * 0.008 * hs, b2 * 0.003 * hs, 0.0)),
        hips_yaw_deg=sway * 1.5,
        hips_roll_deg=sway * 0.9,
        hips_pitch_deg=0.0,
        left_foot_world=l_foot,
        right_foot_world=r_foot,
        left_toe_out_deg=10.0,
        right_toe_out_deg=10.0,
        knee_ratio=0.974,
        spine_eulers=upright_spine_eulers(breath=b2, sway=sway, spine_pitch_comp=2.1, breath_pitch_amp=0.95, roll_amp=0.7, yaw_amp=1.0),
        neck_euler=(-1.0 + b2 * 0.35, 0.0, look * 2.8),
        head_euler=(-2.0 + math.sin(ph * 2.0 + 0.3) * 0.8, math.sin(ph + 0.9) * 1.2, look * 6.0),
        left_arm_spec=l_arm,
        right_arm_spec=r_arm,
        hips_dz_extra=b * 0.0025 * hs,
    )


BUILTIN_IDLE_PROFILES: Dict[str, IdleProfile] = {
    "bio_alquimista": IdleProfile(
        class_id="bio_alquimista",
        model_stem="Class_01_BioAlquimista",
        summary_pt="Postura botânica centrada, mão direita erguida sentindo esporos luminosos e mão esquerda relaxada.",
        stance_half_x=0.165,
        foot_y_offset_l=-0.015,
        foot_y_offset_r=0.015,
        toe_out_l=9.0,
        toe_out_r=9.0,
        eval_pose=eval_bio_alquimista,
    ),
    "cavaleiro_vazio": IdleProfile(
        class_id="cavaleiro_vazio",
        model_stem="Class_13_CavaleiroVazio",
        summary_pt="Guarda soberana abissal desarmada, base ampla firme, olhar reto altivo e pulso sombrio na manopla direita.",
        stance_half_x=0.210,
        foot_y_offset_l=-0.012,
        foot_y_offset_r=0.012,
        toe_out_l=12.0,
        toe_out_r=12.0,
        eval_pose=eval_cavaleiro_vazio,
    ),
    "luminar": IdleProfile(
        class_id="luminar",
        model_stem="Class_02_Luminar",
        summary_pt="Santuário celestial sereno desarmado, coluna altiva e palmas abertas em bênção estelar equilibrada.",
        stance_half_x=0.165,
        foot_y_offset_l=-0.010,
        foot_y_offset_r=0.010,
        toe_out_l=9.0,
        toe_out_r=9.0,
        eval_pose=eval_luminar,
    ),
    "emissario": IdleProfile(
        class_id="emissario",
        model_stem="Class_05_Emissario",
        summary_pt="Orador aristocrático centrado desarmado, gesto retórico suave com a mão direita e postura diplomática altiva.",
        stance_half_x=0.185,
        foot_y_offset_l=-0.015,
        foot_y_offset_r=0.015,
        toe_out_l=10.0,
        toe_out_r=10.0,
        eval_pose=eval_emissario,
    ),
}


def parse_args(argv: List[str]) -> argparse.Namespace:
    parser = argparse.ArgumentParser(description="PlanetExplorer Unarmed Personality Idle Authoring CLI (F4/F5)")
    parser.add_argument(
        "--only",
        type=str,
        default=None,
        help="Comma-separated list of class_ids to author (e.g. 'bio_alquimista,cavaleiro_vazio')",
    )
    parser.add_argument(
        "--idle-module",
        action="append",
        default=[],
        help="Plug-in idle module (dotted name like 'arcana_pipeline.idles_batch_a1' or .py path); repeatable",
    )
    parser.add_argument(
        "--no-auto-discover",
        action="store_true",
        help="Do not auto-discover arcana_pipeline/idles_batch_*.py modules",
    )
    parser.add_argument("--model-fbx", type=str, default=None, help="Explicit single-character model FBX override")
    parser.add_argument("--model-dir", type=str, default=UNITY_CLASSES_DIR, help="Directory containing Class_XX_*.fbx")
    parser.add_argument("--out-fbx", type=str, default=None, help="Explicit single-character output Idle FBX override")
    parser.add_argument("--out-dir", type=str, default=ANIM_HERO_DIR, help="Output directory for Idle_Authored_<id>.fbx")
    parser.add_argument("--hand-targets-out", type=str, default=None, help="Path to write/update HandTargets JSON")
    parser.add_argument("--no-strict-invariants", action="store_true", help="Warn instead of failing on alignment invariants")
    parser.add_argument("--max-stretch-gate", type=float, default=None, help="Optional hard max_edge_stretch threshold (e.g. 2.5)")
    parser.add_argument("--list-classes", action="store_true", help="List available registered class_ids and exit")
    return parser.parse_args(argv)


def _load_existing_hand_targets_json(out_json: str) -> Dict[str, Any]:
    """Load an existing --hand-targets-out JSON dict strictly; raise ValueError on corruption or non-dict."""
    if not os.path.exists(out_json):
        return {}
    try:
        with open(out_json, "r", encoding="utf-8") as rf:
            existing = json.load(rf)
    except (json.JSONDecodeError, OSError, UnicodeDecodeError) as exc:
        raise ValueError(
            f"Refusing to overwrite corrupt/unreadable --hand-targets-out JSON '{out_json}': {exc}"
        ) from exc
    if not isinstance(existing, dict):
        raise ValueError(
            f"Refusing to overwrite non-object --hand-targets-out JSON '{out_json}' "
            f"(expected JSON object/dict, got {type(existing).__name__})"
        )
    return dict(existing)


def merge_and_write_hand_targets_json(out_json_path: str, results: Dict[str, Any]) -> Dict[str, Any]:
    """Guard against excluded 08 cibermonge paths, merge strictly with existing valid JSON dict, and write atomically."""
    assert_not_excluded(hand_targets_out=out_json_path)
    out_json = os.path.abspath(out_json_path)
    merged = _load_existing_hand_targets_json(out_json)
    merged.update(results)
    os.makedirs(os.path.dirname(out_json), exist_ok=True)
    tmp_fd, tmp_path = tempfile.mkstemp(dir=os.path.dirname(out_json), suffix=".json.tmp")
    try:
        with os.fdopen(tmp_fd, "w", encoding="utf-8") as wf:
            json.dump(dict(sorted(merged.items())), wf, indent=2, ensure_ascii=False)
        os.replace(tmp_path, out_json)
    finally:
        if os.path.exists(tmp_path):
            os.remove(tmp_path)
    return merged


def main(argv: List[str] | None = None) -> int:
    if argv is None:
        argv = sys.argv[sys.argv.index("--") + 1 :] if "--" in sys.argv else []
    args = parse_args(argv)

    try:
        registry: Dict[str, IdleProfile] = dict(BUILTIN_IDLE_PROFILES)
        plugin_mods: List[str] = []
        if not args.no_auto_discover:
            plugin_mods.extend(discover_idle_batch_modules())
        plugin_mods.extend(args.idle_module or [])
        if plugin_mods:
            load_idle_modules(plugin_mods, registry)

        if args.list_classes:
            for cid in sorted(registry):
                p = registry[cid]
                print(f"{cid:22s} model={p.model_stem:28s} summary={p.summary_pt}")
            return 0

        if args.only:
            targets = [x.strip() for x in args.only.split(",") if x.strip()]
        else:
            targets = sorted(registry.keys())

        # Hard refusal guard for 08 cibermonge (targets + --out-fbx + --hand-targets-out)
        for tid in targets:
            if is_excluded_class(tid):
                raise PermissionError(
                    f"FORBIDDEN: '{tid}' is excluded benchmark class 08 cibermonge (Lutador Cinético) and MUST NEVER be authored!"
                )
        if args.hand_targets_out:
            assert_not_excluded(hand_targets_out=args.hand_targets_out)
            # Fail fast BEFORE running Blender authoring if existing JSON is corrupt (preserves prior file untouched!)
            _load_existing_hand_targets_json(os.path.abspath(args.hand_targets_out))

        if (args.model_fbx or args.out_fbx) and len(targets) != 1:
            print(
                f"ERROR: --model-fbx / --out-fbx single-file overrides require exactly 1 target class (got {len(targets)}: {targets}).",
                file=sys.stderr,
            )
            return 2

        results: Dict[str, Any] = {}
        for cid in targets:
            if cid not in registry:
                print(f"ERROR: Unknown idle class_id '{cid}'. Registered: {sorted(registry.keys())}", file=sys.stderr)
                return 2
            prof = registry[cid]
            model_fbx = args.model_fbx or os.path.join(args.model_dir, f"{prof.model_stem}.fbx")
            out_fbx = args.out_fbx or os.path.join(args.out_dir, f"Idle_Authored_{prof.class_id}.fbx")
            assert_not_excluded(prof.class_id, out_fbx=out_fbx, hand_targets_out=args.hand_targets_out)

            results[cid] = author_character_idle(
                profile=prof,
                model_fbx=model_fbx,
                out_fbx=out_fbx,
                strict_invariants=not args.no_strict_invariants,
                max_stretch_gate=args.max_stretch_gate,
            )

        if args.hand_targets_out:
            merged = merge_and_write_hand_targets_json(args.hand_targets_out, results)
            print(
                f"  [HAND TARGETS JSON] {os.path.abspath(args.hand_targets_out)} "
                f"({len(results)} updated, {len(merged)} total)"
            )

        print("\n=== ALL HAND TARGETS ===")
        print(json.dumps(results, indent=2, ensure_ascii=False))
        return 0
    except PermissionError as exc:
        print(f"ERROR (PERMISSION): {exc}", file=sys.stderr)
        return 2
    except ValueError as exc:
        print(f"ERROR: {exc}", file=sys.stderr)
        return 2


if __name__ == "__main__":
    raise SystemExit(main())
