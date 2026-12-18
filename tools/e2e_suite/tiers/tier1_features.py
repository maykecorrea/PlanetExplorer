from __future__ import annotations

import re
from pathlib import Path
from typing import Any, Dict, List, Set, Tuple

from e2e_models import RunContext, SuiteRegistry, TestResult, TestSpec

# =============================================================================
# Helpers
# =============================================================================

EQUIPMENT_DIR_REL = "Game/Assets/Resources/Models/Equipment"
HERO_ANIMS_DIR_REL = "Game/Assets/Resources/Animations/Hero"
VFX_MODELS_DIR_REL = "Game/Assets/Resources/Models/VFX"
VFX_SHADERS_DIR_REL = "Game/Assets/Resources/Shaders/VFX"
ENEMY_SHIPS_DIR_REL = "Game/Assets/Resources/Models/Ships/Enemies"

CANONICAL_MULTI_SLOT_SUFFIXES = ("_ArmorPlate", "_UnderSuit", "_ArmorTrim")


def _strip_blender_num_suffix(name: str) -> str:
    return re.sub(r"\.\d{3}$", "", name or "")


def _list_equipment_inventory(ctx: RunContext) -> Dict[str, List[str]]:
    fbxs = ctx.static.glob_rel(f"{EQUIPMENT_DIR_REL}/*.fbx")
    base_ids: List[str] = []
    male_ids: List[str] = []
    female_ids: List[str] = []
    for rel in fbxs:
        stem = Path(rel).stem
        if stem.endswith("_M"):
            male_ids.append(stem[:-2])
        elif stem.endswith("_F"):
            female_ids.append(stem[:-2])
        else:
            base_ids.append(stem)
    return {
        "all": fbxs,
        "base": sorted(base_ids),
        "male": sorted(male_ids),
        "female": sorted(female_ids),
    }


def _blender_req_55_base(ctx: RunContext) -> List[Dict[str, str]]:
    inv = _list_equipment_inventory(ctx)
    return [{"path": f"{EQUIPMENT_DIR_REL}/{bid}.fbx", "mode": "full"} for bid in inv["base"]]


def _blender_req_55_base_and_m(ctx: RunContext) -> List[Dict[str, str]]:
    inv = _list_equipment_inventory(ctx)
    reqs: List[Dict[str, str]] = []
    for bid in inv["base"]:
        reqs.append({"path": f"{EQUIPMENT_DIR_REL}/{bid}.fbx", "mode": "full"})
        reqs.append({"path": f"{EQUIPMENT_DIR_REL}/{bid}_M.fbx", "mode": "light"})
    return reqs


def _blender_req_rigged_equipment_subset(ctx: RunContext) -> List[Dict[str, str]]:
    inv = _list_equipment_inventory(ctx)
    reqs: List[Dict[str, str]] = []
    # All 40 chestplates (20 _M + 20 _F)
    for bid in inv["base"]:
        if bid.startswith("eq_"):
            reqs.append({"path": f"{EQUIPMENT_DIR_REL}/{bid}_M.fbx", "mode": "weights"})
            reqs.append({"path": f"{EQUIPMENT_DIR_REL}/{bid}_F.fbx", "mode": "weights"})
    # 8 cross-category rigged samples (4 _M + 4 _F)
    samples = [
        "cal_t1_lt_espectro",
        "luv_t2_md_vanguarda",
        "bot_t1_lt_espectro",
        "elm_t1_lt_espectro",
    ]
    for bid in samples:
        for suf in ("_M", "_F"):
            rel = f"{EQUIPMENT_DIR_REL}/{bid}{suf}.fbx"
            if ctx.abs_path(rel).is_file():
                reqs.append({"path": rel, "mode": "weights"})
    return reqs


def _list_authored_weapon_combo_fbxs(ctx: RunContext) -> List[str]:
    all_hero = ctx.static.glob_rel(f"{HERO_ANIMS_DIR_REL}/*.fbx")
    matched: List[str] = []
    for rel in all_hero:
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


def _blender_req_weapon_combos(ctx: RunContext) -> List[Dict[str, str]]:
    return [{"path": rel, "mode": "anim"} for rel in _list_authored_weapon_combo_fbxs(ctx)]


def _list_non_banned_vfx_fbxs(ctx: RunContext) -> List[str]:
    return [
        rel
        for rel in ctx.static.glob_rel(f"{VFX_MODELS_DIR_REL}/*.fbx")
        if Path(rel).stem.lower() != "vfx_vortex_funnel"
    ]


def _blender_req_vfx_meshes(ctx: RunContext) -> List[Dict[str, str]]:
    return [{"path": rel, "mode": "light"} for rel in _list_non_banned_vfx_fbxs(ctx)]


def _blender_req_dream_assets(ctx: RunContext) -> List[Dict[str, str]]:
    fbxs = ctx.static.glob_rel("Game/Assets/Resources/DreamAssets/**/*.fbx")
    return [{"path": rel, "mode": "light"} for rel in fbxs]


def _list_phase3_to_6_actor_fbxs(ctx: RunContext) -> List[str]:
    out: List[str] = []
    for ch in ("FerrumIX", "NoZero", "MiragemDeVidro", "SelvaVyr"):
        for sub in ("Bosses", "Monsters", "NPCs"):
            out.extend(ctx.static.glob_rel(f"Game/Assets/Resources/Models/{ch}/{sub}/*.fbx"))
    return sorted(set(out))


def _blender_req_phase3_to_6_actors(ctx: RunContext) -> List[Dict[str, str]]:
    return [{"path": rel, "mode": "anim"} for rel in _list_phase3_to_6_actor_fbxs(ctx)]


def _ensure_blender_ok(ctx: RunContext) -> TestResult | None:
    if ctx.blender_batch_error:
        return TestResult.errored(f"Blender batch error: {ctx.blender_batch_error}")
    return None


# =============================================================================
# Area A01 — Asset, GUID & .meta Integrity (5 Tests)
# =============================================================================


def _t1_a01_01(ctx: RunContext) -> TestResult:
    scan = ctx.meta.scan_assets_meta()
    cols = scan["collisions"]
    sample = {k: v for k, v in list(cols.items())[:5]}
    ev = {"total_meta_files": scan["total_meta_files"], "unique_guids": scan["unique_guid_count"], "collisions": len(cols), "sample": sample}
    if cols:
        return ctx.progressive_fail("FAIL_UNTIL_M1", f"Found {len(cols)} GUID collision(s) across Game/Assets/: {sample}", ev)
    return TestResult.passed(f"0 GUID collisions across {scan['total_meta_files']} .meta files ({scan['unique_guid_count']} unique GUIDs)", ev)


def _t1_a01_02(ctx: RunContext) -> TestResult:
    scan = ctx.meta.scan_assets_meta()
    mf = scan["missing_file_metas"]
    md = scan["missing_dir_metas"]
    ev = {
        "missing_file_metas": len(mf),
        "missing_dir_metas": len(md),
        "sample_files": mf[:10],
        "sample_dirs": md[:10],
    }
    if mf or md:
        return ctx.progressive_fail("FAIL_UNTIL_M1", f"Missing .meta files: {len(mf)} asset(s), {len(md)} folder(s)", ev)
    return TestResult.passed(f"0 missing asset or directory .meta files across {scan['total_meta_files']} entries", ev)


def _t1_a01_03(ctx: RunContext) -> TestResult:
    scan = ctx.meta.scan_assets_meta()
    orphans = scan["orphan_metas"]
    ev = {"orphan_metas": len(orphans), "sample": orphans[:10]}
    if orphans:
        return TestResult.failed(f"Found {len(orphans)} orphan .meta file(s): {orphans[:5]}", ev)
    return TestResult.passed(f"0 orphan .meta files across {scan['total_meta_files']} .meta entries", ev)


def _t1_a01_04(ctx: RunContext) -> TestResult:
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
    forbidden_guids = set(preserved.values())
    issues: List[str] = []

    for rel, expected_guid in preserved.items():
        actual = ctx.meta.get_meta_guid(rel)
        if actual != expected_guid:
            issues.append(f"Preserved GUID drift on {rel}: expected {expected_guid}, got {actual}")

    seen_secret: Dict[str, str] = {}
    for rel in secret_assets:
        ok, detail = ctx.meta.has_valid_unique_meta(rel)
        if not ok:
            issues.append(f"{rel}: {detail}")
            continue
        if detail in forbidden_guids:
            issues.append(f"{rel} collides with planet_1 GUID {detail}")
        elif detail in seen_secret:
            issues.append(f"{rel} duplicates SecretPlanet GUID {detail} ({seen_secret[detail]})")
        else:
            seen_secret[detail] = rel

    ev = {"secret_unique_guids": len(seen_secret), "issues": issues}
    if issues:
        return ctx.progressive_fail("FAIL_UNTIL_M1", f"SecretPlanet GUID separation failed ({len(issues)} issue(s)): {issues[:4]}", ev)
    return TestResult.passed("All 9 SecretPlanet assets carry 9 distinct unique GUIDs separate from preserved planet_1 GUIDs", ev)


def _t1_a01_05(ctx: RunContext) -> TestResult:
    bgms = ctx.static.glob_rel("Game/Assets/Resources/Audio/BGM/*.ogg")
    weapons: List[str] = []
    for prefix in ("esc_", "w1m_", "w1r_", "w2m_", "w2r_"):
        weapons.extend(ctx.static.glob_rel(f"Game/Assets/Resources/Models/Weapons/{prefix}*.fbx"))
    weapons = sorted(set(weapons))

    bad: List[str] = []
    for rel in bgms + weapons:
        ok, detail = ctx.meta.has_valid_unique_meta(rel)
        if not ok:
            bad.append(f"{rel}: {detail}")

    ev = {"bgm_count": len(bgms), "weapon_count": len(weapons), "bad_metas": bad[:15]}
    if len(bgms) < 18 or len(weapons) < 39 or bad:
        return ctx.progressive_fail(
            "FAIL_UNTIL_M1",
            f"BGM/Weapon .meta check failed: bgms={len(bgms)} (need >=18), weapons={len(weapons)} (need >=39), bad_metas={len(bad)}",
            ev,
        )
    return TestResult.passed(f"All {len(bgms)} BGM .ogg and {len(weapons)} expanded arsenal weapon .fbx carry valid unique .meta files", ev)


# =============================================================================
# Area A02 — Base Equipment 3D Visual Quality (6 Tests)
# =============================================================================


def _t1_a02_01(ctx: RunContext) -> TestResult:
    inv = _list_equipment_inventory(ctx)
    base_set = set(inv["base"])
    male_set = set(inv["male"])
    female_set = set(inv["female"])
    counts = {
        "eq_": sum(1 for b in base_set if b.startswith("eq_")),
        "cal_": sum(1 for b in base_set if b.startswith("cal_")),
        "luv_": sum(1 for b in base_set if b.startswith("luv_")),
        "bot_": sum(1 for b in base_set if b.startswith("bot_")),
        "elm_": sum(1 for b in base_set if b.startswith("elm_")),
    }
    orphans = sorted((male_set ^ base_set) | (female_set ^ base_set))
    ev = {
        "total_fbx": len(inv["all"]),
        "base": len(base_set),
        "male": len(male_set),
        "female": len(female_set),
        "by_prefix": counts,
        "orphans": orphans[:10],
    }
    ok = (
        len(inv["all"]) == 165
        and len(base_set) == 55
        and len(male_set) == 55
        and len(female_set) == 55
        and counts == {"eq_": 20, "cal_": 9, "luv_": 9, "bot_": 9, "elm_": 8}
        and not orphans
    )
    if not ok:
        return TestResult.failed(f"Equipment triplet inventory mismatch: total={len(inv['all'])}, counts={counts}, orphans={len(orphans)}", ev)
    return TestResult.passed("Complete 165-FBX equipment triplet inventory verified (55 base + 55 _M + 55 _F, 0 orphans)", ev)


def _t1_a02_02(ctx: RunContext) -> TestResult:
    err = _ensure_blender_ok(ctx)
    if err:
        return err
    inv = _list_equipment_inventory(ctx)
    bad: List[str] = []
    for bid in inv["base"]:
        rel = f"{EQUIPMENT_DIR_REL}/{bid}.fbx"
        e = ctx.get_blender_entry(rel)
        if not e or not e.get("import_ok"):
            bad.append(f"{bid}:import_failed")
            continue
        sz = e.get("bbox_size") or [0.0, 0.0, 0.0]
        if (
            e.get("mesh_count", 0) < 1
            or e.get("armature_count", 0) != 0
            or e.get("verts", 0) < 200
            or e.get("faces", 0) < 200
            or e.get("nan_verts", 0) != 0
            or min(sz) <= 0.01
            or max(sz) >= 3.0
        ):
            bad.append(
                f"{bid}(meshes={e.get('mesh_count')},arms={e.get('armature_count')},verts={e.get('verts')},sz={[round(x,3) for x in sz]})"
            )
    ev = {"checked": len(inv["base"]), "bad_count": len(bad), "sample_bad": bad[:10]}
    if bad:
        return TestResult.failed(f"{len(bad)}/{len(inv['base'])} base equipment FBXs failed clean unrigged showcase checks: {bad[:5]}", ev)
    return TestResult.passed(f"All {len(inv['base'])} base equipment FBXs are clean unrigged showcase meshes", ev)


