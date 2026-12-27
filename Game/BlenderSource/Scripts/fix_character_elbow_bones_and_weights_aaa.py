#!/usr/bin/env python3
"""
AAA anatomical elbow bone & skin-weight repair across:
  - 7 Custom Male Avatars (Avatar_M01..M07) + all matching Male modular eq_*/luv_* FBXs
    (sharing ONE canonical male elbow coordinate for bit-exact ModularAvatarEquipmentAssembler bindpose sync!)
  - 7 Custom Female Avatars (Avatar_F01..F07) + all matching Female modular eq_*/luv_* FBXs
    (sharing ONE canonical female elbow coordinate!)
  - Standalone rigs: Hero_Male_Base.fbx, 22 Classes, 10 Legendaries (skips Hero_Female_Base.fbx — already clean!)

Preserves:
  - Exact bone count & hierarchy
  - Bone rolls via align_roll(orig_z_axis)
  - All 8 Shape Keys (Basis + 7 Shrink_*) on all 14 Avatars
  - Vertex color attribute 'Col' on all 14 Avatars
  - Exact material slot names

Run via:
  blender --background --python Game/BlenderSource/Scripts/fix_character_elbow_bones_and_weights_aaa.py
"""

import glob
import json
import math
import os
import sys

import bpy
import numpy as np
from mathutils import Vector

REPO_ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", ".."))
CHARS_DIR = os.path.join(REPO_ROOT, "Game", "Assets", "Resources", "Models", "Characters")
AVATARS_DIR = os.path.join(CHARS_DIR, "Avatars")
CLASSES_DIR = os.path.join(CHARS_DIR, "Classes")
LEGENDARIES_DIR = os.path.join(CHARS_DIR, "Legendaries")
EQUIP_DIR = os.path.join(REPO_ROOT, "Game", "Assets", "Resources", "Models", "Equipment")
REPORT_JSON = "/tmp/elbow_fix_report.json"

ARM_PAIRS = [("Right", -1.0), ("Left", 1.0)]


def find_bone_pair(arm, side):
    b_ua = arm.data.bones.get(f"mixamorig:{side}Arm")
    b_fa = arm.data.bones.get(f"mixamorig:{side}ForeArm")
    b_ha = arm.data.bones.get(f"mixamorig:{side}Hand")
    if b_ua and b_fa and b_ha:
        return b_ua, b_fa, b_ha
    return None, None, None


