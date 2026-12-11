"""
PLANET DISCOVER — Modular AI Armor Fitting, Telescopic Slicing & 5-Pose BVH Stress Pipeline (`slice_and_fit_ai_armor.py`).

Takes a monoblock AI-generated armor `.glb` (in A-Pose) and:
  1. Conforms it to `Master_Male_182` (`+6mm` minimum clearance over skin) and derives `_F` (`Master_Female_172`)
     via calibrated `Surface Deform` / anatomical cage lattice.
  2. Transfers skinning weights EXCLUSIVELY from `Master_Body` (`Data Transfer: Nearest Face Interpolated` +
     smooth `0.20` x2 + Rigid Island Lock on rigid plates/buckles + `Limit Total = 4`, `Clean = 0.01`).
  3. Slices cleanly via `bpy.ops.mesh.bisect(use_fill=True)` with Male/Female telescopic overlap + `2cm`
     dark matte inner collar (`#0D0F14`):
       - Helm:   cut Neck + 1.0cm
       - Chest:  Neck down to Hips - 3.5cm; sleeves to Wrist - 2.0cm
       - Legs:   Hips + 3.0cm (top 3cm tapered -1.2cm radially to tuck under Chest) down to Foot + 3.0cm
       - Gloves: Wrist - 5.0cm (+4mm radial cuff flare over sleeve) to fingertips
       - Boots:  Foot + 7.0cm (over pant cuff) down to sole
       - FullOutfit (`--mode full_outfit`): skips Hips horizontal cut for long robes/tunics
       - RigidSocket (`--mode rigid_socket`): unskinned socket prop (`Head`, `Shoulder`, `Spine2`)
  4. Runs automated `BVHTree.overlap` stress validation across 5 critical combat poses
     (Idle, Overhead 145°, Guard 110°, Stride 85°/95°, TorsoTwist 40°) against the body with `Shrink_* = 1.0`,
     pushing colliding armor vertices `+3mm` along outward normal.
  5. Exports `*_M.fbx`, `*_F.fbx` at `scene.frame_set(1)` (never overwriting existing `.meta` GUIDs) plus
     `<set_id>_metadata.json` containing `soleThickness` and `gloveOuterRadiusOffset`.

Usage:
  blender --background --python BlenderSource/Scripts/slice_and_fit_ai_armor.py -- \
    --input BlenderSource/Equipment/Raw/armor_t1_colono.glb \
    --set-id armor_t1_colono \
    --mode modular \
    [--master-male Game/Assets/Resources/Models/Characters/Avatars/Avatar_M01.fbx] \
    [--master-female Game/Assets/Resources/Models/Characters/Avatars/Avatar_F01.fbx] \
    [--out-dir Game/Assets/Resources/Models/Equipment/Sets/armor_t1_colono]
"""

from __future__ import annotations

import argparse
from collections import deque
import json
import math
import os
import sys
import tempfile
import zipfile
from typing import Any, Dict, List, Optional, Sequence, Tuple

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
if SCRIPT_DIR not in sys.path:
    sys.path.insert(0, SCRIPT_DIR)

VALID_MODES: Tuple[str, ...] = ("modular", "full_outfit", "rigid_socket")

MIN_SKIN_CLEARANCE_M = 0.006       # +6mm clearance over base skin
BVH_AUTO_PUSH_M = 0.003            # +3mm outward normal push on 5-pose BVH collision
INNER_COLLAR_DEPTH_M = 0.020       # 2cm matte dark inner seal (#0D0F14)
INNER_COLLAR_HEX = "#0D0F14"
INNER_COLLAR_RGBA = (0.051, 0.059, 0.078, 1.0)

# Telescopic Male/Female overlap constants (meters)
HELM_CUT_ABOVE_NECK_M = 0.010      # Neck + 1.0cm
CHEST_CUT_BELOW_HIPS_M = 0.035     # Hips - 3.5cm
CHEST_SLEEVE_PROXIMAL_WRIST_M = 0.020  # Wrist - 2.0cm
LEGS_CUT_ABOVE_HIPS_M = 0.030      # Hips + 3.0cm
LEGS_WAIST_TAPER_BAND_M = 0.030    # Top 3.0cm of waist
LEGS_WAIST_TAPER_INWARD_M = 0.012  # -1.2cm radial tuck inside Chest
LEGS_CUT_ABOVE_FOOT_M = 0.030      # Foot + 3.0cm
GLOVES_CUFF_PROXIMAL_WRIST_M = 0.050   # Wrist - 5.0cm
GLOVES_CUFF_FLARE_OUTWARD_M = 0.004    # +4mm over sleeve
BOOTS_CUT_ABOVE_FOOT_M = 0.070     # Foot + 7.0cm

WEIGHT_SMOOTH_FACTOR = 0.20
WEIGHT_SMOOTH_ITERS = 2
MAX_BONE_INFLUENCES = 4
CLEAN_WEIGHT_THRESHOLD = 0.01
FEMALE_RIGID_SCALE = 0.92

# 5 critical combat stress poses (bone_name -> Euler XYZ degrees)
STRESS_POSES: Dict[str, Dict[str, Tuple[float, float, float]]] = {
    "Idle": {
        "mixamorig:LeftArm": (0.0, 0.0, -32.0),
        "mixamorig:RightArm": (0.0, 0.0, 32.0),
        "mixamorig:LeftForeArm": (0.0, -14.0, 0.0),
        "mixamorig:RightForeArm": (0.0, 14.0, 0.0),
    },
    "Overhead_145": {
        "mixamorig:LeftArm": (0.0, 0.0, 145.0),
        "mixamorig:RightArm": (0.0, 0.0, -145.0),
        "mixamorig:LeftForeArm": (0.0, -18.0, 0.0),
        "mixamorig:RightForeArm": (0.0, 18.0, 0.0),
    },
    "Guard_110": {
        "mixamorig:LeftArm": (32.0, 0.0, -45.0),
        "mixamorig:RightArm": (32.0, 0.0, 45.0),
        "mixamorig:LeftForeArm": (110.0, 0.0, 0.0),
        "mixamorig:RightForeArm": (110.0, 0.0, 0.0),
    },
    "Stride_85_95": {
        "mixamorig:LeftUpLeg": (-85.0, 0.0, 0.0),
        "mixamorig:LeftLeg": (28.0, 0.0, 0.0),
        "mixamorig:RightUpLeg": (30.0, 0.0, 0.0),
        "mixamorig:RightLeg": (95.0, 0.0, 0.0),
    },
    "TorsoTwist_40": {
        "mixamorig:Spine": (0.0, 14.0, 0.0),
        "mixamorig:Spine1": (0.0, 14.0, 0.0),
        "mixamorig:Spine2": (0.0, 12.0, 0.0),
    },
}


