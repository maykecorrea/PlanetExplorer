#!/usr/bin/env python3
"""
Reproducible CLI driver for the 11 BioCyber anatomical multi-joint mount rigs.

Extracts clean un-rigged static source FBXs from git commit ``ff32d489a`` into a
temporary directory, places ``BlenderSource/Scripts`` on ``sys.path`` /
``PYTHONPATH``, and invokes each per-mount recipe in
``BlenderSource/Scripts/mount_recipes/`` via headless Blender 4.0.2
(stripping pyenv shims so Blender uses its bundled/system numpy).

This script NEVER reads or modifies any ``.fbx.meta`` file.
It supersedes ``rig_animate_mounts_part2.py`` (and the 4 BioCyber creature
mounts formerly in ``rig_animate_mounts_part1.py``) for anatomical creature
rigs. Note: PR #106 (mira) owns the 3 hover vehicles in
``rig_animate_mounts_part1.py``:
  - mount_anu_solaris_skiff
  - mount_anu_zephyr_speeder
  - mount_void_prism_drill

Anatomical bone/leg architecture across all 11 BioCyber creature mounts
(all share Armature, 30 fps, Legacy Idle [1..61], Run [1..31], Fly [1..41]):

  1. mount_anu_khor_lupine (26 bones)
     Core: Root -> Spine_Rear -> Spine_Mid -> Chest -> Neck_1 -> Neck_2 -> Head
     Tail: Tail_1..3 (under Spine_Rear)
     Legs: 4x4-seg quadruped (Leg_FL_1..4, Leg_FR_1..4 under Chest;
           Leg_BL_1..4, Leg_BR_1..4 under Spine_Rear)

  2. mount_chrono_prism_steed (26 bones)
     Core: Root -> Spine_Rear -> Spine_Mid -> Chest -> Neck_1 -> Neck_2 -> Head
     Tail: Tail_1..3 (under Spine_Rear)
     Legs: 4x4-seg crystal steed (Leg_FL_1..4, Leg_FR_1..4 under Chest;
           Leg_BL_1..4, Leg_BR_1..4 under Spine_Rear)

  3. mount_mycelium_stag (33 bones)
     Core: Root -> Spine_Rear -> Spine_Mid -> Chest -> Neck_1 -> Neck_2 -> Head
     Tail: Tail_1..2 (under Spine_Rear)
     Legs: 6x4-seg hexapod stag (Leg_FL/FR_1..4 under Chest;
           Leg_ML/MR_1..4 under Spine_Mid; Leg_BL/BR_1..4 under Spine_Rear)

  4. mount_solar_comet_steed (12 bones)
     Core: Root -> Body -> Neck -> Head
     Flames: Flame_L_1..2, Flame_R_1..2 (under Body)
     Tail: Tail_1..4 (under Body)
     Legs: 0 (legless solar comet glider)

  5. mount_eclipse_strider (27 bones)
     Core: Root -> Spine_Rear -> Spine_Mid -> Chest -> Neck -> Head -> HaloRing
     Tail: Tail_1..2 (under Spine_Rear)
     Legs: 6x3-seg hexapod strider (Leg_FL/FR_1..3 under Chest;
           Leg_ML/MR_1..3 under Spine_Mid; Leg_BL/BR_1..3 under Spine_Rear)

  6. mount_spectral_aurora_steed (16 bones)
     Core: Root -> Spine -> Chest -> Neck_1 -> Neck_2 -> Head
     Tail: Tail_1..4 (under Spine)
     Legs: 2x3-seg equine forelegs (Leg_FL_1..3, Leg_FR_1..3 under Chest)

  7. mount_astral_siren_leviathan (17 bones)
     Core: Root -> Body -> Torso -> Head -> Hair_1..3
     Arms: Arm_L_1..2, Arm_R_1..2 (under Torso)
     Tail: Tail_1..4, LowerCoil_1..2 (both under Body; LowerCoil_1 FK-synced
           per frame to Tail_4 tip)
     Legs: 0 (aquatic coiled serpent mount)

  8. mount_anu_draco_seraph (28 bones)
     Core: Root -> Spine_Rear -> Spine_Mid -> Chest -> Neck_1 -> Neck_2 -> Head
     Tail: Tail_1..3 (under Spine_Rear)
     Wings: Wing_L_1..3, Wing_R_1..3 (under Chest)
     Legs: 4x3-seg winged dragon quadruped (Leg_FL/FR_1..3 under Chest;
           Leg_BL/BR_1..3 under Spine_Rear)

  9. mount_cosmic_macaw (19 bones)
     Core: Root -> Body -> Neck -> Head
     Tail: Tail_1..3 (under Body)
     Wings: Wing_L_1..3, Wing_R_1..3 (under Body)
     Talons: 2x3-seg tucked talons (Talon_L_1..3, Talon_R_1..3 under Body)

  10. mount_nebula_pegasus (28 bones)
      Core: Root -> Spine_Rear -> Spine_Mid -> Chest -> Neck_1 -> Neck_2 -> Head
      Tail: Tail_1..3 (under Spine_Rear)
      Wings: Wing_L_1..3, Wing_R_1..3 (under Chest)
      Legs: 4x3-seg winged steed fin-legs (Leg_FL/FR_1..3 under Chest;
            Leg_BL/BR_1..3 under Spine_Rear)

  11. mount_capy_serafim (22 bones)
      Core: Root -> Spine -> Chest -> Neck -> Head; Rump <- Spine
      Wings: Wing_L_1..2, Wing_R_1..2 (under Spine)
      Legs: 4x3-seg winged quadruped (Leg_FL/FR_1..3 under Chest;
            Leg_BL/BR_1..3 under Rump)

Environment variables passed to each recipe:
  MOUNT_CLEAN_SRC_DIR  temp directory holding extracted static FBXs
  MOUNT_SRC_FBX        exact input static FBX path for the active mount
  MOUNT_OUT_FBX        exact output FBX path under Game/Assets/Resources/Models/Mounts/
  MOUNT_QA_DIR         directory for rendered QA contact sheets
  MOUNT_QA_PNG         exact primary QA PNG path for the active mount
  MOUNT_TEX_DIR        texture directory under Game/Assets/Resources/Textures/Mounts/

Usage:
  python3 BlenderSource/Scripts/re_rig_mounts_anatomical_aaa.py
  python3 BlenderSource/Scripts/re_rig_mounts_anatomical_aaa.py --only mount_anu_khor_lupine
  python3 BlenderSource/Scripts/re_rig_mounts_anatomical_aaa.py --qa-dir /path/to/qa
"""

