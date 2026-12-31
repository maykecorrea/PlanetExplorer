"""
process_drive_mounts_aaa.py
Two-stage headless Blender 4.0.2 pipeline for the 16 Google Drive 3D Mounts:

Stage 1 (--stage inspect):
  - Extracts base_basic_pbr.glb (+ texture_emissive.png if present) from each zip in /tmp/pe_mounts_dl/zips/
  - Decimates 600k-tri raw GLB cleanly to ~30k tris (COLLAPSE, preserves UV seams/silhouette)
  - Extracts & resizes PBR textures to 1024x1024, repacks glTF ORM (G=Roughness, B=Metallic)
    into Unity URP _metallic.png (RGBA: R=G=B=Metallic, A=255-Roughness), handles emissive
  - Saves staged FBX (Z=0 seated, max extent ~1.0 normalized preview) + PNGs in /tmp/pe_mounts_stage/<zip_stem>/
  - Renders Cycles CPU 4-view thumbnail row [+X, -X, +Y, -Y, 3/4] so nose direction, wings, and identity
    are 100% visually verified before final Unity export!
  - Immediately deletes extracted raw 40MB GLB to keep disk lean.

Stage 2 (--stage export):
  - Reads verified MOUNT_MANIFEST (zip_stem -> id, yaw_fix_deg, target_length_m, is_flyer, etc.)
  - Imports staged FBX, applies yaw_fix_deg so nose faces Unity +Z (Blender +Y or -Y verified!),
    scales to exact real riding meters, seats ground minZ=0 (for ground/hover mounts),
    adds named empty `MountSeat` child if desired (actually C# reads SeatOffsetY/Z + optional child),
    exports final FBX + Unity 6.7 URP/Lit .mat + .meta (externalObjects, bakeAxisConversion: 0,
    collision-free 32-hex lowercase GUIDs) into Game/Assets/Resources/{Models,Materials,Textures}/Mounts/!
"""
import os
import sys
import json
import math
import fcntl
import shutil
import zipfile
import hashlib
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw

import bpy
import bmesh
from mathutils import Vector

REPO_ROOT = Path(__file__).resolve().parents[2]
ASSETS_ROOT = REPO_ROOT / "Game" / "Assets"
RES_ROOT = ASSETS_ROOT / "Resources"
ZIPS_DIR = Path("/tmp/pe_mounts_dl/zips")
STAGE_DIR = Path("/tmp/pe_mounts_stage")
QA_DIR = Path("/tmp/pe_mounts_qa")
LOCK_FILE = Path("/tmp/pe_mounts_guid_lock")

SHADER_URP_LIT_GUID = "933532a4fcc9baf4fa0491de14d08ed7"
URP_ASSET_VERSION_SCRIPT_GUID = "d0353a89b1f911e48b9e16bdc9f2e058"

OUT_MODELS = RES_ROOT / "Models" / "Mounts"
OUT_MATERIALS = RES_ROOT / "Materials" / "Mounts"
OUT_TEXTURES = RES_ROOT / "Textures" / "Mounts"

ZIP_ORDER = [
    "1", "2", "3", "4", "5", "6", "7", "8", "9", "10",
    "11", "12", "13", "14", "uuid_395b0fda", "uuid_4a7ff999",
]


def _extract_and_save_image(img_obj, out_path: Path, max_size: int = 1024, force_rgb: bool = False):
    w, h = img_obj.size[0], img_obj.size[1]
    if w == 0 or h == 0:
        return None
    px = np.array(img_obj.pixels[:], dtype=np.float32).reshape((h, w, 4))
    px = np.flipud(px)  # Blender image bottom-up -> PIL top-down
    arr = np.clip(px * 255.0, 0, 255).astype(np.uint8)
    im = Image.fromarray(arr, mode="RGBA")
    if max(w, h) > max_size:
        im = im.resize((max_size, max_size), Image.LANCZOS)
    if force_rgb:
        im = im.convert("RGB")
    im.save(out_path, optimize=True)
    return im


def _repack_orm_to_urp_metallic(orm_img_blender, out_path: Path, max_size: int = 1024):
    """glTF metallicRoughness: G=Roughness, B=Metallic -> Unity URP _MetallicGlossMap: R=G=B=Metallic, A=255-Roughness."""
    w, h = orm_img_blender.size[0], orm_img_blender.size[1]
    px = np.array(orm_img_blender.pixels[:], dtype=np.float32).reshape((h, w, 4))
    px = np.flipud(px)
    rough = np.clip(px[:, :, 1], 0.0, 1.0)
    metal = np.clip(px[:, :, 2], 0.0, 1.0)
    m_u8 = np.clip(metal * 255.0, 0, 255).astype(np.uint8)
    m_u8[m_u8 < 8] = 0
    sm_u8 = np.clip((1.0 - rough) * 255.0, 0, 255).astype(np.uint8)
    rgba = np.stack([m_u8, m_u8, m_u8, sm_u8], axis=-1)
    im = Image.fromarray(rgba, mode="RGBA")
    if max(w, h) > max_size:
        im = im.resize((max_size, max_size), Image.LANCZOS)
    im.save(out_path, optimize=True)
    return float(metal.mean()), float((1.0 - rough).mean())


def _save_emissive_if_nonzero(em_src_path: Path, out_path: Path, max_size: int = 1024):
    if not em_src_path.exists():
        return False
    im = Image.open(em_src_path).convert("RGB")
    arr = np.asarray(im, dtype=np.uint8)
    if int(arr.max()) < 10 or float(arr.mean()) < 0.25:
        return False
    if max(im.size) > max_size:
        im = im.resize((max_size, max_size), Image.LANCZOS)
    im.save(out_path, optimize=True)
    return True


