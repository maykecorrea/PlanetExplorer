"""
Map 3 Wave-2 Rig & 8-Clip Animation Pipeline — Batch B (Ferrum-IX)
Species:
  1. pm_colosso_tumoral    (zip 9  GLB, Elite,  Grounded, 29 bones, extracted rose/violet spore emissive)
  2. pm_espreitador_dorsal (zip 10 GLB, Normal, Grounded, 28 bones, extracted cyan-teal maw emissive)
  3. pm_aracno_osseo       (zip 12 GLB, Elite,  Grounded, 32 bones, extracted crimson fissure/eye emissive)
  4. pm_cao_fauce_areia    (zip 13 GLB, Normal, Grounded, 28 bones, extracted warm crimson/amber maw emissive)

Usage (Blender 4.0.2):
  blender --background --python Game/BlenderSource/Scripts/m34b_rig_batch_b.py -- [--use-cache] [--only <id>] [--skip-qa] [--skip-portraits]
"""
import sys
sys.path.append("/usr/lib/python3/dist-packages")

import os
import re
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
# Paths
# ---------------------------------------------------------------------------
REPO_ROOT = "/home/antigravity/maykecorrea/PlanetExplorer"
SCRATCH_ROOT = "/home/antigravity/.gemini/jetski/brain/v1/default/jetski_remote_agents_3p_devbox/983b108c-e908-451b-a069-fa2ba65ec636"
EXTRACTED_DIR = "/tmp/m34b_drive/extracted"
CACHE_DIR = os.path.join(SCRATCH_ROOT, "scratch/m34b_rig_b_cache")
PORTRAITS_DIR = os.path.join(SCRATCH_ROOT, "scratch/m34b_monsters/raw_portraits")
QA_OUT = os.path.join(SCRATCH_ROOT, "m34b_rig_b_qa.png")
QA_TILES_DIR = os.path.join(CACHE_DIR, "qa_tiles")

MODELS_OUT = os.path.join(REPO_ROOT, "Game/Assets/Resources/Models/PlanetaryMonsters")
TEXTURES_OUT = os.path.join(REPO_ROOT, "Game/Assets/Resources/Textures/PlanetaryMonsters")
SPACE_FBX_META = os.path.join(REPO_ROOT, "Game/Assets/Resources/Models/SpaceMonsters/sm_alien_fish.fbx.meta")
SPACE_TEX_META_ALBEDO = os.path.join(REPO_ROOT, "Game/Assets/Resources/Textures/SpaceMonsters/tex_sm_alien_fish_albedo.png.meta")
SPACE_TEX_META_NORMAL = os.path.join(REPO_ROOT, "Game/Assets/Resources/Textures/SpaceMonsters/tex_sm_alien_fish_normal.png.meta")

FPS = 30
TARGET_TRIS = 17900
TEX_SIZE = 1024
PORTRAIT_SIZE = 512
GUID_PREFIX = "pm_m34b_b:"

# Exact 8 clips required by PlanetaryMonsterAnimRules & PlanetaryMonsterAnimationDriver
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

# (short_id, zip_id, expected_bones)
SPECIES_LIST = [
    ("colosso_tumoral",    9,  29),
    ("espreitador_dorsal", 10, 28),
    ("aracno_osseo",       12, 32),
    ("cao_fauce_areia",    13, 28),
]


# ---------------------------------------------------------------------------
# GUID & .meta Utilities (zero collisions against Game/Assets/**/*.meta)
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
        h = hashlib.sha256(f"pm_clip_id:{GUID_PREFIX}{seed}:{i}".encode("utf-8")).digest()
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
# Texture Extraction, Normal Renormalization & 3D-UV Selective Emissive Baking
# ---------------------------------------------------------------------------
def rasterize_3d_mask_to_uv(mesh_obj, size, mask_fn, blur_r=2.4):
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
    if blur_r > 0:
        out_img = out_img.filter(ImageFilter.GaussianBlur(radius=blur_r))
    return np.asarray(out_img, dtype=np.float32) / 255.0


def build_textures_for_species(species_id, mesh_obj):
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

    # 4. Selective 3D-UV Emissive (1024x1024 RGB sRGB — mostly black!)
    em_path = os.path.join(TEXTURES_OUT, f"tex_pm_{species_id}_emissive.png")
    alb = np.asarray(albedo_img, dtype=np.float32) / 255.0
    r, g, b = alb[:, :, 0], alb[:, :, 1], alb[:, :, 2]
    lum = 0.299 * r + 0.587 * g + 0.114 * b
    em = np.zeros_like(alb)

    if species_id == "colosso_tumoral":
        # Faint rose/violet spore glow on bulbous tumor crest (-X shoulder top) + recessed skull eyes
        def tumor_zone(co):
            d_main = np.linalg.norm((co - np.array([-0.30, -0.02, 1.66])) / np.array([0.28, 0.34, 0.28]), axis=1)
            d_sec = np.linalg.norm((co - np.array([0.24, 0.04, 1.56])) / np.array([0.18, 0.22, 0.18]), axis=1)
            return np.clip(1.0 - np.minimum(d_main, d_sec), 0.0, 1.0)

        def eye_zone(co):
            d = np.linalg.norm((co - np.array([0.0, -0.44, 1.38])) / np.array([0.16, 0.12, 0.11]), axis=1)
            return np.clip(1.0 - d, 0.0, 1.0)

        m_tum = rasterize_3d_mask_to_uv(mesh_obj, TEX_SIZE, tumor_zone, blur_r=2.5)
        m_eye = rasterize_3d_mask_to_uv(mesh_obj, TEX_SIZE, eye_zone, blur_r=2.0)

        # Rose-violet tumor pustule cores (warm reddish/pinkish hue vs pale grey bone!)
        pink_sig = np.clip((r - g * 0.85 - 0.04) / 0.16, 0.0, 1.0) * m_tum
        spore_peak = np.clip((lum - 0.56) / 0.28, 0.0, 1.0) * pink_sig
        eye_sig = np.clip((0.36 - lum) / 0.24, 0.0, 1.0) * (m_eye > 0.22)

        em += (pink_sig * 0.42 + spore_peak * 0.58)[:, :, None] * np.array([0.96, 0.38, 0.72])
        em += eye_sig[:, :, None] * np.array([0.85, 0.32, 0.96]) * 0.78

    elif species_id == "espreitador_dorsal":
        # Cyan-teal inner circular maw glow + faint pale spectral crest tips
        def maw_zone(co):
            d = np.linalg.norm((co - np.array([0.0, -0.68, 1.28])) / np.array([0.22, 0.22, 0.28]), axis=1)
            return np.clip(1.0 - d, 0.0, 1.0)

        def ridge_zone(co):
            in_r = (np.abs(co[:, 0]) < 0.10) & (co[:, 2] > 1.62) & (co[:, 1] > -0.55) & (co[:, 1] < 0.45)
            return in_r.astype(np.float32)

        m_maw = rasterize_3d_mask_to_uv(mesh_obj, TEX_SIZE, maw_zone, blur_r=2.2)
        m_rid = rasterize_3d_mask_to_uv(mesh_obj, TEX_SIZE, ridge_zone, blur_r=2.0)

        # Teal/cyan inner maw lips & throat interior
        teal_sig = np.clip(((g + b) * 0.5 - r - 0.02) / 0.14, 0.0, 1.0) * m_maw
        deep_maw = np.clip((0.40 - lum) / 0.28, 0.0, 1.0) * (m_maw > 0.32)
        crest_sig = np.clip((lum - 0.68) / 0.22, 0.0, 1.0) * m_rid * 0.22

        em += np.maximum(teal_sig, deep_maw * 0.65)[:, :, None] * np.array([0.14, 0.95, 0.92]) * 0.95
        em += crest_sig[:, :, None] * np.array([0.48, 0.88, 0.96])

    elif species_id == "aracno_osseo":
        # Crimson cracked-bone fissures across the orb + glowing eye cluster cavity
        def sphere_zone(co):
            return (co[:, 2] > 0.72).astype(np.float32)

        def eye_zone(co):
            d = np.linalg.norm((co - np.array([0.0, -0.68, 1.24])) / np.array([0.28, 0.20, 0.22]), axis=1)
            return np.clip(1.0 - d, 0.0, 1.0)

        m_sph = rasterize_3d_mask_to_uv(mesh_obj, TEX_SIZE, sphere_zone, blur_r=1.5)
        m_eye = rasterize_3d_mask_to_uv(mesh_obj, TEX_SIZE, eye_zone, blur_r=2.0)

        # Dark crimson fissure tissue between pale bone plates
        red_dom = r - np.maximum(g, b) * 0.88
        fissure_sig = np.clip((red_dom - 0.06) / 0.14, 0.0, 1.0) * np.clip((0.52 - lum) / 0.28, 0.0, 1.0) * m_sph
        eye_sig = np.clip((0.30 - lum) / 0.22, 0.0, 1.0) * (m_eye > 0.26)

        em += fissure_sig[:, :, None] * np.array([0.98, 0.14, 0.18]) * 0.92
        em += eye_sig[:, :, None] * np.array([1.0, 0.22, 0.16]) * 0.98

    elif species_id == "cao_fauce_areia":
        # Warm crimson/amber inner lamprey maw core & fleshy petal lining
        def maw_zone(co):
            d = np.linalg.norm((co - np.array([0.0, -0.72, 0.59])) / np.array([0.26, 0.28, 0.26]), axis=1)
            return np.clip(1.0 - d, 0.0, 1.0)

        def core_zone(co):
            d = np.linalg.norm((co - np.array([0.0, -0.64, 0.59])) / np.array([0.14, 0.18, 0.14]), axis=1)
            return np.clip(1.0 - d, 0.0, 1.0)

        m_maw = rasterize_3d_mask_to_uv(mesh_obj, TEX_SIZE, maw_zone, blur_r=2.4)
        m_core = rasterize_3d_mask_to_uv(mesh_obj, TEX_SIZE, core_zone, blur_r=2.0)

        flesh_sig = np.clip((r - g * 0.88 - 0.06) / 0.14, 0.0, 1.0) * m_maw
        core_sig = np.clip((0.42 - lum) / 0.28, 0.0, 1.0) * (m_core > 0.25)

        em += flesh_sig[:, :, None] * np.array([0.98, 0.28, 0.12]) * 0.72
        em += core_sig[:, :, None] * np.array([1.0, 0.56, 0.16]) * 0.95

    em = np.clip(em, 0.0, 1.0)
    nz_pct = float((em.max(axis=2) > 0.05).mean() * 100.0)
    print(f"  [EMISSIVE] pm_{species_id}: active_glow_pixels={nz_pct:.2f}%")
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
    bsdf.inputs["Emission Strength"].default_value = 1.65


