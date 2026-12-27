"""
Phase 7 (Fenda dos Destrocos) Wave-3 Rig, 8-Clip Animation, PBR Textures & Cycles Studio Portraits
Species (7):
  1. pm_quilha_ossaria_vacuo        (zip_04 GLB, 2M polys, Normal, Grounded,       27 bones, EXTRACTED emissive)
  2. pm_mola_abissal_ventosa        (zip_02 GLB,           Normal, Hovering 0.45m, 26 bones, NATIVE texture_emissive.png)
  3. pm_vertebra_catedral_ambulante (zip_13 GLB,           Elite,  Grounded,       29 bones, EXTRACTED emissive)
  4. pm_saco_barometro_vacuo        (zip_15 GLB,           Normal, Floating3D 0.95m, 26 bones, NATIVE texture_emissive.png)
  5. pm_fenda_mandibula_tricefala   (zip_16 GLB,           Apex,   Grounded,       30 bones, EXTRACTED emissive)
  6. pm_nodulo_ancora_obsidiana     (zip_14 GLB,           Elite,  Floating3D 0.85m, 27 bones, NATIVE texture_emissive.png)
  7. pm_estrela_pilar_seis_lobulos  (zip_19 GLB,           Normal, Grounded,       30 bones, NATIVE texture_emissive.png)

Usage (Blender 4.0.2):
  blender --background --python Game/BlenderSource/Scripts/f59_rig_batch_f7.py -- [--use-cache] [--only <id>] [--skip-qa] [--skip-portraits]
"""
import sys
sys.path.append('/usr/lib/python3/dist-packages')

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
# Paths
# ---------------------------------------------------------------------------
REPO_ROOT = "/home/antigravity/maykecorrea/PlanetExplorer"
COORDINATOR_SCRATCH = "/home/antigravity/.gemini/jetski/brain/v1/default/jetski_remote_agents_3p_devbox/983b108c-e908-451b-a069-fa2ba65ec636"
EXTRACTED_DIR = "/tmp/m_f59_drive/extracted"
CACHE_DIR = "/tmp/m_f59_drive/cache/f7"
QA_TILES_DIR = os.path.join(CACHE_DIR, "qa_tiles")
QA_OUT = os.path.join(COORDINATOR_SCRATCH, "f59_rig_f7_qa.png")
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
QA_TILE_RES = 280
QA_SAMPLES = 6
PORTRAIT_SAMPLES = 16

# Exact 8 clips required by PlanetaryMonsterAnimRules & PlanetaryMonsterAnimationDriver.
# Idle is authored/pushed first into NLA so FBX re-import defaults to upright Idle frame 0.
CLIPS = [
    ("Idle",      0, 90, True),
    ("Spawn",     0, 45, False),
    ("Walk",      0, 48, True),
    ("Attack",    0, 32, False),
    ("Defend",    0, 36, False),
    ("CastMagic", 0, 48, False),
    ("Skill",     0, 54, False),
    ("Death",     0, 52, False),
]

# (species_id, zip_dir, expected_bones, emissive_mode, locomotion_kind)
SPECIES_LIST = [
    ("quilha_ossaria_vacuo",        "zip_04", 27, "extracted", "grounded"),
    ("mola_abissal_ventosa",        "zip_02", 26, "native",    "hover"),
    ("vertebra_catedral_ambulante", "zip_13", 29, "extracted", "grounded"),
    ("saco_barometro_vacuo",        "zip_15", 26, "native",    "float3d"),
    ("fenda_mandibula_tricefala",   "zip_16", 30, "extracted", "grounded"),
    ("nodulo_ancora_obsidiana",     "zip_14", 27, "native",    "float3d"),
    ("estrela_pilar_seis_lobulos",  "zip_19", 30, "native",    "grounded"),
]


# ---------------------------------------------------------------------------
# GUID & .meta Utilities (deterministic prefix pm_f59_f7:, zero collisions)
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
        g = hashlib.sha256(f"pm_f59_f7:{seed}:{i}".encode("utf-8")).hexdigest()[:32]
        if g not in used_guids:
            used_guids.add(g)
            return g
        i += 1


def deterministic_internal_id(seed, used_ids):
    i = 0
    while True:
        h = hashlib.sha256(f"pm_f59_f7_clip:{seed}:{i}".encode("utf-8")).digest()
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
    ordered_meta_clips = [
        ("Spawn",     0, 45, False),
        ("Idle",      0, 90, True),
        ("Walk",      0, 48, True),
        ("Attack",    0, 32, False),
        ("Defend",    0, 36, False),
        ("CastMagic", 0, 48, False),
        ("Skill",     0, 54, False),
        ("Death",     0, 52, False),
    ]
    for clip_name, first_f, last_f, is_loop in ordered_meta_clips:
        take_name = clip_name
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


def build_textures_for_species(species_id, zip_dir, em_mode, mesh_obj):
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
        real_em = os.path.join(EXTRACTED_DIR, zip_dir, "texture_emissive.png")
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

        if species_id == "quilha_ossaria_vacuo":
            # Crisp glowing slate-cyan lateral flank gills/vents + subtle snout rift slits
            def flank_vent_zone(co):
                in_side = (np.abs(co[:, 0]) > 0.13) & (co[:, 1] > -0.58) & (co[:, 1] < 0.36) & (co[:, 2] > 0.36) & (co[:, 2] < 0.72)
                return in_side.astype(np.float32)

            def snout_zone(co):
                in_head = (co[:, 1] < -0.54) & (co[:, 2] > 0.32) & (co[:, 2] < 0.66) & (np.abs(co[:, 0]) < 0.24)
                return in_head.astype(np.float32)

            m_vent = rasterize_3d_mask_to_uv(mesh_obj, TEX_SIZE, flank_vent_zone, blur=2.2)
            m_head = rasterize_3d_mask_to_uv(mesh_obj, TEX_SIZE, snout_zone, blur=2.0)

            blue_sig = np.clip((b - r - 0.04) / 0.18, 0.0, 1.0) * np.clip((b - 0.26) / 0.24, 0.0, 1.0)
            vent_sig = blue_sig * m_vent
            snout_sig = np.clip((b - r - 0.05) / 0.20, 0.0, 1.0) * m_head * 0.85

            em = np.zeros_like(alb)
            em += vent_sig[:, :, None] * np.array([0.24, 0.74, 1.0]) * 1.15
            em += snout_sig[:, :, None] * np.array([0.36, 0.84, 1.0]) * 0.90

        elif species_id == "vertebra_catedral_ambulante":
            # Recessed front vortex eye + rosy-violet cathedral rib fleshy seams (keep pale bone crisp!)
            def eye_zone(co):
                d = np.linalg.norm(co - np.array([0.0, -0.58, 0.90]), axis=1)
                return np.clip(1.0 - d / 0.34, 0.0, 1.0)

            def rib_flesh_zone(co):
                in_arch = (co[:, 2] > 0.96) & (co[:, 2] < 1.54) & (np.abs(co[:, 0]) < 0.64) & (np.abs(co[:, 1]) < 0.78)
                return in_arch.astype(np.float32)

            def inner_vault_zone(co):
                in_vault = (co[:, 2] > 0.56) & (co[:, 2] < 1.16) & (np.abs(co[:, 0]) < 0.42) & (co[:, 1] > -0.68) & (co[:, 1] < 0.68)
                return in_vault.astype(np.float32)

            m_eye = rasterize_3d_mask_to_uv(mesh_obj, TEX_SIZE, eye_zone, blur=3.2)
            m_rib = rasterize_3d_mask_to_uv(mesh_obj, TEX_SIZE, rib_flesh_zone, blur=2.2)
            m_vault = rasterize_3d_mask_to_uv(mesh_obj, TEX_SIZE, inner_vault_zone, blur=2.4)

            pink_sig = np.clip((r - g - 0.06) / 0.16, 0.0, 1.0) * np.clip((r - 0.28) / 0.28, 0.0, 1.0)
            eye_bright = np.clip((lum - 0.48) / 0.30, 0.0, 1.0) * (m_eye > 0.45)
            eye_ring = np.clip((r - g - 0.08) / 0.18, 0.0, 1.0) * (m_eye > 0.30)

            em = np.zeros_like(alb)
            em += eye_bright[:, :, None] * np.array([1.0, 0.84, 0.94]) * 0.88
            em += eye_ring[:, :, None] * np.array([0.88, 0.24, 0.54]) * 0.62
            em += (pink_sig * m_rib)[:, :, None] * np.array([0.86, 0.34, 0.66]) * 0.62
            em += (pink_sig * m_vault)[:, :, None] * np.array([0.74, 0.18, 0.44]) * 0.50

        elif species_id == "fenda_mandibula_tricefala":
            # Vertical split maw inner teeth/flesh glowing ominous crimson-rose-amber
            def maw_zone(co):
                in_maw = (co[:, 2] > 0.88) & (co[:, 2] < 1.88) & (co[:, 1] < 0.04) & (np.abs(co[:, 0]) < 0.38)
                return in_maw.astype(np.float32)

            def upper_rift_zone(co):
                in_top = (co[:, 2] > 1.02) & (co[:, 2] < 1.82) & (np.abs(co[:, 0]) < 0.26) & (np.abs(co[:, 1]) < 0.28)
                return in_top.astype(np.float32)

            m_maw = rasterize_3d_mask_to_uv(mesh_obj, TEX_SIZE, maw_zone, blur=2.6)
            m_top = rasterize_3d_mask_to_uv(mesh_obj, TEX_SIZE, upper_rift_zone, blur=2.2)

            warm_sig = np.clip((r - g - 0.06) / 0.16, 0.0, 1.0) * np.clip((r - 0.26) / 0.28, 0.0, 1.0)
            tooth_sig = np.clip((r - b - 0.02) / 0.18, 0.0, 1.0) * np.clip((lum - 0.28) / 0.30, 0.0, 1.0)

            em = np.zeros_like(alb)
            em += (warm_sig * m_maw)[:, :, None] * np.array([1.0, 0.30, 0.42]) * 1.15
            em += (tooth_sig * m_top)[:, :, None] * np.array([1.0, 0.48, 0.36]) * 0.72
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
    em_strengths = {
        "quilha_ossaria_vacuo": 1.80,
        "mola_abissal_ventosa": 2.10,
        "vertebra_catedral_ambulante": 1.48,
        "saco_barometro_vacuo": 1.90,
        "fenda_mandibula_tricefala": 1.85,
        "nodulo_ancora_obsidiana": 2.15,
        "estrela_pilar_seis_lobulos": 2.10,
    }
    bsdf.inputs["Emission Strength"].default_value = em_strengths.get(species_id, 1.8)


