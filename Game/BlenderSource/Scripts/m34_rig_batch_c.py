"""
Map 4 Rig & 8-Clip Animation Pipeline — Batch C
Species:
  1. pm_pangolim_ametista   (zip 2 GLB,  26 bones, Grounded)
  2. pm_escaravelho_colmeia (zip 6 GLB,  27 bones, Grounded)
  3. pm_lesma_catedral      (zip 20 OBJ, 23 bones, Grounded)
  4. pm_anemona_quartzo     (zip 14 GLB, 29 bones, Hovering)

Run with:
  blender --background --python Game/BlenderSource/Scripts/m34_rig_batch_c.py
Optional args after `--`:
  --only <species_id>
  --skip-qa
"""

import sys
sys.path.append('/usr/lib/python3/dist-packages')

import os
import re
import math
import json
import time
import uuid
import zlib
import struct
import hashlib
import argparse
from collections import defaultdict

import numpy as np
from PIL import Image, ImageDraw, ImageFont

import bpy
import bmesh
from mathutils import Vector, Matrix, Euler, Quaternion
from bpy_extras.object_utils import world_to_camera_view

# ---------------------------------------------------------------------------
# Paths & Constants
# ---------------------------------------------------------------------------
REPO_ROOT = "/home/antigravity/maykecorrea/PlanetExplorer"
EXTRACTED_ROOT = (
    "/home/antigravity/.gemini/jetski/brain/v1/default/"
    "jetski_remote_agents_3p_devbox/983b108c-e908-451b-a069-fa2ba65ec636/"
    "scratch/m34_monsters/extracted"
)
OUT_MODELS_DIR = os.path.join(REPO_ROOT, "Game/Assets/Resources/Models/PlanetaryMonsters")
OUT_TEXTURES_DIR = os.path.join(REPO_ROOT, "Game/Assets/Resources/Textures/PlanetaryMonsters")
REF_FBX_META = os.path.join(REPO_ROOT, "Game/Assets/Resources/Models/SpaceMonsters/sm_alien_fish.fbx.meta")
REF_TEX_ALBEDO_META = os.path.join(REPO_ROOT, "Game/Assets/Resources/Textures/SpaceMonsters/tex_sm_alien_fish_albedo.png.meta")
REF_TEX_NORMAL_META = os.path.join(REPO_ROOT, "Game/Assets/Resources/Textures/SpaceMonsters/tex_sm_alien_fish_normal.png.meta")
QA_SHEET_PATH = (
    "/home/antigravity/.gemini/jetski/brain/v1/default/"
    "jetski_remote_agents_3p_devbox/983b108c-e908-451b-a069-fa2ba65ec636/"
    "m34_rig_c_qa.png"
)
TEMP_TILE_DIR = "/home/antigravity/.gemini/jetski/brain/ddfa3102f88d1e5ebf2859a91c7632b6/scratch/qa_tiles_c"
REPORT_JSON = "/home/antigravity/.gemini/jetski/brain/ddfa3102f88d1e5ebf2859a91c7632b6/scratch/batch_c_report.json"

TARGET_TRIS = 17500
TEX_SIZE = 1024
FPS = 30

# Exact 8 clips: (name, start, end, is_loop)
CLIP_SPECS = [
    ("Spawn",     0, 45, False),
    ("Idle",      0, 90, True),
    ("Walk",      0, 48, True),
    ("Attack",    0, 32, False),
    ("Defend",    0, 36, False),
    ("CastMagic", 0, 48, False),
    ("Skill",     0, 54, False),
    ("Death",     0, 52, False),
]

# QA columns: (label, clip_name_or_xray, frame)
QA_COLS = [
    ("Skeleton X-Ray", "XRAY",      0),
    ("Idle",           "Idle",      22),
    ("Walk",           "Walk",      12),
    ("Attack",         "Attack",    14),
    ("Defend",         "Defend",    18),
    ("CastMagic",      "CastMagic", 24),
    ("Death",          "Death",     48),
]

SPECIES_LIST = [
    {"id": "pm_pangolim_ametista",   "zip": 2,  "fmt": "glb", "label": "Amethyst Pangolin (26b)"},
    {"id": "pm_escaravelho_colmeia", "zip": 6,  "fmt": "glb", "label": "Turquoise Hive Scarab (27b)"},
    {"id": "pm_lesma_catedral",      "zip": 20, "fmt": "obj", "label": "Cathedral Mist Snail (23b)"},
    {"id": "pm_anemona_quartzo",     "zip": 14, "fmt": "glb", "label": "Quartz Eye Anemone (29b)"},
]


# ---------------------------------------------------------------------------
# Utility: GUID registry & Unity .meta writers
# ---------------------------------------------------------------------------
def collect_existing_guids():
    guids = set()
    pat = re.compile(r"^guid:\s*([0-9a-f]{32})", re.M)
    assets_root = os.path.join(REPO_ROOT, "Game/Assets")
    for root, _, files in os.walk(assets_root):
        for fn in files:
            if fn.endswith(".meta"):
                try:
                    with open(os.path.join(root, fn), "r", errors="ignore") as f:
                        txt = f.read(512)
                    m = pat.search(txt)
                    if m:
                        guids.add(m.group(1).lower())
                except OSError:
                    pass
    return guids


def deterministic_guid(seed_key, used_guids, preserve_path=None):
    if preserve_path and os.path.exists(preserve_path):
        with open(preserve_path, "r", errors="ignore") as f:
            txt = f.read(512)
        m = re.search(r"^guid:\s*([0-9a-f]{32})", txt, re.M)
        if m:
            return m.group(1).lower()
    salt = 0
    while True:
        h = hashlib.sha256(f"planetdiscover:m34c:{seed_key}:{salt}".encode("utf-8")).hexdigest()[:32].lower()
        if h not in used_guids:
            used_guids.add(h)
            return h
        salt += 1


def clip_internal_id(species_id, clip_name):
    h = hashlib.sha256(f"clip:{species_id}:{clip_name}".encode("utf-8")).digest()
    val = int.from_bytes(h[:8], "little", signed=True)
    if val == 0:
        val = 1
    return val


def write_texture_meta(png_path, map_kind, used_guids):
    """map_kind in {'albedo', 'normal', 'roughness', 'emissive'}"""
    meta_path = png_path + ".meta"
    tpl_path = REF_TEX_NORMAL_META if map_kind == "normal" else REF_TEX_ALBEDO_META
    with open(tpl_path, "r", encoding="utf-8") as f:
        txt = f.read()

    guid = deterministic_guid(os.path.basename(png_path), used_guids, preserve_path=meta_path)
    txt = re.sub(r"^guid:\s*[0-9a-fA-F]{32}", f"guid: {guid}", txt, count=1, flags=re.M)

    if map_kind == "normal":
        srgb, tex_type = 0, 1
    elif map_kind == "roughness":
        srgb, tex_type = 0, 0
    else:  # albedo, emissive
        srgb, tex_type = 1, 0

    txt = re.sub(r"(\bsRGBTexture:\s*)\d+", rf"\g<1>{srgb}", txt)
    txt = re.sub(r"(\btextureType:\s*)\d+", rf"\g<1>{tex_type}", txt)
    txt = re.sub(r"(\bconvertToNormalMap:\s*)\d+", r"\g<1>0", txt)
    txt = re.sub(r"(\blinearTexture:\s*)\d+", r"\g<1>0", txt)

    with open(meta_path, "w", encoding="utf-8", newline="\n") as f:
        f.write(txt)
    return guid


def build_clip_yaml_block(name, take_name, internal_id, first_frame, last_frame, is_loop):
    wrap_mode = 2 if is_loop else 1
    loop_time = 1 if is_loop else 0
    return (
        f"    - serializedVersion: 16\n"
        f"      name: {name}\n"
        f"      takeName: {take_name}\n"
        f"      internalID: {internal_id}\n"
        f"      firstFrame: {first_frame}\n"
        f"      lastFrame: {last_frame}\n"
        f"      wrapMode: {wrap_mode}\n"
        f"      orientationOffsetY: 0\n"
        f"      level: 0\n"
        f"      cycleOffset: 0\n"
        f"      loop: 0\n"
        f"      hasAdditiveReferencePose: 0\n"
        f"      loopTime: {loop_time}\n"
        f"      loopBlend: 0\n"
        f"      loopBlendOrientation: 0\n"
        f"      loopBlendPositionY: 0\n"
        f"      loopBlendPositionXZ: 0\n"
        f"      keepOriginalOrientation: 0\n"
        f"      keepOriginalPositionY: 1\n"
        f"      keepOriginalPositionXZ: 0\n"
        f"      heightFromFeet: 0\n"
        f"      mirror: 0\n"
        f"      bodyMask: 01000000010000000100000001000000010000000100000001000000010000000100000001000000010000000100000001000000\n"
        f"      curves: []\n"
        f"      events: []\n"
        f"      transformMask: []\n"
        f"      maskType: 3\n"
        f"      maskSource: {{instanceID: 0}}\n"
        f"      additiveReferencePoseFrame: 0\n"
    )


def write_fbx_meta(fbx_path, species_id, verified_takes, used_guids):
    meta_path = fbx_path + ".meta"
    with open(REF_FBX_META, "r", encoding="utf-8") as f:
        txt = f.read()

    guid = deterministic_guid(os.path.basename(fbx_path), used_guids, preserve_path=meta_path)
    txt = re.sub(r"^guid:\s*[0-9a-fA-F]{32}", f"guid: {guid}", txt, count=1, flags=re.M)

    # Ensure Generic rig & animation import
    txt = re.sub(r"(\blegacyGenerateAnimations:\s*)\d+", r"\g<1>4", txt)
    txt = re.sub(r"(\bimportAnimation:\s*)\d+", r"\g<1>1", txt)
    txt = re.sub(r"(\banimationType:\s*)\d+", r"\g<1>2", txt)
    txt = re.sub(r"(\bmaxBonesPerVertex:\s*)\d+", r"\g<1>4", txt)

    # Build clipAnimations block
    seen_ids = set()
    blocks = []
    for name, f0, f1, is_loop in CLIP_SPECS:
        take_name = verified_takes[name]
        iid = clip_internal_id(species_id, name)
        while iid in seen_ids:
            iid += 1
        seen_ids.add(iid)
        blocks.append(build_clip_yaml_block(name, take_name, iid, f0, f1, is_loop))
    new_clips_section = "    clipAnimations:\n" + "".join(blocks) + "    isReadable: 0\n"

    pattern = re.compile(r"    clipAnimations:\n.*?    isReadable: \d+\n", re.S)
    assert pattern.search(txt), "Could not locate clipAnimations block in template .fbx.meta"
    txt = pattern.sub(new_clips_section, txt, count=1)

    with open(meta_path, "w", encoding="utf-8", newline="\n") as f:
        f.write(txt)
    return guid


# ---------------------------------------------------------------------------
# Scene & Mesh helpers
# ---------------------------------------------------------------------------
def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.scene.render.fps = FPS
    bpy.context.scene.render.fps_base = 1.0


def import_raw_model(spec):
    clear_scene()
    src_dir = os.path.join(EXTRACTED_ROOT, str(spec["zip"]))
    if spec["fmt"] == "obj":
        obj_path = os.path.join(src_dir, "base.obj")
        bpy.ops.wm.obj_import(filepath=obj_path)
    else:
        glb_path = os.path.join(src_dir, "base_basic_pbr.glb")
        bpy.ops.import_scene.gltf(filepath=glb_path)

    meshes = [o for o in bpy.context.scene.objects if o.type == 'MESH']
    assert len(meshes) >= 1, f"No mesh found for {spec['id']}"
    if len(meshes) > 1:
        bpy.ops.object.select_all(action='DESELECT')
        for m in meshes:
            m.select_set(True)
        bpy.context.view_layer.objects.active = meshes[0]
        bpy.ops.object.join()
    mesh_obj = [o for o in bpy.context.scene.objects if o.type == 'MESH'][0]

    # Remove any leftover empties/cameras/lights
    for o in list(bpy.context.scene.objects):
        if o != mesh_obj:
            bpy.data.objects.remove(o, do_unlink=True)

    bpy.ops.object.select_all(action='DESELECT')
    mesh_obj.select_set(True)
    bpy.context.view_layer.objects.active = mesh_obj
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

    mesh_obj.name = f"{spec['id']}_Mesh"
    mesh_obj.data.name = f"{spec['id']}_MeshData"
    return mesh_obj, src_dir


def img_to_np(bl_img):
    """Blender Image (bottom-left origin) -> uint8 numpy HxWx4 (top-left origin for PIL)."""
    w, h = bl_img.size[0], bl_img.size[1]
    buf = np.empty(w * h * 4, dtype=np.float32)
    bl_img.pixels.foreach_get(buf)
    arr = buf.reshape((h, w, 4))
    arr = np.flipud(arr)
    arr = np.clip(arr * 255.0 + 0.5, 0, 255).astype(np.uint8)
    return arr


def resize_rgb(arr, size=TEX_SIZE):
    if arr.ndim == 2:
        im = Image.fromarray(arr, mode="L").convert("RGB")
    elif arr.shape[2] == 4:
        im = Image.fromarray(arr[:, :, :3], mode="RGB")
    else:
        im = Image.fromarray(arr, mode="RGB")
    if im.size != (size, size):
        im = im.resize((size, size), Image.Resampling.LANCZOS)
    return im


def box_blur_2d(a, radius=2):
    """Fast separable box blur using numpy cumsum on float32 HxW."""
    out = a.astype(np.float32)
    for _ in range(2):
        # horizontal
        k = 2 * radius + 1
        p = np.pad(out, ((0, 0), (radius, radius)), mode="edge")
        cs = np.cumsum(p, axis=1, dtype=np.float32)
        cs = np.pad(cs, ((0, 0), (1, 0)), mode="constant", constant_values=0.0)
        out = (cs[:, k:] - cs[:, :-k]) / k
        # vertical
        p = np.pad(out, ((radius, radius), (0, 0)), mode="edge")
        cs = np.cumsum(p, axis=0, dtype=np.float32)
        cs = np.pad(cs, ((1, 0), (0, 0)), mode="constant", constant_values=0.0)
        out = (cs[k:, :] - cs[:-k, :]) / k
    return out


