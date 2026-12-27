"""
Phase 6 (Selva de Vyr) Rig, 8-Clip Animation, PBR Texture & Cycles Portrait Pipeline
Species:
  1. pm_bexiga_torre_esporos       (zip_08 GLB, Normal, Grounded, 26 bones, NATIVE texture_emissive.png)
  2. pm_favo_cesto_ambulante       (zip_07 GLB, Normal, Grounded, 26 bones, EXTRACTED honeycomb & amber eyes)
  3. pm_sino_raiz_invertido        (zip_06 GLB, Elite,  Grounded, 28 bones, NATIVE texture_emissive.png)
  4. pm_glandula_arco_purificadora (zip_09 GLB, Elite,  Grounded, 29 bones, EXTRACTED dorsal gland & pale eyes)
  5. pm_draga_sanguessuga_raiz     (zip_01 GLB, Normal, Grounded, 27 bones, EXTRACTED pustules, eyes & jaw throat)
  6. pm_altar_corola_bicefalo      (zip_03 GLB, Apex,   Grounded, 32 bones, NATIVE texture_emissive.png)

Usage (Blender 4.0.2):
  blender --background --python Game/BlenderSource/Scripts/f59_rig_batch_f6.py -- [--use-cache] [--only <id>] [--skip-qa] [--skip-portraits]
"""
import sys
sys.path.append("/usr/lib/python3/dist-packages")

import os
import re
import gc
import math
import glob
import json
import time
import hashlib
import argparse
import bpy
import bmesh
import numpy as np
from mathutils import Vector, Euler
from PIL import Image, ImageDraw, ImageFont, ImageFilter

# ---------------------------------------------------------------------------
# Paths & Constants
# ---------------------------------------------------------------------------
REPO_ROOT = "/home/antigravity/maykecorrea/PlanetExplorer"
COORDINATOR_SCRATCH = "/home/antigravity/.gemini/jetski/brain/v1/default/jetski_remote_agents_3p_devbox/983b108c-e908-451b-a069-fa2ba65ec636"
EXTRACTED_DIR = "/tmp/m_f59_drive/extracted"
CACHE_DIR = "/tmp/m_f59_drive/cache/f6"
QA_TILES_DIR = os.path.join(CACHE_DIR, "qa_tiles")
QA_OUT = os.path.join(COORDINATOR_SCRATCH, "f59_rig_f6_qa.png")
PORTRAITS_OUT = os.path.join(COORDINATOR_SCRATCH, "scratch/f59_monsters/raw_portraits")

MODELS_OUT = os.path.join(REPO_ROOT, "Game/Assets/Resources/Models/PlanetaryMonsters")
TEXTURES_OUT = os.path.join(REPO_ROOT, "Game/Assets/Resources/Textures/PlanetaryMonsters")
SPACE_FBX_META = os.path.join(REPO_ROOT, "Game/Assets/Resources/Models/SpaceMonsters/sm_alien_fish.fbx.meta")
SPACE_TEX_META_ALBEDO = os.path.join(REPO_ROOT, "Game/Assets/Resources/Textures/SpaceMonsters/tex_sm_alien_fish_albedo.png.meta")
SPACE_TEX_META_NORMAL = os.path.join(REPO_ROOT, "Game/Assets/Resources/Textures/SpaceMonsters/tex_sm_alien_fish_normal.png.meta")

GUID_PREFIX = "pm_f59_f6:"
INTERNAL_ID_PREFIX = "pm_f59_f6_clip:"

FPS = 30
TARGET_TRIS = 17850
TRIS_MIN = 17500
TRIS_MAX = 18000
TEX_SIZE = 1024
PORTRAIT_SIZE = 512
QA_TILE_SIZE = 280

# Exact 8 Generic clips @ 30 FPS
CLIPS = [
    ("Spawn",     0, 45, False),
    ("Idle",      0, 90, True),
    ("Walk",      0, 48, True),
    ("Attack",    0, 32, False),
    ("Defend",    0, 36, False),
    ("CastMagic", 0, 48, False),
    ("Skill",     0, 54, False),
    ("Death",     0, 52, False),
]

SPECIES_LIST = [
    ("bexiga_torre_esporos",       "zip_08", 26, "native"),
    ("favo_cesto_ambulante",       "zip_07", 26, "extracted"),
    ("sino_raiz_invertido",        "zip_06", 28, "native"),
    ("glandula_arco_purificadora", "zip_09", 29, "extracted"),
    ("draga_sanguessuga_raiz",     "zip_01", 27, "extracted"),
    ("altar_corola_bicefalo",      "zip_03", 32, "native"),
]


# ---------------------------------------------------------------------------
# GUID & .meta Utilities (deterministic prefix pm_f59_f6:, zero collisions)
# ---------------------------------------------------------------------------
def collect_existing_guids(exclude_paths):
    guids = set()
    excl = {os.path.abspath(p) for p in exclude_paths}
    for p in glob.glob(os.path.join(REPO_ROOT, "Game/Assets/**/*.meta"), recursive=True):
        if os.path.abspath(p) in excl:
            continue
        try:
            with open(p, "r", encoding="utf-8", errors="ignore") as f:
                txt = f.read(300)
            m = re.search(r"^guid:\s*([0-9a-f]{32})", txt, re.M)
            if m:
                guids.add(m.group(1))
        except Exception:
            pass
    return guids


def deterministic_guid(seed, used_guids):
    i = 0
    while True:
        g = hashlib.sha256(f"{GUID_PREFIX}{seed}:{i}".encode("utf-8")).hexdigest()[:32]
        if g not in used_guids:
            used_guids.add(g)
            return g
        i += 1


def deterministic_internal_id(seed, used_ids):
    i = 0
    while True:
        h = hashlib.sha256(f"{INTERNAL_ID_PREFIX}{seed}:{i}".encode("utf-8")).digest()
        val = int.from_bytes(h[:8], "little", signed=True)
        if val != 0 and val not in used_ids:
            used_ids.add(val)
            return val
        i += 1


def write_texture_meta(meta_path, guid, is_normal=False, is_srgb=True):
    tpl_path = SPACE_TEX_META_NORMAL if is_normal else SPACE_TEX_META_ALBEDO
    with open(tpl_path, "r", encoding="utf-8") as f:
        txt = f.read()
    txt = re.sub(r"^guid:\s*[0-9a-f]{32}", f"guid: {guid}", txt, count=1, flags=re.M)
    txt = re.sub(r"sRGBTexture:\s*\d+", f"sRGBTexture: {1 if is_srgb else 0}", txt, count=1)
    txt = re.sub(r"textureType:\s*\d+", f"textureType: {1 if is_normal else 0}", txt, count=1)
    txt = re.sub(r"convertToNormalMap:\s*\d+", "convertToNormalMap: 0", txt, count=1)
    txt = re.sub(r"maxTextureSize:\s*\d+", f"maxTextureSize: {TEX_SIZE}", txt)
    with open(meta_path, "w", encoding="utf-8") as f:
        f.write(txt)


def write_fbx_meta(meta_path, guid, species_id, take_map):
    with open(SPACE_FBX_META, "r", encoding="utf-8") as f:
        tpl = f.read()

    used_ids = set()
    clip_lines = ["    clipAnimations:"]
    body_mask = "01000000010000000100000001000000010000000100000001000000010000000100000001000000010000000100000001000000"
    for clip_name, first_f, last_f, is_loop in CLIPS:
        take_name = take_map[clip_name]
        iid = deterministic_internal_id(f"{species_id}:{clip_name}", used_ids)
        wrap = 2 if is_loop else 1
        lt = 1 if is_loop else 0
        clip_lines.append(
            f"    - serializedVersion: 16\n"
            f"      name: {clip_name}\n"
            f"      takeName: {take_name}\n"
            f"      internalID: {iid}\n"
            f"      firstFrame: {first_f}\n"
            f"      lastFrame: {last_f}\n"
            f"      wrapMode: {wrap}\n"
            f"      orientationOffsetY: 0\n"
            f"      level: 0\n"
            f"      cycleOffset: 0\n"
            f"      loop: 0\n"
            f"      hasAdditiveReferencePose: 0\n"
            f"      loopTime: {lt}\n"
            f"      loopBlend: 0\n"
            f"      loopBlendOrientation: 0\n"
            f"      loopBlendPositionY: 0\n"
            f"      loopBlendPositionXZ: 0\n"
            f"      keepOriginalOrientation: 0\n"
            f"      keepOriginalPositionY: 1\n"
            f"      keepOriginalPositionXZ: 0\n"
            f"      heightFromFeet: 0\n"
            f"      mirror: 0\n"
            f"      bodyMask: {body_mask}\n"
            f"      curves: []\n"
            f"      events: []\n"
            f"      transformMask: []\n"
            f"      maskType: 3\n"
            f"      maskSource: {{instanceID: 0}}\n"
            f"      additiveReferencePoseFrame: 0"
        )
    clips_block = "\n".join(clip_lines) + "\n    isReadable: 0"

    out = re.sub(r"^guid:\s*[0-9a-f]{32}", f"guid: {guid}", tpl, count=1, flags=re.M)
    out = re.sub(r"    clipAnimations:.*?\n    isReadable:\s*\d+", clips_block, out, count=1, flags=re.S)
    out = re.sub(r"animationType:\s*\d+", "animationType: 2", out, count=1)
    out = re.sub(r"importAnimation:\s*\d+", "importAnimation: 1", out, count=1)
    out = re.sub(r"legacyGenerateAnimations:\s*\d+", "legacyGenerateAnimations: 4", out, count=1)

    with open(meta_path, "w", encoding="utf-8") as f:
        f.write(out)


# ---------------------------------------------------------------------------
# Mesh Loading (weld BEFORE decimate, 17500..18000 tris, minZ=0, sanitize)
# ---------------------------------------------------------------------------
def load_clean_mesh(species_id, zip_id, use_cache=False):
    clean_blend = os.path.join(CACHE_DIR, f"{species_id}_clean.blend")
    if use_cache and os.path.exists(clean_blend):
        bpy.ops.wm.open_mainfile(filepath=clean_blend)
        obj = [o for o in bpy.data.objects if o.type == "MESH"][0]
        obj.name = f"pm_{species_id}_Mesh"
        obj.data.name = f"pm_{species_id}_MeshData"
        return obj

    bpy.ops.wm.read_factory_settings(use_empty=True)
    gc.collect()
    glb = os.path.join(EXTRACTED_DIR, str(zip_id), "base_basic_pbr.glb")
    bpy.ops.import_scene.gltf(filepath=glb)
    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    obj = meshes[0]
    bpy.context.view_layer.objects.active = obj
    obj.select_set(True)
    if len(meshes) > 1:
        for m in meshes[1:]:
            m.select_set(True)
        bpy.ops.object.join()
    bpy.ops.object.parent_clear(type="CLEAR_KEEP_TRANSFORM")
    for o in list(bpy.data.objects):
        if o != obj:
            bpy.data.objects.remove(o, do_unlink=True)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

    os.makedirs(CACHE_DIR, exist_ok=True)
    for im in bpy.data.images:
        if im.packed_file:
            nm = im.name.lower()
            im.filepath_raw = os.path.join(CACHE_DIR, f"{species_id}_{nm}.png")
            im.file_format = "PNG"
            im.save()

    # WELD FIRST before decimation so UV seams stay watertight
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
    loose_v = [v for v in bm.verts if len(v.link_faces) == 0]
    if loose_v:
        bmesh.ops.delete(bm, geom=loose_v, context="VERTS")
    non_tri = [f for f in bm.faces if len(f.verts) > 3]
    if non_tri:
        bmesh.ops.triangulate(bm, faces=non_tri)
    bm.to_mesh(obj.data)
    bm.free()
    obj.data.update()

    welded_tris = len(obj.data.polygons)
    if welded_tris > TRIS_MAX:
        mod = obj.modifiers.new("Decimate", "DECIMATE")
        mod.decimate_type = "COLLAPSE"
        mod.ratio = float(TARGET_TRIS) / max(1, welded_tris)
        mod.use_collapse_triangulate = True
        bpy.ops.object.modifier_apply(modifier=mod.name)

    cur_tris = len(obj.data.polygons)
    for _ in range(3):
        if cur_tris <= TRIS_MAX:
            break
        mod = obj.modifiers.new("DecimateRefine", "DECIMATE")
        mod.decimate_type = "COLLAPSE"
        mod.ratio = float(TARGET_TRIS) / max(1, cur_tris)
        mod.use_collapse_triangulate = True
        bpy.ops.object.modifier_apply(modifier=mod.name)
        cur_tris = len(obj.data.polygons)

    bm = bmesh.new()
    bm.from_mesh(obj.data)
    loose_v = [v for v in bm.verts if len(v.link_faces) == 0]
    if loose_v:
        bmesh.ops.delete(bm, geom=loose_v, context="VERTS")
    non_tri = [f for f in bm.faces if len(f.verts) > 3]
    if non_tri:
        bmesh.ops.triangulate(bm, faces=non_tri)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(obj.data)
    bm.free()
    obj.data.update()

    co = np.empty(len(obj.data.vertices) * 3, dtype=np.float32)
    obj.data.vertices.foreach_get("co", co)
    co = co.reshape(-1, 3)
    if not np.isfinite(co).all():
        co = np.nan_to_num(co, nan=0.0, posinf=0.0, neginf=0.0)
    co[:, 2] -= float(co[:, 2].min())
    obj.data.vertices.foreach_set("co", co.ravel())
    obj.data.update()

    obj.name = f"pm_{species_id}_Mesh"
    obj.data.name = f"pm_{species_id}_MeshData"
    bpy.ops.object.shade_smooth()
    bpy.ops.wm.save_as_mainfile(filepath=clean_blend)
    return obj


# ---------------------------------------------------------------------------
# Texture Extraction, Normal Renormalization & 3D-UV Selective Emissive Baking
# ---------------------------------------------------------------------------
def rasterize_3d_mask_to_uv(mesh_obj, size, mask_fn, blur=2.2):
    me = mesh_obj.data
    me.calc_loop_triangles()
    uv_layer = me.uv_layers.active.data

    n_v = len(me.vertices)
    co = np.empty(n_v * 3, dtype=np.float32)
    me.vertices.foreach_get("co", co)
    co = co.reshape(-1, 3)

    v_mask = mask_fn(co).astype(np.float32)
    out_img = Image.new("L", (size, size), 0)
    draw = ImageDraw.Draw(out_img)

    tri_vals = []
    for t in me.loop_triangles:
        w = float(max(v_mask[t.vertices[0]], v_mask[t.vertices[1]], v_mask[t.vertices[2]]))
        if w > 0.02:
            uvs = [uv_layer[li].uv for li in t.loops]
            pts = [(uv.x * (size - 1), (1.0 - uv.y) * (size - 1)) for uv in uvs]
            tri_vals.append((w, pts))
    tri_vals.sort(key=lambda x: x[0])
    for w, pts in tri_vals:
        val = int(min(255, max(0, round(w * 255.0))))
        draw.polygon(pts, fill=val)
    if blur > 0.0:
        out_img = out_img.filter(ImageFilter.GaussianBlur(radius=blur))
    return np.asarray(out_img, dtype=np.float32) / 255.0


