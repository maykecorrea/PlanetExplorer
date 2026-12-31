#!/usr/bin/env python3
"""
Build NOVOS_BOSS Batch B (DriveBosses Wave-2):
  1. db_124_rainha_aracnidea  (nb_3, bespoke 49-bone 6-spider-leg + 2-sub-arm + 2-arm + abdomen rig, native emissive)
  2. db_126_beemote_glacial   (nb_5, adapted 32-bone crystal toad-behemoth + curved 4-bone tail rig, extracted emissive)
  3. db_127_hidra_tri_elemental (nb_6, bespoke 42-bone 3-headed elemental dragon hydra + 6-bone curved tail rig, native emissive)

Usage (Blender 4.0.2):
  env PATH="$(echo "$PATH" | tr ':' '\n' | grep -v pyenv | tr '\n' ':')" PYTHONDONTWRITEBYTECODE=1 \
    /usr/bin/blender --background --python-exit-code 1 --python \
    Game/BlenderSource/Scripts/build_novos_boss_batch_b.py -- [--only <id>] [--skip-qa]
"""
from __future__ import annotations

import sys

sys.path.append("/usr/lib/python3/dist-packages")

import argparse
import gc
import glob
import hashlib
import json
import math
import os
import re
import shutil
import struct
from dataclasses import dataclass
from typing import Dict, List, Optional, Sequence, Set, Tuple

import bmesh
import bpy
import numpy as np
from mathutils import Euler, Vector
from PIL import Image, ImageDraw, ImageFilter, ImageFont

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
REPO_ROOT = os.path.abspath(os.path.join(SCRIPT_DIR, "..", "..", ".."))
WELD_SCRIPTS_DIR = os.path.join(REPO_ROOT, "BlenderSource", "Scripts")
if WELD_SCRIPTS_DIR not in sys.path:
    sys.path.insert(0, WELD_SCRIPTS_DIR)

import weld_first_decimate_clean as wfdc  # noqa: E402

EXTRACT_ROOT = "/tmp/nb_extract"
WORK_DIR = "/tmp/nb_b_build_tmp"
QA_SHEET_OUT = "/tmp/nb_batch_b_qa.png"

MODELS_OUT = os.path.join(REPO_ROOT, "Game", "Assets", "Resources", "Models", "DriveBosses")
TEXTURES_OUT = os.path.join(REPO_ROOT, "Game", "Assets", "Resources", "Textures", "DriveBosses")
PORTRAITS_OUT = os.path.join(
    REPO_ROOT, "Game", "Assets", "Resources", "Textures", "UI", "DriveBosses", "Portraits"
)

REF_FBX_META = os.path.join(MODELS_OUT, "db_110_capitao_nevoa.fbx.meta")
REF_ALBEDO_META = os.path.join(TEXTURES_OUT, "tex_db_110_capitao_nevoa_albedo.png.meta")
REF_NORMAL_META = os.path.join(TEXTURES_OUT, "tex_db_110_capitao_nevoa_normal.png.meta")
REF_ROUGH_META = os.path.join(TEXTURES_OUT, "tex_db_110_capitao_nevoa_roughness.png.meta")
REF_EMISSIVE_META = os.path.join(TEXTURES_OUT, "tex_db_110_capitao_nevoa_emissive.png.meta")
REF_PORTRAIT_META = os.path.join(PORTRAITS_OUT, "portrait_db_110_capitao_nevoa.png.meta")

FPS = 30
TARGET_HEIGHT = 1.9
TEX_SIZE = 1024
PORTRAIT_RENDER_SIZE = 512
PORTRAIT_FINAL_SIZE = 256
MAX_BONES = 60
MAX_FBX_BYTES = 9_500_000

CLIPS: List[Tuple[str, int, int, bool]] = [
    ("Spawn", 0, 45, False),
    ("Idle", 0, 90, True),
    ("Walk", 0, 48, True),
    ("Attack", 0, 32, False),
    ("Defend", 0, 36, False),
    ("CastMagic", 0, 48, False),
    ("Skill", 0, 54, False),
    ("Death", 0, 52, False),
]


@dataclass(frozen=True)
class BoneDef:
    name: str
    head: Tuple[float, float, float]
    tail: Tuple[float, float, float]
    parent: Optional[str]
    zone: str
    deform_skin: bool = True


@dataclass(frozen=True)
class BossSpec:
    model_id: str
    src_dir: str
    glb_path: str
    native_emissive: Optional[str]
    target_tris: int
    tris_min: int
    tris_max: int
    em_strength: float
    qa_pose_clip: str
    qa_pose_frame: int
    portrait_target: Tuple[float, float, float]
    portrait_cam: Tuple[float, float, float]
    portrait_lens: float


BOSSES: List[BossSpec] = [
    BossSpec(
        model_id="db_124_rainha_aracnidea",
        src_dir="nb_3",
        glb_path=os.path.join(EXTRACT_ROOT, "nb_3", "base_basic_pbr.glb"),
        native_emissive=os.path.join(EXTRACT_ROOT, "nb_3", "texture_emissive.png"),
        target_tris=18000,
        tris_min=15000,
        tris_max=21500,
        em_strength=3.0,
        qa_pose_clip="Attack",
        qa_pose_frame=14,
        portrait_target=(0.0, -0.14, 1.38),
        portrait_cam=(0.68, -2.18, 1.56),
        portrait_lens=46.0,
    ),
    BossSpec(
        model_id="db_126_beemote_glacial",
        src_dir="nb_5",
        glb_path=os.path.join(EXTRACT_ROOT, "nb_5", "base_basic_pbr.glb"),
        native_emissive=None,
        target_tris=18000,
        tris_min=15000,
        tris_max=21500,
        em_strength=2.4,
        qa_pose_clip="CastMagic",
        qa_pose_frame=24,
        portrait_target=(0.0, -0.18, 1.18),
        portrait_cam=(0.78, -2.42, 1.38),
        portrait_lens=42.0,
    ),
    BossSpec(
        model_id="db_127_hidra_tri_elemental",
        src_dir="nb_6",
        glb_path=os.path.join(EXTRACT_ROOT, "nb_6", "base_basic_pbr.glb"),
        native_emissive=os.path.join(EXTRACT_ROOT, "nb_6", "texture_emissive.png"),
        target_tris=22000,
        tris_min=19000,
        tris_max=25500,
        em_strength=2.6,
        qa_pose_clip="Skill",
        qa_pose_frame=27,
        portrait_target=(0.03, -0.24, 1.32),
        portrait_cam=(0.62, -2.65, 1.54),
        portrait_lens=42.0,
    ),
]


# ---------------------------------------------------------------------------
# GUID & Unity .meta Writers (cloned verbatim from db_110_capitao_nevoa)
# ---------------------------------------------------------------------------


def collect_existing_guids(exclude_paths: Sequence[str]) -> Set[str]:
    guids: Set[str] = set()
    excl = {os.path.abspath(p) for p in exclude_paths}
    pattern = os.path.join(REPO_ROOT, "Game", "Assets", "**", "*.meta")
    for p in glob.glob(pattern, recursive=True):
        if os.path.abspath(p) in excl:
            continue
        try:
            with open(p, "r", encoding="utf-8", errors="ignore") as f:
                head = f.read(256)
            m = re.search(r"^guid:\s*([0-9a-f]{32})\b", head, re.M)
            if m:
                guids.add(m.group(1))
        except OSError:
            pass
    return guids


def deterministic_guid(seed: str, used_guids: Set[str]) -> str:
    idx = 0
    while True:
        g = hashlib.sha256(f"db_wave2_batch_b:{seed}:{idx}".encode("ascii")).hexdigest()[:32]
        if g not in used_guids:
            used_guids.add(g)
            return g
        idx += 1


def deterministic_internal_id(seed: str, used_ids: Set[int]) -> int:
    idx = 0
    while True:
        digest = hashlib.sha256(f"db_wave2_batch_b_clip:{seed}:{idx}".encode("ascii")).digest()
        val = int.from_bytes(digest[:8], "little", signed=True)
        if val != 0 and val not in used_ids:
            used_ids.add(val)
            return val
        idx += 1


def _read_lf(path: str) -> str:
    with open(path, "r", encoding="utf-8") as f:
        return f.read().replace("\r\n", "\n")


def _write_lf(path: str, content: str) -> None:
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, "w", encoding="utf-8", newline="\n") as f:
        f.write(content.replace("\r\n", "\n"))


def write_texture_meta(meta_path: str, ref_meta_path: str, guid: str, tex_type: int, srgb: int, readable: int) -> None:
    txt = _read_lf(ref_meta_path)
    txt = re.sub(r"^guid:\s*[0-9a-f]{32}", f"guid: {guid}", txt, count=1, flags=re.M)
    txt = re.sub(r"sRGBTexture:\s*\d+", f"sRGBTexture: {srgb}", txt, count=1)
    txt = re.sub(r"textureType:\s*\d+", f"textureType: {tex_type}", txt, count=1)
    txt = re.sub(r"isReadable:\s*\d+", f"isReadable: {readable}", txt, count=1)
    txt = re.sub(r"maxTextureSize:\s*\d+", f"maxTextureSize: {TEX_SIZE}", txt)
    _write_lf(meta_path, txt)


def write_portrait_meta(meta_path: str, guid: str) -> None:
    txt = _read_lf(REF_PORTRAIT_META)
    txt = re.sub(r"^guid:\s*[0-9a-f]{32}", f"guid: {guid}", txt, count=1, flags=re.M)
    txt = re.sub(r"textureType:\s*\d+", "textureType: 8", txt, count=1)
    txt = re.sub(r"spriteMode:\s*\d+", "spriteMode: 1", txt, count=1)
    txt = re.sub(r"alphaIsTransparency:\s*\d+", "alphaIsTransparency: 1", txt, count=1)
    txt = re.sub(r"enableMipMap:\s*\d+", "enableMipMap: 0", txt, count=1)
    txt = re.sub(r"maxTextureSize:\s*\d+", f"maxTextureSize: {TEX_SIZE}", txt)
    _write_lf(meta_path, txt)


