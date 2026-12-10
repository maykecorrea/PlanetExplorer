"""
PLANET DISCOVER — Studio Character Repair Pipeline (F1/F2/F3 Entry Point).

Modular headless Blender CLI powered by `arcana_pipeline.rig_core` and
`arcana_pipeline.mesh_ops`. Supports:
  - Raw `.glb`, ZIP-wrapped `.glb` (`12 saqueador`), and clean A-pose `_Rigged.blend`
  - Auto-discovered plug-in registries (`arcana_pipeline/profiles_batch_*.py`) + `--profile-json`
  - Safe `/tmp` staging overrides (`--out-dir`, `--out-fbx`, `--out-blend`)
  - Hard guardrails blocking `08 cibermonge` and misnamed `RiggedClasses/Class_17_TecelaNeon_Rigged.blend`

Usage:
  blender -t 2 --background --python BlenderSource/Scripts/fix_character_face_and_cloth_rig.py -- \
    --target bio_alquimista \
    [--profile-json /path/to/profile.json] \
    [--out-dir /tmp/canary_a] \
    [--out-fbx /tmp/canary_a/Class_01_BioAlquimista.fbx] \
    [--out-blend /tmp/canary_a/Class_01_BioAlquimista_Rigged.blend] \
    [--render /tmp/canary_a/rest_6view.png] \
    [--metrics-out /tmp/canary_a/rig_metrics.json] \
    [--skip-blend] [--no-meta-reset]
"""

from __future__ import annotations

import argparse
import os
import sys
from typing import Any, Dict

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
if SCRIPT_DIR not in sys.path:
    sys.path.insert(0, SCRIPT_DIR)

from arcana_pipeline import (
    assert_not_excluded,
    discover_rig_profiles,
)
from arcana_pipeline.rig_core import repair_character