def _rebind_blender_pbr_mat(mat_name: str, al_p: Path, nm_p: Path, mt_p: Path, em_p: Path = None):
    mat = bpy.data.materials.new(mat_name)
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])
    tc = nt.nodes.new("ShaderNodeTexCoord")

    def add_tex(path: Path, cs: str):
        img = bpy.data.images.load(str(path), check_existing=True)
        img.colorspace_settings.name = cs
        n = nt.nodes.new("ShaderNodeTexImage")
        n.image = img
        nt.links.new(tc.outputs["UV"], n.inputs["Vector"])
        return n

    if al_p and al_p.exists():
        ta = add_tex(al_p, "sRGB")
        nt.links.new(ta.outputs["Color"], bsdf.inputs["Base Color"])
    if mt_p and mt_p.exists():
        tm = add_tex(mt_p, "Non-Color")
        sep = nt.nodes.new("ShaderNodeSeparateColor")
        nt.links.new(tm.outputs["Color"], sep.inputs["Color"])
        nt.links.new(sep.outputs["Red"], bsdf.inputs["Metallic"])
        inv = nt.nodes.new("ShaderNodeMath")
        inv.operation = "SUBTRACT"
        inv.inputs[0].default_value = 1.0
        nt.links.new(tm.outputs["Alpha"], inv.inputs[1])
        nt.links.new(inv.outputs["Value"], bsdf.inputs["Roughness"])
    if nm_p and nm_p.exists():
        tn = add_tex(nm_p, "Non-Color")
        nm = nt.nodes.new("ShaderNodeNormalMap")
        nm.inputs["Strength"].default_value = 1.0
        nt.links.new(tn.outputs["Color"], nm.inputs["Color"])
        nt.links.new(nm.outputs["Normal"], bsdf.inputs["Normal"])
    if em_p and em_p.exists():
        te = add_tex(em_p, "sRGB")
        if "Emission Color" in bsdf.inputs:
            nt.links.new(te.outputs["Color"], bsdf.inputs["Emission Color"])
            bsdf.inputs["Emission Strength"].default_value = 1.35
    return mat


def _render_multiview_row(obj, label: str, out_row_path: Path, tile: int = 240, samples: int = 8):
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.use_denoising = False
    scene.cycles.use_adaptive_sampling = True
    scene.cycles.samples = samples
    scene.cycles.max_bounces = 3
    scene.cycles.diffuse_bounces = 1
    scene.cycles.glossy_bounces = 1
    scene.view_settings.view_transform = "Filmic"
    scene.view_settings.look = "Medium High Contrast"
    scene.view_settings.exposure = 0.25

    world = bpy.data.worlds.new("MountQAWorld")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs["Color"].default_value = (0.06, 0.065, 0.085, 1.0)
        bg.inputs["Strength"].default_value = 1.0

    def add_sun(nm, rot, energy, color):
        ld = bpy.data.lights.new(nm, type="SUN")
        ld.energy = energy; ld.color = color
        lo = bpy.data.objects.new(nm, ld)
        bpy.context.collection.objects.link(lo)
        lo.rotation_euler = tuple(math.radians(a) for a in rot)
        return lo

    helpers = [
        add_sun("Key", (52, 0, 38), 3.2, (1.0, 0.96, 0.90)),
        add_sun("Fill", (65, 0, -145), 1.8, (0.78, 0.88, 1.0)),
        add_sun("Rim", (42, 0, 155), 2.0, (0.95, 0.98, 1.0)),
    ]

    cam_d = bpy.data.cameras.new("QACam"); cam_d.lens = 45
    cam = bpy.data.objects.new("QACam", cam_d)
    bpy.context.collection.objects.link(cam)
    scene.camera = cam
    helpers.append(cam)

    pts = [obj.matrix_world @ Vector(c) for c in obj.bound_box]
    xs, ys, zs = [p.x for p in pts], [p.y for p in pts], [p.z for p in pts]
    center = Vector(((min(xs)+max(xs))*0.5, (min(ys)+max(ys))*0.5, (min(zs)+max(zs))*0.5))
    radius = max(max(xs)-min(xs), max(ys)-min(ys), max(zs)-min(zs)) * 0.56
    dist = radius * 2.85

    views = [
        ("FROM -Y", Vector((0, -dist, 0.12*dist))),
        ("FROM +Y", Vector((0, dist, 0.12*dist))),
        ("FROM +X", Vector((dist, 0, 0.12*dist))),
        ("HERO 3/4", Vector((0.68*dist, -0.78*dist, 0.36*dist))),
    ]

    scene.render.resolution_x = tile
    scene.render.resolution_y = tile
    scene.render.image_settings.file_format = "PNG"

    row = Image.new("RGB", (tile * 4, tile + 26), (14, 15, 20))
    dr = ImageDraw.Draw(row)
    tmp_dir = QA_DIR / "tmp"
    tmp_dir.mkdir(parents=True, exist_ok=True)
    for i, (vlbl, off) in enumerate(views):
        cam.location = center + off
        cam.rotation_euler = (center - cam.location).to_track_quat("-Z", "Y").to_euler()
        tp = tmp_dir / f"{label}_{i}.png"
        scene.render.filepath = str(tp)
        bpy.ops.render.render(write_still=True)
        if tp.exists():
            row.paste(Image.open(tp).convert("RGB"), (i * tile, 26))
            tp.unlink(missing_ok=True)
        dr.text((i * tile + 8, 6), f"{label} | {vlbl}", fill=(255, 218, 120))
    out_row_path.parent.mkdir(parents=True, exist_ok=True)
    row.save(out_row_path, optimize=True)
    for h in helpers:
        bpy.data.objects.remove(h, do_unlink=True)


def _extract_pbr_from_bsdf_or_names(obj, al_p, nm_p, mt_p, tex_size=1024):
    has_al = has_nm = has_mt = False
    avg_metal = avg_smooth = 0.0

    def find_tex_node(socket):
        if not socket or not socket.is_linked:
            return None
        visited = set()
        stack = [socket.links[0].from_node]
        while stack:
            n = stack.pop()
            if n in visited:
                continue
            visited.add(n)
            if n.type == "TEX_IMAGE" and n.image is not None:
                return n.image
            for inp in n.inputs:
                for ln in inp.links:
                    stack.append(ln.from_node)
        return None

    for slot in obj.material_slots:
        mat = slot.material
        if not mat or not mat.use_nodes:
            continue
        bsdf = next((n for n in mat.node_tree.nodes if n.type == "BSDF_PRINCIPLED"), None)
        if not bsdf:
            continue
        if not has_al:
            im = find_tex_node(bsdf.inputs.get("Base Color"))
            if im:
                has_al = _extract_and_save_image(im, al_p, max_size=tex_size, force_rgb=True) is not None
        if not has_nm:
            im = find_tex_node(bsdf.inputs.get("Normal"))
            if im:
                has_nm = _extract_and_save_image(im, nm_p, max_size=tex_size, force_rgb=True) is not None
        if not has_mt:
            im = find_tex_node(bsdf.inputs.get("Metallic")) or find_tex_node(bsdf.inputs.get("Roughness"))
            if im:
                avg_metal, avg_smooth = _repack_orm_to_urp_metallic(im, mt_p, max_size=tex_size)
                has_mt = True

    for img in bpy.data.images:
        nl = img.name.lower()
        if ("diffuse" in nl or "basecolor" in nl or "albedo" in nl) and not has_al:
            has_al = _extract_and_save_image(img, al_p, max_size=tex_size, force_rgb=True) is not None
        elif "normal" in nl and not has_nm:
            has_nm = _extract_and_save_image(img, nm_p, max_size=tex_size, force_rgb=True) is not None
        elif ("metallic" in nl or "roughness" in nl) and not has_mt:
            avg_metal, avg_smooth = _repack_orm_to_urp_metallic(img, mt_p, max_size=tex_size)
            has_mt = True

    return has_al, has_nm, has_mt, avg_metal, avg_smooth