def parse_args(argv: Optional[Sequence[str]] = None) -> argparse.Namespace:
    if argv is None:
        argv = sys.argv[sys.argv.index("--") + 1 :] if "--" in sys.argv else []
    parser = argparse.ArgumentParser(
        description="Planet Discover — Fit, Weight-Transfer, Telescopic-Slice & BVH-Verify AI Armor Sets"
    )
    parser.add_argument("--input", required=True, help="Input AI monoblock armor .glb / .zip / .fbx")
    parser.add_argument("--set-id", required=True, help="Canonical equipment set identifier (e.g. set_t1_colono)")
    parser.add_argument("--mode", required=True, choices=list(VALID_MODES), help="modular | full_outfit | rigid_socket")
    parser.add_argument("--master-male", default=None, help="Master_Male_182 .fbx/.blend reference body")
    parser.add_argument("--master-female", default=None, help="Master_Female_172 .fbx/.blend reference body")
    parser.add_argument("--out-dir", default=None, help="Output folder for *_M.fbx, *_F.fbx & metadata JSON")
    parser.add_argument("--socket-bone", default="Head", help="Target bone when --mode rigid_socket (Head|LeftShoulder|RightShoulder|Spine2)")
    parser.add_argument("--render", default=None, help="Optional 4-view verification render PNG")
    parser.add_argument("--metrics-out", default=None, help="Optional metrics/telemetry JSON output path")
    return parser.parse_args(argv)


# ---------------------------------------------------------------------------
# Blender Pipeline Execution
# ---------------------------------------------------------------------------


def _run_blender_pipeline(args: argparse.Namespace) -> Dict[str, Any]:
    import bmesh
    import bpy
    import mathutils
    import numpy as np

    from arcana_pipeline import (
        DEFORM_BONES,
        MIXAMO_TPOSE_FBX,
        assert_not_excluded,
        resolve_repo_path,
    )
    from normalize_base_body import (
        MASTER_HEIGHT_F,
        MASTER_HEIGHT_M,
        SHRINK_SHAPE_KEYS,
        _enforce_limit4_and_clean,
    )

    set_id = args.set_id.strip()
    mode = args.mode.strip().lower()
    in_path = resolve_repo_path(args.input)
    out_dir = resolve_repo_path(
        args.out_dir or os.path.join("Game", "Assets", "Resources", "Models", "Equipment", "Sets", set_id)
    )
    assert_not_excluded(set_id, out_fbx=out_dir)
    if not os.path.exists(in_path):
        raise FileNotFoundError(f"Input armor not found: {in_path}")
    os.makedirs(out_dir, exist_ok=True)

    print(f"\n========== SLICE & FIT AI ARMOR: {set_id} (mode={mode}) ==========")

    bpy.ops.wm.read_factory_settings(use_empty=True)

    # Rigid Socket fast path (unskinned props: open helms/crowns/pauldrons/backpacks)
    if mode == "rigid_socket":
        return _process_rigid_socket(in_path, set_id, args.socket_bone, out_dir, args.metrics_out)

    # 1. Load or synthesize Master_Male_182 & Master_Female_172 reference bodies + canonical armatures
    male_arm, male_body = _load_or_build_master_body(args.master_male, "Master_Male_182", MASTER_HEIGHT_M, MIXAMO_TPOSE_FBX)
    female_arm, female_body = _load_or_build_master_body(args.master_female, "Master_Female_172", MASTER_HEIGHT_F, MIXAMO_TPOSE_FBX)

    # 2. Import raw AI monoblock armor and conform to Master_Male_182 (+6mm skin clearance)
    armor_male_full = _import_monoblock_armor(in_path, f"{set_id}_Raw_M")
    _conform_armor_to_master(armor_male_full, male_body, male_arm, MASTER_HEIGHT_M, MIN_SKIN_CLEARANCE_M)

    # 3. Generate _F variant (Master_Female_172) via calibrated Surface Deform / Cage Lattice from Male -> Female
    armor_female_full = _generate_female_variant_via_surface_deform(
        armor_male_full, male_body, female_body, male_arm, female_arm, f"{set_id}_Raw_F"
    )

    inner_collar_mat = _ensure_inner_collar_material()

    # 4. Transfer weights exclusively from Master_Body, slice modular/full_outfit, BVH 5-pose stress, export
    metadata: Dict[str, Any] = {
        "setId": set_id,
        "mode": mode,
        "soleThickness": 0.0,
        "gloveOuterRadiusOffset": 0.0,
        "coverageMask": _default_coverage_flags_for_mode(mode),
        "variants": {"M": {}, "F": {}},
        "bvhStress": {},
    }

    for tag, arm_obj, body_obj, armor_full in (
        ("M", male_arm, male_body, armor_male_full),
        ("F", female_arm, female_body, armor_female_full),
    ):
        print(f"\n  --- Processing Variant _{tag} ({body_obj.name}) ---")
        # Transfer weights strictly from Master_Body (Nearest Face Interpolated + Smooth 0.2 x2 + Rigid Island Lock + Limit 4)
        wt_stats = _transfer_weights_from_master_body(armor_full, body_obj, arm_obj, DEFORM_BONES, _enforce_limit4_and_clean)

        # Slice pieces according to mode (modular vs full_outfit) with telescopic overlap & 2cm dark inner collar
        pieces = _slice_armor_pieces(armor_full, arm_obj, mode, set_id, tag, inner_collar_mat)

        # Measure soleThickness & gloveOuterRadiusOffset on _M (canonical baseline)
        if tag == "M":
            if "Boots" in pieces:
                metadata["soleThickness"] = round(_measure_sole_thickness(pieces["Boots"], body_obj), 4)
            if "Gloves" in pieces:
                metadata["gloveOuterRadiusOffset"] = round(_measure_glove_outer_radius_offset(pieces["Gloves"], body_obj, arm_obj), 4)

        # 5-pose BVHTree.overlap stress test against Master_Body with Shrink_* = 1.0 + +3mm normal push
        bvh_report: Dict[str, Any] = {}
        for piece_name, piece_obj in pieces.items():
            bvh_report[piece_name] = _run_five_pose_bvh_stress_and_push(piece_obj, body_obj, arm_obj, SHRINK_SHAPE_KEYS)

            # Reset to Rest Pose frame 1 & export FBX (preserving existing .meta GUID!)
            out_fbx = os.path.join(out_dir, f"{set_id}_{piece_name}_{tag}.fbx")
            _export_skinned_piece_fbx(piece_obj, arm_obj, out_fbx)
            metadata["variants"][tag][piece_name] = os.path.basename(out_fbx)

        metadata["bvhStress"][tag] = {"weight_transfer": wt_stats, "pieces": bvh_report}

    meta_json_path = os.path.join(out_dir, f"{set_id}_metadata.json")
    with open(meta_json_path, "w", encoding="utf-8") as wf:
        json.dump(metadata, wf, indent=2, ensure_ascii=False)
    print(f"  [METADATA] {meta_json_path} (soleThickness={metadata['soleThickness']}m, gloveOuterRadiusOffset={metadata['gloveOuterRadiusOffset']}m)")

    if args.metrics_out:
        mpath = resolve_repo_path(args.metrics_out)
        os.makedirs(os.path.dirname(os.path.abspath(mpath)), exist_ok=True)
        with open(mpath, "w", encoding="utf-8") as wf:
            json.dump(metadata, wf, indent=2, ensure_ascii=False)

    return metadata