def _t1_a02_03(ctx: RunContext) -> TestResult:
    err = _ensure_blender_ok(ctx)
    if err:
        return err
    inv = _list_equipment_inventory(ctx)
    multi_pbr = 0
    legacy_single: List[str] = []
    for bid in inv["base"]:
        rel = f"{EQUIPMENT_DIR_REL}/{bid}.fbx"
        e = ctx.get_blender_entry(rel)
        if not e or not e.get("import_ok"):
            legacy_single.append(f"{bid}:missing")
            continue
        mats = e.get("materials") or []
        norm_mats = sorted({_strip_blender_num_suffix(m) for m in mats if m})
        has_canonical = any(
            m.endswith(CANONICAL_MULTI_SLOT_SUFFIXES) for m in norm_mats
        )
        is_diadema_gemstones = (bid == "elm_t3_diadema_astral") and len(norm_mats) >= 2
        if len(norm_mats) >= 2 and (has_canonical or is_diadema_gemstones):
            multi_pbr += 1
        else:
            legacy_single.append(f"{bid}({len(norm_mats)}:{norm_mats[:2]})")
    ev = {
        "multi_slot_pbr_count": multi_pbr,
        "total": len(inv["base"]),
        "non_multi_slot_sample": legacy_single[:12],
    }
    if multi_pbr < 50:
        return ctx.progressive_fail(
            "FAIL_UNTIL_M1",
            f"Only {multi_pbr}/{len(inv['base'])} base equipment FBXs carry multi-slot forged PBR materials (need >= 50)",
            ev,
        )
    return TestResult.passed(f"{multi_pbr}/{len(inv['base'])} base equipment FBXs carry multi-slot forged PBR materials", ev)


def _t1_a02_04(ctx: RunContext) -> TestResult:
    err = _ensure_blender_ok(ctx)
    if err:
        return err
    cal = ctx.get_blender_entry(f"{EQUIPMENT_DIR_REL}/cal_t1_lt_espectro.fbx")
    luv = ctx.get_blender_entry(f"{EQUIPMENT_DIR_REL}/luv_t2_md_vanguarda.fbx")
    issues: List[str] = []
    if not cal or not cal.get("import_ok"):
        issues.append("cal_t1_lt_espectro.fbx failed to import")
    else:
        if cal.get("open_edges", 999999) >= 400:
            issues.append(f"cal_t1_lt_espectro open_edges={cal.get('open_edges')} (need < 400)")
        if cal.get("material_count", 0) < 2:
            issues.append(f"cal_t1_lt_espectro material_count={cal.get('material_count')} (need >= 2)")

    if not luv or not luv.get("import_ok"):
        issues.append("luv_t2_md_vanguarda.fbx failed to import")
    else:
        verts = luv.get("verts", 0)
        span_x = float(luv.get("span_x", 0.0))
        sym = float(luv.get("sym_ratio", 0.0))
        gap = float(luv.get("center_gap_ratio", 1.0))
        if verts < 6500:
            issues.append(f"luv_t2_md_vanguarda verts={verts} (need >= 6500)")
        if not (0.42 <= span_x < 1.20):
            issues.append(f"luv_t2_md_vanguarda span_x={span_x:.3f}m (need [0.42, 1.20))")
        if sym < 0.95:
            issues.append(f"luv_t2_md_vanguarda sym_ratio={sym:.4f} (need >= 0.95)")
        if gap > 0.03:
            issues.append(f"luv_t2_md_vanguarda center_gap_ratio={gap:.4f} (need <= 0.03)")

    ev = {
        "cal_t1_lt_espectro": {
            "open_edges": cal.get("open_edges") if cal else None,
            "material_count": cal.get("material_count") if cal else None,
        },
        "luv_t2_md_vanguarda": {
            "verts": luv.get("verts") if luv else None,
            "span_x": luv.get("span_x") if luv else None,
            "sym_ratio": luv.get("sym_ratio") if luv else None,
            "center_gap_ratio": luv.get("center_gap_ratio") if luv else None,
        },
        "issues": issues,
    }
    if issues:
        return ctx.progressive_fail("FAIL_UNTIL_M1", "Severe base equipment geometry defects remain: " + "; ".join(issues), ev)
    return TestResult.passed("cal_t1_lt_espectro (watertight multi-slot) and luv_t2_md_vanguarda (paired L/R gloves) verified clean", ev)


def _t1_a02_05(ctx: RunContext) -> TestResult:
    err = _ensure_blender_ok(ctx)
    if err:
        return err
    inv = _list_equipment_inventory(ctx)
    mismatches: List[str] = []
    legacy_cube_single_mat = 0

    for bid in inv["base"]:
        b = ctx.get_blender_entry(f"{EQUIPMENT_DIR_REL}/{bid}.fbx")
        m = ctx.get_blender_entry(f"{EQUIPMENT_DIR_REL}/{bid}_M.fbx")
        if not b or not b.get("import_ok") or not m or not m.get("import_ok"):
            mismatches.append(f"{bid}:import_missing")
            continue
        bx, by, bz = [float(v) for v in b["bbox_size"]]
        mx, my, mz = [float(v) for v in m["bbox_size"]]
        max_b = max(bx, by, bz, 1e-6)
        max_m = max(mx, my, mz, 1e-6)

        if abs(max_b - 0.72) < 0.002 and b.get("material_count", 0) == 1 and m.get("material_count", 0) >= 2:
            legacy_cube_single_mat += 1

        if bid.startswith(("eq_", "cal_")):
            if not (bz >= bx * 0.98 and bz > by * 1.10 and by < bx and by < bz):
                mismatches.append(f"{bid}:bad_upright_axes({bx:.3f},{by:.3f},{bz:.3f})")
                continue
            rx_b, ry_b = bx / max(bz, 1e-6), by / max(bz, 1e-6)
            rx_m, ry_m = mx / max(mz, 1e-6), my / max(mz, 1e-6)
            if abs(rx_b - rx_m) / max(rx_m, 1e-6) > 0.25 or abs(ry_b - ry_m) / max(ry_m, 1e-6) > 0.25:
                mismatches.append(f"{bid}:aspect_drift(base={rx_b:.2f}/{ry_b:.2f} vs _M={rx_m:.2f}/{ry_m:.2f})")
        elif bid.startswith("elm_"):
            b_norm = [bx / max_b, by / max_b, bz / max_b]
            m_norm = [mx / max_m, my / max_m, mz / max_m]
            max_diff = max(abs(b_norm[i] - m_norm[i]) for i in range(3))
            if max_diff > 0.20:
                mismatches.append(f"{bid}:helmet_proportion_diff={max_diff:.2f}")
        elif bid.startswith("bot_"):
            sym = float(b.get("sym_ratio", 0.0))
            gap = float(b.get("center_gap_ratio", 1.0))
            if not (bx > by * 0.95 and bx > bz * 0.95 and sym >= 0.95 and gap <= 0.05):
                mismatches.append(f"{bid}:boot_orient_or_pair(sz={[round(v,3) for v in (bx,by,bz)]},sym={sym:.3f},gap={gap:.3f})")
        elif bid.startswith("luv_"):
            sym = float(b.get("sym_ratio", 0.0))
            gap = float(b.get("center_gap_ratio", 1.0))
            if not (0.22 <= bx <= 1.20 and sym >= 0.95 and gap <= 0.04 and by <= bx * 0.90 and bz <= bx * 1.05):
                mismatches.append(f"{bid}:glove_orient_or_pair(sz={[round(v,3) for v in (bx,by,bz)]},sym={sym:.3f},gap={gap:.3f})")

    ev = {
        "checked": len(inv["base"]),
        "mismatch_count": len(mismatches),
        "legacy_072_single_mat_count": legacy_cube_single_mat,
        "sample_mismatches": mismatches[:12],
    }
    if mismatches or legacy_cube_single_mat > 0:
        return ctx.progressive_fail(
            "FAIL_UNTIL_M1",
            f"Base vs _M orientation/proportion alignment failed on {len(mismatches)}/55 pieces (legacy_0.72_single_mat={legacy_cube_single_mat}): {mismatches[:5]}",
            ev,
        )
    return TestResult.passed("All 55 base equipment FBXs match canonical upright orientation & scale-invariant proportions of _M", ev)


def _t1_a02_06(ctx: RunContext) -> TestResult:
    err = _ensure_blender_ok(ctx)
    if err:
        return err
    reqs = _blender_req_rigged_equipment_subset(ctx)
    required_chest = {"Spine2", "LeftArm", "RightArm"}
    forbidden_chest = {"Head", "Neck", "LeftForeArm", "RightForeArm"}
    issues: List[str] = []

    for item in reqs:
        rel = item["path"]
        stem = Path(rel).stem
        e = ctx.get_blender_entry(rel)
        if not e or not e.get("import_ok"):
            issues.append(f"{stem}:import_failed")
            continue
        if e.get("armature_count", 0) < 1 or e.get("bone_count", 0) < 50:
            issues.append(f"{stem}:bad_armature(arms={e.get('armature_count')},bones={e.get('bone_count')})")
            continue
        canon = set(e.get("canonical_weighted_groups") or [])
        if stem.startswith("eq_"):
            missing = sorted(required_chest - canon)
            leaked = sorted(forbidden_chest & canon)
            if missing or leaked:
                issues.append(f"{stem}:missing={missing},leaked={leaked}")

    ev = {"rigged_inspected": len(reqs), "issues": issues[:15]}
    if issues:
        return TestResult.failed(f"{len(issues)} rigged equipment armature/weight issue(s): {issues[:5]}", ev)
    return TestResult.passed(f"All {len(reqs)} inspected _M/_F rigged equipment FBXs preserve 50+ bone Mixamo armature and clean chestplate weights", ev)


# =============================================================================
# Area A03 — GRUPO Tab Video & Media Pipeline (5 Tests)
# =============================================================================


def _t1_a03_01(ctx: RunContext) -> TestResult:
    rel = "Game/Assets/StreamingAssets/Videos/party_formation_bg.mp4"
    p = ctx.abs_path(rel)
    if not p.is_file():
        return ctx.progressive_fail("FAIL_UNTIL_M1", f"Missing GRUPO video file: {rel}", {"exists": False})
    size = p.stat().st_size
    ok_meta, detail = ctx.meta.has_valid_unique_meta(rel)
    meta_info = ctx.meta.get_meta_info(rel) or {}
    importer = meta_info.get("importer")
    ev = {"size_bytes": size, "meta_ok": ok_meta, "meta_detail": detail, "importer": importer}
    if size <= 100_000 or not ok_meta or importer != "DefaultImporter":
        return ctx.progressive_fail(
            "FAIL_UNTIL_M1",
            f"GRUPO video invalid: size={size}B, meta_ok={ok_meta} ({detail}), importer={importer} (expected DefaultImporter)",
            ev,
        )
    return TestResult.passed(f"party_formation_bg.mp4 installed ({size:,} B) with unique valid DefaultImporter .meta ({detail})", ev)


def _t1_a03_02(ctx: RunContext) -> TestResult:
    rel = "Game/Assets/StreamingAssets/Videos/party_formation_bg.mp4"
    pr = ctx.media.ffprobe_file(rel)
    if not pr["ok"] or not pr["video"]:
        return ctx.progressive_fail("FAIL_UNTIL_M1", f"ffprobe failed on {rel}: {pr.get('error')}", pr)
    v = pr["video"]
    ar = float(v["aspect_ratio"])
    dur = float(pr["duration"] or v["duration"] or 0.0)
    ok = (
        v["codec_name"] == "h264"
        and v["pix_fmt"] == "yuv420p"
        and v["width"] >= 1280
        and v["height"] >= 720
        and abs(ar - (16.0 / 9.0)) <= 0.02
        and dur >= 2.0
        and v["nb_frames"] >= 48
    )
    ev = {"video": v, "duration": dur, "file_size": pr["file_size"]}
    if not ok:
        return ctx.progressive_fail("FAIL_UNTIL_M1", f"GRUPO video media spec out of bounds: {v}", ev)
    return TestResult.passed(
        f"party_formation_bg.mp4 valid H.264 yuv420p {v['width']}x{v['height']} ({dur:.2f}s, {v['nb_frames']} frames)",
        ev,
    )


def _t1_a03_03(ctx: RunContext) -> TestResult:
    rel = "Game/Assets/StreamingAssets/Videos/mothership_bridge_space_bg.mp4"
    ok_meta, meta_detail = ctx.meta.has_valid_unique_meta(rel)
    pr = ctx.media.ffprobe_file(rel)
    v = pr.get("video") or {}
    ok = (
        pr["ok"]
        and pr["file_size"] > 100_000
        and ok_meta
        and v.get("codec_name") == "h264"
        and v.get("pix_fmt") == "yuv420p"
    )
    ev = {"file_size": pr["file_size"], "meta_ok": ok_meta, "video": v}
    if not ok:
        return TestResult.failed(f"MotherShip bridge video degraded or missing: size={pr['file_size']}, meta={meta_detail}, video={v}", ev)
    return TestResult.passed(
        f"mothership_bridge_space_bg.mp4 intact ({pr['file_size']:,} B, {v.get('width')}x{v.get('height')} h264/yuv420p)",
        ev,
    )


def _t1_a03_04(ctx: RunContext) -> TestResult:
    rel = "Game/Assets/Scripts/Presentation/UI/PartyFormation3DStage.cs"
    raw = ctx.static.read_text(rel) or ""
    if not raw:
        return TestResult.failed(f"Missing {rel}")
    m_arr = re.search(r"CustomBackdropVideoRelativePaths\s*=\s*\{([^}]+)\}", raw, flags=re.DOTALL)
    paths = re.findall(r'"([^"]+)"', m_arr.group(1)) if m_arr else []
    first_is_party = len(paths) > 0 and paths[0] == "Videos/party_formation_bg.mp4"
    has_mute = "VideoAudioOutputMode.None" in raw
    checks_custom_first = bool(
        re.search(
            r"ResolveExistingBackdropVideoFullPath[\s\S]{0,1200}CustomBackdropVideoRelativePaths[\s\S]{0,1200}PrimaryBackdropVideoRelativePath",
            raw,
        )
    )
    ev = {"custom_paths": paths, "has_mute": has_mute, "checks_custom_first": checks_custom_first}
    if not (first_is_party and has_mute and checks_custom_first):
        return TestResult.failed(f"PartyFormation3DStage override/mute contract broken: {ev}", ev)
    return TestResult.passed("PartyFormation3DStage prioritizes Videos/party_formation_bg.mp4 first and enforces VideoAudioOutputMode.None", ev)