def synthesize_emissive(species_id, albedo_pil):
    """Create a rich, selective sRGB glow mask (mostly black!)."""
    rgb = np.asarray(albedo_pil, dtype=np.float32) / 255.0
    r, g, b = rgb[:, :, 0], rgb[:, :, 1], rgb[:, :, 2]
    mx = np.maximum(np.maximum(r, g), b)
    mn = np.minimum(np.minimum(r, g), b)
    sat = np.where(mx > 1e-4, (mx - mn) / (mx + 1e-4), 0.0)
    lum = 0.299 * r + 0.587 * g + 0.114 * b

    em = np.zeros_like(rgb)

    if species_id == "pm_pangolim_ametista":
        # Highlight amethyst purple scale edges & bright crystal facets / eyes
        purple = np.clip((b - g * 0.94) * 7.5, 0, 1) * np.clip((r - g * 0.92) * 5.8, 0, 1)
        purple *= np.clip((sat - 0.08) * 5.0, 0, 1)
        # Edge energy on luminance for glowing scale rims
        gx = np.abs(np.roll(lum, -1, axis=1) - np.roll(lum, 1, axis=1))
        gy = np.abs(np.roll(lum, -1, axis=0) - np.roll(lum, 1, axis=0))
        edges = np.clip(np.sqrt(gx * gx + gy * gy) * 7.5, 0, 1)
        mask = np.clip(purple * (0.65 + 1.15 * edges) + np.clip(purple - 0.40, 0, 1) * 1.6, 0, 1)
        # Subtle cyan-blue eye glint
        blue_eye = np.clip((b - r * 1.18) * 6.0, 0, 1) * np.clip((g - r * 0.95) * 4.0, 0, 1) * np.clip((sat - 0.22) * 4.0, 0, 1)
        glow = box_blur_2d(mask, radius=3) * 0.65 + mask * 0.95
        glow = np.clip((glow - 0.09) * 1.40, 0, 1)
        em[:, :, 0] = glow * 0.72 + blue_eye * 0.20
        em[:, :, 1] = glow * 0.24 + blue_eye * 0.85
        em[:, :, 2] = glow * 1.00 + blue_eye * 1.00

    elif species_id == "pm_escaravelho_colmeia":
        # Glowing turquoise honeycomb cells & compound eyes!
        teal = np.clip((g - r * 1.12) * 5.8, 0, 1) * np.clip((b - r * 1.05) * 5.5, 0, 1)
        teal *= np.clip((sat - 0.15) * 4.2, 0, 1) * np.clip((mx - 0.15) * 2.5, 0, 1)
        glow = box_blur_2d(teal, radius=4) * 0.65 + teal * 1.15
        glow = np.clip((glow - 0.08) * 1.35, 0, 1)
        em[:, :, 0] = glow * 0.08
        em[:, :, 1] = glow * 0.98
        em[:, :, 2] = glow * 0.86

    elif species_id == "pm_lesma_catedral":
        # Warm glowing coral chimney vents & peach stalk tips (mostly dark rock/foot)
        coral = np.clip((r - b * 1.22) * 5.2, 0, 1) * np.clip((r - g * 1.03) * 4.5, 0, 1)
        coral *= np.clip((sat - 0.20) * 4.2, 0, 1) * np.clip((lum - 0.28) * 2.4, 0, 1)
        # Inner hot orange vent cores
        hot = np.clip((r - b * 1.45) * 5.0, 0, 1) * np.clip((g - b * 1.15) * 4.0, 0, 1) * np.clip((r - 0.55) * 3.0, 0, 1)
        core = np.clip(coral * 0.72 + hot * 1.35, 0, 1)
        glow = box_blur_2d(core, radius=4) * 0.55 + core * 0.95
        glow = np.clip((glow - 0.12) * 1.28, 0, 1)
        em[:, :, 0] = glow * 1.00
        em[:, :, 1] = glow * 0.52 + hot * 0.30
        em[:, :, 2] = glow * 0.34 + hot * 0.08

    elif species_id == "pm_anemona_quartzo":
        # Rose-coral cilia tips + warm golden-amber staring crown eye iris
        coral = np.clip((r - g * 1.32) * 6.0, 0, 1) * np.clip((r - b * 1.15) * 4.5, 0, 1)
        coral *= np.clip((sat - 0.34) * 4.5, 0, 1) * np.clip((r - 0.54) * 3.0, 0, 1)
        # Golden quartz iris ring
        amber = np.clip((r - b * 1.38) * 5.0, 0, 1) * np.clip((g - b * 1.16) * 4.8, 0, 1)
        amber *= np.clip((sat - 0.28) * 3.5, 0, 1) * np.clip((lum - 0.22) * 2.2, 0, 1)
        c_glow = np.clip((box_blur_2d(coral, radius=2) * 0.40 + coral * 0.85 - 0.14) * 1.15, 0, 1) * 0.82
        a_glow = np.clip((box_blur_2d(amber, radius=4) * 0.60 + amber * 1.15 - 0.08) * 1.45, 0, 1)
        em[:, :, 0] = np.clip(c_glow * 1.00 + a_glow * 1.00, 0, 1)
        em[:, :, 1] = np.clip(c_glow * 0.26 + a_glow * 0.72, 0, 1)
        em[:, :, 2] = np.clip(c_glow * 0.45 + a_glow * 0.18, 0, 1)

    em_u8 = np.clip(em * 255.0 + 0.5, 0, 255).astype(np.uint8)
    # Report lit fraction
    lit_pct = float((em.max(axis=2) > 0.05).mean() * 100.0)
    return Image.fromarray(em_u8, mode="RGB"), lit_pct


def extract_and_save_textures(spec, src_dir):
    sid = spec["id"]
    os.makedirs(OUT_TEXTURES_DIR, exist_ok=True)
    paths = {
        "albedo":    os.path.join(OUT_TEXTURES_DIR, f"tex_{sid}_albedo.png"),
        "normal":    os.path.join(OUT_TEXTURES_DIR, f"tex_{sid}_normal.png"),
        "roughness": os.path.join(OUT_TEXTURES_DIR, f"tex_{sid}_roughness.png"),
        "emissive":  os.path.join(OUT_TEXTURES_DIR, f"tex_{sid}_emissive.png"),
    }

    if spec["fmt"] == "obj":
        albedo_im = Image.open(os.path.join(src_dir, "texture_diffuse.png")).convert("RGB")
        normal_im = Image.open(os.path.join(src_dir, "texture_normal.png")).convert("RGB")
        rough_im  = Image.open(os.path.join(src_dir, "texture_roughness.png")).convert("L").convert("RGB")
        albedo_im = albedo_im.resize((TEX_SIZE, TEX_SIZE), Image.Resampling.LANCZOS)
        normal_im = normal_im.resize((TEX_SIZE, TEX_SIZE), Image.Resampling.LANCZOS)
        rough_im  = rough_im.resize((TEX_SIZE, TEX_SIZE), Image.Resampling.LANCZOS)
    else:
        img_diff = img_norm = img_mr = None
        for im in bpy.data.images:
            nm = im.name.lower()
            if "diffuse" in nm or "albedo" in nm or "base" in nm:
                img_diff = im
            elif "normal" in nm:
                img_norm = im
            elif "rough" in nm or "metal" in nm:
                img_mr = im
        # Fallback by material node connections if needed
        if img_diff is None:
            for m in bpy.data.materials:
                if m.use_nodes:
                    for n in m.node_tree.nodes:
                        if n.type == 'TEX_IMAGE' and n.image:
                            outs = [l.to_socket.name for o in n.outputs for l in o.links]
                            if "Base Color" in outs:
                                img_diff = n.image
        assert img_diff is not None, f"No diffuse texture found for {sid}"
        albedo_im = resize_rgb(img_to_np(img_diff))
        if img_norm is not None:
            normal_im = resize_rgb(img_to_np(img_norm))
        else:
            normal_im = Image.fromarray(np.full((TEX_SIZE, TEX_SIZE, 3), [128, 128, 255], dtype=np.uint8), "RGB")
        if img_mr is not None:
            mr_np = img_to_np(img_mr)
            # glTF metallicRoughness: G channel = roughness
            rough_im = resize_rgb(mr_np[:, :, 1])
        else:
            rough_im = Image.fromarray(np.full((TEX_SIZE, TEX_SIZE, 3), 160, dtype=np.uint8), "RGB")

    emissive_im, lit_pct = synthesize_emissive(sid, albedo_im)

    albedo_im.save(paths["albedo"], format="PNG", optimize=True)
    normal_im.save(paths["normal"], format="PNG", optimize=True)
    rough_im.save(paths["roughness"], format="PNG", optimize=True)
    emissive_im.save(paths["emissive"], format="PNG", optimize=True)

    print(f"  [TEX] {sid}: saved 4 maps @ {TEX_SIZE}px (emissive lit={lit_pct:.1f}%)")
    return paths, lit_pct


def rebuild_pbr_material(mesh_obj, spec, tex_paths):
    sid = spec["id"]
    mat_name = f"mat_{sid}"
    mesh_obj.data.materials.clear()
    for m in list(bpy.data.materials):
        if m.users == 0 or m.name == mat_name:
            bpy.data.materials.remove(m, do_unlink=True)
    mat = bpy.data.materials.new(name=mat_name)
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()

    out = nt.nodes.new("ShaderNodeOutputMaterial")
    out.location = (600, 0)
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.location = (220, 0)
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])

    # Albedo
    t_alb = nt.nodes.new("ShaderNodeTexImage")
    t_alb.image = bpy.data.images.load(tex_paths["albedo"], check_existing=False)
    t_alb.image.colorspace_settings.name = "sRGB"
    t_alb.location = (-320, 260)
    nt.links.new(t_alb.outputs["Color"], bsdf.inputs["Base Color"])

    # Roughness
    t_rgh = nt.nodes.new("ShaderNodeTexImage")
    t_rgh.image = bpy.data.images.load(tex_paths["roughness"], check_existing=False)
    t_rgh.image.colorspace_settings.name = "Non-Color"
    t_rgh.location = (-320, 0)
    nt.links.new(t_rgh.outputs["Color"], bsdf.inputs["Roughness"])

    # Normal
    t_nrm = nt.nodes.new("ShaderNodeTexImage")
    t_nrm.image = bpy.data.images.load(tex_paths["normal"], check_existing=False)
    t_nrm.image.colorspace_settings.name = "Non-Color"
    t_nrm.location = (-480, -280)
    nmap = nt.nodes.new("ShaderNodeNormalMap")
    nmap.location = (-140, -280)
    nmap.inputs["Strength"].default_value = 0.9
    nt.links.new(t_nrm.outputs["Color"], nmap.inputs["Color"])
    nt.links.new(nmap.outputs["Normal"], bsdf.inputs["Normal"])

    # Emissive
    t_em = nt.nodes.new("ShaderNodeTexImage")
    t_em.image = bpy.data.images.load(tex_paths["emissive"], check_existing=False)
    t_em.image.colorspace_settings.name = "sRGB"
    t_em.location = (-320, -540)
    nt.links.new(t_em.outputs["Color"], bsdf.inputs["Emission Color"])
    bsdf.inputs["Emission Strength"].default_value = 1.65

    # Slight sheen/specular polish (Blender 4.0 socket names)
    if "Specular IOR Level" in bsdf.inputs:
        bsdf.inputs["Specular IOR Level"].default_value = 0.5
    if "Metallic" in bsdf.inputs:
        bsdf.inputs["Metallic"].default_value = 0.08 if sid != "pm_escaravelho_colmeia" else 0.25

    mesh_obj.data.materials.clear()
    mesh_obj.data.materials.append(mat)
    return mat


def decimate_mesh(mesh_obj, target_tris=TARGET_TRIS):
    from collections import deque

    bpy.ops.object.select_all(action='DESELECT')
    mesh_obj.select_set(True)
    bpy.context.view_layer.objects.active = mesh_obj

    # WELD FIRST: merge duplicate split vertices before decimation so mesh stays manifold
    bm_pre = bmesh.new()
    bm_pre.from_mesh(mesh_obj.data)
    bm_pre.verts.ensure_lookup_table()
    bmesh.ops.remove_doubles(bm_pre, verts=bm_pre.verts, dist=1e-4)
    loose_pre = [v for v in bm_pre.verts if len(v.link_faces) == 0]
    if loose_pre:
        bmesh.ops.delete(bm_pre, geom=loose_pre, context='VERTS')
    bm_pre.faces.ensure_lookup_table()
    bmesh.ops.recalc_face_normals(bm_pre, faces=bm_pre.faces)
    bm_pre.to_mesh(mesh_obj.data)
    bm_pre.free()
    mesh_obj.data.update()

    raw_tris = sum(max(0, len(p.vertices) - 2) for p in mesh_obj.data.polygons)
    ratio = min(1.0, max(0.015, float(target_tris) / max(1, raw_tris)))

    mod = mesh_obj.modifiers.new("DecimateCollapse", type='DECIMATE')
    mod.decimate_type = 'COLLAPSE'
    mod.ratio = ratio
    mod.use_collapse_triangulate = True
    bpy.ops.object.modifier_apply(modifier=mod.name)

    # Clean degenerate/confetti/loose geometry via bmesh
    bm = bmesh.new()
    bm.from_mesh(mesh_obj.data)
    bm.faces.ensure_lookup_table()
    bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 3])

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
        bmesh.ops.delete(bm, geom=confetti, context='FACES')

    loose_e = [e for e in bm.edges if not e.link_faces]
    if loose_e:
        bmesh.ops.delete(bm, geom=loose_e, context='EDGES')
    loose_v = [v for v in bm.verts if not v.link_faces]
    if loose_v:
        bmesh.ops.delete(bm, geom=loose_v, context='VERTS')
    bm.faces.ensure_lookup_table()
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.normal_update()
    bm.to_mesh(mesh_obj.data)
    bm.free()
    mesh_obj.data.update()

    # Check & fix NaNs
    nv = len(mesh_obj.data.vertices)
    coords = np.empty(nv * 3, dtype=np.float32)
    mesh_obj.data.vertices.foreach_get('co', coords)
    assert np.isfinite(coords).all(), f"NaN/Inf vertices in {mesh_obj.name}"
    coords = coords.reshape(-1, 3)

    # Ground Z min cleanly at Z=0
    z_min = float(coords[:, 2].min())
    if abs(z_min) > 1e-4:
        coords[:, 2] -= z_min
        mesh_obj.data.vertices.foreach_set('co', coords.ravel())
        mesh_obj.data.update()

    # Verify UVs preserved
    assert len(mesh_obj.data.uv_layers) >= 1, f"UVs lost on {mesh_obj.name}"
    mesh_obj.data.uv_layers.active.name = "UVMap"

    # Smooth shading
    mesh_obj.data.polygons.foreach_set("use_smooth", [True] * len(mesh_obj.data.polygons))
    mesh_obj.data.update()

    final_tris = len(mesh_obj.data.polygons)
    print(f"  [DEC] {mesh_obj.name}: {raw_tris:,} -> {final_tris:,} tris, {nv:,} verts (confetti_f={len(confetti)}), UVs OK")
    return final_tris, coords