def measure_true_elbow_from_mesh(arm, mos, side="Right", target_frac=0.51, max_shift=0.055):
    """
    Measure true elbow center strictly from arm-weighted vertices (w_ua + w_fa > 0.5)
    around target_frac (0.51) along the UA -> HA line, ignoring wings/capes/dreads.
    Returns world-space Vector on Blender axes (for Right side, symmetrized by caller if canonical).
    """
    mw = arm.matrix_world
    b_ua, b_fa, b_ha = find_bone_pair(arm, side)
    if not b_ua:
        return None
    p_ua = mw @ b_ua.head_local
    p_fa = mw @ b_fa.head_local
    p_ha = mw @ b_ha.head_local

    axis = p_ha - p_ua
    arm_len = axis.length
    if arm_len < 0.10:
        return p_fa.copy()
    axis_n = axis / arm_len
    target_t = target_frac * arm_len

    # Collect vertices weighted predominantly to UpperArm + ForeArm in slice around target_t
    slice_pts = []
    for mo in mos:
        mmw = mo.matrix_world
        vgs = {vg.index: vg.name for vg in mo.vertex_groups}
        ua_name = f"mixamorig:{side}Arm"
        fa_name = f"mixamorig:{side}ForeArm"
        for v in mo.data.vertices:
            w_ua = w_fa = 0.0
            for g in v.groups:
                nm = vgs.get(g.group, "")
                if nm == ua_name:
                    w_ua = g.weight
                elif nm == fa_name:
                    w_fa = g.weight
            if (w_ua + w_fa) <= 0.5:
                continue
            w = mmw @ v.co
            t = (w - p_ua).dot(axis_n)
            if abs(t - target_t) <= 0.030:
                slice_pts.append(w)

    if len(slice_pts) < 8:
        # Fallback: relax threshold slightly
        for mo in mos:
            mmw = mo.matrix_world
            vgs = {vg.index: vg.name for vg in mo.vertex_groups}
            ua_name = f"mixamorig:{side}Arm"
            fa_name = f"mixamorig:{side}ForeArm"
            for v in mo.data.vertices:
                w_ua = w_fa = 0.0
                for g in v.groups:
                    nm = vgs.get(g.group, "")
                    if nm == ua_name:
                        w_ua = g.weight
                    elif nm == fa_name:
                        w_fa = g.weight
                if (w_ua + w_fa) <= 0.35:
                    continue
                w = mmw @ v.co
                t = (w - p_ua).dot(axis_n)
                if abs(t - target_t) <= 0.050:
                    slice_pts.append(w)

    if not slice_pts:
        return p_fa.copy()

    # Use median along Y/Z to resist sleeves/spikes/straps; X anchored cleanly at target_t along arm
    pts = np.array([(p.x, p.y, p.z) for p in slice_pts], dtype=np.float64)
    med = np.median(pts, axis=0)
    # Keep axial projection cleanly near target_frac of arm length
    proj = p_ua + axis_n * target_t
    # Take Y and Z from the mesh cross-section median
    cand = Vector((proj.x, float(med[1]), float(med[2])))
    # Clamp total shift from original bone head
    delta = cand - p_fa
    if delta.length > max_shift:
        cand = p_fa + delta.normalized() * max_shift
    return cand


def compute_canonical_elbow(paths, label):
    """Compute canonical symmetric (R, L) elbow coordinates averaged across the 7 avatar bodies."""
    r_samples = []
    l_samples = []
    for p in paths:
        bpy.ops.wm.read_factory_settings(use_empty=True)
        bpy.ops.import_scene.fbx(filepath=p)
        arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
        mos = [o for o in bpy.data.objects if o.type == "MESH"]
        er = measure_true_elbow_from_mesh(arm, mos, "Right", target_frac=0.51, max_shift=0.055)
        el = measure_true_elbow_from_mesh(arm, mos, "Left", target_frac=0.51, max_shift=0.055)
        if er is not None and el is not None:
            r_samples.append(er)
            l_samples.append(el)
            print(f"  [CANON {label}] {os.path.basename(p)}: R=({er.x:.4f},{er.y:.4f},{er.z:.4f}) L=({el.x:.4f},{el.y:.4f},{el.z:.4f})")

    avg_r = sum(r_samples, Vector((0, 0, 0))) / len(r_samples)
    avg_l = sum(l_samples, Vector((0, 0, 0))) / len(l_samples)
    # Enforce exact L/R symmetry in X and Z; keep Y identical to R (average Y)
    sym_x = 0.5 * (abs(avg_r.x) + abs(avg_l.x))
    sym_y = 0.5 * (avg_r.y + avg_l.y)
    sym_z = 0.5 * (avg_r.z + avg_l.z)
    canon_r = Vector((-sym_x, sym_y, sym_z))
    canon_l = Vector((sym_x, sym_y, sym_z))
    print(f"==> [CANON {label}] R=({canon_r.x:.5f}, {canon_r.y:.5f}, {canon_r.z:.5f}) | L=({canon_l.x:.5f}, {canon_l.y:.5f}, {canon_l.z:.5f})")
    return canon_r, canon_l


