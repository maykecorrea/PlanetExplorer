"""
Strategic Mini-Bosses AAA Rig, 8-Clip Animation, PBR Textures & 3D Portraits Pipeline
Assets (from Google Drive 1he16hp9pe_bOJnjfXDpx6p-QQVPVCsSE):
  1. mb_devorador_fauces   (zip 1 — Maw-Crowned Devourer, eldritch ape-colossus w/ circular tooth crown)
  2. mb_cerbero_ossario    (zip 2 — Twin-Skull Ossuary Hound, bicephalous bone beast)
  3. mb_escorpiao_carmesim (zip 3 — Crimson Scorpion Archon, hexapod scythe-centaur w/ segmented tail)
  4. mb_cao_basalto_magma  (zip 4 — Volcanic Basalt Hellhound, hexapod magma hound + real emissive)

Usage (Blender 4.0.2):
  blender --background --python Game/BlenderSource/Scripts/mb4_strategic_miniboss_rig.py -- [--only <id>] [--skip-qa] [--skip-portraits]
"""
import sys
sys.path.append('/usr/lib/python3/dist-packages')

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
ARTIFACTS_DIR = "/home/antigravity/.gemini/jetski/brain/v1/default/jetski_remote_agents_3p_devbox/983b108c-e908-451b-a069-fa2ba65ec636"
EXTRACTED_DIR = "/tmp/miniboss_drive/extracted"
CACHE_DIR = "/tmp/miniboss_drive/rig_cache"
QA_OUT = os.path.join(ARTIFACTS_DIR, "mb4_rig_qa.png")
QA_TILES_DIR = os.path.join(CACHE_DIR, "qa_tiles")

MODELS_OUT = os.path.join(REPO_ROOT, "Game/Assets/Resources/Models/StrategicMiniBosses")
TEXTURES_OUT = os.path.join(REPO_ROOT, "Game/Assets/Resources/Textures/StrategicMiniBosses")
PORTRAITS_OUT = os.path.join(REPO_ROOT, "Game/Assets/Resources/Textures/UI/StrategicMiniBosses/Portraits")

TEMPLATE_FBX_META = os.path.join(REPO_ROOT, "Game/Assets/Resources/Models/SpaceMonsters/sm_alien_fish.fbx.meta")
TEMPLATE_TEX_META_ALBEDO = os.path.join(REPO_ROOT, "Game/Assets/Resources/Textures/SpaceMonsters/tex_sm_alien_fish_albedo.png.meta")
TEMPLATE_TEX_META_NORMAL = os.path.join(REPO_ROOT, "Game/Assets/Resources/Textures/SpaceMonsters/tex_sm_alien_fish_normal.png.meta")
TEMPLATE_SPRITE_META = os.path.join(REPO_ROOT, "Game/Assets/Resources/Textures/UI/PlanetaryMonsters/Frames/frame_pm_portrait_bezel.png.meta")

FPS = 30
TARGET_TRIS = 26000
TEX_SIZE = 1024
PORTRAIT_SIZE = 512

# Exact 8 clips required by PlanetaryMonsterAnimRules & PlanetaryMonsterAnimationDriver
CLIPS = [
    ("Spawn",     0, 48, False),
    ("Idle",      0, 90, True),
    ("Walk",      0, 48, True),
    ("Attack",    0, 32, False),
    ("Defend",    0, 36, False),
    ("CastMagic", 0, 48, False),
    ("Skill",     0, 54, False),
    ("Death",     0, 52, False),
]

MINIBOSS_LIST = [
    ("mb_devorador_fauces",   "mb_1"),
    ("mb_cerbero_ossario",    "mb_2"),
    ("mb_escorpiao_carmesim", "mb_3"),
    ("mb_cao_basalto_magma",  "mb_4"),
]

PORTRAIT_RIM_COLORS = {
    "mb_devorador_fauces":   (0.76, 0.36, 1.00),  # abyssal violet
    "mb_cerbero_ossario":    (1.00, 0.72, 0.48),  # pale bone amber
    "mb_escorpiao_carmesim": (1.00, 0.16, 0.24),  # blood crimson
    "mb_cao_basalto_magma":  (1.00, 0.42, 0.10),  # volcanic magma
}


# ---------------------------------------------------------------------------
# GUID & Unity .meta Utilities (zero collisions across Game/Assets/**/*.meta)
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
        g = hashlib.sha256(f"mb4_strategic:{seed}:{i}".encode("utf-8")).hexdigest()[:32]
        if g not in used_guids:
            used_guids.add(g)
            return g
        i += 1


def deterministic_internal_id(seed, used_ids):
    i = 0
    while True:
        h = hashlib.sha256(f"mb4_clip_id:{seed}:{i}".encode("utf-8")).digest()
        val = int.from_bytes(h[:8], "little", signed=True)
        if val != 0 and val not in used_ids:
            used_ids.add(val)
            return val
        i += 1


def write_texture_meta(meta_path, guid, is_normal=False, is_srgb=True):
    tpl_path = TEMPLATE_TEX_META_NORMAL if is_normal else TEMPLATE_TEX_META_ALBEDO
    with open(tpl_path, "r", encoding="utf-8") as f:
        txt = f.read()
    txt = re.sub(r"^guid:\s*[0-9a-f]{32}", f"guid: {guid}", txt, count=1, flags=re.M)
    txt = re.sub(r"sRGBTexture:\s*\d+", f"sRGBTexture: {1 if is_srgb else 0}", txt, count=1)
    txt = re.sub(r"textureType:\s*\d+", f"textureType: {1 if is_normal else 0}", txt, count=1)
    txt = re.sub(r"convertToNormalMap:\s*\d+", "convertToNormalMap: 0", txt, count=1)
    txt = re.sub(r"maxTextureSize:\s*\d+", f"maxTextureSize: {TEX_SIZE}", txt)
    with open(meta_path, "w", encoding="utf-8") as f:
        f.write(txt)


def write_sprite_meta(meta_path, guid, max_size=512):
    if os.path.exists(TEMPLATE_SPRITE_META):
        with open(TEMPLATE_SPRITE_META, "r", encoding="utf-8") as f:
            txt = f.read()
        txt = re.sub(r"^guid:\s*[0-9a-f]{32}", f"guid: {guid}", txt, count=1, flags=re.M)
        txt = re.sub(r"textureType:\s*\d+", "textureType: 8", txt, count=1)
        txt = re.sub(r"spriteMode:\s*\d+", "spriteMode: 1", txt, count=1)
        txt = re.sub(r"alphaIsTransparency:\s*\d+", "alphaIsTransparency: 1", txt, count=1)
        txt = re.sub(r"maxTextureSize:\s*\d+", f"maxTextureSize: {max_size}", txt)
    else:
        txt = f"""fileFormatVersion: 2
guid: {guid}
TextureImporter:
  internalIDToNameTable: []
  externalObjects: {{}}
  serializedVersion: 13
  mipmaps:
    mipMapMode: 0
    enableMipMap: 0
    sRGBTexture: 1
  textureFormat: 1
  maxTextureSize: {max_size}
  textureCompression: 0
  alphaIsTransparency: 1
  spriteMode: 1
  textureType: 8
  spritePixelsToUnits: 100
"""
    with open(meta_path, "w", encoding="utf-8") as f:
        f.write(txt)


def write_fbx_meta(meta_path, guid, species_id, take_map):
    with open(TEMPLATE_FBX_META, "r", encoding="utf-8") as f:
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
# 3D Mask -> UV Rasterization & PBR Texture Baking
# ---------------------------------------------------------------------------
def rasterize_3d_mask_to_uv(mesh_obj, size, mask_fn):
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
    out_img = out_img.filter(ImageFilter.GaussianBlur(radius=2.2))
    return np.asarray(out_img, dtype=np.float32) / 255.0


