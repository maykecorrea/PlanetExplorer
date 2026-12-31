#!/usr/bin/env python3
"""
build_bestiary_missing_a.py
Procedural AAA Blender 4.0.2 generator for the first 8 missing Bestiary species FBXs
under Game/Assets/Resources/Models/Monsters/, faithfully modeled after their
official concept turnarounds (Game/Assets/Resources/Textures/UI/Bestiary/Concepts/*_3d_ref.jpg)
and 2D portraits:

  1. slime_sprout.fbx           (Terra Nova, H=1.25m)
  2. tide_weaver.fbx            (Vael-Mora, H=2.05m)
  3. vaelmora_glass_hydra.fbx   (Vael-Mora Boss, H=2.95m)
  4. nozero_prism_architect.fbx (No-Zero Boss, H=2.65m)
  5. magma_stalker.fbx          (Pyros IV, H=1.48m)
  6. pyros_ember_seraph.fbx     (Pyros IV, H=2.35m)
  7. mirage_oracle_sphinx.fbx   (Kharak Duna Boss, H=2.25m)
  8. rift_corsair_raider.fbx    (Fenda dos Destrocos, H=1.98m)

Technical contract:
  - Binary FBX v7400, 1 joined static mesh (obj.name = species_id), 0 armatures
  - Lean 5k-9k tris (~0.5-1.0 MB each), 0 loose verts
  - 1 material (`model`, Principled BSDF) with 5 packed/embedded 512x512 PBR atlas PNGs:
      _albedo (sRGB), _metallic (Non-Color), _roughness (Non-Color),
      _normal (Non-Color -> Normal Map), _emissive (sRGB -> Emission Color)
  - Grounded z_min = 0.0, facing Blender -Y / Unity +Z, scale (1, 1, 1)
  - Restrained emissives under AgX
  - .fbx.meta: animationType=0, bakeAxisConversion=0, globalScale=1,
    materialLocation=1, isReadable=0, pure LF, unique 32-hex GUIDs across Game/Assets/**/*.meta
  - Re-imports all exported FBXs for automated audit + 8x2 dark-studio Cycles AgX contact sheet
    (Front 3/4 + Side Profile)
  - Cleans all temporary directories in finally block
"""

from __future__ import annotations

import argparse
import hashlib
import math
import pathlib
import random
import re
import shutil
import struct
import sys
import tempfile
from typing import Callable, Dict, List, Optional, Sequence, Tuple

import bmesh
import bpy
import numpy as np
from mathutils import Euler, Matrix, Vector
from PIL import Image, ImageDraw, ImageFilter

# ---------------------------------------------------------------------------
# Paths & Constants
# ---------------------------------------------------------------------------

SCRIPT_DIR = pathlib.Path(__file__).resolve().parent
REPO_ROOT = SCRIPT_DIR.parent.parent
ASSETS_DIR = REPO_ROOT / "Game" / "Assets"
RESOURCES_DIR = ASSETS_DIR / "Resources"

QA_SHEET_DEFAULT = pathlib.Path(
    "/home/antigravity/.gemini/jetski/brain/v1/default/"
    "jetski_remote_agents_3p_devbox/983b108c-e908-451b-a069-fa2ba65ec636/"
    "t1_bestiary_a_qa.png"
)

ATLAS_RES = 512
TILE_GRID = 4
TILE_PX = ATLAS_RES // TILE_GRID  # 128
TILE_UV = 1.0 / TILE_GRID         # 0.25
TILE_PAD = 0.016                  # ~8px guard band inside each 128px tile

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

SPECIES_SPECS = [
    ("slime_sprout",           "Models/Monsters/slime_sprout.fbx",           1.25, "Terra Nova · Lotus Sprout"),
    ("tide_weaver",            "Models/Monsters/tide_weaver.fbx",            2.05, "Vael-Mora · Nautilus Guardian"),
    ("vaelmora_glass_hydra",   "Models/Monsters/vaelmora_glass_hydra.fbx",   2.95, "Vael-Mora Boss · Opal Glass Hydra"),
    ("nozero_prism_architect", "Models/Monsters/nozero_prism_architect.fbx", 2.65, "No-Zero Boss · Marble Prism Sentinel"),
    ("magma_stalker",          "Models/Monsters/magma_stalker.fbx",          1.48, "Pyros IV · Basalt Magma Beast"),
    ("pyros_ember_seraph",     "Models/Monsters/pyros_ember_seraph.fbx",     2.35, "Pyros IV · Six-Blade Seraph"),
    ("mirage_oracle_sphinx",   "Models/Monsters/mirage_oracle_sphinx.fbx",   2.25, "Kharak Duna Boss · Winged Oracle Sphinx"),
    ("rift_corsair_raider",    "Models/Monsters/rift_corsair_raider.fbx",    1.98, "Fenda dos Destrocos · Void Diver Corsair"),
]

# Byte-exact template matching void_drone.fbx.meta (animationType: 0, bakeAxisConversion: 0,
# globalScale: 1, materialLocation: 1, isReadable: 0, pure LF)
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
    clipAnimations: []
    isReadable: 0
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
  importAnimation: 0
  humanDescription:
    serializedVersion: 3
    human: []
    skeleton: []
    armTwist: 0.5
    foreArmTwist: 0.5
    upperLegTwist: 0.5
    lowerLegTwist: 0.5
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
  animationType: 0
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
    y0, y1 = yi % freq, (yi + 1) % freq
    x0, x1 = xi % freq, (xi + 1) % freq
    top = grid[np.ix_(y0, x0)] * (1.0 - sx[None, :]) + grid[np.ix_(y0, x1)] * sx[None, :]
    bot = grid[np.ix_(y1, x0)] * (1.0 - sx[None, :]) + grid[np.ix_(y1, x1)] * sx[None, :]
    return top * (1.0 - sy[:, None]) + bot * sy[:, None]


def fbm_tile(sz: int, base_freq: int = 4, octaves: int = 3, seed: int = 1) -> np.ndarray:
    acc = np.zeros((sz, sz), dtype=np.float32)
    amp = 0.5
    norm = 0.0
    for i in range(octaves):
        acc += _hash_noise_2d(sz, sz, base_freq * (2 ** i), seed + i * 97) * amp
        norm += amp
        amp *= 0.5
    return acc / max(norm, 1e-6)


def height_to_normal(height: np.ndarray, strength: float = 2.4) -> np.ndarray:
    dx = (np.roll(height, -1, axis=1) - np.roll(height, 1, axis=1)) * 0.5 * strength
    dy = (np.roll(height, -1, axis=0) - np.roll(height, 1, axis=0)) * 0.5 * strength
    nx, ny, nz = -dx, dy, np.ones_like(height)
    inv_len = 1.0 / np.sqrt(nx * nx + ny * ny + nz * nz + 1e-8)
    rgb = np.stack([nx * inv_len * 0.5 + 0.5, ny * inv_len * 0.5 + 0.5, nz * inv_len * 0.5 + 0.5], axis=-1)
    return np.clip(rgb, 0.0, 1.0)


def _rgb(c: Sequence[float]) -> np.ndarray:
    return np.array(c, dtype=np.float32).reshape(1, 1, 3)


def _lerp_rgb(c0: Sequence[float], c1: Sequence[float], t: np.ndarray) -> np.ndarray:
    tt = np.clip(t, 0.0, 1.0)[..., None]
    return _rgb(c0) * (1.0 - tt) + _rgb(c1) * tt


def _glow_blur(mask: np.ndarray, radius: float = 2.0) -> np.ndarray:
    im = Image.fromarray(np.clip(mask * 255, 0, 255).astype(np.uint8), mode="L")
    return np.asarray(im.filter(ImageFilter.GaussianBlur(radius=radius)), dtype=np.float32) / 255.0


def _tile_panel_mask(sz: int, cols: int = 2, rows: int = 2, seam_w: float = 0.025) -> Tuple[np.ndarray, np.ndarray]:
    u = np.linspace(0.0, 1.0, sz, endpoint=False, dtype=np.float32)
    v = np.linspace(0.0, 1.0, sz, endpoint=False, dtype=np.float32)
    uu, vv = np.meshgrid(u, v)
    pu = np.abs(((uu * cols) % 1.0) - 0.5) * 2.0
    pv = np.abs(((vv * rows) % 1.0) - 0.5) * 2.0
    edge = np.maximum(pu, pv)
    seam = np.clip((edge - (1.0 - seam_w * 2.0)) / (seam_w * 1.4), 0.0, 1.0)
    bevel = 1.0 - np.clip((edge - (1.0 - seam_w * 5.0)) / (seam_w * 4.4), 0.0, 1.0)
    return seam, bevel


def _make_tile(albedo: np.ndarray, metal: np.ndarray | float, rough: np.ndarray | float,
               height: np.ndarray, nrm_strength: float = 2.2,
               emissive: Optional[np.ndarray] = None) -> Dict[str, np.ndarray]:
    sz = albedo.shape[0]
    m = np.full((sz, sz), float(metal), dtype=np.float32) if isinstance(metal, (int, float)) else metal
    r = np.full((sz, sz), float(rough), dtype=np.float32) if isinstance(rough, (int, float)) else rough
    em = np.zeros((sz, sz, 3), dtype=np.float32) if emissive is None else emissive
    return {
        "albedo": np.clip(albedo, 0.0, 1.0),
        "metallic": np.clip(m, 0.0, 1.0),
        "roughness": np.clip(r, 0.06, 0.96),
        "normal": height_to_normal(height, nrm_strength),
        "emissive": np.clip(em, 0.0, 0.85),
    }


def _tile_solid_metal(sz: int, base, dark, hi, metal: float, rough: float, seed: int,
                      cols: int = 2, rows: int = 1, rivets: bool = False, scroll: bool = False) -> Dict[str, np.ndarray]:
    n1 = fbm_tile(sz, 4, 3, seed)
    n2 = fbm_tile(sz, 8, 2, seed + 13)
    seam, bevel = _tile_panel_mask(sz, cols, rows, 0.022)
    u = np.linspace(0.0, 1.0, sz, endpoint=False, dtype=np.float32)
    v = np.linspace(0.0, 1.0, sz, endpoint=False, dtype=np.float32)
    uu, vv = np.meshgrid(u, v)
    relief = np.zeros((sz, sz), dtype=np.float32)
    if scroll:
        relief = 0.5 + 0.5 * np.sin(uu * math.tau * 4.0 + np.sin(vv * math.tau * 2.0) * 1.4)
        relief = (relief > 0.62).astype(np.float32) * 0.45
    wear = np.clip((1.0 - bevel) * 1.1 - seam * 0.7, 0.0, 1.0)
    h = 0.55 + bevel * 0.22 - seam * 0.36 + (n1 - 0.5) * 0.08 + (n2 - 0.5) * 0.04 + relief * 0.24
    if rivets:
        pu = (uu * cols) % 1.0
        pv = (vv * rows) % 1.0
        for cx in (0.12, 0.88):
            for cy in (0.14, 0.86):
                d = np.sqrt((pu - cx) ** 2 + (pv - cy) ** 2)
                riv = np.clip(1.0 - d / 0.048, 0.0, 1.0)
                h += riv * 0.22
                wear = np.maximum(wear, riv * 0.5)
    alb = _lerp_rgb(base, dark, seam * 0.78 + (1.0 - n1) * 0.22)
    alb = alb * (1.0 - wear[..., None] * 0.18) + _rgb(hi) * (wear[..., None] * 0.32 + relief[..., None] * 0.22)
    rgh = rough + (1.0 - n1) * 0.10 + seam * 0.22 - wear * 0.06
    return _make_tile(alb, metal * (1.0 - seam * 0.45), rgh, h, 2.5)


def _tile_stoneware_slime(sz: int, base, dark, speckle, seed: int) -> Dict[str, np.ndarray]:
    n1 = fbm_tile(sz, 4, 3, seed)
    n2 = fbm_tile(sz, 8, 2, seed + 17)
    rng = np.random.default_rng(seed + 51)
    dots = np.zeros((sz, sz), dtype=np.float32)
    for _ in range(95):
        px, py = int(rng.integers(0, sz)), int(rng.integers(0, sz))
        rr = int(rng.integers(1, 3))
        yy, xx = np.ogrid[:sz, :sz]
        mask = (xx - px) ** 2 + (yy - py) ** 2 <= rr * rr
        dots[mask] = float(rng.uniform(0.45, 1.0))
    alb = _lerp_rgb(dark, base, 0.30 + n1 * 0.55 + n2 * 0.15)
    alb = alb * (1.0 - dots[..., None] * 0.42) + _rgb(speckle) * (dots[..., None] * 0.32)
    h = 0.5 + (n1 - 0.5) * 0.10 - dots * 0.22
    rgh = 0.34 + (1.0 - n1) * 0.14 + dots * 0.24
    return _make_tile(alb, 0.04, rgh, h, 2.4)


def _tile_bark_stone(sz: int, base, dark, moss, seed: int) -> Dict[str, np.ndarray]:
    u = np.linspace(0.0, 1.0, sz, endpoint=False, dtype=np.float32)
    v = np.linspace(0.0, 1.0, sz, endpoint=False, dtype=np.float32)
    uu, vv = np.meshgrid(u, v)
    n1 = fbm_tile(sz, 4, 3, seed)
    n2 = fbm_tile(sz, 8, 2, seed + 29)
    cracks = np.abs(np.sin((uu * 5.0 + n1 * 2.2) * math.tau))
    grooves = np.clip(1.0 - cracks / 0.28, 0.0, 1.0)
    h_folds = 0.5 + 0.5 * np.sin((vv * 4.0 + n2 * 1.6) * math.tau)
    alb = _lerp_rgb(base, dark, grooves * 0.72 + (1.0 - n1) * 0.28)
    moss_m = np.clip((n2 - 0.58) * 3.0, 0.0, 1.0) * (1.0 - grooves * 0.5)
    alb = alb * (1.0 - moss_m[..., None] * 0.42) + _rgb(moss) * (moss_m[..., None] * 0.42)
    h = 0.55 - grooves * 0.42 + h_folds * 0.16 + (n1 - 0.5) * 0.10
    return _make_tile(alb, 0.03, 0.80 + grooves * 0.12 - moss_m * 0.08, h, 3.2)


def _tile_nautilus_pearl(sz: int, pearl_hi, pearl_mid, gold, seed: int) -> Dict[str, np.ndarray]:
    u = np.linspace(0.0, 1.0, sz, endpoint=False, dtype=np.float32)
    v = np.linspace(0.0, 1.0, sz, endpoint=False, dtype=np.float32)
    uu, vv = np.meshgrid(u, v)
    n = fbm_tile(sz, 4, 2, seed)
    rib_wave = 0.5 + 0.5 * np.sin((vv * 8.0 + np.sin(uu * math.tau) * 0.22 + n * 0.25) * math.tau)
    gold_seam = np.clip((0.16 - rib_wave) / 0.16, 0.0, 1.0)
    alb = _lerp_rgb(pearl_mid, pearl_hi, rib_wave * 0.72 + n * 0.28)
    # Subtle opal sheen tint
    irid = 0.5 + 0.5 * np.sin((uu * 2.0 + vv * 3.0 + n) * math.tau)
    alb += np.stack([irid * 0.04, (1.0 - abs(irid - 0.5) * 2.0) * 0.045, (1.0 - irid) * 0.055], axis=-1)
    alb = alb * (1.0 - gold_seam[..., None] * 0.85) + _rgb(gold) * (gold_seam[..., None] * 0.85)
    met = 0.18 + gold_seam * 0.72
    rgh = 0.18 + (1.0 - rib_wave) * 0.12
    h = 0.40 + rib_wave * 0.42 + gold_seam * 0.18
    return _make_tile(alb, met, rgh, h, 2.8)


def _tile_coral_tentacle(sz: int, coral, cream, dark, seed: int) -> Dict[str, np.ndarray]:
    n1 = fbm_tile(sz, 6, 3, seed)
    n2 = fbm_tile(sz, 12, 2, seed + 41)
    pores = np.clip((0.36 - n2) * 3.2, 0.0, 1.0)
    crust = np.clip((n1 - 0.62) * 2.8, 0.0, 1.0)
    alb = _lerp_rgb(coral, dark, pores * 0.65)
    alb = alb * (1.0 - crust[..., None] * 0.65) + _rgb(cream) * (crust[..., None] * 0.65)
    h = 0.55 - pores * 0.35 + crust * 0.26 + (n1 - 0.5) * 0.08
    return _make_tile(alb, 0.04, 0.72 + pores * 0.18, h, 3.0)


def _tile_opal_scales(sz: int, opal_hi, opal_mid, gold, seed: int) -> Dict[str, np.ndarray]:
    u = np.linspace(0.0, 1.0, sz, endpoint=False, dtype=np.float32)
    v = np.linspace(0.0, 1.0, sz, endpoint=False, dtype=np.float32)
    uu, vv = np.meshgrid(u, v)
    rows, cols = 6.0, 5.0
    rv = vv * rows
    ri = np.floor(rv)
    shift = (ri % 2.0) * 0.5
    fu = (uu * cols + shift) % 1.0
    fv = rv % 1.0
    dx = (fu - 0.5) * 2.0
    dy = fv
    d = np.sqrt(dx * dx * 0.85 + dy * dy * 1.15)
    rim = np.exp(-((d - 0.88) / 0.11) ** 2)
    inner = np.clip(1.0 - d * 0.78, 0.0, 1.0)
    n = fbm_tile(sz, 4, 2, seed)
    # Pearlescent pink-aqua iridescence like the hydra ref
    irid = 0.5 + 0.5 * np.sin((uu * 3.0 + vv * 2.0 + n * 1.5) * math.tau)
    alb = _lerp_rgb(opal_mid, opal_hi, inner * 0.75 + n * 0.25)
    alb[..., 0] += irid * 0.085
    alb[..., 1] += (1.0 - abs(irid - 0.5) * 2.0) * 0.075
    alb[..., 2] += (1.0 - irid) * 0.095
    alb = alb * (1.0 - rim[..., None] * 0.72) + _rgb(gold) * (rim[..., None] * 0.78)
    met = 0.22 + rim * 0.68
    rgh = 0.16 + (1.0 - inner) * 0.14
    h = 0.35 + inner * 0.45 + rim * 0.18
    return _make_tile(alb, met, rgh, h, 3.0)


def _tile_crystal_facet(sz: int, deep_rgb, mid_rgb, hi_rgb, emit_rgb, seed: int, emit_amt: float = 0.30) -> Dict[str, np.ndarray]:
    rng = np.random.default_rng(seed)
    pts = rng.random((16, 2), dtype=np.float32)
    u = np.linspace(0.0, 1.0, sz, endpoint=False, dtype=np.float32)
    v = np.linspace(0.0, 1.0, sz, endpoint=False, dtype=np.float32)
    uu, vv = np.meshgrid(u, v)
    du = np.abs(uu[..., None] - pts[:, 0][None, None, :])
    du = np.minimum(du, 1.0 - du)
    dv = np.abs(vv[..., None] - pts[:, 1][None, None, :])
    dv = np.minimum(dv, 1.0 - dv)
    d2 = du * du + dv * dv
    idx = np.argsort(d2, axis=-1)
    d_near = np.sqrt(np.take_along_axis(d2, idx[..., :2], axis=-1))
    cell_id = idx[..., 0].astype(np.float32) / 15.0
    edge = np.clip(1.0 - (d_near[..., 1] - d_near[..., 0]) / 0.045, 0.0, 1.0)
    col = _lerp_rgb(deep_rgb, mid_rgb, 0.25 + 0.65 * cell_id)
    col = col * (1.0 - edge[..., None] * 0.4) + _rgb(hi_rgb) * (edge[..., None] * 0.62)
    em = _rgb(emit_rgb) * (edge[..., None] * 0.45 + (1.0 - cell_id)[..., None] * 0.32) * emit_amt
    h = 0.45 + cell_id * 0.35 - edge * 0.22
    return _make_tile(col, 0.32, 0.14 + cell_id * 0.12, h, 2.8, em)


