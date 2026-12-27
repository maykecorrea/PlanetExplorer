"""
Wave-2 Map 3/4 (Nó-Zero) Rig & 8-Clip Animation Pipeline — Batch E
Species (3 Nó-Zero monsters):
  1. pm_carapaca_prismatica  (zip 15 GLB, Normal, Grounded, 26 bones, native texture_emissive.png)
  2. pm_sentinela_plasma     (zip 16 GLB, Apex, Hovering 0.65m, 30 bones, native texture_emissive.png, PlasmaOrb bone)
  3. pm_mente_multiocular    (zip 17 GLB, Elite, Hovering 0.40m, 27 bones, extracted golden iris emissive)

Usage (Blender 4.0.2):
  blender --background --python Game/BlenderSource/Scripts/m34b_rig_batch_e.py -- [--use-cache] [--only <id>] [--skip-qa] [--skip-portraits]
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
SHARED_SCRATCH_ROOT = "/home/antigravity/.gemini/jetski/brain/v1/default/jetski_remote_agents_3p_devbox/983b108c-e908-451b-a069-fa2ba65ec636"
EXTRACTED_DIR = "/tmp/m34b_drive/extracted"
CACHE_DIR = "/home/antigravity/.gemini/jetski/brain/2d4b4c20dce6e09b1f86766676d1be43/scratch/m34b_rig_e_cache"
QA_OUT = os.path.join(SHARED_SCRATCH_ROOT, "m34b_rig_e_qa.png")
QA_TILES_DIR = os.path.join(CACHE_DIR, "qa_tiles")
PORTRAITS_OUT = os.path.join(SHARED_SCRATCH_ROOT, "scratch/m34b_monsters/raw_portraits")

MODELS_OUT = os.path.join(REPO_ROOT, "Game/Assets/Resources/Models/PlanetaryMonsters")
TEXTURES_OUT = os.path.join(REPO_ROOT, "Game/Assets/Resources/Textures/PlanetaryMonsters")
SPACE_FBX_META = os.path.join(REPO_ROOT, "Game/Assets/Resources/Models/SpaceMonsters/sm_alien_fish.fbx.meta")
SPACE_TEX_META_ALBEDO = os.path.join(REPO_ROOT, "Game/Assets/Resources/Textures/SpaceMonsters/tex_sm_alien_fish_albedo.png.meta")
SPACE_TEX_META_NORMAL = os.path.join(REPO_ROOT, "Game/Assets/Resources/Textures/SpaceMonsters/tex_sm_alien_fish_normal.png.meta")

FPS = 30
TARGET_TRIS = 17850
MIN_TRIS = 17500
MAX_TRIS = 18000
TEX_SIZE = 1024
PORTRAIT_SIZE = 512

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

# (short_id, zip_id, expected_bones, has_native_emissive, emissive_strength)
SPECIES_LIST = [
    ("carapaca_prismatica", 15, 26, True,  2.2),
    ("sentinela_plasma",    16, 30, True,  2.6),
    ("mente_multiocular",   17, 27, False, 2.8),
]


# ---------------------------------------------------------------------------
# GUID & .meta Utilities (deterministic prefix pm_m34b_e:, zero collisions)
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
        g = hashlib.sha256(f"pm_m34b_e:{seed}:{i}".encode("utf-8")).hexdigest()[:32]
        if g not in used_guids:
            used_guids.add(g)
            return g
        i += 1


def deterministic_internal_id(seed, used_ids):
    i = 0
    while True:
        h = hashlib.sha256(f"pm_m34b_e_clip:{seed}:{i}".encode("utf-8")).digest()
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
    out_img = out_img.filter(ImageFilter.GaussianBlur(radius=2.0))
    return np.asarray(out_img, dtype=np.float32) / 255.0


def build_textures_for_species(species_id, zip_id, has_native_em, mesh_obj):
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
    if has_native_em:
        real_em = os.path.join(EXTRACTED_DIR, str(zip_id), "texture_emissive.png")
        em_img = Image.open(real_em).convert("RGB").resize((TEX_SIZE, TEX_SIZE), Image.Resampling.LANCZOS)
        earr = np.asarray(em_img, dtype=np.float32) / 255.0
        nz_pct = float((earr.max(axis=2) > 0.05).mean() * 100.0)
        print(f"  [EMISSIVE] pm_{species_id}: NATIVE active_glow_pixels={nz_pct:.2f}% max={earr.max():.3f}")
        em_img.save(em_path, optimize=True)
        em_mode = f"native ({nz_pct:.2f}%)"
    else:
        alb = np.asarray(albedo_img, dtype=np.float32) / 255.0
        r, g, b = alb[:, :, 0], alb[:, :, 1], alb[:, :, 2]

        # pm_mente_multiocular: warm golden iris glow across ALL front-facing golden eyes (zero pink brain bleed!)
        def eye_zone_mask(co):
            # Front brain hemisphere containing all golden eyes (inner 6 + outer pair)
            in_front = (co[:, 1] < -0.45) & (co[:, 2] > 0.62) & (co[:, 2] < 1.62) & (np.abs(co[:, 0]) < 0.72)
            # Stronger weight near known eye centers
            eye_centers = np.array([
                [ 0.30, -0.78, 1.46],
                [-0.30, -0.78, 1.45],
                [ 0.27, -0.87, 1.22],
                [-0.25, -0.89, 1.15],
                [ 0.32, -0.84, 0.85],
                [-0.20, -0.84, 0.76],
                [ 0.51, -0.74, 1.10],
                [-0.56, -0.70, 1.08],
            ], dtype=np.float32)
            d_min = np.min(np.linalg.norm(co[:, None, :] - eye_centers[None, :, :], axis=2), axis=1)
            prox = np.clip(1.0 - (d_min - 0.10) / 0.14, 0.0, 1.0)
            return np.where(in_front, np.maximum(0.35, prox), 0.0)

        m_eye = rasterize_3d_mask_to_uv(mesh_obj, TEX_SIZE, eye_zone_mask)

        # Strict golden-yellow hue discrimination:
        # Pink brain tissue has R>G~B, whereas golden irises have G clearly above B AND R clearly above B!
        gb = np.clip((g - b - 0.035) / 0.12, 0.0, 1.0)
        rb = np.clip((r - b - 0.09) / 0.16, 0.0, 1.0)
        rg_bal = np.clip(1.0 - np.abs(r - g) * 2.0, 0.0, 1.0)
        lum = 0.299 * r + 0.587 * g + 0.114 * b
        lum_gate = np.clip((lum - 0.22) / 0.30, 0.0, 1.0)

        iris_sig = gb * rb * rg_bal * lum_gate * (m_eye > 0.22) * m_eye
        # Soft bloom halo around crisp glowing irises
        iris_img = Image.fromarray((np.clip(iris_sig, 0.0, 1.0) * 255.0).astype(np.uint8), mode="L")
        iris_halo = np.asarray(iris_img.filter(ImageFilter.GaussianBlur(radius=4.0)), dtype=np.float32) / 255.0
        sig = np.clip(iris_sig * 1.65 + iris_halo * 0.72, 0.0, 1.0)

        em = sig[:, :, None] * np.array([1.0, 0.76, 0.18], dtype=np.float32)
        em = np.clip(em, 0.0, 1.0)
        nz_pct = float((em.max(axis=2) > 0.05).mean() * 100.0)
        print(f"  [EMISSIVE] pm_{species_id}: EXTRACTED active_glow_pixels={nz_pct:.2f}% max={em.max():.3f}")
        Image.fromarray((em * 255.0 + 0.5).astype(np.uint8), mode="RGB").save(em_path, optimize=True)
        # Also save a preview to cache for quick inspection
        Image.fromarray((em * 255.0 + 0.5).astype(np.uint8), mode="RGB").resize((320, 320)).save(
            os.path.join(CACHE_DIR, f"{species_id}_em_preview.png")
        )
        em_mode = f"extracted ({nz_pct:.2f}%)"

    return albedo_path, normal_path, rough_path, em_path, em_mode


def wire_pbr_material(mesh_obj, species_id, albedo_path, normal_path, rough_path, em_path, em_strength):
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
    bsdf.inputs["Emission Strength"].default_value = em_strength


# ---------------------------------------------------------------------------
# Mesh Loading (weld BEFORE decimate!)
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

    # Weld BEFORE decimate so seams don't tear open
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.mesh.remove_doubles(threshold=1e-5)
    bpy.ops.object.mode_set(mode="OBJECT")

    weld_tris = len(obj.data.polygons)
    mod = obj.modifiers.new("Decimate", "DECIMATE")
    mod.decimate_type = "COLLAPSE"
    mod.ratio = float(TARGET_TRIS) / max(1, weld_tris)
    mod.use_collapse_triangulate = True
    bpy.ops.object.modifier_apply(modifier=mod.name)

    # Strip loose unused vertices & re-weld exact duplicates
    bm = bmesh.new()
    bm.from_mesh(obj.data)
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
# Skeleton Specs (derived from actual vertex cluster measurements & ortho views)
# Tuple: (name, parent, head_xyz, tail_xyz, use_deform, zone_tag)
# ---------------------------------------------------------------------------
def get_skeleton_spec(species_id):
    if species_id == "carapaca_prismatica":
        # 26 bones total: 10 core/shell/head/jaw/tail + 16 pillar legs (4x4)
        bones = [
            ("Root",       None,      (0.0,   0.00, 0.00), (0.0,   0.00, 0.25), False, "root"),
            ("Pelvis",     "Root",    (0.0,   0.26, 0.56), (0.0,   0.00, 0.62), True,  "core"),
            ("Spine1",     "Pelvis",  (0.0,   0.00, 0.62), (0.0,  -0.28, 0.64), True,  "core"),
            ("Spine2",     "Spine1",  (0.0,  -0.28, 0.64), (0.0,  -0.54, 0.66), True,  "core"),
            ("ShellDome",  "Spine1",  (0.0,   0.04, 0.80), (0.0,  -0.02, 1.18), True,  "shell"),
            ("ShellRim_L", "Spine1",  (0.32,  0.00, 0.72), (0.76,  0.00, 0.68), True,  "rim_L"),
            ("ShellRim_R", "Spine1",  (-0.32, 0.00, 0.72), (-0.76, 0.00, 0.68), True,  "rim_R"),
            ("Head",       "Spine2",  (0.0,  -0.54, 0.68), (0.0,  -0.90, 0.74), True,  "head"),
            ("Jaw",        "Head",    (0.0,  -0.54, 0.55), (0.0,  -0.88, 0.48), True,  "jaw"),
            ("Tail",       "Pelvis",  (0.0,   0.46, 0.58), (0.0,   0.90, 0.56), True,  "tail"),
        ]
        for side, s in [("L", 1.0), ("R", -1.0)]:
            bones += [
                (f"Hip_F_{side}",   "Spine2",         (0.36*s, -0.40, 0.46), (0.36*s, -0.39, 0.30), True, f"fleg_{side}"),
                (f"Knee_F_{side}",  f"Hip_F_{side}",  (0.36*s, -0.39, 0.30), (0.40*s, -0.42, 0.16), True, f"fleg_{side}"),
                (f"Ankle_F_{side}", f"Knee_F_{side}", (0.40*s, -0.42, 0.16), (0.46*s, -0.49, 0.06), True, f"fleg_{side}"),
                (f"Foot_F_{side}",  f"Ankle_F_{side}",(0.46*s, -0.49, 0.06), (0.47*s, -0.60, 0.02), True, f"fleg_{side}"),
                (f"Hip_B_{side}",   "Pelvis",         (0.38*s,  0.34, 0.46), (0.36*s,  0.34, 0.30), True, f"bleg_{side}"),
                (f"Knee_B_{side}",  f"Hip_B_{side}",  (0.36*s,  0.34, 0.30), (0.41*s,  0.38, 0.16), True, f"bleg_{side}"),
                (f"Ankle_B_{side}", f"Knee_B_{side}", (0.41*s,  0.38, 0.16), (0.47*s,  0.42, 0.06), True, f"bleg_{side}"),
                (f"Foot_B_{side}",  f"Ankle_B_{side}",(0.47*s,  0.42, 0.06), (0.48*s,  0.52, 0.02), True, f"bleg_{side}"),
            ]
        assert len(bones) == 26
        return bones

    if species_id == "sentinela_plasma":
        # 30 bones total: 14 core/spire/crown/orb/flanges + 16 tall pillar legs (4x4)
        bones = [
            ("Root",            None,        (0.0,   0.00, 0.00), (0.0,   0.00, 0.25), False, "root"),
            ("Pelvis",          "Root",      (0.0,   0.00, 0.68), (0.0,  -0.01, 0.86), True,  "core"),
            ("Spine1",          "Pelvis",    (0.0,  -0.01, 0.86), (0.0,  -0.02, 1.06), True,  "core"),
            ("Spine2",          "Spine1",    (0.0,  -0.02, 1.06), (0.0,  -0.02, 1.26), True,  "core"),
            ("CoreRune",        "Spine2",    (0.0,  -0.14, 1.04), (0.0,  -0.22, 1.20), True,  "rune"),
            ("Spine3",          "Spine2",    (0.0,  -0.02, 1.26), (0.0,  -0.02, 1.44), True,  "core"),
            ("CrownBase",       "Spine3",    (0.0,  -0.02, 1.44), (0.0,   0.00, 1.56), True,  "crown"),
            # Dedicated floating plasma orb bone inside crown cradle (from native emissive 3D probe!)
            ("PlasmaOrb",       "CrownBase", (0.0,  -0.12, 1.55), (0.0,  -0.12, 1.72), True,  "orb"),
            ("CrownHorn_In_L",  "CrownBase", (0.14,  0.08, 1.48), (0.20,  0.12, 1.88), True,  "horn_L"),
            ("CrownHorn_In_R",  "CrownBase", (-0.14, 0.08, 1.48), (-0.20, 0.12, 1.88), True,  "horn_R"),
            ("CrownHorn_Out_L", "CrownBase", (0.24, -0.06, 1.38), (0.38, -0.08, 1.72), True,  "horn_L"),
            ("CrownHorn_Out_R", "CrownBase", (-0.24,-0.06, 1.38), (-0.38,-0.08, 1.72), True,  "horn_R"),
            ("Prow_L",          "Spine3",    (0.11, -0.18, 1.24), (0.18, -0.26, 1.44), True,  "prow_L"),
            ("Prow_R",          "Spine3",    (-0.11,-0.18, 1.24), (-0.18,-0.26, 1.44), True,  "prow_R"),
        ]
        for side, s in [("L", 1.0), ("R", -1.0)]:
            bones += [
                (f"Hip_F_{side}",   "Pelvis",         (0.16*s, -0.14, 0.74), (0.24*s, -0.22, 0.48), True, f"fleg_{side}"),
                (f"Knee_F_{side}",  f"Hip_F_{side}",  (0.24*s, -0.22, 0.48), (0.29*s, -0.24, 0.24), True, f"fleg_{side}"),
                (f"Ankle_F_{side}", f"Knee_F_{side}", (0.29*s, -0.24, 0.24), (0.31*s, -0.26, 0.08), True, f"fleg_{side}"),
                (f"Foot_F_{side}",  f"Ankle_F_{side}",(0.31*s, -0.26, 0.08), (0.33*s, -0.34, 0.02), True, f"fleg_{side}"),
                (f"Hip_B_{side}",   "Pelvis",         (0.15*s,  0.13, 0.74), (0.21*s,  0.19, 0.48), True, f"bleg_{side}"),
                (f"Knee_B_{side}",  f"Hip_B_{side}",  (0.21*s,  0.19, 0.48), (0.23*s,  0.28, 0.24), True, f"bleg_{side}"),
                (f"Ankle_B_{side}", f"Knee_B_{side}", (0.23*s,  0.28, 0.24), (0.25*s,  0.28, 0.08), True, f"bleg_{side}"),
                (f"Foot_B_{side}",  f"Ankle_B_{side}",(0.25*s,  0.28, 0.08), (0.25*s,  0.34, 0.02), True, f"bleg_{side}"),
            ]
        assert len(bones) == 30
        return bones

    if species_id == "mente_multiocular":
        # 27 bones total: Root + Pelvis + BrainStem + 5 lobes + SlitMaw + 6 golden eyes + 12 pillar legs (4x3)
        bones = [
            ("Root",       None,         (0.0,   0.00, 0.00), (0.0,   0.00, 0.25), False, "root"),
            ("Pelvis",     "Root",       (0.0,   0.00, 0.54), (0.0,   0.00, 0.76), True,  "core"),
            ("BrainStem",  "Pelvis",     (0.0,   0.00, 0.76), (0.0,   0.00, 1.18), True,  "core"),
            ("Lobe_Top",   "BrainStem",  (0.0,  -0.02, 1.38), (0.0,  -0.02, 1.84), True,  "lobe_top"),
            ("Lobe_Front", "BrainStem",  (0.0,  -0.36, 1.14), (0.0,  -0.78, 1.18), True,  "lobe_front"),
            ("Lobe_Back",  "BrainStem",  (0.0,   0.36, 1.14), (0.0,   0.86, 1.16), True,  "lobe_back"),
            ("Lobe_L",     "BrainStem",  (0.32,  0.00, 1.16), (0.76, -0.02, 1.18), True,  "lobe_L"),
            ("Lobe_R",     "BrainStem",  (-0.32, 0.00, 1.16), (-0.76,-0.02, 1.18), True,  "lobe_R"),
            ("SlitMaw",    "Lobe_Front", (0.0,  -0.72, 0.88), (0.0,  -0.92, 0.84), True,  "maw"),
            # 6 dedicated golden eye bones anchored to exact measured eye clusters!
            ("Eye_Top_L",  "Lobe_L",     ( 0.26, -0.66, 1.44), ( 0.30, -0.78, 1.46), True, "eye_L"),
            ("Eye_Top_R",  "Lobe_R",     (-0.26, -0.66, 1.43), (-0.30, -0.78, 1.45), True, "eye_R"),
            ("Eye_Mid_L",  "Lobe_Front", ( 0.24, -0.74, 1.20), ( 0.27, -0.87, 1.22), True, "eye_L"),
            ("Eye_Mid_R",  "Lobe_Front", (-0.22, -0.76, 1.14), (-0.25, -0.89, 1.15), True, "eye_R"),
            ("Eye_Low_L",  "Lobe_Front", ( 0.28, -0.70, 0.84), ( 0.32, -0.84, 0.85), True, "eye_L"),
            ("Eye_Low_R",  "Lobe_Front", (-0.18, -0.70, 0.76), (-0.20, -0.84, 0.76), True, "eye_R"),
        ]
        for side, s in [("L", 1.0), ("R", -1.0)]:
            bones += [
                (f"Hip_F_{side}",  "Pelvis",        (0.36*s, -0.34, 0.56), (0.44*s, -0.39, 0.30), True, f"fleg_{side}"),
                (f"Knee_F_{side}", f"Hip_F_{side}", (0.44*s, -0.39, 0.30), (0.48*s, -0.41, 0.12), True, f"fleg_{side}"),
                (f"Foot_F_{side}", f"Knee_F_{side}",(0.48*s, -0.41, 0.12), (0.50*s, -0.45, 0.02), True, f"fleg_{side}"),
                (f"Hip_B_{side}",  "Pelvis",        (0.36*s,  0.34, 0.56), (0.44*s,  0.36, 0.30), True, f"bleg_{side}"),
                (f"Knee_B_{side}", f"Hip_B_{side}", (0.44*s,  0.36, 0.30), (0.49*s,  0.36, 0.12), True, f"bleg_{side}"),
                (f"Foot_B_{side}", f"Knee_B_{side}",(0.49*s,  0.36, 0.12), (0.50*s,  0.38, 0.02), True, f"bleg_{side}"),
            ]
        assert len(bones) == 27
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
        if zt.endswith("_L"):
            compat[x < -0.02, j] = 0.02
        elif zt.endswith("_R"):
            compat[x > 0.02, j] = 0.02

        if species_id == "carapaca_prismatica":
            if zt == "shell":
                compat[(z < 0.72) | (np.abs(x) > 0.56) | (np.abs(y) > 0.62), j] = 0.04
            elif zt.startswith("rim_"):
                compat[(z < 0.50) | (z > 0.96) | (np.abs(x) < 0.28), j] = 0.04
            elif zt == "head":
                compat[(y > -0.45) | (z < 0.58) | (z > 0.88) | (np.abs(x) > 0.48), j] = 0.03
            elif zt == "jaw":
                compat[(y > -0.45) | (z > 0.62) | (z < 0.34) | (np.abs(x) > 0.44), j] = 0.03
            elif zt == "tail":
                compat[(y < 0.40) | (z < 0.40) | (z > 0.82), j] = 0.04
            elif zt.startswith("fleg_"):
                compat[(z > 0.52) | (y > 0.05), j] = 0.03
            elif zt.startswith("bleg_"):
                compat[(z > 0.52) | (y < -0.05), j] = 0.03

        elif species_id == "sentinela_plasma":
            if zt == "orb":
                d_orb = np.linalg.norm(pts - np.array([0.0, -0.14, 1.55], dtype=np.float32), axis=1)
                compat[(d_orb > 0.145) | (y > -0.06) | (z < 1.44) | (z > 1.67) | (np.abs(x) > 0.125), j] = 0.01
            elif zt.startswith("horn_"):
                compat[(z < 1.34) | (np.abs(x) < 0.10), j] = 0.03
            elif zt.startswith("prow_"):
                compat[(z < 1.18) | (z > 1.50) | (y > -0.08), j] = 0.04
            elif zt == "rune":
                compat[(z < 0.94) | (z > 1.28) | (y > -0.02), j] = 0.06
            elif zt == "crown":
                compat[(z < 1.38), j] = 0.05
            elif zt.startswith("fleg_"):
                compat[(z > 0.82) | (y > 0.03), j] = 0.03
            elif zt.startswith("bleg_"):
                compat[(z > 0.82) | (y < -0.03), j] = 0.03
            elif zt == "core":
                compat[(z < 0.62) | (z > 1.52), j] = 0.06

        elif species_id == "mente_multiocular":
            if zt == "maw":
                compat[(y > -0.62) | (np.abs(x) > 0.16) | (z < 0.68) | (z > 1.10), j] = 0.02
            elif zt.startswith("eye_"):
                compat[(y > -0.58) | (z < 0.64) | (z > 1.60), j] = 0.02
            elif zt == "lobe_top":
                compat[(z < 1.30), j] = 0.05
            elif zt == "lobe_front":
                compat[(y > -0.10) | (z < 0.56), j] = 0.04
            elif zt == "lobe_back":
                compat[(y < 0.10) | (z < 0.56), j] = 0.04
            elif zt == "lobe_L":
                compat[(x < 0.08) | (z < 0.56), j] = 0.04
            elif zt == "lobe_R":
                compat[(x > -0.08) | (z < 0.56), j] = 0.04
            elif zt.startswith("fleg_"):
                compat[(z > 0.64) | (y > 0.04), j] = 0.02
            elif zt.startswith("bleg_"):
                compat[(z > 0.64) | (y < -0.04), j] = 0.02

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

    sharpness = {
        "carapaca_prismatica": 0.055,
        "sentinela_plasma":    0.040,
        "mente_multiocular":   0.050,
    }.get(species_id, 0.045)

    min_d = np.min(eff_d, axis=1, keepdims=True)
    sigma = np.maximum(sharpness, min_d * 0.45)
    logits = -((eff_d - min_d) / sigma) ** 2
    logits = np.clip(logits, -40.0, 0.0)
    W = np.exp(logits)
    W /= np.maximum(1e-12, W.sum(axis=1, keepdims=True))

    # Build sparse edge adjacency for 3-pass Laplacian smoothing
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

    # Clamp strictly to top-4 weights/vertex and normalize sum == 1.0
    top_idx = np.argpartition(W, -4, axis=1)[:, -4:]
    top_vals = np.take_along_axis(W, top_idx, axis=1)
    top_vals = np.maximum(top_vals, 0.0)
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

    # Quick primary-bone count audit (e.g. PlasmaOrb, Eye_*, Jaw)
    primary = top_idx[np.arange(n_v), np.argmax(top_vals, axis=1)]
    counts = {bn: int((primary == bi).sum()) for bi, bn in enumerate(bone_names)}
    if species_id == "sentinela_plasma":
        print(f"  [WEIGHT_CHECK] PlasmaOrb={counts.get('PlasmaOrb', 0)} CoreRune={counts.get('CoreRune', 0)}")
    elif species_id == "mente_multiocular":
        eye_c = {k: v for k, v in counts.items() if k.startswith("Eye_") or k == "SlitMaw"}
        print(f"  [WEIGHT_CHECK] {eye_c}")
    elif species_id == "carapaca_prismatica":
        print(f"  [WEIGHT_CHECK] Head={counts.get('Head', 0)} Jaw={counts.get('Jaw', 0)} ShellDome={counts.get('ShellDome', 0)}")

    return n_v, int(bad.sum())


# ---------------------------------------------------------------------------
# Animation Helpers (strictly periodic loops + smooth world-aligned rotations)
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


def env_attack(t, windup_end=0.30, strike_peak=0.50, recover_end=0.94):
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

    # --- 1. PM_CARAPACA_PRISMATICA (Crystalline Shell Tortoise, Grounded, 26 bones) ---
    if species_id == "carapaca_prismatica":
        if clip_name == "Spawn":
            e = smoothstep(u)
            pop = pulse(u, 0.72, 0.24)
            wl("Pelvis", 0.0, 0.0, -0.30 * (1.0 - e))
            wr("Pelvis", -12 * (1 - e), 0, 0)
            wr("Head", 14 * (1 - e) - 10 * pop, 0, 0)
            wr("Jaw", -24 * pop, 0, 0)
            dome = 1.0 + 0.14 * pop
            ws("ShellDome", dome, dome, dome)
            for side in ("L", "R"):
                s = 1 if side == "L" else -1
                wr(f"Hip_F_{side}", 24 * (1 - e), 18 * s * (1 - e), 0)
                wr(f"Hip_B_{side}", -22 * (1 - e), -16 * s * (1 - e), 0)
        elif clip_name == "Idle":
            b1 = math.sin(two_pi * u)
            b2 = math.sin(two_pi * 2.0 * u)
            wl("Pelvis", 0.0, 0.0, 0.020 * b1)
            wr("Spine1", 2.5 * b1, 1.8 * math.sin(two_pi * u), 0)
            wr("Head", -3.5 * b1, 0, 3.5 * b1)
            wr("Jaw", -8.0 * (0.5 - 0.5 * math.cos(two_pi * 2.0 * u)), 0, 0)
            wr("Tail", 5.0 * b1, 0, 4.0 * b2)
            # Soft crystalline breathing shimmer
            dome = 1.0 + 0.055 * (0.5 - 0.5 * math.cos(two_pi * 2.0 * u))
            ws("ShellDome", dome, dome, dome * 1.02)
            rim = 1.0 + 0.03 * (0.5 - 0.5 * math.cos(two_pi * u))
            ws("ShellRim_L", rim, rim, rim)
            ws("ShellRim_R", rim, rim, rim)
        elif clip_name == "Walk":
            # Heavy armored tortoise diagonal lumber (FL+BR vs FR+BL)
            p1 = math.sin(two_pi * u)
            c1 = math.cos(two_pi * u)
            p2 = math.sin(two_pi * 2.0 * u)
            wl("Pelvis", 0.03 * p1, 0.0, 0.045 * abs(p1))
            wr("Pelvis", 4.0 * p2, 6.0 * p1, 5.5 * p1)
            wr("Head", -4.0 * p2, 0, -5.0 * p1)
            wr("Jaw", -6.0 * abs(p1), 0, 0)
            wr("Tail", 6.0 * p2, 0, -9.0 * p1)
            for side in ("L", "R"):
                s = 1 if side == "L" else -1
                lift_f = max(0.0, s * c1)
                lift_b = max(0.0, -s * c1)
                wr(f"Hip_F_{side}", 26 * s * p1, -8 * s * lift_f, 0)
                wr(f"Knee_F_{side}", -24 * lift_f, 0, 0)
                wr(f"Foot_F_{side}", 16 * lift_f, 0, 0)
                wr(f"Hip_B_{side}", -26 * s * p1, -8 * s * lift_b, 0)
                wr(f"Knee_B_{side}", 24 * lift_b, 0, 0)
                wr(f"Foot_B_{side}", -16 * lift_b, 0, 0)
        elif clip_name == "Attack":
            # Armored snap-chomp lunge!
            a = env_attack(u, 0.30, 0.50, 0.94)
            snap = pulse(u, 0.50, 0.16)
            wl("Pelvis", 0.0, -0.22 * max(0, a), 0.06 * snap - 0.08 * max(0, -a))
            wr("Pelvis", 14 * a, 0, 0)
            wr("Head", -18 * snap + 10 * max(0, -a), 0, 0)
            wr("Jaw", -38 * snap + 8 * max(0, -a), 0, 0)
            ws("ShellDome", 1.0 + 0.08 * snap, 1.0 + 0.08 * snap, 1.0 + 0.10 * snap)
            for side in ("L", "R"):
                wr(f"Hip_F_{side}", -26 * a, 0, 0)
                wr(f"Hip_B_{side}", 22 * a, 0, 0)
        elif clip_name == "Defend":
            # Cyan Gem Rampart — hunkers flat to ground, legs tucked tightly under shell!
            g = pulse(u, 0.45, 0.44)
            wl("Pelvis", 0.0, 0.0, -0.26 * g)
            wr("Pelvis", 8 * g, 0, 0)
            wr("Head", 12 * g, 0, 0)
            wr("Jaw", 6 * g, 0, 0)
            ws("ShellDome", 1.0 + 0.10 * g, 1.0 + 0.10 * g, 1.0 + 0.14 * g)
            for side in ("L", "R"):
                s = 1 if side == "L" else -1
                wr(f"Hip_F_{side}", 22 * g, 24 * s * g, 0)
                wr(f"Hip_B_{side}", -20 * g, -22 * s * g, 0)
        elif clip_name == "CastMagic":
            # Prismatic dome crystal resonance!
            ch = pulse(u, 0.52, 0.40)
            vib = math.sin(u * 10.0 * math.pi) * ch
            wl("Pelvis", 0.0, 0.0, 0.05 * ch + 0.015 * vib)
            wr("Spine1", -5 * ch, 0, 0)
            wr("Head", -12 * ch, 0, 0)
            wr("Jaw", -24 * ch, 0, 0)
            ds = 1.0 + 0.20 * ch + 0.04 * vib
            ws("ShellDome", ds, ds, ds * 1.06)
            rs = 1.0 + 0.12 * ch
            ws("ShellRim_L", rs, rs, rs)
            ws("ShellRim_R", rs, rs, rs)
        elif clip_name == "Skill":
            # Prism-Back Quake — heavy rise & seismic ground slam!
            wind = pulse(u, 0.22, 0.20)
            rise = pulse(u, 0.46, 0.18)
            slam = pulse(u, 0.72, 0.18)
            wl("Pelvis", 0.0, -0.06 * slam, -0.18 * wind + 0.52 * rise - 0.24 * slam)
            wr("Pelvis", 14 * wind - 18 * rise + 22 * slam, 0, 0)
            wr("Head", -14 * rise + 18 * slam, 0, 0)
            wr("Jaw", -34 * slam, 0, 0)
            ds = 1.0 + 0.24 * (rise + slam)
            ws("ShellDome", ds, ds, ds * 1.08)
            for side in ("L", "R"):
                wr(f"Hip_F_{side}", 32 * rise - 26 * slam, 0, 0)
                wr(f"Hip_B_{side}", -32 * rise + 22 * slam, 0, 0)
        elif clip_name == "Death":
            # Capsizes heavily sideways onto shell rim, legs splayed limp; holds F42..F52
            d = ease_in_out(min(1.0, u / 0.80))
            stagger = pulse(u, 0.22, 0.18)
            wl("Pelvis", 0.0, 0.08 * d, 0.06 * stagger - 0.26 * d)
            wr("Pelvis", 10 * d, 72 * d, 12 * d)
            wr("Head", 18 * d, -14 * d, 0)
            wr("Jaw", -28 * d, 0, 0)
            for side in ("L", "R"):
                s = 1 if side == "L" else -1
                wr(f"Hip_F_{side}", 26 * d, 32 * s * d, 0)
                wr(f"Hip_B_{side}", -24 * d, -30 * s * d, 0)

    # --- 2. PM_SENTINELA_PLASMA (Twisted Obsidian Spire Sentinel, Hovering 0.65m, 30 bones) ---
    elif species_id == "sentinela_plasma":
        if clip_name == "Spawn":
            e = smoothstep(u)
            bloom = pulse(u, 0.72, 0.24)
            wl("Pelvis", 0.0, 0.0, -0.36 * (1 - e) + 0.12 * bloom)
            wr("Spine2", 18 * (1 - e), 0, 32 * (1 - e))
            os_ = 0.25 + 0.75 * e + 0.30 * bloom
            ws("PlasmaOrb", os_, os_, os_)
            for side in ("L", "R"):
                s = 1 if side == "L" else -1
                wr(f"CrownHorn_In_{side}", 0, -24 * s * (1 - e) + 14 * s * bloom, 0)
                wr(f"CrownHorn_Out_{side}", 0, -28 * s * (1 - e) + 18 * s * bloom, 0)
                wr(f"Prow_{side}", 16 * (1 - e), -14 * s * (1 - e), 0)
        elif clip_name == "Idle":
            b1 = math.sin(two_pi * u)
            b2 = math.sin(two_pi * 2.0 * u)
            sw = math.sin(two_pi * u)
            # Smooth levitation bob + majestic slow counter-twist!
            wl("Pelvis", 0.015 * sw, 0.0, 0.075 * b1)
            wr("Spine1", 2.5 * b1, 0, 5.0 * sw)
            wr("Spine2", 3.0 * b1, 0, 7.0 * sw)
            wr("Spine3", -3.0 * b1, 2.5 * sw, -6.0 * sw)
            # Dedicated PlasmaOrb levitates, breathes & subtly spins!
            wl("PlasmaOrb", 0.012 * sw, -0.018 * (0.5 - 0.5 * math.cos(two_pi * u)), 0.048 * math.sin(two_pi * 2.0 * u))
            wr("PlasmaOrb", 0, 0, 22.0 * b1)
            os_ = 1.0 + 0.18 * (0.5 - 0.5 * math.cos(two_pi * 2.0 * u))
            ws("PlasmaOrb", os_, os_, os_)
            # Glowing rune band pulse
            rn = 1.0 + 0.09 * (0.5 - 0.5 * math.cos(two_pi * 2.0 * u))
            ws("CoreRune", rn, rn, rn)
            for side in ("L", "R"):
                s = 1 if side == "L" else -1
                wr(f"CrownHorn_In_{side}", 4.0 * b1, 6.0 * s * (0.5 + 0.5 * b2), 0)
                wr(f"CrownHorn_Out_{side}", 0, 9.0 * s * (0.5 + 0.5 * b1), 0)
                wr(f"Prow_{side}", -5.0 * b1, 4.0 * s * b1, 0)
                # Slightly relaxed dangling hover legs
                wr(f"Hip_F_{side}", 10.0 * (0.5 + 0.5 * b1), 0, 0)
                wr(f"Hip_B_{side}", -10.0 * (0.5 + 0.5 * b1), 0, 0)
        elif clip_name == "Walk":
            # Hover-gliding menacing stride with trailing legs & forward-leaning spire
            p1 = math.sin(two_pi * u)
            c1 = math.cos(two_pi * u)
            p2 = math.sin(two_pi * 2.0 * u)
            wl("Pelvis", 0.025 * p1, -0.02 * p2, 0.08 * abs(p1))
            wr("Pelvis", 10.0, 4.0 * p1, 6.0 * p1)
            wr("Spine2", -4.0 * p2, 0, -8.0 * p1)
            wl("PlasmaOrb", 0.0, -0.03 * abs(p1), 0.035 * p2)
            os_ = 1.0 + 0.14 * abs(p1)
            ws("PlasmaOrb", os_, os_, os_)
            for side in ("L", "R"):
                s = 1 if side == "L" else -1
                lift_f = max(0.0, s * c1)
                lift_b = max(0.0, -s * c1)
                wr(f"Hip_F_{side}", 24 * s * p1 + 8, 0, 0)
                wr(f"Knee_F_{side}", -28 * lift_f, 0, 0)
                wr(f"Hip_B_{side}", -24 * s * p1 + 8, 0, 0)
                wr(f"Knee_B_{side}", 26 * lift_b, 0, 0)
                wr(f"CrownHorn_Out_{side}", 0, 10 * s * abs(p2), 0)
        elif clip_name == "Attack":
            # Sovereign orb lance — leans forward, crown horns peel open, orb surges forward cleanly!
            a = env_attack(u, 0.30, 0.48, 0.94)
            snap = pulse(u, 0.48, 0.16)
            wl("Pelvis", 0.0, -0.18 * max(0, a), 0.06 * snap - 0.05 * max(0, -a))
            wr("Spine1", 10 * a, 0, 0)
            wr("Spine3", 12 * a, 0, 0)
            wl("PlasmaOrb", 0.0, -0.06 * snap, 0.03 * snap)
            os_ = 1.0 + 0.24 * snap
            ws("PlasmaOrb", os_, os_, os_)
            ws("CoreRune", 1.0 + 0.18 * snap, 1.0 + 0.18 * snap, 1.0 + 0.18 * snap)
            for side in ("L", "R"):
                s = 1 if side == "L" else -1
                wr(f"CrownHorn_In_{side}", -14 * snap, 18 * s * snap - 10 * s * max(0, -a), 0)
                wr(f"CrownHorn_Out_{side}", -12 * snap, 26 * s * snap, 0)
                wr(f"Prow_{side}", -16 * snap, 14 * s * snap, 0)
        elif clip_name == "Defend":
            # Obsidian Rune Aegis — horns & prows fold tightly inward guarding the PlasmaOrb!
            g = pulse(u, 0.45, 0.44)
            wl("Pelvis", 0.0, 0.06 * g, -0.14 * g)
            wr("Spine2", -6 * g, 0, 0)
            os_ = 1.0 - 0.20 * g
            ws("PlasmaOrb", os_, os_, os_)
            ws("CoreRune", 1.0 + 0.18 * g, 1.0 + 0.18 * g, 1.0 + 0.18 * g)
            for side in ("L", "R"):
                s = 1 if side == "L" else -1
                wr(f"CrownHorn_In_{side}", 18 * g, -22 * s * g, 0)
                wr(f"CrownHorn_Out_{side}", 14 * g, -26 * s * g, 0)
                wr(f"Prow_{side}", 18 * g, -20 * s * g, 0)
                wr(f"Hip_F_{side}", 12 * g, 10 * s * g, 0)
                wr(f"Hip_B_{side}", -12 * g, -10 * s * g, 0)
        elif clip_name == "CastMagic":
            # Sovereign Orb Channeling — rises aloft, orb pulses cleanly inside flared crown!
            ch = pulse(u, 0.52, 0.40)
            vib = math.sin(u * 10.0 * math.pi) * ch
            wl("Pelvis", 0.0, 0.0, 0.18 * ch)
            wr("Spine1", -8 * ch, 0, 12 * ch)
            wr("Spine3", -10 * ch, 0, -14 * ch)
            wl("PlasmaOrb", 0.0, -0.02 * ch, 0.06 * ch + 0.015 * vib)
            os_ = 1.0 + 0.22 * ch + 0.05 * vib
            ws("PlasmaOrb", os_, os_, os_)
            ws("CoreRune", 1.0 + 0.20 * ch, 1.0 + 0.20 * ch, 1.0 + 0.20 * ch)
            for side in ("L", "R"):
                s = 1 if side == "L" else -1
                wr(f"CrownHorn_In_{side}", -14 * ch, 20 * s * ch, 0)
                wr(f"CrownHorn_Out_{side}", -10 * ch, 28 * s * ch, 0)
                wr(f"Prow_{side}", -12 * ch, 12 * s * ch, 0)
        elif clip_name == "Skill":
            # Plasma Crown Supernova — spiral ascent, huge flaring crown & orb pulse!
            wind = pulse(u, 0.20, 0.18)
            peak = pulse(u, 0.54, 0.24)
            slam = pulse(u, 0.76, 0.16)
            wl("Pelvis", 0.0, 0.0, -0.16 * wind + 0.42 * peak - 0.12 * slam)
            wr("Spine1", 0, 0, 26 * peak)
            wr("Spine2", -12 * peak + 16 * slam, 0, 30 * peak)
            wl("PlasmaOrb", 0.0, -0.04 * slam, 0.08 * peak)
            os_ = 1.0 - 0.18 * wind + 0.34 * peak
            ws("PlasmaOrb", os_, os_, os_)
            for side in ("L", "R"):
                s = 1 if side == "L" else -1
                wr(f"CrownHorn_In_{side}", -18 * peak, 30 * s * peak - 18 * s * wind, 0)
                wr(f"CrownHorn_Out_{side}", -16 * peak, 36 * s * peak - 20 * s * wind, 0)
                wr(f"Prow_{side}", -20 * peak, 18 * s * peak, 0)
        elif clip_name == "Death":
            # Drops from hover, topples sideways with orb collapsing/extinguishing; holds F42..F52
            d = ease_in_out(min(1.0, u / 0.80))
            stagger = pulse(u, 0.22, 0.18)
            wl("Pelvis", 0.0, 0.10 * d, 0.08 * stagger - 0.48 * d)
            wr("Pelvis", 16 * d, 78 * d, 12 * d)
            wr("Spine2", 18 * d, -14 * d, 0)
            os_ = max(0.08, 1.0 - 0.88 * d)
            ws("PlasmaOrb", os_, os_, os_)
            for side in ("L", "R"):
                s = 1 if side == "L" else -1
                wr(f"CrownHorn_In_{side}", 16 * d, -18 * s * d, 0)
                wr(f"Hip_F_{side}", 24 * d, 18 * s * d, 0)
                wr(f"Hip_B_{side}", -22 * d, -18 * s * d, 0)

    # --- 3. PM_MENTE_MULTIOCULAR (Brain-Lobed Multi-Ocular Horror, Hovering 0.40m, 27 bones) ---
    elif species_id == "mente_multiocular":
        eyes = ("Eye_Top_L", "Eye_Top_R", "Eye_Mid_L", "Eye_Mid_R", "Eye_Low_L", "Eye_Low_R")
        lobes = ("Lobe_Top", "Lobe_Front", "Lobe_Back", "Lobe_L", "Lobe_R")
        if clip_name == "Spawn":
            e = smoothstep(u)
            swell = pulse(u, 0.72, 0.24)
            wl("Pelvis", 0.0, 0.0, -0.34 * (1 - e) + 0.08 * swell)
            for idx, lb in enumerate(lobes):
                sc = 0.72 + 0.28 * e + 0.14 * swell
                ws(lb, sc, sc, sc)
            for ey in eyes:
                es = 0.30 + 0.70 * e + 0.22 * swell
                ws(ey, es, es, es)
            ws("SlitMaw", 1.0 + 0.35 * swell, 1.0, 1.0 + 0.20 * swell)
        elif clip_name == "Idle":
            b1 = math.sin(two_pi * u)
            b2 = math.sin(two_pi * 2.0 * u)
            sw = math.sin(two_pi * u)
            # Creepy hovering float + phased brain-lobe pulsing!
            wl("Pelvis", 0.02 * sw, 0.0, 0.055 * b1)
            wr("BrainStem", 3.0 * b1, 2.5 * sw, 4.5 * sw)
            for idx, lb in enumerate(lobes):
                ph = math.sin(two_pi * u + idx * 1.15) - math.sin(idx * 1.15)
                sc = 1.0 + 0.075 * ph
                ws(lb, sc, sc, sc * (1.0 + 0.02 * b2))
            # 6 golden eyes subtly dart & pulse asynchronously (periodic!)
            for idx, ey in enumerate(eyes):
                ep = math.sin(two_pi * u + idx * 1.45) - math.sin(idx * 1.45)
                ep2 = math.sin(two_pi * 2.0 * u + idx * 0.9) - math.sin(idx * 0.9)
                wr(ey, 6.0 * ep2, 0, 10.0 * ep)
                es = 1.0 + 0.12 * (0.5 - 0.5 * math.cos(two_pi * (1.0 + (idx % 2)) * u))
                ws(ey, es, es, es)
            # Slit mouth slow sinister breathing
            mw = 1.0 + 0.20 * (0.5 - 0.5 * math.cos(two_pi * 2.0 * u))
            ws("SlitMaw", mw, 1.0, 1.0 + 0.08 * b2)
            # Hanging fleshy legs gently sway
            for side in ("L", "R"):
                s = 1 if side == "L" else -1
                wr(f"Hip_F_{side}", 7.0 * b1, 4.0 * s * b2, 0)
                wr(f"Hip_B_{side}", -7.0 * b1, -4.0 * s * b2, 0)
        elif clip_name == "Walk":
            # Hover-lurching quadruped brain drift
            p1 = math.sin(two_pi * u)
            c1 = math.cos(two_pi * u)
            p2 = math.sin(two_pi * 2.0 * u)
            wl("Pelvis", 0.03 * p1, -0.02 * p2, 0.065 * abs(p1))
            wr("Pelvis", 5.0 * p2, 5.0 * p1, 6.0 * p1)
            for idx, lb in enumerate(lobes):
                sc = 1.0 + 0.06 * math.sin(two_pi * 2.0 * u)
                ws(lb, sc, sc, sc)
            for side in ("L", "R"):
                s = 1 if side == "L" else -1
                lift_f = max(0.0, s * c1)
                lift_b = max(0.0, -s * c1)
                wr(f"Hip_F_{side}", 26 * s * p1, 0, 0)
                wr(f"Knee_F_{side}", -24 * lift_f, 0, 0)
                wr(f"Hip_B_{side}", -26 * s * p1, 0, 0)
                wr(f"Knee_B_{side}", 24 * lift_b, 0, 0)
        elif clip_name == "Attack":
            # Psi-shriek lunge — slit maw gapes wide, all 6 eyes flare & lunge forward!
            a = env_attack(u, 0.30, 0.50, 0.94)
            snap = pulse(u, 0.50, 0.16)
            wl("Pelvis", 0.0, -0.18 * max(0, a), 0.06 * snap - 0.06 * max(0, -a))
            wr("BrainStem", 12 * a, 0, 0)
            ws("Lobe_Front", 1.0 + 0.07 * snap, 1.0 + 0.08 * snap, 1.0 + 0.06 * snap)
            ws("SlitMaw", 1.0 + 0.48 * snap, 1.0 + 0.15 * snap, 1.0 + 0.18 * snap)
            for ey in eyes:
                es = 1.0 + 0.16 * snap
                ws(ey, es, es, es)
            for side in ("L", "R"):
                wr(f"Hip_F_{side}", -24 * a, 0, 0)
                wr(f"Hip_B_{side}", 20 * a, 0, 0)
        elif clip_name == "Defend":
            # Psychic shell hunch — brain swells tense, legs tuck tight, eyes squint narrow!
            g = pulse(u, 0.45, 0.44)
            wl("Pelvis", 0.0, 0.04 * g, -0.20 * g)
            for lb in lobes:
                ws(lb, 1.0 + 0.06 * g, 1.0 + 0.06 * g, 1.0 + 0.04 * g)
            for ey in eyes:
                ws(ey, 1.0 + 0.05 * g, 1.0, 1.0 - 0.38 * g)
            ws("SlitMaw", 1.0 - 0.40 * g, 1.0, 1.0)
            for side in ("L", "R"):
                s = 1 if side == "L" else -1
                wr(f"Hip_F_{side}", 18 * g, 18 * s * g, 0)
                wr(f"Hip_B_{side}", -18 * g, -18 * s * g, 0)
        elif clip_name == "CastMagic":
            # Golden Synaptic Wave — intense rhythmic lobe throbbing + wide staring eyes!
            ch = pulse(u, 0.52, 0.40)
            vib = math.sin(u * 12.0 * math.pi) * ch
            wl("Pelvis", 0.0, 0.0, 0.14 * ch + 0.015 * vib)
            wr("BrainStem", -7 * ch, 0, 0)
            for idx, lb in enumerate(lobes):
                sc = 1.0 + 0.08 * ch + 0.03 * math.sin(u * 12.0 * math.pi + idx)
                ws(lb, sc, sc, sc)
            for ey in eyes:
                es = 1.0 + 0.18 * ch
                ws(ey, es, es, es)
            ws("SlitMaw", 1.0 + 0.42 * ch, 1.0, 1.0 + 0.18 * ch)
        elif clip_name == "Skill":
            # Six-Eye Psi Cataclysm — levitates high, expands all lobes cleanly, pulses eyes!
            wind = pulse(u, 0.20, 0.18)
            peak = pulse(u, 0.52, 0.24)
            slam = pulse(u, 0.76, 0.16)
            wl("Pelvis", 0.0, 0.0, -0.16 * wind + 0.36 * peak - 0.14 * slam)
            wr("BrainStem", 10 * wind - 12 * peak + 16 * slam, 0, 0)
            for lb in lobes:
                sc = 1.0 - 0.08 * wind + 0.12 * peak
                ws(lb, sc, sc, sc)
            for ey in eyes:
                es = 1.0 + 0.24 * peak
                ws(ey, es, es, es)
            ws("SlitMaw", 1.0 + 0.60 * peak, 1.0, 1.0 + 0.28 * peak)
        elif clip_name == "Death":
            # Drops from hover, deflates sideways, eyes close shut; holds F42..F52
            d = ease_in_out(min(1.0, u / 0.80))
            stagger = pulse(u, 0.22, 0.18)
            wl("Pelvis", 0.0, 0.08 * d, 0.06 * stagger - 0.34 * d)
            wr("Pelvis", 12 * d, 74 * d, 10 * d)
            for lb in lobes:
                sc = 1.0 - 0.22 * d
                ws(lb, sc, sc, sc * (1.0 - 0.14 * d))
            for ey in eyes:
                ws(ey, 1.0, 1.0, max(0.08, 1.0 - 0.90 * d))
            ws("SlitMaw", max(0.15, 1.0 - 0.80 * d), 1.0, 1.0)
            for side in ("L", "R"):
                s = 1 if side == "L" else -1
                wr(f"Hip_F_{side}", 24 * d, 28 * s * d, 0)
                wr(f"Hip_B_{side}", -22 * d, -26 * s * d, 0)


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

    n_bones = len(arm.data.bones)
    assert n_bones == expected_bones, f"{species_id}: expected {expected_bones} bones, got {n_bones}!"

    n_tris = len(me_obj.data.polygons)
    assert MIN_TRIS <= n_tris <= MAX_TRIS, f"{species_id}: tris {n_tris} outside [{MIN_TRIS}, {MAX_TRIS}]!"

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
    assert n_unweighted == 0, f"{species_id}: {n_unweighted} unweighted vertices in FBX!"

    max_w_per_v = max(len(v.groups) for v in me_obj.data.vertices)
    assert max_w_per_v <= 4, f"{species_id}: max weights/vert={max_w_per_v} > 4!"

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
        assert md <= 0.001, f"{species_id}/{cn}: FBX roundtrip seam {md} > 0.001!"

    size_bytes = os.path.getsize(fbx_path)
    assert size_bytes > 200_000, f"{species_id}: FBX too small ({size_bytes} bytes)"

    return {
        "bones": n_bones,
        "tris": n_tris,
        "verts": len(me_obj.data.vertices),
        "loose": loose_v,
        "nans": nans,
        "unweighted": n_unweighted,
        "max_weights_per_vert": max_w_per_v,
        "fbx_bytes": size_bytes,
        "take_map": take_map,
        "frame_ranges": frame_ranges,
        "rt_seams": rt_seams,
        "bbox_size": [round(float(x), 3) for x in me_obj.dimensions],
    }


# ---------------------------------------------------------------------------
# Multi-Pose QA Contact Sheet (3x7) + 512x512 RGBA Studio Bust Portrait
# ---------------------------------------------------------------------------
def setup_qa_scene(mesh_obj, species_id=""):
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_EEVEE"
    scene.render.resolution_x = 320
    scene.render.resolution_y = 320
    scene.render.resolution_percentage = 100
    scene.eevee.taa_render_samples = 6
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_mode = "RGB"
    scene.render.film_transparent = False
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

    # Calibrate exposure so pale pink brain folds retain crisp sculptural contrast!
    k_e, f_e, r_e = (185, 95, 175) if species_id == "mente_multiocular" else (340, 195, 280)
    add_light("Key",  "AREA", (2.6, -2.8, 3.0), (50, 0, 42), k_e, (1.0, 0.96, 0.90))
    add_light("Fill", "AREA", (-2.6, -2.0, 1.8), (68, 0, -52), f_e, (0.72, 0.85, 1.0))
    add_light("Rim",  "AREA", (0.2, 2.8, 2.4), (-125, 0, 180), r_e, (0.85, 0.92, 1.0))

    bb = [mesh_obj.matrix_world @ Vector(c) for c in mesh_obj.bound_box]
    mn = Vector((min(v.x for v in bb), min(v.y for v in bb), min(v.z for v in bb)))
    mx = Vector((max(v.x for v in bb), max(v.y for v in bb), max(v.z for v in bb)))
    center = (mn + mx) * 0.5
    radius = max(mx.x - mn.x, mx.y - mn.y, mx.z - mn.z) * 0.5

    cam_d = bpy.data.cameras.new("QACam")
    cam_d.lens = 42.0
    cam = bpy.data.objects.new("QACam", cam_d)
    bpy.context.collection.objects.link(cam)
    dist = max(2.2, radius * 3.65)
    cam.location = center + Vector((dist * 0.56, -dist * 0.80, dist * 0.28))
    cam.rotation_euler = (center - cam.location).normalized().to_track_quat("-Z", "Y").to_euler()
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

    Image.alpha_composite(im, ov).convert("RGB").save(img_path)


def render_species_qa_and_portrait(species_id, arm_obj, mesh_obj, do_qa=True, do_portrait=True):
    os.makedirs(QA_TILES_DIR, exist_ok=True)
    cam, center, dist = setup_qa_scene(mesh_obj, species_id)
    pb_map = {pb.name: pb for pb in arm_obj.pose.bones}
    arm_obj.animation_data.use_nla = False
    tile_paths = []

    if do_qa:
        poses = [
            ("Skeleton",  None,        0),
            ("Idle",      "Idle",      22),
            ("Walk",      "Walk",      12),
            ("Attack",    "Attack",    16),
            ("Defend",    "Defend",    16),
            ("CastMagic", "CastMagic", 25),
            ("Death",     "Death",     50),
        ]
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
                cam.location = center + Vector((dist * 0.56, -dist * 0.80, dist * 0.28))
            cam.rotation_euler = (center - cam.location).normalized().to_track_quat("-Z", "Y").to_euler()

            tp = os.path.join(QA_TILES_DIR, f"{species_id}_{label}.png")
            bpy.context.scene.render.filepath = tp
            bpy.ops.render.render(write_still=True)

            if label == "Skeleton":
                draw_skeleton_overlay(tp, arm_obj, cam, res=320)
            tile_paths.append((label, tp))

    # 512x512 RGBA transparent studio bust portrait!
    if do_portrait:
        os.makedirs(PORTRAITS_OUT, exist_ok=True)
        scene = bpy.context.scene
        arm_obj.animation_data.action = bpy.data.actions["Idle"]
        bpy.context.scene.frame_set(18)
        bpy.context.view_layer.update()

        scene.render.resolution_x = PORTRAIT_SIZE
        scene.render.resolution_y = PORTRAIT_SIZE
        scene.eevee.taa_render_samples = 12
        scene.render.film_transparent = True
        scene.render.image_settings.color_mode = "RGBA"
        scene.eevee.use_bloom = True
        scene.eevee.bloom_intensity = 0.08

        # Clean studio bust framing with breathing margin per species
        if species_id == "carapaca_prismatica":
            tgt = Vector((0.0, -0.18, 0.62))
            cam.location = tgt + Vector((1.22, -2.30, 0.60))
        elif species_id == "sentinela_plasma":
            tgt = Vector((0.0, -0.06, 1.38))
            cam.location = tgt + Vector((0.76, -1.72, 0.24))
        else:  # mente_multiocular
            tgt = Vector((0.0, -0.16, 1.12))
            cam.location = tgt + Vector((1.18, -2.85, 0.34))
        cam.data.lens = 50.0
        cam.rotation_euler = (tgt - cam.location).normalized().to_track_quat("-Z", "Y").to_euler()

        port_path = os.path.join(PORTRAITS_OUT, f"pm_{species_id}.png")
        scene.render.filepath = port_path
        bpy.ops.render.render(write_still=True)
        print(f"  [PORTRAIT] Saved {port_path}")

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
        font_lbl = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 14)
        font_sub = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf", 12)
    except Exception:
        font_hdr = ImageFont.load_default()
        font_lbl = font_hdr
        font_sub = font_hdr

    for ci, cname in enumerate(cols):
        x = pad_l + ci * tw + tw // 2
        draw.text((x, 26), cname, fill=(140, 225, 255), font=font_hdr, anchor="mm")

    for ri, (sid, stats, em_mode, tile_paths) in enumerate(all_rows):
        y0 = pad_t + ri * th
        draw.rectangle([0, y0, pad_l - 2, y0 + th - 2], fill=(20, 26, 38))
        draw.text((12, y0 + 86), f"pm_{sid}", fill=(245, 248, 255), font=font_lbl)
        draw.text((12, y0 + 114), f"Bones: {stats['bones']}", fill=(160, 220, 255), font=font_sub)
        draw.text((12, y0 + 134), f"Tris: {stats['tris']}", fill=(160, 220, 255), font=font_sub)
        draw.text((12, y0 + 154), f"FBX: {stats['fbx_bytes'] / 1e6:.2f} MB", fill=(160, 255, 190), font=font_sub)
        max_s = max(stats["rt_seams"].values())
        draw.text((12, y0 + 174), f"Seam max: {max_s:.6f}", fill=(160, 255, 190), font=font_sub)
        draw.text((12, y0 + 194), f"Em: {em_mode}", fill=(255, 220, 150), font=font_sub)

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

    target_species = [s for s in SPECIES_LIST if (not args.only or s[0] == args.only)]
    exclude_metas = []
    for sid, _, _, _, _ in target_species:
        exclude_metas.append(os.path.join(MODELS_OUT, f"pm_{sid}.fbx.meta"))
        for suf in ("albedo", "normal", "roughness", "emissive"):
            exclude_metas.append(os.path.join(TEXTURES_OUT, f"tex_pm_{sid}_{suf}.png.meta"))
    used_guids = collect_existing_guids(exclude_metas)

    summary = []
    qa_rows = []
    for sid, zid, exp_bones, has_native_em, em_str in target_species:
        t0 = time.time()
        print(f"\n========== BUILDING pm_{sid} (zip {zid}, target={exp_bones} bones) ==========")
        mesh_obj = load_clean_mesh(sid, zid, use_cache=args.use_cache)
        albedo_p, normal_p, rough_p, em_p, em_mode = build_textures_for_species(sid, zid, has_native_em, mesh_obj)
        wire_pbr_material(mesh_obj, sid, albedo_p, normal_p, rough_p, em_p, em_str)

        arm_obj, spec = build_armature(sid)
        n_v, n_bad = skin_mesh_anatomical(mesh_obj, arm_obj, spec, sid)
        print(f"  [SKIN] verts={n_v} bones={len(spec)} bad_unweighted={n_bad}")

        src_seams = author_all_clips(arm_obj, sid)
        print(f"  [ANIM] source loop seams={src_seams}")

        tiles = render_species_qa_and_portrait(
            sid, arm_obj, mesh_obj,
            do_qa=(not args.skip_qa),
            do_portrait=(not args.skip_portraits),
        )

        fbx_path = os.path.join(MODELS_OUT, f"pm_{sid}.fbx")
        export_fbx(arm_obj, mesh_obj, fbx_path)
        stats = verify_fbx_roundtrip(fbx_path, sid, exp_bones)
        print(f"  [VERIFY] {json.dumps(stats)}")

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
        stats["em_mode"] = em_mode
        dt = time.time() - t0
        print(f"  [DONE] pm_{sid} in {dt:.1f}s | fbx_guid={fbx_guid}")
        summary.append((sid, stats))
        if tiles:
            qa_rows.append((sid, stats, em_mode, tiles))

    if qa_rows:
        assemble_qa_sheet(qa_rows)

    print("\n========== BATCH E SUMMARY ==========")
    for sid, st in summary:
        print(f"pm_{sid}: bones={st['bones']} tris={st['tris']} verts={st['verts']} "
              f"loose={st['loose']} nans={st['nans']} unweighted={st['unweighted']} maxW={st['max_weights_per_vert']} "
              f"fbx={st['fbx_bytes']/1e6:.2f}MB seams={st['rt_seams']} em={st['em_mode']} guid={st['fbx_guid']}")


if __name__ == "__main__":
    main()