def build_textures_for_species(species_id, zip_id, em_mode, mesh_obj):
    os.makedirs(TEXTURES_OUT, exist_ok=True)
    os.makedirs(CACHE_DIR, exist_ok=True)

    raw_diff = os.path.join(CACHE_DIR, f"{species_id}_texture_diffuse.png")
    raw_norm = os.path.join(CACHE_DIR, f"{species_id}_texture_normal.png")
    raw_mr = os.path.join(CACHE_DIR, f"{species_id}_texture_metallic-texture_roughness.png")

    # 1. Albedo (1024x1024 RGB sRGB)
    albedo_img = Image.open(raw_diff).convert("RGB").resize((TEX_SIZE, TEX_SIZE), Image.Resampling.LANCZOS)
    albedo_path = os.path.join(TEXTURES_OUT, f"tex_pm_{species_id}_albedo.png")
    albedo_img.save(albedo_path, optimize=True)

    # 2. Normal (1024x1024 RGB linear, re-normalized unit tangent vectors)
    norm_img = Image.open(raw_norm).convert("RGB").resize((TEX_SIZE, TEX_SIZE), Image.Resampling.BILINEAR)
    n_arr = np.asarray(norm_img, dtype=np.float32) / 255.0 * 2.0 - 1.0
    n_len = np.sqrt(np.maximum(1e-8, np.sum(n_arr * n_arr, axis=2, keepdims=True)))
    n_arr = np.clip((n_arr / n_len) * 0.5 + 0.5, 0.0, 1.0)
    normal_path = os.path.join(TEXTURES_OUT, f"tex_pm_{species_id}_normal.png")
    Image.fromarray((n_arr * 255.0 + 0.5).astype(np.uint8), mode="RGB").save(normal_path, optimize=True)

    # 3. Roughness (1024x1024 L linear — green channel of glTF metallicRoughness)
    mr_img = Image.open(raw_mr).convert("RGB").resize((TEX_SIZE, TEX_SIZE), Image.Resampling.BILINEAR)
    rough_arr = np.asarray(mr_img, dtype=np.uint8)[:, :, 1]
    rough_path = os.path.join(TEXTURES_OUT, f"tex_pm_{species_id}_roughness.png")
    Image.fromarray(rough_arr, mode="L").save(rough_path, optimize=True)

    # 4. Emissive (1024x1024 RGB sRGB)
    em_path = os.path.join(TEXTURES_OUT, f"tex_pm_{species_id}_emissive.png")
    if em_mode == "native":
        real_em = os.path.join(EXTRACTED_DIR, str(zip_id), "texture_emissive.png")
        assert os.path.exists(real_em), f"Missing native emissive: {real_em}"
        em_img = Image.open(real_em).convert("RGB").resize((TEX_SIZE, TEX_SIZE), Image.Resampling.LANCZOS)
        em_arr = np.asarray(em_img, dtype=np.float32) / 255.0
        nz_pct = float((em_arr.max(axis=2) > 0.05).mean() * 100.0)
        print(f"  [EMISSIVE] {species_id}: NATIVE active_glow_pixels={nz_pct:.2f}%", flush=True)
        em_img.save(em_path, optimize=True)
    else:
        alb = np.asarray(albedo_img, dtype=np.float32) / 255.0
        r, g, b = alb[:, :, 0], alb[:, :, 1], alb[:, :, 2]
        lum = 0.299 * r + 0.587 * g + 0.114 * b

        if species_id == "favo_cesto_ambulante":
            # Golden glowing honeycomb interior (top basin) + amber outer eye orbs around basket rim
            def honeycomb_top_zone(co):
                rad = np.sqrt(co[:, 0] ** 2 + co[:, 1] ** 2)
                return ((co[:, 2] > 0.84) & (rad < 0.72)).astype(np.float32)

            def rim_eyes_zone(co):
                rad = np.sqrt(co[:, 0] ** 2 + co[:, 1] ** 2)
                return ((co[:, 2] > 0.74) & (co[:, 2] < 1.06) & (rad > 0.70)).astype(np.float32)

            m_top = rasterize_3d_mask_to_uv(mesh_obj, TEX_SIZE, honeycomb_top_zone, blur=2.5)
            m_eyes = rasterize_3d_mask_to_uv(mesh_obj, TEX_SIZE, rim_eyes_zone, blur=2.5)

            yel_sig = np.clip((r - b - 0.16) / 0.26, 0.0, 1.0) * np.clip((g - b - 0.10) / 0.24, 0.0, 1.0)
            comb_glow = yel_sig * np.clip((lum - 0.24) / 0.42, 0.0, 1.0) * m_top
            eye_glow = np.clip((r - b - 0.24) / 0.26, 0.0, 1.0) * np.clip((r - g * 0.65 - 0.12) / 0.28, 0.0, 1.0) * m_eyes

            em = np.zeros_like(alb)
            em += comb_glow[:, :, None] * np.array([1.0, 0.82, 0.20]) * 0.92
            em += eye_glow[:, :, None] * np.array([1.0, 0.56, 0.10]) * 1.00

        elif species_id == "glandula_arco_purificadora":
            # Spongy golden-amber arched dorsal gland + pale glowing bioluminescent eye orbs on front mask
            def dorsal_gland_zone(co):
                return ((co[:, 2] > 1.24) & (co[:, 1] > -0.52)).astype(np.float32)

            def face_eyes_zone(co):
                d_l = np.linalg.norm(co - np.array([0.12, -0.68, 1.44]), axis=1)
                d_r = np.linalg.norm(co - np.array([-0.12, -0.68, 1.44]), axis=1)
                return np.clip(1.0 - np.minimum(d_l, d_r) / 0.16, 0.0, 1.0)

            m_gland = rasterize_3d_mask_to_uv(mesh_obj, TEX_SIZE, dorsal_gland_zone, blur=2.2)
            m_eyes = rasterize_3d_mask_to_uv(mesh_obj, TEX_SIZE, face_eyes_zone, blur=3.0)

            # Gland porous amber ridges vs recessed warm craters
            gland_warm = np.clip((r - b - 0.18) / 0.26, 0.0, 1.0) * np.clip((lum - 0.36) / 0.38, 0.0, 1.0) * m_gland
            # Pale mask eyes glow soft icy-cyan/jade for striking silhouette contrast against amber arch!
            eye_core = np.clip((lum - 0.32) / 0.42, 0.0, 1.0) * np.clip(1.0 - (r - b) * 2.2, 0.0, 1.0) * (m_eyes > 0.22)

            em = np.zeros_like(alb)
            em += gland_warm[:, :, None] * np.array([1.0, 0.68, 0.18]) * 0.72
            em += eye_core[:, :, None] * np.array([0.62, 0.98, 0.88]) * 0.95

        elif species_id == "draga_sanguessuga_raiz":
            # Glowing amber dorsal spore-pustules & flank eyes + warm fleshy inner maw glow
            def pustule_zone(co):
                return (co[:, 2] > 0.44).astype(np.float32)

            def maw_zone(co):
                return ((co[:, 1] < -0.58) & (np.abs(co[:, 0]) < 0.34) & (co[:, 2] > 0.14) & (co[:, 2] < 0.62)).astype(np.float32)

            m_pus = rasterize_3d_mask_to_uv(mesh_obj, TEX_SIZE, pustule_zone, blur=2.2)
            m_maw = rasterize_3d_mask_to_uv(mesh_obj, TEX_SIZE, maw_zone, blur=2.8)

            amber = np.clip((r - b - 0.18) / 0.24, 0.0, 1.0) * np.clip((r - g * 0.55 - 0.14) / 0.24, 0.0, 1.0) * m_pus
            maw_flesh = np.clip((r - g - 0.05) / 0.18, 0.0, 1.0) * np.clip((r - b - 0.05) / 0.18, 0.0, 1.0) * m_maw

            em = np.zeros_like(alb)
            em += amber[:, :, None] * np.array([1.0, 0.56, 0.14]) * 0.98
            em += maw_flesh[:, :, None] * np.array([0.96, 0.40, 0.24]) * 0.72
        else:
            raise ValueError(f"No emissive extractor for {species_id}")

        em = np.clip(em, 0.0, 1.0)
        nz_pct = float((em.max(axis=2) > 0.05).mean() * 100.0)
        print(f"  [EMISSIVE] {species_id}: EXTRACTED active_glow_pixels={nz_pct:.2f}%", flush=True)
        Image.fromarray((em * 255.0 + 0.5).astype(np.uint8), mode="RGB").save(em_path, optimize=True)

    return albedo_path, normal_path, rough_path, em_path


def wire_pbr_material(mesh_obj, species_id, albedo_path, normal_path, rough_path, em_path):
    mat = mesh_obj.data.materials[0] if mesh_obj.data.materials else bpy.data.materials.new(f"Mat_pm_{species_id}")
    if not mesh_obj.data.materials:
        mesh_obj.data.materials.append(mat)
    mat.name = f"Mat_pm_{species_id}"
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()

    out = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.location = (0, 0)
    out.location = (320, 0)
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])

    tex_alb = nt.nodes.new("ShaderNodeTexImage")
    tex_alb.image = bpy.data.images.load(albedo_path, check_existing=True)
    tex_alb.image.colorspace_settings.name = "sRGB"
    nt.links.new(tex_alb.outputs["Color"], bsdf.inputs["Base Color"])

    tex_rgh = nt.nodes.new("ShaderNodeTexImage")
    tex_rgh.image = bpy.data.images.load(rough_path, check_existing=True)
    tex_rgh.image.colorspace_settings.name = "Non-Color"
    nt.links.new(tex_rgh.outputs["Color"], bsdf.inputs["Roughness"])

    tex_nrm = nt.nodes.new("ShaderNodeTexImage")
    tex_nrm.image = bpy.data.images.load(normal_path, check_existing=True)
    tex_nrm.image.colorspace_settings.name = "Non-Color"
    nrm_node = nt.nodes.new("ShaderNodeNormalMap")
    nrm_node.inputs["Strength"].default_value = 1.0
    nt.links.new(tex_nrm.outputs["Color"], nrm_node.inputs["Color"])
    nt.links.new(nrm_node.outputs["Normal"], bsdf.inputs["Normal"])

    tex_em = nt.nodes.new("ShaderNodeTexImage")
    tex_em.image = bpy.data.images.load(em_path, check_existing=True)
    tex_em.image.colorspace_settings.name = "sRGB"
    nt.links.new(tex_em.outputs["Color"], bsdf.inputs["Emission Color"])
    em_strength_map = {
        "bexiga_torre_esporos": 1.85,
        "favo_cesto_ambulante": 1.55,
        "sino_raiz_invertido": 1.90,
        "glandula_arco_purificadora": 1.45,
        "draga_sanguessuga_raiz": 1.65,
        "altar_corola_bicefalo": 1.90,
    }
    bsdf.inputs["Emission Strength"].default_value = em_strength_map.get(species_id, 1.65)


