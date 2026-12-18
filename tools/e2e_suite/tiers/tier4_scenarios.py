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
ENEMY_SHIPS_DIR_REL = "Game/Assets/Resources/Models/Ships/Enemies"

CANONICAL_MULTI_SLOT_SUFFIXES = ("_ArmorPlate", "_UnderSuit", "_ArmorTrim")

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

GUIA_14_GROUPS: List[Tuple[str, Tuple[str, ...]]] = [
    ("party_formation_bg.mp4", ("party_formation_bg.mp4",)),
    ("aligned_55_base_equipment", ("align_base_equipment_fbxs_aaa", "55 FBXs base", "55 base")),
    ("SkillCastRules", ("SkillCastRules",)),
    ("PlayerCastBarHud", ("PlayerCastBarHud",)),
    ("vfx_24_archetypes_meshes", ("build_aaa_vfx_meshes.py", "24 arquétipos", "24+ arquétipos", "24 archetypes", "GravityInversionDome")),
    ("CosmicMapPathMinigameSystem", ("CosmicMapPathMinigameSystem",)),
    ("IWorldCombatHost", ("IWorldCombatHost",)),
    ("UnifiedWorldCombatService", ("UnifiedWorldCombatService",)),
    ("bgm_aurea_nexo.ogg", ("bgm_aurea_nexo.ogg",)),
    ("bgm_dream_world.ogg", ("bgm_dream_world.ogg",)),
    ("bgm_selva_vyr.ogg", ("bgm_selva_vyr.ogg",)),
    ("boss_escudo_fornalha_kargos.fbx", ("boss_escudo_fornalha_kargos.fbx",)),
    ("DreamAssets", ("DreamAssets",)),
    ("tools/e2e_suite", ("tools/e2e_suite",)),
]

GUID_HEX_RE = re.compile(r"^[0-9a-f]{32}$")
FORMAT_V2_RE = re.compile(r"(?m)^fileFormatVersion:\s*2\s*$")


def _strip_blender_num_suffix(name: str) -> str:
    return re.sub(r"\.\d{3}$", "", name or "")


def _strip_comments_keep_strings(source: str) -> str:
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
    if info is None or info.get("has_duplicate_guid") or bool(info.get("has_folder_asset")) != target.is_dir():
        return False, f"meta metadata invalid: {meta_rel}"
    guid = info.get("guid") or ""
    if not GUID_HEX_RE.match(guid) or guid == "0" * 32:
        return False, f"invalid guid: {meta_rel}"
    if len(scan["guid_to_metas"].get(guid, [])) != 1:
        return False, f"GUID collision: {guid}"
    return True, guid


def _ensure_blender_ok(ctx: RunContext) -> Optional[TestResult]:
    if ctx.blender_batch_error:
        return TestResult.errored(f"Blender batch error: {ctx.blender_batch_error}")
    return None


def _list_base_equipment_ids(ctx: RunContext) -> List[str]:
    out: List[str] = []
    for rel in ctx.static.glob_rel(f"{EQUIPMENT_DIR_REL}/*.fbx"):
        stem = Path(rel).stem
        if not stem.endswith("_M") and not stem.endswith("_F"):
            out.append(stem)
    return sorted(out)


def _list_authored_weapon_combo_fbxs(ctx: RunContext) -> List[str]:
    matched: List[str] = []
    for rel in ctx.static.glob_rel(f"{HERO_ANIMS_DIR_REL}/*.fbx"):
        stem = Path(rel).stem
        low = stem.lower()
        if (
            stem.startswith(("ClassAnim_Combo_", "WeaponAnim_", "WepAnim_", "ClassAnim_Weapon_"))
            or "weaponcombo" in low
            or re.match(r"^(?:DualPistol|Pistol|Rifle)_Fire", stem, re.IGNORECASE)
            or re.match(r"^Bow_Shoot", stem, re.IGNORECASE)
        ):
            matched.append(rel)
    return sorted(set(matched))


def _list_non_banned_vfx_fbxs(ctx: RunContext) -> List[str]:
    return [
        rel
        for rel in ctx.static.glob_rel(f"{VFX_MODELS_DIR_REL}/*.fbx")
        if Path(rel).stem.lower() != "vfx_vortex_funnel"
    ]


def _list_phase3_to_6_actor_fbxs(ctx: RunContext) -> List[str]:
    out: List[str] = []
    for ch in ("FerrumIX", "NoZero", "MiragemDeVidro", "SelvaVyr"):
        for sub in ("Bosses", "Monsters", "NPCs"):
            out.extend(ctx.static.glob_rel(f"Game/Assets/Resources/Models/{ch}/{sub}/*.fbx"))
    return sorted(set(out))


def _find_vaelmora_new_fbxs(ctx: RunContext) -> Dict[str, str]:
    found: Dict[str, str] = {}
    for rel in ctx.static.glob_rel("Game/Assets/Resources/Models/VaelMora/**/*.fbx"):
        stem = Path(rel).stem.lower()
        if stem in VAELMORA_REQUIRED_13_KEYS and stem not in found:
            found[stem] = rel
    return found


def _count_active_vortex_spawns(ctx: RunContext) -> List[str]:
    vfx_cs_files = sorted(
        set(
            ctx.static.glob_rel("Game/Assets/Scripts/Presentation/SkillWorldVfx*.cs")
            + ctx.static.glob_rel("Game/Assets/Scripts/Presentation/AetherMagicArtEffect3DController*.cs")
        )
    )
    pats = [
        re.compile(r"AddPooledMeshFx\s*\([^;]*VfxMeshKind\.VortexFunnel"),
        re.compile(r"AcquireMeshNode\s*\([^;]*VfxMeshKind\.VortexFunnel"),
        re.compile(r"Spawn\w*\s*\([^;]*VfxMeshKind\.VortexFunnel"),
    ]
    hits: List[str] = []
    for rel in vfx_cs_files:
        nc = _strip_comments_keep_strings(ctx.static.read_text(rel) or "")
        for pat in pats:
            for m in pat.finditer(nc):
                hits.append(f"{Path(rel).name}:{nc.count(chr(10), 0, m.start()) + 1}")
        if Path(rel).name != "VfxObjectPoolAndLibrary.cs":
            for lit in ctx.static.extract_c_sharp_string_literals(rel):
                if "vfx_vortex_funnel" in lit.lower():
                    hits.append(f"{Path(rel).name}:literal_vfx_vortex_funnel")
    return hits


def _check_world_loot_vacuum_ok(ctx: RunContext) -> Tuple[bool, Dict[str, Any]]:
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

        for cname, cval in const_map.items():
            if re.search(rf"\b{re.escape(cname)}\b", sig_and_body):
                method_radii.append(cval)

        for rm in re.finditer(
            r"\b(?:max|vacuum|collect|pickup|interact|multi|auto)?_?radius[A-Za-z0-9_]*\s*=\s*(\d+(?:\.\d+)?)f?",
            sig_and_body,
            re.IGNORECASE,
        ):
            method_radii.append(float(rm.group(1)))
        for rm in re.finditer(r"Mathf?\.(?:Max|Clamp)\s*\([^;)]*,\s*(\d+(?:\.\d+)?)f", mcode):
            method_radii.append(float(rm.group(1)))

        if re.search(r"\bDefaultInteractRadiusMeters\b", sig_and_body):
            method_radii.append(default_interact_radius)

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
# Blender Request Builders for Tier 4 Scenarios
# =============================================================================


