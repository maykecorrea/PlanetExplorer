#!/usr/bin/env python3
"""
build_khardun_eclipse_props.py
Blender 4.0.2 procedural generator & rigged-variant exporter for the 10 missing
drop-in FBX assets (plus .fbx.meta and folder .meta files):

  Khar-Dun Props (Game/Assets/Resources/Models/KharDun/):
    1. korr_shelter_crias_feridos.fbx   (2k-5k tris, static, volcanic/salvaged-hull PBR)
    2. wreckage_debris_01.fbx           (2k-5k tris, static, torn curved hull bulkhead)
    3. wreckage_debris_02.fbx           (2k-5k tris, static, angled stabilizer wing-fin)
    4. wreckage_debris_05.fbx           (2k-5k tris, static, cracked reactor canopy pod)

  Eclipse Perpetuo Bosses (Game/Assets/Resources/Models/EclipsePerpetuo/Bosses/):
    5. boss_eclipse_shadow_warden.fbx         (5k-9k tris, static, H=3.70m)
    6. boss_eclipse_bicephalous_vanguard.fbx  (5k-9k tris, static, H=4.40m, twin-headed)

  Eclipse Perpetuo Rigged Monster Variants (Game/Assets/Resources/Models/EclipsePerpetuo/Monsters/):
    7. monster_abyssal_paladin.fbx       (from Models/Monsters/ base, keeps rig & 6 anims)
    8. monster_eclipse_hollow_knight.fbx (from Models/Monsters/ base, keeps rig & 6 anims)
    9. monster_obsidian_hound.fbx        (from Models/Monsters/ base, keeps rig & 6 anims)
   10. monster_shadow_inquisitor.fbx     (from Models/Monsters/ base, keeps rig & 6 anims)

Technical contract:
  - Binary FBX v7400, 0 loose verts, 0 n-gons (triangulated), unique 32-hex GUIDs across
    Game/Assets/**/*.meta, bakeAxisConversion=0, materialLocation=1, isReadable=0,
    globalScale=1, pure LF line endings.
  - 1 material (`model`) per FBX with 5 packed/embedded 512x512 PBR PNGs:
    _albedo (sRGB), _metallic (Non-Color), _roughness (Non-Color),
    _normal (Non-Color -> Normal Map), _emissive (sRGB -> Emission Color).
  - Total output footprint kept lean (<= 14 MB across all 10 FBXs).
  - Strips PYENV_*/pyenv from PATH if launching Blender subprocess from system Python.
  - Re-imports all 10 exported FBXs for automated integrity audit and renders a
    10x2 dark-studio Cycles AgX contact sheet (Front 3/4 + Rear/Side 3/4).
  - Cleans all temporary files in finally blocks.
"""

from __future__ import annotations

import argparse
import hashlib
import math
import os
import pathlib
import random
import re
import struct
import subprocess
import sys
import tempfile
from typing import Dict, List, Optional, Sequence, Tuple

# Support invoking directly with system Python (auto-reexecs inside Blender with clean env)
if __name__ == "__main__":
    try:
        import bpy  # type: ignore  # noqa: F401
    except ImportError:
        env = {k: v for k, v in os.environ.items() if not k.startswith("PYENV")}
        clean_path = ":".join(
            p for p in env.get("PATH", "").split(":") if p and "pyenv" not in p.lower()
        )
        env["PATH"] = clean_path
        cmd = [
            "blender",
            "--background",
            "--python",
            str(pathlib.Path(__file__).resolve()),
            "--",
            *sys.argv[1:],
        ]
        sys.exit(subprocess.call(cmd, env=env))

import bmesh  # type: ignore
import bpy  # type: ignore
import numpy as np
from mathutils import Euler, Matrix, Vector  # type: ignore
from PIL import Image, ImageDraw, ImageFilter

# ---------------------------------------------------------------------------
# Paths & Constants
# ---------------------------------------------------------------------------

SCRIPT_DIR = pathlib.Path(__file__).resolve().parent
REPO_ROOT = SCRIPT_DIR.parent.parent
ASSETS_DIR = REPO_ROOT / "Game" / "Assets"
RESOURCES_DIR = ASSETS_DIR / "Resources"
MODELS_DIR = RESOURCES_DIR / "Models"

QA_SHEET_DEFAULT = pathlib.Path(
    "/home/antigravity/.gemini/jetski/brain/v1/default/"
    "jetski_remote_agents_3p_devbox/983b108c-e908-451b-a069-fa2ba65ec636/"
    "t2_kd_eclipse_qa.png"
)

ATLAS_RES = 512
TILE_GRID = 4
TILE_PX = ATLAS_RES // TILE_GRID  # 128
TILE_UV = 1.0 / TILE_GRID         # 0.25
TILE_PAD = 0.016

ZONES: Dict[str, Tuple[int, int]] = {
    "MAIN":        (0, 0),
    "SECONDARY":   (1, 0),
    "TRIM_GOLD":   (2, 0),
    "ORGANIC":     (3, 0),
    "GLOW_MAIN":   (0, 1),
    "VEIN_ARMOR":  (1, 1),
    "METAL_DARK":  (2, 1),
    "DARK_RECESS": (3, 1),
    "ACCENT_A":    (0, 2),
    "ACCENT_B":    (1, 2),
    "HORN_CLAW":   (2, 2),
    "VISOR_FACE":  (3, 2),
    "METAL_LIGHT": (0, 3),
    "GLOW_ALT":    (1, 3),
    "CLOTH_PANEL": (2, 3),
    "FILIGREE":    (3, 3),
}

FOLDER_META_TEMPLATE = """fileFormatVersion: 2
guid: {guid}
folderAsset: yes
DefaultImporter:
  externalObjects: {{}}
  userData: 
  assetBundleName: 
  assetBundleVariant: 
"""

CLIP_ANIM_TEMPLATE = """    - serializedVersion: 16
      name: {clip_name}
      takeName: {take_name}
      internalID: {internal_id}
      firstFrame: {first_frame}
      lastFrame: {last_frame}
      wrapMode: {wrap_mode}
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
      additiveReferencePoseFrame: 0
"""

FBX_META_TEMPLATE = """fileFormatVersion: 2
guid: {guid}
ModelImporter:
  serializedVersion: 24300
  internalIDToNameTable: []
  externalObjects: {{}}
  materials:
    materialImportMode: 2
    materialName: 0
    materialSearch: 1
    materialLocation: 1
    searchTexturesGlobally: 0
  animations:
    legacyGenerateAnimations: 4
    bakeSimulation: 0
    resampleCurves: 1
    optimizeGameObjects: 0
    removeConstantScaleCurves: 0
    motionNodeName: 
    animationImportErrors: 
    animationImportWarnings: 
    animationRetargetingWarnings: 
    animationDoRetargetingWarnings: 0
    importAnimatedCustomProperties: 0
    importConstraints: 0
    animationCompression: 1
    animationRotationError: 0.5
    animationPositionError: 0.5
    animationScaleError: 0.5
    animationWrapMode: 0
    extraExposedTransformPaths: []
    extraUserProperties: []
{clip_section}    isReadable: 0
  meshes:
    lODScreenPercentages: []
    globalScale: 1
    meshCompression: 0
    addColliders: 0
    useSRGBMaterialColor: 1
    sortHierarchyByName: 1
    importPhysicalCameras: 1
    importVisibility: 1
    importBlendShapes: 1
    importCameras: 0
    importLights: 0
    nodeNameCollisionStrategy: 1
    fileIdsGeneration: 2
    swapUVChannels: 0
    generateSecondaryUV: 0
    useFileUnits: 1
    keepQuads: 0
    weldVertices: 1
    bakeAxisConversion: 0
    preserveHierarchy: 0
    skinWeightsMode: 0
    maxBonesPerVertex: 4
    minBoneWeight: 0.001
    optimizeBones: 1
    generateMeshLods: 0
    meshLodGenerationFlags: 0
    maximumMeshLod: -1
    meshOptimizationFlags: -1
    indexFormat: 0
    secondaryUVAngleDistortion: 8
    secondaryUVAreaDistortion: 15.000001
    secondaryUVHardAngle: 88
    secondaryUVMarginMethod: 1
    secondaryUVMinLightmapResolution: 40
    secondaryUVMinObjectScale: 1
    secondaryUVPackMargin: 4
    useFileScale: 1
    strictVertexDataChecks: 0
  tangentSpace:
    normalSmoothAngle: 60
    normalImportMode: 0
    tangentImportMode: 3
    normalCalculationMode: 4
    legacyComputeAllNormalsFromSmoothingGroupsWhenMeshHasBlendShapes: 0
    blendShapeNormalImportMode: 1
    normalSmoothingSource: 0
  referencedClips: []
  importAnimation: {import_anim}
  humanDescription:
    serializedVersion: 3
    human: []
    skeleton: []
    armTwist: 0.5
    foreArmTwist: 0.5
    upperLegTwist: 0.5
    legTwist: 0.5
    armStretch: 0.05
    legStretch: 0.05
    feetSpacing: 0
    globalScale: 1
    rootMotionBoneName: 
    hasTranslationDoF: 0
    hasExtraRoot: 0
    skeletonHasParents: 1
  lastHumanDescriptionAvatarSource: {{instanceID: 0}}
  autoGenerateAvatarMappingIfUnspecified: 1
  animationType: {anim_type}
  humanoidOversampling: 1
  avatarSetup: 0
  addHumanoidExtraRootOnlyWhenUsingAvatar: 1
  importBlendShapeDeformPercent: 1
  remapMaterialsIfMaterialImportModeIsNone: 0
  additionalBone: 0
  userData: 
  assetBundleName: 
  assetBundleVariant: 
"""

MAX_TOTAL_BYTES = 14 * 1024 * 1024

# ---------------------------------------------------------------------------
# Procedural Noise & 512x512 PBR Atlas Synthesis
# ---------------------------------------------------------------------------

def _hash_noise_2d(h: int, w: int, freq: int, seed: int) -> np.ndarray:
    rng = np.random.default_rng(seed)
    grid = rng.random((freq, freq), dtype=np.float32)
    y = (np.arange(h, dtype=np.float32) / h) * freq
    x = (np.arange(w, dtype=np.float32) / w) * freq
    yi = np.floor(y).astype(np.int32)
    xi = np.floor(x).astype(np.int32)
    yf = y - yi
    xf = x - xi
    sy = yf * yf * (3.0 - 2.0 * yf)
    sx = xf * xf * (3.0 - 2.0 * xf)
    y0 = yi % freq
    y1 = (yi + 1) % freq
    x0 = xi % freq
    x1 = (xi + 1) % freq
    c00 = grid[np.ix_(y0, x0)]
    c10 = grid[np.ix_(y0, x1)]
    c01 = grid[np.ix_(y1, x0)]
    c11 = grid[np.ix_(y1, x1)]
    top = c00 + (c10 - c00) * sx[None, :]
    bot = c01 + (c11 - c01) * sx[None, :]
    return top + (bot - top) * sy[:, None]


def _fbm(h: int, w: int, seed: int, octaves: Tuple[int, ...] = (4, 8, 16, 32)) -> np.ndarray:
    acc = np.zeros((h, w), dtype=np.float32)
    amp = 0.5
    tot = 0.0
    for i, freq in enumerate(octaves):
        acc += amp * _hash_noise_2d(h, w, freq, seed + i * 37)
        tot += amp
        amp *= 0.5
    return np.clip(acc / max(tot, 1e-6), 0.0, 1.0)


def _height_to_normal(height: np.ndarray, strength: float = 2.6) -> np.ndarray:
    dy = np.roll(height, -1, axis=0) - np.roll(height, 1, axis=0)
    dx = np.roll(height, -1, axis=1) - np.roll(height, 1, axis=1)
    nx = -dx * strength
    ny = dy * strength
    nz = np.ones_like(height)
    norm = np.sqrt(nx * nx + ny * ny + nz * nz) + 1e-6
    rgb = np.stack([(nx / norm) * 0.5 + 0.5, (ny / norm) * 0.5 + 0.5, (nz / norm) * 0.5 + 0.5], axis=-1)
    return np.clip(rgb * 255.0, 0, 255).astype(np.uint8)


def _lerp_rgb(c0: Tuple[float, float, float], c1: Tuple[float, float, float], t: np.ndarray) -> np.ndarray:
    t3 = t[..., None]
    a = np.array(c0, dtype=np.float32)[None, None, :]
    b = np.array(c1, dtype=np.float32)[None, None, :]
    return a + (b - a) * t3


def _tile_slice(zone: str) -> Tuple[slice, slice]:
    cx, cy = ZONES[zone]
    x0 = cx * TILE_PX
    y0 = cy * TILE_PX
    return slice(y0, y0 + TILE_PX), slice(x0, x0 + TILE_PX)


