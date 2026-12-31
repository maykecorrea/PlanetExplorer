#!/usr/bin/env python3
"""
build_conquest_units_part2.py
Procedural AAA Blender 4.0.2 generator for 6 Archon heavy/AA/air/cosmic Conquest units (Part 2):
  1. Game/Assets/Resources/Models/ArchonBase/Units/arc_inf_bombardier.fbx
  2. Game/Assets/Resources/Models/ArchonBase/Units/arc_inf_templar.fbx
  3. Game/Assets/Resources/Models/ArchonBase/Units/archon_aa_orbital_flak.fbx
  4. Game/Assets/Resources/Models/ArchonBase/Units/archon_cosmic_wraith_fighter.fbx
  5. Game/Assets/Resources/Models/ArchonBase/Units/archon_cosmic_harpoon_corvette.fbx
  6. Game/Assets/Resources/Models/ArchonBase/Units/archon_air_siphon_frigate.fbx

Spec:
  - Single joined static mesh per FBX (`name = unit_id`), scale (1,1,1)
  - Base flush at Blender Z=0.0 (Unity Y=0.0), facing Blender -Y (Unity +Z)
  - Export: axis_forward='-Z', axis_up='Y', bake_space_transform=True,
            apply_scale_options='FBX_SCALE_ALL', mesh_smooth_type='FACE',
            path_mode='COPY', embed_textures=True, use_tspace=True
  - 1 material named `model` with Principled BSDF + embedded 1024x1024 4x4 tile-atlas PBR maps:
      _albedo (sRGB), _metallic (Non-Color), _roughness (Non-Color),
      _normal (Non-Color via Normal Map), _emissive (sRGB -> Emission Color)
  - Target ~8k-14k tris, ~1.3-2.5 MB per FBX
  - Exact void_drone.fbx.meta template with deterministic unique SHA-256 GUIDs
    checked against ALL Game/Assets/**/*.meta (LF line endings)
  - Re-imports exported FBXs for automated audit + 3x2 dark studio Cycles QA contact sheet
  - Cleans up temporary PNG texture & render folders completely
"""

from __future__ import annotations

import argparse
import hashlib
import math
import pathlib
import random
import re
import shutil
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
RESOURCES_DIR = REPO_ROOT / "Game" / "Assets" / "Resources"
ASSETS_DIR = REPO_ROOT / "Game" / "Assets"

QA_SHEET_DEFAULT = pathlib.Path(
    "/home/antigravity/.gemini/jetski/brain/v1/default/"
    "jetski_remote_agents_3p_devbox/983b108c-e908-451b-a069-fa2ba65ec636/"
    "conquest_units_part2_qa.png"
)

ATLAS_RES = 1024
TILE_GRID = 4
TILE_PX = ATLAS_RES // TILE_GRID  # 256
TILE_UV = 1.0 / TILE_GRID         # 0.25
TILE_PAD = 0.014

ZONES: Dict[str, Tuple[int, int]] = {
    "ARMOR_MAIN":      (0, 0),
    "UNDERSUIT":       (1, 0),
    "TRIM_METAL":      (2, 0),
    "CLOTH":           (3, 0),
    "GLOW_MAIN":       (0, 1),
    "ARMOR_VEIN":      (1, 1),
    "GUNMETAL":        (2, 1),
    "LEATHER":         (3, 1),
    "BLADE":           (0, 2),
    "SPECIAL_A":       (1, 2),
    "SPECIAL_B":       (2, 2),
    "DARK_VISOR":      (3, 2),
    "SILVER_EDGE":     (0, 3),
    "GLOW_ALT":        (1, 3),
    "ARMOR_SECONDARY": (2, 3),
    "DARK_RECESS":     (3, 3),
}

UNIT_SPECS = [
    ("arc_inf_bombardier",             "Models/ArchonBase/Units/arc_inf_bombardier.fbx",             1.95, "Archon Siege Mortar-Exosuit"),
    ("arc_inf_templar",                "Models/ArchonBase/Units/arc_inf_templar.fbx",                1.98, "Archon Astral Templar"),
    ("archon_aa_orbital_flak",         "Models/ArchonBase/Units/archon_aa_orbital_flak.fbx",         2.00, "Archon Quad-Flak Platform"),
    ("archon_cosmic_wraith_fighter",   "Models/ArchonBase/Units/archon_cosmic_wraith_fighter.fbx",   2.20, "Archon Stealth Scythe-Fighter"),
    ("archon_cosmic_harpoon_corvette", "Models/ArchonBase/Units/archon_cosmic_harpoon_corvette.fbx", 2.80, "Archon Gravity-Harpoon Corvette"),
    ("archon_air_siphon_frigate",      "Models/ArchonBase/Units/archon_air_siphon_frigate.fbx",      2.35, "Archon Siphon Support Frigate"),
]

# Byte-identical template to Game/Assets/Resources/Models/ArchonBase/Units/void_drone.fbx.meta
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
# Procedural Noise & 1024x1024 PBR Tile-Atlas Synthesis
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
    v00 = grid[np.ix_(y0, x0)]
    v10 = grid[np.ix_(y0, x1)]
    v01 = grid[np.ix_(y1, x0)]
    v11 = grid[np.ix_(y1, x1)]
    top = v00 * (1.0 - sx[None, :]) + v10 * sx[None, :]
    bot = v01 * (1.0 - sx[None, :]) + v11 * sx[None, :]
    return top * (1.0 - sy[:, None]) + bot * sy[:, None]


def fbm_tile(sz: int, base_freq: int = 4, octaves: int = 4, seed: int = 1) -> np.ndarray:
    acc = np.zeros((sz, sz), dtype=np.float32)
    amp = 0.5
    norm = 0.0
    for i in range(octaves):
        acc += _hash_noise_2d(sz, sz, base_freq * (2 ** i), seed + i * 97) * amp
        norm += amp
        amp *= 0.5
    return acc / max(norm, 1e-6)


def height_to_normal(height: np.ndarray, strength: float = 2.6) -> np.ndarray:
    dx = (np.roll(height, -1, axis=1) - np.roll(height, 1, axis=1)) * 0.5 * strength
    dy = (np.roll(height, -1, axis=0) - np.roll(height, 1, axis=0)) * 0.5 * strength
    nx, ny, nz = -dx, dy, np.ones_like(height)
    inv_len = 1.0 / np.sqrt(nx * nx + ny * ny + nz * nz + 1e-8)
    rgb = np.stack([(nx * inv_len) * 0.5 + 0.5,
                    (ny * inv_len) * 0.5 + 0.5,
                    (nz * inv_len) * 0.5 + 0.5], axis=-1)
    return np.clip(rgb, 0.0, 1.0)


def _rgb(c: Sequence[float]) -> np.ndarray:
    return np.array(c, dtype=np.float32).reshape(1, 1, 3)


def _lerp_rgb(c0: Sequence[float], c1: Sequence[float], t: np.ndarray) -> np.ndarray:
    tt = np.clip(t, 0.0, 1.0)[..., None]
    return _rgb(c0) * (1.0 - tt) + _rgb(c1) * tt


def _tile_panel_mask(sz: int, cols: int = 2, rows: int = 2, seam_w: float = 0.020) -> Tuple[np.ndarray, np.ndarray]:
    u = np.linspace(0.0, 1.0, sz, endpoint=False, dtype=np.float32)
    v = np.linspace(0.0, 1.0, sz, endpoint=False, dtype=np.float32)
    uu, vv = np.meshgrid(u, v)
    pu = np.abs(((uu * cols) % 1.0) - 0.5) * 2.0
    pv = np.abs(((vv * rows) % 1.0) - 0.5) * 2.0
    edge = np.maximum(pu, pv)
    seam = np.clip((edge - (1.0 - seam_w * 2.0)) / (seam_w * 1.4), 0.0, 1.0)
    bevel = 1.0 - np.clip((edge - (1.0 - seam_w * 5.0)) / (seam_w * 4.5), 0.0, 1.0)
    return seam, bevel


def _draw_cracks_veins(sz: int, seed: int, count: int = 12, width: int = 2, branch_prob: float = 0.40) -> np.ndarray:
    img = Image.new("L", (sz, sz), 0)
    draw = ImageDraw.Draw(img)
    rng = random.Random(seed)
    for _ in range(count):
        x = rng.uniform(sz * 0.08, sz * 0.92)
        y = rng.uniform(sz * 0.08, sz * 0.92)
        ang = rng.uniform(0, math.tau)
        pts = [(x, y)]
        for _s in range(rng.randint(5, 10)):
            ang += rng.uniform(-0.68, 0.68)
            step = rng.uniform(sz * 0.04, sz * 0.11)
            x = max(6, min(sz - 7, x + math.cos(ang) * step))
            y = max(6, min(sz - 7, y + math.sin(ang) * step))
            pts.append((x, y))
            if rng.random() < branch_prob and len(pts) > 2:
                bx, by = x, y
                bang = ang + rng.choice([-1, 1]) * rng.uniform(0.55, 1.15)
                bpts = [(bx, by)]
                for _b in range(rng.randint(2, 5)):
                    bang += rng.uniform(-0.5, 0.5)
                    bstep = rng.uniform(sz * 0.03, sz * 0.07)
                    bx = max(6, min(sz - 7, bx + math.cos(bang) * bstep))
                    by = max(6, min(sz - 7, by + math.sin(bang) * bstep))
                    bpts.append((bx, by))
                draw.line(bpts, fill=190, width=max(1, width - 1))
        draw.line(pts, fill=255, width=width)
    return np.asarray(img, dtype=np.float32) / 255.0


def _glow_blur(mask: np.ndarray, radius: float = 3.0) -> np.ndarray:
    im = Image.fromarray(np.clip(mask * 255, 0, 255).astype(np.uint8), mode="L")
    bl = im.filter(ImageFilter.GaussianBlur(radius=radius))
    return np.asarray(bl, dtype=np.float32) / 255.0


def _make_tile_armor(
    sz: int, base: Sequence[float], dark: Sequence[float], edge_hi: Sequence[float],
    metal: float, rough_base: float, seed: int, cols: int = 2, rows: int = 2,
    scratches: float = 0.08, panel_strength: float = 3.0, rivets: bool = True,
) -> Dict[str, np.ndarray]:
    n1 = fbm_tile(sz, 4, 4, seed)
    n2 = fbm_tile(sz, 16, 2, seed + 17)
    seam, bevel = _tile_panel_mask(sz, cols, rows, 0.022)
    u = np.linspace(0, 1, sz, endpoint=False, dtype=np.float32)
    v = np.linspace(0, 1, sz, endpoint=False, dtype=np.float32)
    uu, vv = np.meshgrid(u, v)

    streak = _hash_noise_2d(sz, sz, 64, seed + 31)
    streak = (np.roll(streak, -2, axis=1) + np.roll(streak, -1, axis=1) + streak +
              np.roll(streak, 1, axis=1) + np.roll(streak, 2, axis=1)) / 5.0

    h = 0.55 + bevel * 0.25 - seam * 0.42 + (n1 - 0.5) * 0.09 + (n2 - 0.5) * 0.05 + (streak - 0.5) * 0.03
    wear = np.clip((1.0 - bevel) * 1.45 - seam * 0.8 + (n2 - 0.55) * scratches * 4.0, 0.0, 1.0)
    if rivets:
        pu = (uu * cols) % 1.0
        pv = (vv * rows) % 1.0
        for cx in (0.10, 0.90):
            for cy in (0.10, 0.90):
                d = np.sqrt((pu - cx) ** 2 + (pv - cy) ** 2)
                riv = np.clip(1.0 - d / 0.036, 0.0, 1.0)
                h += riv * 0.22
                wear = np.maximum(wear, riv * 0.65)

    albedo = _lerp_rgb(base, dark, seam * 0.85 + (1.0 - n1) * 0.22)
    albedo = albedo * (1.0 - wear[..., None] * 0.22) + _rgb(edge_hi) * (wear[..., None] * 0.36)
    if scratches > 0.01:
        sc = np.clip((_hash_noise_2d(sz, sz, 32, seed + 55) - 0.80) * 6.0, 0.0, 1.0)
        albedo = np.clip(albedo + sc[..., None] * scratches * 0.55, 0.0, 1.0)
        h -= sc * scratches * 0.12

    metallic = np.full((sz, sz), metal, dtype=np.float32) * (1.0 - seam * 0.55)
    roughness = np.clip(rough_base + (1.0 - n1) * 0.12 + seam * 0.28 - wear * 0.08, 0.08, 0.96)
    return {
        "albedo": np.clip(albedo, 0, 1),
        "metallic": metallic,
        "roughness": roughness,
        "normal": height_to_normal(h, panel_strength),
        "emissive": np.zeros((sz, sz, 3), dtype=np.float32),
    }


def _make_tile_weave(
    sz: int, base: Sequence[float], alt: Sequence[float],
    metal: float, rough_base: float, freq: int, seed: int, hex_like: bool = False,
) -> Dict[str, np.ndarray]:
    u = np.linspace(0, 1, sz, endpoint=False, dtype=np.float32)
    v = np.linspace(0, 1, sz, endpoint=False, dtype=np.float32)
    uu, vv = np.meshgrid(u, v)
    n = fbm_tile(sz, 6, 3, seed)
    if hex_like:
        a = np.sin(uu * math.tau * freq) * np.sin(vv * math.tau * freq)
        b = np.sin((uu * 0.5 + vv * 0.866) * math.tau * freq)
        pat = np.clip(0.5 + 0.5 * (0.6 * a + 0.4 * b), 0.0, 1.0)
        rib = 0.5 + 0.5 * np.sin(vv * math.tau * 8.0)
        h = 0.4 + pat * 0.32 + rib * 0.18 + (n - 0.5) * 0.08
    else:
        warp = 0.5 + 0.5 * np.sin(uu * math.tau * freq)
        weft = 0.5 + 0.5 * np.sin(vv * math.tau * freq)
        checker = ((np.floor(uu * freq * 2) + np.floor(vv * freq * 2)) % 2).astype(np.float32)
        pat = warp * checker + weft * (1.0 - checker)
        folds = 0.5 + 0.5 * np.sin(uu * math.tau * 3.0 + n * 1.6)
        h = 0.35 + pat * 0.16 + folds * 0.38 + (n - 0.5) * 0.10
    albedo = _lerp_rgb(alt, base, pat * 0.55 + n * 0.45)
    if not hex_like:
        hem = np.clip((vv - 0.72) / 0.28, 0.0, 1.0)
        albedo = albedo * (1.0 - hem[..., None] * 0.38)
    rough = np.clip(rough_base + (1.0 - pat) * 0.10 + (1.0 - n) * 0.08, 0.15, 0.98)
    return {
        "albedo": np.clip(albedo, 0, 1),
        "metallic": np.full((sz, sz), metal, dtype=np.float32),
        "roughness": rough,
        "normal": height_to_normal(h, 2.2),
        "emissive": np.zeros((sz, sz, 3), dtype=np.float32),
    }


def _make_tile_glow(
    sz: int, core_rgb: Sequence[float], mid_rgb: Sequence[float], hot_rgb: Sequence[float],
    scan_freq: float = 18.0, seed: int = 9,
) -> Dict[str, np.ndarray]:
    u = np.linspace(0, 1, sz, endpoint=False, dtype=np.float32)
    v = np.linspace(0, 1, sz, endpoint=False, dtype=np.float32)
    uu, vv = np.meshgrid(u, v)
    n = fbm_tile(sz, 4, 3, seed)
    scan = 0.86 + 0.14 * np.sin(vv * math.tau * scan_freq + n * 2.4)
    radial = np.clip(1.0 - np.sqrt((uu - 0.5) ** 2 + (vv - 0.5) ** 2) * 1.35, 0.0, 1.0)
    energy = np.clip((0.55 + radial * 0.45) * scan + (n - 0.5) * 0.20, 0.0, 1.0)
    base_col = _lerp_rgb(mid_rgb, core_rgb, energy)
    hot_t = np.clip((energy - 0.72) * 3.3, 0.0, 1.0)[..., None]
    col = base_col * (1.0 - hot_t) + _rgb(hot_rgb) * hot_t
    return {
        "albedo": np.clip(col, 0, 1),
        "metallic": np.full((sz, sz), 0.10, dtype=np.float32),
        "roughness": np.full((sz, sz), 0.14, dtype=np.float32),
        "normal": height_to_normal(0.5 + 0.08 * n, 0.8),
        "emissive": np.clip(col, 0, 1),
    }


def _make_tile_vein_armor(
    sz: int, base: Sequence[float], dark: Sequence[float], vein_rgb: Sequence[float],
    hot_rgb: Sequence[float], metal: float, rough: float, seed: int, count: int = 12,
) -> Dict[str, np.ndarray]:
    arm = _make_tile_armor(sz, base, dark, vein_rgb, metal, rough, seed, cols=2, rows=2, scratches=0.06, rivets=False)
    cracks = _draw_cracks_veins(sz, seed + 101, count=count, width=2, branch_prob=0.38)
    halo = _glow_blur(cracks, radius=3.2)
    core = np.clip(cracks * 1.3, 0.0, 1.0)
    em = _rgb(vein_rgb) * halo[..., None] * 0.44 + _rgb(hot_rgb) * core[..., None] * 0.85
    albedo = arm["albedo"] * (1.0 - halo[..., None] * 0.30) + em * 0.65
    n_arm = fbm_tile(sz, 8, 3, seed + 5)
    normal = height_to_normal(0.5 + n_arm * 0.15 - cracks * 0.42, 3.2)
    rough_m = np.clip(arm["roughness"] * (1.0 - core * 0.72) + core * 0.14, 0.08, 0.95)
    return {
        "albedo": np.clip(albedo, 0, 1),
        "metallic": arm["metallic"] * (1.0 - core * 0.8),
        "roughness": rough_m,
        "normal": normal,
        "emissive": np.clip(em, 0, 1),
    }


def _make_tile_blade(
    sz: int, spine_rgb: Sequence[float], mid_rgb: Sequence[float], edge_rgb: Sequence[float],
    hot_rgb: Sequence[float], metal_spine: float, seed: int, emit_from: float = 0.25,
) -> Dict[str, np.ndarray]:
    u = np.linspace(0, 1, sz, endpoint=False, dtype=np.float32)
    v = np.linspace(0, 1, sz, endpoint=False, dtype=np.float32)
    uu, vv = np.meshgrid(u, v)
    n = fbm_tile(sz, 6, 4, seed)
    arc = np.clip(np.sin((vv * 11.0 + n * 3.8) * math.pi) * 0.5 + 0.5, 0.0, 1.0) ** 4
    grad = np.clip(uu + (n - 0.5) * 0.14, 0.0, 1.0)
    t1 = np.clip(grad / 0.52, 0.0, 1.0)
    t2 = np.clip((grad - 0.46) / 0.54, 0.0, 1.0)
    col = _lerp_rgb(spine_rgb, mid_rgb, t1)
    col = col * (1.0 - t2[..., None]) + _rgb(edge_rgb) * t2[..., None]
    hot = np.clip((grad - 0.76) * 4.5 + arc * grad * 0.55, 0.0, 1.0)
    col = col * (1.0 - hot[..., None] * 0.62) + _rgb(hot_rgb) * (hot[..., None] * 0.85)
    em_mask = np.clip((grad - emit_from) / max(1.0 - emit_from, 0.05), 0.0, 1.0) ** 1.25
    em_mask = np.clip(em_mask + arc * grad * 0.52, 0.0, 1.0)
    em = col * em_mask[..., None]
    h = np.clip(1.0 - np.abs(uu - 0.34) * 1.4, 0.0, 1.0) * 0.55 + n * 0.06
    return {
        "albedo": np.clip(col, 0, 1),
        "metallic": np.clip(metal_spine * (1.0 - em_mask * 0.82), 0.06, 0.96),
        "roughness": np.clip(0.30 * (1.0 - em_mask * 0.65) + 0.10, 0.08, 0.55),
        "normal": height_to_normal(h, 2.2),
        "emissive": np.clip(em, 0, 1),
    }


def _make_tile_leather(sz: int, base: Sequence[float], dark: Sequence[float], seed: int) -> Dict[str, np.ndarray]:
    n1 = fbm_tile(sz, 16, 3, seed)
    n2 = fbm_tile(sz, 6, 2, seed + 23)
    u = np.linspace(0, 1, sz, endpoint=False, dtype=np.float32)
    v = np.linspace(0, 1, sz, endpoint=False, dtype=np.float32)
    uu, vv = np.meshgrid(u, v)
    stitch = (((uu < 0.08) | (uu > 0.92)) & (np.sin(vv * math.tau * 22.0) > 0.4)).astype(np.float32)
    col = _lerp_rgb(dark, base, n1 * 0.55 + n2 * 0.45)
    col = col * (1.0 - stitch[..., None] * 0.25) + _rgb((0.48, 0.38, 0.24)) * (stitch[..., None] * 0.55)
    return {
        "albedo": np.clip(col, 0, 1),
        "metallic": np.full((sz, sz), 0.08, dtype=np.float32),
        "roughness": np.clip(0.68 + (1.0 - n1) * 0.18, 0.45, 0.92),
        "normal": height_to_normal(0.45 + n1 * 0.22 + stitch * 0.18, 2.0),
        "emissive": np.zeros((sz, sz, 3), dtype=np.float32),
    }


def _make_tile_vents(sz: int, panel_rgb: Sequence[float], slot_rgb: Sequence[float], glow_rgb: Sequence[float],
                     ribs: int = 10, seed: int = 20, full_glow: bool = False) -> Dict[str, np.ndarray]:
    u = np.linspace(0, 1, sz, endpoint=False, dtype=np.float32)
    v = np.linspace(0, 1, sz, endpoint=False, dtype=np.float32)
    uu, vv = np.meshgrid(u, v)
    n = fbm_tile(sz, 4, 3, seed)
    louver = np.sin(vv * math.tau * ribs)
    in_slot = ((uu > 0.10) & (uu < 0.90) & (louver < -0.22)).astype(np.float32)
    frame = ((uu < 0.10) | (uu > 0.90) | (vv < 0.06) | (vv > 0.94)).astype(np.float32)
    col = _lerp_rgb(panel_rgb, slot_rgb, in_slot * 0.92 + (1.0 - n) * 0.08)
    col = col * (1.0 - frame[..., None] * 0.15) + _rgb((0.46, 0.36, 0.20)) * (frame[..., None] * 0.35)
    glow_mask = in_slot if full_glow else (in_slot * np.exp(-((vv - 0.5) / 0.34) ** 2))
    em = _rgb(glow_rgb) * _glow_blur(glow_mask, 2.4)[..., None] * 1.05
    col = np.clip(col + em * 0.78, 0, 1)
    h = 0.72 - in_slot * 0.48 + frame * 0.16 + n * 0.04
    return {
        "albedo": col,
        "metallic": np.full((sz, sz), 0.58, dtype=np.float32) * (1.0 - in_slot * 0.6),
        "roughness": np.clip(0.30 + in_slot * 0.32, 0.12, 0.85),
        "normal": height_to_normal(h, 3.6),
        "emissive": np.clip(em, 0, 1),
    }


