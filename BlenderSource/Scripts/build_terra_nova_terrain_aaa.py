#!/usr/bin/env python3
"""
Planet Discover — M4b (F15): Terra Nova AAA Modular 3D Kit & Conquest RTS Assets
Master Blender 4.0.2 -> Unity 6 URP Asset Pipeline

Generates:
  1. 13 Seamless 512x512 Procedural PBR Texture Sets (_albedo, _normal, _metallic, _emissive)
     + Unity 6 TextureImporter (serializedVersion: 13) .png.meta + Textures.meta
     in Game/Assets/Resources/Models/TerraNova/Textures/
  2. 30 Sculpted AAA Modular FBXs + TerraNova.meta + Unity 6 ModelImporter (serializedVersion: 24300)
     .fbx.meta in Game/Assets/Resources/Models/TerraNova/
  3. Built-in --verify mode (raw binary FBX parse_fbx NaN check + fresh Blender re-import
     topology/UV/material/bounds/camera/light check + global GUID collision check)
  4. Cycles CPU Studio QA Contact Sheets (3 sheets x 10 assets, use_denoising = False)
     strictly outside the repository (--qa-out).

Invocation (ALWAYS pass -t 2):
  /usr/bin/blender --background -t 2 --python-exit-code 1 \
    --python BlenderSource/Scripts/build_terra_nova_terrain_aaa.py -- \
    --all --verify --qa-out /path/outside/repo/m4b_qa
"""

import argparse
import hashlib
import json
import math
import os
import random
import re
import sys
import time

# Ensure system PIL, numpy, and io_scene_fbx are importable inside Blender 4.0.2 Python 3.12
if "/usr/lib/python3/dist-packages" not in sys.path:
    sys.path.append("/usr/lib/python3/dist-packages")
if "/usr/share/blender/scripts/addons" not in sys.path:
    sys.path.append("/usr/share/blender/scripts/addons")

import numpy as np
from PIL import Image, ImageDraw, ImageFont

import bpy
import bmesh
from mathutils import Euler, Matrix, Vector

# =============================================================================
# DYNAMIC REPOSITORY PATHS (ZERO HARDCODED OS-SPECIFIC PATHS)
# =============================================================================
REPO_ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."))
ASSETS_ROOT = os.path.join(REPO_ROOT, "Game", "Assets")
TERRANOVA_ROOT = os.path.join(ASSETS_ROOT, "Resources", "Models", "TerraNova")
TEX_DIR = os.path.join(TERRANOVA_ROOT, "Textures")

GUID_RE = re.compile(r"^guid:\s*([0-9a-f]{32})\s*$", re.MULTILINE)


def assert_outside_repo(path: str, label: str = "--qa-out") -> str:
    abs_p = os.path.abspath(path)
    repo_real = os.path.realpath(REPO_ROOT)
    target_real = os.path.realpath(abs_p)
    if target_real == repo_real or target_real.startswith(repo_real + os.sep):
        raise ValueError(
            f"{label} must point strictly OUTSIDE the repository ({repo_real}), got: {abs_p}"
        )
    return abs_p


# =============================================================================
# DETERMINISTIC UNITY 6 .META GENERATORS (BOM-FREE UTF-8, LF, 0 COLLISIONS)
# =============================================================================
_EXISTING_GUIDS = None


def load_existing_guids() -> dict:
    global _EXISTING_GUIDS
    if _EXISTING_GUIDS is not None:
        return _EXISTING_GUIDS
    mapping = {}
    for root, _dirs, files in os.walk(ASSETS_ROOT):
        for fn in files:
            if not fn.endswith(".meta"):
                continue
            mp = os.path.join(root, fn)
            rel_asset = os.path.relpath(mp[:-5], ASSETS_ROOT).replace("\\", "/")
            try:
                with open(mp, "r", encoding="utf-8", errors="ignore") as f:
                    txt = f.read(512)
                m = GUID_RE.search(txt)
                if m:
                    mapping[m.group(1)] = rel_asset
            except OSError:
                pass
    _EXISTING_GUIDS = mapping
    return mapping


def deterministic_guid(abs_path: str) -> str:
    rel = os.path.relpath(abs_path, ASSETS_ROOT).replace("\\", "/")
    existing = load_existing_guids()
    salt = 0
    while True:
        key = f"pd_m4b_terranova_v1:{rel}" if salt == 0 else f"pd_m4b_terranova_v1:{salt}:{rel}"
        g = hashlib.md5(key.encode("utf-8")).hexdigest()
        owner = existing.get(g)
        if owner is None or owner == rel:
            existing[g] = rel
            return g
        salt += 1


def write_folder_meta(folder_path: str) -> None:
    os.makedirs(folder_path, exist_ok=True)
    guid = deterministic_guid(folder_path)
    content = (
        f"fileFormatVersion: 2\n"
        f"guid: {guid}\n"
        f"folderAsset: yes\n"
        f"DefaultImporter:\n"
        f"  externalObjects: {{}}\n"
        f"  userData: \n"
        f"  assetBundleName: \n"
        f"  assetBundleVariant: \n"
    )
    with open(folder_path + ".meta", "w", encoding="utf-8", newline="\n") as f:
        f.write(content)


def write_texture_meta(png_path: str, kind: str = "albedo") -> None:
    guid = deterministic_guid(png_path)
    is_normal = kind == "normal"
    is_srgb = 1 if kind in ("albedo", "emissive") else 0
    tex_type = 1 if is_normal else 0
    comp_q = 50 if is_normal else 85

    def _plat(name: str) -> str:
        return (
            f"  - serializedVersion: 4\n"
            f"    buildTarget: {name}\n"
            f"    maxTextureSize: 1024\n"
            f"    resizeAlgorithm: 0\n"
            f"    textureFormat: -1\n"
            f"    textureCompression: 1\n"
            f"    compressionQuality: {comp_q}\n"
            f"    crunchedCompression: 0\n"
            f"    allowsAlphaSplitting: 0\n"
            f"    overridden: 0\n"
            f"    ignorePlatformSupport: 0\n"
            f"    androidETC2FallbackOverride: 0\n"
            f"    forceMaximumCompressionQuality_BC6H_BC7: 0\n"
        )

    content = (
        f"fileFormatVersion: 2\n"
        f"guid: {guid}\n"
        f"TextureImporter:\n"
        f"  internalIDToNameTable: []\n"
        f"  externalObjects: {{}}\n"
        f"  serializedVersion: 13\n"
        f"  mipmaps:\n"
        f"    mipMapMode: 0\n"
        f"    enableMipMap: 1\n"
        f"    sRGBTexture: {is_srgb}\n"
        f"    linearTexture: 0\n"
        f"    fadeOut: 0\n"
        f"    borderMipMap: 0\n"
        f"    mipMapsPreserveCoverage: 0\n"
        f"    alphaTestReferenceValue: 0.5\n"
        f"    mipMapFadeDistanceStart: 1\n"
        f"    mipMapFadeDistanceEnd: 3\n"
        f"  bumpmap:\n"
        f"    convertToNormalMap: 0\n"
        f"    externalNormalMap: 0\n"
        f"    heightScale: 0.25\n"
        f"    normalMapFilter: 0\n"
        f"    flipGreenChannel: 0\n"
        f"  isReadable: 0\n"
        f"  streamingMipmaps: 0\n"
        f"  streamingMipmapsPriority: 0\n"
        f"  vTOnly: 0\n"
        f"  ignoreMipmapLimit: 0\n"
        f"  grayScaleToAlpha: 0\n"
        f"  generateCubemap: 6\n"
        f"  cubemapConvolution: 0\n"
        f"  seamlessCubemap: 0\n"
        f"  textureFormat: 1\n"
        f"  maxTextureSize: 1024\n"
        f"  textureSettings:\n"
        f"    serializedVersion: 2\n"
        f"    filterMode: 1\n"
        f"    aniso: 4\n"
        f"    mipBias: 0\n"
        f"    wrapU: 0\n"
        f"    wrapV: 0\n"
        f"    wrapW: 0\n"
        f"  nPOTScale: 1\n"
        f"  lightmap: 0\n"
        f"  compressionQuality: {comp_q}\n"
        f"  spriteMode: 0\n"
        f"  spriteExtrude: 1\n"
        f"  spriteMeshType: 1\n"
        f"  alignment: 0\n"
        f"  spritePivot: {{x: 0.5, y: 0.5}}\n"
        f"  spritePixelsToUnits: 100\n"
        f"  spriteBorder: {{x: 0, y: 0, z: 0, w: 0}}\n"
        f"  spriteGenerateFallbackPhysicsShape: 1\n"
        f"  alphaUsage: 1\n"
        f"  alphaIsTransparency: 0\n"
        f"  spriteTessellationDetail: -1\n"
        f"  textureType: {tex_type}\n"
        f"  textureShape: 1\n"
        f"  singleChannelComponent: 0\n"
        f"  flipbookRows: 1\n"
        f"  flipbookColumns: 1\n"
        f"  maxTextureSizeSet: 0\n"
        f"  compressionQualitySet: 0\n"
        f"  textureFormatSet: 0\n"
        f"  ignorePngGamma: 0\n"
        f"  applyGammaDecoding: 0\n"
        f"  swizzle: 50462976\n"
        f"  cookieLightType: 0\n"
        f"  platformSettings:\n"
        + _plat("DefaultTexturePlatform")
        + _plat("Standalone")
        + _plat("WebGL")
        + "  spriteSheet:\n"
        "    serializedVersion: 2\n"
        "    sprites: []\n"
        "    outline: []\n"
        "    customData: \n"
        "    physicsShape: []\n"
        "    bones: []\n"
        "    spriteID: \n"
        "    internalID: 0\n"
        "    vertices: []\n"
        "    indices: \n"
        "    edges: []\n"
        "    weights: []\n"
        "    secondaryTextures: []\n"
        "    spriteCustomMetadata:\n"
        "      entries: []\n"
        "    nameFileIdTable: {}\n"
        "  mipmapLimitGroupName: \n"
        "  pSDRemoveMatte: 0\n"
        "  userData: \n"
        "  assetBundleName: \n"
        "  assetBundleVariant: \n"
    )
    with open(png_path + ".meta", "w", encoding="utf-8", newline="\n") as f:
        f.write(content)


def write_fbx_meta(
    fbx_path: str,
    bake_axis_conversion: bool = False,
    preserve_hierarchy: bool = False,
) -> None:
    guid = deterministic_guid(fbx_path)
    bake_axis_int = 1 if bake_axis_conversion else 0
    preserve_hier_int = 1 if preserve_hierarchy else 0
    content = (
        f"fileFormatVersion: 2\n"
        f"guid: {guid}\n"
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
        f"    clipAnimations: []\n"
        f"    isReadable: 0\n"
        f"  meshes:\n"
        f"    lODScreenPercentages: []\n"
        f"    globalScale: 1\n"
        f"    meshCompression: 1\n"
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
        f"    bakeAxisConversion: {bake_axis_int}\n"
        f"    preserveHierarchy: {preserve_hier_int}\n"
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
        f"  importAnimation: 0\n"
        f"  humanDescription:\n"
        f"    serializedVersion: 3\n"
        f"    human: []\n"
        f"    skeleton: []\n"
        f"    armTwist: 0.5\n"
        f"    foreArmTwist: 0.5\n"
        f"    upperLegTwist: 0.5\n"
        f"    lowerLegTwist: 0.5\n"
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
        f"  animationType: 0\n"
        f"  humanoidOversampling: 1\n"
        f"  avatarSetup: 0\n"
        f"  addHumanoidExtraRootOnlyWhenUsingAvatar: 1\n"
        f"  importBlendShapeDeformPercent: 1\n"
        f"  remapMaterialsIfMaterialImportModeIsNone: 0\n"
        f"  additionalBone: 0\n"
        f"  userData: \n"
        f"  assetBundleName: \n"
        f"  assetBundleVariant: \n"
    )
    with open(fbx_path + ".meta", "w", encoding="utf-8", newline="\n") as f:
        f.write(content)


# =============================================================================
# SEAMLESS PROCEDURAL 512x512 PBR TEXTURE GENERATOR (NUMPY FBM + SOBEL NORMALS)
# =============================================================================
def _tileable_fbm(size: int, seed: int, octaves: int = 5, base_freq: int = 4) -> np.ndarray:
    rng = np.random.RandomState(seed)
    acc = np.zeros((size, size), dtype=np.float32)
    amp = 0.5
    norm = 0.0
    for o in range(octaves):
        freq = base_freq * (2 ** o)
        grid = rng.rand(freq, freq).astype(np.float32)
        xs = np.linspace(0, freq, size, endpoint=False)
        ys = np.linspace(0, freq, size, endpoint=False)
        x0 = np.floor(xs).astype(np.int32) % freq
        y0 = np.floor(ys).astype(np.int32) % freq
        x1 = (x0 + 1) % freq
        y1 = (y0 + 1) % freq
        tx = (xs - np.floor(xs)).astype(np.float32)
        ty = (ys - np.floor(ys)).astype(np.float32)
        sx = tx * tx * (3.0 - 2.0 * tx)
        sy = ty * ty * (3.0 - 2.0 * ty)
        c00 = grid[np.ix_(y0, x0)]
        c10 = grid[np.ix_(y0, x1)]
        c01 = grid[np.ix_(y1, x0)]
        c11 = grid[np.ix_(y1, x1)]
        top = c00 * (1.0 - sx[None, :]) + c10 * sx[None, :]
        bot = c01 * (1.0 - sx[None, :]) + c11 * sx[None, :]
        val = top * (1.0 - sy[:, None]) + bot * sy[:, None]
        acc += val * amp
        norm += amp
        amp *= 0.52
    acc /= max(1e-6, norm)
    lo, hi = float(acc.min()), float(acc.max())
    return (acc - lo) / max(1e-6, hi - lo)


def _sobel_normal(height: np.ndarray, strength: float = 3.2) -> np.ndarray:
    gx = (
        np.roll(height, -1, axis=1) - np.roll(height, 1, axis=1)
        + 0.5 * (np.roll(np.roll(height, -1, axis=0), -1, axis=1) - np.roll(np.roll(height, -1, axis=0), 1, axis=1))
        + 0.5 * (np.roll(np.roll(height, 1, axis=0), -1, axis=1) - np.roll(np.roll(height, 1, axis=0), 1, axis=1))
    ) * strength
    gy = (
        np.roll(height, -1, axis=0) - np.roll(height, 1, axis=0)
        + 0.5 * (np.roll(np.roll(height, -1, axis=0), -1, axis=1) - np.roll(np.roll(height, 1, axis=0), -1, axis=1))
        + 0.5 * (np.roll(np.roll(height, -1, axis=0), 1, axis=1) - np.roll(np.roll(height, 1, axis=0), 1, axis=1))
    ) * strength
    nx = -gx
    ny = -gy
    nz = np.ones_like(height)
    inv = 1.0 / np.sqrt(nx * nx + ny * ny + nz * nz + 1e-8)
    rgb = np.stack([nx * inv * 0.5 + 0.5, ny * inv * 0.5 + 0.5, nz * inv * 0.5 + 0.5], axis=-1)
    return np.clip(rgb * 255.0, 0, 255).astype(np.uint8)


def _save_pbr_set(name: str, alb: np.ndarray, height: np.ndarray, met: np.ndarray,
                  emi: np.ndarray, normal_strength: float = 3.0) -> None:
    os.makedirs(TEX_DIR, exist_ok=True)
    paths = [
        (os.path.join(TEX_DIR, f"{name}_albedo.png"), np.clip(alb * 255.0, 0, 255).astype(np.uint8), "albedo"),
        (os.path.join(TEX_DIR, f"{name}_normal.png"), _sobel_normal(height, normal_strength), "normal"),
        (os.path.join(TEX_DIR, f"{name}_metallic.png"), np.clip(met * 255.0, 0, 255).astype(np.uint8), "metallic"),
        (os.path.join(TEX_DIR, f"{name}_emissive.png"), np.clip(emi * 255.0, 0, 255).astype(np.uint8), "emissive"),
    ]
    for p, arr, kind in paths:
        if arr.ndim == 2:
            arr = np.stack([arr, arr, arr], axis=-1)
        Image.fromarray(arr, mode="RGB").save(p, optimize=True)
        write_texture_meta(p, kind)


# Material palette indices (kept clean and matched to AAAVisualMaterialUpgrader keywords)
MAT_EMERALD_TURF = 0
MAT_FERTILE_SOIL = 1
MAT_QUARTZ_SAND = 2
MAT_BASALT_ROCK = 3
MAT_LUMINOUS_WATER = 4
MAT_CRYSTAL_PLAZA = 5
MAT_LAVA_CRUST = 6
MAT_CEDAR_PLANK = 7
MAT_TITANIUM_HULL = 8
MAT_SOLAR_GOLD = 9
MAT_HOLO_CYAN = 10
MAT_ARCHON_OBSIDIAN = 11
MAT_ARCHON_CRIMSON = 12

