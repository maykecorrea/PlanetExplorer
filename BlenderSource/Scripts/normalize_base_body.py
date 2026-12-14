"""
NOTA (fix/equipment-fit): após gerar os corpos, rode fix_avatar_torso_coverage_zones.py (clavícula medial = Torso,
Shrink_Torso adaptativo ao envelope M01/F01) e refit_armor_chestpieces_to_body.py nos peitorais eq_*_M/_F.

PLANET DISCOVER — Base Avatar Body Normalization & Modular Rigging Pipeline (`normalize_base_body.py`).

Normalizes any monoblock AI-generated character body (`.glb` / `.fbx` / `.blend`) into one of the
14 canonical Avatar Base Bodies (`M01..M07` -> Master_Male_182 @ 1.82m; `F01..F07` -> Master_Female_172 @ 1.72m)
while keeping the body 100% monoblock (uncut) and locking 100% of vertices above the Neck base as a
rigid block so each ethnicity's unique face and hairstyle remain completely undistorted.

Reuses canonical Mixamo skeleton (`Hero_TPose_Avatar.fbx`), collinear `-4.0°` straight arms,
geodesic arm skinning, and multi-view verification render from `arcana_pipeline`.

Usage:
  blender --background --python BlenderSource/Scripts/normalize_base_body.py -- \
    --input BlenderSource/Characters/RawAvatars/M01.glb \
    --preset M01 \
    --out Game/Assets/Resources/Models/Characters/Avatars/Avatar_M01.fbx \
    [--out-blend BlenderSource/Characters/Avatars/Avatar_M01_Rigged.blend] \
    [--render /tmp/verify_M01_4view.png] \
    [--metrics-out /tmp/verify_M01_metrics.json] \
    [--target-tris 47000]
"""

from __future__ import annotations

import argparse
import heapq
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

# Pure-Python constants & preset specification (safe to import outside Blender for validation/tests)
VALID_PRESETS: Tuple[str, ...] = (
    "M01", "M02", "M03", "M04", "M05", "M06", "M07",
    "F01", "F02", "F03", "F04", "F05", "F06", "F07",
)

MASTER_HEIGHT_M = 1.82
MASTER_HEIGHT_F = 1.72
CANONICAL_ARM_ELEV_DEG = -4.0
DEFAULT_TARGET_TRIS = 47000
MIN_TARGET_TRIS = 46000
MAX_TARGET_TRIS = 48000
SAGITTAL_BARRIER_X = 0.015  # |X| > 1.5cm below crotch zeros opposite leg weights
MAX_BONE_INFLUENCES = 4
CLEAN_WEIGHT_THRESHOLD = 0.01

# 5 canonical BlendShapes (Shape Keys) for zero-clipping modular armor
SHRINK_SHAPE_KEYS: Tuple[str, ...] = (
    "Shrink_Torso",
    "Shrink_Arms",
    "Shrink_Hands",
    "Shrink_Legs",
    "Shrink_Feet",
)

# Radial shrink depth per zone (meters: 2.5cm – 3.2cm)
SHRINK_DEPTH_METERS: Dict[str, float] = {
    "Shrink_Torso": 0.032,
    "Shrink_Arms": 0.028,
    "Shrink_Hands": 0.025,
    "Shrink_Legs": 0.030,
    "Shrink_Feet": 0.026,
}

# Vertex Color RGBA channel contract (matches PD_ModularBodyPBR.shader)
# R = Torso, G = Arms, B = Legs
# A = Clip zones: 0.00 = head/body, 0.35 = hair above cranium, 0.70 = hands/fingers, 1.00 = feet/toes
ALPHA_BODY_GENERAL = 0.00
ALPHA_HAIR_CROWN = 0.35
ALPHA_HANDS = 0.70
ALPHA_FEET = 1.00

# Canonical normalized joint height fractions relative to total height H (aligned to Master_Male_182 / Master_Female_172)
CANONICAL_JOINT_FRACTIONS: Dict[str, Dict[str, float]] = {
    "Male": {
        "hips_z": 0.530,
        "spine_z": 0.595,
        "chest_z": 0.725,
        "neck_z": 0.825,
        "head_crown_z": 0.930,
        "shoulder_x": 0.118,
        "upper_arm_x": 0.185,
        "shoulder_z": 0.805,
        "crotch_z": 0.485,
        "knee_z": 0.275,
        "ankle_z": 0.052,
    },
    "Female": {
        "hips_z": 0.535,
        "spine_z": 0.600,
        "chest_z": 0.730,
        "neck_z": 0.828,
        "head_crown_z": 0.928,
        "shoulder_x": 0.102,
        "upper_arm_x": 0.165,
        "shoulder_z": 0.805,
        "crotch_z": 0.490,
        "knee_z": 0.278,
        "ankle_z": 0.050,
    },
}


def resolve_preset_spec(preset: str) -> Dict[str, Any]:
    key = (preset or "").strip().upper()
    if key not in VALID_PRESETS:
        raise ValueError(f"Invalid preset '{preset}'. Expected one of: {', '.join(VALID_PRESETS)}")
    is_female = key.startswith("F")
    gender = "Female" if is_female else "Male"
    target_height = MASTER_HEIGHT_F if is_female else MASTER_HEIGHT_M
    return {
        "preset": key,
        "gender": gender,
        "master_id": "Master_Female_172" if is_female else "Master_Male_182",
        "target_height": target_height,
        "joint_fractions": CANONICAL_JOINT_FRACTIONS[gender],
    }


def parse_args(argv: Optional[Sequence[str]] = None) -> argparse.Namespace:
    if argv is None:
        argv = sys.argv[sys.argv.index("--") + 1 :] if "--" in sys.argv else []
    parser = argparse.ArgumentParser(
        description="Planet Discover — Normalize AI Monoblock Body into Canonical 14-Body Modular Avatar FBX"
    )
    parser.add_argument("--input", required=True, help="Input AI monoblock .glb / .zip / .fbx / .blend file")
    parser.add_argument("--preset", required=True, choices=list(VALID_PRESETS), help="Body preset M01..M07 or F01..F07")
    parser.add_argument("--out", required=True, help="Output normalized Unity Humanoid .fbx path")
    parser.add_argument("--out-blend", default=None, help="Optional output rigged .blend path")
    parser.add_argument("--render", default=None, help="Optional 4-view verification render PNG path")
    parser.add_argument("--metrics-out", default=None, help="Optional telemetry JSON output path")
    parser.add_argument("--textures-dir", default=None, help="Optional folder to unpack 2K PBR textures")
    parser.add_argument(
        "--target-tris",
        type=int,
        default=DEFAULT_TARGET_TRIS,
        help=f"Target triangle budget (clamped to {MIN_TARGET_TRIS}..{MAX_TARGET_TRIS}, default {DEFAULT_TARGET_TRIS})",
    )
    return parser.parse_args(argv)