def _make_tile_ammo_belt(sz: int, seed: int = 301) -> Dict[str, np.ndarray]:
    """Heavy dark-linked brass siege mortar shells."""
    u = np.linspace(0, 1, sz, endpoint=False, dtype=np.float32)
    v = np.linspace(0, 1, sz, endpoint=False, dtype=np.float32)
    uu, vv = np.meshgrid(u, v)
    n = fbm_tile(sz, 8, 2, seed)
    shell = 0.5 + 0.5 * np.sin(uu * math.tau * 8.0)
    shell_m = np.clip((shell - 0.12) * 1.5, 0.0, 1.0)
    link_band = ((vv > 0.34) & (vv < 0.66)).astype(np.float32)
    tip_band = (vv < 0.24).astype(np.float32)
    brass = _lerp_rgb((0.36, 0.26, 0.10), (0.86, 0.66, 0.30), shell_m * (0.82 + 0.18 * n))
    steel = _lerp_rgb((0.08, 0.08, 0.10), (0.28, 0.26, 0.28), shell_m)
    copper = _lerp_rgb((0.46, 0.16, 0.12), (0.86, 0.28, 0.18), shell_m)
    col = brass * (1.0 - link_band[..., None] * 0.85) + steel * (link_band[..., None] * 0.85)
    col = col * (1.0 - tip_band[..., None] * 0.72) + copper * (tip_band[..., None] * 0.72)
    em = _rgb((0.95, 0.22, 0.12)) * (tip_band * shell_m * 0.25)[..., None]
    h = 0.20 + shell_m * 0.62 + link_band * 0.10
    return {
        "albedo": np.clip(col, 0, 1),
        "metallic": np.full((sz, sz), 0.86, dtype=np.float32),
        "roughness": np.clip(0.32 - shell_m * 0.10 + link_band * 0.14, 0.14, 0.65),
        "normal": height_to_normal(h, 3.8),
        "emissive": np.clip(em, 0, 1),
    }


def _make_tile_templar_tabard(sz: int) -> Dict[str, np.ndarray]:
    """Deep violet-obsidian velvet tabard with antique gold trim & glowing violet-crimson runes."""
    weave = _make_tile_weave(sz, (0.20, 0.11, 0.26), (0.09, 0.05, 0.13), 0.06, 0.82, 26, seed=409)
    gold_img = Image.new("L", (sz, sz), 0)
    gd = ImageDraw.Draw(gold_img)
    gd.rectangle([12, 0, 28, sz], fill=255)
    gd.rectangle([sz - 28, 0, sz - 12, sz], fill=255)
    gd.rectangle([38, 0, 44, sz], fill=175)
    gd.rectangle([sz - 44, 0, sz - 38, sz], fill=175)
    gd.rectangle([12, sz - 34, sz - 12, sz - 22], fill=255)

    rune_img = Image.new("L", (sz, sz), 0)
    rd = ImageDraw.Draw(rune_img)
    cx = sz // 2
    for idx, cy in enumerate(range(38, sz - 48, 52)):
        rd.polygon([(cx, cy - 19), (cx + 18, cy), (cx, cy + 19), (cx - 18, cy)], outline=255, width=3)
        if idx % 2 == 0:
            rd.line([(cx, cy - 23), (cx, cy + 23)], fill=255, width=3)
            rd.line([(cx - 26, cy), (cx - 10, cy)], fill=230, width=2)
            rd.line([(cx + 10, cy), (cx + 26, cy)], fill=230, width=2)
        else:
            rd.ellipse([cx - 7, cy - 7, cx + 7, cy + 7], fill=255)
            rd.line([(cx - 24, cy - 14), (cx - 12, cy + 14)], fill=220, width=2)
            rd.line([(cx + 24, cy - 14), (cx + 12, cy + 14)], fill=220, width=2)

    gold_mask = np.asarray(gold_img, dtype=np.float32) / 255.0
    rune_mask = np.asarray(rune_img, dtype=np.float32) / 255.0
    rune_glow = _glow_blur(rune_mask, 3.8)
    em = _rgb((0.76, 0.18, 0.96)) * rune_glow[..., None] * 0.78 + _rgb((1.0, 0.56, 0.92)) * rune_mask[..., None] * 0.95
    albedo = weave["albedo"] * (1.0 - gold_mask[..., None]) + _rgb((0.80, 0.63, 0.30)) * gold_mask[..., None]
    albedo = albedo * (1.0 - rune_mask[..., None] * 0.35) + em * 0.85
    return {
        "albedo": np.clip(albedo, 0, 1),
        "metallic": np.clip(weave["metallic"] + gold_mask * 0.84, 0, 0.95),
        "roughness": np.clip(weave["roughness"] * (1.0 - gold_mask * 0.58) - rune_mask * 0.35, 0.14, 0.94),
        "normal": height_to_normal(0.45 + gold_mask * 0.25 + rune_mask * 0.22, 2.5),
        "emissive": np.clip(em, 0, 1),
    }


def _make_tile_rune_shield(sz: int) -> Dict[str, np.ndarray]:
    """Faceted crystalline dark obsidian kite-shield face with concentric glowing violet-magenta runes."""
    u = np.linspace(-1, 1, sz, dtype=np.float32)
    v = np.linspace(-1, 1, sz, dtype=np.float32)
    uu, vv = np.meshgrid(u, v)
    diamond = np.abs(uu) * 1.15 + np.abs(vv) * 0.90
    r = np.sqrt(uu * uu + vv * vv)
    ring1 = np.exp(-((diamond - 0.82) / 0.055) ** 2)
    ring2 = np.exp(-((r - 0.52) / 0.042) ** 2)
    core = np.exp(-(diamond / 0.24) ** 2.0)
    cross = np.exp(-(np.abs(uu) / 0.032) ** 2) * (r > 0.20) * (r < 0.84)
    cross += np.exp(-(np.abs(vv) / 0.032) ** 2) * (r > 0.20) * (r < 0.84)
    glow = np.clip(ring1 * 0.9 + ring2 * 0.95 + core * 1.1 + cross * 0.55, 0.0, 1.0)
    col = _rgb((0.12, 0.05, 0.20)) + _rgb((0.72, 0.18, 0.98)) * glow[..., None] * 0.95
    col += _rgb((1.0, 0.72, 1.0)) * (core ** 2.0 * 0.75 + (ring2 ** 2.0) * 0.45)[..., None]
    em = _rgb((0.68, 0.16, 0.98)) * glow[..., None] * 0.95 + _rgb((1.0, 0.62, 0.98)) * (core * 0.85)[..., None]
    h = 0.5 + glow * 0.28 - diamond * 0.15
    return {
        "albedo": np.clip(col, 0, 1),
        "metallic": np.clip(0.32 - glow * 0.18, 0.08, 0.55),
        "roughness": np.full((sz, sz), 0.10, dtype=np.float32),
        "normal": height_to_normal(h, 2.8),
        "emissive": np.clip(em, 0, 1),
    }


def _make_tile_radar_hex(sz: int, glow_rgb: Sequence[float]) -> Dict[str, np.ndarray]:
    u = np.linspace(0, 1, sz, endpoint=False, dtype=np.float32)
    v = np.linspace(0, 1, sz, endpoint=False, dtype=np.float32)
    uu, vv = np.meshgrid(u, v)
    hexp = 0.5 + 0.5 * np.sin(uu * math.tau * 18.0) * np.sin(vv * math.tau * 18.0)
    diag = np.exp(-(((vv - 0.5) / 0.14) ** 2))
    col = _lerp_rgb((0.08, 0.07, 0.10), (0.28, 0.24, 0.28), hexp * 0.6)
    em = _rgb(glow_rgb) * (diag * (0.45 + 0.55 * hexp))[..., None] * 0.75
    col = np.clip(col + em * 0.8, 0, 1)
    return {
        "albedo": col,
        "metallic": np.full((sz, sz), 0.72, dtype=np.float32),
        "roughness": np.clip(0.28 - hexp * 0.08, 0.12, 0.55),
        "normal": height_to_normal(0.5 + hexp * 0.25, 2.4),
        "emissive": np.clip(em, 0, 1),
    }


def _make_tile_canopy_glass(sz: int, tint_rgb: Sequence[float], hot_rgb: Sequence[float]) -> Dict[str, np.ndarray]:
    """Stealth gothic fighter canopy: deep crimson-magenta faceted glass with dark bronze mullion bars."""
    u = np.linspace(0, 1, sz, endpoint=False, dtype=np.float32)
    v = np.linspace(0, 1, sz, endpoint=False, dtype=np.float32)
    uu, vv = np.meshgrid(u, v)
    sheen = np.exp(-((uu - 0.35 + (vv - 0.5) * 0.35) / 0.20) ** 2) * 0.65
    mullion_v = ((np.abs(vv - 0.33) < 0.025) | (np.abs(vv - 0.67) < 0.025) | (vv < 0.04) | (vv > 0.96)).astype(np.float32)
    mullion_u = ((np.abs(uu - 0.50) < 0.022) | (uu < 0.04) | (uu > 0.96)).astype(np.float32)
    mull = np.clip(mullion_v + mullion_u, 0.0, 1.0)
    glass = _lerp_rgb((0.12, 0.02, 0.10), tint_rgb, 0.55 + sheen * 0.45)
    glass = glass + _rgb(hot_rgb) * (sheen ** 2.0 * 0.38)[..., None]
    bronze = _rgb((0.66, 0.50, 0.24))
    col = glass * (1.0 - mull[..., None]) + bronze * mull[..., None]
    em = _rgb(tint_rgb) * ((1.0 - mull) * (0.42 + 0.48 * sheen))[..., None]
    return {
        "albedo": np.clip(col, 0, 1),
        "metallic": np.clip(0.32 + mull * 0.60, 0, 0.95),
        "roughness": np.clip(0.06 + mull * 0.24, 0.04, 0.45),
        "normal": height_to_normal(0.45 + mull * 0.35, 3.0),
        "emissive": np.clip(em, 0, 1),
    }


def _make_tile_reactor_bays(sz: int, glow_rgb: Sequence[float], hot_rgb: Sequence[float]) -> Dict[str, np.ndarray]:
    """Arched dark obsidian gothic reactor bay windows framing glowing plasma coils."""
    u = np.linspace(0, 1, sz, endpoint=False, dtype=np.float32)
    v = np.linspace(0, 1, sz, endpoint=False, dtype=np.float32)
    uu, vv = np.meshgrid(u, v)
    coil = 0.5 + 0.5 * np.sin(uu * math.tau * 5.0)
    window = ((uu > 0.10) & (uu < 0.90) & (vv > 0.18) & (vv < 0.82)).astype(np.float32)
    rib = ((np.abs(((uu * 3.0) % 1.0) - 0.5) < 0.13) & (window > 0)).astype(np.float32)
    core = window * (1.0 - rib) * (0.28 + 0.72 * coil)
    col = _lerp_rgb((0.08, 0.07, 0.10), glow_rgb, core * 0.92) + _rgb(hot_rgb) * (core ** 3.2 * 0.32)[..., None]
    col += _rgb((0.58, 0.44, 0.22)) * (rib * 0.35)[..., None]
    em = _rgb(glow_rgb) * (core * 0.82)[..., None] + _rgb(hot_rgb) * (core ** 3.2 * 0.28)[..., None]
    return {
        "albedo": np.clip(col, 0, 1),
        "metallic": np.clip(0.86 - core * 0.72, 0.12, 0.94),
        "roughness": np.clip(0.36 - core * 0.24, 0.10, 0.55),
        "normal": height_to_normal(0.55 - core * 0.32 + rib * 0.32, 3.8),
        "emissive": np.clip(em, 0, 1),
    }


def _make_tile_hull_ports(sz: int, glow_rgb: Sequence[float], seed: int = 511) -> Dict[str, np.ndarray]:
    """Heavy dark gothic armor plate punctuated by tiny glowing slit viewports."""
    arm = _make_tile_armor(sz, (0.14, 0.13, 0.17), (0.06, 0.05, 0.08), (0.38, 0.34, 0.42),
                           0.86, 0.32, seed, cols=4, rows=4, scratches=0.06, rivets=True)
    img = Image.new("L", (sz, sz), 0)
    d = ImageDraw.Draw(img)
    rng = random.Random(seed + 7)
    for row in range(6):
        y = 18 + row * 40
        for col in range(8):
            if rng.random() < 0.42:
                x = 12 + col * 30 + rng.randint(-4, 4)
                d.rectangle([x, y, x + rng.randint(6, 14), y + 4], fill=255)
    ports = np.asarray(img, dtype=np.float32) / 255.0
    halo = _glow_blur(ports, 1.8)
    em = _rgb(glow_rgb) * (ports * 1.15 + halo * 0.40)[..., None]
    arm["albedo"] = np.clip(arm["albedo"] + em * 0.85, 0, 1)
    arm["emissive"] = np.clip(em, 0, 1)
    return arm


def _make_tile_siphon_liquid(sz: int) -> Dict[str, np.ndarray]:
    """Glowing glass-ribbed violet-to-emerald swirling siphon containment plasma."""
    u = np.linspace(0, 1, sz, endpoint=False, dtype=np.float32)
    v = np.linspace(0, 1, sz, endpoint=False, dtype=np.float32)
    uu, vv = np.meshgrid(u, v)
    n = fbm_tile(sz, 4, 4, 623)
    swirl = 0.5 + 0.5 * np.sin((vv * 5.0 + uu * 2.0 + n * 1.5) * math.tau)
    blend = np.clip(vv + (n - 0.5) * 0.42 + (swirl - 0.5) * 0.30, 0.0, 1.0)
    violet = (0.76, 0.16, 0.98)
    emerald = (0.10, 0.96, 0.62)
    col = _lerp_rgb(violet, emerald, blend)
    vein = np.exp(-((np.sin((vv * 9.0 + uu * 3.0 + n * 2.2) * math.pi)) / 0.22) ** 2)
    col = col + _rgb((0.88, 1.0, 0.96)) * (vein * 0.38)[..., None]
    # Glass axial specular band + dark ribbed rings
    hoop = ((np.abs(((vv * 4.0) % 1.0) - 0.5) > 0.43)).astype(np.float32)
    col = col * (1.0 - hoop[..., None] * 0.72) + _rgb((0.28, 0.24, 0.18)) * (hoop[..., None] * 0.55)
    em = col * (1.0 - hoop[..., None] * 0.92) * 1.05
    return {
        "albedo": np.clip(col, 0, 1),
        "metallic": np.clip(0.18 + hoop * 0.72, 0, 0.92),
        "roughness": np.clip(0.08 + hoop * 0.24, 0.06, 0.40),
        "normal": height_to_normal(0.45 + hoop * 0.38 + swirl * 0.08, 3.2),
        "emissive": np.clip(em, 0, 1),
    }