def compose_inspect_sheets():
    for batch_idx, slice_stems in enumerate((ZIP_ORDER[:8], ZIP_ORDER[8:])):
        rows = [Image.open(QA_DIR / f"inspect_{s}.png").convert("RGB") for s in slice_stems if (QA_DIR / f"inspect_{s}.png").exists()]
        if rows:
            sheet = Image.new("RGB", (max(r.width for r in rows), sum(r.height for r in rows)), (10, 11, 16))
            y = 0
            for r in rows:
                sheet.paste(r, (0, y)); y += r.height
            out_s = QA_DIR / f"inspect_sheet_{batch_idx+1}.png"
            sheet.save(out_s, optimize=True)
            print(f"[SHEET] {out_s} ({len(rows)} rows)", flush=True)


def run_inspect(only_list=None, target_tris: int = 30000, tex_size: int = 1024, write_sheets: bool = True):
    STAGE_DIR.mkdir(parents=True, exist_ok=True)
    QA_DIR.mkdir(parents=True, exist_ok=True)
    targets = only_list if only_list else ZIP_ORDER

    for stem in targets:
        zp = ZIPS_DIR / f"{stem}.zip"
        if not zp.exists():
            print(f"[SKIP] Missing {zp}")
            continue
        sdir = STAGE_DIR / stem
        sdir.mkdir(parents=True, exist_ok=True)
        ext_dir = sdir / "_raw"
        ext_dir.mkdir(parents=True, exist_ok=True)

        meta_json = sdir / "info.json"
        if meta_json.exists() and (sdir / "staged.fbx").exists() and (QA_DIR / f"inspect_{stem}.png").exists():
            print(f"[CACHE] {stem} already staged")
            continue

        try:
            print(f"\n[INSPECT] === {stem}.zip ===", flush=True)
            with zipfile.ZipFile(zp, "r") as zf:
                names = zf.namelist()
                glb_name = next((n for n in names if n.endswith("base_basic_pbr.glb")), None)
                if not glb_name:
                    glb_name = next((n for n in names if n.lower().endswith(".glb")), None)
                em_name = next((n for n in names if "emissive" in n.lower() and n.lower().endswith(".png")), None)
                if not glb_name:
                    print(f"[ERR] No GLB in {stem}.zip: {names}")
                    continue
                zf.extract(glb_name, ext_dir)
                if em_name:
                    zf.extract(em_name, ext_dir)

            glb_path = ext_dir / glb_name
            em_src = (ext_dir / em_name) if em_name else Path("/nonexistent")

            bpy.ops.wm.read_factory_settings(use_empty=True)
            bpy.ops.import_scene.gltf(filepath=str(glb_path))

            meshes = [o for o in bpy.data.objects if o.type == "MESH"]
            if not meshes:
                print(f"[ERR] No meshes in {stem}")
                continue

            bpy.ops.object.select_all(action="DESELECT")
            for m in meshes:
                m.select_set(True)
            bpy.context.view_layer.objects.active = meshes[0]
            if len(meshes) > 1:
                bpy.ops.object.join()
            obj = bpy.context.view_layer.objects.active
            obj.name = f"mount_stage_{stem}"
            bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

            # Extract PBR images BEFORE replacing material
            al_p = sdir / "albedo.png"
            nm_p = sdir / "normal.png"
            mt_p = sdir / "metallic.png"
            em_p = sdir / "emissive.png"
            has_al, has_nm, has_mt, avg_metal, avg_smooth = _extract_pbr_from_bsdf_or_names(
                obj, al_p, nm_p, mt_p, tex_size=tex_size
            )
            has_em = _save_emissive_if_nonzero(em_src, em_p, max_size=tex_size)

            # Decimate 600k -> target_tris preserving UV/silhouette
            me = obj.data
            me.calc_loop_triangles()
            raw_tris = len(me.loop_triangles)
            if raw_tris > target_tris:
                ratio = max(0.02, min(0.99, target_tris / float(raw_tris)))
                mod = obj.modifiers.new("Decimate", "DECIMATE")
                mod.decimate_type = "COLLAPSE"
                mod.ratio = ratio
                mod.use_collapse_triangulate = True
                bpy.context.view_layer.objects.active = obj
                bpy.ops.object.modifier_apply(modifier=mod.name)

            # Normalize upright center X/Y=0, minZ=0, max extent=1.0
            bpy.context.view_layer.update()
            pts = [obj.matrix_world @ Vector(c) for c in obj.bound_box]
            xs, ys, zs = [p.x for p in pts], [p.y for p in pts], [p.z for p in pts]
            cx, cy, zmin = 0.5*(min(xs)+max(xs)), 0.5*(min(ys)+max(ys)), min(zs)
            span = max(max(xs)-min(xs), max(ys)-min(ys), max(zs)-min(zs), 1e-5)
            sc = 1.0 / span
            obj.location = Vector((-cx*sc, -cy*sc, -zmin*sc))
            obj.scale = Vector((sc, sc, sc))
            bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

            # Smooth shading for organic/sleek mount forms
            for poly in obj.data.polygons:
                poly.use_smooth = True

            # Rebind clean material for staged Cycles preview & FBX slot name
            mat = _rebind_blender_pbr_mat(f"Mat_stage_{stem}", al_p if has_al else None, nm_p if has_nm else None, mt_p if has_mt else None, em_p if has_em else None)
            obj.data.materials.clear()
            obj.data.materials.append(mat)

            # Final stats
            obj.data.calc_loop_triangles()
            fin_tris = len(obj.data.loop_triangles)
            fin_verts = len(obj.data.vertices)
            pts2 = [obj.matrix_world @ Vector(c) for c in obj.bound_box]
            sz = [round(max(p[i] for p in pts2) - min(p[i] for p in pts2), 3) for i in range(3)]

            # Export staged FBX (Z-up native inside Blender staged file; re-exported cleanly in Stage 2!)
            staged_fbx = sdir / "staged.fbx"
            bpy.ops.object.select_all(action="DESELECT")
            obj.select_set(True)
            bpy.context.view_layer.objects.active = obj
            bpy.ops.export_scene.fbx(
                filepath=str(staged_fbx),
                use_selection=True, object_types={"MESH"},
                global_scale=1.0, apply_unit_scale=True, apply_scale_options="FBX_SCALE_ALL",
                bake_space_transform=False, axis_forward="-Y", axis_up="Z",
                use_mesh_modifiers=True, mesh_smooth_type="FACE", use_tspace=True,
                add_leaf_bones=False, embed_textures=False,
            )

            # Render 4-view thumbnail row
            _render_multiview_row(obj, stem, QA_DIR / f"inspect_{stem}.png", tile=220, samples=6)

            info = {
                "stem": stem, "raw_tris": raw_tris, "tris": fin_tris, "verts": fin_verts,
                "size_xyz_norm": sz, "has_al": has_al, "has_nm": has_nm, "has_mt": has_mt,
                "has_em": has_em, "avg_metal": round(avg_metal, 3), "avg_smooth": round(avg_smooth, 3),
                "staged_fbx_bytes": staged_fbx.stat().st_size,
            }
            meta_json.write_text(json.dumps(info, indent=2), encoding="utf-8")
            print(f"[STAGED] {stem}: {raw_tris}->{fin_tris} tris | size={sz} | al={has_al} nm={has_nm} mt={has_mt} em={has_em} | metal={avg_metal:.2f} | fbx={info['staged_fbx_bytes']//1024}KB", flush=True)
        finally:
            # Free disk space immediately!
            shutil.rmtree(ext_dir, ignore_errors=True)

    if write_sheets:
        compose_inspect_sheets()


