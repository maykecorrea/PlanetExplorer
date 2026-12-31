#!/usr/bin/env python3
"""
build_vaelmora_missing_24.py
Procedural AAA Blender 4.0.2 generator for the 24 missing Procedural drop-in assets
listed in Game/Assets/Scripts/Core/VaelMora/VaelMoraAssetSlots.cs:

  - 23 Binary FBX v7400 meshes -> Game/Assets/Resources/Models/VaelMora/<id>.fbx (+ .fbx.meta)
  -  1 Material asset         -> Game/Assets/Resources/Models/VaelMora/env_rio_acido.mat (+ .mat.meta)
  -  3 seamless 512x512 PNGs  -> Game/Assets/Resources/Textures/VaelMora/Map/env_rio_acido_{albedo,normal,roughness}.png (+ .png.meta)

Run directly via system python3 (auto-strips PYENV from PATH and launches /usr/bin/blender):
    python3 BlenderSource/Scripts/build_vaelmora_missing_24.py

Optional args after -- (or direct):
    --only id1,id2   Build a subset without touching other outputs
    --no-render      Skip Cycles AgX contact sheet rendering
    --qa-out PATH    Override contact sheet PNG destination
    --samples N      Cycles CPU samples per tile (default 14)

Technical contract:
  - Binary FBX v7400, 1 joined static mesh (obj.name == slot_id), 0 armatures
  - 0 loose verts, 0 n-gons (triangulated >4-vert faces), clean outward normals
  - Lean 1.5k-6k tris per mesh (~0.2-0.7 MB each; total footprint <= 16 MB)
  - 1 Principled BSDF material (`model`) per FBX with 5 packed/embedded 512x512 PBR maps
  - Grounded z_min = 0.0, facing Blender -Y / Unity +Z, scale (1, 1, 1)
  - .fbx.meta: bakeAxisConversion=0, materialLocation=1, globalScale=1,
    isReadable=0, animationType=0, useFileUnits=1, pure LF, unique 32-hex GUIDs
  -env_rio_acido.mat uses VM_AcidRiver.shader (GUID 2c75eed4d7d67469088b796813cd93b0)
  - Cleans all /tmp scratch directories in finally block
"""

from __future__ import annotations

import os
import shutil
import subprocess
import sys


def _maybe_relaunch_in_blender() -> None:
    try:
        import bpy  # noqa: F401
        return
    except ImportError:
        pass
    env = {k: v for k, v in os.environ.items() if not k.startswith("PYENV")}
    path_parts = [p for p in env.get("PATH", "").split(os.pathsep) if "pyenv" not in p.lower()]
    env["PATH"] = os.pathsep.join(path_parts)
    blender = shutil.which("blender", path=env["PATH"]) or "/usr/bin/blender"
    args = sys.argv[1:]
    cmd = [blender, "--background", "--python-exit-code", "1", "--python", os.path.abspath(__file__), "--", *args]
    raise SystemExit(subprocess.call(cmd, env=env))


_maybe_relaunch_in_blender()

import argparse
import hashlib
import math
import pathlib
import random
import re
import struct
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
MODELS_VM_DIR = RESOURCES_DIR / "Models" / "VaelMora"
TEX_VM_MAP_DIR = RESOURCES_DIR / "Textures" / "VaelMora" / "Map"

ACID_SHADER_GUID = "2c75eed4d7d67469088b796813cd93b0"
TOTAL_BUDGET_BYTES = 16 * 1024 * 1024  # 16 MB hard ceiling

QA_SHEET_DEFAULT = pathlib.Path(
    "/home/antigravity/.gemini/jetski/brain/v1/default/"
    "jetski_remote_agents_3p_devbox/983b108c-e908-451b-a069-fa2ba65ec636/"
    "t2_vaelmora_qa.png"
)

ATLAS_RES = 512
TILE_GRID = 4
TILE_PX = ATLAS_RES // TILE_GRID  # 128
TILE_UV = 1.0 / TILE_GRID         # 0.25
TILE_PAD = 0.018

# Uniform 4x4 UV tile zone naming shared by all 5 atlas families
ZONES: Dict[str, Tuple[int, int]] = {
    "PRIMARY":     (0, 0),
    "SECONDARY":   (1, 0),
    "ACCENT_A":    (2, 0),
    "DARK_STONE":  (3, 0),
    "METAL_TRIM":  (0, 1),
    "METAL_DARK":  (1, 1),
    "GLOW_MAIN":   (2, 1),
    "GLOW_ALT":    (3, 1),
    "ORGANIC_A":   (0, 2),
    "ORGANIC_B":   (1, 2),
    "CRYSTAL":     (2, 2),
    "BONE_IVORY":  (3, 2),
    "SLIME_BODY":  (0, 3),
    "WATER_ACID":  (1, 3),
    "MOSS_FLOOR":  (2, 3),
    "RUNE_BAND":   (3, 3),
}

# (id, zone_label, atlas_family, scale_mode, target_size, em_strength, display_label)
# Order matches the 6x4 dark-studio QA sheet!
ASSET_SPECS: List[Tuple[str, str, str, str, float, float, str]] = [
    # Mapa (3)
    ("env_terreno_vaelmora",          "Mapa",               "terrain",  "max_xy", 50.0, 1.05, "Terreno 500x500 (1:10)"),
    ("env_ponte_principal",           "Mapa",               "marble",   "y_len",  34.0, 1.15, "Ponte Principal ANU 34m"),
    ("env_rio_acido",                 "Mapa",               "acid_mat", "mat",     8.0, 1.00, "Rio Acido (.mat + PBR)"),
    # Bosque de Vidro (1)
    ("trilha_raizes_elevada",         "Bosque de Vidro",    "roots",    "y_len",  18.0, 1.15, "Trilha Raizes Elevada"),
    # Templo do Pendulo (6)
    ("templo_salao_octogonal",        "Templo do Pendulo",  "marble",   "max_xy", 26.0, 1.15, "Salao Octogonal"),
    ("templo_teto_marmore",           "Templo do Pendulo",  "marble",   "max_xy", 24.0, 1.10, "Teto Marmore Cupula"),
    ("templo_ponte_intacta",          "Templo do Pendulo",  "marble",   "y_len",  12.0, 1.15, "Ponte Intacta (Passado)"),
    ("templo_ponte_quebrada",         "Templo do Pendulo",  "marble",   "y_len",  12.0, 1.10, "Ponte Quebrada (Pres.)"),
    ("templo_corrente_pesada",        "Templo do Pendulo",  "marble",   "h",       8.5, 1.15, "Corrente Pesada Trava 1"),
    ("templo_redoma_energetica",      "Templo do Pendulo",  "marble",   "max_xy",  9.6, 1.25, "Redoma Energetica"),
    # Clareira Ancestral (3)
    ("ponte_colossal_raizes",         "Clareira Ancestral", "roots",    "y_len",  26.0, 1.15, "Ponte Colossal Raizes"),
    ("bolsa_acido_raizes",            "Clareira Ancestral", "roots",    "max_xy",  4.8, 1.30, "Bolsa Acido Raizes"),
    ("veios_cristal_solo",            "Clareira Ancestral", "roots",    "y_len",  10.0, 1.25, "Veios Cristal Solo"),
    # Covil da Serpente (7)
    ("boss_serpente_corpo",           "Covil da Serpente",  "serpent",  "h",      24.0, 1.15, "Serpente Corpo Enrolado"),
    ("boss_serpente_cabeca_passado",  "Covil da Serpente",  "serpent",  "y_len",   7.2, 1.25, "Cabeca Passado (Ouro)"),
    ("boss_serpente_cabeca_presente", "Covil da Serpente",  "serpent",  "y_len",   7.6, 1.30, "Cabeca Presente (Acido)"),
    ("boss_serpente_cabeca_futuro",   "Covil da Serpente",  "serpent",  "y_len",   7.4, 1.25, "Cabeca Futuro (Violeta)"),
    ("covil_penhasco_pilar",          "Covil da Serpente",  "serpent",  "h",      26.0, 1.10, "Penhasco Pilar Gigante"),
    ("covil_altar_tres_niveis",       "Covil da Serpente",  "serpent",  "max_xy", 12.0, 1.20, "Altar Tres Niveis"),
    ("covil_ossos_antigos",           "Covil da Serpente",  "serpent",  "y_len",   9.0, 1.05, "Ossos Antigos"),
    # Abismo Submerso (2)
    ("boss_slime_cosmico",            "Abismo Submerso",    "abyss",    "h",       6.4, 1.30, "Boss Slime Cosmico"),
    ("abismo_bolha_pressao",          "Abismo Submerso",    "abyss",    "h",       3.8, 1.20, "Bolha de Pressao"),
    # Labirinto do Abismo (1)
    ("labirinto_modulo_rocha_4x4",    "Labirinto Abismo",   "abyss",    "h",       4.0, 1.15, "Modulo Rocha 4x4m"),
    # Portao de Luz (1)
    ("portao_encaixe_chave",          "Portao de Luz",      "marble",   "h",       3.6, 1.25, "Encaixe de Chave"),
]

# ---------------------------------------------------------------------------
# Unity .meta & .mat Templates (exact parity with repo standards)
# ---------------------------------------------------------------------------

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

MAT_META_TEMPLATE = """fileFormatVersion: 2
guid: {guid}
NativeFormatImporter:
  externalObjects: {{}}
  mainObjectFileID: 2100000
  userData: 
  assetBundleName: 
  assetBundleVariant: 
"""

PNG_META_TEMPLATE = """fileFormatVersion: 2
guid: {guid}
TextureImporter:
  internalIDToNameTable: []
  externalObjects: {{}}
  serializedVersion: 13
  mipmaps:
    mipMapMode: 0
    enableMipMap: 1
    sRGBTexture: {srgb}
    linearTexture: 0
    fadeOut: 0
    borderMipMap: 0
    mipMapsPreserveCoverage: 0
    alphaTestReferenceValue: 0.5
    mipMapFadeDistanceStart: 1
    mipMapFadeDistanceEnd: 3
  bumpmap:
    convertToNormalMap: 0
    externalNormalMap: 0
    heightScale: 0.25
    normalMapFilter: 0
    flipGreenChannel: 0
  isReadable: 0
  streamingMipmaps: 0
  streamingMipmapsPriority: 0
  vTOnly: 0
  ignoreMipmapLimit: 0
  grayScaleToAlpha: 0
  generateCubemap: 6
  cubemapConvolution: 0
  seamlessCubemap: 0
  textureFormat: 1
  maxTextureSize: 512
  textureSettings:
    serializedVersion: 2
    filterMode: 1
    aniso: 4
    mipBias: 0
    wrapU: 0
    wrapV: 0
    wrapW: 0
  nPOTScale: 1
  lightmap: 0
  compressionQuality: 50
  spriteMode: 0
  spriteExtrude: 1
  spriteMeshType: 1
  alignment: 0
  spritePivot: {{x: 0.5, y: 0.5}}
  spritePixelsToUnits: 100
  spriteBorder: {{x: 0, y: 0, z: 0, w: 0}}
  spriteGenerateFallbackPhysicsShape: 1
  alphaUsage: 1
  alphaIsTransparency: 0
  spriteTessellationDetail: -1
  textureType: {tex_type}
  textureShape: 1
  singleChannelComponent: 0
  flipbookRows: 1
  flipbookColumns: 1
  maxTextureSizeSet: 0
  compressionQualitySet: 0
  textureFormatSet: 0
  ignorePngGamma: 0
  applyGammaDecoding: 0
  swizzle: 50462976
  cookieLightType: 0
  platformSettings:
  - serializedVersion: 4
    buildTarget: DefaultTexturePlatform
    maxTextureSize: 512
    resizeAlgorithm: 0
    textureFormat: -1
    textureCompression: 1
    compressionQuality: 50
    crunchedCompression: 0
    allowsAlphaSplitting: 0
    overridden: 0
    ignorePlatformSupport: 0
    androidETC2FallbackOverride: 0
    forceMaximumCompressionQuality_BC6H_BC7: 0
  - serializedVersion: 4
    buildTarget: Standalone
    maxTextureSize: 512
    resizeAlgorithm: 0
    textureFormat: -1
    textureCompression: 1
    compressionQuality: 50
    crunchedCompression: 0
    allowsAlphaSplitting: 0
    overridden: 0
    ignorePlatformSupport: 0
    androidETC2FallbackOverride: 0
    forceMaximumCompressionQuality_BC6H_BC7: 0
  spriteSheet:
    serializedVersion: 2
    sprites: []
    outline: []
    customData: 
    physicsShape: []
    bones: []
    spriteID: 
    internalID: 0
    vertices: []
    indices: 
    edges: []
    weights: []
    secondaryTextures: []
    spriteCustomMetadata:
      entries: []
    nameFileIdTable: {{}}
  mipmapLimitGroupName: 
  pSDRemoveMatte: 0
  userData: 
  assetBundleName: 
  assetBundleVariant: 
"""

ACID_MAT_TEMPLATE = """%YAML 1.1
%TAG !u! tag:unity3d.com,2011:
--- !u!21 &2100000
Material:
  serializedVersion: 8
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_Name: env_rio_acido
  m_Shader: {{fileID: 4800000, guid: {shader_guid}, type: 3}}
  m_Parent: {{fileID: 0}}
  m_ModifiedSerializedProperties: 0
  m_ValidKeywords: []
  m_InvalidKeywords: []
  m_LightmapFlags: 4
  m_EnableInstancingVariants: 1
  m_DoubleSidedGI: 0
  m_CustomRenderQueue: 2990
  stringTagMap:
    RenderType: Transparent
  disabledShaderPasses: []
  m_LockedProperties: 
  m_SavedProperties:
    serializedVersion: 3
    m_TexEnvs:
    - _CausticsTex:
        m_Texture: {{fileID: 2800000, guid: {albedo_guid}, type: 3}}
        m_Scale: {{x: 1, y: 1}}
        m_Offset: {{x: 0, y: 0}}
    - _NormalMap:
        m_Texture: {{fileID: 2800000, guid: {normal_guid}, type: 3}}
        m_Scale: {{x: 1, y: 1}}
        m_Offset: {{x: 0, y: 0}}
    m_Ints: []
    m_Floats:
    - _CausticScale: 0.34
    - _DepthAbsorption: 0.72
    - _FoamDepth: 0.78
    - _FresnelPower: 4.2
    - _NormalStrength: 0.85
    - _RefractionStrength: 0.042
    - _SpecularIntensity: 1.0
    - _UseEdgeMask: 0.0
    - _WaveAmp: 0.24
    m_Colors:
    - _CausticColor: {{r: 0.36, g: 1.18, b: 0.64, a: 1.0}}
    - _DeepColor: {{r: 0.015, g: 0.16, b: 0.10, a: 0.90}}
    - _FlowDir: {{r: 0.45, g: 0.89, b: 0.55, a: 0.0}}
    - _FoamColor: {{r: 0.62, g: 0.88, b: 0.72, a: 0.76}}
    - _FresnelColor: {{r: 0.46, g: 0.84, b: 0.68, a: 1.0}}
    - _ScatterColor: {{r: 0.16, g: 0.88, b: 0.44, a: 1.0}}
    - _ShallowColor: {{r: 0.11, g: 0.54, b: 0.34, a: 0.48}}
    - _Tiling: {{r: 0.28, g: 0.28, b: 0.0, a: 0.0}}
    - _Wave0: {{r: 0.94, g: 0.34, b: 0.14, a: 11.5}}
    - _Wave1: {{r: 0.42, g: 0.91, b: 0.11, a: 7.4}}
    - _Wave2: {{r: 0.78, g: 0.62, b: 0.09, a: 4.6}}
    - _Wave3: {{r: 0.25, g: -0.97, b: 0.07, a: 2.9}}
    - _WaveSpeed: {{r: 0.045, g: 0.032, b: -0.036, a: 0.048}}
    - _Ripple0: {{r: 0.0, g: -999.0, b: 0.0, a: 10.0}}
    - _Ripple1: {{r: 0.0, g: -999.0, b: 0.0, a: 10.0}}
    - _Ripple2: {{r: 0.0, g: -999.0, b: 0.0, a: 10.0}}
    - _Ripple3: {{r: 0.0, g: -999.0, b: 0.0, a: 10.0}}
  m_BuildTextureStacks: []
  m_AllowLocking: 1
"""

# ---------------------------------------------------------------------------
# Periodic Procedural Noise & Seamless PBR Map Generators
# ---------------------------------------------------------------------------

def _hash_noise_2d(sz: int, freq: int, seed: int) -> np.ndarray:
    rng = np.random.default_rng(seed)
    grid = rng.random((freq, freq), dtype=np.float32)
    y = np.linspace(0, freq, sz, endpoint=False, dtype=np.float32)
    x = np.linspace(0, freq, sz, endpoint=False, dtype=np.float32)
    yi = np.floor(y).astype(np.int32) % freq
    xi = np.floor(x).astype(np.int32) % freq
    yf = y - np.floor(y)
    xf = x - np.floor(x)
    ty = yf * yf * (3.0 - 2.0 * yf)
    tx = xf * xf * (3.0 - 2.0 * xf)
    y1 = (yi + 1) % freq
    x1 = (xi + 1) % freq
    c00 = grid[np.ix_(yi, xi)]
    c10 = grid[np.ix_(yi, x1)]
    c01 = grid[np.ix_(y1, xi)]
    c11 = grid[np.ix_(y1, x1)]
    nx0 = c00 + (c10 - c00) * tx[None, :]
    nx1 = c01 + (c11 - c01) * tx[None, :]
    return nx0 + (nx1 - nx0) * ty[:, None]


def fbm_periodic(sz: int, base_freq: int = 4, octaves: int = 3, seed: int = 1) -> np.ndarray:
    acc = np.zeros((sz, sz), dtype=np.float32)
    amp = 0.5
    norm = 0.0
    freq = base_freq
    for i in range(octaves):
        acc += _hash_noise_2d(sz, freq, seed + i * 31) * amp
        norm += amp
        amp *= 0.48
        freq *= 2
    return acc / max(norm, 1e-6)


def voronoi_periodic_edge(sz: int, cells: int = 6, seed: int = 17) -> Tuple[np.ndarray, np.ndarray]:
    rng = np.random.default_rng(seed)
    pts = rng.random((cells, cells, 2), dtype=np.float32)
    yy, xx = np.meshgrid(
        np.linspace(0, cells, sz, endpoint=False, dtype=np.float32),
        np.linspace(0, cells, sz, endpoint=False, dtype=np.float32),
        indexing="ij",
    )
    ci = np.floor(yy).astype(np.int32)
    cj = np.floor(xx).astype(np.int32)
    d1 = np.full((sz, sz), 99.0, dtype=np.float32)
    d2 = np.full((sz, sz), 99.0, dtype=np.float32)
    for dy in (-1, 0, 1):
        for dx in (-1, 0, 1):
            ni = (ci + dy) % cells
            nj = (cj + dx) % cells
            py = ci + dy + pts[ni, nj, 0]
            px = cj + dx + pts[ni, nj, 1]
            dist = np.sqrt((yy - py) ** 2 + (xx - px) ** 2)
            m1 = dist < d1
            d2 = np.where(m1, d1, np.minimum(d2, dist))
            d1 = np.where(m1, dist, d1)
    return d1, (d2 - d1)


def height_to_normal_rgb(h: np.ndarray, strength: float = 2.0) -> np.ndarray:
    gx = (np.roll(h, -1, axis=1) - np.roll(h, 1, axis=1)) * strength
    gy = (np.roll(h, -1, axis=0) - np.roll(h, 1, axis=0)) * strength
    nx = -gx
    ny = gy  # OpenGL tangent-space normal convention matching Blender & Unity
    nz = np.ones_like(h)
    ln = np.sqrt(nx * nx + ny * ny + nz * nz) + 1e-6
    rgb = np.stack([nx / ln * 0.5 + 0.5, ny / ln * 0.5 + 0.5, nz / ln * 0.5 + 0.5], axis=-1)
    return np.clip(rgb, 0.0, 1.0)


def _rgb(c: Sequence[float]) -> np.ndarray:
    return np.array(c, dtype=np.float32)[None, None, :]


def _lerp_rgb(c0: Sequence[float], c1: Sequence[float], t: np.ndarray) -> np.ndarray:
    t3 = np.clip(t, 0.0, 1.0)[..., None]
    return _rgb(c0) * (1.0 - t3) + _rgb(c1) * t3


def _smooth_blur(arr: np.ndarray, radius: float = 1.6) -> np.ndarray:
    im = Image.fromarray((np.clip(arr, 0.0, 1.0) * 255).astype(np.uint8), mode="L")
    im = im.filter(ImageFilter.GaussianBlur(radius=radius))
    return np.asarray(im, dtype=np.float32) / 255.0


def _tile_frame(sz: int, width: float = 0.06) -> np.ndarray:
    u = np.linspace(0.0, 1.0, sz, dtype=np.float32)
    d = np.minimum(u, 1.0 - u)
    e = np.minimum(d[:, None], d[None, :])
    return np.clip(1.0 - e / width, 0.0, 1.0)