# ---------------------------------------------------------------------------
# Blender Execution Implementation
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
    from arcana_pipeline.rig_core import (
        _apply_smart_decimate,
        _compute_unbiased_trunk_center,
        _ground_mesh_zmin_exact,
        bake_to_canonical_tpose,
        get_world_coords_np,
        import_and_fit_armature,
        rotate_subtree_snapshot_rigid,
    )

    spec = resolve_preset_spec(args.preset)
    preset = spec["preset"]
    target_height = float(spec["target_height"])
    jf = spec["joint_fractions"]
    target_tris = max(MIN_TARGET_TRIS, min(MAX_TARGET_TRIS, int(args.target_tris)))

    in_path = resolve_repo_path(args.input)
    out_fbx = resolve_repo_path(args.out)
    out_blend = resolve_repo_path(args.out_blend) if args.out_blend else None
    render_out = resolve_repo_path(args.render) if args.render else None
    metrics_out = resolve_repo_path(args.metrics_out) if args.metrics_out else None

    assert_not_excluded(preset, out_fbx=out_fbx, out_blend=out_blend, render_out=render_out, metrics_out=metrics_out)
    if not os.path.exists(in_path):
        raise FileNotFoundError(f"Input model not found: {in_path}")

    print(f"\n========== NORMALIZE BASE BODY: {preset} ({spec['master_id']}, H={target_height:.2f}m) ==========")

    # 1. Clean scene & import raw AI monoblock mesh preserving UVs + PBR 2K textures
    bpy.ops.wm.read_factory_settings(use_empty=True)
    mesh = _import_and_join_monoblock(in_path, preset)

    # Extract 2K PBR textures if requested
    exported_textures = _preserve_pbr_textures(mesh, args.textures_dir, preset)

    # 2. Clean degenerate geometry, center X=0, ground soles Z=0, scale to Master Height
    _clean_and_normalize_macro_transform(mesh, target_height, _compute_unbiased_trunk_center, _ground_mesh_zmin_exact)

    # 3. Decimate to ~46k-48k tris preserving UVs, face detail, hands, and balanced body density
    raw_tris = _count_triangles(mesh)
    if raw_tris > MAX_TARGET_TRIS:
        _apply_smart_decimate(mesh, target_tris=target_tris, protect_head=False, protect_tabard=False)
    final_tris = _count_triangles(mesh)
    print(f"  [MESH] Monoblock intact (uncut): {raw_tris} -> {final_tris} tris, UV layers={len(mesh.data.uv_layers)}")

    # 4. Import canonical Mixamo Armature (collinear -4.0° arms) and fit to mesh.
    #    Hero_TPose_Avatar.fbx has a ~27.5cm dummy leaf extension on HeadTop_End (tail=2.0888m vs skull crown=1.8132m).
    #    Compensating by 1.075x (Male) / 1.055x (Female) places LeftArm dead-center in the anatomical glenohumeral ball
    #    (M: ~1.43m, F: ~1.33m) and aligns Hips, Knees, Ankles, and Neck 1:1 with the real sculpted body proportions.
    is_female = spec["gender"] == "Female"
    arm_height_override = target_height * (1.055 if is_female else 1.075)
    fit_profile = {
        "model_stem": f"Avatar_{preset}",
        "class_id": preset.lower(),
        "target_height": target_height,
        "arm_height_override": arm_height_override,
        "mode": "apose",
    }
    arm, fit_info = import_and_fit_armature(mesh, fit_profile)

    # 5. Rigid Head Lock + Body-only Conformance strictly below anatomical Neck base (above shoulder top)
    raw_neck_z = float((arm.matrix_world @ arm.data.bones["mixamorig:Neck"].head_local).z)
    neck_z = max(raw_neck_z + 0.045, jf["neck_z"] * target_height)
    head_lock_stats = _conform_body_with_rigid_head_lock(mesh, arm, target_height, jf, neck_z)

    # Ensure exact grounding at Z=0 after body conformance
    _ground_mesh_zmin_exact(mesh)

    # 6. Parent mesh to Armature via Volumetric Bone Heat PDE (only 22 canonical DEFORM_BONES active)
    #    Volumetric heat diffusion solves inside the closed mesh volume -> ZERO air-gap arm-to-ribcage bleed!
    deform_set = set(DEFORM_BONES)
    for b in arm.data.bones:
        b.use_deform = b.name in deform_set

    bpy.ops.object.select_all(action="DESELECT")
    mesh.select_set(True)
    arm.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bone_heat_ok = False
    try:
        bpy.ops.object.parent_set(type="ARMATURE_AUTO")
        weighted_ratio = sum(1 for v in mesh.data.vertices if len(v.groups) > 0) / max(1, len(mesh.data.vertices))
        bone_heat_ok = weighted_ratio >= 0.95
    except Exception as exc:
        print(f"  [SKIN] Volumetric Bone Heat fallback triggered: {exc}")
        bpy.ops.object.parent_set(type="ARMATURE_NAME")

    # Enable Dual-Quaternion volume preservation for the A-Pose -> -4° bake
    for mod in mesh.modifiers:
        if mod.type == "ARMATURE":
            mod.use_deform_preserve_volume = True

    # 7. Modular Skinning Post-Pass: 8-pass shoulder-seam smoothing + Rigid Head + Sagittal Leg Barrier + Limit 4 / Clean 0.01
    if bone_heat_ok:
        skin_stats = _postprocess_boneheat_modular_skinning(mesh, arm, DEFORM_BONES, target_height, jf)
    else:
        skin_stats = _build_geodesic_modular_skinning(mesh, arm, DEFORM_BONES, target_height, jf)

    # 8. Bake to Canonical Rest Pose (-4.0° collinear arms, frame 1) + localized deltoid cap relax
    bake_info = bake_to_canonical_tpose(
        mesh,
        arm,
        canon_arm_w=fit_info["canon_arm_w"],
        skip_bake=bool(fit_info.get("skip_bake", False)),
    )
    _relax_post_bake_deltoid_cap(mesh, arm)
    _ground_mesh_zmin_exact(mesh)

    # 9. Paint RGBA Vertex Color Zones (R=Torso, G=Arms, B=Legs, A=Clip zones 0.0/0.35/0.70/1.0)
    vc_stats = _write_modular_vertex_colors(mesh, arm, target_height, jf)

    # 10. Generate 5 Anti-Clipping BlendShapes (Shrink_Torso/Arms/Hands/Legs/Feet, 2.5-3.2cm)
    sk_stats = _generate_shrink_shape_keys(mesh, arm)

    # 11. Lock Frame 1 Rest Pose (preserve Hero_TPose_Avatar upright axis rotation & scale!)
    bpy.context.scene.frame_set(1)
    for pb in arm.pose.bones:
        pb.location = (0.0, 0.0, 0.0)
        pb.rotation_quaternion = (1.0, 0.0, 0.0, 0.0)
        pb.rotation_euler = (0.0, 0.0, 0.0)
        pb.scale = (1.0, 1.0, 1.0)
    arm.location = (0.0, 0.0, 0.0)
    bpy.context.view_layer.update()

    if out_blend:
        bpy.context.preferences.filepaths.save_version = 0
        os.makedirs(os.path.dirname(os.path.abspath(out_blend)), exist_ok=True)
        bpy.ops.wm.save_as_mainfile(filepath=out_blend)
        print(f"  [SAVED BLEND] {out_blend}")

    # 12. Export FBX preserving all 5 Shape Keys (use_mesh_modifiers=False since only ARMATURE remains)
    # NOTE: Existing Unity `.fbx.meta` files (GUIDs) are NEVER modified or deleted!
    os.makedirs(os.path.dirname(os.path.abspath(out_fbx)), exist_ok=True)
    bpy.ops.export_scene.fbx(
        filepath=out_fbx,
        use_selection=False,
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
    print(f"  [EXPORTED FBX] {out_fbx} ({os.path.getsize(out_fbx) / 1024 / 1024:.2f} MB) — existing .meta GUID preserved")

    # 13. Optional 4-View Verification Render
    if render_out:
        _render_four_view_verification(mesh, arm, render_out, preset)

    report = {
        "preset": preset,
        "master_id": spec["master_id"],
        "target_height_m": target_height,
        "input": in_path,
        "out_fbx": out_fbx,
        "out_blend": out_blend,
        "triangles": {"raw": raw_tris, "final": final_tris},
        "monoblock_intact": True,
        "head_lock": head_lock_stats,
        "skinning": skin_stats,
        "bake": bake_info,
        "vertex_colors": vc_stats,
        "shape_keys": sk_stats,
        "exported_textures": exported_textures,
        "meta_guid_preserved": True,
    }
    if metrics_out:
        os.makedirs(os.path.dirname(os.path.abspath(metrics_out)), exist_ok=True)
        with open(metrics_out, "w", encoding="utf-8") as wf:
            json.dump(report, wf, indent=2, ensure_ascii=False)
        print(f"  [METRICS] {metrics_out}")

    return report


def _import_and_join_monoblock(src_path: str, preset: str):
    import bpy

    low = src_path.lower()
    if low.endswith(".zip") or zipfile.is_zipfile(src_path):
        with tempfile.TemporaryDirectory() as tmp:
            with zipfile.ZipFile(src_path, "r") as zf:
                glb_names = [n for n in zf.namelist() if n.lower().endswith((".glb", ".gltf"))]
                if not glb_names:
                    raise RuntimeError(f"ZIP contains no .glb/.gltf file: {src_path}")
                pbr_names = [n for n in glb_names if "pbr" in n.lower()]
                chosen = pbr_names[0] if pbr_names else glb_names[0]
                extracted = zf.extract(chosen, tmp)
                bpy.ops.import_scene.gltf(filepath=extracted)
    elif low.endswith((".glb", ".gltf")):
        bpy.ops.import_scene.gltf(filepath=src_path)
    elif low.endswith(".fbx"):
        bpy.ops.import_scene.fbx(filepath=src_path)
    elif low.endswith(".blend"):
        bpy.ops.wm.open_mainfile(filepath=src_path)
    else:
        raise ValueError(f"Unsupported input format: {src_path}")

    # Discard any pre-existing armatures/empties/lights/cameras so we build cleanly on Master_Rig
    meshes = [o for o in bpy.data.objects if o.type == "MESH" and len(o.data.vertices) > 0]
    if not meshes:
        raise RuntimeError(f"No valid MESH objects found in {src_path}")

    for obj in list(bpy.data.objects):
        if obj.type != "MESH":
            bpy.data.objects.remove(obj, do_unlink=True)

    bpy.ops.object.select_all(action="DESELECT")
    for m in meshes:
        m.parent = None
        m.modifiers.clear()
        m.vertex_groups.clear()
        if m.data.shape_keys:
            m.shape_key_clear()
        m.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    if len(meshes) > 1:
        bpy.ops.object.join()
    body = bpy.context.view_layer.objects.active
    body.name = f"AvatarBody_{preset}"
    if body.material_slots and body.material_slots[0].material is not None:
        body.material_slots[0].material.name = f"Mat_Avatar_{preset}"
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    return body


def _trace_image_node(socket, visited=None):
    if socket is None or not socket.is_linked:
        return None
    if visited is None:
        visited = set()
    for link in socket.links:
        node = link.from_node
        if node in visited:
            continue
        visited.add(node)
        if node.type == "TEX_IMAGE" and node.image is not None:
            return node.image
        for inp in node.inputs:
            found = _trace_image_node(inp, visited)
            if found is not None:
                return found
    return None


def _save_image_2k_png(img, out_png: str) -> None:
    import bpy
    w, h = int(img.size[0]), int(img.size[1])
    if w > 2048 or h > 2048:
        scale = 2048.0 / max(w, h)
        img.scale(max(1, int(round(w * scale))), max(1, int(round(h * scale))))
    img.filepath_raw = out_png
    img.file_format = "PNG"
    img.save()


def _preserve_pbr_textures(mesh, textures_dir: Optional[str], preset: str) -> List[str]:
    import bpy
    import numpy as np

    saved: List[str] = []
    if not textures_dir:
        return saved
    os.makedirs(textures_dir, exist_ok=True)

    albedo_img = None
    normal_img = None
    rough_img = None
    metal_img = None

    for slot in mesh.material_slots:
        mat = slot.material
        if not mat or not mat.use_nodes:
            continue
        bsdf = next((n for n in mat.node_tree.nodes if n.type == "BSDF_PRINCIPLED"), None)
        if bsdf is not None:
            albedo_img = albedo_img or _trace_image_node(bsdf.inputs.get("Base Color"))
            normal_img = normal_img or _trace_image_node(bsdf.inputs.get("Normal"))
            rough_img = rough_img or _trace_image_node(bsdf.inputs.get("Roughness"))
            metal_img = metal_img or _trace_image_node(bsdf.inputs.get("Metallic"))

    # Fallback by image name if socket traversal missed anything
    for slot in mesh.material_slots:
        mat = slot.material
        if not mat or not mat.use_nodes:
            continue
        for node in mat.node_tree.nodes:
            if node.type != "TEX_IMAGE" or node.image is None:
                continue
            nm = node.image.name.lower()
            if albedo_img is None and ("base" in nm or "albedo" in nm or "diff" in nm or "color" in nm):
                albedo_img = node.image
            elif normal_img is None and ("norm" in nm or "bump" in nm):
                normal_img = node.image
            elif rough_img is None and ("rough" in nm or "orm" in nm or "metal" in nm):
                rough_img = node.image

    if albedo_img is not None:
        out_albedo = os.path.join(textures_dir, f"Avatar_{preset}_albedo.png")
        try:
            _save_image_2k_png(albedo_img, out_albedo)
            saved.append(out_albedo)
        except Exception as exc:
            print(f"  [WARN] Could not save albedo: {exc}")

    if normal_img is not None:
        out_normal = os.path.join(textures_dir, f"Avatar_{preset}_normal.png")
        try:
            _save_image_2k_png(normal_img, out_normal)
            saved.append(out_normal)
        except Exception as exc:
            print(f"  [WARN] Could not save normal: {exc}")

    # Convert glTF MetallicRoughness (G=Roughness, B=Metallic) -> Unity _MetallicGlossMap (R=Metal, A=1-Rough)
    src_mr = rough_img or metal_img
    if src_mr is not None:
        out_ms = os.path.join(textures_dir, f"Avatar_{preset}_metallic_smoothness.png")
        try:
            w, h = int(src_mr.size[0]), int(src_mr.size[1])
            if w > 0 and h > 0:
                if w > 2048 or h > 2048:
                    scale = 2048.0 / max(w, h)
                    src_mr.scale(max(1, int(round(w * scale))), max(1, int(round(h * scale))))
                    w, h = int(src_mr.size[0]), int(src_mr.size[1])
                px = np.empty(w * h * 4, dtype=np.float32)
                src_mr.pixels.foreach_get(px)
                px = px.reshape((h, w, 4))
                if rough_img is not None and metal_img is not None and rough_img == metal_img:
                    # Standard glTF packed ORM/MR texture: G = roughness, B = metallic
                    rough = px[:, :, 1]
                    metal = px[:, :, 2]
                else:
                    rough = px[:, :, 1] if rough_img is not None else np.full((h, w), 0.65, dtype=np.float32)
                    if metal_img is not None and metal_img != rough_img and int(metal_img.size[0]) == w and int(metal_img.size[1]) == h:
                        mpx = np.empty(w * h * 4, dtype=np.float32)
                        metal_img.pixels.foreach_get(mpx)
                        metal = mpx.reshape((h, w, 4))[:, :, 2]
                    else:
                        metal = px[:, :, 2] if metal_img is not None else np.zeros((h, w), dtype=np.float32)
                smooth = np.clip(1.0 - rough, 0.0, 1.0)
                metal = np.clip(metal, 0.0, 1.0)
                out_px = np.empty((h, w, 4), dtype=np.float32)
                out_px[:, :, 0] = metal
                out_px[:, :, 1] = metal
                out_px[:, :, 2] = metal
                out_px[:, :, 3] = smooth
                ms_img = bpy.data.images.new(f"Avatar_{preset}_MS", width=w, height=h, alpha=True)
                ms_img.colorspace_settings.name = "Non-Color"
                ms_img.pixels.foreach_set(out_px.ravel())
                ms_img.filepath_raw = out_ms
                ms_img.file_format = "PNG"
                ms_img.save()
                bpy.data.images.remove(ms_img)
                saved.append(out_ms)
        except Exception as exc:
            print(f"  [WARN] Could not build metallic_smoothness: {exc}")

    return saved


def _count_triangles(mesh) -> int:
    return sum(max(1, len(p.vertices) - 2) for p in mesh.data.polygons)


def _clean_and_normalize_macro_transform(mesh, target_height: float, trunk_center_fn, ground_fn) -> None:
    import bmesh
    import bpy
    import numpy as np

    # Weld tiny micro-gaps (preserving UV seams via remove_doubles threshold 0.0005m)
    bm = bmesh.new()
    bm.from_mesh(mesh.data)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.0005)
    bm.normal_update()
    bm.to_mesh(mesh.data)
    bm.free()
    mesh.data.update()

    n = len(mesh.data.vertices)
    co = np.empty(n * 3, dtype=np.float64)
    mesh.data.vertices.foreach_get("co", co)
    co = co.reshape((n, 3))

    # Ensure character faces -Y (standard Mixamo / Blender front)
    zmin = float(co[:, 2].min())
    zmax = float(co[:, 2].max())
    raw_h = max(0.05, zmax - zmin)
    scale = target_height / raw_h

    cx, cy = trunk_center_fn(co, zmin, raw_h, scale)
    co[:, 0] = (co[:, 0] - cx) * scale
    co[:, 1] = (co[:, 1] - cy) * scale
    co[:, 2] = (co[:, 2] - zmin) * scale

    mesh.data.vertices.foreach_set("co", co.astype(np.float32).ravel())
    mesh.data.update()
    ground_fn(mesh)