def _blender_req_55_base_and_m(ctx: RunContext) -> List[Dict[str, str]]:
    reqs: List[Dict[str, str]] = []
    for bid in _list_base_equipment_ids(ctx):
        reqs.append({"path": f"{EQUIPMENT_DIR_REL}/{bid}.fbx", "mode": "full"})
        reqs.append({"path": f"{EQUIPMENT_DIR_REL}/{bid}_M.fbx", "mode": "light"})
    return reqs


def _blender_req_t4_sc02(ctx: RunContext) -> List[Dict[str, str]]:
    reqs = [{"path": rel, "mode": "anim"} for rel in _list_authored_weapon_combo_fbxs(ctx)]
    reqs.extend({"path": rel, "mode": "light"} for rel in _list_non_banned_vfx_fbxs(ctx))
    return reqs


def _blender_req_t4_sc04(ctx: RunContext) -> List[Dict[str, str]]:
    reqs = [
        {"path": f"{ENEMY_SHIPS_DIR_REL}/enemy_void_interceptor.fbx", "mode": "light"},
        {"path": f"{ENEMY_SHIPS_DIR_REL}/enemy_archon_cruiser.fbx", "mode": "light"},
        {"path": f"{ENEMY_SHIPS_DIR_REL}/enemy_leviathan_dreadnought.fbx", "mode": "light"},
        {"path": "Game/Assets/Resources/Models/Planets/planet_secret_aether.fbx", "mode": "full"},
    ]
    for rel in ctx.static.glob_rel("Game/Assets/Resources/DreamAssets/**/*.fbx"):
        reqs.append({"path": rel, "mode": "light"})
    return reqs


def _blender_req_t4_sc05(ctx: RunContext) -> List[Dict[str, str]]:
    reqs = [{"path": rel, "mode": "anim"} for rel in _list_phase3_to_6_actor_fbxs(ctx)]
    reqs.append({"path": "Game/Assets/Resources/Models/Weapons/boss_escudo_fornalha_kargos.fbx", "mode": "light"})
    return reqs


def _blender_req_t4_sc08(ctx: RunContext) -> List[Dict[str, str]]:
    reqs = [{"path": rel, "mode": "anim"} for rel in _list_phase3_to_6_actor_fbxs(ctx)]
    reqs.extend({"path": rel, "mode": "light"} for rel in ctx.static.glob_rel("Game/Assets/Resources/DreamAssets/**/*.fbx"))
    reqs.extend({"path": rel, "mode": "light"} for rel in sorted(_find_vaelmora_new_fbxs(ctx).values()))
    reqs.extend({"path": rel, "mode": "light"} for rel in _list_non_banned_vfx_fbxs(ctx))
    return reqs


# =============================================================================
# Tier 4 Scenario Implementations (T4-SC-01 .. T4-SC-08)
# =============================================================================