# ---------------------------------------------------------------------------
# Mesh Loading (WELD FIRST -> DECIMATE COLLAPSE -> 17.5k..18k tris, 0 loose)
# ---------------------------------------------------------------------------
def load_clean_mesh(species_id, zip_dir, use_cache=False):
    clean_blend = os.path.join(CACHE_DIR, f"{species_id}_clean.blend")
    if use_cache and os.path.exists(clean_blend):
        bpy.ops.wm.read_factory_settings(use_empty=True)
        gc.collect()
        bpy.ops.wm.open_mainfile(filepath=clean_blend)
        obj = [o for o in bpy.data.objects if o.type == "MESH"][0]
        obj.name = f"pm_{species_id}_Mesh"
        obj.data.name = f"pm_{species_id}_MeshData"
        return obj

    bpy.ops.wm.read_factory_settings(use_empty=True)
    gc.collect()
    glb = os.path.join(EXTRACTED_DIR, zip_dir, "base_basic_pbr.glb")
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
    bpy.ops.object.select_all(action="DESELECT")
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

    welded_tris = sum(max(1, len(p.vertices) - 2) for p in obj.data.polygons)
    welded_tmp = os.path.join(CACHE_DIR, f"{species_id}_welded_tmp.blend")
    bpy.ops.wm.save_as_mainfile(filepath=welded_tmp)

    def apply_decimate(cur_obj, ratio):
        mod = cur_obj.modifiers.new("Decimate", "DECIMATE")
        mod.decimate_type = "COLLAPSE"
        mod.ratio = max(0.0005, min(1.0, ratio))
        mod.use_collapse_triangulate = True
        bpy.ops.object.modifier_apply(modifier=mod.name)
        bm2 = bmesh.new()
        bm2.from_mesh(cur_obj.data)
        lv = [v for v in bm2.verts if len(v.link_faces) == 0]
        if lv:
            bmesh.ops.delete(bm2, geom=lv, context="VERTS")
        nt = [f for f in bm2.faces if len(f.verts) > 3]
        if nt:
            bmesh.ops.triangulate(bm2, faces=nt)
        bmesh.ops.recalc_face_normals(bm2, faces=bm2.faces)
        bm2.to_mesh(cur_obj.data)
        bm2.free()
        cur_obj.data.update()
        return len(cur_obj.data.polygons)

    ratio = float(TARGET_TRIS) / max(1, welded_tris)
    n_tris = apply_decimate(obj, ratio)
    for _ in range(3):
        if TRIS_MIN <= n_tris <= TRIS_MAX:
            break
        bpy.ops.wm.open_mainfile(filepath=welded_tmp)
        obj = [o for o in bpy.data.objects if o.type == "MESH"][0]
        bpy.context.view_layer.objects.active = obj
        obj.select_set(True)
        ratio *= float(TARGET_TRIS) / max(1, n_tris)
        n_tris = apply_decimate(obj, ratio)
    if os.path.exists(welded_tmp):
        os.remove(welded_tmp)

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
# Skeleton Specs (measured directly from cleaned mesh vertices & ortho grids)
# Tuple: (name, parent, head_xyz, tail_xyz, use_deform, zone_tag)
# ---------------------------------------------------------------------------
def get_skeleton_spec(species_id):
    if species_id == "quilha_ossaria_vacuo":
        # 27 bones: dorsal keel + 4 legs (3 segs each) + head/jaw + 3-seg tail + flank vents
        bones = [
            ("Root",    None,     (0.0,  0.00, 0.00), (0.0,  0.00, 0.20), False, "root"),
            ("Pelvis",  "Root",   (0.0,  0.34, 0.44), (0.0,  0.08, 0.50), True,  "core"),
            ("Spine1",  "Pelvis", (0.0,  0.08, 0.50), (0.0, -0.22, 0.52), True,  "core"),
            ("Spine2",  "Spine1", (0.0, -0.22, 0.52), (0.0, -0.46, 0.52), True,  "core"),
            ("Neck",    "Spine2", (0.0, -0.46, 0.52), (0.0, -0.66, 0.50), True,  "head"),
            ("Head",    "Neck",   (0.0, -0.66, 0.50), (0.0, -0.92, 0.48), True,  "head"),
            ("Jaw",     "Head",   (0.0, -0.62, 0.36), (0.0, -0.88, 0.28), True,  "jaw"),
            ("Tail1",   "Pelvis", (0.0,  0.40, 0.46), (0.0,  0.58, 0.48), True,  "tail"),
            ("Tail2",   "Tail1",  (0.0,  0.58, 0.48), (0.0,  0.76, 0.48), True,  "tail"),
            ("Tail3",   "Tail2",  (0.0,  0.76, 0.48), (0.0,  0.93, 0.46), True,  "tail"),
            ("Keel_F",  "Spine2", (0.0, -0.34, 0.66), (0.0, -0.48, 0.88), True,  "keel"),
            ("Keel_M",  "Spine1", (0.0, -0.02, 0.68), (0.0, -0.06, 0.92), True,  "keel"),
            ("Keel_B",  "Pelvis", (0.0,  0.26, 0.64), (0.0,  0.34, 0.82), True,  "keel"),
        ]
        for side, s in [("L", 1.0), ("R", -1.0)]:
            bones += [
                (f"Vent_{side}",   "Spine1",          (0.24*s, -0.14, 0.54), (0.34*s, -0.14, 0.54), True, f"vent_{side}"),
                (f"Hip_F_{side}",  "Spine2",          (0.28*s, -0.40, 0.36), (0.34*s, -0.43, 0.22), True, f"fleg_{side}"),
                (f"Knee_F_{side}", f"Hip_F_{side}",   (0.34*s, -0.43, 0.22), (0.32*s, -0.44, 0.08), True, f"fleg_{side}"),
                (f"Foot_F_{side}", f"Knee_F_{side}",  (0.32*s, -0.44, 0.08), (0.32*s, -0.54, 0.02), True, f"fleg_{side}"),
                (f"Hip_B_{side}",  "Pelvis",          (0.26*s,  0.32, 0.34), (0.31*s,  0.35, 0.20), True, f"bleg_{side}"),
                (f"Knee_B_{side}", f"Hip_B_{side}",   (0.31*s,  0.35, 0.20), (0.29*s,  0.35, 0.07), True, f"bleg_{side}"),
                (f"Foot_B_{side}", f"Knee_B_{side}",  (0.29*s,  0.35, 0.07), (0.29*s,  0.24, 0.02), True, f"bleg_{side}"),
            ]
        return bones

    if species_id == "mola_abissal_ventosa":
        # 26 bones: 4 vertical coil rings + lateral bellows + glowing cyan dome + rear stabilizer + 2 big suction legs
        bones = [
            ("Root",             None,       (0.0,   0.00, 0.00), (0.0,   0.00, 0.24), False, "root"),
            ("CoreBase",         "Root",     (0.0,   0.04, 0.44), (0.0,   0.02, 0.62), True,  "core"),
            ("Coil1",            "CoreBase", (0.0,   0.02, 0.62), (0.0,   0.00, 0.84), True,  "coil"),
            ("Coil2",            "Coil1",    (0.0,   0.00, 0.84), (0.0,  -0.02, 1.06), True,  "coil"),
            ("Coil3",            "Coil2",    (0.0,  -0.02, 1.06), (0.0,  -0.04, 1.28), True,  "coil"),
            ("Coil4",            "Coil3",    (0.0,  -0.04, 1.28), (0.0,  -0.06, 1.48), True,  "coil"),
            ("DomeCore",         "Coil4",    (0.0,  -0.08, 1.48), (0.0,  -0.08, 1.84), True,  "dome"),
            ("DomeFront",        "DomeCore", (0.0,  -0.28, 1.54), (0.0,  -0.58, 1.66), True,  "dome_f"),
            ("DomeBack",         "DomeCore", (0.0,   0.14, 1.54), (0.0,   0.38, 1.66), True,  "dome_b"),
            ("RearLip",          "CoreBase", (0.0,   0.36, 0.42), (0.0,   0.56, 0.30), True,  "rear"),
        ]
        for side, s in [("L", 1.0), ("R", -1.0)]:
            bones += [
                (f"CoilRim_1_{side}",      "Coil1",             (0.38*s, -0.02, 0.72), (0.64*s, -0.04, 0.72), True, f"coil_{side}"),
                (f"CoilRim_2_{side}",      "Coil3",             (0.38*s, -0.06, 1.18), (0.62*s, -0.08, 1.18), True, f"coil_{side}"),
                (f"Dome_{side}",           "DomeCore",          (0.26*s, -0.08, 1.56), (0.50*s, -0.08, 1.64), True, f"dome_{side}"),
                (f"RearStabilizer_{side}", "RearLip",           (0.18*s,  0.40, 0.34), (0.18*s,  0.50, 0.06), True, f"rear_{side}"),
                (f"Hip_F_{side}",          "CoreBase",          (0.42*s, -0.34, 0.56), (0.48*s, -0.44, 0.38), True, f"leg_{side}"),
                (f"Knee_F_{side}",         f"Hip_F_{side}",     (0.48*s, -0.44, 0.38), (0.50*s, -0.46, 0.20), True, f"leg_{side}"),
                (f"Ankle_F_{side}",        f"Knee_F_{side}",    (0.50*s, -0.46, 0.20), (0.50*s, -0.46, 0.09), True, f"leg_{side}"),
                (f"Foot_F_{side}",         f"Ankle_F_{side}",   (0.50*s, -0.46, 0.09), (0.50*s, -0.58, 0.02), True, f"leg_{side}"),
            ]
        return bones

    if species_id == "vertebra_catedral_ambulante":
        # 29 bones: vaulted cathedral rib arch + vortex eye + 4 articulated pillar legs (4 segs each)
        bones = [
            ("Root",      None,        (0.0,  0.00, 0.00), (0.0,  0.00, 0.28), False, "root"),
            ("Pelvis",    "Root",      (0.0,  0.46, 0.96), (0.0,  0.14, 1.12), True,  "core"),
            ("Spine1",    "Pelvis",    (0.0,  0.14, 1.12), (0.0, -0.18, 1.16), True,  "core"),
            ("Spine2",    "Spine1",    (0.0, -0.18, 1.16), (0.0, -0.48, 1.10), True,  "core"),
            ("ArchCrown", "Spine1",    (0.0,  0.00, 1.24), (0.0, -0.04, 1.56), True,  "crown"),
            ("EyeSocket", "Spine2",    (0.0, -0.42, 0.94), (0.0, -0.56, 0.92), True,  "eye"),
            ("VortexEye", "EyeSocket", (0.0, -0.56, 0.92), (0.0, -0.74, 0.90), True,  "eye"),
            ("EyeLid",    "EyeSocket", (0.0, -0.52, 1.06), (0.0, -0.68, 1.00), True,  "eye"),
            ("RearApse",  "Pelvis",    (0.0,  0.54, 0.98), (0.0,  0.80, 0.92), True,  "rear"),
        ]
        for side, s in [("L", 1.0), ("R", -1.0)]:
            bones += [
                (f"RibArch_F_{side}", "Spine2",         (0.30*s, -0.36, 1.20), (0.62*s, -0.40, 1.38), True, f"rib_{side}"),
                (f"RibArch_B_{side}", "Pelvis",         (0.30*s,  0.34, 1.20), (0.62*s,  0.38, 1.36), True, f"rib_{side}"),
                (f"Hip_F_{side}",     "Spine2",         (0.46*s, -0.48, 1.02), (0.58*s, -0.56, 0.72), True, f"fleg_{side}"),
                (f"Knee_F_{side}",    f"Hip_F_{side}",  (0.58*s, -0.56, 0.72), (0.62*s, -0.58, 0.40), True, f"fleg_{side}"),
                (f"Ankle_F_{side}",   f"Knee_F_{side}", (0.62*s, -0.58, 0.40), (0.59*s, -0.56, 0.14), True, f"fleg_{side}"),
                (f"Foot_F_{side}",    f"Ankle_F_{side}",(0.59*s, -0.56, 0.14), (0.58*s, -0.66, 0.03), True, f"fleg_{side}"),
                (f"Hip_B_{side}",     "Pelvis",         (0.46*s,  0.48, 1.02), (0.58*s,  0.56, 0.72), True, f"bleg_{side}"),
                (f"Knee_B_{side}",    f"Hip_B_{side}",  (0.58*s,  0.56, 0.72), (0.62*s,  0.58, 0.40), True, f"bleg_{side}"),
                (f"Ankle_B_{side}",   f"Knee_B_{side}", (0.62*s,  0.58, 0.40), (0.59*s,  0.56, 0.14), True, f"bleg_{side}"),
                (f"Foot_B_{side}",    f"Ankle_B_{side}",(0.59*s,  0.56, 0.14), (0.58*s,  0.46, 0.03), True, f"bleg_{side}"),
            ]
        return bones

    if species_id == "saco_barometro_vacuo":
        # 26 bones: pressure dome + porthole eyes + collar fins + exact tripod (3 × 4 legs)
        bones = [
            ("Root",          None,           (0.0,   0.00, 0.00), (0.0,   0.00, 0.24), False, "root"),
            ("Pelvis",        "Root",         (0.0,   0.00, 0.56), (0.0,   0.00, 0.80), True,  "core"),
            ("SacLower",      "Pelvis",       (0.0,   0.00, 0.80), (0.0,  -0.02, 1.08), True,  "core"),
            ("PressureDome",  "SacLower",     (0.0,  -0.02, 1.08), (0.0,  -0.04, 1.54), True,  "dome"),
            ("DomeApex",      "PressureDome", (0.0,  -0.04, 1.54), (0.0,  -0.04, 1.88), True,  "dome"),
            ("Porthole_L",    "SacLower",     (0.28, -0.06, 0.96), (0.52, -0.08, 0.96), True,  "port_L"),
            ("Porthole_R",    "SacLower",     (-0.28,-0.06, 0.96), (-0.52,-0.08, 0.96), True,  "port_R"),
            ("PortholeEye_F", "PressureDome", (0.0,  -0.24, 1.46), (0.0,  -0.44, 1.46), True,  "eye"),
            ("BackValve",     "SacLower",     (0.0,   0.18, 0.96), (0.0,   0.38, 0.96), True,  "back"),
            ("BellyGauge",    "Pelvis",       (0.0,  -0.18, 0.62), (0.0,  -0.38, 0.58), True,  "belly"),
            ("Collar_FL",     "SacLower",     (0.24, -0.22, 1.12), (0.40, -0.32, 1.16), True,  "col_L"),
            ("Collar_FR",     "SacLower",     (-0.24,-0.22, 1.12), (-0.40,-0.32, 1.16), True,  "col_R"),
            ("Collar_BL",     "SacLower",     (0.22,  0.18, 1.12), (0.36,  0.28, 1.16), True,  "col_L"),
            ("Collar_BR",     "SacLower",     (-0.22, 0.18, 1.12), (-0.36, 0.28, 1.16), True,  "col_R"),
        ]
        # Tripod: FL (+0.48,-0.47), FR (-0.48,-0.47), B (0.0,+0.48)
        tripod = [
            ("FL",  0.28, -0.28,  0.48, -0.45,  0.49, -0.47,  0.48, -0.47),
            ("FR", -0.28, -0.28, -0.48, -0.45, -0.49, -0.47, -0.48, -0.47),
            ("B",   0.00,  0.30,  0.00,  0.48,  0.00,  0.50,  0.00,  0.48),
        ]
        for tag, hx, hy, kx, ky, ax, ay, fx, fy in tripod:
            ztag = f"leg_{tag}"
            bones += [
                (f"Hip_{tag}",   "Pelvis",        (hx, hy, 0.62), (kx, ky, 0.44), True, ztag),
                (f"Knee_{tag}",  f"Hip_{tag}",    (kx, ky, 0.44), (ax, ay, 0.24), True, ztag),
                (f"Ankle_{tag}", f"Knee_{tag}",   (ax, ay, 0.24), (fx, fy, 0.10), True, ztag),
                (f"Foot_{tag}",  f"Ankle_{tag}",  (fx, fy, 0.10), (fx, fy - 0.04, 0.02), True, ztag),
            ]
        return bones

    if species_id == "fenda_mandibula_tricefala":
        # 30 bones: split vertical maw + 3 jaw lobes (3 segs each) + inner maw + flanges + 3 legs (4 segs each)
        bones = [
            ("Root",          None,        (0.0,   0.00, 0.00), (0.0,   0.00, 0.24), False, "root"),
            ("Pelvis",        "Root",      (0.0,   0.00, 0.56), (0.0,   0.00, 0.78), True,  "core"),
            ("Spine1",        "Pelvis",    (0.0,   0.00, 0.78), (0.0,  -0.06, 0.96), True,  "core"),
            ("MawBase",       "Spine1",    (0.0,  -0.06, 0.96), (0.0,  -0.12, 1.12), True,  "maw"),
            # 3 Jaw Lobes (Left, Right, Central Dorsal Spire)
            ("JawL_Base",     "MawBase",   (0.18, -0.14, 0.98), (0.36, -0.20, 1.18), True,  "jaw_L"),
            ("JawL_Mid",      "JawL_Base", (0.36, -0.20, 1.18), (0.24, -0.18, 1.52), True,  "jaw_L"),
            ("JawL_Tip",      "JawL_Mid",  (0.24, -0.18, 1.52), (0.10, -0.12, 1.86), True,  "jaw_L"),
            ("JawR_Base",     "MawBase",   (-0.18,-0.14, 0.98), (-0.36,-0.20, 1.18), True,  "jaw_R"),
            ("JawR_Mid",      "JawR_Base", (-0.36,-0.20, 1.18), (-0.24,-0.18, 1.52), True,  "jaw_R"),
            ("JawR_Tip",      "JawR_Mid",  (-0.24,-0.18, 1.52), (-0.10,-0.12, 1.86), True,  "jaw_R"),
            ("JawC_Base",     "MawBase",   (0.0,   0.02, 1.00), (0.0,   0.08, 1.26), True,  "jaw_C"),
            ("JawC_Mid",      "JawC_Base", (0.0,   0.08, 1.26), (0.0,   0.04, 1.58), True,  "jaw_C"),
            ("JawC_Tip",      "JawC_Mid",  (0.0,   0.04, 1.58), (0.0,  -0.06, 1.89), True,  "jaw_C"),
            # Inner maw & shoulder flanges
            ("InnerMaw_Low",  "MawBase",   (0.0,  -0.16, 1.02), (0.0,  -0.22, 1.28), True,  "inner"),
            ("InnerMaw_High", "InnerMaw_Low",(0.0,-0.22, 1.28), (0.0,  -0.18, 1.60), True,  "inner"),
            ("Flange_FL",     "Spine1",    (0.24, -0.14, 0.84), (0.44, -0.26, 0.88), True,  "flange_L"),
            ("Flange_FR",     "Spine1",    (-0.24,-0.14, 0.84), (-0.44,-0.26, 0.88), True,  "flange_R"),
            ("Flange_B",      "Pelvis",    (0.0,   0.20, 0.78), (0.0,   0.38, 0.84), True,  "flange_B"),
        ]
        # Tripod: FL (+0.39,-0.32), FR (-0.37,-0.36), B (+0.03,+0.37)
        tripod = [
            ("FL",  0.22, -0.18,  0.34, -0.26,  0.38, -0.31,  0.39, -0.32),
            ("FR", -0.22, -0.18, -0.34, -0.28, -0.37, -0.34, -0.37, -0.36),
            ("B",   0.00,  0.22,  0.02,  0.34,  0.02,  0.38,  0.03,  0.37),
        ]
        for tag, hx, hy, kx, ky, ax, ay, fx, fy in tripod:
            ztag = f"leg_{tag}"
            bones += [
                (f"Hip_{tag}",   "Pelvis",       (hx, hy, 0.58), (kx, ky, 0.42), True, ztag),
                (f"Knee_{tag}",  f"Hip_{tag}",   (kx, ky, 0.42), (ax, ay, 0.24), True, ztag),
                (f"Ankle_{tag}", f"Knee_{tag}",  (ax, ay, 0.24), (fx, fy, 0.10), True, ztag),
                (f"Foot_{tag}",  f"Ankle_{tag}", (fx, fy, 0.10), (fx, fy - 0.04, 0.02), True, ztag),
            ]
        return bones

    if species_id == "nodulo_ancora_obsidiana":
        # 27 bones: obsidian cube core + vertical slit eye + 4 corner nodules + 4 anchor pillar legs
        bones = [
            ("Root",      None,        (0.0,  0.00, 0.00), (0.0,  0.00, 0.28), False, "root"),
            ("Core",      "Root",      (0.0,  0.04, 0.88), (0.0,  0.00, 1.24), True,  "core"),
            ("CubeUpper", "Core",      (0.0,  0.00, 1.24), (0.0,  0.00, 1.80), True,  "upper"),
            ("CubeBack",  "Core",      (0.0,  0.24, 1.22), (0.0,  0.80, 1.22), True,  "back"),
            ("EyeSlit",   "Core",      (0.0, -0.58, 1.22), (0.0, -0.88, 1.22), True,  "eye"),
            ("EyeLid_L",  "EyeSlit",   (0.16,-0.74, 1.22), (0.28,-0.82, 1.22), True,  "eye_L"),
            ("EyeLid_R",  "EyeSlit",   (-0.16,-0.74,1.22), (-0.28,-0.82,1.22), True,  "eye_R"),
        ]
        for side, s in [("L", 1.0), ("R", -1.0)]:
            bones += [
                (f"Nodule_F_{side}", "CubeUpper",       (0.36*s, -0.44, 1.48), (0.64*s, -0.68, 1.62), True, f"nod_f_{side}"),
                (f"Nodule_B_{side}", "CubeUpper",       (0.38*s,  0.44, 1.48), (0.66*s,  0.70, 1.62), True, f"nod_b_{side}"),
                (f"Hip_F_{side}",    "Core",            (0.42*s, -0.50, 0.78), (0.56*s, -0.64, 0.56), True, f"fleg_{side}"),
                (f"Knee_F_{side}",   f"Hip_F_{side}",   (0.56*s, -0.64, 0.56), (0.60*s, -0.68, 0.34), True, f"fleg_{side}"),
                (f"Ankle_F_{side}",  f"Knee_F_{side}",  (0.60*s, -0.68, 0.34), (0.57*s, -0.66, 0.14), True, f"fleg_{side}"),
                (f"Anchor_F_{side}", f"Ankle_F_{side}", (0.57*s, -0.66, 0.14), (0.56*s, -0.74, 0.03), True, f"fleg_{side}"),
                (f"Hip_B_{side}",    "Core",            (0.42*s,  0.46, 0.78), (0.56*s,  0.58, 0.56), True, f"bleg_{side}"),
                (f"Knee_B_{side}",   f"Hip_B_{side}",   (0.56*s,  0.58, 0.56), (0.60*s,  0.62, 0.34), True, f"bleg_{side}"),
                (f"Ankle_B_{side}",  f"Knee_B_{side}",  (0.60*s,  0.62, 0.34), (0.57*s,  0.59, 0.14), True, f"bleg_{side}"),
                (f"Anchor_B_{side}", f"Ankle_B_{side}", (0.57*s,  0.59, 0.14), (0.57*s,  0.50, 0.03), True, f"bleg_{side}"),
            ]
        return bones

    if species_id == "estrela_pilar_seis_lobulos":
        # 30 bones: 6 central axis bones + 6 radial lobes + 6 pillar legs (3 segs each) = 30
        bones = [
            ("Root",      None,       (0.0, 0.0, 0.00), (0.0, 0.0, 0.24), False, "root"),
            ("Pelvis",    "Root",     (0.0, 0.0, 0.62), (0.0, 0.0, 0.90), True,  "core"),
            ("Core",      "Pelvis",   (0.0, 0.0, 0.90), (0.0, 0.0, 1.24), True,  "core"),
            ("CrownCap",  "Core",     (0.0, 0.0, 1.24), (0.0, 0.0, 1.58), True,  "crown"),
            ("ApexPeak",  "CrownCap", (0.0, 0.0, 1.58), (0.0, 0.0, 1.88), True,  "crown"),
            ("BellyHub",  "Pelvis",   (0.0, 0.0, 0.62), (0.0, 0.0, 0.36), True,  "belly"),
        ]
        # 6 exact angles from mesh vertex cluster measurement:
        # 0: FL (-60°), 1: ML (0°), 2: BL (+60°), 3: BR (+120°), 4: MR (180°), 5: FR (-120°)
        angles_deg = [-60.0, 0.0, 60.0, 120.0, 180.0, -120.0]
        for k, adeg in enumerate(angles_deg):
            rad = math.radians(adeg)
            cx, sy = math.cos(rad), math.sin(rad)
            ztag = f"sector_{k}"
            bones += [
                (f"Lobe_{k}", "Core",      (0.30*cx, 0.30*sy, 1.20), (0.64*cx, 0.64*sy, 1.46), True, f"lobe_{k}"),
                (f"Hip_{k}",  "Pelvis",    (0.46*cx, 0.46*sy, 0.80), (0.72*cx, 0.72*sy, 0.56), True, ztag),
                (f"Knee_{k}", f"Hip_{k}",  (0.72*cx, 0.72*sy, 0.56), (0.78*cx, 0.78*sy, 0.28), True, ztag),
                (f"Foot_{k}", f"Knee_{k}", (0.78*cx, 0.78*sy, 0.28), (0.74*cx, 0.74*sy, 0.03), True, ztag),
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
    ang_deg = np.degrees(np.arctan2(y, x))

    for j, zt in enumerate(bone_zones):
        if zt.endswith("_L"):
            compat[x < -0.02, j] = 0.02
        elif zt.endswith("_R"):
            compat[x > 0.02, j] = 0.02

        if species_id == "quilha_ossaria_vacuo":
            if zt == "keel":
                compat[z < 0.60, j] = 0.03
            elif zt.startswith("vent_"):
                compat[(np.abs(x) < 0.14) | (z < 0.38) | (z > 0.72), j] = 0.03
            elif zt.startswith("fleg_"):
                compat[(z > 0.44) | (y > 0.05), j] = 0.02
            elif zt.startswith("bleg_"):
                compat[(z > 0.44) | (y < -0.05), j] = 0.02
            elif zt == "jaw":
                compat[(y > -0.52) | (z > 0.46), j] = 0.03
            elif zt == "head":
                compat[(y > -0.44) | (z < 0.24), j] = 0.04
            elif zt == "tail":
                compat[y < 0.34, j] = 0.03

        elif species_id == "mola_abissal_ventosa":
            if zt.startswith("dome"):
                compat[z < 1.38, j] = 0.02
            elif zt.startswith("coil"):
                compat[(z < 0.46) | (z > 1.56), j] = 0.03
            elif zt.startswith("leg_"):
                compat[(z > 0.68) | (y > 0.10), j] = 0.02
            elif zt.startswith("rear"):
                compat[(z > 0.56) | (y < 0.10), j] = 0.02

        elif species_id == "vertebra_catedral_ambulante":
            if zt.startswith("fleg_"):
                compat[(z > 1.08) | (y > 0.04) | (np.abs(x) < 0.28), j] = 0.02
            elif zt.startswith("bleg_"):
                compat[(z > 1.08) | (y < -0.04) | (np.abs(x) < 0.28), j] = 0.02
            elif zt == "eye":
                compat[(y > -0.34) | (z < 0.62) | (z > 1.20) | (np.abs(x) > 0.34), j] = 0.02
            elif zt.startswith("rib_"):
                compat[(z < 1.04) | (np.abs(x) < 0.18), j] = 0.03
            elif zt == "crown":
                compat[z < 1.18, j] = 0.04
            elif zt == "rear":
                compat[(y < 0.34) | (z < 0.60), j] = 0.03

        elif species_id == "saco_barometro_vacuo":
            if zt == "dome":
                compat[z < 1.02, j] = 0.03
            elif zt == "eye":
                compat[(y > -0.14) | (z < 1.20) | (z > 1.72) | (np.abs(x) > 0.30), j] = 0.02
            elif zt == "port_L":
                compat[(x < 0.20) | (z < 0.72) | (z > 1.22), j] = 0.02
            elif zt == "port_R":
                compat[(x > -0.20) | (z < 0.72) | (z > 1.22), j] = 0.02
            elif zt == "leg_FL":
                compat[(z > 0.72) | (x < -0.02) | (y > 0.08), j] = 0.02
            elif zt == "leg_FR":
                compat[(z > 0.72) | (x > 0.02) | (y > 0.08), j] = 0.02
            elif zt == "leg_B":
                compat[(z > 0.72) | (y < 0.05), j] = 0.02

        elif species_id == "fenda_mandibula_tricefala":
            if zt == "jaw_L":
                compat[(z < 0.88) | (x < -0.03), j] = 0.02
            elif zt == "jaw_R":
                compat[(z < 0.88) | (x > 0.03), j] = 0.02
            elif zt == "jaw_C":
                compat[(z < 0.90) | (y < -0.08) | (np.abs(x) > 0.24), j] = 0.03
            elif zt == "inner":
                compat[(z < 0.92) | (y > 0.04) | (np.abs(x) > 0.24), j] = 0.02
            elif zt == "leg_FL":
                compat[(z > 0.68) | (x < -0.02) | (y > 0.06), j] = 0.02
            elif zt == "leg_FR":
                compat[(z > 0.68) | (x > 0.02) | (y > 0.06), j] = 0.02
            elif zt == "leg_B":
                compat[(z > 0.68) | (y < 0.04), j] = 0.02

        elif species_id == "nodulo_ancora_obsidiana":
            if zt.startswith("fleg_"):
                compat[(z > 0.86) | (y > 0.05) | (np.abs(x) < 0.24), j] = 0.02
            elif zt.startswith("bleg_"):
                compat[(z > 0.86) | (y < -0.05) | (np.abs(x) < 0.24), j] = 0.02
            elif zt.startswith("eye"):
                compat[(y > -0.52) | (z < 0.88) | (z > 1.62) | (np.abs(x) > 0.36), j] = 0.02
            elif zt.startswith("nod_f_"):
                compat[(z < 1.24) | (y > 0.08), j] = 0.03
            elif zt.startswith("nod_b_"):
                compat[(z < 1.24) | (y < -0.08), j] = 0.03
            elif zt == "upper":
                compat[z < 1.06, j] = 0.04

        elif species_id == "estrela_pilar_seis_lobulos":
            angles = [-60.0, 0.0, 60.0, 120.0, 180.0, -120.0]
            if zt == "crown":
                compat[z < 1.22, j] = 0.03
            elif zt == "belly":
                compat[z > 0.78, j] = 0.04
            elif zt.startswith("sector_") or zt.startswith("lobe_"):
                k = int(zt.split("_")[1])
                target = angles[k]
                da = np.abs((ang_deg - target + 180.0) % 360.0 - 180.0)
                compat[da > 48.0, j] = 0.02
                if zt.startswith("sector_"):
                    compat[z > 0.94, j] = 0.02
                else:
                    compat[z < 0.82, j] = 0.02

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
        "quilha_ossaria_vacuo": 0.055,
        "mola_abissal_ventosa": 0.072,
        "vertebra_catedral_ambulante": 0.062,
        "saco_barometro_vacuo": 0.065,
        "fenda_mandibula_tricefala": 0.052,
        "nodulo_ancora_obsidiana": 0.068,
        "estrela_pilar_seis_lobulos": 0.064,
    }
    sharpness = sharpness_map.get(species_id, 0.060)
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

    # --- 1. QUILHA OSSARIA VACUO (Grounded Armored Keel Quadruped) ---
    if species_id == "quilha_ossaria_vacuo":
        keels = ("Keel_F", "Keel_M", "Keel_B")
        if clip_name == "Spawn":
            e = smoothstep(u)
            pop = pulse(u, 0.72, 0.24)
            wl("Pelvis", 0.0, 0.0, -0.18 * (1 - e))
            wr("Spine2", 14 * (1 - e) - 10 * pop, 0, 0)
            wr("Head", -12 * (1 - e) + 8 * pop, 0, 0)
            wr("Jaw", -24 * pop, 0, 0)
            for kn in keels:
                ws(kn, 1.0 + 0.08 * pop, 1.0 + 0.08 * pop, 0.84 + 0.16 * e + 0.12 * pop)
        elif clip_name == "Idle":
            b1 = math.sin(two_pi * u)
            b2 = math.sin(two_pi * 2.0 * u)
            wl("Pelvis", 0.0, 0.0, 0.018 * b1)
            wr("Spine1", 2.8 * b1, 1.8 * b1, 0)
            wr("Head", -3.8 * b1, 0, 5.5 * b1)
            wr("Jaw", -6.0 * (0.5 - 0.5 * math.cos(two_pi * 2.0 * u)), 0, 0)
            wr("Tail1", 4.0 * b1, 0, 9.0 * b1)
            wr("Tail2", 3.0 * b2, 0, 12.0 * b1)
            wr("Tail3", 0, 0, 14.0 * b1)
            for s_name, s in [("L", 1), ("R", -1)]:
                ws(f"Vent_{s_name}", 1.0 + 0.10 * (0.5 - 0.5 * math.cos(two_pi * 2.0 * u)), 1.0, 1.0)
        elif clip_name == "Walk":
            p1 = math.sin(two_pi * u)
            c1 = math.cos(two_pi * u)
            p2 = math.sin(two_pi * 2.0 * u)
            wl("Pelvis", 0.0, 0.0, 0.030 * abs(p1))
            wr("Pelvis", 3.8 * p2, 4.0 * p1, 4.5 * p1)
            wr("Spine2", -3.0 * p2, -3.5 * p1, -5.0 * p1)
            wr("Tail1", 0, 0, -10.0 * p1)
            wr("Tail2", 0, 0, -12.0 * c1)
            for side in ("L", "R"):
                s = 1 if side == "L" else -1
                lift_f = max(0.0, s * c1)
                lift_b = max(0.0, -s * c1)
                wr(f"Hip_F_{side}", 26 * s * p1, 0, 0)
                wr(f"Knee_F_{side}", -24 * lift_f, 0, 0)
                wr(f"Foot_F_{side}", 16 * lift_f, 0, 0)
                wr(f"Hip_B_{side}", -26 * s * p1, 0, 0)
                wr(f"Knee_B_{side}", 24 * lift_b, 0, 0)
                wr(f"Foot_B_{side}", -16 * lift_b, 0, 0)
        elif clip_name == "Attack":
            a = env_attack(u, 0.30, 0.50, 0.94)
            snap = pulse(u, 0.50, 0.16)
            wl("Pelvis", 0.0, -0.18 * max(0.0, a), 0.04 * snap - 0.03 * max(0.0, -a))
            wr("Spine2", 14 * a, 0, 0)
            wr("Head", -12 * snap, 0, 0)
            wr("Jaw", -38 * snap, 0, 0)
            wr("Tail1", -10 * snap, 0, 0)
            for kn in keels:
                ws(kn, 1.0, 1.0 + 0.12 * snap, 1.0 + 0.22 * snap)
            for side in ("L", "R"):
                wr(f"Hip_F_{side}", -22 * a, 0, 0)
        elif clip_name == "Defend":
            g = pulse(u, 0.45, 0.44)
            wl("Pelvis", 0.0, 0.0, -0.10 * g)
            for kn in keels:
                ws(kn, 1.0 + 0.14 * g, 1.0 + 0.08 * g, 1.08 * g + (1.0 - g))
            wr("Head", 18 * g, 0, 0)
            wr("Tail1", -16 * g, 0, 0)
            for side in ("L", "R"):
                s = 1 if side == "L" else -1
                wr(f"Hip_F_{side}", 16 * g, 16 * s * g, 0)
                wr(f"Hip_B_{side}", -16 * g, -16 * s * g, 0)
        elif clip_name == "CastMagic":
            ch = pulse(u, 0.52, 0.42)
            vib = math.sin(u * 10 * math.pi) * ch
            wl("Pelvis", 0.0, 0.0, 0.05 * ch)
            wr("Spine2", -12 * ch + 3 * vib, 0, 0)
            wr("Head", -14 * ch, 0, 0)
            wr("Jaw", -28 * ch, 0, 0)
            for kn in keels:
                ws(kn, 1.0 + 0.14 * ch, 1.0 + 0.10 * ch, 1.0 + 0.30 * ch)
            for side in ("L", "R"):
                ws(f"Vent_{side}", 1.0 + 0.38 * ch, 1.0 + 0.18 * ch, 1.0 + 0.22 * ch)
        elif clip_name == "Skill":
            # Dorsal keel forward ramming surge!
            wind = pulse(u, 0.22, 0.20)
            surge = pulse(u, 0.52, 0.20)
            wl("Pelvis", 0.0, -0.22 * surge + 0.04 * wind, -0.05 * wind + 0.14 * surge)
            wr("Spine1", -10 * wind + 14 * surge, 0, 0)
            wr("Head", -10 * wind + 18 * surge, 0, 0)
            wr("Jaw", -42 * surge, 0, 0)
            wr("Tail1", -14 * surge, 0, 14 * math.sin(u * 4 * math.pi) * surge)
            for kn in keels:
                ws(kn, 1.0 + 0.18 * surge, 1.0 + 0.12 * surge, 1.0 + 0.34 * surge)
            for side in ("L", "R"):
                wr(f"Hip_F_{side}", 24 * wind - 28 * surge, 0, 0)
                wr(f"Hip_B_{side}", -20 * wind + 26 * surge, 0, 0)
        elif clip_name == "Death":
            d = ease_in_out(min(1.0, u / 0.80))
            stagger = pulse(u, 0.22, 0.20)
            wl("Pelvis", 0.0, 0.06 * d, 0.04 * stagger - 0.18 * d)
            wr("Pelvis", 12 * d, 68 * d, 10 * d)
            wr("Head", 18 * d, -14 * d, 0)
            wr("Jaw", -26 * d, 0, 0)
            for side in ("L", "R"):
                s = 1 if side == "L" else -1
                wr(f"Hip_F_{side}", 24 * d, 26 * s * d, 0)
                wr(f"Hip_B_{side}", -24 * d, -22 * s * d, 0)

    # --- 2. MOLA ABISSAL VENTOSA (Hovering 0.45m Coiled Cyan-Dome Spring) ---
    elif species_id == "mola_abissal_ventosa":
        coils = ("Coil1", "Coil2", "Coil3", "Coil4")
        rims = ("CoilRim_1_L", "CoilRim_1_R", "CoilRim_2_L", "CoilRim_2_R")
        if clip_name == "Spawn":
            e = smoothstep(u)
            pop = pulse(u, 0.72, 0.24)
            wl("CoreBase", 0.0, 0.0, -0.22 * (1 - e) + 0.14 * pop)
            for idx, cn in enumerate(coils):
                wl(cn, 0.0, 0.0, -0.04 * (1 - e) + 0.025 * pop)
            ws("DomeCore", 0.92 + 0.08 * e + 0.06 * pop, 0.92 + 0.08 * e + 0.06 * pop, 0.90 + 0.10 * e + 0.08 * pop)
        elif clip_name == "Idle":
            # Graceful sinusoidal hovering bob + organic pitch/roll + accordion coil breathing!
            b1 = math.sin(two_pi * u)
            c1 = math.cos(two_pi * u)
            b2 = math.sin(two_pi * 2.0 * u)
            wl("CoreBase", 0.025 * c1, 0.0, 0.095 * b1)
            wr("CoreBase", 4.5 * b1, 5.0 * c1, 3.5 * b1)
            for idx, cn in enumerate(coils):
                ph = math.sin(two_pi * u - idx * 0.55)
                wl(cn, 0.0, 0.0, 0.022 * ph)
            for rn in rims:
                ws(rn, 1.0 + 0.065 * b2, 1.0 + 0.04 * b1, 1.0)
            ws("DomeCore", 1.0 + 0.045 * b2, 1.0 + 0.045 * b2, 1.0 + 0.055 * b1)
            for side in ("L", "R"):
                s = 1 if side == "L" else -1
                wr(f"Hip_F_{side}", 8.0 * b1, 4.0 * s * c1, 0)
                wr(f"Dome_{side}", 0, 6.0 * s * b2, 0)
        elif clip_name == "Walk":
            # Buoyant floating glide surge with sinusoidal pitch/roll & paddling suction pads!
            p1 = math.sin(two_pi * u)
            c1 = math.cos(two_pi * u)
            p2 = math.sin(two_pi * 2.0 * u)
            wl("CoreBase", 0.0, 0.0, 0.090 + 0.075 * p2)
            wr("CoreBase", 9.0 + 4.5 * p2, 6.5 * p1, 5.0 * p1)
            for idx, cn in enumerate(coils):
                ph = math.sin(two_pi * 2.0 * u - idx * 0.5)
                wl(cn, 0.0, 0.0, 0.025 * ph)
            for rn in rims:
                ws(rn, 1.0 + 0.06 * p2, 1.0, 1.0)
            for side in ("L", "R"):
                s = 1 if side == "L" else -1
                wr(f"Hip_F_{side}", 24 * s * p1, -6 * s * c1, 0)
                wr(f"Knee_F_{side}", -18 * max(0.0, s * c1), 0, 0)
                wr(f"RearStabilizer_{side}", -18 * s * p1, 0, 0)
        elif clip_name == "Attack":
            a = env_attack(u, 0.30, 0.50, 0.94)
            snap = pulse(u, 0.50, 0.16)
            wind = max(0.0, -a)
            wl("CoreBase", 0.0, -0.22 * max(0.0, a), 0.12 * snap + 0.04 * wind)
            wr("CoreBase", 16 * a, 0, 0)
            for cn in coils:
                wl(cn, 0.0, 0.0, -0.032 * wind + 0.038 * snap)
            for rn in rims:
                ws(rn, 1.0 + 0.10 * wind, 1.0 + 0.06 * wind, 1.0)
            ws("DomeCore", 1.0 + 0.07 * snap, 1.0 + 0.07 * snap, 1.0 + 0.10 * snap)
            for side in ("L", "R"):
                wr(f"Hip_F_{side}", -30 * snap + 14 * wind, 0, 0)
        elif clip_name == "Defend":
            g = pulse(u, 0.45, 0.44)
            wl("CoreBase", 0.0, 0.0, -0.06 * g)
            for cn in coils:
                wl(cn, 0.0, 0.0, -0.048 * g)
            for rn in rims:
                ws(rn, 1.0 + 0.12 * g, 1.0 + 0.08 * g, 1.0)
            ws("DomeCore", 1.0 + 0.08 * g, 1.0 + 0.08 * g, 1.0 - 0.08 * g)
            for side in ("L", "R"):
                s = 1 if side == "L" else -1
                wr(f"Dome_{side}", 0, 12 * s * g, 0)
                wr(f"Hip_F_{side}", -16 * g, 14 * s * g, 0)
        elif clip_name == "CastMagic":
            ch = pulse(u, 0.52, 0.42)
            vib = math.sin(u * 10 * math.pi) * ch
            wl("CoreBase", 0.0, 0.0, 0.18 * ch)
            wr("CoreBase", -5 * ch + 3 * vib, 4 * vib, 0)
            for cn in coils:
                wl(cn, 0.0, 0.0, 0.036 * ch)
            for rn in rims:
                ws(rn, 1.0 - 0.06 * ch, 1.0 - 0.04 * ch, 1.0)
            ws("DomeCore", 1.0 + 0.09 * ch, 1.0 + 0.09 * ch, 1.0 + 0.12 * ch)
            for side in ("L", "R"):
                s = 1 if side == "L" else -1
                wr(f"Dome_{side}", 0, -14 * s * ch, 0)
        elif clip_name == "Skill":
            # Spring-loaded aerial suction slam!
            wind = pulse(u, 0.24, 0.20)
            launch = pulse(u, 0.48, 0.18)
            slam = pulse(u, 0.72, 0.18)
            wl("CoreBase", 0.0, -0.20 * launch, -0.06 * wind + 0.34 * launch - 0.04 * slam)
            wr("CoreBase", -12 * wind + 16 * launch + 10 * slam, 0, 0)
            for cn in coils:
                wl(cn, 0.0, 0.0, -0.045 * wind + 0.048 * launch - 0.015 * slam)
            for rn in rims:
                ws(rn, 1.0 + 0.12 * wind - 0.06 * launch, 1.0 + 0.06 * wind, 1.0)
            ws("DomeCore", 1.0 + 0.08 * slam, 1.0 + 0.08 * slam, 1.0 + 0.12 * launch - 0.06 * slam)
        elif clip_name == "Death":
            d = ease_in_out(min(1.0, u / 0.80))
            stagger = pulse(u, 0.22, 0.20)
            wl("CoreBase", 0.0, 0.08 * d, 0.06 * stagger - 0.26 * d)
            wr("CoreBase", 18 * d, 58 * d, 12 * d)
            for cn in coils:
                wl(cn, 0.0, 0.0, -0.036 * d)
            ws("DomeCore", 1.0 - 0.12 * d, 1.0 - 0.12 * d, 1.0 - 0.16 * d)

    # --- 3. VERTEBRA CATEDRAL AMBULANTE (Elite Grounded Gothic Arch + Vortex Eye) ---
    elif species_id == "vertebra_catedral_ambulante":
        if clip_name == "Spawn":
            e = smoothstep(u)
            roar = pulse(u, 0.72, 0.24)
            wl("Pelvis", 0.0, 0.0, -0.24 * (1 - e))
            wr("ArchCrown", -12 * roar, 0, 0)
            ws("VortexEye", 0.70 + 0.30 * e + 0.28 * roar, 0.70 + 0.30 * e + 0.28 * roar, 0.70 + 0.30 * e + 0.28 * roar)
            wr("EyeLid", 24 * (1 - e) - 18 * roar, 0, 0)
        elif clip_name == "Idle":
            b1 = math.sin(two_pi * u)
            b2 = math.sin(two_pi * 2.0 * u)
            wl("Pelvis", 0.0, 0.0, 0.028 * b1)
            wr("Spine1", 2.8 * b1, 2.2 * b1, 0)
            wr("ArchCrown", 3.5 * b2, 0, 0)
            es = 1.0 + 0.14 * (0.5 - 0.5 * math.cos(two_pi * 2.0 * u))
            ws("VortexEye", es, es, es)
            wr("EyeSocket", 4.0 * b1, 0, 6.0 * math.sin(two_pi * u))
            wr("EyeLid", -8.0 * (0.5 - 0.5 * math.cos(two_pi * 2.0 * u)), 0, 0)
            for side in ("L", "R"):
                s = 1 if side == "L" else -1
                wr(f"RibArch_F_{side}", 0, -5.0 * s * b1, 0)
                wr(f"RibArch_B_{side}", 0, -4.0 * s * b2, 0)
        elif clip_name == "Walk":
            p1 = math.sin(two_pi * u)
            c1 = math.cos(two_pi * u)
            p2 = math.sin(two_pi * 2.0 * u)
            wl("Pelvis", 0.0, 0.0, 0.048 * abs(p1))
            wr("Pelvis", 4.5 * p2, 5.5 * p1, 5.0 * p1)
            wr("ArchCrown", -3.0 * p2, -3.5 * p1, 0)
            for side in ("L", "R"):
                s = 1 if side == "L" else -1
                lift_f = max(0.0, s * c1)
                lift_b = max(0.0, -s * c1)
                wr(f"Hip_F_{side}", 24 * s * p1, 0, 0)
                wr(f"Knee_F_{side}", -22 * lift_f, 0, 0)
                wr(f"Ankle_F_{side}", 14 * lift_f, 0, 0)
                wr(f"Hip_B_{side}", -24 * s * p1, 0, 0)
                wr(f"Knee_B_{side}", 22 * lift_b, 0, 0)
                wr(f"Ankle_B_{side}", -14 * lift_b, 0, 0)
        elif clip_name == "Attack":
            a = env_attack(u, 0.30, 0.50, 0.94)
            snap = pulse(u, 0.50, 0.16)
            wl("Pelvis", 0.0, -0.22 * max(0.0, a), 0.05 * snap)
            wr("Spine2", 16 * a, 0, 0)
            wr("EyeLid", -28 * snap, 0, 0)
            ws("VortexEye", 1.0 + 0.34 * snap, 1.0 + 0.34 * snap, 1.0 + 0.34 * snap)
            for side in ("L", "R"):
                s = 1 if side == "L" else -1
                wr(f"RibArch_F_{side}", -16 * snap, -18 * s * snap, 0)
                wr(f"Hip_F_{side}", -24 * a, 0, 0)
        elif clip_name == "Defend":
            g = pulse(u, 0.45, 0.44)
            wl("Pelvis", 0.0, 0.0, -0.12 * g)
            wr("EyeLid", 28 * g, 0, 0)
            ws("VortexEye", 1.0 - 0.20 * g, 1.0 - 0.20 * g, 1.0 - 0.20 * g)
            for side in ("L", "R"):
                s = 1 if side == "L" else -1
                wr(f"RibArch_F_{side}", 0, 18 * s * g, 0)
                wr(f"RibArch_B_{side}", 0, 16 * s * g, 0)
                wr(f"Hip_F_{side}", 16 * g, 14 * s * g, 0)
        elif clip_name == "CastMagic":
            ch = pulse(u, 0.52, 0.42)
            vib = math.sin(u * 10 * math.pi) * ch
            wl("Pelvis", 0.0, 0.0, 0.10 * ch)
            wr("ArchCrown", -10 * ch + 4 * vib, 0, 0)
            wr("EyeLid", -30 * ch, 0, 0)
            ws("VortexEye", 1.0 + 0.46 * ch, 1.0 + 0.46 * ch, 1.0 + 0.46 * ch)
            for side in ("L", "R"):
                s = 1 if side == "L" else -1
                wr(f"RibArch_F_{side}", 0, -24 * s * ch, 0)
                wr(f"RibArch_B_{side}", 0, -20 * s * ch, 0)
        elif clip_name == "Skill":
            # Cathedral rib heave & forward vortex surge!
            wind = pulse(u, 0.24, 0.20)
            surge = pulse(u, 0.54, 0.20)
            wl("Pelvis", 0.0, -0.24 * surge, -0.08 * wind + 0.20 * surge)
            wr("Spine1", -12 * wind + 16 * surge, 0, 0)
            wr("EyeLid", -32 * surge, 0, 0)
            ws("VortexEye", 1.0 + 0.52 * surge, 1.0 + 0.52 * surge, 1.0 + 0.52 * surge)
            for side in ("L", "R"):
                s = 1 if side == "L" else -1
                wr(f"RibArch_F_{side}", -14 * surge, -26 * s * surge, 0)
                wr(f"Hip_F_{side}", 24 * wind - 26 * surge, 0, 0)
                wr(f"Hip_B_{side}", -20 * wind + 22 * surge, 0, 0)
        elif clip_name == "Death":
            d = ease_in_out(min(1.0, u / 0.80))
            stagger = pulse(u, 0.22, 0.20)
            wl("Pelvis", 0.0, 0.10 * d, 0.05 * stagger - 0.36 * d)
            wr("Pelvis", 18 * d, 64 * d, 12 * d)
            wr("EyeLid", 34 * d, 0, 0)
            ws("VortexEye", 1.0 - 0.42 * d, 1.0 - 0.42 * d, 1.0 - 0.42 * d)
            for side in ("L", "R"):
                s = 1 if side == "L" else -1
                wr(f"Hip_F_{side}", 28 * d, 26 * s * d, 0)
                wr(f"Hip_B_{side}", -24 * d, -22 * s * d, 0)

    # --- 4. SACO BAROMETRO VACUO (Floating3D 0.95m Pressure Dome + Tripod) ---
    elif species_id == "saco_barometro_vacuo":
        tripod = ("FL", "FR", "B")
        ports = ("Porthole_L", "Porthole_R", "PortholeEye_F")
        if clip_name == "Spawn":
            e = smoothstep(u)
            pop = pulse(u, 0.72, 0.24)
            wl("Pelvis", 0.0, 0.0, -0.24 * (1 - e) + 0.18 * pop)
            ws("PressureDome", 0.85 + 0.15 * e + 0.14 * pop, 0.85 + 0.15 * e + 0.14 * pop, 0.85 + 0.15 * e + 0.14 * pop)
        elif clip_name == "Idle":
            # Graceful Floating3D bob + organic dual-frequency pitch/roll + pulsing portholes!
            b1 = math.sin(two_pi * u)
            c1 = math.cos(two_pi * u)
            b2 = math.sin(two_pi * 2.0 * u)
            wl("Pelvis", 0.032 * c1, 0.018 * b2, 0.125 * b1)
            wr("Pelvis", 6.0 * b1, 7.0 * c1, 5.0 * b1)
            wr("PressureDome", -3.0 * b1, -4.0 * c1, 6.0 * b2)
            ps = 1.0 + 0.10 * (0.5 - 0.5 * math.cos(two_pi * 2.0 * u))
            for pn in ports:
                ws(pn, ps, ps, ps)
            for idx, tg in enumerate(tripod):
                ang = two_pi * u + idx * 2.094
                wr(f"Hip_{tg}", 10.0 * math.sin(ang), 8.0 * math.cos(ang), 0)
        elif clip_name == "Walk":
            p1 = math.sin(two_pi * u)
            c1 = math.cos(two_pi * u)
            p2 = math.sin(two_pi * 2.0 * u)
            wl("Pelvis", 0.025 * p1, 0.0, 0.110 + 0.095 * p2)
            wr("Pelvis", 12.0 + 5.0 * p2, 8.0 * p1, 6.0 * p1)
            for idx, tg in enumerate(tripod):
                ph = math.sin(two_pi * u + idx * 2.094)
                wr(f"Hip_{tg}", 22.0 * ph, 0, 0)
                wr(f"Knee_{tg}", -18.0 * max(0.0, ph), 0, 0)
        elif clip_name == "Attack":
            a = env_attack(u, 0.30, 0.50, 0.94)
            snap = pulse(u, 0.50, 0.16)
            wl("Pelvis", 0.0, -0.24 * max(0.0, a), 0.12 * snap)
            wr("Pelvis", 20 * a, 0, 0)
            ws("PressureDome", 1.0 + 0.18 * snap, 1.0 + 0.18 * snap, 1.0 + 0.14 * snap)
            for pn in ports:
                ws(pn, 1.0 + 0.28 * snap, 1.0 + 0.28 * snap, 1.0 + 0.28 * snap)
            for tg in tripod:
                wr(f"Hip_{tg}", -28 * snap, 0, 0)
        elif clip_name == "Defend":
            g = pulse(u, 0.45, 0.44)
            wl("Pelvis", 0.0, 0.0, 0.06 * g)
            ws("PressureDome", 1.0 + 0.18 * g, 1.0 + 0.18 * g, 1.0 - 0.12 * g)
            for tg in tripod:
                wr(f"Hip_{tg}", -26 * g, 0, 0)
                wr(f"Knee_{tg}", 24 * g, 0, 0)
        elif clip_name == "CastMagic":
            ch = pulse(u, 0.52, 0.42)
            vib = math.sin(u * 12 * math.pi) * ch
            wl("Pelvis", 0.0, 0.0, 0.26 * ch)
            wr("Pelvis", -8 * ch + 5 * vib, 6 * vib, 0)
            ws("PressureDome", 1.0 + 0.24 * ch, 1.0 + 0.24 * ch, 1.0 + 0.26 * ch)
            for pn in ports:
                ws(pn, 1.0 + 0.36 * ch, 1.0 + 0.36 * ch, 1.0 + 0.36 * ch)
        elif clip_name == "Skill":
            # Barometric decompression pulse!
            wind = pulse(u, 0.24, 0.20)
            burst = pulse(u, 0.54, 0.20)
            wl("Pelvis", 0.0, -0.22 * burst, -0.06 * wind + 0.40 * burst)
            wr("Pelvis", -12 * wind + 16 * burst, 10 * math.sin(u * 4 * math.pi) * burst, 0)
            ws("PressureDome", 1.0 - 0.14 * wind + 0.30 * burst, 1.0 - 0.14 * wind + 0.30 * burst, 1.0 + 0.22 * burst)
            for pn in ports:
                ws(pn, 1.0 + 0.42 * burst, 1.0 + 0.42 * burst, 1.0 + 0.42 * burst)
        elif clip_name == "Death":
            d = ease_in_out(min(1.0, u / 0.80))
            stagger = pulse(u, 0.22, 0.20)
            wl("Pelvis", 0.0, 0.08 * d, 0.08 * stagger - 0.36 * d)
            wr("Pelvis", 28 * d, 68 * d, 18 * d)
            ws("PressureDome", 1.0 - 0.22 * d, 1.0 - 0.22 * d, 1.0 - 0.28 * d)

    # --- 5. FENDA MANDIBULA TRICEFALA (Apex Grounded Split Vertical Maw) ---
    elif species_id == "fenda_mandibula_tricefala":
        tripod = ("FL", "FR", "B")
        if clip_name == "Spawn":
            e = smoothstep(u)
            roar = pulse(u, 0.72, 0.24)
            wl("Pelvis", 0.0, 0.0, -0.22 * (1 - e))
            wr("JawL_Base", 0,  18 * roar, 0)
            wr("JawR_Base", 0, -18 * roar, 0)
            wr("JawC_Base", -12 * roar, 0, 0)
            ws("InnerMaw_High", 0.85 + 0.15 * e + 0.16 * roar, 1.0, 0.90 + 0.10 * e + 0.10 * roar)
        elif clip_name == "Idle":
            b1 = math.sin(two_pi * u)
            b2 = math.sin(two_pi * 2.0 * u)
            wl("Pelvis", 0.0, 0.0, 0.024 * b1)
            wr("Spine1", 3.5 * b1, 2.5 * b1, 4.0 * b1)
            # Split maw gently breathes open & shut outward!
            jaw_open = 4.0 + 5.0 * (0.5 - 0.5 * math.cos(two_pi * 2.0 * u))
            wr("JawL_Base", 0,  jaw_open, 0)
            wr("JawR_Base", 0, -jaw_open, 0)
            wr("JawC_Base", -4.0 * b1, 0, 0)
            wr("JawL_Tip", 0,  3.5 * b2, 0)
            wr("JawR_Tip", 0, -3.5 * b2, 0)
            ws("InnerMaw_Low", 1.0 + 0.08 * (0.5 - 0.5 * math.cos(two_pi * 2.0 * u)), 1.0, 1.0)
        elif clip_name == "Walk":
            p1 = math.sin(two_pi * u)
            p2 = math.sin(two_pi * 2.0 * u)
            wl("Pelvis", 0.0, 0.0, 0.044 * abs(p1))
            wr("Pelvis", 4.5 * p2, 5.0 * p1, 4.0 * p1)
            wr("JawL_Base", 0,  6.5 * abs(p1), 0)
            wr("JawR_Base", 0, -6.5 * abs(p1), 0)
            for idx, tg in enumerate(tripod):
                ph = math.sin(two_pi * u + idx * 2.094)
                lift = max(0.0, math.cos(two_pi * u + idx * 2.094))
                wr(f"Hip_{tg}", 26 * ph, 0, 0)
                wr(f"Knee_{tg}", -24 * lift, 0, 0)
                wr(f"Foot_{tg}", 14 * lift, 0, 0)
        elif clip_name == "Attack":
            a = env_attack(u, 0.30, 0.50, 0.94)
            snap = pulse(u, 0.50, 0.16)
            wind = max(0.0, -a)
            wl("Pelvis", 0.0, -0.22 * max(0.0, a), 0.04 * snap)
            wr("Spine1", 16 * a, 0, 0)
            wr("JawL_Base", 0,  26 * wind - 10 * snap, 0)
            wr("JawR_Base", 0, -26 * wind + 10 * snap, 0)
            wr("JawC_Base", -16 * wind + 14 * snap, 0, 0)
            ws("InnerMaw_High", 1.0 + 0.16 * wind, 1.0 + 0.12 * snap, 1.0 + 0.10 * snap)
        elif clip_name == "Defend":
            g = pulse(u, 0.45, 0.44)
            wl("Pelvis", 0.0, 0.0, -0.10 * g)
            wr("JawL_Base", 0, -10 * g, 0)
            wr("JawR_Base", 0,  10 * g, 0)
            wr("JawC_Base", 10 * g, 0, 0)
            for tg in tripod:
                wr(f"Hip_{tg}", 14 * g, 0, 0)
        elif clip_name == "CastMagic":
            ch = pulse(u, 0.52, 0.42)
            vib = math.sin(u * 12 * math.pi) * ch
            wl("Pelvis", 0.0, 0.0, 0.08 * ch)
            wr("JawL_Base", 0,  24 * ch + 4 * vib, 0)
            wr("JawR_Base", 0, -24 * ch - 4 * vib, 0)
            wr("JawC_Base", -16 * ch, 0, 0)
            ws("InnerMaw_Low", 1.0 + 0.18 * ch, 1.0 + 0.14 * ch, 1.0 + 0.10 * ch)
            ws("InnerMaw_High", 1.0 + 0.22 * ch, 1.0 + 0.16 * ch, 1.0 + 0.12 * ch)
        elif clip_name == "Skill":
            # Apex tricephalic maw fissure lunge!
            wind = pulse(u, 0.24, 0.20)
            lunge = pulse(u, 0.54, 0.18)
            wl("Pelvis", 0.0, -0.26 * lunge, -0.06 * wind + 0.16 * lunge)
            wr("Spine1", -14 * wind + 22 * lunge, 0, 0)
            wr("JawL_Base", 0,  28 * wind + 18 * lunge, 0)
            wr("JawR_Base", 0, -28 * wind - 18 * lunge, 0)
            wr("JawC_Base", -20 * wind + 12 * lunge, 0, 0)
            ws("InnerMaw_High", 1.0 + 0.24 * (wind + lunge), 1.0 + 0.18 * lunge, 1.0 + 0.12 * lunge)
        elif clip_name == "Death":
            d = ease_in_out(min(1.0, u / 0.80))
            stagger = pulse(u, 0.22, 0.20)
            wl("Pelvis", 0.0, 0.10 * d, 0.04 * stagger - 0.30 * d)
            wr("Pelvis", 22 * d, 68 * d, 14 * d)
            wr("JawL_Base", 0,  20 * d, 0)
            wr("JawR_Base", 0, -20 * d, 0)
            wr("JawC_Base", 16 * d, 0, 0)

    # --- 6. NODULO ANCORA OBSIDIANA (Elite Floating3D 0.85m Obsidian Cube + Slit Eye) ---
    elif species_id == "nodulo_ancora_obsidiana":
        nods = ("Nodule_F_L", "Nodule_F_R", "Nodule_B_L", "Nodule_B_R")
        if clip_name == "Spawn":
            e = smoothstep(u)
            pop = pulse(u, 0.72, 0.24)
            wl("Core", 0.0, 0.0, -0.28 * (1 - e) + 0.18 * pop)
            wr("EyeLid_L", 0, -18 * (1 - e) + 12 * pop, 0)
            wr("EyeLid_R", 0,  18 * (1 - e) - 12 * pop, 0)
            for nn in nods:
                ws(nn, 0.8 + 0.2 * e + 0.22 * pop, 0.8 + 0.2 * e + 0.22 * pop, 0.8 + 0.2 * e + 0.22 * pop)
        elif clip_name == "Idle":
            # Monolithic floating sinusoidal bob + heavy organic pitch/roll + slit-eye blink!
            b1 = math.sin(two_pi * u)
            c1 = math.cos(two_pi * u)
            b2 = math.sin(two_pi * 2.0 * u)
            wl("Core", 0.024 * c1, 0.0, 0.115 * b1)
            wr("Core", 4.5 * b1, 5.5 * c1, 4.0 * b1)
            es = 1.0 + 0.12 * (0.5 - 0.5 * math.cos(two_pi * 2.0 * u))
            ws("EyeSlit", es, 1.0, es)
            wr("EyeLid_L", 0, 0, 7.0 * b2)
            wr("EyeLid_R", 0, 0, -7.0 * b2)
            for side in ("L", "R"):
                s = 1 if side == "L" else -1
                wr(f"Hip_F_{side}", 8.0 * b1, 4.0 * s * c1, 0)
                wr(f"Hip_B_{side}", -8.0 * b1, -4.0 * s * c1, 0)
        elif clip_name == "Walk":
            p1 = math.sin(two_pi * u)
            c1 = math.cos(two_pi * u)
            p2 = math.sin(two_pi * 2.0 * u)
            wl("Core", 0.0, 0.0, 0.100 + 0.082 * p2)
            wr("Core", 9.0 + 4.5 * p2, 6.0 * p1, 5.0 * p1)
            for side in ("L", "R"):
                s = 1 if side == "L" else -1
                wr(f"Hip_F_{side}", 24 * s * p1, 0, 0)
                wr(f"Knee_F_{side}", -18 * max(0.0, s * c1), 0, 0)
                wr(f"Hip_B_{side}", -24 * s * p1, 0, 0)
                wr(f"Knee_B_{side}", 18 * max(0.0, -s * c1), 0, 0)
        elif clip_name == "Attack":
            a = env_attack(u, 0.30, 0.50, 0.94)
            snap = pulse(u, 0.50, 0.16)
            wl("Core", 0.0, -0.24 * max(0.0, a), 0.12 * snap)
            wr("Core", 18 * a, 0, 0)
            ws("EyeSlit", 1.0 + 0.34 * snap, 1.0, 1.0 + 0.34 * snap)
            for nn in nods:
                ws(nn, 1.0 + 0.28 * snap, 1.0 + 0.28 * snap, 1.0 + 0.28 * snap)
            for side in ("L", "R"):
                wr(f"Hip_F_{side}", -26 * snap, 0, 0)
        elif clip_name == "Defend":
            g = pulse(u, 0.45, 0.44)
            wl("Core", 0.0, 0.0, -0.04 * g)
            wr("EyeLid_L", 0, 0, -24 * g)
            wr("EyeLid_R", 0, 0,  24 * g)
            for side in ("L", "R"):
                s = 1 if side == "L" else -1
                wr(f"Hip_F_{side}", -18 * g, 20 * s * g, 0)
                wr(f"Hip_B_{side}",  18 * g, -20 * s * g, 0)
        elif clip_name == "CastMagic":
            ch = pulse(u, 0.52, 0.42)
            vib = math.sin(u * 10 * math.pi) * ch
            wl("Core", 0.0, 0.0, 0.24 * ch)
            wr("Core", -6 * ch + 4 * vib, 5 * vib, 0)
            ws("EyeSlit", 1.0 + 0.46 * ch, 1.0 + 0.20 * ch, 1.0 + 0.46 * ch)
            for nn in nods:
                ws(nn, 1.0 + 0.36 * ch, 1.0 + 0.36 * ch, 1.0 + 0.36 * ch)
        elif clip_name == "Skill":
            # Gravitational anchor monolith drop!
            wind = pulse(u, 0.24, 0.20)
            rise = pulse(u, 0.46, 0.18)
            slam = pulse(u, 0.72, 0.18)
            wl("Core", 0.0, -0.22 * rise, -0.04 * wind + 0.42 * rise - 0.06 * slam)
            wr("Core", -12 * wind + 16 * slam, 0, 0)
            ws("EyeSlit", 1.0 + 0.48 * slam, 1.0, 1.0 + 0.48 * slam)
            for nn in nods:
                ws(nn, 1.0 + 0.40 * (rise + slam), 1.0 + 0.40 * (rise + slam), 1.0 + 0.40 * (rise + slam))
        elif clip_name == "Death":
            d = ease_in_out(min(1.0, u / 0.80))
            stagger = pulse(u, 0.22, 0.20)
            wl("Core", 0.0, 0.10 * d, 0.06 * stagger - 0.38 * d)
            wr("Core", 26 * d, 68 * d, 16 * d)
            ws("EyeSlit", 1.0 - 0.44 * d, 1.0, 1.0 - 0.44 * d)

    # --- 7. ESTRELA PILAR SEIS LOBULOS (Grounded 6-Lobe Radial Hex Pillar) ---
    elif species_id == "estrela_pilar_seis_lobulos":
        if clip_name == "Spawn":
            e = smoothstep(u)
            pop = pulse(u, 0.72, 0.24)
            wl("Pelvis", 0.0, 0.0, -0.22 * (1 - e))
            ws("CrownCap", 0.84 + 0.16 * e + 0.16 * pop, 0.84 + 0.16 * e + 0.16 * pop, 0.86 + 0.14 * e + 0.14 * pop)
            for k in range(6):
                ws(f"Lobe_{k}", 1.0 + 0.14 * pop, 1.0 + 0.14 * pop, 1.0 + 0.12 * pop)
        elif clip_name == "Idle":
            b1 = math.sin(two_pi * u)
            b2 = math.sin(two_pi * 2.0 * u)
            wl("Pelvis", 0.0, 0.0, 0.024 * b1)
            wr("Core", 2.5 * b1, 2.5 * math.cos(two_pi * u), 0)
            ws("CrownCap", 1.0 + 0.05 * b2, 1.0 + 0.05 * b2, 1.0 + 0.06 * b1)
            for k in range(6):
                ph = math.sin(two_pi * u + k * 1.047)
                ws(f"Lobe_{k}", 1.0 + 0.06 * ph, 1.0 + 0.06 * ph, 1.0 + 0.05 * (-ph))
        elif clip_name == "Walk":
            # Hexagonal alternating tripod gait (even vs odd sectors!)
            p1 = math.sin(two_pi * u)
            c1 = math.cos(two_pi * u)
            p2 = math.sin(two_pi * 2.0 * u)
            wl("Pelvis", 0.0, 0.0, 0.044 * abs(p1))
            wr("Pelvis", 4.0 * p2, 4.5 * p1, 4.0 * p1)
            for k in range(6):
                sgn = 1.0 if (k % 2 == 0) else -1.0
                lift = max(0.0, sgn * c1)
                wr(f"Hip_{k}", 22 * sgn * p1, 0, 0)
                wr(f"Knee_{k}", -18 * lift, 0, 0)
                wr(f"Foot_{k}", 12 * lift, 0, 0)
        elif clip_name == "Attack":
            a = env_attack(u, 0.30, 0.50, 0.94)
            snap = pulse(u, 0.50, 0.16)
            wl("Pelvis", 0.0, -0.20 * max(0.0, a), 0.06 * snap)
            wr("Core", 14 * a, 0, 0)
            for k in range(6):
                ws(f"Lobe_{k}", 1.0 + 0.22 * snap, 1.0 + 0.22 * snap, 1.0 + 0.16 * snap)
            # Front two pillars (0=FL, 5=FR) slam forward!
            wr("Hip_0", -26 * snap, 0, 0)
            wr("Hip_5", -26 * snap, 0, 0)
        elif clip_name == "Defend":
            g = pulse(u, 0.45, 0.44)
            wl("Pelvis", 0.0, 0.0, -0.14 * g)
            ws("CrownCap", 1.0 + 0.16 * g, 1.0 + 0.16 * g, 1.0 - 0.14 * g)
            for k in range(6):
                ws(f"Lobe_{k}", 1.0 + 0.18 * g, 1.0 + 0.18 * g, 1.0 - 0.10 * g)
        elif clip_name == "CastMagic":
            ch = pulse(u, 0.52, 0.42)
            wl("Pelvis", 0.0, 0.0, 0.10 * ch)
            ws("CrownCap", 1.0 + 0.24 * ch, 1.0 + 0.24 * ch, 1.0 + 0.26 * ch)
            for k in range(6):
                ws(f"Lobe_{k}", 1.0 + 0.28 * ch, 1.0 + 0.28 * ch, 1.0 + 0.22 * ch)
        elif clip_name == "Skill":
            # Radial six-lobe nova stomp!
            wind = pulse(u, 0.24, 0.20)
            hop = pulse(u, 0.48, 0.18)
            slam = pulse(u, 0.72, 0.18)
            wl("Pelvis", 0.0, -0.14 * slam, -0.10 * wind + 0.34 * hop - 0.08 * slam)
            ws("CrownCap", 1.0 + 0.26 * slam, 1.0 + 0.26 * slam, 1.0 + 0.22 * hop)
            for k in range(6):
                ws(f"Lobe_{k}", 1.0 + 0.30 * slam, 1.0 + 0.30 * slam, 1.0 + 0.20 * (hop + slam))
                wr(f"Hip_{k}", 20 * hop - 22 * slam, 0, 0)
        elif clip_name == "Death":
            d = ease_in_out(min(1.0, u / 0.80))
            stagger = pulse(u, 0.22, 0.20)
            wl("Pelvis", 0.0, 0.08 * d, 0.04 * stagger - 0.32 * d)
            wr("Pelvis", 14 * d, 32 * d, 10 * d)
            ws("CrownCap", 1.0 - 0.18 * d, 1.0 - 0.18 * d, 1.0 - 0.24 * d)
            for k in range(6):
                ws(f"Lobe_{k}", 1.0 - 0.18 * d, 1.0 - 0.18 * d, 1.0 - 0.18 * d)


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
        act.id_root = "OBJECT"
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

    reset_all_pose({pb.name: pb for pb in arm_obj.pose.bones})
    bpy.context.scene.frame_set(0)
    bpy.context.view_layer.update()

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
        use_armature_deform_only=False,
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

    default_act = arm.animation_data.action.name if (arm.animation_data and arm.animation_data.action) else None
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

    size_bytes = os.path.getsize(fbx_path)
    assert size_bytes > 200_000, f"{species_id}: FBX too small ({size_bytes} bytes)"

    # Strip Blender armature| prefix if Blender added one only when reporting; preserve exact imported takeName
    return {
        "bones": len(arm.data.bones),
        "tris": n_tris,
        "verts": len(me_obj.data.vertices),
        "nans": nans,
        "loose_verts": loose_v,
        "unweighted": n_unweighted,
        "max_weights": max_weights,
        "fbx_bytes": size_bytes,
        "default_action": default_act,
        "take_map": take_map,
        "frame_ranges": frame_ranges,
        "rt_seams": rt_seams,
        "bbox_size": [round(float(x), 3) for x in me_obj.dimensions],
    }