def _t1_a03_05(ctx: RunContext) -> TestResult:
    rel = "Game/Assets/StreamingAssets/Videos/party_formation_bg.mp4"
    luma = ctx.media.probe_mp4_frames_luminance(rel)
    fast = ctx.media.check_mp4_faststart(rel)
    ev = {"luminance": luma, "faststart": fast}
    if not luma["ok"] or not fast["ok"]:
        return ctx.progressive_fail("FAIL_UNTIL_M1", f"Video luminance/faststart probe failed: luma={luma.get('error')}, fast={fast}", ev)
    if luma["min_mean"] <= 5.0 or luma["max_motion_delta"] <= 0.5 or not fast["is_faststart"]:
        return ctx.progressive_fail(
            "FAIL_UNTIL_M1",
            f"Video quality gate failed: min_mean={luma['min_mean']} (>5), motion_delta={luma['max_motion_delta']} (>0.5), faststart={fast['is_faststart']}",
            ev,
        )
    return TestResult.passed(
        f"party_formation_bg.mp4 non-blank (means={luma['frame_means']}), animated (delta={luma['max_motion_delta']}), faststart (moov@{fast['moov_offset']} < mdat@{fast['mdat_offset']})",
        ev,
    )


# =============================================================================
# Area A04 — Visual Zero-Bugs, Tutorial Blur & Global VisualGuard (6 Tests)
# =============================================================================


def _t1_a04_01(ctx: RunContext) -> TestResult:
    a = ctx.static.audit_tutorial_blur_and_overlays()
    if not a["tut1_ok"]:
        return ctx.progressive_fail("FAIL_UNTIL_M1", "TUT-1: UI_TutorialSpotlightBlur.shader forces opaque alpha when _HasSourceTex=1", a)
    return TestResult.passed("TUT-1 verified: outsideAlpha preserves _DimColor.a translucency with _HasSourceTex=1", a)


def _t1_a04_02(ctx: RunContext) -> TestResult:
    a = ctx.static.audit_tutorial_blur_and_overlays()
    if not a["tut2_ok"]:
        return ctx.progressive_fail("FAIL_UNTIL_M1", "TUT-2: Missing D3D11/Vulkan UNITY_UV_STARTS_AT_TOP / graphicsUVStartsAtTop Y-flip guard", a)
    return TestResult.passed("TUT-2 verified: Graphics-API UV Y-flip handling active in tutorial spotlight pipeline", a)


def _t1_a04_03(ctx: RunContext) -> TestResult:
    a = ctx.static.audit_tutorial_blur_and_overlays()
    if not a["tut3_tut4_ok"]:
        return ctx.progressive_fail(
            "FAIL_UNTIL_M1",
            f"TUT-3/TUT-4 failed: sync_render_hits={a['sync_render_hits']}, hardcoded_16_9_rt={a['hardcoded_16_9_rt']}, dynamic_rt={a['dynamic_rt']}",
            a,
        )
    return TestResult.passed("TUT-3 & TUT-4 verified: 0 synchronous _captureCam.Render() calls and dynamic viewport-aspect RTs", a)


def _t1_a04_04(ctx: RunContext) -> TestResult:
    a = ctx.static.audit_tutorial_blur_and_overlays()
    if not a["tut5_ok"]:
        return ctx.progressive_fail(
            "FAIL_UNTIL_M1",
            f"TUT-5 failed: partner_has_uitk={a['partner_has_uitk']}, partner_legacy_ugui={a['partner_legacy_ugui']}",
            a,
        )
    return TestResult.passed("TUT-5 verified: PartnerAiTutorialOverlay migrated to UI Toolkit with 0 legacy uGUI canvas builders", a)


def _t1_a04_05(ctx: RunContext) -> TestResult:
    a = ctx.static.audit_bootstrap_routes()
    if not (a["found_method"] and a["routes_aurea_nexo"] and a["routes_hangar"]):
        return ctx.progressive_fail(
            "FAIL_UNTIL_M1",
            f"ResolveTargetSceneForSession routing incomplete: aurea_nexo={a['routes_aurea_nexo']}, hangar_360={a['routes_hangar']}",
            a,
        )
    return TestResult.passed("ResolveTargetSceneForSession explicitly routes Scene_AureaNexo and Scene_Hangar_360", a)


def _t1_a04_06(ctx: RunContext) -> TestResult:
    a = ctx.static.audit_visual_guard_coverage()
    if a["missing_controllers"] or a["clamp_violations"]:
        return ctx.progressive_fail(
            "FAIL_UNTIL_M6",
            f"InteractableVisualGuard gaps: missing_controllers={a['missing_controllers']}, clamp_violations={a['clamp_violations']}",
            a,
        )
    return TestResult.passed(
        f"All {len(a['covered'])} scene controller groups invoke InteractableVisualGuard and all Phase 3-6 clamps <= 23.5f",
        a,
    )


# =============================================================================
# Area A05 — Weapon Basic Attack Combos (6 Tests)
# =============================================================================


def _t1_a05_01(ctx: RunContext) -> TestResult:
    a = ctx.static.audit_weapon_and_cast_presentation()
    issues: List[str] = []
    if a["valid_combo_sets_count"] < 19:
        issues.append(f"Only {a['valid_combo_sets_count']} valid >=3-clip weapon combo set(s) parsed (need >=19 covering all weapon categories)")
    if a["repeated_combo_presets"]:
        issues.append(f"{len(a['repeated_combo_presets'])} preset(s) repeat identical combo clips: {a['repeated_combo_presets'][:3]}")
    if a["missing_weapon_kinds"]:
        issues.append(f"Missing per-weapon combo coverage for {len(a['missing_weapon_kinds'])} categories: {a['missing_weapon_kinds'][:8]}")
    if not a["gun_has_combo_api"]:
        issues.append("GunAnimationRules lacks >=3 fire combo clip array/resolver")
    if issues:
        return ctx.progressive_fail("FAIL_UNTIL_M2", "; ".join(issues), a)
    return TestResult.passed(
        f"All 19+ weapon categories & ranged gun families resolve >= 3 distinct basic attack clips ({a['valid_combo_sets_count']} distinct sets)",
        a,
    )


def _t1_a05_02(ctx: RunContext) -> TestResult:
    anim_metas = ctx.meta.scan_hero_anim_metas()
    a = ctx.static.audit_weapon_and_cast_presentation()

    # Check 100% of Animations/Hero/*.fbx.meta have animationType: 3
    bad_anim_type = [
        name for name, m in anim_metas.items() if m["animation_type"] != 3
    ]
    bad_authored: List[str] = []
    authored_weapon_combos = 0
    for name, m in anim_metas.items():
        if not m["is_m2_authored"]:
            continue
        if not m["uses_copy_from_other"] or m["avatar_source_guid"] != ctx.meta.MIXAMO_TPOSE_AVATAR_GUID:
            bad_authored.append(f"{name}:bad_avatar(setup={m['avatar_setup']},copy={m['copy_avatar']},guid={m['avatar_source_guid']})")
        role = m["role"]
        loops = m["loop_times"]
        if role in ("stance", "channel") and (not loops or any(v != 1 for v in loops)):
            bad_authored.append(f"{name}:expected_loopTime_1(got={loops})")
        elif role in ("combo", "spell", "release") and loops and any(v != 0 for v in loops):
            bad_authored.append(f"{name}:expected_loopTime_0(got={loops})")
        if role == "combo":
            authored_weapon_combos += 1

    # Check every clip string referenced in WeaponMotionStyleCatalog & GunAnimationRules exists on disk
    clip_field_re = re.compile(
        r'(?:ComboHit[123]Clip|IdleClip|StanceClip|FireClip|DrawClip|ReloadClip)\s*=\s*"([^"]+)"'
    )
    missing_clips: List[str] = []
    for rel in a["wmsc_files"] + a["gun_files"]:
        raw = ctx.static.read_text(rel) or ""
        for clip in clip_field_re.findall(raw):
            if clip.strip() and clip not in anim_metas and not ctx.abs_path(f"{HERO_ANIMS_DIR_REL}/{clip}.fbx").is_file():
                missing_clips.append(clip)

    ev = {
        "total_hero_anims": len(anim_metas),
        "bad_anim_type": bad_anim_type[:10],
        "bad_authored": bad_authored[:10],
        "missing_referenced_clips": sorted(set(missing_clips))[:10],
        "authored_weapon_combos": authored_weapon_combos,
        "repeated_combo_presets": len(a["repeated_combo_presets"]),
    }
    if bad_anim_type or bad_authored or missing_clips or authored_weapon_combos < 20 or a["repeated_combo_presets"]:
        return ctx.progressive_fail(
            "FAIL_UNTIL_M2",
            f"Weapon anim .meta/disk check incomplete: bad_type={len(bad_anim_type)}, bad_authored={len(bad_authored)}, missing_clips={len(missing_clips)}, authored_combos={authored_weapon_combos} (need >=20), repeated_presets={len(a['repeated_combo_presets'])}",
            ev,
        )
    return TestResult.passed(
        f"All {len(anim_metas)} Hero .fbx.meta Humanoid (animationType=3), {authored_weapon_combos} authored weapon combos valid with Mixamo avatar & loopTime",
        ev,
    )


def _t1_a05_03(ctx: RunContext) -> TestResult:
    return ctx.get_csharp_result("T1-A05-03")


def _t1_a05_04(ctx: RunContext) -> TestResult:
    a = ctx.static.audit_weapon_and_cast_presentation()
    sp = ctx.static.audit_space_and_hubs()
    issues: List[str] = []
    if a["unconditional_arcana_combo_override"]:
        issues.append("HeroAnimationController.ArcanaClassPersonality unconditionally overrides weapon combos with profile.ComboSteps")
    if not a["weapon_supports_gender"]:
        issues.append("Weapon combo resolution lacks M/F gender differentiation")
    if sp["dream_hardcoded_combo_0"]:
        issues.append("DreamWorldSceneRuntimeController hardcodes ResolveWeaponAwareComboClip(_heroAnim, 0, ...)")
    ev = {
        "unconditional_arcana_override": a["unconditional_arcana_combo_override"],
        "weapon_supports_gender": a["weapon_supports_gender"],
        "dream_hardcoded_combo_0": sp["dream_hardcoded_combo_0"],
    }
    if issues:
        return ctx.progressive_fail("FAIL_UNTIL_M2", "; ".join(issues), ev)
    return TestResult.passed("Weapon-over-Arcana combo arbitration, M/F variants, and dynamic DreamWorld combo step verified", ev)


def _t1_a05_05(ctx: RunContext) -> TestResult:
    cs_res = ctx.get_csharp_result("T1-A05-05")
    a = ctx.static.audit_weapon_and_cast_presentation()
    py_res = (
        TestResult.passed("0 'blessing' clip literals in WeaponMotionStyleCatalog")
        if a["blessing_hits"] == 0
        else ctx.progressive_fail(
            "FAIL_UNTIL_M2",
            f"Found {a['blessing_hits']} forbidden 'blessing' literal(s) in WeaponMotionStyleCatalog",
            {"blessing_hits": a["blessing_hits"]},
        )
    )
    return ctx.combine_results(
        [("csharp_core", cs_res), ("python_static", py_res)],
        "Forbidden 'blessing' clip purged and ranged WeaponBasicAttackDynamics PreferredClipHint fixed",
    )


def _t1_a05_06(ctx: RunContext) -> TestResult:
    err = _ensure_blender_ok(ctx)
    if err:
        return err
    fbxs = _list_authored_weapon_combo_fbxs(ctx)
    bad: List[str] = []
    for rel in fbxs:
        e = ctx.get_blender_entry(rel)
        stem = Path(rel).stem
        if not e or not e.get("import_ok"):
            bad.append(f"{stem}:import_failed")
            continue
        if (
            e.get("armature_count", 0) < 1
            or e.get("bone_count", 0) < 50
            or e.get("action_count", 0) < 1
            or float(e.get("action_frame_span", 0.0)) < 15.0
            or not e.get("action_has_motion", False)
        ):
            bad.append(
                f"{stem}(bones={e.get('bone_count')},acts={e.get('action_count')},span={e.get('action_frame_span')},motion={e.get('action_has_motion')})"
            )
    ev = {"combo_fbx_count": len(fbxs), "bad": bad[:12]}
    if len(fbxs) < 20 or bad:
        return ctx.progressive_fail(
            "FAIL_UNTIL_M2",
            f"Authored weapon combo FBXs incomplete/invalid: count={len(fbxs)} (need >=20), bad={len(bad)} {bad[:4]}",
            ev,
        )
    return TestResult.passed(f"All {len(fbxs)} authored weapon combo FBXs have >=50-bone Mixamo armature & real keyframe motion", ev)


# =============================================================================
# Area A06 — 22 Arcana Classes Skill Animations & Cast Clips (5 Tests)
# =============================================================================


def _t1_a06_01(ctx: RunContext) -> TestResult:
    return ctx.get_csharp_result("T1-A06-01")


def _t1_a06_02(ctx: RunContext) -> TestResult:
    return ctx.get_csharp_result("T1-A06-02")


def _t1_a06_03(ctx: RunContext) -> TestResult:
    return ctx.get_csharp_result("T1-A06-03")


def _t1_a06_04(ctx: RunContext) -> TestResult:
    metas = ctx.meta.scan_hero_anim_metas()
    channels = [m for m in metas.values() if m["role"] == "channel"]
    releases = [m for m in metas.values() if m["role"] == "release"]
    bad: List[str] = []

    for m in channels:
        if m["animation_type"] != 3 or not m["uses_copy_from_other"] or m["avatar_source_guid"] != ctx.meta.MIXAMO_TPOSE_AVATAR_GUID:
            bad.append(f"{m['clip_name']}:invalid_humanoid_avatar")
        if not m["loop_times"] or any(v != 1 for v in m["loop_times"]):
            bad.append(f"{m['clip_name']}:expected_loopTime_1(got={m['loop_times']})")

    for m in releases:
        if m["animation_type"] != 3 or not m["uses_copy_from_other"] or m["avatar_source_guid"] != ctx.meta.MIXAMO_TPOSE_AVATAR_GUID:
            bad.append(f"{m['clip_name']}:invalid_humanoid_avatar")
        if m["loop_times"] and any(v != 0 for v in m["loop_times"]):
            bad.append(f"{m['clip_name']}:expected_loopTime_0(got={m['loop_times']})")

    ev = {"channel_clips": len(channels), "release_clips": len(releases), "bad": bad[:10]}
    if len(channels) < 4 or len(releases) < 4 or bad:
        return ctx.progressive_fail(
            "FAIL_UNTIL_M2",
            f"Dedicated cast channel/release clips missing or invalid: channels={len(channels)} (need >=4), releases={len(releases)} (need >=4), bad={len(bad)}",
            ev,
        )
    return TestResult.passed(f"{len(channels)} cast channel-loop (loopTime=1) and {len(releases)} apex release (loopTime=0) FBXs verified", ev)


