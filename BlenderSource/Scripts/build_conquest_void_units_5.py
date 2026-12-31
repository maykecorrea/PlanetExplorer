#!/usr/bin/env python3
"""
build_conquest_void_units_5.py
Procedural AAA Blender 4.0.2 generator for the 5 missing Archon/Void Conquest units:
  1. Game/Assets/Resources/Models/ArchonBase/Units/void_saqueador.fbx   (Melee Abyssal Raider, H=1.88m)
  2. Game/Assets/Resources/Models/ArchonBase/Units/void_espectro.fbx    (Ranged Phase Wraith, H=1.94m)
  3. Game/Assets/Resources/Models/ArchonBase/Units/void_tecela.fbx      (Caster/Healer Neon Weaver, H=1.86m)
  4. Game/Assets/Resources/Models/ArchonBase/Units/void_arcanista.fbx   (Siege AoE Plasma Arcanist, H=2.04m)
  5. Game/Assets/Resources/Models/ArchonBase/Units/void_holografico.fbx (Elite Profane Holographic Knight, H=2.24m)

Technical contract (matches void_drone.fbx & gen_archon_vorath.fbx conventions):
  - Binary FBX v7400, 1 joined static mesh (`obj.name = unit_id`), unrigged (0 armatures)
  - scale = (1, 1, 1), base flush at Blender Z=0.0 (Unity Y=0.0), facing -Y (Unity +Z)
  - Export: axis_forward='-Z', axis_up='Y', bake_space_transform=True,
            apply_scale_options='FBX_SCALE_ALL', mesh_smooth_type='FACE',
            path_mode='COPY', embed_textures=True, use_tspace=True
  - 1 material named `model` (Principled BSDF) with embedded 1024x1024 4x4 PBR atlas PNGs:
      _albedo (sRGB), _metallic (Non-Color), _roughness (Non-Color),
      _normal (Non-Color via Normal Map), _emissive (sRGB -> Emission Color)
  - Target 6k-11k tris each, ~1.2-1.8 MB each, zero loose vertices
  - Byte-identical void_drone.fbx.meta template with deterministic unique 32-hex GUIDs
    checked against ALL Game/Assets/**/*.meta (LF line endings)
  - Re-imports exported FBXs for automated audit + 5x3 dark-studio Cycles QA contact sheet
    (Front 3/4, Side Profile, Rear 3/4) under AgX with restrained emission
  - Cleans up all temporary PNG texture and render directories in finally block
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
    "t1_void_5_qa.png"
)

ATLAS_RES = 1024
TILE_GRID = 4
TILE_PX = ATLAS_RES // TILE_GRID  # 256
TILE_UV = 1.0 / TILE_GRID         # 0.25
TILE_PAD = 0.015                  # ~15px guard band inside each tile

ZONES: Dict[str, Tuple[int, int]] = {
    "ARMOR_MAIN":      (0, 0),
    "UNDERSUIT":       (1, 0),
    "TRIM_METAL":      (2, 0),
    "CLOTH":           (3, 0),
    "GLOW_MAIN":       (0, 1),
    "ARMOR_VEIN":      (1, 1),
    "GUNMETAL":        (2, 1),
    "DARK_RECESS":     (3, 1),
    "BLADE":           (0, 2),
    "SPECIAL_A":       (1, 2),
    "SPECIAL_B":       (2, 2),
    "DARK_VISOR":      (3, 2),
    "SILVER_EDGE":     (0, 3),
    "GLOW_ALT":        (1, 3),
    "ARMOR_SECONDARY": (2, 3),
    "FILIGREE_STOLE":  (3, 3),
}

UNIT_SPECS = [
    ("void_saqueador",   "Models/ArchonBase/Units/void_saqueador.fbx",   1.88, "Melee Abyssal Raider (HP 420, Sup 2)"),
    ("void_espectro",    "Models/ArchonBase/Units/void_espectro.fbx",    1.94, "Ranged Phase Wraith (HP 290, Sup 2)"),
    ("void_tecela",      "Models/ArchonBase/Units/void_tecela.fbx",      1.86, "Caster/Healer Neon Weaver (HP 260, Sup 2)"),
    ("void_arcanista",   "Models/ArchonBase/Units/void_arcanista.fbx",   2.04, "Siege AoE Plasma Arcanist (HP 370, Sup 3)"),
    ("void_holografico", "Models/ArchonBase/Units/void_holografico.fbx", 2.24, "Elite Holographic Knight (HP 660, Sup 3)"),
]

# Byte-identical template matching Game/Assets/Resources/Models/ArchonBase/Units/void_drone.fbx.meta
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
# Procedural Noise & 1024x1024 PBR Atlas Synthesis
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


def _glow_blur(mask: np.ndarray, radius: float = 3.2) -> np.ndarray:
    im = Image.fromarray(np.clip(mask * 255, 0, 255).astype(np.uint8), mode="L")
    return np.asarray(im.filter(ImageFilter.GaussianBlur(radius=radius)), dtype=np.float32) / 255.0


def _tile_panel_mask(sz: int, cols: int = 2, rows: int = 2, seam_w: float = 0.020) -> Tuple[np.ndarray, np.ndarray]:
    u = np.linspace(0.0, 1.0, sz, endpoint=False, dtype=np.float32)
    v = np.linspace(0.0, 1.0, sz, endpoint=False, dtype=np.float32)
    uu, vv = np.meshgrid(u, v)
    pu = np.abs(((uu * cols) % 1.0) - 0.5) * 2.0
    pv = np.abs(((vv * rows) % 1.0) - 0.5) * 2.0
    edge = np.maximum(pu, pv)
    seam = np.clip((edge - (1.0 - seam_w * 2.0)) / (seam_w * 1.4), 0.0, 1.0)
    bevel = 1.0 - np.clip((edge - (1.0 - seam_w * 5.2)) / (seam_w * 4.6), 0.0, 1.0)
    return seam, bevel


def _draw_cracks(sz: int, seed: int, count: int = 10, width: int = 2, branch_prob: float = 0.42) -> np.ndarray:
    img = Image.new("L", (sz, sz), 0)
    draw = ImageDraw.Draw(img)
    rng = random.Random(seed)
    for _ in range(count):
        x = rng.uniform(sz * 0.08, sz * 0.92)
        y = rng.uniform(sz * 0.08, sz * 0.92)
        ang = rng.uniform(0.0, math.tau)
        pts = [(x, y)]
        for _s in range(rng.randint(5, 10)):
            ang += rng.uniform(-0.68, 0.68)
            step = rng.uniform(sz * 0.04, sz * 0.11)
            x = max(8.0, min(sz - 9.0, x + math.cos(ang) * step))
            y = max(8.0, min(sz - 9.0, y + math.sin(ang) * step))
            pts.append((x, y))
            if rng.random() < branch_prob and len(pts) > 2:
                bx, by = x, y
                bang = ang + rng.choice([-1.0, 1.0]) * rng.uniform(0.55, 1.1)
                bpts = [(bx, by)]
                for _b in range(rng.randint(2, 4)):
                    bang += rng.uniform(-0.45, 0.45)
                    bstep = rng.uniform(sz * 0.03, sz * 0.07)
                    bx = max(8.0, min(sz - 9.0, bx + math.cos(bang) * bstep))
                    by = max(8.0, min(sz - 9.0, by + math.sin(bang) * bstep))
                    bpts.append((bx, by))
                draw.line(bpts, fill=185, width=max(1, width - 1))
        draw.line(pts, fill=255, width=width)
    return np.asarray(img, dtype=np.float32) / 255.0


def _tile_armor(
    sz: int,
    base: Sequence[float],
    dark: Sequence[float],
    edge_hi: Sequence[float],
    metal: float,
    rough_base: float,
    seed: int,
    cols: int = 2,
    rows: int = 2,
    panel_strength: float = 2.4,
    rivets: bool = False,
    aniso: bool = True,
) -> Dict[str, np.ndarray]:
    n1 = fbm_tile(sz, 4, 3, seed)
    n2 = fbm_tile(sz, 8, 2, seed + 19)
    seam, bevel = _tile_panel_mask(sz, cols, rows, 0.020)
    u = np.linspace(0.0, 1.0, sz, endpoint=False, dtype=np.float32)
    v = np.linspace(0.0, 1.0, sz, endpoint=False, dtype=np.float32)
    uu, vv = np.meshgrid(u, v)

    streak = 0.0
    if aniso:
        s0 = _hash_noise_2d(sz, sz, 16, seed + 31)
        streak = ((np.roll(s0, -2, axis=1) + s0 + np.roll(s0, 2, axis=1)) / 3.0 - 0.5) * 0.035

    h = 0.55 + bevel * 0.24 - seam * 0.40 + (n1 - 0.5) * 0.07 + (n2 - 0.5) * 0.035 + streak
    wear = np.clip((1.0 - bevel) * 1.25 - seam * 0.85, 0.0, 1.0)
    if rivets:
        pu = (uu * cols) % 1.0
        pv = (vv * rows) % 1.0
        for cx in (0.11, 0.89):
            for cy in (0.11, 0.89):
                d = np.sqrt((pu - cx) ** 2 + (pv - cy) ** 2)
                riv = np.clip(1.0 - d / 0.032, 0.0, 1.0)
                h += riv * 0.20
                wear = np.maximum(wear, riv * 0.55)

    albedo = _lerp_rgb(base, dark, seam * 0.82 + (1.0 - n1) * 0.20)
    albedo = albedo * (1.0 - wear[..., None] * 0.20) + _rgb(edge_hi) * (wear[..., None] * 0.32)
    metallic = np.full((sz, sz), metal, dtype=np.float32) * (1.0 - seam * 0.55)
    roughness = np.clip(rough_base + (1.0 - n1) * 0.10 + seam * 0.25 - wear * 0.07, 0.10, 0.94)
    return {
        "albedo": np.clip(albedo, 0, 1),
        "metallic": metallic,
        "roughness": roughness,
        "normal": height_to_normal(h, panel_strength),
        "emissive": np.zeros((sz, sz, 3), dtype=np.float32),
    }


def _tile_vein_armor(
    sz: int,
    base: Sequence[float],
    dark: Sequence[float],
    vein_rgb: Sequence[float],
    alt_rgb: Sequence[float],
    metal: float,
    rough: float,
    seed: int,
    count: int = 10,
) -> Dict[str, np.ndarray]:
    arm = _tile_armor(sz, base, dark, vein_rgb, metal, rough, seed, cols=2, rows=2, panel_strength=2.4)
    c1 = _draw_cracks(sz, seed + 101, count=count, width=2, branch_prob=0.40)
    c2 = _draw_cracks(sz, seed + 207, count=max(4, count // 2), width=2, branch_prob=0.28)
    halo1 = _glow_blur(c1, 2.8)
    halo2 = _glow_blur(c2, 2.6)
    # Restrained emissive intensity so obsidian stays rich and AgX preserves saturated hue
    em = (
        _rgb(vein_rgb) * (halo1[..., None] * 0.30 + c1[..., None] * 0.52)
        + _rgb(alt_rgb) * (halo2[..., None] * 0.26 + c2[..., None] * 0.48)
    )
    mask = np.clip(c1 + c2, 0.0, 1.0)
    albedo = arm["albedo"] * (1.0 - np.clip(halo1 + halo2, 0, 1)[..., None] * 0.30) + em * 0.65
    n_arm = fbm_tile(sz, 6, 2, seed + 7)
    normal = height_to_normal(0.55 + n_arm * 0.12 - mask * 0.38, 2.8)
    rough_m = np.clip(arm["roughness"] * (1.0 - mask * 0.68) + mask * 0.14, 0.10, 0.94)
    return {
        "albedo": np.clip(albedo, 0, 1),
        "metallic": arm["metallic"] * (1.0 - mask * 0.78),
        "roughness": rough_m,
        "normal": normal,
        "emissive": np.clip(em, 0, 0.92),
    }


def _tile_weave(
    sz: int,
    base: Sequence[float],
    alt: Sequence[float],
    metal: float,
    rough_base: float,
    freq: int,
    seed: int,
    hex_like: bool = False,
    hem_grad: Optional[Sequence[float]] = None,
) -> Dict[str, np.ndarray]:
    u = np.linspace(0.0, 1.0, sz, endpoint=False, dtype=np.float32)
    v = np.linspace(0.0, 1.0, sz, endpoint=False, dtype=np.float32)
    uu, vv = np.meshgrid(u, v)
    n = fbm_tile(sz, 4, 3, seed)
    n_hi = fbm_tile(sz, 8, 2, seed + 37)
    if hex_like:
        a = np.sin(uu * math.tau * freq) * np.sin(vv * math.tau * freq)
        b = np.sin((uu * 0.5 + vv * 0.866) * math.tau * freq)
        pat = np.clip(0.5 + 0.5 * (0.6 * a + 0.4 * b), 0.0, 1.0)
        h = 0.45 + pat * 0.28 + (n - 0.5) * 0.07
    else:
        # Smooth draped vertical silk folds + fine anisotropic satin fibers (no plaid moire!)
        folds = 0.5 + 0.5 * np.sin(uu * math.tau * 3.0 + n * 1.1)
        sub_folds = 0.5 + 0.5 * np.sin(uu * math.tau * 7.0 - n * 0.6)
        fiber = 0.5 + 0.5 * np.sin((vv * 10.0 + n_hi * 1.2) * math.tau)
        pat = np.clip(folds * 0.62 + sub_folds * 0.24 + fiber * 0.14, 0.0, 1.0)
        h = 0.34 + folds * 0.42 + sub_folds * 0.14 + (n - 0.5) * 0.08
    albedo = _lerp_rgb(alt, base, pat * 0.48 + n * 0.52)
    em = np.zeros((sz, sz, 3), dtype=np.float32)
    if not hex_like:
        hem = np.clip((vv - 0.78) / 0.22, 0.0, 1.0)
        if hem_grad is not None:
            albedo = albedo * (1.0 - hem[..., None] * 0.42) + _rgb(hem_grad) * (hem[..., None] * 0.48)
            em = _rgb(hem_grad) * (hem[..., None] ** 2.4 * 0.24)
        else:
            albedo = albedo * (1.0 - hem[..., None] * 0.42)
    rough = np.clip(rough_base + (1.0 - pat) * 0.08 + (1.0 - n) * 0.06, 0.18, 0.96)
    return {
        "albedo": np.clip(albedo, 0, 1),
        "metallic": np.full((sz, sz), metal, dtype=np.float32),
        "roughness": rough,
        "normal": height_to_normal(h, 2.2),
        "emissive": np.clip(em, 0, 0.85),
    }


def _tile_glow(
    sz: int,
    core_rgb: Sequence[float],
    mid_rgb: Sequence[float],
    hot_rgb: Sequence[float],
    scan_freq: float = 16.0,
    seed: int = 9,
    intensity: float = 0.82,
) -> Dict[str, np.ndarray]:
    u = np.linspace(0.0, 1.0, sz, endpoint=False, dtype=np.float32)
    v = np.linspace(0.0, 1.0, sz, endpoint=False, dtype=np.float32)
    uu, vv = np.meshgrid(u, v)
    n = fbm_tile(sz, 4, 2, seed)
    scan = 0.88 + 0.12 * np.sin(vv * math.tau * scan_freq + n * 1.8)
    radial = np.clip(1.0 - np.sqrt((uu - 0.5) ** 2 + (vv - 0.5) ** 2) * 1.35, 0.0, 1.0)
    energy = np.clip((0.52 + radial * 0.48) * scan + (n - 0.5) * 0.16, 0.0, 1.0)
    col = _lerp_rgb(mid_rgb, core_rgb, energy)
    hot_t = np.clip((energy - 0.78) * 3.2, 0.0, 1.0)[..., None]
    col = col * (1.0 - hot_t) + _rgb(hot_rgb) * hot_t
    return {
        "albedo": np.clip(col, 0, 1),
        "metallic": np.full((sz, sz), 0.12, dtype=np.float32),
        "roughness": np.full((sz, sz), 0.18, dtype=np.float32),
        "normal": height_to_normal(0.5 + 0.05 * n, 0.7),
        "emissive": np.clip(col * intensity, 0, 0.90),
    }


def _tile_blade(
    sz: int,
    spine_rgb: Sequence[float],
    mid_rgb: Sequence[float],
    edge_rgb: Sequence[float],
    hot_rgb: Sequence[float],
    metal_spine: float,
    seed: int,
    emit_from: float = 0.36,
) -> Dict[str, np.ndarray]:
    u = np.linspace(0.0, 1.0, sz, endpoint=False, dtype=np.float32)
    v = np.linspace(0.0, 1.0, sz, endpoint=False, dtype=np.float32)
    uu, vv = np.meshgrid(u, v)
    n = fbm_tile(sz, 5, 3, seed)
    arc = np.clip(np.sin((vv * 9.0 + n * 3.0) * math.pi) * 0.5 + 0.5, 0.0, 1.0) ** 4
    grad = np.clip(uu + (n - 0.5) * 0.14, 0.0, 1.0)
    col = _lerp_rgb(spine_rgb, mid_rgb, np.clip(grad / 0.54, 0, 1))
    t2 = np.clip((grad - 0.48) / 0.52, 0, 1)[..., None]
    col = col * (1.0 - t2) + _rgb(edge_rgb) * t2
    hot = np.clip((grad - 0.80) * 4.2 + arc * grad * 0.42, 0, 1)[..., None]
    col = col * (1.0 - hot * 0.55) + _rgb(hot_rgb) * (hot * 0.72)
    em_mask = np.clip((grad - emit_from) / max(1.0 - emit_from, 0.08), 0.0, 1.0) ** 1.35
    em_mask = np.clip(em_mask + arc * grad * 0.36, 0.0, 0.90)
    grind = np.clip(1.0 - np.abs(uu - 0.36) * 1.45, 0.0, 1.0)
    return {
        "albedo": np.clip(col, 0, 1),
        "metallic": np.clip(metal_spine * (1.0 - em_mask * 0.82), 0.06, 0.96),
        "roughness": np.clip(0.30 * (1.0 - em_mask * 0.60) + 0.10, 0.10, 0.52),
        "normal": height_to_normal(grind * 0.55 + n * 0.05, 2.2),
        "emissive": np.clip(col * em_mask[..., None] * 0.86, 0, 0.90),
    }


def _tile_crystal_facet(
    sz: int,
    deep_rgb: Sequence[float],
    mid_rgb: Sequence[float],
    hi_rgb: Sequence[float],
    emit_rgb: Sequence[float],
    seed: int,
    emit_amt: float = 0.42,
) -> Dict[str, np.ndarray]:
    rng = np.random.default_rng(seed)
    pts = rng.random((18, 2), dtype=np.float32)
    u = np.linspace(0.0, 1.0, sz, endpoint=False, dtype=np.float32)
    v = np.linspace(0.0, 1.0, sz, endpoint=False, dtype=np.float32)
    uu, vv = np.meshgrid(u, v)
    # Periodic Voronoi distance for crisp faceted hardlight crystals
    du = np.abs(uu[..., None] - pts[:, 0][None, None, :])
    du = np.minimum(du, 1.0 - du)
    dv = np.abs(vv[..., None] - pts[:, 1][None, None, :])
    dv = np.minimum(dv, 1.0 - dv)
    d2 = du * du + dv * dv
    idx = np.argsort(d2, axis=-1)
    d_near = np.sqrt(np.take_along_axis(d2, idx[..., :2], axis=-1))
    cell_id = idx[..., 0].astype(np.float32) / 17.0
    edge = np.clip(1.0 - (d_near[..., 1] - d_near[..., 0]) / 0.035, 0.0, 1.0)
    col = _lerp_rgb(deep_rgb, mid_rgb, 0.25 + 0.65 * cell_id)
    col = col * (1.0 - edge[..., None] * 0.45) + _rgb(hi_rgb) * (edge[..., None] * 0.72)
    em = _rgb(emit_rgb) * (edge[..., None] * 0.55 + (1.0 - cell_id)[..., None] * 0.35) * emit_amt
    h = 0.45 + cell_id * 0.35 - edge * 0.22
    return {
        "albedo": np.clip(col, 0, 1),
        "metallic": np.full((sz, sz), 0.38, dtype=np.float32),
        "roughness": np.clip(0.12 + cell_id * 0.14, 0.08, 0.34),
        "normal": height_to_normal(h, 2.8),
        "emissive": np.clip(em, 0, 0.78),
    }


def _tile_filigree_stole(
    sz: int,
    cloth_top: Sequence[float],
    cloth_bot: Sequence[float],
    trim_rgb: Sequence[float],
    rune_rgb: Sequence[float],
    rune_alt: Sequence[float],
    seed: int,
) -> Dict[str, np.ndarray]:
    w = _tile_weave(sz, cloth_top, cloth_bot, 0.05, 0.78, 18, seed)
    img = Image.new("L", (sz, sz), 0)
    draw = ImageDraw.Draw(img)
    draw.rectangle([12, 0, 28, sz], fill=255)
    draw.rectangle([sz - 28, 0, sz - 12, sz], fill=255)
    draw.rectangle([38, 0, 44, sz], fill=180)
    draw.rectangle([sz - 44, 0, sz - 38, sz], fill=180)
    draw.rectangle([12, sz - 32, sz - 12, sz - 20], fill=255)

    r_img = Image.new("L", (sz, sz), 0)
    rd = ImageDraw.Draw(r_img)
    cx = sz // 2
    for i, cy in enumerate(range(36, sz - 44, 54)):
        if i % 2 == 0:
            # Hexagonal rune diamond
            pts = [(cx + int(math.cos(a) * 19), cy + int(math.sin(a) * 19)) for a in [k * math.tau / 6.0 for k in range(6)]]
            rd.polygon(pts, outline=255, width=3)
            rd.ellipse([cx - 5, cy - 5, cx + 5, cy + 5], fill=255)
        else:
            rd.polygon([(cx, cy - 20), (cx + 15, cy), (cx, cy + 20), (cx - 15, cy)], outline=255, width=3)
            rd.line([(cx - 24, cy), (cx + 24, cy)], fill=200, width=2)

    gold = np.asarray(img, dtype=np.float32) / 255.0
    rune = np.asarray(r_img, dtype=np.float32) / 255.0
    halo = _glow_blur(rune, 3.0)
    vv = np.linspace(0.0, 1.0, sz, dtype=np.float32)[:, None]
    rcol = _lerp_rgb(rune_rgb, rune_alt, vv)
    em = rcol * (halo[..., None] * 0.42 + rune[..., None] * 0.68)
    albedo = w["albedo"] * (1.0 - gold[..., None]) + _rgb(trim_rgb) * gold[..., None]
    albedo = albedo * (1.0 - rune[..., None] * 0.35) + em * 0.72
    return {
        "albedo": np.clip(albedo, 0, 1),
        "metallic": np.clip(w["metallic"] + gold * 0.85, 0.0, 0.94),
        "roughness": np.clip(w["roughness"] * (1.0 - gold * 0.56) - rune * 0.35, 0.14, 0.92),
        "normal": height_to_normal(0.45 + gold * 0.25 + rune * 0.18, 2.2),
        "emissive": np.clip(em, 0, 0.86),
    }


def _tile_holo_sigil(
    sz: int,
    bg_rgb: Sequence[float],
    ring_rgb: Sequence[float],
    alt_rgb: Sequence[float],
) -> Dict[str, np.ndarray]:
    u = np.linspace(-1.0, 1.0, sz, dtype=np.float32)
    v = np.linspace(-1.0, 1.0, sz, dtype=np.float32)
    uu, vv = np.meshgrid(u, v)
    r = np.sqrt(uu * uu + vv * vv)
    ang = np.arctan2(vv, uu)
    r1 = np.exp(-((r - 0.80) / 0.045) ** 2)
    r2 = np.exp(-((r - 0.56) / 0.040) ** 2)
    r3 = np.exp(-((r - 0.32) / 0.042) ** 2)
    core = np.exp(-(r / 0.18) ** 2.2)
    spokes = (np.abs(np.cos(ang * 3.0)) > 0.92).astype(np.float32) * (r > 0.26) * (r < 0.82)
    col = _rgb(bg_rgb)
    col = col + _rgb(ring_rgb) * (r1 * 0.65 + r3 * 0.85 + core * 0.72)[..., None]
    col = col + _rgb(alt_rgb) * (r2 * 0.72 + spokes * 0.42)[..., None]
    em = _rgb(ring_rgb) * (r1 * 0.45 + r3 * 0.72 + core * 0.82)[..., None] + _rgb(alt_rgb) * (r2 * 0.60 + spokes * 0.28)[..., None]
    return {
        "albedo": np.clip(col, 0, 1),
        "metallic": np.clip(0.35 + r1 * 0.35, 0, 0.9),
        "roughness": np.full((sz, sz), 0.12, dtype=np.float32),
        "normal": height_to_normal(0.5 + r1 * 0.16 + r2 * 0.10 - r * 0.18, 2.2),
        "emissive": np.clip(em, 0, 0.88),
    }


def _tile_vents(sz: int, panel_rgb: Sequence[float], slot_rgb: Sequence[float], glow_rgb: Sequence[float], seed: int) -> Dict[str, np.ndarray]:
    u = np.linspace(0.0, 1.0, sz, endpoint=False, dtype=np.float32)
    v = np.linspace(0.0, 1.0, sz, endpoint=False, dtype=np.float32)
    uu, vv = np.meshgrid(u, v)
    n = fbm_tile(sz, 4, 2, seed)
    louver = np.sin(vv * math.tau * 9.0)
    in_slot = ((uu > 0.16) & (uu < 0.84) & (louver < -0.22)).astype(np.float32)
    glow_slit = ((uu > 0.22) & (uu < 0.78) & (louver < -0.58)).astype(np.float32)
    col = _lerp_rgb(panel_rgb, slot_rgb, in_slot * 0.90 + (1.0 - n) * 0.08)
    em = _rgb(glow_rgb) * _glow_blur(glow_slit, 2.4)[..., None] * 0.72
    return {
        "albedo": np.clip(col + em * 0.65, 0, 1),
        "metallic": np.full((sz, sz), 0.72, dtype=np.float32),
        "roughness": np.clip(0.32 + in_slot * 0.42, 0.16, 0.86),
        "normal": height_to_normal(0.70 - in_slot * 0.45 + n * 0.04, 3.0),
        "emissive": np.clip(em, 0, 0.85),
    }


def _tile_horn(sz: int, dark_rgb: Sequence[float], hi_rgb: Sequence[float], seed: int = 811) -> Dict[str, np.ndarray]:
    u = np.linspace(0.0, 1.0, sz, endpoint=False, dtype=np.float32)
    v = np.linspace(0.0, 1.0, sz, endpoint=False, dtype=np.float32)
    uu, vv = np.meshgrid(u, v)
    n = fbm_tile(sz, 6, 2, seed)
    ribs = 0.5 + 0.5 * np.sin(vv * math.tau * 15.0 + n * 1.2)
    col = _lerp_rgb(dark_rgb, hi_rgb, vv * 0.48 + ribs * 0.34 + n * 0.15)
    col = col * (1.0 - np.clip((vv - 0.62) / 0.38, 0, 1)[..., None] * 0.52)
    return {
        "albedo": np.clip(col, 0, 1),
        "metallic": np.full((sz, sz), 0.34, dtype=np.float32),
        "roughness": np.clip(0.46 - ribs * 0.10 + n * 0.12, 0.24, 0.78),
        "normal": height_to_normal(0.35 + ribs * 0.42 + n * 0.10, 2.8),
        "emissive": np.zeros((sz, sz, 3), dtype=np.float32),
    }


def _tile_tattered(sz: int, top_rgb: Sequence[float], bot_rgb: Sequence[float], seed: int, hem_glow: Optional[Sequence[float]] = None) -> Dict[str, np.ndarray]:
    return _tile_weave(sz, top_rgb, bot_rgb, 0.04, 0.86, 20, seed, hex_like=False, hem_grad=hem_glow)


def _tile_star_visor(sz: int, bg_rgb: Sequence[float], star_rgb: Sequence[float], alt_rgb: Sequence[float], mode: str = "star") -> Dict[str, np.ndarray]:
    u = np.linspace(-1.0, 1.0, sz, dtype=np.float32)
    v = np.linspace(-1.0, 1.0, sz, dtype=np.float32)
    uu, vv = np.meshgrid(u, v)
    if mode == "star":
        # 4-point abyssal star emblem inspired by card_saqueador
        ax, ay = np.abs(uu), np.abs(vv)
        star = np.clip(1.0 - (np.sqrt(ax) + np.sqrt(ay)) / 0.86, 0.0, 1.0)
        star = np.clip(star * 3.8, 0.0, 1.0)
        halo = _glow_blur(star, 6.0)
        col = _rgb(bg_rgb) + _rgb(alt_rgb) * halo[..., None] * 0.45 + _rgb(star_rgb) * star[..., None] * 0.90
        em = _rgb(alt_rgb) * halo[..., None] * 0.55 + _rgb(star_rgb) * star[..., None] * 0.82
    else:
        return _tile_holo_sigil(sz, bg_rgb, star_rgb, alt_rgb)
    return {
        "albedo": np.clip(col, 0, 1),
        "metallic": np.full((sz, sz), 0.72, dtype=np.float32),
        "roughness": np.full((sz, sz), 0.08, dtype=np.float32),
        "normal": height_to_normal(0.5 + star * 0.14, 1.4),
        "emissive": np.clip(em, 0, 0.88),
    }


def build_unit_atlas(unit_id: str, out_dir: pathlib.Path) -> Dict[str, pathlib.Path]:
    out_dir.mkdir(parents=True, exist_ok=True)
    sz = TILE_PX
    t: Dict[str, Dict[str, np.ndarray]] = {}

    if unit_id == "void_saqueador":
        # Obsidian-indigo curved plates, violet-amber conduits, bronze-amber trims
        violet = (0.62, 0.20, 0.96)
        amber = (1.00, 0.56, 0.16)
        hot_va = (0.94, 0.78, 1.00)
        bronze = (0.72, 0.49, 0.22)
        bronze_hi = (0.96, 0.72, 0.34)
        t["ARMOR_MAIN"]      = _tile_armor(sz, (0.14, 0.12, 0.20), (0.05, 0.04, 0.09), (0.36, 0.30, 0.48), 0.84, 0.28, 201, 2, 2, 2.6, True)
        t["UNDERSUIT"]       = _tile_weave(sz, (0.11, 0.10, 0.16), (0.04, 0.04, 0.07), 0.22, 0.62, 22, 202, hex_like=True)
        t["TRIM_METAL"]      = _tile_armor(sz, bronze, (0.34, 0.21, 0.08), bronze_hi, 0.92, 0.24, 203, 2, 1, 2.0, False)
        t["CLOTH"]           = _tile_tattered(sz, (0.20, 0.11, 0.26), (0.07, 0.04, 0.11), 204, hem_glow=(0.56, 0.22, 0.78))
        t["GLOW_MAIN"]       = _tile_glow(sz, violet, (0.28, 0.06, 0.52), hot_va, 16.0, 205, 0.82)
        t["ARMOR_VEIN"]      = _tile_vein_armor(sz, (0.13, 0.11, 0.19), (0.04, 0.04, 0.08), violet, amber, 0.82, 0.28, 206, count=10)
        t["GUNMETAL"]        = _tile_armor(sz, (0.22, 0.20, 0.26), (0.08, 0.07, 0.12), (0.48, 0.44, 0.54), 0.88, 0.30, 207, 2, 2, 2.4, True)
        t["DARK_RECESS"]     = _tile_armor(sz, (0.05, 0.04, 0.07), (0.02, 0.02, 0.03), (0.12, 0.10, 0.16), 0.28, 0.72, 208, 1, 1, 0.8, False, False)
        t["BLADE"]           = _tile_blade(sz, (0.08, 0.06, 0.12), (0.48, 0.14, 0.82), amber, (1.0, 0.84, 0.56), 0.86, 209, 0.38)
        t["SPECIAL_A"]       = _tile_star_visor(sz, (0.04, 0.04, 0.08), (0.56, 0.90, 1.00), violet, mode="star")
        t["SPECIAL_B"]       = _tile_horn(sz, (0.08, 0.07, 0.12), (0.34, 0.28, 0.44), 211)
        t["DARK_VISOR"]      = _tile_armor(sz, (0.04, 0.04, 0.08), (0.02, 0.02, 0.04), (0.24, 0.20, 0.36), 0.70, 0.09, 212, 1, 1, 0.5, False, False)
        t["SILVER_EDGE"]     = _tile_armor(sz, (0.64, 0.60, 0.72), (0.32, 0.28, 0.38), (0.90, 0.86, 0.96), 0.93, 0.20, 213, 1, 1, 1.2, False)
        t["GLOW_ALT"]        = _tile_glow(sz, amber, (0.58, 0.22, 0.04), (1.00, 0.86, 0.58), 18.0, 214, 0.84)
        t["ARMOR_SECONDARY"] = _tile_armor(sz, (0.20, 0.17, 0.27), (0.08, 0.07, 0.13), (0.44, 0.38, 0.56), 0.76, 0.34, 215, 2, 2, 2.2, False)
        t["FILIGREE_STOLE"]  = _tile_filigree_stole(sz, (0.16, 0.09, 0.22), (0.06, 0.03, 0.10), bronze, violet, amber, 216)

    elif unit_id == "void_espectro":
        # Spectral navy-obsidian cloak, silver-lunar trims, cyan-violet rift halo & phase rails
        cyan = (0.18, 0.86, 1.00)
        violet = (0.62, 0.28, 1.00)
        silver = (0.66, 0.74, 0.84)
        t["ARMOR_MAIN"]      = _tile_armor(sz, (0.13, 0.16, 0.26), (0.05, 0.06, 0.12), (0.34, 0.42, 0.58), 0.78, 0.30, 301, 2, 2, 2.4, False)
        t["UNDERSUIT"]       = _tile_weave(sz, (0.09, 0.11, 0.18), (0.04, 0.05, 0.09), 0.22, 0.66, 22, 302, hex_like=True)
        t["TRIM_METAL"]      = _tile_armor(sz, silver, (0.30, 0.36, 0.46), (0.90, 0.94, 1.00), 0.92, 0.20, 303, 2, 1, 1.8, False)
        t["CLOTH"]           = _tile_tattered(sz, (0.14, 0.16, 0.28), (0.05, 0.06, 0.13), 304, hem_glow=(0.24, 0.64, 0.92))
        t["GLOW_MAIN"]       = _tile_glow(sz, cyan, (0.08, 0.36, 0.68), (0.76, 0.98, 1.00), 22.0, 305, 0.84)
        t["ARMOR_VEIN"]      = _tile_vein_armor(sz, (0.12, 0.15, 0.24), (0.04, 0.06, 0.11), cyan, violet, 0.76, 0.30, 306, count=9)
        t["GUNMETAL"]        = _tile_armor(sz, (0.20, 0.24, 0.32), (0.08, 0.10, 0.15), (0.48, 0.54, 0.64), 0.88, 0.28, 307, 2, 2, 2.4, True)
        t["DARK_RECESS"]     = _tile_armor(sz, (0.04, 0.05, 0.09), (0.01, 0.02, 0.04), (0.12, 0.15, 0.22), 0.22, 0.76, 308, 1, 1, 0.8, False, False)
        t["BLADE"]           = _tile_blade(sz, (0.08, 0.10, 0.18), (0.22, 0.58, 0.94), violet, (0.80, 0.96, 1.00), 0.74, 309, 0.28)
        t["SPECIAL_A"]       = _tile_holo_sigil(sz, (0.04, 0.06, 0.14), cyan, violet)
        t["SPECIAL_B"]       = _tile_tattered(sz, (0.19, 0.12, 0.30), (0.07, 0.04, 0.14), 311, hem_glow=(0.56, 0.26, 0.92))
        t["DARK_VISOR"]      = _tile_armor(sz, (0.04, 0.05, 0.09), (0.02, 0.02, 0.04), (0.22, 0.32, 0.48), 0.64, 0.10, 312, 1, 1, 0.5, False, False)
        t["SILVER_EDGE"]     = _tile_armor(sz, (0.72, 0.78, 0.88), (0.36, 0.42, 0.52), (0.94, 0.97, 1.00), 0.95, 0.16, 313, 1, 1, 1.2, False)
        t["GLOW_ALT"]        = _tile_glow(sz, violet, (0.30, 0.06, 0.62), (0.94, 0.76, 1.00), 18.0, 314, 0.80)
        t["ARMOR_SECONDARY"] = _tile_armor(sz, (0.20, 0.23, 0.34), (0.08, 0.10, 0.17), (0.44, 0.50, 0.66), 0.72, 0.34, 315, 2, 2, 2.0, False)
        t["FILIGREE_STOLE"]  = _tile_filigree_stole(sz, (0.13, 0.14, 0.26), (0.05, 0.05, 0.12), silver, cyan, violet, 316)

    elif unit_id == "void_tecela":
        # Ornate plum-obsidian robe, rose-bronze filigree, emerald-violet neon filaments & crystal prism
        emerald = (0.14, 0.94, 0.62)
        violet = (0.72, 0.28, 1.00)
        rosegold = (0.78, 0.58, 0.42)
        t["ARMOR_MAIN"]      = _tile_armor(sz, (0.19, 0.13, 0.27), (0.08, 0.05, 0.13), (0.46, 0.34, 0.58), 0.76, 0.28, 401, 2, 2, 2.2, False)
        t["UNDERSUIT"]       = _tile_weave(sz, (0.14, 0.10, 0.22), (0.06, 0.04, 0.10), 0.18, 0.72, 20, 402, hex_like=True)
        t["TRIM_METAL"]      = _tile_armor(sz, rosegold, (0.38, 0.25, 0.16), (0.98, 0.82, 0.64), 0.92, 0.22, 403, 2, 1, 1.8, False)
        t["CLOTH"]           = _tile_tattered(sz, (0.19, 0.11, 0.28), (0.07, 0.04, 0.13), 404, hem_glow=(0.14, 0.54, 0.46))
        t["GLOW_MAIN"]       = _tile_glow(sz, emerald, (0.05, 0.44, 0.32), (0.76, 1.00, 0.90), 18.0, 405, 0.82)
        t["ARMOR_VEIN"]      = _tile_vein_armor(sz, (0.17, 0.12, 0.25), (0.07, 0.04, 0.12), violet, emerald, 0.74, 0.28, 406, count=10)
        t["GUNMETAL"]        = _tile_armor(sz, (0.28, 0.24, 0.34), (0.11, 0.09, 0.15), (0.58, 0.50, 0.66), 0.82, 0.28, 407, 2, 2, 2.0, False)
        t["DARK_RECESS"]     = _tile_armor(sz, (0.06, 0.04, 0.09), (0.02, 0.01, 0.04), (0.15, 0.11, 0.22), 0.20, 0.76, 408, 1, 1, 0.8, False, False)
        t["BLADE"]           = _tile_crystal_facet(sz, (0.14, 0.32, 0.40), (0.18, 0.82, 0.68), (0.86, 0.98, 0.96), emerald, 409, 0.48)
        t["SPECIAL_A"]       = _tile_crystal_facet(sz, (0.24, 0.12, 0.38), (0.68, 0.34, 0.94), (0.96, 0.86, 1.00), violet, 410, 0.44)
        t["SPECIAL_B"]       = _tile_weave(sz, (0.16, 0.50, 0.52), (0.30, 0.14, 0.44), 0.18, 0.46, 16, 411, hex_like=False, hem_grad=(0.14, 0.68, 0.52))
        t["DARK_VISOR"]      = _tile_armor(sz, (0.66, 0.62, 0.76), (0.36, 0.32, 0.46), (0.88, 0.84, 0.96), 0.10, 0.46, 412, 1, 1, 0.4, False, False)  # porcelain mask
        t["SILVER_EDGE"]     = _tile_armor(sz, (0.74, 0.70, 0.82), (0.38, 0.34, 0.46), (0.96, 0.94, 1.00), 0.92, 0.18, 413, 1, 1, 1.2, False)
        t["GLOW_ALT"]        = _tile_glow(sz, violet, (0.36, 0.06, 0.62), (0.96, 0.78, 1.00), 16.0, 414, 0.82)
        t["ARMOR_SECONDARY"] = _tile_armor(sz, (0.26, 0.18, 0.36), (0.11, 0.07, 0.17), (0.56, 0.42, 0.70), 0.66, 0.32, 415, 2, 2, 2.0, False)
        t["FILIGREE_STOLE"]  = _tile_filigree_stole(sz, (0.20, 0.11, 0.30), (0.08, 0.04, 0.14), rosegold, emerald, violet, 416)

    elif unit_id == "void_arcanista":
        # Heavy obsidian-charcoal siege armor, crimson silk robe, gold trim, amber & cyan plasma orbs
        amber = (1.00, 0.56, 0.14)
        plasma = (0.24, 0.76, 1.00)
        gold = (0.78, 0.58, 0.24)
        t["ARMOR_MAIN"]      = _tile_armor(sz, (0.13, 0.12, 0.16), (0.05, 0.04, 0.07), (0.38, 0.34, 0.34), 0.86, 0.28, 501, 2, 2, 2.8, True)
        t["UNDERSUIT"]       = _tile_weave(sz, (0.22, 0.07, 0.09), (0.09, 0.03, 0.04), 0.10, 0.78, 16, 502, hex_like=False)
        t["TRIM_METAL"]      = _tile_armor(sz, gold, (0.38, 0.26, 0.09), (1.00, 0.82, 0.42), 0.93, 0.22, 503, 2, 1, 2.0, False)
        t["CLOTH"]           = _tile_tattered(sz, (0.28, 0.07, 0.09), (0.10, 0.02, 0.03), 504, hem_glow=(0.56, 0.22, 0.08))
        t["GLOW_MAIN"]       = _tile_glow(sz, amber, (0.62, 0.20, 0.04), (1.00, 0.88, 0.60), 16.0, 505, 0.84)
        t["ARMOR_VEIN"]      = _tile_vein_armor(sz, (0.13, 0.12, 0.16), (0.05, 0.04, 0.07), amber, plasma, 0.84, 0.28, 506, count=11)
        t["GUNMETAL"]        = _tile_armor(sz, (0.22, 0.20, 0.24), (0.08, 0.07, 0.10), (0.50, 0.46, 0.50), 0.90, 0.28, 507, 2, 2, 2.6, True)
        t["DARK_RECESS"]     = _tile_armor(sz, (0.05, 0.04, 0.05), (0.02, 0.01, 0.02), (0.14, 0.11, 0.12), 0.26, 0.74, 508, 1, 1, 0.8, False, False)
        t["BLADE"]           = _tile_blade(sz, (0.12, 0.09, 0.12), (0.78, 0.36, 0.10), amber, (1.00, 0.88, 0.58), 0.84, 509, 0.34)
        t["SPECIAL_A"]       = _tile_vents(sz, (0.15, 0.13, 0.17), (0.04, 0.03, 0.04), amber, 510)
        t["SPECIAL_B"]       = _tile_horn(sz, (0.10, 0.08, 0.10), (0.42, 0.34, 0.26), 511)
        t["DARK_VISOR"]      = _tile_armor(sz, (0.04, 0.04, 0.06), (0.01, 0.01, 0.02), (0.24, 0.20, 0.26), 0.70, 0.09, 512, 1, 1, 0.5, False, False)
        t["SILVER_EDGE"]     = _tile_armor(sz, (0.64, 0.60, 0.58), (0.32, 0.28, 0.28), (0.90, 0.86, 0.84), 0.93, 0.20, 513, 1, 1, 1.2, False)
        t["GLOW_ALT"]        = _tile_glow(sz, plasma, (0.08, 0.30, 0.68), (0.78, 0.96, 1.00), 20.0, 514, 0.84)
        t["ARMOR_SECONDARY"] = _tile_armor(sz, (0.22, 0.16, 0.17), (0.09, 0.06, 0.07), (0.48, 0.38, 0.34), 0.82, 0.32, 515, 2, 2, 2.4, True)
        t["FILIGREE_STOLE"]  = _tile_filigree_stole(sz, (0.28, 0.07, 0.09), (0.10, 0.02, 0.03), gold, amber, plasma, 516)

    else:  # void_holografico
        # Towering profane hardlight knight: deep obsidian-slate & crystalline cyan hardlight, pale gold filigree, profane violet accent
        cyan = (0.20, 0.86, 1.00)
        violet = (0.68, 0.28, 1.00)
        gold = (0.86, 0.72, 0.36)
        t["ARMOR_MAIN"]      = _tile_armor(sz, (0.12, 0.18, 0.26), (0.05, 0.07, 0.12), (0.46, 0.72, 0.84), 0.84, 0.25, 601, 2, 2, 2.4, False)
        t["UNDERSUIT"]       = _tile_weave(sz, (0.09, 0.12, 0.19), (0.03, 0.05, 0.09), 0.44, 0.46, 22, 602, hex_like=True)
        t["TRIM_METAL"]      = _tile_armor(sz, gold, (0.44, 0.34, 0.14), (1.00, 0.90, 0.58), 0.94, 0.19, 603, 2, 1, 1.8, False)
        t["CLOTH"]           = _tile_tattered(sz, (0.11, 0.16, 0.26), (0.04, 0.06, 0.13), 604, hem_glow=(0.18, 0.58, 0.80))
        t["GLOW_MAIN"]       = _tile_glow(sz, cyan, (0.08, 0.40, 0.68), (0.82, 0.98, 1.00), 20.0, 605, 0.78)
        t["ARMOR_VEIN"]      = _tile_vein_armor(sz, (0.12, 0.18, 0.26), (0.05, 0.07, 0.12), cyan, violet, 0.82, 0.24, 606, count=10)
        t["GUNMETAL"]        = _tile_armor(sz, (0.20, 0.26, 0.34), (0.08, 0.10, 0.16), (0.52, 0.62, 0.72), 0.88, 0.26, 607, 2, 2, 2.2, False)
        t["DARK_RECESS"]     = _tile_armor(sz, (0.05, 0.06, 0.10), (0.02, 0.02, 0.04), (0.14, 0.20, 0.28), 0.32, 0.68, 608, 1, 1, 0.8, False, False)
        t["BLADE"]           = _tile_blade(sz, (0.14, 0.28, 0.38), (0.20, 0.80, 0.96), violet, (0.86, 0.98, 1.00), 0.68, 609, 0.24)
        t["SPECIAL_A"]       = _tile_crystal_facet(sz, (0.12, 0.34, 0.48), (0.22, 0.70, 0.84), (0.82, 0.96, 1.00), cyan, 610, 0.34)
        t["SPECIAL_B"]       = _tile_holo_sigil(sz, (0.05, 0.09, 0.19), cyan, violet)
        t["DARK_VISOR"]      = _tile_armor(sz, (0.48, 0.56, 0.66), (0.22, 0.28, 0.38), (0.84, 0.90, 0.96), 0.86, 0.14, 612, 1, 1, 0.8, False, False)
        t["SILVER_EDGE"]     = _tile_armor(sz, (0.76, 0.84, 0.92), (0.38, 0.46, 0.56), (0.96, 0.98, 1.00), 0.95, 0.15, 613, 1, 1, 1.0, False)
        t["GLOW_ALT"]        = _tile_glow(sz, violet, (0.30, 0.08, 0.62), (0.94, 0.78, 1.00), 18.0, 614, 0.78)
        t["ARMOR_SECONDARY"] = _tile_armor(sz, (0.19, 0.26, 0.34), (0.08, 0.11, 0.17), (0.58, 0.74, 0.86), 0.84, 0.24, 615, 2, 2, 2.0, False)
        t["FILIGREE_STOLE"]  = _tile_filigree_stole(sz, (0.11, 0.18, 0.30), (0.04, 0.07, 0.15), gold, cyan, violet, 616)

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
        p = out_dir / f"{unit_id}_{name}.png"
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
# UV & Curved Sculpting BMesh Helpers (NO Boxy Silhouettes!)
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


def _box_uv(bm: bmesh.types.BMesh, faces: Sequence[bmesh.types.BMFace], zone: str, scale: float = 2.4):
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
    uv_flip_v: bool = False,
    smooth: bool = True,
) -> List[bmesh.types.BMFace]:
    uv_l = _uv_layer(bm)
    nr, ns = len(rings), len(rings[0])
    verts = [[bm.verts.new(p) for p in r] for r in rings]
    faces: List[bmesh.types.BMFace] = []
    cols = ns if close_u else (ns - 1)
    for r in range(nr - 1):
        v0, v1 = r / max(nr - 1, 1), (r + 1) / max(nr - 1, 1)
        if uv_flip_v:
            v0, v1 = 1.0 - v0, 1.0 - v1
        for s in range(cols):
            sn = (s + 1) % ns
            u0, u1 = s / max(cols, 1), (s + 1) / max(cols, 1)
            try:
                f = bm.faces.new((verts[r][s], verts[r][sn], verts[r + 1][sn], verts[r + 1][s]))
                f.smooth = smooth
                for lp, uv in zip(f.loops, [tile_uv(zone, u0, v0), tile_uv(zone, u1, v0), tile_uv(zone, u1, v1), tile_uv(zone, u0, v1)]):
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
                    lp[uv_l].uv = tile_uv(zone, 0.5, 0.05)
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
                    lp[uv_l].uv = tile_uv(zone, 0.5, 0.95)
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
    front_pinch: float = 0.0,
    sq_power: float = 1.0,
    wave_amp: float = 0.0,
    wave_freq: int = 0,
    phase: float = 0.0,
) -> List[Vector]:
    rot = Euler(rot_euler, "XYZ").to_matrix()
    pts: List[Vector] = []
    for i in range(sides):
        ang = (i / sides) * math.tau + phase
        ca, sa = math.cos(ang), math.sin(ang)
        if sq_power != 1.0:
            ca = math.copysign(abs(ca) ** sq_power, ca)
            sa = math.copysign(abs(sa) ** sq_power, sa)
        rm = 1.0 + (wave_amp * math.cos(ang * wave_freq) if wave_freq > 0 else 0.0)
        x, y = ca * rx * rm, sa * ry * rm
        if front_pinch != 0.0 and sa < 0.0:
            x *= (1.0 - front_pinch * (-sa) * 0.28)
            y -= front_pinch * ((-sa) ** 1.55) * ry * 0.24
        pts.append(center + rot @ Vector((x, y, 0.0)))
    return pts


def add_tube(
    bm: bmesh.types.BMesh,
    pts: Sequence[Vector],
    radii: Sequence[Tuple[float, float] | float],
    sides: int,
    zone: str,
    cap_bottom: bool = True,
    cap_top: bool = True,
    sq_power: float = 1.0,
    rib_amp: float = 0.0,
    smooth: bool = True,
    uv_flip_v: bool = False,
) -> List[bmesh.types.BMFace]:
    frames = _parallel_frames(pts)
    rseq = [float(radii)] * len(pts) if isinstance(radii, (int, float)) else list(radii)
    rings: List[List[Vector]] = []
    for i, (p, (_t, n, b)) in enumerate(zip(pts, frames)):
        rv = rseq[min(i, len(rseq) - 1)]
        rx, ry = (rv, rv) if isinstance(rv, (int, float)) else rv
        if rib_amp != 0.0:
            m = 1.0 + rib_amp * math.sin(i * 1.9)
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
    return add_loft(bm, rings, zone, True, cap_bottom, cap_top, uv_flip_v=uv_flip_v, smooth=smooth)


def add_bevel_shell(
    bm: bmesh.types.BMesh,
    center: Vector,
    size: Tuple[float, float, float],
    zone: str,
    rot_euler: Tuple[float, float, float] = (0.0, 0.0, 0.0),
    bevel: float = 0.014,
    segs: int = 2,
    taper_top: Tuple[float, float] = (1.0, 1.0),
    arch_y: float = 0.0,
    uv_scale: float = 2.6,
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
        nf.smooth = True
        new_faces.append(nf)
    bm.normal_update()
    _box_uv(bm, new_faces, zone, scale=uv_scale)
    temp.free()
    return new_faces


def add_sphere(
    bm: bmesh.types.BMesh,
    center: Vector,
    radii: Tuple[float, float, float] | float,
    zone: str,
    segs: int = 16,
    rings: int = 10,
    rot_euler: Tuple[float, float, float] = (0.0, 0.0, 0.0),
    planar_front_uv: bool = False,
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
        nf.smooth = True
        if planar_front_uv:
            for lp in nf.loops:
                loc = rot.inverted() @ (lp.vert.co - center)
                lp[uv_l].uv = tile_uv(zone, 0.5 + loc.x / max(2.0 * rx, 1e-4), 0.5 + loc.z / max(2.0 * rz, 1e-4))
        new_faces.append(nf)
    if not planar_front_uv:
        bm.normal_update()
        _box_uv(bm, new_faces, zone, scale=2.2)
    temp.free()
    return new_faces


def add_torus(
    bm: bmesh.types.BMesh,
    center: Vector,
    major_r: float,
    minor_rx: float,
    minor_ry: float,
    maj_segs: int,
    min_segs: int,
    zone: str,
    rot_euler: Tuple[float, float, float] = (0.0, 0.0, 0.0),
    arc_start: float = 0.0,
    arc_end: float = math.tau,
    rect_power: float = 1.0,
) -> List[bmesh.types.BMFace]:
    closed = abs((arc_end - arc_start) - math.tau) < 1e-3
    rot = Euler(rot_euler, "XYZ").to_matrix()
    rings: List[List[Vector]] = []
    steps = maj_segs if closed else (maj_segs + 1)
    for i in range(steps):
        ang = arc_start + (i / maj_segs) * (arc_end - arc_start)
        rad = Vector((math.cos(ang), math.sin(ang), 0.0))
        up = Vector((0.0, 0.0, 1.0))
        c = rad * major_r
        ring: List[Vector] = []
        for j in range(min_segs):
            pa = (j / min_segs) * math.tau
            cp, sp = math.cos(pa), math.sin(pa)
            if rect_power != 1.0:
                cp = math.copysign(abs(cp) ** rect_power, cp)
                sp = math.copysign(abs(sp) ** rect_power, sp)
            ring.append(center + rot @ (c + rad * (cp * minor_rx) + up * (sp * minor_ry)))
        rings.append(ring)
    if closed:
        rings.append(rings[0])
    return add_loft(bm, rings, zone, True, not closed, not closed, smooth=True)


def add_curved_plate(
    bm: bmesh.types.BMesh,
    cols: int,
    rows: int,
    pos_fn: Callable[[float, float], Vector],
    zone: str,
    thickness: float = 0.016,
    tatter_fn: Optional[Callable[[float], float]] = None,
    smooth: bool = True,
) -> List[bmesh.types.BMFace]:
    """Double-sided curved solidified armor plate, cloak, scarf, or wing blade."""
    uv_l = _uv_layer(bm)
    grid: List[List[Vector]] = []
    for r in range(rows + 1):
        v = r / rows
        row_pts: List[Vector] = []
        for c in range(cols + 1):
            u = c / cols
            tv = v * (tatter_fn(u) if tatter_fn else 1.0)
            row_pts.append(pos_fn(u, tv))
        grid.append(row_pts)
    fv: List[List[bmesh.types.BMVert]] = []
    bv: List[List[bmesh.types.BMVert]] = []
    for r in range(rows + 1):
        fr, br = [], []
        for c in range(cols + 1):
            p = grid[r][c]
            pu = grid[r][min(cols, c + 1)] - grid[r][max(0, c - 1)]
            pv = grid[min(rows, r + 1)][c] - grid[max(0, r - 1)][c]
            n = pu.cross(pv)
            n = n.normalized() if n.length > 1e-6 else Vector((0, 1, 0))
            fr.append(bm.verts.new(p + n * (thickness * 0.5)))
            br.append(bm.verts.new(p - n * (thickness * 0.5)))
        fv.append(fr)
        bv.append(br)
    faces: List[bmesh.types.BMFace] = []
    for r in range(rows):
        v0, v1 = 1.0 - r / rows, 1.0 - (r + 1) / rows
        for c in range(cols):
            u0, u1 = c / cols, (c + 1) / cols
            try:
                f1 = bm.faces.new((fv[r][c], fv[r][c + 1], fv[r + 1][c + 1], fv[r + 1][c]))
                f2 = bm.faces.new((bv[r][c + 1], bv[r][c], bv[r + 1][c], bv[r + 1][c + 1]))
                for f, uvs in (
                    (f1, [tile_uv(zone, u0, v0), tile_uv(zone, u1, v0), tile_uv(zone, u1, v1), tile_uv(zone, u0, v1)]),
                    (f2, [tile_uv(zone, u1, v0), tile_uv(zone, u0, v0), tile_uv(zone, u0, v1), tile_uv(zone, u1, v1)]),
                ):
                    f.smooth = smooth
                    for lp, uv in zip(f.loops, uvs):
                        lp[uv_l].uv = uv
                    faces.append(f)
            except ValueError:
                pass
    def _stitch(a0, a1, b0, b1):
        try:
            f = bm.faces.new((a0, a1, b1, b0))
            f.smooth = smooth
            for lp in f.loops:
                lp[uv_l].uv = tile_uv(zone, 0.5, 0.14)
            faces.append(f)
        except ValueError:
            pass
    for c in range(cols):
        _stitch(fv[0][c + 1], fv[0][c], bv[0][c + 1], bv[0][c])
        _stitch(fv[rows][c], fv[rows][c + 1], bv[rows][c], bv[rows][c + 1])
    for r in range(rows):
        _stitch(fv[r][0], fv[r + 1][0], bv[r][0], bv[r + 1][0])
        _stitch(fv[r + 1][cols], fv[r][cols], bv[r + 1][cols], bv[r][cols])
    return faces


def add_blade(
    bm: bmesh.types.BMesh,
    base: Vector,
    fwd: Vector,
    edge_dir: Vector,
    length: float,
    widths: Sequence[float],
    thick: float,
    zone: str,
    curve: float = 0.0,
    serrated: float = 0.0,
    double_edge: bool = False,
) -> List[bmesh.types.BMFace]:
    fwd = fwd.normalized()
    edge = (edge_dir - fwd * edge_dir.dot(fwd)).normalized()
    side = fwd.cross(edge).normalized()
    uv_l = _uv_layer(bm)
    nr = len(widths)
    rings: List[List[Vector]] = []
    for i in range(nr):
        t = i / max(nr - 1, 1)
        w = widths[i]
        c_off = curve * math.sin(t * math.pi * 0.90) * t * length
        center = base + fwd * (t * length) + edge * c_off
        th = thick * (1.0 - 0.80 * (t ** 1.35))
        serr = serrated * w * (0.5 + 0.5 * math.sin(t * math.tau * 5.0)) if (serrated > 0 and 0.14 < t < 0.88) else 0.0
        if i == nr - 1:
            tip = center + edge * (w * 0.06 if double_edge else w * 0.18)
            rings.append([tip, tip, tip, tip])
        elif double_edge:
            rings.append([
                center - edge * (w * 0.52),
                center + side * (th * 0.5),
                center + edge * (w * 0.52),
                center - side * (th * 0.5),
            ])
        else:
            rings.append([
                center - edge * (w * 0.28),
                center + edge * (w * 0.18) + side * (th * 0.5),
                center + edge * (w * 0.72 + serr),
                center + edge * (w * 0.18) - side * (th * 0.5),
            ])
    verts = [[bm.verts.new(p) for p in r] for r in rings]
    u_coords = [0.96, 0.24, 0.96, 0.24] if double_edge else [0.05, 0.36, 0.97, 0.36]
    faces: List[bmesh.types.BMFace] = []
    for r in range(nr - 1):
        v0, v1 = r / max(nr - 1, 1), (r + 1) / max(nr - 1, 1)
        for s in range(4):
            sn = (s + 1) % 4
            if r == nr - 2:
                try:
                    f = bm.faces.new((verts[r][s], verts[r][sn], verts[r + 1][0]))
                    f.smooth = False
                    f.loops[0][uv_l].uv = tile_uv(zone, u_coords[s], v0)
                    f.loops[1][uv_l].uv = tile_uv(zone, u_coords[sn], v0)
                    f.loops[2][uv_l].uv = tile_uv(zone, 0.90, 0.98)
                    faces.append(f)
                except ValueError:
                    pass
            else:
                try:
                    f = bm.faces.new((verts[r][s], verts[r][sn], verts[r + 1][sn], verts[r + 1][s]))
                    f.smooth = False
                    for lp, uv in zip(f.loops, [tile_uv(zone, u_coords[s], v0), tile_uv(zone, u_coords[sn], v0),
                                                 tile_uv(zone, u_coords[sn], v1), tile_uv(zone, u_coords[s], v1)]):
                        lp[uv_l].uv = uv
                    faces.append(f)
                except ValueError:
                    pass
    return faces


def add_spike(
    bm: bmesh.types.BMesh,
    base: Vector,
    direction: Vector,
    length: float,
    base_r: float,
    zone: str,
    curve_vec: Vector = Vector((0, 0, 0)),
    segs: int = 6,
    sides: int = 7,
    rib_amp: float = 0.0,
):
    d = direction.normalized()
    pts = [base + d * ((i / (segs - 1)) * length) + curve_vec * ((i / (segs - 1)) ** 2) for i in range(segs)]
    radii = [max(0.0025, base_r * ((1.0 - i / (segs - 1)) ** 0.85)) for i in range(segs)]
    add_tube(bm, pts, radii, sides, zone, cap_bottom=True, cap_top=True, rib_amp=rib_amp)


def add_prism_hex(
    bm: bmesh.types.BMesh,
    center: Vector,
    radius: float,
    height: float,
    zone: str,
    rot_euler: Tuple[float, float, float] = (0.0, 0.0, 0.0),
    taper: float = 0.0,
):
    """Smoothly beveled double-terminated hexagonal crystal/prism."""
    rot = Euler(rot_euler, "XYZ").to_matrix()
    def _hr(z: float, r: float) -> List[Vector]:
        return [center + rot @ Vector((math.cos(k * math.tau / 6.0) * r, math.sin(k * math.tau / 6.0) * r, z)) for k in range(6)]
    if taper > 0.0:
        rings = [
            _hr(-height * 0.50, radius * 0.06),
            _hr(-height * 0.24, radius),
            _hr( height * 0.24, radius * (1.0 - taper * 0.15)),
            _hr( height * 0.50, radius * 0.06),
        ]
    else:
        rings = [
            _hr(-height * 0.50, radius * 0.82),
            _hr(-height * 0.36, radius),
            _hr( height * 0.36, radius),
            _hr( height * 0.50, radius * 0.82),
        ]
    add_loft(bm, rings, zone, True, True, True, smooth=False)


def add_pauldron_curved(
    bm: bmesh.types.BMesh,
    shoulder: Vector,
    side: float,
    scale_xyz: Tuple[float, float, float],
    zone_main: str,
    zone_trim: str,
    zone_glow: Optional[str] = None,
    layers: int = 2,
    spikes: bool = False,
):
    sx, sy, sz = scale_xyz
    for layer in range(layers):
        rm = 1.0 + layer * 0.12
        vs, ve = 0.08 + layer * 0.17, 0.62 + layer * 0.14
        rings: List[List[Vector]] = []
        nr, ns = 5, 9
        for r in range(nr):
            av = (vs + (r / (nr - 1)) * (ve - vs)) * math.pi
            ring: List[Vector] = []
            for s in range(ns):
                au = -math.pi * 0.55 + (s / (ns - 1)) * math.pi * 1.10
                px = side * (math.sin(av) * sx * rm * (0.72 + 0.28 * math.cos(au)))
                py = math.sin(au) * sy * rm * (0.56 + 0.44 * math.sin(av))
                pz = math.cos(av) * sz * (1.0 - 0.10 * layer) + 0.02 - layer * 0.024
                ring.append(shoulder + Vector((px, py, pz)))
            rings.append(ring)
        add_loft(bm, rings, zone_main, close_u=False, cap_bottom=False, cap_top=False)
        inner = [[p + Vector((-side * 0.015, 0.0, -0.006)) for p in ring] for ring in rings]
        add_loft(bm, list(reversed(inner)), "DARK_RECESS", close_u=False, cap_bottom=False, cap_top=False)
        add_tube(bm, rings[-1], 0.011, 5, zone_trim, True, True)
        if layer == 0 and zone_glow:
            mid = [p + Vector((side * 0.006, 0.0, 0.006)) for p in rings[2]]
            add_tube(bm, mid, 0.006, 5, zone_glow, True, True)
    if spikes:
        add_spike(bm, shoulder + Vector((side * sx * 0.55, 0.0, sz * 0.64)),
                  Vector((side * 0.54, 0.08, 0.84)), 0.16, 0.022, zone_trim,
                  curve_vec=Vector((side * 0.05, 0.04, 0.02)), segs=5, sides=6)
        add_spike(bm, shoulder + Vector((side * sx * 0.88, -0.02, sz * 0.26)),
                  Vector((side * 0.86, -0.06, 0.50)), 0.11, 0.017, zone_main,
                  curve_vec=Vector((side * 0.02, 0.02, 0.01)), segs=5, sides=6)


def add_open_hood(
    bm: bmesh.types.BMesh,
    hc: Vector,
    zone_outer: str,
    zone_trim: Optional[str] = None,
    point_h: float = 0.09,
    point_back: float = 0.18,
    brow_fwd: float = 0.132,
    width: float = 0.156,
    thick: float = 0.018,
):
    def _hp(u: float, v: float) -> Vector:
        t = u * 2.0 - 1.0
        at = abs(t)
        rim = Vector((t * width * (1.0 - 0.10 * t * t),
                      -brow_fwd + (brow_fwd + 0.032) * (t * t),
                      hc.z + 0.148 - 0.275 * (t * t)))
        back = Vector((t * width * 0.20,
                       0.145 + point_back * (1.0 - t * t),
                       hc.z + 0.128 - 0.245 * (t * t) + point_h * ((1.0 - t * t) ** 1.35)))
        p = rim.lerp(back, v)
        bulge = math.sin(v * math.pi)
        p.x += math.copysign(math.sin(at * math.pi * 0.5), t) * 0.056 * bulge * (1.0 - 0.32 * at)
        p.z += 0.050 * bulge * (1.0 - t * t)
        p.y += 0.030 * bulge * (1.0 - t * t)
        return p
    add_curved_plate(bm, 14, 9, _hp, zone_outer, thickness=thick)
    if zone_trim:
        rim_pts = [_hp(i / 14.0, 0.0) for i in range(15)]
        add_tube(bm, rim_pts, 0.011, 6, zone_trim, True, True)


def add_sculpted_cuirass(
    bm: bmesh.types.BMesh,
    waist_z: float,
    chest_z: float,
    sh_z: float,
    bulk: float,
    zone_main: str,
    zone_trim: str,
    zone_glow: Optional[str] = None,
    feminine: bool = False,
):
    """Smooth multi-ring anatomical armored breastplate shell — ZERO boxy cubes."""
    w_scale = 0.84 if feminine else 1.0
    bust_fwd = 0.036 if feminine else 0.014
    rings = [
        make_ring(Vector((0, -0.008, waist_z + 0.02)), 0.142 * bulk * w_scale, 0.114 * bulk, 14, sq_power=0.84, front_pinch=0.35),
        make_ring(Vector((0, -0.016, waist_z + 0.12)), 0.172 * bulk * w_scale, 0.132 * bulk, 14, sq_power=0.80, front_pinch=0.58),
        make_ring(Vector((0, -0.024 - bust_fwd, chest_z - 0.02)), 0.214 * bulk, (0.156 + bust_fwd) * bulk, 14, sq_power=0.78, front_pinch=0.62),
        make_ring(Vector((0, -0.018, chest_z + 0.09)), 0.232 * bulk, 0.146 * bulk, 14, sq_power=0.80, front_pinch=0.45),
        make_ring(Vector((0, -0.004, sh_z - 0.01)),  0.194 * bulk, 0.120 * bulk, 14, sq_power=0.84),
    ]
    add_loft(bm, rings, zone_main, True, True, True)
    # Raised sternal keel ridge & collarbone trim
    add_tube(bm, [
        Vector((0, -0.135 * bulk, waist_z + 0.04)),
        Vector((0, -(0.180 + bust_fwd) * bulk, chest_z - 0.01)),
        Vector((0, -0.160 * bulk, chest_z + 0.09)),
    ], [(0.014 * bulk, 0.018 * bulk), (0.022 * bulk, 0.020 * bulk), (0.015 * bulk, 0.014 * bulk)], 6, zone_trim)
    # Sculpted curved gorget collar
    add_torus(bm, Vector((0, -0.006, sh_z + 0.018)), 0.124 * bulk, 0.022 * bulk, 0.032 * bulk, 16, 6, zone_trim,
              rot_euler=(0.24, 0.0, 0.0), rect_power=0.75)
    if zone_glow:
        for side in (-1.0, 1.0):
            c_pts = [
                Vector((side * 0.04 * bulk, -(0.172 + bust_fwd) * bulk, chest_z + 0.05)),
                Vector((side * 0.115 * bulk, -0.148 * bulk, chest_z + 0.01)),
                Vector((side * 0.068 * bulk, -0.142 * bulk, waist_z + 0.10)),
            ]
            add_tube(bm, c_pts, 0.0085 * bulk, 5, zone_glow, True, True)


def build_humanoid_sculpted(
    bm: bmesh.types.BMesh,
    stance: Dict[str, float],
    zones: Dict[str, str],
    bulk: float = 1.0,
    robe_legs: bool = False,
    floating: bool = False,
    feminine: bool = False,
    trim_glow: Optional[str] = None,
) -> Dict[str, Vector]:
    """Curved anatomical humanoid base (~1.84m before crests), facing Blender -Y, UP +Z."""
    pelvis_z = stance.get("pelvis_z", 0.94)
    st_x = stance.get("foot_x", 0.20)
    l_fwd = stance.get("l_foot_y", -0.10)
    r_fwd = stance.get("r_foot_y", 0.08)
    waist_z = pelvis_z + 0.16
    chest_z = pelvis_z + 0.41
    sh_z = pelvis_z + 0.54
    neck_z = sh_z + 0.08
    head_z = neck_z + 0.165
    hip_w = 0.120 if feminine else 0.114
    w_scale = 0.80 if feminine else 1.0

    anchors: Dict[str, Vector] = {}
    for side, fy in ((-1.0, r_fwd), (1.0, l_fwd)):
        hip = Vector((side * hip_w * bulk, 0.0, pelvis_z))
        knee = Vector((side * (0.152 + 0.018 * bulk), fy * 0.58 - 0.065, 0.51))
        ankle = Vector((side * st_x, fy, 0.095))
        anchors["r_foot" if side < 0 else "l_foot"] = ankle
        if not robe_legs and not floating:
            # Sculpted organic thigh
            th_pts = [hip, hip.lerp(knee, 0.35) + Vector((side * 0.014, -0.022, 0)),
                      hip.lerp(knee, 0.72) + Vector((0, -0.016, 0)), knee]
            th_r = [(0.098 * bulk, 0.108 * bulk), (0.092 * bulk, 0.100 * bulk),
                    (0.074 * bulk, 0.082 * bulk), (0.062 * bulk, 0.066 * bulk)]
            add_tube(bm, th_pts, th_r, 10, zones["thigh"], sq_power=0.88)
            # Curved outer thigh cuisse plate
            def _cuisse(u: float, v: float, sd=side, h=hip, k=knee) -> Vector:
                ang = (u - 0.5) * math.pi * 0.92 + (-math.pi * 0.5 + sd * 0.25)
                base = h.lerp(k, 0.18 + v * 0.72)
                rad = (0.096 - 0.022 * v) * bulk
                return base + Vector((math.cos(ang) * rad, math.sin(ang) * rad * 1.12, 0.0))
            add_curved_plate(bm, 5, 4, _cuisse, zones["armor"], thickness=0.016)
            # Sculpted domed knee poleyn
            add_sphere(bm, knee + Vector((0.0, -0.066 * bulk, 0.008)),
                       (0.056 * bulk, 0.048 * bulk, 0.062 * bulk), zones["armor_sec"], segs=10, rings=7)
            # Athletic calf & curved front greave
            sh_pts = [knee, knee.lerp(ankle, 0.32) + Vector((side * 0.010, 0.024, 0)),
                      knee.lerp(ankle, 0.72) + Vector((0, 0.008, 0)), ankle]
            sh_r = [(0.064 * bulk, 0.068 * bulk), (0.072 * bulk, 0.084 * bulk),
                    (0.054 * bulk, 0.062 * bulk), (0.046 * bulk, 0.054 * bulk)]
            add_tube(bm, sh_pts, sh_r, 10, zones["greave"], sq_power=0.88)
            def _greave(u: float, v: float, sd=side, k=knee, a=ankle) -> Vector:
                ang = (u - 0.5) * math.pi * 0.88 + (-math.pi * 0.5 + sd * 0.16)
                base = k.lerp(a, 0.12 + v * 0.78)
                rad = (0.074 - 0.016 * v) * bulk
                return base + Vector((math.cos(ang) * rad, math.sin(ang) * rad * 1.18, 0.0))
            add_curved_plate(bm, 5, 4, _greave, zones["armor"], thickness=0.014)
        if not floating:
            # Grounded sculpted armored boot (flat sole at Z=0.0)
            boot_rot = (0.0, 0.0, side * -0.19)
            add_bevel_shell(bm, Vector((ankle.x, ankle.y - 0.045, 0.036)),
                            (0.112 * bulk, 0.255, 0.072), zones["boot"],
                            rot_euler=boot_rot, bevel=0.020, taper_top=(0.82, 0.76))
            add_sphere(bm, Vector((ankle.x + side * 0.018, ankle.y - 0.132, 0.044)),
                       (0.054 * bulk, 0.072, 0.042), zones["armor_sec"], segs=10, rings=7, rot_euler=boot_rot)
            add_tube(bm, [ankle + Vector((0, 0, -0.04)), ankle + Vector((0, 0, 0.06))],
                     [(0.062 * bulk, 0.070 * bulk), (0.064 * bulk, 0.068 * bulk)], 8, zones["trim"])

    # Sculpted undersuit core
    torso_rings = [
        make_ring(Vector((0, 0.0, pelvis_z - 0.08)),  0.152 * bulk, 0.112 * bulk, 12, sq_power=0.86),
        make_ring(Vector((0, 0.0, pelvis_z + 0.04)),  0.164 * bulk, 0.120 * bulk, 12, sq_power=0.84),
        make_ring(Vector((0, -0.004, waist_z)),       0.134 * bulk * w_scale, 0.102 * bulk, 12, sq_power=0.86),
        make_ring(Vector((0, -0.014, chest_z)),       0.202 * bulk, 0.136 * bulk, 12, sq_power=0.82, front_pinch=0.45),
        make_ring(Vector((0, -0.004, sh_z - 0.02)),   0.214 * bulk, 0.124 * bulk, 12, sq_power=0.84),
        make_ring(Vector((0, 0.004, neck_z - 0.02)),  0.092 * bulk, 0.084 * bulk, 12),
    ]
    add_loft(bm, torso_rings, zones["undersuit"], True, True, True)
    add_tube(bm, [Vector((0, 0.004, neck_z - 0.04)), Vector((0, -0.004, neck_z + 0.09))],
             [(0.064, 0.068), (0.055, 0.060)], 10, zones["undersuit"])

    add_sculpted_cuirass(bm, waist_z, chest_z, sh_z, bulk, zones["armor"], zones["trim"], trim_glow, feminine=feminine)
    # Sleek fitted armored waist belt (not a thick donut ring!)
    add_torus(bm, Vector((0, -0.006, pelvis_z + 0.08)), 0.150 * bulk * (0.92 if feminine else 1.0),
              0.017 * bulk, 0.026 * bulk, 18, 6, zones["belt"], rect_power=0.72)
    add_prism_hex(bm, Vector((0, -0.152 * bulk, pelvis_z + 0.08)), 0.036 * bulk, 0.026, zones["trim"],
                  rot_euler=(math.pi * 0.5, 0.0, 0.0))

    anchors.update({
        "pelvis": Vector((0, 0, pelvis_z)),
        "waist": Vector((0, 0, waist_z)),
        "chest": Vector((0, -0.02, chest_z)),
        "sh_r": Vector((-0.252 * bulk, 0.0, sh_z - 0.015)),
        "sh_l": Vector(( 0.252 * bulk, 0.0, sh_z - 0.015)),
        "neck": Vector((0, 0.0, neck_z)),
        "head": Vector((0, -0.01, head_z)),
    })
    return anchors


def add_arm(
    bm: bmesh.types.BMesh,
    shoulder: Vector,
    elbow: Vector,
    wrist: Vector,
    zones: Dict[str, str],
    bulk: float = 1.0,
) -> Tuple[Vector, Vector, Vector, Vector]:
    fore = (wrist - elbow).normalized()
    add_tube(bm, [shoulder, shoulder.lerp(elbow, 0.5), elbow],
             [(0.068 * bulk, 0.070 * bulk), (0.060 * bulk, 0.064 * bulk), (0.050 * bulk, 0.054 * bulk)],
             9, zones["undersuit"])
    add_sphere(bm, elbow + Vector((0, 0.018, 0)), (0.055 * bulk, 0.054 * bulk, 0.058 * bulk), zones["armor_sec"], segs=9, rings=6)
    add_tube(bm, [elbow, elbow.lerp(wrist, 0.45), wrist],
             [(0.058 * bulk, 0.060 * bulk), (0.054 * bulk, 0.058 * bulk), (0.042 * bulk, 0.046 * bulk)],
             9, zones["armor"], sq_power=0.86)
    add_tube(bm, [wrist - fore * 0.032, wrist - fore * 0.004],
             [(0.049 * bulk, 0.052 * bulk), (0.045 * bulk, 0.048 * bulk)], 9, zones["trim"])
    side_v = fore.cross(Vector((0, 0, 1)))
    side_v = side_v.normalized() if side_v.length > 1e-4 else Vector((1, 0, 0))
    up_v = side_v.cross(fore).normalized()
    palm = wrist + fore * 0.048
    add_sphere(bm, palm, (0.040 * bulk, 0.046 * bulk, 0.038 * bulk), zones["hand"], segs=8, rings=6)
    return palm, fore, up_v, side_v


def add_sculpted_helm(
    bm: bmesh.types.BMesh,
    hc: Vector,
    zone_shell: str,
    zone_face: str,
    sx: float = 0.102,
    sy: float = 0.124,
    sz: float = 0.136,
    planar_face: bool = False,
):
    add_sphere(bm, hc, (sx, sy, sz), zone_shell, segs=16, rings=12)
    # Elongated contoured faceplate mask tapering smoothly toward chin
    rings = [
        make_ring(hc + Vector((0, -sy * 0.48, -sz * 0.78)), sx * 0.34, sy * 0.46, 10, front_pinch=0.85),
        make_ring(hc + Vector((0, -sy * 0.46, -sz * 0.30)), sx * 0.74, sy * 0.62, 10, front_pinch=0.72),
        make_ring(hc + Vector((0, -sy * 0.40,  sz * 0.24)), sx * 0.84, sy * 0.66, 10, front_pinch=0.46),
        make_ring(hc + Vector((0, -sy * 0.24,  sz * 0.62)), sx * 0.56, sy * 0.52, 10, front_pinch=0.25),
    ]
    faces = add_loft(bm, rings, zone_face, True, True, True)
    if planar_face:
        uv_l = _uv_layer(bm)
        for f in faces:
            for lp in f.loops:
                loc = lp.vert.co - hc
                lp[uv_l].uv = tile_uv(zone_face, 0.5 + loc.x / max(sx * 1.9, 1e-4), 0.52 + loc.z / max(sz * 1.9, 1e-4))


# ---------------------------------------------------------------------------
# 1. void_saqueador — Melee Abyssal Raider (H=1.88m)
# ---------------------------------------------------------------------------

def build_void_saqueador(bm: bmesh.types.BMesh):
    zones = {
        "thigh": "UNDERSUIT", "greave": "UNDERSUIT", "boot": "ARMOR_MAIN",
        "armor": "ARMOR_VEIN", "armor_sec": "ARMOR_SECONDARY",
        "undersuit": "UNDERSUIT", "belt": "ARMOR_SECONDARY", "trim": "TRIM_METAL", "hand": "GUNMETAL",
    }
    anc = build_humanoid_sculpted(
        bm, {"pelvis_z": 0.91, "foot_x": 0.22, "l_foot_y": -0.14, "r_foot_y": 0.13},
        zones, bulk=0.98, feminine=True, trim_glow="GLOW_MAIN"
    )
    hc = anc["head"]
    # Sleek obsidian mask with iconic glowing 4-point abyssal star (card_saqueador nod!)
    add_sculpted_helm(bm, hc, "ARMOR_MAIN", "SPECIAL_A", sx=0.098, sy=0.120, sz=0.132, planar_face=True)
    # Curved high collar lapels framing neck
    for side in (-1.0, 1.0):
        def _collar(u: float, v: float, sd=side) -> Vector:
            a = u * math.pi * 0.62
            return anc["neck"] + Vector((sd * (0.09 + 0.045 * v) * math.sin(a + 0.4),
                                         0.085 * math.cos(a) - 0.015 * v,
                                         -0.02 + v * 0.115))
        add_curved_plate(bm, 6, 4, _collar, "ARMOR_MAIN", thickness=0.014)
    # Smooth wind-swept obsidian hair ponytail (no segmented sausage rings!) + trailing wisps
    plume_pts = [
        hc + Vector((0.00, 0.06, 0.11)),
        hc + Vector((0.00, 0.13, 0.18)),
        hc + Vector((0.01, 0.22, 0.16)),
        hc + Vector((0.03, 0.30, 0.06)),
        hc + Vector((0.05, 0.35, -0.09)),
        hc + Vector((0.07, 0.38, -0.26)),
        hc + Vector((0.09, 0.40, -0.44)),
        hc + Vector((0.11, 0.41, -0.60)),
    ]
    add_tube(bm, plume_pts, [0.042, 0.058, 0.064, 0.058, 0.048, 0.034, 0.020, 0.006], 12, "SPECIAL_B")
    for side in (-1.0, 1.0):
        wisp = [
            hc + Vector((side * 0.03, 0.13, 0.16)),
            hc + Vector((side * 0.08, 0.24, 0.04)),
            hc + Vector((side * 0.11, 0.31, -0.18)),
            hc + Vector((side * 0.13, 0.34, -0.42)),
        ]
        add_tube(bm, wisp, [0.018, 0.022, 0.014, 0.004], 8, "SPECIAL_B")
    add_torus(bm, hc + Vector((0, 0.10, 0.15)), 0.052, 0.009, 0.011, 14, 6, "TRIM_METAL", rot_euler=(0.75, 0.0, 0.0))

    # Swept amber-trimmed pauldrons with curved raider blades
    for side in (-1.0, 1.0):
        sh = anc["sh_r"] if side < 0 else anc["sh_l"]
        add_pauldron_curved(bm, sh, side, (0.125, 0.130, 0.105), "ARMOR_MAIN", "TRIM_METAL", zone_glow="GLOW_ALT", layers=2, spikes=True)
        # Flared curved hip tassets + amber conduit strips
        def _tasset(u: float, v: float, sd=side) -> Vector:
            ang = sd * (0.28 + u * 1.10)
            r = 0.162 + v * 0.095
            return Vector((math.sin(ang) * r, -math.cos(ang) * r * 0.72 + 0.02, anc["pelvis"].z + 0.04 - v * 0.36))
        add_curved_plate(bm, 6, 5, _tasset, "ARMOR_VEIN", thickness=0.015, tatter_fn=lambda u: 0.80 + 0.20 * math.sin(u * math.pi))
        # Hip canister capsules (nod to card_saqueador belt flasks!)
        add_tube(bm, [Vector((side * 0.195, -0.02, anc["pelvis"].z + 0.03)),
                      Vector((side * 0.215, -0.03, anc["pelvis"].z - 0.14))],
                 [(0.032, 0.032), (0.030, 0.030)], 10, "GUNMETAL")
        add_torus(bm, Vector((side * 0.205, -0.025, anc["pelvis"].z - 0.04)), 0.035, 0.006, 0.008, 12, 5, "TRIM_METAL")
        add_sphere(bm, Vector((side * 0.215, -0.03, anc["pelvis"].z - 0.14)), 0.024, "GLOW_ALT", segs=8, rings=6)

    # Dorsal curved void-amber conduit thruster-wings
    back_c = anc["chest"] + Vector((0, 0.15, 0.06))
    add_prism_hex(bm, back_c, 0.068, 0.12, "ARMOR_MAIN", rot_euler=(math.pi * 0.5, 0.0, 0.0))
    add_sphere(bm, back_c + Vector((0, 0.05, 0)), 0.036, "GLOW_MAIN", segs=10, rings=6)
    for side in (-1.0, 1.0):
        add_tube(bm, [back_c + Vector((side * 0.04, 0.02, 0.02)), back_c + Vector((side * 0.16, 0.09, 0.12))],
                 [(0.024, 0.020), (0.016, 0.014)], 8, "TRIM_METAL")
        add_blade(bm, back_c + Vector((side * 0.06, 0.02, 0.05)),
                  Vector((side * 0.78, 0.44, 0.44)), Vector((side * -0.18, -0.35, 0.92)),
                  0.48, [0.095, 0.115, 0.090, 0.052, 0.012], 0.024, "ARMOR_MAIN", curve=-0.12)
        add_blade(bm, back_c + Vector((side * 0.07, 0.03, 0.04)),
                  Vector((side * 0.78, 0.44, 0.44)), Vector((side * -0.18, -0.35, 0.92)),
                  0.38, [0.026, 0.024, 0.018, 0.010, 0.004], 0.028, "GLOW_ALT", curve=-0.12)

    # Asymmetric tattered violet shadow sash with smooth folds
    def _sash(u: float, v: float) -> Vector:
        x = -0.12 + u * 0.28 + v * 0.22
        y = 0.12 + v * 0.34 + 0.042 * math.sin(u * math.tau * 2.5 + v * 2.0) * v
        z = anc["pelvis"].z + 0.02 - v * 0.80
        return Vector((x, y, max(0.08, z)))
    add_curved_plate(bm, 8, 8, _sash, "CLOTH", thickness=0.012,
                     tatter_fn=lambda u: 0.72 + 0.28 * math.sin(u * math.pi * 2.5))

    # Dynamic crouched arms with sculpted obsidian CLAW-GAUNTLETS gripping twin void blades flush!
    for side, fwd_y, up_z in ((-1.0, -0.24, -0.10), (1.0, -0.18, -0.18)):
        sh = anc["sh_r"] if side < 0 else anc["sh_l"]
        el = sh + Vector((side * 0.13, -0.10, -0.22))
        wr = el + Vector((side * 0.05, fwd_y, up_z))
        palm, fore, up_v, side_v = add_arm(bm, sh, el, wr, zones, bulk=0.96)
        b_dir = (fore + Vector((side * 0.24, -0.62, -0.16))).normalized()
        b_edge = (up_v + Vector((0, -0.25, 0.75))).normalized()
        g_rot = b_dir.to_track_quat('Z', 'Y').to_euler()
        # Armored wrist bracer & knuckle guard locking BOTH claws seamlessly onto forearm
        add_tube(bm, [el.lerp(wr, 0.45), wr + fore * 0.05], [(0.058, 0.054), (0.052, 0.048)], 10, "ARMOR_MAIN")
        add_torus(bm, wr - fore * 0.03, 0.054, 0.011, 0.013, 12, 6, "GLOW_MAIN", rot_euler=fore.to_track_quat('Z', 'Y').to_euler())
        add_bevel_shell(bm, palm + fore * 0.01 + up_v * 0.025, (0.068, 0.105, 0.052), "TRIM_METAL",
                        rot_euler=g_rot, bevel=0.012, segs=2)
        # Upper primary curved serrated void blade anchored inside knuckle housing
        add_blade(bm, palm - b_dir * 0.03 + up_v * 0.012, b_dir, b_edge, 0.74,
                  [0.088, 0.118, 0.108, 0.076, 0.042, 0.010], 0.024, "BLADE", curve=-0.16, serrated=0.14)
        # Secondary under-claw blade anchored inside forearm bracer
        b2_dir = (b_dir + Vector((side * 0.14, 0.05, -0.22))).normalized()
        add_blade(bm, wr - fore * 0.02 - up_v * 0.018, b2_dir, -b_edge, 0.50,
                  [0.056, 0.072, 0.058, 0.034, 0.008], 0.020, "BLADE", curve=0.15)


# ---------------------------------------------------------------------------
# 2. void_espectro — Ranged Phase Wraith (H=1.94m)
# ---------------------------------------------------------------------------

def build_void_espectro(bm: bmesh.types.BMesh):
    zones = {
        "thigh": "UNDERSUIT", "greave": "UNDERSUIT", "boot": "ARMOR_MAIN",
        "armor": "ARMOR_MAIN", "armor_sec": "ARMOR_SECONDARY",
        "undersuit": "UNDERSUIT", "belt": "ARMOR_SECONDARY", "trim": "TRIM_METAL", "hand": "GUNMETAL",
    }
    anc = build_humanoid_sculpted(
        bm, {"pelvis_z": 1.00, "foot_x": 0.16, "l_foot_y": -0.02, "r_foot_y": 0.02},
        zones, bulk=0.98, floating=True, trim_glow="GLOW_MAIN"
    )
    hc = anc["head"]

    # Flowing spectral lower robes tapering into dramatic uneven wavy tendrils (NO flat lampshade cut!)
    def _wraith_skirt(u: float, v: float) -> Vector:
        ang = u * math.tau
        # Uneven multi-point spectral hem reaching Z=0.0 at tips and rising cleanly between folds
        hem_drop = 0.24 * (0.5 + 0.5 * math.cos(ang * 5.0 + 0.4)) + 0.10 * math.sin(ang * 3.0)
        z = 0.99 - v * (0.78 + hem_drop * 0.65)
        flare = 0.155 + v * 0.115 + 0.045 * (v ** 1.4) * math.cos(ang * 6.0)
        rx = flare * 1.04
        ry = flare * 0.88
        drift_y = 0.11 * (v ** 1.5)
        return Vector((math.sin(ang) * rx, math.cos(ang) * ry + drift_y, max(0.0, z)))
    add_curved_plate(bm, 24, 10, _wraith_skirt, "CLOTH", thickness=0.015)

    # Draped billowing rear spectral mantle (curved shoulders -> graceful pointed wisps)
    def _back_mantle(u: float, v: float) -> Vector:
        t = u * 2.0 - 1.0
        w = 0.24 + v * 0.22 * (1.0 - 0.18 * v)
        x = t * w
        fold = 0.045 * math.sin(t * math.pi * 2.5) * v
        y = 0.13 + v * 0.34 + fold + 0.04 * (t * t) * v
        z = (anc["sh_l"].z + 0.03) - v * 1.48
        return Vector((x, y, max(0.08, z)))
    add_curved_plate(bm, 12, 9, _back_mantle, "SPECIAL_B", thickness=0.013,
                     tatter_fn=lambda u: 0.72 + 0.28 * (0.5 + 0.5 * math.cos((u - 0.5) * math.pi * 4.0)))
    # Front split rune tabard
    def _tabard(u: float, v: float) -> Vector:
        return Vector(((u - 0.5) * (0.165 + 0.04 * v), -0.145 - v * 0.12 + 0.016 * math.sin(u * math.tau * 2.0),
                       anc["pelvis"].z + 0.04 - v * 0.72))
    add_curved_plate(bm, 6, 7, _tabard, "FILIGREE_STOLE", thickness=0.012,
                     tatter_fn=lambda u: 0.76 + 0.24 * (1.0 - abs(u - 0.5) * 1.9))

    # Spectral mask with lunar crescent brow & swept horns (card_espectro_fase nod!) + smooth open hood
    add_sculpted_helm(bm, hc, "DARK_VISOR", "TRIM_METAL", sx=0.098, sy=0.122, sz=0.134)
    for side in (-1.0, 1.0):
        add_sphere(bm, hc + Vector((side * 0.042, -0.112, 0.018)), (0.024, 0.010, 0.009), "GLOW_MAIN",
                   segs=8, rings=5, rot_euler=(0.0, side * 0.24, 0.0))
        h_pts = [
            hc + Vector((side * 0.072, -0.05, 0.088)),
            hc + Vector((side * 0.132, -0.06, 0.185)),
            hc + Vector((side * 0.148, -0.02, 0.288)),
            hc + Vector((side * 0.115,  0.02, 0.365)),
        ]
        add_tube(bm, h_pts, [0.026, 0.020, 0.013, 0.004], 9, "SILVER_EDGE")
    add_torus(bm, hc + Vector((0, -0.105, 0.085)), 0.036, 0.007, 0.010, 14, 5, "GLOW_MAIN",
              rot_euler=(math.pi * 0.5, 0.0, 0.0), arc_start=math.radians(20), arc_end=math.radians(160))
    add_open_hood(bm, hc, "CLOTH", zone_trim="TRIM_METAL", point_h=0.13, point_back=0.22, brow_fwd=0.132, width=0.158)

    # High curved spectral pauldrons
    for side in (-1.0, 1.0):
        sh = anc["sh_r"] if side < 0 else anc["sh_l"]
        add_pauldron_curved(bm, sh + Vector((0, 0, 0.015)), side, (0.145, 0.140, 0.115),
                            "ARMOR_MAIN", "SILVER_EDGE", zone_glow="GLOW_MAIN", layers=2, spikes=False)
        add_spike(bm, sh + Vector((side * 0.12, -0.01, 0.07)), Vector((side * 0.72, -0.08, 0.69)),
                  0.18, 0.024, "SILVER_EDGE", curve_vec=Vector((side * -0.02, 0.0, 0.05)), segs=5, sides=6)

    # Iconic floating CYAN-VIOLET RIFT HALO behind shoulders + orbiting phase shards!
    halo_c = Vector((0.0, 0.22, anc["head"].z - 0.05))
    add_torus(bm, halo_c, 0.44, 0.018, 0.022, 34, 6, "ARMOR_MAIN",
              rot_euler=(math.pi * 0.5, 0.0, 0.0), rect_power=0.72)
    add_torus(bm, halo_c, 0.40, 0.010, 0.012, 34, 6, "GLOW_MAIN",
              rot_euler=(math.pi * 0.5, 0.0, 0.0))
    add_torus(bm, halo_c + Vector((0, -0.02, 0)), 0.34, 0.008, 0.008, 28, 5, "GLOW_ALT",
              rot_euler=(math.pi * 0.5, 0.0, 0.0), arc_start=math.radians(-45), arc_end=math.radians(225))
    for i in range(8):
        ang = (i / 8.0) * math.tau + 0.39
        rv = Vector((math.cos(ang), 0.0, math.sin(ang)))
        if rv.z < -0.68:
            continue
        add_prism_hex(bm, halo_c + rv * 0.49, 0.024, 0.115, "GLOW_ALT" if i % 2 else "GLOW_MAIN",
                      rot_euler=(0.0, -ang + math.pi * 0.5, 0.0), taper=0.9)

    # Sleek elongated twin PHASE RAIL GAUNTLETS aimed forward with capacitor fins!
    for side in (-1.0, 1.0):
        sh = anc["sh_r"] if side < 0 else anc["sh_l"]
        el = sh + Vector((side * 0.10, -0.10, -0.22))
        wr = el + Vector((side * -0.02, -0.24, 0.02))
        palm, fore, up_v, _ = add_arm(bm, sh, el, wr, zones, bulk=0.96)
        r_dir = Vector((side * 0.10, -0.99, 0.06)).normalized()
        r_side = r_dir.cross(Vector((0, 0, 1))).normalized()
        r_up = r_side.cross(r_dir).normalized()
        r_rot = Matrix((r_side, r_dir, r_up)).transposed().to_euler("XYZ")
        g0 = palm + r_dir * 0.02
        add_bevel_shell(bm, g0 + r_dir * 0.14 + r_up * 0.046, (0.044, 0.54, 0.028), "ARMOR_MAIN", rot_euler=r_rot, bevel=0.008)
        add_bevel_shell(bm, g0 + r_dir * 0.14 - r_up * 0.040, (0.044, 0.54, 0.028), "ARMOR_MAIN", rot_euler=r_rot, bevel=0.008)
        add_bevel_shell(bm, g0 + r_dir * 0.08 + r_side * (side * 0.036), (0.018, 0.34, 0.068), "SILVER_EDGE", rot_euler=r_rot, bevel=0.005)
        add_tube(bm, [g0 - r_dir * 0.06, g0 + r_dir * 0.42], [(0.020, 0.020), (0.015, 0.015)], 10, "GLOW_MAIN")
        for f_off in (0.06, 0.22, 0.36):
            add_torus(bm, g0 + r_dir * f_off, 0.056, 0.008, 0.012, 12, 5, "SILVER_EDGE",
                      rot_euler=r_dir.to_track_quat('Z', 'Y').to_euler())
        add_sphere(bm, g0 + r_dir * 0.45, 0.024, "GLOW_ALT", segs=10, rings=7)


# ---------------------------------------------------------------------------
# 3. void_tecela — Caster/Healer Neon Weaver (H=1.86m)
# ---------------------------------------------------------------------------

def build_void_tecela(bm: bmesh.types.BMesh):
    zones = {
        "thigh": "UNDERSUIT", "greave": "ARMOR_MAIN", "boot": "ARMOR_MAIN",
        "armor": "ARMOR_MAIN", "armor_sec": "ARMOR_SECONDARY",
        "undersuit": "UNDERSUIT", "belt": "ARMOR_SECONDARY", "trim": "TRIM_METAL", "hand": "DARK_VISOR",
    }
    anc = build_humanoid_sculpted(
        bm, {"pelvis_z": 0.92, "foot_x": 0.15, "l_foot_y": -0.02, "r_foot_y": 0.02},
        zones, bulk=0.94, robe_legs=True, feminine=True, trim_glow="GLOW_ALT"
    )
    hc = anc["head"]

    # High-detail flowing pleated silk gown (7 rings x 28 sides) + gold hem trim!
    robe_rings = [
        make_ring(Vector((0, 0.02, 0.02)), 0.39, 0.33, 28, wave_amp=0.11, wave_freq=9),
        make_ring(Vector((0, 0.015, 0.16)), 0.34, 0.29, 28, wave_amp=0.095, wave_freq=9),
        make_ring(Vector((0, 0.01, 0.32)), 0.29, 0.24, 28, wave_amp=0.08, wave_freq=9),
        make_ring(Vector((0, 0.005, 0.49)), 0.245, 0.20, 28, wave_amp=0.06, wave_freq=9),
        make_ring(Vector((0, 0.00, 0.66)), 0.205, 0.165, 28, wave_amp=0.04, wave_freq=9),
        make_ring(Vector((0, 0.00, 0.81)), 0.175, 0.138, 28, wave_amp=0.02, wave_freq=7),
        make_ring(Vector((0, 0.00, 0.94)), 0.156, 0.120, 28),
    ]
    add_loft(bm, robe_rings, "CLOTH", True, cap_bottom=True, cap_top=False)
    add_tube(bm, robe_rings[0] + [robe_rings[0][0]], 0.011, 6, "TRIM_METAL", True, True)

    # Ornate filigree front & rear stole panels
    def _stole(u: float, v: float) -> Vector:
        w = 0.095 + v * 0.075
        return Vector(((u - 0.5) * w * 2.0, -0.132 - v * 0.180 + 0.012 * math.sin(u * math.tau * 2.0),
                       max(0.05, (anc["chest"].z - 0.04) - v * 1.15)))
    add_curved_plate(bm, 6, 10, _stole, "FILIGREE_STOLE", thickness=0.014,
                     tatter_fn=lambda u: 0.92 + 0.08 * (1.0 - abs(u - 0.5) * 2.0))
    # Flowing iridescent emerald-violet ribbon hip drapes (card_tecela_neon nod!)
    for side in (-1.0, 1.0):
        def _ribbon(u: float, v: float, sd=side) -> Vector:
            x = sd * (0.14 + v * 0.26 + 0.042 * math.sin(v * math.pi * 2.2))
            y = 0.03 + v * 0.28 + (u - 0.5) * (0.12 + 0.06 * v)
            z = anc["pelvis"].z + 0.02 - v * 0.74
            return Vector((x, y, max(0.08, z)))
        add_curved_plate(bm, 5, 9, _ribbon, "SPECIAL_B", thickness=0.010,
                         tatter_fn=lambda u: 0.80 + 0.20 * math.sin(u * math.pi))

    # Porcelain-masked weaver head + butterfly-wing crest visor + crystal crown + smooth velvet open hood
    add_sculpted_helm(bm, hc, "ARMOR_MAIN", "DARK_VISOR", sx=0.090, sy=0.112, sz=0.124)
    for side in (-1.0, 1.0):
        add_sphere(bm, hc + Vector((side * 0.036, -0.104, 0.016)), (0.022, 0.010, 0.010), "GLOW_MAIN", segs=8, rings=5)
        add_blade(bm, hc + Vector((side * 0.02, -0.092, 0.030)),
                  Vector((side * 0.84, -0.22, 0.48)), Vector((0.0, -0.25, 0.96)),
                  0.13, [0.055, 0.072, 0.052, 0.018], 0.016, "SPECIAL_A", curve=-0.10)
    for k, ang in enumerate((-0.42, -0.20, 0.0, 0.20, 0.42)):
        ch = 0.115 if k == 2 else (0.092 if k in (1, 3) else 0.072)
        add_prism_hex(bm, hc + Vector((math.sin(ang) * 0.10, -math.cos(ang) * 0.075, 0.105 + ch * 0.25)),
                      0.015, ch, "BLADE" if k % 2 == 0 else "SPECIAL_A",
                      rot_euler=(-0.18, ang * 0.8, 0.0), taper=0.9)
    add_open_hood(bm, hc, "CLOTH", zone_trim="TRIM_METAL", point_h=0.09, point_back=0.18, brow_fwd=0.134, width=0.156)

    for side in (-1.0, 1.0):
        sh = anc["sh_r"] if side < 0 else anc["sh_l"]
        add_pauldron_curved(bm, sh, side, (0.115, 0.120, 0.094), "ARMOR_MAIN", "TRIM_METAL",
                            zone_glow="GLOW_MAIN", layers=2, spikes=False)

    # Graceful pleated velvet rear cloak (narrower shoulders, smooth vertical folds, no cardboard trapezoid!)
    def _cloak(u: float, v: float) -> Vector:
        t = u * 2.0 - 1.0
        w = 0.17 + v * 0.28 + 0.05 * math.sin(v * math.pi)
        fold = 0.036 * math.sin(t * math.pi * 3.0) * (0.25 + 0.75 * v)
        return Vector((t * w, 0.12 + v * 0.28 + fold + 0.035 * (t * t) * v,
                       max(0.06, anc["sh_l"].z + 0.03 - v * 1.40)))
    add_curved_plate(bm, 12, 10, _cloak, "CLOTH", thickness=0.013,
                     tatter_fn=lambda u: 0.82 + 0.18 * math.cos((u - 0.5) * math.pi * 2.0))

    # Right arm holds floating HEXAGONAL PRISM LOOM/STAFF; left hand weaves 4 neon filaments!
    r_el = anc["sh_r"] + Vector((-0.14, -0.06, -0.22))
    r_wr = r_el + Vector((-0.05, -0.18, -0.04))
    r_palm, _, _, _ = add_arm(bm, anc["sh_r"], r_el, r_wr, zones, bulk=0.92)
    l_el = anc["sh_l"] + Vector((0.14, -0.06, -0.20))
    l_wr = l_el + Vector((-0.02, -0.20, 0.14))
    l_palm, _, _, _ = add_arm(bm, anc["sh_l"], l_el, l_wr, zones, bulk=0.92)

    sx, sy = r_palm.x - 0.01, r_palm.y - 0.01
    add_tube(bm, [Vector((sx, sy, 0.04)), Vector((sx, sy, 0.65)), Vector((sx, sy, 1.38))],
             [0.014, 0.018, 0.020], 10, "TRIM_METAL")
    for fz in (0.42, 0.90, 1.34):
        add_torus(bm, Vector((sx, sy, fz)), 0.026, 0.006, 0.009, 12, 5, "TRIM_METAL")
    add_prism_hex(bm, Vector((sx, sy, 0.08)), 0.024, 0.14, "BLADE", taper=0.9)
    # Floating HEXAGONAL PRISM LOOM above staff tip
    loom_c = Vector((sx, sy, 1.58))
    add_torus(bm, loom_c, 0.180, 0.016, 0.022, 6, 8, "TRIM_METAL",
              rot_euler=(math.pi * 0.5, 0.0, 0.0), rect_power=0.72)
    add_torus(bm, loom_c, 0.146, 0.008, 0.010, 6, 6, "GLOW_MAIN",
              rot_euler=(math.pi * 0.5, 0.0, math.pi / 6.0))
    add_torus(bm, loom_c, 0.114, 0.007, 0.007, 6, 6, "GLOW_ALT",
              rot_euler=(0.75, 0.55, 0.0))
    add_prism_hex(bm, loom_c, 0.056, 0.18, "BLADE", taper=0.9)
    # 4 delicate curved emerald-violet neon filaments weaving between loom & left casting hand!
    for idx, (z_off, y_off, zname) in enumerate((
        ( 0.09, -0.05, "GLOW_MAIN"),
        ( 0.03, -0.09, "GLOW_ALT"),
        (-0.03, -0.06, "GLOW_MAIN"),
        (-0.08, -0.03, "GLOW_ALT"),
    )):
        p0 = loom_c + Vector((0.06, -0.02, z_off))
        p3 = l_palm + Vector((0.0, -0.04, 0.07 + z_off * 0.35))
        pts = []
        for k in range(11):
            t = k / 10.0
            p = p0.lerp(p3, t)
            p.y += math.sin(t * math.pi) * y_off
            p.z += math.sin(t * math.tau + idx * 1.25) * 0.048
            pts.append(p)
        add_tube(bm, pts, 0.0062, 6, zname, True, True)
    # Floating weaving prism + orbiting minor crystal shard at left hand
    add_prism_hex(bm, l_palm + Vector((0.0, -0.05, 0.07)), 0.036, 0.09, "SPECIAL_A", taper=0.9)
    add_prism_hex(bm, l_palm + Vector((0.12, -0.08, 0.14)), 0.018, 0.07, "BLADE", rot_euler=(0.4, 0.6, 0.2), taper=0.9)
    add_torus(bm, l_palm + Vector((0.0, -0.05, 0.07)), 0.078, 0.005, 0.006, 6, 5, "GLOW_MAIN", rot_euler=(0.6, 0.5, 0.0))


# ---------------------------------------------------------------------------
# 4. void_arcanista — Siege AoE Plasma Arcanist (H=2.04m)
# ---------------------------------------------------------------------------

def build_void_arcanista(bm: bmesh.types.BMesh):
    zones = {
        "thigh": "UNDERSUIT", "greave": "ARMOR_MAIN", "boot": "ARMOR_MAIN",
        "armor": "ARMOR_MAIN", "armor_sec": "ARMOR_SECONDARY",
        "undersuit": "UNDERSUIT", "belt": "ARMOR_SECONDARY", "trim": "TRIM_METAL", "hand": "GUNMETAL",
    }
    anc = build_humanoid_sculpted(
        bm, {"pelvis_z": 0.94, "foot_x": 0.22, "l_foot_y": -0.06, "r_foot_y": 0.06},
        zones, bulk=1.16, robe_legs=True, trim_glow="GLOW_MAIN"
    )
    hc = anc["head"]
    chest = anc["chest"]

    # Heavy pleated crimson war-robe with 6 overlapping obsidian armored greave/skirt panels
    robe_rings = [
        make_ring(Vector((0, 0.02, 0.02)), 0.44, 0.36, 22, wave_amp=0.10, wave_freq=6),
        make_ring(Vector((0, 0.015, 0.22)), 0.39, 0.32, 22, wave_amp=0.08, wave_freq=6),
        make_ring(Vector((0, 0.01, 0.44)), 0.32, 0.27, 22, wave_amp=0.06, wave_freq=6),
        make_ring(Vector((0, 0.00, 0.68)), 0.25, 0.21, 22, wave_amp=0.04, wave_freq=6),
        make_ring(Vector((0, 0.00, 0.94)), 0.21, 0.16, 22),
    ]
    add_loft(bm, robe_rings, "CLOTH", True, cap_bottom=True, cap_top=False)
    add_tube(bm, robe_rings[0] + [robe_rings[0][0]], 0.014, 6, "TRIM_METAL", True, True)
    def _front_stole(u: float, v: float) -> Vector:
        w = 0.13 + v * 0.08
        return Vector(((u - 0.5) * w * 2.0, -0.175 - v * 0.170, max(0.06, anc["pelvis"].z + 0.05 - v * 0.88)))
    add_curved_plate(bm, 6, 7, _front_stole, "FILIGREE_STOLE", thickness=0.018)
    for k in range(6):
        ang_c = (k / 6.0) * math.tau + math.pi / 6.0
        if abs(math.sin(ang_c)) < 0.25 and math.cos(ang_c) < -0.5:
            continue
        def _armor_lame(u: float, v: float, ac=ang_c) -> Vector:
            a = ac + (u - 0.5) * 0.56
            r = 0.205 + v * 0.16
            return Vector((math.sin(a) * r, -math.cos(a) * r * 0.82 + 0.01, anc["pelvis"].z + 0.06 - v * 0.56))
        add_curved_plate(bm, 4, 4, _armor_lame, "ARMOR_VEIN" if k % 2 == 0 else "ARMOR_MAIN", thickness=0.018)

    # Wider armored high collar mantle seating the horned helm solidly in heavy siege armor
    add_torus(bm, anc["neck"] + Vector((0, 0.01, 0.02)), 0.165, 0.036, 0.056, 18, 6, "ARMOR_MAIN",
              rot_euler=(0.20, 0.0, 0.0), rect_power=0.72)

    # Horned obsidian war-helm with heterochromatic amber/cyan plasma eyes (card_arcanista_plasma nod!)
    add_sculpted_helm(bm, hc, "ARMOR_MAIN", "ARMOR_MAIN", sx=0.112, sy=0.134, sz=0.146)
    add_sphere(bm, hc + Vector((-0.046, -0.124, 0.020)), (0.026, 0.012, 0.011), "GLOW_MAIN", segs=8, rings=5, rot_euler=(0, -0.26, 0))
    add_sphere(bm, hc + Vector(( 0.046, -0.124, 0.020)), (0.026, 0.012, 0.011), "GLOW_ALT",  segs=8, rings=5, rot_euler=(0,  0.26, 0))
    add_torus(bm, hc + Vector((0, -0.106, 0.104)), 0.048, 0.011, 0.014, 14, 5, "TRIM_METAL",
              rot_euler=(math.pi * 0.5, 0.0, 0.0), arc_start=math.radians(15), arc_end=math.radians(165))
    for side in (-1.0, 1.0):
        h_pts = [
            hc + Vector((side * 0.095, -0.02, 0.088)),
            hc + Vector((side * 0.215, -0.04, 0.165)),
            hc + Vector((side * 0.235,  0.00, 0.295)),
            hc + Vector((side * 0.175,  0.02, 0.405)),
        ]
        add_tube(bm, h_pts, [0.040, 0.032, 0.022, 0.006], 9, "SPECIAL_B", rib_amp=0.10)
        add_spike(bm, h_pts[-2], Vector((side * -0.45, 0.12, 0.88)), 0.11, 0.018, "TRIM_METAL", segs=4, sides=6)

    # HEAVY ARMORED SHOULDER PYLONS + braced struts + tighter TWIN FLOATING PLASMA CAPACITOR ORBS
    for side in (-1.0, 1.0):
        sh = anc["sh_r"] if side < 0 else anc["sh_l"]
        add_pauldron_curved(bm, sh + Vector((0, 0, 0.015)), side, (0.185, 0.178, 0.145),
                            "ARMOR_VEIN", "TRIM_METAL", zone_glow="GLOW_MAIN" if side < 0 else "GLOW_ALT",
                            layers=2, spikes=True)
        pylon_base = sh + Vector((side * 0.11, 0.07, 0.10))
        pylon_top = pylon_base + Vector((side * 0.12, 0.05, 0.32))
        add_tube(bm, [pylon_base, pylon_base.lerp(pylon_top, 0.5), pylon_top],
                 [(0.082, 0.076), (0.074, 0.066), (0.054, 0.050)], 8, "SPECIAL_A", sq_power=0.80)
        # Load-bearing armored brace from dorsal reactor into pylon
        add_tube(bm, [chest + Vector((side * 0.14, 0.16, 0.08)), pylon_base.lerp(pylon_top, 0.55)],
                 [(0.036, 0.032), (0.026, 0.024)], 7, "ARMOR_MAIN")
        add_torus(bm, pylon_base.lerp(pylon_top, 0.86), 0.066, 0.012, 0.016, 12, 5, "TRIM_METAL")
        add_spike(bm, pylon_top, Vector((side * 0.38, 0.16, 0.90)), 0.16, 0.026, "TRIM_METAL", segs=5, sides=6)

        # Tighter plasma capacitor orb caged above pylon
        orb_c = pylon_top + Vector((side * 0.11, -0.02, 0.15))
        orb_zone = "GLOW_MAIN" if side < 0 else "GLOW_ALT"
        add_sphere(bm, orb_c, 0.082, orb_zone, segs=14, rings=10)
        add_torus(bm, orb_c, 0.118, 0.011, 0.013, 18, 5, "TRIM_METAL", rot_euler=(0.55, side * 0.42, 0.0))
        add_torus(bm, orb_c, 0.136, 0.008, 0.009, 18, 5, "ARMOR_MAIN", rot_euler=(-0.62, side * -0.35, 0.4))

    # Heavy dorsal reactor carapace
    add_bevel_shell(bm, chest + Vector((0, 0.19, 0.04)), (0.34, 0.15, 0.34), "SPECIAL_A", bevel=0.026, taper_top=(1.15, 0.82))
    add_torus(bm, chest + Vector((0, 0.26, 0.04)), 0.095, 0.014, 0.016, 16, 5, "TRIM_METAL", rot_euler=(math.pi * 0.5, 0, 0))
    add_sphere(bm, chest + Vector((0, 0.25, 0.04)), (0.068, 0.036, 0.068), "GLOW_MAIN", segs=10, rings=7)

    # Massive SIEGE STAFF with sharper tri-pronged plasma mortar head!
    r_el = anc["sh_r"] + Vector((-0.14, -0.08, -0.24))
    r_wr = r_el + Vector((-0.06, -0.18, -0.06))
    r_palm, _, _, _ = add_arm(bm, anc["sh_r"], r_el, r_wr, zones, bulk=1.10)
    l_el = anc["sh_l"] + Vector((0.14, -0.10, -0.24))
    l_wr = l_el + Vector((0.02, -0.20, -0.02))
    l_palm, _, _, _ = add_arm(bm, anc["sh_l"], l_el, l_wr, zones, bulk=1.10)
    add_sphere(bm, l_palm + Vector((0.02, -0.08, 0.06)), 0.044, "GLOW_ALT", segs=10, rings=7)

    sx, sy = r_palm.x - 0.02, r_palm.y - 0.02
    add_tube(bm, [Vector((sx, sy, 0.04)), Vector((sx, sy, 0.80)), Vector((sx, sy, 1.50))],
             [0.024, 0.030, 0.036], 10, "GUNMETAL")
    add_prism_hex(bm, Vector((sx, sy, 0.10)), 0.044, 0.16, "TRIM_METAL", taper=0.8)
    for fz in (0.48, 0.98, 1.44):
        add_torus(bm, Vector((sx, sy, fz)), 0.046, 0.012, 0.015, 12, 5, "TRIM_METAL")
    head_c = Vector((sx, sy, 1.72))
    for k in range(3):
        ang = (k / 3.0) * math.tau + 0.5
        dx, dy = math.cos(ang), math.sin(ang)
        pr_pts = [
            head_c + Vector((dx * 0.05, dy * 0.05, -0.24)),
            head_c + Vector((dx * 0.16, dy * 0.16, -0.02)),
            head_c + Vector((dx * 0.10, dy * 0.10,  0.24)),
        ]
        add_tube(bm, pr_pts, [0.026, 0.028, 0.008], 7, "ARMOR_MAIN")
        add_torus(bm, pr_pts[1], 0.034, 0.008, 0.008, 8, 5, "TRIM_METAL")
    add_sphere(bm, head_c, 0.088, "GLOW_MAIN", segs=14, rings=10)
    add_torus(bm, head_c, 0.128, 0.010, 0.012, 18, 5, "GLOW_ALT", rot_euler=(0.75, 0.25, 0.0))


# ---------------------------------------------------------------------------
# 5. void_holografico — Elite Profane Holographic Knight (H=2.24m)
# ---------------------------------------------------------------------------

def build_void_holografico(bm: bmesh.types.BMesh):
    zones = {
        "thigh": "UNDERSUIT", "greave": "UNDERSUIT", "boot": "ARMOR_MAIN",
        "armor": "ARMOR_SECONDARY", "armor_sec": "ARMOR_MAIN",
        "undersuit": "UNDERSUIT", "belt": "ARMOR_MAIN", "trim": "TRIM_METAL", "hand": "ARMOR_MAIN",
    }
    anc = build_humanoid_sculpted(
        bm, {"pelvis_z": 0.96, "foot_x": 0.22, "l_foot_y": -0.10, "r_foot_y": 0.08},
        zones, bulk=1.10, trim_glow="GLOW_MAIN"
    )
    hc = anc["head"]
    chest = anc["chest"]

    # Raised armored gold gorget seating the helm solidly
    add_torus(bm, anc["neck"] + Vector((0, 0.005, 0.022)), 0.148, 0.028, 0.044, 18, 6, "TRIM_METAL",
              rot_euler=(0.20, 0.0, 0.0), rect_power=0.72)

    # Faceted profane hardlight helm with concentric glowing optic ring (card_holografico nod!)
    add_sculpted_helm(bm, hc, "ARMOR_MAIN", "DARK_VISOR", sx=0.110, sy=0.132, sz=0.146)
    add_torus(bm, hc + Vector((0, -0.118, 0.016)), 0.048, 0.008, 0.009, 16, 5, "GLOW_MAIN",
              rot_euler=(math.pi * 0.5, 0.0, 0.0))
    add_sphere(bm, hc + Vector((0, -0.120, 0.016)), (0.024, 0.010, 0.024), "GLOW_ALT", segs=10, rings=7)

    # TOWERING HARDLIGHT CROWN (7 sculpted gold-edged geometric spires!)
    add_torus(bm, hc + Vector((0, -0.004, 0.112)), 0.118, 0.016, 0.020, 18, 5, "TRIM_METAL",
              rot_euler=(0.06, 0.0, 0.0), rect_power=0.72)
    for k in range(7):
        ang = -math.pi * 0.85 + (k / 6.0) * math.pi * 1.70
        center_boost = 1.0 - abs(k - 3) / 4.0
        sp_h = 0.13 + center_boost * 0.18
        base = hc + Vector((math.sin(ang) * 0.115, -math.cos(ang) * 0.118, 0.118))
        tip_dir = Vector((math.sin(ang) * 0.28, -math.cos(ang) * 0.14, 0.96)).normalized()
        add_blade(bm, base, tip_dir, Vector((math.sin(ang), -math.cos(ang), 0.0)),
                  sp_h, [0.042, 0.036, 0.018, 0.004], 0.016,
                  "GLOW_ALT" if k == 3 else "TRIM_METAL", double_edge=True)

    # Ornate front & rear hardlight filigree tabards + armored thigh faulds
    for side in (-1.0, 1.0):
        def _fauld(u: float, v: float, sd=side) -> Vector:
            ang = sd * (0.28 + u * 1.10)
            r = 0.19 + v * 0.09
            return Vector((math.sin(ang) * r, -math.cos(ang) * r * 0.72 + 0.02, anc["pelvis"].z + 0.06 - v * 0.42))
        add_curved_plate(bm, 6, 5, _fauld, "ARMOR_MAIN", thickness=0.018)
    def _ftab(u: float, v: float) -> Vector:
        return Vector(((u - 0.5) * (0.22 - 0.04 * v), -0.155 - v * 0.05, anc["pelvis"].z + 0.04 - v * 0.62))
    add_curved_plate(bm, 6, 6, _ftab, "FILIGREE_STOLE", thickness=0.014,
                     tatter_fn=lambda u: 0.78 + 0.22 * (1.0 - abs(u - 0.5) * 1.8))

    # Majestic WINGED HOLOGRAPHIC PAULDRONS (4 sweeping seraphic hardlight feathers per side!)
    for side in (-1.0, 1.0):
        sh = anc["sh_r"] if side < 0 else anc["sh_l"]
        add_pauldron_curved(bm, sh + Vector((0, 0, 0.02)), side, (0.175, 0.165, 0.138),
                            "SPECIAL_A", "TRIM_METAL", zone_glow="GLOW_MAIN", layers=2, spikes=False)
        # Sculpted curved gold wing-pinion mount
        pinion_pts = [
            sh + Vector((side * 0.06, 0.10, 0.04)),
            sh + Vector((side * 0.19, 0.16, 0.16)),
            sh + Vector((side * 0.34, 0.24, 0.30)),
        ]
        add_tube(bm, pinion_pts, [0.028, 0.024, 0.014], 8, "TRIM_METAL")
        # 4 gracefully arched overlapping hardlight feathers fanning upward & back!
        for w_idx, (t_m, w_len, w_dx, w_dy, w_dz, w_zone) in enumerate((
            (0.92, 0.72, 0.62, 0.42, 0.66, "GLOW_MAIN"),
            (0.66, 0.66, 0.78, 0.42, 0.46, "BLADE"),
            (0.40, 0.56, 0.86, 0.40, 0.24, "GLOW_ALT"),
            (0.16, 0.44, 0.88, 0.36, 0.02, "BLADE"),
        )):
            p_base = pinion_pts[0].lerp(pinion_pts[2], t_m)
            w_dir = Vector((side * w_dx, w_dy, w_dz)).normalized()
            w_edge = Vector((side * -0.18, -0.22, 0.96)).normalized()
            add_blade(bm, p_base, w_dir, w_edge, w_len,
                      [0.088, 0.118, 0.098, 0.060, 0.026, 0.008], 0.018, w_zone, curve=0.14)

    # Graceful sculpted velvet rear mantle cape (vertical pleats, no cardboard trapezoid!)
    def _cape(u: float, v: float) -> Vector:
        t = u * 2.0 - 1.0
        w = 0.20 + v * 0.30
        fold = 0.042 * math.sin(t * math.pi * 3.0) * (0.25 + 0.75 * v)
        return Vector((t * w, 0.15 + v * 0.30 + fold + 0.03 * (t * t) * v,
                       max(0.08, anc["sh_l"].z + 0.04 - v * 1.44)))
    add_curved_plate(bm, 12, 10, _cape, "CLOTH", thickness=0.014,
                     tatter_fn=lambda u: 0.78 + 0.22 * math.cos((u - 0.5) * math.pi * 2.0))

    # Sacred glowing chest core
    add_torus(bm, chest + Vector((0, -0.19, 0.03)), 0.068, 0.012, 0.014, 16, 5, "TRIM_METAL",
              rot_euler=(math.pi * 0.5, 0.0, 0.0))
    add_sphere(bm, chest + Vector((0, -0.19, 0.03)), (0.046, 0.024, 0.046), "GLOW_MAIN", segs=10, rings=7)

    # Right arm: RELIC HARDLIGHT LANCE angled heroically forward/upward!
    r_el = anc["sh_r"] + Vector((-0.14, -0.06, -0.24))
    r_wr = r_el + Vector((-0.06, -0.18, -0.06))
    r_palm, _, _, _ = add_arm(bm, anc["sh_r"], r_el, r_wr, zones, bulk=1.08)
    l_dir = Vector((-0.08, -0.44, 0.89)).normalized()
    l_edge = Vector((0.92, -0.22, 0.02)).normalized()
    add_tube(bm, [r_palm - l_dir * 0.65, r_palm + l_dir * 0.42], [0.022, 0.028], 10, "TRIM_METAL")
    add_prism_hex(bm, r_palm - l_dir * 0.72, 0.036, 0.16, "TRIM_METAL",
                  rot_euler=(-l_dir).to_track_quat('Z', 'Y').to_euler(), taper=0.8)
    g_pos = r_palm + l_dir * 0.36
    add_torus(bm, g_pos, 0.084, 0.018, 0.024, 16, 6, "TRIM_METAL",
              rot_euler=l_dir.to_track_quat('Z', 'Y').to_euler())
    add_blade(bm, g_pos, l_dir, l_edge, 1.05,
              [0.14, 0.16, 0.125, 0.082, 0.040, 0.008], 0.034, "BLADE", double_edge=True)
    add_sphere(bm, g_pos + l_dir * 0.06, 0.044, "GLOW_ALT", segs=10, rings=7)

    # Left arm: Towering RELIC PRISM SHIELD with 1:1 square UV sigil, closed gold rim & cross-rib!
    l_el = anc["sh_l"] + Vector((0.12, -0.08, -0.22))
    l_wr = l_el + Vector((0.02, -0.20, -0.06))
    add_arm(bm, anc["sh_l"], l_el, l_wr, zones, bulk=1.08)
    sh_c = l_el.lerp(l_wr, 0.62) + Vector((0.13, -0.06, 0.02))
    sh_rot = (0.14, 0.36, -0.58)
    smat = Euler(sh_rot, "XYZ").to_matrix()
    def _kite_shield(u: float, v: float) -> Vector:
        w = 0.25 * (1.0 - (v ** 1.75) * 0.90)
        local = Vector((0.032 * math.sin(u * math.pi), (u - 0.5) * w * 2.0, (0.36 - v * 0.78)))
        return sh_c + smat @ local
    sh_faces = add_curved_plate(bm, 8, 8, _kite_shield, "SPECIAL_B", thickness=0.026)
    # Remap shield face UVs strictly 1:1 square so the profane concentric sigil is crisp & circular!
    uv_l = _uv_layer(bm)
    smat_inv = smat.inverted()
    for f in sh_faces:
        for lp in f.loops:
            loc = smat_inv @ (lp.vert.co - sh_c)
            lu = max(0.02, min(0.98, 0.5 + loc.y / 0.52))
            lv = max(0.02, min(0.98, 0.5 + (loc.z - 0.06) / 0.52))
            lp[uv_l].uv = tile_uv("SPECIAL_B", lu, lv)
    # Closed continuous gold rim border hugging the entire kite shield down to the bottom finial!
    rim_pts = (
        [_kite_shield(i / 6.0, 0.0) for i in range(7)]
        + [_kite_shield(1.0, i / 7.0) for i in range(1, 8)]
        + [_kite_shield(0.5, 1.0)]
        + [_kite_shield(0.0, i / 7.0) for i in range(7, 0, -1)]
    )
    add_tube(bm, rim_pts, 0.016, 6, "TRIM_METAL", True, True)
    # Forged vertical gold cross-spine
    add_tube(bm, [_kite_shield(0.5, i / 6.0) + smat @ Vector((0.016, 0.0, 0.0)) for i in range(7)],
             0.010, 5, "TRIM_METAL", True, True)
    add_torus(bm, sh_c + smat @ Vector((0.036, 0.0, 0.06)), 0.145, 0.011, 0.013, 22, 6, "GLOW_MAIN",
              rot_euler=(sh_rot[0], sh_rot[1] + math.pi * 0.5, sh_rot[2]))


BUILDERS = {
    "void_saqueador":   build_void_saqueador,
    "void_espectro":    build_void_espectro,
    "void_tecela":      build_void_tecela,
    "void_arcanista":   build_void_arcanista,
    "void_holografico": build_void_holografico,
}


# ---------------------------------------------------------------------------
# Material, Normalization, Export, Audit & Meta
# ---------------------------------------------------------------------------

def create_model_material(tex_paths: Dict[str, pathlib.Path]) -> bpy.types.Material:
    mat = bpy.data.materials.new(name="model")
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    out.location = (560, 0)
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.location = (220, 0)
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])

    def _tex(key: str, colorspace: str, loc: Tuple[int, int]):
        img = bpy.data.images.load(str(tex_paths[key]), check_existing=False)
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
    bsdf.inputs["Emission Strength"].default_value = 1.35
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
        seed = f"PlanetExplorer::ConquestVoidUnits5::{rel_fbx_path}" + ("" if salt == 0 else f"::{salt}")
        cand = hashlib.sha256(seed.encode("utf-8")).hexdigest()[:32]
        if cand not in used:
            used.add(cand)
            return cand
        salt += 1


def normalize_and_build_object(unit_id: str, target_h: float, mat: bpy.types.Material) -> Tuple[bpy.types.Object, int, Tuple[float, float, float]]:
    bm = bmesh.new()
    BUILDERS[unit_id](bm)
    # Strip any loose verts / edges not linked to faces and zero-area degenerate faces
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

    me = bpy.data.meshes.new(unit_id)
    bm.to_mesh(me)
    bm.free()
    me.materials.append(mat)
    me.calc_loop_triangles()
    tri_count = len(me.loop_triangles)

    obj = bpy.data.objects.new(unit_id, me)
    bpy.context.collection.objects.link(obj)
    obj.scale = (1.0, 1.0, 1.0)
    obj.rotation_euler = (0.0, 0.0, 0.0)
    obj.location = (0.0, 0.0, 0.0)

    xs, ys, zs = [v.co.x for v in me.vertices], [v.co.y for v in me.vertices], [v.co.z for v in me.vertices]
    return obj, tri_count, (max(xs) - min(xs), max(ys) - min(ys), max(zs) - min(zs))


def export_unit_fbx(obj: bpy.types.Object, out_path: pathlib.Path):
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


def reimport_and_audit(fbx_path: pathlib.Path, unit_id: str, target_h: float) -> Tuple[bpy.types.Object, Dict]:
    hdr = fbx_path.read_bytes()[:27]
    fbx_ver = struct.unpack("<I", hdr[23:27])[0]
    assert fbx_ver == 7400, f"{unit_id}: expected Binary FBX v7400, got {fbx_ver}"

    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=str(fbx_path))
    objs = list(bpy.data.objects)
    meshes = [o for o in objs if o.type == 'MESH']
    armatures = [o for o in objs if o.type == 'ARMATURE']
    assert len(meshes) == 1, f"{unit_id}: expected 1 mesh, got {len(meshes)}"
    assert len(armatures) == 0, f"{unit_id}: expected 0 armatures, got {len(armatures)}"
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
    assert loose_verts == 0, f"{unit_id}: found {loose_verts} loose verts"
    assert len(mats) == 1 and mats[0] == "model", f"{unit_id}: bad mats {mats}"
    assert len(imgs) == 5 and all(sz == (1024, 1024) and pk for _, sz, pk in imgs), f"{unit_id}: bad imgs {imgs}"
    assert abs(min_z) < 0.008 and abs(max_z - target_h) < 0.02, f"{unit_id}: bad z bounds {audit['world_z']}"
    return obj, audit


# ---------------------------------------------------------------------------
# Dark Studio 5x3 Cycles QA Contact Sheet (Front 3/4, Side, Rear 3/4)
# ---------------------------------------------------------------------------

def render_unit_3angles(obj: bpy.types.Object, audit: Dict, out_dir: pathlib.Path, unit_id: str, res: int = 384) -> List[pathlib.Path]:
    sc = bpy.context.scene
    sc.render.engine = 'CYCLES'
    sc.cycles.device = 'CPU'
    sc.cycles.samples = 18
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
                n.inputs["Emission Strength"].default_value = 1.45

    world = bpy.data.worlds.new("QAWorld")
    sc.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs["Color"].default_value = (0.015, 0.018, 0.030, 1.0)
        bg.inputs["Strength"].default_value = 0.55

    dims = audit["dims"]
    cx, cy = audit["center_xy"]
    h = dims[2]
    max_span = max(dims[0], dims[1], dims[2])

    bpy.ops.mesh.primitive_cylinder_add(vertices=48, radius=max(1.20, max_span * 0.72), depth=0.04, location=(cx, cy, -0.02))
    floor = bpy.context.active_object
    fmat = bpy.data.materials.new("QAFloor")
    fmat.use_nodes = True
    fbsdf = fmat.node_tree.nodes["Principled BSDF"]
    fbsdf.inputs["Base Color"].default_value = (0.030, 0.033, 0.046, 1.0)
    fbsdf.inputs["Roughness"].default_value = 0.68
    floor.data.materials.append(fmat)

    target = Vector((cx, cy, h * 0.50))
    dist = max(2.8, max_span * 2.15)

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

    s = max(1.0, max_span / 2.0)
    _area("Key",  ( 2.4 * s, -2.5 * s, 2.2 * s), 340.0 * s * s, 1.8 * s, (1.00, 0.95, 0.90))
    _area("Fill", (-2.6 * s, -1.6 * s, 1.5 * s), 145.0 * s * s, 2.4 * s, (0.68, 0.80, 1.00))
    _area("Rim",  (-1.8 * s,  2.7 * s, 2.1 * s), 390.0 * s * s, 1.6 * s, (0.86, 0.78, 1.00))
    _area("BackKey", (2.0 * s, 2.6 * s, 1.6 * s), 190.0 * s * s, 1.8 * s, (0.84, 0.90, 1.00))

    cam_data = bpy.data.cameras.new("QACam")
    cam_data.lens = 50.0
    cam = bpy.data.objects.new("QACam", cam_data)
    sc.collection.objects.link(cam)
    sc.camera = cam

    views = [
        ("front34", Vector(( 0.44 * dist, -0.88 * dist, 0.14 * dist))),
        ("side",    Vector(( 0.98 * dist, -0.14 * dist, 0.10 * dist))),
        ("rear34",  Vector((-0.46 * dist,  0.88 * dist, 0.18 * dist))),
    ]
    paths: List[pathlib.Path] = []
    for tag, offset in views:
        cam.location = target + offset
        cam.rotation_euler = (target - cam.location).normalized().to_track_quat('-Z', 'Y').to_euler()
        out_png = out_dir / f"{unit_id}_{tag}.png"
        sc.render.filepath = str(out_png)
        bpy.ops.render.render(write_still=True)
        paths.append(out_png)
    return paths


def compose_contact_sheet(rows_data: List[Dict], out_path: pathlib.Path):
    tw, th = 384, 384
    pad = 8
    lbl_h = 34
    hdr_h = 64
    w = 3 * tw + 4 * pad
    h = hdr_h + len(rows_data) * (th + lbl_h + pad) + pad
    sheet = Image.new("RGB", (w, h), (11, 13, 20))
    draw = ImageDraw.Draw(sheet)
    draw.text((16, 16),
              "Archon/Void Conquest Units (5 New FBXs) — Re-imported Binary FBX v7400 · Cycles AgX 3-Angle QA",
              fill=(236, 238, 248))
    for ci, col_lbl in enumerate(("FRONT 3/4 (-Y / Unity +Z)", "SIDE PROFILE (+X)", "REAR 3/4 (+Y)")):
        draw.text((pad + ci * (tw + pad) + 12, 40), col_lbl, fill=(170, 188, 224))
    for ri, row in enumerate(rows_data):
        y0 = hdr_h + ri * (th + lbl_h + pad)
        for ci, png_path in enumerate(row["pngs"]):
            x0 = pad + ci * (tw + pad)
            if png_path.exists():
                im = Image.open(png_path).convert("RGB").resize((tw, th), Image.Resampling.LANCZOS)
                sheet.paste(im, (x0, y0))
        draw.rectangle([pad, y0 + th, w - pad, y0 + th + lbl_h], fill=(16, 19, 28))
        info = (f"{row['id']}  |  {row['label']}  |  {row['tris']:,} tris  |  "
                f"{row['size_mb']:.2f} MB  |  H={row['dims'][2]:.2f}m  |  guid={row['guid']}")
        draw.text((pad + 12, y0 + th + 10), info, fill=(224, 218, 245))
    out_path.parent.mkdir(parents=True, exist_ok=True)
    sheet.save(out_path, format="PNG", optimize=True)


# ---------------------------------------------------------------------------
# Entrypoint
# ---------------------------------------------------------------------------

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

    target_metas = [RESOURCES_DIR / (rel + ".meta") for _, rel, _, _ in UNIT_SPECS]
    used_guids = collect_existing_guids(target_metas)
    tmp_root = pathlib.Path(tempfile.mkdtemp(prefix="cq_void_units_5_"))
    rows_data: List[Dict] = []

    try:
        for unit_id, rel_fbx, target_h, label in UNIT_SPECS:
            if only_set and unit_id not in only_set:
                continue
            bpy.ops.wm.read_factory_settings(use_empty=True)
            tex_dir = tmp_root / f"tex_{unit_id}"
            tex_paths = build_unit_atlas(unit_id, tex_dir)
            mat = create_model_material(tex_paths)
            obj, src_tris, _dims = normalize_and_build_object(unit_id, target_h, mat)

            out_fbx = RESOURCES_DIR / rel_fbx
            export_unit_fbx(obj, out_fbx)

            guid = deterministic_unique_guid(rel_fbx, used_guids)
            out_meta = pathlib.Path(str(out_fbx) + ".meta")
            meta_txt = FBX_META_TEMPLATE.format(guid=guid).replace("\r\n", "\n")
            out_meta.write_bytes(meta_txt.encode("utf-8"))

            re_obj, audit = reimport_and_audit(out_fbx, unit_id, target_h)
            pngs: List[pathlib.Path] = []
            if not args.no_render:
                pngs = render_unit_3angles(re_obj, audit, tmp_root, unit_id, res=384)

            nbytes = out_fbx.stat().st_size
            size_mb = nbytes / (1024 * 1024)
            rows_data.append({
                "id": unit_id, "rel": rel_fbx, "label": label,
                "tris": audit["tris"], "src_tris": src_tris,
                "size_mb": size_mb, "bytes": nbytes,
                "dims": audit["dims"], "z": audit["world_z"],
                "scale": audit["scale"], "guid": guid, "pngs": pngs,
                "em_links": audit["em_links"], "fbx_ver": audit["fbx_ver"],
                "mats": audit["mats"], "imgs": len(audit["imgs"]),
            })
            print(f"[BUILT+AUDITED] {unit_id}: v{audit['fbx_ver']} tris={audit['tris']} (src={src_tris}), "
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