def _make_tile(albedo, metal, rough, height, emissive=None) -> Dict[str, np.ndarray]:
    sz = albedo.shape[0]
    m = np.full((sz, sz), float(metal), dtype=np.float32) if np.isscalar(metal) else np.clip(metal, 0.0, 1.0)
    r = np.full((sz, sz), float(rough), dtype=np.float32) if np.isscalar(rough) else np.clip(rough, 0.0, 1.0)
    e = np.zeros((sz, sz, 3), dtype=np.float32) if emissive is None else np.clip(emissive, 0.0, 1.0)
    return {
        "albedo": np.clip(albedo, 0.0, 1.0),
        "metal": m,
        "rough": r,
        "height": np.clip(height, 0.0, 1.0),
        "emissive": e,
    }


def _tile_marble(sz: int, base, vein, accent, seed: int, rough: float = 0.44, border: bool = True):
    n = fbm_periodic(sz, 3, 3, seed)
    w = fbm_periodic(sz, 4, 2, seed + 17)
    yy, xx = np.meshgrid(np.linspace(0, 1, sz, endpoint=False), np.linspace(0, 1, sz, endpoint=False), indexing="ij")
    vein_wave = np.abs(np.sin((xx * 2.2 + yy * 1.4 + w * 1.35) * math.pi * 2.0))
    veins = np.clip(1.0 - vein_wave * 6.5, 0.0, 1.0) ** 1.4
    alb = _lerp_rgb(base, vein, veins * 0.55 + n * 0.16)
    h = 0.52 + n * 0.22 - veins * 0.18
    r = np.full((sz, sz), rough, dtype=np.float32) + (n - 0.5) * 0.08 + veins * 0.06
    m = np.full((sz, sz), 0.04, dtype=np.float32)
    if border:
        fr = _tile_frame(sz, 0.075)
        alb = _lerp_rgb((0, 0, 0), accent, fr) * fr[..., None] + alb * (1.0 - fr[..., None] * 0.72)
        h = h - fr * 0.22
        m = np.maximum(m, fr * 0.42)
        r = r * (1.0 - fr * 0.35) + 0.06 * fr
    return _make_tile(alb, m, r, h)


def _tile_stone(sz: int, dark, mid, hi, seed: int, rough: float = 0.72, strata: bool = True):
    n = fbm_periodic(sz, 4, 3, seed)
    _, edge = voronoi_periodic_edge(sz, 5, seed + 9)
    cracks = np.clip(1.0 - edge * 14.0, 0.0, 1.0)
    if strata:
        yy = np.linspace(0, 1, sz, endpoint=False, dtype=np.float32)[:, None]
        band = 0.5 + 0.5 * np.sin((yy * 6.0 + n * 0.85) * math.pi * 2.0)
        t = n * 0.58 + band * 0.42
    else:
        t = n
    alb = _lerp_rgb(dark, hi, t) * (1.0 - cracks[..., None] * 0.48) + _rgb(mid) * (cracks[..., None] * 0.15)
    h = t * 0.75 + 0.15 - cracks * 0.35
    r = np.full((sz, sz), rough, dtype=np.float32) + (1.0 - t) * 0.12 + cracks * 0.14
    return _make_tile(alb, 0.04, r, h)


def _tile_metal(sz: int, base, dark, hi, seed: int, metal: float = 0.90, rough: float = 0.30):
    yy = np.linspace(0, 1, sz, endpoint=False, dtype=np.float32)[:, None]
    n = fbm_periodic(sz, 4, 2, seed)
    streak = 0.5 + 0.5 * np.sin((yy * 14.0 + n * 0.4) * math.pi * 2.0)
    t = n * 0.65 + streak * 0.35
    alb = _lerp_rgb(dark, base, np.clip(t * 1.4, 0.0, 1.0))
    alb = _lerp_rgb((0, 0, 0), hi, np.clip((t - 0.68) * 2.2, 0.0, 1.0)) * 0.55 + alb * 0.68
    fr = _tile_frame(sz, 0.06)
    alb *= (1.0 - fr[..., None] * 0.25)
    h = 0.55 + t * 0.22 - fr * 0.28
    r = np.full((sz, sz), rough, dtype=np.float32) + (1.0 - t) * 0.10
    return _make_tile(alb, metal, r, h)


def _tile_glow(sz: int, core, mid, seed: int, emit_amt: float = 0.92, rough: float = 0.16):
    n = fbm_periodic(sz, 3, 2, seed)
    yy, xx = np.meshgrid(np.linspace(-1, 1, sz), np.linspace(-1, 1, sz), indexing="ij")
    rad = np.sqrt(xx * xx + yy * yy)
    pulse = np.clip(1.0 - rad * 0.62, 0.0, 1.0)
    t = np.clip(pulse * 0.72 + n * 0.38, 0.0, 1.0)
    alb = _lerp_rgb(mid, core, t)
    em = alb * (t[..., None] * emit_amt)
    return _make_tile(alb, 0.12, rough + (1.0 - t) * 0.10, 0.5 + t * 0.35, em)


def _tile_crystal(sz: int, deep, mid, hi, emit_c, seed: int, emit_amt: float = 0.38):
    d1, edge = voronoi_periodic_edge(sz, 4, seed)
    n = fbm_periodic(sz, 3, 2, seed + 13)
    ridge = np.clip(1.0 - edge * 7.5, 0.0, 1.0)
    facet = np.clip(1.0 - d1 * 1.15, 0.0, 1.0)
    alb = _lerp_rgb(deep, mid, facet * 0.75 + n * 0.25)
    alb = _lerp_rgb((0, 0, 0), hi, ridge * 0.85) * 0.6 + alb * (1.0 - ridge[..., None] * 0.32)
    em = _rgb(emit_c) * (ridge[..., None] * 0.85 + facet[..., None] * 0.32) * emit_amt
    return _make_tile(alb, 0.18, 0.09 + (1.0 - ridge) * 0.12, 0.35 + facet * 0.45 + ridge * 0.2, em)


def _tile_bark_or_root(sz: int, dark, mid, hi, seed: int, glossy: bool = False, emit_c=None):
    yy, xx = np.meshgrid(np.linspace(0, 1, sz, endpoint=False), np.linspace(0, 1, sz, endpoint=False), indexing="ij")
    n = fbm_periodic(sz, 3, 3, seed)
    ridges = 0.5 + 0.5 * np.sin((xx * 9.0 + n * 1.4) * math.pi * 2.0)
    t = np.clip(ridges * 0.62 + n * 0.38, 0.0, 1.0)
    alb = _lerp_rgb(dark, mid, t)
    alb = _lerp_rgb((0, 0, 0), hi, np.clip((t - 0.62) * 2.2, 0.0, 1.0)) * 0.42 + alb * 0.78
    rough = (0.14 + (1.0 - t) * 0.16) if glossy else (0.76 + (1.0 - t) * 0.14)
    em = None
    if emit_c is not None:
        vein = np.clip((1.0 - ridges) ** 4.0 * n * 1.8, 0.0, 1.0)
        em = _rgb(emit_c) * vein[..., None] * 0.58
    return _make_tile(alb, 0.10 if glossy else 0.02, rough, t, em)


def _tile_scales(sz: int, deep, mid, hi, emit_c, seed: int, emit_amt: float = 0.24):
    yy, xx = np.meshgrid(np.linspace(0, 6, sz, endpoint=False), np.linspace(0, 6, sz, endpoint=False), indexing="ij")
    row = np.floor(yy)
    sx = (xx + 0.5 * (row % 2)) % 1.0 - 0.5
    sy = (yy % 1.0) - 0.42
    sc = np.sqrt(sx * sx * 1.1 + sy * sy * 0.85)
    rim = np.clip(1.0 - np.abs(sc - 0.43) * 10.0, 0.0, 1.0)
    dome = np.clip(1.0 - sc * 1.65, 0.0, 1.0)
    n = fbm_periodic(sz, 3, 2, seed)
    alb = _lerp_rgb(deep, mid, dome * 0.75 + n * 0.25)
    alb = _lerp_rgb((0, 0, 0), hi, rim * 0.70) * 0.45 + alb * 0.82
    em = _rgb(emit_c) * (rim[..., None] * emit_amt)
    return _make_tile(alb, 0.28, 0.34 + (1.0 - dome) * 0.24, dome * 0.75 + rim * 0.22, em)