# Built-in default & Canary A/B profiles (overridden automatically by profiles_batch_*.py when present)
BUILTIN_CHARACTER_PROFILES: Dict[str, Dict[str, Any]] = {
    "Class_00_Sucateiro": {
        "class_id": "sucateiro",
        "model_stem": "Class_00_Sucateiro",
        "subdir": "Classes",
        "source_type": "glb",
        "source_path": "BlenderSource/Characters/1. Sucateiro — Arcano.glb",
        "out_blend": "BlenderSource/Characters/RiggedClasses/Class_00_Sucateiro_Rigged.blend",
        "out_fbx": "Game/Assets/Resources/Models/Characters/Classes/Class_00_Sucateiro.fbx",
        "idle_fbx": "Game/Assets/Resources/Animations/Hero/Idle_Authored_sucateiro.fbx",
        "albedo": "Game/Assets/Resources/Models/Characters/Classes/Textures/Class_00_Sucateiro_albedo.png",
        "target_tris": 44000,
        "target_height": 1.80,
        "mode": "apose",
        "surgical_ops": [
            {
                "op": "remove_dangling_needles",
                "stage": "post_decimate",
                "regions": [{"type": "box", "x": [0.02, 0.18], "y": [0.142, 0.60], "z": [0.45, 1.40]}],
                "max_bridge_verts": 16,
                "min_protrusion_len": 0.08,
                "cap_holes": True,
            }
        ],
        "cloth_masks": {
            "feather_m": 0.045,
            "rigid_head": True,
            "head_x_max": 0.165,
            "head_y_max": 0.20,
            "protect_front_tabard": True,
            "front_tabard_x": 0.095,
            "front_tabard_z_min": 0.24,
            "front_tabard_y_offset": -0.042,
            "front_tabard_exclude_knees": True,
            "protect_back_cloak": True,
            "back_cloak_y_offset": 0.055,
            "back_cloak_z_min": 0.16,
            "left_wing": True,
        },
    },
    # Canary A — Raw .glb (swapped in "3. Luminar — Arcano II.glb")
    "Class_01_BioAlquimista": {
        "class_id": "bio_alquimista",
        "model_stem": "Class_01_BioAlquimista",
        "subdir": "Classes",
        "source_type": "glb",
        "source_path": "BlenderSource/Characters/3. Luminar — Arcano II.glb",
        "out_blend": "BlenderSource/Characters/RiggedClasses/Class_01_BioAlquimista_Rigged.blend",
        "out_fbx": "Game/Assets/Resources/Models/Characters/Classes/Class_01_BioAlquimista.fbx",
        "idle_fbx": "Game/Assets/Resources/Animations/Hero/Idle_Authored_bio_alquimista.fbx",
        "albedo": "Game/Assets/Resources/Models/Characters/Classes/Textures/Class_01_BioAlquimista_albedo.png",
        "target_tris": 46000,
        "target_height": 1.80,
        "arm_height_override": 1.76,
        "mode": "apose",
        "arm_capsule_radius": 0.115,
        "forearm_capsule_radius": 0.105,
        "hand_capsule_radius": 0.130,
        "arm_back_y_margin": 0.095,
        "surgical_ops": [],
        "cloth_masks": {
            "feather_m": 0.055,
            "rigid_head": True,
            "head_x_max": 0.20,
            "head_y_max": 0.16,
            "protect_collar_petals": True,
            "protect_front_tabard": False,
            "protect_back_cloak": True,
            "back_cloak_x_max": 0.36,
            "back_cloak_y_min": 0.095,
            "back_cloak_y_offset": 0.075,
            "back_cloak_z_min": 0.10,
            "back_cloak_side_skirt_x_min": 0.18,
            "left_wing": False,
        },
    },
    "Class_02_Luminar": {
        "class_id": "luminar",
        "model_stem": "Class_02_Luminar",
        "subdir": "Classes",
        "source_type": "glb",
        "source_path": "BlenderSource/Characters/6. Emissário — Arcano V.glb",
        "out_blend": "BlenderSource/Characters/RiggedClasses/Class_02_Luminar_Rigged.blend",
        "out_fbx": "Game/Assets/Resources/Models/Characters/Classes/Class_02_Luminar.fbx",
        "idle_fbx": "Game/Assets/Resources/Animations/Hero/Idle_Authored_luminar.fbx",
        "albedo": "Game/Assets/Resources/Models/Characters/Classes/Textures/Class_02_Luminar_albedo.png",
        "target_tris": 48000,
        "target_height": 1.86,
        "arm_height_override": 1.74,
        "mode": "apose",
        "surgical_ops": [],
        "cloth_masks": {
            "feather_m": 0.045,
            "rigid_head": True,
            "head_x_max": 0.135,
            "head_y_max": 0.075,
            "head_z_max": 1.76,
            "protect_back_fixture": True,
            "back_fixture_y_min": 0.025,
            "back_fixture_z_min": 1.32,
            "back_fixture_wing_x_min": 0.145,
            "back_fixture_wing_z_min": 1.36,
            "protect_front_tabard": True,
            "front_tabard_x": 0.135,
            "front_tabard_z_min": 0.22,
            "front_tabard_y_offset": -0.028,
            "protect_back_cloak": True,
            "back_cloak_y_offset": 0.036,
            "back_cloak_z_min": 0.14,
            "left_wing": False,
        },
    },
    "Class_05_Emissario": {
        "class_id": "emissario",
        "model_stem": "Class_05_Emissario",
        "subdir": "Classes",
        "source_type": "glb",
        "source_path": "BlenderSource/Characters/2. Bio-Alquimista — Arcano I.glb",
        "out_blend": "BlenderSource/Characters/RiggedClasses/Class_05_Emissario_Rigged.blend",
        "out_fbx": "Game/Assets/Resources/Models/Characters/Classes/Class_05_Emissario.fbx",
        "idle_fbx": "Game/Assets/Resources/Animations/Hero/Idle_Authored_emissario.fbx",
        "albedo": "Game/Assets/Resources/Models/Characters/Classes/Textures/Class_05_Emissario_albedo.png",
        "target_tris": 48000,
        "target_height": 1.88,
        "arm_height_override": 1.78,
        "mode": "apose",
        "surgical_ops": [],
        "cloth_masks": {
            "feather_m": 0.045,
            "rigid_head": True,
            "head_x_max": 0.135,
            "head_y_max": 0.075,
            "head_z_max": 1.78,
            "protect_back_fixture": True,
            "back_fixture_y_min": 0.055,
            "back_fixture_z_min": 1.28,
            "back_fixture_wing_x_min": 0.18,
            "back_fixture_wing_z_min": 1.42,
            "protect_front_tabard": True,
            "front_tabard_x": 0.155,
            "front_tabard_z_min": 0.22,
            "front_tabard_y_offset": -0.025,
            "protect_back_cloak": True,
            "back_cloak_x_max": 0.28,
            "back_cloak_y_offset": 0.042,
            "back_cloak_z_min": 0.14,
            "left_wing": False,
        },
    },
    # Canary B — Clean A-Pose _Rigged.blend
    "Class_13_CavaleiroVazio": {
        "class_id": "cavaleiro_vazio",
        "model_stem": "Class_13_CavaleiroVazio",
        "subdir": "Classes",
        "source_type": "blend",
        "source_path": "BlenderSource/Characters/RiggedClasses/Class_13_CavaleiroVazio_Rigged.blend",
        "out_blend": "BlenderSource/Characters/RiggedClasses/Class_13_CavaleiroVazio_Rigged.blend",
        "out_fbx": "Game/Assets/Resources/Models/Characters/Classes/Class_13_CavaleiroVazio.fbx",
        "idle_fbx": "Game/Assets/Resources/Animations/Hero/Idle_Authored_cavaleiro_vazio.fbx",
        "albedo": "Game/Assets/Resources/Models/Characters/Classes/Textures/Class_13_CavaleiroVazio_albedo.png",
        "target_height": 1.80,
        "rescale_height": False,
        "recenter_xy": True,
        "arm_height_override": 1.80,
        "mode": "apose",
        "arm_detect_y_max": 0.065,
        "arm_z_top_margin": 0.10,
        "upper_arm_sigma": 0.075,
        "arm_capsule_radius": 0.135,
        "forearm_capsule_radius": 0.120,
        "hand_capsule_radius": 0.125,
        "arm_back_y_margin": 0.065,
        "surgical_ops": [
            {
                "op": "weld_fill_decimate",
                "stage": "post_decimate",
                "weld_dist": 0.0018,
                "clean_fins": True,
                "fill_holes_sides": 12,
                "target_tris": None,
            }
        ],
        "cloth_masks": {
            "feather_m": 0.075,
            "rigid_head": True,
            "head_x_max": 0.145,
            "head_y_max": 0.11,
            "protect_pauldrons": False,
            "protect_front_tabard": True,
            "front_tabard_x": 0.14,
            "front_tabard_z_min": 0.24,
            "front_tabard_y_offset": -0.035,
            "protect_back_cloak": True,
            "back_cloak_x_max": 0.45,
            "back_cloak_y_min": 0.085,
            "back_cloak_y_offset": 0.050,
            "back_cloak_z_min": 0.14,
            "back_cloak_z_top_offset": -0.14,
            "left_wing": False,
        },
    },
}