def _conform_body_with_rigid_head_lock(mesh, arm, target_height: float, jf: Dict[str, float], neck_z: float) -> Dict[str, Any]:
    """
    Conform body vertices strictly BELOW Neck base to canonical Master proportions while locking
    100% of vertices above Neck base as a rigid translation block (ZERO facial/hair distortion).
    """
    import numpy as np

    n = len(mesh.data.vertices)
    co = np.empty(n * 3, dtype=np.float64)
    mesh.data.vertices.foreach_get("co", co)
    co = co.reshape((n, 3))

    head_mask = co[:, 2] >= neck_z
    body_mask = ~head_mask

    # Measure current trunk shoulder & hip widths below neck and smoothly align to Master template
    canon_hips_z = jf["hips_z"] * target_height
    canon_sh_z = jf["shoulder_z"] * target_height
    canon_crotch_z = jf["crotch_z"] * target_height

    # 1. Center entire character cleanly on X=0 via pure rigid X translation (ZERO step seam at neck, 100% rigid head!)
    torso_band = body_mask & (co[:, 2] > canon_crotch_z) & (co[:, 2] < neck_z - 0.04) & (np.abs(co[:, 0]) < 0.24)
    trunk_x_shift = float(np.median(co[torso_band, 0])) if np.sum(torso_band) > 50 else 0.0
    if abs(trunk_x_shift) > 1e-5:
        co[:, 0] -= trunk_x_shift

    # 2. Gentle body-only conformance strictly below neck_z (clamped +/-5% max to match Master shoulder anchor without distorting anatomy)
    feather = np.clip((neck_z - co[:, 2]) / 0.045, 0.0, 1.0)
    feather = feather * feather * (3.0 - 2.0 * feather)
    feather[head_mask] = 0.0

    sh_band = body_mask & (np.abs(co[:, 2] - canon_sh_z) < 0.05) & (np.abs(co[:, 0]) > 0.08) & (np.abs(co[:, 0]) < 0.28)
    scale_x_applied = 1.0
    if np.sum(sh_band) > 40:
        cur_sh_half = float(np.percentile(np.abs(co[sh_band, 0]), 90.0))
        left_arm = arm.data.bones.get("mixamorig:LeftArm")
        target_sh_half = (abs(float((arm.matrix_world @ left_arm.head_local).x)) + 0.032) if left_arm else (0.128 * target_height)
        if cur_sh_half > 0.10:
            raw_ratio = target_sh_half / cur_sh_half
            scale_x_applied = max(0.95, min(1.05, raw_ratio))
            trunk_core = np.exp(-((co[:, 2] - canon_sh_z) / 0.26) ** 2) * feather
            co[:, 0] = co[:, 0] * (1.0 + (scale_x_applied - 1.0) * trunk_core)

    mesh.data.vertices.foreach_set("co", co.astype(np.float32).ravel())
    mesh.data.update()

    return {
        "neck_z_m": round(neck_z, 4),
        "locked_head_vertices": int(np.sum(head_mask)),
        "conformed_body_vertices": int(np.sum(body_mask)),
        "shoulder_x_conformance_scale": round(scale_x_applied, 4),
        "rigid_head_shift_x_m": round(-trunk_x_shift, 5),
    }