def _t1_a06_05(ctx: RunContext) -> TestResult:
    a = ctx.static.audit_weapon_and_cast_presentation()
    if a["missing_cast_hooks"]:
        return ctx.progressive_fail(
            "FAIL_UNTIL_M2",
            f"HeroAnimationController missing public cast lifecycle hooks: {a['missing_cast_hooks']}",
            {"missing_cast_hooks": a["missing_cast_hooks"]},
        )
    return TestResult.passed("HeroAnimationController exposes PlayCastChannelLoop, PlayCastRelease, and CancelCastAnimation")


# =============================================================================
# Area A07 — Real-Time Casting Time Engine & Physics-Defying Spells (6 Tests)
# =============================================================================


def _t1_a07_01(ctx: RunContext) -> TestResult:
    return ctx.get_csharp_result("T1-A07-01")


def _t1_a07_02(ctx: RunContext) -> TestResult:
    return ctx.get_csharp_result("T1-A07-02")


def _t1_a07_03(ctx: RunContext) -> TestResult:
    return ctx.get_csharp_result("T1-A07-03")


def _t1_a07_04(ctx: RunContext) -> TestResult:
    return ctx.get_csharp_result("T1-A07-04")


def _t1_a07_05(ctx: RunContext) -> TestResult:
    return ctx.get_csharp_result("T1-A07-05")


def _t1_a07_06(ctx: RunContext) -> TestResult:
    a = ctx.static.audit_weapon_and_cast_presentation()
    issues: List[str] = []
    if not a["cast_hud_exists"]:
        issues.append("PlayerCastBarHud.cs missing")
    else:
        ok_m, detail = ctx.meta.has_valid_unique_meta("Game/Assets/Scripts/Presentation/UI/PlayerCastBarHud.cs")
        if not ok_m:
            issues.append(f"PlayerCastBarHud.cs.meta invalid: {detail}")
    if a["missing_sfx_cast"]:
        issues.append(f"SfxBus.cs missing cast hooks: {a['missing_sfx_cast']}")
    if not a["kd_wires_cast_rules"]:
        issues.append("KharDunWorldCombatController does not reference SkillCastRules")
    if not a["kd_wires_cast_hud"]:
        issues.append("KharDunWorldCombatController does not reference PlayerCastBarHud")

    ev = {
        "cast_hud_exists": a["cast_hud_exists"],
        "missing_sfx_cast": a["missing_sfx_cast"],
        "kd_wires_cast_rules": a["kd_wires_cast_rules"],
        "kd_wires_cast_hud": a["kd_wires_cast_hud"],
    }
    if issues:
        return ctx.progressive_fail("FAIL_UNTIL_M3", "; ".join(issues), ev)
    return TestResult.passed("PlayerCastBarHud, SfxBus cast SFX hooks, and Khar-Dûn SkillCastRules integration verified", ev)


# =============================================================================
# Area A08 — 24+ AAA VFX Archetypes, 3D VFX Meshes & Skill Icons (6 Tests)
# =============================================================================


def _t1_a08_01(ctx: RunContext) -> TestResult:
    return ctx.get_csharp_result("T1-A08-01")


def _t1_a08_02(ctx: RunContext) -> TestResult:
    return ctx.get_csharp_result("T1-A08-02")


def _t1_a08_03(ctx: RunContext) -> TestResult:
    err = _ensure_blender_ok(ctx)
    if err:
        return err
    vfx_fbxs = _list_non_banned_vfx_fbxs(ctx)
    bad_meshes: List[str] = []
    for rel in vfx_fbxs:
        e = ctx.get_blender_entry(rel)
        stem = Path(rel).stem
        if not e or not e.get("import_ok"):
            bad_meshes.append(f"{stem}:import_failed")
            continue
        sz = e.get("bbox_size") or [0.0, 0.0, 0.0]
        if (
            e.get("mesh_count", 0) < 1
            or e.get("verts", 0) <= 0
            or e.get("tris", 0) <= 0
            or e.get("uv_layers", 0) < 1
            or e.get("nan_verts", 0) != 0
            or max(sz) <= 0.01
        ):
            bad_meshes.append(f"{stem}(verts={e.get('verts')},tris={e.get('tris')},uv={e.get('uv_layers')})")

    safety = ctx.static.scan_blender_scripts_safety()
    vfx_win_paths = [
        w for w in safety["windows_paths"] if w["file"].endswith("build_aaa_vfx_meshes.py")
    ]
    ev = {
        "non_banned_vfx_count": len(vfx_fbxs),
        "bad_meshes": bad_meshes[:10],
        "windows_paths_in_vfx_script": vfx_win_paths,
    }
    if len(vfx_fbxs) < 20 or bad_meshes or vfx_win_paths:
        return ctx.progressive_fail(
            "FAIL_UNTIL_M3",
            f"AAA VFX 3D meshes/script check failed: count={len(vfx_fbxs)} (need >=20), bad_meshes={len(bad_meshes)}, win_paths={len(vfx_win_paths)}",
            ev,
        )
    return TestResult.passed(f"All {len(vfx_fbxs)} non-banned AAA 3D VFX FBXs clean (verts/tris/UVs OK) and build_aaa_vfx_meshes.py portable", ev)


def _t1_a08_04(ctx: RunContext) -> TestResult:
    a = ctx.static.audit_weapon_and_cast_presentation()
    issues: List[str] = []
    if a["aether_primitive_refs"] > 0:
        issues.append(f"AetherMagicArtEffect3DController*.cs still has {a['aether_primitive_refs']} PrimitiveType references")
    if not a["swv_uses_3d_meshes"]:
        issues.append("SkillWorldVfx.cs does not load/pool Models/VFX 3D meshes")
    if not a["swv_uses_spacetime_shaders"]:
        issues.append("SkillWorldVfx.cs does not bind spacetime/gravity/wormhole VFX shaders")
    ev = {
        "aether_primitive_refs": a["aether_primitive_refs"],
        "swv_uses_3d_meshes": a["swv_uses_3d_meshes"],
        "swv_uses_spacetime_shaders": a["swv_uses_spacetime_shaders"],
    }
    if issues:
        return ctx.progressive_fail("FAIL_UNTIL_M3", "; ".join(issues), ev)
    return TestResult.passed("0 PrimitiveType refs in AetherMagicArtEffect3DController*.cs and SkillWorldVfx binds 3D VFX meshes + spacetime shaders", ev)


def _t1_a08_05(ctx: RunContext) -> TestResult:
    cs_res = ctx.get_csharp_result("T1-A08-05")
    groups = cs_res.evidence.get("groups") if isinstance(cs_res.evidence, dict) else None
    if not isinstance(groups, dict):
        return ctx.combine_results([("csharp_core", cs_res)])

    bad_pngs: List[str] = []
    intra_class_dupes: List[str] = []
    checked_paths: Set[str] = set()
    for group_name, entries in groups.items():
        md5_to_skills: Dict[str, List[str]] = {}
        for item in entries:
            sk = item.get("skill", "")
            rel_res = str(item.get("path", "")).lstrip("/")
            png_rel = f"Game/Assets/Resources/{rel_res}.png"
            info = ctx.static.inspect_png(png_rel)
            if png_rel not in checked_paths:
                checked_paths.add(png_rel)
                if not info["exists"] or not info["valid_png"] or info["width"] < 128 or info["height"] < 128:
                    bad_pngs.append(f"{png_rel}({info['width']}x{info['height']})")
                else:
                    ok_m, _ = ctx.meta.has_valid_unique_meta(png_rel)
                    if not ok_m:
                        bad_pngs.append(f"{png_rel}:bad_meta")
            if info.get("md5"):
                md5_to_skills.setdefault(info["md5"], []).append(sk)
        for digest, sks in md5_to_skills.items():
            if len(sks) > 1:
                intra_class_dupes.append(f"{group_name}:{sks}")

    # Also check duplicate MD5 files across Resources/Textures/UI/Skills/*.png
    all_skill_pngs = ctx.static.scan_png_dir("Game/Assets/Resources/Textures/UI/Skills")
    dir_md5: Dict[str, List[str]] = {}
    for pinfo in all_skill_pngs:
        if pinfo.get("md5"):
            dir_md5.setdefault(pinfo["md5"], []).append(Path(pinfo["path"]).name)
    dir_dupes = [names for names in dir_md5.values() if len(names) > 1]

    # Pares de alias documentados (SkillTreeSystem.UniqueSkillIconAliasMap: ["id"] = "id_novo") são cópias
    # intencionais (t822u: arte nova servida pelos dois nomes para nenhum caminho/cache devolver a antiga).
    alias_pairs: Set[frozenset] = set()
    try:
        stree = (ctx.repo_root / "Game/Assets/Scripts/Core/Combat/SkillTreeSystem.cs").read_text(encoding="utf-8-sig", errors="replace")
        for a, b in re.findall(r'\["([a-z0-9_]+)"\]\s*=\s*"([a-z0-9_]+)"', stree):
            alias_pairs.add(frozenset((a + ".png", b + ".png")))
    except Exception:
        alias_pairs = set()
    dir_dupes = [names for names in dir_dupes if not (len(names) == 2 and frozenset(names) in alias_pairs)]

    py_ev = {
        "unique_pngs_checked": len(checked_paths),
        "bad_pngs": bad_pngs[:10],
        "intra_class_md5_dupes": intra_class_dupes[:10],
        "skills_dir_md5_dupes": dir_dupes[:10],
    }
    if bad_pngs or intra_class_dupes or dir_dupes:
        py_res = ctx.progressive_fail(
            "FAIL_UNTIL_M3",
            f"Skill icon PNG/MD5 defects: bad_pngs={len(bad_pngs)}, intra_class_md5_dupes={len(intra_class_dupes)}, dir_md5_dupes={len(dir_dupes)} {dir_dupes[:3]}",
            py_ev,
        )
    else:
        py_res = TestResult.passed(
            f"All {len(checked_paths)} resolved skill icons >=128x128 valid PNG+.meta with 0 intra-class & 0 directory MD5 collisions",
            py_ev,
        )
    return ctx.combine_results([("csharp_core", cs_res), ("python_static", py_res)])


def _t1_a08_06(ctx: RunContext) -> TestResult:
    shaders = sorted(
        set(
            ctx.static.glob_rel(f"{VFX_SHADERS_DIR_REL}/**/*.shader")
            + ctx.static.glob_rel(f"{VFX_SHADERS_DIR_REL}/**/*.hlsl")
        )
    )
    basenames = {Path(s).name for s in shaders}
    required_spacetime = [
        "VFX_TemporalGravityDistortion.shader",
        "VFX_BlackHoleEventHorizon.shader",
        "VFX_BlackHoleAccretionDisk.shader",
        "VFX_WormholeSpacetime.shader",
        "VFX_WormholePortalLens.shader",
        "VFX_MagneticSpacetimeDistortion.shader",
        "VFX_RealityDistortionWave.shader",
    ]
    missing = [r for r in required_spacetime if r not in basenames]
    ev = {"shader_count": len(shaders), "missing_spacetime": missing}
    if len(shaders) < 55 or missing:
        return TestResult.failed(f"URP VFX shader suite incomplete: count={len(shaders)} (need >=55), missing={missing}", ev)
    return TestResult.passed(f"{len(shaders)} URP VFX shaders intact recursively including all 7 spacetime/gravity/wormhole shaders", ev)


# =============================================================================
# Area A09 — Core Stats, XP Curve, TTK, Monster Damage, Loot & Forge (6 Tests)
# =============================================================================


def _t1_a09_01(ctx: RunContext) -> TestResult:
    return ctx.get_csharp_result("T1-A09-01")


def _t1_a09_02(ctx: RunContext) -> TestResult:
    return ctx.get_csharp_result("T1-A09-02")


def _t1_a09_03(ctx: RunContext) -> TestResult:
    a = ctx.static.audit_weapon_and_cast_presentation()
    ev = {
        "apply_curve_found": a["apply_curve_found"],
        "apply_curve_subtracts_max": a["apply_curve_subtracts_max"],
        "apply_curve_syncs_basemag": a["apply_curve_syncs_basemag"],
    }
    if not a["apply_curve_found"] or a["apply_curve_subtracts_max"] or not a["apply_curve_syncs_basemag"]:
        return ctx.progressive_fail(
            "FAIL_UNTIL_M3",
            f"ApplyCurveTo defect: subtracts_MaxHp_or_MaxMp={a['apply_curve_subtracts_max']}, syncs_BaseMag={a['apply_curve_syncs_basemag']}",
            ev,
        )
    return TestResult.passed("ApplyCurveTo preserves equipment/buff HP & MP bonuses and syncs BaseMag", ev)


def _t1_a09_04(ctx: RunContext) -> TestResult:
    return ctx.get_csharp_result("T1-A09-04")


def _t1_a09_05(ctx: RunContext) -> TestResult:
    return ctx.get_csharp_result("T1-A09-05")


def _t1_a09_06(ctx: RunContext) -> TestResult:
    return ctx.get_csharp_result("T1-A09-06")


# =============================================================================
# Area A10 — Modo Espaço, MotherShip, Hangar 360° & Secret Planet (6 Tests)
# =============================================================================