# ---------------------------------------------------------------------------
# Skeleton Specs (measured directly from 4-view ortho grids + mesh clusters)
# Tuple: (name, parent, head_xyz, tail_xyz, use_deform, zone_tag)
# ---------------------------------------------------------------------------
def get_skeleton_spec(species_id):
    if species_id == "bexiga_torre_esporos":
        # 26 bones: egg-tower core + pink crown + 6 spore bladders (3F+3B) + 3 tripod legs
        bones = [
            ("Root",          None,        (0.0,   0.00, 0.00), (0.0,   0.00, 0.25), False, "root"),
            ("Pelvis",        "Root",      (0.0,   0.00, 0.56), (0.0,   0.00, 0.80), True,  "core"),
            ("BellyBase",     "Pelvis",    (0.0,   0.00, 0.56), (0.0,   0.00, 0.42), True,  "belly"),
            ("Spine1",        "Pelvis",    (0.0,   0.00, 0.80), (0.0,   0.00, 1.12), True,  "core"),
            ("Spine2",        "Spine1",    (0.0,   0.00, 1.12), (0.0,  -0.02, 1.44), True,  "core"),
            ("CrownBase",     "Spine2",    (0.0,  -0.04, 1.44), (0.0,  -0.09, 1.66), True,  "crown"),
            ("CrownInner",    "CrownBase", (0.0,  -0.10, 1.66), (0.0,  -0.12, 1.84), True,  "crown"),
            ("CrownLip_F",    "CrownBase", (0.0,  -0.24, 1.64), (0.0,  -0.28, 1.86), True,  "crown_f"),
            ("CrownLip_B",    "CrownBase", (0.0,   0.10, 1.68), (0.0,   0.12, 1.88), True,  "crown_b"),
            ("CrownLip_L",    "CrownBase", (0.17, -0.08, 1.66), (0.20, -0.08, 1.86), True,  "crown_L"),
            ("CrownLip_R",    "CrownBase", (-0.17,-0.08, 1.66), (-0.20,-0.08, 1.86), True,  "crown_R"),
            ("Bladder_F_Top", "Spine2",    (0.0,  -0.24, 1.28), (0.0,  -0.46, 1.28), True,  "blad_ft"),
            ("Bladder_F_L",   "Spine1",    (0.22, -0.22, 0.88), (0.42, -0.42, 0.88), True,  "blad_f_L"),
            ("Bladder_F_R",   "Spine1",    (-0.22,-0.22, 0.88), (-0.42,-0.42, 0.88), True,  "blad_f_R"),
            ("Bladder_B_Top", "Spine2",    (0.0,   0.24, 1.28), (0.0,   0.44, 1.28), True,  "blad_bt"),
            ("Bladder_B_L",   "Spine1",    (0.22,  0.22, 0.88), (0.42,  0.42, 0.88), True,  "blad_b_L"),
            ("Bladder_B_R",   "Spine1",    (-0.22, 0.22, 0.88), (-0.42, 0.42, 0.88), True,  "blad_b_R"),
        ]
        for side, s in [("L", 1.0), ("R", -1.0)]:
            bones += [
                (f"Hip_F_{side}",  "Pelvis",          (0.24*s, -0.20, 0.54), (0.46*s, -0.35, 0.34), True, f"fleg_{side}"),
                (f"Knee_F_{side}", f"Hip_F_{side}",   (0.46*s, -0.35, 0.34), (0.46*s, -0.36, 0.14), True, f"fleg_{side}"),
                (f"Foot_F_{side}", f"Knee_F_{side}",  (0.46*s, -0.36, 0.14), (0.46*s, -0.46, 0.02), True, f"fleg_{side}"),
            ]
        bones += [
            ("Hip_B",  "Pelvis", (0.0, 0.24, 0.54), (0.0, 0.46, 0.34), True, "bleg"),
            ("Knee_B", "Hip_B",  (0.0, 0.46, 0.34), (0.0, 0.47, 0.14), True, "bleg"),
            ("Foot_B", "Knee_B", (0.0, 0.47, 0.14), (0.0, 0.52, 0.02), True, "bleg"),
        ]
        return bones

    if species_id == "favo_cesto_ambulante":
        # 26 bones: honeycomb basket body + rim eyes + 5 radial root legs (3 segs each)
        bones = [
            ("Root",         None,           (0.0,   0.00, 0.00), (0.0,   0.00, 0.28), False, "root"),
            ("Pelvis",       "Root",         (0.0,   0.00, 0.48), (0.0,   0.00, 0.68), True,  "core"),
            ("BasketCore",   "Pelvis",       (0.0,   0.00, 0.68), (0.0,   0.00, 0.90), True,  "core"),
            ("HoneycombTop", "BasketCore",   (0.0,   0.00, 0.90), (0.0,   0.00, 1.12), True,  "comb"),
            ("Comb_L",       "HoneycombTop", (0.28,  0.00, 0.94), (0.52,  0.00, 1.04), True,  "comb_L"),
            ("Comb_R",       "HoneycombTop", (-0.28, 0.00, 0.94), (-0.52, 0.00, 1.04), True,  "comb_R"),
            ("Rim_F",        "BasketCore",   (0.0,  -0.56, 0.84), (0.0,  -0.86, 0.96), True,  "rim_f"),
            ("EyeGlow_F",    "Rim_F",        (-0.22,-0.68, 0.88), (-0.24,-0.88, 0.92), True,  "eye_f"),
            ("Rim_L",        "BasketCore",   (0.58, -0.18, 0.86), (0.88, -0.24, 0.96), True,  "rim_L"),
            ("Rim_R",        "BasketCore",   (-0.58,-0.18, 0.86), (-0.88,-0.24, 0.96), True,  "rim_R"),
            ("Rim_B",        "BasketCore",   (0.0,   0.56, 0.86), (0.0,   0.84, 0.98), True,  "rim_b"),
        ]
        # Exact measured 5-leg radial foot positions
        legs = [
            ("F_L", (0.32, -0.52, 0.54), (0.48, -0.78, 0.36), (0.46, -0.84, 0.14), (0.42, -0.86, 0.02), "leg_fl"),
            ("F_R", (-0.36,-0.48, 0.54), (-0.58,-0.70, 0.36), (-0.61,-0.72, 0.14), (-0.62,-0.74, 0.02), "leg_fr"),
            ("S_L", (0.52,  0.06, 0.54), (0.76,  0.10, 0.36), (0.82,  0.10, 0.14), (0.84,  0.10, 0.02), "leg_sl"),
            ("S_R", (-0.52, 0.08, 0.54), (-0.78, 0.12, 0.36), (-0.84, 0.12, 0.14), (-0.86, 0.12, 0.02), "leg_sr"),
            ("B",   (0.00,  0.54, 0.54), (-0.02, 0.80, 0.36), (-0.04, 0.84, 0.14), (-0.06, 0.86, 0.02), "leg_b"),
        ]
        for tag, h0, k0, a0, f0, zt in legs:
            bones += [
                (f"Hip_{tag}",  "Pelvis",      h0, k0, True, zt),
                (f"Knee_{tag}", f"Hip_{tag}",  k0, a0, True, zt),
                (f"Foot_{tag}", f"Knee_{tag}", a0, f0, True, zt),
            ]
        return bones

    if species_id == "sino_raiz_invertido":
        # 28 bones: 2-tier bell canopy + 3 glowing eyes + teeth skirt + 4 thick root legs
        bones = [
            ("Root",       None,        (0.0,   0.00, 0.00), (0.0,   0.00, 0.25), False, "root"),
            ("Pelvis",     "Root",      (0.0,   0.00, 0.54), (0.0,   0.00, 0.74), True,  "core"),
            ("BellLower",  "Pelvis",    (0.0,   0.00, 0.74), (0.0,   0.00, 1.04), True,  "bell_lo"),
            ("BellUpper",  "BellLower", (0.0,   0.00, 1.04), (0.0,   0.00, 1.44), True,  "bell_up"),
            ("BellCrown",  "BellUpper", (0.0,   0.00, 1.44), (0.0,   0.00, 1.78), True,  "bell_up"),
            ("Eye_C",      "BellLower", (0.0,  -0.58, 1.12), (0.0,  -0.84, 1.12), True,  "eye_c"),
            ("Eye_L",      "BellLower", (0.22, -0.56, 1.08), (0.34, -0.76, 1.08), True,  "eye_L"),
            ("Eye_R",      "BellLower", (-0.22,-0.56, 1.08), (-0.34,-0.76, 1.08), True,  "eye_R"),
            ("Rim_F",      "BellLower", (0.0,  -0.56, 0.80), (0.0,  -0.88, 0.70), True,  "rim_f"),
            ("Rim_B",      "BellLower", (0.0,   0.56, 0.80), (0.0,   0.86, 0.70), True,  "rim_b"),
            ("Rim_L",      "BellLower", (0.58,  0.00, 0.80), (0.92,  0.00, 0.70), True,  "rim_L"),
            ("Rim_R",      "BellLower", (-0.58, 0.00, 0.80), (-0.92, 0.00, 0.70), True,  "rim_R"),
            ("UpperRim_L", "BellUpper", (0.54,  0.00, 1.24), (0.82,  0.00, 1.18), True,  "urim_L"),
            ("UpperRim_R", "BellUpper", (-0.54, 0.00, 1.24), (-0.82, 0.00, 1.18), True,  "urim_R"),
            ("Teeth_L",    "BellLower", (0.24, -0.46, 0.68), (0.30, -0.56, 0.54), True,  "teeth_L"),
            ("Teeth_R",    "BellLower", (-0.24,-0.46, 0.68), (-0.30,-0.56, 0.54), True,  "teeth_R"),
        ]
        for side, s in [("L", 1.0), ("R", -1.0)]:
            bones += [
                (f"Hip_F_{side}",  "Pelvis",         (0.36*s, -0.28, 0.56), (0.52*s, -0.42, 0.34), True, f"fleg_{side}"),
                (f"Knee_F_{side}", f"Hip_F_{side}",  (0.52*s, -0.42, 0.34), (0.54*s, -0.44, 0.14), True, f"fleg_{side}"),
                (f"Foot_F_{side}", f"Knee_F_{side}", (0.54*s, -0.44, 0.14), (0.58*s, -0.48, 0.02), True, f"fleg_{side}"),
                (f"Hip_B_{side}",  "Pelvis",         (0.34*s,  0.30, 0.56), (0.44*s,  0.44, 0.34), True, f"bleg_{side}"),
                (f"Knee_B_{side}", f"Hip_B_{side}",  (0.44*s,  0.44, 0.34), (0.44*s,  0.46, 0.14), True, f"bleg_{side}"),
                (f"Foot_B_{side}", f"Knee_B_{side}", (0.44*s,  0.46, 0.14), (0.44*s,  0.52, 0.02), True, f"bleg_{side}"),
            ]
        return bones

    if species_id == "glandula_arco_purificadora":
        # 29 bones: arched dorsal gland + triangular head/2 pale eyes + 2 long front legs + central rear pillar leg
        bones = [
            ("Root",         None,     (0.0,   0.00, 0.00), (0.0,   0.00, 0.25), False, "root"),
            ("Pelvis",       "Root",   (0.0,   0.32, 1.06), (0.0,   0.10, 1.24), True,  "core"),
            ("Spine1",       "Pelvis", (0.0,   0.10, 1.24), (0.0,  -0.18, 1.38), True,  "core"),
            ("Spine2",       "Spine1", (0.0,  -0.18, 1.38), (0.0,  -0.44, 1.40), True,  "core"),
            ("Neck",         "Spine2", (0.0,  -0.44, 1.40), (0.0,  -0.58, 1.44), True,  "head"),
            ("Head",         "Neck",   (0.0,  -0.58, 1.44), (0.0,  -0.70, 1.34), True,  "head"),
            ("JawMask",      "Head",   (0.0,  -0.58, 1.28), (0.0,  -0.68, 1.12), True,  "head"),
            ("Eye_L",        "Head",   (0.12, -0.60, 1.44), (0.14, -0.71, 1.44), True,  "eye_L"),
            ("Eye_R",        "Head",   (-0.12,-0.60, 1.44), (-0.14,-0.71, 1.44), True,  "eye_R"),
            ("GlandArch_F",  "Spine2", (0.0,  -0.34, 1.44), (0.0,  -0.38, 1.72), True,  "gland"),
            ("GlandArch_M",  "Spine1", (0.0,  -0.06, 1.50), (0.0,  -0.06, 1.88), True,  "gland"),
            ("GlandArch_B",  "Pelvis", (0.0,   0.26, 1.38), (0.0,   0.34, 1.70), True,  "gland"),
            ("GlandRear",    "Pelvis", (0.0,   0.44, 1.28), (0.0,   0.62, 1.04), True,  "gland_b"),
            ("GlandFlank_L", "Spine1", (0.18, -0.10, 1.52), (0.38, -0.12, 1.66), True,  "gland_L"),
            ("GlandFlank_R", "Spine1", (-0.18,-0.10, 1.52), (-0.38,-0.12, 1.66), True,  "gland_R"),
        ]
        for side, s in [("L", 1.0), ("R", -1.0)]:
            bones += [
                (f"Shoulder_F_{side}", "Spine2",              (0.30*s, -0.30, 1.36), (0.50*s, -0.32, 1.18), True, f"fleg_{side}"),
                (f"UpperLeg_F_{side}", f"Shoulder_F_{side}",  (0.50*s, -0.32, 1.18), (0.54*s, -0.30, 0.80), True, f"fleg_{side}"),
                (f"LowerLeg_F_{side}", f"UpperLeg_F_{side}",  (0.54*s, -0.30, 0.80), (0.48*s, -0.44, 0.38), True, f"fleg_{side}"),
                (f"Foot_F_{side}",     f"LowerLeg_F_{side}",  (0.48*s, -0.44, 0.38), (0.48*s, -0.46, 0.04), True, f"fleg_{side}"),
            ]
        bones += [
            ("Hip_B",   "Pelvis",  (0.0,   0.34, 1.04), (0.0,   0.26, 0.68), True, "bleg"),
            ("Knee_B",  "Hip_B",   (0.0,   0.26, 0.68), (0.0,   0.48, 0.38), True, "bleg"),
            ("Ankle_B", "Knee_B",  (0.0,   0.48, 0.38), (0.0,   0.46, 0.14), True, "bleg"),
            ("Foot_B",  "Ankle_B", (0.0,   0.46, 0.14), (0.0,   0.56, 0.02), True, "bleg"),
            ("Toe_B_L", "Ankle_B", (0.08,  0.44, 0.14), (0.18,  0.38, 0.02), True, "bleg_L"),
            ("Toe_B_R", "Ankle_B", (-0.08, 0.44, 0.14), (-0.18, 0.38, 0.02), True, "bleg_R"),
        ]
        return bones

    if species_id == "draga_sanguessuga_raiz":
        # 27 bones: low-slung wide gaping jaw + pustules + 4 squat legs + blunt tail
        bones = [
            ("Root",      None,       (0.0,   0.00, 0.00), (0.0,   0.00, 0.20), False, "root"),
            ("Pelvis",    "Root",     (0.0,   0.30, 0.30), (0.0,   0.04, 0.36), True,  "core"),
            ("Spine1",    "Pelvis",   (0.0,   0.04, 0.36), (0.0,  -0.26, 0.38), True,  "core"),
            ("Spine2",    "Spine1",   (0.0,  -0.26, 0.38), (0.0,  -0.54, 0.38), True,  "core"),
            ("HeadCore",  "Spine2",   (0.0,  -0.54, 0.38), (0.0,  -0.78, 0.40), True,  "head"),
            ("Jaw_Top",   "HeadCore", (0.0,  -0.66, 0.50), (0.0,  -0.92, 0.68), True,  "jaw_top"),
            ("Jaw_Bot",   "HeadCore", (0.0,  -0.66, 0.28), (0.0,  -0.92, 0.22), True,  "jaw_bot"),
            ("Jaw_L",     "HeadCore", (0.14, -0.68, 0.38), (0.36, -0.90, 0.34), True,  "jaw_L"),
            ("Jaw_R",     "HeadCore", (-0.14,-0.68, 0.38), (-0.36,-0.90, 0.34), True,  "jaw_R"),
            ("Eye_L",     "HeadCore", (0.22, -0.56, 0.58), (0.28, -0.62, 0.68), True,  "eye_L"),
            ("Eye_R",     "HeadCore", (-0.22,-0.56, 0.58), (-0.28,-0.62, 0.68), True,  "eye_R"),
            ("Pustule_F", "Spine2",   (0.0,  -0.34, 0.54), (0.0,  -0.36, 0.68), True,  "pus"),
            ("Pustule_B", "Pelvis",   (0.0,   0.26, 0.48), (0.0,   0.28, 0.62), True,  "pus"),
            ("Tail1",     "Pelvis",   (0.0,   0.42, 0.30), (0.0,   0.70, 0.26), True,  "tail"),
            ("Tail2",     "Tail1",    (0.0,   0.70, 0.26), (0.0,   0.94, 0.18), True,  "tail"),
        ]
        for side, s in [("L", 1.0), ("R", -1.0)]:
            bones += [
                (f"Hip_F_{side}",  "Spine2",         (0.26*s, -0.34, 0.36), (0.40*s, -0.40, 0.24), True, f"fleg_{side}"),
                (f"Knee_F_{side}", f"Hip_F_{side}",  (0.40*s, -0.40, 0.24), (0.44*s, -0.46, 0.12), True, f"fleg_{side}"),
                (f"Foot_F_{side}", f"Knee_F_{side}", (0.44*s, -0.46, 0.12), (0.44*s, -0.54, 0.02), True, f"fleg_{side}"),
                (f"Hip_B_{side}",  "Pelvis",         (0.26*s,  0.30, 0.34), (0.42*s,  0.36, 0.22), True, f"bleg_{side}"),
                (f"Knee_B_{side}", f"Hip_B_{side}",  (0.42*s,  0.36, 0.22), (0.44*s,  0.42, 0.10), True, f"bleg_{side}"),
                (f"Foot_B_{side}", f"Knee_B_{side}", (0.44*s,  0.42, 0.10), (0.44*s,  0.32, 0.02), True, f"bleg_{side}"),
            ]
        return bones

    if species_id == "altar_corola_bicefalo":
        # 32 bones: twisted goblet trunk + 6 amber sacs + 2 toothed floral corollas + 6 gnarled root legs
        bones = [
            ("Root",          None,     (0.0,   0.00, 0.00), (0.0,   0.00, 0.28), False, "root"),
            ("Pelvis",        "Root",   (0.0,   0.00, 0.50), (0.0,   0.00, 0.78), True,  "core"),
            ("Trunk1",        "Pelvis", (0.0,   0.00, 0.78), (0.0,   0.00, 1.08), True,  "trunk"),
            ("Trunk2",        "Trunk1", (0.0,   0.00, 1.08), (0.0,   0.00, 1.38), True,  "trunk"),
            ("CanopyShelf_L", "Trunk2", (0.14,  0.00, 1.36), (0.56,  0.00, 1.46), True,  "shelf_L"),
            ("CanopyShelf_R", "Trunk2", (-0.14, 0.00, 1.36), (-0.56, 0.00, 1.46), True,  "shelf_R"),
        ]
        for side, s in [("L", 1.0), ("R", -1.0)]:
            bones += [
                (f"Neck_{side}",     "Trunk2",           (0.22*s, -0.10, 1.36), (0.24*s, -0.32, 1.54), True, f"cor_{side}"),
                (f"Corolla_{side}",  f"Neck_{side}",     (0.24*s, -0.32, 1.54), (0.25*s, -0.58, 1.62), True, f"cor_{side}"),
                (f"PetalTop_{side}", f"Corolla_{side}",  (0.25*s, -0.44, 1.64), (0.25*s, -0.56, 1.88), True, f"cor_{side}"),
                (f"JawBot_{side}",   f"Corolla_{side}",  (0.25*s, -0.42, 1.46), (0.25*s, -0.56, 1.32), True, f"cor_{side}"),
                (f"Sac_F_{side}",    "Trunk1",           (0.16*s, -0.18, 0.96), (0.34*s, -0.34, 1.04), True, f"sac_{side}"),
                (f"Sac_S_{side}",    "Trunk2",           (0.34*s,  0.00, 1.12), (0.52*s, -0.02, 1.18), True, f"sac_{side}"),
                (f"Sac_B_{side}",    "Trunk2",           (0.18*s,  0.24, 1.08), (0.36*s,  0.40, 1.14), True, f"sac_{side}"),
            ]
        roots = [
            ("F_L", (0.14, -0.22, 0.54), (0.24, -0.38, 0.28), (0.24, -0.46, 0.02), "rleg_fl"),
            ("F_R", (-0.18,-0.20, 0.54), (-0.26,-0.36, 0.28), (-0.34,-0.38, 0.02), "rleg_fr"),
            ("S_L", (0.22,  0.04, 0.54), (0.38,  0.10, 0.28), (0.48,  0.12, 0.02), "rleg_sl"),
            ("S_R", (-0.22, 0.02, 0.54), (-0.38, 0.06, 0.28), (-0.49, 0.11, 0.02), "rleg_sr"),
            ("B_L", (0.16,  0.22, 0.54), (0.24,  0.37, 0.28), (0.26,  0.47, 0.02), "rleg_bl"),
            ("B_R", (-0.14, 0.22, 0.54), (-0.20, 0.36, 0.28), (-0.24, 0.47, 0.02), "rleg_br"),
        ]
        for tag, h0, m0, f0, zt in roots:
            bones += [
                (f"RootHip_{tag}",  "Pelvis",          h0, m0, True, zt),
                (f"RootFoot_{tag}", f"RootHip_{tag}",  m0, f0, True, zt),
            ]
        return bones

    raise ValueError(f"Unknown species: {species_id}")