# ---------------------------------------------------------------------------
# Skeleton Specs (Exact anatomy from batch_c_anatomy.json + live mesh refine)
# ---------------------------------------------------------------------------
def build_pangolim_bones(verts):
    """26 bones: Root, Pelvis, Spine1-4, Neck, Head, Tail1-4, ShoulderL/R, 4x DiggingLeg (Hip/Knee/Claw)"""
    def find_paw(sx, y_lo, y_hi):
        m = (verts[:, 2] < 0.14) & (verts[:, 0] * sx > 0.08) & (verts[:, 1] > y_lo) & (verts[:, 1] < y_hi)
        pts = verts[m]
        if len(pts) < 5:
            return Vector((sx * 0.20, 0.5 * (y_lo + y_hi), 0.05))
        return Vector(pts.mean(axis=0).tolist())

    def find_knee(sx, y_lo, y_hi):
        m = (verts[:, 2] > 0.13) & (verts[:, 2] < 0.27) & (verts[:, 0] * sx > 0.11) & (verts[:, 1] > y_lo) & (verts[:, 1] < y_hi)
        pts = verts[m]
        if len(pts) < 5:
            return Vector((sx * 0.21, 0.5 * (y_lo + y_hi), 0.19))
        return Vector(pts.mean(axis=0).tolist())

    lf_paw = find_paw( 1, -0.66, -0.34)
    rf_paw = find_paw(-1, -0.66, -0.34)
    lb_paw = find_paw( 1, -0.10,  0.26)
    rb_paw = find_paw(-1, -0.10,  0.26)
    lf_kn  = find_knee( 1, -0.60, -0.25)
    rf_kn  = find_knee(-1, -0.60, -0.25)
    lb_kn  = find_knee( 1, -0.10,  0.26)
    rb_kn  = find_knee(-1, -0.10,  0.26)

    # Slightly ground claw heads and tips
    def leg_chain(prefix, sx, paw, kn, hip_y, parent):
        hip = Vector((sx * 0.17, hip_y, 0.34))
        kn_p = Vector((kn.x, kn.y, 0.19))
        claw_h = Vector((paw.x, paw.y, 0.07))
        claw_t = Vector((paw.x, paw.y - 0.10, 0.02))
        return [
            (f"Hip_{prefix}",  hip,    kn_p,   parent,             "leg_" + prefix),
            (f"Knee_{prefix}", kn_p,   claw_h, f"Hip_{prefix}",    "leg_" + prefix),
            (f"Claw_{prefix}", claw_h, claw_t, f"Knee_{prefix}",   "leg_" + prefix),
        ]

    bones = [
        ("Root",       Vector((0, 0.0, 0.0)),     Vector((0, 0.20, 0.0)),    None,      "root"),
        ("Pelvis",     Vector((0, 0.10, 0.36)),   Vector((0, -0.02, 0.42)),  "Root",    "spine"),
        ("Spine1",     Vector((0, -0.02, 0.42)),  Vector((0, -0.18, 0.48)),  "Pelvis",  "spine"),
        ("Spine2",     Vector((0, -0.18, 0.48)),  Vector((0, -0.35, 0.49)),  "Spine1",  "spine"),
        ("Spine3",     Vector((0, -0.35, 0.49)),  Vector((0, -0.52, 0.46)),  "Spine2",  "spine"),
        ("Spine4",     Vector((0, -0.52, 0.46)),  Vector((0, -0.66, 0.42)),  "Spine3",  "spine"),
        ("Neck",       Vector((0, -0.66, 0.42)),  Vector((0, -0.78, 0.40)),  "Spine4",  "neck"),
        ("Head",       Vector((0, -0.78, 0.40)),  Vector((0, -0.95, 0.34)),  "Neck",    "head"),
        ("Tail1",      Vector((0, 0.10, 0.36)),   Vector((0, 0.31, 0.32)),   "Pelvis",  "tail"),
        ("Tail2",      Vector((0, 0.31, 0.32)),   Vector((0, 0.52, 0.24)),   "Tail1",   "tail"),
        ("Tail3",      Vector((0, 0.52, 0.24)),   Vector((0, 0.73, 0.16)),   "Tail2",   "tail"),
        ("Tail4",      Vector((0, 0.73, 0.16)),   Vector((0, 0.94, 0.08)),   "Tail3",   "tail"),
        ("Shoulder_L", Vector((0.06, -0.44, 0.43)), Vector((0.17, -0.39, 0.34)), "Spine3", "spine"),
        ("Shoulder_R", Vector((-0.06, -0.44, 0.43)), Vector((-0.17, -0.39, 0.34)), "Spine3", "spine"),
    ]
    bones += leg_chain("LF",  1, lf_paw, lf_kn, -0.39, "Shoulder_L")
    bones += leg_chain("RF", -1, rf_paw, rf_kn, -0.39, "Shoulder_R")
    bones += leg_chain("LB",  1, lb_paw, lb_kn,  0.09, "Pelvis")
    bones += leg_chain("RB", -1, rb_paw, rb_kn,  0.09, "Pelvis")
    assert len(bones) == 26
    return bones


def build_escaravelho_bones(verts):
    """27 bones: Root, Thorax, Abdomen, Neck, Head, Horn1-2, ElytraL/R, 6x TripodInsectLeg (Coxa/Femur/Tibia)"""
    front = verts[verts[:, 1] < -0.45]
    horn_tip = Vector(front[np.argmax(front[:, 2])].tolist())

    def find_foot(sx, y_lo, y_hi):
        m = (verts[:, 2] < 0.13) & (verts[:, 0] * sx > 0.25) & (verts[:, 1] > y_lo) & (verts[:, 1] < y_hi)
        pts = verts[m]
        if len(pts) < 4:
            return Vector((sx * 0.5, 0.5 * (y_lo + y_hi), 0.05))
        return Vector(pts.mean(axis=0).tolist())

    def find_knee(sx, y_center):
        m = (verts[:, 2] > 0.22) & (verts[:, 2] < 0.38) & (verts[:, 0] * sx > 0.26) & (np.abs(verts[:, 1] - y_center) < 0.22)
        pts = verts[m]
        if len(pts) < 4:
            return Vector((sx * 0.44, y_center, 0.30))
        return Vector(pts.mean(axis=0).tolist())

    def leg_chain(prefix, coxa_p, sx, y_lo, y_hi, tip_off, parent):
        foot = find_foot(sx, y_lo, y_hi)
        knee = find_knee(sx, foot.y)
        knee = Vector((knee.x, knee.y, max(0.24, min(0.35, knee.z))))
        tibia_h = Vector((knee.x * 0.72 + foot.x * 0.28, knee.y * 0.55 + foot.y * 0.45, 0.18))
        tip = Vector((foot.x + tip_off[0], foot.y + tip_off[1], 0.02))
        return [
            (f"Coxa_{prefix}",  coxa_p,  knee,    parent,             f"leg_{prefix}"),
            (f"Femur_{prefix}", knee,    tibia_h, f"Coxa_{prefix}",   f"leg_{prefix}"),
            (f"Tibia_{prefix}", tibia_h, tip,     f"Femur_{prefix}",  f"leg_{prefix}"),
        ]

    bones = [
        ("Root",     Vector((0, 0.0, 0.0)),      Vector((0, 0.20, 0.0)),    None,      "root"),
        ("Thorax",   Vector((0, -0.05, 0.56)),   Vector((0, -0.34, 0.62)),  "Root",    "thorax"),
        ("Abdomen",  Vector((0, -0.02, 0.56)),   Vector((0, 0.58, 0.60)),   "Thorax",  "abdomen"),
        ("Neck",     Vector((0, -0.34, 0.62)),   Vector((0, -0.52, 0.55)),  "Thorax",  "neck"),
        ("Head",     Vector((0, -0.52, 0.55)),   Vector((0, -0.68, 0.53)),  "Neck",    "head"),
        ("Horn1",    Vector((0, -0.66, 0.56)),   Vector((0, -0.82, 0.92)),  "Head",    "horn"),
        ("Horn2",    Vector((0, -0.82, 0.92)),   horn_tip,                  "Horn1",   "horn"),
        ("Elytra_L", Vector((0.06, -0.02, 0.72)), Vector((0.32, 0.58, 0.76)), "Abdomen", "elytra_L"),
        ("Elytra_R", Vector((-0.06, -0.02, 0.72)), Vector((-0.32, 0.58, 0.76)), "Abdomen", "elytra_R"),
    ]
    bones += leg_chain("LF", Vector(( 0.25, -0.25, 0.42)),  1, -0.72, -0.38, ( 0.02, -0.08), "Thorax")
    bones += leg_chain("RF", Vector((-0.25, -0.25, 0.42)), -1, -0.72, -0.38, (-0.02, -0.08), "Thorax")
    bones += leg_chain("LM", Vector(( 0.28,  0.08, 0.44)),  1,  0.02,  0.26, ( 0.11,  0.00), "Abdomen")
    bones += leg_chain("RM", Vector((-0.28,  0.08, 0.44)), -1,  0.02,  0.26, (-0.11,  0.00), "Abdomen")
    bones += leg_chain("LB", Vector(( 0.27,  0.38, 0.43)),  1,  0.56,  0.96, ( 0.05,  0.09), "Abdomen")
    bones += leg_chain("RB", Vector((-0.27,  0.38, 0.43)), -1,  0.56,  0.96, (-0.05,  0.09), "Abdomen")
    assert len(bones) == 27
    return bones


def build_lesma_bones(verts):
    """23 bones: Root, Foot1-4, Mantle, ShellBase, ShellMid, ShellSpire, ChimneyC/L/R, Neck, Head, 4x Stalk(Base/Tip)"""
    # Dynamically detect the 3 upper chimneys cleanly at z > 1.16
    def find_stalk(z_lo, z_hi, sx):
        m = (verts[:, 1] < -0.56) & (verts[:, 2] >= z_lo) & (verts[:, 2] <= z_hi) & (verts[:, 0] * sx > 0.03)
        pts = verts[m]
        if len(pts) < 6:
            return Vector((sx * 0.16, -0.58, 0.5*(z_lo+z_hi))), Vector((sx * 0.24, -0.92, 0.5*(z_lo+z_hi)+0.1))
        tip = pts[pts[:, 1] < np.percentile(pts[:, 1], 10)].mean(axis=0)
        base = pts[pts[:, 1] > np.percentile(pts[:, 1], 85)].mean(axis=0)
        return Vector(base.tolist()), Vector(tip.tolist())

    el_b, el_t = find_stalk(0.49, 0.85,  1)
    er_b, er_t = find_stalk(0.49, 0.85, -1)
    fl_b, fl_t = find_stalk(0.18, 0.45,  1)
    fr_b, fr_t = find_stalk(0.18, 0.45, -1)

    el_m = el_b.lerp(el_t, 0.52)
    er_m = er_b.lerp(er_t, 0.52)
    fl_m = fl_b.lerp(fl_t, 0.52)
    fr_m = fr_b.lerp(fr_t, 0.52)

    # Detect tallest central chimney, left (+X), right (-X), and rear/spire peak
    hi = verts[verts[:, 2] > 1.14]
    def peak_in(cond, fallback):
        pts = hi[cond(hi)]
        if len(pts) < 8:
            return Vector(fallback)
        top = pts[pts[:, 2] > np.percentile(pts[:, 2], 90)]
        return Vector(top.mean(axis=0).tolist())

    ch_c_top = peak_in(lambda p: (np.abs(p[:, 0]) < 0.16) & (p[:, 1] > 0.08) & (p[:, 1] < 0.40), (0.02, 0.22, 1.52))
    ch_l_top = peak_in(lambda p: (p[:, 0] > 0.14), (0.28, 0.26, 1.44))
    ch_r_top = peak_in(lambda p: (p[:, 0] < -0.10), (-0.22, 0.04, 1.38))
    ch_b_top = peak_in(lambda p: (p[:, 1] > 0.35), (0.08, 0.44, 1.42))

    bones = [
        ("Root",           Vector((0, 0.0, 0.0)),     Vector((0, 0.20, 0.0)),    None,             "root"),
        ("Foot1",          Vector((0, -0.58, 0.14)),  Vector((0, -0.22, 0.14)),  "Root",           "foot"),
        ("Foot2",          Vector((0, -0.22, 0.14)),  Vector((0, 0.14, 0.14)),   "Foot1",          "foot"),
        ("Foot3",          Vector((0, 0.14, 0.14)),   Vector((0, 0.50, 0.14)),   "Foot2",          "foot"),
        ("Foot4",          Vector((0, 0.50, 0.14)),   Vector((0, 0.88, 0.12)),   "Foot3",          "foot"),
        ("Mantle",         Vector((0, 0.08, 0.28)),   Vector((0, 0.14, 0.54)),   "Foot2",          "shell"),
        ("ShellBase",      Vector((0, 0.14, 0.54)),   Vector((0, 0.16, 0.84)),   "Mantle",         "shell"),
        ("ShellMid",       Vector((0, 0.16, 0.84)),   Vector((0, 0.18, 1.12)),   "ShellBase",      "shell"),
        ("ShellSpire",     Vector((0.04, 0.32, 1.02)), ch_b_top,                 "ShellMid",       "chimney"),
        ("ChimneyC",       Vector((0.02, 0.20, 1.12)), ch_c_top,                 "ShellMid",       "chimney"),
        ("ChimneyL",       Vector((0.14, 0.18, 1.06)), ch_l_top,                 "ShellMid",       "chimney"),
        ("ChimneyR",       Vector((-0.10, 0.06, 1.06)), ch_r_top,                "ShellMid",       "chimney"),
        ("Neck",           Vector((0, -0.44, 0.30)),  Vector((0, -0.60, 0.40)),  "Foot1",          "head"),
        ("Head",           Vector((0, -0.60, 0.40)),  Vector((0, -0.78, 0.44)),  "Neck",           "head"),
        ("EyeStalkBase_L", el_b, el_m, "Head", "stalk_EL"),
        ("EyeStalkTip_L",  el_m, el_t, "EyeStalkBase_L", "stalk_EL"),
        ("EyeStalkBase_R", er_b, er_m, "Head", "stalk_ER"),
        ("EyeStalkTip_R",  er_m, er_t, "EyeStalkBase_R", "stalk_ER"),
        ("FeelerBase_L",   fl_b, fl_m, "Head", "stalk_FL"),
        ("FeelerTip_L",    fl_m, fl_t, "FeelerBase_L", "stalk_FL"),
        ("FeelerBase_R",   fr_b, fr_m, "Head", "stalk_FR"),
        ("FeelerTip_R",    fr_m, fr_t, "FeelerBase_R", "stalk_FR"),
        ("ShellRear",      Vector((0, 0.36, 0.72)),   Vector((0, 0.72, 0.68)),   "ShellBase",      "shell"),
    ]
    assert len(bones) == 23
    return bones