def tighten_elbow_weights(mos, arm, elbow_world_by_side, inner_hs=0.026, outer_hs=0.042):
    """
    Smoothly redistribute ONLY the existing (w_ua + w_fa) weight budget around the new elbow
    using an anatomical asymmetric smoothstep:
      - Anterior cubital crease (-Y): tighter (inner_hs=0.026m) for a clean fold
      - Posterior olecranon (+Y): broader (outer_hs=0.042m) to preserve bony elbow shape at 90-126 deg
    Never touches Shoulder, Chest, Hand, or any other bone weights!
    """
    mw = arm.matrix_world
    updated_verts = 0

    for side, sgn in ARM_PAIRS:
        b_ua, b_fa, b_ha = find_bone_pair(arm, side)
        if not b_ua:
            continue
        p_ua = mw @ b_ua.head_local
        p_ha = mw @ b_ha.head_local
        p_el = elbow_world_by_side[side]

        ua_axis = (p_ha - p_ua)
        if ua_axis.length < 0.08:
            continue
        ua_dir = ua_axis.normalized()
        el_t = (p_el - p_ua).dot(ua_dir)
        arm_len = ua_axis.length
        # Compute anterior/posterior threshold relative to elbow Y
        el_y = p_el.y

        ua_name = f"mixamorig:{side}Arm"
        fa_name = f"mixamorig:{side}ForeArm"

        for mo in mos:
            if ua_name not in mo.vertex_groups or fa_name not in mo.vertex_groups:
                continue
            i_ua = mo.vertex_groups[ua_name].index
            i_fa = mo.vertex_groups[fa_name].index
            mmw = mo.matrix_world
            min_abs_x = abs(p_ua.x) + 0.04
            max_abs_x = abs(p_ha.x) - 0.02

            for v in mo.data.vertices:
                w_ua = w_fa = 0.0
                for g in v.groups:
                    if g.group == i_ua:
                        w_ua = g.weight
                    elif g.group == i_fa:
                        w_fa = g.weight
                tot = w_ua + w_fa
                if tot < 0.02:
                    continue

                wco = mmw @ v.co
                abs_x = abs(wco.x)
                in_region = (abs_x >= min_abs_x and abs_x <= max_abs_x) or (tot >= 0.35)
                if not in_region:
                    continue
                # Ensure vertex is on the matching side of the body
                if sgn * wco.x < 0.05:
                    continue

                t = (wco - p_ua).dot(ua_dir)
                d = t - el_t
                # Guard: don't zero weights out beyond wrist/shoulder edge cases
                if t < 0.02 or t > arm_len + 0.06:
                    continue

                # Anatomical asymmetric half-span (anterior -Y crease tighter, posterior +Y olecranon broader)
                if wco.y < el_y - 0.01:
                    hs = inner_hs
                elif wco.y > el_y + 0.01:
                    hs = outer_hs
                else:
                    # Smooth transition across mid-plane
                    u = (wco.y - (el_y - 0.01)) / 0.02
                    hs = inner_hs + (outer_hs - inner_hs) * u

                s = max(0.0, min(1.0, (d + hs) / (2.0 * hs)))
                s = s * s * (3.0 - 2.0 * s)  # smoothstep
                new_ua = tot * (1.0 - s)
                new_fa = tot * s

                if new_ua > 1e-5:
                    mo.vertex_groups[i_ua].add([v.index], new_ua, "REPLACE")
                else:
                    mo.vertex_groups[i_ua].remove([v.index])
                if new_fa > 1e-5:
                    mo.vertex_groups[i_fa].add([v.index], new_fa, "REPLACE")
                else:
                    mo.vertex_groups[i_fa].remove([v.index])
                updated_verts += 1
    return updated_verts