# Backwards-compatible alias
CHARACTER_PROFILES = BUILTIN_CHARACTER_PROFILES


def parse_args(argv):
    parser = argparse.ArgumentParser(description="PlanetExplorer Arcana Character Rig Repair CLI (F1/F2/F3)")
    parser.add_argument("--target", type=str, help="Target model_stem (Class_01_BioAlquimista), class_id (bio_alquimista), or index (01)")
    parser.add_argument("--profile-json", type=str, default=None, help="Optional JSON profile override file")
    parser.add_argument("--out-dir", type=str, default=None, help="Output directory override for .fbx and _Rigged.blend (ideal for /tmp canaries)")
    parser.add_argument("--out-fbx", type=str, default=None, help="Explicit output .fbx path override")
    parser.add_argument("--out-blend", type=str, default=None, help="Explicit output _Rigged.blend path override")
    parser.add_argument("--render", type=str, default=None, help="Optional Rest T-Pose 6-view PNG output path")
    parser.add_argument("--metrics-out", type=str, default=None, help="Optional JSON telemetry output path")
    parser.add_argument("--skip-blend", action="store_true", help="Skip saving _Rigged.blend file")
    parser.add_argument("--no-meta-reset", action="store_true", help="Do not touch existing .fbx.meta humanDescription")
    parser.add_argument("--list-targets", action="store_true", help="Print all discovered profile targets and exit")
    return parser.parse_args(argv)