MATERIAL_SPECS = [
    ("MAT_TN_EmeraldTurf_Grass", "tn_emerald_turf", 0.78, 0.05, 0.0, 1.0),
    ("MAT_TN_FertileSoil_Dirt", "tn_fertile_soil", 0.86, 0.0, 0.0, 1.15),
    ("MAT_TN_QuartzSand_Dune", "tn_quartz_sand", 0.74, 0.08, 0.0, 1.0),
    ("MAT_TN_Basalt_Rock", "tn_basalt_rock", 0.72, 0.05, 0.15, 1.35),
    ("MAT_TN_Luminous_Water", "tn_luminous_water", 0.14, 0.85, 0.45, 0.85),
    ("MAT_TN_Crystal_Plaza", "tn_crystal_plaza", 0.28, 0.45, 0.65, 1.1),
    ("MAT_TN_LavaCrust_Basalt", "tn_lava_crust", 0.62, 0.05, 2.4, 1.45),
    ("MAT_TN_CedarWood_Plank", "tn_cedar_plank", 0.68, 0.08, 0.0, 1.15),
    ("MAT_TN_Titanium_Hull", "tn_titanium_alloy", 0.34, 0.30, 0.15, 0.95),
    ("MAT_TN_SolarGold_Trim", "tn_solar_gold", 0.24, 0.40, 0.20, 0.85),
    ("MAT_TN_HoloCyan_Crystal", "tn_holo_cyan", 0.18, 0.55, 2.2, 0.70),
    ("MAT_TN_ArchonObsidian_Steel", "tn_archon_obsidian", 0.32, 0.35, 1.35, 1.25),
    ("MAT_TN_ArchonCrimson_Crystal", "tn_archon_crimson", 0.16, 0.60, 2.8, 0.90),
]


def generate_all_pbr_textures(size: int = 512) -> None:
    write_folder_meta(TERRANOVA_ROOT)
    write_folder_meta(TEX_DIR)
    t0 = time.time()
    u = np.linspace(0.0, 1.0, size, endpoint=False, dtype=np.float32)
    uu, vv = np.meshgrid(u, u)
    zeros3 = np.zeros((size, size, 3), dtype=np.float32)

    # 1. Emerald turf
    f1 = _tileable_fbm(size, 101, 5, 6)
    f2 = _tileable_fbm(size, 102, 4, 16)
    blade = 0.5 + 0.5 * np.sin((uu * 42.0 + f2 * 3.5) * math.pi * 2.0) * np.cos((vv * 36.0 + f1 * 2.5) * math.pi * 2.0)
    h = np.clip(f1 * 0.55 + f2 * 0.30 + blade * 0.15, 0, 1)
    alb = np.stack([
        0.13 + h * 0.15 + f2 * 0.05,
        0.34 + h * 0.28 + blade * 0.06,
        0.15 + f1 * 0.12,
    ], axis=-1)
    _save_pbr_set("tn_emerald_turf", alb, h, np.full((size, size), 0.04, np.float32), zeros3, 2.8)

    # 2. Fertile soil
    f1 = _tileable_fbm(size, 201, 5, 5)
    f2 = _tileable_fbm(size, 202, 4, 18)
    furrow = 0.5 + 0.5 * np.sin((vv * 10.0 + f1 * 0.6) * math.pi * 2.0)
    h = np.clip(f1 * 0.45 + f2 * 0.30 + furrow * 0.25, 0, 1)
    alb = np.stack([
        0.24 + h * 0.20,
        0.16 + h * 0.13,
        0.10 + h * 0.08,
    ], axis=-1)
    _save_pbr_set("tn_fertile_soil", alb, h, np.full((size, size), 0.03, np.float32), zeros3, 3.6)

    # 3. Quartz sand
    f1 = _tileable_fbm(size, 301, 5, 4)
    f2 = _tileable_fbm(size, 302, 4, 24)
    ripple = 0.5 + 0.5 * np.sin((uu * 12.0 + vv * 4.0 + f1 * 1.4) * math.pi * 2.0)
    h = np.clip(ripple * 0.55 + f1 * 0.30 + f2 * 0.15, 0, 1)
    alb = np.stack([
        0.64 + h * 0.22,
        0.55 + h * 0.20,
        0.38 + h * 0.16,
    ], axis=-1)
    _save_pbr_set("tn_quartz_sand", alb, h, np.full((size, size), 0.08, np.float32), zeros3, 2.4)

    # 4. Basalt rock with subtle mineral seams
    f1 = _tileable_fbm(size, 401, 5, 6)
    f2 = _tileable_fbm(size, 402, 5, 14)
    ridge = 1.0 - np.abs(f1 * 2.0 - 1.0)
    strata = 0.5 + 0.5 * np.sin((vv * 8.0 + f1 * 1.8) * math.pi * 2.0)
    h = np.clip(ridge * 0.50 + strata * 0.25 + f2 * 0.25, 0, 1)
    vein = np.clip((ridge - 0.88) / 0.12, 0, 1)
    alb = np.stack([
        0.16 + h * 0.18 + vein * 0.05,
        0.18 + h * 0.20 + vein * 0.28,
        0.21 + h * 0.22 + vein * 0.38,
    ], axis=-1)
    emi = np.stack([vein * 0.08, vein * 0.55, vein * 0.72], axis=-1)
    _save_pbr_set("tn_basalt_rock", alb, h, np.clip(0.10 + vein * 0.45, 0, 1), emi, 4.2)

    # 5. Luminous water
    f1 = _tileable_fbm(size, 501, 4, 6)
    f2 = _tileable_fbm(size, 502, 4, 14)
    caustic = np.power(1.0 - np.abs(f1 * 2.0 - 1.0), 3.0) * 0.7 + np.power(1.0 - np.abs(f2 * 2.0 - 1.0), 3.0) * 0.3
    h = np.clip(f1 * 0.5 + f2 * 0.3 + caustic * 0.2, 0, 1)
    alb = np.stack([
        0.06 + caustic * 0.24,
        0.34 + h * 0.24 + caustic * 0.32,
        0.54 + h * 0.22 + caustic * 0.24,
    ], axis=-1)
    emi = np.stack([caustic * 0.06, caustic * 0.40, caustic * 0.52], axis=-1)
    _save_pbr_set("tn_luminous_water", alb, h, np.full((size, size), 0.12, np.float32), emi, 1.8)

    # 6. Crystal plaza (Anunnaki sovereign floor tile)
    f1 = _tileable_fbm(size, 601, 4, 8)
    gx = np.minimum(np.mod(uu * 4.0, 1.0), 1.0 - np.mod(uu * 4.0, 1.0))
    gy = np.minimum(np.mod(vv * 4.0, 1.0), 1.0 - np.mod(vv * 4.0, 1.0))
    seam = np.clip(1.0 - np.minimum(gx, gy) * 28.0, 0, 1)
    h = np.clip(0.75 + f1 * 0.25 - seam * 0.55, 0, 1)
    alb = np.stack([
        0.36 + f1 * 0.18 - seam * 0.12 + seam * 0.15,
        0.54 + f1 * 0.18 + seam * 0.28,
        0.66 + f1 * 0.16 + seam * 0.24,
    ], axis=-1)
    emi = np.stack([seam * 0.14, seam * 0.72, seam * 0.90], axis=-1)
    _save_pbr_set("tn_crystal_plaza", alb, h, np.clip(0.28 + seam * 0.35, 0, 1), emi, 3.0)

    # 7. Lava crust
    f1 = _tileable_fbm(size, 701, 5, 5)
    f2 = _tileable_fbm(size, 702, 4, 14)
    crack = np.clip(1.0 - np.abs(f1 * 2.0 - 1.0) * 6.5, 0, 1)
    h = np.clip(0.65 + f2 * 0.35 - crack * 0.60, 0, 1)
    alb = np.stack([
        0.10 + f2 * 0.08 + crack * 0.85,
        0.09 + f2 * 0.06 + crack * 0.34,
        0.10 + f2 * 0.06 + crack * 0.06,
    ], axis=-1)
    emi = np.stack([crack * 1.0, crack * 0.38, crack * 0.05], axis=-1)
    _save_pbr_set("tn_lava_crust", alb, h, np.full((size, size), 0.08, np.float32), emi, 4.4)

    # 8. Cedar plank timber
    f1 = _tileable_fbm(size, 801, 4, 8)
    grain = 0.5 + 0.5 * np.sin((vv * 48.0 + f1 * 5.0) * math.pi * 2.0)
    plank_seam = np.clip(1.0 - np.minimum(np.mod(vv * 8.0, 1.0), 1.0 - np.mod(vv * 8.0, 1.0)) * 32.0, 0, 1)
    plank_idx = np.floor(vv * 8.0)
    var = 0.88 + 0.22 * np.mod(plank_idx * 0.37, 1.0)
    h = np.clip(0.60 + grain * 0.22 + f1 * 0.18 - plank_seam * 0.65, 0, 1)
    alb = np.stack([
        (0.42 + grain * 0.14) * var * (1.0 - plank_seam * 0.55),
        (0.25 + grain * 0.09) * var * (1.0 - plank_seam * 0.55),
        (0.13 + grain * 0.05) * var * (1.0 - plank_seam * 0.55),
    ], axis=-1)
    _save_pbr_set("tn_cedar_plank", alb, h, np.full((size, size), 0.05, np.float32), zeros3, 3.4)

    # 9. Anunnaki pearl-titanium alloy hull
    f1 = _tileable_fbm(size, 901, 4, 8)
    px = np.minimum(np.mod(uu * 4.0, 1.0), 1.0 - np.mod(uu * 4.0, 1.0))
    py = np.minimum(np.mod(vv * 4.0, 1.0), 1.0 - np.mod(vv * 4.0, 1.0))
    groove = np.clip(1.0 - np.minimum(px, py) * 36.0, 0, 1)
    h = np.clip(0.70 + f1 * 0.18 - groove * 0.48, 0, 1)
    alb = np.stack([
        0.58 + f1 * 0.14 - groove * 0.20,
        0.64 + f1 * 0.14 - groove * 0.18,
        0.72 + f1 * 0.14 - groove * 0.15,
    ], axis=-1)
    emi = np.stack([groove * 0.04, groove * 0.16, groove * 0.22], axis=-1)
    _save_pbr_set("tn_titanium_alloy", alb, h, np.clip(0.72 - groove * 0.25, 0, 1), emi, 2.6)

    # 10. Anunnaki solar gold trim
    f1 = _tileable_fbm(size, 1001, 4, 10)
    brush = 0.5 + 0.5 * np.sin((uu * 64.0 + f1 * 2.0) * math.pi * 2.0)
    h = np.clip(0.65 + f1 * 0.20 + brush * 0.15, 0, 1)
    alb = np.stack([
        0.84 + f1 * 0.12,
        0.65 + f1 * 0.14,
        0.24 + f1 * 0.10,
    ], axis=-1)
    emi = np.stack([brush * 0.12, brush * 0.09, brush * 0.02], axis=-1)
    _save_pbr_set("tn_solar_gold", alb, h, np.full((size, size), 0.90, np.float32), emi, 2.0)

    # 11. Holographic cyan-emerald energy grid
    f1 = _tileable_fbm(size, 1101, 4, 8)
    hx = np.clip(1.0 - np.minimum(np.mod(uu * 8.0, 1.0), 1.0 - np.mod(uu * 8.0, 1.0)) * 22.0, 0, 1)
    hy = np.clip(1.0 - np.minimum(np.mod(vv * 8.0, 1.0), 1.0 - np.mod(vv * 8.0, 1.0)) * 22.0, 0, 1)
    grid_line = np.maximum(hx, hy)
    h = np.clip(0.50 + f1 * 0.25 + grid_line * 0.25, 0, 1)
    alb = np.stack([
        0.10 + grid_line * 0.26,
        0.74 + grid_line * 0.24,
        0.88 + grid_line * 0.12,
    ], axis=-1)
    emi = np.stack([0.12 + grid_line * 0.30, 0.72 + grid_line * 0.28, 0.90 + grid_line * 0.10], axis=-1)
    _save_pbr_set("tn_holo_cyan", alb, h, np.full((size, size), 0.35, np.float32), emi, 1.8)

    # 12. Archon obsidian void-steel with crimson veins
    f1 = _tileable_fbm(size, 1201, 5, 6)
    f2 = _tileable_fbm(size, 1202, 4, 16)
    px = np.minimum(np.mod(uu * 4.0, 1.0), 1.0 - np.mod(uu * 4.0, 1.0))
    py = np.minimum(np.mod(vv * 6.0, 1.0), 1.0 - np.mod(vv * 6.0, 1.0))
    rib = np.clip(1.0 - np.minimum(px, py) * 28.0, 0, 1)
    vein = np.clip(1.0 - np.abs(f1 * 2.0 - 1.0) * 9.0, 0, 1) * 0.7 + rib * 0.3
    h = np.clip(0.55 + f2 * 0.28 - rib * 0.38, 0, 1)
    alb = np.stack([
        0.11 + f2 * 0.08 + vein * 0.42,
        0.09 + f2 * 0.07 + vein * 0.06,
        0.14 + f2 * 0.09 + vein * 0.14,
    ], axis=-1)
    emi = np.stack([vein * 0.92, vein * 0.12, vein * 0.24], axis=-1)
    _save_pbr_set("tn_archon_obsidian", alb, h, np.clip(0.76 - vein * 0.25, 0, 1), emi, 3.6)

    # 13. Archon crimson-magenta crystal core
    f1 = _tileable_fbm(size, 1301, 4, 8)
    facet = np.power(1.0 - np.abs(f1 * 2.0 - 1.0), 2.0)
    h = np.clip(0.45 + facet * 0.55, 0, 1)
    alb = np.stack([
        0.82 + facet * 0.18,
        0.12 + facet * 0.22,
        0.26 + facet * 0.26,
    ], axis=-1)
    emi = np.stack([0.85 + facet * 0.15, 0.10 + facet * 0.25, 0.22 + facet * 0.30], axis=-1)
    _save_pbr_set("tn_archon_crimson", alb, h, np.full((size, size), 0.30, np.float32), emi, 2.5)

    print(f"[Textures] Generated 13 seamless {size}x{size} PBR sets (52 PNGs + .meta) in {time.time() - t0:.2f}s", flush=True)


def build_material_bank() -> list:
    mats = []
    img_cache = {}

    def load_img(filename: str, colorspace: str):
        key = (filename, colorspace)
        if key in img_cache:
            return img_cache[key]
        path = os.path.join(TEX_DIR, filename)
        img = bpy.data.images.load(path, check_existing=True)
        try:
            img.colorspace_settings.name = colorspace
        except Exception:
            pass
        img_cache[key] = img
        return img

    for mname, tex_base, rough, coat, em_str, nrm_str in MATERIAL_SPECS:
        mat = bpy.data.materials.new(name=mname)
        mat.use_nodes = True
        nt = mat.node_tree
        nt.nodes.clear()
        out = nt.nodes.new("ShaderNodeOutputMaterial")
        out.location = (360, 0)
        bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
        bsdf.location = (60, 0)
        bsdf.inputs["Roughness"].default_value = rough
        if "Coat Weight" in bsdf.inputs:
            bsdf.inputs["Coat Weight"].default_value = coat
        if "Specular IOR Level" in bsdf.inputs:
            bsdf.inputs["Specular IOR Level"].default_value = 0.55
        if "Emission Strength" in bsdf.inputs:
            bsdf.inputs["Emission Strength"].default_value = em_str

        t_alb = nt.nodes.new("ShaderNodeTexImage")
        t_alb.location = (-360, 260)
        t_alb.image = load_img(f"{tex_base}_albedo.png", "sRGB")
        nt.links.new(t_alb.outputs["Color"], bsdf.inputs["Base Color"])

        t_met = nt.nodes.new("ShaderNodeTexImage")
        t_met.location = (-360, 20)
        t_met.image = load_img(f"{tex_base}_metallic.png", "Non-Color")
        nt.links.new(t_met.outputs["Color"], bsdf.inputs["Metallic"])

        if em_str > 0.001 and "Emission Color" in bsdf.inputs:
            t_emi = nt.nodes.new("ShaderNodeTexImage")
            t_emi.location = (-360, -220)
            t_emi.image = load_img(f"{tex_base}_emissive.png", "sRGB")
            nt.links.new(t_emi.outputs["Color"], bsdf.inputs["Emission Color"])

        t_nrm = nt.nodes.new("ShaderNodeTexImage")
        t_nrm.location = (-360, -480)
        t_nrm.image = load_img(f"{tex_base}_normal.png", "Non-Color")
        nrm_map = nt.nodes.new("ShaderNodeNormalMap")
        nrm_map.location = (-80, -460)
        nrm_map.inputs["Strength"].default_value = nrm_str
        nt.links.new(t_nrm.outputs["Color"], nrm_map.inputs["Color"])
        nt.links.new(nrm_map.outputs["Normal"], bsdf.inputs["Normal"])

        nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])
        mats.append(mat)
    return mats


# =============================================================================
# WATERTIGHT SCULPTED BMESH PRIMITIVE TOOLKIT (0 OPEN EDGES, 0 NON-MANIFOLD)
# =============================================================================
def _apply_xform(verts, center, rot_euler=None):
    rot = Euler(rot_euler, "XYZ").to_matrix().to_4x4() if rot_euler is not None else Matrix.Identity(4)
    mat = Matrix.Translation(Vector(center)) @ rot
    for v in verts:
        v.co = mat @ v.co


