#!/usr/bin/env python3
"""
Novos Boss Batch A (db_122, db_123, db_125, db_128):
Weld-first clean decimation (18k tris), 1024x1024 8-bit RGB PBR extraction,
anatomical biped+tail rigging (25/27 bones), 8 bare animation clips @ 30 FPS,
hard-gate FBX round-trip verification, Cycles CPU transparent portraits (512->256),
Unity .meta generation cloned from db_110_capitao_nevoa, and 4x4 QA contact sheet.

Sources (already extracted in /tmp/nb_extract, Blender -Y forward, h=1.9m):
  - nb_1 -> db_122_pangolim_forja    (native emissive, 25 bones)
  - nb_2 -> db_123_sacerdote_abissal (native emissive, 27 bones + Robe_L/R, calm caster)
  - nb_4 -> db_125_colosso_fornalha  (extracted furnace+eye emissive, 25 bones, L cannon / R fist)
  - nb_7 -> db_128_senhor_draconato  (native emissive, 25 bones)

Usage (strip pyenv from PATH, Blender 4.0.2):
  PYTHONDONTWRITEBYTECODE=1 /usr/bin/blender --background --python-exit-code 1 \
    --python Game/BlenderSource/Scripts/build_novos_boss_batch_a.py
"""
from __future__ import annotations

import sys

if "/usr/lib/python3/dist-packages" not in sys.path:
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
from typing import Callable, Dict, List, Optional, Sequence, Set, Tuple

import bmesh
import bpy
import numpy as np
from mathutils import Euler, Vector
from PIL import Image, ImageDraw, ImageFilter, ImageFont

# ---------------------------------------------------------------------------
# Paths & Constants
# ---------------------------------------------------------------------------

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
REPO_ROOT = os.path.abspath(os.path.join(SCRIPT_DIR, "..", "..", ".."))
WELD_SCRIPTS_DIR = os.path.join(REPO_ROOT, "BlenderSource", "Scripts")
if WELD_SCRIPTS_DIR not in sys.path:
    sys.path.insert(0, WELD_SCRIPTS_DIR)

import weld_first_decimate_clean as wfdc  # noqa: E402

EXTRACT_ROOT = "/tmp/nb_extract"
WORK_DIR = "/tmp/nb_batch_a_work"
QA_OUT = "/tmp/nb_batch_a_qa.png"

MODELS_DIR = os.path.join(REPO_ROOT, "Game", "Assets", "Resources", "Models", "DriveBosses")
TEXTURES_DIR = os.path.join(REPO_ROOT, "Game", "Assets", "Resources", "Textures", "DriveBosses")
PORTRAITS_DIR = os.path.join(
    REPO_ROOT, "Game", "Assets", "Resources", "Textures", "UI", "DriveBosses", "Portraits"
)

REF_FBX_META = os.path.join(MODELS_DIR, "db_110_capitao_nevoa.fbx.meta")
REF_TEX_METAS = {
    "albedo": os.path.join(TEXTURES_DIR, "tex_db_110_capitao_nevoa_albedo.png.meta"),
    "normal": os.path.join(TEXTURES_DIR, "tex_db_110_capitao_nevoa_normal.png.meta"),
    "roughness": os.path.join(TEXTURES_DIR, "tex_db_110_capitao_nevoa_roughness.png.meta"),
    "emissive": os.path.join(TEXTURES_DIR, "tex_db_110_capitao_nevoa_emissive.png.meta"),
}
REF_PORTRAIT_META = os.path.join(PORTRAITS_DIR, "portrait_db_110_capitao_nevoa.png.meta")

FPS = 30
TARGET_HEIGHT = 1.90
TARGET_TRIS = 18000
TRIS_MIN = 17500
TRIS_MAX = 18000
MAX_FBX_BYTES = 8_000_000
MIN_FBX_BYTES = 200_000
TEX_SIZE = 1024
PORTRAIT_RENDER_SIZE = 512
PORTRAIT_FINAL_SIZE = 256
QA_TILE_SIZE = 300

BODY_MASK = (
    "01000000010000000100000001000000010000000100000001000000"
    "010000000100000001000000010000000100000001000000"
)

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

# Boss definitions (all facing -Y Blender = +Z Unity; +X = anatomical Left _L, -X = Right _R)
BOSSES: List[Dict[str, object]] = [
    {
        "boss_id": "db_122_pangolim_forja",
        "src_dir": "nb_1",
        "label": "Pangolim da Forja",
        "em_mode": "native",
        "em_strength": 2.1,
        "expected_bones": 25,
        "shift_xy": (0.0, 0.26),
        "qa_pose": ("Attack", 16),
        # Portrait camera in shifted coordinates (head+torso 3/4 view)
        "portrait_tgt": (0.0, -0.08, 1.32),
        "portrait_loc": (0.94, -2.28, 1.56),
        "portrait_lens": 52.0,
        "sharpness": 0.068,
    },
    {
        "boss_id": "db_123_sacerdote_abissal",
        "src_dir": "nb_2",
        "label": "Sacerdote Abissal",
        "em_mode": "native",
        "em_strength": 2.8,
        "expected_bones": 27,
        "shift_xy": (0.0, 0.18),
        "qa_pose": ("CastMagic", 24),
        "portrait_tgt": (0.0, -0.02, 1.46),
        "portrait_loc": (0.76, -2.05, 1.62),
        "portrait_lens": 55.0,
        "sharpness": 0.060,
    },
    {
        "boss_id": "db_125_colosso_fornalha",
        "src_dir": "nb_4",
        "label": "Colosso da Fornalha",
        "em_mode": "extract_furnace",
        "em_strength": 2.6,
        "expected_bones": 25,
        "shift_xy": (-0.02, 0.30),
        "qa_pose": ("CastMagic", 24),
        "portrait_tgt": (0.0, -0.06, 1.36),
        "portrait_loc": (1.02, -2.38, 1.58),
        "portrait_lens": 50.0,
        "sharpness": 0.068,
    },
    {
        "boss_id": "db_128_senhor_draconato",
        "src_dir": "nb_7",
        "label": "Senhor Draconato",
        "em_mode": "native",
        "em_strength": 2.2,
        "expected_bones": 25,
        "shift_xy": (0.0, 0.29),
        "qa_pose": ("Attack", 16),
        "portrait_tgt": (0.0, -0.04, 1.42),
        "portrait_loc": (0.86, -2.20, 1.62),
        "portrait_lens": 54.0,
        "sharpness": 0.064,
    },
]


# ---------------------------------------------------------------------------
# GUID & Exact .meta Generation (cloned from db_110_capitao_nevoa)
# ---------------------------------------------------------------------------

_GUID_RE = re.compile(r"^guid:\s*([0-9a-fA-F]{32})\s*$", re.MULTILINE)


def collect_existing_guids(exclude_paths: Sequence[str]) -> Set[str]:
    guids: Set[str] = set()
    excl = {os.path.abspath(p) for p in exclude_paths}
    assets_root = os.path.join(REPO_ROOT, "Game", "Assets")
    for p in glob.glob(os.path.join(assets_root, "**", "*.meta"), recursive=True):
        if os.path.abspath(p) in excl:
            continue
        try:
            with open(p, "r", encoding="utf-8", errors="ignore") as f:
                head = f.read(300)
            m = _GUID_RE.search(head)
            if m:
                guids.add(m.group(1).lower())
        except OSError:
            continue
    return guids


def deterministic_guid(seed: str, used_guids: Set[str]) -> str:
    salt = 0
    while True:
        g = hashlib.sha256(f"nb_batch_a:{seed}:{salt}".encode("utf-8")).hexdigest()[:32].lower()
        if g not in used_guids:
            used_guids.add(g)
            return g
        salt += 1


def deterministic_internal_id(seed: str, used_ids: Set[int]) -> int:
    salt = 0
    while True:
        raw = hashlib.sha256(f"nb_batch_a_clip:{seed}:{salt}".encode("utf-8")).digest()[:8]
        val = int.from_bytes(raw, byteorder="little", signed=True)
        if val != 0 and val not in used_ids:
            used_ids.add(val)
            return val
        salt += 1


def resolve_guid(meta_path: str, seed: str, used_guids: Set[str], preserve_existing: bool = True) -> str:
    if preserve_existing and os.path.isfile(meta_path):
        try:
            with open(meta_path, "r", encoding="utf-8", errors="ignore") as f:
                head = f.read(300)
            m = _GUID_RE.search(head)
            if m:
                cur = m.group(1).lower()
                if cur not in used_guids:
                    used_guids.add(cur)
                    return cur
        except OSError:
            pass
    return deterministic_guid(seed, used_guids)


def write_fbx_meta(fbx_path: str, boss_id: str, take_map: Dict[str, str], used_guids: Set[str]) -> str:
    meta_path = fbx_path + ".meta"
    guid = resolve_guid(meta_path, f"fbx:{boss_id}", used_guids)
    with open(REF_FBX_META, "r", encoding="utf-8") as f:
        tpl = f.read()

    used_ids: Set[int] = set()
    clip_lines = ["    clipAnimations:"]
    for clip_name, f0, f1, is_loop in CLIPS:
        take_name = take_map[clip_name].split("|")[-1]
        iid = deterministic_internal_id(f"{boss_id}:{clip_name}", used_ids)
        wrap_mode = 2 if is_loop else 1
        loop_time = 1 if is_loop else 0
        clip_lines.append(
            f"    - serializedVersion: 16\n"
            f"      name: {clip_name}\n"
            f"      takeName: {take_name}\n"
            f"      internalID: {iid}\n"
            f"      firstFrame: {f0}\n"
            f"      lastFrame: {f1}\n"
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
            f"      bodyMask: {BODY_MASK}\n"
            f"      curves: []\n"
            f"      events: []\n"
            f"      transformMask: []\n"
            f"      maskType: 3\n"
            f"      maskSource: {{instanceID: 0}}\n"
            f"      additiveReferencePoseFrame: 0"
        )
    clips_block = "\n".join(clip_lines) + "\n    isReadable: 0"

    out = re.sub(r"^guid:\s*[0-9a-fA-F]{32}", f"guid: {guid}", tpl, count=1, flags=re.M)
    out = re.sub(r"    clipAnimations:.*?\n    isReadable:\s*\d+", clips_block, out, count=1, flags=re.S)
    out = re.sub(r"animationType:\s*\d+", "animationType: 2", out, count=1)
    out = re.sub(r"legacyGenerateAnimations:\s*\d+", "legacyGenerateAnimations: 4", out, count=1)
    out = re.sub(r"meshCompression:\s*\d+", "meshCompression: 0", out, count=1)
    out = re.sub(r"importAnimation:\s*\d+", "importAnimation: 1", out, count=1)

    with open(meta_path, "w", encoding="utf-8", newline="\n") as f:
        f.write(out)
    return guid


def write_tex_meta(png_path: str, boss_id: str, kind: str, used_guids: Set[str]) -> str:
    meta_path = png_path + ".meta"
    guid = resolve_guid(meta_path, f"tex:{boss_id}:{kind}", used_guids)
    with open(REF_TEX_METAS[kind], "r", encoding="utf-8") as f:
        tpl = f.read()

    is_srgb = 1 if kind in ("albedo", "emissive") else 0
    tex_type = 1 if kind == "normal" else 0
    is_readable = 1 if kind == "roughness" else 0

    out = re.sub(r"^guid:\s*[0-9a-fA-F]{32}", f"guid: {guid}", tpl, count=1, flags=re.M)
    out = re.sub(r"sRGBTexture:\s*\d+", f"sRGBTexture: {is_srgb}", out, count=1)
    out = re.sub(r"textureType:\s*\d+", f"textureType: {tex_type}", out, count=1)
    out = re.sub(r"isReadable:\s*\d+", f"isReadable: {is_readable}", out, count=1)
    out = re.sub(r"maxTextureSize:\s*\d+", f"maxTextureSize: {TEX_SIZE}", out)

    with open(meta_path, "w", encoding="utf-8", newline="\n") as f:
        f.write(out)
    return guid


def write_portrait_meta(png_path: str, boss_id: str, used_guids: Set[str]) -> str:
    meta_path = png_path + ".meta"
    guid = resolve_guid(meta_path, f"portrait:{boss_id}", used_guids)
    with open(REF_PORTRAIT_META, "r", encoding="utf-8") as f:
        tpl = f.read()

    out = re.sub(r"^guid:\s*[0-9a-fA-F]{32}", f"guid: {guid}", tpl, count=1, flags=re.M)
    out = re.sub(r"textureType:\s*\d+", "textureType: 8", out, count=1)
    out = re.sub(r"spriteMode:\s*\d+", "spriteMode: 1", out, count=1)
    out = re.sub(r"alphaIsTransparency:\s*\d+", "alphaIsTransparency: 1", out, count=1)
    out = re.sub(r"enableMipMap:\s*\d+", "enableMipMap: 0", out, count=1)
    out = re.sub(r"maxTextureSize:\s*\d+", f"maxTextureSize: {TEX_SIZE}", out)

    with open(meta_path, "w", encoding="utf-8", newline="\n") as f:
        f.write(out)
    return guid