def _paint_tile_patterns(
    zone_cfg: Dict[str, dict], seed: int
) -> Tuple[np.ndarray, np.ndarray, np.ndarray, np.ndarray, np.ndarray]:
    """Generate 512x512 RGB/L arrays: albedo, metallic, roughness, height, emissive."""
    alb = np.zeros((ATLAS_RES, ATLAS_RES, 3), dtype=np.float32)
    met = np.zeros((ATLAS_RES, ATLAS_RES), dtype=np.float32)
    rgh = np.full((ATLAS_RES, ATLAS_RES), 0.55, dtype=np.float32)
    hgt = np.full((ATLAS_RES, ATLAS_RES), 0.5, dtype=np.float32)
    emi = np.zeros((ATLAS_RES, ATLAS_RES, 3), dtype=np.float32)

    yy, xx = np.mgrid[0:TILE_PX, 0:TILE_PX].astype(np.float32) / float(TILE_PX)
    edge_dist = np.minimum(np.minimum(xx, 1.0 - xx), np.minimum(yy, 1.0 - yy))
    border_mask = np.clip((0.08 - edge_dist) / 0.08, 0.0, 1.0)
    rivet_grid = (
        (np.abs(((xx * 6.0 + 0.5) % 1.0) - 0.5) < 0.14)
        & (np.abs(((yy * 6.0 + 0.5) % 1.0) - 0.5) < 0.14)
        & ((xx < 0.14) | (xx > 0.86) | (yy < 0.14) | (yy > 0.86))
    ).astype(np.float32)
    seam_h = (np.abs(((yy * 2.0) % 1.0) - 0.5) < 0.022).astype(np.float32)
    seam_v = (np.abs(((xx * 2.0) % 1.0) - 0.5) < 0.020).astype(np.float32)
    panel_seams = np.maximum(seam_h, seam_v)

    for idx, (zname, cfg) in enumerate(zone_cfg.items()):
        sy, sx = _tile_slice(zname)
        n1 = _fbm(TILE_PX, TILE_PX, seed + idx * 101)
        n2 = _fbm(TILE_PX, TILE_PX, seed + idx * 101 + 53, (8, 16, 32, 64))
        brush = _hash_noise_2d(TILE_PX, 1, 24, seed + idx * 19 + 7)
        brush = np.repeat(brush, TILE_PX, axis=1)
        pattern = cfg.get("pattern", "plate")

        c0 = cfg["c0"]
        c1 = cfg["c1"]
        m_base = float(cfg.get("met", 0.0))
        r_base = float(cfg.get("rgh", 0.55))
        e_col = cfg.get("emi", None)
        e_str = float(cfg.get("emi_str", 0.0))

        t = np.clip(n1 * 0.72 + n2 * 0.28, 0.0, 1.0)
        col = _lerp_rgb(c0, c1, t)
        hm = 0.5 + (n1 - 0.5) * 0.35 + (n2 - 0.5) * 0.18
        mm = np.full((TILE_PX, TILE_PX), m_base, dtype=np.float32)
        rm = np.clip(r_base + (n2 - 0.5) * 0.18, 0.08, 0.96)
        em = np.zeros((TILE_PX, TILE_PX, 3), dtype=np.float32)

        if pattern == "plate":
            # Brushed armor / hull plating with panel seams, rivets & darkened soot corners
            col = col * (0.90 + 0.16 * brush[..., None])
            col = col * (1.0 - 0.42 * panel_seams[..., None])
            col = col * (1.0 - 0.28 * border_mask[..., None])
            col = np.clip(col + rivet_grid[..., None] * 0.08, 0.0, 1.0)
            hm = hm - panel_seams * 0.28 + rivet_grid * 0.22 + (brush - 0.5) * 0.06
            rm = np.clip(rm + panel_seams * 0.18 - rivet_grid * 0.12 + border_mask * 0.10, 0.08, 0.96)
            mm = np.clip(mm + rivet_grid * 0.15 - panel_seams * 0.20, 0.0, 1.0)
        elif pattern == "fluted_armor":
            # Gothic fluted obsidian plate with subtle engraved ribs & rim highlights
            flute = 0.5 + 0.5 * np.sin((xx * 6.0 * math.pi * 2.0) + n1 * 0.45)
            col = col * (0.86 + 0.22 * flute[..., None])
            col = col * (1.0 - 0.36 * panel_seams[..., None])
            col = col * (1.0 - 0.22 * border_mask[..., None])
            hm = hm + (flute - 0.5) * 0.24 - panel_seams * 0.22
            rm = np.clip(rm - flute * 0.08 + panel_seams * 0.16, 0.10, 0.92)
        elif pattern == "weave":
            # Heavy woven canvas / mantle fabric with crosshatch threads & stitched border
            warp = 0.5 + 0.5 * np.sin(xx * 38.0 * math.pi)
            weft = 0.5 + 0.5 * np.sin(yy * 38.0 * math.pi)
            weave = warp * 0.5 + weft * 0.5
            col = col * (0.85 + 0.22 * weave[..., None])
            col = col * (1.0 - 0.22 * border_mask[..., None])
            stitch = (
                ((np.abs(edge_dist - 0.065) < 0.012) & (((xx + yy) * 28.0 % 1.0) < 0.55))
            ).astype(np.float32)
            col = np.clip(col + stitch[..., None] * 0.14, 0.0, 1.0)
            hm = hm + (weave - 0.5) * 0.18 + stitch * 0.12
            rm = np.clip(rm + (1.0 - weave) * 0.10, 0.55, 0.98)
        elif pattern == "rock":
            # Stratified volcanic basalt / cracked obsidian
            strata = 0.5 + 0.5 * np.sin(yy * 14.0 * math.pi + n1 * 5.2)
            crack = (np.abs(n2 - 0.5) < 0.045).astype(np.float32)
            col = col * (0.80 + 0.28 * strata[..., None]) * (1.0 - 0.55 * crack[..., None])
            hm = hm + (strata - 0.5) * 0.28 - crack * 0.42
            rm = np.clip(rm + crack * 0.18, 0.48, 0.98)
        elif pattern == "veins":
            # Dark armor/rock cracked with faint molten/crimson fissures
            ridge = np.clip(1.0 - np.abs(n1 - 0.5) * 14.0, 0.0, 1.0) ** 2
            ridge2 = np.clip(1.0 - np.abs(n2 - 0.48) * 16.0, 0.0, 1.0) ** 2
            vein = np.clip(ridge + ridge2 * 0.7, 0.0, 1.0)
            col = col * (1.0 - 0.35 * vein[..., None])
            if e_col is not None:
                vcol = np.array(e_col, dtype=np.float32)[None, None, :]
                col = np.clip(col + vcol * vein[..., None] * 0.65, 0.0, 1.0)
                em = vcol * vein[..., None] * e_str
            hm = hm - vein * 0.32
            rm = np.clip(rm - vein * 0.28, 0.12, 0.95)
        elif pattern == "gold_trim":
            # Burnished engraved gold/brass with recessed relief lines
            scroll = np.clip(np.sin((xx * 8.0 + yy * 4.0) * math.pi) * np.cos((yy * 8.0 - xx * 4.0) * math.pi), 0.0, 1.0)
            groove = (np.abs(yy - 0.5) < 0.045) | (np.abs(yy - 0.18) < 0.025) | (np.abs(yy - 0.82) < 0.025)
            groove_f = groove.astype(np.float32)
            col = col * (0.88 + 0.18 * scroll[..., None]) * (1.0 - 0.36 * groove_f[..., None])
            hm = hm + scroll * 0.16 - groove_f * 0.26
            rm = np.clip(rm + groove_f * 0.22 - scroll * 0.08, 0.12, 0.65)
            mm = np.clip(mm - groove_f * 0.18, 0.35, 1.0)
        elif pattern == "filigree":
            # Engraved sigil / rune band with enamel recess
            rune_band = (
                (np.abs(yy - 0.5) < 0.18)
                & (np.sin(xx * 18.0 * math.pi + np.sin(yy * 24.0 * math.pi)) > 0.35)
            ).astype(np.float32)
            col = _lerp_rgb(c0, c1, np.clip(rune_band * 0.85 + n1 * 0.25, 0.0, 1.0))
            if e_col is not None:
                vcol = np.array(e_col, dtype=np.float32)[None, None, :]
                em = vcol * rune_band[..., None] * e_str
            hm = hm + rune_band * 0.24
            mm = np.clip(m_base + rune_band * 0.45, 0.0, 1.0)
            rm = np.clip(r_base - rune_band * 0.25, 0.14, 0.88)
        elif pattern == "glow":
            # Soft radial core + subtle crystalline shimmer (restrained under AgX)
            rad = np.sqrt((xx - 0.5) ** 2 + (yy - 0.5) ** 2) * 2.0
            core = np.clip(1.0 - rad * 0.55, 0.38, 1.0)
            col = _lerp_rgb(c0, c1, np.clip(core * 0.8 + n2 * 0.25, 0.0, 1.0))
            if e_col is not None:
                vcol = np.array(e_col, dtype=np.float32)[None, None, :]
                em = vcol * (core[..., None] * (0.78 + 0.22 * n2[..., None])) * e_str
            hm = hm + (n2 - 0.5) * 0.12
            rm = np.clip(r_base, 0.08, 0.45)
        elif pattern == "screen":
            # Salvaged diagnostic display with horizontal scanlines & bar graphics
            scan = 0.78 + 0.22 * (np.sin(yy * 48.0 * math.pi) > 0).astype(np.float32)
            bars = ((xx > 0.12) & (xx < 0.88) & (yy > 0.22) & (yy < 0.78) & (np.abs(((yy * 5.0) % 1.0) - 0.5) < 0.16)).astype(np.float32)
            col = col * scan[..., None]
            if e_col is not None:
                vcol = np.array(e_col, dtype=np.float32)[None, None, :]
                col = np.clip(col + vcol * bars[..., None] * 0.55, 0.0, 1.0)
                em = vcol * bars[..., None] * e_str
            rm = np.full((TILE_PX, TILE_PX), 0.16, dtype=np.float32)
        elif pattern == "horn":
            # Lengthwise bone/horn/timber striations with base-to-tip gradient
            grain = 0.5 + 0.5 * np.sin(xx * 26.0 * math.pi + n1 * 3.8)
            grad = np.clip(yy * 0.85 + n2 * 0.2, 0.0, 1.0)
            col = _lerp_rgb(c0, c1, grad) * (0.85 + 0.20 * grain[..., None])
            hm = hm + (grain - 0.5) * 0.22
            rm = np.clip(r_base + (1.0 - grain) * 0.12, 0.28, 0.88)
        elif pattern == "flesh":
            # Striated dark crimson sinew / organic hide
            striation = 0.5 + 0.5 * np.sin(xx * 18.0 * math.pi + n1 * 6.0)
            col = col * (0.78 + 0.34 * striation[..., None])
            hm = hm + (striation - 0.5) * 0.30
            rm = np.clip(r_base + (n2 - 0.5) * 0.18, 0.24, 0.78)
        elif pattern == "blade":
            # Damascus / brushed eclipse blade steel with central fuller groove
            wave = 0.5 + 0.5 * np.sin((yy * 18.0 + n1 * 6.5) * math.pi)
            fuller = (np.abs(xx - 0.5) < 0.075).astype(np.float32)
            edge_glint = (np.minimum(xx, 1.0 - xx) < 0.10).astype(np.float32)
            col = col * (0.88 + 0.16 * wave[..., None])
            col = col * (1.0 - 0.38 * fuller[..., None]) + edge_glint[..., None] * 0.10
            if e_col is not None:
                vcol = np.array(e_col, dtype=np.float32)[None, None, :]
                em = vcol * (fuller * 0.85 + edge_glint * 0.25)[..., None] * e_str
            hm = hm - fuller * 0.28 + (wave - 0.5) * 0.08
            rm = np.clip(rm - edge_glint * 0.14 + fuller * 0.12, 0.08, 0.55)

        alb[sy, sx] = np.clip(col, 0.0, 1.0)
        met[sy, sx] = np.clip(mm, 0.0, 1.0)
        rgh[sy, sx] = np.clip(rm, 0.06, 0.99)
        hgt[sy, sx] = np.clip(hm, 0.0, 1.0)
        emi[sy, sx] = np.clip(em, 0.0, 1.0)

    alb_u8 = np.clip(alb * 255.0, 0, 255).astype(np.uint8)
    met_u8 = np.clip(met * 255.0, 0, 255).astype(np.uint8)
    rgh_u8 = np.clip(rgh * 255.0, 0, 255).astype(np.uint8)
    nrm_u8 = _height_to_normal(hgt, strength=3.0)
    emi_u8 = np.clip(emi * 255.0, 0, 255).astype(np.uint8)
    return alb_u8, met_u8, rgh_u8, nrm_u8, emi_u8


def build_khardun_palette(seed: int) -> Dict[str, dict]:
    return {
        "MAIN":        {"pattern": "plate",       "c0": (0.58, 0.53, 0.46), "c1": (0.72, 0.67, 0.59), "met": 0.45, "rgh": 0.50},
        "SECONDARY":   {"pattern": "plate",       "c0": (0.18, 0.16, 0.15), "c1": (0.29, 0.26, 0.24), "met": 0.62, "rgh": 0.52},
        "TRIM_GOLD":   {"pattern": "gold_trim",   "c0": (0.52, 0.41, 0.26), "c1": (0.72, 0.59, 0.39), "met": 0.82, "rgh": 0.36},
        "ORGANIC":     {"pattern": "weave",       "c0": (0.42, 0.18, 0.10), "c1": (0.60, 0.27, 0.15), "met": 0.00, "rgh": 0.84},
        "GLOW_MAIN":   {"pattern": "glow",        "c0": (0.86, 0.45, 0.12), "c1": (1.00, 0.78, 0.36), "met": 0.00, "rgh": 0.22, "emi": (1.00, 0.64, 0.20), "emi_str": 0.90},
        "VEIN_ARMOR":  {"pattern": "plate",       "c0": (0.25, 0.26, 0.28), "c1": (0.37, 0.36, 0.35), "met": 0.58, "rgh": 0.54},
        "METAL_DARK":  {"pattern": "plate",       "c0": (0.11, 0.10, 0.10), "c1": (0.20, 0.18, 0.17), "met": 0.75, "rgh": 0.44},
        "DARK_RECESS": {"pattern": "rock",        "c0": (0.06, 0.05, 0.05), "c1": (0.13, 0.11, 0.10), "met": 0.10, "rgh": 0.92},
        "ACCENT_A":    {"pattern": "weave",       "c0": (0.49, 0.30, 0.16), "c1": (0.66, 0.42, 0.24), "met": 0.00, "rgh": 0.82},
        "ACCENT_B":    {"pattern": "rock",        "c0": (0.16, 0.14, 0.13), "c1": (0.29, 0.25, 0.22), "met": 0.05, "rgh": 0.86},
        "HORN_CLAW":   {"pattern": "horn",        "c0": (0.34, 0.24, 0.16), "c1": (0.62, 0.53, 0.42), "met": 0.00, "rgh": 0.74},
        "VISOR_FACE":  {"pattern": "screen",      "c0": (0.08, 0.19, 0.21), "c1": (0.14, 0.36, 0.39), "met": 0.15, "rgh": 0.18, "emi": (0.16, 0.82, 0.88), "emi_str": 0.70},
        "METAL_LIGHT": {"pattern": "plate",       "c0": (0.48, 0.46, 0.43), "c1": (0.64, 0.61, 0.57), "met": 0.78, "rgh": 0.34},
        "GLOW_ALT":    {"pattern": "glow",        "c0": (0.12, 0.56, 0.62), "c1": (0.36, 0.90, 0.95), "met": 0.00, "rgh": 0.18, "emi": (0.20, 0.84, 0.90), "emi_str": 0.85},
        "CLOTH_PANEL": {"pattern": "weave",       "c0": (0.28, 0.14, 0.10), "c1": (0.42, 0.21, 0.14), "met": 0.00, "rgh": 0.86},
        "FILIGREE":    {"pattern": "gold_trim",   "c0": (0.34, 0.22, 0.14), "c1": (0.56, 0.38, 0.24), "met": 0.72, "rgh": 0.42},
    }


def build_eclipse_palette(variant: str) -> Dict[str, dict]:
    p = {
        "MAIN":        {"pattern": "fluted_armor", "c0": (0.15, 0.13, 0.21), "c1": (0.31, 0.27, 0.40), "met": 0.72, "rgh": 0.34},
        "SECONDARY":   {"pattern": "plate",        "c0": (0.19, 0.15, 0.20), "c1": (0.33, 0.27, 0.32), "met": 0.66, "rgh": 0.40},
        "TRIM_GOLD":   {"pattern": "gold_trim",    "c0": (0.60, 0.44, 0.19), "c1": (0.90, 0.71, 0.34), "met": 0.90, "rgh": 0.26},
        "ORGANIC":     {"pattern": "flesh",        "c0": (0.24, 0.06, 0.09), "c1": (0.44, 0.12, 0.16), "met": 0.05, "rgh": 0.56},
        "GLOW_MAIN":   {"pattern": "glow",         "c0": (0.68, 0.09, 0.11), "c1": (0.96, 0.28, 0.16), "met": 0.00, "rgh": 0.18, "emi": (0.96, 0.18, 0.14), "emi_str": 0.85},
        "VEIN_ARMOR":  {"pattern": "veins",        "c0": (0.13, 0.11, 0.18), "c1": (0.25, 0.21, 0.30), "met": 0.58, "rgh": 0.38, "emi": (0.84, 0.14, 0.14), "emi_str": 0.42},
        "METAL_DARK":  {"pattern": "plate",        "c0": (0.10, 0.09, 0.14), "c1": (0.20, 0.17, 0.25), "met": 0.78, "rgh": 0.34},
        "DARK_RECESS": {"pattern": "rock",         "c0": (0.05, 0.04, 0.08), "c1": (0.12, 0.10, 0.16), "met": 0.18, "rgh": 0.80},
        "ACCENT_A":    {"pattern": "plate",        "c0": (0.66, 0.61, 0.52), "c1": (0.86, 0.80, 0.70), "met": 0.18, "rgh": 0.44},
        "ACCENT_B":    {"pattern": "gold_trim",    "c0": (0.76, 0.63, 0.38), "c1": (0.95, 0.83, 0.55), "met": 0.84, "rgh": 0.27},
        "HORN_CLAW":   {"pattern": "horn",         "c0": (0.18, 0.14, 0.16), "c1": (0.70, 0.61, 0.49), "met": 0.06, "rgh": 0.48},
        "VISOR_FACE":  {"pattern": "plate",        "c0": (0.12, 0.10, 0.18), "c1": (0.24, 0.20, 0.30), "met": 0.86, "rgh": 0.22},
        "METAL_LIGHT": {"pattern": "blade",        "c0": (0.46, 0.44, 0.50), "c1": (0.76, 0.72, 0.78), "met": 0.92, "rgh": 0.22, "emi": (0.90, 0.18, 0.16), "emi_str": 0.35},
        "GLOW_ALT":    {"pattern": "glow",         "c0": (0.86, 0.56, 0.14), "c1": (1.00, 0.84, 0.42), "met": 0.00, "rgh": 0.16, "emi": (0.98, 0.72, 0.24), "emi_str": 0.80},
        "CLOTH_PANEL": {"pattern": "weave",        "c0": (0.22, 0.09, 0.19), "c1": (0.40, 0.13, 0.22), "met": 0.04, "rgh": 0.78},
        "FILIGREE":    {"pattern": "filigree",     "c0": (0.36, 0.09, 0.12), "c1": (0.85, 0.66, 0.30), "met": 0.64, "rgh": 0.32, "emi": (0.82, 0.18, 0.16), "emi_str": 0.28},
    }
    if variant == "bicephalous":
        p["ACCENT_A"]["c0"] = (0.74, 0.69, 0.59)
        p["ACCENT_A"]["c1"] = (0.92, 0.88, 0.78)
        p["ACCENT_B"]["emi"] = (0.98, 0.76, 0.32)
        p["ACCENT_B"]["emi_str"] = 0.14
    elif variant == "paladin":
        p["MAIN"] = {"pattern": "fluted_armor", "c0": (0.16, 0.13, 0.22), "c1": (0.34, 0.28, 0.42), "met": 0.72, "rgh": 0.32}
        p["SECONDARY"] = {"pattern": "plate", "c0": (0.22, 0.16, 0.24), "c1": (0.38, 0.29, 0.39), "met": 0.65, "rgh": 0.38}
        p["VEIN_ARMOR"] = {"pattern": "veins", "c0": (0.14, 0.10, 0.16), "c1": (0.26, 0.19, 0.26), "met": 0.52, "rgh": 0.40, "emi": (0.88, 0.16, 0.14), "emi_str": 0.48}
        p["ORGANIC"] = {"pattern": "flesh", "c0": (0.28, 0.06, 0.08), "c1": (0.48, 0.12, 0.15), "met": 0.08, "rgh": 0.52}
    elif variant == "hollow":
        p["MAIN"]["c0"] = (0.12, 0.11, 0.20)
        p["MAIN"]["c1"] = (0.24, 0.22, 0.36)
        p["CLOTH_PANEL"]["c0"] = (0.18, 0.10, 0.25)
        p["CLOTH_PANEL"]["c1"] = (0.34, 0.12, 0.24)
    elif variant == "hound":
        p["MAIN"] = {"pattern": "rock", "c0": (0.15, 0.13, 0.18), "c1": (0.30, 0.25, 0.32), "met": 0.36, "rgh": 0.50}
        p["SECONDARY"] = {"pattern": "plate", "c0": (0.18, 0.15, 0.20), "c1": (0.32, 0.26, 0.30), "met": 0.60, "rgh": 0.42}
        p["CLOTH_PANEL"] = {"pattern": "weave", "c0": (0.14, 0.11, 0.17), "c1": (0.25, 0.19, 0.27), "met": 0.12, "rgh": 0.68}
        p["VEIN_ARMOR"] = {"pattern": "veins", "c0": (0.14, 0.11, 0.16), "c1": (0.24, 0.19, 0.24), "met": 0.34, "rgh": 0.48, "emi": (0.92, 0.20, 0.12), "emi_str": 0.38}
    elif variant == "inquisitor":
        p["MAIN"] = {"pattern": "fluted_armor", "c0": (0.16, 0.10, 0.26), "c1": (0.34, 0.21, 0.46), "met": 0.78, "rgh": 0.26}
        p["SECONDARY"] = {"pattern": "plate", "c0": (0.12, 0.10, 0.19), "c1": (0.24, 0.19, 0.32), "met": 0.72, "rgh": 0.34}
        p["GLOW_MAIN"] = {"pattern": "glow", "c0": (0.64, 0.08, 0.14), "c1": (0.94, 0.24, 0.20), "met": 0.00, "rgh": 0.16, "emi": (0.94, 0.16, 0.18), "emi_str": 0.72}
    return p


