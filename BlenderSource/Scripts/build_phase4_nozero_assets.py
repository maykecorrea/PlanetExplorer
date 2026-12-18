#!/usr/bin/env python3
"""
Phase 4 — Nó-Zero (Megaestrutura dos Loops · Cap. IV) AAA 3D Asset Pipeline.
Builds 7+ seamless 1K PBR texture sets, all 40 exclusive Blender 4.0.2 AAA FBX models,
deterministic Unity 6 URP .meta files, automated FBX re-import validation,
and Cycles CPU studio contact sheets, hero close-ups, and assembled Phase 4 diorama.

Exclusive ownership: Phase 4 (NoZero) ONLY.
Usage:
  blender --background --python BlenderSource/Scripts/build_phase4_nozero_assets.py -- --step textures
  blender --background --python BlenderSource/Scripts/build_phase4_nozero_assets.py -- --step build [--only name1,name2]
  blender --background --python BlenderSource/Scripts/build_phase4_nozero_assets.py -- --step validate
  blender --background --python BlenderSource/Scripts/build_phase4_nozero_assets.py -- --step render [--render all|sheets|heroes|diorama|thumb:name]
  blender --background --python BlenderSource/Scripts/build_phase4_nozero_assets.py -- --step all
"""

import argparse
import glob
import hashlib
import json
import math
import os
import random
import shutil
import sys
import time
from pathlib import Path

# Make system PIL & numpy available inside Blender 4.0.2's embedded Python
if "/usr/lib/python3/dist-packages" not in sys.path:
    sys.path.append("/usr/lib/python3/dist-packages")

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

try:
    import bpy
    import bmesh
    from mathutils import Euler, Matrix, Vector
    IN_BLENDER = True
except ImportError:
    IN_BLENDER = False

# =============================================================================
# PATHS & CONFIGURATION
# =============================================================================
REPO_ROOT = Path("/home/antigravity/maykecorrea/PlanetExplorer")
ASSETS_ROOT = REPO_ROOT / "Game" / "Assets"
NOZERO_MODELS_ROOT = ASSETS_ROOT / "Resources" / "Models" / "NoZero"
TEX_DIR = NOZERO_MODELS_ROOT / "Textures"
BRAIN_ART_DIR = Path("/home/antigravity/.gemini/jetski/brain/6d81ba8fe4fd4eb03d84465212174686")
QA_RENDER_DIR = Path(
    "/home/antigravity/.gemini/jetski/brain/v1/default/jetski_remote_agents_3p_devbox/"
    "983b108c-e908-451b-a069-fa2ba65ec636/scratch/qa_renders/phase4_nozero"
)
THUMB_CACHE_DIR = QA_RENDER_DIR / "_thumbs"

SUBFOLDERS = ["Bosses", "Monsters", "NPCs", "Architecture", "Props", "Tech", "Textures"]

# Source generated seamless 1K textures (generate_image outputs)
GEN_TEXTURE_PREFIXES = {
    "tex_nozero_obsidian_glass": "tex_nozero_obsidian_glass_",
    "tex_nozero_fiber_circuit": "tex_nozero_fiber_circuit_",
    "tex_nozero_clockwork_gold": "tex_nozero_clockwork_gold_",
    "tex_nozero_prism_crystal": "tex_nozero_prism_crystal_",
    "tex_nozero_server_rack": "tex_nozero_server_rack_",
    "tex_nozero_phase_marble": "tex_nozero_phase_marble_",
    "tex_nozero_velvet_cloth": "tex_nozero_velvet_cloth_",
}

# Complete canonical manifest of ALL 40 exclusive Phase 4 models (matches NoZeroWorldData.cs 1:1)
# Dimensions: (w=Unity X, h=Unity Y / Blender Z, d=Unity Z / Blender Y)
NOZERO_ASSET_SPECS = [
    # --- SHEET 1: BOSS, MONSTERS & NPCS (6 models) ---
    {"code": "F4-01", "sub": "Bosses", "name": "boss_nozero_sentinel_of_yesterday", "label": "Sentinela do Ontem (Boss)", "w": 3.6, "h": 3.85, "d": 3.2, "interact": False, "sheet": 1, "min_tris": 10000},
    {"code": "F4-02", "sub": "Monsters", "name": "monster_nozero_crystal_crab", "label": "Caranguejo-Cristal", "w": 1.9, "h": 1.75, "d": 2.0, "interact": False, "sheet": 1, "min_tris": 4000},
    {"code": "F4-03", "sub": "Monsters", "name": "monster_nozero_loop_wraith", "label": "Espectro de Loop Quantico", "w": 1.3, "h": 2.15, "d": 1.3, "interact": False, "sheet": 1, "min_tris": 4000},
    {"code": "F4-18", "sub": "NPCs", "name": "npc_nozero_solenne_violinist", "label": "Violinista Solenne [F]", "w": 1.0, "h": 1.78, "d": 1.0, "interact": True, "sheet": 1, "min_tris": 3500},
    {"code": "F4-22", "sub": "NPCs", "name": "npc_nozero_loop_citizen_a", "label": "Cidadao em Loop A", "w": 0.95, "h": 1.75, "d": 0.95, "interact": False, "sheet": 1, "min_tris": 3500},
    {"code": "F4-23", "sub": "NPCs", "name": "npc_nozero_loop_citizen_b", "label": "Cidadao em Loop B", "w": 0.95, "h": 1.75, "d": 0.95, "interact": False, "sheet": 1, "min_tris": 3500},

    # --- SHEET 2: MONUMENTAL ARCHITECTURE (13 models) ---
    {"code": "F4-05", "sub": "Architecture", "name": "spire_nozero_metronome_citadel", "label": "Cidadela do Metronomo", "w": 56.0, "h": 98.0, "d": 56.0, "interact": False, "sheet": 2, "min_tris": 5000},
    {"code": "F4-06", "sub": "Architecture", "name": "monument_nozero_clock_11_00", "label": "Relogio-Obelisco 11:00", "w": 8.5, "h": 13.5, "d": 8.5, "interact": False, "sheet": 2, "min_tris": 3000},
    {"code": "F4-07", "sub": "Architecture", "name": "gate_nozero_metronome_phase", "label": "Barreira de Fase [F]", "w": 14.0, "h": 10.5, "d": 4.0, "interact": True, "sheet": 2, "min_tris": 3000},
    {"code": "F4-08", "sub": "Architecture", "name": "obelisk_nozero_chrono_pylon", "label": "Obelisco Crono-Pilar", "w": 7.5, "h": 22.0, "d": 7.5, "interact": False, "sheet": 2, "min_tris": 2500},
    {"code": "F4-09", "sub": "Architecture", "name": "rotunda_nozero_mirror_hall", "label": "Rotunda dos Espelhos", "w": 38.0, "h": 34.0, "d": 38.0, "interact": False, "sheet": 2, "min_tris": 4000},
    {"code": "F4-10", "sub": "Architecture", "name": "bastion_nozero_server_cathedral", "label": "Catedral de Servidores", "w": 40.0, "h": 34.0, "d": 36.0, "interact": False, "sheet": 2, "min_tris": 4000},
    {"code": "F4-11", "sub": "Architecture", "name": "tower_nozero_obsidian_needle", "label": "Agulha de Obsidiana", "w": 27.0, "h": 68.0, "d": 27.0, "interact": False, "sheet": 2, "min_tris": 3000},
    {"code": "F4-12", "sub": "Architecture", "name": "arch_nozero_bridge_span", "label": "Arco Ponte Fibra Optica", "w": 19.0, "h": 12.0, "d": 4.3, "interact": False, "sheet": 2, "min_tris": 2500},
    {"code": "F4-13", "sub": "Architecture", "name": "mirror_nozero_prism_pillar", "label": "Pilar Espelho Prismatico", "w": 3.8, "h": 11.5, "d": 3.8, "interact": False, "sheet": 2, "min_tris": 2000},
    {"code": "F4-14", "sub": "Architecture", "name": "arch_nozero_reflection_portal", "label": "Portal Av. Reflexos", "w": 14.0, "h": 11.0, "d": 3.8, "interact": False, "sheet": 2, "min_tris": 2500},
    {"code": "F4-15", "sub": "Architecture", "name": "arch_nozero_pendulum_niche", "label": "Nicho Arena do Pendulo", "w": 7.5, "h": 10.5, "d": 5.0, "interact": False, "sheet": 2, "min_tris": 2000},
    {"code": "F4-16", "sub": "Architecture", "name": "arch_nozero_mirror_frame", "label": "Moldura-Espelho Vitral", "w": 10.0, "h": 9.5, "d": 3.2, "interact": False, "sheet": 2, "min_tris": 2000},
    {"code": "F4-17", "sub": "Architecture", "name": "pedestal_nozero_prism_ring", "label": "Pedestal Anelar Pendulo", "w": 3.2, "h": 4.5, "d": 3.2, "interact": False, "sheet": 2, "min_tris": 1800},

    # --- SHEET 3: TECH & PUZZLE TOWERS (10 models) ---
    {"code": "F4-19", "sub": "Tech", "name": "tower_nozero_freq_low", "label": "Torre Freq. Grave [F]", "w": 3.0, "h": 5.2, "d": 3.0, "interact": True, "sheet": 3, "min_tris": 2000},
    {"code": "F4-20", "sub": "Tech", "name": "tower_nozero_freq_mid", "label": "Torre Freq. Media [F]", "w": 3.0, "h": 5.2, "d": 3.0, "interact": True, "sheet": 3, "min_tris": 2000},
    {"code": "F4-21", "sub": "Tech", "name": "tower_nozero_freq_high", "label": "Torre Freq. Aguda [F]", "w": 3.0, "h": 5.2, "d": 3.0, "interact": True, "sheet": 3, "min_tris": 2000},
    {"code": "F4-24", "sub": "Tech", "name": "station_nozero_harmonic_heal", "label": "Estacao Harmonica Cura [F]", "w": 3.4, "h": 2.4, "d": 2.4, "interact": True, "sheet": 3, "min_tris": 1800},
    {"code": "F4-25", "sub": "Tech", "name": "beacon_nozero_extraction_pad", "label": "Pad Extracao Nave-Mae [F]", "w": 3.4, "h": 4.6, "d": 3.4, "interact": True, "sheet": 3, "min_tris": 2000},
    {"code": "F4-27", "sub": "Tech", "name": "core_nozero_temporal_gyro", "label": "Giroscopio Armilar", "w": 6.2, "h": 7.6, "d": 6.2, "interact": False, "sheet": 3, "min_tris": 3000},
    {"code": "F4-28", "sub": "Tech", "name": "server_nozero_quantum_rack", "label": "Rack Servidor Quantico", "w": 3.4, "h": 4.2, "d": 2.8, "interact": False, "sheet": 3, "min_tris": 1800},
    {"code": "F4-29", "sub": "Tech", "name": "rack_nozero_memory_cell", "label": "Conteiner Memoria Cristal", "w": 4.2, "h": 3.0, "d": 3.2, "interact": False, "sheet": 3, "min_tris": 1600},
    {"code": "F4-31", "sub": "Tech", "name": "scanner_nozero_chronos_relay", "label": "Scanner Rele Cronologico", "w": 4.8, "h": 5.8, "d": 4.8, "interact": False, "sheet": 3, "min_tris": 2000},
    {"code": "F4-32", "sub": "Tech", "name": "arm_nozero_fiber_loom", "label": "Braco Tecelao Fibra", "w": 4.5, "h": 6.0, "d": 4.5, "interact": False, "sheet": 3, "min_tris": 2000},

    # --- SHEET 4: PROPS, CHESTS, STATUES & SHUTTLE (11 models) ---
    {"code": "F4-26", "sub": "Props", "name": "checkpoint_nozero_monolith", "label": "Checkpoint Monolito [F]", "w": 2.6, "h": 3.0, "d": 2.6, "interact": True, "sheet": 4, "min_tris": 1800},
    {"code": "F4-30", "sub": "Props", "name": "prop_nozero_floating_shard_obelisk", "label": "Obelisco Estilhacos Fenda", "w": 9.0, "h": 24.0, "d": 9.0, "interact": False, "sheet": 4, "min_tris": 2000},
    {"code": "F4-33", "sub": "Props", "name": "chest_nozero_quantum_cache", "label": "Bau Quantico Dados [F]", "w": 2.0, "h": 1.5, "d": 1.6, "interact": True, "sheet": 4, "min_tris": 1500},
    {"code": "F4-34", "sub": "Props", "name": "super_chest_nozero_metronome_vault", "label": "Super Bau Metronomo [F]", "w": 2.4, "h": 1.9, "d": 2.0, "interact": True, "sheet": 4, "min_tris": 2000},
    {"code": "F4-35", "sub": "Props", "name": "prop_nozero_glass_sculpture_a", "label": "Escultura Vidro Arvore A", "w": 5.5, "h": 8.2, "d": 5.5, "interact": False, "sheet": 4, "min_tris": 2000},
    {"code": "F4-36", "sub": "Props", "name": "prop_nozero_glass_sculpture_b", "label": "Escultura Ampulheta B", "w": 5.5, "h": 8.2, "d": 5.5, "interact": False, "sheet": 4, "min_tris": 2000},
    {"code": "F4-37", "sub": "Props", "name": "prop_nozero_chrono_fountain", "label": "Fonte Congelada 11:00", "w": 7.2, "h": 4.8, "d": 7.2, "interact": False, "sheet": 4, "min_tris": 2500},
    {"code": "F4-38", "sub": "Props", "name": "prop_nozero_sentinel_statue", "label": "Estatua Sentinela Alada", "w": 4.2, "h": 7.6, "d": 4.2, "interact": False, "sheet": 4, "min_tris": 3000},
    {"code": "F4-39", "sub": "Props", "name": "prop_nozero_neon_lantern", "label": "Lanterna Neon-Cristalina", "w": 1.8, "h": 4.6, "d": 1.8, "interact": False, "sheet": 4, "min_tris": 1200},
    {"code": "F4-40", "sub": "Props", "name": "prop_nozero_quantum_node", "label": "Nodulo Cristal Quantico", "w": 3.0, "h": 3.2, "d": 3.0, "interact": False, "sheet": 4, "min_tris": 1200},
    {"code": "F4-41", "sub": "Props", "name": "vehicle_nozero_frozen_shuttle", "label": "Onibus Espacial 11:00", "w": 6.2, "h": 3.8, "d": 9.5, "interact": False, "sheet": 4, "min_tris": 3500},
]

SPEC_BY_NAME = {s["name"]: s for s in NOZERO_ASSET_SPECS}


# =============================================================================
# DETERMINISTIC UNITY 6 URP .META WRITERS
# =============================================================================
def deterministic_guid(path: Path) -> str:
    rel = path.relative_to(REPO_ROOT).as_posix()
    return hashlib.md5(f"pd_f4_aaa_v1:{rel}".encode("utf-8")).hexdigest()


def write_folder_meta(folder_path: Path):
    meta_path = Path(str(folder_path) + ".meta")
    guid = deterministic_guid(folder_path)
    content = f"""fileFormatVersion: 2
guid: {guid}
folderAsset: yes
DefaultImporter:
  externalObjects: {{}}
  userData: 
  assetBundleName: 
  assetBundleVariant: 
"""
    meta_path.write_text(content, encoding="utf-8")


def write_texture_meta(png_path: Path, is_normal: bool = False, is_srgb: bool = True):
    meta_path = Path(str(png_path) + ".meta")
    guid = deterministic_guid(png_path)
    tex_type = 1 if is_normal else 0
    srgb_flag = 0 if (is_normal or not is_srgb) else 1
    content = f"""fileFormatVersion: 2
guid: {guid}
TextureImporter:
  internalIDToNameTable: []
  externalObjects: {{}}
  serializedVersion: 13
  mipmaps:
    mipMapMode: 0
    enableMipMap: 1
    sRGBTexture: {srgb_flag}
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
  maxTextureSize: 1024
  textureSettings:
    serializedVersion: 2
    filterMode: 2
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
    maxTextureSize: 1024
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
    meta_path.write_text(content, encoding="utf-8")


def write_fbx_meta(fbx_path: Path):
    meta_path = Path(str(fbx_path) + ".meta")
    guid = deterministic_guid(fbx_path)
    content = f"""fileFormatVersion: 2
guid: {guid}
ModelImporter:
  serializedVersion: 21300
  internalIDToNameTable: []
  externalObjects: {{}}
  materials:
    materialImportMode: 2
    materialName: 0
    materialSearch: 1
    materialLocation: 1
  animations:
    legacyGenerateAnimations: 4
    bakeSimulation: 0
    resampleCurves: 1
    optimizeGameObjects: 0
    motionNodeName: 
    rigImportErrors: 
    rigImportWarnings: 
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
    importPhysicalCameras: 0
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
  remapMaterialsIfMaterialImportModeIsNone: 0
  additionalBone: 0
  userData: 
  assetBundleName: 
  assetBundleVariant: 