def add_chamfer_box(bm, cx, cy, cz, sx, sy, sz, bevel=0.04, segs=2, mat=0,
                    rot_euler=None, taper_top=1.0, smooth=False):
    tmp = bmesh.new()
    bmesh.ops.create_cube(tmp, size=1.0)
    for v in tmp.verts:
        k = taper_top if v.co.z > 0.0 else 1.0
        v.co.x *= sx * k
        v.co.y *= sy * k
        v.co.z *= sz
    max_b = min(sx * min(1.0, taper_top), sy * min(1.0, taper_top), sz) * 0.34
    b_off = min(bevel, max_b)
    if b_off > 1e-4 and segs > 0:
        bmesh.ops.bevel(
            tmp,
            geom=list(tmp.edges),
            offset=b_off,
            offset_type="OFFSET",
            segments=segs,
            profile=0.5,
            affect="EDGES",
            clamp_overlap=True,
        )
    bmesh.ops.recalc_face_normals(tmp, faces=tmp.faces)
    _apply_xform(tmp.verts, (cx, cy, cz), rot_euler)
    _merge_tmp_into_bm(tmp, bm, mat, smooth)
    tmp.free()


def add_prism(bm, cx, cy, cz, r_bot, r_top, h, segs=8, bevel=0.02, mat=0,
              rot_z=0.0, rot_euler=None, smooth=False):
    tmp = bmesh.new()
    r1 = max(0.008, float(r_bot))
    r2 = max(0.008, float(r_top))
    bmesh.ops.create_cone(
        tmp,
        cap_ends=True,
        cap_tris=False,
        segments=max(5, int(segs)),
        radius1=r1,
        radius2=r2,
        depth=max(0.008, float(h)),
    )
    if abs(rot_z) > 1e-5:
        bmesh.ops.rotate(tmp, verts=tmp.verts, matrix=Matrix.Rotation(rot_z, 3, "Z"))
    max_b = min(r1, r2, h) * 0.25
    b_off = min(bevel, max_b)
    if b_off > 1e-4:
        bmesh.ops.bevel(
            tmp,
            geom=list(tmp.edges),
            offset=b_off,
            offset_type="OFFSET",
            segments=1,
            profile=0.5,
            affect="EDGES",
            clamp_overlap=True,
        )
    bmesh.ops.recalc_face_normals(tmp, faces=tmp.faces)
    _apply_xform(tmp.verts, (cx, cy, cz), rot_euler)
    _merge_tmp_into_bm(tmp, bm, mat, smooth)
    tmp.free()


def add_lathe_closed(bm, profile_rz, segs=16, cx=0.0, cy=0.0, cz=0.0,
                     mat=0, rot_euler=None, twist=0.0, smooth=True, rot_z=0.0):
    """Watertight solid of revolution from list of (r, z) bottom->top (r >= 0.008)."""
    tmp = bmesh.new()
    n = max(6, int(segs))
    rings = []
    num_r = len(profile_rz)
    for idx, (r, z) in enumerate(profile_rz):
        rr = max(0.008, float(r))
        tw = twist * (idx / max(1, num_r - 1))
        ring = []
        for s in range(n):
            a = rot_z + tw + (s / n) * math.tau
            ring.append(tmp.verts.new((math.cos(a) * rr, math.sin(a) * rr, float(z))))
        rings.append(ring)
    for i in range(num_r - 1):
        r0, r1 = rings[i], rings[i + 1]
        for s in range(n):
            sn = (s + 1) % n
            tmp.faces.new((r0[s], r0[sn], r1[sn], r1[s]))
    # Bottom and top watertight caps
    tmp.faces.new(list(reversed(rings[0])))
    tmp.faces.new(list(rings[-1]))
    bmesh.ops.recalc_face_normals(tmp, faces=tmp.faces)
    _apply_xform(tmp.verts, (cx, cy, cz), rot_euler)
    _merge_tmp_into_bm(tmp, bm, mat, smooth)
    tmp.free()


def add_swept_beam(bm, pts, rx, rz, segs=6, mat=0, smooth=False):
    """Watertight polygonal tube swept along a polyline of 3D points."""
    if len(pts) < 2:
        return
    tmp = bmesh.new()
    n = max(4, int(segs))
    vecs = [Vector(p) for p in pts]
    rings = []
    for i, p in enumerate(vecs):
        if i == 0:
            tan = (vecs[1] - vecs[0]).normalized()
        elif i == len(vecs) - 1:
            tan = (vecs[-1] - vecs[-2]).normalized()
        else:
            tan = (vecs[i + 1] - vecs[i - 1]).normalized()
        if tan.length < 1e-6:
            tan = Vector((0, 0, 1))
        up_ref = Vector((0, 0, 1)) if abs(tan.z) < 0.92 else Vector((1, 0, 0))
        side = tan.cross(up_ref).normalized()
        up = side.cross(tan).normalized()
        ring = []
        for s in range(n):
            a = (s / n) * math.tau + (math.pi / n)
            pt = p + side * (math.cos(a) * rx) + up * (math.sin(a) * rz)
            ring.append(tmp.verts.new(pt))
        rings.append(ring)
    for i in range(len(rings) - 1):
        r0, r1 = rings[i], rings[i + 1]
        for s in range(n):
            sn = (s + 1) % n
            tmp.faces.new((r0[s], r0[sn], r1[sn], r1[s]))
    tmp.faces.new(list(reversed(rings[0])))
    tmp.faces.new(list(rings[-1]))
    bmesh.ops.recalc_face_normals(tmp, faces=tmp.faces)
    _merge_tmp_into_bm(tmp, bm, mat, smooth)
    tmp.free()


def add_torus_ring(bm, cx, cy, cz, R, r, maj_segs=20, min_segs=8, mat=0,
                   rot_euler=None, smooth=True):
    tmp = bmesh.new()
    rings = []
    for i in range(maj_segs):
        theta = (i / maj_segs) * math.tau
        ct, st = math.cos(theta), math.sin(theta)
        ring = []
        for j in range(min_segs):
            phi = (j / min_segs) * math.tau
            cp, sp = math.cos(phi), math.sin(phi)
            rr = R + r * cp
            ring.append(tmp.verts.new((rr * ct, rr * st, r * sp)))
        rings.append(ring)
    for i in range(maj_segs):
        r0, r1 = rings[i], rings[(i + 1) % maj_segs]
        for j in range(min_segs):
            jn = (j + 1) % min_segs
            tmp.faces.new((r0[j], r1[j], r1[jn], r0[jn]))
    bmesh.ops.recalc_face_normals(tmp, faces=tmp.faces)
    _apply_xform(tmp.verts, (cx, cy, cz), rot_euler)
    _merge_tmp_into_bm(tmp, bm, mat, smooth)
    tmp.free()


def add_sculpted_crystal(bm, cx, cy, cz, r, h, sides=6, mat=0,
                         rot_euler=None, tip_ratio=0.28):
    """Watertight faceted crystal spire (base at local z=0, tip at z=h)."""
    profile = [
        (r * 0.72, 0.0),
        (r * 1.00, h * 0.22),
        (r * 0.94, h * (1.0 - tip_ratio)),
        (max(0.012, r * 0.14), h),
    ]
    add_lathe_closed(bm, profile, segs=sides, cx=cx, cy=cy, cz=cz,
                     mat=mat, rot_euler=rot_euler, smooth=False)


def add_sculpted_rock(bm, cx, cy, cz, rx, ry, rz, seed=1, subdiv=2,
                      mat=0, strata=0.14, flat_bottom=True):
    """Watertight stratified displaced icosphere boulder/cliff."""
    tmp = bmesh.new()
    bmesh.ops.create_icosphere(tmp, subdivisions=subdiv, radius=1.0)
    rng = random.Random(seed)
    p1, p2, p3 = rng.uniform(0, 6.28), rng.uniform(0, 6.28), rng.uniform(0, 6.28)
    for v in tmp.verts:
        x, y, z = v.co.x, v.co.y, v.co.z
        n1 = math.sin(x * 3.1 + p1) * math.cos(y * 2.9 + p2) * 0.14
        n2 = math.sin(z * 5.2 + p3) * strata
        n3 = math.cos((x - y) * 4.5 + p2) * 0.09
        k = max(0.58, 1.0 + n1 + n2 + n3)
        vx = x * rx * k
        vy = y * ry * k
        vz = z * rz * k
        if flat_bottom and vz < -rz * 0.45:
            vz = -rz * 0.45
        v.co = Vector((vx, vy, vz))
    bmesh.ops.recalc_face_normals(tmp, faces=tmp.faces)
    _apply_xform(tmp.verts, (cx, cy, cz), None)
    _merge_tmp_into_bm(tmp, bm, mat, smooth=False)
    tmp.free()


def add_hollow_rect_frame(bm, cx, cy, cz, outer_x, outer_y, border, h,
                          bevel=0.012, mat=0, rot_euler=None):
    """Watertight hollow frame built from 4 non-overlapping chamfered side bars."""
    hx = outer_x * 0.5
    hy = outer_y * 0.5
    inner_y = max(0.02, outer_y - 2.0 * border)
    # North & South bars (full width)
    add_chamfer_box(bm, cx, cy + hy - border * 0.5, cz, outer_x, border, h, bevel, 1, mat, rot_euler)
    add_chamfer_box(bm, cx, cy - hy + border * 0.5, cz, outer_x, border, h, bevel, 1, mat, rot_euler)
    # East & West inner bars
    add_chamfer_box(bm, cx + hx - border * 0.5, cy, cz, border, inner_y, h, bevel, 1, mat, rot_euler)
    add_chamfer_box(bm, cx - hx + border * 0.5, cy, cz, border, inner_y, h, bevel, 1, mat, rot_euler)


def _merge_tmp_into_bm(tmp, bm, mat_idx: int, smooth: bool):
    vmap = {}
    for v in tmp.verts:
        vmap[v] = bm.verts.new(v.co)
    for f in tmp.faces:
        verts = [vmap[v] for v in f.verts]
        try:
            nf = bm.faces.new(verts)
            nf.material_index = mat_idx
            nf.smooth = smooth
        except ValueError:
            pass


# =============================================================================
# UV & EXPORT HELPERS (PRESERVING PLANAR [0..1] TOP UVS ON TERRAIN TILES!)
# =============================================================================
def _face_uv_area_2d(face, uv_layer) -> float:
    pts = [l[uv_layer].uv for l in face.loops]
    n = len(pts)
    if n < 3:
        return 0.0
    area2 = 0.0
    for i in range(n):
        p0 = pts[i]
        p1 = pts[(i + 1) % n]
        area2 += p0.x * p1.y - p1.x * p0.y
    return abs(area2) * 0.5


def apply_box_uvs(bm, uv_layer, tile_meters: float = 1.6, preserve_existing: bool = True) -> None:
    inv = 1.0 / max(0.15, tile_meters)
    for f in bm.faces:
        if preserve_existing:
            us = [l[uv_layer].uv.x for l in f.loops]
            vs = [l[uv_layer].uv.y for l in f.loops]
            if (max(us) - min(us)) > 1e-4 and (max(vs) - min(vs)) > 1e-4 and _face_uv_area_2d(f, uv_layer) > 1e-6:
                continue
        n = f.normal
        ax, ay, az = abs(n.x), abs(n.y), abs(n.z)
        for l in f.loops:
            co = l.vert.co
            if az >= ax and az >= ay:
                l[uv_layer].uv = (co.x * inv + 0.5, co.y * inv + 0.5)
            elif ax >= ay:
                l[uv_layer].uv = (co.y * inv + 0.5, co.z * inv)
            else:
                l[uv_layer].uv = (co.x * inv + 0.5, co.z * inv)
        if _face_uv_area_2d(f, uv_layer) <= 1e-6:
            n_unit = n.normalized() if n.length > 1e-8 else Vector((0.0, 0.0, 1.0))
            ref = Vector((0.0, 0.0, 1.0)) if abs(n_unit.z) < 0.9 else Vector((1.0, 0.0, 0.0))
            t_u = n_unit.cross(ref).normalized()
            t_v = n_unit.cross(t_u).normalized()
            for l in f.loops:
                co = l.vert.co
                l[uv_layer].uv = (co.dot(t_u) * inv + 0.5, co.dot(t_v) * inv + 0.5)


def apply_tile_top_planar_uvs(bm, uv_layer, top_mat_idx: int) -> None:
    """Map slot 0 upward-facing top cap cleanly to [0..1]x[0..1] across [-0.5..+0.5] XY for world tiling."""
    for f in bm.faces:
        if f.material_index == top_mat_idx and f.normal.z > 0.5:
            for l in f.loops:
                co = l.vert.co
                l[uv_layer].uv = (co.x + 0.5, co.y + 0.5)


def clear_scene() -> None:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.use_denoising = False


def clean_bmesh_topology(bm) -> None:
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bad_faces = [f for f in bm.faces if f.calc_area() < 1e-7]
    if bad_faces:
        bmesh.ops.delete(bm, geom=bad_faces, context="FACES")


def build_blender_mesh_from_bm(name: str, bm, all_mats: list,
                               pinned_slot0_mat: int = None,
                               tile_uv: float = 1.6,
                               auto_smooth_deg: float = 42.0):
    clean_bmesh_topology(bm)
    uv_layer = bm.loops.layers.uv.verify()
    if pinned_slot0_mat is not None:
        apply_tile_top_planar_uvs(bm, uv_layer, pinned_slot0_mat)
    apply_box_uvs(bm, uv_layer, tile_meters=tile_uv, preserve_existing=(pinned_slot0_mat is not None))

    used = sorted({f.material_index for f in bm.faces})
    if pinned_slot0_mat is not None and pinned_slot0_mat in used:
        used.remove(pinned_slot0_mat)
        used.insert(0, pinned_slot0_mat)
    remap = {old_i: new_i for new_i, old_i in enumerate(used)}
    for f in bm.faces:
        f.material_index = remap[f.material_index]

    mesh = bpy.data.meshes.new(f"{name}_Mesh")
    bm.to_mesh(mesh)
    bm.free()
    mesh.use_auto_smooth = True
    mesh.auto_smooth_angle = math.radians(auto_smooth_deg)
    for old_i in used:
        mesh.materials.append(all_mats[old_i])
    return mesh, len(used)


def fit_bm_to_box(bm, target_x: float, target_y: float, target_z: float,
                  mode: str = "grounded"):
    """
    Scale bm cleanly to exact target Blender (X, Y, Z) bounds.
      mode='grounded': X,Y centered at 0; min_Z = 0.0, max_Z = target_z
      mode='centered': X,Y,Z centered at 0
      mode='flush_top': X,Y centered at 0; max_Z = 0.0, min_Z = -target_z
    """
    verts = list(bm.verts)
    if not verts:
        raise RuntimeError("Empty bmesh")
    xs = [v.co.x for v in verts]
    ys = [v.co.y for v in verts]
    zs = [v.co.z for v in verts]
    cx = 0.5 * (min(xs) + max(xs))
    cy = 0.5 * (min(ys) + max(ys))
    cz = 0.5 * (min(zs) + max(zs))
    dx = max(1e-5, max(xs) - min(xs))
    dy = max(1e-5, max(ys) - min(ys))
    dz = max(1e-5, max(zs) - min(zs))
    sx = target_x / dx
    sy = target_y / dy
    sz = target_z / dz
    min_z = min(zs)
    max_z = max(zs)
    for v in verts:
        v.co.x = (v.co.x - cx) * sx
        v.co.y = (v.co.y - cy) * sy
        if mode == "grounded":
            v.co.z = (v.co.z - min_z) * sz
        elif mode == "flush_top":
            v.co.z = (v.co.z - max_z) * sz
        else:
            v.co.z = (v.co.z - cz) * sz


def export_selected_fbx(
    asset_id: str,
    objs: list,
    bake_space: bool = True,
    bake_axis_conversion: bool = False,
    preserve_hierarchy: bool = False,
) -> dict:
    for o in bpy.context.scene.objects:
        o.select_set(False)
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]

    os.makedirs(TERRANOVA_ROOT, exist_ok=True)
    fbx_path = os.path.join(TERRANOVA_ROOT, f"{asset_id}.fbx")
    bpy.ops.export_scene.fbx(
        filepath=fbx_path,
        use_selection=True,
        global_scale=1.0,
        apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_ALL",
        use_space_transform=True,
        bake_space_transform=bake_space,
        axis_forward="-Z",
        axis_up="Y",
        object_types={"MESH"},
        use_mesh_modifiers=True,
        mesh_smooth_type="FACE",
        use_tspace=True,
        add_leaf_bones=False,
        bake_anim=False,
        path_mode="RELATIVE",
        embed_textures=False,
    )
    write_fbx_meta(
        fbx_path,
        bake_axis_conversion=bake_axis_conversion,
        preserve_hierarchy=preserve_hierarchy,
    )

    # Stats
    deps = bpy.context.evaluated_depsgraph_get()
    min_v = Vector((1e9, 1e9, 1e9))
    max_v = Vector((-1e9, -1e9, -1e9))
    verts = 0
    tris = 0
    mats = set()
    for o in objs:
        if o.type != "MESH":
            continue
        me = o.data
        verts += len(me.vertices)
        tris += sum(max(1, len(p.vertices) - 2) for p in me.polygons)
        for m in me.materials:
            if m:
                mats.add(m.name)
        mw = o.evaluated_get(deps).matrix_world
        for corner in o.bound_box:
            p = mw @ Vector(corner)
            min_v.x = min(min_v.x, p.x)
            min_v.y = min(min_v.y, p.y)
            min_v.z = min(min_v.z, p.z)
            max_v.x = max(max_v.x, p.x)
            max_v.y = max(max_v.y, p.y)
            max_v.z = max(max_v.z, p.z)

    sx, sy, sz = max_v.x - min_v.x, max_v.y - min_v.y, max_v.z - min_v.z
    fkb = os.path.getsize(fbx_path) / 1024.0
    print(
        f"  [EXPORT] {asset_id:28s} | {verts:5d}v {tris:5d}t | "
        f"Unity(X={sx:5.2f}, Y={sz:5.2f}, Z={sy:5.2f}) minY={min_v.z:+.3f} | "
        f"mats={len(mats)} | {fkb:5.1f} KB",
        flush=True,
    )
    return {
        "id": asset_id,
        "fbx_path": fbx_path,
        "verts": verts,
        "tris": tris,
        "mats": len(mats),
        "unity_dims": (round(sx, 3), round(sz, 3), round(sy, 3)),
        "min_y": round(min_v.z, 4),
    }