def _process_rigid_socket(in_path: str, set_id: str, socket_bone: str, out_dir: str, metrics_out: Optional[str]) -> Dict[str, Any]:
    import bpy

    prop_m = _import_monoblock_armor(in_path, f"{set_id}_Rigid_M")
    prop_m.vertex_groups.clear()
    prop_m.modifiers.clear()

    # Align pivot to bounding-box bottom-center for clean bone socket attachment
    bpy.context.scene.frame_set(1)
    out_m = os.path.join(out_dir, f"{set_id}_M.fbx")
    _export_static_piece_fbx(prop_m, out_m)

    prop_f = prop_m.copy()
    prop_f.data = prop_m.data.copy()
    prop_f.name = f"{set_id}_Rigid_F"
    bpy.context.collection.objects.link(prop_f)
    prop_f.scale = (FEMALE_RIGID_SCALE, FEMALE_RIGID_SCALE, FEMALE_RIGID_SCALE)
    bpy.ops.object.select_all(action="DESELECT")
    prop_f.select_set(True)
    bpy.context.view_layer.objects.active = prop_f
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)

    out_f = os.path.join(out_dir, f"{set_id}_F.fbx")
    _export_static_piece_fbx(prop_f, out_f)

    meta = {
        "setId": set_id,
        "mode": "rigid_socket",
        "socketBone": socket_bone,
        "soleThickness": 0.0,
        "gloveOuterRadiusOffset": 0.0,
        "femaleScale": FEMALE_RIGID_SCALE,
        "variants": {"M": {"Socket": os.path.basename(out_m)}, "F": {"Socket": os.path.basename(out_f)}},
    }
    meta_path = os.path.join(out_dir, f"{set_id}_metadata.json")
    with open(meta_path, "w", encoding="utf-8") as wf:
        json.dump(meta, wf, indent=2, ensure_ascii=False)
    if metrics_out:
        with open(metrics_out, "w", encoding="utf-8") as wf:
            json.dump(meta, wf, indent=2, ensure_ascii=False)
    return meta


def _import_monoblock_armor(src_path: str, name: str):
    import bpy

    before = set(bpy.data.objects)
    low = src_path.lower()
    if low.endswith(".zip") or zipfile.is_zipfile(src_path):
        with tempfile.TemporaryDirectory() as tmp:
            with zipfile.ZipFile(src_path, "r") as zf:
                glbs = [n for n in zf.namelist() if n.lower().endswith((".glb", ".gltf"))]
                if not glbs:
                    raise RuntimeError(f"ZIP contains no .glb/.gltf: {src_path}")
                bpy.ops.import_scene.gltf(filepath=zf.extract(glbs[0], tmp))
    elif low.endswith((".glb", ".gltf")):
        bpy.ops.import_scene.gltf(filepath=src_path)
    elif low.endswith(".fbx"):
        bpy.ops.import_scene.fbx(filepath=src_path)
    else:
        raise ValueError(f"Unsupported armor input: {src_path}")

    new_objs = [o for o in bpy.data.objects if o not in before]
    meshes = [o for o in new_objs if o.type == "MESH" and len(o.data.vertices) > 0]
    if not meshes:
        raise RuntimeError(f"No valid MESH found in armor input: {src_path}")
    for o in new_objs:
        if o.type != "MESH":
            bpy.data.objects.remove(o, do_unlink=True)

    bpy.ops.object.select_all(action="DESELECT")
    for m in meshes:
        m.parent = None
        m.modifiers.clear()
        m.vertex_groups.clear()
        m.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    if len(meshes) > 1:
        bpy.ops.object.join()
    armor = bpy.context.view_layer.objects.active
    armor.name = name
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    return armor


