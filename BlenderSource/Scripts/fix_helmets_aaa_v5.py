"""
PLANET DISCOVER — AAA Helmet Repair & Fit Pipeline (`fix_helmets_aaa_v5.py`).

Fixes the 2 helmet defects identified during the 8-helmet visual audit:
  1. `elm_t1_md_explorador` (`_F.fbx`, `_M.fbx`, display `.fbx`):
     Replaces the corrupted 1m exploded-polygon mesh from commit 76803400 with a clean,
     sculpted AAA white-ceramic sci-fi Explorer Helmet (panoramic dark-teal visor, armored
     chin guard, side comms discs, dual side camera pods, sculpted vents & neck collar)
     matching `Textures/UI/Items/elm_t1_md_explorador.png` and UV-mapped directly onto
     `Textures/Equipment/elm_t1_md_explorador_{albedo,normal,emissive}.png`.
  2. `elm_t4_coroa_estelar_F.fbx`:
     Elevates (+2.6cm Z), shifts slightly forward (-1.4cm Y), and scales (1.10x) the female
     crown so it crowns `Avatar_F01..F07`'s hair visibly instead of sinking into curls.
"""

from __future__ import annotations

import math
import os
import bmesh
import bpy
import mathutils
import numpy as np

REPO_ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
AVATAR_DIR = os.path.join(REPO_ROOT, "Game/Assets/Resources/Models/Characters/Avatars")
EQ_DIR = os.path.join(REPO_ROOT, "Game/Assets/Resources/Models/Equipment")
TEX_DIR = os.path.join(REPO_ROOT, "Game/Assets/Resources/Textures/Equipment")

