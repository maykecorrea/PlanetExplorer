"""Tier 4 — Real-World Application Scenarios (SELEÇÃO DE CLASSE — 22 ARCANOS).

8 end-user scenarios including headless Blender 4.0.2 Cycles CPU ORTHO 4-view (0, +90, -90, 180)
x 3-frame (f1, f68, f136) visual contact-sheet rendering + PIL/numpy silhouette verification
and full dotnet C# Core/Presentation/17-EditMode-test sign-off.
"""

import hashlib
import math
import os
from pathlib import Path
from typing import Any, Dict, List

from common import validate_safe_output_path
from common.cache_context import (
    E2ECacheContext,
    TestResult,
    git_run,
    sha256_file,
    validate_leaving_idle_cases,
    validate_pole_carry_cases,
)
from common.constants import (
    CIBERMONGE_FILES_SHA256,
    PREEXISTING_MODIFIED_FILES,
    PREEXISTING_UNTRACKED_FILES,
    TECELA_NEON_IDENTITY,
    THRESHOLDS as T,
    ClassSpec,
)
from common.fbx_binary_parser import compare_bones_to_reference, compute_band_l2_distance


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
        tier=4,
        feature_area=fa,
        title=title,
        passed=passed,
        summary=summary,
        failures=failures,
        metrics=metrics,
    )


def _target_specs(ctx: E2ECacheContext) -> List[ClassSpec]:
    return [c for c in ctx.selected_classes if not c.excluded]


