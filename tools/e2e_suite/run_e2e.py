#!/usr/bin/env python3
"""PlanetExplorer Master Offline E2E Verification Runner.

CLI:
  python3 tools/e2e_suite/run_e2e.py \
    --tier {1,2,3,4,all} \
    [--json <path>] \
    [--md <path>] \
    [--filter <substring>] \
    [--skip-blender]

Exit codes (TEST_INFRA.md §4.2):
  0 : total > 0 and failed == 0 and errored == 0 and skipped == 0
  1 : failed > 0 and errored == 0
  2 : errored > 0 or total == 0 (or invalid CLI / plugin load error)
  3 : total > 0 and failed == 0 and errored == 0 and skipped > 0
"""

from __future__ import annotations

import argparse
import datetime
import importlib.util
import json
import shutil
import signal
import subprocess
import sys
sys.dont_write_bytecode = True
import tempfile
import time
import traceback
from pathlib import Path
from typing import Any, Dict, List, Optional, Tuple

SUITE_DIR = Path(__file__).resolve().parent
ENGINES_DIR = SUITE_DIR / "engines"
TIERS_DIR = SUITE_DIR / "tiers"
REPO_ROOT = SUITE_DIR.parent.parent

for _p in (str(SUITE_DIR), str(ENGINES_DIR)):
    if _p not in sys.path:
        sys.path.insert(0, _p)


def load_local_module(module_name: str, file_path: Path):
    """Load a local Python module deterministically by absolute path without __init__.py."""
    if module_name in sys.modules:
        return sys.modules[module_name]
    spec = importlib.util.spec_from_file_location(module_name, str(file_path))
    if spec is None or spec.loader is None:
        raise ImportError(f"Cannot build module spec for {module_name} at {file_path}")
    mod = importlib.util.module_from_spec(spec)
    sys.modules[module_name] = mod
    spec.loader.exec_module(mod)
    return mod


e2e_models = load_local_module("e2e_models", SUITE_DIR / "e2e_models.py")
asset_media_engine = load_local_module("asset_media_engine", ENGINES_DIR / "asset_media_engine.py")
blender_engine = load_local_module("blender_engine", ENGINES_DIR / "blender_engine.py")
csharp_engine = load_local_module("csharp_engine", ENGINES_DIR / "csharp_engine.py")

BLENDER_MODE_RANK = e2e_models.BLENDER_MODE_RANK
ExecutedTestRecord = e2e_models.ExecutedTestRecord
RunContext = e2e_models.RunContext
SuiteRegistry = e2e_models.SuiteRegistry
TestResult = e2e_models.TestResult

TIER_PLUGINS: Tuple[Tuple[str, Path], ...] = (
    ("tier1_features", TIERS_DIR / "tier1_features.py"),
    ("tier2_boundaries", TIERS_DIR / "tier2_boundaries.py"),
    ("tier3_pairwise", TIERS_DIR / "tier3_pairwise.py"),
    ("tier4_scenarios", TIERS_DIR / "tier4_scenarios.py"),
)


def get_repo_head() -> str:
    try:
        proc = subprocess.run(
            ["git", "rev-parse", "--short", "HEAD"],
            cwd=str(REPO_ROOT),
            capture_output=True,
            text=True,
            timeout=5,
        )
        if proc.returncode == 0:
            val = proc.stdout.strip()
            if val:
                return val
    except Exception:
        pass
    return "unknown"


def compute_exit_code(total: int, failed: int, errored: int, skipped: int) -> int:
    if errored > 0 or total == 0:
        return 2
    if failed > 0:
        return 1
    if skipped > 0:
        return 3
    return 0


def _bucket_counts(records: List[Any], key_fn) -> Dict[str, Dict[str, int]]:
    buckets: Dict[str, Dict[str, int]] = {}
    for rec in records:
        k = str(key_fn(rec))
        if k not in buckets:
            buckets[k] = {"total": 0, "passed": 0, "failed": 0, "errored": 0, "skipped": 0}
        b = buckets[k]
        b["total"] += 1
        if rec.status == "PASS":
            b["passed"] += 1
        elif rec.status == "FAIL":
            b["failed"] += 1
        elif rec.status == "ERROR":
            b["errored"] += 1
        elif rec.status == "SKIPPED":
            b["skipped"] += 1
    return {k: buckets[k] for k in sorted(buckets.keys())}