# ---------------------------------------------------------------------------
# Mesh Loading, Weld-Before-Decimate & Cleanup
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
    glb = os.path.join(EXTRACTED_DIR, str(zip_id), "base_basic_pbr.glb")
    bpy.ops.import_scene.gltf(filepath=glb)
    obj = [o for o in bpy.data.objects if o.type == "MESH"][0]
    bpy.context.view_layer.objects.active = obj
    obj.select_set(True)
    bpy.ops.object.parent_clear(type="CLEAR_KEEP_TRANSFORM")
    for o in list(bpy.data.objects):
        if o != obj:
            bpy.data.objects.remove(o, do_unlink=True)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

    # Extract raw packed textures to cache
    os.makedirs(CACHE_DIR, exist_ok=True)
    for im in bpy.data.images:
        if im.packed_file:
            nm = im.name.lower()
            im.filepath_raw = os.path.join(CACHE_DIR, f"{species_id}_{nm}.png")
            im.file_format = "PNG"
            im.save()

    # Weld BEFORE decimate to eliminate UV-seam cracks during collapse
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.mesh.remove_doubles(threshold=1e-5)
    bpy.ops.object.mode_set(mode="OBJECT")

    orig_tris = len(obj.data.polygons)
    mod = obj.modifiers.new("Decimate", "DECIMATE")
    mod.decimate_type = "COLLAPSE"
    mod.ratio = float(TARGET_TRIS) / max(1, orig_tris)
    mod.use_collapse_triangulate = True
    bpy.ops.object.modifier_apply(modifier=mod.name)

    # Strip loose unused vertices & weld exact duplicates
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bm.verts.ensure_lookup_table()
    loose_v = [v for v in bm.verts if len(v.link_faces) == 0]
    if loose_v:
        bmesh.ops.delete(bm, geom=loose_v, context="VERTS")
    bm.to_mesh(obj.data)
    bm.free()

    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.mesh.remove_doubles(threshold=1e-5)
    bpy.ops.object.mode_set(mode="OBJECT")

    # Re-ground min Z to 0.0 and sanitize NaN/Inf
    co = np.empty(len(obj.data.vertices) * 3, dtype=np.float32)
    obj.data.vertices.foreach_get("co", co)
    co = co.reshape(-1, 3)
    if not np.isfinite(co).all():
        co = np.nan_to_num(co, nan=0.0, posinf=0.0, neginf=0.0)
    min_z = float(co[:, 2].min())
    co[:, 2] -= min_z
    obj.data.vertices.foreach_set("co", co.ravel())
    obj.data.update()

    obj.name = f"pm_{species_id}_Mesh"
    obj.data.name = f"pm_{species_id}_MeshData"
    bpy.ops.object.shade_smooth()
    bpy.ops.wm.save_as_mainfile(filepath=clean_blend)
    return obj