def _make_tile_cathedral_windows(sz: int) -> Dict[str, np.ndarray]:
    """Gothic obsidian cathedral fin wall with tall glowing violet-magenta stained lancet windows."""
    arm = _make_tile_armor(sz, (0.13, 0.12, 0.16), (0.05, 0.04, 0.08), (0.52, 0.42, 0.26),
                           0.86, 0.30, 719, cols=2, rows=1, scratches=0.05, rivets=False)
    win = Image.new("L", (sz, sz), 0)
    wd = ImageDraw.Draw(win)
    trim = Image.new("L", (sz, sz), 0)
    td = ImageDraw.Draw(trim)
    for cx in (sz // 4, sz // 2, (3 * sz) // 4):
        pts = [(cx - 18, sz - 36), (cx - 18, 84), (cx, 44), (cx + 18, 84), (cx + 18, sz - 36)]
        td.polygon(pts, outline=255, width=6)
        wpts = [(cx - 12, sz - 42), (cx - 12, 88), (cx, 54), (cx + 12, 88), (cx + 12, sz - 42)]
        wd.polygon(wpts, fill=255)
    wmask = np.asarray(win, dtype=np.float32) / 255.0
    tmask = np.asarray(trim, dtype=np.float32) / 255.0
    v = np.linspace(0, 1, sz, dtype=np.float32)[:, None]
    wcol = _lerp_rgb((0.92, 0.24, 0.96), (0.14, 0.92, 0.68), v)
    em = wcol * (_glow_blur(wmask, 2.0) * 0.5 + wmask * 0.85)[..., None]
    col = arm["albedo"] * (1.0 - tmask[..., None]) + _rgb((0.76, 0.60, 0.28)) * tmask[..., None]
    col = col * (1.0 - wmask[..., None]) + wcol * wmask[..., None]
    return {
        "albedo": np.clip(col, 0, 1),
        "metallic": np.clip(arm["metallic"] * (1.0 - wmask * 0.85) + tmask * 0.10, 0, 0.95),
        "roughness": np.clip(arm["roughness"] * (1.0 - wmask * 0.72), 0.10, 0.55),
        "normal": height_to_normal(0.5 + tmask * 0.30 - wmask * 0.35, 3.2),
        "emissive": np.clip(em, 0, 1),
    }


def build_unit_atlas(unit_id: str, out_dir: pathlib.Path) -> Dict[str, pathlib.Path]:
    out_dir.mkdir(parents=True, exist_ok=True)
    sz = TILE_PX

    obs_main = (0.15, 0.15, 0.19)
    obs_dark = (0.05, 0.05, 0.08)
    obs_hi   = (0.42, 0.39, 0.48)
    bronze   = (0.68, 0.53, 0.26)
    bronze_d = (0.30, 0.22, 0.10)
    bronze_h = (0.94, 0.77, 0.40)

    crimson  = (0.98, 0.16, 0.20)
    magenta  = (0.86, 0.22, 0.95)
    violet   = (0.48, 0.10, 0.88)
    emerald  = (0.12, 0.96, 0.62)

    tiles: Dict[str, Dict[str, np.ndarray]] = {}

    # Common base Archon obsidian/bronze metallic foundation
    tiles["ARMOR_MAIN"]      = _make_tile_armor(sz, obs_main, obs_dark, obs_hi, 0.84, 0.32, 201, 2, 2, 0.08, 3.0, True)
    tiles["ARMOR_SECONDARY"] = _make_tile_armor(sz, (0.24, 0.23, 0.28), (0.09, 0.08, 0.12), (0.50, 0.46, 0.56), 0.82, 0.36, 202, 2, 2, 0.09, 2.8, True)
    tiles["TRIM_METAL"]      = _make_tile_armor(sz, bronze, bronze_d, bronze_h, 0.92, 0.25, 203, 2, 1, 0.05, 2.2, False)
    tiles["GUNMETAL"]        = _make_tile_armor(sz, (0.26, 0.25, 0.30), (0.10, 0.10, 0.13), (0.56, 0.54, 0.62), 0.88, 0.32, 204, 2, 2, 0.10, 2.8, True)
    tiles["SILVER_EDGE"]     = _make_tile_armor(sz, (0.64, 0.62, 0.68), (0.32, 0.30, 0.36), (0.90, 0.88, 0.94), 0.94, 0.20, 205, 1, 1, 0.06, 1.4, False)
    tiles["UNDERSUIT"]       = _make_tile_weave(sz, (0.14, 0.13, 0.17), (0.06, 0.05, 0.08), 0.24, 0.62, 22, 206, hex_like=True)
    tiles["CLOTH"]           = _make_tile_weave(sz, (0.21, 0.11, 0.24), (0.08, 0.04, 0.11), 0.06, 0.84, 26, 207, hex_like=False)
    tiles["LEATHER"]         = _make_tile_leather(sz, (0.24, 0.16, 0.12), (0.10, 0.06, 0.05), 208)
    tiles["DARK_VISOR"]      = _make_tile_armor(sz, (0.06, 0.04, 0.09), (0.02, 0.01, 0.03), (0.28, 0.16, 0.36), 0.62, 0.08, 209, 1, 1, 0.0, 0.5, False)
    tiles["DARK_RECESS"]     = _make_tile_armor(sz, (0.05, 0.04, 0.06), (0.02, 0.02, 0.03), (0.12, 0.10, 0.15), 0.25, 0.72, 210, 1, 1, 0.0, 0.8, False)

    if unit_id == "arc_inf_bombardier":
        tiles["GLOW_MAIN"]  = _make_tile_glow(sz, (0.98, 0.16, 0.08), (0.48, 0.03, 0.04), (1.0, 0.56, 0.24), 18.0, 211)
        tiles["GLOW_ALT"]   = _make_tile_glow(sz, (0.76, 0.10, 0.88), (0.28, 0.02, 0.44), (0.94, 0.42, 1.0), 16.0, 212)
        tiles["ARMOR_VEIN"] = _make_tile_vein_armor(sz, obs_main, obs_dark, crimson, (1.0, 0.40, 0.22), 0.82, 0.32, 213, count=9)
        tiles["BLADE"]      = _make_tile_blade(sz, (0.12, 0.10, 0.14), (0.46, 0.05, 0.08), crimson, (1.0, 0.46, 0.24), 0.88, 214, 0.50)
        tiles["SPECIAL_A"]  = _make_tile_ammo_belt(sz, 215)
        tiles["SPECIAL_B"]  = _make_tile_vents(sz, (0.24, 0.22, 0.26), (0.04, 0.02, 0.03), (0.98, 0.16, 0.08), 8, 216, full_glow=True)

    elif unit_id == "arc_inf_templar":
        tiles["ARMOR_MAIN"] = _make_tile_armor(sz, (0.13, 0.12, 0.18), (0.04, 0.04, 0.07), (0.44, 0.38, 0.54), 0.86, 0.28, 220, 2, 2, 0.06, 3.0, False)
        tiles["GLOW_MAIN"]  = _make_tile_glow(sz, (0.72, 0.12, 0.96), (0.26, 0.02, 0.48), (0.96, 0.48, 1.0), 20.0, 221)
        tiles["GLOW_ALT"]   = _make_tile_glow(sz, (0.92, 0.08, 0.28), (0.40, 0.02, 0.12), (1.0, 0.42, 0.56), 18.0, 222)
        tiles["ARMOR_VEIN"] = _make_tile_vein_armor(sz, (0.13, 0.11, 0.18), (0.04, 0.03, 0.07), (0.78, 0.14, 0.92), (0.98, 0.44, 1.0), 0.86, 0.28, 223, count=8)
        tiles["BLADE"]      = _make_tile_blade(sz, (0.10, 0.07, 0.14), (0.36, 0.04, 0.28), (0.96, 0.12, 0.40), (1.0, 0.44, 0.72), 0.88, 224, 0.56)
        tiles["SPECIAL_A"]  = _make_tile_templar_tabard(sz)
        tiles["SPECIAL_B"]  = _make_tile_rune_shield(sz)

    elif unit_id == "archon_aa_orbital_flak":
        tiles["ARMOR_MAIN"] = _make_tile_armor(sz, (0.15, 0.14, 0.18), (0.05, 0.05, 0.08), (0.42, 0.38, 0.44), 0.85, 0.34, 230, 2, 2, 0.10, 3.2, True)
        tiles["GLOW_MAIN"]  = _make_tile_glow(sz, (0.96, 0.08, 0.12), (0.42, 0.02, 0.05), (1.0, 0.40, 0.28), 24.0, 231)
        tiles["GLOW_ALT"]   = _make_tile_glow(sz, (0.68, 0.10, 0.96), (0.24, 0.02, 0.46), (0.94, 0.46, 1.0), 20.0, 232)
        tiles["ARMOR_VEIN"] = _make_tile_vein_armor(sz, obs_main, obs_dark, (0.92, 0.10, 0.18), (1.0, 0.36, 0.30), 0.84, 0.34, 233, count=9)
        tiles["BLADE"]      = _make_tile_blade(sz, (0.12, 0.10, 0.14), (0.46, 0.04, 0.10), (0.96, 0.10, 0.18), (1.0, 0.42, 0.34), 0.88, 234, 0.48)
        tiles["SPECIAL_A"]  = _make_tile_vents(sz, (0.34, 0.32, 0.36), (0.04, 0.02, 0.04), (0.98, 0.14, 0.20), 9, 235, full_glow=True)
        tiles["SPECIAL_B"]  = _make_tile_radar_hex(sz, (0.96, 0.14, 0.34))

    elif unit_id == "archon_cosmic_wraith_fighter":
        tiles["ARMOR_MAIN"] = _make_tile_armor(sz, (0.13, 0.13, 0.18), (0.04, 0.04, 0.07), (0.44, 0.42, 0.56), 0.88, 0.25, 240, 2, 2, 0.06, 2.8, False)
        tiles["GLOW_MAIN"]  = _make_tile_glow(sz, (0.80, 0.12, 0.84), (0.28, 0.02, 0.46), (0.98, 0.46, 0.98), 24.0, 241)
        tiles["GLOW_ALT"]   = _make_tile_glow(sz, (0.96, 0.10, 0.24), (0.44, 0.02, 0.12), (1.0, 0.44, 0.54), 18.0, 242)
        tiles["ARMOR_VEIN"] = _make_tile_vein_armor(sz, (0.13, 0.12, 0.18), obs_dark, (0.76, 0.14, 0.90), (0.98, 0.46, 0.98), 0.86, 0.26, 243, count=8)
        tiles["BLADE"]      = _make_tile_blade(sz, (0.10, 0.09, 0.14), (0.36, 0.06, 0.42), (0.84, 0.14, 0.86), (1.0, 0.52, 0.98), 0.90, 244, 0.58)
        tiles["SPECIAL_A"]  = _make_tile_canopy_glass(sz, (0.76, 0.10, 0.52), (0.98, 0.44, 0.78))
        tiles["SPECIAL_B"]  = _make_tile_vents(sz, (0.20, 0.18, 0.24), (0.04, 0.02, 0.06), (0.88, 0.14, 0.82), 9, 246, full_glow=True)

    elif unit_id == "archon_cosmic_harpoon_corvette":
        tiles["ARMOR_MAIN"] = _make_tile_armor(sz, (0.14, 0.13, 0.17), (0.05, 0.04, 0.07), (0.42, 0.38, 0.48), 0.86, 0.30, 250, 3, 3, 0.08, 3.2, True)
        tiles["GLOW_MAIN"]  = _make_tile_glow(sz, (0.88, 0.10, 0.42), (0.34, 0.02, 0.24), (1.0, 0.42, 0.68), 22.0, 251)
        tiles["GLOW_ALT"]   = _make_tile_glow(sz, (0.76, 0.08, 0.88), (0.28, 0.02, 0.42), (0.96, 0.44, 1.0), 18.0, 252)
        tiles["ARMOR_VEIN"] = _make_tile_vein_armor(sz, (0.13, 0.12, 0.17), obs_dark, (0.84, 0.12, 0.48), (1.0, 0.42, 0.70), 0.86, 0.30, 253, count=8)
        tiles["BLADE"]      = _make_tile_blade(sz, (0.12, 0.10, 0.14), (0.38, 0.05, 0.16), (0.94, 0.12, 0.30), (1.0, 0.46, 0.56), 0.90, 254, 0.58)
        tiles["SPECIAL_A"]  = _make_tile_reactor_bays(sz, (0.84, 0.10, 0.54), (1.0, 0.44, 0.78))
        tiles["SPECIAL_B"]  = _make_tile_hull_ports(sz, (0.92, 0.14, 0.46), 256)

    else:  # archon_air_siphon_frigate
        tiles["ARMOR_MAIN"] = _make_tile_armor(sz, (0.14, 0.13, 0.18), (0.05, 0.04, 0.08), (0.44, 0.38, 0.50), 0.85, 0.29, 260, 2, 2, 0.07, 3.0, True)
        tiles["GLOW_MAIN"]  = _make_tile_glow(sz, (0.06, 0.90, 0.54), (0.02, 0.36, 0.24), (0.56, 1.0, 0.82), 20.0, 261)
        tiles["GLOW_ALT"]   = _make_tile_glow(sz, (0.74, 0.12, 0.92), (0.28, 0.02, 0.46), (0.96, 0.48, 1.0), 20.0, 262)
        tiles["ARMOR_VEIN"] = _make_tile_vein_armor(sz, (0.13, 0.12, 0.18), obs_dark, (0.66, 0.14, 0.88), (0.34, 0.96, 0.70), 0.84, 0.30, 263, count=8)
        tiles["BLADE"]      = _make_tile_blade(sz, (0.11, 0.10, 0.15), (0.32, 0.10, 0.48), emerald, (0.62, 1.0, 0.84), 0.88, 264, 0.52)
        tiles["SPECIAL_A"]  = _make_tile_siphon_liquid(sz)
        tiles["SPECIAL_B"]  = _make_tile_cathedral_windows(sz)

    albedo = np.zeros((ATLAS_RES, ATLAS_RES, 3), dtype=np.float32)
    metallic = np.zeros((ATLAS_RES, ATLAS_RES), dtype=np.float32)
    roughness = np.ones((ATLAS_RES, ATLAS_RES), dtype=np.float32) * 0.5
    normal = np.zeros((ATLAS_RES, ATLAS_RES, 3), dtype=np.float32)
    normal[..., 0] = 0.5
    normal[..., 1] = 0.5
    normal[..., 2] = 1.0
    emissive = np.zeros((ATLAS_RES, ATLAS_RES, 3), dtype=np.float32)

    for zname, (col, row) in ZONES.items():
        t = tiles[zname]
        x0, x1 = col * sz, (col + 1) * sz
        y0, y1 = row * sz, (row + 1) * sz
        albedo[y0:y1, x0:x1] = t["albedo"]
        metallic[y0:y1, x0:x1] = t["metallic"]
        roughness[y0:y1, x0:x1] = t["roughness"]
        normal[y0:y1, x0:x1] = t["normal"]
        emissive[y0:y1, x0:x1] = t["emissive"]

    def _save_rgb(name: str, arr: np.ndarray) -> pathlib.Path:
        p = out_dir / f"{unit_id}_{name}.png"
        u8 = np.clip(arr * 255.0 + 0.5, 0, 255).astype(np.uint8)
        Image.fromarray(u8, mode="RGB").save(p, format="PNG", optimize=True, compress_level=9)
        return p

    def _save_gray(name: str, arr: np.ndarray) -> pathlib.Path:
        return _save_rgb(name, np.repeat(arr[..., None], 3, axis=-1))

    return {
        "albedo": _save_rgb("albedo", albedo),
        "metallic": _save_gray("metallic", metallic),
        "roughness": _save_gray("roughness", roughness),
        "normal": _save_rgb("normal", normal),
        "emissive": _save_rgb("emissive", emissive),
    }


# ---------------------------------------------------------------------------
# UV & BMesh Hard-Surface / Gothic Geometry Helpers
# ---------------------------------------------------------------------------

def tile_uv(zone: str, u: float, v: float, clamp: bool = True) -> Tuple[float, float]:
    if clamp:
        u = max(0.0, min(1.0, u))
        v = max(0.0, min(1.0, v))
    else:
        u = u % 1.0
        v = v % 1.0
    col, row_pil = ZONES[zone]
    row_uv = (TILE_GRID - 1) - row_pil
    u0 = col * TILE_UV + TILE_PAD
    u1 = (col + 1) * TILE_UV - TILE_PAD
    v0 = row_uv * TILE_UV + TILE_PAD
    v1 = (row_uv + 1) * TILE_UV - TILE_PAD
    return (u0 + u * (u1 - u0), v0 + v * (v1 - v0))


def _ensure_uv(bm: bmesh.types.BMesh):
    layer = bm.loops.layers.uv.get("UVMap")
    if layer is None:
        layer = bm.loops.layers.uv.new("UVMap")
    return layer


def _assign_box_uv(bm: bmesh.types.BMesh, faces: Sequence[bmesh.types.BMFace], zone: str, scale: float = 2.0, smooth: bool = True):
    uv_layer = _ensure_uv(bm)
    for f in faces:
        f.smooth = smooth
        n = f.normal
        ax, ay, az = abs(n.x), abs(n.y), abs(n.z)
        for loop in f.loops:
            co = loop.vert.co
            if az >= ax and az >= ay:
                lu, lv = co.x * scale + 0.5, co.y * scale + 0.5
            elif ax >= ay:
                lu, lv = co.y * scale + 0.5, co.z * scale + 0.5
            else:
                lu, lv = co.x * scale + 0.5, co.z * scale + 0.5
            lu = abs(((lu % 2.0) - 1.0))
            lv = abs(((lv % 2.0) - 1.0))
            loop[uv_layer].uv = tile_uv(zone, lu, lv, clamp=True)


def _parallel_transport_frames(pts: Sequence[Vector]) -> List[Tuple[Vector, Vector, Vector]]:
    n = len(pts)
    tangents: List[Vector] = []
    for i in range(n):
        if i == 0:
            t = pts[1] - pts[0]
        elif i == n - 1:
            t = pts[-1] - pts[-2]
        else:
            t = pts[i + 1] - pts[i - 1]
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
    uv_layer = _ensure_uv(bm)
    nr = len(rings)
    ns = len(rings[0])
    verts = [[bm.verts.new(p) for p in ring] for ring in rings]
    faces: List[bmesh.types.BMFace] = []
    col_count = ns if close_u else (ns - 1)
    for r in range(nr - 1):
        v0 = r / max(nr - 1, 1)
        v1 = (r + 1) / max(nr - 1, 1)
        if uv_flip_v:
            v0, v1 = 1.0 - v0, 1.0 - v1
        for s in range(col_count):
            sn = (s + 1) % ns
            u0 = s / max(col_count, 1)
            u1 = (s + 1) / max(col_count, 1)
            try:
                f = bm.faces.new((verts[r][s], verts[r][sn], verts[r + 1][sn], verts[r + 1][s]))
                f.smooth = smooth
                for lp, uv in zip(f.loops, [tile_uv(zone, u0, v0), tile_uv(zone, u1, v0), tile_uv(zone, u1, v1), tile_uv(zone, u0, v1)]):
                    lp[uv_layer].uv = uv
                faces.append(f)
            except ValueError:
                pass
    if close_u and cap_bottom and ns >= 3:
        c = sum(rings[0], Vector((0, 0, 0))) / ns
        cv = bm.verts.new(c)
        for s in range(ns):
            sn = (s + 1) % ns
            try:
                f = bm.faces.new((verts[0][sn], verts[0][s], cv))
                f.smooth = smooth
                for lp in f.loops:
                    lp[uv_layer].uv = tile_uv(zone, 0.5, 0.05)
                faces.append(f)
            except ValueError:
                pass
    if close_u and cap_top and ns >= 3:
        c = sum(rings[-1], Vector((0, 0, 0))) / ns
        cv = bm.verts.new(c)
        for s in range(ns):
            sn = (s + 1) % ns
            try:
                f = bm.faces.new((verts[-1][s], verts[-1][sn], cv))
                f.smooth = smooth
                for lp in f.loops:
                    lp[uv_layer].uv = tile_uv(zone, 0.5, 0.95)
                faces.append(f)
            except ValueError:
                pass
    return faces


def make_ellipse_ring(center: Vector, rx: float, ry: float, sides: int, rot_euler=(0.0, 0.0, 0.0),
                      front_pinch: float = 0.0, sq_power: float = 1.0) -> List[Vector]:
    rot = Euler(rot_euler, "XYZ").to_matrix()
    pts: List[Vector] = []
    for i in range(sides):
        ang = (i / sides) * math.tau
        ca, sa = math.cos(ang), math.sin(ang)
        if sq_power != 1.0:
            ca = math.copysign(abs(ca) ** sq_power, ca)
            sa = math.copysign(abs(sa) ** sq_power, sa)
        x, y = ca * rx, sa * ry
        if front_pinch != 0.0 and sa < 0.0:
            x *= (1.0 - front_pinch * (-sa) * 0.28)
            y -= front_pinch * ((-sa) ** 1.6) * ry * 0.22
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
) -> List[bmesh.types.BMFace]:
    frames = _parallel_transport_frames(pts)
    radii_seq = [float(radii)] * len(pts) if isinstance(radii, (int, float)) else list(radii)
    rings: List[List[Vector]] = []
    for i, (p, (_t, n, b)) in enumerate(zip(pts, frames)):
        r = radii_seq[min(i, len(radii_seq) - 1)]
        rx, ry = (r, r) if isinstance(r, (int, float)) else r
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
    return add_loft(bm, rings, zone, True, cap_bottom, cap_top, smooth=smooth)


def add_cylinder(bm: bmesh.types.BMesh, p0: Vector, p1: Vector, r0: float, r1: float,
                 sides: int, zone: str, cap_bottom: bool = True, cap_top: bool = True,
                 sq_power: float = 1.0, smooth: bool = True) -> List[bmesh.types.BMFace]:
    return add_tube(bm, [p0, p1], [r0, r1], sides, zone, cap_bottom, cap_top, sq_power=sq_power, smooth=smooth)


def add_beveled_box(
    bm: bmesh.types.BMesh,
    center: Vector,
    size: Tuple[float, float, float],
    zone: str,
    rot_euler: Tuple[float, float, float] = (0.0, 0.0, 0.0),
    bevel: float = 0.012,
    segs: int = 2,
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
        b_amt = min(bevel, min(sx, sy, sz) * 0.42)
        bmesh.ops.bevel(temp, geom=list(temp.edges), offset=b_amt, segments=segs,
                        affect='EDGES', clamp_overlap=True, profile=0.55)
    xf = Matrix.Translation(center) @ Euler(rot_euler, "XYZ").to_matrix().to_4x4()
    bmesh.ops.transform(temp, matrix=xf, verts=list(temp.verts))
    _ensure_uv(bm)
    vmap = {v: bm.verts.new(v.co) for v in temp.verts}
    new_faces = []
    for f in temp.faces:
        nf = bm.faces.new([vmap[v] for v in f.verts])
        nf.smooth = smooth
        new_faces.append(nf)
    bm.normal_update()
    _assign_box_uv(bm, new_faces, zone, scale=uv_scale, smooth=smooth)
    temp.free()
    return new_faces


def add_prism_extrude(
    bm: bmesh.types.BMesh,
    profile_2d: Sequence[Tuple[float, float]],
    thickness: float,
    center: Vector,
    zone: str,
    rot_euler: Tuple[float, float, float] = (0.0, 0.0, 0.0),
    bevel: float = 0.008,
    segs: int = 1,
    taper_z: float = 1.0,
    uv_scale: float = 1.8,
    planar_uv: bool = False,
    smooth: bool = False,
) -> List[bmesh.types.BMFace]:
    """Extrudes a 2D polygon in local XY symmetrically along local Z with optional bevel & taper."""
    temp = bmesh.new()
    bot_v = [temp.verts.new(Vector((x, y, -thickness * 0.5))) for (x, y) in profile_2d]
    top_v = [temp.verts.new(Vector((x * taper_z, y * taper_z, thickness * 0.5))) for (x, y) in profile_2d]
    n = len(profile_2d)
    try:
        temp.faces.new(list(reversed(bot_v)))
        temp.faces.new(top_v)
    except ValueError:
        pass
    for i in range(n):
        j = (i + 1) % n
        try:
            temp.faces.new((bot_v[i], bot_v[j], top_v[j], top_v[i]))
        except ValueError:
            pass
    bmesh.ops.recalc_face_normals(temp, faces=list(temp.faces))
    if bevel > 0.0 and len(temp.edges) > 0:
        b_amt = min(bevel, thickness * 0.36)
        bmesh.ops.bevel(temp, geom=list(temp.edges), offset=b_amt, segments=segs,
                        affect='EDGES', clamp_overlap=True, profile=0.55)
    xf = Matrix.Translation(center) @ Euler(rot_euler, "XYZ").to_matrix().to_4x4()
    xs = [p[0] for p in profile_2d]
    ys = [p[1] for p in profile_2d]
    min_x, max_x = min(xs), max(xs)
    min_y, max_y = min(ys), max(ys)
    dx = max(max_x - min_x, 1e-4)
    dy = max(max_y - min_y, 1e-4)
    uv_layer = _ensure_uv(bm)
    vmap = {}
    local_map = {}
    for v in temp.verts:
        local_map[v] = v.co.copy()
        vmap[v] = bm.verts.new(xf @ v.co)
    new_faces = []
    for f in temp.faces:
        try:
            nf = bm.faces.new([vmap[v] for v in f.verts])
            nf.smooth = smooth
            if planar_uv:
                for lp, orig_v in zip(nf.loops, f.verts):
                    lc = local_map[orig_v]
                    lp[uv_layer].uv = tile_uv(zone, (lc.x - min_x) / dx, (lc.y - min_y) / dy)
            new_faces.append(nf)
        except ValueError:
            pass
    if not planar_uv:
        bm.normal_update()
        _assign_box_uv(bm, new_faces, zone, scale=uv_scale, smooth=smooth)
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
    uv_layer = _ensure_uv(bm)
    vmap = {v: bm.verts.new(v.co) for v in temp.verts}
    new_faces = []
    for f in temp.faces:
        nf = bm.faces.new([vmap[v] for v in f.verts])
        nf.smooth = True
        if planar_front_uv:
            for lp in nf.loops:
                local = rot.inverted() @ (lp.vert.co - center)
                lp[uv_layer].uv = tile_uv(zone, 0.5 + local.x / max(2.0 * rx, 1e-4), 0.5 + local.z / max(2.0 * rz, 1e-4))
        new_faces.append(nf)
    if not planar_front_uv:
        bm.normal_update()
        _assign_box_uv(bm, new_faces, zone, scale=2.2)
    temp.free()
    return new_faces


def add_torus_arc(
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
    smooth: bool = True,
) -> List[bmesh.types.BMFace]:
    closed = abs((arc_end - arc_start) - math.tau) < 1e-3
    rot = Euler(rot_euler, "XYZ").to_matrix()
    rings: List[List[Vector]] = []
    steps = maj_segs if closed else (maj_segs + 1)
    for i in range(steps):
        ang = arc_start + (i / maj_segs) * (arc_end - arc_start)
        ca, sa = math.cos(ang), math.sin(ang)
        rad_dir = Vector((ca, sa, 0.0))
        up_dir = Vector((0.0, 0.0, 1.0))
        c = rad_dir * major_r
        ring: List[Vector] = []
        for j in range(min_segs):
            pa = (j / min_segs) * math.tau
            cp, sp = math.cos(pa), math.sin(pa)
            if rect_power != 1.0:
                cp = math.copysign(abs(cp) ** rect_power, cp)
                sp = math.copysign(abs(sp) ** rect_power, sp)
            ring.append(center + rot @ (c + rad_dir * (cp * minor_rx) + up_dir * (sp * minor_ry)))
        rings.append(ring)
    if closed:
        rings.append(rings[0])
    return add_loft(bm, rings, zone, close_u=True, cap_bottom=not closed, cap_top=not closed, smooth=smooth)


def add_spike(
    bm: bmesh.types.BMesh,
    base: Vector,
    direction: Vector,
    r_base: float,
    length: float,
    sides: int,
    zone: str,
    curve: Vector = Vector((0.0, 0.0, 0.0)),
    segs: int = 5,
) -> List[bmesh.types.BMFace]:
    d = direction.normalized()
    pts = []
    radii = []
    for i in range(segs):
        t = i / (segs - 1)
        pts.append(base + d * (t * length) + curve * (t * t))
        radii.append(max(0.002, r_base * ((1.0 - t) ** 1.15)))
    return add_tube(bm, pts, radii, sides, zone, cap_bottom=True, cap_top=True, smooth=False)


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
    double_edge: bool = False,
) -> List[bmesh.types.BMFace]:
    fwd = fwd.normalized()
    edge = (edge_dir - fwd * edge_dir.dot(fwd)).normalized()
    side = fwd.cross(edge).normalized()
    uv_layer = _ensure_uv(bm)
    nr = len(widths)
    rings: List[List[Vector]] = []
    for i in range(nr):
        t = i / max(nr - 1, 1)
        w = widths[i]
        c = base + fwd * (t * length) + edge * (curve * math.sin(t * math.pi * 0.92) * t * length)
        th = thick * (1.0 - 0.78 * (t ** 1.4))
        if i == nr - 1:
            tip = c + (Vector((0, 0, 0)) if double_edge else edge * (w * 0.14))
            rings.append([tip, tip, tip, tip])
        elif double_edge:
            rings.append([c - edge * (w * 0.5), c + side * (th * 0.5), c + edge * (w * 0.5), c - side * (th * 0.5)])
        else:
            rings.append([c - edge * (w * 0.28), c + edge * (w * 0.18) + side * (th * 0.5),
                          c + edge * (w * 0.72), c + edge * (w * 0.18) - side * (th * 0.5)])
    verts = [[bm.verts.new(p) for p in r] for r in rings]
    u_coords = [0.96, 0.22, 0.96, 0.22] if double_edge else [0.04, 0.34, 0.98, 0.34]
    faces: List[bmesh.types.BMFace] = []
    for r in range(nr - 1):
        v0, v1 = r / max(nr - 1, 1), (r + 1) / max(nr - 1, 1)
        for s in range(4):
            sn = (s + 1) % 4
            if r == nr - 2:
                try:
                    f = bm.faces.new((verts[r][s], verts[r][sn], verts[r + 1][0]))
                    f.smooth = False
                    f.loops[0][uv_layer].uv = tile_uv(zone, u_coords[s], v0)
                    f.loops[1][uv_layer].uv = tile_uv(zone, u_coords[sn], v0)
                    f.loops[2][uv_layer].uv = tile_uv(zone, 0.92, 0.98)
                    faces.append(f)
                except ValueError:
                    pass
            else:
                try:
                    f = bm.faces.new((verts[r][s], verts[r][sn], verts[r + 1][sn], verts[r + 1][s]))
                    f.smooth = False
                    for lp, uv in zip(f.loops, [tile_uv(zone, u_coords[s], v0), tile_uv(zone, u_coords[sn], v0),
                                                tile_uv(zone, u_coords[sn], v1), tile_uv(zone, u_coords[s], v1)]):
                        lp[uv_layer].uv = uv
                    faces.append(f)
                except ValueError:
                    pass
    return faces