def build_report_payload(
    *,
    timestamp_utc: str,
    repo_head: str,
    tier_arg: str,
    filter_arg: Optional[str],
    skip_blender: bool,
    duration_seconds: float,
    records: List[Any],
) -> Dict[str, Any]:
    total = len(records)
    passed = sum(1 for r in records if r.status == "PASS")
    failed = sum(1 for r in records if r.status == "FAIL")
    errored = sum(1 for r in records if r.status == "ERROR")
    skipped = sum(1 for r in records if r.status == "SKIPPED")
    exit_code = compute_exit_code(total, failed, errored, skipped)

    return {
        "schema_version": "1.0",
        "timestamp_utc": timestamp_utc,
        "repo_head": repo_head,
        "tier_arg": tier_arg,
        "filter": filter_arg,
        "skip_blender": bool(skip_blender),
        "duration_seconds": round(duration_seconds, 3),
        "exit_code": exit_code,
        "summary": {
            "total": total,
            "passed": passed,
            "failed": failed,
            "errored": errored,
            "skipped": skipped,
            "by_tier": _bucket_counts(records, lambda r: str(r.tier)),
            "by_area": _bucket_counts(records, lambda r: r.area),
            "by_engine": _bucket_counts(records, lambda r: r.engine),
        },
        "tests": [r.to_dict() for r in records],
    }


def _esc_md(text: str) -> str:
    return (text or "").replace("|", "\\|").replace("\r\n", " ").replace("\n", " ")


def render_markdown_report(payload: Dict[str, Any]) -> str:
    s = payload["summary"]
    lines: List[str] = [
        "# PlanetExplorer E2E Verification Report",
        "",
        f"- **Timestamp (UTC):** `{payload['timestamp_utc']}`",
        f"- **Repo HEAD:** `{payload['repo_head']}`",
        f"- **Tier:** `{payload['tier_arg']}`",
        f"- **Filter:** `{payload['filter']}`",
        f"- **Skip Blender:** `{payload['skip_blender']}`",
        f"- **Duration:** `{payload['duration_seconds']:.2f}s`",
        f"- **Exit Code:** `{payload['exit_code']}`",
        "",
    ]
    if payload["skip_blender"]:
        lines.extend(
            [
                "> **WARNING:** `--skip-blender` was enabled. Blender-dependent tests were marked `SKIPPED` (official release gate requires full Blender execution).",
                "",
            ]
        )

    lines.extend(
        [
            "## Executive Scorecard",
            "",
            "| Total | Passed | Failed | Errored | Skipped | Exit Code |",
            "|---:|---:|---:|---:|---:|---:|",
            f"| {s['total']} | {s['passed']} | {s['failed']} | {s['errored']} | {s['skipped']} | {payload['exit_code']} |",
            "",
        ]
    )

    def add_breakdown(title: str, col_name: str, data: Dict[str, Dict[str, int]]) -> None:
        lines.extend(
            [
                f"## {title}",
                "",
                f"| {col_name} | Total | Passed | Failed | Errored | Skipped |",
                "|---|---:|---:|---:|---:|---:|",
            ]
        )
        for key, vals in data.items():
            lines.append(
                f"| `{_esc_md(key)}` | {vals['total']} | {vals['passed']} | {vals['failed']} | {vals['errored']} | {vals['skipped']} |"
            )
        lines.append("")

    add_breakdown("Breakdown By Tier", "Tier", s["by_tier"])
    add_breakdown("Breakdown By Area", "Area", s["by_area"])
    add_breakdown("Breakdown By Engine", "Engine", s["by_engine"])

    lines.extend(
        [
            "## Test-by-Test Results",
            "",
            "| ID | Tier | Area | Features | Engine | Status | Progressive | Duration (ms) | Name & Diagnostic |",
            "|---|---:|---|---|---|---|---|---:|---|",
        ]
    )
    for t in payload["tests"]:
        feats = ", ".join(t["features"])
        desc = f"**{_esc_md(t['name'])}** — {_esc_md(t['message'])}"
        lines.append(
            f"| `{t['id']}` | {t['tier']} | `{_esc_md(t['area'])}` | `{_esc_md(feats)}` | `{_esc_md(t['engine'])}` | **{t['status']}** | `{_esc_md(t['progressive_expectation'])}` | {t['duration_ms']} | {desc} |"
        )
    lines.append("")
    return "\n".join(lines)