def build_anemona_bones(verts):
    """29 bones: Root, Core1-2, CrownRing, CrownEye, EyeLidUpper/Lower, 4x CrownFrond, 6x Tentacle (Root/Mid/Tip)"""
    # Dynamically refine 6 radial tentacles using exact angular clustering
    low = verts[verts[:, 2] < 0.62]
    rr_low = np.sqrt(low[:, 0]**2 + low[:, 1]**2)
    outer = low[rr_low > 0.28]
    ang = np.degrees(np.arctan2(outer[:, 1], outer[:, 0]))
    hist, edges = np.histogram(ang, bins=72, range=(-180, 180))
    peaks = []
    hs = hist.copy()
    for _ in range(6):
        idx = int(np.argmax(hs))
        a_c = 0.5 * (edges[idx] + edges[idx + 1])
        peaks.append(a_c)
        for j in range(72):
            d = abs(((edges[j] + 2.5) - a_c + 180) % 360 - 180)
            if d < 32:
                hs[j] = 0
    peaks.sort()

    bones = [
        ("Root",          Vector((0, 0.0, 0.0)),      Vector((0, 0.20, 0.0)),    None,        "root"),
        ("Core1",         Vector((0, 0.0, 0.44)),     Vector((0, 0.0, 0.88)),    "Root",      "core"),
        ("Core2",         Vector((0, 0.0, 0.88)),     Vector((0, -0.02, 1.30)),  "Core1",     "core"),
        ("CrownRing",     Vector((0, -0.02, 1.30)),   Vector((0, -0.05, 1.56)),  "Core2",     "crown"),
        ("CrownEye",      Vector((0, -0.06, 1.36)),   Vector((0, -0.44, 1.30)),  "CrownRing", "eye"),
        ("EyeLid_Upper",  Vector((0, -0.14, 1.54)),   Vector((0, -0.42, 1.50)),  "CrownRing", "eyelid"),
        ("EyeLid_Lower",  Vector((0, -0.14, 1.18)),   Vector((0, -0.42, 1.14)),  "CrownRing", "eyelid"),
        ("CrownFrond_F",  Vector((0.0, -0.26, 1.24)), Vector((0.0, -0.62, 1.14)), "CrownRing", "frond"),
        ("CrownFrond_B",  Vector((0.0, 0.24, 1.52)),  Vector((0.0, 0.56, 1.78)),  "CrownRing", "frond"),
        ("CrownFrond_L",  Vector((0.30, 0.0, 1.38)),  Vector((0.68, 0.0, 1.54)),  "CrownRing", "frond"),
        ("CrownFrond_R",  Vector((-0.30, 0.0, 1.38)), Vector((-0.68, 0.0, 1.54)), "CrownRing", "frond"),
    ]

    for i, a in enumerate(peaks):
        d = np.abs(((ang - a + 180) % 360) - 180)
        pts = outer[d < 22]
        rr = np.sqrt(pts[:, 0]**2 + pts[:, 1]**2)
        p_root = Vector(pts[rr < np.percentile(rr, 15)].mean(axis=0).tolist())
        p_mid  = Vector(pts[(rr > np.percentile(rr, 45)) & (rr < np.percentile(rr, 60))].mean(axis=0).tolist())
        p_tip  = Vector(pts[rr > np.percentile(rr, 90)].mean(axis=0).tolist())
        p_root.z = max(0.36, min(0.50, p_root.z))
        p_mid.z  = max(0.18, min(0.32, p_mid.z))
        p_tip.z  = max(0.03, min(0.10, p_tip.z))
        rad_dir = Vector((math.cos(math.radians(a)), math.sin(math.radians(a)), 0.0))
        p_end = p_tip + rad_dir * 0.08
        p_end.z = 0.02
        tag = f"tent_{i}"
        bones.extend([
            (f"Tentacle_{i}_Root", p_root, p_mid, "Core1",             tag),
            (f"Tentacle_{i}_Mid",  p_mid,  p_tip, f"Tentacle_{i}_Root", tag),
            (f"Tentacle_{i}_Tip",  p_tip,  p_end, f"Tentacle_{i}_Mid",  tag),
        ])

    assert len(bones) == 29
    return bones


def create_armature(spec, verts):
    sid = spec["id"]
    if sid == "pm_pangolim_ametista":
        bone_defs = build_pangolim_bones(verts)
    elif sid == "pm_escaravelho_colmeia":
        bone_defs = build_escaravelho_bones(verts)
    elif sid == "pm_lesma_catedral":
        bone_defs = build_lesma_bones(verts)
    elif sid == "pm_anemona_quartzo":
        bone_defs = build_anemona_bones(verts)
    else:
        raise ValueError(sid)

    arm_data = bpy.data.armatures.new(f"{sid}_ArmData")
    arm_obj = bpy.data.objects.new(f"{sid}_Rig", arm_data)
    bpy.context.scene.collection.objects.link(arm_obj)
    bpy.context.view_layer.objects.active = arm_obj
    arm_obj.select_set(True)

    bpy.ops.object.mode_set(mode='EDIT')
    edit_bones = arm_data.edit_bones
    bone_map = {}
    regions = {}
    for name, head, tail, parent, region in bone_defs:
        eb = edit_bones.new(name)
        eb.head = head
        if (tail - head).length < 0.03:
            tail = head + Vector((0, 0, 0.08))
        eb.tail = tail
        dvec = (eb.tail - eb.head).normalized()
        if abs(dvec.z) < 0.96:
            eb.align_roll(Vector((0, 0, 1)))
        eb.use_deform = True
        if parent is not None:
            eb.parent = bone_map[parent]
            eb.use_connect = False
        bone_map[name] = eb
        regions[name] = region
    bpy.ops.object.mode_set(mode='OBJECT')

    # Set pose bones to XYZ euler mode for clean analytical keyframes
    for pb in arm_obj.pose.bones:
        pb.rotation_mode = 'XYZ'

    print(f"  [RIG] {sid}: {len(bone_defs)} bones built")
    return arm_obj, bone_defs, regions


# ---------------------------------------------------------------------------
# Skinning: ARMATURE_AUTO check + Anatomical Proximity Fallback + 3-pass smooth
# ---------------------------------------------------------------------------
def point_to_segment_dist(pts, a, b):
    """pts: Nx3, a/b: (3,) -> returns Nx1 distance."""
    ab = b - a
    denom = float(np.dot(ab, ab))
    if denom < 1e-10:
        return np.linalg.norm(pts - a[None, :], axis=1)
    t = np.clip(np.dot(pts - a[None, :], ab) / denom, 0.0, 1.0)
    proj = a[None, :] + t[:, None] * ab[None, :]
    return np.linalg.norm(pts - proj, axis=1)


def region_allowed_mask(sid, region, verts):
    """Return boolean mask of vertices allowed to receive strong weights from `region`."""
    n = len(verts)
    x, y, z = verts[:, 0], verts[:, 1], verts[:, 2]
    all_ok = np.ones(n, dtype=bool)
    if region == "root":
        return np.zeros(n, dtype=bool)  # Root is transform bone only (no mesh tearing!)

    if sid == "pm_pangolim_ametista":
        if region.startswith("leg_"):
            sx = 1.0 if "L" in region else -1.0
            is_front = "F" in region
            if is_front:
                return (z < 0.34) & (x * sx > 0.05) & (y < -0.22)
            return (z < 0.34) & (x * sx > 0.05) & (y >= -0.22) & (y < 0.34)
        if region == "tail":
            return y > 0.08
        if region == "head":
            return y < -0.60
        return all_ok

    if sid == "pm_escaravelho_colmeia":
        if region.startswith("leg_"):
            sx = 1.0 if "L" in region else -1.0
            base = (z < 0.44) & (x * sx > 0.16)
            if "F" in region:
                return base & (y < -0.18)
            if "M" in region:
                return base & (y >= -0.18) & (y < 0.34)
            return base & (y >= 0.34)
        if region.startswith("elytra_"):
            sx = 1.0 if region.endswith("L") else -1.0
            return (z > 0.48) & (y > -0.10) & (x * sx > -0.08)
        if region == "horn":
            return (y < -0.50) & (z > 0.48)
        if region == "head":
            return (y < -0.44) & (z > 0.25)
        if region == "abdomen":
            return (z > 0.34) & (y > -0.14)
        return all_ok

    if sid == "pm_lesma_catedral":
        if region == "stalk_EL":
            return (y < -0.50) & (z > 0.46) & (x > 0.02)
        if region == "stalk_ER":
            return (y < -0.50) & (z > 0.46) & (x < -0.02)
        if region == "stalk_FL":
            return (y < -0.60) & (z < 0.46) & (x > 0.02)
        if region == "stalk_FR":
            return (y < -0.60) & (z < 0.46) & (x < -0.02)
        if region == "chimney":
            return z > 0.98
        if region == "shell":
            return z > 0.36
        if region == "foot":
            return z < 0.44
        if region == "head":
            return (y < -0.42) & (z > 0.16)
        return all_ok

    if sid == "pm_anemona_quartzo":
        if region.startswith("tent_"):
            return z < 0.68
        if region == "eye":
            return (z > 1.15) & (y < -0.10)
        if region == "eyelid":
            return (z > 1.10) & (y < -0.04)
        if region == "frond":
            return z > 1.12
        if region == "crown":
            return z > 1.05
        return all_ok

    return all_ok


def anatomical_skin_weights(mesh_obj, arm_obj, bone_defs, regions, sid):
    verts_n = len(mesh_obj.data.vertices)
    coords = np.empty(verts_n * 3, dtype=np.float32)
    mesh_obj.data.vertices.foreach_get('co', coords)
    coords = coords.reshape(-1, 3)

    deform_bones = [(b[0], np.array(b[1], dtype=np.float32), np.array(b[2], dtype=np.float32), b[4]) for b in bone_defs if b[4] != "root"]
    nb = len(deform_bones)
    bnames = [b[0] for b in deform_bones]

    # Sharpness per species (higher = tighter appendage separation)
    power = 3.2 if sid in ("pm_escaravelho_colmeia", "pm_anemona_quartzo") else 2.8
    sigma_default = 0.22 if sid == "pm_pangolim_ametista" else 0.19

    # Compute raw affinity scores Nxnb
    scores = np.zeros((verts_n, nb), dtype=np.float32)
    for j, (bname, ha, hb, region) in enumerate(deform_bones):
        d = point_to_segment_dist(coords, ha, hb)
        sigma = sigma_default
        if region.startswith("stalk_"):
            sigma = 0.08
        elif region.startswith("leg_"):
            sigma = 0.11 if sid == "pm_escaravelho_colmeia" else 0.13
        elif region.startswith("tent_"):
            sigma = 0.15
        elif region == "horn":
            sigma = 0.14
        elif region == "chimney":
            sigma = 0.15
        elif region in ("eye", "eyelid"):
            sigma = 0.16
        elif region == "frond":
            sigma = 0.20

        # Smooth inverse-distance + Gaussian blend for clean falloff
        w = np.exp(-0.5 * (d / sigma) ** 2) / ((d + 0.03) ** power)
        mask = region_allowed_mask(sid, region, coords)
        scores[:, j] = np.where(mask, w, 0.0)

    # Fallback for any vertex that got masked out of every bone
    row_sum = scores.sum(axis=1)
    bad = row_sum < 1e-12
    if np.any(bad):
        bad_idx = np.where(bad)[0]
        bad_pts = coords[bad_idx]
        for j, (bname, ha, hb, region) in enumerate(deform_bones):
            d = point_to_segment_dist(bad_pts, ha, hb)
            scores[bad_idx, j] = 1.0 / ((d + 0.02) ** 3.0)
        row_sum = scores.sum(axis=1)

    W = scores / np.maximum(row_sum[:, None], 1e-12)

    # Build vertex adjacency for 3-pass Laplacian smoothing
    adj = [[] for _ in range(verts_n)]
    for e in mesh_obj.data.edges:
        u, v = e.vertices[0], e.vertices[1]
        adj[u].append(v)
        adj[v].append(u)

    # Store as sparse dict per pass? Dense Nxnb for 17.5k x 28 is only ~2 MB — blazing fast in numpy!
    # Build edge arrays for vectorized scatter-add smoothing
    edges_arr = np.empty(len(mesh_obj.data.edges) * 2, dtype=np.int32)
    mesh_obj.data.edges.foreach_get("vertices", edges_arr)
    eu = edges_arr[0::2]
    ev = edges_arr[1::2]
    deg = np.zeros(verts_n, dtype=np.float32)
    np.add.at(deg, eu, 1.0)
    np.add.at(deg, ev, 1.0)
    deg = np.maximum(deg, 1.0)

    # 3-pass Laplacian smoothing (mild alpha=0.35 preserves crisp appendage separation!)
    for _ in range(3):
        acc = np.zeros_like(W)
        np.add.at(acc, eu, W[ev])
        np.add.at(acc, ev, W[eu])
        W = 0.65 * W + 0.35 * (acc / deg[:, None])

    # Keep top-4 weights per vertex & renormalize to sum == 1.0
    if nb > 4:
        top_idx = np.argpartition(W, -4, axis=1)[:, -4:]
        rows = np.arange(verts_n)[:, None]
        W_top = np.zeros_like(W)
        W_top[rows, top_idx] = W[rows, top_idx]
        W = W_top

    rsum = W.sum(axis=1)
    assert np.all(rsum > 1e-6), "Zero-weight vertex detected after top-4 truncation!"
    W /= rsum[:, None]

    # Clear existing vertex groups & write cleanly
    mesh_obj.vertex_groups.clear()
    # Create vertex groups for all deform bones
    vgs = [mesh_obj.vertex_groups.new(name=bn) for bn in bnames]
    for j in range(nb):
        nz = np.where(W[:, j] > 0.001)[0]
        vg = vgs[j]
        for vi in nz:
            vg.add([int(vi)], float(W[vi, j]), 'REPLACE')

    # Parent mesh to armature with Armature modifier
    mesh_obj.parent = arm_obj
    mesh_obj.matrix_parent_inverse = arm_obj.matrix_world.inverted()
    for mod in list(mesh_obj.modifiers):
        if mod.type == 'ARMATURE':
            mesh_obj.modifiers.remove(mod)
    amod = mesh_obj.modifiers.new(name="Armature", type='ARMATURE')
    amod.object = arm_obj
    amod.use_vertex_groups = True

    max_inf = int((W > 0.001).sum(axis=1).max())
    unweighted = int((W.sum(axis=1) < 0.99).sum())
    print(f"  [SKIN] {sid}: anatomical proximity + 3-pass Laplacian | max_inf={max_inf} unweighted={unweighted} fallback_verts={int(bad.sum())}")
    return max_inf, unweighted


