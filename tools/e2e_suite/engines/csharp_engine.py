from __future__ import annotations

import json
import re
import shutil
import subprocess
import time
from pathlib import Path
from typing import Any, Dict, List, Optional, Sequence, Tuple

from asset_media_engine import lex_csharp_strip

FORBIDDEN_EDITMODE_RE = re.compile(
    r"\b(?:UnityEngine|UnityEditor|PlanetDiscover\.Presentation|"
    r"PlanetDiscover\.Backend|PlanetDiscover\.VaelMora|"
    r"PlanetDiscover\.Editor|TMPro|Unity\.Mathematics)\b"
)

COMMON_CSC_FLAGS = [
    "-nologo",
    "-langversion:9.0",
    "-nullable:disable",
    "-nowarn:1701,1702,0169,0414,0649",
]


def _detect_dotnet_toolchain() -> Tuple[str, str, Path, str]:
    dotnet_bin = (
        "/usr/lib/dotnet/dotnet"
        if Path("/usr/lib/dotnet/dotnet").is_file()
        else (shutil.which("dotnet") or "/usr/lib/dotnet/dotnet")
    )

    preferred_csc = Path("/usr/lib/dotnet/sdk/8.0.134/Roslyn/bincore/csc.dll")
    if preferred_csc.is_file():
        roslyn_csc = str(preferred_csc)
    else:
        found = sorted(Path("/usr/lib/dotnet/sdk").glob("*/Roslyn/bincore/csc.dll"))
        roslyn_csc = str(found[-1]) if found else str(preferred_csc)

    preferred_ref = Path("/usr/lib/dotnet/packs/Microsoft.NETCore.App.Ref/8.0.34/ref/net8.0")
    runtime_ver = "8.0.34"
    if preferred_ref.is_dir():
        ref_dir = preferred_ref
    else:
        found_refs = sorted(
            Path("/usr/lib/dotnet/packs/Microsoft.NETCore.App.Ref").glob("*/ref/net8.0")
        )
        if found_refs:
            ref_dir = found_refs[-1]
            runtime_ver = ref_dir.parent.parent.name
        else:
            ref_dir = preferred_ref

    return dotnet_bin, roslyn_csc, ref_dir, runtime_ver


