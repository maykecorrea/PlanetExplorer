"""
PLANET DISCOVER — 38-Piece 3D Equipment Normalization, Anatomical Fitting V2 & Clean Bone-Whitelist Skinning Pipeline.

Completely re-engineered V2 fitting & rigging logic:
  - True bare-body anatomical measurements (excludes hair buns/ponytails & outstretched arms so helmets never
    become 38cm beach balls and chestplates never become 45cm deep boxes).
  - Proportional, aspect-ratio-preserving scaling for all 5 slots (Headpiece, Armor, LegShinKnee, Feet, Gloves).
  - Strict per-slot bone-whitelist & analytical rigging:
      * Headpiece   -> 100% rigid Head (zero neck/shoulder wobble)
      * Armor       -> Hips / Spine / Spine1 / Spine2 (+ gentle <=0.16 Shoulder cap only); ZERO LeftArm/RightArm,
                       ZERO Head/Neck, ZERO Thigh contamination on rigid chestplates (eliminates armpit tearing
                       and collar twisting when arms drop 70 deg into Idle pose!). Skirt/long coats softly blend
                       UpLeg below Hips with sagittal barrier.
      * LegShinKnee -> Hips / Spine / LeftUpLeg..LeftFoot / RightUpLeg..RightFoot + strict sagittal barrier +
                       subtle lower-shin boot-tuck taper.
      * Feet        -> 100% symmetric L/R boots seated flush at Z=0.000m, analytical Leg/Foot/ToeBase skinning.
      * Gloves      -> 100% symmetric L/R sleek gauntlets aligned to ForeArm->Hand axis, analytical ForeArm/Hand skinning.

Supports two input modes:
  1. Default (from raw GLBs in --plan): decimates, exports display `<key>.fbx` + `<key>_M.fbx` + `<key>_F.fbx`.
  2. Fast refit (`--from-display`): loads clean decimated `Game/Assets/Resources/Models/Equipment/<key>.fbx`
     and regenerates `<key>_M.fbx` + `<key>_F.fbx` for all 38 items in ~20 seconds while preserving existing `.meta` GUIDs!

Usage:
  blender --background --python BlenderSource/Scripts/process_38_equipment_pack.py -- \
    --plan <path/to/equipment_38_plan.json> [--from-display] [--only eq_t1_md_explorador,...]
"""

from __future__ import annotations

import argparse
import json
import math
import os
import sys
import time
from typing import Any, Dict, List, Optional, Tuple

import bmesh
import bpy
import mathutils
import numpy as np

REPO_ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
AVATAR_M_FBX = os.path.join(REPO_ROOT, "Game/Assets/Resources/Models/Characters/Avatars/Avatar_M01.fbx")
AVATAR_F_FBX = os.path.join(REPO_ROOT, "Game/Assets/Resources/Models/Characters/Avatars/Avatar_F01.fbx")
OUT_MODEL_DIR = os.path.join(REPO_ROOT, "Game/Assets/Resources/Models/Equipment")
TEX_DIR = os.path.join(REPO_ROOT, "Game/Assets/Resources/Textures/Equipment")


def parse_args():
    argv = sys.argv[sys.argv.index("--") + 1 :] if "--" in sys.argv else []
    p = argparse.ArgumentParser()
    p.add_argument("--plan", required=True)
    p.add_argument("--from-display", action="store_true",
                   help="Load already-decimated <file_key>.fbx display meshes to refit _M and _F rapidly.")
    p.add_argument("--only", default="")
    p.add_argument("--start", type=int, default=0)
    p.add_argument("--end", type=int, default=999)
    return p.parse_args(argv)


def import_and_decimate_glb(glb_path: str, file_key: str, target_tris: int, preserve_materials: bool) -> bpy.types.Object:
    bpy.ops.import_scene.gltf(filepath=glb_path)
    meshes = [o for o in bpy.data.objects if o.type == "MESH" and len(o.data.vertices) > 0]
    if not meshes:
        raise RuntimeError(f"No mesh in {glb_path}")

    bpy.ops.object.select_all(action="DESELECT")
    for m in meshes:
        wm = m.matrix_world.copy()
        m.parent = None
        m.matrix_world = wm
        m.modifiers.clear()
        m.vertex_groups.clear()
        m.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    if len(meshes) > 1:
        bpy.ops.object.join()
    obj = bpy.context.view_layer.objects.active
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

    for o in list(bpy.data.objects):
        if o != obj and o.type not in ("ARMATURE", "MESH"):
            bpy.data.objects.remove(o, do_unlink=True)

    obj.name = file_key
    obj.data.name = file_key + "_Mesh"

    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-4)
    loose_pre = [v for v in bm.verts if not v.link_faces]
    if loose_pre:
        bmesh.ops.delete(bm, geom=loose_pre, context="VERTS")
    bm.to_mesh(obj.data)
    bm.free()
    obj.data.update()

    orig_tris = sum(max(1, len(p.vertices) - 2) for p in obj.data.polygons)
    if orig_tris > int(target_tris * 1.15):
        mod = obj.modifiers.new("Decimate", "DECIMATE")
        mod.decimate_type = "COLLAPSE"
        mod.ratio = max(0.004, min(1.0, float(target_tris) / float(orig_tris)))
        mod.use_collapse_triangulate = True
        bpy.context.view_layer.objects.active = obj
        bpy.ops.object.modifier_apply(modifier=mod.name)

    bm2 = bmesh.new()
    bm2.from_mesh(obj.data)
    loose_post = [v for v in bm2.verts if not v.link_faces]
    if loose_post:
        bmesh.ops.delete(bm2, geom=loose_post, context="VERTS")
    bm2.to_mesh(obj.data)
    bm2.free()
    obj.data.update()

    obj.data.polygons.foreach_set("use_smooth", [True] * len(obj.data.polygons))

    if not preserve_materials:
        wire_external_pbr_material(obj, file_key)
    else:
        for mat in obj.data.materials:
            if mat and mat.use_nodes:
                bsdf = next((n for n in mat.node_tree.nodes if n.type == "BSDF_PRINCIPLED"), None)
                if bsdf and any(k in mat.name.lower() for k in ("aster", "starlight", "violet", "indigo", "iolite")):
                    bc = bsdf.inputs["Base Color"].default_value
                    if "Emission Color" in bsdf.inputs:
                        bsdf.inputs["Emission Color"].default_value = (bc[0], bc[1], bc[2], 1.0)
                        bsdf.inputs["Emission Strength"].default_value = 0.75

    return obj


def import_display_fbx(fbx_path: str, file_key: str, preserve_materials: bool) -> bpy.types.Object:
    bpy.ops.import_scene.fbx(filepath=fbx_path)
    meshes = [o for o in bpy.data.objects if o.type == "MESH" and len(o.data.vertices) > 0]
    if not meshes:
        raise RuntimeError(f"No mesh in display FBX {fbx_path}")

    bpy.ops.object.select_all(action="DESELECT")
    for m in meshes:
        wm = m.matrix_world.copy()
        m.parent = None
        m.matrix_world = wm
        m.modifiers.clear()
        m.vertex_groups.clear()
        m.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    if len(meshes) > 1:
        bpy.ops.object.join()
    obj = bpy.context.view_layer.objects.active
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

    for o in list(bpy.data.objects):
        if o != obj:
            bpy.data.objects.remove(o, do_unlink=True)

    obj.name = file_key
    obj.data.name = file_key + "_Mesh"
    obj.data.polygons.foreach_set("use_smooth", [True] * len(obj.data.polygons))
    if not preserve_materials:
        wire_external_pbr_material(obj, file_key)
    return obj