def _postprocess_boneheat_modular_skinning(
    mesh,
    arm,
    deform_bones: Tuple[str, ...],
    target_height: float,
    jf: Dict[str, float],
) -> Dict[str, Any]:
    """
    Post-process Volumetric Bone Heat (ARMATURE_AUTO) weights:
      - 8-pass topology Laplacian smoothing in the 11cm shoulder-capsule transition zone
        (eliminates sharp deltoid/clavicle folds during the A-Pose -> -4° lift);
      - Rigid Head Lock above Neck base (zero facial distortion);
      - Strict Leg Sagittal Barrier (|X| > 0.015m below crotch zeros opposite leg weights);
      - Limit Total = 4, Clean = 0.01, exact normalization to 1.0.
    """
    import bmesh
    import numpy as np

    me = mesh.data
    n = len(me.vertices)
    V = np.empty(n * 3, dtype=np.float64)
    me.vertices.foreach_get("co", V)
    V = V.reshape((n, 3))

    deform_set = set(deform_bones)
    bone_names = [b for b in deform_bones if b in arm.data.bones]
    b_idx = {nm: i for i, nm in enumerate(bone_names)}
    num_bones = len(bone_names)

    vg_to_col: Dict[int, int] = {}
    for vg in mesh.vertex_groups:
        if vg.name in b_idx:
            vg_to_col[vg.index] = b_idx[vg.name]

    W = np.zeros((n, num_bones), dtype=np.float64)
    for v in me.vertices:
        for g in v.groups:
            col = vg_to_col.get(g.group)
            if col is not None:
                W[v.index, col] = g.weight

    # Build vertex adjacency for smooth shoulder-seam weight diffusion
    bm = bmesh.new()
    bm.from_mesh(me)
    bm.verts.ensure_lookup_table()
    adj: List[List[int]] = [[] for _ in range(n)]
    for e in bm.edges:
        a = e.verts[0].index
        b = e.verts[1].index
        adj[a].append(b)
        adj[b].append(a)
    bm.free()

    raw_neck_z = float((arm.matrix_world @ arm.data.bones["mixamorig:Neck"].head_local).z) if "mixamorig:Neck" in arm.data.bones else jf["neck_z"] * target_height
    neck_lock_z = max(raw_neck_z + 0.045, jf["neck_z"] * target_height)
    crotch_z = jf["crotch_z"] * target_height

    # Normalize raw bone heat weights before shoulder smoothing
    rs0 = W.sum(axis=1, keepdims=True)
    zero0 = np.where(rs0[:, 0] < 1e-8)[0]
    if len(zero0) > 0:
        hips_i = b_idx.get("mixamorig:Hips", 0)
        W[zero0, hips_i] = 1.0
        rs0 = W.sum(axis=1, keepdims=True)
    W = W / np.where(rs0 > 1e-12, rs0, 1.0)

    # 8-pass Laplacian weight smoothing ONLY around LeftArm/RightArm shoulder sockets (radius 11.5cm, below anatomical neck)
    sh_pts = []
    for sb in ("mixamorig:LeftArm", "mixamorig:RightArm"):
        if sb in arm.data.bones:
            sh_pts.append(np.array(arm.matrix_world @ arm.data.bones[sb].head_local, dtype=np.float64))
    if sh_pts:
        near_sh = np.zeros(n, dtype=bool)
        for sp in sh_pts:
            near_sh |= (np.linalg.norm(V - sp, axis=1) < 0.115)
        near_sh &= (V[:, 2] < neck_lock_z)
        sh_idx = np.where(near_sh)[0]
        for _ in range(8):
            W_next = W.copy()
            for vi in sh_idx:
                nbrs = adj[int(vi)]
                if not nbrs:
                    continue
                acc = W[int(vi)] * 0.45
                inv_k = 0.55 / len(nbrs)
                for nb in nbrs:
                    acc = acc + W[nb] * inv_k
                W_next[int(vi)] = acc
            W = W_next

    # Rigid head dominance strictly above anatomical neck & inside head/neck cylinder (NEVER touches deltoids/shoulders!)
    head_idx = b_idx.get("mixamorig:Head")
    neck_idx = b_idx.get("mixamorig:Neck")
    if head_idx is not None:
        pure_head = (V[:, 2] >= (neck_lock_z + 0.050)) | ((V[:, 2] >= (neck_lock_z + 0.015)) & (np.abs(V[:, 0]) < 0.115))
        W[pure_head, :] = 0.0
        W[pure_head, head_idx] = 1.0
        if neck_idx is not None:
            neck_blend = (V[:, 2] >= (neck_lock_z - 0.025)) & (~pure_head) & (np.abs(V[:, 0]) < 0.115)
            alpha = np.clip((V[neck_blend, 2] - (neck_lock_z - 0.025)) / 0.040, 0.0, 1.0)
            W[neck_blend, :] = 0.0
            W[neck_blend, head_idx] = alpha
            W[neck_blend, neck_idx] = 1.0 - alpha

    # Strict Leg Sagittal Barrier inside leg corridor |X| < 0.30m below crotch
    in_leg_corridor = np.abs(V[:, 0]) < 0.30
    below_crotch_legs = (V[:, 2] < crotch_z) & in_leg_corridor
    left_leg_ids = [b_idx[b] for b in ("mixamorig:LeftUpLeg", "mixamorig:LeftLeg", "mixamorig:LeftFoot", "mixamorig:LeftToeBase") if b in b_idx]
    right_leg_ids = [b_idx[b] for b in ("mixamorig:RightUpLeg", "mixamorig:RightLeg", "mixamorig:RightFoot", "mixamorig:RightToeBase") if b in b_idx]
    for r_i in right_leg_ids:
        W[below_crotch_legs & (V[:, 0] > SAGITTAL_BARRIER_X), r_i] = 0.0
    for l_i in left_leg_ids:
        W[below_crotch_legs & (V[:, 0] < -SAGITTAL_BARRIER_X), l_i] = 0.0

    # Clean < 0.01, Limit Total = 4, exact normalization to 1.0
    W = _enforce_limit4_and_clean(W, MAX_BONE_INFLUENCES, CLEAN_WEIGHT_THRESHOLD)

    mesh.vertex_groups.clear()
    for name in bone_names:
        vg = mesh.vertex_groups.new(name=name)
        col = W[:, b_idx[name]]
        nz = np.where(col > 0.0)[0]
        for vi in nz:
            vg.add([int(vi)], float(col[vi]), "REPLACE")

    return {
        "bones_bound": num_bones,
        "solver": "volumetric_bone_heat_pde",
        "geodesic_arms": True,
        "euc_arm_used": False,
        "sagittal_barrier_x_m": SAGITTAL_BARRIER_X,
        "limit_total": MAX_BONE_INFLUENCES,
        "clean_threshold": CLEAN_WEIGHT_THRESHOLD,
        "max_influences_observed": int(np.max(np.sum(W > 0.0, axis=1))),
    }


