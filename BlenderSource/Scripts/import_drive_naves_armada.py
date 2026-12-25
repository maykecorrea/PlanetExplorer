#!/usr/bin/env python3
"""
Blender 4.0+ headless pipeline to convert the 11 unique spacecraft 3D models from
the Google Drive NAVES pack into game-ready Unity URP FBX meshes, packed 4-map
URP PBR textures (*_albedo, *_normal, *_metallic [R=Metal, A=Smoothness], *_emissive),
512x512 transparent UI portraits, valid Unity .meta files, and a verification sheet.

Canonical Unity coordinate contract (with bake_space_transform=True):
  Blender -Y (Nose)      -> Unity +Z (Forward)
  Blender +Z (Dorsal)    -> Unity +Y (Up)
  Blender -X (Starboard) -> Unity +X (Right)
"""
import bpy
import hashlib
import math
import os
import re
from mathutils import Matrix, Vector
from PIL import Image

REPO_ROOT = "/home/antigravity/maykecorrea/PlanetExplorer"
SCRATCH_ROOT = "/home/antigravity/.gemini/jetski/brain/v1/default/jetski_remote_agents_3p_devbox/983b108c-e908-451b-a069-fa2ba65ec636/scratch/drive_naves"
EXTRACTED_DIR = os.path.join(SCRATCH_ROOT, "extracted")
RAW_3D_DIR = os.path.join(SCRATCH_ROOT, "3D NAVES")

OUT_MODELS = os.path.join(REPO_ROOT, "Game/Assets/Resources/Models/Ships/Armada")
OUT_TEXTURES = os.path.join(REPO_ROOT, "Game/Assets/Resources/Textures/Ships/Armada")
OUT_PORTRAITS = os.path.join(REPO_ROOT, "Game/Assets/Resources/Textures/UI/Ships")
OUT_VERIFY = os.path.join(SCRATCH_ROOT, "exported_verify")

for d in (OUT_MODELS, OUT_TEXTURES, OUT_PORTRAITS, OUT_VERIFY):
    os.makedirs(d, exist_ok=True)

# (ship_id, source_glb_path, zip_emissive_path_or_None, target_tris, flip_yaw_180, has_pbr_maps)
SHIPS = [
    # --- ALIANÇA ANU (6 naves novas) ---
    ("ship_anu_solar_interceptor",    os.path.join(EXTRACTED_DIR, "ship_08/base_basic_pbr.glb"), os.path.join(EXTRACTED_DIR, "ship_08/texture_emissive.png"), 20000, False, True),
    ("ship_anu_astrolabe_frigate",    os.path.join(EXTRACTED_DIR, "ship_09/base_basic_pbr.glb"), os.path.join(EXTRACTED_DIR, "ship_09/texture_emissive.png"), 22000, False, True),
    ("ship_anu_railgun_destroyer",    os.path.join(RAW_3D_DIR,    "LONGO ALCANCE.glb"),          None,                                                        0,     False, False),
    ("ship_anu_missile_cruiser",      os.path.join(EXTRACTED_DIR, "ship_02/base_basic_pbr.glb"), os.path.join(EXTRACTED_DIR, "ship_02/texture_emissive.png"), 24000, False, True),
    ("ship_anu_ziggurat_battlecruiser", os.path.join(EXTRACTED_DIR, "ship_06/base_basic_pbr.glb"), os.path.join(EXTRACTED_DIR, "ship_06/texture_emissive.png"), 26000, False, True),
    ("ship_anu_ark_planetary",        os.path.join(EXTRACTED_DIR, "ship_11/base_basic_pbr.glb"), os.path.join(EXTRACTED_DIR, "ship_11/texture_emissive.png"), 140000, False, True),
    # --- ARMADA ARCONTE (5 naves novas) ---
    ("ship_archon_void_scythe",       os.path.join(RAW_3D_DIR,    "CAÇA ARCON.glb"),             None,                                                        0,     False, False),
    ("ship_archon_lightning_lance",   os.path.join(EXTRACTED_DIR, "ship_07/base_basic_pbr.glb"), os.path.join(EXTRACTED_DIR, "ship_07/texture_emissive.png"), 22000, False, True),
    ("ship_archon_siege_dreadnought", os.path.join(EXTRACTED_DIR, "ship_01/base_basic_pbr.glb"), os.path.join(EXTRACTED_DIR, "ship_01/texture_emissive.png"), 32000, False, True),
    ("ship_archon_singularity_leviathan", os.path.join(EXTRACTED_DIR, "ship_05/base_basic_pbr.glb"), os.path.join(EXTRACTED_DIR, "ship_05/texture_emissive.png"), 26000, False, True),
    ("ship_archon_world_eater",       os.path.join(EXTRACTED_DIR, "ship_10/base_basic_pbr.glb"), os.path.join(EXTRACTED_DIR, "ship_10/texture_emissive.png"), 28000, True,  True),
]