def _tile_carrara_marble(sz: int, white_rgb, vein_rgb, gold_rgb, seed: int, with_border: bool = True) -> Dict[str, np.ndarray]:
    u = np.linspace(0.0, 1.0, sz, endpoint=False, dtype=np.float32)
    v = np.linspace(0.0, 1.0, sz, endpoint=False, dtype=np.float32)
    uu, vv = np.meshgrid(u, v)
    n1 = fbm_tile(sz, 4, 3, seed)
    n2 = fbm_tile(sz, 8, 2, seed + 23)
    vein = np.abs(np.sin((uu * 2.2 + vv * 1.4 + n1 * 1.8) * math.tau))
    vein_m = np.clip(1.0 - vein / 0.18, 0.0, 1.0) ** 1.4
    alb = _lerp_rgb(white_rgb, vein_rgb, vein_m * 0.68 + (1.0 - n2) * 0.12)
    h = 0.56 - vein_m * 0.06 + (n2 - 0.5) * 0.03
    met = np.full((sz, sz), 0.06, dtype=np.float32)
    rgh = 0.22 + vein_m * 0.12 + (1.0 - n1) * 0.06
    if with_border:
        img = Image.new("L", (sz, sz), 0)
        d = ImageDraw.Draw(img)
        d.rectangle([5, 5, sz - 6, sz - 6], outline=255, width=5)
        d.polygon([(sz // 2, 16), (sz - 16, sz // 2), (sz // 2, sz - 16), (16, sz // 2)], outline=220, width=3)
        gold_m = np.asarray(img, dtype=np.float32) / 255.0
        alb = alb * (1.0 - gold_m[..., None] * 0.92) + _rgb(gold_rgb) * (gold_m[..., None] * 0.92)
        met = np.maximum(met, gold_m * 0.90)
        rgh = rgh * (1.0 - gold_m * 0.45) + gold_m * 0.20
        h += gold_m * 0.24
    return _make_tile(alb, met, rgh, h, 2.2)


def _tile_basalt_magma(sz: int, plate_dark, plate_hi, magma_core, magma_edge, seed: int, cells: int = 16, glow_amt: float = 0.72) -> Dict[str, np.ndarray]:
    rng = np.random.default_rng(seed)
    pts = rng.random((cells, 2), dtype=np.float32)
    u = np.linspace(0.0, 1.0, sz, endpoint=False, dtype=np.float32)
    v = np.linspace(0.0, 1.0, sz, endpoint=False, dtype=np.float32)
    uu, vv = np.meshgrid(u, v)
    du = np.abs(uu[..., None] - pts[:, 0][None, None, :])
    du = np.minimum(du, 1.0 - du)
    dv = np.abs(vv[..., None] - pts[:, 1][None, None, :])
    dv = np.minimum(dv, 1.0 - dv)
    d2 = du * du + dv * dv
    idx = np.argsort(d2, axis=-1)
    d_near = np.sqrt(np.take_along_axis(d2, idx[..., :2], axis=-1))
    gap = d_near[..., 1] - d_near[..., 0]
    n = fbm_tile(sz, 6, 3, seed + 17)
    crack = np.clip(1.0 - gap / 0.036, 0.0, 1.0)
    core = np.clip(1.0 - gap / 0.016, 0.0, 1.0)
    plate_id = idx[..., 0].astype(np.float32) / max(cells - 1, 1)
    alb = _lerp_rgb(plate_dark, plate_hi, (n * 0.65 + plate_id * 0.35) * (1.0 - crack * 0.65))
    mag = _lerp_rgb(magma_edge, magma_core, core)
    em = mag * (crack[..., None] * 0.48 + core[..., None] * 0.52) * glow_amt
    alb = alb * (1.0 - crack[..., None] * 0.72) + em * 0.85
    h = 0.70 - crack * 0.56 + (n - 0.5) * 0.14
    met = 0.54 * (1.0 - crack * 0.90)
    rgh = 0.22 + (1.0 - n) * 0.16 + crack * 0.45
    return _make_tile(alb, met, rgh, h, 3.6, em)


def _tile_charred_bronze(sz: int, base, dark, ember_rgb, seed: int, glow_amt: float = 0.34) -> Dict[str, np.ndarray]:
    n1 = fbm_tile(sz, 5, 3, seed)
    n2 = fbm_tile(sz, 10, 2, seed + 19)
    seam, bevel = _tile_panel_mask(sz, 2, 2, 0.024)
    img = Image.new("L", (sz, sz), 0)
    d = ImageDraw.Draw(img)
    rng = random.Random(seed + 7)
    for _ in range(5):
        x, y = rng.uniform(10, sz - 10), rng.uniform(10, sz - 10)
        ang = rng.uniform(0, math.tau)
        pts = [(x, y)]
        for _k in range(5):
            ang += rng.uniform(-0.8, 0.8)
            x = max(4, min(sz - 5, x + math.cos(ang) * rng.uniform(10, 24)))
            y = max(4, min(sz - 5, y + math.sin(ang) * rng.uniform(10, 24)))
            pts.append((x, y))
        d.line(pts, fill=255, width=2)
    crk = np.asarray(img, dtype=np.float32) / 255.0
    halo = _glow_blur(crk, 2.0)
    alb = _lerp_rgb(dark, base, 0.30 + n1 * 0.55 + n2 * 0.15) * (1.0 - seam[..., None] * 0.55)
    em = _rgb(ember_rgb) * (crk[..., None] * 0.72 + halo[..., None] * 0.32) * glow_amt
    alb = alb * (1.0 - crk[..., None] * 0.4) + em * 0.65
    h = 0.58 + bevel * 0.16 - seam * 0.25 - crk * 0.32 + (n1 - 0.5) * 0.14
    return _make_tile(alb, 0.42 * (1.0 - crk * 0.8), 0.56 + (1.0 - n2) * 0.18, h, 3.0, em)


def _tile_solar_blade(sz: int, dark_bronze, amber, hi_gold, glow_amt: float = 0.34) -> Dict[str, np.ndarray]:
    u = np.linspace(0.0, 1.0, sz, endpoint=False, dtype=np.float32)
    v = np.linspace(0.0, 1.0, sz, endpoint=False, dtype=np.float32)
    uu, vv = np.meshgrid(u, v)
    n = fbm_tile(sz, 4, 2, 631)
    edge_t = np.clip((uu - 0.22) / 0.72, 0.0, 1.0)
    alb = _lerp_rgb(dark_bronze, amber, edge_t * 0.85 + (n - 0.5) * 0.14)
    alb = alb * (1.0 - (edge_t ** 2)[..., None] * 0.35) + _rgb(hi_gold) * ((edge_t ** 2)[..., None] * 0.55)
    em = _rgb(amber) * (np.clip((uu - 0.48) / 0.52, 0.0, 1.0) ** 1.5)[..., None] * glow_amt
    h = 0.42 + (1.0 - np.abs(uu - 0.35) * 1.4) * 0.35 + n * 0.05
    return _make_tile(alb, 0.86 * (1.0 - edge_t * 0.35), 0.22 + (1.0 - edge_t) * 0.14, h, 2.2, em)


def _tile_weathered_ceramic(sz: int, base, grime, hi, seed: int) -> Dict[str, np.ndarray]:
    n1 = fbm_tile(sz, 4, 3, seed)
    n2 = fbm_tile(sz, 10, 2, seed + 31)
    seam, bevel = _tile_panel_mask(sz, 2, 2, 0.025)
    scuff = np.clip((n2 - 0.66) * 3.0, 0.0, 1.0)
    alb = _lerp_rgb(base, grime, seam * 0.80 + (1.0 - n1) * 0.22 + scuff * 0.26)
    alb = alb * (1.0 - (1.0 - bevel)[..., None] * 0.12) + _rgb(hi) * (bevel[..., None] * 0.08)
    h = 0.55 + bevel * 0.18 - seam * 0.36 - scuff * 0.08 + (n1 - 0.5) * 0.06
    return _make_tile(alb, 0.18, 0.44 + scuff * 0.24 + seam * 0.22, h, 2.5)


def _tile_navy_cloth(sz: int, top_rgb, bot_rgb, seed: int) -> Dict[str, np.ndarray]:
    u = np.linspace(0.0, 1.0, sz, endpoint=False, dtype=np.float32)
    v = np.linspace(0.0, 1.0, sz, endpoint=False, dtype=np.float32)
    uu, vv = np.meshgrid(u, v)
    n = fbm_tile(sz, 4, 3, seed)
    folds = 0.5 + 0.5 * np.sin(uu * math.tau * 3.0 + n * 1.1)
    alb = _lerp_rgb(bot_rgb, top_rgb, folds * 0.48 + n * 0.52)
    hem = np.clip((vv - 0.82) / 0.18, 0.0, 1.0)
    alb = alb * (1.0 - hem[..., None] * 0.35)
    h = 0.35 + folds * 0.36 + (n - 0.5) * 0.08
    return _make_tile(alb, 0.05, 0.82 + (1.0 - folds) * 0.08, h, 2.1)


def _tile_radar_visor(sz: int, bg_rgb, bronze_rim, cyan_rgb) -> Dict[str, np.ndarray]:
    u = np.linspace(-1.0, 1.0, sz, dtype=np.float32)
    v = np.linspace(-1.0, 1.0, sz, dtype=np.float32)
    uu, vv = np.meshgrid(u, v)
    r = np.sqrt(uu * uu + vv * vv)
    ang = np.arctan2(vv, uu)
    rings = np.exp(-((r - 0.34) / 0.03) ** 2) + np.exp(-((r - 0.62) / 0.028) ** 2) + np.exp(-((r - 0.84) / 0.035) ** 2)
    cross = (np.abs(uu) < 0.022).astype(np.float32) * (r < 0.85) + (np.abs(vv) < 0.022).astype(np.float32) * (r < 0.85)
    ticks = (np.abs(np.cos(ang * 6.0)) > 0.96).astype(np.float32) * (r > 0.52) * (r < 0.85)
    ret = np.clip(rings * 0.72 + cross * 0.55 + ticks * 0.42, 0.0, 1.0)
    rim = np.clip((r - 0.86) / 0.10, 0.0, 1.0)
    alb = _rgb(bg_rgb) * (1.0 - rim[..., None]) + _rgb(bronze_rim) * rim[..., None]
    em = _rgb(cyan_rgb) * (ret * 0.55 + _glow_blur(ret, 1.8) * 0.35)[..., None] * (1.0 - rim[..., None])
    alb = alb + em * 0.75
    return _make_tile(alb, 0.45 + rim * 0.45, 0.09 + rim * 0.25, 0.5 + rim * 0.25, 1.5, em * 0.75)


def _tile_glow(sz: int, core_rgb, mid_rgb, hot_rgb, seed: int = 9, intensity: float = 0.66) -> Dict[str, np.ndarray]:
    u = np.linspace(0.0, 1.0, sz, endpoint=False, dtype=np.float32)
    v = np.linspace(0.0, 1.0, sz, endpoint=False, dtype=np.float32)
    uu, vv = np.meshgrid(u, v)
    n = fbm_tile(sz, 4, 2, seed)
    radial = np.clip(1.0 - np.sqrt((uu - 0.5) ** 2 + (vv - 0.5) ** 2) * 1.35, 0.0, 1.0)
    e = np.clip(0.42 + radial * 0.52 + (n - 0.5) * 0.14, 0.0, 1.0)
    col = _lerp_rgb(mid_rgb, core_rgb, e)
    ht = np.clip((e - 0.80) * 3.0, 0.0, 1.0)[..., None]
    col = col * (1.0 - ht) + _rgb(hot_rgb) * ht
    return _make_tile(col, 0.10, 0.18, 0.5 + n * 0.06, 0.8, col * intensity)


def _tile_rune_plate(sz: int, base, dark, rune_rgb, seed: int, glow_amt: float = 0.56) -> Dict[str, np.ndarray]:
    arm = _tile_solid_metal(sz, base, dark, base, 0.25, 0.24, seed, cols=2, rows=2)
    img = Image.new("L", (sz, sz), 0)
    d = ImageDraw.Draw(img)
    cx, cy = sz // 2, sz // 2
    d.polygon([(cx, 20), (cx + 26, cy), (cx, sz - 20), (cx - 26, cy)], outline=255, width=4)
    d.ellipse([cx - 10, cy - 10, cx + 10, cy + 10], fill=255)
    d.line([(16, cy), (cx - 28, cy)], fill=220, width=3)
    d.line([(cx + 28, cy), (sz - 16, cy)], fill=220, width=3)
    m = np.asarray(img, dtype=np.float32) / 255.0
    halo = _glow_blur(m, 2.2)
    em = _rgb(rune_rgb) * (m[..., None] * 0.65 + halo[..., None] * 0.35) * glow_amt
    alb = arm["albedo"] * (1.0 - m[..., None] * 0.35) + em * 0.78
    return _make_tile(alb, 0.20, 0.22, 0.55 - m * 0.22, 2.2, em)


def _tile_horn(sz: int, dark, hi, seed: int) -> Dict[str, np.ndarray]:
    u = np.linspace(0.0, 1.0, sz, endpoint=False, dtype=np.float32)
    v = np.linspace(0.0, 1.0, sz, endpoint=False, dtype=np.float32)
    uu, vv = np.meshgrid(u, v)
    n = fbm_tile(sz, 6, 2, seed)
    ribs = 0.5 + 0.5 * np.sin(vv * math.tau * 12.0 + n * 1.0)
    alb = _lerp_rgb(dark, hi, vv * 0.45 + ribs * 0.35 + n * 0.14)
    return _make_tile(alb, 0.22, 0.48 - ribs * 0.10, 0.4 + ribs * 0.38, 2.6)


def _tile_face(sz: int, skin, shadow, eye_rgb, seed: int, third_eye: bool = False) -> Dict[str, np.ndarray]:
    n = fbm_tile(sz, 4, 2, seed)
    alb = _lerp_rgb(shadow, skin, 0.45 + n * 0.55)
    em = np.zeros((sz, sz, 3), dtype=np.float32)
    if third_eye:
        img = Image.new("L", (sz, sz), 0)
        d = ImageDraw.Draw(img)
        cx, cy = sz // 2, sz // 2
        d.polygon([(cx, cy - 18), (cx + 10, cy), (cx, cy + 18), (cx - 10, cy)], fill=255)
        m = np.asarray(img, dtype=np.float32) / 255.0
        em = _rgb(eye_rgb) * (m * 0.65 + _glow_blur(m, 2.2) * 0.35)[..., None] * 0.62
        alb = alb * (1.0 - m[..., None] * 0.5) + em
    return _make_tile(alb, 0.18 if third_eye else 0.72, 0.34, 0.5 + n * 0.08, 1.4, em)


def build_species_atlas(species_id: str, out_dir: pathlib.Path) -> Dict[str, pathlib.Path]:
    out_dir.mkdir(parents=True, exist_ok=True)
    sz = TILE_PX
    t: Dict[str, Dict[str, np.ndarray]] = {}

    if species_id == "slime_sprout":
        teal = (0.28, 0.60, 0.62)
        teal_dk = (0.14, 0.36, 0.39)
        gold = (0.76, 0.63, 0.34)
        gold_hi = (0.95, 0.84, 0.52)
        t["MAIN"]        = _tile_stoneware_slime(sz, teal, teal_dk, (0.09, 0.22, 0.24), 101)
        t["SECONDARY"]   = _tile_stoneware_slime(sz, (0.52, 0.58, 0.54), (0.34, 0.39, 0.37), (0.25, 0.29, 0.27), 102)
        t["TRIM_GOLD"]   = _tile_solid_metal(sz, gold, (0.42, 0.32, 0.14), gold_hi, 0.88, 0.30, 103, 2, 1, False, True)
        t["ORGANIC"]     = _tile_bark_stone(sz, (0.42, 0.39, 0.32), (0.18, 0.16, 0.13), (0.29, 0.36, 0.24), 104)
        t["GLOW_MAIN"]   = _tile_glow(sz, (0.20, 0.86, 0.96), (0.08, 0.42, 0.56), (0.76, 0.98, 1.00), 105, 0.62)
        t["VEIN_ARMOR"]  = t["MAIN"]
        t["METAL_DARK"]  = _tile_solid_metal(sz, (0.14, 0.16, 0.17), (0.06, 0.07, 0.08), (0.28, 0.32, 0.34), 0.20, 0.42, 106)
        t["DARK_RECESS"] = _tile_solid_metal(sz, (0.05, 0.06, 0.07), (0.02, 0.03, 0.04), (0.12, 0.15, 0.16), 0.10, 0.65, 107)
        t["ACCENT_A"]    = _tile_stoneware_slime(sz, (0.64, 0.67, 0.62), (0.42, 0.45, 0.41), gold, 108)  # petal inner
        t["ACCENT_B"]    = t["ORGANIC"]
        t["HORN_CLAW"]   = _tile_horn(sz, (0.24, 0.22, 0.18), (0.50, 0.47, 0.40), 109)
        t["VISOR_FACE"]  = _tile_face(sz, (0.34, 0.60, 0.58), (0.18, 0.38, 0.37), (0.20, 0.88, 1.00), 110, third_eye=True)
        t["METAL_LIGHT"] = t["TRIM_GOLD"]
        t["GLOW_ALT"]    = _tile_glow(sz, (0.94, 0.82, 0.42), (0.54, 0.42, 0.16), (1.0, 0.94, 0.72), 111, 0.42)
        t["CLOTH_PANEL"] = t["SECONDARY"]
        t["FILIGREE"]    = t["TRIM_GOLD"]

    elif species_id == "tide_weaver":
        pearl = (0.86, 0.83, 0.76)
        pearl_mid = (0.68, 0.64, 0.58)
        gold = (0.78, 0.66, 0.38)
        aqua = (0.16, 0.82, 0.96)
        t["MAIN"]        = _tile_solid_metal(sz, pearl, pearl_mid, (0.96, 0.94, 0.89), 0.18, 0.22, 201, 2, 2, False, False)
        t["SECONDARY"]   = _tile_nautilus_pearl(sz, (0.92, 0.90, 0.86), (0.72, 0.69, 0.66), gold, 202)
        t["TRIM_GOLD"]   = _tile_solid_metal(sz, gold, (0.44, 0.34, 0.16), (0.96, 0.88, 0.60), 0.90, 0.24, 203, 2, 1, False, True)
        t["ORGANIC"]     = _tile_coral_tentacle(sz, (0.72, 0.35, 0.24), (0.80, 0.74, 0.60), (0.42, 0.17, 0.12), 204)
        t["GLOW_MAIN"]   = _tile_glow(sz, aqua, (0.06, 0.34, 0.62), (0.78, 0.98, 1.00), 205, 0.60)
        t["VEIN_ARMOR"]  = _tile_rune_plate(sz, pearl, pearl_mid, aqua, 206, 0.52)
        t["METAL_DARK"]  = _tile_solid_metal(sz, (0.42, 0.35, 0.24), (0.20, 0.16, 0.10), gold, 0.82, 0.34, 207)
        t["DARK_RECESS"] = _tile_solid_metal(sz, (0.12, 0.14, 0.18), (0.05, 0.06, 0.09), (0.26, 0.30, 0.36), 0.35, 0.58, 208)
        t["ACCENT_A"]    = _tile_stoneware_slime(sz, (0.82, 0.76, 0.64), (0.64, 0.56, 0.44), (0.94, 0.90, 0.82), 209)  # suction cups
        t["ACCENT_B"]    = _tile_coral_tentacle(sz, (0.64, 0.30, 0.20), (0.76, 0.68, 0.54), (0.35, 0.14, 0.10), 210)
        t["HORN_CLAW"]   = t["ACCENT_A"]
        t["VISOR_FACE"]  = _tile_solid_metal(sz, (0.88, 0.85, 0.79), (0.66, 0.62, 0.56), (0.98, 0.96, 0.92), 0.20, 0.26, 211, 1, 1, False, False)
        t["METAL_LIGHT"] = _tile_solid_metal(sz, (0.92, 0.90, 0.84), (0.72, 0.70, 0.64), (1.0, 0.98, 0.94), 0.28, 0.18, 212)
        t["GLOW_ALT"]    = t["GLOW_MAIN"]
        t["CLOTH_PANEL"] = t["SECONDARY"]
        t["FILIGREE"]    = t["TRIM_GOLD"]

    elif species_id == "vaelmora_glass_hydra":
        opal_hi = (0.90, 0.91, 0.93)
        opal_mid = (0.66, 0.68, 0.72)
        gold = (0.82, 0.70, 0.38)
        teal = (0.16, 0.72, 0.74)
        t["MAIN"]        = _tile_opal_scales(sz, opal_hi, opal_mid, gold, 301)
        t["SECONDARY"]   = _tile_nautilus_pearl(sz, (0.94, 0.91, 0.89), (0.74, 0.70, 0.69), gold, 302)  # belly scutes
        t["TRIM_GOLD"]   = _tile_solid_metal(sz, gold, (0.46, 0.36, 0.14), (0.98, 0.88, 0.58), 0.92, 0.22, 303, 2, 1, False, True)
        t["ORGANIC"]     = _tile_crystal_facet(sz, (0.08, 0.42, 0.46), teal, (0.66, 0.96, 0.96), (0.20, 0.86, 0.90), 304, 0.34)
        t["GLOW_MAIN"]   = _tile_glow(sz, (0.24, 0.92, 0.94), (0.08, 0.44, 0.50), (0.82, 1.00, 1.00), 305, 0.56)
        t["VEIN_ARMOR"]  = t["MAIN"]
        t["METAL_DARK"]  = _tile_solid_metal(sz, (0.50, 0.42, 0.26), (0.24, 0.18, 0.10), gold, 0.86, 0.32, 306)
        t["DARK_RECESS"] = _tile_solid_metal(sz, (0.12, 0.18, 0.20), (0.05, 0.08, 0.10), (0.28, 0.38, 0.40), 0.32, 0.52, 307)
        t["ACCENT_A"]    = t["ORGANIC"]
        t["ACCENT_B"]    = _tile_crystal_facet(sz, (0.10, 0.48, 0.52), (0.28, 0.82, 0.82), (0.80, 0.98, 0.98), (0.24, 0.88, 0.90), 308, 0.40)
        t["HORN_CLAW"]   = _tile_horn(sz, (0.56, 0.46, 0.22), (0.92, 0.82, 0.48), 309)
        t["VISOR_FACE"]  = t["SECONDARY"]
        t["METAL_LIGHT"] = _tile_solid_metal(sz, (0.92, 0.90, 0.86), (0.72, 0.70, 0.66), (1.0, 0.98, 0.94), 0.34, 0.18, 310)
        t["GLOW_ALT"]    = _tile_glow(sz, (0.98, 0.84, 0.46), (0.64, 0.44, 0.14), (1.0, 0.96, 0.80), 311, 0.62)
        t["CLOTH_PANEL"] = t["SECONDARY"]
        t["FILIGREE"]    = t["TRIM_GOLD"]

    elif species_id == "nozero_prism_architect":
        marble = (0.87, 0.86, 0.83)
        vein = (0.56, 0.57, 0.59)
        gold = (0.80, 0.66, 0.32)
        amber = (1.00, 0.74, 0.28)
        t["MAIN"]        = _tile_carrara_marble(sz, marble, vein, gold, 401, with_border=True)
        t["SECONDARY"]   = _tile_carrara_marble(sz, marble, vein, gold, 402, with_border=False)
        t["TRIM_GOLD"]   = _tile_solid_metal(sz, gold, (0.44, 0.33, 0.12), (0.98, 0.86, 0.52), 0.93, 0.21, 403, 2, 1, True, True)
        t["ORGANIC"]     = _tile_solid_metal(sz, (0.70, 0.56, 0.24), (0.36, 0.26, 0.10), (0.94, 0.80, 0.44), 0.92, 0.26, 404, 2, 2, True, False)
        t["GLOW_MAIN"]   = _tile_glow(sz, amber, (0.58, 0.34, 0.08), (1.00, 0.94, 0.72), 405, 0.56)
        t["VEIN_ARMOR"]  = _tile_rune_plate(sz, marble, vein, amber, 406, 0.48)
        t["METAL_DARK"]  = _tile_solid_metal(sz, (0.40, 0.32, 0.18), (0.18, 0.14, 0.07), gold, 0.88, 0.34, 407)
        t["DARK_RECESS"] = _tile_solid_metal(sz, (0.16, 0.14, 0.11), (0.07, 0.06, 0.05), (0.32, 0.28, 0.22), 0.45, 0.58, 408)
        t["ACCENT_A"]    = t["ORGANIC"]
        t["ACCENT_B"]    = t["SECONDARY"]
        t["HORN_CLAW"]   = t["TRIM_GOLD"]
        t["VISOR_FACE"]  = _tile_solid_metal(sz, (0.84, 0.70, 0.34), (0.46, 0.34, 0.12), (1.00, 0.88, 0.54), 0.94, 0.22, 409, 1, 1, False, False)
        t["METAL_LIGHT"] = t["TRIM_GOLD"]
        t["GLOW_ALT"]    = _tile_glow(sz, (0.28, 0.84, 0.96), (0.08, 0.38, 0.54), (0.80, 0.98, 1.00), 410, 0.44)
        t["CLOTH_PANEL"] = t["SECONDARY"]
        t["FILIGREE"]    = t["TRIM_GOLD"]

    elif species_id == "magma_stalker":
        obsidian = (0.11, 0.11, 0.13)
        basalt_hi = (0.24, 0.24, 0.27)
        magma = (1.00, 0.42, 0.08)
        mag_edge = (0.68, 0.16, 0.03)
        t["MAIN"]        = _tile_basalt_magma(sz, obsidian, basalt_hi, magma, mag_edge, 501, cells=18, glow_amt=0.72)
        t["SECONDARY"]   = _tile_basalt_magma(sz, (0.09, 0.09, 0.11), (0.20, 0.19, 0.22), (0.96, 0.38, 0.07), (0.58, 0.13, 0.03), 502, cells=14, glow_amt=0.66)
        t["TRIM_GOLD"]   = _tile_solid_metal(sz, (0.18, 0.17, 0.18), (0.07, 0.06, 0.07), (0.34, 0.32, 0.34), 0.32, 0.52, 503)
        t["ORGANIC"]     = _tile_basalt_magma(sz, (0.10, 0.08, 0.08), (0.22, 0.15, 0.12), magma, mag_edge, 504, cells=12, glow_amt=0.80)
        t["GLOW_MAIN"]   = _tile_glow(sz, (1.00, 0.54, 0.10), (0.72, 0.18, 0.02), (1.00, 0.88, 0.48), 505, 0.78)
        t["VEIN_ARMOR"]  = t["MAIN"]
        t["METAL_DARK"]  = _tile_solid_metal(sz, (0.14, 0.13, 0.13), (0.05, 0.05, 0.05), (0.28, 0.26, 0.26), 0.28, 0.56, 506)
        t["DARK_RECESS"] = _tile_solid_metal(sz, (0.05, 0.04, 0.04), (0.02, 0.01, 0.01), (0.14, 0.10, 0.09), 0.15, 0.72, 507)
        t["ACCENT_A"]    = t["ORGANIC"]
        t["ACCENT_B"]    = t["METAL_DARK"]
        t["HORN_CLAW"]   = _tile_horn(sz, (0.12, 0.11, 0.10), (0.36, 0.34, 0.32), 508)
        t["VISOR_FACE"]  = t["MAIN"]
        t["METAL_LIGHT"] = _tile_horn(sz, (0.20, 0.18, 0.17), (0.44, 0.42, 0.40), 509)
        t["GLOW_ALT"]    = _tile_glow(sz, (1.00, 0.34, 0.04), (0.58, 0.09, 0.01), (1.00, 0.78, 0.34), 510, 0.70)
        t["CLOTH_PANEL"] = t["METAL_DARK"]
        t["FILIGREE"]    = t["TRIM_GOLD"]

    elif species_id == "pyros_ember_seraph":
        charcoal = (0.15, 0.15, 0.16)
        char_dk = (0.07, 0.07, 0.08)
        gold = (0.80, 0.64, 0.28)
        ember = (0.98, 0.50, 0.12)
        t["MAIN"]        = _tile_charred_bronze(sz, charcoal, char_dk, ember, 601, 0.24)
        t["SECONDARY"]   = _tile_solid_metal(sz, (0.18, 0.17, 0.17), char_dk, (0.34, 0.32, 0.30), 0.46, 0.50, 602, 2, 2, True, False)
        t["TRIM_GOLD"]   = _tile_solid_metal(sz, gold, (0.44, 0.32, 0.12), (0.98, 0.86, 0.48), 0.93, 0.22, 603, 2, 1, True, True)
        t["ORGANIC"]     = _tile_solid_metal(sz, (0.42, 0.31, 0.18), (0.20, 0.14, 0.08), (0.68, 0.52, 0.28), 0.82, 0.34, 604, 2, 1, True, False)
        t["GLOW_MAIN"]   = _tile_glow(sz, ember, (0.66, 0.22, 0.04), (1.00, 0.88, 0.52), 605, 0.60)
        t["VEIN_ARMOR"]  = _tile_charred_bronze(sz, (0.17, 0.16, 0.16), char_dk, ember, 606, 0.38)
        t["METAL_DARK"]  = _tile_solid_metal(sz, (0.28, 0.22, 0.14), (0.12, 0.09, 0.05), gold, 0.84, 0.36, 607)
        t["DARK_RECESS"] = _tile_solid_metal(sz, (0.06, 0.05, 0.05), (0.02, 0.02, 0.02), (0.16, 0.14, 0.13), 0.35, 0.66, 608)
        t["ACCENT_A"]    = _tile_solar_blade(sz, (0.36, 0.24, 0.11), (0.86, 0.52, 0.14), (1.00, 0.80, 0.34), 0.34)
        t["ACCENT_B"]    = t["ORGANIC"]
        t["HORN_CLAW"]   = t["TRIM_GOLD"]
        t["VISOR_FACE"]  = _tile_solid_metal(sz, (0.86, 0.72, 0.34), (0.48, 0.36, 0.12), (1.00, 0.90, 0.56), 0.96, 0.16, 609, 1, 1, False, False)
        t["METAL_LIGHT"] = t["TRIM_GOLD"]
        t["GLOW_ALT"]    = _tile_glow(sz, (1.00, 0.68, 0.20), (0.64, 0.28, 0.04), (1.00, 0.94, 0.66), 610, 0.54)
        t["CLOTH_PANEL"] = t["MAIN"]
        t["FILIGREE"]    = t["TRIM_GOLD"]

    elif species_id == "mirage_oracle_sphinx":
        ivory = (0.86, 0.84, 0.79)
        ivory_dk = (0.62, 0.59, 0.53)
        gold = (0.80, 0.68, 0.38)
        turq = (0.14, 0.74, 0.76)
        t["MAIN"]        = _tile_solid_metal(sz, ivory, ivory_dk, (0.98, 0.96, 0.92), 0.16, 0.26, 701, 2, 2, True, False)
        t["SECONDARY"]   = _tile_solid_metal(sz, (0.76, 0.74, 0.68), (0.52, 0.50, 0.44), (0.92, 0.90, 0.84), 0.24, 0.30, 702, 2, 1, False, False)
        t["TRIM_GOLD"]   = _tile_solid_metal(sz, gold, (0.44, 0.35, 0.16), (0.98, 0.88, 0.58), 0.92, 0.22, 703, 2, 1, True, True)
        t["ORGANIC"]     = _tile_solid_metal(sz, (0.78, 0.76, 0.70), (0.50, 0.48, 0.42), (0.95, 0.93, 0.88), 0.62, 0.24, 704, 1, 2, False, False)  # feathers
        t["GLOW_MAIN"]   = _tile_glow(sz, turq, (0.06, 0.34, 0.38), (0.74, 0.98, 0.98), 705, 0.56)
        t["VEIN_ARMOR"]  = _tile_crystal_facet(sz, (0.05, 0.28, 0.32), turq, (0.68, 0.94, 0.92), turq, 706, 0.32)
        t["METAL_DARK"]  = _tile_solid_metal(sz, (0.48, 0.42, 0.28), (0.24, 0.20, 0.12), gold, 0.84, 0.32, 707)
        t["DARK_RECESS"] = _tile_solid_metal(sz, (0.14, 0.13, 0.11), (0.06, 0.05, 0.04), (0.30, 0.26, 0.22), 0.35, 0.60, 708)
        t["ACCENT_A"]    = t["VEIN_ARMOR"]
        t["ACCENT_B"]    = t["ORGANIC"]
        t["HORN_CLAW"]   = _tile_solid_metal(sz, (0.78, 0.80, 0.82), (0.46, 0.48, 0.50), (0.96, 0.97, 0.98), 0.90, 0.18, 709)  # steel claws
        t["VISOR_FACE"]  = _tile_solid_metal(sz, (0.86, 0.75, 0.42), (0.48, 0.38, 0.16), (1.00, 0.92, 0.62), 0.94, 0.20, 710, 1, 1, False, False)
        t["METAL_LIGHT"] = _tile_solid_metal(sz, (0.88, 0.87, 0.83), (0.66, 0.65, 0.60), (0.98, 0.98, 0.96), 0.58, 0.20, 711)
        t["GLOW_ALT"]    = _tile_glow(sz, (0.98, 0.82, 0.42), (0.58, 0.38, 0.12), (1.0, 0.96, 0.76), 712, 0.48)
        t["CLOTH_PANEL"] = t["SECONDARY"]
        t["FILIGREE"]    = t["TRIM_GOLD"]

    else:  # rift_corsair_raider
        white_arm = (0.76, 0.77, 0.75)
        grime = (0.40, 0.38, 0.34)
        navy = (0.16, 0.19, 0.28)
        bronze = (0.54, 0.42, 0.24)
        cyan = (0.18, 0.86, 0.96)
        t["MAIN"]        = _tile_weathered_ceramic(sz, white_arm, grime, (0.90, 0.90, 0.88), 801)
        t["SECONDARY"]   = _tile_solid_metal(sz, (0.28, 0.30, 0.33), (0.13, 0.14, 0.16), (0.48, 0.50, 0.54), 0.72, 0.42, 802, 2, 2, True, False)
        t["TRIM_GOLD"]   = _tile_solid_metal(sz, bronze, (0.28, 0.21, 0.11), (0.78, 0.64, 0.38), 0.86, 0.32, 803, 2, 1, True, False)
        t["ORGANIC"]     = _tile_solid_metal(sz, (0.24, 0.44, 0.50), (0.10, 0.24, 0.28), (0.42, 0.66, 0.72), 0.45, 0.34, 804)  # diving helmet teal
        t["GLOW_MAIN"]   = _tile_glow(sz, cyan, (0.06, 0.36, 0.48), (0.78, 0.98, 1.00), 805, 0.56)
        t["VEIN_ARMOR"]  = t["MAIN"]
        t["METAL_DARK"]  = _tile_solid_metal(sz, (0.18, 0.18, 0.20), (0.08, 0.08, 0.09), (0.34, 0.34, 0.36), 0.58, 0.48, 806)
        t["DARK_RECESS"] = _tile_solid_metal(sz, (0.09, 0.09, 0.11), (0.04, 0.04, 0.05), (0.20, 0.20, 0.24), 0.22, 0.72, 807)
        t["ACCENT_A"]    = _tile_solid_metal(sz, (0.24, 0.20, 0.16), (0.11, 0.09, 0.07), (0.40, 0.34, 0.26), 0.20, 0.68, 808)  # leather boots
        t["ACCENT_B"]    = t["ORGANIC"]
        t["HORN_CLAW"]   = t["TRIM_GOLD"]
        t["VISOR_FACE"]  = _tile_radar_visor(sz, (0.08, 0.18, 0.22), bronze, cyan)
        t["METAL_LIGHT"] = _tile_solid_metal(sz, (0.72, 0.74, 0.76), (0.44, 0.46, 0.48), (0.90, 0.92, 0.94), 0.85, 0.26, 809)
        t["GLOW_ALT"]    = _tile_glow(sz, (0.96, 0.66, 0.26), (0.56, 0.30, 0.08), (1.0, 0.90, 0.62), 810, 0.44)
        t["CLOTH_PANEL"] = _tile_navy_cloth(sz, (0.22, 0.24, 0.35), navy, 811)
        t["FILIGREE"]    = t["TRIM_GOLD"]

    albedo = np.zeros((ATLAS_RES, ATLAS_RES, 3), dtype=np.float32)
    metallic = np.zeros((ATLAS_RES, ATLAS_RES), dtype=np.float32)
    roughness = np.ones((ATLAS_RES, ATLAS_RES), dtype=np.float32) * 0.5
    normal = np.zeros((ATLAS_RES, ATLAS_RES, 3), dtype=np.float32)
    normal[..., 0], normal[..., 1], normal[..., 2] = 0.5, 0.5, 1.0
    emissive = np.zeros((ATLAS_RES, ATLAS_RES, 3), dtype=np.float32)

    for zname, (col, row) in ZONES.items():
        tile = t[zname]
        x0, x1 = col * sz, (col + 1) * sz
        y0, y1 = row * sz, (row + 1) * sz
        albedo[y0:y1, x0:x1] = tile["albedo"]
        metallic[y0:y1, x0:x1] = tile["metallic"]
        roughness[y0:y1, x0:x1] = tile["roughness"]
        normal[y0:y1, x0:x1] = tile["normal"]
        emissive[y0:y1, x0:x1] = tile["emissive"]

    def _save(name: str, arr: np.ndarray, gray: bool = False) -> pathlib.Path:
        p = out_dir / f"{species_id}_{name}.png"
        if gray:
            arr = np.repeat(arr[..., None], 3, axis=-1)
        u8 = np.clip(arr * 255.0 + 0.5, 0, 255).astype(np.uint8)
        Image.fromarray(u8, mode="RGB").save(p, format="PNG", optimize=True, compress_level=9)
        return p

    return {
        "albedo": _save("albedo", albedo),
        "metallic": _save("metallic", metallic, gray=True),
        "roughness": _save("roughness", roughness, gray=True),
        "normal": _save("normal", normal),
        "emissive": _save("emissive", emissive),
    }


# ---------------------------------------------------------------------------
# UV & Curved Sculpting BMesh Helpers
# ---------------------------------------------------------------------------

def tile_uv(zone: str, u: float, v: float, clamp: bool = True) -> Tuple[float, float]:
    if clamp:
        u = max(0.0, min(1.0, u))
        v = max(0.0, min(1.0, v))
    else:
        u %= 1.0
        v %= 1.0
    col, row_pil = ZONES[zone]
    row_uv = (TILE_GRID - 1) - row_pil
    u0 = col * TILE_UV + TILE_PAD
    u1 = (col + 1) * TILE_UV - TILE_PAD
    v0 = row_uv * TILE_UV + TILE_PAD
    v1 = (row_uv + 1) * TILE_UV - TILE_PAD
    return (u0 + u * (u1 - u0), v0 + v * (v1 - v0))


def _uv_layer(bm: bmesh.types.BMesh):
    layer = bm.loops.layers.uv.get("UVMap")
    return layer if layer is not None else bm.loops.layers.uv.new("UVMap")


def _box_uv(bm: bmesh.types.BMesh, faces: Sequence[bmesh.types.BMFace], zone: str, scale: float = 2.2):
    uv_l = _uv_layer(bm)
    for f in faces:
        n = f.normal
        ax, ay, az = abs(n.x), abs(n.y), abs(n.z)
        for lp in f.loops:
            co = lp.vert.co
            if az >= ax and az >= ay:
                lu, lv = co.x * scale + 0.5, co.y * scale + 0.5
            elif ax >= ay:
                lu, lv = co.y * scale + 0.5, co.z * scale + 0.5
            else:
                lu, lv = co.x * scale + 0.5, co.z * scale + 0.5
            lu = abs((lu % 2.0) - 1.0)
            lv = abs((lv % 2.0) - 1.0)
            lp[uv_l].uv = tile_uv(zone, lu, lv)


def _parallel_frames(pts: Sequence[Vector]) -> List[Tuple[Vector, Vector, Vector]]:
    n = len(pts)
    tangents: List[Vector] = []
    for i in range(n):
        t = (pts[1] - pts[0]) if i == 0 else ((pts[-1] - pts[-2]) if i == n - 1 else (pts[i + 1] - pts[i - 1]))
        tangents.append(t.normalized() if t.length > 1e-6 else Vector((0, 0, 1)))
    t0 = tangents[0]
    ref = Vector((0, 1, 0)) if abs(t0.y) < 0.85 else Vector((1, 0, 0))
    norm = t0.cross(ref).normalized()
    binorm = t0.cross(norm).normalized()
    frames = [(t0, norm, binorm)]
    for i in range(1, n):
        ti = tangents[i]
        axis = frames[-1][0].cross(ti)
        if axis.length > 1e-6:
            ang = math.acos(max(-1.0, min(1.0, frames[-1][0].dot(ti))))
            rot = Matrix.Rotation(ang, 3, axis.normalized())
            norm = (rot @ norm).normalized()
            binorm = ti.cross(norm).normalized()
        frames.append((ti, norm, binorm))
    return frames


def add_loft(
    bm: bmesh.types.BMesh,
    rings: Sequence[Sequence[Vector]],
    zone: str,
    close_u: bool = True,
    cap_bottom: bool = True,
    cap_top: bool = True,
    smooth: bool = True,
    uv_scale_u: float = 1.0,
    uv_scale_v: float = 1.0,
) -> List[bmesh.types.BMFace]:
    uv_l = _uv_layer(bm)
    nr, ns = len(rings), len(rings[0])
    verts = [[bm.verts.new(p) for p in r] for r in rings]
    faces: List[bmesh.types.BMFace] = []
    cols = ns if close_u else (ns - 1)
    for r in range(nr - 1):
        v0 = (r / max(nr - 1, 1)) * uv_scale_v
        v1 = ((r + 1) / max(nr - 1, 1)) * uv_scale_v
        v0m = abs((v0 % 2.0) - 1.0) if uv_scale_v > 1.0 else v0
        v1m = abs((v1 % 2.0) - 1.0) if uv_scale_v > 1.0 else v1
        for s in range(cols):
            sn = (s + 1) % ns
            u0 = (s / max(cols, 1)) * uv_scale_u
            u1 = ((s + 1) / max(cols, 1)) * uv_scale_u
            u0m = abs((u0 % 2.0) - 1.0) if uv_scale_u > 1.0 else u0
            u1m = abs((u1 % 2.0) - 1.0) if uv_scale_u > 1.0 else u1
            try:
                f = bm.faces.new((verts[r][s], verts[r][sn], verts[r + 1][sn], verts[r + 1][s]))
                f.smooth = smooth
                for lp, uv in zip(f.loops, [tile_uv(zone, u0m, v0m), tile_uv(zone, u1m, v0m),
                                             tile_uv(zone, u1m, v1m), tile_uv(zone, u0m, v1m)]):
                    lp[uv_l].uv = uv
                faces.append(f)
            except ValueError:
                pass
    if close_u and cap_bottom and ns >= 3:
        cv = bm.verts.new(sum(rings[0], Vector((0, 0, 0))) / ns)
        for s in range(ns):
            sn = (s + 1) % ns
            try:
                f = bm.faces.new((verts[0][sn], verts[0][s], cv))
                f.smooth = smooth
                for lp in f.loops:
                    lp[uv_l].uv = tile_uv(zone, 0.5, 0.08)
                faces.append(f)
            except ValueError:
                pass
    if close_u and cap_top and ns >= 3:
        cv = bm.verts.new(sum(rings[-1], Vector((0, 0, 0))) / ns)
        for s in range(ns):
            sn = (s + 1) % ns
            try:
                f = bm.faces.new((verts[-1][s], verts[-1][sn], cv))
                f.smooth = smooth
                for lp in f.loops:
                    lp[uv_l].uv = tile_uv(zone, 0.5, 0.92)
                faces.append(f)
            except ValueError:
                pass
    return faces


def make_ring(
    center: Vector,
    rx: float,
    ry: float,
    sides: int,
    rot_euler: Tuple[float, float, float] = (0.0, 0.0, 0.0),
    sq_power: float = 1.0,
    wave_amp: float = 0.0,
    wave_freq: int = 0,
    front_pinch: float = 0.0,
) -> List[Vector]:
    rot = Euler(rot_euler, "XYZ").to_matrix()
    pts: List[Vector] = []
    for i in range(sides):
        ang = (i / sides) * math.tau
        ca, sa = math.cos(ang), math.sin(ang)
        if sq_power != 1.0:
            ca = math.copysign(abs(ca) ** sq_power, ca)
            sa = math.copysign(abs(sa) ** sq_power, sa)
        rm = 1.0 + (wave_amp * math.cos(ang * wave_freq) if wave_freq > 0 else 0.0)
        x, y = ca * rx * rm, sa * ry * rm
        if front_pinch != 0.0 and sa < 0.0:
            x *= (1.0 - front_pinch * (-sa) * 0.25)
            y -= front_pinch * ((-sa) ** 1.5) * ry * 0.22
        pts.append(center + rot @ Vector((x, y, 0.0)))
    return pts


def add_tube(
    bm: bmesh.types.BMesh,
    pts: Sequence[Vector],
    radii: Sequence[Tuple[float, float] | float] | float,
    sides: int,
    zone: str,
    cap_bottom: bool = True,
    cap_top: bool = True,
    sq_power: float = 1.0,
    rib_amp: float = 0.0,
    smooth: bool = True,
    uv_scale_u: float = 1.0,
    uv_scale_v: float = 1.0,
) -> List[bmesh.types.BMFace]:
    frames = _parallel_frames(pts)
    rseq = [float(radii)] * len(pts) if isinstance(radii, (int, float)) else list(radii)
    rings: List[List[Vector]] = []
    for i, (p, (_t, n, b)) in enumerate(zip(pts, frames)):
        rv = rseq[min(i, len(rseq) - 1)]
        rx, ry = (rv, rv) if isinstance(rv, (int, float)) else rv
        if rib_amp != 0.0:
            m = 1.0 + rib_amp * math.sin(i * 2.1)
            rx *= m
            ry *= m
        ring: List[Vector] = []
        for s in range(sides):
            ang = (s / sides) * math.tau
            ca, sa = math.cos(ang), math.sin(ang)
            if sq_power != 1.0:
                ca = math.copysign(abs(ca) ** sq_power, ca)
                sa = math.copysign(abs(sa) ** sq_power, sa)
            ring.append(p + n * (ca * rx) + b * (sa * ry))
        rings.append(ring)
    return add_loft(bm, rings, zone, True, cap_bottom, cap_top, smooth=smooth,
                    uv_scale_u=uv_scale_u, uv_scale_v=uv_scale_v)


def add_sphere(
    bm: bmesh.types.BMesh,
    center: Vector,
    radii: Tuple[float, float, float] | float,
    zone: str,
    segs: int = 14,
    rings: int = 8,
    rot_euler: Tuple[float, float, float] = (0.0, 0.0, 0.0),
    planar_front_uv: bool = False,
    smooth: bool = True,
) -> List[bmesh.types.BMFace]:
    temp = bmesh.new()
    bmesh.ops.create_uvsphere(temp, u_segments=segs, v_segments=rings, radius=1.0)
    rx, ry, rz = (radii, radii, radii) if isinstance(radii, (int, float)) else radii
    rot = Euler(rot_euler, "XYZ").to_matrix()
    for v in temp.verts:
        v.co = center + rot @ Vector((v.co.x * rx, v.co.y * ry, v.co.z * rz))
    uv_l = _uv_layer(bm)
    vmap = {v: bm.verts.new(v.co) for v in temp.verts}
    new_faces = []
    for f in temp.faces:
        nf = bm.faces.new([vmap[v] for v in f.verts])
        nf.smooth = smooth
        if planar_front_uv:
            for lp in nf.loops:
                d = rot.transposed() @ (lp.vert.co - center)
                u = (d.x / max(rx, 1e-4)) * 0.46 + 0.5
                v = (d.z / max(rz, 1e-4)) * 0.46 + 0.5
                lp[uv_l].uv = tile_uv(zone, u, v)
        new_faces.append(nf)
    if not planar_front_uv:
        bm.normal_update()
        _box_uv(bm, new_faces, zone, scale=2.2)
    temp.free()
    return new_faces


def add_bevel_shell(
    bm: bmesh.types.BMesh,
    center: Vector,
    size: Tuple[float, float, float],
    zone: str,
    rot_euler: Tuple[float, float, float] = (0.0, 0.0, 0.0),
    bevel: float = 0.014,
    segs: int = 1,
    taper_top: Tuple[float, float] = (1.0, 1.0),
    arch_y: float = 0.0,
    uv_scale: float = 2.4,
    smooth: bool = True,
) -> List[bmesh.types.BMFace]:
    temp = bmesh.new()
    bmesh.ops.create_cube(temp, size=1.0)
    sx, sy, sz = size
    for v in temp.verts:
        x, y, z = v.co.x * sx, v.co.y * sy, v.co.z * sz
        if z > 0:
            x *= taper_top[0]
            y *= taper_top[1]
        if arch_y != 0.0:
            y -= arch_y * (1.0 - (v.co.x * 2.0) ** 2)
        v.co = Vector((x, y, z))
    if bevel > 0.0:
        bmesh.ops.bevel(temp, geom=list(temp.edges), offset=min(bevel, min(sx, sy, sz) * 0.42),
                        segments=segs, affect='EDGES', clamp_overlap=True, profile=0.58)
    xf = Matrix.Translation(center) @ Euler(rot_euler, "XYZ").to_matrix().to_4x4()
    bmesh.ops.transform(temp, matrix=xf, verts=list(temp.verts))
    vmap = {v: bm.verts.new(v.co) for v in temp.verts}
    new_faces = []
    for f in temp.faces:
        nf = bm.faces.new([vmap[v] for v in f.verts])
        nf.smooth = smooth
        new_faces.append(nf)
    bm.normal_update()
    _box_uv(bm, new_faces, zone, scale=uv_scale)
    temp.free()
    return new_faces


def add_prism_spike(
    bm: bmesh.types.BMesh,
    base: Vector,
    tip: Vector,
    rx: float,
    ry: float,
    zone: str,
    sides: int = 6,
    mid_bulge: float = 1.15,
    smooth: bool = False,
) -> List[bmesh.types.BMFace]:
    d = tip - base
    if d.length < 1e-5:
        return []
    mid = base.lerp(tip, 0.34)
    pts = [base, mid, tip]
    radii = [(rx, ry), (rx * mid_bulge, ry * mid_bulge), (rx * 0.06, ry * 0.06)]
    return add_tube(bm, pts, radii, sides, zone, cap_bottom=True, cap_top=True, smooth=smooth)


def add_curved_petal(
    bm: bmesh.types.BMesh,
    base: Vector,
    azimuth: float,
    tilt_out: float,
    length: float,
    width: float,
    thick: float,
    zone: str,
    curl: float = 0.16,
    steps: int = 5,
) -> List[bmesh.types.BMFace]:
    ca, sa = math.cos(azimuth), math.sin(azimuth)
    fwd = Vector((ca, sa, 0.0))
    right = Vector((-sa, ca, 0.0))
    rings: List[List[Vector]] = []
    for i in range(steps):
        t = i / (steps - 1)
        w = width * math.sin(math.pow(max(0.02, t), 0.65) * math.pi)
        w = max(w, width * 0.14 if i < steps - 1 else width * 0.06)
        th = thick * (1.0 - t * 0.65)
        r_out = math.sin(tilt_out) * length * t + curl * (t * t) * length
        z_up = math.cos(tilt_out) * length * t - curl * 0.28 * (t * t) * length
        c = base + fwd * r_out + Vector((0, 0, z_up))
        out_n = (fwd * math.cos(tilt_out) - Vector((0, 0, math.sin(tilt_out)))).normalized()
        pts = [
            c - right * w - out_n * (th * 0.45),
            c + out_n * th,
            c + right * w - out_n * (th * 0.45),
            c - out_n * (th * 0.85),
        ]
        rings.append(pts)
    return add_loft(bm, rings, zone, True, cap_bottom=True, cap_top=True, smooth=True)


def add_bezier_pts(p0: Vector, p1: Vector, p2: Vector, p3: Vector, n: int) -> List[Vector]:
    out: List[Vector] = []
    for i in range(n):
        t = i / max(n - 1, 1)
        it = 1.0 - t
        out.append(p0 * (it ** 3) + p1 * (3 * it * it * t) + p2 * (3 * it * t * t) + p3 * (t ** 3))
    return out


def add_ring_torus(
    bm: bmesh.types.BMesh,
    center: Vector,
    major_r: float,
    minor_r: float,
    major_segs: int,
    minor_segs: int,
    zone: str,
    rot_euler: Tuple[float, float, float] = (0.0, 0.0, 0.0),
) -> List[bmesh.types.BMFace]:
    rot = Euler(rot_euler, "XYZ").to_matrix()
    rings: List[List[Vector]] = []
    for i in range(major_segs + 1):
        a = (i / major_segs) * math.tau
        ca, sa = math.cos(a), math.sin(a)
        radial = Vector((ca, sa, 0.0))
        ring = []
        for j in range(minor_segs):
            b = (j / minor_segs) * math.tau
            pt = radial * (major_r + minor_r * math.cos(b)) + Vector((0, 0, minor_r * math.sin(b)))
            ring.append(center + rot @ pt)
        rings.append(ring)
    return add_loft(bm, rings, zone, True, cap_bottom=False, cap_top=False, smooth=True)


def add_blade_wing(
    bm: bmesh.types.BMesh,
    root: Vector,
    direction: Vector,
    length: float,
    width: float,
    thick: float,
    zone_spine: str,
    zone_edge: str,
    sweep_up: float = 0.22,
) -> None:
    d = direction.normalized()
    up = Vector((0, 0, 1))
    side = d.cross(up)
    if side.length < 1e-4:
        side = Vector((0, 1, 0))
    side.normalize()
    ortho_up = side.cross(d).normalized()
    steps = 6
    rings = []
    for i in range(steps):
        t = i / (steps - 1)
        curve = sweep_up * (t ** 2) * length
        c = root + d * (length * t) + ortho_up * curve
        w = width * (1.0 - 0.16 * t) if i < steps - 1 else width * 0.18
        if i == steps - 1:
            c += d * (width * 0.65) + ortho_up * (width * 0.35)
        th = thick * (1.0 - 0.65 * t)
        rings.append([
            c - ortho_up * w,
            c + side * th,
            c + ortho_up * (w * 0.65),
            c - side * th,
        ])
    add_loft(bm, rings, zone_edge, True, cap_bottom=True, cap_top=True, smooth=False)
    # Spine bracket along upper edge
    sp_pts = [root + d * (length * t) + ortho_up * (sweep_up * (t ** 2) * length + width * 0.56)
              for t in [0.0, 0.25, 0.50, 0.72]]
    add_tube(bm, sp_pts, [thick * 1.45, thick * 1.25, thick * 1.0, thick * 0.7], 6, zone_spine, smooth=False)


# ---------------------------------------------------------------------------
# Species 1: slime_sprout (Terra Nova — Lotus Ceramic Slime Quadruped)
# ---------------------------------------------------------------------------

def _add_armored_fist(bm: bmesh.types.BMesh, center: Vector, scale: float, sx: float, zone_palm: str, zone_knuckle: str):
    add_bevel_shell(bm, center, (0.14 * scale, 0.16 * scale, 0.16 * scale), zone_palm,
                    rot_euler=(0.0, sx * -0.18, 0.0), bevel=0.028 * scale)
    for fi in range(4):
        fy = (-0.052 + fi * 0.035) * scale
        k0 = center + Vector((sx * 0.04 * scale, fy, -0.065 * scale))
        k1 = center + Vector((sx * 0.01 * scale, fy, -0.125 * scale))
        k2 = center + Vector((sx * -0.04 * scale, fy, -0.105 * scale))
        add_tube(bm, [k0, k1, k2], [0.024 * scale, 0.022 * scale, 0.016 * scale], 6, zone_knuckle)
    # Thumb curled across front
    t0 = center + Vector((sx * -0.04 * scale, -0.075 * scale, -0.015 * scale))
    t1 = center + Vector((sx * 0.02 * scale, -0.095 * scale, -0.065 * scale))
    add_tube(bm, [t0, t1], [0.026 * scale, 0.020 * scale], 6, zone_knuckle)


def build_slime_sprout(bm: bmesh.types.BMesh):
    # Pear-shaped teal stoneware body (smooth 24-seg loft, z: 0.31 .. 1.00)
    profile = [
        (0.31, 0.08, 0.08),
        (0.35, 0.23, 0.22),
        (0.42, 0.32, 0.31),
        (0.51, 0.365, 0.345),
        (0.60, 0.355, 0.335),
        (0.70, 0.305, 0.285),
        (0.80, 0.235, 0.222),
        (0.89, 0.175, 0.168),
        (0.97, 0.130, 0.124),
    ]
    rings = [make_ring(Vector((0, 0.01, z)), rx, ry, 24, front_pinch=0.04) for z, rx, ry in profile]
    add_loft(bm, rings, "MAIN", True, True, True, smooth=True, uv_scale_u=2.0, uv_scale_v=1.5)

    # Ornate layered golden lotus ruff collar + draped front/back baroque scroll bibs
    add_ring_torus(bm, Vector((0, 0.0, 0.875)), 0.186, 0.036, 24, 8, "TRIM_GOLD")
    add_ring_torus(bm, Vector((0, 0.0, 0.905)), 0.172, 0.022, 24, 6, "TRIM_GOLD")
    for k in range(12):
        az = (k / 12.0) * math.tau
        # Upper upturned cupped golden lotus petals
        add_curved_petal(bm, Vector((math.cos(az) * 0.165, math.sin(az) * 0.165, 0.885)),
                         az, tilt_out=0.56, length=0.145, width=0.068, thick=0.019, zone="TRIM_GOLD", curl=0.20, steps=6)
        # Lower draped scalloped baroque bib hugging upper chest
        bib_len = 0.205 if math.sin(az) < -0.25 else (0.145 if math.sin(az) > 0.35 else 0.115)
        add_curved_petal(bm, Vector((math.cos(az) * 0.192, math.sin(az) * 0.192, 0.862)),
                         az, tilt_out=2.30, length=bib_len, width=0.072, thick=0.020, zone="TRIM_GOLD", curl=-0.12, steps=5)

    # Serene teal alien head nestled smoothly in the lotus collar
    add_sphere(bm, Vector((0, -0.015, 1.032)), (0.112, 0.112, 0.110), "VISOR_FACE", segs=18, rings=12, planar_front_uv=True)
    for sx in (-1.0, 1.0):
        add_sphere(bm, Vector((sx * 0.044, -0.109, 1.044)), (0.022, 0.012, 0.010), "DARK_RECESS", segs=10, rings=6,
                   rot_euler=(0.0, sx * -0.26, sx * 0.28))
        add_tube(bm, [
            Vector((sx * 0.015, -0.114, 1.070)),
            Vector((sx * 0.048, -0.112, 1.066)),
            Vector((sx * 0.079, -0.092, 1.056)),
        ], [0.011, 0.014, 0.008], 6, "MAIN")
    add_prism_spike(bm, Vector((0, -0.112, 1.048)), Vector((0, -0.130, 1.016)), 0.014, 0.012, "MAIN", sides=6, smooth=True)
    add_prism_spike(bm, Vector((0, -0.102, 1.076)), Vector((0, -0.124, 1.093)), 0.013, 0.009, "GLOW_MAIN", sides=4, smooth=False)

    # Sculpted blooming pale-stone lotus crown (13 thick overlapping leaf-petals with molded golden crest tips, NO floating balls!)
    petal_tiers = [
        (3, 1.115, 0.28, 0.235, 0.068, 0.032, 0.16),
        (5, 1.105, 0.62, 0.228, 0.066, 0.056, 0.04),
        (5, 1.085, 0.98, 0.215, 0.062, 0.076, 0.34),
    ]
    for n_pet, z_b, tilt, plen, pwid, r_off, ph in petal_tiers:
        for k in range(n_pet):
            az = ((k / n_pet) * math.tau) + ph - math.pi * 0.06
            # Fan gently upward and backward like Concepts/slime_sprout_3d_ref.jpg
            if math.sin(az) < -0.55:
                az = az * 0.55 + math.pi * 0.5
            base = Vector((math.cos(az) * r_off, math.sin(az) * r_off + 0.025, z_b))
            add_curved_petal(bm, base, az, tilt_out=tilt, length=plen, width=pwid, thick=0.028,
                             zone="SECONDARY", curl=0.14, steps=7)
            # Molded golden tip cap flush along the upper edge of the petal
            r_mid = math.sin(tilt) * plen * 0.72 + 0.08 * plen
            z_mid = math.cos(tilt) * plen * 0.72
            r_tip = math.sin(tilt) * plen * 0.98 + 0.14 * plen
            z_tip = math.cos(tilt) * plen * 0.98 - 0.03 * plen
            p_mid = base + Vector((math.cos(az) * r_mid, math.sin(az) * r_mid, z_mid))
            p_tip = base + Vector((math.cos(az) * r_tip, math.sin(az) * r_tip, z_tip))
            add_prism_spike(bm, p_mid, p_tip, pwid * 0.42, 0.022, "TRIM_GOLD", sides=6, mid_bulge=1.08, smooth=True)

    # Four gnarled bark/stone quadrupedal legs sculpted thicker & rooted at Z=0.0
    leg_specs = [
        (-0.22, -0.16, -0.05, -0.04),
        ( 0.22, -0.16,  0.05, -0.04),
        (-0.23,  0.17, -0.06,  0.05),
        ( 0.23,  0.17,  0.06,  0.05),
    ]
    for lx, ly, ox, oy in leg_specs:
        is_back = ly > 0
        knee_y = ly + (0.095 if is_back else -0.045)
        pts = add_bezier_pts(
            Vector((lx * 0.90, ly * 0.88, 0.58)),
            Vector((lx + ox * 0.65, ly + (0.04 if is_back else -0.03), 0.42)),
            Vector((lx + ox * 0.95, knee_y, 0.24)),
            Vector((lx + ox * 0.85, ly + (0.02 if is_back else -0.04), 0.035)),
            9,
        )
        rads = [
            (0.125, 0.135), (0.118, 0.125), (0.105, 0.114), (0.098, 0.104),
            (0.092, 0.096), (0.082, 0.086), (0.072, 0.075), (0.070, 0.074), (0.082, 0.086),
        ]
        add_tube(bm, pts, rads, 14, "ORGANIC", rib_amp=0.14, uv_scale_v=2.0)
        add_sphere(bm, pts[1], (0.126, 0.134, 0.092), "ORGANIC", segs=12, rings=7)
        add_sphere(bm, pts[4], (0.094, 0.098, 0.078), "ORGANIC", segs=10, rings=6)
        foot = pts[-1]
        for ta in (-0.46, 0.0, 0.46):
            td = Vector((math.sin(ta) * 0.9, -math.cos(ta), 0.0))
            add_tube(bm, [
                Vector((foot.x, foot.y, 0.056)),
                Vector((foot.x, foot.y, 0.030)) + td * 0.068,
                Vector((foot.x, foot.y, 0.015)) + td * 0.125,
            ], [(0.038, 0.035), (0.030, 0.027), (0.014, 0.012)], 8, "HORN_CLAW")


# ---------------------------------------------------------------------------
# Species 2: tide_weaver (Vael-Mora — Pearl Nautilus Guardian w/ Coral Tentacles)
# ---------------------------------------------------------------------------

def build_tide_weaver(bm: bmesh.types.BMesh):
    # Solid closed coiled pearlescent nautilus shell behind head (tight spiral, golden radial ribs)
    shell_center = Vector((-0.02, 0.21, 1.56))
    sh_pts: List[Vector] = []
    sh_rad: List[Tuple[float, float]] = []
    n_sh = 28
    for i in range(n_sh):
        t = i / (n_sh - 1)
        theta = t * math.tau * 1.72 - 1.15
        r_sp = 0.032 + 0.305 * (t ** 1.06)
        cx = shell_center.x + math.cos(theta) * r_sp * 1.04
        cz = shell_center.z + math.sin(theta) * r_sp * 1.00
        cy = shell_center.y + 0.05 - 0.04 * t
        sh_pts.append(Vector((cx, cy, cz)))
        tube_r = 0.040 + 0.168 * (t ** 1.06)
        sh_rad.append((tube_r * 0.80, tube_r * 1.02))
    add_tube(bm, sh_pts, sh_rad, 12, "SECONDARY", rib_amp=0.06, uv_scale_u=1.6, uv_scale_v=3.2)
    # Central nautilus umbilicus spiral boss filling the inner gap cleanly
    add_sphere(bm, shell_center + Vector((0, 0.02, 0)), (0.14, 0.11, 0.14), "SECONDARY", segs=12, rings=7)
    add_ring_torus(bm, shell_center + Vector((0, -0.05, 0)), 0.075, 0.020, 12, 5, "TRIM_GOLD", rot_euler=(math.pi * 0.5, 0, 0))
    # Sculpted golden radial suture ribs hugging the outer whorl
    for i in range(10, n_sh - 1, 3):
        p = sh_pts[i]
        rx, rz = sh_rad[i]
        add_ring_torus(bm, p, rx * 0.94, 0.015 + 0.010 * (i / n_sh), 10, 5, "TRIM_GOLD",
                       rot_euler=(0.0, math.pi * 0.5, math.atan2(p.z - shell_center.z, p.x - shell_center.x)))
    # Shell collar mounting yoke
    add_bevel_shell(bm, Vector((0.0, 0.14, 1.38)), (0.48, 0.22, 0.32), "TRIM_GOLD", bevel=0.035, taper_top=(1.15, 0.9))

    # Sculpted pearl cuirass torso (z: 0.72 .. 1.44)
    torso_prof = [
        (0.72, 0.24, 0.18, 0.0),
        (0.84, 0.21, 0.16, 0.02),
        (0.96, 0.18, 0.145, 0.0),
        (1.08, 0.20, 0.16, 0.0),
        (1.22, 0.26, 0.185, 0.08),
        (1.34, 0.28, 0.19, 0.05),
        (1.42, 0.16, 0.14, 0.0),
    ]
    t_rings = [make_ring(Vector((0, 0, z)), rx, ry, 16, front_pinch=fp) for z, rx, ry, fp in torso_prof]
    add_loft(bm, t_rings, "MAIN", True, True, True, smooth=True)

    for sx in (-1.0, 1.0):
        add_sphere(bm, Vector((sx * 0.105, -0.135, 1.24)), (0.105, 0.075, 0.088), "MAIN", segs=10, rings=7)
        add_ring_torus(bm, Vector((sx * 0.105, -0.155, 1.24)), 0.078, 0.012, 10, 5, "TRIM_GOLD", rot_euler=(math.pi * 0.45, 0, sx * -0.25))
    add_bevel_shell(bm, Vector((0, -0.165, 1.12)), (0.11, 0.05, 0.20), "VEIN_ARMOR", bevel=0.016, taper_top=(1.2, 0.9))
    for k, z_r in enumerate((0.90, 0.98, 1.06)):
        add_ring_torus(bm, Vector((0, -0.01, z_r)), 0.175 + k * 0.012, 0.015, 14, 5, "TRIM_GOLD", rot_euler=(0.06, 0, 0))
    add_sphere(bm, Vector((0, -0.192, 1.18)), (0.028, 0.016, 0.038), "GLOW_MAIN", segs=8, rings=5)

    # Armored gorget & sculpted pearl mask head
    add_ring_torus(bm, Vector((0, 0.0, 1.43)), 0.162, 0.038, 16, 6, "MAIN")
    add_ring_torus(bm, Vector((0, -0.01, 1.46)), 0.142, 0.018, 14, 5, "TRIM_GOLD")
    add_sphere(bm, Vector((0, -0.02, 1.585)), (0.100, 0.110, 0.128), "VISOR_FACE", segs=16, rings=10)
    for sx in (-1.0, 1.0):
        add_sphere(bm, Vector((sx * 0.036, -0.114, 1.595)), (0.019, 0.010, 0.010), "DARK_RECESS", segs=8, rings=5)
        add_tube(bm, [Vector((sx * 0.018, -0.118, 1.622)), Vector((sx * 0.056, -0.102, 1.635)), Vector((sx * 0.084, -0.056, 1.655))],
                 [0.010, 0.012, 0.008], 6, "TRIM_GOLD")
    add_prism_spike(bm, Vector((0, -0.112, 1.62)), Vector((0, -0.102, 1.72)), 0.020, 0.015, "TRIM_GOLD", sides=4, smooth=False)

    # Hip pearl armor shell flares
    for sx in (-1.0, 1.0):
        add_bevel_shell(bm, Vector((sx * 0.22, 0.0, 0.80)), (0.15, 0.28, 0.24), "MAIN",
                        rot_euler=(0.0, sx * -0.22, 0.0), bevel=0.032, taper_top=(0.8, 0.85))
        add_ring_torus(bm, Vector((sx * 0.19, 0.0, 0.72)), 0.11, 0.022, 12, 5, "TRIM_GOLD", rot_euler=(0.25, sx * 0.35, 0.0))

    # Neutral A-pose armored pearl arms + sculpted hands
    for sx in (-1.0, 1.0):
        sh = Vector((sx * 0.30, 0.0, 1.32))
        add_sphere(bm, sh, (0.115, 0.115, 0.105), "MAIN", segs=10, rings=7)
        add_ring_torus(bm, sh + Vector((sx * 0.02, 0, -0.02)), 0.095, 0.015, 10, 5, "TRIM_GOLD", rot_euler=(0.0, math.pi * 0.38 * sx, 0.0))
        el = Vector((sx * 0.44, 0.02, 1.08))
        wr = Vector((sx * 0.54, -0.03, 0.85))
        add_tube(bm, [sh, el], [(0.068, 0.068), (0.056, 0.056)], 10, "MAIN")
        add_sphere(bm, el, 0.054, "TRIM_GOLD", segs=8, rings=5)
        add_tube(bm, [el, wr], [(0.056, 0.052), (0.044, 0.040)], 10, "MAIN")
        add_ring_torus(bm, wr, 0.044, 0.012, 10, 5, "TRIM_GOLD", rot_euler=(0.2, sx * -0.42, 0))
        palm = wr + Vector((sx * 0.03, -0.01, -0.055))
        add_bevel_shell(bm, palm, (0.065, 0.040, 0.088), "MAIN", rot_euler=(0.0, sx * -0.35, 0.0), bevel=0.015)
        for fi in range(4):
            fy = -0.022 + fi * 0.015
            add_tube(bm, [palm + Vector((sx * 0.02, fy, -0.038)), palm + Vector((sx * 0.035, fy, -0.095))],
                     [0.011, 0.008], 5, "MAIN")

    # 6 smooth curling coral-terracotta tentacle legs with raised cream sucker rows grounded flat at Z=0.0
    tent_defs = [
        (-0.18, -0.04, -0.44, -0.28, 0.132),
        ( 0.18, -0.04,  0.44, -0.28, 0.132),
        (-0.24,  0.10, -0.60,  0.18, 0.116),
        ( 0.24,  0.10,  0.60,  0.18, 0.116),
        (-0.10,  0.16, -0.28,  0.46, 0.106),
        ( 0.10,  0.16,  0.28,  0.46, 0.106),
    ]
    for sx, sy, ex, ey, r0 in tent_defs:
        pts = add_bezier_pts(
            Vector((sx, sy, 0.72)),
            Vector((sx * 1.15, sy + (ey - sy) * 0.28, 0.34)),
            Vector((ex * 0.86, sy + (ey - sy) * 0.82, 0.02)),
            Vector((ex * 1.09, ey + (ey - sy) * 0.14, 0.21)),
            10,
        )
        rads = [r0 * (1.0 - 0.84 * (i / 9.0) ** 1.25) for i in range(10)]
        add_tube(bm, pts, rads, 10, "ORGANIC", rib_amp=0.05, uv_scale_v=2.2)
        for si in range(3, 8):
            cp = pts[si]
            out_dir = Vector((ex, ey, -0.28)).normalized()
            add_sphere(bm, cp + out_dir * (rads[si] * 0.84), rads[si] * 0.29, "ACCENT_A", segs=5, rings=3)


# ---------------------------------------------------------------------------
# Species 3: vaelmora_glass_hydra (Vael-Mora Boss — 3-Headed Coiled Opal Hydra)
# ---------------------------------------------------------------------------

def _add_dragon_head(bm: bmesh.types.BMesh, base: Vector, forward: Vector, up_hint: Vector, scale: float):
    fwd = forward.normalized()
    right = fwd.cross(up_hint).normalized()
    up = right.cross(fwd).normalized()
    def _w(lx, ly, lz):
        return base + right * (lx * scale) + fwd * (ly * scale) + up * (lz * scale)

    prof = [
        (0.00, 0.165, 0.155, 0.02),
        (0.14, 0.175, 0.155, 0.03),
        (0.32, 0.130, 0.110, 0.01),
        (0.50, 0.095, 0.072, -0.01),
        (0.64, 0.056, 0.044, -0.02),
    ]
    rings = []
    for ly, rx, rz, dz in prof:
        c = _w(0.0, ly, dz)
        rings.append([c + right * (math.cos(s / 12.0 * math.tau) * rx * scale) + up * (math.sin(s / 12.0 * math.tau) * rz * scale) for s in range(12)])
    add_loft(bm, rings, "MAIN", True, True, True, smooth=True)

    # Lower jaw + nostrils + fangs
    j_pts = [_w(0.0, 0.05, -0.09), _w(0.0, 0.30, -0.112), _w(0.0, 0.54, -0.090)]
    add_tube(bm, j_pts, [0.108 * scale, 0.074 * scale, 0.036 * scale], 8, "SECONDARY")
    for sx in (-1.0, 1.0):
        add_sphere(bm, _w(sx * 0.110, 0.23, 0.082), 0.028 * scale, "GLOW_ALT", segs=8, rings=5)
        add_sphere(bm, _w(sx * 0.044, 0.56, 0.032), 0.016 * scale, "DARK_RECESS", segs=6, rings=4)
        # Double sweeping golden horns
        h_pts = add_bezier_pts(_w(sx * 0.10, 0.08, 0.12), _w(sx * 0.20, -0.06, 0.24),
                               _w(sx * 0.26, -0.22, 0.34), _w(sx * 0.22, -0.34, 0.44), 6)
        add_tube(bm, h_pts, [0.042 * scale, 0.034 * scale, 0.026 * scale, 0.019 * scale, 0.012 * scale, 0.006 * scale], 7, "HORN_CLAW")
        # Teal crystal cheek frills (3 fanned spines per side)
        for fi, (oy, oz, tx, ty, tz) in enumerate((
            (0.05, 0.02, 0.30, -0.16, 0.12),
            (0.02, -0.04, 0.26, -0.15, -0.02),
            (-0.02, -0.09, 0.21, -0.14, -0.10),
        )):
            add_prism_spike(bm, _w(sx * 0.14, oy, oz), _w(sx * tx, ty, tz),
                            0.034 * scale, 0.012 * scale, "ORGANIC", sides=4, smooth=False)
        for fx_y in (0.40, 0.50):
            add_prism_spike(bm, _w(sx * 0.048, fx_y, -0.025), _w(sx * 0.048, fx_y, -0.092),
                            0.011 * scale, 0.011 * scale, "METAL_LIGHT", sides=4, smooth=False)

    # Ornate golden dragon crown + central teal gem
    add_prism_spike(bm, _w(0.0, 0.12, 0.14), _w(0.0, -0.02, 0.40), 0.046 * scale, 0.026 * scale, "TRIM_GOLD", sides=4, smooth=False)
    for sx in (-1.0, 1.0):
        add_prism_spike(bm, _w(sx * 0.06, 0.14, 0.13), _w(sx * 0.11, 0.05, 0.28), 0.028 * scale, 0.016 * scale, "TRIM_GOLD", sides=4, smooth=False)
    add_sphere(bm, _w(0.0, 0.18, 0.172), (0.030 * scale, 0.020 * scale, 0.040 * scale), "GLOW_MAIN", segs=6, rings=4)


def build_vaelmora_glass_hydra(bm: bmesh.types.BMesh):
    # Smoother high-detail figure-S coiled opal serpentine body resting on Z=0.0
    coil_pts: List[Vector] = []
    coil_rads: List[Tuple[float, float]] = []
    n_c = 42
    for i in range(n_c):
        t = i / (n_c - 1)
        ang = t * math.tau * 1.18 + 0.55
        r_x = 0.88 - 0.18 * t
        r_y = 0.70 - 0.14 * t
        x = math.cos(ang) * r_x * (0.9 + 0.22 * math.sin(t * 3.0))
        y = math.sin(ang) * r_y + 0.16
        rad = 0.075 + 0.27 * math.sin(min(1.0, t * 1.15) * math.pi * 0.55)
        if t > 0.78:
            lift = ((t - 0.78) / 0.22) ** 1.35 * 0.72
            z = rad * 0.90 + lift
            x *= (1.0 - (t - 0.78) * 2.8)
            y -= (t - 0.78) * 0.8
        else:
            z = rad * 0.86
        coil_pts.append(Vector((x, y, z)))
        coil_rads.append((rad * 1.05, rad * 0.92))
    add_tube(bm, coil_pts, coil_rads, 18, "MAIN", rib_amp=0.045, uv_scale_u=1.6, uv_scale_v=4.2)

    # Tall translucent teal crystal dorsal fin crest running continuously along coil
    for i in range(2, 30, 2):
        p = coil_pts[i]
        r = coil_rads[i][1]
        out_n = Vector((p.x, p.y - 0.16, 0.2)).normalized()
        add_prism_spike(bm, p + Vector((0, 0, r * 0.65)),
                        p + Vector((0, 0, r * 2.25)) + out_n * 0.18,
                        0.095, 0.022, "ORGANIC", sides=4, smooth=False)
        add_sphere(bm, p + Vector((0, 0, r * 0.82)), (0.048, 0.036, 0.032), "TRIM_GOLD", segs=6, rings=4)

    # Contoured scalloped golden pectoral collar armor wrapping base of all 3 necks
    chest = Vector((0.0, -0.18, 0.88))
    add_sphere(bm, chest, (0.58, 0.45, 0.48), "MAIN", segs=18, rings=12)
    add_ring_torus(bm, Vector((0.0, -0.22, 0.92)), 0.49, 0.058, 22, 8, "TRIM_GOLD", rot_euler=(0.35, 0, 0))
    add_bevel_shell(bm, Vector((0.0, -0.52, 0.92)), (0.54, 0.22, 0.46), "TRIM_GOLD",
                    rot_euler=(0.24, 0.0, 0.0), bevel=0.048, taper_top=(1.28, 0.85))
    add_sphere(bm, Vector((0.0, -0.63, 0.96)), (0.075, 0.045, 0.105), "GLOW_MAIN", segs=8, rings=6)

    # Three gracefully staggered S-curved necks + continuous dorsal crystal fin crests
    necks = [
        ( 0.00, -0.32, 2.52,  0.00, -0.50, 1.72,  0.00, -0.16, 1.00), # center (furthest forward & tallest)
        (-0.88, -0.02, 2.08, -0.64, -0.26, 1.48,  0.42, -0.12, 0.90), # left (splayed out & back)
        ( 0.88, -0.02, 2.02,  0.64, -0.24, 1.42, -0.42, -0.10, 0.90), # right (splayed out & back)
    ]
    for ex, ey, ez, mx, my, mz, yaw, pitch, hsc in necks:
        p0 = chest + Vector((ex * 0.34, -0.12, 0.14))
        p1 = Vector((mx * 1.18, my - 0.18, mz - 0.12))
        p2 = Vector((ex * 0.92, ey + 0.26, ez - 0.24))
        p3 = Vector((ex, ey, ez))
        n_pts = add_bezier_pts(p0, p1, p2, p3, 18)
        n_rads = [(0.245 * hsc * (1.0 - 0.42 * (i / 17.0)), 0.215 * hsc * (1.0 - 0.38 * (i / 17.0))) for i in range(18)]
        add_tube(bm, n_pts, n_rads, 14, "MAIN", rib_amp=0.055, uv_scale_u=1.6, uv_scale_v=2.8)
        add_ring_torus(bm, n_pts[3], 0.22 * hsc, 0.032 * hsc, 14, 6, "TRIM_GOLD", rot_euler=(0.5, yaw * 0.3, 0))
        for i in range(2, 16, 2):
            p = n_pts[i]
            back_dir = Vector((math.sin(yaw) * -0.24, 0.94, 0.32)).normalized()
            add_prism_spike(bm, p + back_dir * (n_rads[i][1] * 0.58),
                            p + back_dir * (n_rads[i][1] * 2.25 + 0.13 * hsc),
                            0.072 * hsc, 0.018 * hsc, "ORGANIC", sides=4, smooth=False)
        fwd = (Euler((pitch, 0.0, yaw), "XYZ").to_matrix() @ Vector((0, -1, 0))).normalized()
        _add_dragon_head(bm, p3 + Vector((0, 0.02, 0.0)), fwd, Vector((0, 0, 1)), hsc * 0.96)


# ---------------------------------------------------------------------------
# Species 4: nozero_prism_architect (No-Zero Boss — 4-Armed Marble Sentinel)
# ---------------------------------------------------------------------------

def build_nozero_prism_architect(bm: bmesh.types.BMesh):
    # Integrated dramatic prow-keel white marble torso (NO floating slab!)
    t_prof = [
        (1.06, 0.30, 0.26, 0.22),
        (1.22, 0.46, 0.34, 0.38),
        (1.48, 0.64, 0.44, 0.58),
        (1.76, 0.68, 0.46, 0.62),
        (2.02, 0.52, 0.36, 0.40),
        (2.14, 0.30, 0.25, 0.16),
    ]
    rings = [make_ring(Vector((0, 0, z)), rx, ry, 10, sq_power=0.80, front_pinch=fp) for z, rx, ry, fp in t_prof]
    add_loft(bm, rings, "MAIN", True, True, True, smooth=False)

    # Flush inlaid gold geometric chest chevron framing the protruding marble prow keel
    for sx in (-1.0, 1.0):
        add_tube(bm, [
            Vector((sx * 0.02, -0.52, 1.24)),
            Vector((sx * 0.44, -0.39, 1.66)),
            Vector((sx * 0.02, -0.50, 2.04)),
        ], 0.030, 6, "TRIM_GOLD", smooth=False)
        add_tube(bm, [
            Vector((sx * 0.04, -0.49, 1.44)),
            Vector((sx * 0.26, -0.42, 1.66)),
            Vector((sx * 0.04, -0.49, 1.88)),
        ], 0.018, 6, "TRIM_GOLD", smooth=False)
    add_tube(bm, [Vector((0, -0.54, 1.24)), Vector((0, -0.55, 2.02))], 0.022, 6, "GLOW_MAIN", smooth=False)
    # Flush rear golden spine strut
    add_tube(bm, [Vector((0, 0.44, 1.26)), Vector((0, 0.44, 2.00))], 0.032, 6, "TRIM_GOLD", smooth=False)

    # Stepped circular gold collar well + 3-faced sculpted golden Janus head
    add_ring_torus(bm, Vector((0, 0, 2.13)), 0.265, 0.058, 22, 8, "TRIM_GOLD")
    add_ring_torus(bm, Vector((0, 0, 2.20)), 0.252, 0.034, 22, 6, "SECONDARY")
    for yaw in (0.0, 1.08, -1.08):
        dx, dy = math.sin(yaw) * 0.098, -math.cos(yaw) * 0.098
        add_sphere(bm, Vector((dx, dy, 2.385)), (0.108, 0.108, 0.155), "VISOR_FACE", segs=14, rings=10, rot_euler=(0, 0, yaw))
        fwd = Vector((math.sin(yaw), -math.cos(yaw), 0.0))
        rt = Vector((math.cos(yaw), math.sin(yaw), 0.0))
        for sx in (-1.0, 1.0):
            add_sphere(bm, Vector((dx, dy, 2.405)) + fwd * 0.096 + rt * (sx * 0.036), 0.016, "DARK_RECESS", segs=6, rings=4)
        add_prism_spike(bm, Vector((dx, dy, 2.415)) + fwd * 0.098, Vector((dx, dy, 2.36)) + fwd * 0.132,
                        0.015, 0.014, "TRIM_GOLD", sides=4, smooth=False)
    add_ring_torus(bm, Vector((0, 0, 2.53)), 0.160, 0.028, 16, 6, "TRIM_GOLD")
    for k in range(8):
        az = (k / 8.0) * math.tau
        h_sp = 2.65 if k % 2 == 0 else 2.60
        add_prism_spike(bm, Vector((math.cos(az) * 0.145, math.sin(az) * 0.145, 2.53)),
                        Vector((math.cos(az) * 0.155, math.sin(az) * 0.155, h_sp)),
                        0.032, 0.020, "TRIM_GOLD", sides=4, smooth=False)

    # Pelvis / waist segment
    add_bevel_shell(bm, Vector((0, 0, 0.96)), (0.58, 0.38, 0.25), "SECONDARY", bevel=0.042, taper_top=(1.15, 1.05))
    add_bevel_shell(bm, Vector((0, -0.15, 0.92)), (0.20, 0.18, 0.29), "TRIM_GOLD", bevel=0.032, taper_top=(1.2, 1.0))

    # 2 massive upper arms + 2 lower arms WITH articulated clenched armored fists & joint discs
    for sx in (-1.0, 1.0):
        sh = Vector((sx * 0.72, 0.0, 1.84))
        add_bevel_shell(bm, sh, (0.38, 0.40, 0.38), "MAIN", rot_euler=(0, sx * 0.24, 0), bevel=0.055, taper_top=(0.82, 0.84))
        add_bevel_shell(bm, sh + Vector((sx * 0.06, 0, 0.18)), (0.28, 0.30, 0.08), "TRIM_GOLD", rot_euler=(0, sx * 0.24, 0), bevel=0.018)
        add_ring_torus(bm, sh + Vector((sx * 0.04, 0, -0.14)), 0.148, 0.028, 14, 6, "TRIM_GOLD", rot_euler=(0, sx * 0.45, 0))
        el = Vector((sx * 0.98, 0.04, 1.44))
        wr = Vector((sx * 1.14, -0.12, 1.02))
        add_tube(bm, [sh, el], [0.138, 0.118], 12, "ORGANIC", rib_amp=0.08)
        add_sphere(bm, el, 0.122, "TRIM_GOLD", segs=12, rings=7)
        add_tube(bm, [el, wr], [0.132, 0.112], 10, "SECONDARY", sq_power=0.80, smooth=False)
        add_ring_torus(bm, el.lerp(wr, 0.28), 0.134, 0.026, 12, 6, "TRIM_GOLD", rot_euler=(0.3, sx * 0.3, 0))
        add_ring_torus(bm, wr, 0.116, 0.024, 12, 6, "TRIM_GOLD", rot_euler=(0.2, sx * 0.2, 0))
        _add_armored_fist(bm, wr + Vector((sx * 0.04, -0.02, -0.10)), 1.25, sx, "SECONDARY", "TRIM_GOLD")

        # Lower arms + sculpted fists
        sh2 = Vector((sx * 0.48, 0.04, 1.38))
        add_sphere(bm, sh2, 0.118, "TRIM_GOLD", segs=12, rings=7)
        el2 = Vector((sx * 0.66, 0.08, 1.06))
        wr2 = Vector((sx * 0.72, -0.08, 0.72))
        add_tube(bm, [sh2, el2], [0.098, 0.086], 10, "ORGANIC")
        add_sphere(bm, el2, 0.092, "TRIM_GOLD", segs=10, rings=6)
        add_tube(bm, [el2, wr2], [0.098, 0.084], 10, "SECONDARY", sq_power=0.80, smooth=False)
        add_ring_torus(bm, wr2, 0.088, 0.020, 10, 5, "TRIM_GOLD")
        _add_armored_fist(bm, wr2 + Vector((0, -0.02, -0.08)), 0.96, sx, "SECONDARY", "TRIM_GOLD")

        # Beveled marble-and-gold armored legs + hexagonal knee cops + flat feet at Z=0.0
        hip = Vector((sx * 0.27, 0.0, 0.88))
        knee = Vector((sx * 0.30, -0.03, 0.48))
        ankle = Vector((sx * 0.32, 0.0, 0.12))
        add_tube(bm, [hip, knee], [(0.178, 0.178), (0.148, 0.148)], 10, "MAIN", sq_power=0.80, smooth=False)
        add_bevel_shell(bm, knee + Vector((0, -0.14, 0)), (0.21, 0.10, 0.21), "SECONDARY", bevel=0.028, smooth=False)
        add_ring_torus(bm, knee, 0.158, 0.026, 12, 6, "TRIM_GOLD")
        add_tube(bm, [knee, ankle], [(0.148, 0.158), (0.168, 0.178)], 10, "MAIN", sq_power=0.78, smooth=False)
        add_bevel_shell(bm, Vector((sx * 0.32, -0.08, 0.065)), (0.26, 0.38, 0.13), "SECONDARY", bevel=0.024, taper_top=(0.82, 0.72), smooth=False)
        add_bevel_shell(bm, Vector((sx * 0.32, -0.10, 0.02)), (0.29, 0.42, 0.04), "TRIM_GOLD", bevel=0.009, smooth=False)


# ---------------------------------------------------------------------------
# Species 5: magma_stalker (Pyros IV — High-Detail Quadrupedal Basalt Beast)
# ---------------------------------------------------------------------------

def build_magma_stalker(bm: bmesh.types.BMesh):
    # Athletic sculpted feline-reptilian torso (18-seg smooth loft along Y)
    body_spine = [
        (0.0, -0.82, 0.92, 0.19, 0.21),
        (0.0, -0.66, 0.88, 0.26, 0.28),
        (0.0, -0.48, 0.84, 0.30, 0.31),
        (0.0, -0.26, 0.81, 0.27, 0.27),
        (0.0, -0.02, 0.79, 0.23, 0.23),
        (0.0,  0.22, 0.79, 0.215, 0.22),
        (0.0,  0.48, 0.80, 0.245, 0.245),
        (0.0,  0.66, 0.75, 0.19, 0.18),
        (0.0,  0.76, 0.71, 0.145, 0.145),
    ]
    rings = [[Vector((x + math.cos(s / 20.0 * math.tau) * rx, y, z + math.sin(s / 20.0 * math.tau) * rz)) for s in range(20)]
             for x, y, z, rx, rz in body_spine]
    add_loft(bm, rings, "MAIN", True, True, True, smooth=True, uv_scale_u=1.8, uv_scale_v=2.2)

    # Heavy curved obsidian spined tail (16 smooth bezier pts x 14 sides)
    t_pts = add_bezier_pts(
        Vector((0.0, 0.74, 0.71)),
        Vector((0.04, 1.04, 0.56)),
        Vector((0.14, 1.32, 0.30)),
        Vector((0.16, 1.56, 0.46)),
        16,
    )
    t_rads = [0.138 * (1.0 - 0.82 * (i / 15.0) ** 1.1) for i in range(16)]
    add_tube(bm, t_pts, t_rads, 14, "SECONDARY", rib_amp=0.05, uv_scale_v=2.4)

    # Overlapping basalt shoulder/flank armor plates + neck ruff ridges
    for sx in (-1.0, 1.0):
        add_bevel_shell(bm, Vector((sx * 0.27, -0.48, 0.90)), (0.14, 0.30, 0.22), "MAIN",
                        rot_euler=(0.14, sx * 0.28, sx * -0.10), bevel=0.032, segs=2, taper_top=(0.82, 0.85))
        add_bevel_shell(bm, Vector((sx * 0.25, -0.22, 0.88)), (0.11, 0.24, 0.20), "SECONDARY",
                        rot_euler=(0.08, sx * 0.32, 0.0), bevel=0.026, segs=2, taper_top=(0.80, 0.86))
        add_bevel_shell(bm, Vector((sx * 0.24, 0.48, 0.86)), (0.13, 0.28, 0.20), "MAIN",
                        rot_euler=(-0.14, sx * 0.30, sx * 0.10), bevel=0.030, segs=2, taper_top=(0.82, 0.85))
        add_prism_spike(bm, Vector((sx * 0.16, -0.68, 1.02)), Vector((sx * 0.26, -0.54, 1.18)), 0.036, 0.022, "HORN_CLAW", sides=5, smooth=False)
        add_prism_spike(bm, Vector((sx * 0.20, -0.52, 1.06)), Vector((sx * 0.30, -0.36, 1.22)), 0.038, 0.024, "HORN_CLAW", sides=5, smooth=False)

    # Swept volcanic shark-fin dorsal blades from neck crest down spine & tail
    spine_locs = [
        (Vector((0, -0.72, 1.06)), Vector((0, -0.60, 1.24)), 0.068),
        (Vector((0, -0.52, 1.11)), Vector((0, -0.38, 1.32)), 0.088),
        (Vector((0, -0.30, 1.06)), Vector((0, -0.16, 1.22)), 0.072),
        (Vector((0, -0.08, 1.00)), Vector((0,  0.04, 1.15)), 0.062),
        (Vector((0,  0.14, 0.99)), Vector((0,  0.26, 1.13)), 0.058),
        (Vector((0,  0.36, 1.00)), Vector((0,  0.48, 1.14)), 0.058),
        (Vector((0,  0.56, 0.98)), Vector((0,  0.68, 1.10)), 0.054),
        (Vector((0.02, 0.82, 0.76)), Vector((0.05, 0.94, 0.88)), 0.046),
        (Vector((0.06, 1.02, 0.62)), Vector((0.10, 1.14, 0.74)), 0.040),
        (Vector((0.11, 1.22, 0.46)), Vector((0.16, 1.32, 0.58)), 0.034),
        (Vector((0.15, 1.40, 0.40)), Vector((0.20, 1.48, 0.51)), 0.028),
    ]
    for b, tip, w in spine_locs:
        add_prism_spike(bm, b, tip, w * 0.42, w * 0.96, "HORN_CLAW", sides=4, mid_bulge=1.18, smooth=False)

    # Fierce panther-drake head (16-seg smooth loft + flared brow plates + open snarl fangs)
    h_prof = [
        (-0.78, 0.19, 0.18, 0.96),
        (-0.92, 0.21, 0.19, 1.03),
        (-1.06, 0.18, 0.15, 1.04),
        (-1.18, 0.13, 0.11, 1.00),
        (-1.28, 0.095, 0.082, 0.96),
    ]
    hrings = [[Vector((math.cos(s / 16.0 * math.tau) * rx, y, z + math.sin(s / 16.0 * math.tau) * rz)) for s in range(16)]
              for y, rx, rz, z in h_prof]
    add_loft(bm, hrings, "MAIN", True, True, True, smooth=True)
    # Sculpted lower jaw + tongue recess
    add_tube(bm, [Vector((0, -0.92, 0.92)), Vector((0, -1.16, 0.875)), Vector((0, -1.26, 0.90))], [0.112, 0.078, 0.042], 10, "SECONDARY")
    for sx in (-1.0, 1.0):
        # Flared brow ridge armor protecting glowing molten amber slit eye
        add_bevel_shell(bm, Vector((sx * 0.12, -1.04, 1.11)), (0.09, 0.14, 0.045), "HORN_CLAW",
                        rot_euler=(0.18, sx * -0.25, sx * 0.28), bevel=0.012)
        add_sphere(bm, Vector((sx * 0.118, -1.075, 1.075)), (0.030, 0.022, 0.017), "GLOW_MAIN", segs=10, rings=6)
        # Paired curved ribbed basalt horns sweeping out-back-up
        horn_pts = add_bezier_pts(
            Vector((sx * 0.10, -0.94, 1.15)),
            Vector((sx * 0.26, -0.84, 1.24)),
            Vector((sx * 0.34, -0.68, 1.38)),
            Vector((sx * 0.26, -0.58, 1.50)),
            9,
        )
        add_tube(bm, horn_pts, [0.058 * (1.0 - 0.84 * (i / 8.0)) for i in range(9)], 10, "HORN_CLAW", rib_amp=0.08)
        # Cheek spikes
        add_prism_spike(bm, Vector((sx * 0.16, -0.94, 1.01)), Vector((sx * 0.29, -0.78, 1.04)), 0.030, 0.020, "HORN_CLAW", sides=4)
        add_prism_spike(bm, Vector((sx * 0.15, -0.96, 0.94)), Vector((sx * 0.25, -0.84, 0.94)), 0.024, 0.016, "HORN_CLAW", sides=4)
        # Upper & lower sharp fangs
        for fy in (-1.18, -1.23):
            add_prism_spike(bm, Vector((sx * 0.052, fy, 0.925)), Vector((sx * 0.052, fy, 0.855)), 0.014, 0.014, "METAL_LIGHT", sides=4)

    # 4 powerful muscular digitigrade limbs (14-seg smooth tubes + sculpted joints + thick clawed paws at Z=0.0)
    for sx in (-1.0, 1.0):
        f_pts = add_bezier_pts(
            Vector((sx * 0.26, -0.52, 0.84)),
            Vector((sx * 0.30, -0.58, 0.56)),
            Vector((sx * 0.27, -0.49, 0.28)),
            Vector((sx * 0.27, -0.58, 0.06)),
            10,
        )
        add_tube(bm, f_pts, [(0.150, 0.160), (0.142, 0.150), (0.125, 0.132), (0.114, 0.122),
                             (0.104, 0.110), (0.095, 0.100), (0.088, 0.094), (0.086, 0.092),
                             (0.092, 0.100), (0.100, 0.112)], 14, "MAIN")
        add_sphere(bm, f_pts[0], (0.158, 0.172, 0.148), "MAIN", segs=12, rings=8)
        r_pts = add_bezier_pts(
            Vector((sx * 0.24, 0.48, 0.80)),
            Vector((sx * 0.28, 0.32, 0.54)),
            Vector((sx * 0.26, 0.62, 0.30)),
            Vector((sx * 0.25, 0.48, 0.06)),
            10,
        )
        add_tube(bm, r_pts, [(0.146, 0.172), (0.136, 0.158), (0.120, 0.136), (0.106, 0.120),
                             (0.094, 0.106), (0.086, 0.095), (0.082, 0.088), (0.082, 0.090),
                             (0.088, 0.096), (0.096, 0.106)], 14, "MAIN")
        add_sphere(bm, r_pts[0], (0.154, 0.180, 0.148), "MAIN", segs=12, rings=8)
        for foot_c in (f_pts[-1], r_pts[-1]):
            add_sphere(bm, foot_c + Vector((0, -0.04, 0.0)), (0.108, 0.132, 0.062), "METAL_DARK", segs=12, rings=7)
            for ci in (-0.44, -0.15, 0.15, 0.44):
                cd = Vector((math.sin(ci), -math.cos(ci), 0.0))
                add_tube(bm, [
                    foot_c + cd * 0.082 + Vector((0, 0, -0.006)),
                    foot_c + cd * 0.138 + Vector((0, 0, -0.025)),
                    foot_c + cd * 0.192 + Vector((0, 0, -0.056)),
                ], [0.024, 0.018, 0.007], 6, "HORN_CLAW")


# ---------------------------------------------------------------------------
# Species 6: pyros_ember_seraph (Pyros IV — Blackened Bronze Six-Blade Seraph)
# ---------------------------------------------------------------------------

def build_pyros_ember_seraph(bm: bmesh.types.BMesh):
    # Fuller gothic blackened-bronze torso (deeper front-to-back profile!)
    t_prof = [
        (0.98, 0.25, 0.21, 0.08),
        (1.18, 0.23, 0.19, 0.06),
        (1.36, 0.27, 0.23, 0.10),
        (1.56, 0.35, 0.28, 0.18),
        (1.76, 0.37, 0.28, 0.14),
        (1.90, 0.21, 0.19, 0.02),
    ]
    rings = [make_ring(Vector((0, 0, z)), rx, ry, 16, sq_power=0.86, front_pinch=fp) for z, rx, ry, fp in t_prof]
    add_loft(bm, rings, "VEIN_ARMOR", True, True, True, smooth=True)

    # Raised antique-gold gothic chevron cuirass ribs & layered waist tassets
    add_ring_torus(bm, Vector((0, -0.01, 1.18)), 0.248, 0.028, 18, 6, "TRIM_GOLD")
    add_ring_torus(bm, Vector((0, 0.0, 1.84)), 0.236, 0.038, 18, 6, "TRIM_GOLD")
    for sx in (-1.0, 1.0):
        add_tube(bm, [
            Vector((sx * 0.02, -0.30, 1.66)),
            Vector((sx * 0.28, -0.24, 1.48)),
            Vector((sx * 0.14, -0.24, 1.20)),
        ], 0.024, 6, "TRIM_GOLD")
        for tz, ty, sc in ((0.98, -0.04, 1.0), (0.86, 0.04, 0.88)):
            add_bevel_shell(bm, Vector((sx * 0.28, ty, tz)), (0.14 * sc, 0.32 * sc, 0.28 * sc), "MAIN",
                            rot_euler=(0.0, sx * -0.26, 0.0), bevel=0.026, taper_top=(0.76, 0.86))
            add_ring_torus(bm, Vector((sx * 0.28, ty, tz)), 0.125 * sc, 0.014, 10, 5, "TRIM_GOLD",
                           rot_euler=(0.0, math.pi * 0.42 * sx, 0))

    # Faceless polished brushed-gold visor helmet + radial sculpted crescent sun-fan halo
    add_sphere(bm, Vector((0, -0.025, 2.04)), (0.135, 0.160, 0.175), "VISOR_FACE", segs=18, rings=12)
    for i in range(11):
        ang = -1.32 + (i / 10.0) * 2.64
        p0 = Vector((math.sin(ang) * 0.12, 0.06, 2.08 + math.cos(ang) * 0.12))
        p1 = Vector((math.sin(ang) * 0.295, 0.08, 2.08 + math.cos(ang) * 0.295))
        add_tube(bm, [p0, p1], [(0.056, 0.026), (0.046, 0.018)], 6, "TRIM_GOLD", smooth=False)
    add_ring_torus(bm, Vector((0, 0.07, 2.08)), 0.262, 0.024, 20, 6, "TRIM_GOLD", rot_euler=(math.pi * 0.5, 0, 0))

    # Heavy bronze back harness + 6 wider swept-back metallic solar blade-wings
    add_bevel_shell(bm, Vector((0, 0.27, 1.56)), (0.54, 0.26, 0.56), "ORGANIC", bevel=0.044, taper_top=(1.1, 0.9))
    for sx in (-1.0, 1.0):
        mount = Vector((sx * 0.30, 0.34, 1.66))
        add_sphere(bm, mount, 0.086, "METAL_DARK", segs=10, rings=6)
        for pitch_deg, blen, y_off in ((32.0, 1.28, 0.08), (4.0, 1.14, 0.11), (-22.0, 0.96, 0.14)):
            pr = math.radians(pitch_deg)
            hinge = mount + Vector((sx * 0.16, y_off, math.sin(pr) * 0.22))
            add_tube(bm, [mount, hinge], 0.042, 8, "ORGANIC")
            add_sphere(bm, hinge, 0.050, "TRIM_GOLD", segs=10, rings=5)
            # Swept ~20 deg backward so side profile reads monumental!
            wdir = Vector((sx * math.cos(pr) * 0.94, 0.34, math.sin(pr))).normalized()
            add_blade_wing(bm, hinge, wdir, length=blen, width=0.118, thick=0.028,
                           zone_spine="ORGANIC", zone_edge="ACCENT_A", sweep_up=0.09)

    # Neutral A-pose armored arms & heavy legs grounded flat at Z=0.0
    for sx in (-1.0, 1.0):
        sh = Vector((sx * 0.42, 0.0, 1.72))
        add_sphere(bm, sh, (0.172, 0.195, 0.152), "MAIN", segs=14, rings=9)
        add_ring_torus(bm, sh + Vector((sx * 0.02, 0, -0.04)), 0.162, 0.024, 14, 6, "TRIM_GOLD", rot_euler=(0, sx * 0.48, 0))
        el = Vector((sx * 0.62, 0.03, 1.42))
        wr = Vector((sx * 0.80, -0.04, 1.12))
        add_tube(bm, [sh, el], [0.104, 0.088], 12, "MAIN")
        add_ring_torus(bm, el, 0.094, 0.018, 12, 5, "TRIM_GOLD", rot_euler=(0, sx * 0.65, 0))
        add_tube(bm, [el, wr], [0.096, 0.076], 12, "MAIN")
        add_ring_torus(bm, wr, 0.080, 0.018, 12, 5, "TRIM_GOLD", rot_euler=(0, sx * 0.65, 0))
        _add_armored_fist(bm, wr + Vector((sx * 0.055, -0.01, -0.07)), 0.90, sx, "METAL_DARK", "TRIM_GOLD")

        hip = Vector((sx * 0.18, 0.0, 1.00))
        knee = Vector((sx * 0.21, -0.02, 0.56))
        ankle = Vector((sx * 0.22, 0.0, 0.13))
        add_tube(bm, [hip, knee], [(0.145, 0.152), (0.118, 0.125)], 12, "MAIN")
        add_sphere(bm, knee + Vector((0, -0.068, 0)), (0.102, 0.094, 0.108), "MAIN", segs=12, rings=7)
        add_ring_torus(bm, knee, 0.120, 0.024, 14, 6, "TRIM_GOLD")
        add_tube(bm, [knee, ankle], [(0.124, 0.134), (0.106, 0.116)], 12, "MAIN")
        add_ring_torus(bm, ankle + Vector((0, 0, 0.04)), 0.112, 0.024, 14, 6, "TRIM_GOLD")
        add_bevel_shell(bm, Vector((sx * 0.22, -0.09, 0.068)), (0.195, 0.36, 0.136), "MAIN", bevel=0.034, taper_top=(0.82, 0.72))
        add_ring_torus(bm, Vector((sx * 0.22, -0.12, 0.036)), 0.096, 0.018, 12, 5, "TRIM_GOLD")


# ---------------------------------------------------------------------------
# Species 7: mirage_oracle_sphinx (Kharak Duna Boss — Seated Winged Sphinx)
# ---------------------------------------------------------------------------

def build_mirage_oracle_sphinx(bm: bmesh.types.BMesh):
    s_spine = [
        (0.0,  0.66, 0.28, 0.28, 0.25),
        (0.0,  0.42, 0.56, 0.36, 0.34),
        (0.0,  0.14, 0.88, 0.36, 0.36),
        (0.0, -0.14, 1.24, 0.44, 0.40),
        (0.0, -0.20, 1.50, 0.35, 0.31),
        (0.0, -0.20, 1.66, 0.22, 0.20),
    ]
    rings = [[Vector((x + math.cos(s / 18.0 * math.tau) * rx, y, z + math.sin(s / 18.0 * math.tau) * rz)) for s in range(18)]
             for x, y, z, rx, rz in s_spine]
    add_loft(bm, rings, "MAIN", True, True, True, smooth=True)

    # Flush pectoral golden diamond + inlaid turquoise panel
    add_bevel_shell(bm, Vector((0, -0.50, 1.24)), (0.34, 0.14, 0.38), "TRIM_GOLD",
                    rot_euler=(0.22, math.pi * 0.25, 0), bevel=0.025)
    add_bevel_shell(bm, Vector((0, -0.55, 1.24)), (0.20, 0.08, 0.22), "ACCENT_A",
                    rot_euler=(0.22, math.pi * 0.25, 0), bevel=0.015)

    # Serene brushed-gold pharaoh mask face + 5-point sunburst crown
    head_c = Vector((0, -0.26, 1.76))
    add_sphere(bm, head_c, (0.146, 0.162, 0.178), "VISOR_FACE", segs=18, rings=12)
    for sx in (-1.0, 1.0):
        add_sphere(bm, head_c + Vector((sx * 0.048, -0.142, 0.022)), (0.024, 0.012, 0.013), "DARK_RECESS", segs=8, rings=5)
    add_prism_spike(bm, head_c + Vector((0, -0.150, 0.032)), head_c + Vector((0, -0.184, -0.025)), 0.020, 0.016, "VISOR_FACE", sides=4, smooth=False)
    crown_c = Vector((0, -0.14, 1.78))
    add_ring_torus(bm, crown_c, 0.23, 0.034, 18, 6, "TRIM_GOLD", rot_euler=(math.pi * 0.5, 0, 0))
    for deg, plen, pwid in ((0, 0.50, 0.135), (52, 0.40, 0.115), (-52, 0.40, 0.115), (98, 0.34, 0.098), (-98, 0.34, 0.098)):
        ar = math.radians(deg)
        tip = crown_c + Vector((math.sin(ar) * plen, 0.02, math.cos(ar) * plen))
        base = crown_c + Vector((math.sin(ar) * 0.12, 0.0, math.cos(ar) * 0.12))
        add_prism_spike(bm, base, tip, pwid, 0.036, "TRIM_GOLD", sides=4, mid_bulge=1.08, smooth=False)
        add_prism_spike(bm, base + Vector((0, -0.02, 0)), base.lerp(tip, 0.78) + Vector((0, -0.02, 0)),
                        pwid * 0.62, 0.022, "MAIN", sides=4, mid_bulge=1.02, smooth=False)
    add_sphere(bm, head_c + Vector((0, -0.156, 0.10)), (0.032, 0.020, 0.044), "GLOW_MAIN", segs=8, rings=5)

    # Full arched mechanical-angelic wings (wide overlapping covert + primary feathers, zero thin stick look!)
    for sx in (-1.0, 1.0):
        wm = Vector((sx * 0.36, 0.04, 1.24))
        add_sphere(bm, wm, 0.132, "TRIM_GOLD", segs=10, rings=6)
        w_elbow = Vector((sx * 0.56, 0.22, 1.66))
        w_wrist = Vector((sx * 0.80, 0.56, 1.82))
        w_tip = Vector((sx * 1.12, 0.96, 2.22))
        add_tube(bm, add_bezier_pts(wm, w_elbow, w_wrist, w_tip, 9),
                 [0.108, 0.100, 0.092, 0.084, 0.076, 0.068, 0.058, 0.046, 0.028], 9, "TRIM_GOLD")
        add_sphere(bm, w_elbow, 0.102, "METAL_DARK", segs=8, rings=5)
        add_sphere(bm, w_wrist, 0.082, "METAL_DARK", segs=8, rings=5)
        # 10 wide overlapping primary feathers fanning steeply DOWNWARD & BACK (no gaps!)
        for fi in range(10):
            ft = fi / 9.0
            root = w_elbow.lerp(w_tip, ft) if ft > 0.20 else wm.lerp(w_elbow, ft / 0.20)
            fdir = Vector((sx * (0.20 + ft * 0.34), 0.72, -0.68 + ft * 0.88)).normalized()
            flen = 0.62 + ft * 0.34
            add_blade_wing(bm, root, fdir, length=flen, width=0.094, thick=0.020,
                           zone_spine="TRIM_GOLD" if fi % 2 == 0 else "METAL_LIGHT",
                           zone_edge="ORGANIC", sweep_up=-0.04)
        # Secondary upper covert feather row bridging cleanly into wing arm
        for fi in range(5):
            ft = 0.10 + (fi / 4.0) * 0.72
            root = w_elbow.lerp(w_tip, ft)
            fdir = Vector((sx * (0.22 + ft * 0.30), 0.68, -0.52 + ft * 0.65)).normalized()
            add_blade_wing(bm, root + Vector((0, 0.04, -0.02)), fdir, length=0.38, width=0.088, thick=0.020,
                           zone_spine="TRIM_GOLD", zone_edge="TRIM_GOLD", sweep_up=-0.02)

    # Front upright lion forelegs + sculpted seated hind haunches + steel-clawed paws
    for sx in (-1.0, 1.0):
        fl_sh = Vector((sx * 0.35, -0.22, 1.24))
        fl_el = Vector((sx * 0.33, -0.20, 0.72))
        fl_pw = Vector((sx * 0.30, -0.34, 0.08))
        add_sphere(bm, fl_sh, (0.172, 0.192, 0.202), "MAIN", segs=14, rings=9)
        add_ring_torus(bm, fl_sh, 0.160, 0.024, 14, 6, "TRIM_GOLD", rot_euler=(0.0, math.pi * 0.45 * sx, 0))
        add_tube(bm, [fl_sh, fl_el, fl_pw], [(0.150, 0.160), (0.122, 0.128), (0.108, 0.114)], 12, "MAIN")
        add_ring_torus(bm, fl_pw + Vector((0, 0.02, 0.14)), 0.114, 0.022, 12, 6, "TRIM_GOLD")
        add_sphere(bm, fl_pw + Vector((0, -0.06, 0.0)), (0.128, 0.160, 0.080), "SECONDARY", segs=12, rings=7)
        for ci in (-0.36, -0.12, 0.12, 0.36):
            cd = Vector((math.sin(ci), -math.cos(ci), 0.0))
            add_prism_spike(bm, fl_pw + cd * 0.10 + Vector((0, -0.02, -0.015)),
                            fl_pw + cd * 0.22 + Vector((0, -0.02, -0.062)),
                            0.021, 0.024, "HORN_CLAW", sides=4, smooth=False)

        hq = Vector((sx * 0.37, 0.38, 0.46))
        add_sphere(bm, hq, (0.21, 0.29, 0.28), "MAIN", segs=14, rings=9)
        add_ring_torus(bm, hq + Vector((sx * 0.04, -0.10, -0.06)), 0.132, 0.022, 12, 6, "TRIM_GOLD", rot_euler=(0.0, math.pi * 0.45 * sx, 0))
        hp = Vector((sx * 0.36, 0.18, 0.075))
        add_tube(bm, [hq + Vector((0, 0.05, -0.18)), hp], [0.118, 0.098], 10, "MAIN")
        add_sphere(bm, hp + Vector((0, -0.05, 0.0)), (0.108, 0.140, 0.070), "SECONDARY", segs=10, rings=6)
        for ci in (-0.28, 0.0, 0.28):
            cd = Vector((math.sin(ci), -math.cos(ci), 0.0))
            add_prism_spike(bm, hp + cd * 0.08 + Vector((0, -0.02, -0.015)),
                            hp + cd * 0.17 + Vector((0, -0.02, -0.055)),
                            0.017, 0.020, "HORN_CLAW", sides=4, smooth=False)

    tail_pts = add_bezier_pts(Vector((0.0, 0.64, 0.26)), Vector((0.04, 0.92, 0.14)),
                              Vector((0.12, 1.14, 0.08)), Vector((0.18, 1.30, 0.09)), 10)
    add_tube(bm, tail_pts, [0.095 * (1.0 - 0.62 * (i / 9.0)) for i in range(10)], 10, "SECONDARY", rib_amp=0.12)
    add_prism_spike(bm, tail_pts[-1], tail_pts[-1] + Vector((0.02, 0.12, 0.02)), 0.055, 0.042, "TRIM_GOLD", sides=6, smooth=True)


# ---------------------------------------------------------------------------
# Species 8: rift_corsair_raider (Fenda dos Destrocos — Void Diver Pirate)
# ---------------------------------------------------------------------------

def build_rift_corsair_raider(bm: bmesh.types.BMesh):
    # High-detail armored cuirass torso (18-seg smooth loft)
    t_prof = [
        (0.90, 0.235, 0.185, 0.0),
        (1.06, 0.255, 0.205, 0.06),
        (1.24, 0.305, 0.235, 0.12),
        (1.42, 0.345, 0.245, 0.14),
        (1.56, 0.225, 0.195, 0.0),
    ]
    rings = [make_ring(Vector((0, 0, z)), rx, ry, 18, sq_power=0.84, front_pinch=fp) for z, rx, ry, fp in t_prof]
    add_loft(bm, rings, "MAIN", True, True, True, smooth=True)
    # Contoured front chest/belly armor plates & sleeker angled shoulder straps with brass buckles
    add_bevel_shell(bm, Vector((0, -0.22, 1.33)), (0.34, 0.08, 0.22), "MAIN", bevel=0.026, taper_top=(1.18, 0.90))
    add_bevel_shell(bm, Vector((0, -0.22, 1.07)), (0.28, 0.08, 0.24), "MAIN", bevel=0.024, taper_top=(1.10, 0.90))
    for sx in (-1.0, 1.0):
        add_tube(bm, [
            Vector((sx * 0.21, -0.15, 1.50)),
            Vector((sx * 0.21, -0.23, 1.35)),
            Vector((sx * 0.17, -0.23, 1.18)),
        ], 0.018, 6, "SECONDARY")
        add_bevel_shell(bm, Vector((sx * 0.21, -0.24, 1.42)), (0.048, 0.028, 0.042), "TRIM_GOLD", bevel=0.008)

    # Iconic round antique brass-and-teal diving helmet + cyan astrolabe radar visor + breathing hoses
    add_ring_torus(bm, Vector((0, 0.0, 1.54)), 0.198, 0.046, 20, 8, "TRIM_GOLD")
    add_sphere(bm, Vector((0, 0.02, 1.72)), (0.178, 0.188, 0.178), "ORGANIC", segs=20, rings=14)
    add_ring_torus(bm, Vector((0, -0.135, 1.71)), 0.128, 0.026, 20, 8, "TRIM_GOLD", rot_euler=(math.pi * 0.5, 0, 0))
    add_sphere(bm, Vector((0, -0.115, 1.71)), (0.124, 0.094, 0.124), "VISOR_FACE", segs=18, rings=12, planar_front_uv=True)
    for sx in (-1.0, 1.0):
        add_tube(bm, [Vector((sx * 0.165, 0.02, 1.71)), Vector((sx * 0.22, 0.02, 1.71))], 0.048, 12, "TRIM_GOLD")
        # Curved breathing hose from helmet ear/collar to rear tank pack
        h_pts = add_bezier_pts(Vector((sx * 0.19, 0.05, 1.66)), Vector((sx * 0.28, 0.18, 1.52)),
                               Vector((sx * 0.24, 0.30, 1.38)), Vector((sx * 0.14, 0.30, 1.34)), 8)
        add_tube(bm, h_pts, 0.022, 8, "METAL_DARK", rib_amp=0.14)
    # Sculpted bronze navigational sextant crest atop helmet
    add_tube(bm, add_bezier_pts(Vector((-0.145, 0.0, 1.88)), Vector((-0.08, 0.0, 1.99)),
                                Vector((0.08, 0.0, 1.99)), Vector((0.145, 0.0, 1.88)), 9), 0.021, 8, "TRIM_GOLD")
    add_tube(bm, [Vector((-0.135, 0.0, 1.88)), Vector((0.135, 0.0, 1.88))], 0.017, 6, "TRIM_GOLD")
    for tx in (-0.09, 0.0, 0.09):
        add_tube(bm, [Vector((0.0, 0.0, 1.88)), Vector((tx, 0.0, 1.965 if tx != 0 else 1.985))], 0.014, 6, "TRIM_GOLD")

    # Twin-cylinder thruster / life-support pack
    add_bevel_shell(bm, Vector((0, 0.26, 1.28)), (0.36, 0.18, 0.44), "SECONDARY", bevel=0.042)
    for sx in (-1.0, 1.0):
        add_tube(bm, [Vector((sx * 0.14, 0.30, 1.06)), Vector((sx * 0.14, 0.30, 1.50))], 0.072, 14, "TRIM_GOLD")
        add_ring_torus(bm, Vector((sx * 0.14, 0.30, 1.12)), 0.076, 0.014, 12, 5, "SECONDARY")
        add_ring_torus(bm, Vector((sx * 0.14, 0.30, 1.44)), 0.076, 0.014, 12, 5, "SECONDARY")

    # Asymmetric pauldrons (rounded right, larger double-flanged left)
    add_sphere(bm, Vector((-0.39, 0.0, 1.42)), (0.148, 0.172, 0.138), "MAIN", segs=14, rings=9)
    add_ring_torus(bm, Vector((-0.39, 0.0, 1.38)), 0.145, 0.018, 12, 5, "SECONDARY", rot_euler=(0, -0.35, 0))
    add_bevel_shell(bm, Vector((0.40, 0.0, 1.44)), (0.26, 0.30, 0.22), "MAIN",
                    rot_euler=(0.0, -0.30, 0.0), bevel=0.040, taper_top=(0.82, 0.85))
    add_bevel_shell(bm, Vector((0.33, 0.0, 1.57)), (0.065, 0.24, 0.15), "MAIN",
                    rot_euler=(0.0, -0.16, 0.0), bevel=0.018)
    add_sphere(bm, Vector((0.50, -0.02, 1.45)), 0.040, "SECONDARY", segs=8, rings=5)

    # Arms + bracers + armored gloves
    for sx in (-1.0, 1.0):
        sh = Vector((sx * 0.38, 0.0, 1.38))
        el = Vector((sx * 0.56, 0.03, 1.12))
        wr = Vector((sx * 0.72, -0.05, 0.88))
        add_tube(bm, [sh, el], [0.098, 0.092], 14, "DARK_RECESS", rib_amp=0.07)
        add_tube(bm, [el, wr], [0.092, 0.072], 14, "MAIN")
        add_ring_torus(bm, el.lerp(wr, 0.22), 0.088, 0.016, 12, 5, "SECONDARY", rot_euler=(0, sx * 0.58, 0))
        if sx < 0:
            add_prism_spike(bm, el + Vector((-0.07, 0.0, 0.04)), el + Vector((-0.155, 0.02, 0.125)), 0.028, 0.018, "MAIN", sides=4)
        _add_armored_fist(bm, wr + Vector((sx * 0.04, -0.01, -0.06)), 0.86, sx, "DARK_RECESS", "SECONDARY")

    # Utility belt + twin leather pouches + curved wrap-around dark indigo longcoat skirts!
    add_ring_torus(bm, Vector((0, 0, 0.90)), 0.26, 0.040, 20, 8, "SECONDARY")
    add_bevel_shell(bm, Vector((0, -0.265, 0.90)), (0.115, 0.062, 0.095), "TRIM_GOLD", bevel=0.016)
    for sx in (-1.0, 1.0):
        add_bevel_shell(bm, Vector((sx * 0.30, -0.05, 0.87)), (0.14, 0.17, 0.19), "CLOTH_PANEL", bevel=0.028)
        add_bevel_shell(bm, Vector((sx * 0.35, -0.05, 0.92)), (0.045, 0.14, 0.065), "TRIM_GOLD", bevel=0.01)
    # Continuous curved coat skirt loft wrapping sides & back, open at front!
    coat_rings = []
    for z, rx, ry in ((0.88, 0.265, 0.215), (0.68, 0.315, 0.255), (0.44, 0.375, 0.295)):
        arc = []
        for s in range(13):
            # Open gap across front center (-Y) from -50deg to +50deg
            ang = math.radians(-50.0 + (s / 12.0) * -260.0)
            arc.append(Vector((math.sin(ang) * rx, -math.cos(ang) * ry + 0.02, z)))
        coat_rings.append(arc)
    add_loft(bm, coat_rings, "CLOTH_PANEL", close_u=False, cap_bottom=False, cap_top=False, smooth=True)
    # Solidify/thicken coat panel lining inside so edges never read paper-thin
    coat_in = [[p + Vector(((0 - p.x) * 0.10, (0.02 - p.y) * 0.10, 0)) for p in r] for r in coat_rings]
    add_loft(bm, [list(reversed(r)) for r in coat_in], "DARK_RECESS", close_u=False, cap_bottom=False, cap_top=False, smooth=True)
    # Front coat trim hems framing the open split
    for sx in (-1.0, 1.0):
        add_tube(bm, [coat_rings[0][0 if sx < 0 else -1], coat_rings[1][0 if sx < 0 else -1], coat_rings[2][0 if sx < 0 else -1]],
                 0.020, 6, "SECONDARY")
        add_tube(bm, [Vector((sx * 0.25, -0.10, 0.86)), Vector((sx * 0.31, -0.09, 0.64)), Vector((sx * 0.35, -0.08, 0.45))],
                 0.022, 6, "CLOTH_PANEL")

    # Trousers, articulated knee guards & thick leather-steel boots grounded at Z=0.0
    for sx in (-1.0, 1.0):
        hip = Vector((sx * 0.15, 0.0, 0.86))
        knee = Vector((sx * 0.17, -0.02, 0.46))
        ankle = Vector((sx * 0.18, 0.0, 0.14))
        add_tube(bm, [hip, knee], [0.130, 0.110], 14, "DARK_RECESS", rib_amp=0.06)
        add_bevel_shell(bm, knee + Vector((0, -0.095, 0)), (0.13, 0.085, 0.15), "MAIN", bevel=0.026)
        add_tube(bm, [knee, ankle], [0.118, 0.106], 14, "ACCENT_A")
        add_ring_torus(bm, ankle + Vector((0, 0, 0.10)), 0.110, 0.022, 14, 6, "SECONDARY")
        add_bevel_shell(bm, Vector((sx * 0.18, -0.08, 0.070)), (0.182, 0.33, 0.140), "ACCENT_A", bevel=0.034, taper_top=(0.82, 0.72))
        add_bevel_shell(bm, Vector((sx * 0.18, -0.09, 0.02)), (0.198, 0.35, 0.042), "METAL_DARK", bevel=0.01)


BUILDERS: Dict[str, Callable[[bmesh.types.BMesh], None]] = {
    "slime_sprout": build_slime_sprout,
    "tide_weaver": build_tide_weaver,
    "vaelmora_glass_hydra": build_vaelmora_glass_hydra,
    "nozero_prism_architect": build_nozero_prism_architect,
    "magma_stalker": build_magma_stalker,
    "pyros_ember_seraph": build_pyros_ember_seraph,
    "mirage_oracle_sphinx": build_mirage_oracle_sphinx,
    "rift_corsair_raider": build_rift_corsair_raider,
}


# ---------------------------------------------------------------------------
# Material, Export, Meta, Audit & Cycles AgX Contact Sheet
# ---------------------------------------------------------------------------

def create_model_material(tex_paths: Dict[str, pathlib.Path]) -> bpy.types.Material:
    mat = bpy.data.materials.new("model")
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()

    out = nt.nodes.new("ShaderNodeOutputMaterial")
    out.location = (520, 0)
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.location = (180, 0)
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])

    def _tex(key: str, colorspace: str, loc: Tuple[int, int]):
        img = bpy.data.images.load(str(tex_paths[key]), check_existing=False)
        img.name = tex_paths[key].name
        img.colorspace_settings.name = colorspace
        img.pack()
        node = nt.nodes.new("ShaderNodeTexImage")
        node.image = img
        node.location = loc
        node.extension = 'CLIP'
        return node

    t_alb = _tex("albedo", "sRGB", (-320, 320))
    t_met = _tex("metallic", "Non-Color", (-320, 60))
    t_rgh = _tex("roughness", "Non-Color", (-320, -190))
    t_nrm = _tex("normal", "Non-Color", (-540, -450))
    t_emi = _tex("emissive", "sRGB", (-320, -700))

    nrm = nt.nodes.new("ShaderNodeNormalMap")
    nrm.location = (-120, -450)
    nrm.inputs["Strength"].default_value = 1.0

    nt.links.new(t_alb.outputs["Color"], bsdf.inputs["Base Color"])
    nt.links.new(t_met.outputs["Color"], bsdf.inputs["Metallic"])
    nt.links.new(t_rgh.outputs["Color"], bsdf.inputs["Roughness"])
    nt.links.new(t_nrm.outputs["Color"], nrm.inputs["Color"])
    nt.links.new(nrm.outputs["Normal"], bsdf.inputs["Normal"])
    nt.links.new(t_emi.outputs["Color"], bsdf.inputs["Emission Color"])
    bsdf.inputs["Emission Strength"].default_value = 1.25
    return mat


def collect_existing_guids(exclude_paths: Sequence[pathlib.Path]) -> set[str]:
    excl = {p.resolve() for p in exclude_paths}
    guids: set[str] = set()
    pat = re.compile(r"^guid:\s*([0-9a-f]{32})", re.M)
    for mp in ASSETS_DIR.rglob("*.meta"):
        if mp.resolve() in excl:
            continue
        try:
            m = pat.search(mp.read_text(errors="ignore")[:320])
            if m:
                guids.add(m.group(1))
        except OSError:
            pass
    return guids


def deterministic_unique_guid(rel_fbx_path: str, used: set[str]) -> str:
    salt = 0
    while True:
        seed = f"PlanetExplorer::BestiaryMissingA::{rel_fbx_path}" + ("" if salt == 0 else f"::{salt}")
        cand = hashlib.sha256(seed.encode("utf-8")).hexdigest()[:32]
        if cand not in used:
            used.add(cand)
            return cand
        salt += 1


def normalize_and_build_object(species_id: str, target_h: float, mat: bpy.types.Material) -> Tuple[bpy.types.Object, int, Tuple[float, float, float]]:
    bm = bmesh.new()
    BUILDERS[species_id](bm)
    loose_v = [v for v in bm.verts if not v.link_faces]
    if loose_v:
        bmesh.ops.delete(bm, geom=loose_v, context='VERTS')
    degen_f = [f for f in bm.faces if f.calc_area() < 1e-9]
    if degen_f:
        bmesh.ops.delete(bm, geom=degen_f, context='FACES')
    bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))

    zs = [v.co.z for v in bm.verts]
    min_z, max_z = min(zs), max(zs)
    sc = target_h / max(max_z - min_z, 1e-4)
    for v in bm.verts:
        v.co.x *= sc
        v.co.y *= sc
        v.co.z = (v.co.z - min_z) * sc

    me = bpy.data.meshes.new(species_id)
    bm.to_mesh(me)
    bm.free()
    me.materials.append(mat)
    me.calc_loop_triangles()
    tri_count = len(me.loop_triangles)

    obj = bpy.data.objects.new(species_id, me)
    bpy.context.collection.objects.link(obj)
    obj.scale = (1.0, 1.0, 1.0)
    obj.rotation_euler = (0.0, 0.0, 0.0)
    obj.location = (0.0, 0.0, 0.0)

    xs, ys, zs = [v.co.x for v in me.vertices], [v.co.y for v in me.vertices], [v.co.z for v in me.vertices]
    return obj, tri_count, (max(xs) - min(xs), max(ys) - min(ys), max(zs) - min(zs))


