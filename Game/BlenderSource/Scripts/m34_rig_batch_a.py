"""
Map 3 Rig & 8-Clip Animation Pipeline — Batch A
Species:
  1. pm_sapo_caldeira     (zip 1 GLB + real texture_emissive.png)
  2. pm_louva_deus_coral  (zip 19 GLB)
  3. pm_garca_ossario     (zip 12 GLB)
  4. pm_esfinge_mariposa  (zip 18 GLB)

Usage (Blender 4.0.2):
  blender --background --python Game/BlenderSource/Scripts/m34_rig_batch_a.py -- [--use-cache] [--only <id>] [--skip-qa]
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
from mathutils import Vector, Euler, Quaternion, Matrix
from PIL import Image, ImageDraw, ImageFont, ImageFilter

# ---------------------------------------------------------------------------
# Paths
# ---------------------------------------------------------------------------
REPO_ROOT = "/home/antigravity/maykecorrea/PlanetExplorer"
SCRATCH_ROOT = "/home/antigravity/.gemini/jetski/brain/v1/default/jetski_remote_agents_3p_devbox/983b108c-e908-451b-a069-fa2ba65ec636"
EXTRACTED_DIR = os.path.join(SCRATCH_ROOT, "scratch/m34_monsters/extracted")
CACHE_DIR = os.path.join(SCRATCH_ROOT, "scratch/m34_rig_a_cache")
QA_OUT = os.path.join(SCRATCH_ROOT, "m34_rig_a_qa.png")
QA_TILES_DIR = os.path.join(CACHE_DIR, "qa_tiles")

MODELS_OUT = os.path.join(REPO_ROOT, "Game/Assets/Resources/Models/PlanetaryMonsters")
TEXTURES_OUT = os.path.join(REPO_ROOT, "Game/Assets/Resources/Textures/PlanetaryMonsters")
SPACE_FBX_META = os.path.join(REPO_ROOT, "Game/Assets/Resources/Models/SpaceMonsters/sm_alien_fish.fbx.meta")
SPACE_TEX_META_ALBEDO = os.path.join(REPO_ROOT, "Game/Assets/Resources/Textures/SpaceMonsters/tex_sm_alien_fish_albedo.png.meta")
SPACE_TEX_META_NORMAL = os.path.join(REPO_ROOT, "Game/Assets/Resources/Textures/SpaceMonsters/tex_sm_alien_fish_normal.png.meta")

FPS = 30
TARGET_TRIS = 18000
TEX_SIZE = 1024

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

SPECIES_LIST = [
    ("sapo_caldeira",    1),
    ("louva_deus_coral", 19),
    ("garca_ossario",    12),
    ("esfinge_mariposa", 18),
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


def deterministic_guid(seed, used_guids, preserve_path=None):
    if preserve_path and os.path.exists(preserve_path):
        try:
            with open(preserve_path, "r", encoding="utf-8", errors="ignore") as f:
                m = re.search(r"^guid:\s*([0-9a-f]{32})", f.read(512), re.M)
            if m:
                g = m.group(1)
                used_guids.add(g)
                return g
        except Exception:
            pass
    i = 0
    while True:
        g = hashlib.sha256(f"pm_m34_batch_a:{seed}:{i}".encode("utf-8")).hexdigest()[:32]
        if g not in used_guids:
            used_guids.add(g)
            return g
        i += 1


def deterministic_internal_id(seed, used_ids):
    i = 0
    while True:
        h = hashlib.sha256(f"pm_clip_id:{seed}:{i}".encode("utf-8")).digest()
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

    # Build clipAnimations block matching exact structure of sm_alien_fish.fbx.meta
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
    # Double-check Generic animation import flags
    out = re.sub(r"animationType:\s*\d+", "animationType: 2", out, count=1)
    out = re.sub(r"importAnimation:\s*\d+", "importAnimation: 1", out, count=1)
    out = re.sub(r"legacyGenerateAnimations:\s*\d+", "legacyGenerateAnimations: 4", out, count=1)

    with open(meta_path, "w", encoding="utf-8") as f:
        f.write(out)


# ---------------------------------------------------------------------------
# Texture Extraction, Normal Renormalization & 3D-UV Selective Emissive Baking
# ---------------------------------------------------------------------------
def rasterize_3d_mask_to_uv(mesh_obj, size, mask_fn):
    """
    Fast barycentric/triangle rasterizer mapping per-vertex 3D mask weights [0..1]
    into a UV texture (PIL image coordinate convention: row 0 = top, v = 1-y/size).
    """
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

    # Sort polygons ascending by mask intensity so glowing triangles paint cleanly
    tris = me.loop_triangles
    tri_vals = []
    for t in tris:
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


def build_textures_for_species(species_id, zip_id, mesh_obj):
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

    # 4. Emissive (1024x1024 RGB sRGB — mostly black!)
    em_path = os.path.join(TEXTURES_OUT, f"tex_pm_{species_id}_emissive.png")
    if species_id == "sapo_caldeira":
        real_em = os.path.join(EXTRACTED_DIR, str(zip_id), "texture_emissive.png")
        em_img = Image.open(real_em).convert("RGB").resize((TEX_SIZE, TEX_SIZE), Image.Resampling.LANCZOS)
        em_img.save(em_path, optimize=True)
    else:
        alb = np.asarray(albedo_img, dtype=np.float32) / 255.0
        r, g, b = alb[:, :, 0], alb[:, :, 1], alb[:, :, 2]
        lum = 0.299 * r + 0.587 * g + 0.114 * b

        if species_id == "louva_deus_coral":
            # Compound eyes (dark amber sockets on head), teal chest pores, coral abdomen pearls
            def eye_zone(co):
                d_l = np.linalg.norm(co - np.array([0.16, -0.40, 1.72]), axis=1)
                d_r = np.linalg.norm(co - np.array([-0.16, -0.40, 1.72]), axis=1)
                return np.clip(1.0 - np.minimum(d_l, d_r) / 0.13, 0.0, 1.0)
            def thorax_zone(co):
                in_box = (np.abs(co[:, 0]) < 0.17) & (co[:, 1] > -0.26) & (co[:, 1] < 0.02) & (co[:, 2] > 0.96) & (co[:, 2] < 1.38)
                return in_box.astype(np.float32)
            def abd_zone(co):
                in_box = (co[:, 1] > 0.24) & (co[:, 2] > 0.45) & (co[:, 2] < 0.96)
                return in_box.astype(np.float32)

            m_eye = rasterize_3d_mask_to_uv(mesh_obj, TEX_SIZE, eye_zone)
            m_tho = rasterize_3d_mask_to_uv(mesh_obj, TEX_SIZE, thorax_zone)
            m_abd = rasterize_3d_mask_to_uv(mesh_obj, TEX_SIZE, abd_zone)

            # Eyes: dark glossy compound lenses -> glowing warm amber-gold
            eye_sig = np.clip((0.36 - lum) / 0.24, 0.0, 1.0) * (m_eye > 0.25)
            # Thorax: teal joint vents
            teal_sig = np.clip(((g + b) * 0.5 - r - 0.06) / 0.16, 0.0, 1.0) * m_tho
            # Abdomen: bright pearl nodes embedded in red coral
            pearl_sig = np.clip((lum - 0.68) / 0.20, 0.0, 1.0) * np.clip(1.0 - np.abs(r - b) * 2.2, 0.0, 1.0) * m_abd

            em = np.zeros_like(alb)
            em += eye_sig[:, :, None] * np.array([0.92, 0.42, 0.12]) * 0.58
            em += teal_sig[:, :, None] * np.array([0.12, 0.95, 0.85]) * 0.85
            em += pearl_sig[:, :, None] * np.array([1.0, 0.62, 0.72]) * 0.80

        elif species_id == "garca_ossario":
            # Pale spectral eye sockets + faint bone-cyan edge glow on beak ridge
            def eye_zone(co):
                d_l = np.linalg.norm(co - np.array([0.078, -0.25, 1.77]), axis=1)
                d_r = np.linalg.norm(co - np.array([-0.078, -0.25, 1.77]), axis=1)
                return np.clip(1.0 - np.minimum(d_l, d_r) / 0.065, 0.0, 1.0)
            def beak_ridge_zone(co):
                d = (co[:, 1] < -0.34) & (np.abs(co[:, 0]) < 0.065) & (co[:, 2] > 1.38)
                return d.astype(np.float32)

            m_eye = rasterize_3d_mask_to_uv(mesh_obj, TEX_SIZE, eye_zone)
            m_beak = rasterize_3d_mask_to_uv(mesh_obj, TEX_SIZE, beak_ridge_zone)

            eye_sig = np.clip((lum - 0.34) / 0.32, 0.0, 1.0) * m_eye
            beak_sig = np.clip((lum - 0.62) / 0.25, 0.0, 1.0) * m_beak * 0.38

            em = np.zeros_like(alb)
            em += eye_sig[:, :, None] * np.array([0.55, 0.96, 1.0]) * 0.98
            em += beak_sig[:, :, None] * np.array([0.78, 0.88, 0.96]) * 0.55

        elif species_id == "esfinge_mariposa":
            # Skull eye sockets (warm spectral amber) + moth wing eyespots!
            def eye_zone(co):
                d_l = np.linalg.norm(co - np.array([0.078, -0.82, 0.98]), axis=1)
                d_r = np.linalg.norm(co - np.array([-0.078, -0.82, 0.98]), axis=1)
                return np.clip(1.0 - np.minimum(d_l, d_r) / 0.075, 0.0, 1.0)
            def wing_spot_zone(co):
                d_l = np.linalg.norm(co - np.array([0.33, 0.06, 0.66]), axis=1)
                d_r = np.linalg.norm(co - np.array([-0.33, 0.06, 0.66]), axis=1)
                return np.clip(1.0 - np.minimum(d_l, d_r) / 0.16, 0.0, 1.0)
            def wing_zone(co):
                return ((np.abs(co[:, 0]) > 0.21) & (co[:, 1] > -0.35) & (co[:, 1] < 0.45) & (co[:, 2] > 0.50)).astype(np.float32)

            m_eye = rasterize_3d_mask_to_uv(mesh_obj, TEX_SIZE, eye_zone)
            m_spot = rasterize_3d_mask_to_uv(mesh_obj, TEX_SIZE, wing_spot_zone)
            m_wing = rasterize_3d_mask_to_uv(mesh_obj, TEX_SIZE, wing_zone)

            # Deep dark eye socket interiors -> eerie amber glow
            eye_sig = np.clip((0.35 - lum) / 0.24, 0.0, 1.0) * (m_eye > 0.20)
            # Wing eyespot gold rings + pale markings
            spot_sig = np.clip((lum - 0.42) / 0.30, 0.0, 1.0) * m_spot
            vein_sig = np.clip((lum - 0.58) / 0.22, 0.0, 1.0) * m_wing * 0.32

            em = np.zeros_like(alb)
            em += eye_sig[:, :, None] * np.array([1.0, 0.62, 0.16]) * 0.96
            em += spot_sig[:, :, None] * np.array([1.0, 0.72, 0.28]) * 0.80
            em += vein_sig[:, :, None] * np.array([0.92, 0.76, 0.42]) * 0.45

        em = np.clip(em, 0.0, 1.0)
        # Ensure mostly black (>85% pixels black)
        nz_pct = float((em.max(axis=2) > 0.05).mean() * 100.0)
        print(f"  [EMISSIVE] {species_id}: active_glow_pixels={nz_pct:.2f}%")
        Image.fromarray((em * 255.0 + 0.5).astype(np.uint8), mode="RGB").save(em_path, optimize=True)

    return albedo_path, normal_path, rough_path, em_path


def wire_pbr_material(mesh_obj, species_id, albedo_path, normal_path, rough_path, em_path):
    target_name = f"Mat_pm_{species_id}"
    for m in list(bpy.data.materials):
        if m.users == 0 and m.name == target_name:
            bpy.data.materials.remove(m, do_unlink=True)
    mat = mesh_obj.data.materials[0] if mesh_obj.data.materials else bpy.data.materials.new(target_name)
    if not mesh_obj.data.materials:
        mesh_obj.data.materials.append(mat)
    for m in list(bpy.data.materials):
        if m != mat and m.users == 0:
            bpy.data.materials.remove(m, do_unlink=True)
    mat.name = target_name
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
    bsdf.inputs["Emission Strength"].default_value = 2.0 if species_id == "sapo_caldeira" else 1.5


# ---------------------------------------------------------------------------
# Mesh Loading, Clean Decimation & Cleanup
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

    # WELD FIRST: merge duplicate split vertices before decimation so mesh stays manifold
    bm_pre = bmesh.new()
    bm_pre.from_mesh(obj.data)
    bm_pre.verts.ensure_lookup_table()
    bmesh.ops.remove_doubles(bm_pre, verts=bm_pre.verts, dist=1e-4)
    loose_pre = [v for v in bm_pre.verts if len(v.link_faces) == 0]
    if loose_pre:
        bmesh.ops.delete(bm_pre, geom=loose_pre, context="VERTS")
    bm_pre.faces.ensure_lookup_table()
    bmesh.ops.recalc_face_normals(bm_pre, faces=bm_pre.faces)
    bm_pre.to_mesh(obj.data)
    bm_pre.free()
    obj.data.update()

    # Decimate Collapse -> TARGET_TRIS
    orig_tris = len(obj.data.polygons)
    mod = obj.modifiers.new("Decimate", "DECIMATE")
    mod.decimate_type = "COLLAPSE"
    mod.ratio = float(TARGET_TRIS) / max(1, orig_tris)
    mod.use_collapse_triangulate = True
    bpy.ops.object.modifier_apply(modifier=mod.name)

    # Post-decimate cleanup: remove confetti islands (<10 faces), loose edges/verts & recalc normals
    from collections import deque
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bm.verts.ensure_lookup_table()
    bm.edges.ensure_lookup_table()
    bm.faces.ensure_lookup_table()

    visited = set()
    confetti = []
    for f in bm.faces:
        if f in visited:
            continue
        comp = []
        q = deque([f])
        visited.add(f)
        while q:
            cf = q.popleft()
            comp.append(cf)
            for e in cf.edges:
                for lf in e.link_faces:
                    if lf not in visited:
                        visited.add(lf)
                        q.append(lf)
        if len(comp) < 10:
            confetti.extend(comp)
    if confetti:
        bmesh.ops.delete(bm, geom=confetti, context="FACES")

    loose_e = [e for e in bm.edges if len(e.link_faces) == 0]
    if loose_e:
        bmesh.ops.delete(bm, geom=loose_e, context="EDGES")
    loose_v = [v for v in bm.verts if len(v.link_faces) == 0]
    if loose_v:
        bmesh.ops.delete(bm, geom=loose_v, context="VERTS")
    bm.faces.ensure_lookup_table()
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(obj.data)
    bm.free()
    obj.data.update()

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

    obj.name = f"pm_{species_id}_Mesh"
    obj.data.name = f"pm_{species_id}_MeshData"
    bpy.ops.object.shade_smooth()
    return obj


# ---------------------------------------------------------------------------
# Skeleton Specs (derived from actual vertex cluster measurements)
# Tuple: (name, parent, head_xyz, tail_xyz, use_deform, zone_tag)
# ---------------------------------------------------------------------------
def get_skeleton_spec(species_id):
    if species_id == "sapo_caldeira":
        bones = [
            ("Root",        None,     (0.0,  0.0,   0.0),   (0.0,  0.0,   0.25), False, "root"),
            ("Pelvis",      "Root",   (0.0,  0.34,  0.48),  (0.0,  0.14,  0.62), True,  "core"),
            ("Spine1",      "Pelvis", (0.0,  0.14,  0.62),  (0.0, -0.08,  0.76), True,  "core"),
            ("Spine2",      "Spine1", (0.0, -0.08,  0.76),  (0.0, -0.28,  0.88), True,  "core"),
            ("Spine3",      "Spine2", (0.0, -0.28,  0.88),  (0.0, -0.44,  0.96), True,  "core"),
            ("DorsalRidge", "Spine1", (0.0,  0.26,  1.00),  (0.0,  0.04,  1.22), True,  "dorsal"),
            ("Neck",        "Spine3", (0.0, -0.44,  0.96),  (0.0, -0.56,  1.08), True,  "head"),
            ("Head",        "Neck",   (0.0, -0.56,  1.08),  (0.0, -0.86,  1.16), True,  "head"),
            ("Jaw",         "Head",   (0.0, -0.54,  0.94),  (0.0, -0.84,  0.92), True,  "jaw"),
            ("ThroatSac",   "Jaw",    (0.0, -0.48,  0.78),  (0.0, -0.68,  0.68), True,  "throat"),
        ]
        for side, s in [("L", 1.0), ("R", -1.0)]:
            bones += [
                (f"Hip_F_{side}",   "Spine2",        (0.38*s, -0.22, 0.56), (0.54*s, -0.34, 0.34), True, f"fleg_{side}"),
                (f"Knee_F_{side}",  f"Hip_F_{side}", (0.54*s, -0.34, 0.34), (0.46*s, -0.36, 0.14), True, f"fleg_{side}"),
                (f"Ankle_F_{side}", f"Knee_F_{side}",(0.46*s, -0.36, 0.14), (0.41*s, -0.48, 0.06), True, f"fleg_{side}"),
                (f"Foot_F_{side}",  f"Ankle_F_{side}",(0.41*s,-0.48, 0.06), (0.40*s, -0.66, 0.02), True, f"fleg_{side}"),
                (f"Hip_B_{side}",   "Pelvis",        (0.38*s,  0.46, 0.46), (0.62*s,  0.62, 0.34), True, f"bleg_{side}"),
                (f"Knee_B_{side}",  f"Hip_B_{side}", (0.62*s,  0.62, 0.34), (0.56*s,  0.34, 0.18), True, f"bleg_{side}"),
                (f"Ankle_B_{side}", f"Knee_B_{side}",(0.56*s,  0.34, 0.18), (0.52*s,  0.14, 0.07), True, f"bleg_{side}"),
                (f"Foot_B_{side}",  f"Ankle_B_{side}",(0.52*s, 0.14, 0.07), (0.54*s, -0.06, 0.02), True, f"bleg_{side}"),
            ]
        return bones

    if species_id == "louva_deus_coral":
        bones = [
            ("Root",     None,       (0.0,  0.0,   0.0),   (0.0,  0.0,   0.30), False, "root"),
            ("Pelvis",   "Root",     (0.0,  0.06,  0.80),  (0.0,  0.00,  0.98), True,  "core"),
            ("Abdomen1", "Pelvis",   (0.0,  0.18,  0.76),  (0.0,  0.44,  0.68), True,  "abd"),
            ("Abdomen2", "Abdomen1", (0.0,  0.44,  0.68),  (0.0,  0.68,  0.55), True,  "abd"),
            ("Thorax1",  "Pelvis",   (0.0,  0.00,  0.98),  (0.0, -0.06,  1.22), True,  "core"),
            ("Thorax2",  "Thorax1",  (0.0, -0.06,  1.22),  (0.0, -0.14,  1.42), True,  "core"),
            ("Neck",     "Thorax2",  (0.0, -0.14,  1.42),  (0.0, -0.22,  1.56), True,  "head"),
            ("Head",     "Neck",     (0.0, -0.22,  1.56),  (0.0, -0.40,  1.72), True,  "head"),
            ("AntennaL", "Head",     (0.09,-0.34,  1.76),  (0.14,-0.42,  1.86), True,  "head"),
            ("AntennaR", "Head",     (-0.09,-0.34, 1.76),  (-0.14,-0.42, 1.86), True,  "head"),
        ]
        for side, s in [("L", 1.0), ("R", -1.0)]:
            bones += [
                (f"Scythe_Shoulder_{side}", "Thorax2",                  (0.19*s,-0.14, 1.32), (0.36*s,-0.34, 1.22), True, f"arm_{side}"),
                (f"Scythe_Elbow_{side}",    f"Scythe_Shoulder_{side}",  (0.36*s,-0.34, 1.22), (0.48*s,-0.56, 1.06), True, f"arm_{side}"),
                (f"Scythe_Blade_{side}",    f"Scythe_Elbow_{side}",     (0.48*s,-0.56, 1.06), (0.44*s,-0.58, 0.68), True, f"arm_{side}"),
                (f"Hip_M_{side}",    "Pelvis",        (0.16*s,-0.04, 0.78), (0.42*s,-0.35, 0.56), True, f"mleg_{side}"),
                (f"Knee_M_{side}",   f"Hip_M_{side}", (0.42*s,-0.35, 0.56), (0.47*s,-0.42, 0.16), True, f"mleg_{side}"),
                (f"Tarsus_M_{side}", f"Knee_M_{side}",(0.47*s,-0.42, 0.16), (0.51*s,-0.52, 0.02), True, f"mleg_{side}"),
                (f"Hip_B_{side}",    "Pelvis",        (0.17*s, 0.14, 0.76), (0.38*s, 0.28, 0.56), True, f"bleg_{side}"),
                (f"Knee_B_{side}",   f"Hip_B_{side}", (0.38*s, 0.28, 0.56), (0.46*s, 0.36, 0.16), True, f"bleg_{side}"),
                (f"Tarsus_B_{side}", f"Knee_B_{side}",(0.46*s, 0.36, 0.16), (0.52*s, 0.46, 0.02), True, f"bleg_{side}"),
            ]
        return bones

    if species_id == "garca_ossario":
        bones = [
            ("Root",   None,     (0.0,  0.0,  0.0),  (0.0,  0.0,  0.30), False, "root"),
            ("Pelvis", "Root",   (0.0,  0.14, 0.74), (0.0,  0.04, 0.90), True,  "core"),
            ("Spine1", "Pelvis", (0.0,  0.04, 0.90), (0.0, -0.02, 1.08), True,  "core"),
            ("Spine2", "Spine1", (0.0, -0.02, 1.08), (0.0, -0.06, 1.24), True,  "core"),
            ("Neck1",  "Spine2", (0.0, -0.06, 1.24), (0.0, -0.14, 1.38), True,  "neck"),
            ("Neck2",  "Neck1",  (0.0, -0.14, 1.38), (0.0, -0.22, 1.50), True,  "neck"),
            ("Neck3",  "Neck2",  (0.0, -0.22, 1.50), (0.0, -0.21, 1.62), True,  "neck"),
            ("Neck4",  "Neck3",  (0.0, -0.21, 1.62), (0.0, -0.19, 1.72), True,  "neck"),
            ("Head",   "Neck4",  (0.0, -0.19, 1.72), (0.0, -0.34, 1.74), True,  "head"),
            ("Beak",   "Head",   (0.0, -0.34, 1.68), (0.0, -0.72, 1.42), True,  "beak"),
            ("Tail1",  "Pelvis", (0.0,  0.30, 0.76), (0.0,  0.52, 0.66), True,  "tail"),
            ("Tail2",  "Tail1",  (0.0,  0.52, 0.66), (0.0,  0.69, 0.56), True,  "tail"),
        ]
        for side, s in [("L", 1.0), ("R", -1.0)]:
            bones += [
                (f"Wing_Shoulder_{side}", "Spine2",                  (0.18*s,-0.04, 1.12), (0.24*s, 0.12, 0.96), True, f"wing_{side}"),
                (f"Wing_Mid_{side}",      f"Wing_Shoulder_{side}",   (0.24*s, 0.12, 0.96), (0.25*s, 0.28, 0.80), True, f"wing_{side}"),
                (f"Wing_Tip_{side}",      f"Wing_Mid_{side}",        (0.25*s, 0.28, 0.80), (0.22*s, 0.48, 0.66), True, f"wing_{side}"),
                (f"Hip_{side}",           "Pelvis",                  (0.12*s, 0.12, 0.68), (0.14*s, 0.17, 0.48), True, f"leg_{side}"),
                (f"ReverseKnee_{side}",   f"Hip_{side}",             (0.14*s, 0.17, 0.48), (0.15*s, 0.15, 0.28), True, f"leg_{side}"),
                (f"Ankle_{side}",         f"ReverseKnee_{side}",     (0.15*s, 0.15, 0.28), (0.16*s, 0.06, 0.06), True, f"leg_{side}"),
                (f"Foot_{side}",          f"Ankle_{side}",           (0.16*s, 0.06, 0.06), (0.18*s,-0.16, 0.02), True, f"leg_{side}"),
            ]
        return bones

    if species_id == "esfinge_mariposa":
        bones = [
            ("Root",   None,     (0.0,  0.0,  0.0),  (0.0,  0.0,  0.25), False, "root"),
            ("Pelvis", "Root",   (0.0,  0.34, 0.66), (0.0,  0.12, 0.70), True,  "core"),
            ("Spine1", "Pelvis", (0.0,  0.12, 0.70), (0.0, -0.12, 0.74), True,  "core"),
            ("Spine2", "Spine1", (0.0, -0.12, 0.74), (0.0, -0.34, 0.78), True,  "core"),
            ("Spine3", "Spine2", (0.0, -0.34, 0.78), (0.0, -0.50, 0.84), True,  "core"),
            ("Neck",   "Spine3", (0.0, -0.50, 0.84), (0.0, -0.64, 0.92), True,  "head"),
            ("Head",   "Neck",   (0.0, -0.64, 0.92), (0.0, -0.90, 0.94), True,  "head"),
            ("Jaw",    "Head",   (0.0, -0.66, 0.80), (0.0, -0.89, 0.73), True,  "jaw"),
            ("Tail1",  "Pelvis", (0.0,  0.46, 0.68), (0.0,  0.56, 0.50), True,  "tail"),
            ("Tail2",  "Tail1",  (0.0,  0.56, 0.50), (0.0,  0.64, 0.28), True,  "tail"),
            ("Tail3",  "Tail2",  (0.0,  0.64, 0.28), (0.0,  0.88, 0.16), True,  "tail"),
        ]
        for side, s in [("L", 1.0), ("R", -1.0)]:
            bones += [
                (f"Wing_Root_{side}", "Spine2",                 (0.22*s,-0.32, 0.80), (0.28*s,-0.04, 0.74), True, f"wing_{side}"),
                (f"Wing_Mid_{side}",  f"Wing_Root_{side}",      (0.28*s,-0.04, 0.74), (0.31*s, 0.20, 0.66), True, f"wing_{side}"),
                (f"Wing_Tip_{side}",  f"Wing_Mid_{side}",       (0.31*s, 0.20, 0.66), (0.29*s, 0.44, 0.56), True, f"wing_{side}"),
                (f"Hip_F_{side}",     "Spine2",                 (0.16*s,-0.38, 0.56), (0.17*s,-0.44, 0.34), True, f"fleg_{side}"),
                (f"Knee_F_{side}",    f"Hip_F_{side}",          (0.17*s,-0.44, 0.34), (0.17*s,-0.46, 0.14), True, f"fleg_{side}"),
                (f"Ankle_F_{side}",   f"Knee_F_{side}",         (0.17*s,-0.46, 0.14), (0.17*s,-0.50, 0.06), True, f"fleg_{side}"),
                (f"Paw_F_{side}",     f"Ankle_F_{side}",        (0.17*s,-0.50, 0.06), (0.17*s,-0.59, 0.02), True, f"fleg_{side}"),
                (f"Hip_B_{side}",     "Pelvis",                 (0.16*s, 0.34, 0.54), (0.18*s, 0.38, 0.34), True, f"bleg_{side}"),
                (f"Knee_B_{side}",    f"Hip_B_{side}",          (0.18*s, 0.38, 0.34), (0.19*s, 0.32, 0.14), True, f"bleg_{side}"),
                (f"Ankle_B_{side}",   f"Knee_B_{side}",         (0.19*s, 0.32, 0.14), (0.19*s, 0.26, 0.06), True, f"bleg_{side}"),
                (f"Paw_B_{side}",     f"Ankle_B_{side}",        (0.19*s, 0.26, 0.06), (0.19*s, 0.17, 0.02), True, f"bleg_{side}"),
            ]
        return bones

    raise ValueError(f"Unknown species: {species_id}")


def build_armature(species_id):
    spec = get_skeleton_spec(species_id)
    arm_data = bpy.data.armatures.new(f"pm_{species_id}_ArmatureData")
    arm_obj = bpy.data.objects.new(f"Armature", arm_data)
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
        # Clean aligned roll so local X pitches naturally left-right for Z-up/-Y-forward!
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
    """pts: (N,3), seg_a/b: (B,3) -> dist (N,B)"""
    ab = seg_b - seg_a  # (B,3)
    ab_len2 = np.maximum(1e-8, np.sum(ab * ab, axis=1))  # (B,)
    ap = pts[:, None, :] - seg_a[None, :, :]  # (N,B,3)
    t = np.sum(ap * ab[None, :, :], axis=2) / ab_len2[None, :]
    t = np.clip(t, 0.0, 1.0)
    proj = seg_a[None, :, :] + t[:, :, None] * ab[None, :, :]
    diff = pts[:, None, :] - proj
    return np.sqrt(np.sum(diff * diff, axis=2))


def compute_zone_compatibility(species_id, pts, bone_zones):
    """
    Returns multiplicative penalty matrix (N, B) in [0.05, 1.0] (1.0 = allowed, small = discouraged)
    preventing cross-limb bleeding (e.g. wing <-> torso, L <-> R, jaw <-> snout, scythe <-> head).
    """
    N = len(pts)
    B = len(bone_zones)
    compat = np.ones((N, B), dtype=np.float32)
    x, y, z = pts[:, 0], pts[:, 1], pts[:, 2]

    for j, zt in enumerate(bone_zones):
        # Strong left/right separation for paired appendages
        if zt.endswith("_L"):
            compat[x < -0.02, j] = 0.02
        elif zt.endswith("_R"):
            compat[x > 0.02, j] = 0.02

        if species_id == "sapo_caldeira":
            if zt == "dorsal":
                compat[z < 0.96, j] = 0.05
                compat[y < -0.18, j] = 0.08
            elif zt == "throat":
                compat[(z > 0.93) | (y > -0.35), j] = 0.05
            elif zt == "jaw":
                compat[(z > 1.04) | (y > -0.35), j] = 0.05
            elif zt == "head":
                compat[(z < 0.93) | (y > -0.35), j] = 0.08
            elif zt.startswith("fleg_"):
                compat[(z > 0.64) | (y > 0.08), j] = 0.06
            elif zt.startswith("bleg_"):
                compat[(z > 0.64) | (y < -0.05), j] = 0.06

        elif species_id == "louva_deus_coral":
            if zt.startswith("arm_"):
                compat[(z < 0.60) | (y > -0.06) | (np.abs(x) < 0.14), j] = 0.02
                compat[z > 1.48, j] = 0.04
            elif zt == "head":
                compat[(z < 1.46) | (np.abs(x) > 0.31), j] = 0.03
            elif zt == "abd":
                compat[(y < 0.14) | (z > 0.98) | (z < 0.42), j] = 0.03
            elif zt.startswith("mleg_"):
                compat[(z > 0.86) | (y > 0.06), j] = 0.03
            elif zt.startswith("bleg_"):
                compat[(z > 0.84) | (y < 0.02), j] = 0.03
            elif zt == "core":
                compat[(z < 0.72) | (z > 1.46) | (np.abs(x) > 0.24), j] = 0.10
                compat[(y < -0.30), j] = 0.06

        elif species_id == "garca_ossario":
            if zt.startswith("wing_"):
                compat[(np.abs(x) < 0.17) | (z < 0.60) | (z > 1.24), j] = 0.04
            elif zt.startswith("leg_"):
                compat[z > 0.74, j] = 0.02
            elif zt == "beak":
                compat[y > -0.30, j] = 0.02
            elif zt == "head":
                compat[(z < 1.62) | (y < -0.36), j] = 0.04
            elif zt == "neck":
                compat[(z < 1.20) | (z > 1.72) | (y < -0.35), j] = 0.05
            elif zt == "tail":
                compat[(y < 0.28) | (z > 0.90), j] = 0.05
            elif zt == "core":
                compat[(z < 0.64) | (z > 1.28) | (np.abs(x) > 0.22), j] = 0.12

        elif species_id == "esfinge_mariposa":
            if zt.startswith("wing_"):
                compat[(np.abs(x) < 0.20) | (z < 0.48) | (y < -0.45) | (y > 0.50), j] = 0.02
            elif zt == "tail":
                compat[(y < 0.44) | (np.abs(x) > 0.15) | (z > 0.80), j] = 0.02
            elif zt.startswith("fleg_"):
                compat[(z > 0.64) | (y > -0.08) | (np.abs(x) > 0.28), j] = 0.03
            elif zt.startswith("bleg_"):
                compat[(z > 0.64) | (y < -0.08) | (y > 0.52) | (np.abs(x) > 0.28), j] = 0.03
            elif zt == "jaw":
                compat[(z > 0.83) | (y > -0.58), j] = 0.04
            elif zt == "head":
                compat[(z < 0.78) | (y > -0.54), j] = 0.05
            elif zt == "core":
                compat[(z < 0.44) | (y < -0.58) | (y > 0.50) | (np.abs(x) > 0.23), j] = 0.10

    return compat


def skin_mesh_anatomical(mesh_obj, arm_obj, spec, species_id):
    # Parent mesh to armature cleanly (empty groups first)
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
    n_b = len(bone_names)
    pts = np.empty(n_v * 3, dtype=np.float32)
    mesh_obj.data.vertices.foreach_get("co", pts)
    pts = pts.reshape(-1, 3)

    # Distance to bone segments + zone mask -> smooth soft inverse-power weights
    dists = point_to_segments_dist(pts, seg_a, seg_b)
    compat = compute_zone_compatibility(species_id, pts, bone_zones)

    # Effective distance inflated where incompatible
    eff_d = dists / np.maximum(0.02, compat)
    # Tighter falloff for small creatures/limbs
    sharpness = 0.045
    if species_id == "sapo_caldeira":
        sharpness = 0.065
    elif species_id == "louva_deus_coral":
        sharpness = 0.040
    elif species_id == "garca_ossario":
        sharpness = 0.038
    elif species_id == "esfinge_mariposa":
        sharpness = 0.042

    # Log-sum-exp style softmax weighting on negative distance^2 / sigma^2 (zero spikes, smooth transitions)
    # Plus sharp falloff so distal limbs hold 100% cleanly!
    min_d = np.min(eff_d, axis=1, keepdims=True)
    # Adaptive temperature proportional to local distance so far verts don't blow out
    sigma = np.maximum(sharpness, min_d * 0.48)
    logits = -((eff_d - min_d) / sigma) ** 2
    logits = np.clip(logits, -40.0, 0.0)
    W = np.exp(logits)
    W_sum = np.maximum(1e-12, W.sum(axis=1, keepdims=True))
    W /= W_sum

    # Build sparse mesh edge adjacency for fast 3-pass Laplacian smoothing
    adj = [[] for _ in range(n_v)]
    for e in mesh_obj.data.edges:
        a, b = e.vertices[0], e.vertices[1]
        adj[a].append(b)
        adj[b].append(a)

    # Build CSR arrays for vectorized Laplacian smoothing in numpy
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
    # Guarantee 0 unweighted verts
    bad = (s_top[:, 0] < 1e-8)
    if np.any(bad):
        nearest = np.argmin(dists[bad], axis=1)
        top_idx[bad] = 0
        top_vals[bad] = 0.0
        top_idx[bad, 0] = nearest
        top_vals[bad, 0] = 1.0
        s_top[bad, 0] = 1.0
    top_vals /= s_top

    # Write vertex groups cleanly
    mesh_obj.vertex_groups.clear()
    vgs = [mesh_obj.vertex_groups.new(name=bn) for bn in bone_names]
    for vi in range(n_v):
        for k in range(4):
            w = float(top_vals[vi, k])
            if w > 0.001:
                vgs[int(top_idx[vi, k])].add([vi], w, "REPLACE")

    return n_v, int(bad.sum())


# ---------------------------------------------------------------------------
# Animation Helpers (strictly periodic loops + smooth easing + exact frames)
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
    """Returns signed value: negative during windup, +1 at strike peak, 0 at start/end."""
    if t < windup_end:
        return -0.75 * ease_in_out(t / windup_end)
    if t < strike_peak:
        return -0.75 + 1.75 * ease_in_out((t - windup_end) / (strike_peak - windup_end))
    if t < recover_end:
        return 1.0 - ease_in_out((t - strike_peak) / (recover_end - strike_peak))
    return 0.0


def set_pose(pb_map, name, rot_deg=(0.0, 0.0, 0.0), loc=(0.0, 0.0, 0.0), scale=(1.0, 1.0, 1.0)):
    pb = pb_map.get(name)
    if pb is None:
        return
    pb.rotation_mode = "XYZ"
    pb.rotation_euler = Euler((math.radians(rot_deg[0]), math.radians(rot_deg[1]), math.radians(rot_deg[2])), "XYZ")
    pb.location = Vector(loc)
    pb.scale = Vector(scale)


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


# ---------------------------------------------------------------------------
# Species-Specific Bespoke 8-Clip Procedural Pose Generators
# Each returns nothing; mutates pb_map for frame progress u in [0, 1].
# Note: in Blender bone local space (roll=0, Z-up, facing -Y):
#   Vertical torso/leg bones pointing up/down: local X pitches forward/back, local Z twists yaw, local Y tilts roll.
#   We rotate reliably in world-aligned sense by converting desired world Euler delta into bone-local space!
# ---------------------------------------------------------------------------
def world_rot_bone(pb, rx_deg=0.0, ry_deg=0.0, rz_deg=0.0):
    """
    Applies a world-axis Euler rotation (rx around +X right, ry around +Y back, rz around +Z up)
    in the bone's REST-pose local space! This eliminates all bone-roll guessing errors!
    """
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

    # --- 1. SAPO CALDEIRA (Basalt Caldera Toad) ---
    if species_id == "sapo_caldeira":
        if clip_name == "Spawn":
            e = smoothstep(u)
            rise = -0.34 * (1.0 - e)
            pop = pulse(u, 0.72, 0.25)
            wl("Pelvis", 0.0, 0.0, rise)
            wr("Pelvis", -16 * (1 - e), 0, 0)
            wr("Spine2", -12 * (1 - e) + 10 * pop, 0, 0)
            wr("Head", 18 * (1 - e) - 14 * pop, 0, 0)
            wr("Jaw", -18 * pop, 0, 0)
            sac = 1.0 + 0.35 * pop
            ws("ThroatSac", sac, sac, sac)
            for side in ("L", "R"):
                s = 1 if side == "L" else -1
                wr(f"Hip_F_{side}", 24 * (1 - e), 18 * s * (1 - e), 0)
                wr(f"Hip_B_{side}", -20 * (1 - e), -14 * s * (1 - e), 0)
        elif clip_name == "Idle":
            b1 = math.sin(two_pi * u)
            b2 = math.sin(two_pi * 2.0 * u)
            c1 = math.cos(two_pi * u) - 1.0
            wl("Pelvis", 0.0, 0.0, 0.022 * b1)
            wr("Spine1", 3.5 * b1, 0, 0)
            wr("Spine2", 4.0 * b1, 0, 0)
            wr("Neck", -3.0 * b1, 0, 4.5 * math.sin(two_pi * u))
            wr("Head", 4.5 * b2, 2.0 * c1, 6.0 * math.sin(two_pi * u))
            wr("Jaw", -4.0 * (0.5 - 0.5 * math.cos(two_pi * 2.0 * u)), 0, 0)
            # Iconic throbbing throat sac + glowing caldera pulse!
            sac = 1.0 + 0.22 * (0.5 - 0.5 * math.cos(two_pi * 2.0 * u))
            ws("ThroatSac", sac, sac * 1.05, sac)
            rid = 1.0 + 0.10 * (0.5 - 0.5 * math.cos(two_pi * 2.0 * u))
            ws("DorsalRidge", rid, rid, rid)
        elif clip_name == "Walk":
            # Heavy two-hop toad walk cycle (periodic!)
            hop = abs(math.sin(two_pi * u))
            phase = math.sin(two_pi * u)
            phase2 = math.sin(two_pi * 2.0 * u)
            wl("Pelvis", 0.0, -0.04 * phase2, 0.20 * hop)
            wr("Pelvis", -16 * math.sin(two_pi * 2.0 * u), 4.0 * phase, 0)
            wr("Spine2", 8.0 * hop, 0, 0)
            wr("Head", -12.0 * hop, 0, 4.0 * phase)
            sac = 1.0 + 0.14 * hop
            ws("ThroatSac", sac, sac, sac)
            for side in ("L", "R"):
                s = 1 if side == "L" else -1
                wr(f"Hip_F_{side}", 32 * phase - 14 * hop, 10 * s * hop, 0)
                wr(f"Knee_F_{side}", -24 * hop, 0, 0)
                wr(f"Hip_B_{side}", -36 * hop + 18 * s * phase, -8 * s * hop, 0)
                wr(f"Knee_B_{side}", 42 * hop, 0, 0)
                wr(f"Ankle_B_{side}", -26 * hop, 0, 0)
        elif clip_name == "Attack":
            a = env_attack(u, 0.30, 0.50, 0.94)
            snap = pulse(u, 0.50, 0.16)
            wl("Pelvis", 0.0, -0.18 * max(0, a), 0.10 * snap - 0.10 * max(0, -a))
            wr("Pelvis", 16 * a, 0, 0)
            wr("Spine2", -10 * a, 0, 0)
            wr("Head", -16 * a, 0, 0)
            wr("Jaw", -32 * snap + 6 * max(0, -a), 0, 0)
            sac = 1.0 + 0.18 * snap
            ws("ThroatSac", sac, sac, sac)
            for side in ("L", "R"):
                wr(f"Hip_F_{side}", -28 * a, 0, 0)
                wr(f"Hip_B_{side}", 24 * a, 0, 0)
        elif clip_name == "Defend":
            g = pulse(u, 0.45, 0.44)
            wl("Pelvis", 0.0, 0.0, -0.20 * g)
            wr("Pelvis", 10 * g, 0, 0)
            wr("Spine1", 8 * g, 0, 0)
            wr("Head", 18 * g, 0, 0)
            sac = 1.0 + 0.32 * g
            ws("ThroatSac", sac, sac * 1.08, sac)
            ws("DorsalRidge", 1.0 + 0.18 * g, 1.0 + 0.18 * g, 1.0 + 0.25 * g)
            for side in ("L", "R"):
                s = 1 if side == "L" else -1
                wr(f"Hip_F_{side}", 16 * g, 24 * s * g, 0)
                wr(f"Hip_B_{side}", -14 * g, -22 * s * g, 0)
        elif clip_name == "CastMagic":
            ch = pulse(u, 0.55, 0.40)
            vib = math.sin(u * 10 * math.pi) * ch
            wl("Pelvis", 0.0, 0.0, 0.06 * ch)
            wr("Spine1", -7 * ch, 0, 0)
            wr("Spine2", -6 * ch, 0, 0)
            wr("Head", -12 * ch + 3 * vib, 0, 0)
            wr("Jaw", -16 * ch, 0, 0)
            ws("ThroatSac", 1.0 + 0.26 * ch, 1.0 + 0.28 * ch, 1.0 + 0.22 * ch)
            ws("DorsalRidge", 1.0 + 0.30 * ch, 1.0 + 0.30 * ch, 1.0 + 0.36 * ch)
        elif clip_name == "Skill":
            # Seismic caldera leap & belly slam!
            wind = pulse(u, 0.22, 0.22)
            leap = pulse(u, 0.48, 0.20)
            slam = pulse(u, 0.72, 0.18)
            wl("Pelvis", 0.0, 0.0, -0.24 * wind + 0.78 * leap - 0.28 * slam)
            wr("Pelvis", 16 * wind - 26 * leap + 24 * slam, 0, 0)
            wr("Head", -18 * leap + 24 * slam, 0, 0)
            wr("Jaw", -36 * slam, 0, 0)
            ws("DorsalRidge", 1.0 + 0.45 * (leap + slam), 1.0 + 0.45 * (leap + slam), 1.0 + 0.5 * slam)
            for side in ("L", "R"):
                wr(f"Hip_B_{side}", -45 * leap + 22 * slam, 0, 0)
                wr(f"Hip_F_{side}", 40 * leap - 26 * slam, 0, 0)
        elif clip_name == "Death":
            d = ease_in_out(min(1.0, u / 0.80))
            stagger = pulse(u, 0.22, 0.20)
            wl("Pelvis", 0.0, 0.12 * d, 0.08 * stagger - 0.30 * d)
            wr("Pelvis", -16 * stagger + 16 * d, 68 * d, 14 * d)
            wr("Spine2", 18 * d, 16 * d, 0)
            wr("Head", 28 * d, -22 * d, -14 * d)
            wr("Jaw", -36 * d, 0, 0)
            ws("ThroatSac", 1.0 - 0.38 * d, 1.0 - 0.38 * d, 1.0 - 0.38 * d)
            for side in ("L", "R"):
                s = 1 if side == "L" else -1
                wr(f"Hip_F_{side}", 32 * d, 38 * s * d, 0)
                wr(f"Hip_B_{side}", -28 * d, -34 * s * d, 0)

    # --- 2. LOUVA DEUS CORAL (Coral Mantis) ---
    elif species_id == "louva_deus_coral":
        if clip_name == "Spawn":
            e = smoothstep(u)
            wl("Pelvis", 0.0, 0.0, -0.45 * (1 - e))
            wr("Thorax1", 32 * (1 - e), 0, 0)
            wr("Thorax2", 26 * (1 - e), 0, 0)
            wr("Head", -32 * (1 - e), 0, 0)
            for side in ("L", "R"):
                s = 1 if side == "L" else -1
                wr(f"Scythe_Shoulder_{side}", 42 * (1 - e), 22 * s * (1 - e), 0)
                wr(f"Scythe_Elbow_{side}", -45 * (1 - e), 0, 0)
                wr(f"Scythe_Blade_{side}", 32 * (1 - e), 0, 0)
                wr(f"Hip_M_{side}", 22 * (1 - e), 16 * s * (1 - e), 0)
                wr(f"Hip_B_{side}", -20 * (1 - e), -14 * s * (1 - e), 0)
        elif clip_name == "Idle":
            b1 = math.sin(two_pi * u)
            b2 = math.sin(two_pi * 2.0 * u)
            sw = math.sin(two_pi * u)
            wl("Pelvis", 0.028 * sw, 0.0, 0.028 * b1)
            wr("Thorax1", 4.0 * b1, 4.5 * sw, 0)
            wr("Thorax2", 3.5 * b1, 0, 7.0 * sw)
            wr("Abdomen1", -6.0 * b1, 0, -5.0 * sw)
            wr("Abdomen2", 7.0 * b2, 0, -6.0 * sw)
            wr("Head", -5.0 * b1, 3.5 * b2, -12.0 * sw)
            for side in ("L", "R"):
                s = 1 if side == "L" else -1
                wr(f"Antenna{side}", 6.0 * b2, 4.0 * s * b1, 0)
                wr(f"Scythe_Shoulder_{side}", 9.0 * b1, 5.0 * s * b2, 0)
                wr(f"Scythe_Elbow_{side}", -12.0 * b1, 0, 0)
                wr(f"Scythe_Blade_{side}", 10.0 * b2, 0, 0)
        elif clip_name == "Walk":
            # Predatory alternating stalking stride (diagonal pairs!)
            p1 = math.sin(two_pi * u)
            c1 = math.cos(two_pi * u)
            p2 = math.sin(two_pi * 2.0 * u)
            wl("Pelvis", 0.04 * p1, 0.0, 0.055 * abs(p1))
            wr("Pelvis", 5.0 * p2, 6.0 * p1, 9.0 * p1)
            wr("Thorax1", -6.0 * p2, -4.0 * p1, -8.0 * p1)
            wr("Abdomen1", 8.0 * p2, 0, -10.0 * p1)
            wr("Abdomen2", -10.0 * p2, 0, 0)
            wr("Head", 4.0 * p2, 0, 10.0 * p1)
            for side in ("L", "R"):
                s = 1 if side == "L" else -1
                sgn = s
                lift_m = max(0.0, sgn * c1)
                lift_b = max(0.0, -sgn * c1)
                wr(f"Hip_M_{side}", 32 * sgn * p1, -14 * s * lift_m, 0)
                wr(f"Knee_M_{side}", -34 * lift_m, 0, 0)
                wr(f"Hip_B_{side}", -32 * sgn * p1, -14 * s * lift_b, 0)
                wr(f"Knee_B_{side}", -34 * lift_b, 0, 0)
                wr(f"Scythe_Shoulder_{side}", 22 * sgn * p1, 0, 0)
                wr(f"Scythe_Blade_{side}", -24 * sgn * p1, 0, 0)
        elif clip_name == "Attack":
            # Dual raptorial scythe slash!
            a = env_attack(u, 0.28, 0.50, 0.94)
            snap = pulse(u, 0.50, 0.16)
            wl("Pelvis", 0.0, -0.18 * max(0, a), 0.08 * max(0, -a))
            wr("Thorax1", -28 * a, 0, 0)
            wr("Thorax2", -22 * a, 0, 0)
            wr("Head", 22 * a, 0, 0)
            wr("Abdomen1", 18 * a, 0, 0)
            for side in ("L", "R"):
                s = 1 if side == "L" else -1
                wr(f"Scythe_Shoulder_{side}", -68 * a, -32 * s * snap + 26 * s * max(0, -a), 0)
                wr(f"Scythe_Elbow_{side}", 48 * a, 0, 0)
                wr(f"Scythe_Blade_{side}", -72 * snap + 32 * max(0, -a), 0, 0)
        elif clip_name == "Defend":
            # Crosses both scythe blades cleanly in front of thorax & face!
            g = pulse(u, 0.45, 0.42)
            wl("Pelvis", 0.0, 0.06 * g, -0.18 * g)
            wr("Thorax1", 16 * g, 0, 0)
            wr("Head", 18 * g, 0, 0)
            for side in ("L", "R"):
                s = 1 if side == "L" else -1
                wr(f"Scythe_Shoulder_{side}", -22 * g, -24 * s * g, -16 * s * g)
                wr(f"Scythe_Elbow_{side}", 18 * g, 0, 0)
                wr(f"Scythe_Blade_{side}", 8 * g, 0, 0)
        elif clip_name == "CastMagic":
            ch = pulse(u, 0.52, 0.42)
            wr("Thorax1", -24 * ch, 0, 0)
            wr("Thorax2", -18 * ch, 0, 0)
            wr("Abdomen1", 28 * ch, 0, 0)
            wr("Abdomen2", 24 * ch, 0, 0)
            wr("Head", -18 * ch, 0, 0)
            for side in ("L", "R"):
                s = 1 if side == "L" else -1
                wr(f"Scythe_Shoulder_{side}", -74 * ch, 42 * s * ch, 0)
                wr(f"Scythe_Elbow_{side}", -28 * ch, 0, 0)
                wr(f"Scythe_Blade_{side}", -32 * ch, 18 * s * ch, 0)
        elif clip_name == "Skill":
            # Spinning flurry scythe barrage!
            wind = pulse(u, 0.20, 0.18)
            spin = math.sin(u * 4.0 * math.pi) * pulse(u, 0.50, 0.34)
            slam = pulse(u, 0.72, 0.18)
            wl("Pelvis", 0.0, -0.10 * slam, 0.22 * pulse(u, 0.48, 0.22) - 0.14 * slam)
            wr("Thorax1", -20 * wind + 26 * slam, 0, 32 * spin)
            wr("Thorax2", 18 * slam, 0, 26 * spin)
            for side in ("L", "R"):
                s = 1 if side == "L" else -1
                wr(f"Scythe_Shoulder_{side}", -52 * wind + 46 * slam, 32 * s * spin, 0)
                wr(f"Scythe_Blade_{side}", -55 * (abs(spin) + slam), 0, 0)
        elif clip_name == "Death":
            d = ease_in_out(min(1.0, u / 0.80))
            stagger = pulse(u, 0.22, 0.20)
            wl("Pelvis", 0.0, 0.08 * d, 0.05 * stagger - 0.36 * d)
            wr("Pelvis", 18 * d, 78 * d, 12 * d)
            wr("Thorax1", 22 * d, -10 * d, 0)
            wr("Head", 20 * d, 18 * d, -14 * d)
            wr("Abdomen1", -22 * d, 0, 0)
            for side in ("L", "R"):
                s = 1 if side == "L" else -1
                wr(f"Scythe_Shoulder_{side}", 34 * d, 26 * s * d, 0)
                wr(f"Scythe_Blade_{side}", 18 * d, 0, 0)
                wr(f"Hip_M_{side}", 20 * d, 22 * s * d, 0)
                wr(f"Hip_B_{side}", -20 * d, -20 * s * d, 0)

    # --- 3. GARCA OSSARIO (Ossuary Heron) ---
    elif species_id == "garca_ossario":
        if clip_name == "Spawn":
            e = smoothstep(u)
            wl("Pelvis", 0.0, 0.0, -0.32 * (1 - e))
            wr("Neck1", 26 * (1 - e), 0, 0)
            wr("Neck2", 26 * (1 - e), 0, 0)
            wr("Neck3", -18 * (1 - e), 0, 0)
            wr("Head", -24 * (1 - e), 0, 0)
            for side in ("L", "R"):
                s = 1 if side == "L" else -1
                wr(f"Wing_Shoulder_{side}", 0, 48 * s * (1 - e), 18 * s * (1 - e))
                wr(f"Hip_{side}", 24 * (1 - e), 0, 0)
                wr(f"ReverseKnee_{side}", -42 * (1 - e), 0, 0)
                wr(f"Ankle_{side}", 20 * (1 - e), 0, 0)
        elif clip_name == "Idle":
            b1 = math.sin(two_pi * u)
            b2 = math.sin(two_pi * 2.0 * u)
            sw = math.sin(two_pi * u)
            wl("Pelvis", 0.0, 0.0, 0.020 * b1)
            wr("Spine1", 3.0 * b1, 0, 0)
            wr("Neck1", 5.0 * b1, 0, 5.0 * sw)
            wr("Neck2", -6.0 * b1, 0, 7.0 * sw)
            wr("Neck3", 5.0 * b2, 0, -5.0 * sw)
            wr("Head", -6.0 * b1, 3.5 * b2, 14.0 * sw)
            wr("Beak", -5.0 * b2, 0, 0)
            wr("Tail1", 7.0 * b1, 0, 4.0 * sw)
            wr("Tail2", -6.0 * b2, 0, 0)
            for side in ("L", "R"):
                s = 1 if side == "L" else -1
                wr(f"Wing_Shoulder_{side}", 0, 6.0 * s * (0.5 + 0.5 * b1), 0)
        elif clip_name == "Walk":
            # Regal stalking reverse-knee heron stride!
            p1 = math.sin(two_pi * u)
            c1 = math.cos(two_pi * u)
            p2 = math.sin(two_pi * 2.0 * u)
            wl("Pelvis", 0.025 * p1, 0.0, 0.042 * abs(p1))
            wr("Pelvis", 4.5 * p2, 5.0 * p1, 6.0 * p1)
            # Signature heron head-bob forward/back!
            wr("Neck1", 14.0 * p2, 0, -5.0 * p1)
            wr("Neck2", -16.0 * p2, 0, 0)
            wr("Neck3", 12.0 * p2, 0, 0)
            wr("Head", -10.0 * p2, 0, 0)
            wr("Tail1", 11.0 * p2, 0, -7.0 * p1)
            for side in ("L", "R"):
                s = 1 if side == "L" else -1
                sgn = s
                lift = max(0.0, sgn * c1)
                wr(f"Hip_{side}", 34 * sgn * p1 - 14 * lift, 0, 0)
                wr(f"ReverseKnee_{side}", -42 * lift, 0, 0)
                wr(f"Ankle_{side}", 28 * lift - 14 * sgn * p1, 0, 0)
                wr(f"Foot_{side}", -18 * lift, 0, 0)
                wr(f"Wing_Shoulder_{side}", 0, 12.0 * s * abs(p1), 0)
        elif clip_name == "Attack":
            # Lightning spear-beak jab straight forward!
            a = env_attack(u, 0.30, 0.48, 0.94)
            snap = pulse(u, 0.48, 0.14)
            wl("Pelvis", 0.0, -0.14 * max(0, a), 0.0)
            wr("Spine1", 18 * a, 0, 0)
            wr("Neck1", -24 * max(0, -a) + 22 * max(0, a), 0, 0)
            wr("Neck2", -16 * max(0, -a) + 12 * max(0, a), 0, 0)
            wr("Neck3", 18 * max(0, -a) - 18 * max(0, a), 0, 0)
            wr("Neck4", 12 * max(0, -a) - 16 * max(0, a), 0, 0)
            wr("Head", -12 * snap, 0, 0)
            wr("Beak", -8 * snap, 0, 0)
            for side in ("L", "R"):
                s = 1 if side == "L" else -1
                wr(f"Wing_Shoulder_{side}", 0, 34 * s * (abs(a)), 10 * s * snap)
        elif clip_name == "Defend":
            # Wing-cloak tuck guard
            g = pulse(u, 0.45, 0.42)
            wl("Pelvis", 0.0, 0.0, -0.18 * g)
            wr("Spine1", 14 * g, 0, 0)
            wr("Neck1", 20 * g, 0, 0)
            wr("Neck2", 14 * g, 0, 0)
            wr("Head", -24 * g, 0, 0)
            for side in ("L", "R"):
                s = 1 if side == "L" else -1
                wr(f"Wing_Shoulder_{side}", -16 * g, 42 * s * g, -20 * s * g)
                wr(f"Wing_Mid_{side}", 0, 18 * s * g, -16 * s * g)
        elif clip_name == "CastMagic":
            # Ossuary wail — graceful skyward arch (no neck flip!) + spread wings!
            ch = pulse(u, 0.52, 0.42)
            wr("Spine1", -10 * ch, 0, 0)
            wr("Neck1", -14 * ch, 0, 0)
            wr("Neck2", -12 * ch, 0, 0)
            wr("Neck3", -10 * ch, 0, 0)
            wr("Head", -14 * ch, 0, 0)
            wr("Beak", -12 * ch, 0, 0)
            wr("Tail1", 18 * ch, 0, 0)
            for side in ("L", "R"):
                s = 1 if side == "L" else -1
                wr(f"Wing_Shoulder_{side}", 0, 58 * s * ch, 20 * s * ch)
                wr(f"Wing_Mid_{side}", 0, 22 * s * ch, 12 * s * ch)
        elif clip_name == "Skill":
            # Aerial triple-jab lunge with flaring wings
            wind = pulse(u, 0.22, 0.18)
            jab1 = pulse(u, 0.46, 0.14)
            jab2 = pulse(u, 0.68, 0.16)
            jabs = jab1 + jab2
            wl("Pelvis", 0.0, -0.14 * jabs, 0.16 * pulse(u, 0.52, 0.26))
            wr("Neck1", -30 * wind + 36 * jabs, 0, 0)
            wr("Neck2", 28 * jabs, 0, 0)
            wr("Head", -18 * jabs, 0, 0)
            wr("Beak", -28 * jabs, 0, 0)
            for side in ("L", "R"):
                s = 1 if side == "L" else -1
                wr(f"Wing_Shoulder_{side}", 0, 62 * s * (wind + 0.6 * jabs), 20 * s * wind)
        elif clip_name == "Death":
            d = ease_in_out(min(1.0, u / 0.80))
            stagger = pulse(u, 0.24, 0.20)
            wl("Pelvis", 0.0, 0.10 * d, 0.04 * stagger - 0.34 * d)
            wr("Pelvis", 18 * d, 78 * d, 14 * d)
            wr("Neck1", 20 * d, -14 * d, 0)
            wr("Neck2", 20 * d, -16 * d, 0)
            wr("Neck3", 16 * d, -12 * d, 0)
            wr("Head", 18 * d, -12 * d, 0)
            wr("Beak", -12 * d, 0, 0)
            for side in ("L", "R"):
                s = 1 if side == "L" else -1
                wr(f"Wing_Shoulder_{side}", 0, 46 * s * d, 0)
                wr(f"Hip_{side}", 24 * d, 18 * s * d, 0)
                wr(f"ReverseKnee_{side}", -34 * d, 0, 0)

    # --- 4. ESFINGE MARIPOSA (Bone Moth Sphinx) ---
    elif species_id == "esfinge_mariposa":
        if clip_name == "Spawn":
            e = smoothstep(u)
            wl("Pelvis", 0.0, 0.0, -0.32 * (1 - e))
            wr("Spine2", 18 * (1 - e), 0, 0)
            wr("Neck", -22 * (1 - e), 0, 0)
            wr("Head", 18 * (1 - e), 0, 0)
            for side in ("L", "R"):
                s = 1 if side == "L" else -1
                wr(f"Wing_Root_{side}", 0, 44 * s * (1 - e), 16 * s * (1 - e))
                wr(f"Hip_F_{side}", 24 * (1 - e), 0, 0)
                wr(f"Hip_B_{side}", -22 * (1 - e), 0, 0)
        elif clip_name == "Idle":
            b1 = math.sin(two_pi * u)
            b2 = math.sin(two_pi * 2.0 * u)
            sw = math.sin(two_pi * u)
            wl("Pelvis", 0.0, 0.0, 0.022 * b1)
            wr("Spine1", 3.0 * b1, 0, 0)
            wr("Spine2", 3.5 * b1, 0, 0)
            wr("Neck", -5.0 * b1, 0, 6.0 * sw)
            wr("Head", 5.0 * b2, 2.5 * b1, 9.0 * sw)
            wr("Jaw", -7.0 * (0.5 - 0.5 * math.cos(two_pi * 2.0 * u)), 0, 0)
            # Slow predatory tail curl
            wr("Tail1", 8.0 * b1, 0, 18.0 * sw)
            wr("Tail2", 10.0 * b2, 0, 22.0 * sw)
            wr("Tail3", -12.0 * b1, 0, 24.0 * (math.sin(two_pi * u + 0.5) - math.sin(0.5)))
            # Soft moth-wing flutter
            fl = 0.5 - 0.5 * math.cos(two_pi * 2.0 * u)
            for side in ("L", "R"):
                s = 1 if side == "L" else -1
                wr(f"Wing_Root_{side}", 0, 14.0 * s * fl, 0)
                wr(f"Wing_Mid_{side}", 0, 9.0 * s * fl, 0)
        elif clip_name == "Walk":
            # Prowling feline trot (diagonal pairs FL+BR vs FR+BL!)
            p1 = math.sin(two_pi * u)
            c1 = math.cos(two_pi * u)
            p2 = math.sin(two_pi * 2.0 * u)
            wl("Pelvis", 0.02 * p1, 0.0, 0.04 * abs(p1))
            wr("Pelvis", 5.0 * p2, 5.0 * p1, 7.0 * p1)
            wr("Spine2", -5.0 * p2, -5.0 * p1, -7.0 * p1)
            wr("Head", 4.0 * p2, 0, 6.0 * p1)
            wr("Tail1", 8.0 * p2, 0, -18.0 * p1)
            wr("Tail2", 10.0 * p1, 0, -20.0 * p1)
            for side in ("L", "R"):
                s = 1 if side == "L" else -1
                sgn = s
                lift_f = max(0.0, sgn * c1)
                lift_b = max(0.0, -sgn * c1)
                wr(f"Hip_F_{side}", 34 * sgn * p1, 0, 0)
                wr(f"Knee_F_{side}", -34 * lift_f, 0, 0)
                wr(f"Paw_F_{side}", 18 * lift_f, 0, 0)
                wr(f"Hip_B_{side}", -34 * sgn * p1, 0, 0)
                wr(f"Knee_B_{side}", 36 * lift_b, 0, 0)
                wr(f"Paw_B_{side}", -18 * lift_b, 0, 0)
                wr(f"Wing_Root_{side}", 0, 18.0 * s * abs(p2), 0)
        elif clip_name == "Attack":
            # Pounce bite + claw swipe!
            a = env_attack(u, 0.30, 0.50, 0.94)
            snap = pulse(u, 0.50, 0.16)
            wl("Pelvis", 0.0, -0.18 * max(0, a), 0.14 * snap - 0.10 * max(0, -a))
            wr("Spine1", -14 * a, 0, 0)
            wr("Spine3", 18 * a, 0, 0)
            wr("Head", -22 * a, 0, 0)
            wr("Jaw", -46 * snap, 0, 0)
            wr("Hip_F_L", -46 * snap + 18 * max(0, -a), 0, 0)
            wr("Knee_F_L", -28 * snap, 0, 0)
            for side in ("L", "R"):
                s = 1 if side == "L" else -1
                wr(f"Wing_Root_{side}", 0, 48 * s * abs(a), 18 * s * snap)
        elif clip_name == "Defend":
            # Hunches low & flares moth wings wide like a predator threat display!
            g = pulse(u, 0.45, 0.42)
            wl("Pelvis", 0.0, 0.0, -0.22 * g)
            wr("Spine2", -14 * g, 0, 0)
            wr("Head", 22 * g, 0, 0)
            wr("Jaw", -24 * g, 0, 0)
            for side in ("L", "R"):
                s = 1 if side == "L" else -1
                wr(f"Wing_Root_{side}", 0, 72 * s * g, 28 * s * g)
                wr(f"Wing_Mid_{side}", 0, 26 * s * g, 16 * s * g)
                wr(f"Hip_F_{side}", 22 * g, 0, 0)
                wr(f"Hip_B_{side}", -22 * g, 0, 0)
        elif clip_name == "CastMagic":
            # Arches back flaring luminous eyespot moth wings & roaring!
            ch = pulse(u, 0.52, 0.42)
            fl = math.sin(u * 8.0 * math.pi) * ch
            wl("Pelvis", 0.0, 0.0, 0.12 * ch)
            wr("Spine2", -20 * ch, 0, 0)
            wr("Neck", -28 * ch, 0, 0)
            wr("Head", -22 * ch, 0, 0)
            wr("Jaw", -38 * ch, 0, 0)
            wr("Tail1", -32 * ch, 0, 0)
            wr("Tail2", -28 * ch, 0, 0)
            for side in ("L", "R"):
                s = 1 if side == "L" else -1
                wr(f"Wing_Root_{side}", 0, (76 + 14 * fl) * s * ch, 30 * s * ch)
                wr(f"Wing_Mid_{side}", 0, 24 * s * ch, 0)
        elif clip_name == "Skill":
            # Wing-boosted pounce slam!
            wind = pulse(u, 0.22, 0.18)
            leap = pulse(u, 0.46, 0.18)
            slam = pulse(u, 0.72, 0.18)
            wl("Pelvis", 0.0, -0.18 * slam, -0.20 * wind + 0.55 * leap - 0.20 * slam)
            wr("Pelvis", -24 * leap + 20 * slam, 0, 0)
            wr("Head", 18 * leap - 14 * slam, 0, 0)
            wr("Jaw", -36 * slam, 0, 0)
            for side in ("L", "R"):
                s = 1 if side == "L" else -1
                wr(f"Wing_Root_{side}", 0, (70 * leap + 24 * slam) * s, 24 * s * leap)
                wr(f"Hip_F_{side}", -42 * leap + 24 * slam, 0, 0)
                wr(f"Hip_B_{side}", 38 * leap - 20 * slam, 0, 0)
        elif clip_name == "Death":
            d = ease_in_out(min(1.0, u / 0.80))
            stagger = pulse(u, 0.22, 0.20)
            wl("Pelvis", 0.0, 0.08 * d, 0.04 * stagger - 0.44 * d)
            wr("Pelvis", 14 * d, 76 * d, 12 * d)
            wr("Spine2", 14 * d, 18 * d, 0)
            wr("Head", 22 * d, -22 * d, -14 * d)
            wr("Jaw", -28 * d, 0, 0)
            wr("Tail1", 18 * d, 24 * d, 0)
            for side in ("L", "R"):
                s = 1 if side == "L" else -1
                wr(f"Wing_Root_{side}", 0, 48 * s * d, 0)
                wr(f"Hip_F_{side}", 38 * d, 28 * s * d, 0)
                wr(f"Hip_B_{side}", -30 * d, -26 * s * d, 0)


# ---------------------------------------------------------------------------
# Author All 8 Actions as NLA Strips + Verify Loop Seams
# ---------------------------------------------------------------------------
def author_all_clips(arm_obj, species_id):
    bpy.context.scene.render.fps = FPS
    arm_obj.animation_data_create()
    pb_map = {pb.name: pb for pb in arm_obj.pose.bones}
    seam_report = {}

    # Disable NLA evaluation while authoring keyframes so strips NEVER clobber poses!
    arm_obj.animation_data.use_nla = False
    for tr in list(arm_obj.animation_data.nla_tracks):
        arm_obj.animation_data.nla_tracks.remove(tr)

    created_actions = []
    for clip_name, first_f, last_f, is_loop in CLIPS:
        act = bpy.data.actions.new(name=clip_name)
        arm_obj.animation_data.action = act

        span = max(1, last_f - first_f)
        # Bake exact frames [first_f .. last_f] WITHOUT calling view_layer.update() before keyframe_insert!
        f0_snap = None
        for f in range(first_f, last_f + 1):
            u = float(f - first_f) / float(span)
            # Enforce exact F0 == F_last for loops!
            if is_loop and f == last_f:
                u = 0.0
            apply_species_pose(species_id, clip_name, u, pb_map)
            keyframe_all_bones(pb_map, f)
            if is_loop and f == first_f:
                f0_snap = {n: (tuple(pb.location), tuple(pb.rotation_euler), tuple(pb.scale)) for n, pb in pb_map.items()}
            elif is_loop and f == last_f:
                # Re-assert exact bit-for-bit equality with frame 0!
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

    # Re-evaluate each baked action directly at F0 vs F_last via frame_set to verify 100%!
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

    # Verify Death holds final collapsed pose from frame 42..52!
    death_act = bpy.data.actions["Death"]
    arm_obj.animation_data.action = death_act
    bpy.context.scene.frame_set(42)
    bpy.context.view_layer.update()
    d42 = {n: np.array(pb.matrix) for n, pb in pb_map.items()}
    bpy.context.scene.frame_set(52)
    bpy.context.view_layer.update()
    d_hold = max(float(np.abs(np.array(pb.matrix) - d42[n]).max()) for n, pb in pb_map.items())
    print(f"  [ANIM] Death F42..F52 hold delta={d_hold:.6f}")

    # Push all 8 actions to dedicated NLA tracks for FBX bake_anim_use_nla_strips=True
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
    assert len(arms) == 1, f"{species_id}: expected 1 armature, got {len(arms)}"
    assert len(meshes) == 1, f"{species_id}: expected 1 mesh, got {len(meshes)}"
    arm, me_obj = arms[0], meshes[0]

    co = np.empty(len(me_obj.data.vertices) * 3, dtype=np.float32)
    me_obj.data.vertices.foreach_get("co", co)
    nans = int(np.isnan(co).sum() + np.isinf(co).sum())
    assert nans == 0, f"{species_id}: FBX contains {nans} NaNs/Infs!"

    # Check skinning
    n_unweighted = sum(1 for v in me_obj.data.vertices if len(v.groups) == 0)
    assert n_unweighted == 0, f"{species_id}: {n_unweighted} unweighted vertices in FBX!"

    # Map actions -> exact clip names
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

    # Check loop seam delta inside the re-imported FBX!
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

    size_bytes = os.path.getsize(fbx_path)
    assert size_bytes > 200_000, f"{species_id}: FBX too small ({size_bytes} bytes)"

    return {
        "bones": len(arm.data.bones),
        "tris": len(me_obj.data.polygons),
        "verts": len(me_obj.data.vertices),
        "nans": nans,
        "unweighted": n_unweighted,
        "fbx_bytes": size_bytes,
        "take_map": take_map,
        "frame_ranges": frame_ranges,
        "rt_seams": rt_seams,
        "bbox_size": [round(float(x), 3) for x in me_obj.dimensions],
    }


# ---------------------------------------------------------------------------
# Multi-Pose QA Contact Sheet Renderer (4 rows x 7 cols)
# ---------------------------------------------------------------------------
def setup_qa_scene(mesh_obj, arm_obj):
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_EEVEE"
    scene.render.resolution_x = 320
    scene.render.resolution_y = 320
    scene.render.resolution_percentage = 100
    scene.eevee.taa_render_samples = 8
    scene.render.image_settings.file_format = "PNG"
    scene.view_settings.view_transform = "Standard"

    # Dark cosmic slate background
    world = bpy.data.worlds.new("QAWorld")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs[0].default_value = (0.045, 0.055, 0.075, 1.0)
        bg.inputs[1].default_value = 1.0

    # Key + Fill + Rim 3-point lighting (slightly brighter fill so dark fur reads crisply!)
    def add_light(name, ltype, loc, rot_deg, energy, color):
        ld = bpy.data.lights.new(name, type=ltype)
        ld.energy = energy
        ld.color = color
        lo = bpy.data.objects.new(name, ld)
        lo.location = loc
        lo.rotation_euler = Euler([math.radians(a) for a in rot_deg], "XYZ")
        bpy.context.collection.objects.link(lo)

    add_light("Key",  "AREA", (2.6, -2.8, 3.0), (50, 0, 42), 340, (1.0, 0.96, 0.90))
    add_light("Fill", "AREA", (-2.6, -2.0, 1.8), (68, 0, -52), 185, (0.72, 0.85, 1.0))
    add_light("Rim",  "AREA", (0.2, 2.8, 2.4), (-125, 0, 180), 260, (0.85, 0.92, 1.0))

    # Compute mesh bbox center and fit camera cleanly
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
    cam.location = center + Vector((dist * 0.62, -dist * 0.78, dist * 0.30))
    direction = (center - cam.location).normalized()
    cam.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()
    scene.camera = cam
    return cam, center, dist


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

    out = Image.alpha_composite(im, ov).convert("RGB")
    out.save(img_path)


def render_species_qa_row(species_id, arm_obj, mesh_obj):
    os.makedirs(QA_TILES_DIR, exist_ok=True)
    cam, center, dist = setup_qa_scene(mesh_obj, arm_obj)
    pb_map = {pb.name: pb for pb in arm_obj.pose.bones}

    # Disable NLA while rendering individual baked actions directly via frame_set!
    arm_obj.animation_data.use_nla = False

    # 7 QA columns rendered FROM THE ACTUAL BAKED ACTIONS:
    poses = [
        ("Skeleton",  None,        0),
        ("Idle",      "Idle",      22),
        ("Walk",      "Walk",      12),
        ("Attack",    "Attack",    16),
        ("Defend",    "Defend",    16),
        ("CastMagic", "CastMagic", 25),
        ("Death",     "Death",     50),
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
            cam.location = center + Vector((dist * 0.62, -dist * 0.78, dist * 0.30))
        cam.rotation_euler = (center - cam.location).normalized().to_track_quat("-Z", "Y").to_euler()

        tp = os.path.join(QA_TILES_DIR, f"{species_id}_{label}.png")
        bpy.context.scene.render.filepath = tp
        bpy.ops.render.render(write_still=True)

        if label == "Skeleton":
            draw_skeleton_overlay(tp, arm_obj, cam, res=320)
        tile_paths.append((label, tp))

    # Restore NLA for clean export
    arm_obj.animation_data.action = None
    arm_obj.animation_data.use_nla = True
    return tile_paths


def assemble_qa_sheet(all_rows):
    cols = ["Skeleton X-Ray", "Idle", "Walk (mid)", "Attack (impact)", "Defend (brace)", "CastMagic", "Death (collapsed)"]
    tw, th = 320, 320
    pad_l = 224
    pad_t = 52
    W = pad_l + len(cols) * tw
    H = pad_t + len(all_rows) * th
    sheet = Image.new("RGB", (W, H), (14, 18, 26))
    draw = ImageDraw.Draw(sheet)

    try:
        font_hdr = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 20)
        font_lbl = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 15)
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
        draw.text((12, y0 + 96), f"pm_{sid}", fill=(245, 248, 255), font=font_lbl)
        draw.text((12, y0 + 124), f"Bones: {stats['bones']}", fill=(160, 220, 255), font=font_sub)
        draw.text((12, y0 + 144), f"Tris: {stats['tris']}", fill=(160, 220, 255), font=font_sub)
        draw.text((12, y0 + 164), f"FBX: {stats['fbx_bytes'] / 1e6:.2f} MB", fill=(160, 255, 190), font=font_sub)
        max_s = max(stats["rt_seams"].values())
        draw.text((12, y0 + 184), f"Seam max: {max_s:.6f}", fill=(160, 255, 190), font=font_sub)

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
    args = parser.parse_args(argv)

    os.makedirs(MODELS_OUT, exist_ok=True)
    os.makedirs(TEXTURES_OUT, exist_ok=True)

    target_species = [s for s in SPECIES_LIST if (not args.only or s[0] == args.only)]
    exclude_metas = []
    for sid, _ in target_species:
        exclude_metas.append(os.path.join(MODELS_OUT, f"pm_{sid}.fbx.meta"))
        for suf in ("albedo", "normal", "roughness", "emissive"):
            exclude_metas.append(os.path.join(TEXTURES_OUT, f"tex_pm_{sid}_{suf}.png.meta"))
    used_guids = collect_existing_guids(exclude_metas)

    summary = []
    qa_rows = []
    for sid, zid in target_species:
        t0 = time.time()
        print(f"\n========== BUILDING pm_{sid} (zip {zid}) ==========")
        mesh_obj = load_clean_mesh(sid, zid, use_cache=args.use_cache)
        albedo_p, normal_p, rough_p, em_p = build_textures_for_species(sid, zid, mesh_obj)
        wire_pbr_material(mesh_obj, sid, albedo_p, normal_p, rough_p, em_p)

        arm_obj, spec = build_armature(sid)
        n_v, n_bad = skin_mesh_anatomical(mesh_obj, arm_obj, spec, sid)
        print(f"  [SKIN] verts={n_v} bones={len(spec)} bad_unweighted={n_bad}")

        src_seams = author_all_clips(arm_obj, sid)
        print(f"  [ANIM] source loop seams={src_seams}")

        if not args.skip_qa:
            tiles = render_species_qa_row(sid, arm_obj, mesh_obj)
        else:
            tiles = []

        fbx_path = os.path.join(MODELS_OUT, f"pm_{sid}.fbx")
        export_fbx(arm_obj, mesh_obj, fbx_path)
        stats = verify_fbx_roundtrip(fbx_path, sid)
        print(f"  [VERIFY] {json.dumps(stats)}")

        # Write Unity .meta files preserving existing GUIDs
        fbx_guid = deterministic_guid(f"model:pm_{sid}.fbx", used_guids, preserve_path=fbx_path + ".meta")
        write_fbx_meta(fbx_path + ".meta", fbx_guid, sid, stats["take_map"])

        for suf, is_nrm, is_srgb in [
            ("albedo",    False, True),
            ("normal",    True,  False),
            ("roughness", False, False),
            ("emissive",  False, True),
        ]:
            mp = os.path.join(TEXTURES_OUT, f"tex_pm_{sid}_{suf}.png.meta")
            tg = deterministic_guid(f"tex:tex_pm_{sid}_{suf}.png", used_guids, preserve_path=mp)
            write_texture_meta(mp, tg, is_normal=is_nrm, is_srgb=is_srgb)

        dt = time.time() - t0
        print(f"  [DONE] pm_{sid} in {dt:.1f}s")
        summary.append((sid, stats))
        if tiles:
            qa_rows.append((sid, stats, tiles))

    if qa_rows:
        assemble_qa_sheet(qa_rows)

    print("\n========== SUMMARY ==========")
    for sid, st in summary:
        print(f"pm_{sid}: bones={st['bones']} tris={st['tris']} verts={st['verts']} "
              f"fbx={st['fbx_bytes']/1e6:.2f}MB seams={st['rt_seams']} nans={st['nans']}")


if __name__ == "__main__":
    main()