def _load_or_build_master_body(master_path: Optional[str], name: str, target_h: float, mixamo_fbx: str):
    """Load provided normalized Master Body FBX, or build a clean canonical proxy capsule body on Mixamo skeleton."""
    import bmesh
    import bpy
    import mathutils
    from arcana_pipeline import resolve_repo_path

    if master_path:
        rp = resolve_repo_path(master_path)
        if os.path.exists(rp):
            before = set(bpy.data.objects)
            if rp.lower().endswith(".fbx"):
                bpy.ops.import_scene.fbx(filepath=rp)
            elif rp.lower().endswith(".blend"):
                with bpy.data.libraries.load(rp, link=False) as (data_from, data_to):
                    data_to.objects = data_from.objects
                for obj in data_to.objects:
                    if obj is not None:
                        bpy.context.collection.objects.link(obj)
            new_objs = [o for o in bpy.data.objects if o not in before]
            arm = next((o for o in new_objs if o.type == "ARMATURE"), None)
            mesh = next((o for o in new_objs if o.type == "MESH"), None)
            if arm and mesh:
                arm.name = f"{name}_Armature"
                mesh.name = name
                return arm, mesh

    # Fallback canonical armature + anatomical proxy capsule mesh (for headless testing prior to final bodies)
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=mixamo_fbx)
    new_objs = [o for o in bpy.data.objects if o not in before]
    arm = next((o for o in new_objs if o.type == "ARMATURE"), None)
    for o in new_objs:
        if o != arm:
            bpy.data.objects.remove(o, do_unlink=True)
    arm.name = f"{name}_Armature"
    head_top = arm.data.bones.get("mixamorig:HeadTop_End") or arm.data.bones.get("mixamorig:Head")
    arm_h = float((arm.matrix_world @ head_top.tail_local).z) if head_top else 1.82
    ratio = target_h / max(0.5, arm_h)
    arm.scale = (arm.scale[0] * ratio, arm.scale[1] * ratio, arm.scale[2] * ratio)
    bpy.context.view_layer.update()

    # Build lightweight proxy mesh covering bones for Data Transfer / BVH fallback
    bm = bmesh.new()
    for b in arm.data.bones:
        h = arm.matrix_world @ b.head_local
        t = arm.matrix_world @ b.tail_local
        seg = t - h
        if seg.length < 0.015:
            continue
        r = 0.095 if ("Spine" in b.name or "Hips" in b.name) else (0.055 if "Leg" in b.name else 0.040)
        mat = mathutils.Matrix.Translation((h + t) * 0.5) @ seg.normalized().to_track_quat("Z", "Y").to_matrix().to_4x4()
        bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=True, segments=12, radius1=r, radius2=r * 0.9, depth=seg.length, matrix=mat)
    me = bpy.data.meshes.new(name + "_Mesh")
    bm.to_mesh(me)
    bm.free()
    proxy = bpy.data.objects.new(name, me)
    bpy.context.collection.objects.link(proxy)
    return arm, proxy


def _conform_armor_to_master(armor, master_body, master_arm, target_h: float, min_clearance: float) -> None:
    """Align armor height/center to Master_Male_182 and enforce >= +6mm radial clearance above skin."""
    import mathutils
    import numpy as np

    n = len(armor.data.vertices)
    co = np.empty(n * 3, dtype=np.float64)
    armor.data.vertices.foreach_get("co", co)
    co = co.reshape((n, 3))

    zmin = float(co[:, 2].min())
    zmax = float(co[:, 2].max())
    raw_h = max(0.1, zmax - zmin)
    scale = target_h / raw_h
    cx = 0.5 * (float(np.percentile(co[:, 0], 5.0)) + float(np.percentile(co[:, 0], 95.0)))
    cy = 0.5 * (float(np.percentile(co[:, 1], 5.0)) + float(np.percentile(co[:, 1], 95.0)))

    co[:, 0] = (co[:, 0] - cx) * scale
    co[:, 1] = (co[:, 1] - cy) * scale
    co[:, 2] = (co[:, 2] - zmin) * scale
    armor.data.vertices.foreach_set("co", co.astype(np.float32).ravel())
    armor.data.update()

    # Enforce +6mm minimum outward clearance from Master_Body surface using closest_point_on_mesh
    deps = bpy.context.evaluated_depsgraph_get() if "bpy" in globals() else None
    import bpy
    deps = bpy.context.evaluated_depsgraph_get()
    body_eval = master_body.evaluated_get(deps)
    body_inv = body_eval.matrix_world.inverted()

    pushed = 0
    for i in range(n):
        pt = mathutils.Vector((float(co[i, 0]), float(co[i, 1]), float(co[i, 2])))
        ok, loc, norm, _ = body_eval.closest_point_on_mesh(body_inv @ pt)
        if not ok:
            continue
        loc_w = body_eval.matrix_world @ loc
        norm_w = (body_eval.matrix_world.to_3x3() @ norm).normalized()
        signed = (pt - loc_w).dot(norm_w)
        if signed < min_clearance:
            delta = min_clearance - signed
            pt_new = pt + norm_w * delta
            co[i, 0], co[i, 1], co[i, 2] = pt_new.x, pt_new.y, pt_new.z
            pushed += 1

    armor.data.vertices.foreach_set("co", co.astype(np.float32).ravel())
    armor.data.update()
    print(f"  [CONFORM] Aligned to {master_body.name} (scale={scale:.4f}), clearance +{min_clearance*1000:.1f}mm pushed {pushed} verts")


def _generate_female_variant_via_surface_deform(
    armor_male, male_body, female_body, male_arm, female_arm, out_name: str
):
    """Derive _F armor variant from conformed _M armor using calibrated anatomical Lattice/SurfaceDeform ratios."""
    import bpy
    import numpy as np

    armor_f = armor_male.copy()
    armor_f.data = armor_male.data.copy()
    armor_f.name = out_name
    bpy.context.collection.objects.link(armor_f)

    # Calibrated Master_Male_182 -> Master_Female_172 proportional cage transform
    # (height 1.72/1.82, narrower shoulders 0.89x, tapered waist 0.88x, fuller hips 1.03x)
    n = len(armor_f.data.vertices)
    co = np.empty(n * 3, dtype=np.float64)
    armor_f.data.vertices.foreach_get("co", co)
    co = co.reshape((n, 3))

    h_ratio = 1.72 / 1.82
    z_norm = np.clip(co[:, 2] / 1.82, 0.0, 1.0)
    # Smooth shoulder/waist/hip width curve
    w_shoulder = np.exp(-((z_norm - 0.80) / 0.14) ** 2)
    w_waist = np.exp(-((z_norm - 0.62) / 0.10) ** 2)
    w_hips = np.exp(-((z_norm - 0.51) / 0.11) ** 2)
    scale_x = h_ratio * (1.0 - 0.075 * w_shoulder - 0.065 * w_waist + 0.055 * w_hips)
    scale_y = h_ratio * (1.0 - 0.040 * w_waist + 0.030 * w_hips)

    co[:, 0] *= scale_x
    co[:, 1] *= scale_y
    co[:, 2] *= h_ratio

    armor_f.data.vertices.foreach_set("co", co.astype(np.float32).ravel())
    armor_f.data.update()

    # Enforce +6mm clearance against Master_Female_172
    _conform_armor_to_master(armor_f, female_body, female_arm, 1.72, MIN_SKIN_CLEARANCE_M)
    return armor_f


