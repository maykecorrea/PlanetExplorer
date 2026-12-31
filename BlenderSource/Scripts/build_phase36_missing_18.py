#!/usr/bin/env python3
"""
Build Pipeline — Phase 3–6 Missing 18 FBX Assets (Task 1).

Run directly with system python3 (orchestrates texture prep -> Blender build/export ->
FBX round-trip & take-name inspection -> Unity .meta generation -> fast shaded QA sheet):

    python3 BlenderSource/Scripts/build_phase36_missing_18.py

All 18 exported FBXs are Binary FBX v7400, lean footprint (~15-25 MB total), preserving
rigs/animations/Humanoid hierarchies where bases are rigged, with unique 32-hex GUIDs,
`bakeAxisConversion: 0`, `materialLocation: 1`, `isReadable: 0`, `globalScale: 1`,
and `useFileUnits: 1`.
"""

from __future__ import annotations

import hashlib
import json
import math
import os
import re
import shutil
import struct
import subprocess
import sys
import uuid
from typing import Any, Dict, List, Optional, Tuple

REPO = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
RES = os.path.join(REPO, "Game", "Assets", "Resources")
TEX_WORK = "/tmp/phase36_tex"
REPORT_PATH = "/tmp/phase36_report.json"
QA_PATH = (
    "/home/antigravity/.gemini/jetski/brain/v1/default/"
    "jetski_remote_agents_3p_devbox/983b108c-e908-451b-a069-fa2ba65ec636/"
    "t1_phase36_qa.png"
)

# ---------------------------------------------------------------------------
# Asset Manifest (18 exact deliverables)
# ---------------------------------------------------------------------------

ASSETS: List[Dict[str, Any]] = [
    # Group A — 7 Mobs / Miniboss
    {
        "id": "miniboss_nozero_abyssal_paladin",
        "group": "A",
        "base": "Models/Monsters/monster_abyssal_paladin.fbx",
        "out": "Models/NoZero/Bosses/miniboss_nozero_abyssal_paladin.fbx",
        "anim_type": 1,
        "decimate": {"Paladin_flesh": 0.44, "Paladin_teeth": 0.25},
        "copy_clips_from": "Models/Monsters/monster_abyssal_paladin.fbx.meta",
        "label": "NoZero Paladin",
    },
    {
        "id": "monster_miragem_void_beetle",
        "group": "A",
        "base": "Models/Monsters/monster_void_beetle.fbx",
        "out": "Models/MiragemDeVidro/Monsters/monster_miragem_void_beetle.fbx",
        "anim_type": 1,
        "decimate": {"LOW": 0.54},
        "label": "Miragem Void Beetle",
    },
    {
        "id": "monster_miragem_photon_scorpion",
        "group": "A",
        "base": "Models/Monsters/monster_photon_scorpion.fbx",
        "out": "Models/MiragemDeVidro/Monsters/monster_miragem_photon_scorpion.fbx",
        "anim_type": 1,
        "decimate": {},
        "label": "Miragem Photon Scorpion",
    },
    {
        "id": "monster_miragem_abyssal_eye",
        "group": "A",
        "base": "Models/Monsters/monster_abyssal_eye.fbx",
        "out": "Models/MiragemDeVidro/Monsters/monster_miragem_abyssal_eye.fbx",
        "anim_type": 1,
        "decimate": {},
        "copy_clips_from": "Models/Monsters/monster_abyssal_eye.fbx.meta",
        "label": "Miragem Abyssal Eye",
    },
    {
        "id": "monster_vyr_carnivore_bloom",
        "group": "A",
        "base": "Models/Monsters/monster_carnivore_plant.fbx",
        "out": "Models/SelvaVyr/Monsters/monster_vyr_carnivore_bloom.fbx",
        "anim_type": 1,
        "decimate": {"Sphere": 0.65, "Sphere.001": 0.65},
        "label": "Vyr Carnivore Bloom",
    },
    {
        "id": "monster_vyr_venom_stalker",
        "group": "A",
        "base": "Models/Monsters/monster_venom_stalker.fbx",
        "out": "Models/SelvaVyr/Monsters/monster_vyr_venom_stalker.fbx",
        "anim_type": 1,
        "decimate": {"ngokLOW": 0.56},
        "label": "Vyr Venom Stalker",
    },
    {
        "id": "monster_vyr_crystal_wyvern",
        "group": "A",
        "base": "Models/Monsters/monster_crystal_wyvern.fbx",
        "out": "Models/SelvaVyr/Monsters/monster_vyr_crystal_wyvern.fbx",
        "anim_type": 1,
        "decimate": {"Dragon": 0.60},
        "label": "Vyr Crystal Wyvern",
    },
    # Group B — 4 Humanoid Legendary NPCs
    {
        "id": "npc_ferrum_dante_ferros",
        "group": "B_NPC",
        "base": "Models/Characters/Legendaries/Legendary_03_DanteFerros.fbx",
        "out": "Models/FerrumIX/NPCs/npc_ferrum_dante_ferros.fbx",
        "anim_type": 3,
        "avatar_setup": 1,
        "weld_thresh": 0.006,
        "decimate": {},
        "legendary": "Legendary_03_DanteFerros",
        "label": "NPC Dante Ferros",
    },
    {
        "id": "npc_nozero_rhea_voss",
        "group": "B_NPC",
        "base": "Models/Characters/Legendaries/Legendary_06_RheaVoss.fbx",
        "out": "Models/NoZero/NPCs/npc_nozero_rhea_voss.fbx",
        "anim_type": 3,
        "avatar_setup": 1,
        "decimate": {},
        "legendary": "Legendary_06_RheaVoss",
        "label": "NPC Rhea Voss",
    },
    {
        "id": "npc_miragem_lucien_vey",
        "group": "B_NPC",
        "base": "Models/Characters/Legendaries/Legendary_04_LucienVey.fbx",
        "out": "Models/MiragemDeVidro/NPCs/npc_miragem_lucien_vey.fbx",
        "anim_type": 3,
        "avatar_setup": 1,
        "weld_thresh": 0.004,
        "decimate": {},
        "legendary": "Legendary_04_LucienVey",
        "label": "NPC Lucien Vey",
    },
    {
        "id": "npc_vyr_nyra_astria",
        "group": "B_NPC",
        "base": "Models/Characters/Legendaries/Legendary_05_NyraAstria.fbx",
        "out": "Models/SelvaVyr/NPCs/npc_vyr_nyra_astria.fbx",
        "anim_type": 3,
        "avatar_setup": 1,
        "weld_thresh": 0.008,
        "decimate": {},
        "legendary": "Legendary_05_NyraAstria",
        "label": "NPC Nyra Astria",
    },
    # Group B — 4 Crystals / Monumental Altars
    {
        "id": "cristal_destino_03",
        "group": "B_ALTAR",
        "base": "Models/Crystals/cristal_destino_03.fbx",
        "out": "Models/FerrumIX/Crystals/cristal_destino_03.fbx",
        "anim_type": 2,
        "altar_style": "ferrum_kinetic",
        "crystal_tex": "cristal_destino_03",
        "label": "Ferrum Crystal 03",
    },
    {
        "id": "altar_nozero_crystal_04",
        "group": "B_ALTAR",
        "base": "Models/Crystals/cristal_destino_04.fbx",
        "out": "Models/NoZero/Props/altar_nozero_crystal_04.fbx",
        "anim_type": 2,
        "altar_style": "nozero_chrono",
        "crystal_tex": "cristal_destino_04",
        "label": "NoZero Altar 04",
    },
    {
        "id": "altar_miragem_future_crystal",
        "group": "B_ALTAR",
        "base": "Models/Crystals/cristal_destino_05.fbx",
        "out": "Models/MiragemDeVidro/Puzzle/altar_miragem_future_crystal.fbx",
        "anim_type": 2,
        "altar_style": "miragem_prism",
        "crystal_tex": "cristal_destino_05",
        "label": "Miragem Altar 05",
    },
    {
        "id": "prop_vyr_life_crystal_altar",
        "group": "B_ALTAR",
        "base": "Models/Crystals/cristal_destino_06.fbx",
        "out": "Models/SelvaVyr/Props/prop_vyr_life_crystal_altar.fbx",
        "anim_type": 2,
        "altar_style": "vyr_rootstone",
        "crystal_tex": "cristal_destino_06",
        "label": "Vyr Life Altar 06",
    },
    # Group C — 3 Bespoke AAA Boss Equipment FBXs
    {
        "id": "boss_diadema_prisma_nozero",
        "group": "C",
        "out": "Models/Equipment/boss_diadema_prisma_nozero.fbx",
        "anim_type": 0,
        "label": "Diadema Prisma NoZero",
    },
    {
        "id": "boss_coroa_oraculo_miragem",
        "group": "C",
        "out": "Models/Equipment/boss_coroa_oraculo_miragem.fbx",
        "anim_type": 0,
        "label": "Coroa Oraculo Miragem",
    },
    {
        "id": "boss_manoplas_soberana_vyr",
        "group": "C",
        "out": "Models/Equipment/boss_manoplas_soberana_vyr.fbx",
        "anim_type": 0,
        "label": "Manoplas Soberana Vyr",
    },
]

MISSING_DIRS = [
    "Models/MiragemDeVidro/Monsters",
    "Models/SelvaVyr/Monsters",
    "Models/FerrumIX/Crystals",
]


# ===========================================================================
# STAGE 1 — Texture Generation & Color Grading (system python3 + PIL + numpy)
# ===========================================================================

def _recolor_and_save(
    src_path: str,
    dst_alb: str,
    dst_emi: Optional[str],
    tint_rgb: Tuple[float, float, float],
    mix_color: Tuple[float, float, float],
    mix_strength: float,
    hue_shift_matrix=None,
    sat_boost: float = 1.15,
    contrast: float = 1.08,
    emi_color: Tuple[float, float, float] = (0.2, 0.9, 1.0),
    emi_thresh: float = 0.55,
    emi_gain: float = 0.9,
    size: int = 512,
    jpg_q: int = 86,
):
    import numpy as np
    from PIL import Image

    im = Image.open(src_path).convert("RGB").resize((size, size), Image.Resampling.LANCZOS)
    arr = np.asarray(im, dtype=np.float32) / 255.0

    # Linearize-ish contrast
    arr = np.clip((arr - 0.5) * contrast + 0.5, 0.0, 1.0)
    if hue_shift_matrix is not None:
        m = np.array(hue_shift_matrix, dtype=np.float32)
        arr = np.clip(arr @ m.T, 0.0, 1.0)

    lum = (0.299 * arr[..., 0] + 0.587 * arr[..., 1] + 0.114 * arr[..., 2])[..., None]
    arr = np.clip(lum + (arr - lum) * sat_boost, 0.0, 1.0)
    arr = arr * np.array(tint_rgb, dtype=np.float32)
    arr = arr * (1.0 - mix_strength) + np.array(mix_color, dtype=np.float32) * (mix_strength * (0.35 + 0.65 * lum))
    arr = np.clip(arr, 0.0, 1.0)

    Image.fromarray((arr * 255.0).astype(np.uint8), "RGB").save(dst_alb, "JPEG", quality=jpg_q, optimize=True)

    if dst_emi is not None:
        # Derive crisp glowing veins/highlights from bright or saturated texels
        sat = arr.max(axis=2) - arr.min(axis=2)
        score = 0.62 * lum[..., 0] + 0.58 * sat
        mask = np.clip((score - emi_thresh) / max(1e-4, 1.0 - emi_thresh), 0.0, 1.0) ** 1.6
        emi = mask[..., None] * np.array(emi_color, dtype=np.float32) * emi_gain
        emi = np.clip(emi, 0.0, 1.0)
        Image.fromarray((emi * 255.0).astype(np.uint8), "RGB").save(dst_emi, "JPEG", quality=84, optimize=True)


def _height_to_normal(height_arr, strength: float = 2.6, dst_path: str = ""):
    import numpy as np
    from PIL import Image

    gx = np.roll(height_arr, -1, axis=1) - np.roll(height_arr, 1, axis=1)
    gy = np.roll(height_arr, -1, axis=0) - np.roll(height_arr, 1, axis=0)
    nx = -gx * strength
    ny = gy * strength
    nz = np.ones_like(height_arr)
    inv_len = 1.0 / np.sqrt(nx * nx + ny * ny + nz * nz + 1e-8)
    n = np.stack([(nx * inv_len) * 0.5 + 0.5, (ny * inv_len) * 0.5 + 0.5, (nz * inv_len) * 0.5 + 0.5], axis=2)
    Image.fromarray(np.clip(n * 255.0, 0, 255).astype(np.uint8), "RGB").save(dst_path, "PNG", optimize=True)