def build_textures_for_species(species_id, folder_id, mesh_obj):
    os.makedirs(TEXTURES_OUT, exist_ok=True)
    os.makedirs(CACHE_DIR, exist_ok=True)

    raw_diff = os.path.join(CACHE_DIR, f"{species_id}_texture_diffuse.png")
    raw_norm = os.path.join(CACHE_DIR, f"{species_id}_texture_normal.png")
    raw_mr = os.path.join(CACHE_DIR, f"{species_id}_texture_metallic-texture_roughness.png")

    # 1. Albedo (1024x1024 RGB sRGB)
    albedo_img = Image.open(raw_diff).convert("RGB").resize((TEX_SIZE, TEX_SIZE), Image.Resampling.LANCZOS)
    albedo_path = os.path.join(TEXTURES_OUT, f"tex_{species_id}_albedo.png")
    albedo_img.save(albedo_path, optimize=True)

    # 2. Normal (1024x1024 RGB linear, re-normalized unit tangent vectors)
    norm_img = Image.open(raw_norm).convert("RGB").resize((TEX_SIZE, TEX_SIZE), Image.Resampling.BILINEAR)
    n_arr = np.asarray(norm_img, dtype=np.float32) / 255.0 * 2.0 - 1.0
    n_len = np.sqrt(np.maximum(1e-8, np.sum(n_arr * n_arr, axis=2, keepdims=True)))
    n_arr = np.clip((n_arr / n_len) * 0.5 + 0.5, 0.0, 1.0)
    normal_path = os.path.join(TEXTURES_OUT, f"tex_{species_id}_normal.png")
    Image.fromarray((n_arr * 255.0 + 0.5).astype(np.uint8), mode="RGB").save(normal_path, optimize=True)

    # 3. Roughness (1024x1024 L linear — green channel of glTF metallicRoughness)
    mr_img = Image.open(raw_mr).convert("RGB").resize((TEX_SIZE, TEX_SIZE), Image.Resampling.BILINEAR)
    rough_arr = np.asarray(mr_img, dtype=np.uint8)[:, :, 1]
    rough_path = os.path.join(TEXTURES_OUT, f"tex_{species_id}_roughness.png")
    Image.fromarray(rough_arr, mode="L").save(rough_path, optimize=True)

    # 4. Emissive (1024x1024 RGB sRGB — selective high-contrast glow!)
    em_path = os.path.join(TEXTURES_OUT, f"tex_{species_id}_emissive.png")
    alb = np.asarray(albedo_img, dtype=np.float32) / 255.0
    r, g, b = alb[:, :, 0], alb[:, :, 1], alb[:, :, 2]
    lum = 0.299 * r + 0.587 * g + 0.114 * b

    if species_id == "mb_cao_basalto_magma":
        # Combine real texture_emissive.png (eyes) + orange incandescent magma cracks from albedo!
        real_em_path = os.path.join(EXTRACTED_DIR, folder_id, "texture_emissive.png")
        base_em = np.zeros_like(alb)
        if os.path.exists(real_em_path):
            em_src = Image.open(real_em_path).convert("RGB").resize((TEX_SIZE, TEX_SIZE), Image.Resampling.LANCZOS)
            base_em = np.asarray(em_src, dtype=np.float32) / 255.0
            # Boost tiny eye spots softly so they shine brightly in URP Bloom
            base_em = np.clip(base_em * 1.45, 0.0, 1.0)
        # Extract orange-red lava veins: high R relative to G & B, warm hue
        lava_score = np.clip((r - b - 0.18) / 0.28, 0.0, 1.0) * np.clip((r - g * 0.82 - 0.08) / 0.22, 0.0, 1.0)
        lava_score = np.power(lava_score, 1.35) * np.clip((r - 0.28) / 0.25, 0.0, 1.0)
        lava_col = np.stack([lava_score * 1.0, lava_score * 0.36, lava_score * 0.06], axis=2)
        em = np.clip(np.maximum(base_em, lava_col * 1.15), 0.0, 1.0)

    elif species_id == "mb_escorpiao_carmesim":
        # Glowing crimson eyes on skull + glistening venomous stinger bulb
        def eye_zone(co):
            d_c = np.linalg.norm(co - np.array([0.0, -0.40, 1.12]), axis=1)
            return np.clip(1.0 - d_c / 0.22, 0.0, 1.0)
        def stinger_zone(co):
            return ((co[:, 1] > 0.12) & (co[:, 2] > 1.56)).astype(np.float32)
        m_eye = rasterize_3d_mask_to_uv(mesh_obj, TEX_SIZE, eye_zone)
        m_stg = rasterize_3d_mask_to_uv(mesh_obj, TEX_SIZE, stinger_zone)
        red_mask = np.clip((r - (g + b) * 0.5 - 0.08) / 0.22, 0.0, 1.0)
        em = np.zeros_like(alb)
        em += (red_mask * m_eye)[:, :, None] * np.array([1.0, 0.14, 0.20]) * 1.25
        em += (red_mask * m_stg)[:, :, None] * np.array([0.96, 0.12, 0.22]) * 0.85

    elif species_id == "mb_devorador_fauces":
        # Eerie abyssal violet-amber glint inside shoulder eyes & deep maw throat
        def shoulder_eye_zone(co):
            d_l = (co[:, 0] > 0.16) & (co[:, 2] > 0.98) & (co[:, 2] < 1.55) & (co[:, 1] < 0.05)
            d_r = (co[:, 0] < -0.16) & (co[:, 2] > 0.98) & (co[:, 2] < 1.55) & (co[:, 1] < 0.05)
            return (d_l | d_r).astype(np.float32)
        def maw_throat_zone(co):
            d = np.linalg.norm(co - np.array([0.0, -0.32, 1.62]), axis=1)
            return np.clip(1.0 - d / 0.26, 0.0, 1.0)
        m_eye = rasterize_3d_mask_to_uv(mesh_obj, TEX_SIZE, shoulder_eye_zone)
        m_maw = rasterize_3d_mask_to_uv(mesh_obj, TEX_SIZE, maw_throat_zone)
        dark_pupil = np.clip((0.16 - lum) / 0.12, 0.0, 1.0) * (m_eye > 0.25)
        deep_maw = np.clip((0.36 - lum) / 0.24, 0.0, 1.0) * np.clip((r - b - 0.02) / 0.18, 0.0, 1.0) * m_maw
        em = np.zeros_like(alb)
        em += dark_pupil[:, :, None] * np.array([0.78, 0.26, 1.0]) * 0.72
        em += deep_maw[:, :, None] * np.array([0.92, 0.22, 0.48]) * 0.48

    elif species_id == "mb_cerbero_ossario":
        # Haunted ember eyes inside twin skulls + subtle crimson ribcage core glow
        def skull_eye_zone(co):
            d_l = np.linalg.norm(co - np.array([0.25, -0.78, 1.42]), axis=1)
            d_r = np.linalg.norm(co - np.array([-0.25, -0.78, 1.42]), axis=1)
            return np.clip(1.0 - np.minimum(d_l, d_r) / 0.22, 0.0, 1.0)
        def chest_zone(co):
            return ((np.abs(co[:, 0]) < 0.26) & (co[:, 1] < -0.10) & (co[:, 2] > 0.72) & (co[:, 2] < 1.18)).astype(np.float32)
        m_eye = rasterize_3d_mask_to_uv(mesh_obj, TEX_SIZE, skull_eye_zone)
        m_rib = rasterize_3d_mask_to_uv(mesh_obj, TEX_SIZE, chest_zone)
        socket_glow = np.clip((0.30 - lum) / 0.22, 0.0, 1.0) * (m_eye > 0.20)
        rib_glow = np.clip((r - b - 0.08) / 0.22, 0.0, 1.0) * (m_rib > 0.25)
        em = np.zeros_like(alb)
        em += socket_glow[:, :, None] * np.array([1.0, 0.56, 0.18]) * 0.80
        em += rib_glow[:, :, None] * np.array([0.90, 0.18, 0.24]) * 0.52

    em = np.clip(em, 0.0, 1.0)
    nz_pct = float((em.max(axis=2) > 0.05).mean() * 100.0)
    print(f"  [EMISSIVE] {species_id}: active_glow_pixels={nz_pct:.2f}%")
    Image.fromarray((em * 255.0 + 0.5).astype(np.uint8), mode="RGB").save(em_path, optimize=True)
    return albedo_path, normal_path, rough_path, em_path


def wire_pbr_material(mesh_obj, species_id, albedo_path, normal_path, rough_path, em_path):
    mat = mesh_obj.data.materials[0] if mesh_obj.data.materials else bpy.data.materials.new(f"Mat_{species_id}")
    if not mesh_obj.data.materials:
        mesh_obj.data.materials.append(mat)
    mat.name = f"Mat_{species_id}"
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
    bsdf.inputs["Emission Strength"].default_value = 2.4 if species_id == "mb_cao_basalto_magma" else 1.7


# ---------------------------------------------------------------------------
# Mesh Import & Clean Decimation (~22k tris, UV-safe)
# ---------------------------------------------------------------------------
def load_clean_mesh(species_id, folder_id):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    glb = os.path.join(EXTRACTED_DIR, folder_id, "base_basic_pbr.glb")
    bpy.ops.import_scene.gltf(filepath=glb)
    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    bpy.ops.object.select_all(action="DESELECT")
    for m in meshes:
        m.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    if len(meshes) > 1:
        bpy.ops.object.join()
    obj = bpy.context.view_layer.objects.active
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

    # 1. Weld unwelded UV-seam vertices BEFORE decimation so DECIMATE never rips cracks open
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.mesh.remove_doubles(threshold=1e-4)
    bpy.ops.object.mode_set(mode="OBJECT")

    orig_tris = len(obj.data.polygons)
    mod = obj.modifiers.new("DecimateUV", "DECIMATE")
    mod.decimate_type = "COLLAPSE"
    mod.delimit = {"UV"}
    mod.ratio = float(TARGET_TRIS) / max(1, orig_tris)
    mod.use_collapse_triangulate = True
    bpy.ops.object.modifier_apply(modifier=mod.name)

    # If UV island seams prevented reaching TARGET_TRIS, finish collapsing on the watertight mesh
    cur_tris = len(obj.data.polygons)
    if cur_tris > int(TARGET_TRIS * 1.25):
        mod2 = obj.modifiers.new("DecimateFill", "DECIMATE")
        mod2.decimate_type = "COLLAPSE"
        mod2.ratio = float(TARGET_TRIS) / max(1, cur_tris)
        mod2.use_collapse_triangulate = True
        bpy.ops.object.modifier_apply(modifier=mod2.name)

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

    # Re-ground min Z to 0.0
    co = np.empty(len(obj.data.vertices) * 3, dtype=np.float32)
    obj.data.vertices.foreach_get("co", co)
    co = co.reshape(-1, 3)
    if not np.isfinite(co).all():
        co = np.nan_to_num(co, nan=0.0, posinf=0.0, neginf=0.0)
    min_z = float(co[:, 2].min())
    co[:, 2] -= min_z
    obj.data.vertices.foreach_set("co", co.ravel())
    obj.data.update()

    obj.name = f"{species_id}_Mesh"
    obj.data.name = f"{species_id}_MeshData"
    bpy.ops.object.shade_smooth()
    return obj