def write_reports(payload: Dict[str, Any], json_path: Optional[str], md_path: Optional[str]) -> None:
    if json_path:
        jp = Path(json_path)
        jp.parent.mkdir(parents=True, exist_ok=True)
        jp.write_text(json.dumps(payload, indent=2), encoding="utf-8")
    if md_path:
        mp = Path(md_path)
        mp.parent.mkdir(parents=True, exist_ok=True)
        mp.write_text(render_markdown_report(payload), encoding="utf-8")


def parse_args(argv: List[str]) -> argparse.Namespace:
    parser = argparse.ArgumentParser(
        prog="run_e2e.py",
        description="PlanetExplorer Offline E2E Verification Suite",
    )
    parser.add_argument(
        "--tier",
        choices=("1", "2", "3", "4", "all"),
        default="all",
        help="Tier to execute (1, 2, 3, 4, or all)",
    )
    parser.add_argument("--json", dest="json_path", default=None, help="Output JSON report path")
    parser.add_argument("--md", dest="md_path", default=None, help="Output Markdown report path")
    parser.add_argument("--filter", dest="filter_substr", default=None, help="Case-insensitive substring filter")
    parser.add_argument("--skip-blender", action="store_true", default=False, help="Skip Blender tests (exits 3 if all other tests pass)")
    return parser.parse_args(argv)


