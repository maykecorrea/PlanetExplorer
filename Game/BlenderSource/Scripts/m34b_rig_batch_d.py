"""
Map 4 (Nó-Zero) Wave-2 Rig, PBR, 8-Clip Animation & Portrait Pipeline — Batch D
Species:
  1. pm_orbe_mobius      (zip  6, Elite,  Floating3D 1.15m, 26 bones, extracted ice-blue iris emissive)
  2. pm_arco_ciclope     (zip  8, Normal, Grounded,         28 bones, extracted violet iris emissive)
  3. pm_polipo_acustico  (zip 11, Normal, Hovering 0.55m,   29 bones, extracted cyan-pearl dish emissive)
  4. pm_farol_abissal    (zip 14, Normal, Grounded,         27 bones, native texture_emissive.png)

Usage (Blender 4.0.2):
  blender --background --python Game/BlenderSource/Scripts/m34b_rig_batch_d.py -- [--use-cache] [--only <id>] [--skip-qa]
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
# Paths & Constants
# ---------------------------------------------------------------------------
REPO_ROOT = "/home/antigravity/maykecorrea/PlanetExplorer"
SCRATCH_ROOT = "/home/antigravity/.gemini/jetski/brain/v1/default/jetski_remote_agents_3p_devbox/983b108c-e908-451b-a069-fa2ba65ec636"
EXTRACTED_DIR = "/tmp/m34b_drive/extracted"
CACHE_DIR = os.path.join(SCRATCH_ROOT, "scratch/m34b_rig_d_cache")
PORTRAITS_DIR = os.path.join(SCRATCH_ROOT, "scratch/m34b_monsters/raw_portraits")
QA_OUT = os.path.join(SCRATCH_ROOT, "m34b_rig_d_qa.png")
QA_TILES_DIR = os.path.join(CACHE_DIR, "qa_tiles")

MODELS_OUT = os.path.join(REPO_ROOT, "Game/Assets/Resources/Models/PlanetaryMonsters")
TEXTURES_OUT = os.path.join(REPO_ROOT, "Game/Assets/Resources/Textures/PlanetaryMonsters")
SPACE_FBX_META = os.path.join(REPO_ROOT, "Game/Assets/Resources/Models/SpaceMonsters/sm_alien_fish.fbx.meta")
SPACE_TEX_META_ALBEDO = os.path.join(REPO_ROOT, "Game/Assets/Resources/Textures/SpaceMonsters/tex_sm_alien_fish_albedo.png.meta")
SPACE_TEX_META_NORMAL = os.path.join(REPO_ROOT, "Game/Assets/Resources/Textures/SpaceMonsters/tex_sm_alien_fish_normal.png.meta")

FPS = 30
TARGET_TRIS = 17850
TEX_SIZE = 1024
GUID_PREFIX = "pm_m34b_d:"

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

# (species_short_id, zip_id, expected_bones)
SPECIES_LIST = [
    ("orbe_mobius",     6,  26),
    ("arco_ciclope",    8,  28),
    ("polipo_acustico", 11, 29),
    ("farol_abissal",   14, 27),
]


# ---------------------------------------------------------------------------
# GUID & .meta Utilities (zero collisions against ALL Game/Assets/**/*.meta)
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
        h = hashlib.sha256(f"{GUID_PREFIX}clip_id:{seed}:{i}".encode("utf-8")).digest()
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
# PBR 1024x1024 Extraction + 3D-UV Selective Emissive Baking
# ---------------------------------------------------------------------------
def rasterize_3d_mask_to_uv(mesh_obj, size, mask_fn, blur_radius=2.2):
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
    if blur_radius > 0:
        out_img = out_img.filter(ImageFilter.GaussianBlur(radius=blur_radius))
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

    # 4. Emissive (1024x1024 RGB sRGB)
    em_path = os.path.join(TEXTURES_OUT, f"tex_pm_{species_id}_emissive.png")
    if species_id == "farol_abissal":
        real_em = os.path.join(EXTRACTED_DIR, str(zip_id), "texture_emissive.png")
        em_img = Image.open(real_em).convert("RGB").resize((TEX_SIZE, TEX_SIZE), Image.Resampling.LANCZOS)
        em_arr = np.asarray(em_img, dtype=np.float32) / 255.0
        nz_pct = float((em_arr.max(axis=2) > 0.05).mean() * 100.0)
        print(f"  [EMISSIVE] {species_id} (NATIVE): active_glow_pixels={nz_pct:.2f}%")
        em_img.save(em_path, optimize=True)
    else:
        alb = np.asarray(albedo_img, dtype=np.float32) / 255.0
        r, g, b = alb[:, :, 0], alb[:, :, 1], alb[:, :, 2]
        lum = 0.299 * r + 0.587 * g + 0.114 * b

        if species_id == "orbe_mobius":
            # Giant central ice-blue eye iris facing -Y around (-0.03, -0.51, 1.04)
            def iris_zone(co):
                d = np.linalg.norm(co - np.array([-0.03, -0.52, 1.02]), axis=1)
                in_front = (co[:, 1] < -0.35).astype(np.float32)
                return np.clip(1.0 - (d - 0.14) / 0.16, 0.0, 1.0) * in_front

            m_iris = rasterize_3d_mask_to_uv(mesh_obj, TEX_SIZE, iris_zone, blur_radius=2.0)
            # Ice-blue iris ring: cool chroma (b > r) and mid-to-bright luminance, excluding dark pupil & outer flesh
            cool = np.clip((b - r + 0.02) / 0.14, 0.0, 1.0)
            cool_g = np.clip((g - r + 0.01) / 0.12, 0.0, 1.0)
            iris_band = np.clip((lum - 0.16) / 0.22, 0.0, 1.0) * np.clip((0.96 - lum) / 0.22, 0.0, 1.0)
            # Soft sclera rim catchlight on bright cool whites inside the eye
            core_glow = np.clip((b - r - 0.04) / 0.16, 0.0, 1.0) * np.clip((lum - 0.14) / 0.20, 0.0, 1.0)
            em = np.zeros_like(alb)
            em += (m_iris * (0.65 * cool * cool_g * iris_band + 0.90 * core_glow))[:, :, None] * np.array([0.42, 0.90, 1.00]) * 1.15
            # Faint pale ice shimmer along the iris outer ring
            rim = m_iris * np.clip((lum - 0.62) / 0.30, 0.0, 1.0) * np.clip((b - r + 0.05) / 0.12, 0.0, 1.0)
            em += rim[:, :, None] * np.array([0.62, 0.92, 1.00]) * 0.28

        elif species_id == "arco_ciclope":
            # Single giant purple/violet eye under fleshy dome at (0.0, -0.56, 1.35)
            def eye_zone(co):
                d = np.linalg.norm(co - np.array([0.0, -0.58, 1.34]), axis=1)
                in_front = (co[:, 1] < -0.51).astype(np.float32)
                return np.clip(1.0 - (d - 0.08) / 0.11, 0.0, 1.0) * in_front

            m_eye = rasterize_3d_mask_to_uv(mesh_obj, TEX_SIZE, eye_zone, blur_radius=1.5)
            # Violet chroma strictly inside the darker glossy eye lens (zero pink brow spill!)
            violet = np.clip(((r * 0.6 + b * 1.4) * 0.5 - g - 0.04) / 0.16, 0.0, 1.0)
            lens_dark = np.clip((0.46 - lum) / 0.24, 0.0, 1.0) * np.clip((lum - 0.03) / 0.08, 0.0, 1.0)
            vivid_sig = m_eye * lens_dark * np.clip(0.35 + violet * 1.25, 0.0, 1.0)
            em = np.zeros_like(alb)
            em += vivid_sig[:, :, None] * np.array([0.72, 0.34, 1.00]) * 1.10
            # Crisp inner violet specular ring inside the lens
            ring = m_eye * np.clip((lum - 0.22) / 0.22, 0.0, 1.0) * np.clip((0.52 - lum) / 0.18, 0.0, 1.0) * violet
            em += ring[:, :, None] * np.array([0.90, 0.56, 1.00]) * 0.72

        elif species_id == "polipo_acustico":
            # Forward-facing ribbed acoustic dish diaphragm at (0.008, -0.566, 1.36)
            def dish_zone(co):
                dx = co[:, 0] - 0.0
                dz = co[:, 2] - 1.38
                r_xz = np.sqrt(dx * dx + dz * dz)
                in_front = (co[:, 1] < -0.50).astype(np.float32)
                return np.clip(1.0 - (r_xz - 0.18) / 0.18, 0.0, 1.0) * in_front

            m_dish = rasterize_3d_mask_to_uv(mesh_obj, TEX_SIZE, dish_zone, blur_radius=2.0)
            # Crisp cyan-pearl acoustic ring (keep ribbed texture clearly readable!)
            cool_ring = np.clip((b - r + 0.01) / 0.11, 0.0, 1.0)
            pearl = np.clip((lum - 0.60) / 0.34, 0.0, 1.0)
            em = np.zeros_like(alb)
            em += (m_dish * cool_ring)[:, :, None] * np.array([0.24, 0.88, 1.00]) * 0.92
            em += (m_dish * pearl * 0.26)[:, :, None] * np.array([0.62, 0.95, 1.00]) * 0.65

        em = np.clip(em, 0.0, 1.0)
        nz_pct = float((em.max(axis=2) > 0.05).mean() * 100.0)
        print(f"  [EMISSIVE] {species_id} (EXTRACTED): active_glow_pixels={nz_pct:.2f}%")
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
    em_str = {"farol_abissal": 1.70, "polipo_acustico": 1.35, "arco_ciclope": 1.65, "orbe_mobius": 1.85}.get(species_id, 1.65)
    bsdf.inputs["Emission Strength"].default_value = em_str


# ---------------------------------------------------------------------------
# Mesh Loading (WELD BEFORE DECIMATE, 17.5k-18k tris, 0 loose verts, 0 NaNs)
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

    os.makedirs(CACHE_DIR, exist_ok=True)
    for im in bpy.data.images:
        if im.packed_file:
            nm = im.name.lower()
            im.filepath_raw = os.path.join(CACHE_DIR, f"{species_id}_{nm}.png")
            im.file_format = "PNG"
            im.save()

    # 1. WELD BEFORE DECIMATE (C++ Weld modifier preserves per-loop UVs!)
    wm = obj.modifiers.new("WeldPre", "WELD")
    wm.merge_threshold = 1e-5
    wm.mode = "ALL"
    bpy.ops.object.modifier_apply(modifier=wm.name)

    # 2. DECIMATE COLLAPSE -> TARGET_TRIS
    welded_tris = len(obj.data.polygons)
    mod = obj.modifiers.new("Decimate", "DECIMATE")
    mod.decimate_type = "COLLAPSE"
    mod.ratio = float(TARGET_TRIS) / max(1, welded_tris)
    mod.use_collapse_triangulate = True
    bpy.ops.object.modifier_apply(modifier=mod.name)

    # Strip loose unused vertices
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bm.verts.ensure_lookup_table()
    loose_v = [v for v in bm.verts if len(v.link_faces) == 0]
    if loose_v:
        bmesh.ops.delete(bm, geom=loose_v, context="VERTS")
    bm.to_mesh(obj.data)
    bm.free()

    # Clamp strictly into [17500, 18000]
    final_tris = len(obj.data.polygons)
    if final_tris > 18000:
        mod2 = obj.modifiers.new("Decimate2", "DECIMATE")
        mod2.decimate_type = "COLLAPSE"
        mod2.ratio = 17900.0 / float(final_tris)
        mod2.use_collapse_triangulate = True
        bpy.ops.object.modifier_apply(modifier=mod2.name)
    assert 17500 <= len(obj.data.polygons) <= 18000, f"{species_id}: tris={len(obj.data.polygons)} outside [17500, 18000]!"

    # Re-ground min Z to 0.0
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
# Skeleton Specs (EXACT requested bone counts, measured from real meshes)
# Tuple: (name, parent, head_xyz, tail_xyz, use_deform, zone_tag)
# ---------------------------------------------------------------------------
def get_skeleton_spec(species_id):
    # 1. pm_orbe_mobius — EXACTLY 26 bones
    if species_id == "orbe_mobius":
        bones = [
            ("Root",          None,            (0.00,  0.00, 0.00), (0.00,  0.00, 0.22), False, "root"),
            ("Core",          "Root",          (0.00,  0.00, 0.96), (0.00,  0.00, 1.12), True,  "core"),
            # Giant central eye assembly (3 bones)
            ("EyeSocket",     "Core",          (-0.03, -0.20, 1.02), (-0.03, -0.42, 1.03), True,  "eye"),
            ("EyeIris",       "EyeSocket",     (-0.03, -0.42, 1.03), (-0.03, -0.54, 1.04), True,  "eye"),
            ("EyePupil",      "EyeIris",       (-0.03, -0.54, 1.04), (-0.03, -0.66, 1.04), True,  "eye"),
            # Upper twisted Möbius loop — Left (+X, 3) & Right (-X, 3) + CrownBridge (1)
            ("Loop_UL1",      "Core",          ( 0.34, -0.07, 1.04), ( 0.33,  0.07, 1.28), True,  "up_L"),
            ("Loop_UL2",      "Loop_UL1",      ( 0.33,  0.07, 1.28), ( 0.33,  0.17, 1.54), True,  "up_L"),
            ("Loop_UL3",      "Loop_UL2",      ( 0.33,  0.17, 1.54), ( 0.16,  0.08, 1.78), True,  "up_L"),
            ("Loop_UR1",      "Core",          (-0.27, -0.18, 1.04), (-0.27, -0.36, 1.28), True,  "up_R"),
            ("Loop_UR2",      "Loop_UR1",      (-0.27, -0.36, 1.28), (-0.26, -0.25, 1.54), True,  "up_R"),
            ("Loop_UR3",      "Loop_UR2",      (-0.26, -0.25, 1.54), (-0.12, -0.08, 1.78), True,  "up_R"),
            ("MobiusCrown",   "Loop_UL3",      ( 0.04,  0.00, 1.76), ( 0.04,  0.00, 1.90), True,  "crown"),
            # Lower twisted Möbius loop — Left (+X, 3) & Right (-X, 3) + Front/Back bridges (2)
            ("Loop_LL1",      "Core",          ( 0.40, -0.22, 0.86), ( 0.43, -0.35, 0.58), True,  "lo_L"),
            ("Loop_LL2",      "Loop_LL1",      ( 0.43, -0.35, 0.58), ( 0.35, -0.22, 0.34), True,  "lo_L"),
            ("Loop_LL3",      "Loop_LL2",      ( 0.35, -0.22, 0.34), ( 0.24, -0.12, 0.20), True,  "lo_L"),
            ("Loop_LR1",      "Core",          (-0.29, -0.02, 0.86), (-0.35,  0.03, 0.58), True,  "lo_R"),
            ("Loop_LR2",      "Loop_LR1",      (-0.35,  0.03, 0.58), (-0.32, -0.06, 0.34), True,  "lo_R"),
            ("Loop_LR3",      "Loop_LR2",      (-0.32, -0.06, 0.34), (-0.22, -0.10, 0.20), True,  "lo_R"),
            ("MobiusCross_F", "Core",          ( 0.00, -0.32, 0.58), ( 0.00, -0.52, 0.40), True,  "cross_f"),
            ("MobiusCross_B", "Core",          ( 0.00,  0.28, 0.54), ( 0.00,  0.50, 0.36), True,  "cross_b"),
            # Trailing lower fins (3 pairs = 6 bones)
            ("Fin_L1",        "Loop_LL3",      ( 0.38, -0.10, 0.26), ( 0.42, -0.12, 0.14), True,  "fin_L"),
            ("Fin_L2",        "Fin_L1",        ( 0.42, -0.12, 0.14), ( 0.38, -0.08, 0.04), True,  "fin_L"),
            ("Fin_C1",        "MobiusCross_F", ( 0.02, -0.12, 0.26), ( 0.02, -0.10, 0.14), True,  "fin_C"),
            ("Fin_C2",        "Fin_C1",        ( 0.02, -0.10, 0.14), ( 0.02, -0.06, 0.03), True,  "fin_C"),
            ("Fin_R1",        "Loop_LR3",      (-0.30, -0.16, 0.26), (-0.30, -0.18, 0.14), True,  "fin_R"),
            ("Fin_R2",        "Fin_R1",        (-0.30, -0.18, 0.14), (-0.28, -0.14, 0.04), True,  "fin_R"),
        ]
        assert len(bones) == 26, f"Expected 26 bones for orbe_mobius, got {len(bones)}"
        return bones

    # 2. pm_arco_ciclope — EXACTLY 28 bones
    if species_id == "arco_ciclope":
        bones = [
            ("Root",      None,       ( 0.00,  0.00, 0.00), ( 0.00,  0.00, 0.28), False, "root"),
            ("Pelvis",    "Root",     ( 0.00,  0.10, 1.18), ( 0.00,  0.00, 1.38), True,  "core"),
            ("Spine1",    "Pelvis",   ( 0.00,  0.00, 1.38), ( 0.00, -0.14, 1.50), True,  "core"),
            ("Spine2",    "Spine1",   ( 0.00, -0.14, 1.50), ( 0.00, -0.28, 1.48), True,  "core"),
            ("DomeTop",   "Spine1",   ( 0.00, -0.02, 1.56), ( 0.00, -0.03, 1.88), True,  "dome"),
            ("BrowRidge", "Spine2",   ( 0.00, -0.32, 1.52), ( 0.00, -0.56, 1.58), True,  "brow"),
            ("EyeSocket", "Spine2",   ( 0.00, -0.32, 1.35), ( 0.00, -0.52, 1.35), True,  "eye"),
            ("EyeIris",   "EyeSocket",( 0.00, -0.52, 1.35), ( 0.00, -0.68, 1.35), True,  "eye"),
        ]
        for side, s in [("L", 1.0), ("R", -1.0)]:
            bones += [
                # Front stilt (5 bones)
                (f"Hip_F_{side}",   "Spine2",         (0.28*s, -0.33, 1.11), (0.42*s, -0.26, 0.83), True, f"fleg_{side}"),
                (f"Knee_F_{side}",  f"Hip_F_{side}",  (0.42*s, -0.26, 0.83), (0.45*s, -0.33, 0.56), True, f"fleg_{side}"),
                (f"Shin_F_{side}",  f"Knee_F_{side}", (0.45*s, -0.33, 0.56), (0.40*s, -0.44, 0.24), True, f"fleg_{side}"),
                (f"Ankle_F_{side}", f"Shin_F_{side}", (0.40*s, -0.44, 0.24), (0.39*s, -0.49, 0.06), True, f"fleg_{side}"),
                (f"Foot_F_{side}",  f"Ankle_F_{side}",(0.39*s, -0.49, 0.06), (0.39*s, -0.62, 0.02), True, f"fleg_{side}"),
                # Back stilt (5 bones)
                (f"Hip_B_{side}",   "Pelvis",         (0.28*s,  0.37, 1.10), (0.37*s,  0.30, 0.82), True, f"bleg_{side}"),
                (f"Knee_B_{side}",  f"Hip_B_{side}",  (0.37*s,  0.30, 0.82), (0.40*s,  0.35, 0.56), True, f"bleg_{side}"),
                (f"Shin_B_{side}",  f"Knee_B_{side}", (0.40*s,  0.35, 0.56), (0.39*s,  0.45, 0.22), True, f"bleg_{side}"),
                (f"Ankle_B_{side}", f"Shin_B_{side}", (0.39*s,  0.45, 0.22), (0.40*s,  0.37, 0.06), True, f"bleg_{side}"),
                (f"Foot_B_{side}",  f"Ankle_B_{side}",(0.40*s,  0.37, 0.06), (0.40*s,  0.24, 0.02), True, f"bleg_{side}"),
            ]
        assert len(bones) == 28, f"Expected 28 bones for arco_ciclope, got {len(bones)}"
        return bones

    # 3. pm_polipo_acustico — EXACTLY 29 bones (ALL 7 real tentacles × 3 bones + 8 head/dish/crest!)
    if species_id == "polipo_acustico":
        bones = [
            ("Root",         None,           ( 0.00,  0.00, 0.00), ( 0.00,  0.00, 0.26), False, "root"),
            ("Pelvis",       "Root",         ( 0.00,  0.00, 0.72), ( 0.00, -0.06, 0.94), True,  "core"),
            ("Spine",        "Pelvis",       ( 0.00, -0.06, 0.94), ( 0.00, -0.10, 1.24), True,  "core"),
            ("Head",         "Spine",        ( 0.00, -0.10, 1.24), ( 0.00, -0.16, 1.66), True,  "head"),
            ("AcousticDish", "Head",         ( 0.00, -0.34, 1.38), ( 0.00, -0.58, 1.38), True,  "dish"),
            ("DishCore",     "AcousticDish", ( 0.00, -0.56, 1.38), ( 0.00, -0.68, 1.38), True,  "dish"),
            ("Crest_L",      "Head",         ( 0.42, -0.04, 1.48), ( 0.64, -0.05, 1.56), True,  "crest_L"),
            ("Crest_R",      "Head",         (-0.42, -0.02, 1.48), (-0.64, -0.03, 1.55), True,  "crest_R"),
        ]
        # All 7 real tentacles with measured spine waypoints!
        tentacles = [
            ("FR", (-0.205, -0.343, 0.698), (-0.175, -0.348, 0.492), (-0.313, -0.540, 0.275), (-0.343, -0.588, 0.045)),
            ("FL", ( 0.203, -0.340, 0.695), ( 0.183, -0.371, 0.492), ( 0.303, -0.548, 0.280), ( 0.347, -0.582, 0.045)),
            ("L",  ( 0.339, -0.029, 0.695), ( 0.403, -0.026, 0.485), ( 0.569, -0.014, 0.285), ( 0.621,  0.002, 0.045)),
            ("BL", ( 0.229,  0.212, 0.700), ( 0.310,  0.300, 0.489), ( 0.422,  0.426, 0.259), ( 0.453,  0.466, 0.045)),
            ("B",  ( 0.000,  0.310, 0.692), ( 0.001,  0.382, 0.486), (-0.004,  0.508, 0.257), (-0.012,  0.577, 0.045)),
            ("BR", (-0.232,  0.209, 0.701), (-0.314,  0.296, 0.490), (-0.426,  0.432, 0.264), (-0.462,  0.472, 0.045)),
            ("R",  (-0.344, -0.032, 0.700), (-0.394, -0.041, 0.491), (-0.574, -0.014, 0.278), (-0.623, -0.005, 0.045)),
        ]
        for tname, p0, p1, p2, p3 in tentacles:
            bones += [
                (f"Tent_{tname}_1", "Pelvis",           p0, p1, True, f"tent_{tname}"),
                (f"Tent_{tname}_2", f"Tent_{tname}_1",  p1, p2, True, f"tent_{tname}"),
                (f"Tent_{tname}_3", f"Tent_{tname}_2",  p2, p3, True, f"tent_{tname}"),
            ]
        assert len(bones) == 29, f"Expected 29 bones for polipo_acustico, got {len(bones)}"
        return bones

    # 4. pm_farol_abissal — EXACTLY 27 bones
    if species_id == "farol_abissal":
        bones = [
            ("Root",        None,      ( 0.00,  0.00, 0.00), ( 0.00,  0.00, 0.26), False, "root"),
            ("Pelvis",      "Root",    ( 0.00,  0.00, 0.46), (-0.02,  0.00, 0.68), True,  "core"),
            ("Spire1",      "Pelvis",  (-0.02,  0.00, 0.68), (-0.02,  0.00, 0.96), True,  "spire"),
            ("Spire2",      "Spire1",  (-0.02,  0.00, 0.96), (-0.02,  0.01, 1.22), True,  "spire"),
            ("Spire3",      "Spire2",  (-0.02,  0.01, 1.22), (-0.01, -0.01, 1.42), True,  "spire"),
            ("EyeRing",     "Spire3",  (-0.01, -0.01, 1.42), ( 0.00, -0.02, 1.62), True,  "eyering"),
            ("LanternDome", "EyeRing", ( 0.00, -0.01, 1.62), ( 0.00, -0.01, 1.90), True,  "lantern"),
            # Multi-eye ring nodes (4 bones)
            ("Eye_F_L",     "EyeRing", ( 0.07, -0.18, 1.50), ( 0.10, -0.32, 1.50), True,  "eye_front"),
            ("Eye_F_R",     "EyeRing", (-0.08, -0.18, 1.50), (-0.11, -0.32, 1.50), True,  "eye_front"),
            ("Eye_Top",     "EyeRing", ( 0.00, -0.18, 1.58), ( 0.00, -0.31, 1.60), True,  "eye_front"),
            ("Eye_Low",     "EyeRing", ( 0.00, -0.18, 1.42), ( 0.00, -0.32, 1.42), True,  "eye_front"),
        ]
        # 4 splayed root legs × 4 bones = 16 bones
        legs = [
            ("FL", ( 0.25, -0.30, 0.46), ( 0.27, -0.29, 0.28), ( 0.37, -0.38, 0.06), ( 0.44, -0.45, 0.02)),
            ("FR", (-0.26, -0.30, 0.45), (-0.30, -0.28, 0.27), (-0.40, -0.34, 0.06), (-0.47, -0.39, 0.02)),
            ("BL", ( 0.25,  0.31, 0.46), ( 0.30,  0.27, 0.27), ( 0.42,  0.31, 0.05), ( 0.49,  0.35, 0.02)),
            ("BR", (-0.26,  0.30, 0.45), (-0.28,  0.29, 0.27), (-0.38,  0.39, 0.05), (-0.44,  0.44, 0.02)),
        ]
        for lname, p0, p1, p2, p3 in legs:
            bones += [
                (f"Hip_{lname}",   "Pelvis",          p0, p1, True, f"leg_{lname}"),
                (f"Knee_{lname}",  f"Hip_{lname}",    p1, p2, True, f"leg_{lname}"),
                (f"Ankle_{lname}", f"Knee_{lname}",   p2, p3, True, f"leg_{lname}"),
                (f"Foot_{lname}",  f"Ankle_{lname}",  p3, (p3[0]*1.08, p3[1]*1.08, 0.01), True, f"leg_{lname}"),
            ]
        assert len(bones) == 27, f"Expected 27 bones for farol_abissal, got {len(bones)}"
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

    if species_id == "polipo_acustico":
        ang = np.degrees(np.arctan2(y, x))
        tent_masks = {
            "tent_FR": (ang >= -150) & (ang < -90),
            "tent_FL": (ang >= -90)  & (ang < -30),
            "tent_L":  (ang >= -30)  & (ang < 22),
            "tent_BL": (ang >= 22)   & (ang < 68),
            "tent_B":  (ang >= 68)   & (ang < 112),
            "tent_BR": (ang >= 112)  & (ang < 158),
            "tent_R":  (ang >= 158)  | (ang < -150),
        }

    for j, zt in enumerate(bone_zones):
        if zt.endswith("_L") and species_id != "polipo_acustico":
            compat[x < -0.02, j] = 0.02
        elif zt.endswith("_R") and species_id != "polipo_acustico":
            compat[x > 0.02, j] = 0.02

        if species_id == "orbe_mobius":
            if zt == "eye":
                compat[(y > -0.34) | (np.abs(x) > 0.34) | (z < 0.60) | (z > 1.38), j] = 0.03
            elif zt == "up_L":
                compat[(z < 0.96) | (x < -0.04), j] = 0.04
            elif zt == "up_R":
                compat[(z < 0.96) | (x > 0.04), j] = 0.04
            elif zt == "crown":
                compat[z < 1.56, j] = 0.05
            elif zt == "lo_L":
                compat[(z > 1.04) | (x < -0.04) | (z < 0.16), j] = 0.04
            elif zt == "lo_R":
                compat[(z > 1.04) | (x > 0.04) | (z < 0.16), j] = 0.04
            elif zt == "cross_f":
                compat[(y > -0.15) | (z > 0.78) | (z < 0.22), j] = 0.05
            elif zt == "cross_b":
                compat[(y < 0.10) | (z > 0.78) | (z < 0.22), j] = 0.05
            elif zt == "fin_L":
                compat[(z > 0.32) | (x < 0.12), j] = 0.03
            elif zt == "fin_C":
                compat[(z > 0.32) | (np.abs(x) > 0.20), j] = 0.03
            elif zt == "fin_R":
                compat[(z > 0.32) | (x > -0.12), j] = 0.03

        elif species_id == "arco_ciclope":
            if zt == "eye":
                compat[(y > -0.44) | (np.abs(x) > 0.28) | (z < 1.12) | (z > 1.58), j] = 0.03
            elif zt == "brow":
                compat[(y > -0.26) | (z < 1.44), j] = 0.06
            elif zt == "dome":
                compat[z < 1.44, j] = 0.05
            elif zt.startswith("fleg_"):
                compat[(z > 1.24) | (y > 0.04), j] = 0.02
            elif zt.startswith("bleg_"):
                compat[(z > 1.24) | (y < -0.04), j] = 0.02
            elif zt == "core":
                compat[(z < 1.02) | (np.abs(x) > 0.44), j] = 0.08

        elif species_id == "polipo_acustico":
            if zt.startswith("tent_"):
                compat[z > 0.78, j] = 0.02
                compat[~tent_masks[zt], j] = 0.02
            elif zt == "dish":
                compat[(y > -0.42) | (z < 0.96), j] = 0.03
            elif zt == "crest_L":
                compat[(x < 0.38) | (z < 1.32), j] = 0.04
            elif zt == "crest_R":
                compat[(x > -0.38) | (z < 1.32), j] = 0.04
            elif zt == "head":
                compat[z < 0.96, j] = 0.05
            elif zt == "core":
                compat[z < 0.62, j] = 0.08

        elif species_id == "farol_abissal":
            if zt == "lantern":
                compat[z < 1.56, j] = 0.03
            elif zt == "eye_front":
                compat[(y > -0.14) | (z < 1.36) | (z > 1.66) | (np.abs(x) > 0.24), j] = 0.04
            elif zt == "eyering":
                compat[(z < 1.34) | (z > 1.68), j] = 0.05
            elif zt == "spire":
                compat[(z < 0.60) | (z > 1.50), j] = 0.05
            elif zt == "leg_FL":
                compat[(z > 0.54) | (x < -0.02) | (y > 0.02), j] = 0.02
            elif zt == "leg_FR":
                compat[(z > 0.54) | (x > 0.02) | (y > 0.02), j] = 0.02
            elif zt == "leg_BL":
                compat[(z > 0.54) | (x < -0.02) | (y < -0.02), j] = 0.02
            elif zt == "leg_BR":
                compat[(z > 0.54) | (x > 0.02) | (y < -0.02), j] = 0.02
            elif zt == "core":
                compat[(z < 0.36) | (z > 0.78), j] = 0.08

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
        "orbe_mobius": 0.048,
        "arco_ciclope": 0.046,
        "polipo_acustico": 0.040,
        "farol_abissal": 0.045,
    }
    sharpness = sharpness_map.get(species_id, 0.045)

    min_d = np.min(eff_d, axis=1, keepdims=True)
    sigma = np.maximum(sharpness, min_d * 0.48)
    logits = -((eff_d - min_d) / sigma) ** 2
    logits = np.clip(logits, -40.0, 0.0)
    W = np.exp(logits)
    W /= np.maximum(1e-12, W.sum(axis=1, keepdims=True))

    # 3-pass vectorized Laplacian smoothing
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

    # Top-4 weights/vertex normalized to 1.0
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
# Animation Helpers & Bespoke 8-Clip Pose Generators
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

    # --- 1. PM_ORBE_MOBIUS (Floating3D twisted Möbius ring + giant eye) ---
    if species_id == "orbe_mobius":
        if clip_name == "Spawn":
            e = smoothstep(u)
            s0 = 0.25 + 0.75 * e
            wl("Core", 0.0, 0.0, -0.35 * (1 - e))
            wr("Core", 18 * (1 - e), 22 * (1 - e), 180 * (1 - e))
            ws("EyeIris", s0, s0, s0)
            ws("EyePupil", s0, s0, s0)
        elif clip_name == "Idle":
            b1 = math.sin(two_pi * u)
            b2 = math.sin(two_pi * 2.0 * u)
            c1 = math.cos(two_pi * u) - 1.0
            wl("Core", 0.025 * b1, 0.0, 0.075 * b1)
            wr("Core", 5.0 * b2, 7.0 * b1, 8.0 * math.sin(two_pi * u))
            # Uncanny tracking giant eye!
            wr("EyeSocket", 6.0 * b2, 0.0, 12.0 * b1)
            wr("EyeIris", 4.0 * b1, 0.0, 8.0 * b2)
            p_sc = 1.0 + 0.08 * (0.5 - 0.5 * math.cos(two_pi * 2.0 * u))
            ws("EyePupil", p_sc, p_sc, p_sc)
            # Slow breathing twist along figure-8 loop & drifting fins
            wr("Loop_UL1", 0.0, 6.0 * b1, 5.0 * b2)
            wr("Loop_UR1", 0.0, -6.0 * b1, -5.0 * b2)
            wr("Loop_LL1", 0.0, -5.0 * b1, 4.0 * b1)
            wr("Loop_LR1", 0.0, 5.0 * b1, -4.0 * b1)
            wr("Fin_L1", 12.0 * b1, 0.0, 6.0 * c1)
            wr("Fin_C1", 14.0 * b2, 0.0, 0.0)
            wr("Fin_R1", -12.0 * b1, 0.0, -6.0 * c1)
        elif clip_name == "Walk":
            # Graceful undulating orbital glide leaning forward!
            p1 = math.sin(two_pi * u)
            p2 = math.sin(two_pi * 2.0 * u)
            wl("Core", 0.03 * p1, 0.0, 0.09 * p1)
            wr("Core", -14.0 - 5.0 * p2, 10.0 * p1, 6.0 * p1)
            wr("EyeSocket", 10.0, 0.0, -8.0 * p1)
            wr("Loop_UL1", -6.0 * p2, 8.0 * p1, 0.0)
            wr("Loop_UR1", -6.0 * p2, -8.0 * p1, 0.0)
            wr("Fin_L1", 26.0 + 14.0 * p1, 6.0 * p1, 0.0)
            wr("Fin_L2", 18.0 * p2, 0.0, 0.0)
            wr("Fin_C1", 28.0 + 16.0 * p2, 0.0, 0.0)
            wr("Fin_C2", 20.0 * p1, 0.0, 0.0)
            wr("Fin_R1", 26.0 - 14.0 * p1, -6.0 * p1, 0.0)
            wr("Fin_R2", -18.0 * p2, 0.0, 0.0)
        elif clip_name == "Attack":
            # Eye lunge + psychic beam snap!
            a = env_attack(u, 0.30, 0.50, 0.94)
            snap = pulse(u, 0.50, 0.16)
            wl("Core", 0.0, -0.24 * max(0, a) + 0.14 * max(0, -a), 0.08 * snap)
            wr("Core", -16.0 * a, 0.0, 0.0)
            wl("EyeSocket", 0.0, -0.09 * snap, 0.0)
            sc = 1.0 + 0.25 * snap
            ws("EyeIris", sc, sc * 1.15, sc)
            wr("Loop_UL1", 0.0, -14.0 * snap, 10.0 * snap)
            wr("Loop_UR1", 0.0, 14.0 * snap, -10.0 * snap)
            wr("Loop_LL1", 0.0, 12.0 * snap, 0.0)
            wr("Loop_LR1", 0.0, -12.0 * snap, 0.0)
        elif clip_name == "Defend":
            # Tightens loop inward shielding the eye!
            g = pulse(u, 0.45, 0.42)
            wl("Core", 0.0, 0.10 * g, -0.08 * g)
            wr("Core", 10.0 * g, 0.0, 26.0 * g)
            wl("EyeSocket", 0.0, 0.10 * g, 0.0)
            ws("EyeIris", 1.0 - 0.18 * g, 1.0, 1.0 - 0.18 * g)
            wr("Loop_UL1", 10.0 * g, 16.0 * g, -18.0 * g)
            wr("Loop_UR1", 10.0 * g, -16.0 * g, 18.0 * g)
            wr("Loop_LL1", -10.0 * g, -16.0 * g, -18.0 * g)
            wr("Loop_LR1", -10.0 * g, 16.0 * g, 18.0 * g)
        elif clip_name == "CastMagic":
            # Gyroscopic Möbius spin charging ice-blue iris!
            ch = pulse(u, 0.52, 0.42)
            spin = math.sin(u * 2.0 * math.pi)
            wl("Core", 0.0, 0.0, 0.22 * ch)
            wr("Core", -12.0 * ch, 18.0 * ch * spin, 22.0 * ch)
            sc = 1.0 + 0.30 * ch
            ws("EyeIris", sc, sc, sc)
            wr("MobiusCrown", 0.0, 0.0, 28.0 * ch)
            wr("Fin_L1", 18.0 * ch, 0.0, 0.0)
            wr("Fin_C1", 22.0 * ch, 0.0, 0.0)
            wr("Fin_R1", 18.0 * ch, 0.0, 0.0)
        elif clip_name == "Skill":
            # Singularity pull — wide flare -> high-speed twist vortex -> collapse!
            wind = pulse(u, 0.22, 0.20)
            burst = pulse(u, 0.54, 0.22)
            wl("Core", 0.0, 0.0, 0.28 * burst - 0.12 * wind)
            wr("Core", 12.0 * wind - 18.0 * burst, 36.0 * math.sin(u * 4.0 * math.pi) * burst, 180.0 * smoothstep(min(1.0, u / 0.85)))
            sc = 1.0 + 0.36 * burst
            ws("EyeIris", sc, sc, sc)
            ws("EyePupil", 1.0 + 0.45 * burst, 1.0 + 0.45 * burst, 1.0 + 0.45 * burst)
        elif clip_name == "Death":
            d = ease_in_out(min(1.0, u / 0.80))
            stagger = pulse(u, 0.22, 0.20)
            wl("Core", 0.0, 0.10 * d, 0.10 * stagger - 0.56 * d)
            wr("Core", 68.0 * d, 32.0 * d, 24.0 * d)
            ws("EyeIris", 1.0 - 0.25 * d, 1.0 - 0.25 * d, 1.0 - 0.25 * d)
            wr("Loop_UL1", 0.0, -14.0 * d, 0.0)
            wr("Loop_UR1", 0.0, 14.0 * d, 0.0)

    # --- 2. PM_ARCO_CICLOPE (Tall arched quadruped cyclops strider) ---
    elif species_id == "arco_ciclope":
        if clip_name == "Spawn":
            e = smoothstep(u)
            wl("Pelvis", 0.0, 0.0, -0.42 * (1 - e))
            wr("Spine2", 24 * (1 - e), 0, 0)
            wr("EyeSocket", -18 * (1 - e), 0, 0)
            for side in ("L", "R"):
                s = 1 if side == "L" else -1
                wr(f"Hip_F_{side}", 26 * (1 - e), 16 * s * (1 - e), 0)
                wr(f"Hip_B_{side}", -24 * (1 - e), -14 * s * (1 - e), 0)
        elif clip_name == "Idle":
            b1 = math.sin(two_pi * u)
            b2 = math.sin(two_pi * 2.0 * u)
            wl("Pelvis", 0.015 * b1, 0.0, 0.032 * b1)
            wr("Spine1", 3.5 * b1, 0.0, 0.0)
            wr("Spine2", 3.0 * b1, 2.5 * b1, 4.0 * b1)
            wr("BrowRidge", -5.0 * b2, 0.0, 0.0)
            # Slow eerie cyclops gaze sweep!
            wr("EyeSocket", 6.0 * b2, 0.0, 14.0 * b1)
            wr("EyeIris", 4.0 * b1, 0.0, 8.0 * b2)
            p_sc = 1.0 + 0.06 * (0.5 - 0.5 * math.cos(two_pi * 2.0 * u))
            ws("EyeIris", p_sc, p_sc, p_sc)
        elif clip_name == "Walk":
            # Heavy tall stilt trot (diagonal pairs FL+BR vs FR+BL!)
            p1 = math.sin(two_pi * u)
            c1 = math.cos(two_pi * u)
            p2 = math.sin(two_pi * 2.0 * u)
            wl("Pelvis", 0.028 * p1, 0.0, 0.055 * abs(p1))
            wr("Pelvis", 5.0 * p2, 4.5 * p1, 6.0 * p1)
            wr("Spine2", -4.0 * p2, -3.5 * p1, -6.0 * p1)
            wr("EyeSocket", 4.0 * p2, 0.0, -5.0 * p1)
            for side in ("L", "R"):
                s = 1 if side == "L" else -1
                lift_f = max(0.0, s * c1)
                lift_b = max(0.0, -s * c1)
                wr(f"Hip_F_{side}", 32 * s * p1 - 12 * lift_f, 0, 0)
                wr(f"Knee_F_{side}", -34 * lift_f, 0, 0)
                wr(f"Shin_F_{side}", 24 * lift_f, 0, 0)
                wr(f"Foot_F_{side}", -14 * lift_f, 0, 0)
                wr(f"Hip_B_{side}", -32 * s * p1 - 10 * lift_b, 0, 0)
                wr(f"Knee_B_{side}", 34 * lift_b, 0, 0)
                wr(f"Shin_B_{side}", -24 * lift_b, 0, 0)
                wr(f"Foot_B_{side}", 14 * lift_b, 0, 0)
        elif clip_name == "Attack":
            # Towering dome headbutt + front-stilt slam!
            a = env_attack(u, 0.30, 0.50, 0.94)
            snap = pulse(u, 0.50, 0.16)
            wl("Pelvis", 0.0, -0.20 * max(0, a), 0.12 * max(0, -a) - 0.10 * snap)
            wr("Pelvis", -16 * max(0, -a) + 22 * snap, 0, 0)
            wr("Spine2", 18 * a, 0, 0)
            wr("BrowRidge", -18 * snap, 0, 0)
            wr("Hip_F_L", -36 * snap + 18 * max(0, -a), 0, 0)
            wr("Hip_F_R", -36 * snap + 18 * max(0, -a), 0, 0)
            wr("Knee_F_L", -24 * snap, 0, 0)
            wr("Knee_F_R", -24 * snap, 0, 0)
        elif clip_name == "Defend":
            # Hunkers low pulling brow down over giant violet eye!
            g = pulse(u, 0.45, 0.42)
            wl("Pelvis", 0.0, 0.0, -0.28 * g)
            wr("Spine2", 16 * g, 0, 0)
            wr("BrowRidge", 22 * g, 0, 0)
            for side in ("L", "R"):
                s = 1 if side == "L" else -1
                wr(f"Hip_F_{side}", 24 * g, 14 * s * g, 0)
                wr(f"Knee_F_{side}", -32 * g, 0, 0)
                wr(f"Hip_B_{side}", -22 * g, -14 * s * g, 0)
                wr(f"Knee_B_{side}", 28 * g, 0, 0)
        elif clip_name == "CastMagic":
            # Rears up focusing violet beam glare!
            ch = pulse(u, 0.52, 0.42)
            wl("Pelvis", 0.0, 0.06 * ch, 0.14 * ch)
            wr("Pelvis", -14 * ch, 0, 0)
            wr("BrowRidge", -22 * ch, 0, 0)
            sc = 1.0 + 0.28 * ch
            ws("EyeIris", sc, sc * 1.15, sc)
            for side in ("L", "R"):
                wr(f"Hip_F_{side}", -18 * ch, 0, 0)
                wr(f"Hip_B_{side}", 16 * ch, 0, 0)
        elif clip_name == "Skill":
            # Stilt-lance lunge!
            wind = pulse(u, 0.22, 0.18)
            leap = pulse(u, 0.48, 0.20)
            slam = pulse(u, 0.72, 0.18)
            wl("Pelvis", 0.0, -0.22 * slam, -0.24 * wind + 0.36 * leap - 0.22 * slam)
            wr("Pelvis", 14 * wind - 18 * leap + 24 * slam, 0, 0)
            wr("BrowRidge", -20 * leap + 14 * slam, 0, 0)
            for side in ("L", "R"):
                wr(f"Hip_F_{side}", -42 * leap + 28 * slam, 0, 0)
                wr(f"Hip_B_{side}", 38 * leap - 24 * slam, 0, 0)
        elif clip_name == "Death":
            d = ease_in_out(min(1.0, u / 0.80))
            stagger = pulse(u, 0.22, 0.20)
            wl("Pelvis", 0.0, 0.08 * d, 0.05 * stagger - 0.72 * d)
            wr("Pelvis", 18 * d, 72 * d, 10 * d)
            wr("BrowRidge", 26 * d, 0, 0)
            for side in ("L", "R"):
                s = 1 if side == "L" else -1
                wr(f"Hip_F_{side}", 34 * d, 26 * s * d, 0)
                wr(f"Hip_B_{side}", -28 * d, -22 * s * d, 0)

    # --- 3. PM_POLIPO_ACUSTICO (Hovering conch-dish polyp + 7 articulated radial tentacles!) ---
    elif species_id == "polipo_acustico":
        tent_dirs = [
            ("FR", -0.60, -0.80),
            ("FL",  0.60, -0.80),
            ("L",   1.00,  0.00),
            ("BL",  0.70,  0.71),
            ("B",   0.00,  1.00),
            ("BR", -0.70,  0.71),
            ("R",  -1.00,  0.00),
        ]
        if clip_name == "Spawn":
            e = smoothstep(u)
            wl("Pelvis", 0.0, 0.0, -0.36 * (1 - e))
            wr("Head", 18 * (1 - e), 0, 0)
            for idx, (tn, dx, dy) in enumerate(tent_dirs):
                wr(f"Tent_{tn}_1", -28 * dy * (1 - e), 28 * dx * (1 - e), 0)
                wr(f"Tent_{tn}_2", -22 * dy * (1 - e), 22 * dx * (1 - e), 0)
        elif clip_name == "Idle":
            b1 = math.sin(two_pi * u)
            b2 = math.sin(two_pi * 2.0 * u)
            wl("Pelvis", 0.02 * b1, 0.0, 0.068 * b1)
            wr("Spine", 4.0 * b2, 3.0 * b1, 5.0 * b1)
            wr("AcousticDish", -4.0 * b1, 0.0, 6.0 * b1)
            sc = 1.0 + 0.07 * (0.5 - 0.5 * math.cos(two_pi * 2.0 * u))
            ws("DishCore", sc, sc, sc)
            wr("Crest_L", 0.0, 6.0 * b2, 0.0)
            wr("Crest_R", 0.0, -6.0 * b2, 0.0)
            for idx, (tn, dx, dy) in enumerate(tent_dirs):
                ph1 = math.sin(two_pi * u + idx * 0.9)
                ph2 = math.sin(two_pi * u + idx * 0.9 - 1.1)
                ph3 = math.sin(two_pi * u + idx * 0.9 - 2.0)
                wr(f"Tent_{tn}_1", -12 * dy * ph1, 12 * dx * ph1, 0)
                wr(f"Tent_{tn}_2", -18 * dy * ph2, 18 * dx * ph2, 0)
                wr(f"Tent_{tn}_3", -22 * dy * ph3, 22 * dx * ph3, 0)
        elif clip_name == "Walk":
            # Rhythmic acoustic jellyfish propulsion!
            prop = math.sin(two_pi * u)
            p2 = math.sin(two_pi * 2.0 * u)
            wl("Pelvis", 0.0, -0.05 * p2, 0.11 * prop)
            wr("Spine", -12.0 - 6.0 * prop, 0.0, 4.0 * p2)
            ws("AcousticDish", 1.0 + 0.06 * prop, 1.0, 1.0 + 0.06 * prop)
            for idx, (tn, dx, dy) in enumerate(tent_dirs):
                w1 = math.sin(two_pi * u - 0.2)
                w2 = math.sin(two_pi * u - 1.0)
                w3 = math.sin(two_pi * u - 1.8)
                wr(f"Tent_{tn}_1", -24 * dy * w1 + 14 * abs(prop), 24 * dx * w1, 0)
                wr(f"Tent_{tn}_2", -26 * dy * w2 + 10 * abs(prop), 26 * dx * w2, 0)
                wr(f"Tent_{tn}_3", -28 * dy * w3, 28 * dx * w3, 0)
        elif clip_name == "Attack":
            # Parabolic sonic dish blast forward!
            a = env_attack(u, 0.30, 0.50, 0.94)
            snap = pulse(u, 0.50, 0.16)
            wl("Pelvis", 0.0, -0.22 * max(0, a) + 0.14 * max(0, -a), 0.08 * snap)
            wr("Head", -14 * a, 0, 0)
            sc = 1.0 + 0.24 * snap
            ws("AcousticDish", sc, 1.0 + 0.32 * snap, sc)
            for tn, dx, dy in tent_dirs:
                wr(f"Tent_{tn}_1", -24 * dy * snap + 14 * dy * max(0, -a), 24 * dx * snap, 0)
                wr(f"Tent_{tn}_2", -18 * dy * snap, 18 * dx * snap, 0)
        elif clip_name == "Defend":
            # Tentacles curl tightly inward under shell dome!
            g = pulse(u, 0.45, 0.42)
            wl("Pelvis", 0.0, 0.06 * g, -0.18 * g)
            wr("Head", 12 * g, 0, 0)
            for tn, dx, dy in tent_dirs:
                wr(f"Tent_{tn}_1", 28 * dy * g, -28 * dx * g, 0)
                wr(f"Tent_{tn}_2", 24 * dy * g, -24 * dx * g, 0)
        elif clip_name == "CastMagic":
            # Rises & flares acoustic dish skyward pulsing resonance!
            ch = pulse(u, 0.52, 0.42)
            vib = math.sin(u * 12 * math.pi) * ch
            wl("Pelvis", 0.0, 0.0, 0.20 * ch)
            wr("Head", -16 * ch + 3 * vib, 0, 0)
            ws("DishCore", 1.0 + 0.35 * ch, 1.0 + 0.35 * ch, 1.0 + 0.35 * ch)
            for tn, dx, dy in tent_dirs:
                wr(f"Tent_{tn}_1", -28 * dy * ch, 28 * dx * ch, 0)
                wr(f"Tent_{tn}_2", -16 * dy * ch, 16 * dx * ch, 0)
        elif clip_name == "Skill":
            # Open conch symphony — dramatic hover flare & sonic slam!
            wind = pulse(u, 0.22, 0.18)
            flare = pulse(u, 0.50, 0.22)
            slam = pulse(u, 0.74, 0.18)
            wl("Pelvis", 0.0, 0.0, -0.18 * wind + 0.36 * flare - 0.16 * slam)
            wr("Head", 14 * wind - 18 * flare + 14 * slam, 0, 0)
            ws("AcousticDish", 1.0 + 0.28 * flare, 1.0 + 0.28 * flare, 1.0 + 0.28 * flare)
            for tn, dx, dy in tent_dirs:
                wr(f"Tent_{tn}_1", (-36 * flare + 24 * wind) * dy, (36 * flare - 24 * wind) * dx, 0)
                wr(f"Tent_{tn}_2", -26 * flare * dy, 26 * flare * dx, 0)
        elif clip_name == "Death":
            d = ease_in_out(min(1.0, u / 0.80))
            stagger = pulse(u, 0.22, 0.20)
            wl("Pelvis", 0.0, 0.06 * d, 0.06 * stagger - 0.58 * d)
            wr("Pelvis", 18 * d, 68 * d, 12 * d)
            for tn, dx, dy in tent_dirs:
                wr(f"Tent_{tn}_1", 26 * dy * d, -26 * dx * d, 0)
                wr(f"Tent_{tn}_2", 20 * dy * d, -20 * dx * d, 0)

    # --- 4. PM_FAROL_ABISSAL (Segmented lighthouse spire + top dome lantern + 4 root legs) ---
    elif species_id == "farol_abissal":
        if clip_name == "Spawn":
            e = smoothstep(u)
            wl("Pelvis", 0.0, 0.0, -0.34 * (1 - e))
            ws("LanternDome", 0.5 + 0.5 * e, 0.5 + 0.5 * e, 0.5 + 0.5 * e)
            for ln, sx, sy in [("FL", 1, -1), ("FR", -1, -1), ("BL", 1, 1), ("BR", -1, 1)]:
                wr(f"Hip_{ln}", -22 * sy * (1 - e), 22 * sx * (1 - e), 0)
        elif clip_name == "Idle":
            b1 = math.sin(two_pi * u)
            b2 = math.sin(two_pi * 2.0 * u)
            wl("Pelvis", 0.0, 0.0, 0.018 * b1)
            # Slow lighthouse sway + pulsing glowing dome!
            wr("Spire1", 2.5 * b1, 2.5 * b2, 3.0 * b1)
            wr("Spire2", 3.0 * b1, -2.0 * b2, 4.0 * b1)
            wr("Spire3", -2.5 * b2, 0.0, 6.0 * b1)
            wr("EyeRing", 4.0 * b2, 0.0, 12.0 * b1)
            lsc = 1.0 + 0.09 * (0.5 - 0.5 * math.cos(two_pi * 2.0 * u))
            ws("LanternDome", lsc, lsc, lsc)
            for en in ("Eye_F_L", "Eye_F_R", "Eye_Top", "Eye_Low"):
                wr(en, 0.0, 0.0, 6.0 * b2)
        elif clip_name == "Walk":
            # Heavy scuttling 4-root-leg lighthouse march (diagonal pairs FL+BR vs FR+BL!)
            p1 = math.sin(two_pi * u)
            c1 = math.cos(two_pi * u)
            p2 = math.sin(two_pi * 2.0 * u)
            wl("Pelvis", 0.025 * p1, 0.0, 0.042 * abs(p1))
            wr("Pelvis", 4.0 * p2, 4.0 * p1, 6.0 * p1)
            wr("Spire2", -4.0 * p2, -3.5 * p1, -6.0 * p1)
            wr("LanternDome", 5.0 * p2, 0.0, 0.0)
            for ln, sx, sgn in [("FL", 1, 1), ("FR", -1, -1), ("BL", 1, -1), ("BR", -1, 1)]:
                lift = max(0.0, sgn * c1)
                wr(f"Hip_{ln}", 28 * sgn * p1 - 14 * lift, 0, 0)
                wr(f"Knee_{ln}", -26 * lift, 0, 0)
                wr(f"Foot_{ln}", 16 * lift, 0, 0)
        elif clip_name == "Attack":
            # Beacon lunge forward + blinding lantern flare!
            a = env_attack(u, 0.30, 0.50, 0.94)
            snap = pulse(u, 0.50, 0.16)
            wl("Pelvis", 0.0, -0.16 * max(0, a), 0.06 * snap)
            wr("Spire1", 10 * a, 0, 0)
            wr("Spire2", 12 * a, 0, 0)
            wr("EyeRing", 10 * a, 0, 0)
            lsc = 1.0 + 0.16 * snap
            ws("LanternDome", lsc, lsc, lsc * 1.06)
        elif clip_name == "Defend":
            # Anchors splayed root legs deep into stone & retracts spire!
            g = pulse(u, 0.45, 0.42)
            wl("Pelvis", 0.0, 0.0, -0.16 * g)
            ws("Spire1", 1.0 + 0.06 * g, 1.0 + 0.06 * g, 1.0 - 0.12 * g)
            ws("Spire2", 1.0 + 0.06 * g, 1.0 + 0.06 * g, 1.0 - 0.10 * g)
            ws("LanternDome", 1.0 + 0.16 * g, 1.0 + 0.16 * g, 1.0 + 0.16 * g)
            for ln, sx, sy in [("FL", 1, -1), ("FR", -1, -1), ("BL", 1, 1), ("BR", -1, 1)]:
                wr(f"Hip_{ln}", -16 * sy * g, 18 * sx * g, 0)
        elif clip_name == "CastMagic":
            # Tall swaying beacon pulse charging the lantern dome!
            ch = pulse(u, 0.52, 0.42)
            vib = math.sin(u * 10 * math.pi) * ch
            wl("Pelvis", 0.0, 0.0, 0.06 * ch)
            wr("Spire2", -8 * ch + 2 * vib, 0, 12 * ch)
            wr("EyeRing", -8 * ch, 0, -18 * ch)
            lsc = 1.0 + 0.34 * ch
            ws("LanternDome", lsc, lsc, lsc)
        elif clip_name == "Skill":
            # Submerged beacon flare — crouch -> soaring spire extension -> blinding pulse!
            wind = pulse(u, 0.22, 0.18)
            flare = pulse(u, 0.54, 0.22)
            wl("Pelvis", 0.0, 0.0, -0.16 * wind + 0.18 * flare)
            ws("Spire1", 1.0, 1.0, 1.0 - 0.10 * wind + 0.16 * flare)
            ws("Spire2", 1.0, 1.0, 1.0 + 0.14 * flare)
            ws("LanternDome", 1.0 + 0.42 * flare, 1.0 + 0.42 * flare, 1.0 + 0.46 * flare)
            wr("EyeRing", 0.0, 0.0, 32.0 * math.sin(u * 4.0 * math.pi) * flare)
        elif clip_name == "Death":
            d = ease_in_out(min(1.0, u / 0.80))
            stagger = pulse(u, 0.22, 0.20)
            wl("Pelvis", 0.0, 0.08 * d, 0.04 * stagger - 0.38 * d)
            wr("Pelvis", 22 * d, 76 * d, 12 * d)
            wr("Spire2", 18 * d, 14 * d, 0)
            ws("LanternDome", 1.0 - 0.32 * d, 1.0 - 0.32 * d, 1.0 - 0.32 * d)
            for ln, sx, sy in [("FL", 1, -1), ("FR", -1, -1), ("BL", 1, 1), ("BR", -1, 1)]:
                wr(f"Hip_{ln}", -22 * sy * d, 24 * sx * d, 0)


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

    death_act = bpy.data.actions["Death"]
    arm_obj.animation_data.action = death_act
    bpy.context.scene.frame_set(42)
    bpy.context.view_layer.update()
    d42 = {n: np.array(pb.matrix) for n, pb in pb_map.items()}
    bpy.context.scene.frame_set(52)
    bpy.context.view_layer.update()
    d_hold = max(float(np.abs(np.array(pb.matrix) - d42[n]).max()) for n, pb in pb_map.items())
    print(f"  [ANIM] Death F42..F52 hold delta={d_hold:.6f}")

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
# Export FBX & Round-Trip Hard-Gate Verification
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

    n_bones = len(arm.data.bones)
    assert n_bones == expected_bones, f"{species_id}: expected {expected_bones} bones, got {n_bones}!"

    co = np.empty(len(me_obj.data.vertices) * 3, dtype=np.float32)
    me_obj.data.vertices.foreach_get("co", co)
    nans = int(np.isnan(co).sum() + np.isinf(co).sum())
    assert nans == 0, f"{species_id}: FBX contains {nans} NaNs/Infs!"

    bm = bmesh.new()
    bm.from_mesh(me_obj.data)
    loose = sum(1 for v in bm.verts if len(v.link_faces) == 0)
    bm.free()
    assert loose == 0, f"{species_id}: FBX contains {loose} loose verts!"

    tris = len(me_obj.data.polygons)
    assert 17500 <= tris <= 18000, f"{species_id}: FBX tris={tris} outside [17500, 18000]!"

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

    missing = [c[0] for c in CLIPS if c[0] not in take_map]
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
        assert md <= 0.001, f"{species_id}/{cn}: FBX loop seam {md:.6f} > 0.001!"

    size_bytes = os.path.getsize(fbx_path)
    assert size_bytes > 200_000, f"{species_id}: FBX too small ({size_bytes} bytes)"

    return {
        "bones": n_bones,
        "tris": tris,
        "verts": len(me_obj.data.vertices),
        "nans": nans,
        "loose": loose,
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
def setup_studio_scene(mesh_obj, res=320, samples=8, transparent=False):
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_EEVEE"
    scene.render.resolution_x = res
    scene.render.resolution_y = res
    scene.render.resolution_percentage = 100
    scene.eevee.taa_render_samples = samples
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_mode = "RGBA" if transparent else "RGB"
    scene.render.film_transparent = transparent
    scene.view_settings.view_transform = "Standard"

    world = bpy.data.worlds.new("QAWorld")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs[0].default_value = (0.048, 0.060, 0.082, 1.0)
        bg.inputs[1].default_value = 1.0

    # Remove old lights/cams if re-configuring
    for o in list(bpy.data.objects):
        if o.type in ("LIGHT", "CAMERA"):
            bpy.data.objects.remove(o, do_unlink=True)

    def add_light(name, loc, rot_deg, energy, color, size=2.4):
        ld = bpy.data.lights.new(name, type="AREA")
        ld.energy = energy
        ld.color = color
        ld.size = size
        lo = bpy.data.objects.new(name, ld)
        lo.location = loc
        lo.rotation_euler = Euler([math.radians(a) for a in rot_deg], "XYZ")
        bpy.context.collection.objects.link(lo)

    add_light("Key",   ( 2.4, -2.9, 2.8), (52, 0,  38), 255, (1.00, 0.96, 0.92), 2.2)
    add_light("Fill",  (-2.6, -2.2, 1.6), (70, 0, -48), 140, (0.76, 0.88, 1.00), 2.8)
    add_light("Rim",   ( 0.6,  2.8, 2.6), (125, 0, 165), 270, (0.72, 0.92, 1.00), 2.4)
    add_light("Under", ( 0.0, -1.8, 0.1), (110, 0,   0),  65, (0.58, 0.72, 0.95), 2.4)

    bb = [mesh_obj.matrix_world @ Vector(c) for c in mesh_obj.bound_box]
    mn = Vector((min(v.x for v in bb), min(v.y for v in bb), min(v.z for v in bb)))
    mx = Vector((max(v.x for v in bb), max(v.y for v in bb), max(v.z for v in bb)))
    center = (mn + mx) * 0.5
    radius = max(mx.x - mn.x, mx.y - mn.y, mx.z - mn.z) * 0.5

    cam_d = bpy.data.cameras.new("QACam")
    cam_d.lens = 45.0
    cam = bpy.data.objects.new("QACam", cam_d)
    bpy.context.collection.objects.link(cam)
    dist = max(2.2, radius * 3.15)
    cam.location = center + Vector((dist * 0.58, -dist * 0.82, dist * 0.24))
    cam.rotation_euler = (center - cam.location).normalized().to_track_quat("-Z", "Y").to_euler()
    scene.camera = cam
    return cam, center, dist


def composite_cosmic_studio_backdrop(rgba_path):
    im = Image.open(rgba_path).convert("RGBA")
    w, h = im.size
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    nx = (xx - w * 0.5) / (w * 0.62)
    ny = (yy - h * 0.44) / (h * 0.62)
    r = np.clip(np.sqrt(nx * nx + ny * ny), 0.0, 1.0)
    t = 1.0 - r * r
    c_in = np.array([34.0, 22.0, 56.0], dtype=np.float32)
    c_out = np.array([10.0, 9.0, 20.0], dtype=np.float32)
    bg_rgb = c_out[None, None, :] + (c_in - c_out)[None, None, :] * t[:, :, None]
    bg = Image.fromarray(np.clip(bg_rgb, 0, 255).astype(np.uint8), mode="RGB").convert("RGBA")
    out = Image.alpha_composite(bg, im).convert("RGB")
    out.save(rgba_path, optimize=True)


def render_studio_bust_portrait(species_id, arm_obj, mesh_obj):
    os.makedirs(PORTRAITS_DIR, exist_ok=True)
    pb_map = {pb.name: pb for pb in arm_obj.pose.bones}
    arm_obj.animation_data.use_nla = False
    arm_obj.animation_data.action = bpy.data.actions["Idle"]
    bpy.context.scene.frame_set(12)
    bpy.context.view_layer.update()

    cam, _, _ = setup_studio_scene(mesh_obj, res=512, samples=12, transparent=True)
    cam.data.lens = 50.0

    # Balanced studio bust framing keeping iconic crown/dome/loop cleanly inside frame!
    bust_cfg = {
        "orbe_mobius":     (Vector((0.0, -0.04, 1.00)), Vector((0.88, -3.05, 1.12))),
        "arco_ciclope":    (Vector((0.0, -0.20, 1.28)), Vector((0.88, -2.55, 1.30))),
        "polipo_acustico": (Vector((0.0, -0.16, 1.22)), Vector((0.96, -2.65, 1.32))),
        "farol_abissal":   (Vector((0.0, -0.06, 1.36)), Vector((0.84, -2.55, 1.46))),
    }
    target, loc = bust_cfg[species_id]
    cam.location = loc
    cam.rotation_euler = (target - loc).normalized().to_track_quat("-Z", "Y").to_euler()

    out_p = os.path.join(PORTRAITS_DIR, f"pm_{species_id}.png")
    bpy.context.scene.render.filepath = out_p
    bpy.ops.render.render(write_still=True)
    composite_cosmic_studio_backdrop(out_p)

    arm_obj.animation_data.action = None
    reset_all_pose(pb_map)
    bpy.context.scene.frame_set(0)
    bpy.context.view_layer.update()
    print(f"  [PORTRAIT] saved 512x512 studio portrait -> {out_p}")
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


def evaluated_bbox_center_radius(mesh_obj):
    depsgraph = bpy.context.evaluated_depsgraph_get()
    eval_obj = mesh_obj.evaluated_get(depsgraph)
    me = eval_obj.to_mesh()
    co = np.empty(len(me.vertices) * 3, dtype=np.float32)
    me.vertices.foreach_get("co", co)
    co = co.reshape(-1, 3)
    mw = np.array(eval_obj.matrix_world, dtype=np.float32)
    co_w = co @ mw[:3, :3].T + mw[:3, 3]
    mn = co_w.min(axis=0)
    mx = co_w.max(axis=0)
    eval_obj.to_mesh_clear()
    center = Vector(((mn[0] + mx[0]) * 0.5, (mn[1] + mx[1]) * 0.5, (mn[2] + mx[2]) * 0.5))
    radius = float(max(mx[0] - mn[0], mx[1] - mn[1], mx[2] - mn[2]) * 0.5)
    return center, radius


def render_species_qa_row(species_id, arm_obj, mesh_obj):
    os.makedirs(QA_TILES_DIR, exist_ok=True)
    cam, center, dist = setup_studio_scene(mesh_obj, res=320, samples=8, transparent=False)
    pb_map = {pb.name: pb for pb in arm_obj.pose.bones}
    arm_obj.animation_data.use_nla = False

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
            d_center, d_rad = evaluated_bbox_center_radius(mesh_obj)
            d_dist = max(2.2, d_rad * 3.35)
            cam.location = d_center + Vector((d_dist * 0.65, -d_dist * 0.72, d_dist * 0.58))
            cam.rotation_euler = (d_center - cam.location).normalized().to_track_quat("-Z", "Y").to_euler()
        else:
            cam.location = center + Vector((dist * 0.58, -dist * 0.82, dist * 0.24))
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
    cols = ["Skeleton X-Ray", "Idle", "Walk (mid)", "Attack (impact)", "Defend (brace)", "CastMagic", "Death (collapsed)"]
    tw, th = 320, 320
    pad_l = 236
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
        draw.text((pad_l + ci * tw + tw // 2, 26), cname, fill=(140, 225, 255), font=font_hdr, anchor="mm")

    for ri, (sid, stats, tile_paths) in enumerate(all_rows):
        y0 = pad_t + ri * th
        draw.rectangle([0, y0, pad_l - 2, y0 + th - 2], fill=(20, 26, 38))
        draw.text((12, y0 + 88), f"pm_{sid}", fill=(245, 248, 255), font=font_lbl)
        draw.text((12, y0 + 116), f"Bones: {stats['bones']}", fill=(160, 220, 255), font=font_sub)
        draw.text((12, y0 + 136), f"Tris: {stats['tris']}", fill=(160, 220, 255), font=font_sub)
        draw.text((12, y0 + 156), f"Verts: {stats['verts']} (max {stats['max_weights']}w)", fill=(160, 220, 255), font=font_sub)
        draw.text((12, y0 + 176), f"FBX: {stats['fbx_bytes'] / 1e6:.2f} MB", fill=(160, 255, 190), font=font_sub)
        max_s = max(stats["rt_seams"].values())
        draw.text((12, y0 + 196), f"Seam max: {max_s:.6f}", fill=(160, 255, 190), font=font_sub)
        draw.text((12, y0 + 216), f"NaN: {stats['nans']} Loose: {stats['loose']}", fill=(160, 255, 190), font=font_sub)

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
        print(f"\n========== BUILDING pm_{sid} (zip {zid}, target {exp_bones} bones) ==========")
        mesh_obj = load_clean_mesh(sid, zid, use_cache=args.use_cache)
        albedo_p, normal_p, rough_p, em_p = build_textures_for_species(sid, zid, mesh_obj)
        wire_pbr_material(mesh_obj, sid, albedo_p, normal_p, rough_p, em_p)

        arm_obj, spec = build_armature(sid)
        n_v, n_bad = skin_mesh_anatomical(mesh_obj, arm_obj, spec, sid)
        print(f"  [SKIN] verts={n_v} bones={len(spec)} bad_unweighted={n_bad}")

        src_seams = author_all_clips(arm_obj, sid)
        print(f"  [ANIM] source loop seams={src_seams}")

        if not args.skip_qa:
            render_studio_bust_portrait(sid, arm_obj, mesh_obj)
            tiles = render_species_qa_row(sid, arm_obj, mesh_obj)
        else:
            tiles = []

        fbx_path = os.path.join(MODELS_OUT, f"pm_{sid}.fbx")
        export_fbx(arm_obj, mesh_obj, fbx_path)
        stats = verify_fbx_roundtrip(fbx_path, sid, exp_bones)
        print(f"  [VERIFY] {json.dumps(stats)}")

        fbx_guid = deterministic_guid(f"model:pm_{sid}.fbx", used_guids)
        write_fbx_meta(fbx_path + ".meta", fbx_guid, sid, stats["take_map"])

        for suf, is_nrm, is_srgb in [
            ("albedo",    False, True),
            ("normal",    True,  False),
            ("roughness", False, False),
            ("emissive",  False, True),
        ]:
            mp = os.path.join(TEXTURES_OUT, f"tex_pm_{sid}_{suf}.png.meta")
            tg = deterministic_guid(f"tex:tex_pm_{sid}_{suf}.png", used_guids)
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
        print(
            f"pm_{sid}: bones={st['bones']} tris={st['tris']} verts={st['verts']} "
            f"fbx={st['fbx_bytes']/1e6:.2f}MB max_w={st['max_weights']} "
            f"unweighted={st['unweighted']} loose={st['loose']} nans={st['nans']} seams={st['rt_seams']}"
        )


if __name__ == "__main__":
    main()