def _relax_post_bake_deltoid_cap(mesh, arm) -> None:
    """
    Gently smooth ONLY the tiny top-of-deltoid shoulder fold (within 8.5cm of LeftArm/RightArm head,
    strictly below anatomical neck) after the A-Pose -> -4° bake, preserving face/neck/chest/arms 100%.
    """
    import bmesh
    import numpy as np

    me = mesh.data
    n = len(me.vertices)
    V = np.empty(n * 3, dtype=np.float64)
    me.vertices.foreach_get("co", V)
    V = V.reshape((n, 3))

    sh_pts = []
    for sb in ("mixamorig:LeftArm", "mixamorig:RightArm"):
        if sb in arm.data.bones:
            sh_pts.append(np.array(arm.matrix_world @ arm.data.bones[sb].head_local, dtype=np.float64))
    if not sh_pts:
        return

    raw_neck_z = float((arm.matrix_world @ arm.data.bones["mixamorig:Neck"].head_local).z) if "mixamorig:Neck" in arm.data.bones else 1.45
    neck_ceil_z = raw_neck_z + 0.055

    # Smooth feather weight 0..1 ONLY on the top/outer deltoid cap fold (radius 8.5cm around shoulder joint)
    relax_w = np.zeros(n, dtype=np.float64)
    for sp in sh_pts:
        d = np.linalg.norm(V - sp, axis=1)
        w = np.clip((0.085 - d) / 0.045, 0.0, 1.0)
        w = w * w * (3.0 - 2.0 * w)
        z_ok = np.clip((V[:, 2] - (sp[2] - 0.025)) / 0.035, 0.0, 1.0)
        relax_w = np.maximum(relax_w, w * z_ok)
    # Never touch neck, face, or central collar
    relax_w[(V[:, 2] >= neck_ceil_z) | (np.abs(V[:, 0]) < 0.115)] = 0.0

    active = np.where(relax_w > 0.01)[0]
    if len(active) == 0:
        return

    bm = bmesh.new()
    bm.from_mesh(me)
    bm.verts.ensure_lookup_table()
    adj: List[List[int]] = [[] for _ in range(n)]
    for e in bm.edges:
        a = e.verts[0].index
        b = e.verts[1].index
        adj[a].append(b)
        adj[b].append(a)
    bm.free()

    # 6-pass Taubin (lambda/mu) volume-preserving smooth so the deltoid stays plump & sculpted without pinching!
    for _ in range(6):
        for factor in (0.42, -0.40):
            V_new = V.copy()
            for vi in active:
                nbrs = adj[int(vi)]
                if not nbrs:
                    continue
                avg = V[nbrs].mean(axis=0)
                V_new[int(vi)] = V[int(vi)] + (avg - V[int(vi)]) * (factor * relax_w[int(vi)])
            V = V_new

    me.vertices.foreach_set("co", V.astype(np.float32).ravel())
    me.update()