# ---------------------------------------------------------------------------
# Anatomical Skeleton Specs (derived from exact vertex cluster measurements)
# Tuple: (name, parent, head_xyz, tail_xyz, use_deform, zone_tag)
# ---------------------------------------------------------------------------
def get_skeleton_spec(species_id):
    if species_id == "mb_devorador_fauces":
        # Eldritch ape-colossus: Pelvis..Chest, circular tooth crown (4 radial jaws), heavy gorilla arms + legs
        bones = [
            ("Root",           None,       (0.0,  0.00, 0.00), (0.0,  0.00, 0.25), False, "root"),
            ("Pelvis",         "Root",     (0.0,  0.16, 0.72), (0.0,  0.08, 0.90), True,  "core"),
            ("Spine1",         "Pelvis",   (0.0,  0.08, 0.90), (0.0, -0.02, 1.12), True,  "core"),
            ("Spine2",         "Spine1",   (0.0, -0.02, 1.12), (0.0, -0.10, 1.32), True,  "core"),
            ("Chest",          "Spine2",   (0.0, -0.10, 1.32), (0.0, -0.18, 1.48), True,  "core"),
            ("Maw_Base",       "Chest",    (0.0, -0.22, 1.46), (0.0, -0.32, 1.66), True,  "maw_base"),
            ("Maw_Jaw_Front",  "Maw_Base", (0.0, -0.34, 1.54), (0.0, -0.58, 1.72), True,  "maw_front"),
            ("Maw_Jaw_Back",   "Maw_Base", (0.0, -0.20, 1.58), (0.0, -0.04, 1.84), True,  "maw_back"),
            ("Maw_Jaw_L",      "Maw_Base", (0.14,-0.32, 1.58), (0.30,-0.36, 1.78), True,  "maw_L"),
            ("Maw_Jaw_R",      "Maw_Base", (-0.14,-0.32,1.58), (-0.30,-0.36,1.78), True,  "maw_R"),
        ]
        for side, s in [("L", 1.0), ("R", -1.0)]:
            bones += [
                (f"Shoulder_{side}",  "Chest",               (0.24*s,-0.08, 1.38), (0.48*s,-0.02, 1.24), True, f"arm_{side}"),
                (f"UpperArm_{side}",  f"Shoulder_{side}",    (0.48*s,-0.02, 1.24), (0.56*s,-0.08, 0.80), True, f"arm_{side}"),
                (f"ForeArm_{side}",   f"UpperArm_{side}",    (0.56*s,-0.08, 0.80), (0.50*s,-0.24, 0.34), True, f"arm_{side}"),
                (f"Hand_{side}",      f"ForeArm_{side}",     (0.50*s,-0.24, 0.34), (0.45*s,-0.36, 0.12), True, f"arm_{side}"),
                (f"Hip_{side}",       "Pelvis",              (0.22*s, 0.22, 0.72), (0.29*s, 0.26, 0.44), True, f"leg_{side}"),
                (f"Shin_{side}",      f"Hip_{side}",         (0.29*s, 0.26, 0.44), (0.30*s, 0.34, 0.14), True, f"leg_{side}"),
                (f"Foot_{side}",      f"Shin_{side}",        (0.30*s, 0.34, 0.14), (0.30*s, 0.18, 0.04), True, f"leg_{side}"),
            ]
        return bones

    if species_id == "mb_cerbero_ossario":
        # Twin-skull knuckle-walking ossuary hound (~28 bones)
        bones = [
            ("Root",     None,     (0.0,  0.00, 0.00), (0.0,  0.00, 0.25), False, "root"),
            ("Pelvis",   "Root",   (0.0,  0.40, 0.72), (0.0,  0.20, 0.84), True,  "core"),
            ("Spine1",   "Pelvis", (0.0,  0.20, 0.84), (0.0, -0.02, 1.00), True,  "core"),
            ("Spine2",   "Spine1", (0.0, -0.02, 1.00), (0.0, -0.22, 1.16), True,  "core"),
            ("Chest",    "Spine2", (0.0, -0.22, 1.16), (0.0, -0.34, 1.24), True,  "core"),
        ]
        for side, s in [("L", 1.0), ("R", -1.0)]:
            bones += [
                # Independent twin neck -> skull -> jaw!
                (f"Neck_{side}",      "Chest",              (0.14*s,-0.32, 1.22), (0.24*s,-0.50, 1.38), True, f"head_{side}"),
                (f"Head_{side}",      f"Neck_{side}",       (0.24*s,-0.50, 1.38), (0.28*s,-0.88, 1.34), True, f"head_{side}"),
                (f"Jaw_{side}",       f"Head_{side}",       (0.24*s,-0.56, 1.24), (0.27*s,-0.86, 1.12), True, f"jaw_{side}"),
                # Heavy skeletal front arm/knuckle leg
                (f"Shoulder_{side}",  "Chest",              (0.32*s,-0.16, 1.14), (0.52*s,-0.24, 0.94), True, f"fleg_{side}"),
                (f"UpperArm_{side}",  f"Shoulder_{side}",   (0.52*s,-0.24, 0.94), (0.58*s,-0.32, 0.56), True, f"fleg_{side}"),
                (f"ForeArm_{side}",   f"UpperArm_{side}",   (0.58*s,-0.32, 0.56), (0.55*s,-0.44, 0.18), True, f"fleg_{side}"),
                (f"Hand_{side}",      f"ForeArm_{side}",    (0.55*s,-0.44, 0.18), (0.54*s,-0.52, 0.04), True, f"fleg_{side}"),
                # Hind legs
                (f"Hip_{side}",       "Pelvis",             (0.28*s, 0.44, 0.72), (0.40*s, 0.54, 0.44), True, f"bleg_{side}"),
                (f"Shin_{side}",      f"Hip_{side}",        (0.40*s, 0.54, 0.44), (0.40*s, 0.62, 0.14), True, f"bleg_{side}"),
                (f"Foot_{side}",      f"Shin_{side}",       (0.40*s, 0.62, 0.14), (0.40*s, 0.48, 0.03), True, f"bleg_{side}"),
            ]
        return bones

    if species_id == "mb_escorpiao_carmesim":
        # Hexapod scorpion centaur with 2 scythe arms + 6 arachnid legs + 5-segment tail & stinger (~42 bones)
        bones = [
            ("Root",     None,     (0.0,  0.00, 0.00), (0.0,  0.00, 0.25), False, "root"),
            ("Pelvis",   "Root",   (0.0,  0.06, 0.62), (0.0, -0.06, 0.76), True,  "lower"),
            ("Spine1",   "Pelvis", (0.0, -0.06, 0.76), (0.0, -0.14, 0.96), True,  "torso"),
            ("Chest",    "Spine1", (0.0, -0.14, 0.96), (0.0, -0.18, 1.16), True,  "torso"),
            ("Neck",     "Chest",  (0.0, -0.18, 1.16), (0.0, -0.24, 1.26), True,  "head"),
            ("Head",     "Neck",   (0.0, -0.24, 1.26), (0.0, -0.44, 1.32), True,  "head"),
            ("Jaw",      "Head",   (0.0, -0.26, 1.16), (0.0, -0.44, 1.12), True,  "jaw"),
            # 5-segment curving tail + stinger
            ("Tail1",    "Pelvis", (0.0,  0.26, 0.68), (0.0,  0.54, 0.92), True,  "tail"),
            ("Tail2",    "Tail1",  (0.0,  0.54, 0.92), (0.0,  0.58, 1.24), True,  "tail"),
            ("Tail3",    "Tail2",  (0.0,  0.58, 1.24), (0.0,  0.48, 1.54), True,  "tail"),
            ("Tail4",    "Tail3",  (0.0,  0.48, 1.54), (0.0,  0.30, 1.74), True,  "tail"),
            ("Stinger",  "Tail4",  (0.0,  0.30, 1.74), (0.0,  0.04, 1.72), True,  "stinger"),
        ]
        leg_rows = [
            ("Leg1", -0.12, -0.32, -0.52),
            ("Leg2",  0.04,  0.00,  0.00),
            ("Leg3",  0.24,  0.36,  0.50),
        ]
        for side, s in [("L", 1.0), ("R", -1.0)]:
            bones += [
                # Twin blood-scythe arms
                (f"Arm_Shoulder_{side}", "Chest",                  (0.22*s,-0.16, 1.10), (0.40*s,-0.24, 0.98), True, f"arm_{side}"),
                (f"Arm_Elbow_{side}",    f"Arm_Shoulder_{side}",   (0.40*s,-0.24, 0.98), (0.46*s,-0.46, 0.80), True, f"arm_{side}"),
                (f"Scythe_{side}",       f"Arm_Elbow_{side}",      (0.46*s,-0.46, 0.80), (0.45*s,-0.58, 0.36), True, f"arm_{side}"),
            ]
            for ltag, hy, ky, fy in leg_rows:
                bones += [
                    (f"{ltag}_Hip_{side}",  "Pelvis",               (0.20*s, hy, 0.62), (0.46*s, ky, 0.50), True, f"{ltag}_{side}"),
                    (f"{ltag}_Shin_{side}", f"{ltag}_Hip_{side}",   (0.46*s, ky, 0.50), (0.46*s, fy, 0.16), True, f"{ltag}_{side}"),
                    (f"{ltag}_Foot_{side}", f"{ltag}_Shin_{side}",  (0.46*s, fy, 0.16), (0.44*s, fy, 0.02), True, f"{ltag}_{side}"),
                ]
        return bones

    if species_id == "mb_cao_basalto_magma":
        # Hexapod volcanic basalt hellhound (6 legs! + spine + head/jaw + 3-segment club tail)
        bones = [
            ("Root",    None,     (0.0,  0.00, 0.00), (0.0,  0.00, 0.20), False, "root"),
            ("Pelvis",  "Root",   (0.0,  0.34, 0.56), (0.0,  0.10, 0.64), True,  "core"),
            ("Spine1",  "Pelvis", (0.0,  0.10, 0.64), (0.0, -0.14, 0.72), True,  "core"),
            ("Spine2",  "Spine1", (0.0, -0.14, 0.72), (0.0, -0.38, 0.78), True,  "core"),
            ("Chest",   "Spine2", (0.0, -0.38, 0.78), (0.0, -0.56, 0.78), True,  "core"),
            ("Neck",    "Chest",  (0.0, -0.56, 0.78), (0.0, -0.68, 0.78), True,  "head"),
            ("Head",    "Neck",   (0.0, -0.68, 0.78), (0.0, -0.94, 0.76), True,  "head"),
            ("Jaw",     "Head",   (0.0, -0.66, 0.64), (0.0, -0.92, 0.58), True,  "jaw"),
            ("Tail1",   "Pelvis", (0.0,  0.48, 0.52), (0.0,  0.66, 0.42), True,  "tail"),
            ("Tail2",   "Tail1",  (0.0,  0.66, 0.42), (0.0,  0.82, 0.30), True,  "tail"),
            ("Tail3",   "Tail2",  (0.0,  0.82, 0.30), (0.0,  0.94, 0.22), True,  "tail"),
        ]
        leg_rows = [
            ("Leg1", "Chest",  -0.44, -0.46),
            ("Leg2", "Spine1", -0.14, -0.14),
            ("Leg3", "Pelvis",  0.32,  0.36),
        ]
        for side, s in [("L", 1.0), ("R", -1.0)]:
            for ltag, parent, hy, fy in leg_rows:
                bones += [
                    (f"{ltag}_Upper_{side}", parent,                 (0.20*s, hy, 0.56), (0.26*s, hy, 0.32), True, f"{ltag}_{side}"),
                    (f"{ltag}_Lower_{side}", f"{ltag}_Upper_{side}", (0.26*s, hy, 0.32), (0.24*s, fy, 0.12), True, f"{ltag}_{side}"),
                    (f"{ltag}_Paw_{side}",   f"{ltag}_Lower_{side}", (0.24*s, fy, 0.12), (0.24*s, fy - 0.10, 0.02), True, f"{ltag}_{side}"),
                ]
        return bones

    raise ValueError(f"Unknown species: {species_id}")