def measure_elbow_audit(arm, mos, side="Right"):
    mw = arm.matrix_world
    b_ua, b_fa, b_ha = find_bone_pair(arm, side)
    if not b_ua:
        return dict(dy_cm=0.0, dz_cm=0.0, blend_cm=0.0, ua_ratio=0.0)
    p_ua = mw @ b_ua.head_local
    p_fa = mw @ b_fa.head_local
    p_ha = mw @ b_ha.head_local

    ua_name = f"mixamorig:{side}Arm"
    fa_name = f"mixamorig:{side}ForeArm"
    el_pts = []
    blend_ts = []
    axis_n = (p_ha - p_ua).normalized()

    for mo in mos:
        mmw = mo.matrix_world
        vgs = {vg.index: vg.name for vg in mo.vertex_groups}
        for v in mo.data.vertices:
            w_ua = w_fa = 0.0
            for g in v.groups:
                nm = vgs.get(g.group, "")
                if nm == ua_name:
                    w_ua = g.weight
                elif nm == fa_name:
                    w_fa = g.weight
            w = mmw @ v.co
            if (w_ua + w_fa) > 0.5 and abs((w - p_fa).dot(axis_n)) < 0.030:
                el_pts.append(w)
            if w_ua > 0.08 and w_fa > 0.08:
                blend_ts.append((w - p_ua).dot(axis_n))

    dy = (float(np.median([p.y for p in el_pts])) - p_fa.y) if el_pts else 0.0
    dz = (float(np.median([p.z for p in el_pts])) - p_fa.z) if el_pts else 0.0
    bspan = (max(blend_ts) - min(blend_ts)) if blend_ts else 0.0
    ua_ratio = (p_fa - p_ua).length / max((p_ha - p_ua).length, 1e-4)
    return dict(
        dy_cm=round(dy * 100.0, 2),
        dz_cm=round(dz * 100.0, 2),
        blend_cm=round(bspan * 100.0, 2),
        ua_ratio=round(ua_ratio, 3),
        rfa_head=[round(p_fa.x, 5), round(p_fa.y, 5), round(p_fa.z, 5)],
    )


def snapshot_fbx_meta(arm, mos):
    return dict(
        bone_count=len(arm.data.bones),
        meshes={
            mo.name: dict(
                verts=len(mo.data.vertices),
                shape_keys=[kb.name for kb in mo.data.shape_keys.key_blocks] if mo.data.shape_keys else [],
                color_attrs=[a.name for a in mo.data.color_attributes],
                materials=[m.name if m else None for m in mo.data.materials],
            )
            for mo in mos
        },
    )


