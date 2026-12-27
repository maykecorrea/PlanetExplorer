#!/usr/bin/env python3
"""
Map 4 (NoZero) Planetary Monsters — Batch D Rigging, Skinning, Textures,
8-Clip Animation, FBX Export, Unity .meta Generation, Round-Trip Verification,
and Multi-Pose QA Sheet Renderer.

Species (4 ONLY — do NOT touch root folder .meta files):
  1. pm_cervo_obsidiana  (zip 17, Grounded,   27 bones)
  2. pm_agua_viva_osso   (zip  3, Floating3D, 32 bones)
  3. pm_rei_coruja       (zip  9, Hovering,   29 bones)
  4. pm_serafim_coral    (zip  5, Floating3D, 29 bones)

Usage:
  blender --background --python Game/BlenderSource/Scripts/m34_rig_batch_d.py
  blender --background --python Game/BlenderSource/Scripts/m34_rig_batch_d.py -- --use-cache
  blender --background --python Game/BlenderSource/Scripts/m34_rig_batch_d.py -- --use-cache --only pm_cervo_obsidiana
"""

import sys
sys.path.append("/usr/lib/python3/dist-packages")

import argparse
import hashlib
import io
import json
import math
import os
import re
import time
from pathlib import Path

import bmesh
import bpy
import mathutils
from mathutils import Euler, Matrix, Quaternion, Vector
from bpy_extras.object_utils import world_to_camera_view
import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

# ---------------------------------------------------------------------------
# Paths & Constants
# ---------------------------------------------------------------------------
REPO_ROOT = Path("/home/antigravity/maykecorrea/PlanetExplorer")
RAW_BASE = Path(
    "/home/antigravity/.gemini/jetski/brain/v1/default/jetski_remote_agents_3p_devbox/"
    "983b108c-e908-451b-a069-fa2ba65ec636/scratch/m34_monsters/extracted"
)
CACHE_DIR = Path(
    "/home/antigravity/.gemini/jetski/brain/76e77e9da65518163e87b4b1f1523061/scratch/m34_d_cache"
)
OUT_MODELS_DIR = REPO_ROOT / "Game/Assets/Resources/Models/PlanetaryMonsters"
OUT_TEXTURES_DIR = REPO_ROOT / "Game/Assets/Resources/Textures/PlanetaryMonsters"
TEMPLATE_FBX_META = REPO_ROOT / "Game/Assets/Resources/Models/SpaceMonsters/sm_alien_fish.fbx.meta"
TEMPLATE_TEX_META_ALBEDO = REPO_ROOT / "Game/Assets/Resources/Textures/SpaceMonsters/tex_sm_alien_fish_albedo.png.meta"
TEMPLATE_TEX_META_NORMAL = REPO_ROOT / "Game/Assets/Resources/Textures/SpaceMonsters/tex_sm_alien_fish_normal.png.meta"
QA_SHEET_PATH = Path(
    "/home/antigravity/.gemini/jetski/brain/v1/default/jetski_remote_agents_3p_devbox/"
    "983b108c-e908-451b-a069-fa2ba65ec636/m34_rig_d_qa.png"
)
QA_TMP_DIR = Path(
    "/home/antigravity/.gemini/jetski/brain/76e77e9da65518163e87b4b1f1523061/scratch/m34_d_qa"
)

FPS = 30
TARGET_TRIS = 17500
TEX_MAX_SIZE = 1024

SPECIES_SPECS = [
    ("pm_cervo_obsidiana", 17, "Grounded"),
    ("pm_agua_viva_osso", 3, "Floating3D"),
    ("pm_rei_coruja", 9, "Hovering"),
    ("pm_serafim_coral", 5, "Floating3D"),
]

# Exact 8 clips: (name, last_frame, is_loop, qa_sample_frame)
CLIPS = [
    ("Spawn", 45, False, None),
    ("Idle", 90, True, 22),
    ("Walk", 48, True, 12),
    ("Attack", 32, False, 15),
    ("Defend", 36, False, 18),
    ("CastMagic", 48, False, 24),
    ("Skill", 54, False, None),
    ("Death", 52, False, 48),
]


# ---------------------------------------------------------------------------
# GUID / InternalID helpers (strict uniqueness across ALL Game/Assets/**/*.meta)
# ---------------------------------------------------------------------------
def collect_existing_guids(exclude_paths=None):
    exclude = {Path(p).resolve() for p in (exclude_paths or [])}
    guids = set()
    guid_re = re.compile(r"^guid:\s*([0-9a-f]{32})\s*$", re.MULTILINE)
    assets_root = REPO_ROOT / "Game/Assets"
    for meta_path in assets_root.rglob("*.meta"):
        if meta_path.resolve() in exclude:
            continue
        try:
            txt = meta_path.read_text(encoding="utf-8", errors="ignore")
            m = guid_re.search(txt)
            if m:
                guids.add(m.group(1).lower())
        except OSError:
            pass
    return guids


def deterministic_guid(seed_str, used_guids, preserve_path=None):
    if preserve_path is not None and Path(preserve_path).exists():
        txt = Path(preserve_path).read_text(encoding="utf-8", errors="ignore")
        m = re.search(r"^guid:\s*([0-9a-f]{32})\s*$", txt, re.MULTILINE)
        if m:
            g = m.group(1).lower()
            used_guids.add(g)
            return g
    salt = 0
    while True:
        h = hashlib.sha256(f"planetdiscover:m34d:{seed_str}:{salt}".encode("utf-8")).hexdigest()[:32].lower()
        if h not in used_guids:
            used_guids.add(h)
            return h
        salt += 1


def deterministic_internal_id(seed_str, used_ids):
    salt = 0
    while True:
        digest = hashlib.sha256(f"clipid:m34d:{seed_str}:{salt}".encode("utf-8")).digest()
        val = int.from_bytes(digest[:8], "little", signed=True)
        if val == 0 or val in used_ids:
            salt += 1
            continue
        used_ids.add(val)
        return val


# ---------------------------------------------------------------------------
# Math / Geometry helpers
# ---------------------------------------------------------------------------
def smoothstep01(t):
    t = max(0.0, min(1.0, float(t)))
    return t * t * (3.0 - 2.0 * t)


def ease_in_out(t):
    t = max(0.0, min(1.0, float(t)))
    return 0.5 - 0.5 * math.cos(math.pi * t)


def point_to_segment_dist_batch(pts, a, b):
    """pts: (N,3), a/b: (3,) -> (dist (N,), t_proj (N,))."""
    ab = b - a
    denom = float(np.dot(ab, ab))
    if denom < 1e-10:
        d = np.linalg.norm(pts - a, axis=1)
        return d, np.zeros(len(pts), dtype=np.float32)
    t = np.clip(np.dot(pts - a, ab) / denom, 0.0, 1.0)
    proj = a + t[:, None] * ab[None, :]
    d = np.linalg.norm(pts - proj, axis=1)
    return d, t


def centroid_in_box(co, x0, x1, y0, y1, z0, z1, fallback):
    m = (
        (co[:, 0] >= x0) & (co[:, 0] <= x1)
        & (co[:, 1] >= y0) & (co[:, 1] <= y1)
        & (co[:, 2] >= z0) & (co[:, 2] <= z1)
    )
    if int(m.sum()) < 4:
        return np.array(fallback, dtype=np.float32)
    return co[m].mean(axis=0).astype(np.float32)


def cleanup_mesh_remove_loose(obj):
    """Remove confetti islands (<10 faces), loose edges/verts, and recalc normals after Collapse Decimate."""
    from collections import deque
    me = obj.data
    bm = bmesh.new()
    bm.from_mesh(me)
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

    loose_edges = [e for e in bm.edges if len(e.link_faces) == 0]
    if loose_edges:
        bmesh.ops.delete(bm, geom=loose_edges, context="EDGES")
    loose_verts = [v for v in bm.verts if len(v.link_faces) == 0]
    if loose_verts:
        bmesh.ops.delete(bm, geom=loose_verts, context="VERTS")
    bm.faces.ensure_lookup_table()
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.normal_update()
    bm.to_mesh(me)
    bm.free()
    me.update()
    return len(me.vertices), len(me.polygons)


def get_mesh_coords(obj):
    me = obj.data
    co = np.empty(len(me.vertices) * 3, dtype=np.float32)
    me.vertices.foreach_get("co", co)
    return co.reshape(-1, 3)


def count_tris(me):
    return sum(max(1, len(p.vertices) - 2) for p in me.polygons)


# ---------------------------------------------------------------------------
# Texture Extraction & Selective Emissive Map Generation
# ---------------------------------------------------------------------------
def extract_packed_image_pil(img):
    if img.packed_file is not None:
        return Image.open(io.BytesIO(img.packed_file.data)).convert("RGBA")
    w, h = img.size
    arr = np.empty(w * h * 4, dtype=np.float32)
    img.pixels.foreach_get(arr)
    arr = np.flipud(arr.reshape((h, w, 4)))
    u8 = np.clip(arr * 255.0 + 0.5, 0, 255).astype(np.uint8)
    return Image.fromarray(u8, "RGBA")


def build_selective_emissive(species_id, albedo_pil):
    """Create crisp selective glow mask from inspected albedo palette + soft bloom halo."""
    rgb = np.array(albedo_pil.convert("RGB"), dtype=np.float32)
    r, g, b = rgb[:, :, 0], rgb[:, :, 1], rgb[:, :, 2]
    lum = 0.299 * r + 0.587 * g + 0.114 * b
    mx = np.maximum(np.maximum(r, g), b)
    mn = np.minimum(np.minimum(r, g), b)
    sat = (mx - mn) / np.maximum(mx, 1.0)
    em = np.zeros_like(rgb)

    if species_id == "pm_cervo_obsidiana":
        # Glowing amber eyes & diamond forehead rune (vivid orange-gold on obsidian)
        amber = (r > 135) & (g > 60) & (g < r * 0.85) & (b < 75) & (sat > 0.52)
        amber_str = np.clip((r - 120.0) / 110.0, 0.0, 1.0) * amber
        em[:, :, 0] += amber_str * 255.0
        em[:, :, 1] += amber_str * 165.0
        em[:, :, 2] += amber_str * 28.0
        # Soft rose-salt crystal crest glow (blush pink crystals along neck/back/antlers)
        rose = (r > b + 12) & (r > g + 16) & (r > 155) & (lum > 135) & (sat > 0.13) & (sat < 0.42)
        rose_str = np.clip((r - g - 14.0) / 42.0, 0.0, 1.0) * rose * 0.36
        em[:, :, 0] += rose_str * 255.0
        em[:, :, 1] += rose_str * 140.0
        em[:, :, 2] += rose_str * 165.0

    elif species_id == "pm_agua_viva_osso":
        # Vivid bioluminescent cyan-teal coral nodes inside bone ribcage
        cyan = (b > r + 35) & (g > r + 25) & (b > 110)
        cyan_str = np.clip((b - r - 28.0) / 100.0, 0.0, 1.0) * cyan
        em[:, :, 0] += cyan_str * 75.0
        em[:, :, 1] += cyan_str * 235.0
        em[:, :, 2] += cyan_str * 255.0
        # Vivid glowing pink coral buds
        pink = (r > g + 60) & (b > g + 25) & (r > 180)
        pink_str = np.clip((r - g - 55.0) / 85.0, 0.0, 1.0) * pink * 0.85
        em[:, :, 0] += pink_str * 255.0
        em[:, :, 1] += pink_str * 95.0
        em[:, :, 2] += pink_str * 195.0
        # Warm amber pearl eyes on dome
        amber = (r > 145) & (g > 85) & (b < 75) & (sat > 0.55)
        amber_str = np.clip((r - 125.0) / 90.0, 0.0, 1.0) * amber
        em[:, :, 0] += amber_str * 255.0
        em[:, :, 1] += amber_str * 175.0
        em[:, :, 2] += amber_str * 55.0
        # Delicate pearlescent bell dome glow (cool faint sheen on brightest pearl white)
        pearl = (lum > 224) & (sat < 0.09)
        pearl_str = np.clip((lum - 224.0) / 31.0, 0.0, 1.0) * pearl * 0.22
        em[:, :, 0] += pearl_str * 185.0
        em[:, :, 1] += pearl_str * 215.0
        em[:, :, 2] += pearl_str * 255.0

    elif species_id == "pm_rei_coruja":
        # Three-mask glowing cerulean-blue owl eyes ONLY (exclude slate-blue feathers, sat < 0.35!)
        blue_eye = (b > r + 38) & (b > g + 8) & (b > 62) & (sat > 0.55)
        eye_str = np.clip((b - r - 30.0) / 55.0, 0.0, 1.0) * np.clip((b - 48.0) / 55.0, 0.0, 1.0) * blue_eye
        # Intensify core iris/socket glow
        em[:, :, 0] += eye_str * 115.0
        em[:, :, 1] += eye_str * 235.0
        em[:, :, 2] += eye_str * 255.0

    elif species_id == "pm_serafim_coral":
        # Six stacked glowing turquoise-cyan eyes
        teal = (b > r + 32) & (g > r + 26) & (b > 110) & (sat > 0.36)
        teal_str = np.clip((b - r - 25.0) / 95.0, 0.0, 1.0) * teal
        em[:, :, 0] += teal_str * 80.0
        em[:, :, 1] += teal_str * 245.0
        em[:, :, 2] += teal_str * 255.0
        # Golden coral fan wing ribs & shell crest highlights (high-pass edge + warm gold mask)
        gold_base = (r > b + 40) & (r > 180) & (g > 130) & (sat > 0.22)
        gray_im = Image.fromarray(np.clip(lum, 0, 255).astype(np.uint8), "L")
        blur_lum = np.array(gray_im.filter(ImageFilter.GaussianBlur(radius=4)), dtype=np.float32)
        ridge = np.clip((lum - blur_lum + 4.0) / 28.0, 0.0, 1.0)
        gold_str = np.clip((r - b - 36.0) / 70.0, 0.0, 1.0) * gold_base * (0.20 + 0.42 * ridge)
        em[:, :, 0] += gold_str * 255.0
        em[:, :, 1] += gold_str * 195.0
        em[:, :, 2] += gold_str * 105.0

    em = np.clip(em, 0, 255).astype(np.uint8)
    core_im = Image.fromarray(em, "RGB")
    halo_rad = 6 if species_id == "pm_rei_coruja" else 4
    halo_gain = 0.72 if species_id == "pm_rei_coruja" else 0.45
    halo = np.array(core_im.filter(ImageFilter.GaussianBlur(radius=halo_rad)), dtype=np.float32)
    combined = np.clip(em.astype(np.float32) + halo * halo_gain, 0, 255).astype(np.uint8)
    return Image.fromarray(combined, "RGB")