# ---------------------------------------------------------------------------
# Texture Extraction (BEFORE weld/strip, 1024x1024 8-bit RGB alpha=False)
# ---------------------------------------------------------------------------


def _blender_image_to_rgb_pil(img) -> Image.Image:
    w, h = int(img.size[0]), int(img.size[1])
    buf = np.empty(w * h * 4, dtype=np.float32)
    img.pixels.foreach_get(buf)
    arr = np.flipud(buf.reshape((h, w, 4)))[:, :, :3]
    u8 = np.clip(arr * 255.0 + 0.5, 0.0, 255.0).astype(np.uint8)
    return Image.fromarray(u8, mode="RGB")


def _trace_socket_image(sock, depth: int = 0) -> Tuple[Optional[object], Optional[str]]:
    if sock is None or not sock.is_linked or depth > 6:
        return None, None
    link = sock.links[0]
    node = link.from_node
    from_sock_name = (link.from_socket.name or "").upper()
    if node.type == "TEX_IMAGE" and getattr(node, "image", None) is not None:
        return node.image, None
    if node.type in ("NORMAL_MAP", "BUMP"):
        for inp_name in ("Color", "Height"):
            inp = node.inputs.get(inp_name)
            if inp is not None and inp.is_linked:
                return _trace_socket_image(inp, depth + 1)
    if node.type in ("SEPARATE_COLOR", "SEPRGB", "SEPXYZ"):
        channel = from_sock_name[0] if from_sock_name in ("RED", "GREEN", "BLUE", "R", "G", "B") else "G"
        for inp_name in ("Color", "Image"):
            inp = node.inputs.get(inp_name)
            if inp is not None and inp.is_linked:
                img, _ = _trace_socket_image(inp, depth + 1)
                return img, channel
    for inp in node.inputs:
        if inp.is_linked:
            img, ch = _trace_socket_image(inp, depth + 1)
            if img is not None:
                return img, ch
    return None, None


def _rasterize_3d_mask_to_uv(
    mesh_obj, size: int, mask_fn: Callable[[np.ndarray], np.ndarray], blur: float = 2.0
) -> np.ndarray:
    """Rasterizes a world-space vertex mask into UV space (executed pre-weld/pre-strip)."""
    me = mesh_obj.data
    me.calc_loop_triangles()
    uv_layer = me.uv_layers.active.data

    n_v = len(me.vertices)
    co = np.empty(n_v * 3, dtype=np.float32)
    me.vertices.foreach_get("co", co)
    co = co.reshape(-1, 3)

    # Apply matrix_world so coordinates match ortho Z=[0, 1.9], facing -Y.
    mw = np.array(mesh_obj.matrix_world, dtype=np.float32)
    co_w = (mw[:3, :3] @ co.T).T + mw[:3, 3]
    v_mask = np.clip(mask_fn(co_w).astype(np.float32), 0.0, 1.0)

    n_t = len(me.loop_triangles)
    tri_v = np.empty(n_t * 3, dtype=np.int32)
    me.loop_triangles.foreach_get("vertices", tri_v)
    tri_v = tri_v.reshape(-1, 3)
    tri_max = np.maximum(np.maximum(v_mask[tri_v[:, 0]], v_mask[tri_v[:, 1]]), v_mask[tri_v[:, 2]])
    active_idx = np.nonzero(tri_max > 0.02)[0]

    out_img = Image.new("L", (size, size), 0)
    draw = ImageDraw.Draw(out_img)
    if len(active_idx) > 0:
        tri_loops = np.empty(n_t * 3, dtype=np.int32)
        me.loop_triangles.foreach_get("loops", tri_loops)
        tri_loops = tri_loops.reshape(-1, 3)

        uv_all = np.empty(len(me.loops) * 2, dtype=np.float32)
        uv_layer.foreach_get("uv", uv_all)
        uv_all = uv_all.reshape(-1, 2)

        order = active_idx[np.argsort(tri_max[active_idx])]
        scale = float(size - 1)
        for ti in order:
            w = float(tri_max[ti])
            l0, l1, l2 = tri_loops[ti]
            u0, v0 = uv_all[l0]
            u1, v1 = uv_all[l1]
            u2, v2 = uv_all[l2]
            pts = [
                (float(u0) * scale, (1.0 - float(v0)) * scale),
                (float(u1) * scale, (1.0 - float(v1)) * scale),
                (float(u2) * scale, (1.0 - float(v2)) * scale),
            ]
            draw.polygon(pts, fill=int(min(255, max(0, round(w * 255.0)))))

    if blur > 0.0:
        out_img = out_img.filter(ImageFilter.GaussianBlur(radius=blur))
    return np.asarray(out_img, dtype=np.float32) / 255.0


def _extract_colosso_furnace_emissive(mesh_obj, albedo_pil: Image.Image) -> Image.Image:
    """
    Extracts glowing molten orange/amber furnace chest grill, back furnace vent,
    and recessed eye slits from nb_4's baked albedo strictly inside 3D anatomical zones.
    Avoids rust-red armor paint and yellow foot stains.
    """
    alb = np.asarray(albedo_pil, dtype=np.float32) / 255.0
    r, g, b = alb[:, :, 0], alb[:, :, 1], alb[:, :, 2]
    lum = 0.299 * r + 0.587 * g + 0.114 * b

    # Front chest furnace grate: |x|<0.20, y<-0.34, z in [1.20, 1.54] (raw h=1.90 coords)
    def chest_grill_zone(co: np.ndarray) -> np.ndarray:
        in_x = np.clip((0.21 - np.abs(co[:, 0])) / 0.04, 0.0, 1.0)
        in_y = np.clip((-0.34 - co[:, 1]) / 0.06, 0.0, 1.0)
        in_z = np.clip((co[:, 2] - 1.19) / 0.05, 0.0, 1.0) * np.clip((1.54 - co[:, 2]) / 0.05, 0.0, 1.0)
        return in_x * in_y * in_z

    # Back furnace vent: |x|<0.19, y>-0.18, z in [1.20, 1.50]
    def back_vent_zone(co: np.ndarray) -> np.ndarray:
        in_x = np.clip((0.20 - np.abs(co[:, 0])) / 0.04, 0.0, 1.0)
        in_y = np.clip((co[:, 1] - (-0.18)) / 0.06, 0.0, 1.0)
        in_z = np.clip((co[:, 2] - 1.20) / 0.05, 0.0, 1.0) * np.clip((1.50 - co[:, 2]) / 0.05, 0.0, 1.0)
        return in_x * in_y * in_z

    # Skull eye slits (two tight symmetric sockets beneath heavy brow)
    def eye_slit_zone(co: np.ndarray) -> np.ndarray:
        dl = np.linalg.norm((co - np.array([0.072, -0.58, 1.715])) * np.array([1.2, 0.9, 2.2]), axis=1)
        dr = np.linalg.norm((co - np.array([-0.032, -0.58, 1.715])) * np.array([1.2, 0.9, 2.2]), axis=1)
        # nb_4 raw mesh has ~+0.02 X offset, so check centered symmetrically around x=+0.02.
        d = np.minimum(dl, dr)
        return np.clip(1.0 - d / 0.055, 0.0, 1.0) * (co[:, 1] < -0.50)

    m_chest = _rasterize_3d_mask_to_uv(mesh_obj, TEX_SIZE, chest_grill_zone, blur=1.8)
    m_back = _rasterize_3d_mask_to_uv(mesh_obj, TEX_SIZE, back_vent_zone, blur=1.8)
    m_eye = _rasterize_3d_mask_to_uv(mesh_obj, TEX_SIZE, eye_slit_zone, blur=1.2)

    # Strong molten orange-amber chroma filter (rejects grey/brown/rust and pale beige).
    orange_core = (
        np.clip((r - b - 0.30) / 0.28, 0.0, 1.0)
        * np.clip((r - 0.48) / 0.30, 0.0, 1.0)
        * np.clip((g - b - 0.06) / 0.22, 0.0, 1.0)
    )
    hot_gold = np.clip((r - 0.78) / 0.20, 0.0, 1.0) * np.clip((g - 0.42) / 0.32, 0.0, 1.0) * np.clip((0.40 - b) / 0.28, 0.0, 1.0)

    furnace_mask = np.maximum(m_chest, m_back)
    grill_sig = orange_core * furnace_mask
    hot_sig = hot_gold * furnace_mask

    # Eye sockets: recessed dark slits inside tight eye zone glow hot amber-orange.
    eye_sig = np.clip((0.28 - lum) / 0.22, 0.0, 1.0) * np.clip((m_eye - 0.20) / 0.45, 0.0, 1.0)

    em = np.zeros_like(alb)
    em += grill_sig[:, :, None] * np.array([1.00, 0.38, 0.06], dtype=np.float32) * 0.95
    em += hot_sig[:, :, None] * np.array([1.00, 0.78, 0.24], dtype=np.float32) * 0.85
    em += eye_sig[:, :, None] * np.array([1.00, 0.48, 0.08], dtype=np.float32) * 1.00

    # Small bloom halo around emissive furnace bars for rich incandescent readability
    em_u8 = np.clip(em * 255.0 + 0.5, 0.0, 255.0).astype(np.uint8)
    em_pil = Image.fromarray(em_u8, mode="RGB")
    glow = em_pil.filter(ImageFilter.GaussianBlur(radius=2.2))
    em_mix = np.clip(np.asarray(em_pil, dtype=np.float32) + np.asarray(glow, dtype=np.float32) * 0.32, 0.0, 255.0).astype(np.uint8)
    return Image.fromarray(em_mix, mode="RGB")


def extract_pbr_maps_pre_weld(mesh_obj, cfg: Dict[str, object]) -> Tuple[Dict[str, str], Dict[str, float]]:
    """Extracts albedo, normal, roughness, emissive as 1024x1024 8-bit RGB (alpha=False) BEFORE weld/strip."""
    os.makedirs(TEXTURES_DIR, exist_ok=True)
    boss_id = str(cfg["boss_id"])
    src_dir = os.path.join(EXTRACT_ROOT, str(cfg["src_dir"]))

    alb_img = nrm_img = rgh_img = None
    rgh_ch: Optional[str] = None
    for mat in mesh_obj.data.materials:
        if not mat or not mat.use_nodes or not mat.node_tree:
            continue
        bsdf = next((n for n in mat.node_tree.nodes if n.type == "BSDF_PRINCIPLED"), None)
        if bsdf is None:
            continue
        if alb_img is None:
            alb_img, _ = _trace_socket_image(bsdf.inputs.get("Base Color"))
        if nrm_img is None:
            nrm_img, _ = _trace_socket_image(bsdf.inputs.get("Normal"))
        if rgh_img is None:
            rgh_img, rgh_ch = _trace_socket_image(bsdf.inputs.get("Roughness"))
        if alb_img is not None:
            break

    assert alb_img is not None, f"{boss_id}: missing albedo texture in GLB!"
    assert nrm_img is not None, f"{boss_id}: missing normal texture in GLB!"
    assert rgh_img is not None, f"{boss_id}: missing roughness texture in GLB!"

    # 1. Albedo (1024x1024 RGB sRGB)
    alb_pil = _blender_image_to_rgb_pil(alb_img).resize((TEX_SIZE, TEX_SIZE), Image.Resampling.LANCZOS)
    alb_path = os.path.join(TEXTURES_DIR, f"tex_{boss_id}_albedo.png")
    alb_pil.save(alb_path, format="PNG", optimize=True)

    # 2. Normal (1024x1024 RGB linear, unit-renormalized tangent vectors)
    nrm_pil = _blender_image_to_rgb_pil(nrm_img).resize((TEX_SIZE, TEX_SIZE), Image.Resampling.BILINEAR)
    n_arr = np.asarray(nrm_pil, dtype=np.float32) / 255.0 * 2.0 - 1.0
    n_len = np.sqrt(np.maximum(1e-8, np.sum(n_arr * n_arr, axis=2, keepdims=True)))
    n_u8 = np.clip(((n_arr / n_len) * 0.5 + 0.5) * 255.0 + 0.5, 0.0, 255.0).astype(np.uint8)
    nrm_path = os.path.join(TEXTURES_DIR, f"tex_{boss_id}_normal.png")
    Image.fromarray(n_u8, mode="RGB").save(nrm_path, format="PNG", optimize=True)

    # 3. Roughness (1024x1024 RGB linear, green channel duplicated to R=G=B, alpha=False)
    rgh_src = _blender_image_to_rgb_pil(rgh_img).resize((TEX_SIZE, TEX_SIZE), Image.Resampling.BILINEAR)
    ch_idx = {"R": 0, "G": 1, "B": 2}.get(rgh_ch or "G", 1)
    rgh_chan = np.asarray(rgh_src, dtype=np.uint8)[:, :, ch_idx]
    rgh_rgb = np.stack([rgh_chan, rgh_chan, rgh_chan], axis=-1)
    rgh_path = os.path.join(TEXTURES_DIR, f"tex_{boss_id}_roughness.png")
    Image.fromarray(rgh_rgb, mode="RGB").save(rgh_path, format="PNG", optimize=True)

    # 4. Emissive (1024x1024 RGB sRGB, alpha=False)
    em_path = os.path.join(TEXTURES_DIR, f"tex_{boss_id}_emissive.png")
    if cfg["em_mode"] == "native":
        native_em = os.path.join(src_dir, "texture_emissive.png")
        assert os.path.isfile(native_em), f"{boss_id}: missing native emissive {native_em}"
        with Image.open(native_em) as em_raw:
            em_pil = em_raw.convert("RGB").resize((TEX_SIZE, TEX_SIZE), Image.Resampling.LANCZOS)
    elif cfg["em_mode"] == "extract_furnace":
        em_pil = _extract_colosso_furnace_emissive(mesh_obj, alb_pil)
    else:
        raise ValueError(f"Unknown em_mode: {cfg['em_mode']}")

    em_pil.save(em_path, format="PNG", optimize=True)
    em_arr = np.asarray(em_pil, dtype=np.uint8)
    em_max = em_arr.max(axis=2)
    em_stats = {
        "max_val": float(em_arr.max()),
        "pct_gt10": round(float((em_max > 10).mean() * 100.0), 3),
        "pct_gt100": round(float((em_max > 100).mean() * 100.0), 3),
    }

    paths = {
        "albedo": alb_path,
        "normal": nrm_path,
        "roughness": rgh_path,
        "emissive": em_path,
    }
    for k, p in paths.items():
        with Image.open(p) as chk:
            assert chk.size == (TEX_SIZE, TEX_SIZE), f"{p}: bad size {chk.size}"
            assert chk.mode == "RGB", f"{p}: expected RGB (alpha=False), got {chk.mode}"
    return paths, em_stats