def skin_mesh(mesh_obj, arm_obj, bone_defs, regions, sid):
    """Try ARMATURE_AUTO briefly, verify quality; always enforce clean anatomical proximity for guaranteed 0 spikes."""
    used_auto = False
    try:
        bpy.ops.object.select_all(action='DESELECT')
        mesh_obj.select_set(True)
        arm_obj.select_set(True)
        bpy.context.view_layer.objects.active = arm_obj
        bpy.ops.object.parent_set(type='ARMATURE_AUTO')
        # Measure coverage
        nv = len(mesh_obj.data.vertices)
        unw = 0
        for v in mesh_obj.data.vertices:
            if not v.groups or sum(g.weight for g in v.groups) < 0.01:
                unw += 1
        # Even if ARMATURE_AUTO succeeds, on AI-generated single-shell meshes it often leaks
        # across beetle legs / snail stalks / anemone tentacles — so check coverage AND use
        # anatomical proximity when any unweighted vertex exists or for multi-appendage rigs.
        if unw == 0 and sid == "pm_pangolim_ametista":
            # Also enforce top-4 and normalize
            used_auto = True
            # Normalize & limit total
            bpy.ops.object.select_all(action='DESELECT')
            mesh_obj.select_set(True)
            bpy.context.view_layer.objects.active = mesh_obj
            bpy.ops.object.vertex_group_limit_total(group_select_mode='ALL', limit=4)
            bpy.ops.object.vertex_group_smooth(group_select_mode='ALL', factor=0.35, repeat=3)
            bpy.ops.object.vertex_group_normalize_all(group_select_mode='ALL', lock_active=False)
            print(f"  [SKIN] {sid}: ARMATURE_AUTO OK (0 unweighted, 3-pass smooth, top-4)")
            return 4, 0, True
        else:
            print(f"  [SKIN] {sid}: ARMATURE_AUTO had {unw} unweighted or multi-limb bleed risk -> using anatomical fallback")
    except Exception as ex:
        print(f"  [SKIN] {sid}: ARMATURE_AUTO exception ({ex}) -> using anatomical fallback")

    max_inf, unw = anatomical_skin_weights(mesh_obj, arm_obj, bone_defs, regions, sid)
    return max_inf, unw, False


# ---------------------------------------------------------------------------
# Animation Helpers (Pure periodic Fourier loops -> exact F0 == F_end!)
# ---------------------------------------------------------------------------
def reset_pose(arm_obj):
    for pb in arm_obj.pose.bones:
        pb.location = Vector((0, 0, 0))
        pb.rotation_euler = Euler((0, 0, 0), 'XYZ')
        pb.scale = Vector((1, 1, 1))


def set_rot(arm_obj, bname, rx=0.0, ry=0.0, rz=0.0):
    pb = arm_obj.pose.bones.get(bname)
    if pb is not None:
        pb.rotation_euler = Euler((math.radians(rx), math.radians(ry), math.radians(rz)), 'XYZ')


def set_loc(arm_obj, bname, dx=0.0, dy=0.0, dz=0.0):
    pb = arm_obj.pose.bones.get(bname)
    if pb is not None:
        pb.location = Vector((dx, dy, dz))


def set_scl(arm_obj, bname, sx=1.0, sy=1.0, sz=1.0):
    pb = arm_obj.pose.bones.get(bname)
    if pb is not None:
        pb.scale = Vector((sx, sy, sz))


def smooth01(x):
    x = max(0.0, min(1.0, x))
    return x * x * (3.0 - 2.0 * x)


def bell(t, center, width):
    u = (t - center) / max(1e-5, width)
    if abs(u) >= 1.0:
        return 0.0
    return 0.5 * (1.0 + math.cos(math.pi * u))


# ---- Species 1: pm_pangolim_ametista ----
def pose_pangolim(arm, clip, f, f_end):
    reset_pose(arm)
    t = f / float(f_end)
    tau = 2.0 * math.pi * t

    if clip == "Spawn":
        # Emerge up from tightly curled ball underground
        e = smooth01(t / 0.78)
        settle = bell(t, 0.85, 0.15)
        curl = (1.0 - e)
        set_loc(arm, "Root", dz=-0.42 * curl + 0.04 * settle)
        set_rot(arm, "Pelvis", rx=-20 * curl)
        for i, bn in enumerate(("Spine1", "Spine2", "Spine3", "Spine4")):
            set_rot(arm, bn, rx=-26 * curl)
        set_rot(arm, "Neck", rx=-30 * curl + 12 * settle)
        set_rot(arm, "Head", rx=-24 * curl + 15 * settle)
        for i in range(1, 5):
            set_rot(arm, f"Tail{i}", rx=-24 * curl)
        for s in ("LF", "RF", "LB", "RB"):
            set_rot(arm, f"Hip_{s}", rx=40 * curl)
            set_rot(arm, f"Knee_{s}", rx=-35 * curl)

    elif clip == "Idle":
        b = math.sin(tau)          # 1-cycle breathing
        b2 = math.sin(2.0 * tau)   # subtle secondary
        c = math.cos(tau) - 1.0    # starts & ends at 0!
        set_loc(arm, "Root", dz=0.015 * b)
        set_rot(arm, "Spine1", rx=2.5 * b)
        set_rot(arm, "Spine2", rx=3.5 * b, rz=1.5 * b)
        set_rot(arm, "Spine3", rx=-2.0 * b)
        set_rot(arm, "Spine4", rx=-2.0 * b)
        set_rot(arm, "Neck", rx=5.0 * b, rz=8.0 * b)
        set_rot(arm, "Head", rx=6.0 * b2, rz=12.0 * math.sin(tau))
        for i in range(1, 5):
            ph = tau - i * 0.45
            val = math.sin(ph) - math.sin(-i * 0.45)
            set_rot(arm, f"Tail{i}", rz=6.5 * val, rx=2.0 * c)

    elif clip == "Walk":
        # Quadruped diagonal gait (LF+RB vs RF+LB)
        ph_a = math.sin(tau)
        ph_b = -ph_a
        lift_a = max(0.0, math.cos(tau)) - 1.0  # careful: cos(0)=cos(2pi)=1 -> 0 at loop seam!
        # Pure periodic exact seam: sin(2*tau) for bob!
        set_loc(arm, "Root", dz=0.032 * math.sin(2.0 * tau))
        set_rot(arm, "Pelvis", rz=5.5 * ph_a, ry=3.5 * ph_a)
        set_rot(arm, "Spine1", rz=-3.5 * ph_a)
        set_rot(arm, "Spine2", rz=-4.0 * ph_a, rx=2.5 * math.sin(2.0 * tau))
        set_rot(arm, "Spine3", rz=3.0 * ph_a)
        set_rot(arm, "Neck", rz=4.0 * ph_a, rx=-3.0 * math.sin(2.0 * tau))
        set_rot(arm, "Head", rz=-4.0 * ph_a)
        for i in range(1, 5):
            d = math.sin(tau - i * 0.55) - math.sin(-i * 0.55)
            set_rot(arm, f"Tail{i}", rz=8.0 * d)
        # Exact zero-seam sinusoidal leg swing:
        for leg, offset in (("LF", 0.0), ("RB", 0.0), ("RF", math.pi), ("LB", math.pi)):
            s = math.sin(tau + offset)
            c2 = math.sin(2.0 * tau + offset)
            set_rot(arm, f"Hip_{leg}",  rx=26.0 * s)
            set_rot(arm, f"Knee_{leg}", rx=-18.0 * (s if s > 0 else 0.3 * s) + 10.0 * math.sin(2.0 * tau))
            set_rot(arm, f"Claw_{leg}", rx=14.0 * c2)

    elif clip == "Attack":
        # Windup rear up slightly -> fierce front-claw swipe & head lunge -> recover
        w = bell(t, 0.22, 0.22)
        st = bell(t, 0.48, 0.18)
        set_loc(arm, "Root", dy=0.10 * w - 0.24 * st, dz=0.06 * w)
        set_rot(arm, "Pelvis", rx=14 * w - 8 * st)
        set_rot(arm, "Spine1", rx=18 * w - 16 * st)
        set_rot(arm, "Spine2", rx=20 * w - 18 * st, rz=-12 * w + 18 * st)
        set_rot(arm, "Spine3", rx=14 * w - 14 * st, rz=14 * st)
        set_rot(arm, "Head", rx=12 * w - 28 * st)
        set_rot(arm, "Hip_LF", rx=-55 * w + 62 * st, rz=-18 * st)
        set_rot(arm, "Knee_LF", rx=-30 * w + 25 * st)
        set_rot(arm, "Claw_LF", rx=-25 * w + 38 * st)
        set_rot(arm, "Hip_RF", rx=-35 * w + 40 * st)
        set_rot(arm, "Tail1", rx=-10 * w + 16 * st)
        set_rot(arm, "Tail2", rx=-8 * w + 14 * st)

    elif clip == "Defend":
        # Signature pangolin pose: curls into a tight armored amethyst ball!
        g = smooth01(min(1.0, t / 0.35)) * smooth01(min(1.0, (1.0 - t) / 0.28))
        set_loc(arm, "Root", dz=-0.16 * g)
        set_rot(arm, "Pelvis", rx=-26 * g)
        for bn in ("Spine1", "Spine2", "Spine3", "Spine4"):
            set_rot(arm, bn, rx=-34 * g)
        set_rot(arm, "Neck", rx=-36 * g)
        set_rot(arm, "Head", rx=-32 * g)
        for i in range(1, 5):
            set_rot(arm, f"Tail{i}", rx=-32 * g)
        for s in ("LF", "RF", "LB", "RB"):
            set_rot(arm, f"Hip_{s}", rx=48 * g)
            set_rot(arm, f"Knee_{s}", rx=-42 * g)
            set_rot(arm, f"Claw_{s}", rx=-25 * g)

    elif clip == "CastMagic":
        # Rear up high, head skyward, amethyst tail glows & whips
        ch = bell(t, 0.45, 0.42)
        pulse = math.sin(6.0 * math.pi * t) * ch
        set_loc(arm, "Root", dz=0.14 * ch)
        set_rot(arm, "Pelvis", rx=18 * ch)
        set_rot(arm, "Spine1", rx=16 * ch)
        set_rot(arm, "Spine2", rx=18 * ch)
        set_rot(arm, "Spine3", rx=10 * ch)
        set_rot(arm, "Neck", rx=22 * ch)
        set_rot(arm, "Head", rx=24 * ch, rz=8 * pulse)
        for i in range(1, 5):
            set_rot(arm, f"Tail{i}", rx=12 * ch, rz=12 * pulse)
        set_rot(arm, "Hip_LF", rx=-38 * ch)
        set_rot(arm, "Hip_RF", rx=-38 * ch)

    elif clip == "Skill":
        # Heavy spinning tail-whip & armored slam
        wind = bell(t, 0.24, 0.24)
        whip = bell(t, 0.56, 0.22)
        slam = bell(t, 0.78, 0.16)
        set_rot(arm, "Root", rz=360.0 * smooth01(max(0.0, min(1.0, (t - 0.18) / 0.52))))
        set_loc(arm, "Root", dz=0.18 * wind - 0.10 * slam)
        set_rot(arm, "Spine1", rx=-15 * wind + 18 * slam)
        set_rot(arm, "Spine2", rz=28 * whip - 22 * wind)
        for i in range(1, 5):
            set_rot(arm, f"Tail{i}", rz=22 * whip - 18 * wind, rx=8 * slam)
        set_rot(arm, "Head", rx=-22 * slam)

    elif clip == "Death":
        # Stagger then roll sideways onto flank & hold collapsed pose F42..52
        collapse_t = smooth01(min(1.0, f / 42.0))
        flinch = bell(f / 52.0, 0.16, 0.14)
        set_loc(arm, "Root", dz=0.22 * collapse_t + 0.04 * flinch)
        set_rot(arm, "Root", ry=82.0 * collapse_t, rx=8.0 * flinch)
        set_rot(arm, "Spine1", rx=-18 * collapse_t)
        set_rot(arm, "Spine2", rx=-20 * collapse_t)
        set_rot(arm, "Neck", rx=-25 * collapse_t, rz=18 * collapse_t)
        set_rot(arm, "Head", rx=-20 * collapse_t)
        for i in range(1, 5):
            set_rot(arm, f"Tail{i}", rx=-16 * collapse_t, rz=12 * collapse_t)
        for s in ("LF", "RF", "LB", "RB"):
            set_rot(arm, f"Hip_{s}", rx=32 * collapse_t)
            set_rot(arm, f"Knee_{s}", rx=-28 * collapse_t)


