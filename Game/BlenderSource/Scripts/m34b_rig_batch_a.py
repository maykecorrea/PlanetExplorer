"""
Map 3 & 4 Wave-2 (Ferrum-IX) Rig & 8-Clip Animation Pipeline — Batch A
Species:
  1. pm_domo_espinhoso    (zip 3 GLB, Normal, Grounded, 26 bones, extracted amber/ochre vents emissive)
  2. pm_bruto_ciclope     (zip 4 GLB, Elite,  Grounded, 28 bones, extracted crimson furnace ribs & eye glow)
  3. pm_tita_exoesqueleto (zip 5 GLB, Apex,   Grounded, 32 bones, native texture_emissive.png)
  4. pm_tartaruga_mosaico (zip 7 GLB, Normal, Grounded, 25 bones, native texture_emissive.png)

Usage (Blender 4.0.2):
  blender --background --python Game/BlenderSource/Scripts/m34b_rig_batch_a.py -- [--use-cache] [--only <id>] [--skip-qa] [--skip-portraits]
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
COORDINATOR_SCRATCH = "/home/antigravity/.gemini/jetski/brain/v1/default/jetski_remote_agents_3p_devbox/983b108c-e908-451b-a069-fa2ba65ec636"
EXTRACTED_DIR = "/tmp/m34b_drive/extracted"
CACHE_DIR = "/home/antigravity/.gemini/jetski/brain/834e3784645dcd4d54893896336d2796/scratch/m34b_rig_a_cache"
QA_TILES_DIR = os.path.join(CACHE_DIR, "qa_tiles")
QA_OUT = os.path.join(COORDINATOR_SCRATCH, "m34b_rig_a_qa.png")
PORTRAITS_OUT = os.path.join(COORDINATOR_SCRATCH, "scratch/m34b_monsters/raw_portraits")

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
    ("domo_espinhoso",    3, 26, "extracted"),
    ("bruto_ciclope",     4, 28, "extracted"),
    ("tita_exoesqueleto", 5, 32, "native"),
    ("tartaruga_mosaico", 7, 25, "native"),
]


# ---------------------------------------------------------------------------
# GUID & .meta Utilities (deterministic prefix pm_m34b_a:, zero collisions)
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
        g = hashlib.sha256(f"pm_m34b_a:{seed}:{i}".encode("utf-8")).hexdigest()[:32]
        if g not in used_guids:
            used_guids.add(g)
            return g
        i += 1


def deterministic_internal_id(seed, used_ids):
    i = 0
    while True:
        h = hashlib.sha256(f"pm_m34b_a_clip:{seed}:{i}".encode("utf-8")).digest()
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
        print(f"  [EMISSIVE] {species_id}: NATIVE active_glow_pixels={nz_pct:.2f}%")
        em_img.save(em_path, optimize=True)
    else:
        alb = np.asarray(albedo_img, dtype=np.float32) / 255.0
        r, g, b = alb[:, :, 0], alb[:, :, 1], alb[:, :, 2]
        lum = 0.299 * r + 0.587 * g + 0.114 * b

        if species_id == "domo_espinhoso":
            # Warm amber/ochre vents: translucent rosy front dome membrane + spine socket vents around ring
            def front_membrane_zone(co):
                d = np.linalg.norm(co - np.array([0.0, -0.58, 1.18]), axis=1)
                return np.clip(1.0 - d / 0.36, 0.0, 1.0)

            def spine_vent_zone(co):
                rad = np.sqrt(co[:, 0] ** 2 + co[:, 1] ** 2)
                ring = (rad > 0.62) & (co[:, 2] > 0.68) & (co[:, 2] < 1.04)
                return ring.astype(np.float32)

            m_mem = rasterize_3d_mask_to_uv(mesh_obj, TEX_SIZE, front_membrane_zone, blur=3.0)
            m_ring = rasterize_3d_mask_to_uv(mesh_obj, TEX_SIZE, spine_vent_zone, blur=2.0)

            # Warm reddish-pink membrane crevices & bright dome veins -> amber-ochre glow
            warm_red = np.clip((r - (g + b) * 0.5 - 0.02) / 0.20, 0.0, 1.0)
            mem_sig = np.clip(warm_red * 0.90 + (lum - 0.52) * 0.35, 0.0, 1.0) * m_mem
            # Spine ring sockets: recessed warm seams near spine bases
            vent_sig = np.clip((0.36 - lum) / 0.24, 0.0, 1.0) * np.clip((r - b) / 0.20, 0.0, 1.0) * m_ring

            em = np.zeros_like(alb)
            em += mem_sig[:, :, None] * np.array([1.0, 0.58, 0.18]) * 0.95
            em += vent_sig[:, :, None] * np.array([0.96, 0.62, 0.16]) * 0.72

        elif species_id == "bruto_ciclope":
            # Crimson furnace ribs on shoulders/flanks + glowing cyclops eye!
            def eye_zone(co):
                d = np.linalg.norm(co - np.array([0.0, -0.78, 1.38]), axis=1)
                return np.clip(1.0 - d / 0.22, 0.0, 1.0)

            def ribs_zone(co):
                in_flank = (np.abs(co[:, 0]) > 0.22) & (co[:, 1] > -0.60) & (co[:, 1] < 0.42) & (co[:, 2] > 1.02) & (co[:, 2] < 1.66)
                return in_flank.astype(np.float32)

            m_eye = rasterize_3d_mask_to_uv(mesh_obj, TEX_SIZE, eye_zone, blur=4.0)
            m_ribs = rasterize_3d_mask_to_uv(mesh_obj, TEX_SIZE, ribs_zone, blur=2.2)

            # Cyclops iris: distinct saturated blue ring inside socket -> smooth molten crimson eye
            iris_blue = np.clip((b - r - 0.02) / 0.24, 0.0, 1.0) * (m_eye > 0.30)
            pupil_core = np.clip((0.18 - lum) / 0.16, 0.0, 1.0) * (m_eye > 0.60)
            # Shoulder furnace ribs: red fleshy slats along flanks
            rib_sig = np.clip((r - g - 0.04) / 0.18, 0.0, 1.0) * np.clip((r - b - 0.02) / 0.18, 0.0, 1.0) * m_ribs

            em = np.zeros_like(alb)
            em += iris_blue[:, :, None] * np.array([1.0, 0.18, 0.08]) * 0.68
            em += pupil_core[:, :, None] * np.array([1.0, 0.45, 0.10]) * 0.48
            em += rib_sig[:, :, None] * np.array([0.96, 0.20, 0.09]) * 0.88
        else:
            raise ValueError(f"No emissive extractor for {species_id}")

        em = np.clip(em, 0.0, 1.0)
        nz_pct = float((em.max(axis=2) > 0.05).mean() * 100.0)
        print(f"  [EMISSIVE] {species_id}: EXTRACTED active_glow_pixels={nz_pct:.2f}%")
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
    bsdf.inputs["Emission Strength"].default_value = 1.65 if species_id in ("tita_exoesqueleto", "tartaruga_mosaico") else 1.55


# ---------------------------------------------------------------------------
# Mesh Loading (weld BEFORE decimate, strictly 17.5k..18k tris, 0 loose verts)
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

    # Decimate Collapse -> TARGET_TRIS
    welded_tris = len(obj.data.polygons)
    mod = obj.modifiers.new("Decimate", "DECIMATE")
    mod.decimate_type = "COLLAPSE"
    mod.ratio = float(TARGET_TRIS) / max(1, welded_tris)
    mod.use_collapse_triangulate = True
    bpy.ops.object.modifier_apply(modifier=mod.name)

    bm = bmesh.new()
    bm.from_mesh(obj.data)
    loose_v = [v for v in bm.verts if len(v.link_faces) == 0]
    if loose_v:
        bmesh.ops.delete(bm, geom=loose_v, context="VERTS")
    non_tri = [f for f in bm.faces if len(f.verts) > 3]
    if non_tri:
        bmesh.ops.triangulate(bm, faces=non_tri)
    bm.to_mesh(obj.data)
    bm.free()
    obj.data.update()

    # Re-ground min Z to 0.0 & sanitize NaN/Inf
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
# Skeleton Specs (measured from 4-view ortho grid renders of each GLB)
# Tuple: (name, parent, head_xyz, tail_xyz, use_deform, zone_tag)
# ---------------------------------------------------------------------------
def get_skeleton_spec(species_id):
    if species_id == "domo_espinhoso":
        # 26 bones: quadruped spine/neck/4 legs (3 segs each) + dome shell + 8 ring spines
        bones = [
            ("Root",         None,     (0.0,  0.00, 0.00), (0.0,  0.00, 0.28), False, "root"),
            ("Pelvis",       "Root",   (0.0,  0.30, 0.62), (0.0,  0.06, 0.72), True,  "core"),
            ("Spine1",       "Pelvis", (0.0,  0.06, 0.72), (0.0, -0.22, 0.78), True,  "core"),
            ("Spine2",       "Spine1", (0.0, -0.22, 0.78), (0.0, -0.46, 0.80), True,  "core"),
            ("Neck",         "Spine2", (0.0, -0.46, 0.80), (0.0, -0.64, 0.84), True,  "front"),
            ("DomeCore",     "Spine1", (0.0,  0.00, 0.88), (0.0,  0.00, 1.54), True,  "dome"),
        ]
        for side, s in [("L", 1.0), ("R", -1.0)]:
            bones += [
                (f"SpineFront_{side}", "DomeCore", (0.26*s, -0.64, 0.92), (0.36*s, -0.92, 0.74), True, f"spine_f_{side}"),
                (f"SpineSideF_{side}", "DomeCore", (0.56*s, -0.34, 0.92), (0.82*s, -0.48, 0.74), True, f"spine_sf_{side}"),
                (f"SpineSideM_{side}", "DomeCore", (0.64*s,  0.00, 0.92), (0.94*s,  0.00, 0.74), True, f"spine_sm_{side}"),
                (f"SpineSideB_{side}", "DomeCore", (0.56*s,  0.38, 0.92), (0.82*s,  0.48, 0.74), True, f"spine_sb_{side}"),
                (f"Hip_F_{side}",      "Spine2",         (0.42*s, -0.44, 0.50), (0.49*s, -0.50, 0.30), True, f"fleg_{side}"),
                (f"Knee_F_{side}",     f"Hip_F_{side}",  (0.49*s, -0.50, 0.30), (0.48*s, -0.48, 0.12), True, f"fleg_{side}"),
                (f"Foot_F_{side}",     f"Knee_F_{side}", (0.48*s, -0.48, 0.12), (0.46*s, -0.62, 0.02), True, f"fleg_{side}"),
                (f"Hip_B_{side}",      "Pelvis",         (0.42*s,  0.42, 0.50), (0.48*s,  0.42, 0.30), True, f"bleg_{side}"),
                (f"Knee_B_{side}",     f"Hip_B_{side}",  (0.48*s,  0.42, 0.30), (0.48*s,  0.46, 0.12), True, f"bleg_{side}"),
                (f"Foot_B_{side}",     f"Knee_B_{side}", (0.48*s,  0.46, 0.12), (0.47*s,  0.32, 0.02), True, f"bleg_{side}"),
            ]
        return bones

    if species_id == "bruto_ciclope":
        # 28 bones: heavy knuckle-walker brute, cyclops head/eyelid, shoulder ribs, 5-seg arms/fists, 4-seg legs
        bones = [
            ("Root",        None,     (0.0,  0.00, 0.00), (0.0,  0.00, 0.30), False, "root"),
            ("Pelvis",      "Root",   (0.0,  0.56, 0.90), (0.0,  0.30, 1.08), True,  "core"),
            ("Spine1",      "Pelvis", (0.0,  0.30, 1.08), (0.0,  0.00, 1.28), True,  "core"),
            ("Spine2",      "Spine1", (0.0,  0.00, 1.28), (0.0, -0.32, 1.44), True,  "core"),
            ("CarapaceTop", "Spine1", (0.0,  0.16, 1.56), (0.0, -0.18, 1.84), True,  "carapace"),
            ("Neck",        "Spine2", (0.0, -0.32, 1.44), (0.0, -0.58, 1.40), True,  "head"),
            ("Head",        "Neck",   (0.0, -0.58, 1.40), (0.0, -0.84, 1.38), True,  "head"),
            ("EyeLid",      "Head",   (0.0, -0.70, 1.48), (0.0, -0.86, 1.40), True,  "eye"),
        ]
        for side, s in [("L", 1.0), ("R", -1.0)]:
            bones += [
                (f"Ribs_{side}",     "Spine1",              (0.32*s,  0.14, 1.22), (0.48*s, -0.12, 1.46), True, f"ribs_{side}"),
                (f"Clavicle_{side}", "Spine2",              (0.28*s, -0.30, 1.38), (0.50*s, -0.36, 1.36), True, f"arm_{side}"),
                (f"UpperArm_{side}", f"Clavicle_{side}",    (0.50*s, -0.36, 1.36), (0.64*s, -0.34, 0.90), True, f"arm_{side}"),
                (f"Forearm_{side}",  f"UpperArm_{side}",    (0.64*s, -0.34, 0.90), (0.60*s, -0.52, 0.44), True, f"arm_{side}"),
                (f"Wrist_{side}",    f"Forearm_{side}",     (0.60*s, -0.52, 0.44), (0.56*s, -0.55, 0.22), True, f"arm_{side}"),
                (f"Fist_{side}",     f"Wrist_{side}",       (0.56*s, -0.55, 0.22), (0.54*s, -0.58, 0.04), True, f"arm_{side}"),
                (f"Hip_{side}",      "Pelvis",              (0.34*s,  0.46, 0.92), (0.40*s,  0.36, 0.56), True, f"leg_{side}"),
                (f"Knee_{side}",     f"Hip_{side}",         (0.40*s,  0.36, 0.56), (0.42*s,  0.62, 0.26), True, f"leg_{side}"),
                (f"Ankle_{side}",    f"Knee_{side}",        (0.42*s,  0.62, 0.26), (0.42*s,  0.60, 0.08), True, f"leg_{side}"),
                (f"Foot_{side}",     f"Ankle_{side}",       (0.42*s,  0.60, 0.08), (0.42*s,  0.40, 0.02), True, f"leg_{side}"),
            ]
        return bones

    if species_id == "tita_exoesqueleto":
        # 32 bones: apex exoskeleton titan, jaw, tail, 6 dorsal reactor stacks, 4 multi-seg limbs + front claws
        bones = [
            ("Root",   None,     (0.0,  0.00, 0.00), (0.0,  0.00, 0.30), False, "root"),
            ("Pelvis", "Root",   (0.0,  0.38, 1.00), (0.0,  0.14, 1.10), True,  "core"),
            ("Spine1", "Pelvis", (0.0,  0.14, 1.10), (0.0, -0.14, 1.18), True,  "core"),
            ("Spine2", "Spine1", (0.0, -0.14, 1.18), (0.0, -0.40, 1.22), True,  "core"),
            ("Neck",   "Spine2", (0.0, -0.40, 1.22), (0.0, -0.58, 1.22), True,  "head"),
            ("Head",   "Neck",   (0.0, -0.58, 1.22), (0.0, -0.85, 1.18), True,  "head"),
            ("Jaw",    "Head",   (0.0, -0.58, 1.02), (0.0, -0.82, 0.88), True,  "jaw"),
            ("Tail",   "Pelvis", (0.0,  0.50, 1.06), (0.0,  0.82, 0.90), True,  "tail"),
        ]
        for side, s in [("L", 1.0), ("R", -1.0)]:
            bones += [
                (f"Reactor_F_{side}", "Spine2",            (0.28*s, -0.32, 1.44), (0.34*s, -0.40, 1.76), True, f"react_f_{side}"),
                (f"Reactor_M_{side}", "Spine1",            (0.26*s,  0.02, 1.48), (0.32*s,  0.04, 1.88), True, f"react_m_{side}"),
                (f"Reactor_B_{side}", "Pelvis",            (0.22*s,  0.34, 1.42), (0.28*s,  0.36, 1.72), True, f"react_b_{side}"),
                (f"Hip_F_{side}",     "Spine2",            (0.42*s, -0.34, 1.10), (0.54*s, -0.32, 0.78), True, f"fleg_{side}"),
                (f"Knee_F_{side}",    f"Hip_F_{side}",     (0.54*s, -0.32, 0.78), (0.48*s, -0.42, 0.36), True, f"fleg_{side}"),
                (f"Ankle_F_{side}",   f"Knee_F_{side}",    (0.48*s, -0.42, 0.36), (0.44*s, -0.46, 0.14), True, f"fleg_{side}"),
                (f"Foot_F_{side}",    f"Ankle_F_{side}",   (0.44*s, -0.46, 0.14), (0.44*s, -0.52, 0.06), True, f"fleg_{side}"),
                (f"Claw_F_{side}",    f"Foot_F_{side}",    (0.44*s, -0.52, 0.06), (0.44*s, -0.68, 0.02), True, f"fleg_{side}"),
                (f"Hip_B_{side}",     "Pelvis",            (0.36*s,  0.40, 1.00), (0.42*s,  0.26, 0.64), True, f"bleg_{side}"),
                (f"Knee_B_{side}",    f"Hip_B_{side}",     (0.42*s,  0.26, 0.64), (0.44*s,  0.54, 0.30), True, f"bleg_{side}"),
                (f"Ankle_B_{side}",   f"Knee_B_{side}",    (0.44*s,  0.54, 0.30), (0.44*s,  0.50, 0.10), True, f"bleg_{side}"),
                (f"Foot_B_{side}",    f"Ankle_B_{side}",   (0.44*s,  0.50, 0.10), (0.44*s,  0.30, 0.02), True, f"bleg_{side}"),
            ]
        return bones

    if species_id == "tartaruga_mosaico":
        # 25 bones: hex mosaic armored turtle, jaw, shell core, 3 glowing crown eyes, 4 wide 4-seg pad legs
        bones = [
            ("Root",       None,        (0.0,   0.00, 0.00), (0.0,   0.00, 0.24), False, "root"),
            ("Pelvis",     "Root",      (0.0,   0.28, 0.26), (0.0,   0.04, 0.32), True,  "core"),
            ("Spine1",     "Pelvis",    (0.0,   0.04, 0.32), (0.0,  -0.26, 0.34), True,  "core"),
            ("Spine2",     "Spine1",    (0.0,  -0.26, 0.34), (0.0,  -0.56, 0.34), True,  "core"),
            ("ShellCore",  "Spine1",    (0.0,   0.00, 0.40), (0.0,   0.00, 0.78), True,  "shell"),
            ("Jaw",        "Spine2",    (0.0,  -0.60, 0.30), (0.0,  -0.88, 0.24), True,  "jaw"),
            ("CrownEye_F", "ShellCore", (0.0,  -0.14, 0.80), (0.0,  -0.16, 0.96), True,  "crown"),
            ("CrownEye_L", "ShellCore", (0.12,  0.08, 0.80), (0.14,  0.10, 0.96), True,  "crown"),
            ("CrownEye_R", "ShellCore", (-0.12, 0.08, 0.80), (-0.14, 0.10, 0.96), True,  "crown"),
        ]
        for side, s in [("L", 1.0), ("R", -1.0)]:
            bones += [
                (f"Hip_F_{side}",   "Spine2",         (0.34*s, -0.34, 0.28), (0.50*s, -0.42, 0.20), True, f"fleg_{side}"),
                (f"Knee_F_{side}",  f"Hip_F_{side}",  (0.50*s, -0.42, 0.20), (0.56*s, -0.46, 0.12), True, f"fleg_{side}"),
                (f"Ankle_F_{side}", f"Knee_F_{side}", (0.56*s, -0.46, 0.12), (0.58*s, -0.46, 0.05), True, f"fleg_{side}"),
                (f"Pad_F_{side}",   f"Ankle_F_{side}",(0.58*s, -0.46, 0.05), (0.66*s, -0.54, 0.02), True, f"fleg_{side}"),
                (f"Hip_B_{side}",   "Pelvis",         (0.36*s,  0.34, 0.28), (0.52*s,  0.44, 0.20), True, f"bleg_{side}"),
                (f"Knee_B_{side}",  f"Hip_B_{side}",  (0.52*s,  0.44, 0.20), (0.60*s,  0.48, 0.12), True, f"bleg_{side}"),
                (f"Ankle_B_{side}", f"Knee_B_{side}", (0.60*s,  0.48, 0.12), (0.62*s,  0.46, 0.05), True, f"bleg_{side}"),
                (f"Pad_B_{side}",   f"Ankle_B_{side}",(0.62*s,  0.46, 0.05), (0.70*s,  0.54, 0.02), True, f"bleg_{side}"),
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

        if species_id == "domo_espinhoso":
            if zt == "dome":
                compat[z < 0.72, j] = 0.05
            elif zt.startswith("spine_"):
                compat[(z < 0.62) | (z > 1.12), j] = 0.04
                rad = np.sqrt(x * x + y * y)
                compat[rad < 0.50, j] = 0.05
            elif zt.startswith("fleg_"):
                compat[(z > 0.62) | (y > 0.05), j] = 0.03
            elif zt.startswith("bleg_"):
                compat[(z > 0.62) | (y < -0.05), j] = 0.03
            elif zt == "front":
                compat[(y > -0.35) | (z < 0.55) | (z > 1.18), j] = 0.06

        elif species_id == "bruto_ciclope":
            if zt.startswith("arm_"):
                compat[(np.abs(x) < 0.30) | (y > 0.14) | (z > 1.56), j] = 0.02
            elif zt.startswith("leg_"):
                compat[(z > 1.02) | (y < 0.08), j] = 0.02
            elif zt.startswith("ribs_"):
                compat[(np.abs(x) < 0.20) | (z < 0.98) | (z > 1.66) | (y < -0.58) | (y > 0.45), j] = 0.04
            elif zt == "eye":
                compat[(y > -0.58) | (z < 1.18) | (z > 1.64) | (np.abs(x) > 0.26), j] = 0.03
            elif zt == "head":
                compat[(y > -0.38) | (z < 1.04) | (np.abs(x) > 0.34), j] = 0.04
            elif zt == "carapace":
                compat[z < 1.38, j] = 0.05
            elif zt == "core":
                compat[(np.abs(x) > 0.44) | (z < 0.68), j] = 0.10

        elif species_id == "tita_exoesqueleto":
            if zt.startswith("react_"):
                compat[z < 1.36, j] = 0.02
            elif zt.startswith("fleg_"):
                compat[(z > 1.24) | (y > 0.04) | (np.abs(x) < 0.18), j] = 0.02
            elif zt.startswith("bleg_"):
                compat[(z > 1.18) | (y < 0.02) | (np.abs(x) < 0.16), j] = 0.02
            elif zt == "jaw":
                compat[(z > 1.10) | (y > -0.44) | (np.abs(x) > 0.24), j] = 0.03
            elif zt == "head":
                compat[(z < 0.96) | (y > -0.42) | (np.abs(x) > 0.28), j] = 0.03
            elif zt == "tail":
                compat[(y < 0.42) | (np.abs(x) > 0.24), j] = 0.03
            elif zt == "core":
                compat[(z > 1.48) | (z < 0.72) | (np.abs(x) > 0.38), j] = 0.10

        elif species_id == "tartaruga_mosaico":
            if zt.startswith("fleg_"):
                compat[(z > 0.30) | (y > 0.04) | (np.abs(x) < 0.24), j] = 0.02
            elif zt.startswith("bleg_"):
                compat[(z > 0.30) | (y < -0.04) | (np.abs(x) < 0.24), j] = 0.02
            elif zt == "crown":
                compat[z < 0.74, j] = 0.02
            elif zt == "jaw":
                compat[(y > -0.52) | (z > 0.46) | (np.abs(x) > 0.36), j] = 0.03
            elif zt == "shell":
                compat[z < 0.28, j] = 0.04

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
        "domo_espinhoso": 0.075,
        "bruto_ciclope": 0.065,
        "tita_exoesqueleto": 0.050,
        "tartaruga_mosaico": 0.062,
    }
    sharpness = sharpness_map.get(species_id, 0.055)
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

    # --- 1. DOMO ESPINHOSO (Spiny Dome Quadruped) ---
    if species_id == "domo_espinhoso":
        spines = [f"{p}_{s}" for p in ("SpineFront", "SpineSideF", "SpineSideM", "SpineSideB") for s in ("L", "R")]
        if clip_name == "Spawn":
            e = smoothstep(u)
            pop = pulse(u, 0.72, 0.24)
            wl("Pelvis", 0.0, 0.0, -0.28 * (1 - e))
            wr("Pelvis", -12 * (1 - e), 0, 0)
            ws("DomeCore", 1.0 + 0.08 * pop, 1.0 + 0.08 * pop, 0.88 + 0.12 * e + 0.08 * pop)
            for sn in spines:
                s = 1 if sn.endswith("_L") else -1
                wr(sn, -18 * (1 - e), 22 * s * (1 - e) - 14 * s * pop, 0)
            for side in ("L", "R"):
                s = 1 if side == "L" else -1
                wr(f"Hip_F_{side}", 24 * (1 - e), 14 * s * (1 - e), 0)
                wr(f"Hip_B_{side}", -22 * (1 - e), -14 * s * (1 - e), 0)
        elif clip_name == "Idle":
            b1 = math.sin(two_pi * u)
            b2 = math.sin(two_pi * 2.0 * u)
            wl("Pelvis", 0.0, 0.0, 0.024 * b1)
            wr("Pelvis", 3.0 * b1, 2.0 * math.sin(two_pi * u), 0)
            wr("Spine2", 3.5 * b1, 0, 0)
            wr("Neck", -4.0 * b1, 0, 3.0 * b1)
            ds = 1.0 + 0.045 * (0.5 - 0.5 * math.cos(two_pi * 2.0 * u))
            ws("DomeCore", ds, ds, 1.0 + 0.055 * (0.5 - 0.5 * math.cos(two_pi * u)))
            for sn in spines:
                s = 1 if sn.endswith("_L") else -1
                wr(sn, 6.0 * b2, -8.0 * s * b1, 0)
        elif clip_name == "Walk":
            p1 = math.sin(two_pi * u)
            c1 = math.cos(two_pi * u)
            p2 = math.sin(two_pi * 2.0 * u)
            wl("Pelvis", 0.025 * p1, 0.0, 0.045 * abs(p1))
            wr("Pelvis", 5.5 * p2, 6.0 * p1, 5.0 * p1)
            wr("DomeCore", -3.0 * p2, -3.5 * p1, 0)
            for side in ("L", "R"):
                s = 1 if side == "L" else -1
                lift_f = max(0.0, s * c1)
                lift_b = max(0.0, -s * c1)
                wr(f"Hip_F_{side}", 28 * s * p1, 0, 0)
                wr(f"Knee_F_{side}", -28 * lift_f, 0, 0)
                wr(f"Foot_F_{side}", 16 * lift_f, 0, 0)
                wr(f"Hip_B_{side}", -28 * s * p1, 0, 0)
                wr(f"Knee_B_{side}", 28 * lift_b, 0, 0)
                wr(f"Foot_B_{side}", -16 * lift_b, 0, 0)
            for sn in spines:
                s = 1 if sn.endswith("_L") else -1
                wr(sn, 8.0 * p2, -6.0 * s * p1, 0)
        elif clip_name == "Attack":
            a = env_attack(u, 0.30, 0.50, 0.94)
            snap = pulse(u, 0.50, 0.16)
            wl("Pelvis", 0.0, -0.14 * max(0, a), 0.07 * snap - 0.05 * max(0, -a))
            wr("Pelvis", 16 * a, 0, 0)
            wr("DomeCore", 10 * snap - 8 * max(0, -a), 0, 0)
            ws("DomeCore", 1.0 + 0.045 * snap, 1.0 + 0.05 * snap, 1.0 + 0.03 * snap)
            for sn in spines:
                s = 1 if sn.endswith("_L") else -1
                sp_len = 1.0 + 0.16 * snap
                ws(sn, sp_len, sp_len, sp_len)
                wr(sn, -18 * snap, -14 * s * snap, 0)
            for side in ("L", "R"):
                wr(f"Hip_F_{side}", -24 * a, 0, 0)
                wr(f"Hip_B_{side}", 20 * a, 0, 0)
        elif clip_name == "Defend":
            g = pulse(u, 0.45, 0.44)
            wl("Pelvis", 0.0, 0.0, -0.22 * g)
            ws("DomeCore", 1.0 + 0.05 * g, 1.0 + 0.05 * g, 0.93 + 0.07 * (1 - g))
            for sn in spines:
                s = 1 if sn.endswith("_L") else -1
                wr(sn, 20 * g, 24 * s * g, 0)
                ws(sn, 1.0 + 0.12 * g, 1.0 + 0.12 * g, 1.0 + 0.12 * g)
            for side in ("L", "R"):
                s = 1 if side == "L" else -1
                wr(f"Hip_F_{side}", 18 * g, 20 * s * g, 0)
                wr(f"Hip_B_{side}", -16 * g, -20 * s * g, 0)
        elif clip_name == "CastMagic":
            ch = pulse(u, 0.52, 0.42)
            vib = math.sin(u * 10 * math.pi) * ch
            wl("Pelvis", 0.0, 0.0, 0.08 * ch)
            wr("DomeCore", -6 * ch + 3 * vib, 0, 8 * vib)
            ws("DomeCore", 1.0 + 0.08 * ch, 1.0 + 0.08 * ch, 1.0 + 0.10 * ch)
            for sn in spines:
                s = 1 if sn.endswith("_L") else -1
                wr(sn, -26 * ch, -22 * s * ch, 0)
                ws(sn, 1.0 + 0.18 * ch, 1.0 + 0.18 * ch, 1.0 + 0.18 * ch)
        elif clip_name == "Skill":
            # Boiling dome rupture leap & spine burst!
            wind = pulse(u, 0.22, 0.20)
            leap = pulse(u, 0.48, 0.20)
            slam = pulse(u, 0.72, 0.18)
            wl("Pelvis", 0.0, 0.0, -0.18 * wind + 0.36 * leap - 0.18 * slam)
            wr("Pelvis", 12 * wind - 16 * leap + 14 * slam, 0, 0)
            ws("DomeCore", 1.0 + 0.06 * slam, 1.0 + 0.06 * slam, 1.0 + 0.08 * leap - 0.05 * wind)
            for sn in spines:
                s = 1 if sn.endswith("_L") else -1
                wr(sn, -28 * (leap + slam), -22 * s * slam, 0)
                ws(sn, 1.0 + 0.18 * slam, 1.0 + 0.18 * slam, 1.0 + 0.18 * slam)
            for side in ("L", "R"):
                wr(f"Hip_F_{side}", 32 * leap - 22 * slam, 0, 0)
                wr(f"Hip_B_{side}", -32 * leap + 20 * slam, 0, 0)
        elif clip_name == "Death":
            d = ease_in_out(min(1.0, u / 0.80))
            stagger = pulse(u, 0.22, 0.20)
            wl("Pelvis", 0.0, 0.08 * d, 0.06 * stagger - 0.34 * d)
            wr("Pelvis", 14 * d, 62 * d, 12 * d)
            ws("DomeCore", 1.0 - 0.10 * d, 1.0 - 0.10 * d, 1.0 - 0.14 * d)
            for side in ("L", "R"):
                s = 1 if side == "L" else -1
                wr(f"Hip_F_{side}", 28 * d, 32 * s * d, 0)
                wr(f"Hip_B_{side}", -24 * d, -28 * s * d, 0)

    # --- 2. BRUTO CICLOPE (Heavy Knuckle-Walker Cyclops Brute) ---
    elif species_id == "bruto_ciclope":
        if clip_name == "Spawn":
            e = smoothstep(u)
            roar = pulse(u, 0.72, 0.24)
            wl("Pelvis", 0.0, 0.0, -0.34 * (1 - e))
            wr("Spine1", 22 * (1 - e) - 18 * roar, 0, 0)
            wr("Head", -20 * (1 - e) + 10 * roar, 0, 0)
            wr("EyeLid", 26 * (1 - e) - 18 * roar, 0, 0)
            for side in ("L", "R"):
                s = 1 if side == "L" else -1
                wr(f"UpperArm_{side}", -26 * (1 - e) - 24 * roar, -18 * s * roar, 0)
                wr(f"Forearm_{side}", 24 * (1 - e), 0, 0)
                wr(f"Ribs_{side}", 0, -12 * s * roar, 0)
        elif clip_name == "Idle":
            b1 = math.sin(two_pi * u)
            b2 = math.sin(two_pi * 2.0 * u)
            wl("Pelvis", 0.0, 0.0, 0.032 * b1)
            wr("Spine1", 4.5 * b1, 0, 3.0 * b1)
            wr("Spine2", 5.0 * b1, 0, -4.0 * b1)
            wr("Head", -5.0 * b1, 2.0 * b2, 7.5 * math.sin(two_pi * u))
            wr("EyeLid", -8.0 * (0.5 - 0.5 * math.cos(two_pi * 2.0 * u)), 0, 0)
            rib_s = 1.0 + 0.08 * (0.5 - 0.5 * math.cos(two_pi * 2.0 * u))
            for side in ("L", "R"):
                s = 1 if side == "L" else -1
                ws(f"Ribs_{side}", rib_s, rib_s, rib_s)
                wr(f"UpperArm_{side}", 5.0 * b1, -4.0 * s * b1, 0)
                wr(f"Forearm_{side}", -5.0 * b1, 0, 0)
        elif clip_name == "Walk":
            # Heavy gorilla knuckle-walk gait (diagonal pairs!)
            p1 = math.sin(two_pi * u)
            c1 = math.cos(two_pi * u)
            p2 = math.sin(two_pi * 2.0 * u)
            wl("Pelvis", 0.045 * p1, 0.0, 0.068 * abs(p1))
            wr("Pelvis", 6.0 * p2, 7.0 * p1, 8.0 * p1)
            wr("Spine2", -5.0 * p2, -5.0 * p1, -10.0 * p1)
            wr("Head", 4.0 * p2, 0, 6.0 * p1)
            for side in ("L", "R"):
                s = 1 if side == "L" else -1
                lift_a = max(0.0, s * c1)
                lift_l = max(0.0, -s * c1)
                wr(f"UpperArm_{side}", 32 * s * p1, -8 * s * lift_a, 0)
                wr(f"Forearm_{side}", -28 * lift_a, 0, 0)
                wr(f"Fist_{side}", 16 * lift_a, 0, 0)
                wr(f"Hip_{side}", -32 * s * p1, 0, 0)
                wr(f"Knee_{side}", 36 * lift_l, 0, 0)
                wr(f"Foot_{side}", -20 * lift_l, 0, 0)
        elif clip_name == "Attack":
            # Massive right knuckle-slam lunge!
            a = env_attack(u, 0.30, 0.50, 0.94)
            snap = pulse(u, 0.50, 0.16)
            wl("Pelvis", 0.0, -0.22 * max(0, a), 0.12 * max(0, -a) - 0.10 * snap)
            wr("Spine1", -22 * max(0, -a) + 28 * snap, 0, -18 * max(0, -a) + 22 * snap)
            wr("Head", -14 * snap, 0, 0)
            wr("EyeLid", -18 * snap, 0, 0)
            wr("UpperArm_R", 52 * max(0, -a) - 72 * snap, -20 * snap, 0)
            wr("Forearm_R", -42 * max(0, -a) + 32 * snap, 0, 0)
            wr("UpperArm_L", -24 * a, 14 * snap, 0)
            for side in ("L", "R"):
                wr(f"Hip_{side}", 20 * a, 0, 0)
        elif clip_name == "Defend":
            # Crosses giant gauntleted fists cleanly in front of the cyclops eye!
            g = pulse(u, 0.45, 0.42)
            wl("Pelvis", 0.0, 0.05 * g, -0.20 * g)
            wr("Spine2", 18 * g, 0, 0)
            wr("Head", 18 * g, 0, 0)
            wr("EyeLid", 26 * g, 0, 0)
            for side in ("L", "R"):
                s = 1 if side == "L" else -1
                wr(f"Clavicle_{side}", 0, 0, -16 * s * g)
                wr(f"UpperArm_{side}", -34 * g, 28 * s * g, -18 * s * g)
                wr(f"Forearm_{side}", -28 * g, 16 * s * g, 0)
        elif clip_name == "CastMagic":
            # Rears up venting crimson furnace ribs!
            ch = pulse(u, 0.52, 0.42)
            vib = math.sin(u * 10 * math.pi) * ch
            wl("Pelvis", 0.0, 0.0, 0.14 * ch)
            wr("Spine1", -24 * ch, 0, 0)
            wr("Spine2", -18 * ch, 0, 0)
            wr("Head", -16 * ch + 3 * vib, 0, 0)
            wr("EyeLid", -26 * ch, 0, 0)
            for side in ("L", "R"):
                s = 1 if side == "L" else -1
                ws(f"Ribs_{side}", 1.0 + 0.34 * ch, 1.0 + 0.34 * ch, 1.0 + 0.34 * ch)
                wr(f"UpperArm_{side}", -62 * ch, -32 * s * ch, 0)
                wr(f"Forearm_{side}", -24 * ch, 0, 0)
        elif clip_name == "Skill":
            # Twin-fist ground-shattering hammer slam!
            wind = pulse(u, 0.24, 0.20)
            slam = pulse(u, 0.56, 0.18)
            wl("Pelvis", 0.0, -0.14 * slam, 0.28 * wind - 0.28 * slam)
            wr("Spine1", -34 * wind + 40 * slam, 0, 0)
            wr("Spine2", -20 * wind + 26 * slam, 0, 0)
            wr("Head", -18 * wind + 16 * slam, 0, 0)
            for side in ("L", "R"):
                s = 1 if side == "L" else -1
                ws(f"Ribs_{side}", 1.0 + 0.38 * (wind + slam), 1.0 + 0.38 * (wind + slam), 1.0 + 0.38 * slam)
                wr(f"UpperArm_{side}", -98 * wind + 48 * slam, -24 * s * wind, 0)
                wr(f"Forearm_{side}", -24 * wind + 22 * slam, 0, 0)
        elif clip_name == "Death":
            d = ease_in_out(min(1.0, u / 0.80))
            stagger = pulse(u, 0.22, 0.20)
            wl("Pelvis", 0.0, 0.10 * d, 0.06 * stagger - 0.44 * d)
            wr("Pelvis", 26 * d, 72 * d, 14 * d)
            wr("Spine2", 22 * d, 14 * d, 0)
            wr("Head", 28 * d, -18 * d, 0)
            wr("EyeLid", 34 * d, 0, 0)
            for side in ("L", "R"):
                s = 1 if side == "L" else -1
                wr(f"UpperArm_{side}", 24 * d, 28 * s * d, 0)
                wr(f"Hip_{side}", -22 * d, -20 * s * d, 0)

    # --- 3. TITA EXOESQUELETO (Apex Exoskeleton Reactor Titan) ---
    elif species_id == "tita_exoesqueleto":
        reacts = [f"Reactor_{t}_{s}" for t in ("F", "M", "B") for s in ("L", "R")]
        if clip_name == "Spawn":
            e = smoothstep(u)
            roar = pulse(u, 0.72, 0.24)
            wl("Pelvis", 0.0, 0.0, -0.34 * (1 - e))
            wr("Spine2", 20 * (1 - e) - 18 * roar, 0, 0)
            wr("Head", -18 * (1 - e) + 12 * roar, 0, 0)
            wr("Jaw", -34 * roar, 0, 0)
            for rn in reacts:
                ws(rn, 1.0 + 0.18 * roar, 1.0 + 0.18 * roar, 0.82 + 0.18 * e + 0.22 * roar)
            for side in ("L", "R"):
                wr(f"Hip_F_{side}", 20 * (1 - e), 0, 0)
                wr(f"Hip_B_{side}", -20 * (1 - e), 0, 0)
        elif clip_name == "Idle":
            b1 = math.sin(two_pi * u)
            b2 = math.sin(two_pi * 2.0 * u)
            wl("Pelvis", 0.0, 0.0, 0.028 * b1)
            wr("Spine1", 3.5 * b1, 0, 2.5 * b1)
            wr("Spine2", 4.5 * b1, 0, -3.5 * b1)
            wr("Head", -5.0 * b1, 2.0 * b2, 7.0 * math.sin(two_pi * u))
            wr("Jaw", -8.0 * (0.5 - 0.5 * math.cos(two_pi * 2.0 * u)), 0, 0)
            wr("Tail", 8.0 * b1, 0, 12.0 * b1)
            rs = 1.0 + 0.09 * (0.5 - 0.5 * math.cos(two_pi * 2.0 * u))
            for rn in reacts:
                ws(rn, rs, rs, 1.0 + 0.12 * (0.5 - 0.5 * math.cos(two_pi * 2.0 * u)))
        elif clip_name == "Walk":
            p1 = math.sin(two_pi * u)
            c1 = math.cos(two_pi * u)
            p2 = math.sin(two_pi * 2.0 * u)
            wl("Pelvis", 0.035 * p1, 0.0, 0.062 * abs(p1))
            wr("Pelvis", 5.5 * p2, 6.0 * p1, 7.0 * p1)
            wr("Spine2", -5.0 * p2, -5.0 * p1, -8.0 * p1)
            wr("Head", 4.5 * p2, 0, 6.0 * p1)
            wr("Tail", 10.0 * p2, 0, -14.0 * p1)
            for side in ("L", "R"):
                s = 1 if side == "L" else -1
                lift_f = max(0.0, s * c1)
                lift_b = max(0.0, -s * c1)
                wr(f"Hip_F_{side}", 32 * s * p1, 0, 0)
                wr(f"Knee_F_{side}", -34 * lift_f, 0, 0)
                wr(f"Ankle_F_{side}", 20 * lift_f, 0, 0)
                wr(f"Claw_F_{side}", 18 * lift_f, 0, 0)
                wr(f"Hip_B_{side}", -32 * s * p1, 0, 0)
                wr(f"Knee_B_{side}", 36 * lift_b, 0, 0)
                wr(f"Ankle_B_{side}", -22 * lift_b, 0, 0)
        elif clip_name == "Attack":
            a = env_attack(u, 0.30, 0.50, 0.94)
            snap = pulse(u, 0.50, 0.16)
            wl("Pelvis", 0.0, -0.22 * max(0, a), 0.10 * snap - 0.08 * max(0, -a))
            wr("Spine2", -18 * max(0, -a) + 22 * snap, 0, 0)
            wr("Head", -18 * snap, 0, 0)
            wr("Jaw", -46 * snap, 0, 0)
            wr("Hip_F_L", -48 * snap + 18 * max(0, -a), 0, 0)
            wr("Knee_F_L", -26 * snap, 0, 0)
            wr("Claw_F_L", -30 * snap, 0, 0)
            for rn in reacts:
                ws(rn, 1.0 + 0.22 * snap, 1.0 + 0.22 * snap, 1.0 + 0.28 * snap)
        elif clip_name == "Defend":
            g = pulse(u, 0.45, 0.44)
            wl("Pelvis", 0.0, 0.04 * g, -0.20 * g)
            wr("Spine1", 12 * g, 0, 0)
            wr("Head", 18 * g, 0, 0)
            wr("Jaw", 12 * g, 0, 0)
            for rn in reacts:
                ws(rn, 1.0 + 0.20 * g, 1.0 + 0.20 * g, 0.90 + 0.10 * (1 - g))
            for side in ("L", "R"):
                s = 1 if side == "L" else -1
                wr(f"Hip_F_{side}", -16 * g, 18 * s * g, 0)
                wr(f"Knee_F_{side}", 24 * g, 0, 0)
        elif clip_name == "CastMagic":
            ch = pulse(u, 0.52, 0.42)
            vib = math.sin(u * 12 * math.pi) * ch
            wl("Pelvis", 0.0, 0.0, 0.10 * ch)
            wr("Spine1", -14 * ch, 0, 0)
            wr("Spine2", -18 * ch + 3 * vib, 0, 0)
            wr("Head", -20 * ch, 0, 0)
            wr("Jaw", -42 * ch, 0, 0)
            for rn in reacts:
                ws(rn, 1.0 + 0.30 * ch, 1.0 + 0.30 * ch, 1.0 + 0.44 * ch)
                wr(rn, 10 * vib, 0, 0)
        elif clip_name == "Skill":
            # Reactor meltdown slam!
            wind = pulse(u, 0.24, 0.20)
            leap = pulse(u, 0.48, 0.18)
            slam = pulse(u, 0.72, 0.18)
            wl("Pelvis", 0.0, -0.14 * slam, -0.22 * wind + 0.52 * leap - 0.28 * slam)
            wr("Spine1", -24 * wind + 28 * slam, 0, 0)
            wr("Head", -22 * leap + 18 * slam, 0, 0)
            wr("Jaw", -52 * slam, 0, 0)
            for rn in reacts:
                ws(rn, 1.0 + 0.14 * slam, 1.0 + 0.14 * slam, 1.0 + 0.22 * (leap + slam))
            for side in ("L", "R"):
                wr(f"Hip_F_{side}", 36 * leap - 26 * slam, 0, 0)
                wr(f"Hip_B_{side}", -34 * leap + 24 * slam, 0, 0)
        elif clip_name == "Death":
            d = ease_in_out(min(1.0, u / 0.80))
            stagger = pulse(u, 0.22, 0.20)
            wl("Pelvis", 0.0, 0.12 * d, 0.06 * stagger - 0.48 * d)
            wr("Pelvis", 18 * d, 76 * d, 12 * d)
            wr("Spine2", 20 * d, 14 * d, 0)
            wr("Head", 24 * d, -20 * d, 0)
            wr("Jaw", -38 * d, 0, 0)
            for rn in reacts:
                ws(rn, 1.0 - 0.24 * d, 1.0 - 0.24 * d, 1.0 - 0.30 * d)
            for side in ("L", "R"):
                s = 1 if side == "L" else -1
                wr(f"Hip_F_{side}", 32 * d, 26 * s * d, 0)
                wr(f"Hip_B_{side}", -28 * d, -24 * s * d, 0)

    # --- 4. TARTARUGA MOSAICO (Hex Mosaic Armored Turtle) ---
    elif species_id == "tartaruga_mosaico":
        eyes = ("CrownEye_F", "CrownEye_L", "CrownEye_R")
        if clip_name == "Spawn":
            e = smoothstep(u)
            pop = pulse(u, 0.72, 0.24)
            wl("Pelvis", 0.0, 0.0, -0.22 * (1 - e))
            ws("ShellCore", 1.0 + 0.06 * pop, 1.0 + 0.06 * pop, 0.85 + 0.15 * e)
            wr("Jaw", -16 * pop, 0, 0)
            for en in eyes:
                es = 0.75 + 0.25 * e + 0.22 * pop
                ws(en, es, es, es)
        elif clip_name == "Idle":
            b1 = math.sin(two_pi * u)
            b2 = math.sin(two_pi * 2.0 * u)
            wl("Pelvis", 0.0, 0.0, 0.018 * b1)
            wr("ShellCore", 2.5 * b1, 2.0 * b1, 0)
            wr("Jaw", -6.0 * (0.5 - 0.5 * math.cos(two_pi * 2.0 * u)), 0, 0)
            es = 1.0 + 0.14 * (0.5 - 0.5 * math.cos(two_pi * 2.0 * u))
            for en in eyes:
                ws(en, es, es, 1.0 + 0.18 * (0.5 - 0.5 * math.cos(two_pi * u)))
        elif clip_name == "Walk":
            p1 = math.sin(two_pi * u)
            c1 = math.cos(two_pi * u)
            p2 = math.sin(two_pi * 2.0 * u)
            wl("Pelvis", 0.03 * p1, 0.0, 0.038 * abs(p1))
            wr("Pelvis", 3.5 * p2, 5.5 * p1, 6.0 * p1)
            wr("ShellCore", -2.5 * p2, -3.5 * p1, 0)
            for side in ("L", "R"):
                s = 1 if side == "L" else -1
                lift_f = max(0.0, s * c1)
                lift_b = max(0.0, -s * c1)
                wr(f"Hip_F_{side}", 24 * s * p1, -10 * s * lift_f, 0)
                wr(f"Knee_F_{side}", -20 * lift_f, 0, 0)
                wr(f"Pad_F_{side}", 16 * lift_f, 0, 0)
                wr(f"Hip_B_{side}", -24 * s * p1, -10 * s * lift_b, 0)
                wr(f"Knee_B_{side}", 20 * lift_b, 0, 0)
                wr(f"Pad_B_{side}", -16 * lift_b, 0, 0)
        elif clip_name == "Attack":
            a = env_attack(u, 0.30, 0.50, 0.94)
            snap = pulse(u, 0.50, 0.16)
            wl("Pelvis", 0.0, -0.18 * max(0, a), 0.06 * snap)
            wr("ShellCore", 14 * a, 0, 0)
            wr("Jaw", -34 * snap, 0, 0)
            for en in eyes:
                ws(en, 1.0 + 0.25 * snap, 1.0 + 0.25 * snap, 1.0 + 0.30 * snap)
            for side in ("L", "R"):
                wr(f"Hip_F_{side}", -22 * a, 0, 0)
        elif clip_name == "Defend":
            # Locks wide pads flat & hunkers hex shell tight to ground!
            g = pulse(u, 0.45, 0.44)
            wl("Pelvis", 0.0, 0.0, -0.16 * g)
            ws("ShellCore", 1.0 + 0.10 * g, 1.0 + 0.10 * g, 0.90 + 0.10 * (1 - g))
            for en in eyes:
                ws(en, 1.0 - 0.18 * g, 1.0 - 0.18 * g, 1.0 - 0.26 * g)
            for side in ("L", "R"):
                s = 1 if side == "L" else -1
                wr(f"Hip_F_{side}", 14 * g, 20 * s * g, 0)
                wr(f"Hip_B_{side}", -14 * g, -20 * s * g, 0)
        elif clip_name == "CastMagic":
            ch = pulse(u, 0.52, 0.42)
            wl("Pelvis", 0.0, 0.0, 0.06 * ch)
            wr("ShellCore", -6 * ch, 0, 0)
            wr("Jaw", -24 * ch, 0, 0)
            for en in eyes:
                ws(en, 1.0 + 0.38 * ch, 1.0 + 0.38 * ch, 1.0 + 0.46 * ch)
        elif clip_name == "Skill":
            # Imperial shell quake stomp!
            wind = pulse(u, 0.24, 0.20)
            hop = pulse(u, 0.48, 0.18)
            slam = pulse(u, 0.72, 0.18)
            wl("Pelvis", 0.0, 0.0, -0.14 * wind + 0.44 * hop - 0.18 * slam)
            ws("ShellCore", 1.0 + 0.12 * slam, 1.0 + 0.12 * slam, 1.0 + 0.14 * hop - 0.08 * wind)
            wr("Jaw", -28 * slam, 0, 0)
            for en in eyes:
                ws(en, 1.0 + 0.44 * slam, 1.0 + 0.44 * slam, 1.0 + 0.50 * slam)
            for side in ("L", "R"):
                wr(f"Hip_F_{side}", 24 * hop - 18 * slam, 0, 0)
                wr(f"Hip_B_{side}", -24 * hop + 18 * slam, 0, 0)
        elif clip_name == "Death":
            d = ease_in_out(min(1.0, u / 0.80))
            stagger = pulse(u, 0.22, 0.20)
            wl("Pelvis", 0.0, 0.06 * d, 0.04 * stagger - 0.16 * d)
            wr("Pelvis", 8 * d, 24 * d, 10 * d)
            wr("Jaw", -26 * d, 0, 0)
            for en in eyes:
                ws(en, 1.0 - 0.36 * d, 1.0 - 0.36 * d, 1.0 - 0.42 * d)
            for side in ("L", "R"):
                s = 1 if side == "L" else -1
                wr(f"Hip_F_{side}", 24 * d, 24 * s * d, 0)
                wr(f"Hip_B_{side}", -24 * d, -24 * s * d, 0)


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
        "bbox_size": [round(float(x), 3) for x in me_obj.dimensions],
    }


# ---------------------------------------------------------------------------
# QA Contact Sheet & Studio Bust Portrait Renderer
# ---------------------------------------------------------------------------
def setup_qa_scene(mesh_obj, res=320, samples=4):
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_EEVEE"
    scene.render.resolution_x = res
    scene.render.resolution_y = res
    scene.render.resolution_percentage = 100
    scene.eevee.taa_render_samples = samples
    scene.eevee.use_bloom = True
    scene.eevee.bloom_intensity = 0.03
    scene.render.image_settings.file_format = "PNG"
    scene.view_settings.view_transform = "Standard"

    world = bpy.data.worlds.new("QAWorld")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs[0].default_value = (0.045, 0.052, 0.070, 1.0)
        bg.inputs[1].default_value = 1.0

    def add_light(name, loc, rot_deg, energy, color):
        ld = bpy.data.lights.new(name, type="AREA")
        ld.energy = energy
        ld.color = color
        lo = bpy.data.objects.new(name, ld)
        lo.location = loc
        lo.rotation_euler = Euler([math.radians(a) for a in rot_deg], "XYZ")
        bpy.context.collection.objects.link(lo)

    add_light("Key",  (2.6, -2.8, 3.0), (50, 0, 42), 165, (1.0, 0.94, 0.86))
    add_light("Fill", (-2.6, -2.0, 1.8), (68, 0, -52), 95, (0.72, 0.84, 1.0))
    add_light("Rim",  (0.2, 2.8, 2.4), (-125, 0, 180), 160, (0.92, 0.88, 1.0))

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


def render_studio_portrait(species_id, arm_obj, mesh_obj, cam, mn, mx):
    os.makedirs(PORTRAITS_OUT, exist_ok=True)
    scene = bpy.context.scene
    arm_obj.animation_data.use_nla = False
    arm_obj.animation_data.action = None
    reset_all_pose({pb.name: pb for pb in arm_obj.pose.bones})
    bpy.context.scene.frame_set(0)
    bpy.context.view_layer.update()

    # Portrait framing tuned per creature silhouette (bust focus on head/eye/front dome)
    focus_map = {
        "domo_espinhoso":    (Vector((0.0, -0.22, 0.96)), Vector((0.92, -2.44, 1.38)), 42.0),
        "bruto_ciclope":     (Vector((0.0, -0.35, 1.32)), Vector((0.88, -2.28, 1.56)), 46.0),
        "tita_exoesqueleto": (Vector((0.0, -0.32, 1.24)), Vector((0.96, -2.42, 1.50)), 44.0),
        "tartaruga_mosaico": (Vector((0.0, -0.14, 0.44)), Vector((1.04, -2.42, 1.06)), 42.0),
    }
    tgt, loc, lens = focus_map[species_id]
    cam.data.lens = lens
    cam.location = loc
    cam.rotation_euler = (tgt - cam.location).normalized().to_track_quat("-Z", "Y").to_euler()

    scene.render.resolution_x = PORTRAIT_SIZE
    scene.render.resolution_y = PORTRAIT_SIZE
    scene.eevee.taa_render_samples = 8
    scene.render.film_transparent = True
    out_p = os.path.join(PORTRAITS_OUT, f"pm_{species_id}.png")
    scene.render.filepath = out_p
    bpy.ops.render.render(write_still=True)
    scene.render.film_transparent = False
    print(f"  [PORTRAIT] Saved {out_p} ({PORTRAIT_SIZE}x{PORTRAIT_SIZE})")
    return out_p


def render_species_qa_row(species_id, arm_obj, mesh_obj, do_portrait=True):
    os.makedirs(QA_TILES_DIR, exist_ok=True)
    cam, center, dist, mn, mx = setup_qa_scene(mesh_obj, res=320, samples=4)
    pb_map = {pb.name: pb for pb in arm_obj.pose.bones}
    arm_obj.animation_data.use_nla = False

    if do_portrait:
        render_studio_portrait(species_id, arm_obj, mesh_obj, cam, mn, mx)

    scene = bpy.context.scene
    scene.render.resolution_x = 320
    scene.render.resolution_y = 320
    scene.eevee.taa_render_samples = 4
    cam.data.lens = 42.0
    scene.render.film_transparent = False

    # 7 QA columns: X-Ray Skeleton + Spawn + Idle + Walk + Attack + Defend + Skill
    poses = [
        ("Skeleton", None,     0),
        ("Spawn",    "Spawn",  14),
        ("Idle",     "Idle",   22),
        ("Walk",     "Walk",   12),
        ("Attack",   "Attack", 16),
        ("Defend",   "Defend", 16),
        ("Skill",    "Skill",  38),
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
            draw_skeleton_overlay(tp, arm_obj, cam, res=320)
        tile_paths.append((label, tp))

    arm_obj.animation_data.action = None
    arm_obj.animation_data.use_nla = True
    return tile_paths


def assemble_qa_sheet(all_rows):
    cols = ["Skeleton X-Ray", "Spawn (mid)", "Idle", "Walk (mid)", "Attack (impact)", "Defend (brace)", "Skill (peak)"]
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
        draw.text((12, y0 + 82), f"pm_{sid}", fill=(245, 248, 255), font=font_lbl)
        draw.text((12, y0 + 112), f"Bones: {stats['bones']}", fill=(160, 220, 255), font=font_sub)
        draw.text((12, y0 + 132), f"Tris: {stats['tris']} ({stats['verts']}v)", fill=(160, 220, 255), font=font_sub)
        draw.text((12, y0 + 152), f"FBX: {stats['fbx_bytes'] / 1e6:.2f} MB", fill=(160, 255, 190), font=font_sub)
        max_s = max(stats["rt_seams"].values())
        draw.text((12, y0 + 172), f"Seam max: {max_s:.6f}", fill=(160, 255, 190), font=font_sub)
        draw.text((12, y0 + 192), f"Emissive: {em_mode}", fill=(255, 210, 140), font=font_sub)
        draw.text((12, y0 + 212), f"MaxW/v: {stats['max_weights']} Loose: {stats['loose_verts']}", fill=(160, 255, 190), font=font_sub)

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
        print(f"\n========== BUILDING pm_{sid} (zip {zid}, {exp_bones} bones, em={em_mode}) ==========", flush=True)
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
                cam, _, _, mn, mx = setup_qa_scene(mesh_obj, res=PORTRAIT_SIZE, samples=8)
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

        dt = time.time() - t0
        print(f"  [DONE] pm_{sid} in {dt:.1f}s guid={fbx_guid}", flush=True)
        summary.append((sid, stats))
        if tiles:
            qa_rows.append((sid, stats, em_mode, tiles))

    if qa_rows:
        assemble_qa_sheet(qa_rows)

    summary_path = os.path.join(CACHE_DIR, "m34b_rig_a_summary.json")
    with open(summary_path, "w", encoding="utf-8") as f:
        json.dump({sid: st for sid, st in summary}, f, indent=2)

    print("\n========== SUMMARY ==========", flush=True)
    for sid, st in summary:
        print(f"pm_{sid}: bones={st['bones']} tris={st['tris']} verts={st['verts']} "
              f"fbx={st['fbx_bytes']/1e6:.2f}MB seams={st['rt_seams']} nans={st['nans']} "
              f"loose={st['loose_verts']} maxW={st['max_weights']} em={st['emissive_mode']} "
              f"fbx_guid={st['fbx_guid']}", flush=True)


if __name__ == "__main__":
    main()