# ---------------------------------------------------------------------------
# Cycles CPU QA Contact Sheet & Studio Bust Portrait Renderer (NO denoiser)
# ---------------------------------------------------------------------------
def setup_qa_scene(mesh_obj, res=QA_TILE_RES, samples=QA_SAMPLES):
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = samples
    scene.cycles.use_denoising = False
    scene.cycles.use_adaptive_sampling = False
    scene.cycles.max_bounces = 2
    scene.cycles.diffuse_bounces = 1
    scene.cycles.glossy_bounces = 1
    scene.cycles.transparent_max_bounces = 4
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
        bg.inputs[0].default_value = (0.045, 0.052, 0.072, 1.0)
        bg.inputs[1].default_value = 1.0

    def add_light(name, loc, rot_deg, energy, color):
        ld = bpy.data.lights.new(name, type="AREA")
        ld.energy = energy
        ld.color = color
        lo = bpy.data.objects.new(name, ld)
        lo.location = loc
        lo.rotation_euler = Euler([math.radians(a) for a in rot_deg], "XYZ")
        bpy.context.collection.objects.link(lo)

    add_light("Key",  (2.6, -2.8, 3.0), (50, 0, 42), 185, (1.0, 0.95, 0.88))
    add_light("Fill", (-2.6, -2.0, 1.8), (68, 0, -52), 120, (0.74, 0.86, 1.0))
    add_light("Rim",  (0.2, 2.8, 2.4), (-125, 0, 180), 175, (0.90, 0.86, 1.0))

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