def add_cloth_panel(
    bm: bmesh.types.BMesh,
    cols: int,
    rows: int,
    pos_fn: Callable[[float, float], Vector],
    zone: str,
    thickness: float = 0.012,
    tatter_fn: Optional[Callable[[float], float]] = None,
) -> List[bmesh.types.BMFace]:
    uv_layer = _ensure_uv(bm)
    grid_p: List[List[Vector]] = []
    for r in range(rows + 1):
        v = r / rows
        grid_p.append([pos_fn(c / cols, v * (tatter_fn(c / cols) if tatter_fn else 1.0)) for c in range(cols + 1)])
    fv_grid, bv_grid = [], []
    for r in range(rows + 1):
        fr, br = [], []
        for c in range(cols + 1):
            p = grid_p[r][c]
            pu = grid_p[r][min(cols, c + 1)] - grid_p[r][max(0, c - 1)]
            pv = grid_p[min(rows, r + 1)][c] - grid_p[max(0, r - 1)][c]
            n = pu.cross(pv)
            n = n.normalized() if n.length > 1e-6 else Vector((0, 1, 0))
            fr.append(bm.verts.new(p + n * (thickness * 0.5)))
            br.append(bm.verts.new(p - n * (thickness * 0.5)))
        fv_grid.append(fr)
        bv_grid.append(br)
    faces = []
    for r in range(rows):
        v0, v1 = 1.0 - r / rows, 1.0 - (r + 1) / rows
        for c in range(cols):
            u0, u1 = c / cols, (c + 1) / cols
            try:
                ff = bm.faces.new((fv_grid[r][c], fv_grid[r][c + 1], fv_grid[r + 1][c + 1], fv_grid[r + 1][c]))
                fb = bm.faces.new((bv_grid[r][c + 1], bv_grid[r][c], bv_grid[r + 1][c], bv_grid[r + 1][c + 1]))
                for f, uvs in (
                    (ff, [tile_uv(zone, u0, v0), tile_uv(zone, u1, v0), tile_uv(zone, u1, v1), tile_uv(zone, u0, v1)]),
                    (fb, [tile_uv(zone, u1, v0), tile_uv(zone, u0, v0), tile_uv(zone, u0, v1), tile_uv(zone, u1, v1)]),
                ):
                    f.smooth = True
                    for lp, uv in zip(f.loops, uvs):
                        lp[uv_layer].uv = uv
                    faces.append(f)
            except ValueError:
                pass
    for c in range(cols):
        for a0, a1, b0, b1 in ((fv_grid[0][c + 1], fv_grid[0][c], bv_grid[0][c + 1], bv_grid[0][c]),
                               (fv_grid[rows][c], fv_grid[rows][c + 1], bv_grid[rows][c], bv_grid[rows][c + 1])):
            try:
                f = bm.faces.new((a0, a1, b1, b0))
                f.smooth = True
                for lp in f.loops:
                    lp[uv_layer].uv = tile_uv(zone, 0.5, 0.1)
                faces.append(f)
            except ValueError:
                pass
    for r in range(rows):
        for a0, a1, b0, b1 in ((fv_grid[r][0], fv_grid[r + 1][0], bv_grid[r][0], bv_grid[r + 1][0]),
                               (fv_grid[r + 1][cols], fv_grid[r][cols], bv_grid[r + 1][cols], bv_grid[r][cols])):
            try:
                f = bm.faces.new((a0, a1, b1, b0))
                f.smooth = True
                for lp in f.loops:
                    lp[uv_layer].uv = tile_uv(zone, 0.5, 0.1)
                faces.append(f)
            except ValueError:
                pass
    return faces


def add_muzzle_brake(bm: bmesh.types.BMesh, base: Vector, direction: Vector, radius: float,
                     length: float, sides: int = 12, outer_zone: str = "GUNMETAL",
                     trim_zone: str = "TRIM_METAL", glow_zone: str = "GLOW_MAIN"):
    """Recessed hollow muzzle brake with slotted fins and fiery plasma inner bore."""
    d = direction.normalized()
    p_mid = base + d * (length * 0.45)
    p_end = base + d * length
    add_cylinder(bm, base, p_end, radius * 1.18, radius * 1.10, sides, outer_zone, cap_bottom=True, cap_top=False)
    # Recessed hollow inner wall + glowing bore disc deep inside
    p_bore = base + d * (length * 0.35)
    add_cylinder(bm, p_end, p_bore, radius * 0.72, radius * 0.66, sides, "DARK_RECESS", cap_bottom=False, cap_top=True)
    add_cylinder(bm, p_bore, base + d * (length * 0.44), radius * 0.64, radius * 0.56, sides, glow_zone)
    # Front lip rim + glowing vent slots around collar
    rot = d.to_track_quat('Z', 'Y').to_euler()
    add_torus_arc(bm, p_end - d * 0.014, radius * 0.94, radius * 0.22, radius * 0.12, sides, 6, trim_zone, rot_euler=rot)
    add_torus_arc(bm, base + d * 0.025, radius * 1.18, radius * 0.12, radius * 0.10, sides, 6, trim_zone, rot_euler=rot)
    perp1 = d.cross(Vector((0, 0, 1)))
    if perp1.length < 1e-4:
        perp1 = d.cross(Vector((1, 0, 0)))
    perp1.normalize()
    perp2 = d.cross(perp1).normalized()
    for k in range(4):
        ang = k * (math.pi * 0.5) + math.pi * 0.25
        rad = perp1 * math.cos(ang) + perp2 * math.sin(ang)
        slot_c = p_mid + rad * (radius * 1.07)
        tang = d.cross(rad).normalized()
        smat = Matrix(((tang.x, rad.x, d.x),
                       (tang.y, rad.y, d.y),
                       (tang.z, rad.z, d.z)))
        add_beveled_box(bm, slot_c, (radius * 0.22, radius * 0.14, length * 0.46), glow_zone,
                        rot_euler=smat.to_euler(), bevel=0.003, segs=1)


def add_pauldron_dome(bm: bmesh.types.BMesh, shoulder: Vector, side_s: float, rx: float, ry: float, rz: float,
                      main_zone: str = "ARMOR_MAIN", trim_zone: str = "TRIM_METAL"):
    """Layered rounded gothic pauldron tightly wrapping the deltoid with raised bronze flange."""
    rings = []
    layers = 5
    segs = 12
    for li in range(layers):
        t = li / (layers - 1)
        phi = t * 1.18  # dome over top & outer shoulder
        r_scale = math.sin(phi * 0.95 + 0.18)
        z_off = math.cos(phi * 0.95 + 0.10) * rz
        ring = []
        for si in range(segs):
            ang = (si / segs) * math.tau
            x = shoulder.x + side_s * (0.04 + r_scale * rx * (0.65 + 0.35 * math.cos(ang) * side_s))
            y = shoulder.y + math.sin(ang) * ry * r_scale
            z = shoulder.z + z_off
            ring.append(Vector((x, y, z)))
        rings.append(ring)
    add_loft(bm, rings, main_zone, close_u=True, cap_bottom=True, cap_top=True, smooth=True)
    # Raised outer rim band
    add_torus_arc(bm, shoulder + Vector((side_s * rx * 0.22, 0.0, -rz * 0.10)),
                  rx * 0.92, 0.018, 0.020, 14, 6, trim_zone,
                  rot_euler=(0.0, side_s * 0.36, 0.0))


def add_gear_ring(bm: bmesh.types.BMesh, center: Vector, r_inner: float, r_outer: float,
                  thick: float, teeth: int, zone: str, rot_euler=(0.0, 0.0, 0.0)):
    rot = Euler(rot_euler, "XYZ").to_matrix()
    add_torus_arc(bm, center, (r_inner + r_outer) * 0.5, (r_outer - r_inner) * 0.5, thick * 0.5,
                  max(16, teeth), 6, zone, rot_euler=rot_euler, rect_power=0.55)
    t_len = (r_outer - r_inner) * 0.45
    t_w = (math.tau * r_outer / max(teeth, 1)) * 0.42
    for i in range(teeth):
        ang = (i / teeth) * math.tau
        pos = center + rot @ Vector((math.cos(ang) * (r_outer + t_len * 0.22),
                                     math.sin(ang) * (r_outer + t_len * 0.22), 0.0))
        er = (Euler(rot_euler, "XYZ").to_matrix() @ Matrix.Rotation(ang, 3, 'Z')).to_euler()
        add_beveled_box(bm, pos, (t_len, t_w, thick * 0.92), zone, rot_euler=er, bevel=0.004, segs=1)


# ---------------------------------------------------------------------------
# Unit 1: arc_inf_bombardier — Archon T3 Siege Mortar-Exosuit (H=1.95m)
# ---------------------------------------------------------------------------

def build_arc_inf_bombardier(bm: bmesh.types.BMesh):
    # Legs: massive wide braced hydraulic exosuit stance
    for s in (-1.0, 1.0):
        foot_c = Vector((s * 0.25, -0.02, 0.07))
        # Wide tread sole flush at Z=0.0
        add_beveled_box(bm, Vector((s * 0.25, -0.04, 0.045)), (0.24, 0.36, 0.09), "GUNMETAL", bevel=0.012, segs=1)
        for ty in (-0.16, -0.08, 0.00, 0.08):
            add_beveled_box(bm, Vector((s * 0.25, ty, 0.02)), (0.26, 0.04, 0.04), "DARK_RECESS", bevel=0.004, segs=1)
        # Beveled armored toe cap + bronze trim + heel spur
        add_beveled_box(bm, Vector((s * 0.25, -0.15, 0.11)), (0.22, 0.18, 0.10), "ARMOR_MAIN",
                        taper_top=(0.82, 0.72), bevel=0.014, segs=2)
        add_beveled_box(bm, Vector((s * 0.25, -0.22, 0.085)), (0.20, 0.05, 0.05), "TRIM_METAL", bevel=0.008, segs=1)
        add_beveled_box(bm, Vector((s * 0.25, 0.14, 0.09)), (0.18, 0.10, 0.09), "ARMOR_SECONDARY", bevel=0.010, segs=1)
        # Ankle drum & thick greaves
        add_cylinder(bm, Vector((s * 0.25, -0.01, 0.14)), Vector((s * 0.25, -0.01, 0.20)), 0.10, 0.11, 10, "GUNMETAL")
        add_cylinder(bm, Vector((s * 0.15, 0.0, 0.19)), Vector((s * 0.35, 0.0, 0.19)), 0.055, 0.055, 10, "TRIM_METAL")
        greave_rings = [
            make_ellipse_ring(Vector((s * 0.25, 0.0, 0.17)), 0.115, 0.13, 12, sq_power=0.78),
            make_ellipse_ring(Vector((s * 0.26, -0.01, 0.36)), 0.14, 0.155, 12, front_pinch=0.35, sq_power=0.76),
            make_ellipse_ring(Vector((s * 0.25, -0.02, 0.56)), 0.13, 0.145, 12, front_pinch=0.30, sq_power=0.80),
        ]
        add_loft(bm, greave_rings, "ARMOR_MAIN", smooth=True)
        # Outer armored calf plate + bronze knee shield + twin rear hydraulics
        add_beveled_box(bm, Vector((s * 0.34, 0.0, 0.37)), (0.09, 0.19, 0.28), "ARMOR_SECONDARY", bevel=0.014, segs=1)
        add_beveled_box(bm, Vector((s * 0.25, -0.145, 0.58)), (0.19, 0.09, 0.21), "ARMOR_MAIN",
                        taper_top=(0.86, 0.85), arch_y=0.03, bevel=0.014, segs=2)
        add_beveled_box(bm, Vector((s * 0.25, -0.185, 0.58)), (0.15, 0.03, 0.15), "TRIM_METAL", bevel=0.008, segs=1)
        for hx in (-0.055, 0.055):
            add_cylinder(bm, Vector((s * 0.25 + hx, 0.12, 0.19)), Vector((s * 0.24 + hx, 0.13, 0.54)), 0.024, 0.024, 8, "SILVER_EDGE")
            add_cylinder(bm, Vector((s * 0.25 + hx, 0.12, 0.28)), Vector((s * 0.24 + hx, 0.13, 0.44)), 0.036, 0.036, 8, "GUNMETAL")
        # Heavy thigh cuisse
        thigh_rings = [
            make_ellipse_ring(Vector((s * 0.24, 0.0, 0.58)), 0.125, 0.135, 12, sq_power=0.80),
            make_ellipse_ring(Vector((s * 0.22, -0.01, 0.78)), 0.145, 0.16, 12, front_pinch=0.25, sq_power=0.76),
            make_ellipse_ring(Vector((s * 0.20, 0.0, 0.96)), 0.13, 0.14, 12, sq_power=0.82),
        ]
        add_loft(bm, thigh_rings, "ARMOR_MAIN", smooth=True)
        add_beveled_box(bm, Vector((s * 0.34, -0.01, 0.77)), (0.06, 0.21, 0.26), "ARMOR_VEIN", bevel=0.012, segs=1)
        add_beveled_box(bm, Vector((s * 0.35, -0.01, 0.65)), (0.07, 0.16, 0.04), "TRIM_METAL", bevel=0.008, segs=1)

    # Pelvis, armored codpiece, heavy belt, pouches
    add_beveled_box(bm, Vector((0.0, 0.0, 0.92)), (0.44, 0.30, 0.22), "UNDERSUIT", bevel=0.02, segs=1)
    add_beveled_box(bm, Vector((0.0, -0.14, 0.87)), (0.20, 0.12, 0.24), "ARMOR_MAIN", taper_top=(1.15, 0.95), bevel=0.016, segs=2)
    add_beveled_box(bm, Vector((0.0, -0.18, 1.00)), (0.22, 0.08, 0.11), "TRIM_METAL", bevel=0.012, segs=1)
    add_beveled_box(bm, Vector((0.0, 0.0, 1.01)), (0.50, 0.34, 0.085), "LEATHER", bevel=0.012, segs=1)
    for s in (-1.0, 1.0):
        add_beveled_box(bm, Vector((s * 0.32, -0.06, 0.99)), (0.12, 0.16, 0.16), "LEATHER", bevel=0.014, segs=1)
        add_beveled_box(bm, Vector((s * 0.32, -0.135, 1.03)), (0.08, 0.03, 0.04), "TRIM_METAL", bevel=0.004, segs=1)

    # Hulking V-taper armored cuirass
    torso_rings = [
        make_ellipse_ring(Vector((0.0, 0.0, 1.03)), 0.26, 0.19, 14, sq_power=0.78),
        make_ellipse_ring(Vector((0.0, -0.02, 1.24)), 0.36, 0.24, 14, front_pinch=0.22, sq_power=0.74),
        make_ellipse_ring(Vector((0.0, -0.03, 1.44)), 0.39, 0.26, 14, front_pinch=0.25, sq_power=0.72),
        make_ellipse_ring(Vector((0.0, 0.0, 1.56)), 0.30, 0.22, 14, sq_power=0.78),
    ]
    add_loft(bm, torso_rings, "ARMOR_MAIN", smooth=True)
    # Front slab breastplate shield + crimson reactor slit + bronze collar trim
    add_beveled_box(bm, Vector((0.0, -0.225, 1.33)), (0.42, 0.14, 0.30), "ARMOR_MAIN",
                    taper_top=(1.12, 0.85), arch_y=0.04, bevel=0.018, segs=2)
    add_beveled_box(bm, Vector((0.0, -0.285, 1.34)), (0.28, 0.05, 0.14), "ARMOR_SECONDARY", arch_y=0.02, bevel=0.010, segs=1)
    add_beveled_box(bm, Vector((0.0, -0.305, 1.34)), (0.16, 0.03, 0.055), "GLOW_MAIN", bevel=0.006, segs=1)
    add_beveled_box(bm, Vector((0.0, -0.27, 1.19)), (0.34, 0.06, 0.05), "TRIM_METAL", bevel=0.008, segs=1)
    # Protective heavy siege collar cowl around helmet
    add_torus_arc(bm, Vector((0.0, -0.02, 1.55)), 0.21, 0.065, 0.075, 14, 6, "ARMOR_SECONDARY",
                  arc_start=-0.35, arc_end=math.pi + 0.35, rect_power=0.65)
    add_torus_arc(bm, Vector((0.0, -0.02, 1.58)), 0.225, 0.028, 0.028, 14, 6, "TRIM_METAL",
                  arc_start=-0.30, arc_end=math.pi + 0.30)
    # Curved brass ammo belts sweeping CLEARLY across front chest
    for s in (-1.0, 1.0):
        belt_pts = [Vector((s * 0.25, -0.22, 1.54)), Vector((s * 0.21, -0.335, 1.38)), Vector((s * 0.22, -0.30, 1.18))]
        add_tube(bm, belt_pts, [(0.052, 0.032)] * 3, 10, "SPECIAL_A", sq_power=0.55)
        for bi in (0, 1, 2):
            bp = belt_pts[0].lerp(belt_pts[1], bi * 0.5) if bi < 2 else belt_pts[1].lerp(belt_pts[2], 0.55)
            add_beveled_box(bm, bp + Vector((0.0, -0.015, 0.0)), (0.10, 0.04, 0.028), "TRIM_METAL", bevel=0.004, segs=1)
        add_beveled_box(bm, Vector((s * 0.22, -0.305, 1.15)), (0.10, 0.06, 0.048), "TRIM_METAL", bevel=0.006, segs=1)

    # Compact domed armored siege helmet (raised slightly so fiery crimson visor reads strongly!)
    head_c = Vector((0.0, -0.065, 1.595))
    add_sphere(bm, head_c, (0.130, 0.145, 0.138), "ARMOR_MAIN", segs=18, rings=12)
    add_beveled_box(bm, head_c + Vector((0.0, -0.110, 0.058)), (0.16, 0.065, 0.072), "TRIM_METAL", bevel=0.010, segs=2)
    add_beveled_box(bm, head_c + Vector((0.0, -0.135, 0.010)), (0.15, 0.04, 0.034), "GLOW_MAIN", bevel=0.004, segs=1)
    add_beveled_box(bm, head_c + Vector((0.0, -0.120, -0.055)), (0.125, 0.075, 0.088), "GUNMETAL", taper_top=(1.1, 0.9), bevel=0.012, segs=2)
    for s in (-1.0, 1.0):
        add_cylinder(bm, head_c + Vector((s * 0.12, 0.0, 0.0)), head_c + Vector((s * 0.155, 0.0, 0.0)), 0.050, 0.044, 12, "TRIM_METAL")

    # Massive pauldrons + thick armored arms + gauntlet sub-launchers
    for s in (-1.0, 1.0):
        sh = Vector((s * 0.43, -0.01, 1.44))
        add_pauldron_dome(bm, sh, s, 0.19, 0.21, 0.18, "ARMOR_MAIN", "TRIM_METAL")
        add_cylinder(bm, sh + Vector((s * 0.13, -0.03, -0.02)), sh + Vector((s * 0.18, -0.03, -0.02)), 0.068, 0.062, 12, "TRIM_METAL")
        add_cylinder(bm, sh + Vector((s * 0.17, -0.03, -0.02)), sh + Vector((s * 0.19, -0.03, -0.02)), 0.036, 0.036, 10, "GLOW_MAIN")
        elb = Vector((s * 0.50, 0.04, 1.15))
        wrist = Vector((s * 0.51, -0.14, 0.89))
        add_tube(bm, [sh + Vector((s * 0.05, 0.0, -0.08)), elb], [0.115, 0.105], 12, "ARMOR_SECONDARY", sq_power=0.80)
        add_cylinder(bm, elb + Vector((-s * 0.08, 0.0, 0.0)), elb + Vector((s * 0.08, 0.0, 0.0)), 0.075, 0.075, 12, "GUNMETAL")
        add_tube(bm, [elb, wrist], [0.11, 0.13], 12, "ARMOR_MAIN", sq_power=0.72)
        add_beveled_box(bm, (elb + wrist) * 0.5 + Vector((s * 0.08, -0.02, 0.0)), (0.09, 0.18, 0.22),
                        "ARMOR_VEIN", rot_euler=(-0.58, 0.0, 0.0), bevel=0.012, segs=2)
        add_torus_arc(bm, wrist + Vector((0.0, 0.03, 0.03)), 0.115, 0.022, 0.020, 14, 6, "TRIM_METAL", rot_euler=(0.55, 0.0, 0.0))
        add_beveled_box(bm, wrist + Vector((0.0, -0.04, -0.06)), (0.14, 0.15, 0.14), "GUNMETAL", bevel=0.018, segs=2)
        pod_p0 = (elb + wrist) * 0.5 + Vector((s * 0.145, 0.06, 0.05))
        pod_p1 = pod_p0 + Vector((0.0, -0.22, -0.14))
        add_cylinder(bm, pod_p0, pod_p1, 0.042, 0.040, 12, "GUNMETAL")
        add_cylinder(bm, pod_p1, pod_p1 + Vector((0.0, -0.02, -0.01)), 0.028, 0.022, 10, "GLOW_MAIN")

    # Vented Back Power Pack with glowing crimson reactor core + exhaust stacks
    add_beveled_box(bm, Vector((0.0, 0.30, 1.32)), (0.56, 0.26, 0.48), "ARMOR_SECONDARY", bevel=0.022, segs=2)
    add_beveled_box(bm, Vector((0.0, 0.425, 1.32)), (0.42, 0.04, 0.34), "SPECIAL_B", bevel=0.008, segs=1)
    add_cylinder(bm, Vector((0.0, 0.42, 1.32)), Vector((0.0, 0.47, 1.32)), 0.095, 0.085, 14, "GLOW_MAIN")
    add_torus_arc(bm, Vector((0.0, 0.44, 1.32)), 0.11, 0.022, 0.022, 16, 6, "TRIM_METAL", rot_euler=(math.pi * 0.5, 0.0, 0.0))
    for s in (-1.0, 1.0):
        add_cylinder(bm, Vector((s * 0.19, 0.34, 1.50)), Vector((s * 0.22, 0.40, 1.69)), 0.058, 0.052, 12, "GUNMETAL")
        add_cylinder(bm, Vector((s * 0.22, 0.40, 1.69)), Vector((s * 0.225, 0.41, 1.71)), 0.042, 0.036, 10, "GLOW_MAIN")
    # Rotary Siege Ammo Drum behind right shoulder (-X) + feed chute around right pauldron
    drum_p0 = Vector((-0.34, 0.28, 1.56))
    drum_p1 = Vector((-0.14, 0.28, 1.56))
    add_cylinder(bm, drum_p0, drum_p1, 0.155, 0.155, 18, "GUNMETAL")
    add_gear_ring(bm, Vector((-0.24, 0.28, 1.56)), 0.13, 0.175, 0.14, 16, "SPECIAL_A", rot_euler=(0.0, math.pi * 0.5, 0.0))
    add_cylinder(bm, drum_p0 - Vector((0.02, 0.0, 0.0)), drum_p0, 0.09, 0.09, 12, "TRIM_METAL")
    feed_pts = [Vector((-0.34, 0.26, 1.48)), Vector((-0.56, 0.20, 1.34)), Vector((-0.58, 0.06, 1.15)), Vector((-0.53, -0.02, 1.04))]
    add_tube(bm, feed_pts, [(0.038, 0.024)] * 4, 10, "SPECIAL_A", sq_power=0.55)

    # Heavy Left-Shoulder Deployable Siege Mortar Cannon (elevated forward-upward)
    mount_c = Vector((0.20, 0.14, 1.62))
    add_beveled_box(bm, mount_c + Vector((0.0, -0.02, -0.05)), (0.30, 0.36, 0.19), "GUNMETAL", bevel=0.016, segs=2)
    dir_m = Vector((0.02, -0.87, 0.49)).normalized()
    m_rot = dir_m.to_track_quat('Z', 'Y').to_euler()
    breech = mount_c - dir_m * 0.26
    mid1   = mount_c + dir_m * 0.24
    mid2   = mount_c + dir_m * 0.62
    # Heavy armored breech + GLOWING CRIMSON BREECH CORE Drum
    add_cylinder(bm, breech, mount_c + dir_m * 0.08, 0.165, 0.172, 16, "ARMOR_MAIN")
    add_cylinder(bm, breech + dir_m * 0.04, breech + dir_m * 0.26, 0.178, 0.178, 16, "GLOW_MAIN")
    for k in range(6):
        ang = k * (math.tau / 6.0) + 0.3
        rvec = (m_rot.to_matrix() @ Vector((math.cos(ang), math.sin(ang), 0.0)))
        add_cylinder(bm, breech + dir_m * 0.01 + rvec * 0.175, mount_c + dir_m * 0.12 + rvec * 0.175, 0.022, 0.022, 8, "TRIM_METAL")
    # Stepped mortar barrel + clamping rings + recoil rod underneath + side guard fins
    add_cylinder(bm, mount_c + dir_m * 0.08, mid1, 0.145, 0.125, 16, "GUNMETAL")
    add_cylinder(bm, mid1, mid2, 0.122, 0.116, 16, "ARMOR_SECONDARY")
    add_torus_arc(bm, mid1, 0.136, 0.024, 0.028, 16, 6, "TRIM_METAL", rot_euler=m_rot)
    add_torus_arc(bm, mid2, 0.128, 0.024, 0.030, 16, 6, "TRIM_METAL", rot_euler=m_rot)
    up_m = (m_rot.to_matrix() @ Vector((0.0, 1.0, 0.0))).normalized()
    right_m = (m_rot.to_matrix() @ Vector((1.0, 0.0, 0.0))).normalized()
    for s in (-1.0, 1.0):
        add_beveled_box(bm, mount_c + dir_m * 0.34 + right_m * (s * 0.145), (0.04, 0.14, 0.38), "ARMOR_MAIN", rot_euler=m_rot, bevel=0.008, segs=1)
    add_beveled_box(bm, mount_c + dir_m * 0.16 + up_m * 0.17, (0.11, 0.11, 0.26), "ARMOR_MAIN", rot_euler=m_rot, bevel=0.012, segs=2)
    add_cylinder(bm, mount_c + dir_m * 0.26 + up_m * 0.17, mount_c + dir_m * 0.30 + up_m * 0.17, 0.036, 0.032, 12, "GLOW_MAIN")
    add_cylinder(bm, mount_c - up_m * 0.155, mid2 - up_m * 0.145, 0.036, 0.032, 12, "SILVER_EDGE")
    add_muzzle_brake(bm, mid2, dir_m, 0.118, 0.22, sides=16, outer_zone="GUNMETAL", trim_zone="TRIM_METAL", glow_zone="GLOW_MAIN")


