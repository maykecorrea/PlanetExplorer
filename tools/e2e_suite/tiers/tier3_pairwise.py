from __future__ import annotations

import re
from pathlib import Path
from typing import Any, Dict, List, Optional, Sequence, Set, Tuple

from e2e_models import RunContext, SuiteRegistry, TestResult, TestSpec

# =============================================================================
# Shared Constants & Pure-Stdlib Helpers (Flat Imports, Zero Numpy/PIL)
# =============================================================================

EQUIPMENT_DIR_REL = "Game/Assets/Resources/Models/Equipment"
VFX_MODELS_DIR_REL = "Game/Assets/Resources/Models/VFX"
CANONICAL_MULTI_SLOT_SUFFIXES = ("_ArmorPlate", "_UnderSuit", "_ArmorTrim")

GUID_HEX_RE = re.compile(r"^[0-9a-f]{32}$")
FORMAT_V2_RE = re.compile(r"(?m)^fileFormatVersion:\s*2\s*$")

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


def _strip_blender_num_suffix(name: str) -> str:
    return re.sub(r"\.\d{3}$", "", name or "")


def _strip_comments_keep_strings(source: str) -> str:
    """Strips C# // and /* */ comments while preserving string/char literals intact."""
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
    if info is None:
        return False, f"meta not indexed: {meta_rel}"
    if info.get("has_duplicate_guid"):
        return False, f"duplicate guid header in {meta_rel}"
    if bool(info.get("has_folder_asset")) != target.is_dir():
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
    out: List[str] = []
    for rel in ctx.static.glob_rel(f"{EQUIPMENT_DIR_REL}/*.fbx"):
        stem = Path(rel).stem
        if not stem.endswith("_M") and not stem.endswith("_F"):
            out.append(stem)
    return sorted(out)


def _blender_req_55_base(ctx: RunContext) -> List[Dict[str, str]]:
    return [{"path": f"{EQUIPMENT_DIR_REL}/{bid}.fbx", "mode": "full"} for bid in _list_base_equipment_ids(ctx)]


def _list_phase3_to_6_actor_fbxs(ctx: RunContext) -> List[str]:
    out: List[str] = []
    for ch in ("FerrumIX", "NoZero", "MiragemDeVidro", "SelvaVyr"):
        for sub in ("Bosses", "Monsters", "NPCs"):
            out.extend(ctx.static.glob_rel(f"Game/Assets/Resources/Models/{ch}/{sub}/*.fbx"))
    return sorted(set(out))


def _blender_req_phase3_to_6_actors(ctx: RunContext) -> List[Dict[str, str]]:
    return [{"path": rel, "mode": "anim"} for rel in _list_phase3_to_6_actor_fbxs(ctx)]


# =============================================================================
# Tier 3 Pairwise Implementations (T3-PW-01 .. T3-PW-18)
# =============================================================================


def _t3_pw_01(ctx: RunContext) -> TestResult:
    err = _ensure_blender_ok(ctx)
    if err:
        return err
    base_ids = _list_base_equipment_ids(ctx)

    # (1) BOM-safe unique .meta GUIDs for all 55 base equipment FBXs
    bad_metas: List[str] = []
    seen_guids: Set[str] = set()
    for bid in base_ids:
        rel = f"{EQUIPMENT_DIR_REL}/{bid}.fbx"
        ok, detail = _is_valid_unique_meta_bom_safe(ctx, rel)
        if not ok:
            bad_metas.append(f"{bid}:{detail}")
        elif detail in seen_guids:
            bad_metas.append(f"{bid}:duplicate_guid({detail})")
        else:
            seen_guids.add(detail)
    meta_res = (
        TestResult.passed(f"All {len(base_ids)} base equipment FBXs carry valid unique BOM-safe GUIDs", {"count": len(seen_guids)})
        if len(base_ids) == 55 and not bad_metas
        else ctx.progressive_fail("FAIL_UNTIL_M1", f"Base equipment .meta issues: count={len(base_ids)}, bad={bad_metas[:5]}", {"bad_metas": bad_metas[:12]})
    )

    # (2) Blender multi-slot PBR verification (>= 50/55) & 0 corrupt base FBXs
    multi_pbr = 0
    import_failed: List[str] = []
    non_multi: List[str] = []
    for bid in base_ids:
        e = ctx.get_blender_entry(f"{EQUIPMENT_DIR_REL}/{bid}.fbx")
        if not e or not e.get("exists") or not e.get("import_ok"):
            import_failed.append(bid)
            continue
        norm_mats = sorted({_strip_blender_num_suffix(m) for m in (e.get("materials") or []) if m})
        has_canon = any(m.endswith(CANONICAL_MULTI_SLOT_SUFFIXES) for m in norm_mats)
        is_diadema = bid == "elm_t3_diadema_astral" and len(norm_mats) >= 2
        if len(norm_mats) >= 2 and (has_canon or is_diadema):
            multi_pbr += 1
        else:
            non_multi.append(f"{bid}({len(norm_mats)})")
    blender_res = (
        TestResult.passed(
            f"{multi_pbr}/{len(base_ids)} base equipment FBXs export multi-slot forged PBR materials (0 import failures)",
            {"multi_pbr": multi_pbr, "import_failed": 0},
        )
        if len(base_ids) == 55 and not import_failed and multi_pbr >= 50
        else ctx.progressive_fail(
            "FAIL_UNTIL_M1",
            f"Base equipment Blender PBR gate failed: import_failed={len(import_failed)} ({import_failed[:5]}), multi_pbr={multi_pbr}/{len(base_ids)} (need >=50)",
            {"import_failed": import_failed[:12], "non_multi": non_multi[:10], "multi_pbr": multi_pbr},
        )
    )

    # (3) EquipmentPbrMaterialBinder sub-role & _M/_F stripping contract
    binder_rel = "Game/Assets/Scripts/Presentation/Characters/EquipmentPbrMaterialBinder.cs"
    binder_code = ctx.static.read_code_stripped(binder_rel) or ""
    binder_raw = ctx.static.read_text(binder_rel) or ""
    has_subroles = all(tok in binder_code for tok in ("ArmorPlate", "UnderSuit", "ArmorTrim"))
    has_mf_strip = ("ExtractBaseAssetKey" in binder_code) and ('"_M"' in binder_raw or "_M" in binder_raw) and ('"_F"' in binder_raw or "_F" in binder_raw)
    static_res = (
        TestResult.passed("EquipmentPbrMaterialBinder implements ArmorPlate/UnderSuit/ArmorTrim sub-roles & _M/_F stripping")
        if has_subroles and has_mf_strip
        else TestResult.failed(f"EquipmentPbrMaterialBinder contract missing: subroles={has_subroles}, mf_strip={has_mf_strip}")
    )

    return ctx.combine_results(
        [("python_meta", meta_res), ("blender_pbr", blender_res), ("static_binder", static_res)],
        "All 55 base equipment FBXs pass BOM-safe unique .meta, >=50/55 multi-slot PBR & EquipmentPbrMaterialBinder binding",
    )