def wire_external_pbr_material(obj: bpy.types.Object, file_key: str) -> None:
    obj.data.materials.clear()
    mat = bpy.data.materials.new(name=f"{file_key}_Mat")
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    out_node = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.inputs["Metallic"].default_value = 0.48
    bsdf.inputs["Roughness"].default_value = 0.42
    nt.links.new(bsdf.outputs["BSDF"], out_node.inputs["Surface"])

    albedo_p = os.path.join(TEX_DIR, f"{file_key}_albedo.png")
    if os.path.exists(albedo_p):
        t = nt.nodes.new("ShaderNodeTexImage")
        t.image = bpy.data.images.load(albedo_p, check_existing=True)
        nt.links.new(t.outputs["Color"], bsdf.inputs["Base Color"])

    normal_p = os.path.join(TEX_DIR, f"{file_key}_normal.png")
    if os.path.exists(normal_p):
        tn = nt.nodes.new("ShaderNodeTexImage")
        tn.image = bpy.data.images.load(normal_p, check_existing=True)
        tn.image.colorspace_settings.name = "Non-Color"
        nm = nt.nodes.new("ShaderNodeNormalMap")
        nt.links.new(tn.outputs["Color"], nm.inputs["Color"])
        nt.links.new(nm.outputs["Normal"], bsdf.inputs["Normal"])

    emis_p = os.path.join(TEX_DIR, f"{file_key}_emissive.png")
    if os.path.exists(emis_p):
        te = nt.nodes.new("ShaderNodeTexImage")
        te.image = bpy.data.images.load(emis_p, check_existing=True)
        if "Emission Color" in bsdf.inputs:
            nt.links.new(te.outputs["Color"], bsdf.inputs["Emission Color"])
            bsdf.inputs["Emission Strength"].default_value = 1.2
        elif "Emission" in bsdf.inputs:
            nt.links.new(te.outputs["Color"], bsdf.inputs["Emission"])

    obj.data.materials.append(mat)


def duplicate_mesh_obj(src: bpy.types.Object, name: str) -> bpy.types.Object:
    dup = src.copy()
    dup.data = src.data.copy()
    dup.name = name
    dup.data.name = name + "_Mesh"
    bpy.context.collection.objects.link(dup)
    return dup


def get_verts_np(obj: bpy.types.Object) -> np.ndarray:
    n = len(obj.data.vertices)
    arr = np.empty(n * 3, dtype=np.float64)
    obj.data.vertices.foreach_get("co", arr)
    return arr.reshape((n, 3))


def set_verts_np(obj: bpy.types.Object, co: np.ndarray) -> None:
    obj.data.vertices.foreach_set("co", co.astype(np.float32).ravel())
    obj.data.update()


def mirror_x_copy(src: bpy.types.Object, name: str) -> bpy.types.Object:
    """Create a mirrored-across-X copy with properly flipped face winding so normals stay outward."""
    dup = duplicate_mesh_obj(src, name)
    co = get_verts_np(dup)
    co[:, 0] = -co[:, 0]
    set_verts_np(dup, co)

    bm = bmesh.new()
    bm.from_mesh(dup.data)
    bmesh.ops.reverse_faces(bm, faces=bm.faces)
    bm.to_mesh(dup.data)
    bm.free()
    dup.data.update()
    return dup


def join_objects(objs: List[bpy.types.Object], name: str) -> bpy.types.Object:
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    if len(objs) > 1:
        bpy.ops.object.join()
    res = bpy.context.view_layer.objects.active
    res.name = name
    res.data.name = name + "_Mesh"
    return res


def split_by_x_side(obj: bpy.types.Object, keep_positive_x: bool, name: str) -> bpy.types.Object:
    """Keep only polygons whose centroid X is > mid_x (left) or <= mid_x (right)."""
    dup = duplicate_mesh_obj(obj, name)
    co = get_verts_np(dup)
    mid_x = 0.5 * (float(co[:, 0].min()) + float(co[:, 0].max()))

    bm = bmesh.new()
    bm.from_mesh(dup.data)
    to_del = []
    for f in bm.faces:
        cx = f.calc_center_median().x
        if keep_positive_x and cx < mid_x:
            to_del.append(f)
        elif (not keep_positive_x) and cx >= mid_x:
            to_del.append(f)
    if to_del:
        bmesh.ops.delete(bm, geom=to_del, context="FACES")
    loose_v = [v for v in bm.verts if not v.link_faces]
    if loose_v:
        bmesh.ops.delete(bm, geom=loose_v, context="VERTS")
    bm.to_mesh(dup.data)
    bm.free()
    dup.data.update()
    return dup


def build_display_mesh(base_obj: bpy.types.Object, kind: str, file_key: str) -> bpy.types.Object:
    """Build centered, upright, front-facing (-Y Blender -> +Z Unity) showcase mesh for UI 3D & World Drops."""
    disp = duplicate_mesh_obj(base_obj, f"{file_key}_Display")
    co = get_verts_np(disp)

    if kind == "boot_single":
        mn, mx = co.min(axis=0), co.max(axis=0)
        sz = mx - mn
        co -= 0.5 * (mn + mx)
        co[:, 0] += sz[0] * 0.62
        set_verts_np(disp, co)
        other = mirror_x_copy(disp, f"{file_key}_Display_R")
        disp = join_objects([disp, other], f"{file_key}_Display")
        co = get_verts_np(disp)

    elif kind in ("glove_single_down_back", "glove_single_down_palm", "glove_single_up_back"):
        if kind in ("glove_single_down_back", "glove_single_down_palm"):
            co = np.stack([-co[:, 0], co[:, 1], -co[:, 2]], axis=-1)
        mn, mx = co.min(axis=0), co.max(axis=0)
        sz = mx - mn
        co -= 0.5 * (mn + mx)
        co[:, 0] += sz[0] * 0.65
        set_verts_np(disp, co)
        other = mirror_x_copy(disp, f"{file_key}_Display_Pair")
        disp = join_objects([disp, other], f"{file_key}_Display")
        co = get_verts_np(disp)

    mn, mx = co.min(axis=0), co.max(axis=0)
    center = 0.5 * (mn + mx)
    span = float(max((mx - mn).max(), 1e-4))
    sc = 0.72 / span
    co = (co - center) * sc
    set_verts_np(disp, co)
    return disp


def export_static_fbx(obj: bpy.types.Object, out_fbx: str) -> None:
    bpy.context.scene.frame_set(1)
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    os.makedirs(os.path.dirname(out_fbx), exist_ok=True)
    bpy.ops.export_scene.fbx(
        filepath=out_fbx,
        use_selection=True,
        apply_scale_options="FBX_SCALE_ALL",
        axis_forward="-Z",
        axis_up="Y",
        bake_space_transform=True,
        object_types={"MESH"},
        use_mesh_modifiers=True,
        mesh_smooth_type="FACE",
        add_leaf_bones=False,
        bake_anim=False,
        path_mode="AUTO",
        embed_textures=False,
    )


def load_avatar_reference(fbx_path: str):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=fbx_path)
    new_objs = [o for o in bpy.data.objects if o not in before]
    arm = next(o for o in new_objs if o.type == "ARMATURE")
    body = next(o for o in new_objs if o.type == "MESH")
    return arm, body


def bone_pos(arm, short_name: str, tail: bool = False) -> mathutils.Vector:
    b = arm.data.bones.get("mixamorig:" + short_name) or arm.data.bones.get(short_name)
    if b is None:
        return mathutils.Vector((0.0, 0.0, 0.0))
    return arm.matrix_world @ (b.tail_local if tail else b.head_local)


