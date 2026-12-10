"""Shared per-run opaque-box extraction cache and TestResult reporting helpers."""

from dataclasses import dataclass, field
import hashlib
import os
import re
import subprocess
from typing import Any, Dict, List, Optional, Tuple

from .blender_metric_worker import run_blender_metrics
from .blender_visual_worker import run_blender_visual_verification
from .constants import (
    CIBERMONGE_CSHARP_BLOCKS,
    CIBERMONGE_CSHARP_OCCURRENCE_COUNTS,
    CLASS_BY_ID,
    CLASSES_MODELS_REL,
    EXCLUDED_CLASS_ID,
    HERO_ANIMS_REL,
    HERO_TPOSE_REL,
    ClassSpec,
)
from .dotnet_runner import run_dotnet_inspection
from .fbx_binary_parser import parse_idle_fbx, parse_model_fbx
from .meta_and_assets import (
    parse_idle_meta,
    parse_model_meta,
    verify_78_bone_sync,
    verify_material_and_pbr_chain,
)


@dataclass
class TestResult:
    test_id: str
    tier: int
    feature_area: str
    title: str
    passed: bool
    summary: str
    failures: List[str] = field(default_factory=list)
    metrics: Dict[str, Any] = field(default_factory=dict)

    def to_dict(self) -> Dict[str, Any]:
        return {
            "test_id": self.test_id,
            "tier": self.tier,
            "feature_area": self.feature_area,
            "title": self.title,
            "passed": self.passed,
            "summary": self.summary,
            "failures": self.failures,
            "metrics": self.metrics,
        }


def sha256_file(path: str) -> Tuple[int, str]:
    h = hashlib.sha256()
    total = 0
    with open(path, "rb") as f:
        while True:
            chunk = f.read(65536)
            if not chunk:
                break
            total += len(chunk)
            h.update(chunk)
    return total, h.hexdigest()


def git_run(repo_root: str, args: List[str]) -> Tuple[int, str, str]:
    try:
        proc = subprocess.run(
            ["git", "-C", repo_root] + args,
            capture_output=True,
            text=True,
            timeout=60,
        )
        return proc.returncode, proc.stdout, proc.stderr
    except subprocess.TimeoutExpired as exc:
        return 124, "", f"git timed out: {exc}"