def _t3_pw_02(ctx: RunContext) -> TestResult:
    party_rel = "Game/Assets/StreamingAssets/Videos/party_formation_bg.mp4"
    bridge_rel = "Game/Assets/StreamingAssets/Videos/mothership_bridge_space_bg.mp4"

    # (1) party_formation_bg.mp4 media + faststart + animated + BOM-safe meta
    p_probe = ctx.media.ffprobe_file(party_rel)
    p_vid = p_probe.get("video") or {}
    p_fast = ctx.media.check_mp4_faststart(party_rel)
    p_lum = ctx.media.probe_mp4_frames_luminance(party_rel)
    ok_pm, guid_p = _is_valid_unique_meta_bom_safe(ctx, party_rel)
    p_issues: List[str] = []
    if not p_probe.get("ok") or p_vid.get("width") != 1920 or p_vid.get("height") != 1080:
        p_issues.append(f"dim={p_vid.get('width')}x{p_vid.get('height')}")
    if (p_vid.get("codec_name") or "").lower() != "h264" or (p_vid.get("pix_fmt") or "").lower() != "yuv420p":
        p_issues.append(f"codec={p_vid.get('codec_name')}/{p_vid.get('pix_fmt')}")
    if not p_fast.get("is_faststart"):
        p_issues.append("not_faststart")
    if not p_lum.get("ok") or float(p_lum.get("min_mean", 0.0)) < 5.0 or float(p_lum.get("max_motion_delta", 0.0)) < 0.5:
        p_issues.append(f"frames_blank_or_static(min_mean={p_lum.get('min_mean')},motion={p_lum.get('max_motion_delta')})")
    if not ok_pm:
        p_issues.append(f"meta:{guid_p}")
    party_res = (
        TestResult.passed("party_formation_bg.mp4 valid 1920x1080 H.264/yuv420p faststart animated with unique .meta")
        if not p_issues
        else ctx.progressive_fail("FAIL_UNTIL_M1", f"party_formation_bg.mp4 issues: {p_issues}", {"issues": p_issues})
    )

    # (2) mothership_bridge_space_bg.mp4 media + decode + meta
    b_probe = ctx.media.ffprobe_file(bridge_rel)
    b_vid = b_probe.get("video") or {}
    b_dec = ctx.media.ffmpeg_decode_check(bridge_rel, seconds=1.0)
    ok_bm, guid_b = _is_valid_unique_meta_bom_safe(ctx, bridge_rel)
    b_ok = (
        bool(b_probe.get("ok"))
        and int(b_probe.get("file_size") or 0) > 100_000
        and (b_vid.get("codec_name") or "").lower() == "h264"
        and (b_vid.get("pix_fmt") or "").lower() == "yuv420p"
        and bool(b_dec.get("ok"))
        and ok_bm
    )
    bridge_res = (
        TestResult.passed("mothership_bridge_space_bg.mp4 intact (>100 KB, H.264/yuv420p, clean decode, unique .meta)")
        if b_ok
        else TestResult.failed(f"mothership_bridge_space_bg.mp4 check failed (ok={b_probe.get('ok')}, dec={b_dec.get('ok')}, meta={ok_bm})")
    )

    # (3) Distinct MD5 & GUID + Dual-script & EditMode coexistence
    md5_p = ctx.meta.file_md5(party_rel)
    md5_b = ctx.meta.file_md5(bridge_rel)
    stage_raw = ctx.static.read_text("Game/Assets/Scripts/Presentation/UI/PartyFormation3DStage.cs") or ""
    bridge_fx_raw = ctx.static.read_text("Game/Assets/Scripts/Presentation/ShipAlive/BridgeSpaceWindowVideoFx.cs") or ""
    em_test_raw = ctx.static.read_text("Game/Assets/Tests/EditMode/HeroZoomAndPartyVideoStageTests.cs") or ""

    coex_issues: List[str] = []
    if not (md5_p and md5_b and md5_p != md5_b):
        coex_issues.append("identical_or_missing_md5")
    if not (ok_pm and ok_bm and guid_p != guid_b):
        coex_issues.append("identical_or_invalid_guid")
    if '"Videos/party_formation_bg.mp4"' not in stage_raw or '"Videos/mothership_bridge_space_bg.mp4"' not in stage_raw:
        coex_issues.append("PartyFormation3DStage_missing_primary_or_fallback")
    if '"Videos/mothership_bridge_space_bg.mp4"' not in bridge_fx_raw:
        coex_issues.append("BridgeSpaceWindowVideoFx_missing_bridge_video")
    if not em_test_raw or "PartyFormation3DStage" not in em_test_raw:
        coex_issues.append("HeroZoomAndPartyVideoStageTests_missing_or_incomplete")

    coex_res = (
        TestResult.passed("Distinct MD5/GUID + PartyFormation3DStage, BridgeSpaceWindowVideoFx & EditMode tests all coexist cleanly")
        if not coex_issues
        else ctx.progressive_fail("FAIL_UNTIL_M1", f"Video dual-contract coexistence issues: {coex_issues}", {"issues": coex_issues})
    )

    return ctx.combine_results(
        [("party_video", party_res), ("bridge_video", bridge_res), ("coexistence", coex_res)],
        "GRUPO & MotherShip Bridge videos coexist cleanly with distinct MD5/GUID, H.264/yuv420p & verified scripts",
    )


def _t3_pw_03(ctx: RunContext) -> TestResult:
    cs_res = ctx.get_csharp_result("T3-PW-03")
    preserved = {
        "Game/Assets/Resources/Models/Planets/planet_1.fbx": ctx.meta.PLANET_1_FBX_GUID,
        "Game/Assets/Resources/Textures/Planets/planet_1_albedo.png": ctx.meta.PLANET_1_ALBEDO_GUID,
        "Game/Assets/Resources/Textures/Planets/planet_1_normal.png": ctx.meta.PLANET_1_NORMAL_GUID,
    }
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
    forbidden = set(preserved.values())
    meta_issues: List[str] = []
    for rel, exp_guid in preserved.items():
        if ctx.meta.get_meta_guid(rel) != exp_guid:
            meta_issues.append(f"preserved_drift:{Path(rel).name}")
    seen: Dict[str, str] = {}
    for rel in secret_assets:
        ok, detail = _is_valid_unique_meta_bom_safe(ctx, rel)
        if not ok:
            meta_issues.append(f"{Path(rel).name}:{detail}")
        elif detail in forbidden:
            meta_issues.append(f"{Path(rel).name}:collides_planet_1")
        elif detail in seen:
            meta_issues.append(f"{Path(rel).name}:duplicates_{seen[detail]}")
        else:
            seen[detail] = Path(rel).name
    meta_res = (
        TestResult.passed("All 9 SecretPlanet assets carry 9 unique BOM-safe GUIDs disjoint from planet_1")
        if not meta_issues
        else ctx.progressive_fail("FAIL_UNTIL_M1", f"SecretPlanet GUID issues: {meta_issues[:5]}", {"issues": meta_issues})
    )

    sh = ctx.static.audit_space_and_hubs()
    st_issues: List[str] = []
    if not sh["secret_shader_exists"] or not sh["secret_shader_triplanar"]:
        st_issues.append("PD_SecretPlanetAether.shader missing _UseWorldSpaceTriplanar")
    if not sh["space_wires_secret_planet"]:
        st_issues.append("SpaceFlightWorld3DController missing planet_secret_aether wiring")
    if not sh["space_wires_arconte"]:
        st_issues.append("SpaceFlightWorld3DController missing arconte_eter wiring")
    static_res = (
        TestResult.passed("PD_SecretPlanetAether.shader triplanar & SpaceFlight SecretPlanet + arconte_eter wiring verified")
        if not st_issues
        else ctx.progressive_fail("FAIL_UNTIL_M4", "; ".join(st_issues), {"issues": st_issues})
    )

    return ctx.combine_results(
        [("csharp_registry", cs_res), ("meta_guids", meta_res), ("static_shader_space", static_res)],
        "Secret Planet registry, 9 unique GUIDs, triplanar shader & SpaceFlight/arconte_eter wiring verified",
    )


