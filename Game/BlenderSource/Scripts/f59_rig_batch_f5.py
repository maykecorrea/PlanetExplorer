"""
Phase 5 (Miragem de Vidro) Rig, 8-Clip Animation, PBR Textures & Cycles Studio Portraits
Species:
  1. pm_tripode_espelho_silica      (zip_11 GLB, Normal, Grounded,       26 bones, extracted mirror eye emissive)
  2. pm_balanca_calice_oraculo      (zip_12 GLB, Elite,  Hovering 0.45m, 28 bones, native texture_emissive.png)
  3. pm_peao_litoide_orbita_ocular  (zip_05 GLB, Normal, Grounded,       26 bones, extracted 9-eye ring emissive)
  4. pm_fole_duna_vidro_sussurrante (zip_10 GLB, Apex,   Grounded,       30 bones, extracted pipes & seam emissive)

Usage (Blender 4.0.2):
  blender --background --python Game/BlenderSource/Scripts/f59_rig_batch_f5.py -- [--use-cache] [--only <id>] [--skip-qa] [--skip-portraits]
"""
import sys
sys.path.append('/usr/lib/python3/dist-packages')

import os
import gc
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
# Paths & Constants
# ---------------------------------------------------------------------------
REPO_ROOT = "/home/antigravity/maykecorrea/PlanetExplorer"
COORDINATOR_SCRATCH = "/home/antigravity/.gemini/jetski/brain/v1/default/jetski_remote_agents_3p_devbox/983b108c-e908-451b-a069-fa2ba65ec636"
EXTRACTED_DIR = "/tmp/m_f59_drive/extracted"
CACHE_DIR = "/tmp/m_f59_drive/cache/f5"
QA_TILES_DIR = os.path.join(CACHE_DIR, "qa_tiles")
QA_OUT = os.path.join(COORDINATOR_SCRATCH, "f59_rig_f5_qa.png")
PORTRAITS_OUT = os.path.join(COORDINATOR_SCRATCH, "scratch/f59_monsters/raw_portraits")

MODELS_OUT = os.path.join(REPO_ROOT, "Game/Assets/Resources/Models/PlanetaryMonsters")
TEXTURES_OUT = os.path.join(REPO_ROOT, "Game/Assets/Resources/Textures/PlanetaryMonsters")
SPACE_FBX_META = os.path.join(REPO_ROOT, "Game/Assets/Resources/Models/SpaceMonsters/sm_alien_fish.fbx.meta")
SPACE_TEX_META_ALBEDO = os.path.join(REPO_ROOT, "Game/Assets/Resources/Textures/SpaceMonsters/tex_sm_alien_fish_albedo.png.meta")
SPACE_TEX_META_NORMAL = os.path.join(REPO_ROOT, "Game/Assets/Resources/Textures/SpaceMonsters/tex_sm_alien_fish_normal.png.meta")

FPS = 30
TARGET_TRIS = 17850
TRIS_MIN = 17500
TRIS_MAX = 18000
TEX_SIZE = 1024
PORTRAIT_SIZE = 512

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
    ("tripode_espelho_silica",      "zip_11", 26, "extracted"),
    ("balanca_calice_oraculo",      "zip_12", 28, "native"),
    ("peao_litoide_orbita_ocular",  "zip_05", 26, "extracted"),
    ("fole_duna_vidro_sussurrante", "zip_10", 30, "extracted"),
]

# Measured exact eye centers on peao_litoide_orbita_ocular (9 eyes around ring Z~1.425, R~0.46)
PEAO_EYE_CENTERS = [
    (-0.278, -0.356, 1.426),  # EYE 0 (-127.9 deg)
    ( 0.004, -0.457, 1.431),  # EYE 1 ( -89.5 deg front)
    ( 0.276, -0.361, 1.425),  # EYE 2 ( -52.6 deg)
    ( 0.459, -0.085, 1.426),  # EYE 3 ( -10.5 deg)
    ( 0.419,  0.217, 1.425),  # EYE 4 ( +27.4 deg)
    ( 0.159,  0.446, 1.417),  # EYE 5 ( +70.3 deg)
    (-0.161,  0.445, 1.423),  # EYE 6 (+109.9 deg)
    (-0.412,  0.230, 1.423),  # EYE 7 (+150.8 deg)
    (-0.459, -0.078, 1.437),  # EYE 8 (-170.3 deg)
]


# ---------------------------------------------------------------------------
# GUID & .meta Utilities (deterministic prefix pm_f59_f5:, zero collisions)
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
        g = hashlib.sha256(f"pm_f59_f5:{seed}:{i}".encode("utf-8")).hexdigest()[:32]
        if g not in used_guids:
            used_guids.add(g)
            return g
        i += 1


def deterministic_internal_id(seed, used_ids):
    i = 0
    while True:
        h = hashlib.sha256(f"pm_f59_f5_clip:{seed}:{i}".encode("utf-8")).digest()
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
# Texture Baking & Selective 3D-UV Emissive Extraction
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


def build_textures_for_species(species_id, zip_name, em_mode, mesh_obj):
    os.makedirs(TEXTURES_OUT, exist_ok=True)
    os.makedirs(CACHE_DIR, exist_ok=True)

    raw_diff = os.path.join(CACHE_DIR, f"{species_id}_texture_diffuse.png")
    raw_norm = os.path.join(CACHE_DIR, f"{species_id}_texture_normal.png")
    raw_mr = os.path.join(CACHE_DIR, f"{species_id}_texture_metallic-texture_roughness.png")

    # 1. Albedo (1024x1024 RGB sRGB)
    albedo_img = Image.open(raw_diff).convert("RGB").resize((TEX_SIZE, TEX_SIZE), Image.Resampling.LANCZOS)
    albedo_path = os.path.join(TEXTURES_OUT, f"tex_pm_{species_id}_albedo.png")
    albedo_img.save(albedo_path, optimize=True)

    # 2. Normal (1024x1024 RGB linear, unit-renormalized tangent vectors)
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
        real_em = os.path.join(EXTRACTED_DIR, zip_name, "texture_emissive.png")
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

        if species_id == "tripode_espelho_silica":
            # Obsidian mirror eye: luminous silica cyan-opal iris + soft rose-glass eyelid frame
            def eye_core_zone(co):
                d = np.linalg.norm(co - np.array([-0.002, -0.365, 1.300]), axis=1)
                return np.clip(1.0 - d / 0.245, 0.0, 1.0) * (co[:, 1] < -0.24)

            def eye_rim_zone(co):
                d = np.linalg.norm(co - np.array([-0.002, -0.335, 1.300]), axis=1)
                ring = np.exp(-((d - 0.22) / 0.065) ** 2)
                return ring * (co[:, 1] < -0.24)

            def back_seam_zone(co):
                # Faint silica mirage pulse along the radial sculpted hollows on back (+Y)
                return ((co[:, 1] > 0.16) & (co[:, 2] > 0.88) & (co[:, 2] < 1.72)).astype(np.float32)

            m_core = rasterize_3d_mask_to_uv(mesh_obj, TEX_SIZE, eye_core_zone, blur=3.0)
            m_rim = rasterize_3d_mask_to_uv(mesh_obj, TEX_SIZE, eye_rim_zone, blur=2.5)
            m_back = rasterize_3d_mask_to_uv(mesh_obj, TEX_SIZE, back_seam_zone, blur=2.0)

            # Dark glossy eye interior -> radiant cyan-opal mirror glow
            dark_glass = np.clip((0.36 - lum) / 0.30, 0.0, 1.0)
            iris_sig = dark_glass * (m_core > 0.20) * np.clip(m_core * 1.35, 0.0, 1.0)
            spec_core = np.clip((0.18 - lum) / 0.16, 0.0, 1.0) * np.clip((m_core - 0.35) / 0.45, 0.0, 1.0)
            rim_sig = m_rim * np.clip((r - g + 0.08) / 0.22, 0.0, 1.0) * 0.45
            seam_sig = m_back * np.clip((r - (g + b) * 0.5 - 0.035) / 0.14, 0.0, 1.0) * np.clip((0.72 - lum) / 0.30, 0.0, 1.0)

            em = np.zeros_like(alb)
            em += iris_sig[:, :, None] * np.array([0.26, 0.90, 1.00]) * 0.92
            em += spec_core[:, :, None] * np.array([0.85, 0.98, 1.00]) * 0.65
            em += rim_sig[:, :, None] * np.array([1.00, 0.46, 0.68]) * 0.55
            em += seam_sig[:, :, None] * np.array([0.92, 0.48, 0.72]) * 0.40

        elif species_id == "peao_litoide_orbita_ocular":
            # Ring of 9 measured eyes around Z~1.425, R~0.46: radiant opal-cyan / amethyst pupils + rose socket lids
            centers = np.array(PEAO_EYE_CENTERS, dtype=np.float32)

            def eyes_core_zone(co):
                d = np.min(np.linalg.norm(co[:, None, :] - centers[None, :, :], axis=2), axis=1)
                return np.clip(1.0 - d / 0.115, 0.0, 1.0)

            def eyes_rim_zone(co):
                d = np.min(np.linalg.norm(co[:, None, :] - centers[None, :, :], axis=2), axis=1)
                return np.exp(-((d - 0.085) / 0.038) ** 2)

            m_core = rasterize_3d_mask_to_uv(mesh_obj, TEX_SIZE, eyes_core_zone, blur=2.2)
            m_rim = rasterize_3d_mask_to_uv(mesh_obj, TEX_SIZE, eyes_rim_zone, blur=2.0)

            dark_pupil = np.clip((0.40 - lum) / 0.32, 0.0, 1.0)
            iris_sig = dark_pupil * np.clip((m_core - 0.15) / 0.55, 0.0, 1.0)
            pink_lid = np.clip((r - g - 0.03) / 0.16, 0.0, 1.0) * np.clip((r - b - 0.02) / 0.16, 0.0, 1.0) * m_rim

            em = np.zeros_like(alb)
            em += iris_sig[:, :, None] * np.array([0.42, 0.90, 1.00]) * 1.0
            em += (iris_sig * np.clip((0.20 - lum) / 0.18, 0.0, 1.0))[:, :, None] * np.array([0.88, 0.62, 1.00]) * 0.72
            em += pink_lid[:, :, None] * np.array([1.00, 0.36, 0.56]) * 0.75

        elif species_id == "fole_duna_vidro_sussurrante":
            # 4 glowing teal glass dorsal organ pipes + 3 glowing rose-silica vertical bellows seams
            def pipes_zone(co):
                return np.clip((co[:, 2] - 1.54) / 0.12, 0.0, 1.0)

            def bellows_zone(co):
                return ((co[:, 2] > 0.62) & (co[:, 2] < 1.58)).astype(np.float32)

            m_pipes = rasterize_3d_mask_to_uv(mesh_obj, TEX_SIZE, pipes_zone, blur=2.5)
            m_bel = rasterize_3d_mask_to_uv(mesh_obj, TEX_SIZE, bellows_zone, blur=2.0)

            teal = np.clip((g - r - 0.045) / 0.14, 0.0, 1.0) * np.clip((b - r - 0.02) / 0.12, 0.0, 1.0)
            pipe_sig = teal * np.clip(m_pipes * 1.35, 0.0, 1.0)
            # Tightened selective glow on saturated rose-pink vertical bellows seams (~5% instead of washing the body)
            pink_seam = np.clip((r - g - 0.19) / 0.14, 0.0, 1.0) * np.clip((r - b - 0.08) / 0.12, 0.0, 1.0) * m_bel

            em = np.zeros_like(alb)
            em += pipe_sig[:, :, None] * np.array([0.22, 0.96, 0.88]) * 0.92
            em += pink_seam[:, :, None] * np.array([1.00, 0.38, 0.56]) * 0.90
        else:
            raise ValueError(f"No emissive extractor for {species_id}")

        em = np.clip(em, 0.0, 1.0)
        nz_pct = float((em.max(axis=2) > 0.05).mean() * 100.0)
        print(f"  [EMISSIVE] {species_id}: EXTRACTED active_glow_pixels={nz_pct:.2f}%", flush=True)
        Image.fromarray((em * 255.0 + 0.5).astype(np.uint8), mode="RGB").save(em_path, optimize=True)

    return albedo_path, normal_path, rough_path, em_path, nz_pct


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
    strength_map = {
        "tripode_espelho_silica": 2.4,
        "balanca_calice_oraculo": 2.2,
        "peao_litoide_orbita_ocular": 2.5,
        "fole_duna_vidro_sussurrante": 2.0,
    }
    bsdf.inputs["Emission Strength"].default_value = strength_map.get(species_id, 2.0)