# ---------------------------------------------------------------------------
# Anatomical Zone Compatibility + Vectorized Laplacian Skinning
# ---------------------------------------------------------------------------
def point_to_segments_dist(pts, seg_a, seg_b):
    ab = seg_b - seg_a
    ab_len2 = np.maximum(1e-8, np.sum(ab * ab, axis=1))
    diff = pts[:, None, :] - seg_a[None, :, :]
    t = np.sum(diff * ab[None, :, :], axis=2) / ab_len2[None, :]
    t = np.clip(t, 0.0, 1.0)
    proj = seg_a[None, :, :] + t[:, :, None] * ab[None, :, :]
    return np.linalg.norm(pts[:, None, :] - proj, axis=2)


def compute_zone_compatibility(species_id, pts, bone_zones):
    N, B = len(pts), len(bone_zones)
    compat = np.ones((N, B), dtype=np.float32)
    x, y, z = pts[:, 0], pts[:, 1], pts[:, 2]

    for j, zt in enumerate(bone_zones):
        if zt.endswith("_L"):
            compat[x < -0.02, j] = 0.02
        elif zt.endswith("_R"):
            compat[x > 0.02, j] = 0.02

        if species_id == "mb_devorador_fauces":
            if zt.startswith("maw_"):
                compat[z < 1.38, j] = 0.03
                if zt == "maw_front": compat[y > -0.26, j] = 0.12
                elif zt == "maw_back": compat[y < -0.28, j] = 0.12
                elif zt == "maw_L": compat[x < 0.02, j] = 0.08
                elif zt == "maw_R": compat[x > -0.02, j] = 0.08
            elif zt.startswith("arm_"):
                compat[(np.abs(x) < 0.24) | (z > 1.48), j] = 0.04
            elif zt.startswith("leg_"):
                compat[(z > 0.80) | (y < -0.02), j] = 0.03
            elif zt == "core":
                compat[(z < 0.62) | (z > 1.54) | (np.abs(x) > 0.34), j] = 0.10

        elif species_id == "mb_cerbero_ossario":
            if zt.startswith("head_") or zt.startswith("jaw_"):
                compat[(z < 0.98) | (y > -0.25), j] = 0.02
                if zt.startswith("jaw_"): compat[z > 1.32, j] = 0.08
                elif zt.startswith("head_"): compat[z < 1.18, j] = 0.12
            elif zt.startswith("fleg_"):
                compat[(z > 1.18) | (y > 0.05) | (np.abs(x) < 0.28), j] = 0.03
            elif zt.startswith("bleg_"):
                compat[(z > 0.86) | (y < 0.16), j] = 0.02
            elif zt == "core":
                compat[(z < 0.58) | (y < -0.45) | (np.abs(x) > 0.34), j] = 0.10

        elif species_id == "mb_escorpiao_carmesim":
            if zt == "tail" or zt == "stinger":
                compat[(y < 0.12) | (z < 0.62), j] = 0.02
                if zt == "stinger": compat[z < 1.48, j] = 0.05
            elif zt.startswith("arm_"):
                compat[(z < 0.30) | (z > 1.24) | (y > -0.08) | (np.abs(x) < 0.22), j] = 0.02
            elif zt.startswith("Leg1_"):
                compat[(z > 0.66) | (y > -0.18), j] = 0.03
            elif zt.startswith("Leg2_"):
                compat[(z > 0.66) | (y < -0.28) | (y > 0.26), j] = 0.03
            elif zt.startswith("Leg3_"):
                compat[(z > 0.66) | (y < 0.16), j] = 0.03
            elif zt == "head" or zt == "jaw":
                compat[(z < 1.06) | (y > -0.06), j] = 0.02
            elif zt == "torso":
                compat[(z < 0.68) | (z > 1.22) | (np.abs(x) > 0.26) | (y > 0.18), j] = 0.08

        elif species_id == "mb_cao_basalto_magma":
            if zt == "tail":
                compat[(y < 0.38) | (z > 0.66), j] = 0.02
            elif zt == "head" or zt == "jaw":
                compat[(y > -0.52), j] = 0.02
                if zt == "jaw": compat[z > 0.72, j] = 0.08
            elif zt.startswith("Leg1_"):
                compat[(z > 0.60) | (y > -0.26), j] = 0.02
            elif zt.startswith("Leg2_"):
                compat[(z > 0.60) | (y < -0.34) | (y > 0.10), j] = 0.02
            elif zt.startswith("Leg3_"):
                compat[(z > 0.60) | (y < 0.10), j] = 0.02
            elif zt == "core":
                compat[(z < 0.34) | (y < -0.62) | (y > 0.56), j] = 0.08

    return compat


def build_armature(species_id):
    spec = get_skeleton_spec(species_id)
    arm_data = bpy.data.armatures.new(f"{species_id}_ArmatureData")
    arm_obj = bpy.data.objects.new(f"{species_id}_Armature", arm_data)
    bpy.context.collection.objects.link(arm_obj)
    bpy.context.view_layer.objects.active = arm_obj
    bpy.ops.object.mode_set(mode="EDIT")
    eb_map = {}
    for name, parent, head, tail, use_deform, _ in spec:
        eb = arm_data.edit_bones.new(name)
        eb.head = Vector(head)
        eb.tail = Vector(tail)
        eb.use_deform = use_deform
        if parent and parent in eb_map:
            eb.parent = eb_map[parent]
        eb_map[name] = eb
    bpy.ops.object.mode_set(mode="OBJECT")
    for pb in arm_obj.pose.bones:
        pb.rotation_mode = "XYZ"
    return arm_obj, spec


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
    sharpness = 0.055 if species_id in ("mb_devorador_fauces", "mb_cerbero_ossario") else 0.042
    min_d = np.min(eff_d, axis=1, keepdims=True)
    sigma = np.maximum(sharpness, min_d * 0.48)
    logits = np.clip(-((eff_d - min_d) / sigma) ** 2, -40.0, 0.0)
    W = np.exp(logits)
    W /= np.maximum(1e-12, W.sum(axis=1, keepdims=True))

    # 3-pass vectorized Laplacian smoothing
    adj = [[] for _ in range(n_v)]
    for e in mesh_obj.data.edges:
        a, b = e.vertices[0], e.vertices[1]
        adj[a].append(b); adj[b].append(a)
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

    top_idx = np.argpartition(W, -4, axis=1)[:, -4:]
    top_vals = np.maximum(np.take_along_axis(W, top_idx, axis=1), 0.0)
    s_top = top_vals.sum(axis=1, keepdims=True)
    zero_rows = (s_top[:, 0] < 1e-8)
    if zero_rows.any():
        nearest = np.argmin(dists[zero_rows], axis=1)
        top_idx[zero_rows, 0] = nearest
        top_vals[zero_rows, 0] = 1.0
        s_top[zero_rows, 0] = 1.0
    top_vals /= s_top

    vgs = [mesh_obj.vertex_groups.new(name=bn) for bn in bone_names]
    for vi in range(n_v):
        for k in range(4):
            w = float(top_vals[vi, k])
            if w > 1e-4:
                vgs[int(top_idx[vi, k])].add([vi], w, "REPLACE")

    n_unweighted = sum(1 for v in mesh_obj.data.vertices if len(v.groups) == 0)
    return n_v, n_unweighted


# ---------------------------------------------------------------------------
# Procedural 8-Clip Animation Helpers (distinct silhouette per Mini-Boss!)
# ---------------------------------------------------------------------------
def reset_all_pose(pb_map):
    for pb in pb_map.values():
        pb.location = (0.0, 0.0, 0.0)
        pb.rotation_euler = (0.0, 0.0, 0.0)
        pb.scale = (1.0, 1.0, 1.0)


def keyframe_all_bones(pb_map, frame):
    for pb in pb_map.values():
        pb.keyframe_insert(data_path="location", frame=frame)
        pb.keyframe_insert(data_path="rotation_euler", frame=frame)
        pb.keyframe_insert(data_path="scale", frame=frame)


def make_linear_action(act):
    for fc in act.fcurves:
        for kp in fc.keyframe_points:
            kp.interpolation = "LINEAR"


def s_env(u, t0, t1, t2, t3):
    """Smooth trapezoidal envelope [0->1->1->0]."""
    if u <= t0 or u >= t3: return 0.0
    if u < t1:
        k = (u - t0) / max(1e-6, t1 - t0)
        return k * k * (3.0 - 2.0 * k)
    if u <= t2: return 1.0
    k = (t3 - u) / max(1e-6, t3 - t2)
    return k * k * (3.0 - 2.0 * k)


def set_rot(pb_map, name, rx=0.0, ry=0.0, rz=0.0):
    pb = pb_map.get(name)
    if pb:
        pb.rotation_euler = (math.radians(rx), math.radians(ry), math.radians(rz))