def _t3_pw_04(ctx: RunContext) -> TestResult:
    cs_res = ctx.get_csharp_result("T3-PW-04")
    a = ctx.static.audit_weapon_and_cast_presentation()
    st_issues: List[str] = []
    if a["unconditional_arcana_combo_override"]:
        st_issues.append("HeroAnimationController.ArcanaClassPersonality unconditionally overrides weapon combos")
    if a["missing_weapon_kinds"]:
        st_issues.append(f"missing_weapon_kinds={a['missing_weapon_kinds']}")
    if a["repeated_combo_presets"]:
        st_issues.append(f"repeated_combo_presets={len(a['repeated_combo_presets'])}")
    if not a["gun_has_combo_api"] or a["gun_combo_array_count"] < 3:
        st_issues.append(f"gun_combos_incomplete(api={a['gun_has_combo_api']},arrays={a['gun_combo_array_count']})")
    if not a["weapon_supports_gender"]:
        st_issues.append("weapon_combos_missing_MF_gender_variants")
    py_res = (
        TestResult.passed("WeaponMotionStyleCatalog, GunAnimationRules & HeroAnimationController enforce weapon priority, >=3 clips & M/F")
        if not st_issues
        else ctx.progressive_fail("FAIL_UNTIL_M2", "; ".join(st_issues), a)
    )
    return ctx.combine_results(
        [("csharp_core", cs_res), ("python_static", py_res)],
        "19+ weapon 3-hit combos & 22 Arcana class M/F skill animations integrated with zero clobbering",
    )


def _t3_pw_05(ctx: RunContext) -> TestResult:
    cs_res = ctx.get_csharp_result("T3-PW-05")
    metas = ctx.meta.scan_hero_anim_metas()
    channels = [c for c, info in metas.items() if info["role"] == "channel"]
    releases = [c for c, info in metas.items() if info["role"] == "release"]
    meta_issues: List[str] = []
    if len(channels) < 4:
        meta_issues.append(f"channel_clips={len(channels)}(need>=4)")
    if len(releases) < 4:
        meta_issues.append(f"release_clips={len(releases)}(need>=4)")

    for clip in channels:
        info = metas[clip]
        if info["animation_type"] != 3 or not info["uses_copy_from_other"] or info["avatar_source_guid"] != ctx.meta.MIXAMO_TPOSE_AVATAR_GUID:
            meta_issues.append(f"{clip}:bad_unity6_humanoid_avatar")
        if not info["loop_times"] or not all(lt == 1 for lt in info["loop_times"]):
            meta_issues.append(f"{clip}:loopTime!=1")
    for clip in releases:
        info = metas[clip]
        if info["animation_type"] != 3 or not info["uses_copy_from_other"] or info["avatar_source_guid"] != ctx.meta.MIXAMO_TPOSE_AVATAR_GUID:
            meta_issues.append(f"{clip}:bad_unity6_humanoid_avatar")
        if not info["loop_times"] or not all(lt == 0 for lt in info["loop_times"]):
            meta_issues.append(f"{clip}:loopTime!=0")

    emitted_schools = cs_res.evidence.get("schools") if isinstance(cs_res.evidence, dict) else []
    if emitted_schools:
        all_names_low = {c.lower() for c in metas.keys()}
        for sch in emitted_schools:
            sl = str(sch).lower()
            has_ch = any(sl in c.lower() for c in channels)
            has_rel = any(sl in c.lower() for c in releases)
            if not (has_ch and has_rel):
                meta_issues.append(f"school:{sch}:missing_channel_or_release_fbx")
            has_m = any(sl in c and (c.endswith("_m") or "_m_" in c) for c in all_names_low)
            has_f = any(sl in c and (c.endswith("_f") or "_f_" in c) for c in all_names_low)
            if not (has_m and has_f):
                meta_issues.append(f"school:{sch}:missing_M_or_F_cast_clip")

    meta_ev = {"channels": len(channels), "releases": len(releases), "issues": meta_issues[:12]}
    meta_res = (
        TestResult.passed(f"Cast channel ({len(channels)}, loop=1) & release ({len(releases)}, loop=0) Unity 6 Humanoid clips verified", meta_ev)
        if not meta_issues
        else ctx.progressive_fail("FAIL_UNTIL_M2", "Cast animation FBX/.meta check failed: " + "; ".join(meta_issues[:5]), meta_ev)
    )
    return ctx.combine_results(
        [("csharp_cast_schools", cs_res), ("meta_cast_clips", meta_res)],
        "All cast-time skills map to valid M/F Unity 6 Humanoid channel (loop=1) & release (loop=0) clips",
    )