def export_single_bm(asset_id: str, bm, target_x: float, target_y: float, target_z: float,
                     mode: str = "grounded", pinned_slot0_mat: int = None,
                     tile_uv: float = 1.6, auto_smooth_deg: float = 42.0) -> dict:
    fit_bm_to_box(bm, target_x, target_y, target_z, mode=mode)
    clear_scene()
    all_mats = build_material_bank()
    mesh, _n = build_blender_mesh_from_bm(
        asset_id, bm, all_mats,
        pinned_slot0_mat=pinned_slot0_mat,
        tile_uv=tile_uv,
        auto_smooth_deg=auto_smooth_deg,
    )
    obj = bpy.data.objects.new(asset_id, mesh)
    bpy.context.collection.objects.link(obj)
    return export_selected_fbx(asset_id, [obj])


# =============================================================================
# 1..7: SCULPTED AAA TERRAIN TILE KITS (1.00 x 1.00 x 1.00 m, grounded Y in [0,1])
# Slot 0 = Top cap planar UV [0..1] | Slot 1+ = Sculpted strata/curb/cliff skirt
# Budget: ~160-340 tris each for smooth 961-tile GPU instancing!
# =============================================================================
def _build_terrain_tile(top_mat: int, skirt_mat: int, accent_mat: int, style: str) -> bmesh.types.BMesh:
    bm = bmesh.new()
    # Sculpted terraced cliff/foundation skirt (watertight stepped profile from Z=0.0 to Z=0.88)
    # Base plinth
    add_chamfer_box(bm, 0.0, 0.0, 0.24, 0.996, 0.996, 0.48, bevel=0.028, segs=1, mat=skirt_mat, taper_top=0.985)
    # Upper strata shoulder ledge
    add_chamfer_box(bm, 0.0, 0.0, 0.67, 0.988, 0.988, 0.40, bevel=0.032, segs=1, mat=skirt_mat, taper_top=1.0)

    # Top walkable cap (slot 0 -> exact 1.00 x 1.00m top face at Z=1.00, planar UV [0..1])
    if style == "water":
        # Recessed basin rim + crisp flush water surface slab at Z=1.00
        add_chamfer_box(bm, 0.0, 0.0, 0.91, 0.998, 0.998, 0.18, bevel=0.018, segs=1, mat=top_mat)
        # Sculpted corner drainage piers
        for sx in (-0.43, 0.43):
            for sy in (-0.43, 0.43):
                add_chamfer_box(bm, sx, sy, 0.42, 0.12, 0.12, 0.78, bevel=0.015, segs=1, mat=accent_mat)
    elif style == "grass":
        # Lush beveled turf overhang cap + mossy corner buttress rocks
        add_chamfer_box(bm, 0.0, 0.0, 0.915, 1.00, 1.00, 0.17, bevel=0.032, segs=1, mat=top_mat)
        for sx, sy in ((-0.44, -0.44), (0.44, -0.44), (-0.44, 0.44), (0.44, 0.44)):
            add_chamfer_box(bm, sx, sy, 0.56, 0.11, 0.11, 0.48, bevel=0.02, segs=1, mat=accent_mat)
    elif style == "soil":
        # Fertile soil cap framed by colonial stone retaining curb ribs
        add_chamfer_box(bm, 0.0, 0.0, 0.92, 1.00, 1.00, 0.16, bevel=0.024, segs=1, mat=top_mat)
        for side in (-0.465, 0.465):
            add_chamfer_box(bm, side, 0.0, 0.78, 0.065, 0.76, 0.12, bevel=0.012, segs=1, mat=accent_mat)
            add_chamfer_box(bm, 0.0, side, 0.78, 0.76, 0.065, 0.12, bevel=0.012, segs=1, mat=accent_mat)
    elif style == "sand":
        # Wind-rippled quartz sand cap + eroded layered sandstone strata bands
        add_chamfer_box(bm, 0.0, 0.0, 0.91, 1.00, 1.00, 0.18, bevel=0.036, segs=1, mat=top_mat)
        add_chamfer_box(bm, 0.0, 0.0, 0.44, 1.00, 1.00, 0.12, bevel=0.020, segs=1, mat=accent_mat)
        add_chamfer_box(bm, 0.0, 0.0, 0.72, 0.992, 0.992, 0.10, bevel=0.018, segs=1, mat=accent_mat)
    elif style == "rock":
        # Faceted chiseled basalt plateau + glowing mineral vein ribs along cliff face
        add_chamfer_box(bm, 0.0, 0.0, 0.915, 1.00, 1.00, 0.17, bevel=0.038, segs=1, mat=top_mat)
        for ang in (0.0, math.pi * 0.5, math.pi, math.pi * 1.5):
            px, py = math.cos(ang) * 0.475, math.sin(ang) * 0.475
            add_chamfer_box(bm, px, py, 0.48, 0.048, 0.22 if abs(px) > 0.1 else 0.048,
                            0.64, bevel=0.01, segs=1, mat=accent_mat,
                            rot_euler=(0.0, 0.0, ang))
    elif style == "mineral":
        # Anunnaki crystalline plaza slab + brushed solar-gold trim collar & cyan conduit band
        add_chamfer_box(bm, 0.0, 0.0, 0.925, 1.00, 1.00, 0.15, bevel=0.025, segs=1, mat=top_mat)
        add_chamfer_box(bm, 0.0, 0.0, 0.77, 1.00, 1.00, 0.09, bevel=0.016, segs=1, mat=accent_mat)
        add_chamfer_box(bm, 0.0, 0.0, 0.56, 0.994, 0.994, 0.07, bevel=0.012, segs=1, mat=MAT_HOLO_CYAN)
    elif style == "lava":
        # Fractured volcanic basalt crust + glowing magma seam collar + corner obsidian buttresses
        add_chamfer_box(bm, 0.0, 0.0, 0.915, 1.00, 1.00, 0.17, bevel=0.032, segs=1, mat=top_mat)
        add_chamfer_box(bm, 0.0, 0.0, 0.50, 0.996, 0.996, 0.14, bevel=0.018, segs=1, mat=accent_mat)
        for sx in (-0.44, 0.44):
            for sy in (-0.44, 0.44):
                add_chamfer_box(bm, sx, sy, 0.44, 0.11, 0.11, 0.68, bevel=0.016, segs=1, mat=skirt_mat)
    return bm


def build_tn_tile_grass():
    return export_single_bm(
        "tn_tile_grass",
        _build_terrain_tile(MAT_EMERALD_TURF, MAT_BASALT_ROCK, MAT_FERTILE_SOIL, "grass"),
        1.0, 1.0, 1.0, mode="grounded", pinned_slot0_mat=MAT_EMERALD_TURF, tile_uv=1.0,
    )


def build_tn_tile_soil():
    return export_single_bm(
        "tn_tile_soil",
        _build_terrain_tile(MAT_FERTILE_SOIL, MAT_BASALT_ROCK, MAT_TITANIUM_HULL, "soil"),
        1.0, 1.0, 1.0, mode="grounded", pinned_slot0_mat=MAT_FERTILE_SOIL, tile_uv=1.0,
    )


def build_tn_tile_sand():
    return export_single_bm(
        "tn_tile_sand",
        _build_terrain_tile(MAT_QUARTZ_SAND, MAT_FERTILE_SOIL, MAT_QUARTZ_SAND, "sand"),
        1.0, 1.0, 1.0, mode="grounded", pinned_slot0_mat=MAT_QUARTZ_SAND, tile_uv=1.0,
    )


def build_tn_tile_rock():
    return export_single_bm(
        "tn_tile_rock",
        _build_terrain_tile(MAT_BASALT_ROCK, MAT_BASALT_ROCK, MAT_CRYSTAL_PLAZA, "rock"),
        1.0, 1.0, 1.0, mode="grounded", pinned_slot0_mat=MAT_BASALT_ROCK, tile_uv=1.0,
    )


def build_tn_tile_water():
    return export_single_bm(
        "tn_tile_water",
        _build_terrain_tile(MAT_LUMINOUS_WATER, MAT_BASALT_ROCK, MAT_TITANIUM_HULL, "water"),
        1.0, 1.0, 1.0, mode="grounded", pinned_slot0_mat=MAT_LUMINOUS_WATER, tile_uv=1.0,
    )


def build_tn_tile_mineral():
    return export_single_bm(
        "tn_tile_mineral",
        _build_terrain_tile(MAT_CRYSTAL_PLAZA, MAT_TITANIUM_HULL, MAT_SOLAR_GOLD, "mineral"),
        1.0, 1.0, 1.0, mode="grounded", pinned_slot0_mat=MAT_CRYSTAL_PLAZA, tile_uv=1.0,
    )


def build_tn_tile_lava():
    return export_single_bm(
        "tn_tile_lava",
        _build_terrain_tile(MAT_LAVA_CRUST, MAT_BASALT_ROCK, MAT_LAVA_CRUST, "lava"),
        1.0, 1.0, 1.0, mode="grounded", pinned_slot0_mat=MAT_LAVA_CRUST, tile_uv=1.0,
    )


# =============================================================================
# 8: COLONIAL SCI-FI BRIDGE (1.6064 x 0.92 x 1.6064 m, deck top Y=0.24m, spans X)
# =============================================================================
def build_tn_colonial_bridge():
    bm = bmesh.new()
    span = 1.6064
    half = span * 0.5
    deck_top = 0.24

    # 1. Submerged basalt-titanium support piers extending cleanly down to Z = 0.0
    for px in (-0.64, 0.64):
        for py in (-0.64, 0.64):
            add_chamfer_box(bm, px, py, 0.09, 0.22, 0.22, 0.18, bevel=0.022, segs=2, mat=MAT_BASALT_ROCK, taper_top=0.86)
            add_chamfer_box(bm, px, py, 0.19, 0.16, 0.16, 0.07, bevel=0.015, segs=1, mat=MAT_TITANIUM_HULL)

    # 2. Arched titanium-gold under-deck girders spanning X on both sides
    for py in (-0.66, 0.0, 0.66):
        pts = []
        for i in range(9):
            t = -1.0 + 2.0 * (i / 8.0)
            x = t * (half - 0.04)
            z = 0.08 + 0.095 * (1.0 - t * t)
            pts.append((x, py, z))
        add_swept_beam(bm, pts, 0.045, 0.055, segs=6, mat=MAT_TITANIUM_HULL if py == 0.0 else MAT_SOLAR_GOLD)

    # 3. Structural sub-frame & 10 sculpted cedar deck planks (top surface strictly at Z = 0.24m)
    add_chamfer_box(bm, 0.0, 0.0, 0.185, span, 1.46, 0.045, bevel=0.010, segs=1, mat=MAT_TITANIUM_HULL)
    num_planks = 10
    plank_w = (span - 0.06) / num_planks
    for i in range(num_planks):
        px = -half + 0.03 + (i + 0.5) * plank_w
        add_chamfer_box(bm, px, 0.0, deck_top - 0.025, plank_w * 0.90, 1.38, 0.050,
                        bevel=0.008, segs=1, mat=MAT_CEDAR_PLANK)

    # 4. Side safety curbs, glowing cyan edge strip, stanchion posts, arched top rails & corner lanterns (along +/-Y in Blender = +/-Z in Unity)
    for side in (-1.0, 1.0):
        ry = side * 0.725
        # Side curb beam
        add_chamfer_box(bm, 0.0, ry, 0.255, span, 0.14, 0.11, bevel=0.016, segs=2, mat=MAT_TITANIUM_HULL)
        # Luminous cyan guide line
        add_chamfer_box(bm, 0.0, side * 0.655, 0.285, span * 0.94, 0.028, 0.032, bevel=0.006, segs=1, mat=MAT_HOLO_CYAN)
        # 4 sculpted stanchion posts + lantern finials at ends
        for idx, px in enumerate((-0.70, -0.23, 0.23, 0.70)):
            is_end = idx in (0, 3)
            post_h = 0.54 if is_end else 0.44
            add_chamfer_box(bm, px, ry, 0.30 + post_h * 0.5, 0.085 if is_end else 0.062,
                            0.085 if is_end else 0.062, post_h, bevel=0.012, segs=1, mat=MAT_TITANIUM_HULL, taper_top=0.84)
            add_chamfer_box(bm, px, ry, 0.30 + post_h + 0.025, 0.105 if is_end else 0.075,
                            0.105 if is_end else 0.075, 0.045, bevel=0.008, segs=1, mat=MAT_SOLAR_GOLD)
            if is_end:
                # Glowing colonial beacon lantern crown (total height 0.92m)
                add_prism(bm, px, ry, 0.875, 0.042, 0.034, 0.075, segs=6, bevel=0.006, mat=MAT_HOLO_CYAN)
                add_prism(bm, px, ry, 0.910, 0.052, 0.016, 0.024, segs=6, bevel=0.004, mat=MAT_SOLAR_GOLD)
        # Arched top brass handrail & mid titanium tension bar
        top_pts = []
        mid_pts = []
        for i in range(9):
            t = -1.0 + 2.0 * (i / 8.0)
            x = t * 0.71
            top_pts.append((x, ry, 0.74 + 0.075 * (1.0 - t * t)))
            mid_pts.append((x, ry, 0.52 + 0.035 * (1.0 - t * t)))
        add_swept_beam(bm, top_pts, 0.028, 0.030, segs=6, mat=MAT_SOLAR_GOLD)
        add_swept_beam(bm, mid_pts, 0.018, 0.018, segs=6, mat=MAT_HOLO_CYAN)

    return export_single_bm("tn_colonial_bridge", bm, 1.6064, 1.6064, 0.92, mode="grounded", tile_uv=1.4)


# =============================================================================
# 9: BASE BUILD PAD TILE (1.00 x 0.08 x 1.00 m grounded)
# =============================================================================
def build_tn_base_pad():
    bm = bmesh.new()
    # Chamfered octagonal-cornered pad plate
    add_chamfer_box(bm, 0.0, 0.0, 0.022, 0.96, 0.96, 0.044, bevel=0.014, segs=1, mat=MAT_TITANIUM_HULL)
    # Recessed glowing holographic energy grid inset
    add_hollow_rect_frame(bm, 0.0, 0.0, 0.052, 0.86, 0.86, 0.055, 0.024, bevel=0.006, mat=MAT_HOLO_CYAN)
    # Crosshair conduit lines
    add_chamfer_box(bm, 0.0, 0.0, 0.048, 0.72, 0.032, 0.018, bevel=0.004, segs=1, mat=MAT_HOLO_CYAN)
    add_chamfer_box(bm, 0.0, 0.0, 0.048, 0.032, 0.72, 0.018, bevel=0.004, segs=1, mat=MAT_HOLO_CYAN)
    # 4 corner solar-gold locking brackets
    for sx in (-1.0, 1.0):
        for sy in (-1.0, 1.0):
            add_chamfer_box(bm, sx * 0.42, sy * 0.42, 0.056, 0.16, 0.16, 0.048, bevel=0.010, segs=1, mat=MAT_SOLAR_GOLD)
    return export_single_bm("tn_base_pad", bm, 1.00, 1.00, 0.08, mode="grounded", tile_uv=1.0)