# ---------------------------------------------------------------------------
# Mesh Loading (WELD FIRST -> DECIMATE -> clean loose -> triangulate -> recalc normals -> ground minZ=0)
# ---------------------------------------------------------------------------
def load_clean_mesh(species_id, zip_name, use_cache=False):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    gc.collect()

    clean_blend = os.path.join(CACHE_DIR, f"{species_id}_clean.blend")
    if use_cache and os.path.exists(clean_blend):
        bpy.ops.wm.open_mainfile(filepath=clean_blend)
        obj = [o for o in bpy.data.objects if o.type == "MESH"][0]
        obj.name = f"pm_{species_id}_Mesh"
        obj.data.name = f"pm_{species_id}_MeshData"
        return obj

    glb = os.path.join(EXTRACTED_DIR, zip_name, "base_basic_pbr.glb")
    bpy.ops.import_scene.gltf(filepath=glb)
    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    if len(meshes) > 1:
        bpy.ops.object.select_all(action="DESELECT")
        for o in meshes:
            o.select_set(True)
        bpy.context.view_layer.objects.active = meshes[0]
        bpy.ops.object.join()
    obj = [o for o in bpy.data.objects if o.type == "MESH"][0]
    bpy.context.view_layer.objects.active = obj
    obj.select_set(True)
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
    bm.to_mesh(obj.data)
    bm.free()
    obj.data.update()

    # Decimate COLLAPSE -> TARGET_TRIS
    welded_tris = len(obj.data.polygons)
    mod = obj.modifiers.new("Decimate", "DECIMATE")
    mod.decimate_type = "COLLAPSE"
    mod.ratio = float(TARGET_TRIS) / max(1, welded_tris)
    mod.use_collapse_triangulate = True
    bpy.ops.object.modifier_apply(modifier=mod.name)

    # Remove loose, triangulate, recalc consistent normals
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

    # Sanitize NaN/Inf & ground minZ = 0.0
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
# Skeleton Specs (measured directly from vertices & Cycles ortho grids)
# Tuple: (name, parent, head_xyz, tail_xyz, use_deform, zone_tag)
# ---------------------------------------------------------------------------
def get_skeleton_spec(species_id):
    if species_id == "tripode_espelho_silica":
        # 26 bones: tripod 3x4 legs + disc torso + mirror eye + eyelids + back fins
        bones = [
            ("Root",        None,          ( 0.00,  0.00, 0.00), ( 0.00,  0.00, 0.28), False, "root"),
            ("Pelvis",      "Root",        ( 0.00,  0.00, 0.72), ( 0.00,  0.00, 0.90), True,  "core"),
            ("Spine1",      "Pelvis",      ( 0.00,  0.00, 0.90), ( 0.00, -0.02, 1.15), True,  "core"),
            ("Spine2",      "Spine1",      ( 0.00, -0.02, 1.15), ( 0.00, -0.02, 1.44), True,  "core"),
            ("DiscTop",     "Spine2",      ( 0.00, -0.02, 1.44), ( 0.00, -0.01, 1.86), True,  "top"),
            ("DiscSide_L",  "Spine2",      ( 0.26, -0.04, 1.28), ( 0.60, -0.04, 1.30), True,  "side_L"),
            ("DiscSide_R",  "Spine2",      (-0.26, -0.04, 1.28), (-0.60, -0.04, 1.30), True,  "side_R"),
            ("MirrorFrame", "Spine2",      ( 0.00, -0.22, 1.30), ( 0.00, -0.32, 1.30), True,  "eye_frame"),
            ("MirrorEye",   "MirrorFrame", ( 0.00, -0.32, 1.30), ( 0.00, -0.46, 1.30), True,  "eye"),
            ("EyeLidTop",   "MirrorFrame", ( 0.00, -0.30, 1.44), ( 0.00, -0.40, 1.54), True,  "lid_t"),
            ("EyeLidBot",   "MirrorFrame", ( 0.00, -0.30, 1.16), ( 0.00, -0.40, 1.06), True,  "lid_b"),
            ("BackPlate_L", "Spine2",      ( 0.22,  0.18, 1.30), ( 0.44,  0.24, 1.48), True,  "back_L"),
            ("BackPlate_R", "Spine2",      (-0.22,  0.18, 1.30), (-0.44,  0.24, 1.48), True,  "back_R"),
            ("BackSpine",   "Spine1",      ( 0.00,  0.16, 1.02), ( 0.00,  0.24, 1.56), True,  "back"),
            # Tripod Front-Left (+X, -Y)
            ("Hip_FL",   "Pelvis",   ( 0.32, -0.22, 0.80), ( 0.41, -0.34, 0.47), True, "leg_FL"),
            ("Knee_FL",  "Hip_FL",   ( 0.41, -0.34, 0.47), ( 0.43, -0.37, 0.16), True, "leg_FL"),
            ("Ankle_FL", "Knee_FL",  ( 0.43, -0.37, 0.16), ( 0.44, -0.39, 0.05), True, "leg_FL"),
            ("Foot_FL",  "Ankle_FL", ( 0.44, -0.39, 0.05), ( 0.44, -0.50, 0.02), True, "leg_FL"),
            # Tripod Front-Right (-X, -Y)
            ("Hip_FR",   "Pelvis",   (-0.32, -0.22, 0.80), (-0.41, -0.34, 0.47), True, "leg_FR"),
            ("Knee_FR",  "Hip_FR",   (-0.41, -0.34, 0.47), (-0.43, -0.37, 0.16), True, "leg_FR"),
            ("Ankle_FR", "Knee_FR",  (-0.43, -0.37, 0.16), (-0.44, -0.39, 0.05), True, "leg_FR"),
            ("Foot_FR",  "Ankle_FR", (-0.44, -0.39, 0.05), (-0.44, -0.50, 0.02), True, "leg_FR"),
            # Tripod Back (0, +Y)
            ("Hip_BK",   "Pelvis",   ( 0.00,  0.20, 0.80), ( 0.00,  0.35, 0.47), True, "leg_BK"),
            ("Knee_BK",  "Hip_BK",   ( 0.00,  0.35, 0.47), ( 0.00,  0.38, 0.16), True, "leg_BK"),
            ("Ankle_BK", "Knee_BK",  ( 0.00,  0.38, 0.16), ( 0.00,  0.38, 0.05), True, "leg_BK"),
            ("Foot_BK",  "Ankle_BK", ( 0.00,  0.38, 0.05), ( 0.00,  0.50, 0.02), True, "leg_BK"),
        ]
        return bones

    if species_id == "balanca_calice_oraculo":
        # 28 bones: fork torso + 2 chalice arms/rims/orbs + 6x2 floating skirt tendrils
        bones = [
            ("Root",       None,       ( 0.00,  0.00, 0.00), ( 0.00,  0.00, 0.28), False, "root"),
            ("Pelvis",     "Root",     ( 0.00,  0.02, 0.34), ( 0.00,  0.02, 0.62), True,  "core"),
            ("Spine1",     "Pelvis",   ( 0.00,  0.02, 0.62), ( 0.00,  0.02, 0.94), True,  "core"),
            ("Spine2",     "Spine1",   ( 0.00,  0.02, 0.94), ( 0.00,  0.02, 1.24), True,  "core"),
            ("ForkCore",   "Spine2",   ( 0.00,  0.02, 1.24), ( 0.00,  0.02, 1.48), True,  "fork"),
            ("CrownRidge", "ForkCore", ( 0.00,  0.02, 1.48), ( 0.00,  0.02, 1.62), True,  "crown"),
        ]
        for side, s, oy in [("L", 1.0, 0.016), ("R", -1.0, 0.011)]:
            bones += [
                (f"Shoulder_{side}",   "ForkCore",           (0.18*s, 0.02, 1.32), (0.34*s, oy, 1.44), True, f"arm_{side}"),
                (f"Arm_{side}",        f"Shoulder_{side}",   (0.34*s, oy,   1.44), (0.50*s, oy, 1.50), True, f"arm_{side}"),
                (f"Chalice_{side}",    f"Arm_{side}",        (0.50*s, oy,   1.50), (0.62*s, oy, 1.62), True, f"chal_{side}"),
                (f"ChaliceRim_{side}", f"Chalice_{side}",    (0.46*s, oy,   1.52), (0.48*s, oy, 1.60), True, f"chal_{side}"),
                (f"Orb_{side}",        f"Chalice_{side}",    (0.48*s, oy,   1.65), (0.48*s, oy, 1.88), True, f"orb_{side}"),
            ]
        # 6 base tendrils (2 segments each = 12 bones)
        tendrils = [
            ("FL",  0.18, -0.22,  0.34, -0.44),
            ("FR", -0.18, -0.22, -0.34, -0.44),
            ("ML",  0.22,  0.00,  0.50,  0.00),
            ("MR", -0.22,  0.00, -0.50,  0.00),
            ("BL",  0.18,  0.22,  0.34,  0.44),
            ("BR", -0.18,  0.22, -0.34,  0.44),
        ]
        for tid, hx, hy, tx, ty in tendrils:
            mx, my = (hx + tx) * 0.5, (hy + ty) * 0.5
            bones += [
                (f"Tent_{tid}",    "Pelvis",        (hx, hy, 0.30), (mx, my, 0.14), True, f"tent_{tid}"),
                (f"TentTip_{tid}", f"Tent_{tid}",   (mx, my, 0.14), (tx, ty, 0.03), True, f"tent_{tid}"),
            ]
        return bones

    if species_id == "peao_litoide_orbita_ocular":
        # 26 bones: stout stone biped + ring of 5 eye bones + flanks + toes
        bones = [
            ("Root",         None,           ( 0.00,  0.00, 0.00), ( 0.00,  0.00, 0.28), False, "root"),
            ("Pelvis",       "Root",         ( 0.00,  0.00, 0.44), ( 0.00,  0.00, 0.70), True,  "core"),
            ("Spine1",       "Pelvis",       ( 0.00,  0.00, 0.70), ( 0.00, -0.02, 1.00), True,  "core"),
            ("Spine2",       "Spine1",       ( 0.00, -0.02, 1.00), ( 0.00, -0.02, 1.28), True,  "core"),
            ("BellyFront",   "Spine1",       ( 0.00, -0.18, 0.88), ( 0.00, -0.50, 0.88), True,  "belly"),
            ("BackShell",    "Spine1",       ( 0.00,  0.18, 0.90), ( 0.00,  0.50, 0.90), True,  "back"),
            ("Flank_L",      "Spine1",       ( 0.22, -0.02, 0.92), ( 0.54, -0.02, 0.92), True,  "flank_L"),
            ("Flank_R",      "Spine1",       (-0.22, -0.02, 0.92), (-0.54, -0.02, 0.92), True,  "flank_R"),
            ("Neck",         "Spine2",       ( 0.00,  0.00, 1.26), ( 0.00,  0.00, 1.40), True,  "neck"),
            ("EyeOrbitRing", "Neck",         ( 0.00,  0.00, 1.42), ( 0.00, -0.14, 1.42), True,  "ring"),
            ("HeadDome",     "Neck",         ( 0.00,  0.00, 1.54), ( 0.00,  0.00, 1.88), True,  "dome"),
            # Ring of 5 eye bones (covering full 360-deg orbit band of actual 9 pupils)
            ("Eye_F",  "EyeOrbitRing", ( 0.00, -0.32, 1.43), ( 0.00, -0.46, 1.43), True, "eye_F"),
            ("Eye_FL", "EyeOrbitRing", ( 0.28, -0.18, 1.43), ( 0.42, -0.26, 1.43), True, "eye_FL"),
            ("Eye_FR", "EyeOrbitRing", (-0.28, -0.18, 1.43), (-0.42, -0.26, 1.43), True, "eye_FR"),
            ("Eye_BL", "EyeOrbitRing", ( 0.22,  0.26, 1.42), ( 0.34,  0.40, 1.42), True, "eye_BL"),
            ("Eye_BR", "EyeOrbitRing", (-0.22,  0.26, 1.42), (-0.34,  0.40, 1.42), True, "eye_BR"),
        ]
        for side, s in [("L", 1.0), ("R", -1.0)]:
            bones += [
                (f"Hip_{side}",   "Pelvis",        (0.28*s,  0.00, 0.50), (0.34*s, -0.01, 0.34), True, f"leg_{side}"),
                (f"Knee_{side}",  f"Hip_{side}",   (0.34*s, -0.01, 0.34), (0.35*s, -0.01, 0.17), True, f"leg_{side}"),
                (f"Ankle_{side}", f"Knee_{side}",  (0.35*s, -0.01, 0.17), (0.35*s, -0.04, 0.06), True, f"leg_{side}"),
                (f"Foot_{side}",  f"Ankle_{side}", (0.35*s, -0.04, 0.06), (0.35*s, -0.16, 0.03), True, f"leg_{side}"),
                (f"Toe_{side}",   f"Foot_{side}",  (0.35*s, -0.16, 0.03), (0.35*s, -0.26, 0.02), True, f"leg_{side}"),
            ]
        return bones

    if species_id == "fole_duna_vidro_sussurrante":
        # 30 bones: 4 bellows rings + 3 tripod legs (x4) + 3 valve ribs + collar + 4 dorsal organ pipes (x2)
        bones = [
            ("Root",        None,          ( 0.00,  0.00, 0.00), ( 0.00,  0.00, 0.28), False, "root"),
            ("Pelvis",      "Root",        ( 0.00,  0.00, 0.48), ( 0.00,  0.00, 0.68), True,  "core"),
            ("Bellows1",    "Pelvis",      ( 0.00,  0.00, 0.68), ( 0.00,  0.00, 0.92), True,  "bel1"),
            ("Bellows2",    "Bellows1",    ( 0.00,  0.00, 0.92), ( 0.00,  0.00, 1.15), True,  "bel2"),
            ("Bellows3",    "Bellows2",    ( 0.00,  0.00, 1.15), ( 0.00,  0.00, 1.38), True,  "bel3"),
            ("Bellows4",    "Bellows3",    ( 0.00,  0.00, 1.38), ( 0.00,  0.00, 1.58), True,  "bel4"),
            ("CrownCollar", "Bellows4",    ( 0.00,  0.00, 1.58), ( 0.00, -0.04, 1.66), True,  "collar"),
            # 3 glowing pink vertical bellows valve ribs aligned to tripod axes
            ("Valve_FL", "Bellows2", ( 0.36, -0.34, 0.85), ( 0.48, -0.46, 1.35), True, "valve_FL"),
            ("Valve_FR", "Bellows2", (-0.36, -0.34, 0.85), (-0.48, -0.46, 1.35), True, "valve_FR"),
            ("Valve_BK", "Bellows2", ( 0.00,  0.46, 0.85), ( 0.00,  0.58, 1.35), True, "valve_BK"),
            # 4 actual teal dorsal organ pipes (2 segments each = 8 bones)
            ("Pipe_F",    "CrownCollar", ( 0.02, -0.26, 1.60), ( 0.02, -0.34, 1.76), True, "pipe_F"),
            ("PipeTip_F", "Pipe_F",      ( 0.02, -0.34, 1.76), ( 0.02, -0.38, 1.89), True, "pipe_F"),
            ("Pipe_B",    "CrownCollar", (-0.04,  0.16, 1.60), (-0.04,  0.20, 1.76), True, "pipe_B"),
            ("PipeTip_B", "Pipe_B",      (-0.04,  0.20, 1.76), (-0.04,  0.22, 1.88), True, "pipe_B"),
            ("Pipe_L",    "CrownCollar", ( 0.22, -0.08, 1.61), ( 0.27, -0.08, 1.75), True, "pipe_L"),
            ("PipeTip_L", "Pipe_L",      ( 0.27, -0.08, 1.75), ( 0.31, -0.08, 1.87), True, "pipe_L"),
            ("Pipe_R",    "CrownCollar", (-0.20, -0.08, 1.61), (-0.24, -0.08, 1.75), True, "pipe_R"),
            ("PipeTip_R", "Pipe_R",      (-0.24, -0.08, 1.75), (-0.28, -0.08, 1.88), True, "pipe_R"),
            # 3 actual tripod legs (x4 segments = 12 bones)
            ("Hip_FL",   "Pelvis",   ( 0.38, -0.38, 0.58), ( 0.38, -0.40, 0.40), True, "leg_FL"),
            ("Knee_FL",  "Hip_FL",   ( 0.38, -0.40, 0.40), ( 0.56, -0.56, 0.20), True, "leg_FL"),
            ("Ankle_FL", "Knee_FL",  ( 0.56, -0.56, 0.20), ( 0.64, -0.65, 0.08), True, "leg_FL"),
            ("Foot_FL",  "Ankle_FL", ( 0.64, -0.65, 0.08), ( 0.68, -0.70, 0.02), True, "leg_FL"),
            ("Hip_FR",   "Pelvis",   (-0.38, -0.38, 0.58), (-0.38, -0.40, 0.40), True, "leg_FR"),
            ("Knee_FR",  "Hip_FR",   (-0.38, -0.40, 0.40), (-0.56, -0.56, 0.20), True, "leg_FR"),
            ("Ankle_FR", "Knee_FR",  (-0.56, -0.56, 0.20), (-0.64, -0.62, 0.08), True, "leg_FR"),
            ("Foot_FR",  "Ankle_FR", (-0.64, -0.62, 0.08), (-0.68, -0.66, 0.02), True, "leg_FR"),
            ("Hip_BK",   "Pelvis",   ( 0.00,  0.38, 0.58), ( 0.00,  0.36, 0.40), True, "leg_BK"),
            ("Knee_BK",  "Hip_BK",   ( 0.00,  0.36, 0.40), ( 0.00,  0.60, 0.20), True, "leg_BK"),
            ("Ankle_BK", "Knee_BK",  ( 0.00,  0.60, 0.20), ( 0.00,  0.68, 0.08), True, "leg_BK"),
            ("Foot_BK",  "Ankle_BK", ( 0.00,  0.68, 0.08), ( 0.00,  0.72, 0.02), True, "leg_BK"),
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
        elif zt.endswith("_FL"):
            compat[(x < -0.04) | (y > 0.08), j] = 0.02
        elif zt.endswith("_FR"):
            compat[(x > 0.04) | (y > 0.08), j] = 0.02
        elif zt.endswith("_BK"):
            compat[y < -0.04, j] = 0.02

        if species_id == "tripode_espelho_silica":
            if zt.startswith("leg_"):
                compat[z > 0.88, j] = 0.02
            elif zt in ("eye", "eye_frame", "lid_t", "lid_b"):
                compat[(y > -0.14) | (z < 0.96) | (z > 1.62) | (np.abs(x) > 0.34), j] = 0.02
            elif zt == "top":
                compat[z < 1.38, j] = 0.04
            elif zt.startswith("side_"):
                compat[(z < 0.90) | (z > 1.72) | (np.abs(x) < 0.16), j] = 0.04
            elif zt.startswith("back"):
                compat[(y < 0.04) | (z < 0.86), j] = 0.04
            elif zt == "core":
                compat[z < 0.64, j] = 0.05

        elif species_id == "balanca_calice_oraculo":
            if zt.startswith("orb_"):
                compat[z < 1.50, j] = 0.02
                compat[np.abs(x) < 0.24, j] = 0.02
            elif zt.startswith("chal_") or zt.startswith("arm_"):
                compat[(z < 1.24) | (np.abs(x) < 0.12), j] = 0.03
            elif zt.startswith("tent_"):
                compat[z > 0.42, j] = 0.02
            elif zt == "crown":
                compat[(z < 1.38) | (np.abs(x) > 0.22), j] = 0.04
            elif zt == "core":
                compat[(z > 1.34) | (z < 0.24) | (np.abs(x) > 0.34), j] = 0.08

        elif species_id == "peao_litoide_orbita_ocular":
            if zt.startswith("leg_"):
                compat[z > 0.58, j] = 0.02
            elif zt.startswith("eye_") or zt == "ring":
                compat[(z < 1.28) | (z > 1.60), j] = 0.02
            elif zt == "dome":
                compat[z < 1.48, j] = 0.03
            elif zt == "belly":
                compat[(y > -0.05) | (z < 0.48) | (z > 1.28), j] = 0.04
            elif zt == "back":
                compat[(y < 0.05) | (z < 0.48) | (z > 1.28), j] = 0.04
            elif zt.startswith("flank_"):
                compat[(np.abs(x) < 0.14) | (z < 0.48) | (z > 1.28), j] = 0.04

        elif species_id == "fole_duna_vidro_sussurrante":
            if zt.startswith("leg_"):
                compat[z > 0.68, j] = 0.02
            elif zt.startswith("pipe_"):
                compat[z < 1.54, j] = 0.02
            elif zt == "collar":
                compat[(z < 1.48) | (z > 1.72), j] = 0.04
            elif zt == "bel1":
                compat[(z < 0.58) | (z > 1.02), j] = 0.05
            elif zt == "bel2":
                compat[(z < 0.82) | (z > 1.26), j] = 0.05
            elif zt == "bel3":
                compat[(z < 1.06) | (z > 1.48), j] = 0.05
            elif zt == "bel4":
                compat[(z < 1.28) | (z > 1.66), j] = 0.05
            elif zt.startswith("valve_"):
                compat[(z < 0.64) | (z > 1.56), j] = 0.04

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
        "tripode_espelho_silica": 0.068,
        "balanca_calice_oraculo": 0.060,
        "peao_litoide_orbita_ocular": 0.072,
        "fole_duna_vidro_sussurrante": 0.065,
    }
    sharpness = sharpness_map.get(species_id, 0.065)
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

    # --- 1. TRIPODE ESPELHO SILICA (26 bones: Tripod Mirror-Eye Disc Sentinel) ---
    if species_id == "tripode_espelho_silica":
        if clip_name == "Spawn":
            e = smoothstep(u)
            pop = pulse(u, 0.72, 0.24)
            wl("Pelvis", 0.0, 0.0, -0.34 * (1 - e) + 0.08 * pop)
            wr("Spine1", -14 * (1 - e), 0, 0)
            ws("MirrorEye", 0.35 + 0.65 * e + 0.22 * pop, 1.0, 0.35 + 0.65 * e + 0.22 * pop)
            wr("EyeLidTop", 22 * (1 - e) - 14 * pop, 0, 0)
            wr("EyeLidBot", -22 * (1 - e) + 14 * pop, 0, 0)
            for tag, sy in [("FL", 1), ("FR", 1), ("BK", -1)]:
                wr(f"Hip_{tag}", 22 * sy * (1 - e), 0, 0)
                wr(f"Knee_{tag}", -28 * sy * (1 - e), 0, 0)
        elif clip_name == "Idle":
            b1 = math.sin(two_pi * u)
            b2 = math.sin(two_pi * 2.0 * u)
            wl("Pelvis", 0.0, 0.0, 0.028 * b1)
            wr("Spine1", 2.5 * b1, 2.0 * b1, 5.5 * math.sin(two_pi * u))
            wr("MirrorEye", 4.0 * b2, 0, 10.0 * b1)
            es = 1.0 + 0.07 * (0.5 - 0.5 * math.cos(two_pi * 2.0 * u))
            ws("MirrorEye", es, es, es)
            wr("EyeLidTop", -5.0 * b2, 0, 0)
            wr("EyeLidBot", 5.0 * b2, 0, 0)
            wr("DiscSide_L", 0, -3.5 * b1, 0)
            wr("DiscSide_R", 0, 3.5 * b1, 0)
        elif clip_name == "Walk":
            # Mechanical tripod scuttling gait (in-place zero root XY drift!)
            p1 = math.sin(two_pi * u)
            c1 = math.cos(two_pi * u)
            p2 = math.sin(two_pi * 2.0 * u)
            wl("Pelvis", 0.02 * p1, 0.0, 0.055 * abs(p1))
            wr("Pelvis", 6.0 * p2, 7.0 * p1, 4.5 * p1)
            wr("Spine2", -4.0 * p2, -5.0 * p1, -6.0 * p1)
            lift_fl = max(0.0, c1)
            lift_fr = max(0.0, -c1)
            lift_bk = max(0.0, p2)
            wr("Hip_FL", 26 * p1, 0, 0)
            wr("Knee_FL", -26 * lift_fl, 0, 0)
            wr("Foot_FL", 16 * lift_fl, 0, 0)
            wr("Hip_FR", -26 * p1, 0, 0)
            wr("Knee_FR", -26 * lift_fr, 0, 0)
            wr("Foot_FR", 16 * lift_fr, 0, 0)
            wr("Hip_BK", -22 * p2, 0, 0)
            wr("Knee_BK", 24 * lift_bk, 0, 0)
            wr("Foot_BK", -16 * lift_bk, 0, 0)
        elif clip_name == "Attack":
            # Mirror gaze beam lunge forward!
            a = env_attack(u, 0.30, 0.50, 0.94)
            snap = pulse(u, 0.50, 0.16)
            wl("Pelvis", 0.0, -0.22 * max(0, a), 0.08 * snap - 0.06 * max(0, -a))
            wr("Spine1", 22 * a, 0, 0)
            wr("Spine2", 14 * snap, 0, 0)
            es = 1.0 + 0.32 * snap
            ws("MirrorEye", es, es, es)
            wr("EyeLidTop", -24 * snap, 0, 0)
            wr("EyeLidBot", 24 * snap, 0, 0)
            wr("Hip_FL", -20 * a, 0, 0)
            wr("Hip_FR", -20 * a, 0, 0)
            wr("Hip_BK", 26 * a, 0, 0)
        elif clip_name == "Defend":
            # Shutters eye lids tight & hunches tripod low!
            g = pulse(u, 0.45, 0.44)
            wl("Pelvis", 0.0, 0.06 * g, -0.24 * g)
            wr("Spine1", -10 * g, 0, 0)
            wr("EyeLidTop", 28 * g, 0, 0)
            wr("EyeLidBot", -28 * g, 0, 0)
            ws("MirrorEye", 1.0 - 0.28 * g, 1.0, 1.0 - 0.28 * g)
            wr("Hip_FL", 22 * g, 14 * g, 0)
            wr("Hip_FR", 22 * g, -14 * g, 0)
            wr("Hip_BK", -22 * g, 0, 0)
        elif clip_name == "CastMagic":
            # Rises tall, mirror eye widens pulsing silica reflection
            ch = pulse(u, 0.52, 0.42)
            vib = math.sin(u * 12 * math.pi) * ch
            wl("Pelvis", 0.0, 0.0, 0.14 * ch)
            wr("Spine1", -14 * ch, 0, 6 * vib)
            es = 1.0 + 0.38 * ch + 0.06 * vib
            ws("MirrorEye", es, es, es)
            wr("EyeLidTop", -26 * ch, 0, 0)
            wr("EyeLidBot", 26 * ch, 0, 0)
            wr("DiscSide_L", 0, -14 * ch, 0)
            wr("DiscSide_R", 0, 14 * ch, 0)
        elif clip_name == "Skill":
            # Refracting Mirage Flash — levitating recoil & mirror flare slam!
            wind = pulse(u, 0.22, 0.20)
            leap = pulse(u, 0.48, 0.18)
            slam = pulse(u, 0.72, 0.18)
            wl("Pelvis", 0.0, -0.10 * slam, -0.22 * wind + 0.44 * leap - 0.20 * slam)
            wr("Spine1", -18 * wind + 26 * slam, 0, 20 * math.sin(u * two_pi))
            es = 1.0 + 0.45 * (leap + slam)
            ws("MirrorEye", es, es, es)
            wr("Hip_FL", 30 * leap - 22 * slam, 0, 0)
            wr("Hip_FR", 30 * leap - 22 * slam, 0, 0)
            wr("Hip_BK", -30 * leap + 20 * slam, 0, 0)
        elif clip_name == "Death":
            # Shuts eye & collapses sideways onto disc rim (holds F42..F52)
            d = ease_in_out(min(1.0, u / 0.80))
            stagger = pulse(u, 0.22, 0.20)
            wl("Pelvis", 0.0, 0.08 * d, 0.06 * stagger - 0.48 * d)
            wr("Pelvis", 16 * d, 78 * d, 12 * d)
            wr("EyeLidTop", 32 * d, 0, 0)
            wr("EyeLidBot", -32 * d, 0, 0)
            ws("MirrorEye", 1.0 - 0.40 * d, 1.0, 1.0 - 0.40 * d)
            wr("Hip_FL", 24 * d, 18 * d, 0)
            wr("Hip_FR", 24 * d, -18 * d, 0)
            wr("Hip_BK", -28 * d, 0, 0)

    # --- 2. BALANCA CALICE ORACULO (28 bones: Hovering Oracle Scale w/ 2 Glowing Orbs) ---
    elif species_id == "balanca_calice_oraculo":
        tents = ["FL", "FR", "ML", "MR", "BL", "BR"]
        if clip_name == "Spawn":
            e = smoothstep(u)
            bloom = pulse(u, 0.72, 0.24)
            wl("Pelvis", 0.0, 0.0, -0.34 * (1 - e) + 0.14 * bloom)
            wr("ForkCore", 14 * (1 - e), 0, 28 * (1 - e))
            for side, s in [("L", 1), ("R", -1)]:
                wr(f"Shoulder_{side}", 0, 28 * s * (1 - e) - 12 * s * bloom, 0)
                os_ = 0.25 + 0.75 * e + 0.28 * bloom
                ws(f"Orb_{side}", os_, os_, os_)
        elif clip_name == "Idle":
            # Graceful oracle scale sway & levitation bob + counter-balancing orbs!
            b1 = math.sin(two_pi * u)
            b2 = math.sin(two_pi * 2.0 * u)
            wl("Pelvis", 0.018 * b1, 0.0, 0.078 * b2)
            wr("Pelvis", 3.0 * b2, 5.0 * b1, 4.0 * b1)
            wr("ForkCore", -3.0 * b2, -9.0 * b1, 0)
            for side, s in [("L", 1), ("R", -1)]:
                wr(f"Shoulder_{side}", 0, 6.0 * s * b1, 0)
                wl(f"Orb_{side}", 0.0, 0.0, 0.042 * s * b1)
                os_ = 1.0 + 0.12 * (0.5 - 0.5 * math.cos(two_pi * 2.0 * u + (0.0 if s > 0 else math.pi)))
                ws(f"Orb_{side}", os_, os_, os_)
            for idx, tid in enumerate(tents):
                ph = idx * (two_pi / 6.0)
                wr(f"Tent_{tid}", 10.0 * math.sin(two_pi * u + ph), 8.0 * math.cos(two_pi * u + ph), 0)
                wr(f"TentTip_{tid}", 12.0 * math.sin(two_pi * u + ph + 0.8), 0, 0)
        elif clip_name == "Walk":
            # Hover-gliding forward tilted oracle scale with trailing skirt tendrils
            p1 = math.sin(two_pi * u)
            c1 = math.cos(two_pi * u)
            p2 = math.sin(two_pi * 2.0 * u)
            wl("Pelvis", 0.025 * p1, 0.0, 0.085 * abs(p1))
            wr("Pelvis", 12.0, 6.0 * p1, 5.0 * p1)
            wr("ForkCore", -6.0, -8.0 * p1, -6.0 * p1)
            for side, s in [("L", 1), ("R", -1)]:
                wl(f"Orb_{side}", 0.0, -0.02 * abs(p1), 0.04 * s * p1)
                ws(f"Orb_{side}", 1.0 + 0.10 * abs(p1), 1.0 + 0.10 * abs(p1), 1.0 + 0.10 * abs(p1))
            for idx, tid in enumerate(tents):
                ph = idx * (two_pi / 6.0)
                wr(f"Tent_{tid}", 18.0 + 10.0 * math.sin(two_pi * u + ph), 6.0 * c1, 0)
                wr(f"TentTip_{tid}", 14.0 + 8.0 * math.sin(two_pi * u + ph + 0.7), 0, 0)
        elif clip_name == "Attack":
            # Tilts scale forward hurling twin orb judgment!
            a = env_attack(u, 0.30, 0.48, 0.94)
            snap = pulse(u, 0.48, 0.16)
            wl("Pelvis", 0.0, -0.20 * max(0, a), 0.08 * snap - 0.06 * max(0, -a))
            wr("Spine2", 22 * a, 0, 0)
            for side, s in [("L", 1), ("R", -1)]:
                wr(f"Shoulder_{side}", -24 * snap, -14 * s * snap, 0)
                wl(f"Orb_{side}", 0.0, -0.08 * snap, 0.05 * snap)
                os_ = 1.0 + 0.28 * snap
                ws(f"Orb_{side}", os_, os_, os_)
        elif clip_name == "Defend":
            # Draws both chalices & orbs inward above core forming oracle ward
            g = pulse(u, 0.45, 0.44)
            wl("Pelvis", 0.0, 0.06 * g, -0.14 * g)
            wr("Spine1", -8 * g, 0, 0)
            for side, s in [("L", 1), ("R", -1)]:
                wr(f"Shoulder_{side}", 0, 26 * s * g, 0)
                wr(f"Chalice_{side}", 0, 18 * s * g, 0)
                ws(f"Orb_{side}", 1.0 - 0.18 * g, 1.0 - 0.18 * g, 1.0 - 0.18 * g)
            for tid in tents:
                wr(f"Tent_{tid}", -14 * g, 0, 0)
        elif clip_name == "CastMagic":
            # Tips balance violently left-to-right channeling both orbs skyward!
            ch = pulse(u, 0.52, 0.42)
            rock = math.sin(u * 4.0 * math.pi) * ch
            wl("Pelvis", 0.0, 0.0, 0.18 * ch)
            wr("ForkCore", -10 * ch, 18 * rock, 0)
            for side, s in [("L", 1), ("R", -1)]:
                wr(f"Shoulder_{side}", 0, -18 * s * ch, 0)
                wl(f"Orb_{side}", 0.0, 0.0, 0.12 * ch + 0.06 * s * rock)
                os_ = 1.0 + 0.36 * ch
                ws(f"Orb_{side}", os_, os_, os_)
        elif clip_name == "Skill":
            # Judgement of the Scales — soaring spin & dual orb detonation slam!
            wind = pulse(u, 0.24, 0.20)
            rise = pulse(u, 0.50, 0.18)
            slam = pulse(u, 0.74, 0.18)
            wl("Pelvis", 0.0, -0.12 * slam, -0.16 * wind + 0.40 * rise - 0.24 * slam)
            wr("Spine2", -18 * wind + 26 * slam, 0, 32 * math.sin(u * two_pi))
            for side, s in [("L", 1), ("R", -1)]:
                wr(f"Shoulder_{side}", 0, -24 * s * rise + 22 * s * slam, 0)
                os_ = 1.0 + 0.42 * (rise + slam)
                ws(f"Orb_{side}", os_, os_, os_)
        elif clip_name == "Death":
            # Drops from hover, topples sideways with orbs dimming (holds F42..F52)
            d = ease_in_out(min(1.0, u / 0.80))
            stagger = pulse(u, 0.22, 0.20)
            wl("Pelvis", 0.0, 0.08 * d, 0.06 * stagger - 0.46 * d)
            wr("Pelvis", 18 * d, 78 * d, 14 * d)
            for side, s in [("L", 1), ("R", -1)]:
                ws(f"Orb_{side}", 1.0 - 0.42 * d, 1.0 - 0.42 * d, 1.0 - 0.42 * d)
                wr(f"Shoulder_{side}", 0, 18 * s * d, 0)
            for tid in tents:
                wr(f"Tent_{tid}", 24 * d, 0, 0)

    # --- 3. PEAO LITOIDE ORBITA OCULAR (26 bones: Stone Pawn Biped w/ Ring of Eyes) ---
    elif species_id == "peao_litoide_orbita_ocular":
        eyes = ["Eye_F", "Eye_FL", "Eye_FR", "Eye_BL", "Eye_BR"]
        if clip_name == "Spawn":
            e = smoothstep(u)
            pop = pulse(u, 0.72, 0.24)
            wl("Pelvis", 0.0, 0.0, -0.26 * (1 - e))
            ws("Spine1", 1.0 + 0.05 * pop, 1.0 + 0.05 * pop, 0.85 + 0.15 * e + 0.06 * pop)
            wr("EyeOrbitRing", 0, 0, 36 * (1 - e))
            for en in eyes:
                es = 0.55 + 0.45 * e + 0.20 * pop
                ws(en, es, es, es)
        elif clip_name == "Idle":
            b1 = math.sin(two_pi * u)
            b2 = math.sin(two_pi * 2.0 * u)
            wl("Pelvis", 0.0, 0.0, 0.024 * b1)
            wr("Spine1", 3.5 * b1, 2.0 * b1, 0)
            # Creepy slow oscillating eye-ring scan!
            wr("EyeOrbitRing", 0, 0, 18.0 * math.sin(two_pi * u))
            wr("HeadDome", -3.0 * b1, 2.5 * b2, -10.0 * b1)
            for idx, en in enumerate(eyes):
                es = 1.0 + 0.12 * (0.5 - 0.5 * math.cos(two_pi * 2.0 * u + idx * 1.1))
                ws(en, es, es, es)
        elif clip_name == "Walk":
            # Heavy waddling stone pawn stride (in-place zero root XY drift!)
            p1 = math.sin(two_pi * u)
            c1 = math.cos(two_pi * u)
            p2 = math.sin(two_pi * 2.0 * u)
            wl("Pelvis", 0.036 * p1, 0.0, 0.048 * abs(p1))
            wr("Pelvis", 5.0 * p2, 8.5 * p1, 6.0 * p1)
            wr("Spine2", -4.0 * p2, -6.5 * p1, -8.0 * p1)
            wr("EyeOrbitRing", 0, 0, 14.0 * p1)
            for side, s in [("L", 1), ("R", -1)]:
                lift = max(0.0, s * c1)
                wr(f"Hip_{side}", 26 * s * p1, 0, 0)
                wr(f"Knee_{side}", -24 * lift, 0, 0)
                wr(f"Ankle_{side}", 16 * lift, 0, 0)
                wr(f"Toe_{side}", 18 * lift, 0, 0)
        elif clip_name == "Attack":
            # Heavy belly-ram headbutt!
            a = env_attack(u, 0.30, 0.48, 0.94)
            snap = pulse(u, 0.48, 0.16)
            wl("Pelvis", 0.0, -0.22 * max(0, a), 0.06 * snap - 0.06 * max(0, -a))
            wr("Spine1", 22 * a, 0, 0)
            wr("BellyFront", 12 * snap, 0, 0)
            ws("BellyFront", 1.0 + 0.14 * snap, 1.0 + 0.14 * snap, 1.0 + 0.08 * snap)
            for en in eyes:
                ws(en, 1.0 + 0.25 * snap, 1.0 + 0.25 * snap, 1.0 + 0.25 * snap)
            for side in ("L", "R"):
                wr(f"Hip_{side}", -20 * a, 0, 0)
        elif clip_name == "Defend":
            # Squats solidly into stone shell & pulls eye ring down!
            g = pulse(u, 0.45, 0.44)
            wl("Pelvis", 0.0, 0.04 * g, -0.18 * g)
            ws("Spine1", 1.0 + 0.10 * g, 1.0 + 0.10 * g, 0.90 + 0.10 * (1 - g))
            wl("HeadDome", 0.0, 0.0, -0.06 * g)
            for en in eyes:
                ws(en, 1.0 - 0.22 * g, 1.0 - 0.22 * g, 1.0 - 0.22 * g)
            for side, s in [("L", 1), ("R", -1)]:
                wr(f"Hip_{side}", 16 * g, 10 * s * g, 0)
        elif clip_name == "CastMagic":
            # Orbital Gaze Frenzy — eye ring rotates fast & flares!
            ch = pulse(u, 0.52, 0.42)
            vib = math.sin(u * 10 * math.pi) * ch
            wl("Pelvis", 0.0, 0.0, 0.08 * ch)
            wr("EyeOrbitRing", 0, 0, 68 * math.sin(u * two_pi) * ch)
            wr("HeadDome", -12 * ch + 4 * vib, 0, 0)
            for en in eyes:
                ws(en, 1.0 + 0.36 * ch, 1.0 + 0.36 * ch, 1.0 + 0.36 * ch)
        elif clip_name == "Skill":
            # Stone Pawn Seismic Hop & Omni-Eye Flash!
            wind = pulse(u, 0.22, 0.20)
            leap = pulse(u, 0.48, 0.18)
            slam = pulse(u, 0.72, 0.18)
            wl("Pelvis", 0.0, 0.0, -0.18 * wind + 0.46 * leap - 0.20 * slam)
            ws("BellyFront", 1.0 + 0.18 * slam, 1.0 + 0.18 * slam, 1.0 + 0.10 * leap)
            wr("EyeOrbitRing", 0, 0, 52 * math.sin(u * two_pi))
            for en in eyes:
                ws(en, 1.0 + 0.42 * slam, 1.0 + 0.42 * slam, 1.0 + 0.42 * slam)
            for side in ("L", "R"):
                wr(f"Hip_{side}", 28 * leap - 20 * slam, 0, 0)
        elif clip_name == "Death":
            # Rolls sideways like a toppled stone chess pawn! (holds F42..F52)
            d = ease_in_out(min(1.0, u / 0.80))
            stagger = pulse(u, 0.22, 0.20)
            wl("Pelvis", 0.0, 0.10 * d, 0.05 * stagger - 0.42 * d)
            wr("Pelvis", 14 * d, 82 * d, 18 * d)
            for en in eyes:
                ws(en, 1.0 - 0.42 * d, 1.0 - 0.42 * d, 1.0 - 0.42 * d)
            for side, s in [("L", 1), ("R", -1)]:
                wr(f"Hip_{side}", 22 * d, 18 * s * d, 0)

    # --- 4. FOLE DUNA VIDRO SUSSURRANTE (30 bones: Apex Bellows Organ Tripod) ---
    elif species_id == "fole_duna_vidro_sussurrante":
        bellows = ["Bellows1", "Bellows2", "Bellows3", "Bellows4"]
        pipes = ["Pipe_F", "Pipe_B", "Pipe_L", "Pipe_R"]
        valves = ["Valve_FL", "Valve_FR", "Valve_BK"]
        if clip_name == "Spawn":
            e = smoothstep(u)
            blast = pulse(u, 0.72, 0.24)
            wl("Pelvis", 0.0, 0.0, -0.30 * (1 - e))
            for i, bn in enumerate(bellows):
                bs = 0.78 + 0.22 * e + 0.10 * blast
                ws(bn, bs, bs, 0.82 + 0.18 * e + 0.12 * blast)
            for pn in pipes:
                ps = 0.65 + 0.35 * e + 0.24 * blast
                ws(pn, 1.0 + 0.10 * blast, 1.0 + 0.10 * blast, ps)
        elif clip_name == "Idle":
            # Deep rhythmic accordion breathing + phased pipe organ shimmer!
            b1 = math.sin(two_pi * u)
            b2 = math.sin(two_pi * 2.0 * u)
            wl("Pelvis", 0.0, 0.0, 0.025 * b1)
            for i, bn in enumerate(bellows):
                ph = i * 0.55
                w = math.sin(two_pi * u - ph)
                ws(bn, 1.0 + 0.065 * w, 1.0 + 0.065 * w, 1.0 + 0.045 * w)
                wr(bn, 2.5 * w, 2.0 * math.cos(two_pi * u - ph), 0)
            for i, pn in enumerate(pipes):
                pw = 0.5 - 0.5 * math.cos(two_pi * 2.0 * u + i * 1.4)
                ws(pn, 1.0 + 0.08 * pw, 1.0 + 0.08 * pw, 1.0 + 0.14 * pw)
                wr(pn, 4.5 * math.sin(two_pi * u + i * 1.1), 0, 0)
            for vn in valves:
                ws(vn, 1.0 + 0.06 * b2, 1.0 + 0.06 * b2, 1.0)
        elif clip_name == "Walk":
            # Heavy apex tripod bellows march (in-place zero root XY drift!)
            p1 = math.sin(two_pi * u)
            c1 = math.cos(two_pi * u)
            p2 = math.sin(two_pi * 2.0 * u)
            wl("Pelvis", 0.025 * p1, 0.0, 0.058 * abs(p1))
            wr("Pelvis", 5.5 * p2, 6.5 * p1, 4.5 * p1)
            for i, bn in enumerate(bellows):
                ws(bn, 1.0 + 0.05 * p2, 1.0 + 0.05 * p2, 1.0 - 0.04 * abs(p1))
                wr(bn, -2.5 * p2, -3.0 * p1, 0)
            lift_fl = max(0.0, c1)
            lift_fr = max(0.0, -c1)
            lift_bk = max(0.0, p2)
            wr("Hip_FL", 28 * p1, 0, 0)
            wr("Knee_FL", -26 * lift_fl, 0, 0)
            wr("Foot_FL", 16 * lift_fl, 0, 0)
            wr("Hip_FR", -28 * p1, 0, 0)
            wr("Knee_FR", -26 * lift_fr, 0, 0)
            wr("Foot_FR", 16 * lift_fr, 0, 0)
            wr("Hip_BK", -24 * p2, 0, 0)
            wr("Knee_BK", 24 * lift_bk, 0, 0)
            wr("Foot_BK", -16 * lift_bk, 0, 0)
        elif clip_name == "Attack":
            # Violent bellows compression -> whistling forward sonic gust lunge!
            a = env_attack(u, 0.32, 0.50, 0.94)
            snap = pulse(u, 0.50, 0.16)
            wl("Pelvis", 0.0, -0.20 * max(0, a), 0.08 * snap - 0.06 * max(0, -a))
            wr("Bellows2", 18 * a, 0, 0)
            for bn in bellows:
                ws(bn, 1.0 + 0.14 * max(0, -a) - 0.08 * snap, 1.0 + 0.14 * max(0, -a) - 0.08 * snap, 1.0 + 0.12 * snap)
            for pn in pipes:
                wr(pn, -22 * snap, 0, 0)
                ws(pn, 1.0 + 0.18 * snap, 1.0 + 0.18 * snap, 1.0 + 0.28 * snap)
            wr("Hip_FL", -18 * a, 0, 0)
            wr("Hip_FR", -18 * a, 0, 0)
            wr("Hip_BK", 22 * a, 0, 0)
        elif clip_name == "Defend":
            # Compresses accordion rings tightly low into braced tripod dome!
            g = pulse(u, 0.45, 0.44)
            wl("Pelvis", 0.0, 0.04 * g, -0.24 * g)
            for bn in bellows:
                ws(bn, 1.0 + 0.12 * g, 1.0 + 0.12 * g, 0.86 + 0.14 * (1 - g))
            for pn in pipes:
                ws(pn, 0.92, 0.92, 0.84 + 0.16 * (1 - g))
            wr("Hip_FL", 20 * g, 14 * g, 0)
            wr("Hip_FR", 20 * g, -14 * g, 0)
            wr("Hip_BK", -20 * g, 0, 0)
        elif clip_name == "CastMagic":
            # Inflates bellows & blasts vibrating harmonic resonance from 4 organ pipes!
            ch = pulse(u, 0.52, 0.42)
            vib = math.sin(u * 14 * math.pi) * ch
            wl("Pelvis", 0.0, 0.0, 0.10 * ch)
            for i, bn in enumerate(bellows):
                bs = 1.0 + 0.18 * ch + 0.05 * vib
                ws(bn, bs, bs, 1.0 + 0.12 * ch)
            for i, pn in enumerate(pipes):
                ws(pn, 1.0 + 0.20 * ch, 1.0 + 0.20 * ch, 1.0 + 0.36 * ch + 0.08 * vib)
                wr(pn, 10 * vib, 8 * vib, 0)
            for vn in valves:
                ws(vn, 1.0 + 0.22 * ch, 1.0 + 0.22 * ch, 1.0 + 0.10 * ch)
        elif clip_name == "Skill":
            # Apex Dune-Bellows Symphony Slam — inflate, leap, slam, expel shockwave!
            wind = pulse(u, 0.24, 0.20)
            leap = pulse(u, 0.48, 0.18)
            slam = pulse(u, 0.72, 0.18)
            wl("Pelvis", 0.0, -0.10 * slam, -0.22 * wind + 0.46 * leap - 0.24 * slam)
            for bn in bellows:
                ws(bn, 1.0 + 0.22 * wind - 0.10 * slam, 1.0 + 0.22 * wind - 0.10 * slam, 1.0 + 0.14 * leap - 0.12 * slam)
            for pn in pipes:
                ws(pn, 1.0 + 0.24 * slam, 1.0 + 0.24 * slam, 1.0 + 0.42 * slam)
                wr(pn, -26 * slam, 0, 0)
            wr("Hip_FL", 32 * leap - 24 * slam, 0, 0)
            wr("Hip_FR", 32 * leap - 24 * slam, 0, 0)
            wr("Hip_BK", -32 * leap + 22 * slam, 0, 0)
        elif clip_name == "Death":
            # Bellows deflate & tip heavily over onto side (holds F42..F52)
            d = ease_in_out(min(1.0, u / 0.80))
            stagger = pulse(u, 0.22, 0.20)
            wl("Pelvis", 0.0, 0.08 * d, 0.06 * stagger - 0.46 * d)
            wr("Pelvis", 16 * d, 76 * d, 14 * d)
            for bn in bellows:
                ws(bn, 1.0 - 0.18 * d, 1.0 - 0.18 * d, 1.0 - 0.26 * d)
            for pn in pipes:
                ws(pn, 1.0 - 0.22 * d, 1.0 - 0.22 * d, 1.0 - 0.34 * d)
            wr("Hip_FL", 26 * d, 18 * d, 0)
            wr("Hip_FR", 26 * d, -18 * d, 0)
            wr("Hip_BK", -28 * d, 0, 0)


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

    n_tris = len(me_obj.data.polygons)
    assert TRIS_MIN <= n_tris <= TRIS_MAX, f"{species_id}: tris {n_tris} out of [{TRIS_MIN},{TRIS_MAX}]!"

    co = np.empty(len(me_obj.data.vertices) * 3, dtype=np.float32)
    me_obj.data.vertices.foreach_get("co", co)
    nans = int(np.isnan(co).sum() + np.isinf(co).sum())
    assert nans == 0, f"{species_id}: FBX contains {nans} NaNs/Infs!"

    bm = bmesh.new()
    bm.from_mesh(me_obj.data)
    e_cnt = len(bm.edges)
    bnd = sum(1 for e in bm.edges if len(e.link_faces) == 1)
    bnd_pct = round(100.0 * bnd / max(1, e_cnt), 3)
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
        assert md <= 0.001, f"{species_id}/{cn}: round-trip seam {md:.6f} > 0.001!"

    # Also verify Root XY zero drift on Walk!
    walk_act = bpy.data.actions[take_map["Walk"]]
    arm.animation_data.action = walk_act
    f0, f1 = int(round(walk_act.frame_range[0])), int(round(walk_act.frame_range[1]))
    root_pb = pb_map.get("Root")
    max_root_xy = 0.0
    if root_pb:
        for f in range(f0, f1 + 1):
            bpy.context.scene.frame_set(f)
            bpy.context.view_layer.update()
            hd = root_pb.head
            max_root_xy = max(max_root_xy, math.hypot(hd.x, hd.y))
    assert max_root_xy <= 1e-4, f"{species_id}/Walk: Root XY drift {max_root_xy:.6f}!"

    size_bytes = os.path.getsize(fbx_path)
    assert size_bytes > 200_000, f"{species_id}: FBX too small ({size_bytes} bytes)"

    return {
        "bones": len(arm.data.bones),
        "tris": n_tris,
        "verts": len(me_obj.data.vertices),
        "bnd_edges": bnd,
        "bnd_pct": bnd_pct,
        "nans": nans,
        "loose_verts": loose_v,
        "unweighted": n_unweighted,
        "max_weights": max_weights,
        "walk_root_xy_drift": round(float(max_root_xy), 6),
        "fbx_bytes": size_bytes,
        "take_map": take_map,
        "frame_ranges": frame_ranges,
        "rt_seams": {k: round(float(v), 6) for k, v in rt_seams.items()},
        "bbox_size": [round(float(x), 3) for x in me_obj.dimensions],
    }