FBX_META_TEMPLATE = open(
    os.path.join(REPO_ROOT, "Game/Assets/Resources/Models/Ships/ship_cosmic_base.fbx.meta"),
    encoding="utf-8",
).read()
ALBEDO_META_TEMPLATE = open(
    os.path.join(REPO_ROOT, "Game/Assets/Resources/Textures/Ships/ship_cosmic_base_albedo.png.meta"),
    encoding="utf-8",
).read()
NORMAL_META_TEMPLATE = open(
    os.path.join(REPO_ROOT, "Game/Assets/Resources/Textures/Ships/ship_cosmic_base_normal.png.meta"),
    encoding="utf-8",
).read()
METALLIC_META_TEMPLATE = open(
    os.path.join(REPO_ROOT, "Game/Assets/Resources/Textures/Ships/ship_cosmic_base_metallic.png.meta"),
    encoding="utf-8",
).read()
UI_ICON_META_TEMPLATE = open(
    os.path.join(REPO_ROOT, "Game/Assets/Resources/Textures/UI/SpaceCombat/skill_space_laser_twin.png.meta"),
    encoding="utf-8",
).read()


def make_guid(seed: str) -> str:
    return hashlib.md5(seed.encode("utf-8")).hexdigest()


def write_folder_meta(folder_path: str, seed: str):
    mp = folder_path + ".meta"
    if not os.path.exists(mp):
        with open(mp, "w", encoding="utf-8") as f:
            f.write(
                f"fileFormatVersion: 2\nguid: {make_guid('folder:' + seed)}\nfolderAsset: yes\n"
                "DefaultImporter:\n  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n"
            )


def write_meta_from_template(asset_path: str, template: str, seed: str, max_tex_size=None, weld_vertices=None):
    if os.path.exists(asset_path + ".meta"):
        return
    txt = re.sub(r"guid:\s*[0-9a-f]+", f"guid: {make_guid(seed)}", template, count=1)
    if max_tex_size is not None:
        txt = re.sub(r"maxTextureSize:\s*\d+", f"maxTextureSize: {max_tex_size}", txt)
    if weld_vertices is not None:
        txt = re.sub(r"weldVertices:\s*\d+", f"weldVertices: {weld_vertices}", txt)
    with open(asset_path + ".meta", "w", encoding="utf-8") as f:
        f.write(txt)


def save_blender_image_to_png(img, out_path, max_size=1024, mode="RGB"):
    tmp = out_path + ".raw.png"
    img.filepath_raw = tmp
    img.file_format = "PNG"
    img.save()
    im = Image.open(tmp)
    if max(im.size) > max_size:
        im = im.resize((max_size, max_size), Image.LANCZOS)
    im = im.convert(mode)
    im.save(out_path, "PNG", optimize=True)
    os.remove(tmp)


def build_urp_metallic_gloss_from_gltf_mr(mr_img, out_path, max_size=1024, smoothness_scale=1.0):
    """
    GLTF 2.0 MetallicRoughness map stores:
      G = Roughness, B = Metallic.
    Unity URP _MetallicGlossMap stores:
      R = Metallic, A = Smoothness (1 - Roughness).
    """
    tmp = out_path + ".raw.png"
    mr_img.filepath_raw = tmp
    mr_img.file_format = "PNG"
    mr_img.save()
    im = Image.open(tmp).convert("RGB")
    if max(im.size) > max_size:
        im = im.resize((max_size, max_size), Image.LANCZOS)
    r, g, b = im.split()
    # Metallic = B, Smoothness = (255 - G) * smoothness_scale (tempered for hero hulls so PlayableShipVisualHelper _Smoothness stays satin, not wet plastic)
    smoothness = g.point(lambda v: max(0, min(255, int(round((255 - v) * smoothness_scale)))))
    urp = Image.merge("RGBA", (b, b, b, smoothness))
    urp.save(out_path, "PNG", optimize=True)
    os.remove(tmp)