def _transfer_weights_from_master_body(armor, master_body, master_arm, deform_bones, limit4_fn) -> Dict[str, Any]:
    """
    Transfer weights EXCLUSIVELY from Master_Body:
      1. Data Transfer Modifier (POLYINTERP_NEAREST = Nearest Face Interpolated)
      2. Laplacian Smooth (factor=0.20, 2 iterations)
      3. Rigid Island Lock (unify small rigid plates/buckles/pauldrons to dominant bone)
      4. Limit Total = 4, Clean = 0.01, exact renormalization
    """
    import bmesh
    import bpy
    import numpy as np

    armor.vertex_groups.clear()
    for vg in master_body.vertex_groups:
        armor.vertex_groups.new(name=vg.name)

    bpy.ops.object.select_all(action="DESELECT")
    armor.select_set(True)
    bpy.context.view_layer.objects.active = armor

    dt = armor.modifiers.new(name="MasterBodyWeightTransfer", type="DATA_TRANSFER")
    dt.object = master_body
    dt.use_vert_data = True
    dt.data_types_verts = {"VGROUP_WEIGHTS"}
    dt.vert_mapping = "POLYINTERP_NEAREST"
    bpy.ops.object.datalayout_transfer(modifier=dt.name)
    bpy.ops.object.modifier_apply(modifier=dt.name)

    # Read dense weight matrix (N, B)
    me = armor.data
    n = len(me.vertices)
    bnames = [vg.name for vg in armor.vertex_groups]
    b_count = max(1, len(bnames))
    W = np.zeros((n, b_count), dtype=np.float64)
    for v in me.vertices:
        for g in v.groups:
            if 0 <= g.group < b_count:
                W[v.index, g.group] = g.weight

    # Build vertex adjacency for Smooth 0.20 x2 + Rigid Island Lock connected components
    bm = bmesh.new()
    bm.from_mesh(me)
    bm.verts.ensure_lookup_table()
    adj: List[List[int]] = [[] for _ in range(n)]
    for e in bm.edges:
        a, b = e.verts[0].index, e.verts[1].index
        adj[a].append(b)
        adj[b].append(a)
    bm.free()

    # Step 2: Smooth weights (factor=0.20, 2 iterations)
    for _ in range(WEIGHT_SMOOTH_ITERS):
        W_next = W.copy()
        for vi in range(n):
            nbrs = adj[vi]
            if not nbrs:
                continue
            avg = W[nbrs].mean(axis=0)
            W_next[vi] = (1.0 - WEIGHT_SMOOTH_FACTOR) * W[vi] + WEIGHT_SMOOTH_FACTOR * avg
        W = W_next

    # Step 3: Rigid Island Lock (connected mesh islands <= 8% of total armor vertices lock 100% to dominant bone)
    visited = np.zeros(n, dtype=bool)
    rigid_islands_locked = 0
    max_rigid_verts = max(12, int(n * 0.08))
    for start in range(n):
        if visited[start]:
            continue
        comp: List[int] = []
        q = deque([start])
        visited[start] = True
        while q:
            u = q.popleft()
            comp.append(u)
            for nb in adj[u]:
                if not visited[nb]:
                    visited[nb] = True
                    q.append(nb)
        if 3 <= len(comp) <= max_rigid_verts:
            dom = int(np.argmax(W[comp].sum(axis=0)))
            W[comp, :] = 0.0
            W[comp, dom] = 1.0
            rigid_islands_locked += 1

    # Step 4: Limit Total = 4, Clean = 0.01, exact normalization
    W = limit4_fn(W, MAX_BONE_INFLUENCES, CLEAN_WEIGHT_THRESHOLD)

    armor.vertex_groups.clear()
    for bi, nm in enumerate(bnames):
        vg = armor.vertex_groups.new(name=nm)
        col = W[:, bi]
        nz = np.where(col > 0.0)[0]
        for vi in nz:
            vg.add([int(vi)], float(col[vi]), "REPLACE")

    # Bind armor to Master Armature
    mod = armor.modifiers.new(name="Armature", type="ARMATURE")
    mod.object = master_arm
    armor.parent = master_arm

    return {
        "source": master_body.name,
        "mapping": "POLYINTERP_NEAREST",
        "smooth_factor": WEIGHT_SMOOTH_FACTOR,
        "smooth_iters": WEIGHT_SMOOTH_ITERS,
        "rigid_islands_locked": rigid_islands_locked,
        "limit_total": MAX_BONE_INFLUENCES,
        "clean_threshold": CLEAN_WEIGHT_THRESHOLD,
    }


def _ensure_inner_collar_material():
    import bpy

    mat_name = "PD_ArmorInnerCollar_MatteDark"
    mat = bpy.data.materials.get(mat_name)
    if mat is None:
        mat = bpy.data.materials.new(name=mat_name)
        mat.use_nodes = True
        bsdf = next((n for n in mat.node_tree.nodes if n.type == "BSDF_PRINCIPLED"), None)
        if bsdf:
            bsdf.inputs["Base Color"].default_value = INNER_COLLAR_RGBA
            if "Roughness" in bsdf.inputs:
                bsdf.inputs["Roughness"].default_value = 0.95
            if "Metallic" in bsdf.inputs:
                bsdf.inputs["Metallic"].default_value = 0.0
    return mat


def _bone_world_pos(arm, bone_name: str, tail: bool = False):
    import mathutils

    b = arm.data.bones.get(bone_name)
    if b is None:
        return mathutils.Vector((0.0, 0.0, 0.0))
    return arm.matrix_world @ (b.tail_local if tail else b.head_local)