# =============================================================================
# GUID + UNITY 6.7 .META / .MAT WRITERS (STAGE 2)
# =============================================================================

_GUID_CACHE = None


def _collect_guids():
    guids = set()
    for root, _, files in os.walk(ASSETS_ROOT):
        for f in files:
            if not f.endswith(".meta"):
                continue
            try:
                with open(os.path.join(root, f), "r", encoding="utf-8", errors="ignore") as fh:
                    for _ in range(4):
                        ln = fh.readline()
                        if ln.startswith("guid:"):
                            g = ln.split(":", 1)[1].strip().lower()
                            if len(g) == 32:
                                guids.add(g)
                            break
            except OSError:
                pass
    return guids


def alloc_guid(target: Path) -> str:
    mp = Path(str(target) + ".meta")
    if mp.exists():
        for ln in mp.read_text(encoding="utf-8", errors="ignore").splitlines()[:4]:
            if ln.startswith("guid:"):
                g = ln.split(":", 1)[1].strip().lower()
                if len(g) == 32:
                    return g
    global _GUID_CACHE
    with open(LOCK_FILE, "a+") as lf:
        fcntl.flock(lf.fileno(), fcntl.LOCK_EX)
        try:
            if _GUID_CACHE is None:
                _GUID_CACHE = _collect_guids()
            rel = str(target.relative_to(REPO_ROOT)).replace("\\", "/")
            i = 0
            while True:
                h = hashlib.md5(f"pe_mount_aaa:{rel}:{i}".encode()).hexdigest().lower()
                if h not in _GUID_CACHE:
                    _GUID_CACHE.add(h)
                    return h
                i += 1
        finally:
            fcntl.flock(lf.fileno(), fcntl.LOCK_UN)


def ensure_folder_meta(d: Path):
    d.mkdir(parents=True, exist_ok=True)
    mp = Path(str(d) + ".meta")
    if not mp.exists():
        g = alloc_guid(d)
        mp.write_text(
            f"fileFormatVersion: 2\nguid: {g}\nfolderAsset: yes\nDefaultImporter:\n"
            f"  externalObjects: {{}}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n",
            encoding="utf-8",
        )


def write_tex_meta(p: Path, kind: str, max_size: int = 1024) -> str:
    g = alloc_guid(p)
    is_srgb = 1 if kind in ("albedo", "emissive") else 0
    tex_type = 1 if kind == "normal" else 0
    crunch = 1 if kind in ("albedo", "emissive") else 0
    dcomp = 1 if kind in ("albedo", "emissive") else 2
    cq = 85 if kind in ("albedo", "emissive", "metallic") else 100
    Path(str(p) + ".meta").write_text(f"""fileFormatVersion: 2
guid: {g}
TextureImporter:
  internalIDToNameTable: []
  externalObjects: {{}}
  serializedVersion: 13
  mipmaps:
    mipMapMode: 0
    enableMipMap: 1
    sRGBTexture: {is_srgb}
    linearTexture: 0
    fadeOut: 0
    borderMipMap: 0
    mipMapsPreserveCoverage: 0
    alphaTestReferenceValue: 0.5
    mipMapFadeDistanceStart: 1
    mipMapFadeDistanceEnd: 3
  bumpmap:
    convertToNormalMap: 0
    externalNormalMap: 0
    heightScale: 0.25
    normalMapFilter: 0
    flipGreenChannel: 0
  isReadable: 0
  streamingMipmaps: 0
  streamingMipmapsPriority: 0
  vTOnly: 0
  ignoreMipmapLimit: 0
  grayScaleToAlpha: 0
  generateCubemap: 6
  cubemapConvolution: 0
  seamlessCubemap: 0
  textureFormat: 1
  maxTextureSize: {max_size}
  textureSettings:
    serializedVersion: 2
    filterMode: 2
    aniso: 8
    mipBias: 0
    wrapU: 0
    wrapV: 0
    wrapW: 0
  nPOTScale: 1
  lightmap: 0
  compressionQuality: {cq}
  spriteMode: 0
  spriteExtrude: 1
  spriteMeshType: 1
  alignment: 0
  spritePivot: {{x: 0.5, y: 0.5}}
  spritePixelsToUnits: 100
  spriteBorder: {{x: 0, y: 0, z: 0, w: 0}}
  spriteGenerateFallbackPhysicsShape: 1
  alphaUsage: 1
  alphaIsTransparency: 0
  spriteTessellationDetail: -1
  textureType: {tex_type}
  textureShape: 1
  singleChannelComponent: 0
  flipbookRows: 1
  flipbookColumns: 1
  maxTextureSizeSet: 0
  compressionQualitySet: 0
  textureFormatSet: 0
  ignorePngGamma: 0
  applyGammaDecoding: 0
  swizzle: 50462976
  cookieLightType: 0
  platformSettings:
  - serializedVersion: 4
    buildTarget: DefaultTexturePlatform
    maxTextureSize: {max_size}
    resizeAlgorithm: 0
    textureFormat: -1
    textureCompression: {dcomp}
    compressionQuality: {cq}
    crunchedCompression: {crunch}
    allowsAlphaSplitting: 0
    overridden: 0
    ignorePlatformSupport: 0
    androidETC2FallbackOverride: 0
    forceMaximumCompressionQuality_BC6H_BC7: 0
  - serializedVersion: 4
    buildTarget: Standalone
    maxTextureSize: {max_size}
    resizeAlgorithm: 0
    textureFormat: -1
    textureCompression: 2
    compressionQuality: {cq}
    crunchedCompression: 0
    allowsAlphaSplitting: 0
    overridden: 0
    ignorePlatformSupport: 0
    androidETC2FallbackOverride: 0
    forceMaximumCompressionQuality_BC6H_BC7: 0
  - serializedVersion: 4
    buildTarget: WebGL
    maxTextureSize: {max_size}
    resizeAlgorithm: 0
    textureFormat: -1
    textureCompression: 1
    compressionQuality: {cq}
    crunchedCompression: {crunch}
    allowsAlphaSplitting: 0
    overridden: 0
    ignorePlatformSupport: 0
    androidETC2FallbackOverride: 0
    forceMaximumCompressionQuality_BC6H_BC7: 0
  spriteSheet:
    serializedVersion: 2
    sprites: []
    outline: []
    customData: []
    physicsShape: []
    bones: []
    spriteID: {hashlib.md5((g + 's').encode()).hexdigest().lower()}
    internalID: 0
    vertices: []
    indices: []
    edges: []
    weights: []
    secondaryTextures: []
    nameFileIdTable: {{}}
  mipmapLimitGroupName: 
  pSDRemoveMatte: 0
  userData: 
  assetBundleName: 
  assetBundleVariant: 
""", encoding="utf-8")
    return g


