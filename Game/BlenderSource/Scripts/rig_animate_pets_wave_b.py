#!/usr/bin/env python3
"""
Rig, animate, verify, and export Planet Discover Pets Wave B (31 pets):
  - 24 Quadrupeds (incl. 3-headed Hydra, Turtles, Bunny, Lizards, Canopy Stag, Sphinx, Leviathan)
  - 6 Serpent / Nautilus / Relic / Chalice / Twins / Blooming Lotus
  - 1 NEW 65th pet from /tmp/pet_17_full/base_basic_pbr.glb: pet_t6_kirin_aureo
    (white-gold winged celestial dragon-stag with golden antlers and sapphire chest gem)

Outputs:
  - Game/Assets/Resources/Models/Pets/<id>.fbx & .fbx.meta (preserves 30 existing GUIDs!)
  - Game/Assets/Resources/Textures/Pets/PBR/pet_t6_kirin_aureo_{albedo,normal,metallic,emissive}.png (+.meta)
  - Game/Assets/Resources/Textures/UI/Items/pet_t6_kirin_aureo.png (+.meta)
  - /tmp/pets_wave_b_qa.png (QA sheet, NOT committed to repo)

Usage:
  env -u PYENV_VERSION -u PYENV_ROOT -u PYENV_DIR -u PYENV_SHELL \
    PATH="/usr/local/sbin:/usr/local/bin:/usr/sbin:/usr/bin:/sbin:/bin" \
    PYTHONDONTWRITEBYTECODE=1 /usr/bin/blender --background --python-exit-code 1 \
    --python Game/BlenderSource/Scripts/rig_animate_pets_wave_b.py
"""
from __future__ import annotations

import sys

if "/usr/lib/python3/dist-packages" not in sys.path:
    sys.path.append("/usr/lib/python3/dist-packages")

import argparse
import gc
import hashlib
import io
import json
import math
import os
import re
import struct
from typing import Dict, List, Optional, Sequence, Set, Tuple

import bmesh
import bpy
import numpy as np
from mathutils import Euler, Matrix, Vector
from PIL import Image, ImageDraw, ImageFont

# ---------------------------------------------------------------------------
# Paths & Constants
# ---------------------------------------------------------------------------

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
REPO_ROOT = os.path.abspath(os.path.join(SCRIPT_DIR, "..", "..", ".."))
WELD_SCRIPTS_DIR = os.path.join(REPO_ROOT, "BlenderSource", "Scripts")
if WELD_SCRIPTS_DIR not in sys.path:
    sys.path.insert(0, WELD_SCRIPTS_DIR)

import weld_first_decimate_clean as wfdc  # noqa: E402

MODELS_DIR = os.path.join(REPO_ROOT, "Game", "Assets", "Resources", "Models", "Pets")
PBR_DIR = os.path.join(REPO_ROOT, "Game", "Assets", "Resources", "Textures", "Pets", "PBR")
ICONS_DIR = os.path.join(REPO_ROOT, "Game", "Assets", "Resources", "Textures", "UI", "Items")

KIRIN_GLB = "/tmp/pet_17_full/base_basic_pbr.glb"
KIRIN_EMISSIVE = "/tmp/pet_17_full/texture_emissive.png"
QA_OUT = "/tmp/pets_wave_b_qa.png"

REF_FBX_META = os.path.join(MODELS_DIR, "pet_partoralemao.fbx.meta")
REF_PBR_METAS = {
    "albedo": os.path.join(PBR_DIR, "pet_t1_besouro_bit_albedo.png.meta"),
    "normal": os.path.join(PBR_DIR, "pet_t1_besouro_bit_normal.png.meta"),
    "metallic": os.path.join(PBR_DIR, "pet_t1_besouro_bit_metallic.png.meta"),
    "emissive": os.path.join(PBR_DIR, "pet_t1_besouro_bit_emissive.png.meta"),
}
REF_ICON_META = os.path.join(ICONS_DIR, "pet_t6_egide_arquiteto.png.meta")

FPS = 30
MAX_FBX_BYTES = 2_400_000
PBR_TEX_SIZE = 512
ICON_RENDER_SIZE = 512
ICON_FINAL_SIZE = 256
QA_TILE_SIZE = 256

BODY_MASK = (
    "01000000010000000100000001000000010000000100000001000000"
    "010000000100000001000000010000000100000001000000"
)

CLIPS: List[Tuple[str, int, int, bool]] = [
    ("Idle", 0, 60, True),
    ("Walk", 0, 36, True),
    ("Run", 0, 24, True),
    ("Action", 0, 42, False),
]

# Archetype definitions for all 31 pets owned by Wave B
PET_SPECS: List[Dict[str, object]] = [
    # QUADRUPED_A (12)
    {"id": "pet_t1_gecko_lanterna", "arch": "quad_lizard", "leg_z": 0.34, "tail_y": 0.14},
    {"id": "pet_t1_lebre_sucata", "arch": "bunny", "leg_z": 0.36, "ear_z": 0.62},
    {"id": "pet_t1_tatu_ferrugem", "arch": "quad_compact", "leg_z": 0.25},
    {"id": "pet_t2_mula_cofre", "arch": "quad_heavy", "leg_z": 0.32},
    {"id": "pet_t2_pangolim_cobre", "arch": "quad_low_tail", "leg_z": 0.21, "tail_y": 0.16},
    {"id": "pet_t2_quelonio_coral", "arch": "turtle", "leg_z": 0.28},
    {"id": "pet_t2_raposa_espelho", "arch": "quad_sleek", "leg_z": 0.35, "ears": True},
    {"id": "pet_t2_rato_volt", "arch": "quad_rodent", "leg_z": 0.24, "tail_y": 0.18},
    {"id": "pet_t3_golem_basalto", "arch": "quad_heavy", "leg_z": 0.34},
    {"id": "pet_t3_lontra_turbina", "arch": "quad_low_tail", "leg_z": 0.22, "tail_y": 0.15},
    {"id": "pet_t3_tatu_geodo", "arch": "quad_compact", "leg_z": 0.27},
    {"id": "pet_t3_turibulo_vivo", "arch": "quad_tall", "leg_z": 0.42, "crest_z": 0.72},
    # QUADRUPED_B + 3-HEAD HYDRA (12)
    {"id": "pet_t4_broto_genese", "arch": "quad_canopy", "leg_z": 0.38, "canopy_z": 0.62},
    {"id": "pet_t4_cao_cidadela", "arch": "quad_sleek", "leg_z": 0.37},
    {"id": "pet_t4_lince_penumbra", "arch": "quad_tall", "leg_z": 0.40, "ears": True},
    {"id": "pet_t4_salamandra_fenda", "arch": "quad_lizard", "leg_z": 0.21, "tail_y": 0.15},
    {"id": "pet_t5_baleote_onix", "arch": "quad_heavy", "leg_z": 0.35},
    {"id": "pet_t5_cometa_cacador", "arch": "quad_sleek", "leg_z": 0.36, "ears": True},
    {"id": "pet_t5_cria_leviata", "arch": "leviathan_flipper"},
    {"id": "pet_t5_esfinge_silica", "arch": "quad_sphinx", "leg_z": 0.36},
    {"id": "pet_t5_hidra_lotus", "arch": "hydra_3head"},
    {"id": "pet_t6_egide_arquiteto", "arch": "quad_sleek", "leg_z": 0.36},
    {"id": "pet_t6_pantera_singular", "arch": "quad_sleek", "leg_z": 0.34},
    {"id": "pet_t6_quelonio_cidadela", "arch": "turtle", "leg_z": 0.28},
    # SERPENT / NAUTILUS / RELIC / CHALICE / TWINS / LOTUS (6)
    {"id": "pet_t4_enguia_aurora", "arch": "serpent_eel"},
    {"id": "pet_t4_nautilus_catedral", "arch": "nautilus"},
    {"id": "pet_t4_sextante_miragem", "arch": "relic_sextant"},
    {"id": "pet_t5_calice_alvorada", "arch": "chalice_stag"},
    {"id": "pet_t6_gemeos_polaridade", "arch": "twin_figures"},
    {"id": "pet_t6_lotus_eterno", "arch": "lotus_flower"},
    # NEW 65th PET FROM /tmp/pet_17_full/base_basic_pbr.glb (1)
    {"id": "pet_t6_kirin_aureo", "arch": "kirin_winged", "is_new_glb": True},
]

QA_PETS: List[Tuple[str, str, int]] = [
    ("pet_t6_kirin_aureo", "Walk", 9),
    ("pet_t6_kirin_aureo", "Action", 18),
    ("pet_t5_hidra_lotus", "Action", 18),
    ("pet_t4_enguia_aurora", "Walk", 9),
    ("pet_t4_nautilus_catedral", "Walk", 9),
    ("pet_t6_gemeos_polaridade", "Action", 18),
    ("pet_t6_lotus_eterno", "Action", 18),
    ("pet_t5_calice_alvorada", "Action", 18),
    ("pet_t4_sextante_miragem", "Action", 18),
    ("pet_t5_cria_leviata", "Walk", 9),
    ("pet_t1_lebre_sucata", "Run", 6),
    ("pet_t1_gecko_lanterna", "Walk", 9),
    ("pet_t2_raposa_espelho", "Run", 6),
    ("pet_t2_quelonio_coral", "Walk", 9),
    ("pet_t4_broto_genese", "Walk", 9),
    ("pet_t6_egide_arquiteto", "Run", 6),
]

_GUID_RE = re.compile(r"^guid:\s*([0-9a-fA-F]{32})\s*$", re.M)


# ---------------------------------------------------------------------------
# GUID & Unity Meta Utilities
# ---------------------------------------------------------------------------


def collect_existing_guids() -> Set[str]:
    guids: Set[str] = set()
    assets_root = os.path.join(REPO_ROOT, "Game", "Assets")
    for root, _, files in os.walk(assets_root):
        for fn in files:
            if not fn.endswith(".meta"):
                continue
            p = os.path.join(root, fn)
            try:
                with open(p, "r", encoding="utf-8", errors="ignore") as f:
                    head = f.read(256)
                m = _GUID_RE.search(head)
                if m:
                    guids.add(m.group(1).lower())
            except OSError:
                pass
    return guids


def deterministic_guid(seed: str, used: Set[str]) -> str:
    salt = 0
    while True:
        h = hashlib.sha256(f"planetdiscover:petwaveb:{seed}:{salt}".encode("ascii")).hexdigest()[:32].lower()
        if h not in used:
            used.add(h)
            return h
        salt += 1


def read_meta_guid(meta_path: str) -> Optional[str]:
    if not os.path.isfile(meta_path):
        return None
    with open(meta_path, "r", encoding="utf-8", errors="ignore") as f:
        head = f.read(256)
    m = _GUID_RE.search(head)
    return m.group(1).lower() if m else None


def deterministic_internal_id(seed: str, used: Set[int]) -> int:
    salt = 0
    while True:
        digest = hashlib.sha256(f"clipid:{seed}:{salt}".encode("ascii")).digest()
        val = int.from_bytes(digest[:8], "little", signed=True)
        if val == 0:
            val = 1
        if val not in used:
            used.add(val)
            return val
        salt += 1


def write_fbx_meta(fbx_path: str, pet_id: str, used_guids: Set[str], preserve_guid: Optional[str]) -> str:
    meta_path = fbx_path + ".meta"
    if preserve_guid:
        guid = preserve_guid.lower()
    else:
        existing = read_meta_guid(meta_path)
        if existing:
            guid = existing
        else:
            guid = deterministic_guid(f"fbx:{pet_id}", used_guids)

    with open(REF_FBX_META, "r", encoding="utf-8") as f:
        tpl = f.read()

    used_ids: Set[int] = set()
    clip_lines = ["    clipAnimations:"]
    for clip_name, f0, f1, is_loop in CLIPS:
        iid = deterministic_internal_id(f"{pet_id}:{clip_name}", used_ids)
        wrap_mode = 2 if is_loop else 1
        loop_time = 1 if is_loop else 0
        clip_lines.append(
            f"    - serializedVersion: 16\n"
            f"      name: {clip_name}\n"
            f"      takeName: {clip_name}\n"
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
    out = re.sub(r"(?m)^  animationType:\s*\d+", "  animationType: 1", out, count=1)
    out = re.sub(r"legacyGenerateAnimations:\s*\d+", "legacyGenerateAnimations: 4", out, count=1)
    out = re.sub(r"meshCompression:\s*\d+", "meshCompression: 0", out, count=1)
    out = re.sub(r"importAnimation:\s*\d+", "importAnimation: 1", out, count=1)
    out = re.sub(r"maxBonesPerVertex:\s*\d+", "maxBonesPerVertex: 4", out, count=1)
    # Keep only LF line endings
    out = out.replace("\r\n", "\n").replace("\r", "\n")

    with open(meta_path, "w", encoding="utf-8", newline="\n") as f:
        f.write(out)

    # Hard verify preserved GUID
    if preserve_guid:
        assert read_meta_guid(meta_path) == preserve_guid.lower(), f"{pet_id}: GUID changed!"
    return guid


def clone_tex_meta(ref_meta: str, dst_png: str, seed: str, used_guids: Set[str]) -> str:
    meta_path = dst_png + ".meta"
    existing = read_meta_guid(meta_path)
    guid = existing if existing else deterministic_guid(seed, used_guids)
    with open(ref_meta, "r", encoding="utf-8") as f:
        tpl = f.read()
    out = re.sub(r"^guid:\s*[0-9a-fA-F]{32}", f"guid: {guid}", tpl, count=1, flags=re.M)
    out = out.replace("\r\n", "\n").replace("\r", "\n")
    with open(meta_path, "w", encoding="utf-8", newline="\n") as f:
        f.write(out)
    return guid


# ---------------------------------------------------------------------------
# Binary FBX Verification Helpers
# ---------------------------------------------------------------------------


def read_fbx_usf_and_stacks(fbx_path: str) -> Tuple[Optional[float], List[str]]:
    with open(fbx_path, "rb") as f:
        raw = f.read()
    usf: Optional[float] = None
    idx = raw.find(b"UnitScaleFactor")
    while idx >= 0:
        # Look for double value marker 'D' after 'Number'
        sub = raw[idx:idx + 80]
        m = re.search(rb"NumberS\x00\x00\x00\x00D(.{8})", sub, re.S)
        if m:
            usf = float(struct.unpack("<d", m.group(1))[0])
            break
        idx = raw.find(b"UnitScaleFactor", idx + 15)
    stacks: List[str] = []
    for m in re.finditer(rb"AnimationStackL.{8}S[\x00-\xff]{4}([\x20-\x7e|]+?)\x00\x01AnimStack", raw):
        s = m.group(1).decode("ascii", "ignore")
        if s not in stacks:
            stacks.append(s)
    return usf, stacks


# ---------------------------------------------------------------------------
# Kirin GLB -> PBR 512x512 Maps + Cycles CPU Transparent 256x256 Icon
# ---------------------------------------------------------------------------


def extract_kirin_pbr_maps(used_guids: Set[str]) -> Dict[str, str]:
    os.makedirs(PBR_DIR, exist_ok=True)
    with open(KIRIN_GLB, "rb") as f:
        magic, ver, length = struct.unpack("<4sII", f.read(12))
        assert magic == b"glTF" and ver == 2, f"Bad GLB header: {magic} v{ver}"
        clen, ctype = struct.unpack("<II", f.read(8))
        gltf = json.loads(f.read(clen))
        blen, btype = struct.unpack("<II", f.read(8))
        bin_data = f.read(blen)

    raw_imgs: Dict[str, Image.Image] = {}
    for i, img in enumerate(gltf["images"]):
        bv = gltf["bufferViews"][img["bufferView"]]
        off = bv.get("byteOffset", 0)
        blob = bin_data[off:off + bv["byteLength"]]
        name = img.get("name", f"img_{i}")
        raw_imgs[name] = Image.open(io.BytesIO(blob))

    # 1. Albedo (512x512 RGB sRGB)
    albedo_src = raw_imgs["texture_diffuse"].convert("RGB")
    albedo_512 = albedo_src.resize((PBR_TEX_SIZE, PBR_TEX_SIZE), Image.Resampling.LANCZOS)
    p_albedo = os.path.join(PBR_DIR, "pet_t6_kirin_aureo_albedo.png")
    albedo_512.save(p_albedo, format="PNG")

    # 2. Normal (512x512 RGB linear OpenGL, renormalized)
    normal_src = raw_imgs["texture_normal"].convert("RGB")
    normal_512 = normal_src.resize((PBR_TEX_SIZE, PBR_TEX_SIZE), Image.Resampling.LANCZOS)
    n_arr = np.asarray(normal_512, dtype=np.float32) / 127.5 - 1.0
    n_len = np.sqrt(np.maximum((n_arr ** 2).sum(axis=-1, keepdims=True), 1e-8))
    n_arr = np.clip((n_arr / n_len) * 127.5 + 127.5, 0.0, 255.0).astype(np.uint8)
    p_normal = os.path.join(PBR_DIR, "pet_t6_kirin_aureo_normal.png")
    Image.fromarray(n_arr, mode="RGB").save(p_normal, format="PNG")

    # 3. Metallic-Smoothness (512x512 RGBA linear: R=metallic(glTF.B), G=0, B=0, A=smoothness(255-glTF.G))
    mr_src = raw_imgs["texture_metallic-texture_roughness"].convert("RGB")
    mr_512 = mr_src.resize((PBR_TEX_SIZE, PBR_TEX_SIZE), Image.Resampling.LANCZOS)
    mr_arr = np.asarray(mr_512, dtype=np.uint8)
    packed = np.zeros((PBR_TEX_SIZE, PBR_TEX_SIZE, 4), dtype=np.uint8)
    packed[..., 0] = mr_arr[..., 2]            # metallic from B
    packed[..., 1] = 0
    packed[..., 2] = 0
    packed[..., 3] = 255 - mr_arr[..., 1]      # smoothness from 1 - roughness(G)
    p_metallic = os.path.join(PBR_DIR, "pet_t6_kirin_aureo_metallic.png")
    Image.fromarray(packed, mode="RGBA").save(p_metallic, format="PNG")

    # 4. Emissive (512x512 RGB sRGB)
    em_src = Image.open(KIRIN_EMISSIVE).convert("RGB")
    em_512 = em_src.resize((PBR_TEX_SIZE, PBR_TEX_SIZE), Image.Resampling.LANCZOS)
    p_emissive = os.path.join(PBR_DIR, "pet_t6_kirin_aureo_emissive.png")
    em_512.save(p_emissive, format="PNG")

    # Write Unity .png.meta files cloned verbatim from pet_t1_besouro_bit_*.png.meta
    guids = {}
    for kind, path in (
        ("albedo", p_albedo),
        ("normal", p_normal),
        ("metallic", p_metallic),
        ("emissive", p_emissive),
    ):
        guids[kind] = clone_tex_meta(REF_PBR_METAS[kind], path, f"pbr:kirin:{kind}", used_guids)

    # Save temporary full-res emissive check stats
    em_arr = np.asarray(em_512, dtype=np.uint8)
    print(
        f"[KIRIN PBR] albedo=RGB512 normal=RGB512 metallic=RGBA512(Rmean={packed[...,0].mean():.1f},Amean={packed[...,3].mean():.1f}) "
        f"emissive=RGB512(gt10={(em_arr.max(axis=-1)>10).mean()*100:.1f}%)"
    )
    return {"albedo": p_albedo, "normal": p_normal, "metallic": p_metallic, "emissive": p_emissive}


def _setup_cycles_scene(res: int, samples: int, transparent: bool) -> Tuple[bpy.types.Scene, bpy.types.Object]:
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = samples
    scene.cycles.use_denoising = False
    scene.cycles.max_bounces = 4
    scene.cycles.diffuse_bounces = 2
    scene.cycles.glossy_bounces = 2
    scene.cycles.transmission_bounces = 2
    scene.cycles.transparent_max_bounces = 4
    scene.render.resolution_x = res
    scene.render.resolution_y = res
    scene.render.resolution_percentage = 100
    scene.render.film_transparent = transparent
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_mode = "RGBA" if transparent else "RGB"
    scene.view_settings.view_transform = "Standard"
    scene.view_settings.look = "None"
    scene.view_settings.exposure = 0.0

    world = bpy.data.worlds.new("W_QA")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        if transparent:
            bg.inputs[0].default_value = (0.04, 0.05, 0.08, 1.0)
            bg.inputs[1].default_value = 0.35
        else:
            bg.inputs[0].default_value = (0.055, 0.068, 0.095, 1.0)
            bg.inputs[1].default_value = 0.85

    def add_area(name: str, loc: Tuple[float, float, float], target: Tuple[float, float, float], energy: float, color: Tuple[float, float, float], size: float) -> None:
        ld = bpy.data.lights.new(name, type="AREA")
        ld.energy = energy
        ld.color = color
        ld.size = size
        lo = bpy.data.objects.new(name, ld)
        scene.collection.objects.link(lo)
        lo.location = loc
        direction = Vector(target) - Vector(loc)
        lo.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()

    add_area("KeyLight", (1.6, -2.1, 2.2), (0.0, 0.0, 0.45), 95.0, (1.0, 0.96, 0.90), 1.6)
    add_area("FillLight", (-2.0, -1.6, 1.4), (0.0, 0.0, 0.45), 42.0, (0.72, 0.84, 1.0), 2.0)
    add_area("RimLight", (-0.8, 2.2, 1.9), (0.0, 0.0, 0.55), 70.0, (0.88, 0.93, 1.0), 1.4)

    cam_d = bpy.data.cameras.new("Cam")
    cam_d.lens = 50.0
    cam_d.clip_start = 0.02
    cam_d.clip_end = 50.0
    cam = bpy.data.objects.new("Cam", cam_d)
    scene.collection.objects.link(cam)
    scene.camera = cam
    return scene, cam


def _aim_camera(cam: bpy.types.Object, loc: Tuple[float, float, float], tgt: Tuple[float, float, float]) -> None:
    cam.location = Vector(loc)
    direction = Vector(tgt) - Vector(loc)
    cam.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()


def _attach_pbr_material(mesh_obj: bpy.types.Object, pet_id: str, mat_name: Optional[str] = None, em_strength: float = 0.8) -> None:
    me = mesh_obj.data
    if mat_name:
        mat = bpy.data.materials.new(mat_name)
    elif len(me.materials) > 0 and me.materials[0] is not None:
        mat = me.materials[0]
    else:
        mat = bpy.data.materials.new(f"Mat_{pet_id}")
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])

    p_alb = os.path.join(PBR_DIR, f"{pet_id}_albedo.png")
    p_nrm = os.path.join(PBR_DIR, f"{pet_id}_normal.png")
    p_met = os.path.join(PBR_DIR, f"{pet_id}_metallic.png")
    p_em = os.path.join(PBR_DIR, f"{pet_id}_emissive.png")

    if os.path.isfile(p_alb):
        t = nt.nodes.new("ShaderNodeTexImage")
        t.image = bpy.data.images.load(p_alb, check_existing=True)
        t.image.colorspace_settings.name = "sRGB"
        nt.links.new(t.outputs["Color"], bsdf.inputs["Base Color"])
    if os.path.isfile(p_met):
        t = nt.nodes.new("ShaderNodeTexImage")
        t.image = bpy.data.images.load(p_met, check_existing=True)
        t.image.colorspace_settings.name = "Non-Color"
        sep = nt.nodes.new("ShaderNodeSeparateColor")
        inv = nt.nodes.new("ShaderNodeMath")
        inv.operation = "SUBTRACT"
        inv.inputs[0].default_value = 1.0
        nt.links.new(t.outputs["Color"], sep.inputs["Color"])
        nt.links.new(sep.outputs["Red"], bsdf.inputs["Metallic"])
        nt.links.new(t.outputs["Alpha"], inv.inputs[1])
        nt.links.new(inv.outputs["Value"], bsdf.inputs["Roughness"])
    if os.path.isfile(p_nrm):
        t = nt.nodes.new("ShaderNodeTexImage")
        t.image = bpy.data.images.load(p_nrm, check_existing=True)
        t.image.colorspace_settings.name = "Non-Color"
        nm = nt.nodes.new("ShaderNodeNormalMap")
        nm.inputs["Strength"].default_value = 1.0
        nt.links.new(t.outputs["Color"], nm.inputs["Color"])
        nt.links.new(nm.outputs["Normal"], bsdf.inputs["Normal"])
    if os.path.isfile(p_em):
        t = nt.nodes.new("ShaderNodeTexImage")
        t.image = bpy.data.images.load(p_em, check_existing=True)
        t.image.colorspace_settings.name = "sRGB"
        nt.links.new(t.outputs["Color"], bsdf.inputs["Emission Color"])
        bsdf.inputs["Emission Strength"].default_value = em_strength

    me.materials.clear()
    me.materials.append(mat)