def draw_skeleton_overlay(img_path, arm_obj, cam, res=QA_TILE_RES):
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

    # Portrait framing tuned per creature silhouette (bust focus on head/eye/dome/maw)
    focus_map = {
        "quilha_ossaria_vacuo":        (Vector((0.0, -0.36, 0.50)), Vector((0.88, -2.02, 0.86)), 46.0),
        "mola_abissal_ventosa":        (Vector((0.0, -0.06, 1.18)), Vector((1.02, -2.38, 1.62)), 44.0),
        "vertebra_catedral_ambulante": (Vector((0.0, -0.28, 0.94)), Vector((1.10, -2.52, 1.24)), 44.0),
        "saco_barometro_vacuo":        (Vector((0.0, -0.08, 1.18)), Vector((0.92, -2.26, 1.48)), 44.0),
        "fenda_mandibula_tricefala":   (Vector((0.0, -0.08, 1.22)), Vector((0.94, -2.18, 1.42)), 44.0),
        "nodulo_ancora_obsidiana":     (Vector((0.0, -0.24, 1.16)), Vector((1.16, -2.56, 1.46)), 44.0),
        "estrela_pilar_seis_lobulos":  (Vector((0.0, -0.08, 1.08)), Vector((1.18, -2.56, 1.56)), 42.0),
    }
    tgt, loc, lens = focus_map[species_id]
    cam.data.lens = lens
    cam.location = loc
    cam.rotation_euler = (tgt - cam.location).normalized().to_track_quat("-Z", "Y").to_euler()

    scene.render.resolution_x = PORTRAIT_SIZE
    scene.render.resolution_y = PORTRAIT_SIZE
    scene.cycles.samples = PORTRAIT_SAMPLES
    scene.cycles.use_denoising = False
    scene.render.film_transparent = True
    out_p = os.path.join(PORTRAITS_OUT, f"pm_{species_id}.png")
    scene.render.filepath = out_p
    bpy.ops.render.render(write_still=True)
    scene.render.film_transparent = False
    print(f"  [PORTRAIT] Saved {out_p} ({PORTRAIT_SIZE}x{PORTRAIT_SIZE}, Cycles {PORTRAIT_SAMPLES}spp)", flush=True)
    return out_p