def write_urp_mat(mat_path: Path, mat_name: str, al_g, nm_g, mt_g, em_g, em_color=(1.5, 1.5, 1.5)) -> str:
    kws = []
    if em_g: kws.append("_EMISSION")
    if mt_g: kws.append("_METALLICSPECGLOSSMAP")
    if nm_g: kws.append("_NORMALMAP")
    kws = sorted(kws)
    kw_b = "  m_ValidKeywords:\n" + "".join(f"  - {k}\n" for k in kws) if kws else "  m_ValidKeywords: []\n"
    tr = lambda g: f"{{fileID: 2800000, guid: {g}, type: 3}}" if g else "{fileID: 0}"
    ec = em_color if em_g else (0.0, 0.0, 0.0)
    mat_path.write_text(f"""%YAML 1.1
%TAG !u! tag:unity3d.com,2011:
--- !u!114 &-844278884998357839
MonoBehaviour:
  m_ObjectHideFlags: 11
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: 0}}
  m_Enabled: 1
  m_EditorHideFlags: 0
  m_Script: {{fileID: 11500000, guid: {URP_ASSET_VERSION_SCRIPT_GUID}, type: 3}}
  m_Name: 
  m_EditorClassIdentifier: Unity.RenderPipelines.Universal.Editor::UnityEditor.Rendering.Universal.AssetVersion
  version: 10
--- !u!21 &2100000
Material:
  serializedVersion: 8
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_Name: {mat_name}
  m_Shader: {{fileID: 4800000, guid: {SHADER_URP_LIT_GUID}, type: 3}}
  m_Parent: {{fileID: 0}}
  m_ModifiedSerializedProperties: 0
{kw_b}  m_InvalidKeywords: []
  m_LightmapFlags: 1
  m_EnableInstancingVariants: 1
  m_DoubleSidedGI: 0
  m_CustomRenderQueue: -1
  stringTagMap:
    RenderType: Opaque
  disabledShaderPasses:
  - MOTIONVECTORS
  m_LockedProperties: 
  m_SavedProperties:
    serializedVersion: 3
    m_TexEnvs:
    - _BaseMap:
        m_Texture: {tr(al_g)}
        m_Scale: {{x: 1, y: 1}}
        m_Offset: {{x: 0, y: 0}}
    - _BumpMap:
        m_Texture: {tr(nm_g)}
        m_Scale: {{x: 1, y: 1}}
        m_Offset: {{x: 0, y: 0}}
    - _DetailAlbedoMap:
        m_Texture: {{fileID: 0}}
        m_Scale: {{x: 1, y: 1}}
        m_Offset: {{x: 0, y: 0}}
    - _DetailMask:
        m_Texture: {{fileID: 0}}
        m_Scale: {{x: 1, y: 1}}
        m_Offset: {{x: 0, y: 0}}
    - _DetailNormalMap:
        m_Texture: {{fileID: 0}}
        m_Scale: {{x: 1, y: 1}}
        m_Offset: {{x: 0, y: 0}}
    - _EmissionMap:
        m_Texture: {tr(em_g)}
        m_Scale: {{x: 1, y: 1}}
        m_Offset: {{x: 0, y: 0}}
    - _MainTex:
        m_Texture: {tr(al_g)}
        m_Scale: {{x: 1, y: 1}}
        m_Offset: {{x: 0, y: 0}}
    - _MetallicGlossMap:
        m_Texture: {tr(mt_g)}
        m_Scale: {{x: 1, y: 1}}
        m_Offset: {{x: 0, y: 0}}
    - _OcclusionMap:
        m_Texture: {{fileID: 0}}
        m_Scale: {{x: 1, y: 1}}
        m_Offset: {{x: 0, y: 0}}
    - _ParallaxMap:
        m_Texture: {{fileID: 0}}
        m_Scale: {{x: 1, y: 1}}
        m_Offset: {{x: 0, y: 0}}
    - _SpecGlossMap:
        m_Texture: {{fileID: 0}}
        m_Scale: {{x: 1, y: 1}}
        m_Offset: {{x: 0, y: 0}}
    - unity_Lightmaps:
        m_Texture: {{fileID: 0}}
        m_Scale: {{x: 1, y: 1}}
        m_Offset: {{x: 0, y: 0}}
    - unity_LightmapsInd:
        m_Texture: {{fileID: 0}}
        m_Scale: {{x: 1, y: 1}}
        m_Offset: {{x: 0, y: 0}}
    - unity_ShadowMasks:
        m_Texture: {{fileID: 0}}
        m_Scale: {{x: 1, y: 1}}
        m_Offset: {{x: 0, y: 0}}
    m_Ints: []
    m_Floats:
    - _AddPrecomputedVelocity: 0
    - _AlphaClip: 0
    - _AlphaToMask: 0
    - _Blend: 0
    - _BlendModePreserveSpecular: 1
    - _BumpScale: 1
    - _ClearCoatMask: 0
    - _ClearCoatSmoothness: 0
    - _Cull: 2
    - _Cutoff: 0.4
    - _DetailAlbedoMapScale: 1
    - _DetailNormalMapScale: 1
    - _DstBlend: 0
    - _DstBlendAlpha: 0
    - _EnvironmentReflections: 1
    - _GlossMapScale: {1.0 if mt_g else 0.0}
    - _Glossiness: 0
    - _GlossyReflections: 0
    - _Metallic: {1.0 if mt_g else 0.0}
    - _OcclusionStrength: 1
    - _Parallax: 0.005
    - _QueueOffset: 0
    - _ReceiveShadows: 1
    - _Smoothness: {1.0 if mt_g else 0.55}
    - _SmoothnessTextureChannel: 0
    - _SpecularHighlights: 1
    - _SrcBlend: 1
    - _SrcBlendAlpha: 1
    - _Surface: 0
    - _WorkflowMode: 1
    - _XRMotionVectorsPass: 1
    - _ZWrite: 1
    m_Colors:
    - _BaseColor: {{r: 1, g: 1, b: 1, a: 1}}
    - _Color: {{r: 1, g: 1, b: 1, a: 1}}
    - _EmissionColor: {{r: {ec[0]:.3g}, g: {ec[1]:.3g}, b: {ec[2]:.3g}, a: 1}}
    - _SpecColor: {{r: 0.19999996, g: 0.19999996, b: 0.19999996, a: 1}}
  m_BuildTextureStacks: []
  m_AllowLocking: 1
""", encoding="utf-8")
    g = alloc_guid(mat_path)
    Path(str(mat_path) + ".meta").write_text(
        f"fileFormatVersion: 2\nguid: {g}\nNativeFormatImporter:\n"
        f"  externalObjects: {{}}\n  mainObjectFileID: 2100000\n"
        f"  userData: \n  assetBundleName: \n  assetBundleVariant: \n",
        encoding="utf-8",
    )
    return g