def create_packed_pbr_material(
    asset_name: str, zone_cfg: Dict[str, dict], seed: int, tmp_dir: pathlib.Path
) -> bpy.types.Material:
    alb_u8, met_u8, rgh_u8, nrm_u8, emi_u8 = _paint_tile_patterns(zone_cfg, seed)
    paths: Dict[str, pathlib.Path] = {}
    for suffix, arr, mode in [
        ("albedo",    alb_u8, "RGB"),
        ("metallic",  met_u8, "L"),
        ("roughness", rgh_u8, "L"),
        ("normal",    nrm_u8, "RGB"),
        ("emissive",  emi_u8, "RGB"),
    ]:
        p = tmp_dir / f"{asset_name}_{suffix}.png"
        Image.fromarray(arr, mode=mode).save(p, format="PNG", optimize=True)
        paths[suffix] = p

    mat = bpy.data.materials.new("model")
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    out.location = (600, 0)
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.location = (260, 0)
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])

    def _load_tex(suffix: str, non_color: bool, loc_y: int) -> bpy.types.ShaderNodeTexImage:
        img = bpy.data.images.load(str(paths[suffix]), check_existing=False)
        img.name = f"{asset_name}_{suffix}.png"
        img.colorspace_settings.name = "Non-Color" if non_color else "sRGB"
        img.pack()
        node = nt.nodes.new("ShaderNodeTexImage")
        node.image = img
        node.location = (-260, loc_y)
        return node

    t_alb = _load_tex("albedo", False, 320)
    t_met = _load_tex("metallic", True, 60)
    t_rgh = _load_tex("roughness", True, -200)
    t_nrm = _load_tex("normal", True, -460)
    t_emi = _load_tex("emissive", False, -720)

    nt.links.new(t_alb.outputs["Color"], bsdf.inputs["Base Color"])
    nt.links.new(t_met.outputs["Color"], bsdf.inputs["Metallic"])
    nt.links.new(t_rgh.outputs["Color"], bsdf.inputs["Roughness"])

    nmap = nt.nodes.new("ShaderNodeNormalMap")
    nmap.location = (20, -460)
    nmap.inputs["Strength"].default_value = 0.90
    nt.links.new(t_nrm.outputs["Color"], nmap.inputs["Color"])
    nt.links.new(nmap.outputs["Normal"], bsdf.inputs["Normal"])

    nt.links.new(t_emi.outputs["Color"], bsdf.inputs["Emission Color"])
    bsdf.inputs["Emission Strength"].default_value = 1.05
    return mat


# ---------------------------------------------------------------------------
# UV Projection & BMesh Sculpting Helpers
# ---------------------------------------------------------------------------

def _uv_rect(zone: str) -> Tuple[float, float, float, float]:
    cx, cy = ZONES[zone]
    u0 = cx * TILE_UV + TILE_PAD
    u1 = (cx + 1) * TILE_UV - TILE_PAD
    # PIL row 0 is top; Blender UV V=1 is top
    v1 = 1.0 - cy * TILE_UV - TILE_PAD
    v0 = 1.0 - (cy + 1) * TILE_UV + TILE_PAD
    return u0, v0, u1, v1


def _assign_box_uv_to_bm(bm: bmesh.types.BMesh, uv_layer, faces: Sequence[bmesh.types.BMFace], zone: str, scale: float = 0.85) -> None:
    u0, v0, u1, v1 = _uv_rect(zone)
    du = u1 - u0
    dv = v1 - v0
    if not faces:
        return
    # compute local bbox for neat fit inside tile
    us: List[float] = []
    vs: List[float] = []
    cache = []
    for f in faces:
        n = f.normal
        ax, ay, az = abs(n.x), abs(n.y), abs(n.z)
        coords = []
        for loop in f.loops:
            p = loop.vert.co
            if az >= ax and az >= ay:
                u, v = p.x * scale, p.y * scale
            elif ax >= ay:
                u, v = p.y * scale, p.z * scale
            else:
                u, v = p.x * scale, p.z * scale
            coords.append((loop, u, v))
            us.append(u)
            vs.append(v)
        cache.append(coords)
    min_u, max_u = min(us), max(us)
    min_v, max_v = min(vs), max(vs)
    span_u = max(max_u - min_u, 1e-4)
    span_v = max(max_v - min_v, 1e-4)
    for coords in cache:
        for loop, u, v in coords:
            nu = (u - min_u) / span_u
            nv = (v - min_v) / span_v
            loop[uv_layer].uv = (u0 + nu * du, v0 + nv * dv)


