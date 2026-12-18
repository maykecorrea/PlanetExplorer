from __future__ import annotations

from dataclasses import dataclass, field
from pathlib import Path
from typing import Any, Callable, Dict, List, Optional, Sequence, Tuple

VALID_STATUSES = ("PASS", "FAIL", "ERROR", "SKIPPED")
BLENDER_MODE_RANK: Dict[str, int] = {
    "light": 1,
    "weights": 2,
    "anim": 3,
    "full": 4,
}


@dataclass
class TestResult:
    status: str  # "PASS" | "FAIL" | "ERROR" | "SKIPPED"
    message: str
    evidence: Dict[str, Any] = field(default_factory=dict)

    def __post_init__(self) -> None:
        if self.status not in VALID_STATUSES:
            raise ValueError(f"Invalid TestResult.status: {self.status!r}")

    @staticmethod
    def passed(message: str, evidence: Optional[Dict[str, Any]] = None) -> "TestResult":
        return TestResult(status="PASS", message=message, evidence=evidence or {})

    @staticmethod
    def failed(message: str, evidence: Optional[Dict[str, Any]] = None) -> "TestResult":
        return TestResult(status="FAIL", message=message, evidence=evidence or {})

    @staticmethod
    def errored(message: str, evidence: Optional[Dict[str, Any]] = None) -> "TestResult":
        return TestResult(status="ERROR", message=message, evidence=evidence or {})

    @staticmethod
    def skipped(message: str, evidence: Optional[Dict[str, Any]] = None) -> "TestResult":
        return TestResult(status="SKIPPED", message=message, evidence=evidence or {})


@dataclass
class TestSpec:
    id: str
    tier: int
    area: str
    features: List[str]
    engine: str
    name: str
    progressive_expectation: str
    fn: Callable[["RunContext"], TestResult]
    blender_requests: List[Dict[str, str]] = field(default_factory=list)
    blender_requests_fn: Optional[Callable[["RunContext"], List[Dict[str, str]]]] = None
    csharp_id: Optional[str] = None
    csharp_ids: List[str] = field(default_factory=list)
    requires_blender: Optional[bool] = None

    def needs_blender(self) -> bool:
        if self.requires_blender is not None:
            return bool(self.requires_blender)
        return (
            ("blender_batch" in self.engine)
            or bool(self.blender_requests)
            or (self.blender_requests_fn is not None)
        )

    def all_csharp_ids(self) -> List[str]:
        out: List[str] = []
        if self.csharp_id:
            out.append(self.csharp_id)
        for cid in self.csharp_ids:
            if cid and cid not in out:
                out.append(cid)
        return out

    def needs_editmode(self) -> bool:
        return "csharp_editmode" in self.engine

    def needs_core_build(self) -> bool:
        return (
            bool(self.all_csharp_ids())
            or self.needs_editmode()
            or ("csharp_core_e2e" in self.engine)
        )


@dataclass
class ExecutedTestRecord:
    id: str
    tier: int
    area: str
    features: List[str]
    engine: str
    name: str
    progressive_expectation: str
    status: str
    duration_ms: int
    message: str
    evidence: Dict[str, Any] = field(default_factory=dict)

    def to_dict(self) -> Dict[str, Any]:
        return {
            "id": self.id,
            "tier": self.tier,
            "area": self.area,
            "features": list(self.features),
            "engine": self.engine,
            "name": self.name,
            "progressive_expectation": self.progressive_expectation,
            "status": self.status,
            "duration_ms": self.duration_ms,
            "message": self.message,
            "evidence": self.evidence,
        }


class SuiteRegistry:
    def __init__(self) -> None:
        self._specs: List[TestSpec] = []
        self._by_id: Dict[str, TestSpec] = {}

    def add(self, spec: TestSpec) -> None:
        if spec.id in self._by_id:
            raise ValueError(f"Duplicate E2E test id registered: {spec.id}")
        if spec.tier not in (1, 2, 3, 4):
            raise ValueError(f"Invalid tier {spec.tier} for test {spec.id}")
        self._by_id[spec.id] = spec
        self._specs.append(spec)

    def all_specs(self) -> List[TestSpec]:
        return list(self._specs)

    def get(self, test_id: str) -> Optional[TestSpec]:
        return self._by_id.get(test_id)

    def select(self, tier_arg: str, filter_substr: Optional[str] = None) -> List[TestSpec]:
        if tier_arg == "all":
            selected = list(self._specs)
        else:
            t_num = int(tier_arg)
            selected = [s for s in self._specs if s.tier == t_num]
        if filter_substr:
            needle = filter_substr.strip().lower()
            selected = [
                s
                for s in selected
                if needle
                in f"{s.id} {s.area} {' '.join(s.features)} {s.engine} {s.name}".lower()
            ]
        return selected