def _t1_a10_01(ctx: RunContext) -> TestResult:
    sp = ctx.static.audit_space_and_hubs()
    issues: List[str] = []
    if sp["missing_space_gates"]:
        issues.append(f"IsMappedPlanetOpenNow missing landing gates for: {sp['missing_space_gates']}")
    if not sp["space_uses_prog_curve"]:
        issues.append("SpaceFlightWorld3DController does not scale Space XP/SOB via ProgressionBalanceCurve")
    ev = {
        "missing_space_gates": sp["missing_space_gates"],
        "space_uses_prog_curve": sp["space_uses_prog_curve"],
    }
    if issues:
        return ctx.progressive_fail("FAIL_UNTIL_M4", "; ".join(issues), ev)
    return TestResult.passed("Space Flight enforces Phase 3-6 landing gates and scales Space XP via ProgressionBalanceCurve", ev)


def _t1_a10_02(ctx: RunContext) -> TestResult:
    return ctx.get_csharp_result("T1-A10-02")


def _t1_a10_03(ctx: RunContext) -> TestResult:
    sp = ctx.static.audit_space_and_hubs()
    sv = ctx.static.audit_save_repository_persistence()
    issues: List[str] = []
    if sp["stale_forge_11"] or not sp["has_forge_17"]:
        issues.append(f"MotherShip forge prompt stale (stale_11={sp['stale_forge_11']}, has_17={sp['has_forge_17']})")
    if sp["stale_decks_123"]:
        issues.append("MotherShip elevator prompt still says 'Convés: 1 · 2 · 3)' without Deck 4")
    if "ColonizedExplorationPlanetIds" in sv["missing_in_session"] or "ColonizedExplorationPlanetIds" in sv["missing_in_save"]:
        issues.append("ColonizedExplorationPlanetIds not persisted in GameSession/SaveRepository")
    if not sv["space_uses_session_colonized"]:
        issues.append("SpaceFlightWorld3DController does not bind colonized planets to session persistence")
    ev = {"space_hubs": sp, "save_persistence": sv}
    if issues:
        return ctx.progressive_fail("FAIL_UNTIL_M4", "; ".join(issues), ev)
    return TestResult.passed("MotherShip prompts (+0->+17, Deck 4) and session-persisted space colonization verified", ev)


def _t1_a10_04(ctx: RunContext) -> TestResult:
    err = _ensure_blender_ok(ctx)
    if err:
        return err
    ships = [
        f"{ENEMY_SHIPS_DIR_REL}/enemy_void_interceptor.fbx",
        f"{ENEMY_SHIPS_DIR_REL}/enemy_archon_cruiser.fbx",
        f"{ENEMY_SHIPS_DIR_REL}/enemy_leviathan_dreadnought.fbx",
    ]
    bad_ships: List[str] = []
    for rel in ships:
        e = ctx.get_blender_entry(rel)
        name = Path(rel).stem
        if not e or not e.get("import_ok"):
            bad_ships.append(f"{name}:import_failed")
            continue
        if (
            e.get("file_bytes", 0) <= 200_000
            or e.get("verts", 0) < 2000
            or e.get("tris", 0) < 1500
            or not e.get("has_uv", False)
            or e.get("material_count", 0) < 1
        ):
            bad_ships.append(
                f"{name}(bytes={e.get('file_bytes')},verts={e.get('verts')},tris={e.get('tris')},uv={e.get('has_uv')},mats={e.get('material_count')})"
            )

    orb_cubes = ctx.static.count_token_in_code(
        "Game/Assets/Scripts/Presentation/OrbitalCombatRenderer.cs",
        r"\bPrimitiveType\.Cube\b",
    )
    hangar_cyls = ctx.static.count_create_primitives(
        "Game/Assets/Scripts/Presentation/HangarInteriorRuntimeController.cs",
        "Cylinder",
    )
    starmap_raw = ctx.static.read_text("Game/Assets/Scripts/Presentation/StarMapRenderer.cs") or ""
    starmap_placeholders = bool(
        re.search(r"StarshipMarker[\s\S]{0,180}PrimitiveType\.Cube|SelectionRing[\s\S]{0,180}PrimitiveType\.Cylinder", starmap_raw)
    )

    ev = {
        "bad_ships": bad_ships,
        "orbital_cube_refs": orb_cubes,
        "hangar_cylinder_prims": hangar_cyls,
        "starmap_placeholders": starmap_placeholders,
    }
    if bad_ships or orb_cubes > 0 or hangar_cyls > 0 or starmap_placeholders:
        return ctx.progressive_fail(
            "FAIL_UNTIL_M4",
            f"Space AAA ship/placeholder check failed: bad_ships={len(bad_ships)} {bad_ships}, orbital_cubes={orb_cubes}, hangar_cyls={hangar_cyls}, starmap_placeholders={starmap_placeholders}",
            ev,
        )
    return TestResult.passed("All 3 enemy ships upgraded to AAA geometry (>200KB, >=2000 verts) and Space primitive placeholders eliminated", ev)


def _t1_a10_05(ctx: RunContext) -> TestResult:
    return ctx.get_csharp_result("T1-A10-05")


def _t1_a10_06(ctx: RunContext) -> TestResult:
    cs_res = ctx.get_csharp_result("T1-A10-06")
    sp = ctx.static.audit_space_and_hubs()
    issues: List[str] = []
    if not sp["space_wires_secret_planet"]:
        issues.append("SpaceFlightWorld3DController*.cs does not wire planet_secret_aether / SecretPlanetBiomeRegistry")
    if not sp["space_wires_arconte"]:
        issues.append("SpaceFlightWorld3DController*.cs does not wire arconte_eter unlock")
    if not sp["secret_shader_exists"] or not sp["secret_shader_triplanar"]:
        issues.append("PD_SecretPlanetAether.shader missing or lacks _UseWorldSpaceTriplanar")
    py_res = (
        TestResult.passed("SpaceFlight3D wires SecretPlanet + arconte_eter and PD_SecretPlanetAether.shader has _UseWorldSpaceTriplanar")
        if not issues
        else ctx.progressive_fail("FAIL_UNTIL_M4", "; ".join(issues), sp)
    )

    # TEST_INFRA.md §6.3: Inspect planet_secret_aether.fbx via Blender (allow split-face open_edges; require non_manifold == 0)
    bl_err = _ensure_blender_ok(ctx)
    if bl_err:
        bl_res = bl_err
    else:
        planet_rel = "Game/Assets/Resources/Models/Planets/planet_secret_aether.fbx"
        be = ctx.get_blender_entry(planet_rel)
        if not be or not be.get("import_ok"):
            bl_res = TestResult.failed(
                f"planet_secret_aether.fbx failed Blender import: {be.get('error') if be else 'missing batch entry'}",
                {"blender_entry": be},
            )
        else:
            bl_ev = {
                "verts": be.get("verts", 0),
                "tris": be.get("tris", 0),
                "has_uv": bool(be.get("has_uv", False)),
                "nan_verts": be.get("nan_verts", 0),
                "non_manifold": be.get("non_manifold", 0),
                "open_edges": be.get("open_edges", 0),
                "split_face_open_edges_allowed": True,
            }
            bl_issues: List[str] = []
            if be.get("verts", 0) <= 0:
                bl_issues.append("verts<=0")
            if be.get("tris", 0) <= 0:
                bl_issues.append("tris<=0")
            if not be.get("has_uv", False):
                bl_issues.append("missing_uv")
            if be.get("nan_verts", 0) != 0:
                bl_issues.append(f"nan_verts={be.get('nan_verts')}")
            if be.get("non_manifold", 0) != 0:
                bl_issues.append(f"non_manifold={be.get('non_manifold')}")
            if bl_issues:
                bl_res = TestResult.failed(
                    f"planet_secret_aether.fbx Blender geometry failed: {', '.join(bl_issues)}",
                    bl_ev,
                )
            else:
                bl_res = TestResult.passed(
                    f"planet_secret_aether.fbx clean Blender mesh (verts={bl_ev['verts']}, tris={bl_ev['tris']}, uv=True, nan=0, non_manifold=0; split-face open_edges={bl_ev['open_edges']} allowed)",
                    bl_ev,
                )

    return ctx.combine_results([("csharp_core", cs_res), ("python_static", py_res), ("blender_mesh", bl_res)])


# =============================================================================
# Area A11 — Terra Nova, Aurea Nexo & Dream World Hubs & Side Modes (5 Tests)
# =============================================================================


def _t1_a11_01(ctx: RunContext) -> TestResult:
    sp = ctx.static.audit_space_and_hubs()
    tn_files = sp.get("terranova_fbx_files") or []
    bad_tn_metas = [rel for rel in tn_files if not ctx.meta.has_valid_unique_meta(rel)[0]]
    issues: List[str] = []
    if sp["terranova_fbx_count"] < 4:
        issues.append(f"Resources/Models/TerraNova/ has {sp['terranova_fbx_count']} FBXs (need >=4)")
    if bad_tn_metas:
        issues.append(f"{len(bad_tn_metas)} TerraNova FBX(s) missing/invalid .meta: {bad_tn_metas[:5]}")
    if not sp["psr_loads_terranova"]:
        issues.append("PlanetSurfaceRenderer.cs does not load Models/TerraNova")
    if sp["psr_cubes"] > 1:
        issues.append(f"PlanetSurfaceRenderer.cs still creates {sp['psr_cubes']} raw PrimitiveType.Cube objects (need <=1)")
    if sp.get("squad_cubes", 0) > 0:
        issues.append(f"SquadBattleController.cs still creates {sp['squad_cubes']} PrimitiveType.Cube object(s) (need 0)")
    ev = {
        "terranova_fbx_count": sp["terranova_fbx_count"],
        "bad_terranova_metas": bad_tn_metas[:10],
        "psr_loads_terranova": sp["psr_loads_terranova"],
        "psr_cubes": sp["psr_cubes"],
        "squad_cubes": sp.get("squad_cubes", 0),
    }
    if issues:
        return ctx.progressive_fail("FAIL_UNTIL_M4", "; ".join(issues), ev)
    return TestResult.passed(
        f"Terra Nova uses {sp['terranova_fbx_count']} valid-.meta AAA modular FBX meshes with {sp['psr_cubes']} PSR cubes and 0 SquadBattle cubes",
        ev,
    )


def _t1_a11_02(ctx: RunContext) -> TestResult:
    sp = ctx.static.audit_space_and_hubs()
    sv = ctx.static.audit_save_repository_persistence()
    bgm_rel = "Game/Assets/Resources/Audio/BGM/bgm_aurea_nexo.ogg"
    bgm = ctx.media.validate_ogg_vorbis(bgm_rel)
    ok_meta, meta_detail = ctx.meta.has_valid_unique_meta(bgm_rel)

    issues: List[str] = []
    if sv["aurea_static_contracts"]:
        issues.append("AureaNexoRuntimeController still stores CompletedContractIds in a static field")
    if "CompletedAureaNexoContractIds" in sv["missing_in_session"] or "CompletedAureaNexoContractIds" in sv["missing_in_save"]:
        issues.append("CompletedAureaNexoContractIds missing from GameSession/SaveRepository")
    if not sp["aurea_uses_dialogue"]:
        issues.append("AureaNexoRuntimeController does not use PartyDialogueBoxPanel for NPC dialogue")
    if not bgm["ok"] or not ok_meta:
        issues.append(f"bgm_aurea_nexo.ogg missing/invalid (vorbis_ok={bgm['ok']}, meta_ok={ok_meta}: {meta_detail})")

    ev = {"save_audit": sv, "aurea_uses_dialogue": sp["aurea_uses_dialogue"], "bgm": bgm, "bgm_meta_ok": ok_meta}
    if issues:
        return ctx.progressive_fail("FAIL_UNTIL_M4", "; ".join(issues), ev)
    return TestResult.passed("Aurea Nexo session-persisted contracts, PartyDialogueBoxPanel NPC UI, and bgm_aurea_nexo.ogg verified", ev)


def _t1_a11_03(ctx: RunContext) -> TestResult:
    cs_res = ctx.get_csharp_result("T1-A11-03")
    fbxs = ctx.static.glob_rel("Game/Assets/Resources/Models/AureaNexo/**/*.fbx")
    bad_metas = [rel for rel in fbxs if not ctx.meta.has_valid_unique_meta(rel)[0]]
    py_ev = {"aurea_nexo_fbx_count": len(fbxs), "bad_metas": bad_metas[:10]}
    if len(fbxs) < 62 or bad_metas:
        py_res = TestResult.failed(
            f"Aurea Nexo 3D asset check failed: count={len(fbxs)} (need >=62), bad_metas={len(bad_metas)}",
            py_ev,
        )
    else:
        py_res = TestResult.passed(f"{len(fbxs)} recursive Aurea Nexo .fbx files all have valid unique .meta", py_ev)
    return ctx.combine_results([("csharp_core", cs_res), ("python_meta", py_res)])


def _t1_a11_04(ctx: RunContext) -> TestResult:
    err = _ensure_blender_ok(ctx)
    if err:
        return err
    dream_fbxs = ctx.static.glob_rel("Game/Assets/Resources/DreamAssets/**/*.fbx")
    bad_fbxs: List[str] = []
    for rel in dream_fbxs:
        e = ctx.get_blender_entry(rel)
        if not e or not e.get("import_ok") or e.get("mesh_count", 0) < 1 or e.get("verts", 0) < 100 or e.get("nan_verts", 0) != 0:
            bad_fbxs.append(Path(rel).stem)

    nm_spheres = ctx.static.count_create_primitives(
        "Game/Assets/Scripts/Presentation/Dream/DreamNightmare.cs",
        "Sphere",
    )
    bgm_rel = "Game/Assets/Resources/Audio/BGM/bgm_dream_world.ogg"
    bgm = ctx.media.validate_ogg_vorbis(bgm_rel)
    ok_meta, _ = ctx.meta.has_valid_unique_meta(bgm_rel)

    issues: List[str] = []
    if len(dream_fbxs) < 6:
        issues.append(f"Resources/DreamAssets/ has {len(dream_fbxs)} FBX files (need >=6)")
    if bad_fbxs:
        issues.append(f"Invalid DreamAssets FBXs: {bad_fbxs[:6]}")
    if nm_spheres > 0:
        issues.append(f"DreamNightmare.cs still spawns {nm_spheres} PrimitiveType.Sphere placeholder(s)")
    if not bgm["ok"] or not ok_meta:
        issues.append(f"bgm_dream_world.ogg missing/invalid (vorbis_ok={bgm['ok']}, meta_ok={ok_meta})")

    ev = {"dream_fbx_count": len(dream_fbxs), "bad_fbxs": bad_fbxs, "nightmare_spheres": nm_spheres, "bgm": bgm}
    if issues:
        return ctx.progressive_fail("FAIL_UNTIL_M4", "; ".join(issues), ev)
    return TestResult.passed(f"Dream World has {len(dream_fbxs)} sculpted AAA FBXs, 0 Nightmare spheres, and valid bgm_dream_world.ogg", ev)