def _build_geodesic_modular_skinning(
    mesh,
    arm,
    deform_bones: Tuple[str, ...],
    target_height: float,
    jf: Dict[str, float],
) -> Dict[str, Any]:
    """
    Compute clean modular skinning weights:
      - 100% geodesic distance along connected mesh topology for arms/hands (ZERO euc_arm!).
      - Strict sagittal leg barrier: |X| > 0.015m below crotch zeros opposite leg weights.
      - Limit Total = 4 influences per vertex, Clean threshold = 0.01, exact normalization to 1.0.
    """
    import bmesh
    import numpy as np

    bm = bmesh.new()
    bm.from_mesh(mesh.data)
    bm.verts.ensure_lookup_table()
    n = len(bm.verts)
    V = np.array([[v.co.x, v.co.y, v.co.z] for v in bm.verts], dtype=np.float64)

    # Build sparse edge adjacency list with Euclidean edge lengths for exact Dijkstra geodesic distances
    adj: List[List[Tuple[int, float]]] = [[] for _ in range(n)]
    for e in bm.edges:
        a = e.verts[0].index
        b = e.verts[1].index
        d = float(np.linalg.norm(V[a] - V[b]))
        adj[a].append((b, d))
        adj[b].append((a, d))
    bm.free()

    # Collect world-space bone segments (head -> tail)
    bone_names = [b for b in deform_bones if b in arm.data.bones]
    b_idx = {name: i for i, name in enumerate(bone_names)}
    num_bones = len(bone_names)
    segs: Dict[str, Tuple[np.ndarray, np.ndarray]] = {}
    for name in bone_names:
        b = arm.data.bones[name]
        h = np.array(arm.matrix_world @ b.head_local, dtype=np.float64)
        t = np.array(arm.matrix_world @ b.tail_local, dtype=np.float64)
        segs[name] = (h, t)

    def _dijkstra(seed_indices: Sequence[int], max_dist: float = 1.60) -> np.ndarray:
        dist = np.full(n, 1e6, dtype=np.float64)
        pq: List[Tuple[float, int]] = []
        for s in seed_indices:
            si = int(s)
            if 0 <= si < n:
                dist[si] = 0.0
                heapq.heappush(pq, (0.0, si))
        while pq:
            d, u = heapq.heappop(pq)
            if d > dist[u] or d > max_dist:
                continue
            for v, w in adj[u]:
                nd = d + w
                if nd < dist[v] and nd <= max_dist:
                    dist[v] = nd
                    heapq.heappush(pq, (nd, v))
        return dist

    def _point_to_seg_dist(pts: np.ndarray, a: np.ndarray, b: np.ndarray) -> Tuple[np.ndarray, np.ndarray]:
        ab = b - a
        denom = float(np.dot(ab, ab))
        if denom < 1e-10:
            return np.linalg.norm(pts - a, axis=1), np.zeros(len(pts), dtype=np.float64)
        t = np.clip(((pts - a) @ ab) / denom, 0.0, 1.0)
        closest = a + np.outer(t, ab)
        return np.linalg.norm(pts - closest, axis=1), t

    # Anatomical arm-capsule envelope per side (prevents geodesic bleed onto ribcage/chest during A-Pose -> T-Pose lift!)
    arm_envelope_gate: Dict[str, np.ndarray] = {}
    arm_core_mask: Dict[str, np.ndarray] = {}
    for side_name, side_sign in (("Left", 1.0), ("Right", -1.0)):
        if f"mixamorig:{side_name}Arm" not in segs or f"mixamorig:{side_name}ForeArm" not in segs or f"mixamorig:{side_name}Hand" not in segs:
            continue
        sh = segs[f"mixamorig:{side_name}Arm"][0]
        el = segs[f"mixamorig:{side_name}ForeArm"][0]
        wr = segs[f"mixamorig:{side_name}Hand"][0]
        ht = segs[f"mixamorig:{side_name}Hand"][1]
        hv = ht - wr
        hlen = float(np.linalg.norm(hv))
        hdir = hv / max(hlen, 1e-8)
        hand_tip = wr + hdir * max(hlen + 0.16, 0.26)

        d0, u0 = _point_to_seg_dist(V, sh, el)
        d1, _ = _point_to_seg_dist(V, el, wr)
        d2, _ = _point_to_seg_dist(V, wr, hand_tip)
        d_stack = np.stack([d0, d1, d2], axis=1)
        k_star = np.argmin(d_stack, axis=1)
        d_perp = d_stack[np.arange(n), k_star]

        # Generous continuous radial gate around arm polyline (never clips elbows or fingers)
        r_max = np.where(k_star == 0, 0.140, np.where(k_star == 1, 0.160, 0.250))
        r_t = np.clip((r_max - d_perp) / 0.055, 0.0, 1.0)
        r_gate = r_t * r_t * (3.0 - 2.0 * r_t)

        # C1-continuous axilla (armpit) fold plane:
        # Normal tilted slightly upward-outward so the plane passes cleanly through the deltoid cap
        # at the top AND hugs the anatomical armpit crease at the bottom without ever cutting into the bicep or ribs!
        arm_vec = el - sh
        arm_dir = arm_vec / max(float(np.linalg.norm(arm_vec)), 1e-8)
        # Outward (+X for Left, -X for Right) plus slight upward tilt (+0.28 Z) so lower ribcage is strictly negative!
        n_axilla = np.array([side_sign * 0.96, 0.0, 0.28], dtype=np.float64)
        n_axilla /= np.linalg.norm(n_axilla)
        p_axilla = np.array([sh[0] + side_sign * 0.010, sh[1], sh[2] - 0.020], dtype=np.float64)

        s_axilla = (V - p_axilla) @ n_axilla
        # Smooth 7.5cm C1 ramp across the anatomical shoulder/axilla crease (ZERO hard jumps!)
        ax_t = np.clip((s_axilla + 0.015) / 0.075, 0.0, 1.0)
        ax_gate = ax_t * ax_t * (3.0 - 2.0 * ax_t)

        # Strictly zero far-below-armpit trunk/hips/legs (continuous vertical floor near torso only)
        side_x = V[:, 0] * side_sign
        sh_x = abs(float(sh[0]))
        med_t = np.clip(((sh_x + 0.085) - side_x) / 0.055, 0.0, 1.0)
        med_t = med_t * med_t * (3.0 - 2.0 * med_t)
        z_floor_med = float(sh[2]) - 0.125
        z_t = np.clip((V[:, 2] - z_floor_med) / 0.065, 0.0, 1.0)
        z_gate = z_t * z_t * (3.0 - 2.0 * z_t)
        # Only apply vertical trunk floor medially; distally (arm/forearm/hand) vertical gate = 1.0 smoothly!
        v_gate = 1.0 - med_t * (1.0 - z_gate)

        gate = r_gate * ax_gate * v_gate
        arm_envelope_gate[side_name] = gate
        arm_core_mask[side_name] = (gate > 0.65) & (d_perp < 0.095)

    # Geodesic seed sets for Left & Right arm chains (strictly topology-bound inside arm core!)
    arm_geo_dists: Dict[str, np.ndarray] = {}
    arm_chain_bones = (
        "mixamorig:LeftArm", "mixamorig:LeftForeArm", "mixamorig:LeftHand",
        "mixamorig:RightArm", "mixamorig:RightForeArm", "mixamorig:RightHand",
    )
    for ab in arm_chain_bones:
        if ab not in segs:
            continue
        side_name = "Left" if "Left" in ab else "Right"
        h, t = segs[ab]
        mid = 0.5 * (h + t)
        d_seg, _ = _point_to_seg_dist(V, h, t)
        core_ok = arm_core_mask.get(side_name, (V[:, 0] * (1.0 if side_name == "Left" else -1.0)) > 0.18)
        radius = 0.075 if "Hand" not in ab else 0.100
        seeds = np.where(core_ok & (d_seg < radius))[0]
        if len(seeds) < 4:
            masked_d = np.where(core_ok, np.linalg.norm(V - mid, axis=1), 1e6)
            seeds = np.argsort(masked_d)[:8]
        arm_geo_dists[ab] = _dijkstra(seeds, max_dist=1.15)

    # Compute dense weight matrix W (N, B)
    W = np.zeros((n, num_bones), dtype=np.float64)
    crotch_z = jf["crotch_z"] * target_height
    neck_z = segs["mixamorig:Neck"][0][2] if "mixamorig:Neck" in segs else jf["neck_z"] * target_height

    # Torso / Head / Legs / Arms base affinity
    for name in bone_names:
        idx = b_idx[name]
        h, t = segs[name]
        if name in arm_geo_dists:
            # 100% GEODESIC distance along arm topology, smoothly gated by anatomical axilla plane
            side_name = "Left" if "Left" in name else "Right"
            g = arm_geo_dists[name]
            sigma = 0.088 if "Hand" not in name else 0.095
            w = np.exp(-((g / sigma) ** 2))
            w[g > 0.65] = 0.0
            if side_name in arm_envelope_gate:
                w = w * arm_envelope_gate[side_name]
            W[:, idx] = w
        else:
            d, _ = _point_to_seg_dist(V, h, t)
            sigma = 0.095
            if "Head" in name or "Neck" in name:
                sigma = 0.085
            elif "Shoulder" in name:
                sigma = 0.068
            elif "Foot" in name or "Toe" in name:
                sigma = 0.065
            w = np.exp(-((d / sigma) ** 2))
            if "Shoulder" in name:
                sh_z = float(t[2])
                sh_t = np.clip((V[:, 2] - (sh_z - 0.085)) / 0.045, 0.0, 1.0)
                w = w * (sh_t * sh_t * (3.0 - 2.0 * sh_t))
            W[:, idx] = w

    # Smoothly attenuate non-arm weights by (1 - gate) so shoulder transitions cleanly without step discontinuities!
    non_arm_ids = [i for i, nm in enumerate(bone_names) if nm not in arm_chain_bones]
    total_arm_gate = np.zeros(n, dtype=np.float64)
    for side_name, g_arr in arm_envelope_gate.items():
        total_arm_gate = np.maximum(total_arm_gate, g_arr)
    torso_keep = np.clip(1.0 - total_arm_gate, 0.0, 1.0)
    for ni in non_arm_ids:
        W[:, ni] *= torso_keep

    # Guarantee every arm/hand vertex (gate > 0.5) has strictly non-zero geodesic arm bone weight
    for side_name in ("Left", "Right"):
        if side_name not in arm_envelope_gate:
            continue
        side_arm_bones = [b for b in arm_chain_bones if side_name in b and b in arm_geo_dists]
        if not side_arm_bones:
            continue
        side_arm_ids = [b_idx[b] for b in side_arm_bones]
        distal_idx = np.where(arm_envelope_gate[side_name] > 0.50)[0]
        if len(distal_idx) > 0:
            low_arm = distal_idx[W[distal_idx][:, side_arm_ids].sum(axis=1) < 1e-5]
            if len(low_arm) > 0:
                g_mat = np.stack([arm_geo_dists[b][low_arm] for b in side_arm_bones], axis=1)
                best_b = np.argmin(g_mat, axis=1)
                for r_i, v_i in enumerate(low_arm):
                    W[v_i, side_arm_ids[int(best_b[r_i])]] = 1.0

    # 4-pass Laplacian weight smoothing ONLY across the shoulder/armpit transition band (0.01 < gate < 0.99)
    # Guarantees silky-smooth C1 deformation under the arm with ZERO pinched triangles!
    seam_verts = np.where((total_arm_gate > 0.005) & (total_arm_gate < 0.995) & (V[:, 2] < neck_z - 0.01))[0]
    if len(seam_verts) > 0:
        # Normalize before smoothing
        rs0 = W.sum(axis=1, keepdims=True)
        W = W / np.where(rs0 > 1e-12, rs0, 1.0)
        for _ in range(4):
            W_new = W.copy()
            for vi in seam_verts:
                nbrs = adj[int(vi)]
                if not nbrs:
                    continue
                acc = W[int(vi)] * 0.50
                inv_k = 0.50 / len(nbrs)
                for nb, _ in nbrs:
                    acc = acc + W[nb] * inv_k
                W_new[int(vi)] = acc
            W = W_new

    # Rigid head dominance above neck_z (keeps facial geometry locked cleanly to Head/Neck)
    head_idx = b_idx.get("mixamorig:Head")
    neck_idx = b_idx.get("mixamorig:Neck")
    if head_idx is not None:
        pure_head = V[:, 2] >= (neck_z + 0.045)
        W[pure_head, :] = 0.0
        W[pure_head, head_idx] = 1.0
        if neck_idx is not None:
            neck_blend = (V[:, 2] >= neck_z) & (~pure_head)
            alpha = np.clip((V[neck_blend, 2] - neck_z) / 0.045, 0.0, 1.0)
            W[neck_blend, :] = 0.0
            W[neck_blend, head_idx] = alpha
            W[neck_blend, neck_idx] = 1.0 - alpha

    # Strict Leg Sagittal Barrier: |X| > 0.015m below crotch (inside leg corridor |X| < 0.30m) zeros opposite leg bones
    left_leg_ids = [b_idx[b] for b in ("mixamorig:LeftUpLeg", "mixamorig:LeftLeg", "mixamorig:LeftFoot", "mixamorig:LeftToeBase") if b in b_idx]
    right_leg_ids = [b_idx[b] for b in ("mixamorig:RightUpLeg", "mixamorig:RightLeg", "mixamorig:RightFoot", "mixamorig:RightToeBase") if b in b_idx]

    in_leg_corridor = np.abs(V[:, 0]) < 0.30
    below_crotch_legs = (V[:, 2] < crotch_z) & in_leg_corridor
    left_side = below_crotch_legs & (V[:, 0] > SAGITTAL_BARRIER_X)
    right_side = below_crotch_legs & (V[:, 0] < -SAGITTAL_BARRIER_X)
    for r_i in right_leg_ids:
        W[left_side, r_i] = 0.0
    for l_i in left_leg_ids:
        W[right_side, l_i] = 0.0

    # Also suppress torso/arm weights well below crotch INSIDE the leg corridor (never touching lowered A-Pose hands!)
    far_below_crotch_legs = (V[:, 2] < (crotch_z - 0.08)) & in_leg_corridor
    non_leg_ids = [i for i, nm in enumerate(bone_names) if i not in left_leg_ids and i not in right_leg_ids]
    for nl_i in non_leg_ids:
        W[far_below_crotch_legs, nl_i] = 0.0

    # Suppress arm bone leakage onto legs/pelvis inside the leg corridor (preserving lowered A-Pose hands at |X| >= 0.30m)
    arm_all_ids = [b_idx[b] for b in arm_chain_bones if b in b_idx]
    for a_i in arm_all_ids:
        W[below_crotch_legs, a_i] = 0.0

    # Guarantee every vertex has non-zero weight (fallback to nearest deform bone)
    row_sums = W.sum(axis=1)
    zero_rows = np.where(row_sums < 1e-8)[0]
    if len(zero_rows) > 0:
        hips_i = b_idx.get("mixamorig:Hips", 0)
        W[zero_rows, hips_i] = 1.0

    # Clean < 0.01, Limit Total = 4, and strictly renormalize to 1.0
    W = _enforce_limit4_and_clean(W, MAX_BONE_INFLUENCES, CLEAN_WEIGHT_THRESHOLD)

    # Write vertex groups cleanly onto mesh
    mesh.vertex_groups.clear()
    for name in bone_names:
        vg = mesh.vertex_groups.new(name=name)
        col = W[:, b_idx[name]]
        nz = np.where(col > 0.0)[0]
        for vi in nz:
            vg.add([int(vi)], float(col[vi]), "REPLACE")

    return {
        "bones_bound": num_bones,
        "geodesic_arms": True,
        "euc_arm_used": False,
        "sagittal_barrier_x_m": SAGITTAL_BARRIER_X,
        "limit_total": MAX_BONE_INFLUENCES,
        "clean_threshold": CLEAN_WEIGHT_THRESHOLD,
        "max_influences_observed": int(np.max(np.sum(W > 0.0, axis=1))),
    }


