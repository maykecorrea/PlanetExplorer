import os
import sys
import json
import math
import tempfile
import shutil
import bpy
import bmesh
from mathutils import Vector, Matrix

# Usage:
# blender --background --python BlenderSource/Scripts/import_drive_conquest_3d_pack.py -- <manifest_json> [start_idx] [end_idx]

META_TEMPLATE = """fileFormatVersion: 2
guid: {guid}
ModelImporter:
  serializedVersion: 24300
  internalIDToNameTable: []
  externalObjects: {{}}
  materials:
    materialImportMode: 2
    materialName: 0
    materialSearch: 1
    materialLocation: 1
    searchTexturesGlobally: 0
  animations:
    legacyGenerateAnimations: 4
    bakeSimulation: 0
    resampleCurves: 1
    optimizeGameObjects: 0
    removeConstantScaleCurves: 0
    motionNodeName: 
    animationImportErrors: 
    animationImportWarnings: 
    animationRetargetingWarnings: 
    animationDoRetargetingWarnings: 0
    importAnimatedCustomProperties: 0
    importConstraints: 0
    animationCompression: 1
    animationRotationError: 0.5
    animationPositionError: 0.5
    animationScaleError: 0.5
    animationWrapMode: 0
    extraExposedTransformPaths: []
    extraUserProperties: []
    clipAnimations: []
    isReadable: 0
  meshes:
    lODScreenPercentages: []
    globalScale: 1
    meshCompression: 0
    addColliders: 0
    useSRGBMaterialColor: 1
    sortHierarchyByName: 1
    importPhysicalCameras: 1
    importVisibility: 1
    importBlendShapes: 1
    importCameras: 0
    importLights: 0
    nodeNameCollisionStrategy: 1
    fileIdsGeneration: 2
    swapUVChannels: 0
    generateSecondaryUV: 0
    useFileUnits: 1
    keepQuads: 0
    weldVertices: 1
    bakeAxisConversion: 0
    preserveHierarchy: 0
    skinWeightsMode: 0
    maxBonesPerVertex: 4
    minBoneWeight: 0.001
    optimizeBones: 1
    generateMeshLods: 0
    meshLodGenerationFlags: 0
    maximumMeshLod: -1
    meshOptimizationFlags: -1
    indexFormat: 0
    secondaryUVAngleDistortion: 8
    secondaryUVAreaDistortion: 15.000001
    secondaryUVHardAngle: 88
    secondaryUVMarginMethod: 1
    secondaryUVMinLightmapResolution: 40
    secondaryUVMinObjectScale: 1
    secondaryUVPackMargin: 4
    useFileScale: 1
    strictVertexDataChecks: 0
  tangentSpace:
    normalSmoothAngle: 60
    normalImportMode: 0
    tangentImportMode: 3
    normalCalculationMode: 4
    legacyComputeAllNormalsFromSmoothingGroupsWhenBaked: 0
    blendShapeNormalImportMode: 1
  referencedClips: []
  importAnimation: 1
  humanDescription:
    serializedVersion: 3
    human: []
    skeleton: []
    armatureBokeh: []
    limits: []
    skeletonHasFullHands: 0
    lastHumanDescriptionAvatarMode: 0
    maskType: 3
    lostHandsInHierarchy: 0
    hfMask: []
    hasEmbeddedTextures: 0
    strippedAssetName: 
  lastHumanDescriptionAvatarMode: 0
  assetBundleName: 
  assetBundleVariant: 
"""


def count_tris(obj):
    return sum(max(0, len(p.vertices) - 2) for p in obj.data.polygons)


def compute_world_bounds(obj):
    mins = Vector((1e18, 1e18, 1e18))
    maxs = Vector((-1e18, -1e18, -1e18))
    for corner in obj.bound_box:
        wc = obj.matrix_world @ Vector(corner)
        mins.x = min(mins.x, wc.x)
        mins.y = min(mins.y, wc.y)
        mins.z = min(mins.z, wc.z)
        maxs.x = max(maxs.x, wc.x)
        maxs.y = max(maxs.y, wc.y)
        maxs.z = max(maxs.z, wc.z)
    return mins, maxs


def clean_mesh_bmesh(obj):
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bmesh.ops.remove_doubles(bm, verts=bm.verts[:], dist=0.00025)
    loose_verts = [v for v in bm.verts if len(v.link_edges) == 0]
    if loose_verts:
        bmesh.ops.delete(bm, geom=loose_verts, context='VERTS')
    loose_edges = [e for e in bm.edges if len(e.link_faces) == 0]
    if loose_edges:
        bmesh.ops.delete(bm, geom=loose_edges, context='EDGES')
    bm.to_mesh(obj.data)
    bm.free()
    obj.data.update()