def strip_cs_comments(src: str) -> str:
    """Lexer-aware C# 9.0 comment stripper preserving string, verbatim, interpolated, and char literals."""
    out: List[str] = []
    i = 0
    n = len(src)
    interp_stack: List[Tuple[bool, int]] = []
    brace_depth = 0

    def consume_interp(is_verbatim: bool) -> None:
        nonlocal i
        while i < n:
            ch = src[i]
            if not is_verbatim and ch == "\\" and i + 1 < n:
                out.append(src[i : i + 2])
                i += 2
                continue
            if is_verbatim and ch == '"' and i + 1 < n and src[i + 1] == '"':
                out.append('""')
                i += 2
                continue
            if ch == '"':
                out.append('"')
                i += 1
                return
            if ch == "{":
                if i + 1 < n and src[i + 1] == "{":
                    out.append("{{")
                    i += 2
                    continue
                out.append("{")
                i += 1
                interp_stack.append((is_verbatim, brace_depth))
                return
            if ch == "}" and i + 1 < n and src[i + 1] == "}":
                out.append("}}")
                i += 2
                continue
            out.append(ch)
            i += 1

    while i < n:
        c = src[i]
        nxt = src[i + 1] if i + 1 < n else ""
        if c == "/" and nxt == "/":
            i += 2
            while i < n and src[i] != "\n":
                i += 1
            out.append(" ")
            continue
        if c == "/" and nxt == "*":
            i += 2
            while i + 1 < n and not (src[i] == "*" and src[i + 1] == "/"):
                if src[i] == "\n":
                    out.append("\n")
                i += 1
            i = min(n, i + 2)
            out.append(" ")
            continue
        if ((c == "$" and nxt == "@") or (c == "@" and nxt == "$")) and i + 2 < n and src[i + 2] == '"':
            out.append(src[i : i + 3])
            i += 3
            consume_interp(True)
            continue
        if c == "@" and nxt == '"':
            out.append('@"')
            i += 2
            while i < n:
                if src[i] == '"':
                    if i + 1 < n and src[i + 1] == '"':
                        out.append('""')
                        i += 2
                    else:
                        out.append('"')
                        i += 1
                        break
                else:
                    out.append(src[i])
                    i += 1
            continue
        if c == "$" and nxt == '"':
            out.append('$"')
            i += 2
            consume_interp(False)
            continue
        if c == '"':
            out.append('"')
            i += 1
            while i < n:
                if src[i] == "\\" and i + 1 < n:
                    out.append(src[i : i + 2])
                    i += 2
                elif src[i] == '"':
                    out.append('"')
                    i += 1
                    break
                else:
                    out.append(src[i])
                    i += 1
            continue
        if c == "'":
            out.append("'")
            i += 1
            while i < n:
                if src[i] == "\\" and i + 1 < n:
                    out.append(src[i : i + 2])
                    i += 2
                elif src[i] == "'":
                    out.append("'")
                    i += 1
                    break
                else:
                    out.append(src[i])
                    i += 1
            continue
        if c == "{":
            brace_depth += 1
            out.append(c)
            i += 1
            continue
        if c == "}":
            if interp_stack and interp_stack[-1][1] == brace_depth:
                is_verb, _ = interp_stack.pop()
                out.append("}")
                i += 1
                consume_interp(is_verb)
                continue
            brace_depth -= 1
            out.append(c)
            i += 1
            continue
        out.append(c)
        i += 1
    return "".join(out)


def check_phantom_weapon_grip(grip: Dict[str, Any], anim: Dict[str, Any]) -> Optional[str]:
    """Return a failure reason string if a non-excluded class exhibits a 1H or 2H phantom weapon grip, else None."""
    r_idx = float(grip.get("r_finger_curl_mean_deg", 0.0))
    l_idx = float(grip.get("l_finger_curl_mean_deg", 0.0))
    r_all4 = float(grip.get("r_all4_curl_mean_deg", r_idx))
    l_all4 = float(grip.get("l_all4_curl_mean_deg", l_idx))
    r_rng = float(grip.get("r_finger_curl_range_deg", 0.0))
    l_rng = float(grip.get("l_finger_curl_range_deg", 0.0))
    hd_mean = float(grip.get("hand_dist_mean_m", 1.0))
    belly = float(grip.get("belly_clump_ratio", 0.0))
    hrel = float(grip.get("hand_rel_motion_mm", 0.0))
    max_hand_exc = max(float(anim.get("rh_exc_excl_f1_mm", 0.0)), float(anim.get("lh_exc_excl_f1_mm", 0.0)))

    # Condition A — Rigid 2H Clumped Weapon-Handle Grip
    if (belly > 0.50 or (hd_mean < 0.24 and max(r_idx, l_idx) >= 40.0)) and hrel < 20.0:
        return (
            f"phantom 2H weapon-handle clump (belly={belly:.2f}, hd={hd_mean:.2f}m, "
            f"curl_idx=({r_idx:.1f},{l_idx:.1f})deg, hrel={hrel:.1f}mm)"
        )
    # Condition B — Rigid Immobile 1H/2H Clenched Weapon Fist
    if max(r_idx, l_idx, r_all4, l_all4) >= 52.0 and max_hand_exc < 18.0 and max(r_rng, l_rng) < 2.0:
        return (
            f"phantom rigid 1H/2H clenched weapon fist (idx=({r_idx:.1f},{l_idx:.1f})deg, "
            f"all4=({r_all4:.1f},{l_all4:.1f})deg, max_hand_exc={max_hand_exc:.1f}mm, rng=({r_rng:.1f},{l_rng:.1f})deg)"
        )
    # Condition C — Extreme Static Vice-Grip Fist (Even on an Animated Arm)
    if (max(r_idx, r_all4) >= 88.0 and r_rng < 1.5) or (max(l_idx, l_all4) >= 88.0 and l_rng < 1.5):
        return (
            f"extreme static vice-grip weapon fist (R={max(r_idx, r_all4):.1f}deg/rng={r_rng:.1f}, "
            f"L={max(l_idx, l_all4):.1f}deg/rng={l_rng:.1f})"
        )
    return None