def _t4_sc_01(ctx: RunContext) -> TestResult:
    err = _ensure_blender_ok(ctx)
    if err:
        return err

    # (1) Full .meta / GUID / 13-scene / script-ref / BOM-safe hygiene
    scan = ctx.meta.scan_assets_meta()
    true_mal = 0
    for item in scan["malformed_metas"]:
        if item.get("reason") == "missing_format_version":
            try:
                txt = ctx.abs_path(item["path"]).read_text(encoding="utf-8-sig", errors="replace")
                if not FORMAT_V2_RE.search(txt):
                    true_mal += 1
            except OSError:
                true_mal += 1
        else:
            true_mal += 1
    build_scenes = [e for e in ctx.meta.parse_editor_build_settings() if e["enabled"]]
    bad_scenes = [e["repo_rel"] for e in build_scenes if not e["exists"] or e["size_bytes"] <= 4096 or e["meta_guid"] != e["guid"]]
    sc_scripts = ctx.meta.scan_unity_scene_scripts()
    hygiene_ok = (
        not scan["collisions"]
        and not scan["missing_file_metas"]
        and not scan["missing_dir_metas"]
        and not scan["orphan_metas"]
        and not scan["scratch_leaks"]
        and true_mal == 0
        and len(build_scenes) == 13
        and not bad_scenes
        and not sc_scripts["missing_script_refs"]
        and not sc_scripts["dangling_local_guids"]
    )
    meta_res = (
        TestResult.passed(f"Meta/GUID/13-Scene/Script hygiene clean ({scan['total_meta_files']} .meta)")
        if hygiene_ok
        else ctx.progressive_fail("FAIL_UNTIL_M1", f"Meta/Scene hygiene failed: cols={len(scan['collisions'])}, miss={len(scan['missing_file_metas'])+len(scan['missing_dir_metas'])}, orph={len(scan['orphan_metas'])}, mal={true_mal}, bad_scenes={bad_scenes[:3]}")
    )

    # (2) 55 base equipment FBXs aligned, unrigged, centered (X,Y), 0 NaN, >=50/55 multi-slot PBR, cal <400 open edges, 18/18 paired luv/bot, proportions vs _M
    base_ids = _list_base_equipment_ids(ctx)
    eq_issues: List[str] = []
    multi_pbr = 0
    paired_ok = 0
    for bid in base_ids:
        e = ctx.get_blender_entry(f"{EQUIPMENT_DIR_REL}/{bid}.fbx")
        em = ctx.get_blender_entry(f"{EQUIPMENT_DIR_REL}/{bid}_M.fbx")
        if not e or not e.get("exists") or not e.get("import_ok"):
            eq_issues.append(f"{bid}:import_failed")
            continue
        ctr = e.get("bbox_center") or [99.0, 99.0, 99.0]
        bmin = e.get("bbox_min") or [99.0, 99.0, 99.0]
        if (
            int(e.get("armature_count", 0)) != 0
            or int(e.get("raw_fbx_nan_verts", 0)) != 0
            or int(e.get("nan_verts", 0)) != 0
            or len(ctr) < 3
            or len(bmin) < 3
            or not all(math.isfinite(float(v)) for v in list(ctr[:3]) + list(bmin[:3]))
            or abs(float(ctr[0])) > 0.15
            or abs(float(ctr[1])) > 0.15
            or not (-0.50 <= float(bmin[2]) <= 0.50)
        ):
            eq_issues.append(f"{bid}:unrigged/center/nan_failed")
        mats = sorted({_strip_blender_num_suffix(m) for m in (e.get("materials") or []) if m})
        if len(mats) >= 2 and (any(m.endswith(CANONICAL_MULTI_SLOT_SUFFIXES) for m in mats) or bid == "elm_t3_diadema_astral"):
            multi_pbr += 1
        if bid == "cal_t1_lt_espectro" and int(e.get("open_edges", 999999)) >= 400:
            eq_issues.append(f"cal_t1_lt_espectro:open_edges={e.get('open_edges')}")
        if bid.startswith("luv_") or bid.startswith("bot_"):
            if bool(e.get("is_paired_glove_or_boot")):
                paired_ok += 1
            else:
                eq_issues.append(f"{bid}:not_paired")
        if em and em.get("exists") and em.get("import_ok"):
            bx, by, bz = [float(x) for x in (e.get("bbox_size") or [0.0, 0.0, 0.0])]
            mx, my, mz = [float(x) for x in (em.get("bbox_size") or [0.0, 0.0, 0.0])]
            max_b = max(bx, by, bz, 1e-6)
            max_m = max(mx, my, mz, 1e-6)
            if bid.startswith(("eq_", "cal_")):
                rx_b, ry_b = bx / max(bz, 1e-6), by / max(bz, 1e-6)
                rx_m, ry_m = mx / max(mz, 1e-6), my / max(mz, 1e-6)
                if not (bz >= bx * 0.98 and bz > by * 1.10) or abs(rx_b - rx_m) / max(rx_m, 1e-6) > 0.25 or abs(ry_b - ry_m) / max(ry_m, 1e-6) > 0.25:
                    eq_issues.append(f"{bid}:aspect_drift_vs_M")
            elif bid.startswith("elm_"):
                b_norm = [bx / max_b, by / max_b, bz / max_b]
                m_norm = [mx / max_m, my / max_m, mz / max_m]
                if max(abs(b_norm[k] - m_norm[k]) for k in range(3)) > 0.20:
                    eq_issues.append(f"{bid}:helmet_proportion_diff_vs_M")
            elif bid.startswith("bot_"):
                if not (bx > by * 0.95 and bx > bz * 0.95):
                    eq_issues.append(f"{bid}:boot_orient_bad")
            elif bid.startswith("luv_"):
                if not (by <= bx * 0.90 and bz <= bx * 1.05):
                    eq_issues.append(f"{bid}:glove_orient_bad")
        else:
            eq_issues.append(f"{bid}_M:import_failed")
    if len(base_ids) != 55:
        eq_issues.append(f"base_count={len(base_ids)}")
    if multi_pbr < 50:
        eq_issues.append(f"multi_pbr={multi_pbr}/55")
    if paired_ok < 18:
        eq_issues.append(f"paired_luv_bot={paired_ok}/18")
    eq_res = (
        TestResult.passed(f"55 base equipment FBXs aligned: {multi_pbr}/55 multi-slot PBR, {paired_ok}/18 paired gloves/boots, 0 NaN")
        if not eq_issues
        else ctx.progressive_fail("FAIL_UNTIL_M1", f"Base equipment gate failed: {eq_issues[:6]}", {"issues": eq_issues[:12]})
    )

    # (3) party_formation_bg.mp4 & mothership_bridge_space_bg.mp4
    p_rel = "Game/Assets/StreamingAssets/Videos/party_formation_bg.mp4"
    b_rel = "Game/Assets/StreamingAssets/Videos/mothership_bridge_space_bg.mp4"
    p_probe = ctx.media.ffprobe_file(p_rel)
    b_probe = ctx.media.ffprobe_file(b_rel)
    p_fast = ctx.media.check_mp4_faststart(p_rel)
    p_lum = ctx.media.probe_mp4_frames_luminance(p_rel)
    ok_pm, gp = _is_valid_unique_meta_bom_safe(ctx, p_rel)
    ok_bm, gb = _is_valid_unique_meta_bom_safe(ctx, b_rel)
    vid_ok = (
        bool(p_probe.get("ok"))
        and bool(b_probe.get("ok"))
        and (p_probe.get("video") or {}).get("codec_name") == "h264"
        and (p_probe.get("video") or {}).get("pix_fmt") == "yuv420p"
        and (b_probe.get("video") or {}).get("codec_name") == "h264"
        and bool(p_fast.get("is_faststart"))
        and bool(p_lum.get("ok"))
        and float(p_lum.get("max_motion_delta", 0.0)) >= 0.5
        and ok_pm
        and ok_bm
        and gp != gb
        and ctx.meta.file_md5(p_rel) != ctx.meta.file_md5(b_rel)
    )
    vid_res = (
        TestResult.passed("GRUPO & Bridge videos valid H.264/yuv420p/faststart/animated with distinct MD5 & GUID")
        if vid_ok
        else ctx.progressive_fail("FAIL_UNTIL_M1", "Video gate failed for party_formation_bg.mp4 / mothership_bridge_space_bg.mp4")
    )

    # (4) Tutorial Blur TUT-1..5 + 0 uGUI overlays + Aurea/Hangar routing
    tut = ctx.static.audit_tutorial_blur_and_overlays()
    routes = ctx.static.audit_bootstrap_routes()
    tut_ok = all(
        [
            tut["tut1_ok"],
            tut["tut2_ok"],
            tut["tut3_tut4_ok"],
            tut["tut5_ok"],
            routes.get("routes_aurea_nexo"),
            routes.get("routes_hangar"),
        ]
    )
    tut_res = (
        TestResult.passed("Tutorial Blur TUT-1..5 & AureaNexo/Hangar bootstrap routes verified")
        if tut_ok
        else ctx.progressive_fail("FAIL_UNTIL_M1", f"Tutorial/Routing gate failed: tut1={tut['tut1_ok']}, tut2={tut['tut2_ok']}, tut34={tut['tut3_tut4_ok']}, tut5={tut['tut5_ok']}, routes={routes}")
    )

    # (5) 0 C# 10+ syntax (cache hit!) + 0-error Core build + acyclic .asmdef
    cs9 = ctx.static.scan_all_csharp9(include_harness=True)
    core_build = ctx.csharp.ensure_core_built()
    asm = ctx.static.validate_asmdefs()
    code_ok = (
        cs9["files_scanned"] >= 1250
        and not cs9["violations"]
        and bool(core_build["ok"])
        and not asm["invalid_json"]
        and not asm["cycles"]
        and bool((asm.get("core_asmdef") or {}).get("noEngineReferences"))
    )
    build_res = (
        TestResult.passed(f"C# 9.0 syntax (0/{cs9['files_scanned']}), Core Roslyn build & {asm['count']} .asmdef DAG clean")
        if code_ok
        else TestResult.failed(f"C# 9.0/Core/asmdef gate failed: viols={len(cs9['violations'])}, build={core_build['ok']}, cycles={asm['cycles']}")
    )

    # (6) GUIA_DA_BIBLIOTECA.md 14/14 groups
    guia_chk = ctx.static.load_guia_biblioteca().check_deliverables(GUIA_14_GROUPS)
    guia_res = (
        TestResult.passed("GUIA_DA_BIBLIOTECA.md 14/14 deliverable groups synced")
        if guia_chk["all_present"]
        else ctx.progressive_fail("FAIL_UNTIL_M6", f"GUIA missing {len(guia_chk['missing'])}/14 groups: {guia_chk['missing']}")
    )

    return ctx.combine_results(
        [
            ("meta_scenes", meta_res),
            ("base_equipment_55", eq_res),
            ("videos", vid_res),
            ("tutorial_routes", tut_res),
            ("csharp9_build", build_res),
            ("guia_sync", guia_res),
        ],
        "Unity Windows Build Pre-Flight & Zero-Drift Release Gate PASSED 100%",
    )