def get_body_world_verts_and_hair_mask(body_obj: bpy.types.Object) -> Tuple[np.ndarray, np.ndarray]:
    bv = np.array([body_obj.matrix_world @ v.co for v in body_obj.data.vertices], dtype=np.float64)
    n = len(bv)
    hair_mask = np.zeros(n, dtype=bool)
    if body_obj.data.color_attributes:
        ca = body_obj.data.color_attributes[0]
        if ca.domain == "CORNER":
            a_sum = np.zeros(n, dtype=np.float64)
            a_cnt = np.zeros(n, dtype=np.float64)
            for poly in body_obj.data.polygons:
                for li in poly.loop_indices:
                    vi = body_obj.data.loops[li].vertex_index
                    a_sum[vi] += ca.data[li].color[3]
                    a_cnt[vi] += 1.0
            alpha = a_sum / np.maximum(1.0, a_cnt)
        else:
            alpha = np.array([ca.data[i].color[3] for i in range(n)], dtype=np.float64)
        hair_mask = np.abs(alpha - 0.35) < 0.14
    return bv, hair_mask


def measure_avatar_anatomy(arm, body_obj: bpy.types.Object, is_female: bool) -> Dict[str, Any]:
    """
    Measure TRUE bare-body anatomical landmarks on Avatar_M01 / Avatar_F01, strictly excluding
    hair buns/ponytails and outstretched T-pose arms.
    """
    bv, hair_mask = get_body_world_verts_and_hair_mask(body_obj)
    hips = bone_pos(arm, "Hips")
    spine = bone_pos(arm, "Spine")
    spine1 = bone_pos(arm, "Spine1")
    spine2 = bone_pos(arm, "Spine2")
    neck = bone_pos(arm, "Neck")
    head_base = bone_pos(arm, "Head", tail=False)
    head_top = bone_pos(arm, "Head", tail=True)
    l_shoulder = bone_pos(arm, "LeftShoulder")
    l_arm = bone_pos(arm, "LeftArm")
    l_elbow = bone_pos(arm, "LeftForeArm")
    l_wrist = bone_pos(arm, "LeftHand")
    l_upleg = bone_pos(arm, "LeftUpLeg")
    l_knee = bone_pos(arm, "LeftLeg")
    l_foot = bone_pos(arm, "LeftFoot")
    l_toe = bone_pos(arm, "LeftToeBase")

    # 1. TRUE SKULL (strictly excludes hair bun & back hair!)
    # Face/cranium sits between head_base.z + 0.02 and head_top.z - 0.01, |x| <= 0.10, y in [-0.145, +0.105]
    skull_m = (
        (~hair_mask)
        & (bv[:, 2] >= head_base.z + 0.025)
        & (bv[:, 2] <= head_top.z - 0.005)
        & (np.abs(bv[:, 0]) <= 0.105)
        & (bv[:, 1] >= -0.145)
        & (bv[:, 1] <= 0.105)
    )
    sv = bv[skull_m] if np.any(skull_m) else bv[(bv[:, 2] >= head_base.z) & (np.abs(bv[:, 0]) <= 0.10)]
    skull_w = float(np.percentile(sv[:, 0], 98) - np.percentile(sv[:, 0], 2))
    skull_d = float(np.percentile(sv[:, 1], 98) - np.percentile(sv[:, 1], 2))
    skull_cy = 0.5 * float(np.percentile(sv[:, 1], 2) + np.percentile(sv[:, 1], 98))
    skull_h = float(head_top.z - head_base.z)

    # 2. TRUE BARE TORSO (excludes back hair y > 0.115 & excludes arms |x| > LeftArm.x * 0.88!)
    torso_x_lim = abs(l_arm.x) * 0.88
    torso_m = (
        (~hair_mask)
        & (bv[:, 2] >= hips.z + 0.02)
        & (bv[:, 2] <= neck.z - 0.02)
        & (np.abs(bv[:, 0]) <= torso_x_lim)
        & (bv[:, 1] <= (0.115 if is_female else 0.140))
    )
    tv = bv[torso_m]
    chest_m = torso_m & (bv[:, 2] >= spine1.z) & (bv[:, 2] <= neck.z - 0.04)
    cv = bv[chest_m] if np.any(chest_m) else tv
    chest_w = float(np.percentile(cv[:, 0], 97) - np.percentile(cv[:, 0], 3))
    chest_d = float(np.percentile(cv[:, 1], 97) - np.percentile(cv[:, 1], 3))
    torso_cy = 0.5 * float(np.percentile(cv[:, 1], 3) + np.percentile(cv[:, 1], 97))

    # 3. TRUE BARE HIPS (pelvis band)
    hip_m = (bv[:, 2] >= hips.z - 0.09) & (bv[:, 2] <= hips.z + 0.04) & (np.abs(bv[:, 0]) <= 0.24)
    hv = bv[hip_m]
    hip_w = float(np.percentile(hv[:, 0], 98) - np.percentile(hv[:, 0], 2))
    hip_d = float(np.percentile(hv[:, 1], 98) - np.percentile(hv[:, 1], 2))
    hip_cy = 0.5 * float(np.percentile(hv[:, 1], 2) + np.percentile(hv[:, 1], 98))

    # 4. TRUE LEFT HAND
    hand_v = bv[bv[:, 0] >= l_wrist.x - 0.015]
    hand_tip_x = float(hand_v[:, 0].max())
    hand_cy = float(np.median(hand_v[:, 1]))
    hand_cz = float(l_wrist.z)

    # 5. TRUE LEFT FOOT (sole to ankle)
    foot_v = bv[(bv[:, 2] <= 0.14) & (bv[:, 0] > 0.0)]
    foot_w = float(foot_v[:, 0].max() - foot_v[:, 0].min())
    foot_l = float(foot_v[:, 1].max() - foot_v[:, 1].min())
    foot_cx = 0.5 * float(foot_v[:, 0].min() + foot_v[:, 0].max())
    foot_cy = 0.5 * float(foot_v[:, 1].min() + foot_v[:, 1].max())
    fdir = l_toe - l_foot
    foot_yaw = max(-0.18, min(0.18, math.atan2(fdir.x, -fdir.y) * 0.55))

    return {
        "hips": hips, "spine": spine, "spine1": spine1, "spine2": spine2,
        "neck": neck, "head_base": head_base, "head_top": head_top,
        "l_shoulder": l_shoulder, "l_arm": l_arm, "l_elbow": l_elbow, "l_wrist": l_wrist,
        "l_upleg": l_upleg, "l_knee": l_knee, "l_foot": l_foot, "l_toe": l_toe,
        "skull_w": skull_w, "skull_d": skull_d, "skull_h": skull_h, "skull_cy": skull_cy,
        "chest_w": chest_w, "chest_d": chest_d, "torso_cy": torso_cy,
        "hip_w": hip_w, "hip_d": hip_d, "hip_cy": hip_cy,
        "hand_tip_x": hand_tip_x, "hand_cy": hand_cy, "hand_cz": hand_cz,
        "foot_w": foot_w, "foot_l": foot_l, "foot_cx": foot_cx, "foot_cy": foot_cy, "foot_yaw": foot_yaw,
    }