def render_species_qa_row(species_id, arm_obj, mesh_obj, do_portrait=True):
    os.makedirs(QA_TILES_DIR, exist_ok=True)
    cam, center, dist, mn, mx = setup_qa_scene(mesh_obj, res=QA_TILE_RES, samples=QA_SAMPLES)
    pb_map = {pb.name: pb for pb in arm_obj.pose.bones}
    arm_obj.animation_data.use_nla = False

    if do_portrait:
        render_studio_portrait(species_id, arm_obj, mesh_obj, cam, mn, mx)

    scene = bpy.context.scene
    scene.render.resolution_x = QA_TILE_RES
    scene.render.resolution_y = QA_TILE_RES
    scene.cycles.samples = QA_SAMPLES
    scene.cycles.use_denoising = False
    cam.data.lens = 42.0
    scene.render.film_transparent = False

    # 8 QA columns: X-ray skeleton + Idle + Walk + Attack + Defend + CastMagic + Skill + Death
    poses = [
        ("Skeleton",  None,        0),
        ("Idle",      "Idle",      22),
        ("Walk",      "Walk",      12),
        ("Attack",    "Attack",    16),
        ("Defend",    "Defend",    16),
        ("CastMagic", "CastMagic", 25),
        ("Skill",     "Skill",     29),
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

        depsgraph = bpy.context.evaluated_depsgraph_get()
        eval_obj = mesh_obj.evaluated_get(depsgraph)
        eval_me = eval_obj.to_mesh()
        n_ev = len(eval_me.vertices)
        ev_co = np.empty(n_ev * 3, dtype=np.float32)
        eval_me.vertices.foreach_get("co", ev_co)
        eval_obj.to_mesh_clear()
        ev_co = ev_co.reshape(-1, 3)
        ev_mn = ev_co.min(axis=0)
        ev_mx = ev_co.max(axis=0)
        ev_center = Vector(((ev_mn[0] + ev_mx[0]) * 0.5, (ev_mn[1] + ev_mx[1]) * 0.5, (ev_mn[2] + ev_mx[2]) * 0.5))
        ev_rad = float(max(ev_mx[0] - ev_mn[0], ev_mx[1] - ev_mn[1], ev_mx[2] - ev_mn[2]) * 0.5)
        ev_dist = max(dist, ev_rad * 3.45)

        cam.location = ev_center + Vector((ev_dist * 0.62, -ev_dist * 0.78, ev_dist * 0.28))
        cam.rotation_euler = (ev_center - cam.location).normalized().to_track_quat("-Z", "Y").to_euler()

        tp = os.path.join(QA_TILES_DIR, f"{species_id}_{label}.png")
        scene.render.filepath = tp
        bpy.ops.render.render(write_still=True)

        if label == "Skeleton":
            draw_skeleton_overlay(tp, arm_obj, cam, res=QA_TILE_RES)
        tile_paths.append((label, tp))

    arm_obj.animation_data.action = None
    arm_obj.animation_data.use_nla = True
    return tile_paths


def assemble_qa_sheet(all_rows):
    cols = ["X-Ray Skeleton", "Idle", "Walk", "Attack", "Defend", "CastMagic", "Skill", "Death"]
    tw = th = QA_TILE_RES
    pad_l = 236
    pad_t = 52
    W = pad_l + len(cols) * tw
    H = pad_t + len(all_rows) * th
    sheet = Image.new("RGB", (W, H), (14, 18, 26))
    draw = ImageDraw.Draw(sheet)

    try:
        font_hdr = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 19)
        font_lbl = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 13)
        font_sub = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf", 11)
    except Exception:
        font_hdr = font_lbl = font_sub = ImageFont.load_default()

    for ci, cname in enumerate(cols):
        x = pad_l + ci * tw + tw // 2
        draw.text((x, 26), cname, fill=(140, 225, 255), font=font_hdr, anchor="mm")

    for ri, (sid, stats, em_mode, loco, tile_paths) in enumerate(all_rows):
        y0 = pad_t + ri * th
        draw.rectangle([0, y0, pad_l - 2, y0 + th - 2], fill=(20, 26, 38))
        name_txt = f"pm_{sid}"
        draw.text((10, y0 + 54), name_txt[:26], fill=(245, 248, 255), font=font_lbl)
        if len(name_txt) > 26:
            draw.text((10, y0 + 70), name_txt[26:], fill=(245, 248, 255), font=font_lbl)
        draw.text((10, y0 + 96),  f"Bones: {stats['bones']} | {loco}", fill=(160, 220, 255), font=font_sub)
        draw.text((10, y0 + 114), f"Tris: {stats['tris']} ({stats['verts']}v)", fill=(160, 220, 255), font=font_sub)
        draw.text((10, y0 + 132), f"FBX: {stats['fbx_bytes'] / 1e6:.2f} MB", fill=(160, 255, 190), font=font_sub)
        max_s = max(stats["rt_seams"].values())
        draw.text((10, y0 + 150), f"Seam max: {max_s:.6f}", fill=(160, 255, 190), font=font_sub)
        draw.text((10, y0 + 168), f"Emissive: {em_mode}", fill=(255, 210, 140), font=font_sub)
        draw.text((10, y0 + 186), f"MaxW/v: {stats['max_weights']} Loose: {stats['loose_verts']}", fill=(160, 255, 190), font=font_sub)
        draw.text((10, y0 + 204), f"DefAct: {str(stats['default_action']).split('|')[-1]}", fill=(190, 220, 255), font=font_sub)

        for ci, (_, tp) in enumerate(tile_paths):
            tile = Image.open(tp).convert("RGB")
            sheet.paste(tile, (pad_l + ci * tw, y0))
            draw.rectangle([pad_l + ci * tw, y0, pad_l + (ci + 1) * tw - 1, y0 + th - 1], outline=(40, 52, 72))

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
    for sid, _, _, _, _ in target_species:
        exclude_metas.append(os.path.join(MODELS_OUT, f"pm_{sid}.fbx.meta"))
        for suf in ("albedo", "normal", "roughness", "emissive"):
            exclude_metas.append(os.path.join(TEXTURES_OUT, f"tex_pm_{sid}_{suf}.png.meta"))
    used_guids = collect_existing_guids(exclude_metas)

    summary = []
    qa_rows = []
    for sid, zdir, exp_bones, em_mode, loco in target_species:
        t0 = time.time()
        print(f"\n========== BUILDING pm_{sid} ({zdir}, {exp_bones}b, em={em_mode}, {loco}) ==========", flush=True)
        mesh_obj = load_clean_mesh(sid, zdir, use_cache=args.use_cache)
        albedo_p, normal_p, rough_p, em_p = build_textures_for_species(sid, zdir, em_mode, mesh_obj)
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
                cam, _, _, mn, mx = setup_qa_scene(mesh_obj, res=PORTRAIT_SIZE, samples=PORTRAIT_SAMPLES)
                render_studio_portrait(sid, arm_obj, mesh_obj, cam, mn, mx)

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
        stats["locomotion"] = loco

        dt = time.time() - t0
        print(f"  [DONE] pm_{sid} in {dt:.1f}s guid={fbx_guid}", flush=True)
        summary.append((sid, stats))
        if tiles:
            qa_rows.append((sid, stats, em_mode, loco, tiles))

    if qa_rows:
        assemble_qa_sheet(qa_rows)

    summary_path = os.path.join(CACHE_DIR, "f59_rig_f7_summary.json")
    with open(summary_path, "w", encoding="utf-8") as f:
        json.dump({sid: st for sid, st in summary}, f, indent=2)

    print("\n========== SUMMARY ==========", flush=True)
    for sid, st in summary:
        print(f"pm_{sid}: bones={st['bones']} tris={st['tris']} verts={st['verts']} "
              f"fbx={st['fbx_bytes']/1e6:.2f}MB seams={st['rt_seams']} nans={st['nans']} "
              f"loose={st['loose_verts']} maxW={st['max_weights']} em={st['emissive_mode']} "
              f"defAct={st['default_action']} fbx_guid={st['fbx_guid']}", flush=True)


if __name__ == "__main__":
    main()