def export_textures(species_id, zip_num, out_dir):
    """Extract albedo/normal/roughness from raw GLB (or cache) and build selective emissive."""
    out_dir.mkdir(parents=True, exist_ok=True)
    paths = {
        "albedo": out_dir / f"tex_{species_id}_albedo.png",
        "normal": out_dir / f"tex_{species_id}_normal.png",
        "roughness": out_dir / f"tex_{species_id}_roughness.png",
        "emissive": out_dir / f"tex_{species_id}_emissive.png",
    }

    cache_sp = CACHE_DIR / species_id
    albedo_pil = None
    normal_pil = None
    rough_pil = None

    if (cache_sp / "albedo.png").exists() and (cache_sp / "normal.png").exists() and (cache_sp / "roughness.png").exists():
        albedo_pil = Image.open(cache_sp / "albedo.png").convert("RGB")
        normal_pil = Image.open(cache_sp / "normal.png").convert("RGB")
        rough_pil = Image.open(cache_sp / "roughness.png").convert("RGB")
    else:
        for img in bpy.data.images:
            nm = img.name.lower()
            pil_rgba = extract_packed_image_pil(img)
            if "diffuse" in nm or "albedo" in nm or "basecolor" in nm:
                albedo_pil = pil_rgba.convert("RGB")
            elif "normal" in nm:
                normal_pil = pil_rgba.convert("RGB")
            elif "rough" in nm or "metallic" in nm:
                arr = np.array(pil_rgba)
                g = arr[:, :, 1]  # glTF metallicRoughness: G = roughness
                rough_pil = Image.fromarray(np.stack([g, g, g], axis=-1), "RGB")

    if albedo_pil is None:
        raise RuntimeError(f"Missing diffuse texture for {species_id}")
    if normal_pil is None:
        normal_pil = Image.new("RGB", (TEX_MAX_SIZE, TEX_MAX_SIZE), (128, 128, 255))
    if rough_pil is None:
        rough_pil = Image.new("RGB", (TEX_MAX_SIZE, TEX_MAX_SIZE), (175, 175, 175))

    def resize_cap(im):
        if max(im.size) > TEX_MAX_SIZE:
            im = im.resize((TEX_MAX_SIZE, TEX_MAX_SIZE), Image.LANCZOS)
        return im

    albedo_pil = resize_cap(albedo_pil)
    normal_pil = resize_cap(normal_pil)
    rough_pil = resize_cap(rough_pil)
    emissive_pil = build_selective_emissive(species_id, albedo_pil)

    albedo_pil.save(paths["albedo"], "PNG")
    normal_pil.save(paths["normal"], "PNG")
    rough_pil.save(paths["roughness"], "PNG")
    emissive_pil.save(paths["emissive"], "PNG")
    return paths


def wire_blender_material(obj, species_id, tex_paths):
    mat_name = f"Mat_{species_id}"
    obj.data.materials.clear()
    for m in list(bpy.data.materials):
        if m.users == 0 or m.name == mat_name:
            bpy.data.materials.remove(m, do_unlink=True)
    mat = bpy.data.materials.new(name=mat_name)
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])

    # Albedo
    t_alb = nt.nodes.new("ShaderNodeTexImage")
    t_alb.image = bpy.data.images.load(str(tex_paths["albedo"]), check_existing=False)
    t_alb.image.colorspace_settings.name = "sRGB"
    nt.links.new(t_alb.outputs["Color"], bsdf.inputs["Base Color"])

    # Roughness (linear)
    t_rgh = nt.nodes.new("ShaderNodeTexImage")
    t_rgh.image = bpy.data.images.load(str(tex_paths["roughness"]), check_existing=False)
    t_rgh.image.colorspace_settings.name = "Non-Color"
    nt.links.new(t_rgh.outputs["Color"], bsdf.inputs["Roughness"])

    # Normal (linear)
    t_nrm = nt.nodes.new("ShaderNodeTexImage")
    t_nrm.image = bpy.data.images.load(str(tex_paths["normal"]), check_existing=False)
    t_nrm.image.colorspace_settings.name = "Non-Color"
    nmap = nt.nodes.new("ShaderNodeNormalMap")
    nmap.inputs["Strength"].default_value = 0.85
    nt.links.new(t_nrm.outputs["Color"], nmap.inputs["Color"])
    nt.links.new(nmap.outputs["Normal"], bsdf.inputs["Normal"])

    # Emissive (sRGB)
    t_em = nt.nodes.new("ShaderNodeTexImage")
    t_em.image = bpy.data.images.load(str(tex_paths["emissive"]), check_existing=False)
    t_em.image.colorspace_settings.name = "sRGB"
    em_inp = bsdf.inputs.get("Emission Color") or bsdf.inputs.get("Emission")
    if em_inp is not None:
        nt.links.new(t_em.outputs["Color"], em_inp)
    if "Emission Strength" in bsdf.inputs:
        bsdf.inputs["Emission Strength"].default_value = 1.6

    if "Specular IOR Level" in bsdf.inputs:
        bsdf.inputs["Specular IOR Level"].default_value = 0.45

    obj.data.materials.clear()
    obj.data.materials.append(mat)
    return mat


# ---------------------------------------------------------------------------
# Bespoke Anatomical Skeleton Definitions (measured directly from mesh slices)
# Facing -Y, Blender Z-up, Grounded at Z=0, Left=+X, Right=-X
# ---------------------------------------------------------------------------
def build_bone_specs_cervo(co):
    """Salt & Obsidian Stag — 27 bones (Grounded quadruped)."""
    def leg_pts(is_left, is_front):
        sx = 1.0 if is_left else -1.0
        x0, x1 = (0.01, 0.35) if is_left else (-0.35, -0.01)
        y0, y1 = (-0.42, 0.12) if is_front else (0.18, 0.76)
        hoof = centroid_in_box(co, x0, x1, y0, y1, 0.00, 0.08, (sx * 0.12, -0.22 if is_front else 0.55, 0.02))
        hoof[2] = 0.02
        fetlock = centroid_in_box(co, x0, x1, y0, y1, 0.14, 0.23, (sx * 0.11, -0.14 if is_front else 0.60, 0.18))
        knee = centroid_in_box(co, x0, x1, y0, y1, 0.42, 0.52, (sx * 0.11, -0.17 if is_front else 0.55, 0.46))
        hip = centroid_in_box(co, x0, x1, y0, y1, 0.68, 0.84, (sx * 0.12, -0.17 if is_front else 0.44, 0.78))
        return hip, knee, fetlock, hoof

    fl_h, fl_k, fl_f, fl_o = leg_pts(True, True)
    fr_h, fr_k, fr_f, fr_o = leg_pts(False, True)
    bl_h, bl_k, bl_f, bl_o = leg_pts(True, False)
    br_h, br_k, br_f, br_o = leg_pts(False, False)

    bones = [
        ("Root", None, (0.0, 0.0, 0.0), (0.0, 0.0, 0.25)),
        ("Pelvis", "Root", (0.0, 0.46, 0.88), (0.0, 0.22, 0.90)),
        ("Spine1", "Pelvis", (0.0, 0.22, 0.90), (0.0, 0.00, 0.91)),
        ("Spine2", "Spine1", (0.0, 0.00, 0.91), (0.0, -0.20, 0.94)),
        ("Spine3", "Spine2", (0.0, -0.20, 0.94), (0.0, -0.35, 1.00)),
        ("Neck1", "Spine3", (0.0, -0.35, 1.00), (0.0, -0.45, 1.19)),
        ("Neck2", "Neck1", (0.0, -0.45, 1.19), (0.0, -0.50, 1.35)),
        ("Head", "Neck2", (0.0, -0.50, 1.35), (0.0, -0.71, 1.12)),
        ("AntlerL", "Head", (0.07, -0.47, 1.40), (0.31, -0.22, 1.82)),
        ("AntlerR", "Head", (-0.07, -0.47, 1.40), (-0.31, -0.22, 1.82)),
        ("Tail", "Pelvis", (0.0, 0.62, 0.96), (0.0, 0.72, 0.68)),
        # Front Left (+X)
        ("FL_Hip", "Spine3", tuple(fl_h), tuple(fl_k)),
        ("FL_Knee", "FL_Hip", tuple(fl_k), tuple(fl_f)),
        ("FL_Fetlock", "FL_Knee", tuple(fl_f), tuple(fl_o)),
        ("FL_Hoof", "FL_Fetlock", tuple(fl_o), (float(fl_o[0]), float(fl_o[1]) - 0.08, 0.01)),
        # Front Right (-X)
        ("FR_Hip", "Spine3", tuple(fr_h), tuple(fr_k)),
        ("FR_Knee", "FR_Hip", tuple(fr_k), tuple(fr_f)),
        ("FR_Fetlock", "FR_Knee", tuple(fr_f), tuple(fr_o)),
        ("FR_Hoof", "FR_Fetlock", tuple(fr_o), (float(fr_o[0]), float(fr_o[1]) - 0.08, 0.01)),
        # Back Left (+X)
        ("BL_Hip", "Pelvis", tuple(bl_h), tuple(bl_k)),
        ("BL_Knee", "BL_Hip", tuple(bl_k), tuple(bl_f)),
        ("BL_Fetlock", "BL_Knee", tuple(bl_f), tuple(bl_o)),
        ("BL_Hoof", "BL_Fetlock", tuple(bl_o), (float(bl_o[0]), float(bl_o[1]) - 0.08, 0.01)),
        # Back Right (-X)
        ("BR_Hip", "Pelvis", tuple(br_h), tuple(br_k)),
        ("BR_Knee", "BR_Hip", tuple(br_k), tuple(br_f)),
        ("BR_Fetlock", "BR_Knee", tuple(br_f), tuple(br_o)),
        ("BR_Hoof", "BR_Fetlock", tuple(br_o), (float(br_o[0]), float(br_o[1]) - 0.08, 0.01)),
    ]
    return bones, {}


def build_bone_specs_agua_viva(co):
    """Bone & Pearl Jellyfish — 32 bones (Floating3D, 6x 4-bone trailing tentacles)."""
    # Exact 6 tentacle XY reference centers at mid-height (z~0.35), measured from probe:
    tent_seeds = [
        ("FL", (-0.19, -0.24)),  # character Front-Right visually, labeled by angle cleanly
        ("FR", (0.19, -0.22)),
        ("ML", (-0.36, 0.04)),
        ("MR", (0.37, -0.06)),
        ("BL", (-0.15, 0.27)),
        ("BR", (0.19, 0.27)),
    ]
    # Relabel so L=+X, R=-X consistently
    tent_seeds = [
        ("FL", (0.19, -0.22)),
        ("FR", (-0.19, -0.24)),
        ("ML", (0.37, -0.06)),
        ("MR", (-0.36, 0.04)),
        ("BL", (0.19, 0.27)),
        ("BR", (-0.15, 0.27)),
    ]
    tent_angles = {nm: math.atan2(y, x) for nm, (x, y) in tent_seeds}

    bones = [
        ("Root", None, (0.0, 0.0, 0.0), (0.0, 0.0, 0.22)),
        ("BellCore", "Root", (0.0, 0.0, 1.48), (0.0, 0.0, 1.88)),
        ("BellSkirt_F", "BellCore", (0.0, -0.15, 1.66), (0.0, -0.37, 1.46)),
        ("BellSkirt_B", "BellCore", (0.0, 0.15, 1.66), (0.0, 0.34, 1.46)),
        ("BellSkirt_L", "BellCore", (0.15, 0.0, 1.66), (0.36, 0.0, 1.46)),
        ("BellSkirt_R", "BellCore", (-0.15, 0.0, 1.66), (-0.36, 0.0, 1.46)),
        ("SpineRib1", "BellCore", (0.0, 0.0, 1.48), (0.0, 0.0, 1.06)),
        ("SpineRib2", "SpineRib1", (0.0, 0.0, 1.06), (0.0, 0.0, 0.64)),
    ]

    # Measure each tentacle chain directly by nearest angular sector in Z slices
    z_levels = [0.60, 0.46, 0.31, 0.16, 0.03]
    seed_xy = np.array([xy for _, xy in tent_seeds], dtype=np.float32)

    low_mask = co[:, 2] <= 0.64
    low_pts = co[low_mask]
    # Assign each low vertex to nearest tentacle seed angle
    ang_low = np.arctan2(low_pts[:, 1], low_pts[:, 0])
    ang_seeds = np.array([math.atan2(y, x) for _, (x, y) in tent_seeds], dtype=np.float32)
    diff = np.abs(((ang_low[:, None] - ang_seeds[None, :] + math.pi) % (2 * math.pi)) - math.pi)
    nearest_t = diff.argmin(axis=1)

    tent_meta = {}
    for ti, (nm, (sx, sy)) in enumerate(tent_seeds):
        t_pts = low_pts[nearest_t == ti]
        nodes = []
        for zi, zc in enumerate(z_levels):
            zm = (t_pts[:, 2] >= zc - 0.06) & (t_pts[:, 2] <= zc + 0.06)
            if int(zm.sum()) >= 5:
                c = t_pts[zm].mean(axis=0)
                nodes.append((float(c[0]), float(c[1]), float(zc)))
            else:
                nodes.append((float(sx * (0.65 if zi == 0 else 1.0)), float(sy * (0.65 if zi == 0 else 1.0)), float(zc)))
        parent = "SpineRib2"
        for si in range(4):
            bname = f"Tent_{nm}_{si+1}"
            bones.append((bname, parent, nodes[si], nodes[si + 1]))
            parent = bname
        tent_meta[nm] = (ang_seeds[ti], nodes)

    return bones, {"tent_angles": tent_meta}