def set_loc(pb_map, name, lx=0.0, ly=0.0, lz=0.0):
    pb = pb_map.get(name)
    if pb:
        pb.location = (lx, ly, lz)


def apply_pose(species_id, clip_name, u, pb_map):
    reset_all_pose(pb_map)
    twopi = math.pi * 2.0
    s1 = math.sin(twopi * u)
    c1 = math.cos(twopi * u)
    s2 = math.sin(twopi * 2.0 * u)

    # Common envelopes
    spawn_e = max(0.0, 1.0 - (u / 0.72) ** 1.6) if u < 0.72 else 0.0
    spawn_roar = s_env(u, 0.35, 0.52, 0.76, 0.98)
    death_fall = min(1.0, (u / 0.76) ** 1.8)
    death_flinch = s_env(u, 0.0, 0.14, 0.24, 0.42)
    atk_wind = s_env(u, 0.0, 0.28, 0.38, 0.52)
    atk_hit = s_env(u, 0.36, 0.50, 0.62, 0.98)
    def_e = s_env(u, 0.0, 0.18, 0.76, 1.0)
    cast_e = s_env(u, 0.0, 0.24, 0.76, 1.0)
    skill_wind = s_env(u, 0.0, 0.30, 0.40, 0.54)
    skill_slam = s_env(u, 0.40, 0.56, 0.72, 1.0)

    if species_id == "mb_devorador_fauces":
        if clip_name == "Idle":
            set_loc(pb_map, "Pelvis", 0, 0, 0.03 * s1)
            set_rot(pb_map, "Spine1", 4 * s1, 0, 2 * c1)
            set_rot(pb_map, "Chest", 5 * s1, 0, -2 * c1)
            jaw = 6 + 10 * (0.5 + 0.5 * s1)
            set_rot(pb_map, "Maw_Jaw_Front", jaw, 0, 0)
            set_rot(pb_map, "Maw_Jaw_Back", -jaw * 0.85, 0, 0)
            set_rot(pb_map, "Maw_Jaw_L", 0, -jaw * 0.8, 0)
            set_rot(pb_map, "Maw_Jaw_R", 0, jaw * 0.8, 0)
            set_rot(pb_map, "UpperArm_L", 5 * s1, 0, 4 * s1)
            set_rot(pb_map, "UpperArm_R", -4 * s1, 0, -4 * s1)
        elif clip_name == "Walk":
            set_loc(pb_map, "Pelvis", 0.03 * s1, 0, 0.05 * abs(s1))
            set_rot(pb_map, "Spine1", 8, 5 * s1, 4 * s1)
            set_rot(pb_map, "UpperArm_L", 28 * s1, 0, 6)
            set_rot(pb_map, "ForeArm_L", -14 + 12 * c1, 0, 0)
            set_rot(pb_map, "UpperArm_R", -28 * s1, 0, -6)
            set_rot(pb_map, "ForeArm_R", -14 - 12 * c1, 0, 0)
            set_rot(pb_map, "Hip_L", -24 * s1, 0, 0)
            set_rot(pb_map, "Shin_L", max(0.0, 22 * c1), 0, 0)
            set_rot(pb_map, "Hip_R", 24 * s1, 0, 0)
            set_rot(pb_map, "Shin_R", max(0.0, -22 * c1), 0, 0)
            jaw = 10 + 6 * s2
            set_rot(pb_map, "Maw_Jaw_Front", jaw, 0, 0)
            set_rot(pb_map, "Maw_Jaw_Back", -jaw * 0.7, 0, 0)
        elif clip_name == "Spawn":
            set_loc(pb_map, "Pelvis", 0, 0, -0.52 * spawn_e + 0.06 * spawn_roar)
            set_rot(pb_map, "Chest", -24 * spawn_e + 22 * spawn_roar, 0, 0)
            open_j = 36 * spawn_roar
            set_rot(pb_map, "Maw_Jaw_Front", open_j, 0, 0)
            set_rot(pb_map, "Maw_Jaw_Back", -open_j, 0, 0)
            set_rot(pb_map, "Maw_Jaw_L", 0, -open_j, 0)
            set_rot(pb_map, "Maw_Jaw_R", 0, open_j, 0)
            set_rot(pb_map, "UpperArm_L", -55 * spawn_roar, 0, -25 * spawn_roar)
            set_rot(pb_map, "UpperArm_R", -55 * spawn_roar, 0, 25 * spawn_roar)
        elif clip_name == "Attack":
            set_rot(pb_map, "Spine1", -16 * atk_wind + 28 * atk_hit, 0, 12 * atk_wind - 16 * atk_hit)
            set_rot(pb_map, "UpperArm_R", -82 * atk_wind + 55 * atk_hit, 0, -18 * atk_wind)
            set_rot(pb_map, "ForeArm_R", -32 * atk_wind + 22 * atk_hit, 0, 0)
            set_rot(pb_map, "UpperArm_L", 16 * atk_wind - 24 * atk_hit, 0, 10 * atk_hit)
            set_rot(pb_map, "Maw_Jaw_Front", 24 * atk_hit, 0, 0)
            set_rot(pb_map, "Maw_Jaw_Back", -20 * atk_hit, 0, 0)
        elif clip_name == "Defend":
            set_loc(pb_map, "Pelvis", 0, 0.08 * def_e, -0.14 * def_e)
            set_rot(pb_map, "Chest", 18 * def_e, 0, 0)
            set_rot(pb_map, "UpperArm_L", -52 * def_e, 28 * def_e, 18 * def_e)
            set_rot(pb_map, "ForeArm_L", -58 * def_e, 0, -28 * def_e)
            set_rot(pb_map, "UpperArm_R", -52 * def_e, -28 * def_e, -18 * def_e)
            set_rot(pb_map, "ForeArm_R", -58 * def_e, 0, 28 * def_e)
        elif clip_name == "CastMagic":
            set_loc(pb_map, "Pelvis", 0, 0, 0.06 * cast_e)
            set_rot(pb_map, "Maw_Base", -24 * cast_e, 10 * s2 * cast_e, 0)
            open_j = (28 + 10 * s2) * cast_e
            set_rot(pb_map, "Maw_Jaw_Front", open_j, 0, 0)
            set_rot(pb_map, "Maw_Jaw_Back", -open_j, 0, 0)
            set_rot(pb_map, "Maw_Jaw_L", 0, -open_j, 0)
            set_rot(pb_map, "Maw_Jaw_R", 0, open_j, 0)
            set_rot(pb_map, "UpperArm_L", -48 * cast_e, 0, -28 * cast_e)
            set_rot(pb_map, "UpperArm_R", -48 * cast_e, 0, 28 * cast_e)
        elif clip_name == "Skill":
            set_loc(pb_map, "Pelvis", 0, -0.08 * skill_slam, 0.22 * skill_wind - 0.30 * skill_slam)
            set_rot(pb_map, "Chest", -26 * skill_wind + 42 * skill_slam, 0, 0)
            set_rot(pb_map, "UpperArm_L", -105 * skill_wind + 72 * skill_slam, 0, -22 * skill_wind)
            set_rot(pb_map, "UpperArm_R", -105 * skill_wind + 72 * skill_slam, 0, 22 * skill_wind)
            open_j = 38 * skill_wind + 42 * skill_slam
            set_rot(pb_map, "Maw_Jaw_Front", open_j, 0, 0)
            set_rot(pb_map, "Maw_Jaw_Back", -open_j, 0, 0)
            set_rot(pb_map, "Maw_Jaw_L", 0, -open_j, 0)
            set_rot(pb_map, "Maw_Jaw_R", 0, open_j, 0)
        elif clip_name == "Death":
            set_loc(pb_map, "Pelvis", 0, 0.16 * death_fall, -0.62 * death_fall)
            set_rot(pb_map, "Pelvis", 78 * death_fall - 18 * death_flinch, 0, 12 * death_fall)
            set_rot(pb_map, "UpperArm_L", -35 * death_fall, 0, -38 * death_fall)
            set_rot(pb_map, "UpperArm_R", -25 * death_fall, 0, 42 * death_fall)
            set_rot(pb_map, "Maw_Jaw_Front", 32 * death_fall, 0, 0)
            set_rot(pb_map, "Maw_Jaw_Back", -28 * death_fall, 0, 0)

    elif species_id == "mb_cerbero_ossario":
        if clip_name == "Idle":
            set_loc(pb_map, "Pelvis", 0, 0, 0.025 * s1)
            set_rot(pb_map, "Spine1", 3 * s1, 0, 0)
            set_rot(pb_map, "Head_L", 6 * s1, 0, 8 * c1)
            set_rot(pb_map, "Head_R", -5 * s1, 0, -8 * c1)
            set_rot(pb_map, "Jaw_L", 8 + 10 * (0.5 + 0.5 * s1), 0, 0)
            set_rot(pb_map, "Jaw_R", 8 + 10 * (0.5 - 0.5 * s1), 0, 0)
        elif clip_name == "Walk":
            set_loc(pb_map, "Pelvis", 0, 0, 0.045 * abs(s1))
            set_rot(pb_map, "Spine1", 4 * s2, 6 * s1, 4 * s1)
            set_rot(pb_map, "UpperArm_L", 28 * s1, 0, 0)
            set_rot(pb_map, "Hip_R", 26 * s1, 0, 0)
            set_rot(pb_map, "UpperArm_R", -28 * s1, 0, 0)
            set_rot(pb_map, "Hip_L", -26 * s1, 0, 0)
            set_rot(pb_map, "Shin_L", max(0.0, 20 * c1), 0, 0)
            set_rot(pb_map, "Shin_R", max(0.0, -20 * c1), 0, 0)
            set_rot(pb_map, "Head_L", 8 * s1, 0, 6 * c1)
            set_rot(pb_map, "Head_R", -8 * s1, 0, -6 * c1)
        elif clip_name == "Spawn":
            set_loc(pb_map, "Pelvis", 0, 0, -0.46 * spawn_e + 0.08 * spawn_roar)
            set_rot(pb_map, "Head_L", -26 * spawn_roar, 0, 14 * spawn_roar)
            set_rot(pb_map, "Head_R", -26 * spawn_roar, 0, -14 * spawn_roar)
            set_rot(pb_map, "Jaw_L", 34 * spawn_roar, 0, 0)
            set_rot(pb_map, "Jaw_R", 34 * spawn_roar, 0, 0)
        elif clip_name == "Attack":
            set_rot(pb_map, "Spine1", -14 * atk_wind + 22 * atk_hit, 0, 0)
            set_rot(pb_map, "Head_L", -22 * atk_wind + 30 * atk_hit, 0, -10 * atk_hit)
            set_rot(pb_map, "Head_R", -16 * atk_wind + 24 * atk_hit, 0, 10 * atk_hit)
            set_rot(pb_map, "Jaw_L", 38 * atk_wind + 8 * atk_hit, 0, 0)
            set_rot(pb_map, "Jaw_R", 34 * atk_wind + 8 * atk_hit, 0, 0)
            set_rot(pb_map, "UpperArm_L", -56 * atk_wind + 42 * atk_hit, 0, 0)
            set_rot(pb_map, "UpperArm_R", -42 * atk_wind + 30 * atk_hit, 0, 0)
        elif clip_name == "Defend":
            set_loc(pb_map, "Pelvis", 0, 0.08 * def_e, -0.14 * def_e)
            set_rot(pb_map, "UpperArm_L", -38 * def_e, 24 * def_e, 14 * def_e)
            set_rot(pb_map, "UpperArm_R", -38 * def_e, -24 * def_e, -14 * def_e)
            set_rot(pb_map, "Head_L", 16 * def_e, 0, 12 * def_e)
            set_rot(pb_map, "Head_R", 16 * def_e, 0, -12 * def_e)
        elif clip_name == "CastMagic":
            set_rot(pb_map, "Chest", -18 * cast_e, 0, 0)
            set_rot(pb_map, "Head_L", -32 * cast_e, 0, 16 * cast_e)
            set_rot(pb_map, "Head_R", -32 * cast_e, 0, -16 * cast_e)
            set_rot(pb_map, "Jaw_L", (30 + 10 * s2) * cast_e, 0, 0)
            set_rot(pb_map, "Jaw_R", (30 + 10 * s2) * cast_e, 0, 0)
        elif clip_name == "Skill":
            set_loc(pb_map, "Pelvis", 0, -0.06 * skill_slam, 0.18 * skill_wind - 0.22 * skill_slam)
            set_rot(pb_map, "Chest", -28 * skill_wind + 36 * skill_slam, 0, 0)
            set_rot(pb_map, "Head_L", -34 * skill_wind + 28 * skill_slam, 0, 22 * skill_wind)
            set_rot(pb_map, "Head_R", -34 * skill_wind + 28 * skill_slam, 0, -22 * skill_wind)
            set_rot(pb_map, "Jaw_L", 40 * skill_wind + 32 * skill_slam, 0, 0)
            set_rot(pb_map, "Jaw_R", 40 * skill_wind + 32 * skill_slam, 0, 0)
            set_rot(pb_map, "UpperArm_L", -78 * skill_wind + 48 * skill_slam, 0, 0)
            set_rot(pb_map, "UpperArm_R", -78 * skill_wind + 48 * skill_slam, 0, 0)
        elif clip_name == "Death":
            set_loc(pb_map, "Pelvis", 0, -0.18 * death_fall, -0.26 * death_fall)
            set_rot(pb_map, "Pelvis", 16 * death_fall, 62 * death_fall, 6 * death_fall)
            set_rot(pb_map, "Head_L", 24 * death_fall, 0, 20 * death_fall)
            set_rot(pb_map, "Head_R", 28 * death_fall, 0, -16 * death_fall)
            set_rot(pb_map, "Jaw_L", 30 * death_fall, 0, 0)
            set_rot(pb_map, "Jaw_R", 24 * death_fall, 0, 0)

    elif species_id == "mb_escorpiao_carmesim":
        if clip_name == "Idle":
            set_loc(pb_map, "Pelvis", 0, 0, 0.02 * s1)
            set_rot(pb_map, "Spine1", 4 * s1, 0, 0)
            set_rot(pb_map, "Arm_Elbow_L", -8 + 8 * s1, 0, 0)
            set_rot(pb_map, "Arm_Elbow_R", -8 - 8 * s1, 0, 0)
            set_rot(pb_map, "Tail1", 6 * s1, 0, 0)
            set_rot(pb_map, "Tail2", 8 * s1, 0, 0)
            set_rot(pb_map, "Tail3", 10 * c1, 0, 0)
            set_rot(pb_map, "Stinger", 12 * s1, 0, 0)
        elif clip_name == "Walk":
            set_loc(pb_map, "Pelvis", 0, 0, 0.03 * abs(s2))
            # Alternating hexapod tripod gait!
            for tag, ph in [("Leg1_L", 0), ("Leg2_R", 0), ("Leg3_L", 0), ("Leg1_R", math.pi), ("Leg2_L", math.pi), ("Leg3_R", math.pi)]:
                sw = math.sin(twopi * u + ph)
                lift = max(0.0, math.cos(twopi * u + ph))
                set_rot(pb_map, f"{tag.split('_')[0]}_Hip_{tag.split('_')[1]}", 18 * sw, 0, 12 * lift)
            set_rot(pb_map, "Tail1", 6 * s1, 0, 6 * c1)
            set_rot(pb_map, "Tail3", 8 * s1, 0, -8 * c1)
            set_rot(pb_map, "Arm_Shoulder_L", 12 * s1, 0, 0)
            set_rot(pb_map, "Arm_Shoulder_R", -12 * s1, 0, 0)
        elif clip_name == "Spawn":
            set_loc(pb_map, "Pelvis", 0, 0, -0.45 * spawn_e + 0.06 * spawn_roar)
            set_rot(pb_map, "Arm_Shoulder_L", -46 * spawn_roar, 0, -28 * spawn_roar)
            set_rot(pb_map, "Arm_Shoulder_R", -46 * spawn_roar, 0, 28 * spawn_roar)
            set_rot(pb_map, "Tail1", -20 * spawn_roar, 0, 0)
            set_rot(pb_map, "Tail2", -20 * spawn_roar, 0, 0)
            set_rot(pb_map, "Stinger", -35 * spawn_roar, 0, 0)
        elif clip_name == "Attack":
            set_rot(pb_map, "Spine1", -12 * atk_wind + 24 * atk_hit, 0, 16 * atk_wind - 22 * atk_hit)
            set_rot(pb_map, "Arm_Shoulder_L", -68 * atk_wind + 52 * atk_hit, 0, -26 * atk_wind)
            set_rot(pb_map, "Scythe_L", -30 * atk_wind + 40 * atk_hit, 0, 0)
            set_rot(pb_map, "Arm_Shoulder_R", -52 * atk_wind + 40 * atk_hit, 0, 26 * atk_wind)
            set_rot(pb_map, "Tail2", -24 * atk_wind + 32 * atk_hit, 0, 0)
        elif clip_name == "Defend":
            set_loc(pb_map, "Pelvis", 0, 0.06 * def_e, -0.10 * def_e)
            set_rot(pb_map, "Arm_Shoulder_L", -42 * def_e, 34 * def_e, 24 * def_e)
            set_rot(pb_map, "Arm_Shoulder_R", -42 * def_e, -34 * def_e, -24 * def_e)
            set_rot(pb_map, "Tail1", -14 * def_e, 0, 0)
            set_rot(pb_map, "Tail3", -18 * def_e, 0, 0)
        elif clip_name == "CastMagic":
            set_rot(pb_map, "Tail1", -28 * cast_e, 0, 0)
            set_rot(pb_map, "Tail2", -30 * cast_e, 0, 0)
            set_rot(pb_map, "Tail3", -26 * cast_e, 0, 0)
            set_rot(pb_map, "Stinger", -45 * cast_e + 12 * s2 * cast_e, 0, 0)
            set_rot(pb_map, "Arm_Shoulder_L", -34 * cast_e, 0, -32 * cast_e)
            set_rot(pb_map, "Arm_Shoulder_R", -34 * cast_e, 0, 32 * cast_e)
        elif clip_name == "Skill":
            set_loc(pb_map, "Pelvis", 0, -0.05 * skill_slam, 0.14 * skill_wind - 0.18 * skill_slam)
            set_rot(pb_map, "Arm_Shoulder_L", -95 * skill_wind + 64 * skill_slam, 0, -30 * skill_wind)
            set_rot(pb_map, "Arm_Shoulder_R", -95 * skill_wind + 64 * skill_slam, 0, 30 * skill_wind)
            set_rot(pb_map, "Tail1", -32 * skill_wind + 36 * skill_slam, 0, 0)
            set_rot(pb_map, "Tail2", -34 * skill_wind + 42 * skill_slam, 0, 0)
            set_rot(pb_map, "Tail3", -28 * skill_wind + 36 * skill_slam, 0, 0)
            set_rot(pb_map, "Stinger", -40 * skill_wind + 55 * skill_slam, 0, 0)
        elif clip_name == "Death":
            set_loc(pb_map, "Pelvis", 0, 0.10 * death_fall, -0.44 * death_fall)
            set_rot(pb_map, "Pelvis", -12 * death_fall, 62 * death_fall, 0)
            set_rot(pb_map, "Tail1", 32 * death_fall, 0, 18 * death_fall)
            set_rot(pb_map, "Tail2", 34 * death_fall, 0, 12 * death_fall)
            set_rot(pb_map, "Arm_Shoulder_L", 28 * death_fall, 0, -36 * death_fall)
            set_rot(pb_map, "Arm_Shoulder_R", 28 * death_fall, 0, 36 * death_fall)

    elif species_id == "mb_cao_basalto_magma":
        if clip_name == "Idle":
            set_loc(pb_map, "Pelvis", 0, 0, 0.02 * s1)
            set_rot(pb_map, "Spine2", 3 * s1, 0, 0)
            set_rot(pb_map, "Head", 5 * s1, 0, 6 * c1)
            set_rot(pb_map, "Jaw", 8 + 10 * (0.5 + 0.5 * s1), 0, 0)
            set_rot(pb_map, "Tail1", 0, 0, 16 * s1)
            set_rot(pb_map, "Tail2", 0, 0, 18 * c1)
            set_rot(pb_map, "Tail3", 0, 0, 16 * s1)
        elif clip_name == "Walk":
            set_loc(pb_map, "Pelvis", 0, 0, 0.03 * abs(s2))
            for tag, ph in [("Leg1_L", 0), ("Leg2_R", 0), ("Leg3_L", 0), ("Leg1_R", math.pi), ("Leg2_L", math.pi), ("Leg3_R", math.pi)]:
                sw = math.sin(twopi * u + ph)
                ltag, side = tag.split("_")
                set_rot(pb_map, f"{ltag}_Upper_{side}", 24 * sw, 0, 0)
                set_rot(pb_map, f"{ltag}_Lower_{side}", max(0.0, 22 * math.cos(twopi * u + ph)), 0, 0)
            set_rot(pb_map, "Tail1", 0, 0, 12 * s1)
            set_rot(pb_map, "Head", 4 * s2, 0, 0)
        elif clip_name == "Spawn":
            set_loc(pb_map, "Pelvis", 0, 0, -0.34 * spawn_e + 0.05 * spawn_roar)
            set_rot(pb_map, "Head", -22 * spawn_roar, 0, 0)
            set_rot(pb_map, "Jaw", 34 * spawn_roar, 0, 0)
            set_rot(pb_map, "Tail1", -24 * spawn_roar, 0, 0)
        elif clip_name == "Attack":
            set_loc(pb_map, "Pelvis", 0, -0.10 * atk_hit, 0.08 * atk_wind)
            set_rot(pb_map, "Head", -22 * atk_wind + 26 * atk_hit, 0, 0)
            set_rot(pb_map, "Jaw", 40 * atk_wind + 10 * atk_hit, 0, 0)
            set_rot(pb_map, "Leg1_Upper_L", -42 * atk_wind + 34 * atk_hit, 0, 0)
            set_rot(pb_map, "Leg1_Upper_R", -42 * atk_wind + 34 * atk_hit, 0, 0)
            set_rot(pb_map, "Tail1", -18 * atk_wind + 22 * atk_hit, 0, 0)
        elif clip_name == "Defend":
            set_loc(pb_map, "Pelvis", 0, 0.04 * def_e, -0.12 * def_e)
            set_rot(pb_map, "Spine1", 10 * def_e, 0, 0)
            set_rot(pb_map, "Head", 18 * def_e, 0, 0)
            set_rot(pb_map, "Leg1_Upper_L", 22 * def_e, 0, -14 * def_e)
            set_rot(pb_map, "Leg1_Upper_R", 22 * def_e, 0, 14 * def_e)
        elif clip_name == "CastMagic":
            set_rot(pb_map, "Chest", -16 * cast_e, 0, 0)
            set_rot(pb_map, "Head", -24 * cast_e, 0, 8 * s2 * cast_e)
            set_rot(pb_map, "Jaw", (32 + 10 * s2) * cast_e, 0, 0)
            set_rot(pb_map, "Tail1", -18 * cast_e, 0, 20 * s2 * cast_e)
        elif clip_name == "Skill":
            set_loc(pb_map, "Pelvis", 0, -0.08 * skill_slam, 0.24 * skill_wind - 0.18 * skill_slam)
            set_rot(pb_map, "Spine1", -24 * skill_wind + 28 * skill_slam, 0, 0)
            set_rot(pb_map, "Head", -22 * skill_wind + 32 * skill_slam, 0, 0)
            set_rot(pb_map, "Jaw", 42 * skill_wind + 36 * skill_slam, 0, 0)
            set_rot(pb_map, "Leg1_Upper_L", -64 * skill_wind + 42 * skill_slam, 0, 0)
            set_rot(pb_map, "Leg1_Upper_R", -64 * skill_wind + 42 * skill_slam, 0, 0)
            set_rot(pb_map, "Tail1", -26 * skill_wind + 20 * skill_slam, 0, 0)
        elif clip_name == "Death":
            set_loc(pb_map, "Pelvis", 0, 0.08 * death_fall, -0.34 * death_fall)
            set_rot(pb_map, "Pelvis", 0, 82 * death_fall, 0)
            set_rot(pb_map, "Head", 22 * death_fall, 0, 18 * death_fall)
            set_rot(pb_map, "Jaw", 34 * death_fall, 0, 0)
            set_rot(pb_map, "Tail1", 12 * death_fall, 0, -24 * death_fall)