class RunContext:
    """Shared per-run context injected into every test function fn(ctx)."""

    def __init__(
        self,
        repo_root: Path,
        suite_dir: Path,
        tmp_dir: Path,
        skip_blender: bool,
        meta: Any,
        static: Any,
        media: Any,
        node: Any,
        blender: Any,
        csharp: Any,
    ) -> None:
        self.repo_root: Path = repo_root
        self.suite_dir: Path = suite_dir
        self.tmp_dir: Path = tmp_dir
        self.skip_blender: bool = skip_blender
        self.meta = meta
        self.static = static
        self.media = media
        self.node = node
        self.blender = blender
        self.csharp = csharp

        self.blender_results: Dict[str, Dict[str, Any]] = {}
        self.blender_batch_error: Optional[str] = None
        self.csharp_results: Dict[str, Dict[str, Any]] = {}
        self.csharp_batch_error: Optional[str] = None
        self.editmode_result: Optional[Dict[str, Any]] = None
        self.manifest_errors: Dict[str, str] = {}

    def abs_path(self, rel_path: str) -> Path:
        return self.repo_root / self.norm_rel(rel_path)

    def norm_rel(self, path_or_rel: str) -> str:
        p = str(path_or_rel).replace("\\", "/")
        while p.startswith("./"):
            p = p[2:]
        return p.lstrip("/")

    def get_blender_entry(self, rel_path: str) -> Optional[Dict[str, Any]]:
        return self.blender_results.get(self.norm_rel(rel_path))

    def get_csharp_result(self, csharp_id: str) -> TestResult:
        """Convert a batched C# harness result into a Python TestResult."""
        if self.csharp_batch_error:
            return TestResult.errored(
                f"C# harness batch execution error: {self.csharp_batch_error}",
                {"csharp_id": csharp_id},
            )
        raw = self.csharp_results.get(csharp_id)
        if raw is None:
            return TestResult.errored(
                f"C# harness did not return a result for id '{csharp_id}'",
                {"csharp_id": csharp_id, "available_count": len(self.csharp_results)},
            )
        status = raw.get("status", "ERROR")
        if status not in VALID_STATUSES:
            status = "ERROR"
        ev = raw.get("evidence")
        return TestResult(
            status=status,
            message=str(raw.get("message", "")),
            evidence=ev if isinstance(ev, dict) else {},
        )

    def combine_results(
        self,
        parts: Sequence[Tuple[str, TestResult]],
        pass_summary: Optional[str] = None,
    ) -> TestResult:
        """Combine multiple sub-checks. Precedence: ERROR > FAIL > SKIPPED > PASS."""
        merged_evidence: Dict[str, Any] = {}
        errors: List[str] = []
        fails: List[str] = []
        skips: List[str] = []
        passes: List[str] = []
        for label, res in parts:
            entry: Dict[str, Any] = {
                "status": res.status,
                "message": res.message,
            }
            if res.evidence:
                entry["evidence"] = res.evidence
            merged_evidence[label] = entry
            if res.status == "ERROR":
                errors.append(f"[{label}] {res.message}")
            elif res.status == "FAIL":
                fails.append(f"[{label}] {res.message}")
            elif res.status == "SKIPPED":
                skips.append(f"[{label}] {res.message}")
            else:
                passes.append(f"[{label}] {res.message}")
        if errors:
            return TestResult.errored(" | ".join(errors + fails), merged_evidence)
        if fails:
            return TestResult.failed(" | ".join(fails), merged_evidence)
        if skips:
            return TestResult.skipped(" | ".join(skips), merged_evidence)
        return TestResult.passed(pass_summary or " | ".join(passes), merged_evidence)

    def progressive_fail(
        self,
        spec_expectation: str,
        detail: str,
        evidence: Optional[Dict[str, Any]] = None,
    ) -> TestResult:
        prefix = (
            f"[{spec_expectation}] "
            if spec_expectation and spec_expectation != "PASS_BASELINE"
            else ""
        )
        return TestResult.failed(f"{prefix}{detail}", evidence or {})