FBX_EXPORT_OPTS = dict(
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

# Clean UV islands inside `elm_t1_md_explorador_albedo.png` (1024x1024, Blender V=0 bottom -> 1 top):
#   - White ceramic armor panel: u in [0.34, 0.56], v in [0.06, 0.19]
#   - Dark gunmetal frame/trim:  u in [0.33, 0.50], v in [0.30, 0.44]
#   - Glossy teal panoramic visor: u in [0.20, 0.27], v in [0.29, 0.40]
UV_CERAMIC = (0.35, 0.08, 0.55, 0.18)
UV_DARK = (0.34, 0.31, 0.49, 0.43)
UV_VISOR = (0.205, 0.295, 0.265, 0.395)


def wire_pbr_mat(obj: bpy.types.Object, key: str) -> None:
    obj.data.materials.clear()
    mat = bpy.data.materials.new(name=f"{key}_Mat")
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    out_n = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.inputs["Metallic"].default_value = 0.38
    bsdf.inputs["Roughness"].default_value = 0.32
    nt.links.new(bsdf.outputs["BSDF"], out_n.inputs["Surface"])

    albedo_p = os.path.join(TEX_DIR, f"{key}_albedo.png")
    if os.path.exists(albedo_p):
        t = nt.nodes.new("ShaderNodeTexImage")
        t.image = bpy.data.images.load(albedo_p, check_existing=True)
        nt.links.new(t.outputs["Color"], bsdf.inputs["Base Color"])
    normal_p = os.path.join(TEX_DIR, f"{key}_normal.png")
    if os.path.exists(normal_p):
        tn = nt.nodes.new("ShaderNodeTexImage")
        tn.image = bpy.data.images.load(normal_p, check_existing=True)
        tn.image.colorspace_settings.name = "Non-Color"
        nm = nt.nodes.new("ShaderNodeNormalMap")
        nt.links.new(tn.outputs["Color"], nm.inputs["Color"])
        nt.links.new(nm.outputs["Normal"], bsdf.inputs["Normal"])
    emis_p = os.path.join(TEX_DIR, f"{key}_emissive.png")
    if os.path.exists(emis_p):
        te = nt.nodes.new("ShaderNodeTexImage")
        te.image = bpy.data.images.load(emis_p, check_existing=True)
        if "Emission Color" in bsdf.inputs:
            nt.links.new(te.outputs["Color"], bsdf.inputs["Emission Color"])
            bsdf.inputs["Emission Strength"].default_value = 1.2
    obj.data.materials.append(mat)


def assign_uv_group(uv_layer, faces, region):
    """Project an entire face group continuously into `region` (ZERO per-face tiling / disco-ball artifacts!)."""
    if not faces:
        return
    u0, v0, u1, v1 = region
    verts = [l.vert.co for f in faces for l in f.loops]
    xs = [c.x for c in verts]
    ys = [c.y for c in verts]
    zs = [c.z for c in verts]
    x0, x1 = min(xs), max(xs)
    z0, z1 = min(zs), max(zs)
    dx = max(1e-4, x1 - x0)
    dz = max(1e-4, z1 - z0)
    for f in faces:
        for l in f.loops:
            c = l.vert.co
            # Smooth cylindrical/planar projection
            ang = math.atan2(c.x, -c.y) / math.pi  # [-1..1]
            tx = 0.5 + 0.45 * ang if (x1 - x0) > 0.08 else (c.x - x0) / dx
            ty = (c.z - z0) / dz
            tx = max(0.02, min(0.98, tx))
            ty = max(0.02, min(0.98, ty))
            l[uv_layer].uv = (u0 + tx * (u1 - u0), v0 + ty * (v1 - v0))


def build_explorer_helmet_mesh(name: str) -> bpy.types.Object:
    """
    Constructs a sculpted sci-fi Space Explorer helmet centered at origin (~0.24m W x 0.28m D x 0.28m H,
    front facing -Y, top +Z): white ceramic dome, recessed curved panoramic teal visor, angular chin guard,
    cheek armor plates, ear comms cylinders, dual side camera pods, top forehead vent, and neck ring.
    """
    bm = bmesh.new()
    uv_layer = bm.loops.layers.uv.new("UVMap")
    face_groups = {"ceramic": [], "dark": [], "visor": []}

    # 1. Main Cranial Shell (sculpted elongated UV sphere with brow ridge + angular jaw taper)
    ret = bmesh.ops.create_uvsphere(bm, u_segments=36, v_segments=24, radius=1.0)
    shell_verts = ret["verts"]
    shell_faces = list({f for v in shell_verts for f in v.link_faces})

    for v in shell_verts:
        x, y, z = v.co.x, v.co.y, v.co.z
        x *= 0.118
        y *= 0.140
        z *= 0.138

        if y > 0.0:
            y *= 1.04 + 0.08 * max(0.0, z / 0.138)
        if z < -0.02:
            t_jaw = min(1.0, (-0.02 - z) / 0.115)
            x *= (1.0 - 0.24 * t_jaw)
            if y < 0.0:
                y -= 0.018 * (1.0 - abs(x) / 0.118) * math.sin(t_jaw * math.pi * 0.85)
        is_visor = (y < -0.065) and (z > -0.036) and (z < 0.048) and (abs(x) < 0.096)
        if is_visor:
            vy = 1.0 - ((z - 0.006) / 0.044) ** 2 - (x / 0.098) ** 2
            if vy > 0.0:
                y += 0.009 * min(1.0, vy * 1.8)
        if (y < -0.055) and (z >= 0.044) and (z <= 0.072) and (abs(x) < 0.098):
            brow = math.sin(((z - 0.044) / 0.028) * math.pi) * max(0.0, 1.0 - (x / 0.10) ** 2)
            y -= 0.009 * brow
        if z > 0.078 and abs(x) < 0.042:
            crest = (1.0 - (abs(x) / 0.042) ** 2) * ((z - 0.078) / 0.06)
            z += 0.008 * crest
        if z < -0.105:
            z = -0.105 - 0.18 * (-0.105 - z)
        v.co = mathutils.Vector((x, y, z))

    for f in shell_faces:
        c = f.calc_center_median()
        if (c.y < -0.072) and (-0.032 < c.z < 0.044) and (abs(c.x) < 0.088):
            face_groups["visor"].append(f)
        elif (c.y < -0.062) and (-0.046 < c.z < 0.056) and (abs(c.x) < 0.102):
            face_groups["dark"].append(f)
        elif c.z < -0.090:
            face_groups["dark"].append(f)
        else:
            face_groups["ceramic"].append(f)

    def add_box(center, size, rot_deg=(0, 0, 0), group="ceramic", bevel=0.004):
        before_faces = set(bm.faces)
        mat = (
            mathutils.Matrix.Translation(center)
            @ mathutils.Euler([math.radians(a) for a in rot_deg]).to_matrix().to_4x4()
            @ mathutils.Matrix.Diagonal((size[0], size[1], size[2], 1.0))
        )
        r = bmesh.ops.create_cube(bm, size=1.0, matrix=mat)
        vs = r["verts"]
        es = list({e for v in vs for e in v.link_edges})
        if bevel > 0.0:
            bmesh.ops.bevel(bm, geom=es, offset=bevel, segments=2, affect="EDGES", clamp_overlap=True)
        face_groups[group].extend(f for f in bm.faces if f not in before_faces)

    def add_cyl(center, radius, depth, rot_deg=(0, 90, 0), segs=18, group="ceramic"):
        before_faces = set(bm.faces)
        mat = (
            mathutils.Matrix.Translation(center)
            @ mathutils.Euler([math.radians(a) for a in rot_deg]).to_matrix().to_4x4()
        )
        bmesh.ops.create_cone(
            bm, cap_ends=True, cap_tris=False, segments=segs, radius1=radius, radius2=radius * 0.92, depth=depth, matrix=mat
        )
        face_groups[group].extend(f for f in bm.faces if f not in before_faces)

    # 2. Forehead Dark Air-Intake Vent
    add_box((0.0, -0.072, 0.118), (0.056, 0.044, 0.016), rot_deg=(28, 0, 0), group="dark", bevel=0.003)

    # 3. Armored Chin Breath-Vent Plate & Chin Guard Trim
    add_box((0.0, -0.128, -0.078), (0.058, 0.036, 0.034), rot_deg=(-12, 0, 0), group="ceramic", bevel=0.005)
    add_box((0.0, -0.140, -0.082), (0.032, 0.016, 0.018), rot_deg=(-12, 0, 0), group="dark", bevel=0.003)

    # 4. Left & Right Comms Ear Discs + Cheek Guard Armor + Tactical Side Camera Pods
    for sgn in (-1.0, 1.0):
        add_cyl((sgn * 0.116, 0.010, -0.014), radius=0.038, depth=0.022, rot_deg=(0, sgn * 90, 0), group="ceramic")
        add_cyl((sgn * 0.123, 0.010, -0.014), radius=0.024, depth=0.012, rot_deg=(0, sgn * 90, 0), group="dark")
        add_box((sgn * 0.095, -0.055, -0.060), (0.032, 0.082, 0.038), rot_deg=(0, sgn * 8, -sgn * 22), group="ceramic", bevel=0.004)
        add_box((sgn * 0.124, -0.022, 0.042), (0.028, 0.056, 0.028), rot_deg=(6, 0, -sgn * 5), group="ceramic", bevel=0.004)
        add_box((sgn * 0.126, -0.048, 0.043), (0.020, 0.010, 0.020), rot_deg=(6, 0, -sgn * 5), group="dark", bevel=0.002)

    # 5. Sculpted Armored Neck Seal & Collar Base (bridges cleanly down onto shoulders)
    add_cyl((0.0, 0.016, -0.132), radius=0.076, depth=0.068, rot_deg=(6, 0, 0), segs=24, group="dark")
    add_cyl((0.0, 0.016, -0.164), radius=0.096, depth=0.028, rot_deg=(6, 0, 0), segs=24, group="ceramic")

    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    assign_uv_group(uv_layer, face_groups["ceramic"], UV_CERAMIC)
    assign_uv_group(uv_layer, face_groups["dark"], UV_DARK)
    assign_uv_group(uv_layer, face_groups["visor"], UV_VISOR)

    mesh = bpy.data.meshes.new(name + "_Mesh")
    bm.to_mesh(mesh)
    bm.free()
    mesh.polygons.foreach_set("use_smooth", [True] * len(mesh.polygons))
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    wire_pbr_mat(obj, "elm_t1_md_explorador")
    return obj


def export_explorer_helmets():
    # 1. Display mesh `elm_t1_md_explorador.fbx`
    bpy.ops.wm.read_factory_settings(use_empty=True)
    disp = build_explorer_helmet_mesh("elm_t1_md_explorador")
    disp.scale = (2.1, 2.1, 2.1)
    bpy.context.view_layer.objects.active = disp
    disp.select_set(True)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    bpy.ops.export_scene.fbx(
        filepath=os.path.join(EQ_DIR, "elm_t1_md_explorador.fbx"),
        use_selection=True,
        apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_UNITS",
        object_types={"MESH"},
        mesh_smooth_type="FACE",
        bake_anim=False,
        path_mode="AUTO",
        embed_textures=False,
        axis_forward="-Z",
        axis_up="Y",
    )
    print("EXPORTED CLEAN DISPLAY: elm_t1_md_explorador.fbx")

    # 2. Rigged `_F.fbx` and `_M.fbx` positioned cleanly at full anatomical cranium height (+4cm higher than v1!)
    for gender, scale_xyz, offset_yz in [
        ("F", (1.03, 1.05, 1.08), (-0.015, 0.132)),
        ("M", (1.12, 1.14, 1.16), (-0.020, 0.146)),
    ]:
        bpy.ops.wm.read_factory_settings(use_empty=True)
        av_path = os.path.join(AVATAR_DIR, f"Avatar_{gender}01.fbx")
        bpy.ops.import_scene.fbx(filepath=av_path)
        arm = [o for o in bpy.data.objects if o.type == "ARMATURE"][0]
        for o in list(bpy.data.objects):
            if o != arm:
                bpy.data.objects.remove(o, do_unlink=True)
        arm.name = "Armature"
        arm.data.name = "Armature"

        head_bone = [b for b in arm.data.bones if b.name.endswith("Head")][0]
        head_pos = arm.matrix_world @ head_bone.head_local

        out_name = f"elm_t1_md_explorador_{gender}"
        helm = build_explorer_helmet_mesh(out_name)
        helm.scale = scale_xyz
        helm.location = (head_pos.x, head_pos.y + offset_yz[0], head_pos.z + offset_yz[1])
        bpy.ops.object.select_all(action="DESELECT")
        helm.select_set(True)
        bpy.context.view_layer.objects.active = helm
        bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

        vg = helm.vertex_groups.new(name=head_bone.name)
        vg.add(list(range(len(helm.data.vertices))), 1.0, "REPLACE")
        helm.parent = arm
        helm.matrix_parent_inverse = arm.matrix_world.inverted()
        mod = helm.modifiers.new("Armature", "ARMATURE")
        mod.object = arm

        bpy.ops.object.select_all(action="DESELECT")
        arm.select_set(True)
        helm.select_set(True)
        bpy.context.view_layer.objects.active = arm
        bpy.ops.export_scene.fbx(filepath=os.path.join(EQ_DIR, f"{out_name}.fbx"), **FBX_EXPORT_OPTS)
        print(f"EXPORTED RIGGED HELMET: {out_name}.fbx (verts={len(helm.data.vertices)})")


def fix_explorador_pants():
    """
    Replace the corrupted shredded `cal_t1_md_explorador` mesh (322 giant torn faces from commit 76803400)
    with clean, V5-tailored sculpted tactical explorer greaves (derived from clean `cal_t1_calcas_colono`
    geometry) UV-projected cleanly onto `cal_t1_md_explorador_albedo.png` (dark matte graphite cloth +
    white ceramic knee & outer-thigh armor plating).
    """
    # Clean UV regions in `cal_t1_md_explorador_albedo.png`:
    #   - Dark tactical charcoal cloth: u in [0.48, 0.57], v in [0.58, 0.68]
    #   - Bright white ceramic armor plate (knees/thigh guards): u in [0.57, 0.65], v in [0.35, 0.45]
    UV_CLOTH = (0.485, 0.585, 0.565, 0.675)
    UV_PLATE = (0.575, 0.355, 0.645, 0.445)

    for suffix, is_display in [("", True), ("_F", False), ("_M", False)]:
        src = os.path.join(EQ_DIR, f"cal_t1_calcas_colono{suffix}.fbx")
        dst = os.path.join(EQ_DIR, f"cal_t1_md_explorador{suffix}.fbx")
        bpy.ops.wm.read_factory_settings(use_empty=True)
        bpy.ops.import_scene.fbx(filepath=src)
        bpy.context.view_layer.update()
        arm = next((o for o in bpy.data.objects if o.type == "ARMATURE"), None)
        mesh_obj = [o for o in bpy.data.objects if o.type == "MESH"][0]
        out_name = f"cal_t1_md_explorador{suffix}"
        mesh_obj.name = out_name
        mesh_obj.data.name = out_name + "_Mesh"

        # Compute world positions for clean ceramic knee-guard / outer-thigh plate zoning
        M = np.array(mesh_obj.matrix_world, dtype=np.float64)
        V = np.array([(M @ np.array([v.co.x, v.co.y, v.co.z, 1.0]))[:3] for v in mesh_obj.data.vertices])
        z0, z1 = float(V[:, 2].min()), float(V[:, 2].max())
        zh = max(1e-4, z1 - z0)

        bm = bmesh.new()
        bm.from_mesh(mesh_obj.data)
        uv_layer = bm.loops.layers.uv.active or bm.loops.layers.uv.new("UVMap")
        plate_faces = []
        cloth_faces = []
        for f in bm.faces:
            c_loc = f.calc_center_median()
            c_w = (M @ np.array([c_loc.x, c_loc.y, c_loc.z, 1.0]))[:3]
            zf = (c_w[2] - z0) / zh
            # Front knee armor pads (zf in 0.40..0.54, front -Y) + outer thigh ceramic strips (zf in 0.64..0.78, outer |X|)
            is_knee_pad = (0.40 <= zf <= 0.54) and (c_w[1] < -0.025 if not is_display else c_w[1] < -0.015)
            is_thigh_plate = (0.64 <= zf <= 0.78) and (abs(c_w[0]) > (0.145 if not is_display else 0.115))
            if is_knee_pad or is_thigh_plate:
                plate_faces.append(f)
            else:
                cloth_faces.append(f)
        assign_uv_group(uv_layer, cloth_faces, UV_CLOTH)
        assign_uv_group(uv_layer, plate_faces, UV_PLATE)
        bm.to_mesh(mesh_obj.data)
        bm.free()
        mesh_obj.data.update()
        wire_pbr_mat(mesh_obj, "cal_t1_md_explorador")

        bpy.ops.object.select_all(action="DESELECT")
        if arm is not None:
            arm.select_set(True)
            mesh_obj.select_set(True)
            bpy.context.view_layer.objects.active = arm
            bpy.ops.export_scene.fbx(filepath=dst, **FBX_EXPORT_OPTS)
        else:
            mesh_obj.select_set(True)
            bpy.context.view_layer.objects.active = mesh_obj
            bpy.ops.export_scene.fbx(
                filepath=dst,
                use_selection=True,
                apply_unit_scale=True,
                apply_scale_options="FBX_SCALE_UNITS",
                object_types={"MESH"},
                mesh_smooth_type="FACE",
                bake_anim=False,
                path_mode="AUTO",
                embed_textures=False,
                axis_forward="-Z",
                axis_up="Y",
            )
        print(f"REPAIRED CLEAN EXPLORER PANTS: {out_name}.fbx (verts={len(mesh_obj.data.vertices)})")


def fix_coroa_estelar_female():
    """Keep elm_t4_coroa_estelar_F.fbx cleanly elevated (idempotent check so re-running never double-shifts!)."""
    fp = os.path.join(EQ_DIR, "elm_t4_coroa_estelar_F.fbx")
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=fp)
    bpy.context.view_layer.update()
    arm = [o for o in bpy.data.objects if o.type == "ARMATURE"][0]
    mesh_obj = [o for o in bpy.data.objects if o.type == "MESH"][0]

    M = np.array(mesh_obj.matrix_world, dtype=np.float64)
    M_inv = np.array(mesh_obj.matrix_world.inverted(), dtype=np.float64)
    n = len(mesh_obj.data.vertices)
    arr = np.empty(n * 3, dtype=np.float64)
    mesh_obj.data.vertices.foreach_get("co", arr)
    local = arr.reshape((n, 3))
    V = (np.c_[local, np.ones(n)] @ M.T)[:, :3]

    if float(V[:, 2].max()) >= 1.760:
        print(f"FEMALE CROWN ALREADY ELEVATED: elm_t4_coroa_estelar_F.fbx Z=[{V[:,2].min():.3f}..{V[:,2].max():.3f}]")
        return

    center = V.mean(axis=0)
    V[:, 0] = center[0] + (V[:, 0] - center[0]) * 1.12
    V[:, 1] = center[1] + (V[:, 1] - center[1]) * 1.12 - 0.016
    V[:, 2] = center[2] + (V[:, 2] - center[2]) * 1.06 + 0.028

    new_local = (np.c_[V, np.ones(n)] @ M_inv.T)[:, :3]
    mesh_obj.data.vertices.foreach_set("co", new_local.astype(np.float32).ravel())
    mesh_obj.data.update()

    bpy.ops.object.select_all(action="DESELECT")
    arm.select_set(True)
    mesh_obj.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.export_scene.fbx(filepath=fp, **FBX_EXPORT_OPTS)
    print(f"ELEVATED FEMALE CROWN: elm_t4_coroa_estelar_F.fbx Z=[{V[:,2].min():.3f}..{V[:,2].max():.3f}]")


if __name__ == "__main__":
    export_explorer_helmets()
    fix_explorador_pants()
    fix_coroa_estelar_female()