from __future__ import annotations

import argparse
import os
import subprocess
import sys
import tempfile
from pathlib import Path
from typing import Dict, List

SCRIPTS_DIR = Path(__file__).resolve().parent
REPO_ROOT = SCRIPTS_DIR.parents[1]
RECIPES_DIR = SCRIPTS_DIR / "mount_recipes"
MODELS_REL_DIR = Path("Game") / "Assets" / "Resources" / "Models" / "Mounts"
MODELS_DIR = REPO_ROOT / MODELS_REL_DIR
TEX_DIR = REPO_ROOT / "Game" / "Assets" / "Resources" / "Textures" / "Mounts"

CLEAN_SOURCE_COMMIT = "ff32d489a"
DEFAULT_BLENDER_BIN = os.environ.get("BLENDER_BIN", "/usr/bin/blender")

MOUNT_IDS: List[str] = [
    "mount_anu_khor_lupine",
    "mount_chrono_prism_steed",
    "mount_mycelium_stag",
    "mount_solar_comet_steed",
    "mount_eclipse_strider",
    "mount_spectral_aurora_steed",
    "mount_astral_siren_leviathan",
    "mount_anu_draco_seraph",
    "mount_cosmic_macaw",
    "mount_nebula_pegasus",
    "mount_capy_serafim",
]


def build_blender_env(
    clean_src_dir: Path,
    src_fbx: Path,
    out_fbx: Path,
    qa_dir: Path,
    mount_id: str,
) -> Dict[str, str]:
    """Build subprocess environment with pyenv stripped and script/path vars set."""
    env = os.environ.copy()
    env.pop("PYENV_VERSION", None)
    env.pop("PYENV_ROOT", None)

    path_parts = [p for p in env.get("PATH", "").split(":") if p and "pyenv" not in p]
    env["PATH"] = ":".join(path_parts)

    existing_pp = env.get("PYTHONPATH", "")
    scripts_str = str(SCRIPTS_DIR)
    env["PYTHONPATH"] = f"{scripts_str}:{existing_pp}" if existing_pp else scripts_str

    env["MOUNT_CLEAN_SRC_DIR"] = str(clean_src_dir)
    env["MOUNT_SRC_FBX"] = str(src_fbx)
    env["MOUNT_OUT_FBX"] = str(out_fbx)
    env["MOUNT_QA_DIR"] = str(qa_dir)
    env["MOUNT_QA_PNG"] = str(qa_dir / f"{mount_id}_qa.png")
    env["MOUNT_TEX_DIR"] = str(TEX_DIR)
    return env