def assign_clean_material(mesh_obj, boss_id: str, tex_paths: Dict[str, str], em_strength: float) -> None:
    mat_name = f"Mat_{boss_id}"
    mat = bpy.data.materials.new(name=mat_name)
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()

    out = nt.nodes.new("ShaderNodeOutputMaterial")
    out.location = (420, 0)
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.location = (100, 0)
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])

    def _load(path: str, colorspace: str, loc: Tuple[int, int]):
        img = bpy.data.images.load(path, check_existing=False)
        img.colorspace_settings.name = colorspace
        img.name = os.path.basename(path)
        node = nt.nodes.new("ShaderNodeTexImage")
        node.image = img
        node.location = loc
        return node

    n_alb = _load(tex_paths["albedo"], "sRGB", (-320, 260))
    nt.links.new(n_alb.outputs["Color"], bsdf.inputs["Base Color"])

    n_rgh = _load(tex_paths["roughness"], "Non-Color", (-320, 0))
    nt.links.new(n_rgh.outputs["Color"], bsdf.inputs["Roughness"])

    n_nrm = _load(tex_paths["normal"], "Non-Color", (-560, -260))
    nmap = nt.nodes.new("ShaderNodeNormalMap")
    nmap.inputs["Strength"].default_value = 1.0
    nmap.location = (-220, -260)
    nt.links.new(n_nrm.outputs["Color"], nmap.inputs["Color"])
    nt.links.new(nmap.outputs["Normal"], bsdf.inputs["Normal"])

    n_em = _load(tex_paths["emissive"], "sRGB", (-320, -520))
    nt.links.new(n_em.outputs["Color"], bsdf.inputs["Emission Color"])
    bsdf.inputs["Emission Strength"].default_value = float(em_strength)

    mesh_obj.data.materials.clear()
    mesh_obj.data.materials.append(mat)
    for m in list(bpy.data.materials):
        if m != mat and m.users == 0:
            bpy.data.materials.remove(m)


# ---------------------------------------------------------------------------
# Skeleton Specs (calibrated directly from orthographic ruler grids, shifted to pelvis Y=0)
# Format: (bone_name, parent_name, head_xyz, tail_xyz, deform_skin, zone_tag)
# ---------------------------------------------------------------------------


BoneSpec = Tuple[str, Optional[str], Tuple[float, float, float], Tuple[float, float, float], bool, str]


def _make_biped_tail_spec(
    boss_id: str,
    pelvis_z: float,
    spine_z: float,
    spine2_z: float,
    chest_z: float,
    neck_z: float,
    head_top_z: float,
    core_y: float,
    head_y: float,
    pauldron_in: Tuple[float, float, float],
    pauldron_out: Tuple[float, float, float],
    arm_l: List[Tuple[float, float, float]],
    arm_r: List[Tuple[float, float, float]],
    leg_x_hip: float,
    leg_x_knee: float,
    leg_x_ankle: float,
    leg_x_toe: float,
    hip_y: float,
    knee_y: float,
    ankle_y: float,
    toe_y: float,
    knee_z: float,
    ankle_z: float,
    toe_z: float,
    tail_pts: List[Tuple[float, float, float]],
    robe_spec: Optional[Tuple[float, float, float, float, float]] = None,
) -> List[BoneSpec]:
    bones: List[BoneSpec] = [
        ("Root", None, (0.0, 0.0, 0.0), (0.0, 0.0, 0.16), False, "root"),
        ("Pelvis", "Root", (0.0, core_y, pelvis_z), (0.0, core_y, spine_z), True, "core"),
        ("Spine", "Pelvis", (0.0, core_y, spine_z), (0.0, core_y, spine2_z), True, "core"),
        ("Spine_02", "Spine", (0.0, core_y, spine2_z), (0.0, core_y, chest_z), True, "core"),
        ("Chest", "Spine_02", (0.0, core_y, chest_z), (0.0, head_y * 0.5 + core_y * 0.5, neck_z), True, "core"),
        ("Neck", "Chest", (0.0, head_y * 0.5 + core_y * 0.5, neck_z), (0.0, head_y, neck_z + (head_top_z - neck_z) * 0.34), True, "head"),
        ("Head", "Neck", (0.0, head_y, neck_z + (head_top_z - neck_z) * 0.34), (0.0, head_y - 0.02, head_top_z), True, "head"),
    ]

    # Pauldrons (L=+X, R=-X)
    for side, sgn in (("L", 1.0), ("R", -1.0)):
        px0, py0, pz0 = pauldron_in
        px1, py1, pz1 = pauldron_out
        bones.append((f"Pauldron_{side}", "Chest", (sgn * px0, py0, pz0), (sgn * px1, py1, pz1), True, f"pauldron_{side}"))

    # Arms (4 pts -> 3 bones: Arm, Forearm, Hand)
    for side, pts in (("L", arm_l), ("R", arm_r)):
        bones.append((f"Arm_{side}", "Chest", pts[0], pts[1], True, f"arm_{side}"))
        bones.append((f"Forearm_{side}", f"Arm_{side}", pts[1], pts[2], True, f"arm_{side}"))
        bones.append((f"Hand_{side}", f"Forearm_{side}", pts[2], pts[3], True, f"arm_{side}"))

    # Legs (4 pts -> 3 bones: Leg, Shin, Foot)
    for side, sgn in (("L", 1.0), ("R", -1.0)):
        h_pt = (sgn * leg_x_hip, hip_y, pelvis_z)
        k_pt = (sgn * leg_x_knee, knee_y, knee_z)
        a_pt = (sgn * leg_x_ankle, ankle_y, ankle_z)
        t_pt = (sgn * leg_x_toe, toe_y, toe_z)
        bones.append((f"Leg_{side}", "Pelvis", h_pt, k_pt, True, f"leg_{side}"))
        bones.append((f"Shin_{side}", f"Leg_{side}", k_pt, a_pt, True, f"leg_{side}"))
        bones.append((f"Foot_{side}", f"Shin_{side}", a_pt, t_pt, True, f"leg_{side}"))

    # Tail (5 pts -> 4 bones: Tail_1..4)
    prev = "Pelvis"
    for i in range(4):
        bn = f"Tail_{i + 1}"
        bones.append((bn, prev, tail_pts[i], tail_pts[i + 1], True, "tail"))
        prev = bn

    # Optional flowing robe skirt bones (for db_123_sacerdote_abissal)
    if robe_spec is not None:
        rx0, rx1, ry, rz0, rz1 = robe_spec
        bones.append(("Robe_L", "Pelvis", (rx0, ry, rz0), (rx1, ry, rz1), True, "robe_L"))
        bones.append(("Robe_R", "Pelvis", (-rx0, ry, rz0), (-rx1, ry, rz1), True, "robe_R"))

    return bones


def get_skeleton_spec(boss_id: str) -> List[BoneSpec]:
    if boss_id == "db_122_pangolim_forja":
        # Shifted by (0.0, +0.26) from raw ortho grid -> torso/pelvis centered near Y=0.0
        arm_r_pts = [
            (-0.34, 0.00, 1.40),
            (-0.50, 0.02, 1.05),
            (-0.54, -0.04, 0.72),
            (-0.53, -0.10, 0.50),
        ]
        arm_l_pts = [(-p[0], p[1], p[2]) for p in arm_r_pts]
        return _make_biped_tail_spec(
            boss_id=boss_id,
            pelvis_z=0.78, spine_z=0.96, spine2_z=1.15, chest_z=1.32, neck_z=1.47, head_top_z=1.84,
            core_y=-0.01, head_y=-0.09,
            pauldron_in=(0.28, 0.02, 1.44), pauldron_out=(0.48, 0.03, 1.54),
            arm_l=arm_l_pts, arm_r=arm_r_pts,
            leg_x_hip=0.21, leg_x_knee=0.24, leg_x_ankle=0.24, leg_x_toe=0.24,
            hip_y=0.00, knee_y=-0.04, ankle_y=0.01, toe_y=-0.19,
            knee_z=0.44, ankle_z=0.14, toe_z=0.04,
            tail_pts=[
                (0.0, 0.20, 0.68),
                (0.0, 0.30, 0.48),
                (0.0, 0.44, 0.28),
                (0.0, 0.62, 0.14),
                (0.0, 0.84, 0.05),
            ],
        )

    if boss_id == "db_123_sacerdote_abissal":
        # Shifted by (0.0, +0.18) from raw ortho grid -> upright slender robed priest
        arm_r_pts = [
            (-0.22, 0.01, 1.44),
            (-0.31, 0.00, 1.13),
            (-0.37, -0.02, 0.88),
            (-0.38, -0.04, 0.72),
        ]
        arm_l_pts = [(-p[0], p[1], p[2]) for p in arm_r_pts]
        return _make_biped_tail_spec(
            boss_id=boss_id,
            pelvis_z=0.84, spine_z=1.02, spine2_z=1.20, chest_z=1.36, neck_z=1.50, head_top_z=1.86,
            core_y=0.01, head_y=-0.02,
            pauldron_in=(0.15, 0.01, 1.48), pauldron_out=(0.28, 0.02, 1.54),
            arm_l=arm_l_pts, arm_r=arm_r_pts,
            leg_x_hip=0.11, leg_x_knee=0.12, leg_x_ankle=0.12, leg_x_toe=0.14,
            hip_y=0.00, knee_y=-0.01, ankle_y=0.01, toe_y=-0.14,
            knee_z=0.45, ankle_z=0.13, toe_z=0.04,
            tail_pts=[
                (0.0, 0.10, 0.62),
                (0.0, 0.15, 0.38),
                (0.0, 0.26, 0.20),
                (0.0, 0.40, 0.10),
                (0.0, 0.54, 0.05),
            ],
            robe_spec=(0.17, 0.22, -0.02, 0.82, 0.36),
        )

    if boss_id == "db_125_colosso_fornalha":
        # Shifted by (-0.02, +0.30) from raw ortho grid -> +X is LEFT cannon arm, -X is RIGHT crushing fist
        arm_l_pts = [
            (0.32, 0.02, 1.46),
            (0.44, 0.01, 1.15),
            (0.49, -0.10, 0.88),
            (0.55, -0.26, 0.62),
        ]
        arm_r_pts = [
            (-0.34, 0.02, 1.46),
            (-0.49, -0.02, 1.12),
            (-0.55, -0.15, 0.86),
            (-0.56, -0.26, 0.56),
        ]
        return _make_biped_tail_spec(
            boss_id=boss_id,
            pelvis_z=0.78, spine_z=0.98, spine2_z=1.18, chest_z=1.36, neck_z=1.52, head_top_z=1.86,
            core_y=0.01, head_y=-0.08,
            pauldron_in=(0.28, 0.02, 1.48), pauldron_out=(0.48, 0.02, 1.56),
            arm_l=arm_l_pts, arm_r=arm_r_pts,
            leg_x_hip=0.21, leg_x_knee=0.24, leg_x_ankle=0.26, leg_x_toe=0.28,
            hip_y=0.02, knee_y=-0.04, ankle_y=0.00, toe_y=-0.24,
            knee_z=0.44, ankle_z=0.16, toe_z=0.04,
            tail_pts=[
                (0.0, 0.20, 0.70),
                (0.0, 0.36, 0.52),
                (0.0, 0.55, 0.39),
                (0.0, 0.80, 0.34),
                (0.0, 1.04, 0.35),
            ],
        )

    if boss_id == "db_128_senhor_draconato":
        # Shifted by (0.0, +0.29) from raw ortho grid -> sleek horned dragonkin knight
        arm_r_pts = [
            (-0.28, 0.01, 1.44),
            (-0.42, 0.01, 1.12),
            (-0.45, -0.03, 0.85),
            (-0.44, -0.07, 0.65),
        ]
        arm_l_pts = [(-p[0], p[1], p[2]) for p in arm_r_pts]
        return _make_biped_tail_spec(
            boss_id=boss_id,
            pelvis_z=0.80, spine_z=0.98, spine2_z=1.18, chest_z=1.36, neck_z=1.51, head_top_z=1.86,
            core_y=0.00, head_y=-0.06,
            pauldron_in=(0.24, 0.01, 1.46), pauldron_out=(0.41, 0.01, 1.54),
            arm_l=arm_l_pts, arm_r=arm_r_pts,
            leg_x_hip=0.17, leg_x_knee=0.20, leg_x_ankle=0.21, leg_x_toe=0.22,
            hip_y=0.01, knee_y=-0.05, ankle_y=-0.01, toe_y=-0.20,
            knee_z=0.45, ankle_z=0.14, toe_z=0.04,
            tail_pts=[
                (0.0, 0.15, 0.72),
                (0.0, 0.31, 0.50),
                (0.0, 0.47, 0.30),
                (0.0, 0.64, 0.18),
                (0.0, 0.83, 0.12),
            ],
        )

    raise ValueError(f"Unknown boss_id: {boss_id}")


