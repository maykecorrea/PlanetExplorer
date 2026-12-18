from __future__ import annotations

import math
import re
from pathlib import Path
from typing import Any, Dict, List, Optional, Sequence, Set, Tuple

from asset_media_engine import lex_csharp_strip
from e2e_models import RunContext, SuiteRegistry, TestResult, TestSpec

# =============================================================================
# Shared Constants & Pure-Stdlib Helpers (Flat Imports, Zero Numpy/PIL)
# =============================================================================

EQUIPMENT_DIR_REL = "Game/Assets/Resources/Models/Equipment"
HERO_ANIMS_DIR_REL = "Game/Assets/Resources/Animations/Hero"
VFX_MODELS_DIR_REL = "Game/Assets/Resources/Models/VFX"

VAELMORA_REQUIRED_13_KEYS: Tuple[str, ...] = (
    "abismo_cristal_ressonante",
    "bau_reliquia",
    "boss_gigante_arvore",
    "inscricao_ruinas",
    "labirinto_ancora_de_luz",
    "labirinto_arco_anu",
    "labirinto_fundo_ruinas",
    "labirinto_parede_cristal",
    "nave_exploracao_pousada",
    "ponto_descanso",
    "templo_nucleo_pendulo",
    "tronco_rachado",
    "estatua_sabio_anu",
)

GUID_HEX_RE = re.compile(r"^[0-9a-f]{32}$")
FORMAT_V2_RE = re.compile(r"(?m)^fileFormatVersion:\s*2\s*$")


def _strip_comments_keep_strings(source: str) -> str:
    """Strips C# // and /* */ comments while preserving string literals intact."""
    out: List[str] = []
    n = len(source)
    i = 0
    while i < n:
        ch = source[i]
        nxt = source[i + 1] if i + 1 < n else ""
        if ch == "/" and nxt == "/":
            i += 2
            while i < n and source[i] != "\n":
                i += 1
            continue
        if ch == "/" and nxt == "*":
            i += 2
            while i < n:
                if source[i] == "*" and i + 1 < n and source[i + 1] == "/":
                    i += 2
                    break
                if source[i] == "\n":
                    out.append("\n")
                i += 1
            continue
        if ch == "@" and nxt == '"':
            out.append('@"')
            i += 2
            while i < n:
                out.append(source[i])
                if source[i] == '"':
                    if i + 1 < n and source[i + 1] == '"':
                        out.append('"')
                        i += 2
                        continue
                    i += 1
                    break
                i += 1
            continue
        if ch == '"':
            out.append('"')
            i += 1
            while i < n:
                out.append(source[i])
                if source[i] == "\\" and i + 1 < n:
                    out.append(source[i + 1])
                    i += 2
                    continue
                if source[i] == '"':
                    i += 1
                    break
                i += 1
            continue
        if ch == "'":
            out.append("'")
            i += 1
            while i < n:
                out.append(source[i])
                if source[i] == "\\" and i + 1 < n:
                    out.append(source[i + 1])
                    i += 2
                    continue
                if source[i] == "'":
                    i += 1
                    break
                i += 1
            continue
        out.append(ch)
        i += 1
    return "".join(out)


def _extract_balanced_brace_block(source: str, open_brace_idx: int) -> str:
    """Extracts a balanced '{ ... }' C# block starting at open_brace_idx, respecting string/char literals."""
    n = len(source)
    if open_brace_idx < 0 or open_brace_idx >= n or source[open_brace_idx] != "{":
        return ""
    depth = 0
    i = open_brace_idx
    while i < n:
        ch = source[i]
        nxt = source[i + 1] if i + 1 < n else ""
        if ch == "@" and nxt == '"':
            i += 2
            while i < n:
                if source[i] == '"':
                    if i + 1 < n and source[i + 1] == '"':
                        i += 2
                        continue
                    i += 1
                    break
                i += 1
            continue
        if ch == '"':
            i += 1
            while i < n:
                if source[i] == "\\" and i + 1 < n:
                    i += 2
                    continue
                if source[i] == '"':
                    i += 1
                    break
                i += 1
            continue
        if ch == "'":
            i += 1
            while i < n:
                if source[i] == "\\" and i + 1 < n:
                    i += 2
                    continue
                if source[i] == "'":
                    i += 1
                    break
                i += 1
            continue
        if ch == "{":
            depth += 1
        elif ch == "}":
            depth -= 1
            if depth == 0:
                return source[open_brace_idx : i + 1]
        i += 1
    return ""


def _skip_csharp_literal(source: str, i: int) -> int:
    """If source[i] begins a C# verbatim/normal string or char literal, returns index immediately after it; else i."""
    n = len(source)
    if i >= n:
        return i
    ch = source[i]
    nxt = source[i + 1] if i + 1 < n else ""
    if ch == "@" and nxt == '"':
        i += 2
        while i < n:
            if source[i] == '"':
                if i + 1 < n and source[i + 1] == '"':
                    i += 2
                    continue
                return i + 1
            i += 1
        return n
    if ch == '"':
        i += 1
        while i < n:
            if source[i] == "\\" and i + 1 < n:
                i += 2
                continue
            if source[i] == '"':
                return i + 1
            i += 1
        return n
    if ch == "'":
        i += 1
        while i < n:
            if source[i] == "\\" and i + 1 < n:
                i += 2
                continue
            if source[i] == "'":
                return i + 1
            i += 1
        return n
    return i


def _extract_balanced_paren_block(source: str, open_paren_idx: int) -> Tuple[str, int]:
    """Extracts a balanced '( ... )' block starting at open_paren_idx, respecting string/char literals."""
    n = len(source)
    if open_paren_idx < 0 or open_paren_idx >= n or source[open_paren_idx] != "(":
        return "", -1
    depth = 0
    i = open_paren_idx
    while i < n:
        j = _skip_csharp_literal(source, i)
        if j > i:
            i = j
            continue
        ch = source[i]
        if ch == "(":
            depth += 1
        elif ch == ")":
            depth -= 1
            if depth == 0:
                return source[open_paren_idx : i + 1], i + 1
        i += 1
    return "", -1


def _extract_statement_from(source: str, pos: int) -> Tuple[str, int]:
    """Extracts balanced '{ ... }' block or single statement up to depth-0 ';' starting after whitespace at pos."""
    n = len(source)
    i = pos
    while i < n and source[i].isspace():
        i += 1
    if i >= n:
        return "", n
    if source[i] == "{":
        blk = _extract_balanced_brace_block(source, i)
        if blk:
            return blk, i + len(blk)
        return source[i:], n
    b_depth = 0
    p_depth = 0
    start = i
    while i < n:
        j = _skip_csharp_literal(source, i)
        if j > i:
            i = j
            continue
        ch = source[i]
        if ch == "{":
            b_depth += 1
        elif ch == "}":
            if b_depth == 0:
                return source[start:i], i
            b_depth -= 1
        elif ch == "(":
            p_depth += 1
        elif ch == ")":
            if p_depth > 0:
                p_depth -= 1
        elif ch == ";" and b_depth == 0 and p_depth == 0:
            return source[start : i + 1], i + 1
        i += 1
    return source[start:n], n


def _extract_switch_case_arm(source: str, start_idx: int, max_len: int = 1200) -> str:
    """Extracts a switch `case ...:` arm stopping at unmatched `}` or depth-0 `case`/`default:`/`break;`."""
    n = min(len(source), start_idx + max_len)
    depth = 0
    i = start_idx
    stop_re = re.compile(r"(?:case\s+|default\s*:|break\s*;)")
    while i < n:
        j = _skip_csharp_literal(source, i)
        if j > i:
            i = j
            continue
        ch = source[i]
        if ch == "{":
            depth += 1
            i += 1
            continue
        if ch == "}":
            if depth == 0:
                return source[start_idx:i]
            depth -= 1
            i += 1
            continue
        if depth == 0 and (i == start_idx or not (source[i - 1].isalnum() or source[i - 1] == "_")):
            if stop_re.match(source, i):
                return source[start_idx:i]
        i += 1
    return source[start_idx:n]


def _extract_switch_expr_arm(source: str, start_idx: int, max_len: int = 1200) -> str:
    """Extracts a C# 9.0 switch-expression `pattern => expr` arm up to depth-0 `,`, `;`, or unmatched `}`."""
    n = min(len(source), start_idx + max_len)
    b_depth = 0
    p_depth = 0
    k_depth = 0
    i = start_idx
    while i < n:
        j = _skip_csharp_literal(source, i)
        if j > i:
            i = j
            continue
        ch = source[i]
        if ch == "{":
            b_depth += 1
        elif ch == "}":
            if b_depth == 0:
                return source[start_idx:i]
            b_depth -= 1
        elif ch == "(":
            p_depth += 1
        elif ch == ")":
            if p_depth == 0:
                return source[start_idx:i]
            p_depth -= 1
        elif ch == "[":
            k_depth += 1
        elif ch == "]":
            if k_depth == 0:
                return source[start_idx:i]
            k_depth -= 1
        elif b_depth == 0 and p_depth == 0 and k_depth == 0 and ch in (",", ";"):
            return source[start_idx:i]
        i += 1
    return source[start_idx:n]


def _extract_planet_gate_branch(nocomment: str, found_idx: int) -> str:
    """Bounds a planet gate branch strictly to its own `if`/`case`/`=>`/statement without bleeding into sibling branches."""
    stmt_start = 0
    i = 0
    while i < found_idx:
        j = _skip_csharp_literal(nocomment, i)
        if j > i:
            i = j
            continue
        if nocomment[i] in ";{}":
            stmt_start = i + 1
        i += 1
    before = nocomment[stmt_start:found_idx]

    if_matches = list(re.finditer(r"\bif\s*\(", before))
    if if_matches:
        open_paren = stmt_start + if_matches[-1].end() - 1
        cond_blk, cond_end = _extract_balanced_paren_block(nocomment, open_paren)
        if cond_end > found_idx:
            then_body, _ = _extract_statement_from(nocomment, cond_end)
            return cond_blk + " " + then_body

    if re.search(r"\bcase\s+", before):
        colon_idx = nocomment.find(":", found_idx)
        if colon_idx >= 0:
            return nocomment[stmt_start : colon_idx + 1] + _extract_switch_case_arm(nocomment, colon_idx + 1)

    arrow_m = re.match(r"[^;{}\n]*?=>", nocomment[found_idx:])
    if arrow_m:
        arrow_end = found_idx + arrow_m.end()
        return nocomment[found_idx:arrow_end] + _extract_switch_expr_arm(nocomment, arrow_end)

    stmt, _ = _extract_statement_from(nocomment, stmt_start)
    return stmt


def _has_planet_blocking_gate(nocomment: str, toks: Sequence[str]) -> Tuple[bool, str]:
    """Verifies a planet token appears in IsMappedPlanetOpenNow AND its own isolated branch enforces a blocking gate."""
    gate_re = re.compile(r"return\s+false\b|Chapter0[2-5]Completed|Level\s*<|Warp|Shield")
    occurrences: List[int] = []
    for tok in toks:
        start = 0
        while True:
            idx = nocomment.find(tok, start)
            if idx < 0:
                break
            occurrences.append(idx)
            start = idx + len(tok)
    if not occurrences:
        return False, "missing_branch"

    var_inits: Dict[str, str] = {}
    for vm in re.finditer(r"\b(?:bool|var)\s+([A-Za-z_][A-Za-z0-9_]*)\s*=\s*([^;]+);", nocomment):
        var_inits[vm.group(1)] = vm.group(2)

    for found_idx in sorted(set(occurrences)):
        snippet = _extract_planet_gate_branch(nocomment, found_idx)
        expanded = snippet
        for vname, vexpr in var_inits.items():
            if re.search(rf"\b{re.escape(vname)}\b", snippet):
                expanded += " " + vexpr
        if gate_re.search(expanded):
            return True, "ok"
        m_assign = re.match(r"\s*(?:bool|var)\s+([A-Za-z_][A-Za-z0-9_]*)\s*=", snippet)
        if m_assign:
            flag_var = m_assign.group(1)
            for fm in re.finditer(rf"\bif\s*\([^)]*\b{re.escape(flag_var)}\b[^)]*\)", nocomment):
                cond_blk, cond_end = _extract_balanced_paren_block(nocomment, fm.start() + fm.group(0).find("("))
                if cond_end > 0:
                    then_body, _ = _extract_statement_from(nocomment, cond_end)
                    sub = cond_blk + " " + then_body
                    for vname, vexpr in var_inits.items():
                        if re.search(rf"\b{re.escape(vname)}\b", sub):
                            sub += " " + vexpr
                    if gate_re.search(sub):
                        return True, "ok"
    return False, "no_blocking_gate"


def _check_save_collection_null_safety(
    save_code: str, collection_fields: Sequence[str]
) -> Tuple[bool, List[str]]:
    """Checks that each Contract #6 collection field in SaveRepository.cs has a default initializer or null-guard."""
    unsafe_fields: List[str] = []
    for fname in collection_fields:
        esc = re.escape(fname)
        has_field_init = bool(
            re.search(
                rf"\b(?:List|Dictionary|HashSet)<[^;\n]*>\s+{esc}\s*=\s*new\s+(?:List|Dictionary|HashSet)<",
                save_code,
            )
        )
        has_null_coalesce = bool(
            re.search(
                rf"\b{esc}\b[^;]*\?\?\s*new\s+(?:List|Dictionary|HashSet)<",
                save_code,
            )
        )
        has_null_check = bool(
            re.search(rf"\b{esc}\b\s*(?:!=|==)\s*null\b", save_code)
            or re.search(rf"\bnull\s*(?:!=|==)\s*(?:[A-Za-z_][A-Za-z0-9_]*\.)?{esc}\b", save_code)
        )
        has_session_restore = bool(
            re.search(
                rf"\bsession\.(?:Restore|Ensure)\w*\s*\([^;]*\b{esc}\b",
                save_code,
            )
        )
        if not (has_field_init or has_null_coalesce or has_null_check or has_session_restore):
            unsafe_fields.append(fname)
    return len(unsafe_fields) == 0, unsafe_fields



def _is_valid_unique_meta_bom_safe(ctx: RunContext, rel_asset_path: str) -> Tuple[bool, str]:
    """BOM-safe wrapper around ctx.meta.has_valid_unique_meta (zero edits to frozen E2E-1)."""
    ok, detail = ctx.meta.has_valid_unique_meta(rel_asset_path)
    if ok:
        return True, detail
    if "missing fileFormatVersion: 2" not in (detail or ""):
        return False, detail

    norm = ctx.norm_rel(rel_asset_path)
    target = ctx.abs_path(norm)
    if not target.exists():
        return False, f"asset missing: {norm}"
    meta_rel = norm + ".meta"
    meta_abs = ctx.abs_path(meta_rel)
    if not meta_abs.is_file():
        return False, f"meta missing: {meta_rel}"

    try:
        txt = meta_abs.read_text(encoding="utf-8-sig", errors="replace")
    except OSError as exc:
        return False, f"meta read error: {exc}"

    if not FORMAT_V2_RE.search(txt):
        return False, f"missing fileFormatVersion: 2 in {meta_rel}"

    scan = ctx.meta.scan_assets_meta()
    info = scan["meta_by_rel"].get(meta_rel)
    if info is None:
        return False, f"meta not indexed: {meta_rel}"
    if info.get("has_duplicate_guid"):
        return False, f"duplicate guid header in {meta_rel}"
    is_dir = target.is_dir()
    if bool(info.get("has_folder_asset")) != is_dir:
        return False, f"folderAsset mismatch in {meta_rel}"
    guid = info.get("guid") or ""
    if not GUID_HEX_RE.match(guid) or guid == "0" * 32:
        return False, f"invalid guid '{guid}' in {meta_rel}"
    owners = scan["guid_to_metas"].get(guid, [])
    if len(owners) != 1:
        return False, f"GUID collision ({guid}) across {owners}"
    return True, guid


def _ensure_blender_ok(ctx: RunContext) -> Optional[TestResult]:
    if ctx.blender_batch_error:
        return TestResult.errored(f"Blender batch error: {ctx.blender_batch_error}")
    return None


def _list_base_equipment_ids(ctx: RunContext) -> List[str]:
    fbxs = ctx.static.glob_rel(f"{EQUIPMENT_DIR_REL}/*.fbx")
    base_ids: List[str] = []
    for rel in fbxs:
        stem = Path(rel).stem
        if not stem.endswith("_M") and not stem.endswith("_F"):
            base_ids.append(stem)
    return sorted(base_ids)