# ---------------------------------------------------------------------------
# Unit 2: arc_inf_templar — Archon T4 Astral Templar (H=1.98m)
# ---------------------------------------------------------------------------

def build_arc_inf_templar(bm: bmesh.types.BMesh):
    # Legs: heroic athletic gothic knight stance
    for s in (-1.0, 1.0):
        # Pointed gothic sabaton flush at Z=0.0
        add_beveled_box(bm, Vector((s * 0.20, -0.05, 0.045)), (0.13, 0.27, 0.09), "ARMOR_MAIN",
                        taper_top=(0.82, 0.72), bevel=0.012, segs=2)
        add_spike(bm, Vector((s * 0.20, -0.17, 0.045)), Vector((0.0, -1.0, 0.0)), 0.055, 0.09, 4, "TRIM_METAL", segs=3)
        # Sculpted greave with bronze center ridge + winglet knee cop
        greave_rings = [
            make_ellipse_ring(Vector((s * 0.20, 0.0, 0.09)), 0.072, 0.088, 12, sq_power=0.82),
            make_ellipse_ring(Vector((s * 0.21, -0.01, 0.34)), 0.096, 0.112, 12, front_pinch=0.45, sq_power=0.78),
            make_ellipse_ring(Vector((s * 0.20, -0.01, 0.54)), 0.092, 0.105, 12, front_pinch=0.35, sq_power=0.80),
        ]
        add_loft(bm, greave_rings, "ARMOR_MAIN", smooth=True)
        add_beveled_box(bm, Vector((s * 0.20, -0.115, 0.32)), (0.032, 0.04, 0.32), "TRIM_METAL", bevel=0.005, segs=1)
        # Beveled gothic diamond knee cop
        add_prism_extrude(bm, [(0.0, 0.10), (0.078, 0.01), (0.0, -0.09), (-0.078, 0.01)], 0.045,
                          Vector((s * 0.20, -0.115, 0.56)), "TRIM_METAL", rot_euler=(math.pi * 0.5, 0.0, 0.0), bevel=0.008, segs=1)
        add_prism_extrude(bm, [(0.0, 0.072), (0.054, 0.01), (0.0, -0.065), (-0.054, 0.01)], 0.048,
                          Vector((s * 0.20, -0.125, 0.56)), "ARMOR_VEIN", rot_euler=(math.pi * 0.5, 0.0, 0.0), bevel=0.006, segs=1)
        # Thigh cuisse
        thigh_rings = [
            make_ellipse_ring(Vector((s * 0.19, 0.0, 0.56)), 0.092, 0.104, 12, sq_power=0.82),
            make_ellipse_ring(Vector((s * 0.18, -0.01, 0.80)), 0.115, 0.126, 12, front_pinch=0.32, sq_power=0.78),
            make_ellipse_ring(Vector((s * 0.16, 0.0, 0.99)), 0.102, 0.112, 12, sq_power=0.84),
        ]
        add_loft(bm, thigh_rings, "ARMOR_MAIN", smooth=True)
        add_torus_arc(bm, Vector((s * 0.18, -0.01, 0.72)), 0.118, 0.014, 0.016, 14, 6, "TRIM_METAL")
        add_beveled_box(bm, Vector((s * 0.25, -0.01, 0.80)), (0.045, 0.14, 0.24), "ARMOR_SECONDARY", bevel=0.010, segs=2)

    # Waist, gothic belt + diamond gem, flared armored tassets
    add_beveled_box(bm, Vector((0.0, 0.0, 0.98)), (0.36, 0.24, 0.18), "UNDERSUIT", bevel=0.02, segs=2)
    add_beveled_box(bm, Vector((0.0, 0.0, 1.05)), (0.42, 0.28, 0.075), "TRIM_METAL", bevel=0.010, segs=2)
    add_prism_extrude(bm, [(0.0, 0.075), (0.065, 0.0), (0.0, -0.085), (-0.065, 0.0)], 0.06,
                      Vector((0.0, -0.145, 1.05)), "TRIM_METAL", rot_euler=(math.pi * 0.5, 0.0, 0.0), bevel=0.008, segs=2)
    add_prism_extrude(bm, [(0.0, 0.045), (0.036, 0.0), (0.0, -0.052), (-0.036, 0.0)], 0.065,
                      Vector((0.0, -0.155, 1.05)), "GLOW_ALT", rot_euler=(math.pi * 0.5, 0.0, 0.0), bevel=0.004, segs=1)
    for s in (-1.0, 1.0):
        tasset_prof = [(-0.08, 0.14), (0.09, 0.12), (0.11, -0.16), (0.0, -0.24), (-0.08, -0.10)]
        add_prism_extrude(bm, tasset_prof, 0.035, Vector((s * 0.25, -0.04, 0.90)), "ARMOR_MAIN",
                          rot_euler=(math.pi * 0.5, s * 0.18, s * 0.32), bevel=0.008, segs=2)
        add_prism_extrude(bm, [(x * 1.06, y * 1.03) for (x, y) in tasset_prof], 0.026,
                          Vector((s * 0.245, -0.032, 0.90)), "TRIM_METAL",
                          rot_euler=(math.pi * 0.5, s * 0.18, s * 0.32), bevel=0.005, segs=1)
        add_beveled_box(bm, Vector((s * 0.26, -0.11, 0.91)), (0.028, 0.03, 0.22), "TRIM_METAL",
                        rot_euler=(0.0, s * 0.20, 0.0), bevel=0.004, segs=1)
        # Ankle wing-guards
        add_spike(bm, Vector((s * 0.28, 0.02, 0.15)), Vector((s * 0.72, 0.45, 0.55)), 0.028, 0.14, 4, "TRIM_METAL", segs=3)

    # Engraved front gothic rune tabard + flowing rear cape
    def _tabard_fn(u, v):
        x = (u - 0.5) * (0.21 + v * 0.06)
        z = 1.02 - v * 0.68
        y = -0.155 - math.sin(v * 2.2) * 0.025 + 0.012 * math.cos((u - 0.5) * 6.0)
        return Vector((x, y, z))

    def _swallowtail(u):
        return 1.0 - 0.22 * (1.0 - abs(u - 0.5) * 2.0) ** 1.6

    add_cloth_panel(bm, 6, 8, _tabard_fn, "SPECIAL_A", thickness=0.014, tatter_fn=_swallowtail)

    def _cape_fn(u, v):
        w = 0.44 + v * 0.46
        x = (u - 0.5) * w
        z = 1.54 - v * 1.26
        y = 0.18 + v * 0.24 + 0.035 * math.sin((u - 0.5) * math.tau * 2.0) * (0.3 + 0.7 * v)
        return Vector((x, y, z))

    add_cloth_panel(bm, 8, 10, _cape_fn, "CLOTH", thickness=0.014,
                    tatter_fn=lambda u: 0.92 + 0.08 * math.sin(u * math.tau * 2.5))

    # Sculpted ornate V-taper gothic breastplate + chest crest + glowing astral rune core
    torso_rings = [
        make_ellipse_ring(Vector((0.0, 0.0, 1.08)), 0.185, 0.135, 14, sq_power=0.80),
        make_ellipse_ring(Vector((0.0, -0.02, 1.30)), 0.255, 0.185, 14, front_pinch=0.42, sq_power=0.76),
        make_ellipse_ring(Vector((0.0, -0.03, 1.48)), 0.305, 0.210, 14, front_pinch=0.48, sq_power=0.74),
        make_ellipse_ring(Vector((0.0, 0.0, 1.60)), 0.210, 0.165, 14, sq_power=0.80),
    ]
    add_loft(bm, torso_rings, "ARMOR_MAIN", smooth=True)
    # Layered gothic rib plates + gold chevron crest + glowing violet core
    for iz, (zc, w, d) in enumerate(((1.18, 0.28, 0.08), (1.28, 0.34, 0.10), (1.39, 0.42, 0.12))):
        add_beveled_box(bm, Vector((0.0, -0.155 - iz * 0.015, zc)), (w, d, 0.095),
                        "ARMOR_VEIN" if iz == 1 else "ARMOR_MAIN", arch_y=0.045, bevel=0.012, segs=1)
    add_prism_extrude(bm, [(0.0, 0.13), (0.18, 0.05), (0.08, -0.05), (0.0, -0.15), (-0.08, -0.05), (-0.18, 0.05)],
                      0.042, Vector((0.0, -0.225, 1.43)), "TRIM_METAL", rot_euler=(math.pi * 0.5, 0.0, 0.0), bevel=0.008, segs=1)
    add_prism_extrude(bm, [(0.0, 0.065), (0.045, 0.0), (0.0, -0.075), (-0.045, 0.0)],
                      0.048, Vector((0.0, -0.242, 1.43)), "GLOW_MAIN", rot_euler=(math.pi * 0.5, 0.0, 0.0), bevel=0.004, segs=1)
    # Flared gothic neck gorget
    add_torus_arc(bm, Vector((0.0, -0.01, 1.59)), 0.145, 0.032, 0.048, 14, 6, "TRIM_METAL", rect_power=0.65)

    # Iconic TWIN TALL BACK WING-FINS (crisp symmetric upright-swept gothic blades!)
    for s in (-1.0, 1.0):
        fin_prof = [(-0.04, 0.0), (0.08, 0.04), (0.14, 0.24), (0.09, 0.46), (-0.01, 0.34), (-0.05, 0.14)]
        fin_s = [(s * x, y) for (x, y) in (fin_prof if s > 0 else list(reversed(fin_prof)))]
        frot = (math.pi * 0.5 - 0.12, -s * 0.18, s * 0.24)
        add_prism_extrude(bm, fin_s, 0.036, Vector((s * 0.26, 0.20, 1.50)), "ARMOR_MAIN",
                          rot_euler=frot, bevel=0.008, segs=2)
        add_prism_extrude(bm, [(x * 1.08, y * 1.03) for (x, y) in fin_s], 0.024,
                          Vector((s * 0.26, 0.208, 1.50)), "TRIM_METAL", rot_euler=frot, bevel=0.005, segs=1)
        add_cylinder(bm, Vector((s * 0.23, 0.18, 1.56)), Vector((s * 0.31, 0.24, 1.88)), 0.011, 0.006, 8, "GLOW_MAIN")

    # Crested Angular Obsidian Helm + Gold Crown + Blazing Violet-Crimson Visor
    hc = Vector((0.0, -0.02, 1.72))
    helm_rings = [
        make_ellipse_ring(hc + Vector((0.0, 0.0, -0.10)), 0.088, 0.105, 16, front_pinch=0.55, sq_power=0.80),
        make_ellipse_ring(hc + Vector((0.0, -0.01, 0.0)), 0.112, 0.132, 16, front_pinch=0.65, sq_power=0.76),
        make_ellipse_ring(hc + Vector((0.0, 0.0, 0.10)), 0.096, 0.116, 16, front_pinch=0.50, sq_power=0.78),
        make_ellipse_ring(hc + Vector((0.0, 0.01, 0.17)), 0.040, 0.065, 16, front_pinch=0.40),
    ]
    add_loft(bm, helm_rings, "ARMOR_MAIN", smooth=True)
    add_beveled_box(bm, hc + Vector((0.0, -0.125, -0.01)), (0.115, 0.035, 0.085), "DARK_VISOR", bevel=0.006, segs=1)
    for s in (-1.0, 1.0):
        add_beveled_box(bm, hc + Vector((s * 0.036, -0.142, 0.006)), (0.056, 0.018, 0.018), "GLOW_MAIN",
                        rot_euler=(0.0, -s * 0.34, s * 0.16), bevel=0.003, segs=1)
    add_beveled_box(bm, hc + Vector((0.0, -0.142, -0.032)), (0.020, 0.018, 0.055), "GLOW_ALT", bevel=0.003, segs=1)
    add_prism_extrude(bm, [(0.0, 0.14), (0.045, 0.02), (0.11, 0.09), (0.125, -0.04), (0.0, -0.08),
                           (-0.125, -0.04), (-0.11, 0.09), (-0.045, 0.02)],
                      0.028, hc + Vector((0.0, -0.105, 0.095)), "TRIM_METAL",
                      rot_euler=(math.pi * 0.5 - 0.15, 0.0, 0.0), bevel=0.005, segs=2)
    add_prism_extrude(bm, [(-0.08, 0.0), (0.14, 0.04), (0.10, 0.13), (-0.06, 0.16), (-0.14, 0.06)],
                      0.026, hc + Vector((0.0, 0.04, 0.12)), "ARMOR_MAIN",
                      rot_euler=(math.pi * 0.5, 0.0, math.pi * 0.5), bevel=0.005, segs=2)

    # Broad Spiked Pauldrons w/ glowing crimson-violet shoulder orb gems
    for s in (-1.0, 1.0):
        sh = Vector((s * 0.35, -0.01, 1.52))
        add_pauldron_dome(bm, sh, s, 0.175, 0.185, 0.155, "ARMOR_MAIN", "TRIM_METAL")
        gem_c = sh + Vector((s * 0.08, -0.155, 0.00))
        add_torus_arc(bm, gem_c, 0.046, 0.013, 0.015, 16, 6, "TRIM_METAL", rot_euler=(math.pi * 0.5, 0.0, s * 0.35))
        add_sphere(bm, gem_c, (0.036, 0.028, 0.036), "GLOW_ALT", segs=14, rings=10)
        for sp_ang, sp_len in ((0.25, 0.16), (0.65, 0.21), (-0.15, 0.13)):
            add_spike(bm, sh + Vector((s * 0.12, math.sin(sp_ang) * 0.08, 0.09)),
                      Vector((s * 0.72, math.sin(sp_ang) * 0.35, 0.65)), 0.028, sp_len, 6, "ARMOR_MAIN", segs=4)

    # Right arm (-X): wielding Tall Psionic Energy Glaive
    r_sh, r_el, r_ha = Vector((-0.34, 0.0, 1.46)), Vector((-0.44, 0.04, 1.20)), Vector((-0.44, -0.16, 1.01))
    add_tube(bm, [r_sh, r_el], [0.082, 0.072], 12, "UNDERSUIT")
    add_tube(bm, [r_el, r_ha], [0.084, 0.076], 12, "ARMOR_MAIN", sq_power=0.76)
    add_beveled_box(bm, (r_el + r_ha) * 0.5 + Vector((-0.05, -0.02, 0.0)), (0.06, 0.11, 0.20), "TRIM_METAL",
                    rot_euler=(-0.72, 0.0, 0.0), bevel=0.008, segs=2)
    add_sphere(bm, r_ha, (0.062, 0.066, 0.058), "GUNMETAL", segs=12, rings=8)

    # Tall Psionic Energy Glaive (forged dark obsidian spine + blazing crimson-magenta double razor edges!)
    g_bot = Vector((-0.64, 0.32, 0.18))
    g_top = Vector((-0.26, -0.44, 1.94))
    g_dir = (g_top - g_bot).normalized()
    g_len = (g_top - g_bot).length
    g_guard = g_bot + g_dir * (g_len * 0.64)
    add_cylinder(bm, g_bot, g_guard, 0.022, 0.024, 12, "ARMOR_SECONDARY")
    for ft in (0.14, 0.30, 0.46, 0.58):
        fp = g_bot + g_dir * (g_len * ft)
        add_torus_arc(bm, fp, 0.029, 0.009, 0.012, 12, 5, "TRIM_METAL", rot_euler=g_dir.to_track_quat('Z', 'Y').to_euler())
    add_spike(bm, g_bot, -g_dir, 0.028, 0.16, 6, "TRIM_METAL", segs=4)
    guard_rot = g_dir.to_track_quat('Z', 'Y').to_euler()
    add_prism_extrude(bm, [(0.0, 0.11), (0.105, 0.04), (0.135, -0.06), (0.055, -0.02), (0.0, -0.09),
                           (-0.055, -0.02), (-0.135, -0.06), (-0.105, 0.04)],
                      0.036, g_guard, "ARMOR_MAIN", rot_euler=guard_rot, bevel=0.006, segs=2)
    add_sphere(bm, g_guard + g_dir * 0.02, (0.038, 0.038, 0.054), "GLOW_ALT", segs=12, rings=8)
    # Central dark forged spine + outer luminous double-edge blade
    add_blade(bm, g_guard + g_dir * 0.04, g_dir, Vector((-1.0, -0.25, 0.15)),
              g_len * 0.36, [0.068, 0.125, 0.142, 0.115, 0.068, 0.018], 0.026, "BLADE", curve=0.02, double_edge=True)
    add_cylinder(bm, g_guard + g_dir * 0.04, g_guard + g_dir * (g_len * 0.28), 0.018, 0.006, 8, "ARMOR_MAIN")

    # Left arm (+X): bearing Faceted Floating-Rune Kite Shield
    l_sh, l_el, l_ha = Vector((0.34, 0.0, 1.46)), Vector((0.44, 0.02, 1.22)), Vector((0.45, -0.17, 1.07))
    add_tube(bm, [l_sh, l_el], [0.082, 0.072], 10, "UNDERSUIT")
    add_tube(bm, [l_el, l_ha], [0.084, 0.076], 10, "ARMOR_MAIN", sq_power=0.76)
    add_beveled_box(bm, (l_el + l_ha) * 0.5 + Vector((0.05, -0.02, 0.0)), (0.06, 0.11, 0.20), "TRIM_METAL",
                    rot_euler=(-0.72, 0.0, 0.0), bevel=0.008, segs=1)
    add_sphere(bm, l_ha, (0.062, 0.066, 0.058), "GUNMETAL", segs=10, rings=8)

    # Faceted Floating-Rune Kite Shield (attached to left gauntlet via energy mount!)
    sh_c = Vector((0.57, -0.21, 1.12))
    sh_rot = (math.pi * 0.5, 0.0, 0.58)
    sh_m = Euler(sh_rot, "XYZ").to_matrix()
    sh_n = (sh_m @ Vector((0.0, 0.0, 1.0))).normalized()
    kite = [(0.0, 0.40), (0.21, 0.24), (0.24, 0.04), (0.14, -0.20), (0.0, -0.44),
            (-0.14, -0.20), (-0.24, 0.04), (-0.21, 0.24)]
    kite_in = [(x * 0.78, y * 0.80) for (x, y) in kite]
    add_prism_extrude(bm, kite, 0.036, sh_c, "ARMOR_MAIN", rot_euler=sh_rot, bevel=0.009, segs=1)
    add_prism_extrude(bm, kite_in, 0.042, sh_c + sh_n * 0.014, "SPECIAL_B",
                      rot_euler=sh_rot, bevel=0.006, segs=1, planar_uv=True)
    # Strut connecting shield rear cleanly to gauntlet
    add_cylinder(bm, l_ha, sh_c, 0.028, 0.028, 8, "GUNMETAL")
    # Floating concentric violet-magenta glowing rune ring + 4 orbiting crystal rune shards
    add_torus_arc(bm, sh_c + sh_n * 0.055, 0.26, 0.011, 0.011, 24, 6, "GLOW_MAIN", rot_euler=sh_rot)
    add_torus_arc(bm, sh_c + sh_n * 0.075, 0.14, 0.008, 0.008, 18, 6, "GLOW_ALT", rot_euler=sh_rot)
    for ox, oy in ((0.27, 0.20), (-0.27, 0.20), (0.24, -0.20), (-0.24, -0.20)):
        sp_p = sh_c + sh_n * 0.05 + sh_m @ Vector((ox, oy, 0.0))
        add_prism_extrude(bm, [(0.0, 0.055), (0.026, 0.0), (0.0, -0.055), (-0.026, 0.0)],
                          0.022, sp_p, "GLOW_MAIN", rot_euler=sh_rot, bevel=0.003, segs=1)


# ---------------------------------------------------------------------------
# Unit 3: archon_aa_orbital_flak — Archon T3 Quad-Barrel AA/Orbital Flak (H=2.00m)
# ---------------------------------------------------------------------------