def export_fbx(obj: bpy.types.Object, out_path: pathlib.Path):
    out_path.parent.mkdir(parents=True, exist_ok=True)
    bpy.ops.object.select_all(action='DESELECT')
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.export_scene.fbx(
        filepath=str(out_path),
        use_selection=True,
        object_types={'MESH'},
        axis_forward='-Z',
        axis_up='Y',
        bake_space_transform=True,
        apply_scale_options='FBX_SCALE_ALL',
        use_mesh_modifiers=True,
        mesh_smooth_type='FACE',
        use_tspace=True,
        add_leaf_bones=False,
        bake_anim=False,
        path_mode='COPY',
        embed_textures=True,
    )


def reimport_and_audit(fbx_path: pathlib.Path, species_id: str, target_h: float) -> Tuple[bpy.types.Object, Dict]:
    hdr = fbx_path.read_bytes()[:27]
    fbx_ver = struct.unpack("<I", hdr[23:27])[0]
    assert fbx_ver == 7400, f"{species_id}: expected Binary FBX v7400, got {fbx_ver}"

    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=str(fbx_path))
    meshes = [o for o in bpy.data.objects if o.type == 'MESH']
    armatures = [o for o in bpy.data.objects if o.type == 'ARMATURE']
    assert len(meshes) == 1, f"{species_id}: expected 1 mesh, got {len(meshes)}"
    assert len(armatures) == 0, f"{species_id}: expected 0 armatures, got {len(armatures)}"
    obj = meshes[0]
    me = obj.data
    me.calc_loop_triangles()
    tris = len(me.loop_triangles)
    used_verts = {vi for p in me.polygons for vi in p.vertices}
    loose_verts = len(me.vertices) - len(used_verts)
    mats = [m.name for m in me.materials if m]
    imgs = [(im.name, tuple(im.size), im.packed_file is not None) for im in bpy.data.images if im.type == 'IMAGE']
    em_links = 0
    if me.materials and me.materials[0].use_nodes:
        bsdf = next((n for n in me.materials[0].node_tree.nodes if n.type == 'BSDF_PRINCIPLED'), None)
        if bsdf:
            inp = bsdf.inputs.get("Emission Color")
            em_links = len(inp.links) if inp else 0
    mw = obj.matrix_world
    pts = [mw @ Vector(corner) for corner in obj.bound_box]
    min_x, max_x = min(p.x for p in pts), max(p.x for p in pts)
    min_y, max_y = min(p.y for p in pts), max(p.y for p in pts)
    min_z, max_z = min(p.z for p in pts), max(p.z for p in pts)
    audit = {
        "fbx_ver": fbx_ver,
        "name": obj.name,
        "tris": tris,
        "loose_verts": loose_verts,
        "mats": mats,
        "imgs": imgs,
        "em_links": em_links,
        "uv_layers": len(me.uv_layers),
        "scale": tuple(round(c, 4) for c in obj.scale),
        "world_z": (round(min_z, 4), round(max_z, 4)),
        "dims": (max_x - min_x, max_y - min_y, max_z - min_z),
        "center_xy": ((min_x + max_x) * 0.5, (min_y + max_y) * 0.5),
    }
    assert loose_verts == 0, f"{species_id}: found {loose_verts} loose verts"
    assert len(mats) == 1 and mats[0] == "model", f"{species_id}: bad mats {mats}"
    assert len(imgs) == 5 and all(sz == (ATLAS_RES, ATLAS_RES) and pk for _, sz, pk in imgs), f"{species_id}: bad imgs {imgs}"
    assert abs(min_z) < 0.008 and abs(max_z - target_h) < 0.02, f"{species_id}: bad z bounds {audit['world_z']}"
    return obj, audit