def _t1_a11_05(ctx: RunContext) -> TestResult:
    sp = ctx.static.audit_space_and_hubs()
    if not sp["dream_clears_ticket"]:
        return ctx.progressive_fail(
            "FAIL_UNTIL_M4",
            "TeleportToMotherShipFromDream does not clear DreamWorldState.Ticket / PendingDreamReturn",
            {"dream_clears_ticket": False},
        )
    return TestResult.passed("TeleportToMotherShipFromDream explicitly clears DreamWorldState.Ticket before MotherShip Deck 1 load")


# =============================================================================
# Area A12 — Phase 1 (Khar-Dûn) & Phase 2 (Vael-Mora) Integrity (6 Tests)
# =============================================================================


def _t1_a12_01(ctx: RunContext) -> TestResult:
    scenes = [
        "Game/Assets/Scenes/Scene_KharDun_CenarioA.unity",
        "Game/Assets/Scenes/Scene_KharDun_CenarioB.unity",
        "Game/Assets/Scenes/Scene_KharDun_CenarioC.unity",
    ]
    scene_issues: List[str] = []
    script_scan = ctx.meta.scan_unity_scene_scripts()
    missing_by_scene = {m["scene"] for m in script_scan["missing_script_refs"]}
    for s in scenes:
        p = ctx.abs_path(s)
        if not p.is_file() or p.stat().st_size <= 4096:
            scene_issues.append(f"{s}:missing_or_tiny")
        elif s in missing_by_scene:
            scene_issues.append(f"{s}:missing_script_ref")

    ch1_prims = ctx.static.count_create_primitives(
        "Game/Assets/Scripts/Presentation/Chapter01KharDunSceneController.cs"
    )
    small_crystals: List[str] = []
    for idx in ("02", "03", "04", "05"):
        rel = f"Game/Assets/Resources/Models/Stage01Props/prop_orange_crystal_{idx}.fbx"
        p = ctx.abs_path(rel)
        sz = p.stat().st_size if p.is_file() else 0
        if sz <= 40_000:
            small_crystals.append(f"crystal_{idx}:{sz}B")

    ev = {
        "scene_issues": scene_issues,
        "chapter01_create_primitives": ch1_prims,
        "small_crystals": small_crystals,
    }
    if scene_issues or ch1_prims > 0 or small_crystals:
        return ctx.progressive_fail(
            "FAIL_UNTIL_M5",
            f"Phase 1 Khar-Dûn cleanup incomplete: scenes={scene_issues}, CreatePrimitive={ch1_prims}, small_crystals={small_crystals}",
            ev,
        )
    return TestResult.passed("Khar-Dûn Cenarios A/B/C clean, 0 Chapter01 CreatePrimitives, and all 4 orange crystals upgraded (>40KB)", ev)


def _t1_a12_02(ctx: RunContext) -> TestResult:
    vm = ctx.static.audit_vaelmora_world_and_combat()
    issues: List[str] = []
    if vm["missing_assets"]:
        issues.append(f"Missing {len(vm['missing_assets'])}/13 Vael-Mora FBX/prefab drop-ins: {vm['missing_assets'][:6]}")
    if vm["sage_capsule"]:
        issues.append("VaelMoraWorldBuilder still builds Statue_ANU_Sage from Prim(PrimitiveType.Capsule)")
    if vm["prim_calls"] >= 40:
        issues.append(f"VaelMoraWorldBuilder still has {vm['prim_calls']} Prim() calls (need <40)")
    ev = {"missing_assets": vm["missing_assets"], "sage_capsule": vm["sage_capsule"], "prim_calls": vm["prim_calls"]}
    if issues:
        return ctx.progressive_fail("FAIL_UNTIL_M5", "; ".join(issues), ev)
    return TestResult.passed(f"All 13 Vael-Mora 3D drop-ins present, Sage Statue sculpted, and Prim() reduced to {vm['prim_calls']}", ev)


def _t1_a12_03(ctx: RunContext) -> TestResult:
    vm = ctx.static.audit_vaelmora_world_and_combat()
    ev = {"has_iworld_interactable": vm["has_iworld_interactable"], "has_visual_guard": vm["has_visual_guard"]}
    if not (vm["has_iworld_interactable"] and vm["has_visual_guard"]):
        return ctx.progressive_fail(
            "FAIL_UNTIL_M5",
            f"Vael-Mora missing interactable contract: IWorldInteractable={vm['has_iworld_interactable']}, VerifyRuntimeScene={vm['has_visual_guard']}",
            ev,
        )
    return TestResult.passed("Vael-Mora implements IWorldInteractable and invokes InteractableVisualGuard.VerifyRuntimeScene", ev)


def _t1_a12_04(ctx: RunContext) -> TestResult:
    vm = ctx.static.audit_vaelmora_world_and_combat()
    issues: List[str] = []
    if vm["has_wrong_hydra"]:
        issues.append("Arena.cs still references wrong species 'vaelmora_glass_hydra'")
    if not vm["has_vael_species"]:
        issues.append("Arena.cs does not pass 'vaelmora_boss_vael'")
    if vm["has_double_grant"]:
        issues.append("Arena.cs still duplicates CombatDropItemIds grant")
    if not vm["has_vael_xp"] or not vm["has_vael_dust"]:
        issues.append(f"Vael defeat missing rewards (xp={vm['has_vael_xp']}, dust={vm['has_vael_dust']})")
    if issues:
        return ctx.progressive_fail("FAIL_UNTIL_M5", "; ".join(issues), vm)
    return TestResult.passed("Vael-Mora Boss 4 uses vaelmora_boss_vael, eliminates double grant, and awards XP + CrystalDust", vm)


def _t1_a12_05(ctx: RunContext) -> TestResult:
    vm = ctx.static.audit_vaelmora_world_and_combat()
    issues: List[str] = []
    if not vm["has_level_gap"]:
        issues.append("Vael-Mora mob/guardian kills missing LevelGapRewardPolicy")
    if not vm["has_prog_curve"] or vm["has_flat_15_jp"]:
        issues.append(f"Vael-Mora JP scaling broken (prog_curve={vm['has_prog_curve']}, flat_15_jp={vm['has_flat_15_jp']})")
    if not vm["has_cast_rules"] or not vm["has_vfx_24"]:
        issues.append(f"Vael-Mora Combat missing Cast/VFX24 (cast={vm['has_cast_rules']}, vfx24={vm['has_vfx_24']})")
    if issues:
        return ctx.progressive_fail("FAIL_UNTIL_M5", "; ".join(issues), vm)
    return TestResult.passed("Vael-Mora mob/guardian kills enforce LevelGapRewardPolicy + scaled JP and Combat wires SkillCastRules + 24+ VFX", vm)


def _t1_a12_06(ctx: RunContext) -> TestResult:
    return ctx.get_csharp_result("T1-A12-06")


# =============================================================================
# Area A13 — Phases 3–6 Parity, Rigs & Enigmas (6 Tests)
# =============================================================================


def _t1_a13_01(ctx: RunContext) -> TestResult:
    p = ctx.static.audit_phase3_to_6_combat_and_world()
    issues: List[str] = []
    if not p["host_exists"]:
        issues.append("IWorldCombatHost.cs missing")
    if not p["svc_exists"]:
        issues.append("UnifiedWorldCombatService.cs missing")
    if p["missing_host_chapters"]:
        issues.append(f"Chapters missing IWorldCombatHost: {p['missing_host_chapters']}")
    if p["missing_service_chapters"]:
        issues.append(f"Chapters missing UnifiedWorldCombatService: {p['missing_service_chapters']}")
    if p["missing_parity_symbols"]:
        issues.append(f"Missing combat parity subsystems: {p['missing_parity_symbols']}")
    if issues:
        return ctx.progressive_fail("FAIL_UNTIL_M6", "; ".join(issues), p)
    return TestResult.passed("IWorldCombatHost & UnifiedWorldCombatService wired into all 4 Phases 3-6 with all 11 parity subsystems", p)


def _t1_a13_02(ctx: RunContext) -> TestResult:
    p = ctx.static.audit_phase3_to_6_combat_and_world()
    issues: List[str] = []
    if p["missing_curve_chapters"]:
        issues.append(f"Missing ProgressionBalanceCurve in: {p['missing_curve_chapters']}")
    if p["spillover_bugs"]:
        issues.append(f"Spillover triple-dip inside PlayerSquad loop in: {p['spillover_bugs']}")
    if p["cry_spam_bugs"]:
        issues.append(f"Phase 1 BattleCry spam unguarded in: {p['cry_spam_bugs']}")
    cyl_bad = {k: v for k, v in p["cylinder_telegraphs"].items() if v > 0}
    if cyl_bad:
        issues.append(f"Cylinder telegraphs remain: {cyl_bad}")
    if p["missing_death_boss_reset"]:
        issues.append(f"Death rewind missing alive boss reset: {p['missing_death_boss_reset']}")
    if p["miragem_min_level"] > 48:
        issues.append(f"Miragem entry mob level={p['miragem_min_level']} (>48; 10-level cliff from NoZero Lv.44)")
    if not p["boss_p5_fixed"] or not p["boss_p6_fixed"]:
        issues.append(f"BossUniqueItemRules Phase 5/6 mismatch (p5={p['boss_p5_fixed']}, p6={p['boss_p6_fixed']})")
    if issues:
        return ctx.progressive_fail("FAIL_UNTIL_M6", "; ".join(issues), p)
    return TestResult.passed("Phases 3-6 XP curve, spillover, BattleCry guard, telegraphs, boss rewind, Miragem bridge & BossUnique IDs all fixed", p)


def _t1_a13_03(ctx: RunContext) -> TestResult:
    err = _ensure_blender_ok(ctx)
    if err:
        return err
    actors = _list_phase3_to_6_actor_fbxs(ctx)
    unrigged: List[str] = []
    for rel in actors:
        e = ctx.get_blender_entry(rel)
        name = Path(rel).stem
        if not e or not e.get("import_ok"):
            unrigged.append(f"{name}:import_failed")
            continue
        if (
            e.get("armature_count", 0) < 1
            or e.get("bone_count", 0) <= 0
            or e.get("mesh_count", 0) < 1
            or e.get("material_count", 0) < 1
            or e.get("action_count", 0) < 1
            or float(e.get("action_frame_span", 0.0)) < 5.0
            or not e.get("action_has_motion", False)
        ):
            unrigged.append(
                f"{name}(arms={e.get('armature_count')},bones={e.get('bone_count')},acts={e.get('action_count')},motion={e.get('action_has_motion')})"
            )
    ev = {"actor_count": len(actors), "unrigged_count": len(unrigged), "sample": unrigged[:10]}
    if len(actors) < 18 or unrigged:
        return ctx.progressive_fail(
            "FAIL_UNTIL_M6",
            f"{len(unrigged)}/{len(actors)} Phase 3-6 boss/mob/NPC FBXs lack armature or real actions: {unrigged[:5]}",
            ev,
        )
    return TestResult.passed(f"All {len(actors)} Phase 3-6 bosses, mobs, and NPCs are rigged with real animated actions", ev)


def _t1_a13_04(ctx: RunContext) -> TestResult:
    p = ctx.static.audit_phase3_to_6_combat_and_world()
    shield_rel = "Game/Assets/Resources/Models/Weapons/boss_escudo_fornalha_kargos.fbx"
    bgm_rel = "Game/Assets/Resources/Audio/BGM/bgm_selva_vyr.ogg"
    ok_shield, shield_detail = ctx.meta.has_valid_unique_meta(shield_rel)
    bgm = ctx.media.validate_ogg_vorbis(bgm_rel)
    ok_bgm_meta, bgm_meta_detail = ctx.meta.has_valid_unique_meta(bgm_rel)

    issues: List[str] = []
    prim_total = sum(p["worldbuilder_primitives"].values())
    if prim_total > 0:
        issues.append(f"WorldBuilder primitives remain: {p['worldbuilder_primitives']} (total={prim_total})")
    if p["missing_pbr_loaders"]:
        issues.append(f"AssetSlotLoader missing AAAVisualMaterialUpgrader: {p['missing_pbr_loaders']}")
    if p["loader_clamp_violations"]:
        issues.append(f"AssetSlotLoader horizontal clamp >23.5f: {p['loader_clamp_violations']}")
    if not ok_shield:
        issues.append(f"boss_escudo_fornalha_kargos.fbx missing/bad meta: {shield_detail}")
    if not bgm["ok"] or not ok_bgm_meta:
        issues.append(f"bgm_selva_vyr.ogg missing/invalid (vorbis_ok={bgm['ok']}, meta_ok={ok_bgm_meta}: {bgm_meta_detail})")

    ev = {
        "worldbuilder_primitives": p["worldbuilder_primitives"],
        "missing_pbr_loaders": p["missing_pbr_loaders"],
        "loader_clamp_violations": p["loader_clamp_violations"],
        "shield_ok": ok_shield,
        "bgm": bgm,
    }
    if issues:
        return ctx.progressive_fail("FAIL_UNTIL_M6", "; ".join(issues), ev)
    return TestResult.passed("Phases 3-6 WorldBuilders 0 primitives, PBR loaders + <=23.5f clamps, Kargos shield & bgm_selva_vyr.ogg verified", ev)


def _t1_a13_05(ctx: RunContext) -> TestResult:
    return ctx.get_csharp_result("T1-A13-05")


