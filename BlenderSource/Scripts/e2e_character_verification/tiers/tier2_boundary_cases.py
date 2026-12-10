"""Tier 2 — Boundary, Extrema & Corner-Case Tests.

55 genuinely distinct boundary/extrema/negative tests spanning all 10 Feature Areas (FA01-FA10):
  FA01: 5 | FA02: 5 | FA03: 5 | FA04: 6 | FA05: 6 | FA06: 5 | FA07: 6 | FA08: 6 | FA09: 6 | FA10: 5
"""

import math
import os
from pathlib import Path
import re
import shutil
import tempfile
from typing import Any, Dict, List

from PIL import Image

from common import validate_safe_output_path
from common.cache_context import (
    E2ECacheContext,
    TestResult,
    git_run,
    validate_leaving_idle_cases,
    validate_pole_carry_cases,
)
from common.constants import (
    ALL_22_CLASSES,
    ARMED_LEGENDARY_10_IDS,
    CIBERMONGE_FILES_SHA256,
    CIBERMONGE_FULL_SNAPSHOT,
    CLASSES_MATS_REL,
    CLASSES_MODELS_REL,
    CLASSES_TEX_REL,
    CORE_PBR_SLOTS,
    EMISSIVE_PBR_SLOT,
    EXCLUDED_CLASS_ID,
    HERO_ANIMS_REL,
    HERO_TPOSE_CORE_16_BONES,
    PREEXISTING_SCENES_CORE_4_FILES,
    PREEXISTING_UNTRACKED_FILES,
    TECELA_NEON_IDENTITY,
    THRESHOLDS as T,
    ClassSpec,
)
from common.fbx_binary_parser import (
    _angle_diff_deg,
    compare_bones_to_reference,
    compute_band_l2_distance,
)

# Regex for handheld weapon claims in authored Mood descriptions (explicitly excluding architectural back-collar "leque ciano" on emissario)
_HANDHELD_WEAPON_MOOD_RE = re.compile(
    r"\b(espada|espadas|foice|foices|escudo|escudos|lâmina|lâminas|lança|lanças|cajado|cajados|rifle|rifles|orbe|haste\s+atravessada|empunha|empunhadura|montante|katana)\b",
    re.IGNORECASE,
)


def _bm_ok(bm: Dict[str, Any], cid: str, failures: List[str]) -> bool:
    d = bm.get(cid)
    if not d or "error" in d:
        failures.append(f"{cid}: Blender metric error: {d.get('error') if d else 'missing'}")
        return False
    return True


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
        tier=2,
        feature_area=fa,
        title=title,
        passed=passed,
        summary=summary,
        failures=failures,
        metrics=metrics,
    )


def _target_specs(ctx: E2ECacheContext) -> List[ClassSpec]:
    return [c for c in ctx.selected_classes if not c.excluded]