def write_fbx_meta(meta_path: str, guid: str, model_id: str) -> None:
    tpl = _read_lf(REF_FBX_META)
    body_mask = "01000000" * 13
    used_ids: Set[int] = set()
    lines = ["    clipAnimations:"]
    for clip_name, first_f, last_f, is_loop in CLIPS:
        iid = deterministic_internal_id(f"{model_id}:{clip_name}", used_ids)
        wrap = 2 if is_loop else 1
        lt = 1 if is_loop else 0
        lines.append(
            f"    - serializedVersion: 16\n"
            f"      name: {clip_name}\n"
            f"      takeName: {clip_name}\n"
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
    clips_block = "\n".join(lines) + "\n    isReadable: 0"

    out = re.sub(r"^guid:\s*[0-9a-f]{32}", f"guid: {guid}", tpl, count=1, flags=re.M)
    out = re.sub(r"    clipAnimations:.*?\n    isReadable:\s*\d+", clips_block, out, count=1, flags=re.S)
    out = re.sub(r"animationType:\s*\d+", "animationType: 2", out, count=1)
    out = re.sub(r"legacyGenerateAnimations:\s*\d+", "legacyGenerateAnimations: 4", out, count=1)
    out = re.sub(r"meshCompression:\s*\d+", "meshCompression: 0", out, count=1)
    out = re.sub(r"importAnimation:\s*\d+", "importAnimation: 1", out, count=1)
    out = re.sub(r"globalScale:\s*[\d.]+", "globalScale: 1", out, count=1)
    out = re.sub(r"useFileScale:\s*\d+", "useFileScale: 1", out, count=1)
    _write_lf(meta_path, out)


# ---------------------------------------------------------------------------
# PBR Texture Extraction (BEFORE weld/strip, all 4 maps 1024x1024 8-bit RGB)
# ---------------------------------------------------------------------------


def _save_packed_images(tag: str) -> Dict[str, str]:
    raw_dir = os.path.join(WORK_DIR, f"raw_{tag}")
    os.makedirs(raw_dir, exist_ok=True)
    saved: Dict[str, str] = {}
    for im in bpy.data.images:
        if im.packed_file is None:
            continue
        lname = (im.name or "").lower()
        out_p = os.path.join(raw_dir, f"{re.sub(r'[^a-z0-9_.-]+', '_', lname)}.png")
        im.filepath_raw = out_p
        im.file_format = "PNG"
        im.save()
        if "diffuse" in lname or "albedo" in lname or "basecolor" in lname or "base_color" in lname:
            saved["albedo"] = out_p
        elif "normal" in lname or "nrm" in lname:
            saved["normal"] = out_p
        elif "roughness" in lname or "metallic" in lname:
            saved["mr"] = out_p
    return saved


def _rasterize_3d_mask_to_uv(mesh_obj, size: int, mask_fn, blur: float = 2.0) -> np.ndarray:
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


def extract_all_pbr_maps(spec: BossSpec, raw_imgs: Dict[str, str], uv_mesh_obj) -> Tuple[Dict[str, str], float]:
    os.makedirs(TEXTURES_OUT, exist_ok=True)
    prefix = f"tex_{spec.model_id}"

    # 1. Albedo (1024x1024 8-bit RGB, sRGB)
    alb_img = Image.open(raw_imgs["albedo"]).convert("RGB").resize((TEX_SIZE, TEX_SIZE), Image.Resampling.LANCZOS)
    alb_path = os.path.join(TEXTURES_OUT, f"{prefix}_albedo.png")
    alb_img.save(alb_path, format="PNG", optimize=True)

    # 2. Normal (1024x1024 8-bit RGB, linear, unit-renormalized tangent vectors)
    nrm_img = Image.open(raw_imgs["normal"]).convert("RGB").resize((TEX_SIZE, TEX_SIZE), Image.Resampling.BILINEAR)
    n_arr = np.asarray(nrm_img, dtype=np.float32) / 255.0 * 2.0 - 1.0
    n_len = np.sqrt(np.maximum(1e-8, np.sum(n_arr * n_arr, axis=2, keepdims=True)))
    n_arr = np.clip((n_arr / n_len) * 0.5 + 0.5, 0.0, 1.0)
    nrm_path = os.path.join(TEXTURES_OUT, f"{prefix}_normal.png")
    Image.fromarray((n_arr * 255.0 + 0.5).astype(np.uint8), mode="RGB").save(nrm_path, format="PNG", optimize=True)

    # 3. Roughness (1024x1024 8-bit RGB, linear; green channel replicated to R=G=B for parity with db_110)
    mr_img = Image.open(raw_imgs["mr"]).convert("RGB").resize((TEX_SIZE, TEX_SIZE), Image.Resampling.BILINEAR)
    r_ch = np.asarray(mr_img, dtype=np.uint8)[:, :, 1]
    r_rgb = np.stack([r_ch, r_ch, r_ch], axis=-1)
    rgh_path = os.path.join(TEXTURES_OUT, f"{prefix}_roughness.png")
    Image.fromarray(r_rgb, mode="RGB").save(rgh_path, format="PNG", optimize=True)

    # 4. Emissive (1024x1024 8-bit RGB, sRGB)
    emi_path = os.path.join(TEXTURES_OUT, f"{prefix}_emissive.png")
    if spec.native_emissive and os.path.isfile(spec.native_emissive):
        em_img = Image.open(spec.native_emissive).convert("RGB").resize((TEX_SIZE, TEX_SIZE), Image.Resampling.LANCZOS)
        em_arr = np.asarray(em_img, dtype=np.float32) / 255.0
        glow_pct = float((em_arr.max(axis=2) > 0.05).mean() * 100.0)
        em_img.save(emi_path, format="PNG", optimize=True)
        print(f"  [EMISSIVE] {spec.model_id}: NATIVE active_glow_pixels={glow_pct:.2f}%", flush=True)
    elif spec.model_id == "db_126_beemote_glacial":
        # Extract glowing cyan belly runes/cracks, glowing brow eyes, and icy crystal tips from baked albedo
        alb = np.asarray(alb_img, dtype=np.float32) / 255.0
        r, g, b = alb[:, :, 0], alb[:, :, 1], alb[:, :, 2]
        lum = 0.299 * r + 0.587 * g + 0.114 * b

        # 3D zones on UV-preserved glacial toad mesh
        def belly_zone(co):
            dx = np.abs(co[:, 0]) / 0.36
            dz = np.clip(1.0 - np.abs(co[:, 2] - 0.88) / 0.52, 0.0, 1.0)
            return np.clip(1.0 - dx * dx, 0.0, 1.0) * dz * (co[:, 1] < -0.22)

        def eye_zone(co):
            d_l = np.linalg.norm(co - np.array([-0.14, -0.44, 1.54]), axis=1)
            d_r = np.linalg.norm(co - np.array([0.14, -0.44, 1.54]), axis=1)
            return np.clip(1.0 - np.minimum(d_l, d_r) / 0.12, 0.0, 1.0) * (co[:, 1] < -0.32)

        def crystal_zone(co):
            # Upper crown, shoulders, forearms, knee spires, dorsal/tail crystal clusters
            crown = (co[:, 2] > 1.56).astype(np.float32)
            shoulders = ((np.abs(co[:, 0]) > 0.34) & (co[:, 2] > 1.12)).astype(np.float32)
            forearms = ((np.abs(co[:, 0]) > 0.44) & (co[:, 2] > 0.60) & (co[:, 2] < 1.12)).astype(np.float32)
            knees = ((np.abs(co[:, 0]) > 0.18) & (co[:, 2] > 0.20) & (co[:, 2] < 0.46) & (co[:, 1] < -0.10)).astype(np.float32)
            back = ((co[:, 1] > 0.08) & (co[:, 2] > 0.10)).astype(np.float32)
            return np.clip(crown + shoulders + forearms + knees + back, 0.0, 1.0)

        m_belly = _rasterize_3d_mask_to_uv(uv_mesh_obj, TEX_SIZE, belly_zone, blur=2.2)
        m_eye = _rasterize_3d_mask_to_uv(uv_mesh_obj, TEX_SIZE, eye_zone, blur=1.8)
        m_crys = _rasterize_3d_mask_to_uv(uv_mesh_obj, TEX_SIZE, crystal_zone, blur=1.8)

        # Exclude green moss and neutral grey stone strictly
        not_moss = np.clip((b - g + 0.16) / 0.22, 0.0, 1.0)
        sat = np.maximum(np.maximum(r, g), b) - np.minimum(np.minimum(r, g), b)
        not_stone = np.clip((sat - 0.11) / 0.14, 0.0, 1.0)

        # Cyan glowing core & frost rune veins on belly/chest
        cyan_sig = np.clip((g - 0.56) / 0.28, 0.0, 1.0) * np.clip((b - 0.72) / 0.24, 0.0, 1.0)
        cyan_sig *= np.clip((b - r - 0.08) / 0.22, 0.0, 1.0) * np.clip((g - r - 0.02) / 0.22, 0.0, 1.0)
        cyan_veins = np.clip((lum - 0.70) / 0.22, 0.0, 1.0) * np.clip((b - r - 0.06) / 0.20, 0.0, 1.0)
        belly_em = np.maximum(cyan_sig, cyan_veins * 0.92) * np.clip(m_belly * 1.25, 0.0, 1.0) * not_moss * not_stone

        # Global bright cyan crystal tips & radiant magenta-ice crystals (strictly excluding mid-violet skin!)
        crys_cyan = np.clip((g - 0.62) / 0.25, 0.0, 1.0) * np.clip((b - 0.78) / 0.20, 0.0, 1.0) * np.clip((b - r - 0.08) / 0.20, 0.0, 1.0)
        crys_pink = np.clip((r - 0.68) / 0.22, 0.0, 1.0) * np.clip((b - 0.80) / 0.18, 0.0, 1.0) * np.clip((r - g - 0.16) / 0.18, 0.0, 1.0)
        crys_em_c = crys_cyan * np.clip(m_crys * 1.15, 0.0, 1.0) * not_moss * not_stone
        crys_em_p = crys_pink * np.clip(m_crys * 1.15, 0.0, 1.0) * not_moss * not_stone

        # Fierce glowing cyan eye slits under heavy brow
        eye_sig = np.clip((lum - 0.35) / 0.38, 0.0, 1.0) * np.clip((b - r + 0.04) / 0.24, 0.0, 1.0) * np.clip(m_eye * 1.6, 0.0, 1.0) * not_moss

        em = np.zeros_like(alb)
        em += belly_em[:, :, None] * np.array([0.22, 0.90, 1.00]) * 1.00
        em += crys_em_c[:, :, None] * np.array([0.36, 0.95, 1.00]) * 0.92
        em += crys_em_p[:, :, None] * np.array([0.82, 0.44, 1.00]) * 0.80
        em += eye_sig[:, :, None] * np.array([0.35, 0.96, 1.00]) * 0.95
        em = np.clip(em, 0.0, 1.0)

        glow_pct = float((em.max(axis=2) > 0.05).mean() * 100.0)
        assert 0.8 <= glow_pct <= 25.0, f"{spec.model_id}: extracted emissive coverage {glow_pct:.2f}% looks off!"
        Image.fromarray((em * 255.0 + 0.5).astype(np.uint8), mode="RGB").save(emi_path, format="PNG", optimize=True)
        print(f"  [EMISSIVE] {spec.model_id}: EXTRACTED active_glow_pixels={glow_pct:.2f}%", flush=True)
    else:
        raise ValueError(f"No emissive source for {spec.model_id}")

    # Hard check RGB 8-bit alpha=False on all 4 maps
    paths = {"albedo": alb_path, "normal": nrm_path, "roughness": rgh_path, "emissive": emi_path}
    for k, p in paths.items():
        with Image.open(p) as chk:
            assert chk.mode == "RGB" and chk.size == (TEX_SIZE, TEX_SIZE), f"{p}: bad format {chk.mode} {chk.size}"
    return paths, glow_pct


def assign_pbr_material(mesh_obj, model_id: str, tex_paths: Dict[str, str], em_strength: float) -> None:
    mesh_obj.data.materials.clear()
    mat = bpy.data.materials.new(name=f"Mat_{model_id}")
    mesh_obj.data.materials.append(mat)
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()

    out = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.location = (0, 0)
    out.location = (320, 0)
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])

    t_alb = nt.nodes.new("ShaderNodeTexImage")
    t_alb.image = bpy.data.images.load(tex_paths["albedo"], check_existing=False)
    t_alb.image.colorspace_settings.name = "sRGB"
    nt.links.new(t_alb.outputs["Color"], bsdf.inputs["Base Color"])

    t_rgh = nt.nodes.new("ShaderNodeTexImage")
    t_rgh.image = bpy.data.images.load(tex_paths["roughness"], check_existing=False)
    t_rgh.image.colorspace_settings.name = "Non-Color"
    nt.links.new(t_rgh.outputs["Color"], bsdf.inputs["Roughness"])

    t_nrm = nt.nodes.new("ShaderNodeTexImage")
    t_nrm.image = bpy.data.images.load(tex_paths["normal"], check_existing=False)
    t_nrm.image.colorspace_settings.name = "Non-Color"
    nrm_node = nt.nodes.new("ShaderNodeNormalMap")
    nrm_node.inputs["Strength"].default_value = 1.0
    nt.links.new(t_nrm.outputs["Color"], nrm_node.inputs["Color"])
    nt.links.new(nrm_node.outputs["Normal"], bsdf.inputs["Normal"])

    t_emi = nt.nodes.new("ShaderNodeTexImage")
    t_emi.image = bpy.data.images.load(tex_paths["emissive"], check_existing=False)
    t_emi.image.colorspace_settings.name = "sRGB"
    nt.links.new(t_emi.outputs["Color"], bsdf.inputs["Emission Color"])
    bsdf.inputs["Emission Strength"].default_value = float(em_strength)


def strip_material_image_nodes() -> None:
    for mat in list(bpy.data.materials):
        if mat.use_nodes and mat.node_tree is not None:
            nt = mat.node_tree
            for node in list(nt.nodes):
                if node.type == "TEX_IMAGE":
                    nt.nodes.remove(node)
    for img in list(bpy.data.images):
        if img.packed_file is not None:
            try:
                img.unpack(method="REMOVE")
            except RuntimeError:
                pass
        if img.users == 0:
            try:
                bpy.data.images.remove(img)
            except RuntimeError:
                pass
        else:
            img.filepath = ""
            img.filepath_raw = ""


# ---------------------------------------------------------------------------
# Import, Normalize (h=1.9, minZ=0, facing -Y), Weld-First Decimate
# ---------------------------------------------------------------------------


