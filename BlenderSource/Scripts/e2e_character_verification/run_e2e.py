#!/usr/bin/python3 -B
"""Opaque-Box 4-Tier E2E Character Verification CLI for PlanetExplorer (21 Arcano Classes).

Usage:
  /usr/bin/python3 -B BlenderSource/Scripts/e2e_character_verification/run_e2e.py \
      --tier 1|2|3|4|all \
      --classes <csv|all|cibermonge> \
      [--render-dir <tmp_dir>] \
      [--json-out <tmp_json>] \
      [--repo-root <path>]
"""

import os
import sys

# Prevent any __pycache__ / .pyc creation before ANY local import!
sys.dont_write_bytecode = True
os.environ["PYTHONDONTWRITEBYTECODE"] = "1"


def _sanitized_system_env_bootstrap():
    env = dict(os.environ)
    for k in list(env.keys()):
        if k.startswith(("PYENV_", "_PYENV_")) or k in (
            "PYTHONHOME",
            "PYTHONPATH",
            "VIRTUAL_ENV",
            "CONDA_PREFIX",
        ):
            env.pop(k, None)
    path_parts = [
        p for p in env.get("PATH", "").split(os.pathsep) if p and "pyenv" not in p.lower()
    ]
    for req in ("/usr/local/bin", "/usr/bin", "/bin"):
        if req not in path_parts:
            path_parts.append(req)
    env["PATH"] = os.pathsep.join(path_parts)
    env["PYTHONDONTWRITEBYTECODE"] = "1"
    return env


# Auto-re-exec with system /usr/bin/python3 -B and sanitized PATH/PYENV_* so pyenv never leaks into Blender
def _ensure_system_python() -> None:
    if os.environ.get("_E2E_REEXEC_DONE") == "1":
        return
    needs_reexec = (
        os.path.realpath(sys.executable) != os.path.realpath("/usr/bin/python3")
        or any("pyenv" in p.lower() for p in os.environ.get("PATH", "").split(os.pathsep))
        or any(k.startswith(("PYENV_", "_PYENV_")) for k in os.environ)
    )
    if not needs_reexec:
        try:
            import numpy  # noqa: F401
            import yaml  # noqa: F401
            from PIL import Image  # noqa: F401
        except ImportError:
            needs_reexec = True
    if needs_reexec and os.path.isfile("/usr/bin/python3"):
        env = _sanitized_system_env_bootstrap()
        env["_E2E_REEXEC_DONE"] = "1"
        os.execve(
            "/usr/bin/python3",
            ["/usr/bin/python3", "-B", os.path.abspath(__file__)] + sys.argv[1:],
            env,
        )


_ensure_system_python()

import argparse
from collections import defaultdict
import json
from pathlib import Path
import shutil
import tempfile
import time
from typing import Dict, List

SUITE_ROOT = os.path.dirname(os.path.abspath(__file__))
if SUITE_ROOT not in sys.path:
    sys.path.insert(0, SUITE_ROOT)

from common import is_within as _is_within, validate_safe_output_path as _validate_safe_output_path
from common.cache_context import E2ECacheContext, TestResult
from common.constants import resolve_class_tokens
from tiers.tier1_feature_coverage import run_tier1
from tiers.tier2_boundary_cases import run_tier2
from tiers.tier3_pairwise import run_tier3
from tiers.tier4_scenarios import run_tier4


def _auto_detect_repo_root() -> str:
    cur = Path(SUITE_ROOT).resolve()
    for p in [cur] + list(cur.parents):
        if (p / "Game" / "Assets").is_dir() and (p / "BlenderSource").is_dir():
            return str(p)
    return str(Path.cwd().resolve())


def parse_args(argv: List[str]) -> argparse.Namespace:
    parser = argparse.ArgumentParser(
        description="Opaque-Box 4-Tier E2E Character Verification Suite for PlanetExplorer (21 Arcanos)."
    )
    parser.add_argument(
        "--tier",
        choices=("1", "2", "3", "4", "all"),
        default="all",
        help="Verification tier to execute (default: all).",
    )
    parser.add_argument(
        "--classes",
        default="all",
        help="Classes to test: 'all' (21 non-excluded targets), 'cibermonge' (excluded calibration benchmark), or CSV of class IDs/prefixes (e.g. sucateiro,11,tecela_neon).",
    )
    parser.add_argument(
        "--render-dir",
        default="",
        help="Temporary directory outside git repo & .agents/teamwork/ for Tier 4 contact sheets (auto mktemp -d cleaned on exit if omitted).",
    )
    parser.add_argument(
        "--json-out",
        default="",
        help="Optional output path (outside git repo & .agents/teamwork/) for structured JSON verification report.",
    )
    parser.add_argument(
        "--repo-root",
        default="",
        help="Repository root directory (defaults to auto-detected PlanetExplorer root).",
    )
    return parser.parse_args(argv)