def _blender_req_55_base(ctx: RunContext) -> List[Dict[str, str]]:
    return [{"path": f"{EQUIPMENT_DIR_REL}/{bid}.fbx", "mode": "full"} for bid in _list_base_equipment_ids(ctx)]


def _blender_req_luv_bot_base(ctx: RunContext) -> List[Dict[str, str]]:
    return [
        {"path": f"{EQUIPMENT_DIR_REL}/{bid}.fbx", "mode": "full"}
        for bid in _list_base_equipment_ids(ctx)
        if bid.startswith("luv_") or bid.startswith("bot_")
    ]


def _list_non_banned_vfx_fbxs(ctx: RunContext) -> List[str]:
    return [
        rel
        for rel in ctx.static.glob_rel(f"{VFX_MODELS_DIR_REL}/*.fbx")
        if Path(rel).stem.lower() != "vfx_vortex_funnel"
    ]


def _blender_req_vfx_meshes(ctx: RunContext) -> List[Dict[str, str]]:
    return [{"path": rel, "mode": "light"} for rel in _list_non_banned_vfx_fbxs(ctx)]


def _find_vaelmora_new_fbxs(ctx: RunContext) -> Dict[str, str]:
    found: Dict[str, str] = {}
    for rel in ctx.static.glob_rel("Game/Assets/Resources/Models/VaelMora/**/*.fbx"):
        stem = Path(rel).stem.lower()
        if stem in VAELMORA_REQUIRED_13_KEYS and stem not in found:
            found[stem] = rel
    return found


def _blender_req_vaelmora_new_assets(ctx: RunContext) -> List[Dict[str, str]]:
    found = _find_vaelmora_new_fbxs(ctx)
    return [{"path": rel, "mode": "light"} for rel in sorted(found.values())]


def _check_world_loot_multi_collect_vacuum(ctx: RunContext) -> Tuple[bool, Dict[str, Any]]:
    loot_rel = "Game/Assets/Scripts/Presentation/World/WorldLootDropManager.cs"
    rules_rel = "Game/Assets/Scripts/Core/Items/WorldLootDropRules.cs"
    raw = ctx.static.read_text(loot_rel) or ""
    if not raw:
        return False, {"file_exists": False}

    nocomment = _strip_comments_keep_strings(raw)
    code = ctx.static.read_code_stripped(loot_rel) or ""
    rules_code = ctx.static.read_code_stripped(rules_rel) or ""

    default_interact_radius = 3.2
    m_def = re.search(r"\bDefaultInteractRadiusMeters\s*=\s*(\d+(?:\.\d+)?)f", rules_code + "\n" + code)
    if m_def:
        default_interact_radius = float(m_def.group(1))

    # Resolve explicit vacuum/multi-collect constants (numeric & DefaultInteractRadiusMeters aliases)
    const_re = re.compile(
        r"\b([A-Za-z_]*(?:VacuumRadius|AutoPickupRadius|MultiCollectRadius|CollectAllRadius)[A-Za-z0-9_]*)\s*=\s*(\d+(?:\.\d+)?)f"
    )
    alias_re = re.compile(
        r"\b([A-Za-z_]*(?:VacuumRadius|AutoPickupRadius|MultiCollectRadius|CollectAllRadius)[A-Za-z0-9_]*)"
        r"\s*=\s*(?:[A-Za-z0-9_]+\.)?DefaultInteractRadiusMeters\b"
    )
    const_map: Dict[str, float] = {}
    manager_vacuum_radii: List[float] = []
    for m in const_re.finditer(rules_code):
        const_map[m.group(1)] = float(m.group(2))
    for m in const_re.finditer(code):
        val = float(m.group(2))
        const_map[m.group(1)] = val
        manager_vacuum_radii.append(val)
    for m in alias_re.finditer(rules_code):
        const_map[m.group(1)] = default_interact_radius
    for m in alias_re.finditer(code):
        const_map[m.group(1)] = default_interact_radius
        manager_vacuum_radii.append(default_interact_radius)

    # Candidate multi-collect method declarations (dedicated multi-collect API OR updated TryCollectNearest)
    method_decl_re = re.compile(
        r"\b(?:public|internal|private|protected)\s+(?:static\s+)?(?:int|bool|void|List<[^>]+>)\s+"
        r"((?:TryCollectAll|CollectAll|TryVacuum|VacuumCollect|CollectDropsInRadius|TryCollectInRadius|CollectNearby)\w*|TryCollectNearest)\s*"
        r"\(([^)]*)\)"
    )

    valid_methods: List[Dict[str, Any]] = []
    rejected_candidates: List[str] = []
    all_detected_radii: List[float] = []
    best_radius = 0.0

    for m in method_decl_re.finditer(nocomment):
        mname = m.group(1)
        sig_params = m.group(2) or ""
        tail = nocomment[m.end() :]
        m_brace = re.match(r"\s*\{", tail)
        if not m_brace:
            rejected_candidates.append(f"{mname}:no_body")
            continue
        brace_idx = m.end() + m_brace.end() - 1
        body_raw = _extract_balanced_brace_block(nocomment, brace_idx)
        if not body_raw:
            rejected_candidates.append(f"{mname}:unbalanced_body")
            continue
        mcode = lex_csharp_strip(body_raw, f"<{mname}>")[0]

        has_loop = bool(re.search(r"\b(?:for|foreach)\s*\(", mcode))
        uses_drops = bool(re.search(r"\b_drops\b", mcode))
        calls_try_collect = bool(re.search(r"\bTryCollect(?:Core|Single|Drop|Item)?\s*\(", mcode))
        if not (has_loop and uses_drops and calls_try_collect):
            rejected_candidates.append(
                f"{mname}:missing_loop_or_collect(loop={has_loop},drops={uses_drops},tryCollect={calls_try_collect})"
            )
            continue

        sig_and_body = sig_params + "\n" + mcode
        method_radii: List[float] = []

        # (a) Explicit vacuum/multi-collect constants referenced in THIS method's signature or body
        for cname, cval in const_map.items():
            if re.search(rf"\b{re.escape(cname)}\b", sig_and_body):
                method_radii.append(cval)

        # (b) Numeric default/literal radius inside THIS method's signature or body
        for rm in re.finditer(
            r"\b(?:max|vacuum|collect|pickup|interact|multi|auto)?_?radius[A-Za-z0-9_]*\s*=\s*(\d+(?:\.\d+)?)f?",
            sig_and_body,
            re.IGNORECASE,
        ):
            method_radii.append(float(rm.group(1)))
        for rm in re.finditer(r"Mathf?\.(?:Max|Clamp)\s*\([^;)]*,\s*(\d+(?:\.\d+)?)f", mcode):
            method_radii.append(float(rm.group(1)))

        # (c) DefaultInteractRadiusMeters ONLY when referenced inside THIS multi-collect method
        if re.search(r"\bDefaultInteractRadiusMeters\b", sig_and_body):
            method_radii.append(default_interact_radius)

        # Fallback to explicit file-level vacuum constants (never DefaultInteractRadiusMeters) if none inline
        if not method_radii and manager_vacuum_radii:
            method_radii.extend(manager_vacuum_radii)

        eff_r = max(method_radii) if method_radii else 0.0
        all_detected_radii.extend(method_radii)
        if eff_r > best_radius:
            best_radius = eff_r
        if eff_r >= 3.0:
            valid_methods.append({"method": mname, "radius": eff_r, "radii": method_radii})
        else:
            rejected_candidates.append(f"{mname}:radius={eff_r:.2f}<3.0")

    ok = len(valid_methods) > 0
    return ok, {
        "valid_methods": valid_methods,
        "rejected_candidates": rejected_candidates,
        "detected_radii": all_detected_radii,
        "max_radius": best_radius,
    }



# =============================================================================
# Area A01 — Asset, GUID & .meta Integrity (5 Tests)
# =============================================================================


def _t2_a01_01(ctx: RunContext) -> TestResult:
    scan = ctx.meta.scan_assets_meta()
    malformed = scan["malformed_metas"]
    true_malformed: List[Dict[str, str]] = []
    bom_only_count = 0

    for item in malformed:
        reason = item.get("reason", "")
        rel = item.get("path", "")
        if reason == "missing_format_version":
            abs_p = ctx.abs_path(rel)
            try:
                txt = abs_p.read_text(encoding="utf-8-sig", errors="replace")
            except OSError as exc:
                true_malformed.append({"path": rel, "reason": f"read_error:{exc}"})
                continue
            if FORMAT_V2_RE.search(txt):
                bom_only_count += 1
            else:
                true_malformed.append(item)
        else:
            true_malformed.append(item)

    ev = {
        "total_meta_files": scan["total_meta_files"],
        "bom_prefixed_valid_metas": bom_only_count,
        "true_malformed_count": len(true_malformed),
        "sample_malformed": true_malformed[:12],
    }
    if true_malformed:
        return TestResult.failed(
            f"Found {len(true_malformed)} genuinely malformed .meta file(s) after BOM-safe check: {true_malformed[:4]}",
            ev,
        )
    return TestResult.passed(
        f"All {scan['total_meta_files']} .meta files have valid fileFormatVersion: 2 and 32-hex non-zero GUIDs ({bom_only_count} UTF-8-BOM validated)",
        ev,
    )


def _t2_a01_02(ctx: RunContext) -> TestResult:
    entries = ctx.meta.parse_editor_build_settings()
    enabled = [e for e in entries if e["enabled"]]
    issues: List[str] = []
    if len(enabled) != 13:
        issues.append(f"enabled_scenes={len(enabled)} (expected 13)")
    for e in enabled:
        if not e["exists"]:
            issues.append(f"{e['repo_rel']}:missing_on_disk")
        elif e["size_bytes"] <= 4096:
            issues.append(f"{e['repo_rel']}:size={e['size_bytes']}<=4096")
        if not e["has_meta"]:
            issues.append(f"{e['repo_rel']}:missing_meta")
        elif e["meta_guid"] != e["guid"]:
            issues.append(f"{e['repo_rel']}:guid_mismatch(build={e['guid']},meta={e['meta_guid']})")
    ev = {"enabled_count": len(enabled), "total_entries": len(entries), "issues": issues}
    if issues:
        return TestResult.failed(f"EditorBuildSettings scene validation failed: {issues[:5]}", ev)
    return TestResult.passed("All 13 enabled EditorBuildSettings scenes exist (>4 KB) with exact .unity.meta GUID match", ev)


def _t2_a01_03(ctx: RunContext) -> TestResult:
    scan = ctx.meta.scan_assets_meta()
    leaks = scan["scratch_leaks"]
    ev = {"scratch_leak_count": len(leaks), "sample": leaks[:15]}
    if leaks:
        return TestResult.failed(f"Found {len(leaks)} scratch/temp leak(s) inside Game/Assets/: {leaks[:5]}", ev)
    return TestResult.passed("0 scratch/QA/temp file leaks inside Game/Assets/", ev)


def _t2_a01_04(ctx: RunContext) -> TestResult:
    scan = ctx.meta.scan_assets_meta()
    miss_dir = scan["missing_dir_metas"]
    dir_no_flag = scan["dir_metas_missing_folder_asset"]
    file_with_flag = scan["file_metas_with_folder_asset"]
    ev = {
        "missing_dir_metas": len(miss_dir),
        "dir_metas_missing_folder_asset": len(dir_no_flag),
        "file_metas_with_folder_asset": len(file_with_flag),
        "sample_missing_dir": miss_dir[:10],
        "sample_dir_no_flag": dir_no_flag[:10],
        "sample_file_with_flag": file_with_flag[:10],
    }
    if miss_dir or dir_no_flag or file_with_flag:
        return ctx.progressive_fail(
            "FAIL_UNTIL_M1",
            f"Directory/file folderAsset segregation failed: missing_dirs={len(miss_dir)}, dir_without_flag={len(dir_no_flag)}, file_with_flag={len(file_with_flag)}",
            ev,
        )
    return TestResult.passed("100% directory .meta files declare folderAsset: yes and 0% file .meta files declare it", ev)


def _t2_a01_05(ctx: RunContext) -> TestResult:
    sc = ctx.meta.scan_unity_scene_scripts()
    ev = {
        "scenes_scanned": sc["scenes_scanned"],
        "resolved_local_refs": sc["resolved_local_refs"],
        "missing_script_refs": len(sc["missing_script_refs"]),
        "dangling_local_guids": len(sc["dangling_local_guids"]),
        "sample_missing": sc["missing_script_refs"][:10],
        "sample_dangling": sc["dangling_local_guids"][:10],
    }
    if sc["scenes_scanned"] < 13 or sc["missing_script_refs"] or sc["dangling_local_guids"] or sc["resolved_local_refs"] <= 0:
        return TestResult.failed(
            f"Unity scene script GUID resolution failed: scenes={sc['scenes_scanned']}, missing={len(sc['missing_script_refs'])}, dangling={len(sc['dangling_local_guids'])}, resolved={sc['resolved_local_refs']}",
            ev,
        )
    return TestResult.passed(
        f"All {sc['resolved_local_refs']} local script refs across {sc['scenes_scanned']} Unity scenes resolve cleanly (0 missing/dangling)",
        ev,
    )


# =============================================================================
# Area A02 — Base Equipment 3D Visual Quality (5 Tests — ALL Blender)
# =============================================================================


def _t2_a02_01(ctx: RunContext) -> TestResult:
    err = _ensure_blender_ok(ctx)
    if err:
        return err
    base_ids = _list_base_equipment_ids(ctx)
    bad: List[str] = []
    for bid in base_ids:
        e = ctx.get_blender_entry(f"{EQUIPMENT_DIR_REL}/{bid}.fbx")
        if not e or not e.get("exists") or not e.get("import_ok"):
            bad.append(f"{bid}:import_failed")
            continue
        ctr = e.get("bbox_center") or [999.0, 999.0, 999.0]
        bmin = e.get("bbox_min") or [999.0, 999.0, 999.0]
        if (
            len(ctr) < 3
            or len(bmin) < 3
            or not all(math.isfinite(float(v)) for v in list(ctr[:3]) + list(bmin[:3]))
            or abs(float(ctr[0])) > 0.15
            or abs(float(ctr[1])) > 0.15
            or not (-0.50 <= float(bmin[2]) <= 0.50)
            or abs(float(ctr[2])) > 1.50
        ):
            ctr_fmt = [round(float(x), 3) if math.isfinite(float(x)) else str(x) for x in ctr]
            minz_fmt = round(float(bmin[2]), 3) if len(bmin) >= 3 and math.isfinite(float(bmin[2])) else str(bmin)
            bad.append(f"{bid}(ctr={ctr_fmt},minZ={minz_fmt})")
    ev = {"checked": len(base_ids), "bad_count": len(bad), "sample_bad": bad[:12]}
    if len(base_ids) != 55 or bad:
        return ctx.progressive_fail(
            "FAIL_UNTIL_M1",
            f"{len(bad)}/{len(base_ids)} base equipment FBXs failed Blender Z-up horizontal (X,Y)<=0.15m / grounded vertical bounds: {bad[:5]}",
            ev,
        )
    return TestResult.passed(f"All {len(base_ids)} base equipment FBXs horizontally centered (|X|,|Y|<=0.15m) & cleanly grounded", ev)


def _t2_a02_02(ctx: RunContext) -> TestResult:
    err = _ensure_blender_ok(ctx)
    if err:
        return err
    pair_ids = [b for b in _list_base_equipment_ids(ctx) if b.startswith("luv_") or b.startswith("bot_")]
    bad: List[str] = []
    for bid in pair_ids:
        e = ctx.get_blender_entry(f"{EQUIPMENT_DIR_REL}/{bid}.fbx")
        if not e or not e.get("exists") or not e.get("import_ok"):
            bad.append(f"{bid}:import_failed")
            continue
        span_x = float(e.get("span_x", 0.0))
        sym = float(e.get("sym_ratio", 0.0))
        gap = float(e.get("center_gap_ratio", 1.0))
        islands = int(e.get("loose_islands", 0))
        paired = bool(e.get("is_paired_glove_or_boot", False))
        if not (paired and 0.42 <= span_x < 1.20 and sym >= 0.95 and gap <= 0.03 and islands >= 2):
            bad.append(f"{bid}(spanX={span_x:.3f},sym={sym:.3f},gap={gap:.4f},isl={islands},paired={paired})")
    ev = {"checked": len(pair_ids), "bad_count": len(bad), "sample_bad": bad[:12]}
    if len(pair_ids) != 18 or bad:
        return ctx.progressive_fail(
            "FAIL_UNTIL_M1",
            f"{len(bad)}/{len(pair_ids)} base glove/boot FBXs failed paired L/R geometry contract: {bad[:5]}",
            ev,
        )
    return TestResult.passed("All 18 base glove (luv_*) and boot (bot_*) FBXs verified as symmetric separated L/R pairs", ev)