def build_archon_aa_orbital_flak(bm: bmesh.types.BMesh):
    # Low armored octagonal chassis hull
    add_beveled_box(bm, Vector((0.0, 0.0, 0.62)), (0.98, 1.12, 0.36), "ARMOR_MAIN", taper_top=(0.90, 0.90), bevel=0.036, segs=2)
    add_beveled_box(bm, Vector((0.0, 0.0, 0.44)), (0.78, 0.92, 0.14), "GUNMETAL", bevel=0.02, segs=1)
    # Armored low tracked-pod skids tucked between legs (gives tracked + quad-stabilizer silhouette!)
    for s in (-1.0, 1.0):
        add_beveled_box(bm, Vector((s * 0.42, 0.0, 0.24)), (0.20, 0.86, 0.26), "ARMOR_SECONDARY", bevel=0.028, segs=2)
        for ty in (-0.34, -0.17, 0.0, 0.17, 0.34):
            add_beveled_box(bm, Vector((s * 0.42, ty, 0.11)), (0.22, 0.10, 0.055), "DARK_RECESS", bevel=0.006, segs=1)
        for wy in (-0.30, 0.0, 0.30):
            add_cylinder(bm, Vector((s * 0.50, wy, 0.23)), Vector((s * 0.545, wy, 0.23)), 0.095, 0.095, 12, "TRIM_METAL")
            add_cylinder(bm, Vector((s * 0.53, wy, 0.23)), Vector((s * 0.555, wy, 0.23)), 0.048, 0.048, 8, "GUNMETAL")

    # Front circular intake grille (planar-mapped louvers) + twin point-defense stub guns
    add_cylinder(bm, Vector((0.0, -0.54, 0.60)), Vector((0.0, -0.60, 0.60)), 0.165, 0.155, 16, "TRIM_METAL")
    add_cylinder(bm, Vector((0.0, -0.57, 0.60)), Vector((0.0, -0.608, 0.60)), 0.135, 0.135, 16, "DARK_RECESS")
    add_prism_extrude(bm, [(math.cos(a) * 0.132, math.sin(a) * 0.132) for a in [i * math.tau / 16 for i in range(16)]],
                      0.012, Vector((0.0, -0.611, 0.60)), "SPECIAL_A", rot_euler=(math.pi * 0.5, 0.0, 0.0),
                      bevel=0.0, planar_uv=True)
    for s in (-1.0, 1.0):
        add_beveled_box(bm, Vector((s * 0.24, -0.56, 0.54)), (0.09, 0.12, 0.09), "GUNMETAL", bevel=0.008, segs=1)
        add_cylinder(bm, Vector((s * 0.24, -0.60, 0.54)), Vector((s * 0.24, -0.86, 0.52)), 0.022, 0.018, 8, "GUNMETAL")
        add_cylinder(bm, Vector((s * 0.24, -0.86, 0.52)), Vector((s * 0.24, -0.88, 0.52)), 0.016, 0.012, 6, "GLOW_MAIN")

    # 4 Articulated Gothic Stabilizer Legs (splayed at +/-42 deg & +/-138 deg, flush at Z=0.0!)
    leg_angles = (math.radians(-42), math.radians(42), math.radians(138), math.radians(-138))
    for ang in leg_angles:
        dir_xy = Vector((math.sin(ang), -math.cos(ang), 0.0)).normalized()
        perp_xy = Vector((-dir_xy.y, dir_xy.x, 0.0))
        hip = dir_xy * 0.48 + Vector((0.0, 0.0, 0.62))
        knee = dir_xy * 0.94 + Vector((0.0, 0.0, 0.80))
        ankle = dir_xy * 1.14 + Vector((0.0, 0.0, 0.13))
        foot = dir_xy * 1.14 + Vector((0.0, 0.0, 0.04))
        # Hip drum + upper strut + knee drum
        add_cylinder(bm, hip - perp_xy * 0.09, hip + perp_xy * 0.09, 0.115, 0.115, 12, "GUNMETAL")
        add_cylinder(bm, hip, knee, 0.088, 0.078, 10, "ARMOR_SECONDARY")
        add_cylinder(bm, knee - perp_xy * 0.095, knee + perp_xy * 0.095, 0.105, 0.105, 12, "TRIM_METAL")
        # Lower strut + hydraulic piston + glowing violet conduit cable
        add_cylinder(bm, knee, ankle, 0.074, 0.062, 10, "GUNMETAL")
        add_cylinder(bm, hip - Vector((0.0, 0.0, 0.08)), knee - Vector((0.0, 0.0, 0.12)), 0.026, 0.026, 8, "SILVER_EDGE")
        cable = [hip - Vector((0.0, 0.0, 0.10)), (hip + knee) * 0.5 - Vector((0.0, 0.0, 0.24)), knee - Vector((0.0, 0.0, 0.15))]
        add_tube(bm, cable, 0.018, 6, "GLOW_ALT")
        # Beveled gothic shin armor shield outside knee -> ankle
        shin_c = (knee + ankle) * 0.5 + dir_xy * 0.09
        shin_yaw = math.atan2(dir_xy.y, dir_xy.x) - math.pi * 0.5
        shin_prof = [(0.0, 0.42), (0.125, 0.28), (0.145, -0.05), (0.092, -0.34), (0.0, -0.38),
                     (-0.092, -0.34), (-0.145, -0.05), (-0.125, 0.28)]
        add_prism_extrude(bm, [(x * 1.07, y * 1.04) for (x, y) in shin_prof], 0.044, shin_c - dir_xy * 0.008, "TRIM_METAL",
                          rot_euler=(math.pi * 0.5 + 0.28, 0.0, shin_yaw), bevel=0.008, segs=1)
        add_prism_extrude(bm, shin_prof, 0.054, shin_c, "ARMOR_MAIN",
                          rot_euler=(math.pi * 0.5 + 0.28, 0.0, shin_yaw), bevel=0.011, segs=2)
        add_prism_extrude(bm, [(0.0, 0.30), (0.022, 0.14), (0.018, -0.24), (-0.018, -0.24), (-0.022, 0.14)],
                          0.058, shin_c + dir_xy * 0.006, "TRIM_METAL",
                          rot_euler=(math.pi * 0.5 + 0.28, 0.0, shin_yaw), bevel=0.004, segs=1)
        add_spike(bm, knee + dir_xy * 0.12 + Vector((0.0, 0.0, 0.08)), dir_xy * 0.55 + Vector((0.0, 0.0, 0.85)),
                  0.036, 0.18, 4, "TRIM_METAL", segs=3)
        # Wide 3-toed anchor foot flush at Z=0.0
        add_cylinder(bm, foot, ankle, 0.11, 0.085, 10, "GUNMETAL")
        for ta in (-0.85, 0.0, 0.85):
            td = Matrix.Rotation(ta, 3, 'Z') @ dir_xy
            add_beveled_box(bm, Vector((foot.x, foot.y, 0.04)) + td * 0.12, (0.095, 0.16, 0.08),
                            "ARMOR_MAIN", rot_euler=(0.0, 0.0, math.atan2(td.y, td.x) - math.pi * 0.5),
                            taper_top=(0.75, 0.72), bevel=0.010, segs=1)

    # Turret Slew Gear Ring
    add_gear_ring(bm, Vector((0.0, 0.0, 0.84)), 0.34, 0.49, 0.11, 20, "TRIM_METAL")
    add_cylinder(bm, Vector((0.0, 0.0, 0.78)), Vector((0.0, 0.0, 0.96)), 0.42, 0.42, 16, "GUNMETAL")

    # Rotating Armored Gothic Turret Cupola
    add_beveled_box(bm, Vector((0.0, 0.05, 1.16)), (0.78, 0.94, 0.40), "ARMOR_MAIN", taper_top=(0.86, 0.88), bevel=0.030, segs=2)
    for s in (-1.0, 1.0):
        add_beveled_box(bm, Vector((s * 0.41, 0.02, 1.18)), (0.12, 0.66, 0.36), "ARMOR_SECONDARY", bevel=0.018, segs=1)
        add_beveled_box(bm, Vector((s * 0.45, 0.02, 1.18)), (0.06, 0.54, 0.28), "TRIM_METAL", bevel=0.010, segs=1)
        add_cylinder(bm, Vector((s * 0.44, -0.02, 1.32)), Vector((s * 0.50, -0.02, 1.32)), 0.095, 0.095, 12, "GUNMETAL")
        add_cylinder(bm, Vector((s * 0.48, -0.02, 1.32)), Vector((s * 0.51, -0.02, 1.32)), 0.048, 0.048, 10, "GLOW_ALT")
    # Recessed glowing violet power coil cylinder on front turret face
    add_cylinder(bm, Vector((-0.14, -0.40, 1.10)), Vector((0.14, -0.40, 1.10)), 0.088, 0.088, 14, "GLOW_ALT")
    for rx in (-0.09, 0.0, 0.09):
        add_torus_arc(bm, Vector((rx, -0.40, 1.10)), 0.095, 0.014, 0.012, 14, 6, "TRIM_METAL", rot_euler=(0.0, math.pi * 0.5, 0.0))
    # Rear cooling bustle + crimson vents
    add_beveled_box(bm, Vector((0.0, 0.48, 1.24)), (0.64, 0.26, 0.34), "ARMOR_SECONDARY", bevel=0.020, segs=1)
    add_beveled_box(bm, Vector((0.0, 0.61, 1.24)), (0.48, 0.04, 0.22), "SPECIAL_A", bevel=0.006, segs=1)

    # Radar Fin / Orbital Sensor Mast on rear-right cupola roof
    radar_c = Vector((0.28, 0.30, 1.62))
    add_cylinder(bm, Vector((0.28, 0.30, 1.34)), Vector((0.28, 0.30, 1.54)), 0.055, 0.042, 10, "GUNMETAL")
    fin_prof = [(-0.08, -0.14), (0.14, -0.04), (0.16, 0.20), (-0.04, 0.32), (-0.12, 0.12)]
    add_prism_extrude(bm, fin_prof, 0.042, radar_c, "ARMOR_MAIN", rot_euler=(math.pi * 0.5, 0.0, math.pi * 0.5 + 0.25), bevel=0.008, segs=1)
    add_prism_extrude(bm, [(x * 0.68, y * 0.68) for (x, y) in fin_prof], 0.048, radar_c + Vector((0.0, -0.01, 0.0)),
                      "SPECIAL_B", rot_euler=(math.pi * 0.5, 0.0, math.pi * 0.5 + 0.25), bevel=0.004, segs=1, planar_uv=True)
    add_sphere(bm, radar_c + Vector((0.0, -0.03, 0.28)), 0.028, "GLOW_MAIN", segs=10, rings=6)

    # QUAD-BARREL Elevated Flak/Orbital Cannons (2x2 tight array angled ~33 deg up-forward!)
    pivot = Vector((0.0, -0.04, 1.34))
    dir_c = Vector((0.0, -0.84, 0.54)).normalized()
    c_rot = dir_c.to_track_quat('Z', 'Y').to_euler()
    c_mat = c_rot.to_matrix()
    # Heavy cradle armor housing around quad breeches
    add_beveled_box(bm, pivot + dir_c * 0.02, (0.56, 0.44, 0.48), "ARMOR_MAIN", rot_euler=c_rot, bevel=0.024, segs=2)
    # Coaxial top optical rangefinder pod
    up_c = (c_mat @ Vector((0.0, 1.0, 0.0))).normalized()
    right_c = (c_mat @ Vector((1.0, 0.0, 0.0))).normalized()
    add_beveled_box(bm, pivot + up_c * 0.26 + dir_c * 0.14, (0.14, 0.11, 0.28), "GUNMETAL", rot_euler=c_rot, bevel=0.010, segs=1)
    add_cylinder(bm, pivot + up_c * 0.26 + dir_c * 0.27, pivot + up_c * 0.26 + dir_c * 0.30, 0.038, 0.034, 10, "GLOW_ALT")

    for sx in (-1.0, 1.0):
        for sz_l in (-1.0, 1.0):
            b0 = pivot + right_c * (sx * 0.15) + up_c * (sz_l * 0.115) + dir_c * 0.12
            b1 = b0 + dir_c * 0.34
            b2 = b0 + dir_c * 0.72
            b3 = b0 + dir_c * 0.90
            # Heavy breech sleeve -> glowing crimson plasma cooling coil -> barrel -> slotted muzzle brake
            add_cylinder(bm, b0, b1, 0.072, 0.068, 12, "GUNMETAL")
            add_cylinder(bm, b1, b2, 0.056, 0.054, 12, "GLOW_MAIN")
            for k in range(3):
                rp = b1 + dir_c * ((k + 0.5) / 3.0 * 0.38)
                add_torus_arc(bm, rp, 0.064, 0.012, 0.012, 12, 5, "TRIM_METAL", rot_euler=c_rot)
            add_cylinder(bm, b2, b3, 0.052, 0.048, 12, "ARMOR_SECONDARY")
            add_muzzle_brake(bm, b3, dir_c, 0.052, 0.16, sides=10, outer_zone="GUNMETAL", trim_zone="TRIM_METAL", glow_zone="GLOW_MAIN")


# ---------------------------------------------------------------------------
# Unit 4: archon_cosmic_wraith_fighter — Archon T3 Stealth Scythe-Fighter (H=2.20m)
# ---------------------------------------------------------------------------

def build_archon_cosmic_wraith_fighter(bm: bmesh.types.BMesh):
    # Forward = -Y. Proportions tuned for FitToHeight: H≈1.82m, L≈3.24m, W≈2.92m!
    stations = [
        (-1.64, 0.020, 0.016, 0.02),
        (-1.42, 0.085, 0.058, 0.03),
        (-1.14, 0.165, 0.110, 0.05),
        (-0.80, 0.250, 0.168, 0.08),
        (-0.42, 0.320, 0.205, 0.11),
        ( 0.02, 0.365, 0.228, 0.12),
        ( 0.44, 0.395, 0.232, 0.11),
        ( 0.80, 0.375, 0.212, 0.10),
        ( 1.08, 0.325, 0.182, 0.09),
        ( 1.28, 0.250, 0.140, 0.08),
    ]
    rings = [make_ellipse_ring(Vector((0.0, y, z)), rx, ry, 24, front_pinch=0.38, sq_power=0.70)
             for (y, rx, ry, z) in stations]
    add_loft(bm, rings, "ARMOR_MAIN", smooth=True)
    # Armored raised dorsal spine ridge + sensor fin
    add_beveled_box(bm, Vector((0.0, -1.04, 0.195)), (0.048, 0.92, 0.065), "TRIM_METAL",
                    rot_euler=(-0.11, 0.0, 0.0), taper_top=(0.50, 0.85), bevel=0.008, segs=2)
    add_beveled_box(bm, Vector((0.0, 0.48, 0.32)), (0.14, 0.92, 0.09), "ARMOR_SECONDARY", taper_top=(0.68, 0.92), bevel=0.014, segs=2)
    for ry in (0.18, 0.38, 0.58, 0.78):
        add_beveled_box(bm, Vector((0.0, ry, 0.365)), (0.12, 0.06, 0.04), "TRIM_METAL", bevel=0.006, segs=1)
    # Sleek faceted stealth canopy + 3D bronze mullion frame bars!
    can_rings = [
        make_ellipse_ring(Vector((0.0, -0.96, 0.18)), 0.042, 0.036, 16, sq_power=0.65),
        make_ellipse_ring(Vector((0.0, -0.74, 0.27)), 0.115, 0.092, 16, sq_power=0.65),
        make_ellipse_ring(Vector((0.0, -0.46, 0.33)), 0.155, 0.122, 16, sq_power=0.65),
        make_ellipse_ring(Vector((0.0, -0.18, 0.34)), 0.145, 0.108, 16, sq_power=0.68),
        make_ellipse_ring(Vector((0.0,  0.06, 0.29)), 0.085, 0.048, 16, sq_power=0.72),
    ]
    add_loft(bm, can_rings, "SPECIAL_A", smooth=True)
    for cy_bar, cw, ch in ((-0.74, 0.122, 0.098), (-0.46, 0.162, 0.128), (-0.18, 0.152, 0.115)):
        add_torus_arc(bm, Vector((0.0, cy_bar, 0.28 + (cw - 0.12) * 0.5)), cw, 0.014, 0.015, 16, 6,
                      "TRIM_METAL", rot_euler=(math.pi * 0.5, 0.0, 0.0), arc_start=0.0, arc_end=math.pi)
    add_tube(bm, [Vector((0.0, -0.96, 0.20)), Vector((0.0, -0.68, 0.37)), Vector((0.0, -0.34, 0.45)), Vector((0.0, 0.05, 0.34))],
             0.016, 8, "TRIM_METAL")

    # Deep Ventral Stealth Keel Blade + underbelly plasma rail
    keel_prof = [(-0.82, 0.04), (0.98, 0.04), (1.16, -0.34), (0.58, -0.48), (-0.28, -0.28)]
    add_prism_extrude(bm, keel_prof, 0.060, Vector((0.0, 0.02, -0.14)), "ARMOR_MAIN",
                      rot_euler=(math.pi * 0.5, 0.0, math.pi * 0.5), bevel=0.012, segs=2)
    add_prism_extrude(bm, [(x * 0.72, y * 0.72) for (x, y) in keel_prof], 0.068, Vector((0.0, 0.02, -0.18)),
                      "TRIM_METAL", rot_euler=(math.pi * 0.5, 0.0, math.pi * 0.5), bevel=0.006, segs=1)
    add_cylinder(bm, Vector((0.0, -0.92, -0.09)), Vector((0.0, 0.46, -0.09)), 0.028, 0.028, 10, "GUNMETAL")

    for s in (-1.0, 1.0):
        # Iconic twin forward-swept inner blade-prongs flanking needle prow
        prong = [(0.15, -1.56), (0.31, -1.04), (0.42, -0.62), (0.48, -0.16), (0.30, 0.18), (0.20, -0.62)]
        prong_s = [(s * x, y) for (x, y) in (prong if s > 0 else list(reversed(prong)))]
        add_prism_extrude(bm, prong_s, 0.088, Vector((0.0, 0.0, 0.08)), "ARMOR_MAIN", bevel=0.018, segs=2, taper_z=0.68)
        prong_trim = [(0.15, -1.56), (0.25, -1.16), (0.37, -0.78), (0.47, -0.22), (0.40, -0.22), (0.30, -0.74)]
        pt_s = [(s * x, y) for (x, y) in (prong_trim if s > 0 else list(reversed(prong_trim)))]
        add_prism_extrude(bm, pt_s, 0.095, Vector((0.0, 0.0, 0.084)), "TRIM_METAL", bevel=0.008, segs=1)
        # Inner glowing violet conduit slit + forward autocannon
        add_cylinder(bm, Vector((s * 0.20, -0.52, 0.08)), Vector((s * 0.20, -1.28, 0.08)), 0.028, 0.022, 12, "GUNMETAL")
        add_torus_arc(bm, Vector((s * 0.20, -0.96, 0.08)), 0.030, 0.007, 0.008, 12, 5, "TRIM_METAL", rot_euler=(math.pi * 0.5, 0.0, 0.0))
        add_cylinder(bm, Vector((s * 0.20, -1.28, 0.08)), Vector((s * 0.20, -1.32, 0.08)), 0.018, 0.014, 10, "GLOW_MAIN")

        # Wide GRACEFUL FORWARD-SWEPT CRESCENT SCYTHE WINGS!
        wing = [(0.34, -0.14), (0.76, -0.16), (1.12, -0.34), (1.42, -0.78), (1.44, -0.54),
                (1.26, -0.02), (1.16, 0.50), (0.94, 0.80), (0.44, 0.88), (0.34, 0.28)]
        wing_s = [(s * x, y) for (x, y) in (wing if s > 0 else list(reversed(wing)))]
        add_prism_extrude(bm, wing_s, 0.074, Vector((0.0, 0.0, 0.07)), "ARMOR_MAIN",
                          rot_euler=(0.0, -s * 0.07, 0.0), bevel=0.016, segs=2, taper_z=0.66)
        # Sculpted bronze outer scythe edge blade + raised armor wing ribs
        scythe_trim = [(0.74, -0.17), (1.12, -0.36), (1.42, -0.78), (1.44, -0.54), (1.28, -0.18), (1.06, -0.18)]
        st_s = [(s * x, y) for (x, y) in (scythe_trim if s > 0 else list(reversed(scythe_trim)))]
        add_prism_extrude(bm, st_s, 0.082, Vector((0.0, 0.0, 0.073)), "TRIM_METAL",
                          rot_euler=(0.0, -s * 0.07, 0.0), bevel=0.008, segs=2)
        for rx, ry0, ry1 in ((0.64, -0.06, 0.72), (0.90, -0.10, 0.64)):
            add_beveled_box(bm, Vector((s * rx, (ry0 + ry1) * 0.5, 0.11)), (0.045, ry1 - ry0, 0.045),
                            "ARMOR_SECONDARY", rot_euler=(0.0, -s * 0.07, 0.0), bevel=0.008, segs=1)
        add_tube(bm, [Vector((s * 0.52, -0.14, 0.08)), Vector((s * 0.94, -0.26, 0.10)), Vector((s * 1.28, -0.58, 0.12))],
                 [0.016, 0.014, 0.008], 8, "GLOW_MAIN")
        # Underslung heavy wing plasma cannon pod + cooling rings
        add_cylinder(bm, Vector((s * 0.86, 0.30, -0.04)), Vector((s * 0.86, -0.66, -0.04)), 0.042, 0.032, 14, "GUNMETAL")
        for ry in (0.06, -0.22, -0.46):
            add_torus_arc(bm, Vector((s * 0.86, ry, -0.04)), 0.040, 0.008, 0.009, 14, 5, "TRIM_METAL", rot_euler=(math.pi * 0.5, 0.0, 0.0))
        add_cylinder(bm, Vector((s * 0.86, -0.66, -0.04)), Vector((s * 0.86, -0.71, -0.04)), 0.022, 0.016, 10, "GLOW_ALT")
        # Trailing-edge micro-maneuvering spur
        add_spike(bm, Vector((s * 1.04, 0.62, 0.04)), Vector((s * 0.35, 0.92, -0.10)), 0.036, 0.32, 6, "TRIM_METAL", segs=3)

        # Dorsal intake pod with glowing violet-magenta louvered slits (SPECIAL_B) + side gill vents
        add_beveled_box(bm, Vector((s * 0.37, 0.32, 0.26)), (0.25, 0.72, 0.19), "ARMOR_SECONDARY",
                        taper_top=(0.82, 0.90), bevel=0.018, segs=2)
        add_beveled_box(bm, Vector((s * 0.37, -0.03, 0.26)), (0.19, 0.045, 0.13), "SPECIAL_B", bevel=0.006, segs=1)
        add_beveled_box(bm, Vector((s * 0.37, -0.04, 0.34)), (0.22, 0.065, 0.036), "TRIM_METAL", bevel=0.006, segs=1)
        add_beveled_box(bm, Vector((s * 0.50, 0.34, 0.25)), (0.04, 0.34, 0.09), "SPECIAL_B", bevel=0.005, segs=1)
        # Ribbed dorsal reactor conduit along engine spine
        add_tube(bm, [Vector((s * 0.22, 0.04, 0.28)), Vector((s * 0.25, 0.36, 0.27)), Vector((s * 0.27, 0.72, 0.24))],
                 0.048, 12, "GUNMETAL", rib_amp=0.14)
        for ry in (0.16, 0.36, 0.56):
            add_torus_arc(bm, Vector((s * 0.245, ry, 0.27)), 0.052, 0.009, 0.010, 12, 6, "TRIM_METAL", rot_euler=(math.pi * 0.5, 0.0, 0.0))

        # Twin SWEPT GOTHIC CANTED TAIL FINS (wider, fiercer, beveled bronze border!)
        fin_prof = [(0.12, 0.02), (0.98, 0.02), (1.30, 0.86), (1.06, 0.90), (0.72, 0.66), (0.38, 0.28)]
        add_prism_extrude(bm, fin_prof, 0.052, Vector((s * 0.44, 0.14, 0.24)), "ARMOR_MAIN",
                          rot_euler=(math.pi * 0.5, s * 0.32, math.pi * 0.5), bevel=0.012, segs=2)
        add_prism_extrude(bm, [(0.80, 0.14), (0.98, 0.02), (1.30, 0.86), (1.16, 0.86)],
                          0.058, Vector((s * 0.445, 0.14, 0.245)), "TRIM_METAL",
                          rot_euler=(math.pi * 0.5, s * 0.32, math.pi * 0.5), bevel=0.006, segs=1)
        add_tube(bm, [Vector((s * 0.44, 0.46, 0.38)), Vector((s * 0.66, 1.18, 0.96))], [0.014, 0.008], 8, "GLOW_MAIN")

        # Twin RECESSED REAR THRUSTER NOZZLES w/ 8 articulated obsidian petals!
        noz_c = Vector((s * 0.32, 0.96, 0.12))
        add_cylinder(bm, noz_c - Vector((0.0, 0.18, 0.0)), noz_c + Vector((0.0, 0.34, 0.0)), 0.178, 0.158, 20, "ARMOR_SECONDARY", cap_top=False)
        add_torus_arc(bm, noz_c + Vector((0.0, 0.32, 0.0)), 0.148, 0.022, 0.022, 20, 6, "TRIM_METAL", rot_euler=(math.pi * 0.5, 0.0, 0.0))
        add_cylinder(bm, noz_c + Vector((0.0, 0.12, 0.0)), noz_c + Vector((0.0, 0.28, 0.0)), 0.125, 0.115, 16, "GLOW_MAIN")
        add_cylinder(bm, noz_c + Vector((0.0, 0.26, 0.0)), noz_c + Vector((0.0, 0.33, 0.0)), 0.125, 0.140, 16, "DARK_RECESS", cap_bottom=False, cap_top=False)
        for k in range(8):
            ang = k * (math.tau / 8.0)
            pc = noz_c + Vector((math.cos(ang) * 0.155, 0.35, math.sin(ang) * 0.155))
            add_beveled_box(bm, pc, (0.045, 0.10, 0.022), "GUNMETAL", rot_euler=(0.0, ang, 0.0), bevel=0.004, segs=1)

        # Ventral canted winglet stabilizers
        vfin_prof = [(0.12, 0.0), (0.86, 0.0), (1.08, -0.44), (0.58, -0.34)]
        add_prism_extrude(bm, vfin_prof, 0.044, Vector((s * 0.36, 0.08, 0.0)), "ARMOR_SECONDARY",
                          rot_euler=(math.pi * 0.5, -s * 0.42, math.pi * 0.5), bevel=0.008, segs=2)