def author_all_clips(arm_obj, species_id):
    bpy.context.scene.render.fps = FPS
    arm_obj.animation_data_create()
    pb_map = {pb.name: pb for pb in arm_obj.pose.bones}
    created_actions = []
    seam_report = {}

    for clip_name, first_f, last_f, is_loop in CLIPS:
        act = bpy.data.actions.new(name=clip_name)
        act.use_fake_user = True
        arm_obj.animation_data.action = act
        span = max(1, last_f - first_f)
        f0_snap = None
        for f in range(first_f, last_f + 1):
            u = float(f - first_f) / float(span)
            if is_loop and f == last_f:
                u = 0.0
            apply_pose(species_id, clip_name, u, pb_map)
            keyframe_all_bones(pb_map, f)
            if is_loop and f == first_f:
                f0_snap = {n: (tuple(pb.location), tuple(pb.rotation_euler), tuple(pb.scale)) for n, pb in pb_map.items()}
            elif is_loop and f == last_f:
                md = max(
                    max(
                        max(abs(a - b) for a, b in zip(pb.location, f0_snap[n][0])),
                        max(abs(a - b) for a, b in zip(pb.rotation_euler, f0_snap[n][1])),
                        max(abs(a - b) for a, b in zip(pb.scale, f0_snap[n][2])),
                    )
                    for n, pb in pb_map.items()
                )
                seam_report[clip_name] = md
                assert md <= 1e-5, f"{species_id}/{clip_name}: seam {md} > 1e-5!"
        make_linear_action(act)
        created_actions.append((clip_name, first_f, last_f, is_loop, act))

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
# Export FBX & Round-Trip Verification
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