def _t2_a02_03(ctx: RunContext) -> TestResult:
    err = _ensure_blender_ok(ctx)
    if err:
        return err
    base_ids = _list_base_equipment_ids(ctx)
    bad: List[str] = []
    for bid in base_ids:
        e = ctx.get_blender_entry(f"{EQUIPMENT_DIR_REL}/{bid}.fbx")
        if not e or not e.get("exists") or not e.get("import_ok"):
            bad.append(f"{bid}:import_failed")
            continue
        raw_nan = int(e.get("raw_fbx_nan_verts", 0))
        nan_v = int(e.get("nan_verts", 0))
        zero_r = float(e.get("zero_area_ratio", 1.0))
        shards = int(e.get("tiny_shard_islands", 999))
        if raw_nan != 0 or nan_v != 0 or zero_r >= 0.01 or shards >= 25:
            bad.append(f"{bid}(rawNan={raw_nan},nan={nan_v},zeroArea={zero_r:.4f},shards={shards})")
    ev = {"checked": len(base_ids), "bad_count": len(bad), "sample_bad": bad[:12]}
    if len(base_ids) != 55 or bad:
        return ctx.progressive_fail(
            "FAIL_UNTIL_M1",
            f"{len(bad)}/{len(base_ids)} base equipment FBXs failed pre-validation NaN/degenerate/shard hygiene: {bad[:5]}",
            ev,
        )
    return TestResult.passed(f"All {len(base_ids)} base equipment FBXs have 0 raw/post NaN verts, <1% zero-area faces, and <25 shard islands", ev)


def _t2_a02_04(ctx: RunContext) -> TestResult:
    err = _ensure_blender_ok(ctx)
    if err:
        return err
    base_ids = _list_base_equipment_ids(ctx)
    bad: List[str] = []
    min_tris = 9999999
    max_tris = 0
    for bid in base_ids:
        e = ctx.get_blender_entry(f"{EQUIPMENT_DIR_REL}/{bid}.fbx")
        if not e or not e.get("exists") or not e.get("import_ok"):
            bad.append(f"{bid}:import_failed")
            continue
        tris = int(e.get("tris", 0))
        min_tris = min(min_tris, tris)
        max_tris = max(max_tris, tris)
        if not (200 <= tris <= 40_000):
            bad.append(f"{bid}(tris={tris})")
    ev = {"checked": len(base_ids), "min_tris": min_tris, "max_tris": max_tris, "bad": bad[:12]}
    if len(base_ids) != 55 or bad:
        return TestResult.failed(f"{len(bad)}/{len(base_ids)} base equipment FBXs outside [200, 40000] triangle budget: {bad[:5]}", ev)
    return TestResult.passed(f"All {len(base_ids)} base equipment FBXs within [200, 40000] tris (range {min_tris}..{max_tris})", ev)


def _t2_a02_05(ctx: RunContext) -> TestResult:
    err = _ensure_blender_ok(ctx)
    if err:
        return err
    base_ids = _list_base_equipment_ids(ctx)
    bad: List[str] = []
    for bid in base_ids:
        e = ctx.get_blender_entry(f"{EQUIPMENT_DIR_REL}/{bid}.fbx")
        if not e or not e.get("exists") or not e.get("import_ok"):
            bad.append(f"{bid}:import_failed")
            continue
        cams = int(e.get("camera_count", 0))
        lights = int(e.get("light_count", 0))
        if cams != 0 or lights != 0:
            bad.append(f"{bid}(cams={cams},lights={lights})")
    ev = {"checked": len(base_ids), "bad": bad[:12]}
    if len(base_ids) != 55 or bad:
        return TestResult.failed(f"{len(bad)}/{len(base_ids)} base equipment FBXs contain embedded cameras/lights: {bad[:5]}", ev)
    return TestResult.passed(f"All {len(base_ids)} base equipment FBXs contain 0 cameras and 0 lights", ev)


# =============================================================================
# Area A03 — GRUPO Tab Video & Media Pipeline (5 Tests)
# =============================================================================


def _t2_a03_01(ctx: RunContext) -> TestResult:
    rel = "Game/Assets/StreamingAssets/Videos/party_formation_bg.mp4"
    probe = ctx.media.ffprobe_file(rel)
    vid = probe.get("video") or {}
    fps = float(vid.get("fps") or 0.0)
    fsize = int(probe.get("file_size") or 0)
    br = int(probe.get("bit_rate") or 0)
    ev = {"probe_ok": probe.get("ok"), "fps": fps, "file_size": fsize, "bit_rate": br, "error": probe.get("error")}
    if not probe.get("ok") or not vid or not (15.0 <= fps <= 60.0) or not (100_000 < fsize < 52_428_800) or br <= 0:
        return ctx.progressive_fail(
            "FAIL_UNTIL_M1",
            f"party_formation_bg.mp4 failed media bounds (ok={probe.get('ok')}, fps={fps}, size={fsize}, bitrate={br})",
            ev,
        )
    return TestResult.passed(f"party_formation_bg.mp4 verified: {fps:.2f} fps, {fsize} bytes, bitrate={br}", ev)


def _t2_a03_02(ctx: RunContext) -> TestResult:
    mp4s = ctx.static.glob_rel("Game/Assets/StreamingAssets/Videos/**/*.mp4")
    party_rel = "Game/Assets/StreamingAssets/Videos/party_formation_bg.mp4"
    bad: List[str] = []
    for rel in mp4s:
        p = ctx.media.ffprobe_file(rel)
        vid = p.get("video") or {}
        codec = (vid.get("codec_name") or "").lower()
        pix = (vid.get("pix_fmt") or "").lower()
        if not p.get("ok") or codec != "h264" or pix != "yuv420p":
            bad.append(f"{Path(rel).name}(ok={p.get('ok')},codec={codec},pix={pix})")
    ev = {"mp4_count": len(mp4s), "party_present": party_rel in mp4s, "bad_videos": bad[:12]}
    if party_rel not in mp4s or len(mp4s) < 20 or bad:
        return ctx.progressive_fail(
            "FAIL_UNTIL_M1",
            f"StreamingAssets MP4 codec/pixel-format check failed: count={len(mp4s)}, party={party_rel in mp4s}, bad={bad[:5]}",
            ev,
        )
    return TestResult.passed(f"All {len(mp4s)} StreamingAssets MP4 videos strictly use H.264 + yuv420p", ev)


def _t2_a03_03(ctx: RunContext) -> TestResult:
    stage_rel = "Game/Assets/Scripts/Presentation/UI/PartyFormation3DStage.cs"
    raw = ctx.static.read_text(stage_rel) or ""
    nocomment = _strip_comments_keep_strings(raw)
    has_custom = "CustomBackdropVideoRelativePaths" in nocomment and '"Videos/party_formation_bg.mp4"' in nocomment
    has_primary = "PrimaryBackdropVideoRelativePath" in nocomment and '"Videos/mothership_bridge_space_bg.mp4"' in nocomment
    has_fallback = "FallbackBackdropVideoRelativePath" in nocomment and '"Videos/Loading/loading_cosmic_map.mp4"' in nocomment

    # Verify candidate order in ResolveBackdropVideoCandidates
    body = ctx.static.extract_method_body(stage_rel, r"ResolveBackdropVideoCandidates\s*\(") or ""
    idx_custom = body.find("CustomBackdropVideoRelativePaths")
    idx_primary = body.find("PrimaryBackdropVideoRelativePath")
    idx_fallback = body.find("FallbackBackdropVideoRelativePath")
    ordered_ok = idx_custom >= 0 and idx_primary > idx_custom and idx_fallback > idx_primary

    bridge_p = ctx.abs_path("Game/Assets/StreamingAssets/Videos/mothership_bridge_space_bg.mp4")
    cosmic_p = ctx.abs_path("Game/Assets/StreamingAssets/Videos/Loading/loading_cosmic_map.mp4")
    bridge_sz = bridge_p.stat().st_size if bridge_p.is_file() else 0
    cosmic_sz = cosmic_p.stat().st_size if cosmic_p.is_file() else 0

    ev = {
        "has_custom": has_custom,
        "has_primary": has_primary,
        "has_fallback": has_fallback,
        "ordered_ok": ordered_ok,
        "bridge_size": bridge_sz,
        "cosmic_size": cosmic_sz,
    }
    if not (has_custom and has_primary and has_fallback and ordered_ok and bridge_sz > 100_000 and cosmic_sz > 100_000):
        return TestResult.failed("PartyFormation3DStage backdrop video fallback chain or terminal files invalid", ev)
    return TestResult.passed("PartyFormation3DStage ordered video fallback chain & both >100 KB terminal MP4s verified", ev)


def _t2_a03_04(ctx: RunContext) -> TestResult:
    party = ctx.media.ffmpeg_decode_check("Game/Assets/StreamingAssets/Videos/party_formation_bg.mp4", seconds=1.0)
    bridge = ctx.media.ffmpeg_decode_check("Game/Assets/StreamingAssets/Videos/mothership_bridge_space_bg.mp4", seconds=1.0)
    ev = {"party": party, "bridge": bridge}
    if not (party.get("ok") and party.get("exit_code") == 0 and party.get("stderr") == "" and bridge.get("ok") and bridge.get("exit_code") == 0 and bridge.get("stderr") == ""):
        return ctx.progressive_fail("FAIL_UNTIL_M1", f"ffmpeg decode check failed: party={party.get('ok')}, bridge={bridge.get('ok')}", ev)
    return TestResult.passed("Both party_formation_bg.mp4 and mothership_bridge_space_bg.mp4 decode cleanly with 0 ffmpeg errors", ev)


def _t2_a03_05(ctx: RunContext) -> TestResult:
    party_rel = "Game/Assets/StreamingAssets/Videos/party_formation_bg.mp4"
    bridge_rel = "Game/Assets/StreamingAssets/Videos/mothership_bridge_space_bg.mp4"
    ok_p, guid_p = _is_valid_unique_meta_bom_safe(ctx, party_rel)
    ok_b, guid_b = _is_valid_unique_meta_bom_safe(ctx, bridge_rel)
    md5_p = ctx.meta.file_md5(party_rel)
    md5_b = ctx.meta.file_md5(bridge_rel)
    ev = {"party_meta_ok": ok_p, "party_guid": guid_p, "bridge_meta_ok": ok_b, "bridge_guid": guid_b, "md5_distinct": bool(md5_p and md5_b and md5_p != md5_b)}
    if not (ok_p and ok_b and md5_p and md5_b and md5_p != md5_b and guid_p != guid_b):
        return ctx.progressive_fail("FAIL_UNTIL_M1", f"GRUPO vs Bridge video uniqueness/meta check failed: {ev}", ev)
    return TestResult.passed("party_formation_bg.mp4 & mothership_bridge_space_bg.mp4 carry distinct MD5s and unique valid GUIDs", ev)


# =============================================================================
# Area A04 — Visual Zero-Bugs, Tutorial Blur & Global VisualGuard (5 Tests)
# =============================================================================


def _t2_a04_01(ctx: RunContext) -> TestResult:
    audit = ctx.static.audit_tutorial_blur_and_overlays()
    coach_rel = "Game/Assets/Scripts/Presentation/UI/TutorialSpotlightCoach.cs"
    coach_code = ctx.static.read_code_stripped(coach_rel) or ""
    has_viewport_guard = bool(
        re.search(r"vw\s*<=\s*0f?\s*\|\|\s*vh\s*<=\s*0f?", coach_code)
        or re.search(r"float\.IsNaN|float\.IsInfinity|IsFinite", coach_code)
    )
    has_rt_clamp = bool(
        re.search(r"TryComputeBlurRtSize|ComputeBackdropRtSizes", coach_code)
        and "Mathf.Clamp" in coach_code
    )
    ev = {
        "hardcoded_16_9_rt": audit["hardcoded_16_9_rt"],
        "dynamic_rt": audit["dynamic_rt"],
        "has_viewport_guard": has_viewport_guard,
        "has_rt_clamp": has_rt_clamp,
    }
    if audit["hardcoded_16_9_rt"] or not audit["dynamic_rt"] or not has_viewport_guard or not has_rt_clamp:
        return ctx.progressive_fail("FAIL_UNTIL_M1", f"TutorialSpotlightCoach dynamic RT / viewport safety failed: {ev}", ev)
    return TestResult.passed("TutorialSpotlightCoach uses dynamic aspect-preserving RT sizing with <=0/non-finite viewport guards", ev)


def _t2_a04_02(ctx: RunContext) -> TestResult:
    audit = ctx.static.audit_tutorial_blur_and_overlays()
    shader_rel = "Game/Assets/Resources/Shaders/UI/UI_TutorialSpotlightBlur.shader"
    shader_txt = ctx.static.read_text(shader_rel) or ""
    has_radius_guard = bool(re.search(r"max\s*\(\s*float2\s*\(\s*0\.00", shader_txt))
    has_feather_guard = bool(re.search(r"max\s*\(\s*0\.00\d*\s*,\s*_Feather\b", shader_txt))
    has_ring_guard = bool(re.search(r"max\s*\(\s*0\.00\d*\s*,\s*_RingWidth\b", shader_txt))
    has_aspect_guard = bool(re.search(r"max\s*\(\s*0\.\d+\s*,\s*_Aspect\b", shader_txt))
    ev = {
        "blend_ok": audit["blend_ok"],
        "zwrite_off": audit["zwrite_off"],
        "tut1_ok": audit["tut1_ok"],
        "has_radius_guard": has_radius_guard,
        "has_feather_guard": has_feather_guard,
        "has_ring_guard": has_ring_guard,
        "has_aspect_guard": has_aspect_guard,
    }
    if not (audit["blend_ok"] and audit["zwrite_off"] and audit["tut1_ok"] and has_radius_guard and has_feather_guard and has_ring_guard and has_aspect_guard):
        return ctx.progressive_fail("FAIL_UNTIL_M1", f"UI_TutorialSpotlightBlur.shader alpha/NaN guard check failed: {ev}", ev)
    return TestResult.passed("UI_TutorialSpotlightBlur.shader enforces SrcAlpha/ZWrite Off, translucent dim, and zero-radius/feather/ring/aspect NaN guards", ev)


def _t2_a04_03(ctx: RunContext) -> TestResult:
    guard_rel = "Game/Assets/Scripts/Presentation/Interaction/InteractableVisualGuard.cs"
    guard_code = ctx.static.read_code_stripped(guard_rel) or ""
    has_zero_scale = bool(re.search(r"lossyScale\.sqrMagnitude\s*<\s*1e-8f", guard_code))
    has_null_mat = bool(re.search(r"sharedMaterial\s*==\s*null|sharedMaterials", guard_code))
    has_err_shader = "IsErrorShader" in guard_code
    has_max_extent = "MaxVisualHorizontalExtentMeters" in guard_code
    vg = ctx.static.audit_visual_guard_coverage()
    clamp_viols = vg["clamp_violations"]
    ev = {
        "has_zero_scale": has_zero_scale,
        "has_null_mat": has_null_mat,
        "has_err_shader": has_err_shader,
        "has_max_extent": has_max_extent,
        "clamps": vg["clamps"],
        "clamp_violations": clamp_viols,
    }
    if not (has_zero_scale and has_null_mat and has_err_shader and has_max_extent) or clamp_viols:
        return ctx.progressive_fail(
            "FAIL_UNTIL_M6",
            f"InteractableVisualGuard invariants or Phase 3-6 <=23.5f clamp failed: clamp_violations={clamp_viols}",
            ev,
        )
    return TestResult.passed("InteractableVisualGuard zero-scale/null-mat/error-shader checks & all 4 Phase 3-6 <=23.5f clamps verified", ev)


def _t2_a04_04(ctx: RunContext) -> TestResult:
    tut_files = ctx.static.glob_rel("Game/Assets/Scripts/Presentation/**/*Tutorial*.cs")
    banned_pats: List[Tuple[str, str]] = [
        ("using_UnityEngine_UI", r"\busing\s+UnityEngine\.UI\s*;"),
        ("PartyUiKit_CreateCanvas", r"\bPartyUiKit\s*\.\s*CreateCanvas\b"),
        ("typeof_RawImage", r"\btypeof\s*\(\s*RawImage\s*\)"),
        ("AddComponent_Canvas", r"\bAddComponent\s*<\s*Canvas\s*>"),
        ("HorizontalLayoutGroup", r"\bHorizontalLayoutGroup\b"),
    ]
    hits: List[str] = []
    for rel in tut_files:
        code = ctx.static.read_code_stripped(rel) or ""
        for lbl, pat in banned_pats:
            if re.search(pat, code):
                hits.append(f"{Path(rel).name}:{lbl}")
    ev = {"files_scanned": len(tut_files), "legacy_ugui_hits": hits}
    if len(tut_files) < 5 or hits:
        return ctx.progressive_fail("FAIL_UNTIL_M1", f"Legacy uGUI tutorial pollution ({len(hits)} hits across {len(tut_files)} files): {hits[:6]}", ev)
    return TestResult.passed(f"0 legacy uGUI canvas/RawImage hits across all {len(tut_files)} Presentation tutorial scripts", ev)