def run_tier4(ctx: E2ECacheContext) -> List[TestResult]:
    results: List[TestResult] = []
    specs = ctx.selected_classes
    vis = ctx.get_visual_results()
    bm = ctx.get_blender_metrics()
    dn = ctx.get_dotnet_report()
    dn_data = dn.get("data", {}) if dn.get("exec_ok") else {}

    # -------------------------------------------------------------------------
    # T4_SC_01: Full 4-View x 3-Frame ORTHO Cycles CPU Contact-Sheet Rendering & Pixel Health
    # -------------------------------------------------------------------------
    fails, met = [], {}
    for c in specs:
        vr = vis.get(c.class_id)
        if not vr or "error" in vr:
            fails.append(f"{c.class_id}: Cycles render error: {vr.get('error') if vr else 'missing'}")
            continue
        sheet = vr.get("sheet_path", "")
        if not sheet or not os.path.isfile(sheet):
            fails.append(f"{c.class_id}: missing contact sheet PNG at {sheet}")
        tiles = vr.get("tiles", {})
        c_fails = []
        worst_ft = 0.0
        max_fw = 0.0
        max_sw = 0.0
        for tkey, m in tiles.items():
            if not (T["vis_fg_frac_min"] <= m["fg_frac"] <= T["vis_fg_frac_max"]):
                c_fails.append(f"{tkey} fg={m['fg_frac']}")
            if m["rgb_std"] < T["vis_rgb_std_min"]:
                c_fails.append(f"{tkey} rgb_std={m['rgb_std']}")
            if m["pink_frac"] >= T["vis_pink_frac_max"]:
                c_fails.append(f"{tkey} pink={m['pink_frac']}")
            if abs(m["foot_err_mm"]) > T["vis_foot_err_mm_max"]:
                c_fails.append(f"{tkey} foot={m['foot_err_mm']:+.1f}mm")
            if abs(m["foot_err_mm"]) > abs(worst_ft):
                worst_ft = m["foot_err_mm"]
            if tkey.startswith(("front_0", "back_180")):
                max_fw = max(max_fw, m["bbox_w_m"])
                if m["bbox_w_m"] > T["vis_front_w_max"]:
                    c_fails.append(f"{tkey} front_w={m['bbox_w_m']:.2f}m>1.15m(T-pose/spike!)")
            else:
                max_sw = max(max_sw, m["bbox_w_m"])
                if m["bbox_w_m"] > T["vis_side_w_max"]:
                    c_fails.append(f"{tkey} side_w={m['bbox_w_m']:.2f}m>{T['vis_side_w_max']:.2f}m(weapon/spike!)")
        met[c.class_id] = {
            "sheet": sheet,
            "tiles_rendered": len(tiles),
            "worst_foot_err_mm": worst_ft,
            "max_front_w_m": round(max_fw, 3),
            "max_side_w_m": round(max_sw, 3),
        }
        if len(tiles) != 12:
            fails.append(f"{c.class_id}: rendered {len(tiles)}/12 tiles")
        elif c_fails:
            fails.append(f"{c.class_id}: Cycles visual issues: {', '.join(c_fails[:4])}")
    results.append(_res("T4_SC_01", "FA10", "Scenario 1: ORTHO Cycles CPU 4-View x 3-Frame Contact Sheets, PBR Shading & Foot-Line Grounding", fails, "All 4x3 Cycles contact sheets pass shading, grounding, and silhouette width gates", met))

    # -------------------------------------------------------------------------
    # T4_SC_02: End-User Front/Side/Back Orbit-Turntable Visual Posture Inspection
    # -------------------------------------------------------------------------
    fails, met = [], {}
    for c in specs:
        vr = vis.get(c.class_id)
        if not vr or "error" in vr:
            fails.append(f"{c.class_id}: Cycles render error: {vr.get('error') if vr else 'missing'}")
            continue
        tiles = vr.get("tiles") or {}
        if len(tiles) != 12:
            fails.append(f"{c.class_id}: rendered {len(tiles)}/12 tiles for turntable inspection")
            continue
        c_fails = []
        min_iou = 1.0
        max_cx_err = 0.0
        max_spk = 0.0
        front_back_cnt = 0
        for tkey, m in tiles.items():
            max_spk = max(max_spk, m["spike_exc"])
            if m["spike_exc"] > T["vis_spike_exc_max"]:
                c_fails.append(f"{tkey} spk={m['spike_exc']:.3f}>0.12")
            if tkey.startswith(("front_0", "back_180")):
                front_back_cnt += 1
                cx_err = abs(m["cx"] - 0.50)
                max_cx_err = max(max_cx_err, cx_err)
                min_iou = min(min_iou, m["lr_iou"])
                if cx_err > T["vis_cx_err_max"]:
                    c_fails.append(f"{tkey} cx={m['cx']:.3f}(|err|>{T['vis_cx_err_max']})")
                if m["lr_iou"] < T["vis_lr_iou_min"]:
                    c_fails.append(f"{tkey} lr_iou={m['lr_iou']:.2f}<0.70")
        if front_back_cnt != 6:
            c_fails.append(f"expected 6 front/back tiles, got {front_back_cnt}")
        # Also pair with 3D Front/Side/Back posture metrics (fail-closed on missing Blender metrics!)
        b = bm.get(c.class_id)
        if not b or "error" in b or "posture" not in b:
            c_fails.append(f"3D metric extraction error: {b.get('error') if b else 'missing'}")
        else:
            p = b["posture"]
            if abs(p["hips_yaw_delta_deg"]["mean"]) > T["hips_yaw_mean_max"]:
                c_fails.append(f"3D hips_yaw={p['hips_yaw_delta_deg']['mean']:+.1f}deg")
            if p["head_pitch_deg"]["mean"] < T["head_pitch_mean_min"]:
                c_fails.append(f"3D head_pitch={p['head_pitch_deg']['mean']:+.1f}deg")
            if abs(p["spine_twist_deg"]["mean"]) > T["spine_twist_mean_max"]:
                c_fails.append(f"3D twist={p['spine_twist_deg']['mean']:+.1f}deg")
        met[c.class_id] = {"min_lr_iou": round(min_iou, 3), "max_cx_err": round(max_cx_err, 4), "max_spike_exc": round(max_spk, 4)}
        if c_fails:
            fails.append(f"{c.class_id}: Turntable posture/silhouette failure: {', '.join(c_fails[:4])}")
    results.append(_res("T4_SC_02", "FA01xFA02xFA03", "Scenario 2: End-User Front/Side/Back Orbit-Turntable Centering, Symmetry & Anti-Spike Inspection", fails, "All selected classes visually centered, symmetrical, and spike-free on 360-deg orbit", met))

    # -------------------------------------------------------------------------
    # T4_SC_03: Weapon-Free Class Showcase + Combat Loadout Readiness Scenario
    # -------------------------------------------------------------------------
    fails, met = [], {}
    if not dn.get("exec_ok"):
        fails.append("dotnet harness failed")
    else:
        sw = dn_data["stage"]["show_weapons_on_stage"]
        wpn = dn_data["weapons"]
        entries = dn_data["catalog"]["entries"]
        if sw is not False:
            fails.append(f"ShowWeaponsOnStage={sw} (must be False)")
        if (
            wpn["calibrated_count"] != 23
            or wpn["used_count"] != 23
            or wpn["missing_fbx"]
            or wpn["unmapped_profiles"]
            or wpn["invalid_weapon_refs"]
            or wpn["unused_weapons"]
        ):
            fails.append("Combat 23/23 weapons incomplete or unmapped")
        for c in specs:
            b = bm.get(c.class_id)
            vr = vis.get(c.class_id)
            if not vr or "error" in vr:
                fails.append(f"{c.class_id}: Cycles render error: {vr.get('error') if vr else 'missing'}")
                continue
            tiles = vr.get("tiles") or {}
            side_ws = [m["bbox_w_m"] for k, m in tiles.items() if k.startswith("side_")]
            if len(tiles) != 12 or len(side_ws) != 6:
                fails.append(f"{c.class_id}: incomplete Cycles tiles ({len(tiles)}/12, side={len(side_ws)}/6)")
                continue
            if not b or "error" in b or "rest" not in b:
                fails.append(f"{c.class_id}: Blender metric error: {b.get('error') if b else 'missing'}")
                continue
            max_sw = max(side_ws)
            r = b["rest"]
            met[c.class_id] = {"side_w_m": round(max_sw, 3), "bbox_d": r.get("bbox_d"), "blade_zero": entries.get(c.class_id, {}).get("blade_dir_is_zero")}
            if max_sw > T["vis_side_w_max"] or r.get("bbox_d", 9.0) > T["bbox_d_max"] or r.get("ymin", -9.0) < T["ymin_min"]:
                fails.append(f"{c.class_id}: visual/3D baked weapon protrusion side_w={max_sw:.2f}m, D={r.get('bbox_d')}m, Ymin={r.get('ymin')}m")
            if not c.excluded:
                if not entries.get(c.class_id, {}).get("blade_dir_is_zero", False):
                    fails.append(f"{c.class_id}: AuthoredBladeDir != zero")
                if r.get("back_arm_bleed_verts", 999) > T["back_arm_bleed_target_max"]:
                    fails.append(f"{c.class_id}: back_arm_bleed={r.get('back_arm_bleed_verts')} > 20")
    results.append(_res("T4_SC_03", "FA06", "Scenario 3: Weapon-Free Class Selection Showcase + 23/23 Combat Loadout Readiness", fails, "Stage completely weapon-free while combat loadouts remain 23/23 ready", met))

    # -------------------------------------------------------------------------
    # T4_SC_04: Seamless 6.80-Second Living Idle Playback Loop (Visual Alpha-XOR + 3D + Live Driver)
    # -------------------------------------------------------------------------
    fails, met = [], {}
    if not dn.get("exec_ok"):
        fails.append("dotnet harness failed (cannot verify live PlayMode driver)")
    probes = dn_data.get("driver_probes", {}) if dn.get("exec_ok") else {}
    for c in specs:
        b = bm.get(c.class_id)
        vr = vis.get(c.class_id)
        if not b or "error" in b or "animation" not in b:
            fails.append(f"{c.class_id}: Blender metric error: {b.get('error') if b else 'missing'}")
            continue
        if not vr or "error" in vr:
            fails.append(f"{c.class_id}: Cycles render error: {vr.get('error') if vr else 'missing'}")
            continue
        tiles = vr.get("tiles") or {}
        if len(tiles) != 12 or "front_0_f1" not in tiles or "front_0_f68" not in tiles:
            fails.append(f"{c.class_id}: incomplete Cycles tiles ({len(tiles)}/12)")
            continue
        an = b["animation"]
        pr = probes.get(c.class_id) if dn.get("exec_ok") else None
        f1_w = tiles["front_0_f1"]["bbox_w_m"]
        f68_w = tiles["front_0_f68"]["bbox_w_m"]
        w_jump = abs(f1_w - f68_w)
        alpha_xor = max(vr.get("front_alpha_xor_1_68", 0.0), vr.get("front_alpha_xor_68_136", 0.0))
        met[c.class_id] = {
            "f1_f68_w_jump_m": round(w_jump, 3),
            "front_alpha_xor": round(alpha_xor, 5),
            "f1_f2_deg": an.get("f1_f2_max_rot_jump_deg"),
            "wrap_deg": an.get("wrap_f1_f204_max_rot_deg"),
            "slide_mm": max(an.get("foot_slide_l_mm", 99), an.get("foot_slide_r_mm", 99)),
            "drv_hip_mm": pr.get("max_hip_disp_mm") if pr else None,
        }
        c_fails = []
        if an.get("f1_f2_max_rot_jump_deg", 99) > T["f1_f2_pop_deg_max"] or w_jump > 0.35:
            c_fails.append(f"f1 pop (3D={an.get('f1_f2_max_rot_jump_deg')}deg, vis_dW={w_jump:.2f}m)")
        if an.get("wrap_f1_f204_max_rot_deg", 99) > T["wrap_f1_f204_deg_max"]:
            c_fails.append(f"wrap={an.get('wrap_f1_f204_max_rot_deg')}deg")
        if max(an.get("foot_slide_l_mm", 99), an.get("foot_slide_r_mm", 99)) > T["foot_slide_mm_max"]:
            c_fails.append(f"slide={max(an.get('foot_slide_l_mm', 0), an.get('foot_slide_r_mm', 0)):.1f}mm")
        if dn.get("exec_ok"):
            if not pr or "error" in pr:
                c_fails.append(f"driver probe error: {pr.get('error') if pr else 'missing'}")
            elif c.excluded:
                if pr.get("max_head_rot_deg", 0) <= T["driver_ref_head_deg_min"]:
                    c_fails.append(f"cibermonge driver lost reference motion (head={pr.get('max_head_rot_deg')}deg)")
            else:
                if pr.get("max_hip_disp_mm", 99) > T["driver_target_hip_mm_max"]:
                    c_fails.append(f"driver double-motion hip={pr.get('max_hip_disp_mm')}mm")
        if not c.excluded:
            ab_cnt = an.get("active_bones_excl_f1", 0)
            if ab_cnt < T["active_bones_target_min"] or alpha_xor < T["vis_alpha_xor_min"]:
                c_fails.append(
                    f"frozen/static (bones={ab_cnt} [min {T['active_bones_target_min']}], "
                    f"front_alpha_xor={alpha_xor:.4f} [min {T['vis_alpha_xor_min']}])"
                )
        if c_fails:
            fails.append(f"{c.class_id}: " + ", ".join(c_fails))
    results.append(_res("T4_SC_04", "FA07xFA08", "Scenario 4: Seamless 6.80s Living Idle Playback (Zero Pop, Zero Slide, Alpha-XOR Motion, Zero Double-Stack)", fails, "Seamless 6.80s living idle playback verified via alpha-silhouette XOR, 3D kinematics, and C# driver", met))

    # -------------------------------------------------------------------------
    # T4_SC_05: Full Unity C# Engine Compile, 17 Live EditMode Tests & Visual Guard Sign-Off
    # -------------------------------------------------------------------------
    fails, met = [], {}
    if not (dn.get("core_compile_ok") and dn.get("harness_compile_ok") and dn.get("exec_ok")):
        fails.append("dotnet Core/Presentation/EditMode compile or execution failed")
    else:
        lt = dn_data["live_tests"]
        passed_lt = sum(1 for x in lt if x["passed"])
        met["live_tests"] = f"{passed_lt}/{len(lt)}"
        if passed_lt != len(lt) or len(lt) < 17:
            fails.append(f"Live EditMode NUnit tests: {passed_lt}/{len(lt)} passed")
        th = dn_data["test_hygiene"]
        fails.extend(validate_pole_carry_cases(th, ctx.is_calibration))
        fails.extend(validate_leaving_idle_cases(th, ctx.is_calibration))
    for c in specs:
        mc = ctx.get_material_chain(c.class_id)
        if not mc["ok"]:
            fails.append(f"{c.class_id}: VisualGuard material chain failed")
    results.append(_res("T4_SC_05", "FA09", "Scenario 5: Full Unity C# Compile (Core + Presentation + Tests), 17/17 EditMode Tests & Visual Guard Sign-Off", fails, "Full C# compile, 17/17 EditMode tests, and Visual Guard verified", met))

    # -------------------------------------------------------------------------
    # T4_SC_06: Heavy-Remediation Sentinel Sign-Off (Classes 11, 12, 17, 18 or Selected Subset)
    # -------------------------------------------------------------------------
    fails, met = [], {}
    sel_ids = {c.class_id for c in specs}
    ref_tpose = ctx.get_hero_tpose_fbx()
    if "ronin_cristal" in sel_ids:
        b11 = bm.get("ronin_cristal")
        if not b11 or "error" in b11 or "rest" not in b11:
            fails.append(f"ronin_cristal: Blender metric error: {b11.get('error') if b11 else 'missing'}")
        else:
            r11 = b11["rest"]
            met["ronin_cristal"] = {"bbox_d": r11.get("bbox_d"), "ymin": r11.get("ymin"), "rhand_max_m": r11.get("rhand_max_dist_m")}
            if r11.get("bbox_d", 9.0) > T["bbox_d_max"] or r11.get("ymin", -9.0) < T["ymin_min"]:
                fails.append(f"ronin_cristal: baked katana+scabbard NOT excised (D={r11.get('bbox_d')}m, Ymin={r11.get('ymin')}m)")
    if "saqueador" in sel_ids:
        m12 = ctx.get_model_fbx("saqueador")
        mm12 = ctx.get_model_meta("saqueador")
        cmp12 = compare_bones_to_reference(m12, ref_tpose, pos_tol_cm=1.0)
        b12 = bm.get("saqueador")
        if not b12 or "error" in b12 or "posed_mesh" not in b12:
            fails.append(f"saqueador: Blender metric error: {b12.get('error') if b12 else 'missing'}")
        else:
            pm12 = b12["posed_mesh"]
            sole_l = pm12.get("sole_slp_l_mm", {}).get("max_abs", 99.0)
            sole_r = pm12.get("sole_slp_r_mm", {}).get("max_abs", 99.0)
            worst_sole = max(sole_l, sole_r)
            met["saqueador"] = {
                "scale": m12["armature_scale"],
                "stale_meta_bytes": mm12["file_size_bytes"],
                "bad_bones": cmp12["corrupted_count"],
                "lt_0_4x": pm12.get("edges_lt_0_4x"),
                "sole_l_mm": sole_l,
                "sole_r_mm": sole_r,
            }
            if (
                not (T["arm_scale_min"] <= m12["armature_scale"] <= T["arm_scale_max"])
                or mm12["human_count"] > 0
                or cmp12["corrupted_count"] > 0
                or pm12.get("edges_lt_0_4x", 999) > 25
                or worst_sole > 8.0
            ):
                fails.append(f"saqueador sentinel failed: {met['saqueador']}")
    if "tecela_neon" in sel_ids:
        m17 = ctx.get_model_fbx("tecela_neon")
        m16 = ctx.get_model_fbx("atirador_fotons")
        g17 = m17.get("geometry") or {}
        g16 = m16.get("geometry") or {}
        if not g17 or "loop_uv_mean" not in g17 or not g16 or "loop_uv_mean" not in g16:
            fails.append("tecela_neon: missing/corrupt FBX mesh geometry on Class_17 or Class_16")
        else:
            dist16 = compute_band_l2_distance(m17, m16)
            u17, v17 = g17["loop_uv_mean"]
            u16, v16 = g16["loop_uv_mean"]
            uv_dist16 = math.hypot(u17 - u16, v17 - v16)
            idu = TECELA_NEON_IDENTITY
            uv_ok = abs(u17 - idu["uv_mean_u"]) <= idu["uv_tol"] and abs(v17 - idu["uv_mean_v"]) <= idu["uv_tol"] and uv_dist16 > 0.020
            b17_bm = bm.get("tecela_neon")
            if not b17_bm or "error" in b17_bm or "posed_mesh" not in b17_bm:
                fails.append(f"tecela_neon: Blender metric error: {b17_bm.get('error') if b17_bm else 'missing'}")
            else:
                pm17 = b17_bm["posed_mesh"]
                met["tecela_neon"] = {
                    "dist_vs_16": round(dist16, 3),
                    "uv_mean": [round(u17, 4), round(v17, 4)],
                    "uv_dist_vs_16": round(uv_dist16, 4),
                    "max_stretch": pm17.get("max_stretch"),
                    "lt_0_4x": pm17.get("edges_lt_0_4x"),
                }
                if (
                    dist16 <= idu["band_l2_vs_class16_min"]
                    or not uv_ok
                    or pm17.get("max_stretch", 99) >= T["max_stretch_target"]
                ):
                    fails.append(f"tecela_neon sentinel failed: {met['tecela_neon']}")
    if "espectro_fase" in sel_ids:
        m18 = ctx.get_model_fbx("espectro_fase")
        g18 = m18.get("geometry") or {}
        b18 = bm.get("espectro_fase")
        if not g18 or "non_manifold_edges" not in g18:
            fails.append("espectro_fase: missing/corrupt FBX mesh geometry")
        elif not b18 or "error" in b18 or "rest" not in b18 or "posed_mesh" not in b18:
            fails.append(f"espectro_fase: Blender metric error: {b18.get('error') if b18 else 'missing'}")
        else:
            r18 = b18["rest"]
            pm18 = b18["posed_mesh"]
            nm18 = g18["non_manifold_edges"]
            met["espectro_fase"] = {"nm_edges": nm18, "kb": round(m18["file_size_kb"], 1), "back_arm_bleed": r18.get("back_arm_bleed_verts"), "max_stretch": pm18.get("max_stretch")}
            if nm18 > T["nm_edges_target_max"] or m18["file_size_kb"] > T["file_kb_max"] or r18.get("back_arm_bleed_verts", 999) > T["back_arm_bleed_target_max"] or pm18.get("max_stretch", 99) >= T["max_stretch_target"]:
                fails.append(f"espectro_fase sentinel failed: {met['espectro_fase']}")
    if not met and not fails:
        # Calibration or non-sentinel subset: verify selected classes pass their core sentinel envelope
        for c in specs:
            mf = ctx.get_model_fbx(c.class_id)
            sy = ctx.get_bone_sync(c.class_id)
            met[c.class_id] = {"scale": mf["armature_scale"], "checked_bones": sy["checked_bones"], "sync_mm": round(sy["max_drift_mm"], 4)}
            if sy["checked_bones"] != 78 or sy["max_drift_mm"] > T["meta_sync_mm_max"]:
                fails.append(f"{c.class_id}: skeleton sync={sy['checked_bones']}/78 bones, {sy['max_drift_mm']:.3f}mm > 0.5mm")
    results.append(_res("T4_SC_06", "FA04xFA05xFA06", "Scenario 6: Heavy-Remediation Sentinel Sign-Off (11 Katana, 12 Scale/Meta/Stiletto, 17 Identity+UV, 18 Pinholes/Scabbards)", fails, "All selected heavy-remediation sentinels clean", met))

    # -------------------------------------------------------------------------
    # T4_SC_07: Excluded Reference Benchmark ('08 cibermonge') Cryptographic & C# Occurrence Preservation
    # -------------------------------------------------------------------------
    fails, met = [], {"files_verified": 0}
    for rel, (exp_sz, exp_h) in CIBERMONGE_FILES_SHA256.items():
        full = os.path.join(ctx.repo_root, rel)
        if not os.path.isfile(full):
            fails.append(f"MISSING {rel}")
            continue
        sz, h = sha256_file(full)
        if sz != exp_sz or h != exp_h:
            fails.append(f"MODIFIED {rel}")
        else:
            met["files_verified"] += 1
    cs_fails, cs_met = ctx.check_cibermonge_csharp_integrity()
    fails.extend(cs_fails)
    met.update(cs_met)
    results.append(_res("T4_SC_07", "FA10", "Scenario 7: Excluded Reference Benchmark ('08 cibermonge') 25-File & 9-Block + 9-File C# Preservation", fails, "All 25/25 files, 9/9 C# blocks, and 9/9 file occurrence counts of excluded '08 cibermonge' intact", met))

    # -------------------------------------------------------------------------
    # T4_SC_08: Pre-Existing Uncommitted Local Changes & Clean Workspace Hygiene Sign-Off
    # -------------------------------------------------------------------------
    fails, met = [], {"modified_intact": 0, "untracked_intact": 0}
    for rel, (exp_sz, exp_fsha, exp_dsha) in PREEXISTING_MODIFIED_FILES.items():
        full = os.path.join(ctx.repo_root, rel)
        if not os.path.isfile(full):
            fails.append(f"MISSING {rel}")
            continue
        sz, fsha = sha256_file(full)
        rc, diff_out, err = git_run(ctx.repo_root, ["diff", "--", rel])
        if rc != 0:
            fails.append(f"git diff failed on {rel} (rc={rc}): {err.strip()}")
            continue
        dsha = hashlib.sha256(diff_out.encode("utf-8")).hexdigest()
        if sz != exp_sz or fsha != exp_fsha or dsha != exp_dsha:
            fails.append(f"ALTERED pre-existing modified file {rel}")
        else:
            met["modified_intact"] += 1
    for rel, (exp_sz, exp_h) in PREEXISTING_UNTRACKED_FILES.items():
        full = os.path.join(ctx.repo_root, rel)
        if not os.path.isfile(full):
            fails.append(f"MISSING {rel}")
            continue
        sz, h = sha256_file(full)
        if sz != exp_sz or h != exp_h:
            fails.append(f"ALTERED pre-existing untracked asset {rel}")
        else:
            met["untracked_intact"] += 1
    # Ensure no renders or scratch data leaked inside repo root or .agents/teamwork/
    if ctx.render_dir:
        try:
            validate_safe_output_path(ctx.render_dir, "--render-dir", Path(ctx.repo_root))
        except ValueError as exc:
            fails.append(str(exc))
    results.append(_res("T4_SC_08", "FA10", "Scenario 8: Pre-Existing Uncommitted Local Changes (9 Mod + 6 Untracked) & Clean Workspace Sign-Off", fails, "All pre-existing local changes preserved and workspace completely clean", met))

    return results