def _make_equip_atlas(theme: str, out_dir: str, size: int = 512):
    """
    Create crisp 512x512 procedural PBR maps (albedo.jpg, emissive.jpg, normal.png)
    arranged in 4 horizontal UV bands (V in [0..1], row 0 is top V=1):
      - V [0.00..0.34]: Primary armor/metal band (brushed/engraved filigree)
      - V [0.34..0.64]: Trim / secondary alloy band (beveled royal filigree + studs)
      - V [0.64..0.84]: Dark inlay / leather / obsidian recess band
      - V [0.84..1.00]: Faceted glowing crystal / energy core band
    """
    import numpy as np
    from PIL import Image

    yy, xx = np.mgrid[0:size, 0:size].astype(np.float32)
    u = xx / float(size - 1)
    v = 1.0 - yy / float(size - 1)  # V=0 bottom, V=1 top

    # Shared procedural engraving & micro-grain
    fil = 0.5 + 0.5 * np.sin(u * math.pi * 24.0 + np.sin(v * math.pi * 12.0) * 1.1) * np.cos(v * math.pi * 18.0)
    diag = 0.5 + 0.5 * np.sin((u * 18.0 + v * 10.0) * math.pi) * np.sin((u * 18.0 - v * 10.0) * math.pi)
    brush = 0.94 + 0.06 * np.sin(u * 260.0 + np.sin(v * 35.0) * 2.0)
    scale_pat = 0.5 + 0.5 * np.cos(u * math.pi * 32.0 + (np.floor(v * 20.0) % 2) * math.pi) * np.cos(v * math.pi * 20.0)
    facet = np.abs(np.sin(u * math.pi * 10.0) * np.cos(v * math.pi * 14.0))

    alb = np.zeros((size, size, 3), dtype=np.float32)
    emi = np.zeros((size, size, 3), dtype=np.float32)
    hgt = np.zeros((size, size), dtype=np.float32)

    m0 = v < 0.34
    m1 = (v >= 0.34) & (v < 0.64)
    m2 = (v >= 0.64) & (v < 0.84)
    m3 = v >= 0.84

    if theme == "nozero":
        # Brushed chrono-slate platinum + bright silver trim + indigo recess + cyan prism crystal
        c0 = np.stack([(0.44 + 0.16 * fil) * brush, (0.50 + 0.18 * fil) * brush, (0.62 + 0.20 * fil) * brush], -1)
        c1 = np.stack([(0.76 + 0.18 * diag) * brush, (0.82 + 0.15 * diag) * brush, (0.92 + 0.08 * diag) * brush], -1)
        c2 = np.stack([0.07 + 0.06 * diag, 0.11 + 0.10 * diag, 0.22 + 0.16 * fil], -1)
        c3 = np.stack([0.16 + 0.42 * facet, 0.86 + 0.14 * facet, 1.0 * np.ones_like(facet)], -1)
        e2 = np.clip((0.36 - diag) * 3.0, 0.0, 1.0)[..., None] * np.array([0.08, 0.72, 1.0])
        e3 = (0.55 + 0.45 * facet)[..., None] * np.array([0.18, 0.90, 1.0])
        e0 = np.clip((0.28 - fil) * 2.8, 0.0, 1.0)[..., None] * np.array([0.04, 0.42, 0.65])
        e1 = np.zeros_like(e0)
        h_val = np.where(m0, 0.55 * fil + 0.15 * brush, np.where(m1, 0.72 * diag + 0.12 * brush, np.where(m2, 0.40 * diag, 0.9 * facet)))
    elif theme == "miragem":
        # Forged desert antique gold + mirror opal pearl + obsidian-violet inlay + amber-violet prism gem
        c0 = np.stack([(0.82 + 0.16 * fil) * brush, (0.62 + 0.17 * fil) * brush, (0.24 + 0.12 * fil) * brush], -1)
        c1 = np.stack([(0.92 + 0.07 * diag) * brush, (0.89 + 0.08 * diag) * brush, (0.84 + 0.10 * diag) * brush], -1)
        c2 = np.stack([0.16 + 0.10 * diag, 0.10 + 0.07 * diag, 0.24 + 0.14 * fil], -1)
        c3 = np.stack([0.98 * np.ones_like(facet), 0.72 + 0.24 * facet, 0.28 + 0.56 * (1.0 - facet)], -1)
        e2 = np.clip((0.34 - diag) * 2.6, 0.0, 1.0)[..., None] * np.array([0.62, 0.24, 0.95])
        e3 = (0.55 + 0.45 * facet)[..., None] * np.array([1.0, 0.76, 0.28])
        e0 = np.clip((0.24 - fil) * 2.4, 0.0, 1.0)[..., None] * np.array([0.45, 0.26, 0.05])
        e1 = np.zeros_like(e0)
        h_val = np.where(m0, 0.65 * fil + 0.15 * brush, np.where(m1, 0.55 * diag + 0.10 * brush, np.where(m2, 0.45 * diag, 0.92 * facet)))
    else:  # vyr
        # Obsidian-emerald chitin plate + jungle bronze-gold vine trim + dark moss under-sleeve + glowing jade heart
        c0 = np.stack([(0.08 + 0.12 * scale_pat) * brush, (0.28 + 0.24 * scale_pat) * brush, (0.18 + 0.14 * scale_pat) * brush], -1)
        c1 = np.stack([(0.72 + 0.20 * fil) * brush, (0.56 + 0.18 * fil) * brush, (0.22 + 0.10 * fil) * brush], -1)
        c2 = np.stack([0.05 + 0.05 * scale_pat, 0.14 + 0.14 * scale_pat, 0.10 + 0.10 * scale_pat], -1)
        c3 = np.stack([0.18 + 0.34 * facet, 0.96 * np.ones_like(facet), 0.56 + 0.38 * facet], -1)
        e2 = np.clip((0.35 - scale_pat) * 3.0, 0.0, 1.0)[..., None] * np.array([0.06, 0.86, 0.46])
        e3 = (0.58 + 0.42 * facet)[..., None] * np.array([0.14, 1.0, 0.58])
        e0 = np.clip((0.30 - scale_pat) * 2.8, 0.0, 1.0)[..., None] * np.array([0.04, 0.62, 0.34])
        e1 = np.zeros_like(e0)
        h_val = np.where(m0, 0.72 * scale_pat + 0.10 * brush, np.where(m1, 0.60 * fil + 0.15 * brush, np.where(m2, 0.45 * scale_pat, 0.92 * facet)))

    for mask, col, em in [(m0, c0, e0), (m1, c1, e1), (m2, c2, e2), (m3, c3, e3)]:
        alb[mask] = np.clip(col[mask], 0.0, 1.0)
        emi[mask] = np.clip(em[mask], 0.0, 1.0)
    hgt[:] = h_val

    p_alb = os.path.join(out_dir, f"equip_{theme}_albedo.jpg")
    p_emi = os.path.join(out_dir, f"equip_{theme}_emissive.jpg")
    p_nrm = os.path.join(out_dir, f"equip_{theme}_normal.png")
    Image.fromarray((alb * 255.0).astype(np.uint8), "RGB").save(p_alb, "JPEG", quality=90, optimize=True)
    Image.fromarray((emi * 255.0).astype(np.uint8), "RGB").save(p_emi, "JPEG", quality=88, optimize=True)
    _height_to_normal(hgt, strength=3.0, dst_path=p_nrm)
    return {"albedo": p_alb, "emissive": p_emi, "normal": p_nrm}


def _make_stone_tex(name: str, base_rgb, vein_rgb, emi_rgb, size: int = 256):
    import numpy as np
    from PIL import Image

    yy, xx = np.mgrid[0:size, 0:size].astype(np.float32)
    u = xx / float(size - 1)
    v = yy / float(size - 1)
    rng = np.random.default_rng(abs(hash(name)) % (2**31))
    noise = rng.normal(0.0, 0.055, (size, size)).astype(np.float32)
    macro = 0.5 + 0.5 * np.sin(u * math.pi * 6.0 + np.cos(v * math.pi * 4.0) * 1.4)
    vein = np.exp(-((np.sin((u * 3.0 + v * 2.0 + macro * 0.25) * math.pi) * 9.0) ** 2))
    alb = np.clip(
        np.array(base_rgb, dtype=np.float32)[None, None, :] * (0.78 + 0.36 * macro[..., None] + noise[..., None])
        + vein[..., None] * np.array(vein_rgb, dtype=np.float32) * 0.65,
        0.0,
        1.0,
    )
    emi = np.clip(vein[..., None] * np.array(emi_rgb, dtype=np.float32), 0.0, 1.0)
    p_alb = os.path.join(TEX_WORK, f"stone_{name}_alb.jpg")
    p_emi = os.path.join(TEX_WORK, f"stone_{name}_emi.jpg")
    Image.fromarray((alb * 255.0).astype(np.uint8), "RGB").save(p_alb, "JPEG", quality=85, optimize=True)
    Image.fromarray((emi * 255.0).astype(np.uint8), "RGB").save(p_emi, "JPEG", quality=82, optimize=True)
    return {"albedo": p_alb, "emissive": p_emi}


def stage_prepare_textures() -> Dict[str, Any]:
    if os.path.isdir(TEX_WORK):
        shutil.rmtree(TEX_WORK)
    os.makedirs(TEX_WORK, exist_ok=True)
    manifest: Dict[str, Any] = {}

    mt = os.path.join(RES, "Textures", "Monsters")
    # 2. Miragem Void Beetle (prismatic desert glass / gold)
    _recolor_and_save(
        os.path.join(mt, "monster_void_beetle_albedo.png"),
        os.path.join(TEX_WORK, "miragem_beetle_alb.jpg"),
        os.path.join(TEX_WORK, "miragem_beetle_emi.jpg"),
        tint_rgb=(1.15, 0.96, 0.72),
        mix_color=(0.86, 0.72, 0.42),
        mix_strength=0.48,
        sat_boost=1.18,
        contrast=1.16,
        emi_color=(0.45, 0.92, 1.0),
        emi_thresh=0.58,
        emi_gain=0.85,
        size=512,
    )
    # 4. Miragem Abyssal Eye (crystal cyan / violet mirage)
    _recolor_and_save(
        os.path.join(mt, "eye_whisp_albedo.png"),
        os.path.join(TEX_WORK, "miragem_eye_body_alb.jpg"),
        None,
        tint_rgb=(0.68, 0.96, 1.25),
        mix_color=(0.46, 0.34, 0.92),
        mix_strength=0.42,
        sat_boost=1.25,
        contrast=1.12,
        size=512,
    )
    _recolor_and_save(
        os.path.join(mt, "eye_whisp_fire.png"),
        os.path.join(TEX_WORK, "miragem_eye_iris_alb.jpg"),
        os.path.join(TEX_WORK, "miragem_eye_iris_emi.jpg"),
        hue_shift_matrix=[[0.15, 0.45, 0.85], [0.55, 0.78, 0.12], [0.95, 0.35, 0.25]],
        tint_rgb=(0.75, 1.05, 1.25),
        mix_color=(0.25, 0.88, 1.0),
        mix_strength=0.35,
        sat_boost=1.35,
        contrast=1.18,
        emi_color=(0.55, 0.86, 1.0),
        emi_thresh=0.22,
        emi_gain=1.0,
        size=512,
    )
    # 5. Vyr Carnivore Bloom (bioluminescent jade / magenta flora)
    _recolor_and_save(
        os.path.join(mt, "monster_carnivore_plant_head_albedo.png"),
        os.path.join(TEX_WORK, "vyr_bloom_head_alb.jpg"),
        os.path.join(TEX_WORK, "vyr_bloom_head_emi.jpg"),
        tint_rgb=(1.22, 0.62, 1.15),
        mix_color=(0.92, 0.16, 0.66),
        mix_strength=0.52,
        sat_boost=1.35,
        contrast=1.14,
        emi_color=(1.0, 0.24, 0.78),
        emi_thresh=0.46,
        emi_gain=0.95,
        size=512,
    )
    _recolor_and_save(
        os.path.join(mt, "monster_carnivore_plant_leaves_albedo.png"),
        os.path.join(TEX_WORK, "vyr_bloom_leaves_alb.jpg"),
        os.path.join(TEX_WORK, "vyr_bloom_leaves_emi.jpg"),
        tint_rgb=(0.52, 1.22, 0.92),
        mix_color=(0.12, 0.84, 0.56),
        mix_strength=0.40,
        sat_boost=1.28,
        contrast=1.12,
        emi_color=(0.14, 0.98, 0.68),
        emi_thresh=0.50,
        emi_gain=0.78,
        size=512,
    )
    _recolor_and_save(
        os.path.join(mt, "monster_carnivore_plant_twig_albedo.png"),
        os.path.join(TEX_WORK, "vyr_bloom_stem_alb.jpg"),
        None,
        tint_rgb=(0.45, 0.95, 0.72),
        mix_color=(0.08, 0.34, 0.26),
        mix_strength=0.45,
        sat_boost=1.15,
        contrast=1.10,
        size=512,
    )
    # 6. Vyr Venom Stalker (verdant toxic emerald / obsidian)
    _recolor_and_save(
        os.path.join(mt, "monster_venom_stalker_albedo.png"),
        os.path.join(TEX_WORK, "vyr_stalker_alb.jpg"),
        os.path.join(TEX_WORK, "vyr_stalker_emi.jpg"),
        tint_rgb=(0.48, 1.25, 0.66),
        mix_color=(0.08, 0.42, 0.22),
        mix_strength=0.44,
        sat_boost=1.35,
        contrast=1.22,
        emi_color=(0.18, 1.0, 0.44),
        emi_thresh=0.42,
        emi_gain=0.95,
        size=512,
    )
    # 7. Vyr Crystal Wyvern (emerald-aqua crystalline wings)
    _recolor_and_save(
        os.path.join(mt, "monster_crystal_wyvern_albedo.png"),
        os.path.join(TEX_WORK, "vyr_wyvern_alb.jpg"),
        os.path.join(TEX_WORK, "vyr_wyvern_emi.jpg"),
        tint_rgb=(0.50, 1.22, 1.12),
        mix_color=(0.14, 0.86, 0.76),
        mix_strength=0.42,
        sat_boost=1.32,
        contrast=1.14,
        emi_color=(0.20, 1.0, 0.84),
        emi_thresh=0.48,
        emi_gain=0.88,
        size=512,
    )

    # Group B — 4 Legendary NPC biome-graded 512x512 embedded textures
    lt = os.path.join(RES, "Models", "Characters", "Legendaries", "Textures")
    npc_grades = {
        "Legendary_03_DanteFerros": dict(tint_rgb=(1.08, 0.96, 0.88), mix_color=(0.76, 0.42, 0.24), mix_strength=0.14, emi_color=(1.0, 0.62, 0.18)),
        "Legendary_06_RheaVoss": dict(tint_rgb=(0.88, 0.98, 1.12), mix_color=(0.22, 0.56, 0.92), mix_strength=0.16, emi_color=(0.20, 0.92, 1.0)),
        "Legendary_04_LucienVey": dict(tint_rgb=(1.10, 1.02, 0.84), mix_color=(0.86, 0.70, 0.34), mix_strength=0.16, emi_color=(1.0, 0.82, 0.36)),
        "Legendary_05_NyraAstria": dict(tint_rgb=(0.86, 1.12, 0.94), mix_color=(0.16, 0.76, 0.48), mix_strength=0.16, emi_color=(0.18, 1.0, 0.62)),
    }
    for leg, cfg in npc_grades.items():
        _recolor_and_save(
            os.path.join(lt, f"{leg}_albedo.png"),
            os.path.join(TEX_WORK, f"{leg}_alb.jpg"),
            None,
            tint_rgb=cfg["tint_rgb"],
            mix_color=cfg["mix_color"],
            mix_strength=cfg["mix_strength"],
            sat_boost=1.12,
            contrast=1.06,
            size=512,
            jpg_q=86,
        )
        ep = os.path.join(lt, f"{leg}_emissive.png")
        if os.path.isfile(ep):
            _recolor_and_save(
                ep,
                os.path.join(TEX_WORK, f"{leg}_emi.jpg"),
                None,
                tint_rgb=cfg["emi_color"],
                mix_color=cfg["emi_color"],
                mix_strength=0.30,
                sat_boost=1.20,
                contrast=1.10,
                size=256,
                jpg_q=80,
            )

    # Group B — 4 Destiny Crystal textures (512x512 JPEG from 4K source PNGs)
    ct = os.path.join(RES, "Textures", "Crystals")
    c_grades = {
        "cristal_destino_03": ((0.72, 1.10, 1.25), (0.18, 0.86, 1.0)),
        "cristal_destino_04": ((0.78, 0.98, 1.28), (0.28, 0.76, 1.0)),
        "cristal_destino_05": ((1.18, 0.98, 0.78), (1.0, 0.78, 0.34)),
        "cristal_destino_06": ((0.72, 1.22, 0.92), (0.22, 1.0, 0.56)),
    }
    for cname, (tint, ec) in c_grades.items():
        _recolor_and_save(
            os.path.join(ct, f"{cname}_albedo.png"),
            os.path.join(TEX_WORK, f"{cname}_alb.jpg"),
            os.path.join(TEX_WORK, f"{cname}_emi.jpg"),
            tint_rgb=tint,
            mix_color=ec,
            mix_strength=0.22,
            sat_boost=1.24,
            contrast=1.14,
            emi_color=ec,
            emi_thresh=0.34,
            emi_gain=0.92,
            size=512,
            jpg_q=86,
        )

    # Altar stonework textures
    manifest["stones"] = {
        "ferrum": _make_stone_tex("ferrum", (0.22, 0.23, 0.26), (0.76, 0.52, 0.22), (0.0, 0.0, 0.0)),
        "nozero": _make_stone_tex("nozero", (0.11, 0.13, 0.19), (0.18, 0.74, 0.98), (0.08, 0.58, 0.90)),
        "miragem": _make_stone_tex("miragem", (0.78, 0.72, 0.62), (0.94, 0.74, 0.32), (0.35, 0.22, 0.05)),
        "vyr": _make_stone_tex("vyr", (0.18, 0.23, 0.19), (0.18, 0.76, 0.44), (0.08, 0.58, 0.30)),
    }

    # Group C — 3 Equipment 512x512 PBR atlases
    manifest["equip"] = {
        "nozero": _make_equip_atlas("nozero", TEX_WORK, size=512),
        "miragem": _make_equip_atlas("miragem", TEX_WORK, size=512),
        "vyr": _make_equip_atlas("vyr", TEX_WORK, size=512),
    }

    mp = os.path.join(TEX_WORK, "manifest.json")
    with open(mp, "w") as f:
        json.dump(manifest, f, indent=2)
    print(f"[stage1] Prepared textures in {TEX_WORK}")
    return manifest