# ---------------------------------------------------------------------------
# Skeleton Specs (derived from actual decimated mesh measurements)
# Tuple: (name, parent, head_xyz, tail_xyz, use_deform, zone_tag)
# ---------------------------------------------------------------------------
def get_skeleton_spec(species_id):
    # 1. pm_colosso_tumoral — 29 bones (asymmetric hulking brute)
    if species_id == "colosso_tumoral":
        bones = [
            ("Root",         None,          (0.0,   0.0,   0.0),  (0.0,   0.0,   0.25), False, "root"),
            ("Pelvis",       "Root",        (0.0,   0.28,  0.90), (0.0,   0.16,  1.08), True,  "core"),
            ("Spine1",       "Pelvis",      (0.0,   0.16,  1.08), (0.0,   0.04,  1.28), True,  "core"),
            ("Spine2",       "Spine1",      (0.0,   0.04,  1.28), (0.0,  -0.06,  1.48), True,  "core"),
            ("Neck",         "Spine2",      (0.0,  -0.08,  1.44), (0.0,  -0.26,  1.46), True,  "head"),
            ("Head",         "Neck",        (0.0,  -0.26,  1.46), (0.0,  -0.46,  1.38), True,  "head"),
            ("Jaw",          "Head",        (0.0,  -0.28,  1.32), (0.0,  -0.44,  1.20), True,  "jaw"),
            # Tumorous pulsing crest (dominant on Right / -X shoulder)
            ("TumorBase_R",  "Spine2",      (-0.18, 0.02,  1.46), (-0.30, -0.02, 1.64), True,  "tumor_R"),
            ("TumorCrest_R", "TumorBase_R", (-0.30,-0.02,  1.64), (-0.36, -0.08, 1.86), True,  "tumor_R"),
            ("TumorSpore_F", "TumorCrest_R",(-0.34,-0.14,  1.62), (-0.48, -0.28, 1.72), True,  "tumor_R"),
            ("TumorSpore_B", "TumorCrest_R",(-0.30, 0.14,  1.62), (-0.44,  0.24, 1.76), True,  "tumor_R"),
            ("TumorCrest_L", "Spine2",      (0.18,  0.08,  1.48), (0.28,   0.04, 1.68), True,  "tumor_L"),
            ("DorsalSpike",  "Spine1",      (0.0,   0.22,  1.32), (0.0,    0.34, 1.52), True,  "dorsal"),
            # Huge sweeping LEFT club arm (+X, reaches floor at (0.04,-0.56,0.05))
            ("Clavicle_L",   "Spine2",      (0.14,  0.04,  1.40), (0.34,  -0.06, 1.38), True,  "arm_L"),
            ("UpperArm_L",   "Clavicle_L",  (0.34, -0.06,  1.38), (0.42,  -0.22, 0.94), True,  "arm_L"),
            ("Forearm_L",    "UpperArm_L",  (0.42, -0.22,  0.94), (0.20,  -0.46, 0.50), True,  "arm_L"),
            ("Hand_L",       "Forearm_L",   (0.20, -0.46,  0.50), (0.04,  -0.56, 0.05), True,  "hand_L"),
            # Shorter RIGHT arm (-X, stocky brute arm)
            ("Clavicle_R",   "Spine2",      (-0.14, 0.04,  1.40), (-0.30,  0.00, 1.36), True,  "arm_R"),
            ("UpperArm_R",   "Clavicle_R",  (-0.30, 0.00,  1.36), (-0.36, -0.06, 1.12), True,  "arm_R"),
            ("Forearm_R",    "UpperArm_R",  (-0.36,-0.06,  1.12), (-0.38, -0.10, 0.92), True,  "arm_R"),
            ("Hand_R",       "Forearm_R",   (-0.38,-0.10,  0.92), (-0.38, -0.14, 0.78), True,  "arm_R"),
        ]
        for side, s in [("L", 1.0), ("R", -1.0)]:
            bones += [
                (f"Hip_{side}",   "Pelvis",        (0.28*s, 0.24, 0.90), (0.37*s, 0.29, 0.60), True, f"leg_{side}"),
                (f"Knee_{side}",  f"Hip_{side}",   (0.37*s, 0.29, 0.60), (0.43*s, 0.42, 0.30), True, f"leg_{side}"),
                (f"Ankle_{side}", f"Knee_{side}",  (0.43*s, 0.42, 0.30), (0.45*s, 0.40, 0.10), True, f"leg_{side}"),
                (f"Foot_{side}",  f"Ankle_{side}", (0.45*s, 0.40, 0.10), (0.46*s, 0.22, 0.04), True, f"leg_{side}"),
            ]
        return bones

    # 2. pm_espreitador_dorsal — 28 bones (hunched dorsal-ridge prowler)
    if species_id == "espreitador_dorsal":
        bones = [
            ("Root",     None,     (0.0,  0.0,   0.0),  (0.0,  0.0,   0.25), False, "root"),
            ("Pelvis",   "Root",   (0.0,  0.38,  1.14), (0.0,  0.18,  1.26), True,  "core"),
            ("Spine1",   "Pelvis", (0.0,  0.18,  1.26), (0.0, -0.06,  1.38), True,  "core"),
            ("Spine2",   "Spine1", (0.0, -0.06,  1.38), (0.0, -0.28,  1.42), True,  "core"),
            ("Spine3",   "Spine2", (0.0, -0.28,  1.42), (0.0, -0.46,  1.38), True,  "core"),
            ("Neck",     "Spine3", (0.0, -0.46,  1.38), (0.0, -0.60,  1.32), True,  "maw"),
            ("Maw",      "Neck",   (0.0, -0.60,  1.32), (0.0, -0.78,  1.28), True,  "maw"),
            # 4 Circular gaping maw lip bones
            ("MawLip_U", "Maw",    (0.0, -0.64,  1.44), (0.0, -0.80,  1.50), True,  "maw"),
            ("MawLip_D", "Maw",    (0.0, -0.64,  1.14), (0.0, -0.80,  1.06), True,  "maw"),
            ("MawLip_L", "Maw",    (0.11,-0.64,  1.28), (0.16,-0.78,  1.28), True,  "maw"),
            ("MawLip_R", "Maw",    (-0.11,-0.64, 1.28), (-0.16,-0.78, 1.28), True,  "maw"),
            # Jagged dorsal bone ridge chain + tail stub
            ("Ridge1",   "Spine3", (0.0, -0.34,  1.56), (0.0, -0.34,  1.84), True,  "ridge"),
            ("Ridge2",   "Spine2", (0.0, -0.10,  1.58), (0.0, -0.10,  1.88), True,  "ridge"),
            ("Ridge3",   "Spine1", (0.0,  0.14,  1.54), (0.0,  0.14,  1.82), True,  "ridge"),
            ("Ridge4",   "Pelvis", (0.0,  0.34,  1.42), (0.0,  0.36,  1.66), True,  "ridge"),
            ("TailStub", "Pelvis", (0.0,  0.48,  1.18), (0.0,  0.66,  1.06), True,  "core"),
        ]
        for side, s in [("L", 1.0), ("R", -1.0)]:
            bones += [
                (f"Shoulder_F_{side}", "Spine2",             (0.32*s, -0.08, 1.22), (0.45*s, -0.08, 0.76), True, f"fleg_{side}"),
                (f"Elbow_F_{side}",    f"Shoulder_F_{side}", (0.45*s, -0.08, 0.76), (0.50*s, -0.29, 0.36), True, f"fleg_{side}"),
                (f"Foot_F_{side}",     f"Elbow_F_{side}",    (0.50*s, -0.29, 0.36), (0.49*s, -0.38, 0.04), True, f"fleg_{side}"),
                # Rear legs converge inward to close paired ankles at Y=0.69
                (f"Hip_B_{side}",      "Pelvis",             (0.20*s,  0.37, 1.12), (0.17*s,  0.44, 0.70), True, f"bleg_{side}"),
                (f"Knee_B_{side}",     f"Hip_B_{side}",      (0.17*s,  0.44, 0.70), (0.06*s,  0.66, 0.40), True, f"bleg_{side}"),
                (f"Foot_B_{side}",     f"Knee_B_{side}",     (0.06*s,  0.66, 0.40), (0.06*s,  0.64, 0.04), True, f"bleg_{side}"),
            ]
        return bones

    # 3. pm_aracno_osseo — 32 bones (cracked bone sphere + eye cluster + 6 radial spider legs)
    if species_id == "aracno_osseo":
        bones = [
            ("Root",       None,         (0.0,   0.0,   0.0),  (0.0,   0.0,   0.30), False, "root"),
            ("BodyCore",   "Root",       (0.0,   0.0,   1.04), (0.0,   0.0,   1.34), True,  "body"),
            ("ShellTop",   "BodyCore",   (0.0,   0.0,   1.34), (0.0,   0.0,   1.88), True,  "shell"),
            ("ShellBack",  "BodyCore",   (0.0,   0.22,  1.26), (0.0,   0.72,  1.34), True,  "shell"),
            ("EyeCluster", "BodyCore",   (0.0,  -0.44,  1.24), (0.0,  -0.72,  1.24), True,  "eye"),
            ("Eye_L",      "EyeCluster", (0.14, -0.58,  1.26), (0.20, -0.73,  1.26), True,  "eye"),
            ("Eye_R",      "EyeCluster", (-0.14,-0.58,  1.26), (-0.20,-0.73,  1.26), True,  "eye"),
            ("Mandible",   "BodyCore",   (0.0,  -0.42,  1.00), (0.0,  -0.66,  0.90), True,  "jaw"),
        ]
        # 6 radial legs x 4 bones = 24 bones (exact measured positions)
        leg_defs = [
            ("FL", ( 0.34, -0.34, 0.72), ( 0.52, -0.52, 0.50), ( 0.62, -0.62, 0.28), ( 0.56, -0.63, 0.04)),
            ("ML", ( 0.48,  0.00, 0.72), ( 0.74,  0.00, 0.50), ( 0.86,  0.00, 0.28), ( 0.79, -0.01, 0.04)),
            ("BL", ( 0.34,  0.34, 0.72), ( 0.52,  0.52, 0.50), ( 0.62,  0.58, 0.28), ( 0.55,  0.61, 0.04)),
            ("FR", (-0.34, -0.34, 0.72), (-0.52, -0.52, 0.50), (-0.62, -0.62, 0.28), (-0.56, -0.63, 0.04)),
            ("MR", (-0.48,  0.00, 0.72), (-0.74,  0.00, 0.50), (-0.86,  0.00, 0.28), (-0.79, -0.01, 0.04)),
            ("BR", (-0.34,  0.34, 0.72), (-0.52,  0.52, 0.50), (-0.62,  0.58, 0.28), (-0.55,  0.61, 0.04)),
        ]
        for tag, p0, p1, p2, p3 in leg_defs:
            ztag = f"sleg_{tag}"
            bones += [
                (f"Coxa_{tag}",   "BodyCore",      p0, p1, True, ztag),
                (f"Femur_{tag}",  f"Coxa_{tag}",   p1, p2, True, ztag),
                (f"Tibia_{tag}",  f"Femur_{tag}",  p2, p3, True, ztag),
                (f"Tarsus_{tag}", f"Tibia_{tag}",  p3, (p3[0], p3[1], 0.01), True, ztag),
            ]
        return bones

    # 4. pm_cao_fauce_areia — 28 bones (quadruped hound with 4 articulated lamprey maw petals)
    if species_id == "cao_fauce_areia":
        bones = [
            ("Root",      None,     (0.0,   0.0,   0.0),  (0.0,   0.0,   0.20), False, "root"),
            ("Pelvis",    "Root",   (0.0,   0.36,  0.56), (0.0,   0.14,  0.64), True,  "core"),
            ("Spine1",    "Pelvis", (0.0,   0.14,  0.64), (0.0,  -0.14,  0.69), True,  "core"),
            ("Spine2",    "Spine1", (0.0,  -0.14,  0.69), (0.0,  -0.38,  0.66), True,  "core"),
            ("Neck",      "Spine2", (0.0,  -0.38,  0.66), (0.0,  -0.58,  0.60), True,  "head"),
            ("Head",      "Neck",   (0.0,  -0.58,  0.60), (0.0,  -0.72,  0.58), True,  "head"),
            ("Tail1",     "Pelvis", (0.0,   0.44,  0.54), (0.0,   0.70,  0.46), True,  "tail"),
            ("Tail2",     "Tail1",  (0.0,   0.70,  0.46), (0.0,   0.94,  0.40), True,  "tail"),
            # 4 Articulated Lamprey Maw Petals
            ("Petal_Top", "Head",   (0.0,  -0.62,  0.68), (0.0,  -0.92,  0.85), True,  "petal_T"),
            ("Petal_Bot", "Head",   (0.0,  -0.62,  0.50), (0.0,  -0.92,  0.42), True,  "petal_B"),
            ("Petal_L",   "Head",   (0.10, -0.62,  0.58), (0.24, -0.92,  0.57), True,  "petal_L"),
            ("Petal_R",   "Head",   (-0.10,-0.62,  0.58), (-0.24,-0.92,  0.57), True,  "petal_R"),
        ]
        for side, s in [("L", 1.0), ("R", -1.0)]:
            bones += [
                (f"Hip_F_{side}",   "Spine2",          (0.28*s, -0.34, 0.54), (0.36*s, -0.26, 0.34), True, f"fleg_{side}"),
                (f"Elbow_F_{side}", f"Hip_F_{side}",   (0.36*s, -0.26, 0.34), (0.37*s, -0.38, 0.14), True, f"fleg_{side}"),
                (f"Ankle_F_{side}", f"Elbow_F_{side}", (0.37*s, -0.38, 0.14), (0.37*s, -0.44, 0.06), True, f"fleg_{side}"),
                (f"Paw_F_{side}",   f"Ankle_F_{side}", (0.37*s, -0.44, 0.06), (0.37*s, -0.52, 0.02), True, f"fleg_{side}"),
                (f"Hip_B_{side}",   "Pelvis",          (0.28*s,  0.30, 0.54), (0.39*s,  0.22, 0.34), True, f"bleg_{side}"),
                (f"Knee_B_{side}",  f"Hip_B_{side}",   (0.39*s,  0.22, 0.34), (0.40*s,  0.42, 0.14), True, f"bleg_{side}"),
                (f"Ankle_B_{side}", f"Knee_B_{side}",  (0.40*s,  0.42, 0.14), (0.41*s,  0.40, 0.06), True, f"bleg_{side}"),
                (f"Paw_B_{side}",   f"Ankle_B_{side}", (0.41*s,  0.40, 0.06), (0.41*s,  0.32, 0.02), True, f"bleg_{side}"),
            ]
        return bones

    raise ValueError(f"Unknown species: {species_id}")