def _t4_sc_02(ctx: RunContext) -> TestResult:
    err = _ensure_blender_ok(ctx)
    if err:
        return err

    cs_res = ctx.get_csharp_result("T4-SC-02")

    # (2) Blender: >=20 weapon combo FBXs (bones>=50, span>=15, motion) + >=20 non-banned VFX FBXs
    wep_fbxs = _list_authored_weapon_combo_fbxs(ctx)
    bad_wep: List[str] = []
    for rel in wep_fbxs:
        e = ctx.get_blender_entry(rel)
        if not e or not e.get("exists") or not e.get("import_ok"):
            bad_wep.append(f"{Path(rel).stem}:import_failed")
            continue
        if int(e.get("bone_count", 0)) < 50 or float(e.get("action_frame_span", 0.0)) < 15.0 or not e.get("action_has_motion", False):
            bad_wep.append(f"{Path(rel).stem}(bones={e.get('bone_count')},span={e.get('action_frame_span')},motion={e.get('action_has_motion')})")

    vfx_fbxs = _list_non_banned_vfx_fbxs(ctx)
    bad_vfx: List[str] = []
    for rel in vfx_fbxs:
        e = ctx.get_blender_entry(rel)
        if not e or not e.get("exists") or not e.get("import_ok"):
            bad_vfx.append(f"{Path(rel).stem}:import_failed")
            continue
        tris = int(e.get("tris", 0))
        sz = e.get("bbox_size") or [0.0, 0.0, 0.0]
        sz_finite = bool(sz) and all(math.isfinite(float(x)) for x in sz)
        max_dim = max(float(x) for x in sz) if sz_finite else float("inf")
        if not (12 <= tris <= 4000) or not sz_finite or max_dim > 4.0 or int(e.get("uv_layers", 0)) < 1 or int(e.get("raw_fbx_nan_verts", 0)) != 0 or int(e.get("nan_verts", 0)) != 0:
            bad_vfx.append(Path(rel).stem)

    bl_issues: List[str] = []
    if len(wep_fbxs) < 20 or bad_wep:
        bl_issues.append(f"weapon_combos={len(wep_fbxs)}(need>=20),bad={len(bad_wep)}")
    if len(vfx_fbxs) < 20 or bad_vfx:
        bl_issues.append(f"vfx_fbxs={len(vfx_fbxs)}(need>=20),bad={len(bad_vfx)}")
    bl_res = (
        TestResult.passed(f"Blender verified {len(wep_fbxs)} weapon combo rigs & {len(vfx_fbxs)} clean 3D VFX meshes")
        if not bl_issues
        else ctx.progressive_fail("FAIL_UNTIL_M2", "Blender combat showcase checks failed: " + "; ".join(bl_issues), {"bad_wep": bad_wep[:6], "bad_vfx": bad_vfx[:6]})
    )

    # (3) Meta: Unity 6 Hero anims & channel(1)/release(0) clips >=4 each
    metas = ctx.meta.scan_hero_anim_metas()
    channels = [c for c, info in metas.items() if info["role"] == "channel" and info["animation_type"] == 3 and info["uses_copy_from_other"] and info["avatar_source_guid"] == ctx.meta.MIXAMO_TPOSE_AVATAR_GUID and info["loop_times"] and all(lt == 1 for lt in info["loop_times"])]
    releases = [c for c, info in metas.items() if info["role"] == "release" and info["animation_type"] == 3 and info["uses_copy_from_other"] and info["avatar_source_guid"] == ctx.meta.MIXAMO_TPOSE_AVATAR_GUID and info["loop_times"] and all(lt == 0 for lt in info["loop_times"])]
    meta_res = (
        TestResult.passed(f"Unity 6 cast clips valid: {len(channels)} channels (loop=1), {len(releases)} releases (loop=0)")
        if len(channels) >= 4 and len(releases) >= 4
        else ctx.progressive_fail("FAIL_UNTIL_M2", f"Cast clips incomplete: valid_channels={len(channels)} (need>=4), valid_releases={len(releases)} (need>=4)")
    )

    # (4) Static: 0 PrimitiveType VFX, 0 active VortexFunnel, SkillWorldVfx 3D+spacetime, HeroAnim hooks, CastBarHud+SfxBus, 0 intra-class icon MD5 collisions
    a = ctx.static.audit_weapon_and_cast_presentation()
    vortex_hits = _count_active_vortex_spawns(ctx)
    icon_md5_dupes: List[str] = []
    icon_groups = cs_res.evidence.get("icon_groups") if isinstance(cs_res.evidence, dict) else {}
    if isinstance(icon_groups, dict):
        for cls_id, entries in icon_groups.items():
            seen_md5: Dict[str, str] = {}
            for item in entries:
                p = f"Game/Assets/Resources/{item.get('path', '')}.png"
                info = ctx.static.inspect_png(p)
                md5 = info.get("md5") or ""
                if md5:
                    if md5 in seen_md5:
                        icon_md5_dupes.append(f"{cls_id}:{seen_md5[md5]}=={item.get('skill')}")
                    else:
                        seen_md5[md5] = item.get("skill", "")

    st_issues: List[str] = []
    if a["aether_primitive_refs"] > 0:
        st_issues.append(f"aether_primitives={a['aether_primitive_refs']}")
    if vortex_hits:
        st_issues.append(f"active_vortex_spawns={len(vortex_hits)}")
    if not a["swv_uses_3d_meshes"] or not a["swv_uses_spacetime_shaders"]:
        st_issues.append("SkillWorldVfx_missing_3d_or_spacetime")
    if a["unconditional_arcana_combo_override"] or a["missing_cast_hooks"]:
        st_issues.append(f"HeroAnim_override={a['unconditional_arcana_combo_override']},missing_hooks={a['missing_cast_hooks']}")
    if not a["cast_hud_exists"] or a["missing_sfx_cast"]:
        st_issues.append(f"cast_hud={a['cast_hud_exists']},missing_sfx={a['missing_sfx_cast']}")
    if icon_md5_dupes:
        st_issues.append(f"intra_class_icon_md5_dupes={len(icon_md5_dupes)}")

    st_res = (
        TestResult.passed("VFX/Cast/HeroAnim/SfxBus/Icon-MD5 combat presentation checks clean")
        if not st_issues
        else ctx.progressive_fail("FAIL_UNTIL_M3", "Combat showcase static checks failed: " + "; ".join(st_issues), {"icon_dupes_sample": icon_md5_dupes[:8]})
    )

    return ctx.combine_results(
        [("csharp_showcase", cs_res), ("blender_rigs_vfx", bl_res), ("meta_cast_clips", meta_res), ("static_presentation", st_res)],
        "Full 22-Class x 19-Weapon Combat Showcase & Physics-Defying Cast Rotation PASSED 100%",
    )


def _t4_sc_03(ctx: RunContext) -> TestResult:
    cs_res = ctx.get_csharp_result("T4-SC-03")
    a = ctx.static.audit_weapon_and_cast_presentation()
    vac_ok, vac_ev = _check_world_loot_vacuum_ok(ctx)
    curve_ok = a["apply_curve_found"] and not a["apply_curve_subtracts_max"] and a["apply_curve_syncs_basemag"]

    st_issues: List[str] = []
    if not curve_ok:
        st_issues.append(f"ApplyCurveTo_broken(sub_max={a['apply_curve_subtracts_max']},basemag={a['apply_curve_syncs_basemag']})")
    if not vac_ok:
        st_issues.append(f"loot_vacuum_missing_or_lt_3m({vac_ev})")
    py_res = (
        TestResult.passed("ApplyCurveTo stat preservation/BaseMag sync & >=3.0m [F] multi-collect loot vacuum verified")
        if not st_issues
        else ctx.progressive_fail("FAIL_UNTIL_M3", "; ".join(st_issues), {"vac": vac_ev})
    )
    return ctx.combine_results(
        [("csharp_lifecycle", cs_res), ("static_curve_vacuum", py_res)],
        "Full Lv.1->100 Progression, TTK, Loot, Forge Economy & Stat/Vacuum Lifecycle PASSED 100%",
    )