def _t3_pw_06(ctx: RunContext) -> TestResult:
    cs_res = ctx.get_csharp_result("T3-PW-06")
    icon_groups = cs_res.evidence.get("icon_groups") if isinstance(cs_res.evidence, dict) else {}
    st_issues: List[str] = []

    # Check owning-class icon PNGs (>=128x128, valid meta, 0 intra-class MD5 collisions)
    if isinstance(icon_groups, dict):
        for cls_id, entries in icon_groups.items():
            seen_md5: Dict[str, str] = {}
            for item in entries:
                sk = item.get("skill", "")
                rel = f"Game/Assets/Resources/{item.get('path', '')}.png"
                info = ctx.static.inspect_png(rel)
                if not info.get("valid_png") or int(info.get("width", 0)) < 128 or int(info.get("height", 0)) < 128:
                    st_issues.append(f"{cls_id}/{sk}:bad_png")
                    continue
                ok_m, m_det = _is_valid_unique_meta_bom_safe(ctx, rel)
                if not ok_m:
                    st_issues.append(f"{cls_id}/{sk}:bad_meta({m_det})")
                md5 = info.get("md5") or ""
                if md5 in seen_md5:
                    st_issues.append(f"{cls_id}:md5_collision({seen_md5[md5]}=={sk})")
                else:
                    seen_md5[md5] = sk

    non_banned_vfx = [
        rel
        for rel in ctx.static.glob_rel(f"{VFX_MODELS_DIR_REL}/*.fbx")
        if Path(rel).stem.lower() != "vfx_vortex_funnel"
    ]
    if len(non_banned_vfx) < 20:
        st_issues.append(f"non_banned_vfx_fbxs={len(non_banned_vfx)}(need>=20)")

    a = ctx.static.audit_weapon_and_cast_presentation()
    if not a["swv_uses_3d_meshes"] or not a["swv_uses_spacetime_shaders"]:
        st_issues.append(f"SkillWorldVfx_missing_3d_or_spacetime(3d={a['swv_uses_3d_meshes']},st={a['swv_uses_spacetime_shaders']})")

    py_ev = {"non_banned_vfx": len(non_banned_vfx), "swv_3d": a["swv_uses_3d_meshes"], "swv_spacetime": a["swv_uses_spacetime_shaders"], "issues": st_issues[:12]}
    py_res = (
        TestResult.passed(f"{len(non_banned_vfx)} VFX FBXs, SkillWorldVfx 3D/spacetime binding & 0 intra-class icon MD5 collisions verified", py_ev)
        if not st_issues
        else ctx.progressive_fail("FAIL_UNTIL_M3", "Physics spells VFX/icon static checks failed: " + "; ".join(st_issues[:5]), py_ev)
    )
    return ctx.combine_results(
        [("csharp_spells_vfx", cs_res), ("static_icons_meshes", py_res)],
        "All 8 physics-defying cast spells pair with 24+ VFX, >=20 3D VFX meshes, spacetime shaders & unique icons",
    )


def _t3_pw_07(ctx: RunContext) -> TestResult:
    cs_res = ctx.get_csharp_result("T3-PW-07")
    a = ctx.static.audit_weapon_and_cast_presentation()
    ok_curve = a["apply_curve_found"] and not a["apply_curve_subtracts_max"] and a["apply_curve_syncs_basemag"]
    py_ev = {
        "apply_curve_found": a["apply_curve_found"],
        "apply_curve_subtracts_max": a["apply_curve_subtracts_max"],
        "apply_curve_syncs_basemag": a["apply_curve_syncs_basemag"],
    }
    py_res = (
        TestResult.passed("ApplyCurveTo preserves gear HP/MP bonuses and syncs BaseMag cleanly", py_ev)
        if ok_curve
        else ctx.progressive_fail("FAIL_UNTIL_M3", f"ApplyCurveTo stat preservation broken: {py_ev}", py_ev)
    )
    return ctx.combine_results(
        [("csharp_caster_cast", cs_res), ("static_apply_curve", py_res)],
        "Geared Caster stat preservation, BaseMag sync & DEX/Haste cast-time scaling verified together",
    )


def _t3_pw_08(ctx: RunContext) -> TestResult:
    return ctx.get_csharp_result("T3-PW-08")


def _t3_pw_09(ctx: RunContext) -> TestResult:
    cs_res = ctx.get_csharp_result("T3-PW-09")
    vm = ctx.static.audit_vaelmora_world_and_combat()
    issues: List[str] = []
    if not vm["has_cast_rules"]:
        issues.append("missing_SkillCastRules")
    if not vm["has_vfx_24"]:
        issues.append("missing_24_VFX")
    if not vm["has_level_gap"]:
        issues.append("missing_LevelGapRewardPolicy")
    if not vm["has_prog_curve"] or vm["has_flat_15_jp"]:
        issues.append(f"jp_scaling_bad(curve={vm['has_prog_curve']},flat15={vm['has_flat_15_jp']})")
    if vm["has_wrong_hydra"] or not vm["has_vael_species"]:
        issues.append("wrong_vael_species")
    if vm["has_double_grant"]:
        issues.append("double_guardian_grant")
    if not vm["has_vael_xp"] or not vm["has_vael_dust"]:
        issues.append(f"missing_vael_xp_or_dust(xp={vm['has_vael_xp']},dust={vm['has_vael_dust']})")
    py_res = (
        TestResult.passed("Vael-Mora Combat, Guardians & Arena wire CastRules, 24+ VFX, LevelGap, scaled JP, vaelmora_boss_vael & XP/Dust", vm)
        if not issues
        else ctx.progressive_fail("FAIL_UNTIL_M5", "Vael-Mora static combat/boss wiring issues: " + ", ".join(issues), vm)
    )
    return ctx.combine_results(
        [("csharp_vaelmora", cs_res), ("static_vaelmora", py_res)],
        "Vael-Mora 24+ VFX, Casting Time, LevelGap, scaled JP & boss_ampulheta_vael wiring verified",
    )


def _t3_pw_10(ctx: RunContext) -> TestResult:
    p = ctx.static.audit_phase3_to_6_combat_and_world()
    a = ctx.static.audit_weapon_and_cast_presentation()
    p36_issues: List[str] = []
    if not p["host_exists"]:
        p36_issues.append("IWorldCombatHost.cs missing")
    if not p["svc_exists"]:
        p36_issues.append("UnifiedWorldCombatService.cs missing")
    if p["missing_host_chapters"]:
        p36_issues.append(f"missing_host={p['missing_host_chapters']}")
    if p["missing_service_chapters"]:
        p36_issues.append(f"missing_service={p['missing_service_chapters']}")
    if p["missing_parity_symbols"]:
        p36_issues.append(f"missing_parity={p['missing_parity_symbols']}")
    cyl_bad = {k: v for k, v in p["cylinder_telegraphs"].items() if v > 0}
    if cyl_bad:
        p36_issues.append(f"cylinder_telegraphs={cyl_bad}")
    p36_res = (
        TestResult.passed("IWorldCombatHost & UnifiedWorldCombatService wire all 11 parity symbols & 0 cylinder telegraphs across Phases 3-6", p)
        if not p36_issues
        else ctx.progressive_fail("FAIL_UNTIL_M6", "; ".join(p36_issues), p)
    )

    cast_vfx_issues: List[str] = []
    if not a["cast_hud_exists"]:
        cast_vfx_issues.append("PlayerCastBarHud.cs missing")
    if a["aether_primitive_refs"] > 0:
        cast_vfx_issues.append(f"AetherMagicArtEffect3DController_PrimitiveType_refs={a['aether_primitive_refs']}")
    cast_vfx_res = (
        TestResult.passed("PlayerCastBarHud present & 0 PrimitiveType spawns in AetherMagicArtEffect3DController*", {"cast_hud": a["cast_hud_exists"], "prims": a["aether_primitive_refs"]})
        if not cast_vfx_issues
        else ctx.progressive_fail("FAIL_UNTIL_M3", "; ".join(cast_vfx_issues), {"issues": cast_vfx_issues})
    )
    return ctx.combine_results(
        [("phase3_6_combat", p36_res), ("cast_hud_and_vfx", cast_vfx_res)],
        "Phases 3-6 unified combat parity, PlayerCastBarHud, 0 cylinder telegraphs & 0 PrimitiveType VFX verified",
    )


