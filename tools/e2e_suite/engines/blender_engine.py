from __future__ import annotations

import json
import shutil
import subprocess
from pathlib import Path
from typing import Any, Dict, List, Optional, Tuple

BLENDER_BIN_DEFAULT = "/usr/bin/blender"
MODE_RANK: Dict[str, int] = {
    "light": 1,
    "weights": 2,
    "anim": 3,
    "full": 4,
}


class BlenderEngine:
    """Single-process headless Blender 4.0.2 batch FBX inspection engine."""

    def __init__(self, repo_root: Path, suite_dir: Path, tmp_dir: Path) -> None:
        self.repo_root = repo_root
        self.suite_dir = suite_dir
        self.tmp_dir = tmp_dir
        self.inspector_script = suite_dir / "engines" / "blender_inspector.py"
        self._blender_bin = (
            BLENDER_BIN_DEFAULT
            if Path(BLENDER_BIN_DEFAULT).is_file()
            else (shutil.which("blender") or BLENDER_BIN_DEFAULT)
        )
        self.last_stdout: str = ""
        self.last_stderr: str = ""
        self.last_exit_code: Optional[int] = None

    @staticmethod
    def _norm_rel(path: str) -> str:
        rel = str(path or "").replace("\\", "/")
        while rel.startswith("./"):
            rel = rel[2:]
        return rel.lstrip("/")

    @staticmethod
    def merge_requests(requests: List[Dict[str, str]]) -> List[Dict[str, str]]:
        merged: Dict[str, str] = {}
        for item in requests:
            rel = BlenderEngine._norm_rel(str(item.get("path", "")))
            if not rel:
                continue
            mode = str(item.get("mode", "full")).lower()
            if mode not in MODE_RANK:
                mode = "full"
            prev = merged.get(rel)
            if prev is None or MODE_RANK[mode] > MODE_RANK[prev]:
                merged[rel] = mode
        return [{"path": p, "mode": m} for p, m in sorted(merged.items())]

    def run_batch(
        self,
        requests: List[Dict[str, str]],
        timeout_seconds: int = 600,
    ) -> Tuple[Dict[str, Dict[str, Any]], Optional[str]]:
        items = self.merge_requests(requests)
        if not items:
            return {}, None

        if not Path(self._blender_bin).is_file() and shutil.which(self._blender_bin) is None:
            return {}, f"Blender binary not found at {self._blender_bin}"
        if not self.inspector_script.is_file():
            return {}, f"Blender inspector script missing: {self.inspector_script}"

        manifest_path = self.tmp_dir / "blender_manifest.json"
        out_path = self.tmp_dir / "blender_results.json"

        manifest_payload = {
            "repo_root": str(self.repo_root),
            "items": items,
        }
        manifest_path.write_text(
            json.dumps(manifest_payload, indent=2),
            encoding="utf-8",
        )

        cmd = [
            self._blender_bin,
            "--background",
            "--factory-startup",
            "-t",
            "2",
            "--python",
            str(self.inspector_script),
            "--",
            "--manifest",
            str(manifest_path),
            "--out",
            str(out_path),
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
            return {}, f"Blender batch timed out after {timeout_seconds}s ({len(items)} FBX files)"
        except OSError as exc:
            return {}, f"Failed to launch Blender: {exc}"

        self.last_exit_code = proc.returncode
        self.last_stdout = proc.stdout or ""
        self.last_stderr = proc.stderr or ""

        if proc.returncode != 0:
            tail = (self.last_stderr or self.last_stdout)[-800:]
            return {}, f"Blender batch exited {proc.returncode}: {tail}"

        if not out_path.is_file():
            tail = (self.last_stderr or self.last_stdout)[-800:]
            return {}, f"Blender batch produced no output JSON at {out_path}: {tail}"

        try:
            data = json.loads(out_path.read_text(encoding="utf-8"))
        except Exception as exc:
            return {}, f"Failed to parse Blender results JSON: {exc}"

        results = data.get("results")
        if not isinstance(results, dict):
            return {}, "Blender results JSON missing 'results' object"

        return results, None