# ---------------------------------------------------------------------------
# Armature Construction & Zone-Aware Anatomical Skinning
# ---------------------------------------------------------------------------


def build_armature(boss_id: str, spec: Sequence[BoneSpec], expected_bones: int):
    assert len(spec) == expected_bones, f"{boss_id}: expected {expected_bones} bones, got {len(spec)}"
    arm_data = bpy.data.armatures.new(name="Armature")
    arm_obj = bpy.data.objects.new(name="Armature", object_data=arm_data)
    bpy.context.collection.objects.link(arm_obj)
    bpy.ops.object.select_all(action="DESELECT")
    arm_obj.select_set(True)
    bpy.context.view_layer.objects.active = arm_obj
    bpy.ops.object.mode_set(mode="EDIT")

    eb_map: Dict[str, object] = {}
    for bn, parent_name, hd, tl, deform, _zone in spec:
        eb = arm_data.edit_bones.new(bn)
        eb.head = Vector(hd)
        eb.tail = Vector(tl)
        if (eb.tail - eb.head).length < 0.01:
            eb.tail = eb.head + Vector((0.0, 0.0, 0.05))
        eb.use_deform = bool(deform)
        if parent_name and parent_name in eb_map:
            eb.parent = eb_map[parent_name]
            eb.use_connect = False
        eb_map[bn] = eb

    bpy.ops.object.mode_set(mode="OBJECT")
    arm_obj.data.pose_position = "POSE"
    return arm_obj


def _point_to_segments_dist(pts: np.ndarray, seg_a: np.ndarray, seg_b: np.ndarray) -> np.ndarray:
    ab = seg_b - seg_a
    ab_len2 = np.maximum(1e-10, np.sum(ab * ab, axis=1))
    pa = pts[:, None, :] - seg_a[None, :, :]
    t = np.sum(pa * ab[None, :, :], axis=2) / ab_len2[None, :]
    t = np.clip(t, 0.0, 1.0)
    proj = seg_a[None, :, :] + t[:, :, None] * ab[None, :, :]
    diff = pts[:, None, :] - proj
    return np.sqrt(np.sum(diff * diff, axis=2))


def _arm_gate_x(boss_id: str, z: np.ndarray) -> np.ndarray:
    """Exact air-gap midpoint between torso/thigh/robe and hanging arm/hand measured from GLB slices."""
    if boss_id == "db_122_pangolim_forja":
        return np.where(z < 0.88, 0.41, np.where(z < 1.18, 0.36, 0.28)).astype(np.float32)
    if boss_id == "db_123_sacerdote_abissal":
        return np.where(z < 0.96, 0.265, np.where(z < 1.06, 0.245, 0.21)).astype(np.float32)
    if boss_id == "db_125_colosso_fornalha":
        return np.where(z < 0.85, 0.36, np.where(z < 0.95, 0.335, np.where(z < 1.05, 0.31, 0.275))).astype(np.float32)
    if boss_id == "db_128_senhor_draconato":
        return np.where(z < 0.98, 0.335, np.where(z < 1.18, 0.275, 0.24)).astype(np.float32)
    raise ValueError(boss_id)


def _compute_zone_compat(boss_id: str, pts: np.ndarray, bone_zones: Sequence[str]) -> Tuple[np.ndarray, np.ndarray]:
    x, y, z = pts[:, 0], pts[:, 1], pts[:, 2]
    n_v = len(pts)
    n_b = len(bone_zones)
    compat = np.ones((n_v, n_b), dtype=np.float32)
    allow = np.ones((n_v, n_b), dtype=np.float32)

    if boss_id == "db_122_pangolim_forja":
        arm_z0, arm_z1, leg_z1, tail_y0, head_z0, shoulder_z, shoulder_x = 0.42, 1.60, 0.88, 0.14, 1.46, 1.24, 0.26
    elif boss_id == "db_123_sacerdote_abissal":
        arm_z0, arm_z1, leg_z1, tail_y0, head_z0, shoulder_z, shoulder_x = 0.62, 1.56, 0.90, 0.10, 1.52, 1.24, 0.17
    elif boss_id == "db_125_colosso_fornalha":
        arm_z0, arm_z1, leg_z1, tail_y0, head_z0, shoulder_z, shoulder_x = 0.44, 1.62, 0.90, 0.18, 1.52, 1.24, 0.27
    elif boss_id == "db_128_senhor_draconato":
        arm_z0, arm_z1, leg_z1, tail_y0, head_z0, shoulder_z, shoulder_x = 0.54, 1.58, 0.92, 0.14, 1.52, 1.24, 0.22
    else:
        raise ValueError(boss_id)

    gate_x = _arm_gate_x(boss_id, z)
    in_arm_band = (z >= arm_z0 - 0.04) & (z < shoulder_z)
    in_arm_l = x >= gate_x
    if boss_id == "db_125_colosso_fornalha":
        # Massive crushing RIGHT fist (-X) juts forward past y < -0.22 down to |x|=0.31 while thigh sits behind y >= -0.22.
        in_arm_r = ((x <= -0.31) & (y < -0.22)) | (x <= -0.37)
    else:
        in_arm_r = x <= -gate_x
    in_body_x = (~in_arm_l) & (~in_arm_r)

    for bi, zn in enumerate(bone_zones):
        c = np.full(n_v, 1.0, dtype=np.float32)
        a = np.full(n_v, 1.0, dtype=np.float32)
        if zn == "arm_L":
            a *= np.where(x > 0.05, 1.0, 0.0)
            a *= np.where(in_arm_band, np.where(in_arm_l, 1.0, 0.0), np.where((z >= shoulder_z) & (x >= shoulder_x), 1.0, 0.0))
            c *= np.where(z < arm_z1 + 0.06, 1.0, 0.08)
        elif zn == "arm_R":
            a *= np.where(x < -0.05, 1.0, 0.0)
            a *= np.where(in_arm_band, np.where(in_arm_r, 1.0, 0.0), np.where((z >= shoulder_z) & (x <= -shoulder_x), 1.0, 0.0))
            c *= np.where(z < arm_z1 + 0.06, 1.0, 0.08)
        elif zn == "pauldron_L":
            a *= np.where((x > 0.10) & (z > 1.24), 1.0, 0.0)
            c *= np.where((z > 1.32) & (z < 1.68), 1.0, 0.08)
        elif zn == "pauldron_R":
            a *= np.where((x < -0.10) & (z > 1.24), 1.0, 0.0)
            c *= np.where((z > 1.32) & (z < 1.68), 1.0, 0.08)
        elif zn == "leg_L":
            a *= np.where(x >= -0.02, 1.0, 0.0)
            a *= np.where(in_arm_band, np.where(in_body_x, 1.0, 0.0), np.where(z < arm_z0 - 0.04, 1.0, 0.0))
            a *= np.where(z < leg_z1 + 0.06, 1.0, 0.0)
            a *= np.where(y < tail_y0 + 0.04, 1.0, 0.0)
        elif zn == "leg_R":
            a *= np.where(x <= 0.02, 1.0, 0.0)
            a *= np.where(in_arm_band, np.where(in_body_x, 1.0, 0.0), np.where(z < arm_z0 - 0.04, 1.0, 0.0))
            a *= np.where(z < leg_z1 + 0.06, 1.0, 0.0)
            a *= np.where(y < tail_y0 + 0.04, 1.0, 0.0)
        elif zn == "tail":
            a *= np.where((y > tail_y0 - 0.03) & (z < 0.88) & (np.abs(x) < 0.30), 1.0, 0.0)
            c *= np.where(np.abs(x) < 0.24, 1.0, 0.25)
        elif zn == "head":
            a *= np.where((z >= head_z0 - 0.14) & (np.abs(x) < 0.36), 1.0, 0.0)
            c *= np.where(z > head_z0 - 0.08, 1.0, 0.08)
        elif zn == "core":
            a *= np.where(in_arm_band, np.where(in_body_x, 1.0, 0.0), np.where(z >= shoulder_z, 1.0, 0.0))
            c *= np.where(z > 0.64, 1.0, 0.08)
            c *= np.where(z < head_z0 + 0.10, 1.0, 0.18)
            c *= np.where(y < tail_y0 + 0.10, 1.0, 0.12)
        elif zn == "robe_L":
            a *= np.where((x > 0.06) & ((~in_arm_band) | in_body_x) & (z > 0.22) & (z < 0.92) & (y < tail_y0 + 0.04), 1.0, 0.0)
        elif zn == "robe_R":
            a *= np.where((x < -0.06) & ((~in_arm_band) | in_body_x) & (z > 0.22) & (z < 0.92) & (y < tail_y0 + 0.04), 1.0, 0.0)
        compat[:, bi] = c
        allow[:, bi] = a

    # Guarantee every vertex allows at least its nearest compatible bone.
    none_allowed = allow.sum(axis=1) < 0.5
    if np.any(none_allowed):
        allow[none_allowed, :] = 1.0

    return compat, allow


def skin_mesh_anatomical(mesh_obj, arm_obj, spec: Sequence[BoneSpec], boss_id: str, sharpness: float) -> Tuple[int, int]:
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

    dists = _point_to_segments_dist(pts, seg_a, seg_b)
    compat, allow = _compute_zone_compat(boss_id, pts, bone_zones)
    eff_d = np.where(allow > 0.5, dists / np.maximum(0.02, compat), 1e6)

    min_d = np.min(eff_d, axis=1, keepdims=True)
    sigma = np.maximum(float(sharpness), np.minimum(min_d, 0.5) * 0.45)
    logits = np.clip(-((eff_d - min_d) / sigma) ** 2, -40.0, 0.0)
    W = np.exp(logits) * allow
    wsum = W.sum(axis=1, keepdims=True)
    zero_rows = wsum[:, 0] < 1e-12
    if np.any(zero_rows):
        # Fallback strictly to closest ALLOWED bone.
        allowed_d = np.where(allow[zero_rows] > 0.5, dists[zero_rows], 1e6)
        best = np.argmin(allowed_d, axis=1)
        W[zero_rows] = 0.0
        W[np.where(zero_rows)[0], best] = 1.0
        wsum[zero_rows, 0] = 1.0
    W /= wsum

    # 3-pass vectorized Laplacian smoothing constrained strictly by hard allow_mask.
    adj: List[List[int]] = [[] for _ in range(n_v)]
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
            W = (0.55 * W + 0.45 * W_nbr) * allow
            s_cur = W.sum(axis=1, keepdims=True)
            W = np.where(s_cur > 1e-12, W / np.maximum(1e-12, s_cur), W)

    # Clamp to top-4 weights per vertex and normalize to 1.0
    top_idx = np.argpartition(W, -4, axis=1)[:, -4:]
    top_vals = np.maximum(np.take_along_axis(W, top_idx, axis=1), 0.0)
    s_top = top_vals.sum(axis=1, keepdims=True)
    bad = s_top[:, 0] < 1e-8
    if np.any(bad):
        allowed_d = np.where(allow[bad] > 0.5, dists[bad], 1e6)
        nearest = np.argmin(allowed_d, axis=1)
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
# Animation Authoring (8 bare clips @ 30 FPS, loop seams <= 1e-5, Root XY drift == 0)
# Sign reminders for Blender (-Y forward, +Z up, +X anatomical Left):
#   +rx on upright bone (Spine/Head) = bow FORWARD (-Y)
#   -rx on hanging limb (Arm/Leg)  = swing FORWARD (-Y)
#   +rx on Shin                    = bend knee BACKWARD (+Y)
#   -ry on Arm_L (+X) / +ry on Arm_R (-X) = raise arm OUTWARD
#   +rz turns forward (-Y) face/chest toward +X (Left)
# ---------------------------------------------------------------------------


def _smoothstep(t: float) -> float:
    x = max(0.0, min(1.0, t))
    return x * x * (3.0 - 2.0 * x)


def _bell(t: float, peak: float = 0.5, width: float = 0.25) -> float:
    return math.exp(-((t - peak) / max(1e-4, width)) ** 2)