def build_armature(species_id):
    spec = get_skeleton_spec(species_id)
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
        if species_id == "colosso_tumoral":
            if zt == "hand_L":
                compat[(z > 0.62) | (y > -0.18) | (x < -0.14), j] = 0.02
            elif zt == "arm_L":
                compat[(x < 0.06) | (z < 0.35), j] = 0.03
            elif zt == "arm_R":
                compat[(x > -0.06) | (z < 0.72), j] = 0.03
            elif zt == "tumor_R":
                compat[(x > 0.05) | (z < 1.44), j] = 0.03
            elif zt == "tumor_L":
                compat[(x < 0.04) | (z < 1.42), j] = 0.04
            elif zt == "leg_L":
                compat[(x < 0.04) | (z > 0.96) | (y < -0.08), j] = 0.02
            elif zt == "leg_R":
                compat[(x > -0.04) | (z > 0.96) | (y < -0.08), j] = 0.02
            elif zt == "head":
                compat[(y > -0.18) | (z < 1.24) | (z > 1.62) | (np.abs(x) > 0.24), j] = 0.04
            elif zt == "jaw":
                compat[(y > -0.22) | (z > 1.38) | (z < 1.10) | (np.abs(x) > 0.20), j] = 0.04
            elif zt == "dorsal":
                compat[(y < 0.08) | (z < 1.22), j] = 0.05

        elif species_id == "espreitador_dorsal":
            if zt.endswith("_L") and zt.startswith("fleg"):
                compat[x < -0.02, j] = 0.02
            elif zt.endswith("_R") and zt.startswith("fleg"):
                compat[x > 0.02, j] = 0.02
            if zt.startswith("fleg_"):
                compat[(z > 1.30) | (y > 0.14), j] = 0.03
            elif zt.startswith("bleg_"):
                # Softer midline allowance so merged rear ankles never tear
                compat[(z > 1.22) | (y < 0.05), j] = 0.03
                if zt.endswith("_L"):
                    compat[(x < -0.06) & (z > 0.45), j] = 0.06
                elif zt.endswith("_R"):
                    compat[(x > 0.06) & (z > 0.45), j] = 0.06
            elif zt == "maw":
                compat[(y > -0.44) | (z < 0.94) | (z > 1.66), j] = 0.03
            elif zt == "ridge":
                compat[(z < 1.48) | (np.abs(x) > 0.18), j] = 0.04
            elif zt == "core":
                compat[(z < 0.85) | (y < -0.52), j] = 0.06

        elif species_id == "aracno_osseo":
            if zt.startswith("sleg_"):
                tag = zt.split("_")[1]
                compat[z > 0.78, j] = 0.02
                # Angular wedge isolation across the 6 radial legs
                ang = np.degrees(np.arctan2(x, -y))
                targets = {"FL": 42.0, "ML": 90.0, "BL": 138.0, "FR": -42.0, "MR": -90.0, "BR": -138.0}
                diff = np.abs(((ang - targets[tag] + 180.0) % 360.0) - 180.0)
                compat[diff > 32.0, j] = 0.015
            elif zt in ("body", "shell", "eye", "jaw"):
                compat[z < 0.64, j] = 0.02
                if zt == "eye":
                    compat[(y > -0.42) | (z < 1.00) | (z > 1.50), j] = 0.04
                elif zt == "jaw":
                    compat[(y > -0.38) | (z > 1.14), j] = 0.04
                elif zt == "shell":
                    compat[z < 1.05, j] = 0.08

        elif species_id == "cao_fauce_areia":
            if zt.endswith("_L") and not zt.startswith("petal"):
                compat[x < -0.02, j] = 0.02
            elif zt.endswith("_R") and not zt.startswith("petal"):
                compat[x > 0.02, j] = 0.02
            if zt.startswith("petal_"):
                compat[y > -0.56, j] = 0.02
                if zt == "petal_T":
                    compat[z < 0.58, j] = 0.03
                elif zt == "petal_B":
                    compat[z > 0.58, j] = 0.03
                elif zt == "petal_L":
                    compat[(x < 0.0) | (z < 0.44) | (z > 0.74), j] = 0.03
                elif zt == "petal_R":
                    compat[(x > 0.0) | (z < 0.44) | (z > 0.74), j] = 0.03
            elif zt.startswith("fleg_"):
                compat[(z > 0.60) | (y > -0.02) | (y < -0.62), j] = 0.03
            elif zt.startswith("bleg_"):
                compat[(z > 0.62) | (y < 0.02) | (y > 0.64), j] = 0.03
            elif zt == "tail":
                compat[y < 0.40, j] = 0.03
            elif zt == "head":
                compat[y > -0.44, j] = 0.04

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
    eff_d = dists / np.maximum(0.015, compat)

    sharpness = {
        "colosso_tumoral": 0.060,
        "espreitador_dorsal": 0.052,
        "aracno_osseo": 0.048,
        "cao_fauce_areia": 0.046,
    }[species_id]

    min_d = np.min(eff_d, axis=1, keepdims=True)
    sigma = np.maximum(sharpness, min_d * 0.46)
    logits = -((eff_d - min_d) / sigma) ** 2
    logits = np.clip(logits, -40.0, 0.0)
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
    top_vals = np.take_along_axis(W, top_idx, axis=1)
    top_vals = np.maximum(top_vals, 0.0)
    s_top = top_vals.sum(axis=1, keepdims=True)
    bad = s_top[:, 0] < 1e-8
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
# Animation Helpers (periodic loops + smooth easing + exact frames)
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


def env_attack(t, windup_end=0.32, strike_peak=0.50, recover_end=0.94):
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