def validate_pole_carry_cases(th: Dict[str, Any], is_calibration: bool) -> List[str]:
    """Fail-closed validator for CharacterIdlePersonalityTests.PoleCarry cases (authored + procedural fallbacks)."""
    fails: List[str] = []
    pcases = th.get("pole_carry_cases") or []
    if is_calibration:
        for pc in pcases:
            if pc.get("is_excluded") or pc.get("profile_id") == EXCLUDED_CLASS_ID:
                fails.append(f"PoleCarry unexpectedly references excluded '{pc.get('profile_id')}'")
        return fails
    if not pcases:
        fails.append("PoleCarry_StaffStandsUp_BaseOnFloor_HandOnShaft has 0 [TestCase]/[TestCaseSource] entries")
        return fails
    for pc in pcases:
        pid = pc.get("profile_id", "")
        if not pc.get("exists_in_catalog", False):
            fails.append(f"PoleCarry case '{pid}' not found in CharacterIdlePersonalityCatalog")
            continue
        if pc.get("is_target_21", False):
            fails.append(f"PoleCarry case '{pid}' uses unarmed target class")
        if pc.get("is_excluded", False):
            fails.append(f"PoleCarry case '{pid}' references excluded cibermonge")
        if pc.get("weapon_family") != "Pole":
            fails.append(f"PoleCarry case '{pid}' is not IdleWeaponFamily.Pole ({pc.get('weapon_family')})")
        if pc.get("authored_pose", True):
            ang = float(pc.get("blade_angle_to_up_deg", 999.0))
            if pc.get("blade_dir_is_zero", True) or ang >= 20.0:
                fails.append(f"PoleCarry authored case '{pid}' blade angle to Up={ang:.1f} deg (>= 20 deg or zero)")
        else:
            pcarry = pc.get("pole_carry", "None")
            if pcarry not in ("PolePlanted", "PoleLean"):
                fails.append(f"PoleCarry procedural case '{pid}' uses non-upright PoleCarry={pcarry}")
    return fails


def validate_leaving_idle_cases(th: Dict[str, Any], is_calibration: bool) -> List[str]:
    """Fail-closed validator for CharacterIdlePersonalityTests.LeavingIdle cases (literal, local var, or [TestCase])."""
    fails: List[str] = []
    lcases = th.get("leaving_idle_cases") or []
    if is_calibration:
        for lc in lcases:
            if lc.get("is_excluded") or lc.get("profile_id") == EXCLUDED_CLASS_ID:
                fails.append(f"LeavingIdle unexpectedly references excluded '{lc.get('profile_id')}'")
        return fails
    if not lcases:
        fails.append("Could not detect profile ID via [TestCase]/[TestCaseSource] or SpawnWithLoadout in LeavingIdle_RestoresCombatWeaponCalibration")
        return fails
    for lc in lcases:
        pid = lc.get("profile_id", "")
        if not lc.get("exists_in_catalog", False):
            fails.append(f"LeavingIdle profile '{pid}' not found in CharacterIdlePersonalityCatalog")
            continue
        if lc.get("is_target_21", False):
            fails.append(f"LeavingIdle hardcodes unarmed target class '{pid}'")
        if lc.get("is_excluded", False):
            fails.append(f"LeavingIdle references excluded cibermonge ('{pid}')")
        if lc.get("weapon_family", "None") == "None":
            fails.append(f"LeavingIdle profile '{pid}' has weapon_family=None (no combat weapon to restore)")
        if lc.get("authored_pose", False) and lc.get("blade_dir_is_zero", True):
            fails.append(f"LeavingIdle authored profile '{pid}' has zero AuthoredBladeDir")
        if (not lc.get("authored_pose", False)) and lc.get("active_carry", "None") == "None":
            fails.append(f"LeavingIdle procedural profile '{pid}' has active_carry=None")
    return fails