def _attack_env(u: float, windup: float = 0.30, strike: float = 0.48, recover: float = 0.96) -> float:
    if u < windup:
        return -0.70 * math.sin((u / max(1e-4, windup)) * math.pi * 0.5)
    if u < strike:
        t = (u - windup) / max(1e-4, strike - windup)
        return -0.70 + 1.70 * _smoothstep(t)
    if u < recover:
        t = (u - strike) / max(1e-4, recover - strike)
        return 1.0 - _smoothstep(t)
    return 0.0


def _reset_pose(pb_map: Dict[str, object]) -> None:
    for pb in pb_map.values():
        pb.rotation_mode = "XYZ"
        pb.rotation_euler = (0.0, 0.0, 0.0)
        pb.location = (0.0, 0.0, 0.0)
        pb.scale = (1.0, 1.0, 1.0)


def _world_rot(pb, rx_deg: float = 0.0, ry_deg: float = 0.0, rz_deg: float = 0.0) -> None:
    if pb is None:
        return
    r_world = Euler((math.radians(rx_deg), math.radians(ry_deg), math.radians(rz_deg)), "XYZ").to_matrix()
    rest3 = pb.bone.matrix_local.to_3x3()
    r_local = rest3.inverted() @ r_world @ rest3
    pb.rotation_mode = "XYZ"
    pb.rotation_euler = r_local.to_euler("XYZ")


def _world_loc(pb, dx: float = 0.0, dy: float = 0.0, dz: float = 0.0) -> None:
    if pb is None:
        return
    rest3 = pb.bone.matrix_local.to_3x3()
    pb.location = rest3.inverted() @ Vector((dx, dy, dz))


def apply_boss_pose(boss_id: str, clip_name: str, u: float, pb_map: Dict[str, object]) -> None:
    _reset_pose(pb_map)
    two_pi = 2.0 * math.pi
    ph = two_pi * u
    s1 = math.sin(ph)
    c1 = math.cos(ph)
    s2 = math.sin(2.0 * ph)

    wr = lambda n, x=0.0, y=0.0, z=0.0: _world_rot(pb_map.get(n), x, y, z)
    wl = lambda n, x=0.0, y=0.0, z=0.0: _world_loc(pb_map.get(n), x, y, z)

    is_priest = boss_id == "db_123_sacerdote_abissal"
    is_colosso = boss_id == "db_125_colosso_fornalha"
    is_pangolim = boss_id == "db_122_pangolim_forja"

    # Root ALWAYS stays strictly at (0,0,0) on Walk (and all clips here to keep grounded hitbox exact).
    if clip_name == "Spawn":
        rise = _smoothstep(min(1.0, u / 0.65))
        settle = _bell(u, 0.72, 0.16)
        wl("Pelvis", 0.0, 0.0, -0.34 * (1.0 - rise) + 0.03 * settle)
        wr("Spine", 18.0 * (1.0 - rise) - 8.0 * settle, 0.0, 0.0)
        wr("Chest", 14.0 * (1.0 - rise) - 10.0 * settle, 0.0, 0.0)
        wr("Head", -12.0 * settle, 0.0, 0.0)
        out = (12.0 if is_priest else 26.0) * settle + 14.0 * (1.0 - rise)
        wr("Arm_L", -24.0 * settle, -out, 0.0)
        wr("Arm_R", -24.0 * settle, out, 0.0)
        wr("Forearm_L", -18.0 * settle, 0.0, 0.0)
        wr("Forearm_R", -18.0 * settle, 0.0, 0.0)
        wr("Leg_L", -20.0 * (1.0 - rise), 0.0, 0.0)
        wr("Leg_R", -20.0 * (1.0 - rise), 0.0, 0.0)
        wr("Shin_L", 32.0 * (1.0 - rise), 0.0, 0.0)
        wr("Shin_R", 32.0 * (1.0 - rise), 0.0, 0.0)
        for i in range(4):
            wr(f"Tail_{i + 1}", -6.0 * settle, 0.0, 10.0 * math.sin(u * math.pi * 2.0 - i * 0.5) * (1.0 - u * 0.5))
        if is_priest:
            wr("Robe_L", 0.0, -8.0 * settle, 0.0)
            wr("Robe_R", 0.0, 8.0 * settle, 0.0)
        return

    if clip_name == "Idle":
        if is_priest:
            # Calm regal caster cadence: gentle vertical breath, serene hands, flowing tail & robe.
            wl("Pelvis", 0.0, 0.0, 0.020 * s1)
            wr("Spine", 1.8 * s1, 0.0, 2.0 * c1)
            wr("Chest", -2.4 * s1, 0.0, -2.5 * c1)
            wr("Neck", 1.5 * s1, 0.0, 1.5 * s1)
            wr("Head", -2.2 * s1, 1.8 * c1, -2.0 * c1)
            wr("Arm_L", -12.0 - 4.0 * s1, -8.0 - 2.5 * c1, 0.0)
            wr("Arm_R", -12.0 - 4.0 * c1, 8.0 + 2.5 * s1, 0.0)
            wr("Forearm_L", -20.0 - 4.0 * s1, 0.0, 0.0)
            wr("Forearm_R", -20.0 - 4.0 * c1, 0.0, 0.0)
            wr("Hand_L", -6.0 * c1, 0.0, 5.0 * s1)
            wr("Hand_R", -6.0 * s1, 0.0, -5.0 * c1)
            wr("Robe_L", 1.5 * s1, -3.5 * c1 - 2.0, 0.0)
            wr("Robe_R", -1.5 * s1, 3.5 * c1 + 2.0, 0.0)
            for i in range(4):
                wr(f"Tail_{i + 1}", 1.5 * s1, 0.0, (4.0 + i * 2.0) * math.sin(ph - i * 0.65))
        else:
            amp_h = 0.022 if is_pangolim else (0.018 if is_colosso else 0.024)
            wl("Pelvis", 0.0, 0.0, amp_h * s1)
            wr("Spine", (4.0 if is_pangolim else 2.5) + 2.4 * s1, 0.0, 2.5 * c1)
            wr("Chest", -3.0 * s1, 0.0, -3.2 * c1)
            wr("Head", -3.0 * s1, 0.0, 3.5 * c1)
            wr("Pauldron_L", 0.0, -2.5 * s1, 0.0)
            wr("Pauldron_R", 0.0, 2.5 * s1, 0.0)
            if is_colosso:
                # Left cannon held steady/alert, right crushing fist slightly coiled.
                wr("Arm_L", -14.0 - 3.0 * s1, -6.0, 0.0)
                wr("Forearm_L", -12.0 - 2.0 * s1, 0.0, 0.0)
                wr("Arm_R", -8.0 - 3.5 * s1, 8.0 + 2.0 * c1, 0.0)
                wr("Forearm_R", -18.0 - 4.0 * s1, 0.0, 0.0)
            else:
                wr("Arm_L", -6.0 - 3.5 * s1, -5.0 - 2.0 * c1, 0.0)
                wr("Arm_R", -6.0 - 3.5 * s1, 5.0 + 2.0 * c1, 0.0)
                wr("Forearm_L", -14.0 - 3.0 * s1, 0.0, 0.0)
                wr("Forearm_R", -14.0 - 3.0 * s1, 0.0, 0.0)
            for i in range(4):
                wr(f"Tail_{i + 1}", 2.0 * c1, 0.0, (5.0 + i * 2.5) * math.sin(ph - i * 0.55))
        return

    if clip_name == "Walk":
        if is_priest:
            # Smooth gliding caster stride, restrained knee lift, calm floating torso.
            wl("Pelvis", 0.0, 0.0, 0.024 * s2)
            wr("Pelvis", 0.0, 2.5 * s1, -4.0 * s1)
            wr("Spine", 4.0 + 1.5 * s2, 0.0, 4.0 * s1)
            wr("Chest", 1.5 * s2, 0.0, 4.0 * s1)
            wr("Head", -3.0, 0.0, -3.5 * s1)
            wr("Arm_L", -14.0 + 10.0 * s1, -8.0, 0.0)
            wr("Arm_R", -14.0 - 10.0 * s1, 8.0, 0.0)
            wr("Forearm_L", -20.0, 0.0, 0.0)
            wr("Forearm_R", -20.0, 0.0, 0.0)
            wr("Leg_L", -14.0 * s1, 0.0, 0.0)
            wr("Leg_R", 14.0 * s1, 0.0, 0.0)
            wr("Shin_L", 18.0 * max(0.0, s1), 0.0, 0.0)
            wr("Shin_R", 18.0 * max(0.0, -s1), 0.0, 0.0)
            wr("Foot_L", -8.0 * s1, 0.0, 0.0)
            wr("Foot_R", 8.0 * s1, 0.0, 0.0)
            wr("Robe_L", -8.0 * s1, -5.0 - 3.0 * s2, 0.0)
            wr("Robe_R", 8.0 * s1, 5.0 + 3.0 * s2, 0.0)
            for i in range(4):
                wr(f"Tail_{i + 1}", 1.5 * c1, 0.0, (6.0 + i * 2.5) * math.sin(ph - i * 0.60))
        else:
            stride = 22.0 if is_colosso else (24.0 if is_pangolim else 28.0)
            bob = 0.036 if is_colosso else 0.032
            wl("Pelvis", 0.0, 0.0, bob * s2)
            wr("Pelvis", 0.0, 4.0 * s1, -6.0 * s1)
            wr("Spine", (8.0 if is_pangolim else 5.0) + 2.5 * s2, 0.0, 6.0 * s1)
            wr("Chest", 2.0 * s2, 0.0, 6.5 * s1)
            wr("Head", -5.0, 0.0, -5.0 * s1)
            wr("Arm_L", -8.0 + (18.0 if is_colosso else 22.0) * s1, -6.0, 0.0)
            wr("Arm_R", -8.0 - 22.0 * s1, 6.0, 0.0)
            wr("Forearm_L", -16.0 - 8.0 * max(0.0, -s1), 0.0, 0.0)
            wr("Forearm_R", -16.0 - 8.0 * max(0.0, s1), 0.0, 0.0)
            wr("Leg_L", -stride * s1, 0.0, 0.0)
            wr("Leg_R", stride * s1, 0.0, 0.0)
            wr("Shin_L", 28.0 * max(0.0, s1), 0.0, 0.0)
            wr("Shin_R", 28.0 * max(0.0, -s1), 0.0, 0.0)
            wr("Foot_L", -10.0 * s1, 0.0, 0.0)
            wr("Foot_R", 10.0 * s1, 0.0, 0.0)
            for i in range(4):
                wr(f"Tail_{i + 1}", 2.0 * s2, 0.0, (9.0 + i * 3.0) * math.sin(ph - i * 0.55))
        return

    if clip_name == "Attack":
        e = _attack_env(u)
        if is_priest:
            # Serene arcane palm thrust with right hand while left steadies ward.
            wr("Spine", 6.0 * e, 0.0, -14.0 * e)
            wr("Chest", 6.0 * e, 0.0, -18.0 * e)
            wr("Head", -8.0 * e, 0.0, 12.0 * e)
            wr("Arm_R", -82.0 * e, 16.0 * max(0.0, e), 0.0)
            wr("Forearm_R", -32.0 * max(0.0, e) - 18.0, 0.0, 0.0)
            wr("Arm_L", -34.0 * max(0.0, e), -18.0 * abs(e), 0.0)
            wr("Forearm_L", -32.0 * max(0.0, e), 0.0, 0.0)
            wr("Robe_L", 8.0 * e, -8.0 * abs(e), 0.0)
            wr("Robe_R", -8.0 * e, 8.0 * abs(e), 0.0)
            for i in range(4):
                wr(f"Tail_{i + 1}", -4.0 * e, 0.0, 12.0 * e * (0.4 + 0.25 * i))
        elif is_colosso:
            # Crushing RIGHT fist heavy slam (-X) while left cannon recoils back to stabilize!
            wl("Pelvis", 0.0, -0.05 * max(0.0, e), -0.06 * max(0.0, e))
            wr("Spine", 10.0 * e, 0.0, 22.0 * e)
            wr("Chest", 10.0 * e, 0.0, 26.0 * e)
            wr("Head", -14.0 * e, 0.0, -20.0 * e)
            wr("Arm_R", -92.0 * e - 10.0 * max(0.0, -e), 22.0 * max(0.0, -e), -14.0 * max(0.0, e))
            wr("Forearm_R", -42.0 * max(0.0, e) - 20.0, 0.0, 0.0)
            wr("Arm_L", 18.0 * max(0.0, e) - 22.0, -18.0, 0.0)
            wr("Forearm_L", -20.0, 0.0, 0.0)
            wr("Leg_L", -12.0 * max(0.0, e), 0.0, 0.0)
            wr("Leg_R", 10.0 * max(0.0, e), 0.0, 0.0)
            for i in range(4):
                wr(f"Tail_{i + 1}", -8.0 * max(0.0, e), 0.0, -14.0 * e * (0.35 + 0.22 * i))
        else:
            # Heavy pangolin double-claw strike / sleek dragonkin cross-claw slash.
            wl("Pelvis", 0.0, -0.04 * max(0.0, e), -0.04 * max(0.0, e))
            wr("Spine", 9.0 * e, 0.0, (0.0 if is_pangolim else 18.0 * e))
            wr("Chest", 9.0 * e, 0.0, (0.0 if is_pangolim else 22.0 * e))
            wr("Head", -12.0 * e, 0.0, (0.0 if is_pangolim else -18.0 * e))
            wr("Arm_R", -96.0 * e, 24.0 * abs(e), -12.0 * max(0.0, e))
            wr("Forearm_R", -38.0 * max(0.0, e) - 12.0, 0.0, 0.0)
            if is_pangolim:
                wr("Arm_L", -92.0 * e, -24.0 * abs(e), 12.0 * max(0.0, e))
                wr("Forearm_L", -38.0 * max(0.0, e) - 12.0, 0.0, 0.0)
            else:
                wr("Arm_L", -52.0 * e, -22.0 * abs(e), 0.0)
                wr("Forearm_L", -32.0 * max(0.0, e), 0.0, 0.0)
            for i in range(4):
                wr(f"Tail_{i + 1}", -6.0 * e, 0.0, (12.0 if is_pangolim else -16.0) * e * (0.4 + 0.2 * i))
        return

    if clip_name == "Defend":
        b = _smoothstep(min(1.0, u / 0.25)) * (1.0 - _smoothstep(max(0.0, (u - 0.72) / 0.28)))
        wl("Pelvis", 0.0, 0.0, (-0.03 if is_priest else -0.10) * b)
        wr("Spine", (6.0 if is_priest else 16.0) * b, 0.0, 0.0)
        wr("Chest", (8.0 if is_priest else 14.0) * b, 0.0, 0.0)
        wr("Head", -10.0 * b, 0.0, 0.0)
        wr("Arm_L", -56.0 * b, 18.0 * b, 18.0 * b)
        wr("Arm_R", -56.0 * b, -18.0 * b, -18.0 * b)
        wr("Forearm_L", -56.0 * b, 0.0, 0.0)
        wr("Forearm_R", -56.0 * b, 0.0, 0.0)
        wr("Leg_L", -14.0 * b, 0.0, 0.0)
        wr("Leg_R", -14.0 * b, 0.0, 0.0)
        wr("Shin_L", 24.0 * b, 0.0, 0.0)
        wr("Shin_R", 24.0 * b, 0.0, 0.0)
        if is_priest:
            wr("Robe_L", 0.0, -8.0 * b, 0.0)
            wr("Robe_R", 0.0, 8.0 * b, 0.0)
        for i in range(4):
            wr(f"Tail_{i + 1}", 4.0 * b, 0.0, 6.0 * b)
        return

    if clip_name == "CastMagic":
        b = _bell(u, 0.50, 0.30)
        if is_priest:
            # Elevated twin-hand abyssal blessing, calm floating hover.
            wl("Pelvis", 0.0, 0.0, 0.10 * b)
            wr("Spine", -6.0 * b, 0.0, 0.0)
            wr("Chest", -8.0 * b, 0.0, 0.0)
            wr("Head", -12.0 * b, 0.0, 0.0)
            wr("Arm_L", -92.0 * b, -36.0 * b, 0.0)
            wr("Arm_R", -92.0 * b, 36.0 * b, 0.0)
            wr("Forearm_L", -34.0 * b, 0.0, 0.0)
            wr("Forearm_R", -34.0 * b, 0.0, 0.0)
            wr("Hand_L", -18.0 * b, 0.0, 0.0)
            wr("Hand_R", -18.0 * b, 0.0, 0.0)
            wr("Robe_L", 4.0 * b, -14.0 * b, 0.0)
            wr("Robe_R", 4.0 * b, 14.0 * b, 0.0)
            for i in range(4):
                wr(f"Tail_{i + 1}", -4.0 * b, 0.0, 12.0 * math.sin(u * two_pi - i * 0.6) * b)
        elif is_colosso:
            # Aim LEFT arm cannon (+X) dead forward while furnace chest flares back!
            wl("Pelvis", 0.0, 0.03 * b, -0.04 * b)
            wr("Spine", -4.0 * b, 0.0, -18.0 * b)
            wr("Chest", -6.0 * b, 0.0, -22.0 * b)
            wr("Head", 4.0 * b, 0.0, 18.0 * b)
            wr("Arm_L", -96.0 * b, -8.0 * b, 0.0)
            wr("Forearm_L", -10.0 * b, 0.0, 0.0)
            wr("Arm_R", -32.0 * b, 24.0 * b, 0.0)
            wr("Forearm_R", -36.0 * b, 0.0, 0.0)
            for i in range(4):
                wr(f"Tail_{i + 1}", 4.0 * b, 0.0, 10.0 * b * (0.4 + 0.15 * i))
        else:
            # Chest-core arcane flare roar with arms swept wide.
            wl("Pelvis", 0.0, 0.0, 0.04 * b)
            wr("Spine", -12.0 * b, 0.0, 0.0)
            wr("Chest", -14.0 * b, 0.0, 0.0)
            wr("Head", -18.0 * b, 0.0, 0.0)
            wr("Arm_L", -44.0 * b, -42.0 * b, 0.0)
            wr("Arm_R", -44.0 * b, 42.0 * b, 0.0)
            wr("Forearm_L", -26.0 * b, 0.0, 0.0)
            wr("Forearm_R", -26.0 * b, 0.0, 0.0)
            for i in range(4):
                wr(f"Tail_{i + 1}", -6.0 * b, 0.0, 14.0 * math.sin(u * two_pi - i * 0.6) * b)
        return

    if clip_name == "Skill":
        charge = _bell(u, 0.28, 0.18)
        release = _bell(u, 0.64, 0.22)
        if is_priest:
            wl("Pelvis", 0.0, 0.0, 0.14 * charge + 0.08 * release)
            wr("Spine", -10.0 * charge + 8.0 * release, 0.0, 12.0 * math.sin(u * two_pi))
            wr("Chest", -12.0 * charge + 10.0 * release, 0.0, 16.0 * math.sin(u * two_pi))
            wr("Head", -14.0 * charge + 6.0 * release, 0.0, 0.0)
            wr("Arm_L", -88.0 * charge - 54.0 * release, -38.0 * (charge + release * 0.5), 0.0)
            wr("Arm_R", -88.0 * charge - 54.0 * release, 38.0 * (charge + release * 0.5), 0.0)
            wr("Robe_L", 0.0, -18.0 * (charge + release), 0.0)
            wr("Robe_R", 0.0, 18.0 * (charge + release), 0.0)
            for i in range(4):
                wr(f"Tail_{i + 1}", -6.0 * release, 0.0, 16.0 * math.sin(u * two_pi - i * 0.7))
        elif is_colosso:
            # Left cannon sweep + right crushing fist ground-pound!
            wl("Pelvis", 0.0, -0.04 * release, 0.04 * charge - 0.09 * release)
            wr("Spine", -10.0 * charge + 20.0 * release, 0.0, -24.0 * charge + 26.0 * release)
            wr("Chest", -10.0 * charge + 16.0 * release, 0.0, -28.0 * charge + 28.0 * release)
            wr("Arm_L", -84.0 * charge - 42.0 * release, -22.0 * charge, 0.0)
            wr("Arm_R", -28.0 * charge - 82.0 * release, 24.0 * charge, 0.0)
            wr("Forearm_R", -30.0 * release, 0.0, 0.0)
            for i in range(4):
                wr(f"Tail_{i + 1}", -8.0 * release, 0.0, 18.0 * math.sin(u * two_pi - i * 0.5))
        else:
            wl("Pelvis", 0.0, -0.04 * release, 0.08 * charge - 0.06 * release)
            wr("Spine", -12.0 * charge + 22.0 * release, 0.0, 20.0 * math.sin(u * two_pi))
            wr("Chest", -12.0 * charge + 18.0 * release, 0.0, 22.0 * math.sin(u * two_pi))
            wr("Arm_L", -78.0 * charge - 62.0 * release, -36.0 * charge, 0.0)
            wr("Arm_R", -78.0 * charge - 62.0 * release, 36.0 * charge, 0.0)
            wr("Forearm_L", -30.0 * release, 0.0, 0.0)
            wr("Forearm_R", -30.0 * release, 0.0, 0.0)
            for i in range(4):
                wr(f"Tail_{i + 1}", -10.0 * release, 0.0, 20.0 * math.sin(u * two_pi - i * 0.55))
        return

    if clip_name == "Death":
        fall = _smoothstep(min(1.0, max(0.0, (u - 0.12) / 0.72)))
        wobble = math.sin(min(1.0, u / 0.35) * math.pi) * (1.0 - fall)
        wl("Pelvis", 0.0, 0.16 * fall, -0.58 * fall)
        wr("Pelvis", 76.0 * fall + 8.0 * wobble, 0.0, 10.0 * fall)
        wr("Spine", 18.0 * fall - 12.0 * wobble, 0.0, 0.0)
        wr("Chest", 14.0 * fall, 0.0, 0.0)
        wr("Head", 22.0 * fall, 16.0 * fall, 0.0)
        wr("Arm_L", -28.0 * fall, -38.0 * fall, 0.0)
        wr("Arm_R", -20.0 * fall, 32.0 * fall, 0.0)
        wr("Leg_L", -24.0 * fall, 0.0, 0.0)
        wr("Leg_R", -16.0 * fall, 0.0, 0.0)
        wr("Shin_L", 28.0 * fall, 0.0, 0.0)
        wr("Shin_R", 18.0 * fall, 0.0, 0.0)
        for i in range(4):
            wr(f"Tail_{i + 1}", -14.0 * fall, 0.0, 10.0 * fall * (1.0 if i % 2 == 0 else -1.0))
        if is_priest:
            wr("Robe_L", 0.0, -14.0 * fall, 0.0)
            wr("Robe_R", 0.0, 14.0 * fall, 0.0)