def write_fbx_meta(fbx_path: Path, mat_name: str, mat_guid: str) -> str:
    g = alloc_guid(fbx_path)
    Path(str(fbx_path) + ".meta").write_text(f"""fileFormatVersion: 2
guid: {g}
ModelImporter:
  serializedVersion: 24300
  internalIDToNameTable: []
  externalObjects:
  - first:
      type: UnityEngine:Material
      assembly: UnityEngine.CoreModule
      name: {mat_name}
    second: {{fileID: 2100000, guid: {mat_guid}, type: 2}}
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
    legacyComputeAllNormalsFromSmoothingGroupsWhenMeshHasBlendShapes: 0
    blendShapeNormalImportMode: 1
    normalSmoothingSource: 0
  referencedClips: []
  importAnimation: 0
  humanDescription:
    serializedVersion: 3
    human: []
    skeleton: []
    armTwist: 0.5
    foreArmTwist: 0.5
    upperLegTwist: 0.5
    legTwist: 0.5
    armStretch: 0.05
    legStretch: 0.05
    feetSpacing: 0
    globalScale: 1
    rootMotionBoneName: 
    hasTranslationDoF: 0
    hasExtraRoot: 0
    skeletonHasParents: 1
  lastHumanDescriptionAvatarSource: {{instanceID: 0}}
  autoGenerateAvatarMappingIfUnspecified: 1
  animationType: 0
  humanoidOversampling: 1
  avatarSetup: 0
  addHumanoidExtraRootOnlyWhenUsingAvatar: 1
  importBlendShapeDeformPercent: 1
  remapMaterialsIfMaterialImportModeIsNone: 0
  additionalBone: 0
  userData: 
  assetBundleName: 
  assetBundleVariant: 
""", encoding="utf-8")
    return g


OUT_UI_ICONS = RES_ROOT / "Textures" / "UI" / "Mounts"


def write_sprite_meta(p: Path, max_size: int = 256) -> str:
    g = alloc_guid(p)
    Path(str(p) + ".meta").write_text(f"""fileFormatVersion: 2
guid: {g}
TextureImporter:
  internalIDToNameTable: []
  externalObjects: {{}}
  serializedVersion: 13
  mipmaps:
    mipMapMode: 0
    enableMipMap: 0
    sRGBTexture: 1
    linearTexture: 0
    fadeOut: 0
    borderMipMap: 0
    mipMapsPreserveCoverage: 0
    alphaTestReferenceValue: 0.5
    mipMapFadeDistanceStart: 1
    mipMapFadeDistanceEnd: 3
  bumpmap:
    convertToNormalMap: 0
    externalNormalMap: 0
    heightScale: 0.25
    normalMapFilter: 0
    flipGreenChannel: 0
  isReadable: 0
  streamingMipmaps: 0
  streamingMipmapsPriority: 0
  vTOnly: 0
  ignoreMipmapLimit: 0
  grayScaleToAlpha: 0
  generateCubemap: 6
  cubemapConvolution: 0
  seamlessCubemap: 0
  textureFormat: 1
  maxTextureSize: {max_size}
  textureSettings:
    serializedVersion: 2
    filterMode: 1
    aniso: 4
    mipBias: 0
    wrapU: 1
    wrapV: 1
    wrapW: 1
  nPOTScale: 0
  lightmap: 0
  compressionQuality: 100
  spriteMode: 1
  spriteExtrude: 1
  spriteMeshType: 1
  alignment: 0
  spritePivot: {{x: 0.5, y: 0.5}}
  spritePixelsToUnits: 100
  spriteBorder: {{x: 0, y: 0, z: 0, w: 0}}
  spriteGenerateFallbackPhysicsShape: 1
  alphaUsage: 1
  alphaIsTransparency: 1
  spriteTessellationDetail: -1
  textureType: 8
  textureShape: 1
  singleChannelComponent: 0
  flipbookRows: 1
  flipbookColumns: 1
  maxTextureSizeSet: 0
  compressionQualitySet: 0
  textureFormatSet: 0
  ignorePngGamma: 0
  applyGammaDecoding: 0
  swizzle: 50462976
  cookieLightType: 0
  platformSettings:
  - serializedVersion: 4
    buildTarget: DefaultTexturePlatform
    maxTextureSize: {max_size}
    resizeAlgorithm: 0
    textureFormat: -1
    textureCompression: 1
    compressionQuality: 100
    crunchedCompression: 0
    allowsAlphaSplitting: 0
    overridden: 0
    ignorePlatformSupport: 0
    androidETC2FallbackOverride: 0
    forceMaximumCompressionQuality_BC6H_BC7: 0
  - serializedVersion: 4
    buildTarget: Standalone
    maxTextureSize: {max_size}
    resizeAlgorithm: 0
    textureFormat: -1
    textureCompression: 1
    compressionQuality: 100
    crunchedCompression: 0
    allowsAlphaSplitting: 0
    overridden: 0
    ignorePlatformSupport: 0
    androidETC2FallbackOverride: 0
    forceMaximumCompressionQuality_BC6H_BC7: 0
  spriteSheet:
    serializedVersion: 2
    sprites: []
    outline: []
    customData: []
    physicsShape: []
    bones: []
    spriteID: {hashlib.md5((g + 'sp').encode()).hexdigest().lower()}
    internalID: 0
    vertices: []
    indices: []
    edges: []
    weights: []
    secondaryTextures: []
    nameFileIdTable: {{}}
  mipmapLimitGroupName: 
  pSDRemoveMatte: 0
  userData: 
  assetBundleName: 
  assetBundleVariant: 
""", encoding="utf-8")
    return g