def prepare_image_file(img, tmp_dir, tag, max_res=1024, use_jpeg=False, jpeg_q=90):
    w, h = img.size[0], img.size[1]
    if w <= 0 or h <= 0:
        return None
    if max(w, h) > max_res:
        scale = float(max_res) / float(max(w, h))
        nw = max(16, int(round(w * scale)))
        nh = max(16, int(round(h * scale)))
        img.scale(nw, nh)
    ext = "jpg" if use_jpeg else "png"
    out_path = os.path.join(tmp_dir, f"{tag}.{ext}")
    scene = bpy.context.scene
    old_fmt = scene.render.image_settings.file_format
    old_q = scene.render.image_settings.quality
    old_cm = scene.render.image_settings.color_mode
    try:
        if use_jpeg:
            img.filepath_raw = out_path
            img.file_format = 'JPEG'
            scene.render.image_settings.file_format = 'JPEG'
            scene.render.image_settings.quality = jpeg_q
            scene.render.image_settings.color_mode = 'RGB'
            img.save_render(out_path, scene=scene) if False else img.save()
        else:
            img.filepath_raw = out_path
            img.file_format = 'PNG'
            img.save()
    finally:
        scene.render.image_settings.file_format = old_fmt
        scene.render.image_settings.quality = old_q
        scene.render.image_settings.color_mode = old_cm
    return out_path


def classify_image_role(img_name, node_links):
    for n, sock in node_links:
        sn = sock.lower()
        if "base color" in sn:
            return "albedo"
        if "emission" in sn:
            return "emissive"
        if "normal" in sn:
            return "normal"
        if "metallic" in sn or "roughness" in sn:
            return "orm"
    ln = img_name.lower()
    if "emissive" in ln:
        return "emissive"
    if "normal" in ln:
        return "normal"
    if "metal" in ln or "rough" in ln or "orm" in ln:
        return "orm"
    return "albedo"