# ---------------------------------------------------------------------------
# Unit 5: archon_cosmic_harpoon_corvette — Archon T3 Gravity-Harpoon Corvette (H=2.80m)
# ---------------------------------------------------------------------------

def build_archon_cosmic_harpoon_corvette(bm: bmesh.types.BMesh):
    # Forward = -Y. Proportions: raw H≈2.56m, L≈4.46m, W≈2.52m -> scaled cleanly to H=2.80m!
    hull_stations = [
        (-1.48, 0.22, 0.30, 0.02),
        (-1.02, 0.40, 0.44, 0.04),
        (-0.24, 0.49, 0.47, 0.06),
        ( 0.65, 0.55, 0.47, 0.08),
        ( 1.38, 0.50, 0.41, 0.10),
        ( 1.88, 0.36, 0.29, 0.12),
    ]
    h_rings = [make_ellipse_ring(Vector((0.0, y, z)), rx, ry, 20, sq_power=0.62)
               for (y, rx, ry, z) in hull_stations]
    add_loft(bm, h_rings, "SPECIAL_B", smooth=False)
    # Armored sloped upper foredeck spine + gothic deck rib arches + reactor bays (SPECIAL_A)
    add_beveled_box(bm, Vector((0.0, -0.32, 0.46)), (0.70, 2.02, 0.20), "ARMOR_MAIN", taper_top=(0.82, 0.96), bevel=0.028, segs=1)
    add_beveled_box(bm, Vector((0.0, -0.32, 0.56)), (0.18, 1.94, 0.06), "TRIM_METAL", bevel=0.010, segs=1)
    for ry_idx in range(6):
        yy = -1.16 + ry_idx * 0.32
        add_beveled_box(bm, Vector((0.0, yy, 0.50)), (0.78, 0.08, 0.14), "ARMOR_SECONDARY", bevel=0.010, segs=1)
        for s in (-1.0, 1.0):
            add_beveled_box(bm, Vector((s * 0.40, yy, 0.24)), (0.14, 0.18, 0.46), "ARMOR_MAIN", bevel=0.016, segs=1)
            add_beveled_box(bm, Vector((s * 0.45, yy + 0.14, 0.08)), (0.06, 0.15, 0.28), "SPECIAL_A", bevel=0.008, segs=1)
            add_spike(bm, Vector((s * 0.35, yy, 0.56)), Vector((s * 0.25, 0.0, 0.95)), 0.036, 0.16, 4, "TRIM_METAL", segs=3)
            add_beveled_box(bm, Vector((s * 0.47, yy, 0.38)), (0.04, 0.09, 0.05), "TRIM_METAL", bevel=0.006, segs=1)
    # Sculpted armored gothic bow ram shield + ventral keel (sleeker taper!)
    prow_prof = [(-1.68, 0.36), (-0.72, 0.36), (-0.54, -0.58), (-1.42, -0.78), (-1.78, -0.44)]
    add_prism_extrude(bm, prow_prof, 0.30, Vector((0.0, 0.0, 0.02)), "ARMOR_MAIN",
                      rot_euler=(math.pi * 0.5, 0.0, math.pi * 0.5), bevel=0.028, segs=1, taper_z=0.78)
    add_prism_extrude(bm, [(-1.74, -0.44), (-1.42, -0.78), (-0.98, -0.70), (-1.06, -0.58), (-1.38, -0.66), (-1.62, -0.38)],
                      0.34, Vector((0.0, 0.0, 0.02)), "TRIM_METAL",
                      rot_euler=(math.pi * 0.5, 0.0, math.pi * 0.5), bevel=0.012, segs=1)
    keel_a = [(0.12, -0.18), (1.35, -0.16), (0.88, -0.82), (0.34, -0.64)]
    add_prism_extrude(bm, keel_a, 0.13, Vector((0.0, 0.0, -0.02)), "ARMOR_MAIN",
                      rot_euler=(math.pi * 0.5, 0.0, math.pi * 0.5), bevel=0.018, segs=1)

    # TWIN JAGGED PROW GRAVITY-HARPOON EMITTER PRONGS + Glowing Singularity Core!
    core_c = Vector((0.0, -1.62, 0.04))
    add_cylinder(bm, Vector((0.0, -1.32, 0.04)), Vector((0.0, -1.72, 0.04)), 0.25, 0.21, 16, "GUNMETAL")
    add_gear_ring(bm, Vector((0.0, -1.68, 0.04)), 0.16, 0.27, 0.09, 12, "TRIM_METAL", rot_euler=(math.pi * 0.5, 0.0, 0.0))
    add_sphere(bm, core_c - Vector((0.0, 0.10, 0.0)), (0.14, 0.11, 0.14), "GLOW_MAIN", segs=14, rings=10)
    add_torus_arc(bm, core_c - Vector((0.0, 0.18, 0.0)), 0.165, 0.016, 0.016, 16, 4, "GLOW_ALT", rot_euler=(math.pi * 0.5, 0.0, 0.0))
    for s in (-1.0, 1.0):
        prong_pts = [
            Vector((s * 0.25, -1.44, 0.06)),
            Vector((s * 0.44, -1.78, 0.10)),
            Vector((s * 0.36, -2.14, 0.06)),
            Vector((s * 0.15, -2.40, 0.04)),
        ]
        add_tube(bm, prong_pts, [0.096, 0.080, 0.052, 0.014], 6, "ARMOR_MAIN", smooth=False)
        add_tube(bm, [p + Vector((-s * 0.028, 0.0, 0.0)) for p in prong_pts[:3]] + [prong_pts[3]],
                 [0.024, 0.020, 0.014, 0.006], 5, "GLOW_MAIN", smooth=False)
        add_spike(bm, Vector((s * 0.36, -2.06, 0.06)), Vector((-s * 0.65, 0.68, 0.0)), 0.048, 0.26, 4, "TRIM_METAL", segs=3)
        add_spike(bm, Vector((s * 0.42, -1.74, 0.10)), Vector((s * 0.72, 0.52, 0.22)), 0.036, 0.19, 4, "ARMOR_SECONDARY", segs=3)
    for sz in (-1.0, 1.0):
        add_spike(bm, Vector((0.0, -1.56, 0.04 + sz * 0.24)), Vector((0.0, -0.92, -sz * 0.26)),
                  0.068, 0.66, 6, "ARMOR_SECONDARY", curve=Vector((0.0, 0.0, -sz * 0.16)), segs=4)
    add_spike(bm, Vector((0.0, -1.74, 0.04)), Vector((0.0, -1.0, 0.0)), 0.044, 0.58, 6, "BLADE", segs=4)

    # Dorsal ROTATING-STYLE SENSOR / RADAR RING
    rad_c = Vector((0.0, -0.32, 1.06))
    add_cylinder(bm, Vector((0.0, -0.32, 0.52)), Vector((0.0, -0.32, 0.98)), 0.115, 0.075, 12, "GUNMETAL")
    add_torus_arc(bm, Vector((0.0, -0.32, 0.74)), 0.125, 0.022, 0.024, 12, 4, "TRIM_METAL")
    add_gear_ring(bm, rad_c, 0.39, 0.47, 0.075, 12, "ARMOR_MAIN", rot_euler=(0.14, 0.0, 0.0))
    add_torus_arc(bm, rad_c, 0.43, 0.026, 0.024, 20, 4, "TRIM_METAL", rot_euler=(0.14, 0.0, 0.0), rect_power=0.6)
    add_torus_arc(bm, rad_c, 0.36, 0.016, 0.016, 20, 4, "GLOW_ALT", rot_euler=(0.14, 0.0, 0.0))
    for k in range(4):
        ang = k * math.pi * 0.5 + math.pi * 0.25
        v_end = rad_c + Euler((0.14, 0.0, 0.0), "XYZ").to_matrix() @ Vector((math.cos(ang) * 0.43, math.sin(ang) * 0.43, 0.0))
        add_cylinder(bm, rad_c, v_end, 0.024, 0.018, 6, "ARMOR_SECONDARY")
    add_spike(bm, rad_c, Vector((0.0, 0.0, 1.0)), 0.048, 0.36, 6, "TRIM_METAL", segs=3)
    add_sphere(bm, rad_c + Vector((0.0, 0.0, 0.02)), 0.072, "GLOW_ALT", segs=12, rings=8)

    # Tiered Gothic Bridge Cathedral Superstructure, Flying Buttresses & Spires
    add_beveled_box(bm, Vector((0.0, 0.92, 0.68)), (0.76, 0.98, 0.42), "SPECIAL_B", taper_top=(0.82, 0.88), bevel=0.024, segs=1)
    add_beveled_box(bm, Vector((0.0, 0.96, 1.02)), (0.56, 0.72, 0.30), "ARMOR_MAIN", taper_top=(0.84, 0.86), bevel=0.020, segs=1)
    add_beveled_box(bm, Vector((0.0, 0.59, 1.04)), (0.44, 0.04, 0.075), "GLOW_MAIN", bevel=0.004, segs=1)
    add_beveled_box(bm, Vector((0.0, 0.96, 1.24)), (0.40, 0.52, 0.16), "TRIM_METAL", bevel=0.014, segs=1)
    add_spike(bm, Vector((0.0, 0.98, 1.30)), Vector((0.0, 0.04, 1.0)), 0.075, 0.50, 6, "ARMOR_MAIN", segs=4)
    add_sphere(bm, Vector((0.0, 1.00, 1.80)), 0.032, "GLOW_MAIN", segs=8, rings=6)
    for s in (-1.0, 1.0):
        add_spike(bm, Vector((s * 0.22, 1.12, 1.18)), Vector((s * 0.05, 0.04, 1.0)), 0.052, 0.42, 6, "TRIM_METAL", segs=3)
        add_spike(bm, Vector((s * 0.28, 0.76, 0.90)), Vector((s * 0.06, 0.0, 1.0)), 0.044, 0.32, 4, "ARMOR_SECONDARY", segs=3)
        for by in (0.76, 1.04, 1.26):
            add_tube(bm, [Vector((s * 0.44, by, 0.52)), Vector((s * 0.36, by, 0.84)), Vector((s * 0.24, by, 1.08))],
                     [0.032, 0.026, 0.020], 6, "ARMOR_MAIN")
    for s in (-1.0, 1.0):
        tc = Vector((s * 0.26, 0.24, 0.62))
        add_beveled_box(bm, tc, (0.18, 0.22, 0.12), "ARMOR_MAIN", bevel=0.012, segs=1)
        add_cylinder(bm, tc + Vector((0.0, -0.08, 0.02)), tc + Vector((0.0, -0.44, 0.06)), 0.024, 0.018, 8, "GUNMETAL")

    # Flanking Heavy Weapon Sponsons + Curved Gothic Rib Arches & Radiator Fins
    for s in (-1.0, 1.0):
        add_beveled_box(bm, Vector((s * 0.78, 0.90, 0.20)), (0.68, 0.74, 0.26), "ARMOR_MAIN", bevel=0.022, segs=1)
        for ay in (0.72, 0.90, 1.08):
            add_torus_arc(bm, Vector((s * 0.72, ay, -0.04)), 0.26, 0.034, 0.044, 10, 4, "TRIM_METAL",
                          rot_euler=(0.0, math.pi * 0.5, 0.0), arc_start=0.0, arc_end=math.pi)
        add_cylinder(bm, Vector((s * 0.62, 0.62, 0.36)), Vector((s * 0.62, 1.32, 0.36)), 0.086, 0.086, 12, "GLOW_ALT")
        for ry in (0.72, 0.89, 1.06, 1.23):
            add_torus_arc(bm, Vector((s * 0.62, ry, 0.36)), 0.094, 0.016, 0.014, 12, 4, "TRIM_METAL", rot_euler=(math.pi * 0.5, 0.0, 0.0))
        pod_c = Vector((s * 1.14, 0.92, 0.22))
        add_beveled_box(bm, pod_c, (0.28, 0.86, 0.36), "ARMOR_SECONDARY", bevel=0.022, segs=1)
        add_beveled_box(bm, pod_c + Vector((s * 0.145, 0.0, 0.0)), (0.04, 0.42, 0.12), "GLOW_ALT", bevel=0.006, segs=1)
        for sz in (-0.08, 0.08):
            add_cylinder(bm, pod_c + Vector((0.0, -0.36, sz)), pod_c + Vector((0.0, -0.96, sz)), 0.036, 0.028, 10, "GUNMETAL")
            add_torus_arc(bm, pod_c + Vector((0.0, -0.62, sz)), 0.038, 0.009, 0.010, 10, 4, "TRIM_METAL", rot_euler=(math.pi * 0.5, 0.0, 0.0))
            add_cylinder(bm, pod_c + Vector((0.0, -0.96, sz)), pod_c + Vector((0.0, -1.00, sz)), 0.024, 0.018, 8, "GLOW_MAIN")
        add_spike(bm, pod_c + Vector((0.0, 0.38, 0.14)), Vector((s * 0.25, 0.55, 0.8)), 0.038, 0.24, 4, "TRIM_METAL", segs=3)

    # Recessed 5-Thruster Rear Cluster w/ outer armor petals
    add_cylinder(bm, Vector((0.0, 1.62, 0.12)), Vector((0.0, 1.98, 0.12)), 0.24, 0.21, 16, "ARMOR_SECONDARY", cap_top=False)
    add_cylinder(bm, Vector((0.0, 1.82, 0.12)), Vector((0.0, 1.94, 0.12)), 0.165, 0.155, 14, "GLOW_MAIN")
    add_torus_arc(bm, Vector((0.0, 1.96, 0.12)), 0.21, 0.026, 0.028, 14, 4, "TRIM_METAL", rot_euler=(math.pi * 0.5, 0.0, 0.0))
    for k in range(8):
        ang = k * (math.tau / 8.0)
        pc = Vector((math.cos(ang) * 0.22, 1.97, 0.12 + math.sin(ang) * 0.22))
        add_beveled_box(bm, pc, (0.055, 0.12, 0.025), "GUNMETAL", rot_euler=(0.0, ang, 0.0), bevel=0.004, segs=1)
    for sx in (-1.0, 1.0):
        for sz in (-1.0, 1.0):
            nc = Vector((sx * 0.32, 1.72, 0.12 + sz * 0.20))
            add_cylinder(bm, nc - Vector((0.0, 0.18, 0.0)), nc + Vector((0.0, 0.20, 0.0)), 0.115, 0.105, 12, "GUNMETAL", cap_top=False)
            add_torus_arc(bm, nc + Vector((0.0, 0.19, 0.0)), 0.108, 0.015, 0.015, 10, 4, "TRIM_METAL", rot_euler=(math.pi * 0.5, 0.0, 0.0))
            add_cylinder(bm, nc + Vector((0.0, 0.08, 0.0)), nc + Vector((0.0, 0.18, 0.0)), 0.082, 0.072, 10, "GLOW_ALT")


# ---------------------------------------------------------------------------
# Unit 6: archon_air_siphon_frigate — Archon T2 Siphon Support Frigate (H=2.35m)
# ---------------------------------------------------------------------------