# =============================================================================
# 10: ARTICULATED COLLECTOR RIG (1.80 x 1.35 x 2.10 m grounded, facing Unity +Z = Blender -Y)
# Multi-object hierarchy:
#   Collector_ChassisRoot
#     ├── Collector_DynamicMagneticSphere
#     └── Collector_Leg_{FL,FR,RL,RR}_Hip -> Collector_Leg_{FL,FR,RL,RR}_Knee
# =============================================================================
def _build_magnetic_pod_bm(radius: float = 0.425) -> bmesh.types.BMesh:
    bm = bmesh.new()
    # Faceted inner glowing ore core
    add_sculpted_rock(bm, 0.0, 0.0, 0.0, radius * 0.56, radius * 0.56, radius * 0.56,
                      seed=77, subdiv=2, mat=MAT_HOLO_CYAN, strata=0.10, flat_bottom=False)
    # 3 orthogonal solar-gold gyroscopic containment rings
    add_torus_ring(bm, 0.0, 0.0, 0.0, radius * 0.90, radius * 0.075, 22, 8, mat=MAT_SOLAR_GOLD)
    add_torus_ring(bm, 0.0, 0.0, 0.0, radius * 0.84, radius * 0.065, 22, 8, mat=MAT_TITANIUM_HULL,
                   rot_euler=(math.radians(62.0), math.radians(22.0), 0.0))
    add_torus_ring(bm, 0.0, 0.0, 0.0, radius * 0.80, radius * 0.060, 22, 8, mat=MAT_SOLAR_GOLD,
                   rot_euler=(math.radians(-58.0), math.radians(-30.0), math.radians(40.0)))
    # 6 crystalline containment emitter nodes on cardinal axes
    for ax in (
        (radius * 0.88, 0, 0, (0, math.pi * 0.5, 0)),
        (-radius * 0.88, 0, 0, (0, -math.pi * 0.5, 0)),
        (0, radius * 0.88, 0, (-math.pi * 0.5, 0, 0)),
        (0, -radius * 0.88, 0, (math.pi * 0.5, 0, 0)),
        (0, 0, radius * 0.88, (0, 0, 0)),
        (0, 0, -radius * 0.88, (math.pi, 0, 0)),
    ):
        add_prism(bm, ax[0], ax[1], ax[2], radius * 0.15, radius * 0.08, radius * 0.14,
                  segs=6, bevel=0.01, mat=MAT_TITANIUM_HULL, rot_euler=ax[3])
    return bm


def build_tn_collector_rig():
    clear_scene()
    all_mats = build_material_bank()

    # 1. Collector_ChassisRoot (origin at Blender (0, 0, 0.62))
    bm_ch = bmesh.new()
    # Sleek armored teardrop carapace + lower engine core
    add_lathe_closed(
        bm_ch,
        [(0.34, -0.18), (0.50, -0.06), (0.54, 0.14), (0.46, 0.36), (0.30, 0.52), (0.14, 0.60)],
        segs=12, cx=0.0, cy=0.06, cz=0.0, mat=MAT_TITANIUM_HULL, smooth=True,
    )
    # Armored dorsal ridge spine & solar-gold collar
    add_chamfer_box(bm_ch, 0.0, 0.12, 0.42, 0.34, 0.86, 0.24, bevel=0.04, segs=2, mat=MAT_TITANIUM_HULL, taper_top=0.72)
    add_torus_ring(bm_ch, 0.0, 0.06, 0.12, 0.53, 0.048, 20, 8, mat=MAT_SOLAR_GOLD)
    # Forward optic sensor visor (facing -Y in Blender = +Z in Unity!)
    add_chamfer_box(bm_ch, 0.0, -0.44, 0.22, 0.44, 0.14, 0.16, bevel=0.025, segs=2, mat=MAT_HOLO_CYAN)
    # Twin forward magnetic tractor prongs framing the ore pod
    for sx in (-0.28, 0.28):
        pts = [(sx * 0.9, -0.34, 0.06), (sx * 1.15, -0.66, 0.08), (sx * 0.95, -0.96, 0.02)]
        add_swept_beam(bm_ch, pts, 0.055, 0.065, segs=6, mat=MAT_SOLAR_GOLD)
        add_prism(bm_ch, sx * 0.95, -0.98, 0.02, 0.065, 0.035, 0.10, segs=6, bevel=0.008,
                  mat=MAT_HOLO_CYAN, rot_euler=(math.pi * 0.5, 0, 0))
    # Rear reactor core & twin thruster vents (+Y in Blender = -Z in Unity)
    add_prism(bm_ch, 0.0, 0.56, 0.18, 0.22, 0.16, 0.22, segs=8, bevel=0.02,
              mat=MAT_ARCHON_OBSIDIAN, rot_euler=(math.pi * 0.5, 0, 0))
    add_prism(bm_ch, 0.0, 0.68, 0.18, 0.14, 0.12, 0.06, segs=8, bevel=0.01,
              mat=MAT_HOLO_CYAN, rot_euler=(math.pi * 0.5, 0, 0))
    # Dorsal collector antenna mast (top reaches 0.62 + 0.73 = 1.35m)
    add_prism(bm_ch, 0.0, 0.22, 0.62, 0.05, 0.025, 0.22, segs=6, bevel=0.005, mat=MAT_SOLAR_GOLD)
    add_torus_ring(bm_ch, 0.0, 0.22, 0.70, 0.11, 0.018, 14, 6, mat=MAT_HOLO_CYAN)

    m_ch, _ = build_blender_mesh_from_bm("Collector_ChassisRoot", bm_ch, all_mats, tile_uv=1.2)
    obj_ch = bpy.data.objects.new("Collector_ChassisRoot", m_ch)
    obj_ch.location = Vector((0.0, 0.0, 0.62))
    bpy.context.collection.objects.link(obj_ch)

    # 2. Collector_DynamicMagneticSphere (child of ChassisRoot at local (0, -0.84, 0.02))
    bm_sp = _build_magnetic_pod_bm(0.28)
    m_sp, _ = build_blender_mesh_from_bm("Collector_DynamicMagneticSphere", bm_sp, all_mats, tile_uv=1.0)
    obj_sp = bpy.data.objects.new("Collector_DynamicMagneticSphere", m_sp)
    obj_sp.parent = obj_ch
    obj_sp.location = Vector((0.0, -0.84, 0.02))
    bpy.context.collection.objects.link(obj_sp)

    objs = [obj_ch, obj_sp]

    # 3. Four Articulated Spider Legs (Hip -> Knee), grounded cleanly at world Z = 0.0!
    leg_specs = [
        ("FL", -0.34, -0.24, -0.38, -0.22),
        ("FR",  0.34, -0.24,  0.38, -0.22),
        ("RL", -0.34,  0.30, -0.38,  0.26),
        ("RR",  0.34,  0.30,  0.38,  0.26),
    ]
    for leg_id, hx, hy, kx_off, ky_off in leg_specs:
        # Hip joint & armored femur extending from (0,0,0) to (kx_off, ky_off, +0.18)
        bm_hip = bmesh.new()
        add_prism(bm_hip, 0.0, 0.0, 0.0, 0.10, 0.09, 0.14, segs=8, bevel=0.015, mat=MAT_SOLAR_GOLD)
        add_swept_beam(bm_hip, [(0.0, 0.0, 0.0), (kx_off * 0.5, ky_off * 0.5, 0.13), (kx_off, ky_off, 0.18)],
                       0.068, 0.082, segs=6, mat=MAT_TITANIUM_HULL)
        add_swept_beam(bm_hip, [(0.0, 0.0, -0.04), (kx_off * 0.85, ky_off * 0.85, 0.10)],
                       0.028, 0.028, segs=6, mat=MAT_SOLAR_GOLD)
        m_hip, _ = build_blender_mesh_from_bm(f"Collector_Leg_{leg_id}_Hip", bm_hip, all_mats, tile_uv=1.0)
        o_hip = bpy.data.objects.new(f"Collector_Leg_{leg_id}_Hip", m_hip)
        o_hip.parent = obj_ch
        o_hip.location = Vector((hx, hy, -0.06))
        bpy.context.collection.objects.link(o_hip)
        objs.append(o_hip)

        # Knee joint & tibia leg descending from local (0,0,0) (world Z = 0.62 - 0.06 + 0.18 = 0.74) down to world Z = 0.0!
        bm_kn = bmesh.new()
        sx = 1.0 if hx > 0 else -1.0
        sy = 1.0 if hy > 0 else -1.0
        add_prism(bm_kn, 0.0, 0.0, 0.0, 0.085, 0.075, 0.12, segs=8, bevel=0.012, mat=MAT_HOLO_CYAN)
        add_swept_beam(bm_kn, [(0.0, 0.0, 0.0), (sx * 0.12, sy * 0.09, -0.34), (sx * 0.08, sy * 0.07, -0.68)],
                       0.054, 0.064, segs=6, mat=MAT_TITANIUM_HULL)
        # Armored gold footpad resting cleanly at local Z = -0.74 -> world Z = 0.000!
        add_prism(bm_kn, sx * 0.08, sy * 0.07, -0.70, 0.11, 0.075, 0.08, segs=6, bevel=0.012, mat=MAT_SOLAR_GOLD)
        m_kn, _ = build_blender_mesh_from_bm(f"Collector_Leg_{leg_id}_Knee", bm_kn, all_mats, tile_uv=1.0)
        o_kn = bpy.data.objects.new(f"Collector_Leg_{leg_id}_Knee", m_kn)
        o_kn.parent = o_hip
        o_kn.location = Vector((kx_off, ky_off, 0.18))
        bpy.context.collection.objects.link(o_kn)
        objs.append(o_kn)

    bpy.context.view_layer.update()
    # Multi-object articulated rig keeps bake_space=False in FBX while setting
    # bakeAxisConversion=1 & preserveHierarchy=1 in Unity's .fbx.meta so all 10 nodes
    # import in native Unity Y-up/+Z-forward with Collector_ChassisRoot preserved as child!
    return export_selected_fbx(
        "tn_collector_rig",
        objs,
        bake_space=False,
        bake_axis_conversion=True,
        preserve_hierarchy=True,
    )


# =============================================================================
# 11: MAGNETIC ORE POD (0.85 x 0.85 x 0.85 m, CENTERED at (0,0,0))
# =============================================================================
def build_tn_magnetic_ore_pod():
    bm = _build_magnetic_pod_bm(0.425)
    return export_single_bm("tn_magnetic_ore_pod", bm, 0.85, 0.85, 0.85, mode="centered", tile_uv=1.0)


# =============================================================================
# 12: ORE CRYSTAL NODE (2.40 x 2.60 x 2.40 m grounded, includes DynamicBioCore child!)
# =============================================================================
def build_tn_ore_crystal_node():
    clear_scene()
    all_mats = build_material_bank()

    bm_base = bmesh.new()
    # Sculpted stratified basalt deposit mound (grounded Z = 0.0)
    add_sculpted_rock(bm_base, 0.0, 0.0, 0.42, 1.15, 1.08, 0.72, seed=120, subdiv=2, mat=MAT_BASALT_ROCK, strata=0.16)
    add_sculpted_rock(bm_base, -0.58, 0.42, 0.34, 0.62, 0.56, 0.52, seed=121, subdiv=2, mat=MAT_BASALT_ROCK, strata=0.14)
    add_sculpted_rock(bm_base, 0.56, -0.38, 0.32, 0.58, 0.52, 0.48, seed=122, subdiv=2, mat=MAT_BASALT_ROCK, strata=0.14)
    # Colonial titanium-gold survey collar ring embedded in the deposit
    add_torus_ring(bm_base, 0.0, 0.0, 0.56, 0.92, 0.065, 16, 8, mat=MAT_SOLAR_GOLD)
    # 6 angled mineral crystal spires erupting from the rock massif
    for i in range(6):
        a = (i / 6.0) * math.tau + 0.35
        r_dist = 0.52 + (i % 2) * 0.14
        ch = 1.15 + (i % 3) * 0.32
        add_sculpted_crystal(
            bm_base,
            math.cos(a) * r_dist, math.sin(a) * r_dist, 0.42,
            0.22 + (i % 2) * 0.05, ch, sides=6, mat=MAT_CRYSTAL_PLAZA,
            rot_euler=(math.sin(a) * 0.32, -math.cos(a) * 0.32, a),
        )
    # Ground base so minZ == 0
    zs = [v.co.z for v in bm_base.verts]
    shift = -min(zs)
    for v in bm_base.verts:
        v.co.z += shift
    m_base, _ = build_blender_mesh_from_bm("OreCrystalNode_Base", bm_base, all_mats, tile_uv=1.8)
    o_base = bpy.data.objects.new("OreCrystalNode_Base", m_base)
    bpy.context.collection.objects.link(o_base)

    # Central pulsing crystal spire named DynamicBioCore (total height 2.60m)
    bm_core = bmesh.new()
    add_sculpted_crystal(bm_core, 0.0, 0.0, 0.0, 0.34, 1.85, sides=6, mat=MAT_HOLO_CYAN)
    add_sculpted_crystal(bm_core, 0.22, 0.14, 0.08, 0.20, 1.25, sides=6, mat=MAT_HOLO_CYAN, rot_euler=(0.18, -0.22, 0.4))
    add_sculpted_crystal(bm_core, -0.20, -0.16, 0.08, 0.18, 1.15, sides=6, mat=MAT_HOLO_CYAN, rot_euler=(-0.20, 0.18, 1.1))
    add_torus_ring(bm_core, 0.0, 0.0, 0.85, 0.46, 0.036, 18, 8, mat=MAT_SOLAR_GOLD, rot_euler=(0.24, 0.12, 0.0))
    m_core, _ = build_blender_mesh_from_bm("DynamicBioCore", bm_core, all_mats, tile_uv=1.2)
    o_core = bpy.data.objects.new("DynamicBioCore", m_core)
    # Keep OreCrystalNode_Base and DynamicBioCore as unparented sibling mesh objects with bake_space=True
    # so BOTH nodes export at Lcl Rotation [0,0,0] in Unity Y-up space and DynamicBioCore spins upright around local +Y!
    o_core.location = Vector((0.0, 0.0, 0.74))
    bpy.context.collection.objects.link(o_core)

    bpy.context.view_layer.update()
    return export_selected_fbx("tn_ore_crystal_node", [o_base, o_core], bake_space=True)


# =============================================================================
# 13: COLONY LANDING BEACON (3.60 x 0.55 x 3.60 m grounded)
# =============================================================================
def build_tn_colony_beacon():
    bm = bmesh.new()
    # Stepped octagonal holographic landing ring
    add_torus_ring(bm, 0.0, 0.0, 0.08, 1.66, 0.12, 16, 8, mat=MAT_TITANIUM_HULL)
    add_torus_ring(bm, 0.0, 0.0, 0.15, 1.50, 0.065, 16, 8, mat=MAT_HOLO_CYAN)
    add_torus_ring(bm, 0.0, 0.0, 0.10, 0.96, 0.048, 16, 8, mat=MAT_SOLAR_GOLD)
    # 4 diagonal radial strut arms & corner emitter pylons (height 0.55m)
    for i in range(4):
        a = (i / 4.0) * math.tau + math.pi * 0.25
        ca, sa = math.cos(a), math.sin(a)
        add_chamfer_box(bm, ca * 1.24, sa * 1.24, 0.09, 0.80, 0.16, 0.10, bevel=0.015, segs=1,
                        mat=MAT_TITANIUM_HULL, rot_euler=(0, 0, a))
        # Emitter pylon housing
        add_prism(bm, ca * 1.56, sa * 1.56, 0.24, 0.24, 0.16, 0.42, segs=6, bevel=0.02, mat=MAT_TITANIUM_HULL)
        add_prism(bm, ca * 1.56, sa * 1.56, 0.47, 0.14, 0.08, 0.14, segs=6, bevel=0.01, mat=MAT_HOLO_CYAN)
        add_torus_ring(bm, ca * 1.56, sa * 1.56, 0.36, 0.20, 0.028, 12, 6, mat=MAT_SOLAR_GOLD)
    # Central landing target glyph disc
    add_prism(bm, 0.0, 0.0, 0.05, 0.52, 0.46, 0.08, segs=8, bevel=0.014, mat=MAT_CRYSTAL_PLAZA)
    return export_single_bm("tn_colony_beacon", bm, 3.60, 3.60, 0.55, mode="grounded", tile_uv=1.8)


# =============================================================================
# 14: WHITEBOX ARCHITECTURAL STRUCTURE (1.00 x 1.00 x 1.00 m grounded)
# =============================================================================
def build_tn_whitebox_structure():
    bm = bmesh.new()
    # Base plinth + stepped architectural monolith with recessed tactical panels
    add_chamfer_box(bm, 0.0, 0.0, 0.12, 1.00, 1.00, 0.24, bevel=0.025, segs=1, mat=MAT_BASALT_ROCK)
    add_chamfer_box(bm, 0.0, 0.0, 0.56, 0.94, 0.94, 0.68, bevel=0.032, segs=2, mat=MAT_TITANIUM_HULL)
    add_chamfer_box(bm, 0.0, 0.0, 0.94, 0.98, 0.98, 0.12, bevel=0.022, segs=1, mat=MAT_TITANIUM_HULL)
    # Recessed solar-gold trim collar & side buttress ribs
    add_chamfer_box(bm, 0.0, 0.0, 0.85, 0.96, 0.96, 0.06, bevel=0.010, segs=1, mat=MAT_SOLAR_GOLD)
    for sx in (-0.46, 0.46):
        for sy in (-0.46, 0.46):
            add_chamfer_box(bm, sx, sy, 0.50, 0.09, 0.09, 0.84, bevel=0.014, segs=1, mat=MAT_SOLAR_GOLD)
    return export_single_bm("tn_whitebox_structure", bm, 1.00, 1.00, 1.00, mode="grounded", tile_uv=1.0)