def _t3_pw_11(ctx: RunContext) -> TestResult:
    cs_res = ctx.get_csharp_result("T3-PW-11")
    p = ctx.static.audit_phase3_to_6_combat_and_world()
    svc_code = ctx.static.read_code_stripped("Game/Assets/Scripts/Presentation/Combat/UnifiedWorldCombatService.cs") or ""
    combat_files = [
        ("FerrumIX", "Game/Assets/Scripts/Presentation/FerrumIX/FerrumIXRuntimeController.Combat.cs"),
        ("NoZero", "Game/Assets/Scripts/Presentation/NoZero/NoZeroRuntimeController.Combat.cs"),
        ("MiragemDeVidro", "Game/Assets/Scripts/Presentation/MiragemDeVidro/MiragemRuntimeController.Combat.cs"),
        ("SelvaVyr", "Game/Assets/Scripts/Presentation/SelvaVyr/SelvaVyrRuntimeController.Combat.cs"),
    ]
    missing_lg: List[str] = []
    missing_dust: List[str] = []
    for lbl, rel in combat_files:
        cc = (ctx.static.read_code_stripped(rel) or "") + "\n" + svc_code
        if "LevelGapRewardPolicy" not in cc:
            missing_lg.append(lbl)
        if "CrystalDust" not in cc:
            missing_dust.append(lbl)

    st_issues: List[str] = []
    if p["missing_curve_chapters"]:
        st_issues.append(f"missing_curve={p['missing_curve_chapters']}")
    if p["spillover_bugs"]:
        st_issues.append(f"spillover_bugs={p['spillover_bugs']}")
    if missing_lg:
        st_issues.append(f"missing_LevelGap={missing_lg}")
    if missing_dust:
        st_issues.append(f"missing_CrystalDust={missing_dust}")
    py_ev = {"missing_curve": p["missing_curve_chapters"], "spillover": p["spillover_bugs"], "missing_lg": missing_lg, "missing_dust": missing_dust}
    py_res = (
        TestResult.passed("All 4 Phase 3-6 Combat controllers wire ProgressionBalanceCurve, LevelGapRewardPolicy, CrystalDust & 0 JP spillover bugs", py_ev)
        if not st_issues
        else ctx.progressive_fail("FAIL_UNTIL_M6", "; ".join(st_issues), py_ev)
    )
    return ctx.combine_results(
        [("csharp_economy", cs_res), ("static_phase3_6", py_res)],
        "Phase 3-6 economy curve, LevelGap, CrystalDust, Miragem bridge & 0 JP spillover verified",
    )


def _t3_pw_12(ctx: RunContext) -> TestResult:
    cs_res = ctx.get_csharp_result("T3-PW-12")
    dir_code = ctx.static.read_code_stripped("Game/Assets/Scripts/Presentation/Dream/DreamWorldDirector.cs") or ""
    ms_code = ctx.static.read_code_stripped("Game/Assets/Scripts/Presentation/MotherShipInteriorRuntimeController.cs") or ""
    sh = ctx.static.audit_space_and_hubs()

    wake_sets_pending = "PendingDreamReturn" in dir_code and "DreamWorldState.End" in dir_code
    ms_consumes_pending = "TryConsumeMotherShipDreamReturn" in ms_code and "PendingDreamReturn" in ms_code
    beam_clears = bool(sh["dream_clears_ticket"])
    ev = {"wake_sets_pending": wake_sets_pending, "ms_consumes_pending": ms_consumes_pending, "beam_clears_ticket": beam_clears}
    py_res = (
        TestResult.passed("DreamWorldDirector.Wake, MotherShip Deck-3 return & Beam-to-Ship ticket-clear all wired cleanly", ev)
        if wake_sets_pending and ms_consumes_pending and beam_clears
        else ctx.progressive_fail("FAIL_UNTIL_M4", f"Dream <-> MotherShip deck routing incomplete: {ev}", ev)
    )
    return ctx.combine_results(
        [("csharp_dream_state", cs_res), ("static_dream_mothership", py_res)],
        "Dream World Deck-3 Wake vs Deck-1 Beam-to-Ship routing verified across Core & Presentation",
    )


def _t3_pw_13(ctx: RunContext) -> TestResult:
    entry_rel = "Game/Assets/Scripts/Presentation/SpaceFlightWorld3DController.EnemyGuardsAndPlanetEntry.cs"
    body = ctx.static.extract_method_body(entry_rel, r"\bbool\s+IsMappedPlanetOpenNow\s*\(") or ""
    nocomment = _strip_comments_keep_strings(body)
    if not nocomment:
        return ctx.progressive_fail("FAIL_UNTIL_M4", "IsMappedPlanetOpenNow method not found")

    required_links = [
        ("Ch1->VaelMora", ("Chapter01Completed", "Phase1Completed", "VaelMoraFeatureRules"), ("planet_vael_mora", "VaelMora")),
        ("Ch2->FerrumIX", ("Chapter02Completed", "VaelDefeated"), ("planet_ferrum", "FerrumIX")),
        ("Ch3->NoZero", ("Chapter03Completed", "KargosDefeated"), ("planet_cristal", "NoZero")),
        ("Ch4->Miragem", ("Chapter04Completed", "SentinelBossDefeated"), ("planet_duna", "Miragem")),
        ("Ch5->SelvaVyr", ("Chapter05Completed", "ParasiteBossDefeated"), ("planet_vyr", "SelvaVyr")),
    ]
    missing: List[str] = []
    for lbl, flag_toks, planet_toks in required_links:
        has_flag = any(t in nocomment for t in flag_toks)
        has_planet = any(t in nocomment for t in planet_toks)
        if not (has_flag and has_planet):
            missing.append(f"{lbl}(flag={has_flag},planet={has_planet})")

    ev = {"missing_chapter_planet_gates": missing}
    if missing:
        return ctx.progressive_fail("FAIL_UNTIL_M4", f"SpaceFlight planet landing gates missing chapter progression links: {missing}", ev)
    return TestResult.passed("SpaceFlight IsMappedPlanetOpenNow links Chapters 1..5 completion flags to Phases 2..6 planets", ev)