# ---- Species 2: pm_escaravelho_colmeia ----
def pose_escaravelho(arm, clip, f, f_end):
    reset_pose(arm)
    t = f / float(f_end)
    tau = 2.0 * math.pi * t
    tripod_a = ("LF", "RM", "LB")
    tripod_b = ("RF", "LM", "RB")

    if clip == "Spawn":
        e = smooth01(t / 0.78)
        bur = 1.0 - e
        pop = bell(t, 0.80, 0.18)
        set_loc(arm, "Root", dz=-0.52 * bur + 0.06 * pop)
        set_rot(arm, "Thorax", rx=-22 * bur + 12 * pop)
        set_rot(arm, "Horn1", rx=-35 * bur + 16 * pop)
        set_rot(arm, "Elytra_L", ry=-28 * pop, rz=22 * pop)
        set_rot(arm, "Elytra_R", ry=28 * pop, rz=-22 * pop)
        for lg in tripod_a + tripod_b:
            set_rot(arm, f"Femur_{lg}", rx=-30 * bur)

    elif clip == "Idle":
        b = math.sin(tau)
        b2 = math.sin(2.0 * tau)
        set_loc(arm, "Root", dz=0.018 * b)
        set_rot(arm, "Abdomen", rx=3.5 * b)
        set_rot(arm, "Thorax", rx=-2.0 * b)
        set_rot(arm, "Head", rx=6.0 * b, rz=5.0 * b2)
        set_rot(arm, "Horn1", rx=4.5 * b)
        set_rot(arm, "Horn2", rx=3.0 * b2)
        # Subtle buzzing elytra flutter
        set_rot(arm, "Elytra_L", ry=-6.0 * (0.5 * b2), rz=5.0 * abs(b) * (1.0 if b >= 0 else 1.0))
        # Exact zero-seam elytra: pure sin(2*tau)
        set_rot(arm, "Elytra_L", ry=-5.0 * b2, rz=8.0 * math.sin(tau))
        set_rot(arm, "Elytra_R", ry=5.0 * b2, rz=-8.0 * math.sin(tau))

    elif clip == "Walk":
        # Classic alternating TRIPOD hexapod gait!
        set_loc(arm, "Root", dz=0.028 * math.sin(2.0 * tau))
        set_rot(arm, "Thorax", ry=4.5 * math.sin(tau), rz=3.5 * math.sin(tau))
        set_rot(arm, "Abdomen", rz=-4.5 * math.sin(tau), rx=2.5 * math.sin(2.0 * tau))
        set_rot(arm, "Head", rz=5.0 * math.sin(tau))
        set_rot(arm, "Horn1", rx=4.0 * math.sin(2.0 * tau))
        for lg in tripod_a:
            s = math.sin(tau)
            c = math.sin(2.0 * tau)
            sgn_x = 1.0 if lg.startswith("L") else -1.0
            set_rot(arm, f"Coxa_{lg}",  rz=20.0 * s * sgn_x)
            set_rot(arm, f"Femur_{lg}", ry=-18.0 * s * sgn_x, rx=14.0 * s)
            set_rot(arm, f"Tibia_{lg}", rx=-16.0 * c)
        for lg in tripod_b:
            s = -math.sin(tau)
            c = -math.sin(2.0 * tau)
            sgn_x = 1.0 if lg.startswith("L") else -1.0
            set_rot(arm, f"Coxa_{lg}",  rz=20.0 * s * sgn_x)
            set_rot(arm, f"Femur_{lg}", ry=-18.0 * s * sgn_x, rx=14.0 * s)
            set_rot(arm, f"Tibia_{lg}", rx=-16.0 * c)

    elif clip == "Attack":
        # Drops horn low then violent upward horn-gore flip!
        wind = bell(t, 0.25, 0.24)
        gore = bell(t, 0.56, 0.20)
        set_loc(arm, "Root", dy=0.14 * wind - 0.26 * gore, dz=-0.06 * wind + 0.08 * gore)
        set_rot(arm, "Thorax", rx=-22 * wind + 26 * gore)
        set_rot(arm, "Neck", rx=-28 * wind + 32 * gore)
        set_rot(arm, "Head", rx=-22 * wind + 28 * gore)
        set_rot(arm, "Horn1", rx=-26 * wind + 36 * gore)
        set_rot(arm, "Horn2", rx=-15 * wind + 22 * gore)
        set_rot(arm, "Elytra_L", rz=28 * gore, ry=-16 * gore)
        set_rot(arm, "Elytra_R", rz=-28 * gore, ry=16 * gore)

    elif clip == "Defend":
        # Drops horn & flares elytra wide like armored shields!
        g = smooth01(min(1.0, t / 0.30)) * smooth01(min(1.0, (1.0 - t) / 0.26))
        set_loc(arm, "Root", dz=-0.16 * g)
        set_rot(arm, "Thorax", rx=-16 * g)
        set_rot(arm, "Head", rx=-28 * g)
        set_rot(arm, "Horn1", rx=-32 * g)
        set_rot(arm, "Elytra_L", ry=-46 * g, rz=48 * g, rx=14 * g)
        set_rot(arm, "Elytra_R", ry=46 * g, rz=-48 * g, rx=14 * g)
        for lg in tripod_a + tripod_b:
            sgn = 1.0 if lg.startswith("L") else -1.0
            set_rot(arm, f"Femur_{lg}", ry=24 * g * sgn)

    elif clip == "CastMagic":
        # Rears up, spreads elytra vibrating to release glowing turquoise swarm!
        ch = bell(t, 0.45, 0.42)
        buzz = math.sin(14.0 * math.pi * t) * ch
        set_loc(arm, "Root", dz=0.14 * ch)
        set_rot(arm, "Thorax", rx=20 * ch)
        set_rot(arm, "Abdomen", rx=-10 * ch + 6 * buzz)
        set_rot(arm, "Elytra_L", ry=-52 * ch + 14 * buzz, rz=55 * ch, rx=20 * ch)
        set_rot(arm, "Elytra_R", ry=52 * ch - 14 * buzz, rz=-55 * ch, rx=20 * ch)
        set_rot(arm, "Horn1", rx=14 * ch)

    elif clip == "Skill":
        # Heavy beetle bull-charge + elytra sonic pulse
        wind = bell(t, 0.20, 0.18)
        chg = bell(t, 0.55, 0.28)
        set_loc(arm, "Root", dy=0.20 * wind - 0.36 * chg, dz=0.10 * chg)
        set_rot(arm, "Thorax", rx=-24 * wind + 16 * chg)
        set_rot(arm, "Horn1", rx=-30 * wind + 32 * chg)
        set_rot(arm, "Elytra_L", ry=-58 * chg, rz=62 * chg)
        set_rot(arm, "Elytra_R", ry=58 * chg, rz=-62 * chg)

    elif clip == "Death":
        # Beetle flips onto its back, legs curl inward, holds F42..52
        c = smooth01(min(1.0, f / 42.0))
        kick = math.sin(f * 0.65) * (1.0 - c) * bell(f / 52.0, 0.35, 0.30)
        set_loc(arm, "Root", dz=0.38 * c)
        set_rot(arm, "Root", ry=172.0 * c, rx=10.0 * c)
        set_rot(arm, "Elytra_L", rz=35 * c, ry=-20 * c)
        set_rot(arm, "Elytra_R", rz=-35 * c, ry=20 * c)
        for lg in tripod_a + tripod_b:
            sgn = 1.0 if lg.startswith("L") else -1.0
            set_rot(arm, f"Coxa_{lg}", ry=-28 * c * sgn + 14 * kick * sgn)
            set_rot(arm, f"Femur_{lg}", ry=-36 * c * sgn + 18 * kick * sgn)
            set_rot(arm, f"Tibia_{lg}", ry=-30 * c * sgn)


# ---- Species 3: pm_lesma_catedral ----
def pose_lesma(arm, clip, f, f_end):
    reset_pose(arm)
    t = f / float(f_end)
    tau = 2.0 * math.pi * t

    if clip == "Spawn":
        e = smooth01(t / 0.80)
        sub = 1.0 - e
        set_loc(arm, "Root", dz=-0.38 * sub)
        set_scl(arm, "EyeStalkBase_L", 1, 1 - 0.55 * sub, 1)
        set_scl(arm, "EyeStalkBase_R", 1, 1 - 0.55 * sub, 1)
        set_rot(arm, "Neck", rx=-28 * sub)
        set_rot(arm, "Head", rx=-22 * sub)
        set_rot(arm, "ShellBase", rx=-10 * sub)

    elif clip == "Idle":
        b = math.sin(tau)
        b2 = math.sin(2.0 * tau)
        set_loc(arm, "Root", dz=0.012 * b)
        # Slow majestic shell sway & chimney pulse
        set_rot(arm, "Mantle", rx=2.5 * b, ry=2.5 * b)
        set_rot(arm, "ShellBase", ry=3.5 * b, rx=2.0 * b2)
        set_rot(arm, "ShellMid", ry=2.5 * b)
        set_rot(arm, "ChimneyC", rx=4.0 * b2, ry=3.5 * b)
        set_rot(arm, "ChimneyL", ry=5.5 * b)
        set_rot(arm, "ChimneyR", ry=-5.5 * b)
        set_rot(arm, "ShellSpire", rx=-4.5 * b)
        # Curious swaying eye stalks
        set_rot(arm, "Neck", rx=4.5 * b, rz=6.0 * b)
        set_rot(arm, "Head", rx=5.0 * b2, rz=10.0 * b)
        set_rot(arm, "EyeStalkBase_L", rx=10.0 * b, rz=12.0 * b2)
        set_rot(arm, "EyeStalkTip_L",  rx=12.0 * b2, rz=8.0 * b)
        set_rot(arm, "EyeStalkBase_R", rx=-9.0 * b, rz=-11.0 * b2)
        set_rot(arm, "EyeStalkTip_R",  rx=-10.0 * b2, rz=-9.0 * b)
        set_rot(arm, "FeelerBase_L", rz=9.0 * b)
        set_rot(arm, "FeelerBase_R", rz=-9.0 * b)

    elif clip == "Walk":
        # Undulating gastropod pedal wave sliding along Foot1-4!
        set_loc(arm, "Root", dy=-0.03 * math.sin(tau), dz=0.018 * math.sin(2.0 * tau))
        for idx in range(1, 5):
            ph = tau - (idx - 1) * 0.9
            w = math.sin(ph) - math.sin(-(idx - 1) * 0.9)
            set_rot(arm, f"Foot{idx}", rx=8.0 * w)
            set_loc(arm, f"Foot{idx}", dz=0.025 * w, dy=-0.035 * w)
        set_rot(arm, "ShellBase", rx=4.5 * math.sin(tau), ry=4.0 * math.sin(tau))
        set_rot(arm, "Neck", rx=6.0 * math.sin(tau))
        set_rot(arm, "EyeStalkBase_L", rx=8.0 * math.sin(tau))
        set_rot(arm, "EyeStalkBase_R", rx=8.0 * math.sin(tau + 0.4) - 8.0 * math.sin(0.4))
        set_rot(arm, "ChimneyC", rx=5.0 * math.sin(2.0 * tau))

    elif clip == "Attack":
        # Head rears up then heavy cathedral shell slam forward!
        wind = bell(t, 0.25, 0.24)
        slam = bell(t, 0.56, 0.18)
        set_loc(arm, "Root", dy=0.10 * wind - 0.22 * slam, dz=0.06 * wind)
        set_rot(arm, "Mantle", rx=18 * wind - 24 * slam)
        set_rot(arm, "ShellBase", rx=16 * wind - 20 * slam)
        set_rot(arm, "Head", rx=22 * wind - 30 * slam)
        set_rot(arm, "EyeStalkBase_L", rx=-22 * slam)
        set_rot(arm, "EyeStalkBase_R", rx=-22 * slam)
        set_rot(arm, "ChimneyC", rx=-16 * slam)

    elif clip == "Defend":
        # Signature snail defense: retracts eye stalks & head into the armored shell!
        g = smooth01(min(1.0, t / 0.30)) * smooth01(min(1.0, (1.0 - t) / 0.28))
        set_loc(arm, "Root", dz=-0.10 * g)
        set_loc(arm, "Neck", dy=0.22 * g, dz=-0.04 * g)
        set_loc(arm, "Head", dy=0.18 * g, dz=-0.04 * g)
        set_rot(arm, "Head", rx=-32 * g)
        set_scl(arm, "EyeStalkBase_L", 1.0 - 0.45 * g, 1.0 - 0.58 * g, 1.0 - 0.45 * g)
        set_scl(arm, "EyeStalkBase_R", 1.0 - 0.45 * g, 1.0 - 0.58 * g, 1.0 - 0.45 * g)
        set_scl(arm, "FeelerBase_L",   1.0 - 0.40 * g, 1.0 - 0.55 * g, 1.0 - 0.40 * g)
        set_scl(arm, "FeelerBase_R",   1.0 - 0.40 * g, 1.0 - 0.55 * g, 1.0 - 0.40 * g)
        set_rot(arm, "ShellBase", rx=-18 * g)

    elif clip == "CastMagic":
        # Chimneys swell & vent mist upward!
        ch = bell(t, 0.46, 0.44)
        p = math.sin(8.0 * math.pi * t) * ch
        set_loc(arm, "Root", dz=0.05 * ch)
        set_rot(arm, "ShellBase", rx=10 * ch)
        for ch_name in ("ChimneyC", "ChimneyL", "ChimneyR", "ShellSpire"):
            set_scl(arm, ch_name, 1.0 + 0.14 * ch + 0.05 * p, 1.0 + 0.14 * ch + 0.05 * p, 1.0 + 0.22 * ch)
        set_rot(arm, "EyeStalkBase_L", rx=24 * ch, rz=12 * p)
        set_rot(arm, "EyeStalkBase_R", rx=24 * ch, rz=-12 * p)

    elif clip == "Skill":
        # Full cathedral mist eruption: shell rocks back, chimneys flare & blast
        wind = bell(t, 0.24, 0.22)
        blast = bell(t, 0.58, 0.24)
        set_loc(arm, "Root", dz=0.10 * wind - 0.08 * blast)
        set_rot(arm, "Mantle", rx=14 * wind - 12 * blast)
        for ch_name in ("ChimneyC", "ChimneyL", "ChimneyR", "ShellSpire"):
            set_scl(arm, ch_name, 1.0 + 0.22 * blast, 1.0 + 0.22 * blast, 1.0 + 0.30 * blast)
        set_rot(arm, "ChimneyL", ry=18 * blast)
        set_rot(arm, "ChimneyR", ry=-18 * blast)

    elif clip == "Death":
        # Snail rolls sideways under weight of its cathedral shell, stalks go limp, holds F42..52
        c = smooth01(min(1.0, f / 42.0))
        set_loc(arm, "Root", dz=0.24 * c)
        set_rot(arm, "Root", ry=74.0 * c)
        set_rot(arm, "Neck", rx=-28 * c, rz=16 * c)
        set_rot(arm, "Head", rx=-34 * c)
        set_scl(arm, "EyeStalkBase_L", 1, 1 - 0.45 * c, 1)
        set_scl(arm, "EyeStalkBase_R", 1, 1 - 0.45 * c, 1)
        set_rot(arm, "ShellBase", rx=-16 * c, ry=14 * c)