def import_and_clean_mesh(spec: BossSpec) -> Tuple[object, Dict[str, str], Dict[str, object]]:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    gc.collect()
    bpy.context.scene.render.fps = FPS

    bpy.ops.import_scene.gltf(filepath=spec.glb_path)
    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    assert len(meshes) >= 1, f"{spec.model_id}: no mesh in GLB"
    if len(meshes) > 1:
        bpy.ops.object.select_all(action="DESELECT")
        for o in meshes:
            o.select_set(True)
        bpy.context.view_layer.objects.active = meshes[0]
        bpy.ops.object.join()
    obj = [o for o in bpy.data.objects if o.type == "MESH"][0]
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.parent_clear(type="CLEAR_KEEP_TRANSFORM")
    for o in list(bpy.data.objects):
        if o != obj:
            bpy.data.objects.remove(o, do_unlink=True)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

    # Extract packed GLB textures strictly BEFORE weld/strip
    raw_imgs = _save_packed_images(spec.src_dir)
    assert {"albedo", "normal", "mr"}.issubset(raw_imgs.keys()), f"{spec.model_id}: missing textures {raw_imgs}"

    # Normalize exact height=1.900 and ground minZ=0.0
    n_v = len(obj.data.vertices)
    co = np.empty(n_v * 3, dtype=np.float32)
    obj.data.vertices.foreach_get("co", co)
    co = np.nan_to_num(co, nan=0.0, posinf=0.0, neginf=0.0).reshape(-1, 3)
    min_z = float(co[:, 2].min())
    max_z = float(co[:, 2].max())
    scale_f = TARGET_HEIGHT / max(max_z - min_z, 1e-5)
    co[:, 2] -= min_z
    co *= scale_f
    obj.data.vertices.foreach_set("co", co.ravel())
    obj.data.update()

    # Weld-first clean & decimate preserving UV seams
    topo = wfdc.weld_first_decimate_clean(
        obj,
        merge_dist=0.0001,
        target_tris=spec.target_tris,
        delimit={"UV", "MATERIAL", "SHARP"},
        recalc_normals=True,
        smooth_angle_deg=38.0,
    )
    after_tris = int(topo["after"]["tris"])
    # If heavy AI UV seam borders prevented reaching target, apply one gentle follow-up pass
    if after_tris > spec.tris_max:
        print(f"  [DECIMATE] {spec.model_id}: UV-delimited stopped at {after_tris} > {spec.tris_max}, applying fallback pass -> {spec.target_tris}", flush=True)
        wfdc.decimate_collapse_clean(
            obj,
            target_tris=spec.target_tris,
            delimit={"MATERIAL", "SHARP"},
            already_welded=True,
            recalc_normals=True,
        )
        wfdc.apply_smooth_angle(obj, smooth_angle_deg=38.0)

    # Final triangulation, loose/NaN sanitize & exact ground minZ=0.0
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    non_tri = [f for f in bm.faces if len(f.verts) > 3]
    if non_tri:
        bmesh.ops.triangulate(bm, faces=non_tri)
    loose_v = [v for v in bm.verts if not v.link_faces]
    if loose_v:
        bmesh.ops.delete(bm, geom=loose_v, context="VERTS")
    bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
    bm.to_mesh(obj.data)
    bm.free()
    obj.data.update()

    n_v2 = len(obj.data.vertices)
    co2 = np.empty(n_v2 * 3, dtype=np.float32)
    obj.data.vertices.foreach_get("co", co2)
    assert np.isfinite(co2).all(), f"{spec.model_id}: NaN/Inf after decimate!"
    co2 = co2.reshape(-1, 3)
    mz2 = float(co2[:, 2].min())
    xz2 = float(co2[:, 2].max())
    sf2 = TARGET_HEIGHT / max(xz2 - mz2, 1e-5)
    co2[:, 2] -= mz2
    co2 *= sf2
    obj.data.vertices.foreach_set("co", co2.ravel())
    obj.data.update()

    obj.name = spec.model_id
    obj.data.name = f"{spec.model_id}_MeshData"
    final_tris = len(obj.data.polygons)
    print(f"  [MESH] {spec.model_id}: welded={topo['after_weld']['tris']} -> final_tris={final_tris}, verts={len(obj.data.vertices)}", flush=True)
    return obj, raw_imgs, topo


# ---------------------------------------------------------------------------
# Bespoke Measured Skeleton Specifications (all <= 60 bones, facing -Y)
# ---------------------------------------------------------------------------


def _add_chain(out: List[BoneDef], prefix: str, pts: Sequence[Tuple[float, float, float]], parent: str, zone: str) -> None:
    prev = parent
    for i in range(len(pts) - 1):
        name = f"{prefix}_{i + 1}"
        out.append(BoneDef(name, pts[i], pts[i + 1], prev, zone, deform_skin=True))
        prev = name


def build_skeleton_spec(model_id: str) -> List[BoneDef]:
    b: List[BoneDef] = []

    if model_id == "db_124_rainha_aracnidea":
        # 49 bones: Root(1) + Core/Head/Mandibles/Abdomen(12) + 2 Main Arms(8) + 2 Sub-Arms(4) + 6 Spider Legs(24)
        b.append(BoneDef("Root", (0.0, 0.0, 0.0), (0.0, 0.0, 0.22), None, "root", deform_skin=False))
        b.append(BoneDef("Pelvis", (0.0, -0.02, 0.80), (0.0, -0.06, 0.96), "Root", "core"))
        b.append(BoneDef("Spine", (0.0, -0.06, 0.96), (0.0, -0.10, 1.18), "Pelvis", "core"))
        b.append(BoneDef("Chest", (0.0, -0.10, 1.18), (0.0, -0.12, 1.44), "Spine", "core"))
        b.append(BoneDef("Neck", (0.0, -0.12, 1.44), (0.0, -0.18, 1.56), "Chest", "head"))
        b.append(BoneDef("Head", (0.0, -0.18, 1.56), (0.0, -0.32, 1.84), "Neck", "head"))
        b.append(BoneDef("Jaw", (0.0, -0.26, 1.58), (0.0, -0.44, 1.50), "Head", "head"))
        b.append(BoneDef("Mandible_L", (-0.08, -0.30, 1.58), (-0.16, -0.48, 1.48), "Head", "head"))
        b.append(BoneDef("Mandible_R", (0.08, -0.30, 1.58), (0.16, -0.48, 1.48), "Head", "head"))

        # Bulbous translucent abdomen behind pelvis (+Y, purple egg sacs on flanks)
        b.append(BoneDef("Abdomen_01", (0.0, 0.06, 0.86), (0.0, 0.22, 0.72), "Pelvis", "abdomen"))
        b.append(BoneDef("Abdomen_02", (0.0, 0.22, 0.72), (0.0, 0.36, 0.48), "Abdomen_01", "abdomen"))
        b.append(BoneDef("Abdomen_03", (0.0, 0.36, 0.48), (0.0, 0.44, 0.24), "Abdomen_02", "abdomen"))
        b.append(BoneDef("Stinger", (0.0, 0.44, 0.24), (0.0, 0.46, 0.10), "Abdomen_03", "abdomen"))

        # 2 main humanoid arms (shoulders Z~1.44 -> hanging hands Z~0.86, X=+-0.52, Y=-0.22)
        for side, s in (("L", -1.0), ("R", 1.0)):
            _add_chain(
                b,
                f"Arm_{side}",
                [
                    (0.20 * s, -0.10, 1.42),
                    (0.35 * s, -0.08, 1.30),
                    (0.42 * s, -0.12, 1.10),
                    (0.50 * s, -0.20, 0.94),
                    (0.54 * s, -0.24, 0.82),
                ],
                "Chest",
                f"arm_{side}",
            )

        # 2 small raptorial front sub-arms under ribs (measured X=+-0.18, Y=-0.24->-0.50, Z=1.18->0.96)
        for side, s in (("L", -1.0), ("R", 1.0)):
            _add_chain(
                b,
                f"SubArm_{side}",
                [
                    (0.14 * s, -0.16, 1.20),
                    (0.20 * s, -0.34, 1.08),
                    (0.16 * s, -0.49, 0.96),
                ],
                "Spine",
                f"subarm_{side}",
            )

        # 6 REAL SPIDER LEGS measured directly from vertices (3 left + 3 right)
        for side, s in (("L", -1.0), ("R", 1.0)):
            # Front pair (FL / FR): hip->high knee (-0.44,-0.51,0.78)->tibia->foot (-0.59,-0.63,0.01)
            _add_chain(
                b,
                f"Leg_F{side}",
                [
                    (0.18 * s, -0.18, 0.72),
                    (0.44 * s, -0.50, 0.78),
                    (0.50 * s, -0.57, 0.45),
                    (0.56 * s, -0.61, 0.24),
                    (0.59 * s, -0.63, 0.01),
                ],
                "Pelvis",
                f"leg_F{side}",
            )
            # Middle pair (ML / MR): hip->knee (-0.45,-0.12,0.68)->tibia->foot (-0.61,-0.12,0.01)
            _add_chain(
                b,
                f"Leg_M{side}",
                [
                    (0.20 * s, -0.04, 0.72),
                    (0.44 * s, -0.12, 0.68),
                    (0.51 * s, -0.12, 0.45),
                    (0.56 * s, -0.12, 0.24),
                    (0.61 * s, -0.12, 0.01),
                ],
                "Pelvis",
                f"leg_M{side}",
            )
            # Rear pair (RL / RR): hip on abdomen->knee (-0.39,+0.27,0.64)->tibia->foot (-0.52,+0.42,0.01)
            _add_chain(
                b,
                f"Leg_R{side}",
                [
                    (0.20 * s, 0.14, 0.70),
                    (0.39 * s, 0.27, 0.64),
                    (0.43 * s, 0.32, 0.44),
                    (0.48 * s, 0.39, 0.24),
                    (0.52 * s, 0.42, 0.01),
                ],
                "Abdomen_01",
                f"leg_R{side}",
            )
        assert len(b) == 49
        return b

    if model_id == "db_126_beemote_glacial":
        # 32 bones: adapted BipedToadKing tailored to mossy violet crystal toad + curved 4-bone tail
        b.append(BoneDef("Root", (0.0, 0.0, 0.0), (0.0, 0.0, 0.22), None, "root", deform_skin=False))
        b.append(BoneDef("Pelvis", (0.0, 0.02, 0.42), (0.0, 0.00, 0.58), "Root", "core"))
        b.append(BoneDef("Belly", (0.0, -0.10, 0.56), (0.0, -0.52, 0.80), "Pelvis", "belly"))
        b.append(BoneDef("Spine", (0.0, 0.00, 0.58), (0.0, -0.02, 0.92), "Pelvis", "core"))
        b.append(BoneDef("Chest", (0.0, -0.02, 0.92), (0.0, -0.06, 1.24), "Spine", "core"))
        b.append(BoneDef("Neck", (0.0, -0.06, 1.24), (0.0, -0.14, 1.38), "Chest", "head"))
        b.append(BoneDef("Head", (0.0, -0.14, 1.38), (0.0, -0.32, 1.62), "Neck", "head"))
        b.append(BoneDef("Jaw", (0.0, -0.22, 1.40), (0.0, -0.44, 1.32), "Head", "head"))
        b.append(BoneDef("VocalSac", (0.0, -0.26, 1.30), (0.0, -0.48, 1.12), "Jaw", "vocal"))
        b.append(BoneDef("Crown", (0.0, -0.24, 1.62), (0.0, -0.30, 1.88), "Head", "head"))
        b.append(BoneDef("Dorsal_L", (-0.18, 0.08, 1.12), (-0.34, 0.22, 1.34), "Chest", "core"))
        b.append(BoneDef("Dorsal_R", (0.18, 0.08, 1.12), (0.34, 0.22, 1.34), "Chest", "core"))

        for side, s in (("L", -1.0), ("R", 1.0)):
            _add_chain(
                b,
                f"Arm_{side}",
                [
                    (0.34 * s, -0.06, 1.18),
                    (0.50 * s, -0.12, 1.12),
                    (0.58 * s, -0.16, 0.88),
                    (0.63 * s, -0.20, 0.66),
                    (0.64 * s, -0.22, 0.48),
                ],
                "Chest",
                f"arm_{side}",
            )
            _add_chain(
                b,
                f"Leg_{side}",
                [
                    (0.24 * s, -0.02, 0.44),
                    (0.32 * s, -0.12, 0.28),
                    (0.34 * s, -0.18, 0.12),
                    (0.34 * s, -0.28, 0.04),
                    (0.34 * s, -0.38, 0.01),
                ],
                "Pelvis",
                f"leg_{side}",
            )

        # Curved thick tail sweeping +Y and curling toward -X (measured from vertices!)
        _add_chain(
            b,
            "Tail",
            [
                (0.03, 0.14, 0.48),
                (-0.01, 0.26, 0.43),
                (-0.08, 0.36, 0.32),
                (-0.19, 0.48, 0.20),
                (-0.31, 0.62, 0.12),
            ],
            "Pelvis",
            "tail",
        )
        assert len(b) == 32
        return b

    if model_id == "db_127_hidra_tri_elemental":
        # 42 bones: Root(1) + Core(4) + 3 Elemental Heads(15) + 2 Arms(8) + 2 Legs(8) + 6-bone Curved Tail(6)
        b.append(BoneDef("Root", (0.0, 0.0, 0.0), (0.0, 0.0, 0.22), None, "root", deform_skin=False))
        b.append(BoneDef("Pelvis", (0.03, 0.02, 0.42), (0.03, -0.02, 0.58), "Root", "core"))
        b.append(BoneDef("Spine", (0.03, -0.02, 0.58), (0.03, -0.06, 0.84), "Pelvis", "core"))
        b.append(BoneDef("Chest", (0.03, -0.06, 0.84), (0.03, -0.10, 1.08), "Spine", "core"))
        b.append(BoneDef("Dorsal_Fin", (0.03, 0.12, 0.72), (0.03, 0.34, 1.02), "Chest", "core"))

        # FIRE HEAD (-X, viewer-left, character-right)
        b.append(BoneDef("Neck_Fire_1", (-0.14, -0.12, 1.04), (-0.24, -0.20, 1.20), "Chest", "fire"))
        b.append(BoneDef("Neck_Fire_2", (-0.24, -0.20, 1.20), (-0.33, -0.32, 1.38), "Neck_Fire_1", "fire"))
        b.append(BoneDef("Head_Fire", (-0.33, -0.32, 1.38), (-0.44, -0.60, 1.50), "Neck_Fire_2", "fire"))
        b.append(BoneDef("Jaw_Fire", (-0.35, -0.36, 1.36), (-0.44, -0.60, 1.29), "Head_Fire", "fire"))
        b.append(BoneDef("Crest_Fire", (-0.34, -0.32, 1.56), (-0.34, -0.26, 1.75), "Head_Fire", "fire"))

        # FROST/PLASMA HEAD (Center X~0.03)
        b.append(BoneDef("Neck_Frost_1", (0.03, -0.12, 1.08), (0.03, -0.20, 1.26), "Chest", "frost"))
        b.append(BoneDef("Neck_Frost_2", (0.03, -0.20, 1.26), (0.03, -0.28, 1.46), "Neck_Frost_1", "frost"))
        b.append(BoneDef("Head_Frost", (0.03, -0.28, 1.46), (0.04, -0.68, 1.58), "Neck_Frost_2", "frost"))
        b.append(BoneDef("Jaw_Frost", (0.03, -0.34, 1.44), (0.04, -0.66, 1.36), "Head_Frost", "frost"))
        b.append(BoneDef("Crest_Frost", (0.03, -0.30, 1.66), (0.04, -0.32, 1.88), "Head_Frost", "frost"))

        # VENOM HEAD (+X, viewer-right, character-left)
        b.append(BoneDef("Neck_Venom_1", (0.18, -0.12, 1.04), (0.30, -0.19, 1.20), "Chest", "venom"))
        b.append(BoneDef("Neck_Venom_2", (0.30, -0.19, 1.20), (0.40, -0.32, 1.38), "Neck_Venom_1", "venom"))
        b.append(BoneDef("Head_Venom", (0.40, -0.32, 1.38), (0.48, -0.60, 1.48), "Neck_Venom_2", "venom"))
        b.append(BoneDef("Jaw_Venom", (0.40, -0.36, 1.36), (0.48, -0.60, 1.28), "Head_Venom", "venom"))
        b.append(BoneDef("Crest_Venom", (0.42, -0.32, 1.54), (0.42, -0.26, 1.72), "Head_Venom", "venom"))

        # 2 clawed arms
        _add_chain(
            b,
            "Arm_L",
            [
                (-0.22, -0.08, 0.98),
                (-0.30, -0.10, 0.94),
                (-0.34, -0.16, 0.78),
                (-0.33, -0.22, 0.64),
                (-0.31, -0.26, 0.54),
            ],
            "Chest",
            "arm_L",
        )
        _add_chain(
            b,
            "Arm_R",
            [
                (0.26, -0.10, 0.98),
                (0.34, -0.13, 0.94),
                (0.38, -0.17, 0.78),
                (0.37, -0.22, 0.64),
                (0.35, -0.26, 0.54),
            ],
            "Chest",
            "arm_R",
        )

        # 2 muscular dragon legs
        _add_chain(
            b,
            "Leg_L",
            [
                (-0.16, -0.02, 0.46),
                (-0.19, -0.12, 0.32),
                (-0.24, -0.10, 0.14),
                (-0.26, -0.18, 0.04),
                (-0.27, -0.30, 0.01),
            ],
            "Pelvis",
            "leg_L",
        )
        _add_chain(
            b,
            "Leg_R",
            [
                (0.20, -0.02, 0.46),
                (0.25, -0.12, 0.32),
                (0.30, -0.10, 0.14),
                (0.32, -0.18, 0.04),
                (0.33, -0.30, 0.01),
            ],
            "Pelvis",
            "leg_R",
        )

        # 6-bone curved tail sweeping +Y -> -X and curling upward at tip (measured!)
        _add_chain(
            b,
            "Tail",
            [
                (0.10, 0.14, 0.34),
                (0.38, 0.28, 0.22),
                (0.42, 0.48, 0.23),
                (0.18, 0.63, 0.27),
                (-0.20, 0.62, 0.20),
                (-0.48, 0.46, 0.20),
                (-0.54, 0.31, 0.48),
            ],
            "Pelvis",
            "tail",
        )
        assert len(b) == 42
        return b

    raise ValueError(f"Unknown model_id: {model_id}")