# ---------------------------------------------------------------------------
# Species-Specific Bespoke 8-Clip Procedural Pose Generators
# ---------------------------------------------------------------------------
def apply_species_pose(species_id, clip_name, u, pb_map):
    reset_all_pose(pb_map)
    two_pi = 2.0 * math.pi
    wr = lambda n, x=0.0, y=0.0, z=0.0: world_rot_bone(pb_map.get(n), x, y, z)
    wl = lambda n, x=0.0, y=0.0, z=0.0: world_loc_bone(pb_map.get(n), x, y, z)
    ws = lambda n, sx=1.0, sy=1.0, sz=1.0: setattr(pb_map[n], "scale", Vector((sx, sy, sz))) if n in pb_map else None

    # --- 1. COLOSSO TUMORAL (Asymmetric Tumor Brute) ---
    if species_id == "colosso_tumoral":
        if clip_name == "Spawn":
            e = smoothstep(u)
            pop = pulse(u, 0.72, 0.24)
            wl("Pelvis", 0.0, 0.0, -0.34 * (1 - e))
            wr("Spine1", 24 * (1 - e), 0, 0)
            wr("Spine2", 18 * (1 - e) - 10 * pop, 0, 0)
            wr("Head", -20 * (1 - e) + 12 * pop, 0, 0)
            wr("Jaw", -20 * pop, 0, 0)
            wr("UpperArm_L", -36 * (1 - e), 18 * (1 - e), 0)
            wr("Forearm_L", -28 * (1 - e), 0, 0)
            ws("TumorCrest_R", 1.0 + 0.22 * pop, 1.0 + 0.22 * pop, 1.0 + 0.22 * pop)
        elif clip_name == "Idle":
            b1 = math.sin(two_pi * u)
            b2 = math.sin(two_pi * 2.0 * u)
            wl("Pelvis", 0.0, 0.0, 0.025 * b1)
            wr("Spine1", 3.5 * b1, 2.0 * b1, 0)
            wr("Spine2", 4.0 * b1, 0, 3.0 * b1)
            wr("Head", -4.5 * b1, 0, 5.0 * math.sin(two_pi * u))
            wr("Jaw", -5.0 * (0.5 - 0.5 * math.cos(two_pi * 2.0 * u)), 0, 0)
            # Pulsing tumor spores!
            tp = 1.0 + 0.14 * (0.5 - 0.5 * math.cos(two_pi * 2.0 * u))
            ws("TumorCrest_R", tp, tp, tp)
            ws("TumorCrest_L", 1.0 + 0.08 * (0.5 - 0.5 * math.cos(two_pi * u)), 1.0 + 0.08 * (0.5 - 0.5 * math.cos(two_pi * u)), 1.0)
            wr("UpperArm_L", 5.0 * b1, 3.0 * b2, 0)
            wr("Forearm_L", -6.0 * b1, 0, 0)
            wr("UpperArm_R", -4.0 * b1, -2.5 * b1, 0)
        elif clip_name == "Walk":
            p1 = math.sin(two_pi * u)
            c1 = math.cos(two_pi * u)
            p2 = math.sin(two_pi * 2.0 * u)
            wl("Pelvis", 0.03 * p1, 0.0, 0.048 * abs(p1))
            wr("Pelvis", 5.0 * p2, 6.0 * p1, 8.0 * p1)
            wr("Spine1", -4.0 * p2, -4.0 * p1, -6.0 * p1)
            wr("Head", 4.0 * p2, 0, 5.0 * p1)
            # Heavy knuckle-swinging club arm + leg gait
            wr("UpperArm_L", -26 * p1, 0, 0)
            wr("Forearm_L", -12 * max(0.0, -p1), 0, 0)
            wr("UpperArm_R", 20 * p1, 0, 0)
            for side, sgn in (("L", 1.0), ("R", -1.0)):
                lift = max(0.0, sgn * c1)
                wr(f"Hip_{side}", 26 * sgn * p1 - 12 * lift, 0, 0)
                wr(f"Knee_{side}", 30 * lift, 0, 0)
                wr(f"Ankle_{side}", -16 * lift, 0, 0)
        elif clip_name == "Attack":
            # Sweeping overhead club arm smash!
            a = env_attack(u, 0.30, 0.50, 0.94)
            snap = pulse(u, 0.50, 0.16)
            wl("Pelvis", 0.0, -0.14 * max(0, a), 0.06 * max(0, -a) - 0.06 * snap)
            wr("Spine1", 18 * a, 0, -24 * a)
            wr("Spine2", 14 * a, 0, -18 * a)
            wr("Head", -12 * a, 0, 14 * a)
            wr("Jaw", -26 * snap, 0, 0)
            wr("Clavicle_L", -16 * a, 12 * a, -18 * a)
            wr("UpperArm_L", -78 * max(0, -a) + 52 * max(0, a), 22 * snap, 0)
            wr("Forearm_L", -36 * max(0, -a) + 28 * snap, 0, 0)
            wr("UpperArm_R", 28 * a, -14 * snap, 0)
        elif clip_name == "Defend":
            g = pulse(u, 0.45, 0.42)
            wl("Pelvis", 0.0, 0.04 * g, -0.18 * g)
            wr("Spine1", 14 * g, 0, 0)
            wr("Spine2", 12 * g, 0, 16 * g)
            wr("Head", 18 * g, 0, 0)
            # Brings massive club forearm across torso like a shield
            wr("UpperArm_L", -46 * g, -28 * g, -24 * g)
            wr("Forearm_L", -42 * g, -22 * g, 0)
            ws("TumorCrest_R", 1.0 + 0.24 * g, 1.0 + 0.24 * g, 1.0 + 0.24 * g)
        elif clip_name == "CastMagic":
            ch = pulse(u, 0.52, 0.42)
            vib = math.sin(u * 10.0 * math.pi) * ch
            wl("Pelvis", 0.0, 0.0, 0.08 * ch)
            wr("Spine1", -16 * ch, 0, 0)
            wr("Spine2", -12 * ch + 2 * vib, 0, 0)
            wr("Head", -18 * ch, 0, 0)
            wr("Jaw", -28 * ch, 0, 0)
            wr("UpperArm_L", -48 * ch, 26 * ch, 0)
            sp = 1.0 + 0.34 * ch
            ws("TumorCrest_R", sp, sp, sp)
            ws("TumorSpore_F", 1.0 + 0.28 * ch, 1.0 + 0.28 * ch, 1.0 + 0.28 * ch)
            ws("TumorSpore_B", 1.0 + 0.28 * ch, 1.0 + 0.28 * ch, 1.0 + 0.28 * ch)
        elif clip_name == "Skill":
            # Seismic Tumor Slam + Spore Eruption!
            wind = pulse(u, 0.22, 0.18)
            leap = pulse(u, 0.46, 0.18)
            slam = pulse(u, 0.70, 0.18)
            wl("Pelvis", 0.0, -0.16 * slam, -0.18 * wind + 0.32 * leap - 0.22 * slam)
            wr("Spine1", -22 * wind - 18 * leap + 32 * slam, 0, 0)
            wr("UpperArm_L", -90 * (wind + leap) + 65 * slam, 18 * leap, 0)
            wr("Forearm_L", -28 * wind + 26 * slam, 0, 0)
            wr("Jaw", -32 * slam, 0, 0)
            sp = 1.0 + 0.42 * slam
            ws("TumorCrest_R", sp, sp, sp)
        elif clip_name == "Death":
            d = ease_in_out(min(1.0, u / 0.80))
            stagger = pulse(u, 0.22, 0.20)
            wl("Pelvis", 0.0, 0.10 * d, 0.06 * stagger - 0.48 * d)
            wr("Pelvis", 18 * d, -72 * d, 14 * d)
            wr("Spine1", 20 * d, -14 * d, 0)
            wr("Head", 22 * d, 18 * d, 0)
            wr("Jaw", -30 * d, 0, 0)
            wr("UpperArm_L", 38 * d, 24 * d, 0)
            wr("Hip_L", 28 * d, 22 * d, 0)
            wr("Hip_R", -26 * d, -22 * d, 0)

    # --- 2. ESPREITADOR DORSAL (Dorsal Ridge Prowler) ---
    elif species_id == "espreitador_dorsal":
        if clip_name == "Spawn":
            e = smoothstep(u)
            wl("Pelvis", 0.0, 0.0, -0.36 * (1 - e))
            wr("Spine1", 22 * (1 - e), 0, 0)
            wr("Spine2", 18 * (1 - e), 0, 0)
            wr("Neck", -20 * (1 - e), 0, 0)
            for s in ("L", "R"):
                sgn = 1.0 if s == "L" else -1.0
                wr(f"Shoulder_F_{s}", 24 * (1 - e), 12 * sgn * (1 - e), 0)
        elif clip_name == "Idle":
            b1 = math.sin(two_pi * u)
            b2 = math.sin(two_pi * 2.0 * u)
            wl("Pelvis", 0.0, 0.0, 0.022 * b1)
            wr("Spine1", 3.5 * b1, 0, 0)
            wr("Spine2", 4.0 * b1, 0, 3.0 * b1)
            wr("Neck", -5.0 * b1, 0, 6.0 * b1)
            wr("Maw", 4.0 * b2, 0, 0)
            # Breathing gaping maw pulse!
            mp = 0.5 - 0.5 * math.cos(two_pi * 2.0 * u)
            wr("MawLip_U", -10 * mp, 0, 0)
            wr("MawLip_D", 10 * mp, 0, 0)
            wr("MawLip_L", 0, 0, 8 * mp)
            wr("MawLip_R", 0, 0, -8 * mp)
            for i in range(1, 5):
                sc = 1.0 + 0.06 * math.sin(two_pi * u + i * 0.7)
                ws(f"Ridge{i}", 1.0, 1.0, sc)
        elif clip_name == "Walk":
            # Bounding prowler gait: strong front alternating strides + synchronized gentle rear bound
            p1 = math.sin(two_pi * u)
            c1 = math.cos(two_pi * u)
            p2 = math.sin(two_pi * 2.0 * u)
            wl("Pelvis", 0.02 * p1, 0.0, 0.048 * abs(p1))
            wr("Pelvis", 7.0 * p2, 3.5 * p1, 5.0 * p1)
            wr("Spine2", -6.0 * p2, -3.5 * p1, -5.0 * p1)
            wr("Neck", 5.0 * p2, 0, 6.0 * p1)
            for side, sgn in (("L", 1.0), ("R", -1.0)):
                lift_f = max(0.0, sgn * c1)
                wr(f"Shoulder_F_{side}", 30 * sgn * p1 - 10 * lift_f, 0, 0)
                wr(f"Elbow_F_{side}", -28 * lift_f, 0, 0)
                # Gentle synced rear bound so merged rear ankles stay clean!
                wr(f"Hip_B_{side}", -14 * p2, 0, 0)
                wr(f"Knee_B_{side}", 18 * max(0.0, p2), 0, 0)
        elif clip_name == "Attack":
            a = env_attack(u, 0.28, 0.50, 0.94)
            snap = pulse(u, 0.50, 0.16)
            wl("Pelvis", 0.0, -0.18 * max(0, a), 0.08 * snap)
            wr("Spine1", 14 * a, 0, 0)
            wr("Spine3", 16 * a, 0, 0)
            wr("Neck", -18 * max(0, -a) + 12 * snap, 0, 0)
            # Wide circular maw flare lunge!
            wr("MawLip_U", -26 * snap, 0, 0)
            wr("MawLip_D", 26 * snap, 0, 0)
            wr("MawLip_L", 0, 0, 22 * snap)
            wr("MawLip_R", 0, 0, -22 * snap)
            wr("Shoulder_F_L", -38 * snap, 0, 0)
            wr("Shoulder_F_R", -38 * snap, 0, 0)
        elif clip_name == "Defend":
            g = pulse(u, 0.45, 0.42)
            wl("Pelvis", 0.0, 0.06 * g, -0.22 * g)
            wr("Spine1", 12 * g, 0, 0)
            wr("Neck", 16 * g, 0, 0)
            for i in range(1, 5):
                ws(f"Ridge{i}", 1.18 * g + (1 - g), 1.0, 1.32 * g + (1 - g))
            for side, sgn in (("L", 1.0), ("R", -1.0)):
                wr(f"Shoulder_F_{side}", 18 * g, 16 * sgn * g, 0)
        elif clip_name == "CastMagic":
            ch = pulse(u, 0.52, 0.42)
            wl("Pelvis", 0.0, 0.0, 0.08 * ch)
            wr("Spine2", -18 * ch, 0, 0)
            wr("Neck", -22 * ch, 0, 0)
            wr("MawLip_U", -30 * ch, 0, 0)
            wr("MawLip_D", 30 * ch, 0, 0)
            wr("MawLip_L", 0, 0, 26 * ch)
            wr("MawLip_R", 0, 0, -26 * ch)
            for i in range(1, 5):
                ws(f"Ridge{i}", 1.0, 1.0, 1.0 + 0.35 * ch)
        elif clip_name == "Skill":
            # Sonic Bone-Ridge Howl!
            wind = pulse(u, 0.22, 0.18)
            howl = pulse(u, 0.56, 0.28)
            wl("Pelvis", 0.0, 0.0, -0.18 * wind + 0.18 * howl)
            wr("Spine1", 18 * wind - 24 * howl, 0, 0)
            wr("Spine2", 14 * wind - 18 * howl, 0, 0)
            wr("Neck", -26 * howl, 0, 0)
            wr("MawLip_U", -34 * howl, 0, 0)
            wr("MawLip_D", 34 * howl, 0, 0)
            wr("MawLip_L", 0, 0, 30 * howl)
            wr("MawLip_R", 0, 0, -30 * howl)
            for i in range(1, 5):
                ws(f"Ridge{i}", 1.0 + 0.25 * howl, 1.0, 1.0 + 0.45 * howl)
        elif clip_name == "Death":
            d = ease_in_out(min(1.0, u / 0.80))
            stagger = pulse(u, 0.22, 0.20)
            wl("Pelvis", 0.0, 0.10 * d, 0.05 * stagger - 0.52 * d)
            wr("Pelvis", 16 * d, 78 * d, 10 * d)
            wr("Neck", 24 * d, -18 * d, 0)
            wr("MawLip_U", -18 * d, 0, 0)
            wr("MawLip_D", 18 * d, 0, 0)
            for side, sgn in (("L", 1.0), ("R", -1.0)):
                wr(f"Shoulder_F_{side}", 32 * d, 24 * sgn * d, 0)

    # --- 3. ARACNO OSSEO (Cracked Bone Sphere Spider — 6 radial legs!) ---
    elif species_id == "aracno_osseo":
        tripod_a = ("FL", "MR", "BL")
        tripod_b = ("FR", "ML", "BR")
        if clip_name == "Spawn":
            e = smoothstep(u)
            wl("BodyCore", 0.0, 0.0, -0.36 * (1 - e))
            wr("BodyCore", 0, 0, 26 * (1 - e))
            for tag in tripod_a + tripod_b:
                wr(f"Coxa_{tag}", 0, 0, 0)
                wr(f"Femur_{tag}", 22 * (1 - e) if tag[1] == "L" else -22 * (1 - e), 0, 0)
        elif clip_name == "Idle":
            b1 = math.sin(two_pi * u)
            b2 = math.sin(two_pi * 2.0 * u)
            wl("BodyCore", 0.0, 0.0, 0.032 * b1)
            wr("BodyCore", 3.5 * b1, 2.5 * b2, 5.0 * math.sin(two_pi * u))
            wr("EyeCluster", 0, 0, -8.0 * math.sin(two_pi * u))
            wr("Mandible", -6.0 * (0.5 - 0.5 * math.cos(two_pi * 2.0 * u)), 0, 0)
            # Subtle breathing shell crack pulse
            sp = 1.0 + 0.04 * (0.5 - 0.5 * math.cos(two_pi * 2.0 * u))
            ws("ShellTop", sp, sp, 1.0 + 0.06 * (0.5 - 0.5 * math.cos(two_pi * 2.0 * u)))
        elif clip_name == "Walk":
            # Classic alternating hexapod tripod gait!
            p1 = math.sin(two_pi * u)
            c1 = math.cos(two_pi * u)
            p2 = math.sin(two_pi * 2.0 * u)
            wl("BodyCore", 0.02 * p1, 0.0, 0.038 * abs(p1))
            wr("BodyCore", 4.0 * p2, 4.0 * p1, 6.0 * p1)
            for tag in tripod_a:
                sgn = 1.0 if tag[1] == "L" else -1.0
                lift = max(0.0, c1)
                wr(f"Coxa_{tag}", 0, 0, 18 * p1 * sgn)
                wr(f"Femur_{tag}", 0, -24 * lift * sgn, 0)
                wr(f"Tibia_{tag}", 0, 20 * lift * sgn, 0)
            for tag in tripod_b:
                sgn = 1.0 if tag[1] == "L" else -1.0
                lift = max(0.0, -c1)
                wr(f"Coxa_{tag}", 0, 0, -18 * p1 * sgn)
                wr(f"Femur_{tag}", 0, -24 * lift * sgn, 0)
                wr(f"Tibia_{tag}", 0, 20 * lift * sgn, 0)
        elif clip_name == "Attack":
            a = env_attack(u, 0.28, 0.50, 0.94)
            snap = pulse(u, 0.50, 0.16)
            wl("BodyCore", 0.0, -0.20 * max(0, a), 0.10 * max(0, -a))
            wr("BodyCore", 18 * a, 0, 0)
            wr("Mandible", -28 * snap, 0, 0)
            # Front spider legs rear up & slash forward!
            for tag, sgn in (("FL", 1.0), ("FR", -1.0)):
                wr(f"Coxa_{tag}", -32 * max(0, -a) + 28 * snap, -20 * sgn * snap, 0)
                wr(f"Femur_{tag}", -26 * max(0, -a), 0, 0)
        elif clip_name == "Defend":
            g = pulse(u, 0.45, 0.42)
            wl("BodyCore", 0.0, 0.0, -0.28 * g)
            wr("ShellTop", -10 * g, 0, 0)
            for tag in tripod_a + tripod_b:
                sgn = 1.0 if tag[1] == "L" else -1.0
                wr(f"Coxa_{tag}", 0, 18 * sgn * g, 0)
                wr(f"Femur_{tag}", 0, -18 * sgn * g, 0)
        elif clip_name == "CastMagic":
            ch = pulse(u, 0.52, 0.42)
            wl("BodyCore", 0.0, 0.0, 0.22 * ch)
            wr("BodyCore", -12 * ch, 0, 14 * math.sin(u * 4.0 * math.pi) * ch)
            ws("ShellTop", 1.0 + 0.12 * ch, 1.0 + 0.12 * ch, 1.0 + 0.18 * ch)
            ws("EyeCluster", 1.0 + 0.22 * ch, 1.0 + 0.22 * ch, 1.0 + 0.22 * ch)
        elif clip_name == "Skill":
            # Crimson Fissure Quake Jump & Spin!
            wind = pulse(u, 0.22, 0.18)
            leap = pulse(u, 0.48, 0.20)
            slam = pulse(u, 0.72, 0.18)
            wl("BodyCore", 0.0, 0.0, -0.24 * wind + 0.60 * leap - 0.28 * slam)
            wr("BodyCore", -14 * leap + 18 * slam, 0, 18 * math.sin(u * 4.0 * math.pi) * leap)
            ws("ShellTop", 1.0 + 0.16 * slam, 1.0 + 0.16 * slam, 1.0 + 0.20 * slam)
            for tag in tripod_a + tripod_b:
                sgn = 1.0 if tag[1] == "L" else -1.0
                wr(f"Coxa_{tag}", 0, 28 * sgn * leap - 16 * sgn * slam, 0)
        elif clip_name == "Death":
            d = ease_in_out(min(1.0, u / 0.80))
            wl("BodyCore", 0.0, 0.06 * d, -0.34 * d)
            wr("BodyCore", 26 * d, 42 * d, 22 * d)
            for tag in tripod_a + tripod_b:
                sgn = 1.0 if tag[1] == "L" else -1.0
                # Classic spider death curl inward!
                wr(f"Coxa_{tag}", 0, -34 * sgn * d, 0)
                wr(f"Femur_{tag}", 0, -42 * sgn * d, 0)

    # --- 4. CAO FAUCE AREIA (Quadruped Lamprey Hound — 4 articulated maw petals!) ---
    elif species_id == "cao_fauce_areia":
        if clip_name == "Spawn":
            e = smoothstep(u)
            wl("Pelvis", 0.0, 0.0, -0.26 * (1 - e))
            wr("Spine2", 18 * (1 - e), 0, 0)
            wr("Petal_Top", 16 * (1 - e), 0, 0)
            wr("Petal_Bot", -16 * (1 - e), 0, 0)
            wr("Petal_L", 0, 0, -14 * (1 - e))
            wr("Petal_R", 0, 0, 14 * (1 - e))
        elif clip_name == "Idle":
            b1 = math.sin(two_pi * u)
            b2 = math.sin(two_pi * 2.0 * u)
            wl("Pelvis", 0.0, 0.0, 0.018 * b1)
            wr("Spine1", 3.5 * b1, 0, 0)
            wr("Neck", -4.0 * b1, 0, 6.0 * b1)
            wr("Head", 3.5 * b2, 0, 8.0 * b1)
            wr("Tail1", 6.0 * b1, 0, 14.0 * b1)
            wr("Tail2", 8.0 * b2, 0, 16.0 * b1)
            # Breathing lamprey petals!
            mp = 0.5 - 0.5 * math.cos(two_pi * 2.0 * u)
            wr("Petal_Top", -10 * mp, 0, 0)
            wr("Petal_Bot", 10 * mp, 0, 0)
            wr("Petal_L", 0, 0, 9 * mp)
            wr("Petal_R", 0, 0, -9 * mp)
        elif clip_name == "Walk":
            # Feline/hound diagonal trot (FL+BR vs FR+BL)
            p1 = math.sin(two_pi * u)
            c1 = math.cos(two_pi * u)
            p2 = math.sin(two_pi * 2.0 * u)
            wl("Pelvis", 0.02 * p1, 0.0, 0.036 * abs(p1))
            wr("Pelvis", 4.0 * p2, 4.0 * p1, 7.0 * p1)
            wr("Spine2", -4.0 * p2, -4.0 * p1, -7.0 * p1)
            wr("Head", 4.0 * p2, 0, 6.0 * p1)
            wr("Tail1", 6.0 * p2, 0, -14.0 * p1)
            for side, sgn in (("L", 1.0), ("R", -1.0)):
                lift_f = max(0.0, sgn * c1)
                lift_b = max(0.0, -sgn * c1)
                wr(f"Hip_F_{side}", 32 * sgn * p1, 0, 0)
                wr(f"Elbow_F_{side}", -30 * lift_f, 0, 0)
                wr(f"Paw_F_{side}", 16 * lift_f, 0, 0)
                wr(f"Hip_B_{side}", -32 * sgn * p1, 0, 0)
                wr(f"Knee_B_{side}", 32 * lift_b, 0, 0)
                wr(f"Paw_B_{side}", -16 * lift_b, 0, 0)
        elif clip_name == "Attack":
            # Vicious lunging bite with all 4 lamprey maw petals flaring WIDE!
            a = env_attack(u, 0.28, 0.50, 0.94)
            snap = pulse(u, 0.50, 0.16)
            wl("Pelvis", 0.0, -0.22 * max(0, a), 0.10 * snap)
            wr("Spine1", -12 * a, 0, 0)
            wr("Neck", -16 * max(0, -a) + 14 * snap, 0, 0)
            wr("Petal_Top", -42 * snap + 14 * max(0, -a), 0, 0)
            wr("Petal_Bot", 42 * snap - 14 * max(0, -a), 0, 0)
            wr("Petal_L", 0, 0, 38 * snap - 12 * max(0, -a))
            wr("Petal_R", 0, 0, -38 * snap + 12 * max(0, -a))
            for side in ("L", "R"):
                wr(f"Hip_F_{side}", -28 * a, 0, 0)
                wr(f"Hip_B_{side}", 24 * a, 0, 0)
        elif clip_name == "Defend":
            g = pulse(u, 0.45, 0.42)
            wl("Pelvis", 0.0, 0.08 * g, -0.18 * g)
            wr("Spine2", 14 * g, 0, 0)
            wr("Head", 12 * g, 0, 0)
            wr("Petal_Top", 18 * g, 0, 0)
            wr("Petal_Bot", -18 * g, 0, 0)
            wr("Petal_L", 0, 0, -16 * g)
            wr("Petal_R", 0, 0, 16 * g)
        elif clip_name == "CastMagic":
            ch = pulse(u, 0.52, 0.42)
            wl("Pelvis", 0.0, 0.0, 0.06 * ch)
            wr("Spine2", -14 * ch, 0, 0)
            wr("Neck", -18 * ch, 0, 0)
            wr("Petal_Top", -36 * ch, 0, 0)
            wr("Petal_Bot", 36 * ch, 0, 0)
            wr("Petal_L", 0, 0, 34 * ch)
            wr("Petal_R", 0, 0, -34 * ch)
        elif clip_name == "Skill":
            # Full-Bloom Lamprey Maw Roar & Pounce!
            wind = pulse(u, 0.22, 0.18)
            leap = pulse(u, 0.46, 0.18)
            slam = pulse(u, 0.72, 0.18)
            bloom = max(leap, slam)
            wl("Pelvis", 0.0, -0.20 * slam, -0.14 * wind + 0.36 * leap - 0.16 * slam)
            wr("Pelvis", -18 * leap + 16 * slam, 0, 0)
            wr("Neck", -18 * bloom, 0, 0)
            wr("Petal_Top", -48 * bloom, 0, 0)
            wr("Petal_Bot", 48 * bloom, 0, 0)
            wr("Petal_L", 0, 0, 44 * bloom)
            wr("Petal_R", 0, 0, -44 * bloom)
        elif clip_name == "Death":
            d = ease_in_out(min(1.0, u / 0.80))
            stagger = pulse(u, 0.22, 0.20)
            wl("Pelvis", 0.0, 0.08 * d, 0.04 * stagger - 0.28 * d)
            wr("Pelvis", 14 * d, 76 * d, 12 * d)
            wr("Head", 18 * d, -18 * d, 0)
            wr("Petal_Top", -22 * d, 0, 0)
            wr("Petal_Bot", 22 * d, 0, 0)
            wr("Petal_L", 0, 0, 18 * d)
            wr("Petal_R", 0, 0, -18 * d)
            for side, sgn in (("L", 1.0), ("R", -1.0)):
                wr(f"Hip_F_{side}", 32 * d, 26 * sgn * d, 0)
                wr(f"Hip_B_{side}", -28 * d, -22 * sgn * d, 0)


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
    bpy.ops.import_scene.fbx(filepath=fbx_path, use_anim=True)

    arms = [o for o in bpy.data.objects if o.type == "ARMATURE"]
    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    assert len(arms) == 1, f"{species_id}: expected 1 armature, got {len(arms)}"
    assert len(meshes) == 1, f"{species_id}: expected 1 mesh, got {len(meshes)}"
    arm, me_obj = arms[0], meshes[0]

    n_tris = len(me_obj.data.polygons)
    assert 17500 <= n_tris <= 18000, f"{species_id}: tris {n_tris} outside [17500, 18000]!"
    # Note: use_armature_deform_only=True excludes non-deform Root on FBX bone count if unreferenced
    n_bones_fbx = len(arm.data.bones)

    co = np.empty(len(me_obj.data.vertices) * 3, dtype=np.float32)
    me_obj.data.vertices.foreach_get("co", co)
    nans = int(np.isnan(co).sum() + np.isinf(co).sum())
    assert nans == 0, f"{species_id}: FBX contains {nans} NaNs/Infs!"

    bm = bmesh.new()
    bm.from_mesh(me_obj.data)
    n_loose = sum(1 for v in bm.verts if len(v.link_faces) == 0)
    bm.free()
    assert n_loose == 0, f"{species_id}: FBX contains {n_loose} loose verts!"

    n_unweighted = sum(1 for v in me_obj.data.vertices if len(v.groups) == 0)
    max_weights = max((len(v.groups) for v in me_obj.data.vertices), default=0)
    assert n_unweighted == 0, f"{species_id}: {n_unweighted} unweighted vertices in FBX!"
    assert max_weights <= 4, f"{species_id}: max_weights={max_weights} > 4!"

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
    arm.animation_data_create()
    arm.animation_data.use_nla = False
    pb_map = {pb.name: pb for pb in arm.pose.bones}
    for cn, ff, lf, is_loop in CLIPS:
        act = bpy.data.actions[take_map[cn]]
        f0, f1 = int(round(act.frame_range[0])), int(round(act.frame_range[1]))
        frame_ranges[cn] = [f0, f1]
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
        assert md <= 0.001, f"{species_id}/{cn}: RT loop seam {md:.6f} > 0.001!"

    size_bytes = os.path.getsize(fbx_path)
    assert size_bytes > 200_000, f"{species_id}: FBX too small ({size_bytes} bytes)"

    return {
        "bones_source": expected_bones,
        "bones_fbx": n_bones_fbx,
        "tris": n_tris,
        "verts": len(me_obj.data.vertices),
        "nans": nans,
        "loose": n_loose,
        "unweighted": n_unweighted,
        "max_weights": max_weights,
        "fbx_bytes": size_bytes,
        "take_map": take_map,
        "frame_ranges": frame_ranges,
        "rt_seams": rt_seams,
        "bbox_size": [round(float(x), 3) for x in me_obj.dimensions],
    }


