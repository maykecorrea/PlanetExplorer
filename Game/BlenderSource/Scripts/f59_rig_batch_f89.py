"""
Phase 8 (Eclipse Perpetuo) + Phase 9 (Mar de Nevoa Omega)
Rig, 8-Clip Animation, PBR Textures & Cycles Studio Portraits

Phase 8:
  1. pm_turibulo_vivo_aurora          (zip_18 GLB, Elite,  Hovering 0.40m, 27 bones, extracted emissive)
  2. pm_coluna_cerebro_incandescente  (zip_17 GLB, Apex,   Grounded,       28 bones, extracted emissive)
  3. pm_helio_semente_carnivora       (zip_20 GLB, Normal, Grounded,       27 bones, extracted emissive)
  4. pm_estalagmite_fossil_gelo       (zip_21 OBJ, Normal, Grounded,       26 bones, native texture_emissive.png)

Phase 9:
  5. pm_boia_pulmao_sal_ionico        (zip_22 GLB, Normal, Grounded,       27 bones, native texture_emissive.png)
  6. pm_vela_ossea_tempestade         (zip_23 GLB, Apex,   Grounded,       29 bones, native texture_emissive.png)
  7. pm_sifao_turbina_vivo            (zip_25 GLB, Elite,  Grounded,       29 bones, extracted emissive)
  8. pm_quilha_eletro_mare            (zip_24 GLB, Normal, Hovering 0.55m, 27 bones, extracted emissive)

Usage (Blender 4.0.2):
  blender --background --python Game/BlenderSource/Scripts/f59_rig_batch_f89.py -- [--use-cache] [--only <id>] [--skip-qa] [--skip-portraits]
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
import shutil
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
CACHE_DIR = "/tmp/m_f59_drive/cache/f89"
QA_TILES_DIR = os.path.join(CACHE_DIR, "qa_tiles")
QA_OUT = os.path.join(COORDINATOR_SCRATCH, "f59_rig_f89_qa.png")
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

# (species_id, zip_name, fmt, expected_bones, em_mode)
SPECIES_LIST = [
    ("turibulo_vivo_aurora",         "zip_18", "glb", 27, "extracted"),
    ("coluna_cerebro_incandescente", "zip_17", "glb", 28, "extracted"),
    ("helio_semente_carnivora",      "zip_20", "glb", 27, "extracted"),
    ("estalagmite_fossil_gelo",      "zip_21", "obj", 26, "native"),
    ("boia_pulmao_sal_ionico",       "zip_22", "glb", 27, "native"),
    ("vela_ossea_tempestade",        "zip_23", "glb", 29, "native"),
    ("sifao_turbina_vivo",           "zip_25", "glb", 29, "extracted"),
    ("quilha_eletro_mare",           "zip_24", "glb", 27, "extracted"),
]


# ---------------------------------------------------------------------------
# GUID & .meta Utilities (deterministic prefix pm_f59_f89:, zero collisions)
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
        g = hashlib.sha256(f"pm_f59_f89:{seed}:{i}".encode("utf-8")).hexdigest()[:32]
        if g not in used_guids:
            used_guids.add(g)
            return g
        i += 1


def deterministic_internal_id(seed, used_ids):
    i = 0
    while True:
        h = hashlib.sha256(f"pm_f59_f89_clip:{seed}:{i}".encode("utf-8")).digest()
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
        take_name = take_map[clip_name].split("|")[-1]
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


def build_textures_for_species(species_id, zip_name, fmt, em_mode, mesh_obj):
    os.makedirs(TEXTURES_OUT, exist_ok=True)
    os.makedirs(CACHE_DIR, exist_ok=True)

    raw_diff = os.path.join(CACHE_DIR, f"{species_id}_texture_diffuse.png")
    raw_norm = os.path.join(CACHE_DIR, f"{species_id}_texture_normal.png")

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

    # 3. Roughness (1024x1024 L linear)
    rough_path = os.path.join(TEXTURES_OUT, f"tex_pm_{species_id}_roughness.png")
    if fmt == "obj":
        raw_r = os.path.join(CACHE_DIR, f"{species_id}_texture_roughness.png")
        r_img = Image.open(raw_r).convert("L").resize((TEX_SIZE, TEX_SIZE), Image.Resampling.BILINEAR)
        r_img.save(rough_path, optimize=True)
    else:
        raw_mr = os.path.join(CACHE_DIR, f"{species_id}_texture_metallic-texture_roughness.png")
        mr_img = Image.open(raw_mr).convert("RGB").resize((TEX_SIZE, TEX_SIZE), Image.Resampling.BILINEAR)
        rough_arr = np.asarray(mr_img, dtype=np.uint8)[:, :, 1]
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

        if species_id == "turibulo_vivo_aurora":
            # Radiant orange-gold ember dish on top + small recessed dark-amber front eye under lip
            def dish_zone(co):
                return np.clip((co[:, 2] - 1.58) / 0.10, 0.0, 1.0)

            def eye_zone(co):
                d = np.linalg.norm(co - np.array([0.00, -0.60, 1.38]), axis=1)
                return np.clip(1.0 - d / 0.18, 0.0, 1.0) * (co[:, 1] < -0.42)

            m_dish = rasterize_3d_mask_to_uv(mesh_obj, TEX_SIZE, dish_zone, blur=2.2)
            m_eye = rasterize_3d_mask_to_uv(mesh_obj, TEX_SIZE, eye_zone, blur=2.0)

            orange_vein = np.clip((r - b - 0.18) / 0.26, 0.0, 1.0) * np.clip((r - 0.52) / 0.35, 0.0, 1.0)
            dish_sig = orange_vein * np.clip(m_dish * 1.25, 0.0, 1.0)
            # Highlight hotter orange crevices over paler ridges
            hot = np.clip((r - g - 0.08) / 0.25, 0.0, 1.0) * m_dish
            eye_sig = np.clip((0.36 - lum) / 0.28, 0.0, 1.0) * np.clip((m_eye - 0.20) / 0.50, 0.0, 1.0)

            em = np.zeros_like(alb)
            em += dish_sig[:, :, None] * np.array([1.00, 0.52, 0.16]) * 0.78
            em += hot[:, :, None] * np.array([1.00, 0.78, 0.30]) * 0.48
            em += eye_sig[:, :, None] * np.array([1.00, 0.44, 0.22]) * 0.95

        elif species_id == "coluna_cerebro_incandescente":
            # Glowing golden solar eye at top front + incandescent brain seams between the 4 totem blocks
            def eye_core_zone(co):
                d = np.linalg.norm(co - np.array([0.00, -0.30, 1.66]), axis=1)
                return np.clip(1.0 - d / 0.17, 0.0, 1.0) * (co[:, 1] < -0.20)

            def seams_zone(co):
                return ((co[:, 2] > 0.18) & (co[:, 2] < 1.56)).astype(np.float32)

            m_eye = rasterize_3d_mask_to_uv(mesh_obj, TEX_SIZE, eye_core_zone, blur=2.4)
            m_seam = rasterize_3d_mask_to_uv(mesh_obj, TEX_SIZE, seams_zone, blur=1.8)

            # Solar eye golden iris + hot white-gold center
            gold = np.clip((r - b - 0.12) / 0.26, 0.0, 1.0) * np.clip(m_eye * 1.4, 0.0, 1.0)
            pupil = np.clip((0.30 - lum) / 0.24, 0.0, 1.0) * np.clip((m_eye - 0.35) / 0.45, 0.0, 1.0)
            # Selective recessed pink-red mortar seams only (avoid pale stone)
            pink_seam = np.clip((r - g - 0.17) / 0.14, 0.0, 1.0) * np.clip((r - b - 0.16) / 0.14, 0.0, 1.0)
            pink_seam *= np.clip((0.76 - lum) / 0.28, 0.0, 1.0) * m_seam

            em = np.zeros_like(alb)
            em += gold[:, :, None] * np.array([1.00, 0.68, 0.18]) * 0.92
            em += pupil[:, :, None] * np.array([1.00, 0.90, 0.55]) * 0.72
            em += pink_seam[:, :, None] * np.array([1.00, 0.34, 0.18]) * 0.76

        elif species_id == "helio_semente_carnivora":
            # Deep crimson-amber vertical split toothed maw + subtle warm amber pod fissures
            def maw_zone(co):
                # Narrow vertical slit on -Y face (|x|<0.22, z 0.68..1.66)
                in_x = np.clip(1.0 - np.abs(co[:, 0]) / 0.24, 0.0, 1.0)
                in_z = ((co[:, 2] > 0.68) & (co[:, 2] < 1.66)).astype(np.float32)
                return in_x * in_z * (co[:, 1] < -0.26)

            def fissure_zone(co):
                return ((co[:, 2] > 0.58) & (co[:, 2] < 1.82)).astype(np.float32)

            m_maw = rasterize_3d_mask_to_uv(mesh_obj, TEX_SIZE, maw_zone, blur=2.2)
            m_fis = rasterize_3d_mask_to_uv(mesh_obj, TEX_SIZE, fissure_zone, blur=1.6)

            red_throat = np.clip((r - g - 0.12) / 0.20, 0.0, 1.0) * np.clip((0.68 - lum) / 0.35, 0.0, 1.0)
            maw_sig = np.maximum(red_throat, np.clip((0.28 - lum) / 0.22, 0.0, 1.0)) * np.clip(m_maw * 1.4, 0.0, 1.0)
            fis_sig = np.clip((r - g - 0.23) / 0.14, 0.0, 1.0) * np.clip((0.66 - lum) / 0.28, 0.0, 1.0) * m_fis

            em = np.zeros_like(alb)
            em += maw_sig[:, :, None] * np.array([1.00, 0.36, 0.14]) * 0.96
            em += fis_sig[:, :, None] * np.array([1.00, 0.54, 0.20]) * 0.58

        elif species_id == "sifao_turbina_vivo":
            # Glowing molten-orange circular turbine maw + lateral orange gill slits + faint rear vent
            def maw_zone(co):
                d = np.linalg.norm(co - np.array([0.0, -0.82, 0.87]), axis=1)
                return np.clip(1.0 - d / 0.42, 0.0, 1.0) * (co[:, 1] < -0.60)

            def gill_zone(co):
                return ((np.abs(co[:, 0]) > 0.36) & (co[:, 2] > 0.44) & (co[:, 2] < 0.94)).astype(np.float32)

            def rear_zone(co):
                d = np.linalg.norm(co - np.array([0.0, 0.86, 0.86]), axis=1)
                return np.clip(1.0 - d / 0.22, 0.0, 1.0) * (co[:, 1] > 0.72)

            m_maw = rasterize_3d_mask_to_uv(mesh_obj, TEX_SIZE, maw_zone, blur=2.2)
            m_gill = rasterize_3d_mask_to_uv(mesh_obj, TEX_SIZE, gill_zone, blur=1.8)
            m_rear = rasterize_3d_mask_to_uv(mesh_obj, TEX_SIZE, rear_zone, blur=2.2)

            warm_maw = np.clip((r - b - 0.10) / 0.22, 0.0, 1.0) * m_maw
            dark_core = np.clip((0.22 - lum) / 0.18, 0.0, 1.0) * np.clip((m_maw - 0.25) / 0.45, 0.0, 1.0)
            gill_sig = np.clip((r - g - 0.14) / 0.18, 0.0, 1.0) * np.clip((r - b - 0.16) / 0.18, 0.0, 1.0) * m_gill
            rear_sig = np.clip((0.30 - lum) / 0.24, 0.0, 1.0) * m_rear

            em = np.zeros_like(alb)
            em += warm_maw[:, :, None] * np.array([1.00, 0.48, 0.14]) * 0.92
            em += dark_core[:, :, None] * np.array([1.00, 0.26, 0.08]) * 0.82
            em += gill_sig[:, :, None] * np.array([1.00, 0.40, 0.16]) * 0.85
            em += rear_sig[:, :, None] * np.array([0.95, 0.42, 0.18]) * 0.52

        elif species_id == "quilha_eletro_mare":
            # Twin electric cyan-blue dorsal electro-pads + glowing amber/red front gills & eyes
            def pad_zone(co):
                d_l = np.linalg.norm((co - np.array([ 0.35, -0.10, 0.54])) * np.array([1.4, 0.85, 1.3]), axis=1)
                d_r = np.linalg.norm((co - np.array([-0.35, -0.10, 0.54])) * np.array([1.4, 0.85, 1.3]), axis=1)
                return np.clip(1.0 - np.minimum(d_l, d_r) / 0.32, 0.0, 1.0) * (co[:, 2] > 0.34)

            def front_vent_zone(co):
                return ((co[:, 1] < -0.16) & (co[:, 2] < 0.38)).astype(np.float32)

            m_pad = rasterize_3d_mask_to_uv(mesh_obj, TEX_SIZE, pad_zone, blur=2.2)
            m_vent = rasterize_3d_mask_to_uv(mesh_obj, TEX_SIZE, front_vent_zone, blur=1.8)

            blue_cells = np.clip((b - r - 0.05) / 0.18, 0.0, 1.0) * np.clip((b - 0.28) / 0.40, 0.0, 1.0) * m_pad
            red_vents = np.clip((r - b - 0.14) / 0.16, 0.0, 1.0) * np.clip((r - g - 0.06) / 0.16, 0.0, 1.0) * m_vent

            em = np.zeros_like(alb)
            em += blue_cells[:, :, None] * np.array([0.18, 0.82, 1.00]) * 0.96
            em += red_vents[:, :, None] * np.array([1.00, 0.38, 0.22]) * 0.88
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
        "turibulo_vivo_aurora": 2.2,
        "coluna_cerebro_incandescente": 2.3,
        "helio_semente_carnivora": 2.2,
        "estalagmite_fossil_gelo": 2.8,
        "boia_pulmao_sal_ionico": 1.3,
        "vela_ossea_tempestade": 2.6,
        "sifao_turbina_vivo": 2.2,
        "quilha_eletro_mare": 2.4,
    }
    bsdf.inputs["Emission Strength"].default_value = strength_map.get(species_id, 2.0)


# ---------------------------------------------------------------------------
# Mesh Loading (WELD FIRST -> DECIMATE -> clean loose -> triangulate -> recalc normals -> ground minZ=0)
# ---------------------------------------------------------------------------
def load_clean_mesh(species_id, zip_name, fmt, use_cache=False):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    gc.collect()

    clean_blend = os.path.join(CACHE_DIR, f"{species_id}_clean.blend")
    raw_clean_blend = os.path.join(CACHE_DIR, f"{species_id}_raw_clean.blend")
    if use_cache and os.path.exists(clean_blend):
        bpy.ops.wm.open_mainfile(filepath=clean_blend)
        obj = [o for o in bpy.data.objects if o.type == "MESH"][0]
        obj.name = f"pm_{species_id}_Mesh"
        obj.data.name = f"pm_{species_id}_MeshData"
        return obj
    if use_cache and os.path.exists(raw_clean_blend):
        bpy.ops.wm.open_mainfile(filepath=raw_clean_blend)
        obj = [o for o in bpy.data.objects if o.type == "MESH"][0]
        obj.name = f"pm_{species_id}_Mesh"
        obj.data.name = f"pm_{species_id}_MeshData"
        bpy.ops.wm.save_as_mainfile(filepath=clean_blend)
        return obj

    zdir = os.path.join(EXTRACTED_DIR, zip_name)
    if fmt == "glb":
        bpy.ops.import_scene.gltf(filepath=os.path.join(zdir, "base_basic_pbr.glb"))
    else:
        bpy.ops.wm.obj_import(filepath=os.path.join(zdir, "base.obj"))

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
    if fmt == "glb":
        for im in bpy.data.images:
            if im.packed_file:
                nm = im.name.lower()
                im.filepath_raw = os.path.join(CACHE_DIR, f"{species_id}_{nm}.png")
                im.file_format = "PNG"
                im.save()
    else:
        for fn in ("texture_diffuse.png", "texture_normal.png", "texture_roughness.png", "texture_metallic.png", "texture_emissive.png"):
            src = os.path.join(zdir, fn)
            if os.path.exists(src):
                shutil.copy2(src, os.path.join(CACHE_DIR, f"{species_id}_{fn}"))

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
    if species_id == "turibulo_vivo_aurora":
        # 27 bones: aurora chalice + ember dish + front eye + 3 tripod legs (Hovering 0.40m)
        bones = [
            ("Root",       None,         ( 0.00,  0.00, 0.00), ( 0.00,  0.00, 0.28), False, "root"),
            ("Pelvis",     "Root",       ( 0.00,  0.00, 0.68), ( 0.00,  0.00, 0.92), True,  "core"),
            ("Spine1",     "Pelvis",     ( 0.00,  0.00, 0.92), ( 0.00, -0.02, 1.24), True,  "core"),
            ("Spine2",     "Spine1",     ( 0.00, -0.02, 1.24), ( 0.00, -0.02, 1.50), True,  "core"),
            ("ChaliceRim", "Spine2",     ( 0.00, -0.02, 1.50), ( 0.00, -0.04, 1.66), True,  "rim"),
            ("EmberDish",  "ChaliceRim", ( 0.00, -0.06, 1.66), ( 0.00, -0.08, 1.88), True,  "ember"),
            ("FrontEye",   "Spine2",     ( 0.00, -0.46, 1.38), ( 0.00, -0.66, 1.37), True,  "eye"),
            # Ember Dish 4-way ripple lobes
            ("Ember_F",    "EmberDish",  ( 0.00, -0.26, 1.72), ( 0.00, -0.58, 1.74), True,  "ember_F"),
            ("Ember_B",    "EmberDish",  ( 0.00,  0.18, 1.72), ( 0.00,  0.54, 1.78), True,  "ember_B"),
            ("Ember_L",    "EmberDish",  ( 0.24, -0.06, 1.72), ( 0.60, -0.06, 1.76), True,  "ember_L"),
            ("Ember_R",    "EmberDish",  (-0.24, -0.06, 1.72), (-0.60, -0.06, 1.76), True,  "ember_R"),
            # Chalice Rim 4 corner flanges
            ("Rim_FL",     "ChaliceRim", ( 0.28, -0.26, 1.50), ( 0.62, -0.52, 1.58), True,  "rim_FL"),
            ("Rim_FR",     "ChaliceRim", (-0.28, -0.26, 1.50), (-0.62, -0.52, 1.58), True,  "rim_FR"),
            ("Rim_BL",     "ChaliceRim", ( 0.28,  0.22, 1.52), ( 0.62,  0.50, 1.66), True,  "rim_BL"),
            ("Rim_BR",     "ChaliceRim", (-0.28,  0.22, 1.52), (-0.62,  0.50, 1.66), True,  "rim_BR"),
            # 3 Tripod Legs (measured: FL(0.36,-0.32->0.40,-0.35), FR(-0.37,-0.33->-0.40,-0.36), BK(0,0.40->0,0.42))
            ("Hip_FL",   "Pelvis",   ( 0.28, -0.24, 0.72), ( 0.36, -0.32, 0.48), True, "leg_FL"),
            ("Knee_FL",  "Hip_FL",   ( 0.36, -0.32, 0.48), ( 0.39, -0.34, 0.22), True, "leg_FL"),
            ("Ankle_FL", "Knee_FL",  ( 0.39, -0.34, 0.22), ( 0.40, -0.35, 0.06), True, "leg_FL"),
            ("Foot_FL",  "Ankle_FL", ( 0.40, -0.35, 0.06), ( 0.44, -0.46, 0.02), True, "leg_FL"),
            ("Hip_FR",   "Pelvis",   (-0.28, -0.24, 0.72), (-0.37, -0.33, 0.48), True, "leg_FR"),
            ("Knee_FR",  "Hip_FR",   (-0.37, -0.33, 0.48), (-0.39, -0.35, 0.22), True, "leg_FR"),
            ("Ankle_FR", "Knee_FR",  (-0.39, -0.35, 0.22), (-0.40, -0.36, 0.06), True, "leg_FR"),
            ("Foot_FR",  "Ankle_FR", (-0.40, -0.36, 0.06), (-0.44, -0.47, 0.02), True, "leg_FR"),
            ("Hip_BK",   "Pelvis",   ( 0.00,  0.28, 0.72), ( 0.00,  0.40, 0.48), True, "leg_BK"),
            ("Knee_BK",  "Hip_BK",   ( 0.00,  0.40, 0.48), ( 0.00,  0.42, 0.22), True, "leg_BK"),
            ("Ankle_BK", "Knee_BK",  ( 0.00,  0.42, 0.22), ( 0.00,  0.42, 0.06), True, "leg_BK"),
            ("Foot_BK",  "Ankle_BK", ( 0.00,  0.42, 0.06), ( 0.00,  0.54, 0.02), True, "leg_BK"),
        ]
        return bones

    if species_id == "coluna_cerebro_incandescente":
        # 28 bones: 4 totem blocks + solar eye/eyelids + 6 rune faces + 4 root feet (x3)
        bones = [
            ("Root",      None,       ( 0.00,  0.00, 0.00), ( 0.00,  0.00, 0.20), False, "root"),
            ("Pelvis",    "Root",     ( 0.00,  0.00, 0.14), ( 0.00,  0.00, 0.26), True,  "core"),
            ("Block1",    "Pelvis",   ( 0.00,  0.00, 0.26), ( 0.00,  0.00, 0.58), True,  "blk1"),
            ("Block2",    "Block1",   ( 0.00,  0.00, 0.58), ( 0.00,  0.00, 0.94), True,  "blk2"),
            ("Block3",    "Block2",   ( 0.00,  0.00, 0.94), ( 0.00,  0.00, 1.30), True,  "blk3"),
            ("Block4",    "Block3",   ( 0.00,  0.00, 1.30), ( 0.00, -0.02, 1.66), True,  "blk4"),
            ("CrownCap",  "Block4",   ( 0.00, -0.02, 1.66), ( 0.00, -0.02, 1.88), True,  "crown"),
            ("SolarEye",  "Block4",   ( 0.00, -0.18, 1.66), ( 0.00, -0.34, 1.66), True,  "eye"),
            ("EyeLidTop", "Block4",   ( 0.00, -0.22, 1.76), ( 0.00, -0.34, 1.84), True,  "lid_t"),
            ("EyeLidBot", "Block4",   ( 0.00, -0.22, 1.56), ( 0.00, -0.34, 1.48), True,  "lid_b"),
            # Side rune face plates on blocks 1..3
            ("Rune1_L",   "Block1",   ( 0.14,  0.00, 0.42), ( 0.29,  0.00, 0.42), True,  "blk1_L"),
            ("Rune1_R",   "Block1",   (-0.14,  0.00, 0.42), (-0.29,  0.00, 0.42), True,  "blk1_R"),
            ("Rune2_L",   "Block2",   ( 0.14,  0.00, 0.76), ( 0.29,  0.00, 0.76), True,  "blk2_L"),
            ("Rune2_R",   "Block2",   (-0.14,  0.00, 0.76), (-0.29,  0.00, 0.76), True,  "blk2_R"),
            ("Rune3_L",   "Block3",   ( 0.14,  0.00, 1.12), ( 0.29,  0.00, 1.12), True,  "blk3_L"),
            ("Rune3_R",   "Block3",   (-0.14,  0.00, 1.12), (-0.29,  0.00, 1.12), True,  "blk3_R"),
        ]
        # 4 corner root feet (measured: ±0.28, ±0.29, z=0..0.18)
        for tag, sx, sy in [("FL", 1, -1), ("FR", -1, -1), ("BL", 1, 1), ("BR", -1, 1)]:
            bones += [
                (f"RootHip_{tag}",   "Pelvis",           (0.18*sx, 0.18*sy, 0.20), (0.28*sx, 0.29*sy, 0.12), True, f"foot_{tag}"),
                (f"RootAnkle_{tag}", f"RootHip_{tag}",   (0.28*sx, 0.29*sy, 0.12), (0.36*sx, 0.36*sy, 0.05), True, f"foot_{tag}"),
                (f"RootFoot_{tag}",  f"RootAnkle_{tag}", (0.36*sx, 0.36*sy, 0.05), (0.42*sx, 0.42*sy, 0.01), True, f"foot_{tag}"),
            ]
        return bones

    if species_id == "helio_semente_carnivora":
        # 27 bones: split pod maw (L/R) + 2 upper horns (x2) + 4 wide corner legs (x4)
        bones = [
            ("Root",      None,       ( 0.00,  0.00, 0.00), ( 0.00,  0.00, 0.28), False, "root"),
            ("Pelvis",    "Root",     ( 0.00,  0.00, 0.56), ( 0.00,  0.00, 0.84), True,  "core"),
            ("Spine1",    "Pelvis",   ( 0.00,  0.00, 0.84), ( 0.00,  0.02, 1.18), True,  "core"),
            ("Spine2",    "Spine1",   ( 0.00,  0.02, 1.18), ( 0.00,  0.04, 1.54), True,  "core"),
            ("PodCrown",  "Spine2",   ( 0.00,  0.04, 1.54), ( 0.00,  0.06, 1.88), True,  "crown"),
            # Vertical split toothed maw on -Y face (measured mean (0.0, -0.45, 1.18))
            ("Maw_L",     "Spine1",   ( 0.08, -0.26, 1.18), ( 0.26, -0.52, 1.18), True,  "maw_L"),
            ("Maw_R",     "Spine1",   (-0.08, -0.26, 1.18), (-0.26, -0.52, 1.18), True,  "maw_R"),
            # 2 upper shoulder horns (measured ~ (±0.46, -0.06, 1.42))
            ("Horn_L",    "Spine2",   ( 0.30, -0.06, 1.38), ( 0.44, -0.08, 1.46), True,  "horn_L"),
            ("HornTip_L", "Horn_L",   ( 0.44, -0.08, 1.46), ( 0.54, -0.10, 1.56), True,  "horn_L"),
            ("Horn_R",    "Spine2",   (-0.30, -0.06, 1.38), (-0.44, -0.08, 1.46), True,  "horn_R"),
            ("HornTip_R", "Horn_R",   (-0.44, -0.08, 1.46), (-0.54, -0.10, 1.56), True,  "horn_R"),
        ]
        # 4 wide spider/frog corner legs (measured feet ~ (±0.60, ±0.63, 0.08))
        for tag, sx, sy in [("FL", 1, -1), ("FR", -1, -1), ("BL", 1, 1), ("BR", -1, 1)]:
            bones += [
                (f"Hip_{tag}",   "Pelvis",        (0.34*sx, 0.32*sy, 0.68), (0.52*sx, 0.52*sy, 0.46), True, f"leg_{tag}"),
                (f"Knee_{tag}",  f"Hip_{tag}",    (0.52*sx, 0.52*sy, 0.46), (0.62*sx, 0.60*sy, 0.24), True, f"leg_{tag}"),
                (f"Ankle_{tag}", f"Knee_{tag}",   (0.62*sx, 0.60*sy, 0.24), (0.62*sx, 0.62*sy, 0.08), True, f"leg_{tag}"),
                (f"Foot_{tag}",  f"Ankle_{tag}",  (0.62*sx, 0.62*sy, 0.08), (0.76*sx, 0.76*sy, 0.02), True, f"leg_{tag}"),
            ]
        return bones

    if species_id == "estalagmite_fossil_gelo":
        # 26 bones: frost spire (4) + 3 eyes + back crystal + 4 stout legs (x4)
        bones = [
            ("Root",        None,     ( 0.00,  0.00, 0.00), ( 0.00,  0.00, 0.24), False, "root"),
            ("Pelvis",      "Root",   ( 0.00,  0.00, 0.36), ( 0.00,  0.00, 0.66), True,  "core"),
            ("Spire1",      "Pelvis", ( 0.00, -0.02, 0.66), ( 0.00, -0.04, 1.00), True,  "sp1"),
            ("Spire2",      "Spire1", ( 0.00, -0.04, 1.00), ( 0.00, -0.08, 1.36), True,  "sp2"),
            ("Spire3",      "Spire2", ( 0.00, -0.08, 1.36), ( 0.00, -0.14, 1.66), True,  "sp3"),
            ("SpireTip",    "Spire3", ( 0.00, -0.14, 1.66), ( 0.00, -0.18, 1.89), True,  "tip"),
            # Measured native emissive eyes on -Y: L(0.169, -0.488, 1.164), R(-0.166, -0.497, 1.150), Top crystal eye (-0.02, -0.34, 1.59)
            ("Eye_L",       "Spire2", ( 0.14, -0.34, 1.16), ( 0.19, -0.52, 1.16), True,  "eye_L"),
            ("Eye_R",       "Spire2", (-0.14, -0.34, 1.15), (-0.19, -0.52, 1.15), True,  "eye_R"),
            ("Eye_Top",     "Spire3", ( 0.00, -0.22, 1.56), ( 0.00, -0.38, 1.60), True,  "eye_T"),
            ("BackCrystal", "Spire1", ( 0.00,  0.22, 0.84), ( 0.00,  0.48, 1.18), True,  "back"),
        ]
        # 4 stout stubby legs (measured feet ~ (±0.47, ±0.43, 0.07))
        for tag, sx, sy in [("FL", 1, -1), ("FR", -1, -1), ("BL", 1, 1), ("BR", -1, 1)]:
            bones += [
                (f"Hip_{tag}",   "Pelvis",        (0.32*sx, 0.28*sy, 0.44), (0.44*sx, 0.39*sy, 0.30), True, f"leg_{tag}"),
                (f"Knee_{tag}",  f"Hip_{tag}",    (0.44*sx, 0.39*sy, 0.30), (0.47*sx, 0.42*sy, 0.16), True, f"leg_{tag}"),
                (f"Ankle_{tag}", f"Knee_{tag}",   (0.47*sx, 0.42*sy, 0.16), (0.48*sx, 0.43*sy, 0.06), True, f"leg_{tag}"),
                (f"Foot_{tag}",  f"Ankle_{tag}",  (0.48*sx, 0.43*sy, 0.06), (0.58*sx, 0.54*sy, 0.02), True, f"leg_{tag}"),
            ]
        return bones

    if species_id == "boia_pulmao_sal_ionico":
        # 27 bones: carapace + jaws + tail stub + 2 ionic lung sacs (x2) + 4 stout legs (x4)
        bones = [
            ("Root",         None,     ( 0.00,  0.00, 0.00), ( 0.00,  0.00, 0.28), False, "root"),
            ("Pelvis",       "Root",   ( 0.00,  0.04, 0.58), ( 0.00,  0.02, 0.86), True,  "core"),
            ("Spine1",       "Pelvis", ( 0.00,  0.02, 0.86), ( 0.00, -0.04, 1.18), True,  "core"),
            ("CarapaceDome", "Spine1", ( 0.00,  0.00, 1.18), ( 0.00,  0.04, 1.60), True,  "dome"),
            ("JawUpper",     "Spine1", ( 0.00, -0.52, 0.94), ( 0.00, -0.92, 0.86), True,  "jaw_u"),
            ("JawLower",     "Pelvis", ( 0.00, -0.44, 0.68), ( 0.00, -0.82, 0.64), True,  "jaw_l"),
            ("TailStub",     "Pelvis", ( 0.00,  0.52, 0.68), ( 0.00,  0.90, 0.62), True,  "tail"),
            # 2 huge glowing ionic lung sacs on left & right flanks (measured center (±0.60, -0.16, 1.02))
            ("Lung_L",       "Spine1", ( 0.36, -0.14, 1.00), ( 0.64, -0.16, 1.02), True,  "lung_L"),
            ("LungTip_L",    "Lung_L", ( 0.64, -0.16, 1.02), ( 0.86, -0.16, 1.02), True,  "lung_L"),
            ("Lung_R",       "Spine1", (-0.36, -0.14, 1.00), (-0.64, -0.16, 1.02), True,  "lung_R"),
            ("LungTip_R",    "Lung_R", (-0.64, -0.16, 1.02), (-0.86, -0.16, 1.02), True,  "lung_R"),
        ]
        # 4 stout legs (measured: FL(0.57, -0.43), FR(-0.56, -0.42), BL(0.51, 0.57), BR(-0.53, 0.56))
        for tag, sx, sy, fy in [("FL", 1, -1, -0.43), ("FR", -1, -1, -0.43), ("BL", 1, 1, 0.56), ("BR", -1, 1, 0.56)]:
            bones += [
                (f"Hip_{tag}",   "Pelvis",        (0.38*sx, fy*0.65, 0.66), (0.54*sx, fy*0.85, 0.44), True, f"leg_{tag}"),
                (f"Knee_{tag}",  f"Hip_{tag}",    (0.54*sx, fy*0.85, 0.44), (0.56*sx, fy,      0.24), True, f"leg_{tag}"),
                (f"Ankle_{tag}", f"Knee_{tag}",   (0.56*sx, fy,      0.24), (0.55*sx, fy,      0.08), True, f"leg_{tag}"),
                (f"Foot_{tag}",  f"Ankle_{tag}",  (0.55*sx, fy,      0.08), (0.58*sx, fy - 0.14*sy*(-1), 0.02), True, f"leg_{tag}"),
            ]
        return bones

    if species_id == "vela_ossea_tempestade":
        # 29 bones: core + amber core + 3-segment dorsal bone sail (3x3) + tail (2) + front claws (2) + biped legs (2x5)
        bones = [
            ("Root",       None,       ( 0.00,  0.00, 0.00), ( 0.00,  0.00, 0.24), False, "root"),
            ("Pelvis",     "Root",     ( 0.00,  0.04, 0.42), ( 0.00,  0.00, 0.66), True,  "core"),
            ("Spine1",     "Pelvis",   ( 0.00,  0.00, 0.66), ( 0.00, -0.02, 0.90), True,  "core"),
            ("Spine2",     "Spine1",   ( 0.00, -0.02, 0.90), ( 0.00,  0.00, 1.12), True,  "core"),
            ("AmberCore",  "Pelvis",   ( 0.00, -0.18, 0.48), ( 0.00, -0.44, 0.48), True,  "amber"),
            ("ChestKeel",  "Spine1",   ( 0.00, -0.22, 0.68), ( 0.00, -0.52, 0.72), True,  "keel"),
            # 3-segment dorsal bone sail (front, mid, back radiating up to z=1.90)
            ("SailBase_F", "Spine1",     ( 0.00, -0.28, 0.86), ( 0.00, -0.38, 1.14), True, "sail_F"),
            ("SailMid_F",  "SailBase_F", ( 0.00, -0.38, 1.14), ( 0.00, -0.30, 1.44), True, "sail_F"),
            ("SailTip_F",  "SailMid_F",  ( 0.00, -0.30, 1.44), ( 0.00, -0.14, 1.66), True, "sail_F"),
            ("SailBase_M", "Spine2",     ( 0.00, -0.02, 1.02), ( 0.00,  0.00, 1.32), True, "sail_M"),
            ("SailMid_M",  "SailBase_M", ( 0.00,  0.00, 1.32), ( 0.00,  0.06, 1.62), True, "sail_M"),
            ("SailTip_M",  "SailMid_M",  ( 0.00,  0.06, 1.62), ( 0.00,  0.14, 1.88), True, "sail_M"),
            ("SailBase_B", "Spine1",     ( 0.00,  0.24, 0.82), ( 0.00,  0.34, 1.14), True, "sail_B"),
            ("SailMid_B",  "SailBase_B", ( 0.00,  0.34, 1.14), ( 0.00,  0.36, 1.44), True, "sail_B"),
            ("SailTip_B",  "SailMid_B",  ( 0.00,  0.36, 1.44), ( 0.00,  0.32, 1.72), True, "sail_B"),
            # Tail
            ("Tail1",      "Pelvis",     ( 0.00,  0.22, 0.42), ( 0.00,  0.40, 0.30), True, "tail"),
            ("Tail2",      "Tail1",      ( 0.00,  0.40, 0.30), ( 0.00,  0.54, 0.18), True, "tail"),
            # Small front claw/brace feet (measured at (±0.087, -0.37, 0.07))
            ("FrontFoot_L", "AmberCore", ( 0.08, -0.26, 0.24), ( 0.09, -0.39, 0.03), True, "ffoot_L"),
            ("FrontFoot_R", "AmberCore", (-0.08, -0.26, 0.24), (-0.09, -0.39, 0.03), True, "ffoot_R"),
        ]
        # Main biped legs (measured: (±0.26, +0.16, 0.07))
        for side, s in [("L", 1.0), ("R", -1.0)]:
            bones += [
                (f"Hip_{side}",   "Pelvis",        (0.18*s, 0.10, 0.44), (0.24*s, 0.12, 0.30), True, f"leg_{side}"),
                (f"Knee_{side}",  f"Hip_{side}",   (0.24*s, 0.12, 0.30), (0.26*s, 0.14, 0.18), True, f"leg_{side}"),
                (f"Ankle_{side}", f"Knee_{side}",  (0.26*s, 0.14, 0.18), (0.26*s, 0.15, 0.07), True, f"leg_{side}"),
                (f"Foot_{side}",  f"Ankle_{side}", (0.26*s, 0.15, 0.07), (0.26*s, 0.02, 0.03), True, f"leg_{side}"),
                (f"Toe_{side}",   f"Foot_{side}",  (0.26*s, 0.02, 0.03), (0.26*s, -0.10, 0.02), True, f"leg_{side}"),
            ]
        return bones

    if species_id == "sifao_turbina_vivo":
        # 29 bones: barrel torso + gills + rear vent + 4-blade circular turbine maw + 4 legs (x4)
        bones = [
            ("Root",        None,         ( 0.00,  0.00, 0.00), ( 0.00,  0.00, 0.28), False, "root"),
            ("Pelvis",      "Root",       ( 0.00,  0.12, 0.68), ( 0.00, -0.08, 0.86), True,  "core"),
            ("Barrel1",     "Pelvis",     ( 0.00, -0.08, 0.86), ( 0.00, -0.38, 0.88), True,  "bar1"),
            ("Barrel2",     "Barrel1",    ( 0.00, -0.38, 0.88), ( 0.00, -0.68, 0.88), True,  "bar2"),
            ("TurbineHub",  "Barrel2",    ( 0.00, -0.68, 0.87), ( 0.00, -0.84, 0.87), True,  "hub"),
            ("RearVent",    "Pelvis",     ( 0.00,  0.48, 0.82), ( 0.00,  0.90, 0.86), True,  "rear"),
            ("Gill_L",      "Barrel1",    ( 0.34, -0.08, 0.72), ( 0.56, -0.08, 0.70), True,  "gill_L"),
            ("Gill_R",      "Barrel1",    (-0.34, -0.08, 0.72), (-0.56, -0.08, 0.70), True,  "gill_R"),
            # 4-Blade Circular Turbine Maw (measured center (0, -0.83, 0.86))
            ("TurbineRing", "TurbineHub", ( 0.00, -0.78, 0.87), ( 0.00, -0.92, 0.87), True,  "tring"),
            ("Blade_T",     "TurbineRing",( 0.00, -0.82, 0.96), ( 0.00, -0.88, 1.24), True,  "blade_T"),
            ("Blade_B",     "TurbineRing",( 0.00, -0.82, 0.78), ( 0.00, -0.88, 0.52), True,  "blade_B"),
            ("Blade_L",     "TurbineRing",( 0.12, -0.82, 0.87), ( 0.38, -0.88, 0.87), True,  "blade_L"),
            ("Blade_R",     "TurbineRing",(-0.12, -0.82, 0.87), (-0.38, -0.88, 0.87), True,  "blade_R"),
        ]
        # 4 elephantine legs (measured: FL(0.37, -0.44), FR(-0.38, -0.41), BL(0.39, 0.50), BR(-0.39, 0.50))
        for tag, sx, fy, sy in [("FL", 1, -0.43, -1), ("FR", -1, -0.42, -1), ("BL", 1, 0.50, 1), ("BR", -1, 0.50, 1)]:
            par = "Barrel1" if sy < 0 else "Pelvis"
            bones += [
                (f"Hip_{tag}",   par,            (0.30*sx, fy*0.88, 0.68), (0.37*sx, fy, 0.46), True, f"leg_{tag}"),
                (f"Knee_{tag}",  f"Hip_{tag}",   (0.37*sx, fy,      0.46), (0.38*sx, fy, 0.24), True, f"leg_{tag}"),
                (f"Ankle_{tag}", f"Knee_{tag}",  (0.38*sx, fy,      0.24), (0.38*sx, fy, 0.08), True, f"leg_{tag}"),
                (f"Foot_{tag}",  f"Ankle_{tag}", (0.38*sx, fy,      0.08), (0.38*sx, fy - 0.14, 0.02), True, f"leg_{tag}"),
            ]
        return bones

    if species_id == "quilha_eletro_mare":
        # 27 bones: ray-keel body + snout + eyes + electro-pads + 2x3-seg wings + 4 wing rays + 2x2-seg flippers + 3-seg tail (Hovering 0.55m)
        bones = [
            ("Root",         None,     ( 0.00,  0.00, 0.00), ( 0.00,  0.00, 0.24), False, "root"),
            ("Pelvis",       "Root",   ( 0.00,  0.06, 0.34), ( 0.00, -0.14, 0.38), True,  "core"),
            ("Spine1",       "Pelvis", ( 0.00, -0.14, 0.38), ( 0.00, -0.44, 0.40), True,  "core"),
            ("Spine2",       "Spine1", ( 0.00, -0.44, 0.40), ( 0.00, -0.68, 0.36), True,  "head"),
            ("Snout",        "Spine2", ( 0.00, -0.68, 0.36), ( 0.00, -0.94, 0.30), True,  "snout"),
            ("KeelBottom",   "Pelvis", ( 0.00, -0.12, 0.24), ( 0.00, -0.30, 0.08), True,  "keel"),
            ("Eye_L",        "Spine2", ( 0.16, -0.62, 0.36), ( 0.30, -0.76, 0.32), True,  "eye_L"),
            ("Eye_R",        "Spine2", (-0.16, -0.62, 0.36), (-0.30, -0.76, 0.32), True,  "eye_R"),
            ("ElectroPad_L", "Spine1", ( 0.24, -0.12, 0.48), ( 0.42, -0.12, 0.62), True,  "pad_L"),
            ("ElectroPad_R", "Spine1", (-0.24, -0.12, 0.48), (-0.42, -0.12, 0.62), True,  "pad_R"),
        ]
        # 2x3-segment wide front pectoral wings (spanning x=±0.84 at y=-0.45..-0.10) + leading/trailing wing rays
        for side, s in [("L", 1.0), ("R", -1.0)]:
            bones += [
                (f"Wing1_{side}",     "Spine1",           (0.22*s, -0.24, 0.32), (0.44*s, -0.26, 0.24), True, f"wing_{side}"),
                (f"Wing2_{side}",     f"Wing1_{side}",    (0.44*s, -0.26, 0.24), (0.64*s, -0.30, 0.14), True, f"wing_{side}"),
                (f"Wing3_{side}",     f"Wing2_{side}",    (0.64*s, -0.30, 0.14), (0.83*s, -0.34, 0.05), True, f"wing_{side}"),
                (f"WingLead_{side}",  f"Wing1_{side}",    (0.36*s, -0.44, 0.24), (0.58*s, -0.58, 0.14), True, f"wlead_{side}"),
                (f"WingTrail_{side}", f"Wing1_{side}",    (0.36*s, -0.06, 0.24), (0.54*s,  0.04, 0.14), True, f"wtrail_{side}"),
            ]
        # 2x2-segment rear pelvic flippers (spanning x=±0.63 at y=+0.33..+0.60)
        for side, s in [("L", 1.0), ("R", -1.0)]:
            bones += [
                (f"Flipper1_{side}", "Pelvis",           (0.18*s, 0.30, 0.26), (0.38*s, 0.42, 0.16), True, f"flip_{side}"),
                (f"Flipper2_{side}", f"Flipper1_{side}", (0.38*s, 0.42, 0.16), (0.60*s, 0.54, 0.06), True, f"flip_{side}"),
            ]
        # 3-segment keel tail (y=+0.20..+0.94)
        bones += [
            ("Tail1", "Pelvis", ( 0.00, 0.20, 0.30), ( 0.00, 0.46, 0.24), True, "tail"),
            ("Tail2", "Tail1",  ( 0.00, 0.46, 0.24), ( 0.00, 0.70, 0.16), True, "tail"),
            ("Tail3", "Tail2",  ( 0.00, 0.70, 0.16), ( 0.00, 0.93, 0.08), True, "tail"),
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
            compat[(x < -0.04) | (y > 0.06), j] = 0.02
        elif zt.endswith("_FR"):
            compat[(x > 0.04) | (y > 0.06), j] = 0.02
        elif zt.endswith("_BL"):
            compat[(x < -0.04) | (y < -0.06), j] = 0.02
        elif zt.endswith("_BR"):
            compat[(x > 0.04) | (y < -0.06), j] = 0.02
        elif zt.endswith("_BK"):
            compat[y < -0.04, j] = 0.02

        if species_id == "turibulo_vivo_aurora":
            if zt.startswith("leg_"):
                compat[z > 0.88, j] = 0.02
            elif zt.startswith("ember"):
                compat[z < 1.54, j] = 0.03
            elif zt.startswith("rim"):
                compat[(z < 1.32) | (z > 1.72), j] = 0.04
            elif zt == "eye":
                compat[(y > -0.36) | (z < 1.22) | (z > 1.58) | (np.abs(x) > 0.28), j] = 0.02

        elif species_id == "coluna_cerebro_incandescente":
            if zt.startswith("foot_"):
                compat[z > 0.24, j] = 0.02
            elif zt.startswith("blk1"):
                compat[(z < 0.14) | (z > 0.64), j] = 0.04
            elif zt.startswith("blk2"):
                compat[(z < 0.52) | (z > 1.00), j] = 0.04
            elif zt.startswith("blk3"):
                compat[(z < 0.88) | (z > 1.36), j] = 0.04
            elif zt == "blk4":
                compat[z < 1.24, j] = 0.04
            elif zt == "crown":
                compat[z < 1.60, j] = 0.04
            elif zt in ("eye", "lid_t", "lid_b"):
                compat[(y > -0.14) | (z < 1.46), j] = 0.02

        elif species_id == "helio_semente_carnivora":
            if zt.startswith("leg_"):
                compat[z > 0.78, j] = 0.02
            elif zt.startswith("maw_"):
                compat[(y > -0.18) | (z < 0.68) | (z > 1.68) | (np.abs(x) > 0.34), j] = 0.02
            elif zt.startswith("horn_"):
                compat[(z < 1.24) | (np.abs(x) < 0.28), j] = 0.03
            elif zt == "crown":
                compat[z < 1.52, j] = 0.04

        elif species_id == "estalagmite_fossil_gelo":
            if zt.startswith("leg_"):
                compat[z > 0.52, j] = 0.02
            elif zt.startswith("eye_"):
                compat[(y > -0.22) | (z < 0.96), j] = 0.02
            elif zt == "sp1":
                compat[(z < 0.54) | (z > 1.12), j] = 0.04
            elif zt == "sp2":
                compat[(z < 0.90) | (z > 1.46), j] = 0.04
            elif zt == "sp3":
                compat[(z < 1.24) | (z > 1.76), j] = 0.04
            elif zt == "tip":
                compat[z < 1.56, j] = 0.03

        elif species_id == "boia_pulmao_sal_ionico":
            if zt.startswith("leg_"):
                compat[z > 0.72, j] = 0.02
            elif zt.startswith("lung_"):
                compat[(np.abs(x) < 0.32) | (z < 0.42) | (z > 1.48), j] = 0.02
            elif zt in ("jaw_u", "jaw_l"):
                compat[(y > -0.34) | (z < 0.42) | (z > 1.24), j] = 0.03
            elif zt == "dome":
                compat[z < 1.06, j] = 0.04
            elif zt == "tail":
                compat[y < 0.36, j] = 0.03

        elif species_id == "vela_ossea_tempestade":
            if zt.startswith("leg_"):
                compat[(z > 0.50) | (y < -0.10), j] = 0.02
            elif zt.startswith("ffoot_"):
                compat[(z > 0.32) | (y > -0.14), j] = 0.02
            elif zt == "amber":
                compat[(y > -0.06) | (z > 0.76) | (z < 0.24), j] = 0.03
            elif zt.startswith("sail_"):
                compat[z < 0.78, j] = 0.02
            elif zt == "tail":
                compat[(y < 0.16) | (z > 0.62), j] = 0.02

        elif species_id == "sifao_turbina_vivo":
            if zt.startswith("leg_"):
                compat[z > 0.72, j] = 0.02
            elif zt.startswith("blade_") or zt in ("tring", "hub"):
                compat[y > -0.58, j] = 0.02
            elif zt == "rear":
                compat[y < 0.44, j] = 0.02
            elif zt.startswith("gill_"):
                compat[(np.abs(x) < 0.30) | (z < 0.40) | (z > 1.06), j] = 0.04

        elif species_id == "quilha_eletro_mare":
            if zt.startswith("wing_") or zt.startswith("wlead_") or zt.startswith("wtrail_"):
                compat[(np.abs(x) < 0.22) | (y > 0.20), j] = 0.02
            elif zt.startswith("flip_"):
                compat[(np.abs(x) < 0.14) | (y < 0.18), j] = 0.02
            elif zt.startswith("pad_"):
                compat[(z < 0.36) | (np.abs(x) < 0.12), j] = 0.02
            elif zt == "tail":
                compat[(y < 0.16) | (np.abs(x) > 0.26), j] = 0.02
            elif zt == "snout":
                compat[y > -0.52, j] = 0.03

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
        "turibulo_vivo_aurora": 0.068,
        "coluna_cerebro_incandescente": 0.062,
        "helio_semente_carnivora": 0.072,
        "estalagmite_fossil_gelo": 0.068,
        "boia_pulmao_sal_ionico": 0.074,
        "vela_ossea_tempestade": 0.056,
        "sifao_turbina_vivo": 0.070,
        "quilha_eletro_mare": 0.060,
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

    # --- 1. TURIBULO VIVO AURORA (27 bones, Hovering 0.40m, Elite Tripod Ember Chalice) ---
    if species_id == "turibulo_vivo_aurora":
        embers = ["Ember_F", "Ember_B", "Ember_L", "Ember_R"]
        if clip_name == "Spawn":
            e = smoothstep(u)
            flare = pulse(u, 0.72, 0.24)
            wl("Pelvis", 0.0, 0.0, -0.34 * (1 - e) + 0.14 * flare)
            wr("Pelvis", 8 * (1 - e), 0, 26 * (1 - e))
            ws("EmberDish", 0.8 + 0.2 * e + 0.12 * flare, 0.8 + 0.2 * e + 0.12 * flare, 0.7 + 0.3 * e + 0.16 * flare)
            for tag, sy in [("FL", 1), ("FR", 1), ("BK", -1)]:
                wr(f"Hip_{tag}", 22 * sy * (1 - e), 0, 0)
        elif clip_name == "Idle":
            # Graceful sinusoidal hover Z bob + organic pitch/roll + rippling ember dish
            b1 = math.sin(two_pi * u)
            b2 = math.sin(two_pi * 2.0 * u)
            wl("Pelvis", 0.020 * b1, 0.0, 0.082 * b2)
            wr("Pelvis", 4.5 * b1, 5.5 * math.cos(two_pi * u), 5.0 * b1)
            wr("ChaliceRim", -3.0 * b1, -4.0 * math.cos(two_pi * u), 0)
            ws("EmberDish", 1.0 + 0.04 * b2, 1.0 + 0.04 * b2, 1.0 + 0.09 * b2)
            for i, en in enumerate(embers):
                wl(en, 0.0, 0.0, 0.032 * math.sin(two_pi * u + i * 1.57))
            for tag, sy in [("FL", 1), ("FR", 1), ("BK", -1)]:
                wr(f"Hip_{tag}", 8.0 * sy + 6.0 * sy * b2, 0, 0)
                wr(f"Knee_{tag}", -10.0 * sy * b1, 0, 0)
        elif clip_name == "Walk":
            # Hovering gliding tilt forward with drifting tripod legs (in-place zero Root XY drift)
            p1 = math.sin(two_pi * u)
            c1 = math.cos(two_pi * u)
            p2 = math.sin(two_pi * 2.0 * u)
            wl("Pelvis", 0.028 * p1, 0.0, 0.090 * p2)
            wr("Pelvis", 14.0 + 4.0 * p2, 6.5 * p1, 5.5 * p1)
            wr("ChaliceRim", -8.0, -5.0 * p1, -6.0 * p1)
            for tag, sy, ph in [("FL", 1, 0.0), ("FR", 1, 1.0), ("BK", -1, 2.0)]:
                sw = math.sin(two_pi * u + ph)
                wr(f"Hip_{tag}", 18.0 * sy + 12.0 * sw, 0, 0)
                wr(f"Knee_{tag}", -16.0 * sy + 8.0 * c1, 0, 0)
        elif clip_name == "Attack":
            # Tilts chalice violently forward spilling an aurora ember wave!
            a = env_attack(u, 0.30, 0.48, 0.94)
            snap = pulse(u, 0.48, 0.16)
            wl("Pelvis", 0.0, -0.22 * max(0, a), 0.12 * snap - 0.06 * max(0, -a))
            wr("Pelvis", 28 * a, 0, 0)
            ws("EmberDish", 1.0 + 0.14 * snap, 1.0 + 0.14 * snap, 1.0 + 0.24 * snap)
            ws("FrontEye", 1.35 * snap + (1.0 - snap), 1.0, 1.35 * snap + (1.0 - snap))
            for tag, sy in [("FL", 1), ("FR", 1), ("BK", -1)]:
                wr(f"Hip_{tag}", -18 * a * sy, 0, 0)
        elif clip_name == "Defend":
            # Drops low, tucks tripod legs tight & flattens chalice shield
            g = pulse(u, 0.45, 0.44)
            wl("Pelvis", 0.0, 0.04 * g, -0.18 * g)
            wr("Pelvis", -10 * g, 0, 0)
            ws("EmberDish", 1.0 - 0.08 * g, 1.0 - 0.08 * g, 0.80 + 0.20 * (1 - g))
            for tag, sy in [("FL", 1), ("FR", 1), ("BK", -1)]:
                wr(f"Hip_{tag}", 22 * sy * g, 0, 0)
        elif clip_name == "CastMagic":
            # Levitates high spinning slowly while pulsing ember crown!
            ch = pulse(u, 0.52, 0.42)
            vib = math.sin(u * 10 * math.pi) * ch
            wl("Pelvis", 0.0, 0.0, 0.24 * ch)
            wr("Pelvis", -8 * ch, 6 * vib, 24 * math.sin(u * two_pi) * ch)
            ws("EmberDish", 1.0 + 0.16 * ch, 1.0 + 0.16 * ch, 1.0 + 0.28 * ch + 0.08 * vib)
            for i, en in enumerate(embers):
                wl(en, 0.0, 0.0, 0.09 * ch + 0.03 * vib)
        elif clip_name == "Skill":
            # Aurora Censer Detonation: rise, spin, slam!
            wind = pulse(u, 0.22, 0.20)
            rise = pulse(u, 0.48, 0.18)
            slam = pulse(u, 0.74, 0.18)
            wl("Pelvis", 0.0, -0.10 * slam, -0.16 * wind + 0.36 * rise - 0.22 * slam)
            wr("Pelvis", -16 * wind + 30 * slam, 0, 36 * math.sin(u * two_pi))
            ws("EmberDish", 1.0 + 0.22 * (rise + slam), 1.0 + 0.22 * (rise + slam), 1.0 + 0.32 * rise)
        elif clip_name == "Death":
            # Drops from hover, topples sideways spilling ember dish (holds F42..F52)
            d = ease_in_out(min(1.0, u / 0.80))
            stagger = pulse(u, 0.22, 0.20)
            wl("Pelvis", 0.0, 0.08 * d, 0.06 * stagger - 0.42 * d)
            wr("Pelvis", 18 * d, 82 * d, 14 * d)
            ws("EmberDish", 1.0 - 0.12 * d, 1.0 - 0.12 * d, 1.0 - 0.28 * d)
            for tag, sy in [("FL", 1), ("FR", 1), ("BK", -1)]:
                wr(f"Hip_{tag}", 22 * sy * d, 0, 0)

    # --- 2. COLUNA CEREBRO INCANDESCENTE (28 bones, Grounded Apex 4-Block Totem) ---
    elif species_id == "coluna_cerebro_incandescente":
        blocks = ["Block1", "Block2", "Block3", "Block4"]
        if clip_name == "Spawn":
            e = smoothstep(u)
            pop = pulse(u, 0.72, 0.24)
            wl("Pelvis", 0.0, 0.0, -0.30 * (1 - e))
            for i, bn in enumerate(blocks):
                wl(bn, 0.0, 0.0, -0.05 * (1 - e) + 0.03 * pop)
                wr(bn, 0, 0, (14 if i % 2 == 0 else -14) * (1 - e))
            ws("SolarEye", 0.4 + 0.6 * e + 0.24 * pop, 1.0, 0.4 + 0.6 * e + 0.24 * pop)
        elif clip_name == "Idle":
            # Eerie counter-twisting totem blocks + slow solar eye scan!
            b1 = math.sin(two_pi * u)
            b2 = math.sin(two_pi * 2.0 * u)
            for i, bn in enumerate(blocks):
                ph = i * 0.9
                wl(bn, 0.0, 0.0, 0.014 * math.sin(two_pi * 2.0 * u + ph))
                wr(bn, 1.8 * math.sin(two_pi * u + ph), 1.6 * math.cos(two_pi * u + ph), 9.0 * (1 if i % 2 == 0 else -1) * b1)
            es = 1.0 + 0.14 * (0.5 - 0.5 * math.cos(two_pi * 2.0 * u))
            ws("SolarEye", es, es, es)
            wr("EyeLidTop", -6 * b2, 0, 0)
            wr("EyeLidBot", 6 * b2, 0, 0)
        elif clip_name == "Walk":
            # Heavy stomping obelisk waddle with counter-rotating blocks (zero root XY drift!)
            p1 = math.sin(two_pi * u)
            c1 = math.cos(two_pi * u)
            p2 = math.sin(two_pi * 2.0 * u)
            wl("Pelvis", 0.025 * p1, 0.0, 0.048 * abs(p1))
            wr("Pelvis", 5.0 * p2, 8.0 * p1, 5.0 * p1)
            wr("Block2", -3.0 * p2, -4.0 * p1, -10.0 * p1)
            wr("Block4", -3.0 * p2, -4.0 * p1, 12.0 * p1)
            for tag, sx, sy in [("FL", 1, -1), ("FR", -1, -1), ("BL", 1, 1), ("BR", -1, 1)]:
                alt = p1 if (sx * sy < 0) else -p1
                lift = max(0.0, alt)
                wr(f"RootHip_{tag}", 22 * alt, 0, 0)
                wr(f"RootAnkle_{tag}", -18 * lift, 0, 0)
        elif clip_name == "Attack":
            # Coils blocks back then whips monolith forward flashing Solar Eye!
            a = env_attack(u, 0.30, 0.48, 0.94)
            snap = pulse(u, 0.48, 0.16)
            wl("Pelvis", 0.0, -0.14 * max(0, a), 0.04 * snap)
            wr("Block1", 8 * a, 0, 0)
            wr("Block2", 10 * a, 0, 0)
            wr("Block3", 12 * a, 0, 0)
            wr("Block4", 12 * snap, 0, 0)
            ws("SolarEye", 1.0 + 0.38 * snap, 1.0 + 0.38 * snap, 1.0 + 0.38 * snap)
            wr("EyeLidTop", -22 * snap, 0, 0)
            wr("EyeLidBot", 22 * snap, 0, 0)
        elif clip_name == "Defend":
            # Compresses totem stack tight downward & shutters eye!
            g = pulse(u, 0.45, 0.44)
            wl("Pelvis", 0.0, 0.0, -0.12 * g)
            for i, bn in enumerate(blocks):
                wl(bn, 0.0, 0.0, -0.025 * g)
                wr(bn, 0, 0, (16 if i % 2 == 0 else -16) * g)
            wr("EyeLidTop", 28 * g, 0, 0)
            wr("EyeLidBot", -28 * g, 0, 0)
            ws("SolarEye", 1.0 - 0.32 * g, 1.0, 1.0 - 0.32 * g)
        elif clip_name == "CastMagic":
            # Levitates totem blocks slightly apart spinning rapidly while Eye blazes!
            ch = pulse(u, 0.52, 0.42)
            vib = math.sin(u * 12 * math.pi) * ch
            wl("Pelvis", 0.0, 0.0, 0.08 * ch)
            for i, bn in enumerate(blocks):
                wl(bn, 0.0, 0.0, 0.045 * ch)
                wr(bn, 2.5 * vib, 0, 32 * (1 if i % 2 == 0 else -1) * math.sin(u * two_pi) * ch)
            ws("SolarEye", 1.0 + 0.44 * ch + 0.08 * vib, 1.0 + 0.44 * ch, 1.0 + 0.44 * ch + 0.08 * vib)
        elif clip_name == "Skill":
            # Solar Obelisk Slam — recoil, tall hop, slam forward cracking ground!
            wind = pulse(u, 0.24, 0.20)
            leap = pulse(u, 0.48, 0.18)
            slam = pulse(u, 0.72, 0.18)
            wl("Pelvis", 0.0, -0.12 * slam, -0.12 * wind + 0.36 * leap - 0.16 * slam)
            wr("Block1", -12 * wind + 18 * slam, 0, 0)
            wr("Block3", -10 * wind + 16 * slam, 0, 22 * math.sin(u * two_pi))
            ws("SolarEye", 1.0 + 0.48 * (leap + slam), 1.0 + 0.48 * (leap + slam), 1.0 + 0.48 * (leap + slam))
        elif clip_name == "Death":
            # Crumbles & topples heavily onto side (holds F42..F52)
            d = ease_in_out(min(1.0, u / 0.80))
            wl("Pelvis", 0.0, 0.06 * d, -0.14 * d)
            wr("Pelvis", 12 * d, 78 * d, 8 * d)
            for i, bn in enumerate(blocks):
                wr(bn, 6 * d, 4 * d, (26 if i % 2 == 0 else -26) * d)
            wr("EyeLidTop", 30 * d, 0, 0)
            wr("EyeLidBot", -30 * d, 0, 0)
            ws("SolarEye", 1.0 - 0.44 * d, 1.0, 1.0 - 0.44 * d)

    # --- 3. HELIO SEMENTE CARNIVORA (27 bones, Grounded Split-Pod Maw Quadruped) ---
    elif species_id == "helio_semente_carnivora":
        if clip_name == "Spawn":
            e = smoothstep(u)
            pop = pulse(u, 0.72, 0.24)
            wl("Pelvis", 0.0, 0.0, -0.32 * (1 - e) + 0.08 * pop)
            wr("Maw_L", 0, 0, -24 * pop)
            wr("Maw_R", 0, 0, 24 * pop)
            for tag, sx, sy in [("FL", 1, -1), ("FR", -1, -1), ("BL", 1, 1), ("BR", -1, 1)]:
                wr(f"Hip_{tag}", 22 * (1 - e) * sy, 0, 0)
        elif clip_name == "Idle":
            b1 = math.sin(two_pi * u)
            b2 = math.sin(two_pi * 2.0 * u)
            wl("Pelvis", 0.0, 0.0, 0.032 * b1)
            wr("Spine1", 3.5 * b1, 2.5 * math.cos(two_pi * u), 0)
            # Breathing split vertical maw!
            jaw = 12.0 * (0.5 - 0.5 * math.cos(two_pi * 2.0 * u))
            wr("Maw_L", 0, 0, -jaw)
            wr("Maw_R", 0, 0, jaw)
            wr("Horn_L", 0, -6.0 * b1, 0)
            wr("Horn_R", 0, 6.0 * b1, 0)
        elif clip_name == "Walk":
            # Heavy trotting quadruped spider-pod gait (in-place zero root XY drift!)
            p1 = math.sin(two_pi * u)
            c1 = math.cos(two_pi * u)
            p2 = math.sin(two_pi * 2.0 * u)
            wl("Pelvis", 0.025 * p1, 0.0, 0.055 * abs(p1))
            wr("Pelvis", 5.0 * p2, 6.5 * p1, 4.5 * p1)
            wr("Maw_L", 0, 0, -8.0 * abs(p1))
            wr("Maw_R", 0, 0, 8.0 * abs(p1))
            for tag, sx, sy in [("FL", 1, -1), ("FR", -1, -1), ("BL", 1, 1), ("BR", -1, 1)]:
                alt = p1 if (sx * sy < 0) else -p1
                lift = max(0.0, c1 if (sx * sy < 0) else -c1)
                wr(f"Hip_{tag}", 24 * alt, 0, 0)
                wr(f"Knee_{tag}", -22 * lift, 0, 0)
                wr(f"Foot_{tag}", 14 * lift, 0, 0)
        elif clip_name == "Attack":
            # Wide-open pod maw snap lunge!
            a = env_attack(u, 0.30, 0.48, 0.94)
            open_w = pulse(u, 0.30, 0.16)
            bite = pulse(u, 0.50, 0.12)
            wl("Pelvis", 0.0, -0.22 * max(0, a), 0.08 * open_w - 0.06 * bite)
            wr("Spine1", 20 * a, 0, 0)
            wr("Maw_L", 0, 0, -34 * open_w + 10 * bite)
            wr("Maw_R", 0, 0, 34 * open_w - 10 * bite)
        elif clip_name == "Defend":
            # Clamps pod maw shut & crouches low on wide legs!
            g = pulse(u, 0.45, 0.44)
            wl("Pelvis", 0.0, 0.06 * g, -0.24 * g)
            wr("Maw_L", 0, 0, 12 * g)
            wr("Maw_R", 0, 0, -12 * g)
            for tag, sx in [("FL", 1), ("FR", -1), ("BL", 1), ("BR", -1)]:
                wr(f"Hip_{tag}", 0, 16 * sx * g, 0)
        elif clip_name == "CastMagic":
            # Peels vertical maw wide open radiating solar pollen pulse!
            ch = pulse(u, 0.52, 0.42)
            vib = math.sin(u * 12 * math.pi) * ch
            wl("Pelvis", 0.0, 0.0, 0.10 * ch)
            wr("Spine1", -14 * ch, 0, 0)
            wr("Maw_L", 0, 0, -38 * ch - 6 * vib)
            wr("Maw_R", 0, 0, 38 * ch + 6 * vib)
            wr("Horn_L", 0, -22 * ch, 0)
            wr("Horn_R", 0, 22 * ch, 0)
        elif clip_name == "Skill":
            # Carnivorous Seed Leap & Bite Slam!
            wind = pulse(u, 0.22, 0.20)
            leap = pulse(u, 0.48, 0.18)
            slam = pulse(u, 0.72, 0.18)
            wl("Pelvis", 0.0, -0.10 * slam, -0.20 * wind + 0.46 * leap - 0.22 * slam)
            wr("Spine1", -18 * wind + 26 * slam, 0, 0)
            wr("Maw_L", 0, 0, -36 * leap + 12 * slam)
            wr("Maw_R", 0, 0, 36 * leap - 12 * slam)
        elif clip_name == "Death":
            # Splays legs out & rolls pod onto side (holds F42..F52)
            d = ease_in_out(min(1.0, u / 0.80))
            wl("Pelvis", 0.0, 0.08 * d, -0.34 * d)
            wr("Pelvis", 14 * d, 76 * d, 12 * d)
            wr("Maw_L", 0, 0, -28 * d)
            wr("Maw_R", 0, 0, 28 * d)

    # --- 4. ESTALAGMITE FOSSIL GELO (26 bones, Grounded OBJ Ice Spire w/ 3 Eyes) ---
    elif species_id == "estalagmite_fossil_gelo":
        eyes = ["Eye_L", "Eye_R", "Eye_Top"]
        if clip_name == "Spawn":
            e = smoothstep(u)
            pop = pulse(u, 0.72, 0.24)
            wl("Pelvis", 0.0, 0.0, -0.26 * (1 - e))
            ws("Spire1", 0.86 + 0.14 * e, 0.86 + 0.14 * e, 0.82 + 0.18 * e + 0.08 * pop)
            for en in eyes:
                ws(en, 0.4 + 0.6 * e + 0.25 * pop, 1.0, 0.4 + 0.6 * e + 0.25 * pop)
        elif clip_name == "Idle":
            b1 = math.sin(two_pi * u)
            b2 = math.sin(two_pi * 2.0 * u)
            wl("Pelvis", 0.0, 0.0, 0.020 * b1)
            wr("Spire1", 2.8 * b1, 2.2 * math.cos(two_pi * u), 0)
            wr("Spire2", 2.4 * b2, -2.0 * b1, 3.5 * b1)
            for i, en in enumerate(eyes):
                es = 1.0 + 0.15 * (0.5 - 0.5 * math.cos(two_pi * 2.0 * u + i * 1.4))
                ws(en, es, es, es)
        elif clip_name == "Walk":
            # Heavy glacial stomp waddle (zero root XY drift!)
            p1 = math.sin(two_pi * u)
            c1 = math.cos(two_pi * u)
            p2 = math.sin(two_pi * 2.0 * u)
            wl("Pelvis", 0.026 * p1, 0.0, 0.044 * abs(p1))
            wr("Pelvis", 4.5 * p2, 7.5 * p1, 4.5 * p1)
            wr("Spire2", -3.0 * p2, -4.5 * p1, -4.0 * p1)
            for tag, sx, sy in [("FL", 1, -1), ("FR", -1, -1), ("BL", 1, 1), ("BR", -1, 1)]:
                alt = p1 if (sx * sy < 0) else -p1
                lift = max(0.0, c1 if (sx * sy < 0) else -c1)
                wr(f"Hip_{tag}", 22 * alt, 0, 0)
                wr(f"Knee_{tag}", -20 * lift, 0, 0)
                wr(f"Foot_{tag}", 14 * lift, 0, 0)
        elif clip_name == "Attack":
            # Heavy crystal spire horn-ram headbutt!
            a = env_attack(u, 0.30, 0.48, 0.94)
            snap = pulse(u, 0.48, 0.16)
            wl("Pelvis", 0.0, -0.22 * max(0, a), 0.05 * snap)
            wr("Spire1", 22 * a, 0, 0)
            wr("Spire2", 16 * snap, 0, 0)
            for en in eyes:
                ws(en, 1.0 + 0.30 * snap, 1.0 + 0.30 * snap, 1.0 + 0.30 * snap)
        elif clip_name == "Defend":
            # Hunkers rock-solid into ice pyramid!
            g = pulse(u, 0.45, 0.44)
            wl("Pelvis", 0.0, 0.04 * g, -0.18 * g)
            ws("Spire1", 1.0 + 0.08 * g, 1.0 + 0.08 * g, 0.92 + 0.08 * (1 - g))
            for en in eyes:
                ws(en, 1.0 - 0.25 * g, 1.0, 1.0 - 0.25 * g)
        elif clip_name == "CastMagic":
            # Shivers radiating icy frost pulse from all 3 glowing eyes!
            ch = pulse(u, 0.52, 0.42)
            vib = math.sin(u * 14 * math.pi) * ch
            wl("Pelvis", 0.0, 0.0, 0.08 * ch)
            wr("Spire1", -10 * ch, 4 * vib, 0)
            for en in eyes:
                ws(en, 1.0 + 0.42 * ch + 0.08 * vib, 1.0 + 0.42 * ch, 1.0 + 0.42 * ch + 0.08 * vib)
        elif clip_name == "Skill":
            # Glacial Quake Hop & Spire Slam!
            wind = pulse(u, 0.22, 0.20)
            leap = pulse(u, 0.48, 0.18)
            slam = pulse(u, 0.72, 0.18)
            wl("Pelvis", 0.0, -0.10 * slam, -0.16 * wind + 0.42 * leap - 0.18 * slam)
            wr("Spire1", -14 * wind + 26 * slam, 0, 0)
            for en in eyes:
                ws(en, 1.0 + 0.45 * slam, 1.0 + 0.45 * slam, 1.0 + 0.45 * slam)
        elif clip_name == "Death":
            # Topples forward-sideways shattering pose (holds F42..F52)
            d = ease_in_out(min(1.0, u / 0.80))
            wl("Pelvis", 0.0, 0.08 * d, -0.26 * d)
            wr("Pelvis", 22 * d, 76 * d, 12 * d)
            for en in eyes:
                ws(en, 1.0 - 0.48 * d, 1.0, 1.0 - 0.48 * d)

    # --- 5. BOIA PULMAO SAL IONICO (27 bones, Grounded Ionic Lung-Sac Carapace) ---
    elif species_id == "boia_pulmao_sal_ionico":
        if clip_name == "Spawn":
            e = smoothstep(u)
            inflate = pulse(u, 0.72, 0.24)
            wl("Pelvis", 0.0, 0.0, -0.26 * (1 - e))
            for side in ("L", "R"):
                s_ = 0.65 + 0.35 * e + 0.22 * inflate
                ws(f"Lung_{side}", s_, s_, s_)
            wr("JawLower", 18 * inflate, 0, 0)
        elif clip_name == "Idle":
            # Heavy rhythmic ionic lung sac inflation/deflation breathing!
            b1 = math.sin(two_pi * u)
            b2 = math.sin(two_pi * 2.0 * u)
            wl("Pelvis", 0.0, 0.0, 0.028 * b1)
            for side in ("L", "R"):
                ls = 1.0 + 0.14 * (0.5 - 0.5 * math.cos(two_pi * u))
                ws(f"Lung_{side}", ls, 1.0 + 0.08 * b1, 1.0 + 0.10 * b1)
            wr("JawLower", 6.0 * (0.5 - 0.5 * math.cos(two_pi * 2.0 * u)), 0, 0)
            wr("TailStub", 0, 0, 8.0 * b1)
        elif clip_name == "Walk":
            # Heavy armored sea-toad quadruped lumber (zero root XY drift!)
            p1 = math.sin(two_pi * u)
            c1 = math.cos(two_pi * u)
            p2 = math.sin(two_pi * 2.0 * u)
            wl("Pelvis", 0.030 * p1, 0.0, 0.048 * abs(p1))
            wr("Pelvis", 4.5 * p2, 7.0 * p1, 5.0 * p1)
            for side in ("L", "R"):
                ws(f"Lung_{side}", 1.0 + 0.08 * abs(p1), 1.0, 1.0 + 0.06 * abs(p1))
            for tag, sx, sy in [("FL", 1, -1), ("FR", -1, -1), ("BL", 1, 1), ("BR", -1, 1)]:
                alt = p1 if (sx * sy < 0) else -p1
                lift = max(0.0, c1 if (sx * sy < 0) else -c1)
                wr(f"Hip_{tag}", 22 * alt, 0, 0)
                wr(f"Knee_{tag}", -20 * lift, 0, 0)
                wr(f"Foot_{tag}", 14 * lift, 0, 0)
        elif clip_name == "Attack":
            # Inflates sacs then lunges snapping wide mouth!
            a = env_attack(u, 0.30, 0.48, 0.94)
            snap = pulse(u, 0.48, 0.16)
            wl("Pelvis", 0.0, -0.22 * max(0, a), 0.06 * snap)
            wr("JawUpper", -14 * snap, 0, 0)
            wr("JawLower", 24 * snap, 0, 0)
            for side in ("L", "R"):
                ws(f"Lung_{side}", 1.0 + 0.24 * max(0, -a) - 0.10 * snap, 1.0, 1.0 + 0.18 * max(0, -a))
        elif clip_name == "Defend":
            # Tucks limbs & pulls carapace dome low!
            g = pulse(u, 0.45, 0.44)
            wl("Pelvis", 0.0, 0.04 * g, -0.22 * g)
            ws("CarapaceDome", 1.06 * g + (1.0 - g), 1.06 * g + (1.0 - g), 0.88 * g + (1.0 - g))
            for side in ("L", "R"):
                ws(f"Lung_{side}", 1.0 - 0.20 * g, 1.0, 1.0 - 0.18 * g)
        elif clip_name == "CastMagic":
            # Ionic Salination Pulse — huge twin lung sac over-inflation!
            ch = pulse(u, 0.52, 0.42)
            vib = math.sin(u * 12 * math.pi) * ch
            wl("Pelvis", 0.0, 0.0, 0.10 * ch)
            for side in ("L", "R"):
                ls = 1.0 + 0.32 * ch + 0.06 * vib
                ws(f"Lung_{side}", ls, 1.0 + 0.18 * ch, 1.0 + 0.22 * ch)
            wr("JawLower", 22 * ch, 0, 0)
        elif clip_name == "Skill":
            # Buoyant Salt-Burst Slam!
            wind = pulse(u, 0.22, 0.20)
            leap = pulse(u, 0.48, 0.18)
            slam = pulse(u, 0.72, 0.18)
            wl("Pelvis", 0.0, -0.10 * slam, -0.18 * wind + 0.42 * leap - 0.24 * slam)
            for side in ("L", "R"):
                ws(f"Lung_{side}", 1.0 + 0.30 * wind + 0.16 * slam, 1.0 + 0.16 * wind, 1.0 + 0.18 * leap)
        elif clip_name == "Death":
            # Lung sacs deflate flat & carapace rolls over (holds F42..F52)
            d = ease_in_out(min(1.0, u / 0.80))
            wl("Pelvis", 0.0, 0.08 * d, -0.32 * d)
            wr("Pelvis", 14 * d, 80 * d, 12 * d)
            for side in ("L", "R"):
                ws(f"Lung_{side}", 1.0 - 0.38 * d, 1.0 - 0.24 * d, 1.0 - 0.34 * d)

    # --- 6. VELA OSSEA TEMPESTADE (29 bones, Grounded Apex Bone-Sail Biped) ---
    elif species_id == "vela_ossea_tempestade":
        sails = [("SailBase_F", "SailMid_F", "SailTip_F"), ("SailBase_M", "SailMid_M", "SailTip_M"), ("SailBase_B", "SailMid_B", "SailTip_B")]
        if clip_name == "Spawn":
            e = smoothstep(u)
            pop = pulse(u, 0.72, 0.24)
            wl("Pelvis", 0.0, 0.0, -0.26 * (1 - e) + 0.08 * pop)
            for b, m, t in sails:
                wr(b, 0, 12 * (1 - e), 0)
            ws("AmberCore", 0.65 + 0.35 * e + 0.24 * pop, 1.0, 0.65 + 0.35 * e + 0.24 * pop)
        elif clip_name == "Idle":
            b1 = math.sin(two_pi * u)
            b2 = math.sin(two_pi * 2.0 * u)
            wl("Pelvis", 0.0, 0.0, 0.025 * b1)
            wr("Spine1", 2.8 * b1, 2.5 * math.cos(two_pi * u), 0)
            # Rippling 3-segment storm sail billowing in the wind!
            for i, (b, m, t) in enumerate(sails):
                ph = i * 0.85
                wr(b, 0, 4.5 * math.sin(two_pi * u + ph), 0)
                wr(m, 0, 6.5 * math.sin(two_pi * u + ph + 0.5), 0)
                wr(t, 0, 8.5 * math.sin(two_pi * u + ph + 1.0), 0)
            wr("Tail1", 0, 0, 10.0 * b1)
            wr("Tail2", 0, 0, 12.0 * b2)
            as_ = 1.0 + 0.14 * (0.5 - 0.5 * math.cos(two_pi * 2.0 * u))
            ws("AmberCore", as_, as_, as_)
        elif clip_name == "Walk":
            # Stalking apex biped stride with billowing dorsal sail (zero root XY drift!)
            p1 = math.sin(two_pi * u)
            c1 = math.cos(two_pi * u)
            p2 = math.sin(two_pi * 2.0 * u)
            wl("Pelvis", 0.024 * p1, 0.0, 0.052 * abs(p1))
            wr("Pelvis", 6.0 * p2, 8.0 * p1, 6.0 * p1)
            for i, (b, m, t) in enumerate(sails):
                wr(b, -4.0 * p2, -6.5 * p1, -6.0 * p1)
                wr(m, 0, -6.0 * c1, 0)
            for side, s in [("L", 1), ("R", -1)]:
                lift = max(0.0, s * c1)
                wr(f"Hip_{side}", 26 * s * p1, 0, 0)
                wr(f"Knee_{side}", -24 * lift, 0, 0)
                wr(f"Ankle_{side}", 16 * lift, 0, 0)
                wr(f"Toe_{side}", 18 * lift, 0, 0)
        elif clip_name == "Attack":
            # Overhead bone-sail whip-cleave lunge!
            a = env_attack(u, 0.30, 0.48, 0.94)
            snap = pulse(u, 0.48, 0.16)
            wl("Pelvis", 0.0, -0.22 * max(0, a), 0.08 * snap)
            wr("Spine1", 22 * a, 0, 0)
            for b, m, t in sails:
                wr(b, 18 * a, 0, 0)
                wr(m, 14 * snap, 0, 0)
            ws("AmberCore", 1.0 + 0.32 * snap, 1.0 + 0.32 * snap, 1.0 + 0.32 * snap)
        elif clip_name == "Defend":
            # Crouches low & angles sail broadside like a storm shield!
            g = pulse(u, 0.45, 0.44)
            wl("Pelvis", 0.0, 0.04 * g, -0.18 * g)
            wr("Pelvis", -8 * g, 0, 22 * g)
            for b, m, t in sails:
                wr(b, 0, -14 * g, 0)
        elif clip_name == "CastMagic":
            # Tempest Conduit — dorsal sail thrashes left-right discharging lightning!
            ch = pulse(u, 0.52, 0.42)
            vib = math.sin(u * 12 * math.pi) * ch
            wl("Pelvis", 0.0, 0.0, 0.12 * ch)
            for i, (b, m, t) in enumerate(sails):
                wr(b, -8 * ch, 16 * vib, 0)
                wr(m, 0, 18 * vib, 0)
            ws("AmberCore", 1.0 + 0.42 * ch, 1.0 + 0.42 * ch, 1.0 + 0.42 * ch)
        elif clip_name == "Skill":
            # Apex Gale-Sail Guillotine Leap & Slam!
            wind = pulse(u, 0.22, 0.20)
            leap = pulse(u, 0.48, 0.18)
            slam = pulse(u, 0.72, 0.18)
            wl("Pelvis", 0.0, -0.12 * slam, -0.16 * wind + 0.44 * leap - 0.20 * slam)
            wr("Spine1", -20 * wind + 28 * slam, 0, 0)
            for b, m, t in sails:
                wr(b, -12 * wind + 20 * slam, 0, 0)
            ws("AmberCore", 1.0 + 0.45 * (leap + slam), 1.0 + 0.45 * (leap + slam), 1.0 + 0.45 * (leap + slam))
        elif clip_name == "Death":
            # Sail keels heavily onto side (holds F42..F52)
            d = ease_in_out(min(1.0, u / 0.80))
            wl("Pelvis", 0.0, 0.08 * d, -0.22 * d)
            wr("Pelvis", 14 * d, 82 * d, 14 * d)
            ws("AmberCore", 1.0 - 0.42 * d, 1.0 - 0.42 * d, 1.0 - 0.42 * d)

    # --- 7. SIFAO TURBINA VIVO (29 bones, Grounded Elite 4-Blade Turbine Maw Quadruped) ---
    elif species_id == "sifao_turbina_vivo":
        if clip_name == "Spawn":
            e = smoothstep(u)
            rev = pulse(u, 0.72, 0.24)
            wl("Pelvis", 0.0, 0.0, -0.28 * (1 - e))
            wr("TurbineRing", 0, 120 * rev, 0)
            ws("TurbineHub", 0.82 + 0.18 * e + 0.12 * rev, 1.0, 0.82 + 0.18 * e + 0.12 * rev)
        elif clip_name == "Idle":
            # Heavy mechanical inhale/exhale + slow cyclic turbine blade rotation!
            b1 = math.sin(two_pi * u)
            b2 = math.sin(two_pi * 2.0 * u)
            wl("Pelvis", 0.0, 0.0, 0.026 * b1)
            wr("Barrel1", 2.0 * b1, 1.8 * math.cos(two_pi * u), 0)
            # Periodic 90-degree-equivalent rock/spin on 4-blade turbine ring (exact loop at u=0!)
            wr("TurbineRing", 0, 28.0 * b1, 0)
            for bn, s in [("Blade_T", 1), ("Blade_B", 1), ("Blade_L", -1), ("Blade_R", -1)]:
                ws(bn, 1.0 + 0.08 * b2, 1.0, 1.0 + 0.08 * b2)
            ws("RearVent", 1.0 + 0.08 * b1, 1.0, 1.0 + 0.08 * b1)
        elif clip_name == "Walk":
            # Heavy elephantine barrel quadruped march (zero root XY drift!)
            p1 = math.sin(two_pi * u)
            c1 = math.cos(two_pi * u)
            p2 = math.sin(two_pi * 2.0 * u)
            wl("Pelvis", 0.026 * p1, 0.0, 0.048 * abs(p1))
            wr("Pelvis", 4.5 * p2, 6.5 * p1, 4.5 * p1)
            wr("TurbineRing", 0, 36.0 * p1, 0)
            for tag, sx, sy in [("FL", 1, -1), ("FR", -1, -1), ("BL", 1, 1), ("BR", -1, 1)]:
                alt = p1 if (sx * sy < 0) else -p1
                lift = max(0.0, c1 if (sx * sy < 0) else -c1)
                wr(f"Hip_{tag}", 22 * alt, 0, 0)
                wr(f"Knee_{tag}", -20 * lift, 0, 0)
                wr(f"Foot_{tag}", 14 * lift, 0, 0)
        elif clip_name == "Attack":
            # Turbine suction lunge forward with crisp blade twist (no rim pinching)
            a = env_attack(u, 0.30, 0.48, 0.94)
            snap = pulse(u, 0.48, 0.16)
            wl("Pelvis", 0.0, -0.24 * max(0, a), 0.06 * snap)
            wr("Barrel2", 14 * a, 0, 0)
            wr("TurbineRing", 0, 44 * snap, 0)
            ws("TurbineHub", 1.0 + 0.24 * snap, 1.0, 1.0 + 0.24 * snap)
        elif clip_name == "Defend":
            # Braces elephantine legs wide & flares barrel down!
            g = pulse(u, 0.45, 0.44)
            wl("Pelvis", 0.0, 0.04 * g, -0.20 * g)
            ws("Barrel1", 1.0 + 0.08 * g, 1.0, 1.0 + 0.08 * g)
            wr("TurbineRing", 0, -32 * g, 0)
        elif clip_name == "CastMagic":
            # Overdrive Vortex Siphon — pulsing oscillating turbine blades & blazing gills!
            ch = pulse(u, 0.52, 0.42)
            vib = math.sin(u * 12 * math.pi) * ch
            wl("Pelvis", 0.0, 0.0, 0.08 * ch)
            wr("TurbineRing", 0, 52 * math.sin(u * two_pi) * ch, 0)
            ws("TurbineHub", 1.0 + 0.26 * ch + 0.06 * vib, 1.0, 1.0 + 0.26 * ch + 0.06 * vib)
            ws("Gill_L", 1.0 + 0.22 * ch, 1.0, 1.0 + 0.22 * ch)
            ws("Gill_R", 1.0 + 0.22 * ch, 1.0, 1.0 + 0.22 * ch)
        elif clip_name == "Skill":
            # Turbine Shock-Stomp & Blast!
            wind = pulse(u, 0.22, 0.20)
            leap = pulse(u, 0.48, 0.18)
            slam = pulse(u, 0.72, 0.18)
            wl("Pelvis", 0.0, -0.10 * slam, -0.18 * wind + 0.42 * leap - 0.22 * slam)
            wr("TurbineRing", 0, 56 * math.sin(u * two_pi), 0)
            wr("Barrel2", -14 * wind + 20 * slam, 0, 0)
        elif clip_name == "Death":
            # Barrel slumps & rolls onto heavy side (holds F42..F52)
            d = ease_in_out(min(1.0, u / 0.80))
            wl("Pelvis", 0.0, 0.08 * d, -0.34 * d)
            wr("Pelvis", 14 * d, 80 * d, 12 * d)
            wr("TurbineRing", 0, 32 * d, 0)

    # --- 8. QUILHA ELETRO MARE (27 bones, Hovering 0.55m Manta-Ray Keel) ---
    elif species_id == "quilha_eletro_mare":
        if clip_name == "Spawn":
            e = smoothstep(u)
            flare = pulse(u, 0.72, 0.24)
            wl("Pelvis", 0.0, 0.0, -0.26 * (1 - e) + 0.18 * flare)
            for side, s in [("L", 1), ("R", -1)]:
                wr(f"Wing1_{side}", 0, 26 * s * (1 - e) - 18 * s * flare, 0)
                wr(f"Wing2_{side}", 0, 18 * s * (1 - e) - 14 * s * flare, 0)
        elif clip_name == "Idle":
            # Graceful manta-ray sinusoidal hover Z bob + organic pitch/roll + flowing 3-seg wing beats!
            b1 = math.sin(two_pi * u)
            b2 = math.sin(two_pi * 2.0 * u)
            wl("Pelvis", 0.022 * b1, 0.0, 0.095 * b2)
            wr("Pelvis", 5.5 * math.cos(two_pi * u), 7.0 * b1, 5.0 * b1)
            for side, s in [("L", 1), ("R", -1)]:
                wr(f"Wing1_{side}", 0, -16.0 * s * math.sin(two_pi * u), 0)
                wr(f"Wing2_{side}", 0, -20.0 * s * math.sin(two_pi * u - 0.65), 0)
                wr(f"Wing3_{side}", 0, -22.0 * s * math.sin(two_pi * u - 1.30), 0)
                wr(f"Flipper1_{side}", 0, -14.0 * s * math.sin(two_pi * u - 0.90), 0)
                ws(f"ElectroPad_{side}", 1.0 + 0.10 * b2, 1.0, 1.0 + 0.14 * b2)
            wr("Tail1", 10.0 * math.sin(two_pi * u - 0.5), 0, 12.0 * b1)
            wr("Tail2", 14.0 * math.sin(two_pi * u - 1.1), 0, 14.0 * math.cos(two_pi * u))
            wr("Tail3", 16.0 * math.sin(two_pi * u - 1.7), 0, 0)
        elif clip_name == "Walk":
            # Fast gliding manta cruise with sweeping wing waves (in-place zero Root XY drift!)
            p1 = math.sin(two_pi * u)
            p2 = math.sin(two_pi * 2.0 * u)
            wl("Pelvis", 0.028 * p1, 0.0, 0.11 * p2)
            wr("Pelvis", 10.0 + 5.0 * p2, 8.0 * p1, 6.0 * p1)
            for side, s in [("L", 1), ("R", -1)]:
                wr(f"Wing1_{side}", 0, -26.0 * s * math.sin(two_pi * u), 0)
                wr(f"Wing2_{side}", 0, -28.0 * s * math.sin(two_pi * u - 0.70), 0)
                wr(f"Wing3_{side}", 0, -30.0 * s * math.sin(two_pi * u - 1.40), 0)
                wr(f"Flipper1_{side}", 0, -18.0 * s * math.sin(two_pi * u - 1.00), 0)
            wr("Tail1", 12.0 * math.sin(two_pi * u - 0.6), 0, 16.0 * p1)
            wr("Tail2", 16.0 * math.sin(two_pi * u - 1.2), 0, 18.0 * math.cos(two_pi * u))
            wr("Tail3", 20.0 * math.sin(two_pi * u - 1.8), 0, 0)
        elif clip_name == "Attack":
            # Swooping electro-keel dart forward with wing snap!
            a = env_attack(u, 0.30, 0.48, 0.94)
            snap = pulse(u, 0.48, 0.16)
            wl("Pelvis", 0.0, -0.26 * max(0, a), 0.10 * snap - 0.08 * max(0, -a))
            wr("Pelvis", 18 * a, 0, 0)
            for side, s in [("L", 1), ("R", -1)]:
                wr(f"Wing1_{side}", 0, -28 * s * max(0, -a) + 26 * s * snap, 0)
                wr(f"Wing2_{side}", 0, -24 * s * max(0, -a) + 22 * s * snap, 0)
                ws(f"ElectroPad_{side}", 1.0 + 0.28 * snap, 1.0, 1.0 + 0.30 * snap)
            wr("Tail1", -16 * snap, 0, 0)
        elif clip_name == "Defend":
            # Wraps wings downward around keel like an armored ray shield!
            g = pulse(u, 0.45, 0.44)
            wl("Pelvis", 0.0, 0.06 * g, -0.14 * g)
            for side, s in [("L", 1), ("R", -1)]:
                wr(f"Wing1_{side}", 0, 32 * s * g, 0)
                wr(f"Wing2_{side}", 0, 28 * s * g, 0)
                wr(f"Flipper1_{side}", 0, 20 * s * g, 0)
        elif clip_name == "CastMagic":
            # Electro-Tide Surge — hovers high pulsing both blue dorsal electro-pads!
            ch = pulse(u, 0.52, 0.42)
            vib = math.sin(u * 12 * math.pi) * ch
            wl("Pelvis", 0.0, 0.0, 0.26 * ch)
            wr("Pelvis", -10 * ch, 8 * vib, 0)
            for side, s in [("L", 1), ("R", -1)]:
                wr(f"Wing1_{side}", 0, -24 * s * ch + 10 * s * vib, 0)
                wr(f"Wing2_{side}", 0, -18 * s * ch, 0)
                ws(f"ElectroPad_{side}", 1.0 + 0.38 * ch + 0.08 * vib, 1.0, 1.0 + 0.42 * ch)
        elif clip_name == "Skill":
            # Barrel-roll Electro-Ray Dive Slam!
            wind = pulse(u, 0.22, 0.20)
            rise = pulse(u, 0.48, 0.18)
            slam = pulse(u, 0.72, 0.18)
            wl("Pelvis", 0.0, -0.14 * slam, -0.12 * wind + 0.40 * rise - 0.20 * slam)
            wr("Pelvis", -16 * wind + 26 * slam, 28 * math.sin(u * two_pi), 0)
            for side, s in [("L", 1), ("R", -1)]:
                wr(f"Wing1_{side}", 0, -32 * s * rise + 28 * s * slam, 0)
                ws(f"ElectroPad_{side}", 1.0 + 0.40 * (rise + slam), 1.0, 1.0 + 0.40 * (rise + slam))
        elif clip_name == "Death":
            # Flips upside-down / sideways & curls wings limp (holds F42..F52)
            d = ease_in_out(min(1.0, u / 0.80))
            wl("Pelvis", 0.0, 0.06 * d, -0.22 * d)
            wr("Pelvis", 16 * d, 165 * d, 14 * d)
            for side, s in [("L", 1), ("R", -1)]:
                wr(f"Wing1_{side}", 0, 26 * s * d, 0)
                wr(f"Wing2_{side}", 0, 22 * s * d, 0)
            wr("Tail1", 18 * d, 0, 0)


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

    # Verify Root XY zero drift on Walk!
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
def setup_cycles_qa_scene(mesh_obj, res=280, samples=10):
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
    dist = max(2.2, radius * 3.15)
    cam.location = center + Vector((dist * 0.62, -dist * 0.78, dist * 0.28))
    cam.rotation_euler = (center - cam.location).normalized().to_track_quat("-Z", "Y").to_euler()
    scene.camera = cam
    return cam, center, dist, mn, mx


def draw_skeleton_overlay(img_path, arm_obj, cam, res=280):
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

    # Bust framing tuned per Phase 8 & 9 silhouette (facing -Y)
    focus_map = {
        "turibulo_vivo_aurora":          (Vector((0.0, -0.10, 1.38)), Vector((0.88, -2.52, 1.88)), 42.0),
        "coluna_cerebro_incandescente":  (Vector((0.0, -0.08, 1.48)), Vector((0.68, -2.10, 1.72)), 44.0),
        "helio_semente_carnivora":       (Vector((0.0, -0.10, 1.24)), Vector((0.92, -2.42, 1.48)), 42.0),
        "estalagmite_fossil_gelo":       (Vector((0.0, -0.12, 1.18)), Vector((0.84, -2.30, 1.42)), 44.0),
        "boia_pulmao_sal_ionico":        (Vector((0.0, -0.10, 0.96)), Vector((0.96, -2.58, 1.28)), 40.0),
        "vela_ossea_tempestade":         (Vector((0.0, -0.02, 1.06)), Vector((1.88, -1.72, 1.26)), 40.0),
        "sifao_turbina_vivo":            (Vector((0.0, -0.32, 0.88)), Vector((0.86, -2.40, 1.16)), 42.0),
        "quilha_eletro_mare":            (Vector((0.0, -0.12, 0.40)), Vector((0.96, -2.26, 1.12)), 40.0),
    }
    tgt, loc, lens = focus_map[species_id]
    cam.data.lens = lens
    cam.location = loc
    cam.rotation_euler = (tgt - cam.location).normalized().to_track_quat("-Z", "Y").to_euler()

    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.use_denoising = False
    scene.cycles.samples = 18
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

        # Live-bounds auto-framing so zero clipping occurs on any pose (including Death/Skill leaps)
        deps = bpy.context.evaluated_depsgraph_get()
        me_eval = mesh_obj.evaluated_get(deps)
        ev_bb = [me_eval.matrix_world @ Vector(c) for c in me_eval.bound_box]
        ev_mn = Vector((min(v.x for v in ev_bb), min(v.y for v in ev_bb), min(v.z for v in ev_bb)))
        ev_mx = Vector((max(v.x for v in ev_bb), max(v.y for v in ev_bb), max(v.z for v in ev_bb)))
        ev_ctr = (ev_mn + ev_mx) * 0.5
        ev_rad = max(ev_mx.x - ev_mn.x, ev_mx.y - ev_mn.y, ev_mx.z - ev_mn.z) * 0.5
        use_ctr = ev_ctr
        use_dist = max(dist * 1.12, ev_rad * 3.65)

        cam.location = use_ctr + Vector((use_dist * 0.62, -use_dist * 0.78, use_dist * 0.30))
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
    pad_l = 290
    pad_t = 54
    W = pad_l + len(cols) * tw
    H = pad_t + len(all_rows) * th
    sheet = Image.new("RGB", (W, H), (14, 18, 26))
    draw = ImageDraw.Draw(sheet)

    try:
        font_hdr = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 18)
        font_lbl = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 12)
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
        draw.text((12, y0 + 50), f"pm_{sid}", fill=(245, 248, 255), font=font_lbl)
        draw.text((12, y0 + 82), f"Bones: {stats['bones']}", fill=(160, 220, 255), font=font_sub)
        draw.text((12, y0 + 102), f"Tris: {stats['tris']} ({stats['verts']}v)", fill=(160, 220, 255), font=font_sub)
        draw.text((12, y0 + 122), f"Bnd%: {stats['bnd_pct']:.3f}%  Loose: {stats['loose_verts']}", fill=(160, 255, 190), font=font_sub)
        draw.text((12, y0 + 142), f"FBX: {stats['fbx_bytes'] / 1e6:.2f} MB", fill=(160, 255, 190), font=font_sub)
        max_s = max(stats["rt_seams"].values())
        draw.text((12, y0 + 162), f"Seam max: {max_s:.6f}", fill=(160, 255, 190), font=font_sub)
        draw.text((12, y0 + 182), f"RootXY drift: {stats['walk_root_xy_drift']:.5f}", fill=(160, 255, 190), font=font_sub)
        draw.text((12, y0 + 202), f"Em: {em_mode} ({em_pct:.2f}%)", fill=(255, 210, 140), font=font_sub)
        draw.text((12, y0 + 222), f"MaxW/v: {stats['max_weights']} Unw: {stats['unweighted']}", fill=(160, 255, 190), font=font_sub)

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
    for sid, _, _, _, _ in target_species:
        exclude_metas.append(os.path.join(MODELS_OUT, f"pm_{sid}.fbx.meta"))
        for suf in ("albedo", "normal", "roughness", "emissive"):
            exclude_metas.append(os.path.join(TEXTURES_OUT, f"tex_pm_{sid}_{suf}.png.meta"))
    used_guids = collect_existing_guids(exclude_metas)
    print(f"[GUID] Collected {len(used_guids)} existing GUIDs from Game/Assets/**/*.meta", flush=True)

    summary = []
    qa_rows = []
    for sid, zname, fmt, exp_bones, em_mode in target_species:
        t0 = time.time()
        print(f"\n========== BUILDING pm_{sid} ({zname}, {fmt}, {exp_bones} bones, em={em_mode}) ==========", flush=True)
        mesh_obj = load_clean_mesh(sid, zname, fmt, use_cache=args.use_cache)
        albedo_p, normal_p, rough_p, em_p, em_pct = build_textures_for_species(sid, zname, fmt, em_mode, mesh_obj)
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
                cam, _, _, mn, mx = setup_cycles_qa_scene(mesh_obj, res=PORTRAIT_SIZE, samples=18)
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

        bpy.ops.wm.read_factory_settings(use_empty=True)
        gc.collect()

    if qa_rows:
        assemble_qa_sheet(qa_rows)

    summary_path = os.path.join(CACHE_DIR, "f59_rig_f89_summary.json")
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