def extract_clean_static_fbx(commit: str, mount_id: str, dest_dir: Path) -> Path:
    """Extract clean un-rigged static FBX bytes from git commit into dest_dir."""
    git_path = (MODELS_REL_DIR / f"{mount_id}.fbx").as_posix()
    spec = f"{commit}:{git_path}"
    proc = subprocess.run(
        ["git", "show", spec],
        cwd=str(REPO_ROOT),
        stdout=subprocess.PIPE,
        stderr=subprocess.PIPE,
        check=False,
    )
    if proc.returncode != 0:
        err = proc.stderr.decode("utf-8", errors="replace").strip()
        raise RuntimeError(f"Failed to extract {spec}: {err}")
    data = proc.stdout
    if not data.startswith(b"Kaydara FBX Binary"):
        raise RuntimeError(
            f"Extracted {spec} is not a Kaydara FBX Binary ({len(data)} bytes)"
        )
    out_path = dest_dir / f"{mount_id}.fbx"
    out_path.write_bytes(data)
    return out_path


def run_recipe(
    blender_bin: str,
    mount_id: str,
    clean_src_dir: Path,
    src_fbx: Path,
    qa_dir: Path,
) -> None:
    """Run one mount recipe headlessly under Blender 4.0.2."""
    recipe_path = RECIPES_DIR / f"{mount_id}.py"
    if not recipe_path.is_file():
        raise FileNotFoundError(f"Recipe not found: {recipe_path}")

    out_fbx = MODELS_DIR / f"{mount_id}.fbx"
    env = build_blender_env(clean_src_dir, src_fbx, out_fbx, qa_dir, mount_id)
    cmd = [
        blender_bin,
        "--background",
        "--python-exit-code",
        "1",
        "--python",
        str(recipe_path),
    ]
    print(f"[re-rig] Running {mount_id} -> {out_fbx}")
    subprocess.run(cmd, cwd=str(REPO_ROOT), env=env, check=True)
    if not out_fbx.is_file() or out_fbx.stat().st_size == 0:
        raise RuntimeError(f"Expected non-empty output FBX missing: {out_fbx}")
    print(f"[re-rig] Finished {mount_id} ({out_fbx.stat().st_size} bytes)")


def parse_args(argv: List[str] | None = None) -> argparse.Namespace:
    parser = argparse.ArgumentParser(
        description=(
            "Re-rig and animate the 11 BioCyber creature mounts from clean "
            f"static source FBXs at commit {CLEAN_SOURCE_COMMIT} without touching .fbx.meta."
        )
    )
    parser.add_argument(
        "--only",
        choices=MOUNT_IDS,
        default=None,
        help="Optional single mount ID to process (runs all 11 if omitted).",
    )
    parser.add_argument(
        "--qa-dir",
        type=Path,
        default=None,
        help=(
            "Optional directory for rendered QA contact sheets "
            "(defaults to <tempdir>/mounts_qa)."
        ),
    )
    parser.add_argument(
        "--source-commit",
        default=CLEAN_SOURCE_COMMIT,
        help=f"Git commit containing clean un-rigged static FBXs (default: {CLEAN_SOURCE_COMMIT}).",
    )
    parser.add_argument(
        "--blender",
        default=DEFAULT_BLENDER_BIN,
        help=f"Path to Blender 4.0.2 binary (default: {DEFAULT_BLENDER_BIN}).",
    )
    return parser.parse_args(argv)


def main(argv: List[str] | None = None) -> int:
    args = parse_args(argv)
    targets = [args.only] if args.only else list(MOUNT_IDS)
    qa_dir = (
        args.qa_dir.expanduser().resolve()
        if args.qa_dir is not None
        else Path(tempfile.gettempdir()) / "mounts_qa"
    )
    qa_dir.mkdir(parents=True, exist_ok=True)

    if not Path(args.blender).is_file():
        raise FileNotFoundError(f"Blender binary not found: {args.blender}")

    print(
        f"[re-rig] Targets ({len(targets)}): {', '.join(targets)} | "
        f"source={args.source_commit} | qa_dir={qa_dir} | .fbx.meta=UNTOUCHED"
    )

    with tempfile.TemporaryDirectory(prefix="planet_mounts_clean_src_") as tmp:
        clean_src_dir = Path(tmp)
        for mount_id in targets:
            src_fbx = extract_clean_static_fbx(args.source_commit, mount_id, clean_src_dir)
            run_recipe(args.blender, mount_id, clean_src_dir, src_fbx, qa_dir)

    print(
        f"[re-rig] Complete: {len(targets)} mount(s) rebuilt from {args.source_commit}. "
        "No .fbx.meta files were modified."
    )
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