# ===========================================================================
# STAGE 2 — Blender 4.0.2 Sculpting, Material Tuning, Export & Inspection
# ===========================================================================

def _blender_main(tex_dir: str):
    import bmesh
    import bpy
    from mathutils import Euler, Matrix, Vector

    with open(os.path.join(tex_dir, "manifest.json")) as f:
        tex_manifest = json.load(f)

    def clear_scene():
        bpy.ops.wm.read_factory_settings(use_empty=True)

    def load_img(path: str, colorspace: str = "sRGB"):
        img = bpy.data.images.load(path, check_existing=True)
        try:
            img.colorspace_settings.name = colorspace
        except Exception:
            pass
        try:
            img.pack()
        except Exception:
            pass
        return img

    def make_mat_solid(name, base_color, metallic=0.0, roughness=0.45, emi_color=None, emi_strength=0.0):
        mat = bpy.data.materials.new(name=name)
        mat.use_nodes = True
        nt = mat.node_tree
        nt.nodes.clear()
        out = nt.nodes.new("ShaderNodeOutputMaterial")
        bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
        bsdf.inputs["Base Color"].default_value = (*base_color, 1.0)
        bsdf.inputs["Metallic"].default_value = metallic
        bsdf.inputs["Roughness"].default_value = roughness
        if emi_color is not None and emi_strength > 0.0:
            bsdf.inputs["Emission Color"].default_value = (*emi_color, 1.0)
            bsdf.inputs["Emission Strength"].default_value = emi_strength
        nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])
        return mat

    def make_mat_textured(name, alb_path, emi_path=None, nrm_path=None, metallic=0.25, roughness=0.42, emi_strength=1.25):
        mat = bpy.data.materials.new(name=name)
        mat.use_nodes = True
        nt = mat.node_tree
        nt.nodes.clear()
        out = nt.nodes.new("ShaderNodeOutputMaterial")
        bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
        bsdf.inputs["Metallic"].default_value = metallic
        bsdf.inputs["Roughness"].default_value = roughness

        tex_alb = nt.nodes.new("ShaderNodeTexImage")
        tex_alb.image = load_img(alb_path, "sRGB")
        nt.links.new(tex_alb.outputs["Color"], bsdf.inputs["Base Color"])

        if emi_path and os.path.isfile(emi_path):
            tex_emi = nt.nodes.new("ShaderNodeTexImage")
            tex_emi.image = load_img(emi_path, "sRGB")
            nt.links.new(tex_emi.outputs["Color"], bsdf.inputs["Emission Color"])
            bsdf.inputs["Emission Strength"].default_value = emi_strength

        if nrm_path and os.path.isfile(nrm_path):
            tex_nrm = nt.nodes.new("ShaderNodeTexImage")
            tex_nrm.image = load_img(nrm_path, "Non-Color")
            nrm_node = nt.nodes.new("ShaderNodeNormalMap")
            nrm_node.inputs["Strength"].default_value = 0.85
            nt.links.new(tex_nrm.outputs["Color"], nrm_node.inputs["Color"])
            nt.links.new(nrm_node.outputs["Normal"], bsdf.inputs["Normal"])

        nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])
        return mat

    def world_bbox(objs):
        mn = Vector((1e9, 1e9, 1e9))
        mx = Vector((-1e9, -1e9, -1e9))
        for o in objs:
            if o.type != "MESH":
                continue
            for c in o.bound_box:
                wc = o.matrix_world @ Vector(c)
                mn.x = min(mn.x, wc.x); mn.y = min(mn.y, wc.y); mn.z = min(mn.z, wc.z)
                mx.x = max(mx.x, wc.x); mx.y = max(mx.y, wc.y); mx.z = max(mx.z, wc.z)
        return mn, mx

    def tri_count(objs=None):
        if objs is None:
            objs = [o for o in bpy.data.objects if o.type == "MESH"]
        return sum(sum(max(1, len(p.vertices) - 2) for p in o.data.polygons) for o in objs)

    def apply_decimate(obj, ratio: float, delimit_uv: bool = True):
        if ratio >= 0.999 or len(obj.data.polygons) < 400:
            return
        bpy.ops.object.select_all(action="DESELECT")
        obj.select_set(True)
        bpy.context.view_layer.objects.active = obj
        if not delimit_uv:
            bpy.ops.object.mode_set(mode="EDIT")
            bpy.ops.mesh.select_all(action="SELECT")
            bpy.ops.mesh.remove_doubles(threshold=0.0005, use_unselected=False)
            bpy.ops.object.mode_set(mode="OBJECT")
        mod = obj.modifiers.new(name="DecLean", type="DECIMATE")
        mod.decimate_type = "COLLAPSE"
        mod.ratio = ratio
        mod.use_collapse_triangulate = True
        if delimit_uv and obj.data.uv_layers:
            mod.delimit = {"UV"}
        bpy.ops.object.modifier_move_to_index(modifier=mod.name, index=0)
        bpy.ops.object.modifier_apply(modifier=mod.name)

    def surface_z_at(meshes, x: float, y: float, radius: float = 0.20, default_z: float = 1.0) -> float:
        """Return max world Z of mesh vertices within XY radius of (x, y) for flush accent seating."""
        best_z = None
        r2 = radius * radius
        for m in meshes:
            mw = m.matrix_world
            for v in m.data.vertices:
                wv = mw @ v.co
                dx = wv.x - x
                dy = wv.y - y
                if dx * dx + dy * dy <= r2:
                    if best_z is None or wv.z > best_z:
                        best_z = wv.z
        return best_z if best_z is not None else default_z

    def find_best_bone_near(arm, world_pos: Vector, prefer_keywords=()):
        best_name = arm.data.bones[0].name
        best_score = -1e9
        for b in arm.data.bones:
            nl = b.name.lower()
            wp = arm.matrix_world @ ((b.head_local + b.tail_local) * 0.5)
            d = (wp - world_pos).length
            kw_bonus = 3.0 if any(k in nl for k in prefer_keywords) else 0.0
            score = kw_bonus - d
            if score > best_score:
                best_score = score
                best_name = b.name
        return best_name

    def add_rigid_accent_mesh(name: str, bm, mat, arm, bone_name: str):
        mesh = bpy.data.meshes.new(name)
        bm.normal_update()
        bm.to_mesh(mesh)
        bm.free()
        obj = bpy.data.objects.new(name, mesh)
        bpy.context.collection.objects.link(obj)
        obj.data.materials.append(mat)
        # Match armature transform space cleanly by converting verts from world into obj/arm local
        if arm is not None:
            inv = arm.matrix_world.inverted()
            for v in obj.data.vertices:
                v.co = inv @ v.co
            obj.parent = arm
            obj.matrix_parent_inverse = Matrix.Identity(4)
            vg = obj.vertex_groups.new(name=bone_name)
            vg.add(list(range(len(obj.data.vertices))), 1.0, "REPLACE")
            mod = obj.modifiers.new("Armature", "ARMATURE")
            mod.object = arm
        # Flat/auto normals for crisp facets
        for p in obj.data.polygons:
            p.use_smooth = False
        return obj

    def add_faceted_crystal(bm, center: Vector, radius: float, height: float, sides: int = 6, rot_euler=(0, 0, 0)):
        mat_x = Matrix.Translation(center) @ Euler(rot_euler, "XYZ").to_matrix().to_4x4()
        top = bm.verts.new(mat_x @ Vector((0, 0, height * 0.5)))
        bot = bm.verts.new(mat_x @ Vector((0, 0, -height * 0.5)))
        r_top = []
        r_bot = []
        for i in range(sides):
            ang = i * 2.0 * math.pi / sides
            ca, sa = math.cos(ang), math.sin(ang)
            r_top.append(bm.verts.new(mat_x @ Vector((radius * 0.85 * ca, radius * 0.85 * sa, height * 0.22))))
            r_bot.append(bm.verts.new(mat_x @ Vector((radius * ca, radius * sa, -height * 0.16))))
        for i in range(sides):
            j = (i + 1) % sides
            bm.faces.new((top, r_top[i], r_top[j]))
            bm.faces.new((r_top[i], r_bot[i], r_bot[j], r_top[j]))
            bm.faces.new((bot, r_bot[j], r_bot[i]))

    def add_ring_prism(bm, center: Vector, major_r: float, minor_r: float, segs: int = 32, sides: int = 6, rot_euler=(0, 0, 0)):
        mat_x = Matrix.Translation(center) @ Euler(rot_euler, "XYZ").to_matrix().to_4x4()
        rings = []
        for i in range(segs):
            a = i * 2.0 * math.pi / segs
            ca, sa = math.cos(a), math.sin(a)
            ring = []
            for j in range(sides):
                b = j * 2.0 * math.pi / sides
                rr = major_r + minor_r * math.cos(b)
                zz = minor_r * math.sin(b)
                ring.append(bm.verts.new(mat_x @ Vector((rr * ca, rr * sa, zz))))
            rings.append(ring)
        for i in range(segs):
            ni = (i + 1) % segs
            for j in range(sides):
                nj = (j + 1) % sides
                bm.faces.new((rings[i][j], rings[ni][j], rings[ni][nj], rings[i][nj]))

    def add_box_uv_if_missing(obj, band_v_min=0.02, band_v_max=0.32):
        me = obj.data
        uv = me.uv_layers.active or me.uv_layers.new(name="UVMap")
        vs = [v.co for v in me.vertices]
        if not vs:
            return
        mn_x = min(v.x for v in vs); mx_x = max(v.x for v in vs)
        mn_y = min(v.y for v in vs); mx_y = max(v.y for v in vs)
        mn_z = min(v.z for v in vs); mx_z = max(v.z for v in vs)
        span_x = max(1e-4, mx_x - mn_x)
        span_z = max(1e-4, mx_z - mn_z)
        for poly in me.polygons:
            for li in poly.loop_indices:
                v = me.vertices[me.loops[li].vertex_index].co
                u = (v.x - mn_x) / span_x
                t = (v.z - mn_z) / span_z
                uv.data[li].uv = (u, band_v_min + t * (band_v_max - band_v_min))

    def set_face_uv_band(bm, faces, band_v_min: float, band_v_max: float):
        uv_layer = bm.loops.layers.uv.verify()
        for f in faces:
            n = f.normal
            use_yz = abs(n.x) > 0.72
            for loop in f.loops:
                co = loop.vert.co
                u = (math.atan2(co.y, co.x) / (2.0 * math.pi) + 0.5) if not use_yz else ((co.y + 0.4) * 1.6)
                t = max(0.0, min(1.0, (co.z + 0.36) / 0.72))
                loop[uv_layer].uv = (u % 1.0, band_v_min + t * (band_v_max - band_v_min))

    def make_revolved_profile(bm, profile_rz, segs=36, open_arc_rad=None, cap_ends=True):
        """Revolve (r, z) CCW profile around Z axis. Angle 0 is -Y (front brow in Blender ref space)."""
        if open_arc_rad is None:
            ang_start, ang_end = 0.0, 2.0 * math.pi
            closed = True
        else:
            ang_start = -open_arc_rad * 0.5
            ang_end = open_arc_rad * 0.5
            closed = False
        rings = []
        n_steps = segs if closed else segs + 1
        for i in range(n_steps):
            t = i / float(segs)
            theta = ang_start + (ang_end - ang_start) * t
            # theta=0 -> (0, -r) so front points along -Y (matching elm_t3 / elm_t4!)
            x_dir = math.sin(theta)
            y_dir = -math.cos(theta)
            ring = [bm.verts.new((r * x_dir, r * y_dir, z)) for (r, z) in profile_rz]
            rings.append(ring)
        faces = []
        np_len = len(profile_rz)
        ring_cnt = segs if closed else segs
        for i in range(ring_cnt):
            ni = (i + 1) % len(rings) if closed else i + 1
            for j in range(np_len):
                nj = (j + 1) % np_len
                faces.append(bm.faces.new((rings[i][j], rings[ni][j], rings[ni][nj], rings[i][nj])))
        if not closed and cap_ends:
            faces.append(bm.faces.new(list(reversed(rings[0]))))
            faces.append(bm.faces.new(rings[-1]))
        return faces

    def add_tapered_prism(bm, p0: Vector, p1: Vector, w0: float, d0: float, w1: float, d1: float, sides: int = 6):
        axis = p1 - p0
        length = axis.length
        if length < 1e-5:
            return []
        z_ax = axis.normalized()
        up = Vector((0, 1, 0)) if abs(z_ax.y) < 0.85 else Vector((1, 0, 0))
        x_ax = up.cross(z_ax).normalized()
        y_ax = z_ax.cross(x_ax).normalized()
        r0, r1 = [], []
        for i in range(sides):
            a = i * 2.0 * math.pi / sides
            ca, sa = math.cos(a), math.sin(a)
            r0.append(bm.verts.new(p0 + x_ax * (w0 * ca) + y_ax * (d0 * sa)))
            r1.append(bm.verts.new(p1 + x_ax * (w1 * ca) + y_ax * (d1 * sa)))
        faces = []
        for i in range(sides):
            j = (i + 1) % sides
            faces.append(bm.faces.new((r0[i], r0[j], r1[j], r1[i])))
        faces.append(bm.faces.new(list(reversed(r0))))
        faces.append(bm.faces.new(r1))
        return faces

    def add_curved_loft(bm, spine_pts, radii_xy, sides: int = 12, cap_start=True, cap_end=True):
        """Loft elliptical closed tube along 3D spine points."""
        rings = []
        n = len(spine_pts)
        for i in range(n):
            if i == 0:
                t = (spine_pts[1] - spine_pts[0]).normalized()
            elif i == n - 1:
                t = (spine_pts[-1] - spine_pts[-2]).normalized()
            else:
                t = (spine_pts[i + 1] - spine_pts[i - 1]).normalized()
            ref = Vector((0, 1, 0)) if abs(t.y) < 0.88 else Vector((1, 0, 0))
            bx = ref.cross(t).normalized()
            by = t.cross(bx).normalized()
            rx, ry = radii_xy[i]
            ring = []
            for j in range(sides):
                a = j * 2.0 * math.pi / sides
                ring.append(bm.verts.new(spine_pts[i] + bx * (rx * math.cos(a)) + by * (ry * math.sin(a))))
            rings.append(ring)
        faces = []
        for i in range(n - 1):
            for j in range(sides):
                nj = (j + 1) % sides
                faces.append(bm.faces.new((rings[i][j], rings[i][nj], rings[i + 1][nj], rings[i + 1][j])))
        if cap_start:
            faces.append(bm.faces.new(list(reversed(rings[0]))))
        if cap_end:
            faces.append(bm.faces.new(rings[-1]))
        return faces

    def normalize_display_fit(obj, target_half_span: float = 0.36):
        """Center object at origin and scale uniformly so max half-extent equals target_half_span."""
        bpy.ops.object.select_all(action="DESELECT")
        obj.select_set(True)
        bpy.context.view_layer.objects.active = obj
        vs = [v.co for v in obj.data.vertices]
        mn = Vector((min(v.x for v in vs), min(v.y for v in vs), min(v.z for v in vs)))
        mx = Vector((max(v.x for v in vs), max(v.y for v in vs), max(v.z for v in vs)))
        ctr = (mn + mx) * 0.5
        half_ext = max(mx.x - mn.x, mx.y - mn.y, mx.z - mn.z) * 0.5
        s = target_half_span / max(1e-5, half_ext)
        for v in obj.data.vertices:
            v.co = (v.co - ctr) * s
        obj.data.update()

    def build_equip_nozero_diadem():
        clear_scene()
        bm = bmesh.new()
        bm.loops.layers.uv.verify()

        def mark_smooth(faces, smooth: bool):
            for f in faces:
                f.smooth = smooth

        # Open-back circlet band spanning ~248 deg around front (-Y)
        prof = [
            (0.242, -0.056), (0.268, -0.056), (0.284, -0.036),
            (0.276, -0.015), (0.276, 0.018), (0.286, 0.041),
            (0.268, 0.058), (0.242, 0.052), (0.235, 0.0),
        ]
        f_band = make_revolved_profile(bm, prof, segs=56, open_arc_rad=math.radians(248))
        set_face_uv_band(bm, f_band, 0.02, 0.32)
        mark_smooth(f_band, True)

        # Secondary outer silver-platinum bevel ribs along lower/upper brow rim
        for z_off, rad_off, thick in [(-0.044, 0.019, 0.012), (0.047, 0.017, 0.011)]:
            r_prof = [
                (0.268 + rad_off - thick, z_off - thick * 0.8),
                (0.268 + rad_off + thick, z_off - thick * 0.5),
                (0.268 + rad_off + thick * 1.15, z_off + thick * 0.5),
                (0.268 + rad_off - thick, z_off + thick * 0.8),
            ]
            f_rim = make_revolved_profile(bm, r_prof, segs=48, open_arc_rad=math.radians(242))
            set_face_uv_band(bm, f_rim, 0.36, 0.62)
            mark_smooth(f_rim, True)

        # Dark recessed rune channel inside the brow plate
        ch_prof = [(0.268, -0.018), (0.280, -0.015), (0.280, 0.016), (0.268, 0.020)]
        f_ch = make_revolved_profile(bm, ch_prof, segs=44, open_arc_rad=math.radians(204))
        set_face_uv_band(bm, f_ch, 0.66, 0.82)
        mark_smooth(f_ch, True)

        # Tall central geometric prism spire at front (-Y) + 8 graduated brow spires
        spire_specs = [
            (0.0, 0.258, 0.04, 0.295, 0.044, 0.018, 0.008),
            (-20, 0.264, 0.04, 0.232, 0.032, 0.014, 0.006),
            (20, 0.264, 0.04, 0.232, 0.032, 0.014, 0.006),
            (-42, 0.270, 0.036, 0.184, 0.028, 0.012, 0.005),
            (42, 0.270, 0.036, 0.184, 0.028, 0.012, 0.005),
            (-66, 0.275, 0.032, 0.146, 0.024, 0.011, 0.005),
            (66, 0.275, 0.032, 0.146, 0.024, 0.011, 0.005),
            (-92, 0.278, 0.028, 0.112, 0.020, 0.010, 0.005),
            (92, 0.278, 0.028, 0.112, 0.020, 0.010, 0.005),
        ]
        for deg, r, z0, h, w0, d0, tip in spire_specs:
            th = math.radians(deg)
            p0 = Vector((r * math.sin(th), -r * math.cos(th), z0))
            out_dir = Vector((math.sin(th), -math.cos(th), 0.18)).normalized()
            p1 = p0 + out_dir * (h * 0.24) + Vector((0, 0, h))
            fs = add_tapered_prism(bm, p0, p1, w0, d0, tip, tip * 0.7, sides=8)
            set_face_uv_band(bm, fs, 0.36 if abs(deg) > 0 else 0.86, 0.62 if abs(deg) > 0 else 0.98)
            mark_smooth(fs, False)

        # Twin layered winged temple fins sweeping UP & BACK (matching elm_t3_diadema_astral silhouette!)
        for side in (-1.0, 1.0):
            for tier, (y_off, z_lift, rad_x) in enumerate([(0.02, 0.31, 0.35), (0.11, 0.23, 0.33), (0.19, 0.15, 0.30)]):
                pts = [
                    Vector((side * 0.26, -0.02 + y_off * 0.4, 0.02)),
                    Vector((side * 0.30, 0.03 + y_off * 0.55, 0.06 + z_lift * 0.18)),
                    Vector((side * 0.33, 0.10 + y_off * 0.72, 0.12 + z_lift * 0.42)),
                    Vector((side * rad_x, 0.19 + y_off * 0.90, 0.19 + z_lift * 0.68)),
                    Vector((side * (rad_x - 0.025), 0.25 + y_off, 0.25 + z_lift * 0.80)),
                    Vector((side * (rad_x - 0.05), 0.29 + y_off, 0.29 + z_lift * 0.88)),
                ]
                rads = [(0.026, 0.012), (0.031, 0.012), (0.030, 0.010), (0.023, 0.008), (0.014, 0.006), (0.005, 0.004)]
                fw = add_curved_loft(bm, pts, rads, sides=12)
                set_face_uv_band(bm, fw, 0.04 if tier % 2 == 0 else 0.36, 0.30 if tier % 2 == 0 else 0.62)
                mark_smooth(fw, True)

        # Floating central faceted octahedron chrono-core gem + twin tilted astrolabe rings
        f_before = set(bm.faces)
        add_faceted_crystal(bm, Vector((0, -0.285, 0.118)), radius=0.050, height=0.148, sides=8, rot_euler=(0.1, 0, 0))
        nf = [f for f in bm.faces if f not in f_before]
        set_face_uv_band(bm, nf, 0.86, 0.99)
        mark_smooth(nf, False)

        for rx, ry in [(0.42, 0.35), (-0.42, -0.35), (0.05, 0.0)]:
            f_before = set(bm.faces)
            add_ring_prism(bm, Vector((0, -0.285, 0.118)), major_r=0.086 if rx != 0.05 else 0.068, minor_r=0.0065, segs=40, sides=8, rot_euler=(math.pi * 0.5 + rx, ry, 0))
            nf = [f for f in bm.faces if f not in f_before]
            set_face_uv_band(bm, nf, 0.36, 0.62)
            mark_smooth(nf, True)

        # Hanging front brow crystal teardrop + 6 orbiting side chrono-prism studs
        f_before = set(bm.faces)
        add_faceted_crystal(bm, Vector((0, -0.292, -0.078)), radius=0.022, height=0.070, sides=8)
        nf = [f for f in bm.faces if f not in f_before]
        set_face_uv_band(bm, nf, 0.86, 0.99)
        mark_smooth(nf, False)

        for deg in (-32, 32, -54, 54, -78, 78):
            th = math.radians(deg)
            f_before = set(bm.faces)
            c = Vector((0.296 * math.sin(th), -0.296 * math.cos(th), 0.004))
            add_faceted_crystal(bm, c, radius=0.018, height=0.058, sides=8, rot_euler=(0, 0, -th))
            nf = [f for f in bm.faces if f not in f_before]
            set_face_uv_band(bm, nf, 0.86, 0.99)
            mark_smooth(nf, False)

        me = bpy.data.meshes.new("boss_diadema_prisma_nozero_Mesh")
        bm.normal_update()
        bm.to_mesh(me)
        bm.free()
        obj = bpy.data.objects.new("boss_diadema_prisma_nozero", me)
        bpy.context.collection.objects.link(obj)
        eq = tex_manifest["equip"]["nozero"]
        obj.data.materials.append(make_mat_textured("Mat_Boss_Diadema_NoZero", eq["albedo"], eq["emissive"], eq["normal"], metallic=0.82, roughness=0.22, emi_strength=1.55))
        normalize_display_fit(obj, 0.36)
        return obj

    def build_equip_miragem_crown():
        clear_scene()
        bm = bmesh.new()
        bm.loops.layers.uv.verify()

        def mark_smooth(faces, smooth: bool):
            for f in faces:
                f.smooth = smooth

        # Royal closed antique gold crown band
        prof = [
            (0.225, -0.105), (0.258, -0.105), (0.275, -0.082),
            (0.264, -0.052), (0.268, 0.012), (0.286, 0.048),
            (0.266, 0.068), (0.228, 0.055), (0.222, -0.025),
        ]
        f_band = make_revolved_profile(bm, prof, segs=56, open_arc_rad=None)
        set_face_uv_band(bm, f_band, 0.02, 0.32)
        mark_smooth(f_band, True)

        # Pearl-opal rolled torus moldings (lower & upper gallery rims)
        for z_off, rad, min_r in [(-0.088, 0.270, 0.016), (0.055, 0.278, 0.015)]:
            f_before = set(bm.faces)
            add_ring_prism(bm, Vector((0, 0, z_off)), major_r=rad, minor_r=min_r, segs=48, sides=10)
            nf = [f for f in bm.faces if f not in f_before]
            set_face_uv_band(bm, nf, 0.36, 0.62)
            mark_smooth(nf, True)

        # Dark obsidian-violet filigree band inset
        ch_prof = [(0.262, -0.052), (0.272, -0.046), (0.272, 0.012), (0.262, 0.018)]
        f_ch = make_revolved_profile(bm, ch_prof, segs=48, open_arc_rad=None)
        set_face_uv_band(bm, f_ch, 0.66, 0.82)
        mark_smooth(f_ch, True)

        # 12 beaded opal pearl studs circling lower rim
        for i in range(12):
            ang = i * (2.0 * math.pi / 12.0) + math.pi / 12.0
            f_before = set(bm.faces)
            add_faceted_crystal(bm, Vector((0.282 * math.sin(ang), -0.282 * math.cos(ang), -0.018)), radius=0.014, height=0.026, sides=8)
            nf = [f for f in bm.faces if f not in f_before]
            set_face_uv_band(bm, nf, 0.36, 0.62)
            mark_smooth(nf, False)

        # 8 graduated solar-lotus crown rays (tallest peak at front -Y, matching elm_t4_coroa_estelar!)
        for i in range(8):
            ang = i * (2.0 * math.pi / 8.0)
            front_bias = 0.5 + 0.5 * math.cos(ang)
            h = 0.14 + 0.165 * (front_bias ** 1.45)
            w = 0.032 + 0.018 * front_bias
            p0 = Vector((0.265 * math.sin(ang), -0.265 * math.cos(ang), 0.048))
            p1 = Vector(((0.275 + 0.035 * front_bias) * math.sin(ang), -(0.275 + 0.035 * front_bias) * math.cos(ang), 0.065 + h))
            fs = add_tapered_prism(bm, p0, p1, w, 0.016, 0.007, 0.006, sides=8)
            set_face_uv_band(bm, fs, 0.02, 0.32)
            mark_smooth(fs, False)
            # Crown ray gem bead near each tip
            f_before = set(bm.faces)
            mid = p0.lerp(p1, 0.45) + Vector((0.016 * math.sin(ang), -0.016 * math.cos(ang), 0))
            add_faceted_crystal(bm, mid, radius=0.014 + 0.006 * front_bias, height=0.048 + 0.02 * front_bias, sides=8, rot_euler=(0, 0, -ang))
            nf = [f for f in bm.faces if f not in f_before]
            set_face_uv_band(bm, nf, 0.86, 0.99)
            mark_smooth(nf, False)

        # Sculpted front sphinx-oracle sunburst halo + 8 sunburst spokes + levitating desert-glass eye prism!
        f_before = set(bm.faces)
        add_ring_prism(bm, Vector((0, -0.292, 0.148)), major_r=0.088, minor_r=0.012, segs=40, sides=10, rot_euler=(math.pi * 0.5, 0, 0))
        nf = [f for f in bm.faces if f not in f_before]
        set_face_uv_band(bm, nf, 0.02, 0.32)
        mark_smooth(nf, True)

        for k in range(8):
            a = k * (math.pi * 0.25)
            p_in = Vector((0.088 * math.cos(a), -0.292, 0.148 + 0.088 * math.sin(a)))
            p_out = Vector((0.132 * math.cos(a), -0.296, 0.148 + 0.132 * math.sin(a)))
            fs = add_tapered_prism(bm, p_in, p_out, 0.012, 0.008, 0.003, 0.003, sides=6)
            set_face_uv_band(bm, fs, 0.02, 0.32)
            mark_smooth(fs, False)

        f_before = set(bm.faces)
        add_faceted_crystal(bm, Vector((0, -0.292, 0.148)), radius=0.050, height=0.120, sides=8)
        nf = [f for f in bm.faces if f not in f_before]
        set_face_uv_band(bm, nf, 0.86, 0.99)
        mark_smooth(nf, False)

        # 4 mirrored opal inner dome arch ribs converging to zenith finial
        for i in range(4):
            ang = i * (math.pi * 0.5) + math.pi * 0.25
            pts = []
            rads = []
            for s in range(9):
                t = s / 8.0
                rr = 0.252 * math.cos(t * math.pi * 0.48)
                zz = 0.055 + 0.225 * math.sin(t * math.pi * 0.5)
                pts.append(Vector((rr * math.sin(ang), -rr * math.cos(ang), zz)))
                rads.append((0.018 * (1.0 - 0.35 * t), 0.010))
            fa = add_curved_loft(bm, pts, rads, sides=10)
            set_face_uv_band(bm, fa, 0.36, 0.62)
            mark_smooth(fa, True)

        # Zenith oracle prism finial
        f_before = set(bm.faces)
        add_faceted_crystal(bm, Vector((0, 0, 0.305)), radius=0.036, height=0.095, sides=8)
        nf = [f for f in bm.faces if f not in f_before]
        set_face_uv_band(bm, nf, 0.86, 0.99)
        mark_smooth(nf, False)

        # Twin diamond brow pendulum drops
        for side in (-1.0, 1.0):
            f_before = set(bm.faces)
            add_faceted_crystal(bm, Vector((side * 0.255, -0.145, -0.145)), radius=0.018, height=0.070, sides=8)
            nf = [f for f in bm.faces if f not in f_before]
            set_face_uv_band(bm, nf, 0.86, 0.99)
            mark_smooth(nf, False)

        me = bpy.data.meshes.new("boss_coroa_oraculo_miragem_Mesh")
        bm.normal_update()
        bm.to_mesh(me)
        bm.free()
        obj = bpy.data.objects.new("boss_coroa_oraculo_miragem", me)
        bpy.context.collection.objects.link(obj)
        eq = tex_manifest["equip"]["miragem"]
        obj.data.materials.append(make_mat_textured("Mat_Boss_Coroa_Miragem", eq["albedo"], eq["emissive"], eq["normal"], metallic=0.86, roughness=0.18, emi_strength=1.45))
        normalize_display_fit(obj, 0.36)
        return obj

    def build_equip_vyr_gauntlets():
        """Symmetrical pair of armored Sovereign of Vyr gauntlets matching luv_t5_luvas_arquiteto."""
        clear_scene()
        bm = bmesh.new()
        bm.loops.layers.uv.verify()

        def mark_smooth(faces, smooth: bool):
            for f in faces:
                f.smooth = smooth

        def build_single_gauntlet(cx: float, side: float):
            # Forearm vambrace cuff (flared downward, tapering toward wrist Z=-0.02)
            cuff_pts = [
                Vector((cx, 0.0, -0.32)),
                Vector((cx, 0.0, -0.26)),
                Vector((cx, 0.0, -0.19)),
                Vector((cx, 0.0, -0.11)),
                Vector((cx, 0.0, -0.04)),
                Vector((cx, 0.0, 0.02)),
            ]
            cuff_rads = [(0.114, 0.096), (0.106, 0.091), (0.096, 0.084), (0.084, 0.074), (0.078, 0.066), (0.076, 0.062)]
            fc = add_curved_loft(bm, cuff_pts, cuff_rads, sides=16)
            set_face_uv_band(bm, fc, 0.02, 0.32)
            mark_smooth(fc, True)

            # Dark emerald under-sleeve collar peaking inside wrist/cuff rim
            sl_pts = [Vector((cx, 0.0, -0.335)), Vector((cx, 0.0, -0.18)), Vector((cx, 0.0, -0.02)), Vector((cx, 0.0, 0.14))]
            sl_rads = [(0.092, 0.076), (0.078, 0.064), (0.068, 0.054), (0.084, 0.044)]
            fsl = add_curved_loft(bm, sl_pts, sl_rads, sides=14)
            set_face_uv_band(bm, fsl, 0.66, 0.82)
            mark_smooth(fsl, True)

            # Overlapping botanical gold-trim wrist & elbow collars
            for z_ring, rx, ry in [(-0.295, 0.118, 0.100), (-0.17, 0.100, 0.088), (-0.015, 0.082, 0.068)]:
                f_before = set(bm.faces)
                pts = []
                for s in range(25):
                    a = s * 2.0 * math.pi / 24.0
                    pts.append(Vector((cx + rx * math.cos(a), ry * math.sin(a), z_ring + 0.014 * math.cos(a * 2.0))))
                add_curved_loft(bm, pts, [(0.012, 0.012)] * len(pts), sides=8, cap_start=False, cap_end=False)
                nf = [f for f in bm.faces if f not in f_before]
                set_face_uv_band(bm, nf, 0.36, 0.62)
                mark_smooth(nf, True)

            # Sculpted dorsal flared leaf-blade crests along outer forearm (double tier)
            for z0, z1, flare in [(-0.04, -0.295, 0.148), (-0.09, -0.245, 0.126)]:
                blade_p0 = Vector((cx + side * 0.088, -0.015, z0))
                blade_p1 = Vector((cx + side * flare, -0.018, z1))
                fb = add_tapered_prism(bm, blade_p0, blade_p1, 0.024, 0.014, 0.008, 0.008, sides=8)
                set_face_uv_band(bm, fb, 0.02, 0.32)
                mark_smooth(fb, False)

            # Palm & back-of-hand sculpted carapace plate
            palm_pts = [
                Vector((cx, 0.0, 0.00)),
                Vector((cx, -0.004, 0.05)),
                Vector((cx, -0.008, 0.105)),
                Vector((cx, -0.012, 0.155)),
            ]
            palm_rads = [(0.078, 0.058), (0.088, 0.056), (0.094, 0.052), (0.088, 0.044)]
            fp = add_curved_loft(bm, palm_pts, palm_rads, sides=14)
            set_face_uv_band(bm, fp, 0.02, 0.32)
            mark_smooth(fp, True)

            # Sovereign Heart Gem (glowing faceted emerald-jade crystal on back of hand -Y!)
            f_before = set(bm.faces)
            add_faceted_crystal(bm, Vector((cx, -0.064, 0.078)), radius=0.032, height=0.082, sides=8, rot_euler=(0.08, 0, 0))
            nf = [f for f in bm.faces if f not in f_before]
            set_face_uv_band(bm, nf, 0.86, 0.99)
            mark_smooth(nf, False)
            # Gold bezel around heart gem
            f_before = set(bm.faces)
            add_ring_prism(bm, Vector((cx, -0.058, 0.078)), major_r=0.036, minor_r=0.008, segs=20, sides=8, rot_euler=(math.pi * 0.5, 0, 0))
            nf = [f for f in bm.faces if f not in f_before]
            set_face_uv_band(bm, nf, 0.36, 0.62)
            mark_smooth(nf, True)

            # Knuckle guard ridge across top of palm
            kn_p0 = Vector((cx - 0.088, -0.048, 0.155))
            kn_p1 = Vector((cx + 0.088, -0.048, 0.155))
            fk = add_tapered_prism(bm, kn_p0, kn_p1, 0.022, 0.020, 0.022, 0.020, sides=8)
            set_face_uv_band(bm, fk, 0.36, 0.62)
            mark_smooth(fk, False)

            # 4 articulated armored fingers curling slightly forward (+Y)
            f_specs = [
                (-0.060, 0.165, 0.021),
                (-0.020, 0.192, 0.022),
                (0.022, 0.180, 0.021),
                (0.060, 0.148, 0.018),
            ]
            for fx_off, flen, rad in f_specs:
                fx = cx + fx_off * (-side)
                pts = [
                    Vector((fx, -0.012, 0.150)),
                    Vector((fx, -0.008, 0.150 + flen * 0.25)),
                    Vector((fx, 0.002, 0.150 + flen * 0.48)),
                    Vector((fx, 0.020, 0.150 + flen * 0.72)),
                    Vector((fx, 0.040, 0.150 + flen * 0.88)),
                    Vector((fx, 0.056, 0.150 + flen)),
                ]
                rads = [(rad, rad * 0.92), (rad * 0.94, rad * 0.88), (rad * 0.86, rad * 0.80), (rad * 0.76, rad * 0.70), (rad * 0.56, rad * 0.52), (rad * 0.36, rad * 0.34)]
                ff = add_curved_loft(bm, pts, rads, sides=10)
                set_face_uv_band(bm, ff, 0.02, 0.32)
                mark_smooth(ff, True)

                # Sharp gold claw tip
                f_before = set(bm.faces)
                fc_tip = add_tapered_prism(bm, pts[-1], pts[-1] + Vector((0, 0.028, 0.022)), rad * 0.34, rad * 0.30, 0.003, 0.003, sides=8)
                set_face_uv_band(bm, fc_tip, 0.36, 0.62)
                mark_smooth(fc_tip, False)

            # Opposable thumb facing inward toward center X=0
            t_pts = [
                Vector((cx - side * 0.078, -0.005, 0.062)),
                Vector((cx - side * 0.105, 0.008, 0.092)),
                Vector((cx - side * 0.120, 0.026, 0.130)),
                Vector((cx - side * 0.116, 0.052, 0.172)),
                Vector((cx - side * 0.095, 0.072, 0.212)),
            ]
            t_rads = [(0.026, 0.024), (0.024, 0.022), (0.022, 0.020), (0.018, 0.016), (0.011, 0.010)]
            ft = add_curved_loft(bm, t_pts, t_rads, sides=10)
            set_face_uv_band(bm, ft, 0.02, 0.32)
            mark_smooth(ft, True)

        build_single_gauntlet(-0.195, -1.0)
        build_single_gauntlet(0.195, 1.0)

        me = bpy.data.meshes.new("boss_manoplas_soberana_vyr_Mesh")
        bm.normal_update()
        bm.to_mesh(me)
        bm.free()
        obj = bpy.data.objects.new("boss_manoplas_soberana_vyr", me)
        bpy.context.collection.objects.link(obj)
        eq = tex_manifest["equip"]["vyr"]
        obj.data.materials.append(make_mat_textured("Mat_Boss_Manoplas_Vyr", eq["albedo"], eq["emissive"], eq["normal"], metallic=0.68, roughness=0.28, emi_strength=1.60))
        normalize_display_fit(obj, 0.36)
        return obj

    def build_altar(spec: Dict[str, Any]):
        clear_scene()
        bpy.ops.import_scene.fbx(filepath=os.path.join(RES, spec["base"]))
        c_objs = [o for o in bpy.data.objects if o.type == "MESH"]
        c_obj = c_objs[0]
        cname = spec["crystal_tex"]
        c_mat = make_mat_textured(
            f"Mat_{spec['id']}_Crystal",
            os.path.join(tex_dir, f"{cname}_alb.jpg"),
            os.path.join(tex_dir, f"{cname}_emi.jpg"),
            metallic=0.35,
            roughness=0.14,
            emi_strength=1.75,
        )
        c_obj.data.materials.clear()
        c_obj.data.materials.append(c_mat)
        # Ensure UVs exist on crystal mesh
        if not c_obj.data.uv_layers:
            add_box_uv_if_missing(c_obj, 0.0, 1.0)

        style = spec["altar_style"]
        bm = bmesh.new()
        stone_key = {"ferrum_kinetic": "ferrum", "nozero_chrono": "nozero", "miragem_prism": "miragem", "vyr_rootstone": "vyr"}[style]
        st = tex_manifest["stones"][stone_key]
        stone_mat = make_mat_textured(f"Mat_{spec['id']}_Stone", st["albedo"], st["emissive"], metallic=0.35 if style != "vyr_rootstone" else 0.12, roughness=0.45, emi_strength=1.2)
        trim_col = {
            "ferrum_kinetic": (0.86, 0.62, 0.24),
            "nozero_chrono": (0.16, 0.88, 1.0),
            "miragem_prism": (0.94, 0.74, 0.28),
            "vyr_rootstone": (0.18, 0.96, 0.56),
        }[style]
        trim_mat = make_mat_solid(f"Mat_{spec['id']}_Accent", trim_col, metallic=0.82 if style in ("ferrum_kinetic", "miragem_prism") else 0.25, roughness=0.22, emi_color=trim_col, emi_strength=1.6 if style in ("nozero_chrono", "vyr_rootstone") else 0.35)

        if style == "ferrum_kinetic":
            # Lift crystal slightly onto sleek industrial brass/iron kinetic collar pedestal
            c_obj.location.z += 0.36
            c_obj.scale = (c_obj.scale.x * 1.15, c_obj.scale.y * 1.15, c_obj.scale.z * 1.10)
            make_revolved_profile(bm, [(0.0, 0.0), (0.62, 0.0), (0.58, 0.14), (0.44, 0.20), (0.40, 0.38), (0.0, 0.38)], segs=8)
            bm_trim = bmesh.new()
            add_ring_prism(bm_trim, Vector((0, 0, 0.42)), major_r=0.42, minor_r=0.032, segs=16, sides=6)
            for i in range(4):
                a = i * math.pi * 0.5 + math.pi * 0.25
                add_tapered_prism(bm_trim, Vector((0.46 * math.cos(a), 0.46 * math.sin(a), 0.08)), Vector((0.36 * math.cos(a), 0.36 * math.sin(a), 0.62)), 0.055, 0.032, 0.022, 0.018, sides=6)
        elif style == "nozero_chrono":
            # Monumental stepped chrono-obsidian octagonal dais + 4 corner pylons + 2 intersecting astrolabe gyro rings
            c_obj.location.z += 0.88
            c_obj.scale = (c_obj.scale.x * 1.08, c_obj.scale.y * 1.08, c_obj.scale.z * 1.12)
            make_revolved_profile(bm, [(0.0, 0.0), (1.18, 0.0), (1.14, 0.22), (0.94, 0.28), (0.86, 0.50), (0.64, 0.56), (0.56, 0.78), (0.0, 0.78)], segs=8)
            for i in range(4):
                a = i * math.pi * 0.5 + math.pi * 0.25
                add_tapered_prism(bm, Vector((0.96 * math.cos(a), 0.96 * math.sin(a), 0.22)), Vector((0.88 * math.cos(a), 0.88 * math.sin(a), 1.48)), 0.14, 0.10, 0.055, 0.045, sides=6)
            bm_trim = bmesh.new()
            add_ring_prism(bm_trim, Vector((0, 0, 1.56)), major_r=0.86, minor_r=0.028, segs=32, sides=6, rot_euler=(0.48, 0.35, 0))
            add_ring_prism(bm_trim, Vector((0, 0, 1.56)), major_r=0.72, minor_r=0.024, segs=28, sides=6, rot_euler=(-0.55, 0.25, 0.4))
            add_ring_prism(bm_trim, Vector((0, 0, 0.53)), major_r=0.76, minor_r=0.022, segs=24, sides=6)
            for i in range(4):
                a = i * math.pi * 0.5 + math.pi * 0.25
                add_faceted_crystal(bm_trim, Vector((0.88 * math.cos(a), 0.88 * math.sin(a), 1.58)), radius=0.065, height=0.22, sides=6)
        elif style == "miragem_prism":
            # Sculpted gilded sandstone-ivory prism pedestal + 4 hovering mirror prism shards + solar disc collar
            c_obj.location.z += 0.92
            c_obj.scale = (c_obj.scale.x * 1.18, c_obj.scale.y * 1.18, c_obj.scale.z * 1.12)
            make_revolved_profile(bm, [(0.0, 0.0), (1.12, 0.0), (1.06, 0.24), (0.82, 0.32), (0.72, 0.56), (0.48, 0.62), (0.52, 0.82), (0.0, 0.82)], segs=12)
            bm_trim = bmesh.new()
            add_ring_prism(bm_trim, Vector((0, 0, 0.84)), major_r=0.58, minor_r=0.042, segs=24, sides=8)
            add_ring_prism(bm_trim, Vector((0, 0, 1.62)), major_r=0.76, minor_r=0.026, segs=32, sides=6, rot_euler=(math.pi * 0.5, 0, 0))
            for i in range(4):
                a = i * math.pi * 0.5
                p_shard = Vector((0.82 * math.cos(a), 0.82 * math.sin(a), 1.38))
                add_faceted_crystal(bm_trim, p_shard, radius=0.11, height=0.58, sides=4, rot_euler=(0.24 * math.sin(a), -0.24 * math.cos(a), a))
        else:  # vyr_rootstone
            # Sculpted living root-stone temple basin + 6 thick organic twisting living roots cradling the crystal
            c_obj.location.z += 0.82
            c_obj.scale = (c_obj.scale.x * 1.15, c_obj.scale.y * 1.15, c_obj.scale.z * 1.10)
            make_revolved_profile(bm, [(0.0, 0.0), (1.18, 0.0), (1.06, 0.26), (0.88, 0.34), (0.78, 0.58), (0.56, 0.72), (0.0, 0.68)], segs=24)
            for i in range(6):
                a = i * (2.0 * math.pi / 6.0)
                twist = 0.34 * (1 if i % 2 == 0 else -1)
                pts = [
                    Vector((1.08 * math.cos(a), 1.08 * math.sin(a), 0.06)),
                    Vector((0.86 * math.cos(a + twist * 0.4), 0.86 * math.sin(a + twist * 0.4), 0.46)),
                    Vector((0.62 * math.cos(a + twist * 0.8), 0.62 * math.sin(a + twist * 0.8), 0.94)),
                    Vector((0.46 * math.cos(a + twist * 1.15), 0.46 * math.sin(a + twist * 1.15), 1.44)),
                ]
                add_curved_loft(bm, pts, [(0.145, 0.12), (0.115, 0.095), (0.078, 0.064), (0.032, 0.028)], sides=10)
            bm_trim = bmesh.new()
            add_ring_prism(bm_trim, Vector((0, 0, 0.70)), major_r=0.58, minor_r=0.034, segs=32, sides=8)
            for i in range(6):
                a = i * (2.0 * math.pi / 6.0) + math.pi / 6.0
                add_faceted_crystal(bm_trim, Vector((0.76 * math.cos(a), 0.76 * math.sin(a), 0.82)), radius=0.072, height=0.28, sides=6, rot_euler=(0.18 * math.sin(a), -0.18 * math.cos(a), a))

        me_st = bpy.data.meshes.new(f"{spec['id']}_Pedestal")
        bm.normal_update()
        bm.to_mesh(me_st)
        bm.free()
        ob_st = bpy.data.objects.new(f"{spec['id']}_Pedestal", me_st)
        bpy.context.collection.objects.link(ob_st)
        ob_st.data.materials.append(stone_mat)
        add_box_uv_if_missing(ob_st, 0.0, 1.0)
        for p in ob_st.data.polygons:
            p.use_smooth = style in ("miragem_prism", "vyr_rootstone")

        me_tr = bpy.data.meshes.new(f"{spec['id']}_Trim")
        bm_trim.normal_update()
        bm_trim.to_mesh(me_tr)
        bm_trim.free()
        ob_tr = bpy.data.objects.new(f"{spec['id']}_Trim", me_tr)
        bpy.context.collection.objects.link(ob_tr)
        ob_tr.data.materials.append(trim_mat)
        for p in ob_tr.data.polygons:
            p.use_smooth = False

    def build_monster(spec: Dict[str, Any]):
        clear_scene()
        bpy.ops.import_scene.fbx(filepath=os.path.join(RES, spec["base"]))
        arms = [o for o in bpy.data.objects if o.type == "ARMATURE"]
        arm = arms[0] if arms else None
        meshes = [o for o in bpy.data.objects if o.type == "MESH"]

        # Rename actions cleanly to strip duplicated "Armature|Armature|" prefixes so takes stay neat
        for ac in list(bpy.data.actions):
            parts = ac.name.split("|")
            short = parts[-1].strip()
            if short:
                ac.name = short

        # Gentle decimate preserving UV seams & vertex groups
        for m in meshes:
            ratio = spec.get("decimate", {}).get(m.name, 1.0)
            if ratio < 0.999:
                apply_decimate(m, ratio, delimit_uv=bool(m.data.uv_layers))

        sid = spec["id"]
        if sid == "miniboss_nozero_abyssal_paladin":
            m_bone = make_mat_solid("Mat_NoZeroPaladin_ChronoSlate", (0.52, 0.62, 0.76), metallic=0.68, roughness=0.24, emi_color=(0.06, 0.22, 0.36), emi_strength=0.45)
            m_flesh = make_mat_solid("Mat_NoZeroPaladin_TimeFlux", (0.10, 0.18, 0.42), metallic=0.22, roughness=0.35, emi_color=(0.05, 0.24, 0.52), emi_strength=0.58)
            m_eye = make_mat_solid("Mat_NoZeroPaladin_ChronoVisor", (0.18, 0.96, 1.0), metallic=0.05, roughness=0.14, emi_color=(0.22, 0.98, 1.0), emi_strength=3.6)
            for m in meshes:
                for i, slot in enumerate(m.data.materials):
                    if not slot:
                        continue
                    nl = slot.name.lower()
                    if "eyeglow" in nl:
                        m.data.materials[i] = m_eye
                    elif "crimson" in nl or "flesh" in nl:
                        m.data.materials[i] = m_flesh
                    else:
                        m.data.materials[i] = m_bone
            if arm:
                bn = find_best_bone_near(arm, Vector((0, -0.43, 2.51)), prefer_keywords=("head", "neck", "spine2", "chest"))
                bm = bmesh.new()
                add_ring_prism(bm, Vector((0, -0.08, 2.38)), major_r=0.44, minor_r=0.024, segs=28, sides=6, rot_euler=(math.pi * 0.5, 0, 0))
                for ang_d in (-52, 0, 52):
                    a = math.radians(ang_d)
                    add_faceted_crystal(bm, Vector((0.52 * math.sin(a), -0.08, 2.38 + 0.52 * math.cos(a))), radius=0.044, height=0.20, sides=6, rot_euler=(0, a, 0))
                add_rigid_accent_mesh("NoZero_ChronoHalo", bm, m_eye, arm, bn)

        elif sid == "monster_miragem_void_beetle":
            mat_b = make_mat_textured(
                "Mat_MiragemBeetle_PrismGlass",
                os.path.join(tex_dir, "miragem_beetle_alb.jpg"),
                os.path.join(tex_dir, "miragem_beetle_emi.jpg"),
                metallic=0.72, roughness=0.18, emi_strength=1.15,
            )
            for m in meshes:
                m.data.materials.clear()
                m.data.materials.append(mat_b)
            if arm:
                bn = find_best_bone_near(arm, Vector((0, 0, 0.90)), prefer_keywords=("spine", "torso", "body", "chest", "pelvis", "root"))
                m_gold = make_mat_solid("Mat_MiragemBeetle_GoldCrest", (0.94, 0.78, 0.34), metallic=0.88, roughness=0.16, emi_color=(0.35, 0.88, 1.0), emi_strength=0.70)
                bm = bmesh.new()
                for y_off, h in [(-0.18, 0.30), (0.04, 0.38), (0.26, 0.28)]:
                    sz = surface_z_at(meshes, 0.0, y_off, radius=0.22, default_z=1.10)
                    add_faceted_crystal(bm, Vector((0.0, y_off, sz + h * 0.22 - 0.06)), radius=0.068, height=h, sides=6, rot_euler=(-0.32, 0, 0))
                add_rigid_accent_mesh("Miragem_PrismSpines", bm, m_gold, arm, bn)

        elif sid == "monster_miragem_photon_scorpion":
            m_opal = make_mat_solid("Mat_MiragemScorpion_MirroredOpal", (0.88, 0.84, 0.78), metallic=0.86, roughness=0.14, emi_color=(0.24, 0.16, 0.06), emi_strength=0.35)
            m_amber = make_mat_solid("Mat_MiragemScorpion_SolarAmber", (1.0, 0.68, 0.16), metallic=0.18, roughness=0.14, emi_color=(1.0, 0.70, 0.14), emi_strength=3.0)
            m_quartz = make_mat_solid("Mat_MiragemScorpion_SmokedQuartz", (0.22, 0.16, 0.12), metallic=0.76, roughness=0.22)
            for m in meshes:
                for i, slot in enumerate(m.data.materials):
                    if not slot:
                        continue
                    nl = slot.name.lower()
                    if "laser" in nl:
                        m.data.materials[i] = m_amber
                    elif "obsidian" in nl:
                        m.data.materials[i] = m_quartz
                    else:
                        m.data.materials[i] = m_opal
            if arm:
                bn = find_best_bone_near(arm, Vector((0.20, 0, 0.73)), prefer_keywords=("head", "body", "torso", "spine", "root"))
                bm = bmesh.new()
                for sy in (-0.24, 0.24):
                    sz = surface_z_at(meshes, 0.08, sy, radius=0.20, default_z=0.78)
                    add_faceted_crystal(bm, Vector((0.08, sy, sz + 0.05)), radius=0.072, height=0.32, sides=6, rot_euler=(sy * 0.9, -0.18, 0))
                add_rigid_accent_mesh("Miragem_AmberPrisms", bm, m_amber, arm, bn)

        elif sid == "monster_miragem_abyssal_eye":
            m_body = make_mat_textured("Mat_MiragemEye_CrystalBody", os.path.join(tex_dir, "miragem_eye_body_alb.jpg"), None, metallic=0.36, roughness=0.18)
            m_iris = make_mat_textured("Mat_MiragemEye_PrismIris", os.path.join(tex_dir, "miragem_eye_iris_alb.jpg"), os.path.join(tex_dir, "miragem_eye_iris_emi.jpg"), metallic=0.08, roughness=0.12, emi_strength=2.6)
            for m in meshes:
                for i, slot in enumerate(m.data.materials):
                    if slot and "iris" in slot.name.lower():
                        m.data.materials[i] = m_iris
                    else:
                        m.data.materials[i] = m_body
            if arm:
                bn = find_best_bone_near(arm, Vector((0, -0.03, 1.21)), prefer_keywords=("eye", "eyeroot", "head", "root"))
                m_ring = make_mat_solid("Mat_MiragemEye_MirrorRing", (0.58, 0.92, 1.0), metallic=0.84, roughness=0.12, emi_color=(0.48, 0.38, 1.0), emi_strength=1.4)
                bm = bmesh.new()
                add_ring_prism(bm, Vector((0, -0.02, 1.18)), major_r=0.56, minor_r=0.022, segs=28, sides=6, rot_euler=(0.42, 0.24, 0))
                for k in range(4):
                    a = k * math.pi * 0.5
                    add_faceted_crystal(bm, Vector((0.62 * math.cos(a), -0.02 + 0.62 * math.sin(a), 1.18)), radius=0.040, height=0.16, sides=4)
                add_rigid_accent_mesh("Miragem_EyeHalo", bm, m_ring, arm, bn)

        elif sid == "monster_vyr_carnivore_bloom":
            m_head = make_mat_textured("Mat_VyrBloom_MagentaHead", os.path.join(tex_dir, "vyr_bloom_head_alb.jpg"), os.path.join(tex_dir, "vyr_bloom_head_emi.jpg"), metallic=0.08, roughness=0.34, emi_strength=1.35)
            m_leaf = make_mat_textured("Mat_VyrBloom_JadeLeaves", os.path.join(tex_dir, "vyr_bloom_leaves_alb.jpg"), os.path.join(tex_dir, "vyr_bloom_leaves_emi.jpg"), metallic=0.08, roughness=0.38, emi_strength=0.95)
            m_stem = make_mat_textured("Mat_VyrBloom_DarkStem", os.path.join(tex_dir, "vyr_bloom_stem_alb.jpg"), None, metallic=0.05, roughness=0.55)
            for m in meshes:
                for i, slot in enumerate(m.data.materials):
                    nl = slot.name.lower() if slot else ""
                    if "glass" in nl or "head" in nl:
                        m.data.materials[i] = m_head
                    elif "hoja" in nl or "leaf" in nl:
                        m.data.materials[i] = m_leaf
                    else:
                        m.data.materials[i] = m_stem
            if arm:
                bn = find_best_bone_near(arm, Vector((0, 0, 1.85)), prefer_keywords=("head", "flower", "top", "neck", "bone"))
                m_bud = make_mat_solid("Mat_VyrBloom_SporeBud", (0.98, 0.28, 0.82), metallic=0.1, roughness=0.22, emi_color=(1.0, 0.30, 0.84), emi_strength=2.2)
                bm = bmesh.new()
                for k in range(5):
                    a = k * 2.0 * math.pi / 5.0
                    add_faceted_crystal(bm, Vector((0.86 * math.cos(a), 0.86 * math.sin(a), 1.92)), radius=0.088, height=0.26, sides=6, rot_euler=(0.3 * math.sin(a), -0.3 * math.cos(a), a))
                add_rigid_accent_mesh("Vyr_SporeBuds", bm, m_bud, arm, bn)

        elif sid == "monster_vyr_venom_stalker":
            m_body = make_mat_textured("Mat_VyrStalker_ToxicEmerald", os.path.join(tex_dir, "vyr_stalker_alb.jpg"), os.path.join(tex_dir, "vyr_stalker_emi.jpg"), metallic=0.38, roughness=0.26, emi_strength=1.35)
            m_bone = make_mat_solid("Mat_VyrStalker_VenomBone", (0.56, 0.92, 0.62), metallic=0.15, roughness=0.28, emi_color=(0.14, 0.62, 0.28), emi_strength=0.65)
            for m in meshes:
                for i, slot in enumerate(m.data.materials):
                    if slot and "material.003" in slot.name.lower():
                        m.data.materials[i] = m_bone
                    else:
                        m.data.materials[i] = m_body
            if arm:
                bn = find_best_bone_near(arm, Vector((0.97, 0.04, 0.92)), prefer_keywords=("spine", "back", "chest", "torso", "bone"))
                m_em = make_mat_solid("Mat_VyrStalker_EmeraldSpine", (0.14, 0.98, 0.46), metallic=0.3, roughness=0.16, emi_color=(0.16, 1.0, 0.48), emi_strength=1.9)
                bm = bmesh.new()
                for x_off, h in [(0.74, 0.28), (0.98, 0.34), (1.22, 0.26)]:
                    sz = surface_z_at([m for m in meshes if m.name == "ngokLOW"], x_off, 0.04, radius=0.18, default_z=1.30)
                    add_faceted_crystal(bm, Vector((x_off, 0.04, sz + h * 0.16 - 0.08)), radius=0.048, height=h, sides=6, rot_euler=(0, 0.22, 0))
                add_rigid_accent_mesh("Vyr_ToxicSpines", bm, m_em, arm, bn)

        elif sid == "monster_vyr_crystal_wyvern":
            m_wyv = make_mat_textured("Mat_VyrWyvern_EmeraldAqua", os.path.join(tex_dir, "vyr_wyvern_alb.jpg"), os.path.join(tex_dir, "vyr_wyvern_emi.jpg"), metallic=0.52, roughness=0.20, emi_strength=1.20)
            for m in meshes:
                m.data.materials.clear()
                m.data.materials.append(m_wyv)
            if arm:
                bn = find_best_bone_near(arm, Vector((0.0, -0.57, 0.48)), prefer_keywords=("head", "neck2", "neck", "jaw", "crest"))
                head_bone = arm.data.bones.get("Head") or arm.data.bones.get(bn)
                hp = arm.matrix_world @ head_bone.head_local
                sz = surface_z_at(meshes, hp.x, hp.y, radius=0.18, default_z=hp.z + 0.12)
                m_cr = make_mat_solid("Mat_VyrWyvern_AquaCrest", (0.20, 0.98, 0.88), metallic=0.45, roughness=0.12, emi_color=(0.20, 1.0, 0.88), emi_strength=1.85)
                bm = bmesh.new()
                for sx, h in [(-0.08, 0.24), (0.0, 0.34), (0.08, 0.24)]:
                    add_faceted_crystal(bm, Vector((hp.x + sx, hp.y + 0.04, sz + h * 0.18 - 0.05)), radius=0.036, height=h, sides=6, rot_euler=(0.45, sx * 1.4, 0))
                add_rigid_accent_mesh("Vyr_AquaCrest", bm, m_cr, arm, head_bone.name)

    def build_npc(spec: Dict[str, Any]):
        clear_scene()
        bpy.ops.import_scene.fbx(filepath=os.path.join(RES, spec["base"]))
        meshes = [o for o in bpy.data.objects if o.type == "MESH"]
        wt = float(spec.get("weld_thresh", 0.0))
        if wt > 0.0:
            for m in meshes:
                bpy.ops.object.select_all(action="DESELECT")
                m.select_set(True)
                bpy.context.view_layer.objects.active = m
                bpy.ops.object.mode_set(mode="EDIT")
                bpy.ops.mesh.select_all(action="SELECT")
                bpy.ops.mesh.remove_doubles(threshold=wt, use_unselected=False)
                bpy.ops.object.mode_set(mode="OBJECT")
        for m in meshes:
            ratio = spec.get("decimate", {}).get(m.name, 1.0)
            if ratio < 0.999:
                apply_decimate(m, ratio, delimit_uv=False)
        leg = spec["legendary"]
        alb_p = os.path.join(tex_dir, f"{leg}_alb.jpg")
        emi_p = os.path.join(tex_dir, f"{leg}_emi.jpg")
        mat = make_mat_textured(f"Mat_{spec['id']}", alb_p, emi_p if os.path.isfile(emi_p) else None, metallic=0.22, roughness=0.42, emi_strength=1.35)
        for m in meshes:
            m.data.materials.clear()
            m.data.materials.append(mat)

    results = []
    for spec in ASSETS:
        out_abs = os.path.join(RES, spec["out"])
        os.makedirs(os.path.dirname(out_abs), exist_ok=True)
        grp = spec["group"]
        if grp == "A":
            build_monster(spec)
        elif grp == "B_NPC":
            build_npc(spec)
        elif grp == "B_ALTAR":
            build_altar(spec)
        elif spec["id"] == "boss_diadema_prisma_nozero":
            build_equip_nozero_diadem()
        elif spec["id"] == "boss_coroa_oraculo_miragem":
            build_equip_miragem_crown()
        elif spec["id"] == "boss_manoplas_soberana_vyr":
            build_equip_vyr_gauntlets()

        has_anim = bool(bpy.data.actions)
        bpy.ops.export_scene.fbx(
            filepath=out_abs,
            use_selection=False,
            object_types={"ARMATURE", "MESH"},
            bake_anim=has_anim,
            bake_anim_use_all_actions=has_anim,
            bake_anim_use_nla_strips=False,
            bake_anim_simplify_factor=1.0,
            add_leaf_bones=False,
            path_mode="COPY",
            embed_textures=True,
            mesh_smooth_type="FACE",
        )

        # Round-trip inspect exported FBX (counts, bones, packed imgs, bbox, actual take names!)
        clear_scene()
        bpy.ops.import_scene.fbx(filepath=out_abs)
        rmeshes = [o for o in bpy.data.objects if o.type == "MESH"]
        rarms = [o for o in bpy.data.objects if o.type == "ARMATURE"]
        tris = tri_count(rmeshes)
        bones = sum(len(a.data.bones) for a in rarms)
        packed_imgs = sum(1 for im in bpy.data.images if im.packed_file is not None)
        acts = [(a.name, int(round(a.frame_range[0])), int(round(a.frame_range[1]))) for a in bpy.data.actions]
        mn, mx = world_bbox(rmeshes)
        sz_bytes = os.path.getsize(out_abs)

        # Also extract FBX embedded AnimationStack take names directly using Blender's parse_fbx
        takes = []
        try:
            import io_scene_fbx.parse_fbx as pf
            root_elem, _ = pf.parse(out_abs)
            objs_elem = next((c for c in root_elem.elems if c.id == b"Objects"), None)
            if objs_elem:
                for c in objs_elem.elems:
                    if c.id == b"AnimationStack":
                        raw = c.props[1]
                        if isinstance(raw, bytes):
                            raw = raw.decode("utf-8", errors="replace")
                        takes.append(raw.split("\x00")[0])
        except Exception as e:
            print(f"[warn] parse_fbx takes failed for {spec['id']}: {e}")

        # Export compact QA geometry+texture snapshot for fast software rasterization
        qa_obj = os.path.join(tex_dir, f"qa_{spec['id']}.npz")
        _dump_qa_mesh(rmeshes, qa_obj, bpy)

        rec = {
            "id": spec["id"],
            "group": grp,
            "out": spec["out"],
            "label": spec["label"],
            "bytes": sz_bytes,
            "kb": round(sz_bytes / 1024.0, 1),
            "tris": tris,
            "meshes": len(rmeshes),
            "bones": bones,
            "packed_imgs": packed_imgs,
            "mats": len(bpy.data.materials),
            "actions": acts,
            "takes": takes,
            "bbox_min": [round(x, 3) for x in mn],
            "bbox_max": [round(x, 3) for x in mx],
            "qa_npz": qa_obj,
        }
        results.append(rec)
        print(
            f"[exported] {spec['id']:32s} {rec['kb']:7.1f} KB | {tris:6d} tris | "
            f"{bones:2d} bones | {len(acts)} acts | {packed_imgs} tex | takes={len(takes)}"
        )

    with open(REPORT_PATH, "w") as f:
        json.dump(results, f, indent=2)