def _t4_sc_04(ctx: RunContext) -> TestResult:
    err = _ensure_blender_ok(ctx)
    if err:
        return err

    cs_res = ctx.get_csharp_result("T4-SC-04")
    sh = ctx.static.audit_space_and_hubs()
    sv = ctx.static.audit_save_repository_persistence()
    vg = ctx.static.audit_visual_guard_coverage()
    nightmare_spheres = ctx.static.count_create_primitives("Game/Assets/Scripts/Presentation/Dream/DreamNightmare.cs", "Sphere")

    # Check Phase 3-6 space gates locally with anchored method signature (avoids frozen E2E-1 call-site match)
    entry_rel = "Game/Assets/Scripts/Presentation/SpaceFlightWorld3DController.EnemyGuardsAndPlanetEntry.cs"
    is_open_body = ctx.static.extract_method_body(entry_rel, r"\bbool\s+IsMappedPlanetOpenNow\s*\(")
    phase3_6_gate_tokens = [
        ("FerrumIX", ("planet_ferrum", "Scene_FerrumIX", "FerrumIX")),
        ("NoZero", ("planet_cristal", "Scene_NoZero", "NoZero")),
        ("Miragem", ("planet_duna", "Scene_MiragemDeVidro", "Miragem")),
        ("SelvaVyr", ("planet_vyr", "Scene_SelvaVyr", "SelvaVyr")),
    ]
    if not is_open_body:
        missing_space_gates = ["IsMappedPlanetOpenNow method not found"]
    else:
        is_open_nocomment = _strip_comments_keep_strings(is_open_body)
        missing_space_gates = []
        for lbl, toks in phase3_6_gate_tokens:
            ok_gate, gate_reason = _has_planet_blocking_gate(is_open_nocomment, toks)
            if not ok_gate:
                missing_space_gates.append(f"{lbl}:{gate_reason}")

    st_issues: List[str] = []
    if sh["stale_forge_11"] or sh["stale_decks_123"] or not sh["has_forge_17"]:
        st_issues.append("MotherShip_stale_forge_or_deck_prompts")
    if missing_space_gates or not sh["space_uses_prog_curve"] or not sv["space_uses_session_colonized"]:
        st_issues.append(f"SpaceFlight_gates/curve/save_incomplete(gates={missing_space_gates},curve={sh['space_uses_prog_curve']})")
    if sh["terranova_fbx_count"] < 4 or sh["psr_cubes"] > 1 or sh["squad_cubes"] > 0:
        st_issues.append(f"TerraNova_greybox(fbx={sh['terranova_fbx_count']},psr_cubes={sh['psr_cubes']},squad_cubes={sh['squad_cubes']})")
    if sv["aurea_static_contracts"] or not sh["aurea_uses_dialogue"]:
        st_issues.append(f"AureaNexo_contracts/dialogue(static={sv['aurea_static_contracts']},dlg={sh['aurea_uses_dialogue']})")
    if nightmare_spheres > 0 or not sh["dream_clears_ticket"]:
        st_issues.append(f"DreamWorld(spheres={nightmare_spheres},beam_clears_ticket={sh['dream_clears_ticket']})")
    if not sh["secret_shader_triplanar"] or not sh["space_wires_secret_planet"] or not sh["space_wires_arconte"]:
        st_issues.append("SecretPlanet_shader_or_SpaceFlight_wiring_missing")
    covered_set = set(vg["covered"])
    miss_vg = [g for g in ("MotherShip", "Hangar", "AureaNexo", "DreamWorld", "TerraNova") if g not in covered_set]
    if miss_vg:
        st_issues.append(f"VisualGuard_missing={miss_vg}")
    st_res = (
        TestResult.passed("MotherShip, SpaceFlight, Terra Nova, Aurea Nexo, Dream World & Secret Planet presentation wiring clean")
        if not st_issues
        else ctx.progressive_fail("FAIL_UNTIL_M4", "Cosmic loop static checks failed: " + "; ".join(st_issues), {"issues": st_issues})
    )

    # Blender: 3 AAA enemy ships (aligned strictly with T1-A10-04), clean planet_secret_aether.fbx, >=6 sculpted DreamAssets
    bl_issues: List[str] = []
    for sname in ("enemy_void_interceptor.fbx", "enemy_archon_cruiser.fbx", "enemy_leviathan_dreadnought.fbx"):
        e = ctx.get_blender_entry(f"{ENEMY_SHIPS_DIR_REL}/{sname}")
        if (
            not e
            or not e.get("exists")
            or not e.get("import_ok")
            or int(e.get("file_bytes", 0)) <= 200_000
            or int(e.get("verts", 0)) < 2000
            or int(e.get("tris", 0)) < 1500
            or not e.get("has_uv", False)
            or int(e.get("material_count", 0)) < 1
        ):
            bl_issues.append(f"ship:{sname}")
    sp = ctx.get_blender_entry("Game/Assets/Resources/Models/Planets/planet_secret_aether.fbx")
    if not sp or not sp.get("exists") or not sp.get("import_ok") or int(sp.get("non_manifold", 1)) != 0 or int(sp.get("raw_fbx_nan_verts", 1)) != 0:
        bl_issues.append("planet_secret_aether_mesh_invalid")
    dream_fbxs = ctx.static.glob_rel("Game/Assets/Resources/DreamAssets/**/*.fbx")
    good_dream = 0
    for rel in dream_fbxs:
        e = ctx.get_blender_entry(rel)
        if e and e.get("exists") and e.get("import_ok") and int(e.get("verts", 0)) >= 100 and e.get("has_uv"):
            good_dream += 1
    if good_dream < 6:
        bl_issues.append(f"DreamAssets_sculpted={good_dream}(need>=6)")
    bl_res = (
        TestResult.passed(f"Blender verified 3 AAA enemy ships, clean planet_secret_aether.fbx & {good_dream} DreamAssets")
        if not bl_issues
        else ctx.progressive_fail("FAIL_UNTIL_M4", "Cosmic loop Blender checks failed: " + ", ".join(bl_issues), {"issues": bl_issues})
    )

    # Meta + Media: 9 unique SecretPlanet GUIDs + valid bgm_aurea_nexo.ogg & bgm_dream_world.ogg
    secret_assets = [
        "Game/Assets/Resources/Models/Planets/planet_secret_aether.fbx",
        "Game/Assets/Resources/Textures/Planets/SecretPlanet/secret_planet_ao_cavity.png",
        "Game/Assets/Resources/Textures/Planets/SecretPlanet/secret_planet_crust_albedo.png",
        "Game/Assets/Resources/Textures/Planets/SecretPlanet/secret_planet_crust_mask.png",
        "Game/Assets/Resources/Textures/Planets/SecretPlanet/secret_planet_crust_normal.png",
        "Game/Assets/Resources/Textures/Planets/SecretPlanet/secret_planet_flow_energy.png",
        "Game/Assets/Resources/Textures/Planets/SecretPlanet/secret_planet_orbital_ring.png",
        "Game/Assets/Resources/Textures/Planets/SecretPlanet/secret_planet_plasma_core.png",
        "Game/Assets/Resources/Textures/Planets/SecretPlanet/secret_planet_plasma_ribbon.png",
    ]
    mm_issues: List[str] = []
    seen_sguids: Set[str] = set()
    for rel in secret_assets:
        ok, g = _is_valid_unique_meta_bom_safe(ctx, rel)
        if not ok or g in seen_sguids:
            mm_issues.append(f"meta:{Path(rel).name}")
        else:
            seen_sguids.add(g)
    for bgm_rel in ("Game/Assets/Resources/Audio/BGM/bgm_aurea_nexo.ogg", "Game/Assets/Resources/Audio/BGM/bgm_dream_world.ogg"):
        v = ctx.media.validate_ogg_vorbis(bgm_rel, 15.0, 44100)
        ok_m, _ = _is_valid_unique_meta_bom_safe(ctx, bgm_rel)
        if not v.get("ok") or not ok_m:
            mm_issues.append(f"bgm:{Path(bgm_rel).name}")
    mm_res = (
        TestResult.passed("9 unique SecretPlanet GUIDs + valid bgm_aurea_nexo.ogg & bgm_dream_world.ogg verified")
        if not mm_issues
        else ctx.progressive_fail("FAIL_UNTIL_M4", "SecretPlanet GUIDs / Hub BGMs failed: " + ", ".join(mm_issues))
    )

    return ctx.combine_results(
        [("csharp_cosmic_loop", cs_res), ("static_hubs_space", st_res), ("blender_models", bl_res), ("meta_and_bgm", mm_res)],
        "Complete Cosmic Exploration Loop PASSED 100%",
    )