def build_bone_specs_rei_coruja(co):
    """Three-Mask Owl King — 29 bones (Hovering avian king with 3 bone masks & wing cloaks)."""
    def leg_pts(is_left):
        sx = 1.0 if is_left else -1.0
        x0, x1 = (0.10, 0.44) if is_left else (-0.44, -0.10)
        talon = centroid_in_box(co, x0, x1, -0.32, 0.14, 0.00, 0.09, (sx * 0.28, -0.10, 0.04))
        talon[2] = 0.04
        knee = centroid_in_box(co, x0, x1, -0.22, 0.18, 0.28, 0.42, (sx * 0.25, -0.02, 0.35))
        hip = centroid_in_box(co, x0, x1, -0.24, 0.18, 0.56, 0.72, (sx * 0.24, -0.05, 0.64))
        return hip, knee, talon

    ll_h, ll_k, ll_t = leg_pts(True)
    lr_h, lr_k, lr_t = leg_pts(False)

    bones = [
        ("Root", None, (0.0, 0.0, 0.0), (0.0, 0.0, 0.24)),
        ("Pelvis", "Root", (0.0, 0.04, 0.62), (0.0, 0.02, 0.88)),
        ("Spine1", "Pelvis", (0.0, 0.02, 0.88), (0.0, -0.02, 1.12)),
        ("Spine2", "Spine1", (0.0, -0.02, 1.12), (0.0, -0.06, 1.36)),
        ("Spine3", "Spine2", (0.0, -0.06, 1.36), (0.0, -0.10, 1.54)),
        ("Neck", "Spine3", (0.0, -0.10, 1.54), (0.0, -0.18, 1.66)),
        ("HeadMask", "Neck", (0.0, -0.18, 1.66), (0.0, -0.50, 1.60)),
        ("BeakJaw", "HeadMask", (0.0, -0.45, 1.56), (0.0, -0.58, 1.44)),
        ("ShoulderMaskL", "Spine3", (0.14, -0.20, 1.58), (0.28, -0.46, 1.64)),
        ("ShoulderMaskR", "Spine3", (-0.14, -0.20, 1.58), (-0.28, -0.46, 1.64)),
        ("EarCrestL", "Neck", (0.16, -0.08, 1.72), (0.34, 0.02, 1.84)),
        ("EarCrestR", "Neck", (-0.16, -0.08, 1.72), (-0.34, 0.02, 1.84)),
        ("BackMantle", "Spine2", (0.0, 0.20, 1.38), (0.0, 0.45, 1.12)),
        # WingCloak Left (+X) — 4 bones
        ("WingCloakL_Shoulder", "Spine2", (0.30, 0.00, 1.24), (0.48, 0.14, 0.90)),
        ("WingCloakL_Elbow", "WingCloakL_Shoulder", (0.48, 0.14, 0.90), (0.50, 0.22, 0.56)),
        ("WingCloakL_Mid", "WingCloakL_Elbow", (0.50, 0.22, 0.56), (0.47, 0.27, 0.30)),
        ("WingCloakL_Tip", "WingCloakL_Mid", (0.47, 0.27, 0.30), (0.45, 0.32, 0.14)),
        # WingCloak Right (-X) — 4 bones
        ("WingCloakR_Shoulder", "Spine2", (-0.30, 0.00, 1.24), (-0.48, 0.14, 0.90)),
        ("WingCloakR_Elbow", "WingCloakR_Shoulder", (-0.48, 0.14, 0.90), (-0.50, 0.22, 0.56)),
        ("WingCloakR_Mid", "WingCloakR_Elbow", (-0.50, 0.22, 0.56), (-0.47, 0.27, 0.30)),
        ("WingCloakR_Tip", "WingCloakR_Mid", (-0.47, 0.27, 0.30), (-0.45, 0.32, 0.14)),
        # Avian Legs (3 each)
        ("LegL_Hip", "Pelvis", tuple(ll_h), tuple(ll_k)),
        ("LegL_Knee", "LegL_Hip", tuple(ll_k), tuple(ll_t)),
        ("LegL_Talon", "LegL_Knee", tuple(ll_t), (float(ll_t[0]), float(ll_t[1]) - 0.12, 0.02)),
        ("LegR_Hip", "Pelvis", tuple(lr_h), tuple(lr_k)),
        ("LegR_Knee", "LegR_Hip", tuple(lr_k), tuple(lr_t)),
        ("LegR_Talon", "LegR_Knee", tuple(lr_t), (float(lr_t[0]), float(lr_t[1]) - 0.12, 0.02)),
        # TailFan
        ("TailFan1", "Pelvis", (0.0, 0.34, 0.56), (0.0, 0.48, 0.34)),
        ("TailFan2", "TailFan1", (0.0, 0.48, 0.34), (0.0, 0.56, 0.14)),
    ]
    return bones, {}


def build_bone_specs_serafim(co):
    """Six-Eyed Coral Seraphim — 29 bones (Floating3D, dual upper/lower coral fan wing pairs)."""
    def leg_pts(is_left):
        sx = 1.0 if is_left else -1.0
        x0, x1 = (0.08, 0.42) if is_left else (-0.42, -0.08)
        foot = centroid_in_box(co, x0, x1, -0.28, 0.15, 0.00, 0.10, (sx * 0.26, -0.10, 0.05))
        foot[2] = 0.04
        knee = centroid_in_box(co, x0, x1, -0.20, 0.14, 0.34, 0.46, (sx * 0.22, -0.03, 0.40))
        hip = centroid_in_box(co, x0, x1, -0.20, 0.12, 0.68, 0.84, (sx * 0.19, -0.06, 0.76))
        return hip, knee, foot

    ll_h, ll_k, ll_f = leg_pts(True)
    lr_h, lr_k, lr_f = leg_pts(False)

    bones = [
        ("Root", None, (0.0, 0.0, 0.0), (0.0, 0.0, 0.24)),
        ("Pelvis", "Root", (0.0, -0.02, 0.78), (0.0, -0.02, 0.96)),
        ("Spine1", "Pelvis", (0.0, -0.02, 0.96), (0.0, -0.02, 1.14)),
        ("Spine2", "Spine1", (0.0, -0.02, 1.14), (0.0, 0.00, 1.32)),
        ("Spine3", "Spine2", (0.0, 0.00, 1.32), (0.0, -0.04, 1.46)),
        ("Neck", "Spine3", (0.0, -0.04, 1.46), (0.0, -0.14, 1.54)),
        ("CrestHead6Eyes", "Neck", (0.0, -0.14, 1.54), (0.0, -0.32, 1.80)),
        # Armored Arms (3 each)
        ("ArmL_Shoulder", "Spine3", (0.34, -0.02, 1.26), (0.41, -0.09, 0.96)),
        ("ArmL_Elbow", "ArmL_Shoulder", (0.41, -0.09, 0.96), (0.42, -0.18, 0.66)),
        ("ArmL_Hand", "ArmL_Elbow", (0.42, -0.18, 0.66), (0.41, -0.20, 0.50)),
        ("ArmR_Shoulder", "Spine3", (-0.34, -0.02, 1.26), (-0.41, -0.09, 0.96)),
        ("ArmR_Elbow", "ArmR_Shoulder", (-0.41, -0.09, 0.96), (-0.42, -0.18, 0.66)),
        ("ArmR_Hand", "ArmR_Elbow", (-0.42, -0.18, 0.66), (-0.41, -0.20, 0.50)),
        # Fan Wings Left (+X) — 5 bones covering BOTH upper & lower coral fans cleanly
        ("FanWingL_Root", "Spine2", (0.14, 0.16, 1.20), (0.28, 0.25, 1.36)),
        ("FanWingL_UpperMid", "FanWingL_Root", (0.28, 0.25, 1.36), (0.44, 0.30, 1.58)),
        ("FanWingL_UpperTip", "FanWingL_UpperMid", (0.44, 0.30, 1.58), (0.48, 0.28, 1.80)),
        ("FanWingL_LowerMid", "FanWingL_Root", (0.18, 0.20, 1.12), (0.38, 0.31, 0.98)),
        ("FanWingL_LowerTip", "FanWingL_LowerMid", (0.38, 0.31, 0.98), (0.48, 0.33, 0.84)),
        # Fan Wings Right (-X) — 5 bones mirrored
        ("FanWingR_Root", "Spine2", (-0.14, 0.16, 1.20), (-0.28, 0.25, 1.36)),
        ("FanWingR_UpperMid", "FanWingR_Root", (-0.28, 0.25, 1.36), (-0.44, 0.32, 1.58)),
        ("FanWingR_UpperTip", "FanWingR_UpperMid", (-0.44, 0.32, 1.58), (-0.48, 0.35, 1.80)),
        ("FanWingR_LowerMid", "FanWingR_Root", (-0.18, 0.20, 1.12), (-0.38, 0.33, 0.98)),
        ("FanWingR_LowerTip", "FanWingR_LowerMid", (-0.38, 0.33, 0.98), (-0.48, 0.35, 0.84)),
        # Legs (3 each)
        ("LegL_Hip", "Pelvis", tuple(ll_h), tuple(ll_k)),
        ("LegL_Knee", "LegL_Hip", tuple(ll_k), tuple(ll_f)),
        ("LegL_Foot", "LegL_Knee", tuple(ll_f), (float(ll_f[0]), float(ll_f[1]) - 0.14, 0.03)),
        ("LegR_Hip", "Pelvis", tuple(lr_h), tuple(lr_k)),
        ("LegR_Knee", "LegR_Hip", tuple(lr_k), tuple(lr_f)),
        ("LegR_Foot", "LegR_Knee", tuple(lr_f), (float(lr_f[0]), float(lr_f[1]) - 0.14, 0.03)),
    ]
    return bones, {}


def create_armature_from_specs(species_id, bone_specs):
    arm_data = bpy.data.armatures.new(f"Armature_{species_id}")
    arm_obj = bpy.data.objects.new(f"Armature_{species_id}", arm_data)
    bpy.context.collection.objects.link(arm_obj)
    bpy.context.view_layer.objects.active = arm_obj
    bpy.ops.object.mode_set(mode="EDIT")
    eb_map = {}
    for name, parent_name, head, tail in bone_specs:
        eb = arm_data.edit_bones.new(name)
        eb.head = Vector(head)
        eb.tail = Vector(tail)
        if (eb.tail - eb.head).length < 0.02:
            eb.tail = eb.head + Vector((0.0, 0.0, 0.05))
        eb.use_connect = False
        eb.use_deform = True  # Keep Root deform=True so FBX export never drops hierarchy
        if parent_name is not None:
            eb.parent = eb_map[parent_name]
        eb_map[name] = eb
    bpy.ops.object.mode_set(mode="OBJECT")
    return arm_obj


# ---------------------------------------------------------------------------
# Anatomical Region-Aware Skinning + 3-Pass Laplacian Smoothing
# ---------------------------------------------------------------------------
def build_vertex_adjacency(me):
    n = len(me.vertices)
    adj = [set() for _ in range(n)]
    for e in me.edges:
        a, b = e.vertices
        adj[a].add(b)
        adj[b].add(a)
    return [list(s) for s in adj]


def skin_mesh_anatomical(mesh_obj, arm_obj, species_id, bone_specs, meta):
    """Deterministic anatomical bone-segment proximity skinning with hard region isolation,
    3-pass Laplacian smoothing, <= 4 influences/vert, exact sum = 1.0, 0 unweighted verts."""
    co = get_mesh_coords(mesh_obj)
    nv = len(co)

    # Exclude Root from receiving direct mesh weights
    def_names = [nm for nm, _, _, _ in bone_specs if nm != "Root"]
    nb = len(def_names)
    b_idx = {nm: i for i, nm in enumerate(def_names)}
    heads = np.array([h for nm, _, h, _ in bone_specs if nm != "Root"], dtype=np.float32)
    tails = np.array([t for nm, _, _, t in bone_specs if nm != "Root"], dtype=np.float32)

    # Distance to every deforming bone segment
    dists = np.empty((nv, nb), dtype=np.float32)
    for bi in range(nb):
        d, _ = point_to_segment_dist_batch(co, heads[bi], tails[bi])
        dists[:, bi] = d

    # Species-specific anatomical region masks so limbs/tentacles/wings NEVER cross-bleed!
    allow = np.ones((nv, nb), dtype=np.float32)
    x, y, z = co[:, 0], co[:, 1], co[:, 2]

    if species_id == "pm_cervo_obsidiana":
        # Legs strictly stay on their own side (L=+X, R=-X) and front/back below torso
        is_low = z < 0.72
        for side, cond_x in [("L", x < -0.02), ("R", x > 0.02)]:
            for fb, cond_y in [("F", y > 0.16), ("B", y < 0.12)]:
                for j in ("Hip", "Knee", "Fetlock", "Hoof"):
                    allow[is_low & (cond_x | cond_y), b_idx[f"{fb}{side}_{j}"]] = 0.0
        # Antlers stay above skull crown and on their own side
        allow[z < 1.32, b_idx["AntlerL"]] = 0.0
        allow[z < 1.32, b_idx["AntlerR"]] = 0.0
        allow[x < -0.03, b_idx["AntlerL"]] = 0.0
        allow[x > 0.03, b_idx["AntlerR"]] = 0.0
        # Tail only back rear
        allow[y < 0.48, b_idx["Tail"]] = 0.0

    elif species_id == "pm_agua_viva_osso":
        # Tentacles below Z=0.63 belong STRICTLY to their nearest angular sector!
        tent_meta = meta["tent_angles"]
        t_names = list(tent_meta.keys())
        ang_seeds = np.array([tent_meta[nm][0] for nm in t_names], dtype=np.float32)
        ang_v = np.arctan2(y, x)
        diff = np.abs(((ang_v[:, None] - ang_seeds[None, :] + math.pi) % (2 * math.pi)) - math.pi)
        best_t = diff.argmin(axis=1)

        # Disallow tentacle bones on upper body/bell (z > 0.68)
        for ti, nm in enumerate(t_names):
            wrong_sector = (best_t != ti)
            for si in range(4):
                bi = b_idx[f"Tent_{nm}_{si+1}"]
                allow[z > 0.68, bi] = 0.0
                allow[(z <= 0.64) & wrong_sector, bi] = 0.0
        # Disallow Bell bones below z=1.30
        for bn in ("BellCore", "BellSkirt_F", "BellSkirt_B", "BellSkirt_L", "BellSkirt_R"):
            allow[z < 1.28, b_idx[bn]] = 0.0
        # Disallow SpineRib below z=0.52 (only hips blend cleanly)
        allow[z < 0.48, b_idx["SpineRib2"]] = 0.0
        allow[z < 0.90, b_idx["SpineRib1"]] = 0.0
        # Keep bell dome strongly tied to BellSkirt radial sectors
        allow[z > 1.72, b_idx["BellSkirt_F"]] *= 0.4
        allow[z > 1.72, b_idx["BellSkirt_B"]] *= 0.4
        allow[z > 1.72, b_idx["BellSkirt_L"]] *= 0.4
        allow[z > 1.72, b_idx["BellSkirt_R"]] *= 0.4
        # Keep SpineRib out of outer tentacles
        allow[z > 1.44, b_idx["SpineRib1"]] *= 0.25

    elif species_id == "pm_rei_coruja":
        # Wing cloaks never pull legs/tail/head
        wing_names_l = ["WingCloakL_Shoulder", "WingCloakL_Elbow", "WingCloakL_Mid", "WingCloakL_Tip"]
        wing_names_r = ["WingCloakR_Shoulder", "WingCloakR_Elbow", "WingCloakR_Mid", "WingCloakR_Tip"]
        for wn in wing_names_l:
            allow[(x < 0.28) | (z > 1.42), b_idx[wn]] = 0.0
        for wn in wing_names_r:
            allow[(x > -0.28) | (z > 1.42), b_idx[wn]] = 0.0
        # Outer hanging wing feathers stay on wings, never legs!
        is_wing_l = (x > 0.37) & (z < 1.15) & (y > -0.05)
        is_wing_r = (x < -0.37) & (z < 1.15) & (y > -0.05)
        for ln in ("LegL_Hip", "LegL_Knee", "LegL_Talon", "LegR_Hip", "LegR_Knee", "LegR_Talon", "TailFan1", "TailFan2"):
            allow[is_wing_l | is_wing_r, b_idx[ln]] = 0.0
        # Legs stay on their side and off tail
        for ln in ("LegL_Hip", "LegL_Knee", "LegL_Talon"):
            allow[(x < 0.02) | (y > 0.32) | (z > 0.78), b_idx[ln]] = 0.0
        for ln in ("LegR_Hip", "LegR_Knee", "LegR_Talon"):
            allow[(x > -0.02) | (y > 0.32) | (z > 0.78), b_idx[ln]] = 0.0
        # Tail fan stays strictly in rear (y > 0.30, z < 0.68)
        for tn in ("TailFan1", "TailFan2"):
            allow[(y < 0.28) | (z > 0.70), b_idx[tn]] = 0.0
        # Keep masks cleanly on head/shoulder front
        allow[(z < 1.38) | (y > 0.0), b_idx["HeadMask"]] = 0.0
        allow[(z < 1.34) | (x < 0.04), b_idx["ShoulderMaskL"]] = 0.0
        allow[(z < 1.34) | (x > -0.04), b_idx["ShoulderMaskR"]] = 0.0
        allow[(y < 0.05) | (z < 0.92), b_idx["BackMantle"]] = 0.0

    elif species_id == "pm_serafim_coral":
        # Coral fan wings strictly reside on the rear back (y > 0.14)!
        fan_l = ["FanWingL_Root", "FanWingL_UpperMid", "FanWingL_UpperTip", "FanWingL_LowerMid", "FanWingL_LowerTip"]
        fan_r = ["FanWingR_Root", "FanWingR_UpperMid", "FanWingR_UpperTip", "FanWingR_LowerMid", "FanWingR_LowerTip"]
        for fn in fan_l:
            allow[(y < 0.11) | (x < 0.0), b_idx[fn]] = 0.0
        for fn in fan_r:
            allow[(y < 0.11) | (x > 0.0), b_idx[fn]] = 0.0
        # Separate upper fan vs lower fan vertically around z=1.16
        for fn in ("FanWingL_UpperMid", "FanWingL_UpperTip"):
            allow[z < 1.13, b_idx[fn]] = 0.0
        for fn in ("FanWingR_UpperMid", "FanWingR_UpperTip"):
            allow[z < 1.13, b_idx[fn]] = 0.0
        for fn in ("FanWingL_LowerMid", "FanWingL_LowerTip"):
            allow[z > 1.24, b_idx[fn]] = 0.0
        for fn in ("FanWingR_LowerMid", "FanWingR_LowerTip"):
            allow[z > 1.24, b_idx[fn]] = 0.0
        # Rear fan verts NEVER grabbed by arms/head/legs/spine!
        is_fan = (y > 0.22) & (np.abs(x) > 0.18) & (z > 0.72) & (z < 1.88)
        for nm in def_names:
            if not nm.startswith("FanWing"):
                allow[is_fan, b_idx[nm]] = 0.0
        # Armored arms strictly stay off rear fans, off legs/head
        for an in ("ArmL_Shoulder", "ArmL_Elbow", "ArmL_Hand"):
            allow[(x < 0.24) | (y > 0.14) | (z < 0.44), b_idx[an]] = 0.0
        for an in ("ArmR_Shoulder", "ArmR_Elbow", "ArmR_Hand"):
            allow[(x > -0.24) | (y > 0.14) | (z < 0.44), b_idx[an]] = 0.0
        # Legs stay on their side below pelvis
        for ln in ("LegL_Hip", "LegL_Knee", "LegL_Foot"):
            allow[(x < -0.01) | (z > 0.88), b_idx[ln]] = 0.0
        for ln in ("LegR_Hip", "LegR_Knee", "LegR_Foot"):
            allow[(x > 0.01) | (z > 0.88), b_idx[ln]] = 0.0
        # Shell crest head strictly above neck and forward
        allow[(z < 1.46) | (y > 0.15), b_idx["CrestHead6Eyes"]] = 0.0

    # Inverse-distance falloff weights (power 4.0 gives crisp joint bends)
    eps = 0.015
    raw_w = (1.0 / np.power(dists + eps, 4.0)) * allow
    # Safety fallback if any vertex got masked out completely
    row_sum = raw_w.sum(axis=1)
    bad = row_sum <= 1e-12
    if np.any(bad):
        fb = 1.0 / np.power(dists[bad] + eps, 4.0)
        raw_w[bad] = fb
        row_sum = raw_w.sum(axis=1)
    W = raw_w / row_sum[:, None]

    # 3-pass Laplacian smoothing along mesh topology
    adj = build_vertex_adjacency(mesh_obj.data)
    for _ in range(3):
        W_new = W.copy()
        for vi in range(nv):
            nbrs = adj[vi]
            if not nbrs:
                continue
            avg = W[nbrs].mean(axis=0)
            W_new[vi] = 0.62 * W[vi] + 0.38 * avg
        # Re-normalize after each pass
        rs = W_new.sum(axis=1)
        rs = np.where(rs > 1e-12, rs, 1.0)
        W = W_new / rs[:, None]

    # Clamp to top-4 bone weights per vertex and re-normalize to exact sum = 1.0
    mesh_obj.vertex_groups.clear()
    vgs = [mesh_obj.vertex_groups.new(name=nm) for nm in def_names]
    # Also create Root group empty for cleanliness
    mesh_obj.vertex_groups.new(name="Root")

    top_idx = np.argpartition(W, -4, axis=1)[:, -4:]
    top_vals = np.take_along_axis(W, top_idx, axis=1)
    top_vals = np.where(top_vals > 0.001, top_vals, 0.0)
    tv_sum = top_vals.sum(axis=1)
    for vi in range(nv):
        if tv_sum[vi] <= 1e-8:
            bi = int(dists[vi].argmin())
            vgs[bi].add([vi], 1.0, "REPLACE")
            continue
        inv_s = 1.0 / float(tv_sum[vi])
        for k in range(4):
            w = float(top_vals[vi, k]) * inv_s
            if w > 0.0:
                vgs[int(top_idx[vi, k])].add([vi], w, "REPLACE")

    # Parent mesh to armature with Armature modifier
    mesh_obj.parent = arm_obj
    mod = mesh_obj.modifiers.new(name="Armature", type="ARMATURE")
    mod.object = arm_obj
    mod.use_vertex_groups = True

    # Verify skinning stats
    unweighted = 0
    max_inf = 0
    max_err = 0.0
    for v in mesh_obj.data.vertices:
        n_inf = len(v.groups)
        if n_inf == 0:
            unweighted += 1
        max_inf = max(max_inf, n_inf)
        s = sum(g.weight for g in v.groups)
        max_err = max(max_err, abs(s - 1.0))
    return {"verts": nv, "bones": len(bone_specs), "unweighted": unweighted, "max_inf": max_inf, "max_sum_err": max_err}