class CSharpEngine:
    """Roslyn C# 9.0 Core compiler, auto-globbing Harness runner & pure-Core EditMode runner."""

    def __init__(self, repo_root: Path, suite_dir: Path, tmp_dir: Path) -> None:
        self.repo_root = repo_root
        self.suite_dir = suite_dir
        self.tmp_dir = tmp_dir
        self.dotnet_bin, self.roslyn_csc, self.net8_ref_dir, self.runtime_version = (
            _detect_dotnet_toolchain()
        )
        self._refs_rsp: Optional[Path] = None
        self.core_build: Optional[Dict[str, Any]] = None
        self.harness_build: Optional[Dict[str, Any]] = None
        self.editmode_result: Optional[Dict[str, Any]] = None

    def _ensure_refs_rsp(self) -> Tuple[Optional[Path], Optional[str]]:
        if self._refs_rsp is not None and self._refs_rsp.is_file():
            return self._refs_rsp, None
        if not self.net8_ref_dir.is_dir():
            return None, f".NET 8 ref assembly dir missing: {self.net8_ref_dir}"
        dlls = sorted(self.net8_ref_dir.glob("*.dll"))
        if not dlls:
            return None, f"No ref DLLs found in {self.net8_ref_dir}"
        refs_path = self.tmp_dir / "refs.rsp"
        refs_path.write_text(
            "\n".join(f'-r:"{d}"' for d in dlls) + "\n",
            encoding="utf-8",
        )
        self._refs_rsp = refs_path
        return refs_path, None

    @staticmethod
    def _parse_csc_diagnostics(output: str) -> Tuple[List[str], int]:
        error_lines: List[str] = []
        warning_count = 0
        for line in output.splitlines():
            s = line.strip()
            if ": error CS" in s or s.startswith("error CS"):
                error_lines.append(s)
            elif ": warning CS" in s or s.startswith("warning CS"):
                warning_count += 1
        return error_lines, warning_count

    def ensure_core_built(self) -> Dict[str, Any]:
        if self.core_build is not None:
            return self.core_build

        t0 = time.perf_counter()
        refs_rsp, ref_err = self._ensure_refs_rsp()
        if ref_err or refs_rsp is None:
            self.core_build = {
                "ok": False,
                "dll_path": None,
                "exit_code": -1,
                "file_count": 0,
                "error_lines": [ref_err or "Missing refs.rsp"],
                "warning_count": 0,
                "duration_ms": 0,
                "stdout": "",
                "stderr": ref_err or "",
            }
            return self.core_build

        core_dir = self.repo_root / "Game" / "Assets" / "Scripts" / "Core"
        cs_files = sorted(p for p in core_dir.rglob("*.cs") if p.is_file())
        core_rsp = self.tmp_dir / "core.rsp"
        core_rsp.write_text(
            "\n".join(f'"{p}"' for p in cs_files) + "\n",
            encoding="utf-8",
        )
        out_dll = self.tmp_dir / "PlanetDiscover.Core.dll"

        cmd = [
            self.dotnet_bin,
            self.roslyn_csc,
            *COMMON_CSC_FLAGS,
            "-target:library",
            f"@{refs_rsp}",
            f"-out:{out_dll}",
            f"@{core_rsp}",
        ]
        try:
            proc = subprocess.run(
                cmd,
                cwd=str(self.repo_root),
                capture_output=True,
                text=True,
                timeout=180,
            )
            combined = (proc.stdout or "") + "\n" + (proc.stderr or "")
            error_lines, warning_count = self._parse_csc_diagnostics(combined)
            ok = proc.returncode == 0 and out_dll.is_file() and out_dll.stat().st_size > 0
            self.core_build = {
                "ok": ok,
                "dll_path": str(out_dll) if out_dll.is_file() else None,
                "exit_code": proc.returncode,
                "file_count": len(cs_files),
                "error_lines": error_lines[:40],
                "warning_count": warning_count,
                "duration_ms": int(round((time.perf_counter() - t0) * 1000)),
                "stdout": (proc.stdout or "")[:2000],
                "stderr": (proc.stderr or "")[:2000],
            }
        except Exception as exc:
            self.core_build = {
                "ok": False,
                "dll_path": None,
                "exit_code": -1,
                "file_count": len(cs_files),
                "error_lines": [f"Roslyn invocation failed: {exc}"],
                "warning_count": 0,
                "duration_ms": int(round((time.perf_counter() - t0) * 1000)),
                "stdout": "",
                "stderr": str(exc),
            }
        return self.core_build

    def ensure_harness_built(self) -> Dict[str, Any]:
        if self.harness_build is not None:
            return self.harness_build

        t0 = time.perf_counter()
        core = self.ensure_core_built()
        if not core["ok"] or not core["dll_path"]:
            self.harness_build = {
                "ok": False,
                "dll_path": None,
                "source_files": [],
                "exit_code": -1,
                "error_lines": ["PlanetDiscover.Core.dll build failed"],
                "duration_ms": 0,
            }
            return self.harness_build

        refs_rsp, ref_err = self._ensure_refs_rsp()
        if ref_err or refs_rsp is None:
            self.harness_build = {
                "ok": False,
                "dll_path": None,
                "source_files": [],
                "exit_code": -1,
                "error_lines": [ref_err or "Missing refs.rsp"],
                "duration_ms": 0,
            }
            return self.harness_build

        harness_dir = self.suite_dir / "csharp_harness"
        cs_files = sorted(p for p in harness_dir.glob("*.cs") if p.is_file())
        harness_rsp = self.tmp_dir / "harness.rsp"
        harness_rsp.write_text(
            "\n".join(f'"{p}"' for p in cs_files) + "\n",
            encoding="utf-8",
        )
        out_dll = self.tmp_dir / "E2EHarness.dll"
        cmd = [
            self.dotnet_bin,
            self.roslyn_csc,
            *COMMON_CSC_FLAGS,
            "-target:exe",
            f"@{refs_rsp}",
            f'-r:{core["dll_path"]}',
            f"-out:{out_dll}",
            f"@{harness_rsp}",
        ]

        try:
            proc = subprocess.run(
                cmd,
                cwd=str(self.repo_root),
                capture_output=True,
                text=True,
                timeout=120,
            )
            combined = (proc.stdout or "") + "\n" + (proc.stderr or "")
            error_lines, _ = self._parse_csc_diagnostics(combined)
            ok = proc.returncode == 0 and out_dll.is_file()
            if ok:
                rt_cfg = {
                    "runtimeOptions": {
                        "tfm": "net8.0",
                        "framework": {
                            "name": "Microsoft.NETCore.App",
                            "version": self.runtime_version,
                        },
                    }
                }
                (self.tmp_dir / "E2EHarness.runtimeconfig.json").write_text(
                    json.dumps(rt_cfg, indent=2),
                    encoding="utf-8",
                )
            self.harness_build = {
                "ok": ok,
                "dll_path": str(out_dll) if out_dll.is_file() else None,
                "source_files": [p.name for p in cs_files],
                "exit_code": proc.returncode,
                "error_lines": error_lines[:40]
                if error_lines
                else ([] if ok else [combined.strip()[:1200]]),
                "duration_ms": int(round((time.perf_counter() - t0) * 1000)),
            }
        except Exception as exc:
            self.harness_build = {
                "ok": False,
                "dll_path": None,
                "source_files": [p.name for p in cs_files],
                "exit_code": -1,
                "error_lines": [f"Harness Roslyn invocation failed: {exc}"],
                "duration_ms": int(round((time.perf_counter() - t0) * 1000)),
            }
        return self.harness_build

    def run_harness_ids(
        self,
        ids: Sequence[str],
        timeout_seconds: int = 120,
    ) -> Tuple[Dict[str, Dict[str, Any]], Optional[str]]:
        if not ids:
            return {}, None

        hb = self.ensure_harness_built()
        if not hb["ok"] or not hb["dll_path"]:
            err = "; ".join(hb.get("error_lines") or ["E2EHarness.dll failed to compile"])
            return {}, err

        out_json = self.tmp_dir / "csharp_results.json"
        cmd = [
            self.dotnet_bin,
            hb["dll_path"],
            "--ids",
            ",".join(ids),
            "--repo",
            str(self.repo_root),
            "--tmp",
            str(self.tmp_dir),
            "--out",
            str(out_json),
        ]
        try:
            proc = subprocess.run(
                cmd,
                cwd=str(self.repo_root),
                capture_output=True,
                text=True,
                timeout=timeout_seconds,
            )
        except subprocess.TimeoutExpired:
            return {}, f"E2EHarness timed out after {timeout_seconds}s"
        except OSError as exc:
            return {}, f"Failed to execute E2EHarness: {exc}"

        if proc.returncode != 0:
            tail = ((proc.stderr or "") + "\n" + (proc.stdout or "")).strip()[-1000:]
            return {}, f"E2EHarness exited {proc.returncode}: {tail}"

        if not out_json.is_file():
            return {}, f"E2EHarness produced no output JSON at {out_json}"

        try:
            payload = json.loads(out_json.read_text(encoding="utf-8"))
        except Exception as exc:
            return {}, f"Failed to parse C# harness output JSON: {exc}"

        by_id: Dict[str, Dict[str, Any]] = {}
        for item in payload.get("results") or []:
            cid = str(item.get("id") or item.get("Id") or "")
            if not cid:
                continue
            ev_raw = item.get("evidence_json")
            if ev_raw is None:
                ev_raw = item.get("EvidenceJson")
            evidence: Dict[str, Any] = {}
            if isinstance(ev_raw, dict):
                evidence = ev_raw
            elif isinstance(ev_raw, str) and ev_raw.strip():
                try:
                    parsed_ev = json.loads(ev_raw)
                    if isinstance(parsed_ev, dict):
                        evidence = parsed_ev
                    else:
                        evidence = {"value": parsed_ev}
                except Exception:
                    evidence = {"raw": ev_raw}
            by_id[cid] = {
                "id": cid,
                "status": str(item.get("status") or item.get("Status") or "ERROR"),
                "message": str(item.get("message") or item.get("Message") or ""),
                "evidence": evidence,
            }
        return by_id, None

    def discover_pure_core_editmode_files(self) -> List[Path]:
        editmode_dir = self.repo_root / "Game" / "Assets" / "Tests" / "EditMode"
        if not editmode_dir.is_dir():
            return []
        selected: List[Path] = []
        for p in sorted(editmode_dir.rglob("*.cs")):
            if not p.is_file():
                continue
            src = p.read_text(encoding="utf-8", errors="replace")
            stripped, _ = lex_csharp_strip(src, rel_path=p.name)
            if FORBIDDEN_EDITMODE_RE.search(stripped):
                continue
            selected.append(p)
        return selected

    def run_pure_core_editmode(self, timeout_seconds: int = 120) -> Dict[str, Any]:
        if self.editmode_result is not None:
            return self.editmode_result

        t0 = time.perf_counter()
        hb = self.ensure_harness_built()
        core = self.ensure_core_built()
        if not core["ok"] or not hb["ok"] or not core["dll_path"] or not hb["dll_path"]:
            self.editmode_result = {
                "compile_ok": False,
                "compile_errors": (core.get("error_lines") or []) + (hb.get("error_lines") or []),
                "file_count": 0,
                "files": [],
                "total": 0,
                "passed": 0,
                "failed": 0,
                "skipped": 0,
                "duration_ms": int(round((time.perf_counter() - t0) * 1000)),
                "failures": [],
            }
            return self.editmode_result

        refs_rsp, ref_err = self._ensure_refs_rsp()
        if ref_err or refs_rsp is None:
            self.editmode_result = {
                "compile_ok": False,
                "compile_errors": [ref_err or "Missing refs.rsp"],
                "file_count": 0,
                "files": [],
                "total": 0,
                "passed": 0,
                "failed": 0,
                "skipped": 0,
                "duration_ms": 0,
                "failures": [],
            }
            return self.editmode_result

        pure_files = self.discover_pure_core_editmode_files()
        rel_files = [p.relative_to(self.repo_root).as_posix() for p in pure_files]
        em_rsp = self.tmp_dir / "editmode.rsp"
        em_rsp.write_text(
            "\n".join(f'"{p}"' for p in pure_files) + "\n",
            encoding="utf-8",
        )
        em_dll = self.tmp_dir / "PureCoreEditMode.dll"
        cmd_compile = [
            self.dotnet_bin,
            self.roslyn_csc,
            *COMMON_CSC_FLAGS,
            "-target:library",
            f"@{refs_rsp}",
            f'-r:{core["dll_path"]}',
            f'-r:{hb["dll_path"]}',
            f"-out:{em_dll}",
            f"@{em_rsp}",
        ]
        try:
            proc_c = subprocess.run(
                cmd_compile,
                cwd=str(self.repo_root),
                capture_output=True,
                text=True,
                timeout=120,
            )
        except Exception as exc:
            self.editmode_result = {
                "compile_ok": False,
                "compile_errors": [f"EditMode Roslyn compile failed: {exc}"],
                "file_count": len(pure_files),
                "files": rel_files,
                "total": 0,
                "passed": 0,
                "failed": 0,
                "skipped": 0,
                "duration_ms": int(round((time.perf_counter() - t0) * 1000)),
                "failures": [],
            }
            return self.editmode_result

        combined_c = (proc_c.stdout or "") + "\n" + (proc_c.stderr or "")
        err_lines, _ = self._parse_csc_diagnostics(combined_c)
        if proc_c.returncode != 0 or not em_dll.is_file():
            self.editmode_result = {
                "compile_ok": False,
                "compile_errors": err_lines[:40] or [combined_c.strip()[:1200]],
                "file_count": len(pure_files),
                "files": rel_files,
                "total": 0,
                "passed": 0,
                "failed": 0,
                "skipped": 0,
                "duration_ms": int(round((time.perf_counter() - t0) * 1000)),
                "failures": [],
            }
            return self.editmode_result

        out_json = self.tmp_dir / "editmode_results.json"
        cmd_run = [
            self.dotnet_bin,
            hb["dll_path"],
            "--editmode-dll",
            str(em_dll),
            "--editmode-out",
            str(out_json),
        ]
        try:
            proc_r = subprocess.run(
                cmd_run,
                cwd=str(self.repo_root),
                capture_output=True,
                text=True,
                timeout=timeout_seconds,
            )
        except Exception as exc:
            self.editmode_result = {
                "compile_ok": True,
                "compile_errors": [f"EditMode execution failed: {exc}"],
                "file_count": len(pure_files),
                "files": rel_files,
                "total": 0,
                "passed": 0,
                "failed": 0,
                "skipped": 0,
                "duration_ms": int(round((time.perf_counter() - t0) * 1000)),
                "failures": [],
            }
            return self.editmode_result

        if proc_r.returncode != 0 or not out_json.is_file():
            tail = ((proc_r.stderr or "") + "\n" + (proc_r.stdout or "")).strip()[-1000:]
            self.editmode_result = {
                "compile_ok": True,
                "compile_errors": [f"EditMode runner exited {proc_r.returncode}: {tail}"],
                "file_count": len(pure_files),
                "files": rel_files,
                "total": 0,
                "passed": 0,
                "failed": 0,
                "skipped": 0,
                "duration_ms": int(round((time.perf_counter() - t0) * 1000)),
                "failures": [],
            }
            return self.editmode_result

        data = json.loads(out_json.read_text(encoding="utf-8"))
        self.editmode_result = {
            "compile_ok": True,
            "compile_errors": [],
            "file_count": len(pure_files),
            "files": rel_files,
            "total": int(data.get("total", 0)),
            "passed": int(data.get("passed", 0)),
            "failed": int(data.get("failed", 0)),
            "skipped": int(data.get("skipped", 0)),
            "duration_ms": int(round((time.perf_counter() - t0) * 1000)),
            "failures": data.get("failures") or [],
        }
        return self.editmode_result
