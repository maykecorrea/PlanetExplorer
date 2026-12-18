#!/usr/bin/env python3
"""
Planet Discover — Phase 3: Ferrum-IX (Fornalha Industrial · Cap. III)
Master AAA 3D Asset Pipeline (Blender 4.0.2 -> Unity 6 URP)

Exclusive ownership:
  - 7 Seamless 1K PBR Texture Sets (+ 5 rich PBR accent sets) in:
      Game/Assets/Resources/Models/FerrumIX/Textures/
  - 24 Exclusive AAA 3D Models (.fbx + .fbx.meta + folder .meta) in:
      Game/Assets/Resources/Models/FerrumIX/{Bosses,Monsters,NPCs,Architecture,Interactives,Machinery,Props}/
  - Cycles Studio QA Contact Sheets, Hero Close-ups, and Assembled Diorama in:
      .../scratch/qa_renders/phase3_ferrum/

Usage:
  blender --background --python BlenderSource/Scripts/build_phase3_ferrum_assets.py -- --step textures
  blender --background --python BlenderSource/Scripts/build_phase3_ferrum_assets.py -- --step build [--only F3-01,F3-02]
  blender --background --python BlenderSource/Scripts/build_phase3_ferrum_assets.py -- --step render [--target all]
  blender --background --python BlenderSource/Scripts/build_phase3_ferrum_assets.py -- --step all
"""

import os
import sys
import math
import glob
import json
import time
import hashlib
import argparse
import random

# Ensure system PIL & numpy are importable inside Blender 4.0.2 Python 3.12
if "/usr/lib/python3/dist-packages" not in sys.path:
    sys.path.append("/usr/lib/python3/dist-packages")

import numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageFilter

import bpy
import bmesh
from mathutils import Vector, Matrix, Euler

# =============================================================================
# PATHS & CONSTANTS
# =============================================================================
REPO_ROOT = "/home/antigravity/maykecorrea/PlanetExplorer"
ASSETS_ROOT = os.path.join(REPO_ROOT, "Game/Assets")
FERRUM_ROOT = os.path.join(ASSETS_ROOT, "Resources/Models/FerrumIX")
TEX_DIR = os.path.join(FERRUM_ROOT, "Textures")
RAW_GEN_DIR = "/home/antigravity/.gemini/jetski/brain/9718a63821292cdf8258172e96142667"
QA_DIR = (
    "/home/antigravity/.gemini/jetski/brain/"
    "v1/default/jetski_remote_agents_3p_devbox/"
    "983b108c-e908-451b-a069-fa2ba65ec636/scratch/qa_renders/phase3_ferrum"
)

FERRUM_SUBFOLDERS = [
    "Textures",
    "Bosses",
    "Monsters",
    "NPCs",
    "Architecture",
    "Interactives",
    "Machinery",
    "Props",
]

# =============================================================================
# DETERMINISTIC UNITY .META GENERATORS (Unity 6 URP compatible)
# =============================================================================
def deterministic_guid(abs_path: str) -> str:
    rel = os.path.relpath(abs_path, ASSETS_ROOT).replace("\\", "/")
    return hashlib.md5(f"pd_f3_aaa_v1:{rel}".encode("utf-8")).hexdigest()


def write_folder_meta(folder_path: str):
    os.makedirs(folder_path, exist_ok=True)
    meta_path = folder_path + ".meta"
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
    with open(meta_path, "w", encoding="utf-8", newline="\n") as f:
        f.write(content)


def ensure_all_folder_metas():
    write_folder_meta(FERRUM_ROOT)
    for sub in FERRUM_SUBFOLDERS:
        write_folder_meta(os.path.join(FERRUM_ROOT, sub))