def _t3_pw_14(ctx: RunContext) -> TestResult:
    save_audit = ctx.static.audit_save_repository_persistence()
    session_code = ctx.static.read_code_stripped("Game/Assets/Scripts/Backend/GameSession.cs") or ""
    save_code = ctx.static.read_code_stripped("Game/Assets/Scripts/Backend/SaveRepository.cs") or ""
    p36_files = (
        ctx.static.glob_rel("Game/Assets/Scripts/Presentation/FerrumIX/*.cs")
        + ctx.static.glob_rel("Game/Assets/Scripts/Presentation/NoZero/*.cs")
        + ctx.static.glob_rel("Game/Assets/Scripts/Presentation/MiragemDeVidro/*.cs")
        + ctx.static.glob_rel("Game/Assets/Scripts/Presentation/SelvaVyr/*.cs")
    )
    p36_code = "\n".join(ctx.static.read_code_stripped(f) or "" for f in p36_files)

    has_enigma_session = "PhaseEnigmaSolvedFlags" in session_code
    has_enigma_save = "PhaseEnigmaSolvedFlags" in save_code
    contract6_collections = (
        "ColonizedExplorationPlanetIds",
        "CompletedAureaNexoContractIds",
        "PhaseEnigmaSolvedFlags",
    )
    has_null_defaults, unsafe_collections = _check_save_collection_null_safety(save_code, contract6_collections)
    p36_wires_enigma = "PhaseEnigmaSolvedFlags" in p36_code or "Enigma" in p36_code

    issues: List[str] = []
    if save_audit["missing_in_session"]:
        issues.append(f"missing_session={save_audit['missing_in_session']}")
    if save_audit["missing_in_save"]:
        issues.append(f"missing_save={save_audit['missing_in_save']}")
    if not has_enigma_session or not has_enigma_save:
        issues.append(f"PhaseEnigmaSolvedFlags(session={has_enigma_session},save={has_enigma_save})")
    if save_audit["aurea_static_contracts"]:
        issues.append("aurea_static_contract_leak")
    if not save_audit["space_uses_session_colonized"]:
        issues.append("space_does_not_use_session_ColonizedExplorationPlanetIds")
    if not has_null_defaults:
        issues.append(f"save_missing_null_safe_list_defaults({unsafe_collections})")

    ev = {
        "save_audit": save_audit,
        "has_enigma_session": has_enigma_session,
        "has_enigma_save": has_enigma_save,
        "has_null_defaults": has_null_defaults,
        "unsafe_collections": unsafe_collections,
        "p36_wires_enigma": p36_wires_enigma,
        "issues": issues,
    }
    if issues:
        return ctx.progressive_fail("FAIL_UNTIL_M6", "Cross-mode Save Persistence Contract #6 incomplete: " + "; ".join(issues), ev)
    return TestResult.passed("All 5 Contract #6 persistence fields wired across Space, Aurea Nexo, Phases 3-6, GameSession & SaveRepository", ev)


def _t3_pw_15(ctx: RunContext) -> TestResult:
    vg = ctx.static.audit_visual_guard_coverage()
    routes = ctx.static.audit_bootstrap_routes()
    build = ctx.meta.parse_editor_build_settings()

    hub_groups = ("AureaNexo", "Hangar", "DreamWorld", "TerraNova")
    covered_set = set(vg["covered"])
    missing_vg = [g for g in hub_groups if g not in covered_set]
    vg_res = (
        TestResult.passed("VisualGuard runtime verified across AureaNexo, Hangar, DreamWorld & TerraNova")
        if not missing_vg
        else ctx.progressive_fail("FAIL_UNTIL_M4", f"Hub/Side-Mode scenes missing InteractableVisualGuard: {missing_vg}", {"missing": missing_vg})
    )

    rt_ok = bool(routes.get("found_method") and routes.get("routes_aurea_nexo") and routes.get("routes_hangar"))
    rt_res = (
        TestResult.passed("GameBootstrapController routes Scene_AureaNexo & Scene_Hangar_360")
        if rt_ok
        else ctx.progressive_fail("FAIL_UNTIL_M1", f"Bootstrap routing missing hub scenes: {routes}", routes)
    )

    enabled_names = {Path(e["repo_rel"]).stem for e in build if e["enabled"] and e["exists"] and e["size_bytes"] > 4096}
    req_hub_scenes = ("Scene_MotherShip_Base", "Scene_AureaNexo", "Scene_DreamWorld", "Scene_Hangar_360")
    missing_scenes = [s for s in req_hub_scenes if s not in enabled_names]
    build_res = (
        TestResult.passed("All hub/side-mode scenes enabled & valid in EditorBuildSettings")
        if not missing_scenes
        else TestResult.failed(f"Hub scenes missing/disabled in EditorBuildSettings: {missing_scenes}")
    )

    return ctx.combine_results(
        [("visual_guard", vg_res), ("bootstrap_routes", rt_res), ("build_scenes", build_res)],
        "Hub & side-mode scenes verified across VisualGuard, Bootstrap routing & EditorBuildSettings",
    )


def _t3_pw_16(ctx: RunContext) -> TestResult:
    err = _ensure_blender_ok(ctx)
    if err:
        return err

    vg = ctx.static.audit_visual_guard_coverage()
    vm = ctx.static.audit_vaelmora_world_and_combat()
    p36 = ctx.static.audit_phase3_to_6_combat_and_world()

    # (1) VisualGuard coverage & clamps on VaelMora + Phases 3-6
    target_vg = ("VaelMora", "FerrumIX", "NoZero", "MiragemDeVidro", "SelvaVyr")
    covered_set = set(vg["covered"])
    miss_vg = [g for g in target_vg if g not in covered_set]
    vg_res = (
        TestResult.passed("VisualGuard runtime & <=23.5f clamps clean across VaelMora & Phases 3-6")
        if not miss_vg and not vg["clamp_violations"]
        else ctx.progressive_fail("FAIL_UNTIL_M6", f"VisualGuard/clamps failed: missing={miss_vg}, clamp_viols={vg['clamp_violations']}")
    )

    # (2) Vael-Mora AAA assets + 0 Sage Capsule + <40 Prim + IWorldInteractable
    vm_issues: List[str] = []
    if vm["missing_assets"]:
        vm_issues.append(f"missing_assets={len(vm['missing_assets'])}")
    if vm["sage_capsule"]:
        vm_issues.append("sage_capsule_still_primitive")
    if vm["prim_calls"] >= 40:
        vm_issues.append(f"prim_calls={vm['prim_calls']}(>=40)")
    if not vm["has_iworld_interactable"]:
        vm_issues.append("missing_IWorldInteractable")
    vm_res = (
        TestResult.passed("Vael-Mora 13 assets, 0 Sage Capsule, <40 Prim() & IWorldInteractable verified")
        if not vm_issues
        else ctx.progressive_fail("FAIL_UNTIL_M5", "Vael-Mora AAA issues: " + ", ".join(vm_issues), vm)
    )

    # (3) Phases 3-6 WorldBuilders 0 primitives + PBR loaders + Blender >=18 rigged animated actors
    actors = _list_phase3_to_6_actor_fbxs(ctx)
    unrigged: List[str] = []
    for rel in actors:
        e = ctx.get_blender_entry(rel)
        if not e or not e.get("exists") or not e.get("import_ok"):
            unrigged.append(f"{Path(rel).stem}:import_failed")
            continue
        if (
            int(e.get("armature_count", 0)) < 1
            or int(e.get("bone_count", 0)) <= 0
            or int(e.get("action_count", 0)) < 1
            or float(e.get("action_frame_span", 0.0)) < 5.0
            or not e.get("action_has_motion", False)
        ):
            unrigged.append(Path(rel).stem)

    prim_total = sum(p36["worldbuilder_primitives"].values())
    p36_issues: List[str] = []
    if prim_total > 0:
        p36_issues.append(f"worldbuilder_primitives={prim_total}")
    if p36["missing_pbr_loaders"]:
        p36_issues.append(f"missing_pbr={p36['missing_pbr_loaders']}")
    if len(actors) < 18 or unrigged:
        p36_issues.append(f"unrigged_actors={len(unrigged)}/{len(actors)}")
    p36_res = (
        TestResult.passed(f"Phases 3-6 0 WorldBuilder primitives, PBR loaders & all {len(actors)} Blender actors rigged/animated")
        if not p36_issues
        else ctx.progressive_fail("FAIL_UNTIL_M6", "Phases 3-6 AAA/rig issues: " + "; ".join(p36_issues), {"unrigged_sample": unrigged[:10]})
    )

    return ctx.combine_results(
        [("visual_guard", vg_res), ("vaelmora_aaa", vm_res), ("phase3_6_aaa_rigs", p36_res)],
        "VisualGuard, Vael-Mora AAA assets & Phases 3-6 PBR worlds + rigged actors verified together",
    )