def render_2angles(obj: bpy.types.Object, audit: Dict, out_dir: pathlib.Path, species_id: str, res: int = 384) -> List[pathlib.Path]:
    sc = bpy.context.scene
    sc.render.engine = 'CYCLES'
    sc.cycles.device = 'CPU'
    sc.cycles.samples = 16
    sc.cycles.use_denoising = False
    sc.cycles.max_bounces = 3
    sc.cycles.diffuse_bounces = 2
    sc.cycles.glossy_bounces = 2
    sc.cycles.sample_clamp_indirect = 2.0
    sc.render.resolution_x = res
    sc.render.resolution_y = res
    sc.render.resolution_percentage = 100
    sc.render.image_settings.file_format = 'PNG'
    sc.render.film_transparent = False
    sc.view_settings.view_transform = 'AgX' if 'AgX' in [i.identifier for i in sc.view_settings.bl_rna.properties['view_transform'].enum_items] else 'Filmic'
    sc.view_settings.exposure = 0.25

    if obj.data.materials and obj.data.materials[0].use_nodes:
        for n in obj.data.materials[0].node_tree.nodes:
            if n.type == 'BSDF_PRINCIPLED':
                n.inputs["Emission Strength"].default_value = 1.25

    world = bpy.data.worlds.new("QAWorld")
    sc.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs["Color"].default_value = (0.016, 0.020, 0.032, 1.0)
        bg.inputs["Strength"].default_value = 0.60

    dims = audit["dims"]
    cx, cy = audit["center_xy"]
    h = dims[2]
    max_span = max(dims[0], dims[1], dims[2])

    bpy.ops.mesh.primitive_cylinder_add(vertices=48, radius=max(1.0, max_span * 0.72), depth=0.04, location=(cx, cy, -0.02))
    floor = bpy.context.active_object
    fmat = bpy.data.materials.new("QAFloor")
    fmat.use_nodes = True
    fbsdf = fmat.node_tree.nodes["Principled BSDF"]
    fbsdf.inputs["Base Color"].default_value = (0.032, 0.036, 0.050, 1.0)
    fbsdf.inputs["Roughness"].default_value = 0.68
    floor.data.materials.append(fmat)

    target = Vector((cx, cy, h * 0.49))
    dist = max(2.2, max_span * 2.15)

    def _area(name, offset, power, size, color):
        ld = bpy.data.lights.new(name, type='AREA')
        ld.energy = power
        ld.size = size
        ld.color = color
        lo = bpy.data.objects.new(name, ld)
        sc.collection.objects.link(lo)
        loc = target + Vector(offset)
        lo.location = loc
        lo.rotation_euler = (target - loc).normalized().to_track_quat('-Z', 'Y').to_euler()

    s = max(0.85, max_span / 2.0)
    _area("Key",     ( 2.4 * s, -2.5 * s, 2.2 * s), 330.0 * s * s, 1.8 * s, (1.00, 0.96, 0.91))
    _area("Fill",    (-2.6 * s, -1.6 * s, 1.5 * s), 155.0 * s * s, 2.4 * s, (0.72, 0.84, 1.00))
    _area("Rim",     (-1.8 * s,  2.7 * s, 2.1 * s), 390.0 * s * s, 1.6 * s, (0.86, 0.80, 1.00))
    _area("BackKey", ( 2.2 * s,  2.4 * s, 1.5 * s), 185.0 * s * s, 1.8 * s, (0.85, 0.91, 1.00))

    cam_data = bpy.data.cameras.new("QACam")
    cam_data.lens = 50.0
    cam = bpy.data.objects.new("QACam", cam_data)
    sc.collection.objects.link(cam)
    sc.camera = cam

    views = [
        ("front34", Vector((0.46 * dist, -0.87 * dist, 0.14 * dist))),
        ("side",    Vector((0.99 * dist, -0.06 * dist, 0.08 * dist))),
    ]
    paths: List[pathlib.Path] = []
    for tag, offset in views:
        cam.location = target + offset
        cam.rotation_euler = (target - cam.location).normalized().to_track_quat('-Z', 'Y').to_euler()
        out_png = out_dir / f"{species_id}_{tag}.png"
        sc.render.filepath = str(out_png)
        bpy.ops.render.render(write_still=True)
        paths.append(out_png)
    return paths