def build_armature(species_id, expected_bones):
    spec = get_skeleton_spec(species_id)
    assert len(spec) == expected_bones, f"{species_id}: expected {expected_bones} bones, got {len(spec)}"
    arm_data = bpy.data.armatures.new(f"pm_{species_id}_ArmatureData")
    arm_obj = bpy.data.objects.new("Armature", arm_data)
    bpy.context.collection.objects.link(arm_obj)
    bpy.context.view_layer.objects.active = arm_obj
    arm_obj.select_set(True)

    bpy.ops.object.mode_set(mode="EDIT")
    eb = arm_data.edit_bones
    created = {}
    for name, parent, head, tail, use_deform, _ in spec:
        b = eb.new(name)
        b.head = Vector(head)
        b.tail = Vector(tail)
        b.use_deform = use_deform
        if parent:
            b.parent = created[parent]
            b.use_connect = False
        b.roll = 0.0
        created[name] = b
    bpy.ops.object.mode_set(mode="OBJECT")
    arm_data.display_type = "OCTAHEDRAL"
    arm_obj.show_in_front = True
    return arm_obj, spec


# ---------------------------------------------------------------------------
# Anatomical Zone-Aware Skinning + 3-Pass Laplacian Smoothing
# ---------------------------------------------------------------------------
def point_to_segments_dist(pts, seg_a, seg_b):
    ab = seg_b - seg_a
    ab_len2 = np.maximum(1e-8, np.sum(ab * ab, axis=1))
    ap = pts[:, None, :] - seg_a[None, :, :]
    t = np.sum(ap * ab[None, :, :], axis=2) / ab_len2[None, :]
    t = np.clip(t, 0.0, 1.0)
    proj = seg_a[None, :, :] + t[:, :, None] * ab[None, :, :]
    diff = pts[:, None, :] - proj
    return np.sqrt(np.sum(diff * diff, axis=2))


def compute_zone_compatibility(species_id, pts, bone_zones):
    N = len(pts)
    B = len(bone_zones)
    compat = np.ones((N, B), dtype=np.float32)
    x, y, z = pts[:, 0], pts[:, 1], pts[:, 2]

    for j, zt in enumerate(bone_zones):
        if zt.endswith("_L"):
            compat[x < -0.02, j] = 0.02
        elif zt.endswith("_R"):
            compat[x > 0.02, j] = 0.02

        if species_id == "bexiga_torre_esporos":
            if zt.startswith("crown"):
                compat[z < 1.42, j] = 0.03
            elif zt.startswith("blad_f"):
                compat[(y > 0.0) | (z < 0.58) | (z > 1.56), j] = 0.04
            elif zt.startswith("blad_b"):
                compat[(y < 0.0) | (z < 0.58) | (z > 1.56), j] = 0.04
            elif zt.startswith("fleg_"):
                compat[(z > 0.62) | (y > 0.06), j] = 0.02
            elif zt == "bleg":
                compat[(z > 0.62) | (y < 0.04), j] = 0.02
            elif zt == "belly":
                compat[(z > 0.68) | (np.sqrt(x * x + y * y) > 0.34), j] = 0.05

        elif species_id == "favo_cesto_ambulante":
            if zt.startswith("leg_"):
                compat[z > 0.66, j] = 0.02
            elif zt.startswith("comb"):
                compat[z < 0.78, j] = 0.03
            elif zt.startswith("rim_") or zt == "eye_f":
                compat[(z < 0.62) | (np.sqrt(x * x + y * y) < 0.44), j] = 0.04
            elif zt == "core":
                compat[z < 0.38, j] = 0.06

        elif species_id == "sino_raiz_invertido":
            if zt.startswith("fleg_"):
                compat[(z > 0.62) | (y > 0.04), j] = 0.02
            elif zt.startswith("bleg_"):
                compat[(z > 0.62) | (y < -0.04), j] = 0.02
            elif zt.startswith("eye_"):
                compat[(y > -0.40) | (z < 0.88) | (z > 1.38), j] = 0.03
            elif zt == "bell_up":
                compat[z < 1.02, j] = 0.04
            elif zt.startswith("urim_"):
                compat[z < 1.08, j] = 0.04
            elif zt.startswith("teeth_"):
                compat[(z > 0.76) | (y > -0.25), j] = 0.04
            elif zt.startswith("rim_"):
                compat[(z < 0.52) | (z > 1.08), j] = 0.04

        elif species_id == "glandula_arco_purificadora":
            if zt.startswith("fleg_"):
                compat[(z > 1.44) | (y > 0.02) | (np.abs(x) < 0.22), j] = 0.02
            elif zt.startswith("bleg"):
                compat[(z > 1.18) | (y < -0.02), j] = 0.02
            elif zt.startswith("gland"):
                compat[z < 1.12, j] = 0.03
            elif zt.startswith("eye_"):
                compat[(y > -0.48) | (z < 1.24) | (z > 1.66) | (np.abs(x) > 0.28), j] = 0.03
            elif zt == "head":
                compat[(y > -0.34) | (z < 1.02) | (np.abs(x) > 0.34), j] = 0.03

        elif species_id == "draga_sanguessuga_raiz":
            if zt.startswith("fleg_"):
                compat[(z > 0.44) | (y > 0.02) | (np.abs(x) < 0.20), j] = 0.02
            elif zt.startswith("bleg_"):
                compat[(z > 0.44) | (y < -0.02) | (np.abs(x) < 0.20), j] = 0.02
            elif zt.startswith("jaw_"):
                compat[y > -0.52, j] = 0.02
            elif zt.startswith("eye_"):
                compat[(y > -0.38) | (z < 0.44), j] = 0.03
            elif zt == "tail":
                compat[y < 0.36, j] = 0.03
            elif zt == "pus":
                compat[z < 0.38, j] = 0.04

        elif species_id == "altar_corola_bicefalo":
            if zt.startswith("rleg_"):
                compat[z > 0.64, j] = 0.02
            elif zt.startswith("cor_"):
                compat[(z < 1.24) | (y > -0.08), j] = 0.02
            elif zt.startswith("shelf_"):
                compat[z < 1.22, j] = 0.04
            elif zt.startswith("sac_"):
                compat[(z < 0.72) | (z > 1.44), j] = 0.04
            elif zt == "trunk":
                compat[(z < 0.56) | (z > 1.50), j] = 0.05

    return compat


def skin_mesh_anatomical(mesh_obj, arm_obj, spec, species_id):
    mesh_obj.parent = arm_obj
    mesh_obj.matrix_parent_inverse = arm_obj.matrix_world.inverted()
    arm_mod = mesh_obj.modifiers.new("Armature", "ARMATURE")
    arm_mod.object = arm_obj
    arm_mod.use_vertex_groups = True

    deform_spec = [s for s in spec if s[4]]
    bone_names = [s[0] for s in deform_spec]
    seg_a = np.array([s[2] for s in deform_spec], dtype=np.float32)
    seg_b = np.array([s[3] for s in deform_spec], dtype=np.float32)
    bone_zones = [s[5] for s in deform_spec]

    n_v = len(mesh_obj.data.vertices)
    pts = np.empty(n_v * 3, dtype=np.float32)
    mesh_obj.data.vertices.foreach_get("co", pts)
    pts = pts.reshape(-1, 3)

    dists = point_to_segments_dist(pts, seg_a, seg_b)
    compat = compute_zone_compatibility(species_id, pts, bone_zones)
    eff_d = dists / np.maximum(0.02, compat)

    sharpness_map = {
        "bexiga_torre_esporos": 0.068,
        "favo_cesto_ambulante": 0.072,
        "sino_raiz_invertido": 0.072,
        "glandula_arco_purificadora": 0.062,
        "draga_sanguessuga_raiz": 0.058,
        "altar_corola_bicefalo": 0.060,
    }
    sharpness = sharpness_map.get(species_id, 0.062)
    min_d = np.min(eff_d, axis=1, keepdims=True)
    sigma = np.maximum(sharpness, min_d * 0.48)
    logits = np.clip(-((eff_d - min_d) / sigma) ** 2, -40.0, 0.0)
    W = np.exp(logits)
    W /= np.maximum(1e-12, W.sum(axis=1, keepdims=True))

    # 3-pass vectorized Laplacian smoothing across mesh edges
    adj = [[] for _ in range(n_v)]
    for e in mesh_obj.data.edges:
        a, b = e.vertices[0], e.vertices[1]
        adj[a].append(b)
        adj[b].append(a)
    n_e = sum(len(x) for x in adj)
    if n_e > 0:
        row_sum = np.array([len(x) for x in adj], dtype=np.float32)
        src = np.empty(n_e, dtype=np.int32)
        dst = np.empty(n_e, dtype=np.int32)
        idx = 0
        for vi, nbrs in enumerate(adj):
            k = len(nbrs)
            if k:
                src[idx:idx + k] = vi
                dst[idx:idx + k] = nbrs
                idx += k
        for _ in range(3):
            acc = np.zeros_like(W)
            np.add.at(acc, src, W[dst])
            has_n = row_sum > 0
            W_nbr = W.copy()
            W_nbr[has_n] = acc[has_n] / row_sum[has_n, None]
            W = 0.55 * W + 0.45 * W_nbr

    # Clamp to top-4 weights/vertex and normalize sum == 1.0
    top_idx = np.argpartition(W, -4, axis=1)[:, -4:]
    top_vals = np.maximum(np.take_along_axis(W, top_idx, axis=1), 0.0)
    s_top = top_vals.sum(axis=1, keepdims=True)
    bad = (s_top[:, 0] < 1e-8)
    if np.any(bad):
        nearest = np.argmin(dists[bad], axis=1)
        top_idx[bad] = 0
        top_vals[bad] = 0.0
        top_idx[bad, 0] = nearest
        top_vals[bad, 0] = 1.0
        s_top[bad, 0] = 1.0
    top_vals /= s_top

    mesh_obj.vertex_groups.clear()
    vgs = [mesh_obj.vertex_groups.new(name=bn) for bn in bone_names]
    for vi in range(n_v):
        for k in range(4):
            w = float(top_vals[vi, k])
            if w > 0.001:
                vgs[int(top_idx[vi, k])].add([vi], w, "REPLACE")

    return n_v, int(bad.sum())


# ---------------------------------------------------------------------------
# Animation Helpers (periodic loops + smooth easing + exact 30 FPS frames)
# ---------------------------------------------------------------------------
def smoothstep(t):
    t = max(0.0, min(1.0, t))
    return t * t * (3.0 - 2.0 * t)


def ease_in_out(t):
    t = max(0.0, min(1.0, t))
    return 0.5 - 0.5 * math.cos(math.pi * t)


def pulse(t, center, width):
    d = abs(t - center) / max(1e-5, width)
    if d >= 1.0:
        return 0.0
    return 0.5 * (1.0 + math.cos(math.pi * d))


def env_attack(t, windup_end=0.32, strike_peak=0.50, recover_end=0.95):
    if t < windup_end:
        return -0.75 * ease_in_out(t / windup_end)
    if t < strike_peak:
        return -0.75 + 1.75 * ease_in_out((t - windup_end) / (strike_peak - windup_end))
    if t < recover_end:
        return 1.0 - ease_in_out((t - strike_peak) / (recover_end - strike_peak))
    return 0.0


def reset_all_pose(pb_map):
    for pb in pb_map.values():
        pb.rotation_mode = "XYZ"
        pb.rotation_euler = (0.0, 0.0, 0.0)
        pb.location = (0.0, 0.0, 0.0)
        pb.scale = (1.0, 1.0, 1.0)


def keyframe_all_bones(pb_map, frame):
    for pb in pb_map.values():
        pb.keyframe_insert(data_path="location", frame=frame)
        pb.keyframe_insert(data_path="rotation_euler", frame=frame)
        pb.keyframe_insert(data_path="scale", frame=frame)


def make_linear_action(action):
    for fc in action.fcurves:
        for kp in fc.keyframe_points:
            kp.interpolation = "LINEAR"


def world_rot_bone(pb, rx_deg=0.0, ry_deg=0.0, rz_deg=0.0):
    if pb is None:
        return
    r_world = Euler((math.radians(rx_deg), math.radians(ry_deg), math.radians(rz_deg)), "XYZ").to_matrix()
    rest3 = pb.bone.matrix_local.to_3x3()
    r_local = rest3.inverted() @ r_world @ rest3
    pb.rotation_mode = "XYZ"
    pb.rotation_euler = r_local.to_euler("XYZ")


def world_loc_bone(pb, dx=0.0, dy=0.0, dz=0.0):
    if pb is None:
        return
    rest3 = pb.bone.matrix_local.to_3x3()
    pb.location = rest3.inverted() @ Vector((dx, dy, dz))