def author_all_clips(arm_obj, boss_id: str) -> Dict[str, float]:
    bpy.context.scene.render.fps = FPS
    arm_obj.animation_data_create()
    while arm_obj.animation_data.nla_tracks:
        arm_obj.animation_data.nla_tracks.remove(arm_obj.animation_data.nla_tracks[0])

    pb_map = {pb.name: pb for pb in arm_obj.pose.bones}
    src_seams: Dict[str, float] = {}

    for clip_name, f0, f1, is_loop in CLIPS:
        act = bpy.data.actions.new(name=clip_name)
        act.use_fake_user = True
        arm_obj.animation_data.action = act
        arm_obj.animation_data.use_nla = False

        span = max(1, f1 - f0)
        m_first = None
        for f in range(f0, f1 + 1):
            u = float(f - f0) / float(span)
            if is_loop and f == f1:
                u = 0.0
            bpy.context.scene.frame_set(f)
            apply_boss_pose(boss_id, clip_name, u, pb_map)
            bpy.context.view_layer.update()
            for pb in pb_map.values():
                pb.keyframe_insert(data_path="location", frame=f)
                pb.keyframe_insert(data_path="rotation_euler", frame=f)
                pb.keyframe_insert(data_path="scale", frame=f)
            if is_loop and f == f0:
                m_first = {n: np.array(pb.matrix) for n, pb in pb_map.items()}
            if is_loop and f == f1 and m_first is not None:
                md = max(float(np.abs(np.array(pb.matrix) - m_first[n]).max()) for n, pb in pb_map.items())
                src_seams[clip_name] = round(md, 7)
                assert md <= 1e-5, f"{boss_id}/{clip_name}: source loop seam {md} > 1e-5!"

        for fc in act.fcurves:
            for kp in fc.keyframe_points:
                kp.interpolation = "LINEAR"

        # Double-check evaluated seam after setting linear interpolation
        if is_loop:
            bpy.context.scene.frame_set(f0)
            bpy.context.view_layer.update()
            m0 = {n: np.array(pb.matrix) for n, pb in pb_map.items()}
            bpy.context.scene.frame_set(f1)
            bpy.context.view_layer.update()
            md = max(float(np.abs(np.array(pb.matrix) - m0[n]).max()) for n, pb in pb_map.items())
            src_seams[clip_name] = round(md, 7)
            assert md <= 1e-5, f"{boss_id}/{clip_name}: evaluated source seam {md} > 1e-5!"

        track = arm_obj.animation_data.nla_tracks.new()
        track.name = clip_name
        strip = track.strips.new(clip_name, f0, act)
        strip.name = clip_name
        strip.frame_start = float(f0)
        strip.frame_end = float(f1)
        strip.action_frame_start = float(f0)
        strip.action_frame_end = float(f1)
        track.mute = False

    arm_obj.animation_data.action = None
    arm_obj.animation_data.use_nla = True
    _reset_pose(pb_map)
    return src_seams


# ---------------------------------------------------------------------------
# Export FBX & Hard-Gate Round-Trip Verification
# ---------------------------------------------------------------------------


def export_fbx(arm_obj, mesh_obj, fbx_path: str) -> None:
    os.makedirs(os.path.dirname(fbx_path), exist_ok=True)
    wfdc.sanitize_image_paths_relative()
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