def process_fbx(fbx_path, target_elbows, is_avatar=False, is_equipment=False):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=fbx_path)
    arm = next((o for o in bpy.data.objects if o.type == "ARMATURE"), None)
    mos = [o for o in bpy.data.objects if o.type == "MESH"]
    if arm is None or not mos:
        return dict(path=fbx_path, status="SKIP_NO_RIG")

    if not find_bone_pair(arm, "Right")[0] or not find_bone_pair(arm, "Left")[0]:
        return dict(path=fbx_path, status="SKIP_NO_ARM_BONES")

    pre = snapshot_fbx_meta(arm, mos)

    # Clear active action so export writes clean rest/T-pose
    if arm.animation_data:
        arm.animation_data.action = None
    for pb in arm.pose.bones:
        pb.matrix_basis.identity()

    # Determine per-side target world elbow
    mw = arm.matrix_world
    mw_inv = mw.inverted()
    if target_elbows is None:
        er = measure_true_elbow_from_mesh(arm, mos, "Right", target_frac=0.51, max_shift=0.055)
        el = measure_true_elbow_from_mesh(arm, mos, "Left", target_frac=0.51, max_shift=0.055)
        elbow_world = {"Right": er, "Left": el}
    else:
        elbow_world = {"Right": target_elbows[0].copy(), "Left": target_elbows[1].copy()}

    # Edit bone heads/tails strictly preserving orig_z_axis roll & leaving shoulder/wrist untouched!
    bpy.ops.object.select_all(action="DESELECT")
    arm.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode="EDIT")

    for side, _ in ARM_PAIRS:
        eb_ua = arm.data.edit_bones[f"mixamorig:{side}Arm"]
        eb_fa = arm.data.edit_bones[f"mixamorig:{side}ForeArm"]
        orig_z_ua = eb_ua.z_axis.copy()
        orig_z_fa = eb_fa.z_axis.copy()
        new_el_local = mw_inv @ elbow_world[side]
        eb_ua.tail = new_el_local
        eb_fa.head = new_el_local
        eb_ua.align_roll(orig_z_ua)
        eb_fa.align_roll(orig_z_fa)

    bpy.ops.object.mode_set(mode="OBJECT")
    bpy.context.view_layer.update()

    # Redistribute ONLY Arm/ForeArm weights into anatomical hinge
    w_updated = tighten_elbow_weights(mos, arm, elbow_world, inner_hs=0.026, outer_hs=0.042)

    # Export FBX preserving shape keys, vertex colors, material slots, and exact hierarchy
    bpy.ops.export_scene.fbx(
        filepath=fbx_path,
        use_selection=False,
        object_types={"ARMATURE", "MESH"},
        apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_UNITS",
        bake_space_transform=False,
        add_leaf_bones=False,
        use_armature_deform_only=False,
        use_mesh_modifiers=False,
        bake_anim=False,
        mesh_smooth_type="FACE",
        path_mode="AUTO",
    )

    # Self-audit by re-importing exported FBX in a fresh scene
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=fbx_path)
    chk_arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
    chk_mos = [o for o in bpy.data.objects if o.type == "MESH"]
    post = snapshot_fbx_meta(chk_arm, chk_mos)

    assert post["bone_count"] == pre["bone_count"], f"{fbx_path}: bone count changed {pre['bone_count']} -> {post['bone_count']}"
    if is_avatar:
        assert post["bone_count"] == 78, f"{fbx_path}: expected 78 bones, got {post['bone_count']}"
        for mname, pm in pre["meshes"].items():
            qm = post["meshes"][mname]
            assert len(qm["shape_keys"]) == len(pm["shape_keys"]) and qm["shape_keys"] == pm["shape_keys"], (
                f"{fbx_path}: shape keys mismatch {pm['shape_keys']} -> {qm['shape_keys']}"
            )
            assert qm["color_attrs"] == pm["color_attrs"], f"{fbx_path}: color attrs mismatch {pm['color_attrs']} -> {qm['color_attrs']}"
            assert qm["materials"] == pm["materials"], f"{fbx_path}: materials mismatch {pm['materials']} -> {qm['materials']}"
    else:
        for mname, pm in pre["meshes"].items():
            if mname in post["meshes"]:
                qm = post["meshes"][mname]
                assert qm["materials"] == pm["materials"], f"{fbx_path}: materials mismatch {pm['materials']} -> {qm['materials']}"

    audit_r = measure_elbow_audit(chk_arm, chk_mos, "Right")
    audit_l = measure_elbow_audit(chk_arm, chk_mos, "Left")

    return dict(
        path=os.path.relpath(fbx_path, REPO_ROOT),
        status="FIXED",
        weights_updated=w_updated,
        bones=post["bone_count"],
        shape_keys=sum(len(m["shape_keys"]) for m in post["meshes"].values()),
        r=audit_r,
        l=audit_l,
    )


