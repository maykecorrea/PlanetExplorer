"""Tier 3 — Cross-Feature Pairwise Interaction Tests.

18 genuinely distinct cross-feature pairwise tests verifying interactions across multiple
Feature Areas and repository artifacts (FBX, .meta, Materials, Blender 3D, C# Catalog/Driver/Tests).
"""

import math
import os
from typing import Any, Dict, List

from common.cache_context import (
    E2ECacheContext,
    TestResult,
    check_phantom_weapon_grip,
    sha256_file,
    validate_leaving_idle_cases,
    validate_pole_carry_cases,
)
from common.constants import (
    CIBERMONGE_FILES_SHA256,
    EXCLUDED_CLASS_ID,
    TECELA_NEON_IDENTITY,
    THRESHOLDS as T,
    ClassSpec,
)
from common.fbx_binary_parser import compare_bones_to_reference, compute_band_l2_distance
from common.meta_and_assets import compute_albedo_mean_rgb


def _res(
    test_id: str,
    fa: str,
    title: str,
    failures: List[str],
    summary_ok: str,
    metrics: Dict[str, Any],
) -> TestResult:
    passed = len(failures) == 0
    summary = summary_ok if passed else f"{len(failures)} failure(s): " + "; ".join(failures[:3])
    return TestResult(
        test_id=test_id,
        tier=3,
        feature_area=fa,
        title=title,
        passed=passed,
        summary=summary,
        failures=failures,
        metrics=metrics,
    )


def _bm_ok(bm: Dict[str, Any], cid: str, failures: List[str]) -> bool:
    d = bm.get(cid)
    if not d or "error" in d:
        failures.append(f"{cid}: Blender metric error: {d.get('error') if d else 'missing'}")
        return False
    return True


def _vec3_dist(a, b) -> float:
    return math.sqrt((a[0] - b[0]) ** 2 + (a[1] - b[1]) ** 2 + (a[2] - b[2]) ** 2)


def _vec3_angle_deg(a, b) -> float:
    la = math.sqrt(a[0] ** 2 + a[1] ** 2 + a[2] ** 2)
    lb = math.sqrt(b[0] ** 2 + b[1] ** 2 + b[2] ** 2)
    if la < 1e-6 or lb < 1e-6:
        return 180.0
    dot = max(-1.0, min(1.0, (a[0] * b[0] + a[1] * b[1] + a[2] * b[2]) / (la * lb)))
    return math.degrees(math.acos(dot))


def _target_specs(ctx: E2ECacheContext) -> List[ClassSpec]:
    return [c for c in ctx.selected_classes if not c.excluded]