def _t1_a13_06(ctx: RunContext) -> TestResult:
    return ctx.get_csharp_result("T1-A13-06")


# =============================================================================
# Area A14 — Build Compilation, Pure-Core EditMode, Server & GUIA (5 Tests)
# =============================================================================


def _t1_a14_01(ctx: RunContext) -> TestResult:
    build = ctx.csharp.ensure_core_built()
    asm = ctx.static.validate_asmdefs()
    core_asm = asm.get("core_asmdef") or {}
    ev = {
        "file_count": build["file_count"],
        "exit_code": build["exit_code"],
        "error_count": len(build["error_lines"]),
        "warning_count": build["warning_count"],
        "duration_ms": build["duration_ms"],
        "core_asmdef": core_asm,
        "errors": build["error_lines"][:10],
    }
    if not build["ok"] or build["file_count"] < 260:
        return TestResult.failed(
            f"PlanetDiscover.Core Roslyn C# 9.0 compile failed (files={build['file_count']}, exit={build['exit_code']}): {build['error_lines'][:3]}",
            ev,
        )
    if not core_asm.get("noEngineReferences") or core_asm.get("references"):
        return TestResult.failed(f"PlanetDiscover.Core.asmdef violates pure-Core isolation: {core_asm}", ev)
    return TestResult.passed(
        f"PlanetDiscover.Core ({build['file_count']} files) compiled cleanly under Roslyn C# 9.0 in {build['duration_ms']}ms (noEngineReferences=true)",
        ev,
    )


def _t1_a14_02(ctx: RunContext) -> TestResult:
    res = ctx.static.scan_all_csharp9(include_harness=True)
    viols = res["violations"]
    ev = {
        "files_scanned": res["files_scanned"],
        "violation_count": len(viols),
        "sample": viols[:15],
    }
    if res["files_scanned"] < 1250:
        return TestResult.failed(f"Unexpectedly low C# file scan count: {res['files_scanned']}", ev)
    if viols:
        return TestResult.failed(
            f"Found {len(viols)} C# 10+ syntax violation(s) across {res['files_scanned']} files: {viols[:4]}",
            ev,
        )
    return TestResult.passed(f"0 C# 10+ syntax violations across {res['files_scanned']} .cs files (17 rules, including csharp_harness)", ev)


def _t1_a14_03(ctx: RunContext) -> TestResult:
    em = ctx.editmode_result
    if em is None:
        em = ctx.csharp.run_pure_core_editmode()
    if not em.get("compile_ok"):
        return TestResult.errored(
            f"Pure-Core EditMode compilation failed: {em.get('compile_errors', [])[:4]}",
            em,
        )
    if em.get("compile_errors"):
        return TestResult.errored(
            f"Pure-Core EditMode runner error: {em.get('compile_errors', [])[:4]}",
            em,
        )
    ev = {
        "file_count": em["file_count"],
        "total": em["total"],
        "passed": em["passed"],
        "failed": em["failed"],
        "skipped": em["skipped"],
        "failures": em["failures"][:15],
    }
    if em["file_count"] < 33 or em["total"] < 241:
        return TestResult.failed(
            f"Pure-Core EditMode discovery count too low: files={em['file_count']} (need >=33), tests={em['total']} (need >=241)",
            ev,
        )
    if em["failed"] > 0:
        names = [f"{f.get('fixture')}.{f.get('method')}" for f in em["failures"][:6]]
        return TestResult.failed(
            f"Pure-Core EditMode: {em['passed']}/{em['total']} passed, {em['failed']} failed ({', '.join(names)})",
            ev,
        )
    return TestResult.passed(
        f"All {em['passed']}/{em['total']} pure-Core EditMode tests across {em['file_count']} files passed offline",
        ev,
    )


def _t1_a14_04(ctx: RunContext) -> TestResult:
    res = ctx.node.run_node_tests(test_files=None)
    if res["exit_code"] == -1:
        return TestResult.errored(f"Node.js server test execution error: {res['stderr']}", res)
    if not res["ok"] or res["passed"] < 61 or res["failed"] > 0 or res["cancelled"] > 0:
        return TestResult.failed(
            f"Server node --test failed: passed={res['passed']}, failed={res['failed']}, cancelled={res['cancelled']}, exit={res['exit_code']}",
            res,
        )
    return TestResult.passed(
        f"Server Node.js test suite passed 100%: {res['passed']}/{res['tests']} tests across {res['files_count']} files",
        res,
    )


