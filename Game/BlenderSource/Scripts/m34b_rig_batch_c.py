"""
Wave-2 Planetary Monsters Rig, 8-Clip Animation, PBR, Portrait & QA Pipeline — Batch C
Species:
  1. pm_tardigrado_ferro   (ZIP 18 GLB + native texture_emissive.png) — Ferrum-IX, Normal, Grounded, 26 bones
  2. pm_quimera_bipartida  (ZIP 19 GLB + native texture_emissive.png) — Ferrum-IX, Elite, Grounded, 29 bones
  3. pm_trilobita_ciano    (ZIP  1 GLB + native texture_emissive.png) — No-Zero, Normal, Grounded, 25 bones
  4. pm_calice_ametista    (ZIP  2 GLB + extracted crystal emissive)  — No-Zero, Elite, Grounded, 27 bones

Usage (Blender 4.0.2):
  blender --background --python Game/BlenderSource/Scripts/m34b_rig_batch_c.py -- [--use-cache] [--only <id>] [--skip-qa] [--skip-portraits]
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
SCRATCH_ROOT = "/home/antigravity/.gemini/jetski/brain/v1/default/jetski_remote_agents_3p_devbox/983b108c-e908-451b-a069-fa2ba65ec636"
EXTRACTED_DIR = "/tmp/m34b_drive/extracted"
CACHE_DIR = os.path.join(SCRATCH_ROOT, "scratch/m34b_rig_c_cache")
QA_OUT = os.path.join(SCRATCH_ROOT, "m34b_rig_c_qa.png")
QA_TILES_DIR = os.path.join(CACHE_DIR, "qa_tiles")
PORTRAITS_OUT = os.path.join(SCRATCH_ROOT, "scratch/m34b_monsters/raw_portraits")

MODELS_OUT = os.path.join(REPO_ROOT, "Game/Assets/Resources/Models/PlanetaryMonsters")
TEXTURES_OUT = os.path.join(REPO_ROOT, "Game/Assets/Resources/Textures/PlanetaryMonsters")
SPACE_FBX_META = os.path.join(REPO_ROOT, "Game/Assets/Resources/Models/SpaceMonsters/sm_alien_fish.fbx.meta")
SPACE_TEX_META_ALBEDO = os.path.join(REPO_ROOT, "Game/Assets/Resources/Textures/SpaceMonsters/tex_sm_alien_fish_albedo.png.meta")
SPACE_TEX_META_NORMAL = os.path.join(REPO_ROOT, "Game/Assets/Resources/Textures/SpaceMonsters/tex_sm_alien_fish_normal.png.meta")

FPS = 30
TARGET_TRIS = 17850  # safely inside [17500, 18000] hard gate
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

# (short_id, zip_id, expected_bones, has_native_emissive)
SPECIES_LIST = [
    ("tardigrado_ferro",  18, 26, True),
    ("quimera_bipartida", 19, 29, True),
    ("trilobita_ciano",    1, 25, True),
    ("calice_ametista",    2, 27, False),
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
        g = hashlib.sha256(f"pm_m34b_c:{seed}:{i}".encode("utf-8")).hexdigest()[:32]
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

    used_ids = set()
    clip_lines = ["    clipAnimations:"]
    body_mask = "01000000010000000100000001000000010000000100000001000000010000000100000001000000010000000100000001000000"
    for clip_name, first_f, last_f, is_loop in CLIPS:
        take_name = take_map[clip_name]
        iid = deterministic_internal_id(f"m34b_c:{species_id}:{clip_name}", used_ids)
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
        assert os.path.exists(real_em), f"Missing native emissive {real_em}"
        em_img = Image.open(real_em).convert("RGB").resize((TEX_SIZE, TEX_SIZE), Image.Resampling.LANCZOS)
        em_arr = np.asarray(em_img, dtype=np.float32) / 255.0
        nz_pct = float((em_arr.max(axis=2) > 0.05).mean() * 100.0)
        print(f"  [EMISSIVE] {species_id}: native active_glow_pixels={nz_pct:.2f}%")
        em_img.save(em_path, optimize=True)
    else:
        alb = np.asarray(albedo_img, dtype=np.float32) / 255.0
        r, g, b = alb[:, :, 0], alb[:, :, 1], alb[:, :, 2]
        lum = 0.299 * r + 0.587 * g + 0.114 * b

        if species_id == "calice_ametista":
            # Amethyst geode interior glow (violet-magenta crystals + 5 cyan-blue iris eyes)
            # + faint magenta crevice glow along the stalk/base stone plates
            def bowl_zone(co):
                # Tilted chalice rim rises from z=1.34 at y=-0.45 up to z=1.88 at y=+0.45
                tilt_z = 1.48 + 0.34 * co[:, 1]
                return np.clip((co[:, 2] - (tilt_z - 0.18)) / 0.16, 0.0, 1.0)

            def core_eye_zone(co):
                d = np.sqrt(co[:, 0] ** 2 + (co[:, 1] + 0.02) ** 2 + (co[:, 2] - 1.56) ** 2)
                return np.clip(1.0 - (d - 0.24) / 0.16, 0.0, 1.0)

            def seam_zone(co):
                return ((co[:, 2] > 0.35) & (co[:, 2] <= 1.48)).astype(np.float32)

            m_bowl = rasterize_3d_mask_to_uv(mesh_obj, TEX_SIZE, bowl_zone)
            m_eyes = rasterize_3d_mask_to_uv(mesh_obj, TEX_SIZE, core_eye_zone)
            m_seam = rasterize_3d_mask_to_uv(mesh_obj, TEX_SIZE, seam_zone)

            # Crystal magenta/violet chromaticity (high R+B relative to G)
            mag = np.clip(((r + b) * 0.5 - g - 0.045) / 0.16, 0.0, 1.0)
            crystal_sig = mag * np.clip((lum - 0.26) / 0.34, 0.0, 1.0) * m_bowl

            # Tiny bright pale-blue irises inside the 5 eyes on the bowl floor
            iris_sig = np.clip((b - r - 0.06) / 0.14, 0.0, 1.0) * np.clip((b - g - 0.01) / 0.10, 0.0, 1.0) * m_eyes

            # Very subtle glowing amethyst veins between dark basalt plates on stalk
            vein_sig = np.clip(((r + b) * 0.5 - g - 0.09) / 0.16, 0.0, 1.0) * np.clip((lum - 0.34) / 0.24, 0.0, 1.0) * m_seam * 0.30

            em = np.zeros_like(alb)
            em += crystal_sig[:, :, None] * np.array([0.92, 0.26, 1.00]) * 0.92
            em += iris_sig[:, :, None] * np.array([0.28, 0.92, 1.00]) * 1.00
            em += vein_sig[:, :, None] * np.array([0.78, 0.22, 0.95]) * 0.55
        else:
            em = np.zeros_like(alb)

        em = np.clip(em, 0.0, 1.0)
        nz_pct = float((em.max(axis=2) > 0.05).mean() * 100.0)
        print(f"  [EMISSIVE] {species_id}: extracted active_glow_pixels={nz_pct:.2f}%")
        Image.fromarray((em * 255.0 + 0.5).astype(np.uint8), mode="RGB").save(em_path, optimize=True)

    return albedo_path, normal_path, rough_path, em_path


def wire_pbr_material(mesh_obj, species_id, albedo_path, normal_path, rough_path, em_path, has_native_em):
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
    bsdf.inputs["Emission Strength"].default_value = 2.0 if has_native_em else 1.55


# ---------------------------------------------------------------------------
# Mesh Loading, Weld BEFORE Decimation & Cleanup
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

    # Weld BEFORE decimate so UV/seam splits don't tear during Collapse decimation
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.mesh.remove_doubles(threshold=1e-5)
    bpy.ops.object.mode_set(mode="OBJECT")

    # Decimate Collapse -> TARGET_TRIS (17.85k, strictly within [17.5k, 18k])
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

    # Re-ground min Z to 0.0 and sanitize NaNs/Infs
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
# Skeleton Specs (measured directly from ortho coordinate grids)
# Tuple: (name, parent, head_xyz, tail_xyz, use_deform, zone_tag)
# ---------------------------------------------------------------------------
def get_skeleton_spec(species_id):
    # 1. pm_tardigrado_ferro — 26 bones (10 center/antennae/maw + 16 leg)
    if species_id == "tardigrado_ferro":
        bones = [
            ("Root",      None,     (0.0,   0.00, 0.00), (0.0,   0.00, 0.24), False, "root"),
            ("Pelvis",    "Root",   (0.0,   0.56, 0.66), (0.0,   0.25, 0.74), True,  "core"),
            ("Spine1",    "Pelvis", (0.0,   0.25, 0.74), (0.0,   0.00, 0.80), True,  "core"),
            ("Spine2",    "Spine1", (0.0,   0.00, 0.80), (0.0,  -0.25, 0.80), True,  "core"),
            ("Spine3",    "Spine2", (0.0,  -0.25, 0.80), (0.0,  -0.48, 0.76), True,  "core"),
            ("Neck",      "Spine3", (0.0,  -0.48, 0.76), (0.0,  -0.66, 0.76), True,  "head"),
            ("Head",      "Neck",   (0.0,  -0.66, 0.76), (0.0,  -0.84, 0.74), True,  "head"),
            ("Maw",       "Head",   (0.0,  -0.80, 0.73), (0.0,  -0.96, 0.73), True,  "maw"),
            ("Antenna_L", "Head",   (0.13, -0.71, 1.00), (0.18, -0.85, 1.12), True,  "ant_L"),
            ("Antenna_R", "Head",   (-0.13,-0.71, 1.00), (-0.18,-0.85, 1.12), True,  "ant_R"),
        ]
        for side, s in [("L", 1.0), ("R", -1.0)]:
            bones += [
                (f"Hip_F_{side}",   "Spine3",          (0.30*s, -0.34, 0.56), (0.33*s, -0.34, 0.36), True, f"fleg_{side}"),
                (f"Knee_F_{side}",  f"Hip_F_{side}",   (0.33*s, -0.34, 0.36), (0.33*s, -0.34, 0.16), True, f"fleg_{side}"),
                (f"Ankle_F_{side}", f"Knee_F_{side}",  (0.33*s, -0.34, 0.16), (0.32*s, -0.36, 0.06), True, f"fleg_{side}"),
                (f"Foot_F_{side}",  f"Ankle_F_{side}", (0.32*s, -0.36, 0.06), (0.32*s, -0.49, 0.02), True, f"fleg_{side}"),
                (f"Hip_B_{side}",   "Pelvis",          (0.29*s,  0.55, 0.54), (0.31*s,  0.56, 0.34), True, f"bleg_{side}"),
                (f"Knee_B_{side}",  f"Hip_B_{side}",   (0.31*s,  0.56, 0.34), (0.31*s,  0.56, 0.15), True, f"bleg_{side}"),
                (f"Ankle_B_{side}", f"Knee_B_{side}",  (0.31*s,  0.56, 0.15), (0.31*s,  0.54, 0.06), True, f"bleg_{side}"),
                (f"Foot_B_{side}",  f"Ankle_B_{side}", (0.31*s,  0.54, 0.06), (0.31*s,  0.42, 0.02), True, f"bleg_{side}"),
            ]
        return bones

    # 2. pm_quimera_bipartida — 29 bones (11 center/twin heads + 10 forearms + 8 rear legs)
    if species_id == "quimera_bipartida":
        bones = [
            ("Root",   None,     (0.0,   0.00, 0.00), (0.0,   0.00, 0.25), False, "root"),
            ("Pelvis", "Root",   (0.0,   0.62, 0.72), (0.0,   0.34, 0.88), True,  "core"),
            ("Spine1", "Pelvis", (0.0,   0.34, 0.88), (0.0,   0.06, 1.02), True,  "core"),
            ("Spine2", "Spine1", (0.0,   0.06, 1.02), (0.0,  -0.22, 1.12), True,  "core"),
            ("Spine3", "Spine2", (0.0,  -0.22, 1.12), (0.0,  -0.44, 1.08), True,  "core"),
            ("Hump",   "Spine2", (0.0,  -0.08, 1.24), (0.0,  -0.26, 1.50), True,  "hump"),
            ("Tail",   "Pelvis", (0.0,   0.74, 0.90), (0.0,   0.94, 0.68), True,  "tail"),
            ("Neck_L", "Spine3", (0.14, -0.50, 1.02), (0.21, -0.70, 1.08), True,  "head_L"),
            ("Head_L", "Neck_L", (0.21, -0.70, 1.08), (0.22, -0.94, 1.05), True,  "head_L"),
            ("Neck_R", "Spine3", (-0.14,-0.50, 1.02), (-0.21,-0.70, 1.08), True,  "head_R"),
            ("Head_R", "Neck_R", (-0.21,-0.70, 1.08), (-0.22,-0.94, 1.05), True,  "head_R"),
        ]
        for side, s in [("L", 1.0), ("R", -1.0)]:
            bones += [
                (f"Shoulder_{side}", "Spine3",              (0.32*s, -0.28, 1.02), (0.50*s, -0.32, 0.86), True, f"arm_{side}"),
                (f"UpperArm_{side}", f"Shoulder_{side}",    (0.50*s, -0.32, 0.86), (0.56*s, -0.30, 0.56), True, f"arm_{side}"),
                (f"Forearm_{side}",  f"UpperArm_{side}",    (0.56*s, -0.30, 0.56), (0.50*s, -0.44, 0.26), True, f"arm_{side}"),
                (f"Wrist_{side}",    f"Forearm_{side}",     (0.50*s, -0.44, 0.26), (0.46*s, -0.52, 0.10), True, f"arm_{side}"),
                (f"Claw_{side}",     f"Wrist_{side}",       (0.46*s, -0.52, 0.10), (0.46*s, -0.68, 0.02), True, f"arm_{side}"),
                (f"Hip_B_{side}",    "Pelvis",              (0.28*s,  0.60, 0.72), (0.34*s,  0.62, 0.44), True, f"bleg_{side}"),
                (f"Knee_B_{side}",   f"Hip_B_{side}",       (0.34*s,  0.62, 0.44), (0.34*s,  0.72, 0.24), True, f"bleg_{side}"),
                (f"Ankle_B_{side}",  f"Knee_B_{side}",      (0.34*s,  0.72, 0.24), (0.32*s,  0.66, 0.08), True, f"bleg_{side}"),
                (f"Foot_B_{side}",   f"Ankle_B_{side}",     (0.32*s,  0.66, 0.08), (0.32*s,  0.48, 0.02), True, f"bleg_{side}"),
            ]
        return bones

    # 3. pm_trilobita_ciano — 25 bones (9 center/crest/tail + 16 leg)
    if species_id == "trilobita_ciano":
        bones = [
            ("Root",        None,     (0.0,  0.00, 0.00), (0.0,  0.00, 0.22), False, "root"),
            ("Pelvis",      "Root",   (0.0,  0.18, 0.56), (0.0, -0.08, 0.62), True,  "core"),
            ("Spine1",      "Pelvis", (0.0, -0.08, 0.62), (0.0, -0.34, 0.58), True,  "core"),
            ("Spine2",      "Spine1", (0.0, -0.34, 0.58), (0.0, -0.58, 0.48), True,  "core"),
            ("Head",        "Spine2", (0.0, -0.58, 0.48), (0.0, -0.92, 0.38), True,  "head"),
            ("DorsalCrest", "Pelvis", (0.0,  0.05, 0.72), (0.0, -0.18, 0.98), True,  "crest"),
            ("Tail1",       "Pelvis", (0.0,  0.18, 0.56), (0.0,  0.46, 0.56), True,  "tail"),
            ("Tail2",       "Tail1",  (0.0,  0.46, 0.56), (0.0,  0.70, 0.52), True,  "tail"),
            ("Tail3",       "Tail2",  (0.0,  0.70, 0.52), (0.0,  0.94, 0.49), True,  "tail"),
        ]
        for side, s in [("L", 1.0), ("R", -1.0)]:
            bones += [
                (f"Hip_F_{side}",   "Spine1",          (0.24*s, -0.26, 0.36), (0.43*s, -0.32, 0.38), True, f"fleg_{side}"),
                (f"Knee_F_{side}",  f"Hip_F_{side}",   (0.43*s, -0.32, 0.38), (0.42*s, -0.42, 0.22), True, f"fleg_{side}"),
                (f"Ankle_F_{side}", f"Knee_F_{side}",  (0.42*s, -0.42, 0.22), (0.40*s, -0.46, 0.08), True, f"fleg_{side}"),
                (f"Foot_F_{side}",  f"Ankle_F_{side}", (0.40*s, -0.46, 0.08), (0.40*s, -0.48, 0.02), True, f"fleg_{side}"),
                (f"Hip_B_{side}",   "Pelvis",          (0.24*s,  0.22, 0.42), (0.42*s,  0.24, 0.28), True, f"bleg_{side}"),
                (f"Knee_B_{side}",  f"Hip_B_{side}",   (0.42*s,  0.24, 0.28), (0.40*s,  0.40, 0.14), True, f"bleg_{side}"),
                (f"Ankle_B_{side}", f"Knee_B_{side}",  (0.40*s,  0.40, 0.14), (0.38*s,  0.37, 0.06), True, f"bleg_{side}"),
                (f"Foot_B_{side}",  f"Ankle_B_{side}", (0.38*s,  0.37, 0.06), (0.38*s,  0.32, 0.02), True, f"bleg_{side}"),
            ]
        return bones

    # 4. pm_calice_ametista — 27 bones (9 center/stalk/bowl/rim + 6 hexagonal root legs × 3)
    if species_id == "calice_ametista":
        bones = [
            ("Root",     None,       (0.0,   0.00, 0.00), (0.0,   0.00, 0.24), False, "root"),
            ("Pelvis",   "Root",     (0.0,   0.00, 0.32), (0.0,   0.00, 0.56), True,  "core"),
            ("Base",     "Pelvis",   (0.0,   0.00, 0.56), (0.0,   0.00, 0.80), True,  "core"),
            ("Stalk1",   "Base",     (0.0,   0.00, 0.80), (0.0,   0.00, 1.04), True,  "stalk"),
            ("Stalk2",   "Stalk1",   (0.0,   0.00, 1.04), (0.0,  -0.02, 1.28), True,  "stalk"),
            ("BowlBase", "Stalk2",   (0.0,  -0.02, 1.28), (0.0,  -0.02, 1.50), True,  "bowl"),
            ("BowlCore", "BowlBase", (0.0,  -0.02, 1.50), (0.0,  -0.12, 1.66), True,  "bowl_core"),
            ("Rim_L",    "BowlBase", (0.26, -0.02, 1.48), (0.44, -0.02, 1.72), True,  "rim_L"),
            ("Rim_R",    "BowlBase", (-0.26,-0.02, 1.48), (-0.44,-0.02, 1.72), True,  "rim_R"),
        ]
        # 6 hexagonal root legs measured directly from ortho top/front/side views
        leg_defs = [
            ("FL", ( 0.24, -0.28, 0.42), ( 0.31, -0.45, 0.28), ( 0.32, -0.52, 0.02)),
            ("FR", (-0.24, -0.28, 0.42), (-0.31, -0.45, 0.28), (-0.32, -0.52, 0.02)),
            ("ML", ( 0.32,  0.00, 0.42), ( 0.48,  0.00, 0.28), ( 0.56,  0.00, 0.02)),
            ("MR", (-0.32,  0.00, 0.42), (-0.48,  0.00, 0.28), (-0.56,  0.00, 0.02)),
            ("BL", ( 0.24,  0.28, 0.42), ( 0.31,  0.45, 0.28), ( 0.32,  0.52, 0.02)),
            ("BR", (-0.24,  0.28, 0.42), (-0.31,  0.45, 0.28), (-0.32,  0.52, 0.02)),
        ]
        for tag, hip, knee, foot in leg_defs:
            side = tag[-1]  # L or R
            bones += [
                (f"Hip_{tag}",  "Pelvis",      hip,  knee, True, f"leg_{tag}_{side}"),
                (f"Knee_{tag}", f"Hip_{tag}",  knee, (foot[0], foot[1], 0.14), True, f"leg_{tag}_{side}"),
                (f"Foot_{tag}", f"Knee_{tag}", (foot[0], foot[1], 0.14), foot, True, f"leg_{tag}_{side}"),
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
        if zt.endswith("_L"):
            compat[x < -0.02, j] = 0.02
        elif zt.endswith("_R"):
            compat[x > 0.02, j] = 0.02

        if species_id == "tardigrado_ferro":
            if zt.startswith("ant_"):
                compat[(z < 0.90) | (y > -0.60), j] = 0.02
            elif zt == "maw":
                compat[(y > -0.72) | (z < 0.50) | (z > 0.96), j] = 0.04
            elif zt == "head":
                compat[y > -0.52, j] = 0.08
            elif zt.startswith("fleg_"):
                compat[(z > 0.62) | (y > 0.08), j] = 0.04
            elif zt.startswith("bleg_"):
                compat[(z > 0.62) | (y < 0.04), j] = 0.04
            elif zt == "core":
                compat[z < 0.36, j] = 0.08

        elif species_id == "quimera_bipartida":
            if zt == "head_L":
                compat[(y > -0.46) | (z < 0.80) | (x < -0.01), j] = 0.02
            elif zt == "head_R":
                compat[(y > -0.46) | (z < 0.80) | (x > 0.01), j] = 0.02
            elif zt == "hump":
                compat[(z < 1.15) | (y > 0.25) | (y < -0.46), j] = 0.08
            elif zt == "tail":
                compat[(y < 0.62) | (z < 0.55), j] = 0.04
            elif zt.startswith("arm_"):
                compat[(y > 0.14) | (np.abs(x) < 0.24) | (z > 1.16), j] = 0.03
            elif zt.startswith("bleg_"):
                compat[(y < 0.22) | (z > 0.84), j] = 0.03
            elif zt == "core":
                compat[(z < 0.42) | (np.abs(x) > 0.42), j] = 0.12

        elif species_id == "trilobita_ciano":
            if zt.startswith("fleg_"):
                compat[(z > 0.48) | (y > 0.02) | (np.abs(x) < 0.18), j] = 0.02
            elif zt.startswith("bleg_"):
                compat[(z > 0.48) | (y < -0.02) | (np.abs(x) < 0.18), j] = 0.02
            elif zt == "crest":
                compat[(z < 0.64) | (y < -0.46) | (y > 0.36), j] = 0.06
            elif zt == "head":
                compat[(y > -0.48) | (z > 0.72), j] = 0.06
            elif zt == "tail":
                compat[(y < 0.12) | (z > 0.78), j] = 0.06
            elif zt == "core":
                compat[(z < 0.18) | (np.abs(x) > 0.38), j] = 0.10

        elif species_id == "calice_ametista":
            if zt.startswith("leg_"):
                compat[z > 0.50, j] = 0.02
                tag = zt.split("_")[1]
                if tag.startswith("F"):
                    compat[y > -0.10, j] = 0.03
                elif tag.startswith("B"):
                    compat[y < 0.10, j] = 0.03
                elif tag.startswith("M"):
                    compat[(np.abs(y) > 0.24) | (np.abs(x) < 0.24), j] = 0.03
            elif zt == "stalk":
                compat[(z < 0.68) | (z > 1.38), j] = 0.06
            elif zt == "bowl":
                compat[z < 1.18, j] = 0.04
            elif zt == "bowl_core":
                compat[(z < 1.36) | (np.abs(x) > 0.36), j] = 0.06
            elif zt.startswith("rim_"):
                compat[(z < 1.32) | (np.abs(x) < 0.16), j] = 0.04
            elif zt == "core":
                compat[(z < 0.26) | (z > 0.90), j] = 0.08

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
        "tardigrado_ferro": 0.055,
        "quimera_bipartida": 0.050,
        "trilobita_ciano": 0.042,
        "calice_ametista": 0.048,
    }
    sharpness = sharpness_map.get(species_id, 0.045)

    min_d = np.min(eff_d, axis=1, keepdims=True)
    sigma = np.maximum(sharpness, min_d * 0.48)
    logits = -((eff_d - min_d) / sigma) ** 2
    logits = np.clip(logits, -40.0, 0.0)
    W = np.exp(logits)
    W /= np.maximum(1e-12, W.sum(axis=1, keepdims=True))

    # 3-pass Laplacian smoothing across mesh edges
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

    return n_v, int(bad.sum())


# ---------------------------------------------------------------------------
# Animation Helpers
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


# ---------------------------------------------------------------------------
# Species-Specific Bespoke 8-Clip Procedural Pose Generators
# ---------------------------------------------------------------------------
def apply_species_pose(species_id, clip_name, u, pb_map):
    reset_all_pose(pb_map)
    two_pi = 2.0 * math.pi
    wr = lambda n, x=0.0, y=0.0, z=0.0: world_rot_bone(pb_map.get(n), x, y, z)
    wl = lambda n, x=0.0, y=0.0, z=0.0: world_loc_bone(pb_map.get(n), x, y, z)
    ws = lambda n, sx=1.0, sy=1.0, sz=1.0: setattr(pb_map[n], "scale", Vector((sx, sy, sz))) if n in pb_map else None

    # --- 1. TARDIGRADO FERRO (Armored Iron Tardigrade) ---
    if species_id == "tardigrado_ferro":
        if clip_name == "Spawn":
            e = smoothstep(u)
            pop = pulse(u, 0.72, 0.24)
            wl("Pelvis", 0.0, 0.0, -0.32 * (1.0 - e))
            wr("Pelvis", -12 * (1 - e), 0, 0)
            wr("Spine2", 14 * (1 - e), 0, 0)
            wr("Head", 18 * (1 - e) - 10 * pop, 0, 0)
            ws("Maw", 1.0 + 0.24 * pop, 1.0 + 0.10 * pop, 1.0 + 0.26 * pop)
            for side, s in [("L", 1), ("R", -1)]:
                wr(f"Antenna_{side}", -24 * (1 - e) + 18 * pop, 16 * s * pop, 0)
                wr(f"Hip_F_{side}", 24 * (1 - e), 14 * s * (1 - e), 0)
                wr(f"Hip_B_{side}", -20 * (1 - e), -14 * s * (1 - e), 0)
        elif clip_name == "Idle":
            b1 = math.sin(two_pi * u)
            b2 = math.sin(two_pi * 2.0 * u)
            wl("Pelvis", 0.0, 0.0, 0.020 * b1)
            wr("Spine1", 3.5 * b1, 0, 0)
            wr("Spine2", 4.0 * b1, 0, 2.5 * b1)
            wr("Spine3", -3.0 * b1, 0, 3.0 * b1)
            wr("Head", 5.0 * b2, 2.5 * b1, 6.0 * b1)
            maw_s = 1.0 + 0.10 * (0.5 - 0.5 * math.cos(two_pi * 2.0 * u))
            ws("Maw", maw_s, 1.0, maw_s * 1.04)
            for side, s in [("L", 1), ("R", -1)]:
                wr(f"Antenna_{side}", 12.0 * b2, 9.0 * s * b1, 0)
        elif clip_name == "Walk":
            p1 = math.sin(two_pi * u)
            c1 = math.cos(two_pi * u)
            p2 = math.sin(two_pi * 2.0 * u)
            wl("Pelvis", 0.022 * p1, 0.0, 0.032 * abs(p1))
            wr("Pelvis", 4.0 * p2, 5.0 * p1, 6.0 * p1)
            wr("Spine2", -4.0 * p2, -4.0 * p1, -6.0 * p1)
            wr("Head", 5.0 * p2, 0, 6.0 * p1)
            for side, s in [("L", 1), ("R", -1)]:
                lift_f = max(0.0, s * c1)
                lift_b = max(0.0, -s * c1)
                wr(f"Hip_F_{side}", 26 * s * p1, -8 * s * lift_f, 0)
                wr(f"Knee_F_{side}", -28 * lift_f, 0, 0)
                wr(f"Hip_B_{side}", -26 * s * p1, -8 * s * lift_b, 0)
                wr(f"Knee_B_{side}", -28 * lift_b, 0, 0)
                wr(f"Antenna_{side}", 10 * p2, 6 * s * p1, 0)
        elif clip_name == "Attack":
            # Heavy head-ram + vertical maw bite!
            a = env_attack(u, 0.30, 0.50, 0.94)
            snap = pulse(u, 0.50, 0.16)
            wl("Pelvis", 0.0, -0.22 * max(0, a), 0.05 * snap - 0.08 * max(0, -a))
            wr("Spine2", -12 * max(0, -a) + 12 * max(0, a), 0, 0)
            wr("Head", -18 * max(0, -a) + 14 * snap, 0, 0)
            ws("Maw", 1.0 + 0.35 * snap, 1.0 + 0.18 * snap, 1.0 + 0.38 * snap)
            for side, s in [("L", 1), ("R", -1)]:
                wr(f"Antenna_{side}", -28 * max(0, -a) + 22 * snap, 0, 0)
                wr(f"Hip_F_{side}", -22 * a, 0, 0)
                wr(f"Hip_B_{side}", 20 * a, 0, 0)
        elif clip_name == "Defend":
            # Armored iron-plate hunker & roll brace
            g = pulse(u, 0.45, 0.44)
            wl("Pelvis", 0.0, 0.0, -0.22 * g)
            wr("Pelvis", 14 * g, 0, 0)
            wr("Spine1", 12 * g, 0, 0)
            wr("Spine2", 14 * g, 0, 0)
            wr("Head", 22 * g, 0, 0)
            for side, s in [("L", 1), ("R", -1)]:
                wr(f"Antenna_{side}", 32 * g, -18 * s * g, 0)
                wr(f"Hip_F_{side}", 20 * g, 18 * s * g, 0)
                wr(f"Hip_B_{side}", -20 * g, -18 * s * g, 0)
        elif clip_name == "CastMagic":
            # Raises segmented body, flares glowing cyan antennae!
            ch = pulse(u, 0.54, 0.40)
            vib = math.sin(u * 10.0 * math.pi) * ch
            wl("Pelvis", 0.0, 0.0, 0.06 * ch)
            wr("Spine2", -12 * ch, 0, 0)
            wr("Spine3", -14 * ch, 0, 0)
            wr("Head", -18 * ch + 4 * vib, 0, 0)
            ws("Maw", 1.0 + 0.25 * ch, 1.0, 1.0 + 0.28 * ch)
            for side, s in [("L", 1), ("R", -1)]:
                wr(f"Antenna_{side}", -26 * ch, 24 * s * ch + 6 * vib, 0)
                ws(f"Antenna_{side}", 1.0 + 0.24 * ch, 1.0 + 0.24 * ch, 1.0 + 0.24 * ch)
        elif clip_name == "Skill":
            # Armored Iron Roll Slam!
            wind = pulse(u, 0.20, 0.20)
            leap = pulse(u, 0.48, 0.20)
            slam = pulse(u, 0.74, 0.18)
            wl("Pelvis", 0.0, -0.14 * slam, -0.18 * wind + 0.52 * leap - 0.18 * slam)
            wr("Pelvis", 22 * wind - 28 * leap + 24 * slam, 0, 0)
            wr("Spine2", 26 * leap + 14 * slam, 0, 0)
            wr("Head", 26 * leap - 16 * slam, 0, 0)
            ws("Maw", 1.0 + 0.34 * slam, 1.0, 1.0 + 0.34 * slam)
            for side, s in [("L", 1), ("R", -1)]:
                wr(f"Hip_F_{side}", 34 * leap - 22 * slam, 0, 0)
                wr(f"Hip_B_{side}", -34 * leap + 22 * slam, 0, 0)
        elif clip_name == "Death":
            d = ease_in_out(min(1.0, u / 0.80))
            stagger = pulse(u, 0.22, 0.20)
            wl("Pelvis", 0.0, 0.10 * d, 0.06 * stagger - 0.32 * d)
            wr("Pelvis", -12 * stagger + 16 * d, 78 * d, 14 * d)
            wr("Spine2", 18 * d, 14 * d, 0)
            wr("Head", 22 * d, -16 * d, -12 * d)
            for side, s in [("L", 1), ("R", -1)]:
                wr(f"Antenna_{side}", 26 * d, 20 * s * d, 0)
                wr(f"Hip_F_{side}", 32 * d, 28 * s * d, 0)
                wr(f"Hip_B_{side}", -28 * d, -28 * s * d, 0)

    # --- 2. QUIMERA BIPARTIDA (Bipartite Twin-Headed Rift Chimera) ---
    elif species_id == "quimera_bipartida":
        if clip_name == "Spawn":
            e = smoothstep(u)
            roar = pulse(u, 0.72, 0.24)
            wl("Pelvis", 0.0, 0.0, -0.34 * (1 - e))
            wr("Spine2", 18 * (1 - e) - 10 * roar, 0, 0)
            wr("Head_L", 22 * (1 - e) - 16 * roar, 0, 14 * roar)
            wr("Head_R", 22 * (1 - e) - 16 * roar, 0, -14 * roar)
            for side, s in [("L", 1), ("R", -1)]:
                wr(f"Shoulder_{side}", 20 * (1 - e) - 16 * roar, 18 * s * roar, 0)
                wr(f"Hip_B_{side}", -18 * (1 - e), 0, 0)
        elif clip_name == "Idle":
            b1 = math.sin(two_pi * u)
            b2 = math.sin(two_pi * 2.0 * u)
            wl("Pelvis", 0.0, 0.0, 0.024 * b1)
            wr("Spine1", 3.5 * b1, 0, 0)
            wr("Spine2", 4.5 * b1, 0, 2.5 * b1)
            wr("Hump", 3.0 * b2, 0, 0)
            # Twin heads look slightly independently — eerie bipartite life!
            wr("Neck_L", -4.0 * b1, 0, 6.0 * b1)
            wr("Head_L", 6.0 * b2, 3.0 * b1, 10.0 * b1)
            wr("Neck_R", -4.0 * b1, 0, -6.0 * b1)
            wr("Head_R", -6.0 * b2, -3.0 * b1, -10.0 * b1)
            wr("Tail", 8.0 * b1, 0, 12.0 * b1)
            for side, s in [("L", 1), ("R", -1)]:
                wr(f"Shoulder_{side}", 5.0 * b1, 4.0 * s * b1, 0)
        elif clip_name == "Walk":
            # Heavy gorilla knuckle-stride (diagonal pairs!)
            p1 = math.sin(two_pi * u)
            c1 = math.cos(two_pi * u)
            p2 = math.sin(two_pi * 2.0 * u)
            wl("Pelvis", 0.032 * p1, 0.0, 0.048 * abs(p1))
            wr("Pelvis", 5.0 * p2, 6.0 * p1, 8.0 * p1)
            wr("Spine2", -5.0 * p2, -6.0 * p1, -8.0 * p1)
            wr("Head_L", 4.0 * p2, 0, 8.0 * p1)
            wr("Head_R", -4.0 * p2, 0, -8.0 * p1)
            wr("Tail", 8.0 * p2, 0, -10.0 * p1)
            for side, s in [("L", 1), ("R", -1)]:
                lift_a = max(0.0, s * c1)
                lift_b = max(0.0, -s * c1)
                wr(f"Shoulder_{side}", 32 * s * p1 - 12 * lift_a, -8 * s * lift_a, 0)
                wr(f"Forearm_{side}", -28 * lift_a, 0, 0)
                wr(f"Wrist_{side}", 16 * lift_a, 0, 0)
                wr(f"Hip_B_{side}", -32 * s * p1 - 10 * lift_b, 0, 0)
                wr(f"Knee_B_{side}", 36 * lift_b, 0, 0)
        elif clip_name == "Attack":
            # Massive right-arm rift maul + twin skull lunge!
            a = env_attack(u, 0.30, 0.50, 0.94)
            snap = pulse(u, 0.50, 0.16)
            wl("Pelvis", 0.0, -0.18 * max(0, a), 0.08 * max(0, -a))
            wr("Spine1", -12 * a, 0, -18 * a)
            wr("Spine2", -14 * a, 0, -16 * a)
            wr("Head_L", -16 * snap, 0, 12 * snap)
            wr("Head_R", -18 * snap, 0, -12 * snap)
            wr("Shoulder_R", -62 * snap + 38 * max(0, -a), -24 * snap, 0)
            wr("Forearm_R", 42 * snap - 28 * max(0, -a), 0, 0)
            wr("Shoulder_L", 18 * snap, 18 * max(0, -a), 0)
        elif clip_name == "Defend":
            # Crosses giant rocky forearms in front of twin skulls
            g = pulse(u, 0.45, 0.42)
            wl("Pelvis", 0.0, 0.05 * g, -0.22 * g)
            wr("Spine2", 18 * g, 0, 0)
            wr("Head_L", 22 * g, 0, -16 * g)
            wr("Head_R", 22 * g, 0, 16 * g)
            for side, s in [("L", 1), ("R", -1)]:
                wr(f"Shoulder_{side}", -36 * g, -26 * s * g, -18 * s * g)
                wr(f"Forearm_{side}", 44 * g, 0, 0)
        elif clip_name == "CastMagic":
            # Bipartite rift channel — both skulls split wide glowing amber & violet!
            ch = pulse(u, 0.54, 0.42)
            vib = math.sin(u * 10.0 * math.pi) * ch
            wl("Pelvis", 0.0, 0.0, 0.03 * ch)
            wr("Spine2", -11 * ch, 0, 0)
            wr("Spine3", -9 * ch, 0, 0)
            wr("Head_L", -14 * ch + 4 * vib, 0, 22 * ch)
            wr("Head_R", -14 * ch - 4 * vib, 0, -22 * ch)
            ws("Hump", 1.0 + 0.12 * ch, 1.0 + 0.12 * ch, 1.0 + 0.16 * ch)
            for side, s in [("L", 1), ("R", -1)]:
                wr(f"Shoulder_{side}", -22 * ch, 18 * s * ch, 0)
                wr(f"Forearm_{side}", -16 * ch, 0, 0)
        elif clip_name == "Skill":
            # Seismic dual-fist ground slam!
            wind = pulse(u, 0.24, 0.20)
            rear = pulse(u, 0.42, 0.18)
            slam = pulse(u, 0.68, 0.18)
            wl("Pelvis", 0.0, -0.14 * slam, -0.16 * wind + 0.36 * rear - 0.26 * slam)
            wr("Pelvis", -24 * rear + 22 * slam, 0, 0)
            wr("Spine2", -18 * rear + 20 * slam, 0, 0)
            wr("Head_L", -20 * rear + 18 * slam, 0, 20 * slam)
            wr("Head_R", -20 * rear + 18 * slam, 0, -20 * slam)
            for side, s in [("L", 1), ("R", -1)]:
                wr(f"Shoulder_{side}", -66 * rear + 48 * slam, 18 * s * rear, 0)
                wr(f"Forearm_{side}", -32 * rear + 36 * slam, 0, 0)
                wr(f"Hip_B_{side}", 24 * rear - 18 * slam, 0, 0)
        elif clip_name == "Death":
            d = ease_in_out(min(1.0, u / 0.80))
            stagger = pulse(u, 0.22, 0.20)
            wl("Pelvis", 0.0, 0.12 * d, 0.06 * stagger - 0.42 * d)
            wr("Pelvis", -14 * stagger + 16 * d, 76 * d, 14 * d)
            wr("Spine2", 18 * d, 14 * d, 0)
            wr("Head_L", 24 * d, -18 * d, 20 * d)
            wr("Head_R", 26 * d, 18 * d, -20 * d)
            for side, s in [("L", 1), ("R", -1)]:
                wr(f"Shoulder_{side}", 32 * d, 24 * s * d, 0)
                wr(f"Hip_B_{side}", -28 * d, -26 * s * d, 0)

    # --- 3. TRILOBITA CIANO (Flat Armored Cyan-Eyed Trilobite) ---
    elif species_id == "trilobita_ciano":
        if clip_name == "Spawn":
            e = smoothstep(u)
            wl("Pelvis", 0.0, 0.0, -0.28 * (1 - e))
            wr("Head", 22 * (1 - e), 0, 0)
            wr("Tail1", -16 * (1 - e), 0, 0)
            for side, s in [("L", 1), ("R", -1)]:
                wr(f"Hip_F_{side}", 0, 26 * s * (1 - e), 0)
                wr(f"Hip_B_{side}", 0, 26 * s * (1 - e), 0)
        elif clip_name == "Idle":
            b1 = math.sin(two_pi * u)
            b2 = math.sin(two_pi * 2.0 * u)
            wl("Pelvis", 0.0, 0.0, 0.018 * b1)
            wr("Spine1", 3.0 * b1, 0, 3.0 * b1)
            wr("Head", 4.5 * b2, 0, 5.0 * b1)
            wr("Tail1", -4.0 * b1, 0, -6.0 * b1)
            wr("Tail2", -5.0 * b2, 0, -8.0 * b1)
            wr("Tail3", 4.0 * b1, 0, -10.0 * b1)
            ws("DorsalCrest", 1.0 + 0.06 * (0.5 - 0.5 * math.cos(two_pi * 2.0 * u)), 1.0, 1.0 + 0.08 * (0.5 - 0.5 * math.cos(two_pi * 2.0 * u)))
        elif clip_name == "Walk":
            # Rapid undulating arthropod skitter!
            p1 = math.sin(two_pi * u)
            c1 = math.cos(two_pi * u)
            p2 = math.sin(two_pi * 2.0 * u)
            wl("Pelvis", 0.025 * p1, 0.0, 0.026 * abs(p2))
            wr("Pelvis", 3.5 * p2, 4.5 * p1, 8.0 * p1)
            wr("Spine1", -3.0 * p2, 0, -6.0 * p1)
            wr("Head", 4.0 * p2, 0, 8.0 * p1)
            wr("Tail1", -4.0 * p2, 0, -12.0 * p1)
            wr("Tail2", 4.0 * p1, 0, -14.0 * p1)
            wr("Tail3", 0, 0, -16.0 * p1)
            for side, s in [("L", 1), ("R", -1)]:
                lift_f = max(0.0, s * c1)
                lift_b = max(0.0, -s * c1)
                wr(f"Hip_F_{side}", 32 * s * p1, -18 * s * lift_f, 0)
                wr(f"Knee_F_{side}", -22 * lift_f, 0, 0)
                wr(f"Hip_B_{side}", -32 * s * p1, -18 * s * lift_b, 0)
                wr(f"Knee_B_{side}", -22 * lift_b, 0, 0)
        elif clip_name == "Attack":
            # Sharp low darting carapace ram + blade tail whip!
            a = env_attack(u, 0.28, 0.48, 0.94)
            snap = pulse(u, 0.48, 0.15)
            wl("Pelvis", 0.0, -0.24 * max(0, a), 0.06 * snap)
            wr("Pelvis", 10 * max(0, -a) - 8 * snap, 0, 0)
            wr("Head", 12 * snap, 0, 0)
            wr("Tail1", -18 * max(0, -a) + 22 * snap, 0, 0)
            wr("Tail2", -14 * max(0, -a) + 24 * snap, 0, 0)
            for side, s in [("L", 1), ("R", -1)]:
                wr(f"Hip_F_{side}", -24 * a, 0, 0)
                wr(f"Hip_B_{side}", 24 * a, 0, 0)
        elif clip_name == "Defend":
            # Clamps flat armored shell flush to the ground
            g = pulse(u, 0.45, 0.42)
            wl("Pelvis", 0.0, 0.0, -0.20 * g)
            wr("Head", 14 * g, 0, 0)
            wr("Tail1", -10 * g, 0, 0)
            for side, s in [("L", 1), ("R", -1)]:
                wr(f"Hip_F_{side}", 0, 32 * s * g, 0)
                wr(f"Hip_B_{side}", 0, 32 * s * g, 0)
        elif clip_name == "CastMagic":
            # Arches glowing dorsal eye ridge upward!
            ch = pulse(u, 0.54, 0.42)
            vib = math.sin(u * 12.0 * math.pi) * ch
            wl("Pelvis", 0.0, 0.0, 0.08 * ch)
            wr("Spine1", -8 * ch, 0, 0)
            wr("Head", -14 * ch + 4 * vib, 0, 0)
            wr("Tail1", 16 * ch, 0, 0)
            ws("DorsalCrest", 1.0 + 0.16 * ch, 1.0 + 0.16 * ch, 1.0 + 0.24 * ch)
        elif clip_name == "Skill":
            # Spinning tail-whip skitter burst!
            wind = pulse(u, 0.20, 0.18)
            whip = math.sin(u * 4.0 * math.pi) * pulse(u, 0.50, 0.34)
            slam = pulse(u, 0.74, 0.16)
            wl("Pelvis", 0.0, -0.14 * slam, 0.22 * pulse(u, 0.46, 0.20))
            wr("Pelvis", 0, 0, 28 * whip)
            wr("Tail1", 14 * wind, 0, 34 * whip)
            wr("Tail2", 14 * slam, 0, 32 * whip)
            wr("Tail3", 0, 0, 30 * whip)
        elif clip_name == "Death":
            d = ease_in_out(min(1.0, u / 0.80))
            stagger = pulse(u, 0.22, 0.20)
            wl("Pelvis", 0.0, 0.06 * d, 0.06 * stagger - 0.18 * d)
            wr("Pelvis", 8 * d, 165 * d, 12 * d)  # flips onto its armored back!
            wr("Tail1", -16 * d, 0, 0)
            wr("Head", 16 * d, 0, 0)
            for side, s in [("L", 1), ("R", -1)]:
                wr(f"Hip_F_{side}", 18 * d, -28 * s * d, 0)
                wr(f"Hip_B_{side}", -18 * d, -28 * s * d, 0)

    # --- 4. CALICE AMETISTA (6-Legged Amethyst Geode Chalice) ---
    elif species_id == "calice_ametista":
        leg_tags = [("FL", 1), ("FR", -1), ("ML", 1), ("MR", -1), ("BL", 1), ("BR", -1)]
        if clip_name == "Spawn":
            e = smoothstep(u)
            flare = pulse(u, 0.74, 0.24)
            wl("Pelvis", 0.0, 0.0, -0.34 * (1 - e))
            wr("Stalk1", 18 * (1 - e), 0, 0)
            wr("BowlBase", 22 * (1 - e) - 16 * flare, 0, 0)
            wr("Rim_L", 0, -18 * flare, 0)
            wr("Rim_R", 0, 18 * flare, 0)
            for tag, s in leg_tags:
                wr(f"Hip_{tag}", 0, 20 * s * (1 - e), 0)
        elif clip_name == "Idle":
            b1 = math.sin(two_pi * u)
            b2 = math.sin(two_pi * 2.0 * u)
            sw = math.sin(two_pi * u)
            wl("Pelvis", 0.0, 0.0, 0.018 * b1)
            wr("Stalk1", 4.0 * b1, 4.5 * sw, 0)
            wr("Stalk2", -4.5 * b1, -4.0 * sw, 8.0 * sw)
            wr("BowlBase", 6.0 * b2, 3.0 * b1, 10.0 * sw)
            fl = 0.5 - 0.5 * math.cos(two_pi * 2.0 * u)
            ws("BowlCore", 1.0 + 0.14 * fl, 1.0 + 0.14 * fl, 1.0 + 0.18 * fl)
            wr("Rim_L", 0, -8.0 * fl, 0)
            wr("Rim_R", 0, 8.0 * fl, 0)
        elif clip_name == "Walk":
            # Alternating tripod hexapod gait! (FL+MR+BL vs FR+ML+BR)
            p1 = math.sin(two_pi * u)
            c1 = math.cos(two_pi * u)
            p2 = math.sin(two_pi * 2.0 * u)
            wl("Pelvis", 0.022 * p1, 0.0, 0.032 * abs(p2))
            wr("Stalk1", 5.0 * p2, 6.0 * p1, 0)
            wr("Stalk2", -6.0 * p2, -6.0 * p1, 8.0 * p1)
            wr("BowlBase", 6.0 * p2, 0, -8.0 * p1)
            tripod_a = {"FL", "MR", "BL"}
            for tag, s in leg_tags:
                sgn = 1.0 if tag in tripod_a else -1.0
                lift = max(0.0, sgn * c1)
                wr(f"Hip_{tag}", 24 * sgn * p1, -18 * s * lift, 0)
                wr(f"Knee_{tag}", -22 * lift, 0, 0)
        elif clip_name == "Attack":
            # Whip-tilt crystal chalice forward blasting geode energy!
            a = env_attack(u, 0.30, 0.50, 0.94)
            snap = pulse(u, 0.50, 0.16)
            wl("Pelvis", 0.0, -0.06 * max(0, a), 0.0)
            wr("Stalk1", -14 * max(0, -a) + 16 * snap, 0, 0)
            wr("Stalk2", -10 * max(0, -a) + 12 * snap, 0, 0)
            wr("BowlBase", 12 * snap, 0, 0)
            ws("BowlCore", 1.0 + 0.24 * snap, 1.0 + 0.24 * snap, 1.0 + 0.24 * snap)
            wr("Rim_L", 0, -18 * snap, 0)
            wr("Rim_R", 0, 18 * snap, 0)
        elif clip_name == "Defend":
            # Lowers onto rock pedestal and closes crystal rims tightly!
            g = pulse(u, 0.45, 0.42)
            wl("Pelvis", 0.0, 0.0, -0.18 * g)
            wr("BowlBase", 16 * g, 0, 0)
            wr("Rim_L", 0, 24 * g, 0)
            wr("Rim_R", 0, -24 * g, 0)
            for tag, s in leg_tags:
                wr(f"Hip_{tag}", 0, 20 * s * g, 0)
        elif clip_name == "CastMagic":
            # Wide glowing open geode bloom pointing dramatically skyward-forward!
            ch = pulse(u, 0.54, 0.42)
            vib = math.sin(u * 10.0 * math.pi) * ch
            wl("Pelvis", 0.0, 0.0, 0.04 * ch)
            wr("Stalk1", -5 * ch, 3 * vib, 0)
            wr("Stalk2", -6 * ch, -3 * vib, 0)
            wr("BowlBase", -4 * ch, 0, 0)
            ws("BowlCore", 1.0 + 0.30 * ch, 1.0 + 0.30 * ch, 1.0 + 0.32 * ch)
            wr("Rim_L", 0, -24 * ch, 0)
            wr("Rim_R", 0, 24 * ch, 0)
        elif clip_name == "Skill":
            # Geode chalice burst — coil, sky-hop, and explosive rim flare!
            wind = pulse(u, 0.22, 0.18)
            leap = pulse(u, 0.46, 0.20)
            slam = pulse(u, 0.72, 0.18)
            wl("Pelvis", 0.0, 0.0, -0.18 * wind + 0.42 * leap - 0.20 * slam)
            wr("Stalk1", 16 * wind - 18 * leap + 24 * slam, 0, 0)
            wr("Stalk2", 14 * wind - 16 * leap + 22 * slam, 0, 0)
            ws("BowlCore", 1.0 + 0.52 * (leap + slam), 1.0 + 0.52 * (leap + slam), 1.0 + 0.52 * slam)
            wr("Rim_L", 0, -34 * slam + 22 * wind, 0)
            wr("Rim_R", 0, 34 * slam - 22 * wind, 0)
            for tag, s in leg_tags:
                wr(f"Hip_{tag}", 0, -24 * s * leap + 20 * s * slam, 0)
        elif clip_name == "Death":
            d = ease_in_out(min(1.0, u / 0.80))
            stagger = pulse(u, 0.24, 0.20)
            wl("Pelvis", 0.0, 0.10 * d, 0.06 * stagger - 0.36 * d)
            wr("Pelvis", 14 * d, 76 * d, 14 * d)
            wr("Stalk1", 22 * d, 14 * d, 0)
            wr("Stalk2", 18 * d, 14 * d, 0)
            ws("BowlCore", 1.0 - 0.28 * d, 1.0 - 0.28 * d, 1.0 - 0.28 * d)
            for tag, s in leg_tags:
                wr(f"Hip_{tag}", 0, 26 * s * d, 0)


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
        assert md <= 0.001, f"{species_id}/{clip_name}: evaluated seam {md} > 0.001!"

    # Verify Death holds final collapsed pose from frame 42..52
    death_act = bpy.data.actions["Death"]
    arm_obj.animation_data.action = death_act
    bpy.context.scene.frame_set(42)
    bpy.context.view_layer.update()
    d42 = {n: np.array(pb.matrix) for n, pb in pb_map.items()}
    bpy.context.scene.frame_set(52)
    bpy.context.view_layer.update()
    d_hold = max(float(np.abs(np.array(pb.matrix) - d42[n]).max()) for n, pb in pb_map.items())
    print(f"  [ANIM] Death F42..F52 hold delta={d_hold:.6f}")

    # Push all 8 actions to dedicated NLA tracks for FBX export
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
# Export FBX & Strict Round-Trip Hard-Gate Verification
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
    assert n_bones == expected_bones, f"{species_id}: expected {expected_bones} bones, got {n_bones}"

    n_tris = len(me_obj.data.polygons)
    assert MIN_TRIS <= n_tris <= MAX_TRIS, f"{species_id}: tris {n_tris} outside [{MIN_TRIS}, {MAX_TRIS}]!"

    co = np.empty(len(me_obj.data.vertices) * 3, dtype=np.float32)
    me_obj.data.vertices.foreach_get("co", co)
    nans = int(np.isnan(co).sum() + np.isinf(co).sum())
    assert nans == 0, f"{species_id}: FBX contains {nans} NaNs/Infs!"

    # Check loose verts (0 polygons referencing vert)
    used_v = set()
    for p in me_obj.data.polygons:
        for vi in p.vertices:
            used_v.add(vi)
    n_loose = len(me_obj.data.vertices) - len(used_v)
    assert n_loose == 0, f"{species_id}: {n_loose} loose vertices in FBX!"

    # Check skinning: 0 unweighted & max 4 weights/vert
    n_unweighted = 0
    max_w_per_vert = 0
    for v in me_obj.data.vertices:
        nz = sum(1 for g in v.groups if g.weight > 1e-6)
        if nz == 0:
            n_unweighted += 1
        if nz > max_w_per_vert:
            max_w_per_vert = nz
    assert n_unweighted == 0, f"{species_id}: {n_unweighted} unweighted vertices in FBX!"
    assert max_w_per_vert <= 4, f"{species_id}: max weights/vert {max_w_per_vert} > 4!"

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
        assert md <= 0.001, f"{species_id}/{cn}: FBX loop seam {md} > 0.001!"

    size_bytes = os.path.getsize(fbx_path)
    assert size_bytes > 200_000, f"{species_id}: FBX too small ({size_bytes} bytes)"

    return {
        "bones": n_bones,
        "tris": n_tris,
        "verts": len(me_obj.data.vertices),
        "nans": nans,
        "loose": n_loose,
        "unweighted": n_unweighted,
        "max_weights": max_w_per_vert,
        "fbx_bytes": size_bytes,
        "take_map": take_map,
        "frame_ranges": frame_ranges,
        "rt_seams": rt_seams,
        "bbox_size": [round(float(x), 3) for x in me_obj.dimensions],
    }


# ---------------------------------------------------------------------------
# Multi-Pose QA Contact Sheet & Studio Bust Portrait Renderers
# ---------------------------------------------------------------------------
def setup_qa_scene(mesh_obj, arm_obj, species_id):
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_EEVEE"
    scene.render.resolution_x = 320
    scene.render.resolution_y = 320
    scene.render.resolution_percentage = 100
    scene.eevee.taa_render_samples = 6
    scene.render.image_settings.file_format = "PNG"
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

    # Balanced lighting so pale trilobite & bright amethyst don't clip
    if species_id in ("trilobita_ciano", "calice_ametista"):
        add_light("Key",  "AREA", (2.6, -2.8, 3.0), (50, 0, 42), 210, (1.0, 0.96, 0.92))
        add_light("Fill", "AREA", (-2.6, -2.0, 1.8), (68, 0, -52), 115, (0.76, 0.86, 1.0))
        add_light("Rim",  "AREA", (0.2, 2.8, 2.4), (-125, 0, 180), 175, (0.85, 0.90, 1.0))
    else:
        add_light("Key",  "AREA", (2.6, -2.8, 3.0), (50, 0, 42), 280, (1.0, 0.96, 0.90))
        add_light("Fill", "AREA", (-2.6, -2.0, 1.8), (68, 0, -52), 155, (0.72, 0.85, 1.0))
        add_light("Rim",  "AREA", (0.2, 2.8, 2.4), (-125, 0, 180), 220, (0.85, 0.92, 1.0))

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
    cam.rotation_euler = (center - cam.location).normalized().to_track_quat("-Z", "Y").to_euler()
    scene.camera = cam
    return cam, center, dist


def render_studio_portrait(species_id, arm_obj, cam, center, dist):
    """Renders a 512x512 heroic 3/4 bust portrait with transparent/radial studio backdrop."""
    os.makedirs(PORTRAITS_OUT, exist_ok=True)
    scene = bpy.context.scene
    old_rx, old_ry = scene.render.resolution_x, scene.render.resolution_y
    old_tr = scene.render.film_transparent
    old_samp = scene.eevee.taa_render_samples
    old_lens = cam.data.lens

    scene.render.resolution_x = PORTRAIT_SIZE
    scene.render.resolution_y = PORTRAIT_SIZE
    scene.eevee.taa_render_samples = 12
    scene.render.film_transparent = True
    cam.data.lens = 50.0

    # Framing tuned per monster silhouette so head/face/eyes/bowl fill ~72% cleanly
    presets = {
        "tardigrado_ferro":  (Vector((0.0, -0.30, 0.74)), Vector(( 1.25, -1.78, 0.36))),
        "quimera_bipartida": (Vector((0.0, -0.36, 0.90)), Vector(( 1.05, -2.05, 0.34))),
        "trilobita_ciano":   (Vector((0.0, -0.18, 0.56)), Vector(( 1.48, -1.52, 0.62))),
        "calice_ametista":   (Vector((0.0, -0.04, 1.32)), Vector(( 1.15, -1.55, 0.76))),
    }
    target, cam_off = presets.get(species_id, (center, Vector((dist * 0.56, -dist * 0.72, dist * 0.28))))

    # Heroic slight idle pose for portrait
    arm_obj.animation_data.use_nla = False
    arm_obj.animation_data.action = bpy.data.actions["Idle"]
    bpy.context.scene.frame_set(18)
    bpy.context.view_layer.update()

    cam.location = target + cam_off
    cam.rotation_euler = (target - cam.location).normalized().to_track_quat("-Z", "Y").to_euler()

    raw_fg = os.path.join(CACHE_DIR, f"portrait_fg_{species_id}.png")
    scene.render.filepath = raw_fg
    bpy.ops.render.render(write_still=True)

    # Composite onto rich themed dark radial cosmic studio gradient
    bg_palettes = {
        "tardigrado_ferro":  ((36, 48, 60),  (12, 16, 22)),   # cold iron slate
        "quimera_bipartida": ((56, 36, 52),  (14, 12, 20)),   # amber/rift violet slate
        "trilobita_ciano":   ((22, 54, 66),  (10, 18, 26)),   # pale cyan abyss
        "calice_ametista":   ((58, 28, 72),  (14, 10, 24)),   # amethyst geode violet
    }
    c_in, c_out = bg_palettes.get(species_id, ((34, 44, 58), (12, 16, 24)))
    yy, xx = np.mgrid[0:PORTRAIT_SIZE, 0:PORTRAIT_SIZE].astype(np.float32)
    cx, cy = PORTRAIT_SIZE * 0.5, PORTRAIT_SIZE * 0.44
    r_norm = np.clip(np.sqrt((xx - cx) ** 2 + (yy - cy) ** 2) / (PORTRAIT_SIZE * 0.62), 0.0, 1.0)
    t = (1.0 - r_norm) ** 1.35
    bg_arr = np.zeros((PORTRAIT_SIZE, PORTRAIT_SIZE, 4), dtype=np.uint8)
    for k in range(3):
        bg_arr[:, :, k] = np.clip(c_out[k] + (c_in[k] - c_out[k]) * t, 0, 255).astype(np.uint8)
    bg_arr[:, :, 3] = 255
    bg_im = Image.fromarray(bg_arr, mode="RGBA")
    fg_im = Image.open(raw_fg).convert("RGBA")
    out_im = Image.alpha_composite(bg_im, fg_im).convert("RGB")

    out_path = os.path.join(PORTRAITS_OUT, f"pm_{species_id}.png")
    out_im.save(out_path, optimize=True)
    print(f"  [PORTRAIT] Saved 512x512 -> {out_path}")

    # Restore render settings
    scene.render.resolution_x, scene.render.resolution_y = old_rx, old_ry
    scene.render.film_transparent = old_tr
    scene.eevee.taa_render_samples = old_samp
    cam.data.lens = old_lens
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
        draw.ellipse([x1 - 2, y1 - 2, x1 + 2, y1 + 2], fill=(255, 110, 140, 235))

    out = Image.alpha_composite(im, ov).convert("RGB")
    out.save(img_path)


def render_species_qa_row(species_id, arm_obj, mesh_obj, skip_qa=False, skip_portraits=False):
    os.makedirs(QA_TILES_DIR, exist_ok=True)
    cam, center, dist = setup_qa_scene(mesh_obj, arm_obj, species_id)
    pb_map = {pb.name: pb for pb in arm_obj.pose.bones}
    arm_obj.animation_data.use_nla = False

    if not skip_portraits:
        render_studio_portrait(species_id, arm_obj, cam, center, dist)

    tile_paths = []
    if not skip_qa:
        poses = [
            ("Skeleton",  None,        0),
            ("Idle",      "Idle",      22),
            ("Walk",      "Walk",      12),
            ("Attack",    "Attack",    16),
            ("Defend",    "Defend",    16),
            ("CastMagic", "CastMagic", 26),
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
                dc = Vector((center.x + 0.22, center.y + 0.06, center.z * 0.45))
                cam.location = dc + Vector((dist * 0.96, -dist * 1.02, dist * 0.72))
                cam.rotation_euler = (dc - cam.location).normalized().to_track_quat("-Z", "Y").to_euler()
            else:
                cam.location = center + Vector((dist * 0.62, -dist * 0.78, dist * 0.30))
                cam.rotation_euler = (center - cam.location).normalized().to_track_quat("-Z", "Y").to_euler()

            tp = os.path.join(QA_TILES_DIR, f"{species_id}_{label}.png")
            bpy.context.scene.render.filepath = tp
            bpy.ops.render.render(write_still=True)

            if label == "Skeleton":
                draw_skeleton_overlay(tp, arm_obj, cam, res=320)
            tile_paths.append((label, tp))

    arm_obj.animation_data.action = None
    arm_obj.animation_data.use_nla = True
    reset_all_pose(pb_map)
    bpy.context.scene.frame_set(0)
    bpy.context.view_layer.update()
    return tile_paths


def assemble_qa_sheet(all_rows):
    cols = ["Skeleton X-Ray", "Idle", "Walk (mid)", "Attack (impact)", "Defend (brace)", "CastMagic", "Death (collapsed)"]
    tw, th = 320, 320
    pad_l = 228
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
        draw.text((12, y0 + 82), f"pm_{sid}", fill=(245, 248, 255), font=font_lbl)
        draw.text((12, y0 + 112), f"Bones: {stats['bones']}", fill=(160, 220, 255), font=font_sub)
        draw.text((12, y0 + 132), f"Tris: {stats['tris']}", fill=(160, 220, 255), font=font_sub)
        draw.text((12, y0 + 152), f"Verts: {stats['verts']}", fill=(160, 220, 255), font=font_sub)
        draw.text((12, y0 + 172), f"FBX: {stats['fbx_bytes'] / 1e6:.2f} MB", fill=(160, 255, 190), font=font_sub)
        max_s = max(stats["rt_seams"].values())
        draw.text((12, y0 + 192), f"Seam max: {max_s:.6f}", fill=(160, 255, 190), font=font_sub)
        draw.text((12, y0 + 212), f"MaxW: {stats['max_weights']} | Loose: {stats['loose']}", fill=(160, 255, 190), font=font_sub)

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
    for sid, zid, expected_bones, has_native_em in target_species:
        t0 = time.time()
        print(f"\n========== BUILDING pm_{sid} (zip {zid}, target bones={expected_bones}) ==========")
        mesh_obj = load_clean_mesh(sid, zid, use_cache=args.use_cache)
        albedo_p, normal_p, rough_p, em_p = build_textures_for_species(sid, zid, has_native_em, mesh_obj)
        wire_pbr_material(mesh_obj, sid, albedo_p, normal_p, rough_p, em_p, has_native_em)

        arm_obj, spec = build_armature(sid)
        assert len(spec) == expected_bones, f"{sid}: spec has {len(spec)} bones != expected {expected_bones}"
        n_v, n_bad = skin_mesh_anatomical(mesh_obj, arm_obj, spec, sid)
        print(f"  [SKIN] verts={n_v} bones={len(spec)} bad_unweighted={n_bad}")

        src_seams = author_all_clips(arm_obj, sid)
        print(f"  [ANIM] source loop seams={src_seams}")

        tiles = render_species_qa_row(sid, arm_obj, mesh_obj, skip_qa=args.skip_qa, skip_portraits=args.skip_portraits)

        fbx_path = os.path.join(MODELS_OUT, f"pm_{sid}.fbx")
        export_fbx(arm_obj, mesh_obj, fbx_path)
        stats = verify_fbx_roundtrip(fbx_path, sid, expected_bones)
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
        print(f"pm_{sid}: bones={st['bones']} tris={st['tris']} verts={st['verts']} "
              f"loose={st['loose']} unweighted={st['unweighted']} maxW={st['max_weights']} "
              f"fbx={st['fbx_bytes']/1e6:.2f}MB seams={st['rt_seams']} nans={st['nans']}")


if __name__ == "__main__":
    main()