def compose_contact_sheet(rows_data: List[Dict], out_path: pathlib.Path):
    tw, th = 384, 384
    pad = 8
    lbl_h = 34
    hdr_h = 64
    w = 2 * tw + 3 * pad
    h = hdr_h + len(rows_data) * (th + lbl_h + pad) + pad
    sheet = Image.new("RGB", (w, h), (11, 13, 20))
    draw = ImageDraw.Draw(sheet)
    draw.text((16, 15),
              "Bestiary Missing Batch A (8 New FBXs) — Re-imported Binary FBX v7400 · Cycles AgX 8x2 QA",
              fill=(236, 238, 248))
    for ci, col_lbl in enumerate(("FRONT 3/4 (-Y / Unity +Z)", "SIDE PROFILE (+X)")):
        draw.text((pad + ci * (tw + pad) + 12, 40), col_lbl, fill=(170, 188, 224))
    for ri, row in enumerate(rows_data):
        y0 = hdr_h + ri * (th + lbl_h + pad)
        for ci, png_path in enumerate(row["pngs"]):
            x0 = pad + ci * (tw + pad)
            if png_path.exists():
                im = Image.open(png_path).convert("RGB").resize((tw, th), Image.Resampling.LANCZOS)
                sheet.paste(im, (x0, y0))
        draw.rectangle([pad, y0 + th, w - pad, y0 + th + lbl_h], fill=(16, 19, 28))
        info = (f"{row['id']} | {row['tris']:,} tris | {row['size_mb']:.2f} MB | "
                f"{row['dims'][0]:.2f}x{row['dims'][1]:.2f}x{row['dims'][2]:.2f}m | {row['guid'][:12]}..")
        draw.text((pad + 12, y0 + th + 10), info, fill=(224, 218, 245))
    out_path.parent.mkdir(parents=True, exist_ok=True)
    sheet.save(out_path, format="PNG", optimize=True)