# ---------------------------------------------------------------------------
# Studio Bust Portrait (512x512 RGBA) + Multi-Pose QA Contact Sheet (4x7)
# ---------------------------------------------------------------------------
def setup_studio_scene(mesh_obj, res=320, transparent=False):
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_EEVEE"
    scene.render.resolution_x = res
    scene.render.resolution_y = res
    scene.render.resolution_percentage = 100
    scene.eevee.taa_render_samples = 4
    scene.eevee.use_gtao = False
    scene.eevee.use_soft_shadows = False
    scene.eevee.shadow_cube_size = "512"
    scene.render.image_settings.file_format = "PNG"
    scene.render.film_transparent = transparent
    scene.view_settings.view_transform = "Standard"

    world = bpy.data.worlds.new("QAWorld")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs[0].default_value = (0.045, 0.055, 0.075, 1.0)
        bg.inputs[1].default_value = 1.0

    def add_light(name, ltype, loc, rot_deg, energy, color):
        ld = bpy.data.lights.new(name, type=ltype)
        ld.energy = energy
        ld.color = color
        lo = bpy.data.objects.new(name, ld)
        lo.location = loc
        lo.rotation_euler = Euler([math.radians(a) for a in rot_deg], "XYZ")
        bpy.context.collection.objects.link(lo)

    add_light("Key",  "AREA", (2.6, -2.8, 3.0), (50, 0, 42), 340, (1.0, 0.96, 0.90))
    add_light("Fill", "AREA", (-2.6, -2.0, 1.8), (68, 0, -52), 195, (0.72, 0.85, 1.0))
    add_light("Rim",  "AREA", (0.2, 2.8, 2.4), (-125, 0, 180), 270, (0.90, 0.84, 1.0))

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
    cam.location = center + Vector((dist * 0.58, -dist * 0.80, dist * 0.28))
    cam.rotation_euler = (center - cam.location).normalized().to_track_quat("-Z", "Y").to_euler()
    scene.camera = cam
    return cam, center, dist