def _t2_a04_05(ctx: RunContext) -> TestResult:
    boot_rel = "Game/Assets/Scripts/Presentation/GameBootstrapController.cs"
    body = ctx.static.extract_method_body(boot_rel, r"ResolveTargetSceneForSession\s*\(") or ""
    nocomment = _strip_comments_keep_strings(body)
    has_null_guard = bool(re.search(r"if\s*\(\s*session\s*==\s*null\s*\)\s*return\s+false\s*;", nocomment))
    has_whitespace_check = bool(re.search(r"string\.IsNullOrWhiteSpace\s*\(", nocomment))
    has_default_fallback = "mothership_hub" in nocomment and "return false;" in nocomment

    route_groups: List[Tuple[str, Tuple[str, ...]]] = [
        ("KharDun_A", ("Scene_KharDun_A", "Scene_KharDun_CenarioA", "chapter01_khardun")),
        ("KharDun_B", ("Scene_KharDun_B", "Scene_KharDun_CenarioB", "cavern")),
        ("KharDun_C", ("Scene_KharDun_C", "Scene_KharDun_CenarioC", "cenarioC")),
        ("VaelMora", ("Scene_VaelMora", "VaelMoraIds.SceneName")),
        ("FerrumIX", ("Scene_FerrumIX", "FerrumIXIds.SceneName")),
        ("NoZero", ("Scene_NoZero", "NoZeroIds.SceneName")),
        ("Miragem", ("Scene_MiragemDeVidro", "MiragemIds.SceneName")),
        ("SelvaVyr", ("Scene_SelvaVyr", "SelvaVyrIds.SceneName")),
        ("AureaNexo", ("Scene_AureaNexo", "AureaNexoWorldData.SceneName")),
        ("Hangar_360", ("Scene_Hangar_360", "HangarInteriorGridData.SceneName", "Scene_HangarInterior")),
        ("MotherShip", ("Scene_MotherShip_Base", "mothership_hub")),
    ]
    missing_routes = [lbl for lbl, toks in route_groups if not any(t in nocomment for t in toks)]
    ev = {
        "has_null_guard": has_null_guard,
        "has_whitespace_check": has_whitespace_check,
        "has_default_fallback": has_default_fallback,
        "missing_routes": missing_routes,
    }
    if not (has_null_guard and has_whitespace_check and has_default_fallback) or missing_routes:
        return ctx.progressive_fail("FAIL_UNTIL_M1", f"ResolveTargetSceneForSession guards/routes incomplete: {ev}", ev)
    return TestResult.passed("ResolveTargetSceneForSession null/whitespace guards & all 11 canonical scene routes verified", ev)


# =============================================================================
# Area A05 — Weapon Basic Attack Combos (5 Tests)
# =============================================================================


def _t2_a05_01(ctx: RunContext) -> TestResult:
    return ctx.get_csharp_result("T2-A05-01")


def _t2_a05_02(ctx: RunContext) -> TestResult:
    return ctx.get_csharp_result("T2-A05-02")


def _t2_a05_03(ctx: RunContext) -> TestResult:
    return ctx.get_csharp_result("T2-A05-03")


def _t2_a05_04(ctx: RunContext) -> TestResult:
    audit = ctx.static.audit_weapon_and_cast_presentation()
    wmsc_nocomment = "\n".join(_strip_comments_keep_strings(ctx.static.read_text(f) or "") for f in audit["wmsc_files"])
    gun_nocomment = "\n".join(_strip_comments_keep_strings(ctx.static.read_text(f) or "") for f in audit["gun_files"])
    combined = wmsc_nocomment + "\n" + gun_nocomment

    # Parse all balanced '{ ... }' WeaponMotionPreset initializer blocks accurately (no fixed-char truncation)
    preset_blocks: List[Tuple[str, str]] = []
    for pm in re.finditer(r"(_presets\s*\[[^\]]*\]\s*=\s*)?new\s+WeaponMotionPreset\s*\{", combined):
        brace_idx = pm.end() - 1
        blk = _extract_balanced_brace_block(combined, brace_idx)
        if blk:
            preset_blocks.append((pm.group(1) or "", blk))

    def _extract_clips_from_preset_block(blk: str) -> List[str]:
        clips: List[str] = []
        for idx in (1, 2, 3):
            cm = re.search(rf'ComboHit{idx}Clip\s*=\s*"([^"]+)"', blk)
            if cm and cm.group(1).strip():
                clips.append(cm.group(1).strip())
        uniq = sorted(set(clips))
        if len(uniq) >= 3:
            return uniq
        for am in re.finditer(
            r'(?:Fire|Combo|Attack|Shoot)\w*Clips?\b[^;={]*=\s*(?:new(?:\s+string)?\s*\[\s*\])?\s*\{',
            blk,
        ):
            arr_blk = _extract_balanced_brace_block(blk, am.end() - 1)
            arr_uniq = sorted({c.strip() for c in re.findall(r'"([^"]+)"', arr_blk) if c.strip()})
            if len(arr_uniq) >= 3:
                return arr_uniq
            clips.extend(arr_uniq)
        return sorted(set(clips))

    def _has_3_distinct_clips_for_subtype(subtype_pat: str) -> Tuple[bool, List[str]]:
        clips_found: List[str] = []
        # 1. Balanced WeaponMotionPreset { ... } initializer blocks
        for prefix, blk in preset_blocks:
            matches_key = bool(re.search(subtype_pat, prefix))
            matches_style = bool(re.search(r"\bStyle\s*=\s*[^;\n,]*" + subtype_pat, blk))
            if matches_key or matches_style:
                uniq = _extract_clips_from_preset_block(blk)
                if len(uniq) >= 3:
                    return True, uniq
                clips_found.extend(uniq)

        # 2. Direct array-based Fire/Combo/Attack/Shoot*Clips definitions matching subtype
        for am in re.finditer(
            r'(?:Fire|Combo|Attack|Shoot|Pistol|DualPistol|Shield|TwoHandShield)\w*Clips?\b[^;={]*=\s*(?:new(?:\s+string)?\s*\[\s*\])?\s*\{',
            combined,
        ):
            decl_hdr = combined[am.start() : am.end()]
            if not re.search(subtype_pat, decl_hdr):
                continue
            arr_blk = _extract_balanced_brace_block(combined, am.end() - 1)
            uniq = sorted({c.strip() for c in re.findall(r'"([^"]+)"', arr_blk) if c.strip()})
            if len(uniq) >= 3:
                return True, uniq
            clips_found.extend(uniq)

        # 3. Switch case arms (bounded by unmatched closing `}` or depth-0 `case`/`default:`/`break;`)
        for cm in re.finditer(r"\bcase\s+[^:\n]*" + subtype_pat + r"[^:\n]*:", combined):
            arm = _extract_switch_case_arm(combined, cm.end())
            if re.search(r"\b(?:Fire|Combo|Attack|Shoot|Clips?|new)\b|=>|\?", arm):
                uniq = sorted({c.strip() for c in re.findall(r'"([^"]+)"', arm) if c.strip()})
                if len(uniq) >= 3:
                    return True, uniq
                clips_found.extend(uniq)

        # 4. C# 9.0 switch-expression arms (`subtype_pat => ...` bounded by depth-0 `,`, `;`, or unmatched `}`)
        for sm in re.finditer(subtype_pat + r"(?:\s+when\s+[^\n=>]+)?\s*=>", combined):
            arm = _extract_switch_expr_arm(combined, sm.end())
            uniq = sorted({c.strip() for c in re.findall(r'"([^"]+)"', arm) if c.strip()})
            if len(uniq) >= 3:
                return True, uniq
            clips_found.extend(uniq)

        return False, sorted(set(clips_found))

    subtypes = [
        ("Pistol1H", r"\b(?:Pistol(?:1H)?(?:Fire|Combo|Attack|Shoot)?Clips|Pistol1H|OneHandPistol|GunFamily\.Pistol)\b"),
        ("DualPistols", r"\b(?:DualPistols?(?:Fire|Combo|Attack|Shoot)?Clips|DualPistols|GunFamily\.DualPistols?)\b"),
        ("Shield1H", r"\b(?:SwordAndShield|Shield1H(?:Combo|Attack|Bash)?Clips|Shield1H|OneHandShield)\b"),
        ("TwoHandShield", r"\b(?:TwoHandShield(?:Combo|Attack|Bash)?Clips|TwoHandShield|Shield2H|TowerShield)\b"),
    ]
    details: Dict[str, Any] = {}
    missing: List[str] = []
    clip_sets: Dict[str, Set[str]] = {}
    for lbl, pat in subtypes:
        ok, clips = _has_3_distinct_clips_for_subtype(pat)
        details[lbl] = {"ok": ok, "clips": clips}
        if not ok:
            missing.append(lbl)
        else:
            clip_sets[lbl] = {c.lower() for c in clips}

    clobbers: List[str] = []
    if "Pistol1H" in clip_sets and "DualPistols" in clip_sets and clip_sets["Pistol1H"] == clip_sets["DualPistols"]:
        clobbers.append("Pistol1H==DualPistols")
    if "Shield1H" in clip_sets and "TwoHandShield" in clip_sets and clip_sets["Shield1H"] == clip_sets["TwoHandShield"]:
        clobbers.append("Shield1H==TwoHandShield")

    ev = {"subtypes": details, "missing_3clip_subtypes": missing, "clobbers": clobbers}
    if missing or clobbers:
        return ctx.progressive_fail("FAIL_UNTIL_M2", f"Disambiguated weapon subtypes missing distinct >=3-clip combos: missing={missing}, clobbers={clobbers}", ev)
    return TestResult.passed("All 4 disambiguated weapon subtypes (Pistol 1H, DualPistols, Shield 1H, TwoHandShield) have distinct >=3-clip combos", ev)


def _t2_a05_05(ctx: RunContext) -> TestResult:
    audit = ctx.static.audit_weapon_and_cast_presentation()
    hero_files = ctx.static.glob_rel("Game/Assets/Scripts/Presentation/HeroAnimationController*.cs")
    target_files = list(audit["wmsc_files"]) + hero_files
    hits: List[str] = []
    for rel in target_files:
        lits = ctx.static.extract_c_sharp_string_literals(rel)
        count = sum(1 for s in lits if "ataquecriticalandaumacasapratras" in s.lower())
        if count > 0:
            hits.append(f"{Path(rel).name}:{count}")
    ev = {"files_checked": len(target_files), "hits": hits}
    if hits:
        return ctx.progressive_fail("FAIL_UNTIL_M2", f"Displaced 'ataquecriticalandaumacasapratras' clip still referenced in primary weapon/hero animation files: {hits}", ev)
    return TestResult.passed(f"0 'ataquecriticalandaumacasapratras' references across {len(target_files)} weapon/hero animation files", ev)


# =============================================================================
# Area A06 — 22 Arcana Classes Skill Animations & Cast Clips (5 Tests)
# =============================================================================


def _t2_a06_01(ctx: RunContext) -> TestResult:
    return ctx.get_csharp_result("T2-A06-01")


def _t2_a06_02(ctx: RunContext) -> TestResult:
    return ctx.get_csharp_result("T2-A06-02")


def _t2_a06_03(ctx: RunContext) -> TestResult:
    metas = ctx.meta.scan_hero_anim_metas()
    non_humanoid: List[str] = []
    bad_class_anim: List[str] = []
    class_anim_count = 0

    for clip, info in metas.items():
        if info["animation_type"] != 3:
            non_humanoid.append(f"{clip}(type={info['animation_type']})")
        if info["is_class_anim"] or info["is_m2_authored"]:
            class_anim_count += 1
            if not info["uses_copy_from_other"]:
                bad_class_anim.append(f"{clip}(no_copy_avatar:setup={info['avatar_setup']})")
            elif info["avatar_source_guid"] != ctx.meta.MIXAMO_TPOSE_AVATAR_GUID:
                bad_class_anim.append(f"{clip}(wrong_avatar_guid={info['avatar_source_guid']})")

    ev = {
        "total_hero_anims": len(metas),
        "class_or_m2_anims": class_anim_count,
        "non_humanoid": non_humanoid[:12],
        "bad_class_anim": bad_class_anim[:12],
    }
    if len(metas) < 280 or class_anim_count < 34 or non_humanoid or bad_class_anim:
        return TestResult.failed(
            f"Hero animation Unity 6 .fbx.meta contract failed: total={len(metas)}, non_humanoid={len(non_humanoid)}, bad_class_anim={len(bad_class_anim)}",
            ev,
        )
    return TestResult.passed(
        f"All {len(metas)} Hero anims are Humanoid (type 3) & all {class_anim_count} ClassAnim/M2 clips link Mixamo_TPose_Avatar",
        ev,
    )


def _t2_a06_04(ctx: RunContext) -> TestResult:
    metas = ctx.meta.scan_hero_anim_metas()
    role_counts: Dict[str, int] = {"stance": 0, "combo": 0, "spell": 0, "channel": 0, "release": 0}
    bad_meta: List[str] = []
    bad_loop: List[str] = []

    for clip, info in metas.items():
        if not info["is_m2_authored"]:
            continue
        role = info["role"]
        if role in role_counts:
            role_counts[role] += 1
        if info["animation_type"] != 3 or not info["uses_copy_from_other"] or info["avatar_source_guid"] != ctx.meta.MIXAMO_TPOSE_AVATAR_GUID:
            bad_meta.append(clip)
        loops = info["loop_times"]
        if role in ("stance", "channel"):
            if not loops or not all(lt == 1 for lt in loops):
                bad_loop.append(f"{clip}({role}:loops={loops},need=1)")
        elif role in ("combo", "spell", "release"):
            if not loops or not all(lt == 0 for lt in loops):
                bad_loop.append(f"{clip}({role}:loops={loops},need=0)")

    issues: List[str] = []
    min_req = {"stance": 10, "combo": 3, "spell": 7, "channel": 4, "release": 4}
    for r, req_n in min_req.items():
        if role_counts[r] < req_n:
            issues.append(f"{r}={role_counts[r]}(need>={req_n})")
    if bad_meta:
        issues.append(f"bad_humanoid_avatar={len(bad_meta)}")
    if bad_loop:
        issues.append(f"bad_loopTime={len(bad_loop)}")

    ev = {"role_counts": role_counts, "bad_meta": bad_meta[:10], "bad_loop": bad_loop[:12], "issues": issues}
    if issues:
        return ctx.progressive_fail("FAIL_UNTIL_M2", "Hero M2 clip populations / loopTime contract failed: " + "; ".join(issues), ev)
    return TestResult.passed(f"M2 Hero clip roles populated ({role_counts}) with 100% strict loopTime & Mixamo Humanoid avatar", ev)


def _t2_a06_05(ctx: RunContext) -> TestResult:
    return ctx.get_csharp_result("T2-A06-05")


# =============================================================================
# Area A07 — Real-Time Casting Time Engine & Physics-Defying Spells (5 Tests)
# =============================================================================


def _t2_a07_01(ctx: RunContext) -> TestResult:
    return ctx.get_csharp_result("T2-A07-01")


def _t2_a07_02(ctx: RunContext) -> TestResult:
    return ctx.get_csharp_result("T2-A07-02")


def _t2_a07_03(ctx: RunContext) -> TestResult:
    return ctx.get_csharp_result("T2-A07-03")


def _t2_a07_04(ctx: RunContext) -> TestResult:
    return ctx.get_csharp_result("T2-A07-04")


def _t2_a07_05(ctx: RunContext) -> TestResult:
    return ctx.get_csharp_result("T2-A07-05")


# =============================================================================
# Area A08 — 24+ AAA VFX Archetypes, 3D VFX Meshes & Skill Icons (5 Tests)
# =============================================================================


def _t2_a08_01(ctx: RunContext) -> TestResult:
    return ctx.get_csharp_result("T2-A08-01")


def _t2_a08_02(ctx: RunContext) -> TestResult:
    return ctx.get_csharp_result("T2-A08-02")