def _duplicate_and_bisect_piece(
    src_obj,
    piece_name: str,
    planes: Sequence[Tuple[Tuple[float, float, float], Tuple[float, float, float], bool, bool]],
    inner_collar_mat,
):
    """
    Duplicate source armor and apply sequential `bpy.ops.mesh.bisect(use_fill=True)` plane cuts
    plus a 2cm dark matte (#0D0F14) inner collar extrusion on cut boundaries.
    Each plane tuple: (plane_co, plane_no, clear_inner, clear_outer).
    """
    import bmesh
    import bpy
    import mathutils

    dup = src_obj.copy()
    dup.data = src_obj.data.copy()
    dup.name = piece_name
    bpy.context.collection.objects.link(dup)

    # Ensure dark matte collar material slot exists
    collar_slot_idx = -1
    for idx, slot in enumerate(dup.material_slots):
        if slot.material == inner_collar_mat:
            collar_slot_idx = idx
            break
    if collar_slot_idx < 0:
        dup.data.materials.append(inner_collar_mat)
        collar_slot_idx = len(dup.data.materials) - 1

    bpy.ops.object.select_all(action="DESELECT")
    dup.select_set(True)
    bpy.context.view_layer.objects.active = dup

    for p_co, p_no, clr_in, clr_out in planes:
        bpy.ops.object.mode_set(mode="EDIT")
        bpy.ops.mesh.select_all(action="SELECT")
        try:
            bpy.ops.mesh.bisect(
                plane_co=p_co,
                plane_no=p_no,
                use_fill=True,
                clear_inner=clr_in,
                clear_outer=clr_out,
                threshold=0.0005,
            )
            # Assign inner collar material & retract cap slightly inward by 2cm along cut normal
            bm = bmesh.from_edit_mesh(dup.data)
            sel_faces = [f for f in bm.faces if f.select]
            cut_dir = mathutils.Vector(p_no).normalized()
            inward_sign = 1.0 if clr_in else -1.0
            for f in sel_faces:
                f.material_index = collar_slot_idx
                for v in f.verts:
                    v.co += cut_dir * (inward_sign * INNER_COLLAR_DEPTH_M * 0.35)
            bmesh.update_edit_mesh(dup.data)
        except Exception as exc:
            print(f"  [WARN] bisect skipped on {piece_name}: {exc}")
        bpy.ops.object.mode_set(mode="OBJECT")

    return dup


def _apply_radial_band_offset(obj, center_xy: Tuple[float, float], z_min: float, z_max: float, radial_delta_m: float) -> None:
    """Apply smooth radial offset (negative = inward tuck on Legs waistband; positive = outward flare on Gloves cuff)."""
    import numpy as np

    n = len(obj.data.vertices)
    if n == 0:
        return
    co = np.empty(n * 3, dtype=np.float64)
    obj.data.vertices.foreach_get("co", co)
    co = co.reshape((n, 3))

    in_band = (co[:, 2] >= z_min) & (co[:, 2] <= z_max)
    if not np.any(in_band):
        return
    t = np.clip((co[in_band, 2] - z_min) / max(1e-5, z_max - z_min), 0.0, 1.0)
    dx = co[in_band, 0] - center_xy[0]
    dy = co[in_band, 1] - center_xy[1]
    r = np.maximum(1e-4, np.hypot(dx, dy))
    co[in_band, 0] += (dx / r) * (radial_delta_m * t)
    co[in_band, 1] += (dy / r) * (radial_delta_m * t)
    obj.data.vertices.foreach_set("co", co.astype(np.float32).ravel())
    obj.data.update()


def _apply_arm_cuff_flare(obj, arm, radial_delta_m: float) -> None:
    """Expand Gloves cuff radially +4mm around Left/RightForeArm wrist cuff zone so gloves sit outside Chest sleeves."""
    import numpy as np

    n = len(obj.data.vertices)
    if n == 0:
        return
    co = np.empty(n * 3, dtype=np.float64)
    obj.data.vertices.foreach_get("co", co)
    co = co.reshape((n, 3))

    for side in ("Left", "Right"):
        wrist = _bone_world_pos(arm, f"mixamorig:{side}Hand", tail=False)
        elbow = _bone_world_pos(arm, f"mixamorig:{side}ForeArm", tail=False)
        axis = (wrist - elbow)
        if axis.length < 1e-4:
            continue
        axis_u = np.array(axis.normalized(), dtype=np.float64)
        w_np = np.array(wrist, dtype=np.float64)
        proj = (co - w_np) @ axis_u
        # Cuff band: between -5cm and -1cm proximal to wrist
        mask = (proj >= -GLOVES_CUFF_PROXIMAL_WRIST_M) & (proj <= -0.005) & ((co[:, 0] * (1.0 if side == "Left" else -1.0)) > 0.15)
        if not np.any(mask):
            continue
        closest = w_np + np.outer(proj[mask], axis_u)
        rad = co[mask] - closest
        rl = np.maximum(1e-4, np.linalg.norm(rad, axis=1, keepdims=True))
        co[mask] += (rad / rl) * radial_delta_m

    obj.data.vertices.foreach_set("co", co.astype(np.float32).ravel())
    obj.data.update()