def apply_species_pose(species_id, clip_name, u, pb_map):
    reset_all_pose(pb_map)
    two_pi = 2.0 * math.pi
    wr = lambda n, x=0.0, y=0.0, z=0.0: world_rot_bone(pb_map.get(n), x, y, z)
    wl = lambda n, x=0.0, y=0.0, z=0.0: world_loc_bone(pb_map.get(n), x, y, z)
    ws = lambda n, sx=1.0, sy=1.0, sz=1.0: setattr(pb_map[n], "scale", Vector((sx, sy, sz))) if n in pb_map else None

    # --- 1. BEXIGA TORRE ESPOROS (Spore Bladder Tower Tripod) ---
    if species_id == "bexiga_torre_esporos":
        blads = ("Bladder_F_Top", "Bladder_F_L", "Bladder_F_R", "Bladder_B_Top", "Bladder_B_L", "Bladder_B_R")
        lips = ("CrownLip_F", "CrownLip_B", "CrownLip_L", "CrownLip_R")
        if clip_name == "Spawn":
            e = smoothstep(u)
            puff = pulse(u, 0.72, 0.24)
            wl("Pelvis", 0.0, 0.0, -0.30 * (1 - e))
            ws("Spine1", 0.88 + 0.12 * e + 0.08 * puff, 0.88 + 0.12 * e + 0.08 * puff, 0.82 + 0.18 * e)
            for bn in blads:
                bs = 0.72 + 0.28 * e + 0.18 * puff
                ws(bn, bs, bs, bs)
            wr("CrownLip_F", -18 * puff, 0, 0)
            wr("CrownLip_B", 18 * puff, 0, 0)
        elif clip_name == "Idle":
            b1 = math.sin(two_pi * u)
            b2 = math.sin(two_pi * 2.0 * u)
            wl("Pelvis", 0.0, 0.0, 0.028 * b1)
            wr("Spine1", 3.0 * b1, 2.5 * b1, 0)
            wr("CrownBase", -4.0 * b1, 0, 4.0 * b1)
            for i, bn in enumerate(blads):
                ph = 0.5 - 0.5 * math.cos(two_pi * 2.0 * u + i * 0.9)
                bs = 1.0 + 0.10 * ph
                ws(bn, bs, bs, bs)
            wr("CrownLip_F", -5.0 * b2, 0, 0)
            wr("CrownLip_B", 5.0 * b2, 0, 0)
        elif clip_name == "Walk":
            # Rhythmic tripod gait (front pair alternates vs rear leg!)
            p1 = math.sin(two_pi * u)
            c1 = math.cos(two_pi * u)
            p2 = math.sin(two_pi * 2.0 * u)
            wl("Pelvis", 0.022 * p1, 0.0, 0.052 * abs(p1))
            wr("Pelvis", 6.5 * p1, 5.0 * p1, 4.5 * p1)
            wr("Spine2", -4.0 * p1, -3.5 * p1, 0)
            for side, s in (("L", 1.0), ("R", -1.0)):
                lf = max(0.0, s * c1)
                wr(f"Hip_F_{side}", 26 * s * p1, 0, 0)
                wr(f"Knee_F_{side}", -28 * lf, 0, 0)
                wr(f"Foot_F_{side}", 16 * lf, 0, 0)
            lb = max(0.0, -c1)
            wr("Hip_B", -26 * p1, 0, 0)
            wr("Knee_B", 28 * lb, 0, 0)
            wr("Foot_B", -16 * lb, 0, 0)
            for bn in blads:
                bs = 1.0 + 0.06 * abs(p2)
                ws(bn, bs, bs, bs)
        elif clip_name == "Attack":
            a = env_attack(u, 0.30, 0.50, 0.94)
            snap = pulse(u, 0.50, 0.16)
            wl("Pelvis", 0.0, -0.14 * max(0, a), 0.06 * snap - 0.08 * max(0, -a))
            wr("Spine1", 20 * a, 0, 0)
            wr("CrownBase", 18 * snap, 0, 0)
            wr("CrownLip_F", -28 * snap, 0, 0)
            wr("CrownLip_B", 26 * snap, 0, 0)
            wr("CrownLip_L", 0, 24 * snap, 0)
            wr("CrownLip_R", 0, -24 * snap, 0)
            for bn in blads:
                bs = 1.0 + 0.24 * snap - 0.10 * max(0, -a)
                ws(bn, bs, bs, bs)
        elif clip_name == "Defend":
            g = pulse(u, 0.45, 0.42)
            wl("Pelvis", 0.0, 0.0, -0.22 * g)
            ws("Spine1", 1.0 + 0.08 * g, 1.0 + 0.08 * g, 0.88 + 0.12 * (1 - g))
            for bn in blads:
                ws(bn, 1.0 - 0.14 * g, 1.0 - 0.14 * g, 1.0 - 0.14 * g)
            wr("CrownLip_F", 16 * g, 0, 0)
            wr("CrownLip_B", -16 * g, 0, 0)
        elif clip_name == "CastMagic":
            ch = pulse(u, 0.52, 0.42)
            vib = math.sin(u * 12 * math.pi) * ch
            wl("Pelvis", 0.0, 0.0, 0.10 * ch)
            wr("CrownBase", -12 * ch + 4 * vib, 0, 0)
            wr("CrownLip_F", -34 * ch, 0, 0)
            wr("CrownLip_B", 34 * ch, 0, 0)
            wr("CrownLip_L", 0, 32 * ch, 0)
            wr("CrownLip_R", 0, -32 * ch, 0)
            for bn in blads:
                bs = 1.0 + 0.30 * ch + 0.06 * vib
                ws(bn, bs, bs, bs)
        elif clip_name == "Skill":
            # Spore pressure eruption leap & nozzle burst!
            wind = pulse(u, 0.22, 0.20)
            leap = pulse(u, 0.48, 0.18)
            slam = pulse(u, 0.72, 0.18)
            wl("Pelvis", 0.0, 0.0, -0.20 * wind + 0.40 * leap - 0.16 * slam)
            ws("Spine1", 1.0 + 0.14 * wind + 0.12 * slam, 1.0 + 0.14 * wind + 0.12 * slam, 0.86 + 0.24 * leap)
            for bn in blads:
                bs = 1.0 + 0.36 * wind + 0.24 * slam
                ws(bn, bs, bs, bs)
            wr("CrownLip_F", -42 * (leap + slam), 0, 0)
            wr("CrownLip_B", 42 * (leap + slam), 0, 0)
            wr("CrownLip_L", 0, 38 * slam, 0)
            wr("CrownLip_R", 0, -38 * slam, 0)
        elif clip_name == "Death":
            d = ease_in_out(min(1.0, u / 0.80))
            stagger = pulse(u, 0.20, 0.18)
            wl("Pelvis", 0.0, 0.08 * d, 0.06 * stagger - 0.38 * d)
            wr("Pelvis", 22 * d, 68 * d, 14 * d)
            for bn in blads:
                ws(bn, 1.0 - 0.36 * d, 1.0 - 0.36 * d, 1.0 - 0.36 * d)
            for side, s in (("L", 1.0), ("R", -1.0)):
                wr(f"Hip_F_{side}", 32 * d, 24 * s * d, 0)
            wr("Hip_B", -30 * d, 0, 0)

    # --- 2. FAVO CESTO AMBULANTE (Pentapod Honeycomb Basket) ---
    elif species_id == "favo_cesto_ambulante":
        leg_tags = ("F_L", "F_R", "S_L", "S_R", "B")
        if clip_name == "Spawn":
            e = smoothstep(u)
            pop = pulse(u, 0.72, 0.24)
            wl("Pelvis", 0.0, 0.0, -0.24 * (1 - e))
            ws("HoneycombTop", 1.0 + 0.08 * pop, 1.0 + 0.08 * pop, 0.82 + 0.18 * e + 0.10 * pop)
            ws("EyeGlow_F", 0.8 + 0.2 * e + 0.2 * pop, 0.8 + 0.2 * e + 0.2 * pop, 0.8 + 0.2 * e + 0.2 * pop)
        elif clip_name == "Idle":
            b1 = math.sin(two_pi * u)
            b2 = math.sin(two_pi * 2.0 * u)
            wl("Pelvis", 0.0, 0.0, 0.025 * b1)
            wr("BasketCore", 3.0 * b1, 2.5 * b1, 0)
            cs = 1.0 + 0.06 * (0.5 - 0.5 * math.cos(two_pi * 2.0 * u))
            ws("HoneycombTop", cs, cs, 1.0 + 0.08 * (0.5 - 0.5 * math.cos(two_pi * u)))
            ws("Comb_L", 1.0 + 0.08 * b2, 1.0, 1.0)
            ws("Comb_R", 1.0 - 0.08 * b2, 1.0, 1.0)
            es = 1.0 + 0.12 * (0.5 - 0.5 * math.cos(two_pi * 2.0 * u))
            ws("EyeGlow_F", es, es, es)
        elif clip_name == "Walk":
            p1 = math.sin(two_pi * u)
            c1 = math.cos(two_pi * u)
            p2 = math.sin(two_pi * 2.0 * u)
            wl("Pelvis", 0.028 * p1, 0.0, 0.044 * abs(p1))
            wr("Pelvis", 4.5 * p2, 5.5 * p1, 4.0 * p1)
            wr("BasketCore", -3.0 * p2, -3.5 * p1, 0)
            for i, tag in enumerate(leg_tags):
                ph = two_pi * u + i * (two_pi / 5.0)
                sw = math.sin(ph)
                lift = max(0.0, math.cos(ph))
                wr(f"Hip_{tag}", 22 * sw, 0, 0)
                wr(f"Knee_{tag}", -22 * lift, 0, 0)
                wr(f"Foot_{tag}", 14 * lift, 0, 0)
        elif clip_name == "Attack":
            a = env_attack(u, 0.30, 0.50, 0.94)
            snap = pulse(u, 0.50, 0.16)
            wl("Pelvis", 0.0, -0.18 * max(0, a), 0.08 * snap)
            wr("BasketCore", 18 * a, 0, 0)
            wr("Rim_F", 22 * snap, 0, 0)
            ws("HoneycombTop", 1.0 + 0.12 * snap, 1.0 + 0.12 * snap, 1.0 + 0.16 * snap)
            for tag in ("F_L", "F_R"):
                wr(f"Hip_{tag}", -24 * a, 0, 0)
        elif clip_name == "Defend":
            g = pulse(u, 0.45, 0.42)
            wl("Pelvis", 0.0, 0.0, -0.22 * g)
            ws("BasketCore", 1.0 + 0.08 * g, 1.0 + 0.08 * g, 0.88 + 0.12 * (1 - g))
            for tag in leg_tags:
                wr(f"Hip_{tag}", 14 * g, 0, 0)
        elif clip_name == "CastMagic":
            ch = pulse(u, 0.52, 0.42)
            vib = math.sin(u * 10 * math.pi) * ch
            wl("Pelvis", 0.0, 0.0, 0.08 * ch)
            wr("BasketCore", -8 * ch, 0, 6 * vib)
            ws("HoneycombTop", 1.0 + 0.16 * ch, 1.0 + 0.16 * ch, 1.0 + 0.24 * ch)
            ws("EyeGlow_F", 1.0 + 0.34 * ch, 1.0 + 0.34 * ch, 1.0 + 0.34 * ch)
        elif clip_name == "Skill":
            wind = pulse(u, 0.24, 0.20)
            hop = pulse(u, 0.48, 0.18)
            slam = pulse(u, 0.72, 0.18)
            wl("Pelvis", 0.0, 0.0, -0.18 * wind + 0.42 * hop - 0.18 * slam)
            ws("HoneycombTop", 1.0 + 0.18 * slam, 1.0 + 0.18 * slam, 1.0 + 0.28 * (hop + slam))
            for tag in leg_tags:
                wr(f"Hip_{tag}", 22 * hop - 20 * slam, 0, 0)
        elif clip_name == "Death":
            d = ease_in_out(min(1.0, u / 0.80))
            stagger = pulse(u, 0.22, 0.18)
            wl("Pelvis", 0.0, 0.06 * d, 0.04 * stagger - 0.26 * d)
            wr("Pelvis", 14 * d, 32 * d, 12 * d)
            ws("HoneycombTop", 1.0 - 0.14 * d, 1.0 - 0.14 * d, 1.0 - 0.24 * d)
            for tag in leg_tags:
                wr(f"Hip_{tag}", 24 * d, 0, 0)

    # --- 3. SINO RAIZ INVERTIDO (Elite 2-Tier Bell Canopy) ---
    elif species_id == "sino_raiz_invertido":
        eyes = ("Eye_C", "Eye_L", "Eye_R")
        if clip_name == "Spawn":
            e = smoothstep(u)
            ring = pulse(u, 0.72, 0.24)
            wl("Pelvis", 0.0, 0.0, -0.26 * (1 - e))
            wr("BellUpper", 0, 0, 12 * math.sin(u * 6 * math.pi) * ring)
            for en in eyes:
                es = 0.78 + 0.22 * e + 0.24 * ring
                ws(en, es, es, es)
        elif clip_name == "Idle":
            b1 = math.sin(two_pi * u)
            b2 = math.sin(two_pi * 2.0 * u)
            wl("Pelvis", 0.0, 0.0, 0.028 * b1)
            wr("BellLower", 3.5 * b1, 3.0 * b1, 0)
            wr("BellUpper", -4.5 * b1, -4.0 * b1, 5.0 * b2)
            for i, en in enumerate(eyes):
                es = 1.0 + 0.12 * (0.5 - 0.5 * math.cos(two_pi * 2.0 * u + i * 0.7))
                ws(en, es, es, es)
            wr("Teeth_L", 8.0 * b2, 0, 0)
            wr("Teeth_R", 8.0 * b2, 0, 0)
        elif clip_name == "Walk":
            p1 = math.sin(two_pi * u)
            c1 = math.cos(two_pi * u)
            p2 = math.sin(two_pi * 2.0 * u)
            wl("Pelvis", 0.032 * p1, 0.0, 0.052 * abs(p1))
            wr("Pelvis", 5.0 * p2, 6.0 * p1, 6.0 * p1)
            wr("BellUpper", -4.0 * p2, -7.0 * p1, 0)
            for side, s in (("L", 1.0), ("R", -1.0)):
                lf = max(0.0, s * c1)
                lb = max(0.0, -s * c1)
                wr(f"Hip_F_{side}", 26 * s * p1, 0, 0)
                wr(f"Knee_F_{side}", -26 * lf, 0, 0)
                wr(f"Foot_F_{side}", 16 * lf, 0, 0)
                wr(f"Hip_B_{side}", -26 * s * p1, 0, 0)
                wr(f"Knee_B_{side}", 26 * lb, 0, 0)
                wr(f"Foot_B_{side}", -16 * lb, 0, 0)
        elif clip_name == "Attack":
            a = env_attack(u, 0.30, 0.50, 0.94)
            snap = pulse(u, 0.50, 0.16)
            wl("Pelvis", 0.0, -0.18 * max(0, a), 0.08 * snap)
            wr("BellLower", 18 * a, 0, 0)
            wr("BellUpper", 16 * snap, 0, 0)
            wr("Teeth_L", -26 * snap, 0, 0)
            wr("Teeth_R", -26 * snap, 0, 0)
            for en in eyes:
                ws(en, 1.0 + 0.28 * snap, 1.0 + 0.28 * snap, 1.0 + 0.28 * snap)
        elif clip_name == "Defend":
            g = pulse(u, 0.45, 0.42)
            wl("Pelvis", 0.0, 0.0, -0.24 * g)
            ws("BellLower", 1.0 + 0.08 * g, 1.0 + 0.08 * g, 0.88 + 0.12 * (1 - g))
            wr("Rim_F", 18 * g, 0, 0)
            wr("Rim_B", -18 * g, 0, 0)
            wr("Rim_L", 0, 18 * g, 0)
            wr("Rim_R", 0, -18 * g, 0)
        elif clip_name == "CastMagic":
            # Resonant bell toll vibration!
            ch = pulse(u, 0.52, 0.42)
            vib = math.sin(u * 14 * math.pi) * ch
            wl("Pelvis", 0.0, 0.0, 0.10 * ch)
            wr("BellLower", 8 * vib, 10 * vib, 0)
            wr("BellUpper", -10 * vib, -12 * vib, 0)
            ws("BellUpper", 1.0 + 0.08 * ch, 1.0 + 0.08 * ch, 1.0 + 0.12 * ch)
            for en in eyes:
                ws(en, 1.0 + 0.36 * ch, 1.0 + 0.36 * ch, 1.0 + 0.36 * ch)
        elif clip_name == "Skill":
            wind = pulse(u, 0.24, 0.20)
            leap = pulse(u, 0.48, 0.18)
            slam = pulse(u, 0.72, 0.18)
            wl("Pelvis", 0.0, 0.0, -0.20 * wind + 0.46 * leap - 0.24 * slam)
            wr("BellUpper", -14 * wind + 20 * slam, 12 * math.sin(u * 10 * math.pi) * slam, 0)
            for en in eyes:
                ws(en, 1.0 + 0.42 * slam, 1.0 + 0.42 * slam, 1.0 + 0.42 * slam)
            for side in ("L", "R"):
                wr(f"Hip_F_{side}", 28 * leap - 22 * slam, 0, 0)
                wr(f"Hip_B_{side}", -28 * leap + 22 * slam, 0, 0)
        elif clip_name == "Death":
            d = ease_in_out(min(1.0, u / 0.80))
            stagger = pulse(u, 0.22, 0.20)
            wl("Pelvis", 0.0, 0.08 * d, 0.05 * stagger - 0.34 * d)
            wr("Pelvis", 18 * d, 38 * d, 12 * d)
            wr("BellUpper", 14 * d, -18 * d, 0)
            for en in eyes:
                ws(en, 1.0 - 0.40 * d, 1.0 - 0.40 * d, 1.0 - 0.40 * d)
            for side, s in (("L", 1.0), ("R", -1.0)):
                wr(f"Hip_F_{side}", 26 * d, 20 * s * d, 0)
                wr(f"Hip_B_{side}", -26 * d, -20 * s * d, 0)

    # --- 4. GLANDULA ARCO PURIFICADORA (Elite Arched Dorsal Gland Stalker) ---
    elif species_id == "glandula_arco_purificadora":
        glands = ("GlandArch_F", "GlandArch_M", "GlandArch_B", "GlandRear", "GlandFlank_L", "GlandFlank_R")
        if clip_name == "Spawn":
            e = smoothstep(u)
            rise = pulse(u, 0.72, 0.24)
            wl("Pelvis", 0.0, 0.0, -0.34 * (1 - e))
            wr("Spine1", 22 * (1 - e) - 16 * rise, 0, 0)
            wr("Head", -18 * (1 - e) + 10 * rise, 0, 0)
            for gn in glands:
                gs = 0.82 + 0.18 * e + 0.18 * rise
                ws(gn, gs, gs, gs)
        elif clip_name == "Idle":
            b1 = math.sin(two_pi * u)
            b2 = math.sin(two_pi * 2.0 * u)
            wl("Pelvis", 0.0, 0.0, 0.032 * b1)
            wr("Spine1", 4.5 * b1, 0, 3.0 * b1)
            wr("Spine2", 5.0 * b1, 0, -4.0 * b1)
            wr("Head", -6.0 * b1, 3.0 * b2, 7.0 * b1)
            for i, gn in enumerate(glands):
                gs = 1.0 + 0.09 * (0.5 - 0.5 * math.cos(two_pi * 2.0 * u + i * 0.6))
                ws(gn, gs, gs, gs)
        elif clip_name == "Walk":
            p1 = math.sin(two_pi * u)
            c1 = math.cos(two_pi * u)
            p2 = math.sin(two_pi * 2.0 * u)
            wl("Pelvis", 0.038 * p1, 0.0, 0.068 * abs(p1))
            wr("Pelvis", 7.0 * p2, 6.0 * p1, 6.5 * p1)
            wr("Spine2", -5.5 * p2, -4.5 * p1, -8.0 * p1)
            wr("Head", 5.0 * p2, 0, 6.0 * p1)
            for side, s in (("L", 1.0), ("R", -1.0)):
                lf = max(0.0, s * c1)
                wr(f"UpperLeg_F_{side}", 32 * s * p1, 0, 0)
                wr(f"LowerLeg_F_{side}", -28 * lf, 0, 0)
                wr(f"Foot_F_{side}", 16 * lf, 0, 0)
            lb = max(0.0, -c1)
            wr("Hip_B", -30 * p1, 0, 0)
            wr("Knee_B", 34 * lb, 0, 0)
            wr("Foot_B", -18 * lb, 0, 0)
        elif clip_name == "Attack":
            a = env_attack(u, 0.30, 0.50, 0.94)
            snap = pulse(u, 0.50, 0.16)
            wl("Pelvis", 0.0, -0.20 * max(0, a), 0.10 * max(0, -a) - 0.08 * snap)
            wr("Spine1", -20 * max(0, -a) + 28 * snap, 0, 0)
            wr("Head", -18 * snap, 0, 0)
            wr("UpperLeg_F_R", 42 * max(0, -a) - 62 * snap, 0, 0)
            wr("LowerLeg_F_R", -32 * max(0, -a) + 24 * snap, 0, 0)
            wr("UpperLeg_F_L", -20 * a, 0, 0)
            for gn in glands:
                ws(gn, 1.0 + 0.18 * snap, 1.0 + 0.18 * snap, 1.0 + 0.24 * snap)
        elif clip_name == "Defend":
            g = pulse(u, 0.45, 0.42)
            wl("Pelvis", 0.0, 0.04 * g, -0.24 * g)
            wr("Spine2", 22 * g, 0, 0)
            wr("Head", 20 * g, 0, 0)
            for side, s in (("L", 1.0), ("R", -1.0)):
                wr(f"UpperLeg_F_{side}", -22 * g, 24 * s * g, 0)
                wr(f"LowerLeg_F_{side}", 28 * g, 0, 0)
        elif clip_name == "CastMagic":
            ch = pulse(u, 0.52, 0.42)
            vib = math.sin(u * 12 * math.pi) * ch
            wl("Pelvis", 0.0, 0.0, 0.12 * ch)
            wr("Spine1", -20 * ch, 0, 0)
            wr("Head", -18 * ch + 4 * vib, 0, 0)
            for gn in glands:
                gs = 1.0 + 0.30 * ch + 0.06 * vib
                ws(gn, gs, gs, gs)
            for side in ("L", "R"):
                ws(f"Eye_{side}", 1.0 + 0.38 * ch, 1.0 + 0.38 * ch, 1.0 + 0.38 * ch)
        elif clip_name == "Skill":
            wind = pulse(u, 0.24, 0.20)
            leap = pulse(u, 0.48, 0.18)
            slam = pulse(u, 0.72, 0.18)
            wl("Pelvis", 0.0, -0.14 * slam, -0.24 * wind + 0.46 * leap - 0.26 * slam)
            wr("Spine1", -30 * wind + 34 * slam, 0, 0)
            wr("Head", -20 * leap + 18 * slam, 0, 0)
            for gn in glands:
                ws(gn, 1.0 + 0.34 * (wind + slam), 1.0 + 0.34 * (wind + slam), 1.0 + 0.38 * slam)
            for side in ("L", "R"):
                wr(f"UpperLeg_F_{side}", -56 * wind + 44 * slam, 0, 0)
        elif clip_name == "Death":
            d = ease_in_out(min(1.0, u / 0.80))
            stagger = pulse(u, 0.22, 0.18)
            wl("Pelvis", 0.0, 0.10 * d, 0.06 * stagger - 0.56 * d)
            wr("Pelvis", 24 * d, 72 * d, 14 * d)
            wr("Head", 28 * d, -18 * d, 0)
            for gn in glands:
                ws(gn, 1.0 - 0.28 * d, 1.0 - 0.28 * d, 1.0 - 0.34 * d)

    # --- 5. DRAGA SANGUESSUGA RAIZ (Root Leech Dredger) ---
    elif species_id == "draga_sanguessuga_raiz":
        if clip_name == "Spawn":
            e = smoothstep(u)
            roar = pulse(u, 0.72, 0.24)
            wl("Pelvis", 0.0, 0.0, -0.18 * (1 - e))
            wr("Jaw_Top", -28 * roar, 0, 0)
            wr("Jaw_Bot", 22 * roar, 0, 0)
            wr("Jaw_L", 0, 0, 22 * roar)
            wr("Jaw_R", 0, 0, -22 * roar)
        elif clip_name == "Idle":
            b1 = math.sin(two_pi * u)
            b2 = math.sin(two_pi * 2.0 * u)
            wl("Pelvis", 0.0, 0.0, 0.018 * b1)
            wr("Spine2", 3.0 * b1, 0, 3.0 * b1)
            wr("Jaw_Top", -8.0 * (0.5 - 0.5 * math.cos(two_pi * 2.0 * u)), 0, 0)
            wr("Jaw_Bot", 6.0 * (0.5 - 0.5 * math.cos(two_pi * 2.0 * u)), 0, 0)
            wr("Jaw_L", 0, 0, 7.0 * (0.5 - 0.5 * math.cos(two_pi * 2.0 * u)))
            wr("Jaw_R", 0, 0, -7.0 * (0.5 - 0.5 * math.cos(two_pi * 2.0 * u)))
            wr("Tail1", 4.0 * b2, 0, 12.0 * b1)
            wr("Tail2", 6.0 * b2, 0, 18.0 * b1)
            ps = 1.0 + 0.14 * (0.5 - 0.5 * math.cos(two_pi * 2.0 * u))
            ws("Pustule_F", ps, ps, ps)
            ws("Pustule_B", ps, ps, ps)
        elif clip_name == "Walk":
            p1 = math.sin(two_pi * u)
            c1 = math.cos(two_pi * u)
            p2 = math.sin(two_pi * 2.0 * u)
            wl("Pelvis", 0.032 * p1, 0.0, 0.034 * abs(p1))
            wr("Pelvis", 3.5 * p2, 5.0 * p1, 8.0 * p1)
            wr("Spine2", 0, 0, -10.0 * p1)
            wr("Tail1", 0, 0, -18.0 * p1)
            wr("Tail2", 0, 0, -24.0 * p1)
            for side, s in (("L", 1.0), ("R", -1.0)):
                lf = max(0.0, s * c1)
                lb = max(0.0, -s * c1)
                wr(f"Hip_F_{side}", 26 * s * p1, 0, 0)
                wr(f"Knee_F_{side}", -22 * lf, 0, 0)
                wr(f"Hip_B_{side}", -26 * s * p1, 0, 0)
                wr(f"Knee_B_{side}", 22 * lb, 0, 0)
        elif clip_name == "Attack":
            a = env_attack(u, 0.28, 0.50, 0.94)
            snap = pulse(u, 0.50, 0.16)
            wl("Pelvis", 0.0, -0.22 * max(0, a), 0.06 * snap)
            wr("Jaw_Top", -36 * max(0, -a) + 18 * snap, 0, 0)
            wr("Jaw_Bot", 28 * max(0, -a) - 16 * snap, 0, 0)
            wr("Jaw_L", 0, 0, 28 * max(0, -a) - 18 * snap)
            wr("Jaw_R", 0, 0, -28 * max(0, -a) + 18 * snap)
            for side in ("L", "R"):
                wr(f"Hip_F_{side}", -24 * a, 0, 0)
        elif clip_name == "Defend":
            g = pulse(u, 0.45, 0.42)
            wl("Pelvis", 0.0, 0.04 * g, -0.14 * g)
            wr("Jaw_Top", 18 * g, 0, 0)
            wr("Jaw_Bot", -14 * g, 0, 0)
            wr("Jaw_L", 0, 0, -18 * g)
            wr("Jaw_R", 0, 0, 18 * g)
        elif clip_name == "CastMagic":
            ch = pulse(u, 0.52, 0.42)
            vib = math.sin(u * 12 * math.pi) * ch
            wl("Pelvis", 0.0, 0.0, 0.08 * ch)
            wr("HeadCore", -14 * ch + 3 * vib, 0, 0)
            wr("Jaw_Top", -42 * ch, 0, 0)
            wr("Jaw_Bot", 32 * ch, 0, 0)
            wr("Jaw_L", 0, 0, 32 * ch)
            wr("Jaw_R", 0, 0, -32 * ch)
            ws("Pustule_F", 1.0 + 0.34 * ch, 1.0 + 0.34 * ch, 1.0 + 0.34 * ch)
            ws("Pustule_B", 1.0 + 0.34 * ch, 1.0 + 0.34 * ch, 1.0 + 0.34 * ch)
        elif clip_name == "Skill":
            wind = pulse(u, 0.24, 0.20)
            lunge = pulse(u, 0.52, 0.20)
            wl("Pelvis", 0.0, -0.26 * lunge, -0.12 * wind + 0.22 * lunge)
            wr("Jaw_Top", -46 * lunge, 0, 0)
            wr("Jaw_Bot", 36 * lunge, 0, 0)
            wr("Jaw_L", 0, 0, 36 * lunge)
            wr("Jaw_R", 0, 0, -36 * lunge)
            wr("Tail1", 0, 0, 26 * math.sin(u * 6 * math.pi) * lunge)
        elif clip_name == "Death":
            d = ease_in_out(min(1.0, u / 0.80))
            stagger = pulse(u, 0.22, 0.18)
            wl("Pelvis", 0.0, 0.08 * d, 0.04 * stagger - 0.18 * d)
            wr("Pelvis", 10 * d, 58 * d, 12 * d)
            wr("Jaw_Top", -26 * d, 0, 0)
            wr("Jaw_L", 0, 0, 20 * d)
            wr("Jaw_R", 0, 0, -20 * d)

    # --- 6. ALTAR COROLA BICEFALO (Apex Twin-Corolla Altar) ---
    elif species_id == "altar_corola_bicefalo":
        sacs = [f"Sac_{t}_{s}" for t in ("F", "S", "B") for s in ("L", "R")]
        rlegs = ("F_L", "F_R", "S_L", "S_R", "B_L", "B_R")
        if clip_name == "Spawn":
            e = smoothstep(u)
            bloom = pulse(u, 0.72, 0.24)
            wl("Pelvis", 0.0, 0.0, -0.32 * (1 - e))
            for side, s in (("L", 1.0), ("R", -1.0)):
                wr(f"Neck_{side}", 24 * (1 - e) - 14 * bloom, 0, -16 * s * (1 - e))
                wr(f"PetalTop_{side}", 26 * (1 - e) - 22 * bloom, 0, 0)
                wr(f"JawBot_{side}", -22 * (1 - e) + 22 * bloom, 0, 0)
            for sn in sacs:
                ss = 0.75 + 0.25 * e + 0.20 * bloom
                ws(sn, ss, ss, ss)
        elif clip_name == "Idle":
            b1 = math.sin(two_pi * u)
            b2 = math.sin(two_pi * 2.0 * u)
            wl("Pelvis", 0.0, 0.0, 0.025 * b1)
            wr("Trunk1", 3.0 * b1, 2.5 * b1, 0)
            wr("Trunk2", 3.5 * b1, -2.5 * b1, 4.0 * b1)
            for side, s in (("L", 1.0), ("R", -1.0)):
                ph = math.sin(two_pi * u + (0.0 if s > 0 else 1.4))
                wr(f"Neck_{side}", 6.0 * ph, 4.0 * s * b1, 10.0 * s * ph)
                wr(f"Corolla_{side}", -5.0 * ph, 0, -6.0 * s * b2)
                wr(f"PetalTop_{side}", -8.0 * (0.5 - 0.5 * math.cos(two_pi * 2.0 * u)), 0, 0)
                wr(f"JawBot_{side}", 8.0 * (0.5 - 0.5 * math.cos(two_pi * 2.0 * u)), 0, 0)
            for i, sn in enumerate(sacs):
                ss = 1.0 + 0.14 * (0.5 - 0.5 * math.cos(two_pi * 2.0 * u + i * 0.8))
                ws(sn, ss, ss, ss)
        elif clip_name == "Walk":
            p1 = math.sin(two_pi * u)
            p2 = math.sin(two_pi * 2.0 * u)
            wl("Pelvis", 0.03 * p1, 0.0, 0.048 * abs(p1))
            wr("Pelvis", 4.5 * p2, 5.5 * p1, 5.0 * p1)
            wr("Trunk2", -3.5 * p2, -4.5 * p1, -6.0 * p1)
            for i, tag in enumerate(rlegs):
                ph = two_pi * u + (0.0 if i % 2 == 0 else math.pi)
                sw = math.sin(ph)
                wr(f"RootHip_{tag}", 22 * sw, 0, 0)
                wr(f"RootFoot_{tag}", -14 * max(0.0, math.cos(ph)), 0, 0)
            for side, s in (("L", 1.0), ("R", -1.0)):
                wr(f"Corolla_{side}", 8.0 * p2, 0, 8.0 * s * p1)
        elif clip_name == "Attack":
            a = env_attack(u, 0.30, 0.50, 0.94)
            snap = pulse(u, 0.50, 0.16)
            wl("Pelvis", 0.0, -0.18 * max(0, a), 0.08 * snap)
            wr("Trunk2", 18 * a, 0, 0)
            # Twin jaws lunge & snap alternately!
            wr("Neck_L", -20 * max(0, -a) + 32 * snap, 0, 0)
            wr("PetalTop_L", -34 * max(0, -a) + 12 * snap, 0, 0)
            wr("JawBot_L", 28 * max(0, -a) - 12 * snap, 0, 0)
            wr("Neck_R", -16 * max(0, -a) + 26 * snap, 0, 0)
            wr("PetalTop_R", -28 * max(0, -a) + 12 * snap, 0, 0)
            wr("JawBot_R", 24 * max(0, -a) - 12 * snap, 0, 0)
            for sn in sacs:
                ws(sn, 1.0 + 0.24 * snap, 1.0 + 0.24 * snap, 1.0 + 0.24 * snap)
        elif clip_name == "Defend":
            g = pulse(u, 0.45, 0.42)
            wl("Pelvis", 0.0, 0.0, -0.22 * g)
            for side, s in (("L", 1.0), ("R", -1.0)):
                wr(f"Neck_{side}", 16 * g, 0, -24 * s * g)
                wr(f"PetalTop_{side}", 24 * g, 0, 0)
                wr(f"JawBot_{side}", -22 * g, 0, 0)
                wr(f"CanopyShelf_{side}", 0, 14 * s * g, 0)
        elif clip_name == "CastMagic":
            ch = pulse(u, 0.52, 0.42)
            vib = math.sin(u * 12 * math.pi) * ch
            wl("Pelvis", 0.0, 0.0, 0.10 * ch)
            wr("Trunk2", -14 * ch, 0, 0)
            for side, s in (("L", 1.0), ("R", -1.0)):
                wr(f"Neck_{side}", -24 * ch + 4 * vib, 0, 16 * s * ch)
                wr(f"PetalTop_{side}", -36 * ch, 0, 0)
                wr(f"JawBot_{side}", 32 * ch, 0, 0)
            for sn in sacs:
                ss = 1.0 + 0.36 * ch + 0.06 * vib
                ws(sn, ss, ss, ss)
        elif clip_name == "Skill":
            wind = pulse(u, 0.24, 0.20)
            bloom = pulse(u, 0.52, 0.20)
            slam = pulse(u, 0.76, 0.16)
            wl("Pelvis", 0.0, 0.0, -0.20 * wind + 0.38 * bloom - 0.20 * slam)
            for side, s in (("L", 1.0), ("R", -1.0)):
                wr(f"Neck_{side}", -28 * wind + 32 * bloom, 0, 22 * s * bloom)
                wr(f"PetalTop_{side}", -40 * (bloom + slam), 0, 0)
                wr(f"JawBot_{side}", 36 * (bloom + slam), 0, 0)
            for sn in sacs:
                ws(sn, 1.0 + 0.40 * bloom, 1.0 + 0.40 * bloom, 1.0 + 0.40 * bloom)
            for tag in rlegs:
                wr(f"RootHip_{tag}", 22 * bloom - 18 * slam, 0, 0)
        elif clip_name == "Death":
            d = ease_in_out(min(1.0, u / 0.80))
            stagger = pulse(u, 0.22, 0.18)
            wl("Pelvis", 0.0, 0.08 * d, 0.05 * stagger - 0.34 * d)
            wr("Pelvis", 20 * d, 42 * d, 12 * d)
            for side, s in (("L", 1.0), ("R", -1.0)):
                wr(f"Neck_{side}", 34 * d, 0, 18 * s * d)
                wr(f"PetalTop_{side}", 24 * d, 0, 0)
                wr(f"JawBot_{side}", -20 * d, 0, 0)
            for sn in sacs:
                ws(sn, 1.0 - 0.38 * d, 1.0 - 0.38 * d, 1.0 - 0.38 * d)