def convert_single(entry, tex_res=1024, albedo_jpeg=False, normal_jpeg=False, jpeg_q=90):
    asset_id = entry["id"]
    src_glb = entry["src_glb"]
    emissive_png = entry.get("emissive_png")
    out_fbx = entry["out_fbx"]
    target_h = float(entry["target_height"])
    target_tris = int(entry["target_tris"])
    yaw_deg = float(entry.get("yaw_deg", 0.0))
    mode = entry["mode"]
    meta_guid = entry.get("meta_guid")

    os.makedirs(os.path.dirname(out_fbx), exist_ok=True)
    tmp_dir = tempfile.mkdtemp(prefix=f"cq_conv_{asset_id}_")
    try:
        bpy.ops.wm.read_factory_settings(use_empty=True)
        bpy.ops.import_scene.gltf(filepath=src_glb)

        meshes = [o for o in bpy.context.scene.objects if o.type == 'MESH' and o.data and len(o.data.vertices) > 0]
        if not meshes:
            raise RuntimeError(f"No mesh objects found in {src_glb}")

        # Apply parent transforms & join into a single clean mesh object
        bpy.ops.object.select_all(action='DESELECT')
        for o in meshes:
            o.select_set(True)
        bpy.context.view_layer.objects.active = meshes[0]
        bpy.ops.object.parent_clear(type='CLEAR_KEEP_TRANSFORM')
        if len(meshes) > 1:
            bpy.ops.object.join()
        obj = bpy.context.view_layer.objects.active
        obj.name = asset_id
        obj.data.name = asset_id
        bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

        # Clean empty/non-mesh objects
        for o in list(bpy.context.scene.objects):
            if o != obj:
                bpy.data.objects.remove(o, do_unlink=True)

        # Remove doubles & loose geometry while preserving UVs
        clean_mesh_bmesh(obj)

        # Optional yaw fix around Blender Z axis before export
        if abs(yaw_deg) > 1e-4:
            obj.rotation_euler = (0.0, 0.0, math.radians(yaw_deg))
            bpy.ops.object.transform_apply(location=False, rotation=True, scale=False)

        raw_tris = count_tris(obj)
        if raw_tris > target_tris:
            ratio = max(0.01, float(target_tris) / float(raw_tris))
            mod = obj.modifiers.new(name="Decimate", type='DECIMATE')
            mod.decimate_type = 'COLLAPSE'
            mod.ratio = ratio
            mod.use_collapse_triangulate = True
            bpy.context.view_layer.objects.active = obj
            bpy.ops.object.modifier_apply(modifier=mod.name)

        # Second pass if still noticeably above target
        cur_tris = count_tris(obj)
        if cur_tris > int(target_tris * 1.15):
            ratio2 = max(0.05, float(target_tris) / float(cur_tris))
            mod2 = obj.modifiers.new(name="Decimate2", type='DECIMATE')
            mod2.decimate_type = 'COLLAPSE'
            mod2.ratio = ratio2
            mod2.use_collapse_triangulate = True
            bpy.ops.object.modifier_apply(modifier=mod2.name)

        # Clean any degenerates introduced by decimation & normalize shading
        bm = bmesh.new()
        bm.from_mesh(obj.data)
        loose_verts = [v for v in bm.verts if len(v.link_edges) == 0]
        if loose_verts:
            bmesh.ops.delete(bm, geom=loose_verts, context='VERTS')
        bm.to_mesh(obj.data)
        bm.free()
        for p in obj.data.polygons:
            p.use_smooth = True

        # Center X/Y, ground minZ = 0, scale to target height
        bpy.context.view_layer.update()
        mins, maxs = compute_world_bounds(obj)
        size = maxs - mins
        raw_h = max(size.z, 0.001)
        scale_f = target_h / raw_h
        center_xy = Vector(((mins.x + maxs.x) * 0.5, (mins.y + maxs.y) * 0.5, mins.z))
        obj.location = -center_xy
        bpy.ops.object.transform_apply(location=True, rotation=False, scale=False)
        obj.scale = (scale_f, scale_f, scale_f)
        bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)

        # Normalize material to "model" and optimize PBR textures
        if len(obj.data.materials) == 0:
            mat = bpy.data.materials.new("model")
            mat.use_nodes = True
            obj.data.materials.append(mat)
        else:
            mat = obj.data.materials[0]
            mat.name = "model"
            mat.use_nodes = True

        nt = mat.node_tree
        bsdf = None
        for n in nt.nodes:
            if n.type == 'BSDF_PRINCIPLED':
                bsdf = n
                break
        if bsdf is None:
            bsdf = nt.nodes.new('ShaderNodeBsdfPrincipled')

        # Collect image nodes and their downstream Principled BSDF socket names
        img_roles = {}
        for n in nt.nodes:
            if n.type == 'TEX_IMAGE' and n.image is not None:
                links = []
                stack = list(n.outputs[0].links)
                seen = set()
                while stack:
                    lk = stack.pop()
                    if lk.to_node.name in seen:
                        continue
                    seen.add(lk.to_node.name)
                    if lk.to_node == bsdf:
                        links.append((lk.to_node.name, lk.to_socket.name))
                    else:
                        for out in lk.to_node.outputs:
                            stack.extend(out.links)
                role = classify_image_role(n.image.name, links)
                img_roles[n] = role

        # Prepare resized texture files on disk (for embed_textures via COPY)
        saved_tex = []
        used_imgs = set()
        for n, role in img_roles.items():
            img = n.image
            if img.name in used_imgs:
                continue
            used_imgs.add(img.name)
            want_jpeg = (role == "albedo" and albedo_jpeg) or (role == "normal" and normal_jpeg)
            p = prepare_image_file(
                img, tmp_dir, f"{asset_id}_{role}",
                max_res=tex_res,
                use_jpeg=want_jpeg,
                jpeg_q=jpeg_q,
            )
            if p:
                new_img = bpy.data.images.load(p, check_existing=False)
                if role in ("normal", "orm"):
                    new_img.colorspace_settings.name = 'Non-Color'
                else:
                    new_img.colorspace_settings.name = 'sRGB'
                new_img.pack()
                # Rebind all nodes referencing old img
                for n2 in nt.nodes:
                    if n2.type == 'TEX_IMAGE' and n2.image == img:
                        n2.image = new_img
                saved_tex.append((role, p, os.path.getsize(p)))

        # Attach external texture_emissive.png if present in source zip
        has_emissive = False
        if emissive_png and os.path.exists(emissive_png):
            em_img = bpy.data.images.load(emissive_png, check_existing=False)
            em_path = prepare_image_file(em_img, tmp_dir, f"{asset_id}_emissive", max_res=tex_res, use_jpeg=False)
            if em_path:
                em_final = bpy.data.images.load(em_path, check_existing=False)
                em_final.colorspace_settings.name = 'sRGB'
                em_final.pack()
                em_node = nt.nodes.new('ShaderNodeTexImage')
                em_node.image = em_final
                em_node.label = "EmissiveMap"
                em_sock = bsdf.inputs.get("Emission Color") or bsdf.inputs.get("Emission")
                if em_sock is not None:
                    nt.links.new(em_node.outputs["Color"], em_sock)
                em_str = bsdf.inputs.get("Emission Strength")
                if em_str is not None:
                    em_str.default_value = 1.5
                saved_tex.append(("emissive", em_path, os.path.getsize(em_path)))
                has_emissive = True

        # Ensure clean single mesh selection and export FBX with embedded textures
        bpy.ops.object.select_all(action='DESELECT')
        obj.select_set(True)
        bpy.context.view_layer.objects.active = obj
        bpy.ops.export_scene.fbx(
            filepath=out_fbx,
            use_selection=True,
            axis_forward='-Z',
            axis_up='Y',
            bake_space_transform=True,
            path_mode='COPY',
            embed_textures=True,
            use_tspace=True,
            mesh_smooth_type='FACE',
            add_leaf_bones=False,
        )

        # Write .meta ONLY for NEW assets (preserve GUIDs for UPGRADE!)
        meta_path = out_fbx + ".meta"
        if mode == "NEW":
            if not meta_guid:
                raise RuntimeError(f"NEW entry {asset_id} missing meta_guid")
            open(meta_path, "w", encoding="utf-8").write(META_TEMPLATE.format(guid=meta_guid))

        final_tris = count_tris(obj)
        final_bytes = os.path.getsize(out_fbx)
        has_uv = len(obj.data.uv_layers) > 0
        mins_f, maxs_f = compute_world_bounds(obj)
        return {
            "id": asset_id,
            "mode": mode,
            "out_fbx": out_fbx,
            "raw_tris": raw_tris,
            "final_tris": final_tris,
            "size_bytes": final_bytes,
            "has_uv": has_uv,
            "has_emissive": has_emissive,
            "tex_res": tex_res,
            "albedo_jpeg": albedo_jpeg,
            "bounds_z": [round(mins_f.z, 4), round(maxs_f.z, 4)],
            "textures": [{"role": r, "bytes": b} for r, _, b in saved_tex],
        }
    finally:
        shutil.rmtree(tmp_dir, ignore_errors=True)