def smooth_push_outside_body(
    piece_obj: bpy.types.Object,
    body_obj: bpy.types.Object,
    min_clear: float,
    z_min_filter: float,
    z_max_filter: float,
    x_abs_max: float = 0.24,
    y_back_max: float = 0.115,
    max_push: float = 0.026,
    smooth_iters: int = 3,
) -> int:
    """
    Gently push any armor vertex closer than `min_clear` to the BARE body surface (ignoring hair/arms)
    outward along the surface normal, then Laplacian-smooth the displacement field so plates never ripple.
    """
    deps = bpy.context.evaluated_depsgraph_get()
    body_eval = body_obj.evaluated_get(deps)
    body_inv = body_eval.matrix_world.inverted()
    body_mat = body_eval.matrix_world
    body_rot = body_mat.to_3x3()

    co = get_verts_np(piece_obj)
    n = len(co)
    disp = np.zeros((n, 3), dtype=np.float64)
    pushed = 0

    for i in range(n):
        x, y, z = float(co[i, 0]), float(co[i, 1]), float(co[i, 2])
        if z < z_min_filter or z > z_max_filter or abs(x) > x_abs_max:
            continue
        pt = mathutils.Vector((x, y, z))
        ok, loc, norm, _ = body_eval.closest_point_on_mesh(body_inv @ pt)
        if not ok:
            continue
        loc_w = body_mat @ loc
        # Ignore hair vertices hanging behind female upper back or arm vertices outside torso
        if loc_w.y > y_back_max or abs(loc_w.x) > x_abs_max:
            continue
        norm_w = (body_rot @ norm).normalized()
        diff = pt - loc_w
        if diff.length > 0.11:
            continue
        signed = diff.dot(norm_w)
        if signed < min_clear:
            delta = min(max_push, min_clear - signed)
            disp[i, 0] = norm_w.x * delta
            disp[i, 1] = norm_w.y * delta
            disp[i, 2] = norm_w.z * delta
            pushed += 1

    if pushed > 0:
        # Smooth the displacement field along mesh edges so armor plates stay smooth
        bm = bmesh.new()
        bm.from_mesh(piece_obj.data)
        bm.verts.ensure_lookup_table()
        nbrs_list = [[e.other_vert(v).index for e in v.link_edges] for v in bm.verts]
        bm.free()
        for _ in range(smooth_iters):
            d_new = disp.copy()
            for vi, nbrs in enumerate(nbrs_list):
                if nbrs:
                    d_new[vi] = 0.60 * disp[vi] + 0.40 * disp[nbrs].mean(axis=0)
            disp = d_new
        co += disp
        set_verts_np(piece_obj, co)
    return pushed


def fit_chestplate(base_obj: bpy.types.Object, kind: str, arm, body, anat: Dict[str, Any], is_female: bool, name: str) -> bpy.types.Object:
    obj = duplicate_mesh_obj(base_obj, name)
    co = get_verts_np(obj)

    hips = anat["hips"]
    neck = anat["neck"]
    l_arm = anat["l_arm"]
    knee_z = anat["l_knee"].z

    z_top = neck.z + (0.050 if not is_female else 0.042)
    if kind == "chest_long":
        z_bot = knee_z + 0.05
    elif kind == "chest_skirt":
        z_bot = hips.z - (0.21 if not is_female else 0.19)
    else:
        z_bot = hips.z - (0.032 if not is_female else 0.028)

    mn, mx = co.min(axis=0), co.max(axis=0)
    raw_h = max(1e-4, float(mx[2] - mn[2]))
    z_frac = (co[:, 2] - mn[2]) / raw_h

    # Measure core torso (excluding collar wings, outer pauldrons and lower skirts!)
    if kind == "chest_long":
        core_band = (z_frac >= 0.48) & (z_frac <= 0.84)
    elif kind == "chest_skirt":
        core_band = (z_frac >= 0.36) & (z_frac <= 0.78)
    else:
        core_band = (z_frac >= 0.16) & (z_frac <= 0.72)

    cb = co[core_band] if np.any(core_band) else co
    raw_cx = 0.5 * float(np.percentile(cb[:, 0], 5) + np.percentile(cb[:, 0], 95))
    raw_cy = 0.5 * float(np.percentile(cb[:, 1], 5) + np.percentile(cb[:, 1], 95))
    raw_core_w = float(np.percentile(cb[:, 0], 95) - np.percentile(cb[:, 0], 5))
    raw_core_d = float(np.percentile(cb[:, 1], 95) - np.percentile(cb[:, 1], 5))

    target_h = z_top - z_bot
    sz = target_h / raw_h

    # Target sleek athletic chestplate width & depth matching TRUE bare torso with solid wall clearance
    target_core_w = anat["chest_w"] * (1.24 if not is_female else 1.22)
    target_core_d = anat["chest_d"] * (1.28 if not is_female else 1.25)

    sx = float(np.clip(target_core_w / max(1e-4, raw_core_w), sz * 0.84, sz * 1.20))
    sy = float(np.clip(target_core_d / max(1e-4, raw_core_d), sz * 0.84, sz * 1.24))

    if kind == "chest_long":
        sx = float(np.clip(target_core_w / max(1e-4, raw_core_w), sz * 0.95, sz * 1.44))
        sy = float(np.clip(target_core_d / max(1e-4, raw_core_d), sz * 0.95, sz * 1.44))
    elif kind == "chest_skirt":
        sx = float(np.clip(target_core_w / max(1e-4, raw_core_w), sz * 0.88, sz * 1.28))
        sy = float(np.clip(target_core_d / max(1e-4, raw_core_d), sz * 0.88, sz * 1.30))

    co[:, 0] = (co[:, 0] - raw_cx) * sx
    co[:, 1] = (co[:, 1] - raw_cy) * sy + anat["torso_cy"]
    co[:, 2] = (co[:, 2] - mn[2]) * sz + z_bot
    set_verts_np(obj, co)

    smooth_push_outside_body(
        obj, body,
        min_clear=0.017 if is_female else 0.018,
        z_min_filter=hips.z - 0.14,
        z_max_filter=neck.z + 0.01,
        x_abs_max=abs(l_arm.x) * 0.94,
        y_back_max=0.125 if is_female else 0.175,
        max_push=0.038,
        smooth_iters=3,
    )
    return obj