def _t3_pw_17(ctx: RunContext) -> TestResult:
    cs_res = ctx.get_csharp_result("T3-PW-17")
    sh = ctx.static.audit_space_and_hubs()
    space_files = ctx.static.glob_rel("Game/Assets/Scripts/Presentation/SpaceFlightWorld3DController*.cs")
    space_code = "\n".join(ctx.static.read_code_stripped(f) or "" for f in space_files)
    flat_xp_hits = len(re.findall(r"\b(?:55|180)\b(?=[^\n;]{0,40}(?:Xp|XP|Experience|Award))", space_code))
    py_ev = {"space_uses_prog_curve": sh["space_uses_prog_curve"], "flat_xp_hits": flat_xp_hits}
    py_res = (
        TestResult.passed("SpaceFlightWorld3DController scales combat rewards via ProgressionBalanceCurve", py_ev)
        if sh["space_uses_prog_curve"]
        else ctx.progressive_fail("FAIL_UNTIL_M4", "SpaceFlightWorld3DController does not wire ProgressionBalanceCurve for Space XP/SOB scaling", py_ev)
    )
    return ctx.combine_results(
        [("csharp_ships_curve", cs_res), ("static_space_xp", py_res)],
        "72 distinct ship skill icons & ProgressionBalanceCurve Space XP scaling verified together",
    )


def _t3_pw_18(ctx: RunContext) -> TestResult:
    # (1) Meta hygiene (BOM-safe)
    scan = ctx.meta.scan_assets_meta()
    true_malformed = 0
    for item in scan["malformed_metas"]:
        if item.get("reason") == "missing_format_version":
            try:
                txt = ctx.abs_path(item["path"]).read_text(encoding="utf-8-sig", errors="replace")
                if not FORMAT_V2_RE.search(txt):
                    true_malformed += 1
            except OSError:
                true_malformed += 1
        else:
            true_malformed += 1
    meta_ok = (
        not scan["collisions"]
        and not scan["missing_file_metas"]
        and not scan["missing_dir_metas"]
        and not scan["orphan_metas"]
        and true_malformed == 0
    )
    meta_res = (
        TestResult.passed(f"Meta clean ({scan['total_meta_files']} files, 0 collisions/missing/orphans/malformed)")
        if meta_ok
        else ctx.progressive_fail("FAIL_UNTIL_M1", f"Meta dirty: cols={len(scan['collisions'])}, miss={len(scan['missing_file_metas'])+len(scan['missing_dir_metas'])}, orph={len(scan['orphan_metas'])}, mal={true_malformed}")
    )

    # (2) Roslyn Core C# 9.0 build (cached)
    build = ctx.csharp.ensure_core_built()
    asm = ctx.static.validate_asmdefs()
    core_asm = asm.get("core_asmdef") or {}
    core_ok = bool(build["ok"] and build["file_count"] >= 260 and core_asm.get("noEngineReferences") and not core_asm.get("references"))
    core_res = (
        TestResult.passed(f"PlanetDiscover.Core ({build['file_count']} files) Roslyn C# 9.0 clean")
        if core_ok
        else TestResult.failed(f"Core build failed (ok={build['ok']}, files={build['file_count']})")
    )

    # (3) 17-rule C# 9.0 syntax scan (REUSE include_harness=True cache key from T1-A14-02!)
    cs9 = ctx.static.scan_all_csharp9(include_harness=True)
    cs9_res = (
        TestResult.passed(f"0 C# 10+ syntax violations across {cs9['files_scanned']} files")
        if cs9["files_scanned"] >= 1250 and not cs9["violations"]
        else TestResult.failed(f"C# 9.0 violations={len(cs9['violations'])} across {cs9['files_scanned']} files")
    )

    # (4) Pure-Core EditMode (shared ctx.editmode_result)
    em = ctx.editmode_result if ctx.editmode_result is not None else ctx.csharp.run_pure_core_editmode()
    if not em.get("compile_ok") or em.get("compile_errors"):
        em_res = TestResult.errored(f"Pure-Core EditMode compile/runner error: {em.get('compile_errors', [])[:3]}")
    elif em["file_count"] >= 33 and em["total"] >= 241 and em["failed"] == 0:
        em_res = TestResult.passed(f"Pure-Core EditMode 100% PASS ({em['passed']}/{em['total']})")
    else:
        em_res = TestResult.failed(f"Pure-Core EditMode {em['passed']}/{em['total']} passed, {em['failed']} failed")

    # (5) Server node --test (cached)
    nd = ctx.node.run_node_tests(test_files=None)
    if nd["exit_code"] == -1:
        nd_res = TestResult.errored(f"Node test error: {nd['stderr']}")
    elif nd["ok"] and nd["passed"] >= 61 and nd["failed"] == 0:
        nd_res = TestResult.passed(f"Server node --test 100% PASS ({nd['passed']}/{nd['tests']})")
    else:
        nd_res = TestResult.failed(f"Server node --test failed: {nd['passed']}/{nd['tests']}, failed={nd['failed']}")

    # (6) GUIA_DA_BIBLIOTECA.md all 14 deliverable groups
    guia = ctx.static.load_guia_biblioteca()
    chk = guia.check_deliverables(GUIA_14_GROUPS)
    guia_res = (
        TestResult.passed("GUIA_DA_BIBLIOTECA.md 14/14 deliverable groups synced")
        if chk["all_present"]
        else ctx.progressive_fail("FAIL_UNTIL_M6", f"GUIA missing {len(chk['missing'])}/14 groups: {chk['missing']}")
    )

    return ctx.combine_results(
        [
            ("meta_hygiene", meta_res),
            ("core_build", core_res),
            ("csharp9_syntax", cs9_res),
            ("pure_core_editmode", em_res),
            ("node_server", nd_res),
            ("guia_sync", guia_res),
        ],
        "Unified 6-Engine CI Readiness Gate PASSED 100%",
    )


