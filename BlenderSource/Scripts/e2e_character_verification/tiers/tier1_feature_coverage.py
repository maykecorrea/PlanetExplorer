"""Tier 1 — Feature Coverage (Isolated Requirement Tests).

58 genuinely distinct, opaque-box requirement tests spanning all 10 Feature Areas (FA01-FA10):
  FA01: 6 | FA02: 6 | FA03: 5 | FA04: 6 | FA05: 6 | FA06: 6 | FA07: 6 | FA08: 6 | FA09: 6 | FA10: 5
"""

import hashlib
import os
from typing import Any, Dict, List

from common.cache_context import (
    E2ECacheContext,
    TestResult,
    check_phantom_weapon_grip,
    git_run,
    sha256_file,
)
from common.constants import (
    CIBERMONGE_FILES_SHA256,
    EXCLUDED_CLASS_ID,
    PREEXISTING_MODIFIED_FILES,
    PREEXISTING_UNTRACKED_FILES,
    TECELA_NEON_IDENTITY,
    THRESHOLDS as T,
    ClassSpec,
)


def _bm_ok(bm: Dict[str, Any], cid: str, failures: List[str]) -> bool:
    d = bm.get(cid)
    if not d or "error" in d:
        failures.append(f"{cid}: Blender metric extraction error: {d.get('error') if d else 'missing'}")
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
        tier=1,
        feature_area=fa,
        title=title,
        passed=passed,
        summary=summary,
        failures=failures,
        metrics=metrics,
    )


def _target_specs(ctx: E2ECacheContext) -> List[ClassSpec]:
    return [c for c in ctx.selected_classes if not c.excluded]