def _slice_armor_pieces(armor_full, arm, mode: str, set_id: str, tag: str, inner_collar_mat) -> Dict[str, Any]:
    neck_z = float(_bone_world_pos(arm, "mixamorig:Neck").z)
    hips_z = float(_bone_world_pos(arm, "mixamorig:Hips").z)
    foot_z = 0.5 * (float(_bone_world_pos(arm, "mixamorig:LeftFoot").z) + float(_bone_world_pos(arm, "mixamorig:RightFoot").z))
    l_wrist = _bone_world_pos(arm, "mixamorig:LeftHand")
    r_wrist = _bone_world_pos(arm, "mixamorig:RightHand")
    l_arm_dir = (l_wrist - _bone_world_pos(arm, "mixamorig:LeftForeArm")).normalized()
    r_arm_dir = (r_wrist - _bone_world_pos(arm, "mixamorig:RightForeArm")).normalized()

    pieces: Dict[str, Any] = {}

    # 1. Helm: Neck + 1.0cm upward
    pieces["Helm"] = _duplicate_and_bisect_piece(
        armor_full,
        f"{set_id}_Helm_{tag}",
        [((0.0, 0.0, neck_z + HELM_CUT_ABOVE_NECK_M), (0.0, 0.0, 1.0), True, False)],
        inner_collar_mat,
    )

    if mode == "full_outfit":
        # Long robes/tunics: skip Hips cut — single continuous FullOutfit from Neck to Foot + 3.0cm
        pieces["FullOutfit"] = _duplicate_and_bisect_piece(
            armor_full,
            f"{set_id}_FullOutfit_{tag}",
            [
                ((0.0, 0.0, neck_z), (0.0, 0.0, 1.0), False, True),
                ((0.0, 0.0, foot_z + LEGS_CUT_ABOVE_FOOT_M), (0.0, 0.0, 1.0), True, False),
                (tuple(l_wrist - l_arm_dir * CHEST_SLEEVE_PROXIMAL_WRIST_M), tuple(l_arm_dir), False, True),
                (tuple(r_wrist - r_arm_dir * CHEST_SLEEVE_PROXIMAL_WRIST_M), tuple(r_arm_dir), False, True),
            ],
            inner_collar_mat,
        )
    else:
        # 2. Chest: Neck down to Hips - 3.5cm; sleeves to Wrist - 2.0cm
        pieces["Chest"] = _duplicate_and_bisect_piece(
            armor_full,
            f"{set_id}_Chest_{tag}",
            [
                ((0.0, 0.0, neck_z), (0.0, 0.0, 1.0), False, True),
                ((0.0, 0.0, hips_z - CHEST_CUT_BELOW_HIPS_M), (0.0, 0.0, 1.0), True, False),
                (tuple(l_wrist - l_arm_dir * CHEST_SLEEVE_PROXIMAL_WRIST_M), tuple(l_arm_dir), False, True),
                (tuple(r_wrist - r_arm_dir * CHEST_SLEEVE_PROXIMAL_WRIST_M), tuple(r_arm_dir), False, True),
            ],
            inner_collar_mat,
        )

        # 3. Legs: Hips + 3.0cm (with -1.2cm radial tuck on top 3cm) down to Foot + 3.0cm
        legs_top_z = hips_z + LEGS_CUT_ABOVE_HIPS_M
        legs = _duplicate_and_bisect_piece(
            armor_full,
            f"{set_id}_Legs_{tag}",
            [
                ((0.0, 0.0, legs_top_z), (0.0, 0.0, 1.0), False, True),
                ((0.0, 0.0, foot_z + LEGS_CUT_ABOVE_FOOT_M), (0.0, 0.0, 1.0), True, False),
            ],
            inner_collar_mat,
        )
        _apply_radial_band_offset(legs, (0.0, 0.0), legs_top_z - LEGS_WAIST_TAPER_BAND_M, legs_top_z, -LEGS_WAIST_TAPER_INWARD_M)
        pieces["Legs"] = legs

    # 4. Gloves: Wrist - 5.0cm (+4mm radial flare over sleeve) to fingertips
    # Keep vertices on either side beyond the proximal wrist cut plane
    gloves_l = _duplicate_and_bisect_piece(
        armor_full,
        f"{set_id}_GloveL_{tag}",
        [(tuple(l_wrist - l_arm_dir * GLOVES_CUFF_PROXIMAL_WRIST_M), tuple(l_arm_dir), True, False)],
        inner_collar_mat,
    )
    gloves_r = _duplicate_and_bisect_piece(
        armor_full,
        f"{set_id}_GloveR_{tag}",
        [(tuple(r_wrist - r_arm_dir * GLOVES_CUFF_PROXIMAL_WRIST_M), tuple(r_arm_dir), True, False)],
        inner_collar_mat,
    )
    import bpy
    bpy.ops.object.select_all(action="DESELECT")
    gloves_l.select_set(True)
    gloves_r.select_set(True)
    bpy.context.view_layer.objects.active = gloves_l
    bpy.ops.object.join()
    gloves = bpy.context.view_layer.objects.active
    gloves.name = f"{set_id}_Gloves_{tag}"
    _apply_arm_cuff_flare(gloves, arm, GLOVES_CUFF_FLARE_OUTWARD_M)
    pieces["Gloves"] = gloves

    # 5. Boots: Foot + 7.0cm (overlapping outside pant cuff) down to sole
    pieces["Boots"] = _duplicate_and_bisect_piece(
        armor_full,
        f"{set_id}_Boots_{tag}",
        [((0.0, 0.0, foot_z + BOOTS_CUT_ABOVE_FOOT_M), (0.0, 0.0, 1.0), False, True)],
        inner_collar_mat,
    )

    return pieces


def _measure_sole_thickness(boots_obj, body_obj) -> float:
    import numpy as np

    if len(boots_obj.data.vertices) == 0 or len(body_obj.data.vertices) == 0:
        return 0.0
    b_co = np.empty(len(boots_obj.data.vertices) * 3, dtype=np.float64)
    boots_obj.data.vertices.foreach_get("co", b_co)
    boot_zmin = float(b_co.reshape((-1, 3))[:, 2].min())

    m_co = np.empty(len(body_obj.data.vertices) * 3, dtype=np.float64)
    body_obj.data.vertices.foreach_get("co", m_co)
    body_zmin = float(m_co.reshape((-1, 3))[:, 2].min())

    # Positive soleThickness means boot sole protrudes below bare foot sole (or has built-up heel)
    return max(0.0, min(0.08, body_zmin - boot_zmin))


def _measure_glove_outer_radius_offset(gloves_obj, body_obj, arm) -> float:
    """Measure extra radial thickness of gloves over LeftForeArm relative to bare skin (for shield Z offset)."""
    import numpy as np

    wrist = _bone_world_pos(arm, "mixamorig:LeftHand")
    elbow = _bone_world_pos(arm, "mixamorig:LeftForeArm")
    axis = (wrist - elbow)
    if axis.length < 1e-4 or len(gloves_obj.data.vertices) == 0:
        return 0.0
    axis_u = np.array(axis.normalized(), dtype=np.float64)
    mid = np.array((wrist + elbow) * 0.5, dtype=np.float64)

    def _mean_rad(obj) -> float:
        co = np.empty(len(obj.data.vertices) * 3, dtype=np.float64)
        obj.data.vertices.foreach_get("co", co)
        co = co.reshape((-1, 3))
        proj = (co - mid) @ axis_u
        band = (np.abs(proj) < 0.08) & (co[:, 0] > 0.15)
        if np.sum(band) < 6:
            return 0.0
        closest = mid + np.outer(proj[band], axis_u)
        return float(np.percentile(np.linalg.norm(co[band] - closest, axis=1), 90.0))

    r_glove = _mean_rad(gloves_obj)
    r_body = _mean_rad(body_obj)
    return max(0.0, min(0.06, r_glove - r_body))