def build_armature(model_id: str, bone_defs: Sequence[BoneDef]):
    arm_data = bpy.data.armatures.new(f"{model_id}_ArmData")
    arm_obj = bpy.data.objects.new("Armature", arm_data)
    bpy.context.collection.objects.link(arm_obj)

    bpy.ops.object.select_all(action="DESELECT")
    arm_obj.select_set(True)
    bpy.context.view_layer.objects.active = arm_obj
    bpy.ops.object.mode_set(mode="EDIT")

    eb_map: Dict[str, object] = {}
    for bd in bone_defs:
        eb = arm_data.edit_bones.new(bd.name)
        head = Vector(bd.head)
        tail = Vector(bd.tail)
        if (tail - head).length < 1e-4:
            tail = head + Vector((0.0, 0.0, 0.02))
        eb.head = head
        eb.tail = tail
        # Keep every bone use_deform=True so FBX export preserves full hierarchy (incl. Root)
        eb.use_deform = True
        eb.use_connect = False
        if bd.parent and bd.parent in eb_map:
            eb.parent = eb_map[bd.parent]
        eb_map[bd.name] = eb

    bpy.ops.object.mode_set(mode="OBJECT")
    arm_data.display_type = "WIRE"
    arm_obj.show_in_front = True
    return arm_obj


# ---------------------------------------------------------------------------
# Strict Zone-Isolated Skin Weighting (zero cross-head / cross-leg bleed!)
# ---------------------------------------------------------------------------


def _point_to_segments_dist(pts: np.ndarray, seg_a: np.ndarray, seg_b: np.ndarray) -> np.ndarray:
    ab = seg_b - seg_a
    ab2 = np.maximum((ab * ab).sum(axis=1), 1e-10)
    n = pts.shape[0]
    m = seg_a.shape[0]
    out = np.empty((n, m), dtype=np.float32)
    chunk = 2048
    for i0 in range(0, n, chunk):
        i1 = min(n, i0 + chunk)
        p = pts[i0:i1, None, :]
        ap = p - seg_a[None, :, :]
        t = np.clip((ap * ab[None, :, :]).sum(axis=2) / ab2[None, :], 0.0, 1.0)
        proj = seg_a[None, :, :] + t[:, :, None] * ab[None, :, :]
        diff = p - proj
        out[i0:i1] = np.sqrt((diff * diff).sum(axis=2))
    return out


def _zone_multipliers_and_masks(
    model_id: str, co: np.ndarray, skin_defs: Sequence[BoneDef]
) -> Tuple[np.ndarray, Optional[np.ndarray]]:
    n = co.shape[0]
    m = len(skin_defs)
    mult = np.ones((n, m), dtype=np.float32)
    # allow_mask: if provided, vertices outside allowed zones have hard 0 weight after smoothing
    allow = np.ones((n, m), dtype=np.float32)

    x, y, z = co[:, 0], co[:, 1], co[:, 2]
    zones = [bd.zone for bd in skin_defs]

    if model_id == "db_124_rainha_aracnidea":
        is_abdomen = (y > 0.04) & (z < 1.12) & (np.abs(x) < 0.34)
        for j, zn in enumerate(zones):
            if zn == "abdomen":
                mult[:, j] = np.where(is_abdomen, 0.72, 6.0)
                allow[:, j] = np.where((y > -0.02) & (z < 1.18) & (np.abs(x) < 0.38), 1.0, 0.0)
            elif zn.startswith("leg_F"):
                sgn = -1.0 if zn.endswith("L") else 1.0
                ok = (x * sgn > 0.16) & (y < -0.28) & (z < 0.86)
                mult[:, j] = np.where(ok, 0.70, 9.0)
                allow[:, j] = np.where((x * sgn > 0.08) & (y < -0.18) & (z < 0.90), 1.0, 0.0)
            elif zn.startswith("leg_M"):
                sgn = -1.0 if zn.endswith("L") else 1.0
                ok = (x * sgn > 0.16) & (y >= -0.28) & (y <= 0.14) & (z < 0.79)
                mult[:, j] = np.where(ok, 0.70, 9.0)
                allow[:, j] = np.where((x * sgn > 0.08) & (y >= -0.34) & (y <= 0.18) & (z < 0.82), 1.0, 0.0)
            elif zn.startswith("leg_R"):
                sgn = -1.0 if zn.endswith("L") else 1.0
                ok = (x * sgn > 0.16) & (y > 0.14) & (z < 0.78)
                mult[:, j] = np.where(ok, 0.70, 9.0)
                allow[:, j] = np.where((x * sgn > 0.08) & (y > 0.06) & (z < 0.82), 1.0, 0.0)
            elif zn.startswith("arm_"):
                sgn = -1.0 if zn.endswith("L") else 1.0
                ok = (x * sgn > 0.22) & (z >= 0.78)
                mult[:, j] = np.where(ok, 0.72, 7.5)
                allow[:, j] = np.where((x * sgn > 0.14) & (z >= 0.76), 1.0, 0.0)
            elif zn.startswith("subarm_"):
                sgn = -1.0 if zn.endswith("L") else 1.0
                ok = (x * sgn > 0.08) & (x * sgn < 0.34) & (y < -0.22) & (z >= 0.88) & (z <= 1.28)
                mult[:, j] = np.where(ok, 0.68, 8.0)
                allow[:, j] = np.where((x * sgn > 0.02) & (x * sgn < 0.38) & (y < -0.14) & (z >= 0.84) & (z <= 1.32), 1.0, 0.0)
            elif zn == "head":
                mult[:, j] = np.where(z >= 1.46, 0.78, 5.5)
                allow[:, j] = np.where(z >= 1.38, 1.0, 0.0)
        return mult, allow

    if model_id == "db_126_beemote_glacial":
        for j, zn in enumerate(zones):
            if zn.startswith("arm_"):
                sgn = -1.0 if zn.endswith("L") else 1.0
                # Measured gap between belly/ribs and arms sits at |x| = 0.44..0.46
                ok = (x * sgn > 0.46) & (z >= 0.42) & (z <= 1.28)
                mult[:, j] = np.where(ok, 0.72, 9.0)
                allow[:, j] = np.where((x * sgn > 0.43) & (z >= 0.40) & (z <= 1.32), 1.0, 0.0)
            elif zn.startswith("leg_"):
                sgn = -1.0 if zn.endswith("L") else 1.0
                ok = (x * sgn > -0.02) & (z <= 0.50) & (y <= 0.16)
                mult[:, j] = np.where(ok, 0.76, 5.5)
                allow[:, j] = np.where((x * sgn > -0.08) & (z <= 0.56) & (y <= 0.22), 1.0, 0.0)
            elif zn == "tail":
                ok = (y >= 0.14) & (z <= 0.58)
                mult[:, j] = np.where(ok, 0.74, 6.5)
                allow[:, j] = np.where((y >= 0.06) & (z <= 0.64), 1.0, 0.0)
            elif zn == "belly":
                mult[:, j] = np.where((y <= -0.18) & (z >= 0.44) & (z <= 1.18) & (np.abs(x) < 0.42), 0.78, 5.0)
                allow[:, j] = np.where((np.abs(x) < 0.45), 1.0, 0.0)
            elif zn == "core":
                in_core = (np.abs(x) < 0.45) | (z >= 1.16)
                mult[:, j] = np.where(in_core, 0.85, 6.5)
                allow[:, j] = np.where((np.abs(x) < 0.48) | (z >= 1.12), 1.0, 0.0)
            elif zn == "vocal":
                mult[:, j] = np.where((y <= -0.24) & (z >= 1.10) & (z <= 1.42), 0.80, 4.5)
            elif zn == "head":
                mult[:, j] = np.where(z >= 1.30, 0.80, 4.8)
        return mult, allow

    if model_id == "db_127_hidra_tri_elemental":
        # CRITICAL: hard isolation between Fire (-X), Frost (center), Venom (+X), Tail, Arms, Legs!
        head_band = z >= 1.12
        is_fire = head_band & (x < -0.17)
        is_frost = head_band & (x >= -0.17) & (x <= 0.22)
        is_venom = head_band & (x > 0.22)
        is_tail = (z <= 0.58) & (y >= 0.12) & ~((np.abs(x) < 0.36) & (y < 0.18))
        for j, zn in enumerate(zones):
            if zn == "fire":
                mult[:, j] = np.where(is_fire, 0.68, 12.0)
                allow[:, j] = np.where((z >= 1.00) & (x < -0.13), 1.0, 0.0)
            elif zn == "frost":
                mult[:, j] = np.where(is_frost, 0.68, 12.0)
                allow[:, j] = np.where((z >= 1.02) & (x >= -0.21) & (x <= 0.26), 1.0, 0.0)
            elif zn == "venom":
                mult[:, j] = np.where(is_venom, 0.68, 12.0)
                allow[:, j] = np.where((z >= 1.00) & (x > 0.18), 1.0, 0.0)
            elif zn == "tail":
                mult[:, j] = np.where(is_tail, 0.68, 10.0)
                allow[:, j] = np.where((z <= 0.64) & (y >= 0.06), 1.0, 0.0)
            elif zn == "arm_L":
                ok = (x < -0.28) & (z >= 0.58) & (z <= 1.04) & (y < 0.12)
                mult[:, j] = np.where(ok, 0.68, 9.5)
                allow[:, j] = np.where((x < -0.26) & (z >= 0.56) & (z <= 1.08) & (y < 0.16), 1.0, 0.0)
            elif zn == "arm_R":
                ok = (x > 0.32) & (z >= 0.58) & (z <= 1.04) & (y < 0.12)
                mult[:, j] = np.where(ok, 0.68, 9.5)
                allow[:, j] = np.where((x > 0.30) & (z >= 0.56) & (z <= 1.08) & (y < 0.16), 1.0, 0.0)
            elif zn.startswith("leg_"):
                sgn = -1.0 if zn.endswith("L") else 1.0
                ok = (x * sgn > -0.02) & (z <= 0.49) & (y < 0.18)
                mult[:, j] = np.where(ok, 0.74, 8.0)
                allow[:, j] = np.where((x * sgn > -0.08) & (z <= 0.53) & (y < 0.24), 1.0, 0.0)
            elif zn == "core":
                # Keep core strictly out of the 3 heads, curved tail tip, and outer arms
                in_core = (~(is_fire | is_frost | is_venom | is_tail)) & (z < 1.24) & (x > -0.29) & (x < 0.33)
                mult[:, j] = np.where(in_core, 0.85, 6.5)
                allow[:, j] = np.where((z < 1.28) & (~((z < 0.52) & (y > 0.30))) & (x > -0.32) & (x < 0.36), 1.0, 0.0)
        return mult, allow

    return mult, None