def build_archon_air_siphon_frigate(bm: bmesh.types.BMesh):
    # Forward = -Y. Proportions: raw H≈2.20m, L≈3.82m, W≈2.34m -> scaled cleanly to H=2.35m!
    # Sleek sculpted central gothic prow + armored keel spine
    prow_stations = [
        (-1.86, 0.035, 0.06, 0.02),
        (-1.54, 0.16,  0.19, 0.04),
        (-1.18, 0.27,  0.27, 0.06),
        (-0.80, 0.30,  0.28, 0.07),
    ]
    add_loft(bm, [make_ellipse_ring(Vector((0.0, y, z)), rx, ry, 18, front_pinch=0.35, sq_power=0.72)
                  for (y, rx, ry, z) in prow_stations], "ARMOR_MAIN", smooth=True)
    # Bifurcated swept gothic bow cheek armor blades (sculpted diamond cross-section, zero vertical paddles!)
    for s in (-1.0, 1.0):
        cheek_rings = [
            make_ellipse_ring(Vector((s * 0.07, -1.94, 0.02)), 0.015, 0.04, 10, sq_power=0.65),
            make_ellipse_ring(Vector((s * 0.22, -1.56, 0.04)), 0.075, 0.21, 10, sq_power=0.58),
            make_ellipse_ring(Vector((s * 0.38, -1.16, 0.05)), 0.115, 0.29, 10, sq_power=0.58),
            make_ellipse_ring(Vector((s * 0.44, -0.78, 0.06)), 0.125, 0.28, 10, sq_power=0.60),
        ]
        add_loft(bm, cheek_rings, "ARMOR_MAIN", smooth=True)
        # Sleek raised antique bronze trim rib along outer cheek crest
        add_tube(bm, [Vector((s * 0.08, -1.92, 0.03)), Vector((s * 0.26, -1.52, 0.07)),
                      Vector((s * 0.44, -1.12, 0.08)), Vector((s * 0.52, -0.76, 0.08))],
                 [0.016, 0.026, 0.028, 0.022], 8, "TRIM_METAL")
        add_tube(bm, [Vector((s * 0.08, -1.90, -0.02)), Vector((s * 0.24, -1.48, -0.14)),
                      Vector((s * 0.38, -1.04, -0.18)), Vector((s * 0.46, -0.78, -0.16))],
                 [0.014, 0.022, 0.024, 0.020], 8, "TRIM_METAL")
        # Glowing violet siphon intake conduit coil nestled inside lower bow cheek
        add_cylinder(bm, Vector((s * 0.26, -1.48, -0.14)), Vector((s * 0.34, -0.84, -0.14)), 0.058, 0.058, 14, "GLOW_ALT")
        for ry in (-1.34, -1.14, -0.96):
            add_torus_arc(bm, Vector((s * 0.28 + (ry + 1.34) * s * 0.12, ry, -0.14)), 0.064, 0.010, 0.010, 12, 6,
                          "TRIM_METAL", rot_euler=(math.pi * 0.5, 0.0, 0.0))
        # Swept lower bow ram prongs
        add_spike(bm, Vector((s * 0.19, -1.32, -0.20)), Vector((s * 0.08, -0.94, -0.28)), 0.055, 0.58, 6, "ARMOR_SECONDARY", segs=4)
    # Central prow spire & recessed violet emitter lens
    add_spike(bm, Vector((0.0, -1.04, 0.32)), Vector((0.0, -0.08, 1.0)), 0.048, 0.32, 8, "TRIM_METAL", segs=4)
    add_cylinder(bm, Vector((0.0, -1.58, 0.02)), Vector((0.0, -1.78, 0.02)), 0.085, 0.068, 14, "GLOW_ALT")
    add_torus_arc(bm, Vector((0.0, -1.72, 0.02)), 0.095, 0.018, 0.018, 16, 6, "TRIM_METAL", rot_euler=(math.pi * 0.5, 0.0, 0.0))

    # OPEN-RIBBED CENTRAL SIPHON SPINE + CRYSTAL CORE (connecting bow -0.78 -> stern +0.52)
    add_cylinder(bm, Vector((0.0, -0.80, 0.06)), Vector((0.0, 0.54, 0.06)), 0.105, 0.105, 14, "GUNMETAL")
    # Faceted double-ended central glowing violet-magenta crystal core
    add_prism_extrude(bm, [(0.0, 0.54), (0.17, 0.0), (0.0, -0.54), (-0.17, 0.0)], 0.20,
                      Vector((0.0, -0.13, 0.06)), "GLOW_ALT", rot_euler=(0.0, math.pi * 0.25, 0.0), bevel=0.028, segs=2)
    # 5 Gothic Circular Cage Ribs enclosing central spine
    for ry in (-0.64, -0.38, -0.12, 0.14, 0.38):
        add_torus_arc(bm, Vector((0.0, ry, 0.06)), 0.34, 0.030, 0.038, 16, 4, "ARMOR_MAIN", rot_euler=(math.pi * 0.5, 0.0, 0.0))
        add_torus_arc(bm, Vector((0.0, ry, 0.06)), 0.355, 0.013, 0.016, 16, 4, "TRIM_METAL", rot_euler=(math.pi * 0.5, 0.0, 0.0))
        for k in range(4):
            ang = k * math.pi * 0.5 + math.pi * 0.25
            base = Vector((math.cos(ang) * 0.34, ry, 0.06 + math.sin(ang) * 0.34))
            add_spike(bm, base, Vector((math.cos(ang), 0.0, math.sin(ang))), 0.022, 0.13, 4, "TRIM_METAL", segs=3)

    # PAIR OF GLOWING GLASS-RIBBED VIOLET-EMERALD SIPHON CONTAINMENT TANKS on flanks!
    for s in (-1.0, 1.0):
        ty0, ty1 = -0.66, 0.44
        tcx, tcz = s * 0.55, 0.08
        for ty in (ty0, ty1):
            add_cylinder(bm, Vector((s * 0.26, ty, 0.08)), Vector((tcx, ty, tcz)), 0.072, 0.072, 10, "GUNMETAL")
            add_torus_arc(bm, Vector((s * 0.40, ty, 0.08)), 0.085, 0.014, 0.014, 10, 4, "TRIM_METAL", rot_euler=(0.0, math.pi * 0.5, 0.0))
        add_cylinder(bm, Vector((tcx, ty0 + 0.04, tcz)), Vector((tcx, ty1 - 0.04, tcz)), 0.195, 0.195, 18, "SPECIAL_A")
        add_cylinder(bm, Vector((tcx, ty0 - 0.06, tcz)), Vector((tcx, ty0 + 0.09, tcz)), 0.228, 0.215, 14, "ARMOR_MAIN")
        add_cylinder(bm, Vector((tcx, ty1 - 0.09, tcz)), Vector((tcx, ty1 + 0.06, tcz)), 0.215, 0.228, 14, "ARMOR_MAIN")
        add_torus_arc(bm, Vector((tcx, ty0 + 0.09, tcz)), 0.222, 0.018, 0.016, 14, 4, "TRIM_METAL", rot_euler=(math.pi * 0.5, 0.0, 0.0))
        add_torus_arc(bm, Vector((tcx, ty1 - 0.09, tcz)), 0.222, 0.018, 0.016, 14, 4, "TRIM_METAL", rot_euler=(math.pi * 0.5, 0.0, 0.0))
        for ry in (-0.44, -0.22, 0.0, 0.22):
            add_torus_arc(bm, Vector((tcx, ry, tcz)), 0.214, 0.017, 0.018, 14, 4, "TRIM_METAL", rot_euler=(math.pi * 0.5, 0.0, 0.0))
        for k in range(6):
            ang = k * (math.tau / 6.0) + math.pi / 6.0
            rx, rz = math.cos(ang) * 0.216, math.sin(ang) * 0.216
            add_cylinder(bm, Vector((tcx + rx, ty0 + 0.06, tcz + rz)), Vector((tcx + rx, ty1 - 0.06, tcz + rz)),
                         0.015, 0.015, 6, "ARMOR_MAIN")
        add_torus_arc(bm, Vector((tcx + s * 0.22, -0.11, tcz)), 0.052, 0.012, 0.012, 10, 4, "TRIM_METAL", rot_euler=(0.0, math.pi * 0.5, 0.0))
        add_sphere(bm, Vector((tcx + s * 0.225, -0.11, tcz)), 0.036, "GLOW_MAIN", segs=10, rings=6)

    # Stern Armored Body + Deep Ventral Keel
    add_beveled_box(bm, Vector((0.0, 0.88, 0.12)), (0.76, 0.88, 0.50), "ARMOR_MAIN", taper_top=(0.82, 0.90), bevel=0.030, segs=1)
    keel_prof = [(0.34, -0.12), (1.36, -0.12), (0.86, -0.84), (0.48, -0.78)]
    add_prism_extrude(bm, keel_prof, 0.11, Vector((0.0, 0.0, 0.0)), "ARMOR_MAIN",
                      rot_euler=(math.pi * 0.5, 0.0, math.pi * 0.5), bevel=0.016, segs=1)
    add_prism_extrude(bm, [(0.44, -0.76), (0.86, -0.84), (1.08, -0.52), (0.98, -0.44), (0.82, -0.70), (0.50, -0.64)],
                      0.13, Vector((0.0, 0.0, 0.0)), "TRIM_METAL",
                      rot_euler=(math.pi * 0.5, 0.0, math.pi * 0.5), bevel=0.008, segs=1)

    # VENTRAL HARMONIC EMITTER DISH (angled slightly forward-down!)
    dish_c = Vector((0.0, -0.08, -0.48))
    dish_rot = (math.radians(16), 0.0, 0.0)
    add_cylinder(bm, Vector((0.0, -0.08, -0.12)), dish_c + Vector((0.0, 0.0, 0.06)), 0.12, 0.09, 12, "GUNMETAL")
    dish_rings = [
        make_ellipse_ring(Vector((0.0, 0.0, 0.09)), 0.14, 0.14, 18),
        make_ellipse_ring(Vector((0.0, 0.0, 0.01)), 0.28, 0.28, 18),
        make_ellipse_ring(Vector((0.0, 0.0, -0.08)), 0.39, 0.39, 18),
        make_ellipse_ring(Vector((0.0, 0.0, -0.05)), 0.34, 0.34, 18),
        make_ellipse_ring(Vector((0.0, 0.0, 0.02)), 0.12, 0.12, 18),
    ]
    dm = Euler(dish_rot, "XYZ").to_matrix()
    add_loft(bm, [[dish_c + dm @ p for p in r] for r in dish_rings], "ARMOR_SECONDARY", cap_bottom=True, cap_top=True, smooth=True)
    add_torus_arc(bm, dish_c + dm @ Vector((0.0, 0.0, -0.08)), 0.38, 0.022, 0.020, 18, 4, "TRIM_METAL", rot_euler=dish_rot)
    add_torus_arc(bm, dish_c + dm @ Vector((0.0, 0.0, -0.04)), 0.29, 0.012, 0.012, 14, 4, "TRIM_METAL", rot_euler=dish_rot)
    add_torus_arc(bm, dish_c + dm @ Vector((0.0, 0.0, -0.01)), 0.20, 0.016, 0.016, 12, 4, "GLOW_MAIN", rot_euler=dish_rot)
    orb_p = dish_c + dm @ Vector((0.0, 0.0, -0.22))
    add_sphere(bm, orb_p, 0.085, "GLOW_MAIN", segs=12, rings=8)
    for k in range(3):
        ang = k * (math.tau / 3.0)
        p_rim = dish_c + dm @ Vector((math.cos(ang) * 0.37, math.sin(ang) * 0.37, -0.08))
        add_cylinder(bm, p_rim, orb_p, 0.016, 0.010, 6, "TRIM_METAL")

    # TALL CATHEDRAL-FIN TAIL with glowing stained-glass lancet windows & 3D bronze frame mullions!
    cat_prof = [(0.42, 0.02), (1.38, 0.02), (1.42, 0.42), (1.16, 0.88), (0.78, 1.06), (0.48, 0.72)]
    add_prism_extrude(bm, cat_prof, 0.14, Vector((0.0, 0.0, 0.32)), "SPECIAL_B",
                      rot_euler=(math.pi * 0.5, 0.0, math.pi * 0.5), bevel=0.016, segs=1, planar_uv=True)
    add_tube(bm, [Vector((0.0, 0.46, 0.72)), Vector((0.0, 0.78, 1.38)), Vector((0.0, 1.16, 1.20)), Vector((0.0, 1.42, 0.74))],
             [0.026, 0.028, 0.026, 0.024], 6, "TRIM_METAL")
    for sy, sh, bz in ((0.54, 0.52, 0.90), (0.78, 0.34, 1.34), (1.02, 0.30, 1.24), (1.24, 0.24, 1.02)):
        add_spike(bm, Vector((0.0, sy, bz)), Vector((0.0, 0.05, 1.0)), 0.036, sh, 6, "TRIM_METAL", segs=3)
    for s in (-1.0, 1.0):
        for ry in (0.64, 0.86, 1.08, 1.26):
            add_tube(bm, [Vector((s * 0.32, ry, 0.32)), Vector((s * 0.20, ry, 0.66)), Vector((s * 0.07, ry, 0.90))],
                     [0.030, 0.026, 0.020], 6, "ARMOR_MAIN")

    # TWIN OUTRIGGER WING-ARMS & ENGINE NACELLES
    for s in (-1.0, 1.0):
        arm = [(0.34, 0.46), (1.02, 0.62), (1.12, 1.24), (0.36, 1.28)]
        arm_s = [(s * x, y) for (x, y) in (arm if s > 0 else list(reversed(arm)))]
        add_prism_extrude(bm, arm_s, 0.12, Vector((0.0, 0.0, 0.16)), "ARMOR_MAIN", bevel=0.018, segs=1)
        add_beveled_box(bm, Vector((s * 0.68, 0.72, 0.06)), (0.44, 0.08, 0.10), "GLOW_ALT", bevel=0.006, segs=1)
        nc = Vector((s * 0.98, 0.92, 0.14))
        add_cylinder(bm, nc - Vector((0.0, 0.38, 0.0)), nc + Vector((0.0, 0.44, 0.0)), 0.145, 0.135, 14, "ARMOR_SECONDARY", cap_top=False)
        add_spike(bm, nc - Vector((0.0, 0.38, 0.0)), Vector((0.0, -1.0, 0.0)), 0.115, 0.38, 6, "TRIM_METAL", segs=3)
        for ry in (-0.18, 0.12, 0.42):
            add_torus_arc(bm, nc + Vector((0.0, ry, 0.0)), 0.144, 0.018, 0.018, 12, 4, "TRIM_METAL", rot_euler=(math.pi * 0.5, 0.0, 0.0))
        add_cylinder(bm, nc + Vector((0.0, 0.24, 0.0)), nc + Vector((0.0, 0.38, 0.0)), 0.102, 0.095, 12, "GLOW_MAIN")
        add_sphere(bm, nc + Vector((s * 0.145, -0.02, 0.0)), 0.044, "GLOW_ALT", segs=10, rings=6)
        add_spike(bm, nc + Vector((0.0, 0.08, 0.14)), Vector((s * 0.22, 0.35, 0.9)), 0.036, 0.26, 4, "TRIM_METAL", segs=3)

    # Central Main Stern Thruster Drive w/ 8 articulated nozzle petals
    add_cylinder(bm, Vector((0.0, 1.24, 0.14)), Vector((0.0, 1.56, 0.14)), 0.24, 0.21, 16, "ARMOR_SECONDARY", cap_top=False)
    add_torus_arc(bm, Vector((0.0, 1.54, 0.14)), 0.205, 0.026, 0.026, 14, 4, "TRIM_METAL", rot_euler=(math.pi * 0.5, 0.0, 0.0))
    add_cylinder(bm, Vector((0.0, 1.38, 0.14)), Vector((0.0, 1.50, 0.14)), 0.165, 0.155, 14, "GLOW_MAIN")
    for k in range(8):
        ang = k * (math.tau / 8.0)
        pc = Vector((math.cos(ang) * 0.21, 1.56, 0.14 + math.sin(ang) * 0.21))
        add_beveled_box(bm, pc, (0.06, 0.12, 0.025), "GUNMETAL", rot_euler=(0.0, ang, 0.0), bevel=0.004, segs=1)


BUILDERS: Dict[str, Callable[[bmesh.types.BMesh], None]] = {
    "arc_inf_bombardier":             build_arc_inf_bombardier,
    "arc_inf_templar":                build_arc_inf_templar,
    "archon_aa_orbital_flak":         build_archon_aa_orbital_flak,
    "archon_cosmic_wraith_fighter":   build_archon_cosmic_wraith_fighter,
    "archon_cosmic_harpoon_corvette": build_archon_cosmic_harpoon_corvette,
    "archon_air_siphon_frigate":      build_archon_air_siphon_frigate,
}


# ---------------------------------------------------------------------------
# Material, Scene, Export, Meta & Re-Import Audit
# ---------------------------------------------------------------------------

def create_model_material(tex_paths: Dict[str, pathlib.Path]) -> bpy.types.Material:
    mat = bpy.data.materials.new(name="model")
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    out.location = (600, 0)
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.location = (260, 0)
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

    t_alb = _tex("albedo", "sRGB", (-300, 320))
    t_met = _tex("metallic", "Non-Color", (-300, 60))
    t_rgh = _tex("roughness", "Non-Color", (-300, -190))
    t_nrm = _tex("normal", "Non-Color", (-520, -450))
    t_emi = _tex("emissive", "sRGB", (-300, -700))

    nrm_node = nt.nodes.new("ShaderNodeNormalMap")
    nrm_node.location = (-120, -450)
    nrm_node.inputs["Strength"].default_value = 1.0

    nt.links.new(t_alb.outputs["Color"], bsdf.inputs["Base Color"])
    nt.links.new(t_met.outputs["Color"], bsdf.inputs["Metallic"])
    nt.links.new(t_rgh.outputs["Color"], bsdf.inputs["Roughness"])
    nt.links.new(t_nrm.outputs["Color"], nrm_node.inputs["Color"])
    nt.links.new(nrm_node.outputs["Normal"], bsdf.inputs["Normal"])
    nt.links.new(t_emi.outputs["Color"], bsdf.inputs["Emission Color"])
    bsdf.inputs["Emission Strength"].default_value = 1.55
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
        seed = f"PlanetExplorer::ConquestUnitsPart2::{rel_fbx_path}" + ("" if salt == 0 else f"::{salt}")
        cand = hashlib.sha256(seed.encode("utf-8")).hexdigest()[:32]
        if cand not in used:
            used.add(cand)
            return cand
        salt += 1


def normalize_and_build_object(unit_id: str, target_h: float, mat: bpy.types.Material) -> Tuple[bpy.types.Object, int, Tuple[float, float, float]]:
    bm = bmesh.new()
    BUILDERS[unit_id](bm)
    bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
    ngons = [f for f in bm.faces if len(f.verts) > 4]
    if ngons:
        bmesh.ops.triangulate(bm, faces=ngons, quad_method='BEAUTY', ngon_method='BEAUTY')

    zs = [v.co.z for v in bm.verts]
    xs = [v.co.x for v in bm.verts]
    ys = [v.co.y for v in bm.verts]
    min_z, max_z = min(zs), max(zs)
    cx = (min(xs) + max(xs)) * 0.5
    cy = (min(ys) + max(ys)) * 0.5
    cur_h = max(max_z - min_z, 1e-4)
    sc = target_h / cur_h
    # Center vehicles/ships cleanly in X/Y; keep humanoid feet/hips centered in X only
    shift_y = cy if unit_id.startswith("archon_") else 0.0
    for v in bm.verts:
        v.co.x = (v.co.x - cx) * sc
        v.co.y = (v.co.y - shift_y) * sc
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

    xs = [v.co.x for v in me.vertices]
    ys = [v.co.y for v in me.vertices]
    zs = [v.co.z for v in me.vertices]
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
    mats = [m.name for m in me.materials if m]
    imgs = [im.name for im in bpy.data.images if im.type == 'IMAGE']
    em_links = 0
    if me.materials and me.materials[0].use_nodes:
        nt = me.materials[0].node_tree
        bsdf = next((n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED'), None)
        if bsdf:
            inp = bsdf.inputs.get("Emission Color")
            em_links = len(inp.links) if inp else 0
    # World bbox
    mw = obj.matrix_world
    pts = [mw @ Vector(corner) for corner in obj.bound_box]
    min_x, max_x = min(p.x for p in pts), max(p.x for p in pts)
    min_y, max_y = min(p.y for p in pts), max(p.y for p in pts)
    min_z, max_z = min(p.z for p in pts), max(p.z for p in pts)
    uv_layers = len(me.uv_layers)
    audit = {
        "name": obj.name,
        "objs": len(objs),
        "tris": tris,
        "mats": mats,
        "imgs": len(imgs),
        "em_links": em_links,
        "uv_layers": uv_layers,
        "scale": tuple(round(c, 4) for c in obj.scale),
        "world_z": (round(min_z, 4), round(max_z, 4)),
        "dims": (max_x - min_x, max_y - min_y, max_z - min_z),
        "center_xy": ((min_x + max_x) * 0.5, (min_y + max_y) * 0.5),
    }
    return obj, audit


# ---------------------------------------------------------------------------
# Dark Studio 3x2 Cycles QA Contact Sheet (from Re-Imported FBXs)
# ---------------------------------------------------------------------------

def render_unit_tile(obj: bpy.types.Object, audit: Dict, out_png: pathlib.Path, res: int = 512):
    sc = bpy.context.scene
    sc.render.engine = 'CYCLES'
    sc.cycles.device = 'CPU'
    sc.cycles.samples = 24
    sc.cycles.use_denoising = False
    sc.cycles.max_bounces = 4
    sc.cycles.diffuse_bounces = 2
    sc.cycles.glossy_bounces = 2
    sc.cycles.sample_clamp_indirect = 2.5
    sc.render.resolution_x = res
    sc.render.resolution_y = res
    sc.render.resolution_percentage = 100
    sc.render.image_settings.file_format = 'PNG'
    sc.render.film_transparent = False
    sc.view_settings.view_transform = 'AgX' if 'AgX' in [i.identifier for i in sc.view_settings.bl_rna.properties['view_transform'].enum_items] else 'Filmic'
    sc.view_settings.exposure = 0.35

    # Boost emission slightly inside studio QA render for clear readability
    if obj.data.materials and obj.data.materials[0].use_nodes:
        for n in obj.data.materials[0].node_tree.nodes:
            if n.type == 'BSDF_PRINCIPLED':
                n.inputs["Emission Strength"].default_value = 1.65

    # True dark obsidian studio world
    world = bpy.data.worlds.new("QAWorld")
    sc.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs["Color"].default_value = (0.012, 0.014, 0.024, 1.0)
        bg.inputs["Strength"].default_value = 0.38

    dims = audit["dims"]
    cx, cy = audit["center_xy"]
    h = dims[2]
    max_span = max(dims[0], dims[1], dims[2])

    # Matte dark studio plinth disc
    bpy.ops.mesh.primitive_cylinder_add(vertices=64, radius=max(1.25, max_span * 0.85), depth=0.04, location=(cx, cy, -0.02))
    floor = bpy.context.active_object
    fmat = bpy.data.materials.new("QAFloor")
    fmat.use_nodes = True
    fbsdf = fmat.node_tree.nodes["Principled BSDF"]
    fbsdf.inputs["Base Color"].default_value = (0.024, 0.026, 0.036, 1.0)
    fbsdf.inputs["Roughness"].default_value = 0.72
    if "Specular IOR Level" in fbsdf.inputs:
        fbsdf.inputs["Specular IOR Level"].default_value = 0.25
    floor.data.materials.append(fmat)

    # Front 3/4 view (front is Blender -Y -> Unity +Z!)
    target = Vector((cx, cy, h * 0.48))
    dist = max(2.6, max_span * 2.15)
    elev = 0.26 if obj.name.startswith("archon_") else 0.14
    cam_pos = target + Vector((dist * 0.48, -dist * 0.84, dist * elev))
    cam_data = bpy.data.cameras.new("QACam")
    cam_data.lens = 50.0
    cam = bpy.data.objects.new("QACam", cam_data)
    sc.collection.objects.link(cam)
    cam.location = cam_pos
    cam.rotation_euler = (target - cam_pos).normalized().to_track_quat('-Z', 'Y').to_euler()
    sc.camera = cam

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

    s = max(1.0, max_span / 2.2)
    _area("Key",  (2.4 * s, -2.5 * s, 2.2 * s), 340.0 * s * s, 1.8 * s, (1.00, 0.94, 0.88))
    _area("Fill", (-2.6 * s, -1.6 * s, 1.4 * s), 120.0 * s * s, 2.4 * s, (0.64, 0.78, 1.00))
    _area("Rim",  (-1.8 * s,  2.7 * s, 2.1 * s), 380.0 * s * s, 1.6 * s, (0.86, 0.76, 1.00))
    _area("Top",  (0.0, 0.2 * s, 3.0 * s),       110.0 * s * s, 2.0 * s, (0.94, 0.96, 1.00))

    sc.render.filepath = str(out_png)
    bpy.ops.render.render(write_still=True)


def compose_contact_sheet(tile_infos: List[Tuple[str, str, int, pathlib.Path]], out_path: pathlib.Path):
    tw, th = 512, 512
    cols, rows = 3, 2
    hdr = 52
    sheet = Image.new("RGB", (cols * tw, rows * th + hdr), (10, 12, 18))
    draw = ImageDraw.Draw(sheet)
    draw.text((18, 16),
              "Conquest Units Part 2 - Archon Heavy / AA / Air / Cosmic (Re-imported FBXs, Dark Studio Cycles QA)",
              fill=(232, 236, 248))
    for i, (unit_id, label, tris, png_path) in enumerate(tile_infos):
        c, r = i % cols, i // cols
        x0, y0 = c * tw, hdr + r * th
        if png_path.exists():
            im = Image.open(png_path).convert("RGB").resize((tw, th), Image.Resampling.LANCZOS)
            sheet.paste(im, (x0, y0))
        draw.rectangle([x0, y0 + th - 36, x0 + tw, y0 + th], fill=(8, 10, 16))
        draw.text((x0 + 12, y0 + th - 25), f"{unit_id}  |  {label}  |  {tris:,} tris", fill=(224, 214, 245))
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
    tmp_root = pathlib.Path(tempfile.mkdtemp(prefix="cq_units_part2_"))
    qa_tiles: List[Tuple[str, str, int, pathlib.Path]] = []
    summary = []

    try:
        for unit_id, rel_fbx, target_h, label in UNIT_SPECS:
            if only_set and unit_id not in only_set:
                continue
            bpy.ops.wm.read_factory_settings(use_empty=True)
            tex_dir = tmp_root / f"tex_{unit_id}"
            tex_paths = build_unit_atlas(unit_id, tex_dir)
            mat = create_model_material(tex_paths)
            obj, tris, dims = normalize_and_build_object(unit_id, target_h, mat)

            out_fbx = RESOURCES_DIR / rel_fbx
            export_unit_fbx(obj, out_fbx)

            guid = deterministic_unique_guid(rel_fbx, used_guids)
            out_meta = pathlib.Path(str(out_fbx) + ".meta")
            meta_txt = FBX_META_TEMPLATE.format(guid=guid).replace("\r\n", "\n")
            out_meta.write_bytes(meta_txt.encode("utf-8"))

            # Re-import exported FBX for rigorous verification + dark studio QA render
            re_obj, audit = reimport_and_audit(out_fbx, unit_id, target_h)
            tile_png = tmp_root / f"qa_{unit_id}.png"
            if not args.no_render:
                render_unit_tile(re_obj, audit, tile_png, res=512)
                qa_tiles.append((unit_id, label, audit["tris"], tile_png))

            size_mb = out_fbx.stat().st_size / (1024 * 1024)
            summary.append((unit_id, str(rel_fbx), audit, size_mb, guid, out_fbx.stat().st_size))
            print(f"[BUILT+AUDITED] {unit_id}: tris={audit['tris']} (src={tris}), size={size_mb:.2f}MB ({out_fbx.stat().st_size} B), "
                  f"dims=({audit['dims'][0]:.2f},{audit['dims'][1]:.2f},{audit['dims'][2]:.2f})m, "
                  f"z={audit['world_z']}, scale={audit['scale']}, mats={audit['mats']}, "
                  f"imgs={audit['imgs']}, em_links={audit['em_links']}, uvs={audit['uv_layers']}, guid={guid}")

        if not args.no_render and qa_tiles:
            qa_out = pathlib.Path(args.qa_out)
            compose_contact_sheet(qa_tiles, qa_out)
            print(f"[QA SHEET] {qa_out} ({qa_out.stat().st_size / 1024:.1f} KB)")
    finally:
        shutil.rmtree(tmp_root, ignore_errors=True)

    print("=== SUMMARY ===")
    for unit_id, rel_fbx, audit, size_mb, guid, nbytes in summary:
        print(f"  {unit_id} | {rel_fbx} | tris={audit['tris']} | {size_mb:.2f} MB ({nbytes} B) | "
              f"W={audit['dims'][0]:.2f} L={audit['dims'][1]:.2f} H={audit['dims'][2]:.3f}m | z={audit['world_z']} | guid={guid}")


if __name__ == "__main__":
    main()