def _t4_sc_05(ctx: RunContext) -> TestResult:
    err = _ensure_blender_ok(ctx)
    if err:
        return err

    cs_res = ctx.get_csharp_result("T4-SC-05")

    # (2) Static: Khar-Dun cleanup, Vael-Mora 13 assets+VisualGuard+Arena/Guardian, Phases 3-6 Combat+World+Clamps+VisualGuard
    ch1_prims = ctx.static.count_create_primitives("Game/Assets/Scripts/Presentation/Chapter01KharDunSceneController.cs")
    small_crystals = [
        idx
        for idx in ("02", "03", "04", "05")
        if not ctx.abs_path(f"Game/Assets/Resources/Models/Stage01Props/prop_orange_crystal_{idx}.fbx").is_file()
        or ctx.abs_path(f"Game/Assets/Resources/Models/Stage01Props/prop_orange_crystal_{idx}.fbx").stat().st_size <= 40_000
    ]
    vm = ctx.static.audit_vaelmora_world_and_combat()
    p36 = ctx.static.audit_phase3_to_6_combat_and_world()
    vg = ctx.static.audit_visual_guard_coverage()

    st_issues: List[str] = []
    if ch1_prims > 0 or small_crystals:
        st_issues.append(f"KharDun(prims={ch1_prims},small_crystals={small_crystals})")
    if vm["missing_assets"] or vm["sage_capsule"] or not vm["has_visual_guard"] or vm["has_wrong_hydra"] or vm["has_double_grant"] or not vm["has_vael_xp"] or not vm["has_vael_dust"]:
        st_issues.append(f"VaelMora(missing={len(vm['missing_assets'])},sageCap={vm['sage_capsule']},vg={vm['has_visual_guard']},hydra={vm['has_wrong_hydra']},dbl={vm['has_double_grant']})")
    if not p36["host_exists"] or not p36["svc_exists"] or p36["missing_host_chapters"] or p36["missing_service_chapters"]:
        st_issues.append("Phases3_6_missing_IWorldCombatHost_or_Service")
    if sum(p36["worldbuilder_primitives"].values()) > 0 or p36["missing_pbr_loaders"] or p36["loader_clamp_violations"]:
        st_issues.append(f"Phases3_6_world(prims={sum(p36['worldbuilder_primitives'].values())},pbr={p36['missing_pbr_loaders']},clamps={p36['loader_clamp_violations']})")
    covered_set = set(vg["covered"])
    miss_vg = [g for g in ("KharDun", "VaelMora", "FerrumIX", "NoZero", "MiragemDeVidro", "SelvaVyr") if g not in covered_set]
    if miss_vg:
        st_issues.append(f"VisualGuard_missing={miss_vg}")
    st_res = (
        TestResult.passed("Chapters 1-6 presentation cleanup, VisualGuard, Vael-Mora & Phases 3-6 unified combat/world clean")
        if not st_issues
        else ctx.progressive_fail("FAIL_UNTIL_M6", "6-Chapter static campaign checks failed: " + "; ".join(st_issues), {"issues": st_issues})
    )

    # (3) Blender: >=18 rigged animated Phase 3-6 actors + boss_escudo_fornalha_kargos.fbx
    actors = _list_phase3_to_6_actor_fbxs(ctx)
    unrigged = []
    for rel in actors:
        e = ctx.get_blender_entry(rel)
        if not e or not e.get("exists") or not e.get("import_ok") or int(e.get("armature_count", 0)) < 1 or int(e.get("bone_count", 0)) <= 0 or int(e.get("action_count", 0)) < 1 or not e.get("action_has_motion", False):
            unrigged.append(Path(rel).stem)
    shield_rel = "Game/Assets/Resources/Models/Weapons/boss_escudo_fornalha_kargos.fbx"
    sh_e = ctx.get_blender_entry(shield_rel)
    sh_ok = bool(sh_e and sh_e.get("exists") and sh_e.get("import_ok") and int(sh_e.get("verts", 0)) >= 300 and sh_e.get("has_uv"))
    bl_res = (
        TestResult.passed(f"All {len(actors)} Phase 3-6 actors rigged/animated & boss_escudo_fornalha_kargos.fbx valid")
        if len(actors) >= 18 and not unrigged and sh_ok
        else ctx.progressive_fail("FAIL_UNTIL_M6", f"Campaign Blender checks failed: unrigged={len(unrigged)}/{len(actors)}, kargos_shield_ok={sh_ok}")
    )

    # (4) ffprobe: bgm_selva_vyr.ogg + BOM-safe unique .meta
    bgm_rel = "Game/Assets/Resources/Audio/BGM/bgm_selva_vyr.ogg"
    bgm = ctx.media.validate_ogg_vorbis(bgm_rel, 15.0, 44100)
    ok_bm, _ = _is_valid_unique_meta_bom_safe(ctx, bgm_rel)
    bgm_res = (
        TestResult.passed("bgm_selva_vyr.ogg valid Vorbis >=44.1kHz >=15s with unique .meta")
        if bgm.get("ok") and ok_bm
        else ctx.progressive_fail("FAIL_UNTIL_M6", f"bgm_selva_vyr.ogg missing/invalid (vorbis={bgm.get('ok')}, meta={ok_bm})")
    )

    return ctx.combine_results(
        [("csharp_campaign", cs_res), ("static_chapters", st_res), ("blender_actors_shield", bl_res), ("bgm_selva_vyr", bgm_res)],
        "Sequential 6-Chapter Planetary Campaign Walkthrough (1/7..6/7) PASSED 100%",
    )


def _t4_sc_06(ctx: RunContext) -> TestResult:
    cs_res = ctx.get_csharp_result("T4-SC-06")
    p36 = ctx.static.audit_phase3_to_6_combat_and_world()
    a = ctx.static.audit_weapon_and_cast_presentation()
    cyl_bad = {k: v for k, v in p36["cylinder_telegraphs"].items() if v > 0}

    st_issues: List[str] = []
    if p36["missing_death_boss_reset"]:
        st_issues.append(f"missing_death_boss_reset={p36['missing_death_boss_reset']}")
    if cyl_bad:
        st_issues.append(f"cylinder_telegraphs={cyl_bad}")
    if not p36["svc_exists"]:
        st_issues.append("UnifiedWorldCombatService_missing")
    if not a["kd_wires_cast_rules"] or not a["kd_wires_cast_hud"]:
        st_issues.append(f"KharDun_cast_wiring(rules={a['kd_wires_cast_rules']},hud={a['kd_wires_cast_hud']})")
    st_res = (
        TestResult.passed("Death-rewind boss reset, 0 cylinder telegraphs, UnifiedWorldCombatService & Khar-Dun cast HUD verified")
        if not st_issues
        else ctx.progressive_fail("FAIL_UNTIL_M6", "Boss stress static wiring failed: " + "; ".join(st_issues))
    )
    return ctx.combine_results(
        [("csharp_boss_stress", cs_res), ("static_rewind_cast", st_res)],
        "High-Pressure Boss Combat Stress Workload PASSED 100%",
    )