def _keep_top_k_normalize(weights: np.ndarray, k: int = 4) -> np.ndarray:
    n, m = weights.shape
    kk = min(k, m)
    top_idx = np.argpartition(weights, kth=m - kk, axis=1)[:, m - kk :]
    pruned = np.zeros_like(weights)
    rows = np.arange(n)[:, None]
    pruned[rows, top_idx] = weights[rows, top_idx]
    pruned[pruned < 1e-4] = 0.0
    s = pruned.sum(axis=1, keepdims=True)
    # Handle any zero row safely by assigning to fallback later
    good = s[:, 0] > 1e-8
    pruned[good] /= s[good]
    return pruned


def skin_mesh_strict(mesh_obj, arm_obj, bone_defs: Sequence[BoneDef], model_id: str, smooth_passes: int = 3) -> Dict[str, object]:
    me = mesh_obj.data
    n_verts = len(me.vertices)
    co = np.empty(n_verts * 3, dtype=np.float32)
    me.vertices.foreach_get("co", co)
    co = co.reshape(-1, 3)

    skin_defs = [bd for bd in bone_defs if bd.deform_skin]
    n_skin = len(skin_defs)
    seg_a = np.array([bd.head for bd in skin_defs], dtype=np.float32)
    seg_b = np.array([bd.tail for bd in skin_defs], dtype=np.float32)

    raw_dist = _point_to_segments_dist(co, seg_a, seg_b)
    mult, allow = _zone_multipliers_and_masks(model_id, co, skin_defs)
    eff_dist = raw_dist * mult

    sigma = 0.13 if model_id == "db_124_rainha_aracnidea" else 0.15
    k_init = min(6, n_skin)
    pidx = np.argpartition(eff_dist, kth=k_init - 1, axis=1)[:, :k_init]
    weights = np.zeros((n_verts, n_skin), dtype=np.float32)
    rows = np.arange(n_verts)[:, None]
    dsel = eff_dist[rows, pidx]
    dmin = dsel.min(axis=1, keepdims=True)
    w_sel = np.exp(-np.square((dsel - dmin) / sigma))
    w_sel /= np.maximum(w_sel.sum(axis=1, keepdims=True), 1e-8)
    weights[rows, pidx] = w_sel

    if allow is not None:
        # Hard-clamp cross-zone leakage immediately
        weights *= allow
        bad = weights.sum(axis=1) <= 1e-6
        if bad.any():
            nearest = np.argmin(eff_dist[bad], axis=1)
            weights[np.where(bad)[0], nearest] = 1.0
        weights /= np.maximum(weights.sum(axis=1, keepdims=True), 1e-8)

    # Edge-adjacency Laplacian smoothing (keeps weights smooth across limb joints)
    if smooth_passes > 0 and len(me.edges) > 0:
        n_e = len(me.edges)
        ev = np.empty(n_e * 2, dtype=np.int32)
        me.edges.foreach_get("vertices", ev)
        ev = ev.reshape(-1, 2)
        u_idx = ev[:, 0]
        v_idx = ev[:, 1]
        deg = np.zeros(n_verts, dtype=np.float32)
        np.add.at(deg, u_idx, 1.0)
        np.add.at(deg, v_idx, 1.0)
        inv_deg = 1.0 / np.maximum(deg, 1.0)

        for _ in range(smooth_passes):
            acc = np.zeros_like(weights)
            np.add.at(acc, u_idx, weights[v_idx])
            np.add.at(acc, v_idx, weights[u_idx])
            weights = 0.55 * weights + 0.45 * (acc * inv_deg[:, None])
            if allow is not None:
                weights *= allow
                zero_rows = weights.sum(axis=1) <= 1e-6
                if zero_rows.any():
                    nearest = np.argmin(eff_dist[zero_rows], axis=1)
                    weights[np.where(zero_rows)[0], nearest] = 1.0
            weights /= np.maximum(weights.sum(axis=1, keepdims=True), 1e-8)

    # Prune strictly to top-4 and renormalize (guarantee unweighted == 0 & max_weights <= 4)
    weights = _keep_top_k_normalize(weights, k=4)
    zero_rows = weights.sum(axis=1) <= 1e-6
    if zero_rows.any():
        nearest = np.argmin(eff_dist[zero_rows], axis=1)
        weights[np.where(zero_rows)[0], nearest] = 1.0

    # Extra sanity check on Hydra 3-head isolation: zero cross-head bleed!
    cross_head_violations = 0
    if model_id == "db_127_hidra_tri_elemental":
        fire_cols = [j for j, bd in enumerate(skin_defs) if bd.zone == "fire"]
        frost_cols = [j for j, bd in enumerate(skin_defs) if bd.zone == "frost"]
        venom_cols = [j for j, bd in enumerate(skin_defs) if bd.zone == "venom"]
        wf = weights[:, fire_cols].sum(axis=1)
        wc = weights[:, frost_cols].sum(axis=1)
        wv = weights[:, venom_cols].sum(axis=1)
        # No vertex should carry > 0.01 weight from two distinct elemental heads simultaneously!
        dual = ((wf > 0.01) & (wc > 0.01)) | ((wf > 0.01) & (wv > 0.01)) | ((wc > 0.01) & (wv > 0.01))
        cross_head_violations = int(dual.sum())
        if cross_head_violations > 0:
            for vi in np.where(dual)[0]:
                grp_sums = [("fire", wf[vi], fire_cols), ("frost", wc[vi], frost_cols), ("venom", wv[vi], venom_cols)]
                grp_sums.sort(key=lambda t: t[1], reverse=True)
                for _, _, cols in grp_sums[1:]:
                    weights[vi, cols] = 0.0
            weights /= np.maximum(weights.sum(axis=1, keepdims=True), 1e-8)
            # Re-verify
            wf2 = weights[:, fire_cols].sum(axis=1)
            wc2 = weights[:, frost_cols].sum(axis=1)
            wv2 = weights[:, venom_cols].sum(axis=1)
            cross_head_violations = int((((wf2 > 0.01) & (wc2 > 0.01)) | ((wf2 > 0.01) & (wv2 > 0.01)) | ((wc2 > 0.01) & (wv2 > 0.01))).sum())
            assert cross_head_violations == 0, f"Hydra cross-head bleed remained: {cross_head_violations}"

    # Assign vertex groups & Armature modifier
    mesh_obj.vertex_groups.clear()
    vg_list = [mesh_obj.vertex_groups.new(name=bd.name) for bd in skin_defs]
    for vi in range(n_verts):
        row = weights[vi]
        nz = np.nonzero(row > 0.0)[0]
        if len(nz) == 0:
            j_best = int(np.argmin(eff_dist[vi]))
            vg_list[j_best].add([vi], 1.0, "REPLACE")
        else:
            for j in nz[:4]:
                vg_list[int(j)].add([vi], float(row[j]), "REPLACE")

    mesh_obj.parent = arm_obj
    mesh_obj.matrix_parent_inverse = arm_obj.matrix_world.inverted()
    for mod in list(mesh_obj.modifiers):
        if mod.type == "ARMATURE":
            mesh_obj.modifiers.remove(mod)
    amod = mesh_obj.modifiers.new("Armature", "ARMATURE")
    amod.object = arm_obj
    amod.use_vertex_groups = True

    unweighted = sum(1 for v in me.vertices if len(v.groups) == 0)
    max_inf = max((len(v.groups) for v in me.vertices), default=0)
    assert unweighted == 0, f"{model_id}: {unweighted} unweighted verts!"
    assert max_inf <= 4, f"{model_id}: max_inf {max_inf} > 4!"
    return {
        "total_bones": len(bone_defs),
        "skin_bones": n_skin,
        "unweighted": unweighted,
        "max_inf": max_inf,
        "cross_head_violations": cross_head_violations,
    }


# ---------------------------------------------------------------------------
# Bespoke 8-Clip Animation Authoring (exact loop seam copy + Walk Root XY = 0)
# ---------------------------------------------------------------------------


def _world_rot_to_local(pb, rx_deg: float, ry_deg: float, rz_deg: float) -> Euler:
    r_rest = pb.bone.matrix_local.to_3x3()
    r_world = Euler(
        (math.radians(rx_deg), math.radians(ry_deg), math.radians(rz_deg)),
        "XYZ",
    ).to_matrix()
    return (r_rest.transposed() @ r_world @ r_rest).to_euler("XYZ")


def _world_loc_to_local(pb, lx: float, ly: float, lz: float) -> Vector:
    r_rest = pb.bone.matrix_local.to_3x3()
    return r_rest.transposed() @ Vector((lx, ly, lz))