def parse_args():
    argv = sys.argv
    argv = argv[argv.index("--") + 1:] if "--" in argv else []
    p = argparse.ArgumentParser()
    p.add_argument("--only", type=str, default="")
    p.add_argument("--no-render", action="store_true")
    p.add_argument("--qa-out", type=str, default=str(QA_SHEET_DEFAULT))
    return p.parse_args(argv)


def main():
    args = parse_args()
    only_set = {s.strip() for s in args.only.split(",") if s.strip()} if args.only else None

    target_metas = [RESOURCES_DIR / (rel + ".meta") for _, rel, _, _ in SPECIES_SPECS]
    used_guids = collect_existing_guids(target_metas)
    tmp_root = pathlib.Path(tempfile.mkdtemp(prefix="pd_bestiary_a_"))
    rows_data: List[Dict] = []

    try:
        for species_id, rel_fbx, target_h, label in SPECIES_SPECS:
            if only_set and species_id not in only_set:
                continue
            bpy.ops.wm.read_factory_settings(use_empty=True)
            tex_dir = tmp_root / f"tex_{species_id}"
            tex_paths = build_species_atlas(species_id, tex_dir)
            mat = create_model_material(tex_paths)
            obj, src_tris, _dims = normalize_and_build_object(species_id, target_h, mat)

            out_fbx = RESOURCES_DIR / rel_fbx
            export_fbx(obj, out_fbx)

            guid = deterministic_unique_guid(rel_fbx, used_guids)
            out_meta = pathlib.Path(str(out_fbx) + ".meta")
            meta_txt = FBX_META_TEMPLATE.format(guid=guid).replace("\r\n", "\n")
            out_meta.write_bytes(meta_txt.encode("utf-8"))

            re_obj, audit = reimport_and_audit(out_fbx, species_id, target_h)
            pngs: List[pathlib.Path] = []
            if not args.no_render:
                pngs = render_2angles(re_obj, audit, tmp_root, species_id, res=384)

            nbytes = out_fbx.stat().st_size
            size_mb = nbytes / (1024 * 1024)
            rows_data.append({
                "id": species_id, "rel": rel_fbx, "label": label,
                "tris": audit["tris"], "src_tris": src_tris,
                "size_mb": size_mb, "bytes": nbytes,
                "dims": audit["dims"], "z": audit["world_z"],
                "scale": audit["scale"], "guid": guid, "pngs": pngs,
                "em_links": audit["em_links"], "fbx_ver": audit["fbx_ver"],
                "mats": audit["mats"], "imgs": len(audit["imgs"]),
            })
            print(f"[BUILT+AUDITED] {species_id}: v{audit['fbx_ver']} tris={audit['tris']} (src={src_tris}), "
                  f"loose={audit['loose_verts']}, size={size_mb:.2f}MB ({nbytes} B), "
                  f"dims=({audit['dims'][0]:.2f},{audit['dims'][1]:.2f},{audit['dims'][2]:.2f})m, "
                  f"z={audit['world_z']}, scale={audit['scale']}, mats={audit['mats']}, "
                  f"imgs={len(audit['imgs'])}, em_links={audit['em_links']}, guid={guid}")

        if not args.no_render and rows_data:
            qa_out = pathlib.Path(args.qa_out)
            compose_contact_sheet(rows_data, qa_out)
            print(f"[QA SHEET] {qa_out} ({qa_out.stat().st_size / 1024:.1f} KB)")
    finally:
        shutil.rmtree(tmp_root, ignore_errors=True)

    print("=== SUMMARY ===")
    for r in rows_data:
        print(f"  {r['id']} | {r['rel']} | tris={r['tris']} | {r['size_mb']:.2f} MB ({r['bytes']} B) | "
              f"W={r['dims'][0]:.2f} L={r['dims'][1]:.2f} H={r['dims'][2]:.3f}m | z={r['z']} | guid={r['guid']}")


if __name__ == "__main__":
    main()