def _dump_qa_mesh(meshes, out_npz: str, bpy_mod):
    """Dump world-space triangles + sampled base colors for instant numpy QA sheet rendering."""
    import numpy as np
    from mathutils import Vector

    all_v = []
    all_c = []
    all_e = []
    cap_tris = 14000  # keep preview fast & crisp

    for o in meshes:
        me = o.data
        me.calc_loop_triangles()
        mw = o.matrix_world
        # Pre-cache per-material approximate RGB + emissive RGB + image pixels
        mat_cache = []
        for slot in o.data.materials:
            bc = (0.72, 0.72, 0.76)
            ec = (0.0, 0.0, 0.0)
            tex_arr = None
            emi_arr = None
            if slot and slot.use_nodes:
                bsdf = next((n for n in slot.node_tree.nodes if n.type == "BSDF_PRINCIPLED"), None)
                if bsdf:
                    bc = tuple(float(c) for c in bsdf.inputs["Base Color"].default_value[:3])
                    es = float(bsdf.inputs["Emission Strength"].default_value) if "Emission Strength" in bsdf.inputs else 0.0
                    if "Emission Color" in bsdf.inputs:
                        ec_raw = bsdf.inputs["Emission Color"].default_value[:3]
                        ec = tuple(min(1.0, float(c) * min(es, 1.5)) for c in ec_raw)
                    # Sample linked image texture if present (downsampled to 128x128 for speed)
                    if bsdf.inputs["Base Color"].links:
                        src = bsdf.inputs["Base Color"].links[0].from_node
                        if src.type == "TEX_IMAGE" and src.image and src.image.size[0] > 0:
                            w, h = src.image.size[0], src.image.size[1]
                            px = np.array(src.image.pixels[:], dtype=np.float32).reshape((h, w, 4))[..., :3]
                            step_y = max(1, h // 128)
                            step_x = max(1, w // 128)
                            tex_arr = px[::step_y, ::step_x]
                    if "Emission Color" in bsdf.inputs and bsdf.inputs["Emission Color"].links:
                        src = bsdf.inputs["Emission Color"].links[0].from_node
                        if src.type == "TEX_IMAGE" and src.image and src.image.size[0] > 0:
                            w, h = src.image.size[0], src.image.size[1]
                            px = np.array(src.image.pixels[:], dtype=np.float32).reshape((h, w, 4))[..., :3]
                            step_y = max(1, h // 128)
                            step_x = max(1, w // 128)
                            emi_arr = px[::step_y, ::step_x] * min(es, 1.2)
            mat_cache.append((bc, ec, tex_arr, emi_arr))

        uv_data = me.uv_layers.active.data if me.uv_layers.active else None
        tris = me.loop_triangles
        stride = max(1, len(tris) // cap_tris)
        for ti in range(0, len(tris), stride):
            tr = tris[ti]
            vs = [mw @ me.vertices[vi].co for vi in tr.vertices]
            all_v.append([[v.x, v.y, v.z] for v in vs])
            mi = tr.material_index
            if 0 <= mi < len(mat_cache):
                bc, ec, tex_arr, emi_arr = mat_cache[mi]
                if tex_arr is not None and uv_data is not None:
                    u = (uv_data[tr.loops[0]].uv[0] + uv_data[tr.loops[1]].uv[0] + uv_data[tr.loops[2]].uv[0]) / 3.0
                    v = (uv_data[tr.loops[0]].uv[1] + uv_data[tr.loops[1]].uv[1] + uv_data[tr.loops[2]].uv[1]) / 3.0
                    th, tw = tex_arr.shape[:2]
                    ix = int((u % 1.0) * (tw - 1))
                    iy = int((v % 1.0) * (th - 1))
                    bc = tuple(float(c) for c in tex_arr[iy, ix])
                if emi_arr is not None and uv_data is not None:
                    u = (uv_data[tr.loops[0]].uv[0] + uv_data[tr.loops[1]].uv[0] + uv_data[tr.loops[2]].uv[0]) / 3.0
                    v = (uv_data[tr.loops[0]].uv[1] + uv_data[tr.loops[1]].uv[1] + uv_data[tr.loops[2]].uv[1]) / 3.0
                    th, tw = emi_arr.shape[:2]
                    ix = int((u % 1.0) * (tw - 1))
                    iy = int((v % 1.0) * (th - 1))
                    ec = tuple(float(c) for c in emi_arr[iy, ix])
            else:
                bc, ec = (0.72, 0.72, 0.76), (0.0, 0.0, 0.0)
            all_c.append(bc)
            all_e.append(ec)

    np.savez_compressed(
        out_npz,
        verts=np.array(all_v, dtype=np.float32),
        colors=np.array(all_c, dtype=np.float32),
        emissive=np.array(all_e, dtype=np.float32),
    )


# ===========================================================================
# STAGE 3 — Unity .meta Generation & Guaranteed-Unique 32-hex GUIDs
# ===========================================================================

def _collect_existing_guids() -> set:
    guids = set()
    ga = os.path.join(REPO, "Game", "Assets")
    for root, _, files in os.walk(ga):
        for fn in files:
            if fn.endswith(".meta"):
                try:
                    txt = open(os.path.join(root, fn), errors="ignore").read(400)
                    m = re.search(r"guid:\s*([0-9a-f]{32})", txt)
                    if m:
                        guids.add(m.group(1))
                except OSError:
                    pass
    return guids


def _det_guid(seed: str, existing: set) -> str:
    salt = 0
    while True:
        h = hashlib.md5(f"planetdiscover_phase36_{seed}_{salt}".encode("utf-8")).hexdigest()
        if h not in existing:
            existing.add(h)
            return h
        salt += 1


def _write_folder_metas(existing: set):
    for rel in MISSING_DIRS:
        p = os.path.join(RES, rel)
        os.makedirs(p, exist_ok=True)
        mp = p + ".meta"
        if not os.path.isfile(mp):
            g = _det_guid(f"folder:{rel}", existing)
            with open(mp, "w", newline="\n") as f:
                f.write(
                    f"fileFormatVersion: 2\n"
                    f"guid: {g}\n"
                    f"folderAsset: yes\n"
                    f"DefaultImporter:\n"
                    f"  externalObjects: {{}}\n"
                    f"  userData: \n"
                    f"  assetBundleName: \n"
                    f"  assetBundleVariant: \n"
                )
            print(f"[meta] Created folder meta {rel}.meta ({g})")


def _clip_block(name: str, take_name: str, first_f: int, last_f: int, loop: bool) -> str:
    # Stable Unity-compatible internalID per clip name
    known_ids = {
        "Idle": -3100369314251171874,
        "Walk": 2667949614841947897,
        "Fly": 2667949614841947897,
        "Attack": 6720303635017113406,
        "Skill": 5871463921349519194,
        "Hit": -1304387373167265313,
        "Death": 4348485665485846014,
    }
    iid = known_ids.get(name, int(hashlib.md5(name.encode()).hexdigest()[:12], 16) % (2**52))
    wm = 2 if loop else 1
    lt = 1 if loop else 0
    return (
        f"    - serializedVersion: 16\n"
        f"      name: {name}\n"
        f"      takeName: {take_name}\n"
        f"      internalID: {iid}\n"
        f"      firstFrame: {first_f}\n"
        f"      lastFrame: {last_f}\n"
        f"      wrapMode: {wm}\n"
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
        f"      bodyMask: 01000000010000000100000001000000010000000100000001000000010000000100000001000000010000000100000001000000\n"
        f"      curves: []\n"
        f"      events: []\n"
        f"      transformMask: []\n"
        f"      maskType: 3\n"
        f"      maskSource: {{instanceID: 0}}\n"
        f"      additiveReferencePoseFrame: 0\n"
    )


def _write_fbx_metas(report: List[Dict[str, Any]], existing: set):
    spec_by_id = {s["id"]: s for s in ASSETS}
    for rec in report:
        spec = spec_by_id[rec["id"]]
        mp = os.path.join(RES, rec["out"]) + ".meta"
        g = _det_guid(rec["out"], existing)
        anim_type = spec["anim_type"]
        avatar_setup = spec.get("avatar_setup", 0)
        import_anim = 1 if anim_type in (1, 2, 3) else 0

        # Build clipAnimations for rigged Group A monsters matching ACTUAL exported FBX takes!
        clips_yaml = "    clipAnimations: []\n"
        if spec["group"] == "A" and rec["takes"]:
            blocks = []
            # Map short clip name from actions frame range
            act_ranges = {}
            for aname, f0, f1 in rec["actions"]:
                short = aname.split("|")[-1].strip()
                act_ranges[short] = (max(0, f0 - 1), max(1, f1 - 1))
            for tk in rec["takes"]:
                short = tk.split("|")[-1].strip()
                f0, f1 = act_ranges.get(short, (0, 30))
                loop = short.lower() in ("idle", "walk", "fly", "run")
                blocks.append(_clip_block(short, tk, f0, f1, loop))
            if blocks:
                clips_yaml = "    clipAnimations:\n" + "".join(blocks)

        txt = (
            f"fileFormatVersion: 2\n"
            f"guid: {g}\n"
            f"ModelImporter:\n"
            f"  serializedVersion: 24300\n"
            f"  internalIDToNameTable: []\n"
            f"  externalObjects: {{}}\n"
            f"  materials:\n"
            f"    materialImportMode: 2\n"
            f"    materialName: 0\n"
            f"    materialSearch: 1\n"
            f"    materialLocation: 1\n"
            f"    searchTexturesGlobally: 0\n"
            f"  animations:\n"
            f"    legacyGenerateAnimations: 4\n"
            f"    bakeSimulation: 0\n"
            f"    resampleCurves: 1\n"
            f"    optimizeGameObjects: 0\n"
            f"    removeConstantScaleCurves: 0\n"
            f"    motionNodeName: \n"
            f"    animationImportErrors: \n"
            f"    animationImportWarnings: \n"
            f"    animationRetargetingWarnings: \n"
            f"    animationDoRetargetingWarnings: 0\n"
            f"    importAnimatedCustomProperties: 0\n"
            f"    importConstraints: 0\n"
            f"    animationCompression: 1\n"
            f"    animationRotationError: 0.5\n"
            f"    animationPositionError: 0.5\n"
            f"    animationScaleError: 0.5\n"
            f"    animationWrapMode: 0\n"
            f"    extraExposedTransformPaths: []\n"
            f"    extraUserProperties: []\n"
            f"{clips_yaml}"
            f"    isReadable: 0\n"
            f"  meshes:\n"
            f"    lODScreenPercentages: []\n"
            f"    globalScale: 1\n"
            f"    meshCompression: 0\n"
            f"    addColliders: 0\n"
            f"    useSRGBMaterialColor: 1\n"
            f"    sortHierarchyByName: 1\n"
            f"    importPhysicalCameras: 1\n"
            f"    importVisibility: 1\n"
            f"    importBlendShapes: 1\n"
            f"    importCameras: 0\n"
            f"    importLights: 0\n"
            f"    nodeNameCollisionStrategy: 1\n"
            f"    fileIdsGeneration: 2\n"
            f"    swapUVChannels: 0\n"
            f"    generateSecondaryUV: 0\n"
            f"    useFileUnits: 1\n"
            f"    keepQuads: 0\n"
            f"    weldVertices: 1\n"
            f"    bakeAxisConversion: 0\n"
            f"    preserveHierarchy: 0\n"
            f"    skinWeightsMode: 0\n"
            f"    maxBonesPerVertex: 4\n"
            f"    minBoneWeight: 0.001\n"
            f"    optimizeBones: 1\n"
            f"    generateMeshLods: 0\n"
            f"    meshLodGenerationFlags: 0\n"
            f"    maximumMeshLod: -1\n"
            f"    meshOptimizationFlags: -1\n"
            f"    indexFormat: 0\n"
            f"    secondaryUVAngleDistortion: 8\n"
            f"    secondaryUVAreaDistortion: 15.000001\n"
            f"    secondaryUVHardAngle: 88\n"
            f"    secondaryUVMarginMethod: 1\n"
            f"    secondaryUVMinLightmapResolution: 40\n"
            f"    secondaryUVMinObjectScale: 1\n"
            f"    secondaryUVPackMargin: 4\n"
            f"    useFileScale: 1\n"
            f"    strictVertexDataChecks: 0\n"
            f"  tangentSpace:\n"
            f"    normalSmoothAngle: 60\n"
            f"    normalImportMode: 0\n"
            f"    tangentImportMode: 3\n"
            f"    normalCalculationMode: 4\n"
            f"    legacyComputeAllNormalsFromSmoothingGroupsWhenMeshHasBlendShapes: 0\n"
            f"    blendShapeNormalImportMode: 1\n"
            f"    normalSmoothingSource: 0\n"
            f"  referencedClips: []\n"
            f"  importAnimation: {import_anim}\n"
            f"  humanDescription:\n"
            f"    serializedVersion: 3\n"
            f"    human: []\n"
            f"    skeleton: []\n"
            f"    armTwist: 0.5\n"
            f"    foreArmTwist: 0.5\n"
            f"    upperLegTwist: 0.5\n"
            f"    legTwist: 0.5\n"
            f"    armStretch: 0.05\n"
            f"    legStretch: 0.05\n"
            f"    feetSpacing: 0\n"
            f"    globalScale: 1\n"
            f"    rootMotionBoneName: \n"
            f"    hasTranslationDoF: 0\n"
            f"    hasExtraRoot: 0\n"
            f"    skeletonHasParents: 1\n"
            f"  lastHumanDescriptionAvatarSource: {{instanceID: 0}}\n"
            f"  autoGenerateAvatarMappingIfUnspecified: 1\n"
            f"  animationType: {anim_type}\n"
            f"  humanoidOversampling: 1\n"
            f"  avatarSetup: {avatar_setup}\n"
            f"  addHumanoidExtraRootOnlyWhenUsingAvatar: 1\n"
            f"  importBlendShapeDeformPercent: 1\n"
            f"  remapMaterialsIfMaterialImportModeIsNone: 0\n"
            f"  additionalBone: 0\n"
            f"  userData: \n"
            f"  assetBundleName: \n"
            f"  assetBundleVariant: \n"
        )
        with open(mp, "w", newline="\n") as f:
            f.write(txt)
        rec["guid"] = g


# ===========================================================================
# STAGE 4 — Fast Shaded Software QA Contact Sheet (6x3 = 18 tiles, zero GPU)
# ===========================================================================

def _render_qa_sheet(report: List[Dict[str, Any]]):
    import numpy as np
    from PIL import Image, ImageDraw, ImageFont

    tw, th = 360, 320
    cols, rows = 6, 3
    sheet = Image.new("RGB", (cols * tw, rows * th + 54), (16, 19, 28))
    draw = ImageDraw.Draw(sheet)
    try:
        font_hdr = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 20)
        font_lbl = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 13)
        font_sub = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf", 11)
    except Exception:
        font_hdr = font_lbl = font_sub = ImageFont.load_default()

    total_mb = sum(r["bytes"] for r in report) / (1024.0 * 1024.0)
    draw.text(
        (18, 15),
        f"Phase 3-6 Missing 18 FBX Assets QA Sheet — Total: {total_mb:.2f} MB (Group A: 7 Mobs, B: 4 NPCs + 4 Altars, C: 3 Boss Equips)",
        fill=(228, 238, 255),
        font=font_hdr,
    )

    light_key = np.array([0.48, -0.72, 0.50], dtype=np.float32)
    light_key /= np.linalg.norm(light_key)
    light_rim = np.array([-0.65, 0.62, 0.44], dtype=np.float32)
    light_rim /= np.linalg.norm(light_rim)

    for idx, rec in enumerate(report):
        c = idx % cols
        r = idx // cols
        x0 = c * tw
        y0 = 54 + r * th

        # Tile background gradient
        bg = np.zeros((th, tw, 3), dtype=np.float32)
        gy = np.linspace(0.0, 1.0, th)[:, None]
        bg[..., 0] = 0.08 + 0.06 * gy
        bg[..., 1] = 0.10 + 0.07 * gy
        bg[..., 2] = 0.16 + 0.09 * gy

        data = np.load(rec["qa_npz"])
        verts = data["verts"]  # (N, 3, 3)
        colors = data["colors"]  # (N, 3)
        emissive = data["emissive"]  # (N, 3)

        if len(verts) > 0:
            # 3/4 yaw rotation so silhouette reads clearly
            yaw = 0.48 if rec["group"] != "C" else (0.38 if "manoplas" not in rec["id"] else 0.20)
            pitch = -0.22 if rec["group"] != "B_ALTAR" else -0.26
            cy, sy = math.cos(yaw), math.sin(yaw)
            cp, sp = math.cos(pitch), math.sin(pitch)
            rz = np.array([[cy, -sy, 0], [sy, cy, 0], [0, 0, 1]], dtype=np.float32)
            rx = np.array([[1, 0, 0], [0, cp, -sp], [0, sp, cp]], dtype=np.float32)
            rot = rx @ rz

            # Robust percentile centering to handle carnivore_plant's long vines cleanly!
            flat = verts.reshape(-1, 3)
            if rec["id"] == "monster_vyr_carnivore_bloom":
                ctr = np.array([0.0, 0.0, 1.85], dtype=np.float32)
                span = 5.4
            else:
                mn = flat.min(axis=0)
                mx = flat.max(axis=0)
                ctr = (mn + mx) * 0.5
                span = float(np.max(mx - mn))
            vr = (verts - ctr) @ rot.T
            scale = min(tw * 0.72, (th - 62) * 0.78) / max(1e-4, span)

            # Screen projection (X right, Z up -> Y down, Y depth)
            sx = (vr[..., 0] * scale + tw * 0.5).astype(np.int32)
            sy_p = (-vr[..., 2] * scale + (th - 46) * 0.52).astype(np.int32)
            depth = vr[..., 1]

            # Face normals & flat Lambert + rim lighting
            e1 = vr[:, 1, :] - vr[:, 0, :]
            e2 = vr[:, 2, :] - vr[:, 0, :]
            nrm = np.cross(e1, e2)
            nlen = np.linalg.norm(nrm, axis=1, keepdims=True) + 1e-8
            nrm = nrm / nlen
            # Two-sided shading for thin wings/leaves/single-sided trims
            ndotl = np.abs(nrm @ light_key)
            rim = (1.0 - np.abs(nrm[:, 1])) ** 2.2 * np.clip(np.abs(nrm @ light_rim), 0.0, 1.0)
            shaded = np.clip(
                colors * (0.28 + 0.78 * ndotl[:, None])
                + np.array([0.45, 0.70, 1.0], dtype=np.float32) * (0.35 * rim[:, None])
                + emissive * 0.85,
                0.0,
                1.0,
            )

            # Painter's algorithm sorted back-to-front (higher Y is farther away)
            z_tri = depth.mean(axis=1)
            order = np.argsort(-z_tri)
            tile = Image.fromarray((bg * 255.0).astype(np.uint8), "RGB")
            td = ImageDraw.Draw(tile)
            for ti in order:
                pts = [(int(sx[ti, 0]), int(sy_p[ti, 0])), (int(sx[ti, 1]), int(sy_p[ti, 1])), (int(sx[ti, 2]), int(sy_p[ti, 2]))]
                rgb = (int(shaded[ti, 0] * 255), int(shaded[ti, 1] * 255), int(shaded[ti, 2] * 255))
                td.polygon(pts, fill=rgb)
        else:
            tile = Image.fromarray((bg * 255.0).astype(np.uint8), "RGB")

        sheet.paste(tile, (x0, y0))
        grp_col = {"A": (90, 210, 255), "B_NPC": (255, 200, 110), "B_ALTAR": (130, 255, 175), "C": (255, 155, 240)}[rec["group"]]
        draw.rectangle([x0 + 1, y0 + 1, x0 + tw - 2, y0 + th - 2], outline=(48, 56, 78), width=1)
        draw.rectangle([x0 + 1, y0 + th - 46, x0 + tw - 2, y0 + th - 2], fill=(12, 15, 22))
        draw.text((x0 + 10, y0 + th - 41), rec["label"], fill=grp_col, font=font_lbl)
        meta_line = f"{rec['kb']:.0f} KB | {rec['tris']:,} tris | {rec['bones']}b | {len(rec['actions'])}a | {rec['packed_imgs']}t"
        draw.text((x0 + 10, y0 + th - 22), meta_line, fill=(195, 206, 224), font=font_sub)

    os.makedirs(os.path.dirname(QA_PATH), exist_ok=True)
    sheet.save(QA_PATH, "PNG", optimize=True)
    print(f"[qa] Saved QA contact sheet -> {QA_PATH}")


# ===========================================================================
# Entry Point
# ===========================================================================

def main():
    if "--blender-stage" in sys.argv:
        idx = sys.argv.index("--blender-stage")
        _blender_main(sys.argv[idx + 1])
        return

    stage_prepare_textures()

    env = {
        k: v
        for k, v in os.environ.items()
        if "PYENV" not in k and k not in ("PYTHONPATH", "PYTHONHOME", "VIRTUAL_ENV")
    }
    env["PATH"] = ":".join(p for p in env.get("PATH", "").split(":") if "/opt/pyenv" not in p)

    cmd = [
        "/usr/bin/blender",
        "--background",
        "--python-exit-code",
        "1",
        "--python",
        os.path.abspath(__file__),
        "--",
        "--blender-stage",
        TEX_WORK,
    ]
    print("[driver] Launching Blender 4.0.2...")
    proc = subprocess.run(cmd, env=env, text=True)
    if proc.returncode != 0:
        raise SystemExit(f"Blender failed with exit code {proc.returncode}")

    with open(REPORT_PATH) as f:
        report = json.load(f)

    existing_guids = _collect_existing_guids()
    _write_folder_metas(existing_guids)
    _write_fbx_metas(report, existing_guids)
    _render_qa_sheet(report)

    with open(REPORT_PATH, "w") as f:
        json.dump(report, f, indent=2)

    total_bytes = sum(r["bytes"] for r in report)
    print(f"\n=== SUMMARY: {len(report)} FBXs | Total = {total_bytes / (1024 * 1024):.2f} MB ===")
    for r in report:
        print(f"  {r['out']:68s} {r['kb']:7.1f} KB  tris={r['tris']:6d}  bones={r['bones']:2d}  guid={r['guid']}")

    # Clean /tmp scratch artifacts except if caller wants report (we print summary above)
    shutil.rmtree(TEX_WORK, ignore_errors=True)
    if os.path.isfile(REPORT_PATH):
        os.remove(REPORT_PATH)


if __name__ == "__main__":
    main()