def _t4_sc_07(ctx: RunContext) -> TestResult:
    cs_res = ctx.get_csharp_result("T4-SC-07")

    # (2) Static Contract #6 persistence + null-safe legacy v6 defaults + 0 static Aurea Nexo contracts
    sv = ctx.static.audit_save_repository_persistence()
    session_code = ctx.static.read_code_stripped("Game/Assets/Scripts/Backend/GameSession.cs") or ""
    save_code = ctx.static.read_code_stripped("Game/Assets/Scripts/Backend/SaveRepository.cs") or ""
    has_enigma_f = "PhaseEnigmaSolvedFlags" in session_code and "PhaseEnigmaSolvedFlags" in save_code
    contract6_collections = (
        "ColonizedExplorationPlanetIds",
        "CompletedAureaNexoContractIds",
        "PhaseEnigmaSolvedFlags",
    )
    has_null_def, unsafe_collections = _check_save_collection_null_safety(save_code, contract6_collections)

    st_issues: List[str] = []
    if sv["missing_in_session"] or sv["missing_in_save"]:
        st_issues.append(f"missing_fields(sess={sv['missing_in_session']},save={sv['missing_in_save']})")
    if not has_enigma_f:
        st_issues.append("missing_PhaseEnigmaSolvedFlags")
    if sv["aurea_static_contracts"]:
        st_issues.append("aurea_static_contracts_leak")
    if not has_null_def:
        st_issues.append(f"missing_null_safe_legacy_v6_defaults({unsafe_collections})")
    st_res = (
        TestResult.passed("Contract #6 save persistence fields, legacy v6 defaults & 0 static Aurea contracts verified")
        if not st_issues
        else ctx.progressive_fail("FAIL_UNTIL_M6", "SaveRepository Contract #6 incomplete: " + "; ".join(st_issues))
    )

    # (3) Full Server/tests/*.test.mjs (>=61 tests, 0 failures)
    nd = ctx.node.run_node_tests(test_files=None)
    if nd["exit_code"] == -1:
        nd_res = TestResult.errored(f"Node.js server test error: {nd['stderr']}", nd)
    elif nd["ok"] and nd["passed"] >= 61 and nd["failed"] == 0 and nd["cancelled"] == 0:
        nd_res = TestResult.passed(f"Server persistence & security tests passed 100%: {nd['passed']}/{nd['tests']}", nd)
    else:
        nd_res = TestResult.failed(f"Server tests failed: passed={nd['passed']}, failed={nd['failed']}", nd)

    return ctx.combine_results(
        [("csharp_slot_isolation", cs_res), ("static_contract6", st_res), ("node_server_tests", nd_res)],
        "Multi-Slot Save Isolation, Legacy v6 Migration & Online Server Persistence PASSED 100%",
    )


def _t4_sc_08(ctx: RunContext) -> TestResult:
    err = _ensure_blender_ok(ctx)
    if err:
        return err

    # (1) All 13 enabled scenes + all 11 VisualGuard groups + Phase 3-6 <=23.5f clamps
    enabled = [e for e in ctx.meta.parse_editor_build_settings() if e["enabled"]]
    bad_scenes = [e["repo_rel"] for e in enabled if not e["exists"] or e["size_bytes"] <= 4096 or e["meta_guid"] != e["guid"]]
    sc_scripts = ctx.meta.scan_unity_scene_scripts()
    vg = ctx.static.audit_visual_guard_coverage()
    miss_vg = list(vg["missing_controllers"])
    sc_issues: List[str] = []
    if len(enabled) != 13 or bad_scenes or sc_scripts["missing_script_refs"] or sc_scripts["dangling_local_guids"]:
        sc_issues.append(f"scenes(en={len(enabled)},bad={len(bad_scenes)},miss_scripts={len(sc_scripts['missing_script_refs'])})")
    if miss_vg:
        sc_issues.append(f"VisualGuard_missing={miss_vg}")
    if vg["clamp_violations"]:
        sc_issues.append(f"clamp_violations={vg['clamp_violations']}")
    scenes_res = (
        TestResult.passed("All 13 build scenes, 11/11 VisualGuard controllers & Phase 3-6 <=23.5f clamps clean")
        if not sc_issues
        else ctx.progressive_fail("FAIL_UNTIL_M6", "Scene/VisualGuard gate failed: " + "; ".join(sc_issues))
    )

    # (2) VFX: 0 PrimitiveType, 0 active VortexFunnel, >=20 clean Blender VFX FBXs, SkillWorldVfx 3D+spacetime
    a = ctx.static.audit_weapon_and_cast_presentation()
    vortex_hits = _count_active_vortex_spawns(ctx)
    vfx_fbxs = _list_non_banned_vfx_fbxs(ctx)
    bad_vfx: List[str] = []
    for r in vfx_fbxs:
        be = ctx.get_blender_entry(r)
        if not be or not be.get("exists") or not be.get("import_ok"):
            bad_vfx.append(Path(r).stem)
            continue
        sz = be.get("bbox_size") or [0.0, 0.0, 0.0]
        sz_finite = bool(sz) and all(math.isfinite(float(x)) for x in sz)
        max_dim = max(float(x) for x in sz) if sz_finite else float("inf")
        if (
            not (12 <= int(be.get("tris", 0)) <= 4000)
            or not sz_finite
            or max_dim > 4.0
            or int(be.get("uv_layers", 0)) < 1
            or int(be.get("raw_fbx_nan_verts", 0)) != 0
            or int(be.get("nan_verts", 0)) != 0
        ):
            bad_vfx.append(Path(r).stem)
    vfx_issues: List[str] = []
    if a["aether_primitive_refs"] > 0:
        vfx_issues.append(f"aether_primitives={a['aether_primitive_refs']}")
    if vortex_hits:
        vfx_issues.append(f"active_vortex={len(vortex_hits)}")
    if len(vfx_fbxs) < 20 or bad_vfx:
        vfx_issues.append(f"vfx_fbxs={len(vfx_fbxs)}(bad={len(bad_vfx)})")
    if not a["swv_uses_3d_meshes"] or not a["swv_uses_spacetime_shaders"]:
        vfx_issues.append("SkillWorldVfx_missing_3d_or_spacetime")
    vfx_res = (
        TestResult.passed(f"0 PrimitiveType/VortexFunnel VFX & {len(vfx_fbxs)} clean Blender 3D VFX meshes")
        if not vfx_issues
        else ctx.progressive_fail("FAIL_UNTIL_M3", "VFX AAA audit failed: " + "; ".join(vfx_issues))
    )

    # (3) Hubs & P1-P2: Terra Nova, Dream World, Khar-Dun, Vael-Mora
    sh = ctx.static.audit_space_and_hubs()
    nightmare_spheres = ctx.static.count_create_primitives("Game/Assets/Scripts/Presentation/Dream/DreamNightmare.cs", "Sphere")
    dream_fbxs = ctx.static.glob_rel("Game/Assets/Resources/DreamAssets/**/*.fbx")
    good_dream = sum(1 for r in dream_fbxs if (ctx.get_blender_entry(r) or {}).get("import_ok") and int((ctx.get_blender_entry(r) or {}).get("verts", 0)) >= 100)
    ch1_prims = ctx.static.count_create_primitives("Game/Assets/Scripts/Presentation/Chapter01KharDunSceneController.cs")
    vm = ctx.static.audit_vaelmora_world_and_combat()
    vm_found = _find_vaelmora_new_fbxs(ctx)
    vm_bad_bl = [k for k, r in vm_found.items() if not (ctx.get_blender_entry(r) or {}).get("import_ok") or int((ctx.get_blender_entry(r) or {}).get("verts", 0)) < 100]

    hub_p12_issues: List[str] = []
    if sh["terranova_fbx_count"] < 4 or sh["psr_cubes"] > 1 or sh["squad_cubes"] > 0:
        hub_p12_issues.append(f"TerraNova(fbx={sh['terranova_fbx_count']},psr={sh['psr_cubes']},sq={sh['squad_cubes']})")
    if good_dream < 6 or nightmare_spheres > 0:
        hub_p12_issues.append(f"DreamWorld(assets={good_dream},spheres={nightmare_spheres})")
    if ch1_prims > 0:
        hub_p12_issues.append(f"KharDun_prims={ch1_prims}")
    if vm["missing_assets"] or vm["sage_capsule"] or vm["prim_calls"] >= 40 or not vm["has_iworld_interactable"] or vm_bad_bl:
        hub_p12_issues.append(f"VaelMora(miss={len(vm['missing_assets'])},sageCap={vm['sage_capsule']},prims={vm['prim_calls']},bl_bad={len(vm_bad_bl)})")
    hub_p12_res = (
        TestResult.passed("Terra Nova, Dream World, Khar-Dun & Vael-Mora zero-greybox AAA audit clean")
        if not hub_p12_issues
        else ctx.progressive_fail("FAIL_UNTIL_M5", "Hubs & Phases 1-2 AAA audit failed: " + "; ".join(hub_p12_issues))
    )

    # (4) Phases 3-6: 0 WorldBuilder primitives, 0 cylinder telegraphs, PBR loaders, >=18 rigged animated Blender actors
    p36 = ctx.static.audit_phase3_to_6_combat_and_world()
    actors = _list_phase3_to_6_actor_fbxs(ctx)
    unrigged = [
        Path(r).stem
        for r in actors
        if not (ctx.get_blender_entry(r) or {}).get("import_ok")
        or int((ctx.get_blender_entry(r) or {}).get("armature_count", 0)) < 1
        or int((ctx.get_blender_entry(r) or {}).get("bone_count", 0)) <= 0
        or int((ctx.get_blender_entry(r) or {}).get("action_count", 0)) < 1
        or not (ctx.get_blender_entry(r) or {}).get("action_has_motion", False)
    ]
    p36_issues: List[str] = []
    if sum(p36["worldbuilder_primitives"].values()) > 0:
        p36_issues.append(f"WorldBuilder_prims={sum(p36['worldbuilder_primitives'].values())}")
    cyl_total = sum(p36["cylinder_telegraphs"].values())
    if cyl_total > 0:
        p36_issues.append(f"cylinder_telegraphs={cyl_total}")
    if p36["missing_pbr_loaders"]:
        p36_issues.append(f"missing_pbr={p36['missing_pbr_loaders']}")
    if len(actors) < 18 or unrigged:
        p36_issues.append(f"unrigged_actors={len(unrigged)}/{len(actors)}")
    p36_res = (
        TestResult.passed(f"Phases 3-6 0 primitives/cylinders, 4/4 PBR loaders & {len(actors)} rigged animated actors clean")
        if not p36_issues
        else ctx.progressive_fail("FAIL_UNTIL_M6", "Phases 3-6 AAA audit failed: " + "; ".join(p36_issues))
    )

    return ctx.combine_results(
        [("scenes_visual_guard", scenes_res), ("vfx_aaa", vfx_res), ("hubs_and_p1_p2", hub_p12_res), ("phases_3_to_6", p36_res)],
        "Zero-Visual-Bugs & Zero-Greybox Scene-Wide AAA Audit (All 13 Scenes) PASSED 100%",
    )