def fit_pants(base_obj: bpy.types.Object, arm, body, anat: Dict[str, Any], is_female: bool, name: str) -> bpy.types.Object:
    obj = duplicate_mesh_obj(base_obj, name)
    co = get_verts_np(obj)

    hips = anat["hips"]
    l_up = anat["l_upleg"]
    l_knee = anat["l_knee"]
    l_foot = anat["l_foot"]

    z_top = hips.z + (0.062 if not is_female else 0.058)
    z_bot = l_foot.z + 0.008

    mn, mx = co.min(axis=0), co.max(axis=0)
    raw_h = max(1e-4, float(mx[2] - mn[2]))
    z_frac = (co[:, 2] - mn[2]) / raw_h
    raw_cx = 0.5 * float(np.percentile(co[:, 0], 2) + np.percentile(co[:, 0], 98))
    raw_cy = 0.5 * float(np.percentile(co[:, 1], 2) + np.percentile(co[:, 1], 98))

    hip_band = (z_frac >= 0.70) & (z_frac <= 0.88)
    hb = co[hip_band] if np.any(hip_band) else co
    raw_hip_w = float(np.percentile(hb[:, 0], 96) - np.percentile(hb[:, 0], 4))
    raw_hip_d = float(np.percentile(hb[:, 1], 96) - np.percentile(hb[:, 1], 4))

    sz = (z_top - z_bot) / raw_h
    sx = float(np.clip((anat["hip_w"] * 1.12) / max(1e-4, raw_hip_w), sz * 0.84, sz * 1.12))
    sy = float(np.clip((anat["hip_d"] * 1.15) / max(1e-4, raw_hip_d), sz * 0.84, sz * 1.15))

    co[:, 0] = (co[:, 0] - raw_cx) * sx
    co[:, 1] = (co[:, 1] - raw_cy) * sy + anat["hip_cy"]
    co[:, 2] = (co[:, 2] - mn[2]) * sz + z_bot

    crotch_z = l_up.z - 0.045
    below = co[:, 2] < crotch_z
    if np.any(below):
        z_arr = co[:, 2]
        u = np.clip((crotch_z - z_arr) / max(1e-4, crotch_z - l_foot.z), 0.0, 1.0)
        bot_l = (z_arr < (z_bot + 0.16 * (z_top - z_bot))) & (co[:, 0] > 0.0)
        bot_r = (z_arr < (z_bot + 0.16 * (z_top - z_bot))) & (co[:, 0] < 0.0)
        cur_lx = float(np.median(co[bot_l, 0])) if np.any(bot_l) else l_up.x
        cur_rx = float(np.median(co[bot_r, 0])) if np.any(bot_r) else -l_up.x
        cur_ly = float(np.median(co[bot_l, 1])) if np.any(bot_l) else anat["hip_cy"]

        dx_l = l_foot.x - cur_lx
        dx_r = -l_foot.x - cur_rx
        dy_leg = l_foot.y - cur_ly

        left_blend = np.clip((co[:, 0] + 0.025) / 0.05, 0.0, 1.0)
        co[:, 0] += (left_blend * dx_l + (1.0 - left_blend) * dx_r) * u
        co[:, 1] += dy_leg * u

        # Gently tuck lower shin/ankle (< 0.25m) radially inward by up to 10% so pants sit neatly INSIDE boots
        tuck_z = 0.25 if not is_female else 0.23
        tuck_t = np.clip((tuck_z - z_arr) / max(1e-4, tuck_z - z_bot), 0.0, 1.0)
        if np.any(tuck_t > 0.0):
            ax = np.where(co[:, 0] >= 0.0, l_foot.x, -l_foot.x)
            ay = np.full(len(co), l_foot.y, dtype=np.float64)
            shrink = 1.0 - 0.10 * tuck_t
            co[:, 0] = ax + (co[:, 0] - ax) * shrink
            co[:, 1] = ay + (co[:, 1] - ay) * shrink

    set_verts_np(obj, co)
    smooth_push_outside_body(
        obj, body,
        min_clear=0.013,
        z_min_filter=l_foot.z + 0.01,
        z_max_filter=z_top + 0.02,
        x_abs_max=0.28,
        y_back_max=0.185,
        max_push=0.032,
        smooth_iters=3,
    )
    return obj


def fit_boots(base_obj: bpy.types.Object, kind: str, from_display: bool, arm, body, anat: Dict[str, Any], is_female: bool, name: str) -> bpy.types.Object:
    if from_display or kind != "boot_single":
        left_b = split_by_x_side(base_obj, keep_positive_x=True, name=name + "_L")
    else:
        left_b = duplicate_mesh_obj(base_obj, name + "_L")

    co = get_verts_np(left_b)
    mn, mx = co.min(axis=0), co.max(axis=0)
    raw_sz = np.maximum(mx - mn, 1e-4)

    target_w = anat["foot_w"] * 1.18
    target_l = anat["foot_l"] * 1.12
    target_h = 0.282 if not is_female else 0.260

    sx = target_w / raw_sz[0]
    sy = target_l / raw_sz[1]
    sz = target_h / raw_sz[2]
    s_avg = (sx + sy + sz) / 3.0
    sx = float(np.clip(sx, s_avg * 0.86, s_avg * 1.14))
    sy = float(np.clip(sy, s_avg * 0.86, s_avg * 1.14))
    sz = float(np.clip(sz, s_avg * 0.84, s_avg * 1.16))

    cx0 = 0.5 * (mn[0] + mx[0])
    cy0 = 0.5 * (mn[1] + mx[1])
    x = (co[:, 0] - cx0) * sx
    y = (co[:, 1] - cy0) * sy
    z = (co[:, 2] - mn[2]) * sz

    yaw = anat["foot_yaw"]
    cy_r, sy_r = math.cos(yaw), math.sin(yaw)
    rx = x * cy_r - y * sy_r + anat["foot_cx"]
    ry = x * sy_r + y * cy_r + anat["foot_cy"]
    set_verts_np(left_b, np.stack([rx, ry, z], axis=-1))

    right_b = mirror_x_copy(left_b, name + "_R")
    combined = join_objects([left_b, right_b], name)
    smooth_push_outside_body(
        combined, body,
        min_clear=0.012,
        z_min_filter=0.015,
        z_max_filter=target_h + 0.02,
        x_abs_max=0.30,
        y_back_max=0.16,
        max_push=0.028,
        smooth_iters=2,
    )
    return combined


def fit_headpiece(base_obj: bpy.types.Object, kind: str, arm, body, anat: Dict[str, Any], is_female: bool, name: str) -> bpy.types.Object:
    obj = duplicate_mesh_obj(base_obj, name)
    co = get_verts_np(obj)

    head_base = anat["head_base"]
    skull_cy = anat["skull_cy"]
    mn, mx = co.min(axis=0), co.max(axis=0)
    raw_sz = np.maximum(mx - mn, 1e-4)
    q10 = np.percentile(co, 10, axis=0)
    q90 = np.percentile(co, 90, axis=0)
    core = np.maximum(q90 - q10, 1e-4)
    raw_cx = 0.5 * float(q10[0] + q90[0])
    raw_cy = 0.5 * float(q10[1] + q90[1])

    if kind == "helm_full":
        # Fitted AAA sci-fi helmet enclosing entire skull/jaw cleanly (~23cm W F / ~25cm W M; NEVER 38cm mascot head and NEVER smaller than face!)
        target_cw = 0.198 if is_female else 0.214
        target_cd = 0.228 if is_female else 0.246
        target_ch = 0.220 if is_female else 0.238
        sc = float(np.median([target_cw / core[0], target_cd / core[1], target_ch / core[2]]))
        sx = float(np.clip(target_cw / core[0], sc * 0.92, sc * 1.08))
        sy = float(np.clip(target_cd / core[1], sc * 0.92, sc * 1.08))
        sz = float(np.clip(target_ch / core[2], sc * 0.92, sc * 1.08))

        co[:, 0] = (co[:, 0] - raw_cx) * sx
        co[:, 1] = (co[:, 1] - raw_cy) * sy + skull_cy - 0.018
        co[:, 2] = (co[:, 2] - mn[2]) * sz + (head_base.z - 0.015)
    elif kind == "crown_multimat":
        # Diadema Astral has wide decorative side horns and a dipped center gem;
        # seat its lowest center tip cleanly ABOVE the eyes (glabella / upper forehead),
        # keeping female slightly wider for curly/voluminous hair and male snug against temples.
        target_full_w = 0.275 if is_female else 0.255
        sc = target_full_w / raw_sz[0]
        raw_cx_all = 0.5 * float(mn[0] + mx[0])
        raw_cy_all = 0.5 * float(mn[1] + mx[1])
        co[:, 0] = (co[:, 0] - raw_cx_all) * sc
        co[:, 1] = (co[:, 1] - raw_cy_all) * sc + skull_cy - (0.020 if is_female else 0.012)
        forehead_z = head_base.z + (0.205 if is_female else 0.200)
        co[:, 2] = (co[:, 2] - mn[2]) * sc + forehead_z
    else:
        # Crown (Coroa Estelar): seat cleanly ABOVE eyebrows on upper forehead / hairline (NEVER over eyes!)
        band_mask = co[:, 2] <= (mn[2] + 0.42 * raw_sz[2])
        bv_crown = co[band_mask] if np.any(band_mask) else co
        band_w = float(np.percentile(bv_crown[:, 0], 92) - np.percentile(bv_crown[:, 0], 8))
        band_cx = 0.5 * float(np.percentile(bv_crown[:, 0], 8) + np.percentile(bv_crown[:, 0], 92))
        band_cy = 0.5 * float(np.percentile(bv_crown[:, 1], 8) + np.percentile(bv_crown[:, 1], 92))

        target_band_w = 0.178 if is_female else 0.192
        sc = target_band_w / max(1e-4, band_w)

        co[:, 0] = (co[:, 0] - band_cx) * sc
        co[:, 1] = (co[:, 1] - band_cy) * sc + skull_cy - 0.010
        forehead_z = head_base.z + (0.188 if is_female else 0.204)
        co[:, 2] = (co[:, 2] - mn[2]) * sc + forehead_z

    set_verts_np(obj, co)
    return obj