class MeshBuilder:
    """Clean procedural bmesh assembler producing 1 triangulated static mesh with tile UVs."""

    def __init__(self, name: str):
        self.name = name
        self.bm = bmesh.new()
        self.uv = self.bm.loops.layers.uv.new("UVMap")

    def _finish_part(self, verts: Sequence[bmesh.types.BMVert], zone: str, smooth: bool = False) -> None:
        vset = set(verts)
        faces = [f for f in self.bm.faces if all(v in vset for v in f.verts)]
        self.bm.normal_update()
        bmesh.ops.recalc_face_normals(self.bm, faces=faces)
        for f in faces:
            f.smooth = smooth
        _assign_box_uv_to_bm(self.bm, self.uv, faces, zone)

    def add_box(
        self,
        center: Tuple[float, float, float],
        size: Tuple[float, float, float],
        zone: str,
        rot: Tuple[float, float, float] = (0.0, 0.0, 0.0),
        bevel: float = 0.0,
        bevel_segs: int = 1,
        smooth: bool = False,
    ) -> None:
        sx, sy, sz = size
        xf = Matrix.Translation(center) @ Euler(rot, "XYZ").to_matrix().to_4x4() @ Matrix.Diagonal((sx, sy, sz, 1.0))
        ret = bmesh.ops.create_cube(self.bm, size=1.0, matrix=xf)
        verts = ret["verts"]
        if bevel > 0.0:
            vset = set(verts)
            edges = [e for e in self.bm.edges if e.verts[0] in vset and e.verts[1] in vset]
            bev = bmesh.ops.bevel(
                self.bm,
                geom=edges,
                offset=bevel,
                offset_type="OFFSET",
                segments=bevel_segs,
                profile=0.5,
                affect="EDGES",
                clamp_overlap=True,
            )
            verts = list(vset | {v for v in bev["verts"] if v.is_valid})
        self._finish_part(verts, zone, smooth=smooth)

    def add_loft(
        self,
        points: Sequence[Tuple[float, float, float]],
        radii: Sequence[Tuple[float, float]],
        zone: str,
        sides: int = 10,
        twist: float = 0.0,
        cap_start: bool = True,
        cap_end: bool = True,
        smooth: bool = True,
        super_exp: float = 1.0,
    ) -> None:
        """Sweep an elliptical/superellipse cross-section along a 3D spine curve."""
        n = len(points)
        pts = [Vector(p) for p in points]
        rings: List[List[bmesh.types.BMVert]] = []
        up_ref = Vector((0.0, 0.0, 1.0))
        for i in range(n):
            if i == 0:
                tang = (pts[1] - pts[0]).normalized()
            elif i == n - 1:
                tang = (pts[-1] - pts[-2]).normalized()
            else:
                tang = (pts[i + 1] - pts[i - 1]).normalized()
            if tang.length < 1e-6:
                tang = Vector((0.0, 0.0, 1.0))
            ref = Vector((1.0, 0.0, 0.0)) if abs(tang.dot(up_ref)) > 0.94 else up_ref
            side_v = tang.cross(ref).normalized()
            binorm = side_v.cross(tang).normalized()
            rx, ry = radii[i]
            ring: List[bmesh.types.BMVert] = []
            ang_off = twist * (i / max(n - 1, 1))
            for s in range(sides):
                ang = (s / sides) * math.tau + ang_off
                ca, sa = math.cos(ang), math.sin(ang)
                if abs(super_exp - 1.0) > 1e-3:
                    ca = math.copysign(abs(ca) ** super_exp, ca)
                    sa = math.copysign(abs(sa) ** super_exp, sa)
                pos = pts[i] + side_v * (ca * rx) + binorm * (sa * ry)
                ring.append(self.bm.verts.new(pos))
            rings.append(ring)

        created_faces: List[bmesh.types.BMFace] = []
        for i in range(n - 1):
            r0, r1 = rings[i], rings[i + 1]
            for s in range(sides):
                sn = (s + 1) % sides
                f = self.bm.faces.new((r0[s], r0[sn], r1[sn], r1[s]))
                f.smooth = smooth
                created_faces.append(f)
        if cap_start:
            c0 = self.bm.verts.new(pts[0])
            for s in range(sides):
                sn = (s + 1) % sides
                f = self.bm.faces.new((c0, rings[0][sn], rings[0][s]))
                f.smooth = False
                created_faces.append(f)
        if cap_end:
            c1 = self.bm.verts.new(pts[-1])
            for s in range(sides):
                sn = (s + 1) % sides
                f = self.bm.faces.new((c1, rings[-1][s], rings[-1][sn]))
                f.smooth = False
                created_faces.append(f)

        self.bm.normal_update()
        bmesh.ops.recalc_face_normals(self.bm, faces=created_faces)
        # Clean cylindrical UV mapping into target tile
        u0, v0, u1, v1 = _uv_rect(zone)
        du, dv = u1 - u0, v1 - v0
        v_map = {v: (ri, si) for ri, r in enumerate(rings) for si, v in enumerate(r)}
        for f in created_faces:
            for loop in f.loops:
                if loop.vert in v_map:
                    ri, si = v_map[loop.vert]
                    loop[self.uv].uv = (u0 + (si / sides) * du, v0 + (ri / max(n - 1, 1)) * dv)
                else:
                    loop[self.uv].uv = (u0 + 0.5 * du, v0 + 0.5 * dv)

    def add_lathe(
        self,
        profile_rz: Sequence[Tuple[float, float]],
        zone: str,
        segs: int = 16,
        center: Tuple[float, float, float] = (0.0, 0.0, 0.0),
        rot: Tuple[float, float, float] = (0.0, 0.0, 0.0),
        cap_bottom: bool = True,
        cap_top: bool = True,
        smooth: bool = True,
    ) -> None:
        xf = Matrix.Translation(center) @ Euler(rot, "XYZ").to_matrix().to_4x4()
        rings = []
        for r, z in profile_rz:
            rr = max(r, 0.002)
            ring = []
            for s in range(segs):
                ang = (s / segs) * math.tau
                p = xf @ Vector((math.cos(ang) * rr, math.sin(ang) * rr, z))
                ring.append(self.bm.verts.new(p))
            rings.append(ring)
        faces = []
        for i in range(len(rings) - 1):
            r0, r1 = rings[i], rings[i + 1]
            for s in range(segs):
                sn = (s + 1) % segs
                f = self.bm.faces.new((r0[s], r0[sn], r1[sn], r1[s]))
                f.smooth = smooth
                faces.append(f)
        if cap_bottom:
            cb = self.bm.verts.new(xf @ Vector((0.0, 0.0, profile_rz[0][1])))
            for s in range(segs):
                sn = (s + 1) % segs
                f = self.bm.faces.new((cb, rings[0][sn], rings[0][s]))
                f.smooth = False
                faces.append(f)
        if cap_top:
            ct = self.bm.verts.new(xf @ Vector((0.0, 0.0, profile_rz[-1][1])))
            for s in range(segs):
                sn = (s + 1) % segs
                f = self.bm.faces.new((ct, rings[-1][s], rings[-1][sn]))
                f.smooth = False
                faces.append(f)
        self.bm.normal_update()
        bmesh.ops.recalc_face_normals(self.bm, faces=faces)
        _assign_box_uv_to_bm(self.bm, self.uv, faces, zone)

    def add_torus_arc(
        self,
        major_r: float,
        minor_r: float,
        zone: str,
        center: Tuple[float, float, float] = (0.0, 0.0, 0.0),
        rot: Tuple[float, float, float] = (0.0, 0.0, 0.0),
        arc_start: float = 0.0,
        arc_end: float = math.tau,
        major_segs: int = 24,
        minor_segs: int = 8,
        flatten_y: float = 1.0,
    ) -> None:
        closed = abs((arc_end - arc_start) - math.tau) < 1e-3
        xf = Matrix.Translation(center) @ Euler(rot, "XYZ").to_matrix().to_4x4()
        pts = []
        steps = major_segs if closed else major_segs + 1
        for i in range(steps):
            t = arc_start + (arc_end - arc_start) * (i / major_segs)
            pts.append(xf @ Vector((math.cos(t) * major_r, 0.0, math.sin(t) * major_r)))
        if closed:
            pts.append(pts[0])
        self.add_loft(
            [tuple(p) for p in pts],
            [(minor_r, minor_r * flatten_y)] * len(pts),
            zone,
            sides=minor_segs,
            cap_start=not closed,
            cap_end=not closed,
            smooth=True,
        )

    def add_rock(
        self,
        center: Tuple[float, float, float],
        scale: Tuple[float, float, float],
        zone: str,
        seed: int,
        subdivisions: int = 2,
        flat_bottom: bool = True,
    ) -> None:
        rng = random.Random(seed)
        ret = bmesh.ops.create_icosphere(self.bm, subdivisions=subdivisions, radius=1.0)
        verts = ret["verts"]
        sx, sy, sz = scale
        cx, cy, cz = center
        for v in verts:
            p = v.co
            n = 0.78 + 0.36 * math.sin(p.x * 3.1 + seed) * math.cos(p.y * 2.7 - seed * 0.4)
            n += rng.uniform(-0.08, 0.08)
            x = p.x * sx * n
            y = p.y * sy * n
            z = p.z * sz * n
            if flat_bottom and z < -sz * 0.32:
                z = -sz * 0.32 + (z + sz * 0.32) * 0.25
            v.co = Vector((cx + x, cy + y, cz + z))
        self._finish_part(verts, zone, smooth=False)

    def add_crystal_shard(
        self,
        base: Tuple[float, float, float],
        height: float,
        radius: float,
        zone: str,
        rot: Tuple[float, float, float] = (0.0, 0.0, 0.0),
        sides: int = 6,
    ) -> None:
        xf = Matrix.Translation(base) @ Euler(rot, "XYZ").to_matrix().to_4x4()
        pts = [
            tuple(xf @ Vector((0.0, 0.0, 0.0))),
            tuple(xf @ Vector((0.0, 0.0, height * 0.62))),
            tuple(xf @ Vector((0.0, 0.0, height))),
        ]
        radii = [(radius * 0.85, radius * 0.75), (radius, radius * 0.88), (0.008, 0.008)]
        self.add_loft(pts, radii, zone, sides=sides, smooth=False)

    def add_grid_sheet(
        self,
        eval_fn,
        nu: int,
        nv: int,
        zone: str,
        thickness: float = 0.03,
        smooth: bool = True,
    ) -> None:
        """Create a closed double-sided thick draped sheet (tarp, cape, wing, blade)."""
        front_grid = []
        for iv in range(nv + 1):
            row = []
            v = iv / nv
            for iu in range(nu + 1):
                u = iu / nu
                row.append(self.bm.verts.new(Vector(eval_fn(u, v))))
            front_grid.append(row)

        faces_front = []
        for iv in range(nv):
            for iu in range(nu):
                f = self.bm.faces.new((
                    front_grid[iv][iu],
                    front_grid[iv][iu + 1],
                    front_grid[iv + 1][iu + 1],
                    front_grid[iv + 1][iu],
                ))
                f.smooth = smooth
                faces_front.append(f)

        self.bm.normal_update()
        # compute vertex normals for clean thickness extrusion
        v_norm = {}
        for row in front_grid:
            for v in row:
                ns = [f.normal for f in v.link_faces if f in faces_front]
                avg = sum(ns, Vector((0, 0, 0)))
                v_norm[v] = avg.normalized() if avg.length > 1e-6 else Vector((0, -1, 0))

        back_grid = []
        for iv in range(nv + 1):
            row = []
            for iu in range(nu + 1):
                vf = front_grid[iv][iu]
                row.append(self.bm.verts.new(vf.co - v_norm[vf] * thickness))
            back_grid.append(row)

        all_faces = list(faces_front)
        for iv in range(nv):
            for iu in range(nu):
                f = self.bm.faces.new((
                    back_grid[iv][iu],
                    back_grid[iv + 1][iu],
                    back_grid[iv + 1][iu + 1],
                    back_grid[iv][iu + 1],
                ))
                f.smooth = smooth
                all_faces.append(f)

        # Stitch perimeter rim
        for iu in range(nu):
            all_faces.append(self.bm.faces.new((front_grid[0][iu + 1], front_grid[0][iu], back_grid[0][iu], back_grid[0][iu + 1])))
            all_faces.append(self.bm.faces.new((front_grid[nv][iu], front_grid[nv][iu + 1], back_grid[nv][iu + 1], back_grid[nv][iu])))
        for iv in range(nv):
            all_faces.append(self.bm.faces.new((front_grid[iv][0], front_grid[iv + 1][0], back_grid[iv + 1][0], back_grid[iv][0])))
            all_faces.append(self.bm.faces.new((front_grid[iv + 1][nu], front_grid[iv][nu], back_grid[iv][nu], back_grid[iv + 1][nu])))

        self.bm.normal_update()
        bmesh.ops.recalc_face_normals(self.bm, faces=all_faces)
        u0, v0, u1, v1 = _uv_rect(zone)
        du, dv = u1 - u0, v1 - v0
        uv_map = {}
        for iv in range(nv + 1):
            for iu in range(nu + 1):
                uv_val = (u0 + (iu / nu) * du, v0 + (iv / nv) * dv)
                uv_map[front_grid[iv][iu]] = uv_val
                uv_map[back_grid[iv][iu]] = uv_val
        for f in all_faces:
            for loop in f.loops:
                loop[self.uv].uv = uv_map[loop.vert]

    def add_blade(
        self,
        spine_pts: Sequence[Tuple[float, float, float]],
        widths: Sequence[float],
        thicknesses: Sequence[float],
        zone: str,
        curve_dir: Tuple[float, float, float] = (1.0, 0.0, 0.0),
    ) -> None:
        """Diamond cross-section sculpted weapon blade / wing-fin."""
        cd = Vector(curve_dir).normalized()
        pts = [Vector(p) for p in spine_pts]
        rings = []
        for i, p in enumerate(pts):
            t = (pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized()
            side = cd - t * cd.dot(t)
            if side.length < 1e-4:
                side = t.cross(Vector((0, 0, 1)))
            side.normalize()
            perp = t.cross(side).normalized()
            w = widths[i]
            th = thicknesses[i]
            rings.append([
                self.bm.verts.new(p + side * w),
                self.bm.verts.new(p + perp * th),
                self.bm.verts.new(p - side * w),
                self.bm.verts.new(p - perp * th),
            ])
        faces = []
        for i in range(len(rings) - 1):
            r0, r1 = rings[i], rings[i + 1]
            for s in range(4):
                sn = (s + 1) % 4
                f = self.bm.faces.new((r0[s], r0[sn], r1[sn], r1[s]))
                f.smooth = False
                faces.append(f)
        cb = self.bm.verts.new(pts[0])
        ct = self.bm.verts.new(pts[-1])
        for s in range(4):
            sn = (s + 1) % 4
            faces.append(self.bm.faces.new((cb, rings[0][sn], rings[0][s])))
            faces.append(self.bm.faces.new((ct, rings[-1][s], rings[-1][sn])))
        self.bm.normal_update()
        bmesh.ops.recalc_face_normals(self.bm, faces=faces)
        _assign_box_uv_to_bm(self.bm, self.uv, faces, zone)

    def add_sphere(
        self,
        center: Tuple[float, float, float],
        radii: Tuple[float, float, float],
        zone: str,
        segs: int = 12,
        rings: int = 8,
        smooth: bool = True,
    ) -> None:
        xf = Matrix.Translation(center) @ Matrix.Diagonal((*radii, 1.0))
        ret = bmesh.ops.create_uvsphere(self.bm, u_segments=segs, v_segments=rings, radius=1.0, matrix=xf)
        self._finish_part(ret["verts"], zone, smooth=smooth)

    def finalize(self, mat: bpy.types.Material, target_height: Optional[float] = None) -> bpy.types.Object:
        # Remove loose verts / edges and triangulate for 0 n-gons
        loose_verts = [v for v in self.bm.verts if not v.link_edges]
        if loose_verts:
            bmesh.ops.delete(self.bm, geom=loose_verts, context="VERTS")
        loose_edges = [e for e in self.bm.edges if not e.link_faces]
        if loose_edges:
            bmesh.ops.delete(self.bm, geom=loose_edges, context="EDGES")
        bmesh.ops.triangulate(self.bm, faces=list(self.bm.faces), quad_method="BEAUTY", ngon_method="BEAUTY")
        bmesh.ops.recalc_face_normals(self.bm, faces=list(self.bm.faces))

        # Ground z_min = 0.0 and center X/Y roughly around origin; scale to target_height
        coords = [v.co for v in self.bm.verts]
        min_z = min(c.z for c in coords)
        max_z = max(c.z for c in coords)
        cur_h = max(max_z - min_z, 1e-4)
        scale = (target_height / cur_h) if target_height is not None else 1.0
        for v in self.bm.verts:
            v.co.z = (v.co.z - min_z) * scale
            v.co.x *= scale
            v.co.y *= scale

        mesh = bpy.data.meshes.new(self.name)
        self.bm.to_mesh(mesh)
        self.bm.free()
        mesh.materials.append(mat)
        obj = bpy.data.objects.new(self.name, mesh)
        bpy.context.scene.collection.objects.link(obj)
        return obj


# ---------------------------------------------------------------------------
# 1. Khar-Dun Props (4 assets, 2k-5k tris each, volcanic / salvaged-hull PBR)
# ---------------------------------------------------------------------------

def build_korr_shelter_crias_feridos(mat: bpy.types.Material) -> bpy.types.Object:
    """
    Larger vaulted sanctuary shelter for wounded Korr hatchlings/crias.
    Matches camp_shelter_khardun terracotta tarp + gunmetal ribs + titanium patch + teal/amber crystals.
    Aspect ~ 4.7w x 3.4d x 3.2h (exact fit for KharDunFullSceneDresser KorrShelter slot).
    """
    mb = MeshBuilder("korr_shelter_crias_feridos")

    # Compacted volcanic earth mound base + stone anchor ring
    mb.add_rock((0.0, 0.0, -0.05), (2.75, 1.98, 0.24), "DARK_RECESS", seed=11, subdivisions=2)
    boulder_specs = [
        (-2.22, -1.25, 0.14, 0.42, 0.34, 0.26, 21),
        (-2.35, -0.25, 0.13, 0.38, 0.42, 0.25, 22),
        (-2.24,  0.85, 0.14, 0.40, 0.38, 0.26, 23),
        (-1.45,  1.52, 0.14, 0.46, 0.36, 0.28, 24),
        ( 0.00,  1.66, 0.15, 0.56, 0.34, 0.26, 25),
        ( 1.45,  1.52, 0.14, 0.46, 0.36, 0.28, 26),
        ( 2.24,  0.85, 0.14, 0.40, 0.38, 0.26, 27),
        ( 2.35, -0.25, 0.13, 0.38, 0.42, 0.25, 28),
        ( 2.22, -1.25, 0.14, 0.42, 0.34, 0.26, 29),
    ]
    for bx, by, bz, sx, sy, sz, sd in boulder_specs:
        mb.add_rock((bx, by, bz), (sx, sy, sz), "ACCENT_B", seed=sd, subdivisions=1)

    # 5 arched timber/bone structural ribs spanning left-to-right across the depth
    rib_ys = [-1.25, -0.62, 0.0, 0.62, 1.25]
    for idx, ry in enumerate(rib_ys):
        is_end = idx in (0, 4)
        span_x = 2.08 if is_end else 2.22
        peak_z = 2.86 if not is_end else 2.74
        pts = []
        rads = []
        for s in range(9):
            t = s / 8.0
            ang = math.pi * (1.0 - t)
            x = math.cos(ang) * span_x
            z = 0.08 + math.sin(ang) ** 0.78 * peak_z
            pts.append((x, ry, z))
            r = 0.085 if is_end else 0.072
            rads.append((r, r * 1.15))
        mb.add_loft(pts, rads, "HORN_CLAW", sides=7, smooth=True)
        # Gunmetal bolted base shoes & brass apex collar
        mb.add_box((-span_x + 0.05, ry, 0.22), (0.20, 0.22, 0.34), "SECONDARY", bevel=0.02)
        mb.add_box(( span_x - 0.05, ry, 0.22), (0.20, 0.22, 0.34), "SECONDARY", bevel=0.02)
        mb.add_box((0.0, ry, peak_z + 0.05), (0.26, 0.22, 0.20), "TRIM_GOLD", bevel=0.02)

    # Ridge beam & crossed wooden horn finials at front & back gable peaks
    mb.add_loft([(0.0, -1.52, 2.82), (0.0, 1.48, 2.82)], [(0.08, 0.08), (0.08, 0.08)], "SECONDARY", sides=6)
    for sx_sign in (-1.0, 1.0):
        mb.add_loft(
            [(sx_sign * -0.10, -1.30, 2.52), (sx_sign * 0.42, -1.38, 3.20)],
            [(0.06, 0.06), (0.032, 0.032)], "HORN_CLAW", sides=6
        )

    # Draped main terracotta woven canopy sweeping across ribs (open front entrance -Y)
    def canopy_eval(u: float, v: float) -> Tuple[float, float, float]:
        # u: arch left->right (-1..1), v: front->back (-1.34..1.42)
        y = -1.34 + v * 2.76
        ang = math.pi * (1.0 - u)
        sag = -0.09 * math.sin(v * 4.0 * math.pi) ** 2
        flare = 1.0 + 0.04 * (1.0 - math.sin(ang))
        x = math.cos(ang) * 2.24 * flare
        z = 0.20 + (math.sin(ang) ** 0.78) * 2.74 + sag * math.sin(ang)
        if z < 0.22:
            z = 0.22
        return (x, y, z)

    mb.add_grid_sheet(canopy_eval, nu=16, nv=10, zone="ORGANIC", thickness=0.045, smooth=True)

    # Over-layer heat-shield cloth band across the central arch
    def band_eval(u: float, v: float) -> Tuple[float, float, float]:
        y = -0.45 + v * 1.15
        ang = math.pi * (0.86 - u * 0.72)
        x = math.cos(ang) * 2.31
        z = 0.22 + (math.sin(ang) ** 0.78) * 2.82
        return (x, y, z)

    mb.add_grid_sheet(band_eval, nu=10, nv=4, zone="CLOTH_PANEL", thickness=0.04, smooth=True)

    # Salvaged ANU champagne-titanium curved hull plate patched onto the left roof slope
    def patch_eval(u: float, v: float) -> Tuple[float, float, float]:
        y = -1.05 + v * 1.72
        ang = math.pi * (0.82 - u * 0.30)
        x = math.cos(ang) * 2.36
        z = 0.25 + (math.sin(ang) ** 0.78) * 2.85
        return (x, y, z)

    mb.add_grid_sheet(patch_eval, nu=6, nv=4, zone="MAIN", thickness=0.055, smooth=False)

    # Rear draped windbreak curtain closing the back (+Y) wall
    def back_eval(u: float, v: float) -> Tuple[float, float, float]:
        x = (-1.92 + u * 3.84) * (1.0 - 0.58 * (v ** 1.6))
        z = 0.14 + v * 2.48
        y = 1.32 + 0.12 * math.sin(u * math.pi) * (1.0 - v) - 0.05 * math.sin(u * 5.0 * math.pi)
        return (x, y, z)

    mb.add_grid_sheet(back_eval, nu=8, nv=6, zone="CLOTH_PANEL", thickness=0.045, smooth=True)

    # Front rolled doorway curtains tied back on left & right entrance edges
    for side in (-1.0, 1.0):
        mb.add_loft(
            [(side * 1.72, -1.32, 0.20), (side * 1.38, -1.36, 1.25), (side * 0.88, -1.34, 2.22)],
            [(0.18, 0.10), (0.14, 0.09), (0.10, 0.08)],
            "ACCENT_A", sides=7, smooth=True,
        )
        # Tie-back rope & ground stake + guy rope
        mb.add_box((side * 2.52, -1.55, 0.16), (0.09, 0.09, 0.36), "HORN_CLAW", rot=(0.0, side * 0.25, 0.0))
        mb.add_loft([(side * 2.15, -1.25, 1.35), (side * 2.50, -1.55, 0.28)], [(0.018, 0.018), (0.018, 0.018)], "HORN_CLAW", sides=4)

    # Interior: 3 wounded-crias healing cots with folded blankets & pillows
    cot_positions = [(-1.18, 0.25, 0.12), (1.16, 0.20, -0.10), (0.0, 0.72, 0.0)]
    for cx, cy, yaw in cot_positions:
        mb.add_box((cx, cy, 0.26), (0.98, 0.62, 0.16), "HORN_CLAW", rot=(0.0, 0.0, yaw), bevel=0.02)
        mb.add_box((cx, cy, 0.39), (0.88, 0.54, 0.13), "ACCENT_A", rot=(0.0, 0.0, yaw), bevel=0.04, smooth=True)
        mb.add_box((cx - 0.28 * math.cos(yaw), cy - 0.28 * math.sin(yaw), 0.47), (0.24, 0.42, 0.10), "ORGANIC", rot=(0.0, 0.0, yaw), bevel=0.03, smooth=True)

    # Central warm healing crystal brazier (no fire!)
    mb.add_lathe([(0.34, 0.08), (0.28, 0.22), (0.22, 0.44), (0.36, 0.56), (0.29, 0.62)], "SECONDARY", segs=8, center=(0.0, -0.35, 0.0))
    for ang, h, r, tilt in [(0.0, 0.44, 0.09, 0.05), (1.9, 0.34, 0.075, 0.28), (4.1, 0.30, 0.07, 0.24)]:
        mb.add_crystal_shard((math.cos(ang) * 0.07, -0.35 + math.sin(ang) * 0.07, 0.54), h, r, "GLOW_MAIN", rot=(tilt * math.sin(ang), tilt * math.cos(ang), ang))

    # Salvaged ANU medical diagnostic crate with teal screen beside right interior post
    mb.add_box((1.58, -0.85, 0.34), (0.58, 0.44, 0.54), "MAIN", rot=(0.0, 0.0, -0.35), bevel=0.03)
    mb.add_box((1.51, -1.04, 0.44), (0.36, 0.08, 0.22), "VISOR_FACE", rot=(0.22, 0.0, -0.35))
    mb.add_box((1.58, -0.85, 0.63), (0.60, 0.46, 0.06), "TRIM_GOLD", rot=(0.0, 0.0, -0.35))

    # Twin flanking entrance amber crystal lanterns on curved iron hooks
    for side in (-1.0, 1.0):
        mb.add_loft([(side * 1.98, -1.45, 0.10), (side * 1.98, -1.52, 2.02), (side * 1.68, -1.56, 2.15)], [(0.045, 0.045), (0.04, 0.04), (0.03, 0.03)], "METAL_DARK", sides=6)
        mb.add_lathe([(0.10, 1.96), (0.14, 1.88), (0.11, 1.68), (0.06, 1.62)], "TRIM_GOLD", segs=6, center=(side * 1.68, -1.56, 0.0))
        mb.add_crystal_shard((side * 1.68, -1.56, 1.68), 0.24, 0.085, "GLOW_MAIN", sides=6)

    return mb.finalize(mat, target_height=3.20)


def _add_bolt_ring(
    mb: MeshBuilder,
    center: Tuple[float, float, float],
    rot: Tuple[float, float, float],
    radius: float,
    count: int,
    bolt_r: float = 0.028,
    zone: str = "METAL_LIGHT",
) -> None:
    xf = Matrix.Translation(center) @ Euler(rot, "XYZ").to_matrix().to_4x4()
    for i in range(count):
        ang = (i / count) * math.tau
        pos = xf @ Vector((math.cos(ang) * radius, math.sin(ang) * radius, 0.0))
        mb.add_sphere(tuple(pos), (bolt_r, bolt_r, bolt_r * 0.72), zone, segs=6, rings=4, smooth=False)


def build_wreckage_debris_01(mat: bpy.types.Material) -> bpy.types.Object:
    """
    Torn curved ANU hull bulkhead section (~2.7k tris) with riveted stiffening ribs,
    crushed thruster manifold ring, bolt studs, brass flanges, looped pipes, and teal conduit.
    """
    mb = MeshBuilder("wreckage_debris_01")

    # Layered volcanic basalt & ash bed (richer silhouette grounding)
    mb.add_rock((0.0, 0.0, -0.04), (1.38, 1.08, 0.20), "ACCENT_B", seed=101, subdivisions=2)
    for rx, ry, sx, sy, sz, sd in [
        (-1.05, -0.58, 0.34, 0.28, 0.20, 102),
        ( 0.98, -0.42, 0.38, 0.25, 0.22, 103),
        ( 0.35,  0.78, 0.44, 0.30, 0.26, 104),
        (-0.82,  0.65, 0.32, 0.32, 0.22, 105),
        (-0.32, -0.82, 0.28, 0.22, 0.16, 106),
        ( 0.78,  0.34, 0.30, 0.26, 0.18, 107),
        (-1.18,  0.08, 0.24, 0.22, 0.16, 108),
    ]:
        mb.add_rock((rx, ry, 0.06), (sx, sy, sz), "ACCENT_B", seed=sd, subdivisions=2)

    # Torn curved double-walled champagne-titanium hull arc
    def hull_eval(u: float, v: float) -> Tuple[float, float, float]:
        ang = -0.35 + u * 2.05
        tear = 0.24 * math.sin(v * 5.0 * math.pi) if u > 0.76 else 0.0
        r = 1.18 + 0.08 * math.sin(u * 2.0 * math.pi)
        x = -0.15 + math.cos(ang) * r
        y = -0.18 + math.sin(ang) * r * 0.72
        z = 0.08 + v * 1.24 * (1.0 - 0.34 * (u ** 1.8)) + tear * 0.45
        return (x, y, max(0.05, z))

    mb.add_grid_sheet(hull_eval, nu=14, nv=7, zone="MAIN", thickness=0.09, smooth=False)

    # Inner stiffening ribs, brass foot plates, rivets & buckled diagonal struts
    for i, u_pos in enumerate((0.10, 0.30, 0.50, 0.70, 0.86)):
        ang = -0.35 + u_pos * 2.05
        p0 = (-0.15 + math.cos(ang) * 1.10, -0.18 + math.sin(ang) * 0.76, 0.08)
        p1 = (-0.15 + math.cos(ang) * 0.96, -0.18 + math.sin(ang) * 0.66, 1.08 * (1.0 - 0.28 * u_pos))
        mb.add_loft([p0, p1], [(0.055, 0.08), (0.05, 0.07)], "SECONDARY", sides=6, smooth=False)
        mb.add_box((p0[0], p0[1], 0.14), (0.18, 0.18, 0.10), "TRIM_GOLD", bevel=0.015)
        if i < 4:
            ang2 = -0.35 + (u_pos + 0.18) * 2.05
            q1 = (-0.15 + math.cos(ang2) * 1.00, -0.18 + math.sin(ang2) * 0.70, 0.78 * (1.0 - 0.24 * u_pos))
            mb.add_loft([(p0[0], p0[1], 0.22), q1], [(0.028, 0.028), (0.024, 0.024)], "METAL_DARK", sides=6)

    # Crushed tilted circular thruster ring + dark exhaust cone + bolt rings
    thr_c = (-0.22, -0.05, 0.52)
    thr_r = (1.32, 0.18, -0.45)
    mb.add_lathe(
        [(0.48, 0.0), (0.52, 0.12), (0.44, 0.42), (0.36, 0.52), (0.28, 0.42), (0.32, 0.08)],
        "METAL_DARK", segs=20, center=thr_c, rot=thr_r,
    )
    mb.add_torus_arc(0.49, 0.055, "TRIM_GOLD", center=thr_c, rot=thr_r, major_segs=22, minor_segs=7)
    mb.add_torus_arc(0.37, 0.04, "METAL_LIGHT", center=(-0.10, -0.36, 0.56), rot=thr_r, major_segs=20, minor_segs=6)
    _add_bolt_ring(mb, (-0.18, -0.16, 0.53), thr_r, 0.49, 10, bolt_r=0.028, zone="METAL_LIGHT")

    # Exposed curved manifold pipes with brass clamp collars
    for z_off, zone_p in [(0.34, "FILIGREE"), (0.62, "VEIN_ARMOR"), (0.48, "METAL_LIGHT")]:
        mb.add_loft(
            [(-0.92, -0.22, z_off), (-0.52, -0.60, z_off + 0.10), (0.25, -0.58, z_off - 0.04), (0.78, -0.20, z_off + 0.14)],
            [(0.042, 0.042), (0.042, 0.042), (0.038, 0.038), (0.035, 0.035)], zone_p, sides=8, smooth=True
        )
    # Recessed teal conduit strip glowing faintly inside the torn rib bay
    mb.add_box((-0.18, 0.18, 0.48), (0.74, 0.12, 0.10), "GLOW_ALT", rot=(0.08, -0.22, -0.45), bevel=0.015)
    mb.add_box((-0.18, 0.18, 0.62), (0.80, 0.16, 0.07), "SECONDARY", rot=(0.08, -0.22, -0.45), bevel=0.015)
    mb.add_box((-0.18, 0.18, 0.34), (0.80, 0.16, 0.07), "SECONDARY", rot=(0.08, -0.22, -0.45), bevel=0.015)

    # Detached riveted hull plate leaning at right side
    mb.add_box((0.88, -0.30, 0.40), (0.68, 0.10, 0.56), "MAIN", rot=(0.35, -0.52, 0.48), bevel=0.03)
    mb.add_box((0.88, -0.32, 0.46), (0.28, 0.13, 0.09), "TRIM_GOLD", rot=(0.35, -0.52, 0.48), bevel=0.015)

    return mb.finalize(mat, target_height=1.35)


def build_wreckage_debris_02(mat: bpy.types.Material) -> bpy.types.Object:
    """
    Fractured ANU stabilizer wing-fin (~2.7k tris) sculpted with true curved airfoil hull,
    recessed cooling louver bay, bolted brass mounting fairing, severed cables & rubble bed.
    """
    mb = MeshBuilder("wreckage_debris_02")

    # Multi-layered volcanic basalt impact mound cradling the root fairing
    mb.add_rock((0.0, 0.0, -0.04), (1.32, 1.02, 0.24), "ACCENT_B", seed=201, subdivisions=2)
    for rx, ry, rz, sx, sy, sz, sd in [
        (-0.84, -0.34, 0.14, 0.46, 0.36, 0.30, 202),
        ( 0.74,  0.42, 0.12, 0.48, 0.34, 0.28, 203),
        ( 0.32, -0.64, 0.10, 0.38, 0.32, 0.24, 204),
        (-0.36,  0.66, 0.16, 0.42, 0.36, 0.32, 205),
        (-0.92,  0.32, 0.12, 0.30, 0.28, 0.22, 206),
        ( 0.88, -0.24, 0.10, 0.34, 0.26, 0.20, 207),
    ]:
        mb.add_rock((rx, ry, rz), (sx, sy, sz), "ACCENT_B", seed=sd, subdivisions=2)

    # Heavy beveled wing-root mounting collar & bolted brass flange
    root_rot = (0.14, -0.44, 0.20)
    mb.add_box((-0.18, -0.06, 0.28), (1.12, 0.62, 0.34), "SECONDARY", rot=root_rot, bevel=0.05, bevel_segs=2)
    mb.add_box((-0.18, -0.06, 0.44), (1.18, 0.68, 0.11), "TRIM_GOLD", rot=root_rot, bevel=0.025)
    _add_bolt_ring(mb, (-0.18, -0.06, 0.48), root_rot, 0.44, 8, bolt_r=0.030, zone="METAL_LIGHT")

    # Sculpted curved airfoil stabilizer wing-fin (both skins curved via loft + closed tips!)
    fin_xf = Matrix.Translation((-0.06, -0.02, 0.34)) @ Euler(root_rot, "XYZ").to_matrix().to_4x4()
    wing_pts = []
    wing_rads = []
    for i in range(8):
        t = i / 7.0
        chord = 0.72 * (1.0 - 0.56 * (t ** 1.15))
        thick = 0.17 * (1.0 - 0.52 * t)
        sweep_x = t * 0.28
        wing_pts.append(tuple(fin_xf @ Vector((sweep_x, 0.0, t * 1.62))))
        wing_rads.append((chord, thick))
    mb.add_loft(wing_pts, wing_rads, "MAIN", sides=14, smooth=True, super_exp=0.72)

    # Riveted leading-edge titanium bumper cap + trailing-edge flap frame
    lead_pts = [tuple(fin_xf @ Vector((-0.68 * (1.0 - 0.54 * (i / 6.0)) + (i / 6.0) * 0.28, 0.0, (i / 6.0) * 1.56))) for i in range(7)]
    mb.add_loft(lead_pts, [(0.085, 0.105)] * 7, "METAL_LIGHT", sides=8, smooth=True)
    # Two raised chordwise stiffening ribs wrapping both faces of the fin
    for tz in (0.38, 0.96):
        t_n = tz / 1.62
        ch = 0.74 * (1.0 - 0.56 * (t_n ** 1.15))
        th = 0.19 * (1.0 - 0.52 * t_n)
        sx = t_n * 0.28
        mb.add_box(tuple(fin_xf @ Vector((sx, 0.0, tz))), (ch * 1.92, th * 2.15, 0.075), "SECONDARY", rot=root_rot, bevel=0.018)
        mb.add_box(tuple(fin_xf @ Vector((sx, 0.0, tz + 0.055))), (ch * 1.88, th * 2.22, 0.028), "TRIM_GOLD", rot=root_rot)

    # Framed cooling louver bay recessed cleanly along front face (no floating blocks!)
    mb.add_box(tuple(fin_xf @ Vector((0.06, -0.15, 0.68))), (0.58, 0.12, 0.56), "METAL_DARK", rot=root_rot, bevel=0.02)
    for i in range(5):
        lz = 0.48 + i * 0.10
        mb.add_box(tuple(fin_xf @ Vector((0.06, -0.20, lz))), (0.48, 0.09, 0.036), "METAL_LIGHT", rot=(root_rot[0] + 0.35, root_rot[1], root_rot[2]))

    # Subtle inset amber caution strip & cyan telemetry slit embedded in frame
    mb.add_box(tuple(fin_xf @ Vector((-0.26, -0.17, 0.68))), (0.065, 0.06, 0.40), "GLOW_MAIN", rot=root_rot)
    mb.add_box(tuple(fin_xf @ Vector((0.36, -0.17, 0.68))), (0.055, 0.06, 0.40), "GLOW_ALT", rot=root_rot)

    # Broken internal structural spars & hydraulic cylinder protruding from sheared tip
    for ox, oy, oz, ex, ey, ez in [
        (-0.08,  0.02, 1.48,  0.06,  0.08, 1.94),
        ( 0.22, -0.02, 1.38,  0.48, -0.06, 1.78),
        ( 0.42,  0.04, 1.02,  0.84,  0.12, 1.24),
    ]:
        mb.add_loft([tuple(fin_xf @ Vector((ox, oy, oz))), tuple(fin_xf @ Vector((ex, ey, ez)))], [(0.036, 0.036), (0.016, 0.016)], "METAL_DARK", sides=6)

    # Draped severed conduit cables on basalt
    for pts, zn in [
        ([(-0.46, -0.22, 0.44), (-0.76, -0.58, 0.26), (-0.42, -0.86, 0.10), (0.12, -0.80, 0.09)], "FILIGREE"),
        ([(-0.14, -0.26, 0.36), (-0.28, -0.66, 0.20), (0.20, -0.78, 0.11), (0.62, -0.54, 0.10)], "METAL_DARK"),
        ([(0.24,  0.16, 0.32), (0.62,  0.54, 0.22), (0.98,  0.32, 0.12)], "SECONDARY"),
    ]:
        mb.add_loft(pts, [(0.032, 0.032)] * len(pts), zn, sides=7, smooth=True)

    return mb.finalize(mat, target_height=1.75)


def build_wreckage_debris_05(mat: bpy.types.Material) -> bpy.types.Object:
    """
    Cracked ANU reactor pod / observation canopy dome frame (~3.1k tris) resting canted
    on volcanic rubble, with arched cage ribs, bolt ring, heat-sink fins & coolant canister.
    """
    mb = MeshBuilder("wreckage_debris_05")

    # Grounded rubble pad
    mb.add_rock((0.0, 0.0, -0.04), (1.34, 1.18, 0.22), "ACCENT_B", seed=501, subdivisions=2)
    for rx, ry, sx, sy, sz, sd in [
        (-0.98, -0.48, 0.36, 0.32, 0.24, 502),
        ( 0.94, -0.52, 0.38, 0.28, 0.22, 503),
        ( 0.78,  0.76, 0.42, 0.34, 0.26, 504),
        (-0.88,  0.72, 0.35, 0.30, 0.22, 505),
        (-0.20, -0.96, 0.34, 0.24, 0.18, 506),
        ( 0.26,  0.98, 0.32, 0.28, 0.20, 507),
    ]:
        mb.add_rock((rx, ry, 0.07), (sx, sy, sz), "ACCENT_B", seed=sd, subdivisions=2)

    tilt = (0.18, -0.14, 0.25)
    xf = Matrix.Translation((0.0, 0.0, 0.24)) @ Euler(tilt, "XYZ").to_matrix().to_4x4()

    # Thick hull cradle ring + brass collar + bolt studs
    mb.add_lathe(
        [(0.96, 0.0), (1.03, 0.16), (0.95, 0.32), (0.80, 0.32), (0.76, 0.08)],
        "SECONDARY", segs=18, center=(0.0, 0.0, 0.24), rot=tilt,
    )
    mb.add_torus_arc(0.95, 0.055, "TRIM_GOLD", center=tuple(xf @ Vector((0, 0, 0.30))), rot=(math.pi / 2 + tilt[0], tilt[1], tilt[2]), major_segs=22, minor_segs=7)
    _add_bolt_ring(mb, tuple(xf @ Vector((0, 0, 0.33))), tilt, 0.94, 12, bolt_r=0.028, zone="METAL_LIGHT")

    # Exposed reactor core cylinder with heat-sink rings & glowing amber core band
    mb.add_lathe(
        [(0.36, 0.08), (0.38, 0.38), (0.30, 0.78), (0.22, 0.94)],
        "METAL_DARK", segs=16, center=(0.0, 0.0, 0.24), rot=tilt,
    )
    for hz in (0.36, 0.50, 0.64, 0.78):
        mb.add_torus_arc(0.37 - (hz - 0.36) * 0.18, 0.036, "FILIGREE", center=tuple(xf @ Vector((0, 0, hz))), rot=(math.pi / 2 + tilt[0], tilt[1], tilt[2]), major_segs=18, minor_segs=6)
    mb.add_sphere(tuple(xf @ Vector((0.0, 0.0, 0.62))), (0.28, 0.28, 0.30), "GLOW_MAIN", segs=14, rings=9)

    # 6 arched canopy cage ribs (one snapped mid-air)
    for i in range(6):
        ang = (i / 6.0) * math.tau + 0.25
        snapped = (i == 1)
        pts = []
        max_t = 0.62 if snapped else 1.0
        steps = 8
        for s in range(steps):
            t = (s / (steps - 1)) * max_t
            r = 0.90 * math.cos(t * math.pi * 0.47)
            z = 0.28 + math.sin(t * math.pi * 0.50) * 1.08
            pts.append(tuple(xf @ Vector((math.cos(ang) * r, math.sin(ang) * r, z))))
        mb.add_loft(pts, [(0.055, 0.075)] * len(pts), "METAL_LIGHT", sides=8, smooth=False)

    # Top hub cap + crown finial ring
    mb.add_lathe([(0.24, 0.0), (0.29, 0.08), (0.20, 0.16), (0.12, 0.20)], "TRIM_GOLD", segs=12, center=tuple(xf @ Vector((0, 0, 1.24))), rot=tilt)
    mb.add_torus_arc(0.56, 0.032, "SECONDARY", center=tuple(xf @ Vector((0, 0, 0.96))), rot=(math.pi / 2 + tilt[0], tilt[1], tilt[2]), major_segs=18, minor_segs=5)

    # 3 intact shattered armor canopy panels leaving open sightline to glowing core
    for idx in (2, 3, 5):
        a0 = (idx / 6.0) * math.tau + 0.28
        a1 = ((idx + 1) / 6.0) * math.tau + 0.22
        def panel_eval(u: float, v: float, a0=a0, a1=a1) -> Tuple[float, float, float]:
            ang = a0 + (a1 - a0) * u
            t = 0.06 + v * 0.72
            r = 0.92 * math.cos(t * math.pi * 0.47)
            z = 0.30 + math.sin(t * math.pi * 0.50) * 1.04
            return tuple(xf @ Vector((math.cos(ang) * r, math.sin(ang) * r, z)))
        mb.add_grid_sheet(panel_eval, nu=5, nv=5, zone="MAIN", thickness=0.05, smooth=False)

    # Ejected cyan coolant canister lodged at side with dual looped hoses
    mb.add_lathe([(0.16, 0.0), (0.19, 0.08), (0.19, 0.56), (0.14, 0.68)], "MAIN", segs=14, center=(1.04, -0.34, 0.14), rot=(1.38, 0.25, -0.70))
    mb.add_lathe([(0.15, 0.20), (0.158, 0.44)], "GLOW_ALT", segs=14, center=(1.04, -0.34, 0.14), rot=(1.38, 0.25, -0.70))
    mb.add_loft([(0.92, -0.18, 0.28), (0.76, -0.50, 0.38), (0.48, -0.46, 0.46)], [(0.028, 0.028)] * 3, "METAL_DARK", sides=6, smooth=True)
    mb.add_loft([(0.96, -0.24, 0.20), (0.72, -0.64, 0.22), (0.42, -0.62, 0.32)], [(0.024, 0.024)] * 3, "FILIGREE", sides=6, smooth=True)

    return mb.finalize(mat, target_height=1.45)


# ---------------------------------------------------------------------------
# 2. Eclipse Perpetuo Bespoke Bosses (5k-9k tris, H=3.70m / 4.40m)
# ---------------------------------------------------------------------------

def _add_armored_leg(
    mb: MeshBuilder, side: float, hip_x: float, thigh_zone: str, greave_zone: str, trim_zone: str, scale: float = 1.0
) -> None:
    s = scale
    fx = hip_x + side * 0.14 * s
    # Articulated plated sabaton planted at z=0
    mb.add_box((fx, -0.10 * s, 0.09 * s), (0.29 * s, 0.50 * s, 0.18 * s), greave_zone, rot=(0.0, 0.0, -side * 0.16), bevel=0.04 * s, bevel_segs=2, smooth=True)
    mb.add_box((fx + side * 0.02 * s, -0.35 * s, 0.075 * s), (0.22 * s, 0.22 * s, 0.12 * s), trim_zone, rot=(0.24, 0.0, -side * 0.16), bevel=0.025 * s)
    mb.add_box((fx, -0.18 * s, 0.16 * s), (0.26 * s, 0.16 * s, 0.08 * s), trim_zone, rot=(0.15, 0.0, -side * 0.16), bevel=0.015 * s)
    # Fluted greave shin + front ridge plate
    mb.add_loft(
        [(fx, -0.02 * s, 0.16 * s), (fx - side * 0.03 * s, -0.05 * s, 0.54 * s), (hip_x + side * 0.05 * s, -0.04 * s, 0.86 * s), (hip_x + side * 0.06 * s, -0.04 * s, 1.08 * s)],
        [(0.14 * s, 0.16 * s), (0.18 * s, 0.20 * s), (0.17 * s, 0.19 * s), (0.16 * s, 0.18 * s)],
        greave_zone, sides=12, smooth=True, super_exp=0.82,
    )
    mb.add_box((fx - side * 0.01 * s, -0.20 * s, 0.58 * s), (0.08 * s, 0.10 * s, 0.58 * s), trim_zone, rot=(-0.06, 0.0, -side * 0.08), bevel=0.018 * s)
    # Layered winged knee poleyn with spur
    mb.add_sphere((hip_x + side * 0.06 * s, -0.18 * s, 1.06 * s), (0.16 * s, 0.15 * s, 0.16 * s), trim_zone, segs=10, rings=7)
    mb.add_crystal_shard((hip_x + side * 0.06 * s, -0.26 * s, 1.08 * s), 0.20 * s, 0.065 * s, "METAL_LIGHT", rot=(1.05, 0.0, 0.0), sides=4)
    # Sculpted cuisse thigh with layered outer trim
    mb.add_loft(
        [(hip_x + side * 0.06 * s, -0.02 * s, 1.08 * s), (hip_x + side * 0.03 * s, 0.0, 1.44 * s), (hip_x, 0.0, 1.82 * s)],
        [(0.17 * s, 0.18 * s), (0.22 * s, 0.23 * s), (0.21 * s, 0.21 * s)],
        thigh_zone, sides=12, smooth=True, super_exp=0.84,
    )
    mb.add_box((hip_x + side * 0.16 * s, -0.06 * s, 1.42 * s), (0.09 * s, 0.22 * s, 0.44 * s), trim_zone, rot=(0.04, -side * 0.12, 0.0), bevel=0.018 * s)


def _add_fanned_pauldron(
    mb: MeshBuilder, side: float, center: Tuple[float, float, float], main_zone: str, trim_zone: str, spike_zone: str, scale: float = 1.0
) -> None:
    cx, cy, cz = center
    s = scale
    # Inner dome cap
    mb.add_sphere((cx, cy, cz), (0.30 * s, 0.30 * s, 0.27 * s), main_zone, segs=12, rings=8)
    # 3 overlapping fanned gothic lames curving down over upper arm
    for i in range(3):
        dz = 0.12 * s - i * 0.16 * s
        dx = side * (0.08 + i * 0.075) * s
        tilt = side * (0.32 + i * 0.18)
        w = (0.34 + i * 0.05) * s
        d = (0.48 - i * 0.04) * s
        mb.add_box((cx + dx, cy, cz + dz), (w, d, 0.12 * s), main_zone, rot=(0.0, tilt, 0.0), bevel=0.025 * s)
        mb.add_box((cx + dx + side * 0.03 * s, cy, cz + dz - 0.055 * s), (w * 1.04, d * 1.04, 0.04 * s), trim_zone, rot=(0.0, tilt, 0.0), bevel=0.01 * s)
    # Swept upward shoulder crest blades
    mb.add_crystal_shard((cx + side * 0.14 * s, cy - 0.02 * s, cz + 0.18 * s), 0.44 * s, 0.09 * s, spike_zone, rot=(0.0, side * 0.42, 0.0), sides=5)
    mb.add_crystal_shard((cx + side * 0.10 * s, cy + 0.16 * s, cz + 0.12 * s), 0.34 * s, 0.075 * s, trim_zone, rot=(-0.38, side * 0.56, 0.0), sides=4)


def _add_sculpted_helm(
    mb: MeshBuilder,
    center: Tuple[float, float, float],
    yaw: float,
    helm_zone: str,
    trim_zone: str,
    eye_zone: str,
    horn_zone: str,
    solar_crown: bool = False,
    scale: float = 1.0,
) -> None:
    s = scale
    xf = Matrix.Translation(center) @ Euler((0.0, 0.0, yaw), "XYZ").to_matrix().to_4x4()
    # Flared gorget collar & sculpted skull dome
    mb.add_lathe([(0.23 * s, -0.06 * s), (0.19 * s, 0.04 * s), (0.16 * s, 0.12 * s)], trim_zone, segs=12, center=center, rot=(0.0, 0.0, yaw))
    skull_pts = [
        tuple(xf @ Vector((0.0, 0.00 * s, 0.06 * s))),
        tuple(xf @ Vector((0.0, -0.04 * s, 0.24 * s))),
        tuple(xf @ Vector((0.0, -0.01 * s, 0.42 * s))),
        tuple(xf @ Vector((0.0, 0.04 * s, 0.56 * s))),
    ]
    mb.add_loft(skull_pts, [(0.16 * s, 0.19 * s), (0.21 * s, 0.24 * s), (0.18 * s, 0.22 * s), (0.09 * s, 0.13 * s)], helm_zone, sides=12, smooth=True, super_exp=0.80)
    # Pointed knight/beak visor prow + chinplate + brow hood (eliminates boxy silhouette!)
    mb.add_crystal_shard(tuple(xf @ Vector((0.0, -0.18 * s, 0.18 * s))), 0.20 * s, 0.11 * s, helm_zone, rot=(1.42, 0.0, yaw), sides=4)
    mb.add_box(tuple(xf @ Vector((0.0, -0.22 * s, 0.34 * s))), (0.34 * s, 0.16 * s, 0.075 * s), trim_zone, rot=(0.24, 0.0, yaw), bevel=0.018 * s)
    # Central forehead crest keel
    mb.add_box(tuple(xf @ Vector((0.0, -0.15 * s, 0.46 * s))), (0.065 * s, 0.28 * s, 0.24 * s), trim_zone, rot=(0.28, 0.0, yaw), bevel=0.016 * s)
    # Two crisp recessed glowing eye-slits (dark socket + angled narrow emissive eyes)
    for es in (-1.0, 1.0):
        mb.add_box(tuple(xf @ Vector((es * 0.095 * s, -0.23 * s, 0.285 * s))), (0.105 * s, 0.06 * s, 0.042 * s), "DARK_RECESS", rot=(0.12, es * 0.22, yaw))
        mb.add_box(tuple(xf @ Vector((es * 0.095 * s, -0.248 * s, 0.285 * s))), (0.088 * s, 0.03 * s, 0.026 * s), eye_zone, rot=(0.12, es * 0.22, yaw))
    # Cheek guard plates flanking visor
    for cs in (-1.0, 1.0):
        mb.add_box(tuple(xf @ Vector((cs * 0.165 * s, -0.14 * s, 0.18 * s))), (0.075 * s, 0.20 * s, 0.24 * s), trim_zone, rot=(0.10, -cs * 0.18, yaw + cs * 0.24), bevel=0.015 * s)
    # Crown: either radiant sun-rays (Solar aspect) or swept ribbed demon horns (Umbral/Warden)
    if solar_crown:
        for i in range(7):
            ang = -1.05 + (i / 6.0) * 2.10
            h = (0.46 - abs(i - 3) * 0.065) * s
            p = xf @ Vector((math.sin(ang) * 0.16 * s, -0.02 * s, 0.44 * s + math.cos(ang) * 0.06 * s))
            mb.add_crystal_shard(tuple(p), h, 0.042 * s, trim_zone, rot=(-0.12, ang * 0.78, yaw), sides=4)
    else:
        for hs in (-1.0, 1.0):
            pts = [
                tuple(xf @ Vector((hs * 0.14 * s, 0.00 * s, 0.42 * s))),
                tuple(xf @ Vector((hs * 0.34 * s, -0.05 * s, 0.60 * s))),
                tuple(xf @ Vector((hs * 0.44 * s, 0.04 * s, 0.88 * s))),
                tuple(xf @ Vector((hs * 0.28 * s, 0.12 * s, 1.12 * s))),
            ]
            mb.add_loft(pts, [(0.070 * s, 0.065 * s), (0.055 * s, 0.052 * s), (0.036 * s, 0.034 * s), (0.012 * s, 0.012 * s)], horn_zone, sides=8, smooth=True)


def _add_heater_shield(
    mb: MeshBuilder, center: Tuple[float, float, float], rot: Tuple[float, float, float], main_zone: str, trim_zone: str, core_zone: str
) -> None:
    xf = Matrix.Translation(center) @ Euler(rot, "XYZ").to_matrix().to_4x4()
    def shield_eval(u: float, v: float) -> Tuple[float, float, float]:
        # v=0 top wide shoulder, v=1 tapered gothic point
        width = 0.54 * (1.0 - 0.88 * (v ** 1.85))
        x = (u * 2.0 - 1.0) * width
        z = 0.96 - v * 1.92
        bow = -0.14 * (1.0 - (u * 2.0 - 1.0) ** 2) * (1.0 - 0.45 * v)
        return tuple(xf @ Vector((x, bow, z)))
    mb.add_grid_sheet(shield_eval, nu=8, nv=10, zone=main_zone, thickness=0.075, smooth=False)
    # Sculpted gold perimeter bevel trim along left & right shield rails + top bar
    for side in (-1.0, 1.0):
        pts = [tuple(xf @ Vector((side * 0.54 * (1.0 - 0.88 * ((i / 6.0) ** 1.85)), -0.02, 0.96 - (i / 6.0) * 1.92))) for i in range(7)]
        mb.add_loft(pts, [(0.048, 0.062)] * 7, trim_zone, sides=6, smooth=False)
    mb.add_box(tuple(xf @ Vector((0.0, -0.13, 0.96))), (1.10, 0.12, 0.11), trim_zone, rot=rot, bevel=0.02)
    # Raised cathedral cross rib + glowing eclipse boss medallion
    mb.add_box(tuple(xf @ Vector((0.0, -0.18, 0.12))), (0.14, 0.09, 1.48), trim_zone, rot=rot, bevel=0.02)
    mb.add_box(tuple(xf @ Vector((0.0, -0.18, 0.30))), (0.76, 0.09, 0.14), trim_zone, rot=rot, bevel=0.02)
    mb.add_torus_arc(0.24, 0.042, trim_zone, center=tuple(xf @ Vector((0.0, -0.20, 0.30))), rot=rot, major_segs=18, minor_segs=6)
    mb.add_sphere(tuple(xf @ Vector((0.0, -0.20, 0.30))), (0.15, 0.09, 0.15), core_zone, segs=10, rings=7)


def build_boss_eclipse_shadow_warden(mat: bpy.types.Material) -> bpy.types.Object:
    """
    Soberano Menor das Sombras (Mini-Boss, H=3.70m, ~6.6k-7.6k tris).
    Gothic obsidian-crimson armored warden with sculpted horned greathelm, fanned 3-lame pauldrons,
    crescent eclipse halo, flowing split cape, curved heater shield & crescent halberd.
    """
    mb = MeshBuilder("boss_eclipse_shadow_warden")

    _add_armored_leg(mb, -1.0, -0.32, "SECONDARY", "MAIN", "TRIM_GOLD", scale=0.95)
    _add_armored_leg(mb,  1.0,  0.32, "SECONDARY", "MAIN", "TRIM_GOLD", scale=0.95)

    # Armored pelvis, ornate waist belt & layered fauld tassets
    mb.add_box((0.0, 0.0, 1.72), (0.78, 0.46, 0.28), "SECONDARY", bevel=0.05, smooth=True)
    mb.add_box((0.0, 0.0, 1.84), (0.88, 0.52, 0.12), "TRIM_GOLD", bevel=0.03)
    mb.add_box((0.0, -0.27, 1.84), (0.28, 0.14, 0.22), "FILIGREE", rot=(0.0, 0.0, math.pi / 4.0), bevel=0.025)
    for side in (-1.0, 1.0):
        for tier in range(2):
            mb.add_box((side * (0.44 + tier * 0.04), -0.04, 1.54 - tier * 0.30), (0.28, 0.46 - tier * 0.04, 0.32), "MAIN", rot=(0.06, -side * (0.20 + tier * 0.06), 0.0), bevel=0.03)
            mb.add_box((side * (0.47 + tier * 0.04), -0.04, 1.38 - tier * 0.30), (0.30, 0.48 - tier * 0.04, 0.06), "TRIM_GOLD", rot=(0.06, -side * (0.20 + tier * 0.06), 0.0))

    # Front tattered crimson-indigo tabard with gold trim seam
    def tabard_eval(u: float, v: float) -> Tuple[float, float, float]:
        x = (-0.23 + u * 0.46) * (1.0 - 0.18 * v)
        z = 1.76 - v * 1.18
        y = -0.28 - v * 0.09 + 0.045 * math.sin(u * 2.0 * math.pi) * v
        return (x, y, z)
    mb.add_grid_sheet(tabard_eval, nu=6, nv=8, zone="CLOTH_PANEL", thickness=0.032, smooth=True)

    # Rear sweeping cathedral cape
    def cape_eval(u: float, v: float) -> Tuple[float, float, float]:
        x = (-0.66 + u * 1.32) * (1.0 + 0.44 * v)
        z = 2.66 - v * 2.38
        fold = 0.10 * math.sin(u * 6.0 * math.pi) * (0.20 + 0.80 * v)
        y = 0.30 + v * 0.68 + fold
        if v > 0.86:
            z += 0.16 * abs(math.sin(u * 3.0 * math.pi))
        return (x, y, max(0.18, z))
    mb.add_grid_sheet(cape_eval, nu=14, nv=10, zone="CLOTH_PANEL", thickness=0.04, smooth=True)

    # Tapered cathedral cuirass + sculpted chevron rib bands + glowing eclipse sternum core
    mb.add_loft(
        [(0.0, 0.0, 1.80), (0.0, -0.02, 2.26), (0.0, 0.0, 2.68)],
        [(0.38, 0.26), (0.58, 0.36), (0.50, 0.30)],
        "MAIN", sides=16, smooth=True, super_exp=0.76,
    )
    for rz, rw in [(2.04, 0.62), (2.26, 0.78), (2.48, 0.84)]:
        mb.add_box((0.0, -0.34, rz), (rw, 0.10, 0.075), "TRIM_GOLD", rot=(0.12, 0.0, 0.0), bevel=0.018)
    mb.add_box((0.0, -0.36, 2.34), (0.48, 0.14, 0.48), "TRIM_GOLD", rot=(0.08, 0.0, math.pi / 4.0), bevel=0.03)
    mb.add_sphere((0.0, -0.40, 2.34), (0.14, 0.09, 0.14), "GLOW_MAIN", segs=12, rings=8)
    mb.add_torus_arc(0.20, 0.032, "DARK_RECESS", center=(0.0, -0.39, 2.34), major_segs=18, minor_segs=6)

    # Fanned 3-lame gothic pauldrons
    _add_fanned_pauldron(mb, -1.0, (-0.72, 0.0, 2.58), "MAIN", "TRIM_GOLD", "HORN_CLAW", scale=1.0)
    _add_fanned_pauldron(mb,  1.0, ( 0.72, 0.0, 2.58), "MAIN", "TRIM_GOLD", "HORN_CLAW", scale=1.0)

    # Sculpted pointed horned greathelm
    _add_sculpted_helm(mb, (0.0, -0.02, 2.76), 0.0, "VISOR_FACE", "TRIM_GOLD", "GLOW_MAIN", "HORN_CLAW", solar_crown=False, scale=1.02)

    # Suspended crescent eclipse halo behind helm with radial spikes
    mb.add_torus_arc(0.70, 0.048, "TRIM_GOLD", center=(0.0, 0.34, 3.16), major_segs=28, minor_segs=7)
    mb.add_torus_arc(0.61, 0.024, "GLOW_MAIN", center=(0.0, 0.36, 3.16), arc_start=0.2, arc_end=math.pi * 1.8, major_segs=22, minor_segs=6)
    for i in range(11):
        ang = -0.42 + (i / 10.0) * (math.pi + 0.84)
        bx = math.cos(ang) * 0.70
        bz = 3.16 + math.sin(ang) * 0.70
        mb.add_crystal_shard((bx, 0.34, bz), 0.28 if i % 2 == 0 else 0.17, 0.042, "TRIM_GOLD", rot=(0.0, math.pi * 0.5 - ang, 0.0), sides=4)

    # Right arm (-X) with elbow couter & spiked gauntlet wielding monumental Eclipse Halberd
    mb.add_loft([(-0.74, 0.0, 2.50), (-1.00, -0.14, 2.12), (-0.96, -0.44, 1.82)], [(0.15, 0.15), (0.13, 0.13), (0.11, 0.11)], "SECONDARY", sides=10)
    mb.add_sphere((-1.00, -0.14, 2.12), (0.15, 0.15, 0.13), "TRIM_GOLD", segs=8, rings=6)
    mb.add_sphere((-0.96, -0.46, 1.80), (0.13, 0.13, 0.13), "METAL_DARK", segs=8, rings=6)
    s_bot = Vector((-0.80, -0.26, 0.06))
    s_top = Vector((-1.20, -0.68, 3.74))
    mb.add_loft([tuple(s_bot), tuple(s_top)], [(0.042, 0.042), (0.036, 0.036)], "METAL_DARK", sides=10)
    for k in (0.35, 0.65, 0.86):
        kp = s_bot.lerp(s_top, k)
        mb.add_box(tuple(kp), (0.12, 0.12, 0.10), "TRIM_GOLD", rot=(0.12, -0.12, 0.0), bevel=0.015)
    mb.add_blade(
        spine_pts=[(-1.14, -0.63, 3.04), (-1.48, -0.68, 3.34), (-1.62, -0.72, 3.72), (-1.28, -0.70, 4.00)],
        widths=[0.20, 0.34, 0.28, 0.06], thicknesses=[0.045, 0.05, 0.038, 0.016],
        zone="METAL_LIGHT", curve_dir=(-0.92, -0.28, 0.18),
    )
    mb.add_blade(
        spine_pts=[(-1.20, -0.68, 3.55), (-1.24, -0.72, 4.24)],
        widths=[0.12, 0.012], thicknesses=[0.042, 0.01],
        zone="METAL_LIGHT", curve_dir=(1.0, 0.0, 0.0),
    )

    # Left arm (+X) wielding curved pointed Cathedral Heater Shield
    mb.add_loft([(0.74, 0.0, 2.50), (1.00, -0.10, 2.08), (0.88, -0.44, 1.72)], [(0.15, 0.15), (0.13, 0.13), (0.11, 0.11)], "SECONDARY", sides=10)
    mb.add_sphere((1.00, -0.10, 2.08), (0.15, 0.15, 0.13), "TRIM_GOLD", segs=8, rings=6)
    mb.add_sphere((0.88, -0.46, 1.70), (0.13, 0.13, 0.13), "METAL_DARK", segs=8, rings=6)
    _add_heater_shield(mb, (0.98, -0.58, 1.68), (0.06, 0.06, -0.40), "MAIN", "TRIM_GOLD", "GLOW_MAIN")

    return mb.finalize(mat, target_height=3.70)


def build_boss_eclipse_bicephalous_vanguard(mat: bpy.types.Material) -> bpy.types.Object:
    """
    Vanguarda Bicefala do Eclipse (Final Boss Lv. 88, H=4.40m, ~7.6k-8.6k tris).
    Monumental TWO-HEADED colossus fusing Solar Gold (-X) and Umbral Obsidian/Crimson (+X),
    both sculpted heads spread cleanly clear of the twin astrolabe halo, 5+5 feathered
    wing-blades, Solar Greatblade and Umbral Crescent War-Glaive.
    """
    mb = MeshBuilder("boss_eclipse_bicephalous_vanguard")

    _add_armored_leg(mb, -1.0, -0.40, "ACCENT_A", "ACCENT_B", "TRIM_GOLD", scale=1.08)
    _add_armored_leg(mb,  1.0,  0.40, "SECONDARY", "MAIN", "FILIGREE", scale=1.08)

    # Massive pelvis & dual-aspect layered tassets
    mb.add_box((0.0, 0.0, 1.98), (0.98, 0.56, 0.34), "SECONDARY", bevel=0.06, smooth=True)
    mb.add_box((0.0, 0.0, 2.14), (1.10, 0.62, 0.14), "TRIM_GOLD", bevel=0.03)
    for tier in range(2):
        mb.add_box((-0.56 - tier * 0.05, -0.04, 1.78 - tier * 0.34), (0.34, 0.52 - tier * 0.04, 0.36), "ACCENT_B", rot=(0.06, 0.22 + tier * 0.06, 0.0), bevel=0.035)
        mb.add_box(( 0.56 + tier * 0.05, -0.04, 1.78 - tier * 0.34), (0.34, 0.52 - tier * 0.04, 0.36), "MAIN", rot=(0.06, -(0.22 + tier * 0.06), 0.0), bevel=0.035)

    # Split dual-aspect front seal banners
    mb.add_grid_sheet(lambda u, v: (-0.34 + u * 0.28, -0.34 - v * 0.08, 2.04 - v * 1.32), nu=5, nv=7, zone="ACCENT_B", thickness=0.032, smooth=True)
    mb.add_grid_sheet(lambda u, v: ( 0.06 + u * 0.28, -0.34 - v * 0.08, 2.04 - v * 1.32), nu=5, nv=7, zone="CLOTH_PANEL", thickness=0.032, smooth=True)

    # Grand sweeping dual-split rear cape
    mb.add_grid_sheet(lambda u, v: ((-0.80 + u * 0.78) * (1.0 + 0.40 * v), 0.38 + v * 0.84 + 0.09 * math.sin(u * 4.0 * math.pi) * v, max(0.16, 3.06 - v * 2.74)), nu=9, nv=10, zone="ACCENT_A", thickness=0.04, smooth=True)
    mb.add_grid_sheet(lambda u, v: (( 0.02 + u * 0.78) * (1.0 + 0.40 * v), 0.38 + v * 0.84 + 0.09 * math.sin(u * 4.0 * math.pi) * v, max(0.16, 3.06 - v * 2.74)), nu=9, nv=10, zone="CLOTH_PANEL", thickness=0.04, smooth=True)

    # Broad double-shoulder cathedral thorax uniting both necks
    mb.add_loft(
        [(0.0, 0.0, 2.08), (0.0, -0.02, 2.66), (0.0, 0.0, 3.18)],
        [(0.48, 0.31), (0.80, 0.43), (0.76, 0.35)],
        "MAIN", sides=18, smooth=True, super_exp=0.72,
    )
    # Solar-gold left breastplate & fluted dark right ribs
    mb.add_box((-0.38, -0.30, 2.74), (0.56, 0.24, 0.74), "ACCENT_B", rot=(0.08, 0.0, 0.14), bevel=0.05)
    for rz in (2.42, 2.66, 2.90):
        mb.add_box((0.36, -0.36, rz), (0.48, 0.12, 0.075), "FILIGREE", rot=(0.08, 0.0, -0.14), bevel=0.018)
    # Suspended central Eclipse Core (black void sphere ringed by half gold / half crimson corona)
    mb.add_sphere((0.0, -0.46, 2.70), (0.20, 0.15, 0.20), "DARK_RECESS", segs=12, rings=8)
    mb.add_torus_arc(0.27, 0.042, "GLOW_ALT", center=(0.0, -0.46, 2.70), arc_start=math.pi * 0.45, arc_end=math.pi * 1.55, major_segs=16, minor_segs=6)
    mb.add_torus_arc(0.27, 0.042, "GLOW_MAIN", center=(0.0, -0.46, 2.70), arc_start=-math.pi * 0.55, arc_end=math.pi * 0.55, major_segs=16, minor_segs=6)

    # TWO BOLD, UNMISTAKABLE HEADS spread cleanly outward & elevated clear of chest/shoulders!
    mb.add_loft([(-0.32, -0.02, 3.12), (-0.46, -0.08, 3.48)], [(0.16, 0.16), (0.14, 0.15)], "ACCENT_B", sides=10)
    _add_sculpted_helm(mb, (-0.48, -0.10, 3.48), 0.16, "ACCENT_A", "TRIM_GOLD", "GLOW_ALT", "TRIM_GOLD", solar_crown=True, scale=1.08)

    mb.add_loft([(0.32, -0.02, 3.12), (0.46, -0.08, 3.48)], [(0.16, 0.16), (0.14, 0.15)], "SECONDARY", sides=10)
    _add_sculpted_helm(mb, (0.48, -0.10, 3.48), -0.16, "VISOR_FACE", "FILIGREE", "GLOW_MAIN", "HORN_CLAW", solar_crown=False, scale=1.08)

    # Grand interlocking twin astrolabe eclipse halo pushed cleanly back behind both heads
    mb.add_torus_arc(1.26, 0.056, "TRIM_GOLD", center=(0.0, 0.56, 3.48), major_segs=32, minor_segs=7)
    mb.add_torus_arc(1.04, 0.036, "GLOW_ALT", center=(-0.10, 0.60, 3.48), rot=(0.0, 0.22, 0.0), arc_start=math.pi * 0.45, arc_end=math.pi * 1.55, major_segs=20, minor_segs=6)
    mb.add_torus_arc(1.04, 0.036, "GLOW_MAIN", center=(0.10, 0.60, 3.48), rot=(0.0, -0.22, 0.0), arc_start=-math.pi * 0.55, arc_end=math.pi * 0.55, major_segs=20, minor_segs=6)
    for i in range(12):
        ang = (i / 12.0) * math.tau
        mb.add_crystal_shard((math.cos(ang) * 1.26, 0.56, 3.48 + math.sin(ang) * 1.26), 0.20, 0.035, "TRIM_GOLD", rot=(0.0, math.pi * 0.5 - ang, 0.0), sides=4)

    # Fanned 3-lame dual-aspect pauldrons + 5+5 tapered Wing-Blades
    _add_fanned_pauldron(mb, -1.0, (-0.98, 0.0, 3.04), "ACCENT_B", "TRIM_GOLD", "ACCENT_A", scale=1.10)
    _add_fanned_pauldron(mb,  1.0, ( 0.98, 0.0, 3.04), "MAIN", "FILIGREE", "HORN_CLAW", scale=1.10)
    for w in range(5):
        ang = 0.14 + w * 0.24
        ln = 2.04 - w * 0.20
        mb.add_blade(
            [(-0.78, 0.40, 3.10 - w * 0.14), (-0.78 - math.cos(ang) * ln * 0.55, 0.68, 3.10 + math.sin(ang) * ln * 0.55), (-0.78 - math.cos(ang) * ln, 0.86, 3.10 + math.sin(ang) * ln)],
            [0.12, 0.21, 0.025], [0.036, 0.04, 0.014], "TRIM_GOLD" if w % 2 == 0 else "ACCENT_A", curve_dir=(0.0, 0.4, 1.0),
        )
        mb.add_blade(
            [(0.78, 0.40, 3.10 - w * 0.14), (0.78 + math.cos(ang) * ln * 0.55, 0.68, 3.10 + math.sin(ang) * ln * 0.55), (0.78 + math.cos(ang) * ln, 0.86, 3.10 + math.sin(ang) * ln)],
            [0.12, 0.21, 0.025], [0.036, 0.04, 0.014], "METAL_LIGHT" if w % 2 == 0 else "MAIN", curve_dir=(0.0, 0.4, 1.0),
        )

    # Left arm (-X) wielding Solar Greatblade angled clear of left head
    mb.add_loft([(-1.02, 0.0, 2.94), (-1.40, -0.14, 2.46), (-1.36, -0.52, 2.10)], [(0.17, 0.17), (0.14, 0.14), (0.12, 0.12)], "ACCENT_A", sides=10)
    mb.add_sphere((-1.40, -0.14, 2.46), (0.16, 0.16, 0.14), "TRIM_GOLD", segs=8, rings=6)
    mb.add_sphere((-1.36, -0.54, 2.08), (0.14, 0.14, 0.14), "TRIM_GOLD", segs=8, rings=6)
    mb.add_loft([(-1.26, -0.34, 1.72), (-1.46, -0.74, 2.48)], [(0.055, 0.055), (0.055, 0.055)], "TRIM_GOLD", sides=8)
    mb.add_box((-1.44, -0.72, 2.44), (0.72, 0.15, 0.15), "TRIM_GOLD", rot=(0.45, -0.26, 0.12), bevel=0.03)
    mb.add_blade(
        spine_pts=[(-1.44, -0.72, 2.46), (-1.78, -1.04, 3.44), (-2.00, -1.26, 4.38)],
        widths=[0.22, 0.20, 0.025], thicknesses=[0.058, 0.05, 0.014],
        zone="ACCENT_B", curve_dir=(0.94, -0.32, 0.0),
    )

    # Right arm (+X) wielding Umbral Crescent War-Glaive angled wide clear of right head
    mb.add_loft([(1.02, 0.0, 2.94), (1.40, -0.14, 2.46), (1.36, -0.52, 2.10)], [(0.17, 0.17), (0.14, 0.14), (0.12, 0.12)], "SECONDARY", sides=10)
    mb.add_sphere((1.40, -0.14, 2.46), (0.16, 0.16, 0.14), "FILIGREE", segs=8, rings=6)
    mb.add_sphere((1.36, -0.54, 2.08), (0.14, 0.14, 0.14), "METAL_DARK", segs=8, rings=6)
    mb.add_loft([(1.18, -0.28, 0.14), (1.60, -0.74, 3.92)], [(0.05, 0.05), (0.044, 0.044)], "METAL_DARK", sides=10)
    mb.add_box((1.56, -0.70, 3.48), (0.16, 0.16, 0.24), "FILIGREE", rot=(0.1, 0.1, 0.0), bevel=0.02)
    mb.add_blade(
        spine_pts=[(1.56, -0.70, 3.24), (2.02, -0.82, 3.70), (2.12, -0.88, 4.24), (1.68, -0.80, 4.56)],
        widths=[0.20, 0.34, 0.26, 0.05], thicknesses=[0.048, 0.052, 0.038, 0.016],
        zone="METAL_LIGHT", curve_dir=(0.95, -0.25, 0.15),
    )

    return mb.finalize(mat, target_height=4.40)


# ---------------------------------------------------------------------------
# 3. Eclipse Perpetuo Rigged Monster Variants (preserving rigs & 6 actions!)
# ---------------------------------------------------------------------------

RIGGED_VARIANT_SPECS = [
    {
        "id": "monster_abyssal_paladin",
        "src": "Monsters/monster_abyssal_paladin.fbx",
        "dst": "EclipsePerpetuo/Monsters/monster_abyssal_paladin.fbx",
        "palette": "paladin",
        "target_tris": 13500,
        "seed": 701,
    },
    {
        "id": "monster_eclipse_hollow_knight",
        "src": "Monsters/monster_eclipse_hollow_knight.fbx",
        "dst": "EclipsePerpetuo/Monsters/monster_eclipse_hollow_knight.fbx",
        "palette": "hollow",
        "target_tris": 14000,
        "seed": 702,
    },
    {
        "id": "monster_obsidian_hound",
        "src": "Monsters/monster_obsidian_hound.fbx",
        "dst": "EclipsePerpetuo/Monsters/monster_obsidian_hound.fbx",
        "palette": "hound",
        "target_tris": 11500,
        "seed": 703,
    },
    {
        "id": "monster_shadow_inquisitor",
        "src": "Monsters/monster_shadow_inquisitor.fbx",
        "dst": "EclipsePerpetuo/Monsters/monster_shadow_inquisitor.fbx",
        "palette": "inquisitor",
        "target_tris": 11500,
        "seed": 704,
    },
]


def _classify_polygon_zone(variant: str, mat_name: str, obj_name: str, center_n: Vector, rel_p: Vector) -> str:
    mn = mat_name.lower()
    on = obj_name.lower()
    if variant == "paladin":
        if on == "eyes_glow" or ("eye" in on and "flesh" not in on):
            return "GLOW_MAIN"
        if "eyeflesh" in on:
            return "ORGANIC"
        if "skull" in on:
            return "ACCENT_A"
        if "teeth" in on:
            return "HORN_CLAW"
        if "crown" in on or "horn" in on:
            return "TRIM_GOLD" if rel_p.z < 0.86 else "HORN_CLAW"
        if on == "paladin":
            return "TRIM_GOLD" if rel_p.z > 0.65 else "ACCENT_A"
        # Paladin_flesh / Paladin_flesh.001 is the entire armored body & wings!
        if abs(rel_p.x) > 0.45 and rel_p.z > 0.64:
            return "METAL_LIGHT"
        if rel_p.z > 0.50 and center_n.z > 0.30:
            return "MAIN"
        if rel_p.z < 0.32:
            return "SECONDARY"
        if abs(rel_p.x) < 0.24 and rel_p.z > 0.52 and rel_p.z < 0.72 and center_n.y < -0.25:
            return "FILIGREE"
        return "VEIN_ARMOR" if (center_n.y < -0.35 and rel_p.z > 0.38 and rel_p.z < 0.64) else "MAIN"
    if variant == "hollow":
        if "shell" in mn:
            return "ACCENT_A"
        if "sword" in mn:
            return "METAL_LIGHT"
        if "ring" in mn:
            return "TRIM_GOLD"
        if "cape" in mn or "neck" in mn:
            return "CLOTH_PANEL"
        if "guard" in mn or "armor" in mn:
            return "SECONDARY" if "guard" in mn else "MAIN"
        if "black" in mn:
            return "DARK_RECESS"
        return "VEIN_ARMOR"
    if variant == "hound":
        if "diente" in mn or "teeth" in mn:
            return "HORN_CLAW"
        if "cinto" in mn or "belt" in mn:
            return "TRIM_GOLD"
        if "pelo" in mn or "fur" in mn:
            return "CLOTH_PANEL"
        if "default obj" in mn:
            return "SECONDARY" if ".001" in mn else "MAIN"
        if "material" in mn:
            return "GLOW_MAIN" if rel_p.z > 0.70 and rel_p.y < -0.28 and abs(rel_p.x) < 0.22 else "FILIGREE"
        return "VEIN_ARMOR" if (rel_p.z < 0.36 and abs(rel_p.x) < 0.42) else "MAIN"
    # inquisitor: 1 material -> iridescent violet-obsidian carapace with tiny eye pockets ONLY
    if 0.56 < rel_p.z < 0.74 and rel_p.y < -0.58 and 0.05 < abs(rel_p.x) < 0.28:
        return "GLOW_MAIN"
    if rel_p.z < 0.38 and rel_p.y < -0.36 and abs(rel_p.x) < 0.20:
        return "HORN_CLAW"
    if rel_p.z > 0.54 and abs(rel_p.x) < 0.36:
        return "MAIN"
    if abs(rel_p.x) > 0.34:
        return "SECONDARY" if center_n.z > -0.10 else "METAL_DARK"
    return "FILIGREE" if rel_p.z > 0.44 else "MAIN"


def build_rigged_eclipse_variant(spec: dict, tmp_dir: pathlib.Path) -> Tuple[pathlib.Path, List[dict]]:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    src_path = MODELS_DIR / spec["src"]
    bpy.ops.import_scene.fbx(filepath=str(src_path))

    armatures = [o for o in bpy.data.objects if o.type == "ARMATURE"]
    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    assert len(armatures) == 1, f"{spec['id']}: expected 1 armature, got {len(armatures)}"
    arm = armatures[0]

    # Clean orphan/stale image references imported from base FBX
    for img in list(bpy.data.images):
        bpy.data.images.remove(img)

    # Compute overall rest bounds for spatial zone classification
    all_mn = Vector((1e9, 1e9, 1e9))
    all_mx = Vector((-1e9, -1e9, -1e9))
    for o in meshes:
        for c in o.bound_box:
            wc = o.matrix_world @ Vector(c)
            all_mn.x = min(all_mn.x, wc.x); all_mn.y = min(all_mn.y, wc.y); all_mn.z = min(all_mn.z, wc.z)
            all_mx.x = max(all_mx.x, wc.x); all_mx.y = max(all_mx.y, wc.y); all_mx.z = max(all_mx.z, wc.z)
    span = Vector((max(all_mx.x - all_mn.x, 1e-4), max(all_mx.y - all_mn.y, 1e-4), max(all_mx.z - all_mn.z, 1e-4)))

    # Build packed 512x512 EclipsePerpetuo PBR atlas material
    mat = create_packed_pbr_material(spec["id"], build_eclipse_palette(spec["palette"]), spec["seed"], tmp_dir)

    # Total tris across all meshes so we decimate proportionally while keeping every mesh healthy
    tri_counts = {o.name: sum(max(1, len(p.vertices) - 2) for p in o.data.polygons) for o in meshes}
    total_tris = sum(tri_counts.values())
    target_tris = spec["target_tris"]

    # Decimate high-poly meshes first (preserving bone weights & material_index), then single bmesh pass
    for o in meshes:
        old_mats = [m.name if m else "" for m in o.data.materials]
        mesh = o.data
        for uv_name in [u.name for u in list(mesh.uv_layers) if u.name != "UVMap"]:
            mesh.uv_layers.remove(mesh.uv_layers[uv_name])
        if "UVMap" not in mesh.uv_layers:
            mesh.uv_layers.new(name="UVMap")

        if total_tris > target_tris and tri_counts[o.name] > 180:
            bpy.ops.object.select_all(action="DESELECT")
            o.select_set(True)
            bpy.context.view_layer.objects.active = o
            ratio = max(0.048, min(1.0, float(target_tris) / float(total_tris)))
            if tri_counts[o.name] * ratio < 120:
                ratio = min(1.0, 120.0 / tri_counts[o.name])
            dec = o.modifiers.new("Decimate_Eclipse", "DECIMATE")
            dec.decimate_type = "COLLAPSE"
            dec.ratio = ratio
            dec.use_collapse_triangulate = True
            bpy.ops.object.modifier_move_to_index(modifier=dec.name, index=0)
            bpy.ops.object.modifier_apply(modifier=dec.name)

        bm = bmesh.new()
        bm.from_mesh(o.data)
        bmesh.ops.triangulate(bm, faces=list(bm.faces), quad_method="BEAUTY", ngon_method="BEAUTY")
        # Remove zero-area faces, loose edges, and loose verts AFTER triangulation
        degen = [f for f in bm.faces if f.calc_area() < 1e-10]
        if degen:
            bmesh.ops.delete(bm, geom=degen, context="FACES")
        loose_e = [e for e in bm.edges if not e.link_faces]
        if loose_e:
            bmesh.ops.delete(bm, geom=loose_e, context="EDGES")
        loose_v = [v for v in bm.verts if not v.link_edges]
        if loose_v:
            bmesh.ops.delete(bm, geom=loose_v, context="VERTS")
        uv_layer = bm.loops.layers.uv.get("UVMap") or bm.loops.layers.uv.new("UVMap")
        bm.normal_update()

        by_zone: Dict[str, List[bmesh.types.BMFace]] = {}
        for f in bm.faces:
            m_name = old_mats[f.material_index] if f.material_index < len(old_mats) else ""
            wc = o.matrix_world @ f.calc_center_median()
            rel = Vector(((wc.x - (all_mn.x + all_mx.x) * 0.5) / (span.x * 0.5),
                          (wc.y - (all_mn.y + all_mx.y) * 0.5) / (span.y * 0.5),
                          (wc.z - all_mn.z) / span.z))
            zone = _classify_polygon_zone(spec["palette"], m_name, o.name, f.normal, rel)
            by_zone.setdefault(zone, []).append(f)
            f.material_index = 0
        for zname, flist in by_zone.items():
            _assign_box_uv_to_bm(bm, uv_layer, flist, zname, scale=0.80)
        bm.to_mesh(o.data)
        bm.free()

        if "UVMap" in o.data.uv_layers:
            o.data.uv_layers["UVMap"].active = True
            o.data.uv_layers["UVMap"].active_render = True
        o.data.materials.clear()
        o.data.materials.append(mat)

    # Clean up action names & record clip metadata for Unity Legacy .fbx.meta
    clips: List[dict] = []
    # Deduplicate/normalize action names like "Armature|Armature|Idle" -> "Idle"
    for act in list(bpy.data.actions):
        short = act.name.split("|")[-1].strip()
        if short not in ("Idle", "Walk", "Attack", "Skill", "Hit", "Death"):
            continue
        act.name = short
        fr0, fr1 = int(round(act.frame_range[0])), int(round(act.frame_range[1]))
        # Unity 0-based frames matching base monster metas
        last_f = max(1, fr1 - fr0)
        is_loop = short in ("Idle", "Walk")
        wrap = 2 if is_loop else (8 if short == "Death" else 1)
        clips.append({
            "clip_name": short,
            "first_frame": 0,
            "last_frame": last_f,
            "loop_time": 1 if is_loop else 0,
            "wrap_mode": wrap,
        })
    order = {"Idle": 0, "Walk": 1, "Attack": 2, "Skill": 3, "Hit": 4, "Death": 5}
    clips.sort(key=lambda c: order.get(c["clip_name"], 99))

    # Strip unused materials
    for m in list(bpy.data.materials):
        if m != mat and m.users == 0:
            bpy.data.materials.remove(m)

    # Export Binary FBX v7400 preserving rig & all 6 actions
    dst_path = MODELS_DIR / spec["dst"]
    dst_path.parent.mkdir(parents=True, exist_ok=True)
    bpy.ops.object.select_all(action="DESELECT")
    arm.select_set(True)
    for o in meshes:
        o.select_set(True)
    bpy.context.view_layer.objects.active = arm

    bpy.ops.export_scene.fbx(
        filepath=str(dst_path),
        use_selection=True,
        object_types={"ARMATURE", "MESH"},
        use_mesh_modifiers=False,
        add_leaf_bones=False,
        bake_anim=True,
        bake_anim_use_all_actions=True,
        bake_anim_use_nla_strips=False,
        bake_anim_force_startend_keying=False,
        bake_anim_step=1.0,
        bake_anim_simplify_factor=1.0,
        axis_forward="-Z",
        axis_up="Y",
        path_mode="COPY",
        embed_textures=True,
    )
    return dst_path, clips


def export_static_fbx(obj: bpy.types.Object, dst_path: pathlib.Path) -> None:
    dst_path.parent.mkdir(parents=True, exist_ok=True)
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.export_scene.fbx(
        filepath=str(dst_path),
        use_selection=True,
        object_types={"MESH"},
        use_mesh_modifiers=True,
        bake_anim=False,
        axis_forward="-Z",
        axis_up="Y",
        path_mode="COPY",
        embed_textures=True,
    )


# ---------------------------------------------------------------------------
# GUID & Meta Writers (unique 32-hex GUIDs across ALL Game/Assets/**/*.meta)
# ---------------------------------------------------------------------------

def collect_existing_guids(exclude_paths: Optional[set] = None) -> set:
    exclude = exclude_paths or set()
    guids = set()
    pat = re.compile(r"^guid:\s*([0-9a-f]{32})\s*$", re.MULTILINE)
    for meta in ASSETS_DIR.rglob("*.meta"):
        if meta.resolve() in exclude:
            continue
        try:
            txt = meta.read_text(encoding="utf-8", errors="ignore")
        except OSError:
            continue
        m = pat.search(txt)
        if m:
            guids.add(m.group(1))
    return guids


def make_unique_guid(seed_key: str, used: set) -> str:
    attempt = 0
    while True:
        h = hashlib.sha256(f"planetdiscover:t2:{seed_key}:{attempt}".encode("utf-8")).hexdigest()[:32]
        if h not in used:
            used.add(h)
            return h
        attempt += 1


def write_folder_meta_if_missing(folder: pathlib.Path, used_guids: set) -> Optional[str]:
    meta_path = folder.with_name(folder.name + ".meta")
    if meta_path.exists():
        m = re.search(r"^guid:\s*([0-9a-f]{32})\s*$", meta_path.read_text(encoding="utf-8"), re.MULTILINE)
        return m.group(1) if m else None
    rel = str(folder.relative_to(ASSETS_DIR)).replace("\\", "/")
    guid = make_unique_guid("folder:" + rel, used_guids)
    meta_path.write_text(FOLDER_META_TEMPLATE.format(guid=guid), encoding="utf-8", newline="\n")
    return guid


def _clip_internal_id(take_name: str, clip_name: str) -> int:
    # Deterministic signed 64-bit Unity internalID
    h = hashlib.sha1(f"{take_name}:{clip_name}".encode("utf-8")).digest()
    val = int.from_bytes(h[:8], "little", signed=True)
    return val if val != 0 else 1


def write_fbx_meta(fbx_path: pathlib.Path, used_guids: set, clips: Optional[List[dict]] = None) -> str:
    meta_path = fbx_path.with_name(fbx_path.name + ".meta")
    rel = str(fbx_path.relative_to(ASSETS_DIR)).replace("\\", "/")
    if meta_path.exists():
        m = re.search(r"^guid:\s*([0-9a-f]{32})\s*$", meta_path.read_text(encoding="utf-8"), re.MULTILINE)
        guid = m.group(1) if m else make_unique_guid(rel, used_guids)
    else:
        guid = make_unique_guid(rel, used_guids)

    if clips:
        blocks = []
        for c in clips:
            blocks.append(
                CLIP_ANIM_TEMPLATE.format(
                    clip_name=c["clip_name"],
                    take_name=c["take_name"],
                    internal_id=_clip_internal_id(c["take_name"], c["clip_name"]),
                    first_frame=c["first_frame"],
                    last_frame=c["last_frame"],
                    wrap_mode=c["wrap_mode"],
                    loop_time=c["loop_time"],
                )
            )
        clip_section = "    clipAnimations:\n" + "".join(blocks)
        import_anim = 1
        anim_type = 1
    else:
        clip_section = "    clipAnimations: []\n"
        import_anim = 0
        anim_type = 0

    content = FBX_META_TEMPLATE.format(
        guid=guid,
        clip_section=clip_section,
        import_anim=import_anim,
        anim_type=anim_type,
    )
    meta_path.write_text(content, encoding="utf-8", newline="\n")
    return guid


# ---------------------------------------------------------------------------
# Post-Export Verification & Contact Sheet Renderer (re-imports actual FBXs!)
# ---------------------------------------------------------------------------

def check_fbx_binary_v7400(path: pathlib.Path) -> Tuple[bool, int]:
    data = path.read_bytes()
    magic = data[:20] == b"Kaydara FBX Binary  "
    ver = struct.unpack_from("<I", data, 23)[0] if len(data) >= 27 else 0
    return (magic and ver == 7400), ver


def audit_and_render_sheet(
    asset_entries: List[dict], qa_sheet_path: pathlib.Path, tmp_dir: pathlib.Path
) -> List[dict]:
    results = []
    tile_w, tile_h = 320, 260
    cols = 2  # Front 3/4 + Rear/Side 3/4 per asset? Arrange as 5 rows x 4 cols (2 assets/row!)
    n = len(asset_entries)
    grid_rows = (n + 1) // 2
    sheet = Image.new("RGB", (tile_w * 4, tile_h * grid_rows + 40), (11, 13, 18))
    draw = ImageDraw.Draw(sheet)
    draw.text((16, 12), "Planet Discover - T2 Khar-Dun (4) & Eclipse Perpetuo (6) FBX QA Contact Sheet  [Front 3/4 | Rear/Side 3/4]", fill=(238, 206, 146))

    for idx, entry in enumerate(asset_entries):
        fbx_path: pathlib.Path = entry["path"]
        ok_bin, ver = check_fbx_binary_v7400(fbx_path)
        size_b = fbx_path.stat().st_size

        bpy.ops.wm.read_factory_settings(use_empty=True)
        bpy.ops.import_scene.fbx(filepath=str(fbx_path))
        meshes = [o for o in bpy.data.objects if o.type == "MESH"]
        arms = [o for o in bpy.data.objects if o.type == "ARMATURE"]
        verts = sum(len(o.data.vertices) for o in meshes)
        tris = sum(sum(max(1, len(p.vertices) - 2) for p in o.data.polygons) for o in meshes)
        ngons = sum(sum(1 for p in o.data.polygons if len(p.vertices) > 4) for o in meshes)
        loose = 0
        for o in meshes:
            bm = bmesh.new()
            bm.from_mesh(o.data)
            loose += sum(1 for v in bm.verts if not v.link_edges)
            bm.free()
        bones = sum(len(a.data.bones) for a in arms)
        acts = [a.name for a in bpy.data.actions]
        packed_imgs = [(im.name, tuple(im.size), bool(im.packed_file)) for im in bpy.data.images]

        mn = Vector((1e9, 1e9, 1e9))
        mx = Vector((-1e9, -1e9, -1e9))
        for o in meshes:
            for c in o.bound_box:
                wc = o.matrix_world @ Vector(c)
                mn.x = min(mn.x, wc.x); mn.y = min(mn.y, wc.y); mn.z = min(mn.z, wc.z)
                mx.x = max(mx.x, wc.x); mx.y = max(mx.y, wc.y); mx.z = max(mx.z, wc.z)
        center = (mn + mx) * 0.5
        size = mx - mn
        rad = max(size.x, size.y, size.z) * 0.58
        dist = max(rad * 2.75, 1.5)

        # Dark studio Cycles AgX setup with reflective slate ground disc
        sc = bpy.context.scene
        sc.render.engine = "CYCLES"
        sc.cycles.device = "CPU"
        sc.cycles.samples = 16
        sc.cycles.use_denoising = False
        sc.view_settings.view_transform = "AgX" if "AgX" in [i.identifier for i in sc.view_settings.bl_rna.properties["view_transform"].enum_items] else "Filmic"
        sc.render.resolution_x = tile_w
        sc.render.resolution_y = tile_h
        sc.world = bpy.data.worlds.new("QA_World")
        sc.world.use_nodes = True
        bg = sc.world.node_tree.nodes["Background"]
        bg.inputs[0].default_value = (0.028, 0.032, 0.048, 1.0)
        bg.inputs[1].default_value = 0.85

        # Subtle studio floor plane
        bpy.ops.mesh.primitive_plane_add(size=max(rad * 10.0, 8.0), location=(center.x, center.y, mn.z - 0.005))
        floor = bpy.context.active_object
        fmat = bpy.data.materials.new("QA_Floor")
        fmat.use_nodes = True
        fbsdf = fmat.node_tree.nodes["Principled BSDF"]
        fbsdf.inputs["Base Color"].default_value = (0.055, 0.06, 0.075, 1.0)
        fbsdf.inputs["Roughness"].default_value = 0.42
        fbsdf.inputs["Metallic"].default_value = 0.18
        floor.data.materials.append(fmat)

        # 3-point studio lighting
        for nm, offset, energy, col in [
            ("Key",  Vector((dist * 0.9, -dist * 1.1, dist * 1.05)), dist * dist * 16.0, (1.00, 0.92, 0.82)),
            ("Fill", Vector((-dist * 1.2, -dist * 0.7, dist * 0.65)), dist * dist * 6.5, (0.64, 0.76, 1.00)),
            ("Rim",  Vector((-dist * 0.8, dist * 1.25, dist * 0.95)), dist * dist * 11.0, (0.96, 0.56, 0.46) if "Eclipse" in str(fbx_path) else (0.55, 0.88, 0.96)),
        ]:
            ld = bpy.data.lights.new(nm, "POINT")
            ld.energy = energy
            ld.color = col
            ld.shadow_soft_size = dist * 0.16
            lo = bpy.data.objects.new(nm, ld)
            lo.location = center + offset
            sc.collection.objects.link(lo)

        cam_d = bpy.data.cameras.new("Cam")
        cam_d.lens = 42.0
        cam = bpy.data.objects.new("Cam", cam_d)
        sc.collection.objects.link(cam)
        sc.camera = cam

        row = idx // 2
        col_pair = (idx % 2) * 2
        for v_i, off in enumerate([
            Vector((dist * 0.62, -dist * 0.92, dist * 0.34)),
            Vector((-dist * 0.86, dist * 0.66, dist * 0.32)),
        ]):
            cam.location = center + off
            cam.rotation_euler = (center - cam.location).to_track_quat("-Z", "Y").to_euler()
            out_png = tmp_dir / f"qa_{idx}_{v_i}.png"
            sc.render.filepath = str(out_png)
            bpy.ops.render.render(write_still=True)
            im = Image.open(out_png).convert("RGB")
            px = (col_pair + v_i) * tile_w
            py = 40 + row * tile_h
            sheet.paste(im, (px, py))

        label_x = col_pair * tile_w + 8
        label_y = 40 + row * tile_h + 6
        tag = f"{fbx_path.stem}  |  {size_b/1024:.0f} KB  |  {tris} tris  |  {bones} bones  |  {len(acts)} acts"
        draw.rectangle([label_x - 3, label_y - 2, label_x + tile_w * 2 - 14, label_y + 16], fill=(10, 12, 18))
        draw.text((label_x, label_y), tag, fill=(242, 224, 178))

        results.append({
            "rel_path": str(fbx_path.relative_to(RESOURCES_DIR)).replace("\\", "/"),
            "size_bytes": size_b,
            "fbx_v7400": ok_bin,
            "fbx_ver": ver,
            "verts": verts,
            "tris": tris,
            "ngons": ngons,
            "loose_verts": loose,
            "bones": bones,
            "actions": acts,
            "packed_images": packed_imgs,
            "bbox_size": (round(size.x, 3), round(size.y, 3), round(size.z, 3)),
            "z_min": round(mn.z, 4),
            "guid": entry["guid"],
        })

    qa_sheet_path.parent.mkdir(parents=True, exist_ok=True)
    sheet.save(qa_sheet_path, format="PNG")
    return results


# ---------------------------------------------------------------------------
# Main Orchestrator
# ---------------------------------------------------------------------------

def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("--qa-sheet", type=pathlib.Path, default=QA_SHEET_DEFAULT)
    argv = sys.argv[sys.argv.index("--") + 1 :] if "--" in sys.argv else []
    args = parser.parse_args(argv)

    # Ensure output directories & folder .metas exist with unique 32-hex GUIDs
    target_paths = {
        (MODELS_DIR / "KharDun" / "korr_shelter_crias_feridos.fbx.meta").resolve(),
        (MODELS_DIR / "KharDun" / "wreckage_debris_01.fbx.meta").resolve(),
        (MODELS_DIR / "KharDun" / "wreckage_debris_02.fbx.meta").resolve(),
        (MODELS_DIR / "KharDun" / "wreckage_debris_05.fbx.meta").resolve(),
        (MODELS_DIR / "EclipsePerpetuo" / "Bosses" / "boss_eclipse_shadow_warden.fbx.meta").resolve(),
        (MODELS_DIR / "EclipsePerpetuo" / "Bosses" / "boss_eclipse_bicephalous_vanguard.fbx.meta").resolve(),
    }
    for s in RIGGED_VARIANT_SPECS:
        target_paths.add((MODELS_DIR / s["dst"]).with_name(pathlib.Path(s["dst"]).name + ".meta").resolve())

    used_guids = collect_existing_guids(exclude_paths=target_paths)

    for folder in [
        MODELS_DIR / "EclipsePerpetuo",
        MODELS_DIR / "EclipsePerpetuo" / "Bosses",
        MODELS_DIR / "EclipsePerpetuo" / "Monsters",
    ]:
        folder.mkdir(parents=True, exist_ok=True)
        write_folder_meta_if_missing(folder, used_guids)

    entries: List[dict] = []
    with tempfile.TemporaryDirectory(prefix="kd_eclipse_fbx_") as td:
        tmp_dir = pathlib.Path(td)

        # 1. Build 4 Khar-Dun static props
        kd_builders = [
            ("korr_shelter_crias_feridos", build_korr_shelter_crias_feridos, 301),
            ("wreckage_debris_01",         build_wreckage_debris_01,         302),
            ("wreckage_debris_02",         build_wreckage_debris_02,         303),
            ("wreckage_debris_05",         build_wreckage_debris_05,         304),
        ]
        for name, fn, seed in kd_builders:
            bpy.ops.wm.read_factory_settings(use_empty=True)
            mat = create_packed_pbr_material(name, build_khardun_palette(seed), seed, tmp_dir)
            obj = fn(mat)
            dst = MODELS_DIR / "KharDun" / f"{name}.fbx"
            export_static_fbx(obj, dst)
            guid = write_fbx_meta(dst, used_guids, clips=None)
            entries.append({"path": dst, "guid": guid})

        # 2. Build 2 Eclipse Perpetuo bespoke bosses
        boss_builders = [
            ("boss_eclipse_shadow_warden",        build_boss_eclipse_shadow_warden,        "warden",      601),
            ("boss_eclipse_bicephalous_vanguard", build_boss_eclipse_bicephalous_vanguard, "bicephalous", 602),
        ]
        for name, fn, pal_var, seed in boss_builders:
            bpy.ops.wm.read_factory_settings(use_empty=True)
            mat = create_packed_pbr_material(name, build_eclipse_palette(pal_var), seed, tmp_dir)
            obj = fn(mat)
            dst = MODELS_DIR / "EclipsePerpetuo" / "Bosses" / f"{name}.fbx"
            export_static_fbx(obj, dst)
            guid = write_fbx_meta(dst, used_guids, clips=None)
            entries.append({"path": dst, "guid": guid})

        # 3. Build 4 Eclipse Perpetuo rigged monster variants (preserving rigs & 6 actions)
        for spec in RIGGED_VARIANT_SPECS:
            dst, clips = build_rigged_eclipse_variant(spec, tmp_dir)
            # Re-import briefly to read exact exported takeNames so Unity clipAnimations bind cleanly
            bpy.ops.wm.read_factory_settings(use_empty=True)
            bpy.ops.import_scene.fbx(filepath=str(dst))
            real_acts = {a.name.split("|")[-1].strip(): a.name for a in bpy.data.actions}
            for c in clips:
                c["take_name"] = real_acts.get(c["clip_name"], c["clip_name"])
            guid = write_fbx_meta(dst, used_guids, clips=clips)
            entries.append({"path": dst, "guid": guid})

        # 4. Re-import audit + Cycles AgX contact sheet
        results = audit_and_render_sheet(entries, args.qa_sheet, tmp_dir)

    total_bytes = sum(r["size_bytes"] for r in results)
    print("\n=== T2 KHAR-DUN & ECLIPSE PERPETUO FBX AUDIT ===")
    for r in results:
        print(
            f"  {r['rel_path']} | {r['size_bytes']/1024:.1f} KB | "
            f"v7400={r['fbx_v7400']}({r['fbx_ver']}) | "
            f"verts={r['verts']} tris={r['tris']} ngons={r['ngons']} loose={r['loose_verts']} | "
            f"bones={r['bones']} acts={len(r['actions'])} | "
            f"imgs={len(r['packed_images'])} packed={all(p[2] for p in r['packed_images'])} | "
            f"size={r['bbox_size']} z_min={r['z_min']} | guid={r['guid']}"
        )
    print(f"TOTAL SIZE: {total_bytes} B ({total_bytes / (1024*1024):.2f} MiB)  [budget <= 14.00 MiB]")
    print(f"QA SHEET: {args.qa_sheet}")
    assert total_bytes <= MAX_TOTAL_BYTES, f"Total size exceeded 14 MiB: {total_bytes}"
    for r in results:
        assert r["fbx_v7400"], f"Not Binary FBX v7400: {r['rel_path']}"
        assert r["loose_verts"] == 0, f"Loose verts found in {r['rel_path']}: {r['loose_verts']}"
        assert r["ngons"] == 0, f"N-gons found in {r['rel_path']}: {r['ngons']}"
        assert len(r["packed_images"]) == 5 and all(p[2] and p[1] == (512, 512) for p in r["packed_images"]), (
            f"Bad packed textures in {r['rel_path']}: {r['packed_images']}"
        )


if __name__ == "__main__":
    main()