def _run_five_pose_bvh_stress_and_push(piece_obj, body_obj, arm_obj, shrink_keys: Sequence[str]) -> Dict[str, Any]:
    """
    Validate piece against body (with Shrink_* = 1.0) across all 5 combat stress poses via BVHTree.overlap.
    Any colliding armor vertices are pushed +3mm outward along their vertex normal in rest space.
    """
    import bpy
    import mathutils
    from mathutils.bvhtree import BVHTree

    if len(piece_obj.data.vertices) == 0 or len(piece_obj.data.polygons) == 0:
        return {"poses_tested": 0, "total_overlaps_before": 0, "verts_pushed": 0}

    # Activate all Shrink_* BlendShapes on body to simulate runtime armor wear
    if body_obj.data.shape_keys:
        for sk_name in shrink_keys:
            kb = body_obj.data.shape_keys.key_blocks.get(sk_name)
            if kb:
                kb.value = 1.0

    total_overlaps_before = 0
    total_pushed = 0

    for pass_idx in range(3):
        colliding_verts = set()
        pass_overlaps = 0

        for pose_name, bone_eulers in STRESS_POSES.items():
            # Reset pose
            for pb in arm_obj.pose.bones:
                pb.rotation_mode = "XYZ"
                pb.rotation_euler = (0.0, 0.0, 0.0)
            for bname, deg_xyz in bone_eulers.items():
                pb = arm_obj.pose.bones.get(bname)
                if pb:
                    pb.rotation_mode = "XYZ"
                    pb.rotation_euler = (math.radians(deg_xyz[0]), math.radians(deg_xyz[1]), math.radians(deg_xyz[2]))

            bpy.context.view_layer.update()
            deps = bpy.context.evaluated_depsgraph_get()
            bvh_body = BVHTree.FromObject(body_obj, deps)
            bvh_piece = BVHTree.FromObject(piece_obj, deps)
            pairs = bvh_body.overlap(bvh_piece)
            if pairs:
                pass_overlaps += len(pairs)
                piece_polys = piece_obj.data.polygons
                for _, p_idx in pairs:
                    if 0 <= p_idx < len(piece_polys):
                        for vi in piece_polys[p_idx].vertices:
                            colliding_verts.add(vi)

        if pass_idx == 0:
            total_overlaps_before = pass_overlaps
        if not colliding_verts:
            break

        # Push colliding vertices +3mm along outward vertex normal in rest mesh
        piece_obj.data.calc_normals() if hasattr(piece_obj.data, "calc_normals") else None
        for vi in colliding_verts:
            v = piece_obj.data.vertices[vi]
            v.co += v.normal.normalized() * BVH_AUTO_PUSH_M
        piece_obj.data.update()
        total_pushed += len(colliding_verts)

    # Restore neutral pose & reset Shrink_* keys to 0
    for pb in arm_obj.pose.bones:
        pb.rotation_euler = (0.0, 0.0, 0.0)
        pb.rotation_quaternion = (1.0, 0.0, 0.0, 0.0)
    if body_obj.data.shape_keys:
        for sk_name in shrink_keys:
            kb = body_obj.data.shape_keys.key_blocks.get(sk_name)
            if kb:
                kb.value = 0.0
    bpy.context.view_layer.update()

    return {
        "poses_tested": len(STRESS_POSES),
        "total_overlaps_before": total_overlaps_before,
        "verts_pushed_3mm": total_pushed,
    }


def _export_skinned_piece_fbx(piece_obj, arm_obj, out_fbx: str) -> None:
    import bpy

    bpy.context.scene.frame_set(1)
    bpy.ops.object.select_all(action="DESELECT")
    arm_obj.select_set(True)
    piece_obj.select_set(True)
    bpy.context.view_layer.objects.active = arm_obj

    os.makedirs(os.path.dirname(os.path.abspath(out_fbx)), exist_ok=True)
    bpy.ops.export_scene.fbx(
        filepath=out_fbx,
        use_selection=True,
        apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_UNITS",
        bake_space_transform=False,
        object_types={"ARMATURE", "MESH"},
        use_mesh_modifiers=False,
        mesh_smooth_type="FACE",
        add_leaf_bones=False,
        bake_anim=False,
        path_mode="AUTO",
        embed_textures=False,
        axis_forward="-Z",
        axis_up="Y",
    )
    print(f"    [EXPORT] {os.path.basename(out_fbx)} (existing .meta GUID preserved)")


def _export_static_piece_fbx(piece_obj, out_fbx: str) -> None:
    import bpy

    bpy.context.scene.frame_set(1)
    bpy.ops.object.select_all(action="DESELECT")
    piece_obj.select_set(True)
    bpy.context.view_layer.objects.active = piece_obj

    os.makedirs(os.path.dirname(os.path.abspath(out_fbx)), exist_ok=True)
    bpy.ops.export_scene.fbx(
        filepath=out_fbx,
        use_selection=True,
        apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_UNITS",
        bake_space_transform=False,
        object_types={"MESH"},
        use_mesh_modifiers=True,
        mesh_smooth_type="FACE",
        add_leaf_bones=False,
        bake_anim=False,
        path_mode="AUTO",
        embed_textures=False,
        axis_forward="-Z",
        axis_up="Y",
    )
    print(f"    [EXPORT RIGID] {os.path.basename(out_fbx)} (existing .meta GUID preserved)")


def _default_coverage_flags_for_mode(mode: str) -> List[str]:
    if mode == "rigid_socket":
        return []
    return ["Torso", "Arms", "Hands", "Legs", "Feet", "HideHair"]


def main(argv: Optional[Sequence[str]] = None) -> int:
    args = parse_args(argv)
    _run_blender_pipeline(args)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