def orient_glove_to_left_hand_space(co: np.ndarray, kind: str, from_display: bool) -> Tuple[np.ndarray, bool]:
    """
    Transform single glove vertices into canonical Left-Hand T-pose orientation:
      +X = cuff -> wrist -> fingertips
      -Y = thumb side (front of avatar in T-pose)
      +Z = back of hand (up in T-pose)
    Returns (oriented_co, flipped_winding).
    """
    if from_display:
        if kind in ("glove_single_down_back", "glove_single_down_palm", "glove_single_up_back"):
            return np.stack([co[:, 2], -co[:, 0], -co[:, 1]], axis=-1), False
        else:
            lx = -co[:, 1]
            ly = co[:, 0]
            lz = co[:, 2]
            pts_xz = np.stack([lx - lx.mean(), lz - lz.mean()], axis=-1)
            cov = np.cov(pts_xz.T)
            vals, vecs = np.linalg.eigh(cov)
            v = vecs[:, np.argmax(vals)]
            if v[0] < 0:
                v = -v
            ang = math.atan2(v[1], v[0])
            ca, sa = math.cos(-ang), math.sin(-ang)
            return np.stack([lx * ca - lz * sa, ly, lx * sa + lz * ca], axis=-1), False

    if kind == "glove_single_down_back":
        return np.stack([-co[:, 2], -co[:, 0], -co[:, 1]], axis=-1), True
    elif kind == "glove_single_down_palm":
        return np.stack([-co[:, 2], co[:, 0], -co[:, 1]], axis=-1), False
    elif kind == "glove_single_up_back":
        return np.stack([co[:, 2], -co[:, 0], -co[:, 1]], axis=-1), False
    elif kind == "glove_single_up_palm":
        return np.stack([co[:, 2], co[:, 0], co[:, 1]], axis=-1), False
    else:
        lx = -co[:, 1]
        ly = co[:, 0]
        lz = co[:, 2]
        pts_xz = np.stack([lx - lx.mean(), lz - lz.mean()], axis=-1)
        cov = np.cov(pts_xz.T)
        vals, vecs = np.linalg.eigh(cov)
        v = vecs[:, np.argmax(vals)]
        if v[0] < 0:
            v = -v
        ang = math.atan2(v[1], v[0])
        ca, sa = math.cos(-ang), math.sin(-ang)
        return np.stack([lx * ca - lz * sa, ly, lx * sa + lz * ca], axis=-1), False


def fit_gloves(base_obj: bpy.types.Object, kind: str, from_display: bool, arm, body, anat: Dict[str, Any], is_female: bool, name: str) -> bpy.types.Object:
    if from_display:
        keep_pos_x = (kind != "glove_single_down_back")
        left_raw = split_by_x_side(base_obj, keep_positive_x=keep_pos_x, name=name + "_L")
    elif kind == "glove_pair":
        left_raw = split_by_x_side(base_obj, keep_positive_x=True, name=name + "_L")
    else:
        left_raw = duplicate_mesh_obj(base_obj, name + "_L")

    co = get_verts_np(left_raw)
    co, flipped = orient_glove_to_left_hand_space(co, kind, from_display)
    set_verts_np(left_raw, co)
    if flipped:
        bm = bmesh.new()
        bm.from_mesh(left_raw.data)
        bmesh.ops.reverse_faces(bm, faces=bm.faces)
        bm.to_mesh(left_raw.data)
        bm.free()
        left_raw.data.update()

    l_elbow = anat["l_elbow"]
    l_wrist = anat["l_wrist"]
    x_tip = anat["hand_tip_x"] + 0.010
    cuff_back = 0.090 if is_female else 0.100
    x_cuff = float(l_wrist.x - cuff_back)
    target_len = max(0.25, x_tip - x_cuff)

    co = get_verts_np(left_raw)
    mn, mx = co.min(axis=0), co.max(axis=0)
    raw_len = max(1e-4, float(mx[0] - mn[0]))
    raw_w = max(1e-4, float(np.percentile(co[:, 1], 96) - np.percentile(co[:, 1], 4)))
    raw_t = max(1e-4, float(np.percentile(co[:, 2], 96) - np.percentile(co[:, 2], 4)))

    # Sleek armored gauntlets with clean wrist/forearm clearance (no cuff clipping, no Hulk mitts)
    target_w = 0.114 if is_female else 0.128
    target_t = 0.082 if is_female else 0.092

    sx = target_len / raw_len
    sy = float(np.clip(target_w / raw_w, sx * 0.84, sx * 1.18))
    sz = float(np.clip(target_t / raw_t, sx * 0.84, sx * 1.18))

    y_mid = 0.5 * float(np.percentile(co[:, 1], 4) + np.percentile(co[:, 1], 96))
    z_mid = 0.5 * float(np.percentile(co[:, 2], 4) + np.percentile(co[:, 2], 96))

    co[:, 0] = (co[:, 0] - mn[0]) * sx + x_cuff
    co[:, 1] = (co[:, 1] - y_mid) * sy + anat["hand_cy"]
    co[:, 2] = (co[:, 2] - z_mid) * sz + anat["hand_cz"]

    arm_slope_z = (l_wrist.z - l_elbow.z) / max(1e-4, l_wrist.x - l_elbow.x)
    co[:, 2] += (co[:, 0] - l_wrist.x) * arm_slope_z
    set_verts_np(left_raw, co)

    # Gently clear forearm skin inside the gauntlet cuff before mirroring
    smooth_push_outside_body(
        left_raw, body,
        min_clear=0.010,
        z_min_filter=l_wrist.z - 0.12,
        z_max_filter=l_wrist.z + 0.12,
        x_abs_max=1.10,
        y_back_max=0.20,
        max_push=0.022,
        smooth_iters=2,
    )

    right_g = mirror_x_copy(left_raw, name + "_R")
    return join_objects([left_raw, right_g], name)