# =============================================================================
# Registration Entry Point (8 Tier 4 Real-World Scenarios: T4-SC-01 .. T4-SC-08)
# =============================================================================


def register(registry: SuiteRegistry) -> None:
    specs: List[TestSpec] = [
        TestSpec("T4-SC-01", 4, "A01-A04,A14", ["F01", "F02", "F03", "F04", "F24"], "python_meta+blender_batch+ffprobe+python_static+csharp_core_e2e", "Unity Windows Build Pre-Flight & Zero-Drift Release Gate", "FAIL_UNTIL_M6", _t4_sc_01, blender_requests_fn=_blender_req_55_base_and_m, requires_blender=True),
        TestSpec("T4-SC-02", 4, "A05-A08", ["F05", "F06", "F07", "F10", "F11", "F12"], "csharp_core_e2e+blender_batch+python_meta+python_static", "Full 22-Class x 19-Weapon Combat Showcase & Physics-Defying Cast Rotation", "FAIL_UNTIL_M2", _t4_sc_02, csharp_id="T4-SC-02", blender_requests_fn=_blender_req_t4_sc02, requires_blender=True),
        TestSpec("T4-SC-03", 4, "A09,A12,A13", ["F08", "F09", "F20", "F21"], "csharp_core_e2e+python_static", "Full Lv.1 -> Lv.100 Hero Progression, TTK, Loot & Forge Economy Lifecycle", "FAIL_UNTIL_M3", _t4_sc_03, csharp_id="T4-SC-03"),
        TestSpec("T4-SC-04", 4, "A01,A04,A10,A11", ["F02", "F04", "F13", "F14", "F15", "F16", "F17"], "csharp_core_e2e+python_static+blender_batch+ffprobe+python_meta", "Complete Cosmic Exploration Loop (MotherShip -> Hangar -> Terra Nova -> Aurea Nexo -> Dream -> Secret Planet)", "FAIL_UNTIL_M4", _t4_sc_04, csharp_id="T4-SC-04", blender_requests_fn=_blender_req_t4_sc04, requires_blender=True),
        TestSpec("T4-SC-05", 4, "A09,A12,A13", ["F18", "F19", "F20", "F21", "F22", "F23"], "csharp_core_e2e+python_static+blender_batch+ffprobe", "Sequential 6-Chapter Planetary Campaign Walkthrough (Fragments 1/7 -> 6/7)", "FAIL_UNTIL_M6", _t4_sc_05, csharp_id="T4-SC-05", blender_requests_fn=_blender_req_t4_sc05, requires_blender=True),
        TestSpec("T4-SC-06", 4, "A07,A09,A13", ["F08", "F10", "F11", "F21"], "csharp_core_e2e+python_static", "High-Pressure Boss Combat Stress Workload (Pushback Cap, Dodge-Cancel, Haste Recast, Hard-CC, Death-Rewind)", "FAIL_UNTIL_M6", _t4_sc_06, csharp_id="T4-SC-06"),
        TestSpec("T4-SC-07", 4, "A10,A11,A13,A14", ["F13", "F14", "F16", "F23", "F24"], "csharp_core_e2e+python_static+node_server", "Multi-Slot Save/Load Isolation, Legacy v6 Migration & Online Server Persistence", "FAIL_UNTIL_M6", _t4_sc_07, csharp_id="T4-SC-07"),
        TestSpec("T4-SC-08", 4, "A04,A08,A11,A12,A13", ["F04", "F12", "F15", "F17", "F19", "F22"], "python_static+blender_batch+python_meta", "Zero-Visual-Bugs & Zero-Greybox Scene-Wide AAA Audit (All 13 Build Scenes)", "FAIL_UNTIL_M6", _t4_sc_08, blender_requests_fn=_blender_req_t4_sc08, requires_blender=True),
    ]
    for spec in specs:
        registry.add(spec)