def verify_fbx_roundtrip(fbx_path: str, boss_id: str, expected_bones: int) -> Dict[str, object]:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    gc.collect()
    bpy.ops.import_scene.fbx(filepath=fbx_path, use_anim=True)

    arms = [o for o in bpy.data.objects if o.type == "ARMATURE"]
    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    assert len(arms) == 1, f"{boss_id}: expected 1 armature, got {len(arms)}"
    assert len(meshes) == 1, f"{boss_id}: expected 1 mesh, got {len(meshes)}"
    arm, me_obj = arms[0], meshes[0]

    assert len(arm.data.bones) == expected_bones, f"{boss_id}: expected {expected_bones} bones, got {len(arm.data.bones)}"
    assert "Root" in arm.data.bones, f"{boss_id}: missing Root bone!"

    n_tris = sum(max(1, len(p.vertices) - 2) for p in me_obj.data.polygons)
    assert TRIS_MIN <= n_tris <= TRIS_MAX, f"{boss_id}: tris {n_tris} out of [{TRIS_MIN},{TRIS_MAX}]!"

    co = np.empty(len(me_obj.data.vertices) * 3, dtype=np.float32)
    me_obj.data.vertices.foreach_get("co", co)
    nans = int(np.isnan(co).sum() + np.isinf(co).sum())
    assert nans == 0, f"{boss_id}: FBX contains {nans} NaNs/Infs!"

    bm = bmesh.new()
    bm.from_mesh(me_obj.data)
    e_cnt = len(bm.edges)
    bnd = sum(1 for e in bm.edges if len(e.link_faces) == 1)
    bnd_pct = round(100.0 * bnd / max(1, e_cnt), 3)
    loose_v = sum(1 for v in bm.verts if len(v.link_faces) == 0)
    bm.free()
    assert loose_v == 0, f"{boss_id}: {loose_v} loose vertices!"

    n_unweighted = sum(1 for v in me_obj.data.vertices if len(v.groups) == 0)
    max_weights = max((len(v.groups) for v in me_obj.data.vertices), default=0)
    assert n_unweighted == 0, f"{boss_id}: {n_unweighted} unweighted vertices!"
    assert max_weights <= 4, f"{boss_id}: max_weights {max_weights} > 4!"

    # Height & grounded check in REST pose (ignore frame-1 animated crouch offset)
    arm.data.pose_position = "REST"
    bpy.context.view_layer.update()
    mw = np.array(me_obj.matrix_world, dtype=np.float32)
    co_w = (mw[:3, :3] @ co.reshape(-1, 3).T).T + mw[:3, 3]
    z_min = float(co_w[:, 2].min())
    z_max = float(co_w[:, 2].max())
    rt_height = z_max - z_min
    arm.data.pose_position = "POSE"
    bpy.context.view_layer.update()
    assert abs(rt_height - TARGET_HEIGHT) <= 0.03, f"{boss_id}: rt_height {rt_height:.4f} != {TARGET_HEIGHT}"
    assert abs(z_min) <= 0.02, f"{boss_id}: feet z_min={z_min:.4f} not grounded!"

    size_bytes = os.path.getsize(fbx_path)
    assert MIN_FBX_BYTES < size_bytes < MAX_FBX_BYTES, f"{boss_id}: fbx bytes {size_bytes} out of range!"

    # Check all 8 bare actions exist
    take_map: Dict[str, str] = {}
    for act in bpy.data.actions:
        tail = act.name.split("|")[-1]
        for cn, _ff, _lf, _lp in CLIPS:
            if tail == cn or tail.startswith(cn + "."):
                take_map[cn] = act.name
                break
    missing = [c[0] for c in CLIPS if c[0] not in take_map]
    assert not missing, f"{boss_id}: missing FBX actions {missing}; got {[a.name for a in bpy.data.actions]}"

    rt_seams: Dict[str, float] = {}
    rt_motion: Dict[str, float] = {}
    arm.animation_data_create()
    arm.animation_data.use_nla = False
    pb_map = {pb.name: pb for pb in arm.pose.bones}
    for cn, _ff, _lf, is_loop in CLIPS:
        act = bpy.data.actions[take_map[cn]]
        f0, f1 = int(round(act.frame_range[0])), int(round(act.frame_range[1]))
        arm.animation_data.action = act
        bpy.context.scene.frame_set(f0)
        bpy.context.view_layer.update()
        m0 = {n: np.array(pb.matrix) for n, pb in pb_map.items()}
        max_motion = 0.0
        for frac in (0.25, 0.50, 0.72, 0.90):
            fs = int(round(f0 + (f1 - f0) * frac))
            bpy.context.scene.frame_set(fs)
            bpy.context.view_layer.update()
            dm = max(float(np.abs(np.array(pb.matrix) - m0[n]).max()) for n, pb in pb_map.items())
            if dm > max_motion:
                max_motion = dm
        rt_motion[cn] = round(max_motion, 4)
        min_req = 0.04 if cn == "Idle" else 0.18
        assert max_motion >= min_req, f"{boss_id}/{cn}: frozen clip motion={max_motion:.4f} < {min_req}!"
        if not is_loop:
            continue
        bpy.context.scene.frame_set(f1)
        bpy.context.view_layer.update()
        md = max(float(np.abs(np.array(pb.matrix) - m0[n]).max()) for n, pb in pb_map.items())
        rt_seams[cn] = round(md, 6)
        assert md <= 0.001, f"{boss_id}/{cn}: round-trip seam {md:.6f} > 0.001!"

    # Walk Root XY drift check
    walk_act = bpy.data.actions[take_map["Walk"]]
    arm.animation_data.action = walk_act
    f0, f1 = int(round(walk_act.frame_range[0])), int(round(walk_act.frame_range[1]))
    root_pb = pb_map["Root"]
    max_root_xy = 0.0
    for f in range(f0, f1 + 1):
        bpy.context.scene.frame_set(f)
        bpy.context.view_layer.update()
        hd = root_pb.head
        max_root_xy = max(max_root_xy, math.hypot(hd.x, hd.y))
    assert max_root_xy <= 1e-4, f"{boss_id}/Walk: Root XY drift {max_root_xy:.6f} > 1e-4!"

    return {
        "bones": len(arm.data.bones),
        "tris": n_tris,
        "verts": len(me_obj.data.vertices),
        "bnd_pct": bnd_pct,
        "nans": nans,
        "loose_verts": loose_v,
        "unweighted": n_unweighted,
        "max_weights": max_weights,
        "rt_height": round(float(rt_height), 4),
        "rt_zmin": round(float(z_min), 4),
        "walk_root_xy_drift": round(float(max_root_xy), 6),
        "fbx_bytes": size_bytes,
        "rt_seams": rt_seams,
        "rt_motion": rt_motion,
        "take_map": take_map,
    }


# ---------------------------------------------------------------------------
# Cycles CPU Portrait & QA Tile Rendering
# ---------------------------------------------------------------------------


def _setup_cycles_scene(res: int, samples: int, transparent: bool) -> Tuple[object, object]:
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
    scene.view_settings.look = "None"
    scene.view_settings.exposure = 0.0

    world = bpy.data.worlds.new("StudioWorld")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs[0].default_value = (0.045, 0.055, 0.082, 1.0)
        bg.inputs[1].default_value = 1.0

    # Remove stale lights/cameras
    for o in list(bpy.data.objects):
        if o.type in ("LIGHT", "CAMERA"):
            bpy.data.objects.remove(o, do_unlink=True)

    def add_area(name: str, loc, tgt, energy: float, color, size: float = 2.4):
        ld = bpy.data.lights.new(name, type="AREA")
        ld.energy = energy
        ld.color = color
        ld.size = size
        lo = bpy.data.objects.new(name, ld)
        lo.location = Vector(loc)
        lo.rotation_euler = (Vector(tgt) - Vector(loc)).normalized().to_track_quat("-Z", "Y").to_euler()
        bpy.context.collection.objects.link(lo)

    add_area("Key", (2.6, -2.9, 2.8), (0.0, 0.0, 1.1), 180.0, (1.00, 0.96, 0.90), 2.2)
    add_area("Fill", (-2.6, -2.2, 1.8), (0.0, 0.0, 0.9), 100.0, (0.76, 0.87, 1.00), 2.6)
    add_area("Rim", (0.2, 2.7, 2.5), (0.0, 0.0, 1.15), 170.0, (0.94, 0.90, 1.00), 2.2)

    cam_d = bpy.data.cameras.new("Cam")
    cam_d.lens = 45.0
    cam = bpy.data.objects.new("Cam", cam_d)
    bpy.context.collection.objects.link(cam)
    scene.camera = cam
    return scene, cam


def _draw_skeleton_overlay(img_path: str, arm_obj, cam, res: int) -> None:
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
        draw.line([(x0, y0), (x1, y1)], fill=(65, 240, 255, 225), width=2)
        draw.ellipse([x0 - 3, y0 - 3, x0 + 3, y0 + 3], fill=(255, 210, 80, 255), outline=(12, 16, 26, 255))
        draw.ellipse([x1 - 2, y1 - 2, x1 + 2, y1 + 2], fill=(255, 110, 140, 230))
    Image.alpha_composite(im, ov).convert("RGB").save(img_path)


def render_portrait_and_qa_tiles(
    cfg: Dict[str, object], arm_obj, mesh_obj, reuse_portrait: bool = False
) -> Tuple[str, Dict[str, str]]:
    os.makedirs(PORTRAITS_DIR, exist_ok=True)
    os.makedirs(WORK_DIR, exist_ok=True)
    boss_id = str(cfg["boss_id"])
    pb_map = {pb.name: pb for pb in arm_obj.pose.bones}
    arm_obj.animation_data.use_nla = False
    arm_obj.animation_data.action = None
    _reset_pose(pb_map)
    bpy.context.scene.frame_set(0)
    bpy.context.view_layer.update()

    final_portrait = os.path.join(PORTRAITS_DIR, f"portrait_{boss_id}.png")
    if reuse_portrait and os.path.isfile(final_portrait):
        pass
    else:
        # 1. Transparent Portrait (Cycles CPU 512 -> 256 RGBA, samples=18, no denoise)
        scene, cam = _setup_cycles_scene(PORTRAIT_RENDER_SIZE, samples=18, transparent=True)
        cam.data.lens = float(cfg["portrait_lens"])
        cam.location = Vector(cfg["portrait_loc"])
        tgt = Vector(cfg["portrait_tgt"])
        cam.rotation_euler = (tgt - cam.location).normalized().to_track_quat("-Z", "Y").to_euler()

        raw_portrait = os.path.join(WORK_DIR, f"{boss_id}_portrait_512.png")
        scene.render.filepath = raw_portrait
        bpy.ops.render.render(write_still=True)

        with Image.open(raw_portrait) as p512:
            p256 = p512.convert("RGBA").resize((PORTRAIT_FINAL_SIZE, PORTRAIT_FINAL_SIZE), Image.Resampling.LANCZOS)
            p256.save(final_portrait, format="PNG", optimize=True)

    # 2. QA Tiles: Front, Side (with rig overlay), Attack/Cast pose
    scene, cam = _setup_cycles_scene(QA_TILE_SIZE, samples=10, transparent=False)
    cam.data.lens = 42.0

    def _frame_bounds():
        deps = bpy.context.evaluated_depsgraph_get()
        ev = mesh_obj.evaluated_get(deps)
        bb = [ev.matrix_world @ Vector(c) for c in ev.bound_box]
        mn = Vector((min(v.x for v in bb), min(v.y for v in bb), min(v.z for v in bb)))
        mx = Vector((max(v.x for v in bb), max(v.y for v in bb), max(v.z for v in bb)))
        ctr = (mn + mx) * 0.5
        rad = max(mx.x - mn.x, mx.y - mn.y, mx.z - mn.z) * 0.5
        return ctr, max(2.2, rad * 3.30)

    tiles: Dict[str, str] = {}

    # Front (-Y view)
    ctr, dist = _frame_bounds()
    cam.location = ctr + Vector((0.0, -dist, 0.14 * dist))
    cam.rotation_euler = (ctr - cam.location).normalized().to_track_quat("-Z", "Y").to_euler()
    t_front = os.path.join(WORK_DIR, f"{boss_id}_front.png")
    scene.render.filepath = t_front
    bpy.ops.render.render(write_still=True)
    tiles["front"] = t_front

    # Side (+X view) + rig X-ray overlay
    cam.location = ctr + Vector((dist, -0.05 * dist, 0.08 * dist))
    cam.rotation_euler = (ctr - cam.location).normalized().to_track_quat("-Z", "Y").to_euler()
    t_side = os.path.join(WORK_DIR, f"{boss_id}_side.png")
    scene.render.filepath = t_side
    bpy.ops.render.render(write_still=True)
    _draw_skeleton_overlay(t_side, arm_obj, cam, res=QA_TILE_SIZE)
    tiles["side"] = t_side

    # Action pose (Attack or CastMagic)
    pose_clip, pose_frame = cfg["qa_pose"]
    arm_obj.animation_data.action = bpy.data.actions[pose_clip]
    bpy.context.scene.frame_set(pose_frame)
    bpy.context.view_layer.update()
    ctr_p, dist_p = _frame_bounds()
    cam.location = ctr_p + Vector((dist_p * 0.62, -dist_p * 0.78, dist_p * 0.24))
    cam.rotation_euler = (ctr_p - cam.location).normalized().to_track_quat("-Z", "Y").to_euler()
    t_pose = os.path.join(WORK_DIR, f"{boss_id}_pose.png")
    scene.render.filepath = t_pose
    bpy.ops.render.render(write_still=True)
    tiles["pose"] = t_pose

    arm_obj.animation_data.action = None
    arm_obj.animation_data.use_nla = True
    _reset_pose(pb_map)
    return final_portrait, tiles