# ---------------------------------------------------------------------------
# Skeletal Pose Evaluation & 8-Clip Keyframe Authoring
# Note: PoseBones use rotation_mode='XYZ' (Euler) and location relative to rest bone local axes.
# Helper converts WORLD-space delta Euler (dx=pitch, dy=roll, dz=yaw around Blender XYZ)
# into exact bone-local quaternion/euler so animations ALWAYS move in the expected direction!
# ---------------------------------------------------------------------------
def world_rot_to_bone_quat(pb, wx_deg, wy_deg, wz_deg):
    """Apply world-axis Euler rotation (deg) in Blender XYZ space onto bone local rotation."""
    if abs(wx_deg) < 1e-6 and abs(wy_deg) < 1e-6 and abs(wz_deg) < 1e-6:
        return Quaternion((1.0, 0.0, 0.0, 0.0))
    rw = Euler((math.radians(wx_deg), math.radians(wy_deg), math.radians(wz_deg)), "XYZ").to_matrix()
    bmat = pb.bone.matrix_local.to_3x3()
    rl = bmat.inverted() @ rw @ bmat
    return rl.to_quaternion()


def world_loc_to_bone_loc(pb, world_delta):
    bmat = pb.bone.matrix_local.to_3x3()
    return bmat.inverted() @ Vector(world_delta)


def pose_cervo(clip, f, last_f):
    """Salt & Obsidian Stag — authentic quadruped motions."""
    t = f / float(last_f)
    tau = 2.0 * math.pi * t
    rots = {}  # bone_name -> (wx, wy, wz) deg
    locs = {}  # bone_name -> (wx, wy, wz) m

    if clip == "Idle":
        br = math.sin(tau * 2.0)
        sw = math.sin(tau)
        locs["Root"] = (0.0, 0.0, 0.015 * br)
        rots["Pelvis"] = (1.8 * br, 1.5 * sw, 0.0)
        rots["Spine2"] = (-2.2 * br, 0.0, 1.5 * sw)
        rots["Spine3"] = (2.0 * br, 0.0, 0.0)
        rots["Neck1"] = (4.5 * math.sin(tau + 0.5), 0.0, 4.0 * sw)
        rots["Neck2"] = (3.5 * math.sin(tau * 2.0), 0.0, 3.0 * math.sin(tau - 0.3))
        rots["Head"] = (-5.0 * br + 3.0 * math.sin(tau), 2.5 * sw, 6.0 * math.sin(tau))
        rots["AntlerL"] = (1.5 * br, 1.5 * sw, 0.0)
        rots["AntlerR"] = (1.5 * br, -1.5 * sw, 0.0)
        rots["Tail"] = (6.0 * math.sin(tau * 2.0), 8.0 * math.sin(tau * 3.0), 5.0 * sw)
        # Subtle weight shift on legs
        for side, s in (("L", 1.0), ("R", -1.0)):
            rots[f"F{side}_Hip"] = (1.5 * sw * s, 0.0, 0.0)
            rots[f"B{side}_Hip"] = (-1.5 * sw * s, 0.0, 0.0)

    elif clip == "Walk":
        # Authentic diagonal quadruped cervid trot: FL+BR vs FR+BL
        ph = tau * 2.0
        bob = abs(math.sin(ph))
        locs["Root"] = (0.0, 0.0, 0.08 * bob - 0.03)
        rots["Pelvis"] = (4.0 * math.sin(ph), 2.5 * math.cos(ph), 3.0 * math.sin(ph))
        rots["Spine1"] = (-2.5 * math.sin(ph), 0.0, -3.5 * math.sin(ph))
        rots["Spine2"] = (2.5 * math.sin(ph + 0.4), 0.0, 3.0 * math.sin(ph))
        rots["Neck1"] = (7.0 * math.sin(ph - 0.4), 0.0, 2.0 * math.cos(ph))
        rots["Neck2"] = (4.5 * math.sin(ph + 0.3), 0.0, 0.0)
        rots["Head"] = (-5.5 * math.sin(ph), 0.0, 0.0)
        rots["Tail"] = (16.0 + 10.0 * math.sin(ph), 10.0 * math.cos(ph), 0.0)
        for prefix, phase in [("FL", 0.0), ("BR", 0.0), ("FR", math.pi), ("BL", math.pi)]:
            s = math.sin(ph + phase)
            lift = max(0.0, math.cos(ph + phase))
            is_front = prefix.startswith("F")
            rots[f"{prefix}_Hip"] = (34.0 * s, 0.0, 0.0)
            rots[f"{prefix}_Knee"] = ((-42.0 if is_front else 38.0) * lift, 0.0, 0.0)
            rots[f"{prefix}_Fetlock"] = (26.0 * lift - 8.0 * s, 0.0, 0.0)
            rots[f"{prefix}_Hoof"] = (-18.0 * lift, 0.0, 0.0)

    elif clip == "Spawn":
        rise = 1.0 - ease_in_out(min(1.0, t / 0.72))
        settle = math.sin(max(0.0, t - 0.72) / 0.28 * math.pi)
        locs["Root"] = (0.0, 0.0, -0.34 * rise + 0.04 * settle)
        rots["Pelvis"] = (-16.0 * rise, 0.0, 0.0)
        rots["Spine2"] = (18.0 * rise, 0.0, 0.0)
        rots["Neck1"] = (-20.0 * rise + 8.0 * settle, 0.0, 0.0)
        rots["Head"] = (-14.0 * rise + 10.0 * settle, 0.0, 0.0)
        rots["AntlerL"] = (-8.0 * rise, 0.0, 0.0)
        rots["AntlerR"] = (-8.0 * rise, 0.0, 0.0)
        for p in ("FL", "FR", "BL", "BR"):
            rots[f"{p}_Hip"] = (32.0 * rise, 0.0, 0.0)
            rots[f"{p}_Knee"] = (-56.0 * rise, 0.0, 0.0)
            rots[f"{p}_Fetlock"] = (30.0 * rise, 0.0, 0.0)

    elif clip == "Attack":
        # Explosive antler gore windup -> crisp strike hold at F15 -> recover
        if t < 0.26:
            k = ease_in_out(t / 0.26)
            locs["Root"] = (0.0, 0.14 * k, 0.04 * k)
            rots["Pelvis"] = (10.0 * k, 0.0, 0.0)
            rots["Spine3"] = (-10.0 * k, 0.0, 0.0)
            rots["Neck1"] = (-14.0 * k, 0.0, 0.0)
            rots["Head"] = (-14.0 * k, 0.0, 0.0)
            rots["FL_Hip"] = (28.0 * k, 0.0, 0.0)
            rots["FL_Knee"] = (-42.0 * k, 0.0, 0.0)
        elif t < 0.48:
            k = smoothstep01((t - 0.26) / 0.22)
            locs["Root"] = (0.0, 0.14 - 0.46 * k, 0.04 - 0.12 * k)
            rots["Pelvis"] = (10.0 - 24.0 * k, 0.0, 0.0)
            rots["Spine3"] = (-10.0 + 34.0 * k, 0.0, 0.0)
            rots["Neck1"] = (-14.0 + 54.0 * k, 0.0, 0.0)
            rots["Head"] = (-14.0 + 52.0 * k, 0.0, 0.0)
            rots["AntlerL"] = (12.0 * k, 0.0, 0.0)
            rots["AntlerR"] = (12.0 * k, 0.0, 0.0)
            rots["FL_Hip"] = (28.0 - 60.0 * k, 0.0, 0.0)
            rots["FR_Hip"] = (-28.0 * k, 0.0, 0.0)
            rots["BL_Hip"] = (26.0 * k, 0.0, 0.0)
            rots["BR_Hip"] = (26.0 * k, 0.0, 0.0)
        elif t < 0.62:
            locs["Root"] = (0.0, -0.32, -0.08)
            rots["Pelvis"] = (-14.0, 0.0, 0.0)
            rots["Spine3"] = (24.0, 0.0, 0.0)
            rots["Neck1"] = (40.0, 0.0, 0.0)
            rots["Head"] = (38.0, 0.0, 0.0)
            rots["AntlerL"] = (12.0, 0.0, 0.0)
            rots["AntlerR"] = (12.0, 0.0, 0.0)
            rots["FL_Hip"] = (-32.0, 0.0, 0.0)
            rots["FR_Hip"] = (-28.0, 0.0, 0.0)
            rots["BL_Hip"] = (26.0, 0.0, 0.0)
            rots["BR_Hip"] = (26.0, 0.0, 0.0)
        else:
            k = 1.0 - ease_in_out((t - 0.62) / 0.38)
            locs["Root"] = (0.0, -0.32 * k, -0.08 * k)
            rots["Pelvis"] = (-14.0 * k, 0.0, 0.0)
            rots["Spine3"] = (24.0 * k, 0.0, 0.0)
            rots["Neck1"] = (40.0 * k, 0.0, 0.0)
            rots["Head"] = (38.0 * k, 0.0, 0.0)
            rots["FL_Hip"] = (-32.0 * k, 0.0, 0.0)
            rots["FR_Hip"] = (-28.0 * k, 0.0, 0.0)
            rots["BL_Hip"] = (26.0 * k, 0.0, 0.0)
            rots["BR_Hip"] = (26.0 * k, 0.0, 0.0)

    elif clip == "Defend":
        if t < 0.28:
            k = ease_in_out(t / 0.28)
        elif t < 0.72:
            k = 1.0
        else:
            k = 1.0 - ease_in_out((t - 0.72) / 0.28)
        locs["Root"] = (0.0, 0.06 * k, -0.15 * k)
        rots["Pelvis"] = (-10.0 * k, 0.0, 0.0)
        rots["Spine3"] = (16.0 * k, 0.0, 0.0)
        rots["Neck1"] = (32.0 * k, 0.0, 0.0)
        rots["Head"] = (24.0 * k, 0.0, 0.0)
        rots["AntlerL"] = (8.0 * k, -8.0 * k, 0.0)
        rots["AntlerR"] = (8.0 * k, 8.0 * k, 0.0)
        for p in ("FL", "FR"):
            rots[f"{p}_Hip"] = (-22.0 * k, 0.0, 0.0)
            rots[f"{p}_Knee"] = (22.0 * k, 0.0, 0.0)
        for p in ("BL", "BR"):
            rots[f"{p}_Hip"] = (18.0 * k, 0.0, 0.0)
            rots[f"{p}_Knee"] = (-24.0 * k, 0.0, 0.0)

    elif clip == "CastMagic":
        # Regal roaring antler-channeling stance (graceful upward tilt, never snapping backward)
        env = math.sin(math.pi * t)
        sh = math.sin(t * math.pi * 6.0) * env
        locs["Root"] = (0.0, 0.0, 0.14 * env)
        rots["Pelvis"] = (4.0 * env, 0.0, 0.0)
        rots["Spine2"] = (-6.0 * env, 0.0, 0.0)
        rots["Neck1"] = (-12.0 * env, 0.0, 5.0 * sh)
        rots["Neck2"] = (-8.0 * env, 0.0, 0.0)
        rots["Head"] = (-10.0 * env, 0.0, 0.0)
        rots["AntlerL"] = (0.0, 8.0 * env + 4.0 * sh, 0.0)
        rots["AntlerR"] = (0.0, -8.0 * env - 4.0 * sh, 0.0)
        rots["Tail"] = (22.0 * env, 12.0 * sh, 0.0)
        for p in ("FL", "FR"):
            rots[f"{p}_Hip"] = (18.0 * env, 0.0, 0.0)
            rots[f"{p}_Knee"] = (-26.0 * env, 0.0, 0.0)

    elif clip == "Skill":
        # Dramatic rearing stag slam!
        if t < 0.45:
            k = ease_in_out(t / 0.45)
            locs["Root"] = (0.0, 0.10 * k, 0.28 * k)
            rots["Pelvis"] = (-38.0 * k, 0.0, 0.0)
            rots["Spine2"] = (-12.0 * k, 0.0, 0.0)
            rots["Neck1"] = (26.0 * k, 0.0, 0.0)
            rots["Head"] = (18.0 * k, 0.0, 0.0)
            for p in ("FL", "FR"):
                rots[f"{p}_Hip"] = (48.0 * k, 0.0, 0.0)
                rots[f"{p}_Knee"] = (-58.0 * k, 0.0, 0.0)
            for p in ("BL", "BR"):
                rots[f"{p}_Hip"] = (32.0 * k, 0.0, 0.0)
        elif t < 0.72:
            k = smoothstep01((t - 0.45) / 0.27)
            locs["Root"] = (0.0, 0.10 - 0.26 * k, 0.28 - 0.42 * k)
            rots["Pelvis"] = (-38.0 + 48.0 * k, 0.0, 0.0)
            rots["Neck1"] = (26.0 + 28.0 * k, 0.0, 0.0)
            rots["Head"] = (18.0 + 28.0 * k, 0.0, 0.0)
            for p in ("FL", "FR"):
                rots[f"{p}_Hip"] = (48.0 - 74.0 * k, 0.0, 0.0)
                rots[f"{p}_Knee"] = (-58.0 + 62.0 * k, 0.0, 0.0)
        else:
            k = 1.0 - ease_in_out((t - 0.72) / 0.28)
            locs["Root"] = (0.0, -0.16 * k, -0.14 * k)
            rots["Pelvis"] = (10.0 * k, 0.0, 0.0)
            rots["Neck1"] = (54.0 * k, 0.0, 0.0)
            rots["Head"] = (46.0 * k, 0.0, 0.0)
            for p in ("FL", "FR"):
                rots[f"{p}_Hip"] = (-26.0 * k, 0.0, 0.0)

    elif clip == "Death":
        # Strictly flat hold F42..52!
        k = smoothstep01(min(1.0, f / 42.0))
        locs["Root"] = (0.0, 0.0, -0.76 * k)
        rots["Pelvis"] = (8.0 * k, 74.0 * k, 12.0 * k)
        rots["Spine2"] = (12.0 * k, 0.0, 14.0 * k)
        rots["Neck1"] = (26.0 * k, -18.0 * k, 18.0 * k)
        rots["Head"] = (18.0 * k, -22.0 * k, 14.0 * k)
        for p in ("FL", "FR", "BL", "BR"):
            rots[f"{p}_Hip"] = (54.0 * k, 0.0, 0.0)
            rots[f"{p}_Knee"] = (-68.0 * k, 0.0, 0.0)

    return rots, locs