def _tile_rune_band(sz: int, stone_rgb, metal_rgb, glow_rgb, seed: int):
    n = fbm_periodic(sz, 3, 2, seed)
    alb = _lerp_rgb(stone_rgb, metal_rgb, 0.18 + n * 0.16)
    im_e = Image.new("L", (sz, sz), 0)
    dr = ImageDraw.Draw(im_e)
    dr.line([(0, sz // 4), (sz, sz // 4)], fill=210, width=3)
    dr.line([(0, 3 * sz // 4), (sz, 3 * sz // 4)], fill=210, width=3)
    for k in range(4):
        cx = int((k + 0.5) * sz / 4)
        cy = sz // 2
        r = sz // 8
        dr.polygon([(cx, cy - r), (cx + r // 2, cy), (cx, cy + r), (cx - r // 2, cy)], outline=240, width=3)
        dr.line([(cx, cy - r // 2), (cx, cy + r // 2)], fill=190, width=2)
    mask = np.asarray(im_e.filter(ImageFilter.GaussianBlur(radius=0.8)), dtype=np.float32) / 255.0
    alb = alb * (1.0 - mask[..., None] * 0.45) + _rgb(glow_rgb) * (mask[..., None] * 0.85)
    em = _rgb(glow_rgb) * (mask[..., None] * 0.78)
    h = 0.55 + n * 0.15 - mask * 0.28
    m = 0.22 + (1.0 - mask) * 0.15
    return _make_tile(alb, m, 0.36 + (1.0 - mask) * 0.18, h, em)


def _tile_slime_nebula(sz: int, emerald, teal, violet, seed: int):
    n1 = fbm_periodic(sz, 2, 3, seed)
    n2 = fbm_periodic(sz, 4, 2, seed + 19)
    _, edge = voronoi_periodic_edge(sz, 5, seed + 41)
    swirl = np.clip(n1 * 0.72 + n2 * 0.28, 0.0, 1.0)
    vein = np.clip(1.0 - edge * 7.0, 0.0, 1.0)
    alb = _lerp_rgb(violet, teal, np.clip(swirl * 1.4, 0.0, 1.0))
    alb = _lerp_rgb((0, 0, 0), emerald, np.clip((swirl - 0.45) * 1.7, 0.0, 1.0)) * 0.65 + alb * 0.65
    alb = alb + _rgb((0.40, 0.96, 0.78)) * (vein[..., None] * 0.24)
    em = (_rgb(emerald) * np.clip(swirl - 0.38, 0.0, 1.0)[..., None] * 0.42
          + _rgb((0.55, 0.28, 0.95)) * (vein[..., None] * 0.34))
    return _make_tile(alb, 0.06, 0.08 + (1.0 - vein) * 0.10, 0.45 + swirl * 0.35 + vein * 0.18, em)


def _tile_acid_surface(sz: int, seed: int = 404) -> Dict[str, np.ndarray]:
    """Seamless periodic acid-emerald river PBR maps (512x512)."""
    n1 = fbm_periodic(sz, 3, 3, seed)
    n2 = fbm_periodic(sz, 6, 3, seed + 23)
    d1, edge = voronoi_periodic_edge(sz, 7, seed + 53)
    _, edge2 = voronoi_periodic_edge(sz, 13, seed + 79)

    caustic = np.clip(1.0 - edge * 5.6, 0.0, 1.0) ** 1.65
    caustic2 = np.clip(1.0 - edge2 * 6.2, 0.0, 1.0) ** 1.85
    web = np.clip(caustic * 0.72 + caustic2 * 0.36, 0.0, 1.0)
    swirl = np.clip(n1 * 0.64 + n2 * 0.36, 0.0, 1.0)
    foam = np.clip((n2 - 0.68) * 2.8 + caustic * 0.22, 0.0, 1.0) * np.clip(swirl * 1.15, 0.0, 1.0)

    deep = (0.012, 0.14, 0.095)
    shallow = (0.055, 0.44, 0.28)
    acid_hi = (0.20, 0.86, 0.44)
    foam_c = (0.44, 0.88, 0.60)

    alb = _lerp_rgb(deep, shallow, swirl * 0.82 + (1.0 - d1) * 0.16)
    alb = _lerp_rgb((0, 0, 0), acid_hi, web * 0.88) * 0.58 + alb * (1.0 - web[..., None] * 0.32)
    alb = _lerp_rgb((0, 0, 0), foam_c, foam * 0.55) * 0.46 + alb * (1.0 - foam[..., None] * 0.28)

    height = np.clip(0.45 + swirl * 0.28 + web * 0.20 - foam * 0.05, 0.0, 1.0)
    height = _smooth_blur(height, 1.6)
    rough = np.clip(0.14 + swirl * 0.12 + foam * 0.44, 0.12, 0.72)
    em = _rgb((0.18, 0.82, 0.42)) * (web[..., None] * 0.48 + foam[..., None] * 0.14)
    return _make_tile(alb, 0.04, rough, height, em)


def _save_png_opt(path: pathlib.Path, arr: np.ndarray, mode: str) -> None:
    u8 = (np.clip(arr, 0.0, 1.0) * 255.0 + 0.5).astype(np.uint8)
    img = Image.fromarray(u8, mode=mode)
    name = path.name.lower()
    if mode == "RGB":
        if "emissive" in name:
            # Crisp restrained emissive mask with compact unique colors (true RGB)
            img = img.quantize(colors=64, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE).convert("RGB")
        elif "normal" in name:
            # Mild smoothing + 128-level bucket keeps clean tangent-space normals with tiny PNG size
            img = img.quantize(colors=128, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE).convert("RGB")
        else:
            img = img.quantize(colors=112, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE).convert("RGB")
    elif mode == "L":
        # Smooth 4-bit stepping (~6% granularity) preserves PBR roughness/metallic response at ~40% size
        u8 = (u8 // 8) * 8
        img = Image.fromarray(u8, mode="L")
    img.save(path, format="PNG", compress_level=9, optimize=True)


def build_atlas_family(family: str, out_dir: pathlib.Path) -> Dict[str, pathlib.Path]:
    out_dir.mkdir(parents=True, exist_ok=True)
    sz = TILE_PX

    if family == "marble":
        tiles = {
            "PRIMARY":    _tile_marble(sz, (0.78, 0.76, 0.72), (0.48, 0.46, 0.42), (0.64, 0.54, 0.34), 101, 0.42, True),
            "SECONDARY":  _tile_marble(sz, (0.62, 0.60, 0.56), (0.36, 0.36, 0.34), (0.52, 0.46, 0.34), 102, 0.50, True),
            "ACCENT_A":   _tile_stone(sz,  (0.24, 0.26, 0.27), (0.40, 0.42, 0.40), (0.56, 0.56, 0.52), 103, 0.70, True),
            "DARK_STONE": _tile_stone(sz,  (0.11, 0.13, 0.15), (0.20, 0.23, 0.24), (0.30, 0.34, 0.34), 104, 0.76, True),
            "METAL_TRIM": _tile_metal(sz,  (0.76, 0.58, 0.32), (0.42, 0.30, 0.16), (0.94, 0.80, 0.52), 105, 0.90, 0.28),
            "METAL_DARK": _tile_metal(sz,  (0.30, 0.33, 0.38), (0.14, 0.16, 0.20), (0.52, 0.56, 0.62), 106, 0.88, 0.38),
            "GLOW_MAIN":  _tile_glow(sz,   (0.54, 0.96, 0.90), (0.14, 0.56, 0.62), 107, 0.86, 0.14),
            "GLOW_ALT":   _tile_glow(sz,   (0.98, 0.82, 0.42), (0.72, 0.46, 0.16), 108, 0.84, 0.18),
            "ORGANIC_A":  _tile_bark_or_root(sz, (0.08, 0.24, 0.22), (0.16, 0.44, 0.38), (0.34, 0.72, 0.62), 109, True, (0.24, 0.86, 0.72)),
            "ORGANIC_B":  _tile_stone(sz,  (0.16, 0.26, 0.20), (0.24, 0.38, 0.28), (0.36, 0.52, 0.38), 110, 0.78, False),
            "CRYSTAL":    _tile_crystal(sz,(0.08, 0.34, 0.40), (0.18, 0.66, 0.72), (0.64, 0.96, 0.94), (0.32, 0.92, 0.88), 111, 0.42),
            "BONE_IVORY": _tile_marble(sz, (0.84, 0.80, 0.72), (0.62, 0.56, 0.46), (0.74, 0.66, 0.52), 112, 0.54, False),
            "SLIME_BODY": _tile_glow(sz,   (0.32, 0.78, 0.96), (0.16, 0.32, 0.64), 113, 0.62, 0.12),
            "WATER_ACID": _tile_acid_surface(sz, 114),
            "MOSS_FLOOR": _tile_stone(sz,  (0.12, 0.24, 0.18), (0.22, 0.38, 0.26), (0.42, 0.52, 0.38), 115, 0.76, False),
            "RUNE_BAND":  _tile_rune_band(sz, (0.28, 0.29, 0.31), (0.68, 0.54, 0.32), (0.36, 0.92, 0.84), 116),
        }
    elif family == "terrain":
        tiles = {
            "PRIMARY":    _tile_stone(sz,  (0.10, 0.24, 0.16), (0.18, 0.40, 0.26), (0.34, 0.56, 0.36), 201, 0.80, False),
            "SECONDARY":  _tile_marble(sz, (0.72, 0.70, 0.64), (0.48, 0.46, 0.40), (0.58, 0.50, 0.36), 202, 0.56, False),
            "ACCENT_A":   _tile_stone(sz,  (0.38, 0.34, 0.26), (0.54, 0.48, 0.36), (0.68, 0.62, 0.48), 203, 0.82, False),
            "DARK_STONE": _tile_stone(sz,  (0.08, 0.11, 0.12), (0.16, 0.20, 0.22), (0.26, 0.32, 0.33), 204, 0.74, True),
            "METAL_TRIM": _tile_metal(sz,  (0.72, 0.54, 0.30), (0.38, 0.28, 0.16), (0.90, 0.74, 0.46), 205, 0.86, 0.34),
            "METAL_DARK": _tile_stone(sz,  (0.06, 0.08, 0.10), (0.11, 0.15, 0.16), (0.18, 0.24, 0.25), 206, 0.68, True),
            "GLOW_MAIN":  _tile_glow(sz,   (0.32, 0.96, 0.66), (0.08, 0.46, 0.34), 207, 0.78, 0.18),
            "GLOW_ALT":   _tile_glow(sz,   (0.46, 0.84, 0.96), (0.16, 0.38, 0.64), 208, 0.72, 0.20),
            "ORGANIC_A":  _tile_stone(sz,  (0.07, 0.18, 0.14), (0.12, 0.30, 0.22), (0.22, 0.44, 0.32), 209, 0.52, False),
            "ORGANIC_B":  _tile_stone(sz,  (0.14, 0.22, 0.28), (0.22, 0.34, 0.42), (0.34, 0.52, 0.58), 210, 0.66, False),
            "CRYSTAL":    _tile_crystal(sz,(0.06, 0.28, 0.34), (0.16, 0.58, 0.64), (0.58, 0.94, 0.88), (0.26, 0.88, 0.76), 211, 0.38),
            "BONE_IVORY": _tile_marble(sz, (0.64, 0.62, 0.56), (0.42, 0.40, 0.36), (0.54, 0.50, 0.42), 212, 0.64, True),
            "SLIME_BODY": _tile_stone(sz,  (0.18, 0.12, 0.24), (0.28, 0.18, 0.36), (0.42, 0.28, 0.50), 213, 0.68, True),
            "WATER_ACID": _tile_acid_surface(sz, 214),
            "MOSS_FLOOR": _tile_stone(sz,  (0.08, 0.26, 0.20), (0.16, 0.42, 0.32), (0.28, 0.58, 0.44), 215, 0.74, False),
            "RUNE_BAND":  _tile_rune_band(sz, (0.26, 0.28, 0.28), (0.60, 0.50, 0.32), (0.32, 0.92, 0.68), 216),
        }
    elif family == "roots":
        tiles = {
            "PRIMARY":    _tile_bark_or_root(sz, (0.10, 0.28, 0.26), (0.18, 0.48, 0.42), (0.38, 0.78, 0.68), 301, True, (0.20, 0.86, 0.72)),
            "SECONDARY":  _tile_bark_or_root(sz, (0.14, 0.11, 0.09), (0.26, 0.20, 0.15), (0.40, 0.32, 0.24), 302, False),
            "ACCENT_A":   _tile_bark_or_root(sz, (0.08, 0.12, 0.10), (0.16, 0.24, 0.16), (0.28, 0.36, 0.22), 303, False),
            "DARK_STONE": _tile_stone(sz,        (0.09, 0.12, 0.13), (0.18, 0.22, 0.23), (0.29, 0.34, 0.35), 304, 0.74, True),
            "METAL_TRIM": _tile_metal(sz,        (0.68, 0.52, 0.28), (0.36, 0.26, 0.14), (0.86, 0.70, 0.44), 305, 0.86, 0.34),
            "METAL_DARK": _tile_metal(sz,        (0.20, 0.26, 0.25), (0.10, 0.14, 0.14), (0.38, 0.48, 0.46), 306, 0.78, 0.42),
            "GLOW_MAIN":  _tile_glow(sz,         (0.46, 0.98, 0.42), (0.12, 0.58, 0.20), 307, 0.90, 0.12),
            "GLOW_ALT":   _tile_glow(sz,         (0.44, 0.96, 0.88), (0.12, 0.50, 0.56), 308, 0.82, 0.14),
            "ORGANIC_A":  _tile_slime_nebula(sz, (0.48, 0.98, 0.34), (0.14, 0.62, 0.26), (0.08, 0.24, 0.12), 309),
            "ORGANIC_B":  _tile_bark_or_root(sz, (0.08, 0.08, 0.07), (0.16, 0.14, 0.11), (0.28, 0.26, 0.18), 310, False),
            "CRYSTAL":    _tile_crystal(sz,      (0.06, 0.36, 0.24), (0.18, 0.72, 0.46), (0.64, 0.98, 0.72), (0.28, 0.94, 0.54), 311, 0.48),
            "BONE_IVORY": _tile_marble(sz,       (0.68, 0.68, 0.62), (0.44, 0.46, 0.40), (0.58, 0.54, 0.44), 312, 0.54, False),
            "SLIME_BODY": _tile_glow(sz,         (0.56, 0.98, 0.50), (0.16, 0.56, 0.28), 313, 0.72, 0.10),
            "WATER_ACID": _tile_acid_surface(sz, 314),
            "MOSS_FLOOR": _tile_stone(sz,        (0.10, 0.26, 0.16), (0.18, 0.40, 0.24), (0.30, 0.54, 0.32), 315, 0.78, False),
            "RUNE_BAND":  _tile_rune_band(sz,    (0.14, 0.18, 0.17), (0.34, 0.68, 0.54), (0.36, 0.96, 0.58), 316),
        }
    elif family == "serpent":
        tiles = {
            "PRIMARY":    _tile_scales(sz, (0.06, 0.14, 0.13), (0.14, 0.30, 0.26), (0.32, 0.60, 0.52), (0.28, 0.90, 0.70), 401, 0.22),
            "SECONDARY":  _tile_scales(sz, (0.36, 0.28, 0.14), (0.64, 0.50, 0.24), (0.86, 0.72, 0.40), (0.82, 0.64, 0.22), 402, 0.14),
            "ACCENT_A":   _tile_scales(sz, (0.18, 0.10, 0.26), (0.34, 0.18, 0.48), (0.66, 0.44, 0.88), (0.68, 0.36, 0.98), 403, 0.30),
            "DARK_STONE": _tile_stone(sz,  (0.08, 0.10, 0.12), (0.16, 0.20, 0.22), (0.28, 0.32, 0.34), 404, 0.76, True),
            "METAL_TRIM": _tile_metal(sz,  (0.76, 0.58, 0.30), (0.40, 0.28, 0.14), (0.94, 0.80, 0.50), 405, 0.90, 0.26),
            "METAL_DARK": _tile_metal(sz,  (0.14, 0.16, 0.18), (0.06, 0.08, 0.10), (0.30, 0.34, 0.38), 406, 0.82, 0.32),
            "GLOW_MAIN":  _tile_glow(sz,   (0.42, 0.98, 0.44), (0.12, 0.54, 0.18), 407, 0.92, 0.12),
            "GLOW_ALT":   _tile_glow(sz,   (0.98, 0.78, 0.34), (0.68, 0.40, 0.10), 408, 0.90, 0.14),
            "ORGANIC_A":  _tile_glow(sz,   (0.78, 0.48, 0.98), (0.32, 0.16, 0.62), 409, 0.90, 0.14),
            "ORGANIC_B":  _tile_scales(sz, (0.08, 0.20, 0.12), (0.18, 0.42, 0.22), (0.40, 0.78, 0.36), (0.36, 0.96, 0.44), 410, 0.30),
            "CRYSTAL":    _tile_crystal(sz,(0.22, 0.12, 0.38), (0.48, 0.26, 0.78), (0.82, 0.66, 0.98), (0.62, 0.42, 0.98), 411, 0.44),
            "BONE_IVORY": _tile_marble(sz, (0.78, 0.72, 0.60), (0.46, 0.40, 0.32), (0.64, 0.58, 0.48), 412, 0.68, False),
            "SLIME_BODY": _tile_marble(sz, (0.62, 0.60, 0.56), (0.38, 0.36, 0.34), (0.52, 0.46, 0.32), 413, 0.48, True),
            "WATER_ACID": _tile_acid_surface(sz, 414),
            "MOSS_FLOOR": _tile_stone(sz,  (0.10, 0.16, 0.14), (0.18, 0.28, 0.22), (0.28, 0.42, 0.30), 415, 0.76, False),
            "RUNE_BAND":  _tile_rune_band(sz, (0.18, 0.18, 0.20), (0.68, 0.52, 0.28), (0.46, 0.94, 0.74), 416),
        }
    else:  # "abyss"
        tiles = {
            "PRIMARY":    _tile_slime_nebula(sz, (0.26, 0.96, 0.64), (0.10, 0.48, 0.56), (0.24, 0.08, 0.38), 501),
            "SECONDARY":  _tile_glow(sz,         (0.46, 0.92, 0.96), (0.14, 0.44, 0.62), 502, 0.64, 0.08),
            "ACCENT_A":   _tile_crystal(sz,      (0.24, 0.08, 0.40), (0.54, 0.20, 0.84), (0.86, 0.66, 0.98), (0.68, 0.36, 0.98), 503, 0.46),
            "DARK_STONE": _tile_stone(sz,        (0.06, 0.09, 0.11), (0.12, 0.18, 0.21), (0.20, 0.29, 0.31), 504, 0.72, True),
            "METAL_TRIM": _tile_metal(sz,        (0.72, 0.54, 0.30), (0.36, 0.26, 0.14), (0.90, 0.74, 0.46), 505, 0.88, 0.30),
            "METAL_DARK": _tile_metal(sz,        (0.18, 0.24, 0.30), (0.08, 0.12, 0.16), (0.38, 0.46, 0.54), 506, 0.82, 0.36),
            "GLOW_MAIN":  _tile_glow(sz,         (0.44, 0.98, 0.82), (0.10, 0.52, 0.52), 507, 0.88, 0.10),
            "GLOW_ALT":   _tile_glow(sz,         (0.84, 0.44, 0.98), (0.34, 0.12, 0.56), 508, 0.88, 0.12),
            "ORGANIC_A":  _tile_stone(sz,        (0.06, 0.16, 0.18), (0.12, 0.30, 0.32), (0.24, 0.52, 0.48), 509, 0.62, False),
            "ORGANIC_B":  _tile_bark_or_root(sz, (0.08, 0.20, 0.22), (0.14, 0.40, 0.42), (0.30, 0.72, 0.70), 510, True, (0.22, 0.92, 0.86)),
            "CRYSTAL":    _tile_crystal(sz,      (0.06, 0.30, 0.44), (0.18, 0.68, 0.84), (0.64, 0.96, 0.98), (0.32, 0.90, 0.98), 511, 0.48),
            "BONE_IVORY": _tile_marble(sz,       (0.62, 0.66, 0.68), (0.38, 0.42, 0.46), (0.50, 0.56, 0.58), 512, 0.48, False),
            "SLIME_BODY": _tile_slime_nebula(sz, (0.34, 0.98, 0.58), (0.16, 0.34, 0.72), (0.36, 0.10, 0.54), 513),
            "WATER_ACID": _tile_acid_surface(sz, 514),
            "MOSS_FLOOR": _tile_stone(sz,        (0.06, 0.22, 0.20), (0.12, 0.40, 0.34), (0.24, 0.66, 0.54), 515, 0.68, False),
            "RUNE_BAND":  _tile_rune_band(sz,    (0.10, 0.14, 0.18), (0.62, 0.50, 0.30), (0.34, 0.94, 0.88), 516),
        }

    alb = np.zeros((ATLAS_RES, ATLAS_RES, 3), dtype=np.float32)
    met = np.zeros((ATLAS_RES, ATLAS_RES), dtype=np.float32)
    rgh = np.zeros((ATLAS_RES, ATLAS_RES), dtype=np.float32)
    hgt = np.zeros((ATLAS_RES, ATLAS_RES), dtype=np.float32)
    emi = np.zeros((ATLAS_RES, ATLAS_RES, 3), dtype=np.float32)

    for zname, (col, row) in ZONES.items():
        t = tiles[zname]
        y0 = (TILE_GRID - 1 - row) * TILE_PX
        x0 = col * TILE_PX
        alb[y0:y0 + TILE_PX, x0:x0 + TILE_PX] = t["albedo"]
        met[y0:y0 + TILE_PX, x0:x0 + TILE_PX] = t["metal"]
        rgh[y0:y0 + TILE_PX, x0:x0 + TILE_PX] = t["rough"]
        hgt[y0:y0 + TILE_PX, x0:x0 + TILE_PX] = t["height"]
        emi[y0:y0 + TILE_PX, x0:x0 + TILE_PX] = t["emissive"]

    nrm = height_to_normal_rgb(hgt, strength=2.2)

    paths = {
        "albedo":    out_dir / f"vm_{family}_albedo.png",
        "metallic":  out_dir / f"vm_{family}_metallic.png",
        "roughness": out_dir / f"vm_{family}_roughness.png",
        "normal":    out_dir / f"vm_{family}_normal.png",
        "emissive":  out_dir / f"vm_{family}_emissive.png",
    }
    _save_png_opt(paths["albedo"], alb, "RGB")
    _save_png_opt(paths["metallic"], met, "L")
    _save_png_opt(paths["roughness"], rgh, "L")
    _save_png_opt(paths["normal"], nrm, "RGB")
    _save_png_opt(paths["emissive"], emi, "RGB")
    return paths


def generate_acid_river_maps(out_dir: pathlib.Path) -> Dict[str, pathlib.Path]:
    out_dir.mkdir(parents=True, exist_ok=True)
    t = _tile_acid_surface(ATLAS_RES, seed=707)
    nrm = height_to_normal_rgb(t["height"], strength=2.8)
    paths = {
        "albedo":    out_dir / "env_rio_acido_albedo.png",
        "normal":    out_dir / "env_rio_acido_normal.png",
        "roughness": out_dir / "env_rio_acido_roughness.png",
    }
    _save_png_opt(paths["albedo"], t["albedo"], "RGB")
    _save_png_opt(paths["normal"], nrm, "RGB")
    _save_png_opt(paths["roughness"], t["rough"], "L")
    return paths


# ---------------------------------------------------------------------------
# BMesh Geometry & UV Helpers
# ---------------------------------------------------------------------------

def tile_uv(zone: str, u: float, v: float) -> Tuple[float, float]:
    col, row = ZONES[zone]
    uc = max(0.0, min(1.0, u))
    vc = max(0.0, min(1.0, v))
    pu = TILE_PAD + uc * (1.0 - 2.0 * TILE_PAD)
    pv = TILE_PAD + vc * (1.0 - 2.0 * TILE_PAD)
    return ((col + pu) * TILE_UV, (row + pv) * TILE_UV)


def _uv_layer(bm: bmesh.types.BMesh):
    lay = bm.loops.layers.uv.get("UVMap")
    if lay is None:
        lay = bm.loops.layers.uv.new("UVMap")
    return lay


def _assign_box_uv(bm: bmesh.types.BMesh, faces: Sequence[bmesh.types.BMFace], zone: str, scale: float = 0.5) -> None:
    lay = _uv_layer(bm)
    for f in faces:
        n = f.normal
        ax, ay, az = abs(n.x), abs(n.y), abs(n.z)
        for lp in f.loops:
            co = lp.vert.co
            if az >= ax and az >= ay:
                u, v = co.x * scale, co.y * scale
            elif ax >= ay:
                u, v = co.y * scale, co.z * scale
            else:
                u, v = co.x * scale, co.z * scale
            lp[lay].uv = tile_uv(zone, u % 1.0, v % 1.0)


def _parallel_frames(pts: Sequence[Vector]) -> List[Tuple[Vector, Vector, Vector]]:
    n = len(pts)
    tans: List[Vector] = []
    for i in range(n):
        if i == 0:
            t = pts[1] - pts[0]
        elif i == n - 1:
            t = pts[-1] - pts[-2]
        else:
            t = pts[i + 1] - pts[i - 1]
        tans.append(t.normalized() if t.length > 1e-6 else Vector((0, 0, 1)))
    t0 = tans[0]
    ref = Vector((0, 0, 1)) if abs(t0.z) < 0.88 else Vector((1, 0, 0))
    b = t0.cross(ref).normalized()
    nm = b.cross(t0).normalized()
    frames = [(t0, b, nm)]
    for i in range(1, n):
        ti = tans[i]
        proj = b - ti * b.dot(ti)
        if proj.length < 1e-5:
            ref2 = Vector((0, 1, 0)) if abs(ti.y) < 0.88 else Vector((1, 0, 0))
            proj = ti.cross(ref2)
        b = proj.normalized()
        nm = b.cross(ti).normalized()
        frames.append((ti, b, nm))
    return frames


def add_loft(
    bm: bmesh.types.BMesh,
    rings: Sequence[Sequence[Vector]],
    zone: str,
    cap_start: bool = True,
    cap_end: bool = True,
    v_scale: float = 1.0,
    cap_zone: Optional[str] = None,
) -> List[bmesh.types.BMFace]:
    lay = _uv_layer(bm)
    nr = len(rings)
    ns = len(rings[0])
    vrings = [[bm.verts.new(p) for p in ring] for ring in rings]
    faces: List[bmesh.types.BMFace] = []
    for i in range(nr - 1):
        v0 = (i / max(1, nr - 1)) * v_scale % 1.0
        v1 = ((i + 1) / max(1, nr - 1)) * v_scale % 1.0
        if v1 < v0:
            v1 = 1.0
        for j in range(ns):
            jn = (j + 1) % ns
            u0 = j / ns
            u1 = (j + 1) / ns
            try:
                f = bm.faces.new((vrings[i][j], vrings[i][jn], vrings[i + 1][jn], vrings[i + 1][j]))
                f.smooth = True
                for lp, uv in zip(f.loops, ((u0, v0), (u1, v0), (u1, v1), (u0, v1))):
                    lp[lay].uv = tile_uv(zone, uv[0], uv[1])
                faces.append(f)
            except ValueError:
                pass
    cz = cap_zone or zone
    if cap_start and ns >= 3:
        c = sum(rings[0], Vector((0, 0, 0))) / ns
        vc = bm.verts.new(c)
        for j in range(ns):
            jn = (j + 1) % ns
            try:
                f = bm.faces.new((vrings[0][jn], vrings[0][j], vc))
                f.smooth = False
                for lp, uv in zip(f.loops, ((0.5 + 0.45 * math.cos(2 * math.pi * jn / ns), 0.5 + 0.45 * math.sin(2 * math.pi * jn / ns)),
                                            (0.5 + 0.45 * math.cos(2 * math.pi * j / ns),  0.5 + 0.45 * math.sin(2 * math.pi * j / ns)),
                                            (0.5, 0.5))):
                    lp[lay].uv = tile_uv(cz, uv[0], uv[1])
                faces.append(f)
            except ValueError:
                pass
    if cap_end and ns >= 3:
        c = sum(rings[-1], Vector((0, 0, 0))) / ns
        vc = bm.verts.new(c)
        for j in range(ns):
            jn = (j + 1) % ns
            try:
                f = bm.faces.new((vrings[-1][j], vrings[-1][jn], vc))
                f.smooth = False
                for lp, uv in zip(f.loops, ((0.5 + 0.45 * math.cos(2 * math.pi * j / ns),  0.5 + 0.45 * math.sin(2 * math.pi * j / ns)),
                                            (0.5 + 0.45 * math.cos(2 * math.pi * jn / ns), 0.5 + 0.45 * math.sin(2 * math.pi * jn / ns)),
                                            (0.5, 0.5))):
                    lp[lay].uv = tile_uv(cz, uv[0], uv[1])
                faces.append(f)
            except ValueError:
                pass
    return faces


def add_tube(
    bm: bmesh.types.BMesh,
    pts: Sequence[Vector],
    radii: Sequence[float] | float,
    sides: int,
    zone: str,
    cap_start: bool = True,
    cap_end: bool = True,
    flute_amp: float = 0.0,
    flute_freq: int = 0,
    aspect_x: float = 1.0,
    aspect_y: float = 1.0,
    twist: float = 0.0,
    cap_zone: Optional[str] = None,
) -> List[bmesh.types.BMFace]:
    frames = _parallel_frames(pts)
    n = len(pts)
    rs = [float(radii)] * n if np.isscalar(radii) else list(radii)
    rings: List[List[Vector]] = []
    for i, (p, (t, b, nm), r) in enumerate(zip(pts, frames, rs)):
        frac = i / max(1, n - 1)
        ring: List[Vector] = []
        for j in range(sides):
            ang = 2.0 * math.pi * j / sides + twist * frac
            rm = r * (1.0 + flute_amp * math.cos(flute_freq * ang)) if flute_freq else r
            off = b * (math.cos(ang) * rm * aspect_x) + nm * (math.sin(ang) * rm * aspect_y)
            ring.append(p + off)
        rings.append(ring)
    return add_loft(bm, rings, zone, cap_start=cap_start, cap_end=cap_end, cap_zone=cap_zone)


def add_bevel_box(
    bm: bmesh.types.BMesh,
    center: Vector,
    size: Tuple[float, float, float],
    zone: str,
    rot: Tuple[float, float, float] = (0.0, 0.0, 0.0),
    bevel: float = 0.08,
    uv_scale: float = 0.45,
) -> List[bmesh.types.BMFace]:
    mat = Matrix.Translation(center) @ Euler(rot, 'XYZ').to_matrix().to_4x4() @ Matrix.Diagonal((size[0], size[1], size[2], 1.0))
    res = bmesh.ops.create_cube(bm, size=1.0, matrix=mat)
    verts = res["verts"]
    edges = list({e for v in verts for e in v.link_edges})
    faces = list({f for v in verts for f in v.link_faces})
    if bevel > 1e-4:
        b = min(bevel, min(size) * 0.24)
        bres = bmesh.ops.bevel(bm, geom=edges, offset=b, segments=1, affect='EDGES', clamp_overlap=True)
        cand_faces = set(faces) | set(bres["faces"])
        for v in bres["verts"]:
            if v.is_valid:
                cand_faces.update(v.link_faces)
        faces = [f for f in cand_faces if f.is_valid]
    for f in faces:
        f.smooth = False
        f.normal_update()
    _assign_box_uv(bm, faces, zone, uv_scale)
    return faces


def add_prism_column(
    bm: bmesh.types.BMesh,
    base: Vector,
    r0: float,
    r1: float,
    h: float,
    sides: int,
    zone: str,
    rot_z: float = 0.0,
    flute_amp: float = 0.0,
    flute_freq: int = 0,
    cap_zone: Optional[str] = None,
) -> List[bmesh.types.BMFace]:
    pts = [base, base + Vector((0, 0, h * 0.5)), base + Vector((0, 0, h))]
    rm = (r0 + r1) * 0.5
    return add_tube(bm, pts, [r0, rm, r1], sides, zone, flute_amp=flute_amp, flute_freq=flute_freq, twist=0.0, cap_zone=cap_zone)


def add_ring_torus(
    bm: bmesh.types.BMesh,
    center: Vector,
    major_r: float,
    minor_r: float,
    maj_seg: int,
    min_seg: int,
    zone: str,
    rot: Tuple[float, float, float] = (0.0, 0.0, 0.0),
    oval_x: float = 1.0,
    oval_y: float = 1.0,
    arc: float = 2.0 * math.pi,
) -> List[bmesh.types.BMFace]:
    rmat = Euler(rot, 'XYZ').to_matrix()
    closed = abs(arc - 2.0 * math.pi) < 1e-3
    cnt = maj_seg if closed else maj_seg + 1
    rings: List[List[Vector]] = []
    for i in range(cnt):
        th = arc * i / maj_seg
        cx, cy = math.cos(th) * major_r * oval_x, math.sin(th) * major_r * oval_y
        rad_dir = Vector((math.cos(th) / max(oval_x, 1e-3), math.sin(th) / max(oval_y, 1e-3), 0.0)).normalized()
        up = Vector((0.0, 0.0, 1.0))
        ring: List[Vector] = []
        for j in range(min_seg):
            ph = 2.0 * math.pi * j / min_seg
            p = Vector((cx, cy, 0.0)) + rad_dir * (math.cos(ph) * minor_r) + up * (math.sin(ph) * minor_r)
            ring.append(center + rmat @ p)
        rings.append(ring)
    if closed:
        rings.append(list(rings[0]))
    return add_loft(bm, rings, zone, cap_start=not closed, cap_end=not closed)


def add_sphere_organic(
    bm: bmesh.types.BMesh,
    center: Vector,
    radii: Tuple[float, float, float],
    rings_n: int,
    segs_n: int,
    zone: str,
    deform: Optional[Callable[[float, float, float], float]] = None,
) -> List[bmesh.types.BMFace]:
    rx, ry, rz = radii
    all_rings: List[List[Vector]] = []
    for i in range(1, rings_n):
        lat = -0.5 * math.pi + math.pi * i / rings_n
        cl, sl = math.cos(lat), math.sin(lat)
        ring: List[Vector] = []
        for j in range(segs_n):
            lon = 2.0 * math.pi * j / segs_n
            dx, dy, dz = cl * math.cos(lon), cl * math.sin(lon), sl
            k = deform(dx, dy, dz) if deform else 1.0
            ring.append(center + Vector((dx * rx * k, dy * ry * k, dz * rz * k)))
        all_rings.append(ring)
    faces = add_loft(bm, all_rings, zone, cap_start=True, cap_end=True)
    # Offset pole caps gently out so poles aren't flat
    return faces


def add_crystal_spike(
    bm: bmesh.types.BMesh,
    base: Vector,
    direction: Vector,
    length: float,
    radius: float,
    sides: int,
    zone: str,
) -> List[bmesh.types.BMFace]:
    d = direction.normalized()
    pts = [base, base + d * (length * 0.62), base + d * (length * 0.88), base + d * length]
    radii = [radius * 0.92, radius * 1.02, radius * 0.42, radius * 0.03]
    faces = add_tube(bm, pts, radii, sides, zone, cap_start=True, cap_end=True)
    for f in faces:
        f.smooth = False
    return faces


def add_curved_blade(
    bm: bmesh.types.BMesh,
    base: Vector,
    forward: Vector,
    up: Vector,
    length: float,
    width: float,
    thickness: float,
    arch: float,
    segs: int,
    zone: str,
) -> List[bmesh.types.BMFace]:
    f = forward.normalized()
    u = (up - f * up.dot(f)).normalized()
    r = f.cross(u).normalized()
    rings: List[List[Vector]] = []
    for i in range(segs + 1):
        t = i / segs
        w = width * math.sin(max(0.08, math.pi * (t * 0.82 + 0.14))) * (1.0 - t * 0.72)
        th = thickness * (1.0 - t * 0.78)
        p = base + f * (length * t) + u * (math.sin(t * math.pi) * arch)
        ring = [
            p + r * w,
            p + u * th,
            p - r * w,
            p - u * th,
        ]
        rings.append(ring)
    faces = add_loft(bm, rings, zone, cap_start=True, cap_end=True)
    for fc in faces:
        fc.smooth = False
    return faces


def add_bezier(p0: Vector, p1: Vector, p2: Vector, p3: Vector, n: int) -> List[Vector]:
    pts = []
    for i in range(n):
        t = i / max(1, n - 1)
        mt = 1.0 - t
        pts.append(p0 * (mt ** 3) + p1 * (3 * mt * mt * t) + p2 * (3 * mt * t * t) + p3 * (t ** 3))
    return pts


def _assign_poly_uv_radial(bm: bmesh.types.BMesh, faces: Sequence[bmesh.types.BMFace], zone: str, span: float) -> None:
    lay = _uv_layer(bm)
    for f in faces:
        for lp in f.loops:
            u = (lp.vert.co.x / span + 0.5)
            v = (lp.vert.co.y / span + 0.5)
            lp[lay].uv = tile_uv(zone, u, v)


# ---------------------------------------------------------------------------
# 23 Sculpted Asset Builders (Vael-Mora Art Direction)
# ---------------------------------------------------------------------------

def build_env_terreno_vaelmora(bm: bmesh.types.BMesh) -> None:
    """50x50m 1:10 architectural diorama of Vael-Mora 500x500m terrain: 4 acid river arms,
    central Gate Island wedge, stepped biome plateaus, west ravine cleft, beveled marble outcrops."""
    N = 32
    half = 25.0
    lay = _uv_layer(bm)
    verts_grid: List[List[bmesh.types.BMVert]] = []
    heights = np.zeros((N, N), dtype=np.float32)

    for iy in range(N):
        row = []
        y = -half + 2.0 * half * iy / (N - 1)
        for ix in range(N):
            x = -half + 2.0 * half * ix / (N - 1)
            r = math.hypot(x, y)
            # 4 radial acid river arms intersecting near the central island (shifted slightly like cross)
            d_arm_x = abs(x)
            d_arm_y = abs(y)
            in_island = r < 5.6
            in_river = (min(d_arm_x, d_arm_y) < 3.0 and not in_island) or (5.6 <= r < 8.4)
            # West ravine cleft (Clareira Ancestral)
            in_ravine = (abs(x + 14.5) < 2.1 and abs(y - 2.0) < 9.5)
            # Multi-scale organic hill relief
            macro = (math.sin(x * 0.14) * math.cos(y * 0.12) * 0.85
                     + math.sin((x + y) * 0.09) * 0.65
                     + math.cos((x - y) * 0.21) * 0.35)
            if in_ravine:
                h = -2.2
            elif in_island:
                h = 1.65 + (1.0 - r / 5.6) * 0.45
            elif in_river:
                dist_edge = max(0.0, min(d_arm_x, d_arm_y) - 0.8)
                h = -0.75 + 0.18 * math.sin(r * 0.55) - 0.12 * (1.0 - min(1.0, dist_edge / 2.2))
            else:
                wedge = min(1.0, max(0.0, (min(d_arm_x, d_arm_y) - 3.0) / 3.8))
                rim = max(0.0, (r - 17.5) / 7.5) ** 1.4 * 2.2
                # NE Serpent massif higher, NW Forest gentle, SE Abyss stepped lagoon
                biome_lift = 1.5 if (x > 3 and y > 3) else (0.7 if (x < -3 and y > 3) else (0.45 if (x > 3 and y < -3) else 0.15))
                h = 0.85 + wedge * (1.15 + biome_lift) + macro * 0.52 + rim
            heights[iy, ix] = h
            row.append(bm.verts.new((x, y, h)))
        verts_grid.append(row)

    for iy in range(N - 1):
        for ix in range(N - 1):
            v00 = verts_grid[iy][ix]
            v10 = verts_grid[iy][ix + 1]
            v11 = verts_grid[iy + 1][ix + 1]
            v01 = verts_grid[iy + 1][ix]
            f = bm.faces.new((v00, v10, v11, v01))
            f.smooth = True
            cx = (v00.co.x + v11.co.x) * 0.5
            cy = (v00.co.y + v11.co.y) * 0.5
            cz = (v00.co.z + v10.co.z + v11.co.z + v01.co.z) * 0.25
            r = math.hypot(cx, cy)
            if cz < -1.3:
                z = "DARK_STONE"
            elif cz < 0.0:
                z = "WATER_ACID"
            elif r < 5.6:
                z = "SECONDARY"
            elif cx > 4.0 and cy > 4.0:
                z = "DARK_STONE" if cz > 3.2 else "MOSS_FLOOR"
            elif cx < -4.0 and cy > 4.0:
                z = "ORGANIC_B"
            elif cx > 4.0 and cy < -4.0:
                z = "ORGANIC_A"
            elif abs(cx) < 4.5 or abs(cy) < 4.5:
                z = "ACCENT_A"
            else:
                z = "PRIMARY"
            u0 = (ix / (N - 1) * 4.0) % 1.0
            v0 = (iy / (N - 1) * 4.0) % 1.0
            for lp, uv in zip(f.loops, ((0.08 + u0 * 0.84, 0.08 + v0 * 0.84),
                                        (0.08 + min(1.0, u0 + 0.12), 0.08 + v0 * 0.84),
                                        (0.08 + min(1.0, u0 + 0.12), 0.08 + min(1.0, v0 + 0.12)),
                                        (0.08 + u0 * 0.84, 0.08 + min(1.0, v0 + 0.12)))):
                lp[lay].uv = tile_uv(z, uv[0], uv[1])

    # Thick cliff skirt around outer perimeter so diorama never looks paper-thin
    skirt_z = -2.6
    edge_loops = [
        [verts_grid[0][ix] for ix in range(N)],
        [verts_grid[iy][N - 1] for iy in range(N)],
        [verts_grid[N - 1][N - 1 - ix] for ix in range(N)],
        [verts_grid[N - 1 - iy][0] for iy in range(N)],
    ]
    for el in edge_loops:
        bot = [bm.verts.new((v.co.x, v.co.y, skirt_z)) for v in el]
        for i in range(len(el) - 1):
            f = bm.faces.new((el[i], bot[i], bot[i + 1], el[i + 1]))
            f.smooth = False
            for lp, uv in zip(f.loops, ((0, 1), (0, 0), (1, 0), (1, 1))):
                lp[lay].uv = tile_uv("DARK_STONE", uv[0], uv[1])

    # Raised central Gate Island carved marble plinth & 4 low bridge abutments
    add_prism_column(bm, Vector((0, 0, 1.35)), 4.6, 4.1, 0.85, 16, "SECONDARY", cap_zone="RUNE_BAND")
    for a_deg in (0, 90, 180, 270):
        a = math.radians(a_deg)
        p = Vector((math.cos(a) * 6.9, math.sin(a) * 6.9, 0.65))
        add_bevel_box(bm, p, (4.2 if a_deg % 180 == 0 else 2.2, 2.2 if a_deg % 180 == 0 else 4.2, 0.75), "SECONDARY", bevel=0.14)
    # Sculpted basalt crags & glowing crystal spires around wedges
    for k, (cx, cy, ch, z) in enumerate([
        (14.5, 14.0, 5.2, "DARK_STONE"), (17.5, 10.5, 3.8, "DARK_STONE"), (-14.5, 15.0, 3.4, "CRYSTAL"),
        (-11.0, 13.0, 2.6, "CRYSTAL"), (15.0, -14.0, 2.8, "CRYSTAL"), (-15.0, -13.0, 3.0, "DARK_STONE"),
        (0.0, 18.0, 3.1, "SECONDARY"), (18.0, 1.5, 2.9, "DARK_STONE"),
    ]):
        ix = int((cx + half) / (2 * half) * (N - 1))
        iy = int((cy + half) / (2 * half) * (N - 1))
        bz = float(heights[max(0, min(N - 1, iy)), max(0, min(N - 1, ix))]) - 0.35
        add_crystal_spike(bm, Vector((cx, cy, bz)), Vector((math.sin(k) * 0.14, math.cos(k) * 0.14, 1.0)), ch, 1.35 if z == "DARK_STONE" else 0.75, 6, z)


def build_env_ponte_principal(bm: bmesh.types.BMesh) -> None:
    """Grand 34m ANU arched stone bridge: curved crowned deck, twin parabolic stone arches,
    fluted abutment piers, bronze corner lanterns, beveled stone balustrades."""
    L = 34.0
    W = 6.2
    segs = 20
    # Crowned curved roadway deck
    deck_rings: List[List[Vector]] = []
    for i in range(segs + 1):
        t = i / segs
        y = (t - 0.5) * L
        arch_z = 2.6 + math.sin(t * math.pi) * 1.65
        soffit_z = arch_z - (1.05 + 0.85 * abs(t - 0.5) * 2.0)
        # Sculpted trapezoid deck section with curb lips
        hw = W * 0.5
        deck_rings.append([
            Vector((-hw - 0.35, y, arch_z + 0.25)),
            Vector((-hw, y, arch_z + 0.25)),
            Vector((-hw, y, arch_z)),
            Vector((hw, y, arch_z)),
            Vector((hw, y, arch_z + 0.25)),
            Vector((hw + 0.35, y, arch_z + 0.25)),
            Vector((hw + 0.42, y, soffit_z + 0.45)),
            Vector((hw - 0.3, y, soffit_z)),
            Vector((-hw + 0.3, y, soffit_z)),
            Vector((-hw - 0.42, y, soffit_z + 0.45)),
        ])
    add_loft(bm, deck_rings, "PRIMARY", cap_start=True, cap_end=True, v_scale=4.0, cap_zone="SECONDARY")

    # Twin parabolic underside arch ribs spanning the river
    for sx in (-1.0, 1.0):
        pts = []
        for i in range(19):
            t = i / 18
            y = (t - 0.5) * (L - 3.0)
            z = 0.65 + math.sin(t * math.pi) * 2.95
            pts.append(Vector((sx * (W * 0.34), y, z)))
        add_tube(bm, pts, 0.58, 8, "SECONDARY", aspect_x=0.85, aspect_y=1.18)

    # Central bronze runner strip inlaid atop deck
    pts_c = [Vector((0.0, (i / 14 - 0.5) * (L - 1.0), 2.66 + math.sin(i / 14 * math.pi) * 1.65)) for i in range(15)]
    add_tube(bm, pts_c, 0.42, 6, "METAL_TRIM", aspect_x=1.55, aspect_y=0.14)

    # Balustrades: sweeping cap rails + turned stone balusters
    for sx in (-1.0, 1.0):
        rx = sx * (W * 0.5 + 0.16)
        rail_pts = [Vector((rx, (i / 16 - 0.5) * (L - 2.6), 3.68 + math.sin(i / 16 * math.pi) * 1.65)) for i in range(17)]
        add_tube(bm, rail_pts, 0.22, 6, "PRIMARY", aspect_x=1.2, aspect_y=0.72)
        for bi in range(13):
            t = (bi + 0.5) / 13.0
            y = (t - 0.5) * (L - 4.0)
            bz = 2.78 + math.sin(t * math.pi) * 1.65
            add_prism_column(bm, Vector((rx, y, bz)), 0.15, 0.12, 0.85, 6, "SECONDARY")
            if bi in (2, 6, 10):
                add_bevel_box(bm, Vector((rx, y, bz + 0.55)), (0.52, 0.52, 1.15), "METAL_TRIM", bevel=0.06)

    # Heavy fluted abutment piers at both ends + mid-arch buttresses + glowing jade lanterns
    for py in (-L * 0.44, L * 0.44):
        for sx in (-1.0, 1.0):
            px = sx * (W * 0.5 + 0.55)
            add_prism_column(bm, Vector((px, py, 0.0)), 1.05, 0.88, 3.2, 8, "DARK_STONE")
            add_prism_column(bm, Vector((px, py, 3.0)), 0.92, 0.72, 2.2, 8, "PRIMARY", flute_amp=0.09, flute_freq=8)
            add_prism_column(bm, Vector((px, py, 5.15)), 0.78, 0.48, 0.55, 8, "METAL_TRIM")
            add_crystal_spike(bm, Vector((px, py, 5.6)), Vector((0, 0, 1)), 0.95, 0.28, 6, "GLOW_MAIN")
    # Center keystone crest arch boss
    for sx in (-1.0, 1.0):
        add_bevel_box(bm, Vector((sx * (W * 0.5 + 0.25), 0.0, 4.1)), (0.55, 1.4, 1.65), "RUNE_BAND", bevel=0.08)


def build_trilha_raizes_elevada(bm: bmesh.types.BMesh) -> None:
    """18m elevated glass-root flanking walkway: braided jade/teal glass root arches,
    stepped mossy planked deck, dangling tendrils, crystal fork buds."""
    L = 18.0
    # 3 sweeping intertwined primary glass-root girders rising into an S-curve bridge
    for k, (x_off, ph, rad) in enumerate([(-1.45, 0.0, 0.52), (0.0, 2.1, 0.44), (1.45, 4.2, 0.52)]):
        pts = []
        rads = []
        for i in range(18):
            t = i / 17.0
            y = (t - 0.5) * L
            x = x_off + math.sin(t * math.pi * 2.0 + ph) * 0.42
            z = 0.25 + math.sin(t * math.pi) * 3.1 + (0.0 if k == 1 else math.sin(t * math.pi * 3.0 + ph) * 0.16)
            pts.append(Vector((x, y, z)))
            rads.append(rad * (1.28 - 0.45 * math.sin(t * math.pi)))
        add_tube(bm, pts, rads, 8, "PRIMARY" if k != 1 else "SECONDARY", flute_amp=0.10, flute_freq=6, twist=1.6)

    # Flaring support buttress roots anchoring down at quarters
    for y_anc in (-6.2, -2.8, 2.8, 6.2):
        for sx in (-1.0, 1.0):
            t = (y_anc / L) + 0.5
            top = Vector((sx * 1.65, y_anc, 0.45 + math.sin(t * math.pi) * 3.0))
            mid = Vector((sx * 2.35, y_anc + (0.6 if y_anc > 0 else -0.6), top.z * 0.48))
            bot = Vector((sx * 2.9, y_anc + (1.1 if y_anc > 0 else -1.1), 0.0))
            add_tube(bm, add_bezier(bot, bot + Vector((0, 0, 1.0)), mid, top, 8), [0.54, 0.42, 0.36, 0.32, 0.28, 0.26, 0.24, 0.22], 7, "SECONDARY")

    # Organic stone-and-root walkway planks stepping gently over the arch
    for i in range(15):
        t = (i + 0.5) / 15.0
        y = (t - 0.5) * (L - 1.2)
        z = 0.58 + math.sin(t * math.pi) * 3.15
        pitch = math.cos(t * math.pi) * 0.52
        w = 3.2 + 0.35 * math.sin(i * 1.7)
        add_bevel_box(bm, Vector((math.sin(i * 0.8) * 0.14, y, z)), (w, 0.96, 0.28), "MOSS_FLOOR" if i % 3 == 0 else "BONE_IVORY", rot=(pitch, 0.0, math.sin(i * 1.3) * 0.05), bevel=0.07)

    # Low braided side-rail vines + glowing crystal nodes nestled in root forks
    for sx in (-1.0, 1.0):
        pts_v = [Vector((sx * 1.85, (i / 13 - 0.5) * (L - 2.4), 1.48 + math.sin(i / 13 * math.pi) * 3.15)) for i in range(14)]
        add_tube(bm, pts_v, 0.12, 6, "PRIMARY", twist=2.0)
        for ci in (3, 7, 11):
            t = ci / 14.0
            p = Vector((sx * 1.95, (t - 0.5) * (L - 2.4), 1.5 + math.sin(t * math.pi) * 3.15))
            add_crystal_spike(bm, p, Vector((sx * 0.28, 0.0, 1.0)), 0.92, 0.22, 6, "CRYSTAL")


def build_templo_salao_octogonal(bm: bmesh.types.BMesh) -> None:
    """26m iconic open-top octagonal marble Temple of the Pendulum sanctuary:
    stepped stylobate, circular moat pit, raised central altar island, 8 fluted corner columns,
    molded portico & east passage lintels, bronze cornice & rune bands."""
    R_out = 12.6
    R_pit = 8.4
    R_isl = 3.6
    H_wall = 9.2
    # Stepped octagonal outer stylobate base (leaves recessed moat inside)
    add_ring_torus(bm, Vector((0, 0, 0.35)), (R_out + R_pit) * 0.5, 2.15, 8, 6, "SECONDARY", rot=(0, 0, math.pi / 8.0), oval_x=1.0, oval_y=1.0)
    # Recessed circular pit floor slab
    add_prism_column(bm, Vector((0, 0, 0.0)), R_pit + 0.4, R_pit + 0.4, 0.48, 16, "DARK_STONE")
    # Glowing water/acid moat ring rim
    add_ring_torus(bm, Vector((0, 0, 0.52)), (R_pit + R_isl) * 0.5 + 0.3, 0.24, 24, 6, "GLOW_MAIN")
    # Raised central sanctuary island + bronze rim collar
    add_prism_column(bm, Vector((0, 0, 0.40)), R_isl + 0.5, R_isl, 1.35, 16, "PRIMARY")
    add_ring_torus(bm, Vector((0, 0, 1.72)), R_isl + 0.12, 0.24, 16, 6, "METAL_TRIM")
    add_ring_torus(bm, Vector((0, 0, 1.75)), R_isl * 0.58, 0.10, 16, 6, "GLOW_ALT")

    # 8 octagonal walls (South & East open as tall arched portico portals!) + fluted corner columns
    for i in range(8):
        a0 = i * math.pi / 4.0
        a_mid = a0 + math.pi / 8.0
        cx = math.cos(a0) * (R_out - 0.5)
        cy = math.sin(a0) * (R_out - 0.5)
        # Fluted corner pillar with pedestal plinth & lotus bronze capital
        add_prism_column(bm, Vector((cx, cy, 0.6)), 1.25, 1.05, 1.1, 8, "DARK_STONE")
        add_prism_column(bm, Vector((cx, cy, 1.7)), 0.92, 0.78, H_wall - 1.5, 10, "PRIMARY", flute_amp=0.08, flute_freq=10)
        add_prism_column(bm, Vector((cx, cy, H_wall + 0.1)), 0.85, 1.28, 0.75, 8, "METAL_TRIM")

        mx = math.cos(a_mid) * (R_out - 0.85)
        my = math.sin(a_mid) * (R_out - 0.85)
        yaw = a_mid + math.pi * 0.5
        seg_len = 2.0 * (R_out - 0.85) * math.tan(math.pi / 8.0) - 0.6
        is_portal = i in (5, 7)  # South (-Y) & East (+X) open passages
        if is_portal:
            for side in (-1.0, 1.0):
                off = Vector((math.cos(yaw) * side * seg_len * 0.36, math.sin(yaw) * side * seg_len * 0.36, 0.0))
                add_bevel_box(bm, Vector((mx, my, 4.9)) + off, (seg_len * 0.28, 1.15, 7.6), "PRIMARY", rot=(0, 0, yaw), bevel=0.10)
            # Ornate stepped lintel beam + rune frieze
            add_bevel_box(bm, Vector((mx, my, 8.95)), (seg_len * 0.96, 1.55, 1.15), "METAL_TRIM", rot=(0, 0, yaw), bevel=0.12)
            add_bevel_box(bm, Vector((mx, my, 7.95)), (seg_len * 0.56, 1.25, 0.55), "RUNE_BAND", rot=(0, 0, yaw), bevel=0.05)
        else:
            add_bevel_box(bm, Vector((mx, my, 4.4)), (seg_len, 1.05, 6.8), "SECONDARY", rot=(0, 0, yaw), bevel=0.10)
            add_bevel_box(bm, Vector((mx, my, 6.1)), (seg_len - 0.3, 1.22, 0.82), "RUNE_BAND", rot=(0, 0, yaw), bevel=0.06)
            add_bevel_box(bm, Vector((mx, my, 8.45)), (seg_len + 0.35, 1.48, 0.95), "METAL_TRIM", rot=(0, 0, yaw), bevel=0.10)

    # Upper cornice ring connecting all 8 capitals cleanly
    add_ring_torus(bm, Vector((0, 0, H_wall + 0.72)), R_out - 0.5, 0.45, 8, 6, "METAL_TRIM")
    # South causeway stub connecting portico directly to central island
    add_bevel_box(bm, Vector((0, -6.2, 1.15)), (2.8, 5.4, 0.65), "PRIMARY", bevel=0.08)


def build_templo_teto_marmore(bm: bmesh.types.BMesh) -> None:
    """24m octagonal coffered marble dome-roof (Past intact temple state):
    molded drum cornice, 8 curved bronze-trimmed vault ribs, open skylight oculus collar."""
    R = 11.8
    # Tiered octagonal architrave drum base
    add_ring_torus(bm, Vector((0, 0, 0.45)), R * 0.96, 0.65, 8, 6, "SECONDARY")
    add_ring_torus(bm, Vector((0, 0, 1.05)), R * 0.93, 0.40, 8, 6, "METAL_TRIM")
    # Coffered octagonal vault shell rising smoothly to open oculus ring
    rings: List[List[Vector]] = []
    tiers = 8
    sides = 16
    for ti in range(tiers + 1):
        t = ti / tiers
        ang_el = t * math.pi * 0.40
        rad = R * (0.94 * math.cos(ang_el) + 0.04)
        z = 0.85 + math.sin(ang_el) * 5.2
        ring = []
        for s in range(sides):
            th = 2.0 * math.pi * s / sides
            oct_mod = 1.0 + 0.045 * math.cos(8 * th)
            ring.append(Vector((math.cos(th) * rad * oct_mod, math.sin(th) * rad * oct_mod, z)))
        rings.append(ring)
    add_loft(bm, rings, "PRIMARY", cap_start=False, cap_end=False, v_scale=2.0)

    # Inner underside liner so roof reads solidly from below too
    in_rings = [[Vector((v.x * 0.92, v.y * 0.92, max(0.5, v.z - 0.55))) for v in r] for r in reversed(rings)]
    add_loft(bm, in_rings, "SECONDARY", cap_start=False, cap_end=False)

    # 8 sweeping radial bronze vault ribs meeting the oculus skylight collar
    for i in range(8):
        th = 2.0 * math.pi * i / 8.0
        pts = []
        for ti in range(9):
            t = ti / 8.0
            el = t * math.pi * 0.40
            rad = (R * 0.96 * math.cos(el) + 0.55)
            z = 0.90 + math.sin(el) * 5.38
            pts.append(Vector((math.cos(th) * rad, math.sin(th) * rad, z)))
        add_tube(bm, pts, 0.34, 6, "METAL_TRIM", aspect_x=0.8, aspect_y=1.2)
        # Carved cornice boss finials at each corner
        add_crystal_spike(bm, Vector((math.cos(th) * R * 0.97, math.sin(th) * R * 0.97, 1.35)), Vector((0, 0, 1)), 1.45, 0.36, 6, "GLOW_ALT")

    # Open skylight oculus crown collar + bronze rune halo
    top_r = rings[-1][0].xy.length
    top_z = rings[-1][0].z
    add_ring_torus(bm, Vector((0, 0, top_z)), top_r, 0.58, 16, 8, "METAL_TRIM")
    add_ring_torus(bm, Vector((0, 0, top_z + 0.25)), top_r * 0.92, 0.16, 16, 6, "GLOW_ALT")


def build_templo_ponte_intacta(bm: bmesh.types.BMesh) -> None:
    """12m Past-era intact marble bridge span with double-rib arch, bronze runner & turned balustrades."""
    L, W = 12.0, 5.2
    segs = 14
    rings = []
    for i in range(segs + 1):
        t = i / segs
        y = (t - 0.5) * L
        tz = 1.65 + math.sin(t * math.pi) * 0.68
        bz = tz - (0.62 + 0.42 * abs(t - 0.5) * 2.0)
        hw = W * 0.5
        rings.append([
            Vector((-hw - 0.22, y, tz + 0.16)), Vector((-hw, y, tz + 0.16)),
            Vector((-hw, y, tz)), Vector((hw, y, tz)),
            Vector((hw, y, tz + 0.16)), Vector((hw + 0.22, y, tz + 0.16)),
            Vector((hw + 0.28, y, bz + 0.22)), Vector((-hw - 0.28, y, bz + 0.22)),
        ])
    add_loft(bm, rings, "PRIMARY", cap_start=True, cap_end=True, v_scale=2.0)
    # Double underside arch ribs
    for sx in (-1.0, 1.0):
        pts = [Vector((sx * 1.55, (i / 12 - 0.5) * (L - 0.8), 0.35 + math.sin(i / 12 * math.pi) * 1.38)) for i in range(13)]
        add_tube(bm, pts, 0.36, 8, "METAL_TRIM")
    # Glowing gold-amber inlay strip
    add_tube(bm, [Vector((0, (i / 10 - 0.5) * (L - 0.6), 1.68 + math.sin(i / 10 * math.pi) * 0.68)) for i in range(11)], 0.26, 6, "GLOW_ALT", aspect_x=1.8, aspect_y=0.14)
    # Parapets & turned balusters
    for sx in (-1.0, 1.0):
        rx = sx * (W * 0.5 + 0.08)
        rpts = [Vector((rx, (i / 12 - 0.5) * (L - 0.8), 2.58 + math.sin(i / 12 * math.pi) * 0.68)) for i in range(13)]
        add_tube(bm, rpts, 0.16, 6, "PRIMARY", aspect_x=1.25, aspect_y=0.72)
        for bi in range(7):
            t = (bi + 0.5) / 7.0
            y = (t - 0.5) * (L - 1.6)
            bz = 1.78 + math.sin(t * math.pi) * 0.68
            add_prism_column(bm, Vector((rx, y, bz)), 0.14, 0.10, 0.78, 6, "METAL_TRIM" if bi in (0, 3, 6) else "SECONDARY")
        for py in (-L * 0.46, L * 0.46):
            add_bevel_box(bm, Vector((rx, py, 1.85)), (0.65, 0.75, 2.2), "SECONDARY", bevel=0.08)
            add_crystal_spike(bm, Vector((rx, py, 2.95)), Vector((0, 0, 1)), 0.58, 0.18, 6, "GLOW_ALT")


def build_templo_ponte_quebrada(bm: bmesh.types.BMesh) -> None:
    """12m Present-era shattered marble bridge (~2.3k tris): two cantilevered broken spans with
    sheared underside arch ribs, chipped ashlar masonry lips, bent twin bronze rebar, and rubble."""
    L, W = 12.0, 5.4
    for side in (-1.0, 1.0):
        tilt = 0.22 * side
        segs = 8
        rings = []
        for i in range(segs + 1):
            t = i / segs
            y_base = side * (L * 0.5 - t * 4.45)
            z_off = -t * t * 0.78
            jag = (math.sin(i * 2.3 + side) * 0.36) if i >= segs - 1 else 0.0
            hw = W * 0.5 * (1.0 - (0.09 if i == segs else 0.0))
            rings.append([
                Vector((-hw - 0.24, y_base + jag, 1.82 + z_off)),
                Vector((-hw, y_base + jag * 0.7, 1.82 + z_off)),
                Vector((-hw, y_base + jag * 0.5, 1.66 + z_off)),
                Vector((hw, y_base - jag * 0.5, 1.66 + z_off)),
                Vector((hw, y_base - jag * 0.7, 1.82 + z_off)),
                Vector((hw + 0.24, y_base - jag, 1.82 + z_off)),
                Vector((hw + 0.30, y_base - jag * 0.9, 1.02 + z_off)),
                Vector((-hw - 0.30, y_base + jag * 0.8, 1.02 + z_off)),
            ])
        add_loft(bm, rings, "SECONDARY", cap_start=True, cap_end=True, cap_zone="DARK_STONE")
        # Sheared underside stone arch ribs snapping abruptly over the chasm
        for sx in (-1.0, 1.0):
            arch_pts = add_bezier(
                Vector((sx * 1.65, side * 5.65, 0.32)),
                Vector((sx * 1.62, side * 4.15, 1.08)),
                Vector((sx * 1.56, side * 2.95, 1.24)),
                Vector((sx * 1.48, side * 1.85, 0.86)),
                8,
            )
            add_tube(bm, arch_pts, [0.42, 0.38, 0.36, 0.34, 0.32, 0.28, 0.22, 0.14], 7, "METAL_TRIM")
            rx = sx * (W * 0.5 + 0.10)
            # Fluted abutment piers + glowing weathered runes
            add_bevel_box(bm, Vector((rx, side * 5.30, 1.55)), (0.76, 0.92, 2.95), "PRIMARY", bevel=0.09)
            add_bevel_box(bm, Vector((rx, side * 5.30, 3.05)), (0.86, 1.02, 0.34), "METAL_TRIM", bevel=0.06)
            # Cracked stepped balustrade stubs with turned remnants
            add_bevel_box(bm, Vector((rx, side * 3.65, 2.08)), (0.36, 2.15, 0.56), "SECONDARY", rot=(tilt * 0.65, 0.0, 0.05 * side), bevel=0.06)
            for bi in range(3):
                by = side * (4.4 - bi * 0.82)
                add_prism_column(bm, Vector((rx, by, 1.68)), 0.15, 0.12, 0.68 - bi * 0.09, 6, "PRIMARY")
            # Twin bent snapped bronze rebar rods poking dramatically into the chasm
            for r_off, z_d in ((-0.26, 0.0), (0.28, 0.22)):
                rod_pts = add_bezier(
                    Vector((sx * (1.42 + r_off), side * 2.15, 1.38 + z_d * 0.4)),
                    Vector((sx * (1.36 + r_off), side * 1.15, 1.16 - z_d * 0.2)),
                    Vector((sx * (1.28 + r_off), side * 0.62, 0.72 - z_d)),
                    Vector((sx * (1.20 + r_off), side * 0.32, 0.34 - z_d * 0.5)),
                    6,
                )
                add_tube(bm, rod_pts, [0.11, 0.09, 0.08, 0.07, 0.06, 0.035], 6, "METAL_DARK")
        # Chipped overhanging stone masonry teeth along the broken lip
        for k in range(4):
            kx = -1.9 + k * 1.25
            add_bevel_box(bm, Vector((kx, side * 1.55, 0.92)), (0.85, 0.72, 0.42), "PRIMARY" if k % 2 == 0 else "DARK_STONE",
                          rot=(tilt * 1.1, (k - 1.5) * 0.08, k * 0.16), bevel=0.08)

    # Shattered fallen rubble slabs & cracked balusters scattered solidly below the gap
    rng = random.Random(42)
    for k in range(14):
        rx = rng.uniform(-2.4, 2.4)
        ry = rng.uniform(-2.0, 2.0)
        sx, sy, sz = rng.uniform(0.62, 1.48), rng.uniform(0.55, 1.32), rng.uniform(0.36, 0.92)
        add_bevel_box(bm, Vector((rx, ry, sz * 0.46)), (sx, sy, sz),
                      "PRIMARY" if k % 3 == 0 else ("METAL_TRIM" if k % 5 == 0 else "DARK_STONE"),
                      rot=(rng.uniform(-0.32, 0.32), rng.uniform(-0.32, 0.32), rng.uniform(0, 3.14)), bevel=0.09)


def build_templo_corrente_pesada(bm: bmesh.types.BMesh) -> None:
    """8.5m Heavy Containment Chain Anchor (Trava 1): octagonal basalt plinth, bronze rune collar,
    9 sculpted interlocking forged-gunmetal oval chain links curving up in tension."""
    add_prism_column(bm, Vector((0, 0, 0.0)), 2.25, 1.92, 0.65, 8, "DARK_STONE")
    add_prism_column(bm, Vector((0, 0, 0.62)), 1.65, 1.35, 0.45, 8, "METAL_TRIM")
    add_ring_torus(bm, Vector((0, 0, 1.02)), 1.22, 0.14, 16, 6, "GLOW_ALT")
    # Heavy bolted anchor shackle hoop
    add_ring_torus(bm, Vector((0, 0, 1.55)), 0.72, 0.22, 16, 8, "METAL_DARK", rot=(math.pi * 0.5, 0, 0), oval_x=0.85, oval_y=1.18)
    # 9 alternating interlocking oval links arcing slightly in tension
    for k in range(9):
        t = k / 8.0
        cx = math.sin(t * 1.45) * 0.48
        cy = -math.sin(t * 1.1) * 0.28
        cz = 2.25 + k * 0.72
        rot_z = 0.0 if k % 2 == 0 else math.pi * 0.5
        rot_y = math.cos(t * 1.4) * 0.12
        add_ring_torus(bm, Vector((cx, cy, cz)), 0.48, 0.14, 14, 8, "METAL_DARK" if k % 3 != 0 else "METAL_TRIM", rot=(math.pi * 0.5, rot_y, rot_z), oval_x=0.72, oval_y=1.22)
    # Upper lock-seal ring collar crowning link 7
    add_ring_torus(bm, Vector((0.44, -0.25, 6.75)), 0.84, 0.12, 16, 6, "GLOW_ALT", rot=(0.15, 0.12, 0.0))


def build_templo_redoma_energetica(bm: bmesh.types.BMesh) -> None:
    """9.6m harmonic geodesic energy containment dome cage: octagonal carved bronze emitter base,
    8 sweeping curved meridian energy-ribs meeting an upper keystone halo, 2 equatorial rune rings."""
    R = 4.65
    # Octagonal emitter ring base
    add_ring_torus(bm, Vector((0, 0, 0.32)), R * 0.94, 0.38, 16, 8, "DARK_STONE")
    add_ring_torus(bm, Vector((0, 0, 0.62)), R * 0.92, 0.18, 16, 6, "METAL_TRIM")
    # 8 sweeping meridian energy ribs curving gracefully to the crown halo
    for i in range(8):
        th = 2.0 * math.pi * i / 8.0
        pts = []
        for s in range(13):
            t = s / 12.0
            el = t * math.pi * 0.46
            rad = R * 0.92 * math.cos(el)
            z = 0.45 + math.sin(el) * (R * 1.88)
            pts.append(Vector((math.cos(th) * rad, math.sin(th) * rad, z)))
        add_tube(bm, pts, 0.14 if i % 2 == 0 else 0.10, 6, "GLOW_MAIN" if i % 2 == 0 else "METAL_TRIM")
        # Base emitter pylon fin
        bx, by = math.cos(th) * (R * 0.95), math.sin(th) * (R * 0.95)
        add_crystal_spike(bm, Vector((bx, by, 0.52)), Vector((math.cos(th) * -0.15, math.sin(th) * -0.15, 1.0)), 1.35, 0.24, 6, "CRYSTAL")
    # 2 interlocking equatorial rune rings + crown keystone halo + floating inner core spire
    add_ring_torus(bm, Vector((0, 0, R * 0.72)), R * 0.86, 0.13, 24, 6, "GLOW_MAIN")
    add_ring_torus(bm, Vector((0, 0, R * 1.28)), R * 0.62, 0.11, 20, 6, "GLOW_ALT")
    add_ring_torus(bm, Vector((0, 0, R * 1.84)), 1.05, 0.22, 16, 8, "METAL_TRIM")
    add_crystal_spike(bm, Vector((0, 0, R * 1.48)), Vector((0, 0, 1)), 1.65, 0.42, 6, "GLOW_MAIN")


def build_ponte_colossal_raizes(bm: bmesh.types.BMesh) -> None:
    """26m colossal ancient-tree root bridge arching over the ravine: massive flaring buttress trunks,
    5 braided catenary bark & jade-glass root cables, sculpted living deck slats, hanging vines."""
    L = 26.0
    for k, (x_off, ph, rad, zn) in enumerate([
        (-2.9, 0.0, 0.92, "SECONDARY"),
        (-1.4, 1.4, 0.68, "PRIMARY"),
        (0.0,  2.8, 0.76, "SECONDARY"),
        (1.4,  4.1, 0.68, "PRIMARY"),
        (2.9,  5.2, 0.92, "SECONDARY"),
    ]):
        pts = []
        rads = []
        for i in range(20):
            t = i / 19.0
            y = (t - 0.5) * L
            x = x_off + math.sin(t * math.pi * 2.0 + ph) * 0.55
            z = 0.2 + math.sin(t * math.pi) * 6.4 - (0.35 if abs(x_off) < 2 else 0.0)
            pts.append(Vector((x, y, z)))
            rads.append(rad * (1.42 - 0.58 * math.sin(t * math.pi)))
        add_tube(bm, pts, rads, 8, zn, flute_amp=0.14, flute_freq=6, twist=2.2)

    # Thick flaring buttress root anchors at both ravine banks
    for sy in (-1.0, 1.0):
        for sx in (-1.0, 1.0):
            p0 = Vector((sx * 4.2, sy * (L * 0.46), 0.0))
            p3 = Vector((sx * 2.2, sy * (L * 0.28), 5.6))
            add_tube(bm, add_bezier(p0, p0 + Vector((0, -sy * 1.4, 3.2)), p3 + Vector((sx * 0.9, sy * 1.8, -1.6)), p3, 10),
                     [1.15 - i * 0.07 for i in range(10)], 7, "SECONDARY", flute_amp=0.12, flute_freq=5)
        # Mossy carved stone threshold lip
        add_bevel_box(bm, Vector((0, sy * (L * 0.44), 0.68)), (6.8, 2.2, 0.95), "DARK_STONE", bevel=0.18)

    # Stepped ancient root deck ribs across top of arch
    for i in range(16):
        t = (i + 0.5) / 16.0
        y = (t - 0.5) * (L - 3.6)
        z = 0.95 + math.sin(t * math.pi) * 6.25
        pitch = math.cos(t * math.pi) * 0.52
        add_bevel_box(bm, Vector((0, y, z)), (5.4 + 0.4 * math.sin(i * 1.6), 1.05, 0.36), "MOSS_FLOOR" if i % 2 == 0 else "SECONDARY", rot=(pitch, 0, math.sin(i * 1.1) * 0.04), bevel=0.09)

    # Glowing jade spore crystals + dangling root tendrils beneath arch
    for sx in (-1.0, 1.0):
        for ti in (0.28, 0.50, 0.72):
            y = (ti - 0.5) * L
            z = 0.45 + math.sin(ti * math.pi) * 6.2
            add_crystal_spike(bm, Vector((sx * 3.1, y, z + 0.4)), Vector((sx * 0.35, 0, 1)), 1.55, 0.34, 6, "CRYSTAL")
            vine = [Vector((sx * 2.4, y, z - 0.4)), Vector((sx * 2.2, y + 0.3, z - 2.2)), Vector((sx * 2.35, y - 0.2, max(0.0, z - 3.8)))]
            add_tube(bm, vine, [0.22, 0.14, 0.07], 5, "PRIMARY")


def build_bolsa_acido_raizes(bm: bmesh.types.BMesh) -> None:
    """4.8m acid-root sac: dark gnarled root claws cradling a bulbous translucent-emerald
    acid bladder with organic rib veins, glistening bubble pustules, wet basalt skirt."""
    # Fractured wet basalt & charred bark base skirt
    for k in range(7):
        ang = 2.0 * math.pi * k / 7.0
        add_bevel_box(bm, Vector((math.cos(ang) * 1.55, math.sin(ang) * 1.55, 0.34)), (1.15, 0.85, 0.68), "DARK_STONE", rot=(0.12, -0.1, ang + 0.4), bevel=0.14)
    # Central bulbous taut acid bladder
    def _bladder(dx, dy, dz):
        return 1.0 + 0.12 * math.sin(math.atan2(dy, dx) * 5.0) * (1.0 - dz * dz) + 0.06 * math.cos(dz * 7.0)
    add_sphere_organic(bm, Vector((0, 0, 1.48)), (1.35, 1.28, 1.38), 12, 16, "ORGANIC_A", _bladder)
    # Glistening acid pustule bubbles popping along upper shoulder
    for k, (bx, by, bz, br) in enumerate([
        (0.75, -0.55, 2.22, 0.38), (-0.68, -0.45, 2.08, 0.32), (0.18, 0.72, 2.35, 0.35),
        (-0.35, -0.82, 1.85, 0.26), (0.95, 0.30, 1.72, 0.28), (-0.82, 0.50, 1.90, 0.30),
    ]):
        add_sphere_organic(bm, Vector((bx, by, bz)), (br, br, br * 0.92), 7, 10, "GLOW_MAIN")
    # 6 gnarled root claws rising around and gripping the acid sac
    for i in range(6):
        ang = 2.0 * math.pi * i / 6.0 + 0.25
        ca, sa = math.cos(ang), math.sin(ang)
        pts = add_bezier(
            Vector((ca * 2.25, sa * 2.25, 0.0)),
            Vector((ca * 1.92, sa * 1.92, 1.1)),
            Vector((ca * 1.42, sa * 1.42, 2.4)),
            Vector((ca * 0.72, sa * 0.72, 2.95 + (i % 2) * 0.28)),
            9,
        )
        add_tube(bm, pts, [0.46, 0.38, 0.34, 0.30, 0.26, 0.22, 0.18, 0.13, 0.06], 7, "SECONDARY" if i % 2 == 0 else "ORGANIC_B", flute_amp=0.14, flute_freq=4)


def build_veios_cristal_solo(bm: bmesh.types.BMesh) -> None:
    """10m directional crystal vein cluster (~2.1k tris): sinuous sculpted basalt fissure bed,
    glowing branching emerald seams, and tiered forward-angled hexagonal crystal blade clusters."""
    pts = [Vector((math.sin(i / 14 * math.pi * 1.8) * 0.62, (i / 14 - 0.5) * 9.8, 0.24)) for i in range(15)]
    rads = [1.05, 1.24, 1.32, 1.22, 1.36, 1.28, 1.22, 1.16, 1.12, 1.02, 0.94, 0.80, 0.64, 0.44, 0.24]
    add_tube(bm, pts, rads, 10, "DARK_STONE", aspect_x=1.55, aspect_y=0.38, flute_amp=0.14, flute_freq=5)
    # Glowing molten-emerald seam vein winding down center of fissure
    vpts = [Vector((p.x, p.y, 0.56)) for p in pts]
    add_tube(bm, vpts, [max(0.08, 0.26 - i * 0.012) for i in range(15)], 8, "GLOW_MAIN", aspect_x=1.42, aspect_y=0.22)
    # Flanking sculpted stone ridge fragments along fissure lips
    for i in range(12):
        t = (i + 0.5) / 12.0
        y = (t - 0.5) * 9.0
        cx = math.sin(t * math.pi * 1.8) * 0.62
        sx = -1.0 if i % 2 == 0 else 1.0
        add_bevel_box(bm, Vector((cx + sx * 1.15, y, 0.22)), (0.85, 0.65, 0.42), "DARK_STONE",
                      rot=(0.12, -sx * 0.24, i * 0.55), bevel=0.10)
    # Tiered forward-angled hexagonal hero crystal blades aiming along -Y (Unity +Z)
    for i in range(14):
        t = i / 13.0
        y = (t - 0.5) * 8.9
        x = math.sin(t * math.pi * 1.8) * 0.62
        lean_x = 0.36 if i % 2 == 0 else -0.36
        h_sp = 0.72 + 0.98 * math.sin(t * math.pi)
        add_crystal_spike(bm, Vector((x + lean_x * 0.55, y, 0.36)), Vector((lean_x, -0.58, 0.85)), h_sp, 0.26 + 0.10 * (1.0 - t), 6, "CRYSTAL")
        # Accompanying micro shard at base of each hero blade
        add_crystal_spike(bm, Vector((x + lean_x * 1.25, y + 0.25, 0.22)), Vector((lean_x * 1.35, -0.45, 0.72)), h_sp * 0.56, 0.15, 6, "GLOW_ALT" if i % 3 == 0 else "CRYSTAL")
    # 4 branching minor side-veins with glowing tip shards
    for sx, y0, lng in ((-1.0, -2.0, 2.1), (1.0, -0.4, 2.2), (-1.0, 1.4, 1.9), (1.0, 2.8, 1.6)):
        bpts = [Vector((sx * 0.5, y0, 0.22)), Vector((sx * 1.25, y0 - 0.75, 0.20)), Vector((sx * lng, y0 - 1.55, 0.14))]
        add_tube(bm, bpts, [0.46, 0.30, 0.14], 6, "GLOW_MAIN", aspect_x=1.4, aspect_y=0.28)
        add_crystal_spike(bm, bpts[1], Vector((sx * 0.45, -0.6, 0.8)), 0.86, 0.22, 6, "CRYSTAL")


def build_boss_serpente_corpo(bm: bmesh.types.BMesh) -> None:
    """24m Shadow-of-the-Colossus coiled cosmic serpent body (clean watertight sculpted helix):
    3.15 muscular tapering helical turns, ridged golden ventral scutes, obsidian dorsal spines,
    and an ornate upper rune collar ready to mount the 3 colossal heads."""
    turns = 3.15
    segs = 72
    H = 22.8
    R_base = 6.2
    pts: List[Vector] = []
    rads: List[float] = []
    for i in range(segs):
        t = i / (segs - 1)
        ang = t * turns * 2.0 * math.pi
        rad_coil = R_base * (1.0 - 0.14 * t) + math.sin(ang * 2.0) * 0.35
        z = 1.6 + t * (H - 2.8)
        pts.append(Vector((math.cos(ang) * rad_coil, math.sin(ang) * rad_coil, z)))
        thick = 2.05 * math.sin(max(0.18, t * 0.88 + 0.12) * math.pi)
        rads.append(max(0.62, thick))

    add_tube(bm, pts, rads, 10, "PRIMARY", aspect_x=1.08, aspect_y=0.94, flute_amp=0.04, flute_freq=5)
    for i in range(2, segs - 1, 2):
        t = i / (segs - 1)
        ang = t * turns * 2.0 * math.pi
        p = pts[i]
        out_dir = Vector((math.cos(ang), math.sin(ang), 0.0)).normalized()
        in_down = (-out_dir * 0.72 + Vector((0, 0, -0.68))).normalized()
        r_loc = rads[i]
        bp = p + in_down * (r_loc * 0.78)
        add_bevel_box(bm, bp, (r_loc * 0.92, r_loc * 0.62, 0.34), "SECONDARY", rot=(0.0, 0.45, ang), bevel=0.06)
        sp_dir = (out_dir * 0.82 + Vector((0, 0, 0.56))).normalized()
        add_crystal_spike(bm, p + sp_dir * (r_loc * 0.65), sp_dir, r_loc * 0.95 + 0.48, 0.30 + 0.08 * (1.0 - t), 4, "METAL_DARK" if i % 4 else "GLOW_MAIN")
    # Ornate bronze-and-rune collar crowning the upper neck exit
    add_ring_torus(bm, pts[-2], 1.45, 0.24, 14, 6, "METAL_TRIM", rot=(0.2, 0.35, 0.0))
    # Grounding anchor tail sweep curling gracefully onto z=0
    t_pts = add_bezier(pts[0], pts[0] + Vector((0.8, -1.8, -0.9)), Vector((4.8, -4.4, 0.25)), Vector((2.6, -5.6, 0.0)), 8)
    add_tube(bm, t_pts, [rads[0] * 0.95, 1.05, 0.88, 0.72, 0.56, 0.42, 0.28, 0.14], 8, "PRIMARY")


def _build_serpent_head_base(
    bm: bmesh.types.BMesh,
    scale_zone: str,
    accent_zone: str,
    eye_zone: str,
    jaw_open: float = 0.28,
) -> None:
    """Shared sculptural dragon-serpent skull (~1.8k tris base) facing Blender -Y (Unity +Z)."""
    stations = [
        ( 2.45, 0.36, 1.42, 1.24),
        ( 1.75, 0.52, 1.62, 1.38),
        ( 0.85, 0.64, 1.56, 1.30),
        ( 0.00, 0.60, 1.36, 1.12),
        (-0.90, 0.44, 1.08, 0.84),
        (-1.85, 0.30, 0.80, 0.62),
        (-2.65, 0.24, 0.58, 0.44),
        (-3.15, 0.20, 0.34, 0.28),
    ]
    rings = []
    for y, zc, rx, rz in stations:
        ring = []
        for j in range(14):
            ang = 2.0 * math.pi * j / 14.0
            ca, sa = math.cos(ang), math.sin(ang)
            brow = 0.24 if (-0.25 < y < 1.25 and sa > 0.32 and abs(ca) > 0.28) else 0.0
            cheek = 0.16 if (0.3 < y < 1.8 and abs(ca) > 0.72 and sa < 0.15) else 0.0
            ring.append(Vector((ca * (rx + cheek), y, zc + sa * (rz * (0.68 if sa < 0 else 1.08)) + brow)))
        rings.append(ring)
    add_loft(bm, rings, scale_zone, cap_start=True, cap_end=True)

    # Articulated neck vertebra collar behind skull so it reads as a grand sculpted bust
    add_ring_torus(bm, Vector((0, 2.25, 0.36)), 1.42, 0.28, 16, 8, accent_zone, rot=(math.pi * 0.5, 0, 0))
    add_ring_torus(bm, Vector((0, 1.78, 0.48)), 1.56, 0.16, 16, 6, "METAL_DARK", rot=(math.pi * 0.5, 0, 0))

    # Sculpted articulated lower jaw angled open revealing fangs & teeth row
    j_rot = Matrix.Translation(Vector((0, 1.05, -0.04))) @ Matrix.Rotation(-jaw_open, 4, 'X') @ Matrix.Translation(Vector((0, -1.05, 0.04)))
    j_stations = [
        ( 1.55, -0.14, 1.18, 0.46),
        ( 0.65, -0.22, 1.04, 0.40),
        (-0.35, -0.22, 0.86, 0.34),
        (-1.45, -0.18, 0.64, 0.28),
        (-2.55, -0.10, 0.38, 0.20),
    ]
    j_rings = []
    for y, zc, rx, rz in j_stations:
        ring = []
        for j in range(10):
            ang = 2.0 * math.pi * j / 10.0
            p = Vector((math.cos(ang) * rx, y, zc + math.sin(ang) * rz))
            ring.append(j_rot @ p)
        j_rings.append(ring)
    add_loft(bm, j_rings, "SECONDARY", cap_start=True, cap_end=True)

    for sx in (-1.0, 1.0):
        # Curved venomous front fangs + row of smaller teeth
        add_crystal_spike(bm, Vector((sx * 0.46, -2.25, -0.02)), Vector((sx * 0.06, -0.18, -1.0)), 0.82, 0.13, 5, "BONE_IVORY")
        for ti, ty in enumerate((-1.80, -1.35, -0.90)):
            add_crystal_spike(bm, Vector((sx * (0.50 + ti * 0.10), ty, -0.02)), Vector((sx * 0.08, -0.06, -1.0)), 0.44 - ti * 0.05, 0.08, 4, "BONE_IVORY")
            add_crystal_spike(bm, j_rot @ Vector((sx * (0.42 + ti * 0.10), ty + 0.12, -0.04)), (j_rot.to_3x3() @ Vector((sx * 0.06, 0.0, 1.0))), 0.34 - ti * 0.04, 0.07, 4, "BONE_IVORY")
        # Sculpted heavy brow horn cowl over glowing eyes
        add_curved_blade(bm, Vector((sx * 0.85, -0.78, 1.08)), Vector((sx * 0.28, 1.0, 0.35)), Vector((0, 0, 1)), 1.55, 0.30, 0.12, 0.22, 5, accent_zone)
        add_sphere_organic(bm, Vector((sx * 1.06, -0.18, 0.88)), (0.30, 0.38, 0.22), 7, 10, eye_zone)


def build_boss_serpente_cabeca_passado(bm: bmesh.types.BMesh) -> None:
    """Head of the Past (~2.5k tris): melancholic regal dragon skull, antique-gold crown crest,
    double sorrowful tilted halo, gracefully curled cheek barbels."""
    _build_serpent_head_base(bm, "PRIMARY", "METAL_TRIM", "GLOW_ALT", jaw_open=0.22)
    for sx, h_sp in ((-1.0, 2.75), (-0.42, 3.15), (0.0, 3.55), (0.42, 3.15), (1.0, 2.75)):
        pts = add_bezier(
            Vector((sx * 0.85, 0.90, 1.48)),
            Vector((sx * 1.38, 1.65, 2.40)),
            Vector((sx * 1.62, 2.70, 2.05 + h_sp * 0.34)),
            Vector((sx * 1.40, 3.55, 1.35 + h_sp * 0.28)),
            8,
        )
        add_tube(bm, pts, [0.34, 0.30, 0.26, 0.22, 0.18, 0.14, 0.09, 0.04], 6, "METAL_TRIM")
    add_ring_torus(bm, Vector((0, 1.98, 1.92)), 1.85, 0.14, 22, 6, "GLOW_ALT", rot=(1.18, 0, 0), arc=math.pi * 1.25)
    add_ring_torus(bm, Vector((0, 2.18, 1.85)), 2.25, 0.09, 22, 6, "METAL_TRIM", rot=(1.18, 0, 0), arc=math.pi * 1.15)
    # Clean symmetrical downward-sweeping cheek barbels (hugging sides of skull, never stray spikes)
    for sx in (-1.0, 1.0):
        wpts = add_bezier(
            Vector((sx * 1.12, 0.20, 0.25)),
            Vector((sx * 1.72, 0.65, -0.35)),
            Vector((sx * 1.65, 1.45, -1.15)),
            Vector((sx * 1.15, 2.15, -1.35)),
            8,
        )
        add_tube(bm, wpts, [0.22, 0.19, 0.16, 0.14, 0.11, 0.09, 0.06, 0.03], 6, "METAL_TRIM")


def build_boss_serpente_cabeca_presente(bm: bmesh.types.BMesh) -> None:
    """Head of the Present (~2.6k tris): cynical venomous cobra-hooded skull with broad ribbed
    membrane fan, wicked curled viper horns, toxic emerald nasal crest."""
    _build_serpent_head_base(bm, "ORGANIC_B", "GLOW_MAIN", "GLOW_MAIN", jaw_open=0.40)
    # Sweeping wide connected cobra-hood membrane fan + curved structural hood ribs
    for sx in (-1.0, 1.0):
        hood_pts = []
        for r_idx in range(6):
            f = r_idx / 5.0
            base = Vector((sx * 1.05, 0.55 + f * 1.35, 0.62 - f * 0.28))
            fwd = Vector((sx * (1.02 - f * 0.25), 0.28 + f * 0.35, 0.52 - f * 0.42))
            add_curved_blade(bm, base, fwd, Vector((0, 0, 1)), 2.38 - f * 0.28, 0.56, 0.15, 0.34, 5, "ORGANIC_B" if r_idx % 2 == 0 else "GLOW_MAIN")
            hood_pts.append(base + fwd.normalized() * (2.15 - f * 0.25))
        add_tube(bm, hood_pts, 0.14, 6, "METAL_DARK")
        # Wicked curled forward-swept venomous horns
        hpts = add_bezier(
            Vector((sx * 0.85, 0.30, 1.48)),
            Vector((sx * 1.48, -0.35, 2.28)),
            Vector((sx * 1.28, -1.52, 2.55)),
            Vector((sx * 0.82, -2.38, 2.15)),
            9,
        )
        add_tube(bm, hpts, [0.30, 0.26, 0.23, 0.20, 0.17, 0.14, 0.11, 0.07, 0.03], 6, "METAL_DARK")
    # Snarling nasal horn ridge + acid crown spikes
    add_crystal_spike(bm, Vector((0, -2.55, 0.56)), Vector((0, -0.62, 0.78)), 1.28, 0.24, 6, "GLOW_MAIN")
    add_crystal_spike(bm, Vector((0, 0.85, 1.65)), Vector((0, 0.45, 1.0)), 1.45, 0.28, 6, "GLOW_MAIN")


def build_boss_serpente_cabeca_futuro(bm: bmesh.types.BMesh) -> None:
    """Head of the Future (~2.5k tris): calm razor-sharp celestial obsidian skull with twin
    sweeping temple fins, layered crystalline diadem, symmetrical cosmic crescent halo."""
    _build_serpent_head_base(bm, "ACCENT_A", "CRYSTAL", "ORGANIC_A", jaw_open=0.16)
    for sx in (-1.0, 1.0):
        add_curved_blade(bm, Vector((sx * 0.96, -0.18, 0.96)), Vector((sx * 0.44, 1.0, 0.36)), Vector((0, 0, 1)), 3.65, 0.44, 0.14, 0.36, 7, "METAL_DARK")
        add_curved_blade(bm, Vector((sx * 0.66, 0.42, 1.42)), Vector((sx * 0.24, 1.0, 0.58)), Vector((0, 0, 1)), 3.05, 0.36, 0.12, 0.26, 6, "CRYSTAL")
        add_curved_blade(bm, Vector((sx * 1.12, 0.65, 0.28)), Vector((sx * 0.52, 1.0, -0.18)), Vector((0, 0, 1)), 2.55, 0.32, 0.11, -0.18, 6, "ACCENT_A")
    # Symmetrical razor crescent double-halo framing the crown + floating crystal spire
    add_ring_torus(bm, Vector((0, 1.38, 1.72)), 2.28, 0.15, 24, 6, "CRYSTAL", rot=(1.32, 0, 0))
    add_ring_torus(bm, Vector((0, 1.65, 1.68)), 2.68, 0.09, 24, 6, "ORGANIC_A", rot=(1.32, 0, 0), arc=math.pi * 1.4)
    add_crystal_spike(bm, Vector((0, 0.28, 1.62)), Vector((0, 0.22, 1.0)), 2.05, 0.38, 6, "ORGANIC_A")


def build_covil_penhasco_pilar(bm: bmesh.types.BMesh) -> None:
    """26m monumental stratified basalt cliff pillar (~2.6k tris): broad flaring jagged crags,
    interlocking hexagonal columnar basalt flutes climbing all 360°, jagged crowning summit spires,
    carved ANU bronze/rune collars & bioluminescent violet-emerald crystal clusters."""
    H = 26.0
    pts = [Vector((math.sin(i / 18 * math.pi) * 0.72, math.cos(i / 18 * math.pi) * 0.48, i / 18 * H)) for i in range(19)]
    rads = [6.6, 6.1, 5.6, 5.2, 5.0, 4.7, 4.5, 4.6, 4.3, 4.1, 3.9, 4.2, 3.9, 3.6, 3.4, 3.6, 3.2, 2.7, 2.0]
    add_tube(bm, pts, rads, 14, "DARK_STONE", flute_amp=0.14, flute_freq=7, twist=0.85)
    # 12 interlocking hexagonal columnar basalt ribs flaring around base & climbing unevenly
    for i in range(12):
        ang = 2.0 * math.pi * i / 12.0 + 0.14
        ca, sa = math.cos(ang), math.sin(ang)
        bh = 8.5 + (i % 4) * 4.4
        add_crystal_spike(bm, Vector((ca * 4.85, sa * 4.85, 0.0)), Vector((-ca * 0.13, -sa * 0.13, 1.0)), bh, 1.55 + (i % 2) * 0.38, 6, "DARK_STONE")
    # Jagged dramatic crowning crag peaks so summit reads sculptural, never flat/rounded
    for i in range(5):
        ang = 2.0 * math.pi * i / 5.0
        add_crystal_spike(bm, Vector((math.cos(ang) * 1.4, math.sin(ang) * 1.4, 21.8)),
                          Vector((math.cos(ang) * 0.24, math.sin(ang) * 0.24, 1.0)), 4.6 + (i % 2) * 1.8, 1.15, 6, "DARK_STONE")
    # Eroded ANU bronze/rune carved collar bands with bracket bosses
    for z_b, r_b in ((7.8, 4.85), (15.6, 4.25), (20.8, 3.65)):
        add_ring_torus(bm, Vector((0, 0, z_b)), r_b, 0.42, 16, 6, "RUNE_BAND")
    # Glowing violet-emerald crystal outcrops piercing fissures
    for ang, z, cl in ((0.4, 4.8, 2.9), (1.8, 10.6, 3.2), (3.1, 14.2, 2.7), (4.3, 6.8, 3.1), (5.4, 18.8, 2.8), (2.6, 22.0, 2.5)):
        add_crystal_spike(bm, Vector((math.cos(ang) * 3.7, math.sin(ang) * 3.7, z)),
                          Vector((math.cos(ang) * 0.85, math.sin(ang) * 0.85, 0.42)), cl, 0.56, 6, "CRYSTAL")
        add_crystal_spike(bm, Vector((math.cos(ang + 0.14) * 3.8, math.sin(ang + 0.14) * 3.8, z - 0.5)),
                          Vector((math.cos(ang + 0.2) * 0.9, math.sin(ang + 0.2) * 0.9, 0.28)), cl * 0.65, 0.34, 6, "GLOW_MAIN")


def build_covil_altar_tres_niveis(bm: bmesh.types.BMesh) -> None:
    """12m grand 3-tier Judgment Altar: stepped octagonal terraces, 4-way staircases,
    4 curved bronze braziers, upper serpent-crescent tribunal stele with diamond seal."""
    # Tier 1: wide octagonal terrace + 4-way approach steps
    add_prism_column(bm, Vector((0, 0, 0.0)), 6.0, 5.7, 0.95, 8, "DARK_STONE")
    add_ring_torus(bm, Vector((0, 0, 0.92)), 5.65, 0.16, 8, 6, "METAL_TRIM")
    for a_deg in (0, 90, 180, 270):
        a = math.radians(a_deg)
        for st in range(3):
            dist = 5.45 + (2 - st) * 0.52
            add_bevel_box(bm, Vector((math.cos(a) * dist, math.sin(a) * dist, 0.18 + st * 0.28)), (1.9 if a_deg % 180 == 90 else 0.72, 0.72 if a_deg % 180 == 90 else 1.9, 0.34), "SLIME_BODY", bevel=0.05)

    # Tier 2: carved sanctuary ring + 4 corner bronze braziers
    add_prism_column(bm, Vector((0, 0, 0.95)), 4.25, 3.95, 1.15, 8, "SLIME_BODY")
    add_ring_torus(bm, Vector((0, 0, 2.08)), 3.92, 0.15, 8, 6, "RUNE_BAND")
    for i in range(4):
        ang = math.pi * 0.25 + i * math.pi * 0.5
        bx, by = math.cos(ang) * 4.45, math.sin(ang) * 4.45
        add_prism_column(bm, Vector((bx, by, 0.95)), 0.42, 0.28, 1.55, 6, "METAL_DARK")
        add_prism_column(bm, Vector((bx, by, 2.45)), 0.32, 0.58, 0.42, 8, "METAL_TRIM")
        add_crystal_spike(bm, Vector((bx, by, 2.82)), Vector((0, 0, 1)), 0.85, 0.28, 6, "GLOW_ALT" if i % 2 == 0 else "GLOW_MAIN")

    # Tier 3: upper circular tribunal plinth + serpent-crescent stele framing diamond seal
    add_prism_column(bm, Vector((0, 0, 2.10)), 2.55, 2.25, 1.25, 12, "DARK_STONE")
    add_ring_torus(bm, Vector((0, 0, 3.35)), 2.22, 0.14, 16, 6, "METAL_TRIM")
    # Framing crescent arches sweeping up to hold the judgment diamond seal
    for sx in (-1.0, 1.0):
        pts = add_bezier(
            Vector((sx * 1.45, 0.0, 3.35)),
            Vector((sx * 2.15, 0.0, 4.45)),
            Vector((sx * 1.85, 0.0, 5.75)),
            Vector((sx * 0.65, 0.0, 6.25)),
            8,
        )
        add_tube(bm, pts, [0.34, 0.30, 0.28, 0.24, 0.22, 0.18, 0.14, 0.10], 6, "METAL_TRIM")
    add_crystal_spike(bm, Vector((0, 0, 4.15)), Vector((0, 0, 1)), 1.65, 0.58, 4, "CRYSTAL")
    add_crystal_spike(bm, Vector((0, 0, 4.35)), Vector((0, 0, -1)), 1.05, 0.52, 4, "CRYSTAL")


def build_covil_ossos_antigos(bm: bmesh.types.BMesh) -> None:
    """9m ancient leviathan serpent bones: basalt silt bed, central articulated vertebrae spine,
    6 pairs of huge weathered ivory ribs curving upward, half-buried cracked skull jaw."""
    # Gravel/basalt mound base
    add_sphere_organic(bm, Vector((0, 0, 0.08)), (2.4, 4.4, 0.42), 6, 12, "DARK_STONE")
    # Articulated central spine curving gently along Y
    for i in range(9):
        t = i / 8.0
        y = (t - 0.5) * 7.6
        x = math.sin(t * math.pi * 1.4) * 0.55
        z = 0.55 + math.sin(t * math.pi) * 0.38
        add_bevel_box(bm, Vector((x, y, z)), (0.68, 0.52, 0.58), "BONE_IVORY", rot=(0, 0, math.cos(t * math.pi * 1.4) * 0.25), bevel=0.10)
        add_crystal_spike(bm, Vector((x, y, z + 0.25)), Vector((0, 0.22, 1.0)), 0.72, 0.16, 4, "BONE_IVORY")
    # 6 pairs of arching ivory ribs erupting majestically from the silt
    for i in range(6):
        t = (i + 0.5) / 6.0
        y = (t - 0.5) * 5.8 + 0.45
        cx = math.sin(t * math.pi * 1.4) * 0.45
        span = 1.65 + 0.75 * math.sin(t * math.pi)
        rh = 2.45 + 0.85 * math.sin(t * math.pi)
        for sx in (-1.0, 1.0):
            pts = add_bezier(
                Vector((cx + sx * 0.25, y, 0.42)),
                Vector((cx + sx * span, y + 0.25, 0.75)),
                Vector((cx + sx * (span * 0.96), y + 0.55, rh * 0.88)),
                Vector((cx + sx * (span * 0.32), y + 0.35, rh)),
                8,
            )
            add_tube(bm, pts, [0.28, 0.26, 0.24, 0.21, 0.19, 0.16, 0.12, 0.07], 6, "BONE_IVORY")
    # Half-buried cracked leviathan skull crowning the front (-Y)
    add_sphere_organic(bm, Vector((-0.35, -3.5, 0.95)), (1.15, 1.55, 0.92), 8, 10, "BONE_IVORY")
    for sx in (-1.0, 1.0):
        add_crystal_spike(bm, Vector((-0.35 + sx * 0.62, -4.4, 0.72)), Vector((sx * 0.15, -0.45, -0.88)), 0.88, 0.14, 5, "BONE_IVORY")
    # Faint mossy acid crystal cluster growing beside ribs
    add_crystal_spike(bm, Vector((1.65, 1.2, 0.18)), Vector((0.35, -0.1, 1.0)), 1.45, 0.32, 6, "CRYSTAL")


def build_boss_slime_cosmico(bm: bmesh.types.BMesh) -> None:
    """6.4m Boss 3 Cosmic Slime Sovereign (~2.8k tris): wide menacing undulating nebula dome,
    deep flared skirt lobes, 18 erupting cyan-violet crystal spikes, arcing plasma tendrils."""
    def _slime_deform(dx, dy, dz):
        ang = math.atan2(dy, dx)
        if dz < -0.10:
            flare = 1.0 + (abs(dz) - 0.10) * 1.15
            lobe = 1.0 + 0.28 * math.sin(ang * 7.0)
            return flare * lobe
        return 1.0 + 0.08 * math.sin(ang * 5.0 + dz * 3.0) + 0.06 * math.cos(dz * 6.0)

    add_sphere_organic(bm, Vector((0, 0, 2.15)), (2.75, 2.55, 2.35), 16, 22, "SLIME_BODY", _slime_deform)
    # 18 sharp faceted cyan-violet internal/erupting crystal spikes piercing crown & flanks
    rng = random.Random(77)
    for k in range(18):
        ang = 2.0 * math.pi * k / 18.0 + rng.uniform(-0.10, 0.10)
        el = 0.22 + (k % 3) * 0.36
        d = Vector((math.cos(ang) * math.cos(el), math.sin(ang) * math.cos(el), math.sin(el))).normalized()
        base = Vector((d.x * 1.75, d.y * 1.65, 2.55 + d.z * 1.05))
        zn = "CRYSTAL" if k % 2 == 0 else "ACCENT_A"
        add_crystal_spike(bm, base, d + Vector((0, 0, 0.42)), rng.uniform(1.55, 2.75), rng.uniform(0.32, 0.56), 6, zn)
    # Twin glowing cosmic slit eyes on front (-Y) framed by heavy brow ridges
    for sx in (-1.0, 1.0):
        add_sphere_organic(bm, Vector((sx * 0.92, -2.25, 2.38)), (0.38, 0.26, 0.24), 7, 10, "GLOW_MAIN")
        add_curved_blade(bm, Vector((sx * 0.65, -2.18, 2.78)), Vector((sx * 0.85, -0.15, 0.25)), Vector((0, 0, 1)), 0.85, 0.18, 0.08, 0.12, 4, "ACCENT_A")
    # 3 connected sweeping plasma-glob tendrils arcing outward (0 loose verts!)
    for k, (sx, sy, tz) in enumerate(((-1.0, -0.35, 3.85), (1.0, 0.18, 4.30), (0.15, 0.95, 4.85))):
        t_pts = add_bezier(
            Vector((sx * 2.05, sy * 1.75, 1.95)),
            Vector((sx * 3.35, sy * 2.45, 2.95)),
            Vector((sx * 3.45, sy * 1.85, tz)),
            Vector((sx * 2.65, sy * 1.45, tz + 0.35)),
            7,
        )
        add_tube(bm, t_pts, [0.46, 0.36, 0.28, 0.22, 0.19, 0.16, 0.14], 6, "PRIMARY")
        add_sphere_organic(bm, t_pts[-1], (0.54, 0.50, 0.54), 8, 10, "GLOW_ALT" if k % 2 else "GLOW_MAIN")


def build_abismo_bolha_pressao(bm: bmesh.types.BMesh) -> None:
    """3.8m abyssal pressure bubble relic (~2.2k tris): sleek oblate cyan-teal shell cradled inside
    a 4-legged bronze pressure cage with riveted collar, internal swirl helix & rim micro-bubbles."""
    add_prism_column(bm, Vector((0, 0, 0.0)), 1.48, 1.12, 0.42, 12, "METAL_DARK")
    add_ring_torus(bm, Vector((0, 0, 0.46)), 1.16, 0.14, 18, 8, "METAL_TRIM")
    def _bub(dx, dy, dz):
        return 1.0 + 0.045 * math.sin(dz * 9.0) + 0.03 * math.cos(math.atan2(dy, dx) * 4.0)
    add_sphere_organic(bm, Vector((0, 0, 2.02)), (1.36, 1.36, 1.42), 16, 22, "SECONDARY", _bub)
    # 4 curved flared bronze buttress cradle legs + riveted pressure bosses
    for i in range(4):
        ang = 2.0 * math.pi * i / 4.0 + math.pi * 0.25
        ca, sa = math.cos(ang), math.sin(ang)
        lpts = add_bezier(
            Vector((ca * 1.62, sa * 1.62, 0.0)),
            Vector((ca * 1.56, sa * 1.56, 0.85)),
            Vector((ca * 1.48, sa * 1.48, 1.55)),
            Vector((ca * 1.42, sa * 1.42, 2.08)),
            7,
        )
        add_tube(bm, lpts, [0.22, 0.18, 0.16, 0.14, 0.12, 0.11, 0.10], 6, "METAL_TRIM")
        # Rim micro-bubble blisters hugging the shell
        add_sphere_organic(bm, Vector((math.cos(ang + 0.55) * 1.24, math.sin(ang + 0.55) * 1.24, 1.35 + (i % 2) * 1.15)),
                           (0.24, 0.24, 0.22), 6, 8, "CRYSTAL")
    # 3 sweeping meridian cage ribbons + dual tilted iridescent pressure collars + valve crystal
    for i in range(3):
        ang = 2.0 * math.pi * i / 3.0
        pts = [Vector((math.cos(ang) * 1.48 * math.cos(-0.36 * math.pi + s / 12.0 * 0.72 * math.pi),
                       math.sin(ang) * 1.48 * math.cos(-0.36 * math.pi + s / 12.0 * 0.72 * math.pi),
                       2.02 + math.sin(-0.36 * math.pi + s / 12.0 * 0.72 * math.pi) * 1.50)) for s in range(13)]
        add_tube(bm, pts, 0.09, 6, "METAL_TRIM")
    add_ring_torus(bm, Vector((0, 0, 2.02)), 1.52, 0.11, 24, 6, "GLOW_MAIN", rot=(0.18, -0.14, 0.0))
    add_ring_torus(bm, Vector((0, 0, 2.02)), 1.56, 0.07, 24, 6, "METAL_TRIM", rot=(-0.22, 0.16, 0.0))
    add_crystal_spike(bm, Vector((0, 0, 3.30)), Vector((0, 0, 1)), 0.64, 0.24, 6, "CRYSTAL")


def build_labirinto_modulo_rocha_4x4(bm: bmesh.types.BMesh) -> None:
    """Sculpted 4x4x4m abyssal cliff monolith (~2.2k tris, ZERO boxy cube silhouette!):
    interlocking staggered hexagonal basalt columns, deeply recessed bioluminescent algae chasm
    groove, jagged stepped rock overhangs, ANU bronze medallion glyphs & glowing crystal clusters."""
    # Recessed dark inner core leaving a dramatic sculpted canyon belt mid-height
    add_prism_column(bm, Vector((0, 0, 0.0)), 1.92, 1.72, 1.45, 8, "DARK_STONE")
    add_prism_column(bm, Vector((0, 0, 1.35)), 1.48, 1.48, 0.95, 8, "ORGANIC_A")
    add_prism_column(bm, Vector((0, 0, 2.22)), 1.78, 1.96, 1.42, 8, "DARK_STONE")
    add_prism_column(bm, Vector((0, 0, 3.55)), 1.85, 1.42, 0.45, 8, "MOSS_FLOOR")
    # 12 staggered hexagonal columnar basalt pilasters breaking every straight face!
    rng = random.Random(19)
    for i in range(12):
        ang = 2.0 * math.pi * i / 12.0 + rng.uniform(-0.08, 0.08)
        ca, sa = math.cos(ang), math.sin(ang)
        r_off = 1.48 + (i % 2) * 0.22
        h_col = rng.uniform(2.65, 3.92)
        z0 = 0.0 if i % 3 != 1 else 0.55
        add_prism_column(bm, Vector((ca * r_off, sa * r_off, z0)),
                         rng.uniform(0.56, 0.72), rng.uniform(0.46, 0.62), min(3.96 - z0, h_col),
                         6, "DARK_STONE" if i % 3 else "ORGANIC_A")
    # Glowing bioluminescent teal chasm vein collar inside recessed mid-band
    add_ring_torus(bm, Vector((0, 0, 1.82)), 1.56, 0.14, 18, 6, "GLOW_MAIN")
    # Overhanging diagonal basalt rock ledges & faceted coral/crystal clusters
    for i in range(6):
        ang = 2.0 * math.pi * i / 6.0 + 0.3
        ca, sa = math.cos(ang), math.sin(ang)
        add_bevel_box(bm, Vector((ca * 1.48, sa * 1.48, 2.85 + (i % 2) * 0.35)),
                      (1.15, 0.92, 0.58), "DARK_STONE", rot=(0.08, -0.06, ang), bevel=0.14)
        add_crystal_spike(bm, Vector((ca * 1.72, sa * 1.72, 1.65 + (i % 2) * 0.65)),
                          Vector((ca * 0.68, sa * 0.68, 0.72)), 0.85, 0.22, 6, "CRYSTAL" if i % 2 else "GLOW_MAIN")
    # Carved ancient ANU bronze rune medallion plaques on front (-Y) and back (+Y)
    for sy in (-1.0, 1.0):
        add_bevel_box(bm, Vector((0, sy * 1.92, 1.85)), (2.05, 0.26, 0.68), "RUNE_BAND", bevel=0.06)
        add_ring_torus(bm, Vector((0, sy * 2.02, 1.85)), 0.34, 0.08, 12, 6, "METAL_TRIM", rot=(math.pi * 0.5, 0, 0))


def build_portao_encaixe_chave(bm: bmesh.types.BMesh) -> None:
    """3.6m ornate Light-Gate Key Socket pedestal (~2.1k tris): stepped octagonal plinth with
    4 diagonal buttress fins, fluted marble shaft, recessed rune channels, crescent cradle claws,
    faceted bronze keyhole bezel & corner filigree crystal nodes."""
    add_prism_column(bm, Vector((0, 0, 0.0)), 1.32, 1.08, 0.38, 12, "DARK_STONE")
    add_prism_column(bm, Vector((0, 0, 0.36)), 1.02, 0.80, 0.44, 12, "SECONDARY")
    add_ring_torus(bm, Vector((0, 0, 0.78)), 0.86, 0.11, 18, 8, "METAL_TRIM")
    # 4 sculpted diagonal stone-and-bronze buttress fins anchoring base plinth
    for i in range(4):
        ang = math.pi * 0.25 + i * math.pi * 0.5
        ca, sa = math.cos(ang), math.sin(ang)
        fpts = add_bezier(Vector((ca * 1.18, sa * 1.18, 0.0)), Vector((ca * 1.05, sa * 1.05, 0.65)),
                          Vector((ca * 0.72, sa * 0.72, 1.25)), Vector((ca * 0.52, sa * 0.52, 1.65)), 6)
        add_tube(bm, fpts, [0.24, 0.20, 0.18, 0.16, 0.13, 0.09], 6, "METAL_TRIM" if i % 2 == 0 else "SECONDARY")
        add_crystal_spike(bm, Vector((ca * 1.02, sa * 1.02, 0.38)), Vector((ca * 0.25, sa * 0.25, 1.0)), 0.56, 0.15, 6, "CRYSTAL")
    # Fluted tapered marble shaft with recessed glowing vertical rune channels & mid rune ring
    add_prism_column(bm, Vector((0, 0, 0.78)), 0.64, 0.46, 1.42, 12, "PRIMARY", flute_amp=0.11, flute_freq=8)
    add_ring_torus(bm, Vector((0, 0, 1.48)), 0.60, 0.08, 16, 6, "RUNE_BAND")
    for ang in (0.0, math.pi * 0.5, math.pi, 1.5 * math.pi):
        add_bevel_box(bm, Vector((math.cos(ang) * 0.52, math.sin(ang) * 0.52, 1.48)), (0.14, 0.14, 1.12), "GLOW_MAIN", bevel=0.03)
    # Flared bronze collar & 4 curved cradle claws holding upper keyhole bezel
    add_prism_column(bm, Vector((0, 0, 2.15)), 0.52, 0.78, 0.30, 12, "METAL_TRIM")
    for i in range(4):
        ang = math.pi * 0.25 + i * math.pi * 0.5
        ca, sa = math.cos(ang), math.sin(ang)
        pts = add_bezier(
            Vector((ca * 0.60, sa * 0.60, 2.38)),
            Vector((ca * 0.98, sa * 0.98, 2.75)),
            Vector((ca * 0.88, sa * 0.88, 3.24)),
            Vector((ca * 0.44, sa * 0.44, 3.55)),
            8,
        )
        add_tube(bm, pts, [0.17, 0.15, 0.13, 0.12, 0.10, 0.08, 0.06, 0.04], 7, "METAL_TRIM")
    # Central faceted bronze keyhole ring bezel + glowing cyan-gold diamond core
    add_ring_torus(bm, Vector((0, 0, 2.96)), 0.58, 0.13, 20, 8, "METAL_TRIM", rot=(math.pi * 0.5, 0, 0))
    add_ring_torus(bm, Vector((0, 0, 2.96)), 0.38, 0.08, 16, 6, "GLOW_ALT", rot=(math.pi * 0.5, 0, 0))
    add_crystal_spike(bm, Vector((0, 0, 2.66)), Vector((0, 0, 1)), 0.64, 0.23, 6, "GLOW_MAIN")


BUILDERS: Dict[str, Callable[[bmesh.types.BMesh], None]] = {
    "env_terreno_vaelmora":          build_env_terreno_vaelmora,
    "env_ponte_principal":           build_env_ponte_principal,
    "trilha_raizes_elevada":         build_trilha_raizes_elevada,
    "templo_salao_octogonal":        build_templo_salao_octogonal,
    "templo_teto_marmore":           build_templo_teto_marmore,
    "templo_ponte_intacta":          build_templo_ponte_intacta,
    "templo_ponte_quebrada":         build_templo_ponte_quebrada,
    "templo_corrente_pesada":        build_templo_corrente_pesada,
    "templo_redoma_energetica":      build_templo_redoma_energetica,
    "ponte_colossal_raizes":         build_ponte_colossal_raizes,
    "bolsa_acido_raizes":            build_bolsa_acido_raizes,
    "veios_cristal_solo":            build_veios_cristal_solo,
    "boss_serpente_corpo":           build_boss_serpente_corpo,
    "boss_serpente_cabeca_passado":  build_boss_serpente_cabeca_passado,
    "boss_serpente_cabeca_presente": build_boss_serpente_cabeca_presente,
    "boss_serpente_cabeca_futuro":   build_boss_serpente_cabeca_futuro,
    "covil_penhasco_pilar":          build_covil_penhasco_pilar,
    "covil_altar_tres_niveis":       build_covil_altar_tres_niveis,
    "covil_ossos_antigos":           build_covil_ossos_antigos,
    "boss_slime_cosmico":            build_boss_slime_cosmico,
    "abismo_bolha_pressao":          build_abismo_bolha_pressao,
    "labirinto_modulo_rocha_4x4":    build_labirinto_modulo_rocha_4x4,
    "portao_encaixe_chave":          build_portao_encaixe_chave,
}


# ---------------------------------------------------------------------------
# Material, Export, Audit & GUID Helpers
# ---------------------------------------------------------------------------

def create_model_material(tex_paths: Dict[str, pathlib.Path], em_strength: float) -> bpy.types.Material:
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
    bsdf.inputs["Emission Strength"].default_value = em_strength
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


def deterministic_unique_guid(rel_path: str, used: set[str]) -> str:
    salt = 0
    while True:
        seed = f"PlanetExplorer::VaelMoraMissing24::{rel_path}" + ("" if salt == 0 else f"::{salt}")
        cand = hashlib.sha256(seed.encode("utf-8")).hexdigest()[:32]
        if cand not in used:
            used.add(cand)
            return cand
        salt += 1


def normalize_and_build_object(
    slot_id: str,
    scale_mode: str,
    target_size: float,
    mat: bpy.types.Material,
) -> Tuple[bpy.types.Object, int, Tuple[float, float, float]]:
    bm = bmesh.new()
    BUILDERS[slot_id](bm)

    # Purge loose vertices & degenerate faces
    loose_v = [v for v in bm.verts if not v.link_faces]
    if loose_v:
        bmesh.ops.delete(bm, geom=loose_v, context='VERTS')
    degen_f = [f for f in bm.faces if f.calc_area() < 1e-8]
    if degen_f:
        bmesh.ops.delete(bm, geom=degen_f, context='FACES')
    # Ensure zero n-gons (triangulate any face >4 verts)
    ngons = [f for f in bm.faces if len(f.verts) > 4]
    if ngons:
        bmesh.ops.triangulate(bm, faces=ngons)
    bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))

    xs = [v.co.x for v in bm.verts]
    ys = [v.co.y for v in bm.verts]
    zs = [v.co.z for v in bm.verts]
    sx = max(xs) - min(xs)
    sy = max(ys) - min(ys)
    sz = max(zs) - min(zs)
    cx = (min(xs) + max(xs)) * 0.5
    cy = (min(ys) + max(ys)) * 0.5
    min_z = min(zs)

    if scale_mode == "h":
        sc = target_size / max(sz, 1e-4)
    elif scale_mode == "y_len":
        sc = target_size / max(sy, 1e-4)
    elif scale_mode == "max_xy":
        sc = target_size / max(sx, sy, 1e-4)
    else:
        sc = 1.0

    for v in bm.verts:
        v.co.x = (v.co.x - cx) * sc
        v.co.y = (v.co.y - cy) * sc
        v.co.z = (v.co.z - min_z) * sc

    me = bpy.data.meshes.new(slot_id)
    bm.to_mesh(me)
    bm.free()
    me.materials.append(mat)
    me.calc_loop_triangles()
    tri_count = len(me.loop_triangles)

    obj = bpy.data.objects.new(slot_id, me)
    bpy.context.collection.objects.link(obj)
    obj.scale = (1.0, 1.0, 1.0)
    obj.rotation_euler = (0.0, 0.0, 0.0)
    obj.location = (0.0, 0.0, 0.0)

    xs2 = [v.co.x for v in me.vertices]
    ys2 = [v.co.y for v in me.vertices]
    zs2 = [v.co.z for v in me.vertices]
    return obj, tri_count, (max(xs2) - min(xs2), max(ys2) - min(ys2), max(zs2) - min(zs2))


def export_fbx(obj: bpy.types.Object, out_path: pathlib.Path) -> None:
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


def reimport_and_audit(fbx_path: pathlib.Path, slot_id: str) -> Tuple[bpy.types.Object, Dict]:
    hdr = fbx_path.read_bytes()[:27]
    fbx_ver = struct.unpack("<I", hdr[23:27])[0]
    assert fbx_ver == 7400, f"{slot_id}: expected Binary FBX v7400, got {fbx_ver}"

    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=str(fbx_path))
    meshes = [o for o in bpy.data.objects if o.type == 'MESH']
    armatures = [o for o in bpy.data.objects if o.type == 'ARMATURE']
    assert len(meshes) == 1, f"{slot_id}: expected 1 mesh, got {len(meshes)}"
    assert len(armatures) == 0, f"{slot_id}: expected 0 armatures, got {len(armatures)}"
    obj = meshes[0]
    me = obj.data
    me.calc_loop_triangles()
    tris = len(me.loop_triangles)
    ngons = sum(1 for p in me.polygons if len(p.vertices) > 4)
    used_verts = {vi for p in me.polygons for vi in p.vertices}
    loose_verts = len(me.vertices) - len(used_verts)
    mats = [m.name for m in me.materials if m]
    imgs = [(im.name, tuple(im.size), im.packed_file is not None) for im in bpy.data.images if im.type == 'IMAGE']

    mw = obj.matrix_world
    pts = [mw @ Vector(corner) for corner in obj.bound_box]
    min_x, max_x = min(p.x for p in pts), max(p.x for p in pts)
    min_y, max_y = min(p.y for p in pts), max(p.y for p in pts)
    min_z, max_z = min(p.z for p in pts), max(p.z for p in pts)

    audit = {
        "fbx_ver": fbx_ver,
        "name": obj.name,
        "tris": tris,
        "ngons": ngons,
        "loose_verts": loose_verts,
        "mats": mats,
        "imgs": imgs,
        "uv_layers": len(me.uv_layers),
        "scale": tuple(round(c, 4) for c in obj.scale),
        "world_z": (round(min_z, 4), round(max_z, 4)),
        "dims": (max_x - min_x, max_y - min_y, max_z - min_z),
        "center_xy": ((min_x + max_x) * 0.5, (min_y + max_y) * 0.5),
    }
    assert loose_verts == 0, f"{slot_id}: found {loose_verts} loose verts"
    assert ngons == 0, f"{slot_id}: found {ngons} n-gons"
    assert len(mats) == 1 and mats[0] == "model", f"{slot_id}: bad mats {mats}"
    assert len(imgs) == 5 and all(sz == (ATLAS_RES, ATLAS_RES) and pk for _, sz, pk in imgs), f"{slot_id}: bad imgs {imgs}"
    assert abs(min_z) < 0.05, f"{slot_id}: bad z_min {min_z}"
    return obj, audit


# ---------------------------------------------------------------------------
# Cycles AgX Dark-Studio QA Renderer & 6x4 Contact Sheet
# ---------------------------------------------------------------------------

def render_studio_tile(
    obj: bpy.types.Object,
    audit: Dict,
    out_png: pathlib.Path,
    res: int = 340,
    samples: int = 14,
    elev_factor: float = 0.34,
) -> pathlib.Path:
    sc = bpy.context.scene
    sc.render.engine = 'CYCLES'
    sc.cycles.device = 'CPU'
    sc.cycles.samples = samples
    sc.cycles.use_denoising = False
    sc.cycles.max_bounces = 2
    sc.cycles.diffuse_bounces = 1
    sc.cycles.glossy_bounces = 1
    sc.cycles.sample_clamp_indirect = 2.0
    sc.render.resolution_x = res
    sc.render.resolution_y = res
    sc.render.resolution_percentage = 100
    sc.render.image_settings.file_format = 'PNG'
    sc.render.film_transparent = False
    vt_items = [i.identifier for i in sc.view_settings.bl_rna.properties['view_transform'].enum_items]
    sc.view_settings.view_transform = 'AgX' if 'AgX' in vt_items else 'Filmic'
    sc.view_settings.exposure = 0.08

    world = bpy.data.worlds.new("QAWorld")
    sc.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs["Color"].default_value = (0.012, 0.018, 0.026, 1.0)
        bg.inputs["Strength"].default_value = 0.55

    dims = audit["dims"]
    cx, cy = audit["center_xy"]
    h = dims[2]
    max_span = max(dims[0], dims[1], dims[2], 1.0)

    bpy.ops.mesh.primitive_cylinder_add(vertices=36, radius=max_span * 0.72, depth=max_span * 0.015, location=(cx, cy, -max_span * 0.008))
    floor = bpy.context.active_object
    fmat = bpy.data.materials.new("QAFloor")
    fmat.use_nodes = True
    fbsdf = fmat.node_tree.nodes["Principled BSDF"]
    fbsdf.inputs["Base Color"].default_value = (0.016, 0.020, 0.028, 1.0)
    fbsdf.inputs["Roughness"].default_value = 0.80
    floor.data.materials.append(fmat)

    target = Vector((cx, cy, h * 0.44))
    dist = max_span * 2.02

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
    _area("Key",  ( 2.3 * s, -2.5 * s, 2.3 * s), 300.0 * s * s, 2.0 * s, (1.00, 0.96, 0.90))
    _area("Fill", (-2.6 * s, -1.6 * s, 1.6 * s), 145.0 * s * s, 2.5 * s, (0.68, 0.86, 1.00))
    _area("Rim",  (-1.6 * s,  2.8 * s, 2.2 * s), 340.0 * s * s, 1.8 * s, (0.66, 0.94, 0.88))

    cam_data = bpy.data.cameras.new("QACam")
    cam_data.lens = 50.0
    cam = bpy.data.objects.new("QACam", cam_data)
    sc.collection.objects.link(cam)
    sc.camera = cam

    cam.location = target + Vector((0.52 * dist, -0.82 * dist, elev_factor * dist))
    cam.rotation_euler = (target - cam.location).normalized().to_track_quat('-Z', 'Y').to_euler()
    sc.render.filepath = str(out_png)
    bpy.ops.render.render(write_still=True)
    return out_png


def render_acid_mat_preview(acid_paths: Dict[str, pathlib.Path], out_png: pathlib.Path, res: int = 340, samples: int = 14) -> pathlib.Path:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bm = bmesh.new()
    N = 28
    lay = _uv_layer(bm)
    grid = []
    for iy in range(N):
        row = []
        y = -3.8 + 7.6 * iy / (N - 1)
        for ix in range(N):
            x = -3.8 + 7.6 * ix / (N - 1)
            r = math.hypot(x, y)
            z = 0.25 + 0.14 * math.sin(x * 1.4 + y * 0.9) + 0.08 * math.cos(r * 2.1)
            row.append(bm.verts.new((x, y, z)))
        grid.append(row)
    for iy in range(N - 1):
        for ix in range(N - 1):
            f = bm.faces.new((grid[iy][ix], grid[iy][ix + 1], grid[iy + 1][ix + 1], grid[iy + 1][ix]))
            f.smooth = True
            for lp, (u, v) in zip(f.loops, ((ix / (N - 1), iy / (N - 1)), ((ix + 1) / (N - 1), iy / (N - 1)),
                                            ((ix + 1) / (N - 1), (iy + 1) / (N - 1)), (ix / (N - 1), (iy + 1) / (N - 1)))):
                lp[lay].uv = (u, v)
    me = bpy.data.meshes.new("env_rio_acido_preview")
    bm.to_mesh(me)
    bm.free()

    mat = bpy.data.materials.new("env_rio_acido")
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])

    def _ltex(p, cs):
        im = bpy.data.images.load(str(p), check_existing=False)
        im.colorspace_settings.name = cs
        nd = nt.nodes.new("ShaderNodeTexImage")
        nd.image = im
        return nd

    ta = _ltex(acid_paths["albedo"], "sRGB")
    tr = _ltex(acid_paths["roughness"], "Non-Color")
    tn = _ltex(acid_paths["normal"], "Non-Color")
    nm = nt.nodes.new("ShaderNodeNormalMap")
    nm.inputs["Strength"].default_value = 1.15
    nt.links.new(ta.outputs["Color"], bsdf.inputs["Base Color"])
    nt.links.new(ta.outputs["Color"], bsdf.inputs["Emission Color"])
    bsdf.inputs["Emission Strength"].default_value = 0.28
    bsdf.inputs["Specular IOR Level"].default_value = 0.35
    nt.links.new(tr.outputs["Color"], bsdf.inputs["Roughness"])
    nt.links.new(tn.outputs["Color"], nm.inputs["Color"])
    nt.links.new(nm.outputs["Normal"], bsdf.inputs["Normal"])
    me.materials.append(mat)

    obj = bpy.data.objects.new("env_rio_acido_preview", me)
    bpy.context.collection.objects.link(obj)
    audit = {"dims": (7.6, 7.6, 0.7), "center_xy": (0.0, 0.0)}
    return render_studio_tile(obj, audit, out_png, res=res, samples=samples, elev_factor=0.62)


def compose_contact_sheet_6x4(rows: List[Dict], out_path: pathlib.Path, tw: int = 340, th: int = 300) -> None:
    cols = 6
    grid_rows = max(1, math.ceil(len(rows) / cols))
    pad = 10
    lbl_h = 44
    hdr_h = 58
    w = cols * tw + (cols + 1) * pad
    h = hdr_h + grid_rows * (th + lbl_h + pad) + pad
    sheet = Image.new("RGB", (w, h), (10, 14, 20))
    draw = ImageDraw.Draw(sheet)
    total_mb = sum(r["bytes"] for r in rows) / (1024 * 1024)
    draw.text((16, 14),
              f"Vael-Mora Missing 24 Drop-In Assets - Binary FBX v7400 + env_rio_acido.mat | {total_mb:.2f} MB total | Cycles AgX 6x4 QA",
              fill=(228, 244, 238))
    draw.text((16, 34),
              "Pale ANU Marble | Aged Bronze | Jade/Teal Glass Roots | Abyssal Obsidian | Restrained Cyan-Emerald-Violet Acid-Glass",
              fill=(136, 198, 180))
    for idx, r in enumerate(rows):
        gx = idx % cols
        gy = idx // cols
        x0 = pad + gx * (tw + pad)
        y0 = hdr_h + gy * (th + lbl_h + pad)
        png = r.get("png")
        if png and png.exists():
            im = Image.open(png).convert("RGB").resize((tw, th), Image.Resampling.LANCZOS)
            sheet.paste(im, (x0, y0))
        draw.rectangle([x0, y0 + th, x0 + tw, y0 + th + lbl_h], fill=(15, 21, 29))
        line1 = f"{idx + 1:02d}. {r['id']}"
        if r["kind"] == "mat":
            line2 = f"MAT + 3x512 PNG | {r['bytes'] / 1024:.0f} KB | {r['guid'][:10]}"
        else:
            line2 = f"{r['tris']:,}t | {r['bytes'] / 1024:.0f}KB | {r['dims'][0]:.1f}x{r['dims'][1]:.1f}x{r['dims'][2]:.1f}m"
        draw.text((x0 + 8, y0 + th + 6), line1, fill=(224, 240, 236))
        draw.text((x0 + 8, y0 + th + 23), line2, fill=(146, 206, 188))
    out_path.parent.mkdir(parents=True, exist_ok=True)
    sheet.save(out_path, format="PNG", optimize=True)


# ---------------------------------------------------------------------------
# Main Orchestrator
# ---------------------------------------------------------------------------

def parse_args():
    argv = sys.argv
    argv = argv[argv.index("--") + 1:] if "--" in argv else []
    p = argparse.ArgumentParser()
    p.add_argument("--only", type=str, default="")
    p.add_argument("--no-render", action="store_true")
    p.add_argument("--qa-out", type=str, default=str(QA_SHEET_DEFAULT))
    p.add_argument("--samples", type=int, default=14)
    return p.parse_args(argv)


def main() -> None:
    args = parse_args()
    only_set = {s.strip() for s in args.only.split(",") if s.strip()} if args.only else None

    target_metas: List[pathlib.Path] = []
    for slot_id, _, _, scale_mode, _, _, _ in ASSET_SPECS:
        if scale_mode == "mat":
            target_metas.append(MODELS_VM_DIR / f"{slot_id}.mat.meta")
            for suf in ("albedo", "normal", "roughness"):
                target_metas.append(TEX_VM_MAP_DIR / f"{slot_id}_{suf}.png.meta")
        else:
            target_metas.append(MODELS_VM_DIR / f"{slot_id}.fbx.meta")

    used_guids = collect_existing_guids(target_metas)
    tmp_root = pathlib.Path(tempfile.mkdtemp(prefix="pd_vaelmora24_"))
    atlas_cache: Dict[str, Dict[str, pathlib.Path]] = {}
    rows: List[Dict] = []

    try:
        for slot_id, zone_lbl, family, scale_mode, target_size, em_str, label in ASSET_SPECS:
            if only_set and slot_id not in only_set:
                continue

            if scale_mode == "mat":
                acid_paths = generate_acid_river_maps(TEX_VM_MAP_DIR)
                tex_guids: Dict[str, str] = {}
                total_mat_bytes = 0
                for key, is_srgb, ttype in (("albedo", 1, 0), ("normal", 0, 1), ("roughness", 0, 0)):
                    p = acid_paths[key]
                    rel = p.relative_to(RESOURCES_DIR).as_posix()
                    g = deterministic_unique_guid(rel, used_guids)
                    tex_guids[key] = g
                    meta = PNG_META_TEMPLATE.format(guid=g, srgb=is_srgb, tex_type=ttype).replace("\r\n", "\n")
                    pathlib.Path(str(p) + ".meta").write_bytes(meta.encode("utf-8"))
                    total_mat_bytes += p.stat().st_size

                MODELS_VM_DIR.mkdir(parents=True, exist_ok=True)
                mat_path = MODELS_VM_DIR / f"{slot_id}.mat"
                mat_txt = ACID_MAT_TEMPLATE.format(
                    shader_guid=ACID_SHADER_GUID,
                    albedo_guid=tex_guids["albedo"],
                    normal_guid=tex_guids["normal"],
                ).replace("\r\n", "\n")
                mat_path.write_bytes(mat_txt.encode("utf-8"))
                mat_guid = deterministic_unique_guid(mat_path.relative_to(RESOURCES_DIR).as_posix(), used_guids)
                pathlib.Path(str(mat_path) + ".meta").write_bytes(MAT_META_TEMPLATE.format(guid=mat_guid).replace("\r\n", "\n").encode("utf-8"))
                total_mat_bytes += mat_path.stat().st_size

                png = None
                if not args.no_render:
                    png = tmp_root / f"{slot_id}.png"
                    render_acid_mat_preview(acid_paths, png, res=340, samples=args.samples)

                rows.append({
                    "id": slot_id, "kind": "mat", "rel": mat_path.relative_to(RESOURCES_DIR).as_posix(),
                    "bytes": total_mat_bytes, "guid": mat_guid, "tex_guids": tex_guids, "png": png,
                    "tris": 0, "dims": (7.6, 7.6, 0.7),
                })
                print(f"[MAT+PNGs] {slot_id}: mat={mat_path.stat().st_size}B, total_with_pngs={total_mat_bytes}B ({total_mat_bytes / 1024:.1f}KB), guid={mat_guid}, tex_guids={tex_guids}")
                continue

            if family not in atlas_cache:
                atlas_cache[family] = build_atlas_family(family, tmp_root / f"atlas_{family}")

            bpy.ops.wm.read_factory_settings(use_empty=True)
            mat = create_model_material(atlas_cache[family], em_str)
            obj, src_tris, _ = normalize_and_build_object(slot_id, scale_mode, target_size, mat)

            out_fbx = MODELS_VM_DIR / f"{slot_id}.fbx"
            export_fbx(obj, out_fbx)

            rel_fbx = out_fbx.relative_to(RESOURCES_DIR).as_posix()
            guid = deterministic_unique_guid(rel_fbx, used_guids)
            pathlib.Path(str(out_fbx) + ".meta").write_bytes(FBX_META_TEMPLATE.format(guid=guid).replace("\r\n", "\n").encode("utf-8"))

            re_obj, audit = reimport_and_audit(out_fbx, slot_id)
            png = None
            if not args.no_render:
                png = tmp_root / f"{slot_id}.png"
                elev = 0.56 if slot_id in ("env_terreno_vaelmora", "veios_cristal_solo", "templo_salao_octogonal", "covil_altar_tres_niveis") else 0.34
                render_studio_tile(re_obj, audit, png, res=340, samples=args.samples, elev_factor=elev)

            nbytes = out_fbx.stat().st_size
            rows.append({
                "id": slot_id, "kind": "fbx", "rel": rel_fbx,
                "bytes": nbytes, "guid": guid, "png": png,
                "tris": audit["tris"], "src_tris": src_tris, "dims": audit["dims"],
                "z": audit["world_z"], "loose": audit["loose_verts"], "ngons": audit["ngons"],
                "fbx_ver": audit["fbx_ver"], "imgs": len(audit["imgs"]),
            })
            print(f"[FBX OK] {slot_id}: v{audit['fbx_ver']} tris={audit['tris']} (src={src_tris}) "
                  f"loose={audit['loose_verts']} ngons={audit['ngons']} size={nbytes / 1024:.1f}KB "
                  f"dims=({audit['dims'][0]:.2f},{audit['dims'][1]:.2f},{audit['dims'][2]:.2f})m "
                  f"z={audit['world_z']} imgs={len(audit['imgs'])} guid={guid}")

        if not args.no_render and rows:
            qa_out = pathlib.Path(args.qa_out)
            compose_contact_sheet_6x4(rows, qa_out)
            print(f"[QA SHEET] {qa_out} ({qa_out.stat().st_size / 1024:.1f} KB)")
    finally:
        shutil.rmtree(tmp_root, ignore_errors=True)

    total_bytes = sum(r["bytes"] for r in rows)
    total_mb = total_bytes / (1024 * 1024)
    print(f"=== SUMMARY ({len(rows)} assets, {total_mb:.2f} MB / {total_bytes:,} B) ===")
    for r in rows:
        if r["kind"] == "mat":
            print(f"  MAT | {r['id']} | {r['rel']} | {r['bytes'] / 1024:.1f} KB | guid={r['guid']}")
        else:
            print(f"  FBX | {r['id']} | {r['rel']} | tris={r['tris']} | {r['bytes'] / 1024:.1f} KB | "
                  f"W={r['dims'][0]:.2f} L={r['dims'][1]:.2f} H={r['dims'][2]:.2f}m | guid={r['guid']}")

    if only_set is None:
        assert total_bytes <= TOTAL_BUDGET_BYTES, f"Total footprint {total_mb:.2f} MB exceeds 16 MB budget!"
        print("[BUDGET OK] Total <= 16 MB!")


if __name__ == "__main__":
    main()