def _t2_a08_03(ctx: RunContext) -> TestResult:
    err = _ensure_blender_ok(ctx)
    if err:
        return err
    vfx_fbxs = _list_non_banned_vfx_fbxs(ctx)
    bad_meshes: List[str] = []
    for rel in vfx_fbxs:
        e = ctx.get_blender_entry(rel)
        name = Path(rel).stem
        if not e or not e.get("exists") or not e.get("import_ok"):
            bad_meshes.append(f"{name}:import_failed")
            continue
        tris = int(e.get("tris", 0))
        sz = e.get("bbox_size") or [0.0, 0.0, 0.0]
        sz_finite = bool(sz) and all(math.isfinite(float(x)) for x in sz)
        max_dim = max(float(x) for x in sz) if sz_finite else float("inf")
        uvs = int(e.get("uv_layers", 0))
        raw_nan = int(e.get("raw_fbx_nan_verts", 0))
        nan_v = int(e.get("nan_verts", 0))
        if not (12 <= tris <= 4000) or not sz_finite or max_dim > 4.0 or uvs < 1 or raw_nan != 0 or nan_v != 0:
            bad_meshes.append(f"{name}(tris={tris},maxDim={max_dim:.2f},uvs={uvs},rawNan={raw_nan})")

    # Static check: detect ACTIVE VortexFunnel spawns without false-failing defensive sanitizers
    vfx_cs_files = sorted(
        set(
            ctx.static.glob_rel("Game/Assets/Scripts/Presentation/SkillWorldVfx*.cs")
            + ctx.static.glob_rel("Game/Assets/Scripts/Presentation/AetherMagicArtEffect3DController*.cs")
        )
    )
    active_spawn_pats = [
        re.compile(r"AddPooledMeshFx\s*\([^;]*VfxMeshKind\.VortexFunnel"),
        re.compile(r"AcquireMeshNode\s*\([^;]*VfxMeshKind\.VortexFunnel"),
        re.compile(r"Spawn\w*\s*\([^;]*VfxMeshKind\.VortexFunnel"),
    ]
    active_vortex_hits: List[str] = []
    for rel in vfx_cs_files:
        nocomment = _strip_comments_keep_strings(ctx.static.read_text(rel) or "")
        for pat in active_spawn_pats:
            for m in pat.finditer(nocomment):
                line_no = nocomment.count("\n", 0, m.start()) + 1
                active_vortex_hits.append(f"{Path(rel).name}:{line_no}")
        if Path(rel).name != "VfxObjectPoolAndLibrary.cs":
            lits = ctx.static.extract_c_sharp_string_literals(rel)
            for s in lits:
                if "vfx_vortex_funnel" in s.lower():
                    active_vortex_hits.append(f"{Path(rel).name}:literal_vfx_vortex_funnel")

    ev = {
        "vfx_fbx_count": len(vfx_fbxs),
        "bad_meshes": bad_meshes[:12],
        "active_vortex_spawns": active_vortex_hits[:12],
    }
    if not vfx_fbxs or bad_meshes or active_vortex_hits:
        return ctx.progressive_fail(
            "FAIL_UNTIL_M3",
            f"VFX 3D mesh/VortexFunnel bounds failed: bad_meshes={len(bad_meshes)}, active_vortex_spawns={len(active_vortex_hits)} ({active_vortex_hits[:4]})",
            ev,
        )
    return TestResult.passed(
        f"All {len(vfx_fbxs)} non-banned VFX FBXs pass [12..4000] tris/<=4.0m/UV/0-NaN and 0 active VortexFunnel spawns remain",
        ev,
    )


def _t2_a08_04(ctx: RunContext) -> TestResult:
    dirs = [
        "Game/Assets/Resources/Textures/UI/Skills",
        "Game/Assets/Resources/Textures/UI/SpaceCombat/Skills",
    ]
    if ctx.abs_path("Game/Assets/Resources/Textures/UI/SpaceSkills").is_dir():
        dirs.append("Game/Assets/Resources/Textures/UI/SpaceSkills")

    scanned: List[Dict[str, Any]] = []
    for d in dirs:
        scanned.extend(ctx.static.scan_png_dir(d))

    bad: List[str] = []
    for item in scanned:
        if not item.get("valid_png") or int(item.get("size_bytes", 0)) <= 0:
            bad.append(f"{item['path']}:invalid_png")
        elif int(item.get("width", 0)) < 128 or int(item.get("height", 0)) < 128:
            bad.append(f"{item['path']}:{item.get('width')}x{item.get('height')}")

    ev = {"dirs": dirs, "total_scanned": len(scanned), "bad_count": len(bad), "sample_bad": bad[:12]}
    if len(scanned) < 250 or bad:
        return TestResult.failed(f"Skill icon PNG integrity failed: scanned={len(scanned)} (need >=250), bad={len(bad)} ({bad[:5]})", ev)
    return TestResult.passed(f"All {len(scanned)} skill icon PNGs valid and >=128x128", ev)


def _t2_a08_05(ctx: RunContext) -> TestResult:
    safety = ctx.static.scan_blender_scripts_safety()
    win_hits = safety["windows_paths"]
    ev = {"windows_path_count": len(win_hits), "sample": win_hits[:12]}
    if win_hits:
        return ctx.progressive_fail(
            "FAIL_UNTIL_M3",
            f"Found {len(win_hits)} hardcoded Windows drive path(s) in build_aaa_vfx_meshes.py / *_aaa.py: {win_hits[:3]}",
            ev,
        )
    return TestResult.passed("0 hardcoded Windows drive paths in build_aaa_vfx_meshes.py and *_aaa.py Blender scripts", ev)


# =============================================================================
# Area A09 — Core Stats, XP Curve, TTK, Monster Damage, Loot & Forge (6 Tests)
# =============================================================================


def _t2_a09_01(ctx: RunContext) -> TestResult:
    return ctx.get_csharp_result("T2-A09-01")


def _t2_a09_02(ctx: RunContext) -> TestResult:
    return ctx.get_csharp_result("T2-A09-02")


def _t2_a09_03(ctx: RunContext) -> TestResult:
    return ctx.get_csharp_result("T2-A09-03")


def _t2_a09_04(ctx: RunContext) -> TestResult:
    return ctx.get_csharp_result("T2-A09-04")


def _t2_a09_05(ctx: RunContext) -> TestResult:
    cs_res = ctx.get_csharp_result("T2-A09-05")
    vac_ok, vac_ev = _check_world_loot_multi_collect_vacuum(ctx)
    if vac_ok:
        py_res = TestResult.passed(f"WorldLootDropManager implements multi-collect [F] loot vacuum (radius={vac_ev['max_radius']}m >= 3.0m)", vac_ev)
    else:
        py_res = ctx.progressive_fail(
            "FAIL_UNTIL_M3",
            f"WorldLootDropManager.cs lacks genuine multi-collect [F] loot vacuum (>=3.0m) distinct from single-item TryCollectNearest: {vac_ev}",
            vac_ev,
        )
    return ctx.combine_results(
        [("csharp_blacksmith", cs_res), ("python_loot_vacuum", py_res)],
        "Blacksmith rejects 0 SOB/0 Dust/+17/null & WorldLootDropManager supports >=3.0m multi-collect [F] vacuum",
    )


def _t2_a09_06(ctx: RunContext) -> TestResult:
    return ctx.get_csharp_result("T2-A09-06")


# =============================================================================
# Area A10 — Modo Espaco, MotherShip, Hangar 360 & Secret Planet (6 Tests)
# =============================================================================


def _t2_a10_01(ctx: RunContext) -> TestResult:
    return ctx.get_csharp_result("T2-A10-01")


def _t2_a10_02(ctx: RunContext) -> TestResult:
    return ctx.get_csharp_result("T2-A10-02")


def _t2_a10_03(ctx: RunContext) -> TestResult:
    return ctx.get_csharp_result("T2-A10-03")


def _t2_a10_04(ctx: RunContext) -> TestResult:
    return ctx.get_csharp_result("T2-A10-04")


def _t2_a10_05(ctx: RunContext) -> TestResult:
    entry_rel = "Game/Assets/Scripts/Presentation/SpaceFlightWorld3DController.EnemyGuardsAndPlanetEntry.cs"
    body = ctx.static.extract_method_body(entry_rel, r"\bbool\s+IsMappedPlanetOpenNow\s*\(") or ""
    nocomment = _strip_comments_keep_strings(body)
    if not nocomment:
        return ctx.progressive_fail("FAIL_UNTIL_M4", "IsMappedPlanetOpenNow method not found in SpaceFlightWorld3DController.EnemyGuardsAndPlanetEntry.cs")

    gate_checks = [
        ("planet_ferrum", ("planet_ferrum", "Scene_FerrumIX", "FerrumIX")),
        ("planet_cristal", ("planet_cristal", "Scene_NoZero", "NoZero")),
        ("planet_duna", ("planet_duna", "Scene_MiragemDeVidro", "Miragem")),
        ("planet_vyr", ("planet_vyr", "Scene_SelvaVyr", "SelvaVyr")),
    ]
    missing_or_ungated: List[str] = []
    for planet_id, toks in gate_checks:
        ok_gate, gate_reason = _has_planet_blocking_gate(nocomment, toks)
        if not ok_gate:
            missing_or_ungated.append(f"{planet_id}:{gate_reason}")

    ev = {"missing_or_ungated": missing_or_ungated}
    if missing_or_ungated:
        return ctx.progressive_fail("FAIL_UNTIL_M4", f"SpaceFlight IsMappedPlanetOpenNow lacks Phase 3-6 blocking gates: {missing_or_ungated}", ev)
    return TestResult.passed("IsMappedPlanetOpenNow enforces blocking progression/level/warp/shield gates for all 4 Phase 3-6 planets", ev)


def _t2_a10_06(ctx: RunContext) -> TestResult:
    session_code = ctx.static.read_code_stripped("Game/Assets/Scripts/Backend/GameSession.cs") or ""
    save_code = ctx.static.read_code_stripped("Game/Assets/Scripts/Backend/SaveRepository.cs") or ""
    contract6_fields = [
        "ColonizedExplorationPlanetIds",
        "CompletedAureaNexoContractIds",
        "CosmicMapMinigamePiecesCollected",
        "SecretPlanetAetherUnlocked",
        "PhaseEnigmaSolvedFlags",
    ]
    contract6_collections = (
        "ColonizedExplorationPlanetIds",
        "CompletedAureaNexoContractIds",
        "PhaseEnigmaSolvedFlags",
    )
    missing_session = [f for f in contract6_fields if f not in session_code]
    missing_save = [f for f in contract6_fields if f not in save_code]
    has_null_safe_init, unsafe_collections = _check_save_collection_null_safety(save_code, contract6_collections)
    ev = {
        "missing_in_session": missing_session,
        "missing_in_save": missing_save,
        "has_null_safe_init": has_null_safe_init,
        "unsafe_collections": unsafe_collections,
    }
    if missing_session or missing_save or not has_null_safe_init:
        return ctx.progressive_fail(
            "FAIL_UNTIL_M4",
            f"Contract #6 persistence fields missing: session={missing_session}, save={missing_save}, null_safe={has_null_safe_init} (unsafe={unsafe_collections})",
            ev,
        )
    return TestResult.passed("All 5 Contract #6 fields wired in GameSession & SaveRepository with null-safe legacy v6 defaults", ev)


# =============================================================================
# Area A11 — Terra Nova, Aurea Nexo & Dream World Hubs/Modes (5 Tests)
# =============================================================================


def _t2_a11_01(ctx: RunContext) -> TestResult:
    return ctx.get_csharp_result("T2-A11-01")


def _t2_a11_02(ctx: RunContext) -> TestResult:
    files = sorted(
        set(
            ctx.static.glob_rel("Game/Assets/Scripts/Presentation/AureaNexo/*.cs")
            + ctx.static.glob_rel("Game/Assets/Scripts/Core/World/AureaNexo*.cs")
        )
    )
    static_leaks: List[str] = []
    for rel in files:
        code = ctx.static.read_code_stripped(rel) or ""
        if re.search(
            r"\bstatic\b[^;(\n]*(?:HashSet|List|Dictionary)<[^;(\n]*>\s*[A-Za-z_]*Contract[A-Za-z0-9_]*\s*(?:=|;|\{)",
            code,
        ):
            static_leaks.append(Path(rel).name)

    save_audit = ctx.static.audit_save_repository_persistence()
    wired_session = "CompletedAureaNexoContractIds" not in save_audit["missing_in_session"]
    wired_save = "CompletedAureaNexoContractIds" not in save_audit["missing_in_save"]
    ev = {
        "files_checked": len(files),
        "static_contract_leaks": static_leaks,
        "wired_session": wired_session,
        "wired_save": wired_save,
    }
    if static_leaks or not wired_session or not wired_save:
        return ctx.progressive_fail(
            "FAIL_UNTIL_M4",
            f"Aurea Nexo contract persistence isolation failed: static_leaks={static_leaks}, session={wired_session}, save={wired_save}",
            ev,
        )
    return TestResult.passed("Aurea Nexo has 0 static mutable contract collections and persists CompletedAureaNexoContractIds via GameSession/SaveRepository", ev)


def _t2_a11_03(ctx: RunContext) -> TestResult:
    return ctx.get_csharp_result("T2-A11-03")


def _t2_a11_04(ctx: RunContext) -> TestResult:
    sh = ctx.static.audit_space_and_hubs()
    nightmare_rel = "Game/Assets/Scripts/Presentation/Dream/DreamNightmare.cs"
    nightmare_raw = ctx.static.read_text(nightmare_rel) or ""
    nightmare_spheres = ctx.static.count_create_primitives(nightmare_rel, "Sphere")
    loads_dream_mesh = ("DreamAssets" in nightmare_raw) or ("Resources.Load" in nightmare_raw)
    ev = {
        "dream_hardcoded_combo_0": sh["dream_hardcoded_combo_0"],
        "nightmare_spheres": nightmare_spheres,
        "loads_dream_mesh": loads_dream_mesh,
    }
    if sh["dream_hardcoded_combo_0"] or nightmare_spheres > 0 or not loads_dream_mesh:
        return ctx.progressive_fail(
            "FAIL_UNTIL_M4",
            f"Dream World combo/Nightmare AAA check failed: hardcoded_combo_0={sh['dream_hardcoded_combo_0']}, spheres={nightmare_spheres}, loads_mesh={loads_dream_mesh}",
            ev,
        )
    return TestResult.passed("Dream World dynamically cycles attack combos and DreamNightmare loads sculpted 3D mesh with 0 Sphere primitives", ev)


def _t2_a11_05(ctx: RunContext) -> TestResult:
    bgms = [
        "Game/Assets/Resources/Audio/BGM/bgm_aurea_nexo.ogg",
        "Game/Assets/Resources/Audio/BGM/bgm_dream_world.ogg",
    ]
    results: Dict[str, Any] = {}
    issues: List[str] = []
    for rel in bgms:
        stem = Path(rel).stem
        v = ctx.media.validate_ogg_vorbis(rel, min_duration=15.0, min_sample_rate=44100)
        ok_m, m_detail = _is_valid_unique_meta_bom_safe(ctx, rel)
        results[stem] = {"vorbis": v, "meta_ok": ok_m, "meta_detail": m_detail}
        if not v.get("ok"):
            issues.append(f"{stem}:vorbis_invalid({v.get('error') or v.get('codec_name')})")
        if not ok_m:
            issues.append(f"{stem}:meta_invalid({m_detail})")
    if issues:
        return ctx.progressive_fail("FAIL_UNTIL_M4", "Hub/Dream BGM validation failed: " + "; ".join(issues), results)
    return TestResult.passed("Both bgm_aurea_nexo.ogg & bgm_dream_world.ogg verified valid Vorbis >=44.1kHz >=15s with unique .meta", results)


# =============================================================================
# Area A12 — Phase 1 (Khar-Dun) & Phase 2 (Vael-Mora) (5 Tests)
# =============================================================================


def _t2_a12_01(ctx: RunContext) -> TestResult:
    return ctx.get_csharp_result("T2-A12-01")


def _t2_a12_02(ctx: RunContext) -> TestResult:
    return ctx.get_csharp_result("T2-A12-02")


def _t2_a12_03(ctx: RunContext) -> TestResult:
    return ctx.get_csharp_result("T2-A12-03")