def smooth_and_commit_weights(piece_obj: bpy.types.Object, W: np.ndarray, bnames: List[str], smooth_iters: int = 3) -> None:
    me = piece_obj.data
    n = len(me.vertices)
    nb = len(bnames)

    if smooth_iters > 0:
        bm = bmesh.new()
        bm.from_mesh(me)
        bm.verts.ensure_lookup_table()
        nbrs_list = [[e.other_vert(v).index for e in v.link_edges] for v in bm.verts]
        bm.free()
        for _ in range(smooth_iters):
            W_sm = W.copy()
            for vi, nbrs in enumerate(nbrs_list):
                if nbrs:
                    W_sm[vi] = 0.72 * W[vi] + 0.28 * W[nbrs].mean(axis=0)
            W = W_sm

    # Limit Total = 4, clean < 0.01, renormalize
    if nb > 4:
        part = np.argpartition(-W, 4, axis=1)[:, 4:]
        rows = np.arange(n)[:, None]
        W[rows, part] = 0.0
    W[W < 0.01] = 0.0
    s = W.sum(axis=1, keepdims=True)
    zero_rows = np.where(s[:, 0] <= 1e-6)[0]
    if len(zero_rows) > 0:
        W[zero_rows, 0] = 1.0
        s = W.sum(axis=1, keepdims=True)
    W /= s

    piece_obj.vertex_groups.clear()
    for bi, bn in enumerate(bnames):
        col = W[:, bi]
        nz = np.where(col > 0.0)[0]
        if len(nz) == 0:
            continue
        vg = piece_obj.vertex_groups.new(name=bn)
        for vi in nz:
            vg.add([int(vi)], float(col[vi]), "REPLACE")


def transfer_weights_and_bind(piece_obj: bpy.types.Object, arm, body, anat: Dict[str, Any], slot: str, kind: str) -> None:
    """
    Clean per-slot bone-whitelist & analytical rigging so rigid armor NEVER rips downward when arms
    lower from T-pose into Idle, collars NEVER twist with the head, and extremities bend cleanly.
    """
    piece_obj.vertex_groups.clear()
    co = get_verts_np(piece_obj)
    n = len(co)

    def bname(short: str) -> str:
        return "mixamorig:" + short if ("mixamorig:" + short) in arm.data.bones else short

    if slot == "Headpiece":
        vg = piece_obj.vertex_groups.new(name=bname("Head"))
        vg.add(list(range(n)), 1.0, "REPLACE")

    elif slot == "Armor":
        # STRICT TORSO-ONLY WHITELIST! ZERO LeftArm/RightArm, ZERO Head/Neck!
        # Prevents shoulder/armpit collapse when arms drop 70 deg in Idle/Combat!
        hips_z = anat["hips"].z
        spine_z = anat["spine"].z
        spine1_z = anat["spine1"].z
        spine2_z = anat["spine2"].z
        neck_z = anat["neck"].z
        l_arm_x = abs(anat["l_arm"].x)

        bnames = [
            bname("Spine2"), bname("Spine1"), bname("Spine"), bname("Hips"),
            bname("LeftShoulder"), bname("RightShoulder"),
            bname("LeftUpLeg"), bname("RightUpLeg"),
        ]
        W = np.zeros((n, len(bnames)), dtype=np.float64)
        z = co[:, 2]
        x = co[:, 0]

        # Smooth piecewise-linear spine weighting along Z: Hips -> Spine -> Spine1 -> Spine2
        def tri_w(val, c, lo, hi):
            w = np.zeros_like(val)
            m1 = (val >= lo) & (val <= c)
            m2 = (val > c) & (val <= hi)
            w[m1] = (val[m1] - lo) / max(1e-4, c - lo)
            w[m2] = (hi - val[m2]) / max(1e-4, hi - c)
            return np.clip(w, 0.0, 1.0)

        w_hips = np.where(z <= hips_z, 1.0, np.clip((spine_z - z) / max(1e-4, spine_z - hips_z), 0.0, 1.0))
        w_spine = tri_w(z, spine_z, hips_z - 0.02, spine1_z)
        w_spine1 = tri_w(z, spine1_z, spine_z, spine2_z)
        w_spine2 = np.where(z >= spine2_z, 1.0, np.clip((z - spine1_z) / max(1e-4, spine2_z - spine1_z), 0.0, 1.0))

        W[:, 0] = w_spine2
        W[:, 1] = w_spine1
        W[:, 2] = w_spine
        W[:, 3] = w_hips

        # Very gentle collarbone follow (<= 0.16) ONLY on outer shoulder caps (never enough to tear!)
        sh_z = np.clip((z - (spine2_z - 0.02)) / max(1e-4, neck_z - spine2_z), 0.0, 1.0)
        l_sh = np.clip((x - l_arm_x * 0.78) / 0.09, 0.0, 1.0) * sh_z * 0.16
        r_sh = np.clip((-x - l_arm_x * 0.78) / 0.09, 0.0, 1.0) * sh_z * 0.16
        W[:, 4] = l_sh
        W[:, 5] = r_sh
        W[:, 0] = np.maximum(0.0, W[:, 0] * (1.0 - l_sh - r_sh))

        # For skirts / long coats hanging below Hips: softly blend UpLeg with strict sagittal barrier
        if kind in ("chest_skirt", "chest_long"):
            below_t = np.clip((hips_z - 0.02 - z) / 0.22, 0.0, 1.0)
            if np.any(below_t > 0.0):
                leg_w = 0.62 * below_t
                l_side = np.clip((x - 0.01) / 0.05, 0.0, 1.0)
                r_side = np.clip((-x - 0.01) / 0.05, 0.0, 1.0)
                W[:, 6] = leg_w * l_side
                W[:, 7] = leg_w * r_side
                rem = np.maximum(0.0, 1.0 - W[:, 6] - W[:, 7])
                W[:, :6] *= rem[:, None]

        smooth_and_commit_weights(piece_obj, W, bnames, smooth_iters=3)

    elif slot == "Gloves":
        # 100% ANALYTICAL ForeArm -> Hand blend across wrist (zero stray torso/finger weights!)
        wrist_x = abs(anat["l_wrist"].x)
        bnames = [bname("LeftForeArm"), bname("LeftHand"), bname("RightForeArm"), bname("RightHand")]
        W = np.zeros((n, 4), dtype=np.float64)
        ax = np.abs(co[:, 0])
        t = np.clip((ax - (wrist_x - 0.020)) / 0.045, 0.0, 1.0)
        hand_w = 0.5 - 0.5 * np.cos(t * math.pi)
        fa_w = 1.0 - hand_w
        is_left = co[:, 0] >= 0.0
        W[is_left, 0] = fa_w[is_left]
        W[is_left, 1] = hand_w[is_left]
        W[~is_left, 2] = fa_w[~is_left]
        W[~is_left, 3] = hand_w[~is_left]
        smooth_and_commit_weights(piece_obj, W, bnames, smooth_iters=1)

    elif slot == "Feet":
        # 100% ANALYTICAL Leg (shin cuff) -> Foot (ankle/heel) -> ToeBase (forefoot)!
        foot_z = anat["l_foot"].z
        toe_y = anat["l_toe"].y
        bnames = [
            bname("LeftLeg"), bname("LeftFoot"), bname("LeftToeBase"),
            bname("RightLeg"), bname("RightFoot"), bname("RightToeBase"),
        ]
        W = np.zeros((n, 6), dtype=np.float64)
        z = co[:, 2]
        y = co[:, 1]
        shin_t = np.clip((z - (foot_z + 0.015)) / 0.095, 0.0, 1.0)
        shin_w = 0.5 - 0.5 * np.cos(shin_t * math.pi)
        # Toe bend forward of ToeBase (remember -Y is forward in Blender!)
        toe_t = np.clip(((toe_y + 0.015) - y) / 0.055, 0.0, 1.0) * (1.0 - np.clip((z - 0.09) / 0.04, 0.0, 1.0))
        toe_w = (0.5 - 0.5 * np.cos(toe_t * math.pi)) * (1.0 - shin_w)
        foot_w = np.maximum(0.0, 1.0 - shin_w - toe_w)
        is_left = co[:, 0] >= 0.0
        W[is_left, 0] = shin_w[is_left]
        W[is_left, 1] = foot_w[is_left]
        W[is_left, 2] = toe_w[is_left]
        W[~is_left, 3] = shin_w[~is_left]
        W[~is_left, 4] = foot_w[~is_left]
        W[~is_left, 5] = toe_w[~is_left]
        smooth_and_commit_weights(piece_obj, W, bnames, smooth_iters=1)

    else:
        # LegShinKnee (Pants): whitelisted DATA_TRANSFER + strict sagittal barrier + 3 smooth passes
        allowed = {
            bname("Hips"), bname("Spine"),
            bname("LeftUpLeg"), bname("LeftLeg"), bname("LeftFoot"),
            bname("RightUpLeg"), bname("RightLeg"), bname("RightFoot"),
        }
        for vg in body.vertex_groups:
            piece_obj.vertex_groups.new(name=vg.name)

        bpy.ops.object.select_all(action="DESELECT")
        piece_obj.select_set(True)
        bpy.context.view_layer.objects.active = piece_obj
        dt = piece_obj.modifiers.new("WeightTransfer", "DATA_TRANSFER")
        dt.object = body
        dt.use_vert_data = True
        dt.data_types_verts = {"VGROUP_WEIGHTS"}
        dt.vert_mapping = "POLYINTERP_NEAREST"
        bpy.ops.object.datalayout_transfer(modifier=dt.name)
        bpy.ops.object.modifier_apply(modifier=dt.name)

        all_bnames = [vg.name for vg in piece_obj.vertex_groups]
        keep_idx = [i for i, bn in enumerate(all_bnames) if bn in allowed]
        bnames = [all_bnames[i] for i in keep_idx]
        idx_map = {old_i: new_i for new_i, old_i in enumerate(keep_idx)}
        W = np.zeros((n, len(bnames)), dtype=np.float64)
        for v in piece_obj.data.vertices:
            for g in v.groups:
                if g.group in idx_map:
                    W[v.index, idx_map[g.group]] = g.weight

        # Strict sagittal barrier below crotch
        left_cols = [i for i, bn in enumerate(bnames) if "Left" in bn]
        right_cols = [i for i, bn in enumerate(bnames) if "Right" in bn]
        mask_left = co[:, 0] > 0.008
        mask_right = co[:, 0] < -0.008
        if right_cols:
            W[np.ix_(mask_left, right_cols)] = 0.0
        if left_cols:
            W[np.ix_(mask_right, left_cols)] = 0.0

        # Ensure Hips is index 0 fallback
        hips_bn = bname("Hips")
        if hips_bn in bnames and bnames[0] != hips_bn:
            hi = bnames.index(hips_bn)
            bnames[0], bnames[hi] = bnames[hi], bnames[0]
            W[:, [0, hi]] = W[:, [hi, 0]]

        smooth_and_commit_weights(piece_obj, W, bnames, smooth_iters=3)

    # CRITICAL: Match AvatarBody's EXACT parent matrix_local = arm.matrix_world.inverted()
    piece_obj.parent = arm
    piece_obj.matrix_parent_inverse = mathutils.Matrix.Identity(4)
    piece_obj.matrix_local = arm.matrix_world.inverted()

    mod = piece_obj.modifiers.new("Armature", "ARMATURE")
    mod.object = arm