def main(argv: Optional[List[str]] = None) -> int:
    args = parse_args(sys.argv[1:] if argv is None else argv)
    run_t0 = time.perf_counter()
    timestamp_utc = datetime.datetime.now(datetime.timezone.utc).strftime("%Y-%m-%dT%H:%M:%SZ")
    repo_head = get_repo_head()

    tmp_dir: Optional[Path] = None
    prev_sigterm = None
    sigterm_installed = False

    def _handle_sigterm(signum: int, frame: Any) -> None:
        raise SystemExit(143)

    try:
        try:
            prev_sigterm = signal.signal(signal.SIGTERM, _handle_sigterm)
            sigterm_installed = True
        except (ValueError, OSError, AttributeError):
            pass
        tmp_dir = Path(tempfile.mkdtemp(prefix="pe_e2e_"))
        registry = SuiteRegistry()
        for mod_name, plugin_path in TIER_PLUGINS:
            if not plugin_path.is_file():
                continue
            mod = load_local_module(mod_name, plugin_path)
            if not hasattr(mod, "register") or not callable(mod.register):
                raise RuntimeError(f"Tier plugin {plugin_path} missing callable register(registry)")
            mod.register(registry)

        selected = registry.select(args.tier, args.filter_substr)
        if not selected:
            payload = build_report_payload(
                timestamp_utc=timestamp_utc,
                repo_head=repo_head,
                tier_arg=args.tier,
                filter_arg=args.filter_substr,
                skip_blender=args.skip_blender,
                duration_seconds=time.perf_counter() - run_t0,
                records=[],
            )
            write_reports(payload, args.json_path, args.md_path)
            print(
                f"[E2E] No tests matched --tier={args.tier} --filter={args.filter_substr!r} (exit 2)",
                file=sys.stderr,
            )
            return 2

        ctx = RunContext(
            repo_root=REPO_ROOT,
            suite_dir=SUITE_DIR,
            tmp_dir=tmp_dir,
            skip_blender=args.skip_blender,
            meta=asset_media_engine.MetaCache(REPO_ROOT),
            static=asset_media_engine.StaticEngine(REPO_ROOT),
            media=asset_media_engine.MediaEngine(REPO_ROOT, tmp_dir),
            node=asset_media_engine.NodeServerEngine(REPO_ROOT),
            blender=blender_engine.BlenderEngine(REPO_ROOT, SUITE_DIR, tmp_dir),
            csharp=csharp_engine.CSharpEngine(REPO_ROOT, SUITE_DIR, tmp_dir),
        )

        # Phase 3: Upfront single-process Blender batch collection & mode upgrade
        if not args.skip_blender:
            merged_modes: Dict[str, str] = {}
            for spec in selected:
                req_items: List[Dict[str, str]] = list(spec.blender_requests)
                if spec.blender_requests_fn is not None:
                    try:
                        dyn = spec.blender_requests_fn(ctx)
                        if dyn:
                            req_items.extend(dyn)
                    except Exception as exc:
                        ctx.manifest_errors[spec.id] = f"{type(exc).__name__}: {exc}"
                        continue
                for item in req_items:
                    rel = ctx.norm_rel(item.get("path", ""))
                    if not rel:
                        continue
                    mode = str(item.get("mode", "full")).lower()
                    if mode not in BLENDER_MODE_RANK:
                        mode = "full"
                    prev = merged_modes.get(rel)
                    if prev is None or BLENDER_MODE_RANK[mode] > BLENDER_MODE_RANK[prev]:
                        merged_modes[rel] = mode

            if merged_modes:
                batch_reqs = [{"path": p, "mode": m} for p, m in sorted(merged_modes.items())]
                b_res, b_err = ctx.blender.run_batch(batch_reqs)
                ctx.blender_results = b_res
                ctx.blender_batch_error = b_err

        # Phase 4: Upfront single Core compile, Harness batch, and Pure-Core EditMode batch
        active_specs = [
            s for s in selected if not (args.skip_blender and s.needs_blender())
        ]
        requested_csharp_ids: List[str] = []
        seen_cid = set()
        for spec in active_specs:
            for cid in spec.all_csharp_ids():
                if cid not in seen_cid:
                    seen_cid.add(cid)
                    requested_csharp_ids.append(cid)

        needs_editmode = any(s.needs_editmode() for s in active_specs)
        needs_core = any(s.needs_core_build() for s in active_specs)

        if needs_core:
            core_build = ctx.csharp.ensure_core_built()
            if core_build["ok"]:
                if requested_csharp_ids:
                    cs_res, cs_err = ctx.csharp.run_harness_ids(requested_csharp_ids)
                    ctx.csharp_results = cs_res
                    ctx.csharp_batch_error = cs_err
                if needs_editmode:
                    ctx.editmode_result = ctx.csharp.run_pure_core_editmode()
            else:
                ctx.csharp_batch_error = "PlanetDiscover.Core.dll failed to compile under Roslyn C# 9.0"

        # Phase 5: Sequential test execution
        records: List[Any] = []
        for spec in selected:
            t0 = time.perf_counter()
            if args.skip_blender and spec.needs_blender():
                res = TestResult.skipped(
                    "Skipped because --skip-blender was passed (official M7 release gate requires full Blender execution)",
                    {"skip_blender": True},
                )
            elif spec.id in ctx.manifest_errors:
                res = TestResult.errored(f"blender_requests_fn error: {ctx.manifest_errors[spec.id]}")
            else:
                try:
                    res = spec.fn(ctx)
                    if not isinstance(res, TestResult):
                        res = TestResult.errored(f"Test returned non-TestResult: {type(res).__name__}")
                except Exception as exc:
                    res = TestResult.errored(
                        f"Unhandled exception: {type(exc).__name__}: {exc}",
                        {"traceback": traceback.format_exc(limit=8)},
                    )
            dur_ms = int(round((time.perf_counter() - t0) * 1000))
            records.append(
                ExecutedTestRecord(
                    id=spec.id,
                    tier=spec.tier,
                    area=spec.area,
                    features=list(spec.features),
                    engine=spec.engine,
                    name=spec.name,
                    progressive_expectation=spec.progressive_expectation,
                    status=res.status,
                    duration_ms=dur_ms,
                    message=res.message,
                    evidence=res.evidence,
                )
            )

        payload = build_report_payload(
            timestamp_utc=timestamp_utc,
            repo_head=repo_head,
            tier_arg=args.tier,
            filter_arg=args.filter_substr,
            skip_blender=args.skip_blender,
            duration_seconds=time.perf_counter() - run_t0,
            records=records,
        )
        write_reports(payload, args.json_path, args.md_path)

        s = payload["summary"]
        print(
            f"[E2E] tier={args.tier} total={s['total']} pass={s['passed']} "
            f"fail={s['failed']} error={s['errored']} skip={s['skipped']} "
            f"duration={payload['duration_seconds']:.2f}s exit={payload['exit_code']}"
        )
        return int(payload["exit_code"])
    except Exception as exc:
        print(f"[E2E FATAL] {type(exc).__name__}: {exc}", file=sys.stderr)
        traceback.print_exc(file=sys.stderr)
        return 2
    finally:
        if tmp_dir is not None:
            shutil.rmtree(tmp_dir, ignore_errors=True)
        if sigterm_installed and prev_sigterm is not None:
            try:
                signal.signal(signal.SIGTERM, prev_sigterm)
            except (ValueError, OSError, AttributeError):
                pass


if __name__ == "__main__":
    sys.exit(main())