def render_portrait(species_id, arm_obj, mesh_obj):
    os.makedirs(PORTRAITS_DIR, exist_ok=True)
    # Bespoke bust framing targeting each monster's focal face/maw/eye-cluster
    framing = {
        "colosso_tumoral":    (Vector((-0.06, -0.22, 1.44)), Vector(( 0.85, -1.65, 1.56)), 48.0),
        "espreitador_dorsal": (Vector(( 0.00, -0.35, 1.38)), Vector(( 0.90, -1.68, 1.52)), 48.0),
        "aracno_osseo":       (Vector(( 0.00, -0.20, 1.28)), Vector(( 0.82, -2.05, 1.34)), 46.0),
        "cao_fauce_areia":    (Vector(( 0.00, -0.45, 0.62)), Vector(( 0.72, -1.62, 0.76)), 48.0),
    }[species_id]

    target, cam_loc, lens = framing
    scene = bpy.context.scene
    scene.render.resolution_x = PORTRAIT_SIZE
    scene.render.resolution_y = PORTRAIT_SIZE
    scene.render.film_transparent = False
    scene.eevee.taa_render_samples = 8

    cam = scene.camera
    cam.data.lens = lens
    cam.location = cam_loc
    cam.rotation_euler = (target - cam_loc).normalized().to_track_quat("-Z", "Y").to_euler()

    # Slight expressive Idle pose for lively portrait
    pb_map = {pb.name: pb for pb in arm_obj.pose.bones}
    arm_obj.animation_data.use_nla = False
    arm_obj.animation_data.action = bpy.data.actions["Idle"]
    bpy.context.scene.frame_set(22)
    bpy.context.view_layer.update()

    out_p = os.path.join(PORTRAITS_DIR, f"pm_{species_id}.png")
    scene.render.filepath = out_p
    bpy.ops.render.render(write_still=True)

    # Restore default render settings
    scene.render.resolution_x = 320
    scene.render.resolution_y = 320
    scene.eevee.taa_render_samples = 4
    cam.data.lens = 42.0
    print(f"  [PORTRAIT] saved -> {out_p}")
    return out_p