def export_skinned_fbx(piece_obj: bpy.types.Object, arm, out_fbx: str) -> None:
    bpy.context.scene.frame_set(1)
    bpy.ops.object.select_all(action="DESELECT")
    arm.select_set(True)
    piece_obj.select_set(True)
    bpy.context.view_layer.objects.active = arm
    os.makedirs(os.path.dirname(out_fbx), exist_ok=True)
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


def process_one(item: Dict[str, Any], from_display: bool) -> Dict[str, Any]:
    t0 = time.time()
    fkey = item["file_key"]
    slot = item["slot"]
    kind = item["kind"]
    preserve_mats = (kind == "crown_multimat")
    target_tris = 7500 if slot in ("Armor", "LegShinKnee") else 6800

    bpy.ops.wm.read_factory_settings(use_empty=True)
    display_fbx = os.path.join(OUT_MODEL_DIR, f"{fkey}.fbx")

    if from_display:
        base_obj = import_display_fbx(display_fbx, fkey, preserve_mats)
    else:
        base_obj = import_and_decimate_glb(item["glb"], fkey, target_tris, preserve_mats)
        disp = build_display_mesh(base_obj, kind, fkey)
        export_static_fbx(disp, display_fbx)
        bpy.data.objects.remove(disp, do_unlink=True)

    tris = sum(max(1, len(p.vertices) - 2) for p in base_obj.data.polygons)
    out_info: Dict[str, Any] = {"file_key": fkey, "slot": slot, "kind": kind, "tris": tris}

    for suffix, avatar_fbx, is_female in (("_M", AVATAR_M_FBX, False), ("_F", AVATAR_F_FBX, True)):
        arm, body = load_avatar_reference(avatar_fbx)
        anat = measure_avatar_anatomy(arm, body, is_female)
        piece_name = f"{fkey}{suffix}"

        if slot == "Armor":
            fitted = fit_chestplate(base_obj, kind, arm, body, anat, is_female, piece_name)
        elif slot == "LegShinKnee":
            fitted = fit_pants(base_obj, arm, body, anat, is_female, piece_name)
        elif slot == "Feet":
            fitted = fit_boots(base_obj, kind, from_display, arm, body, anat, is_female, piece_name)
        elif slot == "Headpiece":
            fitted = fit_headpiece(base_obj, kind, arm, body, anat, is_female, piece_name)
        elif slot == "Gloves":
            fitted = fit_gloves(base_obj, kind, from_display, arm, body, anat, is_female, piece_name)
        else:
            raise ValueError(f"Unknown slot {slot}")

        co_out = get_verts_np(fitted)
        mn, mx = co_out.min(axis=0), co_out.max(axis=0)
        out_info[f"bbox{suffix}"] = [
            round(float(mx[0] - mn[0]), 3),
            round(float(mx[1] - mn[1]), 3),
            round(float(mx[2] - mn[2]), 3),
            round(float(mn[2]), 3),
            round(float(mx[2]), 3),
        ]

        transfer_weights_and_bind(fitted, arm, body, anat, slot, kind)
        out_fbx = os.path.join(OUT_MODEL_DIR, f"{fkey}{suffix}.fbx")
        export_skinned_fbx(fitted, arm, out_fbx)

        for o in (fitted, body, arm):
            if o.name in bpy.data.objects:
                bpy.data.objects.remove(o, do_unlink=True)

    out_info["secs"] = round(time.time() - t0, 2)
    print(f"[OK V2] {fkey:32s} ({slot:11s}) tris={tris:5d} F_whd_z={out_info['bbox_F']} M_whd_z={out_info['bbox_M']} ({out_info['secs']}s)")
    return out_info


def main():
    args = parse_args()
    with open(args.plan, "r", encoding="utf-8") as f:
        plan = json.load(f)

    only_set = {x.strip() for x in args.only.split(",") if x.strip()}
    items = [it for it in plan if (not only_set or it["file_key"] in only_set or it["id"] in only_set)]
    items = items[args.start : args.end]
    print(f"Processing {len(items)} equipment items (from_display={args.from_display})...")
    t_all = time.time()
    results = []
    for it in items:
        results.append(process_one(it, args.from_display))
    print(f"DONE {len(results)} items in {time.time() - t_all:.1f}s")


if __name__ == "__main__":
    main()