def _enforce_limit4_and_clean(W, max_influences: int = 4, clean_thresh: float = 0.01):
    import numpy as np

    n, b = W.shape
    # First normalize
    sums = W.sum(axis=1, keepdims=True)
    sums = np.where(sums > 1e-12, sums, 1.0)
    W = W / sums

    # Keep only top `max_influences` per row
    if b > max_influences:
        part = np.argpartition(-W, max_influences, axis=1)[:, max_influences:]
        rows = np.arange(n)[:, None]
        W[rows, part] = 0.0

    # Clean weights below threshold (except preserving largest bone if all fall below)
    max_col = np.argmax(W, axis=1)
    W[W < clean_thresh] = 0.0
    zero_after = W.sum(axis=1) < 1e-8
    if np.any(zero_after):
        W[zero_after, max_col[zero_after]] = 1.0

    sums = W.sum(axis=1, keepdims=True)
    return W / np.where(sums > 1e-12, sums, 1.0)


def _write_modular_vertex_colors(mesh, arm, target_height: float, jf: Dict[str, float]) -> Dict[str, Any]:
    """
    Write Vertex Color attribute 'Col' (RGBA):
      R = Torso, G = Arms, B = Legs,
      A = Clip zones (0.00 head/body, 0.35 hair above cranium, 0.70 hands/fingers, 1.00 feet/toes).
    """
    import numpy as np

    me = mesh.data
    n = len(me.vertices)
    V = np.empty(n * 3, dtype=np.float64)
    me.vertices.foreach_get("co", V)
    V = V.reshape((n, 3))

    vg_map = {vg.name: vg.index for vg in mesh.vertex_groups}

    def _sum_group_weights(names: Sequence[str]) -> np.ndarray:
        target_ids = {vg_map[nm] for nm in names if nm in vg_map}
        out = np.zeros(n, dtype=np.float64)
        if not target_ids:
            return out
        for v in me.vertices:
            acc = 0.0
            for g in v.groups:
                if g.group in target_ids:
                    acc += g.weight
            out[v.index] = min(1.0, acc)
        return out

    w_torso = _sum_group_weights(("mixamorig:Spine", "mixamorig:Spine1", "mixamorig:Spine2"))
    w_arms = _sum_group_weights((
        "mixamorig:LeftShoulder", "mixamorig:LeftArm", "mixamorig:LeftForeArm",
        "mixamorig:RightShoulder", "mixamorig:RightArm", "mixamorig:RightForeArm",
    ))
    w_hands = _sum_group_weights(("mixamorig:LeftHand", "mixamorig:RightHand"))
    w_legs = _sum_group_weights(("mixamorig:Hips", "mixamorig:LeftUpLeg", "mixamorig:LeftLeg", "mixamorig:RightUpLeg", "mixamorig:RightLeg"))
    w_feet = _sum_group_weights(("mixamorig:LeftFoot", "mixamorig:LeftToeBase", "mixamorig:RightFoot", "mixamorig:RightToeBase"))
    w_head = _sum_group_weights(("mixamorig:Head",))

    # Determine A-channel clip bands cleanly
    head_crown_z = jf["head_crown_z"] * target_height
    ankle_z = jf["ankle_z"] * target_height

    # Hair band: upper cranium shell (above forehead crown or upper back hair above ears)
    hair_mask = (w_head > 0.5) & ((V[:, 2] >= head_crown_z) | ((V[:, 2] >= head_crown_z - 0.065) & (V[:, 1] > 0.025)))
    hands_mask = w_hands >= 0.45
    feet_mask = (w_feet >= 0.45) | (V[:, 2] <= ankle_z + 0.015)

    alpha = np.full(n, ALPHA_BODY_GENERAL, dtype=np.float64)
    alpha[hair_mask] = ALPHA_HAIR_CROWN
    alpha[hands_mask] = ALPHA_HANDS
    alpha[feet_mask] = ALPHA_FEET

    # Create or replace CORNER BYTE_COLOR attribute "Col" (universal Unity FBX vertex color import)
    if "Col" in me.color_attributes:
        me.color_attributes.remove(me.color_attributes["Col"])
    col_attr = me.color_attributes.new(name="Col", type="BYTE_COLOR", domain="CORNER")

    vert_rgba = np.stack([
        np.clip(w_torso, 0.0, 1.0),
        np.clip(w_arms, 0.0, 1.0),
        np.clip(w_legs, 0.0, 1.0),
        np.clip(alpha, 0.0, 1.0),
    ], axis=1)

    loops_n = len(me.loops)
    loop_verts = np.empty(loops_n, dtype=np.int32)
    me.loops.foreach_get("vertex_index", loop_verts)
    loop_colors = vert_rgba[loop_verts].astype(np.float32).ravel()
    col_attr.data.foreach_set("color", loop_colors)
    me.update()

    return {
        "attribute": "Col",
        "torso_verts": int(np.sum(w_torso > 0.3)),
        "arms_verts": int(np.sum(w_arms > 0.3)),
        "legs_verts": int(np.sum(w_legs > 0.3)),
        "hair_clip_verts": int(np.sum(hair_mask)),
        "hands_clip_verts": int(np.sum(hands_mask)),
        "feet_clip_verts": int(np.sum(feet_mask)),
    }


