"""
PLANET DISCOVER — 38-Piece 3D Equipment Normalization, Avatar Fitting & Weight Transfer Pipeline.

For each equipment piece in `equipment_38_plan.json`, generates:
  1. `Game/Assets/Resources/Models/Equipment/<file_key>.fbx`   (centered showcase mesh for UI 3D Viewer & Ground Loot Drops)
  2. `Game/Assets/Resources/Models/Equipment/<file_key>_M.fbx` (anatomically fitted & skinned onto Avatar_M01 1.82m)
  3. `Game/Assets/Resources/Models/Equipment/<file_key>_F.fbx` (anatomically fitted & skinned onto Avatar_F01 1.72m)

Usage:
  blender --background --python BlenderSource/Scripts/process_38_equipment_pack.py -- \
    --plan <path/to/equipment_38_plan.json> \
    [--only eq_t4_hv_tita_solar,cal_t4_grevas_guardiao,...] \
    [--start 0 --end 19]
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

    # Remove imported empties/lights/cameras
    for o in list(bpy.data.objects):
        if o != obj and o.type not in ("ARMATURE", "MESH"):
            bpy.data.objects.remove(o, do_unlink=True)

    obj.name = file_key
    obj.data.name = file_key + "_Mesh"

    # Weld unwelded glTF vertices BEFORE decimation (UVs are stored on face-loops, so seams stay 100% intact!)
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-4)
    loose_pre = [v for v in bm.verts if not v.link_faces]
    if loose_pre:
        bmesh.ops.delete(bm, geom=loose_pre, context="VERTS")
    bm.to_mesh(obj.data)
    bm.free()
    obj.data.update()

    # Decimate high-poly AI meshes cleanly
    orig_tris = sum(max(1, len(p.vertices) - 2) for p in obj.data.polygons)
    if orig_tris > int(target_tris * 1.15):
        mod = obj.modifiers.new("Decimate", "DECIMATE")
        mod.decimate_type = "COLLAPSE"
        mod.ratio = max(0.004, min(1.0, float(target_tris) / float(orig_tris)))
        mod.use_collapse_triangulate = True
        bpy.context.view_layer.objects.active = obj
        bpy.ops.object.modifier_apply(modifier=mod.name)

    # Purge any loose/orphan vertices left over after decimation
    bm2 = bmesh.new()
    bm2.from_mesh(obj.data)
    loose_post = [v for v in bm2.verts if not v.link_faces]
    if loose_post:
        bmesh.ops.delete(bm2, geom=loose_post, context="VERTS")
    bm2.to_mesh(obj.data)
    bm2.free()
    obj.data.update()

    # Smooth shading
    obj.data.polygons.foreach_set("use_smooth", [True] * len(obj.data.polygons))

    if not preserve_materials:
        wire_external_pbr_material(obj, file_key)
    else:
        # Preserve multi-materials (e.g. elm_t3_diadema_astral) and boost crystal glow subtly
        for mat in obj.data.materials:
            if mat and mat.use_nodes:
                bsdf = next((n for n in mat.node_tree.nodes if n.type == "BSDF_PRINCIPLED"), None)
                if bsdf and any(k in mat.name.lower() for k in ("aster", "starlight", "violet", "indigo", "iolite")):
                    bc = bsdf.inputs["Base Color"].default_value
                    if "Emission Color" in bsdf.inputs:
                        bsdf.inputs["Emission Color"].default_value = (bc[0], bc[1], bc[2], 1.0)
                        bsdf.inputs["Emission Strength"].default_value = 0.75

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
    """Keep only polygons whose centroid X is > 0 (left) or <= 0 (right)."""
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
    # Remove loose vertices/edges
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

    # For single boots -> make a clean side-by-side L+R pair for showcase!
    if kind == "boot_single":
        mn, mx = co.min(axis=0), co.max(axis=0)
        sz = mx - mn
        co -= 0.5 * (mn + mx)
        # Put original on +X (left boot), mirrored on -X (right boot) with natural spacing
        co[:, 0] += sz[0] * 0.62
        set_verts_np(disp, co)
        other = mirror_x_copy(disp, f"{file_key}_Display_R")
        disp = join_objects([disp, other], f"{file_key}_Display")
        co = get_verts_np(disp)

    elif kind in ("glove_single_down_back", "glove_single_down_palm", "glove_single_up_back"):
        # Orient cleanly upright (fingers UP, back of hand facing -Y front) and mirror into a crisp showcase pair!
        if kind in ("glove_single_down_back", "glove_single_down_palm"):
            # Flip fingers up while keeping back-of-hand facing -Y (rot Y 180: X->-X, Z->-Z, Y unchanged!)
            co = np.stack([-co[:, 0], co[:, 1], -co[:, 2]], axis=-1)
        # Center & place pair side by side
        mn, mx = co.min(axis=0), co.max(axis=0)
        sz = mx - mn
        co -= 0.5 * (mn + mx)
        co[:, 0] += sz[0] * 0.65
        set_verts_np(disp, co)
        other = mirror_x_copy(disp, f"{file_key}_Display_Pair")
        disp = join_objects([disp, other], f"{file_key}_Display")
        co = get_verts_np(disp)

    # Normalize max dimension to 0.72m and center at origin (0,0,0)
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


def push_outside_body(piece_obj: bpy.types.Object, body_obj: bpy.types.Object, min_clear: float,
                      z_min_filter: float = -10.0, z_max_filter: float = 10.0, max_push: float = 0.045) -> int:
    """Push any armor vertices closer than `min_clear` to `body_obj` gently outward along body surface normal."""
    deps = bpy.context.evaluated_depsgraph_get()
    body_eval = body_obj.evaluated_get(deps)
    body_inv = body_eval.matrix_world.inverted()
    body_mat = body_eval.matrix_world
    body_rot = body_mat.to_3x3()

    co = get_verts_np(piece_obj)
    pushed = 0
    for i in range(len(co)):
        z = co[i, 2]
        if z < z_min_filter or z > z_max_filter:
            continue
        pt = mathutils.Vector((float(co[i, 0]), float(co[i, 1]), float(z)))
        ok, loc, norm, _ = body_eval.closest_point_on_mesh(body_inv @ pt)
        if not ok:
            continue
        loc_w = body_mat @ loc
        norm_w = (body_rot @ norm).normalized()
        diff = pt - loc_w
        if diff.length > 0.14:
            continue
        signed = diff.dot(norm_w)
        if signed < min_clear:
            delta = min(max_push, min_clear - signed)
            pt_new = pt + norm_w * delta
            co[i, 0], co[i, 1], co[i, 2] = pt_new.x, pt_new.y, pt_new.z
            pushed += 1
    if pushed > 0:
        set_verts_np(piece_obj, co)
    return pushed


def fit_chestplate(base_obj: bpy.types.Object, kind: str, arm, body, is_female: bool, name: str) -> bpy.types.Object:
    obj = duplicate_mesh_obj(base_obj, name)
    co = get_verts_np(obj)

    hips = bone_pos(arm, "Hips")
    neck = bone_pos(arm, "Neck")
    l_arm = bone_pos(arm, "LeftArm")
    knee_z = bone_pos(arm, "LeftLeg").z

    # Measure avatar torso core bounding box
    bv = np.array([body.matrix_world @ v.co for v in body.data.vertices])
    tv = bv[(bv[:, 2] >= hips.z) & (bv[:, 2] <= neck.z) & (np.abs(bv[:, 0]) <= abs(l_arm.x) + 0.03)]
    body_cy = 0.5 * (float(tv[:, 1].min()) + float(tv[:, 1].max())) - (0.014 if is_female else 0.008)
    body_depth = float(tv[:, 1].max() - tv[:, 1].min())
    body_shoulder_w = abs(l_arm.x) * 2.0  # ~0.41m M01, ~0.38m F01

    # Target Z range depending on chestplate silhouette
    z_top = neck.z + (0.072 if not is_female else 0.066)
    if kind == "chest_long":
        z_bot = knee_z + 0.04
    elif kind == "chest_skirt":
        z_bot = hips.z - (0.24 if not is_female else 0.22)
    else:
        z_bot = hips.z - (0.055 if not is_female else 0.052)

    # Normalize raw chestplate
    mn, mx = co.min(axis=0), co.max(axis=0)
    raw_h = max(1e-4, float(mx[2] - mn[2]))
    raw_cx = 0.5 * float(np.percentile(co[:, 0], 5) + np.percentile(co[:, 0], 95))
    raw_cy = 0.5 * float(np.percentile(co[:, 1], 5) + np.percentile(co[:, 1], 95))

    # Measure raw core torso width (mid-chest band 30%..72% height) so wide spikes don't shrink the chest too small!
    z_frac = (co[:, 2] - mn[2]) / raw_h
    mid_band = (z_frac >= 0.30) & (z_frac <= 0.72)
    raw_core_w = float(np.percentile(co[mid_band, 0], 96) - np.percentile(co[mid_band, 0], 4)) if np.any(mid_band) else float(mx[0] - mn[0])
    raw_core_d = float(np.percentile(co[mid_band, 1], 96) - np.percentile(co[mid_band, 1], 4)) if np.any(mid_band) else float(mx[1] - mn[1])

    target_h = z_top - z_bot
    sz = target_h / raw_h
    target_core_w = body_shoulder_w * (1.24 if not is_female else 1.24)
    target_core_d = body_depth * (1.22 if not is_female else 1.30)

    sx = np.clip(target_core_w / max(1e-4, raw_core_w), sz * 0.85, sz * 1.40)
    sy = np.clip(target_core_d / max(1e-4, raw_core_d), sz * 0.90, sz * 1.52)

    co[:, 0] = (co[:, 0] - raw_cx) * sx
    co[:, 1] = (co[:, 1] - raw_cy) * sy + body_cy
    co[:, 2] = (co[:, 2] - mn[2]) * sz + z_bot
    set_verts_np(obj, co)

    push_outside_body(
        obj, body,
        min_clear=0.017 if is_female else 0.014,
        z_min_filter=hips.z - 0.15, z_max_filter=neck.z + 0.05, max_push=0.045
    )
    return obj


def fit_pants(base_obj: bpy.types.Object, arm, body, is_female: bool, name: str) -> bpy.types.Object:
    obj = duplicate_mesh_obj(base_obj, name)
    co = get_verts_np(obj)

    hips = bone_pos(arm, "Hips")
    l_up = bone_pos(arm, "LeftUpLeg")
    l_knee = bone_pos(arm, "LeftLeg")
    l_foot = bone_pos(arm, "LeftFoot")

    z_top = hips.z + (0.048 if not is_female else 0.045)
    z_bot = l_foot.z - 0.012

    mn, mx = co.min(axis=0), co.max(axis=0)
    raw_h = max(1e-4, float(mx[2] - mn[2]))
    raw_cx = 0.5 * float(mn[0] + mx[0])
    raw_cy = 0.5 * float(mn[1] + mx[1])

    # Scale Z to exact waist-to-ankle height
    sz = (z_top - z_bot) / raw_h
    bv = np.array([body.matrix_world @ v.co for v in body.data.vertices])
    hv = bv[(bv[:, 2] >= hips.z - 0.12) & (bv[:, 2] <= hips.z + 0.06)]
    body_hip_w = float(hv[:, 0].max() - hv[:, 0].min())
    body_hip_d = float(hv[:, 1].max() - hv[:, 1].min())

    top_mask = co[:, 2] >= (mn[2] + 0.78 * raw_h)
    raw_hip_w = float(np.percentile(co[top_mask, 0], 96) - np.percentile(co[top_mask, 0], 4)) if np.any(top_mask) else float(mx[0] - mn[0])
    raw_hip_d = float(np.percentile(co[top_mask, 1], 96) - np.percentile(co[top_mask, 1], 4)) if np.any(top_mask) else float(mx[1] - mn[1])

    sx = np.clip((body_hip_w * 1.12) / max(1e-4, raw_hip_w), sz * 0.82, sz * 1.30)
    sy = np.clip((body_hip_d * 1.14) / max(1e-4, raw_hip_d), sz * 0.85, sz * 1.38)

    co[:, 0] = (co[:, 0] - raw_cx) * sx
    co[:, 1] = (co[:, 1] - raw_cy) * sy + hips.y
    co[:, 2] = (co[:, 2] - mn[2]) * sz + z_bot

    # Smoothly shear each leg (below crotch) to follow exact UpLeg -> Knee -> Ankle centerline of Avatar!
    crotch_z = l_up.z - 0.04
    below = co[:, 2] < crotch_z
    if np.any(below):
        z_arr = co[:, 2]
        u = np.clip((crotch_z - z_arr) / max(1e-4, crotch_z - l_foot.z), 0.0, 1.0)
        bot_l = (z_arr < (z_bot + 0.18 * (z_top - z_bot))) & (co[:, 0] > 0.0)
        bot_r = (z_arr < (z_bot + 0.18 * (z_top - z_bot))) & (co[:, 0] < 0.0)
        cur_lx = float(np.median(co[bot_l, 0])) if np.any(bot_l) else l_up.x
        cur_rx = float(np.median(co[bot_r, 0])) if np.any(bot_r) else -l_up.x
        cur_ly = float(np.median(co[bot_l, 1])) if np.any(bot_l) else hips.y

        dx_l = (l_foot.x - cur_lx)
        dx_r = (-l_foot.x - cur_rx)
        dy_leg = (l_foot.y - cur_ly)

        left_blend = np.clip((co[:, 0] + 0.03) / 0.06, 0.0, 1.0)
        dx = left_blend * dx_l + (1.0 - left_blend) * dx_r
        co[:, 0] += dx * u
        co[:, 1] += dy_leg * u

    set_verts_np(obj, co)
    push_outside_body(obj, body, min_clear=0.009, z_min_filter=l_foot.z - 0.02, z_max_filter=z_top + 0.02, max_push=0.030)
    return obj


def fit_single_boot_to_foot(boot_obj: bpy.types.Object, arm, body, is_left: bool, is_female: bool) -> None:
    co = get_verts_np(boot_obj)
    side = "Left" if is_left else "Right"
    foot = bone_pos(arm, side + "Foot")
    toe = bone_pos(arm, side + "ToeBase")

    bv = np.array([body.matrix_world @ v.co for v in body.data.vertices])
    if is_left:
        fv = bv[(bv[:, 2] <= 0.25) & (bv[:, 0] > 0.0)]
    else:
        fv = bv[(bv[:, 2] <= 0.25) & (bv[:, 0] < 0.0)]

    target_w = float(fv[:, 0].max() - fv[:, 0].min()) * 1.18
    target_l = float(fv[:, 1].max() - fv[:, 1].min()) * 1.14
    target_h = 0.305 if not is_female else 0.285

    mn, mx = co.min(axis=0), co.max(axis=0)
    raw_sz = np.maximum(mx - mn, 1e-4)
    target_cx = 0.5 * float(fv[:, 0].min() + fv[:, 0].max())
    target_cy = 0.5 * float(fv[:, 1].min() + fv[:, 1].max())

    fdir = toe - foot
    yaw = math.atan2(fdir.x, -fdir.y)
    yaw = max(-0.22, min(0.22, yaw * 0.65))

    sx = target_w / raw_sz[0]
    sy = target_l / raw_sz[1]
    sz = target_h / raw_sz[2]
    s_avg = (sx + sy + sz) / 3.0
    sx = np.clip(sx, s_avg * 0.80, s_avg * 1.25)
    sy = np.clip(sy, s_avg * 0.82, s_avg * 1.25)
    sz = np.clip(sz, s_avg * 0.78, s_avg * 1.25)

    cx0 = 0.5 * (mn[0] + mx[0])
    cy0 = 0.5 * (mn[1] + mx[1])
    x = (co[:, 0] - cx0) * sx
    y = (co[:, 1] - cy0) * sy
    z = (co[:, 2] - mn[2]) * sz - 0.014

    cy_r, sy_r = math.cos(yaw), math.sin(yaw)
    rx = x * cy_r - y * sy_r + target_cx
    ry = x * sy_r + y * cy_r + target_cy
    co = np.stack([rx, ry, z], axis=-1)
    set_verts_np(boot_obj, co)


def fit_boots(base_obj: bpy.types.Object, kind: str, arm, body, is_female: bool, name: str) -> bpy.types.Object:
    if kind == "boot_single":
        left_b = duplicate_mesh_obj(base_obj, name + "_L")
        right_b = mirror_x_copy(base_obj, name + "_R")
    else:
        left_b = split_by_x_side(base_obj, keep_positive_x=True, name=name + "_L")
        right_b = split_by_x_side(base_obj, keep_positive_x=False, name=name + "_R")

    fit_single_boot_to_foot(left_b, arm, body, is_left=True, is_female=is_female)
    fit_single_boot_to_foot(right_b, arm, body, is_left=False, is_female=is_female)

    combined = join_objects([left_b, right_b], name)
    push_outside_body(combined, body, min_clear=0.008, z_min_filter=0.02, z_max_filter=0.32, max_push=0.025)
    return combined


def fit_headpiece(base_obj: bpy.types.Object, kind: str, arm, body, is_female: bool, name: str) -> bpy.types.Object:
    obj = duplicate_mesh_obj(base_obj, name)
    co = get_verts_np(obj)

    neck = bone_pos(arm, "Neck")

    # Measure cranium bbox strictly around center (|X| < 0.13 so female long hair is excluded!)
    bv = np.array([body.matrix_world @ v.co for v in body.data.vertices])
    cv = bv[(bv[:, 2] >= neck.z + 0.03) & (np.abs(bv[:, 0]) <= 0.135)]
    c_w = float(np.percentile(cv[:, 0], 98) - np.percentile(cv[:, 0], 2))
    c_d = float(np.percentile(cv[:, 1], 98) - np.percentile(cv[:, 1], 2))
    c_cy = 0.5 * float(np.percentile(cv[:, 1], 2) + np.percentile(cv[:, 1], 98))
    c_zmin = float(neck.z + 0.02)
    c_zmax = float(np.percentile(cv[:, 2], 99.5))
    c_h = max(0.20, c_zmax - c_zmin)

    mn, mx = co.min(axis=0), co.max(axis=0)
    raw_sz = np.maximum(mx - mn, 1e-4)
    raw_cx = 0.5 * (mn[0] + mx[0])
    raw_cy = 0.5 * (mn[1] + mx[1])

    if kind == "helm_full":
        # Full helmet encloses entire head generously (HideHead clips skin underneath in Unity too)
        target_h = c_h * 1.18
        sc = target_h / raw_sz[2]
        sx = np.clip((c_w * 1.32) / raw_sz[0], sc * 0.90, sc * 1.25)
        sy = np.clip((c_d * 1.26) / raw_sz[1], sc * 0.90, sc * 1.25)
        co[:, 0] = (co[:, 0] - raw_cx) * sx
        co[:, 1] = (co[:, 1] - raw_cy) * sy + c_cy - 0.014
        co[:, 2] = (co[:, 2] - mn[2]) * sc + (c_zmin - 0.018)
    else:
        # Crown / Diadem sits cleanly on upper forehead / temples
        target_w = c_w * (1.18 if kind == "crown" else 1.22)
        sc = target_w / raw_sz[0]
        co[:, 0] = (co[:, 0] - raw_cx) * sc
        co[:, 1] = (co[:, 1] - raw_cy) * sc + c_cy - 0.008
        crown_base_z = c_zmax - (0.095 if not is_female else 0.090)
        co[:, 2] = (co[:, 2] - mn[2]) * sc + crown_base_z

    set_verts_np(obj, co)
    return obj


def orient_glove_to_left_hand_space(co: np.ndarray, kind: str) -> Tuple[np.ndarray, bool]:
    """
    Transform raw glove coordinates into canonical Left-Hand orientation:
      +X = cuff -> fingertips
      +Z = back of hand (up)
      -Y = thumb side (front)
    Returns (oriented_co, was_mirrored_det_neg).
    """
    if kind == "glove_single_down_back":
        # Raw is RIGHT hand: fingers=-Z, back=-Y, thumb=+X -> mirror to LEFT hand (det=-1)
        return np.stack([-co[:, 2], -co[:, 0], -co[:, 1]], axis=-1), True
    elif kind == "glove_single_down_palm":
        # Visually verified on [36] luv_t4_manoplas_ouro_solar: fingers=-Z, back with wing+sun=-Y, thumb=-X -> LEFT hand directly (det=+1)!
        # Check det of [tx=-bz, ty=+bx, tz=-by]: Row1=(0,0,-1), Row2=(1,0,0), Row3=(0,-1,0) -> det = (-1)*(0 - 0 + ... wait: -1*(-1 - 0) = +1)!
        return np.stack([-co[:, 2], co[:, 0], -co[:, 1]], axis=-1), False
    elif kind == "glove_single_up_back":
        # Raw is LEFT hand: fingers=+Z, back=-Y, thumb=+X (det=+1)!
        return np.stack([co[:, 2], -co[:, 0], -co[:, 1]], axis=-1), False
    else:
        # glove_pair split Left half (X > 0): fingers=-Y, outer pinky=+X, back=+Z (det=+1)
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
        lx2 = lx * ca - lz * sa
        lz2 = lx * sa + lz * ca
        return np.stack([lx2, ly, lz2], axis=-1), False


def fit_gloves(base_obj: bpy.types.Object, kind: str, arm, body, is_female: bool, name: str) -> bpy.types.Object:
    if kind == "glove_pair":
        left_raw = split_by_x_side(base_obj, keep_positive_x=True, name=name + "_L")
    else:
        left_raw = duplicate_mesh_obj(base_obj, name + "_L")

    co = get_verts_np(left_raw)
    co, flipped = orient_glove_to_left_hand_space(co, kind)
    set_verts_np(left_raw, co)
    if flipped:
        bm = bmesh.new()
        bm.from_mesh(left_raw.data)
        bmesh.ops.reverse_faces(bm, faces=bm.faces)
        bm.to_mesh(left_raw.data)
        bm.free()
        left_raw.data.update()

    # Measure Avatar Left Forearm/Hand target region centered directly on LeftHand/LeftForeArm axis
    l_elbow = bone_pos(arm, "LeftForeArm")
    l_wrist = bone_pos(arm, "LeftHand")
    bv = np.array([body.matrix_world @ v.co for v in body.data.vertices])
    x_tip = float(bv[:, 0].max()) + 0.018
    x_cuff = float(l_elbow.x * 0.45 + l_wrist.x * 0.55)
    hand_verts = bv[bv[:, 0] >= x_cuff]
    y_center = 0.5 * float(hand_verts[:, 1].min() + hand_verts[:, 1].max())
    z_center = float(l_wrist.z) + 0.008  # slightly raised to envelope fingers & wrist cleanly
    target_len = max(0.25, x_tip - x_cuff)
    target_w = float(hand_verts[:, 1].max() - hand_verts[:, 1].min()) * 1.24
    target_t = float(hand_verts[:, 2].max() - hand_verts[:, 2].min()) * 1.42

    co = get_verts_np(left_raw)
    mn, mx = co.min(axis=0), co.max(axis=0)
    raw_sz = np.maximum(mx - mn, 1e-4)

    sx = target_len / raw_sz[0]
    sy = np.clip(target_w / raw_sz[1], sx * 0.85, sx * 1.32)
    sz = np.clip(target_t / raw_sz[2], sx * 0.88, sx * 1.45)

    co[:, 0] = (co[:, 0] - mn[0]) * sx + x_cuff
    co[:, 1] = (co[:, 1] - 0.5 * (mn[1] + mx[1])) * sy + y_center
    co[:, 2] = (co[:, 2] - 0.5 * (mn[2] + mx[2])) * sz + z_center
    arm_slope = (l_wrist.z - l_elbow.z) / max(1e-4, l_wrist.x - l_elbow.x)
    co[:, 2] += (co[:, 0] - l_wrist.x) * arm_slope
    set_verts_np(left_raw, co)

    right_g = mirror_x_copy(left_raw, name + "_R")
    combined = join_objects([left_raw, right_g], name)
    return combined


def transfer_weights_and_bind(piece_obj: bpy.types.Object, arm, body, slot: str) -> None:
    """
    Bind `piece_obj` to `arm` matching `AvatarBody`'s exact matrix_local = arm.matrix_world.inverted()
    so Unity's SkinnedMeshRenderer bindposes match Avatar_M01/F01 100.0% identically!
    """
    piece_obj.vertex_groups.clear()

    if slot == "Headpiece":
        # Helmets & Crowns follow mixamorig:Head 100% rigidly via skinning (zero axis ambiguity!)
        head_bone_name = "mixamorig:Head" if "mixamorig:Head" in arm.data.bones else "Head"
        vg = piece_obj.vertex_groups.new(name=head_bone_name)
        all_idx = list(range(len(piece_obj.data.vertices)))
        vg.add(all_idx, 1.0, "REPLACE")
    else:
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

        # Apply sagittal barrier for bilateral slots (Legs, Boots, Gloves) + Limit 4 + Normalize
        me = piece_obj.data
        n = len(me.vertices)
        bnames = [vg.name for vg in piece_obj.vertex_groups]
        nb = max(1, len(bnames))
        W = np.zeros((n, nb), dtype=np.float64)
        for v in me.vertices:
            for g in v.groups:
                if 0 <= g.group < nb:
                    W[v.index, g.group] = g.weight

        if slot in ("LegShinKnee", "Feet", "Gloves"):
            co = get_verts_np(piece_obj)
            left_cols = [i for i, bn in enumerate(bnames) if "Left" in bn]
            right_cols = [i for i, bn in enumerate(bnames) if "Right" in bn]
            # Prevent left limb vertices from getting right-limb weights and vice versa!
            mask_left = co[:, 0] > 0.015
            mask_right = co[:, 0] < -0.015
            if right_cols:
                W[np.ix_(mask_left, right_cols)] = 0.0
            if left_cols:
                W[np.ix_(mask_right, left_cols)] = 0.0

        # Smooth 1 iteration via vertex adjacency
        bm = bmesh.new()
        bm.from_mesh(me)
        bm.verts.ensure_lookup_table()
        W_sm = W.copy()
        for v in bm.verts:
            nbrs = [e.other_vert(v).index for e in v.link_edges]
            if nbrs:
                W_sm[v.index] = 0.78 * W[v.index] + 0.22 * W[nbrs].mean(axis=0)
        bm.free()
        W = W_sm

        # Limit Total = 4, Clean = 0.01, Renormalize
        if nb > 4:
            part = np.argpartition(-W, 4, axis=1)[:, 4:]
            rows = np.arange(n)[:, None]
            W[rows, part] = 0.0
        W[W < 0.01] = 0.0
        s = W.sum(axis=1, keepdims=True)
        # Fallback for any zero-weight vertex: assign to dominant slot bone
        fallback_bone = {
            "Armor": "mixamorig:Spine2",
            "LegShinKnee": "mixamorig:Hips",
            "Feet": "mixamorig:LeftFoot",
            "Gloves": "mixamorig:LeftHand",
        }.get(slot, "mixamorig:Hips")
        fb_idx = bnames.index(fallback_bone) if fallback_bone in bnames else 0
        zero_rows = np.where(s[:, 0] <= 1e-6)[0]
        if len(zero_rows) > 0:
            W[zero_rows, fb_idx] = 1.0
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


def process_one(item: Dict[str, Any]) -> Dict[str, Any]:
    t0 = time.time()
    fkey = item["file_key"]
    slot = item["slot"]
    kind = item["kind"]
    glb = item["glb"]
    preserve_mats = (kind == "crown_multimat")

    target_tris = {
        "Armor": 8200,
        "LegShinKnee": 7800,
        "Feet": 3800 if kind == "boot_single" else 7600,
        "Headpiece": 12000 if preserve_mats else 7200,
        "Gloves": 3800 if kind.startswith("glove_single") else 7600,
    }.get(slot, 7500)

    bpy.ops.wm.read_factory_settings(use_empty=True)
    base_obj = import_and_decimate_glb(glb, fkey, target_tris, preserve_mats)

    # 1) Export centered showcase FBX (<file_key>.fbx)
    disp = build_display_mesh(base_obj, kind, fkey)
    out_disp = os.path.join(OUT_MODEL_DIR, f"{fkey}.fbx")
    export_static_fbx(disp, out_disp)
    disp_tris = sum(max(1, len(p.vertices) - 2) for p in disp.data.polygons)
    bpy.data.objects.remove(disp, do_unlink=True)

    # 2) Export Male (_M.fbx) and Female (_F.fbx) fitted & skinned onto Avatar_M01 / Avatar_F01
    sizes = {"display": os.path.getsize(out_disp)}
    for tag, avatar_fbx, is_female in (("M", AVATAR_M_FBX, False), ("F", AVATAR_F_FBX, True)):
        arm, body = load_avatar_reference(avatar_fbx)
        pname = f"{fkey}_{tag}"
        if slot == "Armor":
            piece = fit_chestplate(base_obj, kind, arm, body, is_female, pname)
        elif slot == "LegShinKnee":
            piece = fit_pants(base_obj, arm, body, is_female, pname)
        elif slot == "Feet":
            piece = fit_boots(base_obj, kind, arm, body, is_female, pname)
        elif slot == "Headpiece":
            piece = fit_headpiece(base_obj, kind, arm, body, is_female, pname)
        elif slot == "Gloves":
            piece = fit_gloves(base_obj, kind, arm, body, is_female, pname)
        else:
            raise ValueError(f"Unsupported slot {slot}")

        transfer_weights_and_bind(piece, arm, body, slot)
        out_sk = os.path.join(OUT_MODEL_DIR, f"{fkey}_{tag}.fbx")
        export_skinned_fbx(piece, arm, out_sk)
        sizes[tag] = os.path.getsize(out_sk)

        # Clean up avatar objects before next gender
        bpy.data.objects.remove(piece, do_unlink=True)
        bpy.data.objects.remove(body, do_unlink=True)
        bpy.data.objects.remove(arm, do_unlink=True)

    dt = time.time() - t0
    print(f"[OK] {fkey:30s} ({slot:11s}) tris={disp_tris:5d} sizes={sizes['display']//1024}K/{sizes['M']//1024}K/{sizes['F']//1024}K in {dt:.1f}s", flush=True)
    return {"id": item["id"], "file_key": fkey, "tris": disp_tris, "sizes": sizes, "sec": round(dt, 1)}


def main():
    args = parse_args()
    with open(args.plan, encoding="utf-8") as f:
        plan = json.load(f)

    if args.only:
        want = set(x.strip() for x in args.only.split(",") if x.strip())
        selected = [it for it in plan if it["file_key"] in want or it["id"] in want]
    else:
        selected = plan[args.start : args.end]

    os.makedirs(OUT_MODEL_DIR, exist_ok=True)
    for it in selected:
        process_one(it)


if __name__ == "__main__":
    main()