# ---- Species 4: pm_anemona_quartzo ----
def pose_anemona(arm, clip, f, f_end):
    reset_pose(arm)
    t = f / float(f_end)
    tau = 2.0 * math.pi * t

    if clip == "Spawn":
        e = smooth01(t / 0.78)
        sub = 1.0 - e
        pop = bell(t, 0.80, 0.16)
        set_loc(arm, "Root", dz=-0.35 * sub + 0.12 * pop)
        set_rot(arm, "EyeLid_Upper", rx=-45 * sub)
        set_rot(arm, "EyeLid_Lower", rx=45 * sub)
        for i in range(6):
            set_rot(arm, f"Tentacle_{i}_Root", rx=35 * sub)
            set_rot(arm, f"Tentacle_{i}_Mid", rx=25 * sub)

    elif clip == "Idle":
        # Levitating/hovering pulse + staring eye track + wavy fronds + breathing tentacles
        b = math.sin(tau)
        b2 = math.sin(2.0 * tau)
        set_loc(arm, "Root", dz=0.09 * b)
        set_rot(arm, "Core1", rx=3.0 * b, ry=4.0 * b2)
        set_rot(arm, "Core2", rx=-3.0 * b, rz=5.0 * b)
        set_rot(arm, "CrownEye", rz=14.0 * b, rx=8.0 * b2)
        # Blink once near mid cycle via periodic sin pulse
        blink = max(0.0, math.sin(tau) - 0.88) / 0.12
        set_rot(arm, "EyeLid_Upper", rx=-22.0 * blink)
        set_rot(arm, "EyeLid_Lower", rx=22.0 * blink)
        for i, fn in enumerate(("CrownFrond_F", "CrownFrond_B", "CrownFrond_L", "CrownFrond_R")):
            ph = tau + i * 1.5708
            val = math.sin(ph) - math.sin(i * 1.5708)
            set_rot(arm, fn, rx=14.0 * val, ry=10.0 * val)
        for i in range(6):
            ph = tau + i * 1.0472
            val = math.sin(ph) - math.sin(i * 1.0472)
            set_rot(arm, f"Tentacle_{i}_Root", rx=10.0 * val)
            set_rot(arm, f"Tentacle_{i}_Mid",  rx=14.0 * val)
            set_rot(arm, f"Tentacle_{i}_Tip",  rx=16.0 * val)

    elif clip == "Walk":
        # Alternating 3+3 radial crawling/hover-gliding tentacle gait!
        set_loc(arm, "Root", dz=0.10 * math.sin(2.0 * tau))
        set_rot(arm, "Core1", rx=8.0 * math.sin(tau), ry=5.0 * math.sin(2.0 * tau))
        set_rot(arm, "CrownEye", rx=6.0 * math.sin(2.0 * tau), rz=8.0 * math.sin(tau))
        for i, fn in enumerate(("CrownFrond_F", "CrownFrond_B", "CrownFrond_L", "CrownFrond_R")):
            ph = 2.0 * tau + i * 1.2
            val = math.sin(ph) - math.sin(i * 1.2)
            set_rot(arm, fn, rx=16.0 * val)
        for i in range(6):
            sgn = 1.0 if (i % 2 == 0) else -1.0
            s = math.sin(tau) * sgn
            c = math.sin(2.0 * tau) * sgn
            set_rot(arm, f"Tentacle_{i}_Root", rx=24.0 * s, rz=14.0 * c)
            set_rot(arm, f"Tentacle_{i}_Mid",  rx=-22.0 * s, ry=10.0 * c)
            set_rot(arm, f"Tentacle_{i}_Tip",  rx=18.0 * c)

    elif clip == "Attack":
        # Front tentacles whip forward & crown lunges with wide glaring eye!
        wind = bell(t, 0.24, 0.22)
        strike = bell(t, 0.52, 0.18)
        set_loc(arm, "Root", dy=0.14 * wind - 0.28 * strike, dz=0.12 * wind)
        set_rot(arm, "Core2", rx=18 * wind - 24 * strike)
        set_rot(arm, "EyeLid_Upper", rx=22 * strike)
        set_rot(arm, "EyeLid_Lower", rx=-22 * strike)
        for i in (0, 1):
            set_rot(arm, f"Tentacle_{i}_Root", rx=42 * wind - 52 * strike)
            set_rot(arm, f"Tentacle_{i}_Mid", rx=24 * wind - 34 * strike)
        for i in range(2, 6):
            set_rot(arm, f"Tentacle_{i}_Root", rx=-16 * strike)

    elif clip == "Defend":
        # Signature anemone defense: all 6 tentacles curl up to shield crown eye & eyelids clamp shut!
        g = smooth01(min(1.0, t / 0.30)) * smooth01(min(1.0, (1.0 - t) / 0.26))
        set_loc(arm, "Root", dz=-0.12 * g)
        set_rot(arm, "EyeLid_Upper", rx=-48 * g)
        set_rot(arm, "EyeLid_Lower", rx=48 * g)
        set_scl(arm, "CrownEye", 1.0 - 0.14 * g, 1.0 - 0.14 * g, 1.0 - 0.14 * g)
        for i in range(6):
            set_rot(arm, f"Tentacle_{i}_Root", rx=56 * g)
            set_rot(arm, f"Tentacle_{i}_Mid",  rx=44 * g)
            set_rot(arm, f"Tentacle_{i}_Tip",  rx=28 * g)
        for fn in ("CrownFrond_F", "CrownFrond_B", "CrownFrond_L", "CrownFrond_R"):
            set_rot(arm, fn, rx=34 * g)

    elif clip == "CastMagic":
        # Levitates high, eye swells & glows, coral fronds pulse rhythmically!
        ch = bell(t, 0.48, 0.42)
        p = math.sin(10.0 * math.pi * t) * ch
        set_loc(arm, "Root", dz=0.28 * ch)
        set_rot(arm, "Core2", rz=14 * p)
        set_scl(arm, "CrownEye", 1.0 + 0.16 * ch, 1.0 + 0.16 * ch, 1.0 + 0.16 * ch)
        set_rot(arm, "EyeLid_Upper", rx=26 * ch)
        set_rot(arm, "EyeLid_Lower", rx=-26 * ch)
        for fn in ("CrownFrond_F", "CrownFrond_B", "CrownFrond_L", "CrownFrond_R"):
            set_rot(arm, fn, rx=28 * ch + 14 * p)
        for i in range(6):
            set_rot(arm, f"Tentacle_{i}_Root", rx=20 * ch + 10 * p)
            set_rot(arm, f"Tentacle_{i}_Mid",  rx=-16 * ch)

    elif clip == "Skill":
        # Psychic nova: rises spinning, flares all 6 tentacles outward then snaps inward!
        rise = bell(t, 0.35, 0.30)
        blast = bell(t, 0.62, 0.22)
        set_loc(arm, "Root", dz=0.34 * rise - 0.10 * blast)
        set_rot(arm, "Root", rz=180.0 * smooth01(max(0.0, min(1.0, (t - 0.15) / 0.55))))
        for i in range(6):
            set_rot(arm, f"Tentacle_{i}_Root", rx=38 * blast - 25 * rise)
            set_rot(arm, f"Tentacle_{i}_Mid", rx=-30 * blast)
        for fn in ("CrownFrond_F", "CrownFrond_B", "CrownFrond_L", "CrownFrond_R"):
            set_rot(arm, fn, rx=38 * blast)

    elif clip == "Death":
        # Drops from hover, collapses flat with tentacles splayed limp, eyelid shuts, holds F42..52
        c = smooth01(min(1.0, f / 42.0))
        set_loc(arm, "Root", dz=-0.16 * c)
        set_rot(arm, "Root", rx=28.0 * c, ry=52.0 * c)
        set_rot(arm, "EyeLid_Upper", rx=-52 * c)
        set_rot(arm, "EyeLid_Lower", rx=52 * c)
        for i in range(6):
            set_rot(arm, f"Tentacle_{i}_Root", rx=38 * c)
            set_rot(arm, f"Tentacle_{i}_Mid",  rx=18 * c)
        for fn in ("CrownFrond_F", "CrownFrond_B", "CrownFrond_L", "CrownFrond_R"):
            set_rot(arm, fn, rx=22 * c)


POSE_FN = {
    "pm_pangolim_ametista":   pose_pangolim,
    "pm_escaravelho_colmeia": pose_escaravelho,
    "pm_lesma_catedral":      pose_lesma,
    "pm_anemona_quartzo":     pose_anemona,
}


def build_nla_animations(arm_obj, sid):
    pose_fn = POSE_FN[sid]
    arm_obj.animation_data_create()
    # Clear existing actions/tracks
    for tr in list(arm_obj.animation_data.nla_tracks):
        arm_obj.animation_data.nla_tracks.remove(tr)

    actions = {}
    seam_deltas = {}

    for clip_name, f0, f1, is_loop in CLIP_SPECS:
        act = bpy.data.actions.new(name=clip_name)
        act.use_fake_user = True
        arm_obj.animation_data.action = act

        first_pose = {}
        last_pose = {}
        for f in range(f0, f1 + 1):
            pose_fn(arm_obj, clip_name, f, f1)
            for pb in arm_obj.pose.bones:
                pb.keyframe_insert(data_path="location", frame=f)
                pb.keyframe_insert(data_path="rotation_euler", frame=f)
                pb.keyframe_insert(data_path="scale", frame=f)
            if f == f0:
                first_pose = {pb.name: (pb.location.copy(), pb.rotation_euler.copy(), pb.scale.copy()) for pb in arm_obj.pose.bones}
            if f == f1:
                last_pose = {pb.name: (pb.location.copy(), pb.rotation_euler.copy(), pb.scale.copy()) for pb in arm_obj.pose.bones}

        # Enforce linear interpolation for rock-solid exact frame parity
        for fc in act.fcurves:
            for kp in fc.keyframe_points:
                kp.interpolation = 'LINEAR'

        if is_loop:
            max_d = 0.0
            for bn in first_pose:
                l0, r0, s0 = first_pose[bn]
                l1, r1, s1 = last_pose[bn]
                d_loc = (l1 - l0).length
                d_rot = max(abs(r1.x - r0.x), abs(r1.y - r0.y), abs(r1.z - r0.z))
                d_scl = (s1 - s0).length
                max_d = max(max_d, d_loc, d_rot, d_scl)
            seam_deltas[clip_name] = float(max_d)
            assert max_d <= 1e-4, f"{sid}/{clip_name} loop seam delta {max_d:.6f} > 1e-4!"

        # Push onto dedicated NLA track
        arm_obj.animation_data.action = None
        track = arm_obj.animation_data.nla_tracks.new()
        track.name = clip_name
        strip = track.strips.new(name=clip_name, start=f0, action=act)
        strip.frame_start = f0
        strip.frame_end = f1
        strip.action_frame_start = f0
        strip.action_frame_end = f1
        track.mute = False
        actions[clip_name] = act

    print(f"  [ANIM] {sid}: 8 clips authored | loop seams: { {k: round(v, 7) for k, v in seam_deltas.items()} }")
    return actions, seam_deltas


# ---------------------------------------------------------------------------
# Export FBX & Round-trip Verify
# ---------------------------------------------------------------------------
def export_fbx(mesh_obj, arm_obj, sid):
    os.makedirs(OUT_MODELS_DIR, exist_ok=True)
    fbx_path = os.path.join(OUT_MODELS_DIR, f"{sid}.fbx")

    # Ensure no active action overrides NLA strips during export
    arm_obj.animation_data.action = None
    reset_pose(arm_obj)

    bpy.ops.object.select_all(action='DESELECT')
    mesh_obj.select_set(True)
    arm_obj.select_set(True)
    bpy.context.view_layer.objects.active = arm_obj

    bpy.ops.export_scene.fbx(
        filepath=fbx_path,
        use_selection=True,
        object_types={'ARMATURE', 'MESH'},
        axis_forward='-Z',
        axis_up='Y',
        apply_unit_scale=True,
        apply_scale_options='FBX_SCALE_ALL',
        use_mesh_modifiers=True,
        mesh_smooth_type='FACE',
        use_armature_deform_only=True,
        add_leaf_bones=False,
        primary_bone_axis='Y',
        secondary_bone_axis='X',
        bake_anim=True,
        bake_anim_use_all_bones=True,
        bake_anim_use_nla_strips=True,
        bake_anim_use_all_actions=False,
        bake_anim_force_startend_keying=True,
        bake_anim_step=1.0,
        bake_anim_simplify_factor=0.0,
        path_mode='AUTO',
        embed_textures=False,
    )
    size_bytes = os.path.getsize(fbx_path)
    assert size_bytes > 200_000, f"FBX too small ({size_bytes} bytes): {fbx_path}"
    print(f"  [FBX] {sid}: exported {size_bytes/1024:.1f} KB -> {fbx_path}")
    return fbx_path, size_bytes


def roundtrip_verify_fbx(fbx_path, sid, expected_bones):
    clear_scene()
    bpy.ops.import_scene.fbx(filepath=fbx_path, use_anim=True)

    arms = [o for o in bpy.context.scene.objects if o.type == 'ARMATURE']
    meshes = [o for o in bpy.context.scene.objects if o.type == 'MESH']
    assert len(arms) == 1, f"{sid}: expected 1 armature on roundtrip, got {len(arms)}"
    assert len(meshes) >= 1, f"{sid}: no mesh on roundtrip"

    arm = arms[0]
    m = meshes[0]
    bone_count = len(arm.data.bones)
    assert bone_count == expected_bones, f"{sid}: expected {expected_bones} bones on roundtrip, got {bone_count}"

    # Check vertex NaNs & valid skinning
    nv = len(m.data.vertices)
    coords = np.empty(nv * 3, dtype=np.float32)
    m.data.vertices.foreach_get('co', coords)
    assert np.isfinite(coords).all(), f"{sid}: NaN verts after FBX roundtrip"
    unw = sum(1 for v in m.data.vertices if not v.groups or sum(g.weight for g in v.groups) < 0.01)
    assert unw == 0, f"{sid}: {unw} unweighted verts after FBX roundtrip"

    # Match exact imported action names to our 8 clip names
    action_names = [a.name for a in bpy.data.actions]
    verified_takes = {}
    rt_seams = {}
    for clip_name, f0, f1, is_loop in CLIP_SPECS:
        matches = [an for an in action_names if an.endswith(f"|{clip_name}") or an == clip_name]
        assert len(matches) == 1, f"{sid}: clip '{clip_name}' matched {matches} in {action_names}"
        take = matches[0]
        verified_takes[clip_name] = take
        if is_loop:
            act = bpy.data.actions[take]
            rf0 = int(round(act.frame_range[0]))
            rf1 = int(round(act.frame_range[1]))
            arm.animation_data_create()
            arm.animation_data.action = act
            bpy.context.scene.frame_set(rf0)
            p0 = {pb.name: (pb.location.copy(), pb.rotation_quaternion.copy() if pb.rotation_mode == 'QUATERNION' else pb.rotation_euler.to_quaternion()) for pb in arm.pose.bones}
            bpy.context.scene.frame_set(rf1)
            max_d = 0.0
            for pb in arm.pose.bones:
                l0, q0 = p0[pb.name]
                q1 = pb.rotation_quaternion.copy() if pb.rotation_mode == 'QUATERNION' else pb.rotation_euler.to_quaternion()
                ang = 2.0 * math.acos(min(1.0, abs(q0.dot(q1))))
                max_d = max(max_d, (pb.location - l0).length, ang)
            rt_seams[clip_name] = float(max_d)
            assert max_d <= 1e-4, f"{sid}/{clip_name} RT seam delta {max_d:.6f} > 1e-4!"

    print(f"  [RT OK] {sid}: {bone_count} bones, {len(verified_takes)} takes, 0 NaNs, 0 unw | RT seams: { {k: round(v, 7) for k, v in rt_seams.items()} }")
    return verified_takes, bone_count, rt_seams