# ---------------------------------------------------------------------------
# Author All 8 Actions as NLA Strips + Verify Loop Seams
# ---------------------------------------------------------------------------
def author_all_clips(arm_obj, species_id):
    bpy.context.scene.render.fps = FPS
    arm_obj.animation_data_create()
    pb_map = {pb.name: pb for pb in arm_obj.pose.bones}
    seam_report = {}

    arm_obj.animation_data.use_nla = False
    for tr in list(arm_obj.animation_data.nla_tracks):
        arm_obj.animation_data.nla_tracks.remove(tr)

    created_actions = []
    for clip_name, first_f, last_f, is_loop in CLIPS:
        act = bpy.data.actions.new(name=clip_name)
        arm_obj.animation_data.action = act
        span = max(1, last_f - first_f)
        f0_snap = None
        for f in range(first_f, last_f + 1):
            u = float(f - first_f) / float(span)
            if is_loop and f == last_f:
                u = 0.0
            apply_species_pose(species_id, clip_name, u, pb_map)
            keyframe_all_bones(pb_map, f)
            if is_loop and f == first_f:
                f0_snap = {n: (tuple(pb.location), tuple(pb.rotation_euler), tuple(pb.scale)) for n, pb in pb_map.items()}
            elif is_loop and f == last_f:
                max_delta = 0.0
                for n, pb in pb_map.items():
                    l0, r0, s0 = f0_snap[n]
                    d = max(
                        max(abs(a - b) for a, b in zip(pb.location, l0)),
                        max(abs(a - b) for a, b in zip(pb.rotation_euler, r0)),
                        max(abs(a - b) for a, b in zip(pb.scale, s0)),
                    )
                    if d > max_delta:
                        max_delta = float(d)
                seam_report[clip_name] = max_delta
                assert max_delta <= 1e-5, f"{species_id}/{clip_name}: source seam {max_delta} > 1e-5!"

        make_linear_action(act)
        created_actions.append((clip_name, first_f, last_f, is_loop, act))

    for clip_name, first_f, last_f, is_loop, act in created_actions:
        if not is_loop:
            continue
        arm_obj.animation_data.action = act
        bpy.context.scene.frame_set(first_f)
        bpy.context.view_layer.update()
        m0 = {n: np.array(pb.matrix) for n, pb in pb_map.items()}
        bpy.context.scene.frame_set(last_f)
        bpy.context.view_layer.update()
        md = max(float(np.abs(np.array(pb.matrix) - m0[n]).max()) for n, pb in pb_map.items())
        seam_report[clip_name] = md
        assert md <= 1e-4, f"{species_id}/{clip_name}: evaluated seam {md} > 1e-4!"

    arm_obj.animation_data.action = None
    for clip_name, first_f, last_f, is_loop, act in created_actions:
        track = arm_obj.animation_data.nla_tracks.new()
        track.name = clip_name
        strip = track.strips.new(clip_name, first_f, act)
        strip.action_frame_start = first_f
        strip.action_frame_end = last_f
        strip.frame_start = first_f
        strip.frame_end = last_f
        strip.extrapolation = "NOTHING"
    arm_obj.animation_data.use_nla = True

    reset_all_pose(pb_map)
    bpy.context.scene.frame_set(0)
    bpy.context.view_layer.update()
    return seam_report