def classify_equipment_fbx(fbx_path):
    """Returns 'MALE', 'FEMALE', or None if FBX doesn't match canonical Avatar M/F skeleton."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=fbx_path)
    arm = next((o for o in bpy.data.objects if o.type == "ARMATURE"), None)
    if arm is None:
        return None
    b_ua, b_fa, b_ha = find_bone_pair(arm, "Right")
    if b_ua is None:
        return None
    p_ua = arm.matrix_world @ b_ua.head_local
    if abs(p_ua.x - (-0.205)) < 0.004:
        return "MALE"
    if abs(p_ua.x - (-0.190)) < 0.004:
        return "FEMALE"
    return None


def main():
    male_avatars = sorted(glob.glob(os.path.join(AVATARS_DIR, "Avatar_M0*.fbx")))
    female_avatars = sorted(glob.glob(os.path.join(AVATARS_DIR, "Avatar_F0*.fbx")))
    assert len(male_avatars) == 7 and len(female_avatars) == 7, f"Expected 7M+7F avatars, got {len(male_avatars)}M+{len(female_avatars)}F"

    print("=== STEP 1: Compute Canonical Male & Female Elbow Coordinates ===")
    canon_male = compute_canonical_elbow(male_avatars, "MALE")
    canon_female = compute_canonical_elbow(female_avatars, "FEMALE")

    report = dict(
        canonical_male=dict(R=list(canon_male[0]), L=list(canon_male[1])),
        canonical_female=dict(R=list(canon_female[0]), L=list(canon_female[1])),
        avatars=[],
        equipment=[],
        standalone=[],
    )

    print("\n=== STEP 2: Fix 14 Custom Avatars (M01..M07, F01..F07) ===")
    for p in male_avatars:
        res = process_fbx(p, canon_male, is_avatar=True)
        report["avatars"].append(res)
        print(f"  [AVATAR M] {os.path.basename(p):16s} | sk={res['shape_keys']} w={res['weights_updated']:4d} | R(dy={res['r']['dy_cm']:+5.2f} dz={res['r']['dz_cm']:+5.2f} b={res['r']['blend_cm']:4.1f}cm r={res['r']['ua_ratio']:.2f})")
    for p in female_avatars:
        res = process_fbx(p, canon_female, is_avatar=True)
        report["avatars"].append(res)
        print(f"  [AVATAR F] {os.path.basename(p):16s} | sk={res['shape_keys']} w={res['weights_updated']:4d} | R(dy={res['r']['dy_cm']:+5.2f} dz={res['r']['dz_cm']:+5.2f} b={res['r']['blend_cm']:4.1f}cm r={res['r']['ua_ratio']:.2f})")

    print("\n=== STEP 3: Sync All Matching Modular Equipment (eq_*.fbx, luv_*.fbx) ===")
    eq_candidates = sorted(
        glob.glob(os.path.join(EQUIP_DIR, "eq_*.fbx")) +
        glob.glob(os.path.join(EQUIP_DIR, "luv_*.fbx"))
    )
    eq_m_count = eq_f_count = eq_skip_count = 0
    for p in eq_candidates:
        kind = classify_equipment_fbx(p)
        if kind == "MALE":
            res = process_fbx(p, canon_male, is_avatar=False, is_equipment=True)
            eq_m_count += 1
        elif kind == "FEMALE":
            res = process_fbx(p, canon_female, is_avatar=False, is_equipment=True)
            eq_f_count += 1
        else:
            eq_skip_count += 1
            continue
        report["equipment"].append(dict(kind=kind, **res))
        # Assert bit-exact bindpose equality (< 0.5mm) with canonical elbow
        ref_r = canon_male[0] if kind == "MALE" else canon_female[0]
        got_r = Vector(res["r"]["rfa_head"])
        err_mm = (got_r - ref_r).length * 1000.0
        assert err_mm < 0.5, f"Bindpose mismatch on {p}: {err_mm:.3f}mm!"
    print(f"  [EQUIP] synced MALE={eq_m_count}, FEMALE={eq_f_count}, skipped={eq_skip_count} (all <0.5mm vs canonical!)")

    print("\n=== STEP 4: Fix Standalone Rigs (Hero_Male_Base + 22 Classes + 10 Legendaries; skip Hero_Female_Base) ===")
    standalone = (
        [os.path.join(CHARS_DIR, "Hero_Male_Base.fbx")] +
        sorted(glob.glob(os.path.join(CLASSES_DIR, "*.fbx"))) +
        sorted(glob.glob(os.path.join(LEGENDARIES_DIR, "*.fbx")))
    )
    for p in standalone:
        res = process_fbx(p, None, is_avatar=False)
        report["standalone"].append(res)
        print(f"  [STANDALONE] {os.path.basename(p):34s} | w={res['weights_updated']:4d} | R(dy={res['r']['dy_cm']:+5.2f} dz={res['r']['dz_cm']:+5.2f} b={res['r']['blend_cm']:4.1f}cm r={res['r']['ua_ratio']:.2f})")

    with open(REPORT_JSON, "w") as f:
        json.dump(report, f, indent=2)
    print(f"\n=== DONE -> {REPORT_JSON} ===")


if __name__ == "__main__":
    main()