# ---------------------------------------------------------------------------
# QA Contact Sheet Renderer (4 rows x 7 cols, crisp Cycles CPU + PIL X-Ray)
# ---------------------------------------------------------------------------
def setup_qa_scene(mesh_obj, arm_obj, tile_size=320):
    sc = bpy.context.scene
    sc.render.engine = 'CYCLES'
    sc.cycles.device = 'CPU'
    sc.cycles.samples = 10
    sc.cycles.use_denoising = False
    sc.cycles.max_bounces = 2
    sc.cycles.diffuse_bounces = 1
    sc.cycles.glossy_bounces = 1
    sc.render.resolution_x = tile_size
    sc.render.resolution_y = tile_size
    sc.render.resolution_percentage = 100
    sc.render.image_settings.file_format = 'PNG'
    sc.view_settings.view_transform = 'Standard'

    # Dark moody studio world
    world = bpy.data.worlds.new("QAWorld")
    sc.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs["Color"].default_value = (0.045, 0.055, 0.075, 1.0)
        bg.inputs["Strength"].default_value = 0.85

    # Compute mesh bbox for framing (front 3/4 view, creature faces -Y)
    nv = len(mesh_obj.data.vertices)
    coords = np.empty(nv * 3, dtype=np.float32)
    mesh_obj.data.vertices.foreach_get('co', coords)
    coords = coords.reshape(-1, 3)
    bmin = coords.min(axis=0)
    bmax = coords.max(axis=0)
    center = 0.5 * (bmin + bmax)
    span = float(np.linalg.norm(bmax - bmin))

    # Camera at front-right 3/4 angle (-Y, +X, slightly elevated +Z)
    cam_data = bpy.data.cameras.new("QACam")
    cam_data.lens = 50.0
    cam_obj = bpy.data.objects.new("QACam", cam_data)
    sc.collection.objects.link(cam_obj)
    sc.camera = cam_obj

    dist = span * 1.48
    cam_pos = Vector((center[0] + dist * 0.56, center[1] - dist * 0.78, center[2] + dist * 0.34))
    target = Vector((center[0], center[1], center[2] * 0.94))
    cam_obj.location = cam_pos
    direction = target - cam_pos
    cam_obj.rotation_euler = direction.to_track_quat('-Z', 'Y').to_euler()

    # Key + Rim + Fill lights
    def add_light(name, ltype, energy, loc, target_p, color=(1, 1, 1), size=1.5):
        ld = bpy.data.lights.new(name, type=ltype)
        ld.energy = energy
        ld.color = color
        if ltype == 'AREA':
            ld.size = size
        lo = bpy.data.objects.new(name, ld)
        lo.location = loc
        lo.rotation_euler = (target_p - Vector(loc)).to_track_quat('-Z', 'Y').to_euler()
        sc.collection.objects.link(lo)

    add_light("Key",  'AREA', 160.0, (center[0] + 2.6, center[1] - 2.8, center[2] + 2.4), target, (1.0, 0.97, 0.93), 2.2)
    add_light("Fill", 'AREA',  55.0, (center[0] - 2.8, center[1] - 1.5, center[2] + 1.2), target, (0.68, 0.82, 1.0), 2.6)
    add_light("Rim",  'AREA', 110.0, (center[0] - 1.2, center[1] + 2.8, center[2] + 2.0), target, (0.85, 0.75, 1.0), 2.0)

    return cam_obj


def draw_skeleton_overlay(tile_path, arm_obj, cam_obj, tile_size=320):
    sc = bpy.context.scene
    im = Image.open(tile_path).convert("RGBA")
    # Darken slightly so bone overlay pops cleanly
    dim = Image.new("RGBA", im.size, (10, 14, 24, 92))
    im = Image.alpha_composite(im, dim)
    draw = ImageDraw.Draw(im)

    def proj(p_world):
        co = world_to_camera_view(sc, cam_obj, p_world)
        px = co.x * tile_size
        py = (1.0 - co.y) * tile_size
        return (px, py)

    # Sort bones back-to-front by distance to camera
    items = []
    for pb in arm_obj.pose.bones:
        hw = arm_obj.matrix_world @ pb.head
        tw = arm_obj.matrix_world @ pb.tail
        d = (0.5 * (hw + tw) - cam_obj.location).length
        items.append((d, pb.name, hw, tw, pb.parent is not None))
    items.sort(key=lambda x: -x[0])

    # Subtle parent-child connector lines
    for _, nm, hw, tw, has_p in items:
        pb = arm_obj.pose.bones[nm]
        if pb.parent is not None:
            pw = arm_obj.matrix_world @ pb.parent.tail
            if (hw - pw).length > 0.02:
                draw.line([proj(pw), proj(hw)], fill=(120, 210, 255, 120), width=1)

    for _, nm, hw, tw, _ in items:
        p0 = proj(hw)
        p1 = proj(tw)
        col = (255, 220, 75, 255) if nm == "Root" else (65, 245, 255, 245)
        draw.line([p0, p1], fill=(0, 0, 0, 180), width=5)
        draw.line([p0, p1], fill=col, width=3)
        r = 4 if nm == "Root" else 3
        draw.ellipse([p0[0]-r, p0[1]-r, p0[0]+r, p0[1]+r], fill=(255, 110, 90, 255), outline=(255, 255, 255, 255))
        draw.ellipse([p1[0]-2, p1[1]-2, p1[0]+2, p1[1]+2], fill=(255, 255, 140, 230))

    im.convert("RGB").save(tile_path)


def render_species_tiles(mesh_obj, arm_obj, actions, sid, tile_size=320):
    os.makedirs(TEMP_TILE_DIR, exist_ok=True)
    cam_obj = setup_qa_scene(mesh_obj, arm_obj, tile_size=tile_size)
    sc = bpy.context.scene
    tile_paths = []

    for col_label, clip_key, frame in QA_COLS:
        out_p = os.path.join(TEMP_TILE_DIR, f"{sid}_{col_label.replace(' ', '_')}.png")
        if clip_key == "XRAY":
            arm_obj.animation_data.action = None
            reset_pose(arm_obj)
            bpy.context.view_layer.update()
        else:
            arm_obj.animation_data.action = actions[clip_key]
            sc.frame_set(frame)
            bpy.context.view_layer.update()
        sc.render.filepath = out_p
        bpy.ops.render.render(write_still=True)
        if clip_key == "XRAY":
            draw_skeleton_overlay(out_p, arm_obj, cam_obj, tile_size=tile_size)
        tile_paths.append(out_p)

    # Restore NLA state cleanly
    arm_obj.animation_data.action = None
    reset_pose(arm_obj)
    return tile_paths


def assemble_qa_sheet(all_tiles, report_rows, tile_size=320):
    n_rows = len(report_rows)
    n_cols = len(QA_COLS)
    header_h = 54
    col_lbl_h = 30
    row_lbl_w = 220
    pad = 6

    w = row_lbl_w + n_cols * (tile_size + pad) + pad
    h = header_h + col_lbl_h + n_rows * (tile_size + pad) + pad
    canvas = Image.new("RGB", (w, h), (15, 19, 28))
    draw = ImageDraw.Draw(canvas)

    font_path = "/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf"
    font_title = ImageFont.truetype(font_path, 22)
    font_hdr = ImageFont.truetype(font_path, 15)
    font_sub = ImageFont.truetype(font_path, 12)

    draw.text((18, 15), "MAP 4 MONSTERS — BATCH C RIG & 8-CLIP ANIMATION QA SHEET", fill=(120, 230, 255), font=font_title)

    # Column headers
    for ci, (col_lbl, _, fr) in enumerate(QA_COLS):
        x0 = row_lbl_w + pad + ci * (tile_size + pad)
        draw.rectangle([x0, header_h, x0 + tile_size, header_h + col_lbl_h - 3], fill=(28, 36, 52))
        txt = col_lbl if col_lbl == "Skeleton X-Ray" else f"{col_lbl} (F{fr})"
        draw.text((x0 + 10, header_h + 6), txt, fill=(225, 238, 255), font=font_hdr)

    for ri, row in enumerate(report_rows):
        sid = row["id"]
        y0 = header_h + col_lbl_h + pad + ri * (tile_size + pad)
        draw.rectangle([pad, y0, row_lbl_w - 2, y0 + tile_size], fill=(22, 29, 44))
        draw.text((14, y0 + 22), row["label"].split("(")[0].strip(), fill=(255, 224, 130), font=font_hdr)
        draw.text((14, y0 + 48), sid, fill=(140, 200, 255), font=font_sub)
        stats = [
            f"Bones: {row['bones']}",
            f"Tris: {row['tris']:,}",
            f"FBX: {row['fbx_kb']:.0f} KB",
            f"Idle seam: {row['rt_seams']['Idle']:.2e}",
            f"Walk seam: {row['rt_seams']['Walk']:.2e}",
            f"Emissive lit: {row['emissive_pct']:.1f}%",
            f"Max inf: {row['max_inf']} (unw=0)",
        ]
        for k, s in enumerate(stats):
            draw.text((14, y0 + 82 + k * 22), s, fill=(200, 215, 232), font=font_sub)

        for ci, tpath in enumerate(all_tiles[sid]):
            x0 = row_lbl_w + pad + ci * (tile_size + pad)
            tile = Image.open(tpath).convert("RGB")
            canvas.paste(tile, (x0, y0))

    os.makedirs(os.path.dirname(QA_SHEET_PATH), exist_ok=True)
    canvas.save(QA_SHEET_PATH, format="PNG", optimize=True)
    print(f"\n[QA] Saved contact sheet -> {QA_SHEET_PATH} ({canvas.size[0]}x{canvas.size[1]})")


# ---------------------------------------------------------------------------
# Main Pipeline
# ---------------------------------------------------------------------------
def parse_args():
    argv = sys.argv
    if "--" in argv:
        argv = argv[argv.index("--") + 1:]
    else:
        argv = []
    ap = argparse.ArgumentParser()
    ap.add_argument("--only", type=str, default=None)
    ap.add_argument("--skip-qa", action="store_true")
    return ap.parse_args(argv)


def main():
    t0 = time.time()
    args = parse_args()
    used_guids = collect_existing_guids()
    print(f"[INIT] Collected {len(used_guids)} existing Unity asset GUIDs")

    targets = [s for s in SPECIES_LIST if (args.only is None or s["id"] == args.only)]
    assert targets, f"No species matched --only={args.only}"

    report_rows = []
    all_tiles = {}

    for spec in targets:
        sid = spec["id"]
        print(f"\n=== Processing {sid} (zip {spec['zip']} [{spec['fmt'].upper()}]) ===")
        mesh_obj, src_dir = import_raw_model(spec)
        tex_paths, em_pct = extract_and_save_textures(spec, src_dir)
        tris, verts = decimate_mesh(mesh_obj, TARGET_TRIS)
        rebuild_pbr_material(mesh_obj, spec, tex_paths)

        arm_obj, bone_defs, regions = create_armature(spec, verts)
        max_inf, unw, used_auto = skin_mesh(mesh_obj, arm_obj, bone_defs, regions, sid)
        actions, author_seams = build_nla_animations(arm_obj, sid)

        if not args.skip_qa:
            print(f"  [QA] Rendering 7 pose tiles for {sid}...")
            all_tiles[sid] = render_species_tiles(mesh_obj, arm_obj, actions, sid, tile_size=320)

        fbx_path, fbx_bytes = export_fbx(mesh_obj, arm_obj, sid)
        verified_takes, rt_bones, rt_seams = roundtrip_verify_fbx(fbx_path, sid, len(bone_defs))

        # Write all 4 texture .png.meta + .fbx.meta with verified unique GUIDs
        tex_guids = {}
        for kind, pth in tex_paths.items():
            tex_guids[kind] = write_texture_meta(pth, kind, used_guids)
        fbx_guid = write_fbx_meta(fbx_path, sid, verified_takes, used_guids)

        report_rows.append({
            "id": sid,
            "label": spec["label"],
            "zip": spec["zip"],
            "format": spec["fmt"],
            "bones": rt_bones,
            "tris": tris,
            "fbx_bytes": fbx_bytes,
            "fbx_kb": fbx_bytes / 1024.0,
            "fbx_guid": fbx_guid,
            "tex_guids": tex_guids,
            "emissive_pct": em_pct,
            "max_inf": max_inf,
            "unweighted": unw,
            "used_auto_skin": used_auto,
            "author_seams": author_seams,
            "rt_seams": rt_seams,
            "takes": verified_takes,
        })

    if not args.skip_qa and all_tiles:
        assemble_qa_sheet(all_tiles, report_rows, tile_size=320)

    os.makedirs(os.path.dirname(REPORT_JSON), exist_ok=True)
    with open(REPORT_JSON, "w", encoding="utf-8") as f:
        json.dump(report_rows, f, indent=2)

    print(f"\n=== BATCH C COMPLETE in {time.time() - t0:.1f}s | report -> {REPORT_JSON} ===")


if __name__ == "__main__":
    main()