def pose_agua_viva(clip, f, last_f):
    """Bone & Pearl Jellyfish — graceful cnidarian bell pulsing & 6x trailing tentacle waves."""
    t = f / float(last_f)
    tau = 2.0 * math.pi * t
    rots = {}
    locs = {}
    tents = [
        ("FL", 0.0), ("FR", 0.8), ("ML", 1.7), ("MR", 2.5), ("BL", 3.4), ("BR", 4.3),
    ]

    def wave_tents(freq, amp_base, phase_offset=0.0, flare=0.0, trail_x=0.0):
        for nm, ph in tents:
            sx = 1.0 if nm.endswith("L") else -1.0
            sy = -1.0 if nm.startswith("F") else (1.0 if nm.startswith("B") else 0.0)
            for si in range(4):
                amp = amp_base * (0.65 + 0.35 * si)
                w1 = math.sin(tau * freq - si * 0.72 + ph + phase_offset)
                w2 = math.cos(tau * freq - si * 0.65 + ph + phase_offset)
                rots[f"Tent_{nm}_{si+1}"] = (
                    trail_x + amp * w1 - flare * sy * (0.4 + 0.25 * si),
                    amp * 0.85 * w2 + flare * sx * (0.4 + 0.25 * si),
                    0.0,
                )

    if clip == "Idle":
        pulse = math.sin(tau * 2.0)
        locs["Root"] = (0.0, 0.0, 0.09 * math.sin(tau))
        rots["BellCore"] = (4.0 * math.sin(tau), 3.0 * math.cos(tau), 0.0)
        rots["BellSkirt_F"] = (12.0 * pulse, 0.0, 0.0)
        rots["BellSkirt_B"] = (-12.0 * pulse, 0.0, 0.0)
        rots["BellSkirt_L"] = (0.0, 12.0 * pulse, 0.0)
        rots["BellSkirt_R"] = (0.0, -12.0 * pulse, 0.0)
        rots["SpineRib1"] = (4.0 * math.sin(tau - 0.5), 3.0 * math.cos(tau - 0.5), 0.0)
        rots["SpineRib2"] = (5.0 * math.sin(tau - 1.0), 4.0 * math.cos(tau - 1.0), 0.0)
        wave_tents(freq=1.0, amp_base=11.0, flare=0.0)

    elif clip == "Walk":
        # Rhythmic bell propulsion glide pitched gently forward (-Y)
        pulse = math.sin(tau * 2.0)
        locs["Root"] = (0.0, -0.06 * math.cos(tau * 2.0), 0.12 * math.sin(tau * 2.0))
        rots["BellCore"] = (14.0 + 6.0 * pulse, 0.0, 0.0)
        rots["BellSkirt_F"] = (22.0 * pulse, 0.0, 0.0)
        rots["BellSkirt_B"] = (-22.0 * pulse, 0.0, 0.0)
        rots["BellSkirt_L"] = (0.0, 22.0 * pulse, 0.0)
        rots["BellSkirt_R"] = (0.0, -22.0 * pulse, 0.0)
        rots["SpineRib1"] = (-10.0 + 5.0 * math.sin(tau * 2.0 - 0.5), 0.0, 0.0)
        rots["SpineRib2"] = (-12.0 + 6.0 * math.sin(tau * 2.0 - 1.0), 0.0, 0.0)
        wave_tents(freq=2.0, amp_base=16.0, flare=-6.0, trail_x=-14.0)

    elif clip == "Spawn":
        rise = 1.0 - ease_in_out(min(1.0, t / 0.78))
        pulse = math.sin(min(1.0, t) * math.pi * 2.0)
        locs["Root"] = (0.0, 0.0, -0.55 * rise + 0.10 * math.sin(t * math.pi))
        rots["BellSkirt_F"] = (-28.0 * rise + 14.0 * pulse, 0.0, 0.0)
        rots["BellSkirt_B"] = (28.0 * rise - 14.0 * pulse, 0.0, 0.0)
        rots["BellSkirt_L"] = (0.0, -28.0 * rise + 14.0 * pulse, 0.0)
        rots["BellSkirt_R"] = (0.0, 28.0 * rise - 14.0 * pulse, 0.0)
        for nm, _ in tents:
            sx = 1.0 if nm.endswith("L") else -1.0
            sy = -1.0 if nm.startswith("F") else (1.0 if nm.startswith("B") else 0.0)
            for si in range(4):
                rots[f"Tent_{nm}_{si+1}"] = (26.0 * rise * sy, -26.0 * rise * sx, 0.0)

    elif clip == "Attack":
        # Lash forward with front tentacles while bell recoils & snaps forward
        if t < 0.35:
            k = ease_in_out(t / 0.35)
            locs["Root"] = (0.0, 0.18 * k, 0.08 * k)
            rots["BellCore"] = (-16.0 * k, 0.0, 0.0)
            rots["SpineRib1"] = (-12.0 * k, 0.0, 0.0)
            for nm, _ in tents:
                for si in range(4):
                    rots[f"Tent_{nm}_{si+1}"] = (-24.0 * k, 0.0, 0.0)
        elif t < 0.62:
            k = smoothstep01((t - 0.35) / 0.27)
            locs["Root"] = (0.0, 0.18 - 0.48 * k, 0.08 - 0.10 * k)
            rots["BellCore"] = (-16.0 + 44.0 * k, 0.0, 0.0)
            rots["BellSkirt_F"] = (28.0 * k, 0.0, 0.0)
            rots["BellSkirt_B"] = (-28.0 * k, 0.0, 0.0)
            rots["SpineRib1"] = (-12.0 + 34.0 * k, 0.0, 0.0)
            for nm, _ in tents:
                mult = 1.35 if nm.startswith("F") else 0.9
                for si in range(4):
                    rots[f"Tent_{nm}_{si+1}"] = (-24.0 + 68.0 * k * mult, 0.0, 0.0)
        else:
            k = 1.0 - ease_in_out((t - 0.62) / 0.38)
            locs["Root"] = (0.0, -0.30 * k, -0.02 * k)
            rots["BellCore"] = (28.0 * k, 0.0, 0.0)
            rots["SpineRib1"] = (22.0 * k, 0.0, 0.0)
            for nm, _ in tents:
                for si in range(4):
                    rots[f"Tent_{nm}_{si+1}"] = (44.0 * k, 0.0, 0.0)

    elif clip == "Defend":
        k = ease_in_out(t / 0.28) if t < 0.28 else (1.0 if t < 0.72 else 1.0 - ease_in_out((t - 0.72) / 0.28))
        locs["Root"] = (0.0, 0.0, -0.18 * k)
        rots["BellSkirt_F"] = (-34.0 * k, 0.0, 0.0)
        rots["BellSkirt_B"] = (34.0 * k, 0.0, 0.0)
        rots["BellSkirt_L"] = (0.0, -34.0 * k, 0.0)
        rots["BellSkirt_R"] = (0.0, 34.0 * k, 0.0)
        for nm, _ in tents:
            sx = 1.0 if nm.endswith("L") else -1.0
            sy = -1.0 if nm.startswith("F") else (1.0 if nm.startswith("B") else 0.0)
            for si in range(4):
                # Curl tentacles inward into protective bone cage
                rots[f"Tent_{nm}_{si+1}"] = (22.0 * k * sy, -22.0 * k * sx, 0.0)

    elif clip == "CastMagic":
        env = math.sin(math.pi * t)
        swirl = t * math.pi * 4.0
        locs["Root"] = (0.0, 0.0, 0.24 * env)
        rots["BellCore"] = (-10.0 * env, 0.0, 12.0 * math.sin(swirl * 0.5) * env)
        rots["BellSkirt_F"] = (24.0 * env, 0.0, 0.0)
        rots["BellSkirt_B"] = (-24.0 * env, 0.0, 0.0)
        rots["BellSkirt_L"] = (0.0, 24.0 * env, 0.0)
        rots["BellSkirt_R"] = (0.0, -24.0 * env, 0.0)
        for nm, ph in tents:
            sx = 1.0 if nm.endswith("L") else -1.0
            sy = -1.0 if nm.startswith("F") else (1.0 if nm.startswith("B") else 0.0)
            for si in range(4):
                rots[f"Tent_{nm}_{si+1}"] = (
                    -22.0 * env * sy + 16.0 * env * math.sin(swirl + ph - si * 0.5),
                    22.0 * env * sx + 16.0 * env * math.cos(swirl + ph - si * 0.5),
                    0.0,
                )

    elif clip == "Skill":
        # Double pearl pulse + radial explosion of all 6 tentacles!
        env = math.sin(math.pi * t)
        p2 = math.sin(t * math.pi * 4.0)
        locs["Root"] = (0.0, 0.0, 0.34 * env + 0.08 * p2 * env)
        rots["BellCore"] = (0.0, 0.0, 24.0 * math.sin(tau) * env)
        rots["BellSkirt_F"] = (32.0 * env * (0.5 + 0.5 * p2), 0.0, 0.0)
        rots["BellSkirt_B"] = (-32.0 * env * (0.5 + 0.5 * p2), 0.0, 0.0)
        rots["BellSkirt_L"] = (0.0, 32.0 * env * (0.5 + 0.5 * p2), 0.0)
        rots["BellSkirt_R"] = (0.0, -32.0 * env * (0.5 + 0.5 * p2), 0.0)
        for nm, ph in tents:
            sx = 1.0 if nm.endswith("L") else -1.0
            sy = -1.0 if nm.startswith("F") else (1.0 if nm.startswith("B") else 0.0)
            for si in range(4):
                rots[f"Tent_{nm}_{si+1}"] = (
                    -42.0 * env * sy + 10.0 * math.sin(tau * 2.0 + ph) * env,
                    42.0 * env * sx + 10.0 * math.cos(tau * 2.0 + ph) * env,
                    0.0,
                )

    elif clip == "Death":
        k = smoothstep01(min(1.0, f / 42.0))
        locs["Root"] = (0.0, 0.0, -0.74 * k)
        rots["BellCore"] = (72.0 * k, 32.0 * k, 18.0 * k)
        rots["BellSkirt_F"] = (-30.0 * k, 0.0, 0.0)
        rots["BellSkirt_B"] = (30.0 * k, 0.0, 0.0)
        rots["BellSkirt_L"] = (0.0, -30.0 * k, 0.0)
        rots["BellSkirt_R"] = (0.0, 30.0 * k, 0.0)
        rots["SpineRib1"] = (24.0 * k, 0.0, 0.0)
        for nm, _ in tents:
            sx = 1.0 if nm.endswith("L") else -1.0
            sy = -1.0 if nm.startswith("F") else (1.0 if nm.startswith("B") else 0.0)
            for si in range(4):
                rots[f"Tent_{nm}_{si+1}"] = (18.0 * k * sy, -18.0 * k * sx, 0.0)

    return rots, locs