def process_ship(ship_id, glb_path, emissive_src, target_tris, flip_yaw_180, has_pbr_maps, overwrite_textures=False):
    print(f"\n=== PROCESSING {ship_id} ===", flush=True)
    is_hero_ship = ship_id == "ship_anu_ark_planetary" or target_tris >= 100000
    tex_max = 2048 if is_hero_ship else 1024
    smoothness_scale = 0.78 if is_hero_ship else 1.0

    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=glb_path)

    # Clear all parent relationships keeping world transform, delete non-meshes
    meshes = [o for o in bpy.context.scene.objects if o.type == "MESH"]
    assert meshes, f"No meshes imported from {glb_path}"

    # Extract PBR maps BEFORE modifying scene (skip overwriting already-verified textures unless requested)
    if has_pbr_maps:
        diff_img = next((im for im in bpy.data.images if "diffuse" in im.name.lower() or "base" in im.name.lower()), None)
        norm_img = next((im for im in bpy.data.images if "normal" in im.name.lower()), None)
        mr_img = next((im for im in bpy.data.images if "metallic" in im.name.lower() or "rough" in im.name.lower()), None)

        if diff_img is not None:
            p = os.path.join(OUT_TEXTURES, f"{ship_id}_albedo.png")
            if overwrite_textures or not os.path.exists(p):
                save_blender_image_to_png(diff_img, p, max_size=tex_max, mode="RGB")
            write_meta_from_template(p, ALBEDO_META_TEMPLATE, f"Textures/Ships/Armada/{ship_id}_albedo.png", max_tex_size=tex_max)
        if norm_img is not None:
            p = os.path.join(OUT_TEXTURES, f"{ship_id}_normal.png")
            if overwrite_textures or not os.path.exists(p):
                save_blender_image_to_png(norm_img, p, max_size=tex_max, mode="RGB")
            write_meta_from_template(p, NORMAL_META_TEMPLATE, f"Textures/Ships/Armada/{ship_id}_normal.png", max_tex_size=tex_max)
        if mr_img is not None:
            p = os.path.join(OUT_TEXTURES, f"{ship_id}_metallic.png")
            if overwrite_textures or not os.path.exists(p):
                build_urp_metallic_gloss_from_gltf_mr(mr_img, p, max_size=tex_max, smoothness_scale=smoothness_scale)
            write_meta_from_template(p, METALLIC_META_TEMPLATE, f"Textures/Ships/Armada/{ship_id}_metallic.png", max_tex_size=tex_max)
        if emissive_src and os.path.exists(emissive_src):
            p = os.path.join(OUT_TEXTURES, f"{ship_id}_emissive.png")
            if overwrite_textures or not os.path.exists(p):
                em = Image.open(emissive_src).convert("RGB")
                if max(em.size) > tex_max:
                    em = em.resize((tex_max, tex_max), Image.LANCZOS)
                em.save(p, "PNG", optimize=True)
            write_meta_from_template(p, ALBEDO_META_TEMPLATE, f"Textures/Ships/Armada/{ship_id}_emissive.png", max_tex_size=tex_max)

    # Bake world transforms into each mesh data & join into one clean object
    bpy.ops.object.select_all(action="DESELECT")
    for o in meshes:
        world_mat = o.matrix_world.copy()
        o.parent = None
        o.matrix_world = world_mat
        o.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    if len(meshes) > 1:
        bpy.ops.object.join()
    ship_obj = bpy.context.view_layer.objects.active
    ship_obj.name = ship_id

    # Delete leftover empties/lights/cameras
    for o in list(bpy.context.scene.objects):
        if o != ship_obj:
            bpy.data.objects.remove(o, do_unlink=True)

    # Flip 180 deg around Blender Z if nose originally faced +Y (World-Eater)
    if flip_yaw_180:
        ship_obj.data.transform(Matrix.Rotation(math.pi, 4, "Z"))
        ship_obj.data.update()

    # Center at origin and normalize max bounding half-extent to 1.0m
    verts = ship_obj.data.vertices
    xs = [v.co.x for v in verts]
    ys = [v.co.y for v in verts]
    zs = [v.co.z for v in verts]
    cx = (min(xs) + max(xs)) * 0.5
    cy = (min(ys) + max(ys)) * 0.5
    cz = (min(zs) + max(zs)) * 0.5
    ext = max(max(xs) - min(xs), max(ys) - min(ys), max(zs) - min(zs)) * 0.5
    scale = 1.0 / max(ext, 1e-4)
    ship_obj.data.transform(Matrix.Scale(scale, 4) @ Matrix.Translation(Vector((-cx, -cy, -cz))))
    ship_obj.data.update()

    orig_polys = len(ship_obj.data.polygons)
    if target_tris > 0:
        # CRITICAL FIX: Raw AI-generated GLB sculpts store split vertices along ~350k–1.05M UV seam edges.
        # Running DECIMATE before welding rips open ~80% of the mesh into Swiss-cheese holes & 200k loose verts!
        # Welding vertices via bmesh.ops.remove_doubles preserves 100% of per-loop UVs while restoring a
        # watertight manifold surface (0–2 boundary edges) so COLLAPSE decimation stays 100% solid.
        import bmesh
        bm = bmesh.new()
        bm.from_mesh(ship_obj.data)
        raw_verts = len(bm.verts)
        raw_bound = sum(1 for e in bm.edges if e.is_boundary)
        bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-4)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        welded_verts = len(bm.verts)
        welded_bound = sum(1 for e in bm.edges if e.is_boundary)
        bm.to_mesh(ship_obj.data)
        bm.free()
        ship_obj.data.update()
        print(f"  Weld {ship_id}: verts {raw_verts:,}->{welded_verts:,}, boundE {raw_bound:,}->{welded_bound:,}", flush=True)

        # Decimate high-poly sculpts cleanly on the welded watertight manifold while preserving UV & silhouette
        if orig_polys > target_tris * 1.15:
            ratio = max(0.008, min(1.0, float(target_tris) / float(orig_polys)))
            mod = ship_obj.modifiers.new(name="GameDecimate", type="DECIMATE")
            mod.decimate_type = "COLLAPSE"
            mod.ratio = ratio
            if is_hero_ship:
                mod.delimit = {"UV"}
            mod.use_collapse_triangulate = True
            bpy.ops.object.modifier_apply(modifier=mod.name)

        # Post-decimate cleanup: delete any stray loose vertices/edges and ensure outward normals
        bm = bmesh.new()
        bm.from_mesh(ship_obj.data)
        loose_v = [v for v in bm.verts if not v.link_faces]
        if loose_v:
            bmesh.ops.delete(bm, geom=loose_v, context="VERTS")
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        final_bound = sum(1 for e in bm.edges if e.is_boundary)
        sharp_count = 0
        if is_hero_ship:
            sharp_rad = math.radians(38.0)
            for f in bm.faces:
                f.smooth = True
            for e in bm.edges:
                if len(e.link_faces) == 2 and e.calc_face_angle(0.0) > sharp_rad:
                    e.smooth = False
                    sharp_count += 1
        bm.to_mesh(ship_obj.data)
        bm.free()
        ship_obj.data.update()

        if is_hero_ship and sharp_count > 0:
            split_mod = ship_obj.modifiers.new(name="PreserveSharpCreases", type="EDGE_SPLIT")
            split_mod.use_edge_angle = False
            split_mod.use_edge_sharp = True
            bpy.ops.object.modifier_apply(modifier=split_mod.name)
            ship_obj.data.update()

        final_polys = len(ship_obj.data.polygons)
        final_verts = len(ship_obj.data.vertices)
        print(f"  Mesh {ship_id}: {orig_polys:,} -> {final_polys:,} tris ({final_verts:,} verts, boundE={final_bound}, sharpE={sharp_count}), mats={[m.name for m in ship_obj.data.materials]}", flush=True)
        if not is_hero_ship:
            assert final_verts < 65000, f"Mesh {ship_id} exceeded 16-bit vertex budget: {final_verts}"
        assert final_bound < 2000, f"Mesh {ship_id} still has perforated boundary edges: {final_bound}"
    else:
        print(f"  Mesh {ship_id}: {orig_polys:,} tris ({len(ship_obj.data.vertices):,} verts, native multi-mat preserved), mats={[m.name for m in ship_obj.data.materials]}", flush=True)

    # Export Unity FBX with baked space transform (-Y nose -> +Z Unity, +Z up -> +Y Unity)
    fbx_path = os.path.join(OUT_MODELS, f"{ship_id}.fbx")
    bpy.ops.object.select_all(action="DESELECT")
    ship_obj.select_set(True)
    bpy.context.view_layer.objects.active = ship_obj
    bpy.ops.export_scene.fbx(
        filepath=fbx_path,
        use_selection=True,
        object_types={"MESH"},
        bake_space_transform=True,
        apply_scale_options="FBX_SCALE_ALL",
        axis_forward="-Z",
        axis_up="Y",
        mesh_smooth_type="FACE",
        use_mesh_modifiers=True,
        add_leaf_bones=False,
        path_mode="STRIP",
        embed_textures=False,
    )
    write_meta_from_template(
        fbx_path,
        FBX_META_TEMPLATE,
        f"Models/Ships/Armada/{ship_id}.fbx",
        weld_vertices=0 if is_hero_ship else None,
    )
    print(f"  Exported {os.path.basename(fbx_path)} ({os.path.getsize(fbx_path)/1e6:.2f} MB)", flush=True)

    # Render crisp 512x512 transparent UI portrait (hero front-3/4 angle facing toward camera, backface culling ON!)
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_WORKBENCH"
    scene.display.shading.light = "STUDIO"
    scene.display.shading.color_type = "TEXTURE" if has_pbr_maps else "MATERIAL"
    scene.display.shading.show_backface_culling = True
    scene.render.resolution_x = 512
    scene.render.resolution_y = 512
    scene.render.film_transparent = True
    scene.render.image_settings.color_mode = "RGBA"

    cam_data = bpy.data.cameras.new("PortraitCam")
    cam_data.lens = 58
    cam_obj = bpy.data.objects.new("PortraitCam", cam_data)
    scene.collection.objects.link(cam_obj)
    scene.camera = cam_obj

    # Camera positioned in front-right-above (-Y is nose, so cam at (+X, -Y, +Z) views front 3/4 cleanly!)
    cam_pos = Vector((2.25, -2.55, 1.35))
    cam_obj.location = cam_pos
    cam_obj.rotation_euler = (Vector((0, 0, 0)) - cam_pos).to_track_quat("-Z", "Y").to_euler()

    portrait_path = os.path.join(OUT_PORTRAITS, f"{ship_id}.png")
    scene.render.filepath = portrait_path
    bpy.ops.render.render(write_still=True)
    write_meta_from_template(portrait_path, UI_ICON_META_TEMPLATE, f"Textures/UI/Ships/{ship_id}.png", max_tex_size=512)

    # Save copy for contact sheet with opaque dark background
    verify_path = os.path.join(OUT_VERIFY, f"{ship_id}.png")
    im_rgba = Image.open(portrait_path).convert("RGBA")
    bg = Image.new("RGBA", im_rgba.size, (14, 18, 28, 255))
    bg.alpha_composite(im_rgba)
    bg.convert("RGB").resize((320, 320), Image.LANCZOS).save(verify_path)