"""
    meta_path.write_text(content, encoding="utf-8")


def ensure_all_folders_and_metas():
    NOZERO_MODELS_ROOT.mkdir(parents=True, exist_ok=True)
    write_folder_meta(NOZERO_MODELS_ROOT)
    for sub in SUBFOLDERS:
        p = NOZERO_MODELS_ROOT / sub
        p.mkdir(parents=True, exist_ok=True)
        write_folder_meta(p)
    QA_RENDER_DIR.mkdir(parents=True, exist_ok=True)
    THUMB_CACHE_DIR.mkdir(parents=True, exist_ok=True)


# =============================================================================
# STEP 1: AAA SEAMLESS 1K PBR TEXTURE DERIVATION (PIL + NUMPY)
# =============================================================================
def seamless_border_blend(arr: np.ndarray, border_px: int = 36) -> np.ndarray:
    """Gentle cosine cross-blend at tile edges to ensure invisible periodic wrap."""
    h, w, _ = arr.shape
    out = arr.copy()
    # Horizontal wrap
    t = np.linspace(0.0, 1.0, border_px, dtype=np.float32)
    alpha = 0.5 * (1.0 - np.cos(np.pi * t))  # 0 -> 1
    alpha_h = alpha[None, :, None]
    left_src = out[:, :border_px, :].copy()
    right_src = out[:, -border_px:, :].copy()
    out[:, :border_px, :] = left_src * (0.5 + 0.5 * alpha_h) + right_src * (0.5 - 0.5 * alpha_h)
    out[:, -border_px:, :] = right_src * (0.5 + 0.5 * alpha_h[:, ::-1, :]) + left_src * (0.5 - 0.5 * alpha_h[:, ::-1, :])
    # Vertical wrap
    alpha_v = alpha[:, None, None]
    top_src = out[:border_px, :, :].copy()
    bot_src = out[-border_px:, :, :].copy()
    out[:border_px, :, :] = top_src * (0.5 + 0.5 * alpha_v) + bot_src * (0.5 - 0.5 * alpha_v)
    out[-border_px:, :, :] = bot_src * (0.5 + 0.5 * alpha_v[::-1, :, :]) + top_src * (0.5 - 0.5 * alpha_v[::-1, :, :])
    return out


def compute_sobel_normal(height: np.ndarray, strength: float = 3.0) -> np.ndarray:
    """Periodic multi-scale Sobel tangent-space OpenGL normal map from float height [0,1]."""
    def sobel(h):
        dx = (
            -np.roll(np.roll(h, 1, 0), 1, 1) + np.roll(np.roll(h, 1, 0), -1, 1)
            - 2.0 * np.roll(h, 1, 1) + 2.0 * np.roll(h, -1, 1)
            - np.roll(np.roll(h, -1, 0), 1, 1) + np.roll(np.roll(h, -1, 0), -1, 1)
        ) * 0.125
        dy = (
            -np.roll(np.roll(h, 1, 0), 1, 1) - 2.0 * np.roll(h, 1, 0) - np.roll(np.roll(h, 1, 0), -1, 1)
            + np.roll(np.roll(h, -1, 0), 1, 1) + 2.0 * np.roll(h, -1, 0) + np.roll(np.roll(h, -1, 0), -1, 1)
        ) * 0.125
        return dx, dy

    # Box blur 3x3 periodic for medium-frequency relief
    h_med = (
        height
        + np.roll(height, 1, 0) + np.roll(height, -1, 0)
        + np.roll(height, 1, 1) + np.roll(height, -1, 1)
        + np.roll(np.roll(height, 1, 0), 1, 1) + np.roll(np.roll(height, 1, 0), -1, 1)
        + np.roll(np.roll(height, -1, 0), 1, 1) + np.roll(np.roll(height, -1, 0), -1, 1)
    ) / 9.0

    dx1, dy1 = sobel(height)
    dx2, dy2 = sobel(h_med)
    dx = 0.65 * dx1 + 0.35 * dx2
    dy = 0.65 * dy1 + 0.35 * dy2

    nx = -dx * strength
    ny = dy * strength
    nz = np.ones_like(height)
    inv_len = 1.0 / np.sqrt(nx * nx + ny * ny + nz * nz + 1e-8)
    nx *= inv_len
    ny *= inv_len
    nz *= inv_len

    rgb = np.stack([nx * 0.5 + 0.5, ny * 0.5 + 0.5, nz * 0.5 + 0.5], axis=-1)
    return np.clip(rgb * 255.0, 0, 255).astype(np.uint8)


def save_png(arr: np.ndarray, path: Path, is_normal: bool = False, is_srgb: bool = True):
    img = Image.fromarray(arr)
    img.save(path, format="PNG", optimize=True)
    write_texture_meta(path, is_normal=is_normal, is_srgb=is_srgb)


def find_source_texture(prefix: str) -> Path:
    matches = sorted(BRAIN_ART_DIR.glob(f"{prefix}*.jpg")) + sorted(BRAIN_ART_DIR.glob(f"{prefix}*.png"))
    if not matches:
        raise FileNotFoundError(f"Missing generated base texture matching {prefix}* in {BRAIN_ART_DIR}")
    return matches[-1]


def generate_all_pbr_textures():
    ensure_all_folders_and_metas()
    print("[TEX] Deriving 7 AAA 1024x1024 PBR texture sets + emissive/character variants...")

    for base_name, prefix in GEN_TEXTURE_PREFIXES.items():
        src = find_source_texture(prefix)
        img = Image.open(src).convert("RGB").resize((1024, 1024), Image.Resampling.LANCZOS)
        arr = np.asarray(img, dtype=np.float32) / 255.0

        # Seamless edge polish (tighter on structured server rack)
        bpx = 20 if base_name == "tex_nozero_server_rack" else 32
        arr = seamless_border_blend(arr, border_px=bpx)

        r, g, b = arr[:, :, 0], arr[:, :, 1], arr[:, :, 2]
        lum = 0.2126 * r + 0.7152 * g + 0.0722 * b
        cmax = np.maximum(np.maximum(r, g), b)
        cmin = np.minimum(np.minimum(r, g), b)
        sat = (cmax - cmin) / np.maximum(cmax, 1e-4)

        # Calibrate albedo so dark luxury materials retain crisp midtone detail in Cycles & URP
        albedo = arr.copy()
        if base_name == "tex_nozero_obsidian_glass":
            albedo = np.clip(0.11 + 0.89 * np.power(np.clip(arr, 0, 1), 0.72), 0, 1)
            albedo[:, :, 2] = np.clip(albedo[:, :, 2] * 1.12 + 0.03, 0, 1)
            normal_strength = 3.0
            gold_mask = np.clip((r - b - 0.04) * 6.0, 0.0, 1.0) * np.clip((lum - 0.14) * 5.0, 0.0, 1.0)
            seam_mask = np.clip((0.18 - lum) * 6.0, 0.0, 1.0)
            metallic = np.clip(0.56 * (1.0 - seam_mask * 0.45) + 0.36 * gold_mask, 0.20, 0.94)
            smoothness = np.clip(0.76 * (1.0 - seam_mask * 0.50) + 0.10 * gold_mask, 0.32, 0.88)
            emissive = None

        elif base_name == "tex_nozero_fiber_circuit":
            albedo = np.clip(0.09 + 0.91 * np.power(np.clip(arr, 0, 1), 0.78), 0, 1)
            normal_strength = 3.2
            glow_mask = np.clip((sat - 0.28) * 2.8, 0.0, 1.0) * np.clip((cmax - 0.24) * 2.5, 0.0, 1.0)
            metallic = np.clip(0.62 * (1.0 - glow_mask * 0.85), 0.10, 0.75)
            smoothness = np.clip(0.66 + 0.26 * glow_mask, 0.38, 0.94)
            emissive = np.clip(arr * glow_mask[:, :, None] * 1.75, 0.0, 1.0)

        elif base_name == "tex_nozero_clockwork_gold":
            albedo = np.clip(0.06 + 0.94 * np.power(np.clip(arr, 0, 1), 0.84), 0, 1)
            normal_strength = 4.0
            gold_mask = np.clip((r - b - 0.06) * 5.0, 0.0, 1.0) * np.clip((lum - 0.18) * 3.5, 0.0, 1.0)
            metallic = np.clip(0.62 + 0.30 * gold_mask, 0.52, 0.94)
            smoothness = np.clip(0.54 + 0.28 * gold_mask, 0.40, 0.84)
            emissive = None

        elif base_name == "tex_nozero_prism_crystal":
            albedo = np.clip(np.power(np.clip(arr, 0, 1), 0.92), 0, 1)
            normal_strength = 3.6
            metallic = np.clip(0.16 + 0.16 * lum, 0.10, 0.36)
            smoothness = np.clip(0.84 + 0.12 * lum, 0.78, 0.95)
            bright_mask = np.clip((lum - 0.22) * 1.55, 0.0, 1.0)
            emissive = np.clip(arr * (0.24 + 0.85 * bright_mask[:, :, None]), 0.0, 1.0)

        elif base_name == "tex_nozero_server_rack":
            albedo = np.clip(0.09 + 0.91 * np.power(np.clip(arr, 0, 1), 0.76), 0, 1)
            normal_strength = 3.6
            led_mask = np.clip((sat - 0.24) * 3.6, 0.0, 1.0) * np.clip((cmax - 0.22) * 3.0, 0.0, 1.0)
            metallic = np.clip(0.58 * (1.0 - led_mask * 0.85), 0.10, 0.72)
            smoothness = np.clip(0.54 + 0.38 * led_mask, 0.36, 0.94)
            emissive = np.clip(arr * led_mask[:, :, None] * 2.1, 0.0, 1.0)

        elif base_name == "tex_nozero_phase_marble":
            albedo = np.clip(0.12 + 0.88 * np.power(np.clip(arr, 0, 1), 0.74), 0, 1)
            albedo[:, :, 2] = np.clip(albedo[:, :, 2] * 1.08 + 0.02, 0, 1)
            normal_strength = 2.6
            grout_mask = np.clip((0.17 - lum) * 6.0, 0.0, 1.0)
            vein_mask = np.clip((lum - 0.24) * 3.5, 0.0, 1.0)
            metallic = np.clip(0.14 + 0.14 * vein_mask, 0.08, 0.30)
            smoothness = np.clip(0.78 * (1.0 - grout_mask * 0.50) + 0.08 * vein_mask, 0.34, 0.88)
            emissive = None

        elif base_name == "tex_nozero_velvet_cloth":
            albedo = np.clip(0.08 + 0.92 * np.power(np.clip(arr, 0, 1), 0.76), 0, 1)
            albedo[:, :, 2] = np.clip(albedo[:, :, 2] * 1.12 + 0.03, 0, 1)
            normal_strength = 2.8
            gold_mask = np.clip((r - b - 0.04) * 5.0, 0.0, 1.0) * np.clip((lum - 0.20) * 4.0, 0.0, 1.0)
            metallic = np.clip(0.05 + 0.85 * gold_mask, 0.02, 0.92)
            smoothness = np.clip(0.28 + 0.48 * gold_mask, 0.20, 0.80)
            emissive = None

        ao = np.clip(0.55 + 0.45 * np.power(np.clip(lum, 0.0, 1.0), 0.5), 0.35, 1.0)
        normal_rgb = compute_sobel_normal(lum, strength=normal_strength)
        metallic_rgba = np.stack([
            (metallic * 255.0).astype(np.uint8),
            (ao * 255.0).astype(np.uint8),
            np.zeros_like(lum, dtype=np.uint8),
            (smoothness * 255.0).astype(np.uint8),
        ], axis=-1)
        roughness_gray = np.clip((1.0 - smoothness) * 255.0, 10, 245).astype(np.uint8)

        save_png((albedo * 255.0).astype(np.uint8), TEX_DIR / f"{base_name}_albedo.png", is_normal=False, is_srgb=True)
        save_png(normal_rgb, TEX_DIR / f"{base_name}_normal.png", is_normal=True, is_srgb=False)
        save_png(metallic_rgba, TEX_DIR / f"{base_name}_metallic.png", is_normal=False, is_srgb=False)
        save_png(roughness_gray, TEX_DIR / f"{base_name}_roughness.png", is_normal=False, is_srgb=False)
        if emissive is not None:
            save_png((emissive * 255.0).astype(np.uint8), TEX_DIR / f"{base_name}_emissive.png", is_normal=False, is_srgb=True)

        # Derive 3 Frequency-Tower / Accent prism crystal emissive tints from prism_crystal
        if base_name == "tex_nozero_prism_crystal" and emissive is not None:
            e_lum = np.clip(0.25 + 0.95 * np.power(lum, 0.75), 0.0, 1.0)
            # Violet-indigo (Low Frequency Tower / Void accents)
            em_violet = np.stack([e_lum * 0.62, e_lum * 0.18, e_lum * 1.00], axis=-1)
            save_png((np.clip(em_violet, 0, 1) * 255).astype(np.uint8), TEX_DIR / "tex_nozero_prism_crystal_emissive_violet.png", is_normal=False, is_srgb=True)
            # Quantum turquoise-cyan (Mid Frequency Tower / Heal / Extraction)
            em_cyan = np.stack([e_lum * 0.14, e_lum * 0.94, e_lum * 1.00], axis=-1)
            save_png((np.clip(em_cyan, 0, 1) * 255).astype(np.uint8), TEX_DIR / "tex_nozero_prism_crystal_emissive_cyan.png", is_normal=False, is_srgb=True)
            # Brilliant ice-white-cyan-gold (High Frequency Tower / Sentinel Core)
            em_whitecyan = np.stack([e_lum * 0.78, e_lum * 0.96, e_lum * 1.00], axis=-1)
            save_png((np.clip(em_whitecyan, 0, 1) * 255).astype(np.uint8), TEX_DIR / "tex_nozero_prism_crystal_emissive_whitecyan.png", is_normal=False, is_srgb=True)

    # Procedural seamless character skin & anisotropic silver-indigo hair PBR maps for Solenne & Citizens
    _generate_character_pbr_sets()
    print(f"[TEX] All PBR textures & .png.meta generated in {TEX_DIR}")


def _generate_character_pbr_sets():
    rng = np.random.default_rng(4044)
    n = 512
    # Warm stylized porcelain RPG skin
    y_grid, x_grid = np.mgrid[0:n, 0:n].astype(np.float32) / n
    noise = rng.normal(0.0, 1.0, (n, n)).astype(np.float32)
    # Multi-scale smooth noise via periodic rolling averages
    soft = noise.copy()
    for shift in (1, 2, 4, 8):
        soft = 0.25 * (np.roll(soft, shift, 0) + np.roll(soft, -shift, 0) + np.roll(soft, shift, 1) + np.roll(soft, -shift, 1))
    pore = 0.5 + 0.08 * np.clip(soft, -1, 1)
    skin_r = np.clip(0.84 + 0.03 * soft, 0.72, 0.92)
    skin_g = np.clip(0.71 + 0.03 * soft, 0.58, 0.80)
    skin_b = np.clip(0.65 + 0.025 * soft, 0.52, 0.75)
    skin_alb = (np.stack([skin_r, skin_g, skin_b], axis=-1) * 255).astype(np.uint8)
    skin_nrm = compute_sobel_normal(pore, strength=0.6)
    skin_met = np.stack([
        np.full((n, n), 6, dtype=np.uint8),
        np.full((n, n), 245, dtype=np.uint8),
        np.zeros((n, n), dtype=np.uint8),
        np.full((n, n), 125, dtype=np.uint8),
    ], axis=-1)
    skin_rgh = np.full((n, n), 130, dtype=np.uint8)
    save_png(skin_alb, TEX_DIR / "tex_nozero_character_skin_albedo.png", False, True)
    save_png(skin_nrm, TEX_DIR / "tex_nozero_character_skin_normal.png", True, False)
    save_png(skin_met, TEX_DIR / "tex_nozero_character_skin_metallic.png", False, False)
    save_png(skin_rgh, TEX_DIR / "tex_nozero_character_skin_roughness.png", False, False)

    # Anisotropic midnight-silver hair strands
    strand_u = (
        0.5
        + 0.22 * np.sin(2.0 * np.pi * x_grid * 64.0 + 0.6 * np.sin(2.0 * np.pi * y_grid * 3.0))
        + 0.16 * np.sin(2.0 * np.pi * x_grid * 128.0 + 1.3)
        + 0.10 * np.sin(2.0 * np.pi * x_grid * 23.0)
    )
    strand_u = np.clip(strand_u, 0.0, 1.0)
    hair_r = np.clip(0.16 + 0.24 * strand_u, 0.08, 0.52)
    hair_g = np.clip(0.18 + 0.26 * strand_u, 0.10, 0.56)
    hair_b = np.clip(0.28 + 0.34 * strand_u, 0.16, 0.72)
    hair_alb = (np.stack([hair_r, hair_g, hair_b], axis=-1) * 255).astype(np.uint8)
    hair_nrm = compute_sobel_normal(strand_u, strength=2.2)
    hair_met = np.stack([
        (np.clip(0.18 + 0.20 * strand_u, 0, 1) * 255).astype(np.uint8),
        (np.clip(0.60 + 0.35 * strand_u, 0, 1) * 255).astype(np.uint8),
        np.zeros((n, n), dtype=np.uint8),
        (np.clip(0.56 + 0.24 * strand_u, 0, 1) * 255).astype(np.uint8),
    ], axis=-1)
    hair_rgh = (np.clip(0.44 - 0.22 * strand_u, 0.18, 0.55) * 255).astype(np.uint8)
    save_png(hair_alb, TEX_DIR / "tex_nozero_hair_silver_albedo.png", False, True)
    save_png(hair_nrm, TEX_DIR / "tex_nozero_hair_silver_normal.png", True, False)
    save_png(hair_met, TEX_DIR / "tex_nozero_hair_silver_metallic.png", False, False)
    save_png(hair_rgh, TEX_DIR / "tex_nozero_hair_silver_roughness.png", False, False)


# =============================================================================
# BLENDER 4.0.2 MATERIAL LIBRARY (ALL REAL PBR TEXTURES IN Models/NoZero/Textures)
# =============================================================================
MAT_KEYS = [
    "obsidian",       # 0: Polished Obsidian Glass + gold filigree
    "gold",           # 1: Brushed Antique Anunnaki Clockwork Gold
    "fiber",          # 2: Dark Alloy + Electric Violet/Cyan Fiber Circuits (emissive)
    "crystal",        # 3: Faceted Prism Crystal (violet-cyan emissive)
    "crystal_violet", # 4: Deep Electric Violet Prism Crystal (emissive)
    "crystal_cyan",   # 5: Quantum Turquoise-Cyan Prism Crystal (emissive)
    "crystal_white",  # 6: Brilliant White-Cyan Harmonic Crystal (emissive)
    "server",         # 7: Quantum Server Rack Louvers + Micro-LEDs (emissive)
    "marble",         # 8: Dark Pearlescent Phase Marble
    "velvet",         # 9: Midnight-Indigo Gold-Embroidered Velvet Cloth
    "skin",           # 10: Stylized Porcelain RPG Character Skin
    "hair",           # 11: Midnight-Silver Hair Strands
]
MAT_IDX = {k: i for i, k in enumerate(MAT_KEYS)}

MAT_DEFS = {
    "obsidian":       ("MAT_NoZero_ObsidianGlass",    "tex_nozero_obsidian_glass", None,                                            0.0, 1.0, 0.20, 0.65),
    "gold":           ("MAT_NoZero_ClockworkGold",    "tex_nozero_clockwork_gold", None,                                            0.0, 1.0, 0.24, 0.25),
    "fiber":          ("MAT_NoZero_FiberCircuit",     "tex_nozero_fiber_circuit",  "tex_nozero_fiber_circuit_emissive.png",         3.4, 1.0, 0.28, 0.30),
    "crystal":        ("MAT_NoZero_PrismCrystal",     "tex_nozero_prism_crystal",  "tex_nozero_prism_crystal_emissive.png",         2.2, 1.0, 0.12, 0.90),
    "crystal_violet": ("MAT_NoZero_PrismVioletGlow",  "tex_nozero_prism_crystal",  "tex_nozero_prism_crystal_emissive_violet.png",  3.6, 1.0, 0.10, 0.90),
    "crystal_cyan":   ("MAT_NoZero_PrismCyanGlow",    "tex_nozero_prism_crystal",  "tex_nozero_prism_crystal_emissive_cyan.png",    3.8, 1.0, 0.10, 0.90),
    "crystal_white":  ("MAT_NoZero_PrismWhiteGlow",   "tex_nozero_prism_crystal",  "tex_nozero_prism_crystal_emissive_whitecyan.png", 4.2, 1.0, 0.08, 0.95),
    "server":         ("MAT_NoZero_ServerRack",       "tex_nozero_server_rack",    "tex_nozero_server_rack_emissive.png",           3.6, 1.0, 0.36, 0.20),
    "marble":         ("MAT_NoZero_PhaseMarble",      "tex_nozero_phase_marble",   None,                                            0.0, 1.0, 0.18, 0.55),
    "velvet":         ("MAT_NoZero_VelvetCloth",      "tex_nozero_velvet_cloth",   None,                                            0.0, 1.0, 0.62, 0.05),
    "skin":           ("MAT_NoZero_CharacterSkin",    "tex_nozero_character_skin", None,                                            0.0, 0.5, 0.48, 0.05),
    "hair":           ("MAT_NoZero_SilverHair",       "tex_nozero_hair_silver",    None,                                            0.0, 0.8, 0.34, 0.35),
}


def load_image_cached(path: Path, colorspace: str = "sRGB"):
    name = path.name
    img = bpy.data.images.get(name)
    if img is None:
        img = bpy.data.images.load(str(path), check_existing=True)
        img.name = name
    img.filepath = str(path)
    try:
        img.colorspace_settings.name = colorspace
    except Exception:
        pass
    return img


def ensure_materials():
    mats = []
    for key in MAT_KEYS:
        mat_name, tex_base, emissive_file, em_strength, nrm_strength, rgh_fallback, coat_w = MAT_DEFS[key]
        mat = bpy.data.materials.get(mat_name)
        if mat is None:
            mat = bpy.data.materials.new(name=mat_name)
        mat.use_nodes = True
        nt = mat.node_tree
        nt.nodes.clear()

        out = nt.nodes.new("ShaderNodeOutputMaterial")
        out.location = (450, 0)
        bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
        bsdf.location = (120, 0)
        nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])

        # Base Color
        alb_path = TEX_DIR / f"{tex_base}_albedo.png"
        tex_alb = nt.nodes.new("ShaderNodeTexImage")
        tex_alb.location = (-420, 260)
        tex_alb.image = load_image_cached(alb_path, "sRGB")
        nt.links.new(tex_alb.outputs["Color"], bsdf.inputs["Base Color"])

        # Metallic
        met_path = TEX_DIR / f"{tex_base}_metallic.png"
        tex_met = nt.nodes.new("ShaderNodeTexImage")
        tex_met.location = (-420, 20)
        tex_met.image = load_image_cached(met_path, "Non-Color")
        nt.links.new(tex_met.outputs["Color"], bsdf.inputs["Metallic"])

        # Roughness
        rgh_path = TEX_DIR / f"{tex_base}_roughness.png"
        tex_rgh = nt.nodes.new("ShaderNodeTexImage")
        tex_rgh.location = (-420, -210)
        tex_rgh.image = load_image_cached(rgh_path, "Non-Color")
        nt.links.new(tex_rgh.outputs["Color"], bsdf.inputs["Roughness"])

        # Normal Map
        nrm_path = TEX_DIR / f"{tex_base}_normal.png"
        tex_nrm = nt.nodes.new("ShaderNodeTexImage")
        tex_nrm.location = (-420, -450)
        tex_nrm.image = load_image_cached(nrm_path, "Non-Color")
        nrm_node = nt.nodes.new("ShaderNodeNormalMap")
        nrm_node.location = (-120, -450)
        nrm_node.inputs["Strength"].default_value = nrm_strength
        nt.links.new(tex_nrm.outputs["Color"], nrm_node.inputs["Color"])
        nt.links.new(nrm_node.outputs["Normal"], bsdf.inputs["Normal"])

        # Clearcoat sheen for obsidian/crystal/marble elegance in Cycles
        if "Coat Weight" in bsdf.inputs:
            bsdf.inputs["Coat Weight"].default_value = coat_w
            bsdf.inputs["Coat Roughness"].default_value = 0.08

        # Emissive
        if emissive_file is not None and em_strength > 0.0:
            em_path = TEX_DIR / emissive_file
            tex_em = nt.nodes.new("ShaderNodeTexImage")
            tex_em.location = (-420, -700)
            tex_em.image = load_image_cached(em_path, "sRGB")
            nt.links.new(tex_em.outputs["Color"], bsdf.inputs["Emission Color"])
            bsdf.inputs["Emission Strength"].default_value = em_strength
        else:
            bsdf.inputs["Emission Strength"].default_value = 0.0

        mats.append(mat)
    return mats


# =============================================================================
# AAA BMESH GEOMETRY TOOLKIT (BEVELED, LAYERED, ORGANIC, ARCHITECTURAL)
# =============================================================================
def _tag_faces(faces, mat_idx, smooth=True):
    for f in faces:
        f.material_index = mat_idx
        f.smooth = smooth


def bm_add_box(bm, center, size, mat="obsidian", rot=(0, 0, 0), bevel=0.0, segs=2, smooth=False):
    """Chamfered/beveled box with clean normals & material assignment."""
    mat_idx = MAT_IDX[mat] if isinstance(mat, str) else mat
    sx, sy, sz = size
    m = Matrix.Translation(Vector(center)) @ Euler(rot, "XYZ").to_matrix().to_4x4() @ Matrix.Diagonal((sx, sy, sz, 1.0))
    ret = bmesh.ops.create_cube(bm, size=1.0, matrix=m)
    verts = ret["verts"]
    vset = set(verts)
    faces = [f for f in bm.faces if all(v in vset for v in f.verts)]
    _tag_faces(faces, mat_idx, smooth=smooth)
    if bevel > 0.0:
        edges = [e for e in bm.edges if e.verts[0] in vset and e.verts[1] in vset]
        res = bmesh.ops.bevel(bm, geom=edges, offset=bevel, segments=segs, profile=0.5, affect='EDGES', clamp_overlap=True)
        _tag_faces(res["faces"], mat_idx, smooth=True if segs >= 2 else smooth)
        return res["verts"]
    return verts


def bm_add_prism(bm, center, r_bot, r_top, height, segs=8, mat="obsidian", rot=(0, 0, 0), bevel=0.0, bevel_segs=1, cap=True, smooth=False):
    """Tapered polygonal/cylindrical prism; vertical prisms start at center.z, tilted/horizontal prisms center on center."""
    mat_idx = MAT_IDX[mat] if isinstance(mat, str) else mat
    z_off = height * 0.5 if (abs(rot[0]) < 1e-4 and abs(rot[1]) < 1e-4) else 0.0
    m = Matrix.Translation(Vector((center[0], center[1], center[2] + z_off))) @ Euler(rot, "XYZ").to_matrix().to_4x4()
    ret = bmesh.ops.create_cone(
        bm,
        cap_ends=cap,
        cap_tris=False,
        segments=segs,
        radius1=r_bot,
        radius2=r_top,
        depth=height,
        matrix=m,
    )
    verts = ret["verts"]
    vset = set(verts)
    faces = [f for f in bm.faces if all(v in vset for v in f.verts)]
    _tag_faces(faces, mat_idx, smooth=(smooth or segs >= 16))
    if bevel > 0.0:
        edges = [e for e in bm.edges if e.verts[0] in vset and e.verts[1] in vset]
        cap_edges = [e for e in edges if len(e.link_faces) == 2 and abs(e.link_faces[0].normal.dot(e.link_faces[1].normal)) < 0.7]
        if cap_edges:
            res = bmesh.ops.bevel(bm, geom=cap_edges, offset=bevel, segments=bevel_segs, profile=0.5, affect='EDGES', clamp_overlap=True)
            _tag_faces(res["faces"], mat_idx, smooth=True)
    return verts


def bm_add_lathe(bm, profile_rz, segs=24, center=(0, 0, 0), rot=(0, 0, 0), mat="obsidian",
                 scale_xy=(1.0, 1.0), twist=0.0, cap_bot=True, cap_top=True, smooth=True, phase=0.0):
    """Revolve a list of (radius, z) points around local Z with optional elliptical squash and twist."""
    mat_idx = MAT_IDX[mat] if isinstance(mat, str) else mat
    xf = Matrix.Translation(Vector(center)) @ Euler(rot, "XYZ").to_matrix().to_4x4()
    sx, sy = scale_xy
    rings = []
    n_prof = len(profile_rz)
    for pi, (rad, z) in enumerate(profile_rz):
        t = pi / max(1, n_prof - 1)
        if rad <= 1e-5:
            v = bm.verts.new(xf @ Vector((0.0, 0.0, z)))
            rings.append([v])
        else:
            ring = []
            for si in range(segs):
                ang = phase + (2.0 * math.pi * si / segs) + twist * t
                p = Vector((math.cos(ang) * rad * sx, math.sin(ang) * rad * sy, z))
                ring.append(bm.verts.new(xf @ p))
            rings.append(ring)

    new_faces = []
    for i in range(n_prof - 1):
        r0, r1 = rings[i], rings[i + 1]
        if len(r0) == 1 and len(r1) == segs:
            c = r0[0]
            for s in range(segs):
                sn = (s + 1) % segs
                try:
                    new_faces.append(bm.faces.new((c, r1[sn], r1[s])))
                except ValueError:
                    pass
        elif len(r0) == segs and len(r1) == 1:
            c = r1[0]
            for s in range(segs):
                sn = (s + 1) % segs
                try:
                    new_faces.append(bm.faces.new((r0[s], r0[sn], c)))
                except ValueError:
                    pass
        elif len(r0) == segs and len(r1) == segs:
            for s in range(segs):
                sn = (s + 1) % segs
                try:
                    new_faces.append(bm.faces.new((r0[s], r0[sn], r1[sn], r1[s])))
                except ValueError:
                    pass

    if cap_bot and len(rings[0]) == segs:
        try:
            new_faces.append(bm.faces.new(list(reversed(rings[0]))))
        except ValueError:
            pass
    if cap_top and len(rings[-1]) == segs:
        try:
            new_faces.append(bm.faces.new(rings[-1]))
        except ValueError:
            pass

    _tag_faces(new_faces, mat_idx, smooth=smooth)
    return new_faces


def bm_add_tube(bm, points, radii, segs=12, mat="obsidian", cap_ends=True, smooth=True, aspect=(1.0, 1.0)):
    """Sweep an oriented circular/elliptical cross-section along an arbitrary 3D polyline."""
    mat_idx = MAT_IDX[mat] if isinstance(mat, str) else mat
    pts = [Vector(p) for p in points]
    n = len(pts)
    if n < 2:
        return []
    if isinstance(radii, (int, float)):
        rads = [float(radii)] * n
    else:
        rads = list(radii)

    # Parallel-transport Frenet frames to avoid sudden flips
    tangents = []
    for i in range(n):
        if i == 0:
            t = pts[1] - pts[0]
        elif i == n - 1:
            t = pts[-1] - pts[-2]
        else:
            t = pts[i + 1] - pts[i - 1]
        if t.length < 1e-6:
            t = Vector((0, 0, 1))
        tangents.append(t.normalized())

    ref = Vector((0, 0, 1)) if abs(tangents[0].z) < 0.92 else Vector((1, 0, 0))
    u = tangents[0].cross(ref).normalized()
    v = tangents[0].cross(u).normalized()

    rings = []
    ax, ay = aspect
    for i in range(n):
        if i > 0:
            rot_q = tangents[i - 1].rotation_difference(tangents[i])
            u = (rot_q @ u).normalized()
            v = tangents[i].cross(u).normalized()
        rad = rads[i]
        ring = []
        for s in range(segs):
            ang = 2.0 * math.pi * s / segs
            offset = (u * (math.cos(ang) * rad * ax)) + (v * (math.sin(ang) * rad * ay))
            ring.append(bm.verts.new(pts[i] + offset))
        rings.append(ring)

    new_faces = []
    for i in range(n - 1):
        r0, r1 = rings[i], rings[i + 1]
        for s in range(segs):
            sn = (s + 1) % segs
            try:
                new_faces.append(bm.faces.new((r0[s], r0[sn], r1[sn], r1[s])))
            except ValueError:
                pass
    if cap_ends:
        try:
            new_faces.append(bm.faces.new(list(reversed(rings[0]))))
        except ValueError:
            pass
        try:
            new_faces.append(bm.faces.new(rings[-1]))
        except ValueError:
            pass
    _tag_faces(new_faces, mat_idx, smooth=smooth)
    return new_faces


def bm_add_ring(bm, center, radius, w_rad, h_thick, segs=36, mat="gold", rot=(0, 0, 0),
                teeth=0, tooth_len=0.0, bevel=True, smooth=True):
    """Beveled astrolabe / chronometer ring with optional precision gear teeth."""
    mat_idx = MAT_IDX[mat] if isinstance(mat, str) else mat
    xf = Matrix.Translation(Vector(center)) @ Euler(rot, "XYZ").to_matrix().to_4x4()
    hw = w_rad * 0.5
    hh = h_thick * 0.5
    if bevel:
        c = min(hw, hh) * 0.28
        prof = [
            (-hw + c, -hh), (hw - c, -hh), (hw, -hh + c), (hw, hh - c),
            (hw - c, hh), (-hw + c, hh), (-hw, hh - c), (-hw, -hh + c),
        ]
    else:
        prof = [(-hw, -hh), (hw, -hh), (hw, hh), (-hw, hh)]
    plen = len(prof)
    rings = []
    for s in range(segs):
        ang = 2.0 * math.pi * s / segs
        ca, sa = math.cos(ang), math.sin(ang)
        ring = []
        for dr, dz in prof:
            rr = radius + dr
            ring.append(bm.verts.new(xf @ Vector((ca * rr, sa * rr, dz))))
        rings.append(ring)

    new_faces = []
    for s in range(segs):
        sn = (s + 1) % segs
        r0, r1 = rings[s], rings[sn]
        for k in range(plen):
            kn = (k + 1) % plen
            try:
                new_faces.append(bm.faces.new((r0[k], r1[k], r1[kn], r0[kn])))
            except ValueError:
                pass
    _tag_faces(new_faces, mat_idx, smooth=smooth)

    if teeth > 0 and tooth_len > 0.0:
        tw = (2.0 * math.pi * (radius + hw)) / (teeth * 2.4)
        for t in range(teeth):
            ang = 2.0 * math.pi * t / teeth
            local_p = Vector((math.cos(ang) * (radius + hw + tooth_len * 0.45),
                              math.sin(ang) * (radius + hw + tooth_len * 0.45), 0.0))
            world_p = xf @ local_p
            local_rot = (Euler(rot, "XYZ").to_matrix() @ Euler((0, 0, ang), "XYZ").to_matrix()).to_euler()
            bm_add_box(bm, world_p, (tooth_len, tw, h_thick * 0.72), mat=mat_idx, rot=local_rot, bevel=min(tw, tooth_len) * 0.14, segs=1)
    return new_faces


def bm_add_gothic_arch(bm, center, span_w, spring_z, crown_z, depth, thick, segs=18,
                       mat="obsidian", rot=(0, 0, 0), pointed=0.22, inner_glow_mat=None):
    """True pointed gothic-futuristic arch with chamfered molding and optional inner glowing fiber rib."""
    mat_idx = MAT_IDX[mat] if isinstance(mat, str) else mat
    xf = Matrix.Translation(Vector(center)) @ Euler(rot, "XYZ").to_matrix().to_4x4()
    hw = span_w * 0.5
    arch_h = max(0.2, crown_z - spring_z)

    def arch_pt(u):
        # u in [-1, 1]; pointed gothic arch curve
        au = abs(u)
        ang = (1.0 - au) * (math.pi * 0.5)
        x = u * hw
        # Blend circular arc with pointed lancet elevation
        z_circ = math.sin(ang)
        z_point = math.pow(max(0.0, 1.0 - au), 0.78)
        z = spring_z + arch_h * ((1.0 - pointed) * z_circ + pointed * z_point)
        return Vector((x, 0.0, z))

    pts = [arch_pt(-1.0 + 2.0 * i / segs) for i in range(segs + 1)]
    hd = depth * 0.5
    ht = thick * 0.5
    c = min(hd, ht) * 0.22
    prof = [
        (-ht + c, -hd), (ht - c, -hd), (ht, -hd + c), (ht, hd - c),
        (ht - c, hd), (-ht + c, hd), (-ht, hd - c), (-ht, -hd + c),
    ]
    plen = len(prof)
    rings = []
    for i, p in enumerate(pts):
        if i == 0:
            tang = pts[1] - pts[0]
        elif i == len(pts) - 1:
            tang = pts[-1] - pts[-2]
        else:
            tang = pts[i + 1] - pts[i - 1]
        tang.normalize()
        # Outward normal in XZ plane
        nrm = Vector((-tang.z, 0.0, tang.x)).normalized()
        if nrm.z < 0 and abs(p.x) < hw * 0.35:
            nrm = -nrm
        # Ensure normal points outward from (0, 0, spring_z)
        if nrm.dot(p - Vector((0, 0, spring_z))) < 0:
            nrm = -nrm
        ring = []
        for dn, dy in prof:
            lp = p + nrm * dn + Vector((0.0, dy, 0.0))
            ring.append(bm.verts.new(xf @ lp))
        rings.append(ring)

    new_faces = []
    for i in range(len(rings) - 1):
        r0, r1 = rings[i], rings[i + 1]
        for k in range(plen):
            kn = (k + 1) % plen
            try:
                new_faces.append(bm.faces.new((r0[k], r1[k], r1[kn], r0[kn])))
            except ValueError:
                pass
    try:
        new_faces.append(bm.faces.new(list(reversed(rings[0]))))
        new_faces.append(bm.faces.new(rings[-1]))
    except ValueError:
        pass
    _tag_faces(new_faces, mat_idx, smooth=False)

    if inner_glow_mat is not None:
        inner_pts = []
        for p in pts:
            dvec = p - Vector((0, 0, spring_z))
            if dvec.length > 1e-4:
                dvec.normalize()
            inner_pts.append(xf @ (p - dvec * (ht * 0.92)))
        bm_add_tube(bm, inner_pts, min(thick, depth) * 0.14, segs=8, mat=inner_glow_mat, cap_ends=True)
    return new_faces


def bm_add_crystal_spire(bm, base, direction, length, radius, sides=6, mat="crystal", taper_z=0.72, jitter=0.08, rng=None):
    """Razor-faceted asymmetric hexagonal/pentagonal crystal prism spire with pointed termination."""
    mat_idx = MAT_IDX[mat] if isinstance(mat, str) else mat
    d = Vector(direction).normalized()
    up = Vector((0, 0, 1))
    q = up.rotation_difference(d)
    xf = Matrix.Translation(Vector(base)) @ q.to_matrix().to_4x4()
    if rng is None:
        rng = random.Random(101)

    angles = [2.0 * math.pi * i / sides + rng.uniform(-0.08, 0.08) for i in range(sides)]
    radii_s = [radius * rng.uniform(1.0 - jitter, 1.0 + jitter) for _ in range(sides)]
    r0 = [bm.verts.new(xf @ Vector((math.cos(a) * r * 0.78, math.sin(a) * r * 0.78, 0.0))) for a, r in zip(angles, radii_s)]
    r1 = [bm.verts.new(xf @ Vector((math.cos(a) * r * 1.05, math.sin(a) * r * 1.05, length * 0.25))) for a, r in zip(angles, radii_s)]
    r2 = [bm.verts.new(xf @ Vector((math.cos(a) * r * 0.82, math.sin(a) * r * 0.82, length * taper_z))) for a, r in zip(angles, radii_s)]
    tip = bm.verts.new(xf @ Vector((rng.uniform(-0.06, 0.06) * radius, rng.uniform(-0.06, 0.06) * radius, length)))

    faces = []
    for i in range(sides):
        inext = (i + 1) % sides
        faces.append(bm.faces.new((r0[i], r0[inext], r1[inext], r1[i])))
        faces.append(bm.faces.new((r1[i], r1[inext], r2[inext], r2[i])))
        faces.append(bm.faces.new((r2[i], r2[inext], tip)))
    try:
        faces.append(bm.faces.new(list(reversed(r0))))
    except ValueError:
        pass
    _tag_faces(faces, mat_idx, smooth=False)
    return faces


def bm_add_crystal_cluster(bm, origin, count=7, max_len=2.2, max_rad=0.35, spread=0.55, mat="crystal", seed=42):
    """Cluster of sharp angled crystal spires erupting from origin."""
    rng = random.Random(seed)
    origin = Vector(origin)
    # Central hero spire
    bm_add_crystal_spire(bm, origin, (0.04, -0.04, 1.0), max_len, max_rad, sides=6, mat=mat, rng=rng)
    for i in range(count - 1):
        ang = (2.0 * math.pi * i / max(1, count - 1)) + rng.uniform(-0.25, 0.25)
        tilt = rng.uniform(0.18, spread)
        dx = math.cos(ang) * math.sin(tilt)
        dy = math.sin(ang) * math.sin(tilt)
        dz = math.cos(tilt)
        offset = Vector((math.cos(ang) * max_rad * 0.55, math.sin(ang) * max_rad * 0.55, 0.0))
        l = max_len * rng.uniform(0.42, 0.82)
        r = max_rad * rng.uniform(0.48, 0.84)
        bm_add_crystal_spire(bm, origin + offset, (dx, dy, dz), l, r, sides=rng.choice([5, 6]), mat=mat, rng=rng)


def bm_add_blade_wing(bm, origin, length, width, thick, rot=(0, 0, 0), mat="obsidian", edge_mat="crystal_cyan", curve=0.18):
    """Beveled aerodynamic obsidian blade-wing / fin with glowing crystal inner spine."""
    mat_idx = MAT_IDX[mat] if isinstance(mat, str) else mat
    xf = Matrix.Translation(Vector(origin)) @ Euler(rot, "XYZ").to_matrix().to_4x4()
    stations = 7
    rings = []
    for i in range(stations):
        t = i / (stations - 1)
        z = t * length
        # Tapered swept diamond-airfoil cross-section
        w = width * math.sin(math.pow(t, 0.65) * math.pi * 0.92 + 0.08) * (1.0 - 0.55 * t * t)
        th = thick * (1.0 - 0.72 * t)
        sweep_y = curve * length * (t * t)
        pts = [
            Vector((0.0, sweep_y - w * 0.55, z)),
            Vector((th * 0.5, sweep_y - w * 0.08, z)),
            Vector((0.0, sweep_y + w * 0.45, z)),
            Vector((-th * 0.5, sweep_y - w * 0.08, z)),
        ]
        rings.append([bm.verts.new(xf @ p) for p in pts])
    tip = bm.verts.new(xf @ Vector((0.0, curve * length * 1.08, length * 1.06)))
    faces = []
    for i in range(stations - 1):
        r0, r1 = rings[i], rings[i + 1]
        for k in range(4):
            kn = (k + 1) % 4
            faces.append(bm.faces.new((r0[k], r0[kn], r1[kn], r1[k])))
    for k in range(4):
        kn = (k + 1) % 4
        faces.append(bm.faces.new((rings[-1][k], rings[-1][kn], tip)))
    try:
        faces.append(bm.faces.new(list(reversed(rings[0]))))
    except ValueError:
        pass
    _tag_faces(faces, mat_idx, smooth=False)

    if edge_mat is not None:
        spine_pts = [xf @ Vector((0.0, curve * length * (t * t) - width * 0.05, t * length * 0.96))
                     for t in np.linspace(0.08, 0.92, 6)]
        bm_add_tube(bm, spine_pts, thick * 0.24, segs=6, mat=edge_mat, cap_ends=True)


def bm_add_sphere(bm, center, radius, segs=18, rings=12, mat="crystal", scale=(1, 1, 1), smooth=True):
    mat_idx = MAT_IDX[mat] if isinstance(mat, str) else mat
    m = Matrix.Translation(Vector(center)) @ Matrix.Diagonal((scale[0], scale[1], scale[2], 1.0))
    ret = bmesh.ops.create_uvsphere(bm, u_segments=segs, v_segments=rings, radius=radius, matrix=m)
    vset = set(ret["verts"])
    faces = [f for f in bm.faces if all(v in vset for v in f.verts)]
    _tag_faces(faces, mat_idx, smooth=smooth)
    return ret["verts"]


def bm_add_icosa_crystal(bm, center, radius, subdiv=1, mat="crystal", scale=(1, 1, 1.35)):
    """Faceted crystalline gem core."""
    mat_idx = MAT_IDX[mat] if isinstance(mat, str) else mat
    m = Matrix.Translation(Vector(center)) @ Matrix.Diagonal((scale[0], scale[1], scale[2], 1.0))
    ret = bmesh.ops.create_icosphere(bm, subdivisions=subdiv, radius=radius, matrix=m)
    vset = set(ret["verts"])
    faces = [f for f in bm.faces if all(v in vset for v in f.verts)]
    _tag_faces(faces, mat_idx, smooth=False)
    return ret["verts"]


def bm_add_clock_hands(bm, center, dial_r, mat_gold="gold", mat_glow="crystal_cyan", facing_y=-1.0,
                       hour_deg=-30.0, min_deg=0.0):
    """Sculpted clock hands frozen at 11:00 (hour=-30 deg, min=0 deg) on XZ plane at center."""
    cx, cy, cz = center
    # Central clock hub boss
    bm_add_prism(bm, (cx, cy, cz), dial_r * 0.09, dial_r * 0.05, dial_r * 0.09, segs=12,
                 mat=mat_gold, rot=(math.pi * 0.5 * (-1 if facing_y < 0 else 1), 0, 0))
    for deg, length_f, width_f, mat_c in [
        (hour_deg, 0.56, 0.065, mat_gold),
        (min_deg, 0.84, 0.048, mat_glow),
    ]:
        ang = math.radians(deg)
        # In XZ plane: 12 o'clock is +Z, 11 o'clock is -X (when facing -Y, viewer's left is -X!)
        dx = math.sin(ang) * (1.0 if facing_y < 0 else -1.0)
        dz = math.cos(ang)
        hl = dial_r * length_f
        hw = dial_r * width_f
        # Sculpted tapered pointer hand
        pts = [
            Vector((cx - dx * hl * 0.14, cy + facing_y * dial_r * 0.04, cz - dz * hl * 0.14)),
            Vector((cx + dx * hl * 0.35, cy + facing_y * dial_r * 0.045, cz + dz * hl * 0.35)),
            Vector((cx + dx * hl * 0.82, cy + facing_y * dial_r * 0.045, cz + dz * hl * 0.82)),
            Vector((cx + dx * hl, cy + facing_y * dial_r * 0.04, cz + dz * hl)),
        ]
        bm_add_tube(bm, pts, [hw * 0.45, hw * 0.85, hw * 0.55, hw * 0.10], segs=6, mat=mat_c, cap_ends=True, smooth=False)


def bm_add_stepped_plinth(bm, center, r_base, height, tiers=3, segs=8, mat_main="marble", mat_trim="gold", mat_glow=None):
    """Multi-tiered beveled architectural plinth with gold trim bands."""
    cx, cy, cz = center
    z = cz
    tier_h = height / tiers
    for i in range(tiers):
        frac = i / max(1, tiers)
        r0 = r_base * (1.0 - frac * 0.22)
        r1 = r_base * (1.0 - (frac + 0.06) * 0.22)
        bm_add_prism(bm, (cx, cy, z), r0, r1, tier_h * 0.86, segs=segs, mat=mat_main, bevel=min(r0, tier_h) * 0.08, bevel_segs=1)
        bm_add_prism(bm, (cx, cy, z + tier_h * 0.84), r1 * 1.02, r1 * 0.99, tier_h * 0.16, segs=segs, mat=mat_trim)
        if mat_glow is not None and i == tiers - 1:
            bm_add_ring(bm, (cx, cy, z + tier_h * 0.92), r1 * 0.92, r1 * 0.05, tier_h * 0.12, segs=max(segs, 16), mat=mat_glow, bevel=False)
        z += tier_h
    return z


# =============================================================================
# UV UNWRAPPING & NORMALIZATION / EXPORT PIPELINE
# =============================================================================
def apply_box_uv(bm, uv_scale=0.35):
    """Clean distortion-free triplanar box projection UV map directly in BMesh (guaranteed 100% UV coverage)."""
    uv_layer = bm.loops.layers.uv.verify()
    for f in bm.faces:
        n = f.normal
        ax, ay, az = abs(n.x), abs(n.y), abs(n.z)
        for loop in f.loops:
            co = loop.vert.co
            if az >= ax and az >= ay:
                u, v = co.x * uv_scale, co.y * uv_scale
            elif ax >= ay and ax >= az:
                u, v = co.y * uv_scale, co.z * uv_scale
            else:
                u, v = co.x * uv_scale, co.z * uv_scale
            loop[uv_layer].uv = (u, v)


def reset_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.unit_settings.system = 'METRIC'
    scene.unit_settings.scale_length = 1.0


def finalize_and_export_asset(bm, spec, mats):
    """Normalize pivot (XY centered, min_Z == 0.0), scale to exact target height, UV unwrap, assign PBR materials, export FBX + .meta."""
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)

    # Compute raw bounding box
    if len(bm.verts) == 0:
        raise RuntimeError(f"Empty mesh generated for {spec['name']}")
    xs = [v.co.x for v in bm.verts]
    ys = [v.co.y for v in bm.verts]
    zs = [v.co.z for v in bm.verts]
    cx = 0.5 * (min(xs) + max(xs))
    cy = 0.5 * (min(ys) + max(ys))
    min_z = min(zs)
    cur_h = max(1e-4, max(zs) - min_z)
    cur_w = max(1e-4, max(xs) - min(xs))
    cur_d = max(1e-4, max(ys) - min(ys))

    # Scale uniformly to exact target height while enforcing InteractableVisualGuard < 23.0m
    scale = spec["h"] / cur_h
    if spec["interact"]:
        max_horiz = max(cur_w, cur_d) * scale
        if max_horiz > 22.8:
            scale *= (22.8 / max_horiz)

    # Transform vertices so pivot is (0, 0, 0) with min_Z = 0.0
    for v in bm.verts:
        v.co.x = (v.co.x - cx) * scale
        v.co.y = (v.co.y - cy) * scale
        v.co.z = (v.co.z - min_z) * scale

    # Choose appropriate UV scale based on object physical size so textures tile crisply at any scale
    max_dim = max(spec["w"], spec["h"], spec["d"])
    if max_dim >= 40.0:
        uv_scale = 0.08
    elif max_dim >= 15.0:
        uv_scale = 0.16
    elif max_dim >= 6.0:
        uv_scale = 0.30
    elif max_dim >= 2.5:
        uv_scale = 0.52
    else:
        uv_scale = 0.95
    apply_box_uv(bm, uv_scale=uv_scale)

    # Triangulate only >4-gon end caps so Blender FBX exports clean tangent space (use_tspace=True) with zero warnings
    ngons = [f for f in bm.faces if len(f.verts) > 4]
    if ngons:
        bmesh.ops.triangulate(bm, faces=ngons)

    # Create Mesh datablock & compact only used materials
    used_mat_indices = sorted({f.material_index for f in bm.faces})
    remap = {old_i: new_i for new_i, old_i in enumerate(used_mat_indices)}
    for f in bm.faces:
        f.material_index = remap[f.material_index]

    me = bpy.data.meshes.new(spec["name"] + "_Mesh")
    bm.to_mesh(me)
    bm.free()

    for old_i in used_mat_indices:
        me.materials.append(mats[old_i])

    if hasattr(me, "use_auto_smooth"):
        me.use_auto_smooth = True
        me.auto_smooth_angle = math.radians(40.0)
    me.update()

    obj = bpy.data.objects.new(spec["name"], me)
    bpy.context.scene.collection.objects.link(obj)
    bpy.context.view_layer.objects.active = obj
    obj.select_set(True)

    # Calculate triangle count & final bounds
    tri_count = sum(max(1, len(p.vertices) - 2) for p in me.polygons)
    bbox = [Vector(b) for b in obj.bound_box]
    fx = max(b.x for b in bbox) - min(b.x for b in bbox)
    fy = max(b.y for b in bbox) - min(b.y for b in bbox)
    fz = max(b.z for b in bbox) - min(b.z for b in bbox)
    fmin_z = min(b.z for b in bbox)

    # Export FBX (Unity 6 URP calibrated: +Z front, +Y up, relative texture paths)
    out_dir = NOZERO_MODELS_ROOT / spec["sub"]
    out_dir.mkdir(parents=True, exist_ok=True)
    fbx_path = out_dir / f"{spec['name']}.fbx"

    bpy.ops.export_scene.fbx(
        filepath=str(fbx_path),
        use_selection=True,
        object_types={'MESH'},
        bake_space_transform=True,
        apply_scale_options='FBX_SCALE_ALL',
        axis_forward='-Z',
        axis_up='Y',
        mesh_smooth_type='FACE',
        use_tspace=True,
        add_leaf_bones=False,
        bake_anim=False,
        path_mode='RELATIVE',
        embed_textures=False,
    )
    write_fbx_meta(fbx_path)
    kb = fbx_path.stat().st_size / 1024.0
    print(f"  [OK] {spec['code']} {spec['sub']}/{spec['name']}.fbx | {tri_count:6d} tris | {fx:5.2f}x{fz:5.2f}x{fy:5.2f}m | minZ={fmin_z:+.3f} | {kb:6.1f} KB")
    return obj, {"tris": tri_count, "w": fx, "h": fz, "d": fy, "min_z": fmin_z, "kb": kb}


# =============================================================================
# PART 2: BOSS, MONSTERS & NPCS (6 HERO CHARACTERS / CREATURES)
# =============================================================================
def _add_flowing_coat_panels(bm, z_top, z_bot, r_top, r_bot, open_half_deg=34.0, n_panels=9,
                             mat_main="velvet", mat_trim="gold", mat_accent=None, back_flare=0.14):
    """Draped overlapping pleated RPG trenchcoat/tailcoat skirt open cleanly at the front (-Y)."""
    # Angles run from front-right through back (+Y) to front-left, leaving front slit open!
    start_a = math.radians(open_half_deg)
    end_a = math.radians(360.0 - open_half_deg)
    for i in range(n_panels):
        t_p = i / max(1, n_panels - 1)
        ang = start_a + (end_a - start_a) * t_p
        # Front is -Y (ang=0 -> x=0, y=-1); back is +Y (ang=pi -> x=0, y=+1)
        sx = math.sin(ang)
        sy = -math.cos(ang)
        is_back = max(0.0, sy)
        flare = back_flare * is_back
        pts = []
        rads = []
        for k in range(7):
            u = k / 6.0
            z = z_top - (z_top - z_bot) * u
            # Graceful bell-flare with slight pleat ripple
            pleat = 0.014 * math.sin(i * 2.1 + u * 2.2)
            rr = r_top + (r_bot - r_top) * math.pow(u, 1.15) + flare * (u * u) + pleat
            pts.append((sx * rr, sy * rr, z))
            rads.append(0.042 + 0.036 * u)
        bm_add_tube(bm, pts, rads, segs=8, mat=mat_main, aspect=(1.9, 0.32), smooth=True)
        # Gold trim piping at bottom edge & front coat edges
        if i in (0, n_panels - 1):
            bm_add_tube(bm, [(p[0] * 1.03, p[1] * 1.03, p[2]) for p in pts], 0.011, segs=6, mat=mat_trim)
        if mat_accent and i in (1, n_panels - 2):
            bm_add_tube(bm, [(p[0] * 1.04, p[1] * 1.04, p[2]) for p in pts[1:]], 0.008, segs=6, mat=mat_accent)
    # Continuous curved brushed-gold hem ribbon along the back/sides (never crossing front slit!)
    hem_pts = []
    for k in range(18):
        ang = start_a + (end_a - start_a) * (k / 17.0)
        sx, sy = math.sin(ang), -math.cos(ang)
        rr = r_bot + back_flare * max(0.0, sy) + 0.015
        hem_pts.append((sx * rr, sy * rr, z_bot + 0.018))
    bm_add_tube(bm, hem_pts, 0.016, segs=8, mat=mat_trim)


def _build_humanoid_core(bm, height=1.75, slim=0.92, feminine=False,
                         mat_boots="obsidian", mat_pants="marble", mat_torso="velvet",
                         mat_skin="skin", mat_hair="hair", mat_trim="gold",
                         l_arm_pts=None, r_arm_pts=None, visor_style="none"):
    """Heroic AAA RPG anatomical humanoid base (Z=0 boots to head, facing -Y) with refined head & zero cartoon eyes."""
    s = height / 1.75

    # Boots + Armored Knee Guards + Sculpted Legs (natural relaxed stance)
    for side in (-1.0, 1.0):
        hip_x = side * (0.092 if feminine else 0.105) * s
        foot_x = side * 0.125 * s
        yaw_foot = side * -0.14
        # Sculpted heeled/armored futuristic boot grounded cleanly at Z=0
        bm_add_box(bm, (foot_x, -0.055 * s, 0.032 * s), (0.095 * s, 0.23 * s, 0.064 * s),
                   mat=mat_boots, rot=(0, 0, yaw_foot), bevel=0.020 * s, segs=2, smooth=True)
        bm_add_box(bm, (foot_x, -0.13 * s, 0.034 * s), (0.074 * s, 0.08 * s, 0.052 * s),
                   mat=mat_trim, rot=(0, 0, yaw_foot), bevel=0.012 * s, segs=1, smooth=True)
        # Sculpted leg loft from ankle to hip
        leg_pts = [
            (foot_x, 0.015 * s, 0.05 * s),
            (foot_x * 0.96, 0.008 * s, 0.25 * s),
            (foot_x * 0.90, -0.018 * s, 0.47 * s),
            (hip_x * 1.04, -0.006 * s, 0.70 * s),
            (hip_x, 0.0, 0.90 * s),
        ]
        leg_r = [0.044 * s * slim, 0.056 * s * slim, 0.054 * s * slim, 0.072 * s * slim, 0.082 * s * slim]
        bm_add_tube(bm, leg_pts[:3], [r * 1.08 for r in leg_r[:3]], segs=14, mat=mat_boots, cap_ends=True)
        bm_add_tube(bm, leg_pts[2:], leg_r[2:], segs=14, mat=mat_pants, cap_ends=True)
        # Beveled gold knee-guard & boot strap
        bm_add_box(bm, (foot_x * 0.90, -0.068 * s, 0.47 * s), (0.072 * s, 0.042 * s, 0.095 * s),
                   mat=mat_trim, rot=(0.12, 0, yaw_foot * 0.5), bevel=0.012 * s, segs=1)

    # Sculpted Heroic Torso (Pelvis -> Tapered Waist -> Ribcage -> Broad Shoulders -> Trapezius)
    if feminine:
        torso_prof = [
            (0.06 * s, 0.82 * s),
            (0.168 * s, 0.90 * s),
            (0.148 * s, 0.99 * s),
            (0.114 * s, 1.09 * s),
            (0.150 * s, 1.22 * s),
            (0.166 * s, 1.32 * s),
            (0.155 * s, 1.39 * s),
            (0.078 * s, 1.44 * s),
        ]
        scale_xy = (1.08, 0.72)
    else:
        torso_prof = [
            (0.07 * s, 0.83 * s),
            (0.155 * s, 0.90 * s),
            (0.146 * s, 1.02 * s),
            (0.158 * s, 1.15 * s),
            (0.194 * s, 1.29 * s),
            (0.214 * s, 1.39 * s),
            (0.168 * s, 1.44 * s),
            (0.086 * s, 1.48 * s),
        ]
        scale_xy = (1.12, 0.74)
    bm_add_lathe(bm, torso_prof, segs=24, mat=mat_torso, scale_xy=scale_xy, smooth=True)

    # Integrated Neck & Subtle Collarbone
    neck_z0 = 1.43 * s if feminine else 1.46 * s
    bm_add_lathe(bm, [(0.068 * s, neck_z0 - 0.01 * s), (0.050 * s, neck_z0 + 0.05 * s), (0.048 * s, neck_z0 + 0.10 * s)],
                 segs=16, mat=mat_skin, scale_xy=(0.95, 0.98), smooth=True)

    # Refined Sculpted Heroic RPG Head (1:7.6 head ratio, crisp jawline, brow ridge, nose, zero googly eyes!)
    head_z0 = 1.515 * s if feminine else 1.530 * s
    head_prof = [
        (0.004 * s, head_z0),
        (0.044 * s, head_z0 + 0.022 * s),
        (0.068 * s, head_z0 + 0.058 * s),
        (0.082 * s, head_z0 + 0.105 * s),
        (0.085 * s, head_z0 + 0.152 * s),
        (0.074 * s, head_z0 + 0.194 * s),
        (0.042 * s, head_z0 + 0.216 * s),
        (0.004 * s, head_z0 + 0.224 * s),
    ]
    bm_add_lathe(bm, head_prof, segs=24, center=(0, -0.006 * s, 0), mat=mat_skin, scale_xy=(0.88, 1.05), smooth=True)
    # Sculpted Nose Bridge & Brow Ridge (clean classical sculpture lines)
    bm_add_tube(bm, [(0, -0.082 * s, head_z0 + 0.128 * s), (0, -0.098 * s, head_z0 + 0.090 * s), (0, -0.086 * s, head_z0 + 0.082 * s)],
                [0.010 * s, 0.011 * s, 0.008 * s], segs=8, mat=mat_skin)
    bm_add_tube(bm, [(-0.048 * s, -0.072 * s, head_z0 + 0.130 * s), (0, -0.086 * s, head_z0 + 0.128 * s), (0.048 * s, -0.072 * s, head_z0 + 0.130 * s)],
                [0.007 * s, 0.008 * s, 0.007 * s], segs=8, mat=mat_hair)

    # Optional Sleek Sci-Fi Visor / Monocle (AAA Cyberpunk-Cosmic Aesthetic)
    if visor_style == "cyber_visor":
        v_pts = [
            (-0.076 * s, -0.040 * s, head_z0 + 0.116 * s),
            (-0.048 * s, -0.086 * s, head_z0 + 0.114 * s),
            (0.0,        -0.098 * s, head_z0 + 0.110 * s),
            (0.048 * s,  -0.086 * s, head_z0 + 0.114 * s),
            (0.076 * s,  -0.040 * s, head_z0 + 0.116 * s),
        ]
        bm_add_tube(bm, v_pts, 0.015 * s, segs=8, mat="crystal_cyan", aspect=(0.55, 1.45))
        bm_add_tube(bm, [(p[0], p[1] + 0.004 * s, p[2] + 0.014 * s) for p in v_pts], 0.006 * s, segs=6, mat=mat_trim)
    elif visor_style == "monocle":
        # Sleek contoured golden-cyan prism monocle-visor hugging right eye & temple
        m_pts = [
            (-0.078 * s, -0.028 * s, head_z0 + 0.120 * s),
            (-0.058 * s, -0.080 * s, head_z0 + 0.118 * s),
            (-0.022 * s, -0.092 * s, head_z0 + 0.114 * s),
        ]
        bm_add_tube(bm, m_pts, [0.007 * s, 0.018 * s, 0.014 * s], segs=8, mat="crystal_cyan", aspect=(0.5, 1.5))
        bm_add_tube(bm, [(p[0], p[1] + 0.003 * s, p[2] + 0.012 * s) for p in m_pts], 0.005 * s, segs=6, mat=mat_trim)
        # Subtle recessed left eye shadow
        bm_add_box(bm, (0.030 * s, -0.079 * s, head_z0 + 0.114 * s), (0.024 * s, 0.008 * s, 0.008 * s), mat=mat_hair)
    else:
        # Subtle serene recessed dark-indigo eye crescents (graceful stylized look)
        for side in (-1.0, 1.0):
            bm_add_box(bm, (side * 0.028 * s, -0.080 * s, head_z0 + 0.114 * s), (0.022 * s, 0.008 * s, 0.007 * s),
                       mat=mat_hair, rot=(0, 0, side * 0.12))

    # Sculpted Arms with Shoulder Pauldron Integration & Tapered Hands
    sh_x = (0.175 if feminine else 0.215) * s
    sh_z = 1.37 * s
    if l_arm_pts is None:
        l_arm_pts = [(sh_x, 0.0, sh_z), (sh_x + 0.07 * s, 0.02 * s, 1.13 * s), (sh_x + 0.04 * s, -0.06 * s, 0.90 * s)]
    if r_arm_pts is None:
        r_arm_pts = [(-sh_x, 0.0, sh_z), (-sh_x - 0.07 * s, 0.02 * s, 1.13 * s), (-sh_x - 0.04 * s, -0.06 * s, 0.90 * s)]

    arm_r = [0.058 * s * slim, 0.046 * s * slim, 0.036 * s * slim]
    for pts in (l_arm_pts, r_arm_pts):
        bm_add_sphere(bm, pts[0], 0.066 * s * slim, segs=14, rings=10, mat=mat_torso)
        bm_add_tube(bm, pts, arm_r, segs=14, mat=mat_torso, cap_ends=True)
        wdir = (Vector(pts[-1]) - Vector(pts[-2])).normalized()
        q = Vector((0, 0, 1)).rotation_difference(wdir)
        bm_add_ring(bm, Vector(pts[-1]) - wdir * 0.025 * s, 0.042 * s * slim, 0.012 * s, 0.026 * s,
                    segs=14, mat=mat_trim, rot=q.to_euler())
        hand_p = Vector(pts[-1]) + wdir * 0.042 * s
        bm_add_sphere(bm, hand_p, 0.030 * s * slim, segs=10, rings=8, mat=mat_skin, scale=(0.82, 1.12, 0.62))
        bm_add_tube(bm, [hand_p, hand_p + wdir * 0.062 * s], [0.024 * s * slim, 0.011 * s * slim], segs=8, mat=mat_skin)

    return s, head_z0


def build_boss_nozero_sentinel_of_yesterday(bm):
    """F4-01: Sentinel of Yesterday (3.6 x 3.85 x 3.2m, >=14k tris) — monumental cosmic-cybernetic temporal warden."""
    # Grounded dramatic combat stance — sculpted armored legs with knee fins & floating ankle rings
    for side in (-1.0, 1.0):
        # Armored boot & sabaton claws grounded at Z=0
        fx = side * 0.44
        bm_add_box(bm, (fx, -0.10, 0.09), (0.34, 0.62, 0.18), mat="obsidian", bevel=0.04, segs=2)
        bm_add_box(bm, (fx, -0.36, 0.06), (0.24, 0.22, 0.12), mat="gold", bevel=0.025, segs=2)
        bm_add_box(bm, (fx, 0.18, 0.11), (0.24, 0.24, 0.22), mat="gold", bevel=0.03, segs=1)
        # Lower greave + sculpted shin armor + glowing vertical fiber strip
        leg_pts = [(fx, 0.0, 0.14), (fx * 0.94, -0.06, 0.72), (fx * 0.82, 0.02, 1.28), (side * 0.28, 0.0, 1.72)]
        bm_add_tube(bm, leg_pts, [0.16, 0.20, 0.22, 0.24], segs=16, mat="obsidian")
        bm_add_tube(bm, [(fx, -0.13, 0.22), (fx * 0.93, -0.22, 0.72), (fx * 0.84, -0.15, 1.18)],
                    [0.05, 0.065, 0.045], segs=8, mat="fiber")
        # Angular knee blade fin
        bm_add_blade_wing(bm, (fx * 0.92, -0.22, 0.92), 0.46, 0.18, 0.08, rot=(-0.35, side * 0.18, 0), mat="gold", edge_mat="crystal_cyan", curve=0.12)
        # Hovering gold ankle & knee chronometer collars
        bm_add_ring(bm, (fx, 0.0, 0.34), 0.22, 0.04, 0.045, segs=24, mat="gold", rot=(0.12, side * 0.15, 0))
        bm_add_ring(bm, (fx * 0.86, 0.0, 1.12), 0.26, 0.045, 0.05, segs=24, mat="gold", rot=(-0.10, -side * 0.12, 0))

    # Pelvis & Layered Ceremonial Tasset Skirt Plates
    pelvis_prof = [(0.16, 1.55), (0.38, 1.68), (0.44, 1.84), (0.34, 2.02)]
    bm_add_lathe(bm, pelvis_prof, segs=16, mat="obsidian", scale_xy=(1.15, 0.85), smooth=False)
    bm_add_ring(bm, (0, 0, 1.86), 0.46, 0.07, 0.08, segs=28, mat="gold", teeth=16, tooth_len=0.03)
    # 6 Hanging obsidian-gold articulated tasset banners
    for ang_deg in (-150, -110, -40, 40, 110, 150):
        ang = math.radians(ang_deg)
        ox, oy = math.sin(ang) * 0.44, -math.cos(ang) * 0.36
        bm_add_blade_wing(bm, (ox, oy, 1.84), 0.95, 0.26, 0.07,
                          rot=(math.pi - 0.18 * math.cos(ang), 0.18 * math.sin(ang), ang),
                          mat="obsidian", edge_mat="gold", curve=0.08)

    # Monumental Split Obsidian-Gold Thorax + Blazing Faceted Prism-Crystal Chest Core!
    torso_prof = [(0.30, 1.98), (0.42, 2.22), (0.62, 2.58), (0.70, 2.86), (0.56, 3.04), (0.28, 3.12)]
    bm_add_lathe(bm, torso_prof, segs=12, mat="obsidian", scale_xy=(1.12, 0.78), smooth=False)
    # Armored chest ribs framing the glowing core cavity
    for side in (-1.0, 1.0):
        for rz, rw in [(2.28, 0.44), (2.52, 0.56), (2.76, 0.62)]:
            bm_add_box(bm, (side * rw * 0.68, -0.32, rz), (0.36, 0.28, 0.13),
                       mat="gold" if rz == 2.52 else "obsidian",
                       rot=(0.15, side * -0.24, side * 0.32), bevel=0.025, segs=2)
    # Blazing Central Prism-Crystal Chest Core + Astrolabe Containment Collar
    bm_add_icosa_crystal(bm, (0, -0.26, 2.56), 0.28, subdiv=2, mat="crystal_white", scale=(0.95, 0.78, 1.38))
    bm_add_crystal_cluster(bm, (0, -0.24, 2.34), count=5, max_len=0.46, max_rad=0.10, spread=0.35, mat="crystal_cyan", seed=77)
    bm_add_ring(bm, (0, -0.34, 2.56), 0.34, 0.055, 0.055, segs=32, mat="gold", rot=(math.pi * 0.5, 0, 0), teeth=12, tooth_len=0.03)
    bm_add_ring(bm, (0, -0.38, 2.56), 0.24, 0.03, 0.035, segs=24, mat="crystal_violet", rot=(math.pi * 0.5, 0, 0))

    # Towering Layered Pauldrons (Shoulders)
    for side in (-1.0, 1.0):
        sx = side * 0.86
        bm_add_box(bm, (sx, 0.0, 2.94), (0.54, 0.56, 0.40), mat="obsidian", rot=(0, side * -0.26, 0), bevel=0.06, segs=2)
        bm_add_box(bm, (sx + side * 0.14, 0.0, 3.10), (0.48, 0.48, 0.22), mat="gold", rot=(0, side * -0.38, 0), bevel=0.04, segs=2)
        bm_add_crystal_spire(bm, (sx + side * 0.18, 0.04, 3.12), (side * 0.45, 0.15, 0.88), 0.52, 0.11, sides=6, mat="crystal_cyan")

    # Faceless Mirrored Obsidian Anunnaki Helmet + Chronometric Sunburst Crown
    bm_add_prism(bm, (0, 0, 3.04), 0.18, 0.15, 0.20, segs=12, mat="fiber")
    head_prof = [(0.05, 3.16), (0.18, 3.28), (0.24, 3.44), (0.23, 3.60), (0.16, 3.74), (0.04, 3.82)]
    bm_add_lathe(bm, head_prof, segs=14, center=(0, -0.04, 0), mat="obsidian", scale_xy=(0.88, 1.08), smooth=False)
    # Mirrored golden-cyan faceless vertical visor chevron
    bm_add_box(bm, (0, -0.24, 3.48), (0.26, 0.10, 0.28), mat="crystal_cyan", rot=(0.14, 0, 0), bevel=0.02, segs=2)
    bm_add_box(bm, (0, -0.27, 3.50), (0.055, 0.08, 0.36), mat="gold", rot=(0.14, 0, 0), bevel=0.01, segs=1)
    # Sunburst Chronometric Diadem Crown (7 rays)
    for k in range(-3, 4):
        ang = k * 0.30
        l = 0.46 if k == 0 else (0.36 if abs(k) == 1 else 0.26)
        bm_add_blade_wing(bm, (math.sin(ang) * 0.16, -0.02, 3.66), l, 0.09, 0.035,
                          rot=(0.15, ang, 0), mat="gold", edge_mat="crystal_white" if k == 0 else "crystal_violet", curve=0.06)

    # 3 MASSIVE Concentric Floating Astrolabe Clockwork Rings Behind Shoulders (frozen at 11:00!)
    halo_c = (0.0, 0.46, 2.86)
    bm_add_ring(bm, halo_c, 1.48, 0.11, 0.085, segs=64, mat="gold", rot=(math.pi * 0.5, 0, 0), teeth=36, tooth_len=0.06)
    bm_add_ring(bm, halo_c, 1.18, 0.09, 0.07, segs=56, mat="obsidian", rot=(math.pi * 0.5 + 0.14, 0.16, 0.0))
    bm_add_ring(bm, halo_c, 1.18, 0.035, 0.09, segs=56, mat="crystal_violet", rot=(math.pi * 0.5 + 0.14, 0.16, 0.0), bevel=False)
    bm_add_ring(bm, halo_c, 0.86, 0.075, 0.06, segs=48, mat="gold", rot=(math.pi * 0.5 - 0.18, -0.14, 0.0), teeth=24, tooth_len=0.045)
    bm_add_ring(bm, halo_c, 0.60, 0.03, 0.04, segs=40, mat="crystal_cyan", rot=(math.pi * 0.5, 0, 0), bevel=False)
    # 12 Cardinal Hour Nodes on Outer Halo + Giant 11:00 Clock Hands!
    for h in range(12):
        ang = 2.0 * math.pi * h / 12.0
        px = math.sin(ang) * 1.48
        pz = halo_c[2] + math.cos(ang) * 1.48
        bm_add_icosa_crystal(bm, (px, halo_c[1] - 0.02, pz), 0.065 if h % 3 == 0 else 0.04, subdiv=1,
                             mat="crystal_cyan" if h in (0, 11) else "gold", scale=(1, 1, 1.4))
    bm_add_clock_hands(bm, (0.0, 0.40, 2.86), 1.32, mat_gold="gold", mat_glow="crystal_cyan", facing_y=-1.0, hour_deg=-30.0, min_deg=0.0)

    # 6 Layered Soaring Beveled Obsidian & Gold Angelic-Geometric Blade-Wings!
    for side in (-1.0, 1.0):
        bm_add_blade_wing(bm, (side * 0.72, 0.34, 2.94), 2.15, 0.50, 0.12,
                          rot=(0.24, side * 0.85, side * -0.22), mat="obsidian", edge_mat="crystal_cyan", curve=0.16)
        bm_add_blade_wing(bm, (side * 0.84, 0.40, 2.76), 1.85, 0.38, 0.09,
                          rot=(0.28, side * 1.14, side * -0.26), mat="gold", edge_mat="crystal_violet", curve=0.14)
        bm_add_blade_wing(bm, (side * 0.66, 0.36, 2.40), 1.55, 0.36, 0.09,
                          rot=(0.30, side * 1.44, side * -0.20), mat="obsidian", edge_mat="crystal_violet", curve=0.12)

    # Articulated Armored Arms Wielding Twin Harmonic Clock-Hand Glaives!
    for side in (-1.0, 1.0):
        sh = Vector((side * 0.86, 0.0, 2.80))
        el = Vector((side * 1.20, -0.18, 2.18))
        wr = Vector((side * 1.10, -0.58, 1.82))
        bm_add_tube(bm, [sh, el, wr], [0.16, 0.13, 0.11], segs=14, mat="obsidian")
        bm_add_sphere(bm, el, 0.17, segs=12, rings=10, mat="gold")
        bm_add_ring(bm, wr, 0.15, 0.04, 0.055, segs=20, mat="gold", rot=(0.6, side * 0.4, 0))
        # Twin Elongated Clock-Hand Glaive held diagonally forward-downward
        g_dir = Vector((side * 0.24, -0.56, 0.79)).normalized()
        shaft_bot = wr - g_dir * 1.32
        shaft_top = wr + g_dir * 1.18
        bm_add_tube(bm, [shaft_bot, wr, shaft_top], [0.036, 0.052, 0.046], segs=12, mat="gold")
        q = Vector((0, 0, 1)).rotation_difference(g_dir)
        guard_c = wr + g_dir * 0.96
        bm_add_ring(bm, guard_c, 0.28, 0.055, 0.048, segs=24, mat="gold", rot=(q.to_matrix() @ Euler((math.pi * 0.5, 0, 0)).to_matrix()).to_euler(), teeth=12, tooth_len=0.03)
        # Dramatic Crescent Glowing Crystal Glaive Blade
        bm_add_blade_wing(bm, guard_c, 1.28, 0.34, 0.075, rot=q.to_euler(), mat="crystal_cyan" if side > 0 else "crystal_violet", edge_mat="gold", curve=0.14)
        bm_add_crystal_spire(bm, shaft_bot, -g_dir, 0.38, 0.085, sides=6, mat="crystal_violet")


def build_monster_nozero_crystal_crab(bm):
    """F4-02: Node-Zero Crystal Crab (1.9 x 1.75 x 2.0m, >=9k tris) — hexapedal obsidian & sapphire-prism crustacean with massive pincers."""
    # Vaulted Armored Obsidian Carapace Body (elevated at Z=0.58..1.20)
    cara_prof = [
        (0.18, 0.42), (0.58, 0.52), (0.78, 0.68), (0.82, 0.84),
        (0.72, 1.02), (0.48, 1.16), (0.18, 1.24),
    ]
    bm_add_lathe(bm, cara_prof, segs=16, center=(0, 0.05, 0), mat="obsidian", scale_xy=(1.05, 1.18), smooth=False)
    # Gleaming Brushed-Gold Armored Dorsal Carapace Cheek Plates Flanking the Crystal Crest
    for side in (-1.0, 1.0):
        bm_add_box(bm, (side * 0.54, -0.14, 0.94), (0.46, 0.68, 0.14), mat="gold", rot=(0.14, side * -0.45, side * -0.22), bevel=0.03, segs=2)
    for k in range(3):
        bm_add_box(bm, (0, 0.58 + k * 0.16, 0.72 - k * 0.08), (0.72 - k * 0.16, 0.24, 0.18 - k * 0.02),
                   mat="obsidian" if k % 2 == 0 else "gold", rot=(0.25 + k * 0.15, 0, 0), bevel=0.03, segs=2)
    bm_add_ring(bm, (0, 0.05, 0.76), 0.80, 0.070, 0.075, segs=28, mat="gold", teeth=16, tooth_len=0.035)
    bm_add_ring(bm, (0, 0.05, 0.64), 0.72, 0.04, 0.045, segs=24, mat="fiber")

    # Dramatic Jagged Translucent Prism Crystal Spires Erupting from Dorsal Carapace!
    bm_add_crystal_cluster(bm, (0.0, 0.10, 1.04), count=9, max_len=0.84, max_rad=0.17, spread=0.62, mat="crystal", seed=402)
    bm_add_crystal_cluster(bm, (-0.36, 0.26, 0.96), count=5, max_len=0.60, max_rad=0.12, spread=0.55, mat="crystal_violet", seed=403)
    bm_add_crystal_cluster(bm, (0.36, 0.22, 0.96), count=5, max_len=0.58, max_rad=0.12, spread=0.55, mat="crystal_cyan", seed=404)
    bm_add_ring(bm, (0, 0.10, 1.10), 0.44, 0.055, 0.05, segs=18, mat="gold", rot=(0.15, 0.08, 0))

    # Front Armored Brow Hood + 5 Glowing Optic Sensor Eyes + Swept Antennae
    bm_add_box(bm, (0, -0.72, 0.78), (0.68, 0.34, 0.22), mat="obsidian", rot=(0.18, 0, 0), bevel=0.04, segs=2)
    bm_add_box(bm, (0, -0.78, 0.88), (0.56, 0.22, 0.09), mat="gold", rot=(0.24, 0, 0), bevel=0.02, segs=1)
    for ex, ez, er, em in [
        (0.0, 0.74, 0.068, "crystal_cyan"),
        (-0.14, 0.75, 0.052, "crystal_violet"), (0.14, 0.75, 0.052, "crystal_violet"),
        (-0.26, 0.72, 0.040, "crystal_cyan"), (0.26, 0.72, 0.040, "crystal_cyan"),
    ]:
        bm_add_sphere(bm, (ex, -0.88, ez), er, segs=12, rings=8, mat=em)
        bm_add_ring(bm, (ex, -0.87, ez), er * 1.08, 0.015, 0.015, segs=14, mat="gold", rot=(math.pi * 0.5, 0, 0), bevel=False)
    for side in (-1.0, 1.0):
        ant_pts = [(side * 0.22, -0.82, 0.86), (side * 0.42, -1.06, 1.05), (side * 0.58, -1.18, 1.24)]
        bm_add_tube(bm, ant_pts, [0.026, 0.018, 0.008], segs=8, mat="gold")
        bm_add_sphere(bm, ant_pts[-1], 0.024, segs=8, rings=6, mat="crystal_cyan")

    # 6 Multi-Jointed Articulated Mechanical-Crystal Legs (grounded cleanly at Z=0!)
    leg_configs = [
        (-0.22, -0.46, -0.62, 0.96, 1.10, 0.92),
        (0.14, 0.14, 0.16, 1.08, 1.22, 0.96),
        (0.48, 0.74, 0.94, 0.94, 1.06, 0.88),
    ]
    for side in (-1.0, 1.0):
        for yr, yk, yf, xk, xf, zk in leg_configs:
            p0 = Vector((side * 0.62, yr, 0.62))
            p1 = Vector((side * (xk * 0.85), (yr + yk) * 0.5, zk * 0.96))
            p2 = Vector((side * xk, yk, zk))
            p3 = Vector((side * (xf * 0.98), (yk + yf) * 0.5, 0.46))
            p4 = Vector((side * xf, yf, 0.02))
            bm_add_sphere(bm, p0, 0.11, segs=12, rings=8, mat="gold")
            bm_add_tube(bm, [p0, p1, p2], [0.09, 0.105, 0.085], segs=12, mat="obsidian")
            bm_add_sphere(bm, p2, 0.115, segs=12, rings=8, mat="gold")
            bm_add_crystal_spire(bm, p2, (side * 0.35, 0, 0.94), 0.24, 0.06, sides=5, mat="crystal_cyan")
            bm_add_tube(bm, [p2, p3, p4], [0.082, 0.065, 0.032], segs=12, mat="obsidian")
            bm_add_crystal_spire(bm, p4 + Vector((0, 0, 0.16)), (0, 0, -1), 0.16, 0.048, sides=5, mat="crystal_violet")
            bm_add_tube(bm, [p0 + Vector((0, 0, 0.07)), p2 + Vector((0, 0, 0.08)), p3 + Vector((side * 0.05, 0, 0.05))],
                        [0.024, 0.024, 0.018], segs=6, mat="fiber")

    # 2 MASSIVE Asymmetric Curved Crystalline Pincer Claws Thrust Boldly Forward (-Y)!
    for side, scale_c, mat_claw in [(-1.0, 1.24, "crystal_cyan"), (1.0, 0.98, "crystal_violet")]:
        c0 = Vector((side * 0.52, -0.58, 0.58))
        c1 = Vector((side * 0.92 * scale_c, -0.94, 0.58))
        c2 = Vector((side * 0.78 * scale_c, -1.28, 0.68))
        bm_add_sphere(bm, c0, 0.12, segs=12, rings=8, mat="gold")
        bm_add_tube(bm, [c0, c1, c2], [0.105, 0.13 * scale_c, 0.15 * scale_c], segs=12, mat="obsidian")
        bm_add_sphere(bm, c1, 0.14 * scale_c, segs=12, rings=8, mat="gold")
        bm_add_tube(bm, [c0 + Vector((0, 0, 0.08)), c1 + Vector((0, 0, 0.09)), c2 + Vector((0, 0, 0.09))],
                    [0.028, 0.028, 0.025], segs=6, mat="fiber")
        # Sculpted Heavy Armored Claw Palm
        bm_add_box(bm, c2 + Vector((side * -0.05, -0.16, 0.05)), (0.34 * scale_c, 0.42 * scale_c, 0.28 * scale_c),
                   mat="obsidian", rot=(0.06, 0, side * 0.28), bevel=0.06, segs=2)
        bm_add_box(bm, c2 + Vector((side * -0.05, -0.16, 0.18 * scale_c)), (0.28 * scale_c, 0.34 * scale_c, 0.07 * scale_c),
                   mat="gold", rot=(0.06, 0, side * 0.28), bevel=0.02, segs=1)
        # Giant Curved Scythe-Like Upper Crystal Pincer Jaw
        upper_pts = [
            c2 + Vector((side * 0.06, -0.26, 0.12)),
            c2 + Vector((side * 0.14 * scale_c, -0.52 * scale_c, 0.16)),
            c2 + Vector((side * -0.04 * scale_c, -0.76 * scale_c, 0.14)),
            c2 + Vector((side * -0.22 * scale_c, -0.82 * scale_c, 0.08)),
        ]
        bm_add_tube(bm, upper_pts, [0.10 * scale_c, 0.085 * scale_c, 0.055 * scale_c, 0.015 * scale_c],
                    segs=8, mat=mat_claw, aspect=(0.75, 1.35))
        # Articulated Lower Opposing Gold-and-Crystal Pincer Thumb
        lower_pts = [
            c2 + Vector((side * -0.12, -0.24, -0.04)),
            c2 + Vector((side * -0.24 * scale_c, -0.46 * scale_c, -0.08)),
            c2 + Vector((side * -0.16 * scale_c, -0.66 * scale_c, 0.02)),
        ]
        bm_add_tube(bm, lower_pts, [0.075 * scale_c, 0.058 * scale_c, 0.015 * scale_c], segs=8, mat="gold")


def build_monster_nozero_loop_wraith(bm):
    """F4-03: Quantum Loop Wraith (1.3 x 2.15 x 1.3m, >=7k tris) — hovering specter with razor pointed gothic cowl hood & holo-ribbons."""
    for i in range(7):
        ang0 = 2.0 * math.pi * i / 7.0
        pts = []
        rads = []
        for k in range(10):
            t = k / 9.0
            z = 0.02 + t * 1.18
            ang = ang0 + t * 1.45
            rad = (0.14 + 0.27 * math.sin(t * math.pi * 0.85)) * (1.0 if i % 2 == 0 else 0.78)
            pts.append((math.cos(ang) * rad, math.sin(ang) * rad, z))
            rads.append(0.018 + 0.062 * math.sin(t * math.pi * 0.90))
        bm_add_tube(bm, pts, rads, segs=8, mat="velvet" if i % 2 == 0 else "obsidian", aspect=(1.8, 0.38))
        if i % 2 == 0:
            edge_pts = [(p[0] * 1.12, p[1] * 1.12, p[2] + 0.04) for p in pts[1:]]
            bm_add_tube(bm, edge_pts, 0.014, segs=6, mat="crystal_violet" if i % 4 == 0 else "crystal_cyan")

    bm_add_ring(bm, (0, 0, 0.16), 0.38, 0.026, 0.024, segs=32, mat="crystal_violet", rot=(0.12, -0.10, 0))

    # Sculpted Armored Spine + Split Thorax + Glowing Crystal Ribcage & Suspended Prism Heart!
    spine_pts = [(0, 0.04, 0.85), (0, 0.08, 1.18), (0, 0.06, 1.54), (0, -0.02, 1.78)]
    bm_add_tube(bm, spine_pts, [0.06, 0.08, 0.075, 0.055], segs=10, mat="obsidian")
    for k, rz in enumerate([1.14, 1.28, 1.42, 1.55]):
        for side in (-1.0, 1.0):
            w = 0.23 + 0.04 * (k % 3)
            rib_pts = [
                (side * 0.05, 0.08, rz + 0.03),
                (side * w, 0.02, rz),
                (side * (w * 0.85), -0.18, rz - 0.03),
                (side * 0.12, -0.24, rz - 0.05),
            ]
            bm_add_tube(bm, rib_pts, [0.026, 0.032, 0.024, 0.014], segs=8,
                        mat="crystal_cyan" if k % 2 == 0 else "crystal_violet")
    bm_add_icosa_crystal(bm, (0, -0.04, 1.36), 0.15, subdiv=2, mat="crystal_white", scale=(0.85, 0.85, 1.45))

    # Flared Layered Cloak-Wing Shoulder Mantle + Broken Tilted Gold Chronometer Halo Rings
    for side in (-1.0, 1.0):
        bm_add_blade_wing(bm, (side * 0.20, 0.04, 1.58), 0.56, 0.28, 0.06,
                          rot=(0.35, side * 1.02, side * -0.18), mat="obsidian", edge_mat="gold", curve=0.16)
        bm_add_blade_wing(bm, (side * 0.20, 0.10, 1.52), 0.72, 0.26, 0.05,
                          rot=(math.pi - 0.25, side * 0.45, side * 0.15), mat="velvet", edge_mat="crystal_violet", curve=0.14)

    bm_add_ring(bm, (0, 0.04, 1.62), 0.60, 0.048, 0.038, segs=40, mat="gold", rot=(0.48, 0.34, 0.20), teeth=18, tooth_len=0.024)
    bm_add_ring(bm, (0, 0.04, 1.34), 0.50, 0.034, 0.030, segs=36, mat="crystal_cyan", rot=(-0.52, -0.38, 0.10))
    for a_deg, rad, z_s, mat_s in [(-55, 0.52, 1.42, "crystal_violet"), (62, 0.50, 1.24, "crystal_cyan"), (160, 0.48, 1.58, "obsidian")]:
        a = math.radians(a_deg)
        bm_add_crystal_spire(bm, (math.cos(a) * rad, math.sin(a) * rad, z_s), (math.cos(a) * 0.2, math.sin(a) * 0.2, 0.96), 0.34, 0.065, sides=5, mat=mat_s)

    # RAZOR-SHARP GOTHIC POINTED ASSASSIN/SPECTER COWL HOOD (Zero Egg-Head!)
    cowl_pts = [
        (0.0, 0.02, 1.66),
        (0.0, 0.00, 1.84),
        (0.0, 0.06, 2.02),
        (0.0, 0.22, 2.14),
        (0.0, 0.34, 2.06),
    ]
    bm_add_tube(bm, cowl_pts, [0.17, 0.22, 0.16, 0.08, 0.015], segs=12, mat="velvet", aspect=(0.92, 1.15))
    # Pointed Draped Gothic Hood Arch Rim Trimmed in Gold Facing Forward (-Y)
    bm_add_gothic_arch(bm, (0, -0.14, 1.68), 0.30, 0.16, 0.42, 0.14, 0.042, segs=14, mat="gold", pointed=0.45, inner_glow_mat="crystal_violet")
    # Recessed Mirrored Obsidian Hollow Mask + Twin Piercing Cyan Spectral Eyes!
    bm_add_sphere(bm, (0, -0.07, 1.86), 0.115, segs=14, rings=10, mat="obsidian", scale=(0.82, 0.85, 1.15))
    for side in (-1.0, 1.0):
        bm_add_box(bm, (side * 0.044, -0.162, 1.88), (0.044, 0.022, 0.016), mat="crystal_cyan", rot=(0, side * -0.26, side * 0.20))

    # Elongated Spectral Arms Ending in Multi-Fingered Energy Talons Trailing Fiber Filaments
    for side in (-1.0, 1.0):
        a0 = Vector((side * 0.30, 0.0, 1.58))
        a1 = Vector((side * 0.50, -0.18, 1.32))
        a2 = Vector((side * 0.42, -0.48, 1.24))
        bm_add_tube(bm, [a0, a1, a2], [0.068, 0.050, 0.040], segs=12, mat="obsidian")
        bm_add_ring(bm, a1, 0.074, 0.018, 0.022, segs=16, mat="gold", rot=(0.5, side * 0.4, 0))
        for f_i, spread_x in enumerate((-0.06, 0.0, 0.06)):
            t_dir = Vector((side * 0.12 + spread_x, -0.88, -0.35 + f_i * 0.08)).normalized()
            bm_add_crystal_spire(bm, a2 + Vector((spread_x * 0.6, 0, 0.02 * (f_i - 1))), t_dir, 0.30, 0.022, sides=5, mat="crystal_cyan")
        fil_pts = [a2, a2 + Vector((side * 0.08, -0.10, -0.32)), a2 + Vector((side * 0.16, 0.04, -0.68)), a2 + Vector((side * 0.08, 0.12, -0.96))]
        bm_add_tube(bm, fil_pts, [0.014, 0.012, 0.010, 0.004], segs=6, mat="crystal_violet")


def build_npc_nozero_solenne_violinist(bm):
    """F4-18: Violinista Solenne [F] (1.0 x 1.78 x 1.0m, >=8k tris) — flowing split velvet tailcoat, sculpted hair, cyber-violin & bow."""
    l_arm = [(0.17, 0.0, 1.38), (0.20, -0.20, 1.24), (0.08, -0.40, 1.37)]
    r_arm = [(-0.17, 0.0, 1.38), (-0.30, -0.16, 1.25), (-0.12, -0.34, 1.33)]
    s, head_z0 = _build_humanoid_core(
        bm, height=1.78, slim=0.88, feminine=True,
        mat_boots="obsidian", mat_pants="obsidian", mat_torso="velvet",
        mat_skin="skin", mat_hair="hair", mat_trim="gold",
        l_arm_pts=l_arm, r_arm_pts=r_arm, visor_style="none"
    )

    # Flowing Draped Open-Front Asymmetric Concert Tailcoat (revealing tailored boots/leggings in front!)
    _add_flowing_coat_panels(bm, z_top=1.06, z_bot=0.14, r_top=0.145, r_bot=0.35, open_half_deg=32.0, n_panels=11,
                             mat_main="velvet", mat_trim="gold", mat_accent="crystal_cyan", back_flare=0.20)
    # Corset Waist Sash + Sculpted Gold Filigree Bodice Straps & High Open Concert Collar
    bm_add_ring(bm, (0, 0.0, 1.05), 0.138, 0.026, 0.048, segs=24, mat="gold")
    for side in (-1.0, 1.0):
        bm_add_tube(bm, [(side * 0.08, -0.10, 1.06), (side * 0.12, -0.12, 1.26), (side * 0.14, -0.02, 1.42)],
                    0.014, segs=8, mat="gold")
        # High flared collar lapels framing neck elegantly
        bm_add_blade_wing(bm, (side * 0.09, 0.02, 1.40), 0.20, 0.12, 0.026,
                          rot=(-0.15, side * 0.35, side * -0.45), mat="velvet", edge_mat="gold", curve=0.08)
        # Glowing Cyan Neural Fiber-Optic Conduits Braided Down Spine & Coat Tails!
        spine_c = [
            (side * 0.03, 0.09, 1.50),
            (side * 0.06, 0.14, 1.32),
            (side * 0.04, 0.13, 1.06),
            (side * 0.09, 0.24, 0.72),
            (side * 0.14, 0.38, 0.30),
        ]
        bm_add_tube(bm, spine_c, [0.012, 0.015, 0.013, 0.012, 0.008], segs=8, mat="crystal_cyan")

    # Voluminous Sculpted Flowing Silver-Indigo Hair Wrapping Cranium + Side Bangs + Cascading Waves
    bm_add_lathe(bm, [(0.086, head_z0 + 0.08), (0.098, head_z0 + 0.14), (0.096, head_z0 + 0.19),
                      (0.078, head_z0 + 0.228), (0.036, head_z0 + 0.248)],
                 segs=22, center=(0, 0.012, 0), mat="hair", scale_xy=(0.94, 1.12), smooth=True)
    for side in (-1.0, 1.0):
        lock = [
            (side * 0.055, -0.06, head_z0 + 0.20),
            (side * 0.088, -0.04, head_z0 + 0.11),
            (side * 0.086, 0.00, head_z0 + 0.01),
            (side * 0.092, 0.04, head_z0 - 0.14),
        ]
        bm_add_tube(bm, lock, [0.028, 0.032, 0.026, 0.014], segs=10, mat="hair")
    for k in range(-3, 4):
        back_lock = [
            (k * 0.026, 0.06, head_z0 + 0.16),
            (k * 0.036, 0.11, head_z0 + 0.02),
            (k * 0.044, 0.14, head_z0 - 0.16),
            (k * 0.038, 0.16, head_z0 - 0.36),
        ]
        bm_add_tube(bm, back_lock, [0.028, 0.032, 0.026, 0.012], segs=8, mat="hair")
    bm_add_ring(bm, (0, 0.09, head_z0 + 0.13), 0.052, 0.012, 0.012, segs=16, mat="gold", rot=(1.2, 0, 0))

    # SCULPTED CYBERNETIC TRANSLUCENT CRYSTAL-AND-GOLD VIOLIN + LUMINOUS BOW
    v_start = Vector((0.075, -0.10, 1.47))
    v_dir = (Vector((0.085, -0.52, 1.36)) - v_start).normalized()
    v_rot = Vector((0, 0, 1)).rotation_difference(v_dir).to_euler()
    v_xf = Matrix.Translation(v_start) @ Vector((0, 0, 1)).rotation_difference(v_dir).to_matrix().to_4x4()
    violin_stations = [
        (0.00, 0.045, 0.022), (0.04, 0.105, 0.026), (0.10, 0.112, 0.028),
        (0.16, 0.064, 0.028), (0.20, 0.062, 0.028), (0.25, 0.090, 0.026),
        (0.31, 0.082, 0.024), (0.35, 0.035, 0.020),
    ]
    v_rings = []
    for dist, half_w, half_t in violin_stations:
        ring = []
        for si in range(14):
            a = 2.0 * math.pi * si / 14.0
            ring.append(bm.verts.new(v_xf @ Vector((math.cos(a) * half_w, math.sin(a) * half_t, dist))))
        v_rings.append(ring)
    v_faces = []
    for i in range(len(v_rings) - 1):
        for si in range(14):
            sn = (si + 1) % 14
            v_faces.append(bm.faces.new((v_rings[i][si], v_rings[i][sn], v_rings[i + 1][sn], v_rings[i + 1][si])))
    v_faces.append(bm.faces.new(list(reversed(v_rings[0]))))
    v_faces.append(bm.faces.new(v_rings[-1]))
    _tag_faces(v_faces, MAT_IDX["crystal_cyan"], smooth=True)
    bm_add_tube(bm, [v_xf @ Vector((0, 0, 0.34)), v_xf @ Vector((0, 0, 0.58))], [0.018, 0.013], segs=10, mat="gold")
    bm_add_sphere(bm, v_xf @ Vector((0, 0.01, 0.60)), 0.022, segs=10, rings=8, mat="gold")
    bm_add_box(bm, v_xf @ Vector((0, 0.032, 0.17)), (0.048, 0.022, 0.012), mat="gold", rot=v_rot)
    for str_x in (-0.015, -0.005, 0.005, 0.015):
        bm_add_tube(bm, [v_xf @ Vector((str_x, 0.032, 0.04)), v_xf @ Vector((str_x, 0.044, 0.17)), v_xf @ Vector((str_x * 0.5, 0.022, 0.56))],
                    0.003, segs=4, mat="crystal_white")

    bow_a = Vector((-0.14, -0.34, 1.31))
    bow_b = Vector((0.36, -0.26, 1.57))
    bm_add_tube(bm, [bow_a, bow_b], [0.009, 0.006], segs=8, mat="gold")
    bm_add_tube(bm, [bow_a + Vector((0, 0, -0.016)), bow_b + Vector((0, 0, -0.012))], 0.004, segs=4, mat="crystal_white")

    # Delicate Floating Harmonic Acoustic Halo Behind Solenne
    bm_add_ring(bm, (0, 0.24, 1.44), 0.34, 0.016, 0.016, segs=36, mat="crystal_cyan", rot=(math.pi * 0.5 - 0.12, 0.18, 0))
    bm_add_ring(bm, (0, 0.26, 1.44), 0.44, 0.014, 0.014, segs=40, mat="gold", rot=(math.pi * 0.5 + 0.10, -0.14, 0), teeth=12, tooth_len=0.012)


def build_npc_nozero_loop_citizen_a(bm):
    """F4-22: Node-Zero Loop Citizen A (0.95 x 1.75 x 0.95m, >=7k tris) — AAA cyber-scholar in open trenchcoat, cyber-visor & holo-astrolabe slate."""
    l_arm = [(0.21, 0.0, 1.37), (0.25, -0.15, 1.13), (0.12, -0.35, 1.18)]
    r_arm = [(-0.21, 0.0, 1.37), (-0.26, -0.05, 1.12), (-0.20, -0.19, 0.94)]
    s, head_z0 = _build_humanoid_core(
        bm, height=1.75, slim=0.96, feminine=False,
        mat_boots="obsidian", mat_pants="marble", mat_torso="obsidian",
        mat_skin="skin", mat_hair="hair", mat_trim="gold",
        l_arm_pts=l_arm, r_arm_pts=r_arm, visor_style="cyber_visor"
    )

    # Flowing Open-Front Tailored Futuristic Scholar Trenchcoat (ZERO closed cone!)
    _add_flowing_coat_panels(bm, z_top=1.02, z_bot=0.38, r_top=0.165, r_bot=0.28, open_half_deg=38.0, n_panels=9,
                             mat_main="obsidian", mat_trim="gold", mat_accent="crystal_cyan", back_flare=0.12)
    # High Architectural Split Collar, Sculpted Shoulder Epaulettes & Sash Belt
    for side in (-1.0, 1.0):
        bm_add_blade_wing(bm, (side * 0.10, 0.02, 1.42), 0.22, 0.13, 0.032,
                          rot=(-0.12, side * 0.26, side * -0.40), mat="obsidian", edge_mat="gold", curve=0.06)
        bm_add_box(bm, (side * 0.19, 0.0, 1.41), (0.14, 0.16, 0.045), mat="gold", rot=(0, side * -0.18, 0), bevel=0.01, segs=1)
        bm_add_box(bm, (side * 0.11, -0.12, 1.24), (0.075, 0.055, 0.36), mat="velvet",
                   rot=(0.08, side * 0.14, side * -0.18), bevel=0.012, segs=2)
    bm_add_ring(bm, (0, 0, 0.98), 0.172, 0.028, 0.052, segs=24, mat="gold")
    # Glowing Cyan Chronometer Lapel Pin & Wrist Glitch Rings
    bm_add_sphere(bm, (0.095, -0.165, 1.28), 0.026, segs=12, rings=8, mat="crystal_cyan")
    bm_add_ring(bm, (0.095, -0.165, 1.28), 0.038, 0.010, 0.010, segs=16, mat="gold", rot=(math.pi * 0.5, 0, 0))
    bm_add_ring(bm, (0.14, -0.33, 1.18), 0.068, 0.010, 0.012, segs=20, mat="crystal_cyan", rot=(0.5, 0.4, 0))

    # Full Voluminous Swept-Back Sculpted Hair Wrapping Cranium, Temples & Nape
    bm_add_lathe(bm, [(0.080, head_z0 + 0.07), (0.095, head_z0 + 0.13), (0.096, head_z0 + 0.185),
                      (0.082, head_z0 + 0.222), (0.042, head_z0 + 0.242)],
                 segs=20, center=(0, 0.016, 0), mat="hair", scale_xy=(0.94, 1.14), smooth=True)
    for k in range(-2, 3):
        bm_add_tube(bm, [(k * 0.028, -0.055, head_z0 + 0.205), (k * 0.032, 0.015, head_z0 + 0.232),
                         (k * 0.034, 0.095, head_z0 + 0.185), (k * 0.030, 0.095, head_z0 + 0.065)],
                    [0.020, 0.026, 0.028, 0.018], segs=8, mat="hair")

    # Detailed Holographic Astrolabe Data-Slate Projecting Glowing Rings in Left Hand!
    slate_c = Vector((0.06, -0.42, 1.22))
    bm_add_box(bm, slate_c, (0.26, 0.028, 0.32), mat="obsidian", rot=(-0.42, 0.14, 0.12), bevel=0.010, segs=1)
    bm_add_box(bm, slate_c + Vector((0, -0.014, 0.006)), (0.21, 0.012, 0.26), mat="fiber", rot=(-0.42, 0.14, 0.12))
    bm_add_ring(bm, slate_c + Vector((0, -0.06, 0.05)), 0.11, 0.010, 0.010, segs=24, mat="crystal_cyan", rot=(1.15, 0.14, 0.12))
    bm_add_ring(bm, slate_c + Vector((0, -0.09, 0.07)), 0.065, 0.008, 0.008, segs=20, mat="gold", rot=(1.15, 0.14, 0.12))


def build_npc_nozero_loop_citizen_b(bm):
    """F4-23: Node-Zero Loop Citizen B (0.95 x 1.75 x 0.95m, >=7.5k tris) — regal noblewoman in draped open velvet coat, gold shoulder capelet & monocle."""
    l_arm = [(0.18, 0.0, 1.36), (0.23, -0.06, 1.11), (0.17, -0.14, 0.89)]
    r_arm = [(-0.18, 0.0, 1.36), (-0.23, -0.15, 1.15), (-0.08, -0.33, 1.18)]
    s, head_z0 = _build_humanoid_core(
        bm, height=1.75, slim=0.92, feminine=True,
        mat_boots="obsidian", mat_pants="velvet", mat_torso="velvet",
        mat_skin="skin", mat_hair="hair", mat_trim="gold",
        l_arm_pts=l_arm, r_arm_pts=r_arm, visor_style="monocle"
    )

    # Flowing Draped Open-Front Aristocratic Velvet Overcoat Skirt (ZERO stiff cone!)
    _add_flowing_coat_panels(bm, z_top=1.04, z_bot=0.20, r_top=0.15, r_bot=0.33, open_half_deg=34.0, n_panels=11,
                             mat_main="velvet", mat_trim="gold", mat_accent="crystal_violet", back_flare=0.16)
    bm_add_ring(bm, (0, 0.0, 1.00), 0.155, 0.028, 0.048, segs=24, mat="gold")

    # Sculpted Asymmetric Layered Shoulder Mantle (flowing feathered velvet/gold pauldrons, NOT a rigid lampshade!)
    for side in (-1.0, 1.0):
        bm_add_blade_wing(bm, (side * 0.12, 0.04, 1.40), 0.34, 0.22, 0.04,
                          rot=(math.pi - 0.35, side * 0.42, side * 0.22), mat="obsidian", edge_mat="gold", curve=0.12)
        bm_add_blade_wing(bm, (side * 0.09, 0.03, 1.41), 0.20, 0.13, 0.028,
                          rot=(-0.18, side * 0.34, side * -0.42), mat="gold", edge_mat="velvet", curve=0.06)
    # Ornate Golden Chest Brooch Clasp
    bm_add_icosa_crystal(bm, (0, -0.135, 1.33), 0.028, subdiv=1, mat="crystal_violet")
    bm_add_ring(bm, (0, -0.132, 1.33), 0.044, 0.011, 0.011, segs=18, mat="gold", rot=(math.pi * 0.5, 0, 0))

    # Sculpted Voluminous Upswept Noble Hair + Side-Swept Locks + Golden Astrolabe Hair Diadem
    bm_add_lathe(bm, [(0.084, head_z0 + 0.09), (0.098, head_z0 + 0.15), (0.096, head_z0 + 0.205), (0.068, head_z0 + 0.244)],
                 segs=22, center=(0, 0.014, 0), mat="hair", scale_xy=(0.95, 1.12), smooth=True)
    bm_add_sphere(bm, (0, 0.092, head_z0 + 0.205), 0.064, segs=14, rings=10, mat="hair")
    bm_add_ring(bm, (0, 0.082, head_z0 + 0.205), 0.068, 0.015, 0.016, segs=18, mat="gold", rot=(0.95, 0, 0))
    for side in (-1.0, 1.0):
        bm_add_tube(bm, [(side * 0.045, -0.06, head_z0 + 0.20), (side * 0.084, -0.03, head_z0 + 0.12), (side * 0.074, 0.04, head_z0 + 0.03)],
                    [0.024, 0.028, 0.020], segs=8, mat="hair")

    # Ornate Illuminated Multi-Ring Gold & Crystal Pocket Astrolabe Chronometer Held in Right Hand
    astro_p = Vector((-0.06, -0.36, 1.20))
    bm_add_ring(bm, astro_p, 0.095, 0.016, 0.016, segs=24, mat="gold", rot=(0.45, 0.25, 0), teeth=12, tooth_len=0.011)
    bm_add_ring(bm, astro_p, 0.068, 0.012, 0.012, segs=20, mat="crystal_violet", rot=(-0.60, 0.55, 0))
    bm_add_icosa_crystal(bm, astro_p, 0.034, subdiv=2, mat="crystal_cyan")


# =============================================================================
# PART 3: MONUMENTAL ARCHITECTURE (13 MODELS — SHEET 2)
# =============================================================================
def build_spire_nozero_metronome_citadel(bm):
    """F4-05: Colossal Central Metronome Citadel (56 x 98 x 56m) — gothic-cybernetic spire + giant pendulum + concentric time rings."""
    # Stepped Octagonal Fortress Plinth (Z=0..12m)
    bm_add_stepped_plinth(bm, (0, 0, 0), 27.5, 11.5, tiers=4, segs=8, mat_main="marble", mat_trim="gold", mat_glow="crystal_cyan")

    # 8 Monumental Flying Gothic Buttresses Rising Around the Open Pendulum Sanctuary (Z=4..54m)
    for i in range(8):
        ang = 2.0 * math.pi * i / 8.0 + math.pi / 8.0
        ca, sa = math.cos(ang), math.sin(ang)
        # Outer tapered buttress pier
        bm_add_box(bm, (ca * 21.5, sa * 21.5, 18.0), (4.6, 5.8, 28.0), mat="obsidian", rot=(0, 0, ang), bevel=0.55, segs=2)
        bm_add_box(bm, (ca * 22.8, sa * 22.8, 18.0), (1.8, 1.4, 24.0), mat="fiber", rot=(0, 0, ang), bevel=0.2, segs=1)
        bm_add_crystal_spire(bm, (ca * 21.5, sa * 21.5, 31.5), (0, 0, 1), 8.5, 1.8, sides=6, mat="gold")
        # Sweeping curved flying arch rib into main spire shaft
        rib_pts = [
            (ca * 21.0, sa * 21.0, 22.0),
            (ca * 17.5, sa * 17.5, 34.0),
            (ca * 13.5, sa * 13.5, 45.0),
            (ca * 10.2, sa * 10.2, 54.0),
        ]
        bm_add_tube(bm, rib_pts, [2.2, 1.9, 1.6, 1.3], segs=8, mat="obsidian")
        bm_add_tube(bm, [(p[0] * 1.04, p[1] * 1.04, p[2] + 0.8) for p in rib_pts], [0.55, 0.5, 0.45, 0.4], segs=6, mat="gold")

    # 4 Tall Open Structural Cathedral Arches Framing the Central Suspended Pendulum Chamber (Z=11..66m)
    for i in range(4):
        ang = i * math.pi * 0.5
        ca, sa = math.cos(ang), math.sin(ang)
        # Corner megacolumns
        ang_c = ang + math.pi * 0.25
        cc, sc = math.cos(ang_c), math.sin(ang_c)
        bm_add_prism(bm, (cc * 11.8, sc * 11.8, 11.0), 3.4, 2.2, 56.0, segs=8, mat="obsidian", bevel=0.35)
        bm_add_prism(bm, (cc * 12.6, sc * 12.6, 12.0), 0.9, 0.6, 52.0, segs=6, mat="gold")
        bm_add_prism(bm, (cc * 11.0, sc * 11.0, 14.0), 0.55, 0.45, 46.0, segs=6, mat="crystal_cyan")
        # Pointed cathedral arch spanning between piers
        bm_add_gothic_arch(bm, (ca * 8.4, sa * 8.4, 0.0), 16.5, 36.0, 62.0, 3.0, 2.4, segs=16,
                           mat="obsidian", rot=(0, 0, ang + math.pi * 0.5), pointed=0.38, inner_glow_mat="crystal_violet")

    # Upper Gothic Belfry Crown & Soaring Needle Spire (Z=64..98m)
    crown_prof = [(11.5, 62.0), (13.0, 65.0), (9.8, 69.0), (7.5, 76.0), (4.6, 84.0), (1.8, 92.0), (0.3, 98.0)]
    bm_add_lathe(bm, crown_prof, segs=12, mat="obsidian", smooth=False)
    for i in range(8):
        ang = 2.0 * math.pi * i / 8.0
        ca, sa = math.cos(ang), math.sin(ang)
        bm_add_blade_wing(bm, (ca * 9.5, sa * 9.5, 64.0), 22.0, 3.2, 1.2, rot=(0, 0, ang), mat="gold", edge_mat="crystal_cyan", curve=-0.08)
    bm_add_crystal_spire(bm, (0, 0, 82.0), (0, 0, 1), 16.0, 2.6, sides=6, mat="crystal_cyan")

    # GIANT SUSPENDED GLOWING PENDULUM CORE INSIDE OPEN ARCHES (Z=20..60m)!
    bm_add_tube(bm, [(0, 0, 62.0), (0, -2.5, 44.0), (0, -5.2, 26.0)], [1.1, 0.85, 0.75], segs=12, mat="gold")
    bm_add_icosa_crystal(bm, (0, -5.2, 26.0), 5.6, subdiv=2, mat="crystal_cyan", scale=(0.9, 0.9, 1.55))
    bm_add_ring(bm, (0, -5.2, 26.0), 7.4, 0.9, 0.85, segs=36, mat="gold", rot=(math.pi * 0.5, 0, 0), teeth=18, tooth_len=0.55)
    bm_add_ring(bm, (0, -5.2, 26.0), 9.2, 0.55, 0.55, segs=40, mat="crystal_violet", rot=(math.pi * 0.5, 0.25, 0.15))

    # 3 COLOSSAL CONCENTRIC FLOATING TIME RINGS CIRCLING THE CITADEL (loading_no_zero.jpg homage!)
    bm_add_ring(bm, (0, 0, 56.0), 26.5, 1.8, 1.6, segs=64, mat="obsidian", rot=(0.24, -0.18, 0.0), teeth=32, tooth_len=0.8)
    bm_add_ring(bm, (0, 0, 56.0), 25.0, 0.65, 1.9, segs=64, mat="crystal_violet", rot=(0.24, -0.18, 0.0), bevel=False)
    bm_add_ring(bm, (0, 0, 68.0), 19.5, 1.4, 1.2, segs=56, mat="gold", rot=(-0.30, 0.22, 0.0), teeth=24, tooth_len=0.6)
    bm_add_ring(bm, (0, 0, 79.0), 13.0, 0.9, 0.85, segs=48, mat="crystal_cyan", rot=(0.18, 0.28, 0.0))


def build_monument_nozero_clock_11_00(bm):
    """F4-06: Monumental Clock-Obelisk Frozen at 11:00 (8.5 x 13.5 x 8.5m) — stepped plinth, double dial at 11:00, astrolabe crown."""
    # Stepped Circular Dark Marble & Gold Plinth (Z=0..2.1m)
    bm_add_stepped_plinth(bm, (0, 0, 0), 4.2, 2.0, tiers=3, segs=16, mat_main="marble", mat_trim="gold", mat_glow="crystal_cyan")

    # 4 Buttressed Corner Pylons Framing the Obelisk Body
    for i in range(4):
        ang = i * math.pi * 0.5 + math.pi * 0.25
        ca, sa = math.cos(ang), math.sin(ang)
        bm_add_box(bm, (ca * 2.55, sa * 2.55, 4.4), (0.95, 1.35, 5.2), mat="obsidian", rot=(0, 0, ang), bevel=0.12, segs=2)
        bm_add_crystal_spire(bm, (ca * 2.65, sa * 2.65, 6.8), (ca * 0.15, sa * 0.15, 0.98), 1.4, 0.28, sides=6, mat="crystal_violet")

    # Tall Beveled Obsidian-Gold Obelisk Tower Housing the Clock Dial (Z=2.0..10.2m)
    bm_add_box(bm, (0, 0, 5.8), (4.6, 2.3, 7.6), mat="obsidian", bevel=0.28, segs=2)
    bm_add_box(bm, (0, 0, 9.8), (3.6, 1.8, 1.2), mat="gold", bevel=0.18, segs=2)
    # Glowing vertical fiber panels along left/right flanks
    for side in (-1.0, 1.0):
        bm_add_box(bm, (side * 2.32, 0, 5.8), (0.18, 1.2, 6.2), mat="fiber", bevel=0.04, segs=1)

    # Double-Sided Recessed Illuminated Clock Dial Frozen Unmistakably at 11:00! (Front -Y & Back +Y)
    dial_z = 6.4
    dial_r = 2.05
    for fy in (-1.0, 1.0):
        cy = fy * 1.18
        # Recessed dark crystal dial face + ornate toothed brushed-gold outer bezel
        bm_add_prism(bm, (0, cy, dial_z), dial_r, dial_r * 0.96, 0.18, segs=32, mat="obsidian", rot=(math.pi * 0.5 * (-fy), 0, 0))
        bm_add_ring(bm, (0, cy + fy * 0.08, dial_z), dial_r, 0.26, 0.22, segs=48, mat="gold",
                    rot=(math.pi * 0.5, 0, 0), teeth=24, tooth_len=0.12)
        bm_add_ring(bm, (0, cy + fy * 0.10, dial_z), dial_r * 0.78, 0.08, 0.10, segs=36, mat="crystal_cyan",
                    rot=(math.pi * 0.5, 0, 0), bevel=False)
        # 12 Raised Gold / Cyan Hour Markers Around Dial
        for h in range(12):
            ang = 2.0 * math.pi * h / 12.0
            mx = math.sin(ang) * dial_r * 0.86
            mz = dial_z + math.cos(ang) * dial_r * 0.86
            is_card = (h % 3 == 0)
            bm_add_box(bm, (mx, cy + fy * 0.12, mz),
                       (0.14 if is_card else 0.08, 0.12, 0.34 if is_card else 0.20),
                       mat="crystal_cyan" if h in (0, 11) else "gold",
                       rot=(0, ang, 0), bevel=0.02, segs=1)
        # Sculpted Clock Hands Locked at 11:00!
        bm_add_clock_hands(bm, (0, cy + fy * 0.14, dial_z), dial_r * 0.92, mat_gold="gold", mat_glow="crystal_cyan",
                           facing_y=fy, hour_deg=-30.0, min_deg=0.0)

    # Floating Brass Gyroscopic Astrolabe Rings Around Crown Crystal Finial (Z=10.2..13.5m)
    top_c = (0, 0, 11.75)
    bm_add_icosa_crystal(bm, top_c, 0.72, subdiv=2, mat="crystal_white", scale=(0.8, 0.8, 1.85))
    bm_add_ring(bm, top_c, 1.75, 0.18, 0.14, segs=44, mat="gold", rot=(0.35, 0.25, 0.0), teeth=24, tooth_len=0.09)
    bm_add_ring(bm, top_c, 1.38, 0.14, 0.11, segs=36, mat="obsidian", rot=(-0.48, 0.42, 0.15))
    bm_add_ring(bm, top_c, 1.08, 0.08, 0.08, segs=32, mat="crystal_cyan", rot=(0.65, -0.52, 0.0))


def build_gate_nozero_metronome_phase(bm):
    """F4-07: Metronome Phase Barrier Gate [F] (14.0 x 10.5 x 4.0m, < 24m) — twin obsidian-gold pylons + hard-light clockwork seal."""
    # Twin Stepped Monumental Pylon Towers (X=+-5.4m, total width <= 14.0m)
    for side in (-1.0, 1.0):
        px = side * 5.45
        bm_add_stepped_plinth(bm, (px, 0, 0), 1.95, 1.1, tiers=2, segs=8, mat_main="marble", mat_trim="gold")
        # Curved tapered gothic pylon shaft
        p_pts = [(px, 0, 1.0), (px * 0.98, 0, 4.8), (px * 0.92, 0, 8.2), (px * 0.84, 0, 10.2)]
        bm_add_tube(bm, p_pts, [1.45, 1.25, 1.05, 0.65], segs=8, mat="obsidian", aspect=(1.0, 1.15))
        # Outer sweeping gothic fin & glowing fiber circuit channel
        bm_add_blade_wing(bm, (px + side * 0.85, 0, 2.2), 7.6, 1.5, 0.55,
                          rot=(0, side * -0.14, math.pi * 0.5), mat="obsidian", edge_mat="gold", curve=0.10)
        bm_add_box(bm, (px + side * 0.15, -1.18, 4.8), (0.72, 0.22, 6.8), mat="fiber", bevel=0.05, segs=1)
        bm_add_box(bm, (px + side * 0.15, 1.18, 4.8), (0.72, 0.22, 6.8), mat="fiber", bevel=0.05, segs=1)
        # Crown crystal beacon atop each pylon
        bm_add_crystal_spire(bm, (px * 0.84, 0, 10.0), (side * 0.12, 0, 0.99), 1.6, 0.42, sides=6, mat="crystal_cyan")

    # Sweeping Pointed Gothic-Cybernetic Overhead Keystone Arch
    bm_add_gothic_arch(bm, (0, 0, 0), 10.4, 6.2, 10.1, 2.4, 1.25, segs=22,
                       mat="obsidian", pointed=0.30, inner_glow_mat="crystal_cyan")
    bm_add_gothic_arch(bm, (0, 0, 0.45), 11.4, 6.4, 10.6, 1.5, 0.55, segs=22,
                       mat="gold", pointed=0.32)
    # Ornate Clockwork Keystone Crest at Apex
    bm_add_ring(bm, (0, 0, 9.6), 1.15, 0.20, 0.36, segs=32, mat="gold", rot=(math.pi * 0.5, 0, 0), teeth=16, tooth_len=0.12)
    bm_add_icosa_crystal(bm, (0, 0, 9.6), 0.52, subdiv=1, mat="crystal_white")

    # Interlocking Hard-Light Temporal Energy Barrier Lattice + Concentric Clockwork Seal Rings!
    seal_c = (0, 0, 4.7)
    bm_add_ring(bm, seal_c, 3.45, 0.22, 0.24, segs=48, mat="gold", rot=(math.pi * 0.5, 0, 0), teeth=28, tooth_len=0.14)
    bm_add_ring(bm, seal_c, 2.65, 0.16, 0.18, segs=44, mat="crystal_violet", rot=(math.pi * 0.5, 0, 0))
    bm_add_ring(bm, seal_c, 1.80, 0.15, 0.18, segs=36, mat="gold", rot=(math.pi * 0.5, 0, 0), teeth=16, tooth_len=0.10)
    bm_add_ring(bm, seal_c, 1.05, 0.10, 0.14, segs=32, mat="crystal_cyan", rot=(math.pi * 0.5, 0, 0))
    bm_add_icosa_crystal(bm, seal_c, 0.58, subdiv=2, mat="crystal_white", scale=(1.0, 0.45, 1.35))
    # 8 Radial Hard-Light Energy Ribs Linking Seal to Pylons + Horizontal Energy Barrier Bars
    for k in range(8):
        ang = 2.0 * math.pi * k / 8.0
        p0 = Vector((math.cos(ang) * 0.9, 0, seal_c[2] + math.sin(ang) * 0.9))
        p1 = Vector((math.cos(ang) * 4.35, 0, min(8.8, max(0.6, seal_c[2] + math.sin(ang) * 4.35))))
        bm_add_tube(bm, [p0, p1], [0.09, 0.065], segs=6, mat="crystal_cyan" if k % 2 == 0 else "crystal_violet")
    for hz in (1.4, 2.6, 6.8):
        bm_add_tube(bm, [(-4.4, 0, hz), (4.4, 0, hz)], 0.07, segs=6, mat="crystal_violet")


def build_obelisk_nozero_chrono_pylon(bm):
    """F4-08: Floating Chrono-Pylon Obelisk (7.5 x 22.0 x 7.5m) — faceted obsidian-gold cage suspending levitating cyan spire."""
    bm_add_stepped_plinth(bm, (0, 0, 0), 3.65, 2.6, tiers=3, segs=8, mat_main="marble", mat_trim="gold", mat_glow="crystal_cyan")

    # 4 Soaring Tapered Obsidian-Gold Outer Cage Ribs Leaving Hollow Core Open
    for i in range(4):
        ang = i * math.pi * 0.5 + math.pi * 0.25
        ca, sa = math.cos(ang), math.sin(ang)
        pts = [
            (ca * 2.85, sa * 2.85, 2.2),
            (ca * 2.35, sa * 2.35, 8.5),
            (ca * 1.65, sa * 1.65, 15.5),
            (ca * 0.95, sa * 0.95, 20.6),
        ]
        bm_add_tube(bm, pts, [0.78, 0.62, 0.45, 0.24], segs=6, mat="obsidian")
        # Gold inlay spine & inner glowing energy rail
        bm_add_tube(bm, [(p[0] * 1.12, p[1] * 1.12, p[2]) for p in pts], [0.22, 0.18, 0.14, 0.09], segs=6, mat="gold")
        bm_add_tube(bm, [(p[0] * 0.78, p[1] * 0.78, p[2]) for p in pts[1:]], [0.12, 0.10, 0.08], segs=6, mat="crystal_cyan")

    # Segmented Levitating Glowing Cyan Crystal Spire Suspended Along Hollow Axis!
    bm_add_crystal_spire(bm, (0, 0, 3.6), (0, 0, 1), 6.2, 0.98, sides=6, mat="crystal_cyan")
    bm_add_crystal_spire(bm, (0, 0, 10.6), (0, 0, 1), 5.6, 0.85, sides=6, mat="crystal_white")
    bm_add_crystal_spire(bm, (0, 0, 16.8), (0, 0, 1), 5.2, 0.65, sides=6, mat="crystal_cyan")
    # Downward crystal tail suspended over plinth
    bm_add_crystal_spire(bm, (0, 0, 5.4), (0, 0, -1), 2.2, 0.72, sides=6, mat="crystal_violet")

    # 3 Hovering Brushed-Gold Containment Rings Around the Floating Spire
    for rz, rr, tilt in [(6.4, 2.55, (0.16, 0.10, 0)), (12.6, 2.05, (-0.18, 0.14, 0)), (17.6, 1.45, (0.14, -0.18, 0))]:
        bm_add_ring(bm, (0, 0, rz), rr, 0.24, 0.22, segs=32, mat="gold", rot=tilt, teeth=12, tooth_len=0.10)
        bm_add_ring(bm, (0, 0, rz), rr * 0.86, 0.08, 0.10, segs=28, mat="crystal_violet", rot=tilt, bevel=False)


def build_rotunda_nozero_mirror_hall(bm):
    """F4-09: Mirror Hall Stained-Glass Rotunda Dome (38 x 34 x 38m) — 12 gothic bays + geodesic gold-ribbed violet dome."""
    bm_add_stepped_plinth(bm, (0, 0, 0), 18.8, 2.6, tiers=3, segs=24, mat_main="marble", mat_trim="gold", mat_glow="crystal_cyan")

    # 12 Buttressed Obsidian-Gold Piers Framing Recessed Luminous Violet Stained-Glass Bays (Z=2.4..16.5m)
    r_col = 16.4
    for i in range(12):
        ang = 2.0 * math.pi * i / 12.0
        ca, sa = math.cos(ang), math.sin(ang)
        bm_add_box(bm, (ca * r_col, sa * r_col, 9.5), (2.2, 3.0, 14.2), mat="obsidian", rot=(0, 0, ang), bevel=0.28, segs=2)
        bm_add_box(bm, (ca * (r_col + 1.3), sa * (r_col + 1.3), 7.5), (1.4, 1.2, 10.2), mat="gold", rot=(0, 0, ang), bevel=0.15, segs=1)
        bm_add_crystal_spire(bm, (ca * (r_col + 0.5), sa * (r_col + 0.5), 16.4), (0, 0, 1), 3.6, 0.65, sides=6, mat="crystal_cyan")

        # Recessed Stained-Glass Bay + Gothic Arch Between Adjacent Piers
        ang_mid = ang + math.pi / 12.0
        cm, sm = math.cos(ang_mid), math.sin(ang_mid)
        if i != 9:  # Leave front (-Y) bay open as grand portico entrance!
            bm_add_box(bm, (cm * (r_col - 0.8), sm * (r_col - 0.8), 9.2), (0.65, 6.2, 12.2),
                       mat="crystal_violet" if i % 2 == 0 else "crystal", rot=(0, 0, ang_mid))
            # Gold window mullions
            for moff in (-1.6, 0.0, 1.6):
                px = cm * (r_col - 0.45) - sm * moff
                py = sm * (r_col - 0.45) + cm * moff
                bm_add_box(bm, (px, py, 9.2), (0.35, 0.28, 12.2), mat="gold", rot=(0, 0, ang_mid))

    # Grand Arched Entrance Portico Facing -Y
    bm_add_gothic_arch(bm, (0, -17.4, 0.0), 10.4, 7.5, 14.8, 3.2, 1.5, segs=18, mat="obsidian", pointed=0.30, inner_glow_mat="crystal_cyan")
    bm_add_gothic_arch(bm, (0, -17.8, 0.4), 11.4, 7.6, 15.6, 1.2, 0.65, segs=18, mat="gold", pointed=0.32)

    # Ornate Glowing Cyan Cornice Ring Drum (Z=16.0..18.6m)
    bm_add_prism(bm, (0, 0, 15.8), 16.8, 16.2, 2.8, segs=24, mat="obsidian", bevel=0.25)
    bm_add_ring(bm, (0, 0, 17.4), 16.9, 0.9, 0.7, segs=48, mat="gold", teeth=36, tooth_len=0.35)
    bm_add_ring(bm, (0, 0, 16.4), 16.7, 0.45, 0.55, segs=48, mat="crystal_cyan", bevel=False)

    # Soaring Geodesic Violet-Crystal Dome + 12 Sweeping Gold Meridian Ribs (Z=18.2..30.0m)
    dome_prof = []
    for k in range(10):
        t = k / 9.0
        ang = t * math.pi * 0.47
        dome_prof.append((15.4 * math.cos(ang), 18.2 + 11.8 * math.sin(ang)))
    bm_add_lathe(bm, dome_prof, segs=24, mat="crystal_violet", smooth=False)
    # 12 Brushed-Gold Meridian Ribs + Concentric Dome Latitude Rings
    for i in range(12):
        ang = 2.0 * math.pi * i / 12.0
        ca, sa = math.cos(ang), math.sin(ang)
        pts = [(ca * (15.75 * math.cos(t * math.pi * 0.47)), sa * (15.75 * math.cos(t * math.pi * 0.47)),
                18.2 + 12.0 * math.sin(t * math.pi * 0.47)) for t in np.linspace(0, 1, 9)]
        bm_add_tube(bm, pts, 0.48, segs=6, mat="gold")
    for lat_t in (0.32, 0.64, 0.88):
        r_lat = 15.75 * math.cos(lat_t * math.pi * 0.47)
        z_lat = 18.2 + 12.0 * math.sin(lat_t * math.pi * 0.47)
        bm_add_ring(bm, (0, 0, z_lat), r_lat, 0.45, 0.42, segs=36, mat="obsidian" if lat_t < 0.7 else "gold")

    # Crowning Crystal Lantern Cupola & Finial Spire (Z=29.5..34.0m)
    bm_add_prism(bm, (0, 0, 29.4), 3.4, 2.8, 2.4, segs=12, mat="gold")
    bm_add_crystal_spire(bm, (0, 0, 30.8), (0, 0, 1), 3.4, 1.35, sides=6, mat="crystal_cyan")


def build_bastion_nozero_server_cathedral(bm):
    """F4-10: Quantum Server Cathedral Bastion (40 x 34 x 36m) — cooling fins, server-rack galleries, catenary fiber conduits, gold trusses."""
    # Stepped Fortress Platform (Z=0..2.6m)
    bm_add_box(bm, (0, 0, 1.3), (38.0, 34.0, 2.6), mat="marble", bevel=0.5, segs=2)
    bm_add_box(bm, (0, 0, 2.5), (36.5, 32.5, 0.5), mat="gold", bevel=0.12, segs=1)

    # Central Cavernous Cathedral Nave Core + Glowing Server Rack Facade Bays (Z=2.6..25.5m)
    bm_add_box(bm, (0, 0, 14.0), (26.0, 28.0, 22.8), mat="obsidian", bevel=0.6, segs=2)
    # Recessed High-Density Server-Rack Facade Galleries Along Both Sides & Front!
    for side in (-1.0, 1.0):
        bm_add_box(bm, (side * 13.1, 0, 13.8), (0.8, 22.0, 18.5), mat="server")
        # 6 Massive Angled Brutalist-Gothic Cooling Buttress Fins Per Side
        for fy in (-10.5, -6.3, -2.1, 2.1, 6.3, 10.5):
            bm_add_box(bm, (side * 15.6, fy, 12.2), (5.2, 1.4, 19.5), mat="obsidian", rot=(0, side * 0.14, 0), bevel=0.22, segs=2)
            bm_add_box(bm, (side * 17.5, fy, 11.0), (0.8, 0.85, 16.0), mat="fiber", rot=(0, side * 0.14, 0))
            bm_add_box(bm, (side * 15.0, fy, 22.2), (4.2, 1.0, 1.2), mat="gold", rot=(0, side * 0.25, 0), bevel=0.14, segs=1)

    # Twin Towering Frontal Data-Pylon Towers Flanking a Gothic Cathedral Entrance Portal (-Y)
    for side in (-1.0, 1.0):
        tx = side * 12.6
        bm_add_box(bm, (tx, -13.2, 16.5), (6.4, 6.4, 28.0), mat="obsidian", bevel=0.45, segs=2)
        bm_add_box(bm, (tx, -16.4, 15.5), (3.8, 0.6, 22.0), mat="server")
        bm_add_box(bm, (tx, -13.2, 30.8), (5.0, 5.0, 1.6), mat="gold", bevel=0.25, segs=1)
        bm_add_crystal_spire(bm, (tx, -13.2, 31.4), (0, 0, 1), 3.6, 1.15, sides=6, mat="crystal_cyan")
    # Grand Gothic Entrance Arch + Glowing Cyan Conduit Galleries
    bm_add_gothic_arch(bm, (0, -14.8, 2.2), 14.0, 9.5, 19.5, 3.6, 1.9, segs=18, mat="obsidian", pointed=0.35, inner_glow_mat="crystal_cyan")
    bm_add_box(bm, (0, -14.2, 11.2), (10.5, 0.8, 16.5), mat="fiber")
    # Sweeping Catenary Fiber-Optic Conduit Bundles Hanging Between Twin Frontal Pylons!
    for cz, sag, mat_c in [(24.5, 2.8, "crystal_cyan"), (22.0, 3.4, "crystal_violet"), (19.5, 2.6, "gold")]:
        c_pts = [(-10.5 + 21.0 * t, -15.6 - 0.8 * math.sin(t * math.pi), cz - sag * math.sin(t * math.pi)) for t in np.linspace(0, 1, 12)]
        bm_add_tube(bm, c_pts, 0.34, segs=8, mat=mat_c)

    # Vaulted Smoked-Glass Skylight Nave Roof + Brushed-Gold Anunnaki Trusses (Z=25..34m)
    bm_add_prism(bm, (0, 0, 25.0), 12.5, 2.5, 7.6, segs=4, mat="crystal", rot=(0, 0, math.pi * 0.25))
    for ty in (-11.0, -5.5, 0.0, 5.5, 11.0):
        bm_add_gothic_arch(bm, (0, ty, 24.5), 24.0, 0.5, 8.8, 1.4, 1.1, segs=14, mat="gold", pointed=0.38, inner_glow_mat="crystal_cyan")
    # Ridge Crown Spine
    bm_add_box(bm, (0, 0, 33.0), (1.8, 26.0, 1.6), mat="gold", bevel=0.2, segs=1)


def build_tower_nozero_obsidian_needle(bm):
    """F4-11: Razor-Sharp Obsidian & Mirrored-Glass Needle Skyscraper (27 x 68 x 27m) — 4 setback tiers, neon data spines, twin crown."""
    bm_add_stepped_plinth(bm, (0, 0, 0), 13.2, 4.5, tiers=3, segs=8, mat_main="marble", mat_trim="gold")

    # 4 Dramatic Tapering Geometric Setback Tiers (Z=4.2..58m)
    tiers = [
        (4.2, 18.0, 11.2, 9.2),
        (21.5, 16.0, 8.8, 6.8),
        (36.8, 13.5, 6.4, 4.4),
        (49.5, 10.5, 4.0, 1.8),
    ]
    for z0, h, r0, r1 in tiers:
        bm_add_prism(bm, (0, 0, z0), r0, r1, h, segs=8, mat="obsidian", bevel=0.38)
        # Cantilevered Sky-Ring Balconies & Gold Collar Flanges at Each Setback
        bm_add_ring(bm, (0, 0, z0 + h * 0.96), r1 * 1.16, 0.95, 0.65, segs=24, mat="gold")
        bm_add_ring(bm, (0, 0, z0 + h * 0.92), r1 * 1.12, 0.35, 0.45, segs=24, mat="crystal_cyan", bevel=False)

    # 4 Cardinal Sweeping Blade-Buttress Curtain Fins + Vertical Glowing Cyan/Violet Data Lines
    for i in range(4):
        ang = i * math.pi * 0.5
        ca, sa = math.cos(ang), math.sin(ang)
        pts = [(ca * 11.5, sa * 11.5, 4.0), (ca * 9.0, sa * 9.0, 22.0), (ca * 6.2, sa * 6.2, 38.0), (ca * 3.0, sa * 3.0, 56.0)]
        bm_add_tube(bm, pts, [2.2, 1.7, 1.2, 0.6], segs=6, mat="obsidian")
        bm_add_tube(bm, [(p[0] * 1.12, p[1] * 1.12, p[2]) for p in pts], [0.48, 0.40, 0.32, 0.22], segs=6,
                    mat="crystal_cyan" if i % 2 == 0 else "crystal_violet")
        bm_add_tube(bm, [(p[0] * 1.04, p[1] * 1.04, p[2]) for p in pts], [0.75, 0.55, 0.40, 0.25], segs=6, mat="fiber")

    # Twin-Pronged Gold & Crystal Crown Needle Antenna (Z=58..68m)
    for side in (-1.0, 1.0):
        bm_add_blade_wing(bm, (side * 1.2, 0, 56.5), 11.5, 2.0, 0.65, rot=(0, side * -0.06, 0), mat="gold", edge_mat="crystal_cyan", curve=0.04)
    bm_add_crystal_spire(bm, (0, 0, 58.5), (0, 0, 1), 9.5, 1.2, sides=6, mat="crystal_white")


def build_arch_nozero_bridge_span(bm):
    """F4-12: Vaulted Optic-Fiber Bridge Arch (19 x 12 x 4.3m) — open pass-through beneath, glowing inner fiber ribs, crystal keystone."""
    # Buttressed Twin Anchor Piers (X=+-8.2m, clear opening ~13.6m wide!)
    for side in (-1.0, 1.0):
        px = side * 8.1
        bm_add_stepped_plinth(bm, (px, 0, 0), 2.1, 1.0, tiers=2, segs=8, mat_main="marble", mat_trim="gold")
        bm_add_box(bm, (px, 0, 3.6), (2.4, 3.8, 5.4), mat="obsidian", bevel=0.25, segs=2)
        bm_add_box(bm, (px + side * 1.2, 0, 3.6), (0.45, 2.4, 4.4), mat="fiber", bevel=0.06, segs=1)
        bm_add_box(bm, (px, 0, 6.4), (2.7, 4.1, 0.55), mat="gold", bevel=0.10, segs=1)

    # Double-Ribbed Pointed Gothic Vaulted Arch Spanning 16.5m Cleanly Overhead
    bm_add_gothic_arch(bm, (0, -1.05, 0.0), 16.4, 5.6, 10.6, 1.5, 1.15, segs=24, mat="obsidian", pointed=0.26, inner_glow_mat="crystal_cyan")
    bm_add_gothic_arch(bm, (0, 1.05, 0.0), 16.4, 5.6, 10.6, 1.5, 1.15, segs=24, mat="obsidian", pointed=0.26, inner_glow_mat="crystal_cyan")
    # Upper Gold Truss Arch + Cross-Bracing Vault Ribs
    bm_add_gothic_arch(bm, (0, 0, 0.65), 17.6, 5.8, 11.4, 0.9, 0.52, segs=24, mat="gold", pointed=0.28)
    for u in np.linspace(-0.78, 0.78, 9):
        au = abs(u)
        ang = (1.0 - au) * math.pi * 0.5
        x = u * 8.2
        z = 5.6 + 5.0 * (0.74 * math.sin(ang) + 0.26 * math.pow(max(0.0, 1.0 - au), 0.78))
        bm_add_box(bm, (x, 0, z + 0.15), (0.55, 3.2, 0.45), mat="gold" if abs(u) < 0.05 else "obsidian", bevel=0.06, segs=1)

    # Radiant Crystalline Keystone Crest at Apex
    bm_add_ring(bm, (0, 0, 10.8), 1.15, 0.20, 0.38, segs=28, mat="gold", rot=(math.pi * 0.5, 0, 0), teeth=14, tooth_len=0.10)
    bm_add_icosa_crystal(bm, (0, 0, 10.8), 0.62, subdiv=2, mat="crystal_cyan", scale=(1.0, 0.65, 1.45))


def build_mirror_nozero_prism_pillar(bm):
    """F4-13: Faceted Mirror-Prism Avenue Pillar (3.8 x 11.5 x 3.8m) — fluted marble base, twisted prism shaft, floating shard crown."""
    bm_add_stepped_plinth(bm, (0, 0, 0), 1.85, 1.4, tiers=3, segs=8, mat_main="marble", mat_trim="gold")
    # Fluted Obsidian Lower Column Transitioning into Twisted Faceted Prism Crystal Shaft
    bm_add_prism(bm, (0, 0, 1.35), 1.25, 0.98, 2.6, segs=12, mat="obsidian", bevel=0.12)
    shaft_prof = [(0.92, 3.8), (0.86, 5.4), (0.82, 7.2), (0.88, 9.0), (0.76, 9.6)]
    bm_add_lathe(bm, shaft_prof, segs=8, mat="crystal", twist=math.pi * 0.25, smooth=False)
    # 4 Vertical Brushed-Gold & Obsidian Corner Fluting Fins Embracing Prism Shaft
    for i in range(4):
        ang = i * math.pi * 0.5
        ca, sa = math.cos(ang), math.sin(ang)
        bm_add_box(bm, (ca * 0.95, sa * 0.95, 5.8), (0.34, 0.48, 7.8), mat="obsidian", rot=(0, 0, ang), bevel=0.06, segs=1)
        bm_add_box(bm, (ca * 1.12, sa * 1.12, 5.8), (0.14, 0.16, 7.4), mat="crystal_cyan", rot=(0, 0, ang))
    # 3 Ornate Gold Collar Rings
    for rz, rr in [(3.85, 1.12), (6.5, 1.05), (9.2, 1.10)]:
        bm_add_ring(bm, (0, 0, rz), rr, 0.18, 0.22, segs=24, mat="gold", teeth=12, tooth_len=0.07)
    # Split Gothic Crown Prongs Cradling Levitating Crystal Finial (Z=9.4..11.5m)
    for i in range(4):
        ang = i * math.pi * 0.5 + math.pi * 0.25
        ca, sa = math.cos(ang), math.sin(ang)
        bm_add_blade_wing(bm, (ca * 0.72, sa * 0.72, 9.2), 2.1, 0.46, 0.18, rot=(0.14 * sa, -0.14 * ca, ang), mat="gold", edge_mat="obsidian", curve=-0.10)
    bm_add_icosa_crystal(bm, (0, 0, 10.65), 0.55, subdiv=1, mat="crystal_white", scale=(0.8, 0.8, 1.65))


def build_arch_nozero_reflection_portal(bm):
    """F4-14: Avenue of Reflections Portal Arch (14.0 x 11.0 x 3.8m) — twin prism pilasters + crescent clockwork arch."""
    for side in (-1.0, 1.0):
        px = side * 5.6
        bm_add_stepped_plinth(bm, (px, 0, 0), 1.65, 1.1, tiers=2, segs=8, mat_main="marble", mat_trim="gold")
        bm_add_prism(bm, (px, 0, 1.05), 1.18, 0.96, 6.2, segs=8, mat="obsidian", bevel=0.14)
        bm_add_prism(bm, (px - side * 0.72, 0, 1.4), 0.36, 0.30, 5.5, segs=6, mat="crystal_violet")
        bm_add_ring(bm, (px, 0, 4.2), 1.24, 0.18, 0.22, segs=20, mat="gold")
        bm_add_crystal_spire(bm, (px, 0, 7.2), (side * 0.15, 0, 0.98), 2.2, 0.46, sides=6, mat="crystal_cyan")

    # Sweeping Crescent Clockwork-and-Crystal Portal Arch
    bm_add_gothic_arch(bm, (0, 0, 0), 11.2, 6.4, 10.4, 2.2, 1.05, segs=24, mat="obsidian", pointed=0.18, inner_glow_mat="crystal_cyan")
    bm_add_gothic_arch(bm, (0, 0, 0.55), 12.2, 6.6, 11.0, 1.2, 0.48, segs=24, mat="gold", pointed=0.22)
    # Radiating Refracting Prism Shards & Crescent Halo Crown
    bm_add_ring(bm, (0, 0, 9.6), 1.45, 0.18, 0.22, segs=36, mat="gold", rot=(math.pi * 0.5, 0, 0), teeth=18, tooth_len=0.10)
    for k in range(-3, 4):
        ang = k * 0.32
        bm_add_crystal_spire(bm, (math.sin(ang) * 1.2, 0, 9.6 + math.cos(ang) * 0.7),
                             (math.sin(ang), 0, math.cos(ang)), 1.55 if k == 0 else 1.1, 0.22, sides=6,
                             mat="crystal_white" if k == 0 else "crystal_violet")


def build_arch_nozero_pendulum_niche(bm):
    """F4-15: Ceremonial Arena Alcove Niche (7.5 x 10.5 x 5.0m) — curved obsidian-gold ribs + faceted violet harmonic crystal panel."""
    # Semicircular Stepped Plinth Base
    bm_add_stepped_plinth(bm, (0, 0, 0), 3.65, 1.15, tiers=3, segs=16, mat_main="marble", mat_trim="gold")

    # 5 Curved Gothic Alcove Ribs Sweeping Around the Rear (+Y) and Arching Over Into a Half-Dome Hood!
    for i in range(5):
        ang = -math.pi * 0.42 + (math.pi * 0.84) * (i / 4.0)
        ca, sa = math.sin(ang), math.cos(ang)  # rear is +Y!
        rib_pts = [
            (ca * 3.25, sa * 2.35, 1.0),
            (ca * 3.15, sa * 2.25, 5.8),
            (ca * 2.45, sa * 1.75, 8.2),
            (ca * 1.15, sa * 0.80, 9.7),
            (0.0, 0.10, 10.25),
        ]
        bm_add_tube(bm, rib_pts, [0.58, 0.52, 0.44, 0.36, 0.28], segs=8, mat="obsidian")
        bm_add_tube(bm, [(p[0] * 0.90, p[1] * 0.90, p[2] - 0.15) for p in rib_pts[:4]], [0.18, 0.16, 0.14, 0.12], segs=6, mat="gold")

    # Recessed Faceted Translucent Violet Crystal Backing Panel + Gold Harmonic Wave Bars
    for i in range(4):
        ang0 = -math.pi * 0.38 + (math.pi * 0.76) * ((i + 0.5) / 4.0)
        bm_add_box(bm, (math.sin(ang0) * 2.85, math.cos(ang0) * 2.05, 4.9), (1.75, 0.35, 7.2),
                   mat="crystal_violet", rot=(0, 0, -ang0), bevel=0.06, segs=1)
    for wz in (2.8, 4.4, 6.0, 7.4):
        w_pts = [(math.sin(a) * 2.55, math.cos(a) * 1.82, wz + 0.28 * math.sin(a * 4.0)) for a in np.linspace(-1.2, 1.2, 14)]
        bm_add_tube(bm, w_pts, 0.12, segs=6, mat="gold")
    # Front Framing Gothic Portal Arch & Crown Finial
    bm_add_gothic_arch(bm, (0, -0.35, 0.0), 6.5, 5.8, 10.2, 1.1, 0.72, segs=18, mat="gold", pointed=0.35, inner_glow_mat="crystal_cyan")
    bm_add_crystal_spire(bm, (0, 0.15, 9.8), (0, 0, 1), 1.4, 0.38, sides=6, mat="crystal_cyan")


def build_arch_nozero_mirror_frame(bm):
    """F4-16: Ornate Vertical Stained-Glass Mirror Frame (10.0 x 9.5 x 3.2m) — obsidian-gold filigree holding swirling mirror surface."""
    bm_add_box(bm, (0, 0, 0.55), (9.6, 3.0, 1.1), mat="marble", bevel=0.18, segs=2)
    bm_add_box(bm, (0, 0, 1.15), (9.1, 2.5, 0.28), mat="gold", bevel=0.06, segs=1)
    # Twin Ornate Sculpted Frame Pillars + Pointed Gothic Mirror Surround
    for side in (-1.0, 1.0):
        bm_add_box(bm, (side * 4.15, 0, 4.7), (1.35, 2.0, 7.0), mat="obsidian", bevel=0.22, segs=2)
        bm_add_box(bm, (side * 4.55, 0, 4.7), (0.35, 1.1, 6.4), mat="gold", bevel=0.06, segs=1)
        bm_add_crystal_spire(bm, (side * 4.15, 0, 8.1), (0, 0, 1), 1.4, 0.34, sides=6, mat="crystal_cyan")
    bm_add_gothic_arch(bm, (0, 0, 0.0), 8.4, 5.4, 9.2, 2.0, 0.95, segs=20, mat="obsidian", pointed=0.32, inner_glow_mat="gold")

    # Recessed Deep Swirling Violet-Indigo Faceted Mirror Pane + Frozen Concentric Ripple Rings!
    bm_add_box(bm, (0, 0, 4.65), (7.2, 0.42, 6.8), mat="crystal_violet", bevel=0.06, segs=1)
    for rr, mat_r in [(2.65, "crystal"), (1.95, "crystal_cyan"), (1.25, "gold"), (0.65, "crystal_white")]:
        bm_add_ring(bm, (0, -0.25, 4.85), rr, 0.10, 0.14, segs=36, mat=mat_r, rot=(math.pi * 0.5, 0, 0))
        bm_add_ring(bm, (0, 0.25, 4.85), rr, 0.10, 0.14, segs=36, mat=mat_r, rot=(math.pi * 0.5, 0, 0))


def build_pedestal_nozero_prism_ring(bm):
    """F4-17: Ceremonial Hexagonal Prism-Ring Pedestal (3.2 x 4.5 x 3.2m) — stepped pedestal + twin counter-angled hovering rings."""
    bm_add_stepped_plinth(bm, (0, 0, 0), 1.55, 1.35, tiers=3, segs=6, mat_main="marble", mat_trim="gold", mat_glow="crystal_cyan")
    # Sculpted Hourglass Hexagonal Obsidian Pedestal Body + 6 Gold Corner Fins
    bm_add_lathe(bm, [(1.05, 1.3), (0.78, 1.85), (0.86, 2.35), (1.12, 2.65)], segs=6, mat="obsidian", smooth=False)
    for i in range(6):
        ang = 2.0 * math.pi * i / 6.0
        ca, sa = math.cos(ang), math.sin(ang)
        bm_add_blade_wing(bm, (ca * 0.92, sa * 0.92, 1.15), 1.75, 0.36, 0.12, rot=(0, 0, ang), mat="gold", edge_mat="crystal_cyan", curve=-0.08)
    # Twin Counter-Angled Hovering Brass & Cyan-Crystal Prism Rings Orbiting Central Crystal Diamond!
    core_c = (0, 0, 3.55)
    bm_add_icosa_crystal(bm, core_c, 0.42, subdiv=2, mat="crystal_white", scale=(0.88, 0.88, 1.35))
    bm_add_ring(bm, core_c, 1.05, 0.13, 0.11, segs=36, mat="gold", rot=(0.55, 0.38, 0.0), teeth=16, tooth_len=0.06)
    bm_add_ring(bm, core_c, 0.80, 0.09, 0.09, segs=32, mat="crystal_cyan", rot=(-0.62, 0.48, 0.25))


# =============================================================================
# PART 4: TECH & INTERACTIVE PUZZLE STATIONS (10 MODELS — SHEET 3)
# =============================================================================
def build_tower_nozero_freq_low(bm):
    """F4-19: Low-Frequency (Bass 1/3) Resonance Tower [F] (3.0 x 5.2 x 3.0m) — heavy wide octagonal bass baffles + deep violet coils."""
    bm_add_stepped_plinth(bm, (0, 0, 0), 1.48, 0.72, tiers=3, segs=8, mat_main="marble", mat_trim="gold", mat_glow="crystal_violet")
    # Heavy Broad Octagonal Obsidian-Titanium Core Chassis
    bm_add_prism(bm, (0, 0, 0.68), 1.05, 0.88, 3.65, segs=8, mat="obsidian", bevel=0.10)
    # 3 Massive Wide Horizontal Sub-Harmonic Bass Acoustic Resonance Baffle Plates
    for bz, br in [(1.35, 1.44), (2.25, 1.34), (3.15, 1.22)]:
        bm_add_prism(bm, (0, 0, bz), br, br * 0.92, 0.24, segs=8, mat="obsidian", bevel=0.05)
        bm_add_ring(bm, (0, 0, bz + 0.22), br * 0.94, 0.12, 0.14, segs=24, mat="gold", teeth=12, tooth_len=0.05)
        # Thick Glowing Deep-Violet Indigo Crystal Bass Coils Vibrating Between Baffles!
        bm_add_ring(bm, (0, 0, bz + 0.50), br * 0.78, 0.18, 0.24, segs=28, mat="crystal_violet")
    # 4 Heavy Vertical Gold Acoustic Clamp Struts + Prominent Frontal Tuning Dial Wheel
    for i in range(4):
        ang = i * math.pi * 0.5 + math.pi * 0.25
        ca, sa = math.cos(ang), math.sin(ang)
        bm_add_box(bm, (ca * 1.18, sa * 1.18, 2.35), (0.28, 0.34, 3.4), mat="gold", rot=(0, 0, ang), bevel=0.04, segs=1)
    # Frontal Anunnaki Gold Tuning Dial Wheel (-Y)
    bm_add_ring(bm, (0, -1.06, 1.80), 0.42, 0.08, 0.10, segs=24, mat="gold", rot=(math.pi * 0.5, 0, 0), teeth=12, tooth_len=0.05)
    bm_add_icosa_crystal(bm, (0, -1.06, 1.80), 0.18, subdiv=1, mat="crystal_violet")
    # Resonant Deep-Bass Dome Bell Crown & Heavy Violet Resonator Crystal (Z=4.2..5.2m)
    bm_add_lathe(bm, [(0.92, 4.18), (1.10, 4.38), (0.86, 4.72), (0.48, 4.92)], segs=12, mat="obsidian", smooth=False)
    bm_add_icosa_crystal(bm, (0, 0, 4.98), 0.44, subdiv=2, mat="crystal_violet", scale=(1.1, 1.1, 0.95))


def build_tower_nozero_freq_mid(bm):
    """F4-20: Mid-Frequency (2/3) Resonance Tower [F] (3.0 x 5.2 x 3.0m) — sleek column, 3 angled prism lenses, turquoise harmonic rings."""
    bm_add_stepped_plinth(bm, (0, 0, 0), 1.38, 0.65, tiers=3, segs=8, mat_main="marble", mat_trim="gold", mat_glow="crystal_cyan")
    # Sleek Fluted Obsidian & Gold Column with Hollow Central Prism Window
    bm_add_prism(bm, (0, 0, 0.62), 0.72, 0.56, 1.45, segs=12, mat="obsidian", bevel=0.07)
    for i in range(3):
        ang = 2.0 * math.pi * i / 3.0
        ca, sa = math.cos(ang), math.sin(ang)
        bm_add_tube(bm, [(ca * 0.62, sa * 0.62, 1.8), (ca * 0.68, sa * 0.68, 3.2), (ca * 0.48, sa * 0.48, 4.55)],
                    [0.18, 0.15, 0.12], segs=8, mat="obsidian")
        bm_add_tube(bm, [(ca * 0.72, sa * 0.72, 1.9), (ca * 0.78, sa * 0.78, 3.2), (ca * 0.56, sa * 0.56, 4.5)],
                    [0.06, 0.06, 0.05], segs=6, mat="gold")
        # 3 Mid-Mounted Rotating Angled Mirror-Prism Lenses on Articulated Brass Gimbal Arms!
        lx, ly, lz = ca * 1.12, sa * 1.12, 2.75 + (i - 1) * 0.35
        bm_add_tube(bm, [(ca * 0.65, sa * 0.65, lz - 0.1), (lx, ly, lz)], 0.075, segs=8, mat="gold")
        bm_add_ring(bm, (lx, ly, lz), 0.36, 0.06, 0.07, segs=18, mat="gold", rot=(math.pi * 0.5, 0.35, ang + math.pi * 0.5))
        bm_add_prism(bm, (lx, ly, lz), 0.30, 0.30, 0.08, segs=6, mat="crystal_cyan", rot=(math.pi * 0.5, 0.35, ang + math.pi * 0.5))

    # Central Suspended Faceted Turquoise Harmonic Crystal Core + 3 Floating Harmonic Wave Halo Rings!
    bm_add_icosa_crystal(bm, (0, 0, 3.05), 0.46, subdiv=2, mat="crystal_cyan", scale=(0.82, 0.82, 1.85))
    for rz, rr, tilt in [(2.25, 1.25, (0.16, 0.12, 0)), (3.05, 1.38, (-0.18, 0.14, 0.2)), (3.85, 1.18, (0.14, -0.16, 0))]:
        bm_add_ring(bm, (0, 0, rz), rr, 0.08, 0.08, segs=36, mat="crystal_cyan", rot=tilt)
    # Brushed-Gold Harmonic Crown Emitter (Z=4.4..5.2m)
    bm_add_ring(bm, (0, 0, 4.55), 0.58, 0.12, 0.14, segs=24, mat="gold", teeth=12, tooth_len=0.05)
    bm_add_crystal_spire(bm, (0, 0, 4.45), (0, 0, 1), 0.80, 0.24, sides=6, mat="crystal_white")


def build_tower_nozero_freq_high(bm):
    """F4-21: High-Frequency (Treble 3/3) Resonance Tower [F] (3.0 x 5.2 x 3.0m) — slender needle spire + golden tuning-fork crown + white-cyan arcs."""
    bm_add_stepped_plinth(bm, (0, 0, 0), 1.32, 0.62, tiers=3, segs=8, mat_main="marble", mat_trim="gold", mat_glow="crystal_white")
    # Slender Elegant Tapered Obsidian Needle Shaft
    bm_add_lathe(bm, [(0.82, 0.58), (0.58, 1.25), (0.44, 2.15), (0.52, 2.58), (0.34, 2.82)], segs=12, mat="obsidian", smooth=False)
    for i in range(4):
        ang = i * math.pi * 0.5
        ca, sa = math.cos(ang), math.sin(ang)
        bm_add_blade_wing(bm, (ca * 0.45, sa * 0.45, 0.72), 2.15, 0.34, 0.10, rot=(0, 0, ang), mat="gold", edge_mat="crystal_cyan", curve=-0.06)

    # Tall Sculpted Brushed-Gold Triple Tuning-Fork Crown Spires (Z=2.55..5.2m)!
    bm_add_ring(bm, (0, 0, 2.65), 0.62, 0.12, 0.15, segs=28, mat="gold", teeth=16, tooth_len=0.05)
    for i in range(3):
        ang = 2.0 * math.pi * i / 3.0 + math.pi / 6.0
        ca, sa = math.cos(ang), math.sin(ang)
        fork_pts = [
            (ca * 0.52, sa * 0.52, 2.62),
            (ca * 0.88, sa * 0.88, 3.15),
            (ca * 0.76, sa * 0.76, 4.10),
            (ca * 0.56, sa * 0.56, 4.98),
        ]
        bm_add_tube(bm, fork_pts, [0.13, 0.11, 0.085, 0.032], segs=10, mat="gold")
        bm_add_tube(bm, [(p[0] * 0.86, p[1] * 0.86, p[2]) for p in fork_pts[1:]], [0.045, 0.038, 0.022], segs=6, mat="crystal_white")

    # Central Razor-Faceted Brilliant White-Cyan Crystal Needle Emitter & High-Frequency Waveform Arcs
    bm_add_crystal_spire(bm, (0, 0, 2.85), (0, 0, 1), 2.35, 0.24, sides=6, mat="crystal_white")
    for rz, rr, tilt in [(3.45, 0.96, (0.38, 0.22, 0)), (4.05, 1.12, (-0.42, -0.28, 0.3)), (4.60, 0.82, (0.28, -0.35, 0))]:
        bm_add_ring(bm, (0, 0, rz), rr, 0.045, 0.045, segs=36, mat="crystal_white", rot=tilt)


def build_station_nozero_harmonic_heal(bm):
    """F4-24: Harmonic Restoration Console [F] (3.4 x 2.4 x 2.4m) — curved obsidian-gold desk, side vials, hovering crystal & healing wave rings."""
    # Curved Semicircular Base Plinth & Ergonomic Obsidian Desk Body
    bm_add_box(bm, (0, 0.1, 0.16), (3.1, 2.1, 0.32), mat="marble", bevel=0.08, segs=2)
    # Sculpted curved console body via thick horseshoe sweep
    desk_pts = [(math.sin(a) * 1.15, math.cos(a) * 0.68 + 0.15, 0.78) for a in np.linspace(-1.35, 1.35, 13)]
    bm_add_tube(bm, desk_pts, 0.42, segs=8, mat="obsidian", aspect=(1.0, 1.35))
    # Slanted Glowing Fiber-Circuit Control Surface Deck Facing Front (-Y)
    bm_add_box(bm, (0, -0.22, 1.12), (2.25, 0.85, 0.16), mat="obsidian", rot=(0.28, 0, 0), bevel=0.04, segs=2)
    bm_add_box(bm, (0, -0.24, 1.19), (1.92, 0.62, 0.06), mat="fiber", rot=(0.28, 0, 0))
    # Twin Glowing Nanite Resonator Vials on Left/Right Flanks
    for side in (-1.0, 1.0):
        vx = side * 1.36
        bm_add_prism(bm, (vx, -0.05, 0.32), 0.24, 0.24, 0.96, segs=12, mat="crystal_cyan")
        bm_add_ring(bm, (vx, -0.05, 0.38), 0.27, 0.06, 0.08, segs=18, mat="gold")
        bm_add_ring(bm, (vx, -0.05, 1.24), 0.27, 0.06, 0.08, segs=18, mat="gold")

    # Arched Gold Emitter Hood Suspending Hovering Harmonic Tuning Crystal & Concentric Healing Wave Rings!
    bm_add_gothic_arch(bm, (0, 0.28, 0.45), 2.45, 1.15, 2.32, 0.36, 0.22, segs=18, mat="gold", pointed=0.20, inner_glow_mat="crystal_cyan")
    core_c = (0, 0.02, 1.76)
    bm_add_icosa_crystal(bm, core_c, 0.26, subdiv=2, mat="crystal_white", scale=(0.82, 0.82, 1.45))
    bm_add_ring(bm, core_c, 0.56, 0.045, 0.045, segs=32, mat="crystal_cyan", rot=(0.45, 0.28, 0))
    bm_add_ring(bm, core_c, 0.78, 0.040, 0.040, segs=36, mat="gold", rot=(-0.38, -0.32, 0), teeth=12, tooth_len=0.025)


def build_beacon_nozero_extraction_pad(bm):
    """F4-25: Orbital Mothership Extraction Beacon [F] (3.4 x 4.6 x 3.4m) — hexagonal astrolabe plinth + 4 resonator prongs + beam core."""
    bm_add_stepped_plinth(bm, (0, 0, 0), 1.68, 0.58, tiers=3, segs=6, mat_main="marble", mat_trim="gold", mat_glow="crystal_cyan")
    # Inlaid Astrolabe Teleport Deck Rings
    bm_add_ring(bm, (0, 0, 0.60), 1.24, 0.14, 0.08, segs=36, mat="gold", teeth=18, tooth_len=0.05)
    bm_add_ring(bm, (0, 0, 0.62), 0.86, 0.09, 0.06, segs=32, mat="crystal_cyan", bevel=False)

    # 4 Dramatic Angled Obsidian & Gold Crystalline Resonator Prongs Sweeping Upward
    for i in range(4):
        ang = i * math.pi * 0.5 + math.pi * 0.25
        ca, sa = math.cos(ang), math.sin(ang)
        pts = [
            (ca * 1.42, sa * 1.42, 0.45),
            (ca * 1.28, sa * 1.28, 1.85),
            (ca * 0.86, sa * 0.86, 3.25),
            (ca * 0.52, sa * 0.52, 4.35),
        ]
        bm_add_tube(bm, pts, [0.24, 0.20, 0.15, 0.08], segs=8, mat="obsidian")
        bm_add_tube(bm, [(p[0] * 1.12, p[1] * 1.12, p[2]) for p in pts], [0.08, 0.07, 0.06, 0.04], segs=6, mat="gold")
        bm_add_crystal_spire(bm, pts[-1], (-ca * 0.25, -sa * 0.25, 0.94), 0.55, 0.10, sides=6, mat="crystal_cyan")

    # Central Vertical Glowing Cyan-Violet Teleportation Beam Core + 3 Ascending Focus Rings
    bm_add_prism(bm, (0, 0, 0.62), 0.34, 0.22, 3.85, segs=12, mat="crystal_cyan")
    bm_add_icosa_crystal(bm, (0, 0, 2.45), 0.42, subdiv=2, mat="crystal_white", scale=(0.9, 0.9, 1.55))
    for rz, rr, mat_r in [(1.55, 1.05, "gold"), (2.65, 0.86, "crystal_violet"), (3.70, 0.68, "crystal_cyan")]:
        bm_add_ring(bm, (0, 0, rz), rr, 0.08, 0.08, segs=32, mat=mat_r, rot=(0.12 if rz > 2 else -0.10, 0.08, 0))


def build_core_nozero_temporal_gyro(bm):
    """F4-27: Colossal Temporal Armillary Gyroscope Core (6.2 x 7.6 x 6.2m) — nested brushed-gold armillary rings + blazing crystal core."""
    bm_add_stepped_plinth(bm, (0, 0, 0), 3.0, 1.45, tiers=3, segs=8, mat_main="marble", mat_trim="gold", mat_glow="crystal_cyan")
    # Heavy Buttressed Obsidian Pedestal Cradle + 4 Sweeping Curved Brass Stanchions
    bm_add_prism(bm, (0, 0, 1.40), 1.85, 1.35, 1.15, segs=8, mat="obsidian", bevel=0.14)
    for i in range(4):
        ang = i * math.pi * 0.5 + math.pi * 0.25
        ca, sa = math.cos(ang), math.sin(ang)
        cradle = [
            (ca * 2.45, sa * 2.45, 1.25),
            (ca * 2.85, sa * 2.85, 2.75),
            (ca * 2.75, sa * 2.75, 4.55),
            (ca * 2.25, sa * 2.25, 5.75),
        ]
        bm_add_tube(bm, cradle, [0.36, 0.30, 0.24, 0.18], segs=8, mat="obsidian")
        bm_add_tube(bm, [(p[0] * 1.08, p[1] * 1.08, p[2]) for p in cradle], [0.12, 0.10, 0.09, 0.07], segs=6, mat="gold")

    # 4 Nested Multi-Axis Brushed-Gold & Obsidian Celestial Armillary Rings Orbiting Blazing Core!
    gc = (0, 0, 4.75)
    bm_add_ring(bm, gc, 2.68, 0.24, 0.20, segs=56, mat="gold", rot=(0.22, 0.0, 0.0), teeth=32, tooth_len=0.12)
    bm_add_ring(bm, gc, 2.25, 0.20, 0.18, segs=48, mat="obsidian", rot=(1.12, 0.35, 0.25))
    bm_add_ring(bm, gc, 2.25, 0.08, 0.22, segs=48, mat="crystal_violet", rot=(1.12, 0.35, 0.25), bevel=False)
    bm_add_ring(bm, gc, 1.82, 0.18, 0.16, segs=44, mat="gold", rot=(-0.85, 0.72, 0.0), teeth=24, tooth_len=0.09)
    bm_add_ring(bm, gc, 1.42, 0.12, 0.12, segs=36, mat="crystal_cyan", rot=(0.65, -0.95, 0.40))
    # Blazing Faceted Cyan-Violet Quantum Crystal Sphere Core + Axial Spire Finials
    bm_add_icosa_crystal(bm, gc, 0.96, subdiv=2, mat="crystal_white", scale=(1.0, 1.0, 1.0))
    bm_add_crystal_spire(bm, (0, 0, 2.45), (0, 0, 1), 1.35, 0.34, sides=6, mat="crystal_cyan")
    bm_add_crystal_spire(bm, (0, 0, 6.25), (0, 0, 1), 1.35, 0.28, sides=6, mat="crystal_cyan")


def build_server_nozero_quantum_rack(bm):
    """F4-28: Quantum Server Rack Monolith (3.4 x 4.2 x 2.8m) — stacked LED server blades, cooling fans, crystal memory spines, fiber bundles."""
    bm_add_stepped_plinth(bm, (0, 0, 0), 1.95, 0.38, tiers=2, segs=8, mat_main="marble", mat_trim="gold")
    # Angled-Bevel Obsidian Chassis Frame + Tapered Side Buttresses
    bm_add_box(bm, (0, 0, 2.15), (2.85, 2.25, 3.60), mat="obsidian", bevel=0.18, segs=2)
    for sx in (-1.35, 1.35):
        for sy in (-1.02, 1.02):
            bm_add_box(bm, (sx, sy, 2.15), (0.34, 0.34, 3.55), mat="gold", bevel=0.05, segs=1)
    # Front & Back Recessed High-Density Server Blade Arrays + Sculpted Drawer Handles & LED Bars!
    for fy in (-1.14, 1.14):
        sgn = 1.0 if fy > 0 else -1.0
        bm_add_box(bm, (0, fy, 2.12), (2.25, 0.14, 3.15), mat="server")
        for rz in (0.85, 1.35, 1.85, 2.35, 2.85, 3.35):
            bm_add_box(bm, (0, fy + sgn * 0.08, rz), (2.36, 0.12, 0.10), mat="gold", bevel=0.02, segs=1)
            for hx in (-0.85, 0.85):
                bm_add_tube(bm, [(hx, fy + sgn * 0.06, rz + 0.14), (hx, fy + sgn * 0.18, rz + 0.14),
                                 (hx, fy + sgn * 0.18, rz + 0.34), (hx, fy + sgn * 0.06, rz + 0.34)],
                            0.025, segs=6, mat="gold")
    # Flanking Vertical Glowing Translucent Crystal Memory Spines + Side Cooling Fan Rings + Curved Fiber Cables!
    for side in (-1.0, 1.0):
        bm_add_prism(bm, (side * 1.48, -0.58, 0.50), 0.18, 0.16, 3.18, segs=8, mat="crystal_cyan")
        bm_add_prism(bm, (side * 1.48, 0.58, 0.50), 0.18, 0.16, 3.18, segs=8, mat="crystal_violet")
        for rz in (1.15, 2.25, 3.35):
            bm_add_ring(bm, (side * 1.48, -0.58, rz), 0.22, 0.04, 0.06, segs=16, mat="gold")
            bm_add_ring(bm, (side * 1.48, 0.58, rz), 0.22, 0.04, 0.06, segs=16, mat="gold")
        # Side cooling turbines & draped optic fiber conduits
        for cz in (1.25, 2.75):
            bm_add_ring(bm, (side * 1.48, 0.0, cz), 0.36, 0.06, 0.09, segs=20, mat="gold", rot=(0, math.pi * 0.5, 0), teeth=10, tooth_len=0.03)
            bm_add_icosa_crystal(bm, (side * 1.50, 0.0, cz), 0.14, subdiv=1, mat="crystal_cyan")
        for cz in (0.95, 1.85, 2.65, 3.45):
            c_pts = [(side * 1.42, -0.62, cz), (side * 1.72, 0.0, cz - 0.22), (side * 1.42, 0.62, cz)]
            bm_add_tube(bm, c_pts, 0.055, segs=8, mat="fiber")
    # Top Angled Heat-Exchanger Cooling Louvers & Crown Telemetry Ring
    for lx in (-0.90, -0.45, 0.0, 0.45, 0.90):
        bm_add_box(bm, (lx, 0, 4.02), (0.30, 1.85, 0.24), mat="gold", rot=(0, 0.22, 0), bevel=0.03, segs=1)
    bm_add_ring(bm, (0, 0, 4.18), 0.65, 0.08, 0.07, segs=24, mat="crystal_cyan")


def build_rack_nozero_memory_cell(bm):
    """F4-29: Armored Crystalline Memory Container (4.2 x 3.0 x 3.2m) — matte-black vault, 4 gold clamp arches, 3 glowing crystal cylinders."""
    # Heavy Bolted Skid Feet Grounded at Z=0
    for sx in (-1.55, 1.55):
        for sy in (-1.15, 1.15):
            bm_add_box(bm, (sx, sy, 0.20), (0.75, 0.58, 0.40), mat="obsidian", bevel=0.06, segs=2)
    bm_add_box(bm, (0, 0, 0.56), (4.0, 2.95, 0.36), mat="obsidian", bevel=0.08, segs=2)

    # Heavy End-Cap Bulkheads with Fiber-Circuit Telemetry Panels & Manifold Gauges
    for sx in (-1.75, 1.75):
        bm_add_box(bm, (sx, 0, 1.72), (0.58, 2.75, 2.15), mat="obsidian", bevel=0.12, segs=2)
        bm_add_box(bm, (sx + (0.30 if sx > 0 else -0.30), 0, 1.72), (0.12, 1.85, 1.45), mat="fiber")
        bm_add_ring(bm, (sx + (0.34 if sx > 0 else -0.34), 0, 1.72), 0.46, 0.09, 0.10, segs=20, mat="gold", rot=(0, math.pi * 0.5, 0))

    # 3 Giant Horizontal Glowing Faceted Data Crystal Cylinders Inside Armored Viewport!
    for cy, cz, mat_c in [(-0.78, 1.38, "crystal_cyan"), (0.78, 1.38, "crystal_violet"), (0.0, 2.18, "crystal_white")]:
        bm_add_prism(bm, (0, cy, cz), 0.46, 0.46, 3.10, segs=8, mat=mat_c, rot=(0, math.pi * 0.5, 0), bevel=0.05)
        for rx in (-0.95, 0.0, 0.95):
            bm_add_ring(bm, (rx, cy, cz), 0.50, 0.07, 0.10, segs=18, mat="gold", rot=(0, math.pi * 0.5, 0))

    # 4 Ribbed Brushed-Gold Hydraulic Clamp Arches Strapping Across the Crystal Cylinders!
    for ax in (-1.15, -0.38, 0.38, 1.15):
        bm_add_gothic_arch(bm, (ax, 0, 0.65), 2.75, 0.95, 2.30, 0.28, 0.24, segs=16,
                           mat="gold", rot=(0, 0, math.pi * 0.5), pointed=0.14)


def build_scanner_nozero_chronos_relay(bm):
    """F4-31: Chronos Relay Dish Scanner (4.8 x 5.8 x 4.8m) — tripod obsidian tower, faceted gold-glass dish, projected telemetry rings."""
    # Sculpted Tripod Braced Obsidian Legs Grounded Cleanly at Z=0
    for i in range(3):
        ang = 2.0 * math.pi * i / 3.0 + math.pi / 6.0
        ca, sa = math.cos(ang), math.sin(ang)
        bm_add_prism(bm, (ca * 2.05, sa * 2.05, 0.0), 0.52, 0.40, 0.38, segs=8, mat="marble")
        leg = [(ca * 2.05, sa * 2.05, 0.30), (ca * 1.45, sa * 1.45, 1.75), (ca * 0.58, sa * 0.58, 3.10)]
        bm_add_tube(bm, leg, [0.34, 0.26, 0.22], segs=8, mat="obsidian")
        bm_add_tube(bm, [(ca * 1.72, sa * 1.72, 0.85), (ca * 0.45, sa * 0.45, 1.95)], 0.11, segs=6, mat="gold")
    # Central Telemetry Server Hub Column
    bm_add_prism(bm, (0, 0, 1.25), 0.86, 0.72, 2.05, segs=8, mat="obsidian", bevel=0.08)
    bm_add_prism(bm, (0, 0, 1.55), 0.89, 0.78, 1.35, segs=8, mat="server")
    bm_add_ring(bm, (0, 0, 3.25), 0.92, 0.16, 0.20, segs=24, mat="gold", teeth=16, tooth_len=0.07)

    # Large Tilted Faceted Golden-Obsidian Parabolic Temporal Sensor Dish Facing Forward-Up (-Y, +Z)!
    dish_c = Vector((0, 0.10, 4.10))
    dish_rot = (1.12, 0.0, 0.0)  # +X rotation maps local +Z -> (0, -sin(1.12), +cos(1.12)) = FRONT (-Y) & UP (+Z)!
    dish_xf = Matrix.Translation(dish_c) @ Euler(dish_rot, "XYZ").to_matrix().to_4x4()
    dish_prof = [(0.18, 0.0), (0.68, 0.16), (1.35, 0.46), (1.92, 0.92), (1.84, 0.98), (1.28, 0.54), (0.64, 0.24), (0.14, 0.08)]
    bm_add_lathe(bm, dish_prof, segs=16, center=dish_c, rot=dish_rot, mat="obsidian", smooth=False)
    # Inner reflective crystal-gold parabolic reflector facets
    bm_add_lathe(bm, [(0.16, 0.12), (0.66, 0.28), (1.26, 0.56), (1.76, 0.92)], segs=16, center=dish_c, rot=dish_rot, mat="crystal", smooth=False)
    bm_add_ring(bm, dish_xf @ Vector((0, 0, 0.95)), 1.92, 0.16, 0.14, segs=32, mat="gold", rot=dish_rot, teeth=18, tooth_len=0.07)

    # 3 Focal Collector Arms Converging on Glowing Crystal Receiver Tip + Projected Cyan Holographic Rings
    tip_p = dish_xf @ Vector((0, 0, 1.65))
    for i in range(3):
        a = 2.0 * math.pi * i / 3.0
        base_p = dish_xf @ Vector((math.cos(a) * 1.75, math.sin(a) * 1.75, 0.90))
        bm_add_tube(bm, [base_p, tip_p], [0.08, 0.045], segs=8, mat="gold")
    bm_add_icosa_crystal(bm, tip_p, 0.28, subdiv=2, mat="crystal_cyan")
    # 2 Projected Holographic Telemetry Rings Ahead of Dish
    bm_add_ring(bm, dish_xf @ Vector((0, 0, 1.95)), 1.15, 0.06, 0.06, segs=36, mat="crystal_cyan", rot=dish_rot)
    bm_add_ring(bm, dish_xf @ Vector((0, 0, 2.35)), 0.72, 0.05, 0.05, segs=32, mat="crystal_violet", rot=dish_rot)


def build_arm_nozero_fiber_loom(bm):
    """F4-32: Quantum Optic-Fiber Weaving Robotic Arm (4.5 x 6.0 x 4.5m) — rotary turret, multi-jointed arm, 3-prong laser loom head."""
    bm_add_stepped_plinth(bm, (0, 0, 0), 1.78, 0.85, tiers=3, segs=6, mat_main="marble", mat_trim="gold")
    # Rotary Turret Swivel Housing & Counterweight Drum
    bm_add_prism(bm, (0, 0, 0.82), 1.25, 1.05, 0.85, segs=12, mat="obsidian", bevel=0.08)
    bm_add_ring(bm, (0, 0, 1.25), 1.30, 0.14, 0.16, segs=24, mat="gold", teeth=20, tooth_len=0.07)
    bm_add_box(bm, (0, 0.75, 1.75), (1.15, 1.05, 0.85), mat="obsidian", bevel=0.12, segs=2)
    bm_add_box(bm, (0, 1.28, 1.75), (0.85, 0.16, 0.55), mat="server")

    # Articulated Multi-Jointed Robotic Weaving Arm Sweeping Up and Forward (-Y)!
    j0 = Vector((0, 0.0, 1.75))
    j1 = Vector((0, 0.65, 3.85))
    j2 = Vector((0, -0.85, 5.15))
    j3 = Vector((0, -1.75, 4.05))
    # Shoulder, Elbow & Wrist Servo Drums
    for jp, jr in [(j0, 0.48), (j1, 0.40), (j2, 0.34), (j3, 0.26)]:
        bm_add_prism(bm, jp, jr, jr, jr * 1.5, segs=18, mat="gold", rot=(0, math.pi * 0.5, 0), bevel=0.04)
    # Armored Boom Segments + Twin Hydraulic Pistons + Curved Optic-Fiber Conduit Cables!
    bm_add_tube(bm, [j0, j1], [0.34, 0.28], segs=10, mat="obsidian")
    bm_add_tube(bm, [j1, j2], [0.26, 0.21], segs=10, mat="obsidian")
    bm_add_tube(bm, [j2, j3], [0.18, 0.14], segs=10, mat="obsidian")
    # Hydraulic pistons along sides
    for side in (-1.0, 1.0):
        bm_add_tube(bm, [j0 + Vector((side * 0.40, -0.25, 0.2)), j1 + Vector((side * 0.34, -0.25, -0.35))], 0.08, segs=8, mat="gold")
        # Draped Luminous Optic-Fiber Cable Loop Accompanying the Arm!
        c_pts = [
            j0 + Vector((side * 0.45, 0.35, 0.3)),
            j1 + Vector((side * 0.48, 0.35, 0.1)),
            j2 + Vector((side * 0.40, 0.25, 0.25)),
            j3 + Vector((side * 0.22, 0.12, 0.12)),
        ]
        bm_add_tube(bm, c_pts, 0.055, segs=8, mat="crystal_cyan" if side > 0 else "crystal_violet")

    # 3-Pronged Glowing Violet-Cyan Laser Loom Weaving Head + Woven Luminous Energy Web!
    bm_add_ring(bm, j3, 0.44, 0.09, 0.09, segs=24, mat="gold", rot=(0.65, 0, 0))
    for i in range(3):
        a = 2.0 * math.pi * i / 3.0
        p_tip = j3 + Vector((math.cos(a) * 0.42, -0.52 + math.sin(a) * 0.22, -0.68))
        bm_add_tube(bm, [j3 + Vector((math.cos(a) * 0.30, 0, 0)), p_tip], [0.075, 0.032], segs=8, mat="obsidian")
        bm_add_crystal_spire(bm, p_tip, (0, -0.2, -0.98), 0.32, 0.06, sides=6, mat="crystal_cyan")
    # Glowing woven optic crystal node suspended between loom prongs
    bm_add_icosa_crystal(bm, j3 + Vector((0, -0.45, -0.65)), 0.22, subdiv=1, mat="crystal_white")


# =============================================================================
# PART 5: PROPS, CHESTS, STATUES & FROZEN SHUTTLE (11 MODELS — SHEET 4)
# =============================================================================
def build_checkpoint_nozero_monolith(bm):
    """F4-26: Quantum Checkpoint Monolith [F] (2.6 x 3.0 x 2.6m) — stepped plinth, obsidian obelisk with temporal runes, floating clockwork rings."""
    bm_add_stepped_plinth(bm, (0, 0, 0), 1.26, 0.48, tiers=3, segs=8, mat_main="marble", mat_trim="gold", mat_glow="crystal_cyan")
    # 4 Angled Obsidian-Gold Corner Claw Brackets Embracing the Obelisk Base
    for i in range(4):
        ang = i * math.pi * 0.5 + math.pi * 0.25
        ca, sa = math.cos(ang), math.sin(ang)
        claw = [(ca * 1.05, sa * 1.05, 0.36), (ca * 0.96, sa * 0.96, 1.05), (ca * 0.66, sa * 0.66, 1.55)]
        bm_add_tube(bm, claw, [0.16, 0.13, 0.08], segs=6, mat="obsidian")
        bm_add_tube(bm, [(p[0] * 1.12, p[1] * 1.12, p[2]) for p in claw], [0.055, 0.048, 0.035], segs=6, mat="gold")
    # Tall Tapered Faceted Obsidian Obelisk Split by Vertical Glowing Rune Channels
    bm_add_prism(bm, (0, 0, 0.44), 0.54, 0.32, 2.02, segs=8, mat="obsidian", bevel=0.05)
    for i in range(4):
        ang = i * math.pi * 0.5
        ca, sa = math.cos(ang), math.sin(ang)
        bm_add_box(bm, (ca * 0.44, sa * 0.44, 1.44), (0.12, 0.16, 1.62), mat="crystal_cyan" if i % 2 == 0 else "crystal_violet", rot=(0, 0, ang))
    # 2 Tilted Floating Brushed-Gold Clockwork Halo Rings + Hovering Crystal Crown
    bm_add_ring(bm, (0, 0, 1.72), 0.88, 0.09, 0.08, segs=32, mat="gold", rot=(0.45, 0.28, 0), teeth=16, tooth_len=0.045)
    bm_add_ring(bm, (0, 0, 2.08), 0.72, 0.06, 0.06, segs=28, mat="crystal_cyan", rot=(-0.42, 0.36, 0))
    bm_add_icosa_crystal(bm, (0, 0, 2.74), 0.28, subdiv=2, mat="crystal_white", scale=(0.82, 0.82, 1.45))


def build_prop_nozero_floating_shard_obelisk(bm):
    """F4-30: Fractured Floating Rift Shard Obelisk (9.0 x 24.0 x 9.0m) — grounded base + 9 floating jagged obsidian-crystal shards & gold bands."""
    # Grounded Fractured Anchor Crystal Base Touching Z=0 Cleanly
    bm_add_crystal_spire(bm, (0, 0, 0.0), (0.04, -0.02, 1.0), 5.6, 1.85, sides=6, mat="obsidian")
    bm_add_crystal_cluster(bm, (0, 0, 0.15), count=5, max_len=4.2, max_rad=0.95, spread=0.45, mat="crystal_cyan", seed=430)

    # Soaring Constellation of Jagged Fractured Obsidian & Glowing Crystal Monolith Shards (Z=4..24m)
    shards = [
        ((0.0, 0.0, 6.2),   (0.03, 0.02, 1.0),   7.2, 1.65, "obsidian"),
        ((0.1, -0.1, 13.8), (-0.02, 0.03, 1.0),  6.8, 1.35, "crystal_cyan"),
        ((0.0, 0.0, 19.6),  (0.02, -0.02, 1.0),  4.6, 0.92, "crystal_white"),
        ((-2.4, -1.2, 4.8), (-0.12, -0.06, 0.99), 6.4, 0.95, "crystal_violet"),
        ((2.6, 1.0, 7.6),   (0.10, 0.06, 0.99),   7.4, 1.05, "obsidian"),
        ((-2.1, 1.9, 11.4), (-0.08, 0.08, 0.99),  6.2, 0.88, "crystal_cyan"),
        ((2.2, -1.8, 14.2), (0.09, -0.08, 0.99),  5.8, 0.82, "crystal_violet"),
        ((-1.4, -0.8, 17.5), (-0.06, -0.04, 0.99), 4.8, 0.65, "obsidian"),
        ((1.5, 0.9, 18.6),  (0.06, 0.04, 0.99),   4.4, 0.62, "crystal"),
    ]
    for base, d, l, r, m in shards:
        bm_add_crystal_spire(bm, base, d, l, r, sides=6, mat=m)
        # Inverted splinter bottom tip for authentic floating shattered rock look
        bm_add_crystal_spire(bm, base, (-d[0], -d[1], -d[2]), l * 0.34, r * 0.76, sides=6, mat=m)

    # 3 Broken/Tilted Gold Anunnaki Containment Bands + Luminous Energy Filaments
    for rz, rr, tilt in [(6.8, 3.6, (0.28, -0.18, 0)), (13.4, 3.3, (-0.32, 0.22, 0.3)), (18.8, 2.5, (0.22, 0.30, 0))]:
        bm_add_ring(bm, (0, 0, rz), rr, 0.32, 0.28, segs=36, mat="gold", rot=tilt, teeth=16, tooth_len=0.14)
        bm_add_ring(bm, (0, 0, rz), rr * 0.88, 0.12, 0.14, segs=32, mat="crystal_violet", rot=tilt, bevel=False)
    for i in range(3):
        a = 2.0 * math.pi * i / 3.0
        bm_add_tube(bm, [(math.cos(a) * 1.4, math.sin(a) * 1.4, 2.0), (math.cos(a + 0.5) * 2.1, math.sin(a + 0.5) * 2.1, 11.5),
                         (math.cos(a + 1.0) * 1.1, math.sin(a + 1.0) * 1.1, 20.5)], 0.11, segs=6, mat="crystal_cyan")


def build_chest_nozero_quantum_cache(bm):
    """F4-33: Quantum Data Cache Chest [F] (2.0 x 1.5 x 1.6m) — faceted obsidian casket, brushed-gold filigree, side handles, glowing lock bar."""
    # 4 Sculpted Claw Feet Grounded at Z=0
    for sx in (-0.84, 0.84):
        for sy in (-0.64, 0.64):
            bm_add_prism(bm, (sx, sy, 0.0), 0.19, 0.14, 0.18, segs=8, mat="gold")
    # Chamfered Obsidian Casket Body (Z=0.14..0.92m)
    bm_add_box(bm, (0, 0, 0.54), (1.92, 1.44, 0.78), mat="obsidian", bevel=0.10, segs=2)
    bm_add_box(bm, (0, 0, 0.54), (1.96, 1.18, 0.36), mat="fiber", bevel=0.04, segs=1)
    # Brushed-Gold Corner Armor Brackets + Side Carry Ring Handles
    for sx in (-0.92, 0.92):
        for sy in (-0.68, 0.68):
            bm_add_box(bm, (sx, sy, 0.56), (0.20, 0.20, 0.84), mat="gold", bevel=0.03, segs=1)
        bm_add_ring(bm, (sx * 1.07, 0.0, 0.58), 0.18, 0.04, 0.045, segs=18, mat="gold", rot=(0, math.pi * 0.5, 0))
    # Vaulted Chamfered Hexagonal Lid Centered Snugly at Z=0.96 (peak Z=1.52m) + 3 Gold Arched Straps!
    bm_add_prism(bm, (0, 0, 0.96), 0.62, 0.62, 1.92, segs=8, mat="obsidian", rot=(0, math.pi * 0.5, 0), bevel=0.06)
    for lx in (-0.72, 0.0, 0.72):
        bm_add_ring(bm, (lx, 0, 0.96), 0.64, 0.09, 0.12, segs=24, mat="gold", rot=(0, math.pi * 0.5, 0))
    bm_add_box(bm, (0, 0, 1.56), (1.72, 0.24, 0.10), mat="gold", bevel=0.02, segs=1)
    # Glowing Cyan-Violet Holographic Keypad Lock Bar & Faceted Crystal Clasp on Front (-Y)!
    bm_add_box(bm, (0, -0.74, 0.88), (0.68, 0.16, 0.34), mat="gold", bevel=0.03, segs=1)
    bm_add_box(bm, (0, -0.82, 0.88), (0.50, 0.08, 0.18), mat="crystal_cyan")
    bm_add_ring(bm, (0, -0.85, 0.88), 0.16, 0.035, 0.04, segs=20, mat="gold", rot=(math.pi * 0.5, 0, 0))
    bm_add_icosa_crystal(bm, (0, -0.86, 0.88), 0.12, subdiv=2, mat="crystal_white")


def build_super_chest_nozero_metronome_vault(bm):
    """F4-34: Royal Metronome Vault Super Chest [F] (2.4 x 1.9 x 2.0m) — armored reliquary, clockwork gear crest lid, pulsing crystal core lock."""
    # Stepped Royal Base Plinth & Claw Feet
    bm_add_box(bm, (0, 0, 0.14), (2.36, 1.92, 0.28), mat="marble", bevel=0.07, segs=2)
    bm_add_box(bm, (0, 0, 0.28), (2.26, 1.80, 0.08), mat="gold")
    # Armored Multi-Tiered Obsidian & Gold Vault Body
    bm_add_box(bm, (0, 0, 0.74), (2.16, 1.66, 0.88), mat="obsidian", bevel=0.12, segs=2)
    bm_add_box(bm, (0, 0, 0.74), (1.82, 1.72, 0.46), mat="fiber", bevel=0.04, segs=1)
    # Hydraulic Gold Side Piston Struts & Corner Finials
    for sx in (-1.10, 1.10):
        for sy in (-0.54, 0.54):
            bm_add_tube(bm, [(sx, sy, 0.28), (sx * 0.96, sy, 1.22)], [0.09, 0.07], segs=10, mat="gold")
            bm_add_sphere(bm, (sx * 0.96, sy, 1.24), 0.11, segs=10, rings=8, mat="crystal_violet")
    # High-Crowned Vaulted Reliquary Lid Centered Snugly at Z=1.18 (peak Z=1.94m)
    bm_add_prism(bm, (0, 0, 1.18), 0.76, 0.76, 2.20, segs=10, mat="obsidian", rot=(0, math.pi * 0.5, 0), bevel=0.08)
    for lx in (-0.88, -0.32, 0.32, 0.88):
        bm_add_ring(bm, (lx, 0, 1.18), 0.78, 0.10, 0.14, segs=26, mat="gold", rot=(0, math.pi * 0.5, 0))
    # 3 Interlocking Clockwork Gears Sculpted Atop the Lid
    bm_add_ring(bm, (0, 0, 1.96), 0.38, 0.08, 0.08, segs=24, mat="gold", teeth=14, tooth_len=0.045)
    bm_add_ring(bm, (-0.46, 0, 1.88), 0.25, 0.06, 0.07, segs=20, mat="gold", rot=(0, -0.22, 0), teeth=10, tooth_len=0.035)
    bm_add_ring(bm, (0.46, 0, 1.88), 0.25, 0.06, 0.07, segs=20, mat="gold", rot=(0, 0.22, 0), teeth=10, tooth_len=0.035)
    bm_add_icosa_crystal(bm, (0, 0, 2.02), 0.16, subdiv=2, mat="crystal_cyan")

    # Blazing Front Astrolabe Core Lock Clasp (-Y)
    bm_add_ring(bm, (0, -0.90, 1.02), 0.36, 0.08, 0.10, segs=28, mat="gold", rot=(math.pi * 0.5, 0, 0), teeth=16, tooth_len=0.04)
    bm_add_ring(bm, (0, -0.94, 1.02), 0.23, 0.04, 0.06, segs=24, mat="crystal_violet", rot=(math.pi * 0.5, 0, 0))
    bm_add_icosa_crystal(bm, (0, -0.96, 1.02), 0.16, subdiv=2, mat="crystal_white")


def build_prop_nozero_glass_sculpture_a(bm):
    """F4-35: Branching Mirrored-Glass Tree Sculpture A (5.5 x 8.2 x 5.5m) — black plinth + twisted gold/obsidian tree + prism branches."""
    bm_add_stepped_plinth(bm, (0, 0, 0), 2.15, 1.05, tiers=3, segs=12, mat_main="marble", mat_trim="gold", mat_glow="crystal_cyan")
    # Sculpted Twisted Obsidian-and-Gold Metallic Trunk Rising from Plinth
    trunk_pts = [(0, 0, 0.95), (0.18, -0.10, 2.1), (-0.12, 0.14, 3.3), (0.06, -0.06, 4.4)]
    bm_add_tube(bm, trunk_pts, [0.52, 0.42, 0.34, 0.24], segs=12, mat="obsidian")
    # Spiraling Gold Wire Veins Twining Up the Trunk
    for i in range(3):
        a0 = 2.0 * math.pi * i / 3.0
        v_pts = [(math.cos(a0 + t * 4.2) * (0.54 - 0.28 * t), math.sin(a0 + t * 4.2) * (0.54 - 0.28 * t), 1.0 + 3.4 * t)
                 for t in np.linspace(0, 1, 12)]
        bm_add_tube(bm, v_pts, 0.055, segs=6, mat="gold")

    # 12 Sweeping Fractal Crystalline Branches Tipped with Glowing Prism Shards!
    rng = random.Random(435)
    for i in range(12):
        ang = 2.0 * math.pi * i / 12.0 + rng.uniform(-0.14, 0.14)
        z_start = 2.8 + (i % 4) * 0.48
        reach = 1.65 + (i % 3) * 0.45
        z_end = 5.4 + (i % 4) * 0.65
        ca, sa = math.cos(ang), math.sin(ang)
        b_pts = [
            (ca * 0.22, sa * 0.22, z_start),
            (ca * (reach * 0.55), sa * (reach * 0.55), z_start + (z_end - z_start) * 0.55),
            (ca * reach, sa * reach, z_end),
        ]
        bm_add_tube(bm, b_pts, [0.16, 0.11, 0.055], segs=8, mat="obsidian" if i % 2 == 0 else "gold")
        # Faceted Prism-Crystal Leaf/Shard Bouquet at Branch Tip!
        tip = Vector(b_pts[-1])
        t_dir = (tip - Vector(b_pts[1])).normalized()
        mat_c = "crystal_cyan" if i % 3 == 0 else ("crystal_violet" if i % 3 == 1 else "crystal")
        bm_add_crystal_spire(bm, tip - t_dir * 0.1, t_dir + Vector((0, 0, 0.4)), 1.25, 0.22, sides=6, mat=mat_c, rng=rng)
        bm_add_crystal_spire(bm, tip, (ca * 0.5, sa * 0.5, 0.85), 0.88, 0.16, sides=5, mat="crystal_white", rng=rng)


def build_prop_nozero_glass_sculpture_b(bm):
    """F4-36: Spiraling Hourglass Blown-Glass Sculpture B (5.5 x 8.2 x 5.5m) — double-helix glass & gold ribbons + temporal pearl."""
    bm_add_stepped_plinth(bm, (0, 0, 0), 2.35, 1.05, tiers=3, segs=16, mat_main="marble", mat_trim="gold", mat_glow="crystal_violet")
    # 4 Counter-Twisting Sculpted Hourglass Prism-Crystal & Brushed-Gold Ribbons (Z=1.0..8.1m)!
    for i in range(4):
        a0 = 2.0 * math.pi * i / 4.0
        direction = 1.0 if i % 2 == 0 else -1.0
        pts = []
        rads = []
        for k in range(28):
            t = k / 27.0
            z = 1.05 + t * 6.95
            # Hourglass envelope: wide at bottom & top, graceful narrow waist at t=0.52
            env = 0.58 + 1.48 * math.pow(abs(t - 0.52) * 2.0, 1.35)
            ang = a0 + direction * t * math.pi * 2.4
            pts.append((math.cos(ang) * env, math.sin(ang) * env, z))
            rads.append(0.14 + 0.14 * math.sin(t * math.pi))
        mat_r = "crystal_cyan" if i == 0 else ("crystal_violet" if i == 2 else "gold")
        bm_add_tube(bm, pts, rads, segs=10, mat=mat_r, aspect=(1.9, 0.42))

    # Central Suspended Golden-Cyan Temporal Pearl & Astrolabe Collar at Hourglass Waist (Z=4.65m)!
    waist_c = (0, 0, 4.65)
    bm_add_icosa_crystal(bm, waist_c, 0.68, subdiv=2, mat="crystal_white")
    bm_add_ring(bm, waist_c, 1.12, 0.10, 0.09, segs=36, mat="gold", rot=(0.45, 0.30, 0), teeth=16, tooth_len=0.05)
    bm_add_ring(bm, (0, 0, 7.85), 1.85, 0.14, 0.12, segs=40, mat="gold")


def build_prop_nozero_chrono_fountain(bm):
    """F4-37: Frozen Time Fountain (7.2 x 4.8 x 7.2m) — obsidian-gold basin + 12 frozen mid-splash cyan crystal water arcs & droplets."""
    # Wide Circular Stepped Outer Fountain Basin Rim (R=3.55m, Z=0..0.95m)
    bm_add_stepped_plinth(bm, (0, 0, 0), 3.55, 0.42, tiers=2, segs=24, mat_main="marble", mat_trim="gold")
    bm_add_ring(bm, (0, 0, 0.68), 3.22, 0.44, 0.56, segs=32, mat="obsidian")
    bm_add_ring(bm, (0, 0, 0.96), 3.22, 0.48, 0.12, segs=32, mat="gold")
    # Mirrored Dark Pool Water Surface + Concentric Frozen Ripple Rings
    bm_add_prism(bm, (0, 0, 0.42), 3.05, 3.05, 0.24, segs=28, mat="crystal")
    for rr in (1.15, 1.85, 2.55):
        bm_add_ring(bm, (0, 0, 0.68), rr, 0.05, 0.05, segs=32, mat="crystal_cyan", bevel=False)

    # Tiered Central Clockwork-Gold Fountain Pedestal Column (Z=0.5..3.5m)
    col_prof = [(1.15, 0.55), (0.85, 1.15), (0.62, 1.75), (1.42, 2.05), (1.48, 2.22),
                (0.55, 2.45), (0.42, 3.05), (0.88, 3.35), (0.35, 3.65)]
    bm_add_lathe(bm, col_prof, segs=20, mat="obsidian", smooth=True)
    bm_add_ring(bm, (0, 0, 2.18), 1.48, 0.12, 0.12, segs=32, mat="gold", teeth=18, tooth_len=0.05)
    bm_add_ring(bm, (0, 0, 3.36), 0.90, 0.10, 0.10, segs=28, mat="gold")
    bm_add_icosa_crystal(bm, (0, 0, 3.92), 0.38, subdiv=2, mat="crystal_white", scale=(0.9, 0.9, 1.35))

    # 12 Parabolic Translucent Glowing Cyan Water Arcs COMPLETELY FROZEN Mid-Splash + Suspended Crystal Droplets!
    rng = random.Random(437)
    for i in range(12):
        ang = 2.0 * math.pi * i / 12.0
        ca, sa = math.cos(ang), math.sin(ang)
        is_upper = (i % 2 == 0)
        r0 = 0.55 if is_upper else 1.15
        z0 = 3.45 if is_upper else 2.22
        r1 = 2.55 if is_upper else 2.75
        z_peak = 4.65 if is_upper else 3.25
        arc_pts = []
        arc_rads = []
        for k in range(10):
            t = k / 9.0
            rr = r0 + (r1 - r0) * t
            zz = (1.0 - t) * z0 + t * 0.72 + 4.0 * t * (1.0 - t) * (z_peak - 0.5 * (z0 + 0.72))
            arc_pts.append((ca * rr, sa * rr, zz))
            arc_rads.append(0.09 - 0.045 * t)
        bm_add_tube(bm, arc_pts, arc_rads, segs=8, mat="crystal_cyan" if is_upper else "crystal")
        # 2 Suspended Frozen Crystal Splash Droplets Around Each Arc!
        for dk in (3, 7):
            p = Vector(arc_pts[dk]) + Vector((rng.uniform(-0.22, 0.22), rng.uniform(-0.22, 0.22), rng.uniform(0.18, 0.42)))
            bm_add_icosa_crystal(bm, p, rng.uniform(0.08, 0.14), subdiv=1, mat="crystal_white", scale=(0.8, 0.8, 1.45))


def build_prop_nozero_sentinel_statue(bm):
    """F4-38: Winged Temporal Sentinel Guardian Statue (4.2 x 7.6 x 4.2m) — monumental obsidian-gold statue + folded wings + hourglass staff."""
    # Stepped Octagonal Ceremonial Marble & Gold Plinth (Z=0..1.55m)
    bm_add_stepped_plinth(bm, (0, 0, 0), 2.05, 1.50, tiers=3, segs=8, mat_main="marble", mat_trim="gold", mat_glow="crystal_cyan")

    # Towering Sculpted Robed & Armored Sentinel Body (Z=1.50..6.95m)
    robe_prof = [
        (1.18, 1.48), (1.02, 2.35), (0.86, 3.35), (0.72, 4.15),
        (0.92, 4.85), (1.06, 5.45), (0.82, 5.78), (0.42, 5.95),
    ]
    bm_add_lathe(bm, robe_prof, segs=16, mat="obsidian", scale_xy=(1.04, 0.84), smooth=False)
    # Ornate Gilded Bronze Armor Collar, Belt Sash & Vertical Robe Stole
    bm_add_ring(bm, (0, 0, 4.15), 0.78, 0.14, 0.18, segs=24, mat="gold")
    bm_add_box(bm, (0, -0.78, 3.25), (0.44, 0.22, 3.35), mat="gold", bevel=0.05, segs=1)
    for side in (-1.0, 1.0):
        bm_add_box(bm, (side * 0.98, 0.0, 5.48), (0.68, 0.72, 0.44), mat="gold", rot=(0, side * -0.22, 0), bevel=0.07, segs=2)

    # Serene Faceless Mirrored Visor Helm + Halo Diadem (Z=5.90..6.95m)
    bm_add_lathe(bm, [(0.16, 5.92), (0.36, 6.18), (0.42, 6.48), (0.36, 6.76), (0.14, 6.95)],
                 segs=16, center=(0, -0.05, 0), mat="obsidian", scale_xy=(0.88, 1.05), smooth=False)
    bm_add_box(bm, (0, -0.44, 6.45), (0.36, 0.12, 0.42), mat="gold", bevel=0.03, segs=1)
    bm_add_ring(bm, (0, 0.25, 6.55), 0.92, 0.10, 0.09, segs=32, mat="gold", rot=(math.pi * 0.5, 0, 0), teeth=16, tooth_len=0.06)

    # 6 Sweeping Stylized Geometric Feathered Obsidian-Gold Wings Curving Around the Silhouette!
    for side in (-1.0, 1.0):
        for w_i, (wz, wl, ww, wyaw, wroll) in enumerate([
            (5.55, 3.35, 0.75, 0.25, 0.58),
            (5.15, 2.85, 0.62, 0.32, 0.86),
            (4.70, 2.30, 0.50, 0.36, 1.15),
        ]):
            bm_add_blade_wing(bm, (side * 0.72, 0.42, wz), wl, ww, 0.18,
                              rot=(0.24, side * wroll, side * -wyaw),
                              mat="obsidian" if w_i != 1 else "gold",
                              edge_mat="gold" if w_i != 1 else "crystal_cyan", curve=0.14)

    # Clasped Arms Resting Atop Tall Upright Beveled Hourglass Staff (-Y front)!
    for side in (-1.0, 1.0):
        bm_add_tube(bm, [(side * 0.95, 0.0, 5.30), (side * 0.85, -0.58, 4.45), (side * 0.18, -1.02, 4.25)],
                    [0.24, 0.20, 0.16], segs=10, mat="obsidian")
    # Tall Hourglass Staff Grounded on Plinth (Z=1.50..7.55m)
    bm_add_tube(bm, [(0, -1.06, 1.50), (0, -1.06, 5.65)], 0.11, segs=10, mat="gold")
    # Hourglass Cage & Glowing Cyan Crystal Sand Core at Top of Staff (Z=5.6..7.55m)
    bm_add_ring(bm, (0, -1.06, 5.65), 0.48, 0.09, 0.10, segs=20, mat="gold")
    bm_add_ring(bm, (0, -1.06, 7.05), 0.48, 0.09, 0.10, segs=20, mat="gold")
    for k in range(4):
        a = k * math.pi * 0.5 + math.pi * 0.25
        bm_add_tube(bm, [(math.cos(a) * 0.42, -1.06 + math.sin(a) * 0.42, 5.65),
                         (math.cos(a) * 0.42, -1.06 + math.sin(a) * 0.42, 7.05)], 0.045, segs=6, mat="gold")
    bm_add_lathe(bm, [(0.34, 5.75), (0.06, 6.35), (0.34, 6.95)], segs=12, center=(0, -1.06, 0), mat="crystal_cyan", smooth=False)
    bm_add_crystal_spire(bm, (0, -1.06, 7.08), (0, 0, 1), 0.52, 0.16, sides=6, mat="crystal_white")


def build_prop_nozero_neon_lantern(bm):
    """F4-39: Geometric Neon-Crystal Street Lantern (1.8 x 4.6 x 1.8m) — fluted obsidian post, gold filigree cage, glowing floating crystal."""
    bm_add_stepped_plinth(bm, (0, 0, 0), 0.62, 0.52, tiers=2, segs=8, mat_main="marble", mat_trim="gold")
    # Slender Tapered Fluted Obsidian Lamp Post
    bm_add_prism(bm, (0, 0, 0.48), 0.24, 0.13, 2.55, segs=10, mat="obsidian", bevel=0.03)
    for rz, rr in [(1.45, 0.25), (2.88, 0.34)]:
        bm_add_ring(bm, (0, 0, rz), rr, 0.06, 0.08, segs=18, mat="gold")
    # Curved Gothic Brushed-Gold Filigree Lantern Cage (4 Swept Ribs, Z=2.85..4.25m)
    for i in range(4):
        ang = i * math.pi * 0.5 + math.pi * 0.25
        ca, sa = math.cos(ang), math.sin(ang)
        cage_pts = [
            (ca * 0.28, sa * 0.28, 2.88),
            (ca * 0.56, sa * 0.56, 3.32),
            (ca * 0.54, sa * 0.54, 3.84),
            (ca * 0.24, sa * 0.24, 4.22),
        ]
        bm_add_tube(bm, cage_pts, [0.045, 0.040, 0.036, 0.030], segs=6, mat="gold")
    # Elongated Glowing Floating Cyan-Violet Diamond Crystal Prism Inside Cage + Astrolabe Finial
    bm_add_icosa_crystal(bm, (0, 0, 3.56), 0.30, subdiv=2, mat="crystal_cyan", scale=(0.76, 0.76, 1.75))
    bm_add_ring(bm, (0, 0, 3.56), 0.48, 0.035, 0.035, segs=24, mat="crystal_violet", rot=(0.35, -0.25, 0))
    bm_add_crystal_spire(bm, (0, 0, 4.18), (0, 0, 1), 0.42, 0.11, sides=6, mat="gold")


def build_prop_nozero_quantum_node(bm):
    """F4-40: Quantum Crystal Node Cluster (3.0 x 3.2 x 3.0m) — beveled hexagonal obsidian-gold socket + 11 glowing faceted crystal spires."""
    bm_add_stepped_plinth(bm, (0, 0, 0), 1.45, 0.62, tiers=2, segs=6, mat_main="obsidian", mat_trim="gold", mat_glow="crystal_cyan")
    bm_add_ring(bm, (0, 0, 0.58), 1.18, 0.14, 0.12, segs=24, mat="gold", teeth=12, tooth_len=0.06)
    bm_add_box(bm, (0, 0, 0.34), (1.95, 1.95, 0.30), mat="fiber", rot=(0, 0, math.pi / 6.0), bevel=0.05, segs=1)
    # Asymmetric Dramatic Cluster of 11 Faceted Glowing Quantum Crystal Spires
    bm_add_crystal_cluster(bm, (0, 0, 0.52), count=7, max_len=2.68, max_rad=0.38, spread=0.58, mat="crystal_cyan", seed=440)
    bm_add_crystal_cluster(bm, (0.28, -0.18, 0.48), count=4, max_len=1.95, max_rad=0.28, spread=0.68, mat="crystal_violet", seed=441)
    # 2 Slender Tilted Resonance Gold Halo Rings Orbiting the Crystal Node
    bm_add_ring(bm, (0, 0, 1.85), 1.12, 0.055, 0.055, segs=32, mat="gold", rot=(0.42, 0.25, 0))
    bm_add_ring(bm, (0, 0, 2.25), 0.82, 0.045, 0.045, segs=28, mat="crystal_white", rot=(-0.48, -0.32, 0))


def build_vehicle_nozero_frozen_shuttle(bm):
    """F4-41: Futuristic Civic Transit Hover-Shuttle Frozen at 11:00 (6.2 x 3.8 x 9.5m) — lofted sleek hull, panoramic canopy, twin thruster pods."""
    # Sleek Deployed Landing Skids Cleanly Grounded at Z=0
    for sx in (-1.65, 1.65):
        bm_add_box(bm, (sx, 0.0, 0.14), (0.34, 5.2, 0.24), mat="obsidian", bevel=0.05, segs=1)
        bm_add_box(bm, (sx, 0.0, 0.26), (0.22, 4.8, 0.08), mat="gold")
        for sy in (-1.6, 1.6):
            bm_add_tube(bm, [(sx, sy, 0.22), (sx * 0.78, sy, 1.05)], 0.11, segs=8, mat="gold")

    # Aerodynamic Multi-Station Lofted Fuselage (Nose facing -Y, Tail +Y, Length ~9.4m!)
    # Cross-section stations: (y, half_w, z_bot, z_top, gold_trim)
    stations = [
        (-4.65, 0.28, 1.38, 1.66),
        (-3.95, 1.05, 1.12, 2.02),
        (-2.65, 1.72, 0.92, 2.58),
        (-0.80, 1.98, 0.85, 2.86),
        (1.65,  1.92, 0.88, 2.84),
        (3.45,  1.54, 1.02, 2.56),
        (4.55,  0.96, 1.24, 2.18),
    ]
    n_seg = 16
    rings = []
    for y, hw, zb, zt in stations:
        zc = 0.5 * (zb + zt)
        hh = 0.5 * (zt - zb)
        ring = []
        for s in range(n_seg):
            a = 2.0 * math.pi * s / n_seg
            ca, sa = math.cos(a), math.sin(a)
            # Sleek flattened-bottom yacht/shuttle cross-section
            x = ca * hw
            z = zc + (sa * hh * (0.78 if sa < 0 else 1.06))
            ring.append(bm.verts.new(Vector((x, y, z))))
        rings.append(ring)
    hull_faces = []
    for i in range(len(rings) - 1):
        r0, r1 = rings[i], rings[i + 1]
        for s in range(n_seg):
            sn = (s + 1) % n_seg
            hull_faces.append(bm.faces.new((r0[s], r0[sn], r1[sn], r1[s])))
    hull_faces.append(bm.faces.new(list(reversed(rings[0]))))
    hull_faces.append(bm.faces.new(rings[-1]))
    _tag_faces(hull_faces, MAT_IDX["marble"], smooth=True)

    # Lower Obsidian Armored Belly Keel & Brushed-Gold Side Chine Strakes
    bm_add_box(bm, (0, 0.0, 0.96), (2.85, 6.4, 0.34), mat="obsidian", bevel=0.10, segs=2)
    for side in (-1.0, 1.0):
        strake = [(side * 0.85, -3.9, 1.48), (side * 1.96, -1.6, 1.56), (side * 2.02, 1.6, 1.58), (side * 1.28, 4.1, 1.64)]
        bm_add_tube(bm, strake, [0.08, 0.13, 0.13, 0.09], segs=8, mat="gold")

    # Panoramic Tinted Glowing Violet-Cyan Cockpit Windshield & Passenger Cabin Windows!
    bm_add_box(bm, (0, -2.25, 2.38), (2.25, 2.25, 0.72), mat="crystal_violet", rot=(0.24, 0, 0), bevel=0.14, segs=2, smooth=True)
    for side in (-1.0, 1.0):
        for wy in (-0.35, 0.85, 2.05):
            bm_add_box(bm, (side * 1.88, wy, 2.18), (0.24, 0.96, 0.56), mat="crystal_cyan", rot=(0, side * 0.22, 0), bevel=0.05, segs=1)
    # Brushed-Gold Roof Spine & Swept Dorsal Tail Stabilizer Fin (Z=2.7..3.8m)
    bm_add_box(bm, (0, 0.45, 2.88), (0.78, 5.2, 0.22), mat="gold", bevel=0.05, segs=1)
    bm_add_blade_wing(bm, (0, 2.25, 2.75), 1.45, 2.15, 0.28, rot=(0.42, 0, 0), mat="obsidian", edge_mat="gold", curve=0.22)

    # Twin Swept Side Hover-Nacelle Wing Pods with Glowing Cyan Ring Thrusters!
    for side in (-1.0, 1.0):
        # Swept stub wing pylon
        bm_add_box(bm, (side * 2.32, 0.85, 1.65), (1.35, 2.55, 0.34), mat="obsidian", rot=(0, side * -0.10, side * -0.18), bevel=0.06, segs=2)
        # Streamlined Nacelle Engine Pod
        nac_prof = [(0.16, -1.95), (0.58, -1.45), (0.70, -0.35), (0.68, 1.15), (0.56, 1.95)]
        bm_add_lathe(bm, nac_prof, segs=16, center=(side * 2.78, 1.15, 1.58), rot=(-math.pi * 0.5, 0, 0), mat="obsidian", smooth=True)
        # Glowing Cyan Idle Intake & Rear Thruster Rings!
        bm_add_ring(bm, (side * 2.78, -0.68, 1.58), 0.50, 0.08, 0.12, segs=24, mat="crystal_cyan", rot=(math.pi * 0.5, 0, 0))
        bm_add_ring(bm, (side * 2.78, 3.08, 1.58), 0.54, 0.10, 0.14, segs=24, mat="gold", rot=(math.pi * 0.5, 0, 0))
        bm_add_prism(bm, (side * 2.78, 2.96, 1.58), 0.46, 0.38, 0.24, segs=16, mat="crystal_cyan", rot=(-math.pi * 0.5, 0, 0))
        # Underslung Hover Repulsor Ring
        bm_add_ring(bm, (side * 2.78, 1.10, 0.92), 0.48, 0.08, 0.08, segs=22, mat="crystal_violet")
    # Rear Main Fusion Drive Exhaust Rings
    for ex in (-0.42, 0.42):
        bm_add_ring(bm, (ex, 4.52, 1.72), 0.34, 0.08, 0.10, segs=20, mat="gold", rot=(math.pi * 0.5, 0, 0))
        bm_add_prism(bm, (ex, 4.44, 1.72), 0.28, 0.24, 0.18, segs=14, mat="crystal_cyan", rot=(-math.pi * 0.5, 0, 0))


# =============================================================================
# DISPATCH MAP FOR ALL 40 EXCLUSIVE PHASE 4 MODELS
# =============================================================================
BUILDERS = {
    # Sheet 1: Boss, Monsters, NPCs (6)
    "boss_nozero_sentinel_of_yesterday": build_boss_nozero_sentinel_of_yesterday,
    "monster_nozero_crystal_crab": build_monster_nozero_crystal_crab,
    "monster_nozero_loop_wraith": build_monster_nozero_loop_wraith,
    "npc_nozero_solenne_violinist": build_npc_nozero_solenne_violinist,
    "npc_nozero_loop_citizen_a": build_npc_nozero_loop_citizen_a,
    "npc_nozero_loop_citizen_b": build_npc_nozero_loop_citizen_b,
    # Sheet 2: Architecture (13)
    "spire_nozero_metronome_citadel": build_spire_nozero_metronome_citadel,
    "monument_nozero_clock_11_00": build_monument_nozero_clock_11_00,
    "gate_nozero_metronome_phase": build_gate_nozero_metronome_phase,
    "obelisk_nozero_chrono_pylon": build_obelisk_nozero_chrono_pylon,
    "rotunda_nozero_mirror_hall": build_rotunda_nozero_mirror_hall,
    "bastion_nozero_server_cathedral": build_bastion_nozero_server_cathedral,
    "tower_nozero_obsidian_needle": build_tower_nozero_obsidian_needle,
    "arch_nozero_bridge_span": build_arch_nozero_bridge_span,
    "mirror_nozero_prism_pillar": build_mirror_nozero_prism_pillar,
    "arch_nozero_reflection_portal": build_arch_nozero_reflection_portal,
    "arch_nozero_pendulum_niche": build_arch_nozero_pendulum_niche,
    "arch_nozero_mirror_frame": build_arch_nozero_mirror_frame,
    "pedestal_nozero_prism_ring": build_pedestal_nozero_prism_ring,
    # Sheet 3: Tech & Puzzle Stations (10)
    "tower_nozero_freq_low": build_tower_nozero_freq_low,
    "tower_nozero_freq_mid": build_tower_nozero_freq_mid,
    "tower_nozero_freq_high": build_tower_nozero_freq_high,
    "station_nozero_harmonic_heal": build_station_nozero_harmonic_heal,
    "beacon_nozero_extraction_pad": build_beacon_nozero_extraction_pad,
    "core_nozero_temporal_gyro": build_core_nozero_temporal_gyro,
    "server_nozero_quantum_rack": build_server_nozero_quantum_rack,
    "rack_nozero_memory_cell": build_rack_nozero_memory_cell,
    "scanner_nozero_chronos_relay": build_scanner_nozero_chronos_relay,
    "arm_nozero_fiber_loom": build_arm_nozero_fiber_loom,
    # Sheet 4: Props, Chests, Statues & Shuttle (11)
    "checkpoint_nozero_monolith": build_checkpoint_nozero_monolith,
    "prop_nozero_floating_shard_obelisk": build_prop_nozero_floating_shard_obelisk,
    "chest_nozero_quantum_cache": build_chest_nozero_quantum_cache,
    "super_chest_nozero_metronome_vault": build_super_chest_nozero_metronome_vault,
    "prop_nozero_glass_sculpture_a": build_prop_nozero_glass_sculpture_a,
    "prop_nozero_glass_sculpture_b": build_prop_nozero_glass_sculpture_b,
    "prop_nozero_chrono_fountain": build_prop_nozero_chrono_fountain,
    "prop_nozero_sentinel_statue": build_prop_nozero_sentinel_statue,
    "prop_nozero_neon_lantern": build_prop_nozero_neon_lantern,
    "prop_nozero_quantum_node": build_prop_nozero_quantum_node,
    "vehicle_nozero_frozen_shuttle": build_vehicle_nozero_frozen_shuttle,
}


def build_models(only_names=None):
    ensure_all_folders_and_metas()
    targets = NOZERO_ASSET_SPECS
    if only_names:
        wanted = set(only_names)
        targets = [s for s in NOZERO_ASSET_SPECS if s["name"] in wanted or s["code"] in wanted]
        if not targets:
            raise ValueError(f"No specs matched --only {only_names}")

    print(f"[BUILD] Building {len(targets)}/40 Phase 4 — No-Zero AAA models...")
    stats_path = QA_RENDER_DIR / "_build_stats.json"
    stats = json.loads(stats_path.read_text()) if stats_path.exists() else {}

    t0 = time.time()
    for spec in targets:
        reset_scene()
        mats = ensure_materials()
        bm = bmesh.new()
        BUILDERS[spec["name"]](bm)
        _, info = finalize_and_export_asset(bm, spec, mats)
        stats[spec["name"]] = info
    stats_path.write_text(json.dumps(stats, indent=2), encoding="utf-8")
    print(f"[BUILD] Completed {len(targets)} models in {time.time() - t0:.1f}s")


# =============================================================================
# AUTOMATED RE-IMPORT & UNITY .META / GUID VALIDATOR
# =============================================================================
def validate_all_assets():
    print("[VALIDATE] Re-importing all 40 FBX files in Blender 4.0.2 & auditing Unity .meta + GUIDs...")
    errors = []
    report = {}

    # 1. Check folder metas & texture metas (textureType: 1 for *_normal.png!)
    if not (Path(str(NOZERO_MODELS_ROOT) + ".meta")).exists():
        errors.append("Missing NoZero.meta")
    for sub in SUBFOLDERS:
        sub_p = NOZERO_MODELS_ROOT / sub
        if not (Path(str(sub_p) + ".meta")).exists():
            errors.append(f"Missing folder meta: {sub_p}.meta")
    for png in sorted(TEX_DIR.glob("*.png")):
        mp = Path(str(png) + ".meta")
        if not mp.exists():
            errors.append(f"Missing texture meta: {png.name}.meta")
        else:
            mtxt = mp.read_text(encoding="utf-8")
            if png.name.endswith("_normal.png") and "textureType: 1" not in mtxt:
                errors.append(f"Normal map missing textureType: 1 -> {png.name}")

    # 2. Check zero duplicate GUIDs across ENTIRE Game/Assets/!
    guids_nozero = {}
    for mp in NOZERO_MODELS_ROOT.rglob("*.meta"):
        for line in mp.read_text(encoding="utf-8").splitlines():
            if line.startswith("guid:"):
                g = line.split(":", 1)[1].strip()
                if g in guids_nozero:
                    errors.append(f"Duplicate GUID inside NoZero: {g} ({mp} vs {guids_nozero[g]})")
                guids_nozero[g] = str(mp.relative_to(REPO_ROOT))
                break
    # Also include NoZero.meta itself
    for line in Path(str(NOZERO_MODELS_ROOT) + ".meta").read_text(encoding="utf-8").splitlines():
        if line.startswith("guid:"):
            guids_nozero[line.split(":", 1)[1].strip()] = "Game/Assets/Resources/Models/NoZero.meta"
            break

    # Scan repo metas outside NoZero for collision
    for mp in ASSETS_ROOT.rglob("*.meta"):
        if NOZERO_MODELS_ROOT in mp.parents or mp == Path(str(NOZERO_MODELS_ROOT) + ".meta"):
            continue
        try:
            head = mp.read_text(encoding="utf-8", errors="ignore")[:256]
        except Exception:
            continue
        for line in head.splitlines():
            if line.startswith("guid:"):
                g = line.split(":", 1)[1].strip()
                if g in guids_nozero:
                    errors.append(f"GUID collision with repo: {g} ({guids_nozero[g]} vs {mp.relative_to(REPO_ROOT)})")
                break

    # 3. Re-import EVERY SINGLE ONE of the 40 FBX files and verify geometry, UVs, textures, pivot, bounds
    for spec in NOZERO_ASSET_SPECS:
        fbx_path = NOZERO_MODELS_ROOT / spec["sub"] / f"{spec['name']}.fbx"
        meta_path = Path(str(fbx_path) + ".meta")
        if not fbx_path.exists():
            errors.append(f"MISSING FBX: {fbx_path}")
            continue
        if not meta_path.exists():
            errors.append(f"MISSING FBX META: {meta_path}")
        size_kb = fbx_path.stat().st_size / 1024.0
        if size_kb < 5.0:
            errors.append(f"FBX TOO SMALL ({size_kb:.1f} KB): {spec['name']}")

        reset_scene()
        bpy.ops.import_scene.fbx(filepath=str(fbx_path))
        meshes = [o for o in bpy.context.scene.objects if o.type == 'MESH']
        if not meshes:
            errors.append(f"NO MESHES IN RE-IMPORTED FBX: {spec['name']}")
            continue

        total_tris = 0
        min_v = Vector((1e9, 1e9, 1e9))
        max_v = Vector((-1e9, -1e9, -1e9))
        missing_uv = False
        broken_tex = []
        mat_count = 0
        for mo in meshes:
            me = mo.data
            total_tris += sum(max(1, len(p.vertices) - 2) for p in me.polygons)
            if len(me.uv_layers) == 0:
                missing_uv = True
            for corner in mo.bound_box:
                wc = mo.matrix_world @ Vector(corner)
                min_v.x = min(min_v.x, wc.x); max_v.x = max(max_v.x, wc.x)
                min_v.y = min(min_v.y, wc.y); max_v.y = max(max_v.y, wc.y)
                min_v.z = min(min_v.z, wc.z); max_v.z = max(max_v.z, wc.z)
            if len(me.materials) == 0:
                broken_tex.append("NO_MATERIALS")
            for mat in me.materials:
                if mat is None:
                    broken_tex.append("NONE_MATERIAL")
                    continue
                mat_count += 1
                if mat.use_nodes:
                    img_nodes = [n for n in mat.node_tree.nodes if n.type == 'TEX_IMAGE']
                    if not img_nodes:
                        broken_tex.append(f"{mat.name}:NO_TEX_NODE")
                    for n in img_nodes:
                        if n.image is None:
                            broken_tex.append(f"{mat.name}:NONE_IMG")
                        else:
                            # Resolve relative to FBX dir
                            raw_fp = n.image.filepath
                            resolved = Path(bpy.path.abspath(raw_fp))
                            if not resolved.exists():
                                # Fallback check relative to FBX folder
                                alt = (fbx_path.parent / raw_fp.lstrip("/\\")).resolve()
                                if not alt.exists():
                                    broken_tex.append(f"{mat.name}:MISSING_FILE({raw_fp})")

        sx, sy, sz = max_v.x - min_v.x, max_v.y - min_v.y, max_v.z - min_v.z
        if total_tris < spec["min_tris"]:
            errors.append(f"LOW TRIS {spec['name']}: {total_tris} < {spec['min_tris']}")
        if missing_uv:
            errors.append(f"MISSING UV: {spec['name']}")
        if broken_tex:
            errors.append(f"BROKEN MATERIALS/TEXTURES {spec['name']}: {broken_tex[:4]}")
        if abs(min_v.z) > 0.20:
            errors.append(f"BAD GROUNDING min_Z={min_v.z:.3f}: {spec['name']}")
        if spec["interact"] and (sx >= 24.0 or sy >= 24.0):
            errors.append(f"INTERACTABLE EXCEEDS 24m ({sx:.2f}x{sy:.2f}): {spec['name']}")

        report[spec["name"]] = {
            "code": spec["code"], "tris": total_tris, "kb": round(size_kb, 1),
            "sx": round(sx, 2), "sy": round(sy, 2), "sz": round(sz, 2),
            "min_z": round(min_v.z, 3), "mats": mat_count, "interact": spec["interact"],
        }
        print(f"  [VAL] {spec['code']} {spec['name']:36s} | {total_tris:6d} tris | {sx:5.2f}x{sz:5.2f}x{sy:5.2f}m | minZ={min_v.z:+.3f} | mats={mat_count} | {size_kb:5.1f}KB")

    (QA_RENDER_DIR / "_validation_report.json").write_text(json.dumps({"report": report, "errors": errors}, indent=2), encoding="utf-8")
    if errors:
        print(f"[VALIDATE] FAILED with {len(errors)} error(s):")
        for e in errors:
            print("  ERROR:", e)
        sys.exit(2)
    print(f"[VALIDATE] SUCCESS: 40/40 FBX + {len(guids_nozero)} GUIDs + 0 collisions + 100% InteractableVisualGuard PASSED!")


# =============================================================================
# CYCLES CPU STUDIO RENDERER (3-POINT LIGHTING, CONTACT SHEETS, HEROES, DIORAMA)
# =============================================================================
def configure_cycles_studio(res_x, res_y, samples=24):
    scene = bpy.context.scene
    scene.render.engine = 'CYCLES'
    scene.cycles.device = 'CPU'
    scene.cycles.use_denoising = False
    scene.cycles.use_adaptive_sampling = True
    scene.cycles.adaptive_threshold = 0.06
    scene.cycles.samples = samples
    scene.cycles.max_bounces = 3
    scene.cycles.diffuse_bounces = 1
    scene.cycles.glossy_bounces = 2
    scene.cycles.transmission_bounces = 1
    scene.cycles.transparent_max_bounces = 2
    scene.cycles.sample_clamp_indirect = 5.0

    scene.render.resolution_x = res_x
    scene.render.resolution_y = res_y
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = 'PNG'
    scene.render.image_settings.color_mode = 'RGBA'

    # Color management for punchy AAA contrast
    try:
        scene.view_settings.view_transform = 'AgX'
        scene.view_settings.look = 'AgX - Medium High Contrast'
    except Exception:
        scene.view_settings.view_transform = 'Filmic'
        try:
            scene.view_settings.look = 'Medium High Contrast'
        except Exception:
            pass
    scene.view_settings.exposure = 0.30

    # Fast Dual-Path Studio World (ZERO importance-map overhead -> 4x faster Cycles CPU!):
    # Sleek dark cosmic indigo for camera rays, soft luminous studio ambient dome for metallic reflections!
    world = bpy.data.worlds.new("NoZero_StudioWorld")
    scene.world = world
    world.use_nodes = True
    try:
        world.cycles.sampling_method = 'NONE'
    except Exception:
        pass
    wnt = world.node_tree
    wnt.nodes.clear()
    wout = wnt.nodes.new("ShaderNodeOutputWorld")
    mix = wnt.nodes.new("ShaderNodeMixShader")
    lp = wnt.nodes.new("ShaderNodeLightPath")
    bg_cam = wnt.nodes.new("ShaderNodeBackground")
    bg_cam.inputs["Color"].default_value = (0.020, 0.026, 0.060, 1.0)
    bg_cam.inputs["Strength"].default_value = 1.0
    bg_env = wnt.nodes.new("ShaderNodeBackground")
    bg_env.inputs["Color"].default_value = (0.44, 0.50, 0.68, 1.0)
    bg_env.inputs["Strength"].default_value = 1.10

    wnt.links.new(lp.outputs["Is Camera Ray"], mix.inputs["Fac"])
    wnt.links.new(bg_env.outputs["Background"], mix.inputs[1])
    wnt.links.new(bg_cam.outputs["Background"], mix.inputs[2])
    wnt.links.new(mix.outputs["Shader"], wout.inputs["Surface"])


def add_studio_floor_and_lights(center, radius):
    """3-point studio lighting + rich dark reflective obsidian turntable disc auto-scaled to object radius."""
    r = max(0.8, radius)
    cx, cy, cz = center

    # Dark dramatic obsidian studio disc at Z = -0.005 (catches subtle emissive & gold reflections without washing out!)
    bpy.ops.mesh.primitive_cylinder_add(vertices=48, radius=r * 3.8, depth=0.04, location=(cx, cy, -0.02))
    floor = bpy.context.active_object
    floor.name = "Studio_Floor"
    fmat = bpy.data.materials.new("Studio_Floor_Mat")
    fmat.use_nodes = True
    bsdf = fmat.node_tree.nodes.get("Principled BSDF")
    if bsdf:
        bsdf.inputs["Base Color"].default_value = (0.014, 0.017, 0.036, 1.0)
        bsdf.inputs["Metallic"].default_value = 0.14
        bsdf.inputs["Roughness"].default_value = 0.42
    floor.data.materials.append(fmat)

    def add_area_light(name, loc, target, energy, size, color):
        ld = bpy.data.lights.new(name, type='AREA')
        ld.energy = energy
        ld.size = size
        ld.color = color
        lo = bpy.data.objects.new(name, ld)
        bpy.context.scene.collection.objects.link(lo)
        lo.location = Vector(loc)
        direction = Vector(target) - lo.location
        lo.rotation_euler = direction.to_track_quat('-Z', 'Y').to_euler()
        return lo

    # Scale light power quadratically with distance (inverse-square law!)
    scale2 = (r * r)
    # 1. Key Light (front-right elevated, crisp warm-white softbox)
    add_area_light("KeyLight", (cx + r * 2.1, cy - r * 2.5, cz + r * 1.9), center,
                   energy=54.0 * scale2, size=r * 1.6, color=(1.0, 0.96, 0.90))
    # 2. Fill Light (front-left, cool quantum sky-cyan bounce)
    add_area_light("FillLight", (cx - r * 2.5, cy - r * 1.9, cz + r * 1.0), center,
                   energy=28.0 * scale2, size=r * 2.2, color=(0.64, 0.90, 1.0))
    # 3. Rim Light (back-left elevated, electric violet-lavender separation)
    add_area_light("RimLight", (cx - r * 1.4, cy + r * 2.6, cz + r * 1.9), center,
                   energy=38.0 * scale2, size=r * 1.4, color=(0.86, 0.56, 1.0))
    # 4. Top Accent Overhead Softbox (illuminates brushed gold filigree & crystal facets)
    add_area_light("TopLight", (cx, cy - r * 0.5, cz + r * 3.0), center,
                   energy=20.0 * scale2, size=r * 2.4, color=(0.92, 0.95, 1.0))


def frame_camera_on_objects(objs, azim_deg=-34.0, elev_deg=18.0, lens=50.0, pad=1.22):
    min_v = Vector((1e9, 1e9, 1e9))
    max_v = Vector((-1e9, -1e9, -1e9))
    corners = []
    for o in objs:
        for b in o.bound_box:
            wc = o.matrix_world @ Vector(b)
            corners.append(wc)
            min_v.x = min(min_v.x, wc.x); max_v.x = max(max_v.x, wc.x)
            min_v.y = min(min_v.y, wc.y); max_v.y = max(max_v.y, wc.y)
            min_v.z = min(min_v.z, wc.z); max_v.z = max(max_v.z, wc.z)
    center = 0.5 * (min_v + max_v)
    ext = max_v - min_v
    radius = max(0.3, ext.length * 0.5)

    az = math.radians(azim_deg)
    el = math.radians(elev_deg)
    # Front is -Y; azim=-34 places camera slightly right-front looking toward origin
    cam_dir = Vector((-math.sin(az) * math.cos(el), -math.cos(az) * math.cos(el), math.sin(el))).normalized()

    cam_d = bpy.data.cameras.new("StudioCam")
    cam_d.lens = lens
    cam_d.sensor_width = 36.0
    cam_d.clip_start = max(0.05, radius * 0.02)
    cam_d.clip_end = max(500.0, radius * 40.0)
    cam_o = bpy.data.objects.new("StudioCam", cam_d)
    bpy.context.scene.collection.objects.link(cam_o)
    bpy.context.scene.camera = cam_o

    # Exact projected fit for current render aspect ratio
    scene = bpy.context.scene
    aspect = scene.render.resolution_x / max(1, scene.render.resolution_y)
    fov_h = 2.0 * math.atan(18.0 / lens)
    fov_v = 2.0 * math.atan(math.tan(fov_h * 0.5) / aspect)

    cam_rot = (-cam_dir).to_track_quat('-Z', 'Y').to_matrix()
    right = cam_rot @ Vector((1, 0, 0))
    up = cam_rot @ Vector((0, 1, 0))
    req_dist = radius * 2.0
    for c in corners:
        rel = c - center
        px = abs(rel.dot(right))
        py = abs(rel.dot(up))
        pz = rel.dot(cam_dir)
        dx = px / max(1e-4, math.tan(fov_h * 0.5)) + pz
        dy = py / max(1e-4, math.tan(fov_v * 0.5)) + pz
        req_dist = max(req_dist, dx * pad, dy * pad)

    cam_o.location = center + cam_dir * req_dist
    cam_o.rotation_euler = (-cam_dir).to_track_quat('-Z', 'Y').to_euler()
    return cam_o, center, radius


def import_fbx_clean(fbx_path: Path, loc=(0, 0, 0), yaw_deg=0.0):
    before = set(bpy.context.scene.objects)
    bpy.ops.import_scene.fbx(filepath=str(fbx_path))
    added = [o for o in bpy.context.scene.objects if o not in before and o.type == 'MESH']
    for o in added:
        # Ensure Cycles emissive + coat + textures look crisp on re-imported FBX
        for mat in o.data.materials:
            if mat and mat.use_nodes:
                nt = mat.node_tree
                bsdf = next((n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED'), None)
                if bsdf:
                    # Boost emission strength cleanly when emissive texture is present
                    em_in = bsdf.inputs.get("Emission Color")
                    em_str = bsdf.inputs.get("Emission Strength")
                    if em_in and em_in.is_linked and em_str and em_str.default_value < 1.5:
                        em_str.default_value = 3.2
        if yaw_deg != 0.0:
            o.rotation_euler.z += math.radians(yaw_deg)
        o.location += Vector(loc)
    return added


def render_single_thumbnail(spec, res=400, samples=24, force=False):
    out_png = THUMB_CACHE_DIR / f"{spec['name']}.png"
    if out_png.exists() and not force:
        return out_png
    fbx_path = NOZERO_MODELS_ROOT / spec["sub"] / f"{spec['name']}.fbx"
    reset_scene()
    configure_cycles_studio(res, res, samples=samples)
    objs = import_fbx_clean(fbx_path)
    elev = 22.0 if spec["h"] < spec["w"] * 0.9 else 14.0
    azim = -36.0 if spec["name"] != "vehicle_nozero_frozen_shuttle" else -42.0
    _, center, radius = frame_camera_on_objects(objs, azim_deg=azim, elev_deg=elev, lens=50.0, pad=1.20)
    add_studio_floor_and_lights(center, radius)
    bpy.context.scene.render.filepath = str(out_png)
    bpy.ops.render.render(write_still=True)
    return out_png


def load_font(size):
    for p in (
        "/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf",
        "/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf",
        "/usr/share/fonts/truetype/liberation/LiberationSans-Bold.ttf",
    ):
        if os.path.exists(p):
            return ImageFont.truetype(p, size)
    return ImageFont.load_default()


def compose_contact_sheets(sheet_ids=None, force_thumbs=False, samples=24):
    val_path = QA_RENDER_DIR / "_validation_report.json"
    val_data = json.loads(val_path.read_text())["report"] if val_path.exists() else {}

    sheets_meta = {
        1: ("sheet_01_boss_monsters_npcs.png", "FASE 4 · NO-ZERO — SHEET 01: BOSS FINAL, MONSTROS & NPCS (6/40)", 3),
        2: ("sheet_02_architecture.png",       "FASE 4 · NO-ZERO — SHEET 02: ARQUITETURA MONUMENTAL (13/40)", 4),
        3: ("sheet_03_tech_puzzle.png",        "FASE 4 · NO-ZERO — SHEET 03: TECH, SERVIDORES & ENIGMA HARMONICO (10/40)", 4),
        4: ("sheet_04_props.png",              "FASE 4 · NO-ZERO — SHEET 04: PROPS, BAUS, ESTATUAS & VEICULO (11/40)", 4),
    }

    for sid, (fname, title, cols) in sheets_meta.items():
        if sheet_ids and sid not in sheet_ids:
            continue
        items = [s for s in NOZERO_ASSET_SPECS if s["sheet"] == sid]
        thumb_sz = 400 if sid == 1 else 320
        for s in items:
            render_single_thumbnail(s, res=thumb_sz, samples=samples, force=force_thumbs)

        rows = math.ceil(len(items) / cols)
        pad = 20
        header_h = 68
        label_h = 74
        cell_w = thumb_sz + 12
        cell_h = thumb_sz + label_h
        W = pad + cols * (cell_w + pad)
        H = header_h + pad + rows * (cell_h + pad)

        canvas = Image.new("RGB", (W, H), (10, 12, 24))
        draw = ImageDraw.Draw(canvas)
        f_title = load_font(26)
        f_name = load_font(15)
        f_sub = load_font(13)
        f_badge = load_font(13)

        # Header bar
        draw.rectangle([0, 0, W, header_h], fill=(16, 20, 42))
        draw.line([0, header_h - 2, W, header_h - 2], fill=(60, 210, 245), width=2)
        draw.text((24, 20), title, fill=(235, 242, 255), font=f_title)

        for idx, s in enumerate(items):
            r = idx // cols
            c = idx % cols
            x0 = pad + c * (cell_w + pad)
            y0 = header_h + pad + r * (cell_h + pad)
            # Card frame
            draw.rectangle([x0, y0, x0 + cell_w, y0 + cell_h], fill=(16, 18, 34), outline=(72, 92, 145), width=2)
            timg = Image.open(THUMB_CACHE_DIR / f"{s['name']}.png").convert("RGB")
            if timg.size != (thumb_sz, thumb_sz):
                timg = timg.resize((thumb_sz, thumb_sz), Image.Resampling.LANCZOS)
            canvas.paste(timg, (x0 + 6, y0 + 6))

            # Code badge & [F] interactable badge
            draw.rectangle([x0 + 10, y0 + 10, x0 + 74, y0 + 32], fill=(22, 28, 56), outline=(212, 175, 85), width=1)
            draw.text((x0 + 17, y0 + 13), s["code"], fill=(248, 220, 130), font=f_badge)
            if s["interact"]:
                draw.rectangle([x0 + cell_w - 78, y0 + 10, x0 + cell_w - 10, y0 + 32], fill=(16, 62, 82), outline=(65, 240, 255), width=1)
                draw.text((x0 + cell_w - 69, y0 + 13), "[F] OK", fill=(120, 250, 255), font=f_badge)

            # Footer metadata
            ly = y0 + thumb_sz + 12
            draw.text((x0 + 10, ly), s["label"], fill=(240, 244, 255), font=f_name)
            draw.text((x0 + 10, ly + 21), s["name"], fill=(150, 175, 215), font=f_sub)
            v = val_data.get(s["name"], {})
            tris_str = f"{v.get('tris', 0):,} tris" if v else ""
            dim_str = f"{v.get('sx', s['w']):.1f}x{v.get('sz', s['h']):.1f}x{v.get('sy', s['d']):.1f}m"
            draw.text((x0 + 10, ly + 40), f"{tris_str}  |  {dim_str}  |  {v.get('kb', 0):.0f} KB", fill=(125, 232, 245), font=f_sub)

        out_path = QA_RENDER_DIR / fname
        canvas.save(out_path, format="PNG", optimize=True)
        print(f"  [SHEET] Saved {out_path} ({W}x{H})")


def render_hero_closeups(samples=24):
    # 1. Hero 1: Boss Final Sentinel of Yesterday (1024x768)
    print("[HERO] Rendering hero_sentinel_yesterday.png...")
    reset_scene()
    configure_cycles_studio(1024, 768, samples=samples)
    objs = import_fbx_clean(NOZERO_MODELS_ROOT / "Bosses" / "boss_nozero_sentinel_of_yesterday.fbx")
    _, center, radius = frame_camera_on_objects(objs, azim_deg=-26.0, elev_deg=12.0, lens=55.0, pad=1.15)
    add_studio_floor_and_lights(center, radius)
    bpy.context.scene.render.filepath = str(QA_RENDER_DIR / "hero_sentinel_yesterday.png")
    bpy.ops.render.render(write_still=True)

    # 2. Hero 2: Metronome Tower Citadel + Clock 11:00 + Flanking Chrono Pylons (1024x768)
    print("[HERO] Rendering hero_metronome_tower.png...")
    reset_scene()
    configure_cycles_studio(1024, 768, samples=samples)
    objs = []
    objs += import_fbx_clean(NOZERO_MODELS_ROOT / "Architecture" / "spire_nozero_metronome_citadel.fbx", loc=(0, 24, 0))
    objs += import_fbx_clean(NOZERO_MODELS_ROOT / "Architecture" / "monument_nozero_clock_11_00.fbx", loc=(-26, -18, 0), yaw_deg=22)
    objs += import_fbx_clean(NOZERO_MODELS_ROOT / "Architecture" / "obelisk_nozero_chrono_pylon.fbx", loc=(28, -12, 0), yaw_deg=-18)
    objs += import_fbx_clean(NOZERO_MODELS_ROOT / "Architecture" / "gate_nozero_metronome_phase.fbx", loc=(0, -24, 0))
    _, center, radius = frame_camera_on_objects(objs, azim_deg=-24.0, elev_deg=15.0, lens=42.0, pad=1.14)
    add_studio_floor_and_lights(center, radius)
    bpy.context.scene.render.filepath = str(QA_RENDER_DIR / "hero_metronome_tower.png")
    bpy.ops.render.render(write_still=True)

    # 3. Hero 3: Violinist Solenne + 3 Frequency Towers (Low, Mid, High) + Harmonic Heal Station (1024x768)
    print("[HERO] Rendering hero_frequency_towers_and_solenne.png...")
    reset_scene()
    configure_cycles_studio(1024, 768, samples=samples)
    objs = []
    objs += import_fbx_clean(NOZERO_MODELS_ROOT / "NPCs" / "npc_nozero_solenne_violinist.fbx", loc=(0.0, -2.2, 0.0), yaw_deg=10)
    objs += import_fbx_clean(NOZERO_MODELS_ROOT / "Tech" / "tower_nozero_freq_low.fbx", loc=(-4.2, 1.8, 0.0), yaw_deg=22)
    objs += import_fbx_clean(NOZERO_MODELS_ROOT / "Tech" / "tower_nozero_freq_mid.fbx", loc=(0.0, 2.8, 0.0), yaw_deg=0)
    objs += import_fbx_clean(NOZERO_MODELS_ROOT / "Tech" / "tower_nozero_freq_high.fbx", loc=(4.2, 1.8, 0.0), yaw_deg=-22)
    objs += import_fbx_clean(NOZERO_MODELS_ROOT / "Tech" / "station_nozero_harmonic_heal.fbx", loc=(-2.6, -1.6, 0.0), yaw_deg=35)
    objs += import_fbx_clean(NOZERO_MODELS_ROOT / "Props" / "super_chest_nozero_metronome_vault.fbx", loc=(2.6, -1.7, 0.0), yaw_deg=-35)
    _, center, radius = frame_camera_on_objects(objs, azim_deg=-14.0, elev_deg=15.0, lens=48.0, pad=1.14)
    add_studio_floor_and_lights(center, radius)
    bpy.context.scene.render.filepath = str(QA_RENDER_DIR / "hero_frequency_towers_and_solenne.png")
    bpy.ops.render.render(write_still=True)


def render_phase4_diorama(samples=24):
    """Render 1280x720 assembled scenic diorama of Phase 4 — No-Zero (Plaza 11:00 + Mirror Avenue + Server Bastion + Metronome Tower)."""
    print("[DIORAMA] Rendering diorama_no_zero.png (1280x720)...")
    reset_scene()
    configure_cycles_studio(1280, 720, samples=samples)
    mats = ensure_materials()

    # Build dramatic Obsidian-Marble Plaza + Optic-Fiber Causeway + Glowing Violet Rift Trenches
    bm = bmesh.new()
    # Main plaza & arena deck
    bm_add_box(bm, (0, 14, -0.6), (135, 160, 1.2), mat="marble", bevel=0.3, segs=1)
    # Glowing Fiber-Optic Causeway strips along central avenue
    bm_add_box(bm, (0, 8, 0.03), (12.0, 130.0, 0.08), mat="fiber")
    for side in (-1.0, 1.0):
        bm_add_box(bm, (side * 6.4, 8, 0.14), (0.55, 130.0, 0.22), mat="crystal_cyan")
        bm_add_box(bm, (side * 24.0, 8, 0.04), (0.85, 130.0, 0.08), mat="crystal_violet")
    # Background Cosmic Ring Framing the Metronome Citadel (homage to loading_no_zero.jpg!)
    bm_add_ring(bm, (0, 82, 46), 54.0, 2.2, 2.0, segs=72, mat="obsidian", rot=(math.pi * 0.5 - 0.15, 0.08, 0))
    bm_add_ring(bm, (0, 82, 46), 52.0, 0.9, 2.3, segs=72, mat="crystal_violet", rot=(math.pi * 0.5 - 0.15, 0.08, 0), bevel=False)
    bm_add_ring(bm, (0, 82, 46), 44.0, 1.4, 1.5, segs=64, mat="gold", rot=(math.pi * 0.5 + 0.10, -0.10, 0))

    apply_box_uv(bm, uv_scale=0.14)
    me = bpy.data.meshes.new("Diorama_Stage")
    bm.to_mesh(me)
    bm.free()
    for m in mats:
        me.materials.append(m)
    stage = bpy.data.objects.new("Diorama_Stage", me)
    bpy.context.scene.collection.objects.link(stage)

    # Populate iconic Phase 4 assets from their REAL exported FBX files!
    placements = [
        # Climax Background — 04d Torre do Metrônomo
        ("Architecture/spire_nozero_metronome_citadel", (0, 80, 0), 0),
        ("Architecture/tower_nozero_obsidian_needle",   (-52, 68, 0), 20),
        ("Architecture/tower_nozero_obsidian_needle",   (52, 68, 0), -20),
        ("Props/prop_nozero_floating_shard_obelisk",    (-38, 42, 0), 15),
        ("Props/prop_nozero_floating_shard_obelisk",    (38, 42, 0), -25),
        # Midground — Barreira de Fase + Ponte + Boss Sentinela do Ontem
        ("Architecture/gate_nozero_metronome_phase",    (0, 34, 0), 0),
        ("Architecture/arch_nozero_bridge_span",        (0, 12, 0), 0),
        ("Bosses/boss_nozero_sentinel_of_yesterday",    (0, 22, 0), 0),
        ("Props/prop_nozero_sentinel_statue",           (-13, 30, 0), 18),
        ("Props/prop_nozero_sentinel_statue",           (13, 30, 0), -18),
        # Left Wing — 04b Avenida dos Reflexos (Solenne, Torres Grave & Média, Espelhos, Fonte)
        ("Architecture/rotunda_nozero_mirror_hall",     (-48, 8, 0), 45),
        ("Architecture/mirror_nozero_prism_pillar",     (-15, -4, 0), 15),
        ("Architecture/mirror_nozero_prism_pillar",     (-15, 16, 0), 15),
        ("Props/prop_nozero_chrono_fountain",           (-22, -16, 0), 0),
        ("Tech/tower_nozero_freq_low",                  (-13, -12, 0), 25),
        ("Tech/tower_nozero_freq_mid",                  (-11, -24, 0), 35),
        ("NPCs/npc_nozero_solenne_violinist",           (-6.5, -26, 0), 28),
        ("NPCs/npc_nozero_loop_citizen_a",              (-9.5, -28, 0), 40),
        ("Tech/station_nozero_harmonic_heal",           (-17, -26, 0), 35),
        # Right Wing — 04c Bastilha dos Servidores (Catedral, Giroscópio, Racks, Torre Aguda, Caranguejo)
        ("Architecture/bastion_nozero_server_cathedral", (48, 8, 0), -45),
        ("Tech/core_nozero_temporal_gyro",              (22, -10, 0), 0),
        ("Tech/server_nozero_quantum_rack",             (15, 2, 0), -90),
        ("Tech/server_nozero_quantum_rack",             (15, 10, 0), -90),
        ("Tech/tower_nozero_freq_high",                 (13, -16, 0), -25),
        ("Monsters/monster_nozero_crystal_crab",        (8.5, -18, 0), -35),
        ("Monsters/monster_nozero_loop_wraith",         (4.5, -6, 0), -15),
        # Foreground — 04a Praça dos 11 Minutos (Relógio 11:00, Shuttle, Checkpoint, Lanternas, Baús)
        ("Architecture/monument_nozero_clock_11_00",    (0, -18, 0), 0),
        ("Props/vehicle_nozero_frozen_shuttle",         (15, -28, 0), -130),
        ("Props/checkpoint_nozero_monolith",            (-4.2, -31, 0), 20),
        ("Props/super_chest_nozero_metronome_vault",    (4.6, -30, 0), -25),
        ("Props/prop_nozero_neon_lantern",              (-7.5, -12, 0), 0),
        ("Props/prop_nozero_neon_lantern",              (7.5, -12, 0), 0),
        ("Props/prop_nozero_neon_lantern",              (-7.5, -34, 0), 0),
        ("Props/prop_nozero_neon_lantern",              (7.5, -34, 0), 0),
    ]
    for rel, loc, yaw in placements:
        import_fbx_clean(NOZERO_MODELS_ROOT / f"{rel}.fbx", loc=loc, yaw_deg=yaw)

    # Epic Panoramic Wide Camera Showing FULL 98m Metronome Citadel Crown + All 4 Zones Uncropped!
    cam_d = bpy.data.cameras.new("DioramaCam")
    cam_d.lens = 21.0
    cam_d.clip_start = 0.2
    cam_d.clip_end = 1000.0
    cam_o = bpy.data.objects.new("DioramaCam", cam_d)
    bpy.context.scene.collection.objects.link(cam_o)
    bpy.context.scene.camera = cam_o
    cam_o.location = Vector((-18.0, -76.0, 22.0))
    target = Vector((0.0, 26.0, 30.0))
    cam_o.rotation_euler = (target - cam_o.location).to_track_quat('-Z', 'Y').to_euler()

    # Dramatic Cosmic Starlight + Violet Rift Bounce + Cyan Key Lights
    def add_sun(name, rot_deg, energy, color):
        ld = bpy.data.lights.new(name, type='SUN')
        ld.energy = energy
        ld.color = color
        ld.angle = math.radians(3.5)
        lo = bpy.data.objects.new(name, ld)
        bpy.context.scene.collection.objects.link(lo)
        lo.rotation_euler = tuple(math.radians(a) for a in rot_deg)
    add_sun("StarlightKey", (44, -18, -32), 2.8, (0.90, 0.94, 1.0))
    add_sun("VioletRiftRim", (30, 20, 148), 1.4, (0.78, 0.40, 1.0))
    add_sun("CyanFill", (58, 12, 42), 0.9, (0.38, 0.88, 1.0))

    bpy.context.scene.render.filepath = str(QA_RENDER_DIR / "diorama_no_zero.png")
    bpy.ops.render.render(write_still=True)
    print(f"  [DIORAMA] Saved {QA_RENDER_DIR / 'diorama_no_zero.png'}")


# =============================================================================
# CLI ENTRY POINT
# =============================================================================
def parse_args():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    p = argparse.ArgumentParser(description="Phase 4 No-Zero AAA Asset Pipeline")
    p.add_argument("--step", default="all", choices=["textures", "build", "validate", "render", "all"])
    p.add_argument("--only", default="", help="Comma-separated model names or codes for --step build")
    p.add_argument("--render", default="all", help="all | sheets | sheet1..4 | heroes | diorama | thumb:<name>")
    p.add_argument("--samples", type=int, default=24)
    p.add_argument("--force-thumbs", action="store_true")
    return p.parse_args(argv)


def main():
    args = parse_args()
    if args.step in ("textures", "all"):
        generate_all_pbr_textures()
    if args.step in ("build", "all"):
        only = [x.strip() for x in args.only.split(",") if x.strip()] if args.only else None
        build_models(only_names=only)
    if args.step in ("validate", "all"):
        validate_all_assets()
    if args.step in ("render", "all"):
        ensure_all_folders_and_metas()
        mode = args.render
        if mode == "all":
            compose_contact_sheets(samples=args.samples, force_thumbs=args.force_thumbs)
            render_hero_closeups(samples=args.samples)
            render_phase4_diorama(samples=args.samples)
        elif mode == "sheets":
            compose_contact_sheets(samples=args.samples, force_thumbs=args.force_thumbs)
        elif mode.startswith("sheet") and mode[5:].isdigit():
            compose_contact_sheets(sheet_ids=[int(mode[5:])], samples=args.samples, force_thumbs=args.force_thumbs)
        elif mode == "heroes":
            render_hero_closeups(samples=args.samples)
        elif mode == "diorama":
            render_phase4_diorama(samples=args.samples)
        elif mode.startswith("thumb:"):
            tname = mode.split(":", 1)[1]
            render_single_thumbnail(SPEC_BY_NAME[tname], samples=args.samples, force=True)
            compose_contact_sheets(sheet_ids=[SPEC_BY_NAME[tname]["sheet"]], samples=args.samples, force_thumbs=False)


if __name__ == "__main__":
    main()