def run_tier3(ctx: E2ECacheContext) -> List[TestResult]:
    results: List[TestResult] = []
    specs = ctx.selected_classes
    bm = ctx.get_blender_metrics()
    dn = ctx.get_dotnet_report()
    dn_data = dn.get("data", {}) if dn.get("exec_ok") else {}

    # T3_PW_01: FA04 x FA05 — Clean Mesh Topology Coupled with Peak-Motion Deformation
    fails, met = [], {}
    for c in specs:
        if not _bm_ok(bm, c.class_id, fails):
            continue
        mf = ctx.get_model_fbx(c.class_id)
        g = mf.get("geometry") or {}
        if not g or "non_manifold_ratio_pct" not in g:
            fails.append(f"{c.class_id}: missing/corrupt FBX mesh geometry")
            met[c.class_id] = {"nm_pct": None}
            continue
        nm_pct = round(g["non_manifold_ratio_pct"], 2)
        fp = str(bm[c.class_id]["animation"]["peak_motion_frame"])
        pf = bm[c.class_id]["posed_mesh"]["per_frame"].get(fp, {})
        met[c.class_id] = {"nm_pct": nm_pct, "f_peak": int(fp), "peak_stretch": pf.get("max_stretch"), "peak_gt4": pf.get("edges_gt_4_0x")}
        if c.excluded:
            if nm_pct > T["nm_ratio_ref_max"]:
                fails.append(f"{c.class_id}: ref nm_pct={nm_pct}% > 9%")
        else:
            if nm_pct > T["nm_ratio_target_max"] or pf.get("max_stretch", 99) >= T["max_stretch_target"] or pf.get("edges_gt_4_0x", 99) > 0:
                fails.append(f"{c.class_id}: Mesh x Peak-Stretch failed (nm={nm_pct}%, peak f{fp} stretch={pf.get('max_stretch')}x, >4x={pf.get('edges_gt_4_0x')})")
    results.append(_res("T3_PW_01", "FA04xFA05", "Mesh Topology x Peak-Motion Deformation Coupling", fails, "Clean topology holds under peak-motion deformation", met))

    # T3_PW_02: FA05 x FA08 — Peak-Motion Excursion x Arm-Torso Clipping & Collapse
    fails, met = [], {}
    for c in specs:
        if not _bm_ok(bm, c.class_id, fails):
            continue
        an = bm[c.class_id]["animation"]
        fp = str(an["peak_motion_frame"])
        pf = bm[c.class_id]["posed_mesh"]["per_frame"].get(fp, {})
        he = max(an["rh_exc_excl_f1_mm"], an["lh_exc_excl_f1_mm"])
        met[c.class_id] = {"f_peak": int(fp), "hand_exc_mm": he, "clip": pf.get("arm_torso_clip_verts"), "lt_0_4x": pf.get("edges_lt_0_4x")}
        if c.excluded:
            if pf.get("arm_torso_clip_verts", 99) > T["arm_torso_clip_max"]:
                fails.append(f"{c.class_id}: ref clip={pf.get('arm_torso_clip_verts')} > 15")
        else:
            if he < T["hand_exc_mm_target_min"] or pf.get("arm_torso_clip_verts", 99) > T["arm_torso_clip_max"] or pf.get("edges_lt_0_4x", 99) > T["edges_lt_0_4x_target_max"]:
                fails.append(f"{c.class_id}: Living-Motion x Deformation failed (hand_exc={he:.1f}mm, clip={pf.get('arm_torso_clip_verts')}, <0.4x={pf.get('edges_lt_0_4x')})")
    results.append(_res("T3_PW_02", "FA05xFA08", "Living Motion Peak Frame x Arm-Torso Clipping & Edge Collapse", fails, "Living motion peaks without arm-torso clipping or edge collapse", met))

    # T3_PW_03: FA07 x FA09 — Idle FBX Take Span x Unity .fbx.meta Clip Range Sync
    fails, met = [], {}
    for c in specs:
        ib = ctx.get_idle_fbx(c.class_id)
        im = ctx.get_idle_meta(c.class_id)
        tk = ib["primary_take_local_frames"]
        cl = im["clip"]
        met[c.class_id] = {"fbx_take": [ib["primary_take_name"], tk], "meta_clip": [cl.get("takeName"), cl.get("firstFrame"), cl.get("lastFrame")]}
        if (
            ib["primary_take_name"] != cl.get("takeName")
            or not tk
            or abs(tk[0] - (cl.get("firstFrame") or -1)) > 0.05
            or abs(tk[1] - (cl.get("lastFrame") or -1)) > 0.05
            or abs(tk[0] - 1.0) > 0.05
            or abs(tk[1] - 204.0) > 0.05
        ):
            fails.append(f"{c.class_id}: FBX Take {ib['primary_take_name']}{tk} != .meta {cl.get('takeName')}({cl.get('firstFrame')},{cl.get('lastFrame')})")
    results.append(_res("T3_PW_03", "FA07xFA09", "Idle FBX Take Span x Unity .fbx.meta Clip Range Synchronization", fails, "FBX takes and Unity .fbx.meta clip ranges 100% synchronized", met))

    # T3_PW_04: FA04 x FA09 — Model FBX Effective Scale x Idle FBX Effective Scale x 78-Bone .meta Sync
    fails, met = [], {}
    for c in specs:
        mf = ctx.get_model_fbx(c.class_id)
        ib = ctx.get_idle_fbx(c.class_id)
        sy = ctx.get_bone_sync(c.class_id)
        ms = mf.get("effective_scale", mf["armature_scale"])
        is_eff = ib["effective_scale"]
        sdiff = abs(ms - is_eff)
        met[c.class_id] = {"model_eff_scale": round(ms, 6), "idle_eff_scale": round(is_eff, 6), "scale_diff": round(sdiff, 6), "meta_drift_mm": round(sy["max_drift_mm"], 4)}
        if sdiff > 0.0005 or sy["checked_bones"] != 78 or sy["max_drift_mm"] > T["meta_sync_mm_max"]:
            fails.append(f"{c.class_id}: scale/sync mismatch model_eff={ms:.5f} vs idle_eff={is_eff:.5f} (diff={sdiff:.5f}), meta_drift={sy['max_drift_mm']:.3f}mm")
    results.append(_res("T3_PW_04", "FA04xFA09", "Model FBX Effective Scale x Idle Effective Scale x 78-Bone .fbx.meta Sync", fails, "Model scale, idle effective scale, and 78-bone meta all aligned", met))

    # T3_PW_05: FA08 x FA09 — Blender Idle Cycle x C# Catalog Bilateral HandTargets (-x, z, -y) (< 15 mm & < 4 deg L+R)
    fails, met = [], {}
    if not dn.get("exec_ok"):
        fails.append("dotnet harness failed")
    else:
        entries = dn_data["catalog"]["entries"]
        for c in specs:
            if not _bm_ok(bm, c.class_id, fails):
                continue
            ce = entries.get(c.class_id)
            if not ce:
                fails.append(f"{c.class_id}: missing in C# catalog")
                continue
            samples = bm[c.class_id].get("unity_hand_samples") or {}
            best_score = float("inf")
            best_info = None
            for fr_s, hs in samples.items():
                dr = _vec3_dist(hs["r_pos"], ce["r_hand_pos"]) * 1000.0
                dl = _vec3_dist(hs["l_pos"], ce["l_hand_pos"]) * 1000.0
                ang_r = _vec3_angle_deg(hs["r_up"], ce["r_hand_up"])
                ang_l = _vec3_angle_deg(hs["l_up"], ce["l_hand_up"])
                sc = max(dr, dl) + 2.0 * max(ang_r, ang_l)
                if sc < best_score:
                    best_score = sc
                    best_info = {
                        "frame": int(fr_s),
                        "r_err_mm": round(dr, 2),
                        "l_err_mm": round(dl, 2),
                        "r_up_deg": round(ang_r, 2),
                        "l_up_deg": round(ang_l, 2),
                    }
            met[c.class_id] = best_info
            if not best_info:
                fails.append(f"{c.class_id}: empty unity_hand_samples from Blender worker")
            elif (
                max(best_info["r_err_mm"], best_info["l_err_mm"]) > T["hand_target_pos_mm_max"]
                or max(best_info["r_up_deg"], best_info["l_up_deg"]) > T["hand_target_up_deg_max"]
            ):
                fails.append(
                    f"{c.class_id}: C# HandTargets diverge from Blender cycle "
                    f"(best @ f{best_info['frame']}: R={best_info['r_err_mm']}mm, L={best_info['l_err_mm']}mm, "
                    f"RUp={best_info['r_up_deg']}deg, LUp={best_info['l_up_deg']}deg)"
                )
    results.append(_res("T3_PW_05", "FA08xFA09", "Blender Idle Cycle x C# Catalog Bilateral HandTargets (-x, z, -y) (< 15 mm & < 4 deg L+R)", fails, "All C# bilateral HandTargets match Blender idle hand trajectories within 15 mm & 4 deg", met))

    # T3_PW_06: FA08 x FA09 — Living FBX Clip x Live CharacterIdlePersonalityDriver Double-Motion Coupling
    fails, met = [], {}
    if not dn.get("exec_ok"):
        fails.append("dotnet harness failed")
    else:
        probes = dn_data.get("driver_probes", {})
        for c in specs:
            if not _bm_ok(bm, c.class_id, fails):
                continue
            an = bm[c.class_id]["animation"]
            pr = probes.get(c.class_id)
            if not pr or "error" in pr:
                fails.append(f"{c.class_id}: live driver probe error: {pr.get('error') if pr else 'missing'}")
                continue
            met[c.class_id] = {"fbx_active_bones": an["active_bones_excl_f1"], "fbx_head_deg": an["head_mot_excl_f1_deg"], "drv_hip_mm": pr.get("max_hip_disp_mm"), "drv_head_deg": pr.get("max_head_rot_deg")}
            if c.excluded:
                if pr.get("max_head_rot_deg", 0) <= T["driver_ref_head_deg_min"]:
                    fails.append(f"cibermonge: legacy clip requires live driver motion (got {pr.get('max_head_rot_deg')} deg)")
            else:
                if an["active_bones_excl_f1"] < T["active_bones_target_min"] or an["head_mot_excl_f1_deg"] < T["head_mot_target_min"]:
                    fails.append(f"{c.class_id}: FBX clip lacks living motion (bones={an['active_bones_excl_f1']}, head={an['head_mot_excl_f1_deg']}deg)")
                if pr.get("max_hip_disp_mm", 99) > T["driver_target_hip_mm_max"] or pr.get("max_head_rot_deg", 99) > T["driver_target_rot_deg_max"]:
                    fails.append(f"{c.class_id}: Unity driver double-stacks on top of clip (hip={pr.get('max_hip_disp_mm')}mm, head={pr.get('max_head_rot_deg')}deg)")
    results.append(_res("T3_PW_06", "FA08xFA09", "Living FBX Clip x Live CharacterIdlePersonalityDriver Coordination", fails, "Living motion cleanly owned by FBX clip with zero PlayMode double-stacking", met))

    # T3_PW_07: FA01 x FA08 — Grounded Mesh Feet x Foot-IK Slide x Catalog LevitateMeters Coupling
    fails, met = [], {}
    if not dn.get("exec_ok"):
        fails.append("dotnet harness failed")
    else:
        entries = dn_data["catalog"]["entries"]
        for c in specs:
            if not _bm_ok(bm, c.class_id, fails):
                continue
            ce = entries.get(c.class_id)
            if not ce:
                fails.append(f"{c.class_id}: missing in C# catalog (cannot verify LevitateMeters)")
                continue
            pm = bm[c.class_id]["posed_mesh"]
            an = bm[c.class_id]["animation"]
            fzl, fzr = pm["foot_zmin_l_mm"]["mean"], pm["foot_zmin_r_mm"]["mean"]
            sl = max(an["foot_slide_l_mm"], an["foot_slide_r_mm"])
            lev = max(abs(ce["levitate_meters"]), abs(ce["fallback_levitate_meters"]))
            met[c.class_id] = {"foot_z_mm": [fzl, fzr], "slide_mm": sl, "lev_m": lev}
            if not (T["foot_zmin_mm_min"] <= fzl <= T["foot_zmin_mm_max"] and T["foot_zmin_mm_min"] <= fzr <= T["foot_zmin_mm_max"]) or sl > T["foot_slide_mm_max"] or lev > 1e-5:
                fails.append(f"{c.class_id}: Grounding coupling failed (foot_z=({fzl:+.1f},{fzr:+.1f})mm, slide={sl:.1f}mm, lev={lev}m)")
    results.append(_res("T3_PW_07", "FA01xFA08", "Grounded Mesh Feet x All-204-Frame Foot-IK Slide x C# LevitateMeters", fails, "Zero foot float, slide, or levitation across Blender & Unity", met))

    # T3_PW_08: FA01 x FA02 x FA03 — 3-Axis Simultaneous Posture Coherence (Front x Side x Back)
    fails, met = [], {}
    for c in specs:
        if not _bm_ok(bm, c.class_id, fails):
            continue
        p = bm[c.class_id]["posture"]
        front_ok = abs(p["hips_yaw_delta_deg"]["mean"]) <= T["hips_yaw_mean_max"] and abs(p["hips_x_cm"]["mean"]) <= T["hips_x_mean_cm_max"]
        side_ok = (
            T["torso_lean_delta_min"] <= p["torso_lean_delta_deg"]["mean"] <= T["torso_lean_delta_max"]
            and T["spine2_pitch_delta_mean_min"] <= p["spine2_pitch_delta_deg"]["mean"] <= T["spine2_pitch_delta_mean_max"]
            and T["head_pitch_mean_min"] <= p["head_pitch_deg"]["mean"] <= T["head_pitch_mean_max"]
            and T["knee_mean_min"] <= p["knee_l_deg"]["mean"] <= T["knee_mean_max"]
            and T["knee_mean_min"] <= p["knee_r_deg"]["mean"] <= T["knee_mean_max"]
        )
        back_ok = abs(p["spine_twist_deg"]["mean"]) <= T["spine_twist_mean_max"]
        met[c.class_id] = {"front_ok": front_ok, "side_ok": side_ok, "back_ok": back_ok}
        if not (front_ok and side_ok and back_ok):
            fails.append(f"{c.class_id}: 3-axis posture incoherent (front={front_ok}, side={side_ok}, back={back_ok})")
    results.append(_res("T3_PW_08", "FA01xFA02xFA03", "3-Axis Coupled Posture Coherence (Front x Side x Back Simultaneously)", fails, "All selected classes pass Front, Side, and Back alignment simultaneously", met))

    # T3_PW_09: FA06 x FA09 — Unarmed Showcase Stage x Combat Weapon Loadouts x EditMode Test Hygiene
    fails, met = [], {}
    if not dn.get("exec_ok"):
        fails.append("dotnet harness failed")
    else:
        sw = dn_data["stage"]["show_weapons_on_stage"]
        wpn = dn_data["weapons"]
        entries = dn_data["catalog"]["entries"]
        th = dn_data["test_hygiene"]
        met = {
            "show_weapons": sw,
            "weapons_used": wpn["used_count"],
            "pole_cases": [p["profile_id"] for p in th.get("pole_carry_cases", [])],
            "leaving_cases": th.get("leaving_idle_profiles", []),
        }
        if sw is not False:
            fails.append("ShowWeaponsOnStage is not False")
        if (
            wpn["calibrated_count"] != 23
            or wpn["used_count"] != 23
            or wpn["missing_fbx"]
            or wpn["unmapped_profiles"]
            or wpn["invalid_weapon_refs"]
            or wpn["unused_weapons"]
        ):
            fails.append(
                f"Combat 23/23 weapon loadouts broken: cal={wpn['calibrated_count']}, used={wpn['used_count']}, "
                f"missing={wpn['missing_fbx']}, unmapped={wpn['unmapped_profiles']}, invalid={wpn['invalid_weapon_refs']}, unused={wpn['unused_weapons']}"
            )
        if not ctx.is_calibration:
            for c in _target_specs(ctx):
                if not entries.get(c.class_id, {}).get("blade_dir_is_zero", False):
                    fails.append(f"{c.class_id}: AuthoredBladeDir non-zero")
        fails.extend(validate_pole_carry_cases(th, ctx.is_calibration))
        fails.extend(validate_leaving_idle_cases(th, ctx.is_calibration))
    results.append(_res("T3_PW_09", "FA06xFA09", "Unarmed Stage Showcase x Combat Weapon Loadouts x EditMode Test Hygiene", fails, "Stage weapon-free while combat weapons and EditMode tests remain intact", met))

    # T3_PW_10: FA04 x FA09 — 5-Hop Visual Guard Chain (FBX Mat -> .meta -> URP .mat -> PBR PNGs + 10/10 VisualGuard Tests)
    fails, met = [], {}
    ivg_ok = False
    if dn.get("exec_ok"):
        ivg = [x for x in dn_data["live_tests"] if x["suite"] == "InteractableVisualGuardTests"]
        ivg_ok = len(ivg) == 10 and all(x["passed"] for x in ivg)
    if not ivg_ok:
        fails.append("InteractableVisualGuardTests live unit suite failed")
    for c in specs:
        mc = ctx.get_material_chain(c.class_id)
        met[c.class_id] = {"chain_ok": mc["ok"], "fbx_mat_ok": mc["fbx_has_expected_mat"], "shader_ok": mc["shader_ok"]}
        if not mc["ok"]:
            fails.append(f"{c.class_id}: VisualGuard material chain broken: {mc['issues'][:2]}")
    results.append(_res("T3_PW_10", "FA04xFA09", "5-Hop InteractableVisualGuard Asset Chain x Live VisualGuard Unit Tests", fails, "All material/PBR chains and 10/10 VisualGuard tests pass", met))

    # T3_PW_11: FA08 x FA08 — Pairwise Cross-Class Motion & Pose Uniqueness Matrix (Excl. Frame 1 for dyn_dist)
    fails, met = [], {}
    compare_ids = [c.class_id for c in specs]
    if len(compare_ids) == 1 and compare_ids[0] != EXCLUDED_CLASS_ID and EXCLUDED_CLASS_ID in bm:
        compare_ids.append(EXCLUDED_CLASS_ID)
    valid_compare_ids = []
    for cid in compare_ids:
        if _bm_ok(bm, cid, fails):
            valid_compare_ids.append(cid)
    min_pair_pose = float("inf")
    min_pair_dyn = float("inf")
    closest_pair = None
    pairs_checked = 0
    for i in range(len(valid_compare_ids)):
        for j in range(i + 1, len(valid_compare_ids)):
            a, b = valid_compare_ids[i], valid_compare_ids[j]
            ta = bm[a].get("trajectory_34x27") or []
            tb = bm[b].get("trajectory_34x27") or []
            if len(ta) != len(tb) or len(ta) < 3:
                fails.append(f"Incomplete trajectory_34x27 for pair {a}<->{b} (len={len(ta)}/{len(tb)})")
                continue
            pairs_checked += 1
            n_fr = len(ta)
            n_dim = len(ta[0])
            mean_a = [sum(ta[k][d] for k in range(n_fr)) / n_fr for d in range(n_dim)]
            mean_b = [sum(tb[k][d] for k in range(n_fr)) / n_fr for d in range(n_dim)]
            pose_dist = math.sqrt(sum((mean_a[d] - mean_b[d]) ** 2 for d in range(n_dim)) / 9.0)
            # Exclude Frame 1 (ta[1:], frames 7..199) so a Frame-1 T-Pose pop can never fake dynamic uniqueness!
            ta_dyn, tb_dyn = ta[1:], tb[1:]
            n_dyn = len(ta_dyn)
            ma_dyn = [sum(ta_dyn[k][d] for k in range(n_dyn)) / n_dyn for d in range(n_dim)]
            mb_dyn = [sum(tb_dyn[k][d] for k in range(n_dyn)) / n_dyn for d in range(n_dim)]
            dyn_sq = 0.0
            for k in range(n_dyn):
                for d in range(n_dim):
                    dyn_sq += ((ta_dyn[k][d] - ma_dyn[d]) - (tb_dyn[k][d] - mb_dyn[d])) ** 2
            dyn_dist = math.sqrt(dyn_sq / (n_dyn * 9.0))
            if pose_dist < min_pair_pose:
                min_pair_pose = pose_dist
                closest_pair = f"{a}<->{b}"
            if dyn_dist < min_pair_dyn:
                min_pair_dyn = dyn_dist
            both_targets = a != EXCLUDED_CLASS_ID and b != EXCLUDED_CLASS_ID
            if (pose_dist < 0.035 and dyn_dist < 0.015) or (both_targets and dyn_dist < 0.004):
                fails.append(f"Duplicate/near-identical idle between {a} and {b} (pose_dist={pose_dist:.4f}m, dyn_dist={dyn_dist:.4f}m)")
    if len(compare_ids) >= 2 and pairs_checked == 0:
        fails.append("Pairwise motion uniqueness checked 0 pairs despite >= 2 classes selected")
    # Also check C# catalog distinct non-empty Signatures & ClipNames (fail-closed on dotnet failure!)
    if not dn.get("exec_ok"):
        fails.append("dotnet harness failed (cannot verify C# Signature/ClipName uniqueness)")
    else:
        entries = dn_data["catalog"]["entries"]
        sigs, clips = {}, {}
        for c in specs:
            e = entries.get(c.class_id)
            if not e:
                fails.append(f"{c.class_id}: missing in C# catalog")
                continue
            sg, cl = e.get("signature", ""), e.get("clip_name", "")
            if not sg or not cl:
                fails.append(f"{c.class_id}: empty C# Signature or ClipName")
                continue
            if sg in sigs:
                fails.append(f"Duplicate C# Signature between {c.class_id} and {sigs[sg]}")
            sigs[sg] = c.class_id
            if cl in clips:
                fails.append(f"Duplicate C# ClipName between {c.class_id} and {clips[cl]}")
            clips[cl] = c.class_id
    met = {"pairs_checked": pairs_checked, "closest_pair": closest_pair, "min_pose_dist_m": round(min_pair_pose, 4) if pairs_checked else None, "min_dyn_dist_m": round(min_pair_dyn, 4) if pairs_checked else None}
    results.append(_res("T3_PW_11", "FA08xFA08", "Pairwise Cross-Class Uniqueness Matrix (3D Pose + Excl-F1 Dynamic Trajectory + C# Signature)", fails, f"All {pairs_checked} class pair(s) distinctly unique", met))

    # T3_PW_12: FA04 x FA04 — Class_17_TecelaNeon vs Class_16_AtiradorFotons Geometric, UV & Albedo Distance
    fails, met = [], {}
    m17 = ctx.get_model_fbx("tecela_neon")
    m16 = ctx.get_model_fbx("atirador_fotons")
    g17 = m17.get("geometry") or {}
    g16 = m16.get("geometry") or {}
    if not g17 or "loop_uv_mean" not in g17 or not g16 or "loop_uv_mean" not in g16:
        fails.append("Class_17 or Class_16 missing/corrupt FBX mesh geometry (cannot compute UV/band separation)")
        met = {"band_l2": 0.0, "uv_l2": 0.0, "albedo_rgb_l2": None}
    else:
        band_dist = compute_band_l2_distance(m17, m16)
        uv17 = g17["loop_uv_mean"]
        uv16 = g16["loop_uv_mean"]
        uv_dist = math.sqrt((uv17[0] - uv16[0]) ** 2 + (uv17[1] - uv16[1]) ** 2)
        rgb17 = compute_albedo_mean_rgb(ctx.repo_root, "Class_17_TecelaNeon")
        rgb16 = compute_albedo_mean_rgb(ctx.repo_root, "Class_16_AtiradorFotons")
        rgb_dist = _vec3_dist(rgb17, rgb16)
        met = {"band_l2": round(band_dist, 4), "uv_l2": round(uv_dist, 4), "albedo_rgb_l2": round(rgb_dist, 2)}
        if band_dist <= TECELA_NEON_IDENTITY["band_l2_vs_class16_min"] or uv_dist <= 0.020 or rgb_dist <= 50.0:
            fails.append(f"Class_17 vs Class_16 cross-contamination risk: band_l2={band_dist:.3f}, uv_l2={uv_dist:.4f}, rgb_l2={rgb_dist:.1f}")
    results.append(_res("T3_PW_12", "FA04xFA04", "Class_17_TecelaNeon vs Class_16_AtiradorFotons Geometric, UV & Albedo Separation", fails, "Class_17 verified completely distinct from Class_16", met))

    # T3_PW_13: FA06 x FA05 — Weapon-Free Single-Mesh Geometry x Scabbard Isolation x Unarmed Hands
    fails, met = [], {}
    for c in specs:
        if not _bm_ok(bm, c.class_id, fails):
            continue
        r = bm[c.class_id]["rest"]
        g = bm[c.class_id]["grip"]
        an = bm[c.class_id]["animation"]
        mcnt = bm[c.class_id].get("mesh_object_count", r.get("mesh_object_count", 0))
        met[c.class_id] = {"mesh_count": mcnt, "bbox_d": r["bbox_d"], "back_arm_bleed": r["back_arm_bleed_verts"], "hand_verts": [r["lhand_verts"], r["rhand_verts"]]}
        if mcnt != 1 or r["bbox_d"] > T["bbox_d_max"] or r["ymin"] < T["ymin_min"] or r["lhand_verts"] < 40 or r["rhand_verts"] < 40:
            fails.append(f"{c.class_id}: Weapon-free/hand geometry check failed (meshes={mcnt}, D={r['bbox_d']}m, Ymin={r['ymin']}m, hands={r['lhand_verts']}/{r['rhand_verts']})")
        if not c.excluded:
            if r["back_arm_bleed_verts"] > T["back_arm_bleed_target_max"]:
                fails.append(f"{c.class_id}: back_arm_bleed={r['back_arm_bleed_verts']} > 20")
            grip_fail = check_phantom_weapon_grip(g, an)
            if grip_fail:
                fails.append(f"{c.class_id}: {grip_fail}")
    results.append(_res("T3_PW_13", "FA06xFA05", "Weapon-Free Single-Mesh Geometry x Scabbard Isolation x Hand Integrity & 1H/2H Unarmed Grip", fails, "Weapon-free single-mesh geometry coupled with clean unarmed hands and decoupled scabbards", met))

    # T3_PW_14: FA07 x FA01 — Frame-1 Seam Entry x Front Alignment & Grounding
    fails, met = [], {}
    for c in specs:
        if not _bm_ok(bm, c.class_id, fails):
            continue
        an = bm[c.class_id]["animation"]
        p = bm[c.class_id]["posture"]
        pf1 = bm[c.class_id]["posed_mesh"]["per_frame"].get("1", {})
        met[c.class_id] = {
            "f1_f2_deg": an["f1_f2_max_rot_jump_deg"],
            "f1_hips_x_cm": p["hips_x_cm"]["f1"],
            "f1_hyaw_deg": p["hips_yaw_delta_deg"]["f1"],
            "f1_foot_z_mm": [pf1.get("foot_zmin_l_mm"), pf1.get("foot_zmin_r_mm")],
        }
        if (
            an["f1_f2_max_rot_jump_deg"] > T["f1_f2_pop_deg_max"]
            or abs(p["hips_x_cm"]["f1"]) > 2.5
            or abs(p["hips_yaw_delta_deg"]["f1"]) > 4.5
            or not (-3.0 <= pf1.get("foot_zmin_l_mm", 99) <= 4.0 and -3.0 <= pf1.get("foot_zmin_r_mm", 99) <= 4.0)
        ):
            fails.append(f"{c.class_id} @ Frame 1: pop={an['f1_f2_max_rot_jump_deg']:.1f}deg, hx={p['hips_x_cm']['f1']:+.1f}cm, yaw={p['hips_yaw_delta_deg']['f1']:+.1f}deg, fz=({pf1.get('foot_zmin_l_mm')},{pf1.get('foot_zmin_r_mm')})mm")
    results.append(_res("T3_PW_14", "FA07xFA01", "Frame-1 Loop Seam Entry x Immediate Front Posture Alignment & Grounding", fails, "Frame 1 enters cleanly aligned and grounded with zero pop", met))

    # T3_PW_15: FA02 x FA05 — Natural Knee/Sole Side Posture x Zero Joint Collapse/Lower-Body Stretch
    fails, met = [], {}
    for c in specs:
        if not _bm_ok(bm, c.class_id, fails):
            continue
        p = bm[c.class_id]["posture"]
        pm = bm[c.class_id]["posed_mesh"]
        kl, kr = p["knee_l_deg"]["mean"], p["knee_r_deg"]["mean"]
        slp = max(abs(pm["sole_slp_l_mm"]["mean"]), abs(pm["sole_slp_r_mm"]["mean"]))
        met[c.class_id] = {"knees": [kl, kr], "sole_mm": slp, "lt_0_4x": pm["edges_lt_0_4x"], "lower_stretch": pm["lower_body_max_stretch"]}
        if not (T["knee_mean_min"] <= kl <= T["knee_mean_max"] and T["knee_mean_min"] <= kr <= T["knee_mean_max"]) or slp > T["sole_flatness_mean_mm_max"]:
            fails.append(f"{c.class_id}: knee/sole failure knees=({kl:.1f},{kr:.1f})deg, sole={slp:.1f}mm")
        if not c.excluded and (pm["edges_lt_0_4x"] > T["edges_lt_0_4x_target_max"] or pm["lower_body_max_stretch"] >= 3.2):
            fails.append(f"{c.class_id}: joint collapse/knee stretch (<0.4x={pm['edges_lt_0_4x']}, lower_stretch={pm['lower_body_max_stretch']:.2f}x)")
    results.append(_res("T3_PW_15", "FA02xFA05", "Side Knee & Sole Posture x Zero Joint Edge Collapse & Lower-Body Stretch", fails, "Natural side joint posture without edge collapse or knee tearing", met))

    # T3_PW_16: FA03 x FA05 — Cloth Symmetry x Dual-Leg Split x Arm-Torso Clipping & Spike Elimination
    fails, met = [], {}
    for c in specs:
        if not _bm_ok(bm, c.class_id, fails):
            continue
        r = bm[c.class_id]["rest"]
        pm = bm[c.class_id]["posed_mesh"]
        met[c.class_id] = {"dual_leg": r["dual_leg_severe_verts"], "cloak_pull": r["back_cloak_leg_pull_verts"], "clip": pm["arm_torso_clip_verts"], "gt_4x": pm["edges_gt_4_0x"]}
        if pm["arm_torso_clip_verts"] > T["arm_torso_clip_max"]:
            fails.append(f"{c.class_id}: arm_torso_clip={pm['arm_torso_clip_verts']}")
        if not c.excluded:
            if r["dual_leg_severe_verts"] > T["dual_leg_severe_max"] or r["back_cloak_leg_pull_verts"] > T["back_cloak_leg_pull_max"] or pm["edges_gt_4_0x"] > 0:
                fails.append(f"{c.class_id}: cloth/rig tear dual_leg={r['dual_leg_severe_verts']}, cloak_pull={r['back_cloak_leg_pull_verts']}, >4x={pm['edges_gt_4_0x']}")
    results.append(_res("T3_PW_16", "FA03xFA05", "Cloth Symmetry & Weight Decoupling x Zero Clipping & Tear Spikes", fails, "Cloths/capes/tabards drape cleanly without splitting, clipping, or spikes", met))

    # T3_PW_17: FA10 x FA08 x FA09 — Excluded 08 cibermonge 25 Assets x C# Integrity x Live Driver 3-Way Preservation
    fails, met = [], {}
    files_verified = 0
    for rel, (exp_sz, exp_h) in CIBERMONGE_FILES_SHA256.items():
        full = os.path.join(ctx.repo_root, rel)
        if not os.path.isfile(full):
            fails.append(f"MISSING cibermonge file: {rel}")
            continue
        sz, h = sha256_file(full)
        if sz != exp_sz or h != exp_h:
            fails.append(f"MODIFIED cibermonge file: {rel}")
        else:
            files_verified += 1
    cs_fails, cs_met = ctx.check_cibermonge_csharp_integrity()
    fails.extend(cs_fails)
    c_sync = ctx.get_bone_sync(EXCLUDED_CLASS_ID)
    if c_sync["checked_bones"] != 78 or c_sync["max_drift_mm"] > 0.05:
        fails.append(f"cibermonge skeleton meta sync drifted ({c_sync['checked_bones']}/78 bones, {c_sync['max_drift_mm']:.4f} mm)")
    c_drv = {}
    c_cat = {}
    if not dn.get("exec_ok"):
        fails.append("dotnet harness failed (cannot verify cibermonge C# catalog & live driver)")
    else:
        c_drv = dn_data.get("driver_probes", {}).get(EXCLUDED_CLASS_ID) or {}
        c_cat = dn_data.get("catalog", {}).get("entries", {}).get(EXCLUDED_CLASS_ID) or {}
        if not c_cat or c_cat.get("blade_dir_is_zero", True):
            fails.append("cibermonge AuthoredBladeDir missing or unexpectedly zeroed")
        if "error" in c_drv or c_drv.get("max_head_rot_deg", 0) <= T["driver_ref_head_deg_min"]:
            fails.append(f"cibermonge live driver motion lost ({c_drv})")
    met = {
        "files_verified": f"{files_verified}/{len(CIBERMONGE_FILES_SHA256)}",
        "cs_blocks_verified": cs_met["blocks_verified"],
        "occ_files_checked": cs_met["occurrence_files_checked"],
        "blade_nonzero": not c_cat.get("blade_dir_is_zero", True),
        "drv_head_deg": c_drv.get("max_head_rot_deg"),
        "sync_bones": c_sync["checked_bones"],
        "sync_mm": round(c_sync["max_drift_mm"], 5),
    }
    results.append(_res("T3_PW_17", "FA10xFA08xFA09", "Excluded '08 cibermonge' 3-Way Preservation (25 Assets x C# Integrity x Live Driver)", fails, "Excluded benchmark '08 cibermonge' 100% preserved across 25 assets, C#, and driver", met))

    # T3_PW_18: FA09 x FA04 — Unity Humanoid Avatar Pipeline Triplet (Model .meta -> Idle .meta -> 78-Bone Rest Rig)
    fails, met = [], {}
    ref_tpose = ctx.get_hero_tpose_fbx()
    for c in specs:
        mf = ctx.get_model_fbx(c.class_id)
        mm = ctx.get_model_meta(c.class_id)
        im = ctx.get_idle_meta(c.class_id)
        sy = ctx.get_bone_sync(c.class_id)
        cmp_b = compare_bones_to_reference(mf, ref_tpose, pos_tol_cm=1.0)
        guid_match = bool(mm["guid"]) and im["avatar_source_guid"] == mm["guid"]
        ok_trip = (
            mm["human_count"] == 0
            and mm["skeleton_count"] == 0
            and guid_match
            and sy["checked_bones"] == 78
            and sy["max_drift_mm"] <= T["meta_sync_mm_max"]
            and cmp_b["corrupted_count"] == 0
        )
        met[c.class_id] = {"ok": ok_trip, "guid_match": guid_match, "sync_mm": round(sy["max_drift_mm"], 4), "corrupted_bones": cmp_b["corrupted_count"]}
        if not ok_trip:
            fails.append(f"{c.class_id}: Avatar triplet failed (meta_stale={mm['human_count']}/{mm['skeleton_count']}, guid_ok={guid_match}, sync={sy['max_drift_mm']:.3f}mm, bad_bones={cmp_b['corrupted_count']})")
    results.append(_res("T3_PW_18", "FA09xFA04", "Unity Humanoid Avatar Triplet (Clean Model .meta x GUID Link x 78-Bone Sync & Rest Rig)", fails, "Complete Unity Humanoid Avatar pipeline verified", met))

    return results