def _t2_a12_04(ctx: RunContext) -> TestResult:
    cs_res = ctx.get_csharp_result("T2-A12-04")
    vm = ctx.static.audit_vaelmora_world_and_combat()
    ev = {"has_wrong_hydra": vm["has_wrong_hydra"], "has_vael_species": vm["has_vael_species"]}
    if vm["has_wrong_hydra"] or not vm["has_vael_species"]:
        py_res = ctx.progressive_fail(
            "FAIL_UNTIL_M5",
            f"VaelMoraSceneRuntimeController.Arena.cs boss species bug: has_wrong_hydra={vm['has_wrong_hydra']}, has_vael_species={vm['has_vael_species']}",
            ev,
        )
    else:
        py_res = TestResult.passed("VaelMora Arena uses vaelmora_boss_vael with 0 vaelmora_glass_hydra references", ev)
    return ctx.combine_results(
        [("csharp_boss_unique", cs_res), ("python_arena_species", py_res)],
        "boss_ampulheta_vael Core rank gates & VaelMora Arena vaelmora_boss_vael binding verified",
    )


def _t2_a12_05(ctx: RunContext) -> TestResult:
    err = _ensure_blender_ok(ctx)
    if err:
        return err
    found = _find_vaelmora_new_fbxs(ctx)
    missing = [k for k in VAELMORA_REQUIRED_13_KEYS if k not in found]
    bad_meshes: List[str] = []
    for key, rel in sorted(found.items()):
        e = ctx.get_blender_entry(rel)
        if not e or not e.get("exists") or not e.get("import_ok"):
            bad_meshes.append(f"{key}:import_failed")
            continue
        sz = e.get("bbox_size") or [0.0, 0.0, 0.0]
        horiz = max(float(sz[0]), float(sz[1]))
        if (
            int(e.get("mesh_count", 0)) < 1
            or int(e.get("verts", 0)) < 100
            or not e.get("has_uv", False)
            or int(e.get("raw_fbx_nan_verts", 0)) != 0
            or horiz >= 24.0
        ):
            bad_meshes.append(
                f"{key}(meshes={e.get('mesh_count')},verts={e.get('verts')},uv={e.get('has_uv')},nan={e.get('raw_fbx_nan_verts')},horiz={horiz:.2f}m)"
            )
    ev = {
        "found_count": len(found),
        "has_estatua_sabio_anu": "estatua_sabio_anu" in found,
        "missing": missing,
        "bad_meshes": bad_meshes[:12],
    }
    if len(found) < 10 or "estatua_sabio_anu" not in found or bad_meshes:
        return ctx.progressive_fail(
            "FAIL_UNTIL_M5",
            f"Vael-Mora new drop-in FBXs incomplete/invalid: found={len(found)}/13 (need >=10 incl. estatua_sabio_anu), bad_meshes={len(bad_meshes)}",
            ev,
        )
    return TestResult.passed(f"Vael-Mora drop-in FBXs ({len(found)}/13 incl. estatua_sabio_anu) pass Blender geometry/UV/0-NaN/<24m bounds", ev)


# =============================================================================
# Area A13 — Phases 3-6 Parity, Rigs & Enigmas (6 Tests)
# =============================================================================


def _t2_a13_01(ctx: RunContext) -> TestResult:
    return ctx.get_csharp_result("T2-A13-01")


def _find_target_null_early_returns(body_code: str) -> List[Tuple[int, int]]:
    """Returns (start_idx, end_idx) for `if (target == null [|| !target.Alive])` whose braced/unbraced body contains `return`."""
    null_if_re = re.compile(r"\bif\s*\(\s*target\s*==\s*null\s*(?:\|\|\s*!\s*target\.Alive\s*)?\)")
    hits: List[Tuple[int, int]] = []
    for m in null_if_re.finditer(body_code):
        stmt_body, stmt_end = _extract_statement_from(body_code, m.end())
        if re.search(r"\breturn\b", stmt_body):
            hits.append((m.start(), stmt_end))
    return hits


def _preceding_if_chain_matches(prefix: str, cond_re: re.Pattern) -> bool:
    """Checks if `prefix` ends with `else ` whose preceding `if / else if` chain tests `cond_re`."""
    m_else = re.search(r"\belse\s+$", prefix)
    if not m_else:
        return False
    cur = prefix[: m_else.start()].rstrip()
    while cur:
        if cur.endswith("}"):
            depth = 0
            idx = len(cur) - 1
            while idx >= 0:
                if cur[idx] == "}":
                    depth += 1
                elif cur[idx] == "{":
                    depth -= 1
                    if depth == 0:
                        break
                idx -= 1
            if idx < 0 or depth != 0:
                return False
            before_stmt = cur[:idx].rstrip()
        elif cur.endswith(";"):
            idx = len(cur) - 2
            p_depth = 0
            b_depth = 0
            while idx >= 0:
                ch = cur[idx]
                if ch == ")":
                    p_depth += 1
                elif ch == "(":
                    if p_depth > 0:
                        p_depth -= 1
                elif ch == "}":
                    if p_depth == 0 and b_depth == 0:
                        break
                    b_depth += 1
                elif ch == "{":
                    if b_depth == 0:
                        break
                    b_depth -= 1
                elif ch == ";" and p_depth == 0 and b_depth == 0:
                    break
                idx -= 1
            stmt_chunk = cur[idx + 1 :]
            m_if = re.match(r"\s*(?:else\s+)?if\s*\(", stmt_chunk)
            if not m_if:
                return False
            open_p = idx + 1 + m_if.end() - 1
            cond_blk, _ = _extract_balanced_paren_block(cur, open_p)
            if cond_blk and cond_re.search(cond_blk):
                return True
            if re.match(r"\s*else\s+if\s*\(", stmt_chunk):
                cur = cur[: idx + 1].rstrip()
                continue
            return False
        else:
            return False

        if not before_stmt.endswith(")"):
            return False
        p_depth = 0
        p_idx = len(before_stmt) - 1
        while p_idx >= 0:
            if before_stmt[p_idx] == ")":
                p_depth += 1
            elif before_stmt[p_idx] == "(":
                p_depth -= 1
                if p_depth == 0:
                    break
            p_idx -= 1
        if p_idx < 0 or p_depth != 0:
            return False
        cond_blk = before_stmt[p_idx:]
        kw_before = before_stmt[:p_idx].rstrip()
        if not re.search(r"\bif$", kw_before):
            return False
        if cond_re.search(cond_blk):
            return True
        kw_pre = kw_before[:-2].rstrip()
        if re.search(r"\belse$", kw_pre):
            cur = kw_pre[:-4].rstrip()
            continue
        return False
    return False


def _check_cast_method_allows_zero_enemy_support(method_body: str) -> Tuple[bool, str]:
    """Verifies a skill-cast method supports heal/buff/self skills with 0 enemies and has no unguarded target==null early return."""
    body_code = lex_csharp_strip(method_body, "<cast>")[0]
    support_pat = r"\b(?:SkillDeliveryRules|RequiresHostileTarget|IsHeal|IsBuff|IsSelf|AllowNoTarget)\b"
    support_re = re.compile(support_pat)
    if not support_re.search(body_code):
        return False, "no_support_self_skill_delivery_branch"

    for u_start, _u_end in _find_target_null_early_returns(body_code):
        prefix = body_code[:u_start]

        sup_vars: List[str] = []
        for vm in re.finditer(r"\b(?:bool|var)\s+([A-Za-z_][A-Za-z0-9_]*)\s*=\s*([^;]+);", prefix):
            if support_re.search(vm.group(2)):
                sup_vars.append(vm.group(1))
        if sup_vars:
            cond_re = re.compile(support_pat + "|" + "|".join(rf"\b{re.escape(v)}\b" for v in sup_vars))
        else:
            cond_re = support_re

        # (1) Valid `if (<support>) ...; else if (target == null) return;` (braced or unbraced)
        if _preceding_if_chain_matches(prefix, cond_re):
            continue

        # (2) Require an enclosing support branch OR an early `return` inside a support `if (...)` branch before u_start
        has_early_support_return = False
        nested_in_support_branch = False
        for im in re.finditer(r"\bif\s*\(", prefix):
            cond_blk, cond_end = _extract_balanced_paren_block(body_code, im.end() - 1)
            if not cond_blk or cond_end < 0 or not cond_re.search(cond_blk):
                continue
            branch_body, branch_end = _extract_statement_from(body_code, cond_end)
            if cond_end <= u_start < branch_end:
                nested_in_support_branch = True
                break
            if branch_end <= u_start:
                if re.search(r"\breturn\b", branch_body):
                    has_early_support_return = True
                    break
                m_else_blk = re.match(r"\s*else\b(?!\s+if\b)", body_code[branch_end:])
                if m_else_blk:
                    _else_body, else_end = _extract_statement_from(body_code, branch_end + m_else_blk.end())
                    if branch_end + m_else_blk.end() <= u_start < else_end:
                        nested_in_support_branch = True
                        break

        if not (has_early_support_return or nested_in_support_branch):
            if not support_re.search(prefix):
                return False, "unconditional_target_null_return_before_support_check"
            return False, "unconditional_target_null_return_unguarded_by_support_branch"
    return True, "ok"


def _t2_a13_02(ctx: RunContext) -> TestResult:
    svc_rel = "Game/Assets/Scripts/Presentation/Combat/UnifiedWorldCombatService.cs"
    svc_code = ctx.static.read_code_stripped(svc_rel) or ""
    combat_files = [
        ("FerrumIX", "Game/Assets/Scripts/Presentation/FerrumIX/FerrumIXRuntimeController.Combat.cs"),
        ("NoZero", "Game/Assets/Scripts/Presentation/NoZero/NoZeroRuntimeController.Combat.cs"),
        ("MiragemDeVidro", "Game/Assets/Scripts/Presentation/MiragemDeVidro/MiragemRuntimeController.Combat.cs"),
        ("SelvaVyr", "Game/Assets/Scripts/Presentation/SelvaVyr/SelvaVyrRuntimeController.Combat.cs"),
    ]

    svc_supports_self = False
    svc_reason = "service_missing"
    if svc_code:
        svc_cast_body = ctx.static.extract_method_body(
            svc_rel,
            r"\b(?:void|bool)\s+(?:TryCastHeroSkillSlot|TryCastSkill\w*|CastHeroSkill\w*|ExecuteHeroSkill\w*)\s*\(",
        )
        svc_target_code = svc_cast_body if svc_cast_body else svc_code
        svc_supports_self, svc_reason = _check_cast_method_allows_zero_enemy_support(svc_target_code)

    blocked_chapters: List[str] = []
    for lbl, rel in combat_files:
        code = ctx.static.read_code_stripped(rel) or ""
        cast_body = ctx.static.extract_method_body(rel, r"\b(?:void|bool)\s+TryCastHeroSkillSlot\s*\(") or ""
        if cast_body:
            cast_stripped = lex_csharp_strip(cast_body, f"<{lbl}>")[0]
            delegates_in_body = bool(
                re.search(r"\b(?:_combatService|UnifiedWorldCombatService)\b", cast_stripped)
            )
            if delegates_in_body:
                del_m = re.search(r"\b(?:_combatService|UnifiedWorldCombatService)\b", cast_stripped)
                u_hits = _find_target_null_early_returns(cast_stripped)
                if u_hits and del_m and any(u_start < del_m.start() for u_start, _ in u_hits):
                    ok_pre, _ = _check_cast_method_allows_zero_enemy_support(cast_body)
                    if not ok_pre:
                        blocked_chapters.append(f"{lbl}:unconditional_target_null_return_before_service_delegation")
                        continue
                if not svc_supports_self:
                    blocked_chapters.append(f"{lbl}:service_{svc_reason}")
                continue
            ok_local, reason_local = _check_cast_method_allows_zero_enemy_support(cast_body)
            if not ok_local:
                blocked_chapters.append(f"{lbl}:{reason_local}")
        else:
            if "UnifiedWorldCombatService" in code:
                if not svc_supports_self:
                    blocked_chapters.append(f"{lbl}:service_{svc_reason}")
            else:
                blocked_chapters.append(f"{lbl}:missing_TryCastHeroSkillSlot_and_service")

    ev = {"svc_supports_self": svc_supports_self, "svc_reason": svc_reason, "blocked_chapters": blocked_chapters}
    if blocked_chapters:
        return ctx.progressive_fail(
            "FAIL_UNTIL_M6",
            f"Phases 3-6 support/heal/buff casts still blocked when no hostile target present: {blocked_chapters}",
            ev,
        )
    return TestResult.passed("All 4 Phases 3-6 allow zero-enemy support/heal/buff skill execution via SkillDeliveryRules / UnifiedWorldCombatService", ev)


def _t2_a13_03(ctx: RunContext) -> TestResult:
    p = ctx.static.audit_phase3_to_6_combat_and_world()
    svc_code = ctx.static.read_code_stripped("Game/Assets/Scripts/Presentation/Combat/UnifiedWorldCombatService.cs") or ""
    combat_files = [
        ("FerrumIX", "Game/Assets/Scripts/Presentation/FerrumIX/FerrumIXRuntimeController.Combat.cs"),
        ("NoZero", "Game/Assets/Scripts/Presentation/NoZero/NoZeroRuntimeController.Combat.cs"),
        ("MiragemDeVidro", "Game/Assets/Scripts/Presentation/MiragemDeVidro/MiragemRuntimeController.Combat.cs"),
        ("SelvaVyr", "Game/Assets/Scripts/Presentation/SelvaVyr/SelvaVyrRuntimeController.Combat.cs"),
    ]
    svc_resets_hp_phase = bool(
        svc_code
        and (
            ("MaxHp" in svc_code and "BossPhase" in svc_code)
            or re.search(r"\bResetAliveBoss\w*\b|\bResetBoss\w*\b", svc_code)
        )
    )
    svc_clears_telegraphs = bool(
        svc_code
        and re.search(
            r"Clear\w*Telegraph|Destroy\s*\([^)]*telegraph|_activeTelegraphs\.Clear|TelegraphRingGo",
            svc_code,
            re.IGNORECASE,
        )
    )

    incomplete: List[str] = []
    for lbl, rel in combat_files:
        rewind_body = ctx.static.extract_method_body(rel, r"\bvoid\s+Trigger[A-Za-z0-9_]*DeathRewind\s*\(") or ""
        rewind_code = lex_csharp_strip(rewind_body, f"<{lbl}_rewind>")[0] if rewind_body else ""
        chapter_code = ctx.static.read_code_stripped(rel) or ""

        delegates_to_svc = bool(
            re.search(
                r"\b(?:_combatService|UnifiedWorldCombatService|OnHeroDeathRewind\w*|HandleDeathRewind\w*)\b",
                rewind_code,
            )
        )
        calls_local_reset = bool(re.search(r"\bResetAliveBoss\w*\s*\(", rewind_code))
        local_reset_body = ""
        if calls_local_reset:
            local_reset_body = ctx.static.extract_method_body(rel, r"\bvoid\s+ResetAliveBoss\w*\s*\(") or ""
        local_reset_code = lex_csharp_strip(local_reset_body, f"<{lbl}_local_reset>")[0] if local_reset_body else ""
        local_reset_scope = local_reset_code if local_reset_code else chapter_code
        local_reset_defined = calls_local_reset and ("MaxHp" in local_reset_scope and "BossPhase" in local_reset_scope)

        direct_hp_phase = ("MaxHp" in rewind_code and "BossPhase" in rewind_code) or local_reset_defined
        combined_direct_code = rewind_code + "\n" + local_reset_code
        direct_telegraph = bool(
            re.search(
                r"Clear\w*Telegraph|Destroy\s*\([^)]*telegraph|_activeTelegraphs\.Clear|TelegraphRingGo",
                combined_direct_code,
                re.IGNORECASE,
            )
        )
        has_hp_phase = direct_hp_phase or (delegates_to_svc and svc_resets_hp_phase)
        has_telegraph_clear = direct_telegraph or (delegates_to_svc and svc_clears_telegraphs)
        if not rewind_code or not has_hp_phase or not has_telegraph_clear:
            incomplete.append(f"{lbl}(hp_phase={has_hp_phase},telegraph_clear={has_telegraph_clear})")

    ev = {"missing_death_boss_reset": p["missing_death_boss_reset"], "incomplete_rewind": incomplete}
    if p["missing_death_boss_reset"] or incomplete:
        return ctx.progressive_fail(
            "FAIL_UNTIL_M6",
            f"Death-rewind alive boss/telegraph reset incomplete: {incomplete or p['missing_death_boss_reset']}",
            ev,
        )
    return TestResult.passed("All 4 Phases 3-6 death-rewind handlers reset alive boss HP/phase/anchor and clear active telegraphs", ev)


def _t2_a13_04(ctx: RunContext) -> TestResult:
    return ctx.get_csharp_result("T2-A13-04")