def _generate_shrink_shape_keys(mesh, arm) -> Dict[str, Any]:
    """
    Create Basis + 5 BlendShapes (Shrink_Torso, Shrink_Arms, Shrink_Hands, Shrink_Legs, Shrink_Feet)
    retracting vertices 2.5-3.2cm toward their bone axis with safe radius clamping (<=42% local radius)
    so thin extremities never self-intersect.
    """
    import numpy as np

    me = mesh.data
    n = len(me.vertices)
    V = np.empty(n * 3, dtype=np.float64)
    me.vertices.foreach_get("co", V)
    V = V.reshape((n, 3))

    if me.shape_keys:
        mesh.shape_key_clear()
    mesh.shape_key_add(name="Basis", from_mix=False)

    vg_map = {vg.name: vg.index for vg in mesh.vertex_groups}
    zone_bones: Dict[str, Tuple[str, ...]] = {
        "Shrink_Torso": ("mixamorig:Spine", "mixamorig:Spine1", "mixamorig:Spine2"),
        "Shrink_Arms": (
            "mixamorig:LeftShoulder", "mixamorig:LeftArm", "mixamorig:LeftForeArm",
            "mixamorig:RightShoulder", "mixamorig:RightArm", "mixamorig:RightForeArm",
        ),
        "Shrink_Hands": ("mixamorig:LeftHand", "mixamorig:RightHand"),
        "Shrink_Legs": ("mixamorig:Hips", "mixamorig:LeftUpLeg", "mixamorig:LeftLeg", "mixamorig:RightUpLeg", "mixamorig:RightLeg"),
        "Shrink_Feet": ("mixamorig:LeftFoot", "mixamorig:LeftToeBase", "mixamorig:RightFoot", "mixamorig:RightToeBase"),
    }

    bone_segs: Dict[str, Tuple[np.ndarray, np.ndarray]] = {}
    for b in arm.data.bones:
        h = np.array(arm.matrix_world @ b.head_local, dtype=np.float64)
        t = np.array(arm.matrix_world @ b.tail_local, dtype=np.float64)
        bone_segs[b.name] = (h, t)

    stats: Dict[str, Any] = {}
    for sk_name in SHRINK_SHAPE_KEYS:
        sk = mesh.shape_key_add(name=sk_name, from_mix=False)
        target_depth = SHRINK_DEPTH_METERS[sk_name]
        bnames = [b for b in zone_bones[sk_name] if b in vg_map and b in bone_segs]
        target_gids = {vg_map[b]: b for b in bnames}

        deformed = V.copy()
        moved_count = 0
        max_disp = 0.0

        for v in me.vertices:
            vi = v.index
            total_w = 0.0
            dom_bone = None
            dom_w = 0.0
            for g in v.groups:
                if g.group in target_gids:
                    total_w += g.weight
                    if g.weight > dom_w:
                        dom_w = g.weight
                        dom_bone = target_gids[g.group]
            if total_w < 0.05 or dom_bone is None:
                continue

            a, b_end = bone_segs[dom_bone]
            ab = b_end - a
            denom = float(np.dot(ab, ab))
            t_param = float(np.clip(np.dot(V[vi] - a, ab) / max(denom, 1e-10), 0.0, 1.0))
            axis_pt = a + t_param * ab
            radial = V[vi] - axis_pt
            r_len = float(np.linalg.norm(radial))
            if r_len < 1e-4:
                continue

            # Never retract more than 42% of local radial distance (zero self-intersection on wrists/fingers/ankles)
            safe_shrink = min(target_depth * min(1.0, total_w), r_len * 0.42)
            deformed[vi] = V[vi] - (radial / r_len) * safe_shrink
            moved_count += 1
            if safe_shrink > max_disp:
                max_disp = safe_shrink

        sk.data.foreach_set("co", deformed.astype(np.float32).ravel())
        sk.value = 0.0
        stats[sk_name] = {"moved_verts": moved_count, "max_shrink_cm": round(max_disp * 100.0, 2)}

    me.update()
    return stats


def _render_four_view_verification(mesh, arm, out_png: str, preset: str) -> None:
    """Render 4-view verification sheet (Front, Back, Left, Right) using arcana_pipeline studio lighting."""
    try:
        from arcana_pipeline.diagnostics import render_six_view_sheet

        os.makedirs(os.path.dirname(os.path.abspath(out_png)), exist_ok=True)
        render_six_view_sheet(
            mesh,
            arm,
            out_png=out_png,
            textures_dir=None,
            class_stem=f"Avatar_{preset}",
            mode="rest",
            samples=12,
            res=(400, 560),
        )
        print(f"  [RENDER] Verification sheet written to {out_png}")
    except Exception as exc:
        print(f"  [WARN] Verification render skipped ({exc})")


def main(argv: Optional[Sequence[str]] = None) -> int:
    args = parse_args(argv)
    _run_blender_pipeline(args)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