def main(argv=None) -> int:
    if argv is None:
        argv = sys.argv[sys.argv.index("--") + 1 :] if "--" in sys.argv else []
    args = parse_args(argv)

    try:
        profiles, alias_map = discover_rig_profiles(BUILTIN_CHARACTER_PROFILES, profile_json_path=args.profile_json)

        if args.list_targets:
            for stem in sorted(profiles):
                p = profiles[stem]
                print(f"{stem:30s} class_id={p.get('class_id'):20s} source_type={p.get('source_type', 'auto'):8s} src={p.get('source_path')}")
            return 0

        if not args.target:
            print("ERROR: --target is required (or pass --list-targets).", file=sys.stderr)
            return 2

        # Hard exclusion check BEFORE profile lookup (covers target, --out-fbx, --out-blend, --metrics-out, --render)
        assert_not_excluded(
            args.target,
            out_fbx=args.out_fbx,
            out_blend=args.out_blend,
            metrics_out=args.metrics_out,
            render_out=args.render,
        )

        resolved_stem = alias_map.get(args.target) or alias_map.get(args.target.strip().lower())
        if not resolved_stem or resolved_stem not in profiles:
            print(
                f"ERROR: Unknown target '{args.target}'. Known stems: {sorted(profiles.keys())}",
                file=sys.stderr,
            )
            return 2

        profile = profiles[resolved_stem]
        model_stem = profile["model_stem"]

        # Output path precedence: --out-fbx/--out-blend > --out-dir > profile defaults
        out_fbx = args.out_fbx
        out_blend = args.out_blend
        if args.out_dir:
            if not out_fbx:
                out_fbx = os.path.join(args.out_dir, f"{model_stem}.fbx")
            if not out_blend:
                out_blend = os.path.join(args.out_dir, f"{model_stem}_Rigged.blend")
            assert_not_excluded(
                model_stem,
                out_fbx=out_fbx,
                out_blend=out_blend,
                metrics_out=args.metrics_out,
                render_out=args.render,
            )
            os.makedirs(args.out_dir, exist_ok=True)
        else:
            assert_not_excluded(
                model_stem,
                out_fbx=out_fbx,
                out_blend=out_blend,
                metrics_out=args.metrics_out,
                render_out=args.render,
            )

        repair_character(
            profile=profile,
            out_fbx=out_fbx,
            out_blend=out_blend,
            render_out=args.render,
            metrics_out=args.metrics_out,
            skip_blend=bool(args.skip_blend),
            no_meta_reset=bool(args.no_meta_reset),
        )
        return 0
    except PermissionError as exc:
        print(f"ERROR (PERMISSION): {exc}", file=sys.stderr)
        return 2
    except ValueError as exc:
        print(f"ERROR: {exc}", file=sys.stderr)
        return 2


if __name__ == "__main__":
    raise SystemExit(main())