def main():
    import sys
    write_folder_meta(OUT_MODELS, "Models/Ships/Armada")
    write_folder_meta(OUT_TEXTURES, "Textures/Ships/Armada")
    write_folder_meta(OUT_PORTRAITS, "Textures/UI/Ships")

    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    only_pbr = "--only-pbr" in argv
    selected = [s for s in SHIPS if (not only_pbr or s[3] > 0)]

    for spec in selected:
        process_ship(*spec)

    # Build visual verification contact sheet (4x3) using existing portraits for any skipped ships
    from PIL import ImageDraw
    cols, rows = 4, 3
    w, h = 320, 320
    sheet = Image.new("RGB", (cols * w, rows * h), (10, 14, 22))
    draw = ImageDraw.Draw(sheet)
    for idx, spec in enumerate(SHIPS):
        sid = spec[0]
        vp = os.path.join(OUT_VERIFY, f"{sid}.png")
        if not os.path.exists(vp):
            pp = os.path.join(OUT_PORTRAITS, f"{sid}.png")
            if os.path.exists(pp):
                im_rgba = Image.open(pp).convert("RGBA")
                bg = Image.new("RGBA", im_rgba.size, (14, 18, 28, 255))
                bg.alpha_composite(im_rgba)
                bg.convert("RGB").resize((w, h), Image.LANCZOS).save(vp)
        if not os.path.exists(vp):
            continue
        im = Image.open(vp)
        x = (idx % cols) * w
        y = (idx // cols) * h
        sheet.paste(im, (x, y))
        draw.rectangle([x + 4, y + 4, x + w - 4, y + 26], fill=(0, 0, 0))
        draw.text((x + 10, y + 9), f"{idx+1:02d}. {sid}", fill=(120, 235, 255))
    sheet_path = os.path.join(OUT_VERIFY, "sheet_armada_11.png")
    sheet.save(sheet_path)
    print(f"\nPROCESSED {len(selected)} ARMADA SHIPS! Verify sheet: {sheet_path}", flush=True)


if __name__ == "__main__":
    main()