def run_tier1(ctx: E2ECacheContext) -> List[TestResult]:
    results: List[TestResult] = []
    specs = ctx.selected_classes
    bm = ctx.get_blender_metrics()
    dn = ctx.get_dotnet_report()
    dn_data = dn.get("data", {}) if dn.get("exec_ok") else {}

    # =========================================================================
    # FA01 — Req 1: Front Posture Alignment (6 tests)
    # =========================================================================

    # T1_FA01_01: Mean Hips Yaw Dead-Front
    fails, met = [], {}
    for c in specs:
        if not _bm_ok(bm, c.class_id, fails):
            continue
        v = bm[c.class_id]["posture"]["hips_yaw_delta_deg"]["mean"]
        met[c.class_id] = v
        if abs(v) > T["hips_yaw_mean_max"]:
            fails.append(f"{c.class_id}: hips_yaw_delta_mean={v:+.2f} deg (limit +/-{T['hips_yaw_mean_max']} deg)")
    results.append(_res("T1_FA01_01", "FA01", "Mean hips yaw dead-front alignment (|yawΔ| <= 3.0 deg)", fails, "All selected classes dead-front on hips yaw", met))

    # T1_FA01_02: Mean Spine2/Chest Yaw Dead-Front
    fails, met = [], {}
    for c in specs:
        if not _bm_ok(bm, c.class_id, fails):
            continue
        v = bm[c.class_id]["posture"]["spine2_yaw_delta_deg"]["mean"]
        met[c.class_id] = v
        if abs(v) > T["spine2_yaw_mean_max"]:
            fails.append(f"{c.class_id}: spine2_yaw_delta_mean={v:+.2f} deg (limit +/-{T['spine2_yaw_mean_max']} deg)")
    results.append(_res("T1_FA01_02", "FA01", "Mean chest/shoulder yaw dead-front alignment (|s2_yawΔ| <= 3.0 deg)", fails, "All selected classes dead-front on upper chest yaw", met))

    # T1_FA01_03: Mean Horizontal Hips Centering
    fails, met = [], {}
    for c in specs:
        if not _bm_ok(bm, c.class_id, fails):
            continue
        v = bm[c.class_id]["posture"]["hips_x_cm"]["mean"]
        met[c.class_id] = v
        if abs(v) > T["hips_x_mean_cm_max"]:
            fails.append(f"{c.class_id}: hips_x_mean={v:+.2f} cm (limit +/-{T['hips_x_mean_cm_max']} cm)")
    results.append(_res("T1_FA01_03", "FA01", "Mean horizontal hips centering (|hips_x| <= 1.5 cm)", fails, "All selected classes horizontally centered at hips", met))

    # T1_FA01_04: Mean Horizontal Head Centering
    fails, met = [], {}
    for c in specs:
        if not _bm_ok(bm, c.class_id, fails):
            continue
        v = bm[c.class_id]["posture"]["head_x_cm"]["mean"]
        met[c.class_id] = v
        if abs(v) > T["head_x_mean_cm_max"]:
            fails.append(f"{c.class_id}: head_x_mean={v:+.2f} cm (limit +/-{T['head_x_mean_cm_max']} cm)")
    results.append(_res("T1_FA01_04", "FA01", "Mean horizontal head centering (|head_x| <= 2.0 cm)", fails, "All selected classes centered at head plumb line", met))

    # T1_FA01_05: Mean Hips & Shoulder Levelness (Roll)
    fails, met = [], {}
    for c in specs:
        if not _bm_ok(bm, c.class_id, fails):
            continue
        hr = bm[c.class_id]["posture"]["hips_roll_deg"]["mean"]
        sr = bm[c.class_id]["posture"]["shoulder_roll_deg"]["mean"]
        met[c.class_id] = {"hips_roll": hr, "shoulder_roll": sr}
        if abs(hr) > T["hips_roll_mean_max"] or abs(sr) > T["shoulder_roll_mean_max"]:
            fails.append(f"{c.class_id}: hips_roll={hr:+.2f} deg, sh_roll={sr:+.2f} deg (limit +/-2.5 deg)")
    results.append(_res("T1_FA01_05", "FA01", "Mean hips and shoulder horizontal levelness (|roll| <= 2.5 deg)", fails, "All selected classes have level hips and shoulders", met))

    # T1_FA01_06: Grounded Mesh Feet & Balanced Stance Width
    fails, met = [], {}
    for c in specs:
        if not _bm_ok(bm, c.class_id, fails):
            continue
        fzl = bm[c.class_id]["posed_mesh"]["foot_zmin_l_mm"]["mean"]
        fzr = bm[c.class_id]["posed_mesh"]["foot_zmin_r_mm"]["mean"]
        sw = bm[c.class_id]["posture"]["stance_width_m"]["mean"]
        met[c.class_id] = {"foot_z_l_mm": fzl, "foot_z_r_mm": fzr, "stance_w_m": sw}
        if not (T["foot_zmin_mm_min"] <= fzl <= T["foot_zmin_mm_max"]) or not (T["foot_zmin_mm_min"] <= fzr <= T["foot_zmin_mm_max"]):
            fails.append(f"{c.class_id}: mesh_foot_zmin L/R=({fzl:+.2f}, {fzr:+.2f}) mm (expected [-2.5, +3.0] mm)")
        if not (T["stance_width_m_min"] <= sw <= T["stance_width_m_max"]):
            fails.append(f"{c.class_id}: stance_width={sw:.3f} m (expected [0.20, 0.52] m)")
    results.append(_res("T1_FA01_06", "FA01", "Grounded foot mesh soles ([-2.5, +3.0] mm) and balanced stance width (0.20-0.52 m)", fails, "All selected classes grounded with balanced stance", met))

    # =========================================================================
    # FA02 — Req 2: Side Posture Alignment (6 tests)
    # =========================================================================

    # T1_FA02_01: Relative Torso Plumb-Line Lean
    fails, met = [], {}
    for c in specs:
        if not _bm_ok(bm, c.class_id, fails):
            continue
        v = bm[c.class_id]["posture"]["torso_lean_delta_deg"]["mean"]
        met[c.class_id] = v
        if not (T["torso_lean_delta_min"] <= v <= T["torso_lean_delta_max"]):
            fails.append(f"{c.class_id}: torso_lean_delta_mean={v:+.2f} deg (expected [{T['torso_lean_delta_min']}, {T['torso_lean_delta_max']}] deg)")
    results.append(_res("T1_FA02_01", "FA02", f"Side plumb-line torso lean upright (leanΔ in [{T['torso_lean_delta_min']}, +{T['torso_lean_delta_max']}] deg)", fails, "All selected classes upright on side plumb line", met))

    # T1_FA02_02: Upper-Chest Spine2 Pitch (No Backward Arch or Forward Hunch)
    fails, met = [], {}
    for c in specs:
        if not _bm_ok(bm, c.class_id, fails):
            continue
        v = bm[c.class_id]["posture"]["spine2_pitch_delta_deg"]["mean"]
        met[c.class_id] = v
        if not (T["spine2_pitch_delta_mean_min"] <= v <= T["spine2_pitch_delta_mean_max"]):
            fails.append(f"{c.class_id}: spine2_pitch_delta_mean={v:+.2f} deg (expected [{T['spine2_pitch_delta_mean_min']}, +{T['spine2_pitch_delta_mean_max']}] deg)")
    results.append(_res("T1_FA02_02", "FA02", f"Upper-chest Spine2 pitch upright (mean in [{T['spine2_pitch_delta_mean_min']}, +{T['spine2_pitch_delta_mean_max']}] deg)", fails, "All selected classes hold upright chest pitch without arch or hunch", met))

    # T1_FA02_03: Level/Proud Head Pitch (No Chin-Down Slouch)
    fails, met = [], {}
    for c in specs:
        if not _bm_ok(bm, c.class_id, fails):
            continue
        v = bm[c.class_id]["posture"]["head_pitch_deg"]["mean"]
        met[c.class_id] = v
        if not (T["head_pitch_mean_min"] <= v <= T["head_pitch_mean_max"]):
            fails.append(f"{c.class_id}: head_pitch_mean={v:+.2f} deg (expected [-1.5, +12.0] deg; negative=chin-down)")
    results.append(_res("T1_FA02_03", "FA02", "Head pitch level/proud (mean in [-1.5, +12.0] deg, never chin-down hunched)", fails, "All selected classes hold level/proud head posture", met))

    # T1_FA02_04: Natural Knee Angles (No Buckled Crouch)
    fails, met = [], {}
    for c in specs:
        if not _bm_ok(bm, c.class_id, fails):
            continue
        kl = bm[c.class_id]["posture"]["knee_l_deg"]["mean"]
        kr = bm[c.class_id]["posture"]["knee_r_deg"]["mean"]
        met[c.class_id] = {"knee_l": kl, "knee_r": kr}
        if not (T["knee_mean_min"] <= kl <= T["knee_mean_max"]) or not (T["knee_mean_min"] <= kr <= T["knee_mean_max"]):
            fails.append(f"{c.class_id}: knee_L/R_mean=({kl:.1f}, {kr:.1f}) deg (expected [142, 175] deg)")
    results.append(_res("T1_FA02_04", "FA02", "Natural knee extension angles (142-175 deg, no buckled crouch)", fails, "All selected classes have natural knee posture", met))

    # T1_FA02_05: Flat Foot Soles (No Toe/Heel Hover)
    fails, met = [], {}
    for c in specs:
        if not _bm_ok(bm, c.class_id, fails):
            continue
        sl = bm[c.class_id]["posed_mesh"]["sole_slp_l_mm"]["mean"]
        sr = bm[c.class_id]["posed_mesh"]["sole_slp_r_mm"]["mean"]
        met[c.class_id] = {"sole_l_mm": sl, "sole_r_mm": sr}
        if abs(sl) > T["sole_flatness_mean_mm_max"] or abs(sr) > T["sole_flatness_mean_mm_max"]:
            fails.append(f"{c.class_id}: sole_toe_minus_heel L/R=({sl:+.2f}, {sr:+.2f}) mm (limit +/-6.0 mm)")
    results.append(_res("T1_FA02_05", "FA02", "Flat foot soles without toe or heel hover (|toe-heel| <= 6.0 mm)", fails, "All selected classes plant foot soles flat", met))

    # T1_FA02_06: Ankle Clearance & Left/Right Foot Levelness
    fails, met = [], {}
    for c in specs:
        if not _bm_ok(bm, c.class_id, fails):
            continue
        al = bm[c.class_id]["posture"]["ankle_z_l_m"]["mean"]
        ar = bm[c.class_id]["posture"]["ankle_z_r_m"]["mean"]
        met[c.class_id] = {"ankle_z_l_m": al, "ankle_z_r_m": ar, "diff_m": round(abs(al - ar), 4)}
        if min(al, ar) <= T["ankle_z_min_m"] or abs(al - ar) >= 0.045:
            fails.append(f"{c.class_id}: ankle_z L/R=({al:.3f}, {ar:.3f}) m (min must > 0.030 m, |L-R| < 0.045 m)")
    results.append(_res("T1_FA02_06", "FA02", "Ankle clearance above ground (> 3.0 cm) and L/R ankle levelness (< 4.5 cm)", fails, "All selected classes have clean ankle clearance", met))

    # =========================================================================
    # FA03 — Req 3: Back Posture & Cloth Symmetry (5 tests)
    # =========================================================================

    # T1_FA03_01: Minimal Spine Twist
    fails, met = [], {}
    for c in specs:
        if not _bm_ok(bm, c.class_id, fails):
            continue
        v = bm[c.class_id]["posture"]["spine_twist_deg"]["mean"]
        met[c.class_id] = v
        if abs(v) > T["spine_twist_mean_max"]:
            fails.append(f"{c.class_id}: spine_twist_mean={v:+.2f} deg (limit +/-{T['spine_twist_mean_max']} deg)")
    results.append(_res("T1_FA03_01", "FA03", "Minimal spine twist between hips and chest (|twist| <= 4.0 deg)", fails, "All selected classes have untwisted back alignment", met))

    # T1_FA03_02: Zero Severe Dual-Leg Cloth Splitting
    fails, met = [], {}
    for c in specs:
        if not _bm_ok(bm, c.class_id, fails):
            continue
        v = bm[c.class_id]["rest"]["dual_leg_severe_verts"]
        met[c.class_id] = v
        if c.excluded:
            continue  # Excluded cibermonge legacy mesh untouched
        if v > T["dual_leg_severe_max"]:
            fails.append(f"{c.class_id}: dual_leg_severe_verts={v} (limit <= {T['dual_leg_severe_max']})")
    results.append(_res("T1_FA03_02", "FA03", "Zero severe dual-leg cloth splitting (min(wL,wR)>=0.25 verts <= 5)", fails, "No severe dual-leg cloth splits detected", met))

    # T1_FA03_03: Zero Back-Cloak Leg Pull
    fails, met = [], {}
    for c in specs:
        if not _bm_ok(bm, c.class_id, fails):
            continue
        v = bm[c.class_id]["rest"]["back_cloak_leg_pull_verts"]
        met[c.class_id] = v
        if c.excluded:
            continue
        if v > T["back_cloak_leg_pull_max"]:
            fails.append(f"{c.class_id}: back_cloak_leg_pull_verts={v} (limit <= {T['back_cloak_leg_pull_max']})")
    results.append(_res("T1_FA03_03", "FA03", "Zero back-cloak leg-pull weight tearing (<= 5 verts)", fails, "Back capes/cloaks cleanly decoupled from leg bones", met))

    # T1_FA03_04: Back/Torso Bilateral Symmetry Balance
    fails, met = [], {}
    for c in specs:
        if not _bm_ok(bm, c.class_id, fails):
            continue
        cx = bm[c.class_id]["rest"]["bilateral_back_cx_m"]
        asym = bm[c.class_id]["rest"]["bilateral_back_asym_m"]
        met[c.class_id] = {"back_cx_m": cx, "back_asym_m": asym}
        if abs(cx) > 0.035 or asym > 0.16:
            fails.append(f"{c.class_id}: back bilateral cx={cx:+.3f} m, asym={asym:.3f} m (limits 0.035 / 0.16 m)")
    results.append(_res("T1_FA03_04", "FA03", "Back geometry bilateral X balance (|cx| <= 3.5 cm, asym <= 16 cm)", fails, "Back geometry bilaterally balanced", met))

    # T1_FA03_05: Back Protrusion Depth & Rear Outlier Spike Bound (Exclusively owns ymax + rear spike gap)
    fails, met = [], {}
    for c in specs:
        if not _bm_ok(bm, c.class_id, fails):
            continue
        r = bm[c.class_id]["rest"]
        ymax = r["ymax"]
        spike_gap = r.get("back_y_max_minus_p99", 0.0)
        met[c.class_id] = {"rest_ymax": ymax, "back_y_max_minus_p99": spike_gap}
        if ymax > T["ymax_max"] or spike_gap > T["back_y_spike_gap_max"]:
            fails.append(
                f"{c.class_id}: back protrusion/spike anomaly rest_ymax={ymax:.3f}m (lim {T['ymax_max']}m), "
                f"ymax-p99={spike_gap:.3f}m (lim {T['back_y_spike_gap_max']}m)"
            )
    results.append(_res("T1_FA03_05", "FA03", f"Back silhouette depth (ymax <= {T['ymax_max']:.2f} m) & rear outlier spike bound (ymax-p99 <= {T['back_y_spike_gap_max']:.2f} m)", fails, "Back depth and rear silhouette spike gap cleanly bounded", met))

    # =========================================================================
    # FA04 — Req 4a: Mesh Integrity, Topology, Scale & Identity (6 tests)
    # =========================================================================

    # T1_FA04_01: Non-Manifold Pinhole Edge Count & Ratio
    fails, met = [], {}
    for c in specs:
        mf = ctx.get_model_fbx(c.class_id)
        g = mf.get("geometry") or {}
        tot_e = g.get("total_edges", 0)
        tris_g = g.get("tri_count", 0)
        nm, pct = g.get("non_manifold_edges", 0), round(g.get("non_manifold_ratio_pct", 0.0), 2)
        met[c.class_id] = {"nm_edges": nm, "nm_ratio_pct": pct, "total_edges": tot_e}
        if tot_e <= 0 or tris_g <= 0:
            fails.append(f"{c.class_id}: empty/corrupt mesh geometry (edges={tot_e}, tris={tris_g})")
            continue
        lim_n = T["nm_edges_ref_max"] if c.excluded else T["nm_edges_target_max"]
        lim_p = T["nm_ratio_ref_max"] if c.excluded else T["nm_ratio_target_max"]
        if nm > lim_n or pct > lim_p:
            fails.append(f"{c.class_id}: nm_edges={nm} ({pct}%) exceeds limit ({lim_n} / {lim_p}%)")
    results.append(_res("T1_FA04_01", "FA04", f"Clean mesh topology (non-manifold edges <= {T['nm_edges_target_max']:,} and <= {T['nm_ratio_target_max']:.1f}%)", fails, "Mesh non-manifold edge density within bounds", met))

    # T1_FA04_02: Triangle Budget & FBX File Size
    fails, met = [], {}
    for c in specs:
        mf = ctx.get_model_fbx(c.class_id)
        tris = (mf.get("geometry") or {}).get("tri_count", 0)
        kb = round(mf["file_size_kb"], 1)
        met[c.class_id] = {"tris": tris, "file_kb": kb}
        if tris <= 0 or tris > T["tris_max"] or kb > T["file_kb_max"]:
            fails.append(f"{c.class_id}: tris={tris}, file_kb={kb} KB (expected 1..{T['tris_max']} tris / <= {T['file_kb_max']} KB)")
    results.append(_res("T1_FA04_02", "FA04", "Mesh triangle budget (<= 50K tris) and FBX size (<= 2,600 KB)", fails, "All selected meshes within tri and file-size budget", met))

    # T1_FA04_03: Positive Outward Signed Volume & Zero NaN Vertices
    fails, met = [], {}
    for c in specs:
        mf = ctx.get_model_fbx(c.class_id)
        g = mf.get("geometry") or {}
        vol, nans = round(g.get("signed_volume", 0.0), 4), g.get("nan_vertex_count", 0)
        met[c.class_id] = {"signed_vol": vol, "nan_verts": nans}
        if vol <= 0.02 or nans > 0:
            fails.append(f"{c.class_id}: signed_vol={vol}, nan_verts={nans}")
    results.append(_res("T1_FA04_03", "FA04", "Outward positive signed mesh volume (> 0.02 m^3) and zero NaN vertices", fails, "All selected meshes have valid outward normals and finite vertices", met))

    # T1_FA04_04: Canonical Height, Mixamo Armature Scale, Rest Grounding & Single-Mesh FBX
    fails, met = [], {}
    for c in specs:
        mf = ctx.get_model_fbx(c.class_id)
        g = mf.get("geometry") or {}
        h = round(g.get("bbox_size", (0.0, 0.0, 0.0))[2], 3)
        s = round(mf["armature_scale"], 6)
        zmin = round(g.get("rest_zmin_mm", 999.0), 2)
        gcnt = mf.get("geometry_count", 0)
        met[c.class_id] = {"height_m": h, "arm_scale": s, "rest_zmin_mm": zmin, "geometry_count": gcnt}
        if gcnt != 1:
            fails.append(f"{c.class_id}: FBX Mesh geometry_count={gcnt} != 1 (stray multi-mesh object detected!)")
        if not (T["height_m_min"] <= h <= T["height_m_max"]):
            fails.append(f"{c.class_id}: height={h} m (expected [1.74, 2.02] m)")
        if not (T["arm_scale_min"] <= s <= T["arm_scale_max"]):
            fails.append(f"{c.class_id}: armature_scale={s} (expected [0.0080, 0.0092])")
        if abs(zmin) > T["rest_zmin_mm_max"]:
            fails.append(f"{c.class_id}: rest_zmin={zmin:+.2f} mm (limit +/-3.0 mm)")
    results.append(_res("T1_FA04_04", "FA04", "Single-mesh FBX (geom==1), canonical height (1.74-2.02 m), Mixamo scale & rest grounding", fails, "All selected meshes single-mesh and aligned in height, scale, and floor Z", met))

    # T1_FA04_05: Valid URP Lit Material & Complete 2K PBR Texture Set
    fails, met = [], {}
    for c in specs:
        mc = ctx.get_material_chain(c.class_id)
        met[c.class_id] = {"ok": mc["ok"], "shader_ok": mc["shader_ok"], "ext_ok": mc["ext_guid_ok"]}
        if not mc["ok"]:
            fails.append(f"{c.class_id}: " + "; ".join(mc["issues"]))
    results.append(_res("T1_FA04_05", "FA04", "Valid Mat_Class_* URP Lit material & PBR texture chain (INTERACTABLE_VISUAL_GUARD)", fails, "All selected classes have valid URP Lit materials & PBR textures", met))

    # T1_FA04_06: Valid UV Mapping & Class_17_TecelaNeon Identity
    fails, met = [], {}
    for c in specs:
        mf = ctx.get_model_fbx(c.class_id)
        g = mf.get("geometry") or {}
        if not g or "loop_uv_mean" not in g:
            fails.append(f"{c.class_id}: missing/corrupt FBX mesh geometry (no UV data)")
            met[c.class_id] = {"uv_mean": None, "uv_count": 0}
            continue
        u, v = g["loop_uv_mean"]
        uv_cnt = g.get("uv_count", 0)
        met[c.class_id] = {"uv_mean": [round(u, 4), round(v, 4)], "uv_count": uv_cnt}
        if uv_cnt == 0 or not (0.05 <= u <= 0.95 and 0.05 <= v <= 0.95):
            fails.append(f"{c.class_id}: degenerate UVs count={uv_cnt}, mean=({u:.4f}, {v:.4f})")
        if c.class_id == "tecela_neon":
            idu = TECELA_NEON_IDENTITY
            if abs(u - idu["uv_mean_u"]) > idu["uv_tol"] or abs(v - idu["uv_mean_v"]) > idu["uv_tol"]:
                fails.append(f"tecela_neon: UV mean ({u:.4f}, {v:.4f}) != genuine TecelaNeon ({idu['uv_mean_u']}, {idu['uv_mean_v']}) — possible Class_16 spoof!")
    results.append(_res("T1_FA04_06", "FA04", "Valid UV layout across all classes + genuine Class_17_TecelaNeon UV identity", fails, "UV coordinates valid and Class_17 identity verified", met))

    # =========================================================================
    # FA05 — Req 4b: Zero Rigging/Pose Deformations & Hallucinations (6 tests)
    # =========================================================================

    # T1_FA05_01: Posed Max Edge Stretch Ceiling
    fails, met = [], {}
    for c in specs:
        if not _bm_ok(bm, c.class_id, fails):
            continue
        v = bm[c.class_id]["posed_mesh"]["max_stretch"]
        met[c.class_id] = v
        if c.excluded:
            continue
        if v >= T["max_stretch_target"]:
            fails.append(f"{c.class_id}: max_stretch={v:.2f}x (limit < {T['max_stretch_target']}x)")
    results.append(_res("T1_FA05_01", "FA05", "Rest-vs-posed max edge stretch ceiling (< 3.5x)", fails, "All target classes under max edge stretch ceiling", met))

    # T1_FA05_02: Extreme Stretch Spike Elimination (>2.5x <= 25, >4.0x == 0)
    fails, met = [], {}
    for c in specs:
        if not _bm_ok(bm, c.class_id, fails):
            continue
        g25 = bm[c.class_id]["posed_mesh"]["edges_gt_2_5x"]
        g40 = bm[c.class_id]["posed_mesh"]["edges_gt_4_0x"]
        met[c.class_id] = {"gt_2_5x": g25, "gt_4_0x": g40}
        if c.excluded:
            continue
        if g25 > T["edges_gt_2_5x_target_max"] or g40 > T["edges_gt_4_0x_target_max"]:
            fails.append(f"{c.class_id}: edges >2.5x={g25} (lim 25), >4.0x={g40} (lim 0)")
    results.append(_res("T1_FA05_02", "FA05", "Minimal >2.5x stretched edges (<= 25) and ZERO >4.0x spikes", fails, "Zero extreme edge-stretch spikes across target classes", met))

    # T1_FA05_03: Zero Collapsed Edges (<0.4x <= 25)
    fails, met = [], {}
    for c in specs:
        if not _bm_ok(bm, c.class_id, fails):
            continue
        lt = bm[c.class_id]["posed_mesh"]["edges_lt_0_4x"]
        met[c.class_id] = lt
        if c.excluded:
            continue
        if lt > T["edges_lt_0_4x_target_max"]:
            fails.append(f"{c.class_id}: collapsed edges (<0.4x)={lt} (limit <= {T['edges_lt_0_4x_target_max']})")
    results.append(_res("T1_FA05_03", "FA05", "Zero collapsed elbow/forearm/hand edges (<0.4x <= 25)", fails, "No joint edge collapse detected", met))

    # T1_FA05_04: Zero Arm-Through-Torso Clipping
    fails, met = [], {}
    for c in specs:
        if not _bm_ok(bm, c.class_id, fails):
            continue
        cv = bm[c.class_id]["posed_mesh"]["arm_torso_clip_verts"]
        met[c.class_id] = cv
        if cv > T["arm_torso_clip_max"]:
            fails.append(f"{c.class_id}: arm_torso_clip_verts={cv} (limit <= {T['arm_torso_clip_max']})")
    results.append(_res("T1_FA05_04", "FA05", "Zero arm-through-torso clipping (<= 15 verts)", fails, "Zero arm-torso self-penetration detected", met))

    # T1_FA05_05: Zero Head-to-Arm Weight Bleed
    fails, met = [], {}
    for c in specs:
        if not _bm_ok(bm, c.class_id, fails):
            continue
        hb = bm[c.class_id]["rest"]["head_arm_bleed_pct"]
        met[c.class_id] = hb
        if c.excluded:
            continue
        if hb > T["head_arm_bleed_pct_target_max"]:
            fails.append(f"{c.class_id}: head_arm_bleed={hb:.1f}% (limit <= {T['head_arm_bleed_pct_target_max']}%)")
    results.append(_res("T1_FA05_05", "FA05", "Rigid head/helmet weights free of arm bleed (<= 5.0%)", fails, "Head/helmet cleanly isolated from arm weights", met))

    # T1_FA05_06: Canonical 78-Bone T-Pose Symmetry & Hand Vertex Coverage
    fails, met = [], {}
    for c in specs:
        if not _bm_ok(bm, c.class_id, fails):
            continue
        bc = bm[c.class_id]["bone_count"]
        asym = bm[c.class_id]["rest"]["tpose_arm_sym_deg"]
        fasym = bm[c.class_id]["rest"]["tpose_forearm_sym_deg"]
        lhv = bm[c.class_id]["rest"]["lhand_verts"]
        rhv = bm[c.class_id]["rest"]["rhand_verts"]
        met[c.class_id] = {"bones": bc, "arm_sym_deg": asym, "fa_sym_deg": fasym, "lh_v": lhv, "rh_v": rhv}
        if bc != 78:
            fails.append(f"{c.class_id}: bone_count={bc} != 78")
        if asym > T["tpose_arm_sym_deg_max"] or fasym > T["tpose_arm_sym_deg_max"]:
            fails.append(f"{c.class_id}: T-pose arm asymmetry={asym:.2f}/{fasym:.2f} deg (limit <= 2.5 deg)")
        if lhv < T["hand_verts_min"] or rhv < T["hand_verts_min"]:
            fails.append(f"{c.class_id}: hand verts L/R=({lhv}, {rhv}) (min 40 each)")
    results.append(_res("T1_FA05_06", "FA05", "Canonical 78-bone T-Pose symmetry (<= 2.5 deg) & intact hand mesh (>= 40 verts)", fails, "All selected rigs have canonical 78-bone symmetric T-pose", met))

    # =========================================================================
    # FA06 — Req 5: Weapon-Free Hands, Geometry & Showcase Stage (6 tests)
    # =========================================================================

    # T1_FA06_01: Stage ShowWeaponsOnStage == false
    fails, met = [], {}
    if not dn.get("exec_ok"):
        fails.append("dotnet harness failed to execute")
    else:
        sw = dn_data["stage"]["show_weapons_on_stage"]
        met = {"show_weapons_on_stage": sw}
        if sw is not False:
            fails.append(f"Hero3DInspectionStage.ShowWeaponsOnStage={sw} (expected False)")
    results.append(_res("T1_FA06_01", "FA06", "Hero3DInspectionStage.ShowWeaponsOnStage == false", fails, "Showcase stage hides weapons (ShowWeaponsOnStage=false)", met))

    # T1_FA06_02: Zero Mesh-Baked Protruding Weapons & Single-Mesh Character Object
    fails, met = [], {}
    for c in specs:
        if not _bm_ok(bm, c.class_id, fails):
            continue
        r = bm[c.class_id]["rest"]
        mcnt = bm[c.class_id].get("mesh_object_count", r.get("mesh_object_count", 0))
        met[c.class_id] = {"bbox_d": r["bbox_d"], "ymin": r["ymin"], "mesh_object_count": mcnt}
        if mcnt != 1:
            fails.append(f"{c.class_id}: mesh_object_count={mcnt} != 1 (unattached extra weapon/prop mesh object!)")
        if r["bbox_d"] > T["bbox_d_max"] or r["ymin"] < T["ymin_min"]:
            fails.append(f"{c.class_id}: baked-weapon depth/front protrusion D={r['bbox_d']:.3f}m Ymin={r['ymin']:+.2f}m (limits D<={T['bbox_d_max']}, Ymin>={T['ymin_min']})")
    results.append(_res("T1_FA06_02", "FA06", f"Zero mesh-baked front weapons & single mesh object (D <= {T['bbox_d_max']:.2f} m, Ymin >= {T['ymin_min']:.2f} m, meshes == 1)", fails, "No mesh-baked front weapons or stray extra mesh objects detected", met))

    # T1_FA06_03: Zero Back-Scabbard Arm Weight Bleed
    fails, met = [], {}
    for c in specs:
        if not _bm_ok(bm, c.class_id, fails):
            continue
        v = bm[c.class_id]["rest"]["back_arm_bleed_verts"]
        met[c.class_id] = v
        if c.excluded:
            continue
        if v > T["back_arm_bleed_target_max"]:
            fails.append(f"{c.class_id}: back_arm_bleed_verts={v} (limit <= {T['back_arm_bleed_target_max']})")
    results.append(_res("T1_FA06_03", "FA06", "Zero back-scabbard/back-ornament arm weight bleed (<= 20 verts)", fails, "Back ornaments/scabbards decoupled from arm bones", met))

    # T1_FA06_04: Zero Phantom 1H/2H Weapon-Grip Poses in Authored Idles
    fails, met = [], {}
    for c in specs:
        if not _bm_ok(bm, c.class_id, fails):
            continue
        g = bm[c.class_id]["grip"]
        an = bm[c.class_id]["animation"]
        met[c.class_id] = g
        if c.excluded:
            continue
        reason = check_phantom_weapon_grip(g, an)
        if reason:
            fails.append(f"{c.class_id}: {reason}")
    results.append(_res("T1_FA06_04", "FA06", "Zero phantom 1H/2H clenched weapon-grip poses in Idle_Authored_*.fbx", fails, "No phantom 1H or 2H clenched weapon grips detected", met))

    # T1_FA06_05: Catalog AuthoredBladeDir == Vector3.zero for Target Classes
    fails, met = [], {}
    if not dn.get("exec_ok"):
        fails.append("dotnet harness failed to execute")
    else:
        entries = dn_data["catalog"]["entries"]
        for c in specs:
            e = entries.get(c.class_id)
            if not e:
                fails.append(f"{c.class_id}: missing in CharacterIdlePersonalityCatalog")
                continue
            met[c.class_id] = {"blade_dir": e["blade_dir"], "is_zero": e["blade_dir_is_zero"]}
            if c.excluded:
                if e["blade_dir_is_zero"]:
                    fails.append("cibermonge: excluded benchmark AuthoredBladeDir was unexpectedly zeroed!")
            else:
                if not e["blade_dir_is_zero"]:
                    fails.append(f"{c.class_id}: AuthoredBladeDir={e['blade_dir']} != Vector3.zero")
    results.append(_res("T1_FA06_05", "FA06", "CharacterIdlePersonalityCatalog AuthoredBladeDir == Vector3.zero on target classes", fails, "All selected target classes have unarmed AuthoredBladeDir=zero", met))

    # T1_FA06_06: Combat Weapon Loadout Mappings Preserved (23/23 Weapons)
    fails, met = [], {}
    if not dn.get("exec_ok"):
        fails.append("dotnet harness failed to execute")
    else:
        w = dn_data["weapons"]
        met = {k: w[k] for k in ("calibrated_count", "used_count", "missing_fbx", "unused_weapons")}
        if w["calibrated_count"] != 23 or w["used_count"] != 23 or w["missing_fbx"] or w["unmapped_profiles"] or w["invalid_weapon_refs"] or w["unused_weapons"]:
            fails.append(f"Combat weapon loadout broken: cal={w['calibrated_count']}, used={w['used_count']}, missing={w['missing_fbx']}, unused={w['unused_weapons']}")
    results.append(_res("T1_FA06_06", "FA06", "Combat weapon loadouts preserved intact (23/23 calibrated weapons mapped & on disk)", fails, "All 23/23 combat weapons intact across 33 profiles", met))

    # =========================================================================
    # FA07 — Req 6a: Seamless Loop Mechanics & Frame-0 T-Pose Isolation (6 tests)
    # =========================================================================

    # T1_FA07_01: Binary FBX Take "Scene" (1.0, 204.0)
    fails, met = [], {}
    for c in specs:
        ib = ctx.get_idle_fbx(c.class_id)
        tk_name = ib["primary_take_name"]
        tk_span = ib["primary_take_local_frames"]
        met[c.class_id] = {"take": tk_name, "span": tk_span}
        if tk_name != "Scene" or not tk_span or abs(tk_span[0] - 1.0) > 0.05 or abs(tk_span[1] - 204.0) > 0.05:
            fails.append(f"{c.class_id}: FBX Take='{tk_name}' span={tk_span} (expected Scene (1.0, 204.0))")
    results.append(_res("T1_FA07_01", "FA07", "Idle FBX Take 'Scene' spans exact (1.0, 204.0) frames @ 30 fps", fails, "All selected idle FBXs have exact Scene (1.0, 204.0) takes", met))

    # T1_FA07_02: Unity .fbx.meta Clip Configuration
    fails, met = [], {}
    for c in specs:
        im = ctx.get_idle_meta(c.class_id)
        cl = im["clip"]
        met[c.class_id] = cl
        bad = []
        if cl.get("takeName") != "Scene":
            bad.append(f"takeName={cl.get('takeName')}")
        if cl.get("firstFrame") != 1.0 or cl.get("lastFrame") != 204.0:
            bad.append(f"frames={cl.get('firstFrame')}..{cl.get('lastFrame')}")
        if cl.get("loopTime") != 1 or cl.get("loopBlend") != 1:
            bad.append(f"loopTime={cl.get('loopTime')}, loopBlend={cl.get('loopBlend')}")
        if cl.get("heightFromFeet") != 0:
            bad.append(f"heightFromFeet={cl.get('heightFromFeet')}")
        if bad:
            fails.append(f"{c.class_id}: .meta clip error: {', '.join(bad)}")
    results.append(_res("T1_FA07_02", "FA07", "Unity Idle .fbx.meta clip settings (Scene 1..204, loopTime=1, loopBlend=1, heightFromFeet=0)", fails, "All selected idle .fbx.meta clip settings valid", met))

    # T1_FA07_03: Canonical Bind T-Pose & Frame-0 T-Pose Isolation
    fails, met = [], {}
    for c in specs:
        ib = ctx.get_idle_fbx(c.class_id)
        has_f0 = ib["has_frame_0_key"]
        f0_diff = round(ib["frame_0_max_diff_from_rest_deg"], 3)
        met[c.class_id] = {"has_f0": has_f0, "f0_diff_deg": f0_diff, "bones": ib["mixamo_bone_count"]}
        if ib["mixamo_bone_count"] != 78:
            fails.append(f"{c.class_id}: idle FBX mixamo bone count={ib['mixamo_bone_count']} != 78")
        if has_f0 and f0_diff > T["f0_tpose_diff_deg_max"]:
            fails.append(f"{c.class_id}: Frame 0 key deviates {f0_diff:.2f} deg from canonical T-Pose (limit <= 1.0 deg)")
    results.append(_res("T1_FA07_03", "FA07", "Canonical 78-bone bind T-Pose and Frame-0 T-Pose key accuracy (<= 1.0 deg)", fails, "Bind T-Pose and Frame-0 isolation valid", met))

    # T1_FA07_04: Frame 1 Is Genuinely Posed (NOT T-Pose)
    fails, met = [], {}
    for c in specs:
        ib = ctx.get_idle_fbx(c.class_id)
        f1_diff = round(ib["frame_1_max_diff_from_rest_deg"], 2)
        met[c.class_id] = f1_diff
        if f1_diff < T["f1_posed_diff_deg_min"]:
            fails.append(f"{c.class_id}: Frame 1 is T-Pose (max diff from rest={f1_diff:.2f} deg < 5.0 deg)!")
    results.append(_res("T1_FA07_04", "FA07", "Frame 1 is genuinely posed (not T-Pose, diff from rest >= 5.0 deg)", fails, "Frame 1 is properly posed on all selected classes", met))

    # T1_FA07_05: Zero Frame-1 -> Frame-2 T-Pose Pop
    fails, met = [], {}
    for c in specs:
        if not _bm_ok(bm, c.class_id, fails):
            continue
        an = bm[c.class_id]["animation"]
        pop_deg = an["f1_f2_max_rot_jump_deg"]
        pop_mm = an["f1_f2_hips_jump_mm"]
        met[c.class_id] = {"f1_f2_deg": pop_deg, "f1_f2_hips_mm": pop_mm}
        if pop_deg > T["f1_f2_pop_deg_max"] or pop_mm > T["f1_f2_hips_mm_max"]:
            fails.append(f"{c.class_id}: Frame 1->2 pop={pop_deg:.2f} deg / {pop_mm:.1f} mm (limits 5.0 deg / 8.0 mm)")
    results.append(_res("T1_FA07_05", "FA07", "Zero Frame 1->2 T-Pose snap/pop (<= 5.0 deg, <= 8.0 mm)", fails, "Zero Frame 1->2 T-Pose pops detected", met))

    # T1_FA07_06: Exact Loop Seam Wrap Frame 1 <-> Frame 204
    fails, met = [], {}
    for c in specs:
        if not _bm_ok(bm, c.class_id, fails):
            continue
        an = bm[c.class_id]["animation"]
        w_deg = an["wrap_f1_f204_max_rot_deg"]
        w_mm = an["wrap_f1_f204_hips_mm"]
        met[c.class_id] = {"wrap_deg": w_deg, "wrap_hips_mm": w_mm}
        if w_deg > T["wrap_f1_f204_deg_max"] or w_mm > T["wrap_f1_f204_hips_mm_max"]:
            fails.append(f"{c.class_id}: loop wrap f1<->f204={w_deg:.2f} deg / {w_mm:.2f} mm (limits 1.0 deg / 2.0 mm)")
    results.append(_res("T1_FA07_06", "FA07", "Exact loop seam closure Frame 1 <-> Frame 204 (<= 1.0 deg, <= 2.0 mm)", fails, "Exact seamless 204-frame loop wrap verified", met))

    # =========================================================================
    # FA08 — Req 6b: Living Natural Motion, Foot-IK & Driver Coordination (6 tests)
    # =========================================================================

    # T1_FA08_01: Multi-Bone Active Living Motion & Spine Breathing
    fails, met = [], {}
    for c in specs:
        if not _bm_ok(bm, c.class_id, fails):
            continue
        an = bm[c.class_id]["animation"]
        ab = an["active_bones_excl_f1"]
        sp = an["spine_mot_excl_f1_deg"]
        met[c.class_id] = {"active_bones": ab, "spine_mot_deg": sp}
        if c.excluded:
            continue
        if ab < T["active_bones_target_min"] or sp < T["spine_mot_target_min"]:
            fails.append(f"{c.class_id}: frozen clip active_bones={ab} (min 8), spine_mot={sp:.2f} deg (min 1.8 deg)")
    results.append(_res("T1_FA08_01", "FA08", "Genuine multi-bone living motion (active_bones >= 8, spine_mot >= 1.8 deg)", fails, "Genuine multi-bone living motion verified", met))

    # T1_FA08_02: Natural Head Glance & Arm/Hand Living Excursion
    fails, met = [], {}
    for c in specs:
        if not _bm_ok(bm, c.class_id, fails):
            continue
        an = bm[c.class_id]["animation"]
        hm = an["head_mot_excl_f1_deg"]
        am = an["arm_mot_excl_f1_deg"]
        he = max(an["rh_exc_excl_f1_mm"], an["lh_exc_excl_f1_mm"])
        met[c.class_id] = {"head_mot_deg": hm, "arm_mot_deg": am, "max_hand_exc_mm": he}
        if c.excluded:
            continue
        if hm < T["head_mot_target_min"] or am < T["arm_mot_target_min"] or he < T["hand_exc_mm_target_min"]:
            fails.append(f"{c.class_id}: insufficient life head_mot={hm:.2f} deg (min 2.0), arm_mot={am:.2f} deg (min 2.0), hand_exc={he:.1f} mm (min 20)")
    results.append(_res("T1_FA08_02", "FA08", "Living head and arm natural movement (head >= 2 deg, arm >= 2 deg, hand >= 20 mm)", fails, "Living head and arm movement verified", met))

    # T1_FA08_03: All-204-Frame Foot-IK Horizontal Grounding (Zero Foot Slide)
    fails, met = [], {}
    for c in specs:
        if not _bm_ok(bm, c.class_id, fails):
            continue
        an = bm[c.class_id]["animation"]
        sl, sr = an["foot_slide_l_mm"], an["foot_slide_r_mm"]
        met[c.class_id] = {"slide_l_mm": sl, "slide_r_mm": sr}
        if sl > T["foot_slide_mm_max"] or sr > T["foot_slide_mm_max"]:
            fails.append(f"{c.class_id}: all-204-frame foot slide L/R=({sl:.1f}, {sr:.1f}) mm (limit <= 2.0 mm)")
    results.append(_res("T1_FA08_03", "FA08", "All-204-frame Foot-IK horizontal grounding (foot_slide <= 2.0 mm)", fails, "Feet locked solidly with <= 2.0 mm slide across all 204 frames", met))

    # T1_FA08_04: All-204-Frame Foot-IK Vertical Stability
    fails, met = [], {}
    for c in specs:
        if not _bm_ok(bm, c.class_id, fails):
            continue
        an = bm[c.class_id]["animation"]
        zl, zr = an["foot_z_ptp_l_mm"], an["foot_z_ptp_r_mm"]
        met[c.class_id] = {"foot_z_ptp_l_mm": zl, "foot_z_ptp_r_mm": zr}
        if zl > T["foot_z_ptp_mm_max"] or zr > T["foot_z_ptp_mm_max"]:
            fails.append(f"{c.class_id}: foot_z_ptp L/R=({zl:.1f}, {zr:.1f}) mm (limit <= 3.0 mm)")
    results.append(_res("T1_FA08_04", "FA08", "All-204-frame Foot-IK vertical stability (foot_z_ptp <= 3.0 mm)", fails, "Vertical foot stability verified across all 204 frames", met))

    # T1_FA08_05: Grounded Catalog Levitation (LevitateMeters == 0f)
    fails, met = [], {}
    if not dn.get("exec_ok"):
        fails.append("dotnet harness failed to execute")
    else:
        entries = dn_data["catalog"]["entries"]
        for c in specs:
            e = entries.get(c.class_id, {})
            lev = e.get("levitate_meters", -1.0)
            met[c.class_id] = lev
            if abs(lev) > 1e-5:
                fails.append(f"{c.class_id}: LevitateMeters={lev} != 0f")
    results.append(_res("T1_FA08_05", "FA08", "Grounded catalog levitation (LevitateMeters == 0f on primary personality)", fails, "All selected classes grounded (LevitateMeters == 0f)", met))

    # T1_FA08_06: PlayMode LivingMotionScale Member & Configuration
    fails, met = [], {}
    if not dn.get("exec_ok"):
        fails.append("dotnet harness failed to execute")
    else:
        cat = dn_data["catalog"]
        has_lms = cat["has_living_motion_scale_member"]
        entries = cat["entries"]
        met["has_member"] = has_lms
        if ctx.is_calibration:
            # Excluded cibermonge must exist in catalog and keep default living motion (absent pre-M5 or 1.0 post-M5)
            ce_cal = entries.get(EXCLUDED_CLASS_ID)
            if not ce_cal:
                fails.append("cibermonge: missing in CharacterIdlePersonalityCatalog")
            else:
                clms = ce_cal.get("living_motion_scale")
                met["cibermonge_lms"] = clms
                if has_lms and (clms is None or abs(clms - 1.0) > 1e-4):
                    fails.append(f"cibermonge: LivingMotionScale={clms} (must remain default 1.0)")
        else:
            if not has_lms:
                fails.append("IdlePersonality.LivingMotionScale member is missing (causes PlayMode double-motion on 21 target classes)")
            else:
                for c in _target_specs(ctx):
                    lms = entries.get(c.class_id, {}).get("living_motion_scale")
                    met[c.class_id] = lms
                    if lms is None or abs(lms) > 1e-4:
                        fails.append(f"{c.class_id}: LivingMotionScale={lms} (expected 0f)")
                for ref_id in ("hero_prince_anu", EXCLUDED_CLASS_ID):
                    rlms = entries.get(ref_id, {}).get("living_motion_scale")
                    met[ref_id] = rlms
                    if rlms is None or abs(rlms - 1.0) > 1e-4:
                        fails.append(f"{ref_id}: LivingMotionScale={rlms} (must preserve default 1.0f)")
    results.append(_res("T1_FA08_06", "FA08", "PlayMode LivingMotionScale present (0f on targets, 1f default on hero_prince_anu & cibermonge)", fails, "LivingMotionScale configured cleanly", met))

    # =========================================================================
    # FA09 — System Invariants A: Unity .meta Sync, Avatar & C# Compilation (6 tests)
    # =========================================================================

    # T1_FA09_01: 78-Bone Idle .fbx.meta Skeleton Sync (< 0.5 mm)
    fails, met = [], {}
    for c in specs:
        sy = ctx.get_bone_sync(c.class_id)
        met[c.class_id] = {"checked": sy["checked_bones"], "max_mm": round(sy["max_drift_mm"], 4), "worst": sy["worst_bone"]}
        if sy["checked_bones"] != 78 or sy["missing_bones"]:
            fails.append(f"{c.class_id}: skeleton sync checked {sy['checked_bones']}/78 bones (missing={len(sy['missing_bones'])})")
        elif sy["max_drift_mm"] > T["meta_sync_mm_max"]:
            fails.append(f"{c.class_id}: 78-bone meta drift={sy['max_drift_mm']:.3f} mm on {sy['worst_bone']} (limit <= 0.5 mm)")
    results.append(_res("T1_FA09_01", "FA09", "78-bone Idle .fbx.meta skeleton sync matches Model FBX within <= 0.5 mm", fails, "All 78 skeleton bones synced within <= 0.5 mm", met))

    # T1_FA09_02: Valid Avatar GUID Linkage & Humanoid Setup on Idle .fbx.meta
    fails, met = [], {}
    for c in specs:
        mm = ctx.get_model_meta(c.class_id)
        im = ctx.get_idle_meta(c.class_id)
        met[c.class_id] = {
            "model_guid": mm["guid"],
            "avatar_src_guid": im["avatar_source_guid"],
            "avatarSetup": im["avatarSetup"],
            "human": im["human_count"],
            "skeleton": im["skeleton_count"],
        }
        if im["animationType"] != 3 or im["avatarSetup"] != 2:
            fails.append(f"{c.class_id}: idle meta animationType={im['animationType']}, avatarSetup={im['avatarSetup']} (expected 3, 2)")
        if not mm["guid"] or im["avatar_source_guid"] != mm["guid"]:
            fails.append(f"{c.class_id}: avatar GUID mismatch idle={im['avatar_source_guid']} vs model={mm['guid']}")
        if im["human_count"] < 50 or im["skeleton_count"] < 78:
            fails.append(f"{c.class_id}: idle meta human={im['human_count']}, skeleton={im['skeleton_count']}")
    results.append(_res("T1_FA09_02", "FA09", "Idle .fbx.meta Avatar GUID matches Model .fbx.meta with valid 52-human / 79-skeleton rig", fails, "Avatar GUID linkage and Humanoid setup verified", met))

    # T1_FA09_03: Clean Model .fbx.meta Humanoid Import Config (Empty Stale humanDescription)
    fails, met = [], {}
    for c in specs:
        mm = ctx.get_model_meta(c.class_id)
        met[c.class_id] = {
            "animationType": mm["animationType"],
            "avatarSetup": mm["avatarSetup"],
            "human_count": mm["human_count"],
            "skeleton_count": mm["skeleton_count"],
        }
        if mm["animationType"] != 3 or mm["avatarSetup"] != 1:
            fails.append(f"{c.class_id}: model meta animationType={mm['animationType']}, avatarSetup={mm['avatarSetup']} (expected 3, 1)")
        if mm["human_count"] != 0 or mm["skeleton_count"] != 0:
            fails.append(f"{c.class_id}: stale humanDescription in model meta (human={mm['human_count']}, skeleton={mm['skeleton_count']}, expected 0/0)")
    results.append(_res("T1_FA09_03", "FA09", "Model .fbx.meta Humanoid config clean with empty humanDescription", fails, "All selected model .fbx.meta files clean", met))

    # T1_FA09_04: Clean dotnet C# 9.0 Compilation (PlanetDiscover.Core + Presentation + Tests)
    fails, met = [], {"core_compile_ok": dn.get("core_compile_ok"), "harness_compile_ok": dn.get("harness_compile_ok"), "exec_ok": dn.get("exec_ok")}
    if not dn.get("core_compile_ok"):
        fails.append("PlanetDiscover.Core C# 9.0 compilation failed: " + dn.get("core_build_output", "")[-400:])
    if not dn.get("harness_compile_ok"):
        fails.append("Presentation+EditMode Test harness compilation failed: " + dn.get("harness_build_output", "")[-400:])
    if not dn.get("exec_ok"):
        fails.append("Harness.dll execution failed: " + dn.get("exec_error", "")[-400:])
    results.append(_res("T1_FA09_04", "FA09", "Clean dotnet C# 9.0 compilation of Core (166 files) + Presentation (9) + EditMode Tests (5)", fails, "All C# projects compile cleanly with 0 errors", met))

    # T1_FA09_05: All 17 Live Real EditMode NUnit Tests Pass
    fails, met = [], {}
    if not dn.get("exec_ok"):
        fails.append("dotnet harness failed to execute")
    else:
        ltests = dn_data.get("live_tests", [])
        passed_cnt = sum(1 for x in ltests if x["passed"])
        met = {"passed": passed_cnt, "total": len(ltests)}
        if len(ltests) < 17:
            fails.append(f"Expected >= 17 live EditMode tests, ran {len(ltests)}")
        for x in ltests:
            if not x["passed"]:
                fails.append(f"{x['suite']}.{x['name']}: {x['error']}")
    results.append(_res("T1_FA09_05", "FA09", "All 17 live real EditMode NUnit tests pass (Catalog, Batch, Pose, VisualGuard)", fails, f"All {met.get('passed', 0)}/{met.get('total', 0)} live EditMode NUnit tests passed", met))

    # T1_FA09_06: Catalog BreathPeriod >= 3.5s, AuthoredPose/AuthoredHandIK & Bilateral 6-Scalar Orthonormal HandTargets
    fails, met = [], {}
    if not dn.get("exec_ok"):
        fails.append("dotnet harness failed to execute")
    else:
        entries = dn_data["catalog"]["entries"]
        for c in specs:
            e = entries.get(c.class_id)
            if not e:
                fails.append(f"{c.class_id}: missing in CharacterIdlePersonalityCatalog")
                continue
            bp = e.get("breath_period", 0.0)
            auth_pose = bool(e.get("authored_pose", False))
            auth_ik = bool(e.get("authored_hand_ik", False))
            r_up_l, r_fw_l, r_dot = e.get("r_up_len", 0.0), e.get("r_fwd_len", 0.0), e.get("r_up_fwd_dot", 1.0)
            l_up_l, l_fw_l, l_dot = e.get("l_up_len", 0.0), e.get("l_fwd_len", 0.0), e.get("l_up_fwd_dot", 1.0)
            met[c.class_id] = {
                "breath_period": bp,
                "authored_pose": auth_pose,
                "authored_hand_ik": auth_ik,
                "r_basis": [round(r_up_l, 3), round(r_fw_l, 3), round(r_dot, 3)],
                "l_basis": [round(l_up_l, 3), round(l_fw_l, 3), round(l_dot, 3)],
            }
            if not auth_pose or not auth_ik:
                fails.append(f"{c.class_id}: AuthoredPose={auth_pose}, AuthoredHandIK={auth_ik} (both must be True)")
            if bp < T["breath_period_min"]:
                fails.append(f"{c.class_id}: BreathPeriod={bp} < 3.5s")
            if (
                abs(r_up_l - 1.0) > 0.02
                or abs(r_fw_l - 1.0) > 0.02
                or r_dot > 0.02
                or abs(l_up_l - 1.0) > 0.02
                or abs(l_fw_l - 1.0) > 0.02
                or l_dot > 0.02
            ):
                fails.append(
                    f"{c.class_id}: non-orthonormal HandTargets basis "
                    f"(R: |up|={r_up_l:.3f}, |fwd|={r_fw_l:.3f}, |dot|={r_dot:.3f}; "
                    f"L: |up|={l_up_l:.3f}, |fwd|={l_fw_l:.3f}, |dot|={l_dot:.3f})"
                )
    results.append(_res("T1_FA09_06", "FA09", "Catalog BreathPeriod >= 3.5s, AuthoredPose/AuthoredHandIK & bilateral 6-scalar orthonormal HandTargets", fails, "Catalog BreathPeriod, AuthoredPose/HandIK, and bilateral orthonormal HandTargets clean", met))

    # =========================================================================
    # FA10 — System Invariants B: Strict Exclusions & Workspace Hygiene (5 tests)
    # =========================================================================

    # T1_FA10_01: All 25 `08 cibermonge` Files SHA-256 Identical
    fails, met = [], {"checked": 0}
    for rel, (exp_sz, exp_h) in CIBERMONGE_FILES_SHA256.items():
        full = os.path.join(ctx.repo_root, rel)
        if not os.path.isfile(full):
            fails.append(f"MISSING cibermonge file: {rel}")
            continue
        sz, h = sha256_file(full)
        met["checked"] += 1
        if sz != exp_sz or h != exp_h:
            fails.append(f"MODIFIED cibermonge file: {rel} (size {sz} vs {exp_sz}, sha256 {h[:12]} vs {exp_h[:12]})")
    results.append(_res("T1_FA10_01", "FA10", "All 25 excluded '08 cibermonge' files byte-for-byte SHA-256 identical", fails, "All 25/25 excluded '08 cibermonge' files untouched", met))

    # T1_FA10_02: All 9 `cibermonge` C# Code Blocks (Unique SHA-256) + 9-File Exact Code-Only Occurrence Counts
    cs_fails, cs_met = ctx.check_cibermonge_csharp_integrity()
    results.append(_res("T1_FA10_02", "FA10", "All 9 excluded 'cibermonge' C# blocks unique SHA-256 + 9-file exact code-only occurrence counts", cs_fails, "All 9/9 cibermonge C# blocks and 9/9 file occurrence counts untouched", cs_met))

    # T1_FA10_03: All 9 Pre-Existing Modified Local Files Intact
    fails, met = [], {"checked": 0}
    for rel, (exp_sz, exp_fsha, exp_dsha) in PREEXISTING_MODIFIED_FILES.items():
        full = os.path.join(ctx.repo_root, rel)
        if not os.path.isfile(full):
            fails.append(f"MISSING pre-existing modified file: {rel}")
            continue
        sz, fsha = sha256_file(full)
        rc, diff_out, err = git_run(ctx.repo_root, ["diff", "--", rel])
        met["checked"] += 1
        if sz != exp_sz or fsha != exp_fsha:
            fails.append(f"ALTERED pre-existing modified file: {rel} (sha256 {fsha[:12]} vs {exp_fsha[:12]})")
        elif rc != 0:
            fails.append(f"git diff failed on pre-existing modified file {rel} (rc={rc}): {err.strip()}")
        else:
            dsha = hashlib.sha256(diff_out.encode("utf-8")).hexdigest()
            if dsha != exp_dsha:
                fails.append(f"ALTERED git diff on pre-existing modified file: {rel} (diff {dsha[:12]} vs {exp_dsha[:12]})")
    results.append(_res("T1_FA10_03", "FA10", "All 9 pre-existing modified local files intact (file SHA-256 + git diff SHA-256)", fails, "All 9/9 pre-existing modified local files preserved intact", met))

    # T1_FA10_04: All 6 Pre-Existing Untracked UI Loading Assets Intact
    fails, met = [], {"checked": 0}
    for rel, (exp_sz, exp_h) in PREEXISTING_UNTRACKED_FILES.items():
        full = os.path.join(ctx.repo_root, rel)
        if not os.path.isfile(full):
            fails.append(f"MISSING pre-existing untracked asset: {rel}")
            continue
        sz, h = sha256_file(full)
        met["checked"] += 1
        if sz != exp_sz or h != exp_h:
            fails.append(f"ALTERED pre-existing untracked asset: {rel} ({h[:12]} vs {exp_h[:12]})")
    results.append(_res("T1_FA10_04", "FA10", "All 6 pre-existing untracked UI loading assets byte-for-byte intact", fails, "All 6/6 pre-existing untracked UI loading assets preserved intact", met))

    # T1_FA10_05: Clean Workspace Hygiene (Zero __pycache__ & Zero Code/Renders in .agents/teamwork/)
    fails, met = [], {}
    suite_dir = os.path.join(ctx.repo_root, "BlenderSource", "Scripts", "e2e_character_verification")
    pyc_leaks = []
    if not os.path.isdir(suite_dir):
        fails.append(f"E2E suite directory missing under repo_root: {suite_dir}")
    else:
        for root, dirs, files in os.walk(suite_dir):
            if "__pycache__" in dirs:
                pyc_leaks.append(os.path.join(root, "__pycache__"))
            for fn in files:
                if fn.endswith((".pyc", ".pyo")):
                    pyc_leaks.append(os.path.join(root, fn))
    if pyc_leaks:
        fails.append(f"Bytecode leaks in E2E suite: {pyc_leaks[:5]}")

    tw_dir = os.path.join(ctx.repo_root, ".agents", "teamwork")
    bad_tw = []
    if os.path.isdir(tw_dir):
        for root, _, files in os.walk(tw_dir):
            for fn in files:
                if not fn.endswith(".md"):
                    bad_tw.append(os.path.relpath(os.path.join(root, fn), ctx.repo_root))
    if bad_tw:
        fails.append(f"Non-markdown files leaked into .agents/teamwork/: {bad_tw[:5]}")
    met = {"pyc_leaks": len(pyc_leaks), "non_md_in_teamwork": len(bad_tw)}
    results.append(_res("T1_FA10_05", "FA10", "Workspace hygiene: zero __pycache__/.pyc and zero non-MD artifacts in .agents/teamwork/", fails, "Workspace clean with zero bytecode or teamwork leaks", met))

    return results