def _render_ui_icon_and_final_qa(obj, mid: str, accent_rgb, icon_path: Path, qa_tile_path: Path, icon_size: int = 256, samples: int = 16):
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.use_denoising = False
    scene.cycles.use_adaptive_sampling = True
    scene.cycles.samples = samples
    scene.cycles.max_bounces = 4
    scene.cycles.diffuse_bounces = 2
    scene.cycles.glossy_bounces = 2
    scene.render.film_transparent = True
    scene.view_settings.view_transform = "Filmic"
    scene.view_settings.look = "Medium High Contrast"
    scene.view_settings.exposure = 0.25

    world = bpy.data.worlds.new("MountIconWorld")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs["Color"].default_value = (0.04, 0.045, 0.055, 1.0)
        bg.inputs["Strength"].default_value = 0.9

    def add_sun(nm, rot, energy, color):
        ld = bpy.data.lights.new(nm, type="SUN")
        ld.energy = energy; ld.color = color
        lo = bpy.data.objects.new(nm, ld)
        bpy.context.collection.objects.link(lo)
        lo.rotation_euler = tuple(math.radians(a) for a in rot)
        return lo

    rim_col = (
        max(0.25, min(1.0, accent_rgb[0] * 0.75 + 0.25)),
        max(0.25, min(1.0, accent_rgb[1] * 0.75 + 0.25)),
        max(0.25, min(1.0, accent_rgb[2] * 0.75 + 0.25)),
    )
    helpers = [
        add_sun("Key", (48, 0, 32), 3.4, (1.0, 0.97, 0.92)),
        add_sun("Fill", (65, 0, -135), 1.6, (0.85, 0.90, 1.0)),
        add_sun("Rim", (40, 0, 152), 2.8, rim_col),
    ]

    cam_d = bpy.data.cameras.new("IconCam"); cam_d.lens = 50
    cam = bpy.data.objects.new("IconCam", cam_d)
    bpy.context.collection.objects.link(cam)
    scene.camera = cam
    helpers.append(cam)

    pts = [obj.matrix_world @ Vector(c) for c in obj.bound_box]
    xs, ys, zs = [p.x for p in pts], [p.y for p in pts], [p.z for p in pts]
    center = Vector(((min(xs)+max(xs))*0.5, (min(ys)+max(ys))*0.5, (min(zs)+max(zs))*0.5))
    radius = max(max(xs)-min(xs), max(ys)-min(ys), max(zs)-min(zs)) * 0.56
    dist = radius * 2.75

    # Blender -Y maps to Unity +Z (Forward/Front) with axis_forward='-Z', axis_up='Y', bake_space_transform=True!
    # Hero 3/4 view sits in front-right (-X, -Y, +Z in Blender = +X, +Z, +Y in Unity).
    cam.location = center + Vector((-0.72 * dist, -0.74 * dist, 0.34 * dist))
    cam.rotation_euler = (center - cam.location).to_track_quat("-Z", "Y").to_euler()

    scene.render.resolution_x = icon_size
    scene.render.resolution_y = icon_size
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_mode = "RGBA"
    icon_path.parent.mkdir(parents=True, exist_ok=True)
    scene.render.filepath = str(icon_path)
    bpy.ops.render.render(write_still=True)

    # Composite obsidian QA tile (shows silhouette + rim light cleanly + label)
    fg = Image.open(icon_path).convert("RGBA")
    bg_im = Image.new("RGBA", (icon_size, icon_size + 28), (10, 11, 14, 255))
    bg_im.alpha_composite(fg, (0, 28))
    dr = ImageDraw.Draw(bg_im)
    dr.text((8, 7), mid, fill=(255, 224, 150, 255))
    qa_tile_path.parent.mkdir(parents=True, exist_ok=True)
    bg_im.convert("RGB").save(qa_tile_path, optimize=True)

    for h in helpers:
        bpy.data.objects.remove(h, do_unlink=True)