def draw_skeleton_overlay(img_path, arm_obj, cam, res=320):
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
        draw.line([(x0, y0), (x1, y1)], fill=(60, 245, 255, 235), width=3)
        r = 3.5
        draw.ellipse([x0 - r, y0 - r, x0 + r, y0 + r], fill=(255, 210, 80, 255), outline=(10, 15, 25, 255))
        draw.ellipse([x1 - 2, y1 - 2, x1 + 2, y1 + 2], fill=(255, 110, 140, 235))

    Image.alpha_composite(im, ov).convert("RGB").save(img_path)


def render_species_qa_row(species_id, arm_obj, mesh_obj):
    os.makedirs(QA_TILES_DIR, exist_ok=True)
    cam, center, dist = setup_studio_scene(mesh_obj, res=320, transparent=False)
    pb_map = {pb.name: pb for pb in arm_obj.pose.bones}
    arm_obj.animation_data.use_nla = False

    # 7 columns: X-Ray Skeleton + Spawn + Idle + Walk + Attack + Defend + Skill
    poses = [
        ("Skeleton", None,     0),
        ("Spawn",    "Spawn",  12),
        ("Idle",     "Idle",   22),
        ("Walk",     "Walk",   12),
        ("Attack",   "Attack", 16),
        ("Defend",   "Defend", 16),
        ("Skill",    "Skill",  36),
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

        cam.location = center + Vector((dist * 0.58, -dist * 0.80, dist * 0.28))
        cam.rotation_euler = (center - cam.location).normalized().to_track_quat("-Z", "Y").to_euler()

        tp = os.path.join(QA_TILES_DIR, f"{species_id}_{label}.png")
        bpy.context.scene.render.filepath = tp
        bpy.ops.render.render(write_still=True)

        if label == "Skeleton":
            draw_skeleton_overlay(tp, arm_obj, cam, res=320)
        tile_paths.append((label, tp))

    arm_obj.animation_data.action = None
    arm_obj.animation_data.use_nla = True
    return tile_paths


def assemble_qa_sheet(all_rows):
    cols = ["Skeleton X-Ray", "Spawn (rise)", "Idle", "Walk (mid)", "Attack (impact)", "Defend (brace)", "Skill (peak)"]
    tw, th = 320, 320
    pad_l = 240
    pad_t = 52
    W = pad_l + len(cols) * tw
    H = pad_t + len(all_rows) * th
    sheet = Image.new("RGB", (W, H), (14, 18, 26))
    draw = ImageDraw.Draw(sheet)

    try:
        font_hdr = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 20)
        font_lbl = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 14)
        font_sub = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf", 12)
    except Exception:
        font_hdr = ImageFont.load_default()
        font_lbl = font_hdr
        font_sub = font_hdr

    for ci, cname in enumerate(cols):
        x = pad_l + ci * tw + tw // 2
        draw.text((x, 26), cname, fill=(140, 225, 255), font=font_hdr, anchor="mm")

    for ri, (sid, stats, tile_paths) in enumerate(all_rows):
        y0 = pad_t + ri * th
        draw.rectangle([0, y0, pad_l - 2, y0 + th - 2], fill=(20, 26, 38))
        draw.text((12, y0 + 82), f"pm_{sid}", fill=(245, 248, 255), font=font_lbl)
        draw.text((12, y0 + 112), f"Bones: {stats['bones_source']} (FBX {stats['bones_fbx']})", fill=(160, 220, 255), font=font_sub)
        draw.text((12, y0 + 132), f"Tris: {stats['tris']} | V: {stats['verts']}", fill=(160, 220, 255), font=font_sub)
        draw.text((12, y0 + 152), f"FBX: {stats['fbx_bytes'] / 1e6:.2f} MB", fill=(160, 255, 190), font=font_sub)
        draw.text((12, y0 + 172), f"MaxW: {stats['max_weights']} | Loose: {stats['loose']}", fill=(160, 255, 190), font=font_sub)
        max_s = max(stats["rt_seams"].values())
        draw.text((12, y0 + 192), f"Seam max: {max_s:.6f}", fill=(160, 255, 190), font=font_sub)
        draw.text((12, y0 + 212), f"Emissive: extracted", fill=(255, 190, 140), font=font_sub)

        for ci, (_, tp) in enumerate(tile_paths):
            tile = Image.open(tp).convert("RGB")
            sheet.paste(tile, (pad_l + ci * tw, y0))
            draw.rectangle([pad_l + ci * tw, y0, pad_l + (ci + 1) * tw - 1, y0 + th - 1], outline=(40, 52, 72))

    os.makedirs(os.path.dirname(QA_OUT), exist_ok=True)
    sheet.save(QA_OUT)
    print(f"[QA] Saved contact sheet -> {QA_OUT} ({W}x{H})")


# ---------------------------------------------------------------------------
# Main Driver
# ---------------------------------------------------------------------------
def main():
    argv = sys.argv
    if "--" in argv:
        argv = argv[argv.index("--") + 1:]
    else:
        argv = []
    parser = argparse.ArgumentParser()
    parser.add_argument("--use-cache", action="store_true")
    parser.add_argument("--only", type=str, default=None)
    parser.add_argument("--skip-qa", action="store_true")
    parser.add_argument("--skip-portraits", action="store_true")
    args = parser.parse_args(argv)

    os.makedirs(MODELS_OUT, exist_ok=True)
    os.makedirs(TEXTURES_OUT, exist_ok=True)
    os.makedirs(PORTRAITS_DIR, exist_ok=True)

    target_species = [s for s in SPECIES_LIST if (not args.only or s[0] == args.only)]
    exclude_metas = []
    for sid, _, _ in target_species:
        exclude_metas.append(os.path.join(MODELS_OUT, f"pm_{sid}.fbx.meta"))
        for suf in ("albedo", "normal", "roughness", "emissive"):
            exclude_metas.append(os.path.join(TEXTURES_OUT, f"tex_pm_{sid}_{suf}.png.meta"))
    used_guids = collect_existing_guids(exclude_metas)

    summary = []
    qa_rows = []
    for sid, zid, exp_bones in target_species:
        t0 = time.time()
        print(f"\n========== BUILDING pm_{sid} (zip {zid}, {exp_bones} bones) ==========")
        mesh_obj = load_clean_mesh(sid, zid, use_cache=args.use_cache)
        albedo_p, normal_p, rough_p, em_p = build_textures_for_species(sid, mesh_obj)
        wire_pbr_material(mesh_obj, sid, albedo_p, normal_p, rough_p, em_p)

        arm_obj, spec = build_armature(sid)
        assert len(spec) == exp_bones, f"pm_{sid}: expected {exp_bones} bones, got {len(spec)}"
        n_v, n_bad = skin_mesh_anatomical(mesh_obj, arm_obj, spec, sid)
        print(f"  [SKIN] verts={n_v} bones={len(spec)} bad_unweighted={n_bad}")

        src_seams = author_all_clips(arm_obj, sid)
        print(f"  [ANIM] source loop seams={src_seams}")

        if not args.skip_qa:
            tiles = render_species_qa_row(sid, arm_obj, mesh_obj)
        else:
            tiles = []

        if not args.skip_portraits:
            if args.skip_qa:
                setup_studio_scene(mesh_obj, res=PORTRAIT_SIZE, transparent=False)
            render_portrait(sid, arm_obj, mesh_obj)

        fbx_path = os.path.join(MODELS_OUT, f"pm_{sid}.fbx")
        export_fbx(arm_obj, mesh_obj, fbx_path)
        stats = verify_fbx_roundtrip(fbx_path, sid, exp_bones)
        print(f"  [VERIFY] {json.dumps(stats)}")

        fbx_guid = deterministic_guid(f"model:pm_{sid}.fbx", used_guids)
        write_fbx_meta(fbx_path + ".meta", fbx_guid, sid, stats["take_map"])
        stats["fbx_guid"] = fbx_guid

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
        stats["tex_guids"] = tex_guids

        dt = time.time() - t0
        print(f"  [DONE] pm_{sid} in {dt:.1f}s")
        summary.append((sid, stats))
        if tiles:
            qa_rows.append((sid, stats, tiles))

    if qa_rows:
        assemble_qa_sheet(qa_rows)

    print("\n========== SUMMARY (BATCH B) ==========")
    for sid, st in summary:
        print(
            f"pm_{sid}: bones={st['bones_source']}(fbx={st['bones_fbx']}) tris={st['tris']} "
            f"verts={st['verts']} fbx={st['fbx_bytes']/1e6:.2f}MB seams={st['rt_seams']} "
            f"nans={st['nans']} loose={st['loose']} unw={st['unweighted']} maxW={st['max_weights']} "
            f"fbx_guid={st['fbx_guid']}"
        )


if __name__ == "__main__":
    main()