# ---------------------------------------------------------------------------
# Cycles CPU Studio Portrait & QA Contact Sheet Renderer (use_denoising=False)
# ---------------------------------------------------------------------------
def setup_cycles_qa_scene(mesh_obj, res=300, samples=10):
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.use_denoising = False
    scene.cycles.samples = samples
    scene.cycles.use_adaptive_sampling = True
    scene.cycles.max_bounces = 4
    scene.cycles.diffuse_bounces = 2
    scene.cycles.glossy_bounces = 2
    scene.render.resolution_x = res
    scene.render.resolution_y = res
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = "PNG"
    scene.view_settings.view_transform = "Standard"

    world = bpy.data.worlds.new("QAWorld")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs[0].default_value = (0.045, 0.055, 0.078, 1.0)
        bg.inputs[1].default_value = 1.0

    def add_light(name, loc, target, energy, color, size=2.4):
        ld = bpy.data.lights.new(name, type="AREA")
        ld.energy = energy
        ld.color = color
        ld.size = size
        lo = bpy.data.objects.new(name, ld)
        lo.location = Vector(loc)
        lo.rotation_euler = (Vector(target) - Vector(loc)).normalized().to_track_quat("-Z", "Y").to_euler()
        bpy.context.collection.objects.link(lo)

    add_light("Key",  (2.8, -3.0, 3.0), (0, 0, 1.0), 220, (1.0, 0.96, 0.90))
    add_light("Fill", (-2.6, -2.2, 1.8), (0, 0, 0.9), 115, (0.72, 0.86, 1.0))
    add_light("Rim",  (0.2, 2.8, 2.6), (0, 0, 1.1), 210, (0.90, 0.88, 1.0))

    bb = [mesh_obj.matrix_world @ Vector(c) for c in mesh_obj.bound_box]
    mn = Vector((min(v.x for v in bb), min(v.y for v in bb), min(v.z for v in bb)))
    mx = Vector((max(v.x for v in bb), max(v.y for v in bb), max(v.z for v in bb)))
    center = (mn + mx) * 0.5
    radius = max(mx.x - mn.x, mx.y - mn.y, mx.z - mn.z) * 0.5

    cam_d = bpy.data.cameras.new("QACam")
    cam_d.lens = 42.0
    cam = bpy.data.objects.new("QACam", cam_d)
    bpy.context.collection.objects.link(cam)
    dist = max(2.2, radius * 3.10)
    cam.location = center + Vector((dist * 0.62, -dist * 0.78, dist * 0.28))
    cam.rotation_euler = (center - cam.location).normalized().to_track_quat("-Z", "Y").to_euler()
    scene.camera = cam
    return cam, center, dist, mn, mx