# ---------------------------------------------------------------------------
# Export FBX & Hard-Gate Round-Trip Verification
# ---------------------------------------------------------------------------
def export_fbx(arm_obj, mesh_obj, fbx_path):
    os.makedirs(os.path.dirname(fbx_path), exist_ok=True)
    arm_obj.animation_data.action = None
    arm_obj.animation_data.use_nla = True
    for tr in arm_obj.animation_data.nla_tracks:
        tr.mute = False

    bpy.ops.object.select_all(action="DESELECT")
    arm_obj.select_set(True)
    mesh_obj.select_set(True)
    bpy.context.view_layer.objects.active = arm_obj

    bpy.ops.export_scene.fbx(
        filepath=fbx_path,
        use_selection=True,
        object_types={"ARMATURE", "MESH"},
        axis_forward="-Z",
        axis_up="Y",
        apply_scale_options="FBX_SCALE_ALL",
        path_mode="STRIP",
        embed_textures=False,
        mesh_smooth_type="FACE",
        use_mesh_modifiers=False,
        use_armature_deform_only=True,
        add_leaf_bones=False,
        bake_anim=True,
        bake_anim_use_all_bones=True,
        bake_anim_use_nla_strips=True,
        bake_anim_use_all_actions=False,
        bake_anim_force_startend_keying=True,
        bake_anim_step=1.0,
        bake_anim_simplify_factor=0.0,
    )


def verify_fbx_roundtrip(fbx_path, species_id, expected_bones):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    gc.collect()
    bpy.ops.import_scene.fbx(filepath=fbx_path, use_anim=True)

    arms = [o for o in bpy.data.objects if o.type == "ARMATURE"]
    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    assert len(arms) == 1, f"{species_id}: expected 1 armature, got {len(arms)}"
    assert len(meshes) == 1, f"{species_id}: expected 1 mesh, got {len(meshes)}"
    arm, me_obj = arms[0], meshes[0]

    assert len(arm.data.bones) == expected_bones, f"{species_id}: expected {expected_bones} FBX bones, got {len(arm.data.bones)}"
    root_bone = arm.data.bones.get("Root")
    assert root_bone is not None, f"{species_id}: missing Root bone!"

    n_tris = len(me_obj.data.polygons)
    assert TRIS_MIN <= n_tris <= TRIS_MAX, f"{species_id}: tris {n_tris} out of [{TRIS_MIN},{TRIS_MAX}]!"

    co = np.empty(len(me_obj.data.vertices) * 3, dtype=np.float32)
    me_obj.data.vertices.foreach_get("co", co)
    nans = int(np.isnan(co).sum() + np.isinf(co).sum())
    assert nans == 0, f"{species_id}: FBX contains {nans} NaNs/Infs!"

    bm = bmesh.new()
    bm.from_mesh(me_obj.data)
    loose_v = sum(1 for v in bm.verts if len(v.link_faces) == 0)
    bm.free()
    assert loose_v == 0, f"{species_id}: {loose_v} loose vertices in FBX!"

    n_unweighted = sum(1 for v in me_obj.data.vertices if len(v.groups) == 0)
    max_weights = max((len(v.groups) for v in me_obj.data.vertices), default=0)
    assert n_unweighted == 0, f"{species_id}: {n_unweighted} unweighted vertices in FBX!"
    assert max_weights <= 4, f"{species_id}: max weights/vert {max_weights} > 4!"

    take_map = {}
    for act in bpy.data.actions:
        nm = act.name
        tail = nm.split("|")[-1]
        for cn, ff, lf, _ in CLIPS:
            if tail == cn or tail.startswith(cn + "."):
                take_map[cn] = nm
                break

    expected = [c[0] for c in CLIPS]
    missing = [c for c in expected if c not in take_map]
    assert not missing, f"{species_id}: missing FBX actions {missing}; got {[a.name for a in bpy.data.actions]}"

    rt_seams = {}
    frame_ranges = {}
    root_drift = {}
    arm.animation_data_create()
    arm.animation_data.use_nla = False
    pb_map = {pb.name: pb for pb in arm.pose.bones}
    for cn, ff, lf, is_loop in CLIPS:
        act = bpy.data.actions[take_map[cn]]
        f0, f1 = int(round(act.frame_range[0])), int(round(act.frame_range[1]))
        frame_ranges[cn] = [f0, f1]
        if cn == "Walk":
            arm.animation_data.action = act
            bpy.context.scene.frame_set(f0)
            bpy.context.view_layer.update()
            r0 = np.array(pb_map["Root"].matrix.translation)
            max_xy = 0.0
            for f in range(f0, f1 + 1):
                bpy.context.scene.frame_set(f)
                bpy.context.view_layer.update()
                rt = np.array(pb_map["Root"].matrix.translation)
                dxy = float(np.linalg.norm(rt[:2] - r0[:2]))
                if dxy > max_xy:
                    max_xy = dxy
            root_drift["Walk"] = round(max_xy, 6)
            assert max_xy <= 1e-4, f"{species_id}/Walk: root XY drift {max_xy:.6f} > 1e-4!"
        if not is_loop:
            continue
        arm.animation_data.action = act
        bpy.context.scene.frame_set(f0)
        bpy.context.view_layer.update()
        m0 = {n: np.array(pb.matrix) for n, pb in pb_map.items()}
        bpy.context.scene.frame_set(f1)
        bpy.context.view_layer.update()
        md = max(float(np.abs(np.array(pb.matrix) - m0[n]).max()) for n, pb in pb_map.items())
        rt_seams[cn] = md
        assert md <= 0.001, f"{species_id}/{cn}: round-trip seam {md:.6f} > 0.001!"

    size_bytes = os.path.getsize(fbx_path)
    assert size_bytes > 200_000, f"{species_id}: FBX too small ({size_bytes} bytes)"

    return {
        "bones": len(arm.data.bones),
        "tris": n_tris,
        "verts": len(me_obj.data.vertices),
        "nans": nans,
        "loose_verts": loose_v,
        "unweighted": n_unweighted,
        "max_weights": max_weights,
        "fbx_bytes": size_bytes,
        "take_map": take_map,
        "frame_ranges": frame_ranges,
        "rt_seams": rt_seams,
        "walk_root_xy_drift": root_drift.get("Walk", 0.0),
        "bbox_size": [round(float(x), 3) for x in me_obj.dimensions],
    }