def _sample_pose(
    model_id: str, clip_name: str, u: float, bone_names: Set[str]
) -> Dict[str, Tuple[Tuple[float, float, float], Tuple[float, float, float], Tuple[float, float, float]]]:
    """Returns dict[bone_name] = (world_loc, world_rot_deg_xyz, scale)."""
    out: Dict[str, Tuple[Tuple[float, float, float], Tuple[float, float, float], Tuple[float, float, float]]] = {}

    def set_b(name: str, rot=(0.0, 0.0, 0.0), loc=(0.0, 0.0, 0.0), scl=(1.0, 1.0, 1.0)) -> None:
        if name in bone_names:
            out[name] = (loc, rot, scl)

    key = clip_name.lower()
    ph = 2.0 * math.pi * u
    s1 = math.sin(ph)
    c1 = math.cos(ph)
    s2 = math.sin(2.0 * ph)
    bell = math.sin(math.pi * max(0.0, min(1.0, u)))
    sharp = bell * bell

    # Global Root ALWAYS stays anchored at origin (zero XY/Z drift on Walk!)
    set_b("Root", rot=(0.0, 0.0, 0.0), loc=(0.0, 0.0, 0.0), scl=(1.0, 1.0, 1.0))

    # Common base locomotion / combat envelopes (world axes: +X tilts forward/opens jaw, -X rears back/raises hanging limbs, -sgn*Y lifts limb outward)
    if key == "spawn":
        dip = 1.0 - (1.0 - (1.0 - u) ** 2)
        set_b("Pelvis", rot=(14.0 * dip, 0.0, 0.0), loc=(0.0, 0.0, -0.16 * dip))
        set_b("Spine", rot=(16.0 * dip - 8.0 * bell, 0.0, 0.0))
        set_b("Chest", rot=(10.0 * dip - 10.0 * bell, 0.0, 0.0))
    elif key == "idle":
        set_b("Pelvis", rot=(1.8 * s1, 0.0, 1.4 * c1), loc=(0.0, 0.0, 0.02 * s1))
        set_b("Spine", rot=(2.4 * s1, 0.0, 1.6 * c1))
        set_b("Chest", rot=(2.6 * c1, 0.0, 1.2 * s1))
    elif key == "walk":
        set_b("Pelvis", rot=(4.0 + 2.5 * s2, 2.5 * s1, 3.5 * s1), loc=(0.0, 0.0, 0.03 * abs(s1)))
        set_b("Spine", rot=(4.0, -2.0 * s1, -3.0 * s1))
        set_b("Chest", rot=(2.5, -1.8 * s1, -2.5 * s1))
    elif key == "attack":
        wind = math.sin(math.pi * min(1.0, u / 0.35)) if u < 0.35 else 0.0
        strike = math.sin(math.pi * min(1.0, max(0.0, (u - 0.30) / 0.35))) if u >= 0.30 else 0.0
        set_b("Pelvis", rot=(-6.0 * wind + 10.0 * strike, 0.0, 0.0), loc=(0.0, -0.05 * strike, -0.04 * strike))
        set_b("Spine", rot=(-10.0 * wind + 14.0 * strike, 0.0, 0.0))
        set_b("Chest", rot=(-10.0 * wind + 16.0 * strike, 0.0, 0.0))
    elif key == "defend":
        set_b("Pelvis", rot=(8.0 * bell, 0.0, 0.0), loc=(0.0, 0.0, -0.08 * bell))
        set_b("Spine", rot=(12.0 * bell, 0.0, 0.0))
        set_b("Chest", rot=(8.0 * bell, 0.0, 0.0))
    elif key == "castmagic":
        set_b("Pelvis", rot=(-4.0 * bell, 0.0, 0.0), loc=(0.0, 0.0, 0.04 * bell))
        set_b("Spine", rot=(-9.0 * bell, 0.0, 0.0))
        set_b("Chest", rot=(-12.0 * bell, 0.0, 0.0))
    elif key == "skill":
        set_b("Pelvis", rot=(-8.0 * bell, 0.0, 3.0 * s2), loc=(0.0, 0.0, 0.05 * bell))
        set_b("Spine", rot=(-12.0 * bell, 0.0, 4.0 * s2))
        set_b("Chest", rot=(-14.0 * bell, 0.0, 5.0 * s2))
    elif key == "death":
        fall = min(1.0, u * 1.25) ** 2
        set_b("Pelvis", rot=(64.0 * fall, 0.0, 10.0 * fall), loc=(0.0, 0.0, -0.48 * fall))
        set_b("Spine", rot=(22.0 * fall, 0.0, 6.0 * fall))
        set_b("Chest", rot=(14.0 * fall, 0.0, 0.0))

    # Boss-specific anatomical motion (exact world axes!)
    if model_id == "db_124_rainha_aracnidea":
        set_b(
            "Head",
            rot=(
                -4.0 * s1 if key == "idle" else (-14.0 * bell if key in ("castmagic", "skill") else 0.0),
                0.0,
                5.0 * c1 if key == "idle" else 0.0,
            ),
        )
        m_open = (
            8.0 * (0.5 + 0.5 * s2)
            if key == "idle"
            else (26.0 * sharp if key in ("attack", "skill") else (20.0 * bell if key == "castmagic" else 0.0))
        )
        set_b("Mandible_L", rot=(0.0, 0.0, -m_open))
        set_b("Mandible_R", rot=(0.0, 0.0, m_open))
        set_b("Jaw", rot=(m_open * 0.65, 0.0, 0.0))

        # Bulbous abdomen authentic bounce & sway
        abd_amp = 4.0 if key == "idle" else (6.5 if key == "walk" else (10.0 if key in ("attack", "castmagic", "skill") else 4.5))
        set_b("Abdomen_01", rot=(abd_amp * c1, 0.0, abd_amp * 0.7 * s1))
        set_b("Abdomen_02", rot=(abd_amp * 0.7 * s1, 0.0, abd_amp * 0.6 * c1))
        set_b("Abdomen_03", rot=(abd_amp * 0.5 * c1, 0.0, abd_amp * 0.5 * s1))
        set_b("Stinger", rot=(-14.0 * sharp if key in ("attack", "skill") else -5.0 * s1, 0.0, 0.0))

        # Main humanoid arms (-X lifts forward, -sgn*Y lifts outward)
        for side, sgn in (("L", -1.0), ("R", 1.0)):
            if key == "idle":
                set_b(f"Arm_{side}_1", rot=(-5.0 * s1, -sgn * (4.0 + 3.0 * c1), 0.0))
                set_b(f"Arm_{side}_2", rot=(-12.0 + 4.0 * c1, 0.0, 0.0))
            elif key == "walk":
                sw = math.sin(ph + (0.0 if sgn < 0 else math.pi))
                set_b(f"Arm_{side}_1", rot=(18.0 * sw, -sgn * 4.0, 0.0))
                set_b(f"Arm_{side}_2", rot=(-14.0 - 8.0 * abs(sw), 0.0, 0.0))
            elif key == "attack":
                set_b(f"Arm_{side}_1", rot=(-58.0 * bell, -sgn * 24.0 * bell, 0.0))
                set_b(f"Arm_{side}_2", rot=(-28.0 * bell, 0.0, sgn * 10.0 * bell))
            elif key in ("castmagic", "skill"):
                set_b(f"Arm_{side}_1", rot=(-52.0 * bell, -sgn * 34.0 * bell, 0.0))
                set_b(f"Arm_{side}_2", rot=(-24.0 * bell, 0.0, sgn * 14.0 * s2))
            elif key == "defend":
                set_b(f"Arm_{side}_1", rot=(-42.0 * bell, sgn * 20.0 * bell, 0.0))
                set_b(f"Arm_{side}_2", rot=(-36.0 * bell, 0.0, 0.0))

            # Raptorial front sub-arms
            tw = math.sin(ph * 2.0 + (0.0 if sgn < 0 else 1.2))
            if key == "attack":
                set_b(f"SubArm_{side}_1", rot=(-42.0 * bell, -sgn * 14.0 * bell, 0.0))
                set_b(f"SubArm_{side}_2", rot=(-24.0 * bell, 0.0, 0.0))
            elif key in ("castmagic", "skill"):
                set_b(f"SubArm_{side}_1", rot=(-26.0 * bell, -sgn * 16.0 * abs(tw), 0.0))
            else:
                set_b(f"SubArm_{side}_1", rot=(-8.0 * (0.5 + 0.5 * tw), -sgn * 6.0 * c1, 0.0))

        # 6 Spider legs: alternating tripod gait (FL, MR, RL vs FR, ML, RR)!
        tripod_a = {"Leg_FL", "Leg_MR", "Leg_RL"}
        for leg_id in ("Leg_FL", "Leg_ML", "Leg_RL", "Leg_FR", "Leg_MR", "Leg_RR"):
            sgn = -1.0 if leg_id.endswith("L") else 1.0
            phase = ph + (0.0 if leg_id in tripod_a else math.pi)
            sw = math.sin(phase)
            lift = max(0.0, math.cos(phase))
            if key == "walk":
                set_b(f"{leg_id}_1", rot=(-14.0 * sw, -sgn * 12.0 * lift, -sgn * 8.0 * sw))
                set_b(f"{leg_id}_2", rot=(0.0, sgn * 18.0 * lift, 0.0))
                set_b(f"{leg_id}_3", rot=(0.0, -sgn * 8.0 * lift, 0.0))
            elif key == "idle":
                set_b(f"{leg_id}_1", rot=(0.0, -sgn * 2.5 * s1, 0.0))
            elif key == "attack" and leg_id in ("Leg_FL", "Leg_FR"):
                # Lift front pair outward & forward aggressively (zero leg crossing!)
                set_b(f"{leg_id}_1", rot=(-22.0 * bell, -sgn * 24.0 * bell, -sgn * 12.0 * bell))
                set_b(f"{leg_id}_2", rot=(12.0 * bell, sgn * 22.0 * bell, 0.0))
            elif key in ("castmagic", "skill"):
                set_b(f"{leg_id}_1", rot=(0.0, -sgn * 8.0 * bell, 0.0))
                set_b(f"{leg_id}_2", rot=(0.0, sgn * 10.0 * bell, 0.0))
            elif key == "defend":
                set_b(f"{leg_id}_1", rot=(0.0, sgn * 8.0 * bell, 0.0))
                set_b(f"{leg_id}_2", rot=(0.0, -sgn * 10.0 * bell, 0.0))
            elif key == "death":
                fall = min(1.0, u * 1.25) ** 2
                set_b(f"{leg_id}_1", rot=(0.0, -sgn * 34.0 * fall, 0.0))
                set_b(f"{leg_id}_2", rot=(0.0, sgn * 44.0 * fall, 0.0))
        return out

    if model_id == "db_126_beemote_glacial":
        sac_s = 1.0 + (0.08 * (0.5 + 0.5 * s1) if key == "idle" else (0.16 * bell if key in ("castmagic", "skill") else 0.05 * s2))
        set_b("VocalSac", scl=(sac_s, sac_s, sac_s))
        belly_s = 1.0 + (0.025 * s1 if key == "idle" else (0.055 * bell if key in ("castmagic", "skill") else 0.02 * s2))
        set_b("Belly", scl=(belly_s, belly_s, belly_s))
        jaw_deg = 22.0 * sharp if key == "attack" else (26.0 * bell if key in ("castmagic", "skill") else 3.5 * (0.5 + 0.5 * s1))
        set_b("Jaw", rot=(jaw_deg, 0.0, 0.0))
        set_b(
            "Head",
            rot=(
                -10.0 * bell if key in ("castmagic", "skill") else (3.0 * c1 if key == "idle" else 0.0),
                0.0,
                4.0 * s1 if key == "idle" else 0.0,
            ),
        )

        for i in range(1, 5):
            amp = 7.0 if key == "idle" else (12.0 if key == "walk" else (18.0 if key in ("attack", "skill") else 5.0))
            set_b(f"Tail_{i}", rot=(3.0 * c1, 0.0, amp * math.sin(ph - i * 0.55)))

        for side, sgn in (("L", -1.0), ("R", 1.0)):
            if key == "walk":
                sw = math.sin(ph + (0.0 if sgn < 0 else math.pi))
                set_b(f"Arm_{side}_1", rot=(4.0 * sw, -sgn * 2.0, 0.0))
                set_b(f"Arm_{side}_2", rot=(16.0 * sw, -sgn * 4.0, 0.0))
                set_b(f"Arm_{side}_3", rot=(-12.0 - 6.0 * abs(sw), 0.0, 0.0))
                set_b(f"Leg_{side}_1", rot=(20.0 * -sw, 0.0, 0.0))
                set_b(f"Leg_{side}_2", rot=(16.0 * max(0.0, sw), 0.0, 0.0))
            elif key == "attack":
                set_b(f"Arm_{side}_1", rot=(-8.0 * bell, -sgn * 5.0 * bell, 0.0))
                set_b(f"Arm_{side}_2", rot=(-32.0 * bell, -sgn * 14.0 * bell, 0.0))
                set_b(f"Arm_{side}_3", rot=(-24.0 * bell, 0.0, 0.0))
            elif key in ("castmagic", "skill"):
                # Clavicle gentle + upper arm/forearm lift solidly outward & forward (zero armpit stretch!)
                set_b(f"Arm_{side}_1", rot=(-8.0 * bell, -sgn * 5.0 * bell, 0.0))
                set_b(f"Arm_{side}_2", rot=(-34.0 * bell, -sgn * 18.0 * bell, 0.0))
                set_b(f"Arm_{side}_3", rot=(-26.0 * bell, 0.0, 0.0))
            elif key == "defend":
                set_b(f"Arm_{side}_1", rot=(-6.0 * bell, 0.0, 0.0))
                set_b(f"Arm_{side}_2", rot=(-26.0 * bell, sgn * 14.0 * bell, 0.0))
                set_b(f"Arm_{side}_3", rot=(-24.0 * bell, 0.0, 0.0))
        return out

    if model_id == "db_127_hidra_tri_elemental":
        heads = [
            ("Fire", -1.0, 0.00),
            ("Frost", 0.0, 2.09),
            ("Venom", 1.0, 4.18),
        ]
        for nm, sgn, off in heads:
            hph = ph + off
            hs = math.sin(hph)
            hc = math.cos(hph)
            if key == "idle":
                set_b(f"Neck_{nm}_1", rot=(5.0 * hs, -sgn * 4.0 * hc, 6.0 * hc))
                set_b(f"Neck_{nm}_2", rot=(5.0 * hc, 0.0, 7.0 * hs))
                set_b(f"Head_{nm}", rot=(-6.0 * hs, 0.0, 6.0 * hc))
                set_b(f"Jaw_{nm}", rot=(7.0 * (0.5 + 0.5 * hs), 0.0, 0.0))
            elif key == "walk":
                set_b(f"Neck_{nm}_1", rot=(7.0 * hs, 0.0, 8.0 * hc))
                set_b(f"Neck_{nm}_2", rot=(-5.0 * hs, 0.0, 6.0 * math.sin(hph - 0.6)))
                set_b(f"Head_{nm}", rot=(5.0 * hc, 0.0, 5.0 * hs))
            elif key == "attack":
                shift_u = u - (0.0 if nm == "Fire" else (0.12 if nm == "Frost" else 0.22))
                st = math.sin(math.pi * max(0.0, min(1.0, shift_u / 0.68))) ** 2 if shift_u > 0 else 0.0
                set_b(f"Neck_{nm}_1", rot=(20.0 * st, -sgn * 10.0 * st, sgn * 8.0 * st))
                set_b(f"Neck_{nm}_2", rot=(-12.0 * st, 0.0, sgn * 6.0 * st))
                set_b(f"Head_{nm}", rot=(-10.0 * st, 0.0, 0.0))
                set_b(f"Jaw_{nm}", rot=(28.0 * st, 0.0, 0.0))
            elif key == "castmagic":
                # +rz turns -Y front toward +X: Fire(sgn=-1) fans LEFT, Venom(sgn=+1) fans RIGHT!
                set_b(f"Neck_{nm}_1", rot=(-14.0 * bell, -sgn * 12.0 * bell, sgn * 16.0 * bell))
                set_b(f"Neck_{nm}_2", rot=(-10.0 * bell, -sgn * 8.0 * bell, sgn * 8.0 * bell))
                set_b(f"Head_{nm}", rot=(-12.0 * bell, 0.0, 0.0))
                set_b(f"Jaw_{nm}", rot=(26.0 * bell, 0.0, 0.0))
            elif key == "skill":
                swp = math.sin(ph * 1.5 + off)
                # Spread Fire(-X) far left, Frost(C) high center, Venom(+X) far right!
                set_b(f"Neck_{nm}_1", rot=(-14.0 * bell, -sgn * 14.0 * bell, sgn * 20.0 * bell + 5.0 * swp))
                set_b(f"Neck_{nm}_2", rot=(6.0 * bell, -sgn * 8.0 * bell, sgn * 10.0 * bell + 6.0 * swp))
                set_b(f"Head_{nm}", rot=(-12.0 * bell, 0.0, 6.0 * swp))
                set_b(f"Jaw_{nm}", rot=(34.0 * bell, 0.0, 0.0))
            elif key == "defend":
                set_b(f"Neck_{nm}_1", rot=(12.0 * bell, sgn * 8.0 * bell, 0.0))
                set_b(f"Neck_{nm}_2", rot=(10.0 * bell, 0.0, 0.0))
            elif key == "spawn":
                dip = 1.0 - min(1.0, u * 1.4)
                set_b(f"Neck_{nm}_1", rot=(18.0 * dip - 12.0 * bell, -sgn * 12.0 * bell, sgn * 12.0 * bell))
                set_b(f"Jaw_{nm}", rot=(24.0 * bell, 0.0, 0.0))
            elif key == "death":
                fall = min(1.0, u * 1.25) ** 2
                set_b(f"Neck_{nm}_1", rot=(20.0 * fall, -sgn * 16.0 * fall, sgn * 12.0 * fall))
                set_b(f"Neck_{nm}_2", rot=(16.0 * fall, -sgn * 10.0 * fall, 0.0))

        # 6-bone curved tail serpentine whip!
        t_amp = 6.0 if key == "idle" else (11.0 if key == "walk" else (16.0 if key in ("attack", "skill") else 4.5))
        for i in range(1, 7):
            set_b(f"Tail_{i}", rot=(2.5 * math.cos(ph - i * 0.45), 0.0, t_amp * math.sin(ph - i * 0.55)))

        for side, sgn in (("L", -1.0), ("R", 1.0)):
            if key == "walk":
                sw = math.sin(ph + (0.0 if sgn < 0 else math.pi))
                set_b(f"Arm_{side}_1", rot=(4.0 * sw, 0.0, 0.0))
                set_b(f"Arm_{side}_2", rot=(14.0 * sw, -sgn * 4.0, 0.0))
                set_b(f"Arm_{side}_3", rot=(-14.0, 0.0, 0.0))
                set_b(f"Leg_{side}_1", rot=(20.0 * -sw, 0.0, 0.0))
                set_b(f"Leg_{side}_2", rot=(16.0 * max(0.0, sw), 0.0, 0.0))
            elif key in ("attack", "skill"):
                set_b(f"Arm_{side}_1", rot=(-5.0 * bell, -sgn * 3.0 * bell, 0.0))
                set_b(f"Arm_{side}_2", rot=(-20.0 * bell, -sgn * 12.0 * bell, 0.0))
                set_b(f"Arm_{side}_3", rot=(-18.0 * bell, 0.0, 0.0))
            elif key == "castmagic":
                set_b(f"Arm_{side}_1", rot=(-5.0 * bell, -sgn * 4.0 * bell, 0.0))
                set_b(f"Arm_{side}_2", rot=(-24.0 * bell, -sgn * 14.0 * bell, 0.0))
                set_b(f"Arm_{side}_3", rot=(-18.0 * bell, 0.0, 0.0))
            elif key == "defend":
                set_b(f"Arm_{side}_1", rot=(-4.0 * bell, 0.0, 0.0))
                set_b(f"Arm_{side}_2", rot=(-24.0 * bell, sgn * 14.0 * bell, 0.0))
        return out

    return out