def draw_skeleton_overlay(img_path, arm_obj, cam, res=300):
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
        draw.ellipse([x1 - 2, y1 - 2, x1 + 2, y1 + 2], fill=(255, 110, 140, 235))

    out = Image.alpha_composite(im, ov).convert("RGB")
    out.save(img_path)


def render_studio_portrait(species_id, arm_obj, mesh_obj, cam, mn, mx):
    os.makedirs(PORTRAITS_OUT, exist_ok=True)
    scene = bpy.context.scene
    arm_obj.animation_data.use_nla = False
    arm_obj.animation_data.action = None
    reset_all_pose({pb.name: pb for pb in arm_obj.pose.bones})
    bpy.context.scene.frame_set(0)
    bpy.context.view_layer.update()

    # Bust framing tuned per Phase 5 creature silhouette
    focus_map = {
        "tripode_espelho_silica":      (Vector((0.0, -0.10, 1.24)), Vector((0.88, -2.28, 1.48)), 44.0),
        "balanca_calice_oraculo":      (Vector((0.0,  0.00, 1.38)), Vector((0.92, -2.42, 1.62)), 42.0),
        "peao_litoide_orbita_ocular":  (Vector((0.0, -0.06, 1.26)), Vector((0.84, -2.18, 1.50)), 44.0),
        "fole_duna_vidro_sussurrante": (Vector((0.0, -0.04, 1.22)), Vector((1.02, -2.54, 1.56)), 42.0),
    }
    tgt, loc, lens = focus_map[species_id]
    cam.data.lens = lens
    cam.location = loc
    cam.rotation_euler = (tgt - cam.location).normalized().to_track_quat("-Z", "Y").to_euler()

    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.use_denoising = False
    scene.cycles.samples = 20
    scene.render.resolution_x = PORTRAIT_SIZE
    scene.render.resolution_y = PORTRAIT_SIZE
    scene.render.film_transparent = True
    out_p = os.path.join(PORTRAITS_OUT, f"pm_{species_id}.png")
    scene.render.filepath = out_p
    bpy.ops.render.render(write_still=True)
    scene.render.film_transparent = False
    print(f"  [PORTRAIT] Saved {out_p} ({PORTRAIT_SIZE}x{PORTRAIT_SIZE}, Cycles CPU no-denoise)", flush=True)
    return out_p