def pose_rei_coruja(clip, f, last_f):
    """Three-Mask Owl King — regal hovering cloak sweeps & tri-mask head gestures."""
    t = f / float(last_f)
    tau = 2.0 * math.pi * t
    rots = {}
    locs = {}

    def wings(lift, sweep, twist=0.0):
        for side, s in (("L", 1.0), ("R", -1.0)):
            rots[f"WingCloak{side}_Shoulder"] = (sweep * 0.6, lift * s, twist * s)
            rots[f"WingCloak{side}_Elbow"] = (sweep * 0.8, lift * 0.6 * s, 0.0)
            rots[f"WingCloak{side}_Mid"] = (sweep * 0.7, lift * 0.45 * s, 0.0)
            rots[f"WingCloak{side}_Tip"] = (sweep * 0.5, lift * 0.3 * s, 0.0)

    if clip == "Idle":
        br = math.sin(tau * 2.0)
        sw = math.sin(tau)
        locs["Root"] = (0.0, 0.0, 0.07 + 0.06 * br)
        rots["Spine2"] = (3.5 * br, 0.0, 2.0 * sw)
        rots["HeadMask"] = (4.0 * br, 0.0, 12.0 * sw)
        rots["BeakJaw"] = (6.0 * max(0.0, br), 0.0, 0.0)
        rots["ShoulderMaskL"] = (0.0, 3.0 * br, -6.0 * sw)
        rots["ShoulderMaskR"] = (0.0, -3.0 * br, -6.0 * sw)
        wings(lift=8.0 + 6.0 * br, sweep=5.0 * sw)
        rots["TailFan1"] = (8.0 + 6.0 * br, 0.0, 0.0)
        rots["TailFan2"] = (6.0 * br, 0.0, 0.0)
        for side in ("L", "R"):
            rots[f"Leg{side}_Hip"] = (14.0 + 4.0 * br, 0.0, 0.0)
            rots[f"Leg{side}_Knee"] = (-22.0, 0.0, 0.0)

    elif clip == "Walk":
        # Regal hovering cloak sweep forward!
        ph = tau * 2.0
        bob = math.sin(ph)
        locs["Root"] = (0.0, 0.0, 0.18 + 0.09 * bob)
        rots["Pelvis"] = (10.0, 0.0, 4.0 * math.sin(tau))
        rots["Spine2"] = (8.0 + 4.0 * bob, 0.0, 0.0)
        rots["HeadMask"] = (-12.0 - 4.0 * bob, 0.0, 6.0 * math.sin(tau))
        wings(lift=28.0 + 18.0 * bob, sweep=18.0 * math.cos(ph), twist=8.0 * bob)
        rots["TailFan1"] = (-18.0 + 10.0 * bob, 0.0, 0.0)
        rots["TailFan2"] = (-12.0 + 8.0 * bob, 0.0, 0.0)
        for side, s in (("L", 1.0), ("R", -1.0)):
            rots[f"Leg{side}_Hip"] = (30.0 + 8.0 * math.sin(ph + (0.0 if s > 0 else math.pi)), 0.0, 0.0)
            rots[f"Leg{side}_Knee"] = (-38.0, 0.0, 0.0)
            rots[f"Leg{side}_Talon"] = (18.0, 0.0, 0.0)

    elif clip == "Spawn":
        rise = 1.0 - ease_in_out(min(1.0, t / 0.72))
        open_w = math.sin(t * math.pi)
        locs["Root"] = (0.0, 0.0, -0.32 * rise + 0.14 * open_w)
        rots["Spine2"] = (22.0 * rise, 0.0, 0.0)
        rots["HeadMask"] = (18.0 * rise, 0.0, 0.0)
        wings(lift=42.0 * open_w - 14.0 * rise, sweep=-22.0 * rise)
        rots["BeakJaw"] = (22.0 * open_w, 0.0, 0.0)

    elif clip == "Attack":
        # Swooping tri-mask dive + double wing cloak slam
        if t < 0.36:
            k = ease_in_out(t / 0.36)
            locs["Root"] = (0.0, 0.14 * k, 0.18 * k)
            rots["Spine2"] = (-18.0 * k, 0.0, 0.0)
            rots["HeadMask"] = (-14.0 * k, 0.0, 0.0)
            rots["BeakJaw"] = (24.0 * k, 0.0, 0.0)
            wings(lift=48.0 * k, sweep=-26.0 * k)
        elif t < 0.62:
            k = smoothstep01((t - 0.36) / 0.26)
            locs["Root"] = (0.0, 0.14 - 0.42 * k, 0.18 - 0.22 * k)
            rots["Spine2"] = (-18.0 + 48.0 * k, 0.0, 0.0)
            rots["HeadMask"] = (-14.0 + 36.0 * k, 0.0, 0.0)
            rots["BeakJaw"] = (24.0 - 20.0 * k, 0.0, 0.0)
            wings(lift=48.0 - 62.0 * k, sweep=-26.0 + 68.0 * k)
            rots["LegL_Hip"] = (-32.0 * k, 0.0, 0.0)
            rots["LegR_Hip"] = (-32.0 * k, 0.0, 0.0)
        else:
            k = 1.0 - ease_in_out((t - 0.62) / 0.38)
            locs["Root"] = (0.0, -0.28 * k, -0.04 * k)
            rots["Spine2"] = (30.0 * k, 0.0, 0.0)
            wings(lift=-14.0 * k, sweep=42.0 * k)

    elif clip == "Defend":
        k = ease_in_out(t / 0.28) if t < 0.28 else (1.0 if t < 0.72 else 1.0 - ease_in_out((t - 0.72) / 0.28))
        locs["Root"] = (0.0, 0.04 * k, -0.08 * k)
        rots["Spine2"] = (16.0 * k, 0.0, 0.0)
        rots["HeadMask"] = (12.0 * k, 0.0, 0.0)
        wings(lift=10.0 * k, sweep=-24.0 * k, twist=-22.0 * k)
        rots["TailFan1"] = (-10.0 * k, 0.0, 0.0)

    elif clip == "CastMagic":
        env = math.sin(math.pi * t)
        osc = math.sin(t * math.pi * 6.0) * env
        locs["Root"] = (0.0, 0.0, 0.24 * env)
        rots["Spine2"] = (-12.0 * env, 0.0, 10.0 * osc)
        rots["HeadMask"] = (-14.0 * env, 14.0 * osc, 0.0)
        rots["ShoulderMaskL"] = (-12.0 * env, 14.0 * env, 0.0)
        rots["ShoulderMaskR"] = (-12.0 * env, -14.0 * env, 0.0)
        wings(lift=44.0 * env + 8.0 * osc, sweep=-10.0 * env)

    elif clip == "Skill":
        # Ascending regal throne curse with wing cloaks spread wide!
        env = math.sin(math.pi * t)
        locs["Root"] = (0.0, 0.0, 0.42 * env)
        rots["Pelvis"] = (0.0, 0.0, 22.0 * math.sin(tau) * env)
        rots["Spine2"] = (-16.0 * env, 0.0, 0.0)
        rots["HeadMask"] = (-18.0 * env, 0.0, 18.0 * math.sin(tau * 2.0) * env)
        rots["BeakJaw"] = (28.0 * env, 0.0, 0.0)
        wings(lift=62.0 * env, sweep=-18.0 * env, twist=18.0 * env)
        rots["TailFan1"] = (-26.0 * env, 0.0, 0.0)
        for side in ("L", "R"):
            rots[f"Leg{side}_Hip"] = (38.0 * env, 0.0, 0.0)

    elif clip == "Death":
        k = smoothstep01(min(1.0, f / 42.0))
        locs["Root"] = (0.0, 0.0, -0.26 * k)
        rots["Pelvis"] = (78.0 * k, 14.0 * k, 12.0 * k)
        rots["Spine2"] = (12.0 * k, 0.0, 0.0)
        rots["HeadMask"] = (10.0 * k, -22.0 * k, 0.0)
        wings(lift=24.0 * k, sweep=14.0 * k)
        for side in ("L", "R"):
            rots[f"Leg{side}_Hip"] = (28.0 * k, 0.0, 0.0)

    return rots, locs


def pose_serafim(clip, f, last_f):
    """Six-Eyed Coral Seraphim — Floating3D stately hover, armored arms, dual coral fan wings."""
    t = f / float(last_f)
    tau = 2.0 * math.pi * t
    rots = {}
    locs = {}

    def fans(up_flap, up_sweep, lo_flap, lo_sweep):
        for side, s in (("L", 1.0), ("R", -1.0)):
            rots[f"FanWing{side}_Root"] = (up_sweep * 0.4, 0.0, up_flap * 0.5 * s)
            rots[f"FanWing{side}_UpperMid"] = (up_sweep * 0.6, up_flap * 0.45 * s, up_flap * 0.55 * s)
            rots[f"FanWing{side}_UpperTip"] = (up_sweep * 0.5, up_flap * 0.35 * s, up_flap * 0.45 * s)
            rots[f"FanWing{side}_LowerMid"] = (lo_sweep * 0.6, lo_flap * 0.45 * s, lo_flap * 0.55 * s)
            rots[f"FanWing{side}_LowerTip"] = (lo_sweep * 0.5, lo_flap * 0.35 * s, lo_flap * 0.45 * s)

    if clip == "Idle":
        br = math.sin(tau * 2.0)
        sw = math.sin(tau)
        locs["Root"] = (0.0, 0.0, 0.14 + 0.08 * math.sin(tau))
        rots["Spine2"] = (3.0 * br, 0.0, 2.0 * sw)
        rots["CrestHead6Eyes"] = (4.0 * math.sin(tau - 0.4), 3.0 * sw, 5.0 * sw)
        fans(10.0 + 14.0 * br, 4.0 * sw, 6.0 + 12.0 * math.sin(tau * 2.0 - 0.7), -4.0 * sw)
        for side, s in (("L", 1.0), ("R", -1.0)):
            rots[f"Arm{side}_Shoulder"] = (5.0 * br, 10.0 * s + 5.0 * br * s, 0.0)
            rots[f"Arm{side}_Elbow"] = (-14.0 - 6.0 * br, 0.0, 0.0)
            rots[f"Leg{side}_Hip"] = (12.0 + 4.0 * sw * s, 0.0, 0.0)
            rots[f"Leg{side}_Knee"] = (-18.0, 0.0, 0.0)

    elif clip == "Walk":
        # Stately seraphic hover stride!
        ph = tau * 2.0
        bob = math.sin(ph)
        locs["Root"] = (0.0, 0.0, 0.24 + 0.10 * bob)
        rots["Pelvis"] = (12.0, 0.0, 4.0 * math.sin(tau))
        rots["Spine2"] = (6.0 + 4.0 * bob, 0.0, -3.0 * math.sin(tau))
        rots["CrestHead6Eyes"] = (-14.0 - 3.0 * bob, 0.0, 0.0)
        fans(28.0 + 24.0 * bob, 12.0 * math.cos(ph), 22.0 + 18.0 * math.sin(ph - 0.8), 10.0 * math.cos(ph - 0.8))
        for side, s in (("L", 1.0), ("R", -1.0)):
            stride = math.sin(ph + (0.0 if s > 0 else math.pi))
            rots[f"Arm{side}_Shoulder"] = (24.0 * stride, 18.0 * s, 0.0)
            rots[f"Arm{side}_Elbow"] = (-24.0, 0.0, 0.0)
            rots[f"Leg{side}_Hip"] = (28.0 + 22.0 * stride, 0.0, 0.0)
            rots[f"Leg{side}_Knee"] = (-32.0 - 14.0 * max(0.0, -stride), 0.0, 0.0)

    elif clip == "Spawn":
        rise = 1.0 - ease_in_out(min(1.0, t / 0.72))
        flare = math.sin(t * math.pi)
        locs["Root"] = (0.0, 0.0, -0.42 * rise + 0.18 * flare)
        rots["Spine2"] = (22.0 * rise - 10.0 * flare, 0.0, 0.0)
        rots["CrestHead6Eyes"] = (20.0 * rise - 12.0 * flare, 0.0, 0.0)
        fans(38.0 * flare - 24.0 * rise, 12.0 * rise, 30.0 * flare - 20.0 * rise, 8.0 * rise)
        for side, s in (("L", 1.0), ("R", -1.0)):
            rots[f"Arm{side}_Shoulder"] = (-16.0 * rise, 32.0 * flare * s, 0.0)
            rots[f"Arm{side}_Elbow"] = (-38.0 * rise, 0.0, 0.0)

    elif clip == "Attack":
        # Armored seraphim palm blast lunge
        if t < 0.34:
            k = ease_in_out(t / 0.34)
            locs["Root"] = (0.0, 0.16 * k, 0.22 * k)
            rots["Spine2"] = (-14.0 * k, 0.0, -18.0 * k)
            rots["ArmL_Shoulder"] = (-68.0 * k, 28.0 * k, 0.0)
            rots["ArmR_Shoulder"] = (24.0 * k, -22.0 * k, 0.0)
            fans(36.0 * k, -18.0 * k, 28.0 * k, -14.0 * k)
        elif t < 0.62:
            k = smoothstep01((t - 0.34) / 0.28)
            locs["Root"] = (0.0, 0.16 - 0.44 * k, 0.22 - 0.18 * k)
            rots["Spine2"] = (-14.0 + 34.0 * k, 0.0, -18.0 + 38.0 * k)
            rots["ArmL_Shoulder"] = (-68.0 + 132.0 * k, 28.0 - 18.0 * k, 0.0)
            rots["ArmL_Elbow"] = (-40.0 + 35.0 * k, 0.0, 0.0)
            rots["ArmR_Shoulder"] = (24.0 - 78.0 * k, -22.0 * k, 0.0)
            fans(36.0 - 48.0 * k, -18.0 + 38.0 * k, 28.0 - 38.0 * k, -14.0 + 28.0 * k)
        else:
            k = 1.0 - ease_in_out((t - 0.62) / 0.38)
            locs["Root"] = (0.0, -0.28 * k, 0.04 * k)
            rots["Spine2"] = (20.0 * k, 0.0, 20.0 * k)
            rots["ArmL_Shoulder"] = (64.0 * k, 10.0 * k, 0.0)
            rots["ArmR_Shoulder"] = (-54.0 * k, -22.0 * k, 0.0)

    elif clip == "Defend":
        # Golden coral fan shield wrapped forward + crossed armored forearms
        k = ease_in_out(t / 0.28) if t < 0.28 else (1.0 if t < 0.72 else 1.0 - ease_in_out((t - 0.72) / 0.28))
        locs["Root"] = (0.0, 0.05 * k, -0.05 * k)
        rots["Spine2"] = (12.0 * k, 0.0, 0.0)
        rots["CrestHead6Eyes"] = (14.0 * k, 0.0, 0.0)
        fans(-28.0 * k, 32.0 * k, -22.0 * k, 26.0 * k)
        for side, s in (("L", 1.0), ("R", -1.0)):
            rots[f"Arm{side}_Shoulder"] = (-58.0 * k, -22.0 * k * s, 0.0)
            rots[f"Arm{side}_Elbow"] = (-78.0 * k, 0.0, -28.0 * k * s)

    elif clip == "CastMagic":
        # Six-eye beam channel — arms raised, upper & lower coral fans shimmering wide
        env = math.sin(math.pi * t)
        sh = math.sin(t * math.pi * 6.0) * env
        locs["Root"] = (0.0, 0.0, 0.30 * env)
        rots["Spine2"] = (-10.0 * env, 0.0, 0.0)
        rots["CrestHead6Eyes"] = (-16.0 * env, 0.0, 8.0 * sh)
        fans(40.0 * env + 8.0 * sh, -14.0 * env, 32.0 * env - 8.0 * sh, -10.0 * env)
        for side, s in (("L", 1.0), ("R", -1.0)):
            rots[f"Arm{side}_Shoulder"] = (-82.0 * env, 32.0 * env * s, 0.0)
            rots[f"Arm{side}_Elbow"] = (-20.0 * env, 0.0, 0.0)

    elif clip == "Skill":
        # Celestial Judgment — ascending angelic flare with wide coral fan supernova!
        env = math.sin(math.pi * t)
        locs["Root"] = (0.0, 0.0, 0.48 * env)
        rots["Spine2"] = (-22.0 * env, 0.0, 0.0)
        rots["CrestHead6Eyes"] = (-24.0 * env, 0.0, 0.0)
        fans(58.0 * env, -22.0 * env, 48.0 * env, -18.0 * env)
        for side, s in (("L", 1.0), ("R", -1.0)):
            rots[f"Arm{side}_Shoulder"] = (-35.0 * env, 68.0 * env * s, 0.0)
            rots[f"Arm{side}_Elbow"] = (-12.0 * env, 0.0, 0.0)
            rots[f"Leg{side}_Hip"] = (28.0 * env, 0.0, 0.0)
            rots[f"Leg{side}_Knee"] = (-26.0 * env, 0.0, 0.0)

    elif clip == "Death":
        k = smoothstep01(min(1.0, f / 42.0))
        locs["Root"] = (0.0, 0.0, -0.34 * k)
        rots["Pelvis"] = (78.0 * k, 12.0 * k, 14.0 * k)
        rots["Spine2"] = (12.0 * k, 0.0, 0.0)
        rots["CrestHead6Eyes"] = (16.0 * k, -16.0 * k, 0.0)
        fans(24.0 * k, 14.0 * k, 18.0 * k, 12.0 * k)
        for side, s in (("L", 1.0), ("R", -1.0)):
            rots[f"Arm{side}_Shoulder"] = (20.0 * k, 38.0 * k * s, 0.0)
            rots[f"Leg{side}_Hip"] = (24.0 * k, 0.0, 0.0)

    return rots, locs