def write_texture_meta(png_path: str, kind: str = "albedo"):
    """
    kind:
      - 'albedo' or 'emissive' -> sRGBTexture: 1, textureType: 0
      - 'normal'               -> sRGBTexture: 0, textureType: 1
      - 'metallic' / 'roughness' -> sRGBTexture: 0, textureType: 0
    """
    guid = deterministic_guid(png_path)
    is_normal = kind == "normal"
    is_srgb = 1 if kind in ("albedo", "emissive") else 0
    tex_type = 1 if is_normal else 0
    comp_q = 50 if is_normal else 85

    def _plat(name: str) -> str:
        return (
            f"  - serializedVersion: 4\n"
            f"    buildTarget: {name}\n"
            f"    maxTextureSize: 2048\n"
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
        f"  maxTextureSize: 2048\n"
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


def write_fbx_meta(fbx_path: str):
    guid = deterministic_guid(fbx_path)
    content = (
        f"fileFormatVersion: 2\n"
        f"guid: {guid}\n"
        f"ModelImporter:\n"
        f"  serializedVersion: 21300\n"
        f"  internalIDToNameTable: []\n"
        f"  externalObjects: {{}}\n"
        f"  materials:\n"
        f"    materialImportMode: 2\n"
        f"    materialName: 0\n"
        f"    materialSearch: 1\n"
        f"    materialLocation: 1\n"
        f"  animations:\n"
        f"    legacyGenerateAnimations: 4\n"
        f"    bakeSimulation: 0\n"
        f"    resampleCurves: 1\n"
        f"    optimizeGameObjects: 0\n"
        f"    motionNodeName: \n"
        f"    rigImportErrors: \n"
        f"    rigImportWarnings: \n"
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
        f"  remapMaterialsIfMaterialImportModeIsNone: 0\n"
        f"  additionalBone: 0\n"
        f"  userData: \n"
        f"  assetBundleName: \n"
        f"  assetBundleVariant: \n"
    )
    with open(fbx_path + ".meta", "w", encoding="utf-8", newline="\n") as f:
        f.write(content)


# =============================================================================
# STEP 1: AAA SEAMLESS 1K PBR TEXTURE PIPELINE (7 Core Sets + 5 Accent Sets)
# =============================================================================
def make_seamless_crossblend(arr: np.ndarray, margin_frac: float = 0.055) -> np.ndarray:
    """
    Applies a smooth periodic edge cross-blend on both axes so 100% of tile seams
    are invisible while preserving interior crisp rivets/bolts/panel lines.
    """
    h, w, c = arr.shape
    out = arr.astype(np.float32).copy()

    # Horizontal seam cross-blend
    m_x = max(8, int(w * margin_frac))
    t_x = np.linspace(0.0, 1.0, m_x, dtype=np.float32)
    # Cosine ease 0..0.5 across boundary
    w_blend = (0.5 * (1.0 - np.cos(t_x * math.pi)))[None, :, None] * 0.5
    left_strip = out[:, :m_x, :].copy()
    right_strip = out[:, w - m_x:, :].copy()
    out[:, :m_x, :] = left_strip * (1.0 - w_blend[:, ::-1, :]) + right_strip * w_blend[:, ::-1, :]
    out[:, w - m_x:, :] = right_strip * (1.0 - w_blend) + left_strip * w_blend

    # Vertical seam cross-blend
    m_y = max(8, int(h * margin_frac))
    t_y = np.linspace(0.0, 1.0, m_y, dtype=np.float32)
    w_by = (0.5 * (1.0 - np.cos(t_y * math.pi)))[:, None, None] * 0.5
    top_strip = out[:m_y, :, :].copy()
    bot_strip = out[h - m_y:, :, :].copy()
    out[:m_y, :, :] = top_strip * (1.0 - w_by[::-1, :, :]) + bot_strip * w_by[::-1, :, :]
    out[h - m_y:, :, :] = bot_strip * (1.0 - w_by) + top_strip * w_by

    return np.clip(out, 0.0, 1.0)


def sobel_normal_map(height: np.ndarray, strength: float = 2.6) -> np.ndarray:
    """Periodic 3x3 Sobel tangent-space OpenGL normal map from float32 height [0..1]."""
    h = height.astype(np.float32)
    tl = np.roll(np.roll(h, 1, axis=0), 1, axis=1)
    tc = np.roll(h, 1, axis=0)
    tr = np.roll(np.roll(h, 1, axis=0), -1, axis=1)
    ml = np.roll(h, 1, axis=1)
    mr = np.roll(h, -1, axis=1)
    bl = np.roll(np.roll(h, -1, axis=0), 1, axis=1)
    bc = np.roll(h, -1, axis=0)
    br = np.roll(np.roll(h, -1, axis=0), -1, axis=1)

    gx = (tr + 2.0 * mr + br) - (tl + 2.0 * ml + bl)
    gy = (bl + 2.0 * bc + br) - (tl + 2.0 * tc + tr)

    nx = -gx * strength
    ny = gy * strength  # OpenGL +Y up (Unity & Blender standard)
    nz = np.ones_like(h, dtype=np.float32)
    inv_len = 1.0 / np.sqrt(nx * nx + ny * ny + nz * nz + 1e-8)
    nrgb = np.stack([
        (nx * inv_len) * 0.5 + 0.5,
        (ny * inv_len) * 0.5 + 0.5,
        (nz * inv_len) * 0.5 + 0.5,
    ], axis=-1)
    return np.clip(nrgb * 255.0, 0, 255).astype(np.uint8)


def derive_ao(height: np.ndarray, radius_px: int = 7) -> np.ndarray:
    """Multi-scale crevice AO derived from tileable heightfield."""
    img_h = Image.fromarray(np.clip(height * 255.0, 0, 255).astype(np.uint8), "L")
    blur_s = np.asarray(img_h.filter(ImageFilter.GaussianBlur(radius=radius_px)), dtype=np.float32) / 255.0
    blur_l = np.asarray(img_h.filter(ImageFilter.GaussianBlur(radius=radius_px * 3)), dtype=np.float32) / 255.0
    crevice = np.clip((height - blur_s) * 1.8 + (height - blur_l) * 0.9, -0.5, 0.3)
    ao = np.clip(0.84 + crevice, 0.25, 1.0)
    return ao


def find_raw_texture(prefix: str) -> str:
    matches = sorted(glob.glob(os.path.join(RAW_GEN_DIR, f"{prefix}_*.jpg")))
    if not matches:
        matches = sorted(glob.glob(os.path.join(RAW_GEN_DIR, f"{prefix}_*.png")))
    if not matches:
        raise FileNotFoundError(f"Generated raw texture not found for prefix '{prefix}' in {RAW_GEN_DIR}")
    return matches[-1]


def save_png(arr: np.ndarray, path: str, mode: str, kind: str):
    Image.fromarray(arr, mode).save(path, format="PNG", optimize=True)
    write_texture_meta(path, kind=kind)


def generate_all_pbr_textures():
    """
    Step 1: Generates ALL 7 core 1024x1024 seamless PBR sets + 5 rich accent PBR sets
    in Game/Assets/Resources/Models/FerrumIX/Textures/ + Unity .meta files.
    """
    os.makedirs(TEX_DIR, exist_ok=True)
    os.makedirs(QA_DIR, exist_ok=True)
    ensure_all_folder_metas()

    # Core 7 sets specification:
    # (out_base, raw_prefix, base_metallic, base_smooth, normal_strength, emissive_mode, seamless_margin)
    core_specs = [
        ("tex_ferrum_riveted_iron",    "ferrum_riveted_iron",    0.84, 0.44, 2.8, None,          0.045),
        ("tex_ferrum_molten_slag",     "ferrum_molten_slag",     0.12, 0.26, 3.8, "lava",        0.075),
        ("tex_ferrum_corroded_copper", "ferrum_corroded_copper", 0.78, 0.46, 2.7, None,          0.035),
        ("tex_ferrum_acid_grate",      "ferrum_acid_grate",      0.72, 0.40, 3.2, "acid_green",  0.040),
        ("tex_ferrum_civic_panel",     "ferrum_civic_panel",     0.38, 0.62, 2.4, "civic_cyan",  0.035),
        ("tex_ferrum_hazard_armor",    "ferrum_hazard_armor",    0.82, 0.54, 2.6, "hazard_dual", 0.035),
        ("tex_ferrum_work_cloth",      "ferrum_work_cloth",      0.04, 0.24, 2.5, None,          0.025),
    ]

    qa_thumbs = []

    for base_name, raw_prefix, b_met, b_smooth, n_str, em_mode, margin in core_specs:
        src = find_raw_texture(raw_prefix)
        im = Image.open(src).convert("RGB").resize((1024, 1024), Image.Resampling.LANCZOS)
        rgb = np.asarray(im, dtype=np.float32) / 255.0
        rgb = make_seamless_crossblend(rgb, margin_frac=margin)

        r, g, b = rgb[..., 0], rgb[..., 1], rgb[..., 2]
        lum = 0.299 * r + 0.587 * g + 0.114 * b

        # Emissive extraction & material-specific height/metallic/smoothness modulation
        em_rgb = None
        em_mask = np.zeros_like(lum)
        height = lum.copy()

        if em_mode == "lava":
            # Hot orange-gold lava cracks have high R, warm R-B contrast, and high brightness
            lava_score = np.clip((r - b * 0.92 - 0.18) * 2.8, 0.0, 1.0) * np.clip((r - 0.30) * 2.6, 0.0, 1.0)
            em_mask = np.clip(lava_score * 1.35, 0.0, 1.0)
            # Lava cracks are recessed deeply into dark basalt rock!
            height = np.clip(lum * (1.0 - em_mask * 0.85) + (1.0 - em_mask) * 0.22, 0.0, 1.0)
            em_rgb = np.clip(rgb * (em_mask[..., None] ** 0.85) * 1.45, 0.0, 1.0)
            # Boost glowing orange core warmth
            em_rgb[..., 0] = np.clip(em_rgb[..., 0] * 1.12, 0.0, 1.0)
            em_rgb[..., 1] = np.clip(em_rgb[..., 1] * 0.92, 0.0, 1.0)
            em_rgb[..., 2] = np.clip(em_rgb[..., 2] * 0.55, 0.0, 1.0)

        elif em_mode == "acid_green":
            # Emerald acid residue: green significantly brighter than red & blue
            green_dom = np.clip((g - np.maximum(r, b) * 1.04 - 0.04) * 5.2, 0.0, 1.0)
            em_mask = np.clip(green_dom * np.clip((g - 0.14) * 3.0, 0.0, 1.0), 0.0, 1.0)
            em_rgb = np.zeros_like(rgb)
            em_rgb[..., 0] = em_mask * 0.16
            em_rgb[..., 1] = np.clip(em_mask * 1.05, 0.0, 1.0)
            em_rgb[..., 2] = em_mask * 0.32
            # Grate slots are recessed where acid pools
            height = np.clip(lum * (1.0 - em_mask * 0.65), 0.0, 1.0)

        elif em_mode == "civic_cyan":
            # Reinforced cyan-turquoise illuminated glass viewports
            cyan_dom = np.clip((np.minimum(g, b) - r * 1.08 - 0.08) * 4.5, 0.0, 1.0)
            em_mask = np.clip(cyan_dom * np.clip((g - 0.25) * 2.5, 0.0, 1.0), 0.0, 1.0)
            em_rgb = np.zeros_like(rgb)
            em_rgb[..., 0] = em_mask * 0.14
            em_rgb[..., 1] = np.clip(em_mask * 0.96, 0.0, 1.0)
            em_rgb[..., 2] = np.clip(em_mask * 1.00, 0.0, 1.0)

        elif em_mode == "hazard_dual":
            # Fiery amber-orange AND electric cyan indicator strips between charcoal armor plates
            # Orange LEDs have bright R (>0.48), moderate-high G, very low B, and high R-B saturation
            sat_orange = np.clip((r - b - 0.24) * 3.8, 0.0, 1.0)
            bright_orange = np.clip((r - 0.48) * 4.2, 0.0, 1.0)
            warm_ratio = np.clip((r - g * 0.85 - 0.06) * 4.0, 0.0, 1.0)
            orange_led = np.clip(sat_orange * bright_orange * warm_ratio * 2.2, 0.0, 1.0)
            cyan_led = np.clip((np.minimum(g, b) - r * 1.12 - 0.08) * 5.2, 0.0, 1.0)
            em_mask = np.clip(np.maximum(orange_led, cyan_led), 0.0, 1.0)
            em_rgb = np.zeros_like(rgb)
            em_rgb[..., 0] = np.clip(orange_led * 1.05 + cyan_led * 0.12, 0.0, 1.0)
            em_rgb[..., 1] = np.clip(orange_led * 0.48 + cyan_led * 0.94, 0.0, 1.0)
            em_rgb[..., 2] = np.clip(orange_led * 0.06 + cyan_led * 1.05, 0.0, 1.0)

        # Metallic, AO, Smoothness -> Unity URP Mask RGBA (R=Metallic, G=AO, B=0, A=Smoothness)
        ao = derive_ao(height, radius_px=6)
        if base_name == "tex_ferrum_work_cloth":
            # Dark stitched leather patches are smoother (~0.40) than matte woven canvas (~0.18)
            leather_mask = np.clip((0.32 - lum) * 4.0, 0.0, 1.0)
            metallic = np.full_like(lum, 0.03)
            smoothness = np.clip(0.18 + leather_mask * 0.24, 0.10, 0.52)
        elif base_name == "tex_ferrum_corroded_copper":
            # Painted hazard stripes are less metallic; bare copper/bronze is highly metallic
            paint_yellow = np.clip((r + g - 2.0 * b - 0.45) * 3.0, 0.0, 1.0)
            rust_verdigris = np.clip((g - r * 0.92 - 0.03) * 5.0, 0.0, 1.0)
            metallic = np.clip(b_met * (1.0 - paint_yellow * 0.65 - rust_verdigris * 0.55) * (0.7 + 0.3 * ao), 0.12, 0.92)
            smoothness = np.clip(b_smooth + (lum - 0.35) * 0.35 - rust_verdigris * 0.22, 0.18, 0.78)
        elif base_name == "tex_ferrum_civic_panel":
            # White/slate painted armor is moderately metallic; glowing cyan glass is glossy dielectric
            metallic = np.clip(b_met * (1.0 - em_mask * 0.88) * (0.8 + 0.2 * ao), 0.05, 0.65)
            smoothness = np.clip(b_smooth * (1.0 - em_mask) + em_mask * 0.90 + (lum - 0.5) * 0.16, 0.28, 0.92)
        else:
            metallic = np.clip(b_met * (1.0 - em_mask * 0.90) * (0.72 + 0.28 * ao), 0.02, 0.95)
            smoothness = np.clip(b_smooth + (lum - 0.35) * 0.28 + em_mask * 0.32, 0.14, 0.88)

        roughness = np.clip(1.0 - smoothness, 0.08, 0.92)

        # Save Albedo, Normal, Metallic(RGBA), Roughness(RGB), and Emissive(RGB if applicable)
        albedo_u8 = np.clip(rgb * 255.0, 0, 255).astype(np.uint8)
        normal_u8 = sobel_normal_map(height, strength=n_str)
        mask_rgba = np.stack([
            np.clip(metallic * 255.0, 0, 255).astype(np.uint8),
            np.clip(ao * 255.0, 0, 255).astype(np.uint8),
            np.zeros((1024, 1024), dtype=np.uint8),
            np.clip(smoothness * 255.0, 0, 255).astype(np.uint8),
        ], axis=-1)
        rough_u8 = np.clip(roughness * 255.0, 0, 255).astype(np.uint8)
        rough_rgb = np.stack([rough_u8, rough_u8, rough_u8], axis=-1)

        save_png(albedo_u8, os.path.join(TEX_DIR, f"{base_name}_albedo.png"), "RGB", "albedo")
        save_png(normal_u8, os.path.join(TEX_DIR, f"{base_name}_normal.png"), "RGB", "normal")
        save_png(mask_rgba, os.path.join(TEX_DIR, f"{base_name}_metallic.png"), "RGBA", "metallic")
        save_png(rough_rgb, os.path.join(TEX_DIR, f"{base_name}_roughness.png"), "RGB", "roughness")

        em_u8 = None
        if em_rgb is not None:
            em_u8 = np.clip(em_rgb * 255.0, 0, 255).astype(np.uint8)
            save_png(em_u8, os.path.join(TEX_DIR, f"{base_name}_emissive.png"), "RGB", "emissive")

        qa_thumbs.append((base_name, albedo_u8, normal_u8, mask_rgba[..., 0], em_u8))
        print(f"  [PBR] Built {base_name} (1024x1024, emissive={em_rgb is not None})", flush=True)

    # -------------------------------------------------------------------------
    # 5 Procedural High-Craft 512x512 Accent PBR Sets (so 100% of materials use
    # real PBR textures in Models/FerrumIX/Textures/ — ZERO flat shaders!)
    # -------------------------------------------------------------------------
    _generate_accent_pbr_sets()

    # Build quick visual verification strip of the 7 core PBR sets
    _save_texture_qa_sheet(qa_thumbs, os.path.join(QA_DIR, "_qa_pbr_textures_sheet.png"))
    print(f"[STEP 1 COMPLETE] All PBR textures & .meta files saved to {TEX_DIR}", flush=True)


def _tile_noise(sz: int, freq: int, seed: int) -> np.ndarray:
    rng = np.random.default_rng(seed)
    grid = rng.random((freq, freq), dtype=np.float32)
    im = Image.fromarray((grid * 255).astype(np.uint8), "L").resize((sz, sz), Image.Resampling.BICUBIC)
    return np.asarray(im, dtype=np.float32) / 255.0


def _fbm_tile(sz: int, base_freq: int, octaves: int, seed: int) -> np.ndarray:
    acc = np.zeros((sz, sz), dtype=np.float32)
    amp = 0.5
    tot = 0.0
    for i in range(octaves):
        acc += _tile_noise(sz, base_freq * (2 ** i), seed + i * 31) * amp
        tot += amp
        amp *= 0.5
    return acc / max(tot, 1e-6)


def _save_accent_set(name: str, alb: np.ndarray, hgt: np.ndarray, met: np.ndarray, smo: np.ndarray, em: np.ndarray = None, n_str: float = 2.0):
    sz = alb.shape[0]
    ao = derive_ao(hgt, radius_px=4)
    alb_u8 = np.clip(alb * 255.0, 0, 255).astype(np.uint8)
    nrm_u8 = sobel_normal_map(hgt, strength=n_str)
    mask_rgba = np.stack([
        np.clip(met * 255.0, 0, 255).astype(np.uint8),
        np.clip(ao * 255.0, 0, 255).astype(np.uint8),
        np.zeros((sz, sz), dtype=np.uint8),
        np.clip(smo * 255.0, 0, 255).astype(np.uint8),
    ], axis=-1)
    rgh = np.clip((1.0 - smo) * 255.0, 0, 255).astype(np.uint8)
    rgh_rgb = np.stack([rgh, rgh, rgh], axis=-1)

    save_png(alb_u8, os.path.join(TEX_DIR, f"{name}_albedo.png"), "RGB", "albedo")
    save_png(nrm_u8, os.path.join(TEX_DIR, f"{name}_normal.png"), "RGB", "normal")
    save_png(mask_rgba, os.path.join(TEX_DIR, f"{name}_metallic.png"), "RGBA", "metallic")
    save_png(rgh_rgb, os.path.join(TEX_DIR, f"{name}_roughness.png"), "RGB", "roughness")
    if em is not None:
        save_png(np.clip(em * 255.0, 0, 255).astype(np.uint8), os.path.join(TEX_DIR, f"{name}_emissive.png"), "RGB", "emissive")
    print(f"  [PBR-ACCENT] Built {name} ({sz}x{sz}, emissive={em is not None})", flush=True)


def _generate_accent_pbr_sets():
    sz = 512
    yy, xx = np.mgrid[0:sz, 0:sz].astype(np.float32) / sz

    # 1. Brushed Anunnaki Antique Gold Trim (vault clasps, checkpoint clamps, beacon filigree)
    n_fine = _fbm_tile(sz, 16, 4, 101)
    brush = np.sin(yy * 2.0 * math.pi * 64.0 + n_fine * 3.0) * 0.04 + n_fine * 0.16
    alb = np.stack([
        np.clip(0.84 + brush * 0.45, 0.55, 0.98),
        np.clip(0.65 + brush * 0.40, 0.40, 0.85),
        np.clip(0.24 + brush * 0.25, 0.12, 0.44),
    ], axis=-1)
    _save_accent_set(
        "tex_ferrum_gold_trim", alb, np.clip(0.5 + brush * 2.0, 0, 1),
        np.full((sz, sz), 0.92, np.float32), np.clip(0.72 + brush * 0.5, 0.5, 0.88), None, 1.6
    )

    # 2. Pure Flowing Incandescent Molten Iron / Furnace Core (lava spouts, crucible magma, siege walker core)
    flow = _fbm_tile(sz, 6, 5, 202)
    ripples = 0.5 + 0.5 * np.sin((yy * 6.0 + flow * 2.4) * math.pi * 2.0)
    heat = np.clip(flow * 0.65 + ripples * 0.35, 0.0, 1.0)
    alb_m = np.stack([
        np.clip(0.75 + heat * 0.25, 0.0, 1.0),
        np.clip(0.18 + (heat ** 1.3) * 0.74, 0.0, 1.0),
        np.clip(0.02 + (heat ** 3.0) * 0.48, 0.0, 1.0),
    ], axis=-1)
    em_m = np.stack([
        np.clip(0.85 + heat * 0.15, 0.0, 1.0),
        np.clip(0.24 + (heat ** 1.2) * 0.72, 0.0, 1.0),
        np.clip(0.03 + (heat ** 2.6) * 0.52, 0.0, 1.0),
    ], axis=-1)
    _save_accent_set(
        "tex_ferrum_emissive_molten", alb_m, heat,
        np.full((sz, sz), 0.05, np.float32), np.full((sz, sz), 0.68, np.float32), em_m, 2.2
    )

    # 3. Holographic Cyan-Turquoise Energy Core / Bio-Scanner / Railgun Coils / Extraction Core
    n_c = _fbm_tile(sz, 12, 4, 303)
    scan = 0.78 + 0.22 * np.sin(yy * 2.0 * math.pi * 32.0)
    grid = np.clip((np.abs(np.sin(xx * math.pi * 16.0)) * np.abs(np.sin(yy * math.pi * 16.0))) ** 0.22, 0.55, 1.0)
    pulse = np.clip(scan * grid * (0.82 + 0.18 * n_c), 0.2, 1.0)
    alb_c = np.stack([pulse * 0.12, pulse * 0.88, pulse * 1.00], axis=-1)
    em_c = np.stack([pulse * 0.14, pulse * 0.94, pulse * 1.00], axis=-1)
    _save_accent_set(
        "tex_ferrum_emissive_cyan", alb_c, pulse,
        np.full((sz, sz), 0.10, np.float32), np.full((sz, sz), 0.88, np.float32), em_c, 1.2
    )

    # 4. Luminous Toxic Acid Emerald Fluid (Smog Drone canisters & Acid Pipe Wall sludge cascades)
    n_e = _fbm_tile(sz, 8, 4, 404)
    bub = np.clip(np.sin(xx * math.pi * 10.0 + n_e * 5.0) * np.cos(yy * math.pi * 10.0 + n_e * 5.0) * 0.5 + 0.5, 0, 1)
    acid = np.clip(0.55 + n_e * 0.30 + bub * 0.25, 0.25, 1.0)
    alb_e = np.stack([acid * 0.14, acid * 0.92, acid * 0.28], axis=-1)
    em_e = np.stack([acid * 0.15, acid * 1.00, acid * 0.32], axis=-1)
    _save_accent_set(
        "tex_ferrum_emissive_emerald", alb_e, acid,
        np.full((sz, sz), 0.05, np.float32), np.full((sz, sz), 0.84, np.float32), em_e, 1.8
    )

    # 5. Warm Realistic Human Skin (Dra. Neda & Operário faces/hands)
    n_s = _fbm_tile(sz, 24, 4, 505)
    alb_s = np.stack([
        np.clip(0.76 + (n_s - 0.5) * 0.08, 0.60, 0.86),
        np.clip(0.56 + (n_s - 0.5) * 0.07, 0.44, 0.66),
        np.clip(0.44 + (n_s - 0.5) * 0.06, 0.34, 0.54),
    ], axis=-1)
    _save_accent_set(
        "tex_ferrum_skin_human", alb_s, n_s,
        np.full((sz, sz), 0.0, np.float32), np.full((sz, sz), 0.34, np.float32), None, 0.8
    )


def _save_texture_qa_sheet(thumbs, out_path):
    tile = 220
    cols = 4  # Albedo, Normal, Metallic, Emissive
    rows = len(thumbs)
    pad = 8
    header = 34
    canvas = Image.new("RGB", (cols * (tile + pad) + pad + 210, rows * (tile + pad) + pad + header), (18, 19, 22))
    draw = ImageDraw.Draw(canvas)
    headers = ["TEXTURE SET", "ALBEDO (Seamless)", "NORMAL (Sobel)", "METALLIC", "EMISSIVE"]
    draw.text((12, 10), headers[0], fill=(235, 190, 110))
    for c_i, h_txt in enumerate(headers[1:]):
        draw.text((210 + pad + c_i * (tile + pad), 10), h_txt, fill=(210, 220, 230))

    for r_i, (name, alb, nrm, met, em) in enumerate(thumbs):
        y = header + pad + r_i * (tile + pad)
        draw.text((12, y + tile // 2 - 8), name.replace("tex_ferrum_", ""), fill=(230, 230, 235))
        imgs = [
            Image.fromarray(alb, "RGB"),
            Image.fromarray(nrm, "RGB"),
            Image.fromarray(met, "L").convert("RGB"),
            Image.fromarray(em, "RGB") if em is not None else Image.new("RGB", (tile, tile), (10, 10, 12)),
        ]
        for c_i, im in enumerate(imgs):
            x = 210 + pad + c_i * (tile + pad)
            canvas.paste(im.resize((tile, tile), Image.Resampling.LANCZOS), (x, y))
    canvas.save(out_path)
    print(f"  [QA] Saved PBR texture verification sheet: {out_path}", flush=True)


# =============================================================================
# PART 2: PBR MATERIAL LIBRARY, AAA BMESH TOOLKIT & UNITY FBX EXPORT PIPELINE
# =============================================================================
MAT_IRON        = 0   # tex_ferrum_riveted_iron
MAT_SLAG        = 1   # tex_ferrum_molten_slag (glowing lava fissures)
MAT_COPPER      = 2   # tex_ferrum_corroded_copper (bronze + hazard stripe band)
MAT_ACID_GRATE  = 3   # tex_ferrum_acid_grate (corroded grate + emerald acid)
MAT_CIVIC       = 4   # tex_ferrum_civic_panel (white/slate hull + cyan glass)
MAT_HAZARD      = 5   # tex_ferrum_hazard_armor (charcoal hex armor + orange/cyan LED)
MAT_CLOTH       = 6   # tex_ferrum_work_cloth (dark leather / ochre / white cloth)
MAT_GOLD        = 7   # tex_ferrum_gold_trim (brushed Anunnaki antique gold)
MAT_GLOW_MOLTEN = 8   # tex_ferrum_emissive_molten (pure glowing liquid iron/magma)
MAT_GLOW_CYAN   = 9   # tex_ferrum_emissive_cyan (hologram / energy core / plasma arc)
MAT_GLOW_ACID   = 10  # tex_ferrum_emissive_emerald (toxic emerald liquid / optic eye)
MAT_SKIN        = 11  # tex_ferrum_skin_human (warm realistic human skin)

# UV Sub-Region tags (stored in bmesh face int layer "uv_zone")
UV_DEFAULT      = 0
UV_CLOTH_WHITE  = 1   # tex_ferrum_work_cloth off-white weathered medical cloth
UV_CLOTH_DARK   = 2   # tex_ferrum_work_cloth dark charcoal stitched leather
UV_CLOTH_OCHRE  = 3   # tex_ferrum_work_cloth burnt ochre utility canvas
UV_HAZARD_BAND  = 4   # tex_ferrum_corroded_copper diagonal yellow-black hazard stripe
UV_COPPER_CLEAN = 5   # tex_ferrum_corroded_copper oxidized bronze/copper (no hazard band)

MAT_DEFS = [
    ("MAT_Ferrum_RivetedIron",    "tex_ferrum_riveted_iron",     0.0, 1.0),
    ("MAT_Ferrum_MoltenSlag",     "tex_ferrum_molten_slag",      5.2, 1.15),
    ("MAT_Ferrum_CorrodedCopper", "tex_ferrum_corroded_copper",  0.0, 1.0),
    ("MAT_Ferrum_AcidGrate",      "tex_ferrum_acid_grate",       4.4, 1.1),
    ("MAT_Ferrum_CivicPanel",     "tex_ferrum_civic_panel",      3.6, 0.95),
    ("MAT_Ferrum_HazardArmor",    "tex_ferrum_hazard_armor",     4.6, 1.0),
    ("MAT_Ferrum_WorkCloth",      "tex_ferrum_work_cloth",       0.0, 0.9),
    ("MAT_Ferrum_GoldTrim",       "tex_ferrum_gold_trim",        0.0, 0.75),
    ("MAT_Ferrum_GlowMolten",     "tex_ferrum_emissive_molten",  8.0, 0.8),
    ("MAT_Ferrum_GlowCyan",       "tex_ferrum_emissive_cyan",    6.5, 0.5),
    ("MAT_Ferrum_GlowEmerald",    "tex_ferrum_emissive_emerald", 5.8, 0.7),
    ("MAT_Ferrum_HumanSkin",      "tex_ferrum_skin_human",       0.0, 0.45),
]


def load_image_cached(path: str, colorspace: str = "sRGB"):
    name = os.path.basename(path)
    img = bpy.data.images.get(name)
    if img is None:
        img = bpy.data.images.load(path, check_existing=True)
    img.colorspace_settings.name = colorspace
    return img


def build_ferrum_material_library():
    """Creates all 12 Principled BSDF materials linked via ShaderNodeTexImage to Models/FerrumIX/Textures/."""
    mats = []
    for mat_name, tex_base, em_strength, normal_str in MAT_DEFS:
        mat = bpy.data.materials.get(mat_name)
        if mat is not None:
            mats.append(mat)
            continue
        mat = bpy.data.materials.new(name=mat_name)
        mat.use_nodes = True
        nt = mat.node_tree
        nt.nodes.clear()

        out = nt.nodes.new("ShaderNodeOutputMaterial")
        out.location = (520, 0)
        bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
        bsdf.location = (180, 0)
        nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])

        # 1. Albedo (sRGB) -> Base Color
        p_alb = os.path.join(TEX_DIR, f"{tex_base}_albedo.png")
        n_alb = nt.nodes.new("ShaderNodeTexImage")
        n_alb.location = (-320, 320)
        n_alb.image = load_image_cached(p_alb, "sRGB")
        nt.links.new(n_alb.outputs["Color"], bsdf.inputs["Base Color"])

        # 2. Metallic (Non-Color, R channel = Metallic, G = AO, A = Smoothness)
        p_met = os.path.join(TEX_DIR, f"{tex_base}_metallic.png")
        n_met = nt.nodes.new("ShaderNodeTexImage")
        n_met.location = (-520, 60)
        n_met.image = load_image_cached(p_met, "Non-Color")
        sep = nt.nodes.new("ShaderNodeSeparateColor")
        sep.location = (-200, 60)
        nt.links.new(n_met.outputs["Color"], sep.inputs["Color"])
        nt.links.new(sep.outputs["Red"], bsdf.inputs["Metallic"])

        # 3. Roughness (Non-Color) -> Roughness
        p_rgh = os.path.join(TEX_DIR, f"{tex_base}_roughness.png")
        n_rgh = nt.nodes.new("ShaderNodeTexImage")
        n_rgh.location = (-320, -180)
        n_rgh.image = load_image_cached(p_rgh, "Non-Color")
        nt.links.new(n_rgh.outputs["Color"], bsdf.inputs["Roughness"])

        # 4. Normal Map (Non-Color) -> NormalMap -> Normal
        p_nrm = os.path.join(TEX_DIR, f"{tex_base}_normal.png")
        n_nrm = nt.nodes.new("ShaderNodeTexImage")
        n_nrm.location = (-520, -440)
        n_nrm.image = load_image_cached(p_nrm, "Non-Color")
        nmap = nt.nodes.new("ShaderNodeNormalMap")
        nmap.location = (-200, -440)
        nmap.inputs["Strength"].default_value = normal_str
        nt.links.new(n_nrm.outputs["Color"], nmap.inputs["Color"])
        nt.links.new(nmap.outputs["Normal"], bsdf.inputs["Normal"])

        # 5. Emissive (sRGB, optional) -> Emission Color + Strength
        p_emi = os.path.join(TEX_DIR, f"{tex_base}_emissive.png")
        if em_strength > 0.0 and os.path.exists(p_emi):
            n_emi = nt.nodes.new("ShaderNodeTexImage")
            n_emi.location = (-320, -700)
            n_emi.image = load_image_cached(p_emi, "sRGB")
            nt.links.new(n_emi.outputs["Color"], bsdf.inputs["Emission Color"])
            bsdf.inputs["Emission Strength"].default_value = em_strength
        else:
            bsdf.inputs["Emission Strength"].default_value = 0.0

        mats.append(mat)
    return mats


# -----------------------------------------------------------------------------
# AAA BMESH BUILDER CLASS (Clean, Fast, Multi-Material, UV-Zone Aware)
# -----------------------------------------------------------------------------
class FerrumMeshBuilder:
    def __init__(self, name: str, uv_scale: float = 0.45):
        self.name = name
        self.uv_scale = uv_scale
        self.bm = bmesh.new()
        self.zone_layer = self.bm.faces.layers.int.new("uv_zone")
        self.scale_layer = self.bm.faces.layers.float.new("uv_scale")

    def _tag_faces(self, faces, mat_idx: int, smooth: bool = True, uv_zone: int = UV_DEFAULT, uv_scale: float = None):
        sc = self.uv_scale if uv_scale is None else uv_scale
        # Default clean copper when using MAT_COPPER unless explicitly requesting hazard stripes
        if mat_idx == MAT_COPPER and uv_zone == UV_DEFAULT:
            uv_zone = UV_COPPER_CLEAN
        for f in faces:
            if not f.is_valid:
                continue
            f.material_index = mat_idx
            f.smooth = smooth
            f[self.zone_layer] = uv_zone
            f[self.scale_layer] = sc

    def _make_xform(self, pos=(0, 0, 0), rot=(0, 0, 0), scale=(1, 1, 1)) -> Matrix:
        m = Matrix.Translation(Vector(pos))
        if rot != (0, 0, 0):
            m = m @ Euler(rot, "XYZ").to_matrix().to_4x4()
        if scale != (1, 1, 1):
            m = m @ Matrix.Diagonal((scale[0], scale[1], scale[2], 1.0))
        return m

    def add_box(self, size, pos=(0, 0, 0), rot=(0, 0, 0), mat=MAT_IRON, bevel=0.0, bevel_segs=2,
                smooth=True, uv_zone=UV_DEFAULT, uv_scale=None, taper_top=1.0):
        """Chamfered/beveled armored plate or tapered block."""
        sx, sy, sz = size
        ret = bmesh.ops.create_cube(self.bm, size=1.0)
        verts = ret["verts"]
        for v in verts:
            v.co.x *= sx
            v.co.y *= sy
            v.co.z *= sz
            if taper_top != 1.0 and v.co.z > 0.0:
                v.co.x *= taper_top
                v.co.y *= taper_top
        faces = list({f for v in verts for f in v.link_faces})
        edges = list({e for v in verts for e in v.link_edges})
        if bevel > 1e-5:
            max_b = min(sx, sy, sz) * 0.38
            bv = bmesh.ops.bevel(
                self.bm, geom=edges, offset=min(bevel, max_b), offset_type="OFFSET",
                segments=bevel_segs, profile=0.5, affect="EDGES", clamp_overlap=True
            )
            all_verts = [v for v in (set(verts) | set(bv["verts"])) if v.is_valid]
            faces = list({f for v in all_verts for f in v.link_faces if f.is_valid})
        else:
            all_verts = [v for v in verts if v.is_valid]

        m = self._make_xform(pos, rot)
        bmesh.ops.transform(self.bm, matrix=m, verts=all_verts)
        self._tag_faces(faces, mat, smooth=smooth, uv_zone=uv_zone, uv_scale=uv_scale)
        return all_verts

    def add_cyl(self, r1, r2, depth, segs=16, pos=(0, 0, 0), rot=(0, 0, 0), scale=(1, 1, 1), mat=MAT_IRON,
                cap_ends=True, bevel=0.0, smooth=True, uv_zone=UV_DEFAULT, uv_scale=None):
        ret = bmesh.ops.create_cone(
            self.bm, cap_ends=cap_ends, cap_tris=False, segments=segs,
            radius1=r1, radius2=r2, depth=depth
        )
        verts = ret["verts"]
        faces = list({f for v in verts for f in v.link_faces})
        if bevel > 1e-5 and cap_ends:
            cap_edges = [e for e in {e for v in verts for e in v.link_edges}
                         if abs(e.verts[0].co.z - e.verts[1].co.z) < 1e-4]
            if cap_edges:
                bv = bmesh.ops.bevel(
                    self.bm, geom=cap_edges, offset=min(bevel, min(r1, r2, depth) * 0.32),
                    offset_type="OFFSET", segments=2, profile=0.5, affect="EDGES", clamp_overlap=True
                )
                verts = [v for v in (set(verts) | set(bv["verts"])) if v.is_valid]
                faces = list({f for v in verts for f in v.link_faces if f.is_valid})
        else:
            verts = [v for v in verts if v.is_valid]
        m = self._make_xform(pos, rot, scale)
        bmesh.ops.transform(self.bm, matrix=m, verts=verts)
        self._tag_faces(faces, mat, smooth=smooth, uv_zone=uv_zone, uv_scale=uv_scale)
        return verts

    def add_sphere(self, radius, u_segs=18, v_segs=12, pos=(0, 0, 0), rot=(0, 0, 0), scale=(1, 1, 1),
                   mat=MAT_IRON, smooth=True, uv_zone=UV_DEFAULT, uv_scale=None):
        ret = bmesh.ops.create_uvsphere(self.bm, u_segments=u_segs, v_segments=v_segs, radius=radius)
        verts = ret["verts"]
        faces = list({f for v in verts for f in v.link_faces})
        m = self._make_xform(pos, rot, scale)
        bmesh.ops.transform(self.bm, matrix=m, verts=verts)
        self._tag_faces(faces, mat, smooth=smooth, uv_zone=uv_zone, uv_scale=uv_scale)
        return verts

    def add_icosphere(self, radius, subdivisions=2, pos=(0, 0, 0), rot=(0, 0, 0), scale=(1, 1, 1),
                      mat=MAT_IRON, smooth=False, uv_zone=UV_DEFAULT, uv_scale=None):
        ret = bmesh.ops.create_icosphere(self.bm, subdivisions=subdivisions, radius=radius)
        verts = ret["verts"]
        faces = list({f for v in verts for f in v.link_faces})
        m = self._make_xform(pos, rot, scale)
        bmesh.ops.transform(self.bm, matrix=m, verts=verts)
        self._tag_faces(faces, mat, smooth=smooth, uv_zone=uv_zone, uv_scale=uv_scale)
        return verts

    def add_torus(self, major_r, minor_r, maj_segs=28, min_segs=12, pos=(0, 0, 0), rot=(0, 0, 0),
                  mat=MAT_COPPER, arc_rad=2.0 * math.pi, smooth=True, uv_zone=UV_DEFAULT, uv_scale=None):
        closed = abs(arc_rad - 2.0 * math.pi) < 1e-3
        rings = []
        steps = maj_segs if closed else maj_segs + 1
        for i in range(steps):
            a = (i / maj_segs) * arc_rad
            ca, sa = math.cos(a), math.sin(a)
            ring = []
            for j in range(min_segs):
                b = (j / min_segs) * 2.0 * math.pi
                cb, sb = math.cos(b), math.sin(b)
                rr = major_r + minor_r * cb
                v = self.bm.verts.new((rr * ca, rr * sa, minor_r * sb))
                ring.append(v)
            rings.append(ring)

        faces = []
        n_rings = len(rings)
        for i in range(n_rings if closed else n_rings - 1):
            rA = rings[i]
            rB = rings[(i + 1) % n_rings]
            for j in range(min_segs):
                jn = (j + 1) % min_segs
                faces.append(self.bm.faces.new((rA[j], rB[j], rB[jn], rA[jn])))
        if not closed:
            faces.append(self.bm.faces.new(list(reversed(rings[0]))))
            faces.append(self.bm.faces.new(rings[-1]))

        all_verts = [v for r in rings for v in r]
        m = self._make_xform(pos, rot)
        bmesh.ops.transform(self.bm, matrix=m, verts=all_verts)
        self._tag_faces(faces, mat, smooth=smooth, uv_zone=uv_zone, uv_scale=uv_scale)
        return all_verts

    def add_lathe(self, profile_rz, segs=20, pos=(0, 0, 0), rot=(0, 0, 0), scale=(1, 1, 1),
                  mat=MAT_IRON, cap_bottom=True, cap_top=True, smooth=True, uv_zone=UV_DEFAULT, uv_scale=None):
        """Revolves a list of (radius, z) profile points around local Z axis."""
        rings = []
        for r, z in profile_rz:
            r_safe = max(r, 1e-4)
            ring = []
            for i in range(segs):
                a = (i / segs) * 2.0 * math.pi
                ring.append(self.bm.verts.new((r_safe * math.cos(a), r_safe * math.sin(a), z)))
            rings.append(ring)

        faces = []
        for k in range(len(rings) - 1):
            rA, rB = rings[k], rings[k + 1]
            for i in range(segs):
                inext = (i + 1) % segs
                faces.append(self.bm.faces.new((rA[i], rA[inext], rB[inext], rB[i])))

        if cap_bottom and len(rings[0]) >= 3:
            faces.append(self.bm.faces.new(list(reversed(rings[0]))))
        if cap_top and len(rings[-1]) >= 3:
            faces.append(self.bm.faces.new(rings[-1]))

        all_verts = [v for r in rings for v in r]
        m = self._make_xform(pos, rot, scale)
        bmesh.ops.transform(self.bm, matrix=m, verts=all_verts)
        self._tag_faces(faces, mat, smooth=smooth, uv_zone=uv_zone, uv_scale=uv_scale)
        return all_verts

    def add_tube_between(self, p0, p1, r0, r1=None, segs=12, mat=MAT_IRON, cap_ends=True,
                         smooth=True, uv_zone=UV_DEFAULT, uv_scale=None):
        """Cylinder/frustum aligned precisely from 3D point p0 to p1."""
        v0, v1 = Vector(p0), Vector(p1)
        diff = v1 - v0
        length = diff.length
        if length < 1e-5:
            return []
        if r1 is None:
            r1 = r0
        mid = (v0 + v1) * 0.5
        quat = Vector((0, 0, 1)).rotation_difference(diff.normalized())
        ret = bmesh.ops.create_cone(
            self.bm, cap_ends=cap_ends, cap_tris=False, segments=segs,
            radius1=r0, radius2=r1, depth=length
        )
        verts = ret["verts"]
        faces = list({f for v in verts for f in v.link_faces})
        m = Matrix.Translation(mid) @ quat.to_matrix().to_4x4()
        bmesh.ops.transform(self.bm, matrix=m, verts=verts)
        self._tag_faces(faces, mat, smooth=smooth, uv_zone=uv_zone, uv_scale=uv_scale)
        return verts

    def add_beam_between(self, p0, p1, w, h, mat=MAT_IRON, bevel=0.0, uv_zone=UV_DEFAULT, uv_scale=None):
        """Oriented rectangular steel beam from p0 to p1."""
        v0, v1 = Vector(p0), Vector(p1)
        diff = v1 - v0
        length = diff.length
        if length < 1e-5:
            return []
        mid = (v0 + v1) * 0.5
        quat = Vector((0, 0, 1)).rotation_difference(diff.normalized())
        eul = quat.to_euler("XYZ")
        return self.add_box((w, h, length), pos=mid, rot=(eul.x, eul.y, eul.z),
                            mat=mat, bevel=bevel, bevel_segs=1, uv_zone=uv_zone, uv_scale=uv_scale)

    def add_sculpted_limb(self, p0, p1, r0, r_mid, r1, segs=14, mat=MAT_HAZARD,
                          uv_zone=UV_DEFAULT, uv_scale=None, squash_y=1.0):
        """Smooth organic/anatomical 5-ring tapered segment from p0 to p1."""
        v0, v1 = Vector(p0), Vector(p1)
        diff = v1 - v0
        L = diff.length
        if L < 1e-5:
            return []
        quat = Vector((0, 0, 1)).rotation_difference(diff.normalized())
        prof = [
            (r0 * 0.85, -L * 0.50),
            (r0 * 1.02, -L * 0.36),
            (r_mid,      0.0),
            (r1 * 1.02,  L * 0.36),
            (r1 * 0.85,  L * 0.50),
        ]
        mid = (v0 + v1) * 0.5
        eul = quat.to_euler("XYZ")
        return self.add_lathe(prof, segs=segs, pos=mid, rot=(eul.x, eul.y, eul.z),
                              scale=(1.0, squash_y, 1.0), mat=mat, smooth=True,
                              uv_zone=uv_zone, uv_scale=uv_scale)

    def add_flanged_pipe(self, pts, radius, segs=12, mat=MAT_COPPER, flange_mat=MAT_IRON,
                         flange_every=1, uv_zone=UV_COPPER_CLEAN):
        """Smoothly elbowed industrial pipeline with bolted collar flanges at bends."""
        pts = [Vector(p) for p in pts]
        if len(pts) < 2:
            return
        # Build rounded corner points
        dense = [pts[0]]
        for i in range(1, len(pts) - 1):
            p_prev, p_cur, p_next = pts[i - 1], pts[i], pts[i + 1]
            d1 = (p_prev - p_cur)
            d2 = (p_next - p_cur)
            r_bend = min(radius * 2.2, d1.length * 0.35, d2.length * 0.35)
            if r_bend > radius * 0.35:
                a = p_cur + d1.normalized() * r_bend
                b = p_cur + d2.normalized() * r_bend
                for t in (0.0, 0.33, 0.67, 1.0):
                    # Quadratic Bezier elbow
                    q = (1 - t) ** 2 * a + 2 * (1 - t) * t * p_cur + (t ** 2) * b
                    dense.append(q)
            else:
                dense.append(p_cur)
        dense.append(pts[-1])

        # Sweep circular cross-sections along dense polyline
        rings = []
        prev_up = Vector((0, 0, 1))
        for idx, p in enumerate(dense):
            if idx == 0:
                tang = (dense[1] - dense[0]).normalized()
            elif idx == len(dense) - 1:
                tang = (dense[-1] - dense[-2]).normalized()
            else:
                tang = ((dense[idx + 1] - dense[idx]).normalized() + (dense[idx] - dense[idx - 1]).normalized())
                if tang.length < 1e-5:
                    tang = (dense[idx + 1] - dense[idx]).normalized()
                else:
                    tang.normalize()
            if abs(tang.dot(prev_up)) > 0.94:
                prev_up = Vector((1, 0, 0)) if abs(tang.x) < 0.8 else Vector((0, 1, 0))
            side = tang.cross(prev_up).normalized()
            up = side.cross(tang).normalized()
            prev_up = up
            ring = []
            for j in range(segs):
                ang = (j / segs) * 2.0 * math.pi
                offset = (side * math.cos(ang) + up * math.sin(ang)) * radius
                ring.append(self.bm.verts.new(p + offset))
            rings.append(ring)

        faces = []
        for k in range(len(rings) - 1):
            rA, rB = rings[k], rings[k + 1]
            for j in range(segs):
                jn = (j + 1) % segs
                faces.append(self.bm.faces.new((rA[j], rA[jn], rB[jn], rB[j])))
        faces.append(self.bm.faces.new(list(reversed(rings[0]))))
        faces.append(self.bm.faces.new(rings[-1]))
        self._tag_faces(faces, mat, smooth=True, uv_zone=uv_zone)

        # Add bolted collar flanges along straight segments & endpoints
        for i in range(len(pts) - 1):
            d = pts[i + 1] - pts[i]
            L = d.length
            if L < radius * 2.5:
                continue
            dn = d.normalized()
            for frac in (0.12, 0.5, 0.88):
                if frac == 0.5 and L < radius * 8.0:
                    continue
                fp = pts[i] + dn * (L * frac)
                self.add_tube_between(fp - dn * radius * 0.28, fp + dn * radius * 0.28,
                                      radius * 1.42, radius * 1.42, segs=max(10, segs),
                                      mat=flange_mat, smooth=True)

    def add_catenary_cable(self, p0, p1, sag, radius, steps=12, segs=8, mat=MAT_IRON):
        v0, v1 = Vector(p0), Vector(p1)
        pts = []
        for i in range(steps + 1):
            t = i / steps
            p = v0.lerp(v1, t)
            p.z -= 4.0 * sag * t * (1.0 - t)
            pts.append(p)
        for i in range(len(pts) - 1):
            self.add_tube_between(pts[i], pts[i + 1], radius, radius, segs=segs, mat=mat, cap_ends=False)

    def add_hydraulic_piston(self, p0, p1, r_outer, mat_body=MAT_COPPER, mat_rod=MAT_GOLD, mat_collar=MAT_IRON):
        """Dual-stage industrial hydraulic piston with clevis joints & polished rod."""
        v0, v1 = Vector(p0), Vector(p1)
        d = v1 - v0
        L = d.length
        if L < 1e-4:
            return
        dn = d.normalized()
        mid = v0 + dn * (L * 0.56)
        self.add_tube_between(v0, mid, r_outer, r_outer, segs=12, mat=mat_body)
        # Collar gland nut
        self.add_tube_between(mid - dn * r_outer * 0.6, mid + dn * r_outer * 0.6,
                              r_outer * 1.28, r_outer * 1.28, segs=12, mat=mat_collar)
        # Inner chrome/gold piston rod
        self.add_tube_between(mid, v1, r_outer * 0.52, r_outer * 0.52, segs=10, mat=mat_rod)
        # Clevis knuckles at ends
        self.add_sphere(r_outer * 1.15, 10, 8, pos=v0, mat=mat_collar)
        self.add_sphere(r_outer * 0.92, 10, 8, pos=v1, mat=mat_collar)

    def add_truss_beam(self, p0, p1, width, height, bays=6, chord_r=None, mat=MAT_IRON, diag_mat=None):
        """Genuine 3D open steel lattice truss girder (4 corner chords + zig-zag bracing)."""
        v0, v1 = Vector(p0), Vector(p1)
        diff = v1 - v0
        L = diff.length
        if L < 1e-4:
            return
        if diag_mat is None:
            diag_mat = mat
        if chord_r is None:
            chord_r = min(width, height) * 0.09
        axis = diff.normalized()
        ref = Vector((0, 0, 1)) if abs(axis.z) < 0.92 else Vector((1, 0, 0))
        right = axis.cross(ref).normalized()
        up = right.cross(axis).normalized()

        hw, hh = width * 0.5, height * 0.5
        corners = [(-hw, -hh), (hw, -hh), (hw, hh), (-hw, hh)]

        # 4 continuous corner chords
        for cx, cy in corners:
            off = right * cx + up * cy
            self.add_beam_between(v0 + off, v1 + off, chord_r * 1.7, chord_r * 1.7, mat=mat)

        # Transverse frames + diagonal zig-zag X-braces
        for b in range(bays + 1):
            t = b / bays
            base = v0 + axis * (L * t)
            pts = [base + right * cx + up * cy for cx, cy in corners]
            for i in range(4):
                self.add_beam_between(pts[i], pts[(i + 1) % 4], chord_r * 1.15, chord_r * 1.15, mat=diag_mat)
            if b < bays:
                base_n = v0 + axis * (L * ((b + 1) / bays))
                pts_n = [base_n + right * cx + up * cy for cx, cy in corners]
                for i in range(4):
                    inext = (i + 1) % 4
                    if (b + i) % 2 == 0:
                        self.add_beam_between(pts[i], pts_n[inext], chord_r * 0.95, chord_r * 0.95, mat=diag_mat)
                    else:
                        self.add_beam_between(pts[inext], pts_n[i], chord_r * 0.95, chord_r * 0.95, mat=diag_mat)

    def add_valve_wheel(self, center, normal, radius, spokes=5, mat=MAT_COPPER, hub_mat=MAT_IRON):
        """Industrial spoke handwheel oriented along normal vector."""
        c = Vector(center)
        n = Vector(normal).normalized()
        quat = Vector((0, 0, 1)).rotation_difference(n)
        eul = quat.to_euler("XYZ")
        rot = (eul.x, eul.y, eul.z)
        self.add_torus(radius, radius * 0.13, 20, 8, pos=c, rot=rot, mat=mat)
        self.add_cyl(radius * 0.22, radius * 0.18, radius * 0.36, 10, pos=c, rot=rot, mat=hub_mat)
        # Stem back into mounting body
        self.add_tube_between(c - n * radius * 0.65, c, radius * 0.12, radius * 0.12, 8, mat=hub_mat)
        # Spokes
        ref = Vector((1, 0, 0)) if abs(n.x) < 0.85 else Vector((0, 1, 0))
        u = n.cross(ref).normalized()
        v = n.cross(u).normalized()
        for i in range(spokes):
            a = (i / spokes) * 2.0 * math.pi
            tip = c + (u * math.cos(a) + v * math.sin(a)) * radius
            self.add_tube_between(c, tip, radius * 0.08, radius * 0.07, 8, mat=mat)

    def add_rivet_row(self, p0, p1, count, radius, mat=MAT_IRON):
        v0, v1 = Vector(p0), Vector(p1)
        for i in range(count):
            t = i / max(1, count - 1) if count > 1 else 0.5
            p = v0.lerp(v1, t)
            self.add_sphere(radius, 8, 6, pos=p, mat=mat, smooth=True)

    def add_glow_vent(self, pos, rot, size, slats=5, mat_frame=MAT_IRON, mat_glow=MAT_GLOW_MOLTEN):
        """Louvered furnace/thermal vent housing with glowing recessed core and armor slats."""
        sx, sy, sz = size
        m = self._make_xform(pos, rot)
        # Back glowing plate
        self.add_box((sx * 0.88, sy * 0.35, sz * 0.88), pos=(m @ Vector((0, sy * 0.18, 0))), rot=rot, mat=mat_glow)
        # Outer border frame (4 bars)
        th = min(sx, sz) * 0.11
        self.add_box((sx, sy, th), pos=(m @ Vector((0, 0, sz * 0.5 - th * 0.5))), rot=rot, mat=mat_frame, bevel=th * 0.25)
        self.add_box((sx, sy, th), pos=(m @ Vector((0, 0, -sz * 0.5 + th * 0.5))), rot=rot, mat=mat_frame, bevel=th * 0.25)
        self.add_box((th, sy, sz), pos=(m @ Vector((sx * 0.5 - th * 0.5, 0, 0))), rot=rot, mat=mat_frame, bevel=th * 0.25)
        self.add_box((th, sy, sz), pos=(m @ Vector((-sx * 0.5 + th * 0.5, 0, 0))), rot=rot, mat=mat_frame, bevel=th * 0.25)
        # Slanted louver slats
        for i in range(slats):
            z_l = -sz * 0.36 + (i / max(1, slats - 1)) * (sz * 0.72)
            slat_rot = (Euler(rot, "XYZ").to_matrix() @ Euler((math.radians(24), 0, 0), "XYZ").to_matrix()).to_euler("XYZ")
            self.add_box((sx * 0.84, sy * 0.65, th * 0.48), pos=(m @ Vector((0, -sy * 0.15, z_l))),
                         rot=(slat_rot.x, slat_rot.y, slat_rot.z), mat=mat_frame)

    def add_pressure_gauge(self, center, normal, radius, mat_body=MAT_COPPER, mat_glow=MAT_GLOW_CYAN, mat_needle=MAT_GOLD):
        """Circular industrial manometer dial with beveled bezel, glowing dial face, ticks & needle."""
        c = Vector(center)
        n = Vector(normal).normalized()
        quat = Vector((0, 0, 1)).rotation_difference(n)
        eul = quat.to_euler("XYZ")
        rot = (eul.x, eul.y, eul.z)
        # Outer cylindrical brass housing
        self.add_cyl(radius, radius * 1.04, radius * 0.45, 20, pos=c - n * radius * 0.15, rot=rot, mat=mat_body, bevel=radius * 0.06)
        # Front bezel torus
        self.add_torus(radius * 0.96, radius * 0.10, 22, 8, pos=c + n * radius * 0.08, rot=rot, mat=MAT_IRON)
        # Glowing glass dial disc
        self.add_cyl(radius * 0.86, radius * 0.86, radius * 0.06, 20, pos=c + n * radius * 0.07, rot=rot, mat=mat_glow)
        # Scale ticks & angled indicator needle
        ref = Vector((0, 0, 1)) if abs(n.z) < 0.85 else Vector((1, 0, 0))
        u = n.cross(ref).normalized()
        v = n.cross(u).normalized()
        for t_i in range(9):
            ang = math.radians(-125 + t_i * 31.25)
            p_in = c + n * radius * 0.12 + (u * math.sin(ang) + v * math.cos(ang)) * (radius * 0.66)
            p_out = c + n * radius * 0.12 + (u * math.sin(ang) + v * math.cos(ang)) * (radius * 0.82)
            self.add_tube_between(p_in, p_out, radius * 0.025, radius * 0.025, 6, mat=MAT_IRON)
        # Needle
        n_ang = math.radians(38)
        tip = c + n * radius * 0.14 + (u * math.sin(n_ang) + v * math.cos(n_ang)) * (radius * 0.72)
        tail = c + n * radius * 0.14 - (u * math.sin(n_ang) + v * math.cos(n_ang)) * (radius * 0.22)
        self.add_tube_between(tail, tip, radius * 0.045, radius * 0.015, 6, mat=mat_needle)
        self.add_sphere(radius * 0.12, 10, 8, pos=c + n * radius * 0.14, mat=mat_needle)

    def add_faceted_crystal(self, center, radius, height, sides=6, pos_rot=(0, 0, 0), mat=MAT_GLOW_CYAN):
        c = Vector(center)
        prof = [
            (radius * 0.05, -height * 0.50),
            (radius * 0.82, -height * 0.28),
            (radius * 1.00,  0.0),
            (radius * 0.88,  height * 0.26),
            (radius * 0.04,  height * 0.50),
        ]
        self.add_lathe(prof, segs=sides, pos=c, rot=pos_rot, mat=mat, smooth=False)

    def apply_triplanar_uvs(self):
        """World-space triplanar box UV projection with clean sub-region remapping for cloth/hazard zones."""
        uv_layer = self.bm.loops.layers.uv.verify()
        for f in self.bm.faces:
            if not f.is_valid:
                continue
            n = f.normal
            ax, ay, az = abs(n.x), abs(n.y), abs(n.z)
            sc = f[self.scale_layer]
            if sc <= 1e-6:
                sc = self.uv_scale
            zone = f[self.zone_layer]

            raw_uvs = []
            for loop in f.loops:
                co = loop.vert.co
                if az >= ax and az >= ay:
                    u, v = co.x * sc, co.y * sc
                elif ax >= ay and ax >= az:
                    u, v = co.y * sc, co.z * sc
                else:
                    u, v = co.x * sc, co.z * sc
                raw_uvs.append((u, v))

            if zone == UV_DEFAULT:
                for loop, (u, v) in zip(f.loops, raw_uvs):
                    loop[uv_layer].uv = (u, v)
            else:
                # Remap cleanly inside target sub-box without crossing panel borders!
                if zone == UV_CLOTH_WHITE:
                    u0, u1, v0, v1 = 0.655, 0.855, 0.565, 0.855
                elif zone == UV_CLOTH_DARK:
                    u0, u1, v0, v1 = 0.155, 0.355, 0.565, 0.825
                elif zone == UV_CLOTH_OCHRE:
                    u0, u1, v0, v1 = 0.155, 0.355, 0.165, 0.445
                elif zone == UV_HAZARD_BAND:
                    u0, u1, v0, v1 = 0.02, 0.98, 0.105, 0.205
                elif zone == UV_COPPER_CLEAN:
                    u0, u1, v0, v1 = 0.04, 0.96, 0.30, 0.96
                else:
                    u0, u1, v0, v1 = 0.0, 1.0, 0.0, 1.0

                # Map face local UVs cleanly inside [u0..u1, v0..v1] using mirrored triangle-wave fold
                du, dv = u1 - u0, v1 - v0
                for loop, (u, v) in zip(f.loops, raw_uvs):
                    # Smooth triangle wave keeps seamless continuity inside patch without sharp jumps!
                    tu = 1.0 - abs((u % 2.0) - 1.0)
                    tv = 1.0 - abs((v % 2.0) - 1.0)
                    loop[uv_layer].uv = (u0 + tu * du, v0 + tv * dv)

    def build_object(self, materials, target_size_xyz=None, fit_mode="height", subsurf_iters=0):
        """
        Converts bmesh into Blender Object, recalculates normals, normalizes to exact dimensions,
        centers X/Y on (0,0) with feet/base planted at Z=0.0, applies smooth shading + auto-smooth.
        fit_mode:
          - 'height': uniform scale so Z == target_z
          - 'xyz': exact non-uniform fit to (target_x, target_y, target_z)
          - 'max_xy_height': uniform scale to target_z, clamped if X/Y > 23.2m (for interactables)
        """
        bmesh.ops.recalc_face_normals(self.bm, faces=self.bm.faces)
        self.apply_triplanar_uvs()

        me = bpy.data.meshes.new(self.name + "_Mesh")
        for m in materials:
            me.materials.append(m)
        self.bm.to_mesh(me)
        self.bm.free()

        obj = bpy.data.objects.new(self.name, me)
        bpy.context.collection.objects.link(obj)

        # Strip unused material slots cleanly WITHOUT letting me.materials.clear() wipe polygon indices!
        used_idx = sorted({p.material_index for p in me.polygons})
        if used_idx and len(used_idx) < len(materials):
            remap = {old_i: new_i for new_i, old_i in enumerate(used_idx)}
            new_indices = [remap[p.material_index] for p in me.polygons]
            kept_mats = [materials[i] for i in used_idx]
            me.materials.clear()
            for km in kept_mats:
                me.materials.append(km)
            for p, ni in zip(me.polygons, new_indices):
                p.material_index = ni
        assert len({p.material_index for p in me.polygons}) == len(me.materials), (
            f"{self.name}: material slot mismatch after stripping!"
        )

        if subsurf_iters > 0:
            bpy.context.view_layer.objects.active = obj
            obj.select_set(True)
            mod = obj.modifiers.new("Subsurf", "SUBSURF")
            mod.levels = subsurf_iters
            mod.render_levels = subsurf_iters
            bpy.ops.object.modifier_apply(modifier=mod.name)

        # Measure raw bounds
        verts = me.vertices
        xs = [v.co.x for v in verts]
        ys = [v.co.y for v in verts]
        zs = [v.co.z for v in verts]
        min_x, max_x = min(xs), max(xs)
        min_y, max_y = min(ys), max(ys)
        min_z, max_z = min(zs), max(zs)
        cx = (min_x + max_x) * 0.5
        cy = (min_y + max_y) * 0.5
        cur_x = max(max_x - min_x, 1e-4)
        cur_y = max(max_y - min_y, 1e-4)
        cur_z = max(max_z - min_z, 1e-4)

        if target_size_xyz is not None:
            tx, ty, tz = target_size_xyz
            if fit_mode == "xyz":
                sx, sy, sz = tx / cur_x, ty / cur_y, tz / cur_z
            else:
                s = tz / cur_z
                sx = sy = sz = s
        else:
            sx = sy = sz = 1.0

        # Bake centered & grounded coordinates directly into mesh vertices (Scale = 1,1,1, Loc = 0,0,0!)
        for v in verts:
            v.co.x = (v.co.x - cx) * sx
            v.co.y = (v.co.y - cy) * sy
            v.co.z = (v.co.z - min_z) * sz

        me.update()
        # Blender 4.0.2 smooth shading with 48° angle crispness on beveled edges
        if hasattr(me, "use_auto_smooth"):
            me.use_auto_smooth = True
            me.auto_smooth_angle = math.radians(48.0)

        return obj


def export_and_validate_asset(obj, spec: dict):
    """Validates InteractableVisualGuard rules, exports Unity FBX + .fbx.meta, returns telemetry dict."""
    me = obj.data
    me.calc_loop_triangles()
    tri_count = len(me.loop_triangles)
    assert tri_count >= 500, f"{spec['id']} too few tris: {tri_count}"
    assert len(me.uv_layers) >= 1, f"{spec['id']} missing UV layer!"
    assert len(me.materials) >= 1, f"{spec['id']} missing materials!"

    xs = [v.co.x for v in me.vertices]
    ys = [v.co.y for v in me.vertices]
    zs = [v.co.z for v in me.vertices]
    dx = round(max(xs) - min(xs), 3)
    dy = round(max(ys) - min(ys), 3)
    dz = round(max(zs) - min(zs), 3)
    min_z = round(min(zs), 4)

    assert abs(min_z) < 0.01, f"{spec['id']} not grounded at Z=0! min_z={min_z}"
    if spec.get("interactable", False):
        assert dx < 24.0 and dy < 24.0, f"{spec['id']} VIOLATES InteractableVisualGuard (<24m): {dx}x{dy}!"

    # Verify every material uses Principled BSDF with ShaderNodeTexImage in FerrumIX/Textures
    for m in me.materials:
        assert m is not None and m.use_nodes, f"{spec['id']} invalid material {m}"
        tex_nodes = [n for n in m.node_tree.nodes if n.type == "TEX_IMAGE" and n.image is not None]
        assert len(tex_nodes) >= 3, f"{spec['id']} material {m.name} missing PBR ShaderNodeTexImage maps!"

    out_fbx = os.path.join(FERRUM_ROOT, spec["subfolder"], spec["filename"] + ".fbx")
    os.makedirs(os.path.dirname(out_fbx), exist_ok=True)

    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj

    bpy.ops.export_scene.fbx(
        filepath=out_fbx,
        use_selection=True,
        object_types={"MESH"},
        bake_space_transform=True,
        apply_scale_options="FBX_SCALE_ALL",
        axis_forward="-Z",
        axis_up="Y",
        mesh_smooth_type="FACE",
        add_leaf_bones=False,
        path_mode="RELATIVE",
        embed_textures=False,
    )
    write_fbx_meta(out_fbx)
    fbx_kb = round(os.path.getsize(out_fbx) / 1024.0, 1)

    info = {
        "id": spec["id"],
        "name": spec["filename"],
        "title": spec["title"],
        "subfolder": spec["subfolder"],
        "rel_path": f"Game/Assets/Resources/Models/FerrumIX/{spec['subfolder']}/{spec['filename']}.fbx",
        "tris": tri_count,
        "dims_unity_xyz": [dx, dz, dy],  # Unity X=Blender X, Unity Y=Blender Z (height), Unity Z=Blender Y (depth)
        "fbx_kb": fbx_kb,
        "interactable": bool(spec.get("interactable", False)),
        "materials": [m.name for m in me.materials],
    }
    print(
        f"  [OK] {spec['id']} {spec['filename']:38s} | {tri_count:6,d} tris | "
        f"{dx:5.2f}x{dz:5.2f}x{dy:5.2f}m | {fbx_kb:6.1f} KB | [F]={info['interactable']}",
        flush=True,
    )
    return info


# =============================================================================
# SHARED SCULPTED HUMANOID ANATOMY HELPER (AAA Proportions for NPCs & Troopers)
# =============================================================================
def add_sculpted_human_head(b: FerrumMeshBuilder, center, scale=1.0, mat_skin=MAT_SKIN,
                            mat_hair=MAT_CLOTH, hair_style="bun", has_goggles=False):
    """Sculpts an expressive heroic human head with jaw, nose, brow, eyes, ears, lips & hair."""
    c = Vector(center)
    s = scale
    # Cranium + tapered sculpted jaw (lathed ovoid deformed slightly)
    b.add_sphere(0.115 * s, 20, 14, pos=c + Vector((0, 0.008 * s, 0.028 * s)),
                 scale=(0.88, 1.00, 1.05), mat=mat_skin)
    # Jaw & chin sculpt
    b.add_sphere(0.088 * s, 16, 12, pos=c + Vector((0, -0.022 * s, -0.042 * s)),
                 scale=(0.76, 0.92, 0.88), mat=mat_skin)
    # Cheekbones
    for side in (-1, 1):
        b.add_sphere(0.042 * s, 10, 8, pos=c + Vector((side * 0.056 * s, -0.068 * s, -0.008 * s)),
                     scale=(0.9, 0.7, 0.85), mat=mat_skin)
        # Ears
        b.add_sphere(0.026 * s, 10, 8, pos=c + Vector((side * 0.098 * s, 0.012 * s, -0.002 * s)),
                     scale=(0.42, 0.75, 1.25), mat=mat_skin)
    # Brow ridge
    b.add_box((0.125 * s, 0.038 * s, 0.022 * s), pos=c + Vector((0, -0.095 * s, 0.028 * s)),
              mat=mat_skin, bevel=0.008 * s)
    # Sculpted nose bridge & tip
    b.add_box((0.024 * s, 0.042 * s, 0.044 * s), pos=c + Vector((0, -0.106 * s, -0.004 * s)),
              rot=(math.radians(-16), 0, 0), mat=mat_skin, bevel=0.009 * s)
    # Lips
    b.add_sphere(0.028 * s, 10, 8, pos=c + Vector((0, -0.098 * s, -0.052 * s)),
                 scale=(1.35, 0.55, 0.48), mat=mat_skin)
    # Eyes (dark iris sockets + glossy metallic-dark pupils)
    for side in (-1, 1):
        b.add_sphere(0.015 * s, 10, 8, pos=c + Vector((side * 0.036 * s, -0.094 * s, 0.010 * s)),
                     mat=MAT_IRON)
        b.add_sphere(0.008 * s, 8, 6, pos=c + Vector((side * 0.036 * s, -0.106 * s, 0.010 * s)),
                     mat=MAT_GLOW_CYAN if hair_style == "bun" else MAT_COPPER)

    # Hair / Headgear
    if hair_style == "bun":
        # Practical swept-back medical officer hair crown + back bun + side locks
        b.add_sphere(0.122 * s, 18, 12, pos=c + Vector((0, 0.022 * s, 0.042 * s)),
                     scale=(0.94, 1.05, 0.96), mat=mat_hair, uv_zone=UV_CLOTH_DARK)
        # Sculpted back hair bun
        b.add_sphere(0.062 * s, 14, 10, pos=c + Vector((0, 0.132 * s, 0.022 * s)),
                     scale=(0.95, 0.92, 0.90), mat=mat_hair, uv_zone=UV_CLOTH_DARK)
        # Hair tie ring (gold/cyan accent)
        b.add_torus(0.054 * s, 0.010 * s, 14, 8, pos=c + Vector((0, 0.112 * s, 0.024 * s)),
                    rot=(math.radians(82), 0, 0), mat=MAT_GOLD)
        # Swept side framing bangs
        for side in (-1, 1):
            b.add_sculpted_limb(
                c + Vector((side * 0.075 * s, -0.062 * s, 0.075 * s)),
                c + Vector((side * 0.095 * s, 0.035 * s, -0.035 * s)),
                0.026 * s, 0.028 * s, 0.016 * s, 10, mat=mat_hair, uv_zone=UV_CLOTH_DARK
            )
        # Sleek pushed-up medical tactical visor band on forehead
        b.add_torus(0.116 * s, 0.014 * s, 20, 8, pos=c + Vector((0, 0.006 * s, 0.058 * s)),
                    rot=(math.radians(16), 0, 0), mat=MAT_CIVIC)
        b.add_box((0.115 * s, 0.028 * s, 0.028 * s), pos=c + Vector((0, -0.104 * s, 0.062 * s)),
                  rot=(math.radians(-18), 0, 0), mat=MAT_GLOW_CYAN, bevel=0.006 * s)
    elif hair_style == "short_cap":
        # Short weathered foundry hair / dark knit skullcap
        b.add_sphere(0.120 * s, 18, 12, pos=c + Vector((0, 0.016 * s, 0.044 * s)),
                     scale=(0.93, 1.03, 0.92), mat=mat_hair, uv_zone=UV_CLOTH_DARK)
        b.add_torus(0.112 * s, 0.016 * s, 20, 8, pos=c + Vector((0, 0.012 * s, 0.048 * s)),
                    rot=(math.radians(8), 0, 0), mat=MAT_CLOTH, uv_zone=UV_CLOTH_DARK)

    if has_goggles:
        # Chunky brass industrial welding goggles pushed up onto forehead!
        b.add_torus(0.116 * s, 0.015 * s, 20, 8, pos=c + Vector((0, 0.010 * s, 0.056 * s)),
                    rot=(math.radians(12), 0, 0), mat=MAT_CLOTH, uv_zone=UV_CLOTH_DARK)
        for side in (-1, 1):
            g_pos = c + Vector((side * 0.046 * s, -0.106 * s, 0.064 * s))
            b.add_cyl(0.036 * s, 0.032 * s, 0.044 * s, 16, pos=g_pos,
                      rot=(math.radians(74), 0, side * math.radians(-14)), mat=MAT_COPPER, bevel=0.004 * s)
            b.add_cyl(0.026 * s, 0.026 * s, 0.012 * s, 14,
                      pos=g_pos + Vector((side * 0.005 * s, -0.020 * s, 0.006 * s)),
                      rot=(math.radians(74), 0, side * math.radians(-14)), mat=MAT_GLOW_MOLTEN)
        # Bridge bar
        b.add_box((0.040 * s, 0.018 * s, 0.014 * s), pos=c + Vector((0, -0.112 * s, 0.064 * s)), mat=MAT_GOLD)


# =============================================================================
# PART 3A: GROUP 1 — BOSS, MONSTERS & NPCS (5 HERO MODELS)
# =============================================================================

# -----------------------------------------------------------------------------
# F3-01: Boss — Andarilho de Cerco de Ferrum-IX (boss_ferrum_siege_walker.fbx)
# Target: 3.6 x 3.6 x 3.8 m | Quadrupedal heavy siege mech + molten furnace ribs + twin siege cannons
# -----------------------------------------------------------------------------
def build_f3_01_siege_walker(mats):
    b = FerrumMeshBuilder("boss_ferrum_siege_walker", uv_scale=0.55)

    # 1. Central Pelvis & Armored Turret Ring (Z = 1.65..2.05)
    b.add_cyl(0.86, 0.96, 0.34, 16, pos=(0, 0.05, 1.78), mat=MAT_IRON, bevel=0.05)
    b.add_torus(0.92, 0.09, 24, 10, pos=(0, 0.05, 1.94), mat=MAT_COPPER)
    b.add_cyl(0.76, 0.82, 0.22, 16, pos=(0, 0.05, 1.56), mat=MAT_HAZARD, bevel=0.04)
    # Lower slag-deflector belly plate
    b.add_box((1.15, 1.25, 0.26), pos=(0, 0.05, 1.42), mat=MAT_IRON, bevel=0.06, taper_top=1.22)

    # 2. Main Sloped Armored Chassis & Exposed Glowing Furnace Core Ribcage (Z = 1.95..3.05)
    # Inner glowing molten furnace core cylinder + reactor coils!
    b.add_cyl(0.58, 0.54, 0.92, 20, pos=(0, -0.08, 2.38), mat=MAT_GLOW_MOLTEN)
    for rz in (2.10, 2.34, 2.58, 2.78):
        b.add_torus(0.60, 0.045, 22, 10, pos=(0, -0.08, rz), mat=MAT_GOLD)

    # 6 Heavy Curved Forged Iron Thoracic Ribs embracing the molten core!
    for i in range(6):
        ang = math.radians(-115 + i * 46)
        rx = math.sin(ang) * 0.72
        ry = -0.08 - math.cos(ang) * 0.72
        # Curved rib built from 3 angled beveled steel bars
        p_bot = Vector((rx * 0.95, ry * 0.95, 1.92))
        p_mid = Vector((rx * 1.16, ry * 1.16, 2.38))
        p_top = Vector((rx * 0.92, ry * 0.92, 2.86))
        b.add_beam_between(p_bot, p_mid, 0.14, 0.18, mat=MAT_IRON, bevel=0.025)
        b.add_beam_between(p_mid, p_top, 0.14, 0.18, mat=MAT_IRON, bevel=0.025)
        b.add_sphere(0.085, 8, 6, pos=p_mid, mat=MAT_COPPER)

    # Sloped upper hexagonal armored dorsal carapace hood
    b.add_box((1.88, 2.05, 0.44), pos=(0, 0.12, 2.98), rot=(math.radians(8), 0, 0),
              mat=MAT_HAZARD, bevel=0.11, bevel_segs=2, taper_top=0.76)
    b.add_box((1.45, 1.65, 0.24), pos=(0, 0.18, 3.24), rot=(math.radians(6), 0, 0),
              mat=MAT_IRON, bevel=0.06, taper_top=0.72)
    # Anunnaki Gold Dorsal Crest Spine
    b.add_box((0.28, 1.68, 0.22), pos=(0, 0.08, 3.36), rot=(math.radians(8), 0, 0),
              mat=MAT_GOLD, bevel=0.04)
    # Rivet rows along dorsal hood
    for side in (-1, 1):
        b.add_rivet_row((side * 0.68, -0.78, 3.16), (side * 0.68, 0.88, 3.04), 7, 0.036, MAT_GOLD)

    # 3. Armored Front Cockpit Head / Sensor Brow (-Y front!)
    b.add_box((0.96, 0.76, 0.56), pos=(0, -0.96, 2.62), rot=(math.radians(-12), 0, 0),
              mat=MAT_HAZARD, bevel=0.09, taper_top=0.82)
    # Heavy overhanging iron brow hood
    b.add_box((1.06, 0.58, 0.22), pos=(0, -1.04, 2.86), rot=(math.radians(-18), 0, 0),
              mat=MAT_IRON, bevel=0.05)
    # Glowing molten-amber optical slit visor & central sensor lens
    b.add_box((0.76, 0.14, 0.12), pos=(0, -1.32, 2.62), mat=MAT_GLOW_MOLTEN, bevel=0.02)
    b.add_cyl(0.11, 0.09, 0.18, 14, pos=(0, -1.32, 2.62), rot=(math.radians(90), 0, 0), mat=MAT_GOLD)
    b.add_sphere(0.075, 12, 8, pos=(0, -1.39, 2.62), mat=MAT_GLOW_CYAN)
    # Heavy jaw tusks / mandible bumpers
    for side in (-1, 1):
        b.add_box((0.22, 0.42, 0.28), pos=(side * 0.36, -1.16, 2.26), rot=(math.radians(18), 0, side * 0.18),
                  mat=MAT_COPPER, bevel=0.04, uv_zone=UV_HAZARD_BAND)

    # 4. Rear Thermal Reactor Housing & 4 Angled Blast-Furnace Smokestacks (+Y back)
    b.add_box((1.56, 0.92, 1.05), pos=(0, 1.02, 2.48), mat=MAT_IRON, bevel=0.08, taper_top=0.88)
    b.add_glow_vent((0, 1.48, 2.46), (0, 0, math.pi), (1.12, 0.16, 0.66), slats=5,
                    mat_frame=MAT_IRON, mat_glow=MAT_GLOW_MOLTEN)
    # 4 angled vertical exhaust chimneys with copper pressure rings & glowing tops
    for side in (-1, 1):
        for idx, (ox, oy, h) in enumerate([(0.44, 0.96, 1.15), (0.70, 1.18, 0.95)]):
            base = Vector((side * ox, oy, 2.82))
            top = base + Vector((side * 0.16, 0.24, h))
            b.add_tube_between(base, top, 0.14, 0.11, 14, mat=MAT_IRON)
            b.add_tube_between(base.lerp(top, 0.35), base.lerp(top, 0.48), 0.17, 0.17, 14, mat=MAT_COPPER)
            b.add_tube_between(base.lerp(top, 0.78), base.lerp(top, 0.92), 0.16, 0.16, 14, mat=MAT_COPPER)
            b.add_sphere(0.095, 10, 8, pos=top, mat=MAT_GLOW_MOLTEN)

    # 5. TWIN HEAVY ARTICULATED SHOULDER HYDRAULIC SIEGE CANNONS (Left & Right)
    for side in (-1, 1):
        sh_x = side * 1.24
        # Armored shoulder mounting pylon & pivot drum
        b.add_cyl(0.34, 0.34, 0.56, 16, pos=(side * 0.98, -0.05, 2.78), rot=(0, math.radians(90), 0), mat=MAT_IRON, bevel=0.04)
        b.add_box((0.52, 1.18, 0.68), pos=(sh_x, -0.18, 2.94), mat=MAT_HAZARD, bevel=0.07)
        # Hazard chevron armor cheek shield
        b.add_box((0.12, 0.92, 0.52), pos=(sh_x + side * 0.28, -0.22, 2.94), mat=MAT_COPPER, bevel=0.03, uv_zone=UV_HAZARD_BAND)
        # Rear drum ammo hopper + curved copper thermal feed hose
        b.add_cyl(0.28, 0.28, 0.42, 16, pos=(sh_x, 0.56, 2.94), rot=(0, math.radians(90), 0), mat=MAT_COPPER, bevel=0.03)
        b.add_flanged_pipe([(side * 0.68, 0.88, 2.62), (sh_x, 0.88, 2.68), (sh_x, 0.58, 2.86)], 0.055, 10, MAT_COPPER, MAT_IRON)

        # Twin stacked heavy recoiling siege cannon barrels facing -Y (front)
        for bz in (2.82, 3.08):
            p_breech = Vector((sh_x, -0.62, bz))
            p_muzzle = Vector((sh_x, -2.02, bz))
            b.add_tube_between(p_breech, p_muzzle, 0.115, 0.092, 16, mat=MAT_IRON)
            # Perforated cooling jacket sleeve
            b.add_tube_between(p_breech + Vector((0, -0.15, 0)), p_breech + Vector((0, -0.78, 0)), 0.145, 0.145, 16, mat=MAT_HAZARD)
            # Glowing heat-coil band inside barrel sleeve
            b.add_tube_between(p_breech + Vector((0, -0.82, 0)), p_breech + Vector((0, -0.98, 0)), 0.118, 0.118, 14, mat=MAT_GLOW_MOLTEN)
            # Heavy slotted muzzle brake
            b.add_box((0.26, 0.28, 0.22), pos=p_muzzle + Vector((0, 0.06, 0)), mat=MAT_COPPER, bevel=0.03)
            b.add_cyl(0.072, 0.072, 0.12, 12, pos=p_muzzle + Vector((0, -0.05, 0)), rot=(math.radians(90), 0, 0), mat=MAT_GLOW_MOLTEN)
        # Under-barrel hydraulic recoil damper piston
        b.add_hydraulic_piston((sh_x, -0.58, 2.64), (sh_x, -1.48, 2.64), 0.068, MAT_COPPER, MAT_GOLD, MAT_IRON)

    # 6. FOUR HEAVY ARTICULATED QUADRUPEDAL SPIDER-WALKER LEGS (Planted firmly at Z = 0.0!)
    leg_configs = [
        # (hip_x, hip_y, knee_x, knee_y, knee_z, ankle_x, ankle_y, ankle_z, foot_x, foot_y)
        (-0.82, -0.58, -1.46, -1.16, 2.08, -1.68, -1.32, 0.62, -1.58, -1.24),  # Front-Left
        ( 0.82, -0.58,  1.46, -1.16, 2.08,  1.68, -1.32, 0.62,  1.58, -1.24),  # Front-Right
        (-0.82,  0.66, -1.48,  1.24, 2.04, -1.72,  1.40, 0.62, -1.60,  1.32),  # Rear-Left
        ( 0.82,  0.66,  1.48,  1.24, 2.04,  1.72,  1.40, 0.62,  1.60,  1.32),  # Rear-Right
    ]
    for hx, hy, kx, ky, kz, ax, ay, az, fx, fy in leg_configs:
        p_hip = Vector((hx, hy, 1.72))
        p_knee = Vector((kx, ky, kz))
        p_ankle = Vector((ax, ay, az))
        p_foot = Vector((fx, fy, 0.16))
        out_dir = Vector((kx - hx, ky - hy, 0)).normalized()

        # Heavy armored hip ball-turret
        b.add_sphere(0.28, 14, 10, pos=p_hip, mat=MAT_IRON)
        b.add_torus(0.29, 0.05, 16, 8, pos=p_hip, rot=(0, math.radians(90), math.atan2(hy, hx)), mat=MAT_COPPER)

        # Dual-beam femur truss + top armored femur cowling + lower hydraulic piston!
        b.add_beam_between(p_hip + Vector((0, 0, 0.09)), p_knee + Vector((0, 0, 0.09)), 0.24, 0.18, mat=MAT_HAZARD, bevel=0.03)
        b.add_beam_between(p_hip - Vector((0, 0, 0.09)), p_knee - Vector((0, 0, 0.09)), 0.16, 0.14, mat=MAT_IRON, bevel=0.02)
        b.add_hydraulic_piston(p_hip + Vector((0, 0, -0.22)), p_knee + Vector((0, 0, -0.14)), 0.085, MAT_COPPER, MAT_GOLD, MAT_IRON)

        # Heavy armored knee cowling shield with bolted axle drum
        b.add_cyl(0.26, 0.26, 0.36, 14, pos=p_knee,
                  rot=(math.radians(90), 0, math.atan2(out_dir.y, out_dir.x)), mat=MAT_COPPER, bevel=0.03)
        b.add_box((0.40, 0.42, 0.56), pos=p_knee + out_dir * 0.14,
                  rot=(0, 0, math.atan2(out_dir.y, out_dir.x)), mat=MAT_HAZARD, bevel=0.05)

        # Heavy reinforced piston tibia (outer shin armor plate + rear hydraulic drive cylinder)
        b.add_beam_between(p_knee, p_ankle, 0.26, 0.28, mat=MAT_IRON, bevel=0.04)
        b.add_beam_between(p_knee + out_dir * 0.14, p_ankle + out_dir * 0.10, 0.18, 0.34, mat=MAT_HAZARD, bevel=0.03)
        b.add_hydraulic_piston(p_knee - out_dir * 0.18, p_ankle - out_dir * 0.16, 0.092, MAT_COPPER, MAT_GOLD, MAT_IRON)
        # Ankle joint & lower strut to foot pad
        b.add_sphere(0.22, 12, 8, pos=p_ankle, mat=MAT_COPPER)
        b.add_beam_between(p_ankle, p_foot, 0.22, 0.22, mat=MAT_IRON, bevel=0.03)

        # Massive armored foot hub + 3 articulated forged slag-grip claws grounded at Z = 0.0!
        b.add_cyl(0.32, 0.24, 0.24, 12, pos=(fx, fy, 0.14), mat=MAT_IRON, bevel=0.03)
        base_ang = math.atan2(out_dir.y, out_dir.x)
        for claw_off in (-0.95, 0.0, 0.95):
            ca = base_ang + claw_off
            c_dir = Vector((math.cos(ca), math.sin(ca), 0))
            p_c0 = Vector((fx, fy, 0.18)) + c_dir * 0.22
            p_c1 = Vector((fx, fy, 0.10)) + c_dir * 0.46
            p_c2 = Vector((fx, fy, 0.02)) + c_dir * 0.62
            b.add_beam_between(p_c0, p_c1, 0.13, 0.14, mat=MAT_HAZARD, bevel=0.02)
            b.add_beam_between(p_c1, p_c2, 0.10, 0.08, mat=MAT_SLAG, bevel=0.015)

    return b.build_object(mats, target_size_xyz=(3.6, 3.8, 3.6), fit_mode="height")


# -----------------------------------------------------------------------------
# F3-02: Monster — Soldado Balístico da Ordem (monster_ferrum_rail_trooper.fbx)
# Target: 1.1 x 2.02 x 1.0 m | Heavy power armor + gas-mask visor + thermal pack + rail rifle
# -----------------------------------------------------------------------------
def build_f3_02_rail_trooper(mats):
    b = FerrumMeshBuilder("monster_ferrum_rail_trooper", uv_scale=1.15)

    # Heroic combat stance coordinates (Z=0 at boot soles, -Y is front!)
    # 1. Legs & Heavy Magnetic Combat Boots
    for side in (-1, 1):
        foot_x = side * 0.19
        foot_y = -0.05 if side < 0 else 0.07
        knee_x = side * 0.18
        knee_y = -0.09 if side < 0 else 0.00
        hip_x = side * 0.15
        hip_y = 0.01

        # Heavy multi-plate combat boot (grounded at Z = 0.0)
        b.add_box((0.15, 0.30, 0.09), pos=(foot_x, foot_y - 0.04, 0.045), mat=MAT_IRON, bevel=0.022)
        b.add_box((0.13, 0.14, 0.10), pos=(foot_x, foot_y - 0.14, 0.06), mat=MAT_COPPER, bevel=0.025)
        b.add_cyl(0.082, 0.076, 0.14, 14, pos=(foot_x, foot_y + 0.02, 0.14), mat=MAT_HAZARD, bevel=0.015)

        # Armored shin greave + calf thruster strut
        b.add_sculpted_limb((foot_x, foot_y + 0.01, 0.18), (knee_x, knee_y, 0.56),
                            0.082, 0.102, 0.094, 14, mat=MAT_HAZARD)
        b.add_box((0.12, 0.08, 0.30), pos=(foot_x, (foot_y + knee_y) * 0.5 - 0.07, 0.37),
                  rot=(math.radians(-6), 0, 0), mat=MAT_IRON, bevel=0.02)

        # Articulated layered knee guard
        b.add_box((0.15, 0.16, 0.16), pos=(knee_x, knee_y - 0.06, 0.57), mat=MAT_COPPER, bevel=0.032)
        b.add_sphere(0.090, 12, 8, pos=(knee_x, knee_y, 0.57), mat=MAT_IRON)

        # Armored thigh cuisse
        b.add_sculpted_limb((knee_x, knee_y, 0.60), (hip_x, hip_y, 1.02),
                            0.096, 0.122, 0.118, 14, mat=MAT_HAZARD)
        # Side ammo-rail thigh plate
        b.add_box((0.06, 0.14, 0.24), pos=(hip_x + side * 0.105, hip_y, 0.82), mat=MAT_IRON, bevel=0.016)

    # 2. Armored Pelvis, Tactical Utility Belt & Segmented Abdomen
    b.add_box((0.38, 0.28, 0.20), pos=(0, 0.01, 1.03), mat=MAT_HAZARD, bevel=0.045, taper_top=1.08)
    b.add_box((0.18, 0.22, 0.22), pos=(0, -0.04, 0.96), mat=MAT_IRON, bevel=0.035)
    # Heavy utility belt + tactical pouches + copper buckle
    b.add_cyl(0.21, 0.21, 0.11, 18, pos=(0, 0.01, 1.13), mat=MAT_IRON, bevel=0.015)
    b.add_box((0.11, 0.06, 0.09), pos=(0, -0.21, 1.13), mat=MAT_GOLD, bevel=0.015)
    for ang_deg in (-55, 55, -110, 110):
        a = math.radians(ang_deg)
        b.add_box((0.09, 0.08, 0.12), pos=(math.sin(a) * 0.22, -math.cos(a) * 0.22, 1.11),
                  rot=(0, 0, -a), mat=MAT_COPPER, bevel=0.018)

    # Segmented abdomen rib plates
    for az, w in [(1.22, 0.36), (1.30, 0.39)]:
        b.add_box((w, 0.27, 0.09), pos=(0, 0.0, az), mat=MAT_IRON, bevel=0.022)

    # 3. Broad Layered Chest Cuirass & Heavy Armored Pauldrons
    b.add_box((0.52, 0.36, 0.36), pos=(0, -0.01, 1.48), mat=MAT_HAZARD, bevel=0.065, taper_top=1.14)
    # Central chest kinetic armor crest + glowing amber-cyan status core
    b.add_box((0.28, 0.12, 0.24), pos=(0, -0.19, 1.50), rot=(math.radians(-10), 0, 0), mat=MAT_IRON, bevel=0.025)
    b.add_box((0.14, 0.04, 0.06), pos=(0, -0.255, 1.53), mat=MAT_GLOW_MOLTEN, bevel=0.008)
    b.add_box((0.10, 0.04, 0.03), pos=(0, -0.252, 1.44), mat=MAT_GLOW_CYAN, bevel=0.005)
    # Heavy protective gorget neck collar
    b.add_torus(0.145, 0.045, 18, 10, pos=(0, -0.01, 1.67), mat=MAT_COPPER)

    # Oversized Layered Shoulder Pauldrons
    for side in (-1, 1):
        p_sh = Vector((side * 0.33, 0.0, 1.56))
        b.add_sphere(0.155, 14, 10, pos=p_sh, scale=(1.12, 1.05, 0.96), mat=MAT_HAZARD)
        b.add_box((0.19, 0.28, 0.16), pos=p_sh + Vector((side * 0.06, 0, 0.04)),
                  rot=(0, side * math.radians(24), 0), mat=MAT_IRON, bevel=0.032)
        # Copper shoulder trim ridge + rivets
        b.add_box((0.17, 0.29, 0.04), pos=p_sh + Vector((side * 0.08, 0, -0.05)),
                  rot=(0, side * math.radians(24), 0), mat=MAT_COPPER, bevel=0.01)

    # 4. Sealed Gas-Mask Combat Helmet + Glowing Orange Visor + Respirator Canisters
    hc = Vector((0, -0.02, 1.82))
    b.add_sphere(0.145, 20, 14, pos=hc + Vector((0, 0.01, 0.02)), scale=(0.94, 1.08, 1.04), mat=MAT_HAZARD)
    # Top ballistic crest + angled forehead brow visor plate
    b.add_box((0.10, 0.24, 0.06), pos=hc + Vector((0, 0.02, 0.15)), mat=MAT_IRON, bevel=0.015)
    b.add_box((0.20, 0.12, 0.06), pos=hc + Vector((0, -0.10, 0.08)), rot=(math.radians(-18), 0, 0),
              mat=MAT_IRON, bevel=0.015)
    # Recessed glowing amber-orange tactical visor
    b.add_box((0.18, 0.07, 0.065), pos=hc + Vector((0, -0.135, 0.02)), mat=MAT_GLOW_MOLTEN, bevel=0.016)
    # Armored snout respirator + twin cheek filter drums + corrugated breathing tubes!
    b.add_box((0.11, 0.10, 0.11), pos=hc + Vector((0, -0.145, -0.055)), rot=(math.radians(15), 0, 0),
              mat=MAT_IRON, bevel=0.02)
    for side in (-1, 1):
        f_pos = hc + Vector((side * 0.085, -0.135, -0.075))
        b.add_cyl(0.044, 0.040, 0.085, 14, pos=f_pos,
                  rot=(math.radians(72), 0, side * math.radians(-28)), mat=MAT_COPPER, bevel=0.008)
        b.add_catenary_cable(f_pos + Vector((side * 0.02, 0.02, -0.02)),
                             Vector((side * 0.13, -0.04, 1.64)), 0.04, 0.016, steps=6, segs=6, mat=MAT_IRON)
    # Right ear comms antenna
    b.add_tube_between(hc + Vector((0.14, 0.02, 0.02)), hc + Vector((0.16, 0.04, 0.30)), 0.010, 0.005, 8, MAT_GOLD)

    # 5. Thermal Reactor Backpack with Twin Glowing Exhaust Vents (+Y back)
    b.add_box((0.40, 0.24, 0.46), pos=(0, 0.28, 1.46), mat=MAT_IRON, bevel=0.045, taper_top=0.90)
    b.add_cyl(0.085, 0.085, 0.34, 14, pos=(0, 0.38, 1.46), mat=MAT_COPPER, bevel=0.015)
    for side in (-1, 1):
        b.add_cyl(0.055, 0.046, 0.32, 12, pos=(side * 0.14, 0.34, 1.68),
                  rot=(math.radians(-14), side * math.radians(10), 0), mat=MAT_COPPER, bevel=0.008)
        b.add_sphere(0.040, 8, 6, pos=(side * 0.16, 0.38, 1.83), mat=MAT_GLOW_MOLTEN)
    b.add_glow_vent((0, 0.41, 1.42), (0, 0, math.pi), (0.24, 0.06, 0.18), slats=3,
                    mat_frame=MAT_IRON, mat_glow=MAT_GLOW_MOLTEN)

    # 6. Arms in Combat-Ready Rifle-Holding Pose + Heavy Magnetized Rail-Rifle!
    # Right arm (trigger hand on stock/grip), Left arm (supporting barrel shroud)
    p_r_sh, p_r_el, p_r_hd = Vector((0.33, 0.00, 1.52)), Vector((0.37, -0.14, 1.24)), Vector((0.18, -0.34, 1.24))
    p_l_sh, p_l_el, p_l_hd = Vector((-0.33, 0.00, 1.52)), Vector((-0.35, -0.22, 1.25)), Vector((-0.14, -0.44, 1.28))

    for sh, el, hd in [(p_r_sh, p_r_el, p_r_hd), (p_l_sh, p_l_el, p_l_hd)]:
        b.add_sculpted_limb(sh, el, 0.082, 0.092, 0.078, 12, mat=MAT_HAZARD)
        b.add_sphere(0.082, 12, 8, pos=el, mat=MAT_COPPER)
        b.add_sculpted_limb(el, hd, 0.076, 0.084, 0.068, 12, mat=MAT_IRON)
        # Armored gauntlet glove
        b.add_box((0.095, 0.11, 0.09), pos=hd, mat=MAT_COPPER, bevel=0.022)

    # HEAVY MAGNETIZED RAIL-RIFLE (aimed forward-left across chest, pointing -Y with slight yaw)
    r_origin = Vector((0.16, -0.34, 1.29))
    r_dir = Vector((-0.36, -0.93, 0.05)).normalized()
    r_quat = Vector((0, -1, 0)).rotation_difference(r_dir)
    r_eul = r_quat.to_euler("XYZ")
    r_m = Matrix.Translation(r_origin) @ r_quat.to_matrix().to_4x4()

    # Main receiver body & stock
    b.add_box((0.11, 0.56, 0.17), pos=r_m @ Vector((0, -0.12, 0)), rot=(r_eul.x, r_eul.y, r_eul.z),
              mat=MAT_HAZARD, bevel=0.022)
    b.add_box((0.085, 0.24, 0.13), pos=r_m @ Vector((0, 0.22, -0.02)), rot=(r_eul.x, r_eul.y, r_eul.z),
              mat=MAT_IRON, bevel=0.018)
    # Pistol grip & drum magazine
    b.add_box((0.055, 0.08, 0.14), pos=r_m @ Vector((0, 0.06, -0.12)), rot=(r_eul.x, r_eul.y, r_eul.z), mat=MAT_IRON, bevel=0.01)
    b.add_cyl(0.085, 0.085, 0.09, 14, pos=r_m @ Vector((0, -0.12, -0.13)),
              rot=(r_eul.x + math.radians(90), r_eul.y, r_eul.z), mat=MAT_COPPER, bevel=0.012)
    # Top optical rail scope
    b.add_tube_between(r_m @ Vector((0, 0.02, 0.13)), r_m @ Vector((0, -0.26, 0.13)), 0.034, 0.042, 12, MAT_IRON)
    b.add_sphere(0.032, 10, 8, pos=r_m @ Vector((0, -0.27, 0.13)), mat=MAT_GLOW_CYAN)
    # Twin parallel electromagnetic accelerator rails + glowing cyan-amber induction coils!
    for rz in (-0.055, 0.055):
        b.add_box((0.075, 0.66, 0.048), pos=r_m @ Vector((0, -0.66, rz)), rot=(r_eul.x, r_eul.y, r_eul.z),
                  mat=MAT_IRON, bevel=0.01)
    # Glowing cyan plasma rail core channel between rails
    b.add_box((0.038, 0.62, 0.042), pos=r_m @ Vector((0, -0.64, 0.0)), rot=(r_eul.x, r_eul.y, r_eul.z),
              mat=MAT_GLOW_CYAN, bevel=0.008)
    # 5 copper-gold induction coil rings wrapping the rail barrel
    for cy_off in (-0.42, -0.54, -0.66, -0.78, -0.90):
        b.add_box((0.125, 0.038, 0.175), pos=r_m @ Vector((0, cy_off, 0.0)),
                  rot=(r_eul.x, r_eul.y, r_eul.z), mat=MAT_COPPER, bevel=0.008)
    # Power cable from backpack to railgun receiver
    b.add_catenary_cable((0.18, 0.24, 1.32), r_m @ Vector((0.05, 0.12, -0.04)), 0.16, 0.018, 8, 8, MAT_COPPER)

    return b.build_object(mats, target_size_xyz=(1.1, 1.0, 2.02), fit_mode="height")


# -----------------------------------------------------------------------------
# F3-03: Monster — Drone de Fumaça Ácida (monster_ferrum_smog_drone.fbx)
# Target: 1.6 x 1.90 x 1.6 m | Riveted sphere + twin brass turbines + emerald optic + 3 acid canisters
# -----------------------------------------------------------------------------
def build_f3_03_smog_drone(mats):
    b = FerrumMeshBuilder("monster_ferrum_smog_drone", uv_scale=0.95)
    cz = 1.20  # Core hover center (protective lower nozzle/skid cage reaches Z=0.0 cleanly!)

    # 1. Main Spherical Riveted Rusted-Steel Chassis
    b.add_sphere(0.48, 24, 16, pos=(0, 0, cz), mat=MAT_IRON)
    # Equatorial bolted copper flange ring + rivets
    b.add_torus(0.49, 0.055, 28, 10, pos=(0, 0, cz), mat=MAT_COPPER)
    for i in range(16):
        a = (i / 16) * 2.0 * math.pi
        b.add_sphere(0.022, 8, 6, pos=(math.cos(a) * 0.535, math.sin(a) * 0.535, cz), mat=MAT_GOLD)
    # Upper armored cap & dorsal exhaust chimney + sensor antenna
    b.add_cyl(0.32, 0.22, 0.16, 18, pos=(0, 0, cz + 0.46), mat=MAT_HAZARD, bevel=0.025)
    b.add_cyl(0.11, 0.08, 0.22, 14, pos=(0, 0.08, cz + 0.62), mat=MAT_COPPER, bevel=0.015)
    b.add_sphere(0.065, 10, 8, pos=(0, 0.08, cz + 0.72), mat=MAT_GLOW_ACID)
    # Dorsal whip antenna
    b.add_tube_between((-0.14, 0.12, cz + 0.50), (-0.22, 0.20, cz + 0.86), 0.016, 0.007, 8, MAT_IRON)
    b.add_sphere(0.026, 8, 6, pos=(-0.22, 0.20, cz + 0.87), mat=MAT_GLOW_MOLTEN)

    # 2. Front Armored Optic Eye Housing (-Y front!)
    eye_c = Vector((0, -0.45, cz + 0.02))
    b.add_cyl(0.24, 0.20, 0.18, 20, pos=eye_c, rot=(math.radians(90), 0, 0), mat=MAT_IRON, bevel=0.025)
    b.add_torus(0.20, 0.036, 22, 10, pos=eye_c + Vector((0, -0.07, 0)), rot=(math.radians(90), 0, 0), mat=MAT_COPPER)
    b.add_torus(0.14, 0.022, 20, 8, pos=eye_c + Vector((0, -0.09, 0)), rot=(math.radians(90), 0, 0), mat=MAT_GOLD)
    # Glowing convex emerald optic eye lens + central amber iris ring!
    b.add_sphere(0.13, 18, 12, pos=eye_c + Vector((0, -0.06, 0)), scale=(1.0, 0.55, 1.0), mat=MAT_GLOW_ACID)
    b.add_torus(0.068, 0.014, 16, 8, pos=eye_c + Vector((0, -0.125, 0)), rot=(math.radians(90), 0, 0), mat=MAT_GLOW_MOLTEN)
    # Armored eyebrow visor hood
    b.add_box((0.40, 0.24, 0.07), pos=(0, -0.52, cz + 0.24), rot=(math.radians(-18), 0, 0), mat=MAT_HAZARD, bevel=0.018)

    # 3. Twin Side-Mounted Rotating Brass Ducted Exhaust Turbines (Left & Right)
    for side in (-1, 1):
        # Articulated steel mounting pylon arm
        b.add_beam_between((side * 0.44, 0.0, cz + 0.06), (side * 0.72, 0.02, cz + 0.10), 0.16, 0.16, mat=MAT_IRON, bevel=0.025)
        b.add_hydraulic_piston((side * 0.40, 0.0, cz - 0.14), (side * 0.66, 0.02, cz - 0.04), 0.042, MAT_COPPER, MAT_GOLD, MAT_IRON)

        tc = Vector((side * 0.78, 0.02, cz + 0.08))
        # Outer cylindrical brass turbine duct cowling (hollow appearance via thick torus rings + inner barrel)
        b.add_torus(0.24, 0.048, 22, 10, pos=tc + Vector((0, 0, 0.14)), mat=MAT_COPPER)
        b.add_torus(0.24, 0.048, 22, 10, pos=tc + Vector((0, 0, -0.14)), mat=MAT_COPPER)
        b.add_cyl(0.27, 0.27, 0.28, 22, pos=tc, mat=MAT_COPPER, cap_ends=False)
        # Inner dark duct wall & spinning 6-blade rotor fan
        b.add_cyl(0.07, 0.06, 0.34, 12, pos=tc, mat=MAT_IRON)
        for bi in range(6):
            ba = (bi / 6) * 2.0 * math.pi
            b.add_box((0.20, 0.06, 0.016),
                      pos=tc + Vector((math.cos(ba) * 0.12, math.sin(ba) * 0.12, 0.02)),
                      rot=(math.radians(28), 0, ba), mat=MAT_GOLD)
        # Bottom glowing toxic emerald acid thruster vent ring
        b.add_cyl(0.18, 0.14, 0.08, 16, pos=tc + Vector((0, 0, -0.18)), mat=MAT_GLOW_ACID)
        # Curved rear exhaust stack venting acid fumes
        b.add_flanged_pipe([
            tc + Vector((side * 0.10, 0.18, 0.14)),
            tc + Vector((side * 0.16, 0.34, 0.28)),
            tc + Vector((side * 0.12, 0.42, 0.48)),
        ], 0.052, 10, MAT_IRON, MAT_COPPER)

    # 4. Rear Acid Reactor Core Vent (+Y back)
    b.add_glow_vent((0, 0.48, cz), (0, 0, math.pi), (0.38, 0.12, 0.32), slats=4,
                    mat_frame=MAT_IRON, mat_glow=MAT_GLOW_ACID)

    # 5. Three Underslung Pressurized Toxic Emerald Chemical Canisters + Central Acid Nozzle
    # Lower mounting collar plate
    b.add_cyl(0.36, 0.32, 0.12, 18, pos=(0, 0, cz - 0.48), mat=MAT_IRON, bevel=0.02)
    for ci in range(3):
        ang = math.radians(-90 + ci * 120)
        cx, cy = math.cos(ang) * 0.24, math.sin(ang) * 0.24
        # Glowing emerald glass acid tank core
        b.add_cyl(0.105, 0.105, 0.38, 16, pos=(cx, cy, cz - 0.72), mat=MAT_GLOW_ACID)
        # Top/bottom copper tank end-caps
        b.add_cyl(0.122, 0.118, 0.065, 16, pos=(cx, cy, cz - 0.52), mat=MAT_COPPER, bevel=0.01)
        b.add_cyl(0.118, 0.100, 0.065, 16, pos=(cx, cy, cz - 0.92), mat=MAT_COPPER, bevel=0.01)
        # 3 protective vertical iron cage bars around canister
        for bj in range(3):
            ba = ang + math.radians(bj * 120)
            bx, by = cx + math.cos(ba) * 0.122, cy + math.sin(ba) * 0.122
            b.add_tube_between((bx, by, cz - 0.52), (bx, by, cz - 0.92), 0.014, 0.014, 6, MAT_IRON)
        # Copper feed pipe to central spray nozzle
        b.add_flanged_pipe([(cx, cy, cz - 0.94), (cx * 0.45, cy * 0.45, cz - 1.04), (0, 0, cz - 1.04)],
                           0.026, 8, MAT_COPPER, MAT_IRON)

    # Central multi-port acid spray nozzle & slender grounded protective skid hoop (Z = 0.0!)
    b.add_cyl(0.11, 0.075, 0.22, 14, pos=(0, 0, cz - 1.02), mat=MAT_IRON, bevel=0.015)
    b.add_cyl(0.065, 0.095, 0.12, 14, pos=(0, 0, cz - 1.15), mat=MAT_ACID_GRATE)
    # 3 slender articulated protective landing/bumper skid struts touching Z = 0.0 so hover height is exact
    for ci in range(3):
        ang = math.radians(30 + ci * 120)
        p_top = Vector((math.cos(ang) * 0.34, math.sin(ang) * 0.34, cz - 0.48))
        p_mid = Vector((math.cos(ang) * 0.48, math.sin(ang) * 0.48, 0.32))
        p_bot = Vector((math.cos(ang) * 0.36, math.sin(ang) * 0.36, 0.02))
        b.add_tube_between(p_top, p_mid, 0.022, 0.018, 8, MAT_IRON)
        b.add_tube_between(p_mid, p_bot, 0.018, 0.016, 8, MAT_COPPER)
    b.add_torus(0.36, 0.022, 24, 8, pos=(0, 0, 0.022), mat=MAT_IRON)

    return b.build_object(mats, target_size_xyz=(1.6, 1.6, 1.90), fit_mode="height")


# -----------------------------------------------------------------------------
# F3-11: NPC [F] — Doutora Neda (npc_ferrum_dra_neda.fbx)
# Target: 1.0 x 1.78 x 1.0 m | White/slate hazmat medical coat + respirator collar + cyan holo-gauntlet
# -----------------------------------------------------------------------------
def build_f3_11_dra_neda(mats):
    b = FerrumMeshBuilder("npc_ferrum_dra_neda", uv_scale=1.2)

    # 1. Legs, Reinforced Colony Cargo Trousers & Rugged Boots (Z = 0.0..0.92)
    for side in (-1, 1):
        fx = side * 0.125
        fy = -0.02 if side < 0 else 0.04
        kx = side * 0.12
        ky = -0.03 if side < 0 else 0.02
        hx = side * 0.11
        hy = 0.0

        # Rugged treaded boot (dark slate/iron, planted flat at Z=0.0)
        b.add_box((0.105, 0.24, 0.07), pos=(fx, fy - 0.04, 0.035), mat=MAT_IRON, bevel=0.018)
        b.add_cyl(0.056, 0.052, 0.14, 14, pos=(fx, fy + 0.01, 0.12), mat=MAT_CLOTH, uv_zone=UV_CLOTH_DARK)
        # Calf & Thigh (dark slate trousers)
        b.add_sculpted_limb((fx, fy + 0.01, 0.17), (kx, ky, 0.50), 0.056, 0.068, 0.062, 14,
                            mat=MAT_CLOTH, uv_zone=UV_CLOTH_DARK)
        b.add_sphere(0.062, 12, 8, pos=(kx, ky - 0.01, 0.50), mat=MAT_CIVIC)
        b.add_sculpted_limb((kx, ky, 0.52), (hx, hy, 0.90), 0.066, 0.086, 0.088, 14,
                            mat=MAT_CLOTH, uv_zone=UV_CLOTH_DARK)

    # 2. Flared Weathered White-and-Slate Hazmat Medical Coat (Z = 0.46..1.44)
    # Sculpted flared lower coat skirt (open slightly at front via layered overlapping front panels)
    b.add_lathe([
        (0.245, 0.48),
        (0.220, 0.66),
        (0.185, 0.86),
        (0.158, 1.04),
        (0.175, 1.24),
        (0.188, 1.38),
        (0.145, 1.44),
    ], segs=22, pos=(0, 0.01, 0.0), scale=(1.08, 0.80, 1.0), mat=MAT_CLOTH, uv_zone=UV_CLOTH_WHITE)

    # Clean slate-armored shoulder yoke & protective chest harness over the white coat
    b.add_box((0.40, 0.24, 0.14), pos=(0, 0.0, 1.38), mat=MAT_CIVIC, bevel=0.045, taper_top=0.88)
    # Coat lapels & asymmetrical reinforced medical plastron
    for side in (-1, 1):
        b.add_box((0.09, 0.05, 0.34), pos=(side * 0.075, -0.145, 1.22),
                  rot=(math.radians(-6), side * math.radians(10), 0), mat=MAT_CLOTH, bevel=0.015, uv_zone=UV_CLOTH_WHITE)
        # Shoulder pad cap
        b.add_sphere(0.082, 12, 8, pos=(side * 0.215, 0.0, 1.37), scale=(1.0, 1.15, 0.85), mat=MAT_CIVIC)
    # Glowing cyan medical bio-badge emblem on left chest
    b.add_box((0.068, 0.025, 0.068), pos=(0.085, -0.165, 1.30), mat=MAT_IRON, bevel=0.006)
    b.add_box((0.044, 0.028, 0.016), pos=(0.085, -0.168, 1.30), mat=MAT_GLOW_CYAN)
    b.add_box((0.016, 0.028, 0.044), pos=(0.085, -0.168, 1.30), mat=MAT_GLOW_CYAN)

    # Cinched Medical Utility Belt with Glowing Emerald/Cyan Serum Vials!
    b.add_cyl(0.176, 0.176, 0.075, 20, pos=(0, 0.01, 1.02), scale=(1.08, 0.84, 1.0),
              mat=MAT_CLOTH, uv_zone=UV_CLOTH_DARK)
    b.add_box((0.085, 0.045, 0.065), pos=(0, -0.16, 1.02), mat=MAT_GOLD, bevel=0.01)
    # 3 nanite serum vials on right hip + medical pouch on left hip
    for vi in range(3):
        vx = -0.19 - vi * 0.01
        vy = -0.04 + vi * 0.045
        b.add_cyl(0.016, 0.016, 0.095, 10, pos=(vx, vy, 0.99), mat=MAT_GLOW_ACID)
        b.add_cyl(0.019, 0.019, 0.022, 10, pos=(vx, vy, 1.04), mat=MAT_IRON)
    b.add_box((0.075, 0.12, 0.13), pos=(0.20, 0.01, 0.96), mat=MAT_CIVIC, bevel=0.018)

    # 3. Heavy Circular Respirator Collar around Neck + Sculpted Head
    b.add_torus(0.112, 0.036, 20, 10, pos=(0, -0.005, 1.465), rot=(math.radians(10), 0, 0), mat=MAT_CIVIC)
    for side in (-1, 1):
        b.add_cyl(0.028, 0.024, 0.055, 12, pos=(side * 0.095, -0.085, 1.455),
                  rot=(math.radians(78), 0, side * math.radians(-28)), mat=MAT_IRON, bevel=0.005)
    b.add_box((0.045, 0.024, 0.018), pos=(0, -0.142, 1.455), mat=MAT_GLOW_CYAN, bevel=0.004)

    # Neck & Sculpted Human Head (Dra. Neda: bun + pushed-up visor)
    b.add_cyl(0.052, 0.050, 0.11, 14, pos=(0, 0.0, 1.50), mat=MAT_SKIN)
    add_sculpted_human_head(b, center=(0, -0.01, 1.62), scale=0.96, mat_skin=MAT_SKIN,
                            mat_hair=MAT_CLOTH, hair_style="bun", has_goggles=False)

    # 4. Arms: Left Arm Raised with Glowing Cyan Holographic Diagnostic Wrist-Gauntlet!
    # Right arm holding sleek Medical Bio-Scanner Datapad!
    # Left arm (+X in Blender when facing -Y is character's left!)
    p_l_sh = Vector((0.22, 0.00, 1.35))
    p_l_el = Vector((0.28, -0.06, 1.09))
    p_l_wr = Vector((0.18, -0.26, 1.18))
    b.add_sculpted_limb(p_l_sh, p_l_el, 0.058, 0.055, 0.050, 12, mat=MAT_CLOTH, uv_zone=UV_CLOTH_WHITE)
    b.add_sculpted_limb(p_l_el, p_l_wr, 0.050, 0.048, 0.042, 12, mat=MAT_CLOTH, uv_zone=UV_CLOTH_WHITE)
    # Armored diagnostic wrist-gauntlet + glowing projected holographic diagnostic screen!
    b.add_tube_between(p_l_el.lerp(p_l_wr, 0.45), p_l_wr, 0.056, 0.052, 14, mat=MAT_CIVIC)
    b.add_box((0.068, 0.12, 0.055), pos=p_l_el.lerp(p_l_wr, 0.72) + Vector((0, 0, 0.03)),
              rot=(math.radians(22), 0, math.radians(26)), mat=MAT_IRON, bevel=0.01)
    # Glowing cyan floating diagnostic holographic console arc above wrist!
    holo_c = p_l_wr + Vector((-0.02, -0.03, 0.11))
    b.add_box((0.18, 0.012, 0.12), pos=holo_c, rot=(math.radians(-22), 0, math.radians(22)),
              mat=MAT_GLOW_CYAN, bevel=0.004)
    b.add_torus(0.075, 0.007, 18, 6, pos=holo_c + Vector((0, -0.012, 0)),
                rot=(math.radians(68), 0, math.radians(22)), mat=MAT_GLOW_CYAN)
    # Left hand
    b.add_sphere(0.042, 10, 8, pos=p_l_wr + Vector((-0.02, -0.04, 0.01)), scale=(0.85, 1.2, 0.75), mat=MAT_SKIN)

    # Right arm (-X is character's right) holding medical datapad calmly
    p_r_sh = Vector((-0.22, 0.00, 1.35))
    p_r_el = Vector((-0.27, 0.02, 1.07))
    p_r_wr = Vector((-0.21, -0.14, 0.94))
    b.add_sculpted_limb(p_r_sh, p_r_el, 0.058, 0.055, 0.050, 12, mat=MAT_CLOTH, uv_zone=UV_CLOTH_WHITE)
    b.add_sculpted_limb(p_r_el, p_r_wr, 0.050, 0.048, 0.042, 12, mat=MAT_CLOTH, uv_zone=UV_CLOTH_WHITE)
    b.add_sphere(0.042, 10, 8, pos=p_r_wr + Vector((0.01, -0.04, -0.02)), scale=(0.85, 1.2, 0.75), mat=MAT_SKIN)
    # Medical bio-scanner tablet in right hand
    b.add_box((0.03, 0.18, 0.24), pos=p_r_wr + Vector((-0.02, -0.06, -0.04)),
              rot=(math.radians(15), math.radians(-12), math.radians(-18)), mat=MAT_CIVIC, bevel=0.008)
    b.add_box((0.012, 0.14, 0.18), pos=p_r_wr + Vector((-0.034, -0.06, -0.04)),
              rot=(math.radians(15), math.radians(-12), math.radians(-18)), mat=MAT_GLOW_CYAN)

    # Compact dorsal medical life-support pack on upper back
    b.add_box((0.24, 0.12, 0.28), pos=(0, 0.19, 1.26), mat=MAT_CIVIC, bevel=0.032)
    b.add_cyl(0.032, 0.032, 0.22, 10, pos=(0.07, 0.24, 1.26), mat=MAT_GLOW_CYAN)
    b.add_cyl(0.032, 0.032, 0.22, 10, pos=(-0.07, 0.24, 1.26), mat=MAT_GLOW_ACID)

    return b.build_object(mats, target_size_xyz=(1.0, 1.0, 1.78), fit_mode="height")


# -----------------------------------------------------------------------------
# F3-12: NPC — Operário da Refinaria (npc_ferrum_operario.fbx)
# Target: 0.95 x 1.72 x 0.95 m | Burnt-ochre jumpsuit + dark leather apron + welding goggles + thermal wrench
# -----------------------------------------------------------------------------
def build_f3_12_operario(mats):
    b = FerrumMeshBuilder("npc_ferrum_operario", uv_scale=1.2)

    # 1. Sturdy Steel-Toe Foundry Boots & Ochre Utility Jumpsuit Legs (Z = 0.0..0.88)
    for side in (-1, 1):
        fx = side * 0.15
        fy = -0.03 if side < 0 else 0.03
        kx = side * 0.145
        ky = -0.02 if side < 0 else 0.02
        hx = side * 0.13
        hy = 0.0

        # Heavy dark leather steel-toe boot + iron toe cap grounded at Z = 0.0
        b.add_box((0.125, 0.26, 0.08), pos=(fx, fy - 0.04, 0.04), mat=MAT_CLOTH, bevel=0.022, uv_zone=UV_CLOTH_DARK)
        b.add_box((0.115, 0.10, 0.075), pos=(fx, fy - 0.13, 0.048), mat=MAT_IRON, bevel=0.02)
        b.add_cyl(0.068, 0.064, 0.15, 14, pos=(fx, fy + 0.01, 0.13), mat=MAT_CLOTH, uv_zone=UV_CLOTH_DARK)

        # Ochre utility trousers + dark reinforced knee pads
        b.add_sculpted_limb((fx, fy + 0.01, 0.18), (kx, ky, 0.49), 0.070, 0.082, 0.076, 14,
                            mat=MAT_CLOTH, uv_zone=UV_CLOTH_OCHRE)
        b.add_box((0.115, 0.11, 0.12), pos=(kx, ky - 0.04, 0.49), mat=MAT_CLOTH, bevel=0.025, uv_zone=UV_CLOTH_DARK)
        b.add_sculpted_limb((kx, ky, 0.51), (hx, hy, 0.88), 0.080, 0.098, 0.100, 14,
                            mat=MAT_CLOTH, uv_zone=UV_CLOTH_OCHRE)

    # 2. Broad Utility Jumpsuit Torso (Burnt-Ochre Canvas)
    b.add_lathe([
        (0.195, 0.86),
        (0.188, 1.02),
        (0.212, 1.22),
        (0.228, 1.36),
        (0.165, 1.43),
    ], segs=20, pos=(0, 0.0, 0.0), scale=(1.10, 0.82, 1.0), mat=MAT_CLOTH, uv_zone=UV_CLOTH_OCHRE)
    # Ribbed protective collar
    b.add_torus(0.112, 0.032, 18, 8, pos=(0, 0.0, 1.44), mat=MAT_CLOTH, uv_zone=UV_CLOTH_DARK)

    # 3. Heavy Heat-Resistant Dark Leather Foundry Apron (Continuous Curved Draped Sheet + Pocket + Straps!)
    apron_rings = [
        # (z, radius_x, radius_y, arc_half_rad)
        (0.54, 0.225, 0.215, math.radians(66)),
        (0.76, 0.220, 0.205, math.radians(64)),
        (0.98, 0.218, 0.195, math.radians(68)),
        (1.16, 0.224, 0.195, math.radians(52)),
        (1.33, 0.212, 0.190, math.radians(40)),
    ]
    a_segs = 10
    thick = 0.022
    out_grid, in_grid = [], []
    for az, rx, ry, half_a in apron_rings:
        ro, ri = [], []
        for si in range(a_segs + 1):
            t = si / a_segs
            ang = -math.pi * 0.5 - half_a + t * (2.0 * half_a)  # centered on -Y front!
            ca, sa = math.cos(ang), math.sin(ang)
            ro.append(b.bm.verts.new((ca * (rx + thick), sa * (ry + thick), az)))
            ri.append(b.bm.verts.new((ca * rx, sa * ry, az)))
        out_grid.append(ro)
        in_grid.append(ri)
    ap_faces = []
    for k in range(len(apron_rings) - 1):
        for si in range(a_segs):
            ap_faces.append(b.bm.faces.new((out_grid[k][si], out_grid[k][si + 1], out_grid[k + 1][si + 1], out_grid[k + 1][si])))
            ap_faces.append(b.bm.faces.new((in_grid[k][si + 1], in_grid[k][si], in_grid[k + 1][si], in_grid[k + 1][si + 1])))
        # Left & right thickness edges
        ap_faces.append(b.bm.faces.new((in_grid[k][0], out_grid[k][0], out_grid[k + 1][0], in_grid[k + 1][0])))
        ap_faces.append(b.bm.faces.new((out_grid[k][-1], in_grid[k][-1], in_grid[k + 1][-1], out_grid[k + 1][-1])))
    for si in range(a_segs):
        ap_faces.append(b.bm.faces.new((in_grid[0][si], in_grid[0][si + 1], out_grid[0][si + 1], out_grid[0][si])))
        ap_faces.append(b.bm.faces.new((out_grid[-1][si], out_grid[-1][si + 1], in_grid[-1][si + 1], in_grid[-1][si])))
    b._tag_faces(ap_faces, MAT_CLOTH, smooth=True, uv_zone=UV_CLOTH_DARK)

    # Front leather chest tool pocket & brass rivets
    b.add_box((0.16, 0.036, 0.11), pos=(0, -0.222, 1.15), mat=MAT_CLOTH, bevel=0.010, uv_zone=UV_CLOTH_DARK)
    # Over-the-shoulder leather straps & brass buckles
    for side in (-1, 1):
        b.add_tube_between((side * 0.12, -0.18, 1.32), (side * 0.14, 0.0, 1.44), 0.024, 0.024, 8,
                           mat=MAT_CLOTH, uv_zone=UV_CLOTH_DARK)
        b.add_tube_between((side * 0.14, 0.0, 1.44), (side * 0.12, 0.18, 1.00), 0.022, 0.022, 8,
                           mat=MAT_CLOTH, uv_zone=UV_CLOTH_DARK)
        b.add_box((0.048, 0.035, 0.042), pos=(side * 0.12, -0.195, 1.31), mat=MAT_GOLD, bevel=0.006)

    # 4. Heavy Tool Belt + Compact Thermal Wrench on Right Hip + Foundry Lantern on Left!
    b.add_cyl(0.205, 0.205, 0.085, 20, pos=(0, 0.0, 0.98), scale=(1.10, 0.88, 1.0),
              mat=MAT_CLOTH, uv_zone=UV_CLOTH_DARK)
    b.add_box((0.095, 0.055, 0.075), pos=(0, -0.195, 0.98), mat=MAT_COPPER, bevel=0.012)

    # Compact Thermal Wrench hanging on right hip (-X)
    wc = Vector((-0.24, -0.05, 0.84))
    b.add_box((0.038, 0.042, 0.30), pos=wc, rot=(math.radians(10), 0, 0), mat=MAT_IRON, bevel=0.008)
    b.add_cyl(0.032, 0.032, 0.09, 12, pos=wc + Vector((0, -0.01, -0.06)), mat=MAT_COPPER)
    b.add_cyl(0.026, 0.026, 0.05, 10, pos=wc + Vector((0, -0.01, 0.02)), mat=MAT_GLOW_MOLTEN)
    # Wrench C-jaw head
    b.add_box((0.045, 0.11, 0.09), pos=wc + Vector((0, -0.03, 0.14)), mat=MAT_IRON, bevel=0.012)
    b.add_box((0.042, 0.055, 0.06), pos=wc + Vector((0, -0.07, 0.17)), mat=MAT_GOLD, bevel=0.008)

    # Belt tool pouch & glowing amber foundry safety lantern on left hip (+X)
    b.add_box((0.085, 0.13, 0.14), pos=(0.24, 0.02, 0.94), mat=MAT_CLOTH, bevel=0.018, uv_zone=UV_CLOTH_DARK)
    b.add_cyl(0.042, 0.042, 0.11, 12, pos=(0.23, -0.09, 0.90), mat=MAT_GLOW_MOLTEN)
    b.add_cyl(0.048, 0.048, 0.028, 12, pos=(0.23, -0.09, 0.96), mat=MAT_COPPER)
    b.add_cyl(0.048, 0.048, 0.028, 12, pos=(0.23, -0.09, 0.84), mat=MAT_COPPER)

    # 5. Sculpted Head + Forehead Brass Welding Goggles!
    b.add_cyl(0.058, 0.056, 0.10, 14, pos=(0, 0.0, 1.48), mat=MAT_SKIN)
    add_sculpted_human_head(b, center=(0, -0.01, 1.59), scale=0.98, mat_skin=MAT_SKIN,
                            mat_hair=MAT_CLOTH, hair_style="short_cap", has_goggles=True)

    # 6. Sturdy Arms (Rolled Ochre Sleeves + Heavy Insulated Welder Gauntlet Gloves)
    for side in (-1, 1):
        sh = Vector((side * 0.25, 0.00, 1.34))
        el = Vector((side * 0.30, 0.03, 1.07))
        wr = Vector((side * 0.26, -0.10, 0.86 if side < 0 else 0.91))
        b.add_sphere(0.086, 12, 8, pos=sh, mat=MAT_CLOTH, uv_zone=UV_CLOTH_OCHRE)
        b.add_sculpted_limb(sh, el, 0.072, 0.076, 0.066, 12, mat=MAT_CLOTH, uv_zone=UV_CLOTH_OCHRE)
        # Rolled cuff + forearm
        b.add_sculpted_limb(el, el.lerp(wr, 0.45), 0.064, 0.062, 0.056, 12, mat=MAT_SKIN)
        # Heavy dark insulated welder gauntlet glove!
        b.add_sculpted_limb(el.lerp(wr, 0.42), wr, 0.066, 0.064, 0.058, 12, mat=MAT_CLOTH, uv_zone=UV_CLOTH_DARK)
        b.add_box((0.078, 0.10, 0.085), pos=wr + Vector((0, -0.03, -0.03)),
                  mat=MAT_CLOTH, bevel=0.02, uv_zone=UV_CLOTH_DARK)

    return b.build_object(mats, target_size_xyz=(0.95, 0.95, 1.72), fit_mode="height")



# =============================================================================
# PART 3B: GROUP 2 — MONUMENTAL ARCHITECTURE (7 MODELS: F3-04 .. F3-10)
# =============================================================================

# -----------------------------------------------------------------------------
# F3-04: Architecture — Torre Gigante de Fundição com Bica de Lava (arch_ferrum_foundry_tower.fbx)
# Target: 38 x 70 x 38 m | Brutalist blast-furnace tower + elevated glowing lava pouring spout
# -----------------------------------------------------------------------------
def build_f3_04_foundry_tower(mats):
    b = FerrumMeshBuilder("arch_ferrum_foundry_tower", uv_scale=0.14)

    # 1. Stepped Brutalist Octagonal Foundation Plinth (Z = 0..11m)
    b.add_cyl(19.0, 17.2, 5.5, 8, pos=(0, 0, 2.75), rot=(0, 0, math.pi / 8), mat=MAT_SLAG, bevel=0.45)
    b.add_cyl(16.2, 14.5, 6.5, 8, pos=(0, 0, 8.75), rot=(0, 0, math.pi / 8), mat=MAT_IRON, bevel=0.38)
    # 4 Lower molten slag slag-drain arches around base
    for a_deg in (45, 135, 225, 315):
        a = math.radians(a_deg)
        p = Vector((math.cos(a) * 14.5, math.sin(a) * 14.5, 4.2))
        b.add_glow_vent(p, (0, 0, a + math.pi * 0.5), (5.2, 1.4, 4.4), slats=4,
                        mat_frame=MAT_IRON, mat_glow=MAT_GLOW_MOLTEN)

    # 2. Main Tiered Blast-Furnace Shaft (Z = 11..56m)
    b.add_box((22.0, 22.0, 18.0), pos=(0, 0, 20.5), mat=MAT_IRON, bevel=0.85, taper_top=0.88)
    b.add_box((18.5, 18.5, 16.0), pos=(0, 0, 37.5), mat=MAT_HAZARD, bevel=0.75, taper_top=0.86)
    b.add_box((15.2, 15.2, 11.5), pos=(0, 0, 51.0), mat=MAT_IRON, bevel=0.60, taper_top=0.88)

    # Horizontal Steel Structural Belt Girders & Catwalk Decks
    for gz, gw in [(12.0, 25.5), (29.5, 22.8), (45.2, 19.6), (56.5, 17.5)]:
        b.add_box((gw, gw, 1.8), pos=(0, 0, gz), mat=MAT_IRON, bevel=0.22)
        b.add_box((gw + 1.0, gw + 1.0, 0.55), pos=(0, 0, gz + 1.0), mat=MAT_COPPER, bevel=0.08, uv_zone=UV_HAZARD_BAND)

    # 4 Massive Stepped Diagonal Brutalist Corner Buttresses (matching loading_ferrum_ix.jpg!)
    for sx in (-1, 1):
        for sy in (-1, 1):
            ang = math.atan2(sy, sx)
            # Lower massive sloped buttress fin
            b.add_beam_between((sx * 16.8, sy * 16.8, 0.0), (sx * 9.8, sy * 9.8, 30.0), 4.6, 5.2, mat=MAT_IRON, bevel=0.35)
            # Mid-level buttress pier
            b.add_beam_between((sx * 12.2, sy * 12.2, 22.0), (sx * 8.0, sy * 8.0, 47.0), 3.4, 3.8, mat=MAT_HAZARD, bevel=0.28)
            # Vertical armor rib spine
            b.add_box((2.4, 2.4, 48.0), pos=(sx * 10.6, sy * 10.6, 26.0), rot=(0, 0, ang), mat=MAT_IRON, bevel=0.22)
            # Copper pressure manifold pipes climbing the corner ribs
            b.add_flanged_pipe([
                (sx * 13.8, sy * 13.8, 2.0),
                (sx * 12.6, sy * 12.6, 18.0),
                (sx * 10.4, sy * 10.4, 42.0),
                (sx * 8.2,  sy * 8.2,  56.0),
            ], 0.65, 10, MAT_COPPER, MAT_IRON)

    # 3. External 3D Steel Lattice Scaffolding / Elevator Towers on Left & Right (loading_ferrum_ix.jpg signature!)
    for side in (-1, 1):
        b.add_truss_beam((side * 14.2, 0.0, 0.5), (side * 12.2, 0.0, 54.0), 4.2, 4.2, bays=10,
                         chord_r=0.32, mat=MAT_IRON, diag_mat=MAT_COPPER)

    # 4. HERO CENTERPIECE: Elevated Glowing Furnace Mouth + Cantilevered Molten Lava Pouring Spout (-Y Front!)
    # Recessed monumental furnace arch bay at Z = 29..41m
    b.add_box((11.6, 4.2, 11.8), pos=(0, -10.8, 34.8), mat=MAT_IRON, bevel=0.45)
    b.add_box((8.6, 3.0, 9.2), pos=(0, -11.4, 34.4), mat=MAT_GLOW_MOLTEN, bevel=0.35)
    # Armored eyebrow hood over furnace mouth
    b.add_box((12.4, 6.2, 2.4), pos=(0, -12.6, 40.8), rot=(math.radians(-10), 0, 0), mat=MAT_HAZARD, bevel=0.35)
    # Massive cantilevered steel pouring spout trough projecting out to Y = -18.5m
    b.add_beam_between((0, -10.5, 29.8), (0, -17.5, 25.8), 6.2, 2.2, mat=MAT_IRON, bevel=0.25)
    for sx in (-1, 1):
        b.add_beam_between((sx * 2.8, -10.5, 31.2), (sx * 2.4, -17.5, 27.2), 1.1, 2.2, mat=MAT_COPPER, bevel=0.14)
        # Diagonal support struts under pouring spout
        b.add_beam_between((sx * 3.4, -11.0, 17.0), (sx * 2.4, -16.8, 25.4), 1.3, 1.3, mat=MAT_IRON, bevel=0.12)
    # Sculpted glowing molten lava river pouring inside trough & cascading down to catch basin!
    b.add_beam_between((0, -10.8, 30.8), (0, -17.4, 26.8), 4.0, 1.1, mat=MAT_GLOW_MOLTEN, bevel=0.25)
    # Glowing vertical lava waterfall cascade!
    b.add_tube_between((0, -17.6, 26.6), (0, -18.2, 12.2), 1.85, 2.45, 16, mat=MAT_GLOW_MOLTEN)
    # Elevated industrial slag catch basin ledge at Z = 9..13m catching the waterfall
    b.add_box((12.5, 7.6, 4.2), pos=(0, -16.2, 10.2), mat=MAT_IRON, bevel=0.40)
    b.add_box((9.8, 5.2, 1.4), pos=(0, -16.8, 12.1), mat=MAT_GLOW_MOLTEN, bevel=0.28)
    # Secondary lower lava waterfall spilling to ground Z = 0.0!
    b.add_tube_between((0, -19.2, 11.8), (0, -19.5, 0.3), 1.35, 2.05, 14, mat=MAT_GLOW_MOLTEN)

    # 5. Upper Furnace Vents & 4 Towering Blast-Furnace Smokestack Crowns (Z = 56..70m)
    for side in (-1, 1):
        b.add_glow_vent((side * 7.8, 0, 38.0), (0, 0, side * math.pi * 0.5), (6.5, 1.4, 9.5),
                        slats=6, mat_frame=MAT_IRON, mat_glow=MAT_GLOW_MOLTEN)
    b.add_glow_vent((0, 9.5, 38.0), (0, 0, math.pi), (8.2, 1.4, 10.5),
                    slats=6, mat_frame=MAT_IRON, mat_glow=MAT_GLOW_MOLTEN)

    # Central elevated furnace cupola + 4 tall ringed smokestacks reaching 70m!
    b.add_cyl(6.2, 4.8, 7.5, 8, pos=(0, 0, 60.2), mat=MAT_HAZARD, bevel=0.35)
    b.add_cyl(4.2, 3.8, 2.5, 12, pos=(0, 0, 64.5), mat=MAT_GLOW_MOLTEN)
    for sx in (-1, 1):
        for sy in (-1, 1):
            px, py = sx * 5.6, sy * 5.6
            b.add_cyl(2.1, 1.55, 14.5, 14, pos=(px, py, 62.8), mat=MAT_IRON, bevel=0.18)
            for rz in (59.5, 64.5, 68.2):
                b.add_torus(1.95, 0.34, 16, 8, pos=(px, py, rz), mat=MAT_COPPER)
            # Glowing warning beacon crown at 70m apex!
            b.add_sphere(0.85, 12, 8, pos=(px, py, 70.0), mat=MAT_GLOW_MOLTEN)

    return b.build_object(mats, target_size_xyz=(38.0, 38.0, 70.0), fit_mode="height")


# -----------------------------------------------------------------------------
# F3-05: Architecture — Cidadela do Núcleo da Refinaria (arch_ferrum_refinery_citadel.fbx)
# Target: 54 x 96 x 54 m | Colossal 96m iron-obsidian cathedral + 3 giant glowing amber reactor halo rings
# -----------------------------------------------------------------------------
def build_f3_05_refinery_citadel(mats):
    b = FerrumMeshBuilder("arch_ferrum_refinery_citadel", uv_scale=0.11)

    # 1. Monumental Stepped Octagonal Obsidian-Slag Fortress Bastion (Z = 0..18m)
    b.add_cyl(27.0, 24.5, 7.5, 8, pos=(0, 0, 3.75), rot=(0, 0, math.pi / 8), mat=MAT_SLAG, bevel=0.75)
    b.add_cyl(23.5, 20.5, 10.5, 8, pos=(0, 0, 12.75), rot=(0, 0, math.pi / 8), mat=MAT_IRON, bevel=0.65)
    # 8 Radiant Lava Intake Furnace Arches around base!
    for i in range(8):
        a = (i / 8) * 2.0 * math.pi
        p = Vector((math.cos(a) * 21.8, math.sin(a) * 21.8, 7.2))
        b.add_box((7.2, 3.6, 10.5), pos=p, rot=(0, 0, a + math.pi * 0.5), mat=MAT_IRON, bevel=0.38)
        b.add_glow_vent(p + Vector((math.cos(a) * 1.4, math.sin(a) * 1.4, -0.4)),
                        (0, 0, a + math.pi * 0.5), (5.0, 1.4, 7.6), slats=5,
                        mat_frame=MAT_GOLD, mat_glow=MAT_GLOW_MOLTEN)

    # 2. Central Brutalist Gothic-Anunnaki Citadel Spire (Z = 18..86m)
    b.add_cyl(17.2, 14.4, 24.0, 8, pos=(0, 0, 30.0), rot=(0, 0, math.pi / 8), mat=MAT_HAZARD, bevel=0.65)
    b.add_cyl(13.8, 10.8, 24.0, 8, pos=(0, 0, 54.0), rot=(0, 0, math.pi / 8), mat=MAT_IRON, bevel=0.55)
    b.add_cyl(9.8,  5.8,  20.0, 8, pos=(0, 0, 76.0), rot=(0, 0, math.pi / 8), mat=MAT_HAZARD, bevel=0.45)

    # 8 Towering Vertical Fluted Armor Buttress Fins + Brushed Gold Anunnaki Chevron Ribs!
    for i in range(8):
        a = (i / 8) * 2.0 * math.pi + math.pi / 8
        ca, sa = math.cos(a), math.sin(a)
        b.add_beam_between((ca * 21.0, sa * 21.0, 8.0), (ca * 10.5, sa * 10.5, 76.0), 3.0, 4.4, mat=MAT_IRON, bevel=0.28)
        # Anunnaki brushed gold vertical inlay spine on every other rib
        if i % 2 == 0:
            b.add_beam_between((ca * 22.2, sa * 22.2, 12.0), (ca * 11.4, sa * 11.4, 74.0), 1.1, 1.4, mat=MAT_GOLD, bevel=0.14)

    # 4 Colossal Monumental Furnace Cathedral Windows on N/S/E/W faces!
    for i in range(4):
        a = i * math.pi * 0.5
        ca, sa = math.cos(a), math.sin(a)
        # Lower vaulted cathedral glow chamber (Z = 22..44m)
        b.add_box((8.8, 2.8, 21.0), pos=(ca * 15.2, sa * 15.2, 33.0), rot=(0, 0, a + math.pi * 0.5),
                  mat=MAT_GOLD, bevel=0.35)
        b.add_box((6.4, 3.2, 18.5), pos=(ca * 15.6, sa * 15.6, 33.0), rot=(0, 0, a + math.pi * 0.5),
                  mat=MAT_GLOW_MOLTEN, bevel=0.28)
        # Upper lancet furnace slit (Z = 48..66m)
        b.add_box((4.4, 2.4, 16.0), pos=(ca * 12.2, sa * 12.2, 56.0), rot=(0, 0, a + math.pi * 0.5),
                  mat=MAT_GLOW_MOLTEN, bevel=0.22)

    # 3. Four Towering Flanking Corner Furnace Spire-Pylons + Flying Steel Truss Bridges!
    for sx in (-1, 1):
        for sy in (-1, 1):
            px, py = sx * 19.5, sy * 19.5
            b.add_cyl(5.2, 3.4, 52.0, 8, pos=(px, py, 26.0), mat=MAT_IRON, bevel=0.32)
            b.add_cyl(3.2, 1.2, 12.0, 8, pos=(px, py, 58.0), mat=MAT_GOLD, bevel=0.22)
            b.add_sphere(1.6, 12, 8, pos=(px, py, 64.5), mat=MAT_GLOW_MOLTEN)
            # Flying steel truss buttress connecting corner pylon to central citadel!
            b.add_truss_beam((px * 0.88, py * 0.88, 28.0), (px * 0.52, py * 0.52, 42.0),
                             2.8, 3.2, bays=4, chord_r=0.26, mat=MAT_IRON, diag_mat=MAT_COPPER)
            b.add_truss_beam((px * 0.85, py * 0.85, 48.0), (px * 0.45, py * 0.45, 58.0),
                             2.4, 2.6, bays=4, chord_r=0.22, mat=MAT_IRON, diag_mat=MAT_GOLD)

    # 4. HERO MOTIF: THREE COLOSSAL GLOWING AMBER-GOLD REACTOR HALO RINGS (Tribute to loading_ferrum_ix.jpg!)
    ring_specs = [
        (20.5, 1.45, 48.0, (math.radians(8),  math.radians(-6), 0)),
        (17.5, 1.25, 62.0, (math.radians(-9), math.radians(7),  0)),
        (13.8, 1.05, 74.5, (math.radians(6),  math.radians(8),  0)),
    ]
    for maj_r, min_r, rz, rrot in ring_specs:
        # Outer dark armored steel structural ring
        b.add_torus(maj_r, min_r, 36, 12, pos=(0, 0, rz), rot=rrot, mat=MAT_IRON)
        # Inner glowing molten-amber reactor plasma ring!
        b.add_torus(maj_r - min_r * 0.78, min_r * 0.56, 36, 10, pos=(0, 0, rz), rot=rrot, mat=MAT_GLOW_MOLTEN)
        # Gold Anunnaki collar clamps every 45° around ring
        rmat = Matrix.Translation((0, 0, rz)) @ Euler(rrot, "XYZ").to_matrix().to_4x4()
        for ci in range(8):
            ca = (ci / 8) * 2.0 * math.pi
            cp = rmat @ Vector((math.cos(ca) * maj_r, math.sin(ca) * maj_r, 0))
            b.add_box((min_r * 2.4, min_r * 2.4, min_r * 2.5), pos=cp, rot=(0, 0, ca), mat=MAT_GOLD, bevel=0.25)
        # 4 steel radial support struts anchoring ring to citadel core
        for si in range(4):
            sa = (si / 4) * 2.0 * math.pi + math.pi / 4
            p_in = Vector((math.cos(sa) * 9.0, math.sin(sa) * 9.0, rz - 4.0))
            p_out = rmat @ Vector((math.cos(sa) * (maj_r - 0.6), math.sin(sa) * (maj_r - 0.6), 0))
            b.add_beam_between(p_in, p_out, 1.6, 1.6, mat=MAT_COPPER, bevel=0.16)

    # 5. Monumental Crowned Reactor Core & Lightning-Conductor Apex Spire (Z = 84..96m)
    b.add_cyl(6.2, 4.2, 4.5, 8, pos=(0, 0, 86.2), mat=MAT_GOLD, bevel=0.28)
    b.add_faceted_crystal((0, 0, 90.8), 3.4, 7.6, sides=8, mat=MAT_GLOW_MOLTEN)
    # 4 curved crown prong spires flanking the incandescent core
    for i in range(4):
        a = i * math.pi * 0.5
        b.add_beam_between((math.cos(a) * 5.2, math.sin(a) * 5.2, 85.0),
                           (math.cos(a) * 2.2, math.sin(a) * 2.2, 95.8), 1.35, 1.35, mat=MAT_IRON, bevel=0.15)
    b.add_cyl(0.6, 0.15, 4.5, 10, pos=(0, 0, 94.5), mat=MAT_GOLD)

    return b.build_object(mats, target_size_xyz=(54.0, 54.0, 96.0), fit_mode="height")


# -----------------------------------------------------------------------------
# F3-06: Architecture [F] — Portão Blindado da Refinaria (arch_ferrum_refinery_blast_gate.fbx)
# Target: 14.0 x 10.5 x 4.0 m | STRICTLY < 24m! Twin hydraulic blast doors + chevron stripes + Anunnaki seal
# -----------------------------------------------------------------------------
def build_f3_06_blast_gate(mats):
    b = FerrumMeshBuilder("arch_ferrum_refinery_blast_gate", uv_scale=0.38)

    # 1. Heavy Reinforced Archway Frame Piers (Left/Right at X = ±5.6m, Z = 0..10.5m)
    for side in (-1, 1):
        px = side * 5.65
        # Massive battered base footing pier
        b.add_box((2.7, 3.8, 3.2), pos=(px, 0, 1.6), mat=MAT_IRON, bevel=0.16, taper_top=0.90)
        # Main vertical armored pillar column
        b.add_box((2.2, 3.2, 7.2), pos=(px, 0, 6.4), mat=MAT_HAZARD, bevel=0.14)
        # Angled outer buttress fin
        b.add_beam_between((px + side * 1.1, 0, 0.2), (px + side * 0.65, 0, 9.2), 1.0, 2.2, mat=MAT_IRON, bevel=0.10)
        # Glowing vertical amber-red lock status strips on front (-Y) and back (+Y) faces!
        for face_y in (-1.62, 1.62):
            b.add_box((0.28, 0.14, 6.4), pos=(px - side * 0.52, face_y, 5.2), mat=MAT_GLOW_MOLTEN, bevel=0.03)
            b.add_rivet_row((px + side * 0.45, face_y, 1.4), (px + side * 0.45, face_y, 8.8), 9, 0.08, MAT_GOLD)
        # Heavy bronze hydraulic locking manifold box on outer flank
        b.add_box((0.95, 1.8, 2.4), pos=(px + side * 1.25, 0, 4.4), mat=MAT_COPPER, bevel=0.08)
        b.add_valve_wheel((px + side * 1.75, -0.35, 4.4), (side, 0, 0), 0.48, spokes=5, mat=MAT_GOLD, hub_mat=MAT_IRON)

    # 2. Heavy Overhead Armored Lintel Gantry Beam & Warning Beacons (Z = 8.4..10.5m)
    b.add_box((14.0, 3.9, 1.9), pos=(0, 0, 9.35), mat=MAT_IRON, bevel=0.18)
    # Hazard yellow-black warning fascia strip across lintel front & back!
    for face_y in (-1.96, 1.96):
        b.add_box((11.6, 0.14, 0.68), pos=(0, face_y, 9.15), mat=MAT_COPPER, bevel=0.03, uv_zone=UV_HAZARD_BAND)
    # Overhead steel crane rail & twin glowing amber lock beacons
    b.add_box((12.4, 2.4, 0.55), pos=(0, 0, 10.35), mat=MAT_HAZARD, bevel=0.08)
    for bx in (-4.4, 0.0, 4.4):
        b.add_cyl(0.36, 0.28, 0.42, 14, pos=(bx, -1.35, 10.35), mat=MAT_COPPER, bevel=0.04)
        b.add_sphere(0.28, 12, 8, pos=(bx, -1.35, 10.62), mat=MAT_GLOW_MOLTEN)

    # 3. TWIN INTERLOCKING HYDRAULIC BLAST DOORS (X = -4.5..+4.5m, Z = 0..8.4m)
    # Steel sill threshold plate at Z = 0.0..0.32m
    b.add_box((9.6, 3.4, 0.32), pos=(0, 0, 0.16), mat=MAT_IRON, bevel=0.06)
    for side in (-1, 1):
        # Main armored door slab (slightly recessed inside frame)
        b.add_box((4.42, 1.55, 8.15), pos=(side * 2.26, 0, 4.35), mat=MAT_IRON, bevel=0.10)
        # Raised beveled armor bulkhead ribs on front & back
        for face_y in (-0.84, 0.84):
            b.add_box((3.75, 0.24, 6.95), pos=(side * 2.32, face_y, 4.35), mat=MAT_HAZARD, bevel=0.08)
            # Lower diagonal hazard warning stripe band across both door leaves!
            b.add_box((3.65, 0.28, 1.05), pos=(side * 2.32, face_y, 1.65),
                      mat=MAT_COPPER, bevel=0.04, uv_zone=UV_HAZARD_BAND)
            # Horizontal reinforced steel lock-bar beams
            for bz in (3.1, 5.7):
                b.add_box((3.95, 0.34, 0.44), pos=(side * 2.30, face_y, bz), mat=MAT_IRON, bevel=0.05)
                b.add_rivet_row((side * 0.65, face_y + (0.18 if face_y > 0 else -0.18), bz),
                                (side * 4.0, face_y + (0.18 if face_y > 0 else -0.18), bz), 6, 0.075, MAT_GOLD)
        # 2 Colossal Diagonal Hydraulic Locking Pistons per door leaf (4 total on front & back!)
        for face_y in (-1.18, 1.18):
            b.add_hydraulic_piston((side * 4.75, face_y, 7.65), (side * 1.45, face_y, 5.45),
                                   0.26, MAT_COPPER, MAT_GOLD, MAT_IRON)
            b.add_hydraulic_piston((side * 4.75, face_y, 1.25), (side * 1.45, face_y, 3.25),
                                   0.26, MAT_COPPER, MAT_GOLD, MAT_IRON)

    # 4. HERO CENTERPIECE: Central Circular Anunnaki Kinetic Seal Emblem across the door seam!
    for face_y in (-1.08, 1.08):
        ny = -1.0 if face_y < 0 else 1.0
        sc = Vector((0, face_y, 4.45))
        b.add_cyl(1.62, 1.52, 0.36, 24, pos=sc, rot=(math.radians(90), 0, 0), mat=MAT_IRON, bevel=0.06)
        b.add_torus(1.48, 0.16, 28, 10, pos=sc + Vector((0, ny * 0.14, 0)), rot=(math.radians(90), 0, 0), mat=MAT_GOLD)
        b.add_torus(1.06, 0.11, 24, 10, pos=sc + Vector((0, ny * 0.20, 0)), rot=(math.radians(90), 0, 0), mat=MAT_GLOW_CYAN)
        b.add_torus(0.64, 0.09, 20, 8, pos=sc + Vector((0, ny * 0.22, 0)), rot=(math.radians(90), 0, 0), mat=MAT_GOLD)
        b.add_sphere(0.46, 16, 12, pos=sc + Vector((0, ny * 0.18, 0)), scale=(1.0, 0.45, 1.0), mat=MAT_GLOW_MOLTEN)
        # 8 Radial interlocking Anunnaki seal teeth
        for ti in range(8):
            ta = (ti / 8) * 2.0 * math.pi
            tp = sc + Vector((math.cos(ta) * 1.32, ny * 0.18, math.sin(ta) * 1.32))
            b.add_box((0.36, 0.24, 0.26), pos=tp, rot=(0, ta, 0), mat=MAT_GOLD, bevel=0.04)

    return b.build_object(mats, target_size_xyz=(14.0, 4.0, 10.5), fit_mode="xyz")


# -----------------------------------------------------------------------------
# F3-07: Architecture — Cúpula Civil Pressurizada (arch_ferrum_civic_dome.fbx)
# Target: 26 x 18 x 26 m | Geodesic steel ribs + glowing teal-blue armored glass + airlock bay + fans
# -----------------------------------------------------------------------------
def build_f3_07_civic_dome(mats):
    b = FerrumMeshBuilder("arch_ferrum_civic_dome", uv_scale=0.22)

    # 1. Stepped Heavy Armored Foundation Ring & Blast Skirt (Z = 0..3.6m, R = 13.0m)
    b.add_cyl(13.0, 12.6, 1.8, 24, pos=(0, 0, 0.9), mat=MAT_IRON, bevel=0.18)
    b.add_cyl(12.2, 11.8, 2.0, 24, pos=(0, 0, 2.7), mat=MAT_CIVIC, bevel=0.16)
    b.add_torus(12.1, 0.35, 32, 10, pos=(0, 0, 3.6), mat=MAT_IRON)

    # 2. Geodesic Hemispherical Armored Glass Dome Shell (Z = 3.4..16.2m, R = 11.6m)
    # Build smooth faceted dome shell in MAT_CIVIC (white-slate & glowing turquoise glass!)
    dome_r = 11.4
    dome_z0 = 3.5
    lat_steps = 6
    lon_steps = 16
    ring_pts = []
    for li in range(lat_steps + 1):
        phi = (li / lat_steps) * (math.pi * 0.48)
        rr = dome_r * math.cos(phi)
        zz = dome_z0 + dome_r * math.sin(phi) * 1.06
        pts = []
        for lj in range(lon_steps):
            theta = (lj / lon_steps) * 2.0 * math.pi + (math.pi / lon_steps if li % 2 == 1 else 0.0)
            pts.append(Vector((rr * math.cos(theta), rr * math.sin(theta), zz)))
        ring_pts.append(pts)

    # Create faceted armored civic glass dome panels & alternating glowing cyan viewport skylights!
    for li in range(lat_steps):
        rA, rB = ring_pts[li], ring_pts[li + 1]
        for lj in range(lon_steps):
            jn = (lj + 1) % lon_steps
            p0, p1, p2, p3 = rA[lj], rA[jn], rB[jn], rB[lj]
            v0, v1, v2, v3 = b.bm.verts.new(p0), b.bm.verts.new(p1), b.bm.verts.new(p2), b.bm.verts.new(p3)
            f1 = b.bm.faces.new((v0, v1, v2))
            f2 = b.bm.faces.new((v0, v2, v3))
            # Alternate luminous cyan glass skylights & weathered white-slate civic armor panels!
            is_glass = (li in (1, 2, 3, 4)) and ((lj + li) % 2 == 0)
            mat_p = MAT_GLOW_CYAN if is_glass else MAT_CIVIC
            b._tag_faces([f1, f2], mat_p, smooth=False, uv_scale=0.25)

    # Thick Extruded Weathered Gunmetal Geodesic Structural Ribs + Bolted Hub Bosses!
    for li in range(lat_steps):
        rA, rB = ring_pts[li], ring_pts[li + 1]
        for lj in range(lon_steps):
            jn = (lj + 1) % lon_steps
            # Horizontal ring chord
            b.add_beam_between(rA[lj], rA[jn], 0.44, 0.48, mat=MAT_IRON)
            # Triangulated geodesic struts
            b.add_beam_between(rA[lj], rB[lj], 0.42, 0.46, mat=MAT_IRON)
            b.add_beam_between(rA[jn], rB[lj], 0.36, 0.40, mat=MAT_HAZARD)
            # Bolted hub boss at each geodesic node
            if li > 0:
                b.add_sphere(0.36, 8, 6, pos=rA[lj], mat=MAT_COPPER)

    # 3. Apex Pressure-Vent Cupola & Beacon Crown (Z = 15.2..18.0m)
    b.add_cyl(3.2, 2.5, 1.8, 16, pos=(0, 0, 15.8), mat=MAT_IRON, bevel=0.16)
    b.add_torus(2.6, 0.32, 24, 10, pos=(0, 0, 16.6), mat=MAT_GLOW_CYAN)
    b.add_cyl(2.1, 1.4, 1.1, 16, pos=(0, 0, 17.2), mat=MAT_CIVIC, bevel=0.14)
    b.add_cyl(0.45, 0.25, 1.2, 12, pos=(0, 0, 17.7), mat=MAT_GOLD)

    # 4. Prominent Pressurized Airlock Entrance Bay (-Y Front!)
    b.add_box((6.8, 6.2, 5.4), pos=(0, -11.4, 2.7), mat=MAT_CIVIC, bevel=0.32, taper_top=0.88)
    b.add_box((7.4, 1.4, 5.8), pos=(0, -14.2, 2.9), mat=MAT_IRON, bevel=0.22)
    # Recessed twin pressurized airlock doors + cyan overhead status strip
    b.add_box((4.4, 0.5, 4.2), pos=(0, -14.75, 2.15), mat=MAT_HAZARD, bevel=0.10)
    b.add_box((0.28, 0.58, 4.0), pos=(0, -14.80, 2.15), mat=MAT_GOLD)
    b.add_box((4.8, 0.35, 0.42), pos=(0, -14.85, 4.68), mat=MAT_GLOW_CYAN, bevel=0.06)
    # Hazard threshold ramp at front entrance
    b.add_box((5.6, 1.6, 0.32), pos=(0, -15.4, 0.16), mat=MAT_COPPER, bevel=0.06, uv_zone=UV_HAZARD_BAND)

    # 5. Four Heavy External Atmospheric Filter & Cooling Fan Units around Base Perimeter!
    for a_deg in (45, 135, 225, 315):
        a = math.radians(a_deg)
        fc = Vector((math.cos(a) * 12.6, math.sin(a) * 12.6, 3.0))
        rot_z = a + math.pi * 0.5
        # Armored fan housing box + cylindrical turbine shroud
        b.add_box((3.8, 2.8, 4.4), pos=fc, rot=(0, 0, rot_z), mat=MAT_IRON, bevel=0.22)
        fan_face = fc + Vector((math.cos(a) * 1.45, math.sin(a) * 1.45, 0.35))
        b.add_torus(1.35, 0.24, 20, 10, pos=fan_face, rot=(math.radians(90), 0, rot_z), mat=MAT_COPPER)
        b.add_cyl(1.22, 1.22, 0.18, 18, pos=fan_face - Vector((math.cos(a) * 0.2, math.sin(a) * 0.2, 0)),
                  rot=(math.radians(90), 0, rot_z), mat=MAT_GLOW_CYAN)
        # Spinning 5-blade industrial fan inside shroud
        u_dir = Vector((-math.sin(a), math.cos(a), 0))
        v_dir = Vector((0, 0, 1))
        for bi in range(5):
            ba = (bi / 5) * 2.0 * math.pi
            tip = fan_face + (u_dir * math.cos(ba) + v_dir * math.sin(ba)) * 1.15
            b.add_beam_between(fan_face, tip, 0.28, 0.12, mat=MAT_IRON)
        # Flanged copper intake duct sweeping upward into dome wall
        b.add_flanged_pipe([
            fc + Vector((0, 0, 2.1)),
            fc + Vector((0, 0, 3.6)),
            Vector((math.cos(a) * 10.6, math.sin(a) * 10.6, 6.2)),
        ], 0.48, 10, MAT_COPPER, MAT_IRON)

    return b.build_object(mats, target_size_xyz=(26.0, 26.0, 18.0), fit_mode="height")


# -----------------------------------------------------------------------------
# F3-08: Architecture — Arco Estrutural Rebitado das Pontes de Lava (arch_ferrum_riveted_bridge_arch.fbx)
# Target: 17.0 x 11.5 x 4.0 m | Wide pass-through riveted steel truss bridge portal + amber warning lamps
# -----------------------------------------------------------------------------
def build_f3_08_bridge_arch(mats):
    b = FerrumMeshBuilder("arch_ferrum_riveted_bridge_arch", uv_scale=0.35)

    # 1. Twin Massive Battered Bridge Piers at X = ±7.3m (Clean 12m wide pass-through in center!)
    for side in (-1, 1):
        px = side * 7.35
        # Scorched slag-patina concrete/iron footing base (Z = 0..2.2m)
        b.add_box((2.8, 4.0, 2.2), pos=(px, 0, 1.1), mat=MAT_SLAG, bevel=0.18, taper_top=0.90)
        # Main riveted steel vertical pier column (Z = 2.0..7.2m)
        b.add_box((2.2, 3.3, 5.4), pos=(px, 0, 4.7), mat=MAT_IRON, bevel=0.14)
        # Hazard warning collar plate facing roadway inside!
        b.add_box((0.22, 2.8, 1.25), pos=(px - side * 1.12, 0, 2.8), mat=MAT_COPPER, bevel=0.04, uv_zone=UV_HAZARD_BAND)
        # Bolted gusset brackets on inner/outer faces
        b.add_beam_between((px - side * 1.0, 0, 5.2), (px - side * 2.4, 0, 7.8), 0.75, 2.2, mat=MAT_HAZARD, bevel=0.08)
        b.add_rivet_row((px, -1.68, 2.4), (px, -1.68, 7.2), 7, 0.085, MAT_GOLD)
        b.add_rivet_row((px,  1.68, 2.4), (px,  1.68, 7.2), 7, 0.085, MAT_GOLD)

    # 2. Sweeping Multi-Ribbed 3D Steel Lattice Truss Arch Spanning X = -7.3..+7.3m (Clearance > 8.0m!)
    segs = 14
    inner_pts_f, inner_pts_b = [], []
    outer_pts_f, outer_pts_b = [], []
    for i in range(segs + 1):
        t = i / segs
        ang = math.pi * (1.0 - t)  # pi (left) -> 0 (right)
        ix = math.cos(ang) * 6.45
        iz = 5.4 + math.sin(ang) * 4.15
        ox = math.cos(ang) * 8.15
        oz = 6.2 + math.sin(ang) * 5.05
        inner_pts_f.append(Vector((ix, -1.45, iz)))
        inner_pts_b.append(Vector((ix,  1.45, iz)))
        outer_pts_f.append(Vector((ox, -1.55, oz)))
        outer_pts_b.append(Vector((ox,  1.55, oz)))

    # Arch chord beams + web cross-trusses + transverse portal braces
    for i in range(segs):
        for arr in (inner_pts_f, inner_pts_b, outer_pts_f, outer_pts_b):
            b.add_beam_between(arr[i], arr[i + 1], 0.44, 0.44, mat=MAT_IRON, bevel=0.05)
        # Radial web struts + X-diagonals on front & back arch faces!
        for in_a, out_a in [(inner_pts_f, outer_pts_f), (inner_pts_b, outer_pts_b)]:
            b.add_beam_between(in_a[i], out_a[i], 0.28, 0.28, mat=MAT_HAZARD)
            b.add_beam_between(in_a[i], out_a[i + 1], 0.24, 0.24, mat=MAT_COPPER)
            b.add_beam_between(out_a[i], in_a[i + 1], 0.24, 0.24, mat=MAT_COPPER)
        # Overhead transverse depth ties connecting front & back trusses
        b.add_beam_between(inner_pts_f[i], inner_pts_b[i], 0.30, 0.30, mat=MAT_IRON)
        b.add_beam_between(outer_pts_f[i], outer_pts_b[i], 0.32, 0.32, mat=MAT_IRON)
        if i % 2 == 0:
            b.add_beam_between(outer_pts_f[i], outer_pts_b[i + 1], 0.22, 0.22, mat=MAT_HAZARD)

    # 3. Heavy Riveted Crown Keystone Box + Overhead Warning Beacon Lamps!
    b.add_box((3.2, 3.6, 1.5), pos=(0, 0, 10.6), mat=MAT_HAZARD, bevel=0.14)
    b.add_box((2.4, 3.72, 0.52), pos=(0, 0, 10.55), mat=MAT_COPPER, bevel=0.04, uv_zone=UV_HAZARD_BAND)
    # 4 Industrial glowing amber warning beacons mounted along upper arch crest
    for idx in (3, 6, 8, 11):
        p_top = (outer_pts_f[idx] + outer_pts_b[idx]) * 0.5 + Vector((0, 0, 0.32))
        b.add_cyl(0.28, 0.22, 0.34, 12, pos=p_top, mat=MAT_COPPER, bevel=0.03)
        b.add_sphere(0.24, 12, 8, pos=p_top + Vector((0, 0, 0.26)), mat=MAT_GLOW_MOLTEN)
    # Hanging industrial catenary power cables looping beneath the arch shoulders
    for side in (-1, 1):
        b.add_catenary_cable((side * 6.4, -1.2, 6.2), (side * 3.0, -1.2, 9.2), 0.75, 0.08, 10, 8, MAT_COPPER)

    return b.build_object(mats, target_size_xyz=(17.0, 4.0, 11.5), fit_mode="xyz")


# -----------------------------------------------------------------------------
# F3-09: Architecture — Muralha de Dutos Ácidos & Tubulações (arch_ferrum_acid_pipe_wall.fbx)
# Target: 15.0 x 8.5 x 4.0 m | Heavy retaining wall + giant flanged pipes + valves + leaking emerald acid spouts
# -----------------------------------------------------------------------------
def build_f3_09_acid_pipe_wall(mats):
    b = FerrumMeshBuilder("arch_ferrum_acid_pipe_wall", uv_scale=0.35)

    # 1. Heavy Battered 3-Bay Industrial Retaining Wall (15m wide x 8.5m tall)
    b.add_box((15.0, 2.8, 7.6), pos=(0, 0.45, 3.8), mat=MAT_IRON, bevel=0.18, taper_top=0.92)
    # Top overhanging corroded steel walkway ledge & handrail!
    b.add_box((15.2, 3.6, 0.65), pos=(0, 0.20, 7.65), mat=MAT_ACID_GRATE, bevel=0.08)
    for rx in (-7.2, -3.6, 0.0, 3.6, 7.2):
        b.add_beam_between((rx, -1.45, 7.95), (rx, -1.45, 8.85), 0.14, 0.14, mat=MAT_IRON)
    b.add_beam_between((-7.2, -1.45, 8.82), (7.2, -1.45, 8.82), 0.12, 0.12, mat=MAT_COPPER)
    b.add_beam_between((-7.2, -1.45, 8.38), (7.2, -1.45, 8.38), 0.10, 0.10, mat=MAT_IRON)

    # 4 Vertical Heavy Structural Buttress Piers dividing wall into 3 recessed bays
    for bx in (-6.8, -2.25, 2.25, 6.8):
        b.add_box((1.25, 3.55, 7.8), pos=(bx, 0.18, 3.9), mat=MAT_HAZARD, bevel=0.12)
        b.add_box((1.35, 0.25, 0.72), pos=(bx, -1.62, 6.4), mat=MAT_COPPER, bevel=0.04, uv_zone=UV_HAZARD_BAND)

    # 2. Three Massive Parallel Corroded Copper & Iron Pipelines with Flanges & Valves!
    # Upper giant pressure conduit (Z = 5.9m)
    b.add_flanged_pipe([(-7.4, -1.15, 5.9), (-2.2, -1.15, 5.9), (2.2, -1.15, 5.9), (7.4, -1.15, 5.9)],
                       0.52, 14, MAT_COPPER, MAT_IRON)
    # Mid curved S-bend chemical conduit (Z = 4.2m -> dips into outfall manifold)
    b.add_flanged_pipe([(-7.4, -1.25, 4.3), (-3.8, -1.25, 4.3), (-3.8, -1.25, 3.4),
                        (3.8, -1.25, 3.4), (3.8, -1.25, 4.3), (7.4, -1.25, 4.3)],
                       0.38, 12, MAT_IRON, MAT_COPPER)
    # Vertical chemical riser pipes feeding into each of the 3 outfall bays!
    for bay_x in (-4.5, 0.0, 4.5):
        b.add_flanged_pipe([(bay_x - 0.85, -1.18, 5.9), (bay_x - 0.85, -1.18, 2.55)], 0.26, 10, MAT_COPPER, MAT_IRON)
        # Industrial brass pressure valve wheel on each bay!
        b.add_valve_wheel((bay_x + 0.72, -1.65, 4.35), (0, -1, 0), 0.56, spokes=5, mat=MAT_GOLD, hub_mat=MAT_IRON)

    # 3. Three Hooded Acid Drainage Outfall Spouts + Sculpted Glowing Emerald Acid Cascades!
    for bay_x in (-4.5, 0.0, 4.5):
        # Corroded steel drainage grating frame recessed in wall
        b.add_box((2.9, 0.95, 2.3), pos=(bay_x, -1.05, 1.85), mat=MAT_ACID_GRATE, bevel=0.10)
        # Projecting cylindrical acid outfall culvert spout
        b.add_cyl(0.68, 0.62, 1.45, 16, pos=(bay_x, -1.55, 1.85), rot=(math.radians(90), 0, 0), mat=MAT_IRON, bevel=0.06)
        b.add_torus(0.65, 0.11, 18, 8, pos=(bay_x, -2.22, 1.85), rot=(math.radians(90), 0, 0), mat=MAT_COPPER)
        # Glowing emerald viscous acid stream pouring out of pipe & pooling at wall base (Z=0.0!)
        b.add_tube_between((bay_x, -2.05, 1.72), (bay_x, -2.38, 0.18), 0.42, 0.56, 14, mat=MAT_GLOW_ACID)
        # Glowing emerald pooled acid puddle at foot of outfall
        b.add_cyl(1.45, 1.32, 0.22, 16, pos=(bay_x, -2.28, 0.11), mat=MAT_GLOW_ACID, bevel=0.06)
        # Acid-crusted grate lip
        b.add_box((3.2, 1.35, 0.34), pos=(bay_x, -1.65, 0.17), mat=MAT_ACID_GRATE, bevel=0.06)

    return b.build_object(mats, target_size_xyz=(15.0, 4.0, 8.5), fit_mode="xyz")


# -----------------------------------------------------------------------------
# F3-10: Architecture — Abrigo Pressurizado dos 400 Operários (arch_ferrum_worker_shelter.fbx)
# Target: 7.5 x 4.5 x 6.0 m | Prefab armored refuge cabin + hatch door + air-scrubber + O2 tanks
# -----------------------------------------------------------------------------
def build_f3_10_worker_shelter(mats):
    b = FerrumMeshBuilder("arch_ferrum_worker_shelter", uv_scale=0.45)

    # 1. Heavy Bolted Steel Leveling Skids & Sub-Floor Deck (Z = 0..0.48m)
    for sx in (-3.1, -1.1, 1.1, 3.1):
        b.add_box((0.55, 5.7, 0.42), pos=(sx, 0, 0.21), mat=MAT_IRON, bevel=0.06)
    b.add_box((7.3, 5.4, 0.32), pos=(0, 0, 0.48), mat=MAT_HAZARD, bevel=0.08)

    # 2. Chamfered Octagonal Armored Prefab Hull (Z = 0.6..3.65m)
    b.add_box((7.1, 5.2, 2.35), pos=(0, 0, 1.82), mat=MAT_IRON, bevel=0.32)
    # Sloped chamfered roof shell (clean weathered civic titanium armor!)
    b.add_box((6.8, 5.0, 0.95), pos=(0, 0, 3.22), mat=MAT_CIVIC, bevel=0.28, taper_top=0.76)
    # 5 Heavy External Corrugated Structural Reinforcement Arch Ribs wrapping the cabin!
    for rx in (-3.0, -1.5, 0.0, 1.5, 3.0):
        b.add_box((0.36, 5.45, 2.50), pos=(rx, 0, 1.84), mat=MAT_HAZARD, bevel=0.06)
        b.add_box((0.38, 4.85, 0.98), pos=(rx, 0, 3.24), mat=MAT_IRON, bevel=0.06, taper_top=0.76)

    # 3. Sealed Pressure Airlock Hatch Door & Storm Awning on Front (-Y!)
    # Recessed armored doorframe
    b.add_box((2.15, 0.65, 2.48), pos=(-0.75, -2.65, 1.75), mat=MAT_HAZARD, bevel=0.10)
    # Pressurized hatch leaf with rounded corners (beveled) + viewing porthole + locking wheel!
    b.add_box((1.55, 0.36, 2.15), pos=(-0.75, -2.85, 1.72), mat=MAT_CIVIC, bevel=0.18)
    b.add_cyl(0.32, 0.28, 0.22, 16, pos=(-0.75, -2.98, 2.18), rot=(math.radians(90), 0, 0), mat=MAT_IRON)
    b.add_cyl(0.24, 0.24, 0.14, 16, pos=(-0.75, -3.02, 2.18), rot=(math.radians(90), 0, 0), mat=MAT_GLOW_CYAN)
    b.add_valve_wheel((-0.30, -3.12, 1.48), (0, -1, 0), 0.26, spokes=4, mat=MAT_GOLD, hub_mat=MAT_IRON)
    # Metal entry steps grounded at Z = 0.0
    b.add_box((1.95, 0.85, 0.28), pos=(-0.75, -3.15, 0.14), mat=MAT_IRON, bevel=0.04)
    # Storm awning visor + glowing amber exterior status light!
    b.add_box((2.55, 0.92, 0.24), pos=(-0.75, -3.02, 3.05), rot=(math.radians(14), 0, 0), mat=MAT_IRON, bevel=0.05)
    b.add_box((0.68, 0.24, 0.20), pos=(-0.75, -3.38, 3.02), mat=MAT_GLOW_MOLTEN, bevel=0.04)

    # Side armored glowing cyan cabin viewport window (front-right)
    b.add_box((2.15, 0.34, 1.05), pos=(1.75, -2.64, 2.02), mat=MAT_IRON, bevel=0.08)
    b.add_box((1.75, 0.24, 0.72), pos=(1.75, -2.72, 2.02), mat=MAT_GLOW_CYAN, bevel=0.04)
    # Hazard stripe safety bumper along lower front base
    b.add_box((2.85, 0.22, 0.36), pos=(1.85, -2.68, 0.85), mat=MAT_COPPER, bevel=0.03, uv_zone=UV_HAZARD_BAND)

    # 4. External Rooftop Atmospheric Air-Scrubber Condenser & Side O2 Tanks!
    # Rooftop scrubber box + twin fan intakes + copper cooling pipes (Z = 3.6..4.5m)
    b.add_box((2.8, 2.4, 0.88), pos=(1.1, 0.2, 4.02), mat=MAT_IRON, bevel=0.12)
    for fx in (0.4, 1.8):
        b.add_cyl(0.54, 0.48, 0.36, 16, pos=(fx, 0.2, 4.46), mat=MAT_COPPER, bevel=0.05)
        b.add_cyl(0.38, 0.38, 0.12, 14, pos=(fx, 0.2, 4.58), mat=MAT_GLOW_CYAN)
    b.add_flanged_pipe([(2.4, 0.2, 4.05), (3.85, 0.2, 4.05), (3.85, 0.2, 1.8), (3.55, 0.2, 1.8)],
                       0.16, 10, MAT_COPPER, MAT_IRON)

    # Twin Pressurized Oxygen Cylinders strapped to Left Flank (-X)
    for oy in (-0.85, 0.45):
        b.add_cyl(0.36, 0.36, 1.95, 16, pos=(-3.78, oy, 1.72), mat=MAT_CIVIC, bevel=0.14)
        b.add_sphere(0.36, 14, 10, pos=(-3.78, oy, 2.68), mat=MAT_COPPER)
        b.add_torus(0.38, 0.055, 16, 8, pos=(-3.78, oy, 1.32), mat=MAT_IRON)
        b.add_torus(0.38, 0.055, 16, 8, pos=(-3.78, oy, 2.15), mat=MAT_IRON)
    b.add_flanged_pipe([(-3.78, -0.85, 3.0), (-3.78, 0.45, 3.0), (-3.2, 0.45, 3.0)], 0.10, 8, MAT_GOLD, MAT_IRON)

    return b.build_object(mats, target_size_xyz=(7.5, 6.0, 4.5), fit_mode="xyz")


# =============================================================================
# PART 3C: GROUP 3 — INTERACTIVES [F], MACHINERY & PROPS (12 MODELS: F3-13 .. F3-24)
# =============================================================================

# -----------------------------------------------------------------------------
# F3-13: Interactive [F] — Console de Manômetro (mach_ferrum_manometer_console.fbx)
# Target: 2.8 x 2.9 x 2.4 m | 3 giant illuminated pressure gauges + brass valve wheel + copper pipes + holo plate
# -----------------------------------------------------------------------------
def build_f3_13_manometer_console(mats):
    b = FerrumMeshBuilder("mach_ferrum_manometer_console", uv_scale=0.65)

    # 1. Heavy Bolted Octagonal Steel Base Plate & Step Deck (Z = 0..0.32m)
    b.add_box((2.75, 2.35, 0.24), pos=(0, 0, 0.12), mat=MAT_IRON, bevel=0.08)
    b.add_box((2.40, 2.00, 0.14), pos=(0, 0.05, 0.28), mat=MAT_HAZARD, bevel=0.05)
    b.add_box((2.35, 0.22, 0.20), pos=(0, -1.16, 0.12), mat=MAT_COPPER, bevel=0.03, uv_zone=UV_HAZARD_BAND)

    # 2. Sloped Brutalist Main Control Console Pedestal + Angled Holographic Readout Plate
    b.add_box((1.92, 1.18, 1.15), pos=(0, -0.15, 0.88), mat=MAT_IRON, bevel=0.10, taper_top=0.90)
    # Angled front control desk lip with glowing cyan holographic readout screen + switch bank
    b.add_box((1.72, 0.65, 0.22), pos=(0, -0.68, 1.24), rot=(math.radians(32), 0, 0), mat=MAT_HAZARD, bevel=0.05)
    b.add_box((1.18, 0.42, 0.08), pos=(0, -0.74, 1.32), rot=(math.radians(32), 0, 0), mat=MAT_GLOW_CYAN, bevel=0.02)
    # Tactile copper lever & indicator buttons on desk
    for lx in (-0.68, 0.68):
        b.add_cyl(0.045, 0.035, 0.16, 10, pos=(lx, -0.78, 1.36), rot=(math.radians(22), 0, 0), mat=MAT_GOLD)
        b.add_sphere(0.048, 10, 8, pos=(lx, -0.82, 1.44), mat=MAT_GLOW_MOLTEN)

    # Heavy Front Cast-Bronze Spoked Steam Valve Wheel mounted on hydraulic manifold (-Y front!)
    b.add_cyl(0.18, 0.16, 0.36, 14, pos=(0, -0.82, 0.72), rot=(math.radians(90), 0, 0), mat=MAT_COPPER, bevel=0.03)
    b.add_valve_wheel((0, -1.04, 0.72), (0, -1, 0), 0.36, spokes=5, mat=MAT_GOLD, hub_mat=MAT_IRON)

    # 3. Towering Upper Instrument Rack Crowned by 3 Giant Illuminated Pressure Dial Gauges!
    b.add_box((2.15, 0.62, 1.12), pos=(0, 0.05, 1.92), mat=MAT_HAZARD, bevel=0.09)
    # Center giant cyan pressure gauge + left & right illuminated amber pressure gauges!
    b.add_pressure_gauge(( 0.00, -0.32, 2.22), (0, -1, 0), 0.46, MAT_COPPER, MAT_GLOW_CYAN,   MAT_GOLD)
    b.add_pressure_gauge((-0.78, -0.28, 1.98), (0, -1, 0), 0.32, MAT_COPPER, MAT_GLOW_MOLTEN, MAT_GOLD)
    b.add_pressure_gauge(( 0.78, -0.28, 1.98), (0, -1, 0), 0.32, MAT_COPPER, MAT_GLOW_MOLTEN, MAT_GOLD)
    # Top armored brow canopy & glowing status beacon
    b.add_box((2.32, 0.85, 0.18), pos=(0, -0.04, 2.68), mat=MAT_IRON, bevel=0.05)
    b.add_cyl(0.14, 0.10, 0.22, 12, pos=(0, -0.05, 2.82), mat=MAT_COPPER)
    b.add_sphere(0.12, 12, 8, pos=(0, -0.05, 2.94), mat=MAT_GLOW_CYAN)

    # 4. Rear High-Pressure Steam Accumulator Tank & Sweeping Flanged Copper Pipes!
    b.add_cyl(0.46, 0.46, 1.75, 18, pos=(0, 0.68, 1.24), mat=MAT_COPPER, bevel=0.14)
    b.add_sphere(0.46, 16, 10, pos=(0, 0.68, 2.10), mat=MAT_IRON)
    for tz in (0.75, 1.65):
        b.add_torus(0.48, 0.055, 20, 8, pos=(0, 0.68, tz), mat=MAT_IRON)
    # Sweeping curved flanged copper pipes connecting tank -> gauges -> base deck
    for side in (-1, 1):
        b.add_flanged_pipe([
            (side * 0.36, 0.68, 2.22),
            (side * 1.12, 0.68, 2.22),
            (side * 1.12, 0.12, 1.98),
            (side * 0.92, 0.05, 1.98),
        ], 0.095, 10, MAT_COPPER, MAT_IRON)
        b.add_flanged_pipe([
            (side * 1.05, 0.55, 1.42),
            (side * 1.18, 0.05, 1.42),
            (side * 1.18, -0.35, 0.28),
        ], 0.11, 10, MAT_IRON, MAT_COPPER)

    return b.build_object(mats, target_size_xyz=(2.8, 2.4, 2.9), fit_mode="height")


# -----------------------------------------------------------------------------
# F3-14: Interactive [F] — Posto Médico Pressurizado (station_ferrum_medical_pod.fbx)
# Target: 3.6 x 2.4 x 2.4 m | Clean white/slate armored kiosk + cyan bio-scanner arch + 6 nanite canisters
# -----------------------------------------------------------------------------
def build_f3_14_medical_pod(mats):
    b = FerrumMeshBuilder("station_ferrum_medical_pod", uv_scale=0.65)

    # 1. Heavy Gunmetal Industrial Skid Platform & Clean White Colony Floor Deck (Z = 0..0.28m)
    b.add_box((3.55, 2.35, 0.20), pos=(0, 0, 0.10), mat=MAT_IRON, bevel=0.07)
    b.add_box((3.25, 2.05, 0.12), pos=(0, 0.04, 0.24), mat=MAT_CIVIC, bevel=0.05)

    # 2. Central Clean White-and-Slate Armored Medical Recovery Housing & Bio-Console
    b.add_box((2.15, 1.15, 1.28), pos=(0, 0.34, 0.92), mat=MAT_CIVIC, bevel=0.14)
    # Recessed angled front bio-diagnostic console desk (-Y front)
    b.add_box((1.95, 0.78, 0.86), pos=(0, -0.34, 0.68), mat=MAT_CIVIC, bevel=0.10, taper_top=0.92)
    # Glowing cyan-emerald main diagnostic display table + raised triage touchpads
    b.add_box((1.55, 0.54, 0.08), pos=(0, -0.36, 1.12), rot=(math.radians(14), 0, 0), mat=MAT_GLOW_CYAN, bevel=0.02)
    b.add_box((1.68, 0.62, 0.10), pos=(0, -0.36, 1.08), rot=(math.radians(14), 0, 0), mat=MAT_IRON, bevel=0.03)
    # Prominent Medical Cross Emblem framed on front console skirt
    b.add_box((0.46, 0.06, 0.46), pos=(0, -0.74, 0.64), mat=MAT_IRON, bevel=0.02)
    b.add_box((0.32, 0.09, 0.10), pos=(0, -0.75, 0.64), mat=MAT_GLOW_ACID, bevel=0.01)
    b.add_box((0.10, 0.09, 0.32), pos=(0, -0.75, 0.64), mat=MAT_GLOW_ACID, bevel=0.01)

    # 3. Overarching Pressurized Bio-Scanner Canopy Arch + Floating Holographic Medical Display!
    for side in (-1, 1):
        b.add_beam_between((side * 1.08, 0.46, 1.48), (side * 1.12, -0.05, 2.26), 0.28, 0.36, mat=MAT_CIVIC, bevel=0.05)
        b.add_beam_between((side * 1.12, -0.05, 2.26), (side * 0.92, -0.42, 2.34), 0.26, 0.32, mat=MAT_IRON, bevel=0.05)
    # Overhead scanner emitter bar spanning between the two canopy arms
    b.add_box((2.32, 0.56, 0.22), pos=(0, -0.32, 2.32), mat=MAT_CIVIC, bevel=0.06)
    b.add_box((1.88, 0.22, 0.08), pos=(0, -0.38, 2.20), mat=MAT_GLOW_CYAN, bevel=0.02)
    # Floating Holographic Bio-Scanner Ring & Medical Cross hovering above console desk!
    b.add_torus(0.42, 0.028, 24, 8, pos=(0, -0.34, 1.66), rot=(math.radians(78), 0, 0), mat=MAT_GLOW_CYAN)
    b.add_torus(0.28, 0.020, 20, 8, pos=(0, -0.34, 1.66), rot=(math.radians(78), math.radians(24), 0), mat=MAT_GLOW_ACID)
    b.add_box((0.28, 0.028, 0.08), pos=(0, -0.34, 1.66), mat=MAT_GLOW_CYAN)
    b.add_box((0.08, 0.028, 0.28), pos=(0, -0.34, 1.66), mat=MAT_GLOW_CYAN)

    # 4. Flanking Side Dispenser Bays with 6 Glowing Emerald-Cyan Nanite Serum Canisters!
    for side in (-1, 1):
        bx = side * 1.40
        b.add_box((0.68, 1.24, 1.56), pos=(bx, 0.08, 1.04), mat=MAT_IRON, bevel=0.08)
        b.add_box((0.72, 1.28, 0.22), pos=(bx, 0.08, 1.88), mat=MAT_CIVIC, bevel=0.05)
        # 3 vertical glowing serum canisters visible on front/side of each rack!
        for idx, cy in enumerate((-0.34, 0.08, 0.50)):
            cx = bx + side * 0.14
            b.add_cyl(0.115, 0.115, 0.88, 16, pos=(cx, cy, 1.06),
                      mat=MAT_GLOW_ACID if idx % 2 == 0 else MAT_GLOW_CYAN)
            b.add_cyl(0.135, 0.135, 0.10, 16, pos=(cx, cy, 1.52), mat=MAT_GOLD, bevel=0.015)
            b.add_cyl(0.135, 0.135, 0.10, 16, pos=(cx, cy, 0.60), mat=MAT_GOLD, bevel=0.015)
            # Protective cage rail
            b.add_tube_between((cx + side * 0.13, cy, 0.58), (cx + side * 0.13, cy, 1.54), 0.020, 0.020, 8, MAT_IRON)
        # Cryo delivery pipe curving from serum bay into central medical core
        b.add_flanged_pipe([(bx, 0.55, 1.68), (bx, 0.85, 1.68), (side * 0.72, 0.85, 1.55)],
                           0.075, 10, MAT_COPPER, MAT_IRON)
        # Side beacon status dome
        b.add_sphere(0.11, 12, 8, pos=(bx, -0.35, 2.02), mat=MAT_GLOW_ACID)

    return b.build_object(mats, target_size_xyz=(3.6, 2.4, 2.4), fit_mode="xyz")


# -----------------------------------------------------------------------------
# F3-15: Interactive [F] — Farol de Extração Orbital (beacon_ferrum_orbital_extraction.fbx)
# Target: 3.4 x 4.6 x 3.4 m | Octagonal titanium+gold plinth + antenna pylon + 3 hovering cyan-gold orbital rings
# -----------------------------------------------------------------------------
def build_f3_15_orbital_beacon(mats):
    b = FerrumMeshBuilder("beacon_ferrum_orbital_extraction", uv_scale=0.55)

    # 1. Stepped Octagonal Dark-Titanium Base Platform inlaid with Anunnaki Gold Filigree (Z = 0..0.82m)
    b.add_cyl(1.68, 1.54, 0.32, 8, pos=(0, 0, 0.16), rot=(0, 0, math.pi / 8), mat=MAT_IRON, bevel=0.07)
    b.add_cyl(1.38, 1.24, 0.28, 8, pos=(0, 0, 0.46), rot=(0, 0, math.pi / 8), mat=MAT_HAZARD, bevel=0.06)
    b.add_torus(1.34, 0.065, 24, 10, pos=(0, 0, 0.60), mat=MAT_GOLD)
    b.add_torus(1.06, 0.048, 24, 8, pos=(0, 0, 0.62), mat=MAT_GLOW_CYAN)

    # 4 Heavy Angled Stabilizer Anchor Buttress Legs anchored around octagonal plinth!
    for i in range(4):
        a = i * math.pi * 0.5 + math.pi / 4
        ca, sa = math.cos(a), math.sin(a)
        b.add_beam_between((ca * 1.62, sa * 1.62, 0.14), (ca * 0.62, sa * 0.62, 1.38), 0.36, 0.42, mat=MAT_IRON, bevel=0.05)
        b.add_beam_between((ca * 1.48, sa * 1.48, 0.38), (ca * 0.66, sa * 0.66, 1.32), 0.14, 0.48, mat=MAT_GOLD, bevel=0.02)
        b.add_box((0.46, 0.46, 0.24), pos=(ca * 1.56, sa * 1.56, 0.12), rot=(0, 0, a), mat=MAT_COPPER, bevel=0.04)

    # 2. Vertical Telescoping Transponder Pylon Column & 4 Flaring Parabolic Dish Petals (Z = 0.6..3.3m)
    b.add_cyl(0.68, 0.50, 1.25, 12, pos=(0, 0, 1.22), mat=MAT_HAZARD, bevel=0.06)
    b.add_cyl(0.46, 0.34, 1.15, 12, pos=(0, 0, 2.38), mat=MAT_IRON, bevel=0.05)
    # 4 Vertical glowing cyan energy waveguides climbing the central pylon
    for i in range(4):
        a = i * math.pi * 0.5
        ca, sa = math.cos(a), math.sin(a)
        b.add_beam_between((ca * 0.52, sa * 0.52, 0.72), (ca * 0.36, sa * 0.36, 2.92), 0.10, 0.12, mat=MAT_GLOW_CYAN)
        # Flaring curved emitter dish petals at mid-height (Z = 1.9..3.1m)
        b.add_beam_between((ca * 0.46, sa * 0.46, 1.95), (ca * 1.15, sa * 1.15, 2.75), 0.42, 0.16, mat=MAT_IRON, bevel=0.04)
        b.add_beam_between((ca * 1.15, sa * 1.15, 2.75), (ca * 0.88, sa * 0.88, 3.45), 0.32, 0.14, mat=MAT_GOLD, bevel=0.03)
        b.add_sphere(0.10, 10, 8, pos=(ca * 0.88, sa * 0.88, 3.48), mat=MAT_GLOW_CYAN)

    # 3. Apex Transponder Crown: 3 Nested Tilted Anunnaki Gold & Cyan Orbital Energy Rings + Quantum Core!
    core_z = 3.65
    # Central luminous faceted cyan quantum energy core crystal
    b.add_faceted_crystal((0, 0, core_z), 0.36, 1.15, sides=6, mat=MAT_GLOW_CYAN)
    # 3 Concentric tilted orbital astrolabe energy rings!
    b.add_torus(0.92, 0.065, 32, 10, pos=(0, 0, core_z), rot=(math.radians(24), math.radians(-16), 0), mat=MAT_GOLD)
    b.add_torus(0.72, 0.055, 28, 10, pos=(0, 0, core_z), rot=(math.radians(-30), math.radians(22), 0), mat=MAT_GLOW_CYAN)
    b.add_torus(1.12, 0.052, 32, 10, pos=(0, 0, core_z), rot=(math.radians(8), math.radians(12), 0), mat=MAT_COPPER)
    # Slender apex telemetry spire needle reaching 4.6m!
    b.add_cyl(0.14, 0.04, 0.65, 12, pos=(0, 0, 4.28), mat=MAT_GOLD)
    b.add_sphere(0.11, 12, 8, pos=(0, 0, 4.58), mat=MAT_GLOW_CYAN)

    return b.build_object(mats, target_size_xyz=(3.4, 3.4, 4.6), fit_mode="height")


# -----------------------------------------------------------------------------
# F3-16: Interactive [F] — Monólito de Checkpoint Industrial (checkpoint_ferrum_monolith.fbx)
# Target: 2.6 x 3.0 x 2.6 m | Split obsidian-iron obelisk + bronze hydraulic clamps + glowing crystal core
# -----------------------------------------------------------------------------
def build_f3_16_checkpoint_monolith(mats):
    b = FerrumMeshBuilder("checkpoint_ferrum_monolith", uv_scale=0.65)

    # 1. Stepped Hexagonal Metallic Pedestal with Glowing Cyan Rune Channel Ring (Z = 0..0.52m)
    b.add_cyl(1.28, 1.16, 0.24, 6, pos=(0, 0, 0.12), mat=MAT_IRON, bevel=0.06)
    b.add_cyl(1.02, 0.90, 0.24, 6, pos=(0, 0, 0.36), mat=MAT_HAZARD, bevel=0.05)
    b.add_torus(0.96, 0.045, 24, 8, pos=(0, 0, 0.48), mat=MAT_GLOW_CYAN)
    b.add_torus(1.16, 0.042, 24, 8, pos=(0, 0, 0.24), mat=MAT_GOLD)

    # 2. Split Dark Obsidian-Iron Tapered Obelisk Twin Pillars enclosing Energy Core (Z = 0.45..2.88m)
    for side in (-1, 1):
        # Curved tapered armored monolith half-shell
        b.add_box((0.46, 0.72, 2.35), pos=(side * 0.42, 0, 1.62), rot=(0, side * math.radians(-5.5), 0),
                  mat=MAT_IRON, bevel=0.08, taper_top=0.68)
        # Obsidian-slag inner volcanic core backing
        b.add_box((0.22, 0.54, 2.15), pos=(side * 0.28, 0, 1.58), rot=(0, side * math.radians(-5.5), 0),
                  mat=MAT_SLAG, bevel=0.04, taper_top=0.72)

    # 3. Vertical Glowing Golden-Cyan Energy Crystal Channel running down the center!
    b.add_faceted_crystal((0, 0, 1.68), 0.26, 2.05, sides=6, mat=MAT_GLOW_CYAN)
    b.add_faceted_crystal((0, 0, 2.68), 0.18, 0.64, sides=6, mat=MAT_GLOW_MOLTEN)

    # 4. Four Curved Brushed-Bronze Hydraulic Industrial Clamps & Anchor Pistons bracing the Obelisk!
    for i in range(4):
        a = i * math.pi * 0.5 + math.pi / 4
        ca, sa = math.cos(a), math.sin(a)
        # Base clamp pylon + curved claw arm gripping obelisk flank
        b.add_beam_between((ca * 1.05, sa * 1.05, 0.36), (ca * 0.62, sa * 0.62, 1.25), 0.24, 0.28, mat=MAT_COPPER, bevel=0.04)
        b.add_beam_between((ca * 0.62, sa * 0.62, 1.25), (ca * 0.46, sa * 0.46, 2.08), 0.18, 0.22, mat=MAT_GOLD, bevel=0.03)
        # Hydraulic actuator piston reinforcing the clamp!
        b.add_hydraulic_piston((ca * 1.15, sa * 1.15, 0.22), (ca * 0.66, sa * 0.66, 1.12), 0.068,
                               MAT_COPPER, MAT_GOLD, MAT_IRON)
        # Riveted clamp knuckle
        b.add_sphere(0.11, 10, 8, pos=(ca * 0.62, sa * 0.62, 1.25), mat=MAT_IRON)

    # Floating Anunnaki Gold Orbital Ring Collar circling the peak!
    b.add_torus(0.66, 0.055, 28, 10, pos=(0, 0, 2.48), rot=(math.radians(12), math.radians(-10), 0), mat=MAT_GOLD)
    b.add_torus(0.50, 0.032, 24, 8, pos=(0, 0, 2.62), rot=(math.radians(-14), math.radians(12), 0), mat=MAT_GLOW_CYAN)

    return b.build_object(mats, target_size_xyz=(2.6, 2.6, 3.0), fit_mode="height")


# -----------------------------------------------------------------------------
# F3-17: Machinery — Guindaste Pórtico Pesado (mach_ferrum_gantry_crane.fbx)
# Target: 14.0 x 16.0 x 10.0 m | True 3D steel lattice truss A-frame legs + trolley + hooked slag chain + lights
# -----------------------------------------------------------------------------
def build_f3_17_gantry_crane(mats):
    b = FerrumMeshBuilder("mach_ferrum_gantry_crane", uv_scale=0.30)

    # 1. Twin Heavy Steel Rail Bogie Carriages with Flanged Wheels (Left/Right at X = ±6.1m, Z = 0..1.35m)
    for sx in (-1, 1):
        bx = sx * 6.1
        # Long longitudinal rail bogie beam
        b.add_box((1.55, 9.6, 0.92), pos=(bx, 0, 0.88), mat=MAT_IRON, bevel=0.10)
        b.add_box((1.62, 9.2, 0.38), pos=(bx, 0, 0.95), mat=MAT_COPPER, bevel=0.04, uv_zone=UV_HAZARD_BAND)
        # 4 Heavy Flanged Steel Rail Wheels per carriage (grounded at Z = 0.0!)
        for wy in (-4.0, -1.6, 1.6, 4.0):
            b.add_cyl(0.46, 0.46, 0.56, 16, pos=(bx, wy, 0.46), rot=(0, math.radians(90), 0), mat=MAT_IRON, bevel=0.04)
            b.add_cyl(0.24, 0.24, 0.72, 12, pos=(bx, wy, 0.46), rot=(0, math.radians(90), 0), mat=MAT_GOLD)

        # 2. Splayed A-Frame REAL 3D Steel Lattice Truss Portal Legs (Z = 1.2..13.8m)!
        b.add_truss_beam((bx, -3.9, 1.25), (bx * 0.88, -1.05, 13.6), 1.25, 1.25, bays=7,
                         chord_r=0.14, mat=MAT_COPPER, diag_mat=MAT_IRON)
        b.add_truss_beam((bx,  3.9, 1.25), (bx * 0.88,  1.05, 13.6), 1.25, 1.25, bays=7,
                         chord_r=0.14, mat=MAT_COPPER, diag_mat=MAT_IRON)
        # Mid-height horizontal tie truss between front & back leg
        b.add_truss_beam((bx * 0.94, -2.5, 7.2), (bx * 0.94, 2.5, 7.2), 0.85, 0.85, bays=4,
                         chord_r=0.10, mat=MAT_IRON, diag_mat=MAT_COPPER)

    # 3. Massive Overhead Twin Box-Truss Bridge Girder Spanning 14m (Z = 13.4..15.8m)
    b.add_truss_beam((-7.0, -1.05, 14.5), (7.0, -1.05, 14.5), 1.45, 1.75, bays=8,
                     chord_r=0.15, mat=MAT_COPPER, diag_mat=MAT_IRON)
    b.add_truss_beam((-7.0,  1.05, 14.5), (7.0,  1.05, 14.5), 1.45, 1.75, bays=8,
                     chord_r=0.15, mat=MAT_COPPER, diag_mat=MAT_IRON)
    # Top bridge cross ties & maintenance catwalk deck
    for tx in (-6.2, -3.6, -1.2, 1.2, 3.6, 6.2):
        b.add_beam_between((tx, -1.65, 15.4), (tx, 1.65, 15.4), 0.35, 0.32, mat=MAT_IRON)
    b.add_box((13.6, 1.25, 0.24), pos=(0, 1.85, 13.7), mat=MAT_IRON, bevel=0.04)

    # 4. Suspended Operator Control Cabin on Right Girder + Glowing Work Floodlights!
    b.add_box((2.2, 2.4, 2.2), pos=(3.9, -1.85, 12.1), mat=MAT_HAZARD, bevel=0.14)
    b.add_box((1.75, 0.24, 1.15), pos=(3.9, -2.98, 12.15), mat=MAT_GLOW_CYAN, bevel=0.04)
    # 4 Industrial glowing amber work floodlights mounted under bridge girder!
    for lx in (-4.4, -1.8, 1.8, 4.4):
        b.add_box((0.55, 0.45, 0.36), pos=(lx, -1.55, 13.3), rot=(math.radians(-22), 0, 0), mat=MAT_IRON, bevel=0.04)
        b.add_box((0.44, 0.14, 0.26), pos=(lx, -1.78, 13.24), rot=(math.radians(-22), 0, 0), mat=MAT_GLOW_MOLTEN)

    # 5. Overhead Rolling Motorized Hoist Trolley + Cable Drums + Hanging Pulley Block & Forged Slag Hook!
    trol_x = -0.8
    b.add_box((2.6, 2.8, 1.25), pos=(trol_x, 0, 15.35), mat=MAT_HAZARD, bevel=0.12)
    b.add_cyl(0.56, 0.56, 1.85, 16, pos=(trol_x, 0, 15.1), rot=(math.radians(90), 0, 0), mat=MAT_COPPER)
    # Twin heavy steel hoist cables dropping from trolley down to Z = 6.2m
    for cy in (-0.42, 0.42):
        b.add_tube_between((trol_x, cy, 14.8), (trol_x, cy, 6.2), 0.085, 0.085, 10, MAT_IRON)
    # Heavy beveled pulley sheave block with hazard stripes
    b.add_box((1.15, 1.38, 1.45), pos=(trol_x, 0, 5.85), mat=MAT_IRON, bevel=0.12)
    b.add_box((1.22, 1.15, 0.48), pos=(trol_x, 0, 5.85), mat=MAT_COPPER, bevel=0.04, uv_zone=UV_HAZARD_BAND)
    # Massive sculpted forged-iron J-hook beneath pulley block!
    b.add_cyl(0.22, 0.18, 0.72, 12, pos=(trol_x, 0, 4.82), mat=MAT_GOLD)
    b.add_torus(0.68, 0.22, 20, 10, pos=(trol_x, 0, 3.92), rot=(math.radians(90), 0, 0),
                arc_rad=math.radians(245), mat=MAT_IRON)

    return b.build_object(mats, target_size_xyz=(14.0, 10.0, 16.0), fit_mode="height")


# -----------------------------------------------------------------------------
# F3-18: Machinery — Cadinho de Metal Fundido (mach_ferrum_slag_crucible.fbx)
# Target: 9.5 x 8.5 x 9.5 m | Giant riveted cast-iron molten vat + brimming lava + pouring lip + hydraulic tilt arms
# -----------------------------------------------------------------------------
def build_f3_18_slag_crucible(mats):
    b = FerrumMeshBuilder("mach_ferrum_slag_crucible", uv_scale=0.28)

    # 1. Heavy Bolted Octagonal Foundation Cradle & Slag Catch Trough (Z = 0..1.4m)
    b.add_cyl(4.65, 4.40, 0.92, 8, pos=(0, 0, 0.46), rot=(0, 0, math.pi / 8), mat=MAT_SLAG, bevel=0.16)
    b.add_cyl(4.10, 3.85, 0.56, 8, pos=(0, 0, 1.15), rot=(0, 0, math.pi / 8), mat=MAT_IRON, bevel=0.12)
    # Forward molten slag catch channel tray (-Y front)
    b.add_box((3.2, 2.4, 0.78), pos=(0, -3.55, 0.42), mat=MAT_IRON, bevel=0.10)
    b.add_box((2.4, 1.8, 0.34), pos=(0, -3.65, 0.68), mat=MAT_GLOW_MOLTEN, bevel=0.06)

    # 2. Colossal Thick-Walled Riveted Cast-Iron Crucible Cauldron Vat (Z = 1.4..7.2m)
    b.add_lathe([
        (2.45, 1.35),
        (3.25, 2.25),
        (3.55, 3.85),
        (3.65, 5.45),
        (3.92, 6.45),
        (3.78, 7.05),
        (3.15, 7.05),
        (3.05, 6.25),
    ], segs=24, pos=(0, 0, 0), mat=MAT_IRON, cap_bottom=True, cap_top=False)

    # Heavy Reinforcing Cast-Copper Belly Bands + 8 Vertical Structural Ribs + Rivets!
    for bz, br in [(2.65, 3.45), (4.45, 3.68), (6.15, 3.92)]:
        b.add_torus(br, 0.24, 28, 10, pos=(0, 0, bz), mat=MAT_COPPER)
    for i in range(8):
        a = (i / 8) * 2.0 * math.pi
        ca, sa = math.cos(a), math.sin(a)
        b.add_beam_between((ca * 3.18, sa * 3.18, 2.0), (ca * 3.75, sa * 3.75, 6.8), 0.46, 0.52, mat=MAT_HAZARD, bevel=0.07)

    # 3. Brimming Incandescent Molten Iron Pool & Prominent Forward Pouring Lip Spout (-Y!)
    # Sculpted glowing molten metal pool inside crucible rim
    b.add_cyl(3.22, 3.22, 0.65, 24, pos=(0, 0, 6.42), mat=MAT_GLOW_MOLTEN, bevel=0.14)
    # Floating dark volcanic slag crust islands bobbing in molten iron!
    for ix, iy, ir in [(-0.85, 0.45, 0.68), (1.05, -0.35, 0.58), (0.15, 1.15, 0.62)]:
        b.add_cyl(ir, ir * 0.78, 0.26, 8, pos=(ix, iy, 6.76), mat=MAT_SLAG, bevel=0.05)

    # Heavy Armored Pouring Lip Spout jutting forward at -Y with pouring molten stream!
    b.add_beam_between((0, -3.15, 6.35), (0, -4.65, 5.75), 2.15, 0.85, mat=MAT_IRON, bevel=0.12)
    for sx in (-1, 1):
        b.add_beam_between((sx * 0.92, -3.15, 6.85), (sx * 0.86, -4.65, 6.25), 0.36, 0.78, mat=MAT_COPPER, bevel=0.05)
    # Glowing molten iron pouring over lip and cascading straight down into catch basin!
    b.add_beam_between((0, -3.05, 6.68), (0, -4.58, 6.08), 1.32, 0.42, mat=MAT_GLOW_MOLTEN, bevel=0.08)
    b.add_tube_between((0, -4.55, 6.05), (0, -4.15, 0.72), 0.52, 0.72, 14, mat=MAT_GLOW_MOLTEN)

    # 4. Twin Heavy Hydraulic Tilt-Arm Cradles & Dual Blast Chimney Exhaust Vents (Left/Right)
    for side in (-1, 1):
        # Heavy A-frame trunnion stanchion pier
        b.add_box((1.35, 2.45, 4.95), pos=(side * 4.25, 0.25, 2.75), mat=MAT_HAZARD, bevel=0.14, taper_top=0.82)
        # Giant trunnion axle bearing connecting stanchion to cauldron belly
        b.add_cyl(0.68, 0.68, 1.25, 16, pos=(side * 3.85, 0.0, 4.65), rot=(0, math.radians(90), 0), mat=MAT_GOLD, bevel=0.08)
        # Dual giant hydraulic tilt pistons driving the cauldron!
        b.add_hydraulic_piston((side * 4.25, 1.35, 1.45), (side * 3.65, 1.55, 5.85), 0.28,
                               MAT_COPPER, MAT_GOLD, MAT_IRON)
        # Tall rear-side blast exhaust chimney venting glowing furnace glow up to 8.5m!
        b.add_cyl(0.68, 0.54, 4.85, 14, pos=(side * 3.15, 3.15, 5.85), mat=MAT_IRON, bevel=0.08)
        b.add_torus(0.62, 0.12, 16, 8, pos=(side * 3.15, 3.15, 7.65), mat=MAT_COPPER)
        b.add_sphere(0.42, 12, 8, pos=(side * 3.15, 3.15, 8.28), mat=MAT_GLOW_MOLTEN)

    return b.build_object(mats, target_size_xyz=(9.5, 9.5, 8.5), fit_mode="height")


# -----------------------------------------------------------------------------
# F3-19: Machinery — Braço Robótico de Solda Industrial (mach_ferrum_welding_arm.fbx)
# Target: 5.0 x 6.5 x 5.0 m | Bolted turret base + articulated hydraulic booms + cyan plasma welding torch
# -----------------------------------------------------------------------------
def build_f3_19_welding_arm(mats):
    b = FerrumMeshBuilder("mach_ferrum_welding_arm", uv_scale=0.52)

    # 1. Massive Bolted Octagonal Turret Pedestal & 360° Slewing Bearing (Z = 0..1.75m)
    b.add_cyl(2.25, 2.05, 0.48, 8, pos=(0, 0.45, 0.24), mat=MAT_IRON, bevel=0.09)
    b.add_cyl(1.75, 1.58, 0.62, 16, pos=(0, 0.45, 0.78), mat=MAT_HAZARD, bevel=0.08)
    b.add_torus(1.62, 0.14, 24, 10, pos=(0, 0.45, 1.12), mat=MAT_COPPER)
    # Rotating armored turret housing + counterweight block on rear (+Y)
    b.add_box((2.15, 2.25, 0.92), pos=(0, 0.55, 1.62), mat=MAT_IRON, bevel=0.12)
    b.add_box((1.95, 0.85, 0.78), pos=(0, 1.65, 1.72), mat=MAT_COPPER, bevel=0.08, uv_zone=UV_HAZARD_BAND)
    # Shoulder clevis ears & heavy pivot axle drum
    b.add_cyl(0.56, 0.56, 1.72, 16, pos=(0, 0.35, 2.22), rot=(0, math.radians(90), 0), mat=MAT_COPPER, bevel=0.06)

    # 2. Heavy Articulated Lower Shoulder Boom rising to Elbow (Z = 2.2 -> 5.6m)
    p_sh = Vector((0, 0.35, 2.22))
    p_el = Vector((0, 0.95, 5.55))
    # Twin parallel armored steel shoulder girders in safety copper/ochre + iron core
    for sx in (-0.42, 0.42):
        b.add_beam_between(p_sh + Vector((sx, 0, 0)), p_el + Vector((sx, 0, 0)), 0.38, 0.68, mat=MAT_COPPER, bevel=0.06)
    b.add_beam_between(p_sh, p_el, 0.48, 0.46, mat=MAT_IRON, bevel=0.05)
    # Dual colossal hydraulic lift pistons driving the main shoulder boom!
    for sx in (-0.76, 0.76):
        b.add_hydraulic_piston((sx, -0.35, 1.65), (sx, 0.55, 4.25), 0.18, MAT_COPPER, MAT_GOLD, MAT_IRON)

    # 3. Exposed Industrial Gear Elbow Housing (Z = 5.55m)
    b.add_cyl(0.68, 0.68, 1.48, 18, pos=p_el, rot=(0, math.radians(90), 0), mat=MAT_IRON, bevel=0.07)
    b.add_torus(0.66, 0.12, 20, 8, pos=p_el + Vector((0.72, 0, 0)), rot=(0, math.radians(90), 0), mat=MAT_GOLD)
    b.add_torus(0.66, 0.12, 20, 8, pos=p_el + Vector((-0.72, 0, 0)), rot=(0, math.radians(90), 0), mat=MAT_GOLD)
    # Top warning beacon on elbow apex (reaching 6.45m!)
    b.add_cyl(0.18, 0.14, 0.24, 12, pos=p_el + Vector((0, 0, 0.72)), mat=MAT_COPPER)
    b.add_sphere(0.16, 12, 8, pos=p_el + Vector((0, 0, 0.92)), mat=MAT_GLOW_MOLTEN)

    # 4. Angled Forearm Boom reaching Forward & Down toward Welding Target (-Y front!)
    p_wr = Vector((0, -1.92, 4.35))
    b.add_beam_between(p_el, p_wr, 0.72, 0.66, mat=MAT_HAZARD, bevel=0.08)
    b.add_beam_between(p_el + Vector((0, 0, 0.34)), p_wr + Vector((0, 0, 0.30)), 0.44, 0.26, mat=MAT_COPPER, bevel=0.04)
    # Upper forearm hydraulic actuator piston
    b.add_hydraulic_piston(p_el + Vector((0, 0.58, 0.58)), p_el.lerp(p_wr, 0.55) + Vector((0, 0, 0.56)),
                           0.15, MAT_COPPER, MAT_GOLD, MAT_IRON)
    # Flexible heavy braided plasma power cables looping from turret -> elbow -> wrist!
    for sx in (-0.56, 0.56):
        b.add_catenary_cable((sx, 1.35, 1.95), (sx, 1.25, 5.25), 0.35, 0.085, 10, 8, MAT_IRON)
        b.add_catenary_cable((sx, 0.85, 5.25), (sx * 0.65, -1.65, 4.35), 0.58, 0.075, 10, 8, MAT_COPPER)

    # 5. Multi-Axis Wrist Gimbal + Triple-Prong Glowing Cyan Plasma Arc Welding Torch Head!
    b.add_sphere(0.46, 16, 12, pos=p_wr, mat=MAT_COPPER)
    t_dir = Vector((0, -0.74, -0.67)).normalized()
    p_nozzle = p_wr + t_dir * 1.15
    # Armored plasma torch barrel & copper cooling coils
    b.add_tube_between(p_wr, p_nozzle, 0.34, 0.22, 16, mat=MAT_IRON)
    for frac in (0.35, 0.55, 0.75):
        pc = p_wr.lerp(p_nozzle, frac)
        b.add_tube_between(pc - t_dir * 0.06, pc + t_dir * 0.06, 0.36, 0.36, 16, mat=MAT_GOLD)
    # Triple-prong industrial plasma focus electrodes framing the glowing cyan arc core!
    for pi in range(3):
        a = (pi / 3) * 2.0 * math.pi + math.pi / 6
        off = Vector((math.cos(a) * 0.28, 0, math.sin(a) * 0.28))
        b.add_beam_between(p_wr.lerp(p_nozzle, 0.72) + off, p_nozzle + t_dir * 0.42 + off * 0.55,
                           0.10, 0.12, mat=MAT_HAZARD, bevel=0.02)
    # Intense glowing cyan plasma arc emitter core!
    b.add_faceted_crystal(p_nozzle + t_dir * 0.26, 0.18, 0.52, sides=6,
                          pos_rot=(math.radians(48), 0, 0), mat=MAT_GLOW_CYAN)

    return b.build_object(mats, target_size_xyz=(5.0, 5.0, 6.5), fit_mode="height")


# -----------------------------------------------------------------------------
# F3-20: Interactive [F] — Baú Blindado de Suprimentos (chest_ferrum_supply.fbx)
# Target: 2.0 x 1.5 x 1.6 m | Gunmetal supply chest + bronze corner guards + glowing amber lock bar + latches
# -----------------------------------------------------------------------------
def build_f3_20_supply_chest(mats):
    b = FerrumMeshBuilder("chest_ferrum_supply", uv_scale=0.85)

    # 1. Heavy Armored Skid Feet & Lower Ribbed Gunmetal Case (Z = 0..0.92m)
    for sx in (-0.82, 0.82):
        for sy in (-0.60, 0.60):
            b.add_box((0.32, 0.32, 0.16), pos=(sx, sy, 0.08), mat=MAT_IRON, bevel=0.04)
    # Main armored chest body
    b.add_box((1.88, 1.44, 0.80), pos=(0, 0, 0.54), mat=MAT_IRON, bevel=0.07)
    # Recessed tactical armor side panels
    b.add_box((1.54, 1.50, 0.54), pos=(0, 0, 0.54), mat=MAT_HAZARD, bevel=0.04)

    # 8 Heavy Hammered Bronze L-Bracket Corner Bumper Guards!
    for sx in (-1, 1):
        for sy in (-1, 1):
            b.add_box((0.28, 0.28, 0.84), pos=(sx * 0.88, sy * 0.66, 0.54), mat=MAT_COPPER, bevel=0.04)
            b.add_sphere(0.036, 8, 6, pos=(sx * 0.98, sy * 0.74, 0.30), mat=MAT_GOLD)
            b.add_sphere(0.036, 8, 6, pos=(sx * 0.98, sy * 0.74, 0.78), mat=MAT_GOLD)

    # 2. Chamfered Domed Armored Hinged Lid with Raised Ribs & Rivets (Z = 0.92..1.48m)
    b.add_box((1.94, 1.50, 0.22), pos=(0, 0, 1.03), mat=MAT_IRON, bevel=0.05)
    b.add_box((1.82, 1.38, 0.36), pos=(0, 0, 1.28), mat=MAT_HAZARD, bevel=0.10, taper_top=0.82)
    # 3 Heavy Bronze Arch Straps spanning across lid front-to-back!
    for rx in (-0.66, 0.0, 0.66):
        b.add_box((0.18, 1.48, 0.44), pos=(rx, 0, 1.24), mat=MAT_COPPER, bevel=0.03, taper_top=0.84)
        b.add_rivet_row((rx, -0.68, 1.12), (rx, 0.68, 1.12), 5, 0.028, MAT_GOLD)
    # Heavy rear barrel hinges (+Y)
    for hx in (-0.66, 0.66):
        b.add_cyl(0.095, 0.095, 0.34, 12, pos=(hx, 0.76, 0.96), rot=(0, math.radians(90), 0), mat=MAT_COPPER)

    # 3. Recessed Side Steel Carry Bar Handles (Left & Right)
    for side in (-1, 1):
        b.add_box((0.12, 0.58, 0.14), pos=(side * 0.96, 0, 0.58), mat=MAT_IRON, bevel=0.02)
        b.add_tube_between((side * 1.02, -0.24, 0.56), (side * 1.02, 0.24, 0.56), 0.042, 0.042, 10, MAT_GOLD)

    # 4. HERO FRONT: Glowing Amber Lock Bar + Twin Riveted Steel Clasp Latches (-Y Front!)
    # Recessed illuminated amber lock bar centered on front seam
    b.add_box((0.68, 0.14, 0.24), pos=(0, -0.76, 0.94), mat=MAT_IRON, bevel=0.03)
    b.add_box((0.52, 0.12, 0.11), pos=(0, -0.82, 0.94), mat=MAT_GLOW_MOLTEN, bevel=0.02)
    # Twin front vertical heavy bronze latch clasps flanking lock bar
    for lx in (-0.58, 0.58):
        b.add_box((0.18, 0.14, 0.42), pos=(lx, -0.78, 0.92), mat=MAT_GOLD, bevel=0.025)
        b.add_cyl(0.045, 0.045, 0.12, 10, pos=(lx, -0.84, 0.78), rot=(math.radians(90), 0, 0), mat=MAT_IRON)

    return b.build_object(mats, target_size_xyz=(2.0, 1.6, 1.5), fit_mode="xyz")


# -----------------------------------------------------------------------------
# F3-21: Interactive [F] — Super Baú Cofre da Refinaria (super_chest_ferrum_vault.fbx)
# Target: 2.4 x 1.9 x 2.0 m | Obsidian + brushed Anunnaki gold vault + molten-gold/cyan crystal clasp + hydraulic struts
# -----------------------------------------------------------------------------
def build_f3_21_super_vault_chest(mats):
    b = FerrumMeshBuilder("super_chest_ferrum_vault", uv_scale=0.75)

    # 1. Stepped Armored Vault Plinth & Outward-Angled Corner Talon Feet (Z = 0..0.28m)
    b.add_box((2.28, 1.88, 0.20), pos=(0, 0, 0.10), mat=MAT_IRON, bevel=0.07)
    for sx in (-1, 1):
        for sy in (-1, 1):
            b.add_beam_between((sx * 1.18, sy * 0.96, 0.06), (sx * 0.96, sy * 0.76, 0.62),
                               0.26, 0.26, mat=MAT_GOLD, bevel=0.04)

    # 2. Layered Obsidian-Titanium & Brushed Gold Filigree Vault Coffer Body (Z = 0.22..1.20m)
    b.add_box((2.10, 1.68, 0.92), pos=(0, 0, 0.68), mat=MAT_HAZARD, bevel=0.09)
    # Ornate brushed Anunnaki gold lower & upper molding frames
    b.add_box((2.20, 1.76, 0.14), pos=(0, 0, 0.26), mat=MAT_GOLD, bevel=0.03)
    b.add_box((2.24, 1.80, 0.16), pos=(0, 0, 1.12), mat=MAT_GOLD, bevel=0.04)
    # Glowing cyan energy channels inlaid along the front & side seams!
    b.add_box((1.88, 1.74, 0.06), pos=(0, 0, 0.68), mat=MAT_GLOW_CYAN)
    b.add_box((2.16, 1.44, 0.06), pos=(0, 0, 0.68), mat=MAT_GLOW_CYAN)

    # 3. Ornate Domed Vault Lid with Sculpted Anunnaki Gold Winged Crown Crest (Z = 1.16..1.90m)
    b.add_box((2.14, 1.72, 0.34), pos=(0, 0, 1.36), mat=MAT_IRON, bevel=0.10, taper_top=0.88)
    b.add_box((1.82, 1.40, 0.34), pos=(0, 0, 1.64), mat=MAT_HAZARD, bevel=0.10, taper_top=0.76)
    # Brushed Gold Sculpted Ribs & Geometric Apex Crown Crest!
    for rx in (-0.82, -0.34, 0.34, 0.82):
        b.add_box((0.16, 1.74, 0.56), pos=(rx, 0, 1.48), mat=MAT_GOLD, bevel=0.03, taper_top=0.80)
    b.add_box((1.35, 0.42, 0.22), pos=(0, 0, 1.82), mat=MAT_GOLD, bevel=0.05, taper_top=0.72)
    b.add_box((0.88, 0.18, 0.10), pos=(0, 0, 1.91), mat=MAT_GLOW_MOLTEN, bevel=0.02)

    # 4. Twin Heavy Hydraulic Side Struts linking Base & Vault Lid (Left & Right)
    for side in (-1, 1):
        b.add_hydraulic_piston((side * 1.14, 0.28, 0.34), (side * 1.10, 0.28, 1.36), 0.105,
                               MAT_COPPER, MAT_GOLD, MAT_IRON)
        b.add_hydraulic_piston((side * 1.14, -0.28, 0.34), (side * 1.10, -0.28, 1.36), 0.085,
                               MAT_IRON, MAT_GOLD, MAT_COPPER)

    # 5. HERO CENTERPIECE: Ornate Circular Molten-Gold & Glowing Cyan Crystal Core Vault Lock Clasp (-Y!)
    lc = Vector((0, -0.92, 1.06))
    b.add_cyl(0.42, 0.38, 0.18, 20, pos=lc, rot=(math.radians(90), 0, 0), mat=MAT_IRON, bevel=0.04)
    b.add_torus(0.38, 0.068, 24, 10, pos=lc + Vector((0, -0.06, 0)), rot=(math.radians(90), 0, 0), mat=MAT_GOLD)
    b.add_torus(0.24, 0.040, 20, 8, pos=lc + Vector((0, -0.09, 0)), rot=(math.radians(90), 0, 0), mat=MAT_GLOW_MOLTEN)
    # Faceted glowing cyan crystal centerpiece inside golden lock clasp!
    b.add_faceted_crystal(lc + Vector((0, -0.10, 0)), 0.16, 0.38, sides=6, mat=MAT_GLOW_CYAN)
    # Sweeping golden clasp wings flanking lock
    for side in (-1, 1):
        b.add_box((0.36, 0.14, 0.22), pos=lc + Vector((side * 0.52, 0.02, 0.02)),
                  rot=(0, side * math.radians(-16), 0), mat=MAT_GOLD, bevel=0.03)

    return b.build_object(mats, target_size_xyz=(2.4, 2.0, 1.9), fit_mode="xyz")


# -----------------------------------------------------------------------------
# F3-22: Prop — Caixote Balístico da Ordem (prop_ferrum_ballistic_crate.fbx)
# Target: 3.0 x 2.2 x 3.0 m | Armored munitions crate + corner bumpers + X-ribs + hazard trim + carry handles
# -----------------------------------------------------------------------------
def build_f3_22_ballistic_crate(mats):
    b = FerrumMeshBuilder("prop_ferrum_ballistic_crate", uv_scale=0.55)

    # 1. Forklift Skid Base Runners (Z = 0..0.24m)
    for sx in (-1.15, 0.0, 1.15):
        b.add_box((0.42, 2.92, 0.24), pos=(sx, 0, 0.12), mat=MAT_IRON, bevel=0.04)

    # 2. Main Beveled Armored Munitions Container Body (Z = 0.22..1.98m)
    b.add_box((2.76, 2.76, 1.72), pos=(0, 0, 1.10), mat=MAT_IRON, bevel=0.10)
    # Inner recessed tactical panel faces with structural diagonal X-bracing ribs on all 4 sides!
    for i in range(4):
        a = i * math.pi * 0.5
        ca, sa = math.cos(a), math.sin(a)
        rot_z = a + math.pi * 0.5
        fc = Vector((ca * 1.40, sa * 1.40, 1.10))
        b.add_box((2.05, 0.14, 1.24), pos=fc, rot=(0, 0, rot_z), mat=MAT_HAZARD, bevel=0.04)
        # Diagonal X-ribs across recessed panel
        u_dir = Vector((-sa, ca, 0))
        p_bl = fc - u_dir * 0.92 + Vector((0, 0, -0.52))
        p_tr = fc + u_dir * 0.92 + Vector((0, 0,  0.52))
        p_tl = fc - u_dir * 0.92 + Vector((0, 0,  0.52))
        p_br = fc + u_dir * 0.92 + Vector((0, 0, -0.52))
        b.add_beam_between(p_bl, p_tr, 0.14, 0.14, mat=MAT_IRON, bevel=0.02)
        b.add_beam_between(p_tl, p_br, 0.14, 0.14, mat=MAT_IRON, bevel=0.02)
        # Recessed heavy carry bar handle + hazard yellow-copper upper trim strip!
        b.add_box((2.12, 0.16, 0.24), pos=fc + Vector((0, 0, 0.72)), rot=(0, 0, rot_z),
                  mat=MAT_COPPER, bevel=0.02, uv_zone=UV_HAZARD_BAND)
        b.add_tube_between(fc - u_dir * 0.32 + Vector((ca * 0.08, sa * 0.08, -0.36)),
                           fc + u_dir * 0.32 + Vector((ca * 0.08, sa * 0.08, -0.36)),
                           0.048, 0.048, 8, MAT_GOLD)

    # 3. Eight Massive Bolted Steel-Copper Corner Protector Bumpers
    for sx in (-1, 1):
        for sy in (-1, 1):
            for sz, cz in [(-1, 0.42), (1, 1.82)]:
                b.add_box((0.48, 0.48, 0.44), pos=(sx * 1.26, sy * 1.26, cz), mat=MAT_COPPER, bevel=0.06)

    # 4. Armored Lid with Stacking Locator Cleats & Front Glowing Munitions Seal Clasp
    b.add_box((2.88, 2.88, 0.24), pos=(0, 0, 2.02), mat=MAT_HAZARD, bevel=0.06)
    for sx in (-1, 1):
        for sy in (-1, 1):
            b.add_box((0.46, 0.46, 0.16), pos=(sx * 0.92, sy * 0.92, 2.16), mat=MAT_IRON, bevel=0.03)
    b.add_box((0.52, 0.18, 0.28), pos=(0, -1.44, 1.92), mat=MAT_GOLD, bevel=0.03)
    b.add_box((0.32, 0.12, 0.10), pos=(0, -1.52, 1.92), mat=MAT_GLOW_MOLTEN, bevel=0.02)

    return b.build_object(mats, target_size_xyz=(3.0, 3.0, 2.2), fit_mode="xyz")


# -----------------------------------------------------------------------------
# F3-23: Prop — Tanque Pressurizado de Enxofre & Energia (prop_ferrum_sulfur_tank.fbx)
# Target: 3.2 x 2.6 x 2.4 m | Skid frame + horizontal copper-iron cylinder + valves + glowing amber sight-glass
# -----------------------------------------------------------------------------
def build_f3_23_sulfur_tank(mats):
    b = FerrumMeshBuilder("prop_ferrum_sulfur_tank", uv_scale=0.60)

    # 1. Heavy Welded Steel Skid Frame + Corner Tow Rings + Protective Tubular Roll-Cage (Z = 0..2.25m)
    b.add_box((3.12, 2.24, 0.26), pos=(0, 0, 0.13), mat=MAT_IRON, bevel=0.05)
    b.add_box((3.16, 0.22, 0.24), pos=(0, -1.12, 0.16), mat=MAT_COPPER, bevel=0.03, uv_zone=UV_HAZARD_BAND)
    b.add_box((3.16, 0.22, 0.24), pos=(0,  1.12, 0.16), mat=MAT_COPPER, bevel=0.03, uv_zone=UV_HAZARD_BAND)
    # 4 corner upright tubular roll-cage pillars + top frame bars
    for sx in (-1.42, 1.42):
        for sy in (-0.98, 0.98):
            b.add_tube_between((sx, sy, 0.22), (sx, sy, 2.22), 0.085, 0.085, 10, MAT_IRON)
            b.add_torus(0.14, 0.035, 14, 8, pos=(sx * 1.08, sy, 0.18), rot=(0, math.radians(90), 0), mat=MAT_GOLD)
    for sy in (-0.98, 0.98):
        b.add_tube_between((-1.42, sy, 2.22), (1.42, sy, 2.22), 0.075, 0.075, 10, MAT_IRON)
    for sx in (-1.42, 1.42):
        b.add_tube_between((sx, -0.98, 2.22), (sx, 0.98, 2.22), 0.075, 0.075, 10, MAT_IRON)

    # 2. Horizontal Ribbed Cylindrical Pressurized Sulfur Tank + Domed Riveted End Caps!
    tz = 1.24
    b.add_cyl(0.84, 0.84, 2.05, 24, pos=(0, 0.06, tz), rot=(0, math.radians(90), 0), mat=MAT_COPPER)
    for sx in (-1.02, 1.02):
        b.add_sphere(0.84, 20, 12, pos=(sx, 0.06, tz), scale=(0.42, 1.0, 1.0), mat=MAT_IRON)
        b.add_torus(0.85, 0.065, 24, 10, pos=(sx, 0.06, tz), rot=(0, math.radians(90), 0), mat=MAT_GOLD)
    # Twin heavy bolted steel cradle saddles & belly straps
    for sx in (-0.68, 0.68):
        b.add_box((0.28, 1.85, 0.72), pos=(sx, 0.06, 0.56), mat=MAT_HAZARD, bevel=0.05)
        b.add_torus(0.88, 0.085, 24, 10, pos=(sx, 0.06, tz), rot=(0, math.radians(90), 0), mat=MAT_IRON)

    # 3. Front Armored Vertical Glowing Amber Sulfur Fluid Level Sight-Glass Tube (-Y Front!)
    sg_y = -0.92
    b.add_cyl(0.145, 0.145, 1.26, 16, pos=(-0.15, sg_y, 1.22), mat=MAT_GLOW_MOLTEN)
    b.add_cyl(0.19, 0.19, 0.14, 16, pos=(-0.15, sg_y, 1.86), mat=MAT_IRON, bevel=0.02)
    b.add_cyl(0.19, 0.19, 0.14, 16, pos=(-0.15, sg_y, 0.58), mat=MAT_IRON, bevel=0.02)
    # 4 protective vertical steel guard rods around sight glass
    for ga in (45, 135, 225, 315):
        r_a = math.radians(ga)
        gx, gy = -0.15 + math.cos(r_a) * 0.18, sg_y + math.sin(r_a) * 0.18
        b.add_tube_between((gx, gy, 0.58), (gx, gy, 1.86), 0.022, 0.022, 8, MAT_GOLD)
    # Pipes connecting sight glass into main tank
    b.add_flanged_pipe([(-0.15, sg_y, 1.86), (-0.15, 0.06, 1.86)], 0.085, 10, MAT_COPPER, MAT_IRON)
    b.add_flanged_pipe([(-0.15, sg_y, 0.58), (-0.15, 0.06, 0.58)], 0.085, 10, MAT_COPPER, MAT_IRON)

    # 4. Top Pressure Relief Valve Assembly + Handwheel + Miniature Pressure Gauge (Z = 2.08..2.60m)
    b.add_cyl(0.24, 0.20, 0.34, 14, pos=(0.35, 0.06, 2.22), mat=MAT_IRON, bevel=0.04)
    b.add_valve_wheel((0.35, 0.06, 2.54), (0, 0, 1), 0.32, spokes=5, mat=MAT_GOLD, hub_mat=MAT_IRON)
    b.add_pressure_gauge((0.55, -0.84, 1.48), (0, -1, 0), 0.24, MAT_COPPER, MAT_GLOW_MOLTEN, MAT_GOLD)
    # Side outlet coupling manifold & braided thermal hose
    b.add_flanged_pipe([(0.55, -0.78, 1.32), (0.98, -0.78, 1.05), (0.98, -0.95, 0.55)], 0.075, 10, MAT_IRON, MAT_COPPER)

    return b.build_object(mats, target_size_xyz=(3.2, 2.4, 2.6), fit_mode="height")


# -----------------------------------------------------------------------------
# F3-24: Prop — Penhasco de Basalto & Escória Vulcânica (prop_ferrum_slag_cliff.fbx)
# Target: 22.0 x 28.0 x 22.0 m | Towering jagged hexagonal volcanic basalt columns + glowing magma crevices
# -----------------------------------------------------------------------------
def build_f3_24_slag_cliff(mats):
    b = FerrumMeshBuilder("prop_ferrum_slag_cliff", uv_scale=0.14)
    rng = random.Random(30324)

    # Build dramatic asymmetric jagged cluster of 23 interlocking stepped hexagonal volcanic basalt spires!
    # (cx, cy, base_r, top_r, height, tilt_x_deg, tilt_y_deg, sides)
    columns = [
        # Towering central spire massif
        ( 0.0,   0.0,  5.4, 2.2, 27.5,  3, -4, 6),
        (-2.8,  -1.8,  4.4, 1.9, 24.2, -5,  6, 6),
        ( 3.2,  -1.2,  4.6, 2.1, 22.8,  6,  4, 6),
        ( 0.8,   3.4,  4.8, 2.3, 25.0, -4, -6, 6),
        (-3.6,   2.6,  4.2, 1.8, 20.5, -7, -4, 6),
        # Mid-tier jagged buttress basalt columns
        ( 5.8,   2.2,  3.8, 1.7, 18.2,  8, -3, 6),
        (-6.2,  -0.4,  3.9, 1.8, 16.8, -8,  5, 6),
        ( 0.4,  -5.6,  4.1, 1.9, 16.4,  4,  9, 6),
        ( 4.8,  -5.2,  3.6, 1.6, 14.5,  7,  7, 6),
        (-4.6,  -5.8,  3.5, 1.5, 13.8, -6,  8, 6),
        ( 2.4,   6.8,  3.9, 1.8, 17.6,  5, -8, 6),
        (-2.8,   6.4,  3.7, 1.7, 15.8, -5, -7, 6),
        # Lower perimeter volcanic crags & hexagonal stepped ledges
        ( 8.2,  -2.4,  3.2, 1.8, 11.4, 10,  4, 6),
        (-8.4,   3.2,  3.3, 1.9, 10.8, -9, -5, 6),
        (-7.8,  -4.4,  3.0, 1.6,  9.6, -8,  7, 6),
        ( 7.6,   5.6,  3.2, 1.7, 11.8,  9, -7, 6),
        ( 0.0,  -8.4,  3.2, 1.8,  8.8,  2, 10, 6),
        (-4.8,   8.2,  3.0, 1.7,  9.2, -6, -9, 6),
        ( 4.6,   8.4,  3.1, 1.6,  8.6,  6, -9, 6),
        ( 8.8,   1.4,  2.8, 1.5,  7.4, 12,  2, 6),
        (-8.8,  -1.6,  2.7, 1.5,  7.2,-11,  3, 6),
    ]

    for idx, (cx, cy, br, tr, h, tx, ty, sides) in enumerate(columns):
        # Multi-ring fractured hexagonal basalt column with crisp organic volcanic strata!
        rings = 14
        prof = []
        for ri in range(rings + 1):
            t = ri / rings
            r_interp = br * (1.0 - t) + tr * t
            strata = 1.0 + 0.16 * math.sin(t * math.pi * 6.5 + idx) + rng.uniform(-0.09, 0.09)
            r_cur = max(0.35, r_interp * strata) if ri < rings else max(0.25, tr * 0.60)
            prof.append((r_cur, t * h))

        col_verts = b.add_lathe(
            prof, segs=sides, pos=(cx, cy, 0.0),
            rot=(math.radians(tx), math.radians(ty), rng.uniform(0, math.pi)),
            mat=MAT_SLAG, cap_bottom=True, cap_top=True, smooth=False, uv_scale=0.14
        )
        for v in col_verts:
            if v.co.z > 0.6:
                ang = math.atan2(v.co.y - cy, v.co.x - cx)
                crag = math.sin(v.co.z * 0.72 + ang * 2.0 + idx) * 0.48 + math.cos(v.co.z * 1.45 - ang * 3.0) * 0.28
                v.co.x += math.cos(ang) * crag
                v.co.y += math.sin(ang) * crag
                if v.co.z > h * 0.88:
                    v.co.z += (v.co.x - cx) * 0.38 * (1 if idx % 2 == 0 else -1)

    # Jagged volcanic slag talus boulders scattered around cliff skirt
    for bi in range(16):
        ba = (bi / 16) * 2.0 * math.pi + rng.uniform(-0.15, 0.15)
        dist = rng.uniform(7.5, 10.6)
        b_rad = rng.uniform(1.5, 3.1)
        b_verts = b.add_icosphere(
            b_rad, subdivisions=2,
            pos=(math.cos(ba) * dist, math.sin(ba) * dist, b_rad * 0.55),
            scale=(1.2, 0.9, rng.uniform(0.75, 1.35)),
            mat=MAT_SLAG, smooth=False, uv_scale=0.16
        )
        for v in b_verts:
            if v.co.z < 0.0:
                v.co.z = 0.0
            else:
                v.co.x += math.sin(v.co.z * 2.2 + bi) * 0.28
                v.co.y += math.cos(v.co.x * 1.9 + bi) * 0.28

    # Deep Glowing Incandescent Magma Veins weaving inside the cliff crevices!
    magma_paths = [
        [(-1.2, -3.2, 0.4), (-1.4, -2.8, 7.5), (-0.8, -2.2, 14.5), (-0.6, -1.6, 19.5)],
        [( 2.2, -2.6, 0.4), ( 2.5, -2.0, 6.8), ( 1.8, -1.4, 13.2), ( 1.2, -0.8, 18.2)],
        [(-4.2,  1.2, 0.4), (-3.6,  1.4, 6.2), (-2.4,  1.2, 12.6)],
        [( 4.0,  2.8, 0.4), ( 3.4,  2.2, 7.2), ( 2.2,  1.6, 13.8)],
    ]
    for mp in magma_paths:
        for i in range(len(mp) - 1):
            b.add_tube_between(mp[i], mp[i + 1], 0.72 - i * 0.12, 0.55 - i * 0.10, 10, mat=MAT_GLOW_MOLTEN)

    return b.build_object(mats, target_size_xyz=(22.0, 22.0, 28.0), fit_mode="height")


# =============================================================================
# PART 4: MASTER ASSET REGISTRY (ALL 24 EXCLUSIVE FERRUM-IX MODELS)
# =============================================================================
ASSET_REGISTRY = [
    # --- Group 1: Boss, Monsters & NPCs (5) ---
    {"id": "F3-01", "subfolder": "Bosses",       "filename": "boss_ferrum_siege_walker",         "title": "Siege Walker (Mini-Boss)",       "sheet": 1, "interactable": False, "builder": build_f3_01_siege_walker},
    {"id": "F3-02", "subfolder": "Monsters",     "filename": "monster_ferrum_rail_trooper",      "title": "Order Rail Trooper",             "sheet": 1, "interactable": False, "builder": build_f3_02_rail_trooper},
    {"id": "F3-03", "subfolder": "Monsters",     "filename": "monster_ferrum_smog_drone",        "title": "Acid Smog Drone",                "sheet": 1, "interactable": False, "builder": build_f3_03_smog_drone},
    {"id": "F3-11", "subfolder": "NPCs",         "filename": "npc_ferrum_dra_neda",              "title": "Dr. Neda [F]",                   "sheet": 1, "interactable": True,  "builder": build_f3_11_dra_neda},
    {"id": "F3-12", "subfolder": "NPCs",         "filename": "npc_ferrum_operario",              "title": "Foundry Worker NPC",             "sheet": 1, "interactable": False, "builder": build_f3_12_operario},

    # --- Group 2: Monumental Architecture (7) ---
    {"id": "F3-04", "subfolder": "Architecture", "filename": "arch_ferrum_foundry_tower",        "title": "Foundry Blast Tower",            "sheet": 2, "interactable": False, "builder": build_f3_04_foundry_tower},
    {"id": "F3-05", "subfolder": "Architecture", "filename": "arch_ferrum_refinery_citadel",     "title": "Refinery Core Citadel (96m)",    "sheet": 2, "interactable": False, "builder": build_f3_05_refinery_citadel},
    {"id": "F3-06", "subfolder": "Architecture", "filename": "arch_ferrum_refinery_blast_gate",  "title": "Refinery Blast Gate [F]",        "sheet": 2, "interactable": True,  "builder": build_f3_06_blast_gate},
    {"id": "F3-07", "subfolder": "Architecture", "filename": "arch_ferrum_civic_dome",           "title": "South Civic Geodesic Dome",      "sheet": 2, "interactable": False, "builder": build_f3_07_civic_dome},
    {"id": "F3-08", "subfolder": "Architecture", "filename": "arch_ferrum_riveted_bridge_arch",  "title": "Riveted Lava Bridge Arch",       "sheet": 2, "interactable": False, "builder": build_f3_08_bridge_arch},
    {"id": "F3-09", "subfolder": "Architecture", "filename": "arch_ferrum_acid_pipe_wall",       "title": "Acid Pipe Retaining Wall",       "sheet": 2, "interactable": False, "builder": build_f3_09_acid_pipe_wall},
    {"id": "F3-10", "subfolder": "Architecture", "filename": "arch_ferrum_worker_shelter",       "title": "Worker Refuge Shelter",          "sheet": 2, "interactable": False, "builder": build_f3_10_worker_shelter},

    # --- Group 3: Interactives [F], Machinery & Props (12) ---
    {"id": "F3-13", "subfolder": "Interactives", "filename": "mach_ferrum_manometer_console",    "title": "Manometer Console [F]",          "sheet": 3, "interactable": True,  "builder": build_f3_13_manometer_console},
    {"id": "F3-14", "subfolder": "Interactives", "filename": "station_ferrum_medical_pod",       "title": "Medical Recovery Pod [F]",       "sheet": 3, "interactable": True,  "builder": build_f3_14_medical_pod},
    {"id": "F3-15", "subfolder": "Interactives", "filename": "beacon_ferrum_orbital_extraction", "title": "Orbital Extraction Beacon [F]",  "sheet": 3, "interactable": True,  "builder": build_f3_15_orbital_beacon},
    {"id": "F3-16", "subfolder": "Interactives", "filename": "checkpoint_ferrum_monolith",       "title": "Checkpoint Monolith [F]",        "sheet": 3, "interactable": True,  "builder": build_f3_16_checkpoint_monolith},
    {"id": "F3-17", "subfolder": "Machinery",    "filename": "mach_ferrum_gantry_crane",         "title": "Heavy Gantry Crane",             "sheet": 3, "interactable": False, "builder": build_f3_17_gantry_crane},
    {"id": "F3-18", "subfolder": "Machinery",    "filename": "mach_ferrum_slag_crucible",        "title": "Molten Slag Crucible",           "sheet": 3, "interactable": False, "builder": build_f3_18_slag_crucible},
    {"id": "F3-19", "subfolder": "Machinery",    "filename": "mach_ferrum_welding_arm",          "title": "Plasma Welding Arm",             "sheet": 3, "interactable": False, "builder": build_f3_19_welding_arm},
    {"id": "F3-20", "subfolder": "Interactives", "filename": "chest_ferrum_supply",              "title": "Armored Supply Chest [F]",       "sheet": 3, "interactable": True,  "builder": build_f3_20_supply_chest},
    {"id": "F3-21", "subfolder": "Interactives", "filename": "super_chest_ferrum_vault",         "title": "Refinery Vault Super Chest [F]", "sheet": 3, "interactable": True,  "builder": build_f3_21_super_vault_chest},
    {"id": "F3-22", "subfolder": "Props",        "filename": "prop_ferrum_ballistic_crate",      "title": "Order Ballistic Crate",          "sheet": 3, "interactable": False, "builder": build_f3_22_ballistic_crate},
    {"id": "F3-23", "subfolder": "Props",        "filename": "prop_ferrum_sulfur_tank",          "title": "Pressurized Sulfur Tank",        "sheet": 3, "interactable": False, "builder": build_f3_23_sulfur_tank},
    {"id": "F3-24", "subfolder": "Props",        "filename": "prop_ferrum_slag_cliff",           "title": "Basalt & Slag Cliff",            "sheet": 3, "interactable": False, "builder": build_f3_24_slag_cliff},
]

MANIFEST_JSON = os.path.join(QA_DIR, "_build_manifest.json")


def clear_blender_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def build_all_24_assets(only_filter=""):
    os.makedirs(QA_DIR, exist_ok=True)
    ensure_all_folder_metas()
    wanted = {x.strip().upper() for x in only_filter.split(",") if x.strip()} if only_filter else None

    existing_manifest = {}
    if os.path.exists(MANIFEST_JSON):
        try:
            for item in json.load(open(MANIFEST_JSON, "r", encoding="utf-8")).get("assets", []):
                existing_manifest[item["id"]] = item
        except Exception:
            pass

    t0 = time.time()
    print(f"[STEP 2] Building Phase 3 Ferrum-IX AAA 3D Assets...", flush=True)
    for spec in ASSET_REGISTRY:
        if wanted and spec["id"].upper() not in wanted and spec["filename"].upper() not in wanted:
            continue
        clear_blender_scene()
        mats = build_ferrum_material_library()
        obj = spec["builder"](mats)
        info = export_and_validate_asset(obj, spec)
        existing_manifest[spec["id"]] = info

    ordered = [existing_manifest[s["id"]] for s in ASSET_REGISTRY if s["id"] in existing_manifest]
    with open(MANIFEST_JSON, "w", encoding="utf-8") as f:
        json.dump({"count": len(ordered), "assets": ordered}, f, indent=2)
    print(f"[STEP 2 COMPLETE] Exported {len(ordered)}/24 models in {time.time() - t0:.1f}s -> {MANIFEST_JSON}", flush=True)


# =============================================================================
# PART 5: CYCLES CPU STUDIO QA RENDERER (Contact Sheets + Hero Close-ups + Diorama)
# =============================================================================
def configure_cycles_studio(res_x: int, res_y: int, samples: int = 24, world_rgb=(0.055, 0.064, 0.082), world_str=1.05):
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = samples
    scene.cycles.use_denoising = False
    scene.cycles.use_adaptive_sampling = True
    scene.cycles.adaptive_threshold = 0.035
    scene.cycles.max_bounces = 4
    scene.cycles.diffuse_bounces = 2
    scene.cycles.glossy_bounces = 2
    scene.cycles.transmission_bounces = 2
    scene.cycles.transparent_max_bounces = 2

    scene.render.resolution_x = res_x
    scene.render.resolution_y = res_y
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_mode = "RGB"

    # Cinematic tone-mapping (AgX if available, else Filmic)
    try:
        scene.view_settings.view_transform = "AgX"
        scene.view_settings.look = "AgX - Medium High Contrast"
    except Exception:
        scene.view_settings.view_transform = "Filmic"
        scene.view_settings.look = "Medium High Contrast"
    scene.view_settings.exposure = 0.35

    # Subtle dark atmospheric studio world so brushed steel reflects cleanly!
    world = bpy.data.worlds.new("FerrumStudioWorld")
    scene.world = world
    world.use_nodes = True
    nt = world.node_tree
    bg = nt.nodes.get("Background")
    if bg:
        bg.inputs["Color"].default_value = (*world_rgb, 1.0)
        bg.inputs["Strength"].default_value = world_str


def add_studio_floor_and_lights(center: Vector, radius: float, warm_boost: float = 1.0):
    """Creates dark matte reflective studio stage disc + calibrated 3-point industrial rim lighting."""
    r = max(radius, 0.6)

    # Dark studio plinth disc at Z = 0
    bpy.ops.mesh.primitive_cylinder_add(vertices=48, radius=r * 3.8, depth=r * 0.04, location=(center.x, center.y, -r * 0.02))
    floor = bpy.context.active_object
    floor.name = "StudioStageFloor"
    fmat = bpy.data.materials.new("MAT_StudioFloor")
    fmat.use_nodes = True
    bsdf = fmat.node_tree.nodes.get("Principled BSDF")
    bsdf.inputs["Base Color"].default_value = (0.048, 0.052, 0.064, 1.0)
    bsdf.inputs["Metallic"].default_value = 0.22
    bsdf.inputs["Roughness"].default_value = 0.45
    floor.data.materials.append(fmat)

    def _add_area(name, az_deg, el_deg, dist_mul, size_mul, color, energy_scale):
        az = math.radians(az_deg)
        el = math.radians(el_deg)
        dist = r * dist_mul
        # Azimuth 0° = directly in front (-Y)
        pos = center + Vector((
            math.sin(az) * math.cos(el) * dist,
            -math.cos(az) * math.cos(el) * dist,
            math.sin(el) * dist,
        ))
        ldata = bpy.data.lights.new(name, type="AREA")
        ldata.shape = "DISK"
        ldata.size = r * size_mul
        ldata.color = color
        # Inverse-square normalized power so 1.7m NPCs and 96m Citadels expose identically!
        ldata.energy = energy_scale * (dist * dist) * 1.25
        lobj = bpy.data.objects.new(name, ldata)
        bpy.context.collection.objects.link(lobj)
        lobj.location = pos
        direction = (center - pos).normalized()
        lobj.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()
        return lobj

    # 1. Key Light (front-left crisp studio daylight — reveals every rivet, face & cloth fold!)
    _add_area("KeyLight",  -36, 36, 3.0, 2.0, (1.00, 0.95, 0.88), 11.5)
    # 2. Fill Light (front-right cool industrial steel sky)
    _add_area("FillLight",  54, 24, 3.2, 2.6, (0.68, 0.82, 1.00), 6.2)
    # 3. Foundry Rim Light (back-right warm molten orange carving crisp metallic silhouettes!)
    _add_area("RimLight",  144, 28, 2.9, 1.8, (1.00, 0.58, 0.24), 8.2 * warm_boost)
    # 4. Top-Front Soft Overhead Kick
    _add_area("TopKick",   -10, 68, 3.2, 2.2, (0.90, 0.94, 1.00), 4.5)


def aim_studio_camera(objs, az_deg=-34.0, el_deg=18.0, lens=50.0, fill_factor=0.78):
    """Frames one or more objects tightly from a heroic 3/4 camera angle with zero clipping."""
    pts = []
    for o in objs:
        for corner in o.bound_box:
            pts.append(o.matrix_world @ Vector(corner))
    min_v = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
    max_v = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
    center = (min_v + max_v) * 0.5
    size = max_v - min_v
    radius = max(size.length * 0.5, 0.5)

    az = math.radians(az_deg)
    el = math.radians(el_deg)
    cam_dir = Vector((math.sin(az) * math.cos(el), -math.cos(az) * math.cos(el), math.sin(el))).normalized()

    cdata = bpy.data.cameras.new("StudioCam")
    cdata.lens = lens
    cdata.clip_start = max(0.05, radius * 0.02)
    cdata.clip_end = max(500.0, radius * 28.0)
    cobj = bpy.data.objects.new("StudioCam", cdata)
    bpy.context.collection.objects.link(cobj)
    bpy.context.scene.camera = cobj

    # Compute exact projected half-extents onto camera right/up axes
    rot_q = (-cam_dir).to_track_quat("-Z", "Y")
    right = rot_q @ Vector((1, 0, 0))
    up = rot_q @ Vector((0, 1, 0))
    max_r = max(abs((p - center).dot(right)) for p in pts)
    max_u = max(abs((p - center).dot(up)) for p in pts)

    aspect = bpy.context.scene.render.resolution_x / max(1, bpy.context.scene.render.resolution_y)
    sensor_w = 36.0
    fov_x = 2.0 * math.atan(sensor_w / (2.0 * lens))
    fov_y = 2.0 * math.atan((sensor_w / aspect) / (2.0 * lens))

    dist_x = (max_r / max(math.tan(fov_x * 0.5) * fill_factor, 1e-4))
    dist_y = (max_u / max(math.tan(fov_y * 0.5) * fill_factor, 1e-4))
    dist = max(dist_x, dist_y) + radius * 0.55

    cobj.location = center + cam_dir * dist
    cobj.rotation_euler = rot_q.to_euler()
    return center, radius


def render_single_asset_tile(spec: dict, out_png: str, res_x=512, res_y=448, samples=20, az_deg=-34.0, el_deg=18.0):
    clear_blender_scene()
    configure_cycles_studio(res_x, res_y, samples=samples)
    mats = build_ferrum_material_library()
    obj = spec["builder"](mats)
    center, radius = aim_studio_camera([obj], az_deg=az_deg, el_deg=el_deg, lens=52.0, fill_factor=0.80)
    add_studio_floor_and_lights(center, radius)
    bpy.context.scene.render.filepath = out_png
    bpy.ops.render.render(write_still=True)


def get_font(size: int):
    for fp in (
        "/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf",
        "/usr/share/fonts/truetype/liberation/LiberationSans-Bold.ttf",
    ):
        if os.path.exists(fp):
            return ImageFont.truetype(fp, size)
    return ImageFont.load_default()


def compose_contact_sheet(sheet_num: int, title: str, out_path: str, cols: int, tile_w=512, tile_h=448, reuse_tiles=False):
    specs = [s for s in ASSET_REGISTRY if s["sheet"] == sheet_num]
    manifest_map = {}
    manifest_mtime = os.path.getmtime(MANIFEST_JSON) if os.path.exists(MANIFEST_JSON) else 0.0
    if os.path.exists(MANIFEST_JSON):
        for item in json.load(open(MANIFEST_JSON, "r", encoding="utf-8")).get("assets", []):
            manifest_map[item["id"]] = item

    tmp_dir = os.path.join(QA_DIR, "_tiles")
    os.makedirs(tmp_dir, exist_ok=True)
    rendered_tiles = []
    for sp in specs:
        tile_png = os.path.join(tmp_dir, f"{sp['id']}_{sp['filename']}.png")
        el = 20.0 if sp["subfolder"] in ("Architecture", "Machinery") else 16.0
        az = -32.0 if sp["id"] != "F3-06" else -22.0
        if reuse_tiles and os.path.exists(tile_png) and os.path.getmtime(tile_png) >= manifest_mtime:
            print(f"  [REUSE] Using fresh tile {os.path.basename(tile_png)}", flush=True)
        else:
            render_single_asset_tile(sp, tile_png, res_x=tile_w, res_y=tile_h, samples=20, az_deg=az, el_deg=el)
        rendered_tiles.append((sp, tile_png))

    rows = math.ceil(len(specs) / cols)
    pad = 14
    label_h = 62
    header_h = 64
    cw = cols * (tile_w + pad) + pad
    ch = header_h + rows * (tile_h + label_h + pad) + pad

    canvas = Image.new("RGB", (cw, ch), (14, 16, 20))
    draw = ImageDraw.Draw(canvas)
    f_hdr = get_font(26)
    f_title = get_font(17)
    f_meta = get_font(14)

    # Header banner
    draw.rectangle([0, 0, cw, header_h], fill=(22, 24, 30))
    draw.line([0, header_h - 2, cw, header_h - 2], fill=(235, 130, 42), width=3)
    draw.text((20, 17), title, font=f_hdr, fill=(245, 205, 135))

    for idx, (sp, png_path) in enumerate(rendered_tiles):
        r = idx // cols
        c = idx % cols
        x0 = pad + c * (tile_w + pad)
        y0 = header_h + pad + r * (tile_h + label_h + pad)

        tile_im = Image.open(png_path).convert("RGB")
        canvas.paste(tile_im, (x0, y0))
        # Crisp border around tile
        border_col = (55, 210, 235) if sp["interactable"] else (72, 76, 86)
        draw.rectangle([x0, y0, x0 + tile_w - 1, y0 + tile_h + label_h - 1], outline=border_col, width=2)
        draw.rectangle([x0 + 1, y0 + tile_h, x0 + tile_w - 2, y0 + tile_h + label_h - 2], fill=(20, 23, 29))

        info = manifest_map.get(sp["id"], {})
        tris = info.get("tris", 0)
        dims = info.get("dims_unity_xyz", [0, 0, 0])
        tag = "[F] INTERACTABLE" if sp["interactable"] else sp["subfolder"].upper()

        line1 = f"{sp['id']} · {sp['filename']}"
        line2 = f"{tris:,} tris  |  {dims[0]:.2f}×{dims[1]:.2f}×{dims[2]:.2f} m  |  {tag}"
        draw.text((x0 + 10, y0 + tile_h + 8), line1, font=f_title, fill=(242, 244, 248))
        draw.text((x0 + 10, y0 + tile_h + 33), line2, font=f_meta,
                  fill=(85, 225, 245) if sp["interactable"] else (225, 165, 95))

    canvas.save(out_path)
    print(f"  [RENDER] Saved Contact Sheet: {out_path}", flush=True)


def render_hero_closeups(target="all"):
    if target in ("all", "hero_siege_walker"):
        sp = next(s for s in ASSET_REGISTRY if s["id"] == "F3-01")
        out = os.path.join(QA_DIR, "hero_siege_walker.png")
        render_single_asset_tile(sp, out, res_x=1024, res_y=768, samples=24, az_deg=-36.0, el_deg=16.0)
        print(f"  [RENDER] Saved Hero: {out}", flush=True)

    if target in ("all", "hero_refinery_citadel"):
        sp = next(s for s in ASSET_REGISTRY if s["id"] == "F3-05")
        out = os.path.join(QA_DIR, "hero_refinery_citadel.png")
        render_single_asset_tile(sp, out, res_x=1024, res_y=768, samples=24, az_deg=-34.0, el_deg=17.0)
        print(f"  [RENDER] Saved Hero: {out}", flush=True)

    if target in ("all", "hero_blast_gate_and_dome"):
        clear_blender_scene()
        configure_cycles_studio(1024, 768, samples=24)
        mats = build_ferrum_material_library()
        gate = build_f3_06_blast_gate(mats)
        dome = build_f3_07_civic_dome(mats)
        gate.location = (-13.0, -3.5, 0.0)
        gate.rotation_euler = (0, 0, math.radians(14))
        dome.location = (11.5, 4.0, 0.0)
        dome.rotation_euler = (0, 0, math.radians(-18))
        bpy.context.view_layer.update()
        center, radius = aim_studio_camera([gate, dome], az_deg=-22.0, el_deg=16.0, lens=46.0, fill_factor=0.84)
        add_studio_floor_and_lights(center, radius)
        out = os.path.join(QA_DIR, "hero_blast_gate_and_dome.png")
        bpy.context.scene.render.filepath = out
        bpy.ops.render.render(write_still=True)
        print(f"  [RENDER] Saved Hero: {out}", flush=True)


def render_diorama_ferrum_ix():
    """
    Renders 1280x720 Full Assembled Ferrum-IX Foundry Diorama showcasing ALL iconic landmarks,
    rivers of liquid iron, riveted bridge arches, blast gate, civic dome, gantry crane,
    crucibles, manometers, NPCs, monsters & the Siege Walker under fiery forge lighting!
    """
    clear_blender_scene()
    configure_cycles_studio(1280, 720, samples=24, world_rgb=(0.024, 0.016, 0.022), world_str=0.55)
    scene = bpy.context.scene
    scene.cycles.max_bounces = 3
    scene.cycles.diffuse_bounces = 1
    scene.cycles.glossy_bounces = 1
    scene.cycles.adaptive_threshold = 0.045
    scene.cycles.sample_clamp_direct = 8.0
    scene.cycles.sample_clamp_indirect = 2.2
    scene.view_settings.exposure = 0.15
    mats = build_ferrum_material_library()

    # 1. Volcanic Canyon Terrain, Molten Iron Riverbed & Continuous Steel Plaza/Bridge!
    env = FerrumMeshBuilder("Diorama_Terrain", uv_scale=0.14)
    # Molten iron canyon riverbed (Z = -4.2m) — spans Y=[-70..+160]
    env.add_box((210.0, 230.0, 1.0), pos=(0, 45.0, -4.7), mat=MAT_GLOW_MOLTEN)
    # Dark jagged volcanic slag banks flanking the lava river
    env.add_box((72.0, 190.0, 4.6), pos=(-54.0, 38.0, -2.3), mat=MAT_SLAG, bevel=1.2)
    env.add_box((72.0, 190.0, 4.6), pos=( 54.0, 38.0, -2.3), mat=MAT_SLAG, bevel=1.2)
    # Foreground industrial steel plaza (South platform, Y=[-48..-4], top at Z = 0.0!)
    env.add_box((52.0, 44.0, 4.8), pos=(0, -26.0, -2.4), mat=MAT_IRON, bevel=0.35)
    # Elevated riveted steel bridge crossing lava river seamlessly (Y = -8 .. +36, top at Z = 0.0!)
    env.add_box((16.5, 44.0, 1.6), pos=(0, 14.0, -0.8), mat=MAT_IRON, bevel=0.18)
    for sx in (-7.8, 7.8):
        env.add_box((0.9, 44.0, 0.85), pos=(sx, 14.0, 0.42), mat=MAT_COPPER, bevel=0.06, uv_zone=UV_HAZARD_BAND)
    # Northern Refinery Antechamber Deck (Y = +34 .. +154, top at Z = 0.0!)
    env.add_box((165.0, 120.0, 5.2), pos=(0, 94.0, -2.6), mat=MAT_SLAG, bevel=0.9)
    env.add_box((66.0, 54.0, 1.0), pos=(0, 62.0, -0.5), mat=MAT_IRON, bevel=0.25)

    bmesh.ops.recalc_face_normals(env.bm, faces=env.bm.faces)
    env.apply_triplanar_uvs()
    env_me = bpy.data.meshes.new("Diorama_Terrain_Mesh")
    for m in mats:
        env_me.materials.append(m)
    env.bm.to_mesh(env_me)
    env.bm.free()
    env_obj = bpy.data.objects.new("Diorama_Terrain", env_me)
    bpy.context.collection.objects.link(env_obj)

    def place(builder_fn, pos, yaw_deg=0.0, scale=1.0):
        o = builder_fn(mats)
        o.location = Vector(pos)
        o.rotation_euler = (0, 0, math.radians(yaw_deg))
        if scale != 1.0:
            o.scale = (scale, scale, scale)
        return o

    # 2. Monumental Skyline Landmarks (Full 96m Citadel + 2 Foundry Towers fit cleanly inside top frame!)
    place(build_f3_05_refinery_citadel,   (  0.0, 118.0,  0.0), 180.0, 0.88)
    place(build_f3_04_foundry_tower,      (-48.0,  78.0,  0.0),  26.0, 0.80)
    place(build_f3_04_foundry_tower,      ( 48.0,  78.0,  0.0), -26.0, 0.80)
    place(build_f3_24_slag_cliff,         (-68.0,  34.0, -1.5),  15.0, 1.10)
    place(build_f3_24_slag_cliff,         ( 68.0,  36.0, -1.5), -35.0, 1.15)

    # 3. Midground Bridge, Blast Gate [F], Civic Dome, Acid Wall & Heavy Machinery!
    place(build_f3_06_blast_gate,         (  0.0,  36.0,  0.0),   0.0, 1.15)
    place(build_f3_08_bridge_arch,        (  0.0,   8.0,  0.0),   0.0, 1.02)
    place(build_f3_07_civic_dome,         (-34.0,  20.0,  0.0), -28.0, 0.85)
    place(build_f3_10_worker_shelter,     (-24.0, -14.0,  0.0),  34.0)
    place(build_f3_09_acid_pipe_wall,     (-28.0,   0.0,  0.0),  72.0)
    place(build_f3_17_gantry_crane,       ( 27.0,  16.0,  0.0), -22.0, 0.92)
    place(build_f3_18_slag_crucible,      ( 26.0, -10.0,  0.0), -46.0, 0.85)
    place(build_f3_19_welding_arm,        ( 18.0, -21.0,  0.0), -62.0, 0.90)

    # 4. Foreground Hero Stage (South Steel Plaza — ALL visible clearly in front!)
    place(build_f3_01_siege_walker,       (  0.0, -16.0,  0.0), -18.0, 1.55)
    place(build_f3_02_rail_trooper,       (  6.2, -20.5,  0.0), -35.0, 1.45)
    place(build_f3_03_smog_drone,         ( -6.2, -18.5,  0.3),  24.0, 1.45)
    place(build_f3_11_dra_neda,           ( -9.5, -24.5,  0.0),  42.0, 1.45)
    place(build_f3_12_operario,           (-12.2, -23.0,  0.0),  52.0, 1.45)

    place(build_f3_13_manometer_console,  ( 11.2, -24.0,  0.0), -42.0, 1.15)
    place(build_f3_14_medical_pod,        (-15.5, -27.5,  0.0),  38.0, 1.10)
    place(build_f3_15_orbital_beacon,     ( -4.2, -31.5,  0.0),  15.0, 1.05)
    place(build_f3_16_checkpoint_monolith,(  9.5, -30.0,  0.0), -30.0, 1.10)
    place(build_f3_21_super_vault_chest,  (  4.4, -27.5,  0.0), -20.0, 1.25)
    place(build_f3_20_supply_chest,       (-16.5, -18.5,  0.0),  50.0, 1.15)
    place(build_f3_22_ballistic_crate,    ( 15.8, -28.5,  0.0), -18.0)
    place(build_f3_23_sulfur_tank,        ( 13.0, -15.5,  0.0), -58.0, 1.10)

    # 5. Balanced Cinematic Foundry Lighting (Clean, dramatic contrast, zero fireflies!)
    def _d_light(name, ltype, pos, rot_target, color, energy, size=10.0):
        ld = bpy.data.lights.new(name, type=ltype)
        ld.color = color
        ld.energy = energy
        if ltype == "AREA":
            ld.size = size
        elif ltype == "SUN":
            ld.angle = math.radians(5.0)
        lo = bpy.data.objects.new(name, ld)
        bpy.context.collection.objects.link(lo)
        lo.location = Vector(pos)
        if rot_target is not None:
            lo.rotation_euler = (Vector(rot_target) - Vector(pos)).normalized().to_track_quat("-Z", "Y").to_euler()

    _d_light("DioramaSun",     "SUN",   ( 42, -68,  78), (0,  24, 14), (1.00, 0.88, 0.72), 4.2)
    _d_light("LavaUplightS",   "AREA",  (  0,   6,  -1), (0,  12, 26), (1.00, 0.44, 0.12), 42000.0, size=34.0)
    _d_light("LavaUplightN",   "AREA",  (  0,  70,   6), (0,  96, 48), (1.00, 0.48, 0.14), 95000.0, size=48.0)
    _d_light("HeroFillFront",  "AREA",  (-24, -58,  26), (0, -18,  4), (0.70, 0.86, 1.00), 48000.0, size=26.0)
    _d_light("DomeCyanAccent", "POINT", (-34,  18,  20), None,         (0.20, 0.90, 1.00), 55000.0)

    # Hero Wide-Angle Establishing Camera framing full foreground hero plaza + bridge + full 96m Citadel crown!
    cdata = bpy.data.cameras.new("DioramaCam")
    cdata.lens = 21.0
    cdata.clip_start = 0.2
    cdata.clip_end = 1000.0
    cobj = bpy.data.objects.new("DioramaCam", cdata)
    bpy.context.collection.objects.link(cobj)
    bpy.context.scene.camera = cobj
    cam_pos = Vector((-14.0, -56.0, 21.5))
    cam_tgt = Vector((  1.0,  22.0, 23.5))
    cobj.location = cam_pos
    cobj.rotation_euler = (cam_tgt - cam_pos).normalized().to_track_quat("-Z", "Y").to_euler()

    out = os.path.join(QA_DIR, "diorama_ferrum_ix.png")
    bpy.context.scene.render.filepath = out
    bpy.ops.render.render(write_still=True)
    print(f"  [RENDER] Saved Assembled Diorama: {out}", flush=True)


def run_renders(target="all", reuse_tiles=False):
    os.makedirs(QA_DIR, exist_ok=True)
    t0 = time.time()
    if target in ("all", "sheet_01"):
        compose_contact_sheet(1, "PHASE 3 · FERRUM-IX — MINI-BOSS, MONSTERS & NPCS (5 ASSETS)",
                              os.path.join(QA_DIR, "sheet_01_monsters_npcs.png"), cols=3, reuse_tiles=reuse_tiles)
    if target in ("all", "sheet_02"):
        compose_contact_sheet(2, "PHASE 3 · FERRUM-IX — MONUMENTAL ARCHITECTURE (7 ASSETS)",
                              os.path.join(QA_DIR, "sheet_02_architecture.png"), cols=4, reuse_tiles=reuse_tiles)
    if target in ("all", "sheet_03"):
        compose_contact_sheet(3, "PHASE 3 · FERRUM-IX — INTERACTIVES [F], MACHINERY & PROPS (12 ASSETS)",
                              os.path.join(QA_DIR, "sheet_03_props_tech.png"), cols=4, reuse_tiles=reuse_tiles)
    if target in ("all", "heroes", "hero_siege_walker", "hero_refinery_citadel", "hero_blast_gate_and_dome"):
        render_hero_closeups("all" if target in ("all", "heroes") else target)
    if target in ("all", "diorama"):
        render_diorama_ferrum_ix()
    print(f"[STEP 3 COMPLETE] Render target '{target}' finished in {time.time() - t0:.1f}s", flush=True)


# =============================================================================
# CLI ENTRYPOINT
# =============================================================================
def parse_args():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    ap = argparse.ArgumentParser()
    ap.add_argument("--step", choices=["textures", "build", "render", "all"], default="all")
    ap.add_argument("--only", default="")
    ap.add_argument("--target", default="all")
    ap.add_argument("--reuse-tiles", action="store_true")
    return ap.parse_args(argv)


if __name__ == "__main__":
    args = parse_args()
    if args.step in ("textures", "all"):
        generate_all_pbr_textures()
    if args.step in ("build", "all"):
        build_all_24_assets(only_filter=args.only)
    if args.step in ("render", "all"):
        run_renders(target=args.target, reuse_tiles=args.reuse_tiles)