def _t1_a14_05(ctx: RunContext) -> TestResult:
    guia = ctx.static.load_guia_biblioteca()
    required_groups: List[Tuple[str, Tuple[str, ...]]] = [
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
    chk = guia.check_deliverables(required_groups)
    if not chk["all_present"]:
        return ctx.progressive_fail(
            "FAIL_UNTIL_M6",
            f"GUIA_DA_BIBLIOTECA.md missing {len(chk['missing'])}/{len(required_groups)} deliverable entries: {chk['missing']}",
            chk,
        )
    return TestResult.passed(f"GUIA_DA_BIBLIOTECA.md documents all {len(required_groups)} required deliverable groups", chk)


# =============================================================================
# Registration Entry Point (79 Tier 1 Tests: 5,6,5,6,6,5,6,6,6,6,5,6,6,5)
# =============================================================================


def register(registry: SuiteRegistry) -> None:
    specs: List[TestSpec] = [
        # A01 (5)
        TestSpec("T1-A01-01", 1, "A01", ["F02"], "python_meta", "Zero Global GUID Collisions Across Game/Assets/", "FAIL_UNTIL_M1", _t1_a01_01),
        TestSpec("T1-A01-02", 1, "A01", ["F02"], "python_meta", "Zero Missing .meta Files (Assets & Directories)", "FAIL_UNTIL_M1", _t1_a01_02),
        TestSpec("T1-A01-03", 1, "A01", ["F02"], "python_meta", "Zero Orphan .meta Files Across Game/Assets/", "PASS_BASELINE", _t1_a01_03),
        TestSpec("T1-A01-04", 1, "A01", ["F02"], "python_meta", "SecretPlanet 9 Assets Carry Unique GUIDs Separate From planet_1", "FAIL_UNTIL_M1", _t1_a01_04),
        TestSpec("T1-A01-05", 1, "A01", ["F02"], "python_meta", "Official BGM .ogg & 39 Expanded Arsenal Weapon .fbx Carry Valid .meta", "FAIL_UNTIL_M1", _t1_a01_05),
        # A02 (6)
        TestSpec("T1-A02-01", 1, "A02", ["F01"], "python_static", "Complete 165-FBX Modular Equipment Triplet Inventory", "PASS_BASELINE", _t1_a02_01),
        TestSpec("T1-A02-02", 1, "A02", ["F01"], "blender_batch", "All 55 Base Equipment FBXs Are Clean Unrigged Showcase Meshes", "PASS_BASELINE", _t1_a02_02, blender_requests_fn=_blender_req_55_base),
        TestSpec("T1-A02-03", 1, "A02", ["F01"], "blender_batch", "55 Base Equipment FBXs Export Multi-Slot Forged PBR Materials Matching _M", "FAIL_UNTIL_M1", _t1_a02_03, blender_requests_fn=_blender_req_55_base),
        TestSpec(
            "T1-A02-04",
            1,
            "A02",
            ["F01"],
            "blender_batch",
            "Severe Geometry Defects Fixed (cal_t1_lt_espectro & luv_t2_md_vanguarda)",
            "FAIL_UNTIL_M1",
            _t1_a02_04,
            blender_requests=[
                {"path": f"{EQUIPMENT_DIR_REL}/cal_t1_lt_espectro.fbx", "mode": "full"},
                {"path": f"{EQUIPMENT_DIR_REL}/luv_t2_md_vanguarda.fbx", "mode": "full"},
            ],
        ),
        TestSpec("T1-A02-05", 1, "A02", ["F01"], "blender_batch", "All 55 Base Equipment FBXs Match Canonical Upright Orientation & Proportions of _M", "FAIL_UNTIL_M1", _t1_a02_05, blender_requests_fn=_blender_req_55_base_and_m),
        TestSpec("T1-A02-06", 1, "A02", ["F01"], "blender_batch", "110 _M/_F Rigged Equipment FBXs Preserve Armature & Chestplate Bone Weights", "PASS_BASELINE", _t1_a02_06, blender_requests_fn=_blender_req_rigged_equipment_subset),
        # A03 (5)
        TestSpec("T1-A03-01", 1, "A03", ["F03"], "python_meta", "Official GRUPO Video party_formation_bg.mp4 Installed With Unique .meta", "FAIL_UNTIL_M1", _t1_a03_01),
        TestSpec("T1-A03-02", 1, "A03", ["F03"], "ffprobe", "GRUPO Video Media Spec (h264, yuv420p, 16:9 HD, Playable)", "FAIL_UNTIL_M1", _t1_a03_02),
        TestSpec("T1-A03-03", 1, "A03", ["F03"], "ffprobe", "MotherShip Bridge Video Preserved Untouched (>100 KB, H.264)", "PASS_BASELINE", _t1_a03_03),
        TestSpec("T1-A03-04", 1, "A03", ["F03"], "python_static", "PartyFormation3DStage Prioritizes party_formation_bg.mp4 First & Enforces Mute", "PASS_BASELINE", _t1_a03_04),
        TestSpec("T1-A03-05", 1, "A03", ["F03"], "ffprobe", "GRUPO Video Has Non-Blank Animated Frames & Faststart Atom Order", "FAIL_UNTIL_M1", _t1_a03_05),
        # A04 (6)
        TestSpec("T1-A04-01", 1, "A04", ["F04"], "python_static", "Tutorial Blur Shader Never Erases HUD Outside Spotlight (TUT-1)", "FAIL_UNTIL_M1", _t1_a04_01),
        TestSpec("T1-A04-02", 1, "A04", ["F04"], "python_static", "Tutorial Spotlight Cutout Handles D3D11/Vulkan UV Y-Flip (TUT-2)", "FAIL_UNTIL_M1", _t1_a04_02),
        TestSpec("T1-A04-03", 1, "A04", ["F04"], "python_static", "Tutorial Blur Removes Synchronous URP Camera.Render() Hitch & 16:9 RT Stretch (TUT-3/TUT-4)", "FAIL_UNTIL_M1", _t1_a04_03),
        TestSpec("T1-A04-04", 1, "A04", ["F04"], "python_static", "PartnerAiTutorialOverlay Migrated to AAA UI Toolkit Theme (TUT-5)", "FAIL_UNTIL_M1", _t1_a04_04),
        TestSpec("T1-A04-05", 1, "A04", ["F04"], "python_static", "ResolveTargetSceneForSession Explicitly Routes Scene_AureaNexo & Scene_Hangar_360", "FAIL_UNTIL_M1", _t1_a04_05),
        TestSpec("T1-A04-06", 1, "A04", ["F04", "F15", "F16", "F17", "F19", "F22"], "python_static", "Global Runtime InteractableVisualGuard.VerifyRuntime* Coverage Across ALL Playable Scenes", "FAIL_UNTIL_M6", _t1_a04_06),
        # A05 (6)
        TestSpec("T1-A05-01", 1, "A05", ["F05"], "python_static", "All 19 Weapon Types/Subtypes Resolve >=3 Distinct Basic Attack Clips", "FAIL_UNTIL_M2", _t1_a05_01),
        TestSpec("T1-A05-02", 1, "A05", ["F05"], "python_meta", "Every Referenced Weapon Attack & Stance Clip Exists on Disk With Valid Humanoid .meta", "FAIL_UNTIL_M2", _t1_a05_02),
        TestSpec("T1-A05-03", 1, "A05", ["F05"], "csharp_core_e2e", "Visual 3-Step Basic Attack Cycling Decoupled From <1.4x ComboLength Lock", "FAIL_UNTIL_M2", _t1_a05_03, csharp_id="T1-A05-03"),
        TestSpec("T1-A05-04", 1, "A05", ["F05"], "python_static", "Weapon Basic Combos Prioritize Equipped WeaponKind Over Arcana Override + M/F Variants", "FAIL_UNTIL_M2", _t1_a05_04),
        TestSpec("T1-A05-05", 1, "A05", ["F05"], "csharp_core_e2e+python_static", "Purged Forbidden 'blessing' Clip & Fixed Ranged PreferredClipHint", "FAIL_UNTIL_M2", _t1_a05_05, csharp_id="T1-A05-05"),
        TestSpec("T1-A05-06", 1, "A05", ["F05"], "blender_batch", "Weapon Basic Attack FBXs Contain Valid 65-Bone Humanoid Armature & Real Motion", "FAIL_UNTIL_M2", _t1_a05_06, blender_requests_fn=_blender_req_weapon_combos),
        # A06 (5)
        TestSpec("T1-A06-01", 1, "A06", ["F06"], "csharp_core_e2e", "All 22 Arcana Classes Have Valid Profiles, Distinct M/F Stances & Valid 3-Phase Timings", "PASS_BASELINE", _t1_a06_01, csharp_id="T1-A06-01"),
        TestSpec("T1-A06-02", 1, "A06", ["F06"], "csharp_core_e2e", "Zero Intra-Class Animation Repetition Across ALL Active Skills of All 22 Arcana Classes", "FAIL_UNTIL_M2", _t1_a06_02, csharp_id="T1-A06-02"),
        TestSpec("T1-A06-03", 1, "A06", ["F06"], "csharp_core_e2e", "M/F Gender Differentiation Across All 22 Arcana Class Skills & Combos", "FAIL_UNTIL_M2", _t1_a06_03, csharp_id="T1-A06-03"),
        TestSpec("T1-A06-04", 1, "A06", ["F07"], "python_meta", "Dedicated Casting Time Channel-Loop (loopTime: 1) & Apex Release (loopTime: 0) Clips Exist", "FAIL_UNTIL_M2", _t1_a06_04),
        TestSpec("T1-A06-05", 1, "A06", ["F07"], "python_static", "HeroAnimationController Exposes Casting Time Lifecycle Hooks", "FAIL_UNTIL_M2", _t1_a06_05),
        # A07 (6)
        TestSpec("T1-A07-01", 1, "A07", ["F10"], "csharp_core_e2e", "SkillCastRules.ResolveSpec Classifies Instant vs Cast-Time Skills Accurately", "FAIL_UNTIL_M3", _t1_a07_01, csharp_id="T1-A07-01"),
        TestSpec("T1-A07-02", 1, "A07", ["F10"], "csharp_core_e2e", "SkillCastRules.ComputeEffectiveCastSeconds Scales With DEX, Speed, Haste & Slow", "FAIL_UNTIL_M3", _t1_a07_02, csharp_id="T1-A07-02"),
        TestSpec("T1-A07-03", 1, "A07", ["F10"], "csharp_core_e2e", "SkillCastRules.TryAdvanceCast Completes Cast & Refunds MP/CD on Interrupt", "FAIL_UNTIL_M3", _t1_a07_03, csharp_id="T1-A07-03"),
        TestSpec("T1-A07-04", 1, "A07", ["F11"], "csharp_core_e2e", "All 8 Canonical Physics-Defying Casting Time Spells Registered", "FAIL_UNTIL_M3", _t1_a07_04, csharp_id="T1-A07-04"),
        TestSpec("T1-A07-05", 1, "A07", ["F11"], "csharp_core_e2e", "Unlock Droughts Closed (+2 Skills/Class, Protagonist, Legendaries) & Role-Differentiated Power", "FAIL_UNTIL_M3", _t1_a07_05, csharp_id="T1-A07-05"),
        TestSpec("T1-A07-06", 1, "A07", ["F10"], "python_static", "PlayerCastBarHud, SfxBus Cast Events & Khar-Dûn Cast Integration Wired", "FAIL_UNTIL_M3", _t1_a07_06),
        # A08 (6)
        TestSpec("T1-A08-01", 1, "A08", ["F12"], "csharp_core_e2e", "SkillVfxArchetypeCatalog Expanded From 12 -> >=24 Distinct Archetypes", "FAIL_UNTIL_M3", _t1_a08_01, csharp_id="T1-A08-01"),
        TestSpec("T1-A08-02", 1, "A08", ["F12"], "csharp_core_e2e", "Zero Intra-Class VFX Archetype Duplicates & Anti-Tornado/Height/Alpha/Emission Caps", "PASS_BASELINE", _t1_a08_02, csharp_id="T1-A08-02"),
        TestSpec("T1-A08-03", 1, "A08", ["F12"], "blender_batch+python_static", ">=20 Non-Banned AAA 3D VFX FBXs Exist on Disk With Clean Blender Geometry", "FAIL_UNTIL_M3", _t1_a08_03, blender_requests_fn=_blender_req_vfx_meshes),
        TestSpec("T1-A08-04", 1, "A08", ["F12"], "python_static", "Zero PrimitiveType Spawns in AetherMagicArtEffect3DController*.cs & 3D Meshes in SkillWorldVfx", "FAIL_UNTIL_M3", _t1_a08_04),
        TestSpec("T1-A08-05", 1, "A08", ["F11"], "csharp_core_e2e+python_static", "100% Skill Icon Coverage & Zero Intra-Class Icon MD5 Collisions", "FAIL_UNTIL_M3", _t1_a08_05, csharp_id="T1-A08-05"),
        TestSpec("T1-A08-06", 1, "A08", ["F12"], "python_static", "58 URP VFX Shaders Intact (Including Spacetime/Gravity/Wormhole Suite)", "PASS_BASELINE", _t1_a08_06),
        # A09 (6)
        TestSpec("T1-A09-01", 1, "A09", ["F08"], "csharp_core_e2e", "Strict Monotonic Enemy HP, DEF & XP Curve Across Lv. 1->100 (No Lv. 10->11 Cliff)", "FAIL_UNTIL_M3", _t1_a09_01, csharp_id="T1-A09-01"),
        TestSpec("T1-A09-02", 1, "A09", ["F08"], "csharp_core_e2e", "Fluid Solo ARPG TTK Across All 4 Difficulty Bands (Eliminates 92.4s Lv. 10 Spike)", "FAIL_UNTIL_M3", _t1_a09_02, csharp_id="T1-A09-02"),
        TestSpec("T1-A09-03", 1, "A09", ["F08"], "python_static", "ApplyCurveTo Preserves 100% Equipment/Buff HP & MP Bonuses & Syncs BaseMag", "FAIL_UNTIL_M3", _t1_a09_03),
        TestSpec("T1-A09-04", 1, "A09", ["F08"], "csharp_core_e2e", "RegularMonsterHitDamage = 1 Scoped Strictly to Lv. 1-2 Parity; Lv. 3+ Deals Scaled Damage", "FAIL_UNTIL_M3", _t1_a09_04, csharp_id="T1-A09-04"),
        TestSpec("T1-A09-05", 1, "A09", ["F09"], "csharp_core_e2e", "Equipment Drop Tiers Aligned Within 2-Level Preview of SixTierEquipmentCatalog.RequiredLevel", "FAIL_UNTIL_M3", _t1_a09_05, csharp_id="T1-A09-05"),
        TestSpec("T1-A09-06", 1, "A09", ["F09"], "csharp_core_e2e", "Free Combat Auto-Enhance Capped at +3 (+4..+17 Via Forge) & Re-Curved T6 Forge Cost", "FAIL_UNTIL_M3", _t1_a09_06, csharp_id="T1-A09-06"),
        # A10 (6)
        TestSpec("T1-A10-01", 1, "A10", ["F13"], "python_static", "Space Flight Enforces Story/Level/Warp/Shield Landing Gates on Phases 3-6 & Scales Space XP", "FAIL_UNTIL_M4", _t1_a10_01),
        TestSpec("T1-A10-02", 1, "A10", ["F13"], "csharp_core_e2e", "ShipUniqueSkillCatalog Eliminates 21/72 Icon Reuse (72/72 Distinct Icons on Disk)", "FAIL_UNTIL_M4", _t1_a10_02, csharp_id="T1-A10-02"),
        TestSpec("T1-A10-03", 1, "A10", ["F13"], "python_static", "MotherShip Stale Prompts Fixed (+0->+17, Convés 1·2·3·4) & Space Colonization Saved", "FAIL_UNTIL_M4", _t1_a10_03),
        TestSpec(
            "T1-A10-04",
            1,
            "A10",
            ["F13"],
            "blender_batch+python_static",
            "3 Legacy Enemy Ships Upgraded to AAA Geometry & Space Primitive Placeholders Replaced",
            "FAIL_UNTIL_M4",
            _t1_a10_04,
            blender_requests=[
                {"path": f"{ENEMY_SHIPS_DIR_REL}/enemy_void_interceptor.fbx", "mode": "light"},
                {"path": f"{ENEMY_SHIPS_DIR_REL}/enemy_archon_cruiser.fbx", "mode": "light"},
                {"path": f"{ENEMY_SHIPS_DIR_REL}/enemy_leviathan_dreadnought.fbx", "mode": "light"},
            ],
        ),
        TestSpec("T1-A10-05", 1, "A10", ["F14"], "csharp_core_e2e", "CosmicMapPathMinigameSystem Implements Exact 5% Trigger, 4x8 Board & 5/5 Unlock", "FAIL_UNTIL_M4", _t1_a10_05, csharp_id="T1-A10-05"),
        TestSpec(
            "T1-A10-06",
            1,
            "A10",
            ["F14"],
            "csharp_core_e2e+python_static+blender_batch",
            "Secret Planet (planet_secret_aether) Wired Into SpaceFlight3D, Clean Mesh & 7-Texture Rule Enforced",
            "FAIL_UNTIL_M4",
            _t1_a10_06,
            csharp_id="T1-A10-06",
            blender_requests=[
                {"path": "Game/Assets/Resources/Models/Planets/planet_secret_aether.fbx", "mode": "full"},
            ],
        ),
        # A11 (5)
        TestSpec("T1-A11-01", 1, "A11", ["F15"], "python_static", "Terra Nova Replaces Raw Cube Tiles & Bridges With AAA Blender Modular Meshes", "FAIL_UNTIL_M4", _t1_a11_01),
        TestSpec("T1-A11-02", 1, "A11", ["F16"], "python_static+ffprobe", "Aurea Nexo Contracts Persisted Per Session (Zero static HashSet), NPC Dialogue UI & BGM", "FAIL_UNTIL_M4", _t1_a11_02),
        TestSpec("T1-A11-03", 1, "A11", ["F16"], "csharp_core_e2e+python_meta", "Aurea Nexo 9 Star Districts, 14 Interactable Portals & 62 Real 3D Assets Intact", "PASS_BASELINE", _t1_a11_03, csharp_id="T1-A11-03"),
        TestSpec("T1-A11-04", 1, "A11", ["F17"], "blender_batch+python_static+ffprobe", "Dream World AAA 3D Assets & Real Nightmare Boss Replace Raw Spheres/Cubes", "FAIL_UNTIL_M4", _t1_a11_04, blender_requests_fn=_blender_req_dream_assets),
        TestSpec("T1-A11-05", 1, "A11", ["F17"], "python_static", "Dream World Beam-to-Ship Clears DreamWorldState.Ticket (No Deck 3 Override)", "FAIL_UNTIL_M4", _t1_a11_05),
        # A12 (6)
        TestSpec("T1-A12-01", 1, "A12", ["F18"], "python_static", "Phase 1 (Khar-Dûn) Cenarios A/B/C Integrity & Legacy Primitive/Prop Cleanup", "FAIL_UNTIL_M5", _t1_a12_01),
        TestSpec("T1-A12-02", 1, "A12", ["F19"], "python_static", "Phase 2 (Vael-Mora) Builds All 12 Missing SlotOrPrim Prefabs & Replaces Capsule Sage Statue", "FAIL_UNTIL_M5", _t1_a12_02),
        TestSpec("T1-A12-03", 1, "A12", ["F19"], "python_static", "Phase 2 (Vael-Mora) Implements IWorldInteractable & Runtime InteractableVisualGuard", "FAIL_UNTIL_M5", _t1_a12_03),
        TestSpec("T1-A12-04", 1, "A12", ["F20"], "python_static", "Vael-Mora Boss 4 Drops Correct vaelmora_boss_vael, Fixes Double Grant & Awards Boss XP/Dust", "FAIL_UNTIL_M5", _t1_a12_04),
        TestSpec("T1-A12-05", 1, "A12", ["F20"], "python_static", "Vael-Mora Mob Kills Enforce LevelGapRewardPolicy, Scaled JP & Casting Time/24+ VFX", "FAIL_UNTIL_M5", _t1_a12_05),
        TestSpec("T1-A12-06", 1, "A12", ["F20"], "csharp_core_e2e", "Vael-Mora Pure-Core Boss Fights, 5-Round Tribunal & Diplomacy Consequences", "PASS_BASELINE", _t1_a12_06, csharp_id="T1-A12-06"),
        # A13 (6)
        TestSpec("T1-A13-01", 1, "A13", ["F21"], "python_static", "Shared IWorldCombatHost & UnifiedWorldCombatService Wired Into ALL 4 Phases (3-6)", "FAIL_UNTIL_M6", _t1_a13_01),
        TestSpec("T1-A13-02", 1, "A13", ["F21"], "python_static", "Phases 3-6 Fix XP Drought, Spillover Triple-Dip, Cry Spam, Telegraphs & Boss Reset", "FAIL_UNTIL_M6", _t1_a13_02),
        TestSpec("T1-A13-03", 1, "A13", ["F22"], "blender_batch", "Phase 3-6 Bosses, Mobs & NPCs Are Rigged & Animated (armatures >=1, Real Actions)", "FAIL_UNTIL_M6", _t1_a13_03, blender_requests_fn=_blender_req_phase3_to_6_actors),
        TestSpec("T1-A13-04", 1, "A13", ["F22"], "python_static+ffprobe", "Phase 3-6 Replace 56 WorldBuilder Primitives, Bind PBR Maps, Add Kargos Shield & Selva Vyr BGM", "FAIL_UNTIL_M6", _t1_a13_04),
        TestSpec("T1-A13-05", 1, "A13", ["F23"], "csharp_core_e2e", "Phases 3-6 Genuine Multi-Step Interactive Enigmas (Manometer, Harmonic, Causal Chess, Pollination)", "FAIL_UNTIL_M6", _t1_a13_05, csharp_id="T1-A13-05"),
        TestSpec("T1-A13-06", 1, "A13", ["F21", "F23"], "csharp_core_e2e", "Phases 3-6 Progress State, 3-Way Moral Dilemmas & Serialization Round-Trip", "PASS_BASELINE", _t1_a13_06, csharp_id="T1-A13-06"),
        # A14 (5)
        TestSpec("T1-A14-01", 1, "A14", ["F24"], "csharp_core_e2e", "PlanetDiscover.Core Compiles Cleanly Under Roslyn C# 9.0 (0 Errors, 0 UnityEngine Refs)", "PASS_BASELINE", _t1_a14_01),
        TestSpec("T1-A14-02", 1, "A14", ["F24"], "python_static", "Zero C# 10+ Syntax Across ALL .cs Files in Game/Assets/Scripts, Tests & csharp_harness", "PASS_BASELINE", _t1_a14_02),
        TestSpec("T1-A14-03", 1, "A14", ["F24"], "csharp_editmode", "All Pure-Core EditMode Test Suites (>=33 Files / >=241 Tests) Pass Offline", "PASS_BASELINE", _t1_a14_03),
        TestSpec("T1-A14-04", 1, "A14", ["F24"], "node_server", "Online Server Node.js Test Suite (Server/tests/*.test.mjs) Passes 100% (>=61 Tests)", "PASS_BASELINE", _t1_a14_04),
        TestSpec("T1-A14-05", 1, "A14", ["F24"], "python_static", "GUIA_DA_BIBLIOTECA.md Synchronized With All New Deliverables", "FAIL_UNTIL_M6", _t1_a14_05),
    ]
    for spec in specs:
        registry.add(spec)