def _t2_a13_05(ctx: RunContext) -> TestResult:
    err = _ensure_blender_ok(ctx)
    if err:
        return err
    bgm_rel = "Game/Assets/Resources/Audio/BGM/bgm_selva_vyr.ogg"
    shield_rel = "Game/Assets/Resources/Models/Weapons/boss_escudo_fornalha_kargos.fbx"

    bgm = ctx.media.validate_ogg_vorbis(bgm_rel, min_duration=15.0, min_sample_rate=44100)
    ok_bgm_meta, bgm_meta_detail = _is_valid_unique_meta_bom_safe(ctx, bgm_rel)
    ok_sh_meta, sh_meta_detail = _is_valid_unique_meta_bom_safe(ctx, shield_rel)
    e = ctx.get_blender_entry(shield_rel)

    issues: List[str] = []
    if not bgm.get("ok") or not ok_bgm_meta:
        issues.append(f"bgm_selva_vyr.ogg invalid (vorbis={bgm.get('ok')}, meta={ok_bgm_meta}: {bgm_meta_detail})")
    if not ok_sh_meta:
        issues.append(f"boss_escudo_fornalha_kargos.fbx meta invalid ({sh_meta_detail})")
    if not e or not e.get("exists") or not e.get("import_ok"):
        issues.append("boss_escudo_fornalha_kargos.fbx missing or failed Blender import")
    else:
        sz = e.get("bbox_size") or [0.0, 0.0, 0.0]
        max_dim = max(float(x) for x in sz)
        if (
            int(e.get("verts", 0)) < 300
            or not e.get("has_uv", False)
            or int(e.get("raw_fbx_nan_verts", 0)) != 0
            or not (0.8 <= max_dim <= 2.0)
        ):
            issues.append(
                f"kargos_shield geometry out of bounds (verts={e.get('verts')}, uv={e.get('has_uv')}, nan={e.get('raw_fbx_nan_verts')}, maxDim={max_dim:.2f}m)"
            )

    ev = {"bgm": bgm, "bgm_meta_ok": ok_bgm_meta, "shield_meta_ok": ok_sh_meta, "shield_blender": e, "issues": issues}
    if issues:
        return ctx.progressive_fail("FAIL_UNTIL_M6", "; ".join(issues), ev)
    return TestResult.passed("bgm_selva_vyr.ogg (Vorbis >=44.1kHz >=15s) and boss_escudo_fornalha_kargos.fbx (>=300v, UV, 0.8..2.0m) verified", ev)


def _t2_a13_06(ctx: RunContext) -> TestResult:
    p = ctx.static.audit_phase3_to_6_combat_and_world()
    cyl_bad = {k: v for k, v in p["cylinder_telegraphs"].items() if v > 0}
    loaders = [
        ("FerrumIX", "Game/Assets/Scripts/Presentation/FerrumIX/FerrumIXAssetSlotLoader.cs"),
        ("NoZero", "Game/Assets/Scripts/Presentation/NoZero/NoZeroAssetSlotLoader.cs"),
        ("MiragemDeVidro", "Game/Assets/Scripts/Presentation/MiragemDeVidro/MiragemAssetSlotLoader.cs"),
        ("SelvaVyr", "Game/Assets/Scripts/Presentation/SelvaVyr/SelvaVyrAssetSlotLoader.cs"),
    ]
    missing_ext_tex: List[str] = []
    for lbl, rel in loaders:
        raw = ctx.static.read_text(rel) or ""
        if "Textures/" not in raw and "TryApplyExternalPbr" not in raw:
            missing_ext_tex.append(lbl)
    ev = {
        "cylinder_telegraphs": p["cylinder_telegraphs"],
        "missing_pbr_loaders": p["missing_pbr_loaders"],
        "missing_external_textures": missing_ext_tex,
    }
    if cyl_bad or p["missing_pbr_loaders"] or missing_ext_tex:
        return ctx.progressive_fail(
            "FAIL_UNTIL_M6",
            f"Phases 3-6 telegraphs/PBR loaders incomplete: cyl={cyl_bad}, missing_pbr={p['missing_pbr_loaders']}, missing_tex={missing_ext_tex}",
            ev,
        )
    return TestResult.passed("0 PrimitiveType.Cylinder telegraphs & all 4 Phase 3-6 AssetSlotLoaders bind AAAVisualMaterialUpgrader + external Textures/", ev)


# =============================================================================
# Area A14 — Build Compilation, Pure-Core EditMode, Server & GUIA (5 Tests)
# =============================================================================


def _t2_a14_01(ctx: RunContext) -> TestResult:
    scan = ctx.static.scan_core_unity_leaks()
    ev = {"files_scanned": scan["files_scanned"], "leak_count": len(scan["leaks"]), "sample": scan["leaks"][:12]}
    if scan["files_scanned"] < 260 or scan["leaks"]:
        return TestResult.failed(f"Core Unity engine leak check failed: files={scan['files_scanned']}, leaks={len(scan['leaks'])}", ev)
    return TestResult.passed(f"0 UnityEngine/UnityEditor/MonoBehaviour/ScriptableObject tokens across {scan['files_scanned']} Core .cs files", ev)


def _t2_a14_02(ctx: RunContext) -> TestResult:
    safety = ctx.static.scan_blender_scripts_safety()
    # Also ensure every BlenderSource/Scripts/*_aaa.py configuring CYCLES sets use_denoising = False
    aaa_scripts = ctx.static.glob_rel("BlenderSource/Scripts/*_aaa.py")
    aaa_cycles_unsafe: List[str] = []
    for rel in aaa_scripts:
        txt = ctx.static.read_text(rel) or ""
        code_only = "\n".join(ln.split("#", 1)[0] for ln in txt.splitlines())
        if "CYCLES" in code_only and not re.search(r"\buse_denoising\s*=\s*False\b", code_only):
            aaa_cycles_unsafe.append(rel)

    ev = {
        "files_scanned": safety["files_scanned"],
        "denoise_true": safety["denoise_true"],
        "e2e_cycles_missing_false": safety["e2e_cycles_missing_false"],
        "aaa_scripts_checked": len(aaa_scripts),
        "aaa_cycles_unsafe": aaa_cycles_unsafe,
    }
    if safety["denoise_true"] or safety["e2e_cycles_missing_false"] or aaa_cycles_unsafe:
        return TestResult.failed(
            f"Blender Cycles CPU denoising safety violated: denoise_true={len(safety['denoise_true'])}, e2e_missing={safety['e2e_cycles_missing_false']}, aaa_unsafe={aaa_cycles_unsafe}",
            ev,
        )
    return TestResult.passed(
        f"0 unsafe Cycles denoising settings across {safety['files_scanned']} Blender/E2E scripts and {len(aaa_scripts)} *_aaa.py scripts",
        ev,
    )


def _t2_a14_03(ctx: RunContext) -> TestResult:
    asm = ctx.static.validate_asmdefs()
    core = asm.get("core_asmdef") or {}
    issues: List[str] = []
    if asm["count"] < 10:
        issues.append(f"asmdef_count={asm['count']}(<10)")
    if asm["invalid_json"]:
        issues.append(f"invalid_json={len(asm['invalid_json'])}")
    if asm["duplicate_names"]:
        issues.append(f"duplicate_names={list(asm['duplicate_names'].keys())}")
    if asm["cycles"]:
        issues.append(f"cycles={asm['cycles']}")
    if not core or core.get("references") or not core.get("noEngineReferences"):
        issues.append(f"core_asmdef_invalid={core}")
    if issues:
        return TestResult.failed("Assembly definition (.asmdef) DAG/isolation check failed: " + "; ".join(issues), asm)
    return TestResult.passed(f"All {asm['count']} .asmdef files are valid acyclic JSON & PlanetDiscover.Core enforces noEngineReferences=true", asm)


def _t2_a14_04(ctx: RunContext) -> TestResult:
    target_files = [
        "Server/tests/database_and_security.test.mjs",
        "Server/tests/account_store.test.mjs",
        "Server/tests/world_ground_drops.test.mjs",
        "Server/tests/destiny_crystals.test.mjs",
    ]
    res = ctx.node.run_node_tests(test_files=target_files)
    if res["exit_code"] == -1:
        return TestResult.errored(f"Targeted Node.js server security suite error: {res['stderr']}", res)
    if not res["ok"] or res["files_count"] != 4 or res["passed"] < 20 or res["failed"] > 0 or res["cancelled"] > 0:
        return TestResult.failed(
            f"Targeted server security/persistence tests failed: files={res['files_count']}, passed={res['passed']}, failed={res['failed']}",
            res,
        )
    return TestResult.passed(
        f"Server security, account, ground-drop & crystal persistence suites passed 100%: {res['passed']}/{res['tests']} across 4 files",
        res,
    )


def _t2_a14_05(ctx: RunContext) -> TestResult:
    guia = ctx.static.load_guia_biblioteca()
    required_paths: List[Tuple[str, str]] = [
        ("party_formation_bg.mp4", "Game/Assets/StreamingAssets/Videos/party_formation_bg.mp4"),
        ("SkillCastRules.cs", "Game/Assets/Scripts/Core/Combat/SkillCastRules.cs"),
        ("PlayerCastBarHud.cs", "Game/Assets/Scripts/Presentation/UI/PlayerCastBarHud.cs"),
        ("IWorldCombatHost.cs", "Game/Assets/Scripts/Presentation/Combat/IWorldCombatHost.cs"),
        ("UnifiedWorldCombatService.cs", "Game/Assets/Scripts/Presentation/Combat/UnifiedWorldCombatService.cs"),
        ("CosmicMapPathMinigameSystem.cs", "Game/Assets/Scripts/Core/Cosmos/CosmicMapPathMinigameSystem.cs"),
        ("bgm_selva_vyr.ogg", "Game/Assets/Resources/Audio/BGM/bgm_selva_vyr.ogg"),
        ("boss_escudo_fornalha_kargos.fbx", "Game/Assets/Resources/Models/Weapons/boss_escudo_fornalha_kargos.fbx"),
        ("tools/e2e_suite/run_e2e.py", "tools/e2e_suite/run_e2e.py"),
    ]
    not_in_guia: List[str] = []
    missing_on_disk: List[str] = []
    for token, rel_path in required_paths:
        if not guia.contains_any((token, rel_path)):
            not_in_guia.append(token)
        if not ctx.abs_path(rel_path).exists():
            missing_on_disk.append(rel_path)

    broken_e2e_refs: List[str] = []
    for bp in guia.extract_backtick_paths():
        if bp.startswith("tools/e2e_suite/") and not ctx.abs_path(bp).exists():
            broken_e2e_refs.append(bp)

    ev = {
        "guia_exists": guia.exists,
        "not_in_guia": not_in_guia,
        "missing_on_disk": missing_on_disk,
        "broken_e2e_refs": broken_e2e_refs,
    }
    if not guia.exists or not_in_guia or missing_on_disk or broken_e2e_refs:
        return ctx.progressive_fail(
            "FAIL_UNTIL_M6",
            f"GUIA_DA_BIBLIOTECA.md deliverable sync failed: not_in_guia={not_in_guia}, missing_on_disk={len(missing_on_disk)}, broken_e2e_refs={broken_e2e_refs}",
            ev,
        )
    return TestResult.passed("All 9 deliverable paths exist on disk and are indexed in GUIA_DA_BIBLIOTECA.md with 0 broken E2E refs", ev)


# =============================================================================
# Registration Entry Point (73 Tier 2 Tests: 5,5,5,5,5,5,5,5,6,6,5,5,6,5)
# =============================================================================