def main(argv: List[str]) -> int:
    t_start = time.time()
    try:
        args = parse_args(argv)
    except SystemExit as exc:
        return int(exc.code) if isinstance(exc.code, int) else 2

    repo_root = Path(args.repo_root).expanduser().resolve() if args.repo_root else Path(_auto_detect_repo_root()).resolve()
    if not (repo_root / "Game" / "Assets").is_dir():
        print(f"[ERROR] Invalid --repo-root '{repo_root}': missing Game/Assets", file=sys.stderr)
        return 2

    try:
        selected_classes, is_calib = resolve_class_tokens(args.classes)
    except ValueError as exc:
        print(f"[ERROR] {exc}", file=sys.stderr)
        return 2

    auto_render_dir = False
    render_dir_path = None
    try:
        if args.render_dir:
            render_dir_path = _validate_safe_output_path(args.render_dir, "--render-dir", repo_root)
            render_dir_path.mkdir(parents=True, exist_ok=True)
        elif args.tier in ("4", "all"):
            tmp_r = tempfile.mkdtemp(prefix="e2e_char_renders_")
            os.chmod(tmp_r, 0o700)
            render_dir_path = Path(tmp_r)
            auto_render_dir = True

        json_out_path = None
        if args.json_out:
            json_out_path = _validate_safe_output_path(args.json_out, "--json-out", repo_root)
            json_out_path.parent.mkdir(parents=True, exist_ok=True)
    except (ValueError, OSError) as exc:
        print(f"[ERROR] {exc}", file=sys.stderr)
        return 2

    tiers_to_run = [1, 2, 3, 4] if args.tier == "all" else [int(args.tier)]
    mode_label = "BASELINE CALIBRATION (08 cibermonge — excluded benchmark)" if is_calib else f"TARGET VERIFICATION ({len(selected_classes)} class(es))"
    print("=" * 88)
    print("PlanetExplorer 21-Arcano Character Overhaul — Opaque-Box 4-Tier E2E Verification Suite")
    print("=" * 88)
    print(f"Repo root : {repo_root}")
    print(f"Mode      : {mode_label}")
    print(f"Classes   : {', '.join(f'{c.prefix}_{c.class_id}' for c in selected_classes)}")
    print(f"Tiers     : {', '.join(str(t) for t in tiers_to_run)}")
    if render_dir_path:
        print(f"Render dir: {render_dir_path} ({'auto-cleaned' if auto_render_dir else 'user-managed'})")
    print("-" * 88, flush=True)

    ctx = E2ECacheContext(
        repo_root=str(repo_root),
        selected_classes=selected_classes,
        is_cibermonge_calibration=is_calib,
        render_dir=str(render_dir_path) if render_dir_path else None,
    )

    all_results: List[TestResult] = []
    tier_runners = {
        1: ("Tier 1 — Feature Coverage (Isolated)", run_tier1),
        2: ("Tier 2 — Boundary & Corner Cases", run_tier2),
        3: ("Tier 3 — Cross-Feature Pairwise", run_tier3),
        4: ("Tier 4 — Real-World Class Selection Scenarios", run_tier4),
    }

    try:
        for tnum in tiers_to_run:
            tname, fn = tier_runners[tnum]
            t0 = time.time()
            print(f"\n>>> Running {tname} ...", flush=True)
            t_res = fn(ctx)
            dt = time.time() - t0
            all_results.extend(t_res)

            t_pass = sum(1 for r in t_res if r.passed)
            for r in t_res:
                tag = "PASS" if r.passed else "FAIL"
                print(f"  [{tag}] {r.test_id} [{r.feature_area}] {r.title}")
                if not r.passed:
                    for fl in r.failures[:6]:
                        print(f"         -> {fl}")
                    if len(r.failures) > 6:
                        print(f"         -> ... (+{len(r.failures) - 6} more failure(s))")
            print(f"<<< {tname}: {t_pass}/{len(t_res)} PASSED ({dt:.1f}s)", flush=True)

        # Summary by Tier & Feature Area
        total = len(all_results)
        passed = sum(1 for r in all_results if r.passed)
        failed = total - passed
        elapsed = time.time() - t_start

        by_tier: Dict[int, List[TestResult]] = defaultdict(list)
        by_fa: Dict[str, List[TestResult]] = defaultdict(list)
        for r in all_results:
            by_tier[r.tier].append(r)
            by_fa[r.feature_area].append(r)

        print("\n" + "=" * 88)
        print("E2E SUMMARY")
        print("=" * 88)
        for tnum in tiers_to_run:
            tr = by_tier[tnum]
            tp = sum(1 for r in tr if r.passed)
            print(f"  Tier {tnum}: {tp:>3}/{len(tr):<3} PASSED")
        print("-" * 88)
        for fa in sorted(by_fa.keys()):
            fr = by_fa[fa]
            fp = sum(1 for r in fr if r.passed)
            print(f"  {fa:<14}: {fp:>3}/{len(fr):<3} PASSED")
        print("-" * 88)
        overall = "PASS" if (failed == 0 and total > 0) else "FAIL"
        print(f"OVERALL: {overall} — {passed}/{total} tests passed ({failed} failed) in {elapsed:.1f}s")
        print("=" * 88)

        if json_out_path:
            payload = {
                "repo_root": str(repo_root),
                "mode": "calibration" if is_calib else "target",
                "classes": [c.class_id for c in selected_classes],
                "tiers_executed": tiers_to_run,
                "elapsed_seconds": round(elapsed, 2),
                "overall_passed": (failed == 0 and total > 0),
                "counts": {
                    "total": total,
                    "passed": passed,
                    "failed": failed,
                    "by_tier": {
                        str(t): {
                            "total": len(by_tier[t]),
                            "passed": sum(1 for r in by_tier[t] if r.passed),
                        }
                        for t in tiers_to_run
                    },
                },
                "results": [r.to_dict() for r in all_results],
            }
            with open(json_out_path, "w", encoding="utf-8") as f:
                json.dump(payload, f, indent=2)
            print(f"Structured JSON report written to: {json_out_path}")

        return 0 if (failed == 0 and total > 0) else 1
    finally:
        if auto_render_dir and render_dir_path and render_dir_path.exists():
            shutil.rmtree(render_dir_path, ignore_errors=True)


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