def verify_fbx_roundtrip(fbx_path, species_id):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=fbx_path, use_anim=True)

    arms = [o for o in bpy.data.objects if o.type == "ARMATURE"]
    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    assert len(arms) == 1 and len(meshes) == 1, f"{species_id}: bad FBX object counts"
    arm, me_obj = arms[0], meshes[0]

    co = np.empty(len(me_obj.data.vertices) * 3, dtype=np.float32)
    me_obj.data.vertices.foreach_get("co", co)
    nans = int(np.isnan(co).sum() + np.isinf(co).sum())
    assert nans == 0, f"{species_id}: {nans} NaNs/Infs!"
    n_unweighted = sum(1 for v in me_obj.data.vertices if len(v.groups) == 0)
    assert n_unweighted == 0, f"{species_id}: {n_unweighted} unweighted verts!"

    take_map = {}
    for act in bpy.data.actions:
        tail = act.name.split("|")[-1]
        for cn, ff, lf, _ in CLIPS:
            if tail == cn or tail.startswith(cn + "."):
                take_map[cn] = act.name
                break
    missing = [c[0] for c in CLIPS if c[0] not in take_map]
    assert not missing, f"{species_id}: missing FBX actions {missing}; got {[a.name for a in bpy.data.actions]}"

    rt_seams = {}
    arm.animation_data_create()
    arm.animation_data.use_nla = False
    pb_map = {pb.name: pb for pb in arm.pose.bones}
    for cn, ff, lf, is_loop in CLIPS:
        if not is_loop: continue
        act = bpy.data.actions[take_map[cn]]
        f0, f1 = int(round(act.frame_range[0])), int(round(act.frame_range[1]))
        arm.animation_data.action = act
        bpy.context.scene.frame_set(f0)
        bpy.context.view_layer.update()
        m0 = {n: np.array(pb.matrix) for n, pb in pb_map.items()}
        bpy.context.scene.frame_set(f1)
        bpy.context.view_layer.update()
        rt_seams[cn] = max(float(np.abs(np.array(pb.matrix) - m0[n]).max()) for n, pb in pb_map.items())

    return {
        "bones": len(arm.data.bones),
        "tris": len(me_obj.data.polygons),
        "verts": len(me_obj.data.vertices),
        "nans": nans,
        "unweighted": n_unweighted,
        "fbx_bytes": os.path.getsize(fbx_path),
        "take_map": take_map,
        "rt_seams": rt_seams,
        "bbox_size": [round(float(x), 3) for x in me_obj.dimensions],
    }