def assemble_qa_sheet(rows: List[Dict[str, object]]) -> None:
    tw = QA_TILE_SIZE
    pad_l = 270
    pad_t = 52
    cols = ["Front (-Y)", "Side (+X) + Rig", "Action Pose", "Portrait (RGBA)"]
    W = pad_l + len(cols) * tw
    H = pad_t + len(rows) * tw
    sheet = Image.new("RGB", (W, H), (14, 18, 28))
    draw = ImageDraw.Draw(sheet)

    try:
        font_hdr = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 17)
        font_lbl = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 13)
        font_sub = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf", 12)
    except Exception:
        font_hdr = font_lbl = font_sub = ImageFont.load_default()

    for ci, title in enumerate(cols):
        draw.text((pad_l + ci * tw + tw // 2, 26), title, fill=(140, 225, 255), font=font_hdr, anchor="mm")

    for ri, r in enumerate(rows):
        y0 = pad_t + ri * tw
        st = r["stats"]
        em = r["em_stats"]
        draw.rectangle([0, y0, pad_l - 2, y0 + tw - 2], fill=(20, 26, 40))
        draw.text((12, y0 + 26), r["boss_id"], fill=(245, 248, 255), font=font_lbl)
        draw.text((12, y0 + 50), r["label"], fill=(255, 210, 120), font=font_sub)
        draw.text((12, y0 + 80), f"Bones: {st['bones']}   Tris: {st['tris']}", fill=(165, 225, 255), font=font_sub)
        draw.text((12, y0 + 102), f"Verts: {st['verts']}  Loose: {st['loose_verts']}", fill=(165, 255, 195), font=font_sub)
        draw.text((12, y0 + 124), f"FBX: {st['fbx_bytes'] / 1e6:.2f} MB  Bnd: {st['bnd_pct']:.2f}%", fill=(165, 255, 195), font=font_sub)
        draw.text((12, y0 + 146), f"H: {st['rt_height']:.3f}m  z0: {st['rt_zmin']:.3f}m", fill=(165, 255, 195), font=font_sub)
        draw.text((12, y0 + 168), f"Src seam: {max(r['src_seams'].values()):.6f}", fill=(165, 255, 195), font=font_sub)
        draw.text((12, y0 + 190), f"RT seam:  {max(st['rt_seams'].values()):.6f}", fill=(165, 255, 195), font=font_sub)
        draw.text((12, y0 + 212), f"Walk RootXY: {st['walk_root_xy_drift']:.6f}", fill=(165, 255, 195), font=font_sub)
        draw.text((12, y0 + 234), f"Em({r['em_mode']}): >10={em['pct_gt10']:.2f}%", fill=(255, 195, 130), font=font_sub)
        draw.text((12, y0 + 256), f"MaxW: {st['max_weights']}  Unw: {st['unweighted']}  NaN: {st['nans']}", fill=(165, 255, 195), font=font_sub)

        for ci, key in enumerate(["front", "side", "pose"]):
            im = Image.open(r["tiles"][key]).convert("RGB")
            sheet.paste(im, (pad_l + ci * tw, y0))
            draw.rectangle([pad_l + ci * tw, y0, pad_l + (ci + 1) * tw - 1, y0 + tw - 1], outline=(42, 56, 78))

        # Portrait composited onto dark obsidian backdrop
        bg = Image.new("RGBA", (tw, tw), (20, 24, 38, 255))
        port = Image.open(r["portrait"]).convert("RGBA").resize((tw, tw), Image.Resampling.LANCZOS)
        comp = Image.alpha_composite(bg, port).convert("RGB")
        px = pad_l + 3 * tw
        sheet.paste(comp, (px, y0))
        draw.rectangle([px, y0, px + tw - 1, y0 + tw - 1], outline=(42, 56, 78))

        # Small label inside action pose tile
        pose_lbl = f"{r['qa_pose'][0]} f{r['qa_pose'][1]}"
        draw.text((pad_l + 2 * tw + 8, y0 + 8), pose_lbl, fill=(255, 235, 150), font=font_sub)

    sheet.save(QA_OUT, format="PNG")
    print(f"[QA] Saved {QA_OUT} ({W}x{H})", flush=True)


# ---------------------------------------------------------------------------
# Per-Boss Pipeline & Main
# ---------------------------------------------------------------------------


def build_one_boss(
    cfg: Dict[str, object], used_guids: Set[str], reuse_tex_portrait: bool = False
) -> Dict[str, object]:
    boss_id = str(cfg["boss_id"])
    src_glb = os.path.join(EXTRACT_ROOT, str(cfg["src_dir"]), "base_basic_pbr.glb")
    assert os.path.isfile(src_glb), f"Missing source GLB: {src_glb}"
    print(f"\n=== BUILD {boss_id} ({src_glb}) ===", flush=True)

    bpy.ops.wm.read_factory_settings(use_empty=True)
    gc.collect()
    bpy.ops.import_scene.gltf(filepath=src_glb)
    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    assert len(meshes) == 1, f"{boss_id}: expected 1 mesh in GLB, got {len(meshes)}"
    mesh_obj = meshes[0]
    mesh_obj.name = boss_id
    mesh_obj.data.name = boss_id

    # Bake object transform cleanly so mesh_obj.matrix_world is identity before rasterize/weld.
    bpy.ops.object.select_all(action="DESELECT")
    mesh_obj.select_set(True)
    bpy.context.view_layer.objects.active = mesh_obj
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

    # 1. Extract all 4 PBR textures BEFORE weld/strip at 1024x1024 RGB (alpha=False).
    existing_tex = {
        k: os.path.join(TEXTURES_DIR, f"tex_{boss_id}_{k}.png")
        for k in ("albedo", "normal", "roughness", "emissive")
    }
    if reuse_tex_portrait and all(os.path.isfile(p) for p in existing_tex.values()):
        tex_paths = existing_tex
        with Image.open(existing_tex["emissive"]) as em_im:
            em_arr = np.asarray(em_im.convert("RGB"), dtype=np.uint8)
            em_max = em_arr.max(axis=2)
            em_stats = {
                "max_val": float(em_arr.max()),
                "pct_gt10": round(float((em_max > 10).mean() * 100.0), 3),
                "pct_gt100": round(float((em_max > 100).mean() * 100.0), 3),
            }
        print(f"  [TEX] Reused 4x1024 RGB maps; emissive={em_stats}", flush=True)
    else:
        tex_paths, em_stats = extract_pbr_maps_pre_weld(mesh_obj, cfg)
        print(f"  [TEX] Extracted 4x1024 RGB maps; emissive={em_stats}", flush=True)

    # 2. Weld-first decimate clean -> target 18,000 tris (delimit UV/MATERIAL/SHARP).
    res = wfdc.weld_first_decimate_clean(
        mesh_obj,
        merge_dist=0.0001,
        target_tris=TARGET_TRIS,
        delimit={"UV", "MATERIAL", "SHARP"},
        recalc_normals=True,
        smooth_angle_deg=None,
    )
    # Keep smooth faces across armored sculpt so baked normal map shades seamlessly.
    for poly in mesh_obj.data.polygons:
        poly.use_smooth = True
    mesh_obj.data.update()
    print(
        f"  [MESH] before={res['before']['tris']}t -> welded={res['after_weld']['tris']}t "
        f"-> final={res['after']['tris']}t verts={res['after']['verts']} loose={res['after']['loose_verts']}",
        flush=True,
    )

    # 3. Ground feet at Z=0, exact height=1.90m, center pelvis/feet over (0, 0).
    coords = np.empty(len(mesh_obj.data.vertices) * 3, dtype=np.float32)
    mesh_obj.data.vertices.foreach_get("co", coords)
    coords = coords.reshape(-1, 3)
    z0, z1 = float(coords[:, 2].min()), float(coords[:, 2].max())
    scale_f = TARGET_HEIGHT / max(1e-6, z1 - z0)
    coords[:, 0] *= scale_f
    coords[:, 1] *= scale_f
    coords[:, 2] = (coords[:, 2] - z0) * scale_f
    sx, sy = cfg["shift_xy"]
    coords[:, 0] += float(sx)
    coords[:, 1] += float(sy)
    mesh_obj.data.vertices.foreach_set("co", coords.ravel())
    mesh_obj.data.update()

    # 4. Assign clean PBR material pointing to basenames only.
    assign_clean_material(mesh_obj, boss_id, tex_paths, float(cfg["em_strength"]))

    # 5. Build armature & zone-aware anatomical skinning.
    spec = get_skeleton_spec(boss_id)
    arm_obj = build_armature(boss_id, spec, int(cfg["expected_bones"]))
    n_v, n_fallback = skin_mesh_anatomical(mesh_obj, arm_obj, spec, boss_id, float(cfg["sharpness"]))
    print(f"  [RIG] bones={len(spec)} verts={n_v} fallback={n_fallback}", flush=True)

    # 6. Author 8 bare clips @ 30 FPS with hard source seam asserts.
    src_seams = author_all_clips(arm_obj, boss_id)
    print(f"  [ANIM] src_seams={src_seams}", flush=True)

    # 7. Render Cycles CPU transparent portrait (512->256) + QA tiles (front, side+rig, action pose).
    portrait_path, tiles = render_portrait_and_qa_tiles(
        cfg, arm_obj, mesh_obj, reuse_portrait=reuse_tex_portrait
    )
    print(f"  [PORTRAIT] ready {portrait_path}", flush=True)

    # 8. Export FBX (USF=100 via FBX_SCALE_ALL, path_mode='STRIP', embed_textures=False).
    fbx_path = os.path.join(MODELS_DIR, f"{boss_id}.fbx")
    export_fbx(arm_obj, mesh_obj, fbx_path)

    # 9. Hard-gate round-trip verification (imports FBX in clean empty scene).
    stats = verify_fbx_roundtrip(fbx_path, boss_id, int(cfg["expected_bones"]))
    print(
        f"  [VERIFY] OK bones={stats['bones']} tris={stats['tris']} bytes={stats['fbx_bytes']} "
        f"h={stats['rt_height']} z0={stats['rt_zmin']} rt_seams={stats['rt_seams']} "
        f"rootXY={stats['walk_root_xy_drift']} unw={stats['unweighted']} maxW={stats['max_weights']} "
        f"loose={stats['loose_verts']} nan={stats['nans']} motion={stats['rt_motion']}",
        flush=True,
    )

    # 10. Write exact cloned .meta files with fresh unique lowercase 32-hex GUIDs.
    write_fbx_meta(fbx_path, boss_id, stats["take_map"], used_guids)
    for kind, tp in tex_paths.items():
        write_tex_meta(tp, boss_id, kind, used_guids)
    write_portrait_meta(portrait_path, boss_id, used_guids)

    return {
        "boss_id": boss_id,
        "label": cfg["label"],
        "em_mode": cfg["em_mode"],
        "em_stats": em_stats,
        "qa_pose": cfg["qa_pose"],
        "src_seams": src_seams,
        "stats": {k: v for k, v in stats.items() if k != "take_map"},
        "portrait": portrait_path,
        "tiles": tiles,
    }


def main() -> int:
    argv = sys.argv
    if "--" in argv:
        argv = argv[argv.index("--") + 1:]
    else:
        argv = []
    parser = argparse.ArgumentParser()
    parser.add_argument("--only", default="", help="Optional single boss_id to rebuild")
    parser.add_argument(
        "--reuse-tex-and-portrait",
        action="store_true",
        help="Reuse existing 4x1024 RGB textures and 256px RGBA portraits when rebuilding rigs/anims",
    )
    args = parser.parse_args(argv)

    os.makedirs(WORK_DIR, exist_ok=True)
    targets = [b for b in BOSSES if not args.only or b["boss_id"] == args.only]
    assert targets, f"No matching boss for --only={args.only}"

    owned_metas: List[str] = []
    for b in targets:
        bid = str(b["boss_id"])
        owned_metas.append(os.path.join(MODELS_DIR, f"{bid}.fbx.meta"))
        owned_metas.append(os.path.join(PORTRAITS_DIR, f"portrait_{bid}.png.meta"))
        for k in ("albedo", "normal", "roughness", "emissive"):
            owned_metas.append(os.path.join(TEXTURES_DIR, f"tex_{bid}_{k}.png.meta"))

    used_guids = collect_existing_guids(owned_metas)
    rows: List[Dict[str, object]] = []
    for b in targets:
        rows.append(build_one_boss(b, used_guids, reuse_tex_portrait=args.reuse_tex_and_portrait))

    if len(rows) == len(BOSSES):
        assemble_qa_sheet(rows)

    summary_path = os.path.join(WORK_DIR, "summary.json")
    with open(summary_path, "w", encoding="utf-8", newline="\n") as f:
        json.dump(rows, f, indent=2)
    print(f"\n[DONE] Built {len(rows)} bosses. Summary: {summary_path}", flush=True)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