# =============================================================================
# 15: HOLOGRAPHIC BUILD GHOST SCAN COLUMN (1.00 x 1.00 x 1.00 m grounded)
# =============================================================================
def build_tn_build_ghost_holo():
    bm = bmesh.new()
    # Octagonal projector base ring
    add_torus_ring(bm, 0.0, 0.0, 0.055, 0.44, 0.052, 16, 8, mat=MAT_SOLAR_GOLD)
    # Ascending translucent octagonal scan-cage ribs
    for h_frac, rad in ((0.22, 0.46), (0.48, 0.42), (0.74, 0.37), (0.95, 0.30)):
        add_torus_ring(bm, 0.0, 0.0, h_frac, rad, 0.028, 8, 6, mat=MAT_HOLO_CYAN)
    # 8 vertical chevron projector struts tapering cleanly upward
    for i in range(8):
        a = (i / 8.0) * math.tau
        ca, sa = math.cos(a), math.sin(a)
        pts = [(ca * 0.45, sa * 0.45, 0.05), (ca * 0.41, sa * 0.41, 0.50), (ca * 0.30, sa * 0.30, 0.96)]
        add_swept_beam(bm, pts, 0.022, 0.022, segs=6, mat=MAT_HOLO_CYAN if i % 2 == 0 else MAT_TITANIUM_HULL)
    # Central translucent energy prism column
    add_prism(bm, 0.0, 0.0, 0.50, 0.22, 0.14, 0.92, segs=8, bevel=0.015, mat=MAT_HOLO_CYAN)
    return export_single_bm("tn_build_ghost_holo", bm, 1.00, 1.00, 1.00, mode="grounded", tile_uv=1.0)


# =============================================================================
# 16..19: SURFACE ARENA & TACTICAL PROPS
# =============================================================================
def build_tn_arena_plateau_round():
    bm = bmesh.new()
    # 16-sided stepped obsidian-titanium tactical dais (1.00m diam x 1.00m height)
    add_prism(bm, 0.0, 0.0, 0.16, 0.50, 0.48, 0.32, segs=16, bevel=0.02, mat=MAT_BASALT_ROCK)
    add_prism(bm, 0.0, 0.0, 0.54, 0.47, 0.45, 0.48, segs=16, bevel=0.02, mat=MAT_TITANIUM_HULL)
    add_prism(bm, 0.0, 0.0, 0.90, 0.49, 0.48, 0.20, segs=16, bevel=0.022, mat=MAT_CRYSTAL_PLAZA)
    add_torus_ring(bm, 0.0, 0.0, 0.80, 0.475, 0.025, 16, 6, mat=MAT_HOLO_CYAN)
    # 8 carved radial buttress fins
    for i in range(8):
        a = (i / 8.0) * math.tau
        add_chamfer_box(bm, math.cos(a) * 0.455, math.sin(a) * 0.455, 0.45, 0.08, 0.09, 0.72,
                        bevel=0.012, segs=1, mat=MAT_SOLAR_GOLD, rot_euler=(0, 0, a))
    return export_single_bm("tn_arena_plateau_round", bm, 1.00, 1.00, 1.00, mode="grounded", tile_uv=1.2)


def build_tn_arena_ramp():
    bm = bmesh.new()
    # Ribbed anti-slip ramp deck spanning Blender Y (= Unity Z) with raised safety curbs
    add_chamfer_box(bm, 0.0, 0.0, 0.34, 0.88, 0.98, 0.64, bevel=0.025, segs=1, mat=MAT_TITANIUM_HULL)
    # 7 anti-slip deck tread ribs
    for i in range(7):
        py = -0.40 + i * (0.80 / 6.0)
        add_chamfer_box(bm, 0.0, py, 0.72, 0.78, 0.065, 0.14, bevel=0.010, segs=1, mat=MAT_BASALT_ROCK)
    # Side armored safety curbs + glowing cyan edge rails
    for sx in (-0.455, 0.455):
        add_chamfer_box(bm, sx, 0.0, 0.56, 0.09, 0.99, 0.84, bevel=0.016, segs=1, mat=MAT_SOLAR_GOLD)
        add_chamfer_box(bm, sx * 0.88, 0.0, 0.92, 0.032, 0.94, 0.14, bevel=0.006, segs=1, mat=MAT_HOLO_CYAN)
    return export_single_bm("tn_arena_ramp", bm, 1.00, 1.00, 1.00, mode="grounded", tile_uv=1.0)


def build_tn_arena_border_pylon():
    bm = bmesh.new()
    # Energy-barrier rail segment spanning X with twin end-pylons
    add_chamfer_box(bm, 0.0, 0.0, 0.16, 0.98, 0.84, 0.32, bevel=0.025, segs=1, mat=MAT_TITANIUM_HULL)
    # Twin end emitter pylons
    for sx in (-0.42, 0.42):
        add_chamfer_box(bm, sx, 0.0, 0.54, 0.16, 0.92, 0.84, bevel=0.020, segs=1, mat=MAT_SOLAR_GOLD, taper_top=0.82)
        add_prism(bm, sx, 0.0, 0.96, 0.08, 0.05, 0.10, segs=6, bevel=0.008, mat=MAT_HOLO_CYAN)
    # Twin horizontal holographic energy barrier rails
    add_chamfer_box(bm, 0.0, 0.0, 0.54, 0.76, 0.24, 0.14, bevel=0.014, segs=1, mat=MAT_HOLO_CYAN)
    add_chamfer_box(bm, 0.0, 0.0, 0.78, 0.76, 0.20, 0.12, bevel=0.012, segs=1, mat=MAT_HOLO_CYAN)
    return export_single_bm("tn_arena_border_pylon", bm, 1.00, 1.00, 1.00, mode="grounded", tile_uv=1.0)


def build_tn_tile_highlight_frame():
    bm = bmesh.new()
    # Hollow beveled tactical perimeter frame lying flat on XZ (grounded Y in [0, 0.05])
    add_hollow_rect_frame(bm, 0.0, 0.0, 0.018, 0.98, 0.98, 0.075, 0.032, bevel=0.006, mat=MAT_HOLO_CYAN)
    # 4 raised corner chevrons
    for sx in (-1.0, 1.0):
        for sy in (-1.0, 1.0):
            add_chamfer_box(bm, sx * 0.42, sy * 0.48, 0.032, 0.16, 0.045, 0.036, bevel=0.006, segs=1, mat=MAT_SOLAR_GOLD)
            add_chamfer_box(bm, sx * 0.48, sy * 0.42, 0.032, 0.045, 0.16, 0.036, bevel=0.006, segs=1, mat=MAT_SOLAR_GOLD)
    return export_single_bm("tn_tile_highlight_frame", bm, 1.00, 1.00, 0.05, mode="grounded", tile_uv=1.0)


# =============================================================================
# 20..30: PLANETARY CONQUEST RTS PROPS & ARCHON FALLBACK STRUCTURES
# =============================================================================
def build_tn_rts_lane_tile():
    """6.0 x 0.12 x 6.0 m with TOP SURFACE STRICTLY FLUSH AT Y = 0.00m (Y in [-0.12, 0.00])."""
    bm = bmesh.new()
    # Main recessed sovereign basalt roadbed
    add_chamfer_box(bm, 0.0, 0.0, -0.065, 5.96, 5.96, 0.11, bevel=0.02, segs=1, mat=MAT_BASALT_ROCK)
    # 4 inset crystal-plaza flagstones flush at top Z = 0.00
    for sx in (-1.42, 1.42):
        for sy in (-1.42, 1.42):
            add_chamfer_box(bm, sx, sy, -0.035, 2.58, 2.58, 0.07, bevel=0.016, segs=1, mat=MAT_CRYSTAL_PLAZA)
    # Central solar-gold & holo-cyan lane conduit cross flush at Z = 0.00
    add_chamfer_box(bm, 0.0, 0.0, -0.025, 5.72, 0.24, 0.05, bevel=0.008, segs=1, mat=MAT_SOLAR_GOLD)
    add_chamfer_box(bm, 0.0, 0.0, -0.025, 0.24, 5.72, 0.05, bevel=0.008, segs=1, mat=MAT_SOLAR_GOLD)
    add_prism(bm, 0.0, 0.0, -0.025, 0.68, 0.66, 0.05, segs=8, bevel=0.008, mat=MAT_HOLO_CYAN)
    return export_single_bm("tn_rts_lane_tile", bm, 6.00, 6.00, 0.12, mode="flush_top", tile_uv=2.5)


def build_tn_rts_nexus_core():
    """7.6 x 8.8 x 7.6 m grounded obsidian-crimson Archon cathedral citadel."""
    bm = bmesh.new()
    # 1. Massive stepped octagonal citadel podium
    add_prism(bm, 0.0, 0.0, 0.45, 3.80, 3.45, 0.90, segs=8, bevel=0.08, mat=MAT_ARCHON_OBSIDIAN)
    add_prism(bm, 0.0, 0.0, 1.25, 3.15, 2.75, 0.75, segs=8, bevel=0.06, mat=MAT_ARCHON_OBSIDIAN)
    add_torus_ring(bm, 0.0, 0.0, 0.92, 3.22, 0.10, 24, 8, mat=MAT_ARCHON_CRIMSON)

    # 2. Central cathedral spire tower with fluted ribs & crimson reactor core
    add_lathe_closed(
        bm,
        [(2.15, 1.50), (1.92, 3.00), (1.50, 4.60), (1.28, 5.60), (0.85, 6.20)],
        segs=8, cx=0.0, cy=0.0, cz=0.0, mat=MAT_ARCHON_OBSIDIAN, smooth=False,
    )
    # Recessed glowing crimson core crown & levitating void prism (reaches Z = 8.8m)
    add_torus_ring(bm, 0.0, 0.0, 4.40, 1.85, 0.11, 20, 8, mat=MAT_SOLAR_GOLD)
    add_torus_ring(bm, 0.0, 0.0, 6.50, 1.15, 0.09, 20, 8, mat=MAT_ARCHON_CRIMSON, rot_euler=(0.30, 0.0, 0.0))
    add_torus_ring(bm, 0.0, 0.0, 6.50, 1.15, 0.09, 20, 8, mat=MAT_SOLAR_GOLD, rot_euler=(-0.30, 0.25, 0.7))
    # Levitating faceted Archon Void Prism apex
    add_lathe_closed(
        bm,
        [(0.06, 6.35), (0.68, 7.35), (0.48, 8.10), (0.04, 8.80)],
        segs=6, cx=0.0, cy=0.0, cz=0.0, mat=MAT_ARCHON_CRIMSON, smooth=False,
    )

    # 3. 4 towering gothic flying buttresses & corner bastion spires
    for i in range(4):
        a = (i / 4.0) * math.tau + math.pi * 0.25
        ca, sa = math.cos(a), math.sin(a)
        # Corner bastion tower
        add_prism(bm, ca * 2.90, sa * 2.90, 2.35, 0.78, 0.44, 4.40, segs=6, bevel=0.05, mat=MAT_ARCHON_OBSIDIAN)
        add_sculpted_crystal(bm, ca * 2.90, sa * 2.90, 4.40, 0.34, 1.45, sides=6, mat=MAT_ARCHON_CRIMSON)
        # Swept flying buttress arch connecting corner spire to central cathedral
        pts = [
            (ca * 2.85, sa * 2.85, 2.60),
            (ca * 2.35, sa * 2.35, 4.55),
            (ca * 1.45, sa * 1.45, 5.45),
        ]
        add_swept_beam(bm, pts, 0.24, 0.32, segs=6, mat=MAT_ARCHON_OBSIDIAN)
        add_swept_beam(bm, [(p[0], p[1], p[2] + 0.22) for p in pts], 0.08, 0.08, segs=6, mat=MAT_SOLAR_GOLD)

    # 4. 4 cardinal crimson energy portal gates at base
    for i in range(4):
        a = (i / 4.0) * math.tau
        ca, sa = math.cos(a), math.sin(a)
        add_chamfer_box(bm, ca * 2.35, sa * 2.35, 1.75, 0.80, 1.25, 2.20,
                        bevel=0.06, segs=1, mat=MAT_ARCHON_OBSIDIAN, rot_euler=(0, 0, a))
        add_chamfer_box(bm, ca * 2.68, sa * 2.68, 1.72, 0.24, 0.72, 1.65,
                        bevel=0.03, segs=1, mat=MAT_ARCHON_CRIMSON, rot_euler=(0, 0, a))

    return export_single_bm("tn_rts_nexus_core", bm, 7.60, 7.60, 8.80, mode="grounded", tile_uv=2.6)


def build_tn_rts_turret_pylon():
    """3.8 x 7.0 x 3.8 m grounded armored Archon defense spire turret."""
    bm = bmesh.new()
    # Hexagonal armored base plinth
    add_prism(bm, 0.0, 0.0, 0.45, 1.85, 1.48, 0.90, segs=6, bevel=0.06, mat=MAT_ARCHON_OBSIDIAN)
    # Tapered armored spire shaft
    add_lathe_closed(
        bm,
        [(1.25, 0.85), (0.92, 2.40), (0.76, 3.80), (1.08, 4.45), (0.68, 4.95)],
        segs=6, cx=0.0, cy=0.0, cz=0.0, mat=MAT_ARCHON_OBSIDIAN, smooth=False,
    )
    # 3 angular predator blade-fins around shaft + crimson conduit inlay
    for i in range(3):
        a = (i / 3.0) * math.tau
        ca, sa = math.cos(a), math.sin(a)
        pts = [
            (ca * 1.55, sa * 1.55, 0.70),
            (ca * 1.25, sa * 1.25, 3.10),
            (ca * 1.38, sa * 1.38, 5.20),
            (ca * 0.72, sa * 0.72, 6.25),
        ]
        add_swept_beam(bm, pts, 0.16, 0.26, segs=6, mat=MAT_ARCHON_OBSIDIAN)
        add_swept_beam(bm, [(ca * 1.32, sa * 1.32, 1.20), (ca * 1.15, sa * 1.15, 4.70)],
                       0.06, 0.06, segs=6, mat=MAT_SOLAR_GOLD)
    # Rotating-look emitter collar & floating crimson turret crystal head (top 7.0m)
    add_torus_ring(bm, 0.0, 0.0, 4.55, 1.16, 0.10, 18, 8, mat=MAT_SOLAR_GOLD)
    add_lathe_closed(
        bm,
        [(0.06, 4.85), (0.58, 5.75), (0.40, 6.45), (0.04, 7.00)],
        segs=6, cx=0.0, cy=0.0, cz=0.0, mat=MAT_ARCHON_CRIMSON, smooth=False,
    )
    return export_single_bm("tn_rts_turret_pylon", bm, 3.80, 3.80, 7.00, mode="grounded", tile_uv=2.2)


def build_tn_rts_archon_bastion():
    """5.7 x 6.2 x 5.7 m grounded gothic-sci-fi Archon legion bastion/crypt/foundry."""
    bm = bmesh.new()
    # Heavy chamfered bastion foundation
    add_chamfer_box(bm, 0.0, 0.0, 0.45, 5.60, 5.60, 0.90, bevel=0.10, segs=2, mat=MAT_ARCHON_OBSIDIAN, taper_top=0.92)
    # Main fortified gothic hall
    add_chamfer_box(bm, 0.0, 0.0, 2.05, 4.40, 4.40, 2.45, bevel=0.10, segs=2, mat=MAT_ARCHON_OBSIDIAN, taper_top=0.86)
    # Upper reactor vault & angled horned crest roof
    add_prism(bm, 0.0, 0.0, 3.90, 2.10, 1.35, 1.45, segs=8, bevel=0.06, mat=MAT_ARCHON_OBSIDIAN)
    add_torus_ring(bm, 0.0, 0.0, 3.45, 2.25, 0.11, 16, 8, mat=MAT_SOLAR_GOLD)
    add_sculpted_crystal(bm, 0.0, 0.0, 4.40, 0.65, 1.80, sides=6, mat=MAT_ARCHON_CRIMSON)
    # 4 corner war-pylons with crimson forge vents
    for sx in (-2.25, 2.25):
        for sy in (-2.25, 2.25):
            add_chamfer_box(bm, sx, sy, 2.10, 1.05, 1.05, 3.90, bevel=0.07, segs=1, mat=MAT_ARCHON_OBSIDIAN, taper_top=0.74)
            add_chamfer_box(bm, sx, sy, 4.25, 0.56, 0.56, 0.55, bevel=0.04, segs=1, mat=MAT_SOLAR_GOLD)
            add_sculpted_crystal(bm, sx, sy, 4.45, 0.24, 0.85, sides=6, mat=MAT_ARCHON_CRIMSON)
    # Twin front & rear gothic bay gates
    for sy in (-2.28, 2.28):
        add_chamfer_box(bm, 0.0, sy, 1.50, 1.85, 0.65, 2.15, bevel=0.06, segs=1, mat=MAT_ARCHON_OBSIDIAN)
        add_chamfer_box(bm, 0.0, sy * 1.07, 1.45, 1.15, 0.22, 1.55, bevel=0.03, segs=1, mat=MAT_ARCHON_CRIMSON)
    return export_single_bm("tn_rts_archon_bastion", bm, 5.70, 5.70, 6.20, mode="grounded", tile_uv=2.4)