# ---------------------------------------------------------------------------
# HD Transparent Cycles Portrait & 4x7 QA Contact Sheet
# ---------------------------------------------------------------------------
def setup_qa_scene(mesh_obj, arm_obj, species_id, res=320, transparent=False):
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = 20 if transparent else 10
    scene.cycles.use_denoising = False
    scene.render.resolution_x = res
    scene.render.resolution_y = res
    scene.render.resolution_percentage = 100
    scene.render.film_transparent = transparent
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_mode = "RGBA" if transparent else "RGB"
    scene.view_settings.view_transform = "Standard"

    world = bpy.data.worlds.new("QAWorld")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs[0].default_value = (0.045, 0.055, 0.075, 1.0)
        bg.inputs[1].default_value = 0.7

    rim_col = PORTRAIT_RIM_COLORS.get(species_id, (0.7, 0.85, 1.0))

    def add_light(name, loc, energy, color, size=2.4):
        ld = bpy.data.lights.new(name, type="AREA")
        ld.energy = energy
        ld.color = color
        ld.size = size
        lo = bpy.data.objects.new(name, ld)
        lo.location = loc
        lo.rotation_euler = (Vector((0, 0, 1.0)) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()
        bpy.context.collection.objects.link(lo)

    add_light("Key",  (2.4, -2.8, 2.8), 260, (1.0, 0.96, 0.92), 2.4)
    add_light("Fill", (-2.6, -2.0, 1.8), 140, (0.78, 0.86, 1.0), 2.6)
    add_light("Rim",  (-0.2, 2.8, 2.3), 340, rim_col, 2.2)

    bb = [mesh_obj.matrix_world @ Vector(c) for c in mesh_obj.bound_box]
    mn = Vector((min(v.x for v in bb), min(v.y for v in bb), min(v.z for v in bb)))
    mx = Vector((max(v.x for v in bb), max(v.y for v in bb), max(v.z for v in bb)))
    center = (mn + mx) * 0.5
    radius = max(mx.x - mn.x, mx.y - mn.y, mx.z - mn.z) * 0.5

    cam_d = bpy.data.cameras.new("QACam")
    cam_d.lens = 45.0
    cam = bpy.data.objects.new("QACam", cam_d)
    bpy.context.collection.objects.link(cam)
    dist = max(2.2, radius * 3.10)
    scene.camera = cam
    return cam, center, dist, mx, mn


def render_portrait(species_id, arm_obj, mesh_obj):
    os.makedirs(PORTRAITS_OUT, exist_ok=True)
    cam, center, dist, mx, mn = setup_qa_scene(mesh_obj, arm_obj, species_id, res=PORTRAIT_SIZE, transparent=True)
    arm_obj.animation_data.use_nla = False
    arm_obj.animation_data.action = bpy.data.actions["CastMagic"]
    bpy.context.scene.frame_set(22)
    bpy.context.view_layer.update()

    # Frame heroically on upper torso / head / maw / twin skulls with clean breathing margin
    z_focus = mn.z + (mx.z - mn.z) * (0.60 if species_id != "mb_cao_basalto_magma" else 0.54)
    focus = Vector((center.x, center.y - 0.12, z_focus))
    d_port = dist * (0.86 if species_id == "mb_escorpiao_carmesim" else (0.82 if species_id == "mb_cerbero_ossario" else 0.78))
    cam.location = focus + Vector((d_port * 0.34, -d_port * 0.92, d_port * 0.14))
    cam.rotation_euler = (focus - cam.location).normalized().to_track_quat("-Z", "Y").to_euler()

    out_path = os.path.join(PORTRAITS_OUT, f"portrait_{species_id}.png")
    bpy.context.scene.render.filepath = out_path
    bpy.ops.render.render(write_still=True)
    arm_obj.animation_data.action = None
    arm_obj.animation_data.use_nla = True
    print(f"  [PORTRAIT] {out_path}")
    return out_path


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
    Image.alpha_composite(im, ov).convert("RGB").save(img_path)


def render_species_qa_row(species_id, arm_obj, mesh_obj):
    os.makedirs(QA_TILES_DIR, exist_ok=True)
    cam, center, dist, _, _ = setup_qa_scene(mesh_obj, arm_obj, species_id, res=320, transparent=False)
    pb_map = {pb.name: pb for pb in arm_obj.pose.bones}
    arm_obj.animation_data.use_nla = False

    poses = [
        ("Skeleton", None,     0),
        ("Spawn",    "Spawn",  26),
        ("Idle",     "Idle",   22),
        ("Walk",     "Walk",   12),
        ("Attack",   "Attack", 16),
        ("Defend",   "Defend", 16),
        ("Death",    "Death",  48),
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

        if clip_name == "Death":
            cam.location = center + Vector((dist * 0.72, -dist * 0.76, dist * 0.56))
        else:
            cam.location = center + Vector((dist * 0.60, -dist * 0.80, dist * 0.28))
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
    cols = ["Skeleton X-Ray", "Spawn (emerge)", "Idle", "Walk (mid)", "Attack (impact)", "Defend (brace)", "Death (collapsed)"]
    tw, th = 320, 320
    pad_l, pad_t = 236, 52
    W, H = pad_l + len(cols) * tw, pad_t + len(all_rows) * th
    sheet = Image.new("RGB", (W, H), (14, 18, 26))
    draw = ImageDraw.Draw(sheet)
    try:
        font_hdr = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 20)
        font_lbl = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 14)
        font_sub = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf", 12)
    except Exception:
        font_hdr = font_lbl = font_sub = ImageFont.load_default()

    for ci, cname in enumerate(cols):
        draw.text((pad_l + ci * tw + tw // 2, 26), cname, fill=(140, 225, 255), font=font_hdr, anchor="mm")

    for ri, (sid, stats, tile_paths) in enumerate(all_rows):
        y0 = pad_t + ri * th
        draw.rectangle([0, y0, pad_l - 2, y0 + th - 2], fill=(20, 26, 38))
        draw.text((12, y0 + 96), sid, fill=(255, 225, 145), font=font_lbl)
        draw.text((12, y0 + 124), f"Bones: {stats['bones']}", fill=(160, 220, 255), font=font_sub)
        draw.text((12, y0 + 144), f"Tris: {stats['tris']}", fill=(160, 220, 255), font=font_sub)
        draw.text((12, y0 + 164), f"FBX: {stats['fbx_bytes'] / 1e6:.2f} MB", fill=(160, 255, 190), font=font_sub)
        max_s = max(stats["rt_seams"].values())
        draw.text((12, y0 + 184), f"Seam max: {max_s:.6f}", fill=(160, 255, 190), font=font_sub)
        for ci, (_, tp) in enumerate(tile_paths):
            sheet.paste(Image.open(tp).convert("RGB"), (pad_l + ci * tw, y0))
            draw.rectangle([pad_l + ci * tw, y0, pad_l + (ci + 1) * tw - 1, y0 + th - 1], outline=(40, 52, 72))

    os.makedirs(os.path.dirname(QA_OUT), exist_ok=True)
    sheet.save(QA_OUT)
    print(f"[QA] Saved contact sheet -> {QA_OUT} ({W}x{H})")


# ---------------------------------------------------------------------------
# Main Driver
# ---------------------------------------------------------------------------
def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    parser = argparse.ArgumentParser()
    parser.add_argument("--only", type=str, default=None)
    parser.add_argument("--skip-qa", action="store_true")
    parser.add_argument("--skip-portraits", action="store_true")
    args = parser.parse_args(argv)

    os.makedirs(MODELS_OUT, exist_ok=True)
    os.makedirs(TEXTURES_OUT, exist_ok=True)
    os.makedirs(PORTRAITS_OUT, exist_ok=True)

    targets = [s for s in MINIBOSS_LIST if (not args.only or s[0] == args.only)]
    exclude_metas = []
    for sid, _ in targets:
        exclude_metas.append(os.path.join(MODELS_OUT, f"{sid}.fbx.meta"))
        exclude_metas.append(os.path.join(PORTRAITS_OUT, f"portrait_{sid}.png.meta"))
        for suf in ("albedo", "normal", "roughness", "emissive"):
            exclude_metas.append(os.path.join(TEXTURES_OUT, f"tex_{sid}_{suf}.png.meta"))
    used_guids = collect_existing_guids(exclude_metas)

    qa_rows = []
    summary = []
    for sid, folder_id in targets:
        t0 = time.time()
        print(f"\n========== BUILDING {sid} ({folder_id}) ==========")
        mesh_obj = load_clean_mesh(sid, folder_id)
        albedo_p, normal_p, rough_p, em_p = build_textures_for_species(sid, folder_id, mesh_obj)
        wire_pbr_material(mesh_obj, sid, albedo_p, normal_p, rough_p, em_p)

        arm_obj, spec = build_armature(sid)
        n_v, n_bad = skin_mesh_anatomical(mesh_obj, arm_obj, spec, sid)
        print(f"  [SKIN] verts={n_v} bones={len(spec)} bad_unweighted={n_bad}")

        src_seams = author_all_clips(arm_obj, sid)
        print(f"  [ANIM] source loop seams={src_seams}")

        if not args.skip_portraits:
            render_portrait(sid, arm_obj, mesh_obj)
            pg = deterministic_guid(f"portrait:portrait_{sid}.png", used_guids)
            write_sprite_meta(os.path.join(PORTRAITS_OUT, f"portrait_{sid}.png.meta"), pg, max_size=PORTRAIT_SIZE)

        tiles = render_species_qa_row(sid, arm_obj, mesh_obj) if not args.skip_qa else []

        fbx_path = os.path.join(MODELS_OUT, f"{sid}.fbx")
        export_fbx(arm_obj, mesh_obj, fbx_path)
        stats = verify_fbx_roundtrip(fbx_path, sid)
        print(f"  [VERIFY] {json.dumps(stats)}")

        fbx_guid = deterministic_guid(f"model:{sid}.fbx", used_guids)
        write_fbx_meta(fbx_path + ".meta", fbx_guid, sid, stats["take_map"])

        for suf, is_nrm, is_srgb in [
            ("albedo",    False, True),
            ("normal",    True,  False),
            ("roughness", False, False),
            ("emissive",  False, True),
        ]:
            mp = os.path.join(TEXTURES_OUT, f"tex_{sid}_{suf}.png.meta")
            tg = deterministic_guid(f"tex:tex_{sid}_{suf}.png", used_guids)
            write_texture_meta(mp, tg, is_normal=is_nrm, is_srgb=is_srgb)

        print(f"  [DONE] {sid} in {time.time() - t0:.1f}s")
        summary.append((sid, stats))
        if tiles:
            qa_rows.append((sid, stats, tiles))

    if qa_rows:
        assemble_qa_sheet(qa_rows)

    print("\n========== SUMMARY ==========")
    for sid, st in summary:
        print(f"{sid}: bones={st['bones']} tris={st['tris']} verts={st['verts']} "
              f"fbx={st['fbx_bytes']/1e6:.2f}MB seams={st['rt_seams']} nans={st['nans']}")


if __name__ == "__main__":
    main()