class E2ECacheContext:
    """Lazily extracts and caches FBX, .meta, material, Blender 3D, dotnet C#, and Cycles visual data per run."""

    def __init__(
        self,
        repo_root: str,
        selected_classes: List[ClassSpec],
        is_cibermonge_calibration: bool,
        render_dir: Optional[str] = None,
    ):
        self.repo_root = os.path.abspath(repo_root)
        self.selected_classes = selected_classes
        self.is_calibration = is_cibermonge_calibration
        self.render_dir = render_dir

        self._fbx_models: Dict[str, Dict[str, Any]] = {}
        self._fbx_idles: Dict[str, Dict[str, Any]] = {}
        self._hero_tpose: Optional[Dict[str, Any]] = None
        self._model_metas: Dict[str, Dict[str, Any]] = {}
        self._idle_metas: Dict[str, Dict[str, Any]] = {}
        self._bone_syncs: Dict[str, Dict[str, Any]] = {}
        self._material_chains: Dict[str, Dict[str, Any]] = {}
        self._blender_metrics: Optional[Dict[str, Any]] = None
        self._dotnet_report: Optional[Dict[str, Any]] = None
        self._visual_results: Optional[Dict[str, Any]] = None

    def model_fbx_path(self, cls: ClassSpec) -> str:
        return os.path.join(self.repo_root, CLASSES_MODELS_REL, f"{cls.model_stem}.fbx")

    def idle_fbx_path(self, cls: ClassSpec) -> str:
        return os.path.join(self.repo_root, HERO_ANIMS_REL, f"{cls.idle_stem}.fbx")

    def get_model_fbx(self, class_id: str) -> Dict[str, Any]:
        if class_id not in self._fbx_models:
            cls = CLASS_BY_ID[class_id]
            self._fbx_models[class_id] = parse_model_fbx(self.model_fbx_path(cls), parse_geometry=True)
        return self._fbx_models[class_id]

    def get_idle_fbx(self, class_id: str) -> Dict[str, Any]:
        if class_id not in self._fbx_idles:
            cls = CLASS_BY_ID[class_id]
            self._fbx_idles[class_id] = parse_idle_fbx(self.idle_fbx_path(cls))
        return self._fbx_idles[class_id]

    def get_hero_tpose_fbx(self) -> Dict[str, Any]:
        if self._hero_tpose is None:
            p = os.path.join(self.repo_root, HERO_TPOSE_REL)
            self._hero_tpose = parse_model_fbx(p, parse_geometry=False)
        return self._hero_tpose

    def get_model_meta(self, class_id: str) -> Dict[str, Any]:
        if class_id not in self._model_metas:
            cls = CLASS_BY_ID[class_id]
            self._model_metas[class_id] = parse_model_meta(self.model_fbx_path(cls) + ".meta")
        return self._model_metas[class_id]

    def get_idle_meta(self, class_id: str) -> Dict[str, Any]:
        if class_id not in self._idle_metas:
            cls = CLASS_BY_ID[class_id]
            self._idle_metas[class_id] = parse_idle_meta(self.idle_fbx_path(cls) + ".meta")
        return self._idle_metas[class_id]

    def get_bone_sync(self, class_id: str) -> Dict[str, Any]:
        if class_id not in self._bone_syncs:
            self._bone_syncs[class_id] = verify_78_bone_sync(
                self.get_model_fbx(class_id), self.get_idle_meta(class_id)
            )
        return self._bone_syncs[class_id]

    def get_material_chain(self, class_id: str) -> Dict[str, Any]:
        if class_id not in self._material_chains:
            cls = CLASS_BY_ID[class_id]
            self._material_chains[class_id] = verify_material_and_pbr_chain(
                self.repo_root, cls, self.get_model_fbx(class_id), self.get_model_meta(class_id)
            )
        return self._material_chains[class_id]

    def get_blender_metrics(self) -> Dict[str, Any]:
        if self._blender_metrics is None:
            # In single-target mode, also include cibermonge for Tier 3 cross-class comparison if needed
            specs = list(self.selected_classes)
            if len(specs) == 1 and specs[0].class_id != EXCLUDED_CLASS_ID:
                specs.append(CLASS_BY_ID[EXCLUDED_CLASS_ID])
            self._blender_metrics = run_blender_metrics(self.repo_root, specs)
        return self._blender_metrics

    def get_dotnet_report(self) -> Dict[str, Any]:
        if self._dotnet_report is None:
            self._dotnet_report = run_dotnet_inspection(self.repo_root)
        return self._dotnet_report

    def get_visual_results(self) -> Dict[str, Any]:
        if self._visual_results is None:
            if not self.render_dir:
                raise RuntimeError("render_dir must be set before requesting Tier 4 visual results.")
            self._visual_results = run_blender_visual_verification(
                self.repo_root, self.selected_classes, self.render_dir
            )
        return self._visual_results

    def extract_csharp_block_sha256(self, rel_path: str, pattern: str) -> Optional[str]:
        full = os.path.join(self.repo_root, rel_path)
        if not os.path.isfile(full):
            return None
        txt = open(full, "r", encoding="utf-8").read()
        matches = list(re.finditer(pattern, txt))
        if len(matches) != 1:
            return None
        return hashlib.sha256(matches[0].group(0).encode("utf-8")).hexdigest()

    def check_cibermonge_csharp_integrity(self) -> Tuple[List[str], Dict[str, Any]]:
        """Verify all 9 cibermonge C# blocks (unique SHA-256) AND exact per-file code-only occurrence counts."""
        fails: List[str] = []
        blocks_ok = 0
        for blk in CIBERMONGE_CSHARP_BLOCKS:
            h = self.extract_csharp_block_sha256(blk["path"], blk["regex"])
            if h != blk["sha256"]:
                fails.append(
                    f"MODIFIED/DUPLICATED cibermonge C# block '{blk['id']}' in {blk['path']} "
                    f"(got {str(h)[:12]} vs {blk['sha256'][:12]})"
                )
            else:
                blocks_ok += 1

        occ_checked = 0
        occ_mismatches: Dict[str, Any] = {}
        cib_re = re.compile(r"cibermonge", re.IGNORECASE)
        cls08_re = re.compile(r"Class_08_Cibermonge", re.IGNORECASE)
        for rel_path, expected in CIBERMONGE_CSHARP_OCCURRENCE_COUNTS.items():
            full = os.path.join(self.repo_root, rel_path)
            if not os.path.isfile(full):
                fails.append(f"MISSING C# file for cibermonge occurrence check: {rel_path}")
                continue
            code_only = strip_cs_comments(open(full, "r", encoding="utf-8").read())
            got_cib = len(cib_re.findall(code_only))
            got_cls08 = len(cls08_re.findall(code_only))
            occ_checked += 1
            if got_cib != expected["cibermonge_code"] or got_cls08 != expected["class_08_cibermonge_code"]:
                occ_mismatches[rel_path] = {
                    "got": (got_cib, got_cls08),
                    "expected": (expected["cibermonge_code"], expected["class_08_cibermonge_code"]),
                }
                fails.append(
                    f"UNEXPECTED cibermonge code occurrences in {rel_path}: "
                    f"cibermonge={got_cib} (exp {expected['cibermonge_code']}), "
                    f"Class_08_Cibermonge={got_cls08} (exp {expected['class_08_cibermonge_code']})"
                )

        metrics = {
            "blocks_verified": blocks_ok,
            "blocks_total": len(CIBERMONGE_CSHARP_BLOCKS),
            "occurrence_files_checked": occ_checked,
            "occurrence_mismatches": occ_mismatches,
        }
        return fails, metrics