def render_kirin_icon(used_guids: Set[str]) -> str:
    os.makedirs(ICONS_DIR, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    gc.collect()
    bpy.ops.import_scene.gltf(filepath=KIRIN_GLB)
    meshes = [o for o in bpy.context.scene.objects if o.type == "MESH"]
    assert len(meshes) == 1
    me_obj = meshes[0]
    _apply_world_and_normalize_mesh(me_obj)

    # Wire emissive texture into the imported full-res 2048 PBR material
    mat = me_obj.data.materials[0]
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = next((n for n in nt.nodes if n.type == "BSDF_PRINCIPLED"), None)
    if bsdf and os.path.isfile(KIRIN_EMISSIVE):
        t = nt.nodes.new("ShaderNodeTexImage")
        t.image = bpy.data.images.load(KIRIN_EMISSIVE, check_existing=True)
        t.image.colorspace_settings.name = "sRGB"
        nt.links.new(t.outputs["Color"], bsdf.inputs["Emission Color"])
        bsdf.inputs["Emission Strength"].default_value = 0.75

    scene, cam = _setup_cycles_scene(ICON_RENDER_SIZE, samples=22, transparent=True)
    cam.data.lens = 50.0
    _aim_camera(cam, (1.42, -1.78, 0.88), (0.0, -0.02, 0.49))
    tmp_icon = "/tmp/kirin_icon_512.png"
    scene.render.filepath = tmp_icon
    bpy.ops.render.render(write_still=True)

    im = Image.open(tmp_icon).convert("RGBA")
    arr = np.asarray(im)
    ys, xs = np.where(arr[..., 3] > 8)
    assert len(xs) > 100, "Kirin icon render is empty!"
    x0, x1 = int(xs.min()), int(xs.max())
    y0, y1 = int(ys.min()), int(ys.max())
    crop = im.crop((x0, y0, x1 + 1, y1 + 1))
    cw, ch = crop.size
    target = int(ICON_FINAL_SIZE * 0.90)
    sc = float(target) / float(max(cw, ch))
    nw, nh = max(1, int(round(cw * sc))), max(1, int(round(ch * sc)))
    crop_r = crop.resize((nw, nh), Image.Resampling.LANCZOS)
    canvas = Image.new("RGBA", (ICON_FINAL_SIZE, ICON_FINAL_SIZE), (0, 0, 0, 0))
    canvas.paste(crop_r, ((ICON_FINAL_SIZE - nw) // 2, (ICON_FINAL_SIZE - nh) // 2), crop_r)

    out_path = os.path.join(ICONS_DIR, "pet_t6_kirin_aureo.png")
    canvas.save(out_path, format="PNG")
    if os.path.isfile(tmp_icon):
        os.remove(tmp_icon)
    clone_tex_meta(REF_ICON_META, out_path, "icon:pet_t6_kirin_aureo", used_guids)
    a_np = np.asarray(canvas)[..., 3]
    print(f"[KIRIN ICON] saved {out_path} 256x256 RGBA alpha=({int(a_np.min())},{int(a_np.max())}) cov={(a_np>20).mean()*100:.1f}%")
    return out_path


# ---------------------------------------------------------------------------
# Mesh Loading & Normalization
# ---------------------------------------------------------------------------


def _apply_world_and_normalize_mesh(me_obj: bpy.types.Object) -> np.ndarray:
    bpy.ops.object.select_all(action="DESELECT")
    me_obj.select_set(True)
    bpy.context.view_layer.objects.active = me_obj
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

    me = me_obj.data
    n = len(me.vertices)
    co = np.empty(n * 3, dtype=np.float32)
    me.vertices.foreach_get("co", co)
    co = co.reshape((n, 3))
    bmin = co.min(axis=0)
    bmax = co.max(axis=0)
    max_dim = float(max(bmax - bmin))
    assert max_dim > 1e-5
    sc = 1.0 / max_dim
    cx = 0.5 * float(bmin[0] + bmax[0])
    cy = 0.5 * float(bmin[1] + bmax[1])
    z0 = float(bmin[2])
    co[:, 0] = (co[:, 0] - cx) * sc
    co[:, 1] = (co[:, 1] - cy) * sc
    co[:, 2] = (co[:, 2] - z0) * sc
    me.vertices.foreach_set("co", co.reshape(-1))
    me.update()
    return co


def load_pet_mesh(spec: Dict[str, object]) -> Tuple[bpy.types.Object, str]:
    pet_id = str(spec["id"])
    is_new_glb = bool(spec.get("is_new_glb", False))
    bpy.ops.wm.read_factory_settings(use_empty=True)
    gc.collect()

    if is_new_glb:
        bpy.ops.import_scene.gltf(filepath=KIRIN_GLB)
        meshes = [o for o in bpy.context.scene.objects if o.type == "MESH"]
        assert len(meshes) == 1, f"{pet_id}: expected 1 GLB mesh, got {len(meshes)}"
        me_obj = meshes[0]
        me_obj.name = pet_id
        _apply_world_and_normalize_mesh(me_obj)
        dec_res = wfdc.weld_first_decimate_clean(
            me_obj,
            target_tris=10000,
            delimit={"UV", "MATERIAL", "SHARP"},
            merge_dist=0.0001,
            smooth_angle_deg=42.0,
        )
        print(f"[KIRIN DECIMATE] tris={dec_res['after']['tris']} verts={dec_res['after']['verts']} bnd={dec_res['after']['boundary_edges']}")
        _apply_world_and_normalize_mesh(me_obj)
        mat_name = f"Mat_{pet_id}"
        mat = bpy.data.materials.new(mat_name)
        mat.use_nodes = True
        me_obj.data.materials.clear()
        me_obj.data.materials.append(mat)
    else:
        fbx_path = os.path.join(MODELS_DIR, f"{pet_id}.fbx")
        bpy.ops.import_scene.fbx(filepath=fbx_path, use_anim=False)
        meshes = [o for o in bpy.context.scene.objects if o.type == "MESH"]
        assert len(meshes) == 1, f"{pet_id}: expected 1 FBX mesh, got {len(meshes)}"
        me_obj = meshes[0]
        # Strip any prior armature / parent safely while keeping baked world coords
        bpy.ops.object.select_all(action="DESELECT")
        me_obj.select_set(True)
        bpy.context.view_layer.objects.active = me_obj
        mw = me_obj.matrix_world.copy()
        me_obj.parent = None
        me_obj.matrix_world = mw
        for o in list(bpy.data.objects):
            if o != me_obj:
                bpy.data.objects.remove(o, do_unlink=True)
        for mod in list(me_obj.modifiers):
            me_obj.modifiers.remove(mod)
        bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
        # Keep exact material name from existing FBX
        mat_name = me_obj.data.materials[0].name if len(me_obj.data.materials) > 0 and me_obj.data.materials[0] else f"Mat_{pet_id}"
        # Keep exact UV name, verify scale/min_z already ~1.0 / 0.0
        n = len(me_obj.data.vertices)
        co = np.empty(n * 3, dtype=np.float32)
        me_obj.data.vertices.foreach_get("co", co)
        co = co.reshape((n, 3))
        dims = co.max(0) - co.min(0)
        assert 0.96 <= float(dims.max()) <= 1.04, f"{pet_id}: unexpected max_dim {dims.max()}"
        assert -0.02 <= float(co[:, 2].min()) <= 0.02, f"{pet_id}: unexpected min_z {co[:, 2].min()}"

    # Remove stale vertex groups if re-running
    me_obj.vertex_groups.clear()
    return me_obj, mat_name


# ---------------------------------------------------------------------------
# Weight Normalization & Smooth Distance Helpers
# ---------------------------------------------------------------------------


def _smoothstep(edge0: float, edge1: float, x: np.ndarray) -> np.ndarray:
    denom = edge1 - edge0
    if abs(denom) < 1e-8:
        return (x >= edge1).astype(np.float32)
    t = np.clip((x - edge0) / denom, 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def _gauss_seg_dist(pts: np.ndarray, a: Sequence[float], b: Sequence[float]) -> np.ndarray:
    va = np.asarray(a, dtype=np.float32)
    vb = np.asarray(b, dtype=np.float32)
    ab = vb - va
    denom = float(np.dot(ab, ab))
    if denom < 1e-10:
        return np.linalg.norm(pts - va, axis=1)
    t = np.clip(((pts - va) @ ab) / denom, 0.0, 1.0)
    proj = va[None, :] + t[:, None] * ab[None, :]
    return np.linalg.norm(pts - proj, axis=1)


def _assign_weights_dict(me_obj: bpy.types.Object, bone_names: List[str], w_mat: np.ndarray) -> None:
    """
    w_mat: float32 array shape (N_verts, N_bones).
    Clamps to top-4 bones per vertex, renormalizes to sum=1.0, asserts unweighted==0 and max_weights<=4.
    """
    n_verts, n_bones = w_mat.shape
    assert len(bone_names) == n_bones
    w = np.nan_to_num(w_mat.astype(np.float32), nan=0.0, posinf=0.0, neginf=0.0)
    w = np.maximum(w, 0.0)

    # Zero-sum fallback to bone 0 ("Root" or first body bone)
    s0 = w.sum(axis=1)
    zero_mask = s0 < 1e-8
    if zero_mask.any():
        w[zero_mask, min(1, n_bones - 1)] = 1.0

    # Keep top 4 weights per vertex
    if n_bones > 4:
        part = np.argpartition(w, n_bones - 4, axis=1)[:, :n_bones - 4]
        rows = np.arange(n_verts)[:, None]
        w[rows, part] = 0.0

    s = w.sum(axis=1, keepdims=True)
    w = w / np.maximum(s, 1e-8)

    # Drop tiny dust < 1e-4 then renormalize
    w[w < 1e-4] = 0.0
    s = w.sum(axis=1, keepdims=True)
    bad = (s[:, 0] < 1e-8)
    if bad.any():
        w[bad, min(1, n_bones - 1)] = 1.0
        s = w.sum(axis=1, keepdims=True)
    w = w / np.maximum(s, 1e-8)

    vgs = [me_obj.vertex_groups.new(name=bn) for bn in bone_names]
    for vi in range(n_verts):
        row = w[vi]
        nz = np.flatnonzero(row > 0.0)
        for bi in nz:
            vgs[int(bi)].add([vi], float(row[bi]), "REPLACE")


def _create_armature(pet_id: str, mesh_obj: bpy.types.Object, bone_defs: List[Tuple[str, Tuple[float, float, float], Tuple[float, float, float], Optional[str]]]) -> Tuple[bpy.types.Object, Dict[str, Matrix]]:
    arm_data = bpy.data.armatures.new(f"Arm_{pet_id}")
    arm_obj = bpy.data.objects.new(f"Arm_{pet_id}", arm_data)
    bpy.context.scene.collection.objects.link(arm_obj)
    bpy.ops.object.select_all(action="DESELECT")
    arm_obj.select_set(True)
    bpy.context.view_layer.objects.active = arm_obj
    bpy.ops.object.mode_set(mode="EDIT")

    eb_map = {}
    for name, head, tail, parent in bone_defs:
        eb = arm_data.edit_bones.new(name)
        hv = Vector(head)
        tv = Vector(tail)
        if (tv - hv).length < 0.02:
            tv = hv + Vector((0.0, 0.0, 0.05))
        eb.head = hv
        eb.tail = tv
        eb.roll = 0.0
        eb.use_deform = True
        if parent and parent in eb_map:
            eb.parent = eb_map[parent]
            eb.use_connect = False
        eb_map[name] = eb

    bpy.ops.object.mode_set(mode="OBJECT")

    # Compute rest local 3x3 similarity transform per bone so animations specify clean
    # armature-space Euler (pitch X, roll Y, yaw Z) regardless of bone tilt!
    rest_rot: Dict[str, Matrix] = {}
    for b in arm_data.bones:
        rest_rot[b.name] = b.matrix_local.to_3x3().copy()

    mesh_obj.parent = arm_obj
    mod = mesh_obj.modifiers.new(name="Armature", type="ARMATURE")
    mod.object = arm_obj
    mod.use_vertex_groups = True
    return arm_obj, rest_rot


def _get_co(mesh_obj: bpy.types.Object) -> np.ndarray:
    n = len(mesh_obj.data.vertices)
    co = np.empty(n * 3, dtype=np.float32)
    mesh_obj.data.vertices.foreach_get("co", co)
    return co.reshape((n, 3))


def _quad_leg_landmarks(co: np.ndarray, leg_z: float) -> Dict[str, Tuple[float, float, float]]:
    """Measure real FL/FR/RL/RR upper & foot centers from the pet's lower vertices."""
    low = co[co[:, 2] < leg_z]
    if len(low) < 20:
        low = co[co[:, 2] < np.percentile(co[:, 2], 35)]
    y_split = float(np.median(low[:, 1]))
    res: Dict[str, Tuple[float, float, float]] = {}
    bmin_z = float(co[:, 2].min())
    for label, cx, cy in [
        ("FL", low[:, 0] >= 0.0, low[:, 1] < y_split),
        ("FR", low[:, 0] < 0.0, low[:, 1] < y_split),
        ("RL", low[:, 0] >= 0.0, low[:, 1] >= y_split),
        ("RR", low[:, 0] < 0.0, low[:, 1] >= y_split),
    ]:
        sub = low[cx & cy]
        if len(sub) < 5:
            sx = 0.08 if "L" in label else -0.08
            sy = -0.18 if "F" in label else 0.18
            res[label + "_top"] = (sx, sy, leg_z)
            res[label + "_mid"] = (sx, sy, 0.5 * leg_z)
            res[label + "_bot"] = (sx, sy, bmin_z)
            continue
        top_sub = sub[sub[:, 2] > np.percentile(sub[:, 2], 65)]
        bot_sub = sub[sub[:, 2] < np.percentile(sub[:, 2], 35)]
        top_pt = top_sub.mean(axis=0)
        bot_pt = bot_sub.mean(axis=0)
        res[label + "_top"] = (float(top_pt[0]), float(top_pt[1]), leg_z)
        res[label + "_mid"] = (float(0.5 * (top_pt[0] + bot_pt[0])), float(0.5 * (top_pt[1] + bot_pt[1])), float(0.5 * (leg_z + bmin_z)))
        res[label + "_bot"] = (float(bot_pt[0]), float(bot_pt[1]), bmin_z)
    res["y_split"] = (y_split, 0.0, 0.0)
    return res


# ---------------------------------------------------------------------------
# Rig Builders per Archetype
# ---------------------------------------------------------------------------


def build_rig(spec: Dict[str, object], mesh_obj: bpy.types.Object) -> Tuple[bpy.types.Object, Dict[str, Matrix], Dict[str, object]]:
    pet_id = str(spec["id"])
    arch = str(spec["arch"])
    co = _get_co(mesh_obj)
    bmin = co.min(axis=0)
    bmax = co.max(axis=0)
    dims = bmax - bmin
    meta: Dict[str, object] = {"arch": arch, "dims": dims.tolist()}

    if arch == "kirin_winged":
        arm, rr = _build_kirin_winged(pet_id, mesh_obj, co, meta)
    elif arch == "hydra_3head":
        arm, rr = _build_hydra_3head(pet_id, mesh_obj, co, meta)
    elif arch == "leviathan_flipper":
        arm, rr = _build_leviathan_flipper(pet_id, mesh_obj, co, meta)
    elif arch == "serpent_eel":
        arm, rr = _build_serpent_eel(pet_id, mesh_obj, co, meta)
    elif arch == "nautilus":
        arm, rr = _build_nautilus(pet_id, mesh_obj, co, meta)
    elif arch == "relic_sextant":
        arm, rr = _build_relic_sextant(pet_id, mesh_obj, co, meta)
    elif arch == "chalice_stag":
        arm, rr = _build_chalice_stag(pet_id, mesh_obj, co, meta)
    elif arch == "twin_figures":
        arm, rr = _build_twin_figures(pet_id, mesh_obj, co, meta)
    elif arch == "lotus_flower":
        arm, rr = _build_lotus_flower(pet_id, mesh_obj, co, meta)
    else:
        arm, rr = _build_quadruped(pet_id, mesh_obj, co, spec, meta)

    return arm, rr, meta


def _build_quadruped(pet_id: str, mesh_obj: bpy.types.Object, co: np.ndarray, spec: Dict[str, object], meta: Dict[str, object]) -> Tuple[bpy.types.Object, Dict[str, Matrix]]:
    arch = str(spec["arch"])
    bmin, bmax = co.min(axis=0), co.max(axis=0)
    dims = bmax - bmin
    leg_z = float(spec.get("leg_z", dims[2] * 0.36))
    lm = _quad_leg_landmarks(co, leg_z)
    y_split = lm["y_split"][0]

    # Front/back torso landmarks
    front_sub = co[co[:, 1] < y_split]
    back_sub = co[co[:, 1] >= y_split]
    y_chest = float(np.percentile(front_sub[:, 1], 45))
    y_pelvis = float(np.percentile(back_sub[:, 1], 45))
    z_torso = float(np.clip(leg_z + 0.24 * (bmax[2] - leg_z), leg_z + 0.04, bmax[2] - 0.08))

    # Head region: front-most upper cluster
    head_mask = (co[:, 1] < y_split - 0.05) & (co[:, 2] >= leg_z * 0.85)
    head_sub = co[head_mask] if head_mask.sum() >= 20 else front_sub
    hy_neck = float(np.percentile(head_sub[:, 1], 72))
    hy_head = float(np.percentile(head_sub[:, 1], 30))
    hz_neck = float(np.percentile(head_sub[:, 2], 45))
    hz_head = float(np.percentile(head_sub[:, 2], 70))

    # Tail region: rear-most vertices behind pelvis
    tail_y0 = float(spec.get("tail_y", y_pelvis + 0.14 * dims[1]))
    tail_mask = co[:, 1] > tail_y0
    tail_sub = co[tail_mask] if tail_mask.sum() >= 15 else back_sub
    ty_mid = float(np.percentile(tail_sub[:, 1], 52))
    ty_tip = float(np.percentile(tail_sub[:, 1], 95))
    tz0 = float(np.percentile(tail_sub[tail_sub[:, 1] < ty_mid, 2], 50)) if (tail_sub[:, 1] < ty_mid).any() else z_torso
    tz1 = float(np.percentile(tail_sub[tail_sub[:, 1] >= ty_mid, 2], 65)) if (tail_sub[:, 1] >= ty_mid).any() else z_torso

    bones: List[Tuple[str, Tuple[float, float, float], Tuple[float, float, float], Optional[str]]] = [
        ("Root", (0.0, y_split, 0.0), (0.0, y_split, max(0.08, leg_z * 0.5)), None),
        ("Spine_Pelvis", (0.0, y_pelvis, z_torso), (0.0, y_split, z_torso), "Root"),
        ("Spine_Chest", (0.0, y_split, z_torso), (0.0, y_chest, z_torso + 0.02), "Spine_Pelvis"),
        ("Neck", (0.0, hy_neck, hz_neck), (0.0, hy_head, hz_head), "Spine_Chest"),
        ("Head", (0.0, hy_head, hz_head), (0.0, float(bmin[1]) * 0.96, min(float(bmax[2]), hz_head + 0.08)), "Neck"),
        ("Tail_1", (0.0, max(y_pelvis, tail_y0 - 0.04), tz0), (0.0, ty_mid, 0.5 * (tz0 + tz1)), "Spine_Pelvis"),
        ("Tail_2", (0.0, ty_mid, 0.5 * (tz0 + tz1)), (0.0, ty_tip, tz1), "Tail_1"),
    ]
    for lbl, parent_sp in [("FL", "Spine_Chest"), ("FR", "Spine_Chest"), ("RL", "Spine_Pelvis"), ("RR", "Spine_Pelvis")]:
        bones.append((f"Leg_{lbl}_Upper", lm[lbl + "_top"], lm[lbl + "_mid"], parent_sp))
        bones.append((f"Leg_{lbl}_Lower", lm[lbl + "_mid"], lm[lbl + "_bot"], f"Leg_{lbl}_Upper"))

    has_ears = bool(spec.get("ears", False)) or arch == "bunny"
    ear_z = float(spec.get("ear_z", float(np.percentile(head_sub[:, 2], 78))))
    if has_ears:
        ey = float(np.percentile(head_sub[head_sub[:, 2] >= ear_z * 0.9, 1], 50)) if (head_sub[:, 2] >= ear_z * 0.9).any() else hy_head
        bones.append(("Ear_L", (0.06, ey, ear_z), (0.08, ey + 0.04, float(bmax[2])), "Head"))
        bones.append(("Ear_R", (-0.06, ey, ear_z), (-0.08, ey + 0.04, float(bmax[2])), "Head"))

    has_canopy = arch == "quad_canopy"
    canopy_z = float(spec.get("canopy_z", 0.62))
    if has_canopy:
        bones.append(("Canopy", (0.0, y_split * 0.6, canopy_z), (0.0, y_split * 0.6, float(bmax[2])), "Spine_Chest"))

    has_crest = "crest_z" in spec
    crest_z = float(spec.get("crest_z", 0.72))
    if has_crest:
        bones.append(("Crest", (0.0, hy_head, crest_z), (0.0, hy_head, float(bmax[2])), "Head"))

    meta.update({"has_ears": has_ears, "has_canopy": has_canopy, "has_crest": has_crest})
    arm, rr = _create_armature(pet_id, mesh_obj, bones)
    bnames = [b[0] for b in bones]
    bi = {n: i for i, n in enumerate(bnames)}
    n_v = len(co)
    w = np.zeros((n_v, len(bnames)), dtype=np.float32)

    x, y, z = co[:, 0], co[:, 1], co[:, 2]

    # Torso split smoothly between Pelvis & Chest
    chest_fac = 1.0 - _smoothstep(y_split - 0.09, y_split + 0.09, y)
    w[:, bi["Spine_Chest"]] = chest_fac
    w[:, bi["Spine_Pelvis"]] = 1.0 - chest_fac

    # Rigid shell override for turtles (keep carapace dome rock solid!)
    if arch == "turtle":
        shell_gate = _smoothstep(leg_z * 0.90, leg_z * 1.18, z)
        # Neck/head pokes out far in front
        hd_g = (1.0 - _smoothstep(float(bmin[1]) * 0.62, float(bmin[1]) * 0.44, y)) * (1.0 - _smoothstep(leg_z * 1.45, leg_z * 1.85, z))
        shell_only = shell_gate * (1.0 - hd_g)
        w[:, bi["Spine_Chest"]] = np.maximum(w[:, bi["Spine_Chest"]], shell_only * 2.0)
        w[:, bi["Spine_Pelvis"]] = w[:, bi["Spine_Pelvis"]] * (1.0 - shell_only * 0.8)

    # Neck & Head gate (front & high)
    if arch == "bunny":
        neck_gate = _smoothstep(0.32, 0.44, z) * (1.0 - _smoothstep(y_split - 0.02, y_split + 0.14, y))
        head_gate = _smoothstep(0.42, 0.54, z) * (1.0 - _smoothstep(y_split - 0.02, y_split + 0.14, y))
    elif arch == "turtle":
        neck_gate = (1.0 - _smoothstep(float(bmin[1]) * 0.55, float(bmin[1]) * 0.34, y)) * (1.0 - _smoothstep(leg_z * 1.55, leg_z * 1.95, z))
        head_gate = (1.0 - _smoothstep(float(bmin[1]) * 0.72, float(bmin[1]) * 0.54, y)) * (1.0 - _smoothstep(leg_z * 1.55, leg_z * 1.95, z))
    else:
        neck_gate = (1.0 - _smoothstep(hy_neck - 0.06, hy_neck + 0.10, y)) * _smoothstep(leg_z * 0.78, leg_z * 1.12, z)
        head_gate = (1.0 - _smoothstep(hy_head - 0.02, hy_head + 0.12, y)) * _smoothstep(hz_neck - 0.04, hz_head + 0.02, z)

    w[:, bi["Spine_Chest"]] *= (1.0 - 0.85 * neck_gate)
    w[:, bi["Spine_Pelvis"]] *= (1.0 - neck_gate)
    w[:, bi["Neck"]] = np.maximum(w[:, bi["Neck"]], neck_gate * (1.0 - 0.85 * head_gate))
    w[:, bi["Head"]] = np.maximum(w[:, bi["Head"]], head_gate * 1.4)

    # Tail gate (rear!)
    tail_span = max(0.06, float(bmax[1]) - tail_y0)
    tail_gate = _smoothstep(tail_y0 - 0.05, tail_y0 + 0.08 * tail_span + 0.03, y)
    if arch in ("turtle", "quad_compact"):
        tail_gate *= (1.0 - _smoothstep(leg_z * 1.05, leg_z * 1.35, z))
    tail2_gate = _smoothstep(ty_mid - 0.04, ty_mid + 0.06, y) * tail_gate
    w[:, bi["Spine_Pelvis"]] *= (1.0 - 0.90 * tail_gate)
    w[:, bi["Spine_Chest"]] *= (1.0 - tail_gate)
    w[:, bi["Tail_1"]] = np.maximum(w[:, bi["Tail_1"]], tail_gate * (1.0 - 0.85 * tail2_gate) * 1.4)
    w[:, bi["Tail_2"]] = np.maximum(w[:, bi["Tail_2"]], tail2_gate * 1.8)

    # Legs (lower vertices cleanly separated by X sign and Y split around y_split!)
    leg_z_fade = 1.0 - _smoothstep(leg_z * 0.82, leg_z * 1.15, z)
    if arch == "bunny":
        # Bunny front paws sit tightly forward & low, hind haunches sit behind y_split
        leg_z_fade *= (1.0 - 0.9 * head_gate)
    mid_z = leg_z * 0.50
    for lbl, sx, sy in [("FL", 1.0, -1.0), ("FR", -1.0, -1.0), ("RL", 1.0, 1.0), ("RR", -1.0, 1.0)]:
        gx = _smoothstep(-0.025, 0.025, sx * x)
        gy = _smoothstep(-0.04, 0.04, sy * (y - y_split))
        g_leg = leg_z_fade * gx * gy * (1.0 - 0.92 * tail_gate)
        if arch == "turtle":
            # Exclude turtle head/snout protruding past front flipper y
            g_leg *= (1.0 - head_gate)
        low_f = 1.0 - _smoothstep(mid_z - 0.04, mid_z + 0.05, z)
        w *= (1.0 - 0.95 * g_leg[:, None])
        w[:, bi[f"Leg_{lbl}_Upper"]] += g_leg * (1.0 - low_f) * 2.2
        w[:, bi[f"Leg_{lbl}_Lower"]] += g_leg * low_f * 2.6

    if has_ears:
        eg = _smoothstep(ear_z - 0.05, ear_z + 0.04, z) * (1.0 - _smoothstep(y_split - 0.04, y_split + 0.12, y))
        el = eg * _smoothstep(-0.015, 0.015, x)
        er = eg * _smoothstep(-0.015, 0.015, -x)
        w[:, bi["Ear_L"]] += el * 3.0
        w[:, bi["Ear_R"]] += er * 3.0

    if has_canopy:
        cg = _smoothstep(canopy_z - 0.06, canopy_z + 0.09, z)
        w *= (1.0 - 0.92 * cg[:, None])
        w[:, bi["Canopy"]] += cg * 3.0
        w[:, bi["Spine_Chest"]] += cg * 0.25

    if has_crest:
        crg = _smoothstep(crest_z - 0.05, crest_z + 0.06, z) * (1.0 - _smoothstep(y_split - 0.05, y_split + 0.10, y))
        w[:, bi["Crest"]] += crg * 2.8

    _assign_weights_dict(mesh_obj, bnames, w)
    return arm, rr


def _build_kirin_winged(pet_id: str, mesh_obj: bpy.types.Object, co: np.ndarray, meta: Dict[str, object]) -> Tuple[bpy.types.Object, Dict[str, Matrix]]:
    """
    pet_t6_kirin_aureo normalized dims=[0.818, 1.000, 0.980], min_z=0.0, facing -Y:
      - Body torso: |x| <= 0.135 across z=[0..0.44]
      - Feet: FL(+0.079,-0.295), FR(-0.079,-0.295), RL(+0.064,+0.168), RR(-0.065,+0.164)
      - Head/neck/antlers: y < -0.15, z > 0.44, |x| < 0.18
      - Wings: attach at (+/-0.105, -0.06, 0.48), flare wide & high to (+/-0.405, +0.16, 0.96)
    """
    leg_z = 0.36
    lm = _quad_leg_landmarks(co, leg_z)
    bones: List[Tuple[str, Tuple[float, float, float], Tuple[float, float, float], Optional[str]]] = [
        ("Root", (0.0, -0.05, 0.0), (0.0, -0.05, 0.20), None),
        ("Spine_Pelvis", (0.0, 0.14, 0.40), (0.0, -0.04, 0.42), "Root"),
        ("Spine_Chest", (0.0, -0.04, 0.42), (0.0, -0.24, 0.46), "Spine_Pelvis"),
        ("Neck", (0.0, -0.24, 0.48), (0.0, -0.32, 0.64), "Spine_Chest"),
        ("Head", (0.0, -0.32, 0.64), (0.0, -0.45, 0.72), "Neck"),
        ("Tail_1", (0.0, 0.20, 0.34), (0.0, 0.32, 0.22), "Spine_Pelvis"),
        ("Tail_2", (0.0, 0.32, 0.22), (0.0, 0.46, 0.12), "Tail_1"),
        # 4 legs
        ("Leg_FL_Upper", lm["FL_top"], lm["FL_mid"], "Spine_Chest"),
        ("Leg_FL_Lower", lm["FL_mid"], lm["FL_bot"], "Leg_FL_Upper"),
        ("Leg_FR_Upper", lm["FR_top"], lm["FR_mid"], "Spine_Chest"),
        ("Leg_FR_Lower", lm["FR_mid"], lm["FR_bot"], "Leg_FR_Upper"),
        ("Leg_RL_Upper", lm["RL_top"], lm["RL_mid"], "Spine_Pelvis"),
        ("Leg_RL_Lower", lm["RL_mid"], lm["RL_bot"], "Leg_RL_Upper"),
        ("Leg_RR_Upper", lm["RR_top"], lm["RR_mid"], "Spine_Pelvis"),
        ("Leg_RR_Lower", lm["RR_mid"], lm["RR_bot"], "Leg_RR_Upper"),
        # Flapping golden wings (3 segments each!)
        ("Wing_L_1", (0.10, -0.08, 0.48), (0.21, -0.04, 0.62), "Spine_Chest"),
        ("Wing_L_2", (0.21, -0.04, 0.62), (0.31, 0.04, 0.78), "Wing_L_1"),
        ("Wing_L_3", (0.31, 0.04, 0.78), (0.40, 0.14, 0.94), "Wing_L_2"),
        ("Wing_R_1", (-0.10, -0.08, 0.48), (-0.21, -0.04, 0.62), "Spine_Chest"),
        ("Wing_R_2", (-0.21, -0.04, 0.62), (-0.31, 0.04, 0.78), "Wing_R_1"),
        ("Wing_R_3", (-0.31, 0.04, 0.78), (-0.40, 0.14, 0.94), "Wing_R_2"),
    ]
    arm, rr = _create_armature(pet_id, mesh_obj, bones)
    bnames = [b[0] for b in bones]
    bi = {n: i for i, n in enumerate(bnames)}
    x, y, z = co[:, 0], co[:, 1], co[:, 2]
    ax = np.abs(x)
    w = np.zeros((len(co), len(bnames)), dtype=np.float32)

    # Spine core
    chest_f = 1.0 - _smoothstep(-0.12, 0.06, y)
    w[:, bi["Spine_Chest"]] = chest_f
    w[:, bi["Spine_Pelvis"]] = 1.0 - chest_f

    # Wing isolation: strictly outside shoulder width AND behind front muzzle/chest gem (never grabs antlers!)
    # At z=0.45..0.60, torso is |x|<=0.125; wings emerge at |x|>=0.135; at high z>0.70 antlers stay y<-0.20, |x|<0.17.
    wing_z_gate = _smoothstep(0.41, 0.50, z)
    wing_x_gate = _smoothstep(0.115, 0.155, ax)
    # Also allow upper-back wing root feathers closer to midline if y > -0.02 and z > 0.56
    wing_high_back = _smoothstep(0.55, 0.64, z) * _smoothstep(-0.08, 0.06, y) * _smoothstep(0.065, 0.11, ax)
    wing_mask = np.clip(np.maximum(wing_z_gate * wing_x_gate, wing_high_back), 0.0, 1.0)
    # Explicitly protect narrow front antlers/face (y < -0.22 and |x| < 0.19)
    antler_guard = (1.0 - _smoothstep(-0.26, -0.14, y)) * (1.0 - _smoothstep(0.16, 0.21, ax))
    wing_mask *= (1.0 - antler_guard)

    # Wing radial parameter along (x, z) from shoulder (0.10, 0.48) to tip (0.40, 0.94)
    wt = np.clip(((ax - 0.11) / 0.28) * 0.60 + ((z - 0.47) / 0.45) * 0.40, 0.0, 1.0)
    w1_f = (1.0 - _smoothstep(0.28, 0.48, wt))
    w3_f = _smoothstep(0.62, 0.84, wt)
    w2_f = np.clip(1.0 - w1_f - w3_f, 0.0, 1.0)

    # Neck & Head (front & above chest, excluding wings)
    neck_g = (1.0 - _smoothstep(-0.22, -0.08, y)) * _smoothstep(0.40, 0.52, z) * (1.0 - wing_mask)
    head_g = (1.0 - _smoothstep(-0.28, -0.16, y)) * _smoothstep(0.56, 0.67, z) * (1.0 - wing_mask)
    w[:, bi["Spine_Chest"]] *= (1.0 - 0.88 * neck_g)
    w[:, bi["Spine_Pelvis"]] *= (1.0 - neck_g)
    w[:, bi["Neck"]] = neck_g * (1.0 - 0.85 * head_g) * 1.4
    w[:, bi["Head"]] = head_g * 1.8

    # Tail (behind pelvis y > 0.20, low z < 0.48)
    tail_g = _smoothstep(0.18, 0.26, y) * (1.0 - _smoothstep(0.38, 0.50, z)) * (1.0 - wing_mask)
    tail2_g = _smoothstep(0.31, 0.40, y) * tail_g
    w[:, bi["Spine_Pelvis"]] *= (1.0 - 0.95 * tail_g)
    w[:, bi["Tail_1"]] = tail_g * (1.0 - 0.85 * tail2_g) * 1.6
    w[:, bi["Tail_2"]] = tail2_g * 2.0

    # Legs (below z=0.38)
    leg_z_fade = 1.0 - _smoothstep(0.30, 0.40, z)
    y_split = -0.06
    for lbl, sx, sy in [("FL", 1.0, -1.0), ("FR", -1.0, -1.0), ("RL", 1.0, 1.0), ("RR", -1.0, 1.0)]:
        g = leg_z_fade * _smoothstep(-0.02, 0.02, sx * x) * _smoothstep(-0.04, 0.04, sy * (y - y_split)) * (1.0 - 0.95 * tail_g)
        low_f = 1.0 - _smoothstep(0.15, 0.23, z)
        w *= (1.0 - 0.96 * g[:, None])
        w[:, bi[f"Leg_{lbl}_Upper"]] += g * (1.0 - low_f) * 2.4
        w[:, bi[f"Leg_{lbl}_Lower"]] += g * low_f * 2.8

    # Apply Wings cleanly overriding torso/neck
    w *= (1.0 - 0.98 * wing_mask[:, None])
    wl = wing_mask * (x >= 0.0).astype(np.float32)
    wr = wing_mask * (x < 0.0).astype(np.float32)
    w[:, bi["Wing_L_1"]] += wl * w1_f * 3.0
    w[:, bi["Wing_L_2"]] += wl * w2_f * 3.0
    w[:, bi["Wing_L_3"]] += wl * w3_f * 3.0
    w[:, bi["Wing_R_1"]] += wr * w1_f * 3.0
    w[:, bi["Wing_R_2"]] += wr * w2_f * 3.0
    w[:, bi["Wing_R_3"]] += wr * w3_f * 3.0

    meta["wing_verts"] = int((wing_mask > 0.5).sum())
    _assign_weights_dict(mesh_obj, bnames, w)
    return arm, rr


def _build_hydra_3head(pet_id: str, mesh_obj: bpy.types.Object, co: np.ndarray, meta: Dict[str, object]) -> Tuple[bpy.types.Object, Dict[str, Matrix]]:
    leg_z = 0.26
    lm = _quad_leg_landmarks(co, leg_z)
    bones: List[Tuple[str, Tuple[float, float, float], Tuple[float, float, float], Optional[str]]] = [
        ("Root", (0.0, 0.0, 0.0), (0.0, 0.0, 0.16), None),
        ("Spine_Pelvis", (0.0, 0.16, 0.28), (0.0, -0.02, 0.34), "Root"),
        ("Spine_Chest", (0.0, -0.02, 0.34), (0.0, -0.18, 0.42), "Spine_Pelvis"),
        ("Tail_1", (0.0, 0.22, 0.22), (0.0, 0.36, 0.16), "Spine_Pelvis"),
        ("Tail_2", (0.0, 0.36, 0.16), (0.0, 0.49, 0.10), "Tail_1"),
        # 3 isolated necks/heads
        ("Neck_C", (0.0, -0.18, 0.46), (0.0, -0.28, 0.64), "Spine_Chest"),
        ("Head_C", (0.0, -0.28, 0.64), (0.0, -0.44, 0.80), "Neck_C"),
        ("Neck_L", (0.08, -0.16, 0.44), (0.19, -0.25, 0.60), "Spine_Chest"),
        ("Head_L", (0.19, -0.25, 0.60), (0.28, -0.36, 0.74), "Neck_L"),
        ("Neck_R", (-0.08, -0.16, 0.44), (-0.19, -0.25, 0.60), "Spine_Chest"),
        ("Head_R", (-0.19, -0.25, 0.60), (-0.28, -0.36, 0.74), "Neck_R"),
    ]
    for lbl, par in [("FL", "Spine_Chest"), ("FR", "Spine_Chest"), ("RL", "Spine_Pelvis"), ("RR", "Spine_Pelvis")]:
        bones.append((f"Leg_{lbl}_Upper", lm[lbl + "_top"], lm[lbl + "_mid"], par))
        bones.append((f"Leg_{lbl}_Lower", lm[lbl + "_mid"], lm[lbl + "_bot"], f"Leg_{lbl}_Upper"))

    arm, rr = _create_armature(pet_id, mesh_obj, bones)
    bnames = [b[0] for b in bones]
    bi = {n: i for i, n in enumerate(bnames)}
    x, y, z = co[:, 0], co[:, 1], co[:, 2]
    w = np.zeros((len(co), len(bnames)), dtype=np.float32)

    chest_f = 1.0 - _smoothstep(-0.06, 0.12, y)
    w[:, bi["Spine_Chest"]] = chest_f
    w[:, bi["Spine_Pelvis"]] = 1.0 - chest_f

    # Tail
    tg = _smoothstep(0.18, 0.28, y) * (1.0 - _smoothstep(0.32, 0.44, z))
    t2 = _smoothstep(0.32, 0.42, y) * tg
    w[:, bi["Spine_Pelvis"]] *= (1.0 - 0.92 * tg)
    w[:, bi["Tail_1"]] = tg * (1.0 - 0.85 * t2) * 1.6
    w[:, bi["Tail_2"]] = t2 * 2.0

    # Legs
    lg_z = 1.0 - _smoothstep(0.20, 0.30, z)
    for lbl, sx, sy in [("FL", 1.0, -1.0), ("FR", -1.0, -1.0), ("RL", 1.0, 1.0), ("RR", -1.0, 1.0)]:
        g = lg_z * _smoothstep(-0.02, 0.02, sx * x) * _smoothstep(-0.04, 0.04, sy * (y - 0.0)) * (1.0 - 0.92 * tg)
        low_f = 1.0 - _smoothstep(0.10, 0.17, z)
        w *= (1.0 - 0.94 * g[:, None])
        w[:, bi[f"Leg_{lbl}_Upper"]] += g * (1.0 - low_f) * 2.2
        w[:, bi[f"Leg_{lbl}_Lower"]] += g * low_f * 2.6

    # 3 isolated heads/necks: valley around |x| = 0.095 in front upper region
    hm = _smoothstep(0.38, 0.48, z) * (1.0 - _smoothstep(-0.04, 0.10, y))
    head_top = _smoothstep(0.56, 0.66, z)
    is_l = (x > 0.095).astype(np.float32)
    is_r = (x < -0.095).astype(np.float32)
    is_c = 1.0 - is_l - is_r
    w *= (1.0 - 0.97 * hm[:, None])
    for tag, m_side in [("C", is_c), ("L", is_l), ("R", is_r)]:
        w[:, bi[f"Neck_{tag}"]] += hm * m_side * (1.0 - 0.88 * head_top) * 2.8
        w[:, bi[f"Head_{tag}"]] += hm * m_side * head_top * 3.0

    meta["head_counts"] = {
        "L": int(((hm > 0.5) & (is_l > 0.5)).sum()),
        "C": int(((hm > 0.5) & (is_c > 0.5)).sum()),
        "R": int(((hm > 0.5) & (is_r > 0.5)).sum()),
    }
    _assign_weights_dict(mesh_obj, bnames, w)
    return arm, rr


def _build_leviathan_flipper(pet_id: str, mesh_obj: bpy.types.Object, co: np.ndarray, meta: Dict[str, object]) -> Tuple[bpy.types.Object, Dict[str, Matrix]]:
    bones = [
        ("Root", (0.0, 0.0, 0.0), (0.0, 0.0, 0.14), None),
        ("Spine_Pelvis", (0.0, 0.12, 0.22), (0.0, -0.06, 0.24), "Root"),
        ("Spine_Chest", (0.0, -0.06, 0.24), (0.0, -0.24, 0.26), "Spine_Pelvis"),
        ("Head", (0.0, -0.26, 0.26), (0.0, -0.46, 0.30), "Spine_Chest"),
        ("Tail_1", (0.0, 0.18, 0.18), (0.0, 0.33, 0.13), "Spine_Pelvis"),
        ("Tail_2", (0.0, 0.33, 0.13), (0.0, 0.49, 0.08), "Tail_1"),
        ("Flipper_L_1", (0.14, -0.06, 0.22), (0.26, -0.02, 0.19), "Spine_Chest"),
        ("Flipper_L_2", (0.26, -0.02, 0.19), (0.39, 0.04, 0.14), "Flipper_L_1"),
        ("Flipper_R_1", (-0.14, -0.06, 0.22), (-0.26, -0.02, 0.19), "Spine_Chest"),
        ("Flipper_R_2", (-0.26, -0.02, 0.19), (-0.39, 0.04, 0.14), "Flipper_R_1"),
        ("RearFin_L", (0.10, 0.22, 0.14), (0.21, 0.28, 0.08), "Spine_Pelvis"),
        ("RearFin_R", (-0.10, 0.22, 0.14), (-0.21, 0.28, 0.08), "Spine_Pelvis"),
    ]
    arm, rr = _create_armature(pet_id, mesh_obj, bones)
    bnames = [b[0] for b in bones]
    bi = {n: i for i, n in enumerate(bnames)}
    x, y, z = co[:, 0], co[:, 1], co[:, 2]
    ax = np.abs(x)
    w = np.zeros((len(co), len(bnames)), dtype=np.float32)

    chest_f = 1.0 - _smoothstep(-0.08, 0.08, y)
    w[:, bi["Spine_Chest"]] = chest_f
    w[:, bi["Spine_Pelvis"]] = 1.0 - chest_f
    hd = 1.0 - _smoothstep(-0.30, -0.16, y)
    w[:, bi["Head"]] = hd * 1.6
    tg = _smoothstep(0.16, 0.26, y) * (1.0 - _smoothstep(0.14, 0.20, ax))
    t2 = _smoothstep(0.31, 0.42, y) * tg
    w[:, bi["Tail_1"]] = tg * (1.0 - 0.85 * t2) * 1.6
    w[:, bi["Tail_2"]] = t2 * 2.2

    fg = _smoothstep(0.13, 0.18, ax) * (1.0 - _smoothstep(0.08, 0.20, y))
    f2 = _smoothstep(0.24, 0.31, ax) * fg
    w *= (1.0 - 0.96 * fg[:, None])
    w[:, bi["Flipper_L_1"]] += fg * (x >= 0.0) * (1.0 - 0.85 * f2) * 2.5
    w[:, bi["Flipper_L_2"]] += f2 * (x >= 0.0) * 3.0
    w[:, bi["Flipper_R_1"]] += fg * (x < 0.0) * (1.0 - 0.85 * f2) * 2.5
    w[:, bi["Flipper_R_2"]] += f2 * (x < 0.0) * 3.0

    rfg = _smoothstep(0.10, 0.15, ax) * _smoothstep(0.12, 0.22, y) * (1.0 - _smoothstep(0.34, 0.42, y))
    w *= (1.0 - 0.92 * rfg[:, None])
    w[:, bi["RearFin_L"]] += rfg * (x >= 0.0) * 2.6
    w[:, bi["RearFin_R"]] += rfg * (x < 0.0) * 2.6

    _assign_weights_dict(mesh_obj, bnames, w)
    return arm, rr


def _build_serpent_eel(pet_id: str, mesh_obj: bpy.types.Object, co: np.ndarray, meta: Dict[str, object]) -> Tuple[bpy.types.Object, Dict[str, Matrix]]:
    """7-segment curved ribbon chain along actual medial centerline from Head (-Y) to Tail (+Y)."""
    n_seg = 7
    ys = np.linspace(-0.48, 0.48, n_seg + 1)
    pts: List[Tuple[float, float, float]] = []
    for yk in ys:
        band = co[np.abs(co[:, 1] - yk) < 0.12]
        if len(band) < 5:
            band = co
        pts.append((float(band[:, 0].mean()), float(yk), float(band[:, 2].mean())))

    bones: List[Tuple[str, Tuple[float, float, float], Tuple[float, float, float], Optional[str]]] = [
        ("Root", (0.0, 0.0, 0.0), (0.0, 0.0, 0.18), None),
    ]
    seg_names = ["Head", "Body_1", "Body_2", "Body_3", "Body_4", "Body_5", "Tail_Tip"]
    prev = "Root"
    for i, nm in enumerate(seg_names):
        bones.append((nm, pts[i], pts[i + 1], prev))
        prev = nm

    arm, rr = _create_armature(pet_id, mesh_obj, bones)
    bnames = [b[0] for b in bones]
    bi = {n: i for i, n in enumerate(bnames)}
    w = np.zeros((len(co), len(bnames)), dtype=np.float32)

    # Smooth Gaussian blend along Y centerline
    centers_y = np.array([0.5 * (pts[i][1] + pts[i + 1][1]) for i in range(n_seg)], dtype=np.float32)
    dy = co[:, 1:2] - centers_y[None, :]
    g = np.exp(-0.5 * (dy / 0.115) ** 2)
    for i, nm in enumerate(seg_names):
        w[:, bi[nm]] = g[:, i]
    _assign_weights_dict(mesh_obj, bnames, w)
    return arm, rr


def _build_nautilus(pet_id: str, mesh_obj: bpy.types.Object, co: np.ndarray, meta: Dict[str, object]) -> Tuple[bpy.types.Object, Dict[str, Matrix]]:
    bones = [
        ("Root", (0.0, 0.0, 0.0), (0.0, 0.0, 0.18), None),
        ("Shell", (0.0, 0.12, 0.56), (0.0, 0.12, 0.94), "Root"),
        ("Head_Hood", (0.0, -0.06, 0.44), (0.0, -0.24, 0.48), "Shell"),
        ("Tent_FL_1", (0.08, -0.14, 0.36), (0.11, -0.26, 0.20), "Head_Hood"),
        ("Tent_FL_2", (0.11, -0.26, 0.20), (0.14, -0.38, 0.06), "Tent_FL_1"),
        ("Tent_FR_1", (-0.08, -0.14, 0.36), (-0.11, -0.26, 0.20), "Head_Hood"),
        ("Tent_FR_2", (-0.11, -0.26, 0.20), (-0.14, -0.38, 0.06), "Tent_FR_1"),
        ("Tent_RL_1", (0.07, 0.04, 0.34), (0.10, 0.14, 0.18), "Head_Hood"),
        ("Tent_RL_2", (0.10, 0.14, 0.18), (0.13, 0.22, 0.05), "Tent_RL_1"),
        ("Tent_RR_1", (-0.07, 0.04, 0.34), (-0.10, 0.14, 0.18), "Head_Hood"),
        ("Tent_RR_2", (-0.10, 0.14, 0.18), (-0.13, 0.22, 0.05), "Tent_RR_1"),
    ]
    arm, rr = _create_armature(pet_id, mesh_obj, bones)
    bnames = [b[0] for b in bones]
    bi = {n: i for i, n in enumerate(bnames)}
    x, y, z = co[:, 0], co[:, 1], co[:, 2]
    w = np.zeros((len(co), len(bnames)), dtype=np.float32)

    tent_g = 1.0 - _smoothstep(0.36, 0.50, z)
    hood_g = (1.0 - _smoothstep(-0.08, 0.08, y)) * _smoothstep(0.34, 0.44, z) * (1.0 - _smoothstep(0.56, 0.68, z))
    w[:, bi["Shell"]] = 1.0 - 0.90 * tent_g - 0.60 * hood_g
    w[:, bi["Head_Hood"]] = hood_g * 1.4

    t_low = 1.0 - _smoothstep(0.16, 0.28, z)
    for lbl, sx, sy in [("FL", 1.0, -1.0), ("FR", -1.0, -1.0), ("RL", 1.0, 1.0), ("RR", -1.0, 1.0)]:
        g = tent_g * _smoothstep(-0.03, 0.03, sx * x) * _smoothstep(-0.04, 0.04, sy * (y + 0.05))
        w[:, bi[f"Tent_{lbl}_1"]] += g * (1.0 - 0.85 * t_low) * 2.5
        w[:, bi[f"Tent_{lbl}_2"]] += g * t_low * 3.0

    _assign_weights_dict(mesh_obj, bnames, w)
    return arm, rr


def _build_relic_sextant(pet_id: str, mesh_obj: bpy.types.Object, co: np.ndarray, meta: Dict[str, object]) -> Tuple[bpy.types.Object, Dict[str, Matrix]]:
    bones = [
        ("Root", (0.0, 0.0, 0.0), (0.0, 0.0, 0.20), None),
        ("Core", (0.0, 0.0, 0.46), (0.0, 0.0, 0.68), "Root"),
        ("Ring_L", (0.12, 0.0, 0.46), (0.33, 0.0, 0.46), "Core"),
        ("Ring_R", (-0.12, 0.0, 0.46), (-0.33, 0.0, 0.46), "Core"),
        ("Crest_Top", (0.0, 0.0, 0.64), (0.0, 0.0, 0.96), "Core"),
        ("Pendulum", (0.0, 0.0, 0.30), (0.0, 0.0, 0.05), "Core"),
    ]
    arm, rr = _create_armature(pet_id, mesh_obj, bones)
    bnames = [b[0] for b in bones]
    bi = {n: i for i, n in enumerate(bnames)}
    x, z = co[:, 0], co[:, 2]
    w = np.zeros((len(co), len(bnames)), dtype=np.float32)

    w[:, bi["Core"]] = 1.0
    rl = _smoothstep(0.11, 0.22, x)
    rr_g = _smoothstep(0.11, 0.22, -x)
    top_g = _smoothstep(0.62, 0.74, z)
    bot_g = 1.0 - _smoothstep(0.20, 0.34, z)
    w[:, bi["Ring_L"]] = rl * 2.2
    w[:, bi["Ring_R"]] = rr_g * 2.2
    w[:, bi["Crest_Top"]] = top_g * 2.2
    w[:, bi["Pendulum"]] = bot_g * (1.0 - 0.5 * (rl + rr_g)) * 2.4
    w[:, bi["Core"]] *= np.clip(1.0 - 0.85 * np.maximum.reduce([rl, rr_g, top_g, bot_g]), 0.05, 1.0)
    _assign_weights_dict(mesh_obj, bnames, w)
    return arm, rr


def _build_chalice_stag(pet_id: str, mesh_obj: bpy.types.Object, co: np.ndarray, meta: Dict[str, object]) -> Tuple[bpy.types.Object, Dict[str, Matrix]]:
    leg_z = 0.38
    lm = _quad_leg_landmarks(co, leg_z)
    bones = [
        ("Root", (0.0, 0.0, 0.0), (0.0, 0.0, 0.16), None),
        ("Spine_Pelvis", (0.0, 0.14, 0.42), (0.0, -0.02, 0.46), "Root"),
        ("Spine_Chest", (0.0, -0.02, 0.46), (0.0, -0.16, 0.54), "Spine_Pelvis"),
        ("Neck", (0.0, -0.16, 0.54), (0.0, -0.20, 0.70), "Spine_Chest"),
        ("Chalice_Head", (0.0, -0.20, 0.70), (0.0, -0.22, 0.94), "Neck"),
        ("Petal_L", (0.08, -0.20, 0.72), (0.26, -0.20, 0.92), "Chalice_Head"),
        ("Petal_R", (-0.08, -0.20, 0.72), (-0.26, -0.20, 0.92), "Chalice_Head"),
        ("Tail_1", (0.0, 0.20, 0.38), (0.0, 0.42, 0.28), "Spine_Pelvis"),
    ]
    for lbl, par in [("FL", "Spine_Chest"), ("FR", "Spine_Chest"), ("RL", "Spine_Pelvis"), ("RR", "Spine_Pelvis")]:
        bones.append((f"Leg_{lbl}_Upper", lm[lbl + "_top"], lm[lbl + "_mid"], par))
        bones.append((f"Leg_{lbl}_Lower", lm[lbl + "_mid"], lm[lbl + "_bot"], f"Leg_{lbl}_Upper"))

    arm, rr = _create_armature(pet_id, mesh_obj, bones)
    bnames = [b[0] for b in bones]
    bi = {n: i for i, n in enumerate(bnames)}
    x, y, z = co[:, 0], co[:, 1], co[:, 2]
    w = np.zeros((len(co), len(bnames)), dtype=np.float32)

    chest_f = 1.0 - _smoothstep(-0.08, 0.08, y)
    w[:, bi["Spine_Chest"]] = chest_f
    w[:, bi["Spine_Pelvis"]] = 1.0 - chest_f

    neck_g = _smoothstep(0.50, 0.62, z)
    chal_g = _smoothstep(0.64, 0.76, z)
    w *= (1.0 - 0.94 * neck_g[:, None])
    w[:, bi["Neck"]] += neck_g * (1.0 - 0.85 * chal_g) * 2.4
    w[:, bi["Chalice_Head"]] += chal_g * 2.2
    pl = chal_g * _smoothstep(0.08, 0.16, x)
    pr = chal_g * _smoothstep(0.08, 0.16, -x)
    w[:, bi["Petal_L"]] += pl * 2.8
    w[:, bi["Petal_R"]] += pr * 2.8

    tg = _smoothstep(0.18, 0.28, y) * (1.0 - _smoothstep(0.46, 0.56, z))
    w[:, bi["Tail_1"]] += tg * 2.2

    lg_z = 1.0 - _smoothstep(0.32, 0.42, z)
    for lbl, sx, sy in [("FL", 1.0, -1.0), ("FR", -1.0, -1.0), ("RL", 1.0, 1.0), ("RR", -1.0, 1.0)]:
        g = lg_z * _smoothstep(-0.02, 0.02, sx * x) * _smoothstep(-0.04, 0.04, sy * (y - 0.0)) * (1.0 - 0.90 * tg)
        low_f = 1.0 - _smoothstep(0.16, 0.24, z)
        w *= (1.0 - 0.95 * g[:, None])
        w[:, bi[f"Leg_{lbl}_Upper"]] += g * (1.0 - low_f) * 2.4
        w[:, bi[f"Leg_{lbl}_Lower"]] += g * low_f * 2.8

    _assign_weights_dict(mesh_obj, bnames, w)
    return arm, rr


def _build_twin_figures(pet_id: str, mesh_obj: bpy.types.Object, co: np.ndarray, meta: Dict[str, object]) -> Tuple[bpy.types.Object, Dict[str, Matrix]]:
    bones = [
        ("Root", (0.0, 0.0, 0.0), (0.0, 0.0, 0.16), None),
        ("Twin_L", (0.14, 0.0, 0.44), (0.16, 0.0, 0.64), "Root"),
        ("Twin_L_Top", (0.16, 0.0, 0.64), (0.18, 0.0, 0.96), "Twin_L"),
        ("Twin_L_Tail", (0.13, 0.0, 0.36), (0.11, 0.0, 0.06), "Twin_L"),
        ("Twin_R", (-0.14, 0.0, 0.44), (-0.16, 0.0, 0.64), "Root"),
        ("Twin_R_Top", (-0.16, 0.0, 0.64), (-0.18, 0.0, 0.96), "Twin_R"),
        ("Twin_R_Tail", (-0.13, 0.0, 0.36), (-0.11, 0.0, 0.06), "Twin_R"),
    ]
    arm, rr = _create_armature(pet_id, mesh_obj, bones)
    bnames = [b[0] for b in bones]
    bi = {n: i for i, n in enumerate(bnames)}
    x, z = co[:, 0], co[:, 2]
    w = np.zeros((len(co), len(bnames)), dtype=np.float32)

    is_l = _smoothstep(-0.075, 0.075, x)
    is_r = 1.0 - is_l
    top_g = _smoothstep(0.58, 0.72, z)
    bot_g = 1.0 - _smoothstep(0.24, 0.40, z)
    mid_g = np.clip(1.0 - top_g - bot_g, 0.0, 1.0)
    w[:, bi["Twin_L"]] = is_l * mid_g
    w[:, bi["Twin_L_Top"]] = is_l * top_g
    w[:, bi["Twin_L_Tail"]] = is_l * bot_g
    w[:, bi["Twin_R"]] = is_r * mid_g
    w[:, bi["Twin_R_Top"]] = is_r * top_g
    w[:, bi["Twin_R_Tail"]] = is_r * bot_g
    _assign_weights_dict(mesh_obj, bnames, w)
    return arm, rr


def _build_lotus_flower(pet_id: str, mesh_obj: bpy.types.Object, co: np.ndarray, meta: Dict[str, object]) -> Tuple[bpy.types.Object, Dict[str, Matrix]]:
    n_pet = 6
    bones: List[Tuple[str, Tuple[float, float, float], Tuple[float, float, float], Optional[str]]] = [
        ("Root", (0.0, 0.0, 0.0), (0.0, 0.0, 0.16), None),
        ("Core_Pistil", (0.0, 0.0, 0.30), (0.0, 0.0, 0.88), "Root"),
    ]
    petal_angles = [i * (2.0 * math.pi / n_pet) for i in range(n_pet)]
    for i, ang in enumerate(petal_angles):
        ca, sa = math.cos(ang), math.sin(ang)
        bones.append((f"Petal_{i}", (0.10 * ca, 0.10 * sa, 0.38), (0.34 * ca, 0.34 * sa, 0.66), "Core_Pistil"))

    arm, rr = _create_armature(pet_id, mesh_obj, bones)
    bnames = [b[0] for b in bones]
    bi = {n: i for i, n in enumerate(bnames)}
    x, y, z = co[:, 0], co[:, 1], co[:, 2]
    r = np.sqrt(x * x + y * y)
    ang_v = np.arctan2(y, x)
    w = np.zeros((len(co), len(bnames)), dtype=np.float32)

    pet_gate = _smoothstep(0.11, 0.22, r) * _smoothstep(0.18, 0.30, z)
    w[:, bi["Core_Pistil"]] = 1.0 - 0.90 * pet_gate
    for i, ang in enumerate(petal_angles):
        da = np.abs(np.arctan2(np.sin(ang_v - ang), np.cos(ang_v - ang)))
        sec = np.exp(-0.5 * (da / 0.42) ** 2)
        w[:, bi[f"Petal_{i}"]] = pet_gate * sec * 2.5

    meta["petal_angles"] = petal_angles
    _assign_weights_dict(mesh_obj, bnames, w)
    return arm, rr


# ---------------------------------------------------------------------------
# Animation Pose Evaluator (armature-space Euler converted cleanly to bone local!)
# ---------------------------------------------------------------------------


def _set_rot_arm(pb: bpy.types.PoseBone, rest_rot: Matrix, rx_deg: float, ry_deg: float, rz_deg: float) -> None:
    if rx_deg == 0.0 and ry_deg == 0.0 and rz_deg == 0.0:
        pb.rotation_euler = (0.0, 0.0, 0.0)
        return
    r_arm = Euler((math.radians(rx_deg), math.radians(ry_deg), math.radians(rz_deg)), "XYZ").to_matrix()
    r_loc = rest_rot.inverted() @ r_arm @ rest_rot
    pb.rotation_euler = r_loc.to_euler("XYZ")


def _set_loc_arm(pb: bpy.types.PoseBone, rest_rot: Matrix, dx: float, dy: float, dz: float) -> None:
    if dx == 0.0 and dy == 0.0 and dz == 0.0:
        pb.location = (0.0, 0.0, 0.0)
        return
    pb.location = rest_rot.inverted() @ Vector((dx, dy, dz))


def _reset_pose(pb_map: Dict[str, bpy.types.PoseBone]) -> None:
    for pb in pb_map.values():
        pb.rotation_mode = "XYZ"
        pb.location = (0.0, 0.0, 0.0)
        pb.rotation_euler = (0.0, 0.0, 0.0)
        pb.scale = (1.0, 1.0, 1.0)


def _action_env(u: float, p0: float = 0.0, p1: float = 0.25, p2: float = 0.72, p3: float = 1.0) -> float:
    """Smooth bump 0 -> 1 -> 1 -> 0 across one-shot Action clip."""
    if u <= p0 or u >= p3:
        return 0.0
    if u < p1:
        t = (u - p0) / max(1e-6, p1 - p0)
        return 0.5 - 0.5 * math.cos(math.pi * t)
    if u <= p2:
        return 1.0
    t = (u - p2) / max(1e-6, p3 - p2)
    return 0.5 + 0.5 * math.cos(math.pi * t)


def apply_pet_pose(
    arch: str,
    clip: str,
    u: float,
    pb: Dict[str, bpy.types.PoseBone],
    rr: Dict[str, Matrix],
    meta: Dict[str, object],
) -> None:
    _reset_pose(pb)
    tau = 2.0 * math.pi * u
    s1 = math.sin(tau)
    c1 = math.cos(tau)
    s2 = math.sin(2.0 * tau)
    c2 = math.cos(2.0 * tau)

    def rot(name: str, rx: float, ry: float, rz: float) -> None:
        if name in pb:
            _set_rot_arm(pb[name], rr[name], rx, ry, rz)

    def loc(name: str, dx: float, dy: float, dz: float) -> None:
        if name in pb:
            _set_loc_arm(pb[name], rr[name], dx, dy, dz)

    def scl(name: str, sx: float, sy: float, sz: float) -> None:
        if name in pb:
            pb[name].scale = (sx, sy, sz)

    if arch == "kirin_winged":
        if clip == "Idle":
            loc("Root", 0.0, 0.0, 0.012 * s2)
            rot("Spine_Chest", 3.5 * s1, 0.0, 0.0)
            rot("Neck", 5.0 * s1, 0.0, 4.0 * math.sin(tau + 0.6))
            rot("Head", -4.0 * s1, 3.0 * c1, 8.0 * s1)
            rot("Tail_1", 6.0 * s2, 0.0, 14.0 * s1)
            rot("Tail_2", 8.0 * c2, 0.0, 20.0 * math.sin(tau - 0.6))
            # Visible flapping golden wings (+/-24 deg + distal lag!)
            fl = 24.0 * s2
            fl2 = 16.0 * math.sin(2.0 * tau - 0.7)
            fl3 = 14.0 * math.sin(2.0 * tau - 1.3)
            rot("Wing_L_1", 4.0 * s2, fl, -3.0 * c2)
            rot("Wing_L_2", 2.0 * s2, fl2, 0.0)
            rot("Wing_L_3", 0.0, fl3, 0.0)
            rot("Wing_R_1", 4.0 * s2, -fl, 3.0 * c2)
            rot("Wing_R_2", 2.0 * s2, -fl2, 0.0)
            rot("Wing_R_3", 0.0, -fl3, 0.0)
        elif clip == "Walk":
            loc("Root", 0.0, 0.0, 0.028 * abs(s1) - 0.012)
            rot("Spine_Pelvis", 4.5 * s2, 2.5 * s1, 3.5 * s1)
            rot("Spine_Chest", -4.0 * s2, -2.5 * s1, -3.5 * s1)
            rot("Neck", 7.0 * s2, 0.0, 4.0 * s1)
            rot("Head", -6.0 * s2, 0.0, -4.0 * s1)
            rot("Tail_1", 8.0 * s2, 0.0, 18.0 * s1)
            rot("Tail_2", 10.0 * c2, 0.0, 24.0 * math.sin(tau - 0.6))
            # Diagonal trot (FL+RR vs FR+RL)
            for lbl, ph in [("FL", 0.0), ("RR", 0.0), ("FR", math.pi), ("RL", math.pi)]:
                sp = math.sin(tau + ph)
                lift = max(0.0, math.cos(tau + ph))
                rot(f"Leg_{lbl}_Upper", 26.0 * sp, 0.0, 0.0)
                rot(f"Leg_{lbl}_Lower", -28.0 * lift, 0.0, 0.0)
            # Wide golden wingbeats (+/-36 deg)
            fl = 36.0 * s1
            fl2 = 24.0 * math.sin(tau - 0.7)
            fl3 = 18.0 * math.sin(tau - 1.3)
            rot("Wing_L_1", 6.0 * s1, fl, -5.0 * c1)
            rot("Wing_L_2", 4.0 * s1, fl2, 0.0)
            rot("Wing_L_3", 0.0, fl3, 0.0)
            rot("Wing_R_1", 6.0 * s1, -fl, 5.0 * c1)
            rot("Wing_R_2", 4.0 * s1, -fl2, 0.0)
            rot("Wing_R_3", 0.0, -fl3, 0.0)
        elif clip == "Run":
            loc("Root", 0.0, 0.0, 0.055 * (0.5 - 0.5 * c1))
            rot("Spine_Pelvis", 12.0 * s1, 0.0, 0.0)
            rot("Spine_Chest", -11.0 * s1, 0.0, 0.0)
            rot("Neck", 12.0 * s1, 0.0, 0.0)
            rot("Head", -10.0 * s1, 0.0, 0.0)
            rot("Tail_1", 16.0 * s1, 0.0, 14.0 * s1)
            rot("Tail_2", 18.0 * c1, 0.0, 18.0 * c1)
            # Gallop bound (front pair vs hind pair!)
            for lbl, ph in [("FL", 0.0), ("FR", 0.25), ("RL", math.pi), ("RR", math.pi + 0.25)]:
                sp = math.sin(tau + ph)
                lift = max(0.0, math.cos(tau + ph))
                rot(f"Leg_{lbl}_Upper", 36.0 * sp, 0.0, 0.0)
                rot(f"Leg_{lbl}_Lower", -38.0 * lift, 0.0, 0.0)
            # Rapid soaring wingbeats (+/-44 deg)
            fl = 44.0 * s1
            fl2 = 28.0 * math.sin(tau - 0.65)
            fl3 = 22.0 * math.sin(tau - 1.2)
            rot("Wing_L_1", 10.0 * s1, fl, -8.0 * c1)
            rot("Wing_L_2", 6.0 * s1, fl2, 0.0)
            rot("Wing_L_3", 0.0, fl3, 0.0)
            rot("Wing_R_1", 10.0 * s1, -fl, 8.0 * c1)
            rot("Wing_R_2", 6.0 * s1, -fl2, 0.0)
            rot("Wing_R_3", 0.0, -fl3, 0.0)
        else:  # Action: majestic rear-up + celestial wing flare
            e = _action_env(u, 0.0, 0.28, 0.66, 1.0)
            w_flap = math.sin(2.0 * math.pi * u) * e
            loc("Root", 0.0, 0.0, 0.095 * e)
            rot("Spine_Pelvis", -16.0 * e, 0.0, 0.0)
            rot("Spine_Chest", -14.0 * e, 0.0, 0.0)
            rot("Neck", -10.0 * e, 0.0, 8.0 * w_flap)
            rot("Head", 18.0 * e, 0.0, 12.0 * w_flap)
            rot("Tail_1", 18.0 * e, 0.0, 22.0 * w_flap)
            rot("Tail_2", 14.0 * e, 0.0, 26.0 * w_flap)
            rot("Leg_FL_Upper", -34.0 * e, 0.0, 0.0)
            rot("Leg_FL_Lower", 40.0 * e, 0.0, 0.0)
            rot("Leg_FR_Upper", -34.0 * e, 0.0, 0.0)
            rot("Leg_FR_Lower", 40.0 * e, 0.0, 0.0)
            rot("Leg_RL_Upper", 18.0 * e, 0.0, 0.0)
            rot("Leg_RR_Upper", 18.0 * e, 0.0, 0.0)
            fl = -34.0 * e - 14.0 * w_flap
            rot("Wing_L_1", -8.0 * e, fl, -10.0 * e)
            rot("Wing_L_2", 0.0, -18.0 * e, 0.0)
            rot("Wing_L_3", 0.0, -12.0 * e, 0.0)
            rot("Wing_R_1", -8.0 * e, -fl, 10.0 * e)
            rot("Wing_R_2", 0.0, 18.0 * e, 0.0)
            rot("Wing_R_3", 0.0, 12.0 * e, 0.0)
        return

    if arch == "hydra_3head":
        if clip == "Idle":
            loc("Root", 0.0, 0.0, 0.014 * s2)
            rot("Spine_Chest", 4.0 * s1, 0.0, 0.0)
            rot("Tail_1", 4.0 * s2, 0.0, 16.0 * s1)
            rot("Tail_2", 6.0 * c2, 0.0, 22.0 * math.sin(tau - 0.6))
            # 3 independent bobbing heads!
            rot("Neck_C", 8.0 * s1, 0.0, 6.0 * c1)
            rot("Head_C", -8.0 * s1, 4.0 * s1, 10.0 * math.sin(tau + 0.5))
            rot("Neck_L", 10.0 * math.sin(tau + 1.8), 0.0, -9.0 * s1)
            rot("Head_L", -9.0 * math.sin(tau + 2.3), 5.0 * c1, -12.0 * s1)
            rot("Neck_R", 10.0 * math.sin(tau + 3.9), 0.0, 9.0 * s1)
            rot("Head_R", -9.0 * math.sin(tau + 4.4), -5.0 * c1, 12.0 * s1)
        elif clip == "Walk":
            loc("Root", 0.0, 0.0, 0.025 * abs(s1) - 0.01)
            rot("Spine_Pelvis", 4.0 * s2, 3.0 * s1, 5.0 * s1)
            rot("Spine_Chest", -4.0 * s2, -3.0 * s1, -5.0 * s1)
            rot("Tail_1", 6.0 * s2, 0.0, 20.0 * s1)
            rot("Tail_2", 8.0 * c2, 0.0, 26.0 * math.sin(tau - 0.6))
            for lbl, ph in [("FL", 0.0), ("RR", 0.0), ("FR", math.pi), ("RL", math.pi)]:
                sp = math.sin(tau + ph)
                lift = max(0.0, math.cos(tau + ph))
                rot(f"Leg_{lbl}_Upper", 26.0 * sp, 0.0, 0.0)
                rot(f"Leg_{lbl}_Lower", -26.0 * lift, 0.0, 0.0)
            for tag, ph, yw in [("C", 0.0, 8.0), ("L", 2.1, -12.0), ("R", 4.2, 12.0)]:
                rot(f"Neck_{tag}", 11.0 * math.sin(tau + ph), 0.0, yw * math.cos(tau + ph))
                rot(f"Head_{tag}", -9.0 * math.sin(tau + ph), 0.0, yw * math.sin(tau + ph))
        elif clip == "Run":
            loc("Root", 0.0, 0.0, 0.048 * (0.5 - 0.5 * c1))
            rot("Spine_Pelvis", 10.0 * s1, 0.0, 6.0 * s1)
            rot("Spine_Chest", -10.0 * s1, 0.0, -6.0 * s1)
            rot("Tail_1", 12.0 * s1, 0.0, 22.0 * s1)
            rot("Tail_2", 14.0 * c1, 0.0, 28.0 * c1)
            for lbl, ph in [("FL", 0.0), ("FR", 0.2), ("RL", math.pi), ("RR", math.pi + 0.2)]:
                sp = math.sin(tau + ph)
                lift = max(0.0, math.cos(tau + ph))
                rot(f"Leg_{lbl}_Upper", 34.0 * sp, 0.0, 0.0)
                rot(f"Leg_{lbl}_Lower", -34.0 * lift, 0.0, 0.0)
            for tag, ph in [("C", 0.0), ("L", 1.7), ("R", 3.4)]:
                rot(f"Neck_{tag}", 16.0 * math.sin(tau + ph), 0.0, 10.0 * math.cos(tau + ph))
                rot(f"Head_{tag}", -14.0 * math.sin(tau + ph), 0.0, 12.0 * math.sin(tau + ph))
        else:  # 3-head roar!
            e = _action_env(u, 0.0, 0.25, 0.70, 1.0)
            w_r = math.sin(3.0 * math.pi * u) * e
            loc("Root", 0.0, 0.0, 0.04 * e)
            rot("Spine_Chest", -14.0 * e, 0.0, 0.0)
            rot("Tail_1", 16.0 * e, 0.0, 24.0 * w_r)
            rot("Tail_2", 14.0 * e, 0.0, 26.0 * w_r)
            rot("Neck_C", -22.0 * e, 0.0, 6.0 * w_r)
            rot("Head_C", -18.0 * e, 0.0, 10.0 * w_r)
            rot("Neck_L", -18.0 * e, -12.0 * e, -24.0 * e)
            rot("Head_L", -15.0 * e, 0.0, -14.0 * e + 8.0 * w_r)
            rot("Neck_R", -18.0 * e, 12.0 * e, 24.0 * e)
            rot("Head_R", -15.0 * e, 0.0, 14.0 * e - 8.0 * w_r)
        return

    if arch == "leviathan_flipper":
        if clip == "Idle":
            loc("Root", 0.0, 0.0, 0.014 * s1)
            rot("Spine_Chest", 3.5 * s1, 0.0, 0.0)
            rot("Head", -4.0 * s1, 0.0, 9.0 * s1)
            rot("Tail_1", 0.0, 0.0, 14.0 * s1)
            rot("Tail_2", 0.0, 0.0, 20.0 * math.sin(tau - 0.7))
            fl = 18.0 * s1
            rot("Flipper_L_1", 6.0 * c1, fl, 0.0)
            rot("Flipper_L_2", 0.0, 14.0 * math.sin(tau - 0.6), 0.0)
            rot("Flipper_R_1", 6.0 * c1, -fl, 0.0)
            rot("Flipper_R_2", 0.0, -14.0 * math.sin(tau - 0.6), 0.0)
        elif clip == "Walk":
            loc("Root", 0.0, 0.0, 0.025 * s1)
            rot("Spine_Pelvis", 4.0 * s1, 4.0 * s1, 6.0 * s1)
            rot("Spine_Chest", -4.0 * s1, -4.0 * s1, -5.0 * s1)
            rot("Head", -5.0 * s1, 0.0, 12.0 * c1)
            rot("Tail_1", 4.0 * s1, 0.0, 20.0 * s1)
            rot("Tail_2", 0.0, 0.0, 28.0 * math.sin(tau - 0.7))
            fl = 30.0 * s1
            rot("Flipper_L_1", 12.0 * c1, fl, 10.0 * c1)
            rot("Flipper_L_2", 0.0, 20.0 * math.sin(tau - 0.6), 0.0)
            rot("Flipper_R_1", 12.0 * c1, -fl, -10.0 * c1)
            rot("Flipper_R_2", 0.0, -20.0 * math.sin(tau - 0.6), 0.0)
            rot("RearFin_L", 16.0 * s1, 12.0 * c1, 0.0)
            rot("RearFin_R", -16.0 * s1, 12.0 * c1, 0.0)
        elif clip == "Run":
            loc("Root", 0.0, 0.0, 0.042 * s1)
            rot("Spine_Pelvis", 7.0 * s1, 0.0, 8.0 * s1)
            rot("Spine_Chest", -7.0 * s1, 0.0, -7.0 * s1)
            rot("Head", -8.0 * s1, 0.0, 12.0 * s1)
            rot("Tail_1", 8.0 * s1, 0.0, 28.0 * s1)
            rot("Tail_2", 0.0, 0.0, 34.0 * math.sin(tau - 0.6))
            fl = 38.0 * s1
            rot("Flipper_L_1", 16.0 * c1, fl, 14.0 * c1)
            rot("Flipper_L_2", 0.0, 24.0 * math.sin(tau - 0.6), 0.0)
            rot("Flipper_R_1", 16.0 * c1, -fl, -14.0 * c1)
            rot("Flipper_R_2", 0.0, -24.0 * math.sin(tau - 0.6), 0.0)
            rot("RearFin_L", 22.0 * s1, 16.0 * c1, 0.0)
            rot("RearFin_R", -22.0 * s1, 16.0 * c1, 0.0)
        else:
            e = _action_env(u, 0.0, 0.25, 0.68, 1.0)
            ww = math.sin(4.0 * math.pi * u) * e
            loc("Root", 0.0, 0.0, 0.08 * e)
            rot("Spine_Chest", -14.0 * e, 0.0, 0.0)
            rot("Head", -12.0 * e, 0.0, 16.0 * ww)
            rot("Tail_1", 12.0 * e, 0.0, 24.0 * ww)
            rot("Tail_2", 0.0, 0.0, 28.0 * ww)
            rot("Flipper_L_1", 10.0 * e, 42.0 * e - 18.0 * ww, 0.0)
            rot("Flipper_L_2", 0.0, 20.0 * e, 0.0)
            rot("Flipper_R_1", 10.0 * e, -42.0 * e + 18.0 * ww, 0.0)
            rot("Flipper_R_2", 0.0, -20.0 * e, 0.0)
        return

    if arch == "serpent_eel":
        seg_names = ["Head", "Body_1", "Body_2", "Body_3", "Body_4", "Body_5", "Tail_Tip"]
        if clip == "Idle":
            loc("Root", 0.015 * s1, 0.0, 0.024 * s1)
            for i, nm in enumerate(seg_names):
                ph = tau - i * 0.72
                rot(nm, 5.0 * math.cos(ph), 0.0, (10.0 + 2.5 * i) * math.sin(ph))
        elif clip == "Walk":
            loc("Root", 0.022 * s1, 0.0, 0.032 * s2)
            for i, nm in enumerate(seg_names):
                ph = tau - i * 0.85
                rot(nm, 8.0 * math.cos(ph), 4.0 * math.sin(ph), (16.0 + 3.0 * i) * math.sin(ph))
        elif clip == "Run":
            loc("Root", 0.03 * s1, 0.0, 0.04 * s2)
            for i, nm in enumerate(seg_names):
                ph = tau - i * 0.95
                rot(nm, 11.0 * math.cos(ph), 6.0 * math.sin(ph), (22.0 + 3.5 * i) * math.sin(ph))
        else:
            e = _action_env(u, 0.0, 0.28, 0.70, 1.0)
            ww = math.sin(4.0 * math.pi * u) * e
            loc("Root", 0.0, 0.0, 0.09 * e)
            for i, nm in enumerate(seg_names):
                rot(nm, -10.0 * e + 10.0 * ww * (1 if i % 2 == 0 else -1), 0.0, (24.0 + 4.0 * i) * math.sin(tau - i * 0.65) * e)
        return

    if arch == "nautilus":
        t_names = ["FL", "FR", "RL", "RR"]
        if clip == "Idle":
            loc("Root", 0.0, 0.0, 0.024 * s1)
            rot("Shell", 6.5 * s1, 4.0 * c1, 5.0 * s1)
            rot("Head_Hood", -5.0 * s1, 0.0, 6.0 * c1)
            for idx, lbl in enumerate(t_names):
                ph = tau + idx * 1.57
                rot(f"Tent_{lbl}_1", 16.0 * math.sin(ph), 10.0 * math.cos(ph), 0.0)
                rot(f"Tent_{lbl}_2", 22.0 * math.sin(ph - 0.8), 12.0 * math.cos(ph - 0.8), 0.0)
        elif clip == "Walk":
            loc("Root", 0.0, 0.0, 0.036 * s1)
            rot("Shell", 12.0 * s1, 6.0 * c1, 8.0 * s1)
            rot("Head_Hood", -8.0 * s1, 0.0, 8.0 * c1)
            for idx, lbl in enumerate(t_names):
                ph = tau + idx * 1.57
                rot(f"Tent_{lbl}_1", 26.0 * math.sin(ph), 14.0 * math.cos(ph), 0.0)
                rot(f"Tent_{lbl}_2", 32.0 * math.sin(ph - 0.8), 16.0 * math.cos(ph - 0.8), 0.0)
        elif clip == "Run":
            loc("Root", 0.0, 0.0, 0.048 * s1)
            rot("Shell", 18.0 * s1, 8.0 * c1, 10.0 * s1)
            rot("Head_Hood", -10.0 * s1, 0.0, 10.0 * c1)
            for idx, lbl in enumerate(t_names):
                ph = tau + idx * 1.57
                rot(f"Tent_{lbl}_1", 34.0 * math.sin(ph), 16.0 * math.cos(ph), 0.0)
                rot(f"Tent_{lbl}_2", 38.0 * math.sin(ph - 0.7), 20.0 * math.cos(ph - 0.7), 0.0)
        else:
            e = _action_env(u, 0.0, 0.28, 0.68, 1.0)
            ww = math.sin(2.0 * math.pi * u) * e
            loc("Root", 0.0, 0.0, 0.08 * e)
            rot("Shell", -16.0 * e, 10.0 * ww, 22.0 * ww)
            rot("Head_Hood", 12.0 * e, 0.0, 0.0)
            for idx, lbl in enumerate(t_names):
                sx = 1.0 if "L" in lbl else -1.0
                sy = -1.0 if "F" in lbl else 1.0
                rot(f"Tent_{lbl}_1", 30.0 * sy * e, -26.0 * sx * e, 0.0)
                rot(f"Tent_{lbl}_2", 26.0 * sy * e, -24.0 * sx * e, 0.0)
        return

    if arch == "relic_sextant":
        if clip == "Idle":
            loc("Root", 0.0, 0.0, 0.025 * s1)
            rot("Core", 5.0 * s1, 6.0 * c1, 8.0 * s1)
            rot("Ring_L", 0.0, 12.0 * s1, 8.0 * c1)
            rot("Ring_R", 0.0, -12.0 * s1, -8.0 * c1)
            rot("Crest_Top", 6.0 * c1, 0.0, 10.0 * s1)
            rot("Pendulum", 14.0 * s1, 18.0 * c1, 0.0)
        elif clip == "Walk":
            loc("Root", 0.0, 0.0, 0.036 * s1)
            rot("Core", 10.0, 9.0 * s1, 14.0 * s1)
            rot("Ring_L", 8.0 * s1, 20.0 * s1, -14.0 * c1)
            rot("Ring_R", 8.0 * s1, -20.0 * s1, 14.0 * c1)
            rot("Crest_Top", -8.0 * s1, 0.0, 16.0 * c1)
            rot("Pendulum", 24.0 * s1, 22.0 * c1, 0.0)
        elif clip == "Run":
            loc("Root", 0.0, 0.0, 0.044 * s1)
            rot("Core", 16.0, 12.0 * s1, 18.0 * s1)
            rot("Ring_L", 14.0 * s1, 28.0 * s1, -20.0 * c1)
            rot("Ring_R", 14.0 * s1, -28.0 * s1, 20.0 * c1)
            rot("Crest_Top", -12.0 * s1, 0.0, 22.0 * c1)
            rot("Pendulum", 32.0 * s1, 28.0 * c1, 0.0)
        else:
            e = _action_env(u, 0.0, 0.25, 0.72, 1.0)
            ww = math.sin(2.0 * math.pi * u) * e
            loc("Root", 0.0, 0.0, 0.09 * e)
            rot("Core", -8.0 * e, 0.0, 32.0 * ww)
            rot("Ring_L", 0.0, 36.0 * e, -26.0 * e)
            rot("Ring_R", 0.0, -36.0 * e, 26.0 * e)
            rot("Crest_Top", -14.0 * e, 0.0, 24.0 * ww)
            rot("Pendulum", 36.0 * ww, 30.0 * e, 0.0)
        return

    if arch == "chalice_stag":
        if clip == "Idle":
            loc("Root", 0.0, 0.0, 0.014 * s2)
            rot("Spine_Chest", 4.0 * s1, 0.0, 0.0)
            rot("Neck", 5.0 * s1, 0.0, 5.0 * c1)
            rot("Chalice_Head", -5.0 * s1, 0.0, 8.0 * s1)
            rot("Petal_L", 0.0, 14.0 * s1, 0.0)
            rot("Petal_R", 0.0, -14.0 * s1, 0.0)
            rot("Tail_1", 6.0 * s2, 0.0, 16.0 * s1)
        elif clip == "Walk":
            loc("Root", 0.0, 0.0, 0.026 * abs(s1) - 0.01)
            rot("Spine_Pelvis", 4.0 * s2, 2.5 * s1, 4.0 * s1)
            rot("Spine_Chest", -4.0 * s2, -2.5 * s1, -4.0 * s1)
            rot("Neck", 7.0 * s2, 0.0, 6.0 * s1)
            rot("Chalice_Head", -6.0 * s2, 0.0, 10.0 * c1)
            rot("Petal_L", 0.0, 22.0 * s1, 0.0)
            rot("Petal_R", 0.0, -22.0 * s1, 0.0)
            rot("Tail_1", 8.0 * s2, 0.0, 20.0 * s1)
            for lbl, ph in [("FL", 0.0), ("RR", 0.0), ("FR", math.pi), ("RL", math.pi)]:
                sp = math.sin(tau + ph)
                lift = max(0.0, math.cos(tau + ph))
                rot(f"Leg_{lbl}_Upper", 25.0 * sp, 0.0, 0.0)
                rot(f"Leg_{lbl}_Lower", -26.0 * lift, 0.0, 0.0)
        elif clip == "Run":
            loc("Root", 0.0, 0.0, 0.05 * (0.5 - 0.5 * c1))
            rot("Spine_Pelvis", 10.0 * s1, 0.0, 0.0)
            rot("Spine_Chest", -10.0 * s1, 0.0, 0.0)
            rot("Neck", 12.0 * s1, 0.0, 0.0)
            rot("Chalice_Head", -10.0 * s1, 0.0, 8.0 * s1)
            rot("Petal_L", 0.0, 28.0 * s1, 0.0)
            rot("Petal_R", 0.0, -28.0 * s1, 0.0)
            rot("Tail_1", 14.0 * s1, 0.0, 18.0 * s1)
            for lbl, ph in [("FL", 0.0), ("FR", 0.2), ("RL", math.pi), ("RR", math.pi + 0.2)]:
                sp = math.sin(tau + ph)
                lift = max(0.0, math.cos(tau + ph))
                rot(f"Leg_{lbl}_Upper", 34.0 * sp, 0.0, 0.0)
                rot(f"Leg_{lbl}_Lower", -34.0 * lift, 0.0, 0.0)
        else:
            e = _action_env(u, 0.0, 0.28, 0.68, 1.0)
            loc("Root", 0.0, 0.0, 0.075 * e)
            rot("Spine_Chest", -14.0 * e, 0.0, 0.0)
            rot("Neck", -12.0 * e, 0.0, 0.0)
            rot("Chalice_Head", 16.0 * e, 0.0, 0.0)
            rot("Petal_L", 0.0, 38.0 * e, -12.0 * e)
            rot("Petal_R", 0.0, -38.0 * e, 12.0 * e)
            rot("Tail_1", 18.0 * e, 0.0, 22.0 * math.sin(3.0 * math.pi * u) * e)
            rot("Leg_FL_Upper", -24.0 * e, 0.0, 0.0)
            rot("Leg_FR_Upper", -24.0 * e, 0.0, 0.0)
        return

    if arch == "twin_figures":
        if clip == "Idle":
            loc("Twin_L", 0.0, 0.0, 0.022 * s1)
            loc("Twin_R", 0.0, 0.0, -0.022 * s1)
            rot("Twin_L", 8.0 * c1, -5.0 * s1, 10.0 * s1)
            rot("Twin_R", -8.0 * c1, 5.0 * s1, -10.0 * s1)
            rot("Twin_L_Top", 10.0 * s1, -10.0 * c1, 12.0 * s1)
            rot("Twin_R_Top", -10.0 * s1, 10.0 * c1, -12.0 * s1)
            rot("Twin_L_Tail", 12.0 * math.sin(tau - 0.6), 8.0 * c1, 0.0)
            rot("Twin_R_Tail", -12.0 * math.sin(tau - 0.6), -8.0 * c1, 0.0)
        elif clip == "Walk":
            loc("Twin_L", 0.0, 0.015 * c1, 0.032 * s1)
            loc("Twin_R", 0.0, -0.015 * c1, -0.032 * s1)
            rot("Twin_L", 14.0, -8.0 * s1, 14.0 * c1)
            rot("Twin_R", 14.0, 8.0 * s1, -14.0 * c1)
            rot("Twin_L_Top", 14.0 * s1, -14.0 * c1, 14.0 * s1)
            rot("Twin_R_Top", -14.0 * s1, 14.0 * c1, -14.0 * s1)
            rot("Twin_L_Tail", 22.0 * math.sin(tau - 0.6), 12.0 * c1, 0.0)
            rot("Twin_R_Tail", 22.0 * math.sin(tau + 2.5), -12.0 * c1, 0.0)
        elif clip == "Run":
            loc("Twin_L", 0.0, 0.02 * c1, 0.042 * s1)
            loc("Twin_R", 0.0, -0.02 * c1, -0.042 * s1)
            rot("Twin_L", 22.0, -10.0 * s1, 18.0 * c1)
            rot("Twin_R", 22.0, 10.0 * s1, -18.0 * c1)
            rot("Twin_L_Top", 18.0 * s1, -18.0 * c1, 18.0 * s1)
            rot("Twin_R_Top", -18.0 * s1, 18.0 * c1, -18.0 * s1)
            rot("Twin_L_Tail", 28.0 * s1, 14.0 * c1, 0.0)
            rot("Twin_R_Tail", -28.0 * s1, -14.0 * c1, 0.0)
        else:
            e = _action_env(u, 0.0, 0.25, 0.68, 1.0)
            sw = math.sin(2.0 * math.pi * u) * e
            loc("Root", 0.0, 0.0, 0.08 * e)
            rot("Root", 0.0, 0.0, 26.0 * sw)
            loc("Twin_L", 0.0, 0.0, 0.032 * e)
            loc("Twin_R", 0.0, 0.0, -0.022 * e)
            rot("Twin_L", -14.0 * e, -12.0 * e, 16.0 * e)
            rot("Twin_R", 14.0 * e, 12.0 * e, -16.0 * e)
            rot("Twin_L_Top", -10.0 * e, -20.0 * e, 12.0 * sw)
            rot("Twin_R_Top", 10.0 * e, 20.0 * e, -12.0 * sw)
            rot("Twin_L_Tail", 18.0 * e, -10.0 * e, 0.0)
            rot("Twin_R_Tail", -18.0 * e, 10.0 * e, 0.0)
        return

    if arch == "lotus_flower":
        angles = meta["petal_angles"]
        if clip == "Idle":
            loc("Root", 0.0, 0.0, 0.024 * s1)
            rot("Core_Pistil", 4.0 * s1, 4.0 * c1, 8.0 * s1)
            for i, ang in enumerate(angles):
                amp = 16.0 * (0.55 + 0.45 * math.sin(tau - i * 0.45))
                # Tilt radially outward: tangent axis = (-sin(ang), cos(ang), 0)
                rot(f"Petal_{i}", -amp * math.sin(ang), amp * math.cos(ang), 0.0)
        elif clip == "Walk":
            loc("Root", 0.0, 0.0, 0.036 * s1)
            rot("Core_Pistil", 10.0, 6.0 * s1, 14.0 * s1)
            for i, ang in enumerate(angles):
                amp = 26.0 * math.sin(tau - i * 0.70)
                rot(f"Petal_{i}", -amp * math.sin(ang), amp * math.cos(ang), 0.0)
        elif clip == "Run":
            loc("Root", 0.0, 0.0, 0.048 * s1)
            rot("Core_Pistil", 16.0, 10.0 * s1, 20.0 * s1)
            for i, ang in enumerate(angles):
                amp = 34.0 * math.sin(tau - i * 0.85)
                rot(f"Petal_{i}", -amp * math.sin(ang), amp * math.cos(ang), 0.0)
        else:
            e = _action_env(u, 0.0, 0.25, 0.68, 1.0)
            loc("Root", 0.0, 0.0, 0.08 * e)
            rot("Core_Pistil", 0.0, 0.0, 32.0 * math.sin(2.0 * math.pi * u) * e)
            for i, ang in enumerate(angles):
                amp = 42.0 * e
                rot(f"Petal_{i}", -amp * math.sin(ang), amp * math.cos(ang), 0.0)
        return

    # ---------------- Standard Quadrupeds (11 sub-styles) ----------------
    is_turtle = arch == "turtle"
    is_lizard = arch == "quad_lizard"
    is_bunny = arch == "bunny"
    is_heavy = arch == "quad_heavy"
    is_compact = arch == "quad_compact"
    has_ears = bool(meta.get("has_ears", False))
    has_canopy = bool(meta.get("has_canopy", False))
    has_crest = bool(meta.get("has_crest", False))

    if clip == "Idle":
        loc("Root", 0.0, 0.0, (0.008 if is_heavy else 0.012) * s2)
        rot("Spine_Chest", (2.5 if is_turtle else 4.0) * s1, 0.0, (5.0 if is_lizard else 2.5) * s1)
        rot("Neck", 6.0 * s1, 0.0, 6.0 * c1)
        rot("Head", -5.0 * s1, 4.0 * c1, 10.0 * s1)
        rot("Tail_1", 5.0 * s2, 0.0, (18.0 if not is_turtle else 10.0) * s1)
        rot("Tail_2", 7.0 * c2, 0.0, (24.0 if not is_turtle else 12.0) * math.sin(tau - 0.6))
        if has_ears:
            rot("Ear_L", 12.0 * s1, 6.0 * c1, 0.0)
            rot("Ear_R", 12.0 * math.sin(tau + 0.5), -6.0 * c1, 0.0)
        if has_canopy:
            rot("Canopy", 5.0 * s1, 7.0 * c1, 6.0 * s1)
        if has_crest:
            rot("Crest", 8.0 * s1, 8.0 * c1, 0.0)
    elif clip == "Walk":
        if is_bunny:
            hop = max(0.0, math.sin(tau))
            loc("Root", 0.0, 0.0, 0.08 * hop)
            rot("Spine_Pelvis", 14.0 * c1, 0.0, 0.0)
            rot("Spine_Chest", -14.0 * c1, 0.0, 0.0)
            rot("Neck", 12.0 * c1, 0.0, 0.0)
            rot("Head", -10.0 * c1, 0.0, 6.0 * s1)
            rot("Ear_L", 28.0 * math.sin(tau - 0.5), 10.0 * s1, 0.0)
            rot("Ear_R", 28.0 * math.sin(tau - 0.3), -10.0 * s1, 0.0)
            for lbl, ph in [("FL", 0.0), ("FR", 0.15), ("RL", math.pi), ("RR", math.pi + 0.15)]:
                rot(f"Leg_{lbl}_Upper", 30.0 * math.sin(tau + ph), 0.0, 0.0)
                rot(f"Leg_{lbl}_Lower", -30.0 * max(0.0, math.cos(tau + ph)), 0.0, 0.0)
        elif is_turtle:
            loc("Root", 0.0, 0.0, 0.015 * abs(s1))
            rot("Spine_Pelvis", 3.0 * s2, 5.0 * s1, 4.0 * s1)
            rot("Spine_Chest", -2.0 * s2, -4.0 * s1, -4.0 * s1)
            rot("Neck", 6.0 * s1, 0.0, 9.0 * c1)
            rot("Head", -5.0 * s1, 0.0, 10.0 * s1)
            rot("Tail_1", 0.0, 0.0, 14.0 * s1)
            for lbl, ph, sx in [("FL", 0.0, 1.0), ("RR", 0.0, -1.0), ("FR", math.pi, -1.0), ("RL", math.pi, 1.0)]:
                sp = math.sin(tau + ph)
                lift = max(0.0, math.cos(tau + ph))
                rot(f"Leg_{lbl}_Upper", 26.0 * sp, 14.0 * sx * lift, 18.0 * sx * sp)
                rot(f"Leg_{lbl}_Lower", -22.0 * lift, 0.0, 0.0)
        else:
            bob = 0.020 if is_heavy else (0.022 if is_compact else 0.028)
            sway_z = 11.0 if is_lizard else (4.0 if is_heavy else 5.0)
            loc("Root", 0.0, 0.0, bob * abs(s1) - 0.008)
            rot("Spine_Pelvis", 5.0 * s2, 4.0 * s1, sway_z * s1)
            rot("Spine_Chest", -4.5 * s2, -4.0 * s1, -sway_z * s1)
            rot("Neck", 7.0 * s2, 0.0, (10.0 if is_lizard else 5.0) * c1)
            rot("Head", -6.0 * s2, 0.0, -6.0 * s1)
            rot("Tail_1", 6.0 * s2, 0.0, (24.0 if is_lizard else 18.0) * s1)
            rot("Tail_2", 8.0 * c2, 0.0, (30.0 if is_lizard else 24.0) * math.sin(tau - 0.6))
            amp_u = 28.0 if not is_heavy else 24.0
            for lbl, ph, sx in [("FL", 0.0, 1.0), ("RR", 0.0, -1.0), ("FR", math.pi, -1.0), ("RL", math.pi, 1.0)]:
                sp = math.sin(tau + ph)
                lift = max(0.0, math.cos(tau + ph))
                rz_l = 16.0 * sx * sp if is_lizard else 0.0
                rot(f"Leg_{lbl}_Upper", amp_u * sp, 0.0, rz_l)
                rot(f"Leg_{lbl}_Lower", -amp_u * lift, 0.0, 0.0)
            if has_ears:
                rot("Ear_L", 18.0 * s2, 8.0 * s1, 0.0)
                rot("Ear_R", 18.0 * math.sin(2.0 * tau + 0.4), -8.0 * s1, 0.0)
            if has_canopy:
                rot("Canopy", 8.0 * s2, 10.0 * s1, 9.0 * c1)
            if has_crest:
                rot("Crest", 10.0 * s2, 10.0 * s1, 0.0)
    elif clip == "Run":
        if is_bunny:
            hop = 0.5 - 0.5 * c1
            loc("Root", 0.0, 0.0, 0.12 * hop)
            rot("Spine_Pelvis", 22.0 * s1, 0.0, 0.0)
            rot("Spine_Chest", -20.0 * s1, 0.0, 0.0)
            rot("Neck", 16.0 * s1, 0.0, 0.0)
            rot("Head", -14.0 * s1, 0.0, 0.0)
            rot("Ear_L", 36.0 * math.sin(tau - 0.5), 14.0 * s1, 0.0)
            rot("Ear_R", 36.0 * math.sin(tau - 0.3), -14.0 * s1, 0.0)
            for lbl, ph in [("FL", 0.0), ("FR", 0.12), ("RL", math.pi), ("RR", math.pi + 0.12)]:
                rot(f"Leg_{lbl}_Upper", 42.0 * math.sin(tau + ph), 0.0, 0.0)
                rot(f"Leg_{lbl}_Lower", -38.0 * max(0.0, math.cos(tau + ph)), 0.0, 0.0)
        elif is_turtle:
            loc("Root", 0.0, 0.0, 0.025 * abs(s1))
            rot("Spine_Pelvis", 5.0 * s2, 7.0 * s1, 6.0 * s1)
            rot("Spine_Chest", -3.0 * s2, -6.0 * s1, -6.0 * s1)
            rot("Neck", 9.0 * s1, 0.0, 12.0 * c1)
            rot("Head", -8.0 * s1, 0.0, 12.0 * s1)
            rot("Tail_1", 0.0, 0.0, 20.0 * s1)
            for lbl, ph, sx in [("FL", 0.0, 1.0), ("RR", 0.0, -1.0), ("FR", math.pi, -1.0), ("RL", math.pi, 1.0)]:
                sp = math.sin(tau + ph)
                lift = max(0.0, math.cos(tau + ph))
                rot(f"Leg_{lbl}_Upper", 34.0 * sp, 18.0 * sx * lift, 22.0 * sx * sp)
                rot(f"Leg_{lbl}_Lower", -28.0 * lift, 0.0, 0.0)
        else:
            # Energetic gallop / bound (front pair vs hind pair!)
            sway_z = 14.0 if is_lizard else 4.0
            loc("Root", 0.0, 0.0, (0.040 if is_heavy else 0.055) * (0.5 - 0.5 * c1))
            rot("Spine_Pelvis", 13.0 * s1, 0.0, sway_z * s1)
            rot("Spine_Chest", -12.0 * s1, 0.0, -sway_z * s1)
            rot("Neck", 12.0 * s1, 0.0, (12.0 if is_lizard else 0.0) * c1)
            rot("Head", -10.0 * s1, 0.0, 0.0)
            rot("Tail_1", 14.0 * s1, 0.0, 24.0 * s1)
            rot("Tail_2", 18.0 * c1, 0.0, 30.0 * math.sin(tau - 0.5))
            for lbl, ph in [("FL", 0.0), ("FR", 0.22), ("RL", math.pi), ("RR", math.pi + 0.22)]:
                sp = math.sin(tau + ph)
                lift = max(0.0, math.cos(tau + ph))
                rot(f"Leg_{lbl}_Upper", 36.0 * sp, 0.0, 0.0)
                rot(f"Leg_{lbl}_Lower", -36.0 * lift, 0.0, 0.0)
            if has_ears:
                rot("Ear_L", 28.0 * math.sin(tau - 0.4), 10.0 * s1, 0.0)
                rot("Ear_R", 28.0 * math.sin(tau - 0.2), -10.0 * s1, 0.0)
            if has_canopy:
                rot("Canopy", 12.0 * s1, 14.0 * c1, 12.0 * s1)
            if has_crest:
                rot("Crest", 14.0 * s1, 14.0 * c1, 0.0)
    else:  # Action: playful hop/bow/head-shake
        e = _action_env(u, 0.0, 0.25, 0.68, 1.0)
        shake = math.sin(4.0 * math.pi * u) * e
        loc("Root", 0.0, 0.0, (0.04 if is_turtle else 0.085) * e)
        rot("Spine_Pelvis", 10.0 * e, 0.0, 0.0)
        rot("Spine_Chest", -16.0 * e, 0.0, 0.0)
        rot("Neck", -12.0 * e, 0.0, 14.0 * shake)
        rot("Head", 16.0 * e, 10.0 * shake, 22.0 * shake)
        rot("Tail_1", 18.0 * e, 0.0, 26.0 * shake)
        rot("Tail_2", 18.0 * e, 0.0, 32.0 * shake)
        rot("Leg_FL_Upper", -30.0 * e, 0.0, 0.0)
        rot("Leg_FL_Lower", 34.0 * e, 0.0, 0.0)
        rot("Leg_FR_Upper", -30.0 * e, 0.0, 0.0)
        rot("Leg_FR_Lower", 34.0 * e, 0.0, 0.0)
        if has_ears:
            rot("Ear_L", -24.0 * e, 16.0 * shake, 0.0)
            rot("Ear_R", -24.0 * e, -16.0 * shake, 0.0)
        if has_canopy:
            rot("Canopy", 14.0 * shake, 16.0 * e, 14.0 * shake)
        if has_crest:
            rot("Crest", 16.0 * shake, 14.0 * e, 0.0)


# ---------------------------------------------------------------------------
# Baking, Export & Hard-Gate Round-Trip Verification
# ---------------------------------------------------------------------------


def bake_clips(arm_obj: bpy.types.Object, arch: str, rr: Dict[str, Matrix], meta: Dict[str, object], pet_id: str) -> Dict[str, float]:
    scene = bpy.context.scene
    scene.render.fps = FPS
    scene.render.fps_base = 1.0
    if arm_obj.animation_data is None:
        arm_obj.animation_data_create()
    arm_obj.animation_data.use_nla = False
    pb_map = {pb.name: pb for pb in arm_obj.pose.bones}
    _reset_pose(pb_map)

    src_seams: Dict[str, float] = {}
    for clip_name, f0, f1, is_loop in CLIPS:
        act = bpy.data.actions.new(name=clip_name)
        arm_obj.animation_data.action = act
        span = max(1, f1 - f0)
        for f in range(f0, f1 + 1):
            u = float(f - f0) / float(span)
            if is_loop and f == f1:
                u = 0.0
            scene.frame_set(f)
            apply_pet_pose(arch, clip_name, u, pb_map, rr, meta)
            bpy.context.view_layer.update()
            for pb in pb_map.values():
                pb.keyframe_insert(data_path="location", frame=f)
                pb.keyframe_insert(data_path="rotation_euler", frame=f)
                pb.keyframe_insert(data_path="scale", frame=f)

        for fc in act.fcurves:
            for kp in fc.keyframe_points:
                kp.interpolation = "LINEAR"

        if is_loop:
            scene.frame_set(f0)
            bpy.context.view_layer.update()
            m0 = {n: np.array(pb.matrix, dtype=np.float32) for n, pb in pb_map.items()}
            scene.frame_set(f1)
            bpy.context.view_layer.update()
            md = max(float(np.abs(np.array(pb.matrix, dtype=np.float32) - m0[n]).max()) for n, pb in pb_map.items())
            src_seams[clip_name] = round(md, 7)
            assert md <= 1e-5, f"{pet_id}/{clip_name}: source loop seam {md} > 1e-5!"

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


def export_pet_fbx(arm_obj: bpy.types.Object, mesh_obj: bpy.types.Object, fbx_path: str) -> None:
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
        apply_scale_options="FBX_SCALE_UNITS",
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


def _eval_world_verts(mesh_obj: bpy.types.Object) -> np.ndarray:
    deps = bpy.context.evaluated_depsgraph_get()
    eo = mesh_obj.evaluated_get(deps)
    em = eo.to_mesh()
    n = len(em.vertices)
    co = np.empty(n * 3, dtype=np.float32)
    em.vertices.foreach_get("co", co)
    co = co.reshape((n, 3))
    mw = np.array(eo.matrix_world, dtype=np.float32)
    co_w = co @ mw[:3, :3].T + mw[:3, 3][None, :]
    eo.to_mesh_clear()
    return co_w


def verify_pet_fbx(fbx_path: str, pet_id: str, expected_bones: int, expected_mat: str) -> Dict[str, object]:
    fsize = os.path.getsize(fbx_path)
    assert fsize < MAX_FBX_BYTES, f"{pet_id}: fbx size {fsize} >= {MAX_FBX_BYTES}"
    usf, stacks = read_fbx_usf_and_stacks(fbx_path)
    assert usf is not None and abs(usf - 100.0) < 1e-3, f"{pet_id}: UnitScaleFactor={usf} != 100.0"
    want_names = {c[0] for c in CLIPS}
    assert set(stacks) == want_names, f"{pet_id}: binary AnimStacks {stacks} != {sorted(want_names)}"

    bpy.ops.wm.read_factory_settings(use_empty=True)
    gc.collect()
    bpy.ops.import_scene.fbx(filepath=fbx_path, use_anim=True, anim_offset=0.0)
    scene = bpy.context.scene
    arms = [o for o in bpy.data.objects if o.type == "ARMATURE"]
    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    assert len(arms) == 1 and len(meshes) == 1, f"{pet_id}: expected 1 arm & 1 mesh, got {len(arms)}/{len(meshes)}"
    arm, me_obj = arms[0], meshes[0]
    assert len(arm.data.bones) == expected_bones, f"{pet_id}: bones {len(arm.data.bones)} != {expected_bones}"
    assert "Root" in arm.data.bones
    mat_got = me_obj.data.materials[0].name if me_obj.data.materials else ""
    assert mat_got == expected_mat, f"{pet_id}: material changed {mat_got} != {expected_mat}"

    # Vertex weight & NaN checks
    n_verts = len(me_obj.data.vertices)
    n_tris = sum(max(1, len(p.vertices) - 2) for p in me_obj.data.polygons)
    co = np.empty(n_verts * 3, dtype=np.float32)
    me_obj.data.vertices.foreach_get("co", co)
    nans = int(np.isnan(co).sum() + np.isinf(co).sum())
    assert nans == 0, f"{pet_id}: {nans} NaNs/Infs"

    unweighted = 0
    max_w = 0
    for v in me_obj.data.vertices:
        cnt = sum(1 for g in v.groups if g.weight > 1e-6)
        if cnt == 0:
            unweighted += 1
        if cnt > max_w:
            max_w = cnt
    assert unweighted == 0, f"{pet_id}: unweighted={unweighted}"
    assert max_w <= 4, f"{pet_id}: max_weights={max_w} > 4"

    # Rest pose scale & floor check
    arm.data.pose_position = "REST"
    bpy.context.view_layer.update()
    rest_w = _eval_world_verts(me_obj)
    dims = rest_w.max(axis=0) - rest_w.min(axis=0)
    assert 0.96 <= float(dims.max()) <= 1.04, f"{pet_id}: rt max_dim={dims.max()}"
    assert -0.02 <= float(rest_w[:, 2].min()) <= 0.02, f"{pet_id}: rt min_z={rest_w[:, 2].min()}"

    # Round-trip action seams & motion deltas
    arm.data.pose_position = "POSE"
    act_map = {a.name.split("|")[-1]: a for a in bpy.data.actions}
    rt_seams: Dict[str, float] = {}
    motion: Dict[str, float] = {}
    motion_p95: Dict[str, float] = {}
    pb_map = {pb.name: pb for pb in arm.pose.bones}

    for clip_name, f0, f1, is_loop in CLIPS:
        assert clip_name in act_map, f"{pet_id}: missing RT action {clip_name} in {list(act_map.keys())}"
        arm.animation_data.use_nla = False
        arm.animation_data.action = act_map[clip_name]
        scene.frame_set(f0)
        bpy.context.view_layer.update()
        v0 = _eval_world_verts(me_obj)
        m0 = {n: np.array(pb.matrix, dtype=np.float32) for n, pb in pb_map.items()}

        peak = 0.0
        peak_p95 = 0.0
        sample_frames = [f0 + int(round((f1 - f0) * frac)) for frac in (0.18, 0.25, 0.38, 0.50, 0.68, 0.75)]
        for sf in sample_frames:
            scene.frame_set(sf)
            bpy.context.view_layer.update()
            vs = _eval_world_verts(me_obj)
            disp = np.linalg.norm(vs - v0, axis=1)
            peak = max(peak, float(disp.max()))
            peak_p95 = max(peak_p95, float(np.percentile(disp, 95)))
        motion[clip_name] = round(peak, 4)
        motion_p95[clip_name] = round(peak_p95, 4)
        req = 0.006 if clip_name == "Idle" else 0.012
        assert peak > req, f"{pet_id}/{clip_name}: motion_delta {peak:.4f} <= {req}"
        assert peak_p95 > req * 0.55, f"{pet_id}/{clip_name}: p95_motion {peak_p95:.4f} too small!"

        if is_loop:
            scene.frame_set(f1)
            bpy.context.view_layer.update()
            md = max(float(np.abs(np.array(pb.matrix, dtype=np.float32) - m0[n]).max()) for n, pb in pb_map.items())
            rt_seams[clip_name] = round(md, 7)
            assert md <= 1e-5, f"{pet_id}/{clip_name}: RT seam {md} > 1e-5!"

    return {
        "id": pet_id,
        "bones": expected_bones,
        "tris": n_tris,
        "verts": n_verts,
        "bytes": fsize,
        "usf": round(usf, 2),
        "unweighted": unweighted,
        "max_w": max_w,
        "nans": nans,
        "rt_seams": rt_seams,
        "motion": motion,
        "motion_p95": motion_p95,
    }


# ---------------------------------------------------------------------------
# QA Contact Sheet Rendering (Cycles CPU Rest vs Mid-Motion + Kirin 2D Icon)
# ---------------------------------------------------------------------------


def render_qa_sheet(specs_done: Set[str]) -> None:
    items = [q for q in QA_PETS if q[0] in specs_done]
    if not items:
        return
    tiles: List[Tuple[str, Image.Image, Image.Image]] = []
    tmp_a = "/tmp/pet_qa_rest.png"
    tmp_b = "/tmp/pet_qa_pose.png"
    try:
        font = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 12)
    except Exception:
        font = ImageFont.load_default()

    for pet_id, pose_clip, pose_frame in items:
        fbx_path = os.path.join(MODELS_DIR, f"{pet_id}.fbx")
        bpy.ops.wm.read_factory_settings(use_empty=True)
        gc.collect()
        bpy.ops.import_scene.fbx(filepath=fbx_path, use_anim=True, anim_offset=0.0)
        arms = [o for o in bpy.data.objects if o.type == "ARMATURE"]
        meshes = [o for o in bpy.data.objects if o.type == "MESH"]
        arm, me_obj = arms[0], meshes[0]
        _attach_pbr_material(me_obj, pet_id, em_strength=0.65)
        scene, cam = _setup_cycles_scene(QA_TILE_SIZE, samples=8, transparent=False)
        cam.data.lens = 50.0
        co_q = _get_co(me_obj)
        bmin_q, bmax_q = co_q.min(axis=0), co_q.max(axis=0)
        ctr_q = 0.5 * (bmin_q + bmax_q)
        span_q = float(max(bmax_q - bmin_q))
        dist_q = 1.65 if float(bmax_q[2]) >= 0.72 else 1.48
        _aim_camera(cam, (float(ctr_q[0]) + 0.85 * dist_q * span_q, float(ctr_q[1]) - 1.05 * dist_q * span_q, float(ctr_q[2]) + 0.42 * dist_q * span_q), (float(ctr_q[0]), float(ctr_q[1]), float(ctr_q[2])))

        # Rest pose
        arm.data.pose_position = "REST"
        bpy.context.view_layer.update()
        scene.render.filepath = tmp_a
        bpy.ops.render.render(write_still=True)
        im_rest = Image.open(tmp_a).convert("RGB")

        # Mid-motion pose
        arm.data.pose_position = "POSE"
        act_map = {a.name.split("|")[-1]: a for a in bpy.data.actions}
        arm.animation_data.use_nla = False
        arm.animation_data.action = act_map[pose_clip]
        scene.frame_set(pose_frame)
        bpy.context.view_layer.update()
        scene.render.filepath = tmp_b
        bpy.ops.render.render(write_still=True)
        im_pose = Image.open(tmp_b).convert("RGB")

        tiles.append((f"{pet_id.replace('pet_', '')} [{pose_clip} f{pose_frame}]", im_rest, im_pose))

    for p in (tmp_a, tmp_b):
        if os.path.isfile(p):
            os.remove(p)

    # 2 pairs per row (4 tiles wide) + bottom banner showing Kirin 256x256 transparent icon
    pairs_per_row = 2
    pair_w = QA_TILE_SIZE * 2 + 8
    header_h = 20
    cell_h = QA_TILE_SIZE + header_h + 6
    rows = math.ceil(len(tiles) / pairs_per_row)
    icon_band_h = 280 if os.path.isfile(os.path.join(ICONS_DIR, "pet_t6_kirin_aureo.png")) else 0
    W = pairs_per_row * pair_w + 16
    H = rows * cell_h + icon_band_h + 16
    sheet = Image.new("RGB", (W, H), (14, 18, 26))
    dr = ImageDraw.Draw(sheet)

    for idx, (label, im_r, im_p) in enumerate(tiles):
        r, c = divmod(idx, pairs_per_row)
        x0 = 8 + c * pair_w
        y0 = 8 + r * cell_h
        dr.text((x0 + 4, y0 + 2), f"{label}  (REST | POSE)", fill=(235, 240, 250), font=font)
        sheet.paste(im_r, (x0, y0 + header_h))
        sheet.paste(im_p, (x0 + QA_TILE_SIZE + 4, y0 + header_h))

    if icon_band_h > 0:
        yk = rows * cell_h + 14
        dr.text((12, yk), "NEW 65TH PET 2D ICON: pet_t6_kirin_aureo.png (256x256 RGBA on dark & checker)", fill=(255, 215, 110), font=font)
        icon = Image.open(os.path.join(ICONS_DIR, "pet_t6_kirin_aureo.png")).convert("RGBA")
        dark_bg = Image.new("RGBA", (256, 256), (18, 22, 32, 255))
        dark_bg.alpha_composite(icon)
        sheet.paste(dark_bg.convert("RGB"), (12, yk + 20))
        chk = Image.new("RGBA", (256, 256), (200, 205, 215, 255))
        cd = ImageDraw.Draw(chk)
        for yy in range(0, 256, 16):
            for xx in range(0, 256, 16):
                if ((xx // 16) + (yy // 16)) % 2 == 1:
                    cd.rectangle([xx, yy, xx + 15, yy + 15], fill=(135, 142, 155, 255))
        chk.alpha_composite(icon)
        sheet.paste(chk.convert("RGB"), (284, yk + 20))

    sheet.save(QA_OUT, format="PNG")
    print(f"[QA SHEET] saved {QA_OUT} ({W}x{H}, {os.path.getsize(QA_OUT)} bytes)")


# ---------------------------------------------------------------------------
# Main Entrypoint
# ---------------------------------------------------------------------------


def parse_args() -> argparse.Namespace:
    argv = sys.argv
    if "--" in argv:
        argv = argv[argv.index("--") + 1:]
    else:
        argv = []
    ap = argparse.ArgumentParser()
    ap.add_argument("--only", type=str, default="", help="Comma-separated pet IDs to run")
    ap.add_argument("--skip-qa", action="store_true")
    ap.add_argument("--qa-only", action="store_true")
    ap.add_argument("--reuse-kirin-maps", action="store_true")
    return ap.parse_args(argv)


def main() -> None:
    args = parse_args()
    only_set = {s.strip() for s in args.only.split(",") if s.strip()} if args.only else None
    used_guids = collect_existing_guids()

    if args.qa_only:
        ids = only_set if only_set else {str(s["id"]) for s in PET_SPECS}
        render_qa_sheet(ids)
        return

    specs = [s for s in PET_SPECS if (only_set is None or str(s["id"]) in only_set)]
    assert specs, f"No matching pets for --only={args.only}"

    results: List[Dict[str, object]] = []
    done_ids: Set[str] = set()

    for spec in specs:
        pet_id = str(spec["id"])
        is_new = bool(spec.get("is_new_glb", False))
        fbx_path = os.path.join(MODELS_DIR, f"{pet_id}.fbx")
        preserve_guid = None if is_new else read_meta_guid(fbx_path + ".meta")
        if not is_new:
            assert preserve_guid, f"{pet_id}: existing .fbx.meta missing GUID!"

        if is_new and not args.reuse_kirin_maps:
            extract_kirin_pbr_maps(used_guids)
            render_kirin_icon(used_guids)

        me_obj, mat_name = load_pet_mesh(spec)
        arm_obj, rr, meta = build_rig(spec, me_obj)
        n_bones = len(arm_obj.data.bones)
        src_seams = bake_clips(arm_obj, str(spec["arch"]), rr, meta, pet_id)
        export_pet_fbx(arm_obj, me_obj, fbx_path)
        guid = write_fbx_meta(fbx_path, pet_id, used_guids, preserve_guid)

        rt = verify_pet_fbx(fbx_path, pet_id, n_bones, mat_name)
        rt["guid"] = guid
        rt["arch"] = str(spec["arch"])
        rt["src_seams"] = src_seams
        if "wing_verts" in meta:
            rt["wing_verts"] = meta["wing_verts"]
        if "head_counts" in meta:
            rt["head_counts"] = meta["head_counts"]
        results.append(rt)
        done_ids.add(pet_id)

        print(
            f"[OK] {pet_id:26s} arch={rt['arch']:17s} b={rt['bones']:2d} t={rt['tris']:5d} "
            f"sz={rt['bytes']//1024:4d}KB usf={rt['usf']} seam={max(rt['rt_seams'].values()):.1e} "
            f"mot={rt['motion']} p95={rt['motion_p95']}"
        )

    with open("/tmp/pets_wave_b_report.json", "w", encoding="utf-8") as f:
        json.dump(results, f, indent=2)

    if not args.skip_qa:
        render_qa_sheet(done_ids)

    print(f"[DONE] Processed {len(results)} pets successfully!")


if __name__ == "__main__":
    main()