def run_tier2(ctx: E2ECacheContext) -> List[TestResult]:
    results: List[TestResult] = []
    specs = ctx.selected_classes
    bm = ctx.get_blender_metrics()
    dn = ctx.get_dotnet_report()
    dn_data = dn.get("data", {}) if dn.get("exec_ok") else {}

    # =========================================================================
    # FA01 — Front Posture Boundaries & All-204-Frame Extrema (5 tests)
    # =========================================================================

    # T2_FA01_01: All-204-Frame Worst-Case Yaw Extrema
    fails, met = [], {}
    for c in specs:
        if not _bm_ok(bm, c.class_id, fails):
            continue
        hy = bm[c.class_id]["posture"]["hips_yaw_delta_deg"]["max_abs"]
        sy = bm[c.class_id]["posture"]["spine2_yaw_delta_deg"]["max_abs"]
        met[c.class_id] = {"max_abs_hyaw": hy, "max_abs_s2yaw": sy}
        if hy > T["hips_yaw_worst_max"] or sy > T["spine2_yaw_worst_max"]:
            fails.append(f"{c.class_id}: worst 204f yaw |hips|={hy:.2f} deg (lim 5.5), |s2|={sy:.2f} deg (lim 6.0)")
    results.append(_res("T2_FA01_01", "FA01", "All-204-frame worst-case hips/chest yaw extrema (<= 5.5 / 6.0 deg)", fails, "Zero transient mid-cycle yaw twist across 204 frames", met))

    # T2_FA01_02: All-204-Frame Worst-Case Horizontal Drift Extrema
    fails, met = [], {}
    for c in specs:
        if not _bm_ok(bm, c.class_id, fails):
            continue
        hx = bm[c.class_id]["posture"]["hips_x_cm"]["max_abs"]
        hdx = bm[c.class_id]["posture"]["head_x_cm"]["max_abs"]
        met[c.class_id] = {"max_abs_hips_x_cm": hx, "max_abs_head_x_cm": hdx}
        if hx > T["hips_x_worst_cm_max"] or hdx > T["head_x_worst_cm_max"]:
            fails.append(f"{c.class_id}: worst 204f lateral drift |hips_x|={hx:.2f} cm (lim 3.0), |head_x|={hdx:.2f} cm (lim 4.0)")
    results.append(_res("T2_FA01_02", "FA01", "All-204-frame worst-case lateral centering extrema (|hips_x|<=3.0, |head_x|<=4.0 cm)", fails, "Horizontal sway bounded across all 204 frames", met))

    # T2_FA01_03: All-204-Frame Worst-Case Roll Extrema
    fails, met = [], {}
    for c in specs:
        if not _bm_ok(bm, c.class_id, fails):
            continue
        hr = bm[c.class_id]["posture"]["hips_roll_deg"]["max_abs"]
        sr = bm[c.class_id]["posture"]["shoulder_roll_deg"]["max_abs"]
        met[c.class_id] = {"max_abs_hips_roll": hr, "max_abs_sh_roll": sr}
        if hr > T["hips_roll_worst_max"] or sr > T["shoulder_roll_worst_max"]:
            fails.append(f"{c.class_id}: worst 204f roll |hips|={hr:.2f} deg (lim 4.5), |sh|={sr:.2f} deg (lim 5.0)")
    results.append(_res("T2_FA01_03", "FA01", "All-204-frame worst-case hips/shoulder roll extrema (<= 4.5 / 5.0 deg)", fails, "Roll stays level across all 204 frames", met))

    # T2_FA01_04: Worst-Frame Foot Mesh Sinking/Floating Extrema
    fails, met = [], {}
    for c in specs:
        if not _bm_ok(bm, c.class_id, fails):
            continue
        fzl = bm[c.class_id]["posed_mesh"]["foot_zmin_l_mm"]
        fzr = bm[c.class_id]["posed_mesh"]["foot_zmin_r_mm"]
        mn = min(fzl["min"], fzr["min"])
        mx = max(fzl["max"], fzr["max"])
        met[c.class_id] = {"worst_min_mm": mn, "worst_max_mm": mx}
        if mn < T["foot_zmin_worst_mm_min"] or mx > T["foot_zmin_worst_mm_max"]:
            fails.append(f"{c.class_id}: worst-frame foot Z range=[{mn:+.2f}, {mx:+.2f}] mm (expected [-4.0, +4.5] mm)")
    results.append(_res("T2_FA01_04", "FA01", "Worst-frame foot mesh sink/float extrema ([-4.0, +4.5] mm)", fails, "No worst-frame foot sinking or floating", met))

    # T2_FA01_05: All-204-Frame Stance Width Extrema (No Crossed Ankles or Wide Split)
    fails, met = [], {}
    for c in specs:
        if not _bm_ok(bm, c.class_id, fails):
            continue
        sw = bm[c.class_id]["posture"]["stance_width_m"]
        met[c.class_id] = {"min_m": sw["min"], "max_m": sw["max"]}
        if sw["min"] < T["stance_width_worst_min"] or sw["max"] > T["stance_width_worst_max"]:
            fails.append(f"{c.class_id}: stance width extrema=[{sw['min']:.3f}, {sw['max']:.3f}] m (expected [0.18, 0.56] m)")
    results.append(_res("T2_FA01_05", "FA01", "All-204-frame stance width extrema ([0.18, 0.56] m)", fails, "Stance width bounded across all 204 frames", met))

    # =========================================================================
    # FA02 — Side Posture Boundaries & All-204-Frame Extrema (5 tests)
    # =========================================================================

    # T2_FA02_01: All-204-Frame Worst-Case Torso Lean Extrema
    fails, met = [], {}
    for c in specs:
        if not _bm_ok(bm, c.class_id, fails):
            continue
        tl = bm[c.class_id]["posture"]["torso_lean_delta_deg"]
        met[c.class_id] = {"min": tl["min"], "max": tl["max"]}
        if tl["min"] < T["torso_lean_delta_worst_min"] or tl["max"] > T["torso_lean_delta_worst_max"]:
            fails.append(f"{c.class_id}: worst 204f torso_lean_delta=[{tl['min']:+.2f}, {tl['max']:+.2f}] deg (expected [{T['torso_lean_delta_worst_min']}, +{T['torso_lean_delta_worst_max']}] deg)")
    results.append(_res("T2_FA02_01", "FA02", f"All-204-frame worst-case torso lean extrema ([{T['torso_lean_delta_worst_min']}, +{T['torso_lean_delta_worst_max']}] deg)", fails, "No transient forward hunch or backward arch across 204 frames", met))

    # T2_FA02_02: All-204-Frame Worst-Case Head Pitch Extrema (No Transient Chin-Down)
    fails, met = [], {}
    for c in specs:
        if not _bm_ok(bm, c.class_id, fails):
            continue
        hp = bm[c.class_id]["posture"]["head_pitch_deg"]
        met[c.class_id] = {"min": hp["min"], "max": hp["max"]}
        if hp["min"] < T["head_pitch_worst_min"] or hp["max"] > T["head_pitch_worst_max"]:
            fails.append(f"{c.class_id}: worst 204f head_pitch=[{hp['min']:+.2f}, {hp['max']:+.2f}] deg (expected [-5.0, +16.0] deg)")
    results.append(_res("T2_FA02_02", "FA02", "All-204-frame worst-case head pitch extrema ([-5.0, +16.0] deg)", fails, "No transient chin-down nod or ceiling stare across 204 frames", met))

    # T2_FA02_03: All-204-Frame Worst-Case Knee Extrema
    fails, met = [], {}
    for c in specs:
        if not _bm_ok(bm, c.class_id, fails):
            continue
        kl = bm[c.class_id]["posture"]["knee_l_deg"]
        kr = bm[c.class_id]["posture"]["knee_r_deg"]
        mn = min(kl["min"], kr["min"])
        mx = max(kl["max"], kr["max"])
        met[c.class_id] = {"knee_min": mn, "knee_max": mx}
        if mn < T["knee_worst_min"] or mx > T["knee_worst_max"]:
            fails.append(f"{c.class_id}: worst 204f knees=[{mn:.1f}, {mx:.1f}] deg (expected [139, 179.5] deg)")
    results.append(_res("T2_FA02_03", "FA02", "All-204-frame worst-case knee extrema ([139, 179.5] deg)", fails, "Knees never buckle or hyperextend across 204 frames", met))

    # T2_FA02_04: Worst-Frame Foot Sole Pitch / Stiletto Toe-Hover Corner Case
    fails, met = [], {}
    for c in specs:
        if not _bm_ok(bm, c.class_id, fails):
            continue
        sl = bm[c.class_id]["posed_mesh"]["sole_slp_l_mm"]["max_abs"]
        sr = bm[c.class_id]["posed_mesh"]["sole_slp_r_mm"]["max_abs"]
        worst = max(sl, sr)
        met[c.class_id] = {"worst_sole_mm": worst}
        if worst > T["sole_flatness_worst_mm_max"]:
            fails.append(f"{c.class_id}: worst-frame |toe_z - heel_z|={worst:.2f} mm (limit <= 8.0 mm — stiletto/heel hover!)")
    results.append(_res("T2_FA02_04", "FA02", "Worst-frame foot sole flatness extrema (|toe-heel| <= 8.0 mm, catches Class 12 stiletto hover)", fails, "Foot soles flat on every sampled frame", met))

    # T2_FA02_05: All-204-Frame Spine2 Pitch Corridor & Minimum Ankle Floor Clearance
    fails, met = [], {}
    for c in specs:
        if not _bm_ok(bm, c.class_id, fails):
            continue
        s2p = bm[c.class_id]["posture"]["spine2_pitch_delta_deg"]
        s2min, s2max = s2p["min"], s2p["max"]
        ank_min = min(bm[c.class_id]["posture"]["ankle_z_l_m"]["min"], bm[c.class_id]["posture"]["ankle_z_r_m"]["min"])
        met[c.class_id] = {"spine2_pitch_min": s2min, "spine2_pitch_max": s2max, "min_ankle_z_m": ank_min}
        if s2min < T["spine2_pitch_delta_worst_min"] or s2max > T["spine2_pitch_delta_worst_max"] or ank_min <= T["ankle_z_worst_min_m"]:
            fails.append(
                f"{c.class_id}: s2_pitch=[{s2min:+.2f}, {s2max:+.2f}] deg (expected [{T['spine2_pitch_delta_worst_min']}, +{T['spine2_pitch_delta_worst_max']}]), "
                f"min_ankle_z={ank_min:.3f} m (min > {T['ankle_z_worst_min_m']} m)"
            )
    results.append(_res("T2_FA02_05", "FA02", f"All-204-frame Spine2 pitch corridor ([{T['spine2_pitch_delta_worst_min']}, +{T['spine2_pitch_delta_worst_max']}] deg) & min ankle clearance (> 2.5 cm)", fails, "Spine2 pitch and ankle floor clearance safe across 204 frames", met))

    # =========================================================================
    # FA03 — Back Posture & Cloth Boundary Corner Cases (5 tests)
    # =========================================================================

    # T2_FA03_01: All-204-Frame Worst-Case Spine Twist
    fails, met = [], {}
    for c in specs:
        if not _bm_ok(bm, c.class_id, fails):
            continue
        tw = bm[c.class_id]["posture"]["spine_twist_deg"]["max_abs"]
        met[c.class_id] = tw
        if tw > T["spine_twist_worst_max"]:
            fails.append(f"{c.class_id}: worst 204f |spine_twist|={tw:.2f} deg (limit <= 6.5 deg)")
    results.append(_res("T2_FA03_01", "FA03", "All-204-frame worst-case spine twist extrema (<= 6.5 deg)", fails, "Zero excessive mid-cycle spine twist", met))

    # T2_FA03_02: Hard 50/50 Dual-Leg Weight Cliff Boundary (min(wL,wR)>=0.35 == 0)
    fails, met = [], {}
    for c in specs:
        if not _bm_ok(bm, c.class_id, fails):
            continue
        v = bm[c.class_id]["rest"]["dual_leg_hard_verts"]
        met[c.class_id] = v
        if c.excluded:
            continue
        if v > 0:
            fails.append(f"{c.class_id}: {v} hard 50/50 dual-leg split verts (min(wL,wR)>=0.35 must be 0)")
    results.append(_res("T2_FA03_02", "FA03", "Zero hard 50/50 dual-leg cloth weight cliffs (min(wL,wR)>=0.35 == 0)", fails, "Zero hard dual-leg cloth weight cliffs", met))

    # T2_FA03_03: 10-Height-Band Bilateral Mass Centroid & Extreme Spike Symmetry Boundary
    fails, met = [], {}
    for c in specs:
        mf = ctx.get_model_fbx(c.class_id)
        bands = (mf.get("geometry") or {}).get("height_bands_10", [])
        if len(bands) != 10:
            fails.append(f"{c.class_id}: missing 10-band height decomposition (got {len(bands)} bands)")
            continue
        worst_mx = 0.0
        worst_cx = 0.0
        worst_band = -1
        for b in bands[:9]:
            if b["count"] >= 20:
                mx = abs(b.get("mean_x", 0.0))
                cx = abs(b["center_x"])
                if mx > worst_mx:
                    worst_mx = mx
                    worst_band = b["band"]
                if cx > worst_cx:
                    worst_cx = cx
        met[c.class_id] = {"worst_band": worst_band, "max_abs_mean_x_m": round(worst_mx, 4), "max_abs_cx_m": round(worst_cx, 4)}
        if worst_band < 0:
            fails.append(f"{c.class_id}: zero height bands had >= 20 vertices")
        elif worst_mx > 0.09 or worst_cx > 0.28:
            fails.append(f"{c.class_id}: height band {worst_band} bilateral imbalance |mean_x|={worst_mx:.3f}m (lim 0.09), |cx|={worst_cx:.3f}m (lim 0.28)")
    results.append(_res("T2_FA03_03", "FA03", "10-height-band bilateral mass balance (|mean_x|<=9 cm, |cx|<=28 cm)", fails, "All height bands bilaterally balanced", met))

    # T2_FA03_04: Upper-Back Wing/Collar/Cape Fixture Leg-Weight Isolation
    fails, met = [], {}
    for c in specs:
        if not _bm_ok(bm, c.class_id, fails):
            continue
        v = bm[c.class_id]["rest"]["upper_back_leg_pull_verts"]
        met[c.class_id] = v
        if c.excluded:
            continue
        if v > 5:
            fails.append(f"{c.class_id}: upper-back fixture leg-weight bleed={v} verts (limit <= 5)")
    results.append(_res("T2_FA03_04", "FA03", "Upper-back wings/collars/capes isolated from leg weights (<= 5 verts)", fails, "Upper-back ornaments cleanly isolated from leg weights", met))

    # T2_FA03_05: Cloak/Skirt Hem Floor-Plunge Boundary (Rest & Posed Zmin)
    fails, met = [], {}
    for c in specs:
        if not _bm_ok(bm, c.class_id, fails):
            continue
        rz = bm[c.class_id]["rest"]["zmin_mm"]
        pz = bm[c.class_id]["posed_mesh"]["posed_zmin_min_mm"]
        met[c.class_id] = {"rest_zmin_mm": rz, "posed_zmin_min_mm": pz}
        if rz < -3.0 or pz < -5.0:
            fails.append(f"{c.class_id}: mesh plunges below floor rest={rz:+.2f} mm (min -3), posed={pz:+.2f} mm (min -5)")
    results.append(_res("T2_FA03_05", "FA03", "Cloak/skirt/foot floor-plunge boundary (rest >= -3 mm, posed >= -5 mm)", fails, "No mesh geometry plunges beneath floor plane", met))

    # =========================================================================
    # FA04 — Mesh, Scale & Identity Corner Cases (6 tests)
    # =========================================================================

    # T2_FA04_01: Class_12 Scale & 78-Bone Corruption Check vs Hero_TPose_Avatar.fbx
    fails, met = [], {}
    ref_tpose = ctx.get_hero_tpose_fbx()
    for c in specs:
        mf = ctx.get_model_fbx(c.class_id)
        cmp_b = compare_bones_to_reference(mf, ref_tpose, pos_tol_cm=1.0)
        met[c.class_id] = {"corrupted": cmp_b["corrupted_count"], "max_cm": round(cmp_b["max_pos_diff_cm"], 3), "worst": cmp_b["worst_bone"]}
        if cmp_b["missing_bones"] or cmp_b["corrupted_count"] > 0:
            fails.append(f"{c.class_id}: {cmp_b['corrupted_count']} corrupted bones vs Hero_TPose_Avatar (max={cmp_b['max_pos_diff_cm']:.2f} cm on {cmp_b['worst_bone']})")
    results.append(_res("T2_FA04_01", "FA04", "All 78 rest bones match canonical Hero_TPose_Avatar.fbx within < 1.0 cm (catches Class_12 corruption)", fails, "All 78 Mixamo rest bones match canonical Hero_TPose_Avatar", met))

    # T2_FA04_02: Class_17_TecelaNeon Ironclad 10-Band Geometry & UV Anti-Spoof Check
    fails, met = [], {}
    selected_ids = {c.class_id for c in specs}
    if "tecela_neon" in selected_ids:
        m17 = ctx.get_model_fbx("tecela_neon")
        m16 = ctx.get_model_fbx("atirador_fotons")
        g17 = m17.get("geometry") or {}
        b17 = g17.get("height_bands_10") or []
        if len(b17) != 10 or "loop_uv_mean" not in g17:
            fails.append(f"tecela_neon: missing/corrupt FBX mesh geometry (bands={len(b17)})")
        else:
            u, v = g17["loop_uv_mean"]
            dist16 = compute_band_l2_distance(m17, m16)
            idu = TECELA_NEON_IDENTITY
            met["tecela_neon"] = {
                "band0_wh": round(b17[0]["w_over_h"], 3),
                "band1_dh": round(b17[1]["d_over_h"], 3),
                "band1_vf": round(b17[1]["v_frac"], 3),
                "band2_wh": round(b17[2]["w_over_h"], 3),
                "band2_dh": round(b17[2]["d_over_h"], 3),
                "band9_wh": round(b17[9]["w_over_h"], 3),
                "band9_vf": round(b17[9]["v_frac"], 3),
                "uv_mean": [round(u, 4), round(v, 4)],
                "dist_vs_class16": round(dist16, 4),
            }
            if b17[0]["w_over_h"] >= idu["band0_w_over_h_max"]:
                fails.append(f"tecela_neon: band0 W/H={b17[0]['w_over_h']:.3f} >= 0.18 (looks like Class_16!)")
            if b17[1]["d_over_h"] <= idu["band1_d_over_h_min"] or b17[1]["v_frac"] <= idu["band1_vfrac_min"]:
                fails.append(f"tecela_neon: band1 veil missing D/H={b17[1]['d_over_h']:.3f}, vFrac={b17[1]['v_frac']:.3f}")
            if b17[2]["w_over_h"] <= idu["band2_w_over_h_min"] or b17[2]["d_over_h"] <= idu["band2_d_over_h_min"]:
                fails.append(f"tecela_neon: band2 veil missing W/H={b17[2]['w_over_h']:.3f}, D/H={b17[2]['d_over_h']:.3f}")
            if b17[9]["w_over_h"] >= idu["band9_w_over_h_max"] or b17[9]["v_frac"] <= idu["band9_vfrac_min"]:
                fails.append(f"tecela_neon: band9 head mismatch W/H={b17[9]['w_over_h']:.3f}, vFrac={b17[9]['v_frac']:.3f}")
            if abs(u - idu["uv_mean_u"]) > idu["uv_tol"] or abs(v - idu["uv_mean_v"]) > idu["uv_tol"]:
                fails.append(f"tecela_neon: UV ({u:.4f}, {v:.4f}) != (0.4831, 0.4801)")
            if dist16 <= idu["band_l2_vs_class16_min"]:
                fails.append(f"tecela_neon: 10-band distance vs Class_16={dist16:.3f} <= 0.25 (poisoned RiggedClasses/Class_17!)")
    else:
        # Verify selected class(es) each have valid 10 non-empty height bands (and cibermonge matches its own fingerprint)
        for c in specs:
            mf = ctx.get_model_fbx(c.class_id)
            bands = (mf.get("geometry") or {}).get("height_bands_10", [])
            non_empty = sum(1 for b in bands if b["count"] > 0)
            met[c.class_id] = {"non_empty_bands": non_empty}
            if non_empty != 10:
                fails.append(f"{c.class_id}: incomplete vertical height-band coverage ({non_empty}/10)")
    results.append(_res("T2_FA04_02", "FA04", "Class_17_TecelaNeon 10-band geometry & UV anti-spoof identity guard (plus 10-band integrity)", fails, "Genuine silhouette & UV identity verified", met))

    # T2_FA04_03: Class_18 Pinhole Ratio & Vertex Bloat Corner Case
    fails, met = [], {}
    for c in specs:
        mf = ctx.get_model_fbx(c.class_id)
        g = mf.get("geometry") or {}
        vc, nm_pct = g.get("vertex_count", 0), round(g.get("non_manifold_ratio_pct", 0.0), 2)
        met[c.class_id] = {"verts": vc, "nm_ratio_pct": nm_pct}
        lim_pct = T["nm_ratio_ref_max"] if c.excluded else T["nm_ratio_target_max"]
        if vc <= 0 or vc > T["verts_max"] or nm_pct > lim_pct:
            fails.append(f"{c.class_id}: mesh bloat/pinholes verts={vc} (expected 1..{T['verts_max']}), nm_ratio={nm_pct}% (lim {lim_pct}%)")
    results.append(_res("T2_FA04_03", "FA04", f"Mesh vertex bloat (<= 27K) and pinhole edge density (<= {T['nm_ratio_target_max']:.1f}%, catches Class_18)", fails, "Vertex counts and pinhole ratios clean", met))

    # T2_FA04_04: Zero Degenerate Micro-Triangles & Valid Binary FBX >= 7400
    fails, met = [], {}
    for c in specs:
        mf = ctx.get_model_fbx(c.class_id)
        g = mf.get("geometry") or {}
        deg_pct = (100.0 * g.get("degenerate_tri_count", 0) / max(1, g.get("tri_count", 0)))
        met[c.class_id] = {"fbx_ver": mf["version"], "deg_tris": g.get("degenerate_tri_count", 0), "deg_pct": round(deg_pct, 3)}
        if mf["version"] < 7400 or g.get("tri_count", 0) <= 0 or deg_pct > 0.5:
            fails.append(f"{c.class_id}: FBX v{mf['version']}, tris={g.get('tri_count', 0)}, degenerate micro-tris={g.get('degenerate_tri_count', 0)} ({deg_pct:.2f}% > 0.5%)")
    results.append(_res("T2_FA04_04", "FA04", "Binary FBX version >= 7400 and degenerate micro-triangles <= 0.5%", fails, "Binary FBX headers and triangle quality clean", met))

    # T2_FA04_05: Rest T-Pose Aspect Envelope (Width, Depth, Height) & Single-Mesh Geometry
    fails, met = [], {}
    for c in specs:
        mf = ctx.get_model_fbx(c.class_id)
        g = mf.get("geometry") or {}
        w, d, h = g.get("bbox_size", (0.0, 0.0, 0.0))
        ymin = g.get("bbox_min", (0.0, -9.0, 0.0))[1]
        gcnt = mf.get("geometry_count", 0)
        met[c.class_id] = {"w": round(w, 3), "d": round(d, 3), "h": round(h, 3), "ymin": round(ymin, 3), "geometry_count": gcnt}
        if gcnt != 1 or not (1.20 <= w <= 1.95 and 0.25 <= d <= T["bbox_d_max"] and ymin >= T["ymin_min"] and T["height_m_min"] <= h <= T["height_m_max"]):
            fails.append(f"{c.class_id}: rest bbox WxDxH=({w:.2f}x{d:.2f}x{h:.2f})m ymin={ymin:+.2f}m geom_cnt={gcnt} out of canonical T-pose envelope")
    results.append(_res("T2_FA04_05", "FA04", "Rest T-pose bounding envelope (W in [1.20,1.95], D<=0.80, Ymin>=-0.30, H in [1.74,2.02] m, geom==1)", fails, "All rest bounding envelopes canonical", met))

    # T2_FA04_06 (Independent Replacement #1): PBR Texture Power-of-Two Square Aspect, Channel Mode & Non-Blank Variance
    _MIN_SLOT_STD = {
        "_BaseMap": 15.0,
        "_BumpMap": 1.0,
        "_MetallicGlossMap": 5.0,
        "_OcclusionMap": 5.0,
        "_EmissionMap": 1.0,
    }
    fails, met = [], {}
    for c in specs:
        mc = ctx.get_material_chain(c.class_id)
        slots = mc.get("slots", {})
        req_slot_names = [s[0] for s in CORE_PBR_SLOTS] + ([EMISSIVE_PBR_SLOT[0]] if c.has_emissive else [])
        c_met = {}
        for sname in req_slot_names:
            sdata = slots.get(sname)
            if not sdata:
                fails.append(f"{c.class_id}: missing PBR texture slot '{sname}'")
                continue
            pot = bool(sdata.get("is_square_pot", False))
            mode = sdata.get("mode", "")
            pstd = float(sdata.get("pixel_std", 0.0))
            min_std = _MIN_SLOT_STD[sname]
            c_met[sname] = {"pot": pot, "mode": mode, "std": pstd}
            if not pot:
                fails.append(f"{c.class_id}: {sname} not square power-of-two (dims={sdata.get('dims')})")
            if sname == "_MetallicGlossMap":
                if mode != "RGBA":
                    fails.append(f"{c.class_id}: _MetallicGlossMap mode='{mode}' != 'RGBA' (URP Smoothness requires Alpha!)")
            elif mode not in ("RGB", "RGBA"):
                fails.append(f"{c.class_id}: {sname} invalid color mode '{mode}' (expected RGB/RGBA)")
            if pstd < min_std:
                fails.append(f"{c.class_id}: {sname} blank/flat texture signal std={pstd:.2f} < {min_std}")
        met[c.class_id] = c_met
    results.append(_res("T2_FA04_06", "FA04", "PBR texture square power-of-two aspect, URP RGBA metallic channel mode & non-blank pixel variance", fails, "All PBR textures are square POT with valid channel modes and rich non-blank signal", met))

    # =========================================================================
    # FA05 — Deformation & Rigging Corner Cases (6 tests)
    # =========================================================================

    # T2_FA05_01 (Independent Replacement #2): Global 99.9th-Percentile Stretch Distribution & Cross-Frame Deformation Stability
    fails, met = [], {}
    for c in specs:
        if not _bm_ok(bm, c.class_id, fails):
            continue
        pm = bm[c.class_id]["posed_mesh"]
        p999 = float(pm.get("p999_stretch", 99.0))
        rng = float(pm.get("cross_frame_stretch_range", 99.0))
        met[c.class_id] = {"p999_stretch": p999, "cross_frame_range": rng}
        # Cross-frame stretch stability applies to ALL classes including excluded cibermonge!
        if rng > T["cross_frame_stretch_range_max"]:
            fails.append(f"{c.class_id}: cross-frame stretch explosion range={rng:.2f}x (limit <= {T['cross_frame_stretch_range_max']}x)")
        if not c.excluded and p999 >= T["p999_stretch_target_max"]:
            fails.append(f"{c.class_id}: widespread cloth/limb stretch p999={p999:.2f}x (limit < {T['p999_stretch_target_max']}x)")
    results.append(_res("T2_FA05_01", "FA05", f"99.9th-percentile stretch distribution (< {T['p999_stretch_target_max']}x) & cross-frame stability (range <= {T['cross_frame_stretch_range_max']}x)", fails, "Global stretch distribution tight and stable across frames", met))

    # T2_FA05_02 (Independent Replacement #3): Loop-Seam Mesh Deformation Continuity & Symmetry (Frame 1 vs Frame 204)
    fails, met = [], {}
    for c in specs:
        if not _bm_ok(bm, c.class_id, fails):
            continue
        pf = bm[c.class_id]["posed_mesh"].get("per_frame") or {}
        pf1 = pf.get("1")
        pf204 = pf.get("204")
        if not pf1 or not pf204:
            fails.append(f"{c.class_id}: missing Frame 1 or Frame 204 posed mesh evaluation")
            continue
        d_str = abs(pf1["max_stretch"] - pf204["max_stretch"])
        d_g25 = abs(pf1["edges_gt_2_5x"] - pf204["edges_gt_2_5x"])
        d_clip = abs(pf1["arm_torso_clip_verts"] - pf204["arm_torso_clip_verts"])
        d_zmin = abs(pf1["posed_zmin_mm"] - pf204["posed_zmin_mm"])
        met[c.class_id] = {
            "d_stretch": round(d_str, 4),
            "d_gt25": d_g25,
            "d_clip": d_clip,
            "d_zmin_mm": round(d_zmin, 3),
        }
        if d_str > 0.15 or d_g25 > 5 or d_clip > 3 or d_zmin > 2.0:
            fails.append(
                f"{c.class_id}: f1<->f204 mesh deformation seam jump "
                f"(d_str={d_str:.3f}x>0.15, d_gt25={d_g25}>5, d_clip={d_clip}>3, d_zmin={d_zmin:.2f}mm>2.0)"
            )
    results.append(_res("T2_FA05_02", "FA05", "Loop-seam mesh deformation symmetry f1 <-> f204 (|Δstr|<=0.15x, |Δ>2.5x|<=5, |Δclip|<=3, |Δzmin|<=2mm)", fails, "Frame 1 and Frame 204 posed mesh deformations are seamless", met))

    # T2_FA05_03: Strict Head-Zone Arm Bleed Vertex Count (<= 30 verts)
    fails, met = [], {}
    for c in specs:
        if not _bm_ok(bm, c.class_id, fails):
            continue
        hv = bm[c.class_id]["rest"]["head_arm_bleed_verts"]
        met[c.class_id] = hv
        if c.excluded:
            continue
        if hv > 30:
            fails.append(f"{c.class_id}: head_arm_bleed_verts={hv} (limit <= 30 verts)")
    results.append(_res("T2_FA05_03", "FA05", "Strict head/helmet arm-bleed vertex cap (<= 30 verts)", fails, "Head/helmet vertex isolation verified", met))

    # T2_FA05_04: ForeArm + Wrist & Hand Local Stretch Ceiling (< 3.0x)
    fails, met = [], {}
    for c in specs:
        if not _bm_ok(bm, c.class_id, fails):
            continue
        hs = bm[c.class_id]["posed_mesh"]["hand_max_stretch"]
        met[c.class_id] = hs
        if c.excluded:
            continue
        if hs >= 3.0:
            fails.append(f"{c.class_id}: forearm/wrist/hand max_stretch={hs:.2f}x (limit < 3.0x — catches wrist spikes!)")
    results.append(_res("T2_FA05_04", "FA05", "ForeArm/wrist/hand localized stretch ceiling (< 3.0x, catches 01/02 wrist spikes)", fails, "ForeArm/wrist/hand skinning free of stretch spikes", met))

    # T2_FA05_05: Lower-Body Knee/Thigh/Robe Stretch Ceiling (< 3.2x)
    fails, met = [], {}
    for c in specs:
        if not _bm_ok(bm, c.class_id, fails):
            continue
        ls = bm[c.class_id]["posed_mesh"]["lower_body_max_stretch"]
        met[c.class_id] = ls
        if c.excluded:
            continue
        if ls >= 3.2:
            fails.append(f"{c.class_id}: lower-body/knee max_stretch={ls:.2f}x (limit < 3.2x — catches 00 knee fan & 09 robe tear!)")
    results.append(_res("T2_FA05_05", "FA05", "Lower-body/knee/robe stretch ceiling (< 3.2x, catches Class 00 knee fan & 09 robe tear)", fails, "Lower-body skinning clean", met))

    # T2_FA05_06: Vertex Weight Normalization & Zero Orphan Unskinned Vertices
    fails, met = [], {}
    for c in specs:
        if not _bm_ok(bm, c.class_id, fails):
            continue
        r = bm[c.class_id]["rest"]
        met[c.class_id] = {"orphans": r["orphan_unweighted_verts"], "max_wsum_err": r["max_weight_sum_err"]}
        if r["orphan_unweighted_verts"] > 0 or r["max_weight_sum_err"] > 0.05:
            fails.append(f"{c.class_id}: orphan_verts={r['orphan_unweighted_verts']}, max_wsum_err={r['max_weight_sum_err']}")
    results.append(_res("T2_FA05_06", "FA05", "Zero unweighted orphan vertices and normalized vertex weights (err <= 0.05)", fails, "All vertices properly skinned and normalized", met))

    # =========================================================================
    # FA06 — Weapon Removal Boundary & Corner Cases (5 tests)
    # =========================================================================

    # T2_FA06_01: Class_11 Katana Protrusion & Non-Veil Hand Radius Boundary
    fails, met = [], {}
    for c in specs:
        if not _bm_ok(bm, c.class_id, fails):
            continue
        r = bm[c.class_id]["rest"]
        met[c.class_id] = {"bbox_d": r["bbox_d"], "ymin": r["ymin"], "rhand_max_m": r["rhand_max_dist_m"], "rhand_gt25": r["rhand_verts_gt_25cm"]}
        if r["bbox_d"] > T["bbox_d_max"] or r["ymin"] < T["ymin_min"]:
            fails.append(f"{c.class_id}: baked-weapon protrusion D={r['bbox_d']:.3f}m (lim {T['bbox_d_max']}m), Ymin={r['ymin']:+.3f}m (min {T['ymin_min']}m)")
        # Non-veil, non-excluded classes must not have a rigid baked sword protruding > 38 cm from RightHand
        if c.class_id not in ("tecela_neon", EXCLUDED_CLASS_ID) and r["rhand_max_dist_m"] > 0.38 and r["rhand_verts_gt_25cm"] > 15:
            fails.append(f"{c.class_id}: rigid hand protrusion rhand_max={r['rhand_max_dist_m']:.2f}m ({r['rhand_verts_gt_25cm']} verts >25cm)")
    results.append(_res("T2_FA06_01", "FA06", "Class_11 katana protrusion & non-veil hand-radius boundary (D<=0.80m, Ymin>=-0.30m, hand<=0.38m)", fails, "Zero baked weapons protruding from hands", met))

    # T2_FA06_02 (Independent Replacement #4): Off-Hand (LeftHand) Baked Shield/Weapon Radius & Hard Back-Scabbard Arm-Lock Cap
    fails, met = [], {}
    for c in specs:
        if not _bm_ok(bm, c.class_id, fails):
            continue
        r = bm[c.class_id]["rest"]
        lh_max = r["lhand_max_dist_m"]
        lh_gt25 = r["lhand_verts_gt_25cm"]
        hard_b = r.get("back_arm_hard_bleed_verts", 0)
        met[c.class_id] = {"lhand_max_m": lh_max, "lhand_gt25": lh_gt25, "back_arm_hard_bleed": hard_b}
        # Off-hand shield/weapon protrusion check applies to ALL non-veil classes INCLUDING excluded cibermonge!
        if c.class_id != "tecela_neon" and lh_max > 0.38 and lh_gt25 >= 10:
            fails.append(f"{c.class_id}: off-hand baked weapon/shield protrusion lhand_max={lh_max:.2f}m ({lh_gt25} verts >25cm)")
        if not c.excluded and hard_b > T["back_arm_hard_bleed_target_max"]:
            fails.append(f"{c.class_id}: hard back-scabbard arm-lock verts={hard_b} (w_arm>=0.35, limit <= {T['back_arm_hard_bleed_target_max']})")
    results.append(_res("T2_FA06_02", "FA06", "Off-hand (LeftHand) baked weapon/shield radius (<= 0.38 m) & hard back-scabbard arm-lock cap (w>=0.35 <= 5)", fails, "Off-hand free of baked weapons/shields and back fixtures unlocked from arms", met))

    # T2_FA06_03 (BONUS-C Strengthened): HeroAuthoredBatchTests.AuthoredIds (22 Arcanos) & AuthoredIdsWithWeapon() (10 Legendaries + cibermonge)
    fails, met = [], {}
    if not dn.get("exec_ok"):
        fails.append("dotnet harness failed")
    else:
        all_authored = set(dn_data["catalog"].get("authored_ids", []))
        armed_ids = set(dn_data["catalog"]["authored_ids_with_weapon"])
        missing_arc22 = [c.class_id for c in ALL_22_CLASSES if c.class_id not in all_authored]
        missing_leg10 = [lid for lid in ARMED_LEGENDARY_10_IDS if lid not in armed_ids]
        target_in_armed = [c.class_id for c in _target_specs(ctx) if c.class_id in armed_ids]
        met = {
            "authored_count": len(all_authored),
            "armed_count": len(armed_ids),
            "missing_arc22": missing_arc22,
            "missing_leg10": missing_leg10,
            "cibermonge_in_armed": EXCLUDED_CLASS_ID in armed_ids,
            "selected_targets_still_armed": target_in_armed,
        }
        if missing_arc22:
            fails.append(f"HeroAuthoredBatchTests.AuthoredIds missing Arcano class(es): {missing_arc22}")
        if EXCLUDED_CLASS_ID not in armed_ids:
            fails.append("cibermonge missing from AuthoredIdsWithWeapon() (excluded reference altered!)")
        if missing_leg10:
            fails.append(f"AuthoredIdsWithWeapon() dropped armed Legendary class(es): {missing_leg10}")
        if target_in_armed:
            fails.append(f"Selected target class(es) still in AuthoredIdsWithWeapon(): {target_in_armed}")
    results.append(_res("T2_FA06_03", "FA06", "AuthoredIds retains all 22 Arcanos; AuthoredIdsWithWeapon() retains 10 armed Legendaries + cibermonge & excludes target classes", fails, "AuthoredIds and AuthoredIdsWithWeapon() boundaries verified across 22+10+1 classes", met))

    # T2_FA06_04: Hero3DInspectionStage.DefaultYawDegrees Front-Facing Safety Boundary
    fails, met = [], {}
    if not dn.get("exec_ok"):
        fails.append("dotnet harness failed")
    else:
        dyaw = dn_data["stage"]["default_yaw_degrees"]
        met = {"default_yaw_degrees": dyaw}
        if abs(dyaw) > 18.01:
            fails.append(f"Hero3DInspectionStage.DefaultYawDegrees={dyaw} deg exceeds +/-18 deg front showcase range")
    results.append(_res("T2_FA06_04", "FA06", "Hero3DInspectionStage.DefaultYawDegrees within front showcase boundary (|yaw| <= 18 deg)", fails, f"DefaultYawDegrees={met.get('default_yaw_degrees')} deg within front boundary", met))

    # T2_FA06_05: Catalog Unarmed Mood Description Hygiene (Fail-Closed on Missing Entry or Empty Mood)
    fails, met = [], {}
    if not dn.get("exec_ok"):
        fails.append("dotnet harness failed")
    else:
        entries = dn_data["catalog"]["entries"]
        for c in _target_specs(ctx):
            e = entries.get(c.class_id)
            if not e:
                fails.append(f"{c.class_id}: missing in CharacterIdlePersonalityCatalog")
                continue
            mood = (e.get("mood") or "").strip()
            met[c.class_id] = mood[:80]
            if not mood:
                fails.append(f"{c.class_id}: empty Mood description")
                continue
            m = _HANDHELD_WEAPON_MOOD_RE.search(mood)
            if m:
                fails.append(f"{c.class_id}: Mood still describes handheld weapon '{m.group(0)}': {mood}")
        if ctx.is_calibration:
            ce_cal = entries.get(EXCLUDED_CLASS_ID)
            if not ce_cal:
                fails.append("cibermonge: missing in CharacterIdlePersonalityCatalog")
            else:
                cmood = (ce_cal.get("mood") or "").strip()
                met[EXCLUDED_CLASS_ID] = cmood[:80]
                if "Cibermonge" not in cmood:
                    fails.append("cibermonge Mood altered or missing")
    results.append(_res("T2_FA06_05", "FA06", "Authored Mood descriptions on target classes non-empty & unarmed-faithful (zero handheld weapon refs)", fails, "Mood descriptions non-empty and unarmed-faithful", met))

    # =========================================================================
    # FA07 — Loop Boundary & Frame-0/1/2/204/205 Corner Cases (6 tests)
    # =========================================================================

    # T2_FA07_01: Zero Out-of-Range Keyframes (> 204.01 or < -0.01)
    fails, met = [], {}
    for c in specs:
        ib = ctx.get_idle_fbx(c.class_id)
        mn, mx = ib["min_key_frame"], ib["max_key_frame"]
        met[c.class_id] = {"min_key": mn, "max_key": mx}
        if mn is None or mx is None or mn < -0.05 or mx > 204.05:
            fails.append(f"{c.class_id}: keyframe bounds [{mn}, {mx}] outside [0..204] (catches 205-frame off-by-one!)")
    results.append(_res("T2_FA07_01", "FA07", "Keyframe range boundary strictly within [0..204] (rejects 205-frame takes)", fails, "All keyframe ranges cleanly within [0..204]", met))

    # T2_FA07_02 (Independent Replacement #5): Bind/Rest T-Pose Conformity, Unconditional F1 Posedness, Tight Hips Continuity & 30 fps Timing
    fails, met = [], {}
    ref_tpose_bones = ctx.get_hero_tpose_fbx().get("mixamo_bones", {})
    for c in specs:
        ib = ctx.get_idle_fbx(c.class_id)
        mf = ctx.get_model_fbx(c.class_id)
        ib_bones = ib.get("mixamo_bones") or {}
        mf_bones = mf.get("mixamo_bones") or {}

        # 1a. All 78 Idle bind Lcl Rotation match Model FBX bind Lcl Rotation (<= 1.0 deg)
        max_vs_model_deg = 0.0
        worst_vs_model = ""
        missing_bind = 0
        for bname, mb in mf_bones.items():
            if bname not in ib_bones:
                missing_bind += 1
                continue
            for ax in range(3):
                d = _angle_diff_deg(ib_bones[bname]["r"][ax], mb["r"][ax])
                if d > max_vs_model_deg:
                    max_vs_model_deg = d
                    worst_vs_model = bname

        # 1b. All 16 core bones match Hero_TPose_Avatar.fbx Lcl Rotation (<= 25.0 deg)
        max_vs_tpose_deg = 0.0
        worst_vs_tpose = ""
        missing_core = 0
        for bname in HERO_TPOSE_CORE_16_BONES:
            if bname not in ib_bones or bname not in ref_tpose_bones:
                missing_core += 1
                continue
            for ax in range(3):
                d = _angle_diff_deg(ib_bones[bname]["r"][ax], ref_tpose_bones[bname]["r"][ax])
                if d > max_vs_tpose_deg:
                    max_vs_tpose_deg = d
                    worst_vs_tpose = bname

        has_f0 = ib["has_frame_0_key"]
        f0_d = round(ib["frame_0_max_diff_from_rest_deg"], 3)
        f1_d = round(ib["frame_1_max_diff_from_rest_deg"], 2)
        h_f12 = round(ib["hips_f1_f2_mm"], 3)
        h_step = round(ib.get("hips_max_step_mm", 999.0), 3)
        tm = ib.get("time_mode")
        cfr = ib.get("custom_frame_rate") or 0.0
        mono_err = ib.get("non_monotonic_key_count", 0)
        grid_err = ib.get("max_30fps_grid_err_s", 99.0)
        dense_dt_err = ib.get("dense_curve_max_dt_err_s", 99.0)
        bl_f0_d = None
        if has_f0 and _bm_ok(bm, c.class_id, fails):
            bl_f0_d = bm[c.class_id]["animation"].get("f0_max_diff_from_rest_deg")

        met[c.class_id] = {
            "vs_model_deg": round(max_vs_model_deg, 3),
            "vs_tpose_core_deg": round(max_vs_tpose_deg, 2),
            "has_f0": has_f0,
            "f0_diff_deg": f0_d,
            "bl_f0_diff_deg": bl_f0_d,
            "f1_diff_deg": f1_d,
            "hips_f1_f2_mm": h_f12,
            "hips_max_step_mm": h_step,
            "time_mode": tm,
            "fps": cfr,
            "mono_err": mono_err,
            "grid_err_s": grid_err,
            "dense_dt_err_s": dense_dt_err,
        }

        if missing_bind > 0 or len(ib_bones) != 78:
            fails.append(f"{c.class_id}: idle bind skeleton missing {missing_bind} bone(s) (count={len(ib_bones)}/78)")
        if max_vs_model_deg > T["bind_vs_model_deg_max"]:
            fails.append(f"{c.class_id}: idle bind pose deviates {max_vs_model_deg:.2f} deg from Model FBX on {worst_vs_model} (lim <= 1.0 deg)")
        if missing_core > 0 or max_vs_tpose_deg > T["bind_vs_tpose_core_deg_max"]:
            fails.append(f"{c.class_id}: idle bind core skeleton deviates {max_vs_tpose_deg:.2f} deg from Hero_TPose_Avatar on {worst_vs_tpose} (lim <= 25.0 deg)")
        if has_f0:
            if f0_d > T["f0_tpose_diff_deg_max"]:
                fails.append(f"{c.class_id}: FBX Frame 0 key deviates {f0_d:.2f} deg from rest T-Pose")
            if bl_f0_d is None or bl_f0_d > T["f0_tpose_diff_deg_max"]:
                fails.append(f"{c.class_id}: Blender Frame 0 pose deviates {bl_f0_d} deg from rest T-Pose")
        # Unconditional Frame-1 posedness (NEVER gated on has_f0!)
        if f1_d < T["f1_posed_diff_deg_min"]:
            fails.append(f"{c.class_id}: Frame 1 is T-Pose (f1_diff={f1_d:.2f} deg < 5.0 deg)")
        if h_f12 > T["hips_f1_f2_tight_mm_max"] or h_step > T["hips_max_step_mm_max"]:
            fails.append(f"{c.class_id}: Hips translation discontinuity f1->f2={h_f12:.2f}mm (lim 3.0), max_step={h_step:.2f}mm (lim 4.0)")
        if tm != 6 or abs(cfr - 30.0) > 0.01 or mono_err != 0 or grid_err > T["fps30_timing_err_s_max"] or dense_dt_err > T["fps30_timing_err_s_max"]:
            fails.append(f"{c.class_id}: 30 fps timing violation tm={tm}, fps={cfr}, mono={mono_err}, gridErr={grid_err:.2e}s, denseDtErr={dense_dt_err:.2e}s")
    results.append(_res("T2_FA07_02", "FA07", "Bind T-Pose conformity (vsModel<=1 deg, vsTPoseCore<=25 deg), unconditional F1 posedness, tight Hips continuity & 30 fps timing", fails, "Bind pose, Frame-1 posedness, Hips continuity, and 30 fps keyframe grid verified", met))

    # T2_FA07_03 (BONUS-B Tightened Floor): Frame 1->2 vs Frame 2->3 Continuity Ratio (Subtle Pop Detector)
    fails, met = [], {}
    for c in specs:
        ib = ctx.get_idle_fbx(c.class_id)
        d12 = round(ib["frame_1_to_2_max_rot_jump_deg"], 3)
        d23 = round(ib["frame_2_to_3_max_rot_jump_deg"], 3)
        lim_12 = max(2.0, 4.0 * d23 + 1.0)
        met[c.class_id] = {"d12_deg": d12, "d23_deg": d23, "limit_deg": round(lim_12, 3)}
        if d12 > lim_12:
            fails.append(f"{c.class_id}: Frame 1->2 subtle pop d12={d12:.2f} deg > limit {lim_12:.2f} deg (d23={d23:.2f} deg)")
    results.append(_res("T2_FA07_03", "FA07", "Frame 1->2 vs Frame 2->3 velocity continuity ratio (subtle pop detector, floor 2.0 deg)", fails, "Smooth entry continuity across Frames 1->2->3", met))

    # T2_FA07_04: Loop End Boundary Velocity Continuity (Frame 203 -> 204 -> 1)
    fails, met = [], {}
    for c in specs:
        ib = ctx.get_idle_fbx(c.class_id)
        d203 = round(ib["frame_203_to_204_max_rot_jump_deg"], 3)
        w1 = round(ib["wrap_f1_f204_max_rot_deg"], 3)
        met[c.class_id] = {"d203_204": d203, "wrap_f1_204": w1}
        if d203 > 5.0 or w1 > 1.0:
            fails.append(f"{c.class_id}: end-of-loop jump d203->204={d203:.2f} deg, wrap={w1:.2f} deg")
    results.append(_res("T2_FA07_04", "FA07", "End-of-loop continuity boundary (f203->f204 <= 5.0 deg & wrap <= 1.0 deg)", fails, "Seamless end-of-loop velocity verified", met))

    # T2_FA07_05: Unity .fbx.meta Root-Lock & Original-Pose Flags Boundary
    fails, met = [], {}
    for c in specs:
        cl = ctx.get_idle_meta(c.class_id)["clip"]
        met[c.class_id] = {
            k: cl.get(k)
            for k in (
                "loopBlendOrientation", "loopBlendPositionY", "loopBlendPositionXZ",
                "keepOriginalOrientation", "keepOriginalPositionY", "keepOriginalPositionXZ",
            )
        }
        expected = {
            "loopBlendOrientation": 1,
            "loopBlendPositionY": 1,
            "loopBlendPositionXZ": 0,
            "keepOriginalOrientation": 1,
            "keepOriginalPositionY": 1,
            "keepOriginalPositionXZ": 1,
        }
        bad = [f"{k}={cl.get(k)}!={v}" for k, v in expected.items() if cl.get(k) != v]
        if bad:
            fails.append(f"{c.class_id}: root-lock meta flags mismatch: {', '.join(bad)}")
    results.append(_res("T2_FA07_05", "FA07", "Unity Idle .fbx.meta root-lock flags (loopBlendOrientation/PositionY=1, PositionXZ=0, keepOriginal=1)", fails, "All Unity root-lock loop flags exact", met))

    # T2_FA07_06: All-204-Frame Single-Step Glitch/Gimbal-Flip Guard (<= 6.0 deg/frame)
    fails, met = [], {}
    for c in specs:
        if not _bm_ok(bm, c.class_id, fails):
            continue
        ms = bm[c.class_id]["animation"]["max_single_step_rot_deg"]
        met[c.class_id] = ms
        if ms > T["max_single_step_deg_max"]:
            fails.append(f"{c.class_id}: mid-loop single-frame rotation spike={ms:.2f} deg (limit <= 6.0 deg/frame)")
    results.append(_res("T2_FA07_06", "FA07", "Zero mid-loop single-frame rotation spikes or gimbal snaps (<= 6.0 deg/frame across 1..204)", fails, "Zero single-frame spikes across all 204 frames", met))

    # =========================================================================
    # FA08 — Living Motion, Foot-IK & Driver Corner Cases (6 tests)
    # =========================================================================

    # T2_FA08_01: Fallback.LevitateMeters Trap (Driver Reads Fallback!)
    fails, met = [], {}
    if not dn.get("exec_ok"):
        fails.append("dotnet harness failed")
    else:
        entries = dn_data["catalog"]["entries"]
        for c in specs:
            e = entries.get(c.class_id, {})
            p_lev = e.get("levitate_meters", -1.0)
            fb_lev = e.get("fallback_levitate_meters", -1.0)
            met[c.class_id] = {"primary": p_lev, "fallback": fb_lev}
            if abs(p_lev) > 1e-5 or abs(fb_lev) > 1e-5:
                fails.append(f"{c.class_id}: LevitateMeters primary={p_lev}, Fallback={fb_lev} (BOTH must be 0f!)")
    results.append(_res("T2_FA08_01", "FA08", "Fallback.LevitateMeters trap: BOTH primary & Fallback LevitateMeters == 0f", fails, "Primary and Fallback LevitateMeters both 0f", met))

    # T2_FA08_02: Live Mock-Rig CharacterIdlePersonalityDriver Zero-Double-Motion on Target Classes
    fails, met = [], {}
    if not dn.get("exec_ok"):
        fails.append("dotnet harness failed")
    else:
        probes = dn_data.get("driver_probes", {})
        if ctx.is_calibration:
            cp = probes.get(EXCLUDED_CLASS_ID)
            met[EXCLUDED_CLASS_ID] = cp
            if not cp or "error" in cp or cp.get("max_head_rot_deg", 0) <= T["driver_ref_head_deg_min"]:
                fails.append(f"cibermonge live driver lost reference living motion: {cp}")
        else:
            for c in _target_specs(ctx):
                pr = probes.get(c.class_id)
                met[c.class_id] = pr
                if not pr or "error" in pr:
                    fails.append(f"{c.class_id}: live driver probe error: {pr.get('error') if pr else 'missing'}")
                elif (
                    pr.get("max_hip_disp_mm", 99) > T["driver_target_hip_mm_max"]
                    or pr.get("max_chest_rot_deg", 99) > T["driver_target_rot_deg_max"]
                    or pr.get("max_head_rot_deg", 99) > T["driver_target_rot_deg_max"]
                ):
                    fails.append(
                        f"{c.class_id}: live PlayMode driver double-stacks hip={pr.get('max_hip_disp_mm')}mm, chest={pr.get('max_chest_rot_deg')}deg, head={pr.get('max_head_rot_deg')}deg"
                    )
    results.append(_res("T2_FA08_02", "FA08", "Live CharacterIdlePersonalityDriver.ApplyNow produces zero hip-slide/double-motion on target classes", fails, "Live driver double-motion eliminated on target classes", met))

    # T2_FA08_03: Live Mock-Rig Driver Preservation on hero_prince_anu & cibermonge
    fails, met = [], {}
    if not dn.get("exec_ok"):
        fails.append("dotnet harness failed")
    else:
        probes = dn_data.get("driver_probes", {})
        for ref_id in ("hero_prince_anu", EXCLUDED_CLASS_ID):
            pr = probes.get(ref_id)
            met[ref_id] = pr
            if not pr or "error" in pr:
                fails.append(f"{ref_id}: live driver probe error: {pr.get('error') if pr else 'missing'}")
            elif (
                pr.get("max_head_rot_deg", 0) <= T["driver_ref_head_deg_min"]
                or pr.get("max_chest_rot_deg", 0) <= T["driver_ref_chest_deg_min"]
                or pr.get("max_hip_disp_mm", 0) <= 5.0
            ):
                fails.append(f"{ref_id}: live driver living motion regressed: {pr}")
    results.append(_res("T2_FA08_03", "FA08", "Live CharacterIdlePersonalityDriver preserves living motion on hero_prince_anu & cibermonge", fails, "hero_prince_anu and cibermonge live driver motion preserved", met))

    # T2_FA08_04 (Independent Replacement #6): Bounded Secondary Hips Weight-Shift & Bilateral Independent Hand Life (Excl. Frame 1)
    fails, met = [], {}
    for c in specs:
        if not _bm_ok(bm, c.class_id, fails):
            continue
        an = bm[c.class_id]["animation"]
        g = bm[c.class_id]["grip"]
        hips_exc = float(an["hips_exc_excl_f1_mm"])
        min_hand_exc = min(float(an["rh_exc_excl_f1_mm"]), float(an["lh_exc_excl_f1_mm"]))
        hrel = float(g["hand_rel_motion_mm"])
        met[c.class_id] = {"hips_exc_mm": hips_exc, "min_hand_exc_mm": min_hand_exc, "hand_rel_mm": hrel}
        if hips_exc > T["hips_exc_max_mm"]:
            fails.append(f"{c.class_id}: runaway pelvic float/sway hips_exc={hips_exc:.1f}mm > {T['hips_exc_max_mm']}mm")
        if not c.excluded:
            if hips_exc < T["hips_exc_min_mm"]:
                fails.append(f"{c.class_id}: frozen pelvis weight-shift hips_exc={hips_exc:.2f}mm < {T['hips_exc_min_mm']}mm")
            if min_hand_exc < T["min_hand_exc_target_mm"]:
                fails.append(f"{c.class_id}: dead off-hand min(rh,lh)_exc={min_hand_exc:.1f}mm < {T['min_hand_exc_target_mm']}mm")
            if hrel < T["hand_rel_motion_target_mm"]:
                fails.append(f"{c.class_id}: lockstep rigid hands hand_rel_motion={hrel:.1f}mm < {T['hand_rel_motion_target_mm']}mm")
    results.append(_res("T2_FA08_04", "FA08", "Bounded secondary hips weight-shift ([1.5, 45.0] mm) & bilateral independent hand life (min>=8mm, rel>=5mm excl. f1)", fails, "Bounded natural hips weight-shift and bilateral hand independence verified", met))

    # T2_FA08_05: Worst Single-Frame Foot-IK Slip Velocity (<= 1.0 mm/frame)
    fails, met = [], {}
    for c in specs:
        if not _bm_ok(bm, c.class_id, fails):
            continue
        an = bm[c.class_id]["animation"]
        st = max(an["foot_step_max_l_mm"], an["foot_step_max_r_mm"])
        met[c.class_id] = {"max_foot_step_mm": st}
        if st > T["foot_step_mm_max"]:
            fails.append(f"{c.class_id}: single-frame foot slip velocity={st:.2f} mm/frame (limit <= 1.0 mm/frame)")
    results.append(_res("T2_FA08_05", "FA08", "All-204-frame single-frame Foot-IK slip velocity ceiling (<= 1.0 mm/frame)", fails, "Zero sudden foot slips across 204 frames", met))

    # T2_FA08_06: Smooth Breathing Cadence & Exact 6.80s Loop Duration
    fails, met = [], {}
    if not dn.get("exec_ok"):
        fails.append("dotnet harness failed")
    else:
        entries = dn_data["catalog"]["entries"]
        for c in specs:
            bp = entries.get(c.class_id, {}).get("breath_period", 0.0)
            ib = ctx.get_idle_fbx(c.class_id)
            tk = ib["primary_take_local_frames"]
            dur = ((tk[1] - tk[0]) / 30.0) if tk else 0.0
            met[c.class_id] = {"breath_period": bp, "clip_dur_s": round(dur, 3)}
            if not (3.5 <= bp <= 8.0):
                fails.append(f"{c.class_id}: BreathPeriod={bp}s outside [3.5, 8.0]s")
            if not (6.70 <= dur <= 6.85):
                fails.append(f"{c.class_id}: clip duration={dur:.3f}s outside [6.70, 6.85]s")
    results.append(_res("T2_FA08_06", "FA08", "Breathing cadence [3.5, 8.0]s and 204-frame clip duration [6.70, 6.85]s", fails, "Breathing cadence and clip duration exact", met))

    # =========================================================================
    # FA09 — Unity .meta, Sync & C# Test Boundary Corner Cases (6 tests)
    # =========================================================================

    # T2_FA09_01: Tight < 50 um Target 78-Bone Meta Sync Precision
    fails, met = [], {}
    for c in specs:
        sy = ctx.get_bone_sync(c.class_id)
        met[c.class_id] = {"max_um": round(sy["max_drift_mm"] * 1000.0, 2), "worst": sy["worst_bone"]}
        if sy["checked_bones"] != 78 or sy["max_drift_mm"] > T["meta_sync_tight_mm_max"]:
            fails.append(f"{c.class_id}: 78-bone sync error={sy['max_drift_mm']*1000.0:.1f} um > 50 um target (worst={sy['worst_bone']})")
    results.append(_res("T2_FA09_01", "FA09", "Tight 78-bone Idle .fbx.meta sync precision (<= 50 um target)", fails, "All 78 skeleton bones synced within <= 50 um", met))

    # T2_FA09_02: Class_12 Stale humanDescription Size/Entry Boundary (<= 5,000 bytes)
    fails, met = [], {}
    for c in specs:
        mm = ctx.get_model_meta(c.class_id)
        met[c.class_id] = {"bytes": mm["file_size_bytes"], "human": mm["human_count"], "skeleton": mm["skeleton_count"]}
        if mm["file_size_bytes"] > 5000 or mm["human_count"] > 0 or mm["skeleton_count"] > 0:
            fails.append(f"{c.class_id}: bloated/stale model meta {mm['file_size_bytes']} B (human={mm['human_count']}, skel={mm['skeleton_count']})")
    results.append(_res("T2_FA09_02", "FA09", "Model .fbx.meta compact size (<= 5 KB) with zero stale human/skeleton entries (catches Class_12)", fails, "All model .fbx.meta files compact and clean", met))

    # T2_FA09_03: PoleCarry TestCases Must Be Armed Upright Pole Characters (< 20 deg authored or PolePlanted/PoleLean procedural)
    fails, met = [], {}
    if not dn.get("exec_ok"):
        fails.append("dotnet harness failed")
    else:
        th = dn_data["test_hygiene"]
        met["cases"] = th.get("pole_carry_cases", [])
        fails.extend(validate_pole_carry_cases(th, ctx.is_calibration))
    results.append(_res("T2_FA09_03", "FA09", "PoleCarry [TestCase]/[TestCaseSource] entries are armed upright Pole characters (< 20 deg authored or PolePlanted/PoleLean)", fails, "PoleCarry test cases valid", met))

    # T2_FA09_04: LeavingIdle_RestoresCombatWeaponCalibration Armed Non-Target Check (Brace-Depth + [TestCase] + Procedural Support)
    fails, met = [], {}
    if not dn.get("exec_ok"):
        fails.append("dotnet harness failed")
    else:
        th = dn_data["test_hygiene"]
        met["leaving_cases"] = th.get("leaving_idle_cases", [])
        fails.extend(validate_leaving_idle_cases(th, ctx.is_calibration))
    results.append(_res("T2_FA09_04", "FA09", "LeavingIdle_RestoresCombatWeaponCalibration uses armed non-target character (literal, local var, or [TestCase])", fails, "LeavingIdle test target valid", met))

    # T2_FA09_05: GlitchAmount & Fallback Posture Muscle Safety Boundary (Fail-Closed on Missing Entry)
    fails, met = [], {}
    if not dn.get("exec_ok"):
        fails.append("dotnet harness failed")
    else:
        entries = dn_data["catalog"]["entries"]
        for c in specs:
            e = entries.get(c.class_id)
            if not e:
                fails.append(f"{c.class_id}: missing in CharacterIdlePersonalityCatalog")
                continue
            gl = e.get("glitch_amount", -1.0)
            bp = e.get("bad_posture", [])
            bfp = e.get("bad_fallback_posture", [])
            met[c.class_id] = {"glitch": gl, "bad_p": len(bp), "bad_fb_p": len(bfp)}
            if not (0.0 <= gl <= 0.50) or bp or bfp:
                fails.append(f"{c.class_id}: glitch={gl}, bad_posture={bp}, bad_fallback_posture={bfp}")
    results.append(_res("T2_FA09_05", "FA09", "GlitchAmount bounded [0, 0.5] and zero hunched/chin-down posture muscles on primary & Fallback", fails, "GlitchAmount and primary/Fallback posture muscles clean", met))

    # T2_FA09_06: All 34 CharacterActionProfileCatalog Triplets Valid on Disk
    fails, met = [], {}
    if not dn.get("exec_ok"):
        fails.append("dotnet harness failed")
    else:
        pr = dn_data["profiles"]
        met = {k: len(pr[k]) if isinstance(pr[k], list) else pr[k] for k in pr}
        if pr["total_profiles"] < 34 or pr["missing_models"] or pr["missing_idles"] or pr["missing_fallbacks"] or pr["clip_mismatches"]:
            fails.append(f"Profile catalog issues: models={pr['missing_models']}, idles={pr['missing_idles']}, fb={pr['missing_fallbacks']}, mismatch={pr['clip_mismatches']}")
    results.append(_res("T2_FA09_06", "FA09", "All 34 CharacterActionProfileCatalog Model/Idle/Fallback triplets exist on disk & match Catalog", fails, "All 34 profile triplets verified on disk", met))

    # =========================================================================
    # FA10 — Exclusion & Hygiene Corner Cases (5 tests)
    # =========================================================================

    # T2_FA10_01: Excluded `08 cibermonge` Full 37-Field + Signature + Posture + Fallback Compiled C# Snapshot Invariance
    fails, met = [], {}
    if not dn.get("exec_ok"):
        fails.append("dotnet harness failed")
    else:
        cat = dn_data["catalog"]
        has_lms = bool(cat.get("has_living_motion_scale_member", False))
        snap = cat.get("cibermonge_full_snapshot")
        if not snap:
            fails.append("cibermonge_full_snapshot missing from dotnet catalog report")
        else:
            _STR_KEYS = ("CharacterId", "ClipName", "Mood", "BladeCarry", "PoleCarry", "RifleCarry", "Signature")
            _BOOL_KEYS = ("FreeHandHip", "AuthoredPose", "AuthoredHandIK")
            _FLOAT_KEYS = (
                "Speed", "StartNormalized", "BreathPeriod", "BreathAmount", "SwayPeriod", "SwayAmount",
                "HeadLookPeriod", "HeadLookAmount", "BounceMeters", "BouncePeriod", "LevitateMeters",
                "LevitatePeriod", "GlitchAmount", "FacingFix", "BladedDegrees", "MaxArmOutDegrees",
                "AuthoredGripTwistDegrees",
            )
            _VEC3_KEYS = (
                "AuthoredGripOffsetMeters", "AuthoredRHandPos", "AuthoredRHandUp", "AuthoredRHandFwd",
                "AuthoredBladeDir", "AuthoredLHandPos", "AuthoredLHandUp", "AuthoredLHandFwd",
            )

            def _check_personality_obj(label: str, got_obj: Dict[str, Any], exp_obj: Dict[str, Any]) -> None:
                for k in _STR_KEYS:
                    if got_obj.get(k) != exp_obj[k]:
                        fails.append(f"{label}.{k} altered: got={got_obj.get(k)!r} vs exp={exp_obj[k]!r}")
                for k in _BOOL_KEYS:
                    if got_obj.get(k) is not exp_obj[k]:
                        fails.append(f"{label}.{k} altered: got={got_obj.get(k)!r} vs exp={exp_obj[k]!r}")
                for k in _FLOAT_KEYS:
                    gv = got_obj.get(k)
                    if gv is None or abs(float(gv) - float(exp_obj[k])) > 1e-4:
                        fails.append(f"{label}.{k} drifted: got={gv} vs exp={exp_obj[k]}")
                for k in _VEC3_KEYS:
                    gv = got_obj.get(k)
                    if not isinstance(gv, list) or len(gv) != 3:
                        fails.append(f"{label}.{k} invalid vector: {gv}")
                        continue
                    err = math.sqrt(sum((float(a) - float(b)) ** 2 for a, b in zip(gv, exp_obj[k])))
                    if err > 1e-3:
                        fails.append(f"{label}.{k} drifted by {err:.5f} (got {gv} vs {exp_obj[k]})")
                gq = got_obj.get("AuthoredGripRotation")
                eq = exp_obj["AuthoredGripRotation"]
                if not isinstance(gq, list) or len(gq) != 4:
                    fails.append(f"{label}.AuthoredGripRotation invalid quaternion: {gq}")
                else:
                    qdot = abs(sum(float(a) * float(b) for a, b in zip(gq, eq)))
                    if qdot <= 0.99999:
                        fails.append(f"{label}.AuthoredGripRotation altered: got={gq} vs exp={eq} (|dot|={qdot:.6f})")
                gp = got_obj.get("Posture")
                ep = exp_obj["Posture"]
                if not isinstance(gp, list) or len(gp) != len(ep):
                    fails.append(f"{label}.Posture length mismatch: got={len(gp) if isinstance(gp, list) else None} vs exp={len(ep)}")
                else:
                    for idx_p, (gpair, epair) in enumerate(zip(gp, ep)):
                        if len(gpair) != 2 or gpair[0] != epair[0] or abs(float(gpair[1]) - float(epair[1])) > 1e-4:
                            fails.append(f"{label}.Posture[{idx_p}] altered: got={gpair} vs exp={epair}")
                if has_lms:
                    lms = got_obj.get("LivingMotionScale")
                    if lms is None or abs(float(lms) - 1.0) > 1e-4:
                        fails.append(f"{label}.LivingMotionScale altered: got={lms} (must remain 1.0)")

            _check_personality_obj("cibermonge", snap, CIBERMONGE_FULL_SNAPSHOT)
            fb_got = snap.get("Fallback")
            if not fb_got:
                fails.append("cibermonge.Fallback is null!")
            else:
                _check_personality_obj("cibermonge.Fallback", fb_got, CIBERMONGE_FULL_SNAPSHOT["Fallback"])
            met = {
                "fields_checked": len(_STR_KEYS) + len(_BOOL_KEYS) + len(_FLOAT_KEYS) + len(_VEC3_KEYS) + 2,
                "fallback_present": fb_got is not None,
                "posture_pairs": len(snap.get("Posture") or []),
                "has_lms": has_lms,
            }
    results.append(_res("T2_FA10_01", "FA10", "Excluded '08 cibermonge' complete 37-field + Signature + Posture + Fallback compiled C# snapshot invariance", fails, "All 37 fields, Posture, Signature, and Fallback of cibermonge exact", met))

    # T2_FA10_02: Excluded `08 cibermonge` Zero Git Diff & Clean Git Status Across All 25 Paths
    fails, met = [], {}
    cib_paths = list(CIBERMONGE_FILES_SHA256.keys())
    rc_d, diff_out, err_d = git_run(ctx.repo_root, ["diff", "HEAD", "--"] + cib_paths)
    rc_s, st_out, err_s = git_run(ctx.repo_root, ["status", "--porcelain", "--"] + cib_paths)
    met = {"diff_rc": rc_d, "diff_bytes": len(diff_out), "status_rc": rc_s, "status_lines": len(st_out.splitlines())}
    if rc_d != 0:
        fails.append(f"git diff HEAD failed: {err_d.strip()}")
    elif diff_out.strip():
        fails.append(f"Non-empty git diff on excluded 08 cibermonge paths ({len(diff_out)} bytes)")
    if rc_s != 0:
        fails.append(f"git status --porcelain failed: {err_s.strip()}")
    elif st_out.strip():
        fails.append(f"Dirty git status on excluded 08 cibermonge paths: {st_out.strip()[:200]}")
    results.append(_res("T2_FA10_02", "FA10", "Zero git diff HEAD & clean git status across all 25 excluded '08 cibermonge' paths", fails, "Zero git diff or index/mode drift across all 25 cibermonge paths", met))

    # T2_FA10_03 (Independent Replacement #7): CLI Output-Path Security & Dangling-Symlink Guard + Unrelated Scenes/Core Immutability
    fails, met = [], {}
    repo_path = Path(ctx.repo_root).resolve()
    probe_tmp = tempfile.mkdtemp(prefix="e2e_pathguard_")
    os.chmod(probe_tmp, 0o700)
    guard_cases_passed = 0
    try:
        dang_link = Path(probe_tmp) / "dangling_escape"
        os.symlink(str(repo_path / ".agents" / "teamwork" / "escape_dir"), str(dang_link))
        traversal = os.path.join(probe_tmp, "..", os.path.relpath(str(repo_path / "bad.json"), os.path.dirname(probe_tmp)))
        reject_cases = [
            ("repo_assets", str(repo_path / "Game" / "Assets" / "bad_render")),
            ("repo_teamwork", str(repo_path / ".agents" / "teamwork" / "bad_dir")),
            ("tmp_teamwork", "/tmp/fake_proj/.agents/teamwork/bad.json"),
            ("dotdot_escape", traversal),
            ("dangling_symlink", str(dang_link)),
        ]
        for cname, bad_p in reject_cases:
            try:
                validate_safe_output_path(bad_p, "--render-dir", repo_path)
                fails.append(f"Output-path security guard failed to reject {cname}: '{bad_p}'")
            except ValueError:
                guard_cases_passed += 1
        ok_p = os.path.join(probe_tmp, "ok_subdir", "report.json")
        try:
            validate_safe_output_path(ok_p, "--json-out", repo_path)
            guard_cases_passed += 1
        except ValueError as exc:
            fails.append(f"Output-path security guard falsely rejected safe /tmp path '{ok_p}': {exc}")
    finally:
        shutil.rmtree(probe_tmp, ignore_errors=True)

    if ctx.render_dir:
        try:
            validate_safe_output_path(ctx.render_dir, "--render-dir", repo_path)
        except ValueError as exc:
            fails.append(f"Active ctx.render_dir unsafe: {exc}")

    rc_sc, sc_out, sc_err = git_run(
        ctx.repo_root,
        ["status", "--porcelain", "-z", "-uall", "--", "Game/Assets/Scenes", "Game/Assets/Scripts/Core"],
    )
    unauth_sc = []
    if rc_sc != 0:
        fails.append(f"git status --porcelain -z -uall on Scenes/Core failed (rc={rc_sc}): {sc_err.strip()}")
    else:
        tokens = sc_out.split("\0")
        idx = 0
        while idx < len(tokens):
            tok = tokens[idx]
            idx += 1
            if not tok:
                continue
            if len(tok) < 4 or tok[2] != " ":
                unauth_sc.append(tok)
                continue
            xy = tok[:2]
            rel_p = tok[3:]
            if "R" in xy or "C" in xy:
                orig_p = tokens[idx] if idx < len(tokens) else ""
                idx += 1
                unauth_sc.append(f"{xy.strip()}:{orig_p}->{rel_p}")
            elif rel_p not in PREEXISTING_SCENES_CORE_4_FILES or xy != " M":
                unauth_sc.append(f"{xy}:{rel_p}")
        if unauth_sc:
            fails.append(f"Unauthorized edits/files in unrelated Scenes/Core paths: {unauth_sc[:5]}")
    met = {"path_guard_cases": f"{guard_cases_passed}/6", "unauthorized_scenes_core": unauth_sc}
    results.append(_res("T2_FA10_03", "FA10", "CLI output-path & dangling-symlink security guard (6 cases) + zero unauthorized Scenes/Core edits", fails, "All 6 path/symlink security cases passed and unrelated Scenes/Core untouched", met))

    # T2_FA10_04 (Independent Replacement #8): Pre-Existing Untracked Git-State (`??`), Structural UI Asset Integrity & Zero Orphaned `.meta` Files
    fails, met = [], {}
    untracked_paths = list(PREEXISTING_UNTRACKED_FILES.keys())
    rc_u, st_u, err_u = git_run(ctx.repo_root, ["status", "--porcelain", "--"] + untracked_paths)
    untracked_qq_ok = 0
    if rc_u != 0:
        fails.append(f"git status --porcelain failed on untracked UI files: {err_u.strip()}")
    else:
        st_map = {}
        for line in st_u.splitlines():
            if len(line) >= 4:
                st_map[line[3:].strip().strip('"')] = line[:2]
        for rel in untracked_paths:
            code = st_map.get(rel)
            if code != "??":
                fails.append(f"Pre-existing untracked UI asset '{rel}' git status={code!r} != '??' (must stay untracked/unstaged!)")
            else:
                untracked_qq_ok += 1

    # Structural validity of pre-existing UI assets & excluded 08 cibermonge UI images
    hg_png = os.path.join(ctx.repo_root, "Game/Assets/Resources/Textures/UI/Loading/loading_bar_frame_hourglass.png")
    try:
        with Image.open(hg_png) as im_hg:
            if im_hg.size != (997, 164) or im_hg.mode != "RGBA":
                fails.append(f"loading_bar_frame_hourglass.png dims/mode={im_hg.size}/{im_hg.mode} != (997,164)/RGBA")
    except Exception as exc:
        fails.append(f"loading_bar_frame_hourglass.png unreadable: {exc}")

    sh_path = os.path.join(ctx.repo_root, "Game/Assets/Resources/Shaders/UI/UI_LoadingSandsOfTime.shader")
    sh_meta_path = sh_path + ".meta"
    mat_ui_path = os.path.join(ctx.repo_root, "Game/Assets/Resources/UI/LoadingSandsOfTime.mat")
    try:
        sh_txt = open(sh_path, "r", encoding="utf-8").read()
        if not sh_txt.lstrip().startswith('Shader "UI/LoadingSandsOfTime"'):
            fails.append("UI_LoadingSandsOfTime.shader missing expected Shader header")
        shm_txt = open(sh_meta_path, "r", encoding="utf-8").read()
        shm_m = re.search(r"(?m)^guid:\s*([0-9a-fA-F]{32})\s*$", shm_txt)
        sh_guid = shm_m.group(1).lower() if shm_m else None
        mat_txt = open(mat_ui_path, "r", encoding="utf-8").read()
        if not mat_txt.lstrip().startswith("%YAML 1.1"):
            fails.append("LoadingSandsOfTime.mat missing %YAML 1.1 header")
        mm_m = re.search(r"m_Shader:\s*\{fileID:\s*\d+,\s*guid:\s*([0-9a-fA-F]{32}),", mat_txt)
        mat_sh_guid = mm_m.group(1).lower() if mm_m else None
        if not sh_guid or mat_sh_guid != sh_guid:
            fails.append(f"LoadingSandsOfTime.mat shader GUID {mat_sh_guid} != shader.meta {sh_guid}")
    except Exception as exc:
        fails.append(f"Pre-existing loading shader/material unreadable: {exc}")

    cib_ui_imgs = (
        "Game/Assets/Resources/Textures/UI/Deities/cibermonge_lv100.jpg",
        "Game/Assets/Resources/Textures/UI/Portraits/cibermonge.jpg",
        "Game/Assets/Resources/Textures/UI/Professions/Cards/card_cibermonge.png",
        "Game/Assets/Resources/Textures/UI/Skills/arc_08_cibermonge.png",
    )
    for rel_img in cib_ui_imgs:
        full_img = os.path.join(ctx.repo_root, rel_img)
        try:
            with Image.open(full_img) as im_c:
                if im_c.size[0] <= 0 or im_c.size[1] <= 0:
                    fails.append(f"cibermonge UI image zero dimensions: {rel_img}")
        except Exception as exc:
            fails.append(f"cibermonge UI image corrupt/missing {rel_img}: {exc}")

    # Zero orphaned .meta files across Classes/, Materials/, Textures/, Animations/Hero/ & complete 22-class asset pairs
    orphan_metas = []
    for scan_rel in (CLASSES_MODELS_REL, CLASSES_MATS_REL, CLASSES_TEX_REL, HERO_ANIMS_REL):
        scan_dir = os.path.join(ctx.repo_root, scan_rel)
        if not os.path.isdir(scan_dir):
            fails.append(f"Missing asset directory: {scan_rel}")
            continue
        for fn in os.listdir(scan_dir):
            if fn.endswith(".meta"):
                paired = os.path.join(scan_dir, fn[:-5])
                if not os.path.exists(paired):
                    orphan_metas.append(os.path.join(scan_rel, fn))
    if orphan_metas:
        fails.append(f"Orphaned .meta file(s) detected: {orphan_metas[:5]}")

    missing_pairs = []
    for cls_all in ALL_22_CLASSES:
        m_fbx = os.path.join(ctx.repo_root, CLASSES_MODELS_REL, f"{cls_all.model_stem}.fbx")
        i_fbx = os.path.join(ctx.repo_root, HERO_ANIMS_REL, f"{cls_all.idle_stem}.fbx")
        for fbx_p in (m_fbx, i_fbx):
            if not os.path.isfile(fbx_p) or os.path.getsize(fbx_p) <= 10240:
                missing_pairs.append(os.path.basename(fbx_p))
            meta_p = fbx_p + ".meta"
            if not os.path.isfile(meta_p) or os.path.getsize(meta_p) <= 100:
                missing_pairs.append(os.path.basename(meta_p))
    if missing_pairs:
        fails.append(f"Missing or truncated 22-class FBX/.meta assets: {missing_pairs[:6]}")

    met = {"untracked_qq_ok": f"{untracked_qq_ok}/6", "orphan_metas": len(orphan_metas), "missing_pairs": len(missing_pairs)}
    results.append(_res("T2_FA10_04", "FA10", "Pre-existing untracked git state ('??'), structural UI integrity & zero orphaned character .meta files", fails, "Untracked git state, UI asset structure, and 22-class asset/.meta pairs intact", met))

    # T2_FA10_05: Zero Leaked Temp/Render/Build/JSON Files in Git Working Tree (Fail-Closed on git error)
    fails, met = [], {}
    rc, st_out, st_err = git_run(ctx.repo_root, ["status", "--short"])
    leaks = []
    if rc != 0:
        fails.append(f"git status --short failed (rc={rc}): {st_err.strip()}")
    else:
        for line in st_out.splitlines():
            p = line[3:].strip()
            if p.endswith(("_contact_sheet.png", ".csproj", ".dll", ".pdb", ".pyc")) or "/obj/" in p or "/bin/" in p or "__pycache__" in p:
                leaks.append(p)
        if leaks:
            fails.append(f"Leaked test/render/build files in git tree: {leaks[:6]}")
    met = {"git_rc": rc, "leaked_count": len(leaks)}
    results.append(_res("T2_FA10_05", "FA10", "Zero leaked contact sheets, .csproj/obj/bin, or .pyc artifacts in git working tree", fails, "Zero temporary or build artifacts leaked into repo", met))

    return results