def main():
    argv = sys.argv
    argv = argv[argv.index("--") + 1:] if "--" in argv else []
    manifest_path = argv[0]
    start_idx = int(argv[1]) if len(argv) > 1 else 0
    end_idx = int(argv[2]) if len(argv) > 2 else 1000000
    report_path = argv[3] if len(argv) > 3 else None

    entries = json.load(open(manifest_path, "r", encoding="utf-8"))
    slice_entries = entries[start_idx:end_idx]
    results = []
    for i, entry in enumerate(slice_entries, start=start_idx):
        res = convert_single(entry, tex_res=1024, albedo_jpeg=True, normal_jpeg=False, jpeg_q=90)
        # If FBX exceeds 3.0 MB, retry with 768px normal/orm + JPEG q=86 albedo
        if res["size_bytes"] > 3000000:
            res = convert_single(entry, tex_res=768, albedo_jpeg=True, normal_jpeg=False, jpeg_q=86)
        # If still > 3.2 MB, retry with JPEG normal
        if res["size_bytes"] > 3200000:
            res = convert_single(entry, tex_res=768, albedo_jpeg=True, normal_jpeg=True, jpeg_q=85)
        # Guarantee >= 520 KB (MinConquestModelBytes = 500 KB)
        if res["size_bytes"] < 520000:
            res = convert_single(entry, tex_res=1024, albedo_jpeg=False, normal_jpeg=False, jpeg_q=95)
        results.append(res)
        print(f"[CONV {i}] {res['id']}: {res['raw_tris']}->{res['final_tris']} tris | {res['size_bytes']//1024} KB | uv={res['has_uv']} em={res['has_emissive']} res={res['tex_res']} z={res['bounds_z']}")

    if report_path:
        os.makedirs(os.path.dirname(report_path), exist_ok=True)
        json.dump(results, open(report_path, "w", encoding="utf-8"), indent=2)


if __name__ == "__main__":
    main()