def _reset_pose(arm_obj) -> None:
    for pb in arm_obj.pose.bones:
        pb.rotation_mode = "XYZ"
        pb.location = (0.0, 0.0, 0.0)
        pb.rotation_euler = (0.0, 0.0, 0.0)
        pb.scale = (1.0, 1.0, 1.0)


def author_nla_clips(arm_obj, model_id: str) -> Dict[str, float]:
    arm_obj.animation_data_create()
    pb_map = {pb.name: pb for pb in arm_obj.pose.bones}
    bone_names = set(pb_map.keys())
    for pb in pb_map.values():
        pb.rotation_mode = "XYZ"

    created = []
    seam_report: Dict[str, float] = {}

    for clip_name, first_f, last_f, is_loop in CLIPS:
        act = bpy.data.actions.new(name=clip_name)
        act.use_fake_user = True
        arm_obj.animation_data.action = act
        _reset_pose(arm_obj)

        span = max(1, last_f - first_f)
        sample_frames = sorted(set(list(range(first_f, last_f + 1, 3)) + [first_f, last_f]))
        first_cache: Dict[str, Tuple[Vector, Euler, Vector]] = {}

        for f in sample_frames:
            u = float(f - first_f) / float(span)
            pose = _sample_pose(model_id, clip_name, u, bone_names)
            for bn, pb in pb_map.items():
                if is_loop and f == last_f and bn in first_cache:
                    loc_v, rot_e, scl_v = first_cache[bn]
                    pb.location = loc_v
                    pb.rotation_euler = rot_e
                    pb.scale = scl_v
                else:
                    loc, rot_d, scl = pose.get(bn, ((0.0, 0.0, 0.0), (0.0, 0.0, 0.0), (1.0, 1.0, 1.0)))
                    pb.location = _world_loc_to_local(pb, *loc)
                    pb.rotation_euler = _world_rot_to_local(pb, *rot_d)
                    pb.scale = Vector(scl)
                    if f == first_f:
                        first_cache[bn] = (pb.location.copy(), pb.rotation_euler.copy(), pb.scale.copy())
                pb.keyframe_insert(data_path="location", frame=f)
                pb.keyframe_insert(data_path="rotation_euler", frame=f)
                pb.keyframe_insert(data_path="scale", frame=f)

        # Force LINEAR interpolation on every keyframe so loop seams stay exact
        for fc in act.fcurves:
            for kp in fc.keyframe_points:
                kp.interpolation = "LINEAR"

        # Hard source seam assert for looping clips
        if is_loop:
            max_delta = 0.0
            for fc in act.fcurves:
                pts = fc.keyframe_points
                if len(pts) >= 2:
                    d = abs(pts[-1].co[1] - pts[0].co[1])
                    if d > max_delta:
                        max_delta = float(d)
            seam_report[clip_name] = max_delta
            assert max_delta <= 1e-5, f"{model_id}/{clip_name}: source seam {max_delta:.8f} > 1e-5!"

        created.append((clip_name, first_f, last_f, is_loop, act))

    # Build NLA tracks (bare clip names!)
    arm_obj.animation_data.action = None
    for clip_name, first_f, last_f, _is_loop, act in created:
        tr = arm_obj.animation_data.nla_tracks.new()
        tr.name = clip_name
        strip = tr.strips.new(clip_name, first_f, act)
        strip.action_frame_start = first_f
        strip.action_frame_end = last_f
        strip.frame_start = first_f
        strip.frame_end = last_f
        strip.extrapolation = "NOTHING"
    arm_obj.animation_data.use_nla = True

    _reset_pose(arm_obj)
    bpy.context.scene.frame_set(0)
    bpy.context.view_layer.update()
    return seam_report


# ---------------------------------------------------------------------------
# Cycles CPU Portrait + 3x4 QA Sheet Renderer
# ---------------------------------------------------------------------------


def _setup_cycles_studio(res: int, samples: int, transparent: bool):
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
    scene.render.image_settings.color_mode = "RGBA" if transparent else "RGB"
    scene.render.film_transparent = transparent
    scene.view_settings.view_transform = "Standard"

    for o in list(bpy.data.objects):
        if o.type in ("LIGHT", "CAMERA"):
            bpy.data.objects.remove(o, do_unlink=True)

    world = bpy.data.worlds.new("StudioWorld")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs[0].default_value = (0.045, 0.055, 0.082, 1.0)
        bg.inputs[1].default_value = 1.0

    def add_area(name: str, loc, tgt, energy: float, color, size: float = 2.4):
        ld = bpy.data.lights.new(name, type="AREA")
        ld.energy = energy
        ld.color = color
        ld.size = size
        lo = bpy.data.objects.new(name, ld)
        lo.location = Vector(loc)
        lo.rotation_euler = (Vector(tgt) - Vector(loc)).normalized().to_track_quat("-Z", "Y").to_euler()
        bpy.context.collection.objects.link(lo)

    add_area("Key", (2.6, -3.0, 2.9), (0.0, 0.0, 1.15), 240.0, (1.0, 0.96, 0.90), 2.6)
    add_area("Fill", (-2.6, -2.2, 1.7), (0.0, 0.0, 1.00), 130.0, (0.74, 0.88, 1.0), 2.6)
    add_area("Rim", (0.2, 2.8, 2.5), (0.0, 0.0, 1.25), 230.0, (0.86, 0.90, 1.0), 2.6)

    cam_d = bpy.data.cameras.new("StudioCam")
    cam = bpy.data.objects.new("StudioCam", cam_d)
    bpy.context.collection.objects.link(cam)
    scene.camera = cam
    return scene, cam


def render_portrait(spec: BossSpec, arm_obj) -> str:
    os.makedirs(PORTRAITS_OUT, exist_ok=True)
    os.makedirs(WORK_DIR, exist_ok=True)
    arm_obj.animation_data.use_nla = False
    arm_obj.animation_data.action = None
    _reset_pose(arm_obj)
    bpy.context.scene.frame_set(0)
    bpy.context.view_layer.update()

    scene, cam = _setup_cycles_studio(PORTRAIT_RENDER_SIZE, samples=18, transparent=True)
    cam.data.lens = spec.portrait_lens
    cam.location = Vector(spec.portrait_cam)
    tgt = Vector(spec.portrait_target)
    cam.rotation_euler = (tgt - cam.location).normalized().to_track_quat("-Z", "Y").to_euler()

    raw_p = os.path.join(WORK_DIR, f"{spec.model_id}_portrait_512.png")
    scene.render.filepath = raw_p
    bpy.ops.render.render(write_still=True)

    final_p = os.path.join(PORTRAITS_OUT, f"portrait_{spec.model_id}.png")
    with Image.open(raw_p) as im:
        rgba = im.convert("RGBA").resize((PORTRAIT_FINAL_SIZE, PORTRAIT_FINAL_SIZE), Image.Resampling.LANCZOS)
        arr = np.asarray(rgba, dtype=np.uint8)
        assert arr[:, :, 3].min() == 0 and arr[:, :, 3].max() >= 250, f"{spec.model_id}: portrait alpha invalid!"
        rgba.save(final_p, format="PNG", optimize=True)
    print(f"  [PORTRAIT] {final_p} (512->256 RGBA, alpha=[{arr[:,:,3].min()},{arr[:,:,3].max()}])", flush=True)
    return final_p


def _draw_skeleton_overlay(img_path: str, arm_obj, cam, res: int) -> Image.Image:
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
        if pb.name.startswith("Neck_Fire") or "Fire" in pb.name:
            col = (255, 130, 60, 235)
        elif "Frost" in pb.name:
            col = (90, 225, 255, 235)
        elif "Venom" in pb.name:
            col = (90, 255, 145, 235)
        elif pb.name.startswith("Tail"):
            col = (240, 175, 255, 235)
        elif pb.name.startswith("Leg_"):
            col = (95, 245, 180, 235)
        elif pb.name.startswith("SubArm"):
            col = (255, 215, 70, 235)
        else:
            col = (70, 235, 255, 235)
        draw.line([(x0, y0), (x1, y1)], fill=col, width=2)
        draw.ellipse([x0 - 2.5, y0 - 2.5, x0 + 2.5, y0 + 2.5], fill=(255, 230, 100, 255), outline=(10, 12, 18, 255))
    return Image.alpha_composite(im, ov).convert("RGB")


def render_qa_row(spec: BossSpec, arm_obj, portrait_path: str) -> List[Image.Image]:
    os.makedirs(WORK_DIR, exist_ok=True)
    res = 320
    scene, cam = _setup_cycles_studio(res, samples=10, transparent=False)
    cam.data.lens = 40.0
    center = Vector((0.0, 0.0, 0.96))

    tiles: List[Image.Image] = []
    # 1. Front (-Y) with skeleton overlay
    arm_obj.animation_data.use_nla = False
    arm_obj.animation_data.action = None
    _reset_pose(arm_obj)
    bpy.context.scene.frame_set(0)
    bpy.context.view_layer.update()

    cam.location = Vector((0.0, -3.55, 1.05))
    cam.rotation_euler = (center - cam.location).normalized().to_track_quat("-Z", "Y").to_euler()
    p_front = os.path.join(WORK_DIR, f"{spec.model_id}_qa_front.png")
    scene.render.filepath = p_front
    bpy.ops.render.render(write_still=True)
    t_front = _draw_skeleton_overlay(p_front, arm_obj, cam, res)
    ImageDraw.Draw(t_front).text((8, 6), f"{spec.model_id} FRONT", fill=(255, 255, 255))
    tiles.append(t_front)

    # 2. Side (+X) with skeleton overlay
    cam.location = Vector((3.55, 0.0, 1.05))
    cam.rotation_euler = (center - cam.location).normalized().to_track_quat("-Z", "Y").to_euler()
    p_side = os.path.join(WORK_DIR, f"{spec.model_id}_qa_side.png")
    scene.render.filepath = p_side
    bpy.ops.render.render(write_still=True)
    t_side = _draw_skeleton_overlay(p_side, arm_obj, cam, res)
    ImageDraw.Draw(t_side).text((8, 6), "SIDE +X", fill=(255, 255, 255))
    tiles.append(t_side)

    # 3. Dynamic Attack/CastMagic/Skill 3/4 pose
    act = bpy.data.actions.get(spec.qa_pose_clip)
    assert act is not None, f"Missing QA clip {spec.qa_pose_clip}"
    arm_obj.animation_data.action = act
    bpy.context.scene.frame_set(spec.qa_pose_frame)
    bpy.context.view_layer.update()

    cam.location = Vector((1.95, -2.95, 1.38))
    cam.rotation_euler = (center - cam.location).normalized().to_track_quat("-Z", "Y").to_euler()
    p_pose = os.path.join(WORK_DIR, f"{spec.model_id}_qa_pose.png")
    scene.render.filepath = p_pose
    bpy.ops.render.render(write_still=True)
    t_pose = Image.open(p_pose).convert("RGB")
    ImageDraw.Draw(t_pose).text((8, 6), f"{spec.qa_pose_clip} f{spec.qa_pose_frame}", fill=(255, 235, 130))
    tiles.append(t_pose)

    # 4. Portrait composited onto obsidian card
    bg = Image.new("RGBA", (res, res), (16, 20, 30, 255))
    with Image.open(portrait_path) as pim:
        up = pim.convert("RGBA").resize((res - 16, res - 16), Image.Resampling.LANCZOS)
        bg.alpha_composite(up, (8, 8))
    t_port = bg.convert("RGB")
    ImageDraw.Draw(t_port).text((8, 6), "PORTRAIT 256 RGBA", fill=(160, 230, 255))
    tiles.append(t_port)

    return tiles