def build_tn_rts_faction_plinth():
    """1.0 x 0.08 x 1.0 m grounded chamfered octagonal tech plinth with glowing conduit ring."""
    bm = bmesh.new()
    add_prism(bm, 0.0, 0.0, 0.030, 0.50, 0.47, 0.060, segs=8, bevel=0.012, mat=MAT_TITANIUM_HULL)
    add_torus_ring(bm, 0.0, 0.0, 0.062, 0.445, 0.018, 16, 6, mat=MAT_HOLO_CYAN)
    for i in range(8):
        a = (i / 8.0) * math.tau
        add_chamfer_box(bm, math.cos(a) * 0.46, math.sin(a) * 0.46, 0.046, 0.09, 0.05, 0.048,
                        bevel=0.008, segs=1, mat=MAT_SOLAR_GOLD, rot_euler=(0, 0, a))
    return export_single_bm("tn_rts_faction_plinth", bm, 1.00, 1.00, 0.08, mode="grounded", tile_uv=1.0)


def build_tn_rts_command_marker():
    """0.9 x 2.2 x 0.9 m grounded fluted holo command standard with winged finial & flowing pennant."""
    bm = bmesh.new()
    # Grounded beacon plinth base
    add_prism(bm, 0.0, 0.0, 0.08, 0.44, 0.32, 0.16, segs=8, bevel=0.02, mat=MAT_TITANIUM_HULL)
    add_torus_ring(bm, 0.0, 0.0, 0.16, 0.34, 0.032, 16, 6, mat=MAT_HOLO_CYAN)
    # Fluted command standard mast
    add_lathe_closed(
        bm,
        [(0.09, 0.14), (0.06, 0.45), (0.048, 1.85), (0.075, 1.98), (0.025, 2.20)],
        segs=8, cx=0.0, cy=0.0, cz=0.0, mat=MAT_SOLAR_GOLD, smooth=True,
    )
    # Winged finial crest
    for sx in (-1.0, 1.0):
        pts = [(0.0, 0.0, 1.92), (sx * 0.18, 0.0, 2.02), (sx * 0.32, 0.0, 2.14)]
        add_swept_beam(bm, pts, 0.025, 0.035, segs=6, mat=MAT_SOLAR_GOLD)
    # Flowing curved holographic energy pennant waving along +X
    for row, z_off in enumerate((1.78, 1.54, 1.30)):
        pts = []
        for s in range(7):
            u = s / 6.0
            x = 0.05 + u * (0.64 - row * 0.08)
            y = math.sin(u * math.pi * 1.6 + row * 0.35) * 0.085
            z = z_off - u * 0.09
            pts.append((x, y, z))
        add_swept_beam(bm, pts, 0.024, 0.085, segs=6, mat=MAT_HOLO_CYAN)
    return export_single_bm("tn_rts_command_marker", bm, 0.90, 0.90, 2.20, mode="grounded", tile_uv=1.2)


def build_tn_rts_cliff_ridge():
    """4.8 x 4.6 x 4.2 m grounded jagged stratified basalt cliff spire with erupting crystal seams."""
    bm = bmesh.new()
    # Multi-tier sculpted craggy basalt massif (subdiv=3 for rich rocky silhouettes)
    add_sculpted_rock(bm, 0.0, 0.0, 1.95, 1.95, 1.65, 2.35, seed=260, subdiv=3, mat=MAT_BASALT_ROCK, strata=0.20)
    add_sculpted_rock(bm, -1.35, 0.45, 1.25, 1.25, 1.15, 1.55, seed=261, subdiv=2, mat=MAT_BASALT_ROCK, strata=0.18)
    add_sculpted_rock(bm, 1.32, -0.42, 1.05, 1.22, 1.10, 1.38, seed=262, subdiv=2, mat=MAT_BASALT_ROCK, strata=0.18)
    add_sculpted_rock(bm, 0.15, -1.05, 0.72, 0.95, 0.85, 0.95, seed=263, subdiv=2, mat=MAT_BASALT_ROCK, strata=0.14)
    # Prominent glowing cyan & crystal seams erupting clearly from the basalt ridge!
    add_sculpted_crystal(bm, 0.42, -0.52, 2.35, 0.42, 2.45, sides=6, mat=MAT_HOLO_CYAN, rot_euler=(0.24, 0.18, 0.35))
    add_sculpted_crystal(bm, -0.95, -0.55, 1.45, 0.34, 1.95, sides=6, mat=MAT_HOLO_CYAN, rot_euler=(-0.28, -0.20, 1.1))
    add_sculpted_crystal(bm, 1.15, 0.38, 1.25, 0.30, 1.75, sides=6, mat=MAT_CRYSTAL_PLAZA, rot_euler=(0.22, -0.26, 2.2))
    return export_single_bm("tn_rts_cliff_ridge", bm, 4.80, 4.20, 4.60, mode="grounded", tile_uv=2.4)


def build_tn_rts_boulder_cluster():
    """3.6 x 2.4 x 3.2 m grounded sculpted basalt outcrop cluster with crystal mineral veins."""
    bm = bmesh.new()
    add_sculpted_rock(bm, -0.22, 0.08, 0.95, 1.38, 1.20, 1.18, seed=270, subdiv=3, mat=MAT_BASALT_ROCK, strata=0.17)
    add_sculpted_rock(bm, 1.08, -0.32, 0.62, 0.92, 0.85, 0.78, seed=271, subdiv=2, mat=MAT_BASALT_ROCK, strata=0.15)
    add_sculpted_rock(bm, -1.02, -0.62, 0.50, 0.78, 0.70, 0.62, seed=272, subdiv=2, mat=MAT_BASALT_ROCK, strata=0.14)
    add_sculpted_rock(bm, 0.35, 0.82, 0.44, 0.66, 0.62, 0.54, seed=273, subdiv=2, mat=MAT_FERTILE_SOIL, strata=0.10)
    # Visible erupting cyan mineral crystals + gold survey spike
    add_sculpted_crystal(bm, 0.25, -0.45, 0.85, 0.28, 1.42, sides=6, mat=MAT_HOLO_CYAN, rot_euler=(0.26, -0.20, 0.5))
    add_sculpted_crystal(bm, -0.58, 0.42, 0.92, 0.22, 1.15, sides=6, mat=MAT_CRYSTAL_PLAZA, rot_euler=(-0.22, 0.18, 1.8))
    return export_single_bm("tn_rts_boulder_cluster", bm, 3.60, 3.20, 2.40, mode="grounded", tile_uv=2.0)


def build_tn_rts_energy_bolt():
    """0.35 x 0.35 x 1.20 m centered along Unity +Z (Blender -Y) faceted plasma lance projectile."""
    bm = bmesh.new()
    # Lathe along local Z then rotate +90deg around X so tip points to Blender -Y (= Unity +Z)
    add_lathe_closed(
        bm,
        [(0.025, -0.60), (0.095, -0.25), (0.145, 0.15), (0.110, 0.38), (0.020, 0.60)],
        segs=6, cx=0.0, cy=0.0, cz=0.0, mat=MAT_HOLO_CYAN,
        rot_euler=(math.pi * 0.5, 0.0, 0.0), smooth=False,
    )
    # 3 swept plasma stabilizer fins
    for i in range(3):
        a = (i / 3.0) * math.tau
        ca, sa = math.cos(a), math.sin(a)
        add_chamfer_box(bm, ca * 0.11, 0.18, sa * 0.11, 0.04, 0.42, 0.13,
                        bevel=0.008, segs=1, mat=MAT_SOLAR_GOLD, rot_euler=(0.0, a, 0.0))
    return export_single_bm("tn_rts_energy_bolt", bm, 0.35, 1.20, 0.35, mode="centered", tile_uv=1.0)


def build_tn_rts_ascension_pillar():
    """1.6 x 4.5 x 1.6 m grounded fluted ascension column with concentric orbital energy rings."""
    bm = bmesh.new()
    # Grounded pedestal
    add_prism(bm, 0.0, 0.0, 0.22, 0.78, 0.62, 0.44, segs=8, bevel=0.03, mat=MAT_TITANIUM_HULL)
    # Central fluted ascending energy beam core
    add_lathe_closed(
        bm,
        [(0.46, 0.40), (0.34, 1.50), (0.28, 3.20), (0.36, 4.10), (0.08, 4.50)],
        segs=8, cx=0.0, cy=0.0, cz=0.0, mat=MAT_HOLO_CYAN, smooth=True,
    )
    # 4 concentric tilted orbital rings climbing the column
    for idx, (z_pos, rad, tilt) in enumerate(((0.95, 0.74, 0.14), (1.95, 0.68, -0.18), (2.95, 0.60, 0.22), (3.85, 0.50, -0.15))):
        add_torus_ring(bm, 0.0, 0.0, z_pos, rad, 0.055, 20, 8,
                       mat=MAT_SOLAR_GOLD if idx % 2 == 0 else MAT_HOLO_CYAN,
                       rot_euler=(tilt, tilt * 0.6, idx * 0.8))
    # 4 ascending vertical rib arcs
    for i in range(4):
        a = (i / 4.0) * math.tau
        ca, sa = math.cos(a), math.sin(a)
        pts = [(ca * 0.62, sa * 0.62, 0.35), (ca * 0.54, sa * 0.54, 2.25), (ca * 0.36, sa * 0.36, 4.25)]
        add_swept_beam(bm, pts, 0.042, 0.042, segs=6, mat=MAT_SOLAR_GOLD)
    return export_single_bm("tn_rts_ascension_pillar", bm, 1.60, 1.60, 4.50, mode="grounded", tile_uv=1.8)


def build_tn_rts_unit_chassis():
    """1.2 x 1.8 x 1.2 m grounded heroic armored sentinel chassis fallback (facing Unity +Z = Blender -Y)."""
    bm = bmesh.new()
    # Sculpted greaves, knee guards & tapered armored boots grounded at Z = 0.0
    for sx in (-0.21, 0.21):
        add_chamfer_box(bm, sx, -0.04, 0.10, 0.21, 0.36, 0.20, bevel=0.03, segs=2, mat=MAT_SOLAR_GOLD, taper_top=0.82)
        add_prism(bm, sx, 0.01, 0.38, 0.11, 0.12, 0.42, segs=8, bevel=0.015, mat=MAT_TITANIUM_HULL)
        add_chamfer_box(bm, sx, -0.11, 0.56, 0.16, 0.10, 0.16, bevel=0.02, segs=1, mat=MAT_SOLAR_GOLD)
        add_prism(bm, sx, 0.01, 0.72, 0.12, 0.13, 0.32, segs=8, bevel=0.015, mat=MAT_TITANIUM_HULL)
    # Tapered waist + armored V-shaped chestplate + dorsal thruster pack
    add_prism(bm, 0.0, 0.0, 0.90, 0.22, 0.26, 0.20, segs=8, bevel=0.02, mat=MAT_BASALT_ROCK)
    add_chamfer_box(bm, 0.0, 0.0, 1.24, 0.62, 0.40, 0.52, bevel=0.055, segs=2, mat=MAT_TITANIUM_HULL, taper_top=1.18)
    add_chamfer_box(bm, 0.0, 0.25, 1.26, 0.40, 0.18, 0.40, bevel=0.03, segs=1, mat=MAT_SOLAR_GOLD, taper_top=0.84)
    # Glowing reactor arc core
    add_prism(bm, 0.0, -0.22, 1.26, 0.12, 0.07, 0.08, segs=6, bevel=0.012,
              mat=MAT_HOLO_CYAN, rot_euler=(math.pi * 0.5, 0, 0))
    # Winged sentinel pauldrons, armored gauntlets & twin forearm energy blades
    for sx in (-0.46, 0.46):
        add_chamfer_box(bm, sx, 0.0, 1.44, 0.30, 0.34, 0.24, bevel=0.04, segs=2, mat=MAT_SOLAR_GOLD, taper_top=0.72,
                        rot_euler=(0.0, -sx * 0.28, 0.0))
        add_prism(bm, sx * 1.04, -0.02, 1.12, 0.095, 0.11, 0.44, segs=8, bevel=0.015, mat=MAT_TITANIUM_HULL)
        # Glowing forearm plasma blade extending forward (-Y)
        add_chamfer_box(bm, sx * 1.08, -0.24, 0.94, 0.045, 0.38, 0.10, bevel=0.01, segs=1, mat=MAT_HOLO_CYAN)
    # Sleek armored helmet + glowing cyan visor + golden crest (top Z = 1.80m)
    add_lathe_closed(
        bm,
        [(0.12, 1.50), (0.19, 1.60), (0.18, 1.72), (0.10, 1.80)],
        segs=8, cx=0.0, cy=0.0, cz=0.0, mat=MAT_TITANIUM_HULL, smooth=True,
    )
    add_chamfer_box(bm, 0.0, -0.16, 1.65, 0.24, 0.07, 0.075, bevel=0.015, segs=1, mat=MAT_HOLO_CYAN)
    add_chamfer_box(bm, 0.0, 0.01, 1.78, 0.065, 0.28, 0.11, bevel=0.015, segs=1, mat=MAT_SOLAR_GOLD)
    return export_single_bm("tn_rts_unit_chassis", bm, 1.20, 1.20, 1.80, mode="grounded", tile_uv=1.2)


ASSET_BUILDERS = [
    ("tn_tile_grass", build_tn_tile_grass),
    ("tn_tile_soil", build_tn_tile_soil),
    ("tn_tile_sand", build_tn_tile_sand),
    ("tn_tile_rock", build_tn_tile_rock),
    ("tn_tile_water", build_tn_tile_water),
    ("tn_tile_mineral", build_tn_tile_mineral),
    ("tn_tile_lava", build_tn_tile_lava),
    ("tn_colonial_bridge", build_tn_colonial_bridge),
    ("tn_base_pad", build_tn_base_pad),
    ("tn_collector_rig", build_tn_collector_rig),
    ("tn_magnetic_ore_pod", build_tn_magnetic_ore_pod),
    ("tn_ore_crystal_node", build_tn_ore_crystal_node),
    ("tn_colony_beacon", build_tn_colony_beacon),
    ("tn_whitebox_structure", build_tn_whitebox_structure),
    ("tn_build_ghost_holo", build_tn_build_ghost_holo),
    ("tn_arena_plateau_round", build_tn_arena_plateau_round),
    ("tn_arena_ramp", build_tn_arena_ramp),
    ("tn_arena_border_pylon", build_tn_arena_border_pylon),
    ("tn_tile_highlight_frame", build_tn_tile_highlight_frame),
    ("tn_rts_lane_tile", build_tn_rts_lane_tile),
    ("tn_rts_nexus_core", build_tn_rts_nexus_core),
    ("tn_rts_turret_pylon", build_tn_rts_turret_pylon),
    ("tn_rts_archon_bastion", build_tn_rts_archon_bastion),
    ("tn_rts_faction_plinth", build_tn_rts_faction_plinth),
    ("tn_rts_command_marker", build_tn_rts_command_marker),
    ("tn_rts_cliff_ridge", build_tn_rts_cliff_ridge),
    ("tn_rts_boulder_cluster", build_tn_rts_boulder_cluster),
    ("tn_rts_energy_bolt", build_tn_rts_energy_bolt),
    ("tn_rts_ascension_pillar", build_tn_rts_ascension_pillar),
    ("tn_rts_unit_chassis", build_tn_rts_unit_chassis),
]


# =============================================================================
# BUILT-IN GEOMETRY & RAW FBX BINARY VERIFIER (--verify)
# =============================================================================
def _count_raw_fbx_nan(fbx_path: str) -> int:
    from io_scene_fbx import parse_fbx
    root_elem, _ver = parse_fbx.parse(fbx_path)
    if root_elem is None:
        return 0
    bad = 0
    stack = [root_elem]
    while stack:
        el = stack.pop()
        if getattr(el, "id", None) == b"Vertices":
            props = getattr(el, "props", None)
            if props:
                arr = np.asarray(props[0], dtype=np.float64)
                if not bool(np.all(np.isfinite(arr))):
                    bad += int(np.sum(~np.isfinite(arr)))
        ch = getattr(el, "elems", None)
        if ch:
            stack.extend(ch)
    return bad