def register(registry: SuiteRegistry) -> None:
    specs: List[TestSpec] = [
        # A01 (5)
        TestSpec("T2-A01-01", 2, "A01", ["F02"], "python_meta", "Zero Malformed .meta Files (Valid fileFormatVersion: 2 & 32-Hex Non-Zero GUIDs, BOM-Safe)", "PASS_BASELINE", _t2_a01_01),
        TestSpec("T2-A01-02", 2, "A01", ["F02"], "python_meta", "EditorBuildSettings 13 Enabled Scenes Exist (>4 KB) With Exact .unity.meta GUID Match", "PASS_BASELINE", _t2_a01_02),
        TestSpec("T2-A01-03", 2, "A01", ["F02"], "python_meta", "Zero Scratch/QA/Temp File Leaks Inside Game/Assets/", "PASS_BASELINE", _t2_a01_03),
        TestSpec("T2-A01-04", 2, "A01", ["F02"], "python_meta", "Strict Directory vs File folderAsset: yes Segregation Across All .meta Files", "FAIL_UNTIL_M1", _t2_a01_04),
        TestSpec("T2-A01-05", 2, "A01", ["F02"], "python_meta", "Zero Missing or Dangling Local Script GUIDs Across All >=13 Unity Scenes", "PASS_BASELINE", _t2_a01_05),
        # A02 (5 — ALL Blender)
        TestSpec("T2-A02-01", 2, "A02", ["F01"], "blender_batch", "All 55 Base Equipment FBXs Horizontally Centered (Blender X,Y <= 0.15m) & Grounded", "FAIL_UNTIL_M1", _t2_a02_01, blender_requests_fn=_blender_req_55_base, requires_blender=True),
        TestSpec("T2-A02-02", 2, "A02", ["F01"], "blender_batch", "All 18 Base Glove/Boot FBXs Pass Paired L/R Geometry Contract (spanX, Symmetry, Gap, Islands)", "FAIL_UNTIL_M1", _t2_a02_02, blender_requests_fn=_blender_req_luv_bot_base, requires_blender=True),
        TestSpec("T2-A02-03", 2, "A02", ["F01"], "blender_batch", "All 55 Base Equipment FBXs Have 0 Raw/Post NaN Verts, <1% Zero-Area Faces & <25 Shards", "FAIL_UNTIL_M1", _t2_a02_03, blender_requests_fn=_blender_req_55_base, requires_blender=True),
        TestSpec("T2-A02-04", 2, "A02", ["F01"], "blender_batch", "All 55 Base Equipment FBXs Within [200, 40,000] Triangle Budget", "PASS_BASELINE", _t2_a02_04, blender_requests_fn=_blender_req_55_base, requires_blender=True),
        TestSpec("T2-A02-05", 2, "A02", ["F01"], "blender_batch", "All 55 Base Equipment FBXs Contain 0 Embedded Cameras & 0 Embedded Lights", "PASS_BASELINE", _t2_a02_05, blender_requests_fn=_blender_req_55_base, requires_blender=True),
        # A03 (5)
        TestSpec("T2-A03-01", 2, "A03", ["F03"], "ffprobe", "GRUPO Video party_formation_bg.mp4 Within FPS [15..60], Size (100 KB..50 MB) & Positive Bitrate", "FAIL_UNTIL_M1", _t2_a03_01),
        TestSpec("T2-A03-02", 2, "A03", ["F03"], "ffprobe", "All >=20 StreamingAssets MP4 Videos Strictly Use H.264 + yuv420p", "FAIL_UNTIL_M1", _t2_a03_02),
        TestSpec("T2-A03-03", 2, "A03", ["F03"], "python_static", "PartyFormation3DStage Ordered Video Fallback Chain & >100 KB Terminal MP4s", "PASS_BASELINE", _t2_a03_03),
        TestSpec("T2-A03-04", 2, "A03", ["F03"], "ffprobe", "Both GRUPO & MotherShip Bridge Videos Decode Cleanly With 0 ffmpeg Bitstream Errors", "FAIL_UNTIL_M1", _t2_a03_04),
        TestSpec("T2-A03-05", 2, "A03", ["F03"], "python_meta", "GRUPO & MotherShip Bridge Videos Have Distinct MD5s and Distinct Valid Unique GUIDs", "FAIL_UNTIL_M1", _t2_a03_05),
        # A04 (5)
        TestSpec("T2-A04-01", 2, "A04", ["F04"], "python_static", "TutorialSpotlightCoach Dynamic Aspect RT Sizing & <=0/Non-Finite Viewport Guards", "FAIL_UNTIL_M1", _t2_a04_01),
        TestSpec("T2-A04-02", 2, "A04", ["F04"], "python_static", "UI_TutorialSpotlightBlur.shader Alpha Blend, ZWrite Off & Zero-Radius/Feather NaN Guards", "FAIL_UNTIL_M1", _t2_a04_02),
        TestSpec("T2-A04-03", 2, "A04", ["F04"], "python_static", "InteractableVisualGuard Zero-Scale/Null-Mat/Error-Shader & Phase 3-6 <=23.5f Clamps", "FAIL_UNTIL_M6", _t2_a04_03),
        TestSpec("T2-A04-04", 2, "A04", ["F04"], "python_static", "Zero Legacy uGUI Canvas/RawImage/HorizontalLayoutGroup Pollution Across Presentation Tutorials", "FAIL_UNTIL_M1", _t2_a04_04),
        TestSpec("T2-A04-05", 2, "A04", ["F04"], "python_static", "ResolveTargetSceneForSession Null/Whitespace Guards & All 11 Canonical Scene Routes", "FAIL_UNTIL_M1", _t2_a04_05),
        # A05 (5)
        TestSpec("T2-A05-01", 2, "A05", ["F05"], "csharp_core_e2e", "AttackTimingRules Speed Boundaries (-1..5.0x), Breakpoints & Visual 3-Step Cycling", "FAIL_UNTIL_M2", _t2_a05_01, csharp_id="T2-A05-01"),
        TestSpec("T2-A05-02", 2, "A05", ["F05"], "csharp_core_e2e", "AttackTimingRules Pause Reset (>cycle+0.60s) & Out-of-Range (-1, 99) Combo Reset", "FAIL_UNTIL_M2", _t2_a05_02, csharp_id="T2-A05-02"),
        TestSpec("T2-A05-03", 2, "A05", ["F05"], "csharp_core_e2e", "WeaponKind.None, Invalid Enum (999) & FitClip(0) Safe Fallbacks With 0 Exceptions", "PASS_BASELINE", _t2_a05_03, csharp_id="T2-A05-03"),
        TestSpec("T2-A05-04", 2, "A05", ["F05"], "python_static", "Distinct >=3-Clip Combos for Disambiguated Pistol 1H vs DualPistols & Shield 1H vs 2H Shield", "FAIL_UNTIL_M2", _t2_a05_04),
        TestSpec("T2-A05-05", 2, "A05", ["F05"], "python_static", "Zero 'ataquecriticalandaumacasapratras' References in Primary Weapon/Hero Combos", "FAIL_UNTIL_M2", _t2_a05_05),
        # A06 (5)
        TestSpec("T2-A06-01", 2, "A06", ["F06"], "csharp_core_e2e", "Null/Unknown Arcana Profile/Spell Fallbacks & Extreme CervicalClampMath Bounds", "PASS_BASELINE", _t2_a06_01, csharp_id="T2-A06-01"),
        TestSpec("T2-A06-02", 2, "A06", ["F06"], "csharp_core_e2e", "Exact Biomechanical Three-Phase Timing Bounds Across All 22 Classes Combos & Skills", "PASS_BASELINE", _t2_a06_02, csharp_id="T2-A06-02"),
        TestSpec("T2-A06-03", 2, "A06", ["F06"], "python_meta", "100% Hero Anims Humanoid (Type 3) & ClassAnim/M2 Clips Copy Mixamo_TPose_Avatar (Unity 6)", "PASS_BASELINE", _t2_a06_03),
        TestSpec("T2-A06-04", 2, "A06", ["F07"], "python_meta", "Non-Vacuous M2 Hero Clip Role Populations & Strict loopTime (1 Stance/Channel, 0 Combo/Spell/Release)", "FAIL_UNTIL_M2", _t2_a06_04),
        TestSpec("T2-A06-05", 2, "A06", ["F06"], "csharp_core_e2e", "Zero Forbidden Clips (blessing/kneel/pray/sitting/dying/death) Across All 22 Classes M/F", "PASS_BASELINE", _t2_a06_05, csharp_id="T2-A06-05"),
        # A07 (5)
        TestSpec("T2-A07-01", 2, "A07", ["F10"], "csharp_core_e2e", "ComputeEffectiveCastSeconds Extreme Boundaries (DEX/Speed 0..999, Haste, Slow, Haste+Slow)", "FAIL_UNTIL_M3", _t2_a07_01, csharp_id="T2-A07-01"),
        TestSpec("T2-A07-02", 2, "A07", ["F10"], "csharp_core_e2e", "Cast Pushback Strictly Caps at 2x0.15s Across 5 Consecutive Hits During Channeling", "FAIL_UNTIL_M3", _t2_a07_02, csharp_id="T2-A07-02"),
        TestSpec("T2-A07-03", 2, "A07", ["F10"], "csharp_core_e2e", "All 4 CastMovementModes (Full, SlowWalk35, Rooted, SuperArmorRooted) & Hard-CC Matrix", "FAIL_UNTIL_M3", _t2_a07_03, csharp_id="T2-A07-03"),
        TestSpec("T2-A07-04", 2, "A07", ["F10"], "csharp_core_e2e", "SkillCastRules Negative/Zero/Null Parameter Robustness With 0 Exceptions", "FAIL_UNTIL_M3", _t2_a07_04, csharp_id="T2-A07-04"),
        TestSpec("T2-A07-05", 2, "A07", ["F11"], "csharp_core_e2e", "All 8 Physics-Defying Cast Spells MP/CD/Cast/Level/PT+EN Metadata Bounds", "FAIL_UNTIL_M3", _t2_a07_05, csharp_id="T2-A07-05"),
        # A08 (5)
        TestSpec("T2-A08-01", 2, "A08", ["F12"], "csharp_core_e2e", "SkillVfxArchetypeCatalog Null/Empty/Unknown & Invalid Enum (-1, 999) Safe Fallbacks", "PASS_BASELINE", _t2_a08_01, csharp_id="T2-A08-01"),
        TestSpec("T2-A08-02", 2, "A08", ["F12"], "csharp_core_e2e", "Every SkillVfxArchetype Spec Enforces Height/Radius/Alpha/Emission/Particle & #RRGGBB Bounds", "PASS_BASELINE", _t2_a08_02, csharp_id="T2-A08-02"),
        TestSpec("T2-A08-03", 2, "A08", ["F12"], "blender_batch+python_static", "VFX 3D Meshes Within [12..4000] Tris/<=4.0m/UV/0-NaN & 0 Active VortexFunnel Spawns", "FAIL_UNTIL_M3", _t2_a08_03, blender_requests_fn=_blender_req_vfx_meshes, requires_blender=True),
        TestSpec("T2-A08-04", 2, "A08", ["F11"], "python_static", "All >=250 UI Skill Icon PNGs Valid Non-Zero & >=128x128 Resolution", "PASS_BASELINE", _t2_a08_04),
        TestSpec("T2-A08-05", 2, "A08", ["F12"], "python_static", "Zero Hardcoded Windows Drive Paths in build_aaa_vfx_meshes.py & *_aaa.py Blender Scripts", "FAIL_UNTIL_M3", _t2_a08_05),
        # A09 (6)
        TestSpec("T2-A09-01", 2, "A09", ["F08"], "csharp_core_e2e", "ProgressionBalanceCurve 4 Band Transitions, <=46 Endgame Cap & Extreme Level Clamps (-5..999)", "PASS_BASELINE", _t2_a09_01, csharp_id="T2-A09-01"),
        TestSpec("T2-A09-02", 2, "A09", ["F08"], "csharp_core_e2e", "LevelGapRewardPolicy Exact +1 Grant / >=+2 Deny Edges & Permanent UniqueBoss Exemption", "PASS_BASELINE", _t2_a09_02, csharp_id="T2-A09-02"),
        TestSpec("T2-A09-03", 2, "A09", ["F09"], "csharp_core_e2e", "MonsterEquipmentDropRules Rank Boundaries (Lv1=0%, Lv2 Soldier, General 100%, Boss >=2 Distinct)", "PASS_BASELINE", _t2_a09_03, csharp_id="T2-A09-03"),
        TestSpec("T2-A09-04", 2, "A09", ["F09"], "csharp_core_e2e", "MonsterEquipmentDropRules.ResolveTierForLevel Exact 14-Point Breakpoint Flip Verification", "FAIL_UNTIL_M3", _t2_a09_04, csharp_id="T2-A09-04"),
        TestSpec("T2-A09-05", 2, "A09", ["F09"], "csharp_core_e2e+python_static", "Blacksmith Rejects 0 SOB/0 Dust/+17/Null (T6 Weapon) & WorldLootDropManager >=3.0m [F] Vacuum", "FAIL_UNTIL_M3", _t2_a09_05, csharp_id="T2-A09-05"),
        TestSpec("T2-A09-06", 2, "A09", ["F08"], "csharp_core_e2e", "Unified JP Scaling Monotonicity (Lv1..100) & Rank Ordering (UniqueBoss > General > Soldier)", "FAIL_UNTIL_M3", _t2_a09_06, csharp_id="T2-A09-06"),
        # A10 (6)
        TestSpec("T2-A10-01", 2, "A10", ["F14"], "csharp_core_e2e", "CosmicMapPathMinigameSystem Trap Depletion -> Defeat, 0 Pieces & Post-End Click Lock", "FAIL_UNTIL_M4", _t2_a10_01, csharp_id="T2-A10-01"),
        TestSpec("T2-A10-02", 2, "A10", ["F14"], "csharp_core_e2e", "CosmicMapPathMinigameSystem Rejects Out-of-Order/OOB Clicks & Stops Chest Trigger at 5/5", "FAIL_UNTIL_M4", _t2_a10_02, csharp_id="T2-A10-02"),
        TestSpec("T2-A10-03", 2, "A10", ["F14"], "csharp_core_e2e", "CosmicMapPathMinigameSystem 2,000-Trial Binomial Trigger Rate Within [3.2%, 6.8%] (5% Target)", "FAIL_UNTIL_M4", _t2_a10_03, csharp_id="T2-A10-03"),
        TestSpec("T2-A10-04", 2, "A10", ["F14"], "csharp_core_e2e", "Arconte do Eter 300s Meteor Cooldown Class-Switch Lock & Pressagio -25% Mob / -15% Boss Caps", "PASS_BASELINE", _t2_a10_04, csharp_id="T2-A10-04"),
        TestSpec("T2-A10-05", 2, "A10", ["F13"], "python_static", "SpaceFlight IsMappedPlanetOpenNow Explicitly Blocks Unmet Phase 3-6 Planet Landing Gates", "FAIL_UNTIL_M4", _t2_a10_05),
        TestSpec("T2-A10-06", 2, "A10", ["F13", "F14", "F16", "F23"], "python_static", "SaveRepository & GameSession Persist All 5 Contract #6 Fields With Null-Safe Legacy v6 Defaults", "FAIL_UNTIL_M4", _t2_a10_06),
        # A11 (5)
        TestSpec("T2-A11-01", 2, "A11", ["F17"], "csharp_core_e2e", "DreamWorldRules Crystal Tiers (-1..99), [10..60s] Sleep & Lucid Extension Clamps, Recursion Guard", "PASS_BASELINE", _t2_a11_01, csharp_id="T2-A11-01"),
        TestSpec("T2-A11-02", 2, "A11", ["F16"], "python_static", "Aurea Nexo Zero Static Mutable Contract Collections & Session/SaveRepository Persistence", "FAIL_UNTIL_M4", _t2_a11_02),
        TestSpec("T2-A11-03", 2, "A11", ["F15"], "csharp_core_e2e", "SquadBattle 96x96 Grid OOB Rejection & Citadel Upgrade Lv.1->5 OK / Lv.6 Invalid (0 Deduction)", "PASS_BASELINE", _t2_a11_03, csharp_id="T2-A11-03"),
        TestSpec("T2-A11-04", 2, "A11", ["F17"], "python_static", "Dream World Dynamic Attack Combos & DreamNightmare Sculpted 3D Mesh (0 Sphere Primitives)", "FAIL_UNTIL_M4", _t2_a11_04),
        TestSpec("T2-A11-05", 2, "A11", ["F16", "F17"], "ffprobe+python_meta", "bgm_aurea_nexo.ogg & bgm_dream_world.ogg Valid Vorbis (>=44.1kHz, >=15s) + Unique .meta", "FAIL_UNTIL_M4", _t2_a11_05),
        # A12 (5)
        TestSpec("T2-A12-01", 2, "A12", ["F18"], "csharp_core_e2e", "KharDunPillarPuzzle Invalid Index, 1st-Fail War Lock, OnWarCleared & 2nd-Fail PartnerTakeover", "PASS_BASELINE", _t2_a12_01, csharp_id="T2-A12-01"),
        TestSpec("T2-A12-02", 2, "A12", ["F20"], "csharp_core_e2e", "SerpentTribunal Missing Hidden Prereqs (Q4/Q5), FalsoBote Hostility, Timeout & Coherent Pass", "PASS_BASELINE", _t2_a12_02, csharp_id="T2-A12-02"),
        TestSpec("T2-A12-03", 2, "A12", ["F20"], "csharp_core_e2e", "Vael-Mora Acid Contact/Cloud Immunity, Abyss Reachability, Secret-Wall Gate & 4-Chest Save", "PASS_BASELINE", _t2_a12_03, csharp_id="T2-A12-03"),
        TestSpec("T2-A12-04", 2, "A12", ["F20"], "csharp_core_e2e+python_static", "BossUnique boss_ampulheta_vael Strict UniqueBoss Gate & VaelMora Arena Species Fix", "FAIL_UNTIL_M5", _t2_a12_04, csharp_id="T2-A12-04"),
        TestSpec("T2-A12-05", 2, "A12", ["F19"], "blender_batch+python_static", "Vael-Mora >=10/13 New Drop-In FBXs (incl. estatua_sabio_anu) Clean Geometry, UV, 0-NaN & <24m", "FAIL_UNTIL_M5", _t2_a12_05, blender_requests_fn=_blender_req_vaelmora_new_assets, requires_blender=True),
        # A13 (6)
        TestSpec("T2-A13-01", 2, "A13", ["F23"], "csharp_core_e2e", "Phase 3-6 Multi-Step Enigmas Reject Invalid/Negative/Repeated Moves, Show Hints & Reset Cleanly", "FAIL_UNTIL_M6", _t2_a13_01, csharp_id="T2-A13-01"),
        TestSpec("T2-A13-02", 2, "A13", ["F21"], "python_static", "Phases 3-6 Allow Zero-Enemy Support/Heal/Buff Casts Without Hostile Target Early-Return", "FAIL_UNTIL_M6", _t2_a13_02),
        TestSpec("T2-A13-03", 2, "A13", ["F21"], "python_static", "Phases 3-6 Death-Rewind Resets Alive Boss HP, Phase, Shield/Anchor & Clears Active Telegraphs", "FAIL_UNTIL_M6", _t2_a13_03),
        TestSpec("T2-A13-04", 2, "A13", ["F21"], "csharp_core_e2e", "Miragem Zone05a Entry Level Bridged (<=48), MiniBoss/FinalBoss Bounds & Lv.44 Gap Damage >=0.20", "FAIL_UNTIL_M6", _t2_a13_04, csharp_id="T2-A13-04"),
        TestSpec(
            "T2-A13-05",
            2,
            "A13",
            ["F22"],
            "ffprobe+blender_batch",
            "bgm_selva_vyr.ogg Vorbis Audio & boss_escudo_fornalha_kargos.fbx Geometry/UV/Scale (0.8..2.0m)",
            "FAIL_UNTIL_M6",
            _t2_a13_05,
            blender_requests=[{"path": "Game/Assets/Resources/Models/Weapons/boss_escudo_fornalha_kargos.fbx", "mode": "light"}],
            requires_blender=True,
        ),
        TestSpec("T2-A13-06", 2, "A13", ["F22"], "python_static", "Zero PrimitiveType.Cylinder Telegraphs & External PBR Material Upgrading Across Phases 3-6", "FAIL_UNTIL_M6", _t2_a13_06),
        # A14 (5)
        TestSpec("T2-A14-01", 2, "A14", ["F24"], "python_static", "Zero UnityEngine/UnityEditor/MonoBehaviour/ScriptableObject Leaks in Core/**/*.cs", "PASS_BASELINE", _t2_a14_01),
        TestSpec("T2-A14-02", 2, "A14", ["F24"], "python_static", "Zero Unsafe Cycles CPU Denoising Across BlenderSource/Scripts/*.py & tools/e2e_suite/**/*.py", "PASS_BASELINE", _t2_a14_02),
        TestSpec("T2-A14-03", 2, "A14", ["F24"], "python_static", "All >=10 .asmdef Files Valid Acyclic JSON & PlanetDiscover.Core noEngineReferences=true", "PASS_BASELINE", _t2_a14_03),
        TestSpec("T2-A14-04", 2, "A14", ["F24"], "node_server", "Targeted Server Security, Account, Ground-Drop & Destiny Crystal Suites Pass 100% (>=20 Tests)", "PASS_BASELINE", _t2_a14_04),
        TestSpec("T2-A14-05", 2, "A14", ["F24"], "python_static", "All 9 New Deliverable Paths Exist on Disk & Indexed in GUIA_DA_BIBLIOTECA.md (0 Broken E2E Refs)", "FAIL_UNTIL_M6", _t2_a14_05),
    ]
    for spec in specs:
        registry.add(spec)