# =============================================================================
# Registration Entry Point (18 Tier 3 Pairwise Tests: T3-PW-01 .. T3-PW-18)
# =============================================================================


def register(registry: SuiteRegistry) -> None:
    specs: List[TestSpec] = [
        TestSpec("T3-PW-01", 3, "A01+A02", ["F02", "F01"], "python_meta+blender_batch+python_static", "Base Equipment 55 FBXs BOM-Safe Unique .meta x Multi-Slot PBR x EquipmentPbrMaterialBinder", "FAIL_UNTIL_M1", _t3_pw_01, blender_requests_fn=_blender_req_55_base, requires_blender=True),
        TestSpec("T3-PW-02", 3, "A01+A03", ["F02", "F03"], "python_meta+ffprobe+python_static", "GRUPO & MotherShip Bridge Dual-Video Coexistence, Distinct MD5/GUID & EditMode Tests", "FAIL_UNTIL_M1", _t3_pw_02),
        TestSpec("T3-PW-03", 3, "A01+A10", ["F02", "F14"], "python_meta+csharp_core_e2e+python_static", "Secret Planet Registry x 9 Unique GUIDs (vs planet_1) x Triplanar Shader x SpaceFlight Wiring", "FAIL_UNTIL_M4", _t3_pw_03, csharp_id="T3-PW-03"),
        TestSpec("T3-PW-04", 3, "A05+A06", ["F05", "F06"], "csharp_core_e2e+python_static", "19+ Weapon 3-Hit Combos x 22 Arcana Class M/F Skill Animations & Arbitration Priority", "FAIL_UNTIL_M2", _t3_pw_04, csharp_id="T3-PW-04"),
        TestSpec("T3-PW-05", 3, "A06+A07", ["F07", "F10", "F11"], "csharp_core_e2e+python_meta", "Cast-Time Skill Schools x M/F Unity 6 Humanoid Channel (loop=1) & Release (loop=0) Clips", "FAIL_UNTIL_M2", _t3_pw_05, csharp_id="T3-PW-05"),
        TestSpec("T3-PW-06", 3, "A07+A08", ["F11", "F12"], "csharp_core_e2e+python_static", "8 Physics-Defying Cast Spells x 24+ VFX Archetypes x >=20 3D VFX Meshes x Unique Icons", "FAIL_UNTIL_M3", _t3_pw_06, csharp_id="T3-PW-06"),
        TestSpec("T3-PW-07", 3, "A07+A09", ["F08", "F10"], "csharp_core_e2e+python_static", "Geared Caster Lv.10->70 Stat Preservation (ApplyCurveTo) x DEX/Haste Cast Acceleration", "FAIL_UNTIL_M3", _t3_pw_07, csharp_id="T3-PW-07"),
        TestSpec("T3-PW-08", 3, "A09+A09", ["F08", "F09"], "csharp_core_e2e", "Full Economy Curve x 2-Level Preview Drops x +3 Auto-Enhance Cap x Blacksmith +4..+11 Forge", "FAIL_UNTIL_M3", _t3_pw_08, csharp_id="T3-PW-08"),
        TestSpec("T3-PW-09", 3, "A08+A12", ["F12", "F20"], "python_static+csharp_core_e2e", "Vael-Mora 24+ VFX x Casting Time x LevelGap/Scaled JP x boss_ampulheta_vael Wiring", "FAIL_UNTIL_M5", _t3_pw_09, csharp_id="T3-PW-09"),
        TestSpec("T3-PW-10", 3, "A07+A13", ["F10", "F12", "F21"], "python_static", "Phases 3-6 IWorldCombatHost/UnifiedWorldCombatService Parity x Cast HUD x 0 Primitive VFX/Telegraphs", "FAIL_UNTIL_M6", _t3_pw_10),
        TestSpec("T3-PW-11", 3, "A09+A13", ["F08", "F09", "F21"], "csharp_core_e2e+python_static", "Phases 3-6 Economy Curve x LevelGap x CrystalDust x Miragem Bridge x 0 JP Spillover", "FAIL_UNTIL_M6", _t3_pw_11, csharp_id="T3-PW-11"),
        TestSpec("T3-PW-12", 3, "A10+A11", ["F13", "F17"], "csharp_core_e2e+python_static", "Dream World Deck-3 Wake Ticket vs Deck-1 Beam-to-Ship ForceAwake Ticket Clearing", "FAIL_UNTIL_M4", _t3_pw_12, csharp_id="T3-PW-12"),
        TestSpec("T3-PW-13", 3, "A10+A13", ["F13", "F21"], "python_static", "SpaceFlight IsMappedPlanetOpenNow x Chapters 1..5 Completion Progression Gates", "FAIL_UNTIL_M4", _t3_pw_13),
        TestSpec("T3-PW-14", 3, "A10+A11+A13", ["F13", "F14", "F16", "F23"], "python_static", "Cross-Mode Save Persistence Contract #6 (Space, Aurea Nexo, CosmicMap, SecretPlanet, Enigmas)", "FAIL_UNTIL_M6", _t3_pw_14),
        TestSpec("T3-PW-15", 3, "A04+A11", ["F04", "F15", "F16", "F17"], "python_static+python_meta", "Hub & Side-Mode VisualGuard x Bootstrap Routing (AureaNexo/Hangar) x EditorBuildSettings", "FAIL_UNTIL_M4", _t3_pw_15),
        TestSpec("T3-PW-16", 3, "A04+A12+A13", ["F04", "F19", "F22"], "python_static+blender_batch", "VisualGuard (<=23.5f) x Vael-Mora AAA Assets x Phases 3-6 PBR Worlds & >=18 Rigged Actors", "FAIL_UNTIL_M6", _t3_pw_16, blender_requests_fn=_blender_req_phase3_to_6_actors, requires_blender=True),
        TestSpec("T3-PW-17", 3, "A09+A10", ["F08", "F13"], "csharp_core_e2e+python_static", "72 Distinct Ship Unique Skill Icons x SpaceFlight ProgressionBalanceCurve XP Scaling", "FAIL_UNTIL_M4", _t3_pw_17, csharp_id="T3-PW-17"),
        TestSpec("T3-PW-18", 3, "A01+A14", ["F02", "F24"], "python_meta+csharp_core_e2e+csharp_editmode+node_server+python_static", "Unified 6-Engine CI Readiness Gate (Meta, Core C#9, Syntax, EditMode, Server, GUIA)", "FAIL_UNTIL_M6", _t3_pw_18),
    ]
    for spec in specs:
        registry.add(spec)