def verify_all_exported(asset_ids: list) -> dict:
    report = {"total": len(asset_ids), "passed": 0, "failed": 0, "assets": {}}
    failures = []
    for aid in asset_ids:
        fbx_path = os.path.join(TERRANOVA_ROOT, f"{aid}.fbx")
        meta_path = fbx_path + ".meta"
        errs = []
        if not os.path.isfile(fbx_path):
            errs.append("missing .fbx")
        if not os.path.isfile(meta_path):
            errs.append("missing .fbx.meta")
        fbytes = os.path.getsize(fbx_path) if os.path.isfile(fbx_path) else 0
        if fbytes < 5120:
            errs.append(f"file_bytes={fbytes} < 5120")
        raw_nan = _count_raw_fbx_nan(fbx_path) if os.path.isfile(fbx_path) else 0
        if raw_nan > 0:
            errs.append(f"raw_fbx_nan={raw_nan}")

        clear_scene()
        bpy.ops.import_scene.fbx(filepath=fbx_path, use_anim=False)
        meshes = [o for o in bpy.context.scene.objects if o.type == "MESH"]
        cams = [o for o in bpy.context.scene.objects if o.type == "CAMERA"]
        lights = [o for o in bpy.context.scene.objects if o.type == "LIGHT"]
        arms = [o for o in bpy.context.scene.objects if o.type == "ARMATURE"]
        if len(meshes) < 1:
            errs.append("mesh_count == 0")
        if cams or lights or arms:
            errs.append(f"unexpected objects cam={len(cams)} light={len(lights)} arm={len(arms)}")

        verts = tris = uv_layers = open_edges = non_man = zero_area = nan_v = uv_degen = 0
        mats = set()
        min_v = Vector((1e9, 1e9, 1e9))
        max_v = Vector((-1e9, -1e9, -1e9))
        obj_names = [o.name for o in meshes]

        for o in meshes:
            me = o.data
            verts += len(me.vertices)
            tris += sum(max(1, len(p.vertices) - 2) for p in me.polygons)
            uv_layers = max(uv_layers, len(me.uv_layers))
            for slot in o.material_slots:
                if slot.material:
                    mats.add(slot.material.name)
            bm = bmesh.new()
            bm.from_mesh(me)
            uv_l = bm.loops.layers.uv.active
            bm.transform(o.matrix_world)
            for v in bm.verts:
                if not (math.isfinite(v.co.x) and math.isfinite(v.co.y) and math.isfinite(v.co.z)):
                    nan_v += 1
                else:
                    min_v.x = min(min_v.x, v.co.x)
                    min_v.y = min(min_v.y, v.co.y)
                    min_v.z = min(min_v.z, v.co.z)
                    max_v.x = max(max_v.x, v.co.x)
                    max_v.y = max(max_v.y, v.co.y)
                    max_v.z = max(max_v.z, v.co.z)
            for e in bm.edges:
                nf = len(e.link_faces)
                if nf == 1:
                    open_edges += 1
                elif nf == 0 or nf > 2:
                    non_man += 1
            for f in bm.faces:
                if f.calc_area() < 1e-8:
                    zero_area += 1
                if uv_l is not None and _face_uv_area_2d(f, uv_l) < 1e-6:
                    uv_degen += 1
            bm.free()

        dims = (round(max_v.x - min_v.x, 3), round(max_v.y - min_v.y, 3), round(max_v.z - min_v.z, 3))
        if verts < 60:
            errs.append(f"verts={verts} < 60")
        if uv_layers < 1:
            errs.append("uv_layers == 0")
        if len(mats) < 2:
            errs.append(f"material_count={len(mats)} < 2")
        if open_edges > 0:
            errs.append(f"open_edges={open_edges}")
        if non_man > 0:
            errs.append(f"non_manifold={non_man}")
        if zero_area > 0:
            errs.append(f"zero_area_faces={zero_area}")
        if uv_degen > 0:
            errs.append(f"uv_degenerate_faces={uv_degen}")
        if nan_v > 0:
            errs.append(f"nan_verts={nan_v}")
        if max(dims) >= 24.0:
            errs.append(f"bounds={dims} >= 24m")

        # Named hierarchy, Unity meta & raw FBX axis-space assertions
        if aid == "tn_collector_rig":
            req = [
                "Collector_ChassisRoot", "Collector_DynamicMagneticSphere",
                "Collector_Leg_FL_Hip", "Collector_Leg_FL_Knee",
                "Collector_Leg_FR_Hip", "Collector_Leg_FR_Knee",
                "Collector_Leg_RL_Hip", "Collector_Leg_RL_Knee",
                "Collector_Leg_RR_Hip", "Collector_Leg_RR_Knee",
            ]
            for rn in req:
                if not any(rn in on for on in obj_names):
                    errs.append(f"missing node {rn}")
            if os.path.isfile(meta_path):
                mtxt = open(meta_path, "r", encoding="utf-8").read()
                if "bakeAxisConversion: 1" not in mtxt:
                    errs.append("tn_collector_rig.fbx.meta missing bakeAxisConversion: 1")
                if "preserveHierarchy: 1" not in mtxt:
                    errs.append("tn_collector_rig.fbx.meta missing preserveHierarchy: 1")
        if aid == "tn_ore_crystal_node":
            if not any("DynamicBioCore" in on for on in obj_names):
                errs.append("missing node DynamicBioCore")
            from io_scene_fbx import parse_fbx
            root_el, _ver = parse_fbx.parse(fbx_path)
            if root_el is not None:
                stack = [root_el]
                while stack:
                    el = stack.pop()
                    if getattr(el, "id", None) == b"Model":
                        m_name = el.props[1].decode("utf-8", "ignore").split("\x00")[0] if len(el.props) > 1 and isinstance(el.props[1], (bytes, bytearray)) else ""
                        if m_name in ("OreCrystalNode_Base", "DynamicBioCore"):
                            for sub in getattr(el, "elems", []) or []:
                                if getattr(sub, "id", None) == b"Properties70":
                                    for p70 in getattr(sub, "elems", []) or []:
                                        if getattr(p70, "id", None) == b"P" and p70.props and p70.props[0] == b"Lcl Rotation":
                                            rx, ry, rz = float(p70.props[4]), float(p70.props[5]), float(p70.props[6])
                                            if max(abs(rx), abs(ry), abs(rz)) > 1e-3:
                                                errs.append(f"{m_name} non-zero Lcl Rotation=({rx:.2f},{ry:.2f},{rz:.2f})")
                    ch = getattr(el, "elems", None)
                    if ch:
                        stack.extend(ch)
        if aid == "tn_rts_lane_tile":
            if abs(max_v.z) > 0.01:
                errs.append(f"lane tile top not flush at 0: max_z={max_v.z:.4f}")

        info = {
            "ok": len(errs) == 0,
            "errors": errs,
            "file_bytes": fbytes,
            "verts": verts,
            "tris": tris,
            "mats": len(mats),
            "uv_layers": uv_layers,
            "open_edges": open_edges,
            "non_manifold": non_man,
            "zero_area": zero_area,
            "uv_degenerate_faces": uv_degen,
            "raw_nan": raw_nan,
            "dims_blender_xyz": dims,
            "min_z": round(min_v.z, 4),
            "max_z": round(max_v.z, 4),
        }
        report["assets"][aid] = info
        if errs:
            report["failed"] += 1
            failures.append((aid, errs))
            print(f"  [VERIFY FAIL] {aid}: {errs}", flush=True)
        else:
            report["passed"] += 1
    print(f"[Verify] {report['passed']}/{report['total']} PASSED ({report['failed']} failed)", flush=True)
    if failures:
        raise RuntimeError(f"Verification failed for {len(failures)} assets: {failures[:5]}")
    return report


# =============================================================================
# CYCLES CPU STUDIO QA CONTACT SHEETS (3 SHEETS x 10 TILES, use_denoising=False)
# =============================================================================
def _configure_studio_scene(scene, tile_res: int = 280, samples: int = 12):
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = samples
    scene.cycles.use_denoising = False
    scene.cycles.use_adaptive_sampling = True
    scene.cycles.adaptive_threshold = 0.06
    scene.cycles.max_bounces = 2
    scene.cycles.diffuse_bounces = 1
    scene.cycles.glossy_bounces = 1
    scene.cycles.transmission_bounces = 1
    scene.cycles.transparent_max_bounces = 2
    scene.cycles.sample_clamp_direct = 6.0
    scene.cycles.sample_clamp_indirect = 3.5
    scene.render.resolution_x = tile_res
    scene.render.resolution_y = tile_res
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = "PNG"
    vt_items = [i.identifier for i in scene.view_settings.bl_rna.properties["view_transform"].enum_items]
    scene.view_settings.view_transform = "AgX" if "AgX" in vt_items else "Filmic"
    scene.view_settings.exposure = 0.28

    world = bpy.data.worlds.new("StudioWorld")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs["Color"].default_value = (0.045, 0.065, 0.105, 1.0)
        bg.inputs["Strength"].default_value = 0.70

    def add_sun(name, col, energy, rot_deg):
        ld = bpy.data.lights.new(name, type="SUN")
        ld.color = col
        ld.energy = energy
        ld.angle = math.radians(10.0)
        lo = bpy.data.objects.new(name, ld)
        lo.rotation_euler = tuple(math.radians(a) for a in rot_deg)
        lo.visible_camera = False
        scene.collection.objects.link(lo)

    add_sun("KeySun", (1.00, 0.96, 0.90), 3.4, (46, 0, 32))
    add_sun("FillSun", (0.70, 0.86, 1.00), 1.6, (34, 0, -125))
    add_sun("RimSun", (0.65, 0.94, 1.00), 2.4, (24, 0, 165))


def render_qa_contact_sheets(asset_ids: list, qa_out: str, verify_report: dict = None) -> list:
    qa_dir = assert_outside_repo(qa_out, "--qa-out")
    tiles_dir = os.path.join(qa_dir, "tiles")
    os.makedirs(tiles_dir, exist_ok=True)
    t0 = time.time()
    tile_paths = {}

    for idx, aid in enumerate(asset_ids):
        fbx_path = os.path.join(TERRANOVA_ROOT, f"{aid}.fbx")
        clear_scene()
        scene = bpy.context.scene
        _configure_studio_scene(scene, tile_res=280, samples=12)

        bpy.ops.import_scene.fbx(filepath=fbx_path, use_anim=False)
        meshes = [o for o in scene.objects if o.type == "MESH"]
        min_v = Vector((1e9, 1e9, 1e9))
        max_v = Vector((-1e9, -1e9, -1e9))
        for o in meshes:
            for c in o.bound_box:
                p = o.matrix_world @ Vector(c)
                min_v.x = min(min_v.x, p.x)
                min_v.y = min(min_v.y, p.y)
                min_v.z = min(min_v.z, p.z)
                max_v.x = max(max_v.x, p.x)
                max_v.y = max(max_v.y, p.y)
                max_v.z = max(max_v.z, p.z)

        ctr = (min_v + max_v) * 0.5
        ext = max_v - min_v
        rad = max(0.35, ext.length * 0.52)

        # Matte dark studio plinth right below min_z
        bm_p = bmesh.new()
        p_rad = max(0.65, max(ext.x, ext.y) * 0.72)
        p_h = max(0.03, rad * 0.05)
        bmesh.ops.create_cone(bm_p, cap_ends=True, cap_tris=False, segments=24,
                              radius1=p_rad, radius2=p_rad * 0.96, depth=p_h)
        m_p = bpy.data.meshes.new("StudioPlinth")
        bm_p.to_mesh(m_p)
        bm_p.free()
        pmat = bpy.data.materials.new("PlinthMat")
        pmat.use_nodes = True
        pbsdf = pmat.node_tree.nodes.get("Principled BSDF")
        if pbsdf:
            pbsdf.inputs["Base Color"].default_value = (0.06, 0.08, 0.11, 1.0)
            pbsdf.inputs["Roughness"].default_value = 0.78
        m_p.materials.append(pmat)
        o_p = bpy.data.objects.new("StudioPlinth", m_p)
        o_p.location = Vector((ctr.x, ctr.y, min_v.z - p_h * 0.5 - 0.002))
        scene.collection.objects.link(o_p)

        # 3/4 studio camera (elevated slightly more for flat pads/lane tiles)
        is_flat = ext.z < max(ext.x, ext.y) * 0.18
        az = math.radians(34.0)
        el = math.radians(44.0 if is_flat else 24.0)
        dist = rad * (2.35 if is_flat else 2.55)
        cam_pos = ctr + Vector((
            math.cos(el) * math.sin(az) * dist,
            -math.cos(el) * math.cos(az) * dist,
            math.sin(el) * dist,
        ))
        cam_d = bpy.data.cameras.new("StudioCam")
        cam_d.lens = 50.0
        cam_d.clip_start = 0.02
        cam_d.clip_end = 500.0
        cam_o = bpy.data.objects.new("StudioCam", cam_d)
        cam_o.location = cam_pos
        cam_o.rotation_euler = (ctr - cam_pos).normalized().to_track_quat("-Z", "Y").to_euler()
        scene.collection.objects.link(cam_o)
        scene.camera = cam_o

        tp = os.path.join(tiles_dir, f"{aid}.png")
        scene.render.filepath = tp
        bpy.ops.render.render(write_still=True)
        tile_paths[aid] = tp
        print(f"  [QA RENDER {idx + 1:2d}/{len(asset_ids)}] {aid}", flush=True)

    # Assemble 3 labeled 5x2 contact sheets (10 tiles each)
    try:
        font_title = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 22)
        font_lbl = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 14)
        font_sub = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf", 11)
    except Exception:
        font_title = font_lbl = font_sub = ImageFont.load_default()

    sheet_paths = []
    sheet_titles = [
        "Terra Nova M4b AAA Kit — Sheet 1/3 (Terrain Tiles, Bridge, Base Pad & Collector Rig)",
        "Terra Nova M4b AAA Kit — Sheet 2/3 (Colony Props, Arena Tactical Kit & RTS Lane)",
        "Terra Nova M4b AAA Kit — Sheet 3/3 (Conquest RTS Archon Structures, Terrain & VFX)",
    ]
    tw, th = 280, 280
    pad = 12
    lbl_h = 44
    hdr_h = 48
    cols = 5

    for s_idx in range(0, len(asset_ids), 10):
        chunk = asset_ids[s_idx:s_idx + 10]
        rows = math.ceil(len(chunk) / cols)
        w = pad + cols * (tw + pad)
        h = hdr_h + pad + rows * (th + lbl_h + pad)
        canvas = Image.new("RGB", (w, h), (14, 19, 28))
        draw = ImageDraw.Draw(canvas)
        s_num = s_idx // 10
        title = sheet_titles[s_num] if s_num < len(sheet_titles) else f"Terra Nova QA Sheet {s_num + 1}"
        draw.rectangle([0, 0, w, hdr_h], fill=(22, 32, 48))
        draw.text((16, 12), title, fill=(140, 238, 255), font=font_title)

        for ci, aid in enumerate(chunk):
            r = ci // cols
            c = ci % cols
            x0 = pad + c * (tw + pad)
            y0 = hdr_h + pad + r * (th + lbl_h + pad)
            im = Image.open(tile_paths[aid]).convert("RGB")
            canvas.paste(im, (x0, y0))
            draw.rectangle([x0, y0 + th, x0 + tw, y0 + th + lbl_h], fill=(24, 31, 44))
            draw.rectangle([x0, y0, x0 + tw - 1, y0 + th + lbl_h - 1], outline=(58, 92, 124), width=1)
            draw.text((x0 + 8, y0 + th + 5), aid, fill=(240, 248, 255), font=font_lbl)
            meta_txt = ""
            if verify_report and aid in verify_report["assets"]:
                a = verify_report["assets"][aid]
                dx, dy, dz = a["dims_blender_xyz"]
                meta_txt = f"V={a['verts']} T={a['tris']} M={a['mats']} | {dx:.2f}x{dz:.2f}x{dy:.2f}m"
            draw.text((x0 + 8, y0 + th + 24), meta_txt, fill=(150, 200, 224), font=font_sub)

        sp = os.path.join(qa_dir, f"terranova_m4b_qa_sheet_{s_num + 1}.png")
        canvas.save(sp, optimize=True)
        sheet_paths.append(sp)
        print(f"[QA Sheet] Saved {sp}", flush=True)

    print(f"[QA] Rendered {len(asset_ids)} assets into {len(sheet_paths)} sheets in {time.time() - t0:.1f}s", flush=True)
    return sheet_paths


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    ap = argparse.ArgumentParser(description="Terra Nova M4b AAA 3D Asset Builder")
    ap.add_argument("--all", action="store_true", help="Generate PBR textures and all 30 FBX models")
    ap.add_argument("--textures", action="store_true", help="Generate procedural PBR textures only")
    ap.add_argument("--only", type=str, default="", help="Comma-separated subset of asset IDs")
    ap.add_argument("--verify", action="store_true", help="Run raw FBX NaN + fresh Blender re-import verifier")
    ap.add_argument("--qa-out", type=str, default="", help="Output directory OUTSIDE repo for Cycles CPU QA sheets")
    args = ap.parse_args(argv)

    if args.qa_out:
        assert_outside_repo(args.qa_out, "--qa-out")

    only_set = {x.strip() for x in args.only.split(",") if x.strip()}
    selected = [(aid, fn) for aid, fn in ASSET_BUILDERS if not only_set or aid in only_set]
    selected_ids = [aid for aid, _ in selected]

    t_start = time.time()
    if args.all or args.textures:
        generate_all_pbr_textures(size=512)

    if args.all or only_set:
        write_folder_meta(TERRANOVA_ROOT)
        print(f"[Build] Exporting {len(selected)} Terra Nova AAA FBXs -> {TERRANOVA_ROOT}", flush=True)
        for _aid, fn in selected:
            fn()

    vrep = None
    if args.verify:
        vrep = verify_all_exported(selected_ids)
        if args.qa_out:
            os.makedirs(args.qa_out, exist_ok=True)
            with open(os.path.join(args.qa_out, "verify_report.json"), "w", encoding="utf-8") as f:
                json.dump(vrep, f, indent=2)

    if args.qa_out:
        render_qa_contact_sheets(selected_ids, args.qa_out, verify_report=vrep)

    print(f"[Done] Terra Nova M4b pipeline completed in {time.time() - t_start:.1f}s", flush=True)


if __name__ == "__main__":
    main()