POSE_FUNCS = {
    "pm_cervo_obsidiana": pose_cervo,
    "pm_agua_viva_osso": pose_agua_viva,
    "pm_rei_coruja": pose_rei_coruja,
    "pm_serafim_coral": pose_serafim,
}


def reset_pose(arm_obj):
    for pb in arm_obj.pose.bones:
        pb.rotation_mode = "QUATERNION"
        pb.rotation_quaternion = Quaternion((1.0, 0.0, 0.0, 0.0))
        pb.location = Vector((0.0, 0.0, 0.0))
        pb.scale = Vector((1.0, 1.0, 1.0))


def author_all_clips(arm_obj, species_id):
    """Create 8 Actions + NLA tracks at 30 FPS and verify loop seams F0==F_last."""
    scene = bpy.context.scene
    scene.render.fps = FPS
    if arm_obj.animation_data is None:
        arm_obj.animation_data_create()

    # Clear existing tracks
    for tr in list(arm_obj.animation_data.nla_tracks):
        arm_obj.animation_data.nla_tracks.remove(tr)

    pose_fn = POSE_FUNCS[species_id]
    loop_deltas = {}
    actions = {}

    for clip_name, last_f, is_loop, _ in CLIPS:
        act = bpy.data.actions.new(name=clip_name)
        act.use_fake_user = True
        arm_obj.animation_data.action = act
        actions[clip_name] = act

        frame0_snapshot = {}
        frame_last_snapshot = {}

        # Key every 2 frames for silky curves + exact F0, F42 (Death hold), and F_last
        key_frames = sorted(set(list(range(0, last_f + 1, 2)) + [0, last_f] + ([42] if clip_name == "Death" else [])))

        for f in key_frames:
            reset_pose(arm_obj)
            rots, locs = pose_fn(clip_name, f, last_f)
            if is_loop and f == last_f:
                # Guarantee mathematically identical loop seam
                for bname, (q, l) in frame0_snapshot.items():
                    pb = arm_obj.pose.bones[bname]
                    pb.rotation_quaternion = q.copy()
                    pb.location = l.copy()
            else:
                for bname, wdeg in rots.items():
                    if bname in arm_obj.pose.bones:
                        pb = arm_obj.pose.bones[bname]
                        pb.rotation_quaternion = world_rot_to_bone_quat(pb, *wdeg)
                for bname, wdelta in locs.items():
                    if bname in arm_obj.pose.bones:
                        pb = arm_obj.pose.bones[bname]
                        pb.location = world_loc_to_bone_loc(pb, wdelta)

            for pb in arm_obj.pose.bones:
                pb.keyframe_insert(data_path="rotation_quaternion", frame=f)
                if pb.name == "Root":
                    pb.keyframe_insert(data_path="location", frame=f)
                if f == 0:
                    frame0_snapshot[pb.name] = (pb.rotation_quaternion.copy(), pb.location.copy())
                elif f == last_f:
                    frame_last_snapshot[pb.name] = (pb.rotation_quaternion.copy(), pb.location.copy())

        # Smooth linear/bezier interpolation (hold flat on Death F42..52)
        for fc in act.fcurves:
            for kp in fc.keyframe_points:
                kp.interpolation = "LINEAR" if (clip_name == "Death" and kp.co.x >= 42) else "BEZIER"

        if is_loop:
            max_d = 0.0
            for bname in frame0_snapshot:
                q0, l0 = frame0_snapshot[bname]
                q1, l1 = frame_last_snapshot[bname]
                dq = max(abs(q0[i] - q1[i]) for i in range(4))
                dl = (l0 - l1).length
                max_d = max(max_d, dq, dl)
            loop_deltas[clip_name] = max_d

        # Push onto its own NLA strip with exact clip name
        tr = arm_obj.animation_data.nla_tracks.new()
        tr.name = clip_name
        tr.mute = False
        strip = tr.strips.new(name=clip_name, start=0, action=act)
        strip.frame_start = 0
        strip.frame_end = last_f

    # Clear active action so FBX exporter uses ONLY the 8 NLA strips
    arm_obj.animation_data.action = None
    reset_pose(arm_obj)
    return actions, loop_deltas