# ---------------------------------------------------------------------------
# Cycles CPU QA Contact Sheet & Studio Bust Portrait Renderer
# ---------------------------------------------------------------------------
def setup_qa_scene(mesh_obj, res=QA_TILE_SIZE, samples=6):
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = samples
    scene.cycles.max_bounces = 2
    scene.cycles.diffuse_bounces = 1
    scene.cycles.glossy_bounces = 1
    scene.cycles.use_denoising = False
    scene.render.resolution_x = res
    scene.render.resolution_y = res
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_mode = "RGBA"
    scene.view_settings.view_transform = "Standard"

    world = bpy.data.worlds.new("QAWorld")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs[0].default_value = (0.045, 0.056, 0.068, 1.0)
        bg.inputs[1].default_value = 0.9

    def add_area(name, loc, rot_deg, energy, color, size=1.8):
        ld = bpy.data.lights.new(name, type="AREA")
        ld.energy = energy
        ld.color = color
        ld.size = size
        lo = bpy.data.objects.new(name, ld)
        lo.location = loc
        lo.rotation_euler = Euler([math.radians(a) for a in rot_deg], "XYZ")
        bpy.context.collection.objects.link(lo)

    # Studio jungle-warm key + cool cyan fill + crisp violet-moss rim
    add_area("Key",  (2.4, -2.8, 3.0), (50, 0, 42), 210, (1.0, 0.95, 0.86), 2.0)
    add_area("Fill", (-2.6, -2.0, 1.8), (68, 0, -52), 115, (0.70, 0.92, 0.88), 2.2)
    add_area("Rim",  (0.2, 2.8, 2.5), (-125, 0, 180), 185, (0.86, 0.96, 0.82), 2.0)

    bb = [mesh_obj.matrix_world @ Vector(c) for c in mesh_obj.bound_box]
    mn = Vector((min(v.x for v in bb), min(v.y for v in bb), min(v.z for v in bb)))
    mx = Vector((max(v.x for v in bb), max(v.y for v in bb), max(v.z for v in bb)))
    center = (mn + mx) * 0.5
    radius = max(mx.x - mn.x, mx.y - mn.y, mx.z - mn.z) * 0.5

    cam_d = bpy.data.cameras.new("QACam")
    cam_d.lens = 42.0
    cam = bpy.data.objects.new("QACam", cam_d)
    bpy.context.collection.objects.link(cam)
    dist = max(2.2, radius * 3.15)
    cam.location = center + Vector((dist * 0.62, -dist * 0.78, dist * 0.28))
    cam.rotation_euler = (center - cam.location).normalized().to_track_quat("-Z", "Y").to_euler()
    scene.camera = cam
    return cam, center, dist, mn, mx


def draw_skeleton_overlay(img_path, arm_obj, cam, res=QA_TILE_SIZE):
    from bpy_extras.object_utils import world_to_camera_view
    scene = bpy.context.scene
    im = Image.open(img_path).convert("RGBA")
    ov = Image.new("RGBA", im.size, (0, 0, 0, 0))
    draw = ImageDraw.Draw(ov)

    for pb in arm_obj.pose.bones:
        p0 = world_to_camera_view(scene, cam, arm_obj.matrix_world @ pb.head)
        p1 = world_to_camera_view(scene, cam, arm_obj.matrix_world @ pb.tail)
        x0, y0 = p0.x * res, (1.0 - p0.y) * res
        x1, y1 = p1.x * res, (1.0 - p1.y) * res
        draw.line([(x0, y0), (x1, y1)], fill=(60, 245, 255, 235), width=2)
        r = 3.0
        draw.ellipse([x0 - r, y0 - r, x0 + r, y0 + r], fill=(255, 210, 80, 255), outline=(10, 15, 25, 255))
        draw.ellipse([x1 - 1.8, y1 - 1.8, x1 + 1.8, y1 + 1.8], fill=(255, 110, 140, 235))

    out = Image.alpha_composite(im, ov).convert("RGB")
    out.save(img_path)


def render_studio_portrait(species_id, arm_obj, mesh_obj, cam):
    os.makedirs(PORTRAITS_OUT, exist_ok=True)
    scene = bpy.context.scene
    arm_obj.animation_data.use_nla = False
    arm_obj.animation_data.action = None
    reset_all_pose({pb.name: pb for pb in arm_obj.pose.bones})
    bpy.context.scene.frame_set(0)
    bpy.context.view_layer.update()

    # Bust framing tuned per creature silhouette (focus on eyes/crown/corollas/maw)
    focus_map = {
        "bexiga_torre_esporos":       (Vector((0.0, -0.06, 1.16)), Vector((0.88, -2.38, 1.38)), 44.0),
        "favo_cesto_ambulante":       (Vector((0.0, -0.10, 0.78)), Vector((1.12, -2.56, 1.54)), 40.0),
        "sino_raiz_invertido":        (Vector((0.0, -0.16, 1.10)), Vector((1.06, -2.58, 1.36)), 42.0),
        "glandula_arco_purificadora": (Vector((0.0, -0.26, 1.38)), Vector((0.84, -2.26, 1.58)), 46.0),
        "draga_sanguessuga_raiz":     (Vector((0.0, -0.46, 0.42)), Vector((0.76, -2.14, 0.76)), 44.0),
        "altar_corola_bicefalo":      (Vector((0.0, -0.14, 1.38)), Vector((0.88, -2.36, 1.62)), 44.0),
    }
    tgt, loc, lens = focus_map[species_id]
    cam.data.lens = lens
    cam.location = loc
    cam.rotation_euler = (tgt - cam.location).normalized().to_track_quat("-Z", "Y").to_euler()

    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = 16
    scene.cycles.use_denoising = False
    scene.render.resolution_x = PORTRAIT_SIZE
    scene.render.resolution_y = PORTRAIT_SIZE
    scene.render.film_transparent = True
    scene.render.image_settings.color_mode = "RGBA"
    out_p = os.path.join(PORTRAITS_OUT, f"pm_{species_id}.png")
    scene.render.filepath = out_p
    bpy.ops.render.render(write_still=True)
    scene.render.film_transparent = False
    print(f"  [PORTRAIT] Saved {out_p} ({PORTRAIT_SIZE}x{PORTRAIT_SIZE} Cycles CPU)", flush=True)
    return out_p


def render_species_qa_row(species_id, arm_obj, mesh_obj, do_portrait=True):
    os.makedirs(QA_TILES_DIR, exist_ok=True)
    cam, center, dist, mn, mx = setup_qa_scene(mesh_obj, res=QA_TILE_SIZE, samples=6)
    pb_map = {pb.name: pb for pb in arm_obj.pose.bones}
    arm_obj.animation_data.use_nla = False

    if do_portrait:
        render_studio_portrait(species_id, arm_obj, mesh_obj, cam)

    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = 6
    scene.cycles.use_denoising = False
    scene.render.resolution_x = QA_TILE_SIZE
    scene.render.resolution_y = QA_TILE_SIZE
    cam.data.lens = 42.0
    scene.render.film_transparent = False

    # 8 QA columns: X-Ray Skeleton + Idle + Walk + Attack + Defend + CastMagic + Skill + Death
    poses = [
        ("Skeleton",  None,        0),
        ("Idle",      "Idle",      22),
        ("Walk",      "Walk",      12),
        ("Attack",    "Attack",    16),
        ("Defend",    "Defend",    16),
        ("CastMagic", "CastMagic", 24),
        ("Skill",     "Skill",     28),
        ("Death",     "Death",     44),
    ]
    tile_paths = []
    for label, clip_name, frame in poses:
        if clip_name is None:
            arm_obj.animation_data.action = None
            reset_all_pose(pb_map)
            bpy.context.scene.frame_set(0)
        else:
            arm_obj.animation_data.action = bpy.data.actions[clip_name]
            bpy.context.scene.frame_set(frame)
        bpy.context.view_layer.update()

        cam.location = center + Vector((dist * 0.62, -dist * 0.78, dist * 0.28))
        cam.rotation_euler = (center - cam.location).normalized().to_track_quat("-Z", "Y").to_euler()

        tp = os.path.join(QA_TILES_DIR, f"{species_id}_{label}.png")
        scene.render.filepath = tp
        bpy.ops.render.render(write_still=True)

        if label == "Skeleton":
            draw_skeleton_overlay(tp, arm_obj, cam, res=QA_TILE_SIZE)
        tile_paths.append((label, tp))

    arm_obj.animation_data.action = None
    arm_obj.animation_data.use_nla = True
    return tile_paths


def assemble_qa_sheet(all_rows):
    cols = ["Skeleton X-Ray", "Idle", "Walk (mid)", "Attack (impact)", "Defend", "CastMagic", "Skill (peak)", "Death (hold)"]
    tw, th = QA_TILE_SIZE, QA_TILE_SIZE
    pad_l = 236
    pad_t = 52
    W = pad_l + len(cols) * tw
    H = pad_t + len(all_rows) * th
    sheet = Image.new("RGB", (W, H), (14, 18, 26))
    draw = ImageDraw.Draw(sheet)

    try:
        font_hdr = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 18)
        font_lbl = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 13)
        font_sub = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf", 12)
    except Exception:
        font_hdr = ImageFont.load_default()
        font_lbl = font_hdr
        font_sub = font_hdr

    for ci, cname in enumerate(cols):
        x = pad_l + ci * tw + tw // 2
        draw.text((x, 26), cname, fill=(140, 235, 195), font=font_hdr, anchor="mm")

    for ri, (sid, stats, em_mode, tile_paths) in enumerate(all_rows):
        y0 = pad_t + ri * th
        draw.rectangle([0, y0, pad_l - 2, y0 + th - 2], fill=(20, 26, 36))
        draw.text((10, y0 + 68), f"pm_{sid}", fill=(245, 248, 255), font=font_lbl)
        draw.text((10, y0 + 96), f"Bones: {stats['bones']}", fill=(150, 225, 255), font=font_sub)
        draw.text((10, y0 + 116), f"Tris: {stats['tris']} ({stats['verts']}v)", fill=(150, 225, 255), font=font_sub)
        draw.text((10, y0 + 136), f"FBX: {stats['fbx_bytes'] / 1e6:.2f} MB", fill=(160, 255, 190), font=font_sub)
        max_s = max(stats["rt_seams"].values())
        draw.text((10, y0 + 156), f"Seam max: {max_s:.6f}", fill=(160, 255, 190), font=font_sub)
        draw.text((10, y0 + 176), f"Walk drift: {stats['walk_root_xy_drift']:.5f}", fill=(160, 255, 190), font=font_sub)
        draw.text((10, y0 + 196), f"Emissive: {em_mode}", fill=(255, 210, 140), font=font_sub)
        draw.text((10, y0 + 216), f"MaxW/v: {stats['max_weights']} Loose: {stats['loose_verts']}", fill=(160, 255, 190), font=font_sub)

        for ci, (_, tp) in enumerate(tile_paths):
            tile = Image.open(tp).convert("RGB")
            sheet.paste(tile, (pad_l + ci * tw, y0))
            draw.rectangle([pad_l + ci * tw, y0, pad_l + (ci + 1) * tw - 1, y0 + th - 1], outline=(40, 58, 52))

    os.makedirs(os.path.dirname(QA_OUT), exist_ok=True)
    sheet.save(QA_OUT)
    print(f"[QA] Saved contact sheet -> {QA_OUT} ({W}x{H})", flush=True)


# ---------------------------------------------------------------------------
# Main Driver
# ---------------------------------------------------------------------------
def main():
    argv = sys.argv
    argv = argv[argv.index("--") + 1:] if "--" in argv else []
    parser = argparse.ArgumentParser()
    parser.add_argument("--use-cache", action="store_true")
    parser.add_argument("--only", type=str, default=None)
    parser.add_argument("--skip-qa", action="store_true")
    parser.add_argument("--skip-portraits", action="store_true")
    args = parser.parse_args(argv)

    os.makedirs(MODELS_OUT, exist_ok=True)
    os.makedirs(TEXTURES_OUT, exist_ok=True)
    os.makedirs(PORTRAITS_OUT, exist_ok=True)

    target_species = [s for s in SPECIES_LIST if (not args.only or s[0] == args.only)]
    exclude_metas = []
    for sid, _, _, _ in target_species:
        exclude_metas.append(os.path.join(MODELS_OUT, f"pm_{sid}.fbx.meta"))
        for suf in ("albedo", "normal", "roughness", "emissive"):
            exclude_metas.append(os.path.join(TEXTURES_OUT, f"tex_pm_{sid}_{suf}.png.meta"))
    used_guids = collect_existing_guids(exclude_metas)

    summary = []
    qa_rows = []
    for sid, zid, exp_bones, em_mode in target_species:
        t0 = time.time()
        print(f"\n========== BUILDING pm_{sid} ({zid}, {exp_bones} bones, em={em_mode}) ==========", flush=True)
        mesh_obj = load_clean_mesh(sid, zid, use_cache=args.use_cache)
        albedo_p, normal_p, rough_p, em_p = build_textures_for_species(sid, zid, em_mode, mesh_obj)
        wire_pbr_material(mesh_obj, sid, albedo_p, normal_p, rough_p, em_p)

        arm_obj, spec = build_armature(sid, exp_bones)
        n_v, n_bad = skin_mesh_anatomical(mesh_obj, arm_obj, spec, sid)
        print(f"  [SKIN] verts={n_v} bones={len(spec)} bad_unweighted={n_bad}", flush=True)

        src_seams = author_all_clips(arm_obj, sid)
        print(f"  [ANIM] source loop seams={src_seams}", flush=True)

        if not args.skip_qa:
            tiles = render_species_qa_row(sid, arm_obj, mesh_obj, do_portrait=(not args.skip_portraits))
        else:
            tiles = []
            if not args.skip_portraits:
                cam, _, _, _, _ = setup_qa_scene(mesh_obj, res=PORTRAIT_SIZE, samples=16)
                render_studio_portrait(sid, arm_obj, mesh_obj, cam)

        fbx_path = os.path.join(MODELS_OUT, f"pm_{sid}.fbx")
        export_fbx(arm_obj, mesh_obj, fbx_path)
        stats = verify_fbx_roundtrip(fbx_path, sid, exp_bones)
        print(f"  [VERIFY] {json.dumps(stats)}", flush=True)

        fbx_guid = deterministic_guid(f"model:pm_{sid}.fbx", used_guids)
        write_fbx_meta(fbx_path + ".meta", fbx_guid, sid, stats["take_map"])

        tex_guids = {}
        for suf, is_nrm, is_srgb in [
            ("albedo",    False, True),
            ("normal",    True,  False),
            ("roughness", False, False),
            ("emissive",  False, True),
        ]:
            mp = os.path.join(TEXTURES_OUT, f"tex_pm_{sid}_{suf}.png.meta")
            tg = deterministic_guid(f"tex:tex_pm_{sid}_{suf}.png", used_guids)
            write_texture_meta(mp, tg, is_normal=is_nrm, is_srgb=is_srgb)
            tex_guids[suf] = tg

        stats["fbx_guid"] = fbx_guid
        stats["tex_guids"] = tex_guids
        stats["emissive_mode"] = em_mode

        dt = time.time() - t0
        print(f"  [DONE] pm_{sid} in {dt:.1f}s guid={fbx_guid}", flush=True)
        summary.append((sid, stats))
        if tiles:
            qa_rows.append((sid, stats, em_mode, tiles))

        bpy.ops.wm.read_factory_settings(use_empty=True)
        gc.collect()

    if qa_rows:
        assemble_qa_sheet(qa_rows)

    summary_path = os.path.join(CACHE_DIR, "f59_rig_f6_summary.json")
    with open(summary_path, "w", encoding="utf-8") as f:
        json.dump({sid: st for sid, st in summary}, f, indent=2)

    print("\n========== SUMMARY ==========", flush=True)
    for sid, st in summary:
        print(
            f"pm_{sid}: bones={st['bones']} tris={st['tris']} verts={st['verts']} "
            f"fbx={st['fbx_bytes']/1e6:.2f}MB seams={st['rt_seams']} drift={st['walk_root_xy_drift']} "
            f"nans={st['nans']} loose={st['loose_verts']} maxW={st['max_weights']} "
            f"em={st['emissive_mode']} fbx_guid={st['fbx_guid']}",
            flush=True,
        )


if __name__ == "__main__":
    main()