# ---------------------------------------------------------------------------
# FBX Export & Hard-Gate Round-Trip Verification
# ---------------------------------------------------------------------------


def export_clean_fbx(arm_obj, mesh_obj, fbx_path: str) -> None:
    os.makedirs(os.path.dirname(fbx_path), exist_ok=True)
    strip_material_image_nodes()
    wfdc.sanitize_image_paths_relative()

    arm_obj.animation_data.action = None
    arm_obj.animation_data.use_nla = True
    for tr in arm_obj.animation_data.nla_tracks:
        tr.mute = False
    _reset_pose(arm_obj)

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


def verify_fbx_unit_scale(fbx_path: str) -> float:
    with open(fbx_path, "rb") as f:
        data = f.read()
    # In binary FBX 7400, UnitScaleFactor property is encoded as: b"UnitScaleFactorS\x06\x00\x00\x00double..."
    idx = data.find(b"UnitScaleFactor")
    if idx >= 0:
        d_idx = data.find(b"D", idx)
        if d_idx >= 0 and d_idx + 9 <= len(data):
            val = struct.unpack("<d", data[d_idx + 1 : d_idx + 9])[0]
            return float(val)
    return -1.0


def verify_fbx_roundtrip(spec: BossSpec, fbx_path: str, expected_bones: int) -> Dict[str, object]:
    size_bytes = os.path.getsize(fbx_path)
    assert size_bytes < MAX_FBX_BYTES, f"{spec.model_id}: FBX {size_bytes} >= {MAX_FBX_BYTES}!"
    assert size_bytes > 200_000, f"{spec.model_id}: FBX too small ({size_bytes} bytes)!"

    usf = verify_fbx_unit_scale(fbx_path)
    assert abs(usf - 100.0) < 0.01, f"{spec.model_id}: expected UnitScaleFactor=100.0, got {usf}"

    bpy.ops.wm.read_factory_settings(use_empty=True)
    gc.collect()
    bpy.context.scene.render.fps = FPS
    bpy.ops.import_scene.fbx(filepath=fbx_path, use_anim=True)

    arms = [o for o in bpy.data.objects if o.type == "ARMATURE"]
    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    assert len(arms) == 1, f"{spec.model_id}: expected 1 armature, got {len(arms)}"
    assert len(meshes) == 1, f"{spec.model_id}: expected 1 mesh, got {len(meshes)}"
    arm, me_obj = arms[0], meshes[0]

    bone_cnt = len(arm.data.bones)
    assert bone_cnt == expected_bones, f"{spec.model_id}: bones {bone_cnt} != {expected_bones}"
    assert bone_cnt <= MAX_BONES, f"{spec.model_id}: bones {bone_cnt} > {MAX_BONES}"

    n_tris = len(me_obj.data.polygons)
    assert spec.tris_min <= n_tris <= spec.tris_max, f"{spec.model_id}: tris {n_tris} out of [{spec.tris_min},{spec.tris_max}]!"

    co = np.empty(len(me_obj.data.vertices) * 3, dtype=np.float32)
    me_obj.data.vertices.foreach_get("co", co)
    nans = int(np.isnan(co).sum() + np.isinf(co).sum())
    assert nans == 0, f"{spec.model_id}: {nans} NaNs/Infs in FBX!"

    bm = bmesh.new()
    bm.from_mesh(me_obj.data)
    loose_v = sum(1 for v in bm.verts if len(v.link_faces) == 0)
    bm.free()
    assert loose_v == 0, f"{spec.model_id}: {loose_v} loose verts in FBX!"

    unweighted = sum(1 for v in me_obj.data.vertices if len(v.groups) == 0)
    max_w = max((len(v.groups) for v in me_obj.data.vertices), default=0)
    assert unweighted == 0, f"{spec.model_id}: {unweighted} unweighted verts in FBX!"
    assert max_w <= 4, f"{spec.model_id}: max weights {max_w} > 4 in FBX!"

    take_map: Dict[str, str] = {}
    for act in bpy.data.actions:
        tail = act.name.split("|")[-1]
        for cn, _f0, _f1, _lp in CLIPS:
            if tail == cn or tail.startswith(cn + "."):
                take_map[cn] = act.name
                break
    missing = [c[0] for c in CLIPS if c[0] not in take_map]
    assert not missing, f"{spec.model_id}: missing FBX actions {missing}; found {[a.name for a in bpy.data.actions]}"

    arm.animation_data_create()
    arm.animation_data.use_nla = False
    pb_map = {pb.name: pb for pb in arm.pose.bones}
    rt_seams: Dict[str, float] = {}
    for cn, f0_exp, f1_exp, is_loop in CLIPS:
        act = bpy.data.actions[take_map[cn]]
        f0 = int(round(act.frame_range[0]))
        f1 = int(round(act.frame_range[1]))
        assert (f1 - f0) == (f1_exp - f0_exp), f"{spec.model_id}/{cn}: frame span {f1 - f0} != {f1_exp - f0_exp}"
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
        assert md <= 0.001, f"{spec.model_id}/{cn}: rt_seam {md:.6f} > 0.001!"

    # Verify Walk Root XY drift <= 1e-4
    walk_act = bpy.data.actions[take_map["Walk"]]
    arm.animation_data.action = walk_act
    f0 = int(round(walk_act.frame_range[0]))
    f1 = int(round(walk_act.frame_range[1]))
    root_pb = pb_map["Root"]
    max_xy = 0.0
    for f in range(f0, f1 + 1):
        bpy.context.scene.frame_set(f)
        bpy.context.view_layer.update()
        hd = root_pb.head
        max_xy = max(max_xy, math.hypot(hd.x, hd.y))
    assert max_xy <= 1e-4, f"{spec.model_id}/Walk: Root XY drift {max_xy:.6f} > 1e-4!"

    co3 = co.reshape(-1, 3)
    h = float(co3[:, 2].max() - co3[:, 2].min())
    min_z = float(co3[:, 2].min())
    return {
        "model_id": spec.model_id,
        "bones": bone_cnt,
        "tris": n_tris,
        "verts": len(me_obj.data.vertices),
        "fbx_bytes": size_bytes,
        "usf": usf,
        "height": round(h, 4),
        "min_z": round(min_z, 5),
        "loose_verts": loose_v,
        "nans": nans,
        "unweighted": unweighted,
        "max_weights": max_w,
        "walk_root_xy_drift": round(float(max_xy), 7),
        "rt_seams": {k: round(float(v), 6) for k, v in rt_seams.items()},
    }


def write_all_metas(spec: BossSpec, used_guids: Set[str]) -> Dict[str, str]:
    mid = spec.model_id
    targets = {
        "fbx": os.path.join(MODELS_OUT, f"{mid}.fbx.meta"),
        "albedo": os.path.join(TEXTURES_OUT, f"tex_{mid}_albedo.png.meta"),
        "normal": os.path.join(TEXTURES_OUT, f"tex_{mid}_normal.png.meta"),
        "roughness": os.path.join(TEXTURES_OUT, f"tex_{mid}_roughness.png.meta"),
        "emissive": os.path.join(TEXTURES_OUT, f"tex_{mid}_emissive.png.meta"),
        "portrait": os.path.join(PORTRAITS_OUT, f"portrait_{mid}.png.meta"),
    }
    guids: Dict[str, str] = {}
    for k, mp in targets.items():
        guids[k] = deterministic_guid(f"{mid}:{k}", used_guids)

    write_fbx_meta(targets["fbx"], guids["fbx"], mid)
    write_texture_meta(targets["albedo"], REF_ALBEDO_META, guids["albedo"], tex_type=0, srgb=1, readable=0)
    write_texture_meta(targets["normal"], REF_NORMAL_META, guids["normal"], tex_type=1, srgb=0, readable=0)
    write_texture_meta(targets["roughness"], REF_ROUGH_META, guids["roughness"], tex_type=0, srgb=0, readable=1)
    write_texture_meta(targets["emissive"], REF_EMISSIVE_META, guids["emissive"], tex_type=0, srgb=1, readable=0)
    write_portrait_meta(targets["portrait"], guids["portrait"])
    return guids


def main() -> int:
    argv = sys.argv[1:]
    argv = argv[argv.index("--") + 1 :] if "--" in argv else []
    parser = argparse.ArgumentParser()
    parser.add_argument("--only", default="", help="Build only a single model_id.")
    parser.add_argument("--skip-qa", action="store_true", help="Skip 3x4 QA contact sheet.")
    args = parser.parse_args(argv)

    os.makedirs(WORK_DIR, exist_ok=True)
    selected = [s for s in BOSSES if not args.only or s.model_id == args.only]
    assert selected, f"No boss matching --only {args.only}"

    # Exclude our own outputs from pre-existing GUID scan so re-runs stay clean & deterministic
    excl_metas = []
    for s in selected:
        mid = s.model_id
        excl_metas += [
            os.path.join(MODELS_OUT, f"{mid}.fbx.meta"),
            os.path.join(TEXTURES_OUT, f"tex_{mid}_albedo.png.meta"),
            os.path.join(TEXTURES_OUT, f"tex_{mid}_normal.png.meta"),
            os.path.join(TEXTURES_OUT, f"tex_{mid}_roughness.png.meta"),
            os.path.join(TEXTURES_OUT, f"tex_{mid}_emissive.png.meta"),
            os.path.join(PORTRAITS_OUT, f"portrait_{mid}.png.meta"),
        ]
    used_guids = collect_existing_guids(excl_metas)

    all_reports = []
    qa_rows: List[Tuple[BossSpec, List[Image.Image], Dict[str, object]]] = []

    for spec in selected:
        print(f"\n================ BUILD {spec.model_id} ================", flush=True)
        mesh_obj, raw_imgs, _topo = import_and_clean_mesh(spec)
        tex_paths, glow_pct = extract_all_pbr_maps(spec, raw_imgs, mesh_obj)
        assign_pbr_material(mesh_obj, spec.model_id, tex_paths, spec.em_strength)

        bone_defs = build_skeleton_spec(spec.model_id)
        arm_obj = build_armature(spec.model_id, bone_defs)
        skin_stats = skin_mesh_strict(mesh_obj, arm_obj, bone_defs, spec.model_id, smooth_passes=3)
        print(f"  [SKIN] {skin_stats}", flush=True)

        src_seams = author_nla_clips(arm_obj, spec.model_id)
        print(f"  [ANIM] source_seams={src_seams}", flush=True)

        portrait_path = render_portrait(spec, arm_obj)
        row_tiles: List[Image.Image] = []
        if not args.skip_qa:
            row_tiles = render_qa_row(spec, arm_obj, portrait_path)

        fbx_path = os.path.join(MODELS_OUT, f"{spec.model_id}.fbx")
        export_clean_fbx(arm_obj, mesh_obj, fbx_path)
        rt = verify_fbx_roundtrip(spec, fbx_path, expected_bones=len(bone_defs))
        rt["emissive_glow_pct"] = round(glow_pct, 2)
        rt["src_seams"] = {k: round(float(v), 7) for k, v in src_seams.items()}
        rt["cross_head_violations"] = skin_stats["cross_head_violations"]
        write_all_metas(spec, used_guids)

        print(f"  [VERIFY OK] {json.dumps(rt)}", flush=True)
        all_reports.append(rt)
        if not args.skip_qa:
            qa_rows.append((spec, row_tiles, rt))

    if not args.skip_qa and qa_rows:
        tw, th = 320, 320
        hdr = 26
        sheet = Image.new("RGB", (tw * 4, (th + hdr) * len(qa_rows)), (12, 15, 22))
        dr = ImageDraw.Draw(sheet)
        for ri, (spec, tiles, rt) in enumerate(qa_rows):
            y0 = ri * (th + hdr)
            banner = (
                f"{spec.model_id} | tris={rt['tris']} bones={rt['bones']} "
                f"fbx={rt['fbx_bytes']/1e6:.2f}MB usf={rt['usf']} "
                f"rt_seam={rt['rt_seams']} drift={rt['walk_root_xy_drift']} em={rt['emissive_glow_pct']}%"
            )
            dr.text((10, y0 + 6), banner, fill=(210, 238, 255))
            for ci, tile in enumerate(tiles):
                sheet.paste(tile, (ci * tw, y0 + hdr))
        sheet.save(QA_SHEET_OUT, format="PNG", optimize=True)
        print(f"\n[QA SHEET] Saved {QA_SHEET_OUT} ({sheet.size[0]}x{sheet.size[1]})", flush=True)

    # Clean temporary build folder (keep QA sheet only!)
    if os.path.isdir(WORK_DIR):
        shutil.rmtree(WORK_DIR, ignore_errors=True)

    print("\n[SUMMARY]")
    print(json.dumps(all_reports, indent=2))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