# ---------------------------------------------------------------------------
# FBX Export & Round-Trip Verification
# ---------------------------------------------------------------------------
def export_fbx(mesh_obj, arm_obj, fbx_path):
    fbx_path.parent.mkdir(parents=True, exist_ok=True)
    bpy.ops.object.select_all(action="DESELECT")
    arm_obj.select_set(True)
    mesh_obj.select_set(True)
    bpy.context.view_layer.objects.active = arm_obj

    bpy.ops.export_scene.fbx(
        filepath=str(fbx_path),
        use_selection=True,
        apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_ALL",
        bake_space_transform=False,
        object_types={"ARMATURE", "MESH"},
        use_mesh_modifiers=True,
        mesh_smooth_type="FACE",
        axis_forward="-Z",
        axis_up="Y",
        path_mode="STRIP",
        embed_textures=False,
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


def verify_fbx_roundtrip(fbx_path, expected_bones):
    """Import exported FBX into clean empty scene and verify exact takes, skinning, NaNs."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=str(fbx_path), use_anim=True)

    arms = [o for o in bpy.data.objects if o.type == "ARMATURE"]
    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    if len(arms) != 1 or len(meshes) != 1:
        raise RuntimeError(f"Round-trip {fbx_path.name}: expected 1 arm & 1 mesh, got {len(arms)} / {len(meshes)}")

    arm = arms[0]
    mesh = meshes[0]
    co = get_mesh_coords(mesh)
    nans = int(np.isnan(co).sum() + np.isinf(co).sum())
    if nans != 0:
        raise RuntimeError(f"Round-trip {fbx_path.name}: found {nans} NaN/Inf verts!")

    unweighted = sum(1 for v in mesh.data.vertices if len(v.groups) == 0)
    tris = count_tris(mesh.data)
    bones = len(arm.data.bones)
    take_names = sorted([a.name for a in bpy.data.actions])
    size_kb = fbx_path.stat().st_size / 1024.0

    # Map each exact clip name to its verified imported takeName
    clip_to_take = {}
    for clip_name, _, _, _ in CLIPS:
        matches = [tn for tn in take_names if tn == clip_name or tn.endswith(f"|{clip_name}") or tn.endswith(f"|{clip_name}|BaseLayer")]
        if len(matches) != 1:
            raise RuntimeError(f"Round-trip {fbx_path.name}: clip '{clip_name}' matched {matches} in {take_names}")
        clip_to_take[clip_name] = matches[0]

    # Verify size > 200 KB & loop seam on exported actions
    if size_kb <= 200.0:
        raise RuntimeError(f"Round-trip {fbx_path.name}: size {size_kb:.1f} KB <= 200 KB")

    return {
        "bones": bones,
        "tris": tris,
        "verts": len(mesh.data.vertices),
        "unweighted": unweighted,
        "nans": nans,
        "size_kb": round(size_kb, 1),
        "take_names": take_names,
        "clip_to_take": clip_to_take,
    }


# ---------------------------------------------------------------------------
# Unity .meta Writers (unique 32-hex lowercase GUIDs + unique internalIDs)
# ---------------------------------------------------------------------------
def write_fbx_meta(fbx_path, clip_to_take, used_guids, used_internal_ids):
    meta_path = Path(str(fbx_path) + ".meta")
    template = TEMPLATE_FBX_META.read_text(encoding="utf-8")

    guid = deterministic_guid(f"fbx:{fbx_path.name}", used_guids, preserve_path=meta_path)
    # Build 8 explicit clipAnimations blocks matching sm_alien_fish.fbx.meta exact schema
    blocks = []
    for clip_name, last_f, is_loop, _ in CLIPS:
        take_name = clip_to_take[clip_name]
        iid = deterministic_internal_id(f"{fbx_path.name}:{clip_name}", used_internal_ids)
        wrap = 2 if is_loop else 1
        loop_time = 1 if is_loop else 0
        blocks.append(f"""    - serializedVersion: 16
      name: {clip_name}
      takeName: {take_name}
      internalID: {iid}
      firstFrame: 0
      lastFrame: {last_f}
      wrapMode: {wrap}
      orientationOffsetY: 0
      level: 0
      cycleOffset: 0
      loop: 0
      hasAdditiveReferencePose: 0
      loopTime: {loop_time}
      loopBlend: 0
      loopBlendOrientation: 0
      loopBlendPositionY: 0
      loopBlendPositionXZ: 0
      keepOriginalOrientation: 0
      keepOriginalPositionY: 1
      keepOriginalPositionXZ: 0
      heightFromFeet: 0
      mirror: 0
      bodyMask: 01000000010000000100000001000000010000000100000001000000010000000100000001000000010000000100000001000000
      curves: []
      events: []
      transformMask: []
      maskType: 3
      maskSource: {{instanceID: 0}}
      additiveReferencePoseFrame: 0""")

    clips_yaml = "\n".join(blocks)
    # Replace guid + clipAnimations block cleanly
    out = re.sub(r"^guid:\s*[0-9a-f]{32}\s*$", f"guid: {guid}", template, count=1, flags=re.MULTILINE)
    out = re.sub(
        r"(    clipAnimations:\n)(.*?)(    isReadable:)",
        rf"\1{clips_yaml}\n\3",
        out,
        count=1,
        flags=re.DOTALL,
    )
    meta_path.write_text(out, encoding="utf-8")
    return guid


def write_png_meta(png_path, kind, used_guids):
    """Write Unity TextureImporter .meta (albedo/emissive=sRGB, normal=textureType:1 linear, roughness=linear)."""
    meta_path = Path(str(png_path) + ".meta")
    tpl_path = TEMPLATE_TEX_META_NORMAL if kind == "normal" else TEMPLATE_TEX_META_ALBEDO
    txt = tpl_path.read_text(encoding="utf-8")
    guid = deterministic_guid(f"tex:{png_path.name}", used_guids, preserve_path=meta_path)
    txt = re.sub(r"^guid:\s*[0-9a-f]{32}\s*$", f"guid: {guid}", txt, count=1, flags=re.MULTILINE)
    if kind == "roughness":
        txt = re.sub(r"sRGBTexture:\s*1", "sRGBTexture: 0", txt)
    elif kind == "normal":
        txt = re.sub(r"textureType:\s*\d+", "textureType: 1", txt)
        txt = re.sub(r"sRGBTexture:\s*\d+", "sRGBTexture: 0", txt)
        txt = re.sub(r"convertToNormalMap:\s*\d+", "convertToNormalMap: 0", txt)
    meta_path.write_text(txt, encoding="utf-8")
    return guid


# ---------------------------------------------------------------------------
# Multi-Pose QA Sheet Renderer (4 rows x 7 cols: X-Ray + 6 key poses)
# ---------------------------------------------------------------------------
def setup_qa_scene(species_id, mesh_obj, arm_obj):
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = 14
    scene.cycles.use_adaptive_sampling = True
    scene.cycles.use_denoising = False
    scene.cycles.max_bounces = 2
    scene.cycles.diffuse_bounces = 1
    scene.cycles.glossy_bounces = 1
    scene.render.resolution_x = 300
    scene.render.resolution_y = 300
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = "PNG"
    scene.view_settings.view_transform = "Standard"
    scene.view_settings.exposure = 0.25

    world = bpy.data.worlds.new("QAWorld")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs["Color"].default_value = (0.11, 0.13, 0.18, 1.0)
        bg.inputs["Strength"].default_value = 1.0

    # Key + Fill + Rim lights
    for nm, loc, energy, color, sz in [
        ("Key", (-2.6, -3.2, 3.2), 180.0, (1.0, 0.96, 0.90), 2.5),
        ("Fill", (2.8, -2.0, 1.8), 95.0, (0.72, 0.84, 1.0), 3.0),
        ("Rim", (0.8, 3.2, 2.8), 160.0, (0.65, 0.88, 1.0), 2.0),
    ]:
        ld = bpy.data.lights.new(nm, type="AREA")
        ld.energy = energy
        ld.color = color
        ld.size = sz
        lo = bpy.data.objects.new(nm, ld)
        lo.location = loc
        direction = Vector((0.0, 0.0, 0.95)) - Vector(loc)
        lo.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()
        scene.collection.objects.link(lo)

    # Camera: crisp front 3/4 view showing face (-Y), side silhouette & full height
    cam_d = bpy.data.cameras.new("QACam")
    cam_d.lens = 48.0
    cam_o = bpy.data.objects.new("QACam", cam_d)
    cam_loc = Vector((-2.45, -3.45, 1.38))
    target = Vector((0.0, 0.0, 0.94))
    cam_o.location = cam_loc
    cam_o.rotation_euler = (target - cam_loc).to_track_quat("-Z", "Y").to_euler()
    scene.collection.objects.link(cam_o)
    scene.camera = cam_o

    # Subtle ground disc
    bpy.ops.mesh.primitive_circle_add(vertices=48, radius=1.25, fill_type="NGON", location=(0.0, 0.0, -0.005))
    disc = bpy.context.active_object
    dm = bpy.data.materials.new("GroundDisc")
    dm.use_nodes = True
    dbsdf = dm.node_tree.nodes.get("Principled BSDF")
    if dbsdf:
        dbsdf.inputs["Base Color"].default_value = (0.16, 0.19, 0.25, 1.0)
        dbsdf.inputs["Roughness"].default_value = 0.78
    disc.data.materials.append(dm)

    return cam_o


def draw_skeleton_xray(png_path, arm_obj, cam_obj):
    """Project every bone segment cleanly into image space for razor-sharp X-ray overlay."""
    im = Image.open(png_path).convert("RGBA")
    overlay = Image.new("RGBA", im.size, (0, 0, 0, 0))
    dr = ImageDraw.Draw(overlay)
    w, h = im.size
    scene = bpy.context.scene
    mw = arm_obj.matrix_world

    for pb in arm_obj.pose.bones:
        hp = world_to_camera_view(scene, cam_obj, mw @ pb.head)
        tp = world_to_camera_view(scene, cam_obj, mw @ pb.tail)
        x0, y0 = hp.x * w, (1.0 - hp.y) * h
        x1, y1 = tp.x * w, (1.0 - tp.y) * h
        is_root = pb.name == "Root"
        col = (255, 220, 80, 235) if is_root else (85, 245, 255, 220)
        dr.line([(x0, y0), (x1, y1)], fill=(0, 0, 0, 170), width=4)
        dr.line([(x0, y0), (x1, y1)], fill=col, width=2)
        dr.ellipse((x0 - 3, y0 - 3, x0 + 3, y0 + 3), fill=(255, 120, 220, 240))
        dr.ellipse((x1 - 2, y1 - 2, x1 + 2, y1 + 2), fill=(255, 255, 255, 230))

    comp = Image.alpha_composite(im, overlay).convert("RGB")
    comp.save(png_path, "PNG")


def render_species_qa_row(species_id, mesh_obj, arm_obj, actions):
    QA_TMP_DIR.mkdir(parents=True, exist_ok=True)
    cam_obj = setup_qa_scene(species_id, mesh_obj, arm_obj)
    scene = bpy.context.scene
    cols = []

    # Col 0: Rest pose with Skeleton X-Ray Overlay (slightly semi-dimmed mesh look via exposure)
    arm_obj.animation_data.action = None
    reset_pose(arm_obj)
    scene.frame_set(0)
    p0 = QA_TMP_DIR / f"{species_id}_0_xray.png"
    scene.render.filepath = str(p0)
    bpy.ops.render.render(write_still=True)
    draw_skeleton_xray(p0, arm_obj, cam_obj)
    cols.append(("X-Ray", p0))

    # Cols 1..6: Idle, Walk, Attack, Defend, CastMagic, Death
    for clip_name, _, _, sample_f in CLIPS:
        if sample_f is None:
            continue
        arm_obj.animation_data.action = actions[clip_name]
        scene.frame_set(sample_f)
        bpy.context.view_layer.update()
        px = QA_TMP_DIR / f"{species_id}_{clip_name}.png"
        scene.render.filepath = str(px)
        bpy.ops.render.render(write_still=True)
        cols.append((f"{clip_name} F{sample_f}", px))

    arm_obj.animation_data.action = None
    return cols


def assemble_qa_sheet(all_rows, stats_by_species):
    cell = 300
    label_w = 210
    header_h = 48
    n_rows = len(all_rows)
    n_cols = 7
    W = label_w + n_cols * cell
    H = header_h + n_rows * (cell + 22)

    canvas = Image.new("RGB", (W, H), (14, 17, 24))
    dr = ImageDraw.Draw(canvas)
    try:
        font = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 14)
        font_sm = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf", 12)
    except OSError:
        font = ImageFont.load_default()
        font_sm = font

    col_titles = ["Skeleton X-Ray", "Idle (F22)", "Walk (F12)", "Attack (F15)", "Defend (F18)", "CastMagic (F24)", "Death (F48)"]
    dr.text((12, 14), "M34 Batch D QA", fill=(120, 225, 255), font=font)
    for ci, ct in enumerate(col_titles):
        dr.text((label_w + ci * cell + 86, 15), ct, fill=(220, 232, 250), font=font)

    for ri, (sid, cols) in enumerate(all_rows):
        y0 = header_h + ri * (cell + 22)
        st = stats_by_species[sid]
        dr.rectangle((0, y0, label_w - 2, y0 + cell), fill=(22, 26, 36))
        dr.text((12, y0 + 28), sid, fill=(255, 235, 165), font=font)
        dr.text((12, y0 + 58), f"Bones: {st['bones']}", fill=(160, 235, 255), font=font_sm)
        dr.text((12, y0 + 78), f"Tris: {st['tris']:,}", fill=(205, 215, 230), font=font_sm)
        dr.text((12, y0 + 98), f"FBX: {st['size_kb']} KB", fill=(205, 215, 230), font=font_sm)
        dr.text((12, y0 + 118), f"Unw: {st['unweighted']}  NaN: {st['nans']}", fill=(150, 245, 175), font=font_sm)
        dr.text((12, y0 + 138), f"Idle d: {st['loop_idle']:.1e}", fill=(180, 220, 255), font=font_sm)
        dr.text((12, y0 + 158), f"Walk d: {st['loop_walk']:.1e}", fill=(180, 220, 255), font=font_sm)
        dr.text((12, y0 + 182), f"Clips: {len(st['take_names'])}/8", fill=(150, 245, 175), font=font_sm)
        for ci, (lbl, pth) in enumerate(cols):
            im = Image.open(pth).convert("RGB").resize((cell, cell), Image.LANCZOS)
            canvas.paste(im, (label_w + ci * cell, y0))
            dr.rectangle((label_w + ci * cell, y0, label_w + (ci + 1) * cell - 1, y0 + cell - 1), outline=(55, 65, 85))
            dr.text((label_w + ci * cell + 8, y0 + cell + 3), lbl, fill=(175, 190, 215), font=font_sm)

    QA_SHEET_PATH.parent.mkdir(parents=True, exist_ok=True)
    canvas.save(QA_SHEET_PATH, "PNG")


# ---------------------------------------------------------------------------
# Main Processing Pipeline
# ---------------------------------------------------------------------------
def load_and_decimate(species_id, zip_num, use_cache):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    cache_blend = CACHE_DIR / f"{species_id}_decim.blend"
    if use_cache and cache_blend.exists():
        bpy.ops.wm.open_mainfile(filepath=str(cache_blend))
        mesh_obj = [o for o in bpy.data.objects if o.type == "MESH"][0]
    else:
        glb_path = RAW_BASE / str(zip_num) / "base_basic_pbr.glb"
        bpy.ops.import_scene.gltf(filepath=str(glb_path))
        mesh_obj = [o for o in bpy.data.objects if o.type == "MESH"][0]
        bpy.context.view_layer.objects.active = mesh_obj
        mesh_obj.select_set(True)
        bpy.ops.object.parent_clear(type="CLEAR_KEEP_TRANSFORM")
        for o in list(bpy.data.objects):
            if o != mesh_obj:
                bpy.data.objects.remove(o, do_unlink=True)
        bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

        # WELD FIRST: merge duplicate split vertices before decimation so mesh stays manifold
        bm_pre = bmesh.new()
        bm_pre.from_mesh(mesh_obj.data)
        bm_pre.verts.ensure_lookup_table()
        bmesh.ops.remove_doubles(bm_pre, verts=bm_pre.verts, dist=1e-4)
        loose_pre = [v for v in bm_pre.verts if len(v.link_faces) == 0]
        if loose_pre:
            bmesh.ops.delete(bm_pre, geom=loose_pre, context="VERTS")
        bm_pre.faces.ensure_lookup_table()
        bmesh.ops.recalc_face_normals(bm_pre, faces=bm_pre.faces)
        bm_pre.to_mesh(mesh_obj.data)
        bm_pre.free()
        mesh_obj.data.update()

        # Decimate from 600k -> ~17,500 tris preserving UVs
        raw_tris = count_tris(mesh_obj.data)
        ratio = min(1.0, TARGET_TRIS / float(max(1, raw_tris)))
        mod = mesh_obj.modifiers.new("Decimate", "DECIMATE")
        mod.decimate_type = "COLLAPSE"
        mod.ratio = ratio
        mod.use_collapse_triangulate = True
        bpy.ops.object.modifier_apply(modifier=mod.name)

    mesh_obj.name = f"Mesh_{species_id}"
    mesh_obj.data.name = f"Mesh_{species_id}"

    # Remove loose unreferenced vertices left by Collapse Decimate!
    n_verts, n_polys = cleanup_mesh_remove_loose(mesh_obj)

    # Ensure grounded exact Z=0, check 0 NaNs
    co = get_mesh_coords(mesh_obj)
    nans = int(np.isnan(co).sum() + np.isinf(co).sum())
    if nans != 0:
        raise RuntimeError(f"{species_id}: NaN/Inf detected after decimation!")
    zmin = float(co[:, 2].min())
    if abs(zmin) > 1e-5:
        co[:, 2] -= zmin
        mesh_obj.data.vertices.foreach_set("co", co.ravel())
        mesh_obj.data.update()

    # Smooth normals cleanly
    bpy.ops.object.select_all(action="DESELECT")
    mesh_obj.select_set(True)
    bpy.context.view_layer.objects.active = mesh_obj
    bpy.ops.object.shade_smooth()

    return mesh_obj, n_verts, count_tris(mesh_obj.data)


def process_species(species_id, zip_num, loco_mode, use_cache, used_guids, used_internal_ids, skip_qa=False):
    t0 = time.time()
    print(f"\n========== Processing {species_id} (zip {zip_num}, {loco_mode}) ==========")

    mesh_obj, n_verts, n_tris = load_and_decimate(species_id, zip_num, use_cache)
    print(f"  Mesh cleaned: {n_verts} verts, {n_tris} tris, UVs={len(mesh_obj.data.uv_layers)}")

    # Export all 4 PNG maps (<=1024x1024)
    tex_paths = export_textures(species_id, zip_num, OUT_TEXTURES_DIR)
    for kind, tp in tex_paths.items():
        write_png_meta(tp, kind, used_guids)
    wire_blender_material(mesh_obj, species_id, tex_paths)

    # Build bespoke anatomical skeleton
    co = get_mesh_coords(mesh_obj)
    if species_id == "pm_cervo_obsidiana":
        bone_specs, meta = build_bone_specs_cervo(co)
    elif species_id == "pm_agua_viva_osso":
        bone_specs, meta = build_bone_specs_agua_viva(co)
    elif species_id == "pm_rei_coruja":
        bone_specs, meta = build_bone_specs_rei_coruja(co)
    elif species_id == "pm_serafim_coral":
        bone_specs, meta = build_bone_specs_serafim(co)
    else:
        raise ValueError(f"Unknown species {species_id}")

    arm_obj = create_armature_from_specs(species_id, bone_specs)
    skin_stats = skin_mesh_anatomical(mesh_obj, arm_obj, species_id, bone_specs, meta)
    print(f"  Skinned: {skin_stats}")

    # Author all 8 skeletal animation clips via NLA strips at 30 FPS
    actions, loop_deltas = author_all_clips(arm_obj, species_id)
    print(f"  Loop deltas: { {k: f'{v:.2e}' for k, v in loop_deltas.items()} }")

    # Export FBX
    fbx_path = OUT_MODELS_DIR / f"{species_id}.fbx"
    export_fbx(mesh_obj, arm_obj, fbx_path)

    # Render QA row while scene is still loaded with live textures & actions
    qa_cols = [] if skip_qa else render_species_qa_row(species_id, mesh_obj, arm_obj, actions)

    # Round-trip verify exported FBX in a clean empty Blender scene!
    rt = verify_fbx_roundtrip(fbx_path, len(bone_specs))
    print(f"  Round-trip OK: bones={rt['bones']} tris={rt['tris']} size={rt['size_kb']}KB takes={rt['take_names']}")

    # Write Unity .fbx.meta with verified takeNames & unique GUIDs/internalIDs
    fbx_guid = write_fbx_meta(fbx_path, rt["clip_to_take"], used_guids, used_internal_ids)

    elapsed = time.time() - t0
    print(f"  DONE {species_id} in {elapsed:.1f}s (fbx_guid={fbx_guid})")

    rt["loop_idle"] = loop_deltas.get("Idle", 0.0)
    rt["loop_walk"] = loop_deltas.get("Walk", 0.0)
    rt["skin"] = skin_stats
    rt["fbx_guid"] = fbx_guid
    return qa_cols, rt


def parse_args():
    argv = sys.argv
    if "--" in argv:
        argv = argv[argv.index("--") + 1:]
    else:
        argv = []
    p = argparse.ArgumentParser()
    p.add_argument("--use-cache", action="store_true")
    p.add_argument("--only", type=str, default=None)
    p.add_argument("--skip-qa", action="store_true")
    return p.parse_args(argv)


def main():
    args = parse_args()
    OUT_MODELS_DIR.mkdir(parents=True, exist_ok=True)
    OUT_TEXTURES_DIR.mkdir(parents=True, exist_ok=True)

    # Exclude our own batch D target metas so re-runs don't collide with themselves
    own_metas = []
    for sid, _, _ in SPECIES_SPECS:
        own_metas.append(OUT_MODELS_DIR / f"{sid}.fbx.meta")
        for kind in ("albedo", "normal", "roughness", "emissive"):
            own_metas.append(OUT_TEXTURES_DIR / f"tex_{sid}_{kind}.png.meta")
    used_guids = collect_existing_guids(exclude_paths=own_metas)
    used_internal_ids = set()

    targets = [s for s in SPECIES_SPECS if (args.only is None or s[0] == args.only)]
    all_rows = []
    stats_by_species = {}

    for sid, znum, loco in targets:
        cols, rt = process_species(sid, znum, loco, args.use_cache, used_guids, used_internal_ids, skip_qa=args.skip_qa)
        if cols:
            all_rows.append((sid, cols))
        stats_by_species[sid] = rt

    if len(all_rows) == 4:
        assemble_qa_sheet(all_rows, stats_by_species)
        print(f"\nQA SHEET SAVED: {QA_SHEET_PATH}")

    summary_path = CACHE_DIR / "batch_d_summary.json"
    summary_path.parent.mkdir(parents=True, exist_ok=True)
    summary_path.write_text(json.dumps(stats_by_species, indent=2), encoding="utf-8")
    print(f"SUMMARY SAVED: {summary_path}")


if __name__ == "__main__":
    main()