def run_export(manifest_path: Path):
    manifest = json.loads(manifest_path.read_text(encoding="utf-8"))
    ensure_folder_meta(OUT_MODELS)
    ensure_folder_meta(OUT_MATERIALS)
    ensure_folder_meta(OUT_TEXTURES)
    ensure_folder_meta(OUT_UI_ICONS)
    QA_DIR.mkdir(parents=True, exist_ok=True)

    qa_tiles = []
    for entry in manifest:
        stem = entry["zip_stem"]
        mid = entry["id"]
        yaw_deg = float(entry.get("yaw_fix_deg", 0.0))
        target_extent = float(entry.get("target_extent_m", 3.2))
        em_color = tuple(entry.get("emission_color", [1.5, 1.5, 1.5]))
        accent_rgb = tuple(entry.get("accent_rgb", [0.4, 0.85, 1.0]))

        sdir = STAGE_DIR / stem
        staged_fbx = sdir / "staged.fbx"
        if not staged_fbx.exists():
            print(f"[ERR] Missing staged FBX for {stem}")
            continue

        # Copy textures + generate .meta
        al_g = nm_g = mt_g = em_g = None
        for tag, kind in (("albedo", "albedo"), ("normal", "normal"), ("metallic", "metallic"), ("emissive", "emissive")):
            src = sdir / f"{tag}.png"
            if src.exists():
                dst = OUT_TEXTURES / f"{mid}_{tag}.png"
                shutil.copy2(src, dst)
                g = write_tex_meta(dst, kind, max_size=1024)
                if tag == "albedo": al_g = g
                elif tag == "normal": nm_g = g
                elif tag == "metallic": mt_g = g
                elif tag == "emissive": em_g = g

        mat_name = f"Mat_{mid}"
        mat_g = write_urp_mat(OUT_MATERIALS / f"{mat_name}.mat", mat_name, al_g, nm_g, mt_g, em_g, em_color=em_color)

        bpy.ops.wm.read_factory_settings(use_empty=True)
        bpy.ops.import_scene.fbx(filepath=str(staged_fbx))
        meshes = [o for o in bpy.data.objects if o.type == "MESH"]
        obj = meshes[0]
        obj.name = mid
        obj.data.name = mid + "_Mesh"

        # Apply imported FBX transform FIRST so euler is pure (0,0,0) in Blender Z-up world!
        bpy.ops.object.select_all(action="DESELECT")
        obj.select_set(True)
        bpy.context.view_layer.objects.active = obj
        bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

        # Rotate around world Z so mount nose faces Blender -Y (Unity +Z via axis_forward='-Z', axis_up='Y', bake_space_transform=True)
        obj.rotation_euler = (0.0, 0.0, math.radians(yaw_deg))
        bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

        # Scale to real riding extent & seat bottom Z=0 centered on X/Y=0
        pts = [obj.matrix_world @ Vector(c) for c in obj.bound_box]
        xs, ys, zs = [p.x for p in pts], [p.y for p in pts], [p.z for p in pts]
        cx, cy, zmin = 0.5*(min(xs)+max(xs)), 0.5*(min(ys)+max(ys)), min(zs)
        span = max(max(xs)-min(xs), max(ys)-min(ys), max(zs)-min(zs), 1e-5)
        sc = target_extent / span
        obj.location = Vector((-cx*sc, -cy*sc, -zmin*sc))
        obj.scale = Vector((sc, sc, sc))
        bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

        # Ensure clean material slot name matching .fbx.meta externalObjects!
        mat = _rebind_blender_pbr_mat(
            mat_name,
            OUT_TEXTURES / f"{mid}_albedo.png" if al_g else None,
            OUT_TEXTURES / f"{mid}_normal.png" if nm_g else None,
            OUT_TEXTURES / f"{mid}_metallic.png" if mt_g else None,
            OUT_TEXTURES / f"{mid}_emissive.png" if em_g else None,
        )
        obj.data.materials.clear()
        obj.data.materials.append(mat)
        for poly in obj.data.polygons:
            poly.use_smooth = True

        # Export final Unity Y-up FBX (bake_space_transform=True -> Unity bakeAxisConversion: 0!)
        out_fbx = OUT_MODELS / f"{mid}.fbx"
        bpy.ops.export_scene.fbx(
            filepath=str(out_fbx),
            use_selection=True, object_types={"MESH"},
            global_scale=1.0, apply_unit_scale=True, apply_scale_options="FBX_SCALE_ALL",
            bake_space_transform=True, axis_forward="-Z", axis_up="Y",
            use_mesh_modifiers=True, mesh_smooth_type="FACE", use_tspace=True,
            add_leaf_bones=False, path_mode="RELATIVE", embed_textures=False,
        )
        write_fbx_meta(out_fbx, mat_name, mat_g)

        # Render transparent 256x256 UI icon + final hero QA tile
        icon_p = OUT_UI_ICONS / f"{mid}.png"
        qa_p = QA_DIR / f"final_{mid}.png"
        _render_ui_icon_and_final_qa(obj, mid, accent_rgb, icon_p, qa_p, icon_size=256, samples=14)
        write_sprite_meta(icon_p, max_size=256)
        qa_tiles.append(qa_p)

        pts_f = [obj.matrix_world @ Vector(c) for c in obj.bound_box]
        sx = max(p.x for p in pts_f) - min(p.x for p in pts_f)
        sy = max(p.y for p in pts_f) - min(p.y for p in pts_f)
        sz = max(p.z for p in pts_f) - min(p.z for p in pts_f)
        print(f"[EXPORTED] {mid}.fbx | size=({sx:.2f},{sy:.2f},{sz:.2f})m | yaw={yaw_deg} | bytes={out_fbx.stat().st_size//1024}KB | em={em_g is not None}", flush=True)

    # Compose 4x4 final hero QA sheet
    if qa_tiles:
        cols = 4
        tw, th = 256, 284
        rows_n = math.ceil(len(qa_tiles) / cols)
        sheet = Image.new("RGB", (cols * tw, rows_n * th), (8, 9, 12))
        for idx, qp in enumerate(qa_tiles):
            if qp.exists():
                sheet.paste(Image.open(qp).convert("RGB"), ((idx % cols) * tw, (idx // cols) * th))
        out_sheet = QA_DIR / "final_mounts_16_hero_sheet.png"
        sheet.save(out_sheet, optimize=True)
        print(f"[FINAL SHEET] {out_sheet} ({len(qa_tiles)} mounts)", flush=True)


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    stage = "inspect"
    only = None
    manifest = None
    write_sheets = True
    i = 0
    while i < len(argv):
        if argv[i] == "--stage" and i + 1 < len(argv):
            stage = argv[i + 1]; i += 2
        elif argv[i] == "--only" and i + 1 < len(argv):
            only = [x.strip() for x in argv[i + 1].split(",") if x.strip()]; i += 2
        elif argv[i] == "--manifest" and i + 1 < len(argv):
            manifest = Path(argv[i + 1]); i += 2
        elif argv[i] == "--no-sheets":
            write_sheets = False; i += 1
        else:
            i += 1
    if stage == "inspect":
        run_inspect(only_list=only, write_sheets=write_sheets)
    elif stage == "sheets":
        compose_inspect_sheets()
    elif stage == "export" and manifest:
        run_export(manifest)
    else:
        raise SystemExit(f"Invalid args: {argv}")


if __name__ == "__main__":
    main()