def render_species_qa_row(species_id, arm_obj, mesh_obj, do_portrait=True):
    os.makedirs(QA_TILES_DIR, exist_ok=True)
    res = 280
    cam, center, dist, mn, mx = setup_cycles_qa_scene(mesh_obj, res=res, samples=10)
    pb_map = {pb.name: pb for pb in arm_obj.pose.bones}
    arm_obj.animation_data.use_nla = False

    if do_portrait:
        render_studio_portrait(species_id, arm_obj, mesh_obj, cam, mn, mx)

    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.use_denoising = False
    scene.cycles.samples = 10
    scene.render.resolution_x = res
    scene.render.resolution_y = res
    cam.data.lens = 42.0
    scene.render.film_transparent = False

    # 8 QA columns required by brief: Skeleton X-ray + Idle + Walk + Attack + Defend + CastMagic + Skill + Death
    poses = [
        ("Skeleton",  None,        0),
        ("Idle",      "Idle",      22),
        ("Walk",      "Walk",      12),
        ("Attack",    "Attack",    16),
        ("Defend",    "Defend",    16),
        ("CastMagic", "CastMagic", 25),
        ("Skill",     "Skill",     36),
        ("Death",     "Death",     46),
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

        deps = bpy.context.evaluated_depsgraph_get()
        me_eval = mesh_obj.evaluated_get(deps)
        ev_bb = [me_eval.matrix_world @ Vector(c) for c in me_eval.bound_box]
        ev_mn = Vector((min(v.x for v in ev_bb), min(v.y for v in ev_bb), min(v.z for v in ev_bb)))
        ev_mx = Vector((max(v.x for v in ev_bb), max(v.y for v in ev_bb), max(v.z for v in ev_bb)))
        ev_ctr = (ev_mn + ev_mx) * 0.5
        ev_rad = max(ev_mx.x - ev_mn.x, ev_mx.y - ev_mn.y, ev_mx.z - ev_mn.z) * 0.5
        if label == "Death":
            use_ctr = ev_ctr
            use_dist = max(dist * 1.15, ev_rad * 3.45)
        else:
            use_ctr = center.lerp(ev_ctr, 0.35)
            use_dist = max(dist * 1.08, ev_rad * 3.25)

        cam.location = use_ctr + Vector((use_dist * 0.62, -use_dist * 0.78, use_dist * 0.28))
        cam.rotation_euler = (use_ctr - cam.location).normalized().to_track_quat("-Z", "Y").to_euler()

        tp = os.path.join(QA_TILES_DIR, f"{species_id}_{label}.png")
        scene.render.filepath = tp
        bpy.ops.render.render(write_still=True)

        if label == "Skeleton":
            draw_skeleton_overlay(tp, arm_obj, cam, res=res)
        tile_paths.append((label, tp))

    arm_obj.animation_data.action = None
    arm_obj.animation_data.use_nla = True
    return tile_paths


def assemble_qa_sheet(all_rows):
    cols = ["Skeleton X-Ray", "Idle", "Walk (mid)", "Attack (impact)", "Defend (brace)", "CastMagic", "Skill (peak)", "Death (hold)"]
    tw, th = 280, 280
    pad_l = 282
    pad_t = 54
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
        draw.text((x, 27), cname, fill=(140, 225, 255), font=font_hdr, anchor="mm")

    for ri, (sid, stats, em_mode, em_pct, tile_paths) in enumerate(all_rows):
        y0 = pad_t + ri * th
        draw.rectangle([0, y0, pad_l - 2, y0 + th - 2], fill=(20, 26, 38))
        draw.text((12, y0 + 52), f"pm_{sid}", fill=(245, 248, 255), font=font_lbl)
        draw.text((12, y0 + 84), f"Bones: {stats['bones']}", fill=(160, 220, 255), font=font_sub)
        draw.text((12, y0 + 104), f"Tris: {stats['tris']} ({stats['verts']}v)", fill=(160, 220, 255), font=font_sub)
        draw.text((12, y0 + 124), f"Bnd%: {stats['bnd_pct']:.3f}%  Loose: {stats['loose_verts']}", fill=(160, 255, 190), font=font_sub)
        draw.text((12, y0 + 144), f"FBX: {stats['fbx_bytes'] / 1e6:.2f} MB", fill=(160, 255, 190), font=font_sub)
        max_s = max(stats["rt_seams"].values())
        draw.text((12, y0 + 164), f"Seam max: {max_s:.6f}", fill=(160, 255, 190), font=font_sub)
        draw.text((12, y0 + 184), f"RootXY drift: {stats['walk_root_xy_drift']:.5f}", fill=(160, 255, 190), font=font_sub)
        draw.text((12, y0 + 204), f"Em: {em_mode} ({em_pct:.2f}%)", fill=(255, 210, 140), font=font_sub)
        draw.text((12, y0 + 224), f"MaxW/v: {stats['max_weights']} Unw: {stats['unweighted']}", fill=(160, 255, 190), font=font_sub)

        for ci, (_, tp) in enumerate(tile_paths):
            tile = Image.open(tp).convert("RGB")
            sheet.paste(tile, (pad_l + ci * tw, y0))
            draw.rectangle([pad_l + ci * tw, y0, pad_l + (ci + 1) * tw - 1, y0 + th - 1], outline=(40, 52, 72))

    os.makedirs(os.path.dirname(QA_OUT), exist_ok=True)
    sheet.save(QA_OUT)
    print(f"[QA] Saved Cycles contact sheet -> {QA_OUT} ({W}x{H})", flush=True)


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
    print(f"[GUID] Collected {len(used_guids)} existing GUIDs from Game/Assets/**/*.meta", flush=True)

    summary = []
    qa_rows = []
    for sid, zname, exp_bones, em_mode in target_species:
        t0 = time.time()
        print(f"\n========== BUILDING pm_{sid} ({zname}, {exp_bones} bones, em={em_mode}) ==========", flush=True)
        mesh_obj = load_clean_mesh(sid, zname, use_cache=args.use_cache)
        albedo_p, normal_p, rough_p, em_p, em_pct = build_textures_for_species(sid, zname, em_mode, mesh_obj)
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
                cam, _, _, mn, mx = setup_cycles_qa_scene(mesh_obj, res=PORTRAIT_SIZE, samples=20)
                render_studio_portrait(sid, arm_obj, mesh_obj, cam, mn, mx)

        fbx_path = os.path.join(MODELS_OUT, f"pm_{sid}.fbx")
        export_fbx(arm_obj, mesh_obj, fbx_path)
        stats = verify_fbx_roundtrip(fbx_path, sid, exp_bones)
        stats["emissive_pct"] = round(float(em_pct), 2)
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
            qa_rows.append((sid, stats, em_mode, em_pct, tiles))

        # Clean memory between species
        bpy.ops.wm.read_factory_settings(use_empty=True)
        gc.collect()

    if qa_rows:
        assemble_qa_sheet(qa_rows)

    summary_path = os.path.join(CACHE_DIR, "f59_rig_f5_summary.json")
    with open(summary_path, "w", encoding="utf-8") as f:
        json.dump({sid: st for sid, st in summary}, f, indent=2)

    print("\n========== SUMMARY ==========", flush=True)
    for sid, st in summary:
        print(f"pm_{sid}: bones={st['bones']} tris={st['tris']} verts={st['verts']} "
              f"bnd={st['bnd_pct']}% fbx={st['fbx_bytes']/1e6:.2f}MB seams={st['rt_seams']} "
              f"rootXY={st['walk_root_xy_drift']} nans={st['nans']} loose={st['loose_verts']} "
              f"maxW={st['max_weights']} em={st['emissive_mode']}({st['emissive_pct']}%) "
              f"fbx_guid={st['fbx_guid']}", flush=True)


if __name__ == "__main__":
    main()
